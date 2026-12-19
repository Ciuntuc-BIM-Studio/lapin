---
title: Controsoffitti
order: 41
summary: Appendi un controsoffitto in un locale, scegli una griglia a pannelli o una lastra continua in cartongesso, posiziona plafoniere e diffusori d’aria nelle sue celle e calcolali.
---

Un controsoffitto è appeso sotto il solaio sovrastante, a un’altezza che imposti tu. Si disegna su un contorno oppure su un locale, e il suo **tipo** stabilisce come è costruito: pannelli posati su una griglia a vista oppure una lastra continua di cartongesso. Plafoniere e diffusori d’aria si inseriscono nelle celle della griglia, e le quantità li contano.

## Disegnare un controsoffitto

Gli strumenti sono in **Interni → Controsoffitto**:

- **Controsoffitto** (<kbd>CG</kbd>) disegna un controsoffitto su un contorno: fai clic sui suoi vertici, poi di nuovo sul primo, oppure premi <kbd>Enter</kbd>.
- **Controsoffitto in un locale** riempie il locale su cui fai clic, seguendone il contorno tra le facce dei muri com’è ora: una linea di separazione dei locali lo delimita come un muro, quindi un controsoffitto posato in uno di due locali divisi da una linea copre solo quel locale. Lì deve esserci un locale ([Locali](rooms.md)); se non c’è, Lapin lo segnala.

Mentre uno dei due strumenti è attivo, il pannello Proprietà mostra **Nuovo elemento** con il tipo di controsoffitto da posare, da scegliere prima del clic. Il controsoffitto va sul livello attivo e si appende come lo posiziona il suo tipo: per impostazione predefinita subito sotto il solaio sovrastante (sotto di esso dell’**Profondità del plenum** del tipo), oppure a 2700 mm sopra il livello se non c’è alcun solaio sopra. Seleziona il controsoffitto e le sue proprietà mostrano **Tipo di controsoffitto** e **Altezza** sopra il livello; entrambi si modificano lì, e le maniglie sui vertici ridisegnano il contorno.

**Misurato da.** Un controsoffitto posizionato in un locale può essere misurato dal pavimento finito del locale anziché dal livello: **il pavimento finito del locale** nelle sue proprietà. La sua altezza è allora sopra il pavimento del locale, come l’**Altezza** delle pareti di una finitura del locale, quindi in un locale sollevato dal suo **Offset di base** entrambi leggono dallo stesso pavimento.

