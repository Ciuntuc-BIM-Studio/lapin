---
title: Arbeiten auf einem CDE-Server
order: 126
summary: Melden Sie sich am CDE-Server Ihres Büros (Atrium Server, etwa cde.lapinbim.com) an, klonen Sie ein Projekt, speichern Sie Ihre Arbeit auf den Server und holen Sie die Arbeit der anderen, halten Sie Anmerkungen synchron, verbinden Sie einen KI-Client über die Serveradresse oder ein Zugriffstoken und verwalten Sie als Administrator Konten und Projekte.
---

Ein CDE-Server hält die Projekte Ihres Büros an einem Ort: jeden Speicherstand mit Autor und Notiz, die Versionen und Ausgabestände, die Mitglieder jedes Projekts samt ihren Rollen sowie die Anmerkungen (BCF-Themen), auf die alle antworten. Lapin arbeitet damit sowohl in der Desktop-App als auch im Browser. Der firmeneigene Server liegt unter **cde.lapinbim.com**; Ihr Büro kann mit dem kostenlosen Atrium Server auch einen eigenen betreiben.

Es gibt keine Selbstregistrierung: Der Administrator des Servers legt Ihr Konto an und gibt Ihnen ein erstes Passwort, das Sie nach der Anmeldung ändern.

## Anmelden

**Im Browser** öffnen Sie die Adresse des Servers. Der Startbildschirm fragt nach Ihrer E-Mail-Adresse und Ihrem Passwort. Beim Schließen des Tabs werden Sie abgemeldet; ein Neuladen hält Sie angemeldet.

**Auf dem Desktop** öffnen Sie **Datei → Zusammenarbeiten → Zusammenarbeiten…**, wählen **Server**, geben die Adresse des Servers ein und melden sich an. Wenn der Server es anbietet, öffnet **Mit dem Browser anmelden** die eigene Anmeldeseite des Servers in Ihrem Browser: Prüfen Sie, ob die Adresszeile Ihren Server zeigt, melden Sie sich dort an und erlauben Sie Lapin den Zugriff; das Passwort wird auf der Seite des Servers eingegeben und erreicht Lapin nie, und Lapin fährt von selbst fort, sobald der Browser zurückkehrt (**Abbrechen** beendet das Warten). Das Formular für E-Mail und Passwort bleibt daneben verfügbar. Die App merkt sich die Anmeldung für das nächste Mal auf diesem Rechner, niemals im Projekt.

Angemeldet legt **Passwort ändern…** Ihr eigenes Passwort fest; Ihre übrigen Anmeldungen werden beendet.

## Projekte und ihre Seiten

Im Browser listet der Startbildschirm die Projekte auf, in denen Sie Mitglied sind, mit Ihrer Rolle in jedem Projekt:

- ein **Betrachter** sieht sich alles an, behält Kopien und kommentiert Anmerkungen;
- ein **Bearbeiter** speichert außerdem auf den Server und erstellt und ändert Anmerkungen;
- ein **Eigentümer** darf alles und verwaltet Mitglieder und Regeln des Projekts.

Eine Projektseite zeigt den Verlauf seiner Hauptlinie (wer wann mit welcher Notiz gespeichert hat sowie die aus jedem Stand erzeugten Versionen und Ausgabestände), die laufenden Zweige, die **Aktivität**, die **Mitglieder** und die **Regeln**.

Auf dem Desktop zeigt **Datei → Zusammenarbeiten → Zusammenarbeiten…** die Veröffentlichung, die Aktivität und die Regeln des Projekts, mit dem die Datei verbunden ist.

Ein **Ausgabestand** ist eine mit **Verwalten → Ausgabe…** erstellte Ausgabe (ihre Revision, ihr Status, Container und ihre Dateien), sobald sie auf dem Server liegt; sie ändert sich danach nicht mehr.

**Aktivität** listet – neueste Einträge zuerst – die Speicherungen auf dem Server, die Versionen und Ausgabestände, die Einreichungen samt Entscheidungen sowie jede Änderung an einer Anmerkung: wer sie erstellt, kommentiert, ihren Status geändert oder sie zugewiesen hat. **Mehr** lädt ältere Einträge.

**Mitglieder**: Eigentümer fügen Personen mit einem Konto auf dem Server hinzu (per E-Mail-Adresse), ändern Rollen oder entfernen Mitglieder. Ein Projekt behält immer mindestens einen Eigentümer.

**Regeln** (Eigentümer ändern sie; die anderen lesen sie):

- wer auf der Hauptlinie speichert: Bearbeiter und Eigentümer oder nur Eigentümer;
- wer direkt Ausgabestände erzeugt: nur Eigentümer oder Bearbeiter und Eigentümer;
- wer Einreichungen freigibt: nur Eigentümer oder Bearbeiter und Eigentümer;
- wer Anmerkungen kommentiert: alle (auch Betrachter) oder nur Bearbeiter und Eigentümer;
- wer eine Anmerkung schließt: ihr Autor und Eigentümer oder jeder, der sie ändern darf;
- ob **Resolved** einen Kommentar erfordert, der erklärt, wie sie gelöst wurde.

## Klonen, auf Server speichern, aktuellen Stand holen

**Zum Arbeiten klonen** holt das Projekt samt seinem Verlauf. Im Browser lebt die Kopie im Browser, bis Sie auf den Server speichern; auf dem Desktop gelangt sie in eine neue Datei.

