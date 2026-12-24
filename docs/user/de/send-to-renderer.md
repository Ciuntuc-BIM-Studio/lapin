---
title: An Twinmotion oder D5 senden
order: 110.5
summary: Eine Twinmotion- oder D5-Render-Szene bleibt im Einklang mit dem Modell: Lapin schreibt bei jedem Speichern eine Datei neu, und der Renderer lädt sie mit einem Klick neu, seine Materialien behalten.
---

**Datei → Export → An Renderer senden…** schreibt das Modell in eine Datei, die ein Renderer liest, und hält diese Datei aktuell. Bei jedem Speichern des Projekts schreibt Lapin die Datei erneut an dieselbe Stelle unter demselben Namen. Im Renderer drückst du eine Taste, um sie neu zu laden, und was du dort eingerichtet hast (Materialien, Pflanzen, Personen, Lichter), bleibt.

- **Twinmotion** liest eine GLB-Datei. Es funktioniert mit Lapin, so wie es ist.
- **D5 Render** liest eine FBX-Datei, die Lapin über die kostenlose **FBX-Erweiterung** schreibt. Ohne sie ist D5 im Dialog ausgegraut; **Aus dem Store installieren** öffnet die Erweiterung unter Datei → Erweiterungen…, danach erneut an D5 senden.
- **Godot** schreibt dieselbe GLB-Datei und daneben Lapins eigenen Viewer für die kostenlose Godot-Engine, der das Modell nach jedem Speichern von selbst neu lädt (siehe [An Godot senden](#an-godot-senden) unten).
- **Andere (GLB)** schreibt dieselbe GLB-Datei für jedes andere Programm, das eine Datei neu lädt (Blender, ein Web-Viewer).

An Renderer senden gibt es nur in der Desktop-App: der Browser hat keine Datei, die er aktuell halten könnte. Im Browser verwende stattdessen **3D exportieren…** (siehe [Import und Export](import-export.md)).

![An Renderer senden, mit Twinmotion gewählt](shots/send-to-renderer.webp)

## Das Modell senden

1. Speichere das Projekt einmal, damit die Datei einen Ordner hat. Standardmäßig kommt sie neben das Projekt, als *Haus.render.glb* für *Haus.lapin*; **Wählen…** legt sie woanders ab.
2. Wähle den **Renderer**.
3. Wähle die **Ansicht**: **das ganze Modell** oder eine gespeicherte 3D-Ansicht, die sendet, was diese Ansicht zeigt. Mit Phasen wähle die **Phase**, um das Gebäude so zu senden, wie es an ihrem Ende steht. Der **Ursprung** ist der Projektbasispunkt, solange du nichts anderes wählst, damit das Modell im Renderer an seinem Platz bleibt, wenn sich der Vermessungspunkt verschiebt.
4. **Einschließen**: die **Modelllichter** (Flächenleuchten werden Spots, und der Dialog sagt es), die **Ansichtskameras** (eine je gespeicherter 3D-Ansicht, nach ihr benannt) und **die Sonne**, zu Tag und Stunde aus **Ansicht → Sonne und Schatten**.
5. **Pflanzen**: **Lapins realistische Pflanzen** / **Einfache Körper (im Renderer zu ersetzen)** ([Das realistische Modell](#das-realistische-modell)).
6. Lass **Aktuell halten (beim Speichern neu schreiben)** angehakt und klicke auf **Senden**.

Beim ersten Mal importierst du die Datei im Renderer wie jedes Modell. Danach drückst du nach jedem Speichern in Lapin **Reimport** in Twinmotion oder **Reload** in D5. Lapin bittet den Renderer nie selbst, neu zu laden: keines der Programme erlaubt das einem anderen ohne sein eigenes Plugin.

Wenn du an einen Renderer sendest, der schon eine Verknüpfung hat, bearbeitet der Dialog diese Verknüpfung: die Datei bleibt, wo sie ist, und **Aktualisieren und schreiben** schreibt sie sofort mit den neuen Optionen. Für eine zweite Kopie an anderer Stelle klicke auf **Neue Verknüpfung…** neben der Datei.

## Das realistische Modell

Die Datei enthält das Modell so, wie die 3D-Ansicht es unter **Ansicht → Anzeigequalität → Realistisch** zeigt, nicht seine einfachen farbigen Körper. **Bäume, Sträucher, Hecken, Gras und Kulturen** sind die eigenen Pflanzen der realistischen Ansicht, jede so, wie sie dort steht (derselbe Stamm, dieselben Äste und Blätter, derselbe Ort, dieselbe Drehung, Größe und Tönung), auch die, die eine Erweiterung hinzufügt (die Tomaten, der Mais und die Blumen des Gartens). Die Datei hält von jeder Pflanzenart eine Kopie und setzt sie viele Male, sodass ein Feld mit tausend Pflanzen klein bleibt und Twinmotion es als Instanzen übernimmt. **Die Materialien tragen ihre Texturen** (Ziegel, Beton, Holz, Putz, Stein, Fliesen) in ihrer Farbe und Größe; ein Material mit eigenem Bild behält sein Bild. Die Materialien der Pflanzen sind wenige und nach ihrer Art benannt, *Leaves (…)*, *Grass (…)*, *Bark (…)*, sodass du sie im Renderer austauschen kannst.

Jede Pflanze ist ein eigenes Objekt unter ihrer Pflanzung (*Linde 1*, *Linde 2*…). Wenn du lieber die Bäume des Renderers nimmst, wähle **Einfache Körper (im Renderer zu ersetzen)**. Die realistischen Pflanzen gehen in GLB-Dateien; die FBX-Datei für D5 enthält vorerst die einfachen Körper (mit den Texturen). Eine Pflanzung, die kurz vor dem Schreiben geändert wird (ein automatisches Speichern einer geteilten Sitzung), geht einmal als einfacher Körper, und die Hinweise der Verknüpfung sagen es; das nächste Speichern oder **Jetzt schreiben** bringt ihre Pflanzen zurück. Der Himmel, der Boden um das Grundstück und die Lichteffekte gehören dem Renderer.

## Was der Renderer behält

Twinmotion und D5 erkennen, was du eingerichtet hast, am Namen des Objekts, am Namen des Materials und am Platz des Objekts im Baum der Datei. Lapin hält alle drei von einem Schreiben zum nächsten gleich:

- **Objekte behalten ihre Namen.** Jedes Element wird beim ersten Schreiben nach seinem Namen und seiner GlobalId benannt und behält diesen Namen, auch wenn du es in Lapin umbenennst.
- **Materialien behalten ihre Namen.** Ein Material behält den Namen, den es beim ersten Schreiben der Datei hatte, auch wenn du es in Lapin umbenennst, damit der Renderer nicht verliert, was du ihm gegeben hast. Ein neues Material kommt mit seinem eigenen Namen. Um der Datei trotzdem die neuen Namen zu geben, wähle **Materialien im Renderer umbenennen…** im Status der Verknüpfung (unten): der Renderer sieht dann jedes umbenannte Material als neues, ohne das, was du dort darauf gesetzt hast. Rückgängig nimmt die Umbenennung zurück.
- **Der Baum bleibt gleich**: das Projekt, das Gebäude, eine Gruppe je Geschoss, die Elemente. Ein Element, das in ein anderes Geschoss verschoben wird, wechselt seinen Platz im Baum, und Twinmotion setzt zurück, was du an diesem Objekt geändert hast. Nach einem solchen Schreiben zeigt der Status der Verknüpfung eine Warnung, die Elemente in ihrem Tooltip genannt. Wenn du oft Elemente zwischen Geschossen verschiebst, hake **Flach (ohne Geschosse)** an: jedes Element liegt dann direkt unter dem Gebäude, und ein Verschieben zwischen Geschossen ändert nichts am Baum.

Die Materialien verlassen Lapin vollständig (Farbe, Texturen, Rauheit, Metallizität, Glas), sodass auch ein vom Renderer zurückgesetztes Material gut aussieht.

## Die Verknüpfung in der Statusleiste

![Der Status der Verknüpfung in der unteren Leiste](shots/send-to-renderer-status.webp)

Jede Verknüpfung erscheint in der unteren Leiste als *Twinmotion · Haus.render.glb · 12:03*: der Renderer, die Datei und wann sie zuletzt geschrieben wurde. Sie dreht sich, während die Datei geschrieben wird, und wird rot, wenn das nicht ging (eine von einem anderen Programm gesperrte Datei, ein Ordner ohne Schreibrecht); ihr Tooltip sagt warum. Das Speichern schlägt nie wegen einer Verknüpfung fehl.

Klicke darauf für ihr Menü:

- **Jetzt schreiben** schreibt die Datei sofort, auch wenn sich nichts geändert hat.
- **Bearbeiten…** öffnet den Dialog auf dieser Verknüpfung.
- **Materialien im Renderer umbenennen…** gibt der Datei die aktuellen Namen der Materialien (siehe oben).
- **Im Ordner zeigen** öffnet den Ordner der Datei.
- **In Twinmotion öffnen** oder **In D5 Render öffnen** öffnet die Datei mit dem Programm, mit dem dein Computer diese Art von Datei öffnet. Bei einer Verknüpfung zu Godot öffnet **In Godot öffnen** Lapins Viewer-Projekt in Godot.
- **Stopp** entfernt die Verknüpfung. Die Datei bleibt, wo sie ist; der Renderer behält seine Szene.

Eine Verknüpfung gehört zum Projekt: sie wird mit ihm gespeichert, kommt beim Öffnen zurück und wird wie jede Änderung rückgängig gemacht.

## An Godot senden

[Godot](https://godotengine.org) ist eine kostenlose Open-Source-Spiel-Engine (MIT). Ist **Godot** als Renderer gewählt, schreibt Lapin die GLB-Datei und daneben ein kleines eigenes Godot-Projekt: für *Haus.render.glb* den Ordner *Haus.render-godot*. Du brauchst Godot 4.4 oder neuer, von godotengine.org (Lapin installiert es nicht).

1. Sende das Modell wie oben an **Godot**, mit angehaktem **Aktuell halten**.
2. Öffne die *project.godot* des Ordners in Godot (oder **In Godot öffnen** im Status der Verknüpfung) und drücke **Run** (<kbd>F5</kbd>).
3. Arbeite wie gewohnt in Lapin. Solange Lapin das Projekt geöffnet hat, folgt der Viewer jeder Änderung, während du sie machst (eine Wand verschoben, ein Material geändert, eine Tür gelöscht), ohne dass du speicherst: Er findet Lapin von selbst und zeigt in seinem Panel unter der Datei *Live with Lapin* an. Ohne Lapin zeigt er die Datei und lädt sie nach jedem Speichern neu. Die Kamera bleibt in beiden Fällen, wo sie war.

Das Panel des Viewers liegt links (<kbd>H</kbd> blendet es aus) und ist auf Englisch:

- **File**: die Datei, wann sie zuletzt geladen wurde, wie viele Objekte und Dreiecke sie hat; **Reload**, **Open…** (eine andere GLB-Datei), **Screenshot** (eine PNG-Datei neben der Datei) und **Reload when Lapin saves**.
- **View**: die Eckansichten, Augenhöhe, von oben und **Frame**; die Kameras der gespeicherten 3D-Ansichten, wenn die Datei sie enthält; das Sichtfeld und die Geschwindigkeit von <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> (gehen) und <kbd>Q</kbd> <kbd>E</kbd> (runter, hoch).
- **Walk**: **Walk in first person** (oder <kbd>V</kbd>) stellt dich auf die Füße: von außen auf den Boden vor dem, was die Mitte der Ansicht zeigt; innen auf den Boden, auf den du blickst. Die Maus steuert den Blick, <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> geht, <kbd>Shift</kbd> rennt, <kbd>Space</kbd> springt, ein Klick nennt das Element unter dem Fadenkreuz, und <kbd>V</kbd> oder <kbd>Esc</kbd> verlässt den Modus. Böden tragen dich und Wände halten dich auf; Stufen bis 40 cm steigst du hinauf. Du stellst Augenhöhe und Gehgeschwindigkeit ein; **Pass through doors and plants** lässt dich durch Türen gehen (standardmäßig an); mit ausgeschaltetem **Floors and walls** fliegst du durch alles (<kbd>E</kbd> <kbd>Q</kbd> hoch und runter). **Carry a lantern** beleuchtet die Räume um dich herum, während du gehst, für ein Modell ohne eigene Lichter; die Lichter des Modells (mit **Modelllichter** gesendet) beleuchten es, wie sie sind.
- **Sun**: **Lapin's sun** übernimmt die Sonne, die die Datei enthält (hake beim Senden **die Sonne** an); oder stelle Richtung, Höhe, Stärke und Farbtemperatur selbst ein, dazu die Schatten.
- **Sky and light**: Belichtung, Himmelslicht, Dunst, globale Beleuchtung, Umgebungsverdeckung, indirektes Licht und Leuchten.
- **Ground**: eine Bodenfläche unter dem Modell (an der Oberkante des Geländes des Modells, wenn es eines hat) und ihre Farbe.
- **Storeys**: jedes Geschoss ausblenden oder einblenden (nicht mit **Flach (ohne Geschosse)**).
- **Element**: klicke auf ein Element, um seinen Namen, die GlobalId, Klasse, Typ und Geschoss zu sehen; **Hide**, **Isolate** und **Show all**.
- **Quality**: Fast, Balanced oder Best, für langsamere oder schnellere Computer.

In der Ansicht ziehst du mit der linken Taste zum Drehen, mit der rechten oder mittleren zum Verschieben und drehst am Rad zum Zoomen. Was du im Panel einstellst, bleibt für das nächste Mal erhalten. Lapin schreibt die Skripte des Viewers neu, wenn ein neueres Lapin einen neueren Viewer mitbringt, außer du hast sie selbst geändert; die Projektdatei und die Szene kannst du in Godot nach Belieben ändern.
