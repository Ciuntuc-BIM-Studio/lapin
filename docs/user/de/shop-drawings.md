---
title: Werkstattzeichnungen
order: 105
summary: Erstellen Sie in einem Dialog einen eigenen Plan für ein Element: Ansichten aus seinen eigenen Achsen, Gesamtabmessungen und seine Daten, stets live.
---

<!-- video shop-drawings -->

## Was eine Werkstattzeichnung ist

Eine Werkstattzeichnung ist die Zeichnung **eines einzelnen Elements**: eines Stahlstabs, eines Studio-Bauteils, einer Platte. Sie hat ihren eigenen Plan mit Schriftfeld, den von Ihnen angehakten Ansichten – gezeichnet aus den **eigenen Achsen** des Elements (X entlang des Bauteils, Y quer dazu, Z nach oben) und nicht aus denen des Projekts –, den Gesamtabmessungen des Elements sowie einer Datentabelle (Name, Material, Profil, Gewicht und Ähnliches) über dem Schriftfeld.

Jede Ansicht wird in diesem **einen Koordinatensystem** aufgenommen, sodass Vorder-, Drauf-, Seiten- und Isometrieansicht immer zusammenpassen, wie auch immer das Element im Gebäude gedreht ist. Die Achsen eines Möbelstücks sind jene, mit denen es platziert wurde: X entlang des Möbels, seine **Vorderseite** die Fläche, auf die die Vorderansicht blickt, Z nach oben. Ein Element ohne eigene Achsen (ein importiertes Element) steht aufrecht, sofern es nicht tatsächlich geneigt ist wie ein Sparren. Um es stattdessen so zu zeichnen, wie der Grundriss es sieht, wählen Sie **Achsen → Das BKS des Projekts**.

Die Zeichnung ist immer **live**. Die Ansichten sind Ansichten des Modells wie jede andere auch; wenn Sie also das Element ändern, ändert sich der Plan mit ihm; nichts ist eine Kopie.

## Eine Zeichnung erstellen

Wählen Sie **ein** Element aus, klicken Sie es mit der rechten Maustaste an und wählen Sie **Zeichnung erstellen…**, oder klicken Sie im Reiter **Werkstattzeichnung** auf **Werkstattzeichnung**. Ist nichts oder mehr als ein Element ausgewählt, bittet Lapin Sie, genau eines auszuwählen.

![Der Dialog Zeichnung erstellen: das Bauteil mit einem Kontrollkästchen auf jeder Fläche, die Schnitte, die Optionen und der Live-Plan](shots/shop-drawing-dialog.webp)

Links steht das Element selbst, vom Kern isometrisch mit seinen Achsen gezeichnet: **X** rot, **Y** grün, **Z** blau. Jede seiner sechs Flächen hat ein Kontrollkästchen: **Vorne**, **Hinten**, **Oben**, **Unten**, **Links** und **Rechts**. Haken Sie eine Fläche an, um die Ansicht dieser Fläche auf den Plan zu setzen. Das Kästchen **Isometrie** fügt die isometrische Ansicht hinzu.

Darunter sind **Schnitte** Schnitte parallel zu den Flächen. Jede Achse hat eine Schaltfläche **Hinzufügen**, und jeder hinzugefügte Schnitt besitzt einen Schieberegler entlang dieser Achse von einem Ende des Bauteils zum anderen, mit seiner Position in Millimetern vom Ursprung des Bauteils. Fügen Sie so viele hinzu, wie Sie benötigen; das Kreuz am Ende einer Zeile entfernt einen Schnitt.

Rechts legen Sie fest, wie der Plan aufgebaut wird:

- **Regel**: der Satz aus Ansichten, Bemaßungen und Schnitten, von dem die Art des Elements ausgeht. Die Regel seiner Art steht an erster Stelle; eine andere Regel füllt die Kästchen neu.
- **Maßstab**: **Auto**, oder 1:1 bis 1:100.
- **Papier**: **Auto**, oder A4 bis A0. Bei **Auto** wählt Lapin das kleinste Papierformat, auf das die Ansichten passen.
- **Projektion**: **ISO E (europäische Projektion)** ist die europäische Darstellung: Die Draufsicht steht **unter** der Vorderansicht, die Ansicht von links rechts daneben. Die **Dritte Projektion** setzt jede Ansicht auf die Seite, von der aus man blickt. Die Projektion des Projekts ist die Voreinstellung.
- **Bemaßungen**: **Gesamt** gibt Länge, Breite und Höhe des Bauteils an den Ansichten an; **Keine** lässt sie weg.
- **Achsen**: **Die eigenen Achsen des Elements** (der übliche Weg für ein Bauteil) oder **Das BKS des Projekts**: X entlang der X-Achse des BKS im Grundriss, Z nach oben, der Rahmen um das Element in diesen Achsen. Ist kein BKS festgelegt, sind das die eigenen Achsen des Grundrisses.
- **Bevorzugen**: Wenn sich beides nicht zugleich einhalten lässt, ob das gewählte Papierformat oder der Maßstab Vorrang hat.