Un locale può assumere il proprio controsoffitto come soffitto (altezza netta sotto controsoffitto, volume, finitura delle pareti fino al controsoffitto): imposta **Soffitto** del locale su **il controsoffitto** ([Locali](rooms.md#a-rooms-properties)).


**Spostare o ruotare la griglia.** La griglia parte, per impostazione predefinita, a mezza cella dal centro del contorno, così i pannelli tagliati ai bordi risultano uguali su entrambi i lati. Per posarla altrove senza toccare il contorno, seleziona il controsoffitto: in pianta c’è una maniglia sull’origine della griglia (un angolo delle sue celle) e un’altra a una cella lungo la griglia. Trascina la prima e la griglia si sposta con essa; trascina la seconda attorno alla prima e la griglia ruota attorno a essa. Le sue proprietà contengono gli stessi dati come numeri, **Origine della griglia X**, **Origine della griglia Y** e **Rotazione della griglia** (in gradi, in aggiunta alla rotazione del tipo); **Centra la griglia** riporta l’origine dov’era per impostazione predefinita e **Griglia come la ruota il tipo** annulla la sua rotazione propria. Ogni modifica è un passo di annullamento, e plafoniere e diffusori d’aria restano nelle rispettive celle.

![La griglia di un controsoffitto spostata tramite la maniglia della sua origine, con il contorno invariato](shots/ceiling-grid-origin.webp)

Una volta disegnato, un controsoffitto non segue nulla: se sposti un muro, sposta anche gli angoli del controsoffitto.

## Tipi di controsoffitto

**Interni → Tipi di controsoffitto** (o **Tipi di controsoffitto…** nelle proprietà di un controsoffitto) elenca i tipi del progetto sulla sinistra, indicando quanti controsoffitti usano ciascuno. Scegline uno per modificarlo, oppure parti da **Nuovo controsoffitto a griglia** o **Nuovo controsoffitto in cartongesso**. **Salva tipo** modifica contemporaneamente tutti i controsoffitti di quel tipo; **Posiziona con questo** fa sì che gli strumenti posino quello da ora in poi. Un progetto riceve il suo primo tipo, un controsoffitto a griglia, quando disegni il primo controsoffitto.

![La finestra Tipi di controsoffitto: pannello, griglia e pendini di un controsoffitto a griglia](shots/ceilings-types.webp)

Il **Sistema** sceglie cosa viene costruito:

- **Pannelli su griglia a vista.** Predefinito, **Controsoffitto a griglia 600×600**: pannelli in appoggio su una griglia di profili a T.
  - **Larghezza pannello** e **Lunghezza pannello** (600 × 600), **Spessore** (15 mm), **Materiale** e **Colore** del pannello.
  - **Griglia**: **Larghezza vista** (24 mm) e **Altezza** (38 mm) dei profili a T, una **Rotazione (°)** dell’intera griglia, **Materiale griglia** e **Colore griglia**. I profili a T corrono in entrambe le direzioni lungo ogni linea di cella, con un profilato a L lungo il perimetro del controsoffitto.
  - **Pendini fino alla struttura**, al **Passo pendini** (1200 mm): tiranti dai profili a T fino alla sommità del piano.
- **Cartongesso, continuo.** Predefinito, **Controsoffitto in cartongesso**, è un’unica lastra con il contorno del controsoffitto, spessa 12,5 mm, senza griglia e senza pendini. Larghezza e lunghezza del modulo definiscono comunque le celle usate dagli apparecchi.
  - Il suo **Spessore** arriva fino a 1000 mm (prima si fermava a 100 mm), così una lastra spessa o un isolante spesso stanno in un unico controsoffitto.
  - **Strati** gli dà una stratigrafia anziché un’unica lastra: per esempio, isolante sopra la lastra. Gli strati sono elencati dall’alto verso il basso, con l’ultimo che è l’intradosso del controsoffitto, ciascuno con **Materiale**, **Spessore**, **Nucleo** (lo strato portante del controsoffitto, la lastra per impostazione predefinita) e **Categoria**; **Strato** ne aggiunge uno in cima, le frecce spostano uno strato e il cestino ne toglie uno. Il **Totale** è lo spessore del controsoffitto, fino a 1000 mm. Ogni strato è un proprio corpo in 3D, tagliato e tratteggiato dal suo materiale nelle sezioni, e misurato separatamente (area e volume) negli abachi e nelle quantità; l’IFC porta l’insieme di strati del tipo e l’uso di ciascun controsoffitto. Togli la spunta a **Strati** per tornare a una singola lastra.

**Posizionato** imposta dove si appende un nuovo controsoffitto del tipo quando lo posizioni: **Sotto il solaio sopra**, con l’estradosso sotto l’intradosso del solaio di un’**Profondità del plenum** (0: subito sotto di esso), altrimenti ad **Altezza senza solaio sopra** (2700) sopra il livello; oppure **Sopra il pavimento finito**, alla sua **Altezza sopra il pavimento finito**, misurata dal pavimento del locale in cui è posizionato. Una volta posizionato, il controsoffitto mantiene la sua altezza: modificala nelle sue proprietà.

**Nelle celle** sceglie i colori delle plafoniere e dei diffusori d’aria.

La griglia è centrata sul controsoffitto, così i pannelli tagliati ai bordi escono uguali su entrambi i lati. Ruota la griglia con la sua **Rotazione (°)** e le celle ruotano attorno al centro del controsoffitto.

## Plafoniere e diffusori d’aria

**Plafoniera** e **Diffusore d’aria**, accanto agli strumenti del controsoffitto, ne inseriscono uno nella cella su cui fai clic. Un apparecchio occupa un’intera cella: il pannello lì cede il posto, una plafoniera la riempie e un diffusore è una piastra con il suo raccordo quadro. Una cella tagliata dal bordo del controsoffitto non accetta apparecchi (Lapin lo segnala). Fare clic con l’altro strumento su una cella che ha già un apparecchio lo sostituisce.

Per riempire un controsoffitto in un colpo solo, selezionalo e, sotto **Disposizione** nelle sue proprietà, imposta **Ogni** *n* **celle** e premi **Plafoniere** o **Diffusori d’aria**. Ciascuno mette un apparecchio del suo tipo ogni *n* celle intere, in entrambe le direzioni, e sostituisce quelli dello stesso tipo posati prima. Le plafoniere partono a una cella dall’angolo e i diffusori dall’angolo, così con lo stesso *n* cadono in celle diverse. **Svuota** toglie tutti gli apparecchi.

Il pannello Proprietà conta le plafoniere e i diffusori d’aria.

![Proprietà di un controsoffitto: tipo, altezza e apparecchi](shots/ceiling-properties.webp)

![Controsoffitti a griglia con plafoniere e diffusori d’aria, in 3D](shots/ceilings-3d.webp)

Visti dal basso in 3D, un controsoffitto a griglia 600 × 1200 con una plafoniera e un diffusore ogni tre celle, e un controsoffitto in cartongesso con plafoniere nel locale accanto:

![Un controsoffitto a griglia di pannelli visto dal basso, con plafoniere e diffusori](shots/ceilings-grid-3d.webp)

## Nelle piante

In pianta, un controsoffitto viene disegnato come il contorno di ciò che sta sopra il piano di taglio, come gli altri elementi in proiezione dall’alto, se lo stile della vista mostra gli elementi sopra il taglio (**Vista → Impostazioni vista**). Per vedere i controsoffitti dal basso, imposta **Visto da** della pianta su **sotto (pianta dei controsoffitti)** in **Vista → Impostazioni vista**: una pianta riflessa dei controsoffitti. Vedi [Viste](views.md).

**Selezionare un controsoffitto in pianta.** In una pianta dei controsoffitti, un clic in qualsiasi punto all’interno del contorno del controsoffitto seleziona il controsoffitto, non soltanto il suo bordo: ciò che è tagliato o disegnato sopra di esso (un muro, un pilastro, il simbolo di una plafoniera) viene preso per primo, mentre l’area di un locale o il solaio sottostante viene dopo il controsoffitto. In una pianta dei pavimenti l’area del controsoffitto è l’ultima cosa che un clic prende, quindi un clic in un locale seleziona il locale; per prendere lì il controsoffitto, premi <kbd>Tab</kbd> con il puntatore sopra di esso (illumina l’elemento successivo sotto il puntatore, <kbd>Shift</kbd> <kbd>Tab</kbd> quello precedente, e un clic seleziona quello illuminato: vedi [Interfaccia](interface.md)).

![I controsoffitti in una pianta riflessa dei controsoffitti](shots/ceilings-plan.webp)

## Quantità e IFC

Seleziona un controsoffitto e le sue **Quantità** elencano:

- l’**area lorda** e l’**area netta** (quella del contorno) e lo spessore, come quantità dei rivestimenti in IFC;
- il **perimetro**;
- i **pannelli interi** (le celle intere di un controsoffitto a griglia, meno quelle occupate da un apparecchio; i pannelli tagliati non sono contati);
- le **plafoniere** e i **diffusori d’aria**.

**Esecuzione → Computo delle quantità** somma i controsoffitti per tipo, e il preventivo li ordina tra le finiture ([Abachi](schedules.md), [Costi](cost.md)).

In IFC un controsoffitto è un **IfcCovering** di tipo predefinito **CEILING**, di un **IfcCoveringType** (il suo tipo di controsoffitto), con pannelli, griglia, pendini, plafoniere e diffusori come forma del rivestimento. Gli apparecchi non sono elementi IFC separati.

La **finitura del soffitto** di un locale ([Locali](rooms.md)) è un’altra cosa: strati applicati sotto il solaio. Il controsoffitto serve per un sistema appeso con apparecchi; usa la finitura quando c’è solo un rivestimento aderente.
