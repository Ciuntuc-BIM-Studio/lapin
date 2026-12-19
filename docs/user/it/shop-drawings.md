---
title: Disegni di officina
order: 105
summary: Crea la tavola dedicata di un elemento in una sola finestra: le sue viste disegnate dai suoi stessi assi, con le quote d’ingombro e i suoi dati, sempre dal vivo.
---

<!-- video shop-drawings -->

## Che cos’è un disegno di officina

Un disegno di officina è il disegno di **un solo elemento**: un’asta in acciaio, una parte di Studio, una piastra. Ha una propria tavola con il cartiglio, le viste che hai spuntato, disegnate a partire dagli **assi propri** dell’elemento (X lungo il pezzo, Y trasversale, Z verso l’alto) e non da quelli del progetto, le quote d’ingombro dell’elemento e una tabella dei suoi dati (nome, materiale, profilo, peso e simili) sopra il cartiglio.

Ogni vista è presa in quell’**unico sistema di riferimento**, così la vista frontale, dall’alto, laterale e assonometrica concordano sempre, comunque l’elemento sia orientato nell’edificio. Gli assi di un mobile sono quelli con cui è stato posato: X lungo di esso, il suo **fronte** la faccia vista dalla vista frontale, Z verso l’alto. Un elemento privo di assi propri (uno importato) sta diritto in verticale, a meno che non sia davvero inclinato, come un puntone. Per disegnarlo invece come lo vede la pianta, scegli **Assi → UCS del progetto**.

Il disegno è sempre **dal vivo**. Le viste sono viste del modello come qualsiasi altra, quindi quando modifichi l’elemento la tavola si aggiorna con esso; nulla è una copia.

## Creare un disegno

Seleziona **un solo** elemento, poi fai clic destro su di esso e scegli **Crea disegno…**, oppure fai clic su **Disegno costruttivo** nella scheda **Annota**. Se non c’è nulla di selezionato, o più di un elemento, Lapin ti chiede di selezionarne uno solo.

![La finestra Crea disegno: la parte con una casella su ogni faccia, le sezioni, le scelte e la tavola dal vivo](shots/shop-drawing-dialog.webp)

A sinistra c’è l’elemento stesso, disegnato dal motore in assonometria con i suoi assi: **X** rosso, **Y** verde, **Z** blu. Ciascuna delle sue sei facce ha una casella di spunta: **Fronte**, **Retro**, **Alto**, **Basso**, **Sinistra** e **Destra**. Spunta una faccia per mettere la vista di quella faccia sulla tavola. La casella **Isometrica** aggiunge la vista assonometrica.

Sotto di essa, le **Sezioni** sono tagli paralleli alle facce. Ogni asse ha un pulsante **Aggiungi**, e ogni sezione aggiunta ha un cursore lungo quell’asse, da un’estremità all’altra della parte, con la sua posizione in millimetri dall’origine della parte. Aggiungine quante ne servono; la croce in fondo a una riga ne rimuove una.

A destra scegli come è fatta la tavola:

- **Regola**: l’insieme di viste, quote e sezioni da cui parte il tipo dell’elemento. La regola del suo tipo viene per prima; un’altra regola compila di nuovo le caselle.
- **Scala**: **Auto**, oppure da 1:1 a 1:100.
- **Carta**: **Auto**, oppure da A4 ad A0. Con **Auto** Lapin sceglie il formato più piccolo in cui entrano le viste.
- **Proiezione**: **ISO E (primo diedro)** è il metodo europeo: la vista dall’alto è disegnata **sotto** la vista frontale, la vista da sinistra alla sua destra. **Terzo diedro** mette ogni vista dal lato da cui è guardata. La proiezione del progetto è la scelta iniziale.
- **Quote**: **Totale** mette lunghezza, larghezza e altezza della parte sulle viste; **Nessuna** le omette.
- **Assi**: **Gli assi propri dell'elemento** (il modo abituale per una parte) oppure **L'UCS del progetto**: X lungo l’asse X dell’UCS in pianta, Z verso l’alto, il parallelepipedo attorno all’elemento in quegli assi. Senza UCS impostato, si usano gli assi stessi della pianta.
- **Preferisci**: quando non è possibile mantenere entrambi, se vince il formato carta o la scala che hai scelto.

L’**anteprima** sotto le scelte è la tavola reale, impaginata dal motore ogni volta che cambi qualcosa. Sotto di essa leggi il formato carta e la scala adottati. Se le viste non entrano, un avviso lo segnala: scegli una carta più grande o una scala più piccola.

Le scelte partono dalla regola, quindi il più delle volte puoi fare clic subito su **Crea**.

## La tavola

**Crea** realizza il disegno in un solo passo e apre la sua tavola.

![La tavola della parte: tre viste, le quote d’ingombro e la tabella dei dati sopra il cartiglio](shots/shop-drawing-sheet.webp)

Le viste sono viste ordinarie su una tavola ordinaria: spostale, cambiane la scala, modifica il cartiglio. Le viste **mostrano soltanto il loro elemento**: il resto del modello non viene disegnato dietro.

### Ruotare una vista

