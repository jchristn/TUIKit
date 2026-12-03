# Terminal Title Support: Plan

## Goal

Let a TUIKit app set the terminal tab/window title while it runs, and have TUIKit put the user's original
title back on every way out: clean quit, Ctrl+C, unhandled exception, process exit, and suspend (Ctrl+Z).

The first user is Mux, which will add a `/rename` command (like Claude Code's) that names the session and
shows that name in the terminal tab. The feature belongs in TUIKit because TUIKit already owns terminal
setup and teardown, and an app can't reliably restore the title on the exit paths that bypass its own code.

## Background: escape sequences

| Purpose | Sequence | String |
|---|---|---|
| Set title (icon name + window title) | `OSC 0 ; <title> BEL` | `"\u001b]0;" + title + "\u0007"` |
| Save (push) current title | `CSI 22;0 t` | `"\u001b[22;0t"` |
| Restore (pop) saved title | `CSI 23;0 t` | `"\u001b[23;0t"` |

- OSC 0 works in iTerm2, Terminal.app, Windows Terminal, VS Code, kitty, WezTerm, VTE (GNOME) and conhost
  (VT mode).
- Terminals can't reliably report their current title (the XTWINOPS 21t query is usually disabled), so
  use the xterm title stack to save and restore it. Terminals without the stack ignore those sequences;
  there the title simply stays after exit. That limitation is acceptable.
- **Strip control characters from titles** so a title can't inject escape sequences: remove C0
  (0x00–0x1F, including ESC, BEL and newlines), DEL (0x7F) and C1 (0x80–0x9F, including 0x9C, the 8-bit
  string terminator). Cap the length (for example 256 characters) without splitting a surrogate pair.

## Current code (TUIKit 1.13.1)

- `src/TUIKit/Terminal/Ansi.cs`: escape constants (`EnterAltScreen`/`ExitAltScreen` at about lines
  26–36). Add the new sequences here, plus a builder such as `Ansi.SetTitle(string)` that does the
  stripping.
- `src/TUIKit/Hosting/TuiApplication.cs`:
  - `EnterInteractiveModes()` / `ExitInteractiveModes()` (about lines 1412–1445) are the shared
    enter/exit pair used by Start/Teardown and both halves of `SuspendAsync`.
  - `InstallSafetyNet()` (about line 1450) handles Ctrl+C and ProcessExit.
- `src/TUIKit/Terminal/ConsoleBackend.cs`:
  - `OnProcessExit` (about line 292) writes a last-ditch reset string
    (`DisableMouse + … + ExitAltScreen + ResetAttributes`). Add the title restore here too, but only if a
    title was actually saved.
  - `Write`/`Flush` share a lock (`_WriteSync`), so title writes won't land in the middle of a frame.
- `ITerminalBackend` is implemented by `ConsoleBackend`, `HeadlessBackend` and
  `src/Test.Shared/Suites/PlainBackend.cs`, and possibly by downstream apps.
  **Don't add members to `ITerminalBackend`**, because that breaks implementers. Put the public API on
  `TuiApplication` and write through `_Backend.Write`. If `ConsoleBackend.OnProcessExit` needs to know
  whether to restore, use an internal flag or member on `ConsoleBackend`, not an interface change.

## Proposed API

```csharp
// On TuiApplication
public string? TerminalTitle { get; }        // the title currently set by the app, or null
public void SetTerminalTitle(string? title); // null or blank = restore the original title
```

### Behavior

1. The first non-null `SetTerminalTitle` call writes save (`CSI 22;0 t`) once, then OSC 0. Later calls
   only write OSC 0. Only save when the app actually sets a title; an app that never calls the API must
   produce the same bytes as today.
2. `SetTerminalTitle(null)` (or blank) writes restore (`CSI 23;0 t`) and marks the title as no longer
   saved. A later set saves again.
3. Calling it before `Start` or after `Stop` only stores the value. `Start` applies a stored title after
   `EnterInteractiveModes`. Calls while running write and flush right away, and must be safe from any
   thread (the backend lock covers the write; protect the state flags too).
4. Non-interactive backends (`!_Backend.IsInteractive`) write nothing.
5. Teardown (the `ExitInteractiveModes` path) restores if a title was saved.
6. `SuspendAsync` restores on suspend, so the shell gets its title back, and saves and sets the title
   again on resume.
7. The ProcessExit/Ctrl+C safety net restores if a title was saved, exactly once. Don't double-restore
   after a clean Stop; follow the existing `_ExitHandled` pattern.
8. Optional: a way to turn titles off (for example a `TerminalCapabilities` flag or a `TUIKIT_NO_TITLE=1`
   environment variable). Skip it if there's no clean place for it.

## Tests

Use the existing setup (`HeadlessBackend` / `PlainBackend` capture output). Cover:

- exact bytes for set, and save emitted only once across multiple sets
- restore on null, on Teardown and on suspend; save + set again on resume
- no title bytes at all when the API is never called (regression guard)
- stripping: ESC, BEL, `\n`, 0x9C and 0x7F removed; length capped; surrogate pair not split
- nothing written for a non-interactive backend
- a title set before `Start` is applied at `Start`

## Housekeeping

- Follow `CLAUDE.md` and the existing code style (region layout, XML doc comments on every public member,
  `ArgumentNullException` patterns).
- Add an `[Unreleased]` CHANGELOG entry under Added, and a short section in `BUILDING_TERMINAL_APPS.md`
  and/or the README. Mention tmux: inside tmux, OSC 0 sets the pane title, and the outer tab only changes
  with `set -g set-titles on`.
- Add a small demo to `TUIKit.Example` if it fits.
- This is an additive minor version (1.14.0). Don't publish, push or tag. Stop when it builds and the tests
  pass, and report the public API added and the files changed.

---

## Mux integration (after the TUIKit release)

Mux's slash commands use Mux's own `CommandDescriptor` / `MuxCommandCatalog` / `SlashCommandParser`
(`src/Mux.Cli/App/`), **not** TUIKit's `Command`. Changes to TUIKit's command types won't reach Mux's
slash commands; Mux has to wire `/rename` itself.

1. **Bump the TUIKit pin** in `src/Mux.Cli/Mux.Cli.csproj` (currently exact `1.13.0`) to the release with
   `SetTerminalTitle`.
2. **Register the command** next to the other session commands in `MuxTuiApp.cs` (around lines 357–381):
   ```csharp
   _Catalog.Add(new CommandDescriptor("mux.rename", "Rename session", null,
       () => HandleRenameArgument(string.Empty), "Session", new[] { "rename", "title" }, HandleRenameArgument));
   ```
3. **`HandleRenameArgument(string argument)`**:
   - `/rename <text>`: `SessionManager.RenameAsync(_ActiveSessionId, text)` (normalizes to 80 characters
     and sets `TitlePinned = true`), then `_App.SetTerminalTitle(updated.Title)`, then a confirmation
     notice.
   - `/rename` with no text: reuse the existing `RenameSessionAsync` prompt (`MuxTuiApp.cs` about line
     4268), filled in with the current title, then set the terminal title.
   - `/rename --reset`: unpin (`SetTitlePinnedAsync(id, false)`) and call `_App.SetTerminalTitle(null)`.
   - Make the session browser's existing "Rename session" action also update the terminal title when it
     renames the active session.
4. **Session switches**: when `_ActiveSessionId` changes (resume from the session browser, new session),
   set the terminal title to that session's pinned title, or `null` if it has none.
5. **Optional**: the store watcher (`MuxTuiApp.cs` about line 291) can update the terminal title when the
   active session is renamed on another device (desktop, cloud, mobile).
6. **Name collisions**: check that no built-in skill is named `rename` or `title`. Commands take priority
   over skills, so such a skill would stop being callable by name.
7. **Tests** (`Test.Shared`): `/rename` and `/title` route to the handler; set / bare / `--reset` behavior;
   the terminal title follows session switches.
8. **Docs**: CHANGELOG, README command list, and the tmux note.

### Later (not in v1)

Automatic tab titles from the conversation topic via the existing `SessionTitleGenerator`, behind a
setting such as `terminalTitle: auto | manual | off`.
