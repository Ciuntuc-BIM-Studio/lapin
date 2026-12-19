---
title: Tabellen importieren
order: 111
summary: Importieren Sie Lasten, Lastfälle, Eigenschaftswerte und Klassifikationscodes aus einer Tabellenkalkulation oder aus eingefügten Zellen – mit erkannten Spalten, gelesenen Einheiten, einer zeilenweisen Vorschau und einem einzigen Rückgängig-Schritt.
---

Eine Tabellenkalkulation ist oft der Ort, an dem die Daten bereits vorliegen: die Lasten aus der Berechnung des Tragwerksplaners, die Feuerwiderstandsklassen einer Türliste, ein Klassifikationssystem. **Verwalten → Dokumente → Tabelle importieren…** liest eine CSV- oder Excel-Datei (oder aus einer Tabellenkalkulation kopierte Zellen) in die Datenstrukturen von Lapin ein: Lasten, Lastfälle, Parameter an Elementen, Klassifikationselemente und Codes. Nichts ändert sich, bis Sie **Importieren** drücken, und der gesamte Import ist ein einziger Rückgängig-Schritt.

![Die Registerkarte Verwalten mit Tabelle importieren… und Eigenschaftswerte importieren… in der Gruppe Dokumente](shots/tables-ribbon.webp)

Derselbe Dialog öffnet sich bereits mit der passenden Tabelle an der Stelle, zu der die Daten gehören:

- **Eigenschaftswerte importieren…**, direkt neben **Tabelle importieren…** sowie in **Bauteillisten…** am unteren Rand des Dialogs.
- **Materialdaten importieren…**, daneben, und **Daten importieren…** unter **Verwalten → Materialien** ([Materialien](materials.md)).
- **Lasten importieren…** und **Lastfälle importieren…** in der Gruppe **Lasten** der Registerkarte **Tragwerk** sowie im Dialog **Lasten** ([Lasten](loads.md)).
- **Einträge aus Tabelle importieren…** und **Elemente aus Tabelle klassifizieren…** unter **Verwalten → Projekteinstellungen… → Klassifikationen…**, für das dort gewählte Klassifikationssystem.

## Die Schritte

1. **Tabelle** legt fest, was die Datei enthält. Wählen Sie sie aus, sofern das aufrufende Werkzeug sie nicht bereits gewählt hat. **Vorlage herunterladen** speichert eine CSV-Datei mit den Spalten dieser Tabelle und einigen Beispielzeilen zum Ausfüllen und Importieren.
2. **CSV- oder Excel-Datei wählen…**, oder fügen Sie aus einer Tabellenkalkulation kopierte Zellen mit Überschriften zuerst in **Oder einfügen** ein und drücken Sie **Eingefügte Zellen verwenden**. Excels Semikola und Dezimalkommas werden ebenfalls gelesen; Zahlen dürfen Tausendertrennzeichen enthalten.
3. Die ersten Zeilen der Datei werden angezeigt. **Überschriftenzeile** gibt an, welche Zeile die Überschriften enthält, wenn die Datei mit einem Titel oder Leerzeilen beginnt.
4. Lapin **errät die Bedeutung jeder Spalte** anhand ihrer Überschrift auf Englisch, Rumänisch, Deutsch, Französisch und in weiteren Sprachen (*Value*, *Valoare*, *Wert*, *Q*, *Load case*, *Caz*…). Unter jeder Überschrift steht eine Auswahlliste: Korrigieren Sie, was nicht stimmt, oder wählen Sie **(auslassen)** für eine Spalte, die Sie nicht benötigen. Eine Bedeutung lässt sich nur einer Spalte zuweisen; die Wahl für eine andere Spalte nimmt sie der ersten wieder weg. Eine Pflichtspalte ist mit einem Sternchen markiert, und **Noch zuzuordnen** listet jene auf, denen noch keine Spalte zugeordnet ist.
5. Enthält eine Spalte Zahlen, nennt eine zweite Liste deren **Einheit**. Lassen Sie sie auf **(Einheit aus Überschrift oder Zeile)**, und Lapin liest die Einheit dort, wo die Datei sie angibt: in der Zelle selbst (*4.5 kN/m*, *250 mm*), in einer Spalte **Einheit** je Zeile (*kN/m*, *kPa*) oder in der Überschrift (*Width (cm)*). Eine in der Zelle geschriebene Einheit hat Vorrang vor der Spalte **Einheit** der Zeile und der Überschrift. Längen können in m, cm, mm, ft oder in vorliegen; Kräfte in kN, N, daN, kgf, tf oder kip, pro Meter oder pro Quadratmeter (kN/m², kPa, psf…).
6. Was der Datei fehlt und die Tabelle benötigt, fragt der Dialog ab: ein **Geschoss für jede Zeile**, wenn die Lasten keine Geschossspalte haben.
7. Die **Vorschau** zählt die bereiten Zeilen und jene **mit Fehlern** und beschreibt jede Zeile in Worten, *Linienlast 4,5 kN/m … im Erdgeschoss*, oder nennt den Grund, warum sie sich nicht lesen lässt. Sie folgt jeder Änderung an den Spalten.
8. **Importieren** führt den Import aus. Eine fehlerhafte Zeile stoppt den Import, damit nichts halb erledigt bleibt; haken Sie **Zeilen mit Fehlern überspringen** an, um diese Zeilen auszulassen und die übrigen zu importieren. Die Meldung gibt an, wie viele Zeilen übernommen und wie viele ausgelassen wurden.

