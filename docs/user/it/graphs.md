---
title: Grafi visivi
order: 128
summary: Collega nodi in una ricetta — numeri, elenchi, punti e i comandi stessi degli strumenti — osserva l'anteprima fantasma di ciò che creerebbe e fissalo nel modello in un solo passo di annullamento.
---

<!-- video twisted-tower -->

## Che cos'è un grafo

Un **grafo** è una ricetta disegnata con riquadri e fili. Ogni riquadro è un **nodo**: un numero, un intervallo di numeri, un punto, una somma oppure uno degli strumenti stessi (Muro, Solaio, Pilastro… ogni comando della tua edizione). I fili portano ciò che produce un nodo dentro un altro. Lapin calcola il grafo mentre lo modifichi e mostra ciò che creerebbe come **fantasma** nelle piante e nella vista 3D; nulla viene creato finché non premi **Crea** (Bake), e allora tutto avviene in un solo passo di annullamento.

I grafi non richiedono programmazione né Python: li valuta il motore di Lapin, nell'app desktop come in Lapin nel browser. Restano salvati con il progetto.

## Il pannello Grafi

Apri **Vista → Grafi**, oppure il pulsante **Grafi** nella barra degli strumenti rapidi sul bordo sinistro della finestra (dopo i nove strumenti numerati; **Ripristina strumenti rapidi** lo riporta se hai personalizzato la barra). Il pannello si apre accanto alla vista: trascina la linea tra i due per spartire la larghezza. Sul desktop, trascina la scheda **Grafi** fuori dalla finestra (o premi il pulsante finestra accanto alle schede) per dare al pannello una finestra tutta sua, flottante o su un secondo schermo; il fantasma continua a comparire nella finestra principale.

![Un grafo che crea una fila di muri: il pannello accanto alla pianta, i muri come fantasma](shots/graphs-panel.webp)

- **In alto**: i grafi del progetto, **Nuovo grafo**, il nome del grafo (scrivi per rinominarlo), **Elimina grafo**, l'occhio che mostra o nasconde il fantasma e **Crea**.
- **L'area di lavoro**: fai doppio clic su un punto vuoto per aggiungere un nodo: digita poche lettere (`wall`, `range`, `point`) e premi **Invio**. Trascina da un'uscita (lato destro di un nodo) a un ingresso (lato sinistro) per collegarli. Trascina un nodo dal titolo; Maiusc-clic per selezionarne altri, oppure trascina un riquadro attorno ad essi; **Canc** li rimuove. La rotella esegue lo zoom, il pulsante centrale (oppure **Spazio** e trascinamento) sposta l'area di lavoro. Il grafo si adatta all'area quando si apre e mentre il pannello viene ridimensionato, finché non esegui uno zoom o uno spostamento manuale; il pulsante **Adatta** nell'angolo dell'area (oppure **F**, o **Home**) lo riadatta. I numeri si scrivono con il punto decimale, come li mostrano i nodi; viene letta anche una virgola decimale digitata.
- **L'ispettore**, a destra: gli ingressi del nodo selezionato che non hanno un filo (scrivi un valore), ciò che restituisce e, in caso di errore, il motivo.

Ogni modifica è un solo passo di annullamento: **Ctrl+Z** annulla un nodo aggiunto, spostato o collegato come annulla un muro.

## Porte ed elenchi

Le porte sono colorate in base a ciò che trasportano: numeri blu, testi ambra, punti verdi, elementi viola, elenchi grigi. Un filo tra tipi incompatibili viene rifiutato, spiegando il perché.

Non esistono alberi di dati. Un **elenco** collegato a un ingresso che accetta un singolo valore esegue il nodo una volta per ciascun elemento: una **Serie** di tre numeri nella X di un **Punto** dà tre punti, e tre punti nell'Inizio di un **Muro** danno tre muri. Più elenchi procedono affiancati; un elenco più corto ripete l'ultimo elemento. Un filo che trasporta un elenco è disegnato più spesso, con sopra il numero di elementi. Alcuni ingressi accettano invece l'intero elenco (**Conta**, **Somma**, **Elemento della lista**, **Polilinea**). L'ingresso a elenco di uno strumento (gli elementi su cui lavora **Plinti sotto i pilastri**, i punti di un solaio) riceve l'intero elenco in una sola esecuzione; un elenco di elenchi lo esegue una volta per ogni elenco, e lo stesso fa un elenco di polilinee collegato ai punti di un solaio: un solaio per ciascun contorno.

