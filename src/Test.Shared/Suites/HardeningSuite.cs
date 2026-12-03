namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using TUIKit;
    using TUIKit.Content;
    using TUIKit.Hosting;
    using TUIKit.Input;
    using TUIKit.Modals;
    using TUIKit.Rendering;
    using TUIKit.Terminal;
    using TUIKit.Widgets;

    /// <summary>
    /// Coverage for the 1.14.0 fixes: redirected pane output, renderer recovery after a failed write,
    /// control-character filtering, color-depth handling, command enablement at invocation, DataTableLoader
    /// completion timing, the post queue lifecycle, streaming transcripts, SelectModal in sub-views, ScrollView
    /// paste routing, scrollback eviction, and the kitty-protocol Escape key. Also guards the key decoding that
    /// applications depend on (Alt+Enter, Alt+Backspace, and CSI-u Enter/Backspace stay character keys).
    /// </summary>
    public static class HardeningSuite
    {
        private const string _Id = "Hardening";

        /// <summary>
        /// Builds the suite descriptor.
        /// </summary>
        /// <returns>The suite descriptor.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(
                suiteId: _Id,
                displayName: "Hardening Fixes (1.14.0)",
                cases: new List<TestCaseDescriptor>
                {
                    new TestCaseDescriptor(_Id, "LineModeScrollbackFull", "Redirected pane output continues after scrollback fills and after Clear",
                        _ =>
                        {
                            HeadlessBackend backend = new HeadlessBackend(80, 24, TerminalCapabilities.Full, false);
                            using (TuiApplication app = new TuiApplication(backend))
                            {
                                Pane pane = new Pane("log");
                                pane.ScrollbackCapacityLines = 3;
                                app.BindPane("log", pane);
                                app.Start();
                                for (int i = 1; i <= 6; i++)
                                {
                                    pane.WriteLine("line" + i);
                                    app.RenderOnce();
                                }

                                pane.Clear();
                                pane.WriteLine("after-clear");
                                app.RenderOnce();
                                Check.Equal("line1\nline2\nline3\nline4\nline5\nline6\nafter-clear\n", backend.TakeOutput(), "every line printed once");
                                app.Stop();
                            }

                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "ScrollbackEviction", "A full pane keeps the newest lines in order across many evictions",
                        _ =>
                        {
                            Pane pane = new Pane("p");
                            pane.ScrollbackCapacityLines = 5;
                            for (int i = 0; i < 7; i++)
                                pane.WriteLine("L" + i);
                            Check.Equal("L2|L3|L4|L5|L6", string.Join("|", pane.SnapshotPlainLines()), "after two evictions");

                            for (int i = 7; i < 1000; i++)
                                pane.WriteLine("L" + i);
                            Check.Equal("L995|L996|L997|L998|L999", string.Join("|", pane.SnapshotPlainLines()), "after many evictions");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "RendererFailedWrite", "A frame whose write fails is fully repainted on the next frame",
                        _ =>
                        {
                            FlakyWriteBackend backend = new FlakyWriteBackend(10, 2);
                            TerminalRenderer renderer = new TerminalRenderer(10, 2, TerminalColorDepth.TrueColor);
                            renderer.Render(backend, s => s.DrawText(0, 0, "A", CellStyle.Default));
                            backend.TakeOutput();

                            backend.FailNextWrite = true;
                            Check.Throws<IOException>(() => renderer.Render(backend, s => s.DrawText(0, 0, "B", CellStyle.Default)), "write fails");
                            renderer.Render(backend, s => s.DrawText(0, 0, "B", CellStyle.Default));
                            Check.True(backend.TakeOutput().Contains("B"), "the lost frame is written again");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "ControlCharsFiltered", "Display text drops control characters except tab, CR, and LF",
                        _ =>
                        {
                            string plain = AnsiText.Render(Text.From("a\u001b[2Jb\u0007c\td\r\ne\u009b"), TerminalColorDepth.None, false);
                            Check.Equal("a[2Jbc\td\r\ne", plain, "plain path");

                            string styled = AnsiText.Render(Text.From("x\u001b[31my", CellStyle.Default.WithForeground(Color.FromPalette(2))), TerminalColorDepth.TrueColor);
                            Check.True(styled.Contains("x[31my"), "styled text kept without its ESC");
                            Check.False(styled.Contains("\u001b[31m"), "no injected SGR");

                            string linked = AnsiText.Render(Text.From("go\u001b]0;pwn\u0007", CellStyle.Default.WithForeground(Color.FromPalette(2))), TerminalColorDepth.None, true);
                            Check.False(linked.Contains("\u001b]0;"), "no injected OSC with hyperlinks on");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "StyledConsoleRaw", "StyledConsole.Write filters control characters and WriteRaw passes them through",
                        _ =>
                        {
                            StringWriter writer = new StringWriter();
                            StyledConsole console = new StyledConsole(writer, TerminalColorDepth.None);
                            console.Write("a\u001b[2Jb");
                            console.WriteRaw("\u001b[1m");
                            console.WriteLine("c\u0007");
                            Check.Equal("a[2Jb\u001b[1mc\n", writer.ToString(), "filtered, raw, filtered");
                            Check.Throws<ArgumentNullException>(() => console.WriteRaw(null!), "null");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "ColorDepth", "No-color output emits no color codes, and 256-color entries map to 16 colors on 16-color terminals",
                        _ =>
                        {
                            CellStyle red = CellStyle.Default.WithForeground(Color.FromPalette(196));
                            CellStyle gray = CellStyle.Default.WithForeground(Color.FromPalette(244));
                            Check.False(AnsiText.Render(Text.From("x", red), TerminalColorDepth.None, true).Contains("38;5"), "no palette code with color off");
                            Check.True(AnsiText.Render(Text.From("x", red), TerminalColorDepth.Palette256).Contains("38;5;196"), "256 colors kept");
                            string sixteen = AnsiText.Render(Text.From("x", red), TerminalColorDepth.Ansi16);
                            Check.False(sixteen.Contains("38;5"), "cube color mapped at 16 colors");
                            Check.True(sixteen.Contains("\u001b["), "still colored");
                            Check.False(AnsiText.Render(Text.From("x", gray), TerminalColorDepth.Ansi16).Contains("38;5"), "gray ramp mapped at 16 colors");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "CommandEnabledAtInvoke", "A disabled command's handler does nothing and slash lookup skips it",
                        _ =>
                        {
                            bool enabled = false;
                            int hits = 0;
                            Command command = new Command("x", "X", () => hits++, isEnabled: () => enabled);
                            command.Handler();
                            Check.Equal(0, hits, "disabled: not run");
                            enabled = true;
                            command.Handler();
                            Check.Equal(1, hits, "enabled: run");

                            CommandRegistry registry = new CommandRegistry();
                            registry.Add(new Command("off", "Off", () => { }, slashAliases: new[] { "go" }, isEnabled: () => false));
                            registry.Add(new Command("on", "On", () => { }, slashAliases: new[] { "go" }));
                            Command? resolved = registry.ResolveSlash("/go");
                            Check.Equal("on", resolved?.Id, "disabled match skipped");
                            Check.True(registry.ResolveSlash("/off") == null, "only a disabled match resolves to null");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "LoaderCompletesAfterApply", "LoadAsync completes only after the UI applies the page",
                        async _ =>
                        {
                            DataTable<int> table = DataTablePagingSuite.Table(0);
                            table.PagingMode = DataTablePagingMode.Remote;
                            table.PageSize = 10;
                            List<Action> queue = new List<Action>();
                            object gate = new object();
                            using (DataTableLoader<int> loader = new DataTableLoader<int>(
                                table,
                                (r, ct) => Task.FromResult(new DataTablePage<int>(Enumerable.Range(1, 10).ToList(), 100)),
                                a => { lock (gate) queue.Add(a); }))
                            {
                                Task load = loader.LoadAsync();
                                await Task.WhenAny(load, Task.Delay(200)).ConfigureAwait(false);
                                Check.False(load.IsCompleted, "still pending while the page waits in the UI queue");
                                Check.True(table.RowCount != 10, "not bound yet");

                                for (int i = 0; i < 200 && !load.IsCompleted; i++)
                                {
                                    Action[] pending;
                                    lock (gate)
                                    {
                                        pending = queue.ToArray();
                                        queue.Clear();
                                    }

                                    foreach (Action action in pending)
                                        action();
                                    await Task.Delay(5).ConfigureAwait(false);
                                }

                                Check.True(load.IsCompleted, "completes once applied");
                                Check.Equal(10, table.RowCount, "page bound");
                            }
                        }),

                    new TestCaseDescriptor(_Id, "LoaderReleasedOnStop", "A load waiting on the UI queue completes when the host stops",
                        async _ =>
                        {
                            HeadlessBackend backend = new HeadlessBackend(20, 4);
                            using (TuiApplication app = new TuiApplication(backend))
                            {
                                app.Start();
                                DataTable<int> table = DataTablePagingSuite.Table(0);
                                table.PagingMode = DataTablePagingMode.Remote;
                                table.PageSize = 10;
                                using (DataTableLoader<int> loader = new DataTableLoader<int>(
                                    table,
                                    (r, ct) => Task.FromResult(new DataTablePage<int>(Enumerable.Range(1, 10).ToList(), 100)),
                                    app.Post))
                                {
                                    Task load = loader.LoadAsync();
                                    await Task.WhenAny(load, Task.Delay(200)).ConfigureAwait(false);
                                    Check.False(load.IsCompleted, "waiting on the loop");
                                    app.Stop();
                                    await Task.WhenAny(load, Task.Delay(2000)).ConfigureAwait(false);
                                    Check.True(load.IsCompleted && !load.IsFaulted, "released without an error");
                                    Check.False(loader.IsLoading, "not loading");
                                }
                            }
                        }),

                    new TestCaseDescriptor(_Id, "PostQueueLifecycle", "Posts run while started, are discarded by Stop, and run again after a new Start",
                        _ =>
                        {
                            HeadlessBackend backend = new HeadlessBackend(20, 4);
                            using (TuiApplication app = new TuiApplication(backend))
                            {
                                int ran = 0;
                                app.Start();
                                app.Post(() => ran++);
                                app.PumpInputOnce();
                                Check.Equal(1, ran, "runs while started");

                                app.Post(() => ran += 10);
                                app.Stop();
                                app.Post(() => ran += 100);
                                app.Start();
                                app.PumpInputOnce();
                                Check.Equal(1, ran, "pending and post-stop actions discarded");

                                app.Post(() => ran++);
                                app.PumpInputOnce();
                                Check.Equal(2, ran, "runs after restart");
                                app.Stop();
                            }

                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "StreamingChunks", "Chunked line streaming shows each partial line and finishes with every line",
                        _ =>
                        {
                            Pane pane = new Pane("p");
                            StreamingTranscript transcript = new StreamingTranscript(pane);
                            List<string> seen = new List<string>();
                            foreach (string chunk in new[] { "# Hel", "lo wo", "rld\nsome ", "**bold**", " text", "\n```\ncode", " here\n```\ntail ", "end" })
                            {
                                transcript.AppendText(chunk);
                                seen.Add(string.Join("|", pane.SnapshotPlainLines()));
                            }

                            transcript.FinalizeBlock();
                            Check.Equal("Hel", seen[0], "first partial");
                            Check.Equal("Hello wo", seen[1], "partial grows");
                            Check.Equal("Hello world|some ", seen[2], "line committed, next partial shown");
                            Check.Equal("Hello world|some bold", seen[3], "inline markdown on the partial");
                            Check.Equal("Hello world|some bold text|  code here|tail end", seen[7], "code block and tail");
                            Check.Equal("Hello world|some bold text|  code here|tail end", string.Join("|", pane.SnapshotPlainLines()), "finalized");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "StreamingModeSwitch", "Turning on RenderOptions mid-block keeps the earlier text and does not leak it into the next block",
                        _ =>
                        {
                            Pane pane = new Pane("p");
                            StreamingTranscript transcript = new StreamingTranscript(pane);
                            transcript.AppendText("abc");
                            transcript.RenderOptions = new MarkdownRenderOptions();
                            transcript.AppendText("def\n");
                            transcript.FinalizeBlock();
                            transcript.RenderOptions = null;
                            transcript.AppendText("x\n");
                            transcript.FinalizeBlock();
                            IReadOnlyList<string> lines = pane.SnapshotPlainLines();
                            Check.True(lines.Contains("abcdef"), "the markdown block holds all of its text");
                            Check.True(lines.Contains("x"), "the next block starts clean");
                            Check.False(lines.Any(l => l.Contains("abcx")), "no stale partial text");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "SelectModalSubview", "SelectModal draws its options on a sub-view surface",
                        _ =>
                        {
                            CellBuffer buffer = new CellBuffer(40, 12);
                            BufferSurface root = new BufferSurface(buffer);
                            SelectModal modal = new SelectModal("Pick", new[] { "Alpha", "Beta" });
                            modal.Render(new SurfaceView(root, new Rect(0, 0, 40, 12)));
                            StringBuilder all = new StringBuilder();
                            for (int y = 0; y < buffer.Height; y++)
                            {
                                for (int x = 0; x < buffer.Width; x++)
                                {
                                    string g = buffer.Get(x, y).Grapheme;
                                    all.Append(string.IsNullOrEmpty(g) ? " " : g);
                                }

                                all.Append('\n');
                            }

                            Check.True(all.ToString().Contains("Alpha"), "first option drawn");
                            Check.True(all.ToString().Contains("Beta"), "second option drawn");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "ScrollViewPaste", "ScrollView passes a paste to its child only when ForwardKeys is on",
                        _ =>
                        {
                            HeadlessBackend backend = new HeadlessBackend(40, 6);
                            using (TuiApplication app = new TuiApplication(backend))
                            {
                                TextField field = new TextField();
                                ScrollView scroll = new ScrollView(field, 40, 6);
                                app.AddWidget("s", scroll);
                                app.RoutePasteToFocus = true;
                                app.Start();
                                app.Focus("s");

                                backend.FeedInput("\u001b[200~hi\u001b[201~");
                                app.PumpInputOnce();
                                Check.Equal(string.Empty, field.Value, "ForwardKeys off: the child is not offered the paste");

                                scroll.ForwardKeys = true;
                                backend.FeedInput("\u001b[200~hi\u001b[201~");
                                app.PumpInputOnce();
                                Check.Equal("hi", field.Value, "ForwardKeys on: the child takes the paste");
                                app.Stop();
                            }

                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "KittyEscape", "A kitty-protocol Escape (CSI 27 u) decodes as the Escape key",
                        _ =>
                        {
                            KeyEvent key = Decode("\u001b[27u");
                            Check.Equal(KeyCode.Escape, key.Code, "escape key");
                            Check.Equal(KeyModifiers.None, key.Modifiers, "no modifiers");
                            Check.Equal(KeyModifiers.Shift, Decode("\u001b[27;2u").Modifiers, "modifiers kept");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "KeyDecodingCompatibility", "Alt+Enter, Alt+Backspace, Alt+control, and CSI-u Enter/Backspace keep their character decoding",
                        _ =>
                        {
                            ExpectChar(Decode("\u001b\r"), 13, KeyModifiers.Alt, "Alt+Enter");
                            ExpectChar(Decode("\u001b\u007f"), 127, KeyModifiers.Alt, "Alt+Backspace");
                            ExpectChar(Decode("\u001b\u0001"), 1, KeyModifiers.Alt, "Alt+Ctrl+A");
                            ExpectChar(Decode("\u001b[13;2u"), 13, KeyModifiers.Shift, "CSI-u Shift+Enter");
                            ExpectChar(Decode("\u001b[13;3u"), 13, KeyModifiers.Alt, "CSI-u Alt+Enter");
                            ExpectChar(Decode("\u001b[127;5u"), 127, KeyModifiers.Ctrl, "CSI-u Ctrl+Backspace");
                            ExpectChar(Decode("\u001b[9;5u"), 9, KeyModifiers.Ctrl, "CSI-u Ctrl+Tab");
                            return Task.CompletedTask;
                        })
                });
        }

        private static KeyEvent Decode(string input)
        {
            InputParser parser = new InputParser();
            byte[] bytes = Encoding.UTF8.GetBytes(input);
            parser.Feed(bytes, bytes.Length);
            List<InputEvent> events = parser.Drain().Concat(parser.Flush()).Where(e => e.Kind == InputEventKind.Key).ToList();
            Check.Equal(1, events.Count, "one key for " + input.Replace("\u001b", "ESC"));
            return events[0].Key;
        }

        private static void ExpectChar(KeyEvent key, int rune, KeyModifiers modifiers, string label)
        {
            Check.Equal(KeyCode.Character, key.Code, label + " code");
            Check.Equal(rune, key.Rune, label + " rune");
            Check.Equal(modifiers, key.Modifiers, label + " modifiers");
        }
    }
}
