---
title: Materialgrafik
order: 91
summary: Legen Sie fest, wie jedes Material in Schnitten, Grundrissen und Ansichten schraffiert, gefüllt und umrandet wird – in echter Größe und maßstabsabhängig; wählen, bearbeiten und teilen Sie Materialstandards, Grafiksets je Ansichtsstil und selbst gezeichnete Schraffurmuster.
---

Eine Zeichnung ist nur so gut wie die Darstellung ihrer Materialien. Jedes Material legt fest, wie es gezeichnet wird, und ein **Materialstandard** legt es für alle Materialien fest, die selbst nichts angeben – die Schraffur von Ziegel, die Punktierung von Beton, die Schleifen der Dämmung. Sie können alles von Hand einstellen, einen Standard wählen oder beides kombinieren.

## Die drei Ansichtsarten

Jedes Material hat seine Grafik dreifach, unter **Verwalten → Materialien → 2D-Grafik**:

- **Schnitt (Schnittansicht)**: was ein Schnitt sowie die geschnittenen Schichten einer Wand oder Decke überall zeigen.
- **Schnitt (Grundriss)**: dasselbe im Grundriss. Es übernimmt die Werte des Schnitts und ändert nur die Felder, die Sie festlegen.
- **Ansicht**: die Flächen, die eine Ansicht oder ein Schnitt jenseits des Schnitts sieht.

![Die Grafik eines Materials: die drei Ansichtsarten, die Vorschau und die Schraffur](shots/material-graphics-hatch.webp)

Was Sie frei lassen, kommt aus dem Standard des Materials und danach aus seinem Namen, wie bisher. Ein von Ihnen gesetztes Feld hat eine fette Beschriftung und einen Pfeil, um es auf die Vorgabe zurückzusetzen; die Vorgabe erscheint als grauer Text im Feld.

![Ein Wandtyp im Schnitt: Ziegel schraffiert mit 0,35 mm, ein zweites Muster darunter](shots/material-graphics-section.webp)

## Schraffur

