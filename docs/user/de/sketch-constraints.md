---
title: Skizzen-Zwangsbedingungen
order: 88
summary: Halten Sie die Formen einer Skizze mit Zwangsbedingungen (horizontal, tangential, gleich, fixiert…) und Bemaßungen zusammen, sehen Sie, wie frei sie noch ist, und lassen Sie eine geänderte Bemaßung den daraus erzeugten Körper verschieben.
---

## Was Zwangsbedingungen sind

Eine Skizze ist die Gesamtheit der auf einer Ansicht gezeichneten Formen: auf einem Grundriss, einem Schnitt, einer Ansicht oder einer Referenzebene. Eine **Zwangsbedingung** ist eine Regel für diese Formen, die beim Bearbeiten gültig bleibt: *diese Seite ist horizontal*, *diese beiden sind gleich*, *dieser Punkt liegt auf jenem Kreis*. Eine **Bemaßung** ist eine Zwangsbedingung mit einem Zahlenwert: *diese Seite ist 4 m lang*. Die Skizze wird bei jeder Änderung vom Kern neu gelöst, sodass sich das von den Regeln Verknüpfte gemeinsam bewegt und ein daraus erzeugter Körper, ein Sweep oder ein Bauteil folgt.

Zwangsbedingungen gehören zur Skizze und werden mit dem Projekt gespeichert. Sie werden nicht nach IFC exportiert; die gelösten Formen hingegen schon.

## Die Werkzeuge für Zwangsbedingungen

**Studio → Zwangsbedingungen** sowie dieselbe Gruppe auf der Registerkarte **Zeichnen** bieten für jede Art ein Werkzeug in zwei Listen: **Geometrisch** ▾ und **Abmessungen** ▾; ihre Buchstabenkürzel (CNC, CNH…) starten sie wie gewohnt. Jedes Werkzeug fragt in der Ansicht nach dem, was es benötigt: Klicken Sie auf einen Punkt, eine Kante, einen Kreis oder einen Bogen. Der Teil unter dem Cursor leuchtet auf und wird benannt (*Scheitelpunkt*, *Anfang*, *Ende*, *Mittelpunkt*, *Kante*, *Kurve*) und fängt wie beim Zeichnen. Sind alle Auswahlen vollständig, wird die Zwangsbedingung erstellt und das Werkzeug bleibt für die nächste aktiv; **Esc** beendet es.

![Ein Werkzeug hebt die Kante unter dem Cursor hervor und benennt sie](shots/sketch-constraints-pick.webp)

![Die Gruppe Zwangsbedingungen auf der Registerkarte Studio](shots/sketch-constraints-ribbon.webp)

| Werkzeug | Sie wählen | Ergebnis |
|---|---|---|
| Koinzident | zwei Punkte | ein Punkt |
| Punkt auf Objekt | einen Punkt, dann eine Linie, einen Kreis oder einen Bogen | der Punkt bleibt darauf |
| Horizontal, Vertikal | eine Linie oder zwei Punkte | waagerecht, lotrecht |
| Parallel, Senkrecht | zwei Linien | |
| Tangential | eine Linie und einen Bogen, zwei Bögen oder zwei Enden (eine Bogenseite einer Polylinie zählt hier sowie bei Gleich, Punkt auf Objekt, Radius und Durchmesser als Bogen) | berührend, nicht schneidend |
| Gleich | zwei Linien oder zwei Kreise oder Bögen | gleiche Länge oder gleicher Radius |
| Symmetrisch | zwei Punkte, dann eine Linie oder einen Punkt | daran gespiegelt |
| Mittelpunkt | einen Punkt, dann eine Linie | in ihrer Mitte |
| Fixieren | einen Punkt, eine Linie, einen Kreis oder eine ganze Polylinie | an Ort und Stelle gehalten |

