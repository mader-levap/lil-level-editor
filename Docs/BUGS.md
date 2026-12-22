# Bug review

- **Date:** 2026-12-22
- **Reviewed:** editor commit `3c2309d`, `LostInLimbo.LevelGen` 0.0.39 (`df7c6c3`), Stride 4.4.3, Gum.Stride 2026.12.2.1
- **Scope:** real defects only (crashes, wrong results, lost data, races, leaks). Style and refactoring were left out. Line numbers are those of the reviewed commit. Fixed since the review: BUG-01, BUG-02, BUG-03, BUG-04, BUG-06, BUG-07, BUG-08, BUG-09, BUG-10, BUG-11, BUG-12, BUG-13.

No High bug was found. Paths are relative to `LostInLimbo.LevelEditor.Game/`.

| Id | Severity | Status | Title | Location |
|---|---|---|---|---|
| [BUG-01](#bug-01) | Medium | **Fixed** 2026-12-22 | One unreadable value discards the whole settings file | `Services/Settings/EditorSettingsSerializer.cs:73`, `:115` |
| [BUG-02](#bug-02) | Medium | **Fixed** 2026-12-22 | Any web page can make the editor overwrite a file | `Extra/Inspect/WorldInspectServer.cs:173`, `Extra/Inspect/WorldInspector.cs:586` |
| [BUG-10](#bug-10) | Medium | **Fixed** 2026-12-22 | Mouse look stays on after switching to another window | `Input/BasicCameraController.cs:239` |
| [BUG-03](#bug-03) | Low | **Fixed** 2026-12-22 | Window jumps between two sizes at startup | `Services/Window/WindowService.cs:414` |
| [BUG-04](#bug-04) | Low | **Fixed** 2026-12-22 | Maps panel blocks an export with an outdated directory notice | `Ui/Gum/App/Menu/Maps/MapsPanelModel.cs:272` |
| [BUG-06](#bug-06) | Low | **Fixed** 2026-12-22 | Monitor changes after startup are not noticed | `Services/Window/WindowService.cs:458`, `:484` |
| [BUG-07](#bug-07) | Low | **Fixed** 2026-12-22 | Huge `map/cells` box passes the size limit and never ends | `Extra/Inspect/WorldInspector.cs:439` |
| [BUG-08](#bug-08) | Low | **Fixed** 2026-12-22 | Deleting an animation file named `.json` throws | `Extra/Machinima/Library/MchLibrary.cs:171` |
| [BUG-09](#bug-09) | Low | **Fixed** 2026-12-22 | Directory access on the game thread can freeze the UI | `Ui/Gum/App/Menu/Maps/MapsPanelModel.cs:220`, `:271`, `:307`, `:331` |
| [BUG-11](#bug-11) | Low | **Fixed** 2026-12-22 | Level stays on screen after a resumed run is stopped | `Services/LevelReal/PublishedWorldCheck.cs:46` |
| [BUG-12](#bug-12) | Low | **Fixed** 2026-12-22 | UI drag stays on after switching to another window | `Ui/Gum/Components/GraphVisualizer/GumGraphViewport.cs:386` and Gum's own controls |
| [BUG-13](#bug-13) | Low | **Fixed** 2026-12-22 | Window shifts at every start on the second monitor | `Services/Window/WindowService.cs:447` |

**Severity.** High: crash, hang, lost data or wrong level shown. Medium: wrong behavior with a workaround, or limited loss. Low: rare or cosmetic, even if the effect itself is a crash.

**Status.** Confirmed: reproduced, or proven from code (the entry says which). Plausible: the entry says what is missing.

## Medium

### BUG-01

**One unreadable value discards the whole settings file**

- **Fixed (2026-12-22):** Each section is read on its own, and only a damaged one gets its defaults. The first save after a problem keeps the old file as `editor-settings.bad.json`, and a notice at startup lists the problems. Tested headless and in the running editor. The text below describes the state before the fix.
- **What happens:** All settings return to defaults (forms, options, window position, camera, selected animation, maps directory). The next save (Apply in Options, or exit) overwrites the file, so the old values are gone. There is only a warning in the log and no backup.
- **Trigger:** Any of these:
  - An unknown enum name, for example `"windowMode": "Fullscreen"`, from a hand edit or a newer build.
  - A value of the wrong type anywhere in the file.
  - An increase of `CnfLevelGeneration.CurrentConfigVersion` in the library. This one will happen to every user at the next such update.
  - The file cannot be read at startup (`IOException`), for example because another program locks it.
- **Cause:** `Deserialize` reads the file in one go and throws for the whole file. `Validate` (`:115`) does the same for the config version. `SettingsService.Load` (`Services/Settings/SettingsService.cs:62`) turns every failure into defaults. This contradicts the class documentation: "one bad option never discards the other sections" and "older and newer editor builds can share one file".
- **Evidence:** Reproduced. After changing only `windowMode`, or only `configVersion`, the loaded maps directory and animation were null, and the next save removed them from the file.
- **Suggested fix:** Read each section separately and use the default only for a section that fails. Reset only the level generation section when the config version differs. Copy a file that could not be read completely to `editor-settings.bad.json` before the first save.
- **Test:** Load JSON with an unknown `windowMode` and check that `Maps.Directory` survives. The same with another `configVersion`.

### BUG-02

**Any web page can make the editor overwrite a file**

- **Fixed (2026-12-22):** `InspectRequestGuard` refuses every request of a foreign web page. `export` needs a POST with the header `X-Lil-Inspect: 1`, which a web page cannot send without permission. The export goes through a temporary file, so a failed one keeps the old file. Before the fix the attack worked in Edge from a page on another local address (image, form and `fetch`), but Edge itself blocked it when the page counted as a public web site. After the fix the file stayed unchanged in all cases. The text below describes the state before the fix.
- **What happens:** `GET /export?path=...` replaces the file at that path with a world file. A web page opened in a browser on the same computer can send that request, for example as an image address.
- **Trigger:** A Debug build runs with a generated world, and the user opens a page that requests `http://localhost:47811/export?path=<path>`. The page has to guess a path the user can write to. It cannot read the answer.
- **Cause:** The server checks only that the client is local and that the method is GET. A browser is a local client, and GET image requests need no permission from the server. The export overwrites without asking (`File.Create`).
- **Evidence:** Reproduced against the real server with the headers a browser sends for a foreign image (`Origin: https://evil.example`, `Sec-Fetch-Site: cross-site`): answer 200, and a text file was replaced by 380,788 bytes of world data. Not tried with a real browser; some browsers ask the user before a page may reach local addresses.
- **Also:** `File.Create` empties the target before writing, so a failed export destroys the old file. `MapFileService.Write` avoids this with a temporary file.
- **Suggested fix:** Make export a POST that requires a custom header, which a foreign page cannot send without permission; reject any request with a foreign `Origin` or `Sec-Fetch-Site: cross-site`. Write through a temporary file. The MCP client and `AGENTS.md` ("GET only") change with it.
- **Test:** Send the request above to `WorldInspectServer` and expect 403 and an unchanged file.

### BUG-10

**Mouse look stays on after switching to another window**

- **Fixed (2026-12-22):** `MouseLookGate` lets the camera turn only while Stride and Windows both report the right button as held, the editor's window has focus, and the pointer is not over the UI. Nothing has to be remembered between frames, so this is simpler than the suggestion below. The decision is tested headless, and the user confirmed the fix in the running editor. The text below describes the state before the fix.
- **What happens:** After returning to the editor, the camera still turns with the mouse although no button is held. Pressing the right button again fixes it.
- **Trigger:** Hold the right mouse button over the level, press Alt+Tab, release the button in the other window, return.
- **Cause:** The other window receives the release. Stride's `MouseWinforms` does not clear held buttons when focus is lost, so `Input.IsMouseButtonDown(MouseButton.Right)` stays true and `BasicCameraController` continues the look. Keys do not have this problem: Stride compares held keys with Windows every frame.
- **Evidence:** Confirmed by the user in the running editor, 2026-12-22. The cause is from the Stride source.
- **Suggested fix:** End the look when `Game.Window.Focused` is false, and do not start it again until the button was really released. Checking the focus alone is not enough, because Stride still reports the button as held after the return. Waiting for a new press event is not enough either: Stride ignores the first press after the return, because it thinks the button is already down. Asking Windows for the real button state (`GetAsyncKeyState`, minding swapped mouse buttons) avoids both.
- **Test:** Move the decision into a small engine-free class fed with focus and button state. Lose focus while looking, return with the button still reported as down but physically up: no look.

## Low

### BUG-03

**Window jumps between two sizes at startup**

- **Fixed (2026-12-22):** One method (`WindowService.FitWindowedSize`, rule in `WindowSizeMath.FitToMonitor`) decides the size both when a size is applied and when it is checked. Tested headless and in the running editor: with the size from the report saved, the client size is 2560×1600 from the first moment on. The text below describes the state before the fix.
- **What happens:** The window appears too large, shrinks, grows and shrinks again within about half a second.
- **Trigger:** The saved windowed size fits the monitor but not its work area (monitor minus task bar and window frame). The default 1920×1080 on a 1920×1080 monitor is such a case. Applying such a size in Options goes through the same code.
- **Cause:** `ApplyWindowed` fits the size to the full desktop (`:414`). The size guard (`ComputeWantedSize`, `:292`) fits it to the usable client area and corrects it afterwards.
- **Evidence:** Reproduced on a 3840×2160 monitor with that size saved. Client size over time: 3840×2130, 2560×1600 (+132 ms), 3840×2130 (+148 ms), 2560×1600 (+554 ms). With 1920×1080 on the same monitor the size never changed. This is separate from the janky resizing noted in `TODO.md`.
- **Suggested fix:** Use `UsableClientSize` in `ApplyWindowed` too.
- **Test:** Move the choice of the size into `WindowSizeMath` and check that applying and guarding give the same result for a size equal to the desktop.

### BUG-04

**Maps panel blocks an export with an outdated directory notice**

- **Fixed (2026-12-22):** A directory that is shown successfully replaces the pending notice, and so does Enter on the directory already shown (a second way into this bug, found while fixing it). Leaving the box unchanged keeps the notice. Tested headless. The text below describes the state before the fix.
- **What happens:** Export (or Import) shows "The directory X does not exist, so this one is shown instead: Y", although the user has since entered Y correctly. The action does not run; a second click works.
- **Trigger:** Type a directory that does not exist and click elsewhere. Then type an existing directory and press Enter. Then press Export.
- **Cause:** `CommitDirectory` sets `_correctedFrom` but never clears it. Only opening the panel, changing the tab, clicking a row and showing the notice clear it.
- **Evidence:** Reproduced with `MapsPanelModel`: the notice named the old directory, and nothing was written.
- **Suggested fix:** Clear `_correctedFrom` at the start of every successful commit.
- **Test:** The steps above; expect one write and no open dialog.

### BUG-06

**Monitor changes after startup are not noticed**

- **Fixed (2026-12-22):** Monitors and their sizes are read from Windows (`NativeWindowMethods`), and read again when Windows reports a change (`MonitorMessageListener`). A borderless window covers its monitor again after a change, and the Options panel is told about it. Tested headless and in the running editor (starting on, and moving between, two monitors); the user confirmed the change of the resolution by hand. Connecting a monitor was not tried. The text below describes the state before the fix.
- **What happens:** After a monitor is connected or its resolution changes while the editor runs, the editor still works with the monitors found at startup. On a new monitor the resolution list and borderless size are those of the first monitor. After a resolution change, borderless keeps the old size.
- **Trigger:** Connect a monitor, or change the resolution in Windows, while the editor is open. Then open Options or switch to borderless.
- **Cause:** `WindowService` reads `Adapter.Outputs` again on every call, and its documentation relies on that ("Read again on every call: monitors can change while the app runs"). On Direct3D, Stride fills that list once, when the adapter object is created (`GraphicsAdapter.Direct3D.cs:192-211`), and `DesktopBounds` is stored then too.
- **Evidence:** Confirmed by the user in the running editor, 2026-12-22: after the Windows resolution was lowered, the resolution box for borderless still showed 3840×2160. The cause is from the Stride source, and the wrong window size after Apply follows from it. Connecting a monitor was not tried.
- **Suggested fix:** Take monitor rectangles from Windows (`EnumDisplayMonitors`, `GetMonitorInfo`), as already done for the work area. Use Stride only for the list of display modes.
- **Test:** By hand: start in windowed mode, change the Windows display resolution, then choose "Borderless fullscreen" in Options. The box must show the new size, and after Apply the window must fill the screen.

### BUG-07

**Huge `map/cells` box passes the size limit and never ends**

- **Fixed (2026-12-22):** A box outside the library's coordinate limits (8192 cells from the origin on every axis) is refused with status 400 before the volume is used. Within the limits the volume cannot overflow. Tested headless and in the running editor. The text below describes the state before the fix.
- **What happens:** The request never finishes and keeps one processor core busy until the editor closes.
- **Trigger:** `map/cells` with `box=0,0,0,2097152,2097152,4194304`, over HTTP or the MCP tool `map_cells`.
- **Cause:** `LilBox.Volume` multiplies in `long`. These sizes give 2^64, which wraps to 0, so the check against 262,144 cells passes.
- **Evidence:** Reproduced; the request had not finished after 5 seconds.
- **Suggested fix:** Check every axis against the limit before the volume, and require `box.IsWithinLimits`.
- **Test:** The box above; expect status 400.

### BUG-08

**Deleting an animation file named `.json` throws**

- **Fixed (2026-12-22):** `Rescan` skips files whose name `Save` and `Delete` would refuse, with a warning in the log, so everything listed can be deleted. Tested headless. The text below describes the state before the fix.
- **What happens:** The delete throws an `ArgumentException` that nothing catches. Confirmed with Enter, it leaves a script's `Update`, which ends the application.
- **Trigger:** A file named exactly `.json` in the machinima folder; select it, press Delete, confirm.
- **Cause:** `Rescan` lists the file (`:81`), but `ValidateFileName` rejects a name that is only the extension.
- **Evidence:** The exception was reproduced with `MchLibrary`. The path to the crash is from code.
- **Suggested fix:** Skip such names in `Rescan`, using the same check for both.
- **Test:** A folder with `.json`: either not listed, or deletable.

### BUG-09

**Directory access on the game thread can freeze the UI**

- **Fixed (2026-12-22):** `MapsPanelModel` finds and lists directories on a worker, and also checks there whether an export file exists. After 0.3 seconds the panel shows "Opening …". Meanwhile it can be closed, another directory can be entered and the tab can be switched. Tested headless and in the running editor with a network address that does not answer: the longest time without a reaction was 26.7 seconds before the fix and 0.04 seconds after it. The text below describes the state before the fix.
- **What happens:** The whole editor stops until Windows gives up on an unreachable directory.
- **Trigger:** The saved or typed maps directory is on a network drive that is not available. Opening the Maps panel is enough.
- **Cause:** `Resolve` and `List` run directly in the UI call, while reading and writing maps run in the background. `AGENTS.md` forbids blocking file access in `Update()`. `MchLibrary.Rescan` reads all animation files the same way, but from a local folder.
- **Evidence:** Reproduced with a saved directory on an address that does not answer: the editor froze for 26.7 seconds after a click on Maps. An unknown computer name blocks for 1 second; a missing local directory or drive letter does not block.
- **Suggested fix:** Run `Resolve` and `List` through the existing background work of `MapsPanelModel`.
- **Test:** A fake file service that blocks in `List`; `Open()` must return at once.

### BUG-11

**Level stays on screen after a resumed run is stopped**

- **Fixed (2026-12-22):** `Decide` keeps the level only while the run is running, and clears it for every other result without a world. The stop was tested in the running editor, with a paused run and with an imported unfinished map; the error only headless. The text below describes the state before the fix.
- **What happens:** The screen shows a level that no longer exists in the generator, as it was at the last pause. Export answers "There is no map to export". It stays until Clear, a new run or an import. The other ways to stop remove the level: Stop while paused clears it, and a run from scratch already clears it when it starts.
- **Trigger:** Pause a run (or import a paused map), continue it with Start, and press Stop before it ends. A continued run that ends with an error does the same.
- **Cause:** The library discards the world of a cancelled or failed run (`LevelGenSession.Cancel`, `World`). `PublishedWorldCheck.Decide` keeps the level for every result without a world, except `None` or when the run inputs changed. That is needed for `Running`, so the level does not disappear on every Step, but it also covers `Cancelled` and `Error`. The test `Decide_SameRunWithoutWorld_Keep` lists both, so this was chosen in the editor, but it does not match what the library does.
- **Evidence:** Reproduced in the running app on 2026-12-22 with the generation tools of the MCP server: three steps, then `generation_start` with `then=stop`. The status is `Cancelled` without a world, `summary` answers "No generated world", and the level is still drawn. The error case is proven from code and that test only.
- **Suggested fix:** In `Decide`, keep the level only while the result is `Running`; clear it for every other result without a world. Update the comments of `Decide` and `ILevelRealService.Sync`.
- **Test:** `Decide` without a world and with unchanged run inputs: `Keep` for `Running`, `Clear` for `Cancelled` and `Error`. This changes the existing test.

### BUG-12

**UI drag stays on after switching to another window**

- **Fixed (2026-12-22):** When the window loses focus while the left button is held, `LostPressGuard` ends the press: Stride gets the normal release message, and Gum forgets the press, so nothing is clicked. The value reached so far stays. Tested headless and in the running editor with mouse messages sent to its window (slider, graph view, Start button); the bug showed the same way before the fix. The user confirmed the fix by hand. A press on a graph node without moving still selects that node when the window loses focus. The text below describes the state before the fix.
- **What happens:** After returning to the editor, a slider, a scroll bar or the graph view keeps following the mouse although no button is held. This is BUG-10 for the left button.
- **Trigger:** Drag one of them with the left mouse button, press Alt+Tab, release the button in the other window, return.
- **Cause:** The same as for BUG-10: Stride keeps reporting the button as held. Gum's cursor appears to take its button state from Stride (`StrideGum.dll` refers to `DownButtons`), and the graph view reads that cursor.
- **Evidence:** Confirmed by the user in the running editor, 2026-12-22. The cause is from the Stride source and the references of `StrideGum.dll`.
- **Suggested fix:** Not the one of BUG-10, because Gum reads the button itself. Reporting the missed release to Gum could click the control under the pointer, so the drag has to be cancelled instead.
- **Test:** By hand: the steps above with a slider in Options and with the graph view.

### BUG-13

**Window shifts at every start on the second monitor**

- **Fixed (2026-12-22):** `WindowService.MoveFramedWindow` sets the position, reads it back and sets it once more if it differs; by then the window has the frame of its new monitor. Tested in the running editor: the position stayed the same over three starts. Going back from borderless to windowed uses the same method, but was not tried. There is no automated test, because the bug needs a real window and two monitors with different display scales. The text below describes the state before the fix.
- **What happens:** The window opens 3 pixels further left and 14 pixels higher than where it was closed. The new position is saved on exit, so the window creeps further with every start.
- **Trigger:** Two monitors with different display scales (here 150% on the main one, 100% on the second). Close the editor on the second monitor and start it again.
- **Cause:** Stride's `GameWindow.Position` is the client area, and its setter computes the outer position from the current frame. At startup that is the frame of the main monitor (11 pixels left, 45 on top). On the second monitor Windows shrinks the frame (8 and 31 pixels) and keeps the outer corner, so the client area moves by the difference.
- **Evidence:** Reproduced over three starts: 4400,300 became 4397,286, then 4394,272, then 4391,258.
- **Suggested fix:** Set the position again when it differs after the move.
- **Test:** In the running editor: the steps above; the position in the settings file must not change.

## Pause, Stop, Resume

This check was postponed because generation ends too fast to press the buttons in time. Done on 2026-12-22 in the running app with the generation tools of the MCP server, which give the same commands as the buttons (seed `mordor`, graph builder Linear):

| Commands | Result | Screen and buttons |
|---|---|---|
| Start, then Pause in the same frame | `Paused` at 80 % | Not looked at |
| Start on the paused run | `Finished` | Not looked at |
| Start, then Stop in the same frame | `Cancelled`, no world | Level gone, buttons right |
| Step, then Stop | `None`, "Discarded paused generation" | Not looked at |
| Three Steps, Start, then Stop in the same frame | `Cancelled`, no world | Level stayed (BUG-11), gone since the fix; buttons right |

Not covered: the mouse clicks themselves, and a Pause or Stop in the middle of a long step. Runs still take only 5 to 20 ms once the first one is done.

## Bugs outside this repository

- **LevelGen:** `LilBox.Volume` overflows for very large boxes without a warning in its documentation (cause of BUG-07).
- **Stride:** `GraphicsAdapter.Outputs` is never refreshed on Direct3D (cause of BUG-06). Mouse buttons are not released when the window loses focus (cause of BUG-10 and BUG-12).
- **Dependencies:** `dotnet build` reports known vulnerabilities (NU1902, NU1903) in the indirect packages `SixLabors.ImageSharp` 3.1.12 and `System.Security.Cryptography.Pkcs` 8.0.1.

## Coverage

- **Read:** all production code of the Game and MCP projects, the launcher, and the library parts the editor calls (session, world serializer, configuration, spaces, boxes). Tests were read only where they mattered for a finding.
- **Not tested:** a computer where the used graphics card has no monitor attached (some laptops with two graphics cards); no such hardware is available. `Adapter.Outputs` is empty there, which may affect borderless mode and the resolution list.
- **Not reviewed:** Stride assets, shaders, Game Studio settings, and generation logic in LevelGen.
- **Baseline:** the build has no errors and no compiler warnings; all 1,441 tests pass (1,421 editor, 20 MCP).
- **Live:** two starts without mouse or keyboard. Both ended with exit code 0 and an empty error output; window position and camera were restored and saved unchanged; the inspection endpoint answered. No level was generated in the running app, so drawing was checked only by reading.
- **Withdrawn:** BUG-05 (generation loop running during machinima playback). The user tried it on 2026-12-22: playback works fine and no frame from a wrong camera was seen. From code, a loop map can still move the camera during playback, but only when its overview lies farther away than the clip's camera, and only if `LevelRealScript` runs after `MchPlayerScript`.
- **Ruled out by hand:** a Maps notice that opens again when closed with Enter. The user tried it on 2026-12-22: after a mouse click on Import, Enter closes the notice and it stays closed. Reaching Import with Tab does not seem to work, so that way was not tried.
- **Suspected and ruled out:** settings lost by the shutdown order, a generation thread keeping the process alive, two threads using the inspected world, half-drawn levels after an exception, invalid numbers in the graph simulation, and slow graph layouts (110 nodes, the library's maximum, take well under a second).
