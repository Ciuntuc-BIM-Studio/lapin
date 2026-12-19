---
title: Unterdecken
order: 41
summary: Hängen Sie eine Unterdecke in einem Raum ab, wählen Sie ein Raster mit Deckenplatten oder durchlaufende Gipskartonplatten, setzen Sie Leuchtenpaneele und Luftauslässe in die Felder und zählen Sie sie.
---

Eine Unterdecke hängt unter der darüberliegenden Decke auf einer von Ihnen festgelegten Höhe. Sie wird über einen Umriss oder über einen Raum gezeichnet, und ihr **Typ** bestimmt ihren Aufbau: in ein sichtbares Raster eingelegte Platten oder eine durchlaufende Gipskartonplatte. Leuchtenpaneele und Luftauslässe sitzen in den Feldern des Rasters, und die Mengen zählen sie mit.

## Eine Decke zeichnen

Die Werkzeuge stehen unter **Innenausbau → Unterdecke**:

- **Unterdecke** (<kbd>CG</kbd>) zeichnet eine Unterdecke über einen Umriss: Klicken Sie ihre Ecken an und dann wieder auf die erste, oder drücken Sie <kbd>Enter</kbd>.
- **Unterdecke im Raum** füllt den angeklickten Raum und folgt seinem aktuellen Umriss zwischen den Wandflächen: Eine Raumtrennlinie begrenzt sie wie eine Wand, sodass eine Unterdecke, die in einem von zwei durch eine Linie getrennten Räumen angeklickt wird, nur diesen einen Raum bedeckt. Dort muss ein Raum vorhanden sein ([Räume und Raumfarben](rooms.md)); gibt es keinen, weist Lapin darauf hin.

Solange eines der beiden Werkzeuge aktiv ist, zeigt das Eigenschaftenfenster unter **Neues Element** den zu verlegenden Deckentyp zur Wahl vor dem Klick. Die Unterdecke wird auf der aktiven Ebene platziert und hängt so, wie ihr Typ es vorgibt: standardmäßig knapp unter der darüberliegenden Decke (um die **Hohlraumtiefe** ihres Typs darunter), oder 2700 mm über der Ebene, wenn darüber keine Decke liegt. Wählen Sie die Unterdecke aus, zeigen ihre Eigenschaften ihren **Deckentyp** und ihre **Höhe** über der Ebene; beides lässt sich dort ändern, und die Griffe an ihren Ecken formen den Umriss um.

**Gemessen ab.** Eine in einem Raum platzierte Unterdecke kann statt ab der Ebene ab dem fertigen Fußboden des Raums gemessen werden: **der fertige Fußboden des Raums** in ihren Eigenschaften. Ihre Höhe gilt dann über dem Fußboden des Raums, genau wie die **Höhe** der Wandbekleidungen eines Raums; ist ein Raum durch seinen **Basisversatz** angehoben, messen beide ab demselben Fußboden.

