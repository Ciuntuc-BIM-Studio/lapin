---
title: Tageslichtstudien
order: 58.5
summary: Sonnenstunden, der Tageslichtquotient und die Beleuchtungsstärke in Ihren Räumen und auf gewählten Flächen, berechnet von Lapins Engine, gezeichnet in Grundrissen und Plänen, dargestellt in 3D, pro Raum aufgelistet und als CSV exportiert. Orientierende Planungsrichtwerte.
---

**Ansicht → Tageslichtstudien** berechnet, wie viel Sonne und Tageslicht Ihre Räume erhalten. Eine Studie legt ein Zellenraster über die Arbeitsebene jedes Raums (standardmäßig 0,70 m über dem Boden) und über die Flächen von Elementen, die Sie auswählen (ein Gelände, eine Fassade, ein Dach), und sendet dann von jeder Zelle Strahlen gegen das Modell: Wände, Decken, Dächer, die Fensterrahmen, die Nachbargebäude, das Gelände. Glas lässt Licht entsprechend seinem Lichttransmissionsgrad hindurch.

Die Werte sind **orientierende Planungsrichtwerte**, gut geeignet für einen frühen Variantenvergleich: ein geometrischer Himmel und eine geometrische Sonne, eine Außenreflexion und eine mittlere Reflexion im Rauminneren. Sie sind keine Nachweissimulation (Radiance und ähnliche Werkzeuge modellieren das Licht im Detail).

![Eine Tageslichtquotienten-Studie und ihre Räume](shots/daylight-dialog.webp)

## Eine Studie anlegen

Wählen Sie unter **Neue Studie…** eine Vorlage; jede füllt aus, was sie berechnet, den Tag und einen Zielwert – all das können Sie anpassen:

- **Verordnung MS 119/2014, Art. 3**: mindestens 1½ Stunden Besonnung in den Aufenthaltsräumen zur Wintersonnenwende;
- **SR EN 17037, Besonnungsdauer (Minimum)**: 1,5 Stunden an einem Tag zwischen dem 1. Februar und dem 21. März;
- **Tageslichtquotient von 2 %** über der Hälfte jedes Raums;
- **SR EN 17037, Beleuchtungsstärke (Minimum)**: 300 lx über der Hälfte des Raums während der Hälfte der Tageslichtstunden, an einem klaren Tag.

Diese Werte sind die Ausgangspunkte der Vorlagen und als Richtwerte gekennzeichnet: Welche Vorschriften für Ihr Projekt gelten und wie genau gemessen wird, liegt in Ihrer Verantwortung zu prüfen und einzustellen.

Wählen Sie anschließend:

- **Berechnet**: **Sonnenstunden** (Stunden direkter Besonnung), **Tageslichtquotient** (% des Außenlichts bei bedecktem Himmel) oder **Beleuchtungsstärke** (Lux bei klarem Himmel, mit Sonne).
- **Räume**: jeden Raum des Projekts, jeden Raum eines Geschosses oder die ausgewählten Räume. **Flächen von → Auswahl verwenden** fügt die Flächen der ausgewählten Elemente hinzu (nach oben oder zur Seite gerichtet; nach unten gerichtete Flächen werden ausgelassen).
- **Tag** und **Uhrzeiten** (Sonnenstunden und Beleuchtungsstärke), mit einer Schrittweite von 5, 10 oder 15 Minuten; jeder Abtastpunkt liegt in der Mitte seines Schritts. Sonnenstunden können auch einen Zeitraum von Tagen annehmen (**bis**, **alle** n Tage): Jede Zelle zeigt dann den Mittelwert der Stunden pro Tag.
- **Raster**: 100, 250, 500 oder 1000 mm. Ein Raster beginnt am Projektursprung, sodass die Raster benachbarter Räume aneinander anschließen. Eine Studie umfasst höchstens 80.000 Zellen.
- **Glas blockiert die Sonne** (Sonnenstunden): standardmäßig aus, sodass die Sonne durch die Fenster in einen Raum fällt.
- **Strahlen** je Zelle (128, 256 oder 512) und die **Reflexionsgrade** des Raums (Decke 0,7, Wände 0,5, Boden 0,2 als Vorgabe) für den Tageslichtquotienten und die Beleuchtungsstärke.
- **Zielwert**: Eine Zelle besteht, wenn sie den Wert erreicht (eine Beleuchtungsstärke-Zelle während des von Ihnen festgelegten Anteils der Tageslichtstunden); ein Raum besteht, wenn der von Ihnen festgelegte Anteil seiner Fläche besteht (0: irgendwo im Raum).

Die Sonne ist die des Projekts: Verwalten → **Standort** legt den Ort fest, und Zeitzone sowie Sommerzeit folgen ihm (ohne Ort: Bukarest).

## Ausführen

