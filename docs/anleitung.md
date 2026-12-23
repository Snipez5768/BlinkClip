# BlinkClip: Anleitung

[English guide](guide.md)

Blinks Zwischenablage und Screenshot als eigenes, kleines Programm, im Blink-Design (`docs/design-blink.md`). BlinkClip braucht Blink nicht: Programm, Einstellungen und
Installer sind eigenständig.
Das Win+V-Fenster folgt dem Mockup `docs/mockups/win-v-neu.html` (1A · 2A · 3A · 4A).

| Kürzel (in den Einstellungen änderbar) | Was passiert |
|---|---|
| **Win + V** | Verlauf direkt am Text-Cursor (statt der Windows-Zwischenablage) |
| **Strg + Alt + S** | Screenshot: Bereich, Fenster oder ganzer Bildschirm |
| **Strg + Alt + R** | Screenshot wiederholen: derselbe Bereich noch einmal, sofort |
| **Strg + Alt + T** | Text vom Bildschirm |
| **Strg + Alt + V** | Kopier-Stapel starten / beenden |

## Win + V

- Oben: Augen, Suche, Kopier-Stapel-Knopf und Zahnrad (Einstellungen).
- Bilder stehen als runde Vorschauen in einer Reihe, darunter die Einträge in Abschnitten **Angeheftet, Heute, Gestern,
  Früher** mit Art-Symbol, Text, App und Alter.
- Die gewählte Zeile zeigt ihre Knöpfe: **Markieren, Anheften, Kopieren, Löschen, Mehr, Einfügen**. Klick auf eine Zeile fügt ein.
- Tippen sucht, ↑ ↓ wählt (in der Bilderreihe auch ← →), **Enter** fügt ein, **Entf** löscht (wenn in der Suche nichts hinter dem Cursor steht),
  **Esc** leert erst die Suche bzw. Markierung und schließt dann.

- **Mehr** (der Knopf „…“ oder ein Rechtsklick auf Zeile oder Bild): alles, was mit dem Eintrag geht.
  In der breiten Ansicht stehen die meisten davon direkt unter der Vorschau.
- **Herausziehen:** eine Zeile oder ein Bild mit gedrückter Maus aus der Liste in ein anderes Programm ziehen und dort
  ablegen. Ist der Eintrag ausgewählt, kommen die anderen ausgewählten mit, wenn alles Texte oder alles Dateien sind.
  Die Zwischenablage bleibt, wie sie ist. Bilder gehen nur in Programme, die Bilder annehmen, nicht in einen Ordner: dafür
  müsste erst eine Datei entstehen („Als Datei speichern“).
- **Rückgängig:** nach dem Löschen steht unten sechs Sekunden lang eine Pille „Gelöscht · Rückgängig“ mit ablaufender Uhr. **Strg + Z** geht, solange das
  Fenster offen ist, auch mehrmals. Beim Schließen ist Gelöschtes endgültig weg.
- **Ohne Formatierung:** **Umschalt + Enter** fügt nur den Text ein, ohne Schrift, Farben und Links (Dateien als Pfad).
  Normales Einfügen bringt die Formatierung mit; abschaltbar in den Einstellungen.
- **Strg + 1 bis 9** fügt sofort ein. Strg kurz halten zeigt rechts in jeder Zeile ihre Tasten: zuerst die sichtbaren Zeilen, dann die Bilder.
- **Alle auswählen:** **Strg + A** oder „alle“ unten im Fenster nimmt alles, was gerade zu sehen ist (auch nur die
  Treffer einer Suche); nochmal hebt es auf. Ist etwas ausgewählt, schwebt unten eine Kapsel mit der Anzahl und den Knöpfen
  **Alle auswählen**, **Alle abwählen** und **Ausgewählte löschen** (auch Entf).
- **Text ändern** (F2): die Zeile selbst wird zum Feld, die anderen rutschen nach unten. Was du währenddessen kopierst,
  erscheint danach in der Liste. **Enter** fügt ihn geändert ein, Umschalt + Enter macht eine neue
  Zeile, „Speichern“ (Strg + S) ändert nur den Eintrag, Esc lässt alles, wie es war.
- **Passend zur Art** (Strg + O): Link öffnen (nur http und https), Adresse in Google Maps zeigen, Datei im Ordner zeigen.
  Farben lassen sich als HEX oder RGB kopieren. Nur bei Link und Maps geht etwas ins Internet, und nur beim Klick.