Una vista della parte (non l’assonometria) può essere ruotata sul foglio, per esempio per disporre in verticale un’asta lunga. Apri la vista e fai clic sulla freccia di rotazione nella sua barra, oppure fai clic destro sulla vista sulla tavola e scegli **Ruota la vista di 90° in senso antiorario**, **Ruota la vista di 90° in senso orario**, **Ruota la vista di 180°** o **Ruota la vista di un angolo…**; **Vista non ruotata** la rimette a posto. Con la vista aperta, anche il comando **PLAN** chiede l’angolo. La vista ruota sullo schermo, sulla tavola, nel PDF e nel DXF, con le sue quote insieme a essa, e la tavola viene reimpaginata attorno. La rotazione viene mantenuta quando aggiorni il disegno.

### Simboli di sezione

Le sezioni create da un disegno vengono segnate soltanto nelle viste proprie del disegno, mai sulle piante del progetto. Per mostrarne una altrove, selezionala e imposta **Simbolo mostrato in** su **tutte** nelle sue proprietà.

## Aste in acciaio: fori, intagli e tagli d’estremità

Un’asta in acciaio (un’asta, o una trave o un pilastro in acciaio) è disegnata con la regola **Asta in acciaio**: la sua vista frontale e dall’alto, un’assonometria e le sue **lavorazioni** quotate. Una piastra in acciaio è disegnata con la regola **Piastra in acciaio**: la sua faccia e il suo bordo.

- I **fori** visti di faccia sono quotati in file: una catena dall’estremità dell’asta attraverso il primo e l’ultimo foro di ciascuna fila fino all’altra estremità, una fila a passo costante scritta **4×80 = 320**; sopra di essa le **ordinate** di ogni foro dall’inizio dell’asta; a sinistra dove si trovano le file di fori trasversalmente all’asta; accanto a ciascuna fila numero e diametro (**5× Ø22**).
- Un **intaglio** (un’estremità scantonata) riceve lunghezza e profondità, e **Sezioni agli intagli** aggiunge una sezione al centro di ciascuno.
- Un’estremità **non tagliata a squadra** mostra il proprio angolo nella vista che la vede: attorno al lato dalla vista frontale, attorno alla verticale dall’alto.

Scegli **Quote → Lavorazioni (fori, intagli)** per qualsiasi elemento; il semplice **Totale** dà solo la lunghezza e l’altezza. I fori di una piastra e quelli di una parte Studio vengono ricavati dal suo corpo.

I fori si eseguono in serie con il comando `steel.addHoles` (progressiva, numero, passo, diametro, attraverso l’anima o un’ala), da Python o dall’assistente; i fori di un file SDNF entrano con le rispettive aste.

Le quote vengono ricalcolate ogni volta che la vista viene disegnata, quindi seguono l’asta: fora altrove, allungala, e la tavola si aggiorna di conseguenza. Una catena che sposti resta dove l’hai messa quando l’asta cambia (`drawing.moveDimension`).

## Marche: parti identiche

Le parti identiche condividono una **marca** (P12, C3, PL4…) e un disegno indica quante ce ne sono. Due parti sono identiche quando hanno la stessa forma nei propri assi, entro mezzo millimetro, lo stesso materiale e la stessa finitura, in qualunque modo giacciano nell’edificio: una copia ruotata o spostata, oppure un’asta disegnata dall’altra estremità, è la stessa parte. Un’**immagine specchiata** no: riceve una marca propria.

**Annota → Numera parti** numera le parti in acciaio del progetto e ogni parte che ha un disegno di officina; **Crea disegno…** numera da sé la propria parte. Il numero della tavola è la marca, il suo nome è il tipo e la marca della parte, e la tabella dei dati mostra la marca e la **quantità**. Etichette, abachi e filtri le leggono come campi `{mark}` e `{qty}`.

Le marche non cambiano una volta assegnate, come gli ID delle parti:

- un nuovo tipo di parte prende il numero successivo del proprio prefisso (prima le parti più grandi);
- una parte che modifichi mantiene la sua marca quando era l’unica ad averla; quando la marca ha altre parti, quella modificata prende una nuova marca e le altre conservano la propria;
- una volta che la tavola di una parte è uscita in un’emissione, la sua marca è **congelata**: una parte modificata prende una nuova marca;
- una marca le cui parti siano state tutte eliminate resta libera finché non rinumeri (il comando `marks.renumber`, che può eseguire solo l’host di una sessione condivisa).

Un progetto in acciaio numerato per la prima volta conserva le marche mostrate dal suo abaco delle aste in acciaio (C1, R1, P1…), salvo quando una marca conteneva immagini specchiate: la seconda prende un nuovo numero.

Quale lato di una parte sia il suo fronte viene determinato dalla parte stessa; per ruotarlo per tutte le parti della sua marca usa `marks.setFrame` (un quarto di giro attorno alla sua altezza, o capovolto). È conservato sulla marca, mai sulla parte, così una parte proveniente da un file IFC non viene mai modificata.

## Rifarlo di nuovo

Apri **Crea disegno…** sullo stesso elemento e il pulsante indica **Aggiorna**. L’aggiornamento mantiene la tavola e le sue viste, e le tue modifiche su di esse (una vista rinominata, una linea o una nota disegnata su una vista, elementi nascosti al suo interno); le viste vengono reimpaginate sulla tavola. Un solo **Annulla** rimuove l’intero disegno: la tavola, le sue viste e il disegno stesso.

> I disegni di assemblaggi con la loro distinta parti, e tutte le parti del progetto in una volta, arriveranno in una versione successiva.
