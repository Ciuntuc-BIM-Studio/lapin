---
title: KI-Agenten verbinden
order: 129
summary: Lassen Sie einen KI-Agenten (Claude Code, Claude Desktop, Gemini CLI, OpenCode mit lokalem Modell oder jeden MCP-Client) direkt in Ihrem geöffneten Lapin arbeiten; ? → KI-Agenten verbinden liefert die Befehle zum Kopieren, Änderungen erscheinen sofort und jede ist ein eigener Rückgängig-Schritt.
---

Ein KI-Agent kann das von Ihnen geöffnete Lapin über dieselben Befehle wie die Benutzeroberfläche steuern. Er liest das Modell, fügt Elemente hinzu und ändert sie, fragt Mengen und Zeichnungen ab, schreibt Dokumente und speichert. Was er tut, erscheint sofort im Fenster, und **jede seiner Änderungen ist ein eigener Rückgängig-Schritt**, sodass Strg+Z sie wie alles andere zurücknimmt, was Sie selbst getan haben.

Die Verbindung nutzt das Model Context Protocol (MCP), die Standardschnittstelle für KI-Clients zur Kommunikation mit Programmen, über ein kleines Skript, das mit Lapin mitgeliefert wird. Es funktioniert **nur mit der Desktop-App**: Die Browser-Version von Lapin hat auf Ihrem Computer keine Engine, die ein Agent erreichen könnte.

## Was Sie brauchen

- Die Lapin-Desktop-App, **geöffnet**, während der Agent arbeitet. Sind mehrere Lapin-Fenster geöffnet, nennt der Agent die offenen Projekte und Sie benennen eines (siehe unten).
- **Node.js 22 oder neuer** auf dem Computer (nodejs.org). Lapin installiert es nicht mit. Im Terminal zeigt `node --version`, was installiert ist.
- Einen KI-Client, der MCP-Server auf Ihrem Computer startet: Claude Code, Claude Desktop, Gemini CLI oder einen anderen.

## Aus der installierten App verbinden

1. Öffnen Sie **? → KI-Agenten verbinden…** oder **Datei → KI-Agenten verbinden…** (dasselbe Fenster).
2. Das Fenster prüft Ihren Computer auf Node.js und meldet den Stand: **Node 22.x gefunden**, **Node X gefunden, 22 oder neuer benötigt** oder **Node nicht gefunden** mit der Adresse zum Herunterladen (nodejs.org, samt Schaltfläche zum Kopieren des Links). Die Prüfung blockiert nichts: Die Befehle darunter bleiben in jedem Fall verfügbar.
3. Es zeigt, wo das Skript in Ihrem installierten Lapin liegt, sowie einen Befehl für jede Art von Client mit einer Schaltfläche **Kopieren**.
4. **Claude Code**: Kopieren Sie den Befehl und führen Sie ihn im Terminal aus. Er sieht etwa so aus

   ```sh
   claude mcp add lapin -- node "/Applications/Lapin.app/Contents/Resources/resources/lapin-mcp.mjs"
   ```

   mit Ihrem eigenen Pfad (in Anführungszeichen, da ein Pfad Leerzeichen enthalten kann).
5. **Claude Desktop, Gemini CLI und andere Clients mit einer Einstellung `mcpServers`**: Kopieren Sie das JSON in die Einstellungsdatei des Clients und starten Sie den Client anschließend neu.

   ```json
   {
     "mcpServers": {
       "lapin": { "command": "node", "args": ["<der im Fenster gezeigte Pfad>"] }
     }
   }
   ```

   Claude Desktop liest `claude_desktop_config.json` (Einstellungen → Entwickler → Konfiguration bearbeiten öffnet sie); Gemini CLI liest `settings.json` in seinem Ordner `.gemini`. Enthält die Datei bereits `mcpServers`, fügen Sie `lapin` neben den übrigen Einträgen hinzu.
6. **OpenCode und ein lokales Modell** (Ollama, LM Studio): Kopieren Sie den OpenCode-Befehl und führen Sie ihn im Terminal aus. Er fügt dasselbe Skript mit dem **small-Profil** hinzu, das für Modelle auf Ihrem eigenen Computer ausgelegt ist (siehe *Ein lokales Modell* unten):

   ```sh
   opencode mcp add lapin -- node "<der im Fenster gezeigte Pfad>" --profile small
   ```
7. Jeder andere Client, der einen stdio-MCP-Server startet, nimmt dieselben beiden Bestandteile: den Befehl `node` und den Pfad des Skripts als Argument.

Fragen Sie den Agenten anschließend nach Ihrem Modell, zum Beispiel „Liste die Wände des Erdgeschosses auf“. Ein großes Modell beginnt mit `lapin_info`, das ihm das Produkt, seine Module und jeden Befehl samt Argumenten mitteilt; ein kleines sucht stattdessen (`lapin_find`) und liest die Projektübersicht (`lapin_overview`), die mit weit weniger Platz auskommt.

## Ein lokales Modell (Ollama, LM Studio, OpenCode)

