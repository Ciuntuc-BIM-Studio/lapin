---
title: Gebäudehülle
order: 46.5
summary: Modellieren Sie den Baukörper einmalig geschossweise aus einem parametrischen Bauteil in drei Schritten (Form, Räume, Erscheinungsbild); teilen Sie ihn mit Linien auf, die ihre Referenzen behalten, benennen Sie Räume per Klick, legen Sie die Wände dazwischen fest und sehen Sie live, wie daraus Wände, Decken und Räume mit stets denselben IDs entstehen.
---

Die **Gebäudehülle** (*Anvelopă*) ist der Baukörper vor seinen Räumen: ein Umriss pro Geschoss, geschnitten aus einem parametrischen Bauteil auf der jeweiligen Schnitthöhe des Grundrisses. Sie verbleibt ausschließlich im Projekt und wird nie nach IFC exportiert; die daraus erzeugten Wände, Decken und Räume sind reguläre Elemente und werden wie gewohnt exportiert.

Der Bearbeitungsmodus umfasst drei Schritte: **Form** (den Baukörper geschossweise), **Räume** (Räume teilen, benennen und zusammenlegen sowie die Wände dazwischen) und **Erscheinungsbild** (Stil und Dach), wobei die Prüfungen darunter immer sichtbar bleiben; während Sie bearbeiten, baut sich das Haus live auf.

## Eine Gebäudehülle beginnen

**Architektur → Raum → Gebäudehülle** (<kbd>AV</kbd>). Beim ersten Aufruf erstellt Lapin eine Gebäudehülle über dem Projektraster (von der ersten bis zur letzten Achse in beiden Richtungen; 12 × 9 m, wenn kein Raster vorhanden ist) und öffnet sie im **Bearbeitungsmodus**.

Der Körper ist ein parametrisches Bauteil mit *Breite* und *Tiefe*, vom Erdgeschoss bis zur Oberkante des obersten Geschosses. Seine Höhe wird durch das Projekt bestimmt: Fügen Sie ein Geschoss hinzu oder machen Sie eines höher oder niedriger, und die Gebäudehülle folgt. Nichts wird kopiert.

## Bearbeitungsmodus

Der Bearbeitungsmodus funktioniert wie in Blender: Sie bearbeiten das abstrakte Modell (das Schema), und das Haus folgt ihm.

- Der Grundriss wird abgeblendet, und der Umriss der Gebäudehülle auf dem gewählten Geschoss wird darüber gezeichnet, mit dem Geschoss darunter als gestricheltem Geisterbild. Eine eigene Registerkarte, **Gebäudehülle**, erscheint im Menüband: die drei Schritte, *Auf darunter zurücksetzen*, *Erzeugtes Modell*, **Fertig** und **Abbrechen**.
- **Drei Schritte:** **Form** (der Baukörper geschossweise), **Räume** (die Geschosse in Räume teilen, sie benennen, die Wände dazwischen wählen) und **Erscheinungsbild** (Stil und Dach). Darunter werden immer die **Prüfungen** angezeigt.
- **Das Haus folgt live.** Kurz nach jeder Änderung wird das Haus aus dem Schema neu aufgebaut, mit denselben IDs. **Was die Gebäudehülle gebaut hat, ist ausgeblendet**, solange Sie bearbeiten; **Erzeugtes Modell → Erzeugtes abblenden** zeigt es abgeblendet hinter dem Schema und aktualisiert es bei jeder Änderung.
- **Fertig** (im Menüband oder in der Leiste über dem Grundriss, oder <kbd>Tab</kbd>, <kbd>Esc</kbd>) verlässt den Bearbeitungsmodus und speichert alle Änderungen als **einen einzigen Rückgängig-Schritt**. **Abbrechen** versetzt das Haus wieder in den vorherigen Zustand, mit denselben IDs. Im Bearbeitungsmodus gehen <kbd>Ctrl</kbd>+<kbd>Z</kbd> und <kbd>Ctrl</kbd>+<kbd>Y</kbd> schrittweise durch Ihre Änderungen zurück und vor.

## Form