- **Suche in Bildern:** neue Bilder werden im Hintergrund auf diesem PC gelesen, die Suche findet auch Wörter darauf.

### Stapel-Einfügen (mehrere auf einmal)

1. **Anhaken an der Seite:** links an jeder Zeile (bei Bildern oben rechts) ist ein Kreis. Klick hakt an; **gedrückt
   halten und hoch oder runter ziehen** hakt jede Zeile an, über die du fährst, nummeriert ab 1 in Zieh-Richtung. Den
   gleichen Weg zurückziehen nimmt die Haken wieder ab; auf einem angehakten Kreis anfangen und ziehen hakt ab.
   Auch **Tab**, **Strg + Klick** oder der Markieren-Knopf an der Zeile hakt an. Sobald etwas angehakt ist, hakt auch
   ein normaler Klick an.
2. Neben dem Fenster erscheint die Stapel-Karte mit **Aufheben**, **Als Stapel** und **Alle einfügen**.
   - **Alle einfügen** (oder **Enter**) fügt alle auf einmal ein.
   - **Als Stapel** macht daraus einen Kopier-Stapel (siehe unten): jedes Strg + V fügt den nächsten ein.

Nur Texte kommen zusammen (eine Zeile je Eintrag); mit Bildern oder Dateien wird jeder Eintrag einzeln nacheinander
eingefügt.

### Kopier-Stapel (Strg + V der Reihe nach)

**Strg + Alt + V** (oder der Stapel-Knopf im Fenster) startet ihn. Alles, was du danach kopierst, kommt auf den Stapel.
Jedes **Strg + V** fügt den nächsten Eintrag in der Kopier-Reihenfolge ein. Eine kleine Insel oben zeigt, wie viele noch
übrig sind und was als Nächstes kommt – die Zahl leuchtet weiß und rollt bei jeder Änderung wie ein Zählwerk
(Einstellung „Ring um die Stapel-Zahl“: zusätzlich ein Ring, der zeigt, wie viel noch übrig ist). Ist der Stapel leer,
läuft ein grüner Wisch über die Insel („✓ Stapel fertig“), dann zieht sie sich zu einem Strich zusammen und verschwindet
nach oben. ✕ auf der
Insel oder nochmal Strg + Alt + V beendet ihn vorher. Jedes Strg + V zählt, auch ganz schnell hintereinander: kommt
das nächste, bevor der Stapel weitergerückt ist, rückt er sofort vor, noch bevor das Programm die Taste sieht.

Der Stapel geht auch mit dem, was **schon im Verlauf** ist: Einträge anhaken (Texte, Bilder, Dateien) und **Als Stapel**
(oder den Stapel-Knopf oben) klicken. Was du danach noch kopierst, kommt hinten dazu.

## Einstellungen (Zahnrad im Fenster, oder Infobereich → Einstellungen)

- **Allgemein:** Sprache (English oder Deutsch, wirkt sofort), Mit Windows starten, Win + V übernehmen, Verlauf leeren (Angeheftetes bleibt), BlinkClip beenden.
- **Updates:** nach Updates suchen, aktualisieren, von selbst suchen (an). Wartet eine neue Version, steht die Gruppe ganz oben.
- **Verlauf:** Angeheftetes behalten (aus), wie viele Einträge und Bilder behalten werden, Text in Bildern finden,
  Formatierung mit einfügen, Passwörter nach 1 Minute löschen, Ansicht.
- **Screenshot:** startet mit Bereich, Fenster oder Ganz; Vorschau in der Ecke an/aus.
- **Knöpfe:** Lupe für Symbole an/aus, Stärke (110–170 %), Nachbarn wachsen mit.
- **Tastenkürzel:** Liste, Screenshot, Screenshot wiederholen, Text vom Bildschirm und Kopier-Stapel. Klick aufs Kürzel, dann die neuen Tasten drücken (Esc bricht ab).

## Knöpfe

- Unter der Maus spielt das Symbol seine Aktion (der Deckel vom Papierkorb geht auf, der Haken zeichnet sich) und wird
  durch die **Lupe** größer; der Knopf selbst füllt sich nicht. Nur **Fertig** blendet von Blau nach Grün, und das **✕**
  im Editor wird rot und klappt nach kurzer Zeit zu „Abbrechen“ auf.