Ein Agent muss nicht in der Cloud laufen. OpenCode läuft auf Ihrem Computer und findet die Modelle von **Ollama** und **LM Studio** selbstständig, sodass mit einem von beiden ein Modell mit 14 bis 32 Milliarden Parametern in Ihrem Lapin arbeiten kann und nichts den Computer verlässt. Modelle, die Werkzeuge zuverlässig aufrufen, wie etwa Qwen3-Coder, eignen sich dafür besonders; unter etwa 7 Milliarden werden die Aufrufe unzuverlässig.

Ein kleines Modell hat nur begrenzten Platz im Kontext, daher besitzt die Bridge ein **small-Profil** (`--profile small` oder `LAPIN_MCP_PROFILE=small` in der Umgebung des Skripts):

- 26 Werkzeuge, jeweils in einer Zeile beschrieben, statt der gesamten Befehlsliste: Das Modell *sucht* nach dem, was es braucht (`lapin_find`, `lapin_describe`), liest das Projekt in wenigen Zeilen (`lapin_overview`, `lapin_elements`, `lapin_pick`) und erhält jede Zahl direkt aus der Engine (`lapin_aggregate`), niemals aus eigenen Summen.
- Ein eigenes Werkzeug für die gängigen Änderungen: Wände, Türen, Fenster, Decken, Stützen, Träger, Räume, Geschosse, Umbenennen, Löschen, Verschieben, in Geschosse kopieren sowie den Wandtyp. Alles Weitere läuft über `lapin_execute` mit dem per Suche gefundenen Befehl.
- Ein fehlgeschlagener Aufruf meldet, was nicht stimmte und was vorhanden ist („Es gibt kein Geschoss G1. Vorhandene Geschosse: Erdgeschoss …“), sodass das Modell es beim nächsten Versuch richtig machen kann.

Geben Sie Ollama ein Kontextfenster von **mindestens 16.000 Token** (starten Sie es mit `OLLAMA_CONTEXT_LENGTH=16384`); mit seinem kurzen Standardwert vergisst das Modell den Anfang der Unterhaltung. Ein kleines Modell rät dennoch manchmal: Prüfen Sie, was es getan hat, und machen Sie rückgängig, was Sie nicht möchten.

## Aus dem Quellordner verbinden

Wenn Sie Lapin aus den Quellen starten (`pnpm dev`), verwenden Sie stattdessen das Skript im Repository – dasselbe, das auch die App mitführt:

```sh
claude mcp add lapin -- node /path/to/lapin-pro/scripts/lapin-mcp.mjs
```

Das Skript der App ist eine Kopie davon, die beim Bau der App erzeugt wird, sodass sich beide stets identisch verhalten.

## Was der Agent erhält

| Werkzeug | Funktion |
|---|---|
| `lapin_find`, `lapin_describe`, `lapin_related` | Befehle nach dem gewünschten Ziel durchsuchen, dann einen lesen: seine Argumente, ein Beispiel und welche Befehle das erzeugen, was er benötigt. |
| `lapin_overview`, `lapin_elements`, `lapin_aggregate` | Das Projekt in wenigen Zeilen (Geschosse mit IDs, Elemente nach Klasse, Typen); eine Seite von Elementen gefiltert nach Klasse, Geschoss, Typ oder Bedingungen; von der Engine berechnete Anzahlen, Summen und Mittelwerte. |
| `lapin_neighbors`, `lapin_path`, `lapin_pick` | Womit ein Element verbunden ist, wie zwei Elemente zusammenhängen, und Elemente anhand von Worten gefunden („die Tür im Obergeschoss“). |
| `lapin_info` | Das Produkt, seine Module, jeder Befehl mit seinen erwarteten Argumenten, die Abfragen und die Klassen mit ihren Feldern. Der Agent ruft es zuerst auf. |
| `lapin_model` | Die Elemente (ID, Klasse, Name, Geschoss, Attribute), optional nur bestimmte Klassen. |
| `lapin_execute` | Ein einzelner Befehl, zum Beispiel `architecture.addWall`. Längen werden in Metern angegeben. |
| `lapin_query` | Eine Frage, die nichts verändert: eine Zeichnung, eine Liste, die Geländehöhe an einem Punkt, woraus ein Element aufgebaut ist. |
| `lapin_quantities` | Die Mengen eines Elements. |
| `lapin_documents`, `lapin_document_export` | Die schriftlichen Dokumente des Projekts, sowie eines als DOCX, ODT oder PDF an einen Pfad auf Ihrem Computer geschrieben. |
| `lapin_export_jg` | Das analytische Modell als Austausch-JSON für JG Structures, samt Prüfbericht. |
| `lapin_undo`, `lapin_redo` | Einen Schritt zurück oder vorwärts. |
| `lapin_save` | Das Projekt speichern. |

Die vollständige Liste mit den Details zu jedem Werkzeug steht in `docs/mcp.md` des Quellcodes.

