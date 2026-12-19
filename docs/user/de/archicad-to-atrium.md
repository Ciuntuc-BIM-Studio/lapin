---
title: Archicad zum CDE
order: 128
summary: Senden Sie das in Archicad geöffnete Modell mit einem Befehl als Referenzdokument an Ihr CDE-Projekt – ohne geöffnetes Lapin, über Tapir und ein persönliches Zugriffstoken.
---

Wenn Ihr Büro in Archicad zeichnet und seine Dokumente auf einem CDE-Server (Atrium Server, etwa cde.lapinbim.com) ablegt, kann ein kleines Skript das geöffnete Modell als IFC-Datei speichern und einem Projekt als **Referenzdokument vom Typ Modell** hinzufügen – vom Terminal aus, ohne dass Lapin geöffnet ist. Das Skript ist `scripts/archicad-to-atrium.mjs` im Repository von Lapin. Es benötigt Node 22 und sonst nichts (keine zusätzlichen Pakete).

Bei geöffnetem Lapin ist der andere Weg **Datei → Zusammenarbeiten → Archicad: Empfangen…**, gefolgt von **Auf dem Server speichern**; diese Seite beschreibt den Fall, dass die Datei lediglich ins CDE gelangen soll.

## Einmalig einrichten

1. **Tapir in Archicad installieren**: Laden Sie das Add-on für Ihre Archicad-Version von der [Tapir-Releases-Seite](https://github.com/ENZYME-APD/tapir-archicad-automation/releases) (MIT-Lizenz) herunter, legen Sie es in den Add-ons-Ordner von Archicad und starten Sie Archicad neu. Das Skript benötigt **Tapir 2.0 oder neuer**; ist die Version älter, weist es darauf hin.
2. **Zugriffstoken im CDE erstellen**: Melden Sie sich am Server an, öffnen Sie **Zugriffstoken**, klicken Sie auf **Neues Token**, geben Sie ihm einen Namen, den Umfang **Lesen und Schreiben** sowie eine Gültigkeitsdauer, und kopieren Sie das Token, wenn es angezeigt wird (es wird nur einmal angezeigt).
3. **Token in der Umgebung ablegen**, niemals in der Befehlszeile, in einem Projekt oder in einem Chat:

   ```sh
   export ATRIUM_TOKEN=atrium_pat_…
   ```

   Unter Windows PowerShell: `$env:ATRIUM_TOKEN = "atrium_pat_…"`. Ein Token läuft mit seinem Ablaufdatum ab und kann jederzeit im selben Bereich widerrufen werden.

## Ausführen

Öffnen Sie das Projekt in Archicad und führen Sie dann im Ordner von Lapin aus:

```sh
node scripts/archicad-to-atrium.mjs --project <the project's id>
```

Das Skript sucht das laufende Archicad (Ports 19723–19744), speichert die IFC in eine temporäre Datei mit dem Export-Übersetzer, den auch der eigene Speichern-Dialog von Archicad verwenden würde, sendet sie an den Server und gibt aus, was hinzugefügt wurde: die Dateigröße und die SHA-256-Prüfsumme, die ID des Dokuments und seinen Ordner. Die temporäre Datei wird anschließend gelöscht. Ohne `--project` verwendet es Ihr einziges Projekt oder listet alle vorhandenen Projekte auf.

| Option | Wirkung |
|---|---|
| `--server <url>` | Adresse des CDE; standardmäßig `https://cde.lapinbim.com`. Für einen Server auf dem eigenen Rechner `http://127.0.0.1:5280`. |
| `--project <id>` | Das Projekt; wird es weggelassen und Sie haben mehrere, listet das Skript sie auf. |
| `--title`, `--discipline`, `--phase`, `--folder` | Die Felder des Dokuments. Der Ordner ist standardmäßig der Ordner des Typs Modell. |
| `--port <n>` | Welches Archicad verwendet wird, wenn mehrere geöffnet sind; `--list-instances` zeigt sie samt Projektnamen an. |
| `--translator <name>` | Ein IFC-Export-Übersetzer nach Namen; `--list-translators` listet sie auf. `--elements` wählt dann aus, was exportiert wird. |
| `--ifczip` | Speichert eine komprimierte `.ifczip`-Datei (von Archicad geschrieben), deutlich kleiner. |
| `--out <file>` | Behält die IFC-Datei unter diesem Pfad. |
| `--no-project-info` | Schlägt die Projekt-Infos von Archicad nicht vor (siehe unten). |
| `--dry-run` | Exportiert die Datei und hält an; es wird nichts an den Server gesendet. |

Exit-Codes: 0 erledigt, 1 fehlgeschlagen, 2 falsche Verwendung, 3 Archicad oder Tapir, 4 Server (Token, Rechte, Ablehnung).

Nach dem Modell liest das Skript die **Projekt-Infos** von Archicad und schlägt sie für die Projektinformationen auf dem Server vor (das MCP-Werkzeug `cde_project_info_propose`, Quelle Archicad, unter Angabe des gerade hinzugefügten Dokuments). Es gibt die Nummer des Vorschlags und die Anzahl der enthaltenen Änderungen aus – oder dass nichts abweicht. Ein Eigentümer übernimmt den Vorschlag im CDE unter **Veröffentlichung → Projektinformationen**; bis dahin ändert sich auf dem Server nichts. Ist in Archicad ein Dialog geöffnet oder ist der Server älter als diese Funktion, meldet das Skript dies und das Modell bleibt hinzugefügt. `--no-project-info` überspringt diesen Schritt.

## Gut zu wissen

- Das Skript **liest** nur aus Archicad und speichert eine Datei in den temporären Ordner. Es speichert, ändert oder schließt Ihr Projekt nicht.
- Archicad antwortet mit „laufende Benutzereingabe“, solange ein Befehl oder Dialog geöffnet ist; das Skript wartet, bis Archicad wieder frei ist.
- Der **Demomodus** von Archicad exportiert das Modell wie gewohnt. Ein benannter Übersetzer kann abgelehnt werden (der Export meldet dann „Failed to save the project as IFC“); lassen Sie `--translator` weg, um die Standardeinstellung von Archicad zu verwenden.
- Eine Datei bis 12 MiB wird direkt im Aufruf übertragen; eine größere Datei läuft über den fortsetzbaren Upload des Servers in Teilen und setzt bei erneutem Ausführen dort fort, wo sie angehalten hat.
- Das Token gelangt ausschließlich an die MCP-Adresse des Servers; es wird vom Skript niemals auf die Festplatte geschrieben.

## Aus der Python-Palette von Archicad

Das Skript ist ein Befehlszeilenprogramm. Wenn Ihre Python-Palette ein normales Python ausführt, kann sie es mit `subprocess.run(["node", "scripts/archicad-to-atrium.mjs", "--project", "<id>"], env={**os.environ, "ATRIUM_TOKEN": token})` starten und dabei das Token aus der Umgebung übernehmen. Wir haben dies nicht aus der Palette heraus getestet; führen Sie das Skript über ein Terminal aus, falls es dort nicht funktioniert.