**Datei → Zusammenarbeiten → Auf Server speichern…** fragt nach einer kurzen Notiz und sendet Ihre Arbeit. Die Statusleiste zeigt **Nicht auf Server gespeichert**, solange Sie Änderungen haben, die der Server noch nicht besitzt; ein Klick darauf öffnet **Auf Server speichern**.

**Datei → Zusammenarbeiten → Aktuellen Stand vom Server holen** holt die Speicherungen der anderen in einem Rückgängig-Schritt in Ihr Projekt.

**Aktuellen Stand schreibgeschützt öffnen** (im Browser) öffnet den neuesten Speicherstand zum Ansehen: Nichts geht zurück an den Server. Jeder Speicherstand lässt sich auch als `.lapin`-Datei oder als IFC-Kopie herunterladen.

## Wenn zwei Personen gespeichert haben

Hat jemand auf den Server gespeichert, nachdem Sie zuletzt den aktuellen Stand geholt haben, wird Ihre Speicherung abgewiesen und **Datei → Zusammenarbeiten → Zusammenarbeiten…** öffnet sich mit diesen Möglichkeiten:

- **Meine Arbeit als Zweig behalten** sendet Ihre Arbeit als laufenden Zweig auf den Server (benannt nach Ihnen und dem Datum) und bringt Ihr Projekt anschließend auf den neuesten Stand des Servers;
- **Meine Commits verwerfen** bringt Ihr Projekt auf den neuesten Stand des Servers; Ihre Commits bleiben als lokaler Zweig in der Datei.

## Anmerkungen

Bei einem Projekt, dessen Server ein CDE-Server ist, zeigt **Verwalten → Anmerkungen am Modell…** die Anmerkungen des Servers. Die Anmerkungen im Projekt und die Themen auf dem Server sind dieselben Vorgänge, abgeglichen über ihre GUID; der Server ist maßgeblich, und das Projekt hält eine Kopie zum Offline-Arbeiten bereit.

**Anmerkungen synchronisieren** (im Anmerkungsdialog) holt, was sich auf dem Server geändert hat (in einem Rückgängig-Schritt), und sendet, was Sie geändert haben. Unter **Datei → Zusammenarbeiten → Zusammenarbeiten…** heißt die Schaltfläche **Anmerkungen und Dokumente synchronisieren**: Sie gleicht auch die [Referenzdokumente](reference-documents.md) des Projekts mit denen des Servers ab (der Server ist maßgeblich, Feld für Feld, der letzte Schreibende gewinnt; Dateien über dem Größenlimit des Projekts bleiben auf dem Server und werden beim Öffnen abgerufen). **Auf Server speichern** und **Aktuellen Stand holen** synchronisieren die Anmerkungen und Dokumente ebenfalls mit. Ein Server, der keine Referenzdokumente vorhält, weist darauf hin, und sonst geschieht nichts weiter.

- Wenn zwei Personen **unterschiedliche Felder** einer Anmerkung ändern (eine die Priorität, die andere die Beschreibung), behalten beide ihre Änderung.
- Wenn zwei Personen **dasselbe Feld** ändern, gewinnt die Person, die zuletzt synchronisiert. Die **Aktivität** zeigt, wer was geändert hat.
- Ein neuer Kommentar geht vor einer Statusänderung an den Server, sodass **Resolved** den erklärenden Kommentar vorfindet.
- Eine Anmerkung, die Sie löschen, wird auf dem Server gelöscht, wenn Ihre Rolle es erlaubt (Eigentümer); andernfalls kehrt sie bei der nächsten Synchronisierung zurück.

Was Ihre Rolle nicht zulässt, ist ausgegraut:

- Betrachter legen keine Anmerkungen an; ein Betrachter, dem eine Anmerkung zugewiesen ist, ändert nur ihren Status;
- Bearbeiter ändern die Anmerkungen, die sie erstellt haben oder die ihnen zugewiesen sind;
- nur der Autor einer Anmerkung oder ein Eigentümer schließt sie (sofern die Projektregeln nicht jedem, der sie ändern darf, das Schließen erlauben);
- nur Eigentümer löschen Anmerkungen.

Die angebotenen Typen, Status, Prioritäten und Schlagwörter sind die eigenen des Projekts auf dem Server, und **Zugewiesen an** listet die Projektmitglieder auf. Lehnt der Server eine Änderung ab, teilt er den Grund mit (zum Beispiel *Say how it was resolved: add a comment, then set Resolved.*): Ein Wert, den Ihre Rolle nicht setzen darf, wird auf den Stand des Servers zurückgesetzt; ein Status, der auf seinen Kommentar wartet, bleibt in Ihrem Projekt, bis Sie den Kommentar hinzufügen und erneut synchronisieren.

## Veröffentlichung

Auf einem CDE-Server gelangt eine Ausgabe auf zwei Wegen von Lapin auf den Server, beide am Ende von **Verwalten → Ausgabe…** unter **Auf dem CDE-Server**. In beiden Fällen wird das Projekt zuerst auf den Server gespeichert, sodass die Ausgabe zu einem Speicherstand gehört, den der Server besitzt; die Dateien, die das Projekt mitführt (die PDFs, das Übergabeschreiben, die IFC sofern einbehalten), gehen mit.

