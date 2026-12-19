---
title: Regeln
order: 53
summary: Die Grenz- und Richtwerte, aus denen Lapin-Werkzeuge ihre Vorschläge ableiten, als lesbare und bearbeitbare Daten – Treppengrenzwerte, Betonstähle, Durchmesser und Haken, Mindestdachneigungen, Schraubenfestigkeitsklassen, Teilsicherheitsbeiwerte und Nutzlasten; ein Paket für Ihr Land; gegen das Projekt geprüft, nie aufgezwungen.
---

Lapins Werkzeuge arbeiten mit Zahlen: wie hoch eine Steigung höchstens sein darf, aus welchen Stählen ein Bewehrungsstab bestehen kann, die Mindestneigung einer Dacheindeckung. **Verwalten → Projekteinstellungen… → Regeln…** zeigt diese Zahlen in Tabellen, sodass Sie sie einsehen, an die Norm Ihres Landes oder die Gepflogenheiten Ihres Büros anpassen und im Projekt aufbewahren können.

![Verwalten → Projekteinstellungen… → Regeln](shots/rules-dialog.webp)

> Jeder Wert unter Regeln ist ein **Richtwert**. Die von Lapin mitgelieferten stammen von Lapin und nicht aus einem Normenwerk; die von Ihnen gesetzten sind Ihre eigenen. Prüfen Sie sie gegen die geltende Norm, bevor Sie sich darauf stützen.

## Nichts wird abgelehnt

Eine Regel ist ein Vorschlag. Das Treppen-Werkzeug strebt die in den Regeln genannte Steigung an, ein neuer Bewehrungsstab übernimmt den dort aufgeführten Stahl, bei einem Dach unter der Mindestneigung seiner Eindeckung erscheint eine Warnung. Sie können jederzeit zeichnen, was Sie möchten: Die Werkzeuge schlagen vor und warnen, lehnen aber niemals etwas ab.

## Die Pakete

Ein **Paket** ist ein benannter Satz von Regeln: entweder alle oder nur ein Teil davon (was es auslässt, kommt aus den darunterliegenden Paketen und danach aus denen von Lapin).

- **Romania (indicative)** ist Lapins eigenes Paket, markiert als *Lapin, indicative*. Es enthält die Werte, die die Werkzeuge schon immer verwendet haben (STAS 2965 und NP 063 für Treppen, SR EN 1992-1-1 für Bewehrungsstäbe). Es ist schreibgeschützt: **Duplizieren** erzeugt zum Ändern eine Kopie im Projekt.
- **Dieses Projekt** listet die von Ihnen erstellten Pakete auf. Sie reisen in der Projektdatei mit.

Wählen Sie links in der Liste ein Paket aus, um es anzusehen. **In diesem Projekt verwenden** macht es zu dem Paket, das die Werkzeuge lesen (*In Verwendung* kennzeichnet es). **Duplizieren** kopiert das gezeigte Paket, **Löschen** entfernt eines Ihrer Pakete (das Projekt fällt auf das von Lapin zurück, falls es in Verwendung war), und **Name** sowie **Beschreibung** Ihrer eigenen Pakete lassen sich bearbeiten, samt den Angaben des Pakets über sich selbst: **Land**, **Ausgabe der Normen**, aus der seine Werte stammen (Regeln ändern sich: Ein Paket nennt die Ausgabe, der es folgt), **Sprache** (ein zweibuchstabiger Code wie sv) und **Quellen, eine pro Zeile**. Sie reisen mit dem Paket in seiner Datei mit.

**Exportieren…** schreibt das Paket als `.lapinrules`-Datei und **Importieren…** liest eine solche wieder als Paket des Projekts ein: So wandern die Regeln eines Büros oder eines Kollegen zwischen Projekten.

## Mehrere Pakete gleichzeitig

Ein Projekt kann mehrere übereinandergestapelte Pakete lesen: das Paket eines Landes ganz unten, ein Büropaket darüber und Lapins Werte unter allen. Jeder Wert stammt aus dem obersten Paket, das ihn enthält, danach aus den darunterliegenden und zuletzt von Lapin. Ein Paket muss also nicht alles enthalten: Ein Büropaket, das nur die Steigung von Wohnhaustreppen ändert, überlässt jeden anderen Wert den Paketen darunter.

