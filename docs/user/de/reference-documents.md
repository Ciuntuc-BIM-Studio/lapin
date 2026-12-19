---
title: Referenzdokumente
order: 127
summary: Führen Sie die Dokumente, die Ihr Projekt erhält (Städtebauzertifikat bzw. Bauvorbescheid, Genehmigungen und Stellungnahmen, Grundbuchauszüge, Gutachten, Modelle von Fachplanern), in einem Register mit Ordner, Nummer, Datum und Gültigkeit sowie der Genehmigungs-Checkliste des Zertifikats.
---

Ein Projekt **empfängt** Dokumente genauso, wie es welche ausgibt: das Städtebauzertifikat (bzw. den Bauvorbescheid), die angeforderten Genehmigungen und Stellungnahmen, den Grundbuchauszug, die topografische Vermessung, das geotechnische Gutachten, die IFC-Datei eines Fachplaners. **Verwalten → Referenzdokumente…** führt sie in einem Register innerhalb des Projekts neben den Ausgaben. Nichts hier ist ein Container des ISO-19650-Ablaufs: Ein empfangenes Dokument wandert nicht von WIP nach Published, sondern besitzt seinen eigenen Status.

Das Register funktioniert in der Desktop-App und im Browser, mit oder ohne Server. Die Dokumente und ihre Dateien werden in der Projektdatei gespeichert.

![Der Ordner der Genehmigungen mit dem Abzeichen der Genehmigung](shots/reference-documents.webp)

## Das Fenster

Links befindet sich der **Ordnerbaum** mit einer Anzahl je Ordner. Die beiden Ordner ganz unten, *Ausgegebene Schriftdokumente* und *Ausgegebene Pläne*, sind ausgegraut: Sie zeigen, was das Projekt ausgegeben hat, und dort wird nichts abgelegt. In der Mitte steht die **Liste** (Typ, Titel, Aussteller, Nummer, Datum, gültig bis, Status), die Sie nach Text, Typ, Phase, Status oder *Läuft innerhalb von N Tagen ab* filtern können; klicken Sie auf einen Spaltenkopf, um zu sortieren. Rechts wird das ausgewählte Dokument angezeigt.

## Dokumente hinzufügen

**Ziehen Sie Dateien an eine beliebige Stelle im Fenster** oder nutzen Sie **Dateien hinzufügen…**. Jede Datei wird zu einem Dokument im aktuell betrachteten Ordner (oder im Ordner ihres Typs). Eine Datei, die bereits zu einem anderen Dokument gehört, wird trotzdem hinzugefügt, und das Fenster weist darauf hin. Eine Datei oberhalb der Größenbeschränkung wird nicht in der Projektdatei gespeichert (nur ihr Fingerabdruck): Das Fenster nennt sie.

**Neue Anforderung** legt ein Dokument an, das Sie angefordert, aber noch nicht erhalten haben, ohne Datei. Sobald die Datei eintrifft, hängen Sie sie an, und das Dokument wird *Erhalten*.

Ziehen Sie ein Dokument (oder mehrere bei gedrückter Strg- bzw. Cmd-Taste) auf einen Ordner, um es zu verschieben. Wenn das Projekt einen Ordner hat (Verwalten → Projekteinstellungen… → Projektordner), wird die Datei jedes Dokuments auch in `Reference/` dort in denselben Ordnern abgelegt und wandert mit dem Dokument mit.

## Das Dokument

Sein Formular enthält Titel, Typ, Aussteller, Nummer, Datum, Gültigkeit, Phasen, Rolle und Ordner sowie die Zusatzfelder seines Typs. Seine Dateien lassen sich in der Vorschau ansehen (ein PDF Seite für Seite, ein Bild direkt eingebettet), als Kopie speichern, vom Dokument trennen oder ergänzen. Eine IFC-Datei (oder eine `.ifczip`) bietet **Als Verknüpfung öffnen**: Sie wird im Projekt schreibgeschützt verknüpft geöffnet, wie bei Datei → IFC verknüpfen…. Eine Datei, die das Projekt nicht speichert (über der Größenbeschränkung, auf einem Server), wird zunächst vom Server geholt.

**Vorschlagen** liest den Text der Datei und schlägt Nummer, Datum, Aussteller, Typ und Gültigkeit vor, jeweils mit der Textstelle, aus der der Wert gelesen wurde. Sie haken an, was stimmt, und übernehmen es; ohne Sie wird nichts geschrieben. Ein Scan enthält keinen Text und erhält keinen Vorschlag. Auf dem Reiter **Dokumente** eines CDE-Servers fragt **Vorschlagen** beim Server an, der den Text nach denselben Regeln liest (ein zu alter Server meldet dies). Eine Gültigkeit, die lediglich aus der üblichen Laufzeit des Typs stammt, wird als *Richtwert* markiert: Maßgeblich sind die im Dokument geschriebenen Daten.

