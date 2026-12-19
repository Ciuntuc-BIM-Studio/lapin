---
title: Familien
order: 86
summary: Familien heißen jetzt Bauteile — eigene Objekte mit Parametern, etwa ein Tisch, ein Schrank, eine Bank — verwaltet unter Studio → Bauteile…, platziert wie jedes Element und exportiert als die von Ihnen gewählte IFC-Klasse.
---

## Familien sind jetzt Bauteile

Was früher eine **Familie** war, ist jetzt ein **Bauteil**. Ein Projekt, das mit Familien gespeichert wurde, öffnet sie als Bauteile mit denselben Namen, Werten und IDs, und die daraus platzierten Objekte bleiben dort, wo sie waren. Jede Ecke, die aus einer Formel der Parameter bestand, ist nun eine eigene Skizze des Bauteils mit ihren Maßen als Zwangsbedingungen, sodass ein Bauteil direkt im **Bauteil-Editor** bearbeitet wird: Wählen Sie ein Objekt davon aus und drücken Sie **Tab** (siehe die Seite [Bauteile](studio-parts.md)). Ältere **`.lapinfamily`**-Dateien werden weiterhin eingelesen und als Bauteile importiert.

Ein Bauteil ist ein Objekt, das Sie einmal definieren und so oft platzieren, wie Sie es brauchen. Es besitzt **Parameter** (eine Breite, eine Höhe, ein Ja/Nein für einen Einlegeboden) und **Körper** – jeweils eine geschlossene Skizze, auf eine Tiefe extrudiert – und es kann außerdem **Elemente** wie Wände oder Möbel enthalten (siehe Bauteile). Jedes platzierte Objekt behält seine eigenen Werte und folgt dem Bauteil, wenn Sie es ändern. Ein Bauteil gehört zum Projekt; um es in anderen Projekten zu verwenden, bewahren Sie es in einer Bibliothek auf (unten).

## Studio → Bauteile…

