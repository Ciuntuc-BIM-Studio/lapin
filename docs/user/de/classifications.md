---
title: Klassifizierungen und Parameter
order: 91
summary: Uniclass, OmniClass, CCI oder die eigenen Codes des Büros an Elementen und Typen, Keynotes, einmal für das ganze Projekt definierte Parameter und wie sie IFC und die Beschriftungen erreichen.
---

Eine Klassifizierung gibt jedem Element einen Code aus einem System, das Ihr Büro oder Ihr Land verwendet: Uniclass `Ss_25_10`, eine OmniClass-Nummer, ein CCI-Code oder ein eigenes Keynote-Kürzel. **Verwalten → Projekteinstellungen… → Klassifizierungen…** enthält die Systeme und die gemeinsamen Parameter des Projekts.

![Verwalten → Projekteinstellungen… → Klassifizierungen](shots/classifications-dialog.webp)

> Lapin liefert **kein Klassifizierungssystem** mit: Deren Lizenzen liegen bei Ihnen. Sie bringen ein System aus einer eigenen Tabelle mit oder legen Ihr eigenes an.

## Systeme

Der Reiter **Systeme** listet die Klassifizierungen des Projekts auf, jeweils mit der Anzahl der Einträge und wie viele Elemente und Typen sie verwenden.

1. **Neu** legt ein leeres System an. Geben Sie ihm einen Namen und tragen Sie seine **Quelle** (von wem es stammt: Herausgeber, Büro) sowie seine **Ausgabe** ein.
2. **Einträge aus Tabelle importieren…** liest eine CSV- oder Excel-Datei oder eingefügte Zellen ein: einen Code, einen Titel und den Code des übergeordneten Eintrags. Siehe *Tabelle importieren…* dazu, wie Spalten zugeordnet, in der Vorschau geprüft und importiert werden.
3. Der Baum zeigt die Einträge; **Einen Code oder einen Titel suchen** durchsucht ihn.
4. **Elemente aus Tabelle klassifizieren…** vergibt Codes an viele Elemente auf einmal: eine Tabelle von Elementen (über GlobalId, Kennzeichen oder Name) und deren Codes in diesem System.
5. **CSV exportieren…** schreibt das System wieder als CSV, die Lapin erneut einlesen kann. **Löschen** entfernt ein System samt seinen Codes (es fragt nach und nennt, wie viele Elemente und Typen ihre Codes verlieren).

## Codes an Elementen und Typen

Wählen Sie ein Element aus: **Eigenschaften → Klassifizierung** bietet **Klassifizieren…**. Wählen Sie ein System, durchsuchen Sie seinen Baum nach dem Code und klicken Sie ihn an. Jedes System vergibt einen Code je Element; das **×** daneben entfernt den Code wieder. Mehrere ausgewählte Elemente derselben Art erhalten ihn gemeinsam.

Der Code eines Typs gilt für den Typ: Die Elemente des Typs tragen ihn mit, sofern sie keinen eigenen Code haben.

![Die Gruppe Klassifizierung in Eigenschaften](shots/classification-properties.webp)

### Keynotes

Ein System muss nicht von einem Herausgeber stammen. Wenn Sie nach einem Code suchen, den das System noch nicht hat, fügt **„…“ als neuen Code verwenden** ihn dem System als eigenen Eintrag hinzu, mit dem Titel, den Sie hinter dem Code eingeben (`K12 Brandschutzfuge`). So wachsen die Keynotes des Büros mit der Nutzung mit.

## In Beschriftungen

Eine Beschriftung, eine Bauteilliste oder ein Text liest den Code aus: `{classification.code}` und `{classification.title}` schreiben den ersten Code, den das Element besitzt, `{classification.Uniclass}` den Code des Systems mit diesem Namen.

## IFC

Klassifizierungen gehen so in IFC hinaus, wie IFC selbst sie speichert: jedes System als `IfcClassification`, jeder Code als `IfcClassificationReference`, verknüpft mit den Elementen und Typen, die ihn tragen (mit verschachtelten Verweisen auf übergeordnete Einträge). Wenn Lapin eine IFC-Datei mit Klassifizierungen öffnet, wird jede Klassifizierung zu einem System des Projekts und jeder Verweis zu einem seiner Einträge, der den zugehörigen Elementen und Typen zugewiesen wird. Ein Lapin-Modell behält seine Codes über IFC hinweg und wieder zurück.

## Gemeinsame Parameter

Der Reiter **Gemeinsame Parameter** bewahrt die Parameterdefinitionen des Projekts auf, damit ein Parameter überall dasselbe bedeutet: Beschriftungen, Bauteillisten und Typen finden ihn über seinen Namen.

Eine Definition hat einen **Namen**, eine **Art** (Text, Zahl, Länge, Fläche, Winkel, Wahrheitswert oder Auswahl), den **Eigenschaftssatz**, in den er in IFC gelangt (leer: `Lapin_Parameters`; ein eigener Satz beginnt niemals mit `Pset_`, das IFC für sich reserviert), seine **Auswahlmöglichkeiten** bei einem Auswahlparameter (durch Kommas getrennt) sowie eine **Beschreibung**. **Neu** öffnet das Formular, **Hinzufügen** oder **Speichern** übernimmt es, und ein Klick auf einen Namen bearbeitet ihn. Das Entfernen einer Definition lässt bereits vorhandene Parameter an Elementen unverändert.

Ein Parameter, den Sie in den Eigenschaften mit dem Namen einer Definition hinzufügen, übernimmt deren Art und Eigenschaftssatz. **.lapinparams exportieren…** und **.lapinparams importieren…** übertragen die Definitionen in ein anderes Projekt.

![Gemeinsame Parameter](shots/classifications-params.webp)
