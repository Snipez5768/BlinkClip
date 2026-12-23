# Blink – Design-Spezifikation (Augen, Animationen, KI-Zeiger, Screenshot)

Diese Datei beschreibt das Design von Blink so, dass man es in einem anderen Programm nachbauen kann: Maße, Farben,
Federn, Kurven und jede Augen-Animation mit ihren genauen Werten. Alle Zahlen stammen aus dem laufenden Code
(Stand 17.12.2026, Version 0.1.22). Die Pfade in Klammern zeigen, wo etwas im Blink-Code steht.

Einheiten: px sind CSS-Pixel bei 100 % Skalierung; Zeiten in Sekunden (s) oder Millisekunden (ms).

---

## 1. Grundsätze

- **Die Augen sind das Gesicht.** Vieles wird über die Augen gezeigt, mit Animationen, die man ohne Erklärung versteht.
- **Keine Zusatzzeichen:** nie „?“, „!“, „Zz“ oder „✓“ neben die Augen. Formwechsel (Herz, Stern) nur ganz selten.
- **Die Insel verformt sich mit:** Sie dehnt, streckt, hüpft und wackelt mit den Augen. Das ist der Kern des Stils.
- **Ruhig und elegant, nicht hektisch;** verspielt durch kleine Spontan-Reaktionen.
- **Immer nur eine Augen-Animation gleichzeitig** (Vorrang siehe 4.2).
- **Inhalt kommt aus der Unschärfe:** Alles, was sich öffnet, blendet von `blur(6px)` und Deckkraft 0 auf scharf.
- **Federn statt fester Zeiten** für Größen und Positionen (wie bei Apple).
- **„Bewegung reduzieren“:** Jede große Bewegung hat eine ruhige Ersatzfassung (meist nur Lider und Pupillen oder
  ein kurzes Aufblenden). Außerdem gilt `prefers-reduced-motion`.
- **Tempo-Regler:** Ein globaler Faktor 0,25–4 (Standard 1) teilt alle Ansprechzeiten und Dauern.

---

## 2. Farben und Schrift

| Zweck | Wert |
|---|---|
| Insel-Fläche (Standard) | `#000000` |
| Insel „Glas“ | `rgba(22,22,24,.78)` + `inset 0 0 0 .5px rgba(255,255,255,.14)` |
| Insel „mit Rand“ | `#000` + `inset 0 0 0 1px rgba(255,255,255,.16)` |
| Augen (Augapfel) | `#FFFFFF` |
| Pupille | `#1C1C1E` |
| Lider | Farbe der Insel (`#000`, bei Glas `#161618`) |
| Text hell / gedämpft | `#FFFFFF` / `rgba(235,235,245,.55)` |
| Grau inaktiv | `#8E8E93`, `#AEAEB2` |
| Flächen in der Insel | `#1C1C1E`, Hover `#2C2C2E`, gewählt `#3A3A3C` |
| Blau (Aktion, Klick-Ring) | `#0A84FF` |
| Grün (fertig, Kamera) | `#30D158` |
| Orange (Mikrofon, Timer, Claude-Frage) | `#FF9F0A` |
| Rot (Aufnahme, stumm) | `#FF453A` |
| Gelb (Editor-Farbe) | `#FFD60A` |

Schrift: `'Segoe UI Variable Text', 'Segoe UI', system-ui, sans-serif` (auf dem Mac entsprechend SF Pro).
Zahlen mit `font-variant-numeric: tabular-nums`. Typische Größen: 12,5 px / 600 für Titel in der Insel, 11–11,5 px
für Zusatztext, 14 px / 600 für die Uhrzeit auf der ruhenden Insel.

---

## 3. Die Insel

### 3.1 Maße

| | Breite | Höhe | Eckenradius |
|---|---|---|---|
| Ruhend | 120 | 34 | 17 (Kapsel) |
| Offen | 480 (je Seite anpassbar) | je Seite | 32 |
| Abstand vom oberen Rand | 12 | | |

- Das Fenster ist 920 px breit; die Insel sitzt horizontal mittig.
- Eine Aktivität (Musik, Timer …) gibt der ruhenden Insel ihre eigene Breite, Höhe und Rundung vor.
- **Zweite Aktivität:** Kreis mit Radius 17 px, 8 px rechts neben der Pille. Er tropft aus dem rechten Ende heraus:
  Der Radius wächst von 45 % auf 100 %, während ein „Goo“-Filter Kreis und Pille verbindet. Der Filter ist ein
  SVG-`feGaussianBlur` mit `stdDeviation 4`, danach `feColorMatrix` mit Alpha `22 -10`. Ist der Kreis ganz da, reißt
  der Tropfen ab.
- **Mikrofon- und Kamera-Punkte:** rechts in der Pille, je 6 × 6 px, 4 px Abstand, 14 px vom rechten Rand. Orange
  `#FF9F0A` steht für Mikrofon, Grün `#30D158` für Kamera. Sie ploppen mit `cubic-bezier(.3,1.6,.5,1)` in 0,35 s auf.

### 3.2 Federn

Gedämpfte Feder nach Apple, beschrieben durch die **Ansprechzeit** `response` (Dauer einer ungedämpften Schwingung)
und die **Dämpfung** `damping` (1 = ohne Überschwingen):

