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
- **Über Fenster und Tabs hinweg sammeln.** Leertaste halten, Fenster oder Tab wechseln, loslassen. Was sich dabei auf dem Bildschirm ändert, kommt in die Leiste, so oft du willst.
- **Bereich, Fenster oder Vollbild**, wie im Snipping Tool von Windows.
- **Markieren.** Stift, Pfeil, Ellipse, Textmarker, Text, nummerierte Schritte sowie Verpixeln oder Weichzeichnen, um Namen zu verbergen.
- **Als GIF kopieren.** Die Bilder sind schon aufgenommen; eine Taste macht daraus ein kleines GIF für Chats.
- **Text aus dem Bild kopieren.** Nutzt die in Windows eingebaute Texterkennung, auf deinem PC und offline. Verpixelte oder weichgezeichnete Stellen bleiben außen vor.
- **Offen lassen, mehr sammeln.** Ohne den Haken bei „Nach Aktion schließen“ bleibt die Aufnahme nach dem Kopieren, Speichern usw. offen. „Zur Zwischenablage hinzufügen“ legt weitere Bilder und Texte zu dem, was schon darin liegt.
- **Anheften.** Ein Ausschnitt bleibt über deinen anderen Fenstern sichtbar.
- **Teilen.** `S` öffnet das Teilen-Fenster von Windows mit deinem Ausschnitt. Welche Apps und Geräte dort stehen, hängt davon ab, was installiert ist. Snipshot selbst verschickt nichts, das übernimmt die gewählte App.
- **Ein vorhandenes Bild öffnen** und genauso markieren.
- **Verlauf.** Deine letzten 100 Screenshots sind einen Tastendruck entfernt. Wähle mehrere aus (Kreis, Strg oder Umschalt + Klick oder einen Rahmen ziehen), um sie zu kopieren, ihren Text zu lesen, sie anzuheften, zu teilen, zu speichern, zu löschen oder ein GIF daraus zu machen. Sortiere sie in eigene Kategorien: Diese Bilder bleiben auch über die 100 hinaus. Erkannter Text bekommt eine eigene Karte (die letzten 100), und `Strg` + `F` durchsucht ihn. Bilder, GIFs und Texte lassen sich in den Einstellungen einzeln vom Verlauf ausnehmen.

![Der Fenster-Modus hebt das Fenster unter der Maus hervor](docs/window.png)

![Verlauf-Fenster](docs/history.png)

## Über Snipshot

Eine kleine exe (etwa 284 KB). Keine Installation, keine Abhängigkeiten, im Leerlauf etwa 30 MB Arbeitsspeicher.
Ein kleines C#-Projekt, das sich mit dem in Windows enthaltenen Compiler bauen lässt.
Oberfläche auf Deutsch, Englisch und Spanisch.

## Download

Lade `Snipshot.exe` aus dem [neuesten Release](../../releases/latest) herunter und starte sie.
Windows 10 (ab Version 2004) oder Windows 11.

Die exe ist nicht signiert, deshalb fragt Windows SmartScreen beim ersten Start eventuell nach.

## Einstellungen

Rechtsklick auf das Tray-Symbol, dann **Einstellungen**. Jede Änderung gilt sofort.

- **Aufnahme**: Aufnahmedauer (ein Bild oder 1, 2, 3, 5 oder 10 Sekunden), Bilder pro Sekunde (5, 10, 15 oder 20), Mauszeiger mit aufnehmen (zuerst aus) und die Aufnahmetaste (jede Taste oder Kombination statt der Druck-Taste)
- **Aussehen**: Design (Dunkel, Tageslicht, Terminal, Neon oder Windows, das Hell/Dunkel und Akzentfarbe des PCs übernimmt) und Sprache (automatisch, Deutsch, Englisch oder Spanisch)
- **Extras**: Zwischenablage-Verlauf und Verkleinerer laden, ein- oder ausschalten und einstellen
- **Allgemein**: Mit Windows starten, was im Verlauf gespeichert wird (Bilder, GIFs, Texte), der Bilderordner und die Einrichtung
- **Hilfe und Update**: Anleitung, Fehler melden, Funktion wünschen und **Nach Updates suchen**

Die Einstellungen stehen in `snipshot.ini` neben der exe, das Tool bleibt also portabel:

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

Gespeicherte Screenshots landen in `Pictures\Snipshot`, der Verlauf in `Pictures\Snipshot\History`. Die Kategorien stehen dort in `Categories.txt`; die Bilder selbst werden nie verschoben. Gelöschte Aufnahmen landen im Papierkorb.

Erkannte Texte liegen dort als einfache, unverschlüsselte Textdateien. Wenn du das nicht willst, nimm in den Einstellungen unter **Im Verlauf speichern** den Haken bei **Texte** weg.

## Einrichtung und Extras