Il nodo di uno strumento accetta gli stessi ingressi del suo comando: un **Muro** ha i punti **Inizio** e **Fine**, un'altezza, un piano, un tipo. Le sue uscite sono **Elementi creati** e **Risultato** (ciò che ha risposto il comando).

## Nodi per gli elenchi

Oltre a **Intervallo**, **Serie**, **Conta**, **Elemento della lista**, **Inverti**, **Appiattisci**, **Somma**, **Minimo e massimo** e **Filtra**, il gruppo **Liste** contiene:

- **Lista**: un elenco scritto da te, con gli elementi separati da punto e virgola o ciascuno su una riga propria: `3; 4,5; 6`. Vanno bene sia la virgola sia il punto decimale. **Tipo** **Auto** restituisce numeri quando ogni elemento è un numero, altrimenti testi; **Numeri** segnala quale elemento non lo è; **Testi** mantiene tutto come testo.
- **Unisci liste**: gli elenchi collegati ad A, B, C e D uno dopo l'altro. Un singolo valore conta come un elenco di uno, quindi raccoglie anche pochi valori in un elenco; un ingresso lasciato vuoto viene ignorato.
- **Ordina**: numeri per grandezza, testi in ordine alfabetico, con eventuali numeri al loro interno ordinati per valore (W2 prima di W10, maiuscole o no). Collega un altro elenco a **Per** per ordinare secondo i suoi valori, posizione per posizione: i muri di una classe secondo la loro altezza (**Proprietà** `height` collegato a Per). **Decrescente** inverte l'ordine. Valori uguali mantengono l'ordine iniziale; un elemento vuoto va in fondo. **Ordine** indica dov'era ciascun elemento, partendo da 0.
- **Parte di una lista**: **Conta** elementi a partire da **Inizio** (da 0). Un inizio negativo conta dalla fine; senza conteggio prende tutto fino alla fine. I primi tre: inizio 0, conteggio 3; gli ultimi tre: inizio -3.
- **Unici**: ciascun valore una sola volta, nell'ordine in cui è stato incontrato per primo, e **Quante volte** indica quante volte era presente. Numeri distanti un miliardesimo o meno sono considerati uguali, e così i punti; i testi sono confrontati così come scritti (contano le maiuscole), e il numero 1 non è il testo „1”.
- **Ognuno con ognuno**: ogni coppia formata da un elemento di A e uno di B. Le uscite A e B sono lunghe quanto le coppie (gli elementi di A ciascuno ripetuto, quelli di B ripetuti a ciclo), così il nodo successivo, alimentato da entrambe, viene eseguito una volta per ogni coppia: un **Lista** di valori X e uno di valori Y collegati a Ogni con ogni, poi a un **Punto**, generano un punto a ogni incrocio. Al massimo 10.000 coppie.

## Nodi geometrici

Il gruppo **Geometria** crea punti e forme semplici: **Punto**, **Coordinate del punto**, **Sposta punto**, **Distanza**, **Dividi linea**, **Griglia di punti**, **Punti su un cerchio**, **Linea**, **Polilinea**, **Rettangolo** e **Angoli**, oltre a questi che trasformano punti e polilinee:

