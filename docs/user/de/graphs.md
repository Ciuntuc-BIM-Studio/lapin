---
title: Visuelle Graphen
order: 128
summary: Knoten zu einer Vorschrift verdrahten — Zahlen, Listen, Punkte und die eigenen Befehle der Werkzeuge — das Ergebnis als Vorschaugeist sehen und in einem Rückgängig-Schritt backen.
---

<!-- video twisted-tower -->

## Was ein Graph ist

Ein **Graph** ist eine Vorschrift, gezeichnet aus Kästen und Drähten. Jeder Kasten ist ein **Knoten**: eine Zahl, eine Zahlenreihe, ein Punkt, eine Summe oder eines der Werkzeuge selbst (Wand, Decke, Stütze… jeder Befehl Ihrer Edition). Drähte leiten das, was ein Knoten ausgibt, in einen anderen. Lapin wertet den Graphen aus, während Sie ihn ändern, und zeigt in den Grundrissen und in der 3D-Ansicht als **Vorschaugeist**, was er erzeugen würde; nichts wird tatsächlich erstellt, bevor Sie **Erzeugen** drücken, und dann ist es ein einziger Rückgängig-Schritt.

Graphen erfordern kein Programmieren und kein Python: Lapins Engine wertet sie aus, in der Desktop-App wie in Lapin für den Browser gleichermaßen. Sie werden mit dem Projekt gespeichert.

## Das Graphen-Bedienfeld

Öffnen Sie **Ansicht → Graphen** oder die Schaltfläche **Graphen** in der Schnellwerkzeug-Leiste am linken Fensterrand (nach den neun nummerierten Werkzeugen; **Schnellwerkzeuge zurücksetzen** holt sie zurück, wenn Sie Ihre eigene Leiste eingerichtet haben). Das Bedienfeld öffnet sich neben der Ansicht: Ziehen Sie die Trennlinie dazwischen, um die Breite aufzuteilen. Auf dem Desktop können Sie die Registerkarte **Graphen** aus dem Fenster ziehen (oder die Fensterschaltfläche neben den Reitern drücken), um dem Bedienfeld ein eigenes Fenster zu geben, das frei schwebt oder auf einem zweiten Bildschirm liegt; der Vorschaugeist erscheint weiterhin im Hauptfenster.

![Ein Graph, der eine Reihe von Wänden erzeugt: das Bedienfeld neben dem Grundriss, die Wände als Vorschaugeist](shots/graphs-panel.webp)

- **Oben**: die Graphen des Projekts, **Neuer Graph**, der Name des Graphen (tippen zum Umbenennen), **Graph löschen**, das Auge zum Ein- oder Ausblenden des Vorschaugeists und **Erzeugen**.
- **Die Zeichenfläche**: Doppelklick auf eine leere Stelle fügt einen Knoten hinzu: Tippen Sie ein paar Buchstaben (`wall`, `range`, `point`) und drücken Sie **Enter**. Ziehen Sie von einem Ausgang (rechte Seite eines Knotens) zu einem Eingang (linke Seite), um sie zu verdrahten. Ziehen Sie einen Knoten an seinem Titel; Umschalt-Klick wählt weitere aus, oder ziehen Sie einen Rahmen um sie; **Entf** entfernt sie. Das Mausrad zoomt, die mittlere Maustaste (oder **Leertaste** und Ziehen) verschiebt die Zeichenfläche. Der Graph passt sich beim Öffnen und beim Ändern der Bedienfeldgröße an die Zeichenfläche an, bis Sie selbst zoomen oder verschieben; die Schaltfläche **Einpassen** in der Ecke der Zeichenfläche (oder **F** oder **Pos1**) passt ihn wieder ein. Zahlen werden mit Dezimalpunkt geschrieben, wie die Knoten sie anzeigen; ein eingetipptes Dezimalkomma wird ebenfalls gelesen.
- **Der Inspektor** rechts: die Eingänge des ausgewählten Knotens ohne Draht (einen Wert eintippen), was er ausgibt und warum er fehlgeschlagen ist, falls er fehlschlug.

Jede Änderung ist ein einzelner Rückgängig-Schritt: **Strg+Z** macht einen hinzugefügten, verschobenen oder verdrahteten Knoten genauso rückgängig wie eine Wand.

## Anschlüsse und Listen