Beim ersten Start wählst du das Design und siehst dir die Tasten an. Danach probierst du in einem geführten Test die wichtigsten selbst aus, oder du überspringst ihn. Dann kommen die Extras: Der Zwischenablage-Verlauf ist empfohlen und schon angehakt, geladen wird er erst mit **Laden und weiter**. Auf der letzten Seite ist auch **Mit Windows starten** angehakt, **Beim Start nach Updates suchen** nicht. Nimm den Haken weg, wo du etwas nicht willst. In den Einstellungen kannst du die Einrichtung unter **Allgemein** wieder öffnen.

- **Zwischenablage-Verlauf** (38 KB): `Win` + `V` zeigt, was du zuletzt kopiert hast, mit Suche und eigenen Textbausteinen. Solange Snipshot läuft, ersetzt es den Verlauf von Windows; eine andere Taste wählst du in der Einrichtung oder den Einstellungen.
- **Für Discord verkleinern** (85 KB): macht eine Kopie, die ins Gratis-Limit von 20 MB passt, beim Teilen in Snipshot oder per Rechtsklick auf ein Video oder Bild.

Snipshot lädt nur, was du anhakst, über HTTPS aus dem Release auf GitHub, und nimmt nur Dateien an, deren Prüfsumme (SHA-256) fest in der exe steht. Sonst geht es nur ins Internet, wenn du nach Updates suchst: Dann fragt es GitHub nach der Nummer der neuesten Version und zeigt einen Knopf zur Downloadseite. Die Suche bei jedem Start ist aus, bis du sie einschaltest. Von selbst ersetzt wird nichts. Die Extras liegen im Ordner `Addons` neben der exe. Bringt ein neueres Snipshot neuere Extras mit, sagt es dir das einmal und ersetzt sie nur, wenn du auf **Aktualisieren** klickst.

**Hilfe und Ideen** im Tray-Menü und in den Einstellungen öffnet diese Anleitung, eine Fehlermeldung oder einen Funktionswunsch auf GitHub. Jedes Extra hat dafür seinen eigenen Knopf in den Einstellungen. Die Seite geht in deinem Browser auf; zum Melden brauchst du ein GitHub-Konto.

## Tasten

| Taste | Aktion |
| --- | --- |
| `Druck` | Aufnahme starten; erneut drücken beendet sie früher |
| `Strg` + `Druck` | Verlauf öffnen |
| Mausrad, `←` `→` | Vorheriges / nächstes Bild |
| Ziehen | Bereich auswählen |
| `R`, `F`, `V` | Bereich, Fenster, Vollbild |
| `1` bis `9`, `0` | Auswahl, Stift, Ellipse, Rechteck, Pfeil, Textmarker, Verpixeln, Nummer, Text, Weichzeichnen |
| Beim Schreiben von Text | `Enter` schließt ab, `Umschalt` + `Enter` neue Zeile, Mausrad ändert die Größe, `Esc` verwirft |
| `Strg` + `Z`, `Strg` + `Y` | Zurück, Wiederholen |
| Klick auf das Mausrad | Dieses Bild merken und weitermachen |
| `Leertaste` halten | Maske ausblenden, um das Fenster zu wechseln; die Aufnahme läuft dabei weiter (5 Bilder pro Sekunde, nur Änderungen, bis die temporäre Datei 2 GB hat). Loslassen hängt immer das aktuelle Bild an |
| `Strg` + `C`, `Enter`, Doppelklick | Kopieren und schließen |
| `Strg` + `S` | Als PNG speichern, kopieren und schließen |
| `T` | Text in der Auswahl (oder auf dem ganzen Bildschirm) erkennen und kopieren |
| `Strg+Umschalt+C` / `Umschalt+T` | Bild / erkannten Text zur Zwischenablage hinzufügen, statt sie zu ersetzen |
| `G` | Alle Bilder als GIF kopieren (oder die zwischen dem ersten und letzten gemerkten Bild) |
| `P` | Ausschnitt anheften; Ziehen verschiebt, Mausrad zoomt, Rechtsklick schließt |
| `S` | Ausschnitt und alle gemerkten Bilder über Windows teilen |
| `Umschalt` + `S` | Für Discord kopieren, bei Bedarf verkleinert (mit dem Extra) |
| `Esc`, Rechtsklick | Schließen |

Im Verlauf gelten `T`, `G`, `P`, `S`, `Strg` + `C`, `Strg` + `S` und `Entf` für die Auswahl, `Strg` + `A` wählt alles aus und `Strg` + `F` durchsucht die Texte.

`Alt` + `Druck` und `Win` + `Druck` bleiben Windows überlassen.

## Selbst bauen

Visual Studio ist nicht nötig. In PowerShell, im Ordner des Repositorys:

```powershell
.\build.ps1
```

Das Skript nutzt den in Windows enthaltenen C#-Compiler und legt `Snipshot.exe` neben den Quellcode.

## Lizenz

[MIT](LICENSE)