![Vorschlagen mit den Textstellen, aus denen jeder Wert gelesen wurde](shots/reference-suggest.webp)

Nichts wird einfach gelöscht. **Ersetzt durch…** verknüpft ein Dokument mit seinem neueren Nachfolger; **Zurückziehen…** fragt nach dem Grund und bewahrt den Eintrag auf. **Löschen…** ist für eine versehentlich hinzugefügte Datei gedacht.

## Die Checkliste des Zertifikats

Ein Dokument vom Typ *Städtebauzertifikat* (Urbanism certificate) besitzt einen Reiter **Checkliste**: die darin geforderten Genehmigungen und Gutachten. Haken Sie sie aus der Liste ab oder tragen Sie eigene ein. Verknüpfen Sie jeden Punkt mit dem Dokument, das ihn erfüllt, oder klicken Sie auf **Anfordern**, um ein angefordertes Dokument zu erzeugen und zu verknüpfen. Jeder Punkt ist *fehlend*, *angefordert*, *erhalten* oder *abgelaufen*, und die Zusammenfassung gibt an, wie viele noch fehlen.

![Die Checkliste: eine Genehmigung erhalten, eine angefordert, eine fehlend](shots/reference-checklist.webp)

Die mit Lapin mitgelieferte Liste ist ein Richtwert. Die Vorschriften und Gültigkeitsfristen liegen bei Ihnen: Lapin beansprucht niemals eine rechtliche Frist.

Die angebotene Liste ist die eigene des Projekts: **Ordner und Typen → Checkliste** bearbeitet sie. Benennen Sie einen Punkt um, weisen Sie ihm den Ordner zu, in den ein für ihn angefordertes Dokument kommt, ordnen Sie die Liste, nehmen Sie Punkte heraus, fügen Sie eigene hinzu (**Neuer Punkt**) und klicken Sie auf **Checkliste speichern**. **Richtwert-Liste** übernimmt wieder Lapins Liste. Ein Zertifikat behält die angehakten Punkte unabhängig davon, wie die Liste später geändert wird. Auf einem CDE-Server gehört die Liste dem Server und wird auf dieselbe Weise von dessen Eigentümern bearbeitet.

![Die angebotene Checkliste unter Ordner und Typen](shots/reference-checklist-offered.webp)

## Gültigkeit

Ein erhaltenes Dokument nach seinem *Gültig bis*-Datum ist **abgelaufen**; eines, das innerhalb von 30 Tagen endet, ist *bald ablaufend*. Die Statusleiste zählt sie; ein Klick öffnet das Register entsprechend gefiltert. Sind keine vorhanden, wird nichts angezeigt.

![Der Zähler in der Statusleiste](shots/reference-expiring.webp)

## Ordner und Typen

**Ordner und Typen** bearbeitet die projekteigene Kopie des Ordnerbaums (umbenennen, hinzufügen, sortieren, entfernen: ein Ordner mit Dokumenten bleibt erhalten, bis Sie diese verschieben), die Sprache, in der die Ordner auf dem Datenträger benannt werden, die Liste der Dokumenttypen samt Ordner, üblicher Gültigkeit und Zusatzfeldern sowie die Dateigröße, oberhalb derer eine Datei nicht in der Projektdatei gespeichert wird. Ein in einer rumänischen Oberfläche erstelltes Projekt startet mit rumänischen Ordnernamen.

## Ordner durchsuchen

Auf dem Desktop listet **Ordner durchsuchen**, wenn das Projekt einen Projektordner hat, die Dateien in dessen Verzeichnis `Reference/` auf, die im Register noch fehlen, samt dem Ordner und Typ, den ihr Pfad nahelegt, damit Sie sie hinzufügen können. Zudem listet es die Kopien des Registers auf, die dort fehlen oder in einem anderen Ordner liegen. Das Register ist maßgeblich: Eine auf der Festplatte fehlende Datei ist eine Warnung, niemals eine Löschung.

## In schriftlichen Dokumenten