Anschlüsse sind nach dem eingefärbt, was sie tragen: Zahlen blau, Texte bernsteinfarben, Punkte grün, Elemente violett, Listen grau. Ein Draht zwischen Arten, die nicht zusammenpassen, wird mit Begründung abgewiesen.

Es gibt keine Datenbäume. Eine **Liste**, die in einen Eingang für einen Einzelwert verdrahtet wird, führt den Knoten einmal für jedes Element aus: Eine **Reihe** aus drei Zahlen im X-Eingang eines **Punkts** ergibt drei Punkte, und drei Punkte im Start-Eingang einer **Wand** ergeben drei Wände. Mehrere Listen laufen nebeneinander her; eine kürzere Liste wiederholt ihr letztes Element. Ein Draht, der eine Liste trägt, wird dicker gezeichnet, mit der Anzahl der Elemente darauf. Manche Eingänge nehmen stattdessen die ganze Liste an (**Anzahl**, **Summe**, **Listeneintrag**, **Polylinie**). Der Listeneingang eines Werkzeugs (die Elemente, auf denen **Einzelfundamente unter Stützen** arbeitet, die Punkte einer Decke) nimmt die gesamte Liste in einem Lauf an; eine Liste von Listen führt es einmal für jede Liste aus, und genauso eine Liste von Polylinien in den Punkten einer Decke: eine Decke für jeden Umriss.

Der Knoten eines Werkzeugs nimmt dieselben Eingänge wie sein Befehl: Eine **Wand** hat die Punkte **Start** und **Ende**, eine Höhe, ein Geschoss, einen Typ. Seine Ausgänge sind **Erzeugte Elemente** und **Ergebnis** (was der Befehl geantwortet hat).

## Listen-Knoten

Neben **Bereich**, **Reihe**, **Anzahl**, **Listeneintrag**, **Umkehren**, **Abflachen**, **Summe**, **Kleinster und größter** und **Filtern** enthält die Gruppe **Listen**:

- **Liste**: eine Liste, die Sie eintippen, ihre Elemente durch Semikolons getrennt oder jeweils in einer eigenen Zeile: `3; 4,5; 6`. Ein Dezimalkomma oder -punkt ist beides möglich. **Art** **Auto** ergibt Zahlen, wenn jedes Element eine Zahl ist, sonst Texte; **Zahlen** sagt, welches Element keine Zahl ist; **Texte** belässt alles als Text.
- **Listen verbinden**: die in A, B, C und D verdrahteten Listen hintereinander. Ein einzelner Wert zählt als Liste der Länge eins, sodass dies auch wenige Werte zu einer Liste sammelt; ein leer gelassener Eingang wird ausgelassen.
- **Sortieren**: Zahlen nach Größe, Texte alphabetisch, mit den darin enthaltenen Zahlen nach Größe (W2 vor W10, unabhängig von Groß-/Kleinschreibung). Verdrahten Sie eine weitere Liste in **Nach**, um nach deren Werten Platz für Platz zu sortieren: die Wände einer Klasse nach ihrer Höhe (**Eigenschaft** `height` in Nach). **Absteigend** dreht die Reihenfolge um. Gleiche Werte behalten ihre Reihenfolge; ein leeres Element geht ans Ende. **Reihenfolge** gibt an, wo jedes Element stand, ab 0.
- **Teil einer Liste**: **Anzahl** Elemente ab **Start** (ab 0). Ein negativer Start zählt vom Ende; ohne Anzahl wird alles bis zum Ende genommen. Die ersten drei: Start 0, Anzahl 3; die letzten drei: Start -3.
- **Eindeutig**: jeden Wert einmal, in der Reihenfolge des ersten Auftretens, und **Wie oft** jeder vorkam. Zahlen, die ein Milliardstel oder weniger auseinander liegen, sind gleich, Punkte ebenfalls; Texte werden wie geschrieben verglichen (Groß-/Kleinschreibung zählt), und die Zahl 1 ist nicht der Text „1“.
- **Jeder mit jedem**: jedes Paar aus einem Element von A und einem Element von B. Seine Ausgänge A und B sind so lang wie die Paare (die Elemente von A jeweils wiederholt, die von B immer wieder von vorn), sodass der nächste Knoten, mit beiden gespeist, einmal für jedes Paar läuft: eine **Liste** von X-Werten und eine von Y-Werten in Jedes mit jedem, dann in einen **Punkt**, ergeben einen Punkt an jedem Kreuzungspunkt. Höchstens 10.000 Paare.

## Geometrie-Knoten

