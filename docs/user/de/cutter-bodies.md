---
title: Schneidekörper
order: 88
summary: Ein Schneidekörper ist ein negativer Körper, der die anderen Teile seiner Baugruppe bohrt, nutet oder ausklinkt, so wie eine Tür ihre Wand schneidet. Ein in einen Schrank eingesetzter verstellbarer Einlegeboden bohrt seine eigenen Lochreihen, und diese folgen den Maßen des Schranks.
---

## Was ein Schneidekörper ist

Ein **Schneidekörper** ist ein Körper, der Material wegnimmt. Er schneidet die anderen Teile **seiner Baugruppe**, also der Gruppe, in der er steht (auch die Instanz einer Komponente ist eine Gruppe). Er schneidet nur die Teile, die er erreicht, und niemals etwas außerhalb seiner Gruppe. Auf dieselbe Weise schneidet eine Tür ihre Öffnung in ihre Wand.

- Ein Bauteil kann **Schneidekörper** enthalten: Lochreihen für Bodenträger, eine Nut für eine Rückwand, eine Ausklinkung, eine Topfbandbohrung.
- Ein ganzer Studio-Körper oder ein platziertes Bauteil lässt sich über seine Eigenschaften zum Schneidekörper machen.
- Der Schnitt wird neu berechnet, sobald sich etwas ändert. Verschieben Sie den Schrank, ändern Sie seine Höhe oder die Dicke seiner Platten oder löschen Sie den Schneidekörper, und die Platten folgen. Die Platten behalten ihre Identität (ihre GlobalIds).
- Ein Schneidekörper wird als **Geisterkörper** gezeichnet: seine orangefarbenen Kanten, ohne Flächen, in jeder Darstellungsqualität durch die geschnittenen Platten hindurch sichtbar. **Ansicht → Schneidekörper** blendet die Geisterkörper in 3D aus und wieder ein; ausgeblendet schneiden sie weiterhin, und nichts wird gelöscht. Er wird weder in Mengen noch bei Kollisionen oder beim Modellgewicht mitgezählt und nicht als Element exportiert.

## Lapins Schrank-Bauteile

Die Bibliothek enthält drei Bauteile und einen Bausatz, sofort einsatzbereit. Ihre Maße sind Richtwerte (das 32-mm-System: Bohrungen mit 5 mm Durchmesser und 12 mm Tiefe, 37 mm von Vorder- und Hinterkante entfernt, im Abstand von 32 mm). Passen Sie sie an Ihre eigenen Maße an.

| Bauteil | Was es ist |
|---|---|
| **Schrankkorpus** | Zwei Seitenwände, ein Boden und ein Oberboden dazwischen, eine zwischen die Seiten eingesetzte Rückwand. Breite, Tiefe, Höhe, Plattendicke und Rückwanddicke sind Parameter. |
| **Lochreihen für Bodenträger** | Ein Schneidekörper: zwei Bohrungsreihen an jeder Innenseite des Korpus, in den er eingesetzt wird, von der ersten Bohrungshöhe bis zur letzten Bohrung unter dem Oberboden im jeweiligen Bohrungsabstand. |
| **Verstellbarer Einlegeboden** | Ein Boden auf vier Bodenträgern zwischen den Seitenwänden, samt seinen Lochreihen: die vollständigen 32-mm-Reihen oder nur seine eigenen vier Bohrungen. |
| **Schrank mit verstellbarem Einlegeboden** | Ein Bausatz: der Korpus, platziert mit bereits eingesetztem verstellbarem Einlegeboden. |

Die Lochreihen und der verstellbare Einlegeboden **folgen dem Korpus**: Ihre Breite, Tiefe, Höhe und Plattendicke übernehmen sie vom Korpus, sodass die Bohrungen unabhängig von der Schrankgröße immer in den Seitenwänden sitzen.

## Ein Schrank mit verstellbarem Einlegeboden, Schritt für Schritt