```
k = (2π / response)²          // Steifigkeit
c = 4π · damping / response   // Reibung
a = -k · (x - ziel) - c · v
v += a · h;  x += v · h       // halbimplizites Euler, Schritt h ≤ 1/240 s, dt höchstens 0,25 s
fertig, wenn |x - ziel| < 0,01 und |v| < 0,05
```

| Feder | response | damping | Wofür |
|---|---|---|---|
| Standard | 0,50 | 0,70 | allgemein (alte PeakPill-Werte) |
| SIZE | 0,50 | 0,78 | Breite, Höhe, Radius, y der Insel |
| EYES | 0,45 | 0,85 | Augen wandern von der Mitte in die Tab-Leiste (`ek`) |
| SOFT | 0,60 | 1,00 | Deckkraft, Stimmungen, Folgen |
| GREET | 0,45 | 0,72 | Start-Gruß (Insel wird breit) |
| look | 0,35 | 1,00 | wie stark die Pupillen der Maus folgen |
| hover | 0,40 | 0,80 | Freude beim Darüberfahren |
| grab | 0,35 | 0,75 | Greifen-Tropfen |
| Augen-Versatz (eyeX/eyeY) | 0,45 | 0,75 | Augen rutschen zur Seite einer Aktivität |
| zweiter Kreis | 0,55 | 0,60 | Tropfen reißt federnd ab |

CSS-Kurven für einfache Übergänge:
- Standard `cubic-bezier(.4,0,.2,1)`
- federnd `cubic-bezier(.34,1.3,.5,1)`
- Plopp `cubic-bezier(.3,1.6,.5,1)`

### 3.3 Öffnen und Schließen

- **Öffnen beim Darüberfahren (Standard):** Die Maus muss 300 ms ruhig auf der Insel liegen. Fährt sie schneller als
  450 px/s darüber, beginnt die Wartezeit neu. Während des Wartens **atmet die Insel an**:
  `pw +10·b, ph +3·b, sy ×(1+.06·b)`, wobei `b` 0…1 über die Feder läuft.
- Andere Öffnen-Modi: „sofort“ oder „nur Klick“.
- **Schließen:** Ist die Maus 0,8 s weg (mit 24 px Toleranz um die Insel), schließt sie sich. Hat Blink sie selbst
  geöffnet (per Sprache oder durch eine Seite), dauert es 1,5 s.
- **Inhalt:** Deckkraft = `ek`, Unschärfe = `blur(6·(1−ek) px)`. Ist die Insel zu, ist der Inhalt unsichtbar und
  seine CSS-Animationen sind angehalten.
- **Seitenwechsel „Gleiten“:** Die alte Seite weicht in 300 ms um 60 px zur Seite aus und blendet aus,
  `cubic-bezier(.4,0,1,1)`. Die neue kommt in 480 ms aus 120 px in Richtung des Tabs herein,
  `cubic-bezier(.32,1.18,.5,1)`. Die Höhe der Insel federt dabei mit.
- **Tab-Leiste:** nur Symbole, mittig in der Insel. Inaktive Symbole sind grau `#8E8E93`, das aktive ist weiß mit
  einem weißen Punkt (4 × 4 px) darunter. Der Punkt gleitet federnd zum gewählten Tab. Die Augen sitzen oben links
  (siehe 4.1).

### 3.4 Verstecken (eingeklappt)

- Die Insel taucht ab (Übergang „hide“). Am oberen Rand bleibt ein unsichtbarer Streifen von 120 × 8 px.
- Berührt die Maus den Streifen, fährt nur eine **kleine Pille** heraus: 54 × 7 px, schwarz, unten 5 px rund,
  federnd. Mit der Maus darüber wird sie 64 × 9 px groß. Erst ein **Klick** holt die Insel zurück (Übergang „show“).
  Fährt die Maus weg, zieht sich die Pille zurück.

---

## 4. Die Augen

### 4.1 Aufbau

```
Auge:   9 × 16 px, border-radius 4,5 px (Hochoval), weiß, overflow hidden
Abstand der Augenmitten: 14,5 px  (jedes Auge ±7,25 px von der Paarmitte; Lücke 5,5 px)
Pupille: 6,2 × 10 px (Faktor pup), border-radius 3 px, #1C1C1E, in Ruhe mittig im Auge
Oberlid: Fläche in Inselfarbe, von oben, Höhe = 17 px · lt,
         unten gewölbt (border-radius 0 0 50% 50%), seitlich je 1 px über den Rand
Unterlid: dasselbe von unten, Höhe = 17 px · lb, oben gewölbt (border-radius 50% 50% 0 0)
```

- Der Blick auf die Maus wird **für jedes Auge einzeln** gerechnet. Ist der Zeiger zwischen den Augen, schielen sie
  dadurch von selbst.
  ```
  gx = look · dx / (|dx| + 8) · 1,6        gy = look · dy / (|dy| + 8) · 2,8
  ```
  `dx`/`dy` ist der Abstand vom Auge zum Zeiger. Die Pupille bleibt immer mit 0,5 px Abstand im Auge.
- **Lage:** In Ruhe sitzen die Augen in der Inselmitte. In der offenen Insel sitzt das Augenpaar oben links in der
  Tab-Leiste: Paarmitte 27,4 px vom linken und 25,5 px vom oberen Rand, Größe 80 %. Der Weg dorthin läuft über `ek`
  (0 → 1) mit der Feder EYES.