**Pakete, die dieses Projekt liest** listet den Stapel auf, das oberste zuerst. **Obenauf legen** legt das gezeigte Paket über die vom Projekt gelesenen; die Pfeile verschieben ein Paket nach oben oder unten, und × nimmt es aus dem Stapel (das Paket bleibt im Projekt). **In diesem Projekt verwenden** macht das gezeigte Paket zum einzigen, das das Projekt liest. Jeder Schritt lässt sich rückgängig machen.

**Woher jeder Wert kommt** zeigt für den geöffneten Reiter jeden Wert so, wie das Projekt ihn liest, samt dem Paket, aus dem er stammt (*Lapins Werte* dort, wo kein Paket einen vorgibt). Ein eigenes Paket, das einen Reiter belegt, kann ihn mit **Den darunterliegenden Paketen überlassen** freigeben: Seine Werte kommen dann aus den darunterliegenden Paketen.

![Zwei gestapelte Pakete und woher jeder Wert kommt](shots/rules-stack.webp)

## Was ein Paket enthält

Je ein Reiter für jeden Teil des Pakets, den die Module des Projekts lesen:

- **Treppen.** Eine Spalte für jeden **Treppensatz** (Wohnhaus, Öffentlich, Eingang und Rampe sowie die Sätze, die Sie mit **Name des neuen Satzes** hinzufügen): Steigung, Auftritt und Schrittmaß (2 Steigungen + 1 Auftritt), jeweils mit Mindest-, Ziel- und Höchstwert, Mindestbreite, Durchgangshöhe, kleinster und größter Stufenzahl je Lauf sowie steilster Neigung. Ein Mindestwert über seinem Höchstwert wird mit Hinweis abgewiesen. Ein Treppentyp wählt seinen Satz im Reiter **Regeln** (siehe [Treppen](stairs.md)).
- **Bewehrung.** Die **Angebotene Stähle** und der **Stahl eines neuen Stabes**; für jeden Stahl eigenes **Symbol**, **fyk** und **Duktilität** (ein Stahl mit Symbol schreibt seine Stäbe damit, sodass `4-RB9` und `4-DB16` gemeinsam in einem Projekt stehen, während der Rest der Beschriftung der Schreibweise folgt; sein fyk wird bei den Betonbemessungen verwendet, wenn die Bemessungswerte *fyk vom Stahl der Stäbe* sagen; leer: das Symbol der Schreibweise und Lapins fyk für eigene Stähle), die **Angebotenen Durchmesser**, die **Biegerolle** (der Biegedurchmesser, ein Vielfaches von Ø je Stabdurchmesser) sowie die **Haken** (der gerade Schenkel, ein Vielfaches von Ø je Hakenwinkel) und der **Kleinste Hakenlänge**. Die Stahl- und Durchmesserlisten der Bewehrungswerkzeuge und der Eigenschaften stammen hierher; ein neuer Stab übernimmt Stahl, Hakenschenkel und – falls die Biegerolle von Lapins abweicht – Biegeradius von hier (siehe [Einfache Bewehrung](rebar.md)).

![Eigenes Symbol, fyk und Duktilität eines Stahls](shots/rules-steels.webp)

