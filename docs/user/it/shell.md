---
title: Involucro
order: 46.5
summary: Modella una sola volta il corpo di un edificio, piano per piano, da una parte parametrica, in tre passi (Forma, Locali, Aspetto); dividilo in locali con linee che mantengono i propri riferimenti, nominali con un clic, scegli i muri tra di essi e vedilo costruirsi dal vivo in muri, solai e locali sempre con gli stessi ID.
---

L’**involucro** (*Anvelopă*) è il corpo dell’edificio prima dei suoi locali: un’impronta per piano, tagliata da una parte parametrica alla quota di taglio in pianta di ciascun piano. È conservato soltanto nel progetto, non viene mai scritto in IFC; i muri, i solai e i locali che costruisce sono elementi ordinari e vengono esportati come di consueto.

La modalità di modifica prevede tre passi: **Forma** (il corpo piano per piano), **Locali** (dividere, nominare e unire i locali, i muri tra essi) e **Aspetto** (stile e tetto), con le verifiche sempre mostrate sotto; la casa si costruisce dal vivo man mano che modifichi.

## Avviare un involucro

**Architettura → Locale → Involucro edificio** (<kbd>AV</kbd>). La prima volta, Lapin crea un involucro sulla griglia del progetto (dal primo all’ultimo asse in entrambe le direzioni; 12 × 9 m quando non c’è griglia) e lo apre in **modalità di modifica**.

Il corpo è una parte parametrica con una *Larghezza* (*Width*) e una *Profondità* (*Depth*), dal piano terra fino alla sommità dell’ultimo piano. La sua altezza è data dal progetto: aggiungi un piano, o rendine uno più alto o più basso, e l’involucro lo segue. Nulla viene copiato.

## Modalità di modifica

La modalità di modifica funziona come in Blender: modifichi il modello astratto (lo schema), e la casa lo segue.

- La pianta si attenua e l’impronta dell’involucro sul piano scelto viene disegnata sopra di essa, con il piano sottostante come sagoma tratteggiata. Nella barra multifunzione compare una scheda dedicata, **Involucro**: i tre passi, *Ripristina come sotto*, *Modello costruito*, **Fatto** e **Annulla**.
- **Tre passi:** **Forma** (il corpo per piani), **Locali** (dividere i piani in locali, nominarli, scegliere i muri tra di essi) e **Aspetto** (lo stile e il tetto). Sotto di essi, sempre visibili, le **verifiche**.
- **La casa segue dal vivo.** Un attimo dopo ogni modifica, la casa viene ricostruita dallo schema, con gli stessi ID. **Ciò che l’involucro ha costruito è nascosto** mentre modifichi; **Modello costruito → Attenua costruito** lo mostra attenuato dietro lo schema, seguendo ogni modifica.
- **Fatto** (nella barra multifunzione o nella barra sopra la pianta, oppure <kbd>Tab</kbd>, <kbd>Esc</kbd>) esce dalla modalità di modifica e conserva tutto ciò che hai cambiato come **un solo passo di annullamento**. **Annulla** riporta la casa com’era, con gli stessi ID. Dentro la modalità di modifica, <kbd>Ctrl</kbd>+<kbd>Z</kbd> e <kbd>Ctrl</kbd>+<kbd>Y</kbd> tornano indietro e vanno avanti tra le tue modifiche.

## Forma

**Spostare un lato:** trascina un lato dell’impronta. Si aggancia agli assi della griglia, altrimenti ogni 10 cm. Oppure fai clic sul lato e digita di quanto spostarlo (positivo verso l’esterno). Lo spostamento si applica solo a quel piano; tieni premuto <kbd>Shift</kbd> mentre trascini, oppure premi *E sopra*, per applicarlo anche a tutti i piani superiori.

**Spostare parte di un lato:** fai <kbd>Alt</kbd>-clic su un lato dove deve dividersi (su un asse, altrimenti ogni 10 cm), dividilo ancora una volta e trascina la parte tra i due punti: si sposta solo quella parte, creando un gradino nell’impronta. *Lato intero* riporta al lato intero.

