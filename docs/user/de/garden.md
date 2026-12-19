---
title: Garten und Kleinlandwirtschaft (experimentell)
order: 52.2
summary: Experimentell. Gartenbeete, Kulturreihen und Feldparzellen, eingesät mit in Rumänien verbreiteten Kulturpflanzen, Folientunnel und einfache Gewächshäuser darüber, gezählt und gezeichnet im Grundriss und in 3D. Richtwerte, kostenlos und nicht kommerziell.
---

> **Experimentell.** Eine erste Stufe eines größeren Plans (Aussaatkalender, Sonne und Boden, Pflanznachbarn, Wasser, Ertrag): Werte und Verhalten werden sich noch ändern. Jeder Kultur- und Gewächshauswert ist ein **Richtwert**: Prüfen Sie ihn für Ihren Standort, Ihre Sorte und Ihren Lieferanten und passen Sie ihn an. Ein Gewächshaus ist hier **keine statische Bemessung**: Prüfen Sie sein Gestell, seine Verankerung und seine Eindeckung für Wind- und Schneelasten an Ihrem Standort. Kostenlos und ohne kommerziellen Zweck bereitgestellt.

Die Gruppe **Garten** der Registerkarte **Gelände** zeichnet einen Garten oder eine Kleinlandwirtschaft auf dem Grundstück: Beete, Reihen und Felder mit Kulturen sowie Folientunnel und Gewächshäuser darüber. Lapin zählt die Pflanzen, die Flächen und die erste Ernte sowie die Bögen, Folien, Platten und Erdnägel der Gewächshäuser bei jeder Abfrage neu aus dem Gezeichneten.

![Ein Garten: Beete in Zonen, eine Tomatenreihe, ein Maisfeld und ein Folientunnel voller Beete](shots/garden-plan.webp)

## Beete, Reihen und Felder

- **Gartenbeet** (GD): sein Umriss, quer dazu in Reihen eingesät mit der gewählten Kultur.
- **Pflanzreihe** (GW): ein Pfad, eine Kultur entlang ihm, eine oder mehrere Reihen nebeneinander.
- **Feldparzelle** (GF): ein Umriss, eingesät mit einer Feldfrucht (Mais, Kartoffeln, Weizen).

Solange ein Werkzeug aktiv ist, zeigen die Eigenschaften die Kultur, die es sät. Ein Beet wird in Reihen entlang seiner längsten Kante eingesät oder in der von Ihnen angegebenen Richtung (**Reihenrichtung**), um einen halben Abstand von seinen Rändern eingerückt, mit so vielen Pflanzen, wie bei dem Reihen- und Pflanzenabstand der Kultur hineinpassen.

Ein Beet kann nebeneinander in **Zonen** geteilt werden: jede Zone eine Kultur, ihr Anteil an der Beetbreite und ihr eigener Abstand oder der ihrer Kultur. **Angehoben um** hebt ein Hochbeet an, seine Erde wird unter den Pflanzen gezeichnet. **Pflanzdatum** ergibt die erste Ernte (das Datum plus die Kulturdauer in Tagen). **Startwert (Seed)** ist die Platzierungsvariante des Beets: Derselbe Startwert lässt das Beet immer gleich wachsen, ein anderer verschiebt die Pflanzen leicht, niemals aber ihre Anzahl.

![Die Zonen eines Beets, seine Pflanzen und seine erste Ernte](shots/garden-bed-properties.webp)

Die Pflanzen stehen auf dem Gelände (siehe [Das Gelände und seine Daten](site.md)), sonst auf dem Geschoss. Ziehen Sie die Griffe am Umriss eines Beets, um es zu ändern; jede Änderung ist ein einzelner Rückgängig-Schritt.

## Was gezählt wird

Nichts wird gespeichert: die Pflanzen und die Fläche jeder Kultur, die Reihen und ihre Länge sowie die erste Ernte werden bei jeder Abfrage neu berechnet. Sie erscheinen in den Eigenschaften, in den Mengen (`Lapin_GardenQuantities`) und in der **Gartenkalender** (Ausführung → Bauteillisten…): eine Zeile je Beet und Kultur, samt Summen.

## Die Kulturenbibliothek

**Kulturbibliothek** führt etwa vierundsiebzig in Rumänien verbreitete Kulturen auf: Gemüse (Mais, Kartoffeln, Tomaten, Paprika, Gurken, Bohnen, Zwiebeln, Knoblauch, Kohl, Möhren, Petersilie, Dill, Salat, Zucchini, Kürbisse, Sonnenblumen…), Feldfrüchte, Kräuter, Blumen (Studentenblumen, Ringelblumen, Zinnien, Petunien, Rosen, Tulpen, Lavendel…) und Erdbeeren, jeweils mit englischem, rumänischem und lateinischem Namen, Pflanzenfamilie, Höhe, Breite, Pflanzabstand, Tagen bis zur Ernte, Sonnen-, Frost- und Boden-pH-Ansprüchen.

![Die Kulturenbibliothek](shots/garden-crop-library.webp)

