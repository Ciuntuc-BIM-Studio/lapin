---
title: Fahrtreppen und Fahrsteige
order: 44
summary: Fahrtreppen und Fahrsteige zwischen zwei Geschossen oder über eine Länge, aus sechs Stilen mit Richtmaßen nach EN 115-1, mit Fachwerk, Grube, Stufen oder Paletten, Balustraden und Handläufen, den Öffnungen in den Decken, Grundrisssymbolen mit Richtungspfeil, einer Liste und IFC.
---

## Eine Fahrtreppe oder einen Fahrsteig setzen

**Architektur → Fahrtreppe** (<kbd>EK</kbd>) nimmt zwei Klicks im Grundriss: das untere Ende der Fahrtreppe, dann die Richtung, in die sie ansteigt. Sie steigt vom Geschoss des Grundrisses zum Geschoss darüber; ihre Länge ergibt sich aus der Förderhöhe und ihrer Neigung, unabhängig vom Abstand zwischen den Klicks. Ein waagerechter Fahrsteig ist so lang wie der Abstand zwischen den beiden Klicks.

Solange das Werkzeug aktiv ist, zeigen die Leiste der Befehlszeile und das Eigenschaftenfenster **den Stil**, den es setzt:

| Stil | Breite | Neigung | Verwendung |
|---|---|---|---|
| Fahrtreppe 1000, 30° | Stufen 1000 mm | 30° | zwei Personen pro Stufe: Geschäfte, Bahnhöfe, Flughäfen |
| Fahrtreppe 800, 30° | Stufen 800 mm | 30° | Büros, kleinere Geschäfte |
| Fahrtreppe 600, 30° | Stufen 600 mm | 30° | bei wenig Platz |
| Fahrtreppe 1000, 35° | Stufen 1000 mm | 35° | steiler und kürzer, bis zu einer Förderhöhe von 6 m |
| Fahrsteig 1000, waagerecht | Paletten 1000 mm | 0° | Flughäfen und lange Flure |
| Geneigter Fahrsteig 1000, 12° | Paletten 1000 mm | 12° | Einkaufswagen zwischen zwei Ebenen |

Alle Maße sind **Richtwerte**: Die Herstellerangaben und EN 115-1 sind maßgebend.

## Ihre Bauteile

Eine Fahrtreppe wird von ihrem unteren Ende aus aufgebaut: eine Antrittsplatte (1 m), ihre waagerechten Stufen (je 0,4 m, standardmäßig zwei), der Übergangsbogen in die Neigung, die Neigung selbst (die Förderhöhe geteilt durch den Tangens ihrer Neigung) und dasselbe am oberen Ende. Unter den Stufen verläuft ihr Fachwerk, dessen unteres Ende in einer Grube unter der Decke liegt; neben den Stufen die Sockelbleche und Abdeckprofile, dann die Balustraden (Glas oder Metall) mit ihren Handläufen. Ein Fahrsteig hat Paletten ohne Stufen.

![Eine Fahrtreppe in 3D, die durch ihre Deckenöffnung ins Obergeschoss steigt](shots/escalator-3d.webp)

Die Decken öffnen sich selbsttätig für sie: die untere Decke für ihre Grube, die obere Decke dort, wo sie den Stufen weniger als 2,30 m lichte Durchgangshöhe lassen würde. Wenn Sie sie verschieben, drehen, kopieren oder ändern, folgen die Öffnungen; eine nach ihr gezeichnete Decke öffnet sich über **Deckenöffnungen** in ihren Eigenschaften (oder **Architektur → Schachtöffnungen**).

## In den Zeichnungen

![Eine Fahrtreppe im Grundriss des unteren Geschosses: die Stufen bis zum Schnitt, die Bruchlinie, der Rest darüber, der Pfeil](shots/escalator-plan.webp)

Der Grundriss des unteren Geschosses zeichnet die Stufen bis zur Schnittebene des Grundrisses, eine Bruchlinie, den darüber liegenden Teil und den Pfeil in Fahrtrichtung (ausgehend von einem kleinen Kreis am Ende). Der Grundriss des Geschosses darüber zeichnet den durch die Deckenöffnung sichtbaren Teil bis zum oberen Austritt mit seinem Pfeil. Schnitte und Ansichten zeichnen den gesamten Körper: das Fachwerk, die Stufen, die Balustraden und die Handläufe.

![Dieselbe Fahrtreppe im Grundriss des Geschosses darüber](shots/escalator-plan-upper.webp)

## Eigenschaften, Liste und IFC

![Die Eigenschaften einer Fahrtreppe: Stil, Geschosse, Profil und Maße](shots/escalator-properties.webp)

Wählen Sie sie aus, um ihren Stil, ihr unteres Geschoss und das Geschoss, zu dem sie ansteigt (oder **Keines: eigene Förderhöhe**, mit Eingabe der Förderhöhe in ihren Feldern), zu ändern. Ihr Längsprofil wird über ihren Maßen gezeichnet: die Förderhöhe, die Gesamtlänge und -breite, die Neigung, die Stufen- oder Palettenbreite, die Förderleistung in Personen pro Stunde (Tabelle nach EN 115-1, Richtwert) und die Anzahl der Stufen in der Neigung. Was EN 115-1 verlangt, steht darunter: 35° nur bis zu einer Förderhöhe von 6 m und 0,5 m/s, drei waagerechte Stufen über 0,5 m/s oder einer Förderhöhe von 6 m, höchstens 0,75 m/s, ein geneigter Fahrsteig über 6° höchstens 0,5 m/s.

Es folgen ihre Felder: Neigung, Stufen- oder Palettenbreite, waagerechte Stufen an jedem Austritt, Fahrtrichtung (aufwärts oder abwärts), Balustrade, Handlaufhöhe, Fachwerkhöhe, Grubentiefe, eigene Förderhöhe, Länge eines waagerechten Fahrsteigs und Geschwindigkeit. Ziehen Sie den Griff am unteren Ende, um sie zu verschieben, und den Griff entlang ihrer Achse, um sie zu drehen.

**Architektur → Fahrtreppenliste** listet jede Fahrtreppe und jeden Fahrsteig mit Art, Breite, Neigung, Förderhöhe, Länge, Geschwindigkeit, Förderleistung und Geschossen auf.

Jede besitzt einen Typ aus Art, Breite und Neigung (Fahrtreppe 1000, 30°), der von gleichen Elementen geteilt wird, sodass ein auf den Typ gelegter Preisartikel sie alle bepreist. In IFC ist sie ein **IfcTransportElement** mit dem vordefinierten Typ **ESCALATOR** oder **MOVINGWALKWAY**, zugeordnet zu einem **IfcTransportElementType**, mit **Pset_TransportElementCommon**; die Deckenöffnungen sind IfcOpeningElements der Decken. Lapin liest seine eigene Datei wieder als native Fahrtreppe ein.