![Il lato sud diviso due volte e la parte centrale spinta verso l’interno di 1,50 m: un gradino al piano terra](shots/shell-step.webp)

**Come sotto:** un piano senza modifiche proprie assume quelle del piano sottostante (un’icona di collegamento sulla sua scheda). *Ripristina come sotto* restituisce il collegamento a un piano. Dove un piano arretra, la copertura lasciata sotto viene mostrata in verde come **terrazza**; dove sporge oltre il piano sottostante, in rosso come **sbalzo**.

**Aggiungi piano sopra** (nel pannello e nel gruppo *Piano* della scheda Involucro) crea un nuovo piano sopra il più alto dell’involucro, alto quanto esso, e vi copia la pianta di quel piano: l’impronta come sotto (ancora collegata: un lato spostato sotto con *E sopra* sposta anche questo), le sue linee con i loro riferimenti (a un asse, a un offset, a un lucchetto), i suoi locali come locali propri sulle stesse aree (con la stessa funzione, nome e obiettivo; i loro ID terminano con `_2`, `_3`…, la posizione del piano), i muri scelti tra di essi e la **scala**, che prosegue verso l’alto: la casa viene costruita con una scala dal piano inferiore che arriva sull’atrio copiato. Nomina i nuovi locali come preferisci; una linea spostata su un piano si sposta solo lì. Doppie altezze ed esigenze non vengono copiate. Il piano prende il nome da quello sottostante: *First floor* su *Ground floor*, *Second floor* su *First floor*, *Etaj 1* su *Parter*, *Etaj 3* su *Etaj 2*, *Level 4* su *Level 3*; un nome senza tale schema produce il nome che dà *Nuovo livello sopra* nel browser di progetto (*Level N*). Il passo Locali elenca i locali del piano mostrato e quelli non ancora dipinti, in modo che ogni nome compaia una volta sola. **Annulla** lo elimina insieme al resto; **Fatto** lo conserva nello stesso passo di annullamento. *Rimuovi piano superiore* toglie quello aggiunto in questa sessione.

![Aggiungi piano sopra: il piano terra copiato su un nuovo piano, il suo atrio, i locali e la scala che sale](shots/shell-add-storey.webp)

**Distanze esatte:** un lato selezionato mostra le sue **quote temporanee** rispetto all’asse o alla linea più vicina da ciascun lato. Fai clic su un valore e digita la distanza: il lato si sposta esattamente lì.

**Parametri:** digita una nuova *Larghezza* (*Width*) o *Profondità* (*Depth*); le tue modifiche seguono. **Modifica corpo…** apre il corpo nell’**Editor dei componenti** di Studio (il suo schizzo, i vincoli, i passi e i parametri). Un corpo conservato dentro l’involucro diventa prima una parte del progetto (*Shell 1 body*), in un solo passo di annullamento; *Termina parte* ti riporta all’involucro, letto di nuovo dalla parte.

![Il corpo dell’involucro nell’Editor delle parti: il suo schizzo completamente vincolato, i suoi parametri](shots/shell-body-part.webp)

**In 3D** il corpo è disegnato piano per piano, traslucido, con le linee dei locali come piani verticali e il piano che stai modificando più luminoso. In *Forma* vedi anche il **corpo stesso prima che venga tagliato**, in grigio-blu, con la sezione di ciascun piano in rosso alla sua quota di taglio in pianta, dove viene letta l’impronta; una sommità inclinata è disegnata intera.

![Il passo Forma in 3D: un corpo a due falde intero, le sezioni dei piani al suo interno alle rispettive quote di taglio](shots/shell-source-3d.webp)

Trascina una faccia di facciata in 3D: si sposta lungo la sua normale soltanto sulla fascia del proprio piano, agganciata come in pianta (<kbd>Shift</kbd> quando rilasci: questo piano e tutti quelli sopra). Fai <kbd>Alt</kbd>-clic su una faccia per dividerla come in pianta e trascina una sola parte.