- **Dächer.** Die **Kleinste Neigung** jeder **Eindeckung**: Ein Dach darunter löst eine Warnung aus, da es Wasser möglicherweise nicht abführt.
- **Lasten.** Die **Beiwerte-Sätze**, die die Lastkombinationen lesen (siehe [Lasten](loads.md)): Lapins `en` (EN 1990 Anhang A1, empfohlene Werte) und `cr0` (CR 0-2012) sowie die Sätze, die Sie mit **Name des neuen Satzes** hinzufügen (jeder startet vom gezeigten). Für den gewählten Satz: sein **Kürzel**, γG,sup, γG,inf, γQ, ξ und der **Ausdruck** (6.10 oder 6.10a und 6.10b), mit dem ein Projekt startet; **γd nach Sicherheitsklasse** für Regeln, die die Sicherheitsklasse auf die Lastseite legen (γd multipliziert die ungünstigen Einwirkungen der Grenzzustände der Tragfähigkeit; ohne Klasse γd 1); **ψ für Schnee nach s0,k des Standorts** für Regeln, die ψ für Schnee anhand der Schneelast angeben (ohne Zone: ψ aus der Tabelle; mit Zonen nimmt das s0,k des Standorts die letzte erreichte Zone); **ψ nach Nutzungskategorie**; sowie die **Nutzlasten, qk** jeder Nutzungskategorie. Ein Projekt wählt seinen Satz und seine Sicherheitsklasse unter Lasten → Kombinationen. Lapins beide Sätze enthalten exakt die Werte, die die Kombinationen schon immer verwendet haben, sodass ein Projekt mit Lapins Paket dieselben Kombinationen liefert wie mit einer Kopie davon.

  Wo Ihre Regeln ihre Kombinationen als Liste statt als Ausdruck nach EN 1990 schreiben (ein Faktor je Einwirkungsgruppe, etwa 1,5 (DL + LL) und 1,2 (DL + LL + WL)), tragen Sie sie unter **Aufgelistete Kombinationen** zeilenweise ein: `name | G=1.5 Q=1.5`, oder `name | sls-characteristic | G=1 Q=1` für eine Gebrauchstauglichkeits-Kombination. G sind die ständigen Einwirkungen, Q die Nutzlasten, S der Schnee, W der Wind; eine in der Zeile nicht genannte Gruppe bleibt unberücksichtigt. Ein Satz mit Liste erzeugt seine Tragfähigkeits-Kombinationen aus der Liste (eine je Windrichtung oder Schneeanordnung), nicht aus dem Ausdruck und γ; ohne Gebrauchstauglichkeits-Zeilen werden diese weiterhin aus ψ gebildet. Erdbebenkombinationen bleiben die des Projekts.

![Aufgeführte Kombinationen in einem Satz](shots/rules-combinations.webp)

![Der Reiter Lasten eines Pakets](shots/rules-loads.webp)

- **Klima.** Eine Liste von Regionen – für Schweden die Kommun, für ein anderes Land sein Kreis oder seine Gemeinde: **Die Regionen heißen** benennt sie (Kommun, County), und jede Zeile nennt **sk** der Region (charakteristische Bodenschneelast, kN/m²) sowie **vb,0** (Grundwindgeschwindigkeit, m/s; qb = ½ · 1,25 kg/m³ · vb,0² steht daneben) oder, wo Ihre Regeln den Geschwindigkeitsdruck angeben, ihr **qb** (kN/m²). Fügen Sie eine Region über **Name der neuen Region** hinzu oder nutzen Sie **Liste einfügen…** für Zeilen aus einer Tabellenkalkulation (Name, sk, vb,0, Spalten durch Tabulatoren oder Semikolons getrennt; eine Kopfzeile wird übersprungen, eine bereits vorhandene Region übernimmt die eingefügten Werte). Ein Projekt wählt seine Region unter Lasten → Schnee und Wind (siehe [Lasten](loads.md)). Lapins eigenes Paket enthält keine Regionen.

![Der Reiter Klima eines Pakets](shots/rules-climate.webp)

- **Barrierefreiheit.** Die kleinste lichte Breite einer Tür (im Rahmen, wie ihre Beschriftung `{clearWidth}` schreibt), die Mindestbreite eines Flurs (ein Raum der Funktionen, die **Flure sind Räume mit den Funktionen** nennt, standardmäßig Circulation, an seiner schmalsten Stelle bis zu den Oberflächen), der **Wendekreis, Durchmesser**, den ein Raum der genannten Funktionen aufnehmen muss (standardmäßig Wohnräume, Schlafzimmer, Küchen, Bäder, WCs und Flure), sowie ob **Rampen** gegen den Treppensatz Rampe geprüft werden (dessen steilste Neigung und Mindestbreite, sodass der Grenzwert nur einmal hinterlegt wird). Ein leeres Feld wird nicht geprüft: Lapins eigenes Paket prüft nichts davon, sodass die Prüfung eines Projekts unverändert bleibt, bis ein Paket Werte vorgibt.

![Der Reiter Barrierefreiheit eines Pakets](shots/rules-accessibility.webp)