![Aus einer Tabellenkalkulation eingefügte Eigenschaftswerte: die erkannten Spalten, die zeilenweise Vorschau, eine Zeile mit Fehler](shots/tables-properties.webp)

Lapin merkt sich auf diesem Computer, wie Sie die Spalten einer Tabelle zugeordnet haben. Die nächste Tabelle mit denselben Überschriften, in beliebiger Reihenfolge, erscheint mit derselben Zuordnung und denselben Einheiten.

### Zuordnungen in einer Datei

**Zuordnung exportieren…** speichert die Zuordnung als `.lapinmapping`-Datei, und **Zuordnung importieren…** wendet eine auf die Tabelle im Dialog an. Sie ordnet nach Überschrift zu, nicht nach Spaltennummer, sodass die Datei eines Kollegen mit denselben Überschriften in anderer Reihenfolge genauso zugeordnet wird wie Ihre, und nur die gefundenen Überschriften werden zugeordnet. Eine `.lapinmapping`-Datei speichert auch die Layerzuordnung von **Layer konvertieren…** ([Zeichnen](drafting.md)); eine für eine andere Tabelle erstellte Zuordnung wird mit einem entsprechenden Hinweis abgelehnt.

## Die Tabellen

### Lasten

Eine Zeile pro Last. **Wert** ist die einzige Pflichtspalte.

| Spalte | Inhalt |
| --- | --- |
| **Art** | *area*, *line* oder *point*, in beliebiger Sprache. Ausgelassen, wird sie aus den Koordinaten gelesen: ein Punkt ist eine Punktlast, zwei eine Linienlast, ein Umriss eine Flächenlast. |
| **Lastfall** | Der Fall nach Code oder Name. Ein im Projekt noch nicht vorhandener Fall wird einmalig für die gesamte Tabelle angelegt, als ständig, veränderlich oder außergewöhnlich gemäß **Einwirkung des Falls** (veränderlich, wenn die Spalte fehlt). |
| **Geschoss** | Nach Namen. Ohne diese Spalte legt **Geschoss für jede Zeile** es fest. |
| **x**, **y**, **x1**, **y1**, **x2**, **y2** | Die Lage einer Punktlast oder die beiden Enden einer Linienlast, standardmäßig in Metern. |
| **Umrisspunkte** | Die Ecken einer Flächenlast, geschrieben als *x y; x y; …* in einer Zelle. |
| **Wert**, **Einheit** | Die Größe, mit ihrer Einheit in der Zelle (*4.5 kN/m*), in der Überschrift oder in der Spalte **Einheit**. Ein negativer Wert wirkt in die Gegenrichtung. |
| **Richtung** | Die Wirkungsrichtung der Last: nach unten (wenn leer), nach oben, +x, −x, +y oder −y. |
| **Höhe über dem Geschoss** | Die Höhe der Last über der Geschossdecke. |