- Der Name des Knopfs steht in einer kleinen Blase, die von Knopf zu Knopf mitgleitet.
- **Bestätigung:** Einfügen und Alle einfügen sagen „Eingefügt“ (bzw. „Kopiert“, wenn es kein Fenster zum Einfügen gab),
  Als Stapel „Liegt bereit“, Fertig und Als Kopie „Kopiert“; Kopieren und Anheften werden kurz zum grünen Haken, nach
  Speichern erscheint „Gespeichert“. Das Win+V-Fenster bleibt dafür eine halbe Sekunde stehen, eingefügt wird sofort,
  und Klicks gehen in dieser Zeit schon durch das Fenster hindurch.

## Bewegungen

Ausgesucht in `docs/mockups/animationen.html`; alles ist kurz und federt leicht nach.

- **Liste:** Das Grau der gewählten Zeile gleitet mit. Gelöschtes fliegt nach rechts weg, dann rücken die anderen nach.
  Angeheftetes hebt sich ab und wandert nach oben. Neues schiebt sich von oben herein.
- **Stapel-Karte:** Nimmst du mit dem ✕ einen Eintrag heraus, rutscht das nächste ✕ genau unter die Maus. Die Karte behält
  so lange ihre Größe und wird erst kleiner, wenn die Maus sie verlassen hat. Das Fenster selbst ändert seine Größe nie
  (`src/Ui/Stage.cs`), sonst ruckelt es.
- **Einstellungen:** Sie kommen von unten (`docs/mockups/einstellungen-oeffnen.html`, 4). Die Liste schiebt nach oben hinaus und
  zieht sie hinter sich her, die Gruppen kommen nacheinander an und federn leicht ein. Zurück läuft alles nach unten.
  Die Augen und die Oberkante bleiben stehen, nur die Höhe ändert sich. Wandern muss sie nur, wenn darunter kein Platz ist.
- **Suchen:** Treffer gleiten nach oben, das Suchwort ist blau markiert. Der Rest wird dunkel, rutscht darunter und
  klappt weg, sobald du kurz nicht tippst.
- **Kleine Bewegungen** (`docs/mockups/kleine-animationen.html`: A2, B4, C3, D2, E2, F2, G3, H2, I2): Beim Herausziehen
  schrumpft die Zeile zu einem kleinen Zettel unter der Maus, in der Liste bleibt sie blass stehen. Beim Wechsel der Ansicht wächst erst
  das Fenster, dann steigen Vorschau, Text und Knöpfe nacheinander auf. Müsste das Fenster dafür wandern (rechts zu wenig
  Platz), blendet es stattdessen kurz aus und ein. In der leeren Liste schauen die Augen groß über den unteren Rand und
  bleiben dort in der Mitte; oben rückt die Suche an ihre Stelle und rechts steht ein ✕. Pille und Kapsel steigen aus dem unteren Rand, „…“ wächst selbst zum Menü.
- **Editor:** Neue Nummern ploppen auf. Das Bild wächst aus der Ecke (oder seiner Kachel) und fliegt bei „Fertig“ in die Ecke. Nach „Abbrechen“
  geht es dorthin zurück, wenn es von dort kam. Rückgängig verblasst, der graue Kreis gleitet zum Werkzeug, beim
  Zuschneiden fahren erst die Ränder zu, dann wird der Ausschnitt groß.
- **Augen:** Sie schauen der Maus überall auf dem Bildschirm etwas verspätet nach, kneifen nach Kopieren und Einfügen
  kurz zusammen und nicken ein, wenn 30 Sekunden lang nichts passiert. Immer nur eins davon gleichzeitig.

## Strg + Alt + S

- Der Bildschirm friert ein und wird abgedunkelt, unten ist die Leiste mit **Bereich, Fenster, Ganz** (oder Tasten 1, 2, 3).
- Bereich aufziehen und loslassen nimmt sofort auf. Mit **Umschalt** beim Loslassen bleibt der Rahmen zum Nachjustieren
  stehen, dann nimmt Enter, ein Doppelklick oder erneutes Loslassen auf. **Esc** bricht ab.
