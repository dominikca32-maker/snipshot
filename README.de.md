# Snipshot

[English](README.md) · **Deutsch** · [Español](README.es.md)

**Ein leichtes, besseres Screenshot-Tool für Windows.**

Druck-Taste drücken, zum richtigen Moment scrollen, kopieren. Kein Countdown.

![Einen Bereich auswählen und markieren](docs/annotate.png)

## Was stört an normalen Screenshots?

- **Du verpasst den Moment.** Ein Menü schließt sich, ein Tooltip verschwindet, das gewünschte Bild ist weg.
- **Countdowns stören.** 3, 2, 1, und bis dahin muss alles bereitstehen.
- **Ein Druck, ein Bild.** Du brauchst drei Screenshots? Dann fängst du dreimal von vorn an.
- **Ist die Maske offen, hängst du fest.** Falsches Fenster vorn? Abbrechen und neu starten.

## Mit Snipshot

- **Eine kurze Aufnahme statt eines einzelnen Bildes.** Die Druck-Taste nimmt ein paar Sekunden auf. Nichts springt auf, nichts zählt herunter.
- **Zum genauen Bild scrollen.** Mit dem Mausrad blätterst du durch die Aufnahme.
- **Mehrere Screenshots aus einer Aufnahme.** Klicke bei jedem Bild, das du behalten willst, auf das Mausrad und füge dann alle auf einmal ein.
- **Fenster wechseln, ohne abzubrechen.** Leertaste halten, Fenster wechseln, loslassen.
- **Bereich, Fenster oder Vollbild**, wie im Snipping Tool von Windows.
- **Markieren.** Stift, Pfeil, Ellipse, Textmarker, nummerierte Schritte und Verpixeln, um Namen zu verbergen.
- **Verlauf.** Deine letzten 100 Screenshots sind einen Tastendruck entfernt.

![Der Fenster-Modus hebt das Fenster unter der Maus hervor](docs/window.png)

![Verlauf-Fenster](docs/history.png)

## Über Snipshot

Eine exe unter 100 KB. Keine Installation, keine Abhängigkeiten, im Leerlauf etwa 30 MB Arbeitsspeicher.
Eine einzige C#-Datei, die sich mit dem in Windows enthaltenen Compiler bauen lässt.
Oberfläche auf Deutsch, Englisch und Spanisch.

## Download

Lade `Snipshot.exe` aus dem [neuesten Release](../../releases/latest) herunter und starte sie.
Windows 10 (ab Version 2004) oder Windows 11.

Die exe ist nicht signiert, deshalb fragt Windows SmartScreen beim ersten Start eventuell nach.

## Einstellungen

Rechtsklick auf das Tray-Symbol:

- **Aufnahmedauer**: sofort (ein einzelnes Bild) oder 1, 2, 3, 5 oder 10 Sekunden
- **Bilder pro Sekunde**: 5, 10, 15 oder 20
- **Sprache**: automatisch, Deutsch, Englisch oder Spanisch
- **Mit Windows starten**
- **Bilderordner öffnen**

Die Einstellungen stehen in `snipshot.ini` neben der exe, das Tool bleibt also portabel:

```ini
Seconds=3
Fps=10
Language=auto
SaveDir=C:\Users\you\Pictures\Snipshot
```

Gespeicherte Screenshots landen in `Pictures\Snipshot`, der Verlauf in `Pictures\Snipshot\Verlauf`.

## Tasten

| Taste | Aktion |
| --- | --- |
| `Druck` | Aufnahme starten; erneut drücken beendet sie früher |
| `Strg` + `Druck` | Verlauf öffnen |
| Mausrad, `←` `→` | Vorheriges / nächstes Bild |
| Ziehen | Bereich auswählen |
| `R`, `F`, `V` | Bereich, Fenster, Vollbild |
| `1` bis `8` | Auswahl, Stift, Ellipse, Rechteck, Pfeil, Textmarker, Verpixeln, Nummer |
| `Strg` + `Z`, `Strg` + `Y` | Zurück, Wiederholen |
| Klick auf das Mausrad | Dieses Bild merken und weitermachen |
| `Leertaste` halten | Maske ausblenden, um das Fenster zu wechseln |
| `Strg` + `C`, `Enter`, Doppelklick | Kopieren und schließen |
| `Strg` + `S` | Als PNG speichern, kopieren und schließen |
| `Esc`, Rechtsklick | Schließen |

`Alt` + `Druck` und `Win` + `Druck` bleiben Windows überlassen.

## Selbst bauen

Visual Studio ist nicht nötig. In PowerShell, im Ordner des Repositorys:

```powershell
.\build.ps1
```

Das Skript nutzt den in Windows enthaltenen C#-Compiler und legt `Snipshot.exe` neben den Quellcode.

## Lizenz

[MIT](LICENSE)
