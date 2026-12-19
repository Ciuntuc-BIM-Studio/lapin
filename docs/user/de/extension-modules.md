---
title: Erweiterungsmodule
order: 126.5
summary: Ein Erweiterungsmodul aus Lapin Extensions in der Desktop-App installieren: was es tun darf, seine Lizenz und Lizenzvereinbarung, der Neustart, das Ausschalten, Aktualisieren und Entfernen sowie die Gründe, warum Lapin ein Modul möglicherweise nicht lädt.
---

## Was ein Erweiterungsmodul ist

Ein **Erweiterungsmodul** fügt Lapin selbst Werkzeuge hinzu, nicht nur Inhalt zu Ihren Bibliotheken: Registerkarten und Schaltflächen im Menüband, Ansichten, Dialoge und Befehle samt dem Code dahinter. Ein Modul hat einen Engine-Teil (kompilierten .NET-Code), einen Oberflächenteil (ein Plug-in) oder beides. Inhaltspakete (Möbel, Typen, Schraffuren…) werden von Lapin nur gelesen; ein Modul **läuft**.

Ein Modul kann auf Ihrem Computer daher **alles tun, was Sie können**: Ihre Dateien lesen und ändern, das Netzwerk nutzen, Programme starten. Lapin weist überall dort darauf hin, wo es eines anzeigt: **Führt Code mit vollem Zugriff aus**. Deshalb werden Module anders behandelt als alles andere im Katalog:

- Nur Autoren, die der Betreiber des Katalogs führt, dürfen eines veröffentlichen, und sein **vollständiger Quellcode** wird von einem Prüfer gelesen und freigegeben, bevor es gelistet wird;
- der Katalog **erstellt sein Paket aus diesem Quellcode neu** und listet es nur, wenn das Ergebnis Byte für Byte mit dem eingereichten Paket übereinstimmt;
- der Katalog **signiert** es, und Lapin prüft die Signatur sowie **jede Datei** eines installierten Moduls bei jedem Start.

Module laufen **nur in der Desktop-App**. Lapin im Browser zeigt sie im Katalog an, bietet aber kein **Installieren**.

## Vor der Installation

Öffnen Sie **Datei → Erweiterungen…**, suchen Sie das Modul unter **Durchsuchen** und klicken Sie darauf. Seine Details geben neben dem Autor, der Lizenz und den Lapin-Versionen, mit denen es läuft, an:

- dass *ein Erweiterungsmodul Code mit allem ausführt, was Sie auf diesem Computer tun können*, dass Lapin Extensions seinen Quellcode geprüft und signiert hat und dass es nur für den Desktop bestimmt ist;
- **Es verlangt**: was es mit diesem Zugriff tut, wie es sein Autor angibt (das geöffnete Projekt ändern, auf das Internet zugreifen…);
- was es enthält, wenn sein Autor es auflistet.