Lässt sich die zweite Wahl auf mehrere Arten deuten (zwei Formen treffen sich an einer Ecke), gilt der Klick dem passenden Teil der ersten Form; klicken Sie ein weiteres Mal auf die andere, um jene zu wählen. Eine Auswahl, die die Zwangsbedingung nicht bilden kann, wird in der Befehlszeile mit dem Hinweis abgelehnt, was erforderlich ist.

Die Eingabe eines Befehls funktioniert ebenso: `CNHORIZONTAL`, `CNFIX`, `CDIM`… stehen im Tooltip jedes Werkzeugs.

Die Gruppe enthält außerdem **Treibend machen**, **Getrieben machen**, **EQ** und **Zwangsbedingungen aufzeichnen** (weiter unten). Sie funktionieren in gleicher Weise für Zeichnungen eines Grundrisses, eines Schnitts, einer Ansicht oder einer Referenzebene, für eine Skizze auf einer Fläche in 3D und in der Skizze eines Bauteils:

| Wo | Zwangsbedingungen | Treibende Bemaßungen | Formeln | EQ | Fixieren |
|---|---|---|---|---|---|
| Zeichnungen eines Grundrisses, Schnitts, einer Ansicht oder Referenzebene | bleiben erhalten | ja | Zahlen | bleibt erhalten (Gleich auf der Maßkette) | ja |
| Eine Skizze auf einer Fläche in 3D | bleiben erhalten | ja | Zahlen | bleibt erhalten | ja |
| Die Skizze eines Bauteils | im Bauteil gespeichert | ja | die Parameter des Bauteils (`=W/2`) | bleibt erhalten | ja |
| Skizzenbretter für Umriss, Treppe und Wandprofil | helfen beim Zeichnen, entfallen bei Fertig | ja | nein | ja | ja |

![Die Gruppe Zwangsbedingungen auf der Registerkarte Zeichnen](shots/sketch-constraints-draft-ribbon.webp)

## Eine Zeichnungsbemaßung, die treibt

Eine mit den Zeichenwerkzeugen gezeichnete Bemaßung (`DIMLINEAR`, `DIMALIGNED`), deren beide Enden auf gezeichneten Punkten sitzen (den Enden einer Linie, den Ecken einer Polylinie), lässt sich zu einer Bemaßung der Skizze machen: Wählen Sie sie aus und klicken Sie auf **Treibend machen** (auch im Rechtsklickmenü, oder tippen Sie `DRIVING` und wählen sie). Sie wird mit dem gemessenen Wert zur treibenden Bemaßung der Skizze, gezeichnet genau dort, wo sie stand (horizontale und vertikale bleiben horizontal und vertikal); doppelklicken Sie auf ihren Wert, um ihn zu ändern, und die Form folgt. Eine Bemaßung an einer Wand oder einem anderen Element bleibt beim Element.

Wählen Sie eine Skizzenbemaßung aus und klicken Sie auf **Getrieben machen** (oder **D**, oder die Plakette **D** daneben): Eine, die aus einer Zeichnungsbemaßung entstand, wird wieder zu jener messenden Bemaßung an demselben Objekt wie zuvor; jede andere wird zu einer Referenzbemaßung, in Klammern dargestellt. **D** auf einer getriebenen Bemaßung macht sie mit ihrem aktuell gemessenen Wert wieder treibend. Jeder Vorgang ist ein Rückgängig-Schritt.

![Eine Zeichnungsbemaßung treibend gemacht und auf 3 m gesetzt](shots/sketch-constraints-driving.webp)

## EQ in einer Skizze

**EQ** auf einer Zeichnungsmaßkette, deren sämtliche Punkte auf gezeichneten Punkten sitzen (im Rechtsklickmenü **EQ: gleichmäßig verteilen**, die Schaltfläche **EQ** oder `EQ` bei ausgewählter Maßkette), verteilt die Punkte gleichmäßig, während ihre Enden bleiben, und hält sie so: Die Skizze erhält für jeweils drei aufeinanderfolgende Punkte, gemessen entlang der Kette, eine Gleich-Zwangsbedingung, und jede spätere Bearbeitung behält die Teilung bei. **EQ: Werte anzeigen** blendet die Werte wieder ein. Auf einer Maßkette an Wänden oder anderen Elementen teilt EQ sie einmalig auf, wie bisher. Ist keine Maßkette ausgewählt, startet **EQ** das Gleich-Werkzeug: zwei Linien oder zwei Kreise bzw. Bögen mit gleicher Länge oder gleichem Radius.

