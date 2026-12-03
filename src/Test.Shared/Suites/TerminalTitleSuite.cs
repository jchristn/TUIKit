namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using TUIKit.Hosting;
    using TUIKit.Terminal;

    /// <summary>
    /// Coverage for <see cref="TuiApplication.SetTerminalTitle"/>, <see cref="TuiApplication.TerminalTitle"/>,
    /// and the <see cref="Ansi"/> title helpers: exact bytes, save once, restore on every way out, suspend and
    /// resume, sanitizing, and the guarantee that an app that never sets a title writes no title bytes.
    /// </summary>
    public static class TerminalTitleSuite
    {
        private const string _Id = "TerminalTitle";

        /// <summary>
        /// Builds the suite descriptor.
        /// </summary>
        /// <returns>The suite descriptor.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(
                suiteId: _Id,
                displayName: "Terminal Title",
                cases: new List<TestCaseDescriptor>
                {
                    new TestCaseDescriptor(_Id, "Sequences", "The save, restore, and set sequences have the documented bytes",
                        _ =>
                        {
                            Check.Equal("\u001b[22;0t", Ansi.SaveTitle, "save");
                            Check.Equal("\u001b[23;0t", Ansi.RestoreTitle, "restore");
                            Check.Equal("\u001b]0;Build\u0007", Ansi.SetTitle("Build"), "set");
                            Check.Throws<ArgumentNullException>(() => Ansi.SetTitle(null!), "null title");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "NoBytesWhenUnused", "An app that never sets a title writes no title sequences",
                        _ =>
                        {
                            HeadlessBackend backend = new HeadlessBackend(20, 4);
                            using (TuiApplication app = new TuiApplication(backend))
                            {
                                app.Start();
                                app.RenderOnce();
                                app.Stop();
                            }

                            string output = backend.TakeOutput();
                            Check.False(output.Contains("\u001b]0;"), "no OSC 0");
                            Check.False(output.Contains(Ansi.SaveTitle), "no save");
                            Check.False(output.Contains(Ansi.RestoreTitle), "no restore");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "SaveOnce", "The first title saves the original once; later titles only set",
                        _ =>
                        {
                            HeadlessBackend backend = new HeadlessBackend(20, 4);
                            using (TuiApplication app = new TuiApplication(backend))
                            {
                                app.Start();
                                backend.TakeOutput();
                                app.SetTerminalTitle("One");
                                Check.Equal(Ansi.SaveTitle + Ansi.SetTitle("One"), backend.TakeOutput(), "first set saves then sets");
                                app.SetTerminalTitle("Two");
                                Check.Equal(Ansi.SetTitle("Two"), backend.TakeOutput(), "second set only sets");
                                Check.Equal("Two", app.TerminalTitle, "current title");
                                app.Stop();
                            }

                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "NullRestores", "Null or blank restores the original; a later title saves again",
                        _ =>
                        {
                            HeadlessBackend backend = new HeadlessBackend(20, 4);
                            using (TuiApplication app = new TuiApplication(backend))
                            {
                                app.Start();
                                app.SetTerminalTitle("One");
                                backend.TakeOutput();
                                app.SetTerminalTitle(null);
                                Check.Equal(Ansi.RestoreTitle, backend.TakeOutput(), "null restores");
                                Check.True(app.TerminalTitle == null, "no title");
                                app.SetTerminalTitle(null);
                                Check.Equal(string.Empty, backend.TakeOutput(), "a second null writes nothing");
                                app.SetTerminalTitle("Three");
                                Check.Equal(Ansi.SaveTitle + Ansi.SetTitle("Three"), backend.TakeOutput(), "saves again");
                                app.SetTerminalTitle("  \u0007 ");
                                Check.Equal(Ansi.RestoreTitle, backend.TakeOutput(), "blank after cleaning restores");
                                Check.True(app.TerminalTitle == null, "blank clears the title");
                                app.Stop();
                            }

                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "StopRestoresOnce", "Stop restores a saved title exactly once",
                        _ =>
                        {
                            HeadlessBackend backend = new HeadlessBackend(20, 4);
                            using (TuiApplication app = new TuiApplication(backend))
                            {
                                app.Start();
                                app.SetTerminalTitle("Session");
                                backend.TakeOutput();
                                app.Stop();
                                app.Stop();
                            }

                            string output = backend.TakeOutput();
                            Check.Equal(1, Count(output, Ansi.RestoreTitle), "one restore");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "AppliedAtStart", "A title set before Start is stored and applied by Start",
                        _ =>
                        {
                            HeadlessBackend backend = new HeadlessBackend(20, 4);
                            using (TuiApplication app = new TuiApplication(backend))
                            {
                                app.SetTerminalTitle("Early");
                                Check.Equal(string.Empty, backend.TakeOutput(), "nothing before Start");
                                Check.Equal("Early", app.TerminalTitle, "stored");
                                app.Start();
                                Check.True(backend.TakeOutput().Contains(Ansi.SaveTitle + Ansi.SetTitle("Early")), "applied at Start");
                                app.Stop();
                                Check.Equal("Early", app.TerminalTitle, "kept after Stop");
                                backend.TakeOutput();
                                app.SetTerminalTitle("Later");
                                Check.Equal(string.Empty, backend.TakeOutput(), "nothing after Stop");
                            }

                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "Suspend", "Suspend restores the original title and resume sets it again",
                        async _ =>
                        {
                            HeadlessBackend backend = new HeadlessBackend(20, 4);
                            using (TuiApplication app = new TuiApplication(backend))
                            {
                                app.Start();
                                app.SetTerminalTitle("Editing");
                                backend.TakeOutput();
                                string during = string.Empty;
                                await app.SuspendAsync(() =>
                                {
                                    during = backend.TakeOutput();
                                    app.SetTerminalTitle("Renamed");
                                    return Task.CompletedTask;
                                }).ConfigureAwait(false);

                                Check.True(during.Contains(Ansi.RestoreTitle), "restored while suspended");
                                Check.False(during.Contains("\u001b]0;"), "no title set while suspended");
                                string after = backend.TakeOutput();
                                Check.True(after.Contains(Ansi.SaveTitle + Ansi.SetTitle("Renamed")), "saved and set on resume, with the title changed while suspended");
                                app.Stop();
                            }
                        }),

                    new TestCaseDescriptor(_Id, "NonInteractive", "A non-interactive backend never receives title sequences",
                        _ =>
                        {
                            HeadlessBackend backend = new HeadlessBackend(20, 4, TerminalCapabilities.Full, false);
                            using (TuiApplication app = new TuiApplication(backend))
                            {
                                app.SetTerminalTitle("Before");
                                app.Start();
                                app.SetTerminalTitle("During");
                                app.Stop();
                                Check.Equal("During", app.TerminalTitle, "value still tracked");
                            }

                            string output = backend.TakeOutput();
                            Check.False(output.Contains("\u001b]0;") || output.Contains(Ansi.SaveTitle) || output.Contains(Ansi.RestoreTitle), "no title bytes");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "Sanitize", "Control characters are removed and the length is capped",
                        _ =>
                        {
                            Check.Equal("a]0;xbcde", Ansi.SanitizeTitle("a\u001b]0;x\u0007b\nc\u009cd\u007fe"), "ESC, BEL, newline, C1 ST, and DEL removed");
                            Check.Equal("\u001b]0;ab\u0007", Ansi.SetTitle("a\u001b\u0007b"), "SetTitle cleans its argument");
                            Check.Equal(Ansi.MaxTitleLength, Ansi.SanitizeTitle(new string('x', 300)).Length, "capped");
                            Check.Equal("x", Ansi.SanitizeTitle("x\udc00"), "unpaired low surrogate dropped");
                            Check.Equal("x", Ansi.SanitizeTitle("x\ud83d"), "unpaired high surrogate dropped");
                            Check.Throws<ArgumentNullException>(() => Ansi.SanitizeTitle(null!), "null");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "SurrogatePair", "The length cap never splits a surrogate pair",
                        _ =>
                        {
                            string emoji = "😀";
                            string split = Ansi.SanitizeTitle(new string('x', Ansi.MaxTitleLength - 1) + emoji);
                            Check.Equal(Ansi.MaxTitleLength - 1, split.Length, "a pair that would straddle the cap is dropped");
                            Check.False(char.IsHighSurrogate(split[split.Length - 1]), "no half pair at the end");

                            string fits = Ansi.SanitizeTitle(new string('x', Ansi.MaxTitleLength - 2) + emoji + "tail");
                            Check.Equal(Ansi.MaxTitleLength, fits.Length, "a pair that fits is kept");
                            Check.True(fits.EndsWith(emoji, StringComparison.Ordinal), "ends with the whole pair");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(_Id, "ThreadSafe", "Concurrent title changes never interleave a title sequence",
                        async _ =>
                        {
                            HeadlessBackend backend = new HeadlessBackend(20, 4);
                            using (TuiApplication app = new TuiApplication(backend))
                            {
                                app.Start();
                                backend.TakeOutput();
                                List<Task> writers = new List<Task>();
                                for (int t = 0; t < 4; t++)
                                {
                                    int id = t;
                                    writers.Add(Task.Run(() =>
                                    {
                                        for (int i = 0; i < 200; i++)
                                            app.SetTerminalTitle(i % 10 == 9 ? null : "t" + id + "-" + i);
                                    }));
                                }

                                await Task.WhenAll(writers).ConfigureAwait(false);
                                string output = backend.TakeOutput();
                                int saves = Count(output, Ansi.SaveTitle);
                                int restores = Count(output, Ansi.RestoreTitle);
                                Check.True(saves - restores == 0 || saves - restores == 1, "saves and restores stay paired");
                                Check.Equal(Count(output, "\u001b]0;"), Count(output, "\u0007"), "every title is terminated");
                                app.Stop();
                            }
                        })
                });
        }

        private static int Count(string text, string value)
        {
            int count = 0;
            int index = 0;
            while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += value.Length;
            }

            return count;
        }
    }
}