Die **Vorschau** unter den Optionen ist der echte Plan, vom Kern bei jeder Änderung neu zusammengestellt. Darunter lesen Sie ab, welches Papierformat und welchen Maßstab er gewählt hat. Passen die Ansichten nicht darauf, weist eine Warnung darauf hin: Wählen Sie ein größeres Papier oder einen kleineren Maßstab.

Die Optionen starten aus der Regel, sodass Sie meistens sofort auf **Erstellen** klicken können.

## Der Plan

**Erstellen** erzeugt die Zeichnung in einem Schritt und öffnet ihren Plan.

![Der Plan des Bauteils: drei Ansichten, die Gesamtabmessungen und die Datentabelle über dem Schriftfeld](shots/shop-drawing-sheet.webp)

Die Ansichten sind gewöhnliche Ansichten auf einem gewöhnlichen Plan: Verschieben Sie sie, ändern Sie ihren Maßstab, bearbeiten Sie das Schriftfeld. Die Ansichten **zeigen nur ihr Element**: Der Rest des Modells wird dahinter nicht gezeichnet.

### Eine Ansicht drehen

Eine Ansicht des Bauteils (nicht die Isometrie) lässt sich auf dem Papier drehen, etwa um einen langen Stab aufrecht zu stellen. Öffnen Sie die Ansicht und klicken Sie auf den Drehpfeil in ihrer Leiste, oder klicken Sie auf dem Plan mit der rechten Maustaste auf die Ansicht und wählen Sie **Ansicht um 90° gegen den Uhrzeigersinn drehen**, **Ansicht um 90° im Uhrzeigersinn drehen**, **Ansicht um 180° drehen** oder **Ansicht um einen Winkel drehen…**; **Ansicht nicht gedreht** dreht sie zurück. Bei geöffneter Ansicht fragt auch der Befehl **PLAN** nach dem Winkel. Die Ansicht dreht sich auf dem Bildschirm, auf dem Plan, im PDF und im DXF samt ihren Bemaßungen, und der Plan wird darum neu angeordnet. Die Drehung bleibt beim Aktualisieren der Zeichnung erhalten.

### Schnittmarkierungen

Die von einer Zeichnung erzeugten Schnitte werden nur in den eigenen Ansichten der Zeichnung markiert, niemals in den Grundrissen des Projekts. Um einen Schnitt anderswo anzuzeigen, wählen Sie ihn aus und stellen Sie in seinen Eigenschaften **Markierung gezeigt in** auf **alle**.

## Stahlstäbe: Löcher, Ausklinkungen und schräge Enden

Ein Stahlstab (ein Stab oder ein Stahlträger bzw. eine Stahlstütze) wird nach der Regel **Stahlstab** gezeichnet: Vorder- und Draufsicht, eine Isometrie und seine **Bearbeitungen** bemaßt. Ein Stahlblech wird nach der Regel **Stahlblech** gezeichnet: seine Fläche und seine Kante.

- **Löcher**, die frontal gesehen werden, werden in Gruppen bemaßt: eine Maßkette vom Stabende über das erste und letzte Loch jeder Gruppe bis zum anderen Ende, eine Gruppe gleicher Teilung als **4×80 = 320** geschrieben; darüber die **Ordinaten** jedes Lochs vom Stabanfang aus; links die Lage der Lochreihen quer über den Stab; neben jeder Gruppe deren Anzahl und Durchmesser (**5× Ø22**).
- Eine **Ausklinkung** (ein abgesetztes Ende) erhält ihre Länge und Tiefe, und **Schnitte durch die Ausklinkungen** fügt einen Schnitt durch die Mitte jeder Ausklinkung hinzu.
- Ein **schräg geschnittenes Ende** zeigt seinen Winkel in der Ansicht, die ihn sieht: um die Seite in der Vorderansicht, um die Hochachse in der Draufsicht.