Seine Seite im Store, [store.lapinbim.com](https://store.lapinbim.com), erklärt dasselbe ausführlicher, nennt die Lapin-Module, die es benötigt (eine Edition ohne diese kann es nicht laden), den Quell-Commit, aus dem das Paket erstellt wurde, seinen Lizenztext und seine **Lizenzvereinbarung**. Beim Herunterladen der Datei dort werden Sie zuerst aufgefordert, dieser Vereinbarung zuzustimmen; Sie benötigen die Datei nicht, Lapin lädt sie für Sie herunter.

## Installieren

1. Klicken Sie auf **Installieren**. Lapin lädt das Paket herunter und prüft seine Größe, seinen SHA-256 und die Signatur des Katalogs; eine unterwegs veränderte Datei wird abgelehnt, und es wird nichts installiert.
2. Lapin zeigt **Führt Code mit vollem Zugriff aus** samt der Lizenz des Moduls: **OK** fährt fort, **Abbrechen** bricht ab.
3. Hat das Modul eine **Lizenzvereinbarung**, zeigt Lapin sie als Nächstes mit ihrer Version: Stimmen Sie ihr zu, um zu installieren. Brechen Sie einen der beiden Schritte ab, wird das Modul nicht installiert (*Nicht installiert: Die Bedingungen wurden nicht akzeptiert.*).
4. **Installiert** führt es nun mit *Wird beim Neustart von Lapin geladen.* auf, und am oberen Rand der Liste steht *Änderungen an Erweiterungsmodulen werden beim Neustart von Lapin wirksam.* Klicken Sie auf **Jetzt neu starten**: Lapin speichert Ihre Arbeit (oder fragt nach), beendet sich und startet neu.

Nach dem Neustart befinden sich die Werkzeuge des Moduls dort, wo sein Autor sie platziert hat (eine eigene Gruppe in einer Registerkarte des Menübands, ein Bereich, ein Dialog). Lapin merkt sich die Version der Vereinbarung, die Sie akzeptiert haben; ein Update, dessen Vereinbarung eine neue Version hat, fragt Sie erneut.

## Installiert: ein, aus, aktualisieren, deinstallieren

Jedes Modul unter **Installiert** zeigt **Führt Code mit vollem Zugriff aus**, einen Schalter **Ein** und was dieser Start damit gemacht hat. Jede Änderung wird beim nächsten Start wirksam, und **Jetzt neu starten** erscheint, sobald eine aussteht:

- **Ein** ausgeschaltet: *Wird beim Neustart von Lapin ausgeschaltet.*, danach *Aus.* Das Modul bleibt installiert und wird nicht geladen. Auf demselben Weg schalten Sie es wieder ein.
- **Aktualisieren**, wenn der Katalog eine neuere Version hat: Die neue Version wird neben der laufenden heruntergeladen und geprüft (*Die neue Version wird beim Neustart von Lapin geladen:* mit ihrer Nummer); die alte wird beim Start danach entfernt.
- **Deinstallieren**: *Wird beim Neustart von Lapin entfernt.* Seine Dateien werden beim nächsten Start gelöscht, bevor etwas geladen wird.

Ein Projekt, in dem Sie ein Modul verwendet haben, öffnet sich auch ohne dieses, in einer Edition ohne dieses oder nachdem Sie es deinstalliert haben: Lapin behält, was das Modul im Projekt angelegt hat, wie es ist, und speichert es unverändert zurück, sodass nichts verloren geht, wenn das Modul erneut installiert wird.

## Wenn Lapin ein Modul nicht lädt

Lapin prüft jedes installierte Modul bei jedem Start, und eines, das eine Prüfung nicht besteht, wird nicht geladen: Lapin startet ohne es, und **Installiert** sagt *Nicht geladen:* mit dem Grund. Die häufigsten Gründe:

| Meldung | Was zu tun ist |
|---|---|
| eine Datei davon *wurde geändert* oder *fehlt* | neu installieren (deinstallieren, neu starten, installieren) |
| es *benötigt* ein Modul, *das diese Edition nicht hat* | eine Edition von Lapin mit diesem Modul verwenden (Terminplanung und Kostenberechnung für ein Planungsmodul) |
| es wurde für ein neueres Lapin erstellt | Lapin aktualisieren (Hilfe → Nach Updates suchen) |
| *Es konnte nicht geladen werden* oder *Es konnte nicht gestartet werden*, mit einer Fehlermeldung | es wurde gegen eine Version von Lapins Engine erstellt, die sich geändert hat: auf sein Update warten oder seinen Autor benachrichtigen |

Wenn sein Oberflächenteil nicht laufen kann (er benötigt ein neueres Lapin oder schlägt beim Laden fehl), startet Lapin ohne diesen Teil, meldet *Erweiterungen: ihre Oberflächen wurden nicht geladen:* mit deren Namen, und **Installiert** zeigt *Seine Oberfläche wurde ausgelassen:* mit dem Grund.

Eine Version, die Lapin Extensions nach der Veröffentlichung zurückzieht, wird im Katalog nicht mehr angeboten, und Lapin installiert sie nicht. Lapin liest die Liste der zurückgezogenen Versionen zusammen mit dem Katalog, prüft, dass Lapin Extensions sie signiert hat, und bewahrt sie auf diesem Computer auf, sodass sie auch offline gilt. Ein zurückgezogenes Erweiterungsmodul meldet *Von Lapin Extensions zurückgezogen; es wird beim Neustart von Lapin ausgeschaltet:* mit dem Grund, und ab dem nächsten Start *Von Lapin Extensions zurückgezogen:* (es wird nicht mehr geladen). Ein zurückgezogenes Inhaltspaket bleibt installiert und meldet dies mit dem Grund.

Wenn Sie ein Projekt öffnen, das Daten einer Erweiterung enthält, die Sie nicht installiert (oder ausgeschaltet) haben, meldet Lapin dies einmalig: *Dieses Projekt verwendet … (Erweiterung), die nicht installiert ist. Ihre Daten bleiben erhalten und unberührt.* Seine Daten bleiben im Projekt und werden wie zuvor gespeichert; **Erweiterungen öffnen** führt Sie zum Katalog (oder zu **Installiert**, wenn Sie es nur ausgeschaltet haben), um es zu installieren oder einzuschalten. Schließen Sie den Hinweis mit ✕.

Siehe auch [Erweiterungen](extensions.md) für den Katalog, Inhaltspakete, Skripte und kostenpflichtige Erweiterungen.
