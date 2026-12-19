---
title: Befehle und die Wörter der Befehlszeile
order: 81
summary: Ein einziger Satz von Zeichen- und Modellierbefehlen, eingegeben mit AutoCAD- oder Rhino-Namen, gestartet aus Zeichnen oder Studio, in jeder Ansicht gleich.
---

## Ein einziger Satz von Befehlen

Das Zeichnen in Lapin nutzt einen einzigen Satz von Befehlen, ganz gleich, ob Sie einen Grundriss zeichnen, auf einer Fläche in 3D skizzieren oder ein Bauteil definieren. **Zeichnen** und **Studio** starten dieselben Befehle: **Linie** auf der Registerkarte Zeichnen, **Linie** auf der Registerkarte Studio, <kbd>L</kbd>, **LINE** und Rhinos **Line** sind ein und dasselbe. Zeichnen Sie über die Schaltflächen oder geben Sie ein Wort in die Befehlszeile ein und drücken Sie <kbd>Enter</kbd>.

Rhinos Namen sind **Aliase** neben denen von AutoCAD: Sie ersetzen niemals ein Wort, das Sie bereits eingeben. <kbd>L</kbd> bleibt weiterhin Linie und <kbd>A</kbd> bleibt Bogen, und die Wörter, die Sie Ihren eigenen Befehlen zugewiesen haben (**Datei → Einstellungen → Tastenkürzel**), bleiben erhalten. Die folgende Tabelle listet jeden Befehl mit seinen Wörtern auf; geben Sie eines davon ein, groß oder klein geschrieben.

<!-- commands -->

**Drücken/Ziehen** reagiert auf das Wort **PushPull** (und ist auf der Registerkarte Studio <kbd>PU</kbd>). **Boolesche Operationen** wirken auf die Auswahl: Sind Studio-Körper ausgewählt, erzeugen **BooleanUnion**, **BooleanDifference** und **BooleanIntersection** (oder **UNION**, **SUBTRACT**, **INTERSECT**) die parametrischen booleschen Operationen von Studio mit dem ersten Körper als Zielkörper; sind gezeichnete Formen in einer Ansicht ausgewählt, vereinigen, subtrahieren oder schneiden sie die Formen.

## Hilfe in der Befehlszeile

Geben Sie **HELP** ein und drücken Sie <kbd>Enter</kbd>: Sie werden gefragt, zu welchem Befehl, und geben dessen Wort ein (beliebig eines seiner Wörter, auch die von Rhino, wie `Sweep1`) und drücken <kbd>Enter</kbd>. Die Befehlszeile gibt dann die Wörter des Befehls aus, wo er läuft und was er nacheinander abfragt. <kbd>Enter</kbd> ohne Wort listet jeden Befehl mit seinen Wörtern auf. `?loft` erledigt das in einem Schritt. Die Wörter sind dieselben, die die Befehlszeile beim Tippen vorschlägt: Der Vorschlag für einen Befehl zeigt seine anderen Wörter und das Kürzel seiner Schaltfläche.

![HELP Sweep1 im Eingabeverlauf: die Wörter des Befehls, wo er läuft und was er abfragt](shots/commands-help.webp)

## Die Registerkarten Studio und Zeichnen

Die Gruppe **Zeichnen** der Registerkarte **Studio** startet die obigen Befehle:

- **Linie**, **Rechteck**, **Kreis**, **Versatz** und **Polylinie**, der **3-Punkt-Bogen** sowie **Stutzen**, **Dehnen** und **Abrunden** unter **Skizze bearbeiten**, jeweils in der Ansicht vor Ihnen: in einem Grundriss, Schnitt oder einer Ansicht sind es die Befehle der Registerkarte Zeichnen, die in dieser Ansicht zeichnen; auf einer Arbeitsebene in 3D zeichnen sie darauf.
- **Direkteingabe**, eine Schaltfläche daneben, schaltet um, ob sie auf die Art von SketchUp oder als CAD-Befehle zeichnen ([unten](#direkte-eingabe)). In der 3D-Ansicht eingeschaltet zeichnen die Schaltflächen Linie, Rechteck, Kreis und Versatz direkt auf die Fläche unter dem Cursor, wie in SketchUp ([Skizzieren in 3D](studio.md#sketching-in-3d)).
- Ihre Kürzel, <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KA</kbd> und <kbd>KO</kbd>, bleiben wie bisher.

## Direkte Eingabe

**Direkteingabe** ist ein Schalter über denselben Befehlen, keine eigenen Werkzeuge: **Studio → Zeichnen → Direkte Eingabe** sowie eine Schaltfläche auf dem Arbeitsebenen-Chip und auf dem Chip eines in 3D zeichnenden Werkzeugs. Sie wird für diesen Rechner gemerkt: in der 3D-Ansicht ein- und in den 2D-Ansichten ausgeschaltet, bis Sie sie ändern (der Schalter vor Ihnen gilt immer für die Ansicht, in der Sie sich befinden).

- **Ein, in der 3D-Ansicht**: Linie, Rechteck, Kreis und Versatz (von beiden Registerkarten, eingetippt als `L`, `REC`, `C`, `O` oder `LINE` oder über <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KO</kbd>) zeichnen wie in SketchUp: Der Cursor fängt Endpunkte, Mittelpunkte, Kanten sowie die rote, grüne und blaue Achse in der Ebene ab (die Pfeiltasten sperren eine davon), und ein Wert wird eingetippt, ohne ein Feld anzuklicken. Eine geschlossene Form erhält sofort den Pfeil für Drücken/Ziehen. Über einer ebenen Fläche bildet diese Fläche die Ebene; ist eine Ebene als Arbeitsebene festgelegt (**CPLANE**, **Fläche wählen**, eine ausgewählte Referenzebene), zeichnen sie darauf. Versatz wirkt auf eine Fläche, auf einer benannten Ebene ist es also der eigene Befehl OFFSET. Solange eine Skizze geöffnet ist (Auf Fläche skizzieren, Skizze eines Bauteils oder eines Umrisses), bleiben sie die CAD-Befehle, die deren Zwangsbedingungen beibehalten.
- **Aus**: Es sind ausschließlich die CAD-Befehle mit dem Objektfang, Ortho und der Spurverfolgung eines Grundrisses auf der Arbeitsebene sowie den eigenen eingetippten Werten der Befehlszeile. Es läuft immer nur eine der beiden Fangarten gleichzeitig.
- **Eingetippte Werte** kennen zwei Schreibweisen, und Direkte Eingabe entscheidet, welche Ihre Eingabe an einer Ecke oder Länge liest:

| Sie tippen ein | Direkte Eingabe aus (Befehlszeile) | Direkte Eingabe ein |
|---|---|---|
| `1200,600` nach der ersten Ecke eines Rechtecks | die gegenüberliegende Ecke bei x 1200, y 600 | ein Rechteck 1200 breit und 600 hoch, in Richtung Cursor |
| `@1200,600` | die Größe ab der ersten Ecke | dasselbe |
| `1200<30` nach dem ersten Punkt einer Linie | ein Punkt bei 1200 und 30° ab dem Ursprung | der nächste Punkt, 1200 unter 30° ab dem letzten |
| `r300` bei einem Kreis | nicht gelesen | ein Radius von 300 |
| `1200` | ein Abstand in Richtung Cursor | dasselbe |

`@` und `#` folgen immer der Befehlszeile, unabhängig von der Stellung des Schalters.

![Direkte Eingabe ein: RECTANGLE mit gesetzter erster Ecke und als 3 m, 2 m eingetippter Größe; der Chip zeigt den gedrückten Schalter](shots/commands-direct-input.webp)

## Arbeitsebenen in 3D

In der 3D-Ansicht zeichnet ein Befehl auf einer **Arbeitsebene**, und ein Chip oben nennt sie: *Arbeitsebene: Erdgeschoss · Auto*.

- **Auto**, wie Rhinos automatische Konstruktionsebene und die Flächen von SketchUp: Ist keine Ebene festgelegt, wählt der erste Punkt eines Befehls die Ebene. Über einer ebenen Fläche des Modells nennt der Chip bereits die Ebene der Fläche (*Wand 1, Südseite*); klicken Sie, und Linie, Rechteck oder Kreis wird auf dieser Fläche gezeichnet. Im freien Raum ist es die Ebene des aktiven Geschosses. Die gewählte Ebene bleibt für diesen Befehl und die folgenden bestehen; <kbd>Esc</kbd> ohne laufenden Befehl kehrt zu Auto zurück. Halten Sie beim ersten Klick <kbd>Shift</kbd> gedrückt, um die zuvor verwendete Ebene beizubehalten.
- Die Ebene einer Fläche wird nur einmal erzeugt. Erneutes Wählen derselben Fläche (über die Auto-Ebene, **Fläche wählen** im Chip, Studios **Ebene auf Fläche** oder **Auf Fläche skizzieren**) findet die dort bereits liegende Ebene, statt eine weitere anzulegen.
- **CPLANE** (Rhinos Wort, oder **WP**) benennt die Ebene über ihre Schlüsselwörter: **Face** (ebene Fläche anklicken), **3Point** (Ursprung, Punkt auf der x-Achse, Punkt in der Ebene), **View** (rechtwinklig zur Kamera in 3D; in Grundriss, Schnitt oder Ansicht die eigene Ebene der Ansicht), **Elevation** (die Ebene einer Ansicht: Nord, Süd, Ost oder West), **Offset** (parallel zur aktuellen Zeichenebene, in einem Abstand), **Welt** (**Top**: Ebene des Geschosses; **Front** und **Right**: durch den Ursprung), **Benannt** (eine Referenzebene des Projekts nach Namen oder Nummer in der Liste), **Previous** und **Auto** (<kbd>Enter</kbd>). Eine festgelegte Ebene bleibt bis **×** im Chip erhalten. **Auf Ebene schauen** dreht die Ansicht senkrecht darauf, **In 2D öffnen** öffnet sie als Ansicht. In einem Grundriss oder Schnitt öffnet CPLANE die Ebene, die es erzeugt. **UCS** behält seine Bedeutung in Grundrissen.
- Studio → **Arbeitsebenen** enthält **Arbeitsebene (CPLANE)** neben den anderen Wegen zum Erstellen einer Ebene.

![Die automatische Arbeitsebene: Der erste Punkt auf der Wandfläche hat deren Ebene übernommen, und der Chip benennt sie](shots/commands-work-plane.webp)

### Unbenutzte Ebenen bereinigen

Vor dieser Version legte das Auswählen einer Fläche bei jedem Klick eine neue Ebene an. **Verwalten → Unbenutzte Ebenen bereinigen** (auch unter Studio → **Arbeitsebenen**) listet die Referenzebenen auf, auf denen nichts gezeichnet, gehostet oder gesperrt ist und die auf keinem Plan erscheinen. Haken Sie die zu entfernenden an und drücken Sie **Angehakte entfernen**: Ein Rückgängig-Schritt holt sie zurück. Lapin tut dies niemals von sich aus.

![Unbenutzte Ebenen bereinigen: die Ebenen, die von nichts verwendet werden, angehakt](shots/commands-purge-planes.webp)

## Gehostet oder frei

Was auf einer Referenzebene gezeichnet ist, bewegt sich mit ihr: Verschieben oder drehen Sie die Ebene (über ihre Eigenschaften oder das Gizmo), gehen ihre Linien und die darauf skizzierten Studio-Körper mit. Eine auf der Fläche eines Elements erzeugte Ebene (durch die automatische Arbeitsebene, **CPLANE Face**, **Fläche wählen** oder **Auf Fläche skizzieren**) ist auf dieser Fläche **gehostet**: Verschieben oder drehen Sie die Wand, oder ändern Sie ihre Dicke, folgt die Ebene ihrer Fläche mit allem darauf im selben Rückgängig-Schritt. Fällt die Fläche weg (die Wand wird gelöscht), bleibt die Ebene, wo sie war, und die Körper darauf weisen darauf hin.

Der Eigenschaftenbereich zeigt dies in einer Zeile für eine gezeichnete Form, einen Körper, eine Ebene sowie ein an eine Achse oder Ebene gebundenes Element: **Gehostet auf** *Ziegelwand 285, Südseite* (die Ebene, auf der es gezeichnet ist), mit zwei Schaltflächen.

- **Lösen** (Befehl **DISSOCIATE** oder **LetGo**): Es bleibt exakt dort, wo es ist, und folgt nicht mehr. Formen und Körper wechseln auf eine eigene freie Ebene (nicht unter den Referenzebenen aufgelistet); ein Körper nimmt seine gesamte Skizze samt Löchern mit. Eine gelöste Ebene folgt ihrer Fläche nicht mehr; ein Element wird entkoppelt.
- **Hosten auf…** (Befehl **REHOST** oder **HostOn**): Klicken Sie in der 3D-Ansicht auf eine ebene Fläche oder geben Sie Namen oder Nummer einer Referenzebene ein. Was in dieser Ebene liegt (innerhalb von 1 mm und weniger als 0,1° verdreht), wird auf ihr gehostet und folgt ihr fortan. Liegt es weiter entfernt, nennt Lapin den Abstand und belässt es; geben Sie bei der Aufforderung zuerst **P** (**Project**) ein, wird es entlang ihrer Normalen auf die Ebene verschoben.

Jeder Vorgang ist ein Rückgängig-Schritt, und Formen wie Körper behalten ihre Identität (ihre GlobalIds). Projekte, die vor dieser Version gespeichert wurden, behalten ihre Ebenen wie zuvor: Eine damals auf einer Fläche angelegte Ebene bleibt frei, bis Sie sie hosten.

![Gehostet oder frei: die Skizze auf der Wandfläche, im Eigenschaftenbereich Gehostet auf mit Lösen und Hosten auf…](shots/commands-hosted.webp)

## 3D-Befehle überall

**EXTRUDE**, **REVOLVE**, **SWEEP** und **LOFT** (und Rhinos **ExtrudeCrv**, **Revolve**, **Sweep1**, **Loft**) stellen überall dieselben Fragen. Wo Sie sich befinden, entscheidet, was sie erzeugen: im Modell einen Studio-Körper, im Bauteileditor einen Körper des Bauteils, mit **NEW**, **J** (Join), **CUT** und **INT** (Intersect) als Schlüsselwörtern ([Der Bauteileditor](studio-parts.md#der-bauteile-editor)). Die booleschen Operationen verhalten sich genauso: Studio-Körper im Modell, Körper des Bauteils im Bauteileditor. **SWEEP** läuft auch entlang von Kanten eines anderen in 3D angeklickten Elements und folgt ihm, wenn es sich ändert ([Einen Körper erzeugen](studio.md#making-a-solid)).

## Als Bauteil speichern und zurück

**SAVEPART** (Rhinos **Block**) macht die Auswahl, direkt im Modell erstellt, zu einem platzierten Bauteil; **EXPLODEPART** (**ExplodeBlock**) gibt es als einfache Körper und Elemente zurück. **EXPLODE** mit ausschließlich platzierten Bauteilen in der Auswahl tut dasselbe. Beides ist beschrieben unter [Als Bauteil speichern und Bauteil auflösen](studio-parts.md#als-bauteil-speichern-und-bauteil-auflosen).