**Eine Seite verschieben:** Ziehen Sie eine Seite des Umrisses. Sie fängt an den Achsen des Rasters, ansonsten im 10-cm-Raster. Oder klicken Sie die Seite an und geben Sie ein, wie weit sie verschoben werden soll (positiv ist nach außen). Die Verschiebung gilt nur für dieses Geschoss; halten Sie beim Ziehen <kbd>Shift</kbd> gedrückt oder klicken Sie auf *Und darüber*, um sie auch auf alle darüberliegenden Geschosse anzuwenden.

**Einen Teil einer Seite verschieben:** Klicken Sie mit gedrückter <kbd>Alt</kbd>-Taste auf eine Seite, wo sie geteilt werden soll (auf einer Achse, sonst im 10-cm-Raster), teilen Sie sie ein zweites Mal und ziehen Sie das Stück zwischen den beiden Punkten: Nur dieser Abschnitt verschiebt sich und bildet einen Rück- oder Vorsprung im Umriss. *Ganze Seite* kehrt zur ungeteilten Seite zurück.

![Die Südseite zweimal geteilt und ihr mittlerer Teil um 1,50 m eingerückt: ein Rücksprung im Erdgeschoss](shots/shell-step.webp)

**Wie darunter:** Ein Geschoss ohne eigene Änderungen übernimmt die des darunterliegenden Geschosses (ein Verknüpfungssymbol auf seinem Reiter). *Auf darunter zurücksetzen* stellt die Verknüpfung eines Geschosses wieder her. Wo ein Geschoss zurückspringt, wird das unten verbleibende Dach grün als **Terrasse** dargestellt; wo es über das Geschoss darunter hinausragt, rot als **Auskragung**.

**Geschoss darüber hinzufügen** (im Panel und in der Gruppe *Geschoss* der Registerkarte Gebäudehülle) legt ein neues Geschoss auf das oberste Geschoss der Gebäudehülle, gleich hoch wie dieses, und kopiert dessen Grundriss darauf: seinen Umriss wie darunter (weiterhin verknüpft: Eine darunter mit *Und darüber* verschobene Seite verschiebt ihn mit), seine Linien samt ihren Referenzen (auf eine Achse, einen Versatz, ein Vorhängeschloss), seine Räume als eigene Räume auf denselben Bereichen (dieselbe Funktion, derselbe Name und dieselbe Zielfläche; ihre IDs enden auf `_2`, `_3`…, entsprechend der Position des Geschosses), die dazwischen gewählten Wände sowie die **Treppe**, die weiter nach oben führt: Das Haus wird mit einer Treppe vom Geschoss darunter gebaut, die im kopierten Flur ankommt. Benennen Sie die neuen Räume nach Wunsch; eine auf einem Geschoss verschobene Linie bewegt sich nur dort. Doppelhöhen und Anforderungen werden nicht kopiert. Das Geschoss wird nach dem darunterliegenden benannt: *First floor* über *Ground floor*, *Second floor* über *First floor*, *Etaj 1* über *Parter*, *Etaj 3* über *Etaj 2*, *Level 4* über *Level 3*; ein Name ohne ein solches Muster erhält den Namen, den *Neues Geschoss darüber* im Projektbrowser vergibt (*Level N*). Im Schritt Räume werden die Räume des angezeigten Geschosses sowie jene aufgeführt, die noch keinem Bereich zugewiesen sind, sodass jeder Name einmal vorkommt. **Abbrechen** entfernt es samt allem Übrigen; **Fertig** behält es im selben Rückgängig-Schritt. *Oberstes Geschoss entfernen* löscht das in dieser Sitzung hinzugefügte Geschoss.

![Geschoss darüber hinzufügen: das Erdgeschoss auf ein neues Geschoss kopiert, mit Flur, Räumen und weiterführender Treppe](shots/shell-add-storey.webp)

**Exakte Abstände:** Eine ausgewählte Seite zeigt ihre **temporären Bemaßungen** zur nächstgelegenen Achse oder Linie auf beiden Seiten. Klicken Sie auf einen Wert und geben Sie den Abstand ein: Die Seite verschiebt sich exakt dorthin.

