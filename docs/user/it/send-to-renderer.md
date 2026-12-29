---
title: Inviare a Twinmotion o D5
order: 110.5
summary: Una scena di Twinmotion o D5 Render segue il modello: Lapin riscrive un file a ogni salvataggio e il motore di rendering lo ricarica con un clic, conservando i suoi materiali.
---

**File → Esporta → Invia al motore di rendering…** scrive il modello in un file che un motore di rendering legge, e lo mantiene aggiornato. Ogni volta che salvi il progetto, Lapin riscrive il file nello stesso posto con lo stesso nome. Nel motore di rendering premi un pulsante per ricaricarlo, e ciò che hai preparato lì (materiali, piante, persone, luci) resta.

- **Twinmotion** legge un file GLB. Funziona con Lapin così com’è.
- **D5 Render** legge un file FBX, che Lapin scrive tramite l’**estensione FBX** gratuita. Senza di essa, D5 è grigio nella finestra; **Installa dallo store** apre l’estensione in File → Estensioni…, poi invia di nuovo a D5.
- **Godot** scrive lo stesso GLB e, accanto, il visualizzatore proprio di Lapin per il motore gratuito Godot, che ricarica il modello da solo dopo ogni salvataggio (vedi [Inviare a Godot](#inviare-a-godot) più avanti).
- **Altro (GLB)** scrive lo stesso GLB per qualsiasi altro programma che ricarica un file (Blender, un visualizzatore web).

Invia al motore di rendering funziona solo nell’app desktop: il browser non ha un file che possa mantenere aggiornato. Nel browser usa **Esporta 3D…** (vedi [Importazione ed esportazione](import-export.md)).

![Invia al motore di rendering, con Twinmotion scelto](shots/send-to-renderer.webp)

## Inviare il modello

1. Salva il progetto una volta, perché il file abbia una cartella. Di norma va accanto al progetto, come *Casa.render.glb* per *Casa.lapin*; **Scegli…** lo mette altrove.
2. Scegli il **Motore di rendering**.
3. Scegli la **Vista**: **tutto il modello**, o una vista 3D salvata, che invia ciò che quella vista mostra. Con le fasi, scegli la **Fase** per inviare l’edificio com’è alla sua fine. L’**Origine** è il punto base del progetto salvo scelta diversa, così il modello resta al suo posto nel motore di rendering quando il punto di rilievo si sposta.
4. **Includi**: le **luci del modello** (le luci a pannello diventano spot, e la finestra lo dice), le **camere delle viste** (una per vista 3D salvata, con il suo nome) e **il sole**, al giorno e all’ora di **Vista → Sole e ombre**.
5. **Piante**: **Piante realistiche di Lapin** / **Corpi semplici (da sostituire nel renderer)** ([Il modello realistico](#il-modello-realistico)).
6. Lascia spuntato **Mantieni aggiornato (riscrivi al salvataggio)** e fai clic su **Invia**.

La prima volta, importa il file nel motore di rendering come qualsiasi modello. Poi, a ogni salvataggio in Lapin, premi **Reimport** in Twinmotion o **Reload** in D5. Lapin non chiede mai da sé al motore di rendering di ricaricare: nessuno dei due programmi lo permette a un altro senza il proprio plugin.

Inviando a un motore di rendering che ha già un collegamento, la finestra modifica quel collegamento: il file resta dov’è e **Aggiorna e scrivi** lo riscrive subito con le nuove opzioni. Per una seconda copia altrove, fai clic su **Nuovo collegamento…** accanto al file.

## Il modello realistico

Il file contiene il modello come lo mostra la vista 3D in **Vista → Qualità di visualizzazione → Realistica**, non i suoi semplici corpi colorati. **Alberi, arbusti, siepi, prato e colture** sono le piante della vista realistica stessa, ognuna come sta nella vista (lo stesso tronco, gli stessi rami e foglie, lo stesso posto, la stessa rotazione, dimensione e tonalità), anche quelle aggiunte da un'estensione (i pomodori, il mais e i fiori dell'orto). Il file tiene una copia di ogni tipo di pianta e la colloca molte volte, così un campo di mille piante resta leggero e Twinmotion lo prende come istanze. **I materiali portano le loro texture** (mattone, calcestruzzo, legno, intonaco, pietra, piastrelle) nel loro colore e nella loro dimensione; un materiale con la propria immagine la conserva. I materiali delle piante sono pochi e prendono il nome da ciò che sono, *Leaves (…)*, *Grass (…)*, *Bark (…)*, così puoi sostituirli nel renderer.

Ogni pianta è un oggetto a sé sotto la sua piantagione (*Tiglio 1*, *Tiglio 2*…). Se preferisci gli alberi del renderer, scegli **Corpi semplici (da sostituire nel renderer)**. Le piante realistiche vanno nei file GLB; il file FBX per D5 porta per ora i corpi semplici (con le texture). Una piantagione modificata subito prima che il file venga scritto (un salvataggio automatico di una sessione condivisa) va una volta come il suo corpo semplice, e le note del collegamento lo dicono; il salvataggio successivo o **Scrivi ora** rimette le sue piante. Il cielo, il terreno intorno al lotto e gli effetti di luce sono del renderer.

## Cosa conserva il motore di rendering

Twinmotion e D5 riconoscono ciò che hai preparato dal nome dell’oggetto, dal nome del materiale e dal posto dell’oggetto nell’albero del file. Lapin mantiene tutti e tre uguali da una scrittura all’altra:

- **Gli oggetti mantengono il nome.** Ogni elemento prende il suo nome e il suo GlobalId alla prima scrittura, e mantiene quel nome anche se lo rinomini in Lapin.
- **I materiali mantengono il nome.** Un materiale mantiene il nome che aveva alla prima scrittura del file, anche se lo rinomini in Lapin, così il motore di rendering non perde ciò che gli hai dato. Un materiale nuovo entra con il suo nome. Per dare comunque al file i nomi nuovi, scegli **Rinomina i materiali nel motore di rendering…** dallo stato del collegamento (sotto): il motore di rendering vede allora ogni materiale rinominato come nuovo, senza ciò che vi avevi impostato. Annulla ripristina i nomi.
- **L’albero resta lo stesso**: il progetto, l’edificio, un gruppo per piano, gli elementi. Un elemento spostato a un altro piano cambia posto nell’albero, e Twinmotion ripristina ciò che hai cambiato su quell’oggetto. Dopo una tale scrittura lo stato del collegamento mostra un avviso, con gli elementi nominati nel suo suggerimento. Se sposti spesso elementi tra i piani, spunta **Piatto (senza piani)**: ogni elemento sta allora direttamente sotto l’edificio, e uno spostamento tra piani non cambia nulla nell’albero.

I materiali escono da Lapin completi (colore, texture, rugosità, metallicità, vetro), quindi anche un materiale ripristinato dal motore di rendering appare corretto.

## Il collegamento nella barra di stato

![Lo stato del collegamento nella barra in basso](shots/send-to-renderer-status.webp)

Ogni collegamento compare nella barra in basso come *Twinmotion · Casa.render.glb · 12:03*: il motore di rendering, il file e quando è stato scritto l’ultima volta. Gira mentre il file viene scritto e diventa rosso se non è stato possibile (un file bloccato da un altro programma, una cartella senza permesso di scrittura); il suo suggerimento dice perché. Il salvataggio non fallisce mai a causa di un collegamento.

Fai clic su di esso per il suo menu:

- **Scrivi ora** scrive subito il file, anche se nulla è cambiato.
- **Modifica…** apre la finestra su questo collegamento.
- **Rinomina i materiali nel motore di rendering…** dà al file i nomi attuali dei materiali (vedi sopra).
- **Mostra nella cartella** apre la cartella del file.
- **Apri in Twinmotion** o **Apri in D5 Render** apre il file con il programma con cui il tuo computer apre quel tipo di file. Per un collegamento a Godot, **Apri in Godot** apre in Godot il progetto del visualizzatore di Lapin.
- **Interrompi** rimuove il collegamento. Il file resta dov’è; il motore di rendering conserva la sua scena.

Un collegamento fa parte del progetto: si salva con esso, torna quando il progetto si apre e si annulla come ogni modifica.

## Inviare a Godot

[Godot](https://godotengine.org) è un motore di gioco gratuito e open source (MIT). Con **Godot** scelto come motore di rendering, Lapin scrive il GLB e, accanto, un piccolo progetto Godot suo: per *Casa.render.glb* la cartella *Casa.render-godot*. Ti serve Godot 4.4 o più recente, da godotengine.org (Lapin non lo installa).

1. Invia il modello a **Godot** come sopra, con **Mantieni aggiornato** spuntato.
2. Apri il *project.godot* della cartella in Godot (o **Apri in Godot** nello stato del collegamento) e premi **Run** (<kbd>F5</kbd>).
3. Lavora in Lapin come al solito. Finché Lapin tiene il progetto aperto, il visualizzatore segue ogni modifica mentre la fai (un muro spostato, un materiale cambiato, una porta eliminata), senza salvare: trova Lapin da solo e scrive *Live with Lapin* sotto il file nel suo pannello. Senza Lapin mostra il file e lo ricarica dopo ogni salvataggio. In entrambi i casi la camera resta dov’era.

Il pannello del visualizzatore è a sinistra (<kbd>H</kbd> lo nasconde) ed è in inglese:

- **File**: il file, quando è stato caricato l’ultima volta, quanti oggetti e triangoli ha; **Reload**, **Open…** (un altro GLB), **Screenshot** (un PNG accanto al file) e **Reload when Lapin saves**.
- **View**: le viste d’angolo, ad altezza d’occhio, dall’alto e **Frame**; le camere delle viste 3D salvate, quando il file le contiene; il campo visivo e la velocità di <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> (muoversi) e <kbd>Q</kbd> <kbd>E</kbd> (giù, su).
- **Walk**: **Walk in first person** (o <kbd>V</kbd>) ti mette in piedi: da fuori, a terra davanti a ciò che mostra il centro della vista; dentro, sul pavimento che guardi. Il mouse guarda, <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> cammina, <kbd>Shift</kbd> corre, <kbd>Space</kbd> salta, un clic nomina l'elemento sotto la croce, e <kbd>V</kbd> o <kbd>Esc</kbd> esce. I pavimenti ti reggono e i muri ti fermano; i gradini fino a 40 cm si salgono. Imposti l'altezza degli occhi e la velocità di camminata; **Pass through doors and plants** ti lascia attraversare le porte (attivo per impostazione predefinita); con **Floors and walls** disattivato voli attraverso tutto (<kbd>E</kbd> <kbd>Q</kbd> su e giù). **Carry a lantern** illumina i locali intorno a te mentre cammini, per un modello senza luci proprie; le luci del modello (inviate con **luci del modello**) lo illuminano così come sono.
- **Sun**: **Lapin's sun** prende il sole contenuto nel file (spunta **il sole** quando invii); oppure imposti tu direzione, altezza, intensità e temperatura colore, e le ombre.
- **Sky and light**: esposizione, luce del cielo, foschia, illuminazione globale, occlusione ambientale, luce indiretta e bagliore.
- **Ground**: un piano di terreno sotto il modello (alla sommità del terreno del modello, quando ne ha uno) e il suo colore.
- **Storeys**: nascondi o mostra ogni piano (non con **Piatto (senza piani)**).
- **Element**: clicca su un elemento per vederne nome, GlobalId, classe, tipo e piano; **Hide**, **Isolate** e **Show all**.
- **Quality**: Fast, Balanced o Best, per computer più lenti o più veloci.

Nella vista trascina con il tasto sinistro per orbitare, con il destro o il centrale per spostare, e gira la rotella per lo zoom. Quello che imposti nel pannello resta per la volta successiva. Lapin riscrive gli script del visualizzatore quando un Lapin più recente porta un visualizzatore più recente, a meno che tu non li abbia modificati; il file del progetto e la scena puoi cambiarli in Godot come vuoi.
