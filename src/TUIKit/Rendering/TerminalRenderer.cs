namespace TUIKit.Rendering
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Text;
    using TUIKit.Diagnostics;
    using TUIKit.Terminal;

    /// <summary>
    /// Double-buffered renderer that composes a frame into a back buffer, diffs it against what is
    /// currently on screen, and emits the minimal set of escape sequences to reconcile the two. Only
    /// changed rows are repainted, and SGR style changes are coalesced so unchanged styling is not
    /// re-emitted.
    /// </summary>
    /// <remarks>
    /// Not thread-safe. All rendering occurs on a single render thread; panes marshal cross-thread
    /// writes into their own state, which the compositor reads while building each frame.
    /// </remarks>
    public sealed class TerminalRenderer
    {
        private readonly TerminalColorDepth _ColorDepth;
        private CellBuffer _Front;
        private CellBuffer _Back;
        private BufferSurface _Surface;
        private readonly StringBuilder _Diff = new StringBuilder();
        private readonly Dictionary<int, Uri?> _Targets = new Dictionary<int, Uri?>();
        private Size _Size;
        private bool _RepaintPending;
        private bool _HyperlinksEnabled;

        /// <summary>Gets or sets OSC 8 output policy. Defaults to Auto using backend capabilities.</summary>
        public HyperlinkMode Hyperlinks { get; set; } = HyperlinkMode.Auto;

        /// <summary>Gets or sets the optional URI resolver for legacy cell LinkIds. Direct style targets take priority.</summary>
        public Func<int, string?>? LinkResolver { get; set; }

        /// <summary>
        /// Gets the size of the surface the renderer is currently composing.
        /// </summary>
        public Size Size
        {
            get { return _Size; }
        }

        /// <summary>
        /// Gets or sets a value indicating whether each emitted frame is wrapped in a synchronized
        /// update (DEC private mode 2026), so the terminal presents the frame atomically without
        /// tearing. Defaults to false. Only set this when the backend reports
        /// <see cref="TerminalCapabilities.SynchronizedOutput"/>; an unchanged (empty) frame is never
        /// wrapped, so no begin/end pair is emitted when there is nothing to present.
        /// </summary>
        public bool SynchronizedOutput { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether every frame repaints all rows regardless of whether
        /// their content changed. Defaults to false, so only changed rows are emitted. Turn it on for
        /// backends that drop or corrupt incremental updates (for example some ConPTY/Windows Terminal
        /// configurations that leave stale cells behind), trading extra output for correctness. This is
        /// a persistent setting; the one-shot <see cref="Invalidate"/> forces only the next frame.
        /// </summary>
        public bool ForceFullRepaint { get; set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="TerminalRenderer"/> class.
        /// </summary>
        /// <param name="width">The initial width in cells. Must be greater than zero.</param>
        /// <param name="height">The initial height in cells. Must be greater than zero.</param>
        /// <param name="colorDepth">The color depth to target when emitting SGR sequences.</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when a dimension is not positive.</exception>
        public TerminalRenderer(int width, int height, TerminalColorDepth colorDepth)
        {
            if (width <= 0)
                throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be greater than zero.");
            if (height <= 0)
                throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be greater than zero.");

            _ColorDepth = colorDepth;
            _Size = new Size(width, height);
            _Front = new CellBuffer(width, height);
            _Back = new CellBuffer(width, height);
            _Surface = new BufferSurface(_Back);
            _RepaintPending = true;
        }

        /// <summary>
        /// Composes and emits one frame. The draw callback receives a surface over the back buffer,
        /// which is cleared to blanks before the callback runs. The resulting diff is written to the
        /// backend and flushed.
        /// </summary>
        /// <param name="backend">The backend to write to. Must not be null.</param>
        /// <param name="draw">The composition callback. Must not be null.</param>
        /// <returns><c>true</c> when any output was emitted; otherwise <c>false</c>.</returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="backend"/> or <paramref name="draw"/> is null.
        /// </exception>
        public bool Render(ITerminalBackend backend, Action<ISurface> draw)
        {
            if (backend == null)
                throw new ArgumentNullException(nameof(backend));
            if (draw == null)
                throw new ArgumentNullException(nameof(draw));

            long frameStart = TuiKitInstruments.Timestamp();
            Activity? frameSpan = TuiKitTelemetry.TraceFrames ? TuiKitInstruments.StartActivity(TuiKitTelemetryNames.SpanFrame) : null;
            string stage = TuiKitTelemetryNames.StageCompose;
            long stageStart = frameStart;
            Activity? stageSpan = null;

            try
            {
                SyncSize(backend.Size);
                if (frameSpan != null)
                    TuiKitInstruments.SetTag(frameSpan, TuiKitTelemetryNames.AttrTerminalSize, _Size.Width + "x" + _Size.Height);

                stageSpan = StartStage(frameSpan, stage);
                _Back.Clear(CellStyle.Default);
                draw(_Surface);
                bool hyperlinksEnabled = HyperlinkOutput.Enabled(Hyperlinks, backend.Capabilities.Hyperlinks);
                if (hyperlinksEnabled != _HyperlinksEnabled)
                    _RepaintPending = true;
                _HyperlinksEnabled = hyperlinksEnabled;
                ResolveLinks();
                EndStage(stage, stageStart, ref stageSpan);

                stage = TuiKitTelemetryNames.StageDiff;
                stageStart = TuiKitInstruments.Timestamp();
                stageSpan = StartStage(frameSpan, stage);
                string output = BuildDiff(out int rowsRepainted);
                EndStage(stage, stageStart, ref stageSpan);
                TuiKitInstruments.Record(TuiKitInstruments.FrameRowsRepainted, rowsRepainted);

                if (output.Length == 0)
                {
                    EndFrame(TuiKitTelemetryNames.FrameUnchanged, frameStart, frameSpan);
                    return false;
                }

                stage = TuiKitTelemetryNames.StageWrite;
                stageStart = TuiKitInstruments.Timestamp();
                stageSpan = StartStage(frameSpan, stage);

                // A begin/end synchronized-update pair wraps the whole frame in a single buffered write so
                // the terminal presents it atomically. Emitting the pair only around a non-empty diff means
                // an unchanged frame stays a true no-op. The pair is always balanced within one write, so a
                // frame can never leave the terminal in a held state between frames.
                // Until the flush succeeds the terminal may hold only part of this frame.
                _RepaintPending = true;
                if (SynchronizedOutput)
                    backend.Write(Ansi.BeginSynchronizedUpdate + output + Ansi.EndSynchronizedUpdate);
                else
                    backend.Write(output);

                backend.Flush();
                if (_Front.Width != _Size.Width || _Front.Height != _Size.Height)
                    _Front.Resize(_Size.Width, _Size.Height);
                _Front.CopyFrom(_Back);
                _RepaintPending = false;
                EndStage(stage, stageStart, ref stageSpan);
                TuiKitInstruments.Record(TuiKitInstruments.FrameOutputSize, output.Length);

                EndFrame(TuiKitTelemetryNames.FrameEmitted, frameStart, frameSpan);
                return true;
            }
            catch (Exception ex) when (RecordFrameFailure(ex, stage, stageStart, stageSpan, frameStart, frameSpan))
            {
                // Unreachable: the filter records the failure and returns false so the exception
                // propagates with its original stack.
                throw;
            }
            finally
            {
                TuiKitInstruments.Stop(stageSpan);
                TuiKitInstruments.Stop(frameSpan);
            }
        }

        /// <summary>
        /// Forces the next frame to repaint every row, regardless of whether content changed. Used
        /// after a screen clear or a return from a suspended state. For an always-on full repaint see
        /// <see cref="ForceFullRepaint"/>.
        /// </summary>
        public void Invalidate()
        {
            _RepaintPending = true;
        }

        /// <summary>
        /// Returns a copy of the most recently emitted frame: the cells the terminal currently shows.
        /// Before the first frame the copy is blank. The copy is independent of the renderer, so later
        /// frames do not change it.
        /// </summary>
        /// <returns>A new buffer holding the last frame. Never null.</returns>
        public CellBuffer CopyLastFrame()
        {
            CellBuffer copy = new CellBuffer(_Front.Width, _Front.Height);
            copy.CopyFrom(_Front);
            return copy;
        }

        internal Uri? HyperlinkAt(int x, int y)
        {
            if (x < 0 || y < 0 || x >= _Front.Width || y >= _Front.Height)
                return null;
            return _Front.Get(x, y).Style.Hyperlink;
        }

        private void SyncSize(Size size)
        {
            if (size.Width <= 0 || size.Height <= 0)
                return;

            if (size == _Size)
                return;

            _Size = size;
            _Back.Resize(size.Width, size.Height);
            _Surface = new BufferSurface(_Back);
            _RepaintPending = true;
        }

        private static Activity? StartStage(Activity? frameSpan, string stage)
        {
            return frameSpan == null ? null : TuiKitInstruments.StartActivity(TuiKitTelemetryNames.SpanStagePrefix + stage);
        }

        private static void EndStage(string stage, long stageStart, ref Activity? stageSpan)
        {
            RecordStage(stage, TuiKitTelemetryNames.OutcomeOk, stageStart);
            TuiKitInstruments.MarkOk(stageSpan);
            TuiKitInstruments.Stop(stageSpan);
            stageSpan = null;
        }

        private static void RecordStage(string stage, string outcome, long stageStart)
        {
            TagList tags = new TagList();
            tags.Add(TuiKitTelemetryNames.AttrStage, stage);
            tags.Add(TuiKitTelemetryNames.AttrOutcome, outcome);
            TuiKitInstruments.Record(TuiKitInstruments.FrameStageDuration, TuiKitInstruments.SecondsSince(stageStart), in tags);
            TuiKitInstruments.Add(TuiKitInstruments.FrameStageRuns, 1, in tags);
        }

        private static void EndFrame(string outcome, long frameStart, Activity? frameSpan)
        {
            TuiKitInstruments.Record(TuiKitInstruments.FrameDuration, TuiKitInstruments.SecondsSince(frameStart), TuiKitTelemetryNames.AttrFrameOutcome, outcome);
            TuiKitInstruments.Add(TuiKitInstruments.Frames, 1, TuiKitTelemetryNames.AttrFrameOutcome, outcome);
            TuiKitInstruments.SetTag(frameSpan, TuiKitTelemetryNames.AttrFrameOutcome, outcome);
            TuiKitInstruments.MarkOk(frameSpan);
            if (outcome != TuiKitTelemetryNames.OutcomeError)
                TuiKitInstruments.MarkFrameSuccess();
        }

        private static bool RecordFrameFailure(Exception ex, string stage, long stageStart, Activity? stageSpan, long frameStart, Activity? frameSpan)
        {
            RecordStage(stage, TuiKitTelemetryNames.OutcomeError, stageStart);
            TuiKitInstruments.Record(TuiKitInstruments.FrameDuration, TuiKitInstruments.SecondsSince(frameStart), TuiKitTelemetryNames.AttrFrameOutcome, TuiKitTelemetryNames.OutcomeError);
            TuiKitInstruments.Add(TuiKitInstruments.Frames, 1, TuiKitTelemetryNames.AttrFrameOutcome, TuiKitTelemetryNames.OutcomeError);
            TuiKitInstruments.RecordError(TuiKitTelemetryNames.ComponentRender, ex);
            TuiKitInstruments.MarkError(stageSpan, ex);
            TuiKitInstruments.SetTag(frameSpan, TuiKitTelemetryNames.AttrFrameOutcome, TuiKitTelemetryNames.OutcomeError);
            TuiKitInstruments.MarkError(frameSpan, ex);
            return false;
        }

        private void ResolveLinks()
        {
            if (LinkResolver == null)
                return;
            Dictionary<int, Uri?> targets = _Targets;
            targets.Clear();
            for (int y = 0; y < _Size.Height; y++)
            {
                for (int x = 0; x < _Size.Width; x++)
                {
                    Cell cell = _Back.Get(x, y);
                    if (cell.Style.Hyperlink != null || cell.Style.LinkId == 0)
                        continue;
                    if (!targets.TryGetValue(cell.Style.LinkId, out Uri? target))
                    {
                        target = HyperlinkOutput.TryTarget(LinkResolver(cell.Style.LinkId));
                        targets.Add(cell.Style.LinkId, target);
                    }
                    if (target == null)
                        continue;
                    CellStyle style = cell.Style.WithHyperlink(target);
                    _Back.Set(x, y, cell.IsContinuation ? Cell.Continuation(style) : Cell.Glyph(cell.Grapheme, style, cell.Width));
                }
            }
        }

        private string BuildDiff(out int rowsRepainted)
        {
            rowsRepainted = 0;
            StringBuilder builder = _Diff.Clear();
            bool full = _RepaintPending || ForceFullRepaint;

            for (int row = 0; row < _Size.Height; row++)
            {
                if (!full && RowsEqual(row))
                    continue;

                EmitRow(builder, row);
                rowsRepainted++;
            }

            if (builder.Length > 0)
                builder.Append(Ansi.ResetAttributes);

            return builder.ToString();
        }

        private bool RowsEqual(int row)
        {
            for (int col = 0; col < _Size.Width; col++)
            {
                if (!_Front.Get(col, row).Equals(_Back.Get(col, row)))
                    return false;
            }

            return true;
        }

        private void EmitRow(StringBuilder builder, int row)
        {
            builder.Append(Ansi.MoveTo(0, row));

            bool penInitialized = false;
            CellStyle pen = CellStyle.Default;
            int col = 0;
            string? currentLink = null;

            while (col < _Size.Width)
            {
                Cell cell = _Back.Get(col, row);
                if (cell.IsContinuation)
                {
                    col++;
                    continue;
                }

                if (!penInitialized || cell.Style != pen)
                {
                    builder.Append(Ansi.Sgr(cell.Style, _ColorDepth));
                    pen = cell.Style;
                    penInitialized = true;
                }

                HyperlinkOutput.Transition(builder, ref currentLink, _HyperlinksEnabled ? cell.Style.Hyperlink : null);
                builder.Append(string.IsNullOrEmpty(cell.Grapheme) ? " " : cell.Grapheme);
                col += cell.Width > 0 ? cell.Width : 1;
            }
            HyperlinkOutput.Transition(builder, ref currentLink, null);
        }
    }
}