**Parameter:** Geben Sie eine neue *Breite* oder *Tiefe* ein; Ihre Änderungen folgen. **Körper bearbeiten…** öffnet den Körper im **Bauteile-Editor** von Studio (seine Skizze, Zwangsbedingungen, Schritte und Parameter). Ein in der Gebäudehülle gehaltener Körper wird zunächst ein Bauteil des Projekts (*Shell 1 body*), in einem Rückgängig-Schritt; *Bauteil fertigstellen* bringt Sie zur Gebäudehülle zurück, die neu aus dem Bauteil eingelesen wird.

![Der Körper der Gebäudehülle im Bauteile-Editor: seine Skizze vollständig bestimmt, seine Parameter](shots/shell-body-part.webp)

**In 3D** wird der Körper geschossweise durchscheinend dargestellt, die Linien der Räume als vertikale Ebenen und das Geschoss, das Sie bearbeiten, heller. Im Schritt *Form* sehen Sie zudem den **eigentlichen Körper vor dem Schnitt** in Graublau, mit der Schnittfläche jedes Geschosses in Rot auf Höhe seines Grundriss-Schnitts, wo der Umriss abgelesen wird; ein geneigtes Dach wird als Ganzes gezeichnet.

![Der Schritt Form in 3D: ein Satteldachkörper als Ganzes, darin die Geschossscheiben auf ihren Grundriss-Schnitthöhen](shots/shell-source-3d.webp)

Ziehen Sie eine Fassadenfläche in 3D: Sie verschiebt sich entlang ihrer Normalen nur im Bereich ihres Geschosses und fängt wie im Grundriss (<kbd>Shift</kbd> beim Loslassen: dieses Geschoss und alle darüber). Klicken Sie mit gedrückter <kbd>Alt</kbd>-Taste auf eine Fläche, um sie wie im Grundriss zu teilen, und ziehen Sie einen Teil für sich.

![Die Nordfassade des Erdgeschosses in 3D zweimal geteilt und ihr mittleres Stück allein herausgezogen](shots/shell-hand-3d.webp)

![Die Südfassade des Obergeschosses in 3D um 1,50 m herausgezogen: das Geschoss hervorgehoben, seine Auskragung im Panel gemeldet](shots/shell-3d.webp)

## Räume

Das Geschoss wird in **Räumen** dargestellt: farbige Flächen mit ihrem Namen, ihrer Fläche auf diesem Geschoss und ihrer Zielfläche mit ✓ oder ✗. Ein Bereich, der noch keinem Raum zugewiesen ist, wird rot schraffiert und mit *unbenannt* beschriftet.

- **Einen Raum teilen:** Zeichnen Sie eine Linie quer hindurch. Nahe einer Achse übernimmt die Linie die Achse; ansonsten liegt sie frei auf dem 10-cm-Modul. Ein Ende, das an einer anderen Linie aufhört, bildet ein **T**, sodass eine von Wand zu Wand gezogene Linie nur diesen Raum teilt. Ein Strich, der mehr als 15° von beiden Achsen abweicht, zeichnet eine **diagonale** Linie; eine geneigte Fassade ergibt polygonale Bereiche, die genauso funktionieren wie die übrigen.
- **Einen Bereich benennen:** Klicken Sie ihn an. Dort öffnet sich ein kleines Feld: seine **Funktion** (oder *Treppe*, *Außenbereich*), ein **Name** und eine **Zielfläche**; *Benennen* legt den Raum an. Auf einem benannten Bereich ändert dasselbe Feld den Raum, *Benennung aufheben* gibt ihn frei, und die Liste darunter weist den Bereich einem anderen Raum zu. Auf einem Obergeschoss öffnet *Doppelhöhe (Luftraum)* den Bereich zum darunterliegenden Raum (eine Deckenöffnung, darum ein Geländer).
- **Bereiche zusammenlegen:** Ziehen Sie von innen aus einem Bereich in einen anderen: Sie werden zu einem Raum ohne Wand dazwischen (zwei Bereiche ergeben ein L). Zwei zusammengelegte unbenannte Bereiche öffnen das Namensfeld für beide gemeinsam. Während Sie ziehen, zeigt Lapin an, was geschehen wird: Beide Bereiche leuchten mit **Bereiche zusammenlegen** auf, wenn der Zug innerhalb eines Bereichs begann und sich nun deutlich innerhalb eines anderen befindet (auch nahe einer Linie), und es wird eine Linie gezeichnet, wenn er auf einer Linie oder außerhalb des Umrisses begann.
- **Eine Linie verschieben:** Klicken Sie sie an, um sie auszuwählen, und ziehen Sie sie dann: Sie fängt an den Achsen, sonst im 10-cm-Raster (auf einer Achse behält sie die Achse und ändert ihren Versatz). <kbd>Alt</kbd> während des Ziehens löst sie; auf eine Achse abgelegt, wird sie daran gebunden. *Linie löschen* (im Panel oder im Grenzmenü) entfernt sie.
- **Exakte Abstände:** Eine ausgewählte Linie zeigt ihre **temporären Bemaßungen** wie in Revit: zur nächstgelegenen Achse, Linie oder Fassade auf beiden Seiten, automatisch für Sie gewählt. Klicken Sie auf einen Wert und geben Sie ihn ein: Die Linie verschiebt sich exakt dorthin, ohne Rundung. Das **Vorhängeschloss** an einer Bemaßung hält diesen Abstand dauerhaft fest: Die Linie folgt nun dieser Achse, Linie oder Fassade (*1,50 von der Flurlinie*, *0,90 von der Nordfassade*), sodass eine Verschiebung des Bezugs auch die Linie mitbewegt. Eine an einer Fassade gehaltene Linie folgt auf jedem Geschoss der jeweiligen Fassade des Geschosses, auch dort, wo ein Obergeschoss zurückspringt. Klicken Sie auf ein geschlossenes Vorhängeschloss, um die Linie an ihrer aktuellen Position freizugeben. Eine Schleife (zwei Linien, die einander folgen) wird abgelehnt und benannt. Löschen Sie eine Linie, der andere folgen, bleiben diese an ihrem Platz und werden fortan von dem Bezug aus gemessen, dem jene Linie folgte.