- Ohne Blitz: Der Bildschirm taut auf und der Ausschnitt fliegt im Bogen **unten rechts in die Ecke**. Dort liegt er
  als nacktes Bild ohne Rahmen (6 s, solange die Maus darauf ist länger). Mit der Maus darauf: **Anschauen** (auch per
  Klick aufs Bild), **Speichern** („Speichern unter …“, PNG oder JPEG) und ✕ rechts oben. **Ziehen** legt das Bild
  direkt in eine andere App (aus dem Speicher, ohne Datei).

- **Screenshot wiederholen** (Strg + Alt + R, oder im Infobereich): nimmt denselben Bereich wie beim letzten Mal sofort
  noch einmal auf, ohne Auswahl. War es „Text vom Bildschirm“, wird wieder nur der Text gelesen. Nach einem Neustart von
  BlinkClip gibt es noch keinen letzten Bereich, dann öffnet sich die normale Auswahl.

### Win + V: Kompakt oder Breit

- **Kompakt** (Standard): Bilder als abgerundete Kacheln – beim Darüberfahren ⓘ, Anschauen und Bearbeiten unten auf
  dem Bild (oben links bleibt frei für den Kreis zum Markieren). ⓘ zeigt darunter eine kleine Karte mit Maßen, Herkunft und Zeit, dazu Kopieren und Einfügen. Die Einträge sind zweizeilig (Text, darunter App und Zeit). Der gewählte Eintrag zeigt runde Knöpfe,
  ihr Name erscheint als kleine Sprechblase, dazu das blaue Einfügen.
- **Breit** (**Strg + B** wechselt hin und her, oder Einstellungen → Verlauf → Ansicht): links Filter (Alles, Text, Links, Bilder, Code) und die Liste,
  rechts groß der gewählte Eintrag – ganzer Text, Bild oder Farbe – mit allen Knöpfen darunter.

- **Stapel:** sobald etwas markiert ist (Tab, Strg + Klick oder der Kreis vorne), erscheint vorne eine Leiste mit
  einem Punkt pro Eintrag – dort, wo sonst die Symbole stehen; die Liste bleibt, wo sie ist. Freie Einträge sind blaue Ringe, markierte grüne
  Punkte mit ihrer Nummer; ein Klick auf einen Punkt nimmt ihn dazu oder heraus. Die Leiste ist blau und nur zwischen
  zwei markierten Einträgen direkt untereinander grün, mit einem kleinen Pfeil zur höheren Nummer.
- **Stapel-Karte:** neben dem Fenster stehen die markierten Einträge als grüner Zeitstrahl in ihrer Reihenfolge. Ziehen
  sortiert um – die anderen weichen aus, die Nummern zählen mit, auch auf der Leiste. ✕ nimmt einen heraus; darunter
  Als Stapel und Alle einfügen.
- **Schließen:** über die Augen oben links fahren – sie werden zu einem ✕, ein Klick schließt das Fenster.
  Ist die Liste leer, sind die Augen unten, dann steht das ✕ fest oben rechts. In den
  Einstellungen stehen sie an derselben Stelle und werden zu einem <, ein Klick führt zurück zur Liste.

### Bearbeiten

- **Rechtsklick auf das Bild unten rechts** (oder „Bearbeiten“ / Taste E in der Großansicht) öffnet den Editor groß
  in der Mitte. Werkzeuge: **Stift** (P), **Marker** (M), **Pfeil** (A), **Rechteck** (R), **Kreis** (O), **Text** (T),
  **Nummern** (N), **Verpixeln** (B) und **Zuschneiden** (C), Rückgängig (Strg + Z) und Wiederholen (Strg + Y). Umschalt hält
  Quadrate, Kreise und Pfeile in 45°-Schritten.
- Aussehen wie in Blink: oben ruht die kleine Insel und schaut aufs Bild, unter dem Bild eine schwarze Kapsel mit
  runden Knöpfen (der Name erscheint beim Darüberfahren). Das gewählte Werkzeug trägt einen Punkt in seiner Farbe;
  **nochmal klicken** (oder Rechtsklick) öffnet „Farbe“ in derselben Leiste: die übrigen Werkzeuge verschwinden, der
  Punkt rollt durch die Leiste und lässt sechs Farben und drei Stärken aufgehen. Auf „Farbe“ nach links oder rechts
  ziehen stellt die Deckkraft ein. Das Werkzeug bleibt dabei unter der Maus stehen; erst wenn die Maus die offene
  Leiste verlässt, gleitet sie wieder in die Mitte.
  ✕ oben links, Textmodus, Als Kopie und Fertig oben rechts.
