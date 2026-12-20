---
title: Corpi di taglio
order: 88
summary: Un corpo di taglio è un corpo negativo che fora, scanala o intaglia le altre parti del suo assemblaggio, come una porta taglia il proprio muro. Un ripiano regolabile inserito in un mobile fora i propri fori per reggipiani, e questi seguono le dimensioni del mobile.
---

## Cos’è un corpo di taglio

Un **corpo di taglio** è un corpo che sottrae materiale. Taglia le altre parti del **suo assemblaggio**, cioè il gruppo in cui si trova (anche l’istanza di un componente è un gruppo). Taglia solo le parti che raggiunge e mai nulla fuori dal suo gruppo. Una porta taglia allo stesso modo la propria apertura nel muro.

- Una parte può avere **corpi di taglio**: fori per reggipiani, una scanalatura per uno schienale, un intaglio, un foro per la tazza di una cerniera.
- Un intero solido Studio o una parte posizionata può diventare un corpo di taglio, dalle sue Proprietà.
- Il taglio viene ricalcolato ogni volta che cambia qualcosa. Sposta il mobile, cambiane l’altezza o lo spessore dei pannelli, oppure elimina il corpo di taglio, e i pannelli lo seguono. I pannelli mantengono la propria identità (i loro GlobalId).
- Un corpo di taglio è disegnato come un **fantasma**: i suoi spigoli arancioni, senza facce, visibili attraverso i pannelli che taglia in ogni qualità di visualizzazione. **Vista → Corpi di taglio** nasconde i fantasmi in 3D e li mostra di nuovo; quando sono nascosti continuano a tagliare e nulla viene eliminato. Non viene contato nelle quantità, nelle interferenze o nel peso del modello, e non viene esportato come elemento.

## Le parti per mobili di Lapin

La Libreria contiene tre parti e un kit, pronti all’uso. Le loro misure sono indicative (il sistema 32 mm: fori di diametro 5 mm e profondità 12 mm, a 37 mm dai bordi anteriore e posteriore, distanziati di 32 mm). Modificale con le tue.

| Parte | Cos’è |
|---|---|
| **Cassa mobile** | Due fianchi, un fondo e un cielo tra di essi, uno schienale inserito tra i fianchi. Larghezza, profondità, altezza, spessore pannelli e spessore schienale sono parametri. |
| **Fori per reggipiani** | Un corpo di taglio: due file di fori lungo l’altezza di ciascun fianco della cassa in cui è inserito, dalla quota del primo foro fino all’ultimo foro sotto il cielo, secondo il passo dei fori. |
| **Ripiano regolabile** | Un ripiano su quattro perni tra i fianchi, con i suoi fori per reggipiani: le file complete a passo 32 mm, oppure solo i suoi quattro. |
| **Mobile con ripiano regolabile** | Un kit: la cassa, posizionata con un ripiano regolabile già inserito. |

I fori per reggipiani e il ripiano regolabile **seguono la cassa**: larghezza, profondità, altezza e spessore dei pannelli sono quelli della cassa, quindi i fori si trovano sempre nei fianchi, qualunque sia la dimensione del mobile.

## Un mobile con ripiano regolabile, passo dopo passo

1. Apri la scheda **Libreria** del browser di progetto, scegli **Dalle librerie** e digita `shelf` nella casella di ricerca (oppure scegli la fonte **Lapin**).

   ![Le parti per mobili di Lapin nella Libreria](shots/cutter-library.webp)

2. Premi il pulsante spillo (**Posiziona**) su **Mobile con ripiano regolabile**. Lapin aggiunge la cassa e il ripiano al progetto e ti mette in mano la cassa. **R** la ruota di un quarto di giro e **M** la specchia.
3. Fai clic in pianta (oppure sul terreno in 3D) dove va l’angolo anteriore sinistro del mobile. La cassa viene posizionata con il ripiano già inserito, in un solo passaggio. Premi una volta **Ctrl+Z** per togliere entrambi.
4. Guardalo in 3D. I fori per reggipiani salgono lungo l’interno di entrambi i fianchi, e il ripiano poggia sul foro più vicino alla sua altezza. I fori sono praticati solo nei fianchi, mai nel fondo, nel cielo o nello schienale.

   ![Il mobile con il ripiano regolabile: i fori per reggipiani praticati in entrambi i fianchi](shots/cutter-cabinet.webp)

   Da vicino, ciascun foro è tagliato nel fianco, con intorno il fantasma arancione del corpo di taglio:

   ![I fori nel fianco destro, da vicino](shots/cutter-holes.webp)

   ![I fori nel fianco sinistro, da vicino](shots/cutter-holes-left.webp)

5. Seleziona la cassa e cambiane **Altezza** (H) o **Spessore pannello** (T) nelle Proprietà. Le file di fori si allungano o si accorciano con l’altezza e si spostano con le facce interne dei fianchi. Il ripiano si restringe man mano che i fianchi diventano più spessi.

   ![Lo stesso mobile più alto, con pannelli più spessi: i fori hanno seguito](shots/cutter-cabinet-taller.webp)