Die Werte sind Lapins eigene Richtwerttabelle, gerundet aus der allgemeinen Gartenbaupraxis. Ändern Sie eine Kultur und wählen Sie **In diesem Projekt speichern**: Das Projekt behält seine eigene Kopie, die seine Beete dann verwenden; **Zurück zu Lapins Werten** stellt Lapins Werte wieder her. Fügen Sie eigene Kulturen hinzu und **Exportieren…** oder **Importieren…** Sie die Kulturen des Projekts als Datei, um sie in ein anderes Projekt zu übernehmen.

## Folientunnel und Gewächshäuser

**Gewächshaus** (GH) zeichnet einen Folientunnel oder ein Gewächshaus des gewählten Typs: zwei Punkte entlang einer Längsseite, dann ein dritter auf der Seite, zu der es steht (seine Breite). Bei einem Anlehngewächshaus ist die gezeichnete Seite die Rückseite. Solange das Werkzeug aktiv ist, zeigen die Eigenschaften den Typ, den es zeichnet, und die Vorschau der Engine.

Vier Bauformen: ein Folientunnel mit Rundbogen (ein Halbkreis oder eine Halbellipse, wenn seine Stichhöhe nicht der halben Breite entspricht), ein Folientunnel mit Spitzbogen (gotisch), ein Satteldach-Gewächshaus und ein Anlehngewächshaus. **Gewächshaustypen** öffnet den Konfigurator: Lapins sechs Typen (ein 6 × 20 m Tunnel mit 1,5 m, ein 4 × 10 m elliptischer, ein 8 × 30 m Spitzbogentunnel, ein 3 × 4 m Polycarbonat-Gewächshaus, ein 3,2 × 6 m Glas-Holz-Gewächshaus, ein 2 × 4 m Anlehngewächshaus) sowie die eigenen des Projekts, mit der Vorschau der Engine in Grundriss, Schnitt und 3D.

![Der Gewächshaus-Konfigurator](shots/garden-greenhouse-types.webp)

Ein Typ legt Breite, Länge und Höhe fest, die Steher oder Seitenwände, den Bogen- oder Binderabstand, die Profile (Rund- oder Rechteckrohr, Holz), Pfetten und ausgesteifte Felder, die Eindeckung (Polyethylenfolie ein- oder zweilagig, Polycarbonatplatten oder Glasscheiben), die Türen an jedem Giebel, aufrollbare Seiten und Lüftungsfenster sowie die Verankerung (Erdnägel, eine Grundschiene auf Erdnägeln, ein Betonstreifenfundament). Das gezeichnete Gewächshaus behält seine eigene Länge und Breite; seine Griffe verschieben seine Enden und Seiten, und **Drehen** oder seine **Drehung** dreht es.

Ein Beet, dessen Mitte unter einem Gewächshaus liegt, ist **geschützt**. **Mit Beeten füllen** legt in einem Schritt Beete mit Wegen dazwischen entlang des Gewächshauses an.

![Die Mengen eines Folientunnels](shots/garden-greenhouse-properties.webp)

Was ein Gewächshaus als Richtwert ermittelt: seine Bögen oder Rahmen, die Stäbe nach Rolle und Profil mit Länge und Gewicht, die Folie (ihre Breite über den Bogen samt Eingrabung, die zu bestellende Rolle, ihre Fläche mit Überlappungen und Giebeln) bzw. die Platten, in die jede Fläche zugeschnitten wird, und die Ausgangstafeln, aus denen sie stammen, die Türen, Lüftungsfenster und Erdnägel, die überdeckte Fläche, das Luftvolumen und die Beete darunter. Zu finden in den Eigenschaften, in `Lapin_GreenhouseQuantities` sowie in der **Gewächshausliste** und **Gewächshausstäbe**.

## In 3D

Die Pflanzen werden einzeln gezeichnet, oder als Reihenstreifen, oder bei einem großen Feld als Block je Zone. In der realistischen Ansicht wachsen Gemüsereihen, Mais und Blumen als detaillierte Pflanzen. Ein Gewächshaus zeigt sein Gestell, seine Türen und Lüftungen sowie seine durchscheinende Eindeckung.

![Der Garten in 3D](shots/garden-3d.webp)

## In IFC

Ein Beet ist ein `IfcGeographicElement` (VEGETATION), genau wie Bepflanzungen. Ein Gewächshaus ist ein `IfcElementAssembly` (Polytunnel, Gothic polytunnel, Gable greenhouse, Lean-to greenhouse) aus seinen Stäben, Eindeckungen bzw. Platten, Türen, Fenstern (Lüftungen), Erdankern und Fundament; jedes Teil behält seine GlobalId, wenn sich die Werte des Gewächshauses ändern.

## Die Garten-Erweiterung

Der Garten wurde zuerst als Erweiterung *Garden and small farm (experimental)* angeboten. Lapin hat ihn jetzt fest eingebaut: Projekte, die mit der Erweiterung erstellt wurden, öffnen sich unverändert, und die Erweiterung bleibt, falls installiert, beim Start ausgeschaltet (**Erweiterungen** erklärt warum). Deinstallieren Sie sie dort.