- **Rechteck und Kreis** haben Rand und Füllung: nochmal auf das gewählte Werkzeug klicken (oder Rechtsklick)
  öffnet daneben **„Rand ⇄ Füllung“**, ⇄ (oder X) tauscht die beiden Farben. Ein Klick auf Rand
  oder Füllung lässt die übrigen Werkzeuge verschwinden, an ihrer Stelle gehen die Farben auf (beim Rand auch die
  drei Stärken, bei der Füllung zusätzlich „keine“ – dunkel mit rotem Strich). Auf dem offenen Knopf nach links oder
  rechts ziehen stellt die Deckkraft ein (heller Balken und Zahl). Unter dem Werkzeug zeigen zwei Punkte Rand und
  Füllung. Einstellung „Form auf Rand und Füllung“ (Standard an): beim Rechteck Quadrate statt Punkte.
- **Nummern** (N): jeder Klick setzt die nächste Zahl in einem Kreis (1, 2, 3 …); gedrückt ziehen schiebt sie erst noch an
  ihren Platz. Farbe, Größe und Deckkraft wie bei den anderen Werkzeugen.
- **Auswählen** (V): schon Gezeichnetes nachträglich ändern. Anklicken wählt ein Objekt, Umschalt oder Strg + Klick
  nimmt weitere dazu oder heraus, ein gezogener Rahmen wählt alles, was er berührt, Strg + A alles. Die Leiste zeigt
  dann Farbe, Stärke, Deckkraft (bei Rechteck und Kreis Rand und Füllung) der Auswahl und den **Papierkorb**; Entf löscht
  auch. Ziehen verschiebt, Esc hebt die Auswahl auf. Alles lässt sich mit Strg + Z zurücknehmen. Die Farben zum
  Zeichnen bleiben dabei, wie sie waren.
- **Fertig** (Enter) ersetzt das Original im Verlauf und in der Zwischenablage, **Als Kopie** behält das Original und
  legt das bearbeitete Bild dazu. Danach liegt das neue Bild wieder unten rechts. Esc mit Änderungen fragt einmal nach.
- **Textmodus** im Editor (Taste K oder der Knopf „Textmodus“): Text Buchstabe für Buchstabe markieren wie in der Großansicht –
  ziehen, Doppelklick ein Wort, dreifach die Zeile, Strg + A alles. Strg + C oder „Auswahl kopieren“ kopiert die Markierung,
  ohne Markierung „Alles kopieren“. Nach dem Zuschneiden zählt nur der Text im Ausschnitt; das Bild kommt so mit, wie
  es gerade aussieht. Esc hebt die Markierung auf und verlässt dann den Textmodus.
- Auch hier wird nichts auf die Festplatte geschrieben.

### Text aus Bildern

- **Großansicht wie Live Text:** Über Text wird der Zeiger zum Textcursor. Ziehen markiert Buchstabe für Buchstabe (auch
  über mehrere Zeilen), Doppelklick ein Wort, dreifach die Zeile, Strg + A alles; Umschalt + Klick und Umschalt + Pfeile
  ändern das Ende. Windows sagt nur, wo ein Wort steht; die Grenzen der Buchstaben rechnet `ShotText.Cuts` aus. **Text kopieren** kopiert die Markierung
  oder, wenn nichts markiert ist, den ganzen Text (Strg + C kopiert die Markierung, sonst das Bild). **Bild kopieren**
  kopiert das Bild. Esc hebt erst die Markierung auf, dann schließt es.
- **Win + V:** Bilder haben „Text kopieren“, „Anschauen“ und „Speichern“.
- Text aus einem Bild kommt **zusammen mit dem Bild** in die Zwischenablage: Textfelder bekommen den Text,
  Bildprogramme das Bild.
- **Strg + Alt + T – Text vom Bildschirm:** Bereich aufziehen, nur der Text landet in der Zwischenablage (kein Bild,
  kein Screenshot im Verlauf). Unten rechts sagt eine kleine Pille „Text kopiert“ mit den ersten Wörtern.
- Die Texterkennung ist die von Windows (Windows.Media.Ocr) in den Sprachen des Windows-Profils. Sie läuft auf diesem
  PC, nichts geht ins Internet, nichts wird gespeichert.

## Fast nichts auf der Festplatte