![Die Linie des Bads auf 1,37 zur Flurlinie gesetzt, mit geschlossenem Vorhängeschloss: sie folgt fortan der Flurlinie](shots/shell-dims.webp)

![Eine Linie von einer Linie bis zur Fassade gezogen: sie endet dort, ein T](shots/shell-split.webp)

![Das Namensfeld über einem Bereich: seine Funktion, Name und Zielfläche sowie die Räume, denen er zugewiesen werden kann](shots/shell-name-box.webp)

![Benannte und zusammengelegte Räume: das Wohnzimmer über zwei Bereiche, jeder Raum mit Ist- und Zielfläche, ein noch unbenannter Bereich schraffiert, die Anforderungen geprüft](shots/shell-rooms.webp)

**Die Wände zwischen Räumen.** Ein Klick auf die Linie zwischen zwei Räumen (oder zwischen einem Raum und außen) öffnet ein kleines Menü: **Wand**, **Offen (keine Wand)**, **Glas** (eine Vorhangfassade) und **Geländer**. Halten Sie <kbd>Shift</kbd> gedrückt, um die Wahl auf die gesamte Grenze zwischen den beiden Räumen anzuwenden. *Wand* ist die Wand, die Lapin automatisch bestimmt: eine Außenwand am Umriss, eine tragende Wand auf einer Achse, sonst eine Trennwand; *Wandart* im Menü legt sie selbst fest. Eine Grenze mit eigener Wahl wird in ihrem Stil mit einem Punkt in der Mitte gezeichnet.

![Das Grenzmenü im Obergeschoss: ein Abschnitt verglast, und mit Shift die gesamte Grenze zwischen zwei Räumen](shots/shell-roles.webp)

![Auf einem durch eine diagonale Linie geteilten Geschoss ist ein Teil davon verglast](shots/shell-roles-cut.webp)

![Eine geneigte Ostfassade, eine Linie quer über x und eine an ihr endende diagonale Linie: drei Bereiche](shots/shell-cut.webp)

![Das Ende einer diagonalen Linie auf der Achse bei x 6 abgelegt, dann ihr Körper um einen halben Meter verschoben](shots/shell-diagonal.webp)

![Gebaut: die geneigte Wand, die diagonale Trennwand und ein Raum pro Bereich](shots/shell-cut-built.webp)

Ein **Außenbereich** (eine Terrasse, eine Loggia) bleibt außerhalb des beheizten Umrisses; die Außenwände laufen um ihn herum. Das Panel führt das Raumprogramm auf: jeden Raum mit seiner Farbe und seiner Fläche auf diesem Geschoss im Vergleich zur Zielfläche.