1. Öffnen Sie den Reiter **Bibliothek** des Projektbrowsers, wählen Sie **Aus den Bibliotheken** und tippen Sie `shelf` in das Suchfeld ein (oder wählen Sie die Quelle **Lapin**).

   ![Lapins Schrank-Bauteile in der Bibliothek](shots/cutter-library.webp)

2. Drücken Sie die Stecknadel-Schaltfläche (**Platzieren**) bei **Cabinet with adjustable shelf**. Lapin fügt Korpus und Einlegeboden dem Projekt hinzu und hängt den Korpus an den Cursor. **R** dreht ihn um eine Vierteldrehung und **M** spiegelt ihn.
3. Klicken Sie im Grundriss (oder in 3D auf den Boden), wo die vordere linke Ecke des Schranks liegen soll. Der Korpus wird in einem Schritt mit eingesetztem Einlegeboden platziert. Drücken Sie einmal **Strg+Z**, um beides wieder zu entfernen.
4. Betrachten Sie ihn in 3D. Die Lochreihen laufen an der Innenseite beider Seitenwände hinauf, und der Einlegeboden sitzt auf der Bohrung, die seiner Höhe am nächsten liegt. Die Bohrungen werden nur in die Seitenwände gebohrt, niemals in Boden, Oberboden oder Rückwand.

   ![Der Schrank mit seinem verstellbaren Einlegeboden: die Lochreihen in beide Seitenwände gebohrt](shots/cutter-cabinet.webp)

   Aus der Nähe betrachtet ist jede Bohrung in die Seitenwand geschnitten, umgeben vom orangefarbenen Geisterkörper des Schneidekörpers:

   ![Die Bohrungen in der rechten Seitenwand aus der Nähe](shots/cutter-holes.webp)

   ![Die Bohrungen in der linken Seitenwand aus der Nähe](shots/cutter-holes-left.webp)

5. Wählen Sie den Korpus aus und ändern Sie in den Eigenschaften seine **Höhe** (H) oder seine **Plattendicke** (T). Die Lochreihen wachsen oder schrumpfen mit der Höhe und wandern mit den Innenflächen der Seitenwände. Der Einlegeboden wird schmaler, sobald die Seitenwände dicker werden.

   ![Derselbe Schrank höher, mit dickeren Platten: Die Bohrungen sind gefolgt](shots/cutter-cabinet-taller.webp)

6. Wählen Sie den Einlegeboden aus (doppelklicken Sie auf den Schrank, um seine Gruppe zu öffnen, und klicken Sie dann auf den Einlegeboden). Seine Eigenschaften enthalten **Bodenhöhe**. Bei vollständigen Reihen springt der Einlegeboden in 32-mm-Schritten zur nächsten Bohrung. Schalten Sie **Vollständige Reihen (32-mm-System)** aus, um nur die vier Bohrungen unter dem Einlegeboden zu bohren.

   ![Die Eigenschaften des Einlegebodens: der Abschnitt Schneidekörper, was er schneidet und wem er folgt](shots/cutter-properties.webp)

## Einen Einlegeboden oder Lochreihen in einen Schrank einsetzen

Ein Einsatz ist ein Bauteil mit einem Schneidekörper oder ein Bauteil, das einem Korpus folgt. Es wird so in einen Schrank eingesetzt, wie eine Tür in eine Wand eingesetzt wird:

1. Klicken Sie in der Bibliothek bei **Adjustable shelf** (oder **Shelf pin holes**) auf **Platzieren**.
2. Klicken Sie im Grundriss **innerhalb** des Umrisses des Schranks. Der Einlegeboden übernimmt Position, Drehung und Maße des Schranks, tritt dessen Gruppe bei und bohrt seine Löcher. Ein Klick außerhalb jedes Schranks platziert ihn eigenständig, und Lapin weist Sie darauf hin.

Fügen Sie beliebig viele Einlegeböden hinzu: Jeder bohrt seine eigenen Löcher. Um einen bereits platzierten Einlegeboden in einen anderen Schrank zu versetzen, verwenden Sie **Einsetzen in** in seinen Eigenschaften.

## Der Abschnitt Schneidekörper in den Eigenschaften

