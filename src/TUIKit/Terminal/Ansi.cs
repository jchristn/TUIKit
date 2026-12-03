namespace TUIKit.Terminal
{
    using System;
    using System.Globalization;
    using System.Text;

    /// <summary>
    /// Builds the ANSI/VT escape sequences TUIKit emits. Sequences are returned as strings so a
    /// backend can write them directly. All members are thread-safe.
    /// </summary>
    public static class Ansi
    {
        /// <summary>
        /// The escape character (0x1B) that begins every control sequence.
        /// </summary>
        public const string Esc = "";

        /// <summary>
        /// The Control Sequence Introducer (ESC followed by '[').
        /// </summary>
        public const string Csi = "[";

        /// <summary>
        /// The maximum number of characters <see cref="SanitizeTitle"/> keeps in a terminal title: 256.
        /// </summary>
        public const int MaxTitleLength = 256;

        /// <summary>
        /// Gets the sequence that pushes the terminal's current window and icon title onto the xterm title
        /// stack (<c>CSI 22;0 t</c>). Terminals without a title stack ignore it.
        /// </summary>
        public static string SaveTitle
        {
            get { return Csi + "22;0t"; }
        }

        /// <summary>
        /// Gets the sequence that pops the title saved by <see cref="SaveTitle"/> back into the window and icon
        /// title (<c>CSI 23;0 t</c>). Terminals without a title stack ignore it.
        /// </summary>
        public static string RestoreTitle
        {
            get { return Csi + "23;0t"; }
        }

        /// <summary>
        /// Builds the OSC 0 sequence that sets the terminal's window and icon title. The title is cleaned with
        /// <see cref="SanitizeTitle"/> first, so it can never carry an escape sequence of its own.
        /// </summary>
        /// <param name="title">The title. Must not be null. An empty title is allowed and clears the title.</param>
        /// <returns>The escape sequence. Never null.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="title"/> is null.</exception>
        public static string SetTitle(string title)
        {
            if (title == null)
                throw new ArgumentNullException(nameof(title));

            return Esc + "]0;" + SanitizeTitle(title) + "\u0007";
        }

        /// <summary>
        /// Makes text safe to use as a terminal title: removes every control character (C0 0x00-0x1F including
        /// ESC, BEL, and newlines; DEL 0x7F; and C1 0x80-0x9F including the 8-bit string terminator 0x9C), then
        /// shortens the result to <see cref="MaxTitleLength"/> characters without splitting a surrogate pair.
        /// </summary>
        /// <param name="title">The text. Must not be null.</param>
        /// <returns>The cleaned title, possibly empty. Never null.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="title"/> is null.</exception>
        public static string SanitizeTitle(string title)
        {
            if (title == null)
                throw new ArgumentNullException(nameof(title));

            StringBuilder clean = new StringBuilder(Math.Min(title.Length, MaxTitleLength));
            for (int i = 0; i < title.Length && clean.Length < MaxTitleLength; i++)
            {
                char c = title[i];
                if (char.IsControl(c))
                    continue;

                if (char.IsHighSurrogate(c))
                {
                    // Keep a pair only when both halves fit; never emit half of one.
                    if (i + 1 < title.Length && char.IsLowSurrogate(title[i + 1]) && clean.Length + 2 <= MaxTitleLength)
                    {
                        clean.Append(c).Append(title[i + 1]);
                        i++;
                    }
                    else if (i + 1 < title.Length && char.IsLowSurrogate(title[i + 1]))
                    {
                        break;
                    }

                    continue;
                }

                if (char.IsLowSurrogate(c))
                    continue; // An unpaired low surrogate.

                clean.Append(c);
            }

            return clean.ToString();
        }

        /// <summary>
        /// Gets the sequence that switches to the alternate screen buffer.
        /// </summary>
        public static string EnterAltScreen
        {
            get { return Csi + "?1049h"; }
        }

        /// <summary>
        /// Gets the sequence that returns to the normal screen buffer.
        /// </summary>
        public static string ExitAltScreen
        {
            get { return Csi + "?1049l"; }
        }

        /// <summary>
        /// Gets the sequence that begins a synchronized update (DEC private mode 2026, "BSU"). The
        /// terminal buffers all subsequent output and holds the displayed frame until
        /// <see cref="EndSynchronizedUpdate"/> is received, so a repaint is presented atomically with no
        /// tearing or partial-frame flicker. Terminals that do not implement the mode ignore it, so it
        /// is safe to emit unconditionally; TUIKit gates it on
        /// <see cref="TerminalCapabilities.SynchronizedOutput"/> to avoid emitting it where it is known
        /// to be unhelpful.
        /// </summary>
        public static string BeginSynchronizedUpdate
        {
            get { return Csi + "?2026h"; }
        }

        /// <summary>
        /// Gets the sequence that ends a synchronized update (DEC private mode 2026, "ESU") and lets the
        /// terminal present the buffered frame. Always paired with <see cref="BeginSynchronizedUpdate"/>.
        /// Emitting it when no synchronized update is in progress is harmless.
        /// </summary>
        public static string EndSynchronizedUpdate
        {
            get { return Csi + "?2026l"; }
        }

        /// <summary>
        /// Gets the sequence that hides the cursor.
        /// </summary>
        public static string HideCursor
        {
            get { return Csi + "?25l"; }
        }

        /// <summary>
        /// Gets the sequence that shows the cursor.
        /// </summary>
        public static string ShowCursor
        {
            get { return Csi + "?25h"; }
        }

        /// <summary>
        /// Gets the sequence that clears the entire screen.
        /// </summary>
        public static string ClearScreen
        {
            get { return Csi + "2J"; }
        }

        /// <summary>
        /// Gets the sequence that resets all SGR attributes.
        /// </summary>
        public static string ResetAttributes
        {
            get { return Csi + "0m"; }
        }

        /// <summary>
        /// Gets the sequence that enables SGR (1006) extended mouse reporting with button tracking
        /// (1000), button-drag motion (1002), and any-motion hover tracking (1003). Terminals that do
        /// not implement 1003 ignore it and degrade to drag-only motion reporting.
        /// </summary>
        public static string EnableMouse
        {
            get { return Csi + "?1000h" + Csi + "?1002h" + Csi + "?1003h" + Csi + "?1006h"; }
        }

        /// <summary>
        /// Gets the sequence that disables mouse reporting.
        /// </summary>
        public static string DisableMouse
        {
            get { return Csi + "?1006l" + Csi + "?1003l" + Csi + "?1002l" + Csi + "?1000l"; }
        }

        /// <summary>
        /// Gets the sequence that enables any-motion (hover) mouse tracking alone (mode 1003), for
        /// re-enabling hover after <see cref="DisableAnyMotion"/> without touching the other modes.
        /// </summary>
        public static string EnableAnyMotion
        {
            get { return Csi + "?1003h"; }
        }

        /// <summary>
        /// Gets the sequence that disables any-motion (hover) mouse tracking alone (mode 1003),
        /// dropping motion reporting back to button-drag only.
        /// </summary>
        public static string DisableAnyMotion
        {
            get { return Csi + "?1003l"; }
        }

        /// <summary>
        /// Gets the sequence that enables terminal focus reporting (mode 1004). The terminal then
        /// emits CSI I on focus gained and CSI O on focus lost. Terminals without the mode ignore it.
        /// </summary>
        public static string EnableFocusReporting
        {
            get { return Csi + "?1004h"; }
        }

        /// <summary>
        /// Gets the sequence that disables terminal focus reporting (mode 1004).
        /// </summary>
        public static string DisableFocusReporting
        {
            get { return Csi + "?1004l"; }
        }

        /// <summary>
        /// Gets the sequence that enables bracketed paste (mode 2004).
        /// </summary>
        public static string EnableBracketedPaste
        {
            get { return Csi + "?2004h"; }
        }

        /// <summary>
        /// Gets the sequence that disables bracketed paste.
        /// </summary>
        public static string DisableBracketedPaste
        {
            get { return Csi + "?2004l"; }
        }

        /// <summary>
        /// Gets the sequence that pushes the Kitty enhanced-keyboard flags, requesting key
        /// disambiguation.
        /// </summary>
        public static string PushKittyKeyboard
        {
            get { return Csi + ">1u"; }
        }

        /// <summary>
        /// Gets the sequence that pops the Kitty enhanced-keyboard flags.
        /// </summary>
        public static string PopKittyKeyboard
        {
            get { return Csi + "<u"; }
        }

        /// <summary>
        /// Builds a cursor-position sequence. Coordinates are one-based in the emitted sequence but
        /// accepted here as zero-based to match the cell buffer.
        /// </summary>
        /// <param name="column">The zero-based column.</param>
        /// <param name="row">The zero-based row.</param>
        /// <returns>The cursor-position sequence.</returns>
        public static string MoveTo(int column, int row)
        {
            return Csi
                + (row + 1).ToString(CultureInfo.InvariantCulture)
                + ";"
                + (column + 1).ToString(CultureInfo.InvariantCulture)
                + "H";
        }

        /// <summary>
        /// Builds the SGR sequence that applies a full <see cref="CellStyle"/>, degrading colors to
        /// the supplied depth.
        /// </summary>
        /// <param name="style">The style to encode.</param>
        /// <param name="depth">The color depth to target.</param>
        /// <returns>The SGR sequence, always beginning with a reset.</returns>
        public static string Sgr(CellStyle style, TerminalColorDepth depth)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(Csi);
            builder.Append('0');

            if (style.HasAttribute(CellAttributes.Bold))
                builder.Append(";1");
            if (style.HasAttribute(CellAttributes.Dim))
                builder.Append(";2");
            if (style.HasAttribute(CellAttributes.Italic))
                builder.Append(";3");
            if (style.HasAttribute(CellAttributes.Underline))
                builder.Append(";4");
            if (style.HasAttribute(CellAttributes.Blink))
                builder.Append(";5");
            if (style.HasAttribute(CellAttributes.Reverse))
                builder.Append(";7");
            if (style.HasAttribute(CellAttributes.Hidden))
                builder.Append(";8");
            if (style.HasAttribute(CellAttributes.Strikethrough))
                builder.Append(";9");

            AppendColor(builder, style.Foreground, depth, true);
            AppendColor(builder, style.Background, depth, false);

            builder.Append('m');
            return builder.ToString();
        }

        /// <summary>
        /// Builds an OSC 8 hyperlink opening sequence.
        /// </summary>
        /// <param name="id">The link identifier, used to associate wrapped runs. May be null or empty.</param>
        /// <param name="uri">The target URI. Must not be null.</param>
        /// <returns>The opening sequence.</returns>
        /// <exception cref="ArgumentNullException">The URI is null.</exception>
        /// <exception cref="ArgumentException">The URI or identifier is unsafe or unsupported.</exception>
        public static string OpenHyperlink(string? id, string uri)
        {
            if (uri == null)
                throw new ArgumentNullException(nameof(uri));
            Uri? target = HyperlinkOutput.TryTarget(uri);
            if (target == null)
                throw new ArgumentException("An absolute HTTP, HTTPS, file, or mailto URI is required.", nameof(uri));
            if (id != null && (HyperlinkOutput.HasControl(id) || id.IndexOfAny(new[] { ':', ';', '=' }) >= 0))
                throw new ArgumentException("The identifier contains OSC parameter delimiters or control characters.", nameof(id));
            uri = target.AbsoluteUri;
            string parameters = string.IsNullOrEmpty(id) ? string.Empty : "id=" + id;
            return Esc + "]8;" + parameters + ";" + uri + Esc + "\\";
        }

        /// <summary>
        /// Gets the OSC 8 hyperlink closing sequence.
        /// </summary>
        public static string CloseHyperlink
        {
            get { return Esc + "]8;;" + Esc + "\\"; }
        }

        /// <summary>
        /// Builds an OSC 52 clipboard write sequence.
        /// </summary>
        /// <param name="base64Payload">The base64-encoded clipboard text. Must not be null.</param>
        /// <returns>The clipboard sequence.</returns>
        public static string SetClipboard(string base64Payload)
        {
            return Esc + "]52;c;" + base64Payload + Esc + "\\";
        }

        private static void AppendColor(StringBuilder builder, Color color, TerminalColorDepth depth, bool foreground)
        {
            if (depth == TerminalColorDepth.None || color.Kind == ColorKind.Default)
                return;

            if (color.Kind == ColorKind.Palette)
            {
                byte index = color.PaletteIndex;
                if (depth == TerminalColorDepth.Ansi16)
                {
                    if (index >= 232)
                    {
                        byte gray = (byte)(8 + 10 * (index - 232));
                        index = ColorQuantizer.ToAnsi16(gray, gray, gray);
                    }
                    else if (index >= 16)
                    {
                        int cube = index - 16;
                        index = ColorQuantizer.ToAnsi16(CubeChannel(cube / 36), CubeChannel(cube / 6 % 6), CubeChannel(cube % 6));
                    }
                    AppendAnsi16(builder, index, foreground);
                }
                else
                    AppendPalette(builder, index, foreground);
                return;
            }

            switch (depth)
            {
                case TerminalColorDepth.TrueColor:
                    builder.Append(foreground ? ";38;2;" : ";48;2;");
                    builder.Append(color.R.ToString(CultureInfo.InvariantCulture));
                    builder.Append(';');
                    builder.Append(color.G.ToString(CultureInfo.InvariantCulture));
                    builder.Append(';');
                    builder.Append(color.B.ToString(CultureInfo.InvariantCulture));
                    break;
                case TerminalColorDepth.Palette256:
                    AppendPalette(builder, ColorQuantizer.ToPalette256(color.R, color.G, color.B), foreground);
                    break;
                case TerminalColorDepth.Ansi16:
                    AppendAnsi16(builder, ColorQuantizer.ToAnsi16(color.R, color.G, color.B), foreground);
                    break;
                default:
                    break;
            }
        }

        private static byte CubeChannel(int level) => (byte)(level == 0 ? 0 : 55 + 40 * level);

        private static void AppendPalette(StringBuilder builder, byte index, bool foreground)
        {
            builder.Append(foreground ? ";38;5;" : ";48;5;");
            builder.Append(index.ToString(CultureInfo.InvariantCulture));
        }

        private static void AppendAnsi16(StringBuilder builder, byte index, bool foreground)
        {
            int code;
            if (index < 8)
                code = (foreground ? 30 : 40) + index;
            else
                code = (foreground ? 90 : 100) + (index - 8);

            builder.Append(';');
            builder.Append(code.ToString(CultureInfo.InvariantCulture));
        }
    }
}
