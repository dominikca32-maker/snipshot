# Snipshot

**English** · [Deutsch](README.de.md) · [Español](README.es.md)

**A lightweight, better screenshot tool for Windows.**

Press Print Screen, scroll to the exact moment, copy. No countdown.

![Selecting a region and annotating it](docs/annotate.png)

## What's wrong with normal screenshots?

- **You miss the moment.** A menu closes, a tooltip disappears, the frame you wanted is gone.
- **Countdowns get in the way.** 3, 2, 1 and you still have to set everything up in time.
- **One press, one picture.** Need three shots? Start over three times.
- **Once the overlay is up, you're stuck.** Wrong window in front? Cancel and try again.

## With Snipshot

- **A short recording instead of a single shot.** Print Screen records a few seconds. Nothing pops up, nothing counts down.
- **Scroll to the exact frame.** The mouse wheel steps through what was recorded.
- **Several screenshots with one scroll and a click.** Click the wheel on every frame you want to keep, then paste them all at once.
- **Switch windows without leaving.** Hold Space, change the window, release.
- **Region, window or full screen**, like the Windows Snipping Tool.
- **Mark it up.** Pen, arrow, ellipse, highlighter, numbered steps, and pixelate to hide names.
- **History.** Your last 100 screenshots are one key away.

![Window mode highlights the window under the mouse](docs/window.png)

![History window](docs/history.png)

## About

One exe under 100 KB. No installer, no dependencies, about 30 MB of memory while idle.
A single C# file that builds with the compiler already included in Windows.
Interface in English, German and Spanish.

## Download

Get `Snipshot.exe` from the [latest release](../../releases/latest) and run it.
Windows 10 (2004 or later) or Windows 11.

The exe is not signed, so Windows SmartScreen may ask for confirmation on the first start.

## Settings

Right click the tray icon:

- **Recording time**: instant (a single frame), or 1, 2, 3, 5 or 10 seconds
- **Frames per second**: 5, 10, 15 or 20
- **Language**: automatic, English, German or Spanish
- **Start with Windows**
- **Open the picture folder**

Settings are stored in `snipshot.ini` next to the exe, so the tool stays portable:

```ini
Seconds=3
Fps=10
Language=auto
SaveDir=C:\Users\you\Pictures\Snipshot
```

Saved screenshots go to `Pictures\Snipshot`, the history to `Pictures\Snipshot\Verlauf`.

## Keys

| Key | Action |
| --- | --- |
| `Print Screen` | Start recording; press again to stop early |
| `Ctrl` + `Print Screen` | Open the history |
| Mouse wheel, `←` `→` | Previous / next frame |
| Drag | Select a region |
| `R`, `F`, `V` | Region, window, full screen |
| `1` to `8` | Select, pen, ellipse, rectangle, arrow, highlighter, pixelate, number |
| `Ctrl` + `Z`, `Ctrl` + `Y` | Undo, redo |
| Mouse wheel click | Keep this frame and continue |
| Hold `Space` | Hide the overlay to switch windows |
| `Ctrl` + `C`, `Enter`, double click | Copy and close |
| `Ctrl` + `S` | Save as PNG, copy and close |
| `Esc`, right click | Close |

`Alt` + `Print Screen` and `Win` + `Print Screen` are left to Windows.

## Build

No Visual Studio needed. In PowerShell, inside the repository folder:

```powershell
.\build.ps1
```

It uses the C# compiler that ships with Windows and writes `Snipshot.exe` next to the source.

## License

[MIT](LICENSE)