Die Gruppe **Geometrie** erzeugt Punkte und einfache Formen: **Punkt**, **Koordinaten des Punkts**, **Punkt verschieben**, **Abstand**, **Linie teilen**, **Punktraster**, **Punkte auf einem Kreis**, **Linie**, **Polylinie**, **Rechteck** und **Ecken**, sowie diese, die Punkte und Polylinien verändern:

- **Drehen**: Punkte oder Polylinien um die Senkrechte durch das **Zentrum** um den **Winkel** in Grad gedreht, gegen den Uhrzeigersinn (ohne Zentrum: der Ursprung). Eine Liste von Winkeln und ein Umriss ergeben einen gedrehten Umriss je Winkel; eine Liste von Umrissen und eine Liste von Winkeln drehen jeden Umriss um seinen eigenen Winkel.
- **Skalieren**: Punkte oder Polylinien um das **Zentrum** mit dem **Faktor** vergrößert oder verkleinert (2 verdoppelt sie, 0,5 halbiert sie; ohne Zentrum: der Ursprung). Ein **Z-Faktor** skaliert, wenn angegeben, die Höhen getrennt vom Grundriss.
- **Zentrum**: die Mitte des umschließenden Kastens um die gegebenen Punkte oder Polylinien, alle zusammen: die Mitte eines Rechtecks, der Punkt, um den es gedreht oder skaliert wird.
- **Punkte auf einem Kreis** hat einen **Startwinkel** in Grad: wo sein erster Punkt liegt, gegen den Uhrzeigersinn von X aus gezählt (0, die Vorgabe, legt ihn entlang X).

## Ein gedrehter Turm

Der Klassiker: Geschossdecken aus einer Zahlenreihe, jede etwas weiter gedreht als die darunter, auf Wunsch verjüngt, mit Schiebereglern für die Geschosse, ihre Höhe, die Drehung und die Größe.


1. Fünf Eingabeknoten: **Ganzzahl** „Geschosse“ (12), **Zahl** „Geschosshöhe“ (3,2 Meter), **Zahl** „Gesamtdrehung“ (90 Grad), **Zahl** „Breite“ (24 Meter), **Zahl** „Verjüngung“ (0,7: die Größe des obersten Geschosses, wobei die des untersten 1 ist).
2. **Reihe** „Ebenen“: Start ← Geschosshöhe, Schritt ← Geschosshöhe, Anzahl ← eine **Formel** `a - 1` aus Geschosse. Dann der Werkzeugknoten **Neues Geschoss**: Höhe ← Ebenen, Geschosshöhe ← Geschosshöhe. Er legt ein Geschoss auf jeder Ebene über dem Erdgeschoss an. Ein neues Projekt hat bereits sein Geschoss auf Höhe 0, das die erste Decke trägt: ein Knoten **Geschosse**, ein **Vergleich** (seine Höhen `=` 0) und ein **Filter** greifen es heraus, und **Listen verbinden** stellt es vor die neuen Geschosse.
3. **Rechteck**: Breite und Tiefe ← Breite. **Zentrum** ← der Umriss des Rechtecks: der Punkt, um den sich die Geschosse drehen.
4. Die Drehungen: eine **Formel** `a / max(b - 1, 1)`, a ← Gesamtdrehung, b ← Geschosse (das oberste Geschoss dreht die volle Drehung); eine **Reihe** „Drehungen“: Start 0, Schritt ← Formel, Anzahl ← Geschosse.
5. Die Größen: eine **Formel** `(a - 1) / max(b - 1, 1)`, a ← Verjüngung, b ← Geschosse; eine **Reihe** „Größen“: Start 1, Schritt ← Formel, Anzahl ← Geschosse.
6. **Skalieren**: Punkte oder Polylinie ← der Umriss des Rechtecks, Zentrum ← Zentrum, Faktor ← Größen. Dann **Drehen**: Punkte oder Polylinie ← Skalieren, Zentrum ← Zentrum, Winkel ← Drehungen: ein Umriss je Geschoss, jeder gedreht und skaliert.
7. Der Werkzeugknoten **Decke**: Punkte ← Drehen, Geschoss ← die verbundenen Geschosse. Eine Decke auf jedem Geschoss, die erste auf dem Erdgeschoss.
8. Stützen, wenn Sie möchten: ein **Skalieren** mit Faktor 0,85 der gedrehten Umrisse um das Zentrum, die Punkte seiner **Ecken** in den Punkt einer **Stütze**, Geschoss ← die verbundenen Geschosse, Drehung ← Drehungen.