- **Rettungswege.** Was Ihre Brandschutzvorschriften zu Ausgängen und Breiten festlegen (Stufe 1 der Rettungswege: Kapazitäten, noch ohne verfolgte Wege). **Personen nach Raumnutzung**: die Fläche je Person (m² pro Person) oder eine feste Personenzahl nach der Funktion der Räume; fügen Sie eine Funktion hinzu oder nutzen Sie **Liste einfügen…** (Funktion, m² pro Person oder Personen in einer dritten Spalte). **Breiten**: die lichte Breite, die die Personen benötigen, je Person und in Stufen (eine Mindestbreite bis zu so vielen Personen, danach eine Zusatzbreite je angefangener Anzahl weiterer Personen; der größere der beiden Werte gilt), die kleinste lichte Breite einer Fluchttür, die Mindestbreite einer notwendigen Treppe, die Personenzahl, ab der die Türen eines Raumes zusammen bemessen werden, und die kleinste lichte Höhe der Türen eines großen Raumes. **Die Ausgänge eines Geschosses**: der breiteste als blockiert angenommen, wenn ein Geschoss zwei oder mehr hat (die vorsichtige Vorgabe, solange die Wege nicht verfolgt werden), oder alle gezählt. **Weglängen** (gemessen ab Stufe 3): entlang der Lauflinie, mit Wandabstand oder direkt × Faktor. **Die Klassen des Gebäudes und ihre Weglängen**: die Gebäudeklassen und Wegekategorien Ihrer Vorschrift sowie für jede Klasse (und Kategorie) der längste Rettungsweg mit einem Ausgang, mit mehreren und der längste Stichgang. Lapins eigenes Paket enthält nichts davon, sodass nichts geprüft wird, bis Ihr Paket es angibt. Ein Beispiel eines ungarischen Pakets (OTSZ, Richtwert, aus Angaben eines Nutzers: die Breitentabelle, die 900-mm-Tür, die 1,95-m-Türen für Räume über 50 Personen, die Klassen A–E) liegt unter `docs/examples/escape-routes/` in Lapins Repository: Importieren Sie es und tragen Sie Personenfaktoren und Weglängengrenzen aus der geltenden Vorschrift ein.

- **Schreibweise.** Die Texte, die Zeichnungen und Listen schreiben, für ein Land oder ein Büro: das Stabsymbol und wie eine Beschriftung die Anzahl (`4-DB16`), den Abstand (`@ 150 c/c`), die Überschriften einer Liste oder das Vorzeichen einer Ebene schreibt. Die Texte des Pakets liegen unter denen des Projekts (dem Block **Schreibweise** der Bewehrungseinstellungen und der Ebenen: Eine dort gewählte Vorgabe oder ein dortiger Text überschreibt das Paket; ein vom Paket gelieferter Text ist dort mit *Aus den Regeln* markiert). Jede Schreibweise (Bewehrung, Ebenen…) zeigt die **Vorgabe** des Pakets und ein Feld für jeden Text samt den Platzhaltern, die er liest: Tragen Sie den eigenen Text des Pakets dort ein oder lassen Sie es für den der Vorgabe bzw. von Lapin leer; **Diese Notation leeren** entfernt Vorgabe und Texte des Pakets. Ein Text, der einen Platzhalter nennt, den seine Schreibweise nicht kennt, wird mit einem roten `{token} ?` markiert, und die Regelprüfung meldet ihn. **Notation des Projekts übernehmen** kopiert den Inhalt der Projektschreibweise in das Paket, sodass Sie die Schreibweise auch einmal dort einstellen können, wo Sie sie gezeichnet sehen, und sie danach im Paket sichern. Eine Formel funktioniert im Text eines Pakets wie im Projekt: `{= if(steel == 'SR24', 'RB', 'DB')}{d}` schreibt RB vor dem Durchmesser eines glatten Stahls und DB vor den anderen. Lapins eigenes Paket enthält nichts davon.

![Der Reiter Schreibweise eines Pakets](shots/rules-notation.webp)

