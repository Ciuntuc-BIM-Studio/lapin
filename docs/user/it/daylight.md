---
title: Studi di illuminazione naturale
order: 58.5
summary: Ore di sole, fattore di luce diurna e illuminamento nei locali e sulle facce scelte, calcolati dal motore di Lapin, disegnati su piante e tavole, mostrati in 3D, elencati per locale ed esportati in CSV. Valori progettuali indicativi.
---

**Vista → Studi di illuminazione naturale** calcola quanto sole e quanta luce naturale ricevono i locali. Uno studio stende una griglia di celle sul piano di lavoro di ciascun locale (per impostazione predefinita a 0,70 m dal pavimento) e sulle facce degli elementi che scegli (un terreno, una facciata, un tetto), poi lancia raggi da ogni cella contro il modello: muri, solai, tetti, i telai delle finestre, gli edifici vicini, il terreno. Il vetro lascia passare la luce secondo la propria trasmittanza visibile.

I risultati sono **valori progettuali indicativi**, utili per confrontare rapidamente le opzioni nelle prime fasi: cielo e sole geometrici, un solo rimbalzo all'esterno e una riflessione media all'interno di ciascun locale. Non costituiscono una simulazione di verifica normativa (Radiance e strumenti analoghi modellano la luce in dettaglio).

![Uno studio del fattore di luce diurna e i suoi locali](shots/daylight-dialog.webp)

## Creare uno studio

Scegli una preimpostazione sotto **Nuovo studio…**; ciascuna compila che cosa calcola, il giorno e un obiettivo, tutti modificabili:

- **Ordinanza MS 119/2014, art. 3**: almeno 1½ ore di sole nei locali abitabili al solstizio d'inverno;
- **SR EN 17037, esposizione solare (minimo)**: 1,5 ore in un giorno compreso tra il 1° febbraio e il 21 marzo;
- **Fattore di luce diurna del 2 %** su metà di ciascun locale;
- **SR EN 17037, illuminamento (minimo)**: 300 lx su metà del locale per metà delle ore di luce diurna, in una giornata serena.

Questi valori sono i punti di partenza delle preimpostazioni, contrassegnati come indicativi: le norme applicabili al tuo progetto, e il loro esatto metodo di misura, spettano a te da verificare e impostare.

Poi scegli:

- **Calcola**: **Ore di sole** (ore di sole diretto), **Fattore di luce diurna** (% della luce esterna sotto un cielo coperto) oppure **Illuminamento** (lux sotto un cielo sereno, con il sole).
- **Locali**: tutti i locali del progetto, tutti i locali di un piano o i locali selezionati. **Facce di → Usa la selezione** aggiunge le facce degli elementi selezionati (rivolte verso l'alto o di lato; le facce rivolte verso il basso vengono escluse).
- **Giorno** e **Ore** (ore di sole e illuminamento), con un passo di 5, 10 o 15 minuti; ogni campione cade al centro del proprio intervallo. Le ore di sole accettano anche un intervallo di giorni (**a**, **ogni** n giorni): ogni cella mostra quindi le ore medie giornaliere.
- **Griglia**: 100, 250, 500 o 1000 mm. La griglia parte dall'origine del progetto, così le griglie dei locali adiacenti risultano allineate. Uno studio ammette al massimo 80.000 celle.
- **Il vetro blocca il sole** (ore di sole): disattivato per impostazione predefinita, così il sole entra nel locale attraverso le finestre.
- **Raggi** per cella (128, 256 o 512) e le **Riflettanze** del locale (soffitto 0,7, pareti 0,5, pavimento 0,2 per impostazione predefinita) per il fattore di luce diurna e l'illuminamento.
- **Obiettivo**: una cella supera la prova quando raggiunge il valore (per l'illuminamento, per la quota di ore di luce diurna che imposti); un locale la supera quando la quota della sua area che imposti la supera (0: in qualunque punto del locale).

Il sole è quello del progetto: Gestisci → **Posizione** imposta il luogo, e il suo fuso orario e l'ora legale lo seguono (senza un luogo, Bucarest).

## Esecuzione

**Esegui** calcola lo studio. Uno studio esteso richiede un po' di tempo: viene mostrato l'avanzamento e **Annulla** lo interrompe senza modificare nulla. I risultati restano nel progetto; nulla viene ricalcolato automaticamente. Quando il modello o lo studio cambia, la finestra segnala che i risultati sono **non aggiornati**: eseguilo di nuovo.

Per ciascun locale la tabella riporta **media**, **minimo** e **massimo**, **uniformità** (minimo ÷ media), la quota di area che raggiunge l'obiettivo e se supera la verifica. In uno studio del fattore di luce diurna o dell'illuminamento ciascun locale mostra anche la superficie vetrata (W), la trasmittanza del vetro (τ), la riflettanza media (R) e la componente riflessa internamente (IRC).

**Mostra in 3D** colora le celle nella vista 3D, con la legenda nell'angolo: i dieci colori di Ladybug dal blu al rosso (ore di sole 0–7 h, fattore di luce diurna 0–5 %, illuminamento 0–2000 lx), oppure verde e rosso quando lo studio ha un obiettivo.

![Il fattore di luce diurna in 3D, con il tetto nascosto](shots/daylight-3d.webp)

## Su piante, tavole e abachi

Uno studio viene disegnato sulle piante del piano dei suoi locali, sul pavimento di ciascun locale, con la legenda e la media di ogni locale accanto; poiché è il motore a disegnarlo, una pianta inserita in una tavola lo stampa anch'essa, anche nel PDF. Togli la spunta da **La mappa sulle piante dei locali** per escludere uno studio dalle piante; le piante mostrano l'ultimo studio eseguito.

![Ore di sole al solstizio d'inverno, sulla pianta](shots/daylight-plan.webp)

L'abaco **Illuminazione naturale per locale** elenca ciascun locale dell'ultimo studio eseguito (o dello studio indicato nell'abaco): gli stessi valori della finestra. **CSV** esporta ogni cella: numero, locale o elemento, coordinate, normale, valore e, in presenza di un obiettivo, se lo supera.

## Come viene calcolato

- **Ore di sole**: per ogni campione temporale, un raggio dalla cella verso il sole (fino a 1500 m), conteggiato quando il sole è sopra l'orizzonte, non sfiora la faccia della cella e non è bloccato.
- **Fattore di luce diurna**: i raggi della cella si distribuiscono sul suo emisfero celeste (pesati con il coseno) sotto il cielo coperto standard CIE, la cui luminanza cresce dall'orizzonte allo zenit come (1 + 2 sin α) / 3. Un raggio che raggiunge il cielo somma la luminanza della propria porzione; uno che colpisce il terreno sotto l'orizzonte somma la luce del terreno (riflettanza 0,2); uno che incontra una superficie esterna somma la sua luce (riflettanza 0,2). Il vetro lungo il percorso moltiplica per la propria trasmittanza visibile. I raggi che terminano all'interno del locale stesso della cella sono affidati alla **componente riflessa internamente**, calcolata per l'intero locale con la formula split-flux del BRE: IRC = τ W / (A (1 − R)) × (39 Rfw + 5 Rcw), dove W è l'area vetrata, A l'area di tutte le superfici del locale, R la loro riflettanza media, Rfw quella del pavimento e della metà inferiore delle pareti, Rcw quella del soffitto e della metà superiore delle pareti, e τ la trasmittanza della vetratura.
- **Illuminamento**: gli stessi raggi sotto il cielo sereno CIE di ciascun campione temporale, scalati sulla luce diffusa di cielo sereno, più il sole diretto attraverso il vetro e il sole riflesso dal pavimento del locale (con la stessa regola split-flux). Il valore di una cella è la media sulle ore di luce diurna.

La **trasmittanza luminosa visibile** di un materiale è il valore proprio del suo vetro: in **Materiali**, imposta **Trasmittanza luminosa (VLT)** dai dati del produttore. In assenza di questo valore, Lapin lo ricava dall'aspetto del materiale (vetro trasparente: 0,70).