Wählen Sie **Bemaßungen → Bearbeitungen (Löcher, Ausklinkungen)** für ein beliebiges Element; das einfache **Gesamt** gibt nur Länge und Höhe an. Die Löcher eines Blechs und eines Studio-Bauteils werden aus seinem Körper ermittelt.

Löcher werden mit dem Befehl `steel.addHoles` (Position, Anzahl, Teilung, Durchmesser, durch den Steg oder einen Flansch) aus Python oder dem Assistenten als Reihe gebohrt; die Löcher einer SDNF-Datei kommen mit ihren Stäben herein.

Die Bemaßungen werden bei jedem Zeichnen der Ansicht neu ermittelt, folgen dem Stab also automatisch: Bohren Sie ein Loch an anderer Stelle oder verlängern Sie den Stab, passt sich der Plan an. Eine von Ihnen verschobene Maßkette bleibt dort, wo Sie sie hingelegt haben, wenn sich der Stab ändert (`drawing.moveDimension`).

## Positionsnummern: gleiche Bauteile

Gleiche Bauteile teilen sich eine **Positionsnummer** (P12, C3, PL4…), und eine Zeichnung gibt an, wie viele es davon gibt. Zwei Bauteile sind gleich, wenn sie in ihren eigenen Achsen auf einen halben Millimeter genau dieselbe Form, dasselbe Material und dieselbe Oberfläche haben, wie auch immer sie im Gebäude liegen: Eine gedrehte oder verschobene Kopie oder ein vom anderen Ende her gezeichneter Stab ist dasselbe Bauteil. Ein **Spiegelbild** ist es nicht: Es erhält eine eigene Positionsnummer.

**Beschriften → Bauteile nummerieren** nummeriert die Stahlbauteile des Projekts und jedes Bauteil mit einer Werkstattzeichnung; **Zeichnung erstellen…** nummeriert sein Bauteil selbstständig. Die Plannummer ist die Positionsnummer, der Planname Art und Positionsnummer des Bauteils, und die Datentabelle zeigt die Positionsnummer und die **Anzahl**. Beschriftungen, Bauteillisten und Filter lesen sie als die Felder `{mark}` und `{qty}`.

Einmal vergebene Positionsnummern verschieben sich nicht, wie die IDs der Bauteile:

- eine neue Bauteilart erhält die nächste Nummer ihres Präfixes (die größten Bauteile zuerst);
- ein bearbeitetes Bauteil behält seine Positionsnummer, wenn es das einzige seiner Art war; gehören weitere Bauteile zu dieser Nummer, erhält das bearbeitete eine neue Positionsnummer und die übrigen behalten ihre;
- sobald der Plan eines Bauteils in einer Planübergabe ausgegeben wurde, ist seine Positionsnummer **eingefroren**: ein bearbeitetes Bauteil erhält eine neue Nummer;
- eine Positionsnummer, deren Bauteile alle gelöscht wurden, bleibt frei, bis Sie neu nummerieren (der Befehl `marks.renumber`, den in einer geteilten Sitzung nur der Host ausführen kann).

Ein erstmals nummeriertes Stahlprojekt behält die Positionsnummern, die seine Stahlstabliste gezeigt hat (C1, R1, P1…), außer dort, wo eine Nummer dort Spiegelbilder zusammenfasste: Das zweite erhält eine neue Nummer.

Welche Seite eines Bauteils seine Vorderseite ist, wird aus dem Bauteil ermittelt; um sie für alle Bauteile derselben Positionsnummer zu drehen, verwenden Sie `marks.setFrame` (eine Vierteldrehung um die Höhe oder auf den Kopf gestellt). Dies wird an der Positionsnummer gespeichert, niemals am Bauteil selbst, sodass ein Bauteil aus einer IFC-Datei nie verändert wird.

## Erneut erstellen

Öffnen Sie **Zeichnung erstellen…** am selben Element, lautet die Schaltfläche **Aktualisieren**. Beim Aktualisieren bleiben der Plan, seine Ansichten und Ihre eigenen Bearbeitungen darin erhalten (eine umbenannte Ansicht, eine in einer Ansicht gezeichnete Linie oder Notiz, darin ausgeblendete Elemente); die Ansichten werden auf dem Plan neu angeordnet. Ein einziges **Rückgängig** entfernt die gesamte Zeichnung: den Plan, seine Ansichten und die Zeichnung selbst.

> Zeichnungen von Baugruppen mit Stückliste sowie aller Bauteile des Projekts auf einmal folgen in einer späteren Version.
