---
title: Vincoli di schizzo
order: 88
summary: Tieni insieme le forme di uno schizzo con vincoli (orizzontale, tangente, uguale, fisso…) e quote, vedi quanto è ancora libero e lascia che una quota modificata sposti il solido costruito da esso.
---

## Cosa sono i vincoli

Uno schizzo è l’insieme delle forme disegnate su una vista: una pianta, una sezione, un prospetto o un piano di riferimento. Un **vincolo** è una regola su quelle forme che resta valida mentre modifichi: *questo lato è orizzontale*, *questi due sono uguali*, *questo punto giace su quel cerchio*. Una **quota** è un vincolo con un numero: *questo lato è 4 m*. Lo schizzo viene risolto dal motore ogni volta che qualcosa cambia, così ciò che le regole legano insieme si muove insieme, e un solido, uno sweep o una parte costruiti dallo schizzo lo seguono.

I vincoli appartengono allo schizzo e sono salvati con il progetto. Non vengono scritti in IFC; lo sono le forme, così come risolte.

## Gli strumenti dei vincoli

**Studio → Vincoli**, e lo stesso gruppo nella scheda **Disegno**, ha uno strumento per ciascun tipo, in due elenchi: **Geometrici** ▾ e **Dimensioni** ▾; le loro lettere (CNC, CNH…) li avviano come prima. Ciascuno chiede nella vista ciò di cui ha bisogno: fai clic su un punto, uno spigolo, un cerchio o un arco. La parte sotto il cursore si illumina e viene nominata (*vertice*, *inizio*, *fine*, *centro*, *spigolo*, *curva*), e si aggancia come durante il disegno. Completate le selezioni, il vincolo viene creato e lo strumento resta attivo per il successivo; **Esc** lo termina.

![Uno strumento illumina lo spigolo sotto il cursore e lo nomina](shots/sketch-constraints-pick.webp)

![Il gruppo Vincoli della scheda Studio](shots/sketch-constraints-ribbon.webp)

| Strumento | Selezioni | Risultato |
|---|---|---|
| Coincidente | due punti | un solo punto |
| Punto su oggetto | un punto, poi una linea, cerchio o arco | il punto resta su di esso |
| Orizzontale, Verticale | una linea, o due punti | a livello, a piombo |
| Parallelo, Perpendicolare | due linee | |
| Tangente | una linea e un arco, due archi o due estremità (un lato ad arco di una polilinea conta come arco qui e per Uguale, Punto su oggetto, Raggio e Diametro) | tangenti, senza intersecarsi |
| Uguale | due linee, o due cerchi o archi | stessa lunghezza o raggio |
| Simmetrico | due punti, poi una linea o un punto | specchiati rispetto a esso |
| Punto medio | un punto, poi una linea | al suo centro |
| Fisso | un punto, una linea, un cerchio o un’intera polilinea | tenuto dov’è |

Se la seconda selezione può essere interpretata in più modi (due forme si incontrano in un angolo), il clic indica la parte adatta della prima forma; fai di nuovo clic sull’altra per prenderla. Una selezione che non può formare il vincolo viene rifiutata nella riga di comando indicando cosa accetta.

Funziona anche digitare un comando: `CNHORIZONTAL`, `CNFIX`, `CDIM`… compaiono nel suggerimento di ciascuno strumento.

Il gruppo contiene anche **Rendi guidante**, **Rendi guidata**, **EQ** e **Registra vincoli** (sotto). Funzionano allo stesso modo sui disegni di una pianta, di una sezione, di un prospetto o di un piano di riferimento, su uno schizzo su una faccia in 3D e nello schizzo di una parte:

| Dove | Vincoli | Quote guida | Formule | EQ | Fisso |
|---|---|---|---|---|---|
| Disegni di una pianta, sezione, prospetto o piano di riferimento | conservati | sì | numeri | conservato (Uguale sulla catena) | sì |
| Uno schizzo su una faccia in 3D | conservati | sì | numeri | conservato | sì |
| Lo schizzo di una parte | conservati nella parte | sì | i parametri della parte (`=W/2`) | conservato | sì |
| Contorni, scale e profili di muro | aiutano durante il disegno, scartati a Termina | sì | no | sì | sì |

![Il gruppo Vincoli nella scheda Disegno](shots/sketch-constraints-draft-ribbon.webp)

## Una quota di Disegno che guida

Una quota disegnata con gli strumenti di Disegno (`DIMLINEAR`, `DIMALIGNED`) le cui due estremità poggiano su punti disegnati (gli estremi di una linea, gli angoli di una polilinea) può diventare una quota dello schizzo: selezionala e premi **Rendi guidante** (anche nel menu contestuale, oppure digita `DRIVING` e selezionala). Diventa la quota guida dello schizzo con il valore che misura, disegnata dove si trovava (quelle orizzontali e verticali restano orizzontali e verticali); fai doppio clic sul suo valore per cambiarlo, e la forma segue. Una quota su un muro o un altro elemento resta dell’elemento.