Machen Sie ihn zu einem Werkzeug (**In Meine Werkzeuge zeigen**), geben Sie den fünf Eingaben ein Minimum und ein Maximum, und die Schieberegler der Palette drehen und verjüngen den Turm, während Sie sie ziehen; **Erzeugen** erstellt die Geschosse, Decken und Stützen in einem Rückgängig-Schritt. Dreißig Geschosse mit ihren Stützen zeigen die Vorschau in etwa einer Drittelsekunde.

## Beispiele

**Neu aus einem Beispiel…**, neben **Neuer Graph** (und im leeren Bedienfeld), listet die mit Lapin gelieferten Graphen auf, jeweils mit einer Zeile darüber, was sie erzeugen. Wählen Sie einen aus, wird eine Kopie unter einem noch freien Namen im Projekt gespeichert und eingepasst auf der Zeichenfläche geöffnet: Ändern Sie ihn, drücken Sie **Erzeugen** oder öffnen Sie seine Palette. Die Kopie gehört Ihnen; das Beispiel selbst ändert sich nie, und das Projekt gehört wie jeder Graph dem Host.

- **Gedrehter Turm**: der obige, fertig eingerichtet: Geschosse, Höhe, Drehung, Breite und Verjüngung als Schieberegler; er erstellt die Geschosse, auf jedem eine Decke und vier Stützen auf jeder Decke, die erste Decke auf dem Erdgeschoss des Projekts.
- **Stützen auf einem Raster**: ein **Punktraster** in eine **Stütze**; wie viele Stützen in jeder Richtung und ihr Abstand als Schieberegler.
- **Wände um ein Rechteck**: die **Ecken** eines **Rechtecks** in Start und Ende einer **Wand**; Breite und Tiefe als Schieberegler.

## Das Modell auslesen

Die Gruppe **Modell** liest die von Ihnen ausgewählten Elemente (**Gewählte Elemente** und **Auswahl verwenden**, oder **Elemente einer Klasse**) als Referenzen aus. Jeder Knoten nimmt ein Element oder eine Liste davon; ein Element falscher Art schlägt an seinem eigenen Eintrag fehl und nennt den Grund, die übrigen werden gelesen. Das Modell wird so ausgelesen, wie es jetzt ist: Verschieben Sie eine Wand, bewegt sich auch die Vorschau dessen, was der Graph daraus erzeugt. Kurven kommen nach derselben Regel wie jede Kurve in Lapin als Punkte (keine Sehne weicht mehr als einen Millimeter ab).

- **Achse**: die Achse einer Wand (auch einer gekrümmten), eines Balkens, eines Streifenfundaments oder eines Geländers, oder jede Achse eines Rasters, als Polylinie, mit **Start** und **Ende**. Die einer Wand an ihrem Fuß, die eines Balkens an seiner Oberkante.
- **Umriss**: der geschlossene Umriss einer Decke, eines Raums, eines Dachs oder einer Grundstückszone (einer Bepflanzung) auf seiner Höhe und seine **Ecken**.
- **Position**: wo eine Stütze, ein Einzelfundament, ein Möbelstück, eine Tür oder ein Fenster steht, und seine **Drehung** in Grad. Eine Tür oder ein Fenster liegt auf der Achse seiner Wand, auf Höhe seiner Brüstung bzw. Schwelle.
- **Umgebender Quader**: der Kasten um den Körper eines beliebigen Elements, wie Lapin ihn aufbaut: seine unterste und oberste Ecke, sein Zentrum, seine Größe entlang X und Y und seine Höhe.
- **Zeichnungsgeometrie**: eine Linie, Polylinie, ein Rechteck, Bogen oder Kreis, gezeichnet mit den Zeichenwerkzeugen, oder die Linienzeichnung einer importierten DXF im Modell: auf der Höhe ihrer Ansicht (die eines Grundrisses auf der Höhe seines Geschosses), Bögen und Kreise als Punkte. Sie liefert die **Linie**, ihre **Punkte**, **Start**, **Ende** und das **Zentrum** eines Bogens oder Kreises. Wählen Sie die Formen im Grundriss aus, drücken Sie **Auswahl verwenden** an einem Knoten Ausgewählte Elemente und verdrahten Sie ihn: Eine gezeichnete Polylinie in **Ecken**, dann deren Segmentanfänge und -enden in eine **Wand**, erzeugt entlang jeder Seite eine Wand; eine gezeichnete Linie in **Linie teilen**, dann in eine **Stütze**, setzt Stützen an ihren Teilungspunkten.