**Erweitert.** Darunter sind die Linien **Messer** (vertikale Schnitte durch den Baukörper), und die Bereiche bestehen aus **Zellen**. *Zellen und Linien anzeigen* beschriftet jede Zelle mit ihrer ID (`2.A`: was ihre Südwestecke begrenzt, wie sie in `assign`-Zeilen von Notebooks benannt wird) und listet die Messer mit ihren Referenzen auf: eine Achse (`B`), eine Achse und ein Versatz (`B + 1.20`, sie folgt der Achse), ein Notebook-Wert (`B + hall_w`, *Alle ausführen* verschiebt sie) oder frei (`5.40`). Referenz, Versatz oder Position, Geschosse und Enden eines ausgewählten Messers lassen sich dort eintippen; ein durch ein Vorhängeschloss gehaltenes Messer lautet `k1 + 1.50` oder `N face − 0.90`. Eine durch ein Vorhängeschloss festgelegte Position bleibt exakt, nötigenfalls außerhalb des 10-cm-Moduls, und die Prüfungen führen sie als Information auf. *Die Rasterachsen schneiden jedes Geschoss* (die Achsen schneiden jedes Geschoss selbstständig), *Neue Messer auf jedem Geschoss* und *Einen Raum zum Programm hinzufügen* (ein Raum noch ohne Bereich) stehen dort ebenfalls zur Verfügung.

![Eine Linie mit Versatz zu Achse 2: das Maß zu ihrer Achse wird unter dem Grundriss angezeigt](shots/shell-knife-offset.webp)

![Zellen und Linien anzeigen: die IDs der Zellen und die Liste der Messer mit ihren Referenzen](shots/shell-knives.webp)

Sobald ein Raum Zellen hat, platziert der Aufbau seine Türen und Fenster nach Funktion, wie in der [Raumaufteilung](space-layout.md). Eine Treppe im Programm wird als Treppe gebaut.

## Prüfungen und Verbessern

Unter den Schritten immer sichtbar melden die **Prüfungen** nach jeder Änderung ✓ oder ✗: die Anforderungen in Sätzen formuliert (*Küche neben Wohnzimmer*), die Zielfläche jedes Raums (netto, innerhalb von 10 %), die Treppe an derselben Stelle auf jedem Geschoss, Lapins Richtwerte für Mindestmaße, wenn ein Raum sie unterschreitet, die noch unbenannten Bereiche des Geschosses sowie bei einem Dachgeschoss die Flächen nach lichter Höhe.