![La faccia nord del piano terra divisa due volte in 3D e la sua parte centrale tirata fuori da sola](shots/shell-hand-3d.webp)

![La faccia sud del piano superiore tirata fuori di 1,50 m in 3D: il piano evidenziato, il suo sbalzo indicato nel pannello](shots/shell-3d.webp)

## Locali

Il piano è mostrato come **locali**: aree colorate con il loro nome, la loro superficie su questo piano e il loro obiettivo con ✓ o ✗. Un’area non ancora assegnata a un locale è tratteggiata in rosso e riporta *senza nome*.

- **Dividere un locale:** disegna una linea che lo attraversa. Vicino a un asse la linea prende l’asse; altrove è libera, sul modulo di 10 cm. Un’estremità che si ferma su un’altra linea forma una **T**, quindi una linea disegnata da muro a muro divide solo quel locale. Un tratto inclinato di oltre 15° rispetto a entrambi gli assi disegna una linea **diagonale**; una facciata inclinata produce aree poligonali, che funzionano come le altre.
- **Nominare un’area:** fai clic su di essa. Lì si apre un piccolo riquadro: la sua **funzione** (oppure *Scala*, *Spazio esterno*), un **nome** e una **superficie obiettivo**; *Nomina* crea il locale. Su un’area già nominata lo stesso riquadro ne modifica il locale, *Togli nome* la libera e l’elenco sottostante assegna l’area a un altro locale. Su un piano superiore, *Doppia altezza (vuoto)* apre l’area verso il locale sottostante (un foro nel solaio, con un parapetto intorno).
- **Unire aree:** trascina dall’interno di un’area dentro un’altra: diventano un unico locale, senza muro tra loro (due aree formano una L). Unendo due aree senza nome si apre il riquadro del nome per entrambe. Mentre trascini, Lapin mostra cosa accadrà: entrambe le aree si illuminano con **Unisci le aree** quando il trascinamento è iniziato dentro un’area ed è ormai ben dentro un’altra (anche vicino a una linea), e viene disegnata una linea quando è iniziato su una linea o fuori dall’impronta. Mentre trascini, Lapin mostra cosa accadrà: entrambe le aree si illuminano con **Unisci le aree** quando il trascinamento è iniziato dentro un’area ed è ormai ben dentro un’altra (anche vicino a una linea), e una linea quando è iniziato su una linea o fuori dall’impronta.
- **Spostare una linea:** fai clic per selezionarla, poi trascinala: si aggancia agli assi, altrimenti ogni 10 cm (su un asse mantiene l’asse e ne cambia l’offset). <kbd>Alt</kbd> durante il trascinamento la scollega; rilasciata su un asse, vi si vincola. *Elimina linea* (nel pannello o nel menu del confine) la rimuove.
- **Distanze esatte:** una linea selezionata mostra le sue **quote temporanee**, come in Revit: fino all’asse, alla linea o alla facciata più vicina da ogni lato, scelti per te. Fai clic su un valore e digitalo: la linea si sposta esattamente lì, mai arrotondata. Il **lucchetto** su una quota mantiene quella distanza per sempre: la linea ora segue quell’asse, quella linea o quella facciata (*1,50 dalla linea dell’atrio*, *0,90 dalla faccia nord*), quindi spostando quello si sposta anche la linea. Una linea mantenuta da una facciata segue la facciata propria di ciascun piano, anche dove un piano superiore arretra. Fai clic su un lucchetto chiuso per lasciare libera la linea dove si trova. Un ciclo chiuso (due linee che si seguono a vicenda) viene rifiutato e indicato per nome. Elimina una linea seguita da altre e queste restano dove sono, misurate rispetto a ciò che essa seguiva.

![La linea del bagno digitata a 1,37 dalla linea dell’atrio, con il lucchetto chiuso: d’ora in poi segue la linea dell’atrio](shots/shell-dims.webp)

![Una linea disegnata da una linea alla facciata: si ferma lì, a T](shots/shell-split.webp)