6. Seleziona il ripiano (fai doppio clic sul mobile per aprire il suo gruppo, poi fai clic sul ripiano). Le sue Proprietà mostrano **Altezza ripiano**. Con le file complete il ripiano scatta al foro più vicino, di 32 mm in 32 mm. Disattiva **File complete (sistema 32 mm)** per forare soltanto i quattro fori sotto il ripiano.

   ![Le Proprietà del ripiano: la sezione Corpo di taglio, cosa taglia e cosa segue](shots/cutter-properties.webp)

## Inserire un ripiano o fori per reggipiani in un mobile

Un inserto è una parte con un corpo di taglio, oppure una parte che segue una cassa. Entra in un mobile nello stesso modo in cui una porta entra in un muro:

1. Nella Libreria, premi **Posiziona** su **Ripiano regolabile** (oppure **Fori per reggipiani**).
2. Fai clic **all’interno** del contorno del mobile in pianta. Il ripiano prende la posizione, la rotazione e le dimensioni del mobile, si unisce al suo gruppo e pratica i propri fori. Un clic fuori da qualsiasi mobile lo posiziona da solo, e Lapin te lo segnala.

Aggiungi quanti ripiani vuoi: ciascuno pratica i propri fori. Per spostare in un altro mobile un ripiano già posizionato, usa **Inserisci in** nelle sue Proprietà.

## La sezione Corpo di taglio nelle Proprietà

Ogni solido Studio e ogni parte posizionata ha una sezione **Corpo di taglio**:

- **Rendilo corpo di taglio** / **Taglia il suo assieme**: l’intero oggetto diventa un corpo di taglio, oppure smette di esserlo. Una parte i cui corpi sono corpi di taglio mostra *I corpi di taglio della parte tagliano il suo assemblaggio*.
- **Assemblaggio**: il gruppo in cui taglia, e quante parti contiene il gruppo.
- **Taglia**: cosa taglia ora. **Tagliato da**: su una parte tagliata, i suoi corpi di taglio, ciascuno con un pulsante per selezionarlo.
- **Solo**: le parti dell’assemblaggio che può tagliare. Senza nulla spuntato, taglia tutto ciò che raggiunge.
- **Corpi chiamati**: una parola che i corpi che taglia devono avere nel proprio nome, nel nome della parte, nel nome del materiale o nella classe. I fori per reggipiani di Lapin tagliano solo i corpi chiamati *side*.
- **Segue**: i valori che un inserto prende dalla propria cassa.
- **Inserisci in**: le casse in cui questo inserto può entrare.

## I tuoi corpi di taglio

Nell’**Editor dei componenti**, qualsiasi corpo può essere un corpo di taglio. Scegli **Operazione: Corpo di taglio (taglia l’assemblaggio)** quando lo estrudi, lo fai ruotare, lo sviluppi con sweep o loft. Il browser lo contrassegna *Corpo di taglio*, e il volume proprio della parte non lo conta. I passi funzionano su di esso come su qualsiasi corpo. I fori per reggipiani di Lapin sono un singolo cerchio estruso come corpo di taglio, poi ripetuto in serie lungo il fianco, sull’altro fianco e sulla fila posteriore.

Per far sì che un inserto segua la propria cassa, apri il menu **⋯** di un parametro e attiva **Segue l’assemblaggio**. Dai al parametro la stessa chiave del parametro della cassa (W, D, H, T). Quando la parte posizionata si trova in un gruppo, prende quel valore dalla prima parte posizionata del gruppo che non segue nulla a sua volta. Un valore che digiti sulla parte posizionata prevale comunque.

Funzionano anche i normali solidi Studio. Disegna un cilindro, raggruppalo con i pannelli che deve forare e spunta **Rendilo corpo di taglio**.

## In IFC

Ogni parte tagliata da un corpo di taglio viene scritta intera. Ogni taglio diventa un **IfcOpeningElement** che fora la parte (IfcRelVoidsElement), come un muro è forato dall’apertura della sua porta. Il suo GlobalId resta lo stesso a ogni esportazione. Il corpo di taglio stesso non viene scritto. Un ripiano con fori per reggipiani viene scritto solo come propria tavola.

## Limiti

- Solo i solidi Studio e le parti posizionate vengono tagliati: muri, solai e i mobili di Interni no.
- I gruppi non si annidano, quindi un inserto entra nel gruppo della cassa invece di mantenere un gruppo proprio.
- Spostare la cassa da sola, dentro il suo gruppo, lascia i ripiani dov’erano. Sposta l’intero gruppo.
- Il fantasma di una parte che ha un corpo proprio (i fori del ripiano) non può essere nascosto ancora da solo: Vista → Corpi di taglio nasconde i fantasmi di tutti i corpi di taglio insieme.