Jeder Studio-Körper und jedes platzierte Bauteil besitzt einen Abschnitt **Schneidekörper**:

- **Zum Schneidekörper machen** / **Schneidet seine Baugruppe**: Das gesamte Objekt wird zu einem Schneidekörper oder hört auf, einer zu sein. Bei einem Bauteil, dessen eigene Körper Schneidekörper sind, steht *Die Schneidekörper seines Bauteils schneiden seine Baugruppe*.
- **Baugruppe**: die Gruppe, in der es schneidet, und wie viele Teile die Gruppe enthält.
- **Schneidet**: was es aktuell schneidet. **Geschnitten von**: bei einem geschnittenen Teil seine Schneidekörper, jeweils mit einer Schaltfläche zum Auswählen.
- **Nur**: die Teile der Baugruppe, die es schneiden darf. Ist nichts angehakt, schneidet es alles, was es erreicht.
- **Körper namens**: ein Wort, das die geschnittenen Körper in ihrem Namen, dem Namen ihres Bauteils, ihres Materials oder ihrer Klasse enthalten müssen. Lapins Lochreihen schneiden nur Körper, die *side* im Namen tragen.
- **Folgt**: die Werte, die ein Einsatz von seinem Korpus übernimmt.
- **Einsetzen in**: die Korpusse, in die dieser Einsatz eingesetzt werden kann.

## Eigene Schneidekörper

Im **Bauteileditor** kann jeder Körper ein Schneidekörper sein. Wählen Sie beim Extrudieren, Rotieren, Sweepen oder Loften **Operation: Schneidekörper (schneidet die Baugruppe)**. Der Browser kennzeichnet ihn als *Schneidekörper*, und das eigene Volumen des Bauteils zählt ihn nicht mit. Bearbeitungsschritte wirken auf ihn wie auf jeden anderen Körper. Lapins Lochreihen sind ein einzelner Kreis, der als Schneidekörper extrudiert und dann an der Seitenwand nach oben, zur gegenüberliegenden Seitenwand und zur hinteren Reihe angeordnet wird.

Damit ein Einsatz seinem Korpus folgt, öffnen Sie das Menü **⋯** eines Parameters und aktivieren Sie **Folgt der Baugruppe**. Geben Sie dem Parameter denselben Schlüssel wie dem Parameter des Korpus (W, D, H, T). Steht das platzierte Bauteil in einer Gruppe, übernimmt es diesen Wert vom ersten platzierten Bauteil der Gruppe, das selbst nichts folgt. Ein am platzierten Bauteil direkt eingegebener Wert hat weiterhin Vorrang.

Auch gewöhnliche Studio-Körper funktionieren so. Zeichnen Sie einen Zylinder, gruppieren Sie ihn mit den Platten, die er bohren soll, und haken Sie **Zum Schneidekörper machen** an.

## In IFC

Jedes von einem Schneidekörper geschnittene Teil wird vollständig geschrieben. Jeder Schnitt wird ein **IfcOpeningElement**, das das Teil ausspart (IfcRelVoidsElement), genau wie eine Wand durch ihre Türöffnung ausgespart wird. Seine GlobalId bleibt bei jedem Export dieselbe. Der Schneidekörper selbst wird nicht geschrieben. Ein Einlegeboden mit Lochreihen wird nur als sein Brett geschrieben.

## Grenzen

- Es werden nur Studio-Körper und platzierte Bauteile geschnitten: Wände, Decken und Einbaumöbel von Innenausbau nicht.
- Gruppen lassen sich nicht verschachteln, daher tritt ein Einsatz der Gruppe des Korpus bei, statt eine eigene Gruppe zu behalten.
- Wird der Korpus innerhalb seiner Gruppe allein verschoben, bleiben die Einlegeböden dort, wo sie waren. Verschieben Sie die ganze Gruppe.
- Der Geisterkörper eines Bauteils, das einen eigenen Körper besitzt (die Bohrungen des Einlegebodens), lässt sich noch nicht einzeln ausblenden: Ansicht → Schneidekörper blendet die Geisterkörper aller Schneidekörper zugleich aus.