- Ein Auge verlässt die Insel nie seitlich (es bleibt mindestens 5 px plus halbe Augenbreite vom Rand weg).
- **Formaugen** (selten): Herz bzw. Stern, 16 × 16 px, weiß.
  - Herz: `M8 14.5C8 14.5 1.5 10.2 1.5 5.8 1.5 3.6 3.2 2 5.2 2 6.5 2 7.5 2.7 8 3.7 8.5 2.7 9.5 2 10.8 2 12.8 2 14.5 3.6 14.5 5.8 14.5 10.2 8 14.5 8 14.5Z`
  - Stern: `M8 .5L9.6 6.4 15.5 8 9.6 9.6 8 15.5 6.4 9.6 .5 8 6.4 6.4Z`
  - Das Auge schrumpft mit `1−sk`, die Form wächst mit Überschwingen `sk·(1+.25·sin(π·sk))`. Das Herz wird auf
    0,74 skaliert, der Stern auf 0,8.

### 4.2 Die Pose: ein gemeinsames Modell für alle Animationen

Jede Animation liefert pro Zeitpunkt eine **Teil-Pose** als Abweichung von der Ruhe:

| Feld | Bedeutung | Ruhe |
|---|---|---|
| `px`, `py` | Pupillen-Versatz (px), auch je Auge `[links, rechts]` | 0 |
| `pup` | Pupillen-Größe (Faktor) | 1 |
| `lt`, `lb` | Ober- bzw. Unterlid, 0 = offen, 1 = zu (auch je Auge) | 0 |
| `eox`, `eoy` | Versatz beider Augen (px) | 0 |
| `eoyL`, `eoyR` | zusätzlicher y-Versatz je Auge | 0 |
| `sx`, `sy` | Augen-Skalierung | 1 |
| `rot` | Neigung des Augenpaars (Grad) | 0 |
| `eop` | Deckkraft der Augen | 1 |
| `gap` | zusätzlicher Augenabstand | 0 |
| `pw`, `ph` | Insel breiter/höher (px) | 0 |
| `pox`, `poy` | Insel verschieben (px) | 0 |
| `prot` | Insel drehen (Grad) | 0 |
| `psc` | Insel skalieren | 1 |
| `rad` | Eckenradius-Faktor | 1 |
| `pop` | Deckkraft der Insel | 1 |
| `shape`, `sk`, `spin`, `pulse` | Formaugen: `'h'`/`'s'`, Überblendung 0…1, Drehung, Puls | – |
| `blob`, `blobDir` | Greifen-Tropfen (px), Seite −1/1 | 0 |

**Kombinieren:** Additive Felder addieren `w·Wert`. Faktoren (`pup, sx, sy, eop, psc, rad, pop, pulse`) mischen mit
`x·(1+(f−1)·w)`. Bei Lidern gewinnt der größere Wert.

**Offene Insel:** Hier wirken nur Lider, Pupillen und Formaugen. Alles, was die Insel verformt oder die Augen weit
verschiebt, wird mit dem Gewicht `(1 − ek)` ausgeblendet; die offene Insel wackelt also nie.

**Vorrang (Ebenen):** `Leerlauf < Laune < Musik < Maus < KI < Ereignis`.
- Eine höhere Ebene unterbricht eine niedrigere; die unterbrochene blendet in 0,25 s aus.
- Gleiche Ebene: bis zu 3 Animationen warten in einer Schlange.
- Niedrigere Ebene: wird verworfen.
- Bei „Nicht stören“, im Vollbild, bei einer Präsentation oder einem Anruf spielen nur Blinzeln, Maus, KI und
  Ereignisse.

### 4.3 Kurven-Bausteine

Alle Animationen sind Formeln über die Zeit `u` (Sekunden seit dem Start):

```js
cl(x)               = min(1, max(0, x))
sm(x)               = smoothstep: x=cl(x); x·x·(3−2x)
seg(u, a, b)        = sm((u−a)/(b−a))                          // 0 → 1 zwischen a und b
hold(u, a, b, c, d) = seg(u,a,b) · (1 − seg(u,c,d))            // rein a→b, halten, raus c→d
bump(u, c, d)       = sin(π·(u−c)/d) wenn c ≤ u ≤ c+d, sonst 0 // ein Höcker der Länge d
osc(u, a, amp, f, d)= amp · e^(−(u−a)·d) · cos((u−a)·f) ab u ≥ a   // gedämpftes Nachschwingen
```

### 4.4 Leerlauf (Ebene „Leerlauf“)

Alle 10–25 s kommt eine Animation. Blinzeln kommt mit 35 % am häufigsten. Keine Animation außer Blinzeln kommt
zweimal hintereinander.