![Il riquadro del nome sopra un’area: funzione, nome e superficie obiettivo, e i locali a cui può essere assegnata](shots/shell-name-box.webp)

![Locali nominati e uniti: il soggiorno su due aree, ogni locale con la sua superficie e il suo obiettivo, un’area non ancora nominata tratteggiata, le esigenze verificate](shots/shell-rooms.webp)

**I muri tra i locali.** Un clic sulla linea tra due locali (o tra un locale e l’esterno) apre un piccolo menu: **Muro**, **Aperto (senza muro)**, **Vetro** (una facciata continua) e **Parapetto**. Tieni premuto <kbd>Shift</kbd> per applicare la scelta all’intero confine tra i due locali. *Muro* è il muro che Lapin determina automaticamente: un muro d’involucro sul contorno, strutturale su un asse, una tramezza altrove; *Tipo di muro* nel menu lo imposta manualmente. Un confine con una scelta propria è disegnato nel proprio stile con un pallino al centro.

![Il menu del confine al primo piano: un tratto vetrato e, con Shift, l’intero confine tra due locali](shots/shell-roles.webp)

![Su un piano diviso da una linea diagonale, un tratto di essa vetrato](shots/shell-roles-cut.webp)

![Una facciata est inclinata, una linea lungo x e una linea diagonale che si ferma su di essa: tre aree](shots/shell-cut.webp)

![L’estremità di una linea diagonale rilasciata sull’asse a x 6, poi il corpo spostato di mezzo metro](shots/shell-diagonal.webp)

![Costruito: il muro inclinato, la tramezza diagonale e un locale per area](shots/shell-cut-built.webp)

Uno **spazio esterno** (una terrazza, una loggia) resta fuori dal perimetro riscaldato; i muri d’involucro vi girano attorno. Il pannello elenca il programma: ogni locale con il suo colore e la sua superficie su questo piano rispetto al suo obiettivo.

**Avanzate.** Sotto la superficie, le linee sono **tagli** (*knives*, tagli verticali attraverso il corpo) e le aree sono formate da **celle**. *Mostra celle e linee* etichetta ogni cella con il suo ID (`2.A`: ciò che delimita il suo angolo sud-ovest, come le chiamano le righe `assign` dei notebook) ed elenca i tagli con i loro riferimenti: un asse (`B`), un asse e un offset (`B + 1.20`, segue l’asse), un valore del notebook (`B + hall_w`, Esegui tutto lo sposta) o libero (`5.40`). Lì si possono digitare il riferimento, l’offset o la posizione, i piani e le estremità di un taglio selezionato; un taglio tenuto da un lucchetto si legge `k1 + 1.50` o `N face − 0.90`. Una posizione data da un lucchetto è mantenuta esatta, anche fuori dal modulo di 10 cm se necessario, e le verifiche la elencano come informazione. Ci sono anche *Gli assi della griglia tagliano ogni piano* (gli assi tagliano automaticamente ciascun piano), *Nuovi tagli su ogni piano* e *Aggiungi un locale al programma* (un locale senza ancora un’area).

![Una linea sfalsata rispetto all’asse 2: la quota rispetto al suo asse è mostrata sotto la pianta](shots/shell-knife-offset.webp)

![Mostra celle e linee: gli ID delle celle e l’elenco dei tagli con i loro riferimenti](shots/shell-knives.webp)

Una volta che un locale ha delle celle, la costruzione posiziona porte e finestre per funzione, come fa lo [schema degli spazi](space-layout.md). Una scala nel programma viene costruita come scala.

## Verifiche e Migliora

Sotto i passi, sempre visibili, le **verifiche** mostrano ✓ o ✗ dopo ogni modifica: le esigenze, espresse come frasi (*Cucina accanto a Soggiorno*), la superficie obiettivo di ogni locale (netta, entro il 10 %), la scala nello stesso punto su ogni piano, i minimi indicativi di Lapin quando un locale scende al di sotto, le aree del piano non ancora nominate e, in un sottotetto, le sue aree per altezza libera.