Seleziona una quota dello schizzo e premi **Rendi guidata** (oppure **D**, o il badge **D** accanto ad essa): una che proviene da una quota di Disegno torna quella quota, misurando lo stesso oggetto di prima; qualsiasi altra diventa un riferimento, mostrato tra parentesi. **D** su una guidata la rende di nuovo guida a ciò che misura. Ciascuna è un solo passo di annullamento.

![Una quota di Disegno resa guida, impostata a 3 m](shots/sketch-constraints-driving.webp)

## EQ in uno schizzo

**EQ** su una catena di quote di Disegno il cui ogni punto poggia su punti disegnati (il clic destro **EQ: spazia in modo uguale**, il pulsante **EQ** o `EQ` con la catena selezionata) distanzia equamente i suoi punti, mantenendone ferme le estremità, e li mantiene così: lo schizzo riceve un vincolo Uguale su ogni tre punti consecutivi, misurato lungo la catena, e ogni modifica successiva conserva la spaziatura. **EQ: mostra i valori** li toglie. Su una catena appoggiata su muri o altri elementi, EQ li spazia una volta sola, come prima. Senza nessuna catena selezionata, **EQ** è lo strumento Uguale: due linee, o due cerchi o archi, mantenuti della stessa lunghezza o raggio.

## Quote

**Quota** è quello intelligente: ciò che selezioni dice cosa misura. Due punti, o un punto e una linea: la distanza. Una linea: la sua lunghezza (premi **Invio**), oppure una seconda linea per l’angolo tra di esse. Un cerchio o un arco: il suo raggio. Poi digita il valore:

- un numero, con la sua unità se preferisci (`4 m`, `250 mm`, `45°`);
- `=formula`, nei parametri della parte la cui ricetta usa lo schizzo (`=W / 2`);
- `Nome = valore` (`Slot = 400`), nello schizzo di una parte nell’Editor delle parti: la parte riceve un parametro con quel nome e quel valore, e la quota vi è collegata, in un solo passo di annullamento. Se la parte ha già un parametro con quel nome, prende quel valore;
- **Invio** per mantenere la misura che la forma ha ora;
- `Driven`, per un **riferimento**: misura e non guida.

Le parole chiave dopo una selezione cambiano il tipo: `X` e `Y` per la distanza orizzontale o verticale, `D` per il diametro. **Distanza orizzontale**, **Distanza verticale**, **Raggio**, **Diametro** e **Angolo** sono lo stesso strumento ciascuno per un solo tipo.

Una quota è disegnata come una quota di disegno, con il suo valore. Una quota **guidata** è tra parentesi e tratteggiata. La quota di una formula mostra il suo valore, e la sua formula quando la punti. Gli angoli hanno segno, in senso antiorario, in gradi.

## Glifi, selezione e modifica

Ogni altro vincolo ha un piccolo glifo vicino a ciò che tiene: **H**, **V**, **∥**, **⊥**, un lucchetto per fisso, e disegni per coincidente, punto su oggetto, tangente e simmetrico. I glifi vicini si dispongono a ventaglio così nessuno ne nasconde un altro.

- Fai clic su un glifo o su una quota per selezionarlo (Shift aggiunge); **Canc** rimuove la selezione, come un solo passo di annullamento.
- Fai **doppio clic** su una quota per modificarne il valore sul posto, nel campo che si apre: un numero o `=formula`. Una quota guidata diventa guida quando le dai un valore, a meno che ciò non ipervincoli lo schizzo.
- **Trascina** una quota dal suo valore o dalla sua linea per posizionarla: segue il cursore e resta dove rilasci, come un solo passo di annullamento. Una quota che non hai posizionato sta fuori dalle sue forme, dal lato opposto ad esse. Una posizionata conserva il proprio posto rispetto a ciò che misura e si sposta, ruota e si specchia con le sue forme.
- Una quota che hai posizionato può tornare indietro: selezionala e premi **A**, oppure fai clic sul piccolo pulsante **A** accanto al suo valore (*Posizione automatica*); torna fuori dalle sue forme, come un solo passo di annullamento.
- L’occhio sul badge in basso nasconde i vincoli in questa vista e li mostra di nuovo. Viene ricordato per la vista.

![Una quota modificata sul posto](shots/sketch-constraints-edit.webp)

## Quanto è libero lo schizzo

Un badge in fondo alla vista indica ciò che il risolutore ha trovato, finché la vista ha vincoli o è attivo uno strumento dei vincoli:

- **N gradi di libertà**: lo schizzo può ancora muoversi o cambiare in N modi. Le sue forme che possono ancora muoversi sono blu, e i loro punti liberi hanno un puntino blu.
- **Completamente vincolato**: nulla si muove. Le forme sono disegnate a inchiostro.
- **Vincoli in conflitto**: due regole non possono valere entrambe. Le forme e i glifi coinvolti sono rossi, e l’ultimo vincolo provato è stato rifiutato con un messaggio che li nomina.
- **Vincoli ridondanti**: una regola che un’altra rende già vera; il suo glifo è ambra. Non crea danni e può essere eliminato.