| Name | Dauer | Formel |
|---|---|---|
| Blinzeln | 3,2 | `lt = max(bump(.4,.16), bump(2.0,.14), bump(2.24,.14))` (einfach, dann doppelt) |
| Umschauen | 5 | `px = −1.4·hold(.3,.6,1.6,1.9) + 1.4·hold(1.8,2.1,3.2,3.5) − .9·hold(3.8,4.1,4.6,4.9)`; `py = −2.4·hold(3.8,4.1,4.6,4.9)`; `lt = bump(2.7,.15)` |
| Gähnen | 5 | `y = hold(.5,1,2,2.6)`; `lt = .62y + Blinzler bei 3.0/3.3`; `lb = .32y`; `sy = 1−.15y`; `ph = 9y + .8y·sin(28u)`; `pw = 8y` |
| Strecken | 4,5 | `s = seg(.4,.9)` bis 1,6 s, danach Nachfedern `e^(−5(u−1.6))·cos(18(u−1.6))`; `pw = 40k`, `gap = 10k`, `sx = 1+.15k`, `sy = 1−.12k`, `lt = .35s`, am Ende kurzes Pupillen-Zittern |
| Einnicken | 6 | Lid sinkt bis 2,5 s auf .55, dann auf .85 mit Nicken (`eoy +2.2`), bei 3,1 s hochschrecken: Lid springt auf, Augen federn `−1.8·e^(−4t)·cos(14t)`, Pupillen klein |
| Dösen | 5 | `lt = .9 − .5·hold(3,3.2,3.6,3.8)` (linst einmal), `sy = 1+.05·sin(2.5u)` |
| Langeweile | 5 | Pupillen drehen eine Runde (`px = 1.4·sin a`, `py = −2.4·cos a`), dann „meh“: `py +1.6`, `lt .4`, `pw −6` |
| Neugier | 5 | `k = hold(.5,1,2.6,3.2)`; Augen wandern zum Rand `eox = 22k·dir`, Insel wächst mit `pw = 20k`; Augen groß `sy +.1`, Pupillen `−12 %` |

### 4.5 Charakter-Momente (Ebene „Leerlauf“, höchstens einer pro 3 Minuten)

| Name | Dauer | Kern |
|---|---|---|
| Augenrollen | 3,6 | Pupillen im Halbkreis nach oben (`px = −1.6cos θ`, `py = −1.9sin θ`), dann „meh“: `lt .4`, `pw −6`, `ph −2`, `prot −2.5` |
| Heimlich beobachten | 4,4 | Augen linsen am Rand: `eox = 34k·dir`, `pw = 14k`, `pox = 7k·dir`; dann ertappt zurück und unschuldig (`lb .3`, Blinzler) |
| Schielen + Kichern | 3,6 | `px = [1.7, −1.7]`, danach Lachen: `lb .55`, Insel gluckst `ph/pw ±2·sin(30u)` |
| Pupillen-Fangen | 4 | Pupillen kreisen phasenversetzt (`sin(6u)` und `sin(6u−1.3)`), Insel kippt `±1.5°` |
| Niesen | 3,8 | Einatmen (`pw +10`, `ph +6`, Lid .55), „Hatschi“ (`pw +18`, `ph −11`, `poy +3`), dann Durchschütteln `pox = osc(1.45, 4, 40, 5)` |
| Schluckauf | 4 | drei Hüpfer bei 0,6 / 1,5 / 2,4 s: `poy −6`, `ph +3`, `sy +.2`, `pup −18 %` |
| Unschuldig tun | 4,2 | Blick nach oben rechts (`px 1.3`, `py −2`), `lb .25`, Insel und Augen schaukeln `±2.5°` |
| Schwindelig | 4,2 | Pupillen kreisen gegenläufig, Insel taumelt (`prot 4·sin 5u`), dann schüttelt sie sich klar |
| Herzaugen (selten, Ereignis) | 3,6 | Formauge Herz, `pw +10`, `pulse 1+.12·max(0, sin 10u)`; Auslöser: Lob |
| Sternenaugen (selten, Ereignis) | 3,6 | Formauge Stern, dreht sich `120°/s`, kleiner Hüpfer `poy −6`; Auslöser: große Aufgabe fertig |

### 4.6 Maus (Ebene „Maus“)

Einmalige Momente, jeweils mit Sperrzeit:

| Name | Auslöser | Dauer | Formel |
|---|---|---|---|
| Erschrecken | Zeiger schießt mit über 2200 px/s aus 30–220 px Entfernung auf die Insel zu (Sperre 8 s) | 1,8 | `eoy = osc(0,−3.2,16,6)`, `pup = 1−.38e^(−3u)`, Insel zuckt wie Gelee: `ph = osc(0,6,20,6)`, `pw = osc(0,−9,20,6)` |
| Klick-Zwinkern | Klick auf die ruhende Insel | 1,0 | Insel drückt sich ein (`pw +7`, `ph −4` als Höcker), federt nach; rechtes Auge zwinkert `lt[1] = bump(.15,.4)`, linkes lächelt `lb[0] .35` |
| Kitzeln | 4 Richtungswechsel in 1,2 s über der Insel (Sperre 6 s) | 1,9 | `lt .45`, `lb .5` (fröhlich gekniffen), Insel wackelt `pw 6·sin(24u)+4`, `ph −3·sin(24u)` |
| Hinterherschauen | Zeiger verlässt die Nähe mit über 1500 px/s (Sperre 5 s) | 2,4 | Insel lehnt sich nach (`pox 12·dir`, `pw 24`, `eox 8·dir`) und schnappt mit `osc(.75,1,15,5)` zurück |

Dauerhafte Blicke (überblendet, solange die Bedingung gilt):

- **Folgen** (Maus in der Nähe, nicht über der Insel): `pox = clamp(dx·.03, ±6)`, `pw = min(10, |dx|·.07)`.
- **Freude beim Darüberfahren:** `lb .48`, `pw 10+2·sin(5t)`, `ph 4`.
- **Schielen** (Zeiger höchstens 5 px neben der Mitte zwischen den Augen): `ph 3`, `sy 1.06`. Die Pupillen kreuzen
  sich von selbst.
- **Greifen** (Zeiger ruht langsam neben der Inselseite): Ein Tropfen wächst aus der Seite, `blob = 18·seg(Verweildauer,0,.6)`.
  Der Radius ist `9·cl(blob/6)`, der Goo-Filter verbindet Tropfen und Insel.