**Studio → Bauteile…** öffnet den [Platzierkatalog](interface.md#the-place-catalogue) bei den Bauteilen, um eines zu platzieren; seine Schaltfläche **Bauteile…** öffnet die Verwaltung: die Bauteile des Projekts, jeweils mit der Anzahl der Objekte, die es verwenden.

![Der Dialog Bauteile: die Bauteile des Projekts und für das ausgewählte der Name, die Klasse und die Schaltflächen](shots/parts-dialog.webp)

- **Neu** beginnt mit einem Quader mit den Parametern W, H und D, bereit zur Bearbeitung.
- **Name**: Geben Sie einen neuen Namen ein und drücken Sie Enter. **IFC-Klasse** bestimmt, als was das Objekt exportiert wird: Building element proxy (Vorgabe), Furnishing element, Column (Stütze), Beam (Träger), Member (Stab), Plate (Platte), Slab (Decke/Platte), Wall (Wand), Flow terminal und weitere. Der Rest der Definition bleibt erhalten.
- **Im Bauteil-Editor öffnen** schließt den Dialog, wechselt in 3D und öffnet das Bauteil im Bauteileditor, wo seine Skizzen, Körper, Schritte, Parameter und Elemente bearbeitet werden. Hat das Bauteil noch kein Objekt, wird es an einem temporären Objekt bearbeitet, das beim Schließen des Editors verschwindet; im Modell bleibt nichts zurück.
- **Auf dem Grundriss platzieren**, **Exportieren…**, **Auf diesem Computer behalten** und **Löschen** stehen darunter; das Löschen wird verweigert, solange Objekte des Bauteils im Projekt stehen.
- **Importieren…** liest eine `.lapinpart`- oder eine ältere `.lapinfamily`-Datei über die Importvorschau ein.

Die Parameter, die Körper und ihre Formeln werden hier nicht mehr in einer Tabelle bearbeitet: Sie sind der Browser und die Parameter des Bauteileditors (siehe Bauteile). Eine Zelle ist weiterhin eine Zahl oder eine Formel der Parameter wie `W - 0.04`, `H / 2` oder `2 * T`, und die Bedingung **Erzeugt, wenn** eines Körpers schaltet ihn weiterhin aus (`HasShelf` oder ein Vergleich wie `W > 1.2`).

## Objekte platzieren

**Studio → Bauteil** platziert ein Objekt: Wählen Sie das Bauteil in der Leiste und klicken Sie in den Grundriss. **R** dreht es um ein Viertel, **M** spiegelt es, und die Schaltflächen der Leiste tun dasselbe. Ein Vorschaugeist des Objekts, als Linien gezeichnet, folgt dem Cursor im Grundriss – gedreht und gespiegelt wie in der Leiste eingestellt und so breit, wie die Werte in der Leiste es festlegen. Die Leiste hat außerdem ein Feld je Parameter: Geben Sie einen Wert für das nächste Objekt ein oder lassen Sie es leer für den eigenen Wert des Bauteils. **Bearbeiten…** öffnet das Bauteil in der Verwaltung. **Auf dem Grundriss platzieren** in der Verwaltung startet dasselbe Werkzeug.

![Der Vorschaugeist des Tischs am Cursor, um ein Viertel gedreht](shots/part-place-ghost.webp)

![Die Leiste des Bauteil-Werkzeugs: das Bauteil, seine Drehung, Spiegelung und Werte](shots/part-place-bar.webp)

Ein Objekt wird wie jedes Element verschoben, gedreht, gespiegelt, kopiert und gelöscht. Es wird auf dem Geschoss gespeichert, auf dem Sie es platziert haben. Die alten Werkzeugnamen (**Family**, **Familien…**) funktionieren weiterhin in Tastenkürzeln, Schnellwerkzeugen und gespeicherten Oberflächen.

## Die Eigenschaften eines Objekts

Wählen Sie ein Objekt aus, um in den Eigenschaften den Abschnitt **Bauteil** zu sehen. Er zeigt das Bauteil und seine IFC-Klasse, und **Bauteile…** öffnet die Verwaltung direkt darauf; die Schaltfläche **Bauteil-Editor** darunter (oder **Tab**) öffnet den Editor. Darunter listet der Abschnitt **Parameter** nur die Parameter auf, die das Bauteil **veröffentlicht**: Ein Exemplarparameter ist ein Feld für dieses Objekt (ein leeres Feld nutzt den Wert des Bauteils; geben Sie einen Wert ein, um diesem Objekt einen eigenen zu geben, oder leeren Sie es, um zurückzukehren), ein Typparameter ist schreibgeschützt, ein abgeleiteter Parameter zeigt seine Formel. Sind mehrere Objekte eines Bauteils ausgewählt, wird ein Wert für alle gesetzt. Ein Bauteil mit Größen hat dort und in der Leiste beim Platzieren ein Auswahlfeld **Größe**. Siehe [Bauteile](studio-parts.md) zum Einrichten der Parameter. Darunter stehen **Drehung**, **Höhe über dem Geschoss** und **Gespiegelt** als eigene Felder des Objekts.

![Die Eigenschaften eines Objekts: seine eigene Breite, der Einlegeboden ausgeschaltet, die Werte des Bauteils in Grau](shots/part-properties.webp)

![Die Tisch-Objekte in 3D, im Haus aufgestellt](shots/part-3d.webp)

Ein Bauteil kann nicht gelöscht werden, solange Objekte davon im Projekt stehen: Löschen Sie zuerst die Objekte.

## Bauteil aus Skizze erstellen

Zeichnen Sie mit den Zeichenwerkzeugen geschlossene Umrisse in einem Grundriss, einem Schnitt oder einer Ansicht (geschlossene Polylinien, Rechtecke und Kreise), wählen Sie sie aus und wählen Sie **Bauteil aus Skizze erstellen…** in der Gruppe **Bauteil** der Registerkarte Zeichnen oder per Rechtsklick. Der Dialog fragt nach dem **Namen**, der **Tiefe** und der **IFC-Klasse**. Umrisse aus einem Grundriss liegen flach, die aus einem Schnitt oder einer Ansicht stehen aufrecht. Mit aktiviertem **Breite, Höhe und Tiefe als Parameter** erhält das Bauteil die Parameter `W`, `H` und `D`, und die rechte sowie obere Ecke des Umrisses folgen `W` und `H`, sodass es sich strecken lässt. Die Zeichnung bleibt, wo sie war. Das neue Bauteil ist in der Verwaltung ausgewählt; **Im Bauteil-Editor öffnen** öffnet seine Skizze, die aus Ihrem Umriss erzeugt und mit Zwangsbedingungen versehen wurde.

![Bauteil aus Skizze erstellen: Name, Tiefe und IFC-Klasse](shots/part-from-sketch.webp)

![Das neue Bauteil im Bearbeitungsmodus: seine Skizze gehört zum Bauteil](shots/part-from-sketch-tree.webp)

## Dateien und Bibliotheken

Ein Bauteil wird als **`.lapinpart`**-Datei exportiert (**Exportieren…**) und mit **Importieren…** wieder eingelesen; eine `.lapinfamily`-Datei aus einer älteren Version wird ebenfalls eingelesen. **Auf diesem Computer behalten** bewahrt eine Kopie auf, die die **Bibliothek** in jedem Projekt anbietet (**In Bibliothek speichern** im Bauteileditor tut dasselbe). In der Desktop-App listet **Firmenordner** im Dialog die Bauteile in den Ordnern Ihres Büros auf; ein Klick fügt eines zum Projekt hinzu, und **In Firmenordner speichern…** schreibt das gewählte Bauteil in einen beschreibbaren Ordner. Siehe *Firmenordner in den Bibliotheksdialogen* auf der Seite Benutzeroberfläche.
