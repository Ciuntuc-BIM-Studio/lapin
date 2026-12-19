---
title: Famiglie
order: 86
summary: Le famiglie ora sono parti — oggetti tuoi con parametri, un tavolo, un mobiletto, una panchina — gestite in Studio → Parti…, posizionate come qualsiasi elemento ed esportate con la classe IFC che scegli.
---

## Le famiglie ora sono parti

Quella che prima era una **famiglia** ora è una **parte**. Un progetto salvato con famiglie le apre come parti con gli stessi nomi, valori e id, e gli oggetti posizionati da esse restano dov'erano. Ogni vertice definito da una formula dei parametri diventa uno schizzo proprio della parte, con le relative dimensioni come vincoli, così la parte si modifica sul posto nell'**Editor dei componenti**: seleziona un suo oggetto e premi **Tab** (vedi la pagina [Parti](studio-parts.md)). I vecchi file **`.lapinfamily`** vengono ancora letti ed entrano come parti.

Una parte è un oggetto che definisci una volta e posizioni tutte le volte che ti serve. Ha **parametri** (una larghezza, un'altezza, un sì/no per un ripiano) e **corpi**, ciascuno uno schizzo chiuso estruso a una profondità, e può anche contenere **elementi** come muri o arredi (vedi Parti). Ogni oggetto posizionato conserva i propri valori e segue la parte quando la modifichi. Una parte appartiene al progetto; per usarla in altri progetti, salvala in una libreria (sotto).

## Studio → Parti…

**Studio → Parti…** apre il [catalogo di inserimento](interface.md#the-place-catalogue) sulle parti, per posizionarne una; il pulsante **Componenti…** apre il gestore: le parti del progetto, ciascuna con il numero di oggetti che la usano.

![La finestra Parti: le parti del progetto e, per quella scelta, nome, classe e pulsanti](shots/parts-dialog.webp)

- **Nuova** avvia un parallelepipedo con i parametri W, H e D, pronto da modificare.
- **Nome**: scrivi un nuovo nome e premi Invio. **Classe IFC** indica come viene esportato l'oggetto: Building element proxy (predefinito), Furnishing element, Column, Beam, Member, Plate, Slab, Wall, Flow terminal e altri. Il resto della definizione resta invariato.
- **Apri nell’editor dei componenti** chiude la finestra, passa al 3D e apre la parte nell'Editor delle parti, dove si modificano schizzi, corpi, passi, parametri ed elementi. Quando la parte non ha ancora alcun oggetto, viene modificata su un oggetto temporaneo che sparisce alla chiusura dell'editor; nulla resta nel modello.
- **Posiziona sulla pianta**, **Esporta…**, **Salva su questo computer** ed **Elimina** si trovano sotto; l'eliminazione è impedita finché nel progetto esistono oggetti della parte.
- **Importa…** legge un file `.lapinpart` o un vecchio `.lapinfamily` tramite l'anteprima di importazione.

Parametri, corpi e relative formule non si modificano più in una tabella qui: sono il browser e i Parametri dell'Editor delle parti (vedi Parti). Una cella è ancora un numero o una formula dei parametri, come `W - 0.04`, `H / 2` o `2 * T`, e la condizione **Creato quando** di un corpo continua a disattivarlo (`HasShelf`, o un confronto come `W > 1.2`).

## Posizionare oggetti

**Studio → Parte** posiziona un oggetto: scegli la parte nella barra, fai clic sulla pianta. **R** lo ruota di un quarto di giro, **M** lo specchia, e i pulsanti sulla barra fanno lo stesso. Un'anteprima fantasma dell'oggetto, disegnata a linee, segue il cursore sulla pianta, ruotata e specchiata come indicato nella barra e larga quanto stabilito dai valori nella barra. La barra contiene anche un campo per ciascun parametro: scrivi un valore per il prossimo oggetto oppure lascialo vuoto per usare quello proprio della parte. **Modifica…** apre la parte nel gestore. **Posiziona sulla pianta** nel gestore avvia lo stesso strumento.

![Il fantasma del tavolo al cursore, ruotato di un quarto di giro](shots/part-place-ghost.webp)

![La barra dello strumento Parte: la parte, rotazione, specchiatura e valori](shots/part-place-bar.webp)

Un oggetto si sposta, si ruota, si specchia, si copia e si elimina come qualsiasi elemento. È salvato sul piano in cui lo hai posizionato. I vecchi nomi degli strumenti (**Famiglia**, **Famiglie…**) funzionano ancora nelle scorciatoie, negli strumenti rapidi e nelle interfacce salvate.

## Proprietà di un oggetto

Seleziona un oggetto per vederne la sezione **Parte** nelle proprietà. Mostra la parte e la sua classe IFC, e **Componenti…** apre il gestore su di essa; il pulsante **Editor dei componenti** sotto (oppure **Tab**) apre l'editor. Sotto, la sezione **Parametri** elenca soltanto i parametri che la parte **pubblica**: un parametro di istanza è un campo per questo oggetto (un campo vuoto usa il valore della parte; scrivi un valore per dare a questo oggetto il proprio, svuotalo per tornare indietro), un parametro di tipo è di sola lettura, uno derivato mostra la propria formula. Con più oggetti di una stessa parte selezionati, un valore viene impostato su tutti. Una parte con taglie ha lì un selettore **Taglia**, e anche nella barra durante il posizionamento. Vedi [Parti](studio-parts.md) per configurare i parametri. Sotto ancora, **Rotazione**, **Altezza sopra il piano** e **Specchiato** sono i campi propri dell'oggetto.

![Le proprietà di un oggetto: larghezza propria, ripiano disattivato, valori della parte in grigio](shots/part-properties.webp)

![Gli oggetti tavolo in 3D, all'interno della casa](shots/part-3d.webp)

Una parte non può essere eliminata finché nel progetto restano suoi oggetti: elimina prima gli oggetti.

## Crea parte da schizzo

Disegna contorni chiusi in pianta, sezione o prospetto con gli strumenti di Disegno (polilinee chiuse, rettangoli e cerchi), selezionali e scegli **Crea componente da schizzo…**, nel gruppo **Parte** della scheda Disegno o con clic destro. La finestra chiede **nome**, **profondità** e **classe IFC**. I contorni in pianta giacciono orizzontali, mentre quelli in sezione o prospetto stanno verticali. Con **Larghezza, altezza e profondità come parametri** attivo, la parte ottiene i parametri `W`, `H` e `D`, e gli spigoli destro e superiore del contorno seguono `W` e `H`, così può allungarsi. Il disegno 2D originale resta dov'era. La nuova parte è selezionata nel gestore; **Apri nell’editor dei componenti** apre il suo schizzo, ricavato dal tuo contorno e vincolato.

![Crea parte da schizzo: nome, profondità e classe IFC](shots/part-from-sketch.webp)

![La nuova parte in modalità modifica: il suo schizzo è proprio della parte](shots/part-from-sketch-tree.webp)

## File e librerie

Una parte viene esportata come file **`.lapinpart`** (**Esporta…**) e riletta con **Importa…**; viene letto anche un file `.lapinfamily` creato da una versione precedente. **Salva su questo computer** conserva una copia che la **Libreria** propone in ogni progetto (**Salva nella libreria** nell'Editor delle parti fa lo stesso). Nell'app desktop, **Cartelle dell’azienda** nella finestra elenca le parti presenti nelle cartelle del tuo studio; un clic ne aggiunge una al progetto, e **Salva nella cartella dell’azienda…** scrive la parte scelta in una cartella scrivibile. Vedi *Cartelle dello studio nelle finestre di libreria* nella pagina Interfaccia.