- **Muster**, **Maßstab** und **Winkel**. **Ausrichten**: *Mit dem Element* (im Grundriss dreht sich die Schraffur mit jeder Wand – eine Wand im 30°-Winkel hat ihre 45°-Linien bei 75°, ihre Steinlagen laufen entlang der Wand, und die Schraffuren der Schichten laufen nahtlos von einer Schicht zur nächsten weiter), *Fest zur Ansicht* (die Schraffur behält ihren Winkel auf dem Plan unabhängig von der Wandrichtung und läuft von einem Element zum nächsten durch) oder *Jede Schicht* (sie beginnt an jedem Band entlang seiner längsten Kante). Bei *Jede Schicht* wählt **Beginnen an**, wo quer über die Schicht begonnen wird: an der **Längsten Kante** (wie bisher), an der **Außenseite** (der Seite zur ersten Schicht des Elements – bei einer Wand die Außenseite, bei einer Decke oder einem Dach die Oberseite) oder an der **Innenseite**. Das Muster legt sich dann von dieser Seite in die Schicht, sodass ein Mauerwerksverband in echter Größe, dessen Schichthöhe der Schichtdicke entspricht, sie exakt ausfüllt – eine Steinlage je Schicht, im Grundriss wie im Schnitt. Eine Schicht ohne weitere Schicht daneben in der Ansicht (eine einschalige Wand) beginnt an ihrer längsten Kante. Der **Winkel** dreht sie weiter. Ein seit November 2026 erstelltes Projekt richtet am Element aus, sofern ein Material nichts anderes angibt; ein zuvor gespeichertes Projekt behält seine Schraffuren fest zur Ansicht, wie es sie gezeichnet hat, bis Sie ein Material auf *Mit dem Element* stellen. Decken, Stützen und alles in einem Schnitt haben in der Ansicht keine Achse und zeichnen *Mit dem Element* wie *Fest zur Ansicht*; die Schraffur einer gekrümmten Wand folgt ihrer Sehne.
- **Dämmung** (das Muster BATT) ist das Wellenband-Symbol der Mineralwolle: eine Kette von Tropfen, abwechselnd mit dem runden Kopf an der einen Schichtseite und der nächste an der gegenüberliegenden. Die Köpfe auf jeder Seite berühren einander, und die beiden geraden Flanken jedes Tropfens laufen quer über die Schicht zu einer scharfen Spitze dort, wo sich zwei Köpfe auf der anderen Seite treffen, sodass die Flanken ein Zickzack aus parallelen Paaren bilden. Die Köpfe sind 0,4 der Schichtbreite breit, und die Schleifenbreite wird so angepasst, dass eine ganze Zahl von Schleifen die Schicht von Ende zu Ende füllt, ohne halbe Schleife an einem Ende. Es werden nur ganze Schleifen gezeichnet. Wo die Schichten gleicher Dämmung und Dicke zweier Wände an einer Ecke aufeinandertreffen (auf Gehrung oder stumpf gestoßen, von einer leichten Biegung bis zu einer scharfen 45°-Ecke), läuft das Band als eines um die Ecke: Die Kette jeder Wand läuft bis zur Innenecke, und die Schleifen drehen sich um sie herum – ihre Spitzen um die Innenecke, ihre Köpfe an den Außenseiten, die Flanken jeder Schleife parallel zu ihren Nachbarn. Im rechten Winkel ist das eine Schleife auf der Diagonale, deren Kopf die Außenecke füllt. Wo eine Schicht durch eine Öffnung unterbrochen wird, frei endet, T-förmig auf eine andere Wand trifft oder auf eine Schicht anderer Dicke oder eine noch schärfere Ecke stößt, endet ihre Kette mit einer ganzen Schleife so nah am Ende, wie noch eine passt. Im Grundriss läuft sie entlang der Achse jeder Wand, unter jedem Winkel und um eine gekrümmte Wand (die Köpfe folgen dem Bogen), zwischen den Schichtseiten unabhängig vom Anschnitt der Enden. Der erste Kopf liegt an der linken Seite der Schicht, vom Wandanfang aus gesehen (bei einem einzelnen Band an der Oberseite, oder an der linken Seite, wenn es nach oben läuft); ein **Schraffurwinkel** von 180 legt ihn auf die andere Seite (an einer Ecke entscheidet die Krümmung, an welcher Seite die Köpfe liegen), und der **Schraffurmaßstab** macht die Schleifen breiter (bis 1,15) oder schmaler (bis 0,5). In IFC wird sie als nächstliegende Linienschraffur mit dem Namen BATT geschrieben, die Lapin wieder einliest.
- **Weitere Dämmungsmuster** lassen sich in der Schraffurliste wählen (keines wird aus dem Materialnamen abgeleitet; Mineralwolle bleibt BATT, EPS, XPS und PIR bleiben RIGID): FOAMBOARD (ein Raster aus Kreisen), REFLECTIVE (Reihen aus Zickzacklinien), BLANKET (ein dichtes Rautengitter), FIBERGLASS (Schuppenreihen), BLOWNIN (eine Wabenstruktur), RIGIDFOAM (abgerundete Quadrate mit kleinen Rauten an den Ecken), ACOUSTIC (ineinandergreifende Reihen spitzer Ovale), RIGIDFIBER (Streifen sich flach kreuzender Linien) und COTTONFIBER (ein Gitter langer Linsen). Ihr Maßstab bestimmt ihre Größe wie bei jeder Schraffur. Die Kreise von FOAMBOARD und die Quadrate und Rauten von RIGIDFOAM werden an einem Schichtende entweder ganz oder gar nicht gezeichnet, niemals angeschnitten.
- **Farbe**: Automatisch ist die Farbe der Kategorie.
- **Strichstärke, mm**: die Breite der Schraffurlinien auf dem Papier, aus der ISO-Reihe (0,13, 0,18, 0,25, 0,35, 0,5, 0,7, 1,0) oder ein beliebiger Wert von 0,05 bis 5. Sie hat Vorrang vor **Stift**.
- **Linientyp**: durchgezogen, gestrichelt, gepunktet oder ein eigener; **Vorgabe** nimmt den eigenen Linientyp des Materials wieder weg.
- **Deckkraft** und **Halbton**: die Schraffur in einem helleren Ton, als Hintergrund.