- **Schrauben.** Die Schraubenfestigkeitsklassen, die ein Stahlanschluss erhalten kann (Lapins 4.6, 5.6, 8.8 und 10.9; Ihre eigenen, etwa A325 oder A490, zum Paket hinzugefügt). Der Reiter listet die Klassen als Namensspalte: Ändern Sie einen Namen direkt, **Diese Klasse aus der Liste entfernen** über das × (eine Klasse bleibt immer erhalten), oder tippen Sie eine **Neue Klasse** ein und drücken Enter oder **Klasse hinzufügen**. Die Klassenliste eines Stahlanschlusses – in seinen Eigenschaften und bei den Hallenanschlüssen – ist diese Liste (eine Klasse, die ein Anschluss bereits besitzt, bleibt für ihn weiterhin verfügbar). Lapins eigenes Paket ist schreibgeschützt: Duplizieren Sie es, um die Klassen zu ändern.

## Projekt prüfen

**Projekt prüfen** listet nach Modulen geordnet auf, was im Projekt von den verwendeten Regeln abweicht: ein Treppentyp, dessen Steigung nicht der des Pakets entspricht, ein Bewehrungsstab aus einem Stahl, den das Paket nicht anbietet, ein Dach unter seiner Mindestneigung, ein Stahlanschluss mit einer im Paket fehlenden Schraubenklasse, sowie – sofern die Barrierefreiheit des Pakets es angibt – eine Tür schmaler als ihre kleinste lichte Breite, eine Rampe steiler (oder schmaler) als der Rampensatz, ein Flur schmaler als seine Mindestbreite, ein Raum, der den Wendekreis nicht aufnimmt, sowie – sofern die Rettungswege des Pakets es angeben – ein Geschoss, dessen Ausgänge für seine Personenzahl zu schmal sind (oder das keine hat), eine Fluchttür schmaler als ihre kleinste lichte Breite, die Türen eines großen Raumes zusammen zu schmal oder zu niedrig, eine notwendige Treppe zu schmal, eine Gebäudeklasse des Projekts, die das Paket nicht aufführt, und für jedes geprüfte Geschoss der Hinweis, dass Erreichbarkeit und Unabhängigkeit der Ausgänge noch nicht verifiziert sind. Klicken Sie auf eine Zeile, um das Element auszuwählen, von dem sie spricht. Die Prüfung verändert nichts.

## Fluchtwegkapazitäten

**Architektur → Raum → Fluchtwegkapazitäten…** zeigt Stufe 1 der Rettungswege für das gesamte Projekt, bei jedem Öffnen aus den verwendeten Regeln neu berechnet (nichts wird gespeichert):

- **Das Gebäude**: **Brandschutzklasse**, **Wegkategorie** und **Sprinkler** des Projekts, anhand derer die Weglängengrenzen der Regeln gelesen werden; die Grenzen für diese Klasse werden angezeigt (sie werden geprüft, sobald die Wege verfolgt werden). Eine im Paket nicht aufgeführte Klasse bleibt erhalten, und Projekt prüfen meldet dies.
- **Geschosse**: die Personenzahl jedes Geschosses (Räume einer nicht aufgeführten Funktion erscheinen als `+n ?`), seine Ausgänge mit ihren lichten Breiten, die für die Personen erforderliche Breite, die vorhandene Breite der Ausgänge (abzüglich des breitesten, wenn dieser als blockiert gilt) und ob sie ausreicht.
- **Liste der Fluchtkapazitäten** und **Liste der Personenbelegung** erzeugen die beiden Tabellen als Listen (im Projektbrowser unter Listen) für Pläne und Exporte.

Die Daten stammen aus den Eigenschaften der Elemente im Abschnitt **Flucht**, jede Änderung ein Rückgängig-Schritt: Eine Tür ist ein **Geschossausgang**, ein **Endausgang**, **Keine Fluchttür** (Aufzug, Abstellraum: von den Prüfungen ausgenommen) oder eine gewöhnliche Tür auf dem Weg, mit angezeigter lichter Öffnung; ein Raum zeigt seine Personenzahl und woher sie kommt, nimmt eine eigene Anzahl an (**Personen, eingegeben**) und kann ein **Sicherer Bereich** sein (ein geschützter Vorraum, der Außenbereich: er zählt niemanden); eine Treppe kann eine **Geschützte Treppe** sein. In IFC schreibt eine Ausgangstür `Pset_DoorCommon.FireExit`, eine notwendige Treppe `Pset_StairCommon.FireExit`, ein Raum sein `Pset_SpaceOccupancyRequirements.OccupancyNumber` und Lapins Satz `Lapin_Egress` die Art des Ausgangs sowie den sicheren Bereich.