## Bemaßungen

**Bemaßung** ist das intelligente Werkzeug: Was Sie auswählen, bestimmt, was gemessen wird. Zwei Punkte oder ein Punkt und eine Linie: der Abstand. Eine Linie: ihre Länge (**Enter** drücken), oder eine zweite Linie für den Winkel dazwischen. Ein Kreis oder ein Bogen: sein Radius. Geben Sie dann den Wert ein:

- eine Zahl, auf Wunsch mit Einheit (`4 m`, `250 mm`, `45°`);
- `=formula` aus den Parametern des Bauteils, dessen Rezept die Skizze verwendet (`=W / 2`);
- `Name = value` (`Slot = 400`) in einer Bauteilskizze im Bauteile-Editor: Das Bauteil erhält einen Parameter dieses Namens mit diesem Wert, und die Bemaßung wird in einem Rückgängig-Schritt daran gebunden. Hat das Bauteil bereits einen Parameter dieses Namens, übernimmt er den Wert;
- **Enter**, um das aktuelle Maß der Form zu behalten;
- `Driven` für eine **Referenzbemaßung**: Sie misst nur und treibt nicht.

Schlüsselwörter nach einer Auswahl wechseln die Art: `X` und `Y` für den horizontalen oder vertikalen Abstand, `D` für den Durchmesser. **Horizontaler Abstand**, **Vertikaler Abstand**, **Radius**, **Durchmesser** und **Winkel** sind dasselbe Werkzeug für je eine Art.

Eine Bemaßung wird wie eine Zeichnungsbemaßung mit ihrem Wert gezeichnet. Eine **getriebene** Bemaßung steht in Klammern und ist gestrichelt. Eine Formel-Bemaßung zeigt ihren Wert und beim Überfahren mit der Maus ihre Formel. Winkel haben ein Vorzeichen, gegen den Uhrzeigersinn, in Grad.

## Symbole, Auswählen und Bearbeiten

Jede andere Zwangsbedingung trägt ein kleines Symbol neben dem, was sie hält: **H**, **V**, **∥**, **⊥**, ein Schloss für Fixieren sowie Zeichnungen für Koinzident, Punkt auf Objekt, Tangential und Symmetrisch. Zusammenstehende Symbole fächern auf, damit keines ein anderes verdeckt.

- Klicken Sie auf ein Symbol oder eine Bemaßung, um es auszuwählen (Umschalt fügt hinzu); **Entf** entfernt die Auswahl als einen Rückgängig-Schritt.
- **Doppelklicken** Sie auf eine Bemaßung, um ihren Wert direkt in dem sich öffnenden Feld zu ändern: eine Zahl oder `=formula`. Eine getriebene Bemaßung wird treibend, sobald Sie ihr einen Wert geben, sofern das die Skizze nicht überbestimmt.
- **Ziehen** Sie eine Bemaßung an ihrem Wert oder ihrer Maßlinie, um sie zu platzieren: Sie folgt dem Cursor und bleibt beim Loslassen dort, als ein Rückgängig-Schritt. Eine noch nicht platzierte Bemaßung steht außerhalb ihrer Formen auf der abgewandten Seite. Eine platzierte behält ihre Lage relativ zu dem, was sie misst, und bewegt, dreht und spiegelt sich mit ihren Formen mit.
- Eine platzierte Bemaßung lässt sich zurücksetzen: Wählen Sie sie aus und drücken Sie **A** oder klicken Sie auf die kleine Schaltfläche **A** neben ihrem Wert (*Automatische Position*); sie steht wieder außerhalb ihrer Formen, als ein Rückgängig-Schritt.
- Das Auge auf der Plakette unten blendet die Zwangsbedingungen in dieser Ansicht aus und wieder ein. Die Einstellung wird für die Ansicht gemerkt.

