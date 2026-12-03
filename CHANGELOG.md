# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.14.0] - 2026-12-02

Terminal tab titles, plus a batch of reliability fixes contributed in
[PR #2](https://github.com/jchristn/TUIKit/pull/2). Key decoding that existing applications rely on is unchanged.

### Added
- `TuiApplication.SetTerminalTitle(string?)` and `TerminalTitle`: name the terminal tab or window while the app runs.
  The first title saves the original on the xterm title stack (`CSI 22;0 t`) and each title is written with OSC 0.
  The original is restored (`CSI 23;0 t`) on `Stop`, `Dispose`, Ctrl+C, and process exit, exactly once, and while
  `SuspendAsync` hands the terminal to another program; resume sets the title again. Null or blank restores the
  original. A title set before `Start` is applied at `Start`, non-interactive backends get nothing, and an app that
  never calls the API writes exactly the same bytes as before. Thread-safe. Under tmux the title is the pane title;
  the outer tab follows only with `set -g set-titles on`.
- `Ansi.SaveTitle`, `Ansi.RestoreTitle`, `Ansi.SetTitle(string)`, `Ansi.SanitizeTitle(string)`, and
  `Ansi.MaxTitleLength` (256). Sanitizing removes C0, DEL, and C1 control characters (including ESC, BEL, newlines,
  and the 8-bit string terminator) and caps the length without splitting a surrogate pair.
- `StyledConsole.WriteRaw(string)`: writes trusted text verbatim, escape sequences included, for callers that build
  their own sequences now that `Write(string)` filters control characters.
- Example: **Set tab title** in the command palette (`Ctrl+P`).
- 27 shared regression cases (`TerminalTitle`, `Hardening`).

### Changed
- `StyledConsole.Write(string)`, `WriteLine(string)`, and `AnsiText.Render` now remove control characters other than
  tab, CR, and LF from display text, with or without color and hyperlinks, so text from a model, a file, or the
  network cannot move the cursor, change terminal modes, or rewrite the screen. Use `StyledConsole.WriteRaw` for
  trusted escape sequences.
- `Command.Handler` checks `IsEnabled` when invoked, so a stale shortcut or menu entry cannot run a disabled command.
  `CommandRegistry.ResolveSlash` skips disabled matches.
- `DataTableLoader.LoadAsync` completes after the UI has applied the page or error, not when the update is queued.
  Cancellation clears the loading state without clearing a newer load's state.
- `TuiApplication.Post`: actions still queued when the loop exits or the session stops are discarded, and posts made
  after that are discarded until the next `Start` or `RunAsync`. A `DataTableLoader` waiting on such a post is
  released instead of hanging.
- `NO_COLOR` (color depth None) now suppresses palette colors too, and 256-color palette entries map to the nearest
  ANSI 16 color on 16-color terminals.
- A kitty-protocol Escape (`CSI 27 u`, sent by kitty, WezTerm, Windows Terminal, and others when TUIKit enables the
  disambiguate flag) now decodes as `KeyCode.Escape` instead of a character, so Escape closes modals there.

### Fixed
- Redirected (line-mode) pane output stopped once a pane's scrollback filled, and after `Clear()`. Lines are now
  tracked by id. Binding a different widget to a region resets its cursor; rebinding the same pane does not reprint.
- The renderer recorded a frame as shown before writing it, so a failed write left the screen out of step; a failed
  flush now forces a full repaint on the next frame.
- `ConsoleBackend` could not stop its POSIX input reader (a blocking `read`), so a reader left over from
  `SuspendAsync` competed with the external program and the next session for input. Reads now poll, `Stop` joins the
  reader, and on Windows a blocked console read is cancelled. If a Windows reader still will not stop, the next
  `Start` reuses it rather than starting a second one. Restoring terminal settings retries after `EINTR`, and a failed
  restore is retried on the next `Start`, `Stop`, or process exit. `Start` and `Stop` still never throw for these.
- `SystemClipboard` read helpers could hang on a full stderr pipe; stdout and stderr are drained together under one
  timeout, and a timed-out helper's process tree is killed. On Linux an I/O fault from `xclip` falls back to `xsel`.
- `SelectModal` drew no options or highlight when rendered on a sub-view surface.
- `ScrollView` routed a paste to its child even with `ForwardKeys` off.
- `StreamingTranscript` re-scanned the whole block on every append; it now processes each chunk incrementally and
  defers rendering a growing partial line until it is read. An incomplete Markdown table row is no longer re-rendered
  on every append.
- A full pane evicted lines by shifting its entire history; eviction is now constant time.
- The renderer reuses its surface, diff builder, and hyperlink map across frames, and `FrameTimer` allocates its
  callback list only when a callback is due.
- File-system telemetry recorded exception messages that could contain paths or user names; it now records the error
  type and a fixed message.
- Example: settings and command-palette results are applied on the UI loop instead of a background continuation.

### Notes
- Key decoding for Alt+Enter, Alt+Backspace, Alt+control keys, and CSI-u Enter, Tab, and Backspace is unchanged from
  1.13: they still arrive as `KeyCode.Character` with rune 13, 127, the control code, or 9. Applications that depend
  on that decoding keep working, and the `Hardening` suite guards it.

## [1.13.1] - 2026-11-18

### Changed
- Packaging: Source Link builds set `ContinuousIntegrationBuild` on CI.

## [1.13.0] - 2026-11-11

Every new setting defaults to the 1.12.0 behavior: with `CellGap` 0, `RowGap` 0, and no `Palette`, `HeatMap` and
`CalendarHeatMap` draw the same cells, styles, and layout as before, and measure, scroll, and hit-test the same way.

### Added
- `HeatMap.CellGap` (0 to 2 blank columns between cells) and `HeatMap.RowGap` (0 or 1 blank row between rows).
  Cell placement, `Measure`, the visible-column count, `FirstVisibleColumn` scrolling, column and row labels, the
  legend and footer rows, mouse hit testing, and `GetTooltip` all use the new stride. Gaps are not painted, so they
  keep the surface's own background. The selection highlight stays inside its cell. A click or hover in a gap finds
  no cell: `HandleMouse` returns false and `GetTooltip` returns null, so a click never lands on a cell the pointer is
  not over. Keyboard movement is still one cell at a time. When there is a gap, column labels may run into it but
  keep one blank column before the next label, so `"Mon"`/`"Tue"` read as `M T` at width 1 and `Mo Tu` at width 2.
  This replaces the workaround of wrapping the surface and dropping a column from each cell.
- `HeatMapPalette`: an immutable ramp of two or more colors from low to high intensity plus an `EmptyColor` for the
  zero level. `ColorAt(double)` blends neighboring truecolor stops in RGB (palette-index stops step to the nearer
  one), and `ColorForLevel(level, levelCount)` spreads levels 1 and up over the ramp and gives level 0 the empty
  color. Presets: `Green`, `Blue`, `Purple`, `Heat` (yellow to red), and `Grayscale`, listed in `Presets`. They use
  mid-lightness colors that read on dark and light terminals and map to distinct 256-color indexes.
- `HeatMap.Palette` (null by default) and `HeatMap.PaletteMode` (`HeatMapPaletteMode.Foreground`, the default, colors
  the glyph; `Background` draws solid tiles). Color precedence is documented on each property: `LevelStyles`, then
  `Palette`, then the theme (`UseThemeStyles`), then `CellColor`. The legend draws each level in the same style as
  the cells. In tile mode the zero level keeps only its foreground, so empty cells stay distinct, and the selected
  cell drops its tile so reverse video shows. Continuous maps color each cell by its normalized value.
- `CalendarHeatMap.CellGap`, `RowGap`, `Palette`, and `PaletteMode`, forwarded to the inner `HeatMap`. Month labels,
  weekday labels, the legend, the footer, and `FirstVisibleWeek` follow the spacing; empty days keep the dot glyph.
- Example: guided-tour pages **Heat map spacing** (45) and **Heat map palettes** (46), `s` (gap) and `p` (palette)
  keys on **Activity calendar**, and a headless `--heatmap-once` switch with `--ascii`, `--width`, and `--color`.
- 18 shared regression cases (`HeatMapSpacing`, `HeatMapPalette`, and three new `CalendarHeatMap` cases), including
  a guard that the defaults reproduce a 1.12.0 buffer exactly.

### Notes
- Palette colors are ordinary `Color` values, so the renderer reduces them to 256 or 16 colors with the existing
  `ColorQuantizer`, and drops them with color off. Neighboring levels can share a color at 16 colors; level glyphs
  (or `LevelGlyphs`) still tell them apart in glyph mode, and with color off in tile mode. In tile mode at 16 colors
  the glyph takes the tile's color, so prefer glyph mode when a 16-color terminal must show every level.

## [1.12.0] - 2026-10-21

### Added
- Horizontal `RadioGroup` layout with Left/Right navigation, Unicode-width mouse hit regions,
  configurable selected/unselected markers and separator. Vertical layout and ASCII defaults remain.
- `ConfirmPrompt`: a question and horizontal Yes/No choice, Enter submission, Escape cancellation,
  a single completion event per interaction, reset, disabled state, key hints, and collapsed answers.
  Cancellation remains distinguishable from a submitted No.
- `ActivityTimeline` and mutable `ActivityEntry` items with pending, active, completed, and failed
  states, connected gutters, wrapped primary/detail text, configurable spacing, and clear support.
- Unicode/ASCII and theme support for both new widgets, using the existing cross-platform rendering
  and input abstractions. No native dependencies were added.
- Guided-tour pages **Confirmation prompts** (43) and **Activity timeline** (44), including mouse
  selection, reset, glyph switching, live status updates, and scrollable timeline history.
- Twenty shared regression cases covering input, events, cancellation, wrapping, Unicode widths,
  mouse regions, clipping, themes, ASCII output, validation, and existing vertical behavior.

### Changed
- Radio groups defensively copy and validate their options; callers cannot mutate option labels
  through the original array or the read-only options view.

## [1.11.2] - 2026-10-21

### Fixed
- The example's file hyperlink targets the README copied beside the executable on build and publish,
  rather than assuming `README.md` exists in the launch directory.

## [1.11.1] - 2026-10-21

### Fixed
- Ordinary clicks on the example's URI hyperlinks page now open the URL or file using the operating
  system default association while mouse capture is on. This also works when native OSC 8 output is
  unavailable or disabled, including Auto mode in macOS Terminal.app. Native terminal activation still
  uses the terminal's modifier; file activation through the app occurs on the machine running the app.

### Added
- Opt-in `TuiApplication.HyperlinkActivated` event for unmodified left clicks on URI targets in the last
  rendered frame, including wide-character continuation cells and registry-resolved links. The library
  does not launch external processes. Activation happens on release at the pressed cell; drags, modified
  clicks, changed targets, modal interactions, and unmatched releases do not activate. Existing routing
  is unchanged without a subscriber. Mouse capture must be enabled.
- Positive and negative headless regression coverage for application-managed hyperlink activation.


## [1.11.0] - 2026-10-21

### Added
- `StyledText.Link(label, Uri)` and `CellStyle.WithHyperlink(Uri?)` carry absolute HTTP, HTTPS,
  file, and mailto targets through fluent styling, surfaces, panes, wrapping, and clipping. File paths
  can use `new Uri(Path.GetFullPath(path))` for platform-correct encoding.
- Native OSC 8 output in the full-screen, flowing-text, and inline-buffer renderers. Links close
  before newlines and cursor movement and at output boundaries. Stable target-derived OSC IDs associate
  wrapped segments, and target-only changes trigger repainting, including reused registry IDs.
- `HyperlinkMode.Auto`, `Always`, and `Never` on `TuiApplication`, `TerminalRenderer`, and `StyledConsole`.
  Auto uses terminal capability detection and suppresses links for redirected inline output. Always
  supports explicit writers and known-compatible multiplexer sessions. Color and hyperlinks are independent.
- Width-aware Markdown links and autolinks retain URI targets, including nested styles and wrapped labels.
  Relative and unsupported destinations remain readable without terminal hyperlink escapes.
- The example's **URI hyperlinks** tour page, `--links-once`, and `--links-always` demonstrate URL and
  local-file URIs. Shared positive and negative tests cover targets, redraws, boundaries, Markdown,
  encoding, clipping, capability detection, output policies, and host integration.

### Changed
- Hyperlink detection no longer infers OSC 8 support from truecolor support. Auto is conservative for
  unknown terminals, Apple Terminal, GNU screen, and tmux; compatible sessions can opt into Always.
- `Ansi.OpenHyperlink` validates and encodes supported absolute targets and rejects control characters
  and unsafe OSC identifier delimiters. Invalid inputs now throw argument exceptions.
- `StyledText.Style` preserves an existing hyperlink while replacing its visual style. Existing two-argument
  `AnsiText.Render` and `InlineRenderer.ToAnsiLines` overloads retain their previous escape-free plain mode;
  new overloads select hyperlink output independently of color.


## [1.10.0] - 2026-10-14

Most diffs a terminal app shows are not computed locally: they come from git, a code review API, or a patch
file, already in unified form and often covering many files. Most heat maps in software are contribution
calendars the user moves through. This release, the last of the three planned in `archive/NEW_CAPABILITIES.md`, adds
both, and makes `HeatMap` interactive. New behavior is opt-in; the few visible changes are listed under Changed.

### Added
- **`DiffView.FromUnifiedDiff(diff, language)`.** Shows a unified diff produced elsewhere. File headers
  (`diff --git`, `---`, `+++`), hunk headers (`@@ -a,b +c,d @@`), and metadata (`index`, file modes, renames,
  similarity, binary notices, "no newline at end of file") get the new `DiffLineKind` members `FileHeader`,
  `HunkHeader`, and `Meta`, styled by `FileHeaderStyle`, `HunkHeaderStyle`, and `MetaStyle`. Each hunk's extent
  comes from its header counts, so a removed line whose content starts with `-- ` (an SQL or Lua comment) stays a
  removed line. Paths come from `+++` (or `---` for a deleted file), with `a/` and `b/` stripped and git's quoted
  paths unquoted. Plain text, a truncated hunk, and combined diffs render literally; it never throws on content.
  The `+`, `-`, and space markers are always drawn, so a change is never shown by color alone.
- **Files, numbers, search, and paging.** `Files`, `CurrentFileIndex`, `NextFile`, `PreviousFile`, `GoToFile`, and
  `UseFileKeys` (default false) for `]` and `[`. `ShowLineNumbers` adds an old and new line-number gutter
  (`LineNumberStyle`), parsed from hunk headers or computed for two texts. `SetSearch`, `FindNext`,
  `FindPrevious`, `SearchText`, and F3 and Shift+F3, highlighted with `Theme.SearchMatchRole`. `DiffView` is now
  `IScrollExtent` with `ContentHeight`, `ViewportHeight`, `ScrollOffset`, `ScrollBy`, `ScrollToTop`, and
  `ScrollToEnd`; `PageByViewport` (default false) pages by the viewport instead of ten lines. `PlainText` is the
  text to copy, `LineKinds` lists each line's kind, and `UseThemeStyles` (default false) follows the theme.
- **Interactive `HeatMap`.** `IsSelectable` (default false) turns on a selection moved by the arrow keys, Home and
  End, and clicks (`SelectedRow`, `SelectedColumn`, `Select`, `SelectionChanged`, `CellActivated`,
  `SelectionStyle`); `IsFocusStop` (default false) makes it a Tab stop. `LevelCount` (0 for continuous shading, or
  2 to 16) with `LevelGlyphs`, `LevelStyles`, and `LevelOf` draws discrete levels, distinct glyphs keeping the map
  readable without color. `ShowLegend` (`LegendLowText`, `LegendHighText`), `CellWidth` (1 to 4),
  `SpanColumnLabels`, `CellDescription` as a tooltip and with `ShowSelectionDescription` a footer, a visible
  window that follows the selection (`FirstVisibleColumn`), `UseThemeStyles`, and two hooks: `IsCellSelectable`
  for empty slots (`HasSelection`) and `NavigateOverride` for custom movement.
- **`CalendarHeatMap`.** A contribution calendar: weeks as columns, weekdays as rows starting on
  `FirstDayOfWeek`, month names over their weeks, weekday labels (`WeekdayLabels`: `None`, `Alternate`, `All`),
  five levels with a legend, and a footer with `Summary` and the selected day's `DayDescription`. `SetData`
  reduces every key to its day and sums keys on the same day; `ValueOn`, `From`, `To`, `WeekCount`,
  `SelectedDate`, `Select`, `DateSelected`, and `DateActivated` read and drive it. Up and Down move a day
  (wrapping into the next week), Left and Right a week, Home and End to the ends of the range, and the newest week
  shows first on a narrow screen. Names come from `Culture` (invariant by default, for deterministic output).
- **Example.** Two tour pages: "Diffs from git" (a bundled three-file patch with file keys, line numbers, a `/`
  search prompt and F3, and theme styles) and "Activity calendar" (a year of generated commits with day and week
  movement and switches for Monday weeks, weekday labels, ASCII glyphs, and the theme). `--diff-once [--width N]
  [--numbers] [--color]` and `--calendar-once [--ascii] [--width N] [--color]` print them.

### Changed
- **`DiffLineKind` gains `FileHeader = 3`, `HunkHeader = 4`, and `Meta = 5`.** Existing values keep their numbers,
  and only views built with `FromUnifiedDiff` produce the new ones.
- **A focused, scrollable `DiffView` lists "Up/Down Scroll" in the status bar**, because it now implements
  `IKeyHintSource` and `IFocusAware`. Set `ShowKeyHints = false` to keep the 1.9 bar.
- **A click no longer moves focus to a bound widget that cannot take focus**: a disabled or hidden widget, or a
  container with nothing focusable. Before, a click on a disabled `TextField` region focused it; now focus stays
  where it was. This is also what keeps a `HeatMap` that is not selectable from taking focus.

## [1.9.0] - 2026-10-14

A create or settings dialog needs more than labeled fields: headings, a hint under a field, the error shown where
it belongs, Save and Cancel, and a "you have unsaved changes" prompt that goes away when the user puts a value
back. Setup and import screens need a multi-step flow. This release, the second of the three planned in
`archive/NEW_CAPABILITIES.md`, adds both. Everything new is opt-in, so a 1.8 form looks and behaves the same.

### Added
- **Form structure.** `AddSection` draws a heading row that takes no focus and does not shift field indexes
  (`SectionStyle`). `SetFieldHint` draws a wrapped hint under a field (`HintStyle`).
- **Field errors.** `ValidateAll` runs every visible field's validator, and a `TextField`'s own `Validator`, stores
  each error, and returns `FormFieldError` values (`FieldIndex`, `Label`, `Message`) in field order.
  `GetFieldError` and `ClearErrors` read and reset them. With `ShowFieldErrors` (default false) each error is
  drawn under its field in `ErrorStyle` with `ErrorPrefix` (default `"! "`, so it is not conveyed by color alone),
  and it re-checks when the field changes. `ValidationMode` (`OnSubmit` default, `OnLeave`, `OnChange`) decides
  when fields validate on their own. `Validate` is unchanged.
- **Submit and cancel.** `Submit` validates, focuses the first invalid field, and raises `SubmitRequested` only
  when the form is valid; `Cancel` raises `CancelRequested` and leaves the confirmation to the app.
  `SubmitKey` and `CancelKey` (default none; Ctrl+S and Esc are common) bind them, and `ShowButtons` adds a Save
  and Cancel `ButtonRow` (`Buttons`, `SubmitLabel`, `CancelLabel`) that joins the focus order. The form lists
  its keys as hints (`IKeyHintSource`).
- **Labels beside fields and arrow keys.** `LabelPlacement` (`Above` default, `Left`) with `LabelWidth` (0 for
  automatic) puts short fields on their label's row. `ArrowKeysMoveFocus` (default false) moves between fields on
  Up and Down that the field does not use, so a `TextEditor` keeps its arrows.
- **Snapshot dirty tracking.** `DirtyTracking` set to `FormDirtyTracking.Snapshot` makes `IsDirty` true exactly
  while some field differs from its value at `MarkClean`, so typing a character and deleting it leaves the form
  clean and raises `DirtyChanged(false)`. The new `IValueSnapshot` is implemented by `TextField`, `TextEditor`,
  `Checkbox`, `RadioGroup`, `Dropdown<T>`, `ComboBox`, and `CheckList<T>`; `SetFieldSnapshot` covers a custom
  field, and fields without a snapshot fall back to change events.
- **`Wizard`.** A multi-step flow: a header (`HeaderFormat`, default `"Step {0} of {1}: {2}"`), a step list on top,
  on the left, or hidden (`StepListPlacement`) with done, current, and pending glyphs (ASCII on an ASCII theme),
  the step's content, an error row, and Back, Skip, Next or Finish, and Cancel buttons with localizable labels.
  `WizardStep` has `Title`, `Content`, `Optional`, `Validate`, and `IsApplicable` (a step that does not apply is
  skipped both ways and left out of the count). `Next`, `Back`, `Skip`, `GoTo` (with `AllowJumpAhead`), and
  `Cancel` navigate; `StepChanging` can veto a move, and `StepChanged`, `Finished`, and `Cancelled` report.
  Focus lands in the step's content, Tab moves on to the buttons, and pastes reach the focused field.
  `NextStepKey` and `PreviousStepKey` default to Alt+Right and Alt+Left, and `NextStepAltKey` and
  `PreviousStepAltKey` to Alt+F and Alt+B, which macOS Terminal and iTerm2 send for Option+arrows.
- **`WizardModal`.** Hosts a `Wizard` in a dialog that closes when it finishes or is cancelled, so
  `Modal.Completion` resolves to a `WizardOutcome` (`Finished`, `Cancelled`). Esc cancels.
- **Example.** A "Forms and flows" tour page: a settings form with sections, a hint, labels beside the fields,
  errors under each field, Ctrl+S and Esc, buttons, arrow keys, and live snapshot dirty tracking, with F5 to F9
  switching each feature; F4 opens a three-step `WizardModal` with an optional step and a step that an earlier
  answer turns on. The headless tour snapshot now draws open modals.

## [1.8.0] - 2026-10-14

An app that reaches a login screen, a picker, or a list backed by a server soon finds that TUIKit's
`TextField`, `FuzzyList`, and `DataTable` stop short, and replaces them with its own. Armada did, seven times.
This release adds the general capabilities those replacements carried: the editing, prefill, reveal, submit,
limit, and validation a text field needs; the detail, disabled items, checkboxes, and computed results a picker
needs; and paging, load states, and column control for a server-backed table. It is the first of three
releases planned in `archive/NEW_CAPABILITIES.md` (1.9 adds forms and multi-step flows, 1.10 viewers). Everything new
is opt-in where it would change how a 1.7 app looks, which keys it consumes, or how focus moves.

### Added
- **Line-editing keys for `TextField`.** `UseLineEditingKeys` (default false) turns on Ctrl+A and Ctrl+E (start
  and end), Ctrl+U and Ctrl+K (delete to either end), Ctrl+W (delete the word before the caret), and Ctrl+Left
  and Ctrl+Right (move by word). Words are whitespace-separated runs of graphemes. `ConsumesChord` reports
  exactly these chords, so the status bar hides hints the field would swallow.
- **Prefill selection.** `SelectAll`, `ClearSelection`, `IsAllSelected`, and `SelectionStyle`: after
  `field.Value = remembered; field.SelectAll();` the first key or paste replaces the value, Backspace and Delete
  clear it, and caret movement keeps it.
- **Reveal, submit, limit, and validation.** `IsRevealed` and `RevealKey` (default none; Ctrl+R is the common
  choice) show a masked value as typed. `Submitted` is raised on Enter, which is consumed only while a handler is
  attached. `MaxLength` limits typing and pastes in graphemes but never truncates a programmatic `Value`.
  `Validator`, `Validate`, `Error`, `ErrorChanged`, `ValidateOnChange`, and `ErrorStyle` validate the value; the
  field never draws the message itself. The field lists its Show/Hide and Submit keys as hints only when they are
  in use.
- **Paste to the focused widget.** New `IPasteTarget`, implemented by `TextField`, `TextEditor`, `FuzzyList`,
  and `Form` (which forwards to its focused field). `TuiApplication.RoutePasteToFocus` (default false) offers a
  paste outside a modal to the focused field before raising `PasteReceived`. `DialogModal` gains a protected
  `PasteTarget` (default null) that its `HandlePaste` offers pastes to, so a custom dialog with a field accepts
  pastes in one line.
- **`FuzzyList` pickers.** `Detail` draws secondary text after each label (truncated first when narrow) and
  `SearchDetail` matches it. `IsEnabled` lists items that cannot be chosen; navigation and clicks skip them.
  `MultiSelect` adds checkboxes (Space toggles, Ctrl+A checks all) with `CheckedItems`, `IsChecked`,
  `SetChecked`, `CheckedChanged`, `CheckedGlyph`, `UncheckedGlyph`, and a constructor that takes an item
  comparer. `ItemsProvider` computes the items from the query (for a "Create <query>" entry or a lookup), and
  `ProviderFailed` reports a provider that throws. `ItemActivated` is raised on Enter (consumed only with a
  handler) or a double click. `Insert` and `HandlePaste` append to the query, `UseLineEditingKeys` adds Ctrl+U
  and Ctrl+W, and `QueryPrompt`, `QueryStyle`, `NormalStyle`, `DisabledStyle`, `DetailStyle`, `CheckStyle`, and
  `UseThemeStyles` (default false) style it.
- **`DataTable` paging.** `PagingMode` (`None` by default, `Local`, or `Remote`), `PageSize`, `PageSizes`,
  `PageNumber`, `PageCount`, `TotalRows`, `GoToPage`, `NextPage`, `PreviousPage`, `SetPageSize`, and
  `CyclePageSize`. In `Local` mode the table pages the bound rows and every index stays absolute. In `Remote`
  mode the app binds one page at a time with `BindPage`, the table raises `PageRequested` with a
  `DataTablePageRequest` (page, size, offset, and sort column key) for every page move, size change, and sort,
  and `CurrentRequest` gives the first request. With `KeySelector`, marks survive paging (`MarkedKeys`). A
  paging bar (`ShowPagingBar`, `PagingFormat`, `UnknownTotalFormat`, `PagingBarStyle`) reads "Showing 26-50 of
  248. Page 2 of 10." with clickable `<` and `>`. `NextPageKey`, `PreviousPageKey` (default none), and
  `PageAtEdges` add keys.
- **Load states.** `State` (`Ready`, `Loading`, `Error`), `SetLoading`, `SetError`, `ErrorMessage`,
  `LoadingText`, `RefreshingText`, `ErrorFormat`, `ErrorStyle`, and `RetryKey` with `RetryRequested`: an empty
  table that is loading says so instead of showing `EmptyText`, rows being refreshed stay on screen, and a failed
  load shows its message. Any bind returns to `Ready`.
- **`DataTableLoader<T>`.** Answers `PageRequested` and `RetryRequested` with your async load delegate, cancels a
  superseded load, drops late results, marshals table calls through a post delegate such as `app.Post`, and
  turns exceptions into the error state (`ErrorText`, `LoadFailed`). `DataTablePage<T>` carries a page's rows
  and total.
- **Column keys, visibility, and a column cursor.** `DataColumn<T>` gains a keyed constructor (`Key`,
  `HasExplicitKey`), `Visible`, and `CanHide`; `DataTable.Column(key, name, value, sortable)`,
  `SortByColumn(key, ascending)`, `VisibleColumns`, `SetColumnVisible`, `SetVisibleColumns`, and
  `ColumnsChanged` manage them, and `DataTableSortChangedEventArgs.ColumnKey` reports the key.
  `CreateColumnChooser` builds a `MultiSelectModal` of the hideable columns and `ApplyColumnChooser` applies it.
  `ShowColumnCursor` (default false) lets Left and Right move a focused column (`FocusedColumn`,
  `FocusedHeaderStyle`), and `SortKey` and `ReverseSortKey` sort by it from the keyboard.
- **Example.** Three tour pages: "Text fields that log in" (a sign-in form with a selected remembered user, a
  token with Ctrl+R reveal, validation, and F5 to F9 switching each feature), "Pickers" (detail, a disabled
  package, checkboxes, and a "Create <query>" provider), and "Server-backed tables" (a simulated 1,000-row
  server with a 300 ms delay, a fail-next-load key, retry, marks across pages, a column chooser, a column
  cursor, and a local mode). The tour now gives a focused text-entry demo first refusal on the keys it would
  type, and routes pastes to it.

### Changed
- **A masked `TextField` draws one mask character per grapheme** instead of one per UTF-16 code unit, so an
  emoji in a password shows as one `*`, and the caret lands under the right cell.
- **`FuzzyList` Backspace removes the last grapheme** instead of the last UTF-16 code unit, so it never leaves
  half a surrogate pair in the query.
- **`FuzzyList` implements `ITextEntry`**, so the key-hint resolver stops advertising single-letter shortcuts
  while a focused list would type them into its query.
- **A focused `FuzzyList` lists "Up/Down Move" in the status bar**, because it now implements
  `IKeyHintSource`. Set `ShowKeyHints = false` to keep the 1.7 bar.
- **`FuzzyList` Down on an empty list keeps the selection at 0** instead of setting it to -1 internally; no
  public member reported the difference.

## [1.7.0] - 2026-10-14

1.6 gave TUIKit a width-aware Markdown engine and a `MarkdownView` to show it, but the view was only a display
surface: a keyboard user could not scroll it, it had no search, it ignored the theme, and it could not follow
a growing document. The first app to adopt it kept its own viewer for exactly those reasons. This release
finishes the view and moves the general pieces that app wrote on top of TUIKit into the library. New behavior
is opt-in wherever turning it on would change how an existing 1.6 app looks or moves focus.

### Added
- **Keyboard scrolling for `MarkdownView`.** The view is now `IFocusable`, `IFocusStop`, `IFocusAware`, and
  `IKeyHintSource`. Up and Down move a row, PageUp and PageDown move a page (the viewport minus one row), and
  Home and End jump to the ends. A key is consumed only when it moved the view or the document is taller than
  the viewport, so a short help page never swallows keys its container wants. `IsFocusStop` (default false)
  makes it a Tab stop; `ShowKeyHints` (default true) lists the keys while it is focused and scrollable.
  `ScrollBy`, `ScrollToTop`, `ScrollToEnd`, `ViewportHeight`, and `IsFocused` let an app drive it with its own
  bindings.
- **Theme-following Markdown.** `MarkdownStyles.FromTheme(theme, includeBackgrounds)` can drop the theme's
  backgrounds, so Markdown inside a dialog, a selected row, or a sidebar no longer paints stripes of the main
  background. `MarkdownRenderOptions.WithTheme(theme)` applies those styles and, on a theme with ASCII
  borders, the ASCII glyphs, while keeping layout settings and the styles a theme does not define (strong,
  emphasis, strikethrough, table first column and cells). `MarkdownView` is `IThemeable`; with
  `UseThemeStyles` (default false) it follows the app theme, always derived from the caller's own options so
  switching back from an ASCII theme restores the original glyphs.
- **`MarkdownRenderer.StreamingPrefix(received)`.** Returns the part of a still-arriving reply that is safe to
  lay out: a half-received table row is held back until its newline arrives, and a table header until its
  delimiter row arrives, so a table never shows short cells or flashes as text. It is the rule
  `StreamingTranscript` uses, now public for apps that stream into their own widgets.
- **Search in `MarkdownView`.** `SetSearch`, `FindNext`, `FindPrevious`, and `SearchText`, with the same
  matching as `Pane`: case-insensitive over the rendered text, so it finds what the user sees rather than
  Markdown syntax, wrapping in both directions. While a term is set, F3 and Shift+F3 step through matches.
  `Pane.SearchText` reports a pane's active term.
- **`Theme.SearchMatchRole`.** A named style for search highlights, registered by the built-in themes with the
  existing black-on-yellow; `HighContrast` also underlines it. `Pane` is now `IThemeable` so its highlight
  follows the role; nothing else about a pane changes with the theme.
- **Tail-follow for `MarkdownView`.** `TailFollow` has the same type and contract as `Pane.TailFollow`. A new
  view uses `TailFollowMode.Never`. With `FollowAtBottom` or `AlwaysFollow`, a growing document stays at its
  end, rows that arrive while the user has scrolled up are counted on a "new below" indicator, and a click on
  the indicator returns to the end. A resize is never counted as new content.
- **`MarkdownLayoutCache`.** Caches laid-out Markdown by text, width, and options instance for apps that draw
  many Markdown blocks in their own widgets. Least-recently-used eviction at `Capacity` (default 256), one
  width at a time so resizing leaves no stale copies, thread-safe, with `GetRowsAsync`.
- **Example.** The "Markdown that fits" tour page follows the theme, searches with a `/` prompt and F3, and can
  grow live with tail-follow on; a new "Markdown in your own widgets" page draws a message list through
  `MarkdownLayoutCache`; the harness streams its reply a few characters at a time through `StreamingPrefix`
  and shows what is held back; `--markdown-once --theme dark|light|contrast` prints the sample through
  `WithTheme`; and `--tour-once --keys` feeds one key per frame.

### Changed
- **Mouse wheel and `ScrollOffset` clamp at once on `MarkdownView`.** After a render, scrolling past the end
  stops at the last page instead of at the next render, so the first wheel-up after a burst of wheel-down
  moves the view. Before the first render the value is stored as given, as before.
- **A click focuses a `MarkdownView` bound directly to a region.** Because the view is now focusable, a press
  on it moves region focus to it, as for `DiffView`. Wheel events never move focus.
- **Region auto-focus skips non-stops.** `TuiApplication.Bind` no longer gives initial focus to a widget whose
  `IsFocusStop` is false; it still joins the focus order for clicks and `Focus`. Without this, binding a
  `MarkdownView` region first would have moved initial focus in existing apps.
- **`StreamingTranscript` holds a table header until its delimiter row.** A header now appears together with
  its delimiter row instead of one line earlier as text. A partial line indented four or more spaces before a
  `|` (an indented code line) now streams as it arrives instead of being held back.
- **`Theme.HighContrast` underlines search matches** in `Pane` and `MarkdownView`, so a match differs by
  attribute as well as color. Other themes render `Pane` search highlights exactly as before.

## [1.6.0] - 2026-10-14

TUIKit has rendered Markdown since 1.0, but one source line at a time and without knowing the width, so the
output that language models produce most (GFM tables, nested lists, wrapped quotes) came out misaligned or
lost its indent. This release adds a second engine that parses the whole block and lays it out at a known
width, with every visual choice set by the caller at render time. Everything is additive: the 1.5.0
line-by-line renderer and every existing default are unchanged.

### Added
- **Width-aware Markdown rendering.** `MarkdownRenderer.Render(markdown, width)` and
  `Render(markdown, width, MarkdownRenderOptions)` parse the block (ATX and setext headings, paragraphs with
  hard breaks, fenced code with a language, nested quotes with lazy continuation, nested ordered,
  bullet, and task lists, loose and tight, GFM tables with alignment and escaped pipes, thematic breaks) and
  lay it out so no row is wider than the width. Inline parsing nests emphasis and strong, and handles code
  spans of any backtick run, links (`text (url)`), images, autolinks, strikethrough, intraword underscores,
  and backslash escapes. Malformed Markdown renders literally and never throws. `RenderAsync` checks a
  `CancellationToken` between blocks; `MeasureWidth` returns the natural width, so a modal or column can be
  sized from content.
- **Tables sized from content.** Columns take their natural width when the table fits. When it does not,
  each column starts at its longest word and the spare space goes to the smallest shortfalls first, so keys,
  numbers, and status words stay on one line while the widest prose column wraps. When even the minimums do
  not fit, or a row would wrap past `MarkdownTableOptions.MaxRowLines` (default 4), `MarkdownTableFallback`
  decides: `Stack` (the default) renders `Header: value` records, `Shrink` keeps a hard-wrapped grid, `Clip`
  keeps the minimums and cuts.
- **`MarkdownRenderOptions`.** `MaxWidth`, `MinWidth`, `Overflow` and `CodeOverflow` (`MarkdownOverflow.Wrap`,
  `Truncate`, `Clip`), `Ellipsis`, `BlockSpacing`, `ShowHeadingMarkers`, `BulletGlyphs`, `ListIndent`,
  `TaskOpenGlyph`, `TaskDoneGlyph`, `QuotePrefix`, `RuleGlyph`, `RuleWidth`, `CodeIndent`, `ShowCodeLanguage`,
  `SyntaxHighlighting`, `FillCodeBackground`, `ShowLinkUrls`, `Clone()`, and an all-ASCII preset
  (`MarkdownRenderOptions.Ascii()`).
- **`MarkdownTableOptions`.** `Glyphs`, `ShowOuterBorder`, `ShowHeaderSeparator`, `ShowRowSeparators`,
  `CellPadding`, `MinColumnWidth`, `MaxColumnWidth`, `MaxRowLines`, `CellOverflow`, `Fallback`, `Expand`,
  and `Clone()`.
- **`MarkdownTableGlyphs`.** The eleven border characters, with `Light`, `Rounded`, `Heavy`, `Double`,
  `Ascii`, and `None` presets, `FromBorderStyle(BorderStyle)`, and a constructor for custom sets.
- **`MarkdownStyles` additions.** `Strong`, `Emphasis`, `Strikethrough`, `Link`, `LinkUrl`, `CodeLanguage`,
  `TableHeader`, `TableFirstColumn`, `TableCell`, `TableBorder`, and `Clone()`. `FromTheme` derives the new
  link, code-language, and table styles from the theme.
- **Reflowing Markdown in panes.** `Pane.WriteMarkdown(markdown)` and `WriteMarkdown(markdown, options)` commit
  a block that is laid out at the pane's width each time it renders, so it reflows on resize.
  `PaneLineHandle.UpdateMarkdown` replaces a block's source (to stream into it) and keeps or replaces its
  options. A block counts as one line for scrollback and the new-below indicator; `MaxLineLength` applies to
  each source line; `SnapshotPlainLines` expands a block into its rows.
- **`MarkdownView`.** A widget that lays its Markdown out at its own width, scrolls with `ScrollOffset` or the
  wheel, and reports `ContentHeight` (`IScrollExtent`).
- **Streaming.** `StreamingTranscript.RenderOptions` (null by default) streams each block into one reflowing
  Markdown block and holds back a half-received table row until its newline arrives.
- **Example.** A "Markdown that fits" tour page that changes borders, width, cell overflow, fallback, and a
  key-column style live; the harness transcript streams a reply with a table as one reflowing block; and
  `--markdown-once [--width N] [--ascii] [--color]` prints the sample at any width.

## [1.5.0] - 2026-10-05

The first large app to adopt all of 1.4.0 still had to keep its own code in a few places, and each
place was a limit any TUIKit app reaches past a few panes: a focused frame that broke into mixed
glyphs where it met a neighbour, toasts that never coalesced because the caller built a fresh lambda
each time, a focus audit that needed the process's only terminal slot, and key hints that advertised
keys a text field swallowed. This release fixes those limits and adds the container that framed
screens kept writing by hand. Everything is additive; the defaults that change are listed under
"Changed".

### Added
- **Framed screens.** `FramedStack` lays out child panes along one axis and frames each of them,
  with neighbours sharing one border line and the focused pane drawn whole in the focus style.
  Children are sized with `StackSize.Fixed`, `StackSize.Weighted`, and `StackSize.Min` (`StackSizeKind`);
  when the minimums do not fit, children are dropped from the end and skipped by focus. A stack nested
  in a stack joins its lines with the parent's, so stacks form a grid. `Overlay`, `OverlayRect`, and
  `OverlayTitle` show a drawer that takes focus and the focused frame; a click outside closes it.
  Clicks focus the child under the pointer and reach it in its own content coordinates
  (`ContentRectOf`). Focus runs on an inactive `FocusScope`, and the focused child's own key hints
  reach the resolver through the focus path.
- **Whole focused frames.** `JoinMode` (`Merge`, `OverlayWhole`, `None`), a
  `SurfaceExtensions.DrawJoinedBox` overload that takes it, and `FocusFrameOptions.FocusedJoinMode` and
  `UnfocusedJoinMode`. `OverlayWhole` draws every cell of the outline in the box's own weight, so a
  heavy focused frame shows only heavy glyphs (`┳`, never `┱`) and stays connected to its neighbours.
- **Frame geometry and titles.** `FocusFrame.ContentRect`, `OuterRect`, and `UsesGutter` say where
  framed content goes at every size. `TitleAlignment` (`Left`, `Center`, `Right`) with
  `FocusFrameOptions.TitleAlignment` and `TitleInset`, and `DrawBox`/`DrawJoinedBox` overloads that
  take them.
- **Gutter fallback.** `FocusFrameOptions.FocusedGutterGlyph` (with `GutterGlyph` kept as an alias),
  `AsciiFocusedGutterGlyph`, `UnfocusedGutterGlyph`, `AsciiUnfocusedGutterGlyph`, and
  `MinimumGutterWidth`. Below it a pane keeps all its columns for content and shows focus by a reverse
  first column (`FocusFrame.ApplyNarrowFocus`, applied by `SplitView` and `FramedStack`).
- **Dialog focus styles.** `DialogModal.FocusedBorderStyle`, `FocusedTitleStyle`, `UseThemeFocusStyles`,
  and `ApplyFocusTheme`, so the topmost dialog can use the same focus color as regions. The host hands
  its theme to dialogs it shows.
- **Focus repair.** `FocusScope.RepairFocus` and `AutoRepair` move focus off a child that became
  hidden, disabled, removed, or empty; `TuiApplication.AutoRepairFocus` runs it for every scope on the
  focus path at the start of each frame and moves the region ring off a region whose widget is hidden
  or empty. `IFocusStop` and `FocusScope.IsTabStop` mark children that are enabled and focusable but
  not Tab stops. A `FocusScope(bool startsActive)` constructor builds a scope that sends no focus
  notifications until it is entered.
- **Headless apps that share the process.** `ISharedTerminalBackend` and
  `HeadlessBackend.ClaimsTerminal`: an application on a backend that does not claim the terminal can
  start beside others, skips the Ctrl+C and process-exit handlers, and stays out of the process-wide
  session telemetry. The focus path is rebuilt after every frame, so `CurrentFocusPath` is fresh right
  after rendering.
- **Key hints for real text fields.** `ITextEntryKeys` (`ConsumesChord`, `LeaveHint`), implemented by
  `TextField` and `TextEditor`, hides hints for keys a field consumes and gives each field its own leave
  hint. `KeyHint.WhileTyping` and `WithTypingAlternative` keep a hint while typing or swap it (`?` Help
  becomes `F1` Help). `IKeyHintSourceOptions` with `KeyHintOrder` (`InnerFirst`, `OwnFirst`) and
  `Exclusive` order and limit sources. `StatusBar.RightText`, `RightTextStyle`, and `ReservedHint`.
- **Tabs.** `TabStrip`, the strip of `TabView` on its own, for apps that host tab content themselves.
  `TabPrefix`, `TabSuffix`, `TabFocusPrefix`, and `TabFocusSuffix` on both (`TabView.TabFocusMarker`
  stays as shorthand for the focus prefix), so bracket markers keep tab positions stable.
- **Toasts.** `NotificationAction.Key`, `NotificationOptions` (with `CoalesceKey`) and matching
  `NotificationCenter.Add` and `TuiApplication.Notify` overloads, `NotificationCenter.CoalesceBy`
  (`CoalesceMatch`), `ShowSeverityLabels` and `SeverityLabels`, `InvokeLatestAction` (and
  `TuiApplication.InvokeLatestNotificationAction`), `TopOffset`, and `Notification.CoalesceKey`.
- **Tail-follow.** `TailFollow.OnContentRemoved` lowers the "N new below" count, and
  `PaneLineHandle.Remove` calls it for counted lines; `TailFollow.OnJumpedAway` lets custom scrolling
  widgets report a deliberate jump.

### Changed
- Joined focused frames are drawn whole (`FocusedJoinMode = OverlayWhole`): where a focused frame
  shares a line with a neighbour you now see a single-weight junction such as `┳` instead of the mixed
  `┱`. Set `FocusedJoinMode = JoinMode.Merge` for the 1.4.0 output.
- The ASCII focused gutter is `#` instead of `|`, and an unfocused gutter writes its column (a space by
  default) instead of leaving whatever was there.
- Toasts coalesce when their actions match by key or label, not only by instance. Two toasts with the
  same text whose actions target different items now merge, and only the newest target survives; give
  those actions distinct keys, or set `CoalesceBy = CoalesceMatch.ContentAndActionInstances`.
- Focus is repaired after layout: focus resting on a hidden, disabled, or emptied child moves to a
  sibling, Tab no longer lands on an empty `FocusScope`, and the host leaves a region whose widget is
  hidden or empty. Set `FocusScope.AutoRepair` or `TuiApplication.AutoRepairFocus` to false for 1.4.0.
- `TextField` and `TextEditor` hints hide the non-printable keys they consume (Enter and the arrows in
  an editor; Backspace, Delete, Left, Right, Home, and End in a field), so a bound status bar shows fewer
  hints while typing.
- `FocusFrameOptions.GutterGlyph` rejects a glyph that is not exactly one cell wide, and null raises
  `ArgumentNullException` (still an `ArgumentException`).

## [1.4.0] - 2026-10-05

Usability you can see, drawn from what a large client (Armada's terminal UI) had to build for
itself: focus that is always visible, key hints that follow focus, streaming views that do not fight
the reader, clickable areas inside custom rows, repeated toasts that coalesce, and real mouse input
and focus checks for tests. Everything is general purpose and additive; defaults keep the 1.3.0
behavior except where noted under "Changed".

### Added
- **Visible focus.** `TuiApplication.HighlightFocusedRegion` (off by default) draws every bordered
  region's border with heavy lines in the focus style while it holds focus, plus a title marker;
  `RegionBuilder.WithFocusedBorder` (and `Region.FocusedBorder`) opts in a single region. The border
  is reserved in both states, so focus never shifts content, and focus differs by glyph as well as
  color (`BorderStyle.AsciiHeavy` under ASCII borders). `FocusFrame` draws the same treatment for
  custom widgets and sub-panes, configured by `FocusFrameOptions` (focused and unfocused border,
  title marker, narrow-space gutter fallback); `TuiApplication.FocusFrameOptions` configures the
  host's. `SplitView.ShowPaneFrames` (with `FocusedFrameStyle`, `FrameStyle`, `AsciiFrames`,
  `FrameOptions`) frames each pane and highlights the focused one. New theme roles
  `Theme.FocusBorderRole`, `FocusTitleRole`, `TabFocusedRole`, and `InlineButtonHoverRole` are
  registered on `Dark`, `Light`, and `HighContrast`, and a `SurfaceExtensions.DrawBox` overload takes
  a separate title style.
- **Joined frames.** `SurfaceExtensions.DrawJoinedBox` draws a box that joins box lines already on
  the surface: shared edges and nested boxes meet in the right tee, corner, and cross glyphs (light,
  heavy, double, their mixes, and ASCII), and the box drawn last wins a shared line, so the focused
  frame stays whole. `IReadableSurface` (on `BufferSurface` and `SurfaceView`) lets drawing read cells
  back. `FocusFrameOptions.JoinBorders` joins focus frames, letting `SplitView` pane frames share the
  divider line, and `TuiApplication.JoinRegionBorders` joins regions laid out to overlap by one cell.
- **Dialogs and overlays.** `DialogModal.Border` and `FocusedBorder` (drawn while the dialog is
  topmost), public `DialogModal.ContentBounds` and new `FrameBounds`, and ASCII dialog borders under
  ASCII themes for the built-in dialogs. `Modal.IsTopmost`, maintained by `ModalStack`.
  `TuiApplication.GetRegionBounds` and `GetRegionContentBounds` give a `RenderOverlay` callback (which
  runs after every region and widget) the geometry to draw its own decorations.
- **Hidden widgets are not focus stops.** `IHideable.IsVisible` removes a widget from focus traversal
  everywhere `FocusScope.IsFocusable` is consulted (the host ring, `FocusScope`, `FocusManager`, and the
  built-in containers); `ButtonRow` reports hidden while empty. `FocusAuditProblemKind.InvisibleStop`
  reports focus resting on a hidden widget or an off-screen region.
- **Focus path.** `FocusPath` (region, nodes from the region's widget to the focused leaf, `Leaf`,
  `Depth`, `Contains`, `Build`), `TuiApplication.CurrentFocusPath`, and
  `TuiApplication.FocusPathChanged`, raised for moves inside containers as well as between regions.
  `IFocusPathNode.FocusedChild` exposes each step; `FocusScope`, `TabView`, `SplitView`,
  `ScrollView`, `Collapsible`, `Form`, and `ButtonRow` implement it.
- **TabView focused tab.** `TabView.StripFocusStop` makes the tab strip its own focus stop (Left and
  Right switch tabs there; Tab, Down, or Enter enter the content; Shift+Tab returns), and
  `IsStripFocused`, `FocusedTabStyle`, and `TabFocusMarker` show whether arrows will switch tabs or
  move inside the content. Clicking a tab focuses the strip; clicking the content focuses it.
- **Key hints that follow focus.** `KeyHint`, `IKeyHintSource`, and `KeyHintResolver` merge hints
  from the focused leaf outward, then application hints and `CommandRegistry` commands
  (`AddAppHint`, `AddCommands`), with the innermost description of a key winning, `Priority`
  ordering, and `MaxHints`. While a text widget takes typed text (`ITextEntry.AcceptsText`, on
  `TextField`, `TextEditor`, and `ComboBox`), keys that would type a character are hidden
  (`HideTypingChords`, `KeyChord.InsertsTextWhenTyping`) and `LeaveTextHint` leads.
  `TuiApplication.BindKeyHints` binds a `StatusBar` (new `StatusBar.HintSource`); its fixed hints stay
  pinned at the end. `ListView`, `DataTable`, `TabView`, and `TextEditor` describe their real keys.
- **Tail-follow scrolling.** `TailFollow` and `TailFollowMode` (`FollowAtBottom`, `AlwaysFollow`,
  `Never`): only a viewport move away from the bottom stops following, never a selection change;
  reaching the bottom, End, or `ReturnToTail` resumes; `IndicatorText`, `IndicatorFormat`, and
  `ShowIndicator` drive a "N new below" marker. `Pane.TailFollow` exposes the pane's scroll lock,
  and the pane now draws the marker and returns to the bottom when it is clicked.
  `ListView.TailFollow` (opt-in) plus `ListView.Append` and `AppendRange`, which keep the selection.
- **Inline click regions.** `ClickRegionMap<TAction>` and `ClickRegion<TAction>` record clickable
  areas while a custom widget renders and turn a click into its action (`Invoked`, `HitTest`, hover
  tracking); recording in drawing coordinates keeps clicks right when content scrolls.
  `InlineButton` draws `[Label] key` buttons, never half a button, and `InlineButtonStyle` styles them
  (`FromTheme`).
- **Notification coalescing.** `NotificationCenter.CoalesceRepeats` merges a raise identical to a
  toast still on screen (same severity, text, title, and action instances) into that toast:
  `Notification.RepeatCount` increments, the timeout restarts from
  `Notification.LastRaisedAtMilliseconds`, the toast moves to newest and becomes unread, and
  `RepeatSuffixFormat` (default `" (x{0})"`) shows the count. `NotificationHistoryModal` shows it too.
- **Testing.** `MouseSequenceEncoder` and `HeadlessBackend.FeedMouse`, `FeedClick`,
  `FeedDoubleClick`, `FeedWheel`, `FeedMove`, and `FeedDrag` send real SGR mouse input through the
  parser, hit map, click synthesis, and focus-on-click. `WidgetTester` gains `Mouse`, `Click`,
  `DoubleClick`, `Wheel`, `Move`, `Drag`, `LastMouseHandled`, and `CellAt`.
  `TuiApplication.CaptureFrame` (and `TerminalRenderer.CopyLastFrame`) return the last frame as cells.
  `FocusAudit`, `FocusAuditOptions`, `FocusAuditResult`, `FocusAuditProblem`, and
  `FocusAuditProblemKind` sweep Tab and Shift+Tab over an application and report invisible focus,
  Tab traps, rings that do not close, asymmetric traversal, layout shifts, and stops with no
  focusable leaf.
- **Telemetry.** `tuikit.notifications.coalesced` (by severity) and `tuikit.click_regions.invoked`.
- **Example.** Four guided-tour pages ("Focus you can see", "Keys follow focus", "Streaming without
  losing your place", "Clickable rows") and a region-based focus showcase (`--focus`, with
  `--focus-once` and `--focus-audit-once` for headless runs). The `tuikit-app` template references
  TUIKit 1.4 and starts with framed regions and a bound status bar.

### Fixed
- A focused, empty `TextField` drew its caret as a blank over the first letter of its placeholder;
  the letter now shows under the caret.

### Changed
- **Toasts coalesce by default.** `NotificationCenter.CoalesceRepeats` defaults to true, so raising
  the same toast while it is showing refreshes it with a count instead of stacking a duplicate, and
  `Add` returns the existing notification. Set it to false for the 1.3.0 stacking. A toast's expiry is
  measured from `LastRaisedAtMilliseconds`, which equals `CreatedAtMilliseconds` until a repeat.
- **Panes draw the "N new below" marker** on their last row while scrolled up with new lines waiting;
  set `pane.TailFollow.ShowIndicator = false` to hide it. Scrolling up a pane whose content fits its
  height no longer detaches it, since there is nothing to scroll.
- **Focus traversal skips what the user cannot see.** Tab no longer lands on a widget whose region is
  missing from the current layout or has no room on screen, or on a widget that reports
  `IHideable.IsVisible` false.
- With `HighlightFocusedRegion` on, the focused region draws plain while a modal is open, so only the
  dialog reads as focused.
- `CommandPaletteModal`, `KeyHelpModal`, and `NotificationHistoryModal` draw an ASCII border when a
  theme with ASCII borders is applied to them.
- Toast click handling now runs on `ClickRegionMap`; behavior is unchanged.

## [1.3.0] - 2026-10-04

Widget, focus, theming, and notification upgrades driven by a large dashboard-parity client. All
changes are additive; defaults keep the 1.2.1 behavior except where noted under "Changed".

### Added
- **Hierarchical focus.** `IFocusContainer` (focus scopes that move focus within themselves and
  bubble out at either end), `FocusScope` (a reusable nested focus ring), and container support in
  `FocusManager` (`Wrap`, `CanFocus`, `MoveFocus`, `FocusEdge`) and in the host's region focus ring
  (entering a container focuses its first or last descendant). `TabView`, `SplitView`, `ScrollView`,
  and `Collapsible` gain `ForwardKeys` (off by default) to route keys to their children; `TabView`
  and `ScrollView` gain `ForwardMouse` (on); `SplitView` gains pane focus, `ResizeModifiers`,
  divider dragging, and `DividerStyle`; `TabView` gains `ActiveTabChanged`, `TabNames`,
  `ActiveContent`, and `SetTabName`; `Collapsible` gains `ExpandedChanged`, a header focus stop, and
  configurable markers.
- **Change events.** `ValueChangedEventArgs<T>` and `IChangeNotifier`. `ListView.SelectionChanged`
  and `ItemActivated`, `DataTable.SelectionChanged`/`MarkedChanged`/`SortChanged`/`RowActivated`,
  `TextField.ValueChanged`, `TextEditor.TextChanged`, `Checkbox.CheckedChanged`,
  `RadioGroup.SelectionChanged` (with a settable `SelectedIndex`). Events fire for programmatic sets
  too, and only when the value changed.
- **Disabled and read-only state.** `IEnableable` (`IsEnabled`) on `ListView`, `DataTable`,
  `TextField`, `TextEditor`, `Checkbox`, `RadioGroup`, and the new controls; disabled widgets dim,
  ignore input, and are skipped by focus traversal. `TextField.IsReadOnly`/`Placeholder` and
  `TextEditor.IsReadOnly`.
- **DataTable.** Public `DataColumn<T>` with fixed `Width`, `Weight`, `MinWidth`, `Alignment`,
  typed `Comparer`/`SortKey`, and per-cell `CellStyle`; `RowStyle`; stable typed sort with header
  indicators (`ShowSortIndicator`), header-click sorting, `SortLocally = false` for server sorting,
  `SortByColumn(index, ascending)`, `ClearSort`; multi-select (`MultiSelect`, Space, Shift+Up/Down,
  Ctrl+A, Escape, mark column, `MarkedRows`, `SetMarked`, `MarkAll`, `ClearMarks`); `KeySelector` to
  keep the selection and marks across `Bind`; `EndReached` paging hook; `EmptyText`; `Select`;
  `InactiveHighlightStyle`; cell-width (CJK-safe) layout.
- **Controls.** `Button`, `ButtonRow` (wraps onto several lines), `Dropdown<T>`, `ComboBox`,
  `ContextMenu` (positioned popup menu modal), `Tooltip` plus `ITooltipProvider` and host tooltips
  (`ShowTooltips`, `TooltipDelayMilliseconds`), `Badge`/`BadgeVariant`.
- **Form.** Hidden rows (`SetFieldVisible`), disabled rows (`SetFieldEnabled`), dirty tracking
  (`IsDirty`, `DirtyChanged`, `MarkClean`, `TrackChanges`), `AddCheckbox`, `GetField`,
  `SetFieldLabel`, label styles, `WrapFocus` for nesting.
- **Theme-aware widgets.** `IThemeable`, `ThemeApplier`, `TuiApplication.ApplyThemeToWidgets` (off
  by default) to push the theme into bound widgets, modals, toasts, and tooltips on bind and on
  every theme change. `Theme.Resolve`, `Theme.HasStyle`, and role names for Markdown, toasts, and
  buttons. `MarkdownStyles` (`Default`, `FromTheme`) and `MarkdownRenderer.Render(markdown, styles)`.
- **Notification center.** `History` (bounded by `HistoryLimit`), `UnreadCount`, `MarkAllRead`,
  `Dismiss`, `DismissLatest`, `DismissAll`, `Remove`, `ClearHistory`, `Changed`; titles and
  `NotificationAction` buttons; wider and multi-line toasts (`ToastWidth`, `MaxToastLines`),
  `ShowDismissButton`, `DismissOnClick`, themeable severity styles; clickable toasts routed by the
  host before widgets; `NotificationHistoryModal` and `TuiApplication.ShowNotificationHistoryAsync`;
  `TuiApplication.Notify(text, severity, title, timeout, actions)`.
- **Streaming Markdown.** `StreamingTranscript.RenderMarkdownWhileStreaming` (on) renders each
  completed line once and only re-renders the trailing partial line; `Styles`;
  `MarkdownRenderer.RenderLine` for incremental rendering; `PaneLineHandle.Remove`.
- **Performance.** `Pane` caches wrapped rows per line and width and materializes only the visible
  window. `TuiApplication.IdleFps`, `IdleAfterMilliseconds`, `IsIdle`, and `RequestRender` throttle
  frame composition while the session is quiet (off by default).
- **Cell-width text.** `TextFit` (`Width`, `Truncate`, `Ellipsize`, `PadLeft`, `PadRight`, `Center`,
  `Slice`, `ColumnOf`, `IndexAtColumn`, `NextBoundary`, `PreviousBoundary`).
- **Command palette and key help.** `CommandPaletteModal`, `KeyHelpModal`/`KeyHelpEntry`,
  `TuiApplication.ShowCommandPaletteAsync` and `ShowKeyHelpAsync`.
- **Charts.** `LineChart.AddSeries` (multi-series on one scale, legend, fixed `Minimum`/`Maximum`),
  `BarChart.AddStacked` with `SegmentColors`/`SegmentGlyphs` and `ValueFormatter`, `ColumnChart`
  (vertical stacked or grouped series), `ChartSeries`.
- **Testing.** `KeySequenceEncoder` and `HeadlessBackend.FeedKey` encode any key (F1-F12, modified
  arrows, Ctrl and Alt chords) for headless input.
- `DialogModal.ContentBounds` for mouse hit-testing in derived modals.
- **50 more ASCII-art fonts** (`AsciiFontLibrary.Default` now has 134). These are the fonts from
  patorjk TAAG's curated Featured, ANSI, and TOIlet lists that TUIKit lacked, including
  `Isometric1`-`Isometric4`, `Epic`, `StarWars`, `Alpha`, `Electronic`, `Elite`, `ThreeDAscii`,
  `Emboss`, and `Circle`. TAAG's two featured TheDraw fonts, `FateGate` and `Bleach`, are included
  as monochrome FIGlet conversions that match TAAG's plain-text output. `Efti Wall` is left out
  because its header claims copyright without granting permission (see `REMOVED.txt`).

### Fixed
- **FIGlet endmarks.** `FigletFontLoader` now handles endmarks the way FIGlet does: it ignores
  trailing whitespace and reads the endmark from the end of each line. Before, it took one endmark
  from the first glyph line for the whole file. As a result, 14 built-in TOIlet fonts (`Mono9`,
  `Mono12`, `Ascii9`, `Ascii12`, the `Small` and `Big` variants of those, `Future`, `FutureSmooth`,
  `FutureThin`, and `SmallBraille`) drew stray `@` columns or repeated letters.

### Changed
- **Modals closed without input are pruned.** `ModalStack` drops closed modals whenever it is
  queried, routed to, or rendered, so a modal closed from a posted callback no longer stays drawn or
  swallows the next key. Calling `RemoveClosed` remains harmless.
- **Cell-width math everywhere.** `DataTable`, `Table`, `TabView`, `MenuBar`, `FuzzyList`,
  `BarChart`, `BoxPlotChart`, `HeatMap`, `MultiProgress`, `KeyBindingEditor`, `FileBrowser`,
  `Checkbox`, `MessageModal`, `DialogModal`, and toasts measure terminal columns instead of
  `string.Length`, so CJK and emoji text no longer misalign.
- **TextField and TextEditor** edit by grapheme cluster, place the caret by column, and scroll long
  values horizontally (previously text past the right edge was cut off and unreachable).
  `TextEditor.ConsumeUnboundControlKeys` (default true, the old behavior) can let unbound Ctrl chords
  through. Word wrap breaks by cell width.
- **Mouse forwarding.** `TabView` and `ScrollView` forward mouse events (other than the scroll wheel)
  to their content; set `ForwardMouse = false` for the old behavior. A left press on a `SplitView`
  divider now starts a drag.
- **DataTable header.** A sorted column shows an indicator and a click on a sortable header sorts
  (set `ShowSortIndicator` and `SortOnHeaderClick` to false for the old behavior). Local sorts are
  stable and re-applied after `Bind`.
- `StreamingTranscript` renders Markdown while streaming instead of one collapsed live line (set
  `RenderMarkdownWhileStreaming = false` for the old behavior). The finalized output is unchanged.
- `Checkbox`, `Form`, `TabView`, `SplitView`, `ScrollView`, and `Collapsible` implement
  `IFocusAware`; their default focused styles leave the rendering unchanged.

## [1.2.1] - 2026-10-03

Dependency maintenance release. No public API or behavior changes.

### Changed
- **Library dependencies (`netstandard2.0` only).** `Microsoft.Bcl.AsyncInterfaces`,
  `System.Diagnostics.DiagnosticSource`, and `System.Threading.Channels` 10.0.11 -> 10.0.12.
- **Test dependencies.** Touchstone (`Core`, `Cli`, `XunitAdapter`, `NunitAdapter`) 0.1.12 -> 0.2.0,
  `Microsoft.NET.Test.Sdk` 18.9.0 -> 18.10.1, `coverlet.collector` 10.0.1 -> 10.1.0, `NUnit`
  4.6.1 -> 5.0.0, `NUnit.Analyzers` 4.14.0 -> 4.15.0, `NUnit3TestAdapter` 6.2.0 -> 6.3.0. All 615
  suite descriptors pass under the console, xUnit, and NUnit runners on `net8.0` and `net10.0`.

## [1.2.0] - 2026-10-02

Built-in observability. TUIKit now emits metrics and traces through the BCL
`System.Diagnostics.Metrics.Meter` and `System.Diagnostics.ActivitySource`, both named `TUIKit`. It
has no exporter or SDK dependency, and its cost is near zero when nothing subscribes. See
[TELEMETRY.md](TELEMETRY.md) for the full catalog.

### Added
- **`TUIKit.Diagnostics.TuiKitTelemetry`.** The process-wide `Meter` and `ActivitySource`, plus
  `Enabled` (master switch, default `true`) and `TraceFrames` (per-frame spans, default `false`).
- **`TUIKit.Diagnostics.TuiKitTelemetryNames`.** Every meter, metric, span, attribute key, and
  well-known label value as stable public constants.
- **Render pipeline metrics.** Frame duration and count by outcome
  (`emitted`/`unchanged`/`line_mode`/`error`), per-stage duration and runs (`compose`, `diff`,
  `write`), rows repainted, output size, and a last-success timestamp gauge. Optional `tuikit.frame`
  spans have one child span per stage.
- **Input and command metrics.** Bytes read, events by kind, coalesced pointer moves, dispatch
  latency, key-routing decisions, and command invocations/latency by outcome and `error.type`. A
  `tuikit.command` span carries the command id.
- **Post-queue metrics.** Depth, enqueue count, queue wait (the "queued" stage), and run time. Each
  `tuikit.post` span is parented to the posting thread's `Activity.Current`, which carries W3C trace
  context across the hand-off to the loop thread.
- **Modal, notification, session, and suspend metrics.** Modals shown/active/duration by type and
  outcome; notifications by severity, plus evictions at the cap; session starts (including rejected
  second sessions), active sessions, and lifetime; suspend duration. Gauges report target FPS,
  terminal size, and build info.
- **Integration metrics.** The clipboard-read subprocess and `FileSystemProvider` listings record
  counters and latency by service, operation, outcome, and `error.type`, each with a client span.
  FIGlet font loads are counted and timed.
- **`tuikit.errors`.** Counts every failure TUIKit observes, by component and `error.type`. This
  includes failures it previously swallowed silently: teardown I/O, clipboard tool failures, and
  file-system permission errors.

### Changed
- The `netstandard2.0` target now references `System.Diagnostics.DiagnosticSource` 10.0.11, which
  supplies `Meter` and `ActivitySource`. The `net8.0` and `net10.0` targets add no dependency.
- Exceptions from command handlers, posted actions, compose callbacks, and `SuspendAsync` actions
  still propagate unchanged. They are recorded through exception filters, so stacks are preserved.

### Tests
- New `Telemetry` Touchstone suite with 19 cases, using an in-memory `MeterListener` and
  `ActivityListener`. It covers every category above, plus the failure paths, the no-listener path, a
  throwing listener, and `Enabled = false`.

## [1.1.1] - 2026-09-23

### Fixed
- **`CtrlCPolicy.DoubleTapToExit` exited on the first Ctrl+C.** With no prior press the internal
  timestamp was `long.MinValue`, so the elapsed-time check (`now - last <= 500` ms) overflowed to a
  small value and spuriously satisfied the double-tap window - the very first `Ctrl+C` quit the app
  instead of posting the "Press Ctrl+C again to exit" notice. The check now requires a real prior
  timestamp. Affects any host using `DoubleTapToExit`; `Kill`, `InterruptFocusedPane`, and `Custom`
  were unaffected. No API change.

### Tests
- 2 new Touchstone cases in the `Hosting` suite: the first tap posts the notice without stopping, and
  two quick taps genuinely exit (596 total across console/xUnit/NUnit on net8.0/net10.0).

## [1.1.0] - 2026-09-23

Built-in mouse text selection. TUIKit gains an application-wide, opt-in layer that lets the user
select text with the mouse and copy it - across any bound widget, with no per-widget cooperation -
by reading back from the composited cell buffer.

### Added
- **Application-wide mouse text selection.** `TuiApplication.MouseTextSelectionEnabled` (default
  `false`, so existing hosts are unaffected) turns on a built-in selection layer. While the mouse is
  captured, a left click-drag selects text within the region where the drag began; the selection is
  **clamped to that region's rectangle**, so dragging past its edges stops at the bounds. A drag in a
  different region discards the previous selection - there is always at most one active selection. It
  works over any widget type (transcript `Pane`, composer `TextEditor`, sidebars, lists) because it
  reads the composed grid rather than cooperating with each widget, and it extracts wide (CJK/emoji)
  glyphs correctly.
- **Copy on Ctrl+C.** With a selection present, `Ctrl+C` copies it to the system clipboard over OSC 52
  (which works over SSH), clears the selection, and raises the new `TextCopied` event for host
  feedback such as a toast. With nothing selected, `Ctrl+C` keeps its existing policy behavior
  unchanged.
- **Selection API.** `TuiApplication.HasTextSelection`, `GetSelectedText()` (rows joined with `\n`,
  trailing spaces trimmed per row), `ClearTextSelection()`, a `SelectionStyle` override (reverse video
  by default), and the `TextCopied` event.
- **`BufferSurface.Get(int x, int y)`.** Reads a cell back through a view, returning `Cell.Empty` out
  of bounds - the read-back primitive the selection layer extracts text with.

### Behavior
- The selection layer is inert while `MouseCaptureEnabled` is `false` (the terminal performs native
  selection then) and while a modal is active (modals own the mouse). The highlight paints beneath
  overlays and modals. A terminal resize or a scroll-wheel event drops the current screen-cell
  selection, since the cells beneath it have moved.

### Tests
- 14 new Touchstone cases across a new `MouseSelection` suite plus a `BufferSurface.Get` case (594
  total across console/xUnit/NUnit on net8.0/net10.0).

## [1.0.0] - 2026-09-19

First stable release. TUIKit graduates out of alpha: the public API is now considered stable and the
project follows [Semantic Versioning](https://semver.org/). This release also lands the
fullscreen-rendering enhancements - the terminal capabilities a full-viewport, flicker-free TUI
depends on - all of which are cross-platform across Windows, macOS, and Linux.

### Added
- **Synchronized output (DEC private mode 2026).** `Ansi.BeginSynchronizedUpdate` /
  `Ansi.EndSynchronizedUpdate` and a new `TerminalRenderer.SynchronizedOutput` flag wrap each emitted
  frame in a begin/end pair so the terminal presents the repaint atomically, eliminating tearing and
  partial-frame flicker on fast streams. Gated on a new `TerminalCapabilities.SynchronizedOutput`
  capability that `CapabilityDetector` infers for modern tier-1 terminals (Windows Terminal, iTerm2,
  WezTerm, Kitty, Ghostty, Alacritty, foot, tmux ≥ 3.4) and withholds from GNU screen. An unchanged
  (empty) frame is never wrapped, and the closing ESU is folded into every terminal-restore path
  (`TuiApplication` teardown and the `ConsoleBackend` process-exit net) so a torn frame can never
  leave the terminal in a held state. The host wires the renderer flag from the backend's capabilities
  automatically.
- **Persistent full-repaint mode.** `TerminalRenderer.ForceFullRepaint`, surfaced as
  `TuiApplication.ForceFullRepaint`, repaints every row on every frame regardless of whether content
  changed - insurance for backends that drop or corrupt incremental updates, such as some ConPTY /
  Windows Terminal configurations that leave stale cells behind. Defaults to off (incremental
  diffing); distinct from the one-shot `Invalidate()`, which forces only the next frame.
- **Cross-platform `TuiApplication.SuspendAsync(Func<Task>)`.** Hands the terminal back in its
  pristine cooked state, runs the supplied action to completion, then restores the session and forces
  a full repaint - the vim/pager shell-out pattern. Works identically on Windows, macOS, and Linux
  (unlike a Ctrl+Z / SIGTSTP job-control suspend, which does not exist on Windows). The render and
  input loops are held inert (`TuiApplication.IsSuspended`) while the external program owns the
  terminal, and the terminal is restored even if the action throws.

### Changed
- **`TerminalCapabilities` constructor gained a ninth parameter, `synchronizedOutput`.** The `Full`
  and `Minimal` presets and `CapabilityDetector` are updated accordingly. This is the only source-level
  break; everything else in this release is additive and backward compatible.

### Tests
- 17 new Touchstone cases, positive and negative, across a new **Fullscreen** suite covering the mode
  2026 sequences, capability detection, synchronized-frame wrapping (including the empty-frame and
  disabled negatives), full-repaint behavior, the host passthroughs, and `SuspendAsync` (restore/
  resume, loop-inert guard, null-argument, non-interactive, and throwing-action paths). 580 total
  across console/xUnit/NUnit on net8.0/net10.0.

## [0.13.2] - 2026-09-17

### Added
- **`TextEditor.WordWrap`.** An opt-in property (default off, so existing behavior is unchanged) that wraps long
  logical lines to the render width instead of clipping at the right edge. Wrapping breaks after spaces where
  possible and hard-breaks words longer than the width, preserving every character so the caret stays accurate.
  New `TextEditor.VisualLineCount(width)` reports the wrapped row count for hosts that grow a composer to fit its
  content; `Measure` and mouse hit-testing account for wrapping when it is on.

## [0.13.1] - 2026-09-17

### Added
- **`BoxPlotChart` vertical orientation.** `BoxPlotOrientation.Vertical` draws one column per summary (the
  default stays horizontal), better suited to compact KPI panels.

## [0.13.0] - 2026-09-16

Distribution widgets. Adds the chart widgets needed to render the *shape* of a metric - the min/avg/p95/p99/max
summary, the bucketed frequency, and two-dimensional intensity - that latency, time-to-first-token, streaming
time, and throughput are read through in practice. All three are static, dependency-free render widgets drawn with
block/line glyphs on `ISurface`, exactly like the existing charts.

### Added
- **`BoxPlotChart`** and its `BoxSummary` value - a horizontal box-and-whisker chart, one row per category, over a
  caller-supplied five-number summary (`Min`, `Low`, `Mid`, `High`, `Max`; generic names, so the host decides
  whether "box" means quartiles or a min / avg / p95 / p99 / max quintuple). All rows share one value axis so the
  boxes are comparable, with a `SetRange(min, max)` override for a fixed scale; `WhiskerColor` / `BoxColor` /
  `MidColor`, an optional bottom `ShowAxis` tick row, and an optional right-edge `ShowValues` readout. The five
  values are sorted on construction, a degenerate (all-equal) summary renders a single mid marker, and non-finite
  samples clamp on the draw path instead of throwing.
- **`Histogram`** - bins a numeric series into `BucketCount` buckets (default 10, clamped ≥ 1) and draws bucket
  frequency as vertical columns with the eighth-block ramp scaled to the tallest bucket. `SetValues` for a batch or
  `Push(value, capacity)` for a live feed (mirroring `Sparkline`), an optional `SetRange` to fix the domain,
  `BarColor`, an opt-in `ShowCounts`, and a `ComputeBucketCounts()` accessor. Empty renders nothing; all-equal
  values fall into one bucket; out-of-range samples clamp to the end buckets.
- **`HeatMap`** - a grid of intensity cells shaded by magnitude (`░▒▓█`) with optional row and column labels, a
  `SetRange` override, and `CellColor` / `LabelColor`. Empty or zero-size grids render nothing.
- Three guided-tour pages (box plot, histogram, heat map) seeded with representative latency-style data.
- 14 new Touchstone cases in a new `DistributionCharts` suite (559 total across console/xUnit/NUnit on
  net8.0/net10.0).

Additive and fully backward compatible: three new widgets and their supporting types only. No existing API changed.

## [0.12.0] - 2026-09-12

Mouse everywhere. 0.11.0 let modals receive the mouse; this release completes the pointer story across the
**widget** set - every widget that was keyboard-navigable is now also mouse-aware, so a host that routes the
mouse (region-bound widgets, and modals via 0.11.0) gets click, select, and wheel behavior for free.

### Added
- **`IMouseAware` on the remaining interactive widgets.** New implementations, each additive:
  - **`TextField`** / **`TextEditor`** - a left click places the caret at the clicked column (and row); the
    editor also scrolls on the wheel.
  - **`RadioGroup`** - click an option to select it; the wheel steps the selection.
  - **`Form`** - a left click focuses the field under the pointer and forwards the event, translated into the
    field's local coordinates, to that field's widget when it is itself mouse-aware.
  - **`CheckList<T>`** / **`CheckTree<T>`** - click selects a row and toggles its check (tri-state for the tree).
  - **`DataTable<T>`**, **`FuzzyList<T>`**, **`KeyBindingEditor`**, **`FileBrowser`** - click selects the row
    under the pointer; the wheel steps the selection.
  - **`ActionListView<T>`** / **`ReorderableList<T>`** - forward to their inner list.
  - **`Collapsible`** - click the header to expand/collapse; clicks in the body forward to the child.
  - **`ColorPicker`** - click a channel row to select it and set its value from the horizontal click position.
  - **`SplitView`** - routes a click to the pane under the pointer, forwarding it in that pane's local
    coordinates.
  - **`AutocompleteOverlay`** - click a suggestion to select it.
- A **Clickable form** guided-tour page demonstrating click-to-focus fields plus radio and checkbox selection.
- 9 new Touchstone cases in a new `WidgetMouseCoverage` suite (545 total across console/xUnit/NUnit on
  net8.0/net10.0).

Additive and fully backward compatible: these are new interface implementations and methods only. Every widget
renders and behaves exactly as before until a host forwards a mouse event, and every keyboard path is unchanged.

## [0.11.0] - 2026-09-12

Clickable modals. The mouse layer previously routed only to region-bound `IMouseAware` widgets; a modal
dialog received keys but never the pointer, so modal-heavy apps could not be driven by clicking. This
release adds a mouse hook to the modal layer.

### Added
- **`Modal.HandleMouse(MouseEvent)`** - a virtual (default no-op, returns `false`) that receives presses,
  releases, wheel, and hover in **absolute screen coordinates**. A modal renders into a full-screen surface
  and draws its own centered box, so it hit-tests clicks against the same geometry it computed in `Render`.
- **`ModalStack.HandleMouse(MouseEvent)`** - routes a mouse event to the topmost modal and prunes it if the
  click closed it, mirroring `HandleKey`/`HandlePaste`.

### Changed
- **The host traps the mouse to the active modal.** While a modal is active, `TuiApplication` offers each
  mouse event to `ModalStack.HandleMouse` before any region-bound widget and consumes it there, mirroring the
  existing key trap - so clicks land on the dialog and never leak to the interface behind it.

Additive and fully backward compatible: the new virtual defaults to unconsumed, so existing modals render and
behave identically until they override it. 4 new Touchstone cases across a new `ModalMouseRouting` suite
(536 total across console/xUnit/NUnit on net8.0/net10.0).

## [0.10.3] - 2026-09-10

Corrected package for the configurable-widget-styles release. **0.10.2 was published with a stale
assembly** - its `TUIKit.dll` was the 0.10.1 binary and did not contain the new APIs (`pack` reused
an out-of-date Release build). 0.10.3 is that same source rebuilt cleanly and repackaged; the packed
assembly was verified to report `AssemblyVersion 0.10.3.0` and to contain the new members before
publishing. **0.10.2 has been unlisted; use 0.10.3.** No source changes from the intended 0.10.2 - 
the feature set below is unchanged.

## [0.10.2] - 2026-09-10 [UNLISTED]

> **Unlisted:** this package shipped a stale `TUIKit.dll` (the 0.10.1 binary) and does not contain
> the APIs described below. Superseded by [0.10.3](#0103---2026-09-10).

Developer-configurable widget styles. Several widgets previously hardcoded their colors - a fixed
palette for selection, borders, scrollbars, diff lines, menu chrome, and, most visibly, no way to
give an editor or list a background. Those colors are now exposed as settable `CellStyle`
properties. Every new property defaults to the exact style rendered before, so this is additive and
fully backward compatible: a widget renders byte-identically until a style is assigned.

### Added
- **`TextEditor.NormalStyle` and `TextField.NormalStyle`.** The base style for the surface fill and
  the text; the caret is drawn as this style with reverse video, so it inverts against whatever
  foreground/background is set. This makes the composer background controllable - for example
  `editor.NormalStyle = CellStyle.Default.WithBackground(Color.FromRgb(0x2A, 0x2A, 0x2A))` for a dark
  grey editor.
- **`Table.HeaderStyle` / `Table.RowStyle` / `Table.BorderStyle`.** Header row, data rows (and the
  surface fill), and the box-drawing border lines.
- **`DataTable<T>.HeaderStyle` and `DataTable<T>.NormalStyle`.**
- **`ListView<T>.NormalStyle`, `Tree<T>.NormalStyle`, `CheckList<T>.NormalStyle`,
  `CheckTree<T>.NormalStyle`.** A base style for unselected rows and the surface fill; each widget's
  existing selection/hover/checked styles compose over it, so a background flows through consistently.
- **`RadioGroup.NormalStyle` and `RadioGroup.SelectedStyle`.**
- **`FileBrowser.HeaderStyle` / `SelectionStyle` / `DirectoryStyle` / `NormalStyle`.**
- **`ScrollView.TrackStyle` and `ScrollView.ThumbStyle`** for the scrollbar groove and thumb.
- **`DiffView.AddedStyle` / `RemovedStyle` / `ContextStyle`** for added, removed, and context lines.
- **`MenuBar.BarStyle` / `ActiveStyle` / `ItemStyle` / `DisabledStyle` / `DropdownStyle` /
  `DropdownBorderStyle`** for the bar strip, active title and highlighted item, normal items, disabled
  items, and the drop-down panel and its border.

### Behavior
- Widgets that already painted a solid background (`TextEditor`, `TextField`, `ListView<T>`) fill it
  with `NormalStyle`; at the default this is the terminal-default background, exactly as before.
  Widgets that did **not** previously paint a solid background only paint one when a `NormalStyle`
  background is assigned, so with the default they continue to inherit the region background the host
  paints behind them.
- 28 new Touchstone cases (positive and negative), 532 total across console/xUnit/NUnit on
  net8.0/net10.0.

## [0.10.1] - 2026-09-02

Exit-path teardown hardening. A process-exit handler must never throw, but the final
terminal-restore `Flush()` on the teardown path caught only `IOException` - so if the process
exited without a clean `Stop` while stdout was already disposed or closed for writing, the
exception could escape the `AppDomain.ProcessExit` handler. This is a fallback-path robustness
fix; correct usage (a clean `Stop`/`Dispose` with stdout open) was never affected.

### Fixed
- **Teardown `Flush()` no longer throws on a closed/non-writable stream.**
  `TuiApplication.Teardown` and `ConsoleBackend.Stop` now swallow `ObjectDisposedException` and
  `NotSupportedException` in addition to `IOException` around the final restore flush, so an app
  that exits without a clean stop can't crash from the exit-handler fallback path. Normal-operation
  flushes are unchanged and still propagate errors.

## [0.10.0] - 2026-09-02

Full mouse support. TUIKit previously decoded clicks, drags, and the wheel; this release completes
the pointer story with hover (any-motion tracking, on by default, with per-frame move coalescing),
host-synthesized Enter/Leave events routed through the existing `IMouseAware` interface, horizontal
wheel, terminal focus reporting, host-stamped multi-click counts, hover visual states on a
representative widget set, link hover, and a QuickEdit fix so legacy Windows consoles stop
swallowing mouse input. The guided tour gains a **Mouse playground** page demonstrating all of it.

### Added
- **Hover tracking (DECSET 1003), on by default.** `Ansi.EnableMouse` now enables any-motion
  reporting alongside 1000/1002/1006; terminals without it degrade silently to drag-only motion.
  `Ansi.EnableAnyMotion`/`DisableAnyMotion` toggle just that mode.
- **`MouseEventKind.Enter` / `MouseEventKind.Leave`** - synthesized by the host from hit-test
  transitions (never by the parser) and delivered through `IMouseAware.HandleMouse` in a
  documented order: Leave to the old widget, Enter to the new widget, then the triggering event.
  Enter/Leave return values never swallow the triggering event.
- **`TuiApplication.MouseTrackingMode`** (`None` / `ButtonsAndDrag` / `AnyMotion`, default
  `AnyMotion`) - rewrites the terminal modes live; `MouseCaptureEnabled` still trumps it.
- **Move coalescing.** Each drained run of consecutive pointer moves collapses to its final
  position (presses/releases/wheel act as barriers), bounding hover cost to one hit-test per pump.
- **Horizontal wheel.** `MouseButton.WheelLeft`/`WheelRight` decode from SGR buttons 66/67;
  `ScrollView` maps them to horizontal scrolling.
- **Terminal focus reporting (DECSET 1004).** `CSI I`/`CSI O` decode as
  `InputEventKind.FocusGained`/`FocusLost`; `TuiApplication.TerminalFocusChanged` surfaces them,
  and focus loss clears hover with a synthetic Leave.
- **Host-stamped click counts.** `TuiApplication` now runs presses through `ClickSynthesizer`
  before routing, so widgets receive real single/double/triple `ClickCount` values.
  `ClickSynthesizer.PositionSlopCells` (default 0) tolerates pointer drift between multi-clicks.
- **Link hover.** Assign a `LinkRegistry` to `TuiApplication.Links` and the host tracks
  `HoveredLink` and raises `LinkHovered` - for underlines and status-bar URL previews.
- **Widget hover states and click activation** on the representative set: `TabView` (click
  activates a tab; hovered header styled), `MenuBar` (titles open on click, drop-down items
  hover-highlight and activate on click, outside clicks dismiss), `ListView<T>` (click selects,
  wheel steps, hovered row styled), `Tree<T>` (click selects, click-again toggles expansion, wheel
  steps, hovered node styled), and `Checkbox` (click toggles, hover emphasis) - each with a
  configurable `HoverStyle`.
- **`TerminalCapabilities.AnyMotionMouse` / `FocusReporting`** flags, detected per terminal
  (conservatively false for GNU screen and Apple Terminal).
- **Mouse playground** page in `TUIKit.Example`'s guided tour: live pointer readout, Enter/Leave
  counters, click-count and modifier display, four-axis wheel counters, drag-to-paint (triple-click
  clears), and terminal-focus logging in the Actions pane.

### Fixed
- **Legacy conhost QuickEdit.** `ConsoleBackend` clears `ENABLE_QUICK_EDIT_MODE` (with
  `ENABLE_EXTENDED_FLAGS`) on start and restores the original mode on stop, so conhost's drag
  selection no longer swallows every mouse report.
- **SGR wheel decode.** Buttons 66/67 previously mis-decoded as WheelUp/WheelDown; the two low
  bits now select the axis and direction correctly.
- **Parser hardening.** SGR reports with a final byte other than `M`/`m`, too few parameters, or
  zero (invalid one-based) wire coordinates are dropped instead of emitting bogus events.

### Mouse support by environment (as of 0.10.0)

Modes a terminal lacks are silently ignored, so every ⚠️/❌ degrades gracefully.

| Environment | Click / drag / wheel | Hover / any-motion | Horizontal wheel | Focus in/out | Coords > 223 cols |
|---|---|---|---|---|---|
| Windows Terminal (Win 10/11) | ✅ | ✅ | ✅ | ✅ | ✅ |
| Legacy conhost (Win 10+) | ⚠️ partial VT translation; QuickEdit cleared | ⚠️ | ❌ | ❌ | ✅ |
| macOS Terminal.app | ✅ | ⚠️ varies by macOS version | ❌ | ⚠️ | ✅ |
| iTerm2 / kitty / Alacritty / WezTerm / Ghostty | ✅ | ✅ | ✅ | ✅ | ✅ |
| VTE terminals (GNOME Terminal, Tilix, …) | ✅ | ✅ | ✅ | ✅ | ✅ |
| xterm | ✅ | ✅ | ✅ | ✅ | ✅ |
| tmux (`mouse on`) | ✅ | ✅ | ⚠️ version-dependent | ✅ | ✅ |
| GNU screen | ⚠️ basic tracking only | ❌ | ❌ | ❌ | ⚠️ |
| SSH / WSL | transparent - the client/hosting terminal's row applies | - | - | - | - |
| Headless / redirected / CI | ❌ by design (`IsInteractive` false; no escapes emitted) | ❌ | ❌ | ❌ | - |

Deliberately not supported: pixel-precision coordinates (DECSET 1016 - spotty support, and
TUIKit's model is a cell grid), legacy X10/1005/1015 mouse encodings (SGR 1006 is ubiquitous;
non-SGR terminals fall back to keyboard-only via `TerminalCapabilities.SgrMouse`), pointer events
outside the terminal window, cursor shape changes on hover, and pre-Windows-10 consoles (no
`ENABLE_VIRTUAL_TERMINAL_INPUT` to translate mouse input).

### Notes
- **Compatibility:** `MouseEventKind`, `MouseButton`, and `InputEventKind` gained members - 
  consumer `switch` statements without a `default:` arm will now see new values. Existing
  `IMouseAware` widgets that return `false` for unrecognized kinds are unaffected; hover moves
  arrive as `Move` with `Button == None`. The `TerminalCapabilities` constructor gained two
  parameters (`anyMotionMouse`, `focusReporting`). Unconsumed hover moves flow to `MouseReceived`,
  which is now a higher-volume stream - keep handlers cheap or set
  `MouseTrackingMode.ButtonsAndDrag`.
- 44 new Touchstone cases across five new suites (`MouseProtocol`, `MouseProtocolNegative`,
  `MouseHoverRouting`, `MouseClickSynthesis`, `MouseWidget`) - positive protocol decoding,
  malformed/truncated/hostile input, host hover synthesis and coalescing, click-count stamping,
  and widget-level click/hover/wheel behavior - bringing the suite to 504 cases across all three
  runners.

## [0.9.0] - 2026-08-29

Bracketed paste now reaches the focused input. Pasting into a prompt or an inline add field was
silently dropped - the paste was decoded correctly but only application-global handlers were offered
it, while the focus-trapping modal stack that owns the text field during a prompt never saw it. So
typing worked but pasting an access key, secret key, password, or token did nothing.

### Added
- **`TextField.Insert(string)`** - inserts literal text at the caret (as produced by a bracketed
  paste) and advances the caret past the run. Control characters - CR, LF, Tab, and other C0/C1
  codes - are stripped, so a multi-line or newline-terminated clipboard payload collapses onto the
  field's single line instead of submitting the prompt or corrupting the value. `null`/empty are
  no-ops.
- **`Modal.HandlePaste(string)`** - a virtual paste hook on the modal base, defaulting to a no-op
  that reports the paste as unconsumed (the prior behavior for any modal). `PromptModal` and
  `ListEditorModal<T>` override it to insert the pasted text into their field.
- **`ModalStack.HandlePaste(string)`** - routes a paste to the topmost modal, mirroring
  `HandleKey`.

### Fixed
- **Paste into prompts and inline add fields.** `TuiApplication` now dispatches a bracketed-paste
  event the same way it dispatches keys: the active modal is offered the paste first, and the global
  `PasteReceived` event fires only when no modal is trapping focus. Previously a `Paste` event fired
  `PasteReceived` unconditionally and never reached the focused `TextField`, so Ctrl/Cmd+V into a
  prompt (for example an S3 Access key or Secret key) inserted nothing.

### Notes
- Additive and backward compatible: the new `Modal.HandlePaste` virtual defaults to the previous
  drop-the-paste behavior, and applications that subscribe to `PasteReceived` for their own focused
  widgets still receive pastes whenever no modal is active.
- 4 new Touchstone cases (the widget insert, the stack routing, the modal-trap-vs-fallback dispatch,
  and the end-to-end prompt paste) - 460 total across console/xUnit/NUnit on net8.0/net10.0.

## [0.8.4] - 2026-08-24

A reusable list editor and hierarchical file selection, plus two `Tree<T>` performance/correctness
fixes. Each piece is a composition of primitives TUIKit already owned, landed here so applications
stop re-implementing them per app.

### Added
- **`ListEditorModal<T>`** - a single-screen editor for an ordered list of `T`. Items are added
  through an inline text field that is parsed, validated, and previewed live; a rejected commit keeps
  the buffer so a mistyped value is fixed in place. The selected item can be removed, and - when
  enabled - items reorder with Alt+Up/Alt+Down. Enter finishes with a fresh `IReadOnlyList<T>`;
  Escape cancels with `null` (distinct from an empty list). Configured with `ListEditorOptions<T>`
  (parser, describe, legend, dedupe, reorder, empty policy, key chords); parse outcomes flow through
  the named `ParseResult<T>` rather than a tuple.
- **`CheckTree<T>`** (with the `CheckState` enum) - a forest of expandable nodes with cascading
  tri-state checkboxes. Checking a node makes its subtree effectively checked; unchecking a
  descendant carves a hole and marks ancestors `Partial`; effective state is inherited from the
  nearest explicit ancestor. `IncludedRoots()` and `ExcludedHoles()` derive the result; children load
  lazily and cache once per node; state is keyed through a comparer; `Space` toggles and `Enter` is
  left for the host.
- **`FileSelectModal`** (with `FileSelectOptions`, `FileSelection`, `FileExclusion`, the
  `IFileSystemProvider` seam, and the default disk-backed `FileSystemProvider`) - a bordered dialog
  wrapping `CheckTree<string>` over absolute paths. Roots default to the machine's ready drives,
  unreadable directories are tolerated, saved includes and holes are pre-seeded and revealed on open,
  and the result maps to a `FileSelection` (top-most includes plus excluded holes with a
  directory/file flag).
- **`FileBrowser.SelectionMode`** - a `FileSelectionMode` flag (None/Single/Multiple) with
  `SelectedPaths` and a `Confirmed` event, for flat multi-select within the current directory. The
  default (None) keeps the classic single-activate behavior unchanged.

### Fixed
- **`Tree<T>` no longer enumerates per render.** The children delegate is invoked at most once per
  node and cached (with `Invalidate`/`Refresh` to drop the cache); the disclosure glyph uses an
  optional cheap `hasChildren` probe instead of enumerating children on every visible row per frame.
- **`Tree<T>` expansion is keyed by a comparer.** An optional `IEqualityComparer<T>` keys all
  expansion and cache state, so regenerated nodes that compare equal keep their expansion. Both
  constructor parameters are optional and additive.

### Tests
- 38 new Touchstone cases across new `ListEditorModal`, `CheckTree`, and `FileSelectModal` suites plus
  additions to `NewWidgets`, `SplitMenuFile`, and `BackendModalValidation` - including a disk-free
  in-memory file-system provider for deterministic selection tests (456 total across console/xUnit/
  NUnit on net8.0/net10.0).

## [0.8.3] - 2026-08-21

Finishes the navigation-uniformity work from 0.8.2 by extending page/jump keys to the three small
widgets that were left out, so every navigable list and scroll widget now responds to the same keys.

### Added
- **`RadioGroup`** - Home/End jump to the first and last option.
- **`MenuBar`** - Home/End jump the highlight to the first and last item of the open drop-down.
- **`AutocompleteOverlay`** - Home/End jump to the first and last suggestion, and PageUp/PageDown move
  by a page (`MaxRows`); Up/Down keep their existing wrapping behavior.

### Tests
- 4 new Touchstone cases: RadioGroup Home/End, AutocompleteOverlay paging and Home/End, the hidden
  overlay ignoring navigation, and MenuBar Home/End (418 total across console/xUnit/NUnit on
  net8.0/net10.0).

## [0.8.2] - 2026-08-21

Page and jump navigation across the list and scroll widgets. Long lists could only be walked one
row at a time - PageUp/PageDown and Home/End were missing from most selection widgets, and the two
scroll widgets that paged had no jump-to-top/bottom.

### Added
- **`ListView` pages and jumps.** PageUp/PageDown move the selection by the last-rendered viewport
  height; Home/End select the first and last item, via new `SelectFirst`, `SelectLast`, `PageUp`, and
  `PageDown` methods. Because `SelectModal` (and therefore `TuiApplication.SelectAsync`),
  `ActionListView`, and `ReorderableList` delegate their key handling to `ListView`, all three gain
  the same keys.
- **`CheckList` paging.** PageUp/PageDown complement the existing Home/End, so `MultiSelectModal` pages
  too.
- **All four keys on the remaining selection widgets.** `FuzzyList`, `DataTable`, `Tree`,
  `FileBrowser`, and `KeyBindingEditor` now handle PageUp/PageDown (by their visible-row count) and
  Home/End (first/last item).
- **Home/End on the scroll widgets.** `ScrollView` and `DiffView` already paged; they now jump to the
  top and bottom of their content with Home and End.

### Notes
- Paging steps by the widget's viewport height as of its most recent render (at least one row), and
  every move clamps at the ends. All changes are additive and backward compatible.

### Tests
- 16 new Touchstone cases (positive and negative) covering paging and jump keys for each widget, the
  `SelectAsync`/`SelectModal` and `MultiSelectModal` routing, empty-list safety, and the
  `ReorderableList` delegation (414 total across console/xUnit/NUnit on net8.0/net10.0).

## [0.8.1] - 2026-08-21

Terminal-restore hardening. A TUIKit app that exited via Ctrl+C - or an unhandled exception - could
leave the shell wedged: the scroll wheel emitted raw SGR mouse reports (for example
`^[[<64;64;15M`) because mouse tracking was never turned off, and on Windows the arrow keys echoed
their raw escapes (`^[[A`) because the console was still in raw/VT input mode. The teardown that
undoes all of this lived only in `TuiApplication.Stop()`, which the runtime's default Ctrl+C
handling skipped.

### Fixed
- **Terminal is restored on every exit path.** `TuiApplication.Start()` now installs a cross-platform
  safety net: a `Console.CancelKeyPress` handler that cancels the runtime's abrupt process kill and
  routes Ctrl+C into a graceful stop, and an `AppDomain.ProcessExit` handler as a last-ditch restore
  for exits that bypass `Stop()` (including an unhandled exception or the graceful shutdown the
  runtime runs after Ctrl+C). Mouse reporting, bracketed paste, the enhanced-keyboard flags, the
  cursor, and the alternate screen are all restored.
- **Restore is idempotent and thread-safe.** `Stop()`, `Dispose()`, and the safety-net callbacks share
  a single guarded teardown that runs at most once per session and races safely between the run loop
  and a `ProcessExit` callback on another thread. The output writes during teardown tolerate a
  closing stream.
- **`ConsoleBackend` process-exit net now covers Windows** (previously Unix-only) and additionally
  emits `DisableMouse` and `DisableBracketedPaste` before restoring the console/termios mode, so a
  backend used without the host is protected too.

### Tests
- 3 new Touchstone cases asserting that stop disables mouse reporting and restores the cursor and
  screen, that the restore is idempotent, and that it still runs when mouse capture was disabled
  (398 total across console/xUnit/NUnit on net8.0/net10.0).

## [0.8.0] - 2026-08-19

A reusable text-to-ASCII-art component: turn a string and a named font into large, multi-row banner
art, managed through a font library so applications can offer many fonts without hand-rolling glyph
tables.

### Added
- **ASCII-art font engine (`TUIKit.Ascii`).** `AsciiArt.Render(text, font, options)` composes text
  into multi-row art using any `IAsciiFont`, implementing the FIGlet layout model: full-width,
  kerning (fitting), and smushing with all six horizontal rules (equal-character, underscore,
  hierarchy, opposite-pair, big-X, and hardblank) plus universal smushing. `AsciiArtOptions` controls
  the layout mode, alignment within a target width, blank-column trimming, and an optional max width.
- **`IAsciiFont` contract and `AsciiFontBase`.** A small font contract (name, metrics, per-character
  glyph lookup, and an async supported-characters companion) with a base class that stores glyph data
  so a concrete font supplies only data. The engine works against the interface, so third-party fonts
  are first-class.
- **`FigletFontLoader`.** Parses FIGlet `.flf` and TOIlet `.tlf` fonts (from a stream or string) into
  an `IAsciiFont`, so consumers can register their own fonts. Malformed and truncated fonts throw
  `AsciiFontException` with context.
- **`AsciiFontLibrary` manager.** A thread-safe (`ReaderWriterLockSlim`), case-insensitive font
  registry with register/try-register/unregister/get/contains/enumerate (and an async enumerate). The
  shared `Default` instance is lazily pre-populated with 84 built-in fonts, each exposed as a discrete
  class over an embedded resource - Standard, Slant, the full Small family, Doom, Colossal, Big Money
  (all four), ANSI Compact/Regular/Shadow, Sub-Zero, Varsity, and many more.
- **`AsciiArtText` widget.** A font-aware `IWidget` (the successor to `BannerText`) with a settable
  `Font`, color, and alignment; measures as tall as the font and as wide as the composed art.
- **Guided-tour demo.** A new "ASCII art fonts" tour page in `TUIKit.Example` with an interactive
  `FontGallery` that scrolls the whole font library with the Left/Right arrow keys.

### Licensing
- Every requested font was scanned for restrictive license terms; none was found, so the full
  requested set is bundled. Per-font attribution ships in `Ascii/Fonts/Data/LICENSE.figlet.txt`
  (packed into the NuGet package). The policy stands - a font with restrictive licensing would be
  excluded - and `Ascii/Fonts/Data/REMOVED.txt` records the (currently empty) exclusion list.

### Unchanged
- `Banner`, `BannerFont`, and `BannerText` are untouched; the new engine is additive.

## [0.6.0] - 2026-08-13

Horizontal component expansion: a set of general-purpose components, drawn from patterns downstream
consumers had to build by hand, plus per-region background colors.

### Added
- **Per-region background colors.** A layout `Region` can now carry a background painted across its
  whole resolved rectangle, behind the border and any bound widget. Set an explicit color with
  `RegionBuilder.Background(Color)`, or bind to a named theme style with
  `RegionBuilder.BackgroundRole(string)` so a theme switch restyles the region without a code change;
  `NoBackground()` clears it. Regions with no background stay transparent and inherit the theme text
  background, so the change is backward compatible. The built-in themes register conventional
  `Theme.SidebarRole` and `Theme.StatusBarRole` styles for panels and status strips.
- **`DialogModal` base class.** A reusable base for centered, bordered dialogs that owns box
  measurement, min/max content clamping, centering, background fill, border, an optional title and a
  dim footer hint, and hands subclasses a clipped inner surface through `RenderContent`. Subclasses
  report their natural content size and draw content; they no longer compute box geometry by hand.
- **`CheckList<T>` widget and `MultiSelectModal<T>` dialog.** A vertical list whose items can each be
  checked independently (Space toggles, a configurable key toggles all), of any item type with a
  display selector, plus a dialog wrapper that completes with the checked indices (Enter) or null
  (Escape).
- **`DefinitionList` widget.** A thread-safe list of labeled values with optional section headers for
  status panels and telemetry sidebars; setting the same label updates its value in place, and values
  truncate (never the label) when space is tight.
- **`ActivityIndicator` widget.** A spinner-plus-rotating-phrase "working…" line advanced by explicit
  ticks (deterministic and testable), exposing its current line so it can also be pushed into a pane.
- **`StreamingTranscript` helper.** Projects a stream of text and keyed status lines onto a `Pane`:
  buffer streaming text into a block shown on a live line, re-render the finished block as Markdown,
  and update named lines in place (for example flipping a task line from "running…" to "done").
- **`ActionListView<T>` widget.** A list whose rows expose keyboard actions (Enter to activate, plus
  consumer-registered chords like "e"/Delete) with an optional per-row enabled predicate; firing an
  action raises a typed `ListAction<T>` carrying the row index, item, and action id.
- **`ReorderableList<T>` widget.** A list that moves the selected item up/down (Alt+Up/Down or "["/"]")
  and removes it (Delete/"d"), exposing the current order and raising `Reordered`/`Removed` events.
- **`Command` and `CommandRegistry`.** One command descriptor (id, title, category, optional chord,
  slash aliases, handler, enabled predicate) projected onto every surface: `ApplyTo` binds chords and
  handlers into the host, `BuildMenuBar` groups enabled commands by category, `BuildPalette` returns a
  `FuzzyList<Command>` for a command palette, and `ResolveSlash` routes `/name args` input.
- **Autocomplete / typeahead.** An `ISuggestionProvider` contract (with a built-in
  `PrefixSuggestionProvider`) and an `AutocompleteOverlay` that shows ranked, caret-anchored
  suggestions for a text input - Up/Down to move, Tab/Enter to accept, Escape to dismiss - flipping
  above the caret when there is no room below. This is the one capability the original build plan had
  deliberately excluded.
- **Text and input utilities.** `HintText.Wrap` wraps a separator-delimited hint footer to a width
  without splitting a segment; `ColumnFormatter.Format` aligns rows into columns sized to the widest
  cell; the `Rule` widget draws a horizontal or vertical divider with an optional centered caption;
  and `SubmitKeyResolver` resolves a key to submit / insert-newline / ignore, encoding the
  cross-terminal Enter-vs-Ctrl+J-vs-Shift+Enter reality so multi-line editors stop reinventing it.

### Changed
- **`ScrollView` follows focus.** When its child implements the new `IScrollExtent` contract,
  `ScrollView` scrolls the child's focused region into view automatically (`AutoScrollToFocus`, on by
  default), with a public `EnsureVisible(top, height)` that clamps rather than throwing. `Form`
  implements `IScrollExtent`, so a form taller than its viewport keeps the focused field visible.
- **`Form` field sets can be rebuilt at runtime.** `Form.Clear()` empties the fields and resets the
  focus ring (paired with `FocusManager.Clear()`), and `Form.SetFocusedField(index)` restores focus
  after a rebuild - the basis for dependent forms that swap fields when a selection changes.
- **`KeyLabel` audit.** Confirmed OS-adaptive modifier labels are complete: `KeyChord.ToLabel` renders
  `⌃/⌥/⇧/⌘` in symbol style and `Ctrl+/Alt+/Shift+/Super+` in ASCII, and `KeyLabel.Recommended`
  follows the platform. No code change was needed; existing coverage stands.

### Breaking
- **Generic list widgets.** `ListView`, `FuzzyList`, and (internally) the list picker are now generic
  over the item type: `ListView<T>` and `FuzzyList<T>` take an optional `Func<T,string>` display
  selector (the identity when `T` is `string`) and expose `SelectedItem` as `T`, so the selection is
  the original object rather than a string that had to be mapped back. Migration: `new ListView()`
  becomes `new ListView<string>()` and `new FuzzyList(items)` becomes `new FuzzyList<string>(items)`;
  a non-string type supplies a selector, e.g. `new ListView<FileInfo>(f => f.Name)`. `SelectModal`
  keeps its string+index API (it is backed by `ListView<string>`), so its call sites are unchanged.

## [0.5.1] - 2026-08-04

Documentation fixes. No code changes from 0.5.0.

### Fixed
- **README version references.** The header banner and the `<PackageReference>` install snippet now
  reflect the 0.5 line (masked text input) instead of 0.4.1.

### Changed
- **Archived internal notes.** `USABILITY_IMPROVEMENTS.md` moved into `archive/`.

## [0.5.0] - 2026-08-04

Masked text input for secret entry.

### Added
- **`TextField` value masking.** `TextField` gains a `MaskChar` property and an `IsMasked`
  convenience flag so a field can obscure its rendered value - for passwords, API keys, bearer
  tokens, and other secrets. When `MaskChar` is `'\0'` (the default) the field renders as typed, so
  the change is additive and backward compatible. Set it to a visible character (for example `'•'`)
  and every value character, including the glyph shown under the caret, renders as the mask while
  `Value` and all editing and caret behavior stay unchanged.

## [0.4.1] - 2026-07-30

Input decoding fix so applications can offer a terminal-independent "insert newline" chord.

### Fixed
- **Carriage return and line feed are decoded distinctly.** `InputParser` previously folded both
  `0x0D` (CR) and `0x0A` (LF) into `Enter`. Now CR decodes as `Enter` while LF decodes as `Ctrl+J`
  (`Char` `'j'` + `Ctrl`). In raw mode Enter always transmits as CR, so this is lossless - LF arrives
  only from Ctrl+J. Because no terminal reports `Shift+Enter` or `Ctrl+Enter` without the enhanced
  keyboard protocol (Windows Terminal, macOS Terminal.app, and legacy xterm all send a bare CR), an
  application can now bind `Ctrl+J` as a newline chord that works on every platform. Bracketed paste
  is unaffected: pasted newlines are still captured as literal paste text, not key events.

## [0.4.0] - 2026-07-29

The interaction-contract release. The host now assembles the interactive skeleton - focus, key
precedence, mouse hit-testing, and modal marshalling - on the consumer's behalf, turning "read the
example and replicate the wiring" into "bind widgets, set focus, run." Everything is additive: the
raw escape hatches (`KeyReceived`, `MouseReceived`, `RenderOverlay`) still work unchanged.

### Added
- **Host-owned focus ring.** Focusable widgets bound with `Bind`/`AddWidget` join a focus ring in
  bind order; the first is focused automatically. `TuiApplication.Focus(regionId)`, `FocusNext()`,
  `FocusPrevious()`, the `FocusedRegion`/`FocusOrder` properties, and the `FocusChanged` event drive
  and observe focus. `FocusContext` now follows focus automatically, so focus-scoped commands apply
  to whatever is focused. `Tab`/`Shift+Tab` traverse the ring when the focused widget declines them.
- **Focus contract (`IFocusAware`).** A new optional companion to `IFocusable`: the host and
  `FocusManager` call `OnFocusChanged(bool)` on every focus transition so a widget's rendered focus
  state never diverges from routing. `TextField`, `TextEditor`, and `ListView` implement it;
  `FocusManager` now drives visual focus.
- **Explicit input-precedence chain.** Keys route in a defined order: modal trap → optional
  `KeyFilter` pre-filter → focus-scoped commands → **focused widget (first refusal)** → host focus
  traversal → global commands → `KeyReceived`. Giving the focused widget first refusal fixes the
  global-chord-vs-widget-key collision (e.g. a global `Ctrl+K` sequence no longer steals the editor's
  kill-to-end-of-line).
- **Sequence timeout is wired.** A dangling two-key sequence prefix is cleared after
  `SequenceTimeoutMilliseconds` (default 800), and an abandoned prefix no longer swallows the
  following keystroke - the next key falls through and is processed normally.
- **Host-owned mouse routing.** A per-frame, host-owned hit-test map (rebuilt every draw pass, never
  stored on widgets) powers click-to-focus for `IFocusable` widgets and wheel/click forwarding to the
  new optional `IMouseAware` interface, with coordinates translated into each widget's own rectangle.
  `Pane` and `ScrollView` scroll on the wheel out of the box. Toggle with `EnableMouseRouting`.
- **Typed modals and a loop scheduler.** `ShowAsync<T>(Modal)` returns the modal result as `T` with no
  cast, and `Post(Action)` queues work onto the loop thread (drained each frame) so a modal
  continuation or a background task can safely mutate UI state.
- **Application-shell layout helpers.** `LayoutBuilder.DockTop`/`DockBottom`/`DockLeft`/`DockRight`/
  `Fill` build a four-way shell (header, footer, sidebar, main) as real, non-overlapping regions you
  bind `StatusBar`/`MenuBar`/content into - no hand-computed rectangles or overlay math.
- **Interaction-contract example.** A new `--contract` demo (and `--contract-once` snapshot) stands up
  a full interactive app in ~120 lines using the dock shell, the focus ring, click-to-focus, a
  focus-scoped `Enter`, a two-key theme chord, and a typed picker modal marshalled back with `Post`.
- Touchstone `Usability` suite covering the focus ring, precedence chain, sequence timeout,
  click-to-focus, wheel routing, typed modals, `Post`, multi-key `Bind`, the layout guard, and the
  dock helpers.

### Fixed
- **`Bind` now parses the documented multi-key syntax.** `app.Bind("ctrl+k ctrl+t", …)` registers a
  two-key sequence instead of throwing; a single chord still binds a single command. Rebinding a
  sequence is idempotent (`CommandRoutingTable.UnregisterSequence`).
- **Assigning `Layout` after incremental construction is now rejected** with a clear
  `InvalidOperationException` instead of silently discarding regions added via
  `AddRegion`/`AddPane`/`AddWidget`. Appending with `AddRegion` after assigning a layout still works.
- **Version/documentation drift** corrected: the README and package metadata now agree on the current
  version.

### Changed
- `CommandRoutingTable` gained `ResolveFocusScoped` and `ResolveGlobalSingle` (scope-specific
  resolution) and `CommandRouter` gained `BeginPending`/`TryCompletePending` so a host can own the
  precedence chain. The existing `Process`/`ResolveSingle` methods are unchanged and still available.

## [0.3.1] - 2026-07-29

Unix keyboard input follow-up to v0.3.0.

### Fixed
- **macOS/Linux: keystrokes no longer echo and the screen no longer scrolls.** The Unix `ConsoleBackend` now performs all terminal I/O directly on the standard file descriptors (libc `read`/`write`) instead of through `System.Console`. `System.Console`'s Unix implementation echoed input and re-cooked the terminal (re-enabling `ISIG`/`OPOST`/echo) *behind* the `termios` raw mode we set, which is why typing, Enter, and Tab echoed and scrolled the view even after raw mode was applied. Window size still comes from `Console.WindowWidth`/`Height`, which queries the tty without re-cooking it.
- **Function keys and help are reliable.** F1–F4 are now decoded in their CSI form (`ESC [ P`, `ESC [ 1;5 P`) in addition to SS3 (`ESC O P`), so F1 opens help under the enhanced-keyboard protocol iTerm2 and others use. Kitty key-release events and modifier sub-parameters (`5:3`) are parsed, so a key release no longer double-fires a command or dismisses the modal its press just opened - the cause of the phantom command and the settings dialog not appearing.

### Added
- The example binds `?` as a help alias (macOS frequently reserves F1–F12 for system functions) and renders footer/help key hints via `KeyChord.ToLabel(KeyLabel.Recommended)`.
- Input-decoder tests for F1–F4 via CSI, a Cursor Position Report not being mistaken for F3, and Kitty release-event suppression.

### Validated
- Interactive keyboard input, rendering, and terminal restoration confirmed working on **Windows** (Windows Terminal), **macOS** (iTerm2), and **Linux**, including over an **SSH** session.

## [0.3.0] - 2026-07-29

Native cross-platform keyboard input.

### Fixed
- **Unix raw mode now works natively.** `ConsoleBackend` previously shelled out to `stty` in a child process to enter raw mode on Linux and macOS; the .NET runtime's terminal-state save/restore around child processes silently reverted the change, leaving the terminal in cooked mode with echo on. The result was that on macOS (iTerm2, Terminal.app) and Linux, typing echoed and scrolled the screen, Tab and Page Up/Down were consumed by the terminal, and function keys, `Ctrl` combinations, and the help/settings shortcuts never reached the app. Raw mode is now set **in-process** via the libc `termios` API (`tcgetattr`/`cfmakeraw`/`tcsetattr`), so keyboard handling matches the Windows console path across Windows Terminal/Command Prompt/PowerShell, iTerm2/Terminal.app, Linux terminals, and SSH/tmux sessions. When standard input is not a terminal, raw mode is skipped gracefully.

### Added
- **`KeyChord.ToLabel(KeyLabelStyle)`** plus the `KeyLabelStyle` enum (`Ascii`, `Symbols`) and `KeyLabel.Recommended`, for rendering key hints with the conventions of the host OS - `Ctrl+G` / `PgUp` on Windows and Linux, `⌃G` / `⇞` on macOS. The example app's footer and help now use it.
- **Process-exit safety net**: on Unix, `ConsoleBackend` restores cooked mode, shows the cursor, and leaves the alternate screen if the process exits without calling `Stop`, so a crash no longer leaves a broken terminal.
- Input-decoder coverage for the full non-text key set (Tab, Shift+Tab, F1–F12 via SS3 and CSI, arrows via CSI and SS3, Page Up/Down, Home/End, Insert/Delete, `Ctrl` letters, split escape sequences) and for the new key-label formatting, plus a documented manual interactive test matrix in the Building Terminal Apps guide.

## [0.2.0] - 2026-07-29

Styled one-shot output, plus a hardening and documentation pass.

### Added
- **Styled one-shot output (no full-screen app).** A new surface for printing styled text and tables to a `TextWriter` inline - the building blocks for a CLI to render color without a `TuiApplication`:
  - `Markup.Escape(text)` - escapes `[`/`]` so arbitrary text renders literally.
  - `TUIKit.Terminal.AnsiText.Render(StyledText | markup, TerminalColorDepth)` - styled text → a flowing SGR string (no cursor moves); plain when depth is `None`.
  - `TUIKit.Rendering.InlineRenderer.ToAnsiLines(CellBuffer, TerminalColorDepth)` - a cell buffer → colored inline lines (coalesced SGR runs), matching `Snapshot.ToText` when plain.
  - `CapabilityDetector` now honors `NO_COLOR`, and `ResolveOutputColorDepth(TextWriter)` picks the depth for a writer (plain when redirected / `NO_COLOR` / `TERM=dumb`).
  - `TUIKit.StyledConsole` - the writer itself: `Write`/`WriteLine`/`Markup`/`MarkupLine` and `Write(IWidget)`, over an explicit `TextWriter` or `ForStandardOutput()`/`ForStandardError()`.
  - `Table` gained borders (`TableBorder` None/Square/Rounded), styled/markup cells (`AddRow(params StyledText[])`, `AddMarkupRow`), content-fit sizing (`ColumnSizing`), and per-column `CellAlignment` - the original even-column, borderless behavior is unchanged.
- **Comprehensive validation coverage**: eight suites asserting that every documented argument guard and range bound across the host (`TuiApplication`/`TuiApp`), core primitives (geometry, buffers, styled text, surface drawing), layout, theming, input/routing, links, backends (including `ConsoleBackend`), modals, content, diagnostics, and widgets either throws the declared exception or clamps. Added `Check.ThrowsAsync`, behavioral tests for `PromptModal`/`SelectModal` Enter/Escape results, and the styled-output suite above - **264 Touchstone cases** total, green across the console, xUnit, and NUnit runners on net8.0 and net10.0.

### Changed
- Documentation overhaul: README feature catalog refreshed to the full widget set, added quick links, a "How it compares" section, an ergonomic Quick Start, and an accurate "Project status"; the Building Terminal Apps guide gained a "Data, navigation, and visuals" widget gallery and a corrected diagnostics snippet; stale coverage/conformance reports annotated with the current state; internal design docs (`POSSIBLE_IMPROVEMENTS.md`, `TUIKIT.md`, `TUIKIT_PLAN.md`) moved to `archive/`.

## [0.1.0] - 2026-07-29

First public preview.

### Added
- **Core primitives**: `Point`/`Size`/`Rect` geometry, `Color` (truecolor/palette/default), `CellStyle`/`CellAttributes`, `Cell`, `CellBuffer` with per-row dirty tracking, `ISurface`/`BufferSurface` with clipped views, and text-drawing extensions.
- **Unicode**: self-contained `TextWidth` (wcwidth interval tables) and `Graphemes` segmentation (combining marks, emoji ZWJ, regional-indicator flags), identical across target frameworks.
- **Styled text**: fluent `Text.From("x").Bold().Red()` builder with per-span styles.
- **Terminal backend layer**: `ITerminalBackend`, in-memory `HeadlessBackend`, real `ConsoleBackend` (Windows `SetConsoleMode` / Unix `stty` raw mode), capability detection, ANSI/SGR sequence builders, and truecolor→256/16 quantization.
- **Rendering**: double-buffered `TerminalRenderer` with row-level diffing and SGR coalescing.
- **Layout**: developer-defined region model with per-axis constraints (fixed, end-anchored, stretch, proportional), a solver, minimum-size derivation, and a "terminal too small" block screen.
- **Content**: thread-safe `Pane` with mutable line handles, smart scroll lock, capacity eviction, atomic batches; word/hard text wrapping; a Markdown renderer; ANSI stripping; text selection with OSC 52 clipboard.
- **Input**: byte decoder (UTF-8, control keys, CSI/SS3, CSI u, SGR mouse, bracketed paste), key chords with a string parser, a command routing table with scopes/conflict policy/multi-key sequences, and a configurable Ctrl+C policy.
- **Mouse and links**: link registry with per-frame hit-testing, security-aware auto-linkify allowlist, and click-count synthesis.
- **Modals and notifications**: focus-trapping modal stack with async results and close refusal, plus non-focus-stealing toasts.
- **Widgets**: label, gauge, sparkline, progress bar, spinner, list, table, multi-line editor (undo/redo, kill/yank), text field, checkbox, and radio group.
- **Theming**: dark/light/high-contrast themes with named styles and an ASCII-border fallback.
- **Hosting**: `TuiApplication` with render and input loops, command dispatch, modal integration, non-TTY line degradation, terminal restoration, and a single-instance guard.
- **Diagnostics and testing**: frame statistics, input record/replay, a debug overlay, and a `Snapshot` helper for headless snapshot testing.
- **Example**: a full simulated agent-control harness demonstrating every capability, with a capability-coverage matrix.
- Repository scaffolding, four Touchstone test projects, CI workflow, and documentation (README, LICENSE, CLAUDE, conformance and coverage reports).
- **Ergonomics layer** (from `archive/POSSIBLE_IMPROVEMENTS.md`): `Pane` now implements `IWidget`, and `TuiApplication.Bind(regionId, IWidget)` binds any widget to a region (10.1). App verbs `Bind(chord, action)`, `Quit`, `Notify`, and the `AddPane`/`AddWidget`/`AddRegion` helpers (10.9); the `TuiApp.RunAsync` one-call bootstrap (10.10). Inline markup: `Markup.Parse` and `Pane.WriteMarkup` for `[bold red]…[/]` styling (10.4). Expanded theme roles - success/warning/error/info/selection/disabled - and `StyledText.Style` (10.16). A `Layout.Row`/`Layout.Column` split DSL with `LayoutSlot` (10.6).
- **New widgets**: `StatusBar` (10.7), `ScrollView` with vertical and horizontal scrollbars (10.2), `Collapsible` (10.13), `TabView` (10.14), `Tree<T>` (10.11), and `FuzzyList` (10.3).
- **Focus, forms, prompts, find** (tranche 2): a global `FocusManager` (10.20); `Form`/`FormField` with tab navigation and validation (10.15); async `ConfirmAsync`/`PromptAsync`/`SelectAsync` prompts (10.5); `Pane` incremental find with match highlighting and `TextEditor.Find`/`ReplaceAll`, surfaced as `Ctrl+F`/`Ctrl+H` bindings (10.21).
- **Mouse-capture toggle for native text selection**: `TuiApplication.MouseCaptureEnabled` / `ToggleMouseCapture()` hand the mouse back to the terminal at runtime, so users can drag-select and copy text with their terminal (to paste into another program) and then resume. The sample app binds it to **F12** and documents it in the help overlay; `Start()` honors the flag and setting it after start emits the enable/disable escape immediately.
- **Terminal image protocols (10.40)**: `SixelEncoder` and `KittyImageEncoder` turn a truecolor pixel grid into raw sixel / kitty escape sequences (palette-quantized + run-length-encoded for sixel; chunked base64 RGB for kitty) for terminals that support graphics, complementing the everywhere-portable `HalfBlockImage`.
- **POSIX signals on `netstandard2.0` (10.31)**: `AppLifecycle.HookPosixSignals` now falls back to a libc `signal()` compatibility shim on `netstandard2.0` (SIGINT/SIGWINCH/SIGTSTP/SIGCONT with per-OS numbers), where `PosixSignalRegistration` is unavailable; .NET 8+ continues to use the safer registration API.
- **Guided-tour live UI**: the example now surfaces the modal system directly - **F1**/**?** help overlay, **Ctrl+G** settings & actions menu (theme, icon mode, notifications, confirmation dialog), **Ctrl+T** theme cycle, **Ctrl+K** confirmation dialog, **Ctrl+N** notification toast - plus a landing page describing them.
- **Test suites renamed** from `TrancheNSuite` to descriptive names (e.g. `RichContentSuite`, `ChartsIconsColorSuite`, `ValueValidationSuite`, `ImageProtocolSuite`).
- **Guided-tour example**: running `TUIKit.Example` now launches a self-describing guided tour - a header names each feature, the left pane renders the live widget, and the right pane shows the code that builds it (PageUp/PageDown to browse 15 feature pages, arrows/Enter to interact, Ctrl+Q to quit). The original agent-control harness moved behind `--harness`, with a headless `--tour-once --page N` snapshot for CI/screenshots.
- **Key-binding editor & templates** (tranche 9): `KeyBindingSet`/`KeyBinding` model an editable, conflict-checked keymap, and `KeyBindingEditor` is an interactive settings widget that captures a key press to rebind a command (the user-configurable key bindings). Added a `tuikit-app` `dotnet new` template under `templates/` for scaffolding new apps (10.8).
- **Modal editing, links, lifecycle** (tranche 8): `ModalDispatcher`/`EditMode` route keys through vi-style modes with per-mode bindings and transitions (10.32); `LinkHints` assigns keyboard labels to links and `SystemClipboard` adds best-effort native clipboard read alongside the existing OSC 8 hyperlink and OSC 52 write support (10.34); `AppLifecycle` surfaces suspend/resume/resize/interrupt as events and wires POSIX signals on .NET 8+ Unix (10.31).
- **Banners and visual effects** (tranche 7): `Banner`/`BannerText` render large block-letter text from a built-in 5×5 font (10.36); `ISurface.DrawShadow` casts a drop shadow under a box (10.38); `Backdrop.Dim` dims a rendered buffer behind a modal (10.39); and `HalfBlockImage` renders truecolor pixel images at double vertical resolution with the ▀ glyph (10.40).
- **Splits, menus, files** (tranche 6): `SurfaceView` maps a sub-region of any surface into local coordinates, and `SplitView` uses it to divide an area between two children with an arrow-key-resizable divider that nests arbitrarily (10.22, 10.28); `MenuBar`/`Menu`/`MenuItem` provide a keyboard-driven menu bar with drop-downs (10.25); `FileBrowser` lists and navigates the file system with selection and activation events (10.35).
- **Reactive, animation, testing** (tranche 5): `Observable<T>` gives thread-safe one-way data binding with `Subscribe`/`Bind` (10.30); `Easing`, `Tween`, and a tick-driven `FrameTimer` provide deterministic animation and periodic callbacks (10.33); `MultiProgress`/`ProgressTask` render concurrent progress bars (10.24); and `WidgetTester` is a fluent headless harness for driving keys and asserting rendered output (10.23).
- **Charts, icons, color** (tranche 4): `BrailleCanvas` packs a 2×4 dot grid per cell for high-resolution drawing, with `LineChart` and `BarChart` built on it (10.27); an `Icons` catalog exposes common glyphs as Nerd Font, portable Unicode, and ASCII renderings selectable via `IconMode` (10.26); `ColorPicker` is an interactive RGB picker with channel sliders and a hex preview (10.37).
- **Diff, table, syntax, Markdown** (tranche 3): `DiffView` renders an LCS-based unified line diff with colored add/remove/context lines and optional syntax-highlighted context (10.12); `DataTable<T>` gives a columnar, sortable, virtualized table over any typed source (10.17); `SyntaxHighlighter` colors keywords, strings, numbers, and comments for C#/JS/TS/Python/JSON (10.18); the Markdown renderer now handles task lists, ordered lists, nested bullets, and tables (10.29).
- **User documentation**: `BUILDING_TERMINAL_APPS.md`, an exhaustive guide to building apps with the library, including a worked live-dashboard example and cross-platform/SSH/tmux guidance.
- Regions can declare a border via `WithBorder(BorderStyle, title)`: `None`, `Ascii`, `Line`, `Rounded`, `Double`, or `Thick`. The host draws the border, honors the theme's ASCII fallback, insets content for it, and folds it into the region's minimum size. `DrawBox` gained a `BorderStyle` overload. The example's tool, telemetry, and composer panels now use declarative rounded borders.
- `archive/POSSIBLE_IMPROVEMENTS.md`: a capability analysis versus the agent CLIs, the awesome-tuis catalog, and the C#/.NET frameworks (Spectre.Console, Terminal.Gui, Consolonia, Terminaux), with a tiered improvement roadmap.

### Changed
- `SplitView.MinRatio`/`MaxRatio` now clamp assignments to `[0.0, 1.0]`, `ResizeStep` rejects values outside `(0.0, 1.0]` with `ArgumentOutOfRangeException`, and the divider clamp is robust to an inverted min/max. Added dedicated value-validation and layout-DSL test suites asserting that every range-constrained input across the widgets (gauges, progress, sparkline, scroll view, split, color picker, braille canvas, tween, timer, cell buffer) and layout primitives (`AxisConstraint`, `LayoutSlot`, `Layout.Column`/`Row`) either clamps or throws, plus more markup, tab, tree, fuzzy-list, and form-input (text field, checkbox, radio group, editor/pane search) edge cases.
- Layout regions default to one cell of interior padding on every side, and `Padding` supports vertical as well as horizontal insets. Content and debug outlines no longer touch region edges.
- Themes now set an explicit background, so switching between dark, light, and high-contrast reverses the whole palette. Pane content composes over the theme background via `CellStyle.Over`.

### Fixed
- Modals (`Modal.ContentPadding`) inset their content from the border; the example's confirmation, palette, settings, and help dialogs now keep a cell of padding on every side.
- `DrawBox` clips an over-long title, and the example help overlay renders into a clipped, sized box so its text no longer spills outside the frame.
- The example transcript no longer stacks blank lines between streamed paragraphs and list items.

[Unreleased]: https://github.com/jchristn/TUIKit/commits/main
