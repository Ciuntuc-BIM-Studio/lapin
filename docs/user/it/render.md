---
title: Render
order: 72
summary: Renderizza la vista 3D come una fotografia, tracciando la luce mentre rimbalza, e salvala come immagine di qualsiasi dimensione.
---

# Render

La vista 3D può essere **renderizzata**: la luce viene tracciata così come viaggia realmente, dal sole, dal cielo e da ogni lampada, rimbalzando su muri, pavimenti e soffitti e attraversando il vetro, finché l’immagine appare come una fotografia. Lapin renderizza esattamente ciò che mostra la vista (gli stessi elementi, materiali e texture, lo stesso taglio di una sezione o del box di sezione, gli stessi piani ed elementi nascosti), con il cielo e il sole propri della vista nel giorno e nell’ora del progetto, e con la sua esposizione e il suo bilanciamento del bianco.

La vista dal vivo si avvicina molto con il suo bagliore e la luce riflessa (vedi [Luci e notte](views.md#lights-and-the-night)); un render resta comunque l’immagine esatta: ogni luce con la propria ombra, ogni rimbalzo, gli specchi e il vetro.

Il rendering richiede la vista **Media** o **Realistica** (Vista → **Qualità di visualizzazione**, vedi [Realistico, con il sole](views.md#realistic-with-the-sun)).

## Renderizzare la vista

Premi **Render** nell’angolo in basso a destra della vista 3D (oppure Vista → **Render**). L’immagine parte granulosa e si schiarisce campione dopo campione mentre la camera resta ferma; ruota, ingrandisci o sposta e riparte da capo, mostrando la vista dal vivo mentre la camera si muove. Il badge in basso indica a che punto è arrivato (*128 campioni · 0:42*); si ferma quando l’immagine è pronta (per impostazione predefinita dopo 256 campioni). **×** riporta alla vista dal vivo.

![Una casa in mattoni a mezzogiorno, renderizzata: la luce del cielo, le ombre morbide del sole, il rilievo del mattone](shots/render-exterior.webp)

Che cosa ha un’immagine renderizzata rispetto alla vista dal vivo:

- **Luce che rimbalza.** Una stanza illuminata dalle sue lampade ha il soffitto illuminato dalla luce riflessa dal pavimento e dalle pareti; un angolo è più scuro perché vi arriva meno luce, non per un’ombra approssimata.
- **Ogni luce.** La vista dal vivo disegna solo le luci più vicine, e poche con ombre; un render le considera tutte, ciascuna con la propria ombra morbida (una lampadina è larga pochi centimetri, un pannello ha la propria dimensione), e la distribuzione IES del produttore modella la sua luce.
- **Le ombre morbide del sole e la luce del cielo** da tutta la volta celeste insieme.
- **Vetro** che devia e riflette la luce, e materiali ruvidi o lucidi secondo quanto stabiliscono le loro mappe (vedi [Set di texture](materials.md#texture-sets)).

## Impostazioni render

**Impostazioni…** sul badge (oppure Vista → **Impostazioni render**) apre la finestra di dialogo Render:

![La finestra di dialogo Render](shots/render-dialog.webp)

- **Dimensione**: quella della finestra, **1080p** (1920 di larghezza), **4K** (3840 di larghezza), **8K** (7680 di larghezza), **16K** (15360 di larghezza) oppure personalizzata, fino a 16384 pixel per lato; le dimensioni mantengono le proporzioni della vista. L’immagine salvata viene renderizzata a quella dimensione, qualunque sia quella della finestra.
- **Termina dopo**: un certo numero di **campioni** (da 64 a 4096: di più significa più pulita e più lenta) oppure un certo numero di secondi.
- **Denoise** elimina l’ultima grana. Nella vista lo fa il denoiser proprio di Lapin, guidato dai colori, dalle normali e dalla profondità dell’immagine affinché spigoli, giunti e texture restino nitidi. Un’immagine salvata nell’app desktop viene sottoposta a denoise da Intel Open Image Denoise, incluso in Lapin; nel browser, dal denoiser di Lapin.
- **Profondità di campo**: ciò che è vicino e lontano sfoca, come attraverso l’obiettivo di una fotocamera. **Scegli nella vista** e fai clic su ciò che deve essere a fuoco; l’**apertura** imposta quanto sfoca il resto (f/1.4 molto, f/16 quasi per nulla).
- **Esposizione** e **Bilanciamento del bianco**: quelli della vista (Vista → **Qualità di visualizzazione**), oppure propri dell’immagine.

- **File**: **PNG, 8 bit**, **PNG, 16 bit** (sfumature più fini, per la correzione colore successiva) oppure **JPEG** (più leggero).

**Salva immagine…** renderizza l’immagine alla sua dimensione e la salva. Mentre renderizza, la vista la mostra prendere forma e la finestra indica l’avanzamento (**Interrompi** la annulla).

La dimensione, il file, la profondità di campo, l’esposizione e il bilanciamento del bianco costituiscono il **preset di render** della vista: vengono salvati con la vista 3D in primo piano, nel progetto, così ogni vista 3D salvata conserva la propria immagine e un collega che apre il progetto la renderizza allo stesso modo. **Termina dopo** e **Denoise** dipendono dalla scheda grafica, quindi restano su questo computer per ogni vista. Una vista di un progetto salvato da una versione precedente, che non conserva alcun preset, mostra ciò che era impostato su questo computer e lo salva alla prima modifica.

## Immagini statiche

**Qualsiasi dimensione.** Un’immagine più grande di quanto la scheda grafica possa contenere (8K, 16K, una stampa a 300 dpi) viene renderizzata a porzioni: la camera guarda una parte dell’immagine alla volta, ogni porzione riceve i propri campioni e il proprio denoise, e le porzioni vengono unite. Ogni porzione viene renderizzata un po’ più grande della parte conservata, così il denoiser ha vicini reali ai bordi e non si vede alcuna giunzione; solo la grana del tracciamento varia leggermente da una porzione all’altra, ed è la grana dell’intera immagine. L’avanzamento conta le porzioni e un eventuale limite di tempo viene diviso tra esse. Un JPEG può essere grande quanto consente il canvas del browser; se è troppo grande, salva un PNG.

**Che cosa contiene il file.** Ogni immagine porta con sé ciò che è: il progetto, la vista, la data e l’ora, il sole (giorno e ora, azimut e altezza), la dimensione e i campioni. Un PNG li conserva come blocchi di testo, un JPEG come commento; qualsiasi programma di immagini che mostra i dati testuali del file li visualizza.

**La coda di render.** Vista → **Coda di rendering** (oppure **Coda di rendering…** nella finestra Render) elenca le viste 3D del progetto. Spunta quelle da renderizzare e assegna a ciascuna **dimensione** (1080p, 4K, 8K o personalizzata), **qualità** (bozza 64 campioni, normale 256, alta 1024) e **file**. **Render** porta ogni vista in primo piano, una dopo l’altra, e ne salva l’immagine, denominata con il nome del progetto, della vista e della dimensione, nella cartella che scegli (il browser le scarica). Il tempo mostrato accanto a ogni vista è stimato dall’ultima immagine renderizzata da questo computer; prima della prima, dalla velocità di un portatile recente.

![La coda di render](shots/render-queue.webp)

Una vista che non riesce (per esempio se la scheda grafica ha esaurito la memoria) viene segnata come **Non riuscita** con il motivo, e la coda prosegue con la successiva; avviala di nuovo e riprende da dove si era fermata: le immagini completate non vengono renderizzate di nuovo, quella non riuscita viene ritentata. **Interrompi** annulla l’immagine in corso e lascia in attesa le restanti. La coda funziona finché l’app è aperta e la sua finestra è visibile (una finestra ridotta a icona o nascosta può essere messa in pausa dal sistema).

L’elenco della coda (le viste spuntate, le loro dimensioni, qualità e file) è conservato su questo computer.

## Panorami

Vista → **Panorama e video**, scheda **Panorama**. Lapin renderizza la vista 3D sei volte dal punto in cui si trova la camera 3D (i quattro lati, l’alto e il basso, ciascuno a 90°) e li unisce in un’unica immagine a 360°, 4096 × 2048 oppure 8192 × 4096, con il centro dell’immagine nella direzione in cui guarda la camera. Il file (un JPEG o un PNG) contiene i metadati della fotosfera (GPano) necessari a visualizzatori come Facebook, Google Foto, Windows e i visori VR per mostrarlo come una sfera in cui guardarsi attorno.

**Realizzata** sceglie come viene renderizzata ogni faccia: **Tracciamento di percorsi** (lo stesso motore della vista Render, con i campioni che scegli e il denoise delle impostazioni Render; le facce vengono renderizzate a porzioni come un’immagine grande, quindi è possibile arrivare a 8K) oppure **La vista dal vivo** (la vista così come la disegna la finestra, molto più veloce; le sue facce sono grandi quanto la finestra).

## Video

La scheda **Video** renderizza un’immagine per fotogramma e le scrive come **MP4 (H.264)**, codificato dal codificatore del browser oppure, dove il browser non ne ha uno, come immagini PNG numerate (la finestra lo indica). Ciò che si muove si sceglie sotto **Cosa si muove**:

- **Percorso camera.** Porta la vista 3D dove inizia il video e premi **Aggiungi una chiave dalla vista**; sposta la vista, aggiungi il fotogramma chiave successivo e così via. Ogni fotogramma chiave ha il proprio tempo in secondi. La camera segue un percorso fluido (una curva Catmull-Rom) attraverso i fotogrammi chiave, passando per ciascuno al suo istante, e anche il campo visivo segue. L’icona della fotocamera accanto a un fotogramma chiave porta la vista lì. I fotogrammi chiave sono conservati su questo computer per ciascuna vista 3D.
- **Time-lapse del sole.** La camera resta ferma e il sole si sposta da un giorno e un’ora a un altro (lo stesso giorno dalla mattina alla sera, oppure i giorni di una stagione alla stessa ora), nei secondi che imposti.

Scegli la dimensione (720p, 1080p, 4K), i fotogrammi al secondo e, per il path tracing, i campioni per fotogramma; la finestra mostra il numero di fotogrammi e un tempo indicativo. **Interrompi** annulla il video e non scrive nulla. Ogni panorama e video creato, o non riuscito, è elencato nella [Coda di render](#still-images).

Le immagini mostrano ciò che mostra la vista 3D (i suoi layer, fasi e box di sezione), e il modello viene solo letto: nulla nel progetto cambia.

![La finestra Panorama e video](shots/render-movie.webp)

## Alberi e piante

Nella vista realistica le piante sono disegnate in dettaglio (vedi [Alberi e arbusti](site.md#detailed-in-the-realistic-view)), e un render le prende così come sono: le foglie e gli aghi sono ritagliati dalle loro immagini, così il sole filtra attraverso una chioma a chiazze e la sua ombra è screziata. Un giardino di qualche centinaio di piante aggiunge circa un milione di triangoli al render e pochi secondi prima del primo campione.

![Il giardino renderizzato](shots/render-vegetation-traced.webp)

## Di notte

Imposta un’ora dopo il tramonto in Vista → **Sole e ombre**: il cielo si scurisce, l’esposizione si apre e gli apparecchi illuminanti illuminano i locali (vedi [Luci e notte](views.md#lights-and-the-night)). Un render mostra allora i locali così come li illuminano le loro lampade, con la luce che rimbalza sulle pareti e sul soffitto; al crepuscolo la finestra mostra ancora l’ultima luce del cielo.

![Un soggiorno al crepuscolo, illuminato da due faretti a incasso, una sospensione e uno spot](shots/render-interior.webp)

## Quanto è veloce

Una piccola casa si renderizza a 1080p e 256 campioni in circa un minuto su un computer recente; una stanza di notte, dove la luce rimbalza di più, richiede più tempo. L’immagine nella vista viene renderizzata ai pixel propri dello schermo (su uno schermo ad alta densità, metà dei suoi pixel fisici), quindi si schiarisce più in fretta; un’immagine salvata viene renderizzata alla sua dimensione completa.

Il cielo è quello della vista: il luogo, il giorno e l’ora del progetto. Un cielo fotografato (un HDRI) è previsto per una versione futura.
