# Stride window resolution notes (Options → Graphics)

Research for the Graphics tab of the Options panel. It covers how to read the current window resolution, list the available resolutions, and switch to another one. It applies to this project's setup: Stride 4.4.3, Direct3D 12, Windows desktop. The Graphics tab built on it is described in §7; moving the window between monitors with different display scales is covered in §6b.

## Sources and confidence

Each finding is tagged with where it comes from:

- **[API]**: the member exists in the **4.4.3** assemblies. Checked by reflection against `Bin/Windows/Debug/Stride.Games.dll`, `Stride.Graphics.dll` and `Stride.Engine.dll`.
- **[src]**: behaviour read in the Stride source, `master` branch (`sources/engine/Stride.Games/GameWindow.cs`, `GraphicsDeviceManager.cs`, `GameBase.cs`, `Stride.Engine/Engine/Game.cs`). `master` may differ from 4.4.3 in details. Every member it mentions was checked to exist in 4.4.3.
- **[unverified]**: comes from a partial read of `GraphicsDeviceManager.cs`, whose second half was only summarized, or is an inference. **Check it live before relying on it.**
- **[live]**: confirmed in the running editor with a temporary spike, since removed; its code is in git history (`LostInLimbo.LevelEditor.Game/Spike/`) (Direct3D 12, NVIDIA RTX 2060 SUPER, two monitors: 3840×2160 at 60 Hz and 2560×1440 at 59.95 Hz). See [§6](#6-live-spike-results).

The live spike is done and removed: all six questions are answered (§6).

## 1. Objects involved

| Object | How to get it | Role |
|---|---|---|
| `GameWindow` | `Game.Window` (declared on `GameBase`) [API] | The OS window: client size, windowed/fullscreen request, resizing. |
| `GraphicsDeviceManager` | `Game.GraphicsDeviceManager` (on `Stride.Engine.Game`) [API] | Holds the *preferred* back buffer settings and applies them with `ApplyChanges()`. |
| `GraphicsPresenter` | `GraphicsDevice.Presenter` [API] | The swap chain that actually exists: back buffer size, fullscreen state. |
| `GraphicsAdapter` / `GraphicsOutput` | `GraphicsDevice.Adapter`, `adapter.Outputs` [API]; all adapters via `GraphicsAdapterFactory.Adapters` / `DefaultAdapter` [API] | GPU, and its monitors with their display modes. |
| `DisplayMode` | `output.SupportedDisplayModes`, `output.CurrentDisplayMode` [API] | A struct with `Width`, `Height`, `RefreshRate` (`Rational`: `Numerator`/`Denominator`), `Format`, `AspectRatio` [API]. |

In a script, these come through the script's `Game` (an `IGame`, so cast to `Game` for `GraphicsDeviceManager`) and its `GraphicsDevice`. In `LostInLimboEditor`, which derives from `Game`, they are direct members.

**Two different "resolutions"**, which can differ:
- the **window client size** (`Window.ClientBounds`);
- the **back buffer size**, which is the rendering resolution (`Presenter.BackBuffer.Width/Height`).

At startup the back buffer is clamped to the window (see §4). In windowed mode the two normally follow each other. In exclusive fullscreen the back buffer size is the display mode.

## 2. Reading the current resolution

| What | Read | Notes |
|---|---|---|
| Window client size | `Game.Window.ClientBounds.Width / .Height` (`Rectangle`) [API] | In window coordinates, which are pixels on Windows. Empty while the window is minimized [src]. |
| Rendering (back buffer) size | `GraphicsDevice.Presenter.BackBuffer.Width / .Height` [API], or `Presenter.Description.BackBufferWidth / BackBufferHeight` (fields of `PresentationParameters`) [API] | This is what the 3D view and the Gum canvas are rendered at. |
| Fullscreen? | `Game.Window.IsFullscreen` is the request [API/src]. `Presenter.IsFullScreen` is what the swap chain is in [API]. `GraphicsDeviceManager.IsFullScreen` is the preferred setting [API]. | Use `Presenter` for "what is really applied". |
| Borderless or exclusive fullscreen | `Game.Window.FullscreenIsBorderlessWindow` [API] | `true` means a borderless window at desktop resolution, and the back buffer takes that size. `false` means exclusive fullscreen at the requested size [src]. |
| Monitor's current mode | `GraphicsDevice.Adapter.Outputs[i].CurrentDisplayMode` (`DisplayMode?`) [API] | The desktop resolution and refresh rate of monitor *i*. |
| Monitor's area on the desktop | `Outputs[i].DesktopBounds` (`Rectangle`) [API] | Use with `Window.Position` (`Int2`) [API] to find which monitor the window is on. **Read once at startup**, see the note below. |
| DPI scale | `Game.Window.ScaleFactor` (`float`) [API] | Not needed for pixel sizes on Windows, but useful if the UI should scale. |
| Size changes | event `Game.Window.ClientSizeChanged` [API] | Fired for user resizing and for `SetSize` [src]. Zero sizes (minimize) are ignored [src]. |

**Do not read the current resolution from `GraphicsDeviceManager.PreferredBackBufferWidth/Height`** [live]. It is only the last value set through the device manager (at startup: the GameSettings value). `Window.SetSize` and user resizing change the window and the back buffer but leave it untouched. After `SetSize(1600×900)` it still read 1920×1080.

**Do not rely on `Adapter.Outputs` after startup.** On Direct3D, Stride fills the list once, when the adapter object is created, and stores `DesktopBounds` then too [src]. A monitor connected later is missing, and a monitor whose resolution was changed in Windows keeps the old size [live]. The editor therefore reads monitors from Windows (`Services/Window/NativeWindowMethods.cs`): `MonitorFromWindow` + `GetMonitorInfo` for the window's monitor, `EnumDisplayMonitors` for all monitors, and `EnumDisplaySettings` for the display modes. The last one takes about 20 ms per monitor, so its result is kept until the monitor changes. It gives the same distinct sizes as DXGI, which Stride's `SupportedDisplayModes` comes from (compared on both test monitors: 29 and 26 sizes) [live].

**When to read them again:** Windows sends the window a message for every change, so nothing has to be polled: `WM_DISPLAYCHANGE` (resolution changed, monitor connected or disconnected), `WM_DPICHANGED` (display scale), `WM_SETTINGCHANGE` with `SPI_SETWORKAREA` (taskbar) and `WM_WINDOWPOSCHANGED` (window moved). Stride does not pass these on. `Services/Window/MonitorMessageListener.cs` receives them by subclassing the window with WinForms' `NativeWindow`, and only sets a flag; `WindowService.Update` does the work.

## 3. Listing the available resolutions

### Exclusive fullscreen: real display modes

> **Exclusive fullscreen does not work in Stride 4.4.3 on Direct3D 12** [live] (§5, §6). The mode list below is still readable and useful for a windowed size list.

- **Where:** `GraphicsDevice.Adapter.Outputs[outputIndex].SupportedDisplayModes` [API].
- **What it holds:** every mode the monitor supports, as `DisplayMode` (width, height, refresh rate, pixel format).
- **To build a list for a dropdown:**
  - keep one back buffer format (the one the presenter uses: `Presenter.Description.BackBufferFormat`);
  - remove duplicate width × height pairs;
  - keep the refresh rates per size if a refresh-rate choice is wanted;
  - sort by pixel count.
- **Copy to an array** (`.ToArray()`) before storing or using it in lambdas or async code: `Outputs` and `SupportedDisplayModes` are `ReadOnlySpan<T>` in 4.4.3 [API].
- **Which output:** the index matches `GraphicsDeviceManager.PreferredFullScreenOutputIndex` [API]; the default is 0 [src]. For "the monitor the window is on", compare `Window.Position` / `ClientBounds` against each output's `DesktopBounds`.
- **What the list looks like** [live] (from the spike's mode dump on the test machine, §6):
  - **Every size is listed once per pixel format:** `R16G16B16A16_Float`, `R10G10B10A2_UNorm`, `R8G8B8A8_UNorm`, `R8G8B8A8_UNorm_SRgb`, `B8G8R8A8_UNorm`, `B8G8R8A8_UNorm_SRgb`. Filter by the presenter's back buffer format (here `R8G8B8A8_UNorm`) or the list is six times too long.
  - **Refresh rates include fractional NTSC values** (59.94, 119.88, 143.91 Hz) next to whole ones (60, 120, 144.14 Hz). Round them for display, but keep the exact `Rational` for applying the mode.
  - **Sizes run from 640×480 to the native size**: 25 sizes on the 4K monitor, 22 on the 1440p one. They include odd ones (1176×664) and 4:3, 5:4 and 16:10 sizes. Sorting by pixel count gives a sensible order.
  - **Skip adapters without outputs.** `GraphicsAdapterFactory.Adapters` also lists "Microsoft Basic Render Driver", which has none.
  - Each monitor has its own list and its own `CurrentDisplayMode`, so the list must be built for the output the window is (or will be) on.
- **Closest match:** `GraphicsOutput.FindClosestMatchingDisplayMode(ReadOnlySpan<GraphicsProfile>, DisplayMode)` [API] finds the closest supported mode to a requested one. **On Direct3D 12 it throws** `COMException 0x887A0001` (`DXGI_ERROR_INVALID_CALL`) [live], both when called directly and when the device manager calls it during `ApplyChanges()` with `IsFullScreen = true`. Do not use it. To restore a saved mode, search the `SupportedDisplayModes` array yourself.

### Windowed: any size up to the monitor

There is no list of windowed sizes: the window can be any size. The usual approach:
- take a fixed list of common sizes (1280×720, 1600×900, 1920×1080, 2560×1440, …), or the distinct sizes from `SupportedDisplayModes`;
- keep only those that fit the monitor's `DesktopBounds`.

The window frame and taskbar take some space, so the largest size may not fit exactly. Treat "fits" loosely or leave a margin.

### Borderless fullscreen: no choice

The size is always the monitor's desktop area (`DesktopBounds` of the output the window is on) [live, manual borderless in §5].

## 4. How Stride sets the size at startup (and why it matters here)

Order of events [src]:
1. The `Game` constructor creates `GraphicsDeviceManager`. Its defaults are a 1280×720 back buffer, 60 Hz preferred refresh rate and output 0.
2. `Game.PrepareContext()` loads the **GameSettings** asset. When `AutoLoadDefaultSettings` is on (the default), it copies `DefaultBackBufferWidth/Height` (when > 0) into `PreferredBackBufferWidth/Height`.
   - **This project's asset:** `Assets/GameSettings.sdgamesettings` sets `DefaultBackBufferWidth: 1920`, `DefaultBackBufferHeight: 1080`, and now `AdaptBackBufferToScreen: false`. It was `true` until the spike; it was turned off in Game Studio because it breaks runtime resolution changes (see below and §6).
3. `GameBase.Run()` copies the preferred back buffer size into `Context.RequestedWidth/Height`. That is the size the window is created with. The source marks it as `// TODO temporary workaround as the engine doesn't support yet resize`.
4. `Game.ConfirmRenderingSettings(gameCreation: true)` **clamps** the preferred back buffer to the window's client size, unless `GraphicsDeviceManager.SkipBackBufferClampToWindow` [API] is set. With `AdaptBackBufferToScreen` it then adjusts one dimension to the window's aspect ratio. The source comment says this can also run later at runtime.
   - **Live: it does run at runtime, and it fights resolution changes** [live]. With `AdaptBackBufferToScreen: true`, whenever the window's aspect ratio changed, Stride kept the device manager's preferred *width*, recalculated the *height* from the new aspect ratio, and applied that to the back buffer **and the window**:
     - `SetSize(1024×768)` from a 1920×1080 window gave a **1920×1440** window, bigger than requested. That would not even fit on a 1080p monitor.
     - Back buffer 1024×768 + `ApplyChanges` on a 16:9 window gave **1024×576**.
     - Changes that kept the aspect ratio (16:9 → 16:9) came out as requested.
   - **Keep `AdaptBackBufferToScreen` off** for a resolution option. With it off, every size above came out exactly as requested. The setting is meant for mobile screens and rotation.
5. **The window is shown right after it is created** [src, master]: `GamePlatform.Run` creates it and raises `WindowCreated`; `GameBase`'s handler sets `Window.Visible = true` (when `MakeWindowVisibleOnRun`, default true), **before** `Game.Initialize`, device creation, `LoadContent` and `BeginRun`. So a position or mode set in `BeginRun` makes the window visibly jump. No position is set by Stride; WinForms' default placement applies.
   - **Fix used here:** `LostInLimboEditor`'s constructor sets `MakeWindowVisibleOnRun = false` (protected property on `GameBase`, present in 4.4.3), and `BeginRun` places the window (position, and borderless if saved) and then sets `Window.Visible = true`.
6. `LostInLimboEditor.BeginRun()` sets `Window.AllowUserResizing = false` (`Main/LostInLimboEditor.cs`).

Which value wins:
- A value set **after `base.PrepareContext()`** in a `PrepareContext` override wins over the GameSettings asset, and the window is *created* at that size. **This is the place to apply a saved resolution at startup:** it avoids a visible resize after the window opens. Confirmed live: 1280×720 set there gave a window that opened at that size with no resize. It matches where `LostInLimboEditor` already registers services.
- A value set **before `base.PrepareContext()`**, or in the constructor, is overwritten by the asset.
- A value set in `Initialize()` / `BeginRun()` comes after the window was created, so it needs a runtime change (§5).
- **Caveat:** the saved options are loaded by `UiMain` today (§ "Saving" in the options work), which runs much later than `PrepareContext`. Applying the resolution at window creation would need the graphics options read earlier, in `LostInLimboEditor.PrepareContext`. The other options can stay where they are.

## 5. Changing the resolution at runtime

General rules:
- **Thread:** change sizes from the **game thread**: a script's `Update`, or a Gum click handler, since Gum events fire during the game update.
- **When it applies:** window events are delayed to the start of a frame (`DelayWindowEvents`) [src]. The new size applies at a frame boundary, not instantly, and the old size may still be reported in the same frame.
- **`GraphicsDeviceManager` setters only record a change.** The setters for `PreferredBackBufferWidth/Height`, `IsFullScreen`, `PreferredRefreshRate`, `PreferredFullScreenOutputIndex`, `SynchronizeWithVerticalRetrace`, … only mark the settings as changed. **Nothing happens until `ApplyChanges()`** [src].
  - `ApplyChanges()` does nothing if there is no device yet or nothing changed [src].
  - Setting a new width, height or `IsFullScreen` also drops a pending user resize [src].
- **Device re-creation:** `ApplyChanges` resizes the presenter (`Presenter.Resize(width, height, format)`) instead of re-creating the device [unverified]. **For windowed changes this is confirmed** [live]: neither `SetSize` nor back buffer + `ApplyChanges` raised `DeviceCreated` / `DeviceDisposing`, and the level, materials and Gum UI survived. Fullscreen is still to be checked (§6).

### Windowed: change the window size

```csharp
// Resizes the OS window now; ClientSizeChanged follows and the back buffer is resized to match.
Game.Window.SetSize(new Int2(width, height));
```

- `GameWindow.SetSize(Int2)` [API] resizes the window through the platform and then raises `ClientSizeChanged`. Its doc says "This will trigger a backbuffer resize too" [src]. It is not obsolete.
  - **Confirmed** [live]: the window and back buffer both took the requested size within 3 frames (1280×720, 1600×900, and 1024×768 once `AdaptBackBufferToScreen` was off). The window kept its position. Gum re-laid out correctly, the 3D view was not stretched, the mouse still lined up with the UI, and the device was not re-created.
- In windowed mode the new size is also stored in `Window.PreferredWindowedSize` [src, live].
- Setting `Window.PreferredWindowedSize` alone **does not resize** the window. It is only the size remembered for the next switch back to windowed. The user resizing the window overwrites it [src].
- The other way, `GraphicsDeviceManager.PreferredBackBufferWidth/Height` plus `ApplyChanges()`, **also resizes the window** in windowed mode, not only the back buffer, so nothing is stretched [live]. It has a trap, though:
  - `ApplyChanges` does nothing unless a value *differs* from what the device manager has stored [src, live].
  - The stored preferred size is not updated by `SetSize` or user resizing, so it goes stale.
  - Live example: preferred size 1024×768 left over from an earlier change, window resized to 1600×900 with `SetSize`, then preferred 1024×768 + `ApplyChanges` again: **nothing happened**. From a fresh start (preferred 1920×1080) the same steps gave 1024×768 as expected.
- **Use `Window.SetSize` for windowed resolution.** It always acts on the real window. The device manager's fullscreen route does not work at all on Direct3D 12 (below).

### Exclusive fullscreen at a chosen display mode

> **Does not work in 4.4.3 on Direct3D 12** [live]. `ApplyChanges()` with `IsFullScreen = true` goes through `GraphicsDeviceManager.FindBestDevice` → `GamePlatform.FindBestDevices` → `GraphicsOutput.FindClosestMatchingDisplayMode`, which throws `COMException 0x887A0001` (`DXGI_ERROR_INVALID_CALL`) before anything changes. Calling `FindClosestMatchingDisplayMode` yourself throws the same way. Skipping it in our code does not help, because the device manager calls it itself. The snippet below is kept for reference only (e.g. a future Stride version).

```csharp
var deviceManager = game.GraphicsDeviceManager;
game.Window.FullscreenIsBorderlessWindow = false;           // exclusive
deviceManager.PreferredFullScreenOutputIndex = outputIndex; // which monitor
deviceManager.PreferredBackBufferWidth = mode.Width;
deviceManager.PreferredBackBufferHeight = mode.Height;
deviceManager.PreferredRefreshRate = mode.RefreshRate;      // Rational
deviceManager.IsFullScreen = true;
deviceManager.ApplyChanges();
```

- On Direct3D 11/12 DXGI enters and leaves exclusive fullscreen itself and resizes the window (`SwapChainTakesExclusiveFullScreen`) [src].
- ~~There is also a window-side route~~ (set `Window.PreferredFullscreenSize`, then `Window.IsFullscreen = true`, and let the device manager react to `FullscreenChanged`). **It does not work in 4.4.3** [live]: setting the window flags only stores them. The window, swap chain and device manager's `IsFullScreen` do not change (§6).
- The exception is thrown before any window or swap chain change, so the app keeps running windowed. But `IsFullScreen` stays `true` in the device manager afterwards; reset it to `false` if this is ever attempted.

### Borderless fullscreen (desktop resolution)

#### Stride's own route (does not work)

```csharp
game.Window.FullscreenIsBorderlessWindow = true;
game.Window.IsFullscreen = true;
```

The window covers the monitor at its desktop resolution, and the back buffer takes that size whatever was requested [src]. Changing `FullscreenIsBorderlessWindow` while already fullscreen raises `FullscreenChanged` immediately [src].

**Live: the snippet above does nothing in 4.4.3** [live]. After it, `Window.IsFullscreen` and `FullscreenIsBorderlessWindow` read `true`, but the window kept its size and position, the swap chain was not fullscreen, the device manager's `IsFullScreen` stayed `false`, and there were no device events. Nothing reacts to the window flags by itself.

Adding `GraphicsDeviceManager.IsFullScreen = true` and `ApplyChanges()` to the flags does not help: it throws in `FindClosestMatchingDisplayMode`, like exclusive fullscreen (above) [live]. Stride's fullscreen code looks up a display mode even for borderless.

#### Manual borderless (works, recommended)

Borderless fullscreen built only from windowed calls [live]:

```csharp
GameWindow window = game.Window;
Rectangle desktop = outputTheWindowIsOn.DesktopBounds;       // GraphicsDevice.Adapter.Outputs
savedFramedPosition = window.Position;                        // remember the framed window ourselves
savedFramedSize = new Int2(window.ClientBounds.Width, window.ClientBounds.Height);

window.IsBorderLess = true;                                   // no frame or title bar
window.Position = new Int2(desktop.X, desktop.Y);
window.SetSize(new Int2(desktop.Width, desktop.Height));
```

Leaving it:

```csharp
window.IsBorderLess = false;
window.SetSize(savedFramedSize);
window.Position = savedFramedPosition;
```

- **Result:** the window covers the whole monitor, taskbar included, with no frame. Client area and back buffer are exactly the desktop size (3840×2160 at 0,0 on the test machine). The 3D view is sharp and the Gum UI lines up with the mouse.
- **No device re-creation:** 0 created / 0 disposing and the same device instance, through repeated switching.
- **Stride sees an ordinary window:** `Window.IsFullscreen`, `Presenter.IsFullScreen` and the device manager's `IsFullScreen` all stay `false`.
- **"Which monitor":** the one Windows names for the window (`MonitorFromWindow`: the largest part of the window, or the nearest monitor). It worked on both monitors.
- **After a resolution change** the monitor under the window is not always the right one: when a 4K monitor becomes 1080p, a window that covered it can overlap the neighbour more than its own monitor. So `WindowService` remembers the monitor it covers and follows that one (`BorderlessMonitorChoice`).
- **Alt-tab** [live]: switching away and back is instant, with no flash or mode change. The taskbar shows while another window is active and is hidden again when the editor comes back. Size, position, UI and 3D view are unchanged.
- **Minimise and restore** [live]: minimising with Win+D, then restoring from the taskbar or with alt-tab, brings the window back at the full monitor size, frameless, with the UI and 3D view correct and no device reset.
  - **Win+Down and Win+M do nothing** while frameless. Windows applies them only to windows that have a minimise button or title bar, and the frameless style removes them. With the frame on, they work. This is common for borderless games, so it is acceptable. If wanted later, Win32 calls could add the minimise-box style back after going borderless.
- **Save the framed size yourself.** `Window.PreferredWindowedSize` follows the window, so it reads 3840×2160 while borderless and can't be used to restore the framed size.
- **Cosmetic:** the first switch back to a framed window changed the window's outer size slightly; the client size and position were restored exactly, and later switches were stable. Probably the frame style Windows gives back differs a little from the one Stride creates at startup. Fixing it would need Win32 calls (the outer rectangle is not exposed); not worth it.

### Back to windowed

- From manual borderless: see above (frame on, saved size, saved position).
- Stride's own fullscreen routes never get as far as fullscreen on Direct3D 12, so their "back to windowed" path is moot.

## 6. Live spike results

The spike `Spike/ResolutionSpike.cs` adds a temporary bottom-left Gum panel. It shows a readout of the window, back buffer, device manager, monitor 0 and device-creation counts, and has one button per action. Every action logs the readout before it and 3 frames after it. `Spike/ResolutionSpikeStartup.cs` covers question 6. It was hooked in by two lines marked `// TEMPORARY spike` in `UiMain` and `LostInLimboEditor`. All of it has been removed; the code is in git history.

Test machine: Direct3D 12, NVIDIA GeForce RTX 2060 SUPER. Two monitors: output 0 is 3840×2160 / 60 Hz at desktop (0, 0), output 1 is 2560×1440 / 59.95 Hz at desktop (3840, 0). The editor window was on output 0. The editor starts at 1920×1080 from GameSettings.

| # | Question | Status | Result |
|---|---|---|---|
| 1 | `Window.SetSize` in windowed mode: does the back buffer follow, and does Gum? | **Answered** | Yes. Window and back buffer take the size within 3 frames, `PreferredWindowedSize` follows, Gum re-lays out, no stretching, mouse lines up. |
| 2 | Back buffer + `ApplyChanges()` in windowed mode: window or only back buffer? | **Answered** | The window resizes too. But it is a no-op when the value equals the device manager's stale stored size (§5). Use `SetSize` for windowed. |
| 3 | Exclusive fullscreen with Gum's Skia backend on Direct3D 12; alt-tab | Answered | Stride's fullscreen does not work on Direct3D 12: window flags only store values; the device manager route (borderless or exclusive) throws `0x887A0001` in `FindClosestMatchingDisplayMode`. **Manual borderless works** (§5): full monitor, sharp, Gum fine, no device re-creation, both monitors. |
| 4 | Device re-created on any change? | **Answered for windowed** | No: 0 `DeviceCreated` / 0 `DeviceDisposing`, same device, level and UI intact. Fullscreen still open. |
| 5 | Does `AdaptBackBufferToScreen: true` re-adjust runtime changes? | **Answered** | Yes, and badly: it keeps the preferred width and forces the height to the new aspect ratio, sometimes enlarging the window (1024×768 → 1920×1440). Turned off in GameSettings; with it off every size is exact (§4). |
| 6 | Saved size applied in `PrepareContext` after `base.PrepareContext()`: window created at that size, no jump? | Yes | With `ResolutionSpikeStartup` setting 1280×720 there, the window opened at 1280×720 and was never resized (visual check). |

### Measurements

| Action (start state) | Window client | Back buffer | Device manager preferred | Note |
|---|---|---|---|---|
| Start | 1920×1080 | 1920×1080 | 1920×1080 | From GameSettings. |
| `SetSize(1280×720)` | 1280×720 | 1280×720 | 1920×1080 (unchanged) | |
| `SetSize(1600×900)` | 1600×900 | 1600×900 | 1920×1080 (unchanged) | |
| Back buffer 1024×768 + Apply, adapt **on** (1600×900) | 1024×576 | 1024×576 | 1024×576 | Height forced to 16:9. |
| `SetSize(1024×768)`, adapt **on** (1920×1080) | 1920×1440 | 1920×1440 | 1920×1440 | Width kept from preferred, height forced to 4:3. |
| `SetSize(1024×768)`, adapt **off** (1920×1080) | 1024×768 | 1024×768 | 1920×1080 (unchanged) | Exact. |
| Back buffer 1024×768 + Apply, adapt off, preferred already 1024×768 (1600×900) | 1600×900 | 1600×900 | 1024×768 | No-op: stale preferred value equals the request. |
| Back buffer 1024×768 + Apply, adapt off, fresh start (1600×900) | 1024×768 | 1024×768 | 1024×768 | Exact. |

No action raised `DeviceCreated` or `DeviceDisposing`.

### Other observations

- **`GraphicsOutput` error when adapters are enumerated:** `[Stride.Graphics.GraphicsOutput]: Error: Failed to create Direct3D device using adapter 'NVIDIA GeForce RTX 2060 SUPER'. … ArgumentException: Value does not fall within the expected range.`
  - It is logged at every start, and **again when the spike's mode dump runs**. In the dump it appeared after the "before" line and before the mode list, so the dump's own calls trigger it. The most likely trigger is `GraphicsAdapterFactory.Adapters`, which enumerates every adapter, including the software one [unverified]. The startup line is then probably the engine doing the same enumeration, not the spike.
  - **It is harmless:** the real device works, and both monitors' `SupportedDisplayModes` lists were complete.
  - The Graphics tab should still avoid enumerating adapters more than needed: use `GraphicsDevice.Adapter.Outputs` (the adapter in use), not `GraphicsAdapterFactory.Adapters`.
- **Borderless fullscreen through the window flags** (button 4: `FullscreenIsBorderlessWindow = true; Window.IsFullscreen = true`, then button 6 to go back): **nothing happened.** The flags were stored, but the window kept 1920×1080 at the same position, the swap chain stayed windowed, the device manager's `IsFullScreen` stayed `false`, and there were no device events. Button 6 resets `Window.IsFullscreen` but not `FullscreenIsBorderlessWindow`, which stayed `true`; a real implementation must manage both flags.
- **Borderless through the device manager** (button 9: `FullscreenIsBorderlessWindow = true; IsFullScreen = true; ApplyChanges()`): `ApplyChanges` threw `COMException 0x887A0001` (`DXGI_ERROR_INVALID_CALL`) from `GraphicsOutput.FindClosestMatchingDisplayMode`, called by `GamePlatform.FindBestDevices`. The spike caught it; the app kept running windowed. Nothing changed on screen, but the device manager's `IsFullScreen` was left `true` and the borderless flag `true`.
- **Exclusive fullscreen** (button 5): the same exception, from the spike's own `FindClosestMatchingDisplayMode` call, its first line. Nothing was changed at all.
- The `GraphicsOutput` startup error (above) is very likely the same broken mode lookup, only logged there instead of thrown.
- **Manual borderless** (button 10: frame off, move to the monitor's top-left, `SetSize` to its desktop size; button 11: back): works. Details in §5. Readout after 10: client and back buffer 3840×2160 at 0,0, `frameless=True`, all fullscreen flags `false`, `PreferredWindowedSize` 3840×2160. After 11: client 1920×1080 at the original position, `frameless=False`. Also correct on the second monitor.
- **The readout's device id** (`RuntimeHelpers.GetHashCode`) repeats across runs. Compare it only within one run. The created/disposing counts are the reliable signal.

### Still to do

Optional only: starting directly in borderless (applying manual borderless right after startup) is untested.

Done: question 6 (startup size), alt-tab and minimise/restore in manual borderless, the display-mode dump (button 7), borderless through the device manager (button 9), exclusive fullscreen (button 5), manual borderless (buttons 10 and 11).

## 6b. Moving between monitors with different display scales (DPI)

### Setup and symptoms

Test machine: main monitor 4K at **150%** display scale, side monitor 1440p at **100%**. After dragging the editor window from the main monitor to the side monitor:
- the window kept about the same size on screen and the Gum UI re-laid out (so its pixel size had changed);
- buttons, combo boxes and other controls reacted as if they were a little lower and further right than drawn, more so the further from the window's top-left corner;
- even moving the window around on the side monitor made it resize briefly.

### How it was measured

A temporary spike, `Spike/DpiSpike.cs` (since removed; its code is in git history), showed a live readout and logged a line whenever a size or the DPI changed:
- window client size as WinForms/Stride report it (`GameWindow.ClientBounds`) and as Windows reports it (`GetClientRect`), outer size (`GetWindowRect`), window DPI (`GetDpiForWindow`), DPI awareness of the window and the game thread;
- back buffer size, Gum canvas size (`GraphicalUiElement.CanvasWidth/Height`), Stride's mouse surface size (`Input.Mouse.SurfaceSize`);
- the mouse as Stride (normalized and absolute) and Gum (`Cursor.XRespectingGumZoomAndBounds`) see it, with two marker squares: red at Gum's cursor, green at Stride's normalized position × back buffer size.

### What happened, layer by layer [live]

1. **Windows resizes the window on the scale change.** The launcher was per-monitor DPI aware (`dpiAwareness PerMonitor`, Stride's template manifest), so crossing to the 100 % monitor sends `WM_DPICHANGED` and WinForms resizes the window by the scale ratio: client 1680×1050 → 1113×681, and on the way back 1672×1024. This alone bypasses the Graphics option (drag-resize is off) and makes the size drift on every round trip.
2. **Under per-monitor V1, Windows does not rescale the window frame.** On the 100 % monitor the real frame was still the 150 % frame, **22×56 px** (outer 1702×1106 for a 1680×1050 client). WinForms computes the frame for the current DPI, **16×39 px**, so it sets the outer size to 1696×1089 believing that gives a 1680×1050 client; the real client is **1674×1033**. WinForms re-applies its size on every window move, which was the brief resize when only moving the window.
3. **WinForms (and so Stride) report a stale size.** WinForms' `ClientSize`, and through it Stride's `ClientBounds`, the back buffer and the Gum canvas, said 1680×1050 while Windows said 1674×1033. Asking for 1680×1050 with `Window.SetSize` did nothing, because WinForms believed it already had that size. (An earlier variant: right after the DPI resize the client went to 1107×664 while the back buffer stayed 1113×681.)
4. **Stride's mouse follows the real window.** Stride's WinForms mouse takes its surface size from WinForms' `SizeChanged` (it read 1674×1033) and normalizes client pixels by it. So the image is rendered for 1680×1050 and shrunk by DXGI into the real 1674×1033 client, while the mouse is measured in the real client.
5. **Gum hit-tests with window pixels.** Gum's cursor equals Stride's absolute mouse position (window pixels), but Gum lays out and hit-tests in back-buffer coordinates. With the image shrunk into the window, the drawn controls sit up and to the left of where Gum tests them, more so toward the bottom-right. The green marker (normalized × back buffer) stayed on the pointer; the red one (Gum) drifted. This is harmless whenever the back buffer equals the real client size, which is normally the case.

DPI awareness of the window and the game thread was per-monitor (2) throughout; our code was not the cause.

### Fixes

1. **Launcher manifest: per-monitor V2.** `LostInLimbo.LevelEditor.Windows/app.manifest` now declares
   `<dpiAwareness>PerMonitorV2, PerMonitor</dpiAwareness>` (V2 on Windows 10 1703+, V1 fallback; `dpiAware true` kept for older systems). Under V2 Windows scales the frame per monitor, which is what WinForms assumes, so WinForms' and Windows' sizes agree and moving the window no longer resizes it. This was the root-cause fix; it is the usual setting for .NET WinForms apps.
2. **The window keeps the chosen pixel resolution on every monitor.** `WindowService.Update` (called every frame from `LostInLimboEditor.Update`, always on) runs `WindowSizeGuard` (`Services/Window/WindowSizeGuard.cs`, engine-free, tested):
   - the wanted size is the Graphics option fitted to the current monitor, or the monitor's size in borderless mode;
   - the real client size is read from Windows (`Services/Window/NativeWindowMethods.cs`, `GetClientRect`), not from WinForms;
   - when the real size is not the wanted size, or WinForms reports another size than the real one, the window is resized through
     Windows (`SetWindowPos`, keeping the top-left corner; nudged by a pixel first when the real size is already right), so Windows sends resize messages and WinForms, Stride's mouse and the back buffer all catch up;
   - when only the back buffer differs, `Window.SetSize` with the current size raises `ClientSizeChanged` and Stride resizes it;
   - each bad state is acted on once, so a size Windows refuses is not retried every frame.

   So after moving to the 100 % monitor there is one brief resize back to the chosen size; the window then looks about 1.5× bigger there than on the 150 % monitor, because it has the same pixel size. (The user chose this over following Windows' scaling, which would have made the window's pixel size differ from the option.)

Result [live]: after the move, Win32 client, mouse surface, Stride client, back buffer and Gum canvas all have the same size, both marker squares sit under the pointer everywhere, and clicks land on the drawn controls; moving on the same monitor no longer resizes.

### Notes for later

- UI scaling: see §6c.
- Keep the guard even with V2: Windows still resizes the window by the scale ratio on every monitor change.
- Gum's use of window pixels for the mouse is only a problem when the back buffer and the window differ; the guard keeps them equal.

## 6c. UI scale (Gum zoom)

**Gum has no automatic DPI scaling**, but it has a manual zoom [API, checked by reflection on the Gum assemblies in `Bin/Windows/Debug`; behaviour from the Gum docs]:

- `GumService.Default.EnableExpandToWindow(defaultZoom)` (extension method in `SkiaGum`, `Gum.GumServiceSkiaExtensions`, for any `GumServiceSkiaBase`, which Stride's `Gum.GumService` is): sets `Renderer.Camera.Zoom` to the zoom and the canvas (`GraphicalUiElement.CanvasWidth/Height`) to window size ÷ zoom. Layout stays in canvas units; everything is drawn × zoom. Gum polls the window size itself (`WindowFitController.PollAndApplyFit`), so window resizes need nothing from us.
- `EnableZoomToWindow(WindowZoomMode, defaultZoom)`: keeps the canvas fixed and scales it to fill the window (not used).
- Skia draws text at the size it is asked for, so zoomed text stays sharp (Gum's font oversampling is for non-Skia runtimes).
- `Cursor.XRespectingGumZoomAndBounds()` returns canvas units.
- Windows' display scale has to be fed in by the app: `GetDpiForWindow` ÷ 96, re-applied when the window changes monitor.

**Implemented as the "UI scale" option** (Options → Graphics → User interface):

- `DatGraphicsOptions.UiScalePercent`: Auto (0, default) or 100/125/150/175 %; an unoffered stored value snaps to the nearest. 175 % is the maximum [live]: at 200 % the level information overlay's top panel overlaps its buttons.
- `UiScaleMath.Effective` (`Ui/Gum/Common/`, tested): the chosen percentage, or for Auto the display scale, clamped to 1…1.75 and limited so the canvas stays at least 960 × 540 (175 % on a 1280 × 720 window gives 1.33).
- `GumUiScaler` (`Ui/Gum/Common/`), updated every frame from `LostInLimboEditor.Update`: computes the zoom from the option, `IWindowService.DisplayScale` and the client size, and calls `EnableExpandToWindow` only when it changed. So Auto follows the window to a monitor with another display scale.
- The Auto label shows the current display scale ("Auto (150%)") and refreshes when the window moves to another monitor while the panel is open.

**Checked live:** the whole UI scales correctly, including the graph visualizer, world labels and drop-downs, with sharp text and correct hit-testing; Auto follows the window between the 150 % and 100 % monitors.

## 6d. Frame rate

What limits the frame rate in Stride 4.4.4 [src, live]:

| Limit | Stride's default | Set by us |
|---|---|---|
| VSync: `GraphicsDeviceManager.SynchronizeWithVerticalRetrace` | on | "VSync" |
| Window in use: `Game.WindowMinimumUpdateRate` | no limit | "FPS cap" |
| Minimized window: `Game.MinimizedMinimumUpdateRate` | 15 fps | always 15 fps |
| Window without focus is treated as minimized: `Game.TreatNotFocusedLikeMinimized` | on | "Limit on defocus" |

- All of them can be changed while running and work from the next frame. With VSync on, the lower of cap and refresh rate counts.
- **The limiters need a precise timer.** They wait with `Thread.Sleep`, which Windows ends only every 15.6 ms by default. `PreciseSystemTimer` asks for 1 ms (`timeBeginPeriod`) while the editor runs:

  | Cap, VSync off | 60 | 90 | 120 | 144 | 165 | 240 |
  |---|---|---|---|---|---|---|
  | Default timer | 59.9 fps, frames of 1 to 31 ms | 85.9 | 102.4 | 127.4 | 128.8 | 128.5 |
  | 1 ms timer | 60.0 fps, frames of 15 to 18 ms | 90.0 | 120.0 | 144.1 | 165.1 | 240.2 |

- `ThreadThrottler` stays at its standard setting: single frames are off by up to 1.5 ms, but the average is right and it costs no processor time. The precise settings keep a processor core busy instead.
- A cap equal to the refresh rate goes well with VSync: at 60 Hz no late frame in 24 s.
- Without a cap and VSync the empty editor reached about 500 fps.

## 7. Graphics tab (implemented)

The Options panel's Graphics tab follows the findings above:
- **Data:** `DatGraphicsOptions` (`Services/Options/Data/`): `WindowMode` (`EnWindowMode.Windowed` / `Borderless`; no exclusive fullscreen), `WindowedWidth`, `WindowedHeight` (default 1920×1080). `Sanitized()` clamps the width to 1024 … 16384 and the height to 720 … 16384 (smaller sizes are not offered either; 1280×720 is the smallest 16:9 size) and fixes an unknown mode. The framed window's position is saved separately as `DatWindowPlacement` in the settings file's `window` section (not a user option).
- **Rules:** `Services/Window/WindowSizeMath.cs` (engine-free, tested): offered sizes are the current monitor's distinct display-mode sizes, smaller than the monitor in both dimensions (the native size is what Borderless is for); a saved size that does not fit becomes the largest offered size (`FitToMonitor`, the only rule for the framed size: applying and guarding the size must agree, or the window jumps between two sizes); a saved position counts as on a monitor when the window's centre is on one.
- **Apply:** `Services/Window/WindowService.cs` subscribes to `IOptionsService.Changed` (so the Options panel and startup share one path) and is idempotent. Windowed: `Window.SetSize`. Borderless: manual borderless (§5). It never touches `GraphicsDeviceManager.IsFullScreen`.
- **Startup:** `LostInLimboEditor.PrepareContext` reads the settings and sets the device manager's preferred size, so the window is created at the saved windowed size (§4). `BeginRun` turns off drag resizing (`AllowUserResizing = false`: only the options size the window), restores the saved position when it is still on a monitor, and attaches the window service. The position is set a second time when it differs after the move: Stride computes it with the frame the window had before, and on a monitor with another display scale Windows then changes the frame, which shifts the client area (`WindowService.MoveFramedWindow`). The window stays hidden until then (`MakeWindowVisibleOnRun = false`, §4), and the saved Borderless mode is applied there too, so the window appears directly at its saved place and mode. `UiMain`'s later apply of the saved options changes nothing.
- **Saving:** `UiMain.SaveSettings` stores the window placement (`IWindowService.CapturePlacement`, the framed position also while borderless) on Apply and on exit.
- **UI:** `Ui/Gum/App/Menu/Options/GumGraphicsOptionsTab.cs`: "Window mode" and "Resolution" combo boxes. The size list is rebuilt each time the panel opens; a saved size the monitor does not offer is still listed. In Borderless the resolution box is disabled and shows the monitor size. When the window is dragged to another monitor, or its monitor gets another resolution, work area or display scale, the tab re-reads the monitor: `WindowService.Update` (called every frame from `LostInLimboEditor.Update`) reads the window's monitor again after a message from Windows (§2) and raises `IWindowService.MonitorChanged` when it changed. The event is raised only while the Options panel is open (`IsMonitorTrackingEnabled`, turned on and off by `GumOptionsPanel`); the window itself follows such changes always. The game loop pauses while Windows drags a window, so the move is handled right after the window is released.
- **Frame rate** (§6d): "FPS cap" (`FpsCap`, 0 = no cap, default 60; a number that is not offered becomes the nearest offered one), "Limit on defocus" (`LimitOnDefocus`, default on) and "VSync" (`VSync`, default on). `Services/FrameRate/FrameRateLimiter.cs` applies them at startup (`BeginRun`) and on `IOptionsService.Changed`. To offer another cap, add it to `DatGraphicsOptions.FpsCapChoices`.
- **UI scale:** "User interface → UI scale" (Auto or a fixed percentage) zooms the Gum UI (§6c).
- **Display scale changes:** `WindowService.Update` also keeps the window at the chosen size and the back buffer equal to the window when Windows rescales the window on another monitor; the launcher declares per-monitor V2 DPI awareness (§6b).
- `AdaptBackBufferToScreen` must stay off in GameSettings.
