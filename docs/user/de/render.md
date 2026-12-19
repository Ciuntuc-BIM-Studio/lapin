---
title: Rendern
order: 72
summary: Rendern Sie die 3D-Ansicht wie ein Foto mit physikalisch verfolgtem Licht und speichern Sie sie als Bild in beliebiger Größe.
---

# Rendern

Die 3D-Ansicht lässt sich **rendern**: Das Licht wird so verfolgt, wie es sich tatsächlich ausbreitet – von der Sonne, dem Himmel und jeder Leuchte, reflektiert an Wänden, Böden und Decken sowie durch Glas gebrochen –, bis das Bild wie ein Foto aussieht. Lapin rendert exakt das, was die Ansicht zeigt (dieselben Elemente, Materialien und Texturen, denselben Zuschnitt durch einen Schnitt oder den Schnittkasten, dieselben Geschosse und ausgeblendeten Elemente), mit dem eigenen Himmel und der Sonne der Ansicht am Tag und zur Uhrzeit des Projekts sowie mit deren Belichtung und Weißabgleich.

Die Live-Ansicht kommt mit ihrem Schein und indirekten Licht bereits nahe heran (siehe [Lichter und die Nacht](views.md#lights-and-the-night)); ein Rendering bleibt dennoch das exakte Bild: jede Leuchte mit ihrem Schatten, jede Reflexion, Spiegel und Glas.

Für das Rendern wird die Ansichtsstufe **Mittel** oder **Realistisch** benötigt (Ansicht → **Darstellungsqualität**, siehe [Realistisch, mit der Sonne](views.md#realistic-with-the-sun)).

## Die Ansicht rendern

Klicken Sie unten rechts in der 3D-Ansicht auf **Rendern** (oder Ansicht → **Rendern**). Das Bild beginnt körnig und klärt sich Sample für Sample, solange die Kamera ruht; drehen, zoomen oder verschieben Sie sie, beginnt es neu, während die Live-Ansicht die Bewegung zeigt. Der Chip unten zeigt den Fortschritt (*128 Samples · 0:42*); er hält an, sobald das Bild fertig ist (standardmäßig nach 256 Samples). **×** bringt die Live-Ansicht zurück.

![Ein Ziegelhaus am Mittag, gerendert: das Licht des Himmels, die weichen Schatten der Sonne, das Relief des Ziegels](shots/render-exterior.webp)

Was ein gerendertes Bild hat, was der Live-Ansicht fehlt:

- **Licht, das reflektiert wird.** Ein von seinen Leuchten erhellter Raum erhält Deckenlicht durch das von Boden und Wänden zurückgeworfene Licht; eine Ecke ist dunkler, weil sie weniger Licht erreicht, nicht durch eine Ersatzschattierung.
- **Jede Leuchte.** Die Live-Ansicht zeichnet nur die nächsten Leuchten und wenige mit Schatten; ein Rendering berücksichtigt alle, jede mit ihrem eigenen weichen Schatten (eine Glühbirne misst wenige Zentimeter, ein Lichtpaneel seine eigene Größe), und die IES-Verteilung eines Herstellers formt ihr Licht.
- **Die weichen Schatten der Sonne und das Licht des Himmels** vom gesamten Himmel zugleich.
- **Glas**, das Licht bricht und spiegelt, sowie Materialien so rau oder glänzend, wie ihre Maps es angeben (siehe [Textursets](materials.md#texture-sets)).

## Rendereinstellungen

**Einstellungen…** am Chip (oder Ansicht → **Rendereinstellungen**) öffnet den Render-Dialog:

![Der Render-Dialog](shots/render-dialog.webp)

- **Größe**: die des Fensters, **1080p** (1920 Pixel breit), **4K** (3840 breit), **8K** (7680 breit), **16K** (15360 breit) oder eine eigene bis 16384 Pixel je Seite; die Größen behalten das Seitenverhältnis der Ansicht bei. Das gespeicherte Bild wird in dieser Größe gerendert, unabhängig von der Fenstergröße.
- **Fertig nach**: so vielen **Samples** (64 bis 4096: mehr bedeutet sauberer und langsamer) oder so vielen Sekunden.
- **Entrauschen** entfernt das letzte Korn. In der Ansicht übernimmt das Lapins eigener Denoiser, geführt von Farben, Normalen und Tiefe des Bildes, sodass Kanten, Fugen und Texturen scharf bleiben. Ein gespeichertes Bild in der Desktop-App wird von Intel Open Image Denoise entrauscht, das mit Lapin geliefert wird; im Browser von Lapins eigenem.
- **Schärfentiefe**: Vorder- und Hintergrund werden unscharf wie durch ein Kameraobjektiv. Klicken Sie auf **In der Ansicht wählen** und dann auf das, was scharf sein soll; die **Blende** bestimmt, wie weich der Rest wird (f/1,4 stark, f/16 kaum).
- **Belichtung** und **Weißabgleich**: die der Ansicht (Ansicht → **Darstellungsqualität**) oder eigene Werte für das Bild.

- **Datei**: **PNG, 8 Bit**, **PNG, 16 Bit** (feinere Abstufungen für die Nachbearbeitung) oder **JPEG** (kleiner).

**Bild speichern…** rendert das Bild in seiner Größe und speichert es. Während des Renderns zeigt die Ansicht den Fortschritt, und der Dialog meldet den Stand (**Stopp** bricht ab).

Größe, Dateiformat, Schärfentiefe, Belichtung und Weißabgleich bilden die **Render-Vorgabe** der Ansicht: Sie werden mit der vorderen 3D-Ansicht im Projekt gespeichert, sodass jede gespeicherte 3D-Ansicht ihr eigenes Bild behält und ein Kollege, der das Projekt öffnet, es genauso rendert. **Fertig nach** und **Entrauschen** hängen von der Grafikkarte ab und bleiben daher für jede Ansicht auf diesem Computer. Eine Ansicht eines von einem älteren Build gespeicherten Projekts, die keine Vorgabe mitbringt, zeigt die Einstellungen dieses Computers und speichert sie bei der ersten Änderung.

## Einzelbilder

**Beliebige Größe.** Ein Bild, das größer ist, als die Grafikkarte am Stück halten kann (8K, 16K, ein Druck mit 300 dpi), wird in Kacheln gerendert: Die Kamera betrachtet einen Ausschnitt des Bildes nach dem anderen, jede Kachel erhält ihre eigenen Samples und ihre eigene Entrauschung, und die Kacheln werden zusammengefügt. Jede Kachel wird etwas größer gerendert als der behaltene Ausschnitt, damit der Denoiser an den Rändern echte Nachbarn hat und keine Naht sichtbar wird; nur das Rauschen des Path-Tracers unterscheidet sich von Kachel zu Kachel, und das entspricht dem Rauschen des gesamten Bildes. Der Fortschritt zählt die Kacheln, und ein Zeitlimit wird auf sie aufgeteilt. Ein JPEG darf so groß sein, wie es die Zeichenfläche des Browsers erlaubt; ist es zu groß, speichern Sie als PNG.

**Was in der Datei steckt.** Jedes Bild trägt mit, was es darstellt: Projekt, Ansicht, Datum und Uhrzeit, die Sonne (Tag und Stunde, Azimut und Höhe) sowie Größe und Samples. Ein PNG speichert sie als Text-Chunks, ein JPEG als Kommentar; jedes Bildprogramm, das Dateitexte anzeigt, zeigt sie an.

**Die Render-Warteschlange.** Ansicht → **Render-Warteschlange** (oder **Render-Warteschlange…** im Render-Dialog) listet die 3D-Ansichten des Projekts auf. Haken Sie die zu rendernden Ansichten an und geben Sie jeder ihre eigene **Größe** (1080p, 4K, 8K oder eine eigene), **Qualität** (Entwurf 64 Samples, Normal 256, Hoch 1024) und **Datei**. **Rendern** holt jede Ansicht nacheinander nach vorn und speichert ihr Bild – benannt nach Projekt, Ansicht und Größe – im gewählten Ordner (der Browser lädt die Dateien herunter). Die neben jeder Ansicht angezeigte Zeit wird anhand des letzten auf diesem Computer gerenderten Bildes geschätzt; vor dem ersten anhand der Geschwindigkeit eines aktuellen Laptops.

![Die Render-Warteschlange](shots/render-queue.webp)

Eine fehlgeschlagene Ansicht (etwa weil der Speicher der Grafikkarte nicht reichte) wird mit dem Grund als **Fehlgeschlagen** markiert, und die Warteschlange macht mit der nächsten weiter; starten Sie sie erneut, setzt sie dort fort, wo sie stand: fertige Bilder werden nicht noch einmal gerendert, die fehlgeschlagene wird erneut versucht. **Stopp** bricht das laufende Bild ab und lässt die übrigen wartend stehen. Die Warteschlange arbeitet, solange die App geöffnet und ihr Fenster sichtbar ist (ein minimiertes oder verdecktes Fenster kann vom System pausiert werden).

Die Liste der Warteschlange (angehakte Ansichten, Größen, Qualitäten und Dateiformate) wird auf diesem Computer gespeichert.

## Panoramen

Ansicht → **Panorama und Video**, Reiter **Panorama**. Lapin rendert die 3D-Ansicht sechsmal vom Standpunkt der 3D-Kamera aus (die vier Seiten, oben und unten, jeweils 90°) und fügt sie zu einem 360°-Bild zusammen, 4096 × 2048 oder 8192 × 4096, wobei die Bildmitte in Blickrichtung der Kamera liegt. Die Datei (JPEG oder PNG) enthält die Photo-Sphere-Metadaten (GPano), die Betrachter wie Facebook, Google Fotos, Windows und VR-Headsets benötigen, um es als rundum begehbare Kugel darzustellen.

**Erzeugt durch** legt fest, wie jede Seite gerendert wird: **Pfadverfolgung** (derselbe Renderer wie in der Render-Ansicht, mit Ihren gewählten Samples und der Entrauschung der Rendereinstellungen; die Seiten werden wie ein großes Einzelbild gekachelt gerendert, sodass 8K möglich ist) oder **Die Live-Ansicht** (die Ansicht, wie das Fenster sie zeichnet – deutlich schneller; ihre Seiten sind so groß wie das Fenster).

## Video

Der Reiter **Video** rendert ein Bild je Einzelbild und schreibt sie als **MP4 (H.264)**, kodiert vom eigenen Encoder des Browsers, oder – falls der Browser keinen hat – als nummerierte PNG-Bilder (der Dialog weist darauf hin). Was sich bewegt, wird unter **Bewegt sich** gewählt:

- **Kamerapfad.** Bringen Sie die 3D-Ansicht an den Startpunkt des Videos und drücken Sie **Schlüssel aus der Ansicht hinzufügen**; bewegen Sie die Ansicht, fügen Sie den nächsten Schlüsselpunkt hinzu, und so weiter. Jeder Schlüsselpunkt hat seine Zeit in Sekunden. Die Kamera fliegt auf einer glatten Bahn (einer Catmull-Rom-Kurve) durch die Schlüsselpunkte, passiert jeden zu seiner Zeit, und ihr Sichtfeld folgt ebenfalls. Das Kamerasymbol neben einem Schlüsselpunkt bringt die Ansicht dorthin. Die Schlüsselpunkte werden für jede 3D-Ansicht auf diesem Computer gespeichert.
- **Sonnen-Zeitraffer.** Die Kamera bleibt stehen, und die Sonne läuft von einem Tag und einer Stunde zu einer anderen (derselbe Tag von morgens bis abends oder die Tage einer Jahreszeit zur selben Stunde) über die von Ihnen angegebene Dauer in Sekunden.

Wählen Sie die Größe (720p, 1080p, 4K), die Bilder pro Sekunde und beim Path-Tracing die Samples je Bild; der Dialog zeigt die Anzahl der Einzelbilder und eine ungefähre Dauer. **Stopp** bricht das Video ab und schreibt nichts. Jedes erstellte oder fehlgeschlagene Panorama und Video wird in der [Render-Warteschlange](#einzelbilder) aufgeführt.

Die Bilder zeigen das, was die 3D-Ansicht zeigt (ihre Layer, Phasen und ihren Schnittkasten), und das Modell wird nur gelesen: Am Projekt ändert sich nichts.

![Der Dialog Panorama und Video](shots/render-movie.webp)

## Bäume und Pflanzen

In der realistischen Ansicht werden Pflanzen detailliert gezeichnet (siehe [Bäume und Sträucher](site.md#detailed-in-the-realistic-view)), und ein Rendering übernimmt sie genau so: Blätter und Nadeln werden aus ihren Bildern ausgeschnitten, sodass die Sonne in Flecken durch eine Krone fällt und ihr Schatten gesprenkelt ist. Ein Garten mit einigen hundert Pflanzen fügt dem Rendering rund eine Million Dreiecke und einige Sekunden vor dem ersten Sample hinzu.

![Der gerenderte Garten](shots/render-vegetation-traced.webp)

## Bei Nacht

Stellen Sie unter Ansicht → **Sonne und Schatten** eine Uhrzeit nach Sonnenuntergang ein: Der Himmel dunkelt ab, die Belichtung öffnet sich und die Leuchten erhellen die Räume (siehe [Lichter und die Nacht](views.md#lights-and-the-night)). Ein Rendering zeigt die Räume dann so, wie ihre Lampen sie beleuchten, mit Licht, das von Wänden und Decke abprallt; in der Dämmerung zeigt das Fenster noch das letzte Licht des Himmels.

![Ein Wohnzimmer in der Dämmerung, beleuchtet von zwei Einbauleuchten, einer Pendelleuchte und einem Strahler](shots/render-interior.webp)

## Wie schnell

Ein kleines Haus rendert in 1080p und 256 Samples auf einem aktuellen Computer in rund einer Minute; ein Raum bei Nacht, in dem das Licht öfter abprallt, dauert länger. Das Bild in der Ansicht wird in der eigenen Pixelauflösung des Bildschirms gerendert (auf einem hochauflösenden Display mit der Hälfte seiner Gerätepixel), sodass es sich schneller klärt; ein gespeichertes Bild wird in voller Größe gerendert.

Der Himmel ist der der Ansicht: Ort, Tag und Stunde des Projekts. Ein fotografierter Himmel (ein HDRI) bleibt einer späteren Version vorbehalten.
