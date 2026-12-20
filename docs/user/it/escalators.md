---
title: Scale mobili e tappeti mobili
order: 44
summary: Scale mobili e tappeti mobili tra due piani o su una lunghezza data, da sei stili con dimensioni indicative secondo EN 115-1, con travatura reticolare, fossa, gradini o palette, balaustre e corrimano, fori nei solai, simboli in pianta con freccia di direzione, un abaco e IFC.
---

## Inserimento

**Architettura → Scala mobile** (<kbd>EK</kbd>) richiede due clic in pianta: l'estremità inferiore della scala mobile, poi il verso in cui sale. Sale dal piano della pianta al piano superiore; la sua lunghezza deriva dal dislivello e dall'inclinazione, qualunque sia la distanza tra i due clic. Un tappeto mobile orizzontale è lungo quanto la distanza tra i due clic.

Mentre lo strumento è attivo, la barra della riga di comando e il pannello delle proprietà mostrano **lo stile** che posa:

| Stile | Larghezza | Inclinazione | Uso |
|---|---|---|---|
| Scala mobile 1000, 30° | gradini da 1000 mm | 30° | due persone per gradino: negozi, stazioni, aeroporti |
| Scala mobile 800, 30° | gradini da 800 mm | 30° | uffici, negozi più piccoli |
| Scala mobile 600, 30° | gradini da 600 mm | 30° | dove rimane poco spazio |
| Scala mobile 1000, 35° | gradini da 1000 mm | 35° | più ripida e più corta, fino a un dislivello di 6 m |
| Tappeto mobile 1000, orizzontale | palette da 1000 mm | 0° | aeroporti e lunghi corridoi |
| Tappeto inclinato 1000, 12° | palette da 1000 mm | 12° | carrelli tra due piani |

Tutte le dimensioni sono **indicative**: fanno fede i dati del costruttore e la norma EN 115-1.

## Le sue parti

Una scala mobile è costruita a partire dall'estremità inferiore: una piastra di sbarco (1 m), i gradini piani (0,4 m ciascuno, due per impostazione predefinita), il raccordo curvo verso la rampa inclinata, la rampa stessa (il dislivello diviso per la tangente dell'inclinazione), e lo stesso in sommità. Sotto i gradini corre la travatura reticolare, con l'estremità inferiore in una fossa sotto il pavimento; ai lati dei gradini le zoccolature e i battiscopa, poi le balaustre (in vetro o metallo) con i rispettivi corrimano. Un tappeto mobile ha palette prive di gradini.

![Una scala mobile in 3D, che sale al primo piano attraverso il suo foro](shots/escalator-3d.webp)

I solai si forano da soli: il solaio inferiore per la fossa, il solaio superiore dove lascerebbe ai gradini meno di 2,30 m di altezza libera. Quando la sposti, la ruoti, la copi o la modifichi, i fori la seguono; un solaio disegnato dopo si apre con **Fori nei solai** nelle sue proprietà (oppure **Architettura → Aperture del vano**).

## Nei disegni

![Una scala mobile nella pianta del piano inferiore: i gradini fino al taglio, la linea di interruzione, il resto sopra, la freccia](shots/escalator-plan.webp)

La pianta del piano inferiore disegna i gradini fino al piano di taglio, una linea di interruzione, il resto in proiezione dall'alto e la freccia nel verso di marcia (con un cerchietto alla coda). La pianta del piano superiore disegna la parte visibile attraverso il foro nel solaio, fino allo sbarco superiore, con la propria freccia. Sezioni e prospetti disegnano l'intero corpo: la travatura, i gradini, le balaustre e i corrimano.

![La stessa scala mobile nella pianta del piano superiore](shots/escalator-plan-upper.webp)

## Proprietà, abaco e IFC

![Le proprietà di una scala mobile: stile, piani, profilo e dimensioni](shots/escalator-properties.webp)

Selezionala per cambiarne lo stile, il piano inferiore e il piano a cui sale (oppure **Nessuno: dislivello proprio**, inserendo il dislivello nei relativi campi). Il profilo longitudinale è disegnato sopra le dimensioni: dislivello, lunghezza e larghezza complessive, inclinazione, larghezza di gradino o paletta, capacità in persone all'ora (tabella EN 115-1, indicativa) e numero di gradini sulla rampa inclinata. Sotto sono riportati i requisiti della EN 115-1: 35° solo fino a un dislivello di 6 m e 0,5 m/s, tre gradini piani oltre 0,5 m/s o un dislivello di 6 m, al massimo 0,75 m/s, un tappeto inclinato oltre 6° al massimo a 0,5 m/s.

Seguono i suoi campi: inclinazione, larghezza di gradino o paletta, gradini piani a ciascuno sbarco, senso di marcia (salita o discesa), balaustra, altezza del corrimano, altezza della travatura, profondità della fossa, dislivello proprio, lunghezza di un tappeto orizzontale e velocità. Trascina la maniglia all'estremità inferiore per spostarla e la maniglia lungo l'asse per ruotarla.

**Architettura → Abaco delle scale mobili** elenca ogni scala mobile e tappeto mobile con tipo, larghezza, inclinazione, dislivello, lunghezza, velocità, capacità e piani.

Ciascuna ha un tipo ricavato da genere, larghezza e inclinazione (Scala mobile 1000, 30°), condiviso dagli elementi uguali, così una voce di prezzo applicata al tipo li prezza tutti. In IFC è un **IfcTransportElement** con tipo predefinito **ESCALATOR** o **MOVINGWALKWAY**, di un **IfcTransportElementType**, con **Pset_TransportElementCommon**; i fori nei solai sono IfcOpeningElements delle solette. Lapin rilegge il proprio file come una scala mobile nativa.
