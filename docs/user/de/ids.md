---
title: IDS-Prüfungen
order: 127
summary: Prüfen Sie das Modell gegen eine IDS-Datei (buildingSMART IDS 1.0), also gegen die Informationsanforderungen eines Auftraggebers oder BIM-Managers; sehen Sie, was wo fehlschlägt, machen Sie aus Fehlern Anmerkungen, exportieren Sie einen Bericht und lassen Sie die Prüfungen vor einer Ausgabe an den CDE-Server laufen.
---

Eine **IDS** (Information Delivery Specification) ist eine kleine Datei mit der Endung `.ids`, die festlegt, was ein Modell enthalten muss – welche Klassen und Typen, welche Attribute, Eigenschaftssätze und Werte, Klassifikationen, Materialien sowie welche Zugehörigkeiten. Auftraggeber und BIM-Manager erstellen sie mit einem beliebigen IDS-Editor; Lapin liest IDS 1.0, den Standard von buildingSMART, und prüft das Modell dagegen.

Lapin prüft das Modell **so, wie sein IFC-Export es schreibt**, also das, was ein anderes Werkzeug in der von Ihnen gelieferten IFC-Datei vorfindet. Lapins eigene Eigenschaftssätze (`Lapin_Intent`, `Lapin_Parameters`, Ihre eigenen Sätze), die Typen, die Schichtaufbauten und deren Materialien, die von Ihnen zugewiesenen Klassifikationen sowie die Geschosse können allesamt abgefragt werden.

## Eine IDS-Datei hinzufügen

Öffnen Sie **Verwalten → IDS…** und klicken Sie auf **IDS-Datei hinzufügen…**. Die Datei wird im Projekt gespeichert, reist also mit der `.lapin`-Datei und beim Speichern auf einen CDE-Server mit. Wird sie erneut hinzugefügt (eine neuere Version desselben Dateinamens), ersetzt sie die vorhandene; die Papierkorb-Schaltfläche entfernt sie. Jeder Schritt lässt sich rückgängig machen.

Eine Datei, die nicht IDS 1.0 entspricht, wird unter Angabe jedes Fehlers samt Zeilennummer abgewiesen – etwa bei einer unbekannten IFC-Version, einer Eigenschaft mit Wert ohne Datentyp, einer optionalen Anforderung ohne Prüfinhalt, einem Wert, der keine Zahl ist, wo eine Zahl verlangt wird, oder einem nicht lesbaren Muster.

## Die Prüfung ausführen

Klicken Sie auf **Prüfung starten**. Jede Spezifikation jeder Datei zeigt:

- **Bestanden**, **Fehlgeschlagen** oder **Übersprungen** (für eine andere IFC-Version als die des Modells geschrieben);
- auf wie viele Elemente sie zutrifft und wie viele bestehen. Eine *erforderliche* Spezifikation schlägt fehl, wenn nichts im Modell vorhanden ist, worauf sie zutrifft; eine *verbotene* schlägt fehl, sobald etwas davon vorhanden ist.

![IDS: die Spezifikationen mit ihrem Ergebnis, eine fehlgeschlagene geöffnet](shots/ids-results.webp)

Klicken Sie auf eine Spezifikation, um sie zu öffnen: ihre Beschreibung, ihre Anweisungen, ihre Anforderungen sowie jede einzelne Abweichung mit dem Element, seinem Ist-Wert und dem Soll-Wert (zum Beispiel *kein Office_Data.Code — Office_Data.Code*). Klicken Sie auf eine Abweichung, um das Element auszuwählen und in 3D anzuzeigen; **Die fehlgeschlagenen Elemente auswählen** wählt alle aus. Bei einem großen Modell werden zunächst die ersten Abweichungen aufgelistet; **Mehr** lädt den Rest.