![Jede Schicht, begonnen an der Außenseite](shots/material-graphics-layer-face.webp)

![Eine Blocksteinwand im Schnitt: eine Steinschicht quer über die Schicht, von ihrer Außenseite aus](shots/material-graphics-layer-face-section.webp)

![Der Hintergrund: Füllung und ein zweites Muster](shots/material-graphics-background.webp)

## Hintergrund, Umriss und Trennlinien

- **Füllung**: *keine*, die *Materialfarbe* oder eine eigene Farbe mit ihrer **Deckkraft**. Eine Füllung ohne Schraffur ergibt eine Volltonfläche.
- **Zweites Muster**: eine Schraffur unter der ersten, mit eigenem Maßstab, Winkel, eigener Farbe und Strichstärke – wie die Hintergrund- und Vordergrundmuster von Revit.
- **Schnittumriss** und **Trennlinien**: Farbe, Strichstärke und Linientyp der Linie um ein geschnittenes Element sowie der Linie zwischen zwei Schichten. Wo zwei Materialien aufeinandertreffen und beide eine Strichstärke festlegen, gewinnt die stärkere.

![Schnittumriss und Trennlinien](shots/material-graphics-lines.webp)

Die **Vorschau** oben zeichnet das Material zwischen zwei schlichten Nachbarn (**Streifen**) oder als Band zwischen Schichten (**Band**) im von Ihnen gewählten Maßstab, mit demselben Code wie in einer Ansicht.

![Die Vorschau in 1:50](shots/material-graphics-preview.webp)

## Mehrere Materialien und Kopieren

Haken Sie die Kästchen neben mehreren Materialien an, und **Änderungen gelten für alle** gleichzeitig, in einem einzigen Rückgängig-Schritt. **Grafik kopieren von…** übernimmt die eigene Grafik eines anderen Materials (Schnitt, Grundriss und Ansicht) auf das gewählte Material oder auf die angehakten.

![Zwei Materialien angehakt: eine Änderung gilt für beide](shots/material-multi.webp)

![Grafik von einem anderen Material kopieren](shots/material-copy-graphics.webp)

Derselbe Editor öffnet sich neben dem Schraffurfeld einer Schicht in **Wandtypen** und **Deckentypen**, sodass Sie ein Material dort ändern können, wo Sie es auswählen.

![Der Grafikeditor neben dem Farbfeld einer Schicht](shots/layer-swatch-graphics.webp)

## Echte Größe und Zeichenmuster

Ein Muster ist entweder in **Papiermillimetern** (*Zeichnung*: derselbe Abstand in jedem Maßstab, wie bei einem Schnitt) oder in **echten Millimetern** (*Echte Größe*: eine Ziegelschicht ist bei 1:20, 1:50 und 1:100 immer 63 mm hoch, wird also bei kleinerem Maßstab feiner). **Einheiten** in der Materialgrafik trifft diese Wahl; *eigenes des Musters* folgt dem Muster. In echter Größe entspricht **Maßstab** 1 der realen Objektgröße, 2 ist doppelt so groß.

Eine Schraffur, die bei Änderung des Ansichtsmaßstabs ihr Verhältnis zum Bauteil behalten soll (bei 1:50 festgelegt, bei 1:100 und 1:10 dasselbe Muster auf dem Bauteil), ist daher eine mit **Echte Größe**; eine mit **Zeichnung** behält stattdessen ihr Aussehen auf dem Papier – denselben Abstand in Millimetern in jedem Maßstab. Eine selbst gezeichnete Schraffur (**Zeichnen → Schraffur**) hat dieselben **Einheiten** in ihren Eigenschaften: Der Wechsel auf die andere Art behält das Aussehen im aktuellen Ansichtsmaßstab bei (Maßstab 1 in Zeicheneinheiten bei 1:50 wird zu 50 in echter Größe), und von da an folgt sie dem Maßstab wie gewählt.