![Lo schizzo dopo Orizzontale e Verticale: restano quattro gradi di libertà e le sue forme libere sono blu](shots/sketch-constraints-free.webp)

![Il badge](shots/sketch-constraints-chip.webp)

![Completamente vincolato: i glifi, le due quote e il badge](shots/sketch-constraints-fixed.webp)

Nel browser dell’Editor delle parti (**Studio → Parti → Editor delle parti**), ogni schizzo mostra il proprio numero di vincoli e le stesse parole.

## Una quota guida il solido

Cambia una quota e lo schizzo segue, e con esso tutto ciò che ne è costruito: qui la larghezza passa da 4 m a 6 m, e il blocco estruso con essa.

![Lo stesso schizzo, largo 6 m](shots/sketch-constraints-wide.webp)

![Il solido costruito da esso](shots/sketch-constraints-3d.webp)

## Trascinamento

Trascina un punto di una forma vincolata con la sua maniglia: il resto dello schizzo segue le regole mentre ti muovi, mostrato mentre trascini, e il risultato è un solo passo di annullamento al rilascio. Se le regole non lasciano andare quel punto lì (un punto fisso, una quota che verrebbe violata), il trascinamento si mostra in rosso con il motivo e viene rifiutato. Le altre modifiche (sposta, taglia, estendi, offset, raccorda) vengono risolte allo stesso modo. Una regola che non può seguire una modifica (la sua forma è stata tagliata via) viene rimossa con un avviso che dice quale e perché; non viene mai tenuta sbagliata.

**Trascinamento libero**: tieni premuto **Alt** mentre trascini un punto e il trascinamento viene eseguito anche dove le regole lo rifiuterebbero. Le regole d’intralcio vengono lasciate cadere (l’anteprima le nomina: *Trascinamento libero rilascia: distanza, fisso*) e un avviso dice quali; le altre restano valide, così il resto dello schizzo conserva la sua forma. Un solo **Annulla** riporta il punto e le regole.

## Vincoli durante il disegno

In uno schizzo (una vista le cui forme costruiscono un solido Studio, una vista che ha già vincoli, lo schizzo di una parte o quando disegni con un ruolo come *profilo*), ciò che l’inferenza trova mentre fai clic viene conservato come vincoli, attivo per impostazione predefinita. Nel disegno normale (una pianta, una sezione o un prospetto che non è ancora uno schizzo) è disattivato per impostazione predefinita, così un disegno CAD non si riempie di vincoli: attiva **Registra vincoli** (nel gruppo Vincoli, oppure l’interruttore **CNSTR** della riga di comando) per conservarli anche lì. L’interruttore è letto per la vista su cui disegni: quello di uno schizzo e quello del disegno normale sono separati. Cosa viene conservato:

- uno snap a **estremità** o **centro** rende il punto coincidente con esso; uno snap a **punto medio** lo rende il punto medio di quello spigolo; **su spigolo**, **quadrante** e **intersezione** mettono il punto sull’oggetto; **perpendicolare** lo mette sullo spigolo e rende il lato perpendicolare ad esso;
- un lato disegnato lungo la linea **orto** o una linea **polare** è orizzontale o verticale;
- una linea disegnata vicino a un’altra linea disegnata, in una direzione entro pochi gradi da essa, vi si aggancia e mostra un suggerimento **Parallelo**: i due lati vengono resi paralleli. Una linea iniziata su un arco o su un cerchio e disegnata lungo la sua tangente, o terminata dove ne sfiorerebbe appena uno, mostra un suggerimento **Tangente** e viene resa tangente ad esso (estremo con estremo quando inizia a un’estremità dell’arco). Nessuno dei due è proposto con orto attivo;
- una lunghezza o un angolo digitati diventano una quota guida; un raggio digitato un raggio; un rettangolo digitato come `@width,height` mantiene entrambe le misure come distanze guida;
- **Arco → Tangente** (oppure Invio al primo prompt) prosegue dall’estremità dell’ultima linea o arco che hai disegnato: si sceglie solo il punto finale, viene mostrata la tangente lungo cui esce e il giunto viene reso coincidente e tangente estremo con estremo;
- una regola che il risolutore rifiuta mentre disegni viene omessa dal disegno, non il disegno stesso, e un avviso dice quale e perché (*2 vincoli omessi: orizzontale — …*);
- un rettangolo è fatto di due lati orizzontali e due verticali, e una linea iniziata dove è finita la precedente vi si unisce.

Tieni premuto **Ctrl** (⌘ su Mac) su un clic per posare quel punto senza vincoli. L’interruttore **CNSTR** nella riga di comando (Registra vincoli) lo disattiva e lo riattiva per il luogo in cui disegni. La forma e i suoi vincoli sono un solo passo: un **Annulla** li toglie entrambi. Un vincolo che andrebbe in conflitto con lo schizzo viene omesso; la forma viene disegnata comunque.

![Una linea disegnata dall’angolo lungo la linea orto](shots/sketch-constraints-drawing.webp)

## Dove andare dopo

La pagina Parti spiega come uno schizzo diventa una parte con parametri, usati dalle formule nelle quote.
