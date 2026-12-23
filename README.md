# BlinkClip

**Zwischenablage und Screenshots für Windows 10 und 11, in einem kleinen Programm.** Win + V öffnet deinen Verlauf direkt am Text-Cursor. Dazu kommen Screenshots mit Editor, Text aus Bildern und ein Stapel, der Kopiertes der Reihe nach einfügt. Und zwei Augen, die mitschauen.

<img src="docs/media/auftakt.webp" width="100%" alt="Win + V öffnet den Verlauf am Cursor, ein Eintrag wird angeheftet, ein Link eingefügt">

**[⬇ BlinkClip herunterladen](https://github.com/Snipez5768/BlinkClip/releases/latest/download/BlinkClip-Setup.exe)** · **[▶ Film ansehen](https://snipez5768.github.io/BlinkClip/)** (1:14 Minuten, ohne Ton)

| Kürzel | Was passiert |
|---|---|
| **Win + V** | Verlauf öffnen |
| **Strg + Alt + S** | Screenshot: Bereich, Fenster oder ganzer Bildschirm |
| **Strg + Alt + R** | denselben Bereich noch einmal aufnehmen |
| **Strg + Alt + T** | Text vom Bildschirm kopieren |
| **Strg + Alt + V** | Kopier-Stapel starten oder beenden |

Alle Kürzel lassen sich ändern.

## Alles auf einen Blick

<img src="docs/media/ueberblick.png" width="100%" alt="Überblick: Verlauf, Kopier-Stapel, Screenshot, Editor, Suche, Text vom Bildschirm und breite Ansicht">

## Suchen

Fenster auf, lostippen. Die Suche findet auch Wörter, die auf Bildern stehen.

<img src="docs/media/suche.webp" width="100%" alt="Die Suche nach Rechnung findet eine Datei und ein Bild, auf dem das Wort steht">

## Kopier-Stapel

Mehrere Einträge anhaken, **Als Stapel** klicken, und jedes Strg + V fügt den nächsten ein. Die Insel oben zählt mit.

<img src="docs/media/stapel.webp" width="100%" alt="Drei Einträge werden angehakt und füllen mit dreimal Strg + V ein Formular aus">

## Screenshot

Bereich aufziehen, loslassen, fertig. Das Bild fliegt in die Ecke und liegt in der Zwischenablage. Eine Datei entsteht erst, wenn du auf Speichern klickst.

<img src="docs/media/screenshot.webp" width="100%" alt="Ein Bereich wird aufgezogen, der Ausschnitt fliegt unten rechts in die Ecke">

## Editor

Rechtsklick auf das Bild in der Ecke: Stift, Marker, Pfeil, Formen, Text, Nummern, Verpixeln und Zuschneiden.

<img src="docs/media/editor.webp" width="100%" alt="Im Editor kommen ein Pfeil und Nummern dazu, das Passwort wird verpixelt">

## Text vom Bildschirm

Strg + Alt + T, Bereich aufziehen, und der Text darin ist kopiert. Die Erkennung kommt von Windows und läuft auf deinem PC.

<img src="docs/media/text.webp" width="100%" alt="Aus einem Bild wird Text kopiert und in eine Notiz eingefügt">

## Ansichten und Einstellungen

Strg + B wechselt zwischen kompakt und breit. Hinter dem Zahnrad steckt der Rest.

<img src="docs/media/ansichten.webp" width="100%" alt="Das Fenster wird breit und zeigt eine große Vorschau, danach öffnen sich die Einstellungen">

## Datenschutz

- Verlauf und Screenshots liegen nur im Arbeitsspeicher. Nach dem Beenden sind sie weg.
- Angeheftete Texte bleiben nur erhalten, wenn du es einschaltest, verschlüsselt für dein Windows-Konto.
- Erkannte Passwörter verschwinden nach einer Minute. Passwortmanager werden übersprungen.
- Ins Internet geht BlinkClip nur, wenn du selbst einen Link oder eine Adresse öffnest, und einmal am Tag, um bei GitHub nach einer neuen Version zu fragen. Das lässt sich abschalten, und installiert wird nur auf Klick.

## Installieren

1. [`BlinkClip-Setup.exe`](https://github.com/Snipez5768/BlinkClip/releases/latest/download/BlinkClip-Setup.exe) laden und starten. Administrator-Rechte und .NET sind nicht nötig.
2. Das Setup ist nicht signiert, deshalb kann Windows warnen. Dann auf *Weitere Informationen* und *Trotzdem ausführen* klicken.
3. **Win + V** drücken.

Neue Versionen meldet BlinkClip selbst. Von Hand geht es unter *Einstellungen › Updates*.

Entfernen: *Einstellungen › Apps › Installierte Apps › BlinkClip*.

## Selbst bauen

Braucht das .NET 10 SDK. Nur das Programm:

```powershell
dotnet publish -c Release -o publish
```

Mit Installer (braucht zusätzlich `vpk`):

```powershell
.\scripts\release.ps1 -Version 1.0.0
```

## Mehr

- [Anleitung](docs/anleitung.md): jede Funktion, jede Taste, jede Einstellung
- [Alle Bilder und Videos](docs/media)
- [Quelle der Mockups](docs/praesentation): HTML-Szenen, aufgenommen mit [.render](.render)

---

<sub>Bilder und Videos sind nachgebaute Mockups mit erfundenen Beispielen. Maße, Farben und Symbole stammen aus der App.</sub>