Lapin liefert Muster in echter Größe mit: Vormauerziegel in drei Formaten (240 × 63, 240 × 71 und 215 × 65), Blöcke, Fliesen 300 und 600 mm, Dielen, Naturstein, Dachziegel und ein Stehfalz-Metalldach. Fassaden und Bodenbeläge eines neuen Projekts übernehmen sie anhand der Materialnamen; ein früher erstelltes Projekt behält die Zeichenschraffuren, die es hatte.

**Min. Schraffurabstand** (**Ansichtseinstellungen**, **Verwalten → Ansichtsstile**) verhindert, dass eine Schraffur in echter Größe auf dem Papier zuläuft: Linien, die auf dem Papier näher beieinander liegen als dieser Wert (Standard 0,7 mm), werden nicht gezeichnet, und die Fläche erscheint als Umriss mit schlichter Füllung. 0 zeichnet jede Linie.

### Schraffurursprung

Ein Muster in echter Größe beginnt seine Steinlagen an der Basis des Elements, sodass die Ziegel einer Wand nahtlos in die nächste übergehen. Um sie woanders zu beginnen, wählen Sie das Element aus: **Schraffurursprung** im Eigenschaftenfeld (auf der Registerkarte **2D / Ansicht**) nimmt zwei Längen auf – entlang des Elements und nach oben von seiner Basis –, und **automatisch** ist die Basis.

![Die Zeile Schraffurursprung im Eigenschaftenfeld](shots/hatch-origin-panel.webp)

Im Grundriss, in einer Ansicht oder in einem Schnitt zeigt ein ausgewähltes Element außerdem einen **Schraffurursprung-Griff**: Ziehen Sie ihn dorthin, wo eine Lage beginnen soll.

Der Ursprung verschiebt die Schnittschraffur auch im Grundriss: entlang der Wandachse, wenn ihre Schraffur mit dem Element läuft, und, wenn die Schraffur *Fest zur Ansicht* ist, von dem Punkt aus, den der Griff anzeigt (entlang der Achse und links davon bei einer Wand oder einem Träger, nach rechts und oben von der linken unteren Ecke bei einer Stütze oder Decke), sodass sich ein eigenes Muster am Element statt am Zeichnungsursprung ausrichtet. In einem Schnitt sowie bei einer Decke oder Stütze im Grundriss gilt dasselbe für eine Schraffur *Mit dem Element*, die dort von der Ansicht aus verlegt wird: Jede Schicht des Elements wandert mit dem Ursprung, auch Ihre eigenen Muster. Eine Schraffur auf *Jede Schicht* bewegt sich entlang der Schicht vom Ursprung aus und bleibt quer dazu an ihrer eigenen Kante oder Seite. Ohne Ursprung wird die Schraffur wie bisher gezeichnet.