Verlauf und Screenshots liegen **nur im Arbeitsspeicher** und in der Windows-Zwischenablage.
Beim Beenden ist der Verlauf weg. Screenshots sind außerdem für die Windows-Cloud-Zwischenablage gesperrt.
Passwortmanager und Apps, die nicht aufgezeichnet werden wollen, werden übersprungen.

Gespeichert werden die Einstellungen: `%APPDATA%\BlinkClip\settings.json`. Nur wenn du **Angeheftetes behalten**
einschaltest (von Haus aus aus), kommen die angehefteten Texte dazu: `angeheftet.dat` im selben Ordner, verschlüsselt
für dein Windows-Konto, ohne Bilder und ohne erkannte Passwörter. Ausschalten löscht die Datei. Ein Screenshot landet nur dann als
Datei auf dem PC, wenn du selbst auf **Speichern** klickst und den Ort wählst.

## Updates

Kurz nach dem Start und dann einmal am Tag fragt BlinkClip bei GitHub nach einer neuen Version (abschaltbar). Gibt es eine,
fällt oben eine Insel mit den Augen herein und klappt auf: **Update** lädt und startet neu, ✕ lässt es für später. Sie kommt je
Version nur einmal, nicht über Vollbild-Programmen, Screenshots oder dem Kopier-Stapel. Der blaue Punkt am Zahnrad bleibt.
Beim Laden füllt sich die Insel blau, dann läuft ein grüner Wisch darüber, und die neue Version meldet sich mit einem Haken.
Ein Update leert den Verlauf, weil er nur im Arbeitsspeicher liegt. Geladen und installiert wird nie ohne Klick.
Das geht erst ab 1.1.0, und nur in der installierten Fassung.

## Infobereich

Klick aufs Symbol öffnet die Liste. Das Menü hat: Zwischenablage öffnen, Screenshot, Screenshot wiederholen, Text vom Bildschirm, Kopier-Stapel, Nach Updates suchen, Einstellungen, Beenden.

Blink selbst belegt Win + V und Strg + Alt + S auch. Beide sollten nicht gleichzeitig laufen.

## Installieren

Beim ersten Start fragt BlinkClip nach der Sprache. Vorausgewählt ist Englisch, auch wenn man das Fenster einfach schließt.
Wer von 1.0 kommt, wird ebenfalls einmal gefragt.

`Installer\BlinkClip-Setup.exe` doppelklicken. Es braucht keine Admin-Rechte und kein .NET, richtet BlinkClip in
`%LOCALAPPDATA%\BlinkClip` ein (mit Eintrag im Startmenü) und startet es. Läuft schon ein BlinkClip aus einem anderen
Ordner, wird es dabei beendet; war „Mit Windows starten“ an, startet Windows ab dann das installierte. Ein neueres Setup
aktualisiert das alte. Wird BlinkClip noch einmal gestartet, öffnet sich die Liste.

Entfernen: Windows-Einstellungen → Apps → BlinkClip. Einstellungen und behaltenes Angeheftetes bleiben in
`%APPDATA%\BlinkClip` liegen.

## Bauen

```powershell
.\scripts\release.ps1 -Version 1.0.0
```

Braucht .NET 10 und `vpk` (`dotnet tool install -g vpk --version 1.2.161`) und legt das Setup nach `Installer`, dazu `BlinkClip-<Version>-full.nupkg` und
`releases.win.json`. **Alle drei Dateien gehören ins GitHub-Release**, sonst findet BlinkClip das Update nicht. Für jede neue
Fassung die Nummer erhöhen. Nur das Programm, ohne Setup: `dotnet publish -c Release -o publish`.

Neue Texte in der Oberfläche immer in beiden Sprachen schreiben: `Loc("Paste", "Einfügen")` (`src/Lang.cs`).

Nur im Debug-Build: `BlinkClip.exe --render <Ordner>` zeichnet das Fenster mit Beispiel-Einträgen als PNG (ohne es zu zeigen),
`--knob-test <Ordner> mehr` (auch `mehr-breit`, `bewegung`, `bewegung-breit`, `menue`, `sprache`, `update`, `update-insel`, `editor`, `editor-bewegung`) und
`--editor-test <Ordner>` prüfen unsichtbar und ohne die Zwischenablage anzufassen. `--language-png <Datei>` zeichnet die Sprachwahl;
mit `BLINKCLIP_LANG=en` werden die Bilder englisch.
