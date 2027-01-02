/** Ask Lapin's FAQ in German (see ../faq.ts): an entry's questions, answer, button and keywords; the UI names are the ones of i18n/de.ts. */
import type { FaqTable } from '../faq';

const DE: FaqTable = {
  units: {
    q: ['Wie ändere ich die Einheiten auf Meter, Zentimeter oder Fuß?', 'Kann ich in Fuß und Zoll arbeiten?', 'Wo stelle ich die Maßeinheit ein?'],
    keywords: ['einheit', 'einheiten', 'masseinheit', 'maßeinheit', 'meter', 'zentimeter', 'millimeter', 'fuss', 'fuß', 'zoll', 'imperial', 'metrisch', 'laenge', 'länge', 'langen', 'umstellen', 'aendern', 'ändern', 'masse', 'maße'],
    a: 'Verwalten → Zeichnungsstandards → Projekt → Einheiten (oder klicken Sie unten im Fenster auf Einheiten): Millimeter, Zentimeter, Meter, Fuß und Zoll oder Zoll. Alle Längen in den Bereichen, in der direkten Eingabe, in der Befehlszeile und in den Bemaßungen folgen ihr; das Projekt speichert intern Meter, eine Änderung verändert also nie das Modell. Ein Bemaßungsstil kann auch eine eigene Einheit haben.',
    label: 'Zeichnungsstandards öffnen',
  },
  'copy-move': {
    q: ['Wie kopiere ich eine Wand?', 'Wie verschiebe ich ein Element?', 'Ich ziehe an einer Wand und nichts passiert'],
    keywords: ['kopieren', 'kopiere', 'kopie', 'kopien', 'duplizieren', 'dupliziere', 'verschieben', 'verschiebe', 'verschiebt', 'bewegen', 'bewege', 'ziehen', 'ziehe', 'einfuegen', 'einfügen', 'klonen', 'versetzen'],
    a: 'Wählen Sie das Element aus und dann Kopieren (oder tippen Sie CO und Enter): Klicken Sie einen Basispunkt und einen zweiten Punkt an; es kopiert weiter, bis Sie Enter oder Esc drücken. Verschieben (M) funktioniert genauso. Oder ziehen: Ziehen Sie das Kreuz in der Mitte eines gewählten Elements, um es zu verschieben, und halten Sie dabei Strg (⌘ auf dem Mac) gedrückt, um eine Kopie abzulegen. Auch Drücken und Loslassen gibt einem Befehl seine zwei Punkte.',
    label: 'Kopieren starten',
  },
  'import-dwg-pdf': {
    q: ['Kann ich eine DWG- oder PDF-Datei importieren?', 'Wie hole ich eine CAD-Zeichnung herein?', 'Kann ich einen Plan aus AutoCAD durchpausen?'],
    keywords: ['importieren', 'importiere', 'import', 'dwg', 'dxf', 'pdf', 'autocad', 'cad', 'zeichnung', 'zeichnungen', 'durchpausen', 'pausen', 'hintergrund', 'plan', 'plaene', 'pläne', 'bild', 'verknuepfen', 'verknüpfen', 'einlesen', 'oeffnen'],
    a: 'DXF, ja: Zeichnen → DXF importieren bringt seine Linien als Zeichnung in den Plan, an der Sie einrasten und die Sie bearbeiten können, und wenn Sie im Dialog „Als Verknüpfung“ ankreuzen, bleibt die DXF schreibgeschützt verknüpft (Datei → IFC verknüpfen macht dasselbe mit einer IFC). DWG auch: Datei → DXF oder DWG importieren… liest im selben Dialog eine von AutoCAD 2004 bis 2018 gespeicherte DWG (und von den Programmen, die diese Versionen schreiben); ihre Schraffuren, Bemaßungen, Ellipsen und Splines werden aus einer DWG noch nicht gelesen, speichern Sie sie dafür, oder für eine ältere oder 2007er DWG, in Ihrem CAD-Programm als DXF (Speichern unter → DXF) und importieren Sie diese. PDF oder Bild: Datei → PDF oder Bild importieren… (oder Zeichnen → PDF oder Bild) holt es zum Durchpausen herein; die Linien eines Vektor-PDFs kommen als Zeichnung in dem Maßstab herein, in dem es gezeichnet wurde (Gezeichnet in 1:), seine Bilder und jede PNG- oder JPEG-Datei als durchscheinende Bilder, und Zeichnen → Bild skalieren legt die Größe eines Bildes aus zwei Punkten fest.',
    label: 'DXF importieren',
  },
  'roof-gables': {
    q: ['Wie mache ich einen Giebel an einem Dach?', 'Wie mache ich ein Mansarddach oder ein Knickdach?', 'Warum geht eine Wand durch das Dach?'],
    keywords: ['dach', 'daecher', 'dächer', 'dachs', 'giebel', 'giebeln', 'mansarde', 'mansarddach', 'knickdach', 'gaube', 'traufe', 'neigung', 'dachneigung', 'ueberstand', 'überstand', 'wand', 'waende', 'wände', 'durch'],
    a: 'Wählen Sie das Dach: Sein Abschnitt im Inspektor enthält die Form (Walmdach, Satteldach, Pultdach, Mansarddach, Flachdach), die Neigung und jede Kante mit ihrer Art (Traufe oder Giebel), Neigung und Überstand. Ein Mansarddach mit Giebelkanten ist ein Knickdach. Die Wände der Dachebene enden unter ihm und steigen von selbst bis zu seinen Giebeln; eine Wand einer anderen Ebene folgt ihm nach Architektur → An Dach anbinden (AR).',
    label: 'Zum Reiter Architektur',
  },
  levels: {
    q: ['Wie füge ich eine Ebene hinzu oder ändere ihre Höhe?', 'Wie lege ich ein neues Geschoss an?', 'Wo stelle ich die Höhen der Ebenen ein?'],
    keywords: ['ebene', 'ebenen', 'geschoss', 'geschosse', 'geschosses', 'stockwerk', 'etage', 'etagen', 'hoehe', 'höhe', 'hoehen', 'höhen', 'kote', 'koten', 'keller', 'basis', 'oberkante', 'unterkante', 'ebenenhoehe'],
    a: 'Im Projektbrowser fügt Ebenen → + eine Ebene darüber hinzu. Wählen Sie eine Ebene, um im Inspektor ihre Basisebene und ihre Oberebene zu sehen, über oder unter ±0,00; ihre Höhe ist das, was dazwischen liegt. Wenn Sie die Basis verschieben, bleibt die Oberkante, wo sie ist.',
  },
  'sheets-pdf': {
    q: ['Wie drucke ich oder exportiere ich als PDF?', 'Wie erstelle ich einen Plan?', 'Wie exportiere ich die Pläne?'],
    keywords: ['drucken', 'drucke', 'druck', 'ausdrucken', 'pdf', 'exportieren', 'exportiere', 'export', 'plan', 'plaene', 'pläne', 'blatt', 'blaetter', 'blätter', 'papier', 'dxf', 'plankopf', 'layout'],
    a: 'Im Projektbrowser erstellt Pläne → + einen Plan; ziehen Sie Ansichten darauf. In der Leiste eines Plans exportieren PDF und DXF ihn. Die Ansichten behalten ihren Maßstab und bleiben mit dem Modell verknüpft.',
  },
  walls: {
    q: ['Wie zeichne ich Wände?', 'Wie ändere ich den Typ einer Wand?'],
    keywords: ['wand', 'waende', 'wände', 'wandtyp', 'wandtypen', 'zeichnen', 'zeichne', 'typ', 'typen', 'schichten', 'schicht', 'dicke', 'staerke', 'stärke', 'mauer', 'mauern'],
    a: 'Architektur → Wand (oder tippen Sie WA): Klicken Sie den Anfang an und dann jede Ecke; Enter oder Esc beendet. Die Ecken verbinden sich von selbst. Der Typ (seine Schichten und seine Dicke) wird in der Leiste beim Zeichnen gewählt oder für eine gewählte Wand im Inspektor geändert; Architektur → Wandtypen bearbeitet die Typen.',
    label: 'Eine Wand zeichnen',
  },
  stairs: {
    q: ['Wie erstelle ich eine Treppe?', 'Wie zeichne ich eine Treppe?', 'Wie ändere ich die Form oder die Stufen einer Treppe?'],
    keywords: ['treppe', 'treppen', 'treppenlauf', 'stufe', 'stufen', 'trittstufe', 'setzstufe', 'tritt', 'steigung', 'auftritt', 'podest', 'treppenpodest', 'wendeltreppe', 'wendel', 'spindeltreppe', 'gewendelt', 'gelaender', 'geländer'],
    a: 'Architektur → Treppe (ST): Klicken Sie den Fuß der Treppe an (die Mitte ihrer ersten Setzstufe) und dann einen Punkt in der Richtung, in der sie steigt; bei einer L- oder U-Treppe legt ein dritter Klick, links oder rechts, fest, wohin sie abbiegt. Sie steigt von ihrem Geschoss zum darüberliegenden, und Lapin berechnet Steigungen und Auftritte aus der Höhe und den Regeln des Typs. Ihre Form (gerade, mit Podest, L, U, mit Wendelstufen, Wendeltreppe, gebogen…), Breite, Regeln und Geländer kommen vom Typ: Architektur → Treppentypen, und Treppe per Skizze zeichnet jeden Umriss.',
    label: 'Eine Treppe zeichnen',
  },
  'save-open': {
    q: ['Wie speichere ich mein Projekt?', 'Wo ist meine Datei?', 'Wie öffne ich ein Projekt?'],
    keywords: ['speichern', 'speichere', 'gespeichert', 'oeffnen', 'öffnen', 'oeffne', 'öffne', 'datei', 'dateien', 'projekt', 'projekte', 'download', 'herunterladen', 'verloren', 'wiederherstellen', 'abgestuerzt', 'absturz', 'sichern'],
    a: 'Datei → Speichern (Strg S) schreibt eine .lapin-Datei. Auf dem Desktop speichert es dort, wo Sie es gewählt haben; im Browser speichern Chrome und Edge in dieselbe Datei, Safari und Firefox laden sie herunter. Nicht gespeicherte Arbeit wird laufend aufbewahrt: Nach einem Absturz bietet der Startbildschirm an, sie wiederherzustellen.',
  },
  sections: {
    q: ['Wie erstelle ich einen Schnitt?', 'Wie erstelle ich die Ansichten?'],
    keywords: ['schnitt', 'schnitte', 'schnitts', 'schnittlinie', 'ansicht', 'ansichten', 'fassade', 'fassaden', 'aufriss', 'laengsschnitt', 'querschnitt', 'schneiden'],
    a: 'Im Projektbrowser: Schnitte → + und zeichnen Sie die Schnittlinie in einem Grundriss (zwei Klicks und dann die Seite, in die er blickt); Ansichten → + erstellt die vier Ansichten. Jede öffnet sich als Reiter und wird aus dem Modell gezeichnet, stets aktuell.',
  },
};

export default DE;