### 4.7 KI und Sprache (Ebene „KI“)

Sprechrhythmus: `voice(u) = max(0, sin 11u) · (.45 + .55·|sin(2.7u+1)|) · (sin 1.3u > −.6 ? 1 : .15)`

| Name | Wann | Dauer | Formel |
|---|---|---|---|
| Zuhören („Kopf schief“) | Taste gehalten / „Hey Blink“ | bis 16 | `rot 8°`, `prot 2.5°`, Insel atmet mit der Stimme `pw 5v`, `ph 2v` |
| Nicken | verstanden | 3,5 | zwei Nicker (`eoy 2.4`, `poy 2`, `ph −2`), dann Lächeln `lb .5` |
| Kopfschütteln | nicht verstanden | 3,5 | `pox = osc(.4,9,26,3.2)`, Augen schwingen mit, Lider skeptisch `lt .38` |
| Nachdenklich | KI denkt | bis zur Antwort | Blick langsam oben links (`px −1`, `py −2.2`), Insel atmet `pw 10`, `ph 3` mit `sin(1.26u)`, ab und zu Blinzeln |
| Insel spricht | Antwort kommt | laufend | Insel öffnet sich wie ein Mund: `ph 8v`, `pw 4v`, Augen wippen `eoy −1.2v` |
| Vorlesen | Text wird gesprochen | laufend | wie „spricht“, aber mit der echten Lautstärke 0…1 statt `v` |
| Verlegen | Lob | 3,6 | Blick zur Seite und Lächeln, Insel zieht sich zusammen und wippt |
| Schmollen | viele Fehler | 4 | Blick weg, Lider sinken (`lt .42`), Insel schmaler (`pw −16`) und rückt weg (`pox −12`) |

### 4.8 Ereignisse (Ebene „Ereignis“)

| Name | Wann | Dauer | Formel |
|---|---|---|---|
| Aufhorchen | Mitteilung kommt | 2,4 | Hüpfer `poy −6`, Insel streckt sich `pw 14` und schwingt nach, Augen hoch und groß (`eoy −2`, `sy +.12`) |
| Erschlaffen | Akku schwach | 4 | Insel sackt zusammen (`pw −16`, `ph −4`, `poy +3`), Augen halb zu (`lt .48`), Blick nach unten |
| Energiestoß | Ladekabel | 3,5 | Insel zittert (`pox 2·sin 90u`), Augen reißen auf (`sy +.15`, `pup −15 %`), dann Lächeln |
| Wiedersehensfreude | nach langer Pause | 3,6 | Augen reißen auf, Insel springt (`poy −7`), streckt sich (`pw 16`), zwei kleine Hüpfer, Lächeln |

### 4.9 Musik (Ebene „Musik“)

- **Im Takt / Kopfnicken, Headbangen, Träumen:** folgen dem echten Takt (Takt-Erkennung über die Audio-Ausgabe).
- **Beben** (Bass-Schlag, 2,1 s): `pw 16d + osc`, `ph 5d`, Augen kneifen (`lt .6d`, `lb .3d`).
- **Verliebt** (Song geliked, 3,6 s): weiches Lächeln `lb .55`, Insel plustert sich auf (`pw 12`, `ph 3`).
- **Seufzen** (Song endet, 4 s): kurz hochschauen, dann tief ausatmen (`pw −14`, `ph −3`), Augen halb zu.

### 4.10 Tageszeit und Laune

- **Wachrütteln** (13–15 Uhr, höchstens 2-mal am Tag, 3,6 s): Augen fallen fast zu, dann schüttelt sich die Insel
  wach (`pox = osc(1.4,6,40,4)`), Augen reißen auf.
- **Schläfrig** (nach 23 Uhr, 4 s): Augen fallen zu und schrecken hoch.
- **Entspannt** (Feierabend oder Wochenende, höchstens alle 30 min, 4 s): Insel breiter und flacher (`pw 16`,
  `ph −3`), Augen lächeln.
- **Dauerstimmungen** (blenden über die SOFT-Feder ein und aus):
  - Abend ab 20 Uhr: `lb .2, lt .15, pw −10+2·sin(1.4t)`
  - Nacht: `lt .48, pw −6`
  - Nicht stören („Konzentriert“): `lt .38, lb .18, pw −12+2.5·sin(1.6t)`

### 4.11 Übergänge der Insel

| Übergang | Dauer | Formel |
|---|---|---|
| Öffnen („Vorausschauen“) | 1,0 (Federn starten 0,12 s später) | Blick in die Ecke oben links (`px −1.6`, `py −1.4`), Hüpfer im Bogen `eoy −5·bump(.14,.35)`, Blinzeln bei der Landung |
| Schließen („Blinzelnd“) | 0,75 | `lt = hold(0,.12,.45,.6)`: Augen zu, solange die Insel schrumpft |
| Verstecken („Abtauchen“) | 1,3, bleibt stehen | Augen zu, Insel wird zum Strich (`pw −70`, `ph −28`) und gleitet hoch (`poy −26`), blendet aus |
| Zeigen („Gucken“) | 3,4 | erst eine kleine Insel (`pw −44`, `psc .75`), Augen schauen sich um, dann wächst sie auf volle Größe, Lächeln |
| Platz machen | 1,2, bleibt stehen | Augen schauen erst nach unten (`py 2.2`), dann fährt die Insel hoch (`poy −54`) und blendet aus |
| Zurückkommen | 2,2 | gleitet herunter mit Nachfedern, schaut neugierig nach unten |
| Aktivität startet („Rutschen“) | 1,2 | Augen neigen sich in die Bewegung (`rot −10`, `sx 1.22`, `sy .9`) und federn nach |