![Eine direkt bearbeitete Bemaßung](shots/sketch-constraints-edit.webp)

## Wie frei die Skizze ist

Eine Plakette am unteren Rand der Ansicht sagt, was der Solver ermittelt hat, solange die Ansicht Zwangsbedingungen enthält oder ein Zwangsbedingungs-Werkzeug aktiv ist:

- **N Freiheitsgrade**: Die Skizze kann sich noch auf N Arten bewegen oder ändern. Ihre noch beweglichen Formen sind blau, und ihre freien Punkte tragen einen blauen Punkt.
- **Vollständig bestimmt**: Nichts bewegt sich mehr. Die Formen werden in dunkler Linienfarbe gezeichnet.
- **Widersprüchliche Zwangsbedingungen**: Zwei Regeln können nicht gleichzeitig gelten. Die beteiligten Formen und Symbole sind rot, und die zuletzt versuchte Zwangsbedingung wurde mit einer Meldung abgelehnt, die sie benennt.
- **Redundante Zwangsbedingungen**: Eine Regel, die eine andere bereits erfüllt; ihr Symbol ist bernsteinfarben. Sie schadet nicht und kann gelöscht werden.

![Die Skizze nach Horizontal und Vertikal: vier Freiheitsgrade bleiben übrig, die freien Formen sind blau](shots/sketch-constraints-free.webp)

![Die Status-Plakette](shots/sketch-constraints-chip.webp)

![Vollständig bestimmt: die Symbole, die beiden Bemaßungen und die Plakette](shots/sketch-constraints-fixed.webp)

Im Browser des Bauteile-Editors (**Studio → Teile → Bauteile-Editor**) zeigt jede Skizze die Anzahl ihrer Zwangsbedingungen und dieselben Begriffe.

## Eine Bemaßung treibt den Körper

Ändern Sie eine Bemaßung, folgt die Skizze und mit ihr alles, was aus ihr gebaut wurde: Hier wächst die Breite von 4 m auf 6 m und der extrudierte Block mit ihr.

![Dieselbe Skizze, 6 m breit](shots/sketch-constraints-wide.webp)

![Der daraus erzeugte Körper](shots/sketch-constraints-3d.webp)

## Ziehen

Ziehen Sie einen Punkt einer mit Zwangsbedingungen belegten Form an seinem Griff: Der Rest der Skizze folgt während der Bewegung den Regeln, laufend angezeigt, und beim Loslassen entsteht ein Rückgängig-Schritt. Lassen die Regeln nicht zu, dass der Punkt dorthin wandert (ein fixierter Punkt, eine Bemaßung, die gebrochen würde), erscheint die Vorschau rot mit dem Grund und der Zug wird abgelehnt. Andere Bearbeitungen (Verschieben, Stutzen, Dehnen, Versatz, Abrunden) werden genauso gelöst. Eine Regel, die einer Bearbeitung nicht folgen kann (ihre Form wurde weggeschnitten), wird mit einem Hinweis entfernt, der sagt welche und warum; sie bleibt niemals fehlerhaft stehen.

**Frei ziehen**: Halten Sie **Alt** gedrückt, während Sie einen Punkt ziehen, und der Zug wird auch dort ausgeführt, wo die Regeln ihn sonst ablehnen würden. Die im Weg stehenden Regeln entfallen (die Vorschau benennt sie: *Frei ziehen entfernt: Abstand, Fixieren*), und ein Hinweis nennt sie; die übrigen gelten weiter, sodass der Rest der Skizze seine Form behält. Ein einziges **Rückgängig** bringt sowohl den Punkt als auch die Regeln zurück.

## Zwangsbedingungen beim Zeichnen

