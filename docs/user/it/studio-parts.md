---
title: Parti
order: 87
summary: L’Editor delle parti crea una parte da schizzi e corpi guidati da parametri con nome e formule; ogni oggetto della parte segue, e la Libreria conserva le parti da riutilizzare.
---

<!-- video studio-parts -->

## Che cos’è una parte

Una **parte** è un oggetto di Studio con una definizione alle spalle: schizzi, i corpi ricavati da essi, i passi eseguiti su di essi (raccordi, gusci…) e i **parametri** che guidano tutto. Una parte viene posizionata quante volte serve, e ciascun oggetto conserva i propri valori dei parametri. Revit la chiama famiglia e Inventor una parte con iPart; qui è un’unica cosa, modificata nell’**Editor dei componenti**.

**Le famiglie sono parti.** Un progetto salvato con famiglie si apre con gli stessi oggetti come parti, con gli stessi nomi, valori e ID. **Studio → Parti…** le gestisce (la pagina Famiglie lo descrive).

## Creare una parte, passo dopo passo

Una piastra con un’asola e un foro, la cui lunghezza dell’asola è un parametro.

1. **Inizia.** Nel browser di progetto apri **Libreria**, scegli **Parti** e premi **Nuovo componente**. L’Editor delle parti si apre sulla nuova parte. La parte inizia come parallelepipedo con i parametri **W** (larghezza), **D** (profondità) e **H** (altezza); il parallelepipedo è il suo corpo guida, un riferimento blu da cui ricavare pannelli (vedi [Pannelli da un corpo guida](#pannelli-da-un-corpo-guida)). Nulla viene posizionato nel modello: la parte viene modificata su un oggetto temporaneo che sparisce quando termini.

   ![L’Editor delle parti su una nuova parte: il browser a sinistra, i Parametri a destra, gli strumenti sopra la vista](shots/parts-editor-empty.webp)

2. **Schizzo.** Premi **Schizzo** nella barra, scegli un piano (e, se vuoi, quanto dista lo schizzo da esso) e premi **+ Schizzo**. La camera ruota perpendicolare al piano. Disegna con gli strumenti di Disegno nella barra: un **Rettangolo** e un **Cerchio** al suo interno.

3. **Nomina una quota.** Scegli uno strumento di quota, seleziona il lato inferiore del rettangolo, premi Invio e digita `Slot = 400`. La parte ora ha un parametro **Slot** di 400 mm, e la quota è collegata ad esso: cambia il parametro e lo schizzo segue. Il nome è la chiave usata nelle formule.

   ![Una quota digitata come Slot = 400 nello schizzo della parte](shots/studio-part-sketch-named.webp)

   ![Lo stesso schizzo con la quota creata: la parte ha un parametro Slot](shots/studio-part-sketch-named-done.webp)

4. **Termina lo schizzo** con **Esc** (o **Termina schizzo** sulla sua barra). Sei di nuovo nell’editor.

5. **Estrudi.** Premi **Estrudi**, digita una profondità (`50 mm`, oppure una formula come `=Slot / 8`) e premi **Aggiungi**. Il cerchio dentro il contorno diventa un **foro**: lascia attiva **Fori dai contorni interni**. Ora la piastra è la parte, quindi rimuovi il parallelepipedo iniziale (il corpo guida) con la **×** sulla sua riga nel browser (una parte mantiene almeno un corpo).

   ![Il modulo Estrudi: lo schizzo, Nuovo, la profondità](shots/parts-editor-extrude.webp)

6. **Taglia.** Crea un secondo schizzo su un altro piano, disegna un rettangolo, poi **Estrudi** con **Operazione: Taglia**: sottrae la sua forma dal primo corpo. **In entrambi i versi dallo schizzo** taglia da entrambi i lati del piano dello schizzo.

   ![Il modulo Taglia e il taglio nella parte](shots/parts-editor-cut.webp)

   ![La parte con il taglio eseguito](shots/studio-part-cut.webp)

7. **Formule.** In **Parametri**, premi **+ Parametro** e, nella colonna **Formula** della nuova riga, digita `Slot / 2`. Il parametro è derivato: il suo valore viene calcolato a ogni richiesta.

   ![Parametri: Slot e un parametro calcolato a partire da esso](shots/studio-part-params-formula.webp)

8. **Termina.** Premi **Termina componente** (oppure Tab o Esc). La parte è nella Libreria, pronta da posizionare.

## Forme speciali

Una parte non è fatta solo di parallelepipedi ed estrusioni. Uno schizzo può avere una curva libera, un’estrusione può rastremarsi o torcersi, uno sweep può salire come un corrimano di scala e un corpo può essere modellato a mano come creta. Tutto continua a seguire i parametri della parte.

### Un contorno libero con Spline

Un piano di tavolo a forma di fagiolo, spesso 40 mm, con una delle sue dimensioni come parametro.

1. Nell’Editor delle parti premi **Schizzo**, scegli il piano e premi **+ Schizzo**. Nella barra dello schizzo scegli **Spline** (oppure **Disegno → Spline**, o digita `SPL`).
2. Fai clic in sequenza sui punti per cui la curva deve passare. La curva scorre liscia attraverso ogni punto. <kbd>U</kbd> annulla l’ultimo punto, <kbd>C</kbd> chiude la curva in un contorno (tre o più punti), <kbd>Enter</kbd> la lascia aperta.
3. Scegli lo strumento di quota, seleziona due dei suoi punti e digita `Span = 730`: la parte ha un parametro **Span**, e la quota tiene. Trascina poi un punto: la curva segue e la quota resta.

   ![Una spline chiusa nello schizzo di una parte, con due dei suoi punti quotati come Span](shots/parts-shapes-spline.webp)

4. Termina lo schizzo ed **Estrudilo**. Una spline chiusa è un contorno come qualsiasi altro, quindi può avere fori al suo interno.

   ![La spline estrusa di 40 mm: un piano di tavolo](shots/parts-shapes-spline-body.webp)

I punti di una spline accettano vincoli e quote; la curva tra essi no. **Ellisse** è nella stessa barra: il suo centro e le estremità dei due semiassi accettano vincoli, e i semiassi accettano quote.

### Rastremazione e torsione

Un pilastro quadrato che ruota di 90 gradi lungo la propria altezza e si assottiglia leggermente verso l’alto.

1. Disegna il quadrato in uno schizzo e premi **Estrudi**.
2. Digita la profondità, apri **Altro** e compila **Rastremazione (°)** e **Torsione (°)**. La rastremazione inclina i lati verso l’interno di quell’angolo (un angolo negativo li inclina verso l’esterno). La torsione ruota la sezione di quell’angolo all’estremità opposta, attorno al suo centro. Entrambe accettano un valore o una formula come `=A`.

   ![Estrudi con Rastremazione e Torsione sotto Altro](shots/parts-shapes-twist-form.webp)

3. Premi **Aggiungi**.

   ![Il pilastro torto](shots/parts-shapes-twist.webp)

### Un corrimano a spirale

Un cerchio che sale, con un corrimano tondo lungo di esso.

1. Schizza un cerchio sul piano superiore per il percorso, e un altro schizzo sul piano frontale con un cerchietto dove inizia il percorso (la sezione del corrimano).
2. Premi **Sweep**, scegli il cerchietto come **Schizzo** e quello grande come **Schizzo percorso**.
3. Sotto **Altro** digita **Alzata** `=H` (di quanto sale il percorso) e **Giri** `3`. Un cerchio che sale è una spirale. **Torsione** ruota la sezione lungo il percorso e **Dimensione alla fine** la rende più grande o più piccola all’estremità. **Percorso: Punti nello spazio** accetta un percorso dato come punti anziché uno schizzo.

   ![Sweep con Alzata e Giri sotto Altro](shots/parts-shapes-spiral-form.webp)

   ![La parte posizionata nel modello: un corrimano a spirale](shots/parts-shapes-spiral.webp)

### Un corpo a forma libera

Un cuscino che rimane largo e profondo quanto dice la parte, sollevato al centro.

1. Premi **Forma libera**. **Parti da** un **Parallelepipedo** (anche un **Cilindro**, un **Piano** con uno spessore oppure **Un solido del modello**). Le dimensioni partono come `=W`, `=D` e `=H`: il corpo segue larghezza, profondità e altezza della parte. Qui l’altezza è `=H / 6`.

   ![Il modulo Forma libera](shots/parts-shapes-free-form.webp)

2. Premi **Aggiungi e modella**. Si apre la gabbia sopra il corpo, come per un solido SubD (la pagina Studio illustra gli strumenti della gabbia). Seleziona un punto.
3. Nei campi **X**, **Y** e **Z** della barra digita una lunghezza o una formula dei parametri: `=H / 2` in **Z** solleva il centro della parte superiore a metà dell’altezza, qualunque sia la misura della parte. Il corpo liscio segue la propria gabbia in modo morbido: un punto spostato da solo muove la superficie sottostante di meno della metà, quindi spostalo ben oltre il punto in cui vuoi la superficie (oppure sposta più punti insieme) per ottenere una forma evidente. Una coordinata tenuta da una formula lo indica e non si sposta trascinando. **Simmetria** modella una metà e l’altra segue; **Livello** stabilisce quanto è liscio il corpo; **Spessore** dà un corpo a una superficie aperta.

   ![La gabbia di un cuscino, con il suo punto superiore tenuto da =H / 2](shots/parts-shapes-free-cage.webp)

4. Premi **Fatto**. Cambia **Larghezza** in Parametri, o la larghezza di un oggetto posizionato: l’intera forma si allunga, il punto trattenuto resta alla sua formula. **Modifica forma** sotto il corpo nel browser torna alla gabbia.

   ![Lo stesso cuscino posizionato due volte, uno largo 1,6 m](shots/parts-shapes-free-wide.webp)

Il pulsante **Crea una parte** sulla scheda di un solido SubD (pagina Studio) fa lo stesso partendo da un corpo già modellato nel modello.

## L’Editor delle parti

Seleziona un solido Studio o una parte posizionata in 3D e fai una di queste azioni: premi **Tab**, fai **doppio clic** su di esso, oppure usa **Editor dei componenti** in **Studio → Parti** o nelle sue Proprietà. Anche **Nuovo componente** e **Apri nell’editor dei componenti** nella Libreria lo aprono, senza alcun oggetto selezionato.

![Un tavolo nel modello, selezionato](shots/studio-part-model.webp)

![L’Editor delle parti: il browser a sinistra, gli strumenti e la parte sopra la vista, Parametri a destra](shots/studio-part-edit.webp)

- Il **browser** prende il posto del browser di progetto a sinistra (sezione successiva).
- I **Parametri** prendono il posto delle proprietà a destra: **Nome | Valore | Formula**, come i Tipi di famiglia di Revit.
- La **barra** sopra la vista 3D contiene il nome della parte (rinominala lì), **Mostra modello**, **Salva nella libreria** e **Termina componente**, e sotto di essi gli strumenti.

Il resto del modello si attenua e non può essere selezionato, ma puoi agganciarvici lo snap; **Mostra modello** lo spegne del tutto (parte spento per una parte aperta dalla Libreria). Ogni modifica è un solo passo di annullamento. Per uscire, premi **Termina componente**, **Tab** o **Esc**. Tab non fa nulla di speciale mentre un campo di testo ha il focus, mentre è aperta una finestra di dialogo o mentre è in corso uno strumento.

### Gli strumenti

| Strumento | Cosa fa |
|---|---|
| **Schizzo** | Uno schizzo su un piano dell’origine della parte, con un offset facoltativo (una lunghezza o `=formula`). |
| **Estrudi**, **Rivoluzione**, **Sweep**, **Loft** | Un corpo da uno schizzo: lungo una profondità (o in entrambi i versi), attorno a un asse di un angolo, lungo uno schizzo percorso o attraverso più schizzi. Ciascuno ha **Operazione**: **Nuovo**, **Unisci** (uniscilo al corpo precedente o a quello scelto), **Taglia** (sottrailo da essi) o **Interseca** (mantieni solo ciò che condivide con esso). **Fori dai contorni interni** trasforma ogni contorno chiuso dentro quello del corpo in un foro, anche uno disegnato in seguito. Un corpo può avere il proprio **Materiale**. |
| **Raccorda**, **Smussa**, **Spingi/Tira**, **Guscio**, **Specchia**, **Serie** | Gli strumenti 3D di Studio. Nell’Editor delle parti ciò che fanno diventa un **passo della parte**, così ogni oggetto della parte ce l’ha e segue i parametri. |
| **Pannello da una faccia**, **Pannello verticale**, **Pannello orizzontale**, **Pannello frontale** | Pannelli creati dalle facce del corpo guida: vedi [Pannelli da un corpo guida](#pannelli-da-un-corpo-guida). |

Profondità, angolo e offset accettano un valore nell’unità del progetto o una formula dei parametri.

**Gli stessi comandi del modello.** EXTRUDE, REVOLVE, SWEEP e LOFT, digitati o dalla scheda Studio, chiedono nell’Editor delle parti ciò che chiedono nel modello, e creano un corpo della parte. Apri uno schizzo della parte, disegna il profilo chiuso e avvia il comando: seleziona il profilo, poi digita la profondità (oppure seleziona l’asse, il percorso, gli altri schizzi). Lo schizzo viene terminato per te e il corpo aggiunto, in un solo passo di annullamento. Senza nessuno schizzo aperto, il comando chiede uno degli schizzi della parte per nome (**S1**, **S2**…). Digita **NEW**, **J** (**Join**), **CUT** o **INT** (**Intersect**) a qualsiasi prompt per scegliere l’operazione; parte come New. Una rivoluzione può ruotare attorno all’asse **U** o **V** dello schizzo stesso, uno sweep correre lungo un altro schizzo della parte e un loft passare in ordine attraverso gli altri schizzi della parte. Le booleane fanno lo stesso ai corpi della parte: fai clic su un corpo nella vista 3D, poi **SUBTRACT**, **UNION** o **INTERSECT** (oppure **BooleanDifference**, **BooleanUnion**, **BooleanIntersection**) lo fa tagliare, unire o intersecare il corpo che lo precede, proprio come un solido nel modello. Un corpo ha la stessa dimensione in qualunque modo sia stato creato.

![L’Editor delle parti: un profilo disegnato sullo schizzo della parte, EXTRUDE nella riga di comando con le sue parole chiave New/Join/Cut/Intersect](shots/parts-editor-commands.webp)

### Il browser

![Il browser: origine, corpi con i loro schizzi, passi](shots/studio-part-tree.webp)

- **Origine**: i tre piani della parte, superiore (xy), frontale (xz) e destro (yz). Punta uno per vederlo in 3D, oppure fai clic per mantenerlo visibile.
- **Corpi**, in ordine, ciascuno con il proprio schizzo sotto di sé. I pulsanti di un corpo lo modificano (operazione, profondità, materiale, nome), lo spostano prima o dopo o lo rimuovono. Un corpo creato solo quando vale una condizione lo indica (*creato quando HasShelf*) ed è grigio quando è spento. Fai clic su uno schizzo per tornarvi a disegnare; accanto ad esso ci sono il suo offset, rinomina e rimuovi. Fai clic sul nome di un corpo, o sul corpo stesso nella vista 3D, per selezionarlo da solo: si illumina nella vista e la sua riga viene evidenziata; fai di nuovo clic per tornare all’intera parte. (In una pianta o in una sezione la parte è un solo disegno: i corpi si scelgono in 3D o nel browser.)
- **Passi**: ciò che hanno fatto gli strumenti 3D. Attivane o disattivane uno, spostalo o rimuovilo; i suoi numeri si modificano nella sua riga.
- **Elementi**: ciò che la parte contiene (sotto).

## Parametri

![Parametri: gruppi, un valore, un parametro derivato con la sua formula](shots/studio-part-params.webp)

Ogni riga ha un **Nome** (l’etichetta e, accanto, la chiave usata nelle formule), un **Valore** e una **Formula**.

- **Valore** è il valore proprio della parte, da cui parte ogni oggetto. Digita un numero (una lunghezza nell’unità del progetto, oppure con un’unità: `1600`, `1.6m`).
- **Formula** rende il parametro **derivato**: digita una formula degli altri parametri (`W / 2`) e il valore viene calcolato a ogni richiesta, mai memorizzato. Svuota la formula per toglierla.
- `Slot = 400` digitato nella quota di uno schizzo crea il parametro e vi collega la quota, come nei passi sopra.
- Il menu **⋯** di una riga apre il resto: **Istanza** (ogni oggetto può avere un proprio valore) o tipo (il valore della parte per tutti), **Pubblicate** (mostrato nelle Proprietà dell’oggetto nel modello), **Misurato come** (sotto), la chiave, l’etichetta, la descrizione, il gruppo, il minimo e il massimo, il tipo e l’unità, **Sposta su**, **Sposta giù** ed **Elimina**. Il motore rifiuta un **Elimina** finché una formula o una quota usa ancora il parametro, e indica dove.
- **+ Parametro** ne aggiunge uno del tipo accanto: lunghezza, numero, angolo, sì/no, testo o numero intero. La **classe IFC** sopra le righe è ciò che la parte è in IFC; cambiarla raggiunge anche gli oggetti già posizionati.

**I valori di un singolo oggetto** non si modificano qui: seleziona l’oggetto nel modello e impostali in Proprietà (sezione successiva). Quando l’oggetto in modifica ha un proprio valore, la sua riga indica *qui* e il valore, con una × per farlo tornare a seguire la parte.

### Taglie

Una **taglia** è un insieme nominato di valori (i tipi di famiglia di Revit, le righe di iPart di Inventor). Sopra le righe, **Taglia** sceglie cosa mostra e modifica la colonna Valore: **Predefiniti** (i valori propri della parte) oppure una taglia, i cui valori la colonna allora modifica. **+** aggiunge una taglia, partendo dai valori correnti, e la matita e il cestino la rinominano e la eliminano. Il pulsante tabella mostra i valori di tutte le taglie affiancati, per modificarli lì. Un oggetto posizionato sceglie la propria taglia con il selettore **Taglia** nelle sue Proprietà (e nella barra mentre lo posizioni); assume i valori della taglia, e i valori propri dell’oggetto prevalgono su quelli della taglia.

## Prova (Flex)

**Flex** (l’interruttore in cima ai Parametri) ti lascia provare dei valori senza modificare la parte. Finché è attivo, cambiare un valore chiede soltanto al motore un’**anteprima**: la parte con quei valori viene disegnata come una **sagoma** tratteggiata sopra la parte in 3D, con il suo **volume** sotto la tabella. Un valore che non produce una parte (una profondità non positiva, una formula che fallisce) mostra il motivo del motore al posto della sagoma.

**Mantieni** rende i valori provati i nuovi predefiniti della parte, in un solo passo di annullamento. **Rimetti** li dimentica; spegnere Flex fa lo stesso.

![Flex: Larghezza cambiata a 2 m, la sagoma disegnata tratteggiata sopra il tavolo, il volume sotto la tabella](shots/studio-part-flex.webp)

## Nel modello: i parametri pubblicati

Tornati nel modello, le Proprietà di una parte posizionata mostrano **soltanto i suoi parametri pubblicati**. Un parametro di istanza è un campo modificabile per questo oggetto (un campo vuoto prende il valore della parte); un parametro di tipo è in sola lettura, con un badge *tipo*; uno derivato è in sola lettura con un badge *formula* e la sua formula al passaggio del mouse. **Editor dei componenti (Tab)**, nella sezione **Parte** in cima alle Proprietà, entra nell’editor, dove si imposta il resto. Con più oggetti di una parte selezionati, un valore viene impostato su tutti. Se la parte ha delle taglie, un selettore **Taglia** lì ne sceglie una per l’oggetto.

## I valori di una parte negli abachi, nei filtri e nel computo

I **parametri pubblicati** di una parte posizionata, anche quelli derivati, sono campi dell’elemento, chiamati con le rispettive chiavi: la colonna **L** di un abaco di campi elenca la lunghezza di ogni parte posizionata, **N** il conteggio derivato dei suoi montanti, una colonna formula `= L * N` li calcola, la regola di un filtro *L è maggiore di 10* prende quelli più lunghi, e un’etichetta o un testo vivo scrive `{L}` (nell’unità del progetto). Vengono calcolati a ogni richiesta dalla parte e dai valori propri dell’oggetto, quindi un abaco segue subito un valore che cambi; nulla è memorizzato sull’elemento. Nel selettore dei campi stanno tra **I suoi parametri**, nel set `Lapin_PartParameters` (`Lapin_PartParameters.L` ne nomina uno quando un altro campo ha lo stesso nome). Un parametro non pubblicato non è un campo.

Un parametro contrassegnato **Misurato come** nel menu della sua riga è anche una **quantità** della parte posizionata, nel set proprio di Lapin `Lapin_PartQuantities` (`Lapin_PartQuantities.L` in un abaco, il gruppo delle quantità nel selettore dei campi). Gli articoli del computo sulla parte (**Esecuzione → Associa articoli…**, la parte è un tipo come qualsiasi altro) lo leggono per primi: una parte recinzione la cui **L** è contrassegnata Lunghezza, prezzata con un articolo al metro, costa 20 m per una recinzione di L = 20 m, non il suo volume; un numero intero **N** contrassegnato Conteggio, prezzato al pezzo, dà N pezzi per ogni parte posizionata. Un articolo su una misura che la parte non ha contrassegnato legge il corpo della parte come prima (il suo volume, la sua superficie). L’esportazione IFC scrive i parametri contrassegnati come set di quantità `Lapin_PartQuantities` dell’elemento, accanto alle sue quantità di base.

## Le parti della Libreria

La scheda **Libreria** del browser (prima si chiamava Catalogo) elenca le parti sotto il filtro **Parti**, ciascuna come scheda con una piccola immagine della parte.

![Le parti della Libreria: le parti del progetto come schede](shots/parts-library.webp)

- **Nuovo componente** ne crea una e la apre nell’Editor delle parti.
- Su una scheda: **Posiziona** (anche un clic sulla scheda) la mette in mano per posizionarla, **Apri nell’editor dei componenti** la modifica, **Duplica** ne fa una copia da modificare e **Salva nella libreria** la conserva su questo computer come file `.lapinpart`.
- Sotto **Dalle librerie**, le parti conservate (e quelle delle cartelle dello studio e delle estensioni) hanno la stessa immagine e un pulsante **Posiziona**: la parte viene aggiunta al progetto e messa subito in mano.

Una parte che nessuno ha posizionato viene modificata su un **oggetto temporaneo**, che sparisce alla chiusura dell’editor; la parte resta.

## Vena, tipo di componente e distinta dei pezzi

I corpi di una parte sono i suoi **pannelli** (*boards*) quando realizzi mobili: i fianchi, il fondo, il cielo e lo schienale di una cassa. Ogni pannello ha una **vena** e un **tipo di componente**, e la distinta dei pezzi li conteggia.

- **Venatura**: in quale direzione corre la vena del legno sul pannello. **Lungo il lato più lungo** è ciò che ogni pannello ha finché non imposti altro. **Verticale** sale lungo un pannello verticale e va dal davanti al dietro su uno orizzontale (un ripiano, un top); **Orizzontale** corre trasversalmente su un pannello verticale e da un lato all’altro del mobile su uno orizzontale; una **Direzione disegnata** sono tre numeri negli assi propri della parte (x, y, z), stesi sulla faccia di ciascun pannello.
- **Tipo di pezzo**: un termine per indicare cos’è il pannello (Fianco cassa, Ripiano, Schienale, Anta, Frontale cassetto…). Lapin ne suggerisce alcuni; qualsiasi termine tuo viene conservato.

Impostali per un singolo pannello nell’Editor delle parti: il modulo del corpo contiene **Venatura** e **Tipo di pezzo**, così ogni copia posizionata della parte li possiede. Impostali per una parte posizionata (o per qualsiasi solido Studio) nella sua sezione **Pannello** in Proprietà: la sua vena lì vale per tutti i suoi pannelli e prevale su quella della parte. La sezione elenca anche i suoi pannelli così come li misura Lapin: lunghezza lungo la vena × larghezza × spessore. Un pannello con una vena impostata mostra la texture del proprio materiale stesa lungo di essa in 3D; un pannello senza viene disegnato come sempre.

![La sezione Pannello di una cassa di mobile: la sua vena verticale, il suo tipo di componente, i suoi cinque pannelli misurati](shots/woodworking-board.webp)

### Ruota vena: gira la vena di un pannello con un clic

**Studio → Parti → Ruota vena** (anche **Interni → Pannelli → Ruota vena**, oppure digita **GRAIN** nella riga di comando) ruota di 90° la vena di un pannello con un solo clic:

1. Avvia lo strumento e passa sopra un pannello nella vista 3D. La sua faccia si illumina con una freccia lungo la sua vena attuale e, accanto al cursore, ciò che ne farà un clic (*Fianco sinistro: Lato più lungo → Orizzontale*).
2. Fai clic. La vena gira di un quarto: **Verticale** diventa **Orizzontale** e viceversa; **Lungo il lato più lungo** diventa la direzione trasversale ad esso; una direzione tracciata ruota di 90° su sé stessa sulla faccia del pannello. La texture in 3D segue subito, e la distinta dei pezzi misura le nuove lunghezza e larghezza del pannello la volta successiva che viene mostrata.
3. Fai clic su altri pannelli, oppure di nuovo sullo stesso. Ogni clic è un solo passo di annullamento. **Esc** esce dallo strumento.

Su una parte posizionata con più pannelli (una cassa, un kit), ruota soltanto il pannello su cui fai clic: gli altri mantengono la propria vena. Per ruotare molti pannelli insieme, selezionali prima e fai clic su uno di essi, oppure selezionali e digita **GRAIN**: ruota ogni pannello di ogni parte selezionata. Scegliere una vena nella sezione **Pannello** la reimposta per l’intera parte e sostituisce le rotazioni fatte pannello per pannello.

![Ruota vena sul fianco di una cassa: la freccia della vena e ciò che un clic ne farà](shots/rotate-grain-hover.webp)

![La sezione Pannello dopo un clic: il fianco sinistro lungo 560, con la vena trasversale](shots/rotate-grain-board.webp)

**Studio → Parti → Distinta dei pezzi** (e **Interni → Distinta dei pezzi**) crea un abaco di ogni pannello delle parti posizionate e dei solidi Studio che sono arredi o hanno una vena o un tipo di componente propri: il suo assemblaggio (il gruppo in cui sta), parte, pannello, tipo di componente, materiale, lunghezza lungo la vena, larghezza e spessore in millimetri, vena e quantità. Pannelli uguali formano una sola riga con il loro conteggio, come nelle liste di taglio della falegnameria. Le dimensioni sono misurate su ciascun pannello così com’è costruito, così un pannello più spesso o tagliato da un tagliente elenca la sua misura reale. Esportala in CSV o XLSX come qualsiasi abaco.

![La distinta dei pezzi: due casse, una con pannelli più spessi, con i loro pannelli raggruppati](shots/woodworking-part-list.webp)

Per inviare i pannelli a un programma CNC, esportali come STEP per proprietà: vedi [STEP per proprietà](import-export.md#step-by-property).

## Pannelli da un corpo guida

I mobili si costruiscono più velocemente attorno a un volume che pannello per pannello. Un **corpo guida** è quel volume: un riferimento attorno a cui la parte viene costruita, mai un corpo della parte stessa. Non ha materiale, volume, quantità, IFC né posto nella distinta dei pezzi; è disegnato come un contorno blu (blu anche mentre la sua parte è selezionata), con un **triangolo sulla faccia frontale rivolto verso l’alto** così vedi sempre qual è il davanti (la −Y della parte) e qual è l’alto. Il parallelepipedo di una nuova parte è il suo corpo guida; per rendere tale un corpo qualsiasi, oppure per far tornare solido il parallelepipedo, cambia la sua **Operazione** su **Corpo guida (riferimento)** o di nuovo su **Nuovo**.

![Una nuova parte cassa nell’Editor delle parti: il suo parallelepipedo guida in blu, il triangolo sul fronte](shots/studio-panels-driving.webp)

È dalle sue facce che nascono i **pannelli**. Gli strumenti per i pannelli stanno in fondo agli strumenti dell’Editor delle parti (e in **Studio → Parti → Pannelli**):

| Strumento | Su cosa fai clic, poi cosa imposti |
|---|---|
| **Pannello da una faccia** | Qualsiasi faccia del corpo guida. Il pannello viene mostrato in anteprima su di essa come contorno tratteggiato; trascina o digita il suo **spessore**: positivo va verso l’interno, negativo sporge fuori dalla faccia. **Centrato** nel riquadro lo centra sulla faccia. |
| **Pannello verticale** | La faccia sinistra o destra del corpo guida. Il piano si sposta verso l’interno mentre trascini; digita lo **spostamento** (`300`) e premi Invio: lì sorge un divisorio. |
| **Pannello orizzontale** | La sua faccia inferiore o superiore: un ripiano, lo spostamento verso l’alto o verso il basso da essa. |
| **Pannello frontale** | La sua faccia anteriore o posteriore: uno schienale o un frontale rientrato. |

Fai clic attraverso il contorno blu: Lapin trova la faccia del corpo guida sotto il cursore, anche dietro pannelli già creati. I pannelli verticali, orizzontali e frontali sono spessi 18 mm, oppure quanto il parametro **T** (o **Thickness**) della parte quando ce l’ha.

Un pannello **si ferma sui pannelli creati prima di lui** che incontra: fai prima i fianchi, poi fondo e cielo vanno tra di essi, e uno schienale tra tutti e quattro. È la giunzione d’angolo, un giunto di testa dove il pannello precedente passa oltre.

![Una cassa rivestita con fianchi, fondo, cielo, uno schienale rientrato di 10 mm e un divisorio](shots/studio-panels-carcass.webp)

Modifica un pannello con la matita sulla sua riga nel browser:

- **Spessore**, e come **Sta**: all’interno della faccia, centrato su di essa o all’esterno (un’anta).
- **Scostamento**: quanto rientra dalla sua faccia (`10 mm` per uno schienale rientrato; negativo esce).
- **Si ferma su**: i pannelli contro cui si attesta. Per invertire una giunzione, togli la spunta al fianco qui e spunta questo pannello nel modulo del fianco. A qualsiasi angolo l’estremità poggia sulla faccia dell’altro pannello per l’intero spessore, e il pannello che passa oltre chiude l’angolo, anche su uno spigolo inclinato o interno (concavo).
- **A 45° con**: i pannelli che incontra a 45° (a quartabuono): entrambi vengono tagliati sul piano a metà tra di essi, a qualsiasi angolo e con spessori diversi. Spuntarlo imposta il quartabuono su entrambi i pannelli in una volta (un solo passo di annullamento) e toglie il loro giunto di testa.
- **Bordi arretrati**: sinistro, destro, anteriore, posteriore, inferiore, superiore, ciascuno una lunghezza o `=formula` (un ripiano rientrato di `20 mm` dal fronte).
- **Attivo**: spento, il pannello viene escluso dalla parte, dalle sue distinte e da IFC; **Creato quando** accetta una formula dei parametri (`HasShelf`), così una sola parte può essere un mobiletto o una cassettiera.
- **Venatura lungo**: lo spigolo del pannello lungo cui corre la vena (il suo spigolo sinistro, destro, anteriore, posteriore, inferiore o superiore). Resta su quello spigolo quando le dimensioni della parte cambiano, la texture del legno lo segue e la distinta dei pezzi misura lì la lunghezza del pannello. Nella colonna **Venatura** della distinta dei pezzi il pannello riporta *Lungo il suo spigolo inferiore* (o qualunque spigolo tu abbia scelto). Vuoto: la vena impostata su un pannello qualsiasi (Ruota vena, la sezione **Pannello**).
- **Materiale** e il nome. Il tipo di componente si imposta come su qualsiasi pannello.

**Venatura del pannello** (insieme agli strumenti dei pannelli) sceglie in 3D lo spigolo della vena: passa sopra un pannello di una parte posizionata, una spessa freccia ambra con bordo scuro corre lungo lo spigolo più vicino al cursore, disegnata sopra tutto così si vede su qualsiasi colore del pannello; fai clic per far correre la vena lungo di esso. Ogni clic è un solo passo di annullamento; **Esc** esce dallo strumento.

![Il modulo di un pannello: spessore, spostamento, i pannelli a cui si ferma e i bordi rientrati](shots/studio-panels-form.webp)

Ogni numero può essere una formula, e ogni pannello viene ricalcolato a partire dal corpo guida, così cambiare **W**, **D** o **H** (o i valori di una copia posizionata) sposta con sé ogni pannello. Se la faccia da cui era stato creato un pannello non c’è più (il contorno guida ha perso un lato), il resto della parte continua a essere costruito e il pannello viene segnalato tra i problemi della parte: scegli un’altra faccia per esso o rimuovilo. Un corpo guida con pannelli creati da esso non può essere rimosso; spegnilo o rimuovi prima i suoi pannelli. I pannelli sono pannelli reali: hanno materiale, IFC, quantità, una vena e figurano nella distinta dei pezzi.

## Vincola parte: gli schizzi propri di una parte

Una parte i cui corpi sono scritti come vertici (`[W, D]`, `[W - L, L]`…) può essere trasformata in una con **schizzi propri**. Nel browser, premi **Vincola il componente** sotto Corpi. Il contorno di ciascun corpo diventa uno schizzo sul proprio piano, ogni vertice tenuto da quote orizzontali e verticali che portano le stesse formule, così la parte conserva esattamente la forma e il volume che aveva. Il browser elenca quindi quegli schizzi, indicando quanto è libero ciascuno, e il pulsante scompare. È un solo passo di annullamento.

![Il browser dopo Vincola parte: gli schizzi della parte, ciascuno completamente vincolato](shots/studio-part-constrained.webp)

## Modificare lo schizzo di una parte

Lo schizzo di una parte si apre sulla **stessa area di schizzo di ogni altro schizzo in Lapin**:

- la camera 3D ruota per guardare perpendicolarmente al piano dello schizzo, e torna indietro quando esci;
- il resto della parte resta attenuato, e lo schizzo viene disegnato sul suo piano: le sue forme colorate in base a quanto sono libere (blu libere, scure completamente vincolate, rosse in conflitto), i suoi glifi di vincolo e le sue quote;
- la barra in basso nomina lo schizzo, indica quanti **gradi di libertà** ha ancora, e contiene gli strumenti di Disegno, gli strumenti dei vincoli, **Termina schizzo** e **Annulla**;
- lo schizzo è della **parte**, così ogni suo oggetto segue quando termini. È mostrato con i valori **predefiniti** della parte: quando questo oggetto ha valori propri, una nota avvisa *Modifica della parte: i valori mostrati sono quelli predefiniti*.

![Lo schizzo di una parte sull’area di schizzo: la camera perpendicolare al piano, le forme, i glifi e la barra](shots/studio-part-sketch.webp)

- **Disegna e modifica** con i comandi di Disegno: **Linea**, **Polilinea**, **Spline**, **Rettangolo**, **Cerchio**, **Arco**, **Ellisse**, **Offset**, **Taglia**, **Estendi**, **Raccordo**, **Smusso**, **Cancella**, e Sposta, Copia, Ruota, Specchia. Un punto posato su uno esistente resta **coincidente** con esso (tieni premuto Ctrl per posarlo libero). Lo schizzo di una parte accetta linee, polilinee, spline, cerchi, archi ed ellissi: un retino, un testo o una linea di costruzione viene rifiutato quando termini.
- **Vincoli**: gli stessi strumenti dello schizzo di una pianta. Fai doppio clic su una quota per cambiarne il valore, oppure digita `=` e una formula dei parametri (`=W - 2*L`), oppure `Nome = valore` per creare un parametro. Vedi [Vincoli di schizzo](sketch-constraints.md).
- **Apri in 2D** mostra lo stesso schizzo in piano; **Torna al 3D** ritorna.

![Una linea disegnata con Linea di Disegno sullo schizzo della parte](shots/studio-part-sketch-line.webp)

**Termina schizzo** (oppure **Esc** senza alcun comando in corso) scrive lo schizzo nella parte in **un solo passo di annullamento**: ogni oggetto della parte segue e le forme già presenti mantengono la propria identità. Se lo schizzo non può essere conservato (non si risolve, un corpo perde il proprio contorno), Lapin ne spiega il motivo e lo schizzo resta aperto. **Annulla** scarta ciò che è stato disegnato.

## Elementi contenuti in una parte

Una parte può contenere **elementi nativi**: muri, solai, arredi, apparecchiature MEP e qualsiasi altra cosa stia su un piano. Crea una panca, metti il muro dietro di essa dentro la parte e ogni oggetto della parte avrà il proprio muro.

1. Posiziona un oggetto della parte e disegna o posiziona gli elementi accanto ad esso, sullo stesso piano.
2. Seleziona la parte posizionata insieme agli elementi e scegli **Studio → Aggiungi alla parte**. Senza una parte posizionata e altri elementi selezionati, un avviso indica cosa selezionare.
3. Ora gli elementi appartengono alla parte: ogni altro oggetto della parte riceve la propria copia, posizionata allo stesso modo rispetto alla parte.

![Una panca con un muro dietro, il secondo oggetto ruotato e più largo](shots/part-members-3d.webp)

**Modifica.** Apri l’Editor delle parti (**Tab**) e gli elementi possono essere selezionati e modificati lì, con qualsiasi comando: cambia lo spessore del muro, spostalo, dagli un tipo. La modifica viene salvata nella parte e raggiunge ogni parte posizionata. Fuori dall’editor, un clic su un elemento di una parte seleziona la parte; le sue Proprietà dicono quale parte lo contiene, con **Editor dei componenti**.

**Elementi nel browser.** Il browser ha una sezione **Elementi** che elenca ogni elemento con la sua classe. **Seleziona** lo seleziona e **Rilascia** lo libera: resta in questo oggetto come elemento normale e scompare dagli altri oggetti.

**Guida.** Un attributo di un elemento può seguire una formula dei parametri della parte: scegli l’attributo (per esempio `length` o `height` di un muro), digita la formula (`W`, `H / 2`) e premi **Imposta**; il pulsante cestino la interrompe. Con `length = W` il muro è lungo quanto è larga la panca, in ogni oggetto, qualunque sia la sua larghezza. Un valore guidato segue la sua formula.

![Il browser: il muro sotto Elementi, con la lunghezza guidata da W](shots/part-members-tree.webp)

**Cosa si sposta con la parte.** Spostare, ruotare, specchiare, copiare ed eliminare un oggetto della parte porta con sé i suoi elementi. Una parte fatta di soli elementi non ha bisogno di un proprio corpo.

**In IFC.** Gli elementi sono scritti con le rispettive classi (un IfcWall resta un IfcWall). Ciascuno fa parte della parte posizionata tramite una relazione di aggregazione (`IfcRelAggregates`), e una parte di soli elementi viene scritta come `IfcElementAssembly`. Le quantità vengono conteggiate una volta sola, sugli elementi, non di nuovo sulla parte.

**Limiti.** I giunti con muri esterni alla parte non vengono conservati quando la parte viene ricostruita. Non si possono aggiungere un elemento proveniente da un file, un solido Studio, un’apertura di un muro (scegli il suo muro, che la porta con sé) né una parte posizionata.

## Salva come componente e Scomponi componente

Non devi per forza partire dall’Editor delle parti. Modella sul posto, con solidi, schizzi ed elementi, poi **salva ciò che hai fatto come parte**: una staffa disegnata come una piastra, un montante e un foro diventa una parte posizionata che puoi posizionare di nuovo, modificare tramite i suoi parametri e inserire negli abachi.

1. Seleziona ciò che compone la parte: solidi Studio (con le booleane attive che li tagliano), tracciati chiusi ed elementi nativi.
2. Premi **Studio → Parti → Salva come componente**, scegli **Salva come componente…** nel menu del tasto destro, oppure digita **SAVEPART** (**Blocco** di Rhino).
3. Lapin chiede l’**origine** della parte: fai clic su un punto, oppure premi <kbd>Invio</kbd> per l’angolo più basso della selezione, alla quota del suo livello. Gli assi della parte sono quelli del modello.
4. La finestra **Salva come componente** chiede il **nome** e la **classe IFC** (quella del primo solido), ed elenca tutto ciò che è selezionato con ciò che diventa. **Mantieni gli originali** li lascia dove sono e posiziona la parte sopra di essi. Premi **Salva come componente**.

![La finestra Salva come componente: il nome Bracket, la sua classe, e una piastra, un montante, un taglio e un foro elencati con ciò che ciascuno diventa](shots/save-as-part-dialog.webp)

Una parte posizionata sta dove stava la selezione, ed è selezionata. L’intera operazione è **un solo passo di annullamento**.

![La staffa come parte posizionata: un solo oggetto nel modello, selezionato](shots/save-as-part-3d.webp)

**Che cosa diventa che cosa.**

- Un **solido Studio** diventa un **corpo** della parte. Un’estrusione o una rivoluzione mantiene la sua ricetta: il suo schizzo viene copiato nella parte con i suoi vincoli, con la sua profondità o il suo angolo e i suoi passaggi (raccordi, svuotamenti); un parallelepipedo e un cilindro diventano lo schizzo estruso che sono. Lapin conserva una ricetta solo quando la parte risulta con il volume del solido, entro 1 mm³. Una **booleana attiva** diventa l’**Unisci**, il **Taglia** o l’**Interseca** della parte sul corpo su cui agiva.
- Un **tracciato chiuso** con il ruolo **Foro** diventa un corpo che taglia. Ogni altro tracciato chiuso diventa un corpo spinto di 0,5 m.
- Un **elemento nativo** (un muro, un solaio, un arredo) diventa un **membro** della parte, come con Aggiungi al componente; una porta o una finestra arriva con il suo muro. Quote e testi sono esclusi.
- Ogni altro solido (una mesh, un SubD, uno sweep, un loft, una sfera, un solido disegnato su un piano inclinato) viene conservato come **corpo fisso** dei suoi triangoli: mantiene la sua forma, ma nessun parametro lo guida. Lapin li nomina al termine.

**GlobalId.** La parte posizionata prende **il GlobalId del primo solido** (quello che gli altri tagliano o uniscono), così resta lo stesso oggetto per gli abachi e l’IFC. I membri mantengono i loro. Gli altri solidi spariscono, come le forme unite con Aggiungi. Con **Mantieni gli originali** la parte ne riceve uno nuovo.

**Rifiutato, nominando l’elemento.** Una parte posizionata (aprila invece nell’Editor delle parti), un elemento su un piano diverso dal resto, una booleana con qualcosa che non è selezionato, un tracciato aperto, una porta senza il suo muro: Lapin dice quale e non cambia nulla.

**Componente da schizzo** e **Aggiungi al componente** restano, per abitudine e per gli script: sulla barra stanno sotto la freccia di **Salva come componente**, e **Componente da schizzo** è ancora nella scheda Disegno.

### Scomponi componente

**Studio → Parti → Scomponi componente** (oppure **EXPLODEPART**, **ExplodeBlock** di Rhino, o <kbd>EXPLODE</kbd> con selezionate soltanto parti posizionate) restituisce la parte come oggetti semplici: i suoi corpi diventano **solidi Studio** con i loro schizzi su piani di riferimento dove la parte li aveva, e i suoi membri diventano elementi ordinari. La parte stessa resta nel progetto (**Studio → Parti…**), pronta per essere posizionata di nuovo. È **un solo passo di annullamento**.

![La parte scomposta: la piastra, il montante, il taglio e il foro sono di nuovo solidi, ciascuno selezionato](shots/save-as-part-exploded.webp)

## Modellazione scultorea e output CNC

L’**Editor dei componenti** include un gruppo di strumenti **Scultura e CNC** per parti ornamentali e pronte per il CNC:

- **Treccia**: genera corde ritorte a più fili, trecce piatte o intrecci tubolari da cesto lungo qualsiasi curva 3D o schizzo, con passo, ampiezza, profilo e verso (S/Z) guidati da formule.
- **Intaglio**: fa scorrere un profilo di fresa a V, a punta sferica, a candela piana o di sgorbia con profondità variabile (entrata e uscita graduali) per scolpire scanalature e ornamenti, più, a scelta, rilievi d’angolo 2.5D CNC dogbone/T-bone sugli schizzi estrusi.
- **Bassorilievo**: trasforma qualsiasi mappa di altezze PNG (8 o 16 bit) in un bassorilievo piano o cilindrico a tenuta stagna, con dissolvenza dei bordi e levigatura. Quando è installata un’estensione per mappe di profondità (`@lapin/sdk` `addDepthProvider`), un pulsante **Generate depth map** trasforma una fotografia in una mappa di altezze, in locale.
- **Deforma** (`Bend`, `Twist`, `Taper`) e **Flow** (`Flow along curve`): deformano o avvolgono qualsiasi corpo scultoreo lungo una curva mantenendone la tenuta stagna.
- **Ricalco**: traccia contorni chiusi da un PNG di riferimento direttamente in uno schizzo modificabile della parte.
- **CNC**: controlla sottosquadri verticali a 3 assi (`-Z`), spigoli interni stretti, pareti sottili e sfrido del grezzo; esporta **STL** binari, **3MF** (millimetri, Z verso l’alto, origine G54) e **mappe di altezze PNG a 16 bit**; divide le parti troppo grandi in **tasselli della misura del piano con fori per spine di allineamento**; oppure **seziona** un solido in strati di lamiera 2.5D come **DXF** nidificato.

## Dove andare dopo

La pagina Studio spiega come modellare solidi, e la pagina Famiglie come funzionano il gestore delle Parti, il posizionamento e Crea parte da schizzo. Gli schizzi in una parte si tengono con **vincoli** e quote: vedi [Vincoli di schizzo](sketch-constraints.md).
