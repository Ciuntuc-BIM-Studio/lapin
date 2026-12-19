---
title: Raumaufteilung
order: 46
summary: Skizzieren Sie die Räume eines Hauses auf den Achsen des Tragwerks mit Schnitten, Blöcken und einem Pinsel, prüfen Sie sie gegen Ihre Anforderungen, richten Sie sie auf ihre Zielflächen hin aus und bauen Sie Wände, Decken, Räume, Türen, Fenster, die Treppe und das Dach in einem Schritt.
---

Eine Raumaufteilung ist der Entwurfsplan eines Hauses, noch bevor eine Wand existiert: die Achsen des Tragwerks, die gewünschten Räume mit ihren Zielflächen und der Umriss jedes Geschosses, in Räume zerschnitten. Sie zeichnen sie grob, wie mit Bauklötzen; Lapin erkennt, wer an wen grenzt, prüft gegen Ihre Anforderungen, richtet sie auf Wunsch gerade und baut sie aus. Die Aufteilung wird als kurzer Text gespeichert, identisch im Grundrisswerkzeug und in einer Layout-Zelle eines Notebooks, sodass auch ein lokales KI-Modell einen ersten Entwurf für Sie schreiben kann.

Sie funktioniert an zwei Stellen:

- **Architektur → Raumaufteilung** (<kbd>SY</kbd>) in einer Grundrissansicht zum Zeichnen mit der Maus;
- eine **Layout-Zelle** des Python-Notebooks, in der dieselbe Zeichnung unter ihrem Text steht, direkt neben Berechnungen und Code (siehe [Python-Skripte](python.md#space-layout-cells)).

## Die Räume zeichnen

**Architektur → Raumaufteilung** blendet den Grundriss ab und setzt die Steuerelemente der Aufteilung an die Stelle der Eigenschaften; **Fertig** (oder <kbd>Esc</kbd>) verlässt sie. **Neue Raumaufteilung** startet mit drei mal zwei Feldern (Achsen A–D, 1–3), dem Raumprogramm eines kleinen Hauses und dem Erdgeschoss als einem einzigen Raum zum Zerschneiden. Jeder Handgriff ist ein Schritt, den **Rückgängig** zurücknimmt.

![Das Werkzeug Raumaufteilung: ein zweigeschossiges Haus auf seinen Achsen, daneben das Raumprogramm und die Anforderungen](shots/space-layout-tool.webp)

- **Schneiden**: Ziehen Sie eine Linie quer durch einen Raum. Sie fängt an der nächsten Achse oder im 10-cm-Modul und teilt den Raum; der kleinere Teil wird der im Programm gewählte Raum (wählen Sie *Küche*, und schneiden Sie sie vom Wohnzimmer ab) oder ein neuer Raum.
- **Anordnen**: Ziehen Sie eine Linie zwischen zwei Räumen, um sie zu verschieben (der eine wächst, der andere schrumpft, und sie stoppt, wo ein dritter Raum beginnt); ziehen Sie einen Raum auf einen anderen ähnlicher Größe, um sie zu tauschen; klicken Sie einen Raum an, um ihn auszuwählen.
- **Malen** und **Radieren**: Pinselquadrate von 0,30 bis 1,20 m fügen dem ausgewählten Raum Fläche hinzu oder nehmen sie jedem Raum weg, für L- und T-Formen.
- **Platzieren**: Die quadratische Schaltfläche neben einem Programmeintrag platziert dessen Block, passend zur Zielfläche dimensioniert, auf den freien Zellen an der Klickstelle; seine Seiten fangen an einer nahegelegenen Achse oder Raumlinie. Eine Terrasse neben dem Haus wird so platziert.
- **Sperren**: Das Vorhängeschloss hält einen Raum an Ort und Stelle: Keine Geste und auch Anpassen verschiebt ihn.
- **Geschosse**: Ein Reiter pro Geschoss; **+ Geschoss** fügt oben ein weiteres hinzu, mit der Treppe an derselben Stelle und dem Rest als einem Raum zum Zerschneiden. Das Geschoss darunter erscheint als gestrichelter Geist, um Bäder und Wände übereinander zu stapeln. Die Treppe ist ein einziger Block durch alle Geschosse: Auf einem verschoben, bewegt sie sich auf allen.

![Das Obergeschoss über dem Geist des Erdgeschosses gezeichnet; die Terrasse ist ein Außenbereich](shots/space-layout-storeys.webp)

## Linien und ihre Rollen

Die Linien zwischen Räumen sind die Referenzlinien der Wände. Jedes Linienstück hat eine Rolle, aus der beim Bauen ein Element wird:

| Rolle | Gezeichnet | Wird zu |
|---|---|---|
| Außenwand | dick, schwarz | einer Außenwand, mit ihrer Dämmung nach außen |
| Tragend | dick, grau | einer tragenden Innenwand |
| Trennwand | dünn | einer Trennwand |
| Offen | gepunktet | keiner Wand: einer Raumtrennlinie (Küche und Wohnzimmer) |
| Verglast | doppelt, blau | einer Vorhangfassade |
| Geländer | mit Teilstrichen | einem Geländer |

Standardmäßig ist der Umriss des Gebäudes (seine **Silhouette**) eine Außenwand, eine Linie auf einer Achse tragend und alle anderen Trennwände. **Linien** übermalt die Ausnahmen: Wählen Sie eine Rolle, klicken Sie eine Linie an (mit <kbd>Shift</kbd> die gesamte Grenze zwischen den beiden Räumen); *Aus Code* stellt ihren Standard wieder her.

## Anforderungen

Unter dem Programm listet **Anforderungen** nach jedem Handgriff auf, was der Grundriss erfüllen muss, mit ✓ erfüllt oder ✗ nicht samt Grund. Fahren Sie über einen Eintrag, um die zugehörigen Räume in der Zeichnung hervorzuheben.

![Eine Anforderung unter dem Mauszeiger: das Bad im Obergeschoss über dem Duschbad darunter](shots/space-layout-checks.webp)

Die Liste enthält die `need`-Zeilen des Layout-Texts (eine Küche offen zum Wohnzimmer, ein Schlafzimmer mit Tür zum Flur, das Wohnzimmer nach Süden ausgerichtet, das Bad über dem darunterliegenden, eine Mindestbreite, ein Flächenbereich: siehe [Python-Skripte](python.md#requirements-what-the-layout-must-meet)), die Zielfläche jedes Raums (innerhalb von 10 % erfüllt, gezählt **netto**, innerhalb der Wände), die Treppe an derselben Stelle auf jedem Geschoss sowie, als *Richtwert* markiert, die Maße, bei denen ein Raum hinter Lapins eigenen groben Mindestmaßen zurückbleibt: Dies sind nur Hinweise, niemals eine Norm. Enthält die Aufteilung `brief`-Zeilen (der Prompt eines Notebooks schreibt sie: siehe [unten](#das-briefing-kontrolliert)), beginnt die Liste mit den Prüfungen des Briefings, markiert als *brief*.

## Anpassen

**Anpassen** richtet eine grobe Skizze gerade. Es verschiebt die Linien in Richtung der Netto-Zielfläche jedes Raums und erhält dabei die Nachbarschaften: Wände auf Achsen bleiben auf ihren Achsen, die übrigen Linien rücken auf 10-cm-Schritte, Räume behalten eine sinnvolle Mindestbreite und Proportion sowie eine Türbreite an ihrer Wand zum Flur, gesperrte Räume bleiben stehen. Der Vorschlag wird orange gestrichelt über Ihre Aufteilung gezeichnet, die verschobenen Linien dicker, zusammen mit dem, was nicht erfüllt werden konnte und warum. **Annehmen** schreibt ihn in die Aufteilung; **Verwerfen** belässt sie, wie sie war.

Anpassen zielt auch auf die **Anforderungen**, die sich durch Verschieben von Linien erfüllen lassen: 0,90 m für eine Tür zwischen zwei Räumen (`need wc door hall`), eine Mindestbreite (auf jedem Schenkel eines L-förmigen Raums gemessen, sodass auch ein schmaler Arm verbreitert wird), ein Flächenbereich, eine Proportion, eine ausreichend lange gemeinsame Wand zur Nutzung, eine Fassadenseite, ein Raum über dem darunterliegenden; sowie auf die Zielfläche jedes Raums innerhalb von 10 % und Lapins Richtwerte für Mindestmaße. Unter dem Vorschlag steht, wie viele Anforderungen im gezeichneten Zustand und im Vorschlag scheitern, welche er behebt, und für jede unerfüllbare warum: **Braucht einen anderen Schnitt** (zwei Räume, die sich nicht berühren sollten oder es müssten und nicht tun, ein Raum ohne Seite an der gewünschten Fassade: Das Verschieben von Linien erhält die Nachbarschaften, schneiden Sie also neu oder verschieben Sie einen Block), **Braucht eine andere Rolle an einer Seite** (eine `edge`-Zeile vergibt sie) oder **Durch die übrigen Anforderungen gebunden**. Eine im gezeichneten Zustand erfüllte Anforderung wird durch den Vorschlag nie gebrochen.

![Der Vorschlag von Anpassen über dem Erdgeschoss: die Linie zwischen Küche und Wohnzimmer in Richtung ihrer Zielflächen verschoben](shots/space-layout-adjust.webp)

## Bauen

**Bauen** erstellt das Haus in einem Rückgängig-Schritt:

- die Wände nach Rolle, mit ihrer Achse auf den Linien der Aufteilung, Außenwände nach außen gerichtet;
- eine Decke auf jedem Geschoss auf dem Umriss der Hülle, mit der Treppenöffnung;
- die Räume zwischen ihren Wänden, mit ihren Namen und Funktionen;
- die Treppe in ihrem Block, von ihrem Geschoss zum nächsten: in einem langen, schmalen Block gerade, sonst gewendelt mit Podest;
- die Türen und Fenster aus der Funktion jedes Raums, wie bei den [eigenen Türen und Fenstern](rooms.md#doors-and-windows-from-the-room) des Raums: ein Schlafzimmer erhält eine Tür zum Flur und Fenster an den Außenwänden bis zu einem Achtel seiner Fläche, ein Wohnzimmer Fenster an seinen Fassaden, ein Bad eine schmale Tür und ein kleines hochliegendes Fenster, der Flur die Eingangstür;
- Außenbereiche (eine Terrasse, eine Loggia, ein Balkon, eine Veranda) als [Außenbereiche](rooms.md#outdoor-spaces), mit eigenem Boden und einer Brüstung oder einem Geländer an ihren offenen Seiten;
- das Dach, gewählt neben Bauen (*Kein Dach*, Walm-, Sattel-, Pult- oder Flachdach), auf dem Umriss des obersten Geschosses.

![Das gebaute Haus: Wände, Decken, Räume, Türen, Fenster, die Treppe und die Terrasse](shots/space-layout-built.webp)

Ändern Sie die Aufteilung und klicken Sie erneut auf **Bauen**: Das Haus wird neu aufgebaut und seine Elemente behalten ihre IDs, sodass Bauteillisten, Beschriftungen und Verknüpfungen erhalten bleiben. Eine Tür, die Sie von Hand verschoben oder gewendet haben, bleibt dort, wo Sie sie hingesetzt haben.

![Dasselbe Haus in 3D, unter seinem Walmdach](shots/space-layout-3d.webp)

Die beim Bauen verwendeten Anteile, Höhen und Aufbauten sind Richtwerte: Prüfen Sie sie gegen Ihre eigene Norm. Aus einem Notebook übernimmt das Bauen Regeln (Wandtypen und -dicken, welcher Raum welche Tür oder welches Fenster erhält, die Seite des Eingangs, die Treppenform, Brüstung und Gefälle der Terrasse, Dachneigung und Überstand): siehe [Python-Skripte](python.md#space-layout-cells).

## In einem Notebook: vom Briefing zum Haus

Das Beispiel-Notebook `python/examples/house_p1e.py` geht den ganzen Weg für ein Erdgeschoss, ein Obergeschoss und ein Dach (P+1E):

1. eine **Berechnungs**-Zelle mit den Achsabständen, der Geschosshöhe und den Wanddicken;
2. eine **Prompt**-Zelle mit dem Briefing; **Generieren** bittet ein lokales Ollama-Modell um eine Layout-Zelle und eine Zelle, die es baut (`gemma4:12b` schrieb in unseren Versuchen die besten Aufteilungen);
3. die **Layout**-Zelle: das Raumprogramm, die Anforderungen und der Schnittbaum jedes Geschosses, darunter mit denselben Werkzeugen gezeichnet wie im Grundrisswerkzeug;
4. **Anpassen**, in der Zelle oder im Code;
5. das **Bauen** mit seinen Regeln;
6. eine **Ergebnis**-Zelle mit den Nettoflächen im Vergleich zu ihren Zielflächen, der Verglasung jedes Raums und den Anforderungen, gespeichert im Projekt.

### Das Briefing, kontrolliert

Ein kleines lokales Modell kann eine Aufteilung schreiben, die sich gut liest und dennoch das Briefing ignoriert: die Schlafzimmer im Erdgeschoss, keine Treppe, ein Raum aus Lapins eigenem Beispiel übernommen. Bevor es die Aufteilung schreibt, fasst das Modell das Briefing daher in wenigen `brief`-Zeilen zusammen, eine je Geschoss, und Lapin prüft die Aufteilung dagegen:

```
brief P: living, kitchen, bath, hall, stair
brief E: 2 bedroom, bath, hall, stair, terrace
```

Ein Eintrag besteht aus einer Anzahl (wenn größer als eins), der Funktion eines Raums (living, kitchen, dining, bedroom, bath, wc, hall, storage, office, technical, stair, terrace…) und, falls das Briefing eine nennt, einer Fläche in m². Nennt das Briefing eine Zahl eindeutig (P+1E, ein eingeschossiges Haus, drei Schlafzimmer, *trei dormitoare*), korrigiert Lapin die Zusammenfassung damit und fügt bei einem mehrgeschossigen Haus jedem Geschoss die Treppe und einen Flur hinzu. Die Zeilen stehen ganz oben in der Layout-Zelle, wo Sie sie wie jede andere Zeile lesen und bearbeiten können.

Die Anforderungsliste beginnt dann mit den Prüfungen des Briefings, markiert als *brief*: den Geschossen, jedem vom Briefing gewünschten Raum auf seinem Geschoss (und seiner Nettofläche innerhalb von 15 %, falls das Briefing eine angibt), nichts auf einem Geschoss, was das Briefing nicht verlangt hat (Flure ausgenommen), sowie der Treppe auf jedem Geschoss. Fahren Sie über einen Eintrag, um die betreffenden Räume hervorzuheben. Verfehlt die Aufteilung des Modells sie, fragt Lapin ein weiteres Mal nach, nennt ihm, was das Briefing verlangt und was die Aufteilung hat ("the brief asks for 2 bedroom on E; the layout has none there; on P: bed1, bed2"), und behält die Antwort mit den wenigsten Fehlern. Kleine Modelle verfehlen manche noch immer: Korrigieren Sie die Schnittbäume von Hand, oder schreiben Sie darunter einen Prompt, der darum bittet, die fehlgeschlagenen Prüfungen zu beheben.

![Die Layout-Zelle des Beispiels: das Erdgeschoss unter seinem Text gezeichnet, die Anforderungen erfüllt](shots/space-layout-cell.webp)

Ändern Sie eine Achse oder eine Dicke in der Berechnung, klicken Sie auf **Alle ausführen**, und das Haus folgt, unter Beibehaltung seiner IDs.

![Die Ergebniszelle: Nettoflächen im Vergleich zu ihren Zielflächen, Verglasung, Anforderungen](shots/space-layout-result.webp)