In einer Skizze (einer Ansicht, deren Formen einen Studio-Körper bauen, einer Ansicht, die bereits Zwangsbedingungen hat, der Skizze eines Bauteils oder beim Zeichnen mit einer Rolle wie *Profil*) wird das, was die Erkennung beim Klicken findet, standardmäßig als Zwangsbedingung gespeichert. Beim gewöhnlichen Zeichnen (ein Grundriss, ein Schnitt oder eine Ansicht, die noch keine Skizze ist) ist dies standardmäßig aus, damit sich eine CAD-Zeichnung nicht mit Zwangsbedingungen füllt: Schalten Sie **Zwangsbedingungen aufzeichnen** (in der Gruppe Zwangsbedingungen oder über den Schalter **CNSTR** in der Befehlszeile) ein, um sie auch dort festzuhalten. Der Schalter gilt je nach der Ansicht, in der Sie zeichnen: Skizze und gewöhnliches Zeichnen sind getrennt. Gespeichert wird:

- ein **Endpunkt**- oder **Mittelpunkt**-Fang macht den Punkt koinzident mit ihm; ein **Mittelpunkt-auf-Kante**-Fang macht ihn zum Mittelpunkt dieser Kante; **Auf Kante**, **Quadrant** und **Schnittpunkt** legen den Punkt auf das Objekt; **Senkrecht** legt ihn auf die Kante und stellt die Seite rechtwinklig dazu;
- eine entlang der **Ortho**- oder einer **Polaren** Linie gezeichnete Seite wird horizontal oder vertikal;
- eine Linie, die nahe einer anderen gezeichneten Linie innerhalb weniger Grad zu deren Richtung gezogen wird, rastet an ihr ein und zeigt einen Hinweis **Parallel**: Die beiden Seiten werden parallel gemacht. Eine Linie, die auf einem Bogen oder Kreis beginnt und entlang seiner Tangente gezogen wird, oder die dort endet, wo sie einen gerade berührt, zeigt einen Hinweis **Tangential** und wird tangential daran gebunden (Ende an Ende, wenn sie an einem Bogenende beginnt). Beides wird bei aktivem Ortho nicht angeboten;
- eine eingegebene Länge oder ein Winkel wird zur treibenden Bemaßung; ein eingegebener Radius zu einem Radius; ein als `@width,height` eingegebenes Rechteck behält beide Maße als treibende Abstände;
- **Bogen → Tangential** (oder Enter bei der ersten Abfrage) setzt am Ende der zuletzt gezeichneten Linie oder des letzten Bogens fort: Es wird nur der Endpunkt gewählt, die Tangente am Übergang angezeigt und die Verbindung koinzident und Ende-an-Ende tangential gemacht;
- eine Regel, die der Solver beim Zeichnen ablehnt, wird aus der Aufzeichnung weggelassen, nicht die Zeichnung selbst, und ein Hinweis sagt welche und warum (*2 Zwangsbedingungen weggelassen: horizontal — …*);
- ein Rechteck besteht aus zwei horizontalen und zwei vertikalen Seiten, und eine Linie, die dort beginnt, wo die letzte endete, wird mit ihr verbunden.

Halten Sie bei einem Klick **Strg** (⌘ auf dem Mac) gedrückt, um diesen Punkt ohne Zwangsbedingungen abzusetzen. Der Schalter **CNSTR** in der Befehlszeile (Zwangsbedingungen aufzeichnen) schaltet es für den Bereich, in dem Sie zeichnen, aus und ein. Die Form und ihre Zwangsbedingungen sind ein Schritt: Ein **Rückgängig** nimmt beide weg. Eine Zwangsbedingung, die der Skizze widersprechen würde, wird ausgelassen; die Form wird dennoch gezeichnet.

![Eine Linie von der Ecke entlang der Ortho-Linie gezeichnet](shots/sketch-constraints-drawing.webp)

## Wie es weitergeht

Die Seite Bauteile erklärt, wie aus einer Skizze ein Bauteil mit Parametern wird, die von den Formeln in Bemaßungen verwendet werden.