- **Anforderung hinzufügen…** wählt zwei Räume und deren Beziehung: neben, offen zu, getrennt von, hat Tür zu, über oder zeigt in eine Himmelsrichtung. Das × neben einer Anforderung entfernt sie. Unter **Erweitert** stehen die Anforderungen als Textzeilen wie in der [Raumaufteilung](space-layout.md#anforderungen) (`kitchen ~ living`, `bed1 facade S`, `bath over bath`, eine Breite, eine Fläche).
- **Verbessern** schlägt günstigere Lagen für frei gezogene Linien und Linien mit Versatz vor, ausgerichtet auf Zielflächen, Breiten und Proportionen der Räume (Linien auf einer Achse, auf einem Notebook-Wert sowie die Seiten des Umrisses bleiben unverändert). Die zu verschiebenden Linien werden aufgelistet und grün gestrichelt gezeichnet; *Übernehmen* behält sie, *Verwerfen* verwirft sie.

## Dachgeschosse, Dächer und Doppelhöhen

**Dachgeschoss.** Neigt sich die Oberseite des Baukörpers über einem Geschoss, wird die **lichte Höhe** jeder Zelle aus dem Körper ermittelt, und die Prüfungen zählen die Geschossfläche in drei Bereichen: ab 2,20 m, zwischen 1,80 und 2,20 m sowie unter 1,80 m. Dies sind Lapins Richtwerte, keine Norm: Geben Sie Ihre eigenen Grenzwerte daneben ein (der Pfeil stellt Lapins Werte wieder her). Die **Nettofläche** eines Raums lässt den niedrigen Bereich außen vor und zählt den mittleren voll mit (Lapins Richtregel; den Anteil jedes Bereichs legen Sie selbst von 0 bis 1 fest). Raumstempel, Bauteillisten und IFC-Mengen (`NetFloorArea`, die Bereiche in `Lapin_SpaceClearHeightQuantities`) übernehmen diesen Wert. In Python: `.attic_counts(low=0, reduced=0.5)`.

![Ein Dachgeschoss unter einem Satteldachkörper: die Flächen nach lichter Höhe und der westliche Bereich als Doppelhöhe geöffnet](shots/shell-attic.webp)

## Erscheinungsbild

**Dach.** *Erscheinungsbild* zeigt das Dach, das die geneigten Flächen des Baukörpers vorschlagen (Pult-, Sattel- oder Walmdach samt deren mittlerer Neigung); *Körperdach verwenden* übernimmt es in die Regeln der Gebäudehülle, und das Haus erhält es auf seinem obersten Geschoss.

![Das vom Körper vorgeschlagene Dach](shots/shell-roof.webp)

**Stil.** Die Stile sind **Karten**, jede mit einem aus ihren Regeln gezeichneten Bild: **Modern**, **Traditional** (verputzte Ziegel, Satteldach, weiße Rahmen), **Brick** (Verblendmauerwerk, Walmdach, dunkelbraune Rahmen) sowie die eigenen Stile des Projekts; *Lapins Standard* baut ohne Stil. Klicken Sie auf eine Karte, und das Haus wird darin aufgebaut. Unter der gewählten Karte stehen drei Felder: **Wanddicke** (die Außenwände; eine mehrschichtige Wand behält ihre Schichten, ihr Kern nimmt die Differenz auf), **Dach** (Flachdach mit Attika, Satteldach, Walmdach, keines) und **Rahmenfarbe** (Fenster und Außentüren). Eine Änderung speichert eine eigene Projektkopie des Stils, die Vorrang vor der von Lapin hat. Die mitgelieferten Werte von Lapin sind Richtwerte.

![Der Schritt Erscheinungsbild: die Stile als Karten, Traditional gewählt mit seinen drei Feldern](shots/shell-style-cards.webp)

**Erweitert → Stile bearbeiten…** zeigt und bearbeitet die vollständigen Regeln eines Stils: Wandtypen nach Rolle, Decke, Türen und Fenster nach Funktion, Treppe, Außenbereiche, Dach.

![Der Dialog Layout-Stile: der Name eines Stils und seine Regeln](shots/shell-styles.webp)

Die Regeln werden wie beim Aufbau in einem Notebook geschrieben (siehe [Python-Skripte](python.md)), zum Beispiel:

```json
{ "types": { "shell": 0.38, "partition": 0.10 }, "slab": 0.2, "roof": { "kind": "hipped", "pitch": 35 } }
```

Die eigenen Regeln der Gebäudehülle haben Vorrang vor ihrem Stil, Schlüssel für Schlüssel. Ein Raum kann in seiner Programmzeile einen eigenen Stil tragen (`living = room Living 25 style=glazed-south`).

**Modern**, Lapins eigener Stil (als *integriert* markiert), baut dieselben Räume als zeitgenössisches Wohnhaus: ein Flachdach hinter einer 0,60 m hohen Attika, 380 mm Wärmedämmziegel in hellem Putz, das Wohnzimmer geschosshoch verglast mit Panorama-Schiebefenstern nach Süden, hohe schmale Fenster in Schlafzimmern und Büros, die Außenwände einer Doppelhöhe aus Glas, Terrassen mit Glasgeländern, eine Eichen-Eingangstür unter einem flachen Vordach, anthrazitfarbene Rahmen. Um ihn anzupassen, speichern Sie ihn unter *Stile bearbeiten…* (die Projektkopie hat Vorrang) oder unter einem anderen Namen; im Notebook `casa.style("Modern")`. Größen und Anteile sind Richtwerte.

![Ein aus der Gebäudehülle im Stil Modern gebautes Haus: Flachdach hinter einer Attika, Wohnzimmer zum Garten verglast, verglaste Doppelhöhe, Glasgeländer auf der Terrasse](shots/shell-modern.webp)

## In einem Notebook

Eine **Layout-Zelle** eines Notebooks kann aus der Gebäudehülle bezogen werden. Ihre erste Zeile benennt sie, und die Zelle enthält nur das, was sie ergänzt: Räume, welche Zellen sie einnehmen, Anforderungen und Rollen. Die Messer bleiben bei der Gebäudehülle.

```
shell: Shell 1
living  = room Living 50 "Living room"
kitchen = room Kitchen 25
assign L1 living: 1.A, 1.B
assign L1 kitchen: 2.A
need kitchen ~ living
```

`assign` nennt ein Geschoss (seinen Namen, oder `L1`, `L2`… vom untersten Geschoss der Gebäudehülle aus gezählt), einen Raum und seine Zellen. Die Zelle wird schreibgeschützt dargestellt; *Gebäudehülle bearbeiten* daneben öffnet den Bearbeitungsmodus der Gebäudehülle. Ein Messer auf einem Notebook-Wert (`hall_w`) übernimmt beim Ausführen (*Alle ausführen*) die Zahl aus dem Notebook. Das Ausführen der Zelle schreibt ihre Räume und Anforderungen in die Gebäudehülle und baut die Gebäudehülle mit denselben IDs auf: Die Gebäudehülle ist das Bindeglied zwischen Projekt und Notebook.

![Eine aus der Gebäudehülle bezogene Layout-Zelle im Notebook, ihre Räume durch assign-Zeilen zugewiesen](shots/shell-notebook.webp)

Im Code liefert `style("Brick house", roof={"pitch": 30})` einen Projektstil mit lokaler Änderung, und `lapin.styles.save(name, rules)` speichert einen Stil.

Die Referenzen und Bemaßungen der Linien gibt es auch in Python: `body.knife("x", ref="k1", offset=1.5)` (1,50 von einer anderen Linie), `body.knife("y", ref="face:N", offset=-0.9)` (0,90 innerhalb der Nordfassade jedes Geschosses), `body.dims("k2", "Ground floor")` (die temporären Bemaßungen als Daten), `body.set_dim("k2", to="k1", value=1.37)`, `body.lock("k2", to="k1")` und `body.unlock("k2")`.

**Dem Skript beim Bauen zusehen.** In einem Python-Notebook öffnet `body.show("knives")` (oder `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) die Gebäudehülle im Fenster so, wie der Bearbeitungsmodus sie zeigt, genau bei diesem Schritt und Geschoss, und verfolgt sie weiter: Jede Änderung der nächsten Zellen wird selbsttätig im Grundriss, in 3D und im Panel gezeichnet. Die alten Schrittnamen öffnen die neuen Schritte: `body` öffnet Form, `knives` öffnet Räume mit eingeblendeten Zellen und Linien, `rooms` und `roles` öffnen Räume, `style` und `roof` öffnen Erscheinungsbild. Das Panel zeigt *Dem Skript folgend*; <kbd>Esc</kbd> oder **Fertig** beendet die Ansicht, ohne etwas anzuwenden. Wenn Sie die Gebäudehülle während des Verfolgens selbst ändern, bleiben Ihre Änderungen erhalten und das Verfolgen stoppt, bis Sie Fertig oder Abbrechen drücken.

![Die Gebäudehülle beim Verfolgen eines schneidenden Skripts: das vom Skript gesetzte Messer wird selbsttätig gezeichnet](shots/shell-show.webp)

![Der Schritt Form in 3D: die Geschossscheiben des Körpers auf ihrer jeweiligen Grundriss-Schnitthöhe, die Messer auf jedem Geschoss](shots/shell-show-3d.webp)

## Das gebaute Haus

Die Gebäudehülle baut Wände auf ihren Umrissen und ihren Messern (auf einer Achse eine tragende Wand, sonst eine Trennwand), eine Decke auf jedem Geschoss und einen Raum pro Zelle, über denselben Aufbau wie die [Raumaufteilung](space-layout.md). Beim erneuten Aufbau behält jedes Element seine ID; hat sich nichts geändert, wird nichts neu gebaut.

![Gebaut: Wände auf dem Umriss und den Messern, ein Raum pro Zelle](shots/shell-built.webp)

**Eine Gruppe, geändert über die Gebäudehülle.** Alles, was die Gebäudehülle baut (Wände, Decken, Räume, Türen, Fenster, Treppen, Dächer, Boden und Geländer einer Terrasse), bildet eine einzige Gruppe, benannt nach der Gebäudehülle, dieselbe Gruppe bei jedem Aufbau. Ein Klick auf irgendeines dieser Elemente wählt die Gruppe aus; **doppelklicken** Sie darauf (oder wählen Sie es aus und drücken <kbd>Tab</kbd>, oder rufen Sie das Werkzeug erneut auf), um in den Bearbeitungsmodus zurückzukehren. Seine Elemente werden nur über die Gebäudehülle geändert: Verschieben, Umbenennen, Umtypisieren oder Löschen eines Elements wird mit einer Meldung abgelehnt, die sagt, wohin Sie wechseln müssen (Haus doppelklicken oder Auflösen). Rechtsklick → **Gruppe bearbeiten** erlaubt weiterhin, sie einzeln anzuklicken, um ihre Eigenschaften zu lesen; jedes weiß, wofür es gebaut wurde: eine Wand ihr Messer oder ihre Seite, ein Raum seine Zellen. Eine Kopie eines dieser Elemente ist ein gewöhnliches Element von Ihnen.

**Auflösen.** Rechtsklick → **Auflösen** (oder *Auflösen* in den Eigenschaften der Gruppe) macht ihre Elemente nach Rückfrage in einem Rückgängig-Schritt zu gewöhnlichen Lapin-Elementen ohne Bindung an die Gebäudehülle. Die Gebäudehülle bleibt ungebaut im Projekt: Ein erneuter Aufbau erzeugt neue Elemente in einer neuen Gruppe; verschieben oder löschen Sie also zuerst die aufgelösten Elemente (sie stünden dort, wo die neuen hinkommen). Das Löschen der Gebäudehülle lässt ihre Elemente auf dieselbe Weise als gewöhnliche Elemente zurück. Der IFC-Export schreibt die Elemente der Gebäudehülle immer als gewöhnliche Elemente: ohne Gruppe und ohne Spuren der Gebäudehülle.

![Die Gruppe der Gebäudehülle ausgewählt: Gebäudehülle bearbeiten, Gruppe bearbeiten und Auflösen in ihren Eigenschaften](shots/shell-group.webp)

**Ältere Projekte.** Eine Gebäudehülle, die vor dieser Regel gebaut wurde, kann von Hand verschobene Wände enthalten. Wenn Sie ihren Bearbeitungsmodus zum ersten Mal öffnen, werden sie so übernommen, wie sie stehen: Ein Messer wandert exakt dorthin, wo seine Wand steht, eine Seite wird an ihre Wand geschoben, und eine von einer Achse verschobene Wand oder alles andere von Hand Geänderte bleibt erhalten. Es wird nichts abgefragt, und das Haus baut sich genauso auf.

## Was es noch nicht gibt

- Verbessern (Anpassen) in einer aus einer Gebäudehülle bezogenen Layout-Zelle wird abgelehnt: Verwenden Sie Verbessern im Bearbeitungsmodus der Gebäudehülle oder `.adjust()`.
- Das Grenzmenü steht nur im Grundriss zur Verfügung; in 3D werden die Grenzen zwar gezeichnet, lassen sich aber nicht anklicken.
- In 3D verschiebt sich eine Fläche nur im Bereich ihres eigenen Geschosses (oder mit <kbd>Shift</kbd> dieses Geschoss und die darüber); Flächen mehrerer Geschosse werden nicht gemeinsam gezogen.

In Python liest `lapin.shell.get("Shell 1")` die Umrisse, Messer und Zellen je Geschoss; `.knife("x", axis="B", offset=1.2)` fügt ein Messer hinzu, `.inputs(hall_w=1.5)` übergibt die Notebook-Werte, `.room("living", "Living", 28)` und `.assign("Ground floor", ["1.A", "1.B"], "living")` weisen Zellen einem Raum zu, `.needs("kitchen ~ living")` legt die Anforderungen fest, `.build()` baut es auf, und `lapin.layout_from_shell("Shell 1")` gibt den Text der Raumaufteilung zurück, aus dem die Gebäudehülle baut; siehe [Python-Skripte](python.md).