- **Zur Freigabe einreichen** bittet einen Freigebenden um Veröffentlichung der Ausgabe. Sie wartet unter **Einreichungen** des Projekts, bis ein Freigebender sie freigibt (der Server erzeugt dann ihren Ausgabestand) oder ablehnt. Bearbeiter und Eigentümer können einreichen.
- **Ausgabestand jetzt erzeugen** legt den Ausgabestand sofort ohne Freigabe auf dem Server an, sofern die Projektregeln es Ihnen erlauben (standardmäßig Eigentümer). Auf einem Ordner-Remote ist dies der einzige Weg.

Eine WIP-Ausgabe bleibt im Projekt: Geben Sie nach Shared oder Published aus, um sie auf den Server zu bringen.

Besitzt das Projekt IDS-Dateien, werden sie vor **Zur Freigabe einreichen** geprüft, und eine nicht erfüllte Spezifikation stoppt die Einreichung, sofern Sie keinen Grund angeben: siehe [IDS-Prüfungen](ids.md).

Wenn Sie dieselben Pläne erneut ausgeben, entsteht eine **neue Revision derselben Ausgabe** (Ausgabe… schlägt dies vor: **Ausgeben als** → *Neue Revision von Ausgabe #n*, die Revision nach der letzten): Die Einreichung und der Ausgabestand tragen die Nummer und Identität dieser Ausgabe, `#1 P01`, dann `#1 P02`. Sobald die spätere Revision veröffentlicht ist, wandert die frühere unter Published nach **Archived**. **Neue Ausgabe** vergibt für die Dokumente stattdessen eine neue Nummer.

Die Projektseite (im Browser) und **Datei → Zusammenarbeiten → Zusammenarbeiten… → Veröffentlichung** (auf dem Desktop) haben folgende Reiter:

- **Container**: die ISO-19650-Container. **WIP** listet die laufenden Zweige; **Shared** und **Published** listen die Ausgabestände mit Revision, Status, Datum und Ausgebendem (**freigegeben**, wenn sie über die Warteschlange kam); eine Published-Revision wandert nach **Archived**, sobald dieselbe Ausgabe in einer späteren Revision veröffentlicht wird. **Öffnen** öffnet eine Revision schreibgeschützt; **.lapin** und **IFC** laden sie herunter; **Dateien** listet die ausgegebenen Dateien jeweils zum Herunterladen auf. Eine Ausgabe von Dateien vom Datenträger ist als **Dateien vom Datenträger** markiert: Sie hat kein eigenes Modell, ihre **IFC** ist also die ausgegebene IFC-Datei (keine, wenn sie keine IFC ausgegeben hat), niemals das Modell des Projekts. **Nach Ordner gruppieren** (wenn der Server Referenzdokumente verwaltet) gruppiert die Einträge jedes Containers nach dem Ordner ihrer Rolle: Die Rolle wird aus dem ISO-19650-Namen gelesen (das sechste Feld, wie in `PRJ-ORG-ZZ-XX-DR-A-0001`) und über die Ordner- und Typeinstellungen des Projekts (Dokumente → Ordner und Typen) zugeordnet; eine Rolle, der kein Ordner entspricht, landet unter *Sonstige*.
- **Dokumente**: die Referenzdokumente des Projekts, direkt auf dem Server, ohne das Projekt zu öffnen (nur im Browser und nur, wenn der Server sie vorhält). Dieselben Ordner, Listen und Formulare wie in Verwalten → Referenzdokumente…: Dateien zum Hochladen ablegen, Felder eines Dokuments bearbeiten, Dateien anhängen oder entfernen, ein Dokument ersetzen oder zurückziehen, die Checkliste des Zertifikats abhaken. Eine Datei wird im Hintergrund eingelesen (ihr Text, der Header einer IFC): Das Dokument meldet *Dateien werden gelesen…*, bis dies abgeschlossen ist. Betrachter lesen; Bearbeiter fügen hinzu und ändern die von ihnen hinzugefügten Dokumente; Eigentümer ändern jedes Dokument, löschen Dokumente und bearbeiten die Ordner und Typen. Hat jemand das Dokument gleichzeitig geändert, wird es neu geladen und Sie nehmen Ihre Änderung erneut vor.
  - **Ein Referenzmodell** (eine `.ifc`- oder `.ifczip`-Datei von einem Fachplaner, meist vom Typ *Modell*) zeigt, was der Server daraus gelesen hat (Schema, das Programm, das sie geschrieben hat, ihr IFC-Projekt) und – bei aktiver IDS-Regel des Projekts – seine **IDS**-Zahlen; **Bericht zeigen** listet jede nicht erfüllte Spezifikation mit ihren Elementen auf. **Im Viewer öffnen** öffnet es schreibgeschützt im 3D-Viewer des Browsers als eigenes Projekt: jedes Element so, wie die Datei es enthält. **Mit dem Projekt öffnen** öffnet den letzten Commit des Projekts schreibgeschützt und verknüpft das Modell darin (eine schreibgeschützte Verknüpfung, gezeichnet in den Ansichten und in 3D: siehe [Verknüpfungen](import-export.md#links)). Nichts geht zurück an den Server; Speichern legt eine Kopie auf diesem Rechner ab. Eine Leiste unten links nennt das Modell und öffnet neben dem 3D den IDS-Bericht; × schließt die Leiste.
- **Einreichungen**: die Warteschlange, wartende Einträge zuerst (**Zeigen** wählt die übrigen: freigegeben, abgelehnt, zurückgezogen, alle). **Dateien einreichen…** (Bearbeiter und Eigentümer) stellt Pläne und Modelle eines anderen Programms in die Warteschlange, ebenso wie Lapins eigene Ausgaben: **Dateien wählen…** wählt PDFs, DXFs und IFCs von diesem Rechner, dann **Revision** (P01, C01…), **Container** (Shared oder Published) und **Status** (S1–S7 oder A1–A9, B1–B9, CR), die **Ausgabenummer** (leer für die nächste) und eine **Notiz**; **Zur Freigabe einreichen** sendet sie. Die Dateien behalten ihre Namen. Die entstehende Ausgabe verweist auf den letzten Commit des Projekts auf dem Server, sodass das Projekt zuerst mindestens einmal auf den Server gespeichert sein muss. Sie durchlaufen dieselben Prüfungen (die Blätter einer PDF oder DXF, den Namen jeder Datei gegen die Benennungsregel, die IFCs durch die IDS-Dateien des Projekts statt durch das eigene Projektmodell) und dasselbe Freigabetor; die Warteschlange markiert sie als **Dateien vom Datenträger**. Klicken Sie auf eine Einreichung für ihren Commit, ihre Dokumente, Dateien und das **Tor**: die offenen Anmerkungen, die sie blockieren. Eine Anmerkung ist über einen Referenzlink `lapin-document:<document name>` an ein Dokument gebunden, den Lapin selbst setzt: Eine mit geöffnetem Plan erstellte Anmerkung wird an das Dokument dieses Plans gebunden, und der Anmerkungsdialog zeigt, ergänzt und entfernt die Dokumente einer Anmerkung (siehe [Anmerkungen](cde.md)); Anmerkungen synchronisieren sendet die Verknüpfungen an den Server. Ohne Dokumente blockiert jede offene Anmerkung der Priorität Critical. Klicken Sie auf eine Anmerkung des Tors, um sie in Anmerkungen am Modell zu öffnen (im hier geöffneten Projekt, nach Anmerkungen synchronisieren).
  - **Freigeben** (mit optionaler Notiz) erzeugt den Ausgabestand; die gelösten Anmerkungen, die an die Einreichung gebunden sind, werden geschlossen. Solange das Tor fehlschlägt, darf nur ein Eigentümer freigeben, indem er **Trotz offener Anmerkungen freigeben** anhakt und eine Notiz schreibt: Die Übergehung samt Notiz wird festgehalten.
  - **Ablehnen** erfordert einen Grund.
  - **Zurückziehen** steht dem Autor zu.
  - Was Ihre Rolle und die Projektregeln nicht erlauben, ist ausgegraut; der Autor gibt seine eigene Einreichung nicht frei (außer er ist der einzige Eigentümer des Projekts).
- **Übergabe-Vergleich**: Wählen Sie zwei ausgegebene Revisionen und klicken Sie auf **Vergleichen**: die dazwischen hinzugefügten, entfernten, geänderten (andere Datei) und unveränderten Dokumente sowie die Anzahl der geänderten Modellteile. **Als XLSX exportieren** schreibt den Übergabebericht samt diesem Vergleich.
- **Projektinformationen** (sofern der Server sie führt; siehe [Projektinformationen](#projektinformationen) unten).
- **Dokumentenregister** (wenn der Server Dokumente prüft): das Dokumentenregister des Projekts. Eigentümer nutzen **Register importieren (CSV oder XLSX)…**: Die erste Zeile benennt die Spalten, den Code (erforderlich: `code`, `document`, `cod`…), den Titel, die erwartete Revision und jeden Wert, den das Schriftfeld zeigen muss (`client`, `beneficiar`…). Der Reiter zeigt die Dokumente, welche Spalten gelesen wurden und die **Importwarnungen** (eine Zeile ohne Code, ein doppelt vorkommender Code). Ein erneuter Import ersetzt es; **Löschen** entfernt es. Mitglieder können es lesen.

**Übergabebericht (XLSX)** schreibt eine Excel-Arbeitsmappe des hier geöffneten Projekts: ein Blatt **Report** (Projekt, Server, Zeitpunkt, Urheber, Anzahlen), **Issues** (Nummer, Titel, Typ, Status, Priorität, Zuständiger, Fälligkeitsdatum, Schlagwörter, Daten und Autoren, Kommentare), **Comments**, das **Journal** (jede Änderung an den Anmerkungen auf dem Server: wer, wann, alter und neuer Wert) und – aus dem Übergabe-Vergleich – das Blatt **Handover diff**. Lapin schreibt die Datei selbst; sie öffnet sich in Excel, LibreOffice und Numbers.

## Projektinformationen

Der Server führt einen Datensatz **Projektinformationen** je Projekt, mit denselben Feldern wie Lapins **Verwalten → Projektinformationen…**: Projektname, Nummer und Phase, Bauherr, Grundstück und Genehmigung, Planer, die unterzeichnenden Personen sowie die eigenen Parameter des Projekts. **Auf Server speichern**, **Aktuellen Stand holen** und **Anmerkungen und Dokumente synchronisieren** gleichen ihn Feld für Feld mit dem in Lapin geöffneten Projekt ab: Ein in Lapin geändertes Feld geht auf den Server, ein auf dem Server geändertes Feld kommt nach Lapin (ein Rückgängig-Schritt), und haben zwei Personen dasselbe Feld geändert, gewinnt die letzte Speicherung. Eine Synchronisierung, die Felder vom Server holt, zählt nicht als erneute zu speichernde Änderung. Bei der ersten Synchronisierung bleiben die Werte des Servers erhalten und Lapin sendet nur die Felder, die dem Server fehlen.

Der Reiter **Projektinformationen** unter Veröffentlichung (im Browser und auf dem Desktop unter **Datei → Zusammenarbeiten → Zusammenarbeiten… → Veröffentlichung**) zeigt den Datensatz:

- **Die Felder**: Betrachter lesen sie; Bearbeiter und Eigentümer ändern sie und klicken auf **Speichern**. Es werden nur geänderte Felder gesendet. Hat jemand den Datensatz gleichzeitig geändert, wird er neu geladen, Ihre Eingaben bleiben im Formular erhalten und Sie speichern erneut. Auf dem Desktop übernimmt das geöffnete Projekt die Änderung sofort.
- **Offene Vorschläge**: Werte, die Archicad ([An Atrium senden](archicad.md#an-atrium-senden) oder das [Skript Archicad zu Atrium](archicad-to-atrium.md)) oder ein ins Projekt hochgeladenes IFC-Modell vorschlagen. Jede Änderung zeigt den aktuellen und den vorgeschlagenen Wert. Eigentümer haken die zu übernehmenden Werte an und klicken auf **Angehakte Werte übernehmen**; Eigentümer und der Ersteller eines Vorschlags können ihn **Verwerfen**. Ein neuerer Vorschlag aus derselben Quelle ersetzt den offenen.
- **Aus den Modellen**: Angaben aus Archicad oder den IFC-Modellen, die keinem Feld zugeordnet sind (Beschreibung, Stichwörter, Name des Grundstücks…), schreibgeschützt.

Die eigenen Parameter des Projekts werden aufgelistet; ändern können Sie sie in Lapin.


Ein CDE-Server wie cde.lapinbim.com prüft jedes PDF- und DXF-Blatt, das eine Einreichung ausgibt und das oft aus anderen Programmen stammt, unmittelbar beim Einreichen. Nur **Fehler** stoppen die Freigabe; Warnungen und Hinweise werden angezeigt.

- **V1**, Namen und Revisionen: Der Code der Datei entspricht der Benennungsregel des Projekts und steht im Register; ihre Revision entspricht der Einreichung und dem Register und geht nicht zurück; Plannummer und Revision im Schriftfeld entsprechen dem Dateinamen.
- **V2**, das Schriftfeld: gefunden, seine Pflichtfelder vorhanden, Revision, Maßstab und Datum entsprechend formatiert, das Datum nicht in der Zukunft, die vom Register oder den Einstellungen erwarteten Werte vorhanden. Eine Seite ohne Text (ein Scan) kann nicht gelesen werden.
- **V3**, eine leere Seite oder die Zeichnung beim Drucken von der Seite verschoben.
- **V4**, ein Platzhalter: ein Blatt, das kaum mehr als ein Kreuz enthält.
- **V5**, ein Blatt eines anderen Projekts: Sein Schriftfeld nennt ein anderes Projekt, einen anderen Projektcode oder eine andere Nummer, oder auf der Seite steht ein Stichwort eines anderen Projekts.

Nach **Zur Freigabe einreichen** wartet Verwalten → Ausgabe… auf die Prüfungen und zeigt die Befunde. Unter **Einreichungen** zeigt eine Einreichung **Prüfungen:** mit den Anzahlen in der Warteschlange und im geöffneten Zustand die Prüfungen neben den Anmerkungen des Tors und dem Bericht: jede Datei, was an der ganzen Datei nicht stimmt, dann ihre Fehler, Warnungen und Hinweise jeweils mit Seitenzahl. **Seite n** zeigt die Seite, auf der jeder Befund als Kasten mit seinem Code eingezeichnet ist; zeigen Sie auf einen Kasten für die Meldung; **−** und **+** zoomen. Eine DXF wird als Seite mit dem vom Server gelesenen Schriftfeld gezeigt, nicht ihre Zeichnung.

Finden die Prüfungen Fehler, korrigieren Sie die Datei und reichen Sie erneut ein; oder, wenn das Register oder die Prüfungseinstellungen falsch waren, korrigieren Sie diese und klicken Sie auf **Prüfungen erneut ausführen** (der Autor oder ein Freigebender, solange die Einreichung wartet): Die Einreichung wird damit erneut geprüft. Ein Eigentümer kann weiterhin mit **Trotz Fehlern freigeben** und einer Notiz freigeben, wie bei offenen Anmerkungen.

**Regeln → Dokumentprüfungen** (Eigentümer ändern sie; die anderen lesen sie):

- **Benennungsregel**: ein regulärer Ausdruck, dem der gesamte Code entsprechen muss, etwa `(?<project>EL24)-[A-Z]{3}-L2-[A-Z0-9]{2}-[A-Z]{2}-[A-Z]-\d{4}` (die Gruppe `project` ist das Projektfeld des Codes). **Code testen** sagt sofort, ob ein Code passt.
- **Projektcode**, **Projektnummer**, **Projektname**: womit V5 vergleicht; **Stichwörter eines anderen Projekts**, eines pro Zeile (Code oder Ort eines früheren Projekts).
- **Erwartete Werte**: Zeilen der Form `feld = wert`, die jedes Schriftfeld zeigen muss (die Spalten des Registers haben Vorrang).
- **Ein Datum in der Zukunft nach** so vielen Tagen; **Ausgeführte Prüfungen**: V1 bis V5, jeweils ein oder aus.
- **Schriftfeld**: *Anhand seiner Beschriftungen gefunden* (Standard: DRAWING NO, TITLE, REVISION, DATE, SCALE, PROJECT und deren rumänische Formen) oder *Hier beschrieben*: ein fester Bereich in einer Ecke der Seite (Größe und Ränder in mm) sowie die Felder, jeweils mit Art, den Beschriftungen vor dem Wert, ob es Pflicht ist, seinem Bereich darin und den DXF-Attributen, die es liefern.

**Prüfungseinstellungen speichern** sendet sie; einen Wert, den der Server nicht akzeptiert, meldet er neben seinem Feld. Die Aktivität zeigt jeden Prüflauf samt Befund.

## IDS auf dem Server

Ein Server, der dies anbietet (Atrium Server ab W6b, etwa cde.lapinbim.com), prüft außerdem das Modell jeder Einreichung gegen die **IDS-Dateien** des Projekts (buildingSMART IDS 1.0, siehe [IDS-Prüfungen](ids.md)): die IFC-Kopie, die Lapin mit jedem Commit speichert, sowie jede `.ifc`- oder `.ifczip`-Datei, die die Einreichung ausgibt.

**Veröffentlichung → IDS auf dem Server** listet die IDS-Dateien des Projekts mit Titel, Version, IFC-Versionen, Anzahl der Spezifikationen, wer sie hochgeladen hat und wann. Eigentümer klicken auf **IDS-Datei hinzufügen…** (eine Datei gleichen Namens ersetzt die vorhandene) und auf den Papierkorb zum Löschen; die anderen lesen sie. Die Download-Schaltfläche lädt eine Kopie herunter; die Listen-Schaltfläche öffnet die Spezifikationen der Datei: worauf jede zutrifft und was sie verlangt. Eine Datei, die kein IDS 1.0 ist, wird unter Angabe jedes vom Server gefundenen Problems samt Zeile abgelehnt.

Bei geöffnetem Projekt (Datei → Zusammenarbeiten → Zusammenarbeiten…) haben Eigentümer außerdem **IDS-Dateien dieses Projekts auf den Server legen**: Es listet die im Projekt gespeicherten IDS-Dateien auf (Verwalten → IDS…), jeweils als **Neu** auf dem Server, **Identisch** mit einer dort vorhandenen oder **Geändert** (eine Datei dieses Namens auf dem Server mit anderem Inhalt). Haken Sie die zu sendenden Dateien an und klicken Sie auf **Angehakte Dateien kopieren**; das Ersetzen einer geänderten Datei wird zuvor bestätigt. Jede Datei wird einzeln übertragen: Lehnt der Server eine ab, zeigt er deren Probleme daneben, und die übrigen werden dennoch gesendet. Die umgekehrte Richtung, **Server-IDS-Dateien in dieses Projekt holen**, befindet sich unter Verwalten → IDS… (Bearbeiter und Eigentümer).

**Regeln** enthält zwei Schalter (Eigentümer ändern sie): **IDS-Dateien bei jeder Einreichung ausführen** und **Eine nicht erfüllte IDS-Spezifikation stoppt die Freigabe** (ausgeschaltet ist eine nicht erfüllte Spezifikation eine Warnung, kein Fehler).

Die Prüfungen einer Einreichung zeigen nach den Dokumenten eine Gruppe **IDS**: wie viele Spezifikationen bestanden und nicht bestanden sind, danach jede IDS-Datei über jedes Modell, Spezifikation für Spezifikation, **Bestanden**, **Nicht bestanden** oder **Übersprungen** (für eine andere IFC-Version geschrieben). Eine nicht bestandene Spezifikation zeigt ihre Anforderung, die fehlerhaften Elemente (GlobalId, Klasse und Name, die Anforderung, was das Element hat und was erwartet wird; die ersten 50 und wie viele weitere) sowie **Fehlerhafte GlobalIds** mit einer Schaltfläche zum Kopieren. Hinweise und Warnungen melden, wenn der Commit auf dem Server keine IFC-Kopie hat oder ein Modell nicht gelesen werden konnte, zu groß war oder zu lange brauchte.

Vor dem Einreichen speichert **Verwalten → Ausgabe… → Auf dem CDE-Server → Auf dem Server prüfen** (Bearbeiter und Eigentümer) das Projekt auf dem Server und lässt dort die IDS-Dateien auf diesem Commit laufen, mit demselben Bericht; es wird nichts eingereicht. Das ist die eigene Prüfung des Servers, die bei der Freigabe zählt; die eigenen IDS-Dateien des Projekts (Verwalten → IDS…) laufen hier vor Zur Freigabe einreichen weiterhin wie gewohnt.

## Kollisionsprüfungen auf dem Server

Ein Server mit Lapins Engine (Atrium Server, sofern dessen Bereitstellung eine enthält) lässt bei jeder Einreichung auch die **Kollisionsprüfungen** des Projekts laufen: die Prüfungen, die Sie in Lapin eingerichtet haben (Verwalten → Kollisionsprüfung: die Suchsets, Hart-, Abstands- und Öffnungsprüfungen mit ihren Toleranzen sowie die von Ihnen vergebenen Kollisionsstatus), ausgeführt von derselben Engine wie auf dem Desktop auf dem eingereichten Commit. Auf dem Server wird nichts eingerichtet: Ändern Sie die Prüfungen in Lapin und speichern Sie auf den Server.

Die Prüfungen einer Einreichung zeigen eine Gruppe **Kollisionsprüfungen auf dem Server**: wie viele Kollisionen offen sind, wie viele **neu seit dem vorherigen Lauf** (dem Lauf der vorherigen Einreichung auf einem anderen Commit) und wie viele behoben wurden, dann jede Prüfung mit ihren Zahlen (eine deaktivierte Prüfung zeigt **nicht ausgeführt**). **Kollisionen zeigen** listet sie auf, die neuen zuerst: die Prüfung und die Nummer der Kollision, ihr Status, beide Elemente (Name, Klasse, Geschoss und GlobalId) sowie wie tief sie sich durchdringen. Die Schaltfläche neben den Zahlen startet die Prüfungen auf dem Server für diesen Commit erneut (Bearbeiter und Eigentümer); ein solcher Testlauf ändert niemals die Vergleichsbasis der nächsten Einreichung. Beim ersten Lauf des Projekts auf dem Server ist jede Kollision neu.

**Regeln** hat zwei weitere Zeilen, wo der Server dies anbietet (Eigentümer ändern sie): **Kollisionsprüfungen bei jeder Einreichung ausführen** und **Neue harte Kollisionen stoppen die Freigabe** mit **Zulässige neue harte Kollisionen** (standardmäßig 0). Aktiviert scheitert eine Einreichung mit mehr neuen harten Kollisionen (aus Hart- und Öffnungsprüfungen, neu oder aktiv: nicht solche, die Sie in Lapin geprüft oder genehmigt haben) als erlaubt am Freigabetor, genau wie bei einer nicht bestandenen IDS-Spezifikation; ein Eigentümer kann sie mit einer Notiz dennoch freigeben. Kann die Engine des Servers nicht laufen, melden die Prüfungen dies als Warnung: Sie blockiert niemals eine Einreichung.

## Sonnenstudie auf dem Server

Wo der Server es anbietet (seine Bereitstellung besitzt Lapins Städtebau-Modul samt Lizenz), führt **Veröffentlichung → Sonnenstudie** eine Sonnenstudie auf dem letzten Commit des Projekts aus: Wählen Sie den **Tag** (standardmäßig die nächste Wintersonnenwende) und die **Stunden** (Ortszeit, `9, 12, 15` oder `9:30, 14`) und klicken Sie auf **Sonnenstudie ausführen** (Bearbeiter und Eigentümer). Der Server berechnet zu jeder Stunde die Schatten auf dem Boden am Standort des Projekts (seiner Georeferenzierung, Verwalten → Standort; ohne eine solche am Standardstandort von Lapin, worauf die Studie hinweist) und zeigt sie als Bild, wobei die Schatten jeder Stunde von hell bis dunkel gefüllt sind, samt einer Tabelle je Stunde: Sonnenhöhe und -richtung (Azimut von Norden) sowie die Schattenfläche. Die erstellten Studien bleiben aufgelistet, neueste zuerst; derselbe Tag mit denselben Stunden auf demselben Commit ersetzt die jeweilige Studie. Die Lizenz gehört dem Server: Jedes Mitglied des Projekts sieht sie.

## Zugriffstoken und KI-Clients

Ein KI-Client (Claude Code, Claude Desktop oder ein anderer Client des Model Context Protocol) kann auf den Projekten des Servers für Sie arbeiten: die Referenzdokumente und den Text ihrer Dateien, das Register, die Container, die Einreichungen und die Anmerkungen lesen und, wenn Sie Schreibzugriff erlauben, Referenzdokumente hinzufügen und ausfüllen sowie Anmerkungen kommentieren. Er meldet sich entweder **über die Serveradresse** über eine Anmeldeseite des Servers in Ihrem Browser an (Connectors von claude.ai und andere Clients, die sich selbst anmelden) oder mit einem **Zugriffstoken**, das Sie erstellen (Claude Code, Skripte); er erhält dann in jedem Projekt genau die Rolle Ihres Kontos, nicht mehr. Das Freigeben und Ablehnen von Einreichungen, das Ersetzen, Zurückziehen oder Löschen von Dokumenten sowie das Ändern von Regeln oder Mitgliedern bleibt Menschen vorbehalten.

**Zugriffstoken…** (neben **Passwort ändern…**, auf dem Startbildschirm im Browser sowie auf dem Desktop unter **Datei → Zusammenarbeiten → Zusammenarbeiten…**, wenn Sie am Server angemeldet sind) listet Ihre Token auf: Name, Umfang, Ablaufdatum und letzte Verwendung. Es erscheint, wenn der Server Zugriffstoken anbietet.

So verbinden Sie einen Client:

1. Geben Sie einen Namen für den Client ein (*Claude Code auf dem Büro-Laptop*: er erscheint in der Projektaktivität neben dem, was der Client geändert hat), wählen Sie **Nur lesen** oder **Lesen und Schreiben**, wählen Sie die Gültigkeitsdauer des Tokens (30 Tage bis ein Jahr; standardmäßig 90 Tage) und klicken Sie auf **Token erstellen**.
2. Das Token wird **einmal** angezeigt. Kopieren Sie es über die Schaltfläche daneben; es lässt sich nicht erneut anzeigen (wenn Sie es verlieren, widerrufen Sie es und erstellen Sie ein neues).
3. Fügen Sie es **nur in die Konfiguration des KI-Clients** ein: niemals in einen Chat, ein Dokument, eine E-Mail oder ein Projekt. Jeder, der es besitzt, arbeitet auf dem Server als Sie, bis es abläuft oder Sie es widerrufen. Für Claude Code zeigt das Feld den auszuführenden Befehl samt Token an:

   ```sh
   claude mcp add --transport http atrium https://cde.lapinbim.com/mcp --header "Authorization: Bearer <token>"
   ```

Die Papierkorb-Schaltfläche **widerruft** ein Token: Die Clients, die es nutzen, halten sofort an. Wenn Sie Ihr Passwort ändern oder ein Administrator Ihr Konto deaktiviert, werden ebenfalls alle Ihre Token widerrufen.

### Eine App über die Serveradresse verbinden

Clients, die sich selbst anmelden (benutzerdefinierte Connectors von claude.ai und andere MCP-Clients, die dieser Anmeldung folgen), benötigen kein Token: Geben Sie ihnen die MCP-Adresse des Servers, `https://cde.lapinbim.com/mcp` (die Liste **Verbundene Apps** zeigt sie mit einer Kopierschaltfläche). In claude.ai: Settings → Connectors → **Add custom connector**, Adresse einfügen und verbinden.

1. Der Client öffnet die **Anmeldeseite des Servers** in Ihrem Browser. Prüfen Sie, ob die Adresszeile Ihren Server (`cde.lapinbim.com`) zeigt, und melden Sie sich dann mit Ihrer E-Mail-Adresse und Ihrem Passwort an. Das Passwort geht nur an den Server, niemals an die App.
2. Die **Zustimmungsseite** zeigt den Namen der App, die Website, zu der Ihr Browser anschließend zurückkehrt (`claude.ai` für claude.ai), Ihr Konto und was die App tun darf: die Referenzdokumente, das Register, die Container, die Einreichungen und die Anmerkungen der Projekte **lesen** und, falls sie danach fragt, **ändern** (Referenzdokumente hinzufügen und ausfüllen, Anmerkungen kommentieren). Eine selbst registrierte App ist markiert: Ihr Name ist das, was sie selbst angibt; fahren Sie also nur fort, wenn Sie diesen Vorgang aus einer App gestartet haben, der Sie vertrauen. Auch eine auf diesem Rechner laufende App erhält einen Warnhinweis.
3. Klicken Sie auf **Erlauben**, **Nur Lesen erlauben** (sie kann dann nichts ändern) oder **Ablehnen**. Ihr Browser kehrt zur App zurück, die nun verbunden ist.

**Verbundene Apps** (unter **Zugriffstoken…**, wenn der Server es anbietet) listet die von Ihnen verbundenen Apps auf: den Namen, die Website, zu der sie zurückkehren, ihren Zugriff, wann Sie sie verbunden haben und wann sie zuletzt verwendet wurden. Die Papierkorb-Schaltfläche **widerruft** eine App: Sie stoppt sofort und funktioniert erst wieder, wenn Sie sie erneut verbinden. Wenn Sie Ihr Passwort ändern oder ein Administrator Ihr Konto deaktiviert, werden ebenfalls alle Ihre Apps widerrufen. Eine 30 Tage lang ungenutzte App muss sich neu anmelden.

Was der Client ändert, steht wie jede andere Änderung in der **Aktivität** des Projekts, gekennzeichnet als über MCP mit dem Namen des Tokens oder der App vorgenommen.

Alles, was ein Client liest, wird an seinen Modellanbieter gesendet: der Text der Dokumente sowie die Personen, die Zertifikate, Grundbuchauszüge und Verträge nennen. Verwenden Sie einen Client, an den Ihr Büro diese Daten senden darf, geben Sie einem Token **Nur lesen** (einer App **Nur Lesen erlauben**), sofern es nicht schreiben muss, und widerrufen Sie es, wenn die Arbeit erledigt ist. Für Entwickler stehen die Werkzeuge und ein Beispiel in docs/mcp.md.

## Verwaltung

Ein Server-Administrator sieht **Verwaltung** (auf dem Startbildschirm im Browser; auf dem Desktop unter **Datei → Zusammenarbeiten → Zusammenarbeiten… → Verwaltung…**):

- **Konten**: jedes Konto mit seinen Projekten. **Konto erstellen** legt eines aus einer E-Mail-Adresse und einem Namen an; der Server erzeugt sein erstes Passwort und zeigt es **einmal**: Kopieren Sie es und geben Sie es der Person. **Deaktivieren** beendet die Anmeldungen einer Person und lehnt neue ab (ihre Projekte, Speicherungen und Anmerkungen bleiben); **Aktivieren** lässt sie wieder zu. Die Schlüsselschaltfläche setzt ein neues Passwort, einmalig angezeigt. **Administrator** gewährt oder entzieht die Verwaltungsrechte (Sie können sich diese nicht selbst entziehen und sich nicht selbst deaktivieren).
- **Neues Projekt**: ein auf dem Server erstelltes Projekt mit Ihnen als Eigentümer. Öffnen Sie seine Seite, um Mitglieder hinzuzufügen.
- **E-Mail-Postausgang**: die vom Server geschriebenen E-Mails (eine Einreichung an ihre Freigebenden, deren Freigabe oder Ablehnung an ihren Autor, eine Anmerkung an ihren neuen Zuständigen) mit ihrem Status. Der Versand ist aus, bis der Server-Administrator die SMTP-Einstellungen einrichtet; bis dahin warten die E-Mails im Postausgang, und nichts geht verloren.

Der Browser behält nichts von den Passwörtern: Sie werden einmal angezeigt und sind dann weg.