- **Ruota**: punti o polilinee ruotati attorno alla verticale passante per **Centro** dell'**Angolo** in gradi, in senso antiorario (senza centro: l'origine). Un elenco di angoli e un contorno danno un contorno ruotato per ogni angolo; un elenco di contorni e un elenco di angoli ruotano ciascun contorno del proprio angolo.
- **Scala**: punti o polilinee ingranditi o rimpiccioliti rispetto a **Centro** secondo il **Fattore** (2 raddoppia, 0,5 dimezza; senza centro: l'origine). Un **Fattore Z**, quando indicato, scala le quote separatamente dalla pianta.
- **Centro**: il centro del riquadro attorno ai punti o alle polilinee forniti, tutti insieme: il centro di un rettangolo, il punto attorno a cui ruotarlo o scalarlo.
- **Punti su un cerchio** ha un **Angolo iniziale** in gradi: dove si trova il primo punto, contato in senso antiorario da X (0, il predefinito, lo mette lungo X).

## Una torre ritorta

Il classico: solai da una serie, ciascuno ruotato un po' più di quello sottostante, rastremati se vuoi, con cursori per numero di piani, altezza di piano, torsione e larghezza.


1. Cinque nodi di ingresso: **Numero intero** „Piani” (12), **Numero** „Altezza piano” (3,2, metri), **Numero** „Torsione totale” (90, gradi), **Numero** „Larghezza” (24, metri), **Numero** „Rastremazione” (0,7: dimensione dell'ultimo piano, mentre il primo vale 1).
2. **Serie** „Livelli”: Inizio ← Altezza piano, Passo ← Altezza piano, Conteggio ← una **Formula** `a - 1` di Piani. Poi il nodo dello strumento **Nuovo piano**: Quota ← Livelli, Altezza ← Altezza piano. Crea un piano a ogni quota sopra il piano terra. Un nuovo progetto ha già il proprio piano a quota 0, che regge il primo solaio: un nodo **Piani**, un **Confronta** (le sue quote `=` 0) e un **Filtra** lo estraggono, e **Unisci liste** lo antepone ai nuovi piani.
3. **Rettangolo**: Larghezza e Profondità ← Larghezza. **Centro** ← il Contorno del rettangolo: il punto attorno a cui ruotano i solai.
4. Le rotazioni: una **Formula** `a / max(b - 1, 1)`, a ← Torsione totale, b ← Piani (l'ultimo piano compie l'intera torsione); una **Serie** „Rotazioni”: Inizio 0, Passo ← Formula, Conteggio ← Piani.
5. Le dimensioni: una **Formula** `(a - 1) / max(b - 1, 1)`, a ← Rastremazione, b ← Piani; una **Serie** „Dimensioni”: Inizio 1, Passo ← Formula, Conteggio ← Piani.
6. **Scala**: Punti o polilinea ← il Contorno del rettangolo, Centro ← Centro, Fattore ← Dimensioni. Poi **Ruota**: Punti o polilinea ← Scala, Centro ← Centro, Angolo ← Rotazioni: un contorno per piano, ciascuno ruotato e scalato.
7. Il nodo dello strumento **Solaio**: Punti ← Ruota, Piano ← i piani uniti. Un solaio su ciascun piano, il primo sul piano terra.
8. Pilastri, se vuoi: una **Scala** con Fattore 0,85 dei contorni ruotati attorno al Centro, i Punti dei suoi **Angoli** nel Punto di un **Pilastro**, Piano ← i piani uniti, Rotazione ← Rotazioni.

Trasformalo in uno strumento (**Mostra in I miei strumenti**), assegna ai cinque ingressi un minimo e un massimo, e i cursori della tavolozza ruotano e rastremano la torre mentre li trascini; **Crea** realizza piani, solai e pilastri in un solo passo di annullamento. Trenta piani con i relativi pilastri si mostrano in anteprima in circa un terzo di secondo.

## Esempi

**Nuovo da un esempio…**, accanto a **Nuovo grafo** (e sul pannello vuoto), elenca i grafi inclusi in Lapin, ciascuno con una riga su ciò che crea. Scegline uno e una copia viene salvata nel progetto, con un nome non ancora usato, aprendosi nell'area di lavoro già adattata: modificalo, premi **Crea** oppure apri la sua tavolozza. La copia è tua; l'esempio in sé non cambia mai, e il progetto appartiene all'host come ogni grafo.

- **Torre ritorta**: quello sopra, pronto: piani, altezza, torsione, larghezza e rastremazione come cursori; crea i piani, un solaio su ciascuno e quattro pilastri su ogni solaio, con il primo solaio sul piano terra del progetto.
- **Pilastri su una griglia**: una **Griglia di punti** in un **Pilastro**; quanti pilastri per lato e il loro passo come cursori.
- **Muri attorno a un rettangolo**: gli **Angoli** di un **Rettangolo** in Inizio e Fine di un **Muro**; larghezza e profondità come cursori.

## Leggere il modello

Il gruppo **Modello** legge gli elementi che scegli (**Elementi scelti** e **Usa la selezione**, oppure **Elementi di una classe**) come riferimenti. Ciascun nodo accetta un elemento o un elenco di elementi; un elemento del tipo sbagliato fallisce sul proprio elemento spiegando il perché, mentre gli altri vengono letti. Il modello viene letto così com'è ora: sposta un muro e anche l'anteprima di ciò che il grafo crea da esso si sposta. Le curve arrivano come punti secondo la stessa regola di ogni curva in Lapin (nessuna corda si discosta più di un millimetro).

- **Asse**: l'asse di un muro (anche curvo), una trave, una fondazione continua o un parapetto, oppure ogni asse di una griglia, come polilinea, con **Inizio** e **Fine**. Quello di un muro è alla base, quello di una trave in sommità.
- **Contorno**: il contorno chiuso di un solaio, un locale, un tetto o una zona del sito (una piantumazione), alla sua quota, e i suoi **Angoli**.
- **Posizione**: dove poggia un pilastro, un plinto, un arredo, una porta o una finestra, e la sua **Rotazione** in gradi. Una porta o una finestra sta sull'asse del proprio muro, al davanzale.
- **Riquadro di delimitazione**: il parallelepipedo attorno al corpo di un qualsiasi elemento così come Lapin lo costruisce: gli spigoli inferiore e superiore, il centro, le dimensioni lungo X e Y e l'altezza.
- **Geometria del disegno**: una linea, polilinea, rettangolo, arco o cerchio disegnato con gli strumenti di disegno, oppure le linee di un DXF importato, nel modello: alla quota della propria vista (quella di una pianta alla quota del suo piano), archi e cerchi come punti. Restituisce la **Linea**, i suoi **Punti**, **Inizio**, **Fine** e il **Centro** di un arco o di un cerchio. Seleziona le forme in pianta, premi **Usa la selezione** su un nodo Elementi scelti e collegalo: una polilinea disegnata in **Angoli**, poi gli estremi iniziali e finali dei segmenti in un **Muro**, crea un muro lungo ciascun lato; una linea disegnata in **Dividi linea**, poi in un **Pilastro**, crea pilastri ai punti di divisione.

## Un grafo come strumento

Un grafo può diventare uno strumento autonomo: i suoi ingressi diventano i campi di una piccola **tavolozza** che lo calcola e lo fissa nel modello senza aprire l'area di lavoro, nell'app desktop come in Lapin nel browser.

![La fila di muri come strumento: la sua tavolozza, con numero e altezza dei muri, i muri creati e il fantasma in pianta](shots/graphs-palette.webp)

- **Trasformalo in strumento**: fai clic su un punto vuoto dell'area di lavoro e nell'ispettore, sotto **Il grafo come strumento**, spunta **Mostra in I miei strumenti**. Il suo pulsante va in **I miei strumenti**, nel gruppo **Grafi** a meno che non ne indichi un altro, con il nome che gli dai (altrimenti quello del grafo), un'icona (`wall`, `grid`, `star`… o una lettera) e un suggerimento. Anche il pulsante della tavolozza sopra l'area di lavoro apre la tavolozza.
- **I campi** sono i nodi di ingresso del grafo: **Numero** (con la sua unità, metri o gradi; con un **Minimo** e un **Massimo** ottiene un cursore), **Numero intero**, **Testo**, **Sì o no**, **Scelta**, **Elementi scelti** (con **Usa la selezione**), **Piano** (quello della vista, a meno che non ne venga scelto uno) e **Un tipo** (un tipo di muro, un tipo di solaio… per il Tipo di uno strumento). Seleziona un nodo di ingresso e imposta, sotto **Nella palette**, se vi compare, l'etichetta, l'**Ordine** (quelli senza ordine seguono dall'alto in basso come sull'area di lavoro) e minimo, massimo e passo di un numero.
- **Che cosa restituisce**: ogni nodo **Mostra valore** mostra il proprio valore nella tavolozza, sotto i campi; spunta **Mostra i suoi valori nella palette** su qualsiasi altro nodo (un **Conta** dei muri creati, una **Somma** di lunghezze) per mostrarlo a sua volta. Un elenco mostra i primi elementi e quanti sono in tutto, un elenco di elenchi come una piccola tabella.
- **Usarlo**: modifica un campo e il fantasma lo segue subito, senza toccare il modello. Rilascialo (rilascia il cursore, premi **Invio**, spunta una casella, scegli un'opzione) e il valore viene scritto nel grafo: un solo passo di annullamento, e lo mostra anche l'area di lavoro. **Crea** realizza ciò che mostra il fantasma, in un solo passo di annullamento.

- **Valori della palette**, sotto **Il grafo come strumento**, stabilisce di chi siano i valori:
  - **Condivisi** (predefinito): ciò che rilasci nella tavolozza viene scritto nel grafo, come sopra. I valori appartengono al grafo, conservati con il progetto: un collega che lo apre ottiene lo stesso strumento, gli stessi campi e gli ultimi valori usati.
  - **Propri di ogni utente**: i valori del grafo sono soltanto i predefiniti. Ciò che modifichi nella tavolozza resta sul tuo computer, per questo progetto e questo grafo, e non viene mai scritto nel grafo; un collega vede i valori del grafo oppure i propri. Un puntino accanto a un campo segnala un tuo valore diverso da quello del grafo. Il fantasma e **Crea** usano i tuoi valori, e Crea realizza soltanto gli elementi: il grafo resta com'era e il passo di annullamento resta comunque "Crea grafo". **Ripristina i valori del grafo** dimentica i tuoi; **Salva come valori del grafo** li scrive nel grafo per tutti, in un solo passo di annullamento. Un tuo valore non più compatibile (nodo di ingresso eliminato o cambiato, scelta non più offerta, numero fuori da minimo e massimo, piano o tipo scomparso) cede il passo a quello del grafo.

In una sessione condivisa gli ospiti non hanno la tavolozza, così come non hanno il grafo.

## Gruppi

Seleziona alcuni nodi e premi **G** (oppure il pulsante di raggruppamento nell'angolo dell'area di lavoro) per comprimerli in un unico nodo: un **gruppo**. I suoi ingressi sono i fili che entravano nei nodi dall'esterno, le sue uscite quelli che ne uscivano; il grafo viene calcolato allo stesso modo. Seleziona il gruppo e premi **Separa il gruppo** nell'ispettore per riavere i suoi nodi, dove si trova il gruppo. I nodi di ingresso dentro un gruppo restano comunque campi della tavolozza.

## Errori

Un nodo che fallisce diventa rosso e ne spiega il motivo nell'ispettore (e al passaggio del cursore): un muro di lunghezza nulla, una divisione per zero. I nodi successivi indicano quale ingresso non ha ricevuto nulla; il resto del grafo continua a essere calcolato. Quando solo alcuni elementi di un elenco falliscono, il nodo diventa ambra e indica quanti.

## Messaggi

Sotto l'area di lavoro, una striscia chiamata Messaggi elenca ciò che ha rilevato l'ultima valutazione: ogni nodo che ha dato errore o avviso, con nome e motivo; i nodi rimasti senza nulla su cui lavorare perché un ingresso precedente è fallito; i limiti raggiunti dal grafo; e una riga con quanti comandi ha eseguito e quanto tempo ha impiegato. Aprila con la sua freccia, filtra per Errori, Avvisi o Tutti, copia le righe come testo semplice oppure svuotale. Fai clic su una riga per selezionarne il nodo e portarlo al centro dell'area di lavoro. Ogni valutazione sostituisce le righe della precedente, così la modifica non inonda mai l'elenco; Crea aggiunge la propria riga, con quanti elementi ha creato in un solo passo di annullamento o il motivo di un eventuale rifiuto. Richiusa, la striscia è una riga con l'ultimo messaggio e il numero di errori. La sua altezza e il fatto che sia aperta o chiusa vengono ricordati. Gli ospiti non hanno il pannello Grafi, quindi per loro non cambia nulla.

## Crea

**Crea** realizza ciò che mostra il fantasma, in un solo passo di annullamento chiamato **Genera grafo**. Se uno qualsiasi dei nodi degli strumenti fallisce, nulla viene creato e Lapin indica quale nodo ha fallito. Una volta fissato nel modello, il fantasma viene nascosto (l'occhio lo mostra di nuovo).

![La fila di muri creata: tre muri, un solo passo di annullamento](shots/graphs-baked.webp)
 Premi Crea di nuovo dopo una modifica e il grafo crea nuovi elementi; quelli creati prima restano come sono (è previsto un grafo che mantenga aggiornati i propri elementi).

## Buono a sapersi

- Un grafo non esegue codice e non può leggere né scrivere file: gli strumenti che importano, esportano o aprono progetti non sono offerti come nodi.
- Un grafo viene valutato per al massimo 5 secondi ed esegue al massimo 2.000 comandi alla volta; un elenco contiene al massimo 10.000 elementi.
- In una sessione condivisa i grafi appartengono all'host, come gli script: un ospite non può aprirli, vederne l'anteprima, fissarli, rinominarli o eliminarli; il suo pannello Grafi lo spiega.