## Ein Graph als Werkzeug

Ein Graph kann ein eigenes Werkzeug sein: Seine Eingaben werden zu den Feldern einer kleinen **Palette**, die ihn ohne die Zeichenfläche auswertet und bäckt, in der Desktop-App wie in Lapin für den Browser gleichermaßen.

![Die Wandreihe als Werkzeug: ihre Palette mit Anzahl und Höhe der Wände, den erstellten Wänden und dem Vorschaugeist im Grundriss](shots/graphs-palette.webp)

- **Als Werkzeug einrichten**: Klicken Sie auf eine leere Stelle der Zeichenfläche und haken Sie im Inspektor unter **Der Graph als Werkzeug** **In Meine Werkzeuge zeigen** an. Seine Schaltfläche wandert in **Meine Werkzeuge**, in die Gruppe **Graphen**, sofern Sie keine andere benennen, mit dem Namen, den Sie vergeben (sonst der des Graphen), einem Symbol (`wall`, `grid`, `star`… oder einem Buchstaben) und einer QuickInfo. Die Paletten-Schaltfläche über der Zeichenfläche öffnet die Palette ebenfalls.
- **Die Felder** sind die Eingabeknoten des Graphen: **Zahl** (mit ihrer Einheit, Meter oder Grad; mit **Minimum** und **Maximum** erhält sie einen Schieberegler), **Ganzzahl**, **Text**, **Ja oder nein**, **Auswahl**, **Gewählte Elemente** (mit **Auswahl verwenden**), **Geschoss** (das der Ansicht, sofern keines gewählt ist) und **Ein Typ** (ein Wandtyp, ein Deckentyp… für den Typ eines Werkzeugs). Wählen Sie einen Eingabeknoten aus und stellen Sie unter **In der Palette** ein, ob er dort erscheint, seine Beschriftung, seine **Reihenfolge** (die ohne Angabe folgen von oben nach unten wie auf der Zeichenfläche) sowie Minimum, Maximum und Schrittweite einer Zahl.
- **Was er ausgibt**: Jeder **Wert anzeigen**-Knoten zeigt seinen Wert in der Palette unter den Feldern; haken Sie **Seine Werte in der Palette zeigen** bei jedem anderen Knoten an (etwa einer **Anzahl** der erstellten Wände oder einer **Summe** der Längen), um ihn ebenfalls anzuzeigen. Eine Liste zeigt ihre ersten Elemente und die Gesamtzahl, eine Liste von Listen als kleine Tabelle.
- **Verwendung**: Ändern Sie ein Feld, folgt der Vorschaugeist sofort, während das Modell unberührt bleibt. Lassen Sie es los (Schieberegler loslassen, **Enter** drücken, Kästchen anhaken, auswählen), wird der Wert in den Graphen geschrieben: ein Rückgängig-Schritt, und die Zeichenfläche zeigt ihn ebenfalls. **Erzeugen** erstellt das, was der Vorschaugeist zeigt, in einem Rückgängig-Schritt.

- **Palettenwerte**, unter **Der Graph als Werkzeug**, legt fest, wem die Werte gehören:
  - **Gemeinsam** (Vorgabe): Was Sie in der Palette loslassen, wird wie oben in den Graphen geschrieben. Die Werte gehören zum Graphen und werden mit dem Projekt gespeichert: Ein Kollege, der es öffnet, erhält dasselbe Werkzeug, dieselben Felder und die zuletzt verwendeten Werte.
  - **Für jeden Benutzer eigene**: Die Werte des Graphen sind nur die Vorgaben. Was Sie in der Palette ändern, wird auf Ihrem Computer für dieses Projekt und diesen Graphen gespeichert und niemals in den Graphen geschrieben; ein Kollege sieht die Werte des Graphen oder seine eigenen. Ein kleiner Punkt neben einem Feld markiert einen eigenen Wert von Ihnen, der von dem des Graphen abweicht. Der Vorschaugeist und **Erzeugen** verwenden Ihre Werte, und Backen erstellt nur die Elemente: Der Graph bleibt, wie er war, und der Rückgängig-Schritt heißt weiterhin „Graph backen“. **Auf die Werte des Graphen zurücksetzen** verwirft Ihre; **Als Werte des Graphen speichern** schreibt sie für alle in den Graphen, in einem Rückgängig-Schritt. Ein eigener Wert von Ihnen, der nicht mehr passt (sein Eingabeknoten wurde gelöscht oder geändert, eine Auswahlmöglichkeit wird nicht mehr angeboten, eine Zahl liegt außerhalb ihres Minimums und Maximums, ein Geschoss oder Typ ist verschwunden), weicht dem Wert des Graphen.