Die Dokumente lesen das Register aus (siehe [Dokumente](documents.md#reference-documents-in-a-document)):

- **Felder** `{{ref.<type>.number}}`, `.date`, `.issuer`, `.validUntil` und `.title` liefern das neueste erhaltene Dokument eines Typs, das noch gültig ist (nach seinem eigenen Datum): `{{ref.cu.number}}` ist die Nummer des Städtebauzertifikats. Abgelaufene, ersetzte, zurückgezogene und lediglich angeforderte Dokumente werden nie gelesen. `{{ref.<type>.count}}` gibt an, wie viele gültige vorhanden sind. Daten werden in der Sprache des Dokuments geschrieben.
- **Wiederholen über** *Referenzdokumente* (`{{reference.title}}`, `.number`, `.issuer`, `.date`, `.status`, `.folderPath`, `.pages`, die Zusatzfelder des Typs…) sowie über die *Checkliste des Städtebauzertifikats* (`{{check.label}}`, `.stateText`, sowie Nummer, Datum und Aussteller des Dokuments, das ihn erfüllt).
- **Tabellen**: *Genehmigungen und Stellungnahmen* (die Checkliste des Zertifikats mit den erfüllenden Dokumenten) und *Referenzdokumente* (gefiltert nach Typ, Ordner und Status).

Das hierbei gelesene Zertifikat ist das neueste erhaltene und noch gültige Zertifikat.

![Die Liste der Genehmigungen und Stellungnahmen, aus dem Register befüllt](shots/documents-permits.webp)

## Mit einer Ausgabe mitsenden

**Verwalten → Ausgabe…** enthält **Referenzdokumente beilegen**. Haken Sie Dokumente einzeln an oder einen Ordner, um die Dokumente darin und in seinen Unterordnern anzuhaken (ein angefordertes Dokument hat keine Datei und kann nicht mitgehen; ein Ordner nimmt keine ersetzten oder zurückgezogenen mit). Ihre Dateien gehen als Kopien unter ihren eigenen Namen mit der Ausgabe mit (eine zweite Datei gleichen Namens erhält eine Nummer; der Dialog listet die Dateinamen auf, wie sie geschrieben werden, nummerierte sind markiert), werden im Übergabeschreiben (Typ `REF`, mit Nummer und Titel des Dokuments) sowie im Manifest mit ihrem SHA-256 aufgeführt. Auf einem CDE-Server sind es Dateien der Ausgabe, keine Dokumente des Registers.

![Ausgabe: das Zertifikat und der Ordner der Genehmigungen angehakt](shots/issue-references.webp)

Eine Datei oberhalb der Größenbeschränkung liegt nicht in der Projektdatei. Sie wird zuerst vom Projektserver geholt. Ohne Server wird die Kopie im Projektordner oder die Datei verwendet, aus der sie hinzugefügt wurde. Wird sie nirgends gefunden, bleibt sie aus der Ausgabe ausgeschlossen und Lapin nennt sie.

## Mit einem Server

Bei einem Projekt auf einem CDE-Server werden die Dokumente ebenfalls dort gespeichert, und der **Server ist maßgeblich**. **Probleme und Dokumente synchronisieren** (Datei → Zusammenarbeiten → Zusammenarbeiten…) holt die Dokumente des Servers ins Projekt und sendet Ihre; **Auf dem Server speichern** und **Neueste Version holen** tun dasselbe zusammen mit den Themen. Dokumente werden über ihre ID abgeglichen und Feld für Feld zusammengeführt: Haben zwei Personen dasselbe Feld geändert, bleibt der Wert der letzten Änderung erhalten, und Lapin nennt die Anzahl der Änderungen, die auf die eines anderen getroffen sind. Was andere geändert haben, wird namentlich genannt.

- Eine Datei oberhalb der Größenbeschränkung bleibt auf dem Server und nicht in Ihrer Projektdatei. Sie wird geholt, wenn Sie sie öffnen, in der Vorschau ansehen oder eine Kopie speichern.
- Das Löschen richtet sich nach den Rollen: Betrachter lesen, Bearbeiter fügen Dokumente hinzu und ändern die von ihnen hinzugefügten, Eigentümer ändern jedes Dokument, löschen Dokumente und bearbeiten Ordner und Typen. Eine vom Server abgewiesene Änderung (Ihre Rolle erlaubt sie nicht) wird zurückgesetzt und Lapin nennt den Grund.
- Dasselbe Register steht auf der Projektseite im Browser im Reiter **Dokumente** zur Verfügung, ganz ohne das Projekt zu öffnen: siehe [CDE-Server](cde-server.md). Dort öffnet sich die IFC-Datei eines Fachplaners schreibgeschützt im 3D des Browsers, allein oder verknüpft mit dem neuesten Commit des Projekts, samt dem vom Server erstellten IDS-Bericht.