### 4.12 Weitere Insel-Momente

- **Start-Gruß:** Die Insel erscheint mit geschlossenen Augen, öffnet sie und wird breit (Feder GREET). Der Text
  (z. B. „Guten Morgen · 7° bewölkt · 14:00 Termin“) steht 52 px vom linken Rand und kommt aus `blur(6px)`. Nach
  etwa 2,4 s schrumpft die Insel zurück.
- **„Blende alles aus“:** Die Insel blendet in 0,5 s aus, nur die Augen bleiben, mit leichtem Schatten
  `0 1px 6px rgba(0,0,0,.55)`.
- **Timer abgelaufen:** Eine orange Glocke schwingt in Schüben (0,75 s Schwingen, dann Pause). Beim ersten Klingeln
  schwingt die ganze Insel etwa 6° mit, danach etwa 2°. Die Augen erschrecken und schauen dann zur Glocke.
- **Kopiert:** Eine graue Box `#2C2C2E` (etwa 236 px) öffnet sich. Der Text fliegt als kleine Karte im Wurfbogen
  hinein (0,62 s). Die Box zieht sich zur Mitte zu einem Ring zusammen, der Ring füllt sich grün `#30D158` und gibt
  eine grüne Kugel mit Haken frei.
- **Download fertig („Schlucken“):** Ein blauer Tropfen hüpft aus der Insel hoch und fällt in ihre Mitte. Die Insel
  schluckt ihn mit einer Welle, die Augen lächeln, dann ploppt ein grüner Haken auf.

---

## 5. Der KI-Zeiger (Tropfen mit Augen)

Steuert die KI den PC, verlassen die Augen die Insel und werden zu einem eigenen Zeiger. Die echte Maus bleibt frei.
In der Insel steht währenddessen ein blauer Funke (`sparkles`, `#0A84FF`) statt der Augen; die große Ansicht zeigt
„Augen unterwegs“.

### 5.1 Form

```
Tropfen: 30 × 30 px, schwarz, border-radius 2px 50% 50% 50%
         → die spitze Ecke oben links ist die Klickstelle (transform-origin 0 0)
Schatten: 0 3px 10px rgba(0,0,0,.35), Rand inset 0 0 0 1px rgba(255,255,255,.14)
Augen im Tropfen: links 5 px, oben 7 px, zwei Augen 9 × 16 (Radius 4,5), Abstand 3 px
Pupillen: 6,2 × 10, Radius 3, #1C1C1E, in Ruhe bei x 1,4 / y 3; Bewegung 0,22 s cubic-bezier(.3,1.3,.5,1)
```

### 5.2 Bewegung

- **Erscheinen:** Der Tropfen ploppt mit Überschwingen von Größe 0,2 auf 1:
  `1 + 2.2·(k−1)³ + 1.2·(k−1)²`. Aus der Insel heraus dauert das 420 ms, sonst 260 ms.
- **Gleiten zum Ziel:** Weg mit `easeInOutCubic` über die vorgegebene Zeit (typisch 700–900 ms).
- **Neigung:** Der Tropfen neigt sich in Bewegungsrichtung. Ziel ist `clamp(vx·2.2, ±18°)`, je Bild nähert sich die
  Neigung um 35 % an.
- **Blick:** Die Pupillen schauen zum Ziel: `(1.4·dx/d, 3·dy/d)` mit `d` = Abstand zum Ziel.
- **Kometen-Schweif:** 4 Kopien des Tropfens folgen den Positionen von vor 3, 6, 9 und 12 Bildern. Sie werden
  kleiner (`1 − .16·(i+1)`) und blasser (`.28 − .06·i`) und erscheinen nur, wenn sie mehr als 4 px entfernt sind.
- **Klick:** Die Augen kneifen zusammen (`scaleY .55` für 240 ms, Übergang 0,12 s). Ein blauer Ring läuft aus:
  30 × 30 px, Rand 2 px `#0A84FF`, Größe 0,3 → 1,6, Deckkraft 1 → 0 in 500 ms `ease-out`.
- **Tippen:** Die Pupillen zittern seitlich `1.4·sin(t/90ms)`, Blick nach unten (`y 2`).
- **Wartet auf dich (Rückfrage):** Die Pupillen schauen nach oben zur Insel (`0, −3`).
- **Heimflug:** in 900 ms zur Insel, dann schrumpft der Tropfen in 260 ms auf 0,3 und blendet aus. Die Augen sind
  wieder in der Insel und lächeln.

### 5.3 „Zeig mir wie“

- **Ziel-Ring:** um das Ziel mit 5 px Abstand, Rand 2,5 px `#0A84FF`, Radius 9 px, Leuchten
  `0 0 0 4px rgba(10,132,255,.25)`. Er pulsiert alle 1,3 s auf `0 0 0 9px rgba(10,132,255,.08)` und erscheint mit
  `scale .9 → 1` in 0,25 s `cubic-bezier(.3,1.4,.5,1)`.