Die Prüfung liest Werte gemäß IDS: Texte exakt, Zahlen in Metern, Quadratmetern und Kubikmetern unabhängig von den Modelleinheiten innerhalb einer Toleranz von einem Millionstel; **true** und **false** für Ja und Nein. Am Modell wird dabei nichts verändert.

## Anmerkungen und der Bericht

**Anmerkungen erstellen** erzeugt für jede fehlgeschlagene Spezifikation eine Anmerkung (ein BCF-Thema) mit den ausgewählten fehlgeschlagenen Elementen und den Abweichungen in der Beschreibung – in einem einzigen Rückgängig-Schritt. Wenn Sie die Prüfung erneut ausführen und wieder Anmerkungen erstellen, werden dieselben Anmerkungen aktualisiert, statt neue hinzuzufügen. Bei einem Projekt auf einem CDE-Server gehen die Anmerkungen mit **Probleme synchronisieren** sofort auf den Server, sobald Sie angemeldet sind.

**Bericht (XLSX)** schreibt eine Arbeitsmappe mit einer Übersicht, jeder Spezifikation und jeder Abweichung samt GlobalId.

## Bevor eine Ausgabe an den CDE-Server geht

Wenn das Projekt IDS-Dateien enthält, führt **Verwalten → Ausgabe… → Auf dem CDE-Server** diese vor **Zur Freigabe einreichen** aus und listet auf, was fehlschlägt. Ist die Projekteinstellung aktiv (**Eine fehlgeschlagene Spezifikation stoppt die Einreichung** unter Verwalten → IDS…), wartet die Einreichung, bis die Fehler behoben sind oder bis Sie **Trotz IDS-Fehlern einreichen** anhaken und eine Begründung eintragen – die Notiz geht mit der Einreichung mit, sodass die prüfende Person sie liest. Dasselbe gilt für **Das Ausgabe-Tag jetzt erstellen**. **Vor dem Einreichen zur Freigabe ausführen** schaltet die Prüfung für das Projekt ab.

Unter **Datei → Zusammenarbeiten → Zusammenarbeiten… → Veröffentlichung** ist der Reiter **IDS** dasselbe Bedienfeld.

## IDS-Dateien auf dem CDE-Server

Ein CDE-Server kann eigene IDS-Dateien für ein Projekt vorhalten und das Modell jeder Einreichung dagegen prüfen, wobei die Freigabe die Befunde berücksichtigt: siehe [IDS auf dem Server](cde-server.md#ids-auf-dem-server). **Auf dem Server prüfen** unter Verwalten → Ausgabe… → Auf dem CDE-Server führt sie für den gerade gespeicherten Commit aus, bevor Sie einreichen. Die im Projekt gespeicherten Dateien (dieses Bedienfeld) und die auf dem Server sind getrennt und werden nur auf Ihren Wunsch hin abgeglichen: **IDS-Dateien vom Server in dieses Projekt holen** (in diesem Bedienfeld, für Bearbeiter und Eigentümer, sofern der Server des Projekts IDS unterstützt) listet die Dateien des Servers jeweils als **Neu**, **Identisch** oder **Geändert** (eine Datei desselben Namens hier mit anderem Inhalt); haken Sie die gewünschten an und klicken Sie auf **Die angehakten Dateien kopieren**. Das Ersetzen einer geänderten Datei wird zuvor bestätigt, und alle werden in einem einzigen Rückgängig-Schritt übernommen. In die andere Richtung nutzen Eigentümer **Die IDS-Dateien dieses Projekts auf den Server stellen** unter Veröffentlichung → IDS auf dem Server.

## Was IDS 1.0 nicht prüft

IDS 1.0 liest keine Geometrie, keine Kollisionen und keine Berechnungen: Nutzen Sie dafür die [Kollisionsprüfung](clash.md) und die [Prüfungen vor einer Ausgabe](cde.md). Die Zuordnung von Vorkommensklassen zu Typen aus IFC2X3 wird nicht angewendet (Lapin schreibt IFC4).