- **Aggiungi un requisito…** sceglie due locali e la loro relazione: accanto a, aperto verso, separato da, ha una porta verso, sopra oppure rivolto verso un punto cardinale. La × accanto a un’esigenza la rimuove. Sotto **Avanzate**, le esigenze sono le righe testuali dello [schema degli spazi](space-layout.md#requisiti) (`kitchen ~ living`, `bed1 facade S`, `bath over bath`, una larghezza, una superficie).
- **Migliora** propone posizioni migliori per le linee disegnate libere e per quelle a un offset, avvicinandosi agli obiettivi, alle larghezze e alle proporzioni dei locali (restano ferme le linee su un asse, a un valore del notebook e i lati dell’impronta). Le linee che si sposterebbero sono elencate e disegnate tratteggiate in verde; *Accetta* le mantiene, *Scarta* le annulla.

## Sottotetti, tetti e doppie altezze

**Sottotetto.** Quando la sommità del corpo è inclinata sopra un piano, l’**altezza libera** di ogni cella viene letta dal corpo e le verifiche conteggiano la superficie del piano in tre fasce: a 2,20 m o più, tra 1,80 e 2,20 m, sotto 1,80 m. Questi sono valori indicativi di Lapin, non una norma: digita i tuoi limiti accanto ad essi (la freccia ripristina quelli di Lapin). La **superficie netta** di un locale esclude la fascia bassa e conta per intero la fascia intermedia (regola indicativa di Lapin; puoi impostare la quota di ciascuna fascia da 0 a 1). La sua etichetta, gli abachi e le quantità IFC (`NetFloorArea`, le fasce in `Lapin_SpaceClearHeightQuantities`) leggono quel numero. In Python: `.attic_counts(low=0, reduced=0.5)`.

![Un sottotetto sotto un corpo a due falde: le aree per altezza libera e l’area ovest aperta a doppia altezza](shots/shell-attic.webp)

## Aspetto

**Tetto.** Aspetto mostra il tetto proposto dalle falde inclinate del corpo (a una falda, a due falde o a padiglione, con la loro pendenza media); *Usa il tetto del corpo* lo scrive nelle regole dell’involucro, e la casa lo ottiene sul suo piano più alto.

![Il tetto proposto dal corpo](shots/shell-roof.webp)

**Stile.** Gli stili sono **schede**, ciascuna con un’immagine disegnata dalle proprie regole: **Moderno** (*Modern*), **Tradizionale** (*Traditional*: blocchi in laterizio intonacati, tetto a due falde, serramenti bianchi), **Mattoni** (*Brick*: mattoni faccia a vista, tetto a padiglione, serramenti marrone scuro) e quelli del progetto; *Predefiniti di Lapin* costruisce senza uno stile. Fai clic su una scheda e la casa viene costruita in quello stile. Sotto la scheda scelta compaiono tre campi: **Spessore muro** (i muri esterni; un muro stratificato mantiene gli strati, il nucleo assorbe la differenza), **Tetto** (piano con parapetto, a due falde, a padiglione, nessuno) e **Colore dei serramenti** (finestre e porte esterne). Modificandone uno si salva una copia dello stile propria del progetto, che prevale su quella di Lapin. I valori forniti da Lapin sono indicativi.

![Il passo Aspetto: gli stili come schede, Tradizionale scelto con i suoi tre campi](shots/shell-style-cards.webp)

**Avanzate → Modifica stili…** mostra e modifica per intero le regole di uno stile: i tipi di muro per ruolo, il solaio, le porte e le finestre per funzione, la scala, gli spazi esterni, il tetto.

![La finestra Stili di layout: il nome di uno stile e le sue regole](shots/shell-styles.webp)

Le regole sono scritte come nella costruzione di un notebook (vedi [Script Python](python.md)), per esempio:

```json
{ "types": { "shell": 0.38, "partition": 0.10 }, "slab": 0.2, "roof": { "kind": "hipped", "pitch": 35 } }
```

Le regole proprie dell’involucro prevalgono su quelle del suo stile, chiave per chiave. Un locale può portare uno stile proprio sulla sua riga del programma (`living = room Living 25 style=glazed-south`).

**Moderno** (*Modern*), lo stile proprio di Lapin (indicato come *incorporato*), costruisce gli stessi locali come una casa contemporanea: tetto piano dietro un parapetto da 0,60 m, blocchi termici da 380 mm con intonaco chiaro, soggiorno vetrato da pavimento a soffitto con vetrate scorrevoli panoramiche verso sud, finestre alte e strette nelle camere e negli studi, pareti esterne di una doppia altezza in vetro, terrazze con parapetti in vetro, portoncino d’ingresso in rovere sotto una pensilina piana, serramenti antracite. Per modificarlo, salvalo in *Modifica stili…* (la copia del progetto prevale) o con un altro nome; in un notebook, `casa.style("Modern")`. Dimensioni e proporzioni sono indicative.

![Una casa costruita dall’involucro in stile Moderno: tetto piano dietro un parapetto, soggiorno vetrato verso il giardino, doppia altezza vetrata, parapetti in vetro sulla terrazza](shots/shell-modern.webp)

## In un notebook

Una **cella layout** di un notebook può essere disegnata a partire dall’involucro. La sua prima riga lo nomina e la cella contiene solo ciò che aggiunge: locali, quali celle occupano, esigenze e ruoli. I tagli restano dell’involucro.

```
shell: Shell 1
living  = room Living 50 "Living room"
kitchen = room Kitchen 25
assign L1 living: 1.A, 1.B
assign L1 kitchen: 2.A
need kitchen ~ living
```

`assign` indica un piano (il suo nome, oppure `L1`, `L2`… a partire dal piano più basso dell’involucro), un locale e le sue celle. La cella è disegnata in sola lettura; *Modifica involucro* accanto ad essa apre la modalità di modifica dell’involucro. Un taglio a un valore del notebook (`hall_w`) prende il numero del notebook con Esegui tutto. Costruendo la cella si scrivono i suoi locali e le sue esigenze nell’involucro e si costruisce l’involucro, con gli stessi ID: l’involucro è il collegamento tra il progetto e il notebook.

![Una cella layout di un notebook disegnata dall’involucro, con i suoi locali assegnati dalle righe assign](shots/shell-notebook.webp)

Nel codice, `style("Brick house", roof={"pitch": 30})` crea uno stile del progetto con una modifica locale, e `lapin.styles.save(name, rules)` ne salva uno.

Anche i riferimenti e le quote delle linee sono in Python: `body.knife("x", ref="k1", offset=1.5)` (a 1,50 da un’altra linea), `body.knife("y", ref="face:N", offset=-0.9)` (a 0,90 all’interno della faccia nord di ogni piano), `body.dims("k2", "Ground floor")` (le quote temporanee come dati), `body.set_dim("k2", to="k1", value=1.37)`, `body.lock("k2", to="k1")` e `body.unlock("k2")`.

**Seguire lo script mentre costruisce.** In un notebook Python, `body.show("knives")` (oppure `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) apre l’involucro nella finestra così come lo mostra la modalità di modifica, su quel passo e su quel piano, e continua a seguirlo: ogni modifica fatta dalle celle successive viene disegnata automaticamente in pianta, in 3D e nel pannello. I vecchi nomi dei passi aprono i nuovi passi: `body` apre Forma, `knives` apre Locali con celle e linee mostrate, `rooms` e `roles` aprono Locali, `style` e `roof` aprono Aspetto. Il pannello indica *Seguendo lo script*; <kbd>Esc</kbd> o **Fatto** ne esce e non applica nulla. Se modifichi l’involucro di persona mentre sta seguendo, le tue modifiche restano e smette di seguire finché non premi Fatto o Annulla.

![L’involucro seguito mentre uno script lo taglia: il taglio creato dallo script si disegna da solo](shots/shell-show.webp)

![Il passo Forma in 3D: la sezione del corpo di ciascun piano alla sua quota di taglio, i tagli su ogni piano](shots/shell-show-3d.webp)

## La casa costruita

L’involucro costruisce muri sulle proprie impronte e sui propri tagli (su un asse un muro strutturale, altrove una tramezza), un solaio su ogni piano e un locale per cella, attraverso la stessa costruzione dello [schema degli spazi](space-layout.md). Ricostruito di nuovo, ogni elemento mantiene il proprio ID; quando nulla è cambiato, nulla viene ricostruito.

![Costruito: muri sull’impronta e sui tagli, un locale per cella](shots/shell-built.webp)

**Un unico gruppo, modificato tramite l’involucro.** Tutto ciò che l’involucro costruisce (muri, solai, locali, porte, finestre, scale, tetti, il solaio e i parapetti di una terrazza) forma un unico gruppo, intitolato come l’involucro, lo stesso gruppo a ogni costruzione. Un clic su qualsiasi parte seleziona il gruppo; fai **doppio clic** su di esso (oppure selezionalo e premi <kbd>Tab</kbd>, o usa di nuovo lo strumento) per tornare in modalità di modifica. I suoi elementi si modificano soltanto tramite l’involucro: spostarne, rinominarne, cambiarne il tipo o eliminarne uno viene rifiutato con un messaggio che dice dove andare (doppio clic sulla casa, oppure Esplodi). Clic destro → **Modifica gruppo** permette comunque di selezionarli uno per uno per leggerne le proprietà; ciascuno sa per cosa è stato costruito: un muro il proprio taglio o lato, un locale le proprie celle. Una copia di uno di essi è un tuo elemento normale.

**Esplodi.** Clic destro → **Esplodi** (oppure *Esplodi* nelle proprietà del gruppo) trasforma i suoi elementi in normali elementi di Lapin senza alcun legame con l’involucro, in un solo passo di annullamento, dopo conferma. L’involucro resta nel progetto, non costruito: ricostruirlo crea nuovi elementi in un nuovo gruppo, quindi sposta o elimina prima quelli esplosi (altrimenti starebbero dove vanno i nuovi). Eliminare l’involucro lascia allo stesso modo i suoi elementi come normali. L’esportazione IFC scrive sempre gli elementi dell’involucro come elementi normali: nessun gruppo e nulla dell’involucro.

![Il gruppo dell’involucro selezionato: Modifica involucro, Modifica gruppo ed Esplodi nelle sue proprietà](shots/shell-group.webp)

**Progetti più vecchi.** Un involucro costruito prima di questa regola può contenere muri che avevi spostato a mano. La prima volta che apri la sua modalità di modifica, vengono accolti così come sono: un taglio va esattamente dov’è il suo muro, un lato viene spinto fino al suo muro, e un muro spostato fuori da un asse, o qualsiasi altra cosa cambiata a mano, viene conservata com’è. Non viene chiesto nulla e la casa si costruisce allo stesso modo.

## Cosa non c’è ancora

- Migliora (Adatta) su una cella layout disegnata da un involucro viene rifiutato: usa Migliora nella modalità di modifica dell’involucro oppure `.adjust()`.
- Il menu del confine è solo in pianta; in 3D i confini sono disegnati ma non cliccabili.
- In 3D una faccia si sposta solo sulla fascia del proprio piano (o con <kbd>Shift</kbd>, questo piano e quelli sopra); non si trascinano insieme le facce di più piani.

In Python, `lapin.shell.get("Shell 1")` legge le impronte, i tagli e le celle per piano; `.knife("x", axis="B", offset=1.2)` aggiunge un taglio, `.inputs(hall_w=1.5)` fornisce i valori del notebook e `.room("living", "Living", 28)` e `.assign("Ground floor", ["1.A", "1.B"], "living")` assegnano celle a un locale, `.needs("kitchen ~ living")` imposta le esigenze, `.build()` lo costruisce, e `lapin.layout_from_shell("Shell 1")` restituisce il testo dello schema degli spazi da cui l’involucro costruisce; vedi [Script Python](python.md).