- **Sprechblase:** rechts neben dem Ziel (am Bildschirmrand links davon); schwarz, Radius 12, Polster 7 × 11 px,
  höchstens 300 px breit, 12,5 px Schrift. Darüber steht klein die Schritt-Zeile (10,5 px, gedämpft). Sie erscheint mit
  `translateY(4px) scale(.96) → none`.
- **Richtig geklickt:** Ein grüner Kreis `#30D158` (26 px) mit schwarzem Haken ploppt auf:
  0,2 → 1,1 → 1, nach 0,8 s blendet er aus.

---

## 6. Screenshot-Werkzeug

### 6.1 Aufnahme-Leiste („A · Sofort“)

- **Bildschirm:** Er wird eingefroren (Standbild) und abgedunkelt mit `rgba(0,0,0,.28)`. Statt des Mauszeigers
  erscheint ein Fadenkreuz: 22 × 22 px, weiße Linie 2,4 px mit schwarzer Mittellinie 1 px.
- **Leiste unten in der Mitte:** 22 px vom Rand, 52 px hoch, Radius 18.
  - Glas `rgba(30,30,32,.74)` + `backdrop-filter: blur(22px) saturate(1.6)`, Rand `1px rgba(255,255,255,.14)`,
    Schatten `0 10px 30px rgba(0,0,0,.3)`.
  - Federt von unten herein: aus 90 px Tiefe in 0,55 s `cubic-bezier(.34,1.28,.5,1)`.
- **Inhalt der Leiste:**
  - ✕ (24 px Kreis, `rgba(255,255,255,.14)`).
  - Vier Arten mit Namen: **Bereich, Fenster, Ganz, Video**. Jede Art ist ein Knopf von 40 px Höhe und mindestens
    50 px Breite, Radius 11, mit Symbol und 10,5 px Text. Inaktiv `#AEAEB2`, Hover `rgba(255,255,255,.08)`,
    gewählt `#3A3A3C` und weiß. Video hat ein rotes Symbol `#FF453A`.
  - Trennstrich 1 × 20 px.
  - **„Mehr“** (drei Punkte). Ist eine Art aus „Mehr“ gewählt, zeigt der Knopf deren Symbol. Ein laufender
    Selbstauslöser erscheint als blaues Zahl-Abzeichen.
- **„Mehr“-Popover:** über der Leiste, rechtsbündig, 236 px breit, Radius 14, Glas `rgba(30,30,32,.92)`. Es enthält
  zwei Spalten:
  - Freihand, Scrollen, GIF, Farbe (Pipette), Text, Erklären.
  - „Letzten Bereich nochmal“.
  - Selbstauslöser: Aus, 3, 5 oder 10 s.

  Zeilen sind 30 px hoch, Radius 8; gewählt `#0A84FF`. Das Popover ploppt mit `scale(.85) translateY(6px) → none`
  in 0,32 s `cubic-bezier(.34,1.4,.5,1)` auf.
- **Bedienung:**
  - Kein Bereich ist vorausgewählt und es gibt keinen Bestätigen-Knopf: Bereich aufziehen und loslassen nimmt sofort
    auf.
  - Mit **Umschalt beim Loslassen** bleibt der Rahmen zum Nachjustieren stehen. Dann nimmt Enter, ein Doppelklick oder
    erneutes Loslassen auf.
- **Auswahl:**
  - Rand 1,5 px weiß, außen `0 0 0 1px rgba(0,0,0,.25)`; der Rest ist abgedunkelt.
  - Vier runde Griffe (8 px, weiß), außer beim Fenster.
  - Darunter die Größe in einer Kapsel `rgba(0,0,0,.78)`, Schrift 11 px / 600, Radius 9.
- **Pipette:**
  - Lupe von 132 px Durchmesser (11 × 11 Bildpunkte vergrößert, Pixel scharf), weißer Ring 2 px, Mittelpunkt
    12 × 12 px.
  - Darunter der Farbwert (Hex mit Farbpunkt).
- **Freihand:** Linie weiß 1,5 px über einem dunklen Schatten-Strich 3,5 px, Fläche `rgba(255,255,255,.08)`.
- **Laufende Aufnahme:**
  - Rahmen 2 px weiß, bei Video rot `#FF453A` mit Leuchten.
  - Die Insel wird etwas breiter (156 px) und zeigt einen roten pulsierenden Punkt (9 px) und die Zeit.

### 6.2 Auslösen: Die Insel „schluckt“ das Bild

Zeiten in Sekunden ab dem Auslösen. Die Insel ist dabei eine Pose auf Basis von 120 × 34; Breite und Höhe ergeben
sich aus `pw`/`ph`.

1. **Hinschauen** (0–0,25): Die Augen schauen nach unten auf den Bildschirm (`py 2.4 → 0`).
2. **Luft holen** (0–0,3): `w +8`, `h +3` (Höcker).
3. **Zusammendrücken wie ein Auslöser** (0,28–0,62):
   - Insel: `w −28`, `h −9`.
   - Augen: gequetscht (`sx 1.15`, `sy .8`) und zu (`lt = hold(.28,.35,.55,.63)`).
4. **Loslassen** (ab 0,62): Die Insel federt stark nach (`w + osc(.62, 8, 20, 6)`, `h + osc(.62, 3, 22, 6)`).
5. **Blitz** (0,59): Die Insel blitzt hell `rgb(232,232,236)` als Höcker über 0,16 s. Zugleich blitzt der
   Bildschirm weiß bis 55 % Deckkraft für 380 ms.
