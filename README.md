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
- **Collect across windows and tabs.** Hold Space, switch the window or tab, release. Whatever changes on the screen meanwhile is added to the timeline, as often as you like.
- **Region, window or full screen**, like the Windows Snipping Tool.
- **Mark it up.** Pen, arrow, ellipse, highlighter, text, numbered steps, and pixelate or blur to hide names.
- **Copy as GIF.** The frames are already recorded; one key turns them into a small GIF for chats.
- **Copy text from the picture.** Uses the text recognition built into Windows, on your PC and offline. Pixelated or blurred parts are left out.
- **Stay open, collect more.** Untick "Close after this" and the capture stays open after copying, saving and so on. "Add to clipboard" puts more pictures and text on top of what is already there.
- **Pin to screen.** Keep a cutout floating above your other windows.
- **Share.** `S` opens the Windows share window with your cutout. Which apps and devices it offers depends on what is installed. Snipshot itself sends nothing; the app you pick takes over.
- **Open an existing image** and mark it up the same way.
- **History.** Your last 100 screenshots are one key away. Select several (circle, Ctrl or Shift + click, or drag a frame) to copy, read text, pin, share, save, delete or turn them into a GIF. Sort them into your own categories: those are kept beyond the 100. Text you read from the screen gets its own card (the last 100), and `Ctrl` + `F` searches it. Pictures, GIFs and texts can each be switched off for the history in the settings.

![Window mode highlights the window under the mouse](docs/window.png)

![History window](docs/history.png)

## About

One small exe (about 284 KB). No installer, no dependencies, about 30 MB of memory while idle.
A small C# project that builds with the compiler already included in Windows.
Interface in English, German and Spanish.

## Download

Get `Snipshot.exe` from the [latest release](../../releases/latest) and run it.
Windows 10 (2004 or later) or Windows 11.

The exe is not signed, so Windows SmartScreen may ask for confirmation on the first start.

## Settings

Right click the tray icon and open **Settings**. Every change applies right away.

- **Capture**: capture duration (one image, or 1, 2, 3, 5 or 10 seconds), images per second (5, 10, 15 or 20), include mouse pointer (off by default) and the capture key (any key or combination instead of Print Screen)
- **Appearance**: theme (Dark, Daylight, Terminal, Neon or Windows, which follows light/dark mode and accent colour of the PC) and language (automatic, English, German or Spanish)
- **Extras**: download, switch on or off and adjust the clipboard history and the shrinker
- **General**: start with Windows, what is kept in the history (images, GIFs, texts), the pictures folder and the setup
- **Help and updates**: guide, problem report, feature request, and **Check for updates**

Settings are stored in `snipshot.ini` next to the exe, so the tool stays portable:

```ini
Seconds=3
Fps=10
Language=auto
Theme=dark
Setup=1
Cursor=0
Updates=0
CloseAfter=1
KeepImages=1
KeepGifs=1
KeepTexts=1
Hotkey=PrintScreen
SaveDir=C:\Users\you\Pictures\Snipshot
```

Saved screenshots go to `Pictures\Snipshot`, the history to `Pictures\Snipshot\History`. Categories are listed in `Categories.txt` in that folder; the pictures themselves are never moved. Deleted captures go to the recycle bin.

Text you read from the screen is stored there as plain, unencrypted text files. To stop that, untick **Texts** under **Keep in history** in the settings.

## Setup and extras

On the first start you pick a design and check the keys. A guided test then lets you try the most important ones, or you skip it. Then come the extras: the clipboard history is recommended and already ticked, and is only downloaded when you click **Download and continue**. On the closing page **Start with Windows** is ticked too, **Check for updates on start** is not. Untick what you don't want. You can open the setup again in the settings, under **General**.

- **Clipboard history** (38 KB): `Win` + `V` shows what you copied recently, with search and your own snippets. It replaces the Windows history while Snipshot is running; you can pick another key in the setup or the settings.
- **Shrink for Discord** (85 KB): makes a copy that fits the free 20 MB limit, when sharing in Snipshot or by right-clicking a video or image.

Snipshot only downloads what you tick, over HTTPS from the GitHub release, and only accepts files whose checksum (SHA-256) is built into the exe. It otherwise only goes online when you check for updates: then it asks GitHub for the number of the latest version and shows a button to the download page. Checking on every start is off until you switch it on. Nothing is replaced by itself. Extras live in the `Addons` folder next to the exe. If a newer Snipshot comes with newer extras, it tells you once and only replaces them when you click **Update**.

**Help and ideas**, in the tray menu and the settings, opens this guide, a problem report or a feature request on GitHub. Each extra has its own in the settings. Your browser opens the page; reporting needs a GitHub account.

## Keys

| Key | Action |
| --- | --- |
| `Print Screen` | Start recording; press again to stop early |
| `Ctrl` + `Print Screen` | Open the history |
| Mouse wheel, `←` `→` | Previous / next frame |
| Drag | Select a region |
| `R`, `F`, `V` | Region, window, full screen |
| `1` to `9`, `0` | Select, pen, ellipse, rectangle, arrow, highlighter, pixelate, number, text, blur |
| While typing text | `Enter` finishes, `Shift` + `Enter` new line, mouse wheel changes the size, `Esc` discards |
| `Ctrl` + `Z`, `Ctrl` + `Y` | Undo, redo |
| Mouse wheel click | Keep this frame and continue |
| Hold `Space` | Hide the overlay to switch windows; the capture goes on meanwhile (5 images per second, only changes, until the temporary file reaches 2 GB). Releasing always adds the current image |
| `Ctrl` + `C`, `Enter`, double click | Copy and close |
| `Ctrl` + `S` | Save as PNG, copy and close |
| `T` | Read the text in the selection (or the whole screen) and copy it |
| `Ctrl+Shift+C` / `Shift+T` | Add the picture / the recognized text to the clipboard instead of replacing it |
| `G` | Copy all frames as a GIF (or those between the first and last kept frame) |
| `P` | Pin the cutout to the screen; drag moves, wheel zooms, right click closes |
| `S` | Share the cutout and all kept frames through Windows |
| `Shift` + `S` | Copy them for Discord, shrunk if needed (with the extra) |
| `Esc`, right click | Close |

In the history, `T`, `G`, `P`, `S`, `Ctrl` + `C`, `Ctrl` + `S` and `Del` work on the selection, `Ctrl` + `A` selects everything and `Ctrl` + `F` searches the texts.

`Alt` + `Print Screen` and `Win` + `Print Screen` are left to Windows.

## Build

No Visual Studio needed. In PowerShell, inside the repository folder:

```powershell
.\build.ps1
```

It uses the C# compiler that ships with Windows and writes `Snipshot.exe` next to the source.

## License

[MIT](LICENSE)