Auch ein Raum besitzt einen für die Grundrissschraffur seines Bodenbelags: nach rechts und oben von der linken unteren Ecke seines Umrisses, mit **An der Ecke**, um die Fliesen an seiner Ecke zu beginnen (siehe [Räume](rooms.md#room-finishes)).

![Der Schraffurursprung-Griff an einer ausgewählten Wand](shots/hatch-origin-grip.webp)

## Nach Maßstab

Eine Zeichnung im Maßstab 1:200 darf nicht aussehen wie eine in 1:20. **Nach Maßstab** unten in der Grafik enthält Stufen; jede ist ein Bereich (*ab 1:*, *bis 1:*) und die Felder, die sie ändert. Die erste Stufe, die den Maßstab der Ansicht abdeckt, gewinnt und ändert nur die von ihr gesetzten Felder. **Bei kleinen Maßstäben vereinfachen** fügt zwei bearbeitbare Stufen hinzu (schlichte graue Füllung ab 1:100, vollflächig ab 1:200). Das Auge an einer Stufe zeigt die Vorschau in ihrem Maßstab. Um die Linien des Kerns und der Bekleidung eines Wandtyps unabhängig von ihren Materialien zu trennen, hat jede Schicht eines Typs ihre eigenen **Stifte nach Maßstab** unter [Wandtypen](walls.md#wall-types).

![Stufen nach Maßstab](shots/material-graphics-steps.webp)

### Schnitt bei kleinem Maßstab

Für eine ganze Ansicht legt **Schnitt bei kleinem Maßstab** in den **Ansichtseinstellungen** (und jeder Stil unter **Ansichtsstile**) fest, wie geschnittene Elemente ab einem Maßstab gezeichnet werden (**ab 1:**, Standard 1:200):

- **Wie das Material**: nichts ändert sich.
- **Vollflächig**: jedes Element als eine einzige Fläche in einer Farbe.
- **Nur Kontur**: keine Schraffur, keine Füllung, nur der Umriss des Elements.
- **Nur Kern**: die Kernschicht gefüllt, die übrigen Schichten leer, alle Linien beibehalten.

![Die Ansichtseinstellungen: minimaler Schraffurabstand, Schnitt bei kleinem Maßstab und Materialgrafik-Set](shots/view-material-graphics.webp)

![Dasselbe in den Ansichtsstilen](shots/view-styles-material-graphics.webp)

## Materialstandards

Ein Standard ist eine Liste von Regeln, von denen jede auf Materialnamen (in mehreren Sprachen oder über eine Kategorie) zutrifft und Grafiken vorgibt. **Verwalten → Materialstandards…** (auch **Materialien → Materialstandards…**) listet sie auf. Die Beschreibung eines Standards zeigt seine erste Zeile; **Mehr Info** klappt den Rest auf. Aus **Materialien** oder aus **Zeichnungsstandards → Materialien** geöffnet, hat der Dialog **Zurück zu Materialien** (bei dem Material, auf dem Sie standen) oder **Zurück zu Zeichnungsstandards** neben dem Titel und lässt sich wie Materialien an der rechten unteren Ecke in der Größe ändern.

![Die Standards: Lapins eigener und vier Normen](shots/material-standards.webp)

- **Mitgeliefert:** *Lapin* (1.2, die Standarddarstellung, die auch italienische Namen liest und verhindert, dass Asphalt- und Elastomerlager mit italienischen, spanischen, französischen, deutschen, portugiesischen oder polnischen Namen als Bahn oder als Beton gezeichnet werden; 1.0 ist das, was vor dem 18.11.2026 erstellte Projekte behalten), *ISO 128-50*, *DIN 1356*, *România (SR ISO 128-50)* und *BS 8888 / BS 1192*. Die Normen wurden von Lapin aus deren allgemeinen Grundsätzen abgeleitet und sind als **Richtwert** gekennzeichnet: Prüfen Sie sie gegen die Norm, die Ihre Zeichnungen einhalten müssen. Ein Standard wird niemals anhand Ihrer Sprache oder Ihres Landes automatisch für Sie gewählt.
- **Bei neuem Projekt wählen:** **Materialstandard** auf dem Startbildschirm sowie unter **Einstellungen → Sprache und neue Projekte → Neue Projekte** für jedes neue Projekt. Ein früher erstelltes Projekt zeichnet weiterhin so wie bisher.

![Auswahl des Standards auf dem Startbildschirm](shots/material-standard-start.webp)

![In den Einstellungen](shots/preferences-material-standard.webp)

- **Anwenden…** zeigt eine Vorschau: für jedes Material das Aussehen im Schnitt, im Grundriss und in der Ansicht vorher und nachher. Ohne **Von Hand eingestellte Grafik überschreiben** behält ein Material mit eigener Grafik diese bei, und der Standard versorgt nur die Materialien ohne eigene Grafik. **Nur Änderungen zeigen** blendet den Rest aus. Ein einziger Rückgängig-Schritt macht alles rückgängig.

![Anwenden eines Standards mit Vorschau](shots/material-standard-apply.webp)

- **Duplizieren** Sie einen mitgelieferten Standard, um ihn zu bearbeiten (mitgelieferte sind schreibgeschützt). Der Editor listet die Regeln auf (die erste zutreffende gewinnt; ziehen, nach oben oder unten schieben, duplizieren, entfernen), jeweils mit Namen je Sprache, einem Kategoriefilter und den vorgegebenen Grafiken, mit denselben Feldern wie bei einem Material. Ein Standard bringt auch seine eigenen **.pat**-Muster mit.

![Die Regeln eines Standards](shots/material-standard-editor.webp)

- **Projektgrafik als Standard speichern…** erzeugt einen Standard aus dem, was Sie an den Materialien des Projekts von Hand eingestellt haben.

![Speichern der Projektgrafik als Standard](shots/material-standard-from-project.webp)

- **Exportieren** und **Importieren…** übertragen einen Standard als Datei; die Datei **.lapinstandards** trägt ihn zusammen mit den anderen Standards des Büros.
- **Aus dem Store**: Durchsuchen Sie den Katalog nach Land und Norm; **Vorschau** zeichnet sein Referenzblatt, **Installieren** speichert ihn auf diesem Computer, **Aktualisieren** holt eine neuere Version (das Projekt ändert sich erst, wenn Sie sie verwenden), **Verwenden** bringt ihn ins Projekt und öffnet die Vorschau. **Im Store veröffentlichen…** im Editor eines Standards speichert die Dateien und öffnet die Autorenseite.

![Der Reiter Store](shots/material-standard-store.webp)

## Grafiksets je Ansichtsstil

Ein **Materialgrafik-Set** legt fest, wie Materialien in den Ansichten gezeichnet werden, die es verwenden, über das hinaus, was die Materialien selbst sagen – Beton in einer Tragwerksansicht vollflächig grau, Bekleidungen ohne Schraffur, Dämmung im Halbton. **Verwalten → Materialgrafik-Sets** listet sie auf. *Structure* und *MEP* sind mitgeliefert; erstellen Sie eigene mit **Neues Set**, **Importieren…**, **Umbenennen**, Duplizieren, Exportieren oder Löschen.

![Die Materialgrafik-Sets](shots/material-graphics-sets.webp)

Jeder Eintrag passt auf ein Material, einen Namensausdruck oder eine Kategorie und gibt Grafiken für die drei Ansichtsarten vor; der spezifischste Eintrag gewinnt. Ein Ansichtsstil nennt sein Set (**Materialgrafik** in **Ansichtsstile**), und eine Ansicht kann ein anderes oder *keines* nennen (**Ansichtseinstellungen**). Die Stile Tragwerk und TGA neuer Projekte verwenden *Structure* und *MEP*.

## Unterkategorien und Filter in Sichtbarkeit / Grafik

Klappen Sie in **Sichtbarkeit / Grafik** eine Kategorie (eine Wand) auf, um ihre **Unterkategorien** zu sehen: Kern, Bekleidungen, Dämmung, Bahnen und andere Schichten. Jede hat **Linienfarbe**, **Linienstärke**, **Füllung**, **Schnittschraffur** und **Halbton**, sodass eine Ansicht die Bekleidungen ohne Schraffur oder die Dämmung heller zeichnen kann.

![Die Unterkategorien einer Wand mit ihrer Grafik](shots/vg-subcategory-graphics.webp)

Auf der Registerkarte **Filter** setzt ein Filter ebenfalls **Schnittschraffur**, **Schnittfüllung**, **Schraffurfarbe**, **Schraffur halbtonig**, **Schnittlinie** und für Ansichten **Oberflächenschraffur** und **Oberflächenfüllung**. Der erste Filter in der Liste, der ein Element erfasst, liefert jedes Feld.

![Ein Filter, der Schraffur und Füllung ändert](shots/vg-filter-hatch.webp)

Die stärkste Stufe gewinnt: die eigene des Elements, die Filter der Ansicht, die Unterkategorie, das Grafikset der Ansicht, der Schnitt bei kleinem Maßstab, die Schicht des Wand- oder Deckentyps (ihre [Stifte nach Maßstab](walls.md#wall-types)), die Stufe des Materials, das Material und schließlich der Standard.

Um die Schraffur eines einzelnen Elements nur in einer Ansicht zu ändern (den Schraffurmaßstab eines Streifenfundaments, das Entfernen einer Ansichtsschraffur), wählen Sie es aus und verwenden **Grafiken in dieser Ansicht…** (Rechtsklick oder Eigenschaften → **Grafiken in der Ansicht**): Das ist die stärkste Stufe überhaupt. Siehe [Grafik in dieser Ansicht](views.md#graphics-in-this-view).

## Schraffurmuster

**Verwalten → Schraffurmuster** listet die mitgelieferten Muster, die Muster **Dieses Projekts** und **Meine Muster** auf. Neben **.pat importieren** und **.pat exportieren** erstellt **Neues Muster** eines aus Zahlen: Eine Linienschar besteht aus einem **Winkel**, einem **Ursprung** (x, y), einem **Delta** (x, y: der Versatz der nächsten Linie) und **Striche** (**+ Strich**, **+ Lücke**, **+ Punkt**); **Familie hinzufügen** kreuzt eine weitere. Die Vorschau und der tatsächliche Abstand aktualisieren sich beim Tippen, und **Einheiten** sowie **Maßstab** legen fest, wie es verlegt wird. **Muster erstellen** speichert es; beim Umbenennen eines Musters folgen alle Materialien, Standards, Sets und Filter, die es nennen. Ein verwendetes Muster wird nicht ohne Rückfrage gelöscht.

![Ein aus Zahlen erstelltes Muster](shots/hatch-patterns-family.webp)

Klicken Sie auf den Namen eines Musters, um es zu öffnen. Die Muster **Dieses Projekts** werden direkt an Ort und Stelle bearbeitet: Ändern Sie Winkel, Ursprung, Deltas und Striche, Namen, Beschreibung oder Einheiten und klicken Sie dann auf **Speichern**. Die mitgelieferten sind unveränderlich (ihre Felder sind ausgegraut); um eines abzuwandeln, nutzen Sie es als Ausgangspunkt für Ihr eigenes:

- **Duplizieren** (jedes Muster mit Linien oder einer Kachel, mitgeliefert oder Ihr eigenes) öffnet ein neues Muster, das als Kopie davon beginnt und *NAME-COPY* heißt; ändern Sie es und klicken Sie auf **Muster erstellen**. Vorher wird nichts gespeichert.
- **Neues Muster → Beginnen mit** tut dasselbe aus der Liste heraus: Wählen Sie das Ausgangsmuster oder *Leer* für eine Linie bei 45°.

![Ein neues Muster, begonnen auf Basis eines mitgelieferten](shots/hatch-patterns-start-from.webp)

**Löschen** (im Editor oder der Papierkorb neben einem Projektmuster in der Liste) entfernt ein Projektmuster nach Rückfrage. Ein verwendetes Muster nennt die Anzahl der Stellen, an denen es eingetragen ist: Wird es dennoch gelöscht, verlieren Materialien, Standards und Sets diese Schraffur, und gezeichnete Schraffuren übernehmen die 45°-Linien (*LINES45*); die Elemente selbst bleiben unverändert, und **Rückgängig** bringt alles in einem Schritt zurück. Die mitgelieferten Muster lassen sich nicht löschen.

### Als Schraffurmuster speichern

Zeichnen Sie das Muster mit Linien, Polylinien, Bögen und Kreisen in einer beliebigen Ansicht (einen Ziegelverband, eine Fliesenfuge), wählen Sie die Objekte aus und wählen Sie **Zeichnen → Füllung → Als Schraffurmuster speichern** (oder tippen Sie **SAVEHATCH**). Klicken Sie zwei Ecken für die Zelle an (oder <kbd>Enter</kbd> für die Begrenzung der Zeichnung), benennen Sie es und wählen Sie die Einheiten **Zeichnung** oder **Echte Größe**.

![Gezeichnete Linien als Muster speichern](shots/save-hatch.webp)

Gerade Linien und Punkte, die sich entlang der Zelle wiederholen, werden zu exakten Linienscharen, die eine **.pat**-Datei für andere Programme mitnimmt. Bögen und Kreise ergeben ein Kachelmuster, das Lapin zeichnet, DXF als Linien übernimmt und IFC als nächstliegende Schraffur abbildet.

![Das Muster befindet sich im Projekt](shots/save-hatch-result.webp)

**Im Editor öffnen** zeigt es mit seinen Linienscharen.

![Das gespeicherte Muster in der Liste](shots/hatch-patterns-saved.webp)

Siehe auch [Materialien, Texturen und Schraffuren](materials.md), [Ansichten und Schnitte](views.md) und [Zeichnen](drafting.md).