Ob jeder Raum einen Ausgang erreicht, die Weglängen und die Stichgänge kommen mit den nächsten Stufen (docs/plan-escape-routes.md); bis dahin meldet die Prüfung, dass Erreichbarkeit und Unabhängigkeit der Ausgänge nicht verifiziert sind.

## Auf Treppentypen anwenden

Ein Treppentyp behält die Regeln, mit denen er angelegt wurde, sodass eine Änderung am Paket eine bereits gezeichnete Treppe nicht verschiebt. **Auf Treppentypen anwenden** kopiert die verwendeten Regeln in jeden Treppentyp, wobei jeder seinen Satz behält, in einem Rückgängig-Schritt. Lapin meldet, wie viele Typen geändert wurden, oder dass alle bereits den Regeln folgen.

![Projekt prüfen](shots/rules-check.webp)

## Ein Paket für Ihr Land

Lapin liefert ein Paket mit, das für Rumänien, und seine Werte sind Richtwerte. Um nach den Regeln eines anderen Landes zu arbeiten, erstellen Sie daraus ein Paket. Die Regeln eines Landes können als ein einziges Paket oder in kleinen Teilen (Lasten, Treppen, Bewehrung, Schreibweise…) vorliegen, von denen jeder nur seine eigenen Reiter enthält, sodass ein Anwender die benötigten Teile übereinanderstapelt:

1. **Duplizieren** Sie *Romania (indicative)* und benennen Sie die Kopie nach Land, Teil und Ausgabe, etwa *India, loads (IS 875-2)*. Tragen Sie **Land**, **Ausgabe der Normen**, **Sprache** und **Quellen, eine pro Zeile** ein (die Vorschrift, ihr Jahr, ein Link).
2. Ändern Sie die Reiter nach Ihren Regeln: die Sätze für Treppen, Rampen und Eingänge, Stähle, Durchmesser und Haken, Mindestdachneigungen, Schraubenklassen, Lasten (einen eigenen Beiwerte-Satz mit γd nach Sicherheitsklasse und ψ für Schnee nach s0,k, oder seine aufgeführten Kombinationen; die Nutzlasten), das Klima (sk und vb,0 nach Region), Barrierefreiheit (Tür- und Flurbreiten, Wendekreis, geprüfte Rampen) und die Schreibweise (tippen Sie sie im Reiter Schreibweise ein oder stellen Sie sie in den Schreibweise-Blöcken des Projekts ein und wählen dann **Notation des Projekts übernehmen**). Überlassen Sie bei einem Teilpaket jeden nicht geänderten Reiter mit **Den darunterliegenden Paketen überlassen** den darunterliegenden Paketen.
3. Wählen Sie **In diesem Projekt verwenden** (oder **Obenauf legen** über einem anderen Teil), wählen Sie dann unter Lasten → Kombinationen den neuen Beiwerte-Satz und unter Lasten → Schnee und Wind die Region des Standorts, und klicken Sie auf **Projekt prüfen**.

Tippen Sie die Werte einzeln selbst aus der geltenden Ausgabe ab. Kopieren Sie keine Normtexte oder ganze Tabellen in ein Paket: Manche behördlichen Vorschriften dürfen frei zitiert werden, Normen (EN und ihre nationalen Ausgaben) sind jedoch urheberrechtlich geschützt, und ein Paket bleibt schlank mit genannten Quellen. Ein Paket ist stets als Richtwert markiert: Seine Werte müssen Sie selbst prüfen.

Um das Paket zu teilen, nutzen Sie **Exportieren…** als `.lapinrules`-Datei für Ihre Kollegen oder bieten Sie es allen Lapin-Nutzern über den [Extension Store](extensions.md) an: Sein Manifest ist vom Typ `rules`, trägt `"indicative": true`, nennt eine Lizenz wie `CC0-1.0` oder `CC-BY-4.0` sowie die Sprachen seiner Texte (`"languages": ["sv"]`) und gelangt über einen Pull Request in den Katalog. Vor der Aufnahme wird es geprüft.