![Lasten aus einer Tabellenkalkulation: die Einheit in jeder Zeile angegeben und eine Punktlast ohne Lage ausgelassen](shots/tables-loads.webp)

### Lastfälle

**Lastfall** (sein Code oder Name) ist erforderlich. **Beschreibung**, **Einwirkung** (ständig, veränderlich oder außergewöhnlich), **Quelle** (Eigengewicht, Ausbau, Nutzlast, Schnee, Wind, Erdbeben oder Benutzerdefiniert) und **Nutzungskategorie** sind optional. Ein vorhandener Fall wird geändert; jeder andere wird angelegt.

### Eigenschaftswerte

Füllt oder ändert Parameter an Elementen. Die erste Spalte, **Element**, findet sie über ihre **GlobalId**, ihre **Positionsnummer** oder ihren **Namen** (jedes Element dieses Namens). Jede weitere Spalte ist ein Parameter, erkannt an ihrer Überschrift: Wählen Sie dafür **Als Eigenschaft**. Eine Überschrift wie *Pset_WallCommon.FireRating* (ein Eigenschaftssatz, ein Punkt, eine Eigenschaft) schreibt den Wert in diesen Eigenschaftssatz, und jede andere Überschrift ergibt einen eigenen Parameter, dessen Art (Text, Zahl, Ja oder Nein) aus den Werten gelesen wird. Eine als **Name** zugeordnete Spalte benennt die Elemente um. Eine Zeile, deren Element im Modell nicht existiert, erscheint in der Vorschau als Fehler.

Die importierten Werte sind diejenigen, die die [Eigenschaften](interface.md) anzeigen, und ein Formelparameter wird daraus berechnet ([Durch Formeln berechnete Parameter](interface.md)).

### Materialdaten

Füllt oder ändert die Daten der Materialien des Projekts, wie sie deren Reiter **Daten** führt. **Material** findet jedes Material über den Namen (Groß-/Kleinschreibung und Leerzeichen ausgenommen), oder **Material-ID** über seine ID; **Beschreibung** und **Kategorie** gehören dazu, und jede weitere Spalte ist ein Parameter: *Set.Name* für einen Eigenschaftssatz (*Pset_MaterialThermal.ThermalConductivity*), eine einfache Überschrift für einen eigenen Parameter des Materials, eine Einheit in Klammern umgerechnet (*E (GPa)*). **Zeilen ohne passendes Material** bestimmt, ob diese Zeilen übersprungen werden oder neue Materialien anlegen. Die Vorschau zählt die zugeordneten, neuen und übersprungenen Zeilen und zeigt, wohin jede Spalte geht. **Daten exportieren…** unter **Verwalten → Materialien** schreibt dieselbe Tabelle zum Ausfüllen ([Materialien](materials.md)).

### Klassifikationselemente und Codes

**Einträge aus Tabelle importieren…** (unter **Verwalten → Projekteinstellungen… → Klassifikationen…**) bringt die Tabelle eines Systems herein: ein **Code** und ein **Titel**, ein **Übergeordneter Code** zum Aufbau des Baums sowie das **Klassifikationssystem**, wenn die Datei mehrere enthält. **Elemente aus Tabelle klassifizieren…** weist diese Codes Elementen zu: ein **Element** (GlobalId, Positionsnummer oder Name; auch der Name eines Typs), sein **Code** und die **Klassifikation**. Fehlt die Spalte, wird das im Dialog gewählte System verwendet.

## Wenn etwas nicht gelesen wird

Die Vorschau nennt den Grund, warum eine Zeile scheitert (eine Lapin unbekannte Einheit, eine Zahl, die keine ist, ein nicht vorhandenes Geschoss oder Element). Korrigieren Sie die Zelle in der Datei und wählen Sie die Datei erneut aus, oder ändern Sie die Einheit der Spalte im Dialog; **Zeilen mit Fehlern überspringen** importiert den Rest. Schlägt das Lesen der gesamten Datei fehl, meldet der Dialog dies unter der Dateiauswahl.
