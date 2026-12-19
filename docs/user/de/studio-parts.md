---
title: Bauteile
order: 87
summary: Der Bauteile-Editor erstellt ein Bauteil aus Skizzen und Körpern, die von benannten Parametern und Formeln gesteuert werden; jedes platzierte Objekt des Bauteils folgt, und die Bibliothek bewahrt die Bauteile zur Wiederverwendung auf.
---

<!-- video studio-parts -->

## Was ein Bauteil ist

Ein **Bauteil** ist ein Studio-Objekt mit einer Definition dahinter: Skizzen, die daraus erzeugten Körper, die darauf angewendeten Schritte (Verrundungen, Schalen…) und **Parameter**, die all das steuern. Ein Bauteil wird so oft wie nötig platziert, und jedes Objekt behält seine eigenen Parameterwerte. Revit nennt es eine Familie und Inventor ein Bauteil mit iParts; hier ist es ein einziges Konzept, bearbeitet im **Bauteile-Editor**.

**Familien sind Bauteile.** Ein mit Familien gespeichertes Projekt öffnet dieselben Objekte als Bauteile, mit denselben Namen, Werten und IDs. **Studio → Bauteile…** verwaltet sie (die Seite Familien beschreibt dies).

## Schritt für Schritt ein Bauteil erstellen

Eine Platte mit einem Langloch und einem Loch, deren Langlochlänge ein Parameter ist.