In einer geteilten Sitzung erhalten Gäste keine Palette, ebenso wie sie keinen Graphen erhalten.

## Gruppen

Wählen Sie einige Knoten aus und drücken Sie **G** (oder die Gruppieren-Schaltfläche in der Ecke der Zeichenfläche), um sie zu einem einzigen Knoten zusammenzufassen: einer **Gruppe**. Ihre Eingänge sind die Drähte, die von außen in die Knoten führten, ihre Ausgänge jene, die sie verließen; der Graph berechnet genau dasselbe. Wählen Sie die Gruppe aus und drücken Sie **Gruppe auflösen** im Inspektor, um ihre Knoten dort zurückzubekommen, wo die Gruppe steht. Die Eingabeknoten innerhalb einer Gruppe bleiben Felder der Palette.

## Fehler

Ein Knoten, der fehlschlägt, wird rot und nennt im Inspektor (und beim Überfahren mit dem Mauszeiger) den Grund: eine Wand ohne Länge, eine Division durch null. Die nachfolgenden Knoten geben an, welchem Eingang ein Wert fehlt; der Rest des Graphen wird dennoch ausgewertet. Wenn nur einige Elemente einer Liste fehlschlagen, wird der Knoten bernsteinfarben und nennt wie viele.

## Meldungen

Unter der Zeichenfläche listet eine Leiste namens Meldungen auf, was die letzte Auswertung gefunden hat: jeden Knoten, der fehlgeschlagen ist oder gewarnt hat, mit seinem Namen und dem Grund; Knoten, die ohne Eingabe blieben, weil ein Eingang vor ihnen fehlgeschlagen ist; die Grenzen, die der Graph erreicht hat; sowie eine Zeile mit der Anzahl der ausgeführten Befehle und der benötigten Zeit. Öffnen Sie sie mit ihrem Pfeil, filtern Sie nach Fehlern, Warnungen oder Allen, kopieren Sie die Zeilen als Klartext oder leeren Sie sie. Klicken Sie auf eine Zeile, um ihren Knoten auszuwählen und in die Mitte der Zeichenfläche zu holen. Jede Auswertung ersetzt die Zeilen der vorherigen, sodass das Bearbeiten die Liste niemals überflutet; Backen fügt seine eigene Zeile hinzu, wie viele Elemente es in einem Rückgängig-Schritt erstellt hat oder warum es verweigert wurde. Eingeklappt ist die Leiste eine einzige Zeile mit der neuesten Meldung und der Fehlerzahl. Ihre Höhe und ob sie geöffnet ist werden gespeichert. Gäste haben kein Graphen-Bedienfeld, sodass sich für sie nichts ändert.

## Backen

**Erzeugen** erstellt das, was der Vorschaugeist zeigt, in einem Rückgängig-Schritt namens **Graph erzeugen**. Schlägt einer der Werkzeugknoten fehl, wird nichts erstellt, und Lapin nennt den fehlgeschlagenen Knoten. Nach dem Backen wird der Vorschaugeist ausgeblendet (das Auge zeigt ihn wieder an).

![Die gebackene Wandreihe: drei Wände, ein Rückgängig-Schritt](shots/graphs-baked.webp)

Backen Sie nach einer Änderung erneut, erstellt der Graph neue Elemente; die zuvor erstellten bleiben, wie sie sind (ein Graph, der seine Elemente aktuell hält, ist geplant).

## Gut zu wissen

- Ein Graph führt keinen Code aus und kann keine Dateien lesen oder schreiben: Werkzeuge, die Projekte importieren, exportieren oder öffnen, werden nicht als Knoten angeboten.
- Ein Graph wird höchstens 5 Sekunden lang ausgewertet und führt auf einmal höchstens 2.000 Befehle aus; eine Liste fasst höchstens 10.000 Elemente.
- In einer geteilten Sitzung gehören Graphen wie Skripte dem Host: Ein Gast kann sie nicht öffnen, in der Vorschau anzeigen, backen, umbenennen oder löschen; sein Graphen-Bedienfeld weist darauf hin.