**Ausführen** berechnet die Studie. Eine große Studie dauert etwas: Der Fortschritt wird angezeigt, und **Abbrechen** stoppt sie, ohne etwas zu verändern. Die Ergebnisse bleiben im Projekt; nichts wird von selbst neu berechnet. Ändert sich das Modell oder die Studie, meldet der Dialog, dass die Ergebnisse **veraltet** sind: Führen Sie sie erneut aus.

Für jeden Raum gibt die Tabelle **Mittelwert**, **Minimum** und **Maximum**, die **Gleichmäßigkeit** (Minimum ÷ Mittelwert), den Anteil seiner Fläche, der den Zielwert erreicht, und ob er besteht. Bei einer Tageslichtquotienten- oder Beleuchtungsstärke-Studie zeigt jeder Raum außerdem seine Verglasung (W), den Transmissionsgrad des Glases (τ), seinen mittleren Reflexionsgrad (R) und seinen innenreflektierten Anteil (IRC).

**In 3D anzeigen** färbt die Zellen in der 3D-Ansicht ein, mit der Legende in der Ecke: die zehn Farben von Ladybug von Blau nach Rot (Sonnenstunden 0–7 h, Tageslichtquotient 0–5 %, Beleuchtungsstärke 0–2000 lx), oder Grün und Rot, wenn die Studie einen Zielwert hat.

![Der Tageslichtquotient in 3D, das Dach ausgeblendet](shots/daylight-3d.webp)

## In Grundrissen, Plänen und Bauteillisten

Eine Studie wird in den Grundrissen des Geschosses ihrer Räume auf dem Boden jedes Raums gezeichnet, mit ihrer Legende und dem Mittelwert jedes Raums daneben; da die Engine sie zeichnet, druckt ein auf einem Plan platzierter Grundriss sie ebenfalls mit, auch im PDF. Entfernen Sie das Häkchen bei **Die Karte auf den Grundrissen ihrer Räume**, um eine Studie aus den Grundrissen herauszuhalten; die Grundrisse zeigen die zuletzt ausgeführte Studie.

![Sonnenstunden zur Wintersonnenwende im Grundriss](shots/daylight-plan.webp)

Die Bauteilliste **Tageslicht nach Raum** listet jeden Raum der zuletzt ausgeführten Studie auf (oder der in der Bauteilliste benannten Studie): dieselben Zahlen wie im Dialog. **CSV** schreibt jede Zelle: ihre Nummer, ihren Raum oder ihr Element, ihre Koordinaten, ihre Normale, ihren Wert und, bei einem Zielwert, ob sie besteht.

## Wie gerechnet wird

- **Sonnenstunden**: Für jeden Zeit-Abtastpunkt ein Strahl von der Zelle zur Sonne (bis 1500 m), gezählt, wenn die Sonne über dem Horizont steht, die Fläche der Zelle nicht streifend trifft und nicht verdeckt ist.
- **Tageslichtquotient**: Die Strahlen der Zelle verteilen sich über ihre Himmelshälfte (kosinusgewichtet) unter dem CIE-Standard-Bedeckten-Himmel, dessen Leuchtdichte vom Horizont zum Zenit gemäß (1 + 2 sin α) / 3 zunimmt. Ein Strahl, der den Himmel erreicht, addiert die Leuchtdichte seines Himmelsausschnitts; einer, der den Boden unterhalb des Horizonts trifft, addiert das Bodenlicht (Reflexionsgrad 0,2); einer, der eine Außenfläche trifft, addiert deren Licht (Reflexionsgrad 0,2). Glas auf dem Weg multipliziert mit seinem Lichttransmissionsgrad. Strahlen, die innerhalb des eigenen Raums der Zelle enden, übernimmt der **innenreflektierte Anteil**, berechnet für den gesamten Raum nach der BRE-Split-Flux-Formel: IRC = τ W / (A (1 − R)) × (39 Rfw + 5 Rcw), mit W der verglasten Fläche, A allen Raumoberflächen, R deren mittlerem Reflexionsgrad, Rfw dem des Bodens und der unteren Wandhälfte, Rcw dem der Decke und der oberen Wandhälfte und τ dem Transmissionsgrad der Verglasung.
- **Beleuchtungsstärke**: dieselben Strahlen unter dem klaren CIE-Himmel jedes Zeit-Abtastpunkts, skaliert auf das diffuse Licht des klaren Himmels, zuzüglich der direkten Sonne durch Glas und des vom Raumboden reflektierten Sonnenlichts (nach derselben Split-Flux-Regel). Der Wert einer Zelle ist ihr Mittelwert über die Tageslichtstunden.

Der **Lichttransmissionsgrad** eines Materials ist der eigene Kennwert seines Glases: Stellen Sie unter **Materialien** **Lichtdurchlässigkeit (VLT)** nach den Herstellerangaben ein. Ohne Angabe entnimmt Lapin ihn dem Erscheinungsbild des Materials (Klarglas: 0,70).