1. **Start.** Öffnen Sie im Projektbrowser **Bibliothek**, wählen Sie **Bauteile** und drücken Sie **Neues Bauteil**. Der Bauteile-Editor öffnet das neue Bauteil. Das Bauteil beginnt als Quader mit den Parametern **W** (Breite), **D** (Tiefe) und **H** (Höhe); der Quader ist sein Steuerkörper, eine blaue Referenz, aus der sich Paneele erzeugen lassen (siehe [Paneele aus einem Steuerkörper](#paneele-aus-einem-steuerkörper)). In Ihrem Modell wird nichts platziert: Das Bauteil wird an einem temporären Objekt bearbeitet, das verschwindet, sobald Sie fertig sind.

   ![Der Bauteile-Editor an einem neuen Bauteil: der Browser links, Parameter rechts, die Werkzeuge über der Ansicht](shots/parts-editor-empty.webp)

2. **Skizze.** Drücken Sie **Skizze** in der Leiste, wählen Sie eine Ebene (und nach Wunsch, wie weit die Skizze davon absteht) und drücken Sie **+ Skizze**. Die Kamera dreht sich senkrecht zur Ebene. Zeichnen Sie mit den Zeichenwerkzeugen in der Leiste: ein **Rechteck** und darin einen **Kreis**.

3. **Eine Bemaßung benennen.** Wählen Sie ein Bemaßungswerkzeug, wählen Sie die Unterseite des Rechtecks, drücken Sie Enter und tippen Sie `Slot = 400`. Das Bauteil besitzt nun einen Parameter **Slot** von 400 mm, und die Bemaßung ist daran gebunden: Ändern Sie den Parameter, folgt die Skizze. Der Name ist der in Formeln verwendete Schlüssel.

   ![Eine als Slot = 400 eingegebene Bemaßung in der Skizze des Bauteils](shots/studio-part-sketch-named.webp)

   ![Dieselbe Skizze mit erstellter Bemaßung: das Bauteil hat einen Parameter Slot](shots/studio-part-sketch-named-done.webp)

4. **Die Skizze beenden** mit **Esc** (oder **Skizze beenden** in ihrer Leiste). Sie sind zurück im Editor.

5. **Extrudieren.** Drücken Sie **Extrusion**, geben Sie eine Tiefe ein (`50 mm`, oder eine Formel wie `=Slot / 8`) und drücken Sie **Hinzufügen**. Der Kreis im Umriss wird zu einem **Loch**: Lassen Sie **Löcher aus inneren Umrissen** eingeschaltet. Die Platte ist nun das Bauteil, entfernen Sie also den Startquader (den Steuerkörper) über das **×** in seiner Zeile im Browser (ein Bauteil behält mindestens einen Körper).

   ![Das Formular Extrusion: die Skizze, Neu, die Tiefe](shots/parts-editor-extrude.webp)

6. **Schneiden.** Erstellen Sie eine zweite Skizze auf einer anderen Ebene, zeichnen Sie ein Rechteck und **Extrudieren** Sie es mit **Operation: Ausschneiden**: Es nimmt seine Form vom ersten Körper weg. **In beide Richtungen ab Skizze** schneidet zu beiden Seiten der Skizzenebene.

   ![Das Formular Ausschneiden und der Ausschnitt im Bauteil](shots/parts-editor-cut.webp)

   ![Das Bauteil mit dem ausgeführten Ausschnitt](shots/studio-part-cut.webp)

7. **Formeln.** Drücken Sie unter **Parameter** auf **+ Parameter** und geben Sie in der Spalte **Formel** der neuen Zeile `Slot / 2` ein. Der Parameter ist abgeleitet: Sein Wert wird bei jeder Abfrage neu berechnet.

   ![Parameter: Slot und ein daraus abgeleiteter Parameter](shots/studio-part-params-formula.webp)

8. **Fertig.** Drücken Sie **Bauteil fertigstellen** (oder Tab oder Esc). Das Bauteil liegt in der Bibliothek und ist bereit zum Platzieren.

## Besondere Formen

Ein Bauteil besteht nicht nur aus Quadern und Extrusionen. Eine Skizze kann eine freie Kurve enthalten, eine Extrusion sich verjüngen oder verdrehen, ein Sweep wie ein Treppenhandlauf ansteigen und ein Körper von Hand wie Ton geformt werden. All das folgt weiterhin den Parametern des Bauteils.

### Ein freier Umriss mit Spline

Eine nierenförmige Tischplatte, 40 mm dick, eine ihrer Abmessungen als Parameter.

1. Drücken Sie im Bauteile-Editor auf **Skizze**, wählen Sie die Ebene und drücken Sie **+ Skizze**. Wählen Sie in der Skizzenleiste **Spline** (oder **Zeichnen → Spline**, oder tippen Sie `SPL`).
2. Klicken Sie der Reihe nach die Punkte an, durch die die Kurve laufen soll. Die Kurve verläuft glatt durch jeden Punkt. <kbd>U</kbd> nimmt den letzten Punkt zurück, <kbd>C</kbd> schließt die Kurve zu einem Umriss (drei oder mehr Punkte), <kbd>Enter</kbd> lässt sie offen.
3. Wählen Sie das Bemaßungswerkzeug, wählen Sie zwei der Punkte und tippen Sie `Span = 730`: Das Bauteil hat einen Parameter **Span**, und die Bemaßung hält. Ziehen Sie danach einen Punkt: Die Kurve folgt und das Maß bleibt erhalten.

   ![Ein geschlossener Spline in der Skizze eines Bauteils, zwei seiner Punkte als Span bemaßt](shots/parts-shapes-spline.webp)

4. Beenden Sie die Skizze und **Extrudieren** Sie sie. Ein geschlossener Spline ist ein Umriss wie jeder andere und kann daher Löcher enthalten.

   ![Der um 40 mm extrudierte Spline: eine Tischplatte](shots/parts-shapes-spline-body.webp)

Die Punkte eines Splines nehmen Zwangsbedingungen und Bemaßungen an; die Kurve dazwischen nicht. **Ellipse** steht in derselben Leiste: Ihr Mittelpunkt und die Enden ihrer beiden Halbachsen nehmen Zwangsbedingungen an, und die Halbachsen nehmen Bemaßungen an.

### Verjüngung und Drehung

Eine quadratische Stütze, die sich über ihre Höhe um 90 Grad dreht und nach oben hin etwas schlanker wird.

1. Zeichnen Sie das Quadrat in einer Skizze und drücken Sie **Extrusion**.
2. Geben Sie die Tiefe ein, öffnen Sie **Mehr** und füllen Sie **Verjüngung (°)** und **Drehung (°)** aus. Die Verjüngung neigt die Seiten um diesen Winkel nach innen (ein negativer Winkel neigt sie nach außen). Die Drehung verdreht den Querschnitt bis zum fernen Ende um diesen Winkel um seine Mitte. Beide akzeptieren einen Wert oder eine Formel wie `=A`.

   ![Extrusion mit Verjüngung und Drehung unter Mehr](shots/parts-shapes-twist-form.webp)

3. Drücken Sie **Hinzufügen**.

   ![Die gedrehte Stütze](shots/parts-shapes-twist.webp)

### Ein wendelförmiger Handlauf

Ein Kreis, der ansteigt, mit einem runden Handlauf entlang dieses Pfads.

1. Skizzieren Sie auf der oberen Ebene einen Kreis für den Pfad und in einer weiteren Skizze auf der vorderen Ebene einen kleinen Kreis dort, wo der Pfad beginnt (der Querschnitt des Handlaufs).
2. Drücken Sie **Sweep**, wählen Sie den kleinen Kreis als **Skizze** und den großen als **Pfadskizze**.
3. Geben Sie unter **Mehr** als **Steigung** `=H` ein (wie weit der Pfad ansteigt) und als **Umdrehungen** `3`. Ein ansteigender Kreis wird zu einer Wendel. **Drehung** verdreht den Querschnitt entlang des Pfads, und **Größe am Ende** macht ihn zum Ende hin größer oder kleiner. **Pfad: Punkte im Raum** nimmt statt einer Skizze einen durch Punkte vorgegebenen Pfad.

   ![Sweep mit Steigung und Umdrehungen unter Mehr](shots/parts-shapes-spiral-form.webp)

   ![Das im Modell platzierte Bauteil: ein wendelförmiger Handlauf](shots/parts-shapes-spiral.webp)

### Ein Freiformkörper

Ein Kissen, das so breit und tief bleibt, wie das Bauteil angibt, und in der Mitte angehoben ist.

1. Drücken Sie **Freiform**. **Starten von** einem **Quader** (oder einem **Zylinder**, einer **Ebene** mit Dicke oder **Einem Körper des Modells**). Die Maße beginnen mit `=W`, `=D` und `=H`: Der Körper folgt Breite, Tiefe und Höhe des Bauteils. Hier beträgt die Höhe `=H / 6`.

   ![Das Formular Freiform](shots/parts-shapes-free-form.webp)

2. Drücken Sie **Hinzufügen und formen**. Der Käfig öffnet sich über dem Körper, wie bei einem SubD-Körper (die Seite Studio beschreibt die Werkzeuge des Käfigs). Wählen Sie einen Punkt aus.
3. Geben Sie in der Leiste bei **X**, **Y** und **Z** eine Länge oder eine Formel der Parameter ein: `=H / 2` bei **Z** hebt die Mitte der Oberseite auf die halbe Höhe an, gleich welche Größe das Bauteil hat. Der glatte Körper folgt seinem Käfig locker: Ein einzelner verschobener Punkt bewegt die Fläche darunter um weniger als die Hälfte, bewegen Sie ihn also deutlich weiter als die gewünschte Fläche (oder bewegen Sie mehrere Punkte gemeinsam), damit die Form sichtbar wird. Eine durch eine Formel gehaltene Koordinate zeigt dies an und lässt sich nicht durch Ziehen verschieben. **Symmetrie** formt eine Hälfte, während die andere folgt; **Stufe** bestimmt, wie glatt der Körper ist; **Dicke** verleiht einer offenen Fläche Körperlichkeit.

   ![Der Käfig eines Kissens, sein oberer Punkt durch =H / 2 gehalten](shots/parts-shapes-free-cage.webp)

4. Drücken Sie **Fertig**. Ändern Sie **Breite** unter Parameter oder die Breite eines platzierten Objekts: Die ganze Form streckt sich, der gehaltene Punkt bleibt auf seiner Formel. **Form bearbeiten** unter dem Körper im Browser kehrt zum Käfig zurück.

   ![Dasselbe Kissen zweimal platziert, eines davon 1,6 m breit](shots/parts-shapes-free-wide.webp)

Die Schaltfläche **Bauteil erstellen** auf der Karte eines SubD-Körpers (Seite Studio) macht dasselbe aus einem bereits im Modell geformten Körper.

## Der Bauteile-Editor

Wählen Sie in 3D einen Studio-Körper oder ein platziertes Bauteil aus und tun Sie eines davon: Drücken Sie **Tab**, **doppelklicken** Sie darauf oder verwenden Sie **Bauteile-Editor** unter **Studio → Teile** oder in seinen Eigenschaften. **Neues Bauteil** und **Im Bauteile-Editor öffnen** in der Bibliothek öffnen ihn ebenfalls, ohne dass ein Objekt ausgewählt ist.

![Ein Tisch im Modell, ausgewählt](shots/studio-part-model.webp)

![Der Bauteile-Editor: der Browser links, die Werkzeuge und das Bauteil über der Ansicht, Parameter rechts](shots/studio-part-edit.webp)

- Der **Browser** nimmt links den Platz des Projektbrowsers ein (nächster Abschnitt).
- **Parameter** nehmen rechts den Platz der Eigenschaften ein: **Name | Wert | Formel**, wie die Familientypen in Revit.
- Die **Leiste** über der 3D-Ansicht enthält den Namen des Bauteils (dort umzubenennen), **Modell anzeigen**, **In Bibliothek speichern** und **Bauteil fertigstellen**, und darunter die Werkzeuge.

Der Rest des Modells wird abgeblendet und lässt sich nicht auswählen, Sie können jedoch daran fangen; **Modell anzeigen** schaltet es ganz ab (bei einem aus der Bibliothek geöffneten Bauteil ist es standardmäßig aus). Jede Änderung ist ein Rückgängig-Schritt. Zum Verlassen drücken Sie **Bauteil fertigstellen**, **Tab** oder **Esc**. Tab tut nichts Besonderes, solange ein Textfeld den Fokus hat, ein Dialog geöffnet ist oder ein Werkzeug läuft.

### Die Werkzeuge

| Werkzeug | Was es tut |
|---|---|
| **Skizze** | Eine Skizze auf einer Ebene des Bauteilursprungs, mit optionalem Versatz (eine Länge oder `=formula`). |
| **Extrusion**, **Rotation**, **Sweep**, **Loft** | Ein Körper aus einer Skizze: entlang einer Tiefe (oder in beide Richtungen), um eine Achse um einen Winkel, entlang einer Pfadskizze oder durch mehrere Skizzen. Jedes hat **Operation**: **Neu**, **Vereinigen** (mit dem vorherigen Körper oder einem gewählten verschmelzen), **Ausschneiden** (davon abziehen) oder **Schneiden** (nur die Schnittmenge behalten). **Löcher aus inneren Umrissen** macht jeden geschlossenen Umriss innerhalb des eigenen Umrisses zu einem Loch, auch später gezeichnete. Ein Körper kann sein eigenes **Material** haben. |
| **Verrundung**, **Fase**, **Drücken/Ziehen**, **Schale**, **Spiegeln**, **Reihe** | Die 3D-Werkzeuge von Studio. Im Bauteile-Editor ist das, was sie erzeugen, ein **Schritt des Bauteils**, sodass jedes Objekt des Bauteils ihn hat und er den Parametern folgt. |
| **Paneel aus Fläche**, **Vertikales Paneel**, **Horizontales Paneel**, **Frontales Paneel** | Paneele aus den Flächen des Steuerkörpers: siehe [Paneele aus einem Steuerkörper](#paneele-aus-einem-steuerkörper). |

Tiefe, Winkel und Versätze akzeptieren einen Wert in der Einheit des Projekts oder eine Formel der Parameter.

**Dieselben Befehle wie im Modell.** EXTRUDE, REVOLVE, SWEEP und LOFT, eingetippt oder aus der Registerkarte Studio, fragen im Bauteile-Editor dasselbe ab wie im Modell und erzeugen einen Körper des Bauteils. Öffnen Sie eine Skizze des Bauteils, zeichnen Sie das geschlossene Profil und starten Sie den Befehl: Wählen Sie das Profil und geben Sie die Tiefe ein (oder wählen Sie die Achse, den Pfad, die anderen Skizzen). Die Skizze wird für Sie beendet und der Körper hinzugefügt, in einem Rückgängig-Schritt. Ohne offene Skizze fragt der Befehl nach einer der Skizzen des Bauteils über ihren Namen (**S1**, **S2**…). Tippen Sie an jeder Eingabeaufforderung **NEW**, **J** (**Join**), **CUT** oder **INT** (**Intersect**), um die Operation zu wählen; standardmäßig startet sie als New. Eine Rotation kann sich um die eigene **U**- oder **V**-Achse der Skizze drehen, ein Sweep entlang einer anderen Skizze des Bauteils laufen und ein Loft durch die anderen Skizzen des Bauteils der Reihe nach führen. Die Booleschen Operationen verfahren mit den Körpern des Bauteils genauso: Klicken Sie in der 3D-Ansicht auf einen Körper, dann schneidet, vereinigt oder verschneidet **SUBTRACT**, **UNION** oder **INTERSECT** (oder **BooleanDifference**, **BooleanUnion**, **BooleanIntersection**) ihn mit dem Körper davor, wie ein Körper im Modell. Ein Körper hat exakt dieselben Maße, gleich auf welchem Weg er erzeugt wurde.

![Der Bauteile-Editor: ein auf der Skizze des Bauteils gezeichnetes Profil, EXTRUDE in der Befehlszeile mit den Optionen New/Join/Cut/Intersect](shots/parts-editor-commands.webp)

### Der Browser

![Der Browser: Ursprung, Körper mit ihren Skizzen, Schritte](shots/studio-part-tree.webp)

- **Ursprung**: die drei Ebenen des Bauteils, oben (xy), vorne (xz) und rechts (yz). Zeigen Sie auf eine, um sie in 3D zu sehen, oder klicken Sie darauf, um sie eingeblendet zu lassen.
- **Körper**, der Reihe nach, jeder mit seiner Skizze darunter. Die Schaltflächen eines Körpers ändern ihn (Operation, Tiefe, Material, Name), schieben ihn weiter nach vorn oder hinten oder entfernen ihn. Ein Körper, der nur unter einer Bedingung erstellt wird, zeigt diese an (*erstellt wenn HasShelf*) und ist ausgegraut, solange sie ausgeschaltet ist. Klicken Sie auf eine Skizze, um erneut darin zu zeichnen; daneben liegen ihr Versatz, Umbenennen und Entfernen. Klicken Sie auf den Namen eines Körpers oder auf den Körper selbst in der 3D-Ansicht, um ihn allein auszuwählen: Er leuchtet in der Ansicht auf und seine Zeile wird markiert; klicken Sie erneut darauf, um zum ganzen Bauteil zurückzukehren. (In einem Grundriss oder Schnitt ist das Bauteil eine Zeichnung: Körper werden in 3D oder im Browser ausgewählt.)
- **Schritte**: was die 3D-Werkzeuge getan haben. Schalten Sie einen aus oder ein, verschieben oder entfernen Sie ihn; seine Werte werden in seiner Zeile bearbeitet.
- **Elemente**: was das Bauteil enthält (unten).

## Parameter

![Parameter: Gruppen, ein Wert, ein abgeleiteter Parameter mit seiner Formel](shots/studio-part-params.webp)

Jede Zeile hat einen **Namen** (die Bezeichnung und daneben den in Formeln verwendeten Schlüssel), einen **Wert** und eine **Formel**.

- **Wert** ist der eigene Wert des Bauteils, von dem jedes Objekt ausgeht. Geben Sie eine Zahl ein (eine Länge in der Einheit des Projekts, oder mit Einheit: `1600`, `1.6m`).
- **Formel** macht den Parameter **abgeleitet**: Geben Sie eine Formel der anderen Parameter ein (`W / 2`), und der Wert wird bei jeder Abfrage berechnet und niemals gespeichert. Leeren Sie die Formel, um sie zu entfernen.
- `Slot = 400`, eingegeben in einer Bemaßung der Skizze, legt den Parameter an und bindet die Bemaßung daran, wie in den Schritten oben.
- Das Menü **⋯** einer Zeile öffnet das Übrige: **Exemplar** (jedes Objekt kann seinen eigenen Wert haben) oder Typ (der Wert des Bauteils für alle), **Veröffentlicht** (in den Eigenschaften des Objekts im Modell angezeigt), **Messen als** (unten), Schlüssel, Bezeichnung, Beschreibung, Gruppe, Minimum und Maximum, Art und Einheit, **Nach oben**, **Nach unten** und **Löschen**. Der Kern lehnt **Löschen** ab, solange eine Formel oder Bemaßung den Parameter noch verwendet, und nennt die Stelle.
- **+ Parameter** fügt einen Parameter der daneben gewählten Art hinzu: Länge, Zahl, Winkel, Ja/Nein, Text oder Ganzzahl. Die **IFC-Klasse** über den Zeilen bestimmt, was das Bauteil in IFC ist; eine Änderung wirkt sich auch auf bereits platzierte Objekte aus.

**Die Werte eines einzelnen Objekts** werden nicht hier bearbeitet: Wählen Sie das Objekt im Modell aus und setzen Sie sie in den Eigenschaften (nächster Abschnitt). Hat das bearbeitete Objekt einen eigenen Wert, steht in seiner Zeile *hier* und der Wert, mit einem ×, um ihn wieder dem Bauteil folgen zu lassen.

### Größen

Eine **Größe** ist ein benannter Satz von Werten (Revits Familientypen, Inventors iPart-Zeilen). Über den Zeilen wählt **Größe**, was die Wertspalte anzeigt und bearbeitet: **Standardwerte** (die eigenen Werte des Bauteils) oder eine Größe, deren Werte die Spalte dann bearbeitet. **+** fügt eine Größe hinzu, ausgehend von den aktuellen Werten, und Stift sowie Papierkorb benennen sie um und löschen sie. Die Tabellenschaltfläche zeigt die Werte aller Größen nebeneinander, um sie dort zu bearbeiten. Ein platziertes Objekt wählt seine Größe über das Auswahlfeld **Größe** in seinen Eigenschaften (und in der Leiste beim Platzieren); es übernimmt die Werte der Größe, und eigene Werte des Objekts überschreiben die der Größe.

## Flex (Testen)

**Flex** (der Schalter ganz oben bei den Parametern) lässt Sie Werte ausprobieren, ohne das Bauteil zu verändern. Solange er eingeschaltet ist, fragt eine Wertänderung den Kern nur nach einer **Vorschau**: Das Bauteil mit diesen Werten wird als gestricheltes **Geisterbild** über dem Bauteil in 3D gezeichnet, samt seinem **Volumen** unter der Tabelle. Ein Wert, der kein Bauteil ergibt (eine nicht positive Tiefe, eine fehlerhafte Formel), zeigt statt des Geisterbilds den Grund des Kerns an.

**Behalten** macht die getesteten Werte in einem Rückgängig-Schritt zu den neuen Standardwerten des Bauteils. **Zurücksetzen** verwirft sie; das Ausschalten von Flex tut dasselbe.

![Flex: Breite auf 2 m geändert, das Geisterbild gestrichelt über dem Tisch gezeichnet, das Volumen unter der Tabelle](shots/studio-part-flex.webp)


## Im Modell: die veröffentlichten Parameter

Zurück im Modell zeigen die Eigenschaften eines platzierten Bauteils **nur seine veröffentlichten Parameter**. Ein Exemplarparameter ist ein für dieses Objekt bearbeitbares Feld (ein leeres Feld übernimmt den Wert des Bauteils); ein Typparameter ist schreibgeschützt mit der Plakette *Typ*; ein abgeleiteter Parameter ist schreibgeschützt mit der Plakette *Formel* und zeigt beim Überfahren mit der Maus seine Formel. **Bauteile-Editor (Tab)** im Abschnitt **Bauteil** am Kopf der Eigenschaften wechselt in den Editor, in dem alles Übrige eingerichtet wird. Sind mehrere Objekte eines Bauteils ausgewählt, wird ein Wert auf alle angewendet. Besitzt das Bauteil Größen, wählt dort ein Auswahlfeld **Größe** eine für das Objekt.

## Die Werte eines Bauteils in Bauteillisten, Filtern und der Kostenberechnung

Die **veröffentlichten Parameter** eines platzierten Bauteils, einschließlich der abgeleiteten, sind Felder des Elements, benannt nach ihren Schlüsseln: Eine Spalte **L** einer Bauteilliste führt die Länge jedes platzierten Bauteils auf, **N** die abgeleitete Anzahl von Pfosten, eine Formelspalte `= L * N` berechnet sie, eine Filterregel *L ist größer als 10* wählt die längeren aus, und ein Etikett oder Live-Text schreibt `{L}` (in der Projekteinheit). Sie werden bei jeder Abfrage aus dem Bauteil und den eigenen Werten des Objekts berechnet, sodass eine Bauteilliste einer geänderten Eingabe sofort folgt; am Element wird nichts gespeichert. In der Feldauswahl stehen sie unter **Seine Parameter**, in der Gruppe `Lapin_PartParameters` (`Lapin_PartParameters.L` benennt eines eindeutig, wenn ein anderes Feld denselben Namen hat). Ein nicht veröffentlichter Parameter ist kein Feld.

Ein Parameter, der in seinem Zeilenmenü unter **Messen als** markiert ist, ist zugleich eine **Menge** des platzierten Bauteils in Lapins eigener Gruppe `Lapin_PartQuantities` (`Lapin_PartQuantities.L` in einer Bauteilliste, in der Mengengruppe der Feldauswahl). Die Positionen der Kostenberechnung auf dem Bauteil (**Ausführung → Positionen zuordnen…**, das Bauteil ist ein Typ wie jeder andere) lesen diese zuerst: Ein Zaunbauteil, dessen **L** als Länge markiert ist und mit einer Position in Metern bepreist wird, rechnet bei einem Zaun mit L = 20 m mit 20 m ab, nicht mit seinem Volumen; eine Ganzzahl **N**, als Anzahl markiert und nach Stück bepreist, liefert N Stück pro platziertem Bauteil. Eine Position nach einer Messgröße, die das Bauteil nicht markiert hat, liest wie gewohnt den Körper des Bauteils (sein Volumen, seine Oberfläche). Der IFC-Export schreibt die markierten Parameter neben den Basismengen als `Lapin_PartQuantities`-Mengensatz des Elements.


## Die Bauteile der Bibliothek

Der Reiter **Bibliothek** des Browsers (früher Katalog) listet die Bauteile unter dem Filter **Bauteile** auf, jedes als Karte mit einem kleinen Bild des Bauteils.

![Die Bauteile der Bibliothek: die Bauteile des Projekts als Karten](shots/parts-library.webp)

- **Neues Bauteil** erstellt eines und öffnet es im Bauteile-Editor.
- Auf einer Karte: **Platzieren** (auch ein Klick auf die Karte) nimmt es zum Platzieren an den Mauszeiger, **Im Bauteile-Editor öffnen** bearbeitet es, **Duplizieren** erstellt eine Kopie zum Ändern, und **In Bibliothek speichern** sichert es auf diesem Computer als `.lapinpart`-Datei.
- Unter **Aus den Bibliotheken** haben die gespeicherten Bauteile (sowie die der Firmenordner und Erweiterungen) dasselbe Bild und eine Schaltfläche **Platzieren**: Das Bauteil wird dem Projekt hinzugefügt und sofort an den Mauszeiger genommen.

Ein Bauteil, das noch niemand platziert hat, wird an einem **temporären Objekt** bearbeitet, das beim Schließen des Editors verschwindet; das Bauteil bleibt.

## Faserverlauf, Teileart und die Stückliste

Die Körper eines Bauteils sind beim Möbelbau seine **Platten**: Seiten, Boden, Oberboden und Rückwand eines Korpus. Jede Platte hat einen **Faserverlauf** und eine **Teileart**, und die Stückliste zählt sie.

- **Faserverlauf**: in welche Richtung die Holzmaserung auf der Platte läuft. **Längs der längsten Seite** gilt für jede Platte, bis Sie etwas anderes einstellen. **Vertikal** läuft an einer stehenden Platte nach oben und an einer liegenden (einem Fachboden, einer Deckplatte) von vorn nach hinten; **Horizontal** läuft über eine stehende Platte hinweg und bei einer liegenden quer zum Schrank; eine **Gezeichnete Richtung** besteht aus drei Zahlen in den eigenen Achsen des Bauteils (x, y, z), projiziert auf jede Plattenfläche.
- **Teileart**: ein Begriff dafür, was die Platte ist (Korpusseite, Fachboden, Rückwand, Tür, Schubladenfront…). Lapin schlägt einige vor; jeder eigene Begriff wird übernommen.

Legen Sie sie für eine einzelne Platte im Bauteile-Editor fest: Das Formular des Körpers enthält **Faserverlauf** und **Teileart**, sodass jede platzierte Kopie des Bauteils sie übernimmt. Legen Sie sie für ein platziertes Bauteil (oder jeden Studio-Körper) in dessen Abschnitt **Platte** in den Eigenschaften fest: Der Faserverlauf dort gilt für alle seine Platten und hat Vorrang vor dem des Bauteils. Der Abschnitt listet außerdem seine Platten so auf, wie Lapin sie misst: Länge entlang der Faser × Breite × Dicke. Eine Platte mit festgelegtem Faserverlauf zeigt in 3D die Textur ihres Materials entlang der Faser ausgerichtet; eine Platte ohne Faserverlauf wird wie bisher gezeichnet.

![Der Abschnitt Platte eines Schrankkorpus: vertikaler Faserverlauf, Teileart, seine fünf gemessenen Platten](shots/woodworking-board.webp)

### Faser drehen: den Faserverlauf einer Platte per Klick drehen

**Studio → Teile → Faser drehen** (auch **Innenausbau → Platten → Faser drehen**, oder geben Sie **GRAIN** in der Befehlszeile ein) dreht den Faserverlauf einer Platte mit einem Klick um 90°:

1. Starten Sie das Werkzeug und fahren Sie in der 3D-Ansicht über eine Platte. Ihre Fläche leuchtet mit einem Pfeil entlang des aktuellen Faserverlaufs auf, und neben dem Cursor steht, was ein Klick daraus macht (*Linke Seite: Längste Seite → Horizontal*).
2. Klicken Sie. Der Faserverlauf dreht sich um ein Viertel: **Vertikal** wird **Horizontal** und umgekehrt; **Längs der längsten Seite** wird zur Richtung quer dazu; eine gezeichnete Richtung dreht sich auf der Plattenfläche um 90°. Die Textur in 3D folgt sofort, und die Stückliste misst bei der nächsten Anzeige die neue Länge und Breite der Platte.
3. Klicken Sie weitere Platten oder dieselbe erneut an. Jeder Klick ist ein Rückgängig-Schritt. **Esc** verlässt das Werkzeug.

Bei einem platzierten Bauteil mit mehreren Platten (einem Korpus, einem Bausatz) dreht sich nur die angeklickte Platte: Die übrigen behalten ihren Faserverlauf. Um viele Platten auf einmal zu drehen, wählen Sie sie zuerst aus und klicken eine davon an, oder wählen Sie sie aus und geben **GRAIN** ein: Jede Platte jedes ausgewählten Bauteils dreht sich. Die Wahl eines Faserverlaufs im Abschnitt **Platte** setzt ihn wieder für das ganze Bauteil und ersetzt die einzeln vorgenommenen Drehungen.

![Faser drehen über der Seite eines Korpus: der Faserpfeil und die Vorschau dessen, was ein Klick bewirkt](shots/rotate-grain-hover.webp)

![Der Abschnitt Platte nach einem Klick: die linke Seite 560 lang, ihr Faserverlauf quer](shots/rotate-grain-board.webp)

**Studio → Teile → Stückliste** (und **Innenausbau → Stückliste**) erstellt eine Liste aller Platten der platzierten Bauteile sowie der Studio-Körper, die Möbel sind oder einen eigenen Faserverlauf bzw. eine eigene Teileart haben: Baugruppe (die Gruppe, in der es steht), Bauteil, Platte, Teileart, Material, Länge entlang der Faser, Breite und Dicke in Millimetern, Faserverlauf und Anzahl. Gleiche Platten werden mit ihrer Stückzahl in einer Zeile zusammengefasst, wie in der Zuschnittliste der Schreinerei. Die Maße werden an jeder Platte so abgenommen, wie sie gebaut ist, sodass ein dickeres Paneel oder eine durch einen Schnitt bearbeitete Platte ihr tatsächliches Maß aufführt. Exportieren Sie sie wie jede Bauteilliste nach CSV oder XLSX.

![Die Stückliste: zwei Korpusse, einer mit dickeren Paneelen, ihre Platten gruppiert](shots/woodworking-part-list.webp)

Um die Platten an ein CNC-Programm zu übergeben, exportieren Sie sie als STEP nach Eigenschaft: siehe [STEP nach Eigenschaft](import-export.md#step-by-property).

## Paneele aus einem Steuerkörper

Möbel lassen sich schneller um ein Volumen herum aufbauen als Platte für Platte. Ein **Steuerkörper** ist dieses Volumen: eine Referenz, um die das Bauteil herum gebaut wird, niemals ein eigener Körper des Bauteils. Er hat kein Material, kein Volumen, keine Mengen, kein IFC und keinen Platz in der Stückliste; er wird als blauer Umriss gezeichnet (ebenfalls blau, solange sein Bauteil ausgewählt ist), mit einem **nach oben zeigenden Dreieck auf seiner Vorderseite**, sodass Sie stets sehen, welche Seite vorn ist (−Y des Bauteils) und wo oben ist. Der Quader eines neuen Bauteils ist sein Steuerkörper; um irgendeinen Körper dazu zu machen oder den Quader wieder in einen Volumenkörper zu verwandeln, ändern Sie seine **Operation** auf **Steuerkörper (Referenz)** oder zurück auf **Neu**.

![Ein neues Korpus-Bauteil im Bauteile-Editor: sein Steuerquader in Blau, das Dreieck auf seiner Vorderseite](shots/studio-panels-driving.webp)

Aus seinen Flächen entstehen **Paneele**. Die Paneelwerkzeuge stehen am Ende der Werkzeuge des Bauteile-Editors (und unter **Studio → Teile → Paneele**):

| Werkzeug | Was Sie anklicken, dann was Sie einstellen |
|---|---|
| **Paneel aus Fläche** | Eine beliebige Fläche des Steuerkörpers. Das Paneel wird als gestrichelter Umriss darauf angezeigt; ziehen oder geben Sie seine **Dicke** ein: positiv geht nach innen, negativ steht außerhalb der Fläche. **Mittig** auf der Plakette zentriert es auf der Fläche. |
| **Vertikales Paneel** | Die linke oder rechte Fläche des Steuerkörpers. Die Ebene wandert beim Ziehen nach innen; geben Sie den **Versatz** ein (`300`) und drücken Sie Enter: Dort steht eine Mittelwand. |
| **Horizontales Paneel** | Seine untere oder obere Fläche: ein Fachboden, mit dem Versatz nach oben oder unten. |
| **Frontales Paneel** | Seine vordere oder hintere Fläche: eine Rückwand oder eine zurückgesetzte Front. |

Sie klicken durch den blauen Umriss hindurch: Lapin findet die Fläche des Steuerkörpers unter dem Cursor, auch hinter bereits erstellten Paneelen. Vertikale, horizontale und frontale Paneele sind 18 mm dick, oder so dick wie der Parameter **T** (oder **Thickness**) des Bauteils, sofern es einen hat.

Ein Paneel **endet an den zuvor erstellten Paneelen**, auf die es trifft: Erstellen Sie zuerst die Seiten, dann laufen Boden und Oberboden dazwischen, und eine Rückwand zwischen allen vieren. Das ist der Eckstoß, ein stumpfer Stoß, bei dem das frühere Paneel durchläuft.

![Ein mit Seiten, Boden, Oberboden, einer um 10 mm eingerückten Rückwand und einer Mittelwand bestückter Korpus](shots/studio-panels-carcass.webp)

Ändern Sie ein Paneel über den Stift in seiner Zeile im Browser:

- **Dicke** und wie es **steht**: innerhalb der Fläche, mittig darauf oder außerhalb (eine Tür).
- **Versatz**: wie weit es von seiner Fläche nach innen gerückt ist (`10 mm` für eine eingerückte Rückwand; negativ geht nach außen).
- **Endet an**: die Paneele, an die es stumpf anstößt. Um einen Stoß umzukehren, haken Sie die Seite hier ab und haken dieses Paneel im Formular der Seite an. Bei jedem Winkel liegt das Ende über die volle Dicke auf der Fläche des anderen Paneels, und das durchlaufende Paneel schließt die Ecke, auch an einer schrägen oder inneren (konkaven) Ecke.
- **Gehrung mit**: die Paneele, mit denen es auf Gehrung stößt: Beide werden auf der Winkelhalbierenden dazwischen geschnitten, bei jedem Winkel und auch bei unterschiedlichen Dicken. Das Anhaken setzt die Gehrung auf beiden Paneelen gleichzeitig (ein Rückgängig-Schritt) und hebt ihren stumpfen Stoß auf.
- **Kanten eingerückt**: links, rechts, vorn, hinten, unten, oben, jeweils eine Länge oder `=formula` (ein Fachboden `20 mm` von vorn eingerückt).
- **Aktiv**: ausgeschaltet, bleibt das Paneel aus dem Bauteil, seinen Listen und IFC heraus; **Erstellt wenn** akzeptiert eine Formel der Parameter (`HasShelf`), sodass ein Bauteil wahlweise ein Schrank oder ein Schubkasten sein kann.
- **Faser entlang**: die Kante des Paneels, entlang der seine Maserung verläuft (seine linke, rechte, vordere, hintere, untere oder obere Kante). Sie bleibt an dieser Kante, wenn sich die Maße des Bauteils ändern, die Holztextur folgt ihr, und die Stückliste misst die Länge des Paneels entlang dieser Kante. In der Spalte **Faserverlauf** der Stückliste steht beim Paneel *Entlang seiner Unterkante* (oder welche Kante Sie gewählt haben). Leer: der Faserverlauf wie bei jeder Platte festgelegt (Faser drehen, Abschnitt **Platte**).
- **Material** und Name. Die Teileart wird wie bei jeder Platte festgelegt.

**Paneelfaser** (bei den Paneelwerkzeugen) wählt die Kante des Faserverlaufs in 3D: Fahren Sie über ein Paneel eines platzierten Bauteils; ein dicker bernsteinfarbener Pfeil mit dunklem Rand läuft entlang der Kante, die dem Cursor am nächsten liegt, über allem anderen gezeichnet, sodass er auf jeder Paneelfarbe sichtbar bleibt; klicken Sie, damit die Faser entlang dieser Kante läuft. Jeder Klick ist ein Rückgängig-Schritt; **Esc** verlässt das Werkzeug.

![Das Formular eines Paneels: Dicke, Versatz, die Paneele, an denen es endet, und seine eingerückten Kanten](shots/studio-panels-form.webp)

Jede Zahl kann eine Formel sein, und jedes Paneel wird aus dem Steuerkörper neu berechnet; ändert man also **W**, **D** oder **H** (oder die Werte einer platzierten Kopie), bewegen sich alle Paneele mit. Ist die Fläche, aus der ein Paneel entstand, verschwunden (der Steuerumriss hat eine Seite verloren), wird der Rest des Bauteils trotzdem aufgebaut und das Paneel unter den Problemen des Bauteils genannt: Wählen Sie eine andere Fläche dafür oder entfernen Sie es. Ein Steuerkörper, aus dem Paneele entstanden sind, lässt sich nicht entfernen; schalten Sie ihn aus oder entfernen Sie zuerst seine Paneele. Paneele sind echte Platten: Sie haben Material, IFC, Mengen, einen Faserverlauf und stehen in der Stückliste.

## Bauteil bestimmen: eigene Skizzen eines Bauteils


Ein Bauteil, dessen Körper als Ecken geschrieben sind (`[W, D]`, `[W - L, L]`…), lässt sich in eines mit **eigenen Skizzen** umwandeln. Drücken Sie im Browser unter Körper auf **Bauteil bestimmen**. Der Umriss jedes Körpers wird zu einer Skizze auf seiner Ebene, jede Ecke gehalten durch horizontale und vertikale Bemaßungen mit denselben Formeln, sodass das Bauteil exakt dieselbe Form und dasselbe Volumen behält. Der Browser führt dann diese Skizzen samt ihren verbleibenden Freiheitsgraden auf, und die Schaltfläche verschwindet. Das ist ein Rückgängig-Schritt.

![Der Browser nach Bauteil bestimmen: die Skizzen des Bauteils, jede vollständig bestimmt](shots/studio-part-constrained.webp)


## Die Skizze eines Bauteils bearbeiten

Die Skizze eines Bauteils öffnet sich auf **derselben Skizzen-Zeichenfläche wie jede andere Skizze in Lapin**:

- die 3D-Kamera dreht sich gerade auf die Ebene der Skizze und kehrt beim Verlassen zurück;
- der Rest des Bauteils bleibt abgeblendet, und die Skizze wird auf ihrer Ebene gezeichnet: ihre Formen nach ihrem Bestimmtheitsgrad eingefärbt (blau frei, dunkel vollständig bestimmt, rot im Konflikt), ihre Zwangsbedingungs-Symbole und ihre Bemaßungen;
- die Leiste unten benennt die Skizze, gibt an, wie viele **Freiheitsgrade** sie noch hat, und enthält die Zeichenwerkzeuge, die Zwangsbedingungs-Werkzeuge, **Skizze beenden** und **Abbrechen**;
- die Skizze gehört dem **Bauteil**, sodass jedes seiner Objekte beim Beenden folgt. Sie wird mit den **Standardwerten** des Bauteils angezeigt: Hat dieses Objekt eigene Werte, weist der Hinweis *Bauteil wird bearbeitet: angezeigte Werte sind seine Standardwerte* darauf hin.

![Die Skizze eines Bauteils auf der Skizzen-Zeichenfläche: die Kamera senkrecht zu ihrer Ebene, die Formen, Symbole und die Leiste](shots/studio-part-sketch.webp)

- **Zeichnen und bearbeiten** mit den Befehlen aus Zeichnen: **Linie**, **Polylinie**, **Spline**, **Rechteck**, **Kreis**, **Bogen**, **Ellipse**, **Versatz**, **Stutzen**, **Dehnen**, **Abrunden**, **Fase**, **Löschen** sowie Verschieben, Kopieren, Drehen, Spiegeln. Ein auf einem vorhandenen Punkt abgesetzter Punkt bleibt **koinzident** mit ihm (Strg gedrückt halten, um ihn frei zu setzen). Die Skizze eines Bauteils nimmt Linien, Polylinien, Splines, Kreise, Bögen und Ellipsen an: Eine Schraffur, ein Text oder eine Hilfslinie wird beim Beenden abgelehnt.
- **Zwangsbedingungen**: dieselben Werkzeuge wie in der Skizze eines Grundrisses. Doppelklicken Sie auf eine Bemaßung, um ihren Wert zu ändern, oder geben Sie `=` und eine Formel der Parameter ein (`=W - 2*L`), oder `Name = value`, um einen Parameter anzulegen. Siehe [Skizzen-Zwangsbedingungen](sketch-constraints.md).
- **In 2D öffnen** zeigt dieselbe Skizze flach; **Zurück zu 3D** kehrt zurück.

![Eine mit Linie aus Zeichnen gezeichnete Linie auf der Skizze des Bauteils](shots/studio-part-sketch-line.webp)

**Skizze beenden** (oder **Esc**, wenn kein Befehl läuft) schreibt die Skizze in **einem Rückgängig-Schritt** in das Bauteil: Jedes Objekt des Bauteils folgt, und die bereits vorhandenen Formen behalten ihre Identität. Lässt sich die Skizze nicht übernehmen (sie löst nicht, ein Körper verliert seinen Umriss), sagt Lapin warum und die Skizze bleibt geöffnet. **Abbrechen** verwirft das Gezeichnete.

## Elemente, die ein Bauteil enthält

Ein Bauteil kann **native Elemente** enthalten: Wände, Decken, Möbel, TGA-Geräte und was sonst auf einem Geschoss steht. Bauen Sie eine Bank, nehmen Sie die Wand dahinter in das Bauteil auf, und jedes Objekt des Bauteils hat seine eigene Wand.

1. Platzieren Sie ein Objekt des Bauteils und zeichnen oder platzieren Sie die Elemente daneben auf demselben Geschoss.
2. Wählen Sie das platzierte Bauteil zusammen mit den Elementen aus und wählen Sie **Studio → Zu Bauteil hinzufügen**. Sind kein platziertes Bauteil und weitere Elemente ausgewählt, weist eine Meldung darauf hin, was auszuwählen ist.
3. Die Elemente gehören nun zum Bauteil: Jedes andere Objekt des Bauteils erhält eine eigene Kopie, so platziert wie das Bauteil selbst.

![Eine Bank mit einer Wand dahinter, das zweite Objekt gedreht und breiter](shots/part-members-3d.webp)

**Bearbeiten.** Öffnen Sie den Bauteile-Editor (**Tab**), und die Elemente lassen sich dort mit jedem Befehl auswählen und bearbeiten: Ändern Sie die Wanddicke, verschieben Sie sie, geben Sie ihr einen Typ. Die Änderung wird in das Bauteil zurückgeschrieben und erreicht jedes platzierte Bauteil. Außerhalb des Editors wählt ein Klick auf ein Element eines Bauteils das Bauteil aus; seine Eigenschaften nennen das übergeordnete Bauteil samt **Bauteile-Editor**.

**Elemente im Browser.** Der Browser hat einen Abschnitt **Elemente**, der jedes Element mit seiner Klasse aufführt. **Auswählen** wählt es aus, und **Freigeben** löst es: Es bleibt in diesem Objekt als gewöhnliches Element und entfällt in den anderen Objekten.

**Steuerungen.** Ein Attribut eines Elements kann einer Formel der Bauteilparameter folgen: Wählen Sie das Attribut (etwa `length` oder `height` einer Wand), tippen Sie die Formel ein (`W`, `H / 2`) und drücken Sie **Setzen**; die Papierkorb-Schaltfläche beendet die Steuerung. Mit `length = W` ist die Wand bei jedem Objekt genau so lang, wie die Bank breit ist, gleich welche Breite es hat. Ein gesteuerter Wert folgt seiner Formel.

![Der Browser: die Wand unter Elemente, ihre Länge gesteuert durch W](shots/part-members-tree.webp)

**Was sich mit dem Bauteil bewegt.** Verschieben, Drehen, Spiegeln, Kopieren und Löschen eines Bauteilobjekts nimmt seine Elemente mit. Ein Bauteil ausschließlich aus Elementen braucht keinen eigenen Körper.

**In IFC.** Die Elemente werden mit ihren eigenen Klassen exportiert (eine IfcWall bleibt eine IfcWall). Jedes ist über eine Aggregationsbeziehung (`IfcRelAggregates`) Teil des platzierten Bauteils, und ein Bauteil ausschließlich aus Elementen wird als `IfcElementAssembly` exportiert. Mengen werden einmalig an den Elementen gezählt, nicht noch einmal am Bauteil.

**Grenzen.** Wandanschlüsse an Wände außerhalb des Bauteils bleiben beim Neuaufbau des Bauteils nicht erhalten. Ein aus einer Datei stammendes Element, ein Studio-Körper, eine Wandöffnung (wählen Sie deren Wand, die sie mitbringt) oder ein platziertes Bauteil lässt sich nicht hinzufügen.

## Als Bauteil speichern und Bauteil auflösen

Sie müssen nicht im Bauteileditor beginnen. Modellieren Sie direkt im Modell mit Körpern, Skizzen und Elementen und **speichern Sie das Ergebnis dann als Bauteil**: Ein Winkel, gezeichnet als Platte, Steg und Loch, wird zu einem platzierten Bauteil, das Sie erneut platzieren, über seine Parameter ändern und in Bauteillisten aufführen können.

1. Wählen Sie, was das Bauteil bilden soll: Studio-Körper (mit den Live-Booleschen Operationen, die sie ausschneiden), geschlossene Entwürfe und native Elemente.
2. Drücken Sie **Studio → Bauteile → Als Bauteil speichern**, wählen Sie im Rechtsklickmenü **Als Bauteil speichern…** oder geben Sie **SAVEPART** ein (Rhinos **Block**).
3. Lapin fragt nach dem **Ursprung** des Bauteils: Klicken Sie einen Punkt an oder drücken Sie <kbd>Enter</kbd> für die tiefste Ecke der Auswahl, auf der Höhe ihres Geschosses. Die Achsen des Bauteils sind die des Modells.
4. Der Dialog **Als Bauteil speichern** fragt nach dem **Namen** und der **IFC-Klasse** (der des ersten Körpers) und listet alles Ausgewählte mit auf, was daraus wird. **Originale behalten** lässt sie an ihrem Platz und setzt das Bauteil darüber. Drücken Sie **Als Bauteil speichern**.

![Der Dialog Als Bauteil speichern: der Name Winkel, seine Klasse, und eine Platte, ein Steg, ein Ausschnitt und ein Loch, jeweils mit dem, was daraus wird](shots/save-as-part-dialog.webp)

Ein platziertes Bauteil steht dort, wo die Auswahl war, und ist ausgewählt. Der ganze Vorgang ist **ein Rückgängig-Schritt**.

![Der Winkel als platziertes Bauteil: ein Objekt im Modell, ausgewählt](shots/save-as-part-3d.webp)

**Was wozu wird.**

- Ein **Studio-Körper** wird zu einem **Körper** des Bauteils. Eine Extrusion oder Rotation behält ihr Rezept: Ihre Skizze wird mit ihren Zwangsbedingungen, ihrer Tiefe oder ihrem Winkel und ihren Schritten (Verrundungen, Aushöhlungen) ins Bauteil kopiert; ein Quader und ein Zylinder werden zur extrudierten Skizze, die sie sind. Lapin behält ein Rezept nur, wenn das Bauteil das Volumen des Körpers auf 1 mm³ genau erreicht. Eine **Live-Boolesche Operation** wird zum **Vereinigen**, **Ausschneiden** oder **Schneiden** des Körpers, auf den sie wirkte.
- Ein **geschlossener Entwurf** mit der Rolle **Loch** wird zu einem Körper, der ausschneidet. Jeder andere geschlossene Entwurf wird zu einem um 0,5 m gedrückten Körper.
- Ein **natives Element** (eine Wand, eine Decke, ein Möbel) wird zu einem **Mitglied** des Bauteils, wie bei Zum Bauteil hinzufügen; eine Tür oder ein Fenster kommt mit seiner Wand. Bemaßungen und Texte bleiben außen vor.
- Jeder andere Körper (ein Netz, ein SubD, ein Sweep, ein Loft, eine Kugel, ein auf einer geneigten Ebene skizzierter Körper) bleibt als **fester Körper** aus seinen Dreiecken erhalten: Er behält seine Form, aber kein Parameter steuert ihn. Lapin nennt diese, wenn es fertig ist.

**GlobalIds.** Das platzierte Bauteil übernimmt **die GlobalId des ersten Körpers** (des Körpers, den die anderen ausschneiden oder vereinigen), bleibt also für Bauteillisten und IFC dasselbe Objekt. Mitglieder behalten ihre. Die übrigen Körper sind verschwunden, wie durch Hinzufügen zusammengeführte Formen. Mit **Originale behalten** erhält das Bauteil eine neue.

**Abgelehnt, mit Nennung des Elements.** Ein platziertes Bauteil (öffnen Sie es stattdessen im Bauteileditor), ein Element auf einem anderen Geschoss als die übrigen, eine Boolesche Operation mit etwas Nichtgewähltem, ein offener Entwurf, eine Tür ohne ihre Wand: Lapin sagt, was es ist, und ändert nichts.

**Bauteil aus Skizze** und **Zum Bauteil hinzufügen** bleiben für Gewohnheit und Skripte erhalten: In der Multifunktionsleiste liegen sie unter dem Pfeil von **Als Bauteil speichern**, und **Bauteil aus Skizze** ist weiterhin im Reiter Zeichnen.

### Bauteil auflösen

**Studio → Bauteile → Bauteil auflösen** (oder **EXPLODEPART**, Rhinos **ExplodeBlock**, oder <kbd>EXPLODE</kbd>, wenn nur platzierte Bauteile ausgewählt sind) gibt das Bauteil als einfache Dinge zurück: Seine Körper werden zu **Studio-Körpern**, deren Skizzen auf Referenzebenen liegen, wo das Bauteil sie hatte, und seine Mitglieder werden zu gewöhnlichen Elementen. Das Bauteil selbst bleibt im Projekt (**Studio → Bauteile…**), bereit zum erneuten Platzieren. Es ist **ein Rückgängig-Schritt**.

![Das aufgelöste Bauteil: Platte, Steg, Ausschnitt und Loch sind wieder Körper, jeweils ausgewählt](shots/save-as-part-exploded.webp)

## Skulpturales Modellieren und CNC-Ausgabe

Der **Bauteileditor** enthält die Werkzeuggruppe **Skulptural & CNC** für ornamentale und CNC-taugliche Bauteile:

- **Braid**: erzeugt mehrsträngige verdrillte Seile, flache Zöpfe oder röhrenförmige Korbgeflechte entlang einer beliebigen 3D-Kurve oder Skizze, mit formelgesteuerter Steigung, Amplitude, Profil und Drehrichtung (S/Z).
- **Carve**: führt ein V-Fräser-, Kugelfräser-, Schaftfräser- oder Hohleisenprofil mit variabler Tiefe (sanftes Ein- und Auslaufen) entlang und schnitzt so Kehlen und Ornamente, dazu optional 2,5D-CNC-Eckenfreistiche (Dogbone/T-Bone) an extrudierten Skizzen.
- **Relief**: verwandelt jede PNG-Höhenkarte (8 oder 16 Bit) in ein wasserdichtes planares oder zylindrisches Flachrelief mit Randausblendung und Glättung. Ist eine Tiefenkarten-Erweiterung installiert (`@lapin/sdk` `addDepthProvider`), wandelt eine Schaltfläche **Generate depth map** ein Foto lokal in eine Höhenkarte um.
- **Deform** (`Bend`, `Twist`, `Taper`) und **Flow** (`Flow along curve`): verformen oder wickeln jeden skulpturalen Körper entlang einer Kurve und erhalten dabei die Wasserdichtheit.
- **Trace**: überträgt geschlossene Konturen aus einem PNG-Referenzbild direkt in eine bearbeitbare Bauteilskizze.
- **CNC**: prüft 3-Achs-Hinterschneidungen in vertikaler Richtung (`-Z`), enge Innenecken, dünne Wände und Materialverschnitt; exportiert binäre **STL**, **3MF** (Millimeter, Z nach oben, Ursprung G54) und **16-Bit-PNG-Höhenkarten**; teilt zu große Bauteile in plattengroße **Kacheln mit Passstiftlöchern** oder **schneidet** einen Körper als verschachteltes **DXF** in 2,5D-Plattenlagen.

## Wie es weitergeht

Die Seite Studio erklärt, wie man Körper modelliert, und die Seite Familien, wie der Bauteile-Manager, das Platzieren und Bauteil aus Skizze erstellen funktionieren. Skizzen in einem Bauteil werden mit **Zwangsbedingungen** und Bemaßungen gehalten: siehe [Skizzen-Zwangsbedingungen](sketch-constraints.md).
