# Snipshot

A tiny screenshot tool for Windows that lives in the tray and takes over the **Print Screen** key.

Instead of a 3-2-1 countdown, Snipshot quietly records the screen for a preset time. Afterwards you scroll through the recorded frames with the mouse wheel, pick the exact moment, select a region or a window, annotate it and press **Ctrl+C**.

![Selecting a region and annotating it](docs/annotate.png)

- One file of C#, one 80 KB exe, no installer, no dependencies
- About 30 MB of memory while idle, no timers or threads running in the background
- Builds with the C# compiler that ships with Windows

> The interface is currently in German. The keys are the same in any language.

## Download

Get `Snipshot.exe` from the [latest release](../../releases/latest) and run it. It needs Windows 10 (2004 or later) or Windows 11; the .NET Framework it uses is already part of Windows.

The exe is not signed, so Windows SmartScreen may ask for confirmation on the first start.

## How it works

1. Press **Print Screen**. Snipshot records the monitor under the mouse for the preset time (3 seconds by default). A thin bar at the top edge is the only sign; it does not appear in the frames. Press Print Screen again to stop early.
2. The mask opens. Scroll the **mouse wheel** to step through the frames and find the moment you want.
3. Drag a region, or pick a window, or take the whole screen.
4. Optionally draw on it.
5. **Ctrl+C** copies the result and closes the mask. Paste it anywhere, for example into a chat.

## Features

### Pick the moment, not just the place

Frames that did not change are skipped, so the timeline only shows moments that differ. Recording time (0 to 10 seconds) and frames per second are set in the tray menu. With "Sofort" (0 seconds) it behaves like a classic one-shot screenshot tool.

### Region, window, full screen

![Window mode highlights the window under the mouse](docs/window.png)

- **Region**: drag a rectangle. It has eight handles, can be moved and resized, and shows its size.
- **Window** (`F`): the window under the mouse is highlighted, a click selects it.
- **Full screen** (`V` or `Ctrl+A`): selects the whole monitor.

### Annotate

Pen, ellipse, rectangle, arrow, highlighter, pixelate (to hide names or other private details) and numbered step markers, in six colours, with undo and redo. Everything you draw ends up in the copied image.

### Several shots from one recording

Click the **mouse wheel** to keep the current frame and selection without closing the mask. Kept spots are marked green on the timeline. **Ctrl+C** then copies all of them at once as files, so a single paste into a chat uploads every image.

### Switch windows without leaving

Hold **Space** to hide the mask and use the desktop normally (click, Alt+Tab). Release it and the mask returns with a fresh frame of what is on screen now.

### History

![History window](docs/history.png)

**Ctrl+Print Screen** or a click on the tray icon opens the last screenshots. Click one to copy it again. The newest 100 are kept in `Pictures\Snipshot\Verlauf`.

## Keys

| Key | Action |
| --- | --- |
| `Print Screen` | Start recording; press again to stop early |
| `Ctrl` + `Print Screen` | Open the history |
| Mouse wheel, `←` `→` | Previous / next frame |
| `Home`, `End` | First / last frame |
| Drag | Select a region |
| `R`, `F`, `V` | Region mode, window mode, full screen |
| `1` to `8` | Select, pen, ellipse, rectangle, arrow, highlighter, pixelate, number |
| `Ctrl` + `Z`, `Ctrl` + `Y` | Undo, redo |
| Mouse wheel click | Keep this spot and continue |
| Hold `Space` | Hide the mask to switch windows |
| `Ctrl` + `C`, `Enter`, double click | Copy and close |
| `Ctrl` + `S` | Save as PNG to `Pictures\Snipshot`, copy and close |
| `Esc`, right click | Close (right click clears the selection first) |

`Alt` + `Print Screen` and `Win` + `Print Screen` are left to Windows.

## Settings

Right click the tray icon for recording time, frames per second, start with Windows, and the picture folder. Settings are stored in `snipshot.ini` next to the exe:

```ini
Seconds=3
Fps=10
SaveDir=C:\Users\you\Pictures\Snipshot
```

## Build

No Visual Studio or SDK needed. From PowerShell in the repository folder:

```powershell
.\build.ps1
```

This calls the C# compiler included in Windows (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) and writes `Snipshot.exe` next to the source. Because of that compiler the code sticks to C# 5.

## Notes

- Recorded frames are held in a temporary file, not in memory, and are deleted when the mask closes. A 3 second recording of a 2560×1440 screen can take up to about 450 MB of temporary disk space.
- While Snipshot runs, a bare Print Screen press no longer opens the Windows Snipping Tool.
- The mouse pointer is not part of the screenshot.