Ein Raum kann seine Unterdecke als Raumdecke übernehmen (seine lichte Raumhöhe, sein Volumen, die Wandbekleidungen bis zur Unterdecke): Stellen Sie in den Eigenschaften des Raums **Decke** auf **die Unterdecke** ([Räume und Raumfarben](rooms.md#a-rooms-properties)).


**Das Raster verschieben oder drehen.** Das Raster beginnt standardmäßig ein halbes Feld von der Mitte des Umrisses entfernt, damit die angeschnittenen Platten an den Rändern gleichmäßig herauskommen. Um es anders zu legen, ohne den Umriss zu berühren, wählen Sie die Unterdecke aus: Im Grundriss sitzt ein Griff auf dem Ursprung des Rasters (einer Ecke seiner Felder) und ein weiterer ein Feld entlang des Rasters. Ziehen Sie den ersten, bewegt sich das Raster mit; ziehen Sie den zweiten um den ersten herum, dreht sich das Raster um ihn. Seine Eigenschaften enthalten dasselbe als Zahlen: **Rasterursprung X**, **Rasterursprung Y** und **Rasterdrehung** (Grad, zusätzlich zur Drehung des Typs); **Raster zentrieren** setzt den Ursprung auf den Standard zurück, und **Raster wie vom Typ gedreht** nimmt die eigene Drehung heraus. Jede Änderung ist ein Rückgängig-Schritt, und Leuchtenpaneele sowie Luftauslässe bleiben in ihren Feldern.

![Das Raster einer Unterdecke über den Griff seines Ursprungs verschoben, der Umriss unverändert](shots/ceiling-grid-origin.webp)

Eine Unterdecke folgt nichts mehr, sobald sie gezeichnet ist: Verschieben Sie eine Wand, verschieben Sie auch die Ecken der Unterdecke.

## Deckentypen

**Innenausbau → Deckentypen** (oder **Deckentypen…** in den Eigenschaften einer Unterdecke) listet links die Typen des Projekts samt der Anzahl der Unterdecken, die den jeweiligen Typ verwenden. Wählen Sie einen zum Bearbeiten aus, oder beginnen Sie mit **Neue Rasterdecke** oder **Neue Gipskartondecke**. **Typ speichern** ändert alle Unterdecken dieses Typs auf einmal; **Damit platzieren** lässt die Werkzeuge ab sofort diesen Typ verlegen. Ein Projekt erhält seinen ersten Typ, eine Rasterdecke, sobald Sie die erste Unterdecke zeichnen.

![Der Dialog Deckentypen: Platte, Raster und Abhänger einer Rasterdecke](shots/ceilings-types.webp)

Das **System** legt fest, was gebaut wird:

- **Platten in sichtbarem Raster.** Der Standard, **Rasterdecke 600×600**: Einlegeplatten in einem T-Profil-Raster.
  - **Plattenbreite** und **Plattenlänge** (600 × 600), **Dicke** (15 mm), **Material** und **Farbe** der Platte.
  - **Raster**: **Ansichtsbreite** (24 mm) und **Höhe** (38 mm) der T-Profile, eine **Drehung (°)** des gesamten Rasters, **Rastermaterial** und **Rasterfarbe**. Die T-Profile laufen in beiden Richtungen auf jeder Feldlinie, mit einem Randwinkel entlang des Deckenrandes.
  - **Abhänger bis zur Rohdecke**, im **Abhängerabstand** (1200 mm): Stangen von den T-Profilen bis zur Oberkante des Geschosses.
- **Gipskarton, durchlaufend.** Der Standard, **Gipskartondecke**, ist eine einzelne Platte im Umriss der Unterdecke, 12,5 mm dick, ohne Raster und ohne Abhänger. Ihre Modulbreite und -länge bilden dennoch die Felder, die die Einbauten nutzen.
  - Ihre **Dicke** reicht bis 1000 mm (zuvor war bei 100 mm Schluss), sodass eine dicke Platte oder eine starke Dämmung in eine Unterdecke passt.
  - **Schichten** gibt ihr einen Schichtenaufbau statt einer einzelnen Platte: etwa eine Dämmung über dem Gipskarton. Die Schichten werden von oben nach unten aufgeführt, die letzte bildet die Unterseite der Unterdecke, jeweils mit **Material**, **Dicke**, **Kern** (die tragende Schicht der Unterdecke, standardmäßig die Platte) und **Kategorie**; **Schicht** fügt oben eine hinzu, die Pfeile verschieben eine Schicht und der Papierkorb entfernt sie. Die **Gesamtdicke** ist die Dicke der Unterdecke, bis zu 1000 mm. Jede Schicht ist in 3D ein eigener Körper, wird in Schnitten gemäß ihrem Material geschnitten und schraffiert und in Bauteillisten und Mengen einzeln gemessen (Fläche und Volumen); IFC überträgt den Schichtenaufbau des Typs und die Verwendung jeder Unterdecke. Entfernen Sie den Haken bei **Schichten**, um zu einer einzelnen Platte zurückzukehren.

**Platziert** legt fest, wo eine neue Unterdecke dieses Typs beim Platzieren hängt: **Unter der Decke darüber**, mit ihrer Oberseite um eine **Hohlraumtiefe** unter der Deckenunterseite (0: direkt darunter), sonst auf **Höhe ohne Decke darüber** (2700) über der Ebene; oder **Über dem Fertigfußboden**, auf ihrer **Höhe über dem Fertigfußboden**, gemessen ab dem Fußboden des Raums, in dem sie platziert wird. Einmal platziert behält eine Unterdecke ihre Höhe: Ändern Sie sie in ihren Eigenschaften.

**In den Feldern** wählt die Farben der Leuchtenpaneele und der Luftauslässe.

Das Raster ist auf die Unterdecke zentriert, sodass die angeschnittenen Platten an beiden Rändern gleich breit ausfallen. Drehen Sie das Raster über seine **Drehung (°)**, drehen sich die Felder um die Mitte der Unterdecke.

## Leuchtenpaneele und Luftauslässe

**Leuchtenpanel** und **Luftauslass**, neben den Deckenwerkzeugen, setzen jeweils ein Element in das angeklickte Feld. Ein Einbau belegt ein ganzes Feld: Die Platte dort weicht, ein Leuchtenpanel füllt das Feld aus und ein Auslass ist eine Platte mit quadratischem Stutzen. Ein vom Rand der Unterdecke angeschnittenes Feld nimmt keinen Einbau auf (Lapin weist darauf hin). Klicken Sie mit dem anderen Werkzeug auf ein Feld, das bereits einen Einbau hat, tauscht das ihn aus.

Um eine Unterdecke in einem Zug zu bestücken, wählen Sie sie aus und stellen in ihren Eigenschaften unter **Anordnung** **Jedes** *n*-**te Feld** ein und drücken **Leuchtenpaneele** oder **Luftauslässe**. Jeder Befehl setzt einen Einbau seiner Art in jedes *n*-te ganze Feld in beiden Richtungen und ersetzt die zuvor gelegten dieser Art. Die Leuchtenpaneele beginnen ein Feld von der Ecke entfernt und die Auslässe an der Ecke, sodass sie bei demselben *n* in unterschiedliche Felder fallen. **Leeren** entfernt alle Einbauten.

Das Eigenschaftenfenster zählt die Leuchtenpaneele und die Luftauslässe.

![Die Eigenschaften einer Unterdecke: ihr Typ, ihre Höhe und ihre Einbauten](shots/ceiling-properties.webp)

![Rasterdecken mit Leuchtenpaneelen und Luftauslässen in 3D](shots/ceilings-3d.webp)

Von unten in 3D gesehen: eine 600 × 1200-Rasterdecke mit einem Leuchtenpanel und einem Auslass in jedem dritten Feld sowie eine Gipskartondecke mit Leuchtenpaneelen im Nachbarraum:

![Eine Rasterdecke von unten gesehen, mit Leuchtenpaneelen und Auslässen](shots/ceilings-grid-3d.webp)

## In Grundrissen

Im Grundriss wird eine Unterdecke als Umriss dessen gezeichnet, was über der Schnittebene liegt, genau wie andere überkopf liegende Elemente, sofern der Stil der Ansicht Überkopf-Elemente zeigt (**Ansicht → Ansichtseinstellungen**). Um die Unterdecken von unten zu sehen, stellen Sie die **Blickrichtung** des Grundrisses in **Ansicht → Ansichtseinstellungen** auf **nach oben (Deckenspiegel)**: ein Deckenspiegel. Siehe [Ansichten](views.md).

**Eine Unterdecke im Grundriss auswählen.** In einem Deckenspiegel wählt ein Klick irgendwo innerhalb des Umrisses einer Unterdecke die Unterdecke aus, nicht nur ihren Rand: Was darüber geschnitten oder gezeichnet ist (eine Wand, eine Stütze, das Symbol eines Leuchtenpanels), hat Vorrang, und die Fläche eines Raums oder die Bodenplatte darunter kommt nach der Unterdecke. In einem normalen Grundriss ist die Fläche der Unterdecke das Letzte, was ein Klick greift, sodass ein Klick in einen Raum den Raum auswählt; um dort die Unterdecke zu greifen, drücken Sie <kbd>Tab</kbd> mit dem Zeiger darüber (es hebt das nächste Element unter dem Zeiger hervor, <kbd>Shift</kbd> <kbd>Tab</kbd> das vorherige, und ein Klick wählt das hervorgehobene Element aus: siehe [Oberfläche](interface.md)).

![Die Unterdecken in einem Deckenspiegel](shots/ceilings-plan.webp)

## Mengen und IFC

Wählen Sie eine Unterdecke aus, listet ihr Bereich **Mengen**:

- die **Brutto-** und **Nettofläche** (des Umrisses) sowie die Dicke als Bekleidungsmengen von IFC;
- den **Umfang**;
- die **ganzen Platten** (die ganzen Felder einer Rasterdecke abzüglich der von einem Einbau belegten; angeschnittene Platten werden nicht gezählt);
- die **Leuchtenpaneele** und die **Luftauslässe**.

**Bauausführung → Mengenermittlung** summiert die Unterdecken nach Typ, und die Kostenschätzung ordnet sie unter Ausbau ein ([Bauteillisten](schedules.md), [Kosten](cost.md)).

In IFC ist eine Unterdecke ein **IfcCovering** mit vordefiniertem Typ **CEILING** eines **IfcCoveringType** (ihr Deckentyp), wobei Platten, Raster, Abhänger, Leuchtenpaneele und Auslässe die Geometrie der Bekleidung bilden. Die Einbauten sind keine eigenen IFC-Elemente.

Die **Deckenbekleidung** eines Raums ([Räume und Raumfarben](rooms.md)) ist etwas anderes: Schichten, die unter die Rohdecke gelegt sind. Eine Unterdecke ist für ein abgehängtes System mit Einbauten gedacht; verwenden Sie die Deckenbekleidung, wenn nur eine Beschichtung oder Putzlage vorhanden ist.