6. **Ausschnitt bleibt stehen:** Das Standbild verschwindet sofort, nur der Ausschnitt bleibt an seinem Platz
   (Radius 2, Schatten `0 8px 26px rgba(0,0,0,.35)`).
7. **Öffnen zum Empfang** (ab 0,95, 0,3 s weich):
   - Die Insel wird 210 × 74 groß, Radius 40.
   - Die Augen reißen auf (`sy +18 %`, `sx +8 %`, Pupillen −15 %) und verfolgen das hochkommende Bild (`px` wackelt).
8. **Bild fliegt** (1,1–1,6): Der Ausschnitt fliegt im Wurfbogen in die Insel.
   - Bei 55 % des Wegs ist er auf halber Strecke und 30 px höher, Größe 45 %.
   - Am Ende hat er die Zielgröße `min(.15, 60/max(w,h))` und 60 % Deckkraft.
   - Dauer 500 ms, `cubic-bezier(.45,0,.3,1)`.
9. **Schlucken** (ab 1,57): Eine deutliche Welle (`h +10`, `w −10` als Höcker über 0,26 s, dann Nachschwingen
   `osc(7,18,5)`). Die Augen lächeln (`lb .55`).
10. **Freudenhüpfer** (ab 2,35): Hüpfer `poy −5`, Augen `eoy −1.5`, Augen wackeln `px 2·sin(18t)`.
11. **Vorschau** (ab 3,0): Die Augen blenden aus, die Insel wird zur Vorschau.

Bei „Bewegung reduzieren“ sowie bei Video und GIF fällt alles weg: kurzes Aufblenden, dann sofort die Vorschau.

### 6.3 Vorschau in der Insel

- Die Insel ist 430 px breit, Radius 26; die Höhe passt sich an (24 px + Bild, mindestens 70 px).
- **Aufbau:**
  - Vorschaubild: höchstens 104 × 72, Radius 8. Ziehen legt das Bild in jede App ab, ein Tippen öffnet die
    Screenshot-Übersicht.
  - „Screenshot“ (13,5 px / 600), darunter „W × H · schon in der Zwischenablage“ (11,5 px, gedämpft).
  - Knöpfe als Kapseln: 28 px hoch, Radius 14, `#1C1C1E`. **Bearbeiten** blau `#0A84FF`, dazu „Text“ und „KI fragen“
    (ohne KI: „Anheften“).
  - Oben rechts ✕ (22 px).
- Der Inhalt kommt aus `blur(3px)`, sobald die Insel fast ihre Breite hat.
- **Verschwinden:** nach 5 s, oder 2,5 s nachdem die Maus sie verlassen hat. Solange die Maus darauf ist, bleibt sie.

### 6.4 Editor („Werkzeuge rund ums Bild“)

- Es gibt kein Fenster: Das Bild schwebt groß über dem abgedunkelten, unscharfen Bildschirm. Es fliegt beim Öffnen
  aus der Insel und nach „Fertig“ wieder hinein.
- Unter dem Bild sitzt eine schwarze Kapsel mit Rückgängig, Stift, Marker, Text, Form, Pfeil, Zuschneiden,
  Verpixeln, Live-Text und KI.
- Farbpunkte: `#FF453A`, `#FFD60A`, `#30D158`, `#0A84FF`, `#FFFFFF`.
- Oben links ✕, oben rechts Kopieren und **Fertig** (blau).
- Alles bleibt bis „Fertig“ änderbar; Rückgängig nimmt den letzten Schritt zurück, auch das Zuschneiden.
- Währenddessen ruht die Insel klein und schaut nach unten zum Bild (`py 2.4`).

### 6.5 Augen während des Screenshots

| Zustand | Pose |
|---|---|
| Leiste offen / Editor | schauen nach unten: `py 2.4` |
| Selbstauslöser zählt | schauen zur Zahl: `px 2.2, py .4` |
| Video- / GIF-Aufnahme | `py .6` |
| Scroll-Aufnahme | schauen nach unten links: `px −1.6, py 1.6` |
| Vorschau | ausgeblendet (`eop 0`) |

---

## 7. Umsetzungshinweise

- **Bildschleife:** Nur zeichnen, solange sich etwas bewegt. Laufen auf der ruhenden Insel nur ruhige Dinge
  (Musik-Pille, Augen im Takt), reichen 60 Bilder pro Sekunde, auch auf 120/165-Hz-Bildschirmen. Langsames Atmen
  braucht 30 Bilder pro Sekunde. Ruht alles, wird gar nicht gezeichnet; ein Zeitgeber wartet dann bis zur nächsten
  Leerlauf-Animation.
- **Zeichnen:** Insel und Augen werden pro Bild aus Grundgeometrie plus Pose gesetzt (`transform`,
  `width`/`height`, `border-radius`); keine Layout-Animationen über CSS-Übergänge.
- **Durchklickbar:** Nur die gezeichneten Flächen (Insel, Tropfen, Kreis) nehmen Klicks an; der Rest des Fensters
  ist durchlässig.
- **Mauspositionen** müssen ohne Verzögerung ankommen, etwa 120-mal pro Sekunde. Langsame Arbeit gehört nie auf den
  Faden, der sie liefert (siehe Blinks Hauptfaden-Wächter).

Vorschauen mit allen Varianten liegen in `docs/mockups/` (z. B. `augen-*.html`, `screenshot.html`,
`rand-und-screenshot.html`, `zeig-mir-wie.html`). Die Übersicht aller Animationen steht in `docs/animationen.html`.