## Ein Haus aus einer Zeichnung (Claude-Code-Skill)

Lapins Quellcode enthält einen **Claude-Code-Skill**, *plan-to-shell*, der die Zeichnung eines Hausgrundrisses (PNG oder JPG, PDF, Foto einer Skizze) über die [Shell](shell.md) in ein Modell in Ihrem geöffneten Lapin umwandelt. Claude liest den Plan und seinen Maßstab (ein geschriebenes Maß, niemals ein geschätztes), zeigt Ihnen in einer Tabelle, was es erkannt hat (Achsen, Geschosse, jeden Raum mit seiner Fläche, den Flur, die Treppe, die offenen und verglasten Begrenzungen) und **wartet darauf, dass Sie es bestätigen oder korrigieren**. Danach schreibt es ein Notebook und führt es aus: Sie verfolgen die Shell im Fenster Schritt für Schritt (den Baukörper, die Linien, die Räume, die Wände dazwischen, das Obergeschoss, den Stil), das Haus entsteht als eine Gruppe, und Claude vergleicht es Raum für Raum mit der Zeichnung, listet Unterschiede auf und schlägt Korrekturen vor, die es erst anwendet, wenn Sie sie auswählen.

So nutzen Sie ihn aus einem beliebigen Ordner:

1. Kopieren Sie den Ordner `.claude/skills/plan-to-shell` aus Lapins Quellcode ([auf GitHub](https://github.com/Ciuntuc-BIM-Studio/lapin/tree/main/.claude/skills/plan-to-shell)) nach `~/.claude/skills/` (unter Windows `%USERPROFILE%\.claude\skills\`), sodass `~/.claude/skills/plan-to-shell/SKILL.md` vorhanden ist.
2. Auf dem Computer muss Python 3.11 oder neuer installiert sein (`python3 --version`). Der Skill nutzt das Paket `lapinbim`, das in der installierten App enthalten ist; unter macOS findet er es selbst, auf anderen Systemen fragt Claude nach dem Ordner – dem Ordner `python` neben dem Skriptpfad, den **? → KI-Agenten verbinden** anzeigt.
3. Öffnen Sie Lapin mit einem neuen Projekt (**Datei → Neu**) und verbinden Sie es optional wie oben beschrieben, damit Claude das Modell zusätzlich über MCP lesen kann.
4. Übergeben Sie in Claude Code die Zeichnung und fragen Sie: *„model this house in Lapin from this plan“*, *„fă casa din planul ăsta“*. Der Skill startet bei Begriffen wie plan, drawing, sketch, shell selbstständig; Sie können ihn auch direkt über seinen Namen `/plan-to-shell` aufrufen.

Das von ihm geschriebene Notebook wird in Ihren Skripten gespeichert (Skript-Panel → **Meine**): Ändern Sie eine Zahl in der ersten Zelle und klicken Sie auf **Alle ausführen**, folgt das Haus mit denselben IDs. Doppelklicken Sie auf das Haus, um es im Bearbeitungsmodus der Shell zu ändern; **Auflösen** macht gewöhnliche Elemente daraus. Der Skill benötigt ein Lapin, das aktuell genug ist, um in der Shell **Geschoss darüber hinzufügen** zu besitzen; bei einer älteren Version weist er darauf hin.

## Mehrere Lapins geöffnet

Ist ein Lapin geöffnet, findet das Skript es selbstständig. Bei mehreren listet die Antwort des Agenten sie auf; um eines auszuwählen, setzen Sie eine Umgebungsvariable für das Skript: `LAPIN_PROJECT` (ein Teil des Projektnamens oder -pfads) oder `LAPIN_PORT`. In Claude Code:

```sh
claude mcp add lapin -e LAPIN_PROJECT=House -- node "<Pfad>"
```

In einer Einstellung `mcpServers` fügen Sie `"env": { "LAPIN_PROJECT": "House" }` neben `command` und `args` hinzu.

## Gut zu wissen

- Der Agent erreicht Lapin nur auf **Ihrem eigenen Computer**: Die Engine lauscht auf 127.0.0.1, und durch das Skript wird nichts irgendwohin gesendet. Was der KI-Client selbst an seinen Anbieter übermittelt, ist Sache dieses Clients – lesen Sie also dessen Bedingungen, bevor Sie ihm ein vertrauliches Projekt zeigen.
- Ein Agent kann Fehler machen. Prüfen Sie, was er getan hat, und machen Sie jeden unerwünschten Schritt rückgängig.
- Dies ist getrennt von der **MCP-Adresse des CDE-Servers**, über die ein KI-Client Dokumente und Ausgaben eines Projekts auf dem Atrium Server erreicht, ohne dass Lapin geöffnet ist. Diese wird unter [Arbeiten auf einem CDE-Server](cde-server.md) eingerichtet.

Um statt eines Agenten ein Python-Notebook zu verwenden, siehe [Jupyter-Notebooks](python.md#jupyter-notebooks): Dasselbe Lapin lässt sich von beiden gleichzeitig steuern.
