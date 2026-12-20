---
title: Grafica dei materiali
order: 91
summary: Imposta come ogni materiale viene tratteggiato, campito e contornato in sezione, in pianta e in prospetto, in scala reale e per scala; scegli, modifica e condividi gli standard dei materiali; set di grafica per stile di vista; motivi di retino disegnati da te.
---

Un disegno vale quanto il modo in cui appaiono i suoi materiali. Ogni materiale stabilisce come viene disegnato, e uno **standard dei materiali** lo stabilisce per tutti i materiali che non dicono nulla: il retino del mattone, la puntinatura del calcestruzzo, le volute dell’isolante. Puoi impostare tutto a mano, scegliere uno standard o fare entrambe le cose.

## I tre tipi di vista

Ogni materiale ha la propria grafica tre volte, in **Gestisci → Materiali → Grafica 2D**:

- **Taglio (sezione)**: ciò che mostrano una sezione e gli strati tagliati di un muro o di un solaio ovunque.
- **Taglio (pianta)**: lo stesso in una pianta. Parte da quello della sezione e cambia solo i campi che imposti.
- **Prospetto**: le facce che un prospetto o una sezione vedono oltre il taglio.

![La grafica di un materiale: i tre tipi di vista, l’anteprima e il retino](shots/material-graphics-hatch.webp)

Ciò che lasci non impostato viene dallo standard del materiale, poi dal suo nome, come prima. Un campo che imposti ha l’etichetta in grassetto e una freccia per riportarlo al valore predefinito; il valore predefinito compare come testo grigio nel campo.

![Un tipo di muro tagliato in sezione: mattone tratteggiato a 0,35 mm, un secondo motivo sotto di esso](shots/material-graphics-section.webp)

## Retino

- **Motivo**, **Scala** e **Angolo**. **Allinea**: *Con l’elemento* (in pianta il retino ruota con ogni muro: un muro a 30° ha le sue linee a 45° a 75°, i suoi corsi seguono il muro, e i retini degli strati proseguono da uno strato al successivo), *Fisso alla vista* (il retino mantiene il proprio angolo sul foglio qualunque sia quello del muro, e prosegue da un elemento al successivo) oppure *Ogni strato* (inizia su ogni fascia, lungo il suo bordo più lungo). Con *Ogni strato*, **Inizia su** sceglie da quale lato trasversale dello strato iniziare: il **Bordo più lungo** della fascia (come prima), la **Faccia esterna** (il lato rivolto verso il primo strato dell’elemento: l’esterno di un muro, l’estradosso di un solaio o di un tetto) oppure la **Faccia interna**. Il motivo parte quindi da quella faccia verso l’interno dello strato, così un motivo di blocchi a dimensione reale il cui corso è alto quanto è spesso lo strato lo riempie esattamente, un corso per strato, sia in pianta sia in sezione. Uno strato senza un altro strato accanto nella vista (un muro monostrato) inizia sul suo bordo più lungo. L’**Angolo** lo ruota ulteriormente. Un progetto creato da novembre 2026 in poi allinea con l’elemento salvo diversa impostazione del materiale; un progetto salvato prima mantiene i retini fissi alla vista, come li disegnava, finché non imposti un materiale su *Con l’elemento*. Solai, pilastri e tutto ciò che sta in una sezione non hanno un asse nella vista e disegnano *Con l’elemento* come *Fisso alla vista*; il retino di un muro curvo segue la sua corda.
- **Isolante** (il motivo BATT) è il simbolo a soffietto della lana minerale: una catena di gocce, una con la testa arrotondata contro una faccia dello strato, la successiva contro l’altra faccia. Le teste su ciascuna faccia si toccano tra loro, e i due lati dritti di ogni goccia attraversano lo strato fino a una punta acuta dove si incontrano le due teste sulla faccia opposta, così i lati formano uno zigzag di coppie parallele. Le teste sono larghe 0,4 volte lo strato, e la larghezza delle volute viene regolata affinché un numero intero di volute riempia lo strato da un’estremità all’altra, senza mezze volute alle estremità. Vengono disegnate solo volute intere. Dove gli strati dello stesso isolante e dello stesso spessore di due muri si incontrano in un angolo (a smusso o di testa, da una leggera piega fino a un angolo acuto di 45°), il soffietto gira attorno all’angolo in modo continuo: la catena di ciascun muro arriva fino all’angolo interno, e le volute vi ruotano attorno, con le punte verso l’angolo interno e le teste contro le facce esterne, i lati di ogni voluta paralleli a quelli delle adiacenti. A un angolo retto è una sola voluta sulla diagonale, con la testa che riempie l’angolo esterno. Dove uno strato è interrotto da un’apertura, termina libero, incontra un altro muro a T, oppure incontra uno strato di spessore diverso o un angolo più acuto, la catena termina su una voluta intera il più vicino possibile all’estremità. In pianta corre lungo l’asse proprio di ciascun muro, a qualsiasi angolo e attorno a un muro curvo (le teste seguono l’arco), tra le facce dello strato qualunque sia il taglio delle sue estremità. La prima testa poggia contro la faccia sinistra dello strato, guardando dall’inizio del muro (su una fascia isolata, la sua faccia superiore, o quella sinistra quando corre verso l’alto della pagina); un **angolo** del retino di 180° la sposta sull’altra faccia (a un angolo la svolta decide su quale faccia poggiano le teste), e la **scala** del retino rende le volute più larghe (fino a 1,15) o più strette (fino a 0,5). In IFC viene scritto come il tratteggio a linee più vicino, denominato BATT, che Lapin rilegge all’importazione.
- **Altri motivi per isolante** possono essere scelti nell’elenco dei retini (nessuno è assegnato dal nome di un materiale; la lana minerale resta BATT, EPS, XPS e PIR restano RIGID): FOAMBOARD (una griglia di cerchi), REFLECTIVE (file di zigzag), BLANKET (un fitto reticolo a losanghe), FIBERGLASS (file di squame), BLOWNIN (a nido d’ape), RIGIDFOAM (quadrati arrotondati con piccoli rombi agli angoli), ACOUSTIC (file intrecciate di ovali appuntiti), RIGIDFIBER (fasce di linee che si incrociano ad angoli acuti) e COTTONFIBER (un reticolo di lenti allungate). La loro scala ne imposta la dimensione, come per qualsiasi retino. I cerchi di FOAMBOARD e i quadrati e rombi di RIGIDFOAM sono disegnati interi o omessi dove termina uno strato, mai tagliati a metà.
- **Colore**: automatico usa il colore della categoria.
- **Spessore, mm**: la larghezza delle linee del retino su carta, dalla serie ISO (0,13, 0,18, 0,25, 0,35, 0,5, 0,7, 1,0) o qualsiasi valore da 0,05 a 5. Prevale su **Penna**.
- **Tipo di linea**: continua, tratteggiata, punteggiata o una tua; **predefinito** rimuove il tipo di linea proprio del materiale.
- **Opacità** e **Mezzitoni**: il retino con un tono più chiaro, come sfondo.

![Ogni strato, iniziato sulla faccia esterna](shots/material-graphics-layer-face.webp)

![Un muro in blocchi in sezione: un corso di blocchi attraverso lo strato, dalla sua faccia esterna](shots/material-graphics-layer-face-section.webp)

![Lo sfondo: campitura e un secondo motivo](shots/material-graphics-background.webp)

## Sfondo, contorno e separatori

- **Campitura**: *nessuna*, il *colore del materiale* o un colore a tua scelta, con la sua **opacità**. Una campitura senza retino è una tinta piatta.
- **Secondo motivo**: un retino sotto il primo, con la propria scala, angolo, colore e spessore, come i motivi di sfondo e primo piano di Revit.
- **Contorno di taglio** e **Linee di separazione**: il colore, lo spessore e il tipo di linea attorno a un elemento tagliato e della linea tra due strati. Dove due materiali si incontrano ed entrambi impostano uno spessore, vince il più pesante.

![Il contorno di taglio e le linee di separazione](shots/material-graphics-lines.webp)

L’**anteprima** in alto disegna il materiale tra due vicini lisci (**Striscia**) o come una fascia tra strati (**Fascia**), alla scala che scegli, con lo stesso codice di una vista.

![L’anteprima, a 1:50](shots/material-graphics-preview.webp)

## Più materiali e copia

Spunta le caselle accanto a più materiali e **le modifiche si applicano a tutti**, in un solo passo di annullamento. **Copia grafica da…** copia la grafica propria di un altro materiale (sezione, pianta e prospetto) sul materiale selezionato o su quelli spuntati.

![Due materiali spuntati: una modifica va a entrambi](shots/material-multi.webp)

![Copia grafica da un altro materiale](shots/material-copy-graphics.webp)

Lo stesso editor si apre accanto al campione di retino di uno strato in **Tipi di muro** e **Tipi di solaio**, così puoi modificare un materiale proprio dove lo scegli.

![L’editor della grafica accanto al campione di uno strato](shots/layer-swatch-graphics.webp)

## Dimensione reale e motivi da disegno

Un motivo è in millimetri su **carta** (*Da disegno*: la stessa spaziatura a ogni scala, come per il taglio di una sezione) oppure in millimetri **reali** (*Dimensione reale*: un corso di mattoni è alto 63 mm a 1:20, 1:50 e 1:100, quindi diventa più fitto man mano che la scala si rimpicciolisce). **Unità** nella grafica del materiale sceglie; *proprie del motivo* segue il motivo. In dimensione reale, **Scala** 1 è la misura reale dell’oggetto, 2 è grande il doppio.

Quindi un retino che deve mantenere la propria proporzione rispetto al disegno quando cambia la scala della vista (impostato a 1:50, lo stesso motivo sull’oggetto a 1:100 e a 1:10) è un retino a **Dimensione reale**; uno **Da disegno** mantiene invece il proprio aspetto su carta, con la stessa spaziatura in millimetri a ogni scala. Un retino che disegni tu stesso (**Disegno → Retino**) ha le stesse **Unità** nelle sue proprietà: sceglierne un’altra lo mantiene identico alla scala della vista in cui si trova (scala 1 in unità da disegno a 1:50 diventa 50 in dimensione reale), e da quel momento segue la scala come hai scelto.

Lapin include motivi a dimensione reale: mattoni faccia a vista in tre formati (240 × 63, 240 × 71 e 215 × 65), blocchi, piastrelle da 300 e 600 mm, doghe, pietra, tegole e una copertura metallica a doppia aggraffatura. Le facciate e le finiture a pavimento di un nuovo progetto li prendono dai nomi dei materiali; un progetto creato prima conserva i retini da disegno che aveva.

**Spaziatura min. retino** (**Impostazioni vista**, **Gestisci → Stili di vista**) evita che un retino a dimensione reale diventi una macchia d’inchiostro: le linee più vicine di questo valore su carta (predefinito 0,7 mm) non vengono disegnate, e l’area appare come un contorno con una campitura uniforme. 0 disegna tutte le linee.

### Origine del retino

Un motivo a dimensione reale inizia i suoi corsi alla base dell’elemento, così i mattoni di un muro proseguono in quello successivo. Per farli iniziare altrove, seleziona l’elemento: **Origine del tratteggio** nel pannello delle proprietà (la sua scheda **2D / Vista**) accetta due lunghezze, lungo l’elemento e verso l’alto dalla sua base, e **automatica** è la base.

![La riga Origine del retino nel pannello delle proprietà](shots/hatch-origin-panel.webp)

In una pianta, in un prospetto o in una sezione, un elemento selezionato mostra anche una **maniglia dell’origine del retino**: trascinala dove deve iniziare un corso.

L’origine sposta anche il retino di taglio in pianta: lungo l’asse di un muro quando il suo retino corre con l’elemento e, quando il retino è *Fisso alla vista*, dal punto mostrato dalla maniglia (lungo l’asse e alla sua sinistra per un muro o una trave, a destra e in alto dall’angolo più in basso a sinistra per un pilastro o un solaio), così un motivo personalizzato si allinea con l’elemento anziché con l’origine del disegno. In una sezione, e per un solaio o un pilastro in pianta, lo stesso vale per un retino *Con l’elemento*, che lì è posato dalla vista: ogni strato dell’elemento si sposta con l’origine, anche i tuoi motivi. Un retino su *Ogni strato* si sposta lungo lo strato a partire dall’origine e resta sul proprio bordo o faccia attraverso lo strato. Senza un’origine il retino viene disegnato come prima.

Anche un locale ne ha una, per il retino della finitura del pavimento in pianta: a destra e in alto dall’angolo più in basso a sinistra del suo contorno, con **All'angolo** per far iniziare le piastrelle al suo angolo (vedi [Locali](rooms.md#room-finishes)).

![La maniglia dell’origine del retino su un muro selezionato](shots/hatch-origin-grip.webp)

## Per scala

Un disegno a 1:200 non deve avere lo stesso aspetto di uno a 1:20. **Per scala** in fondo alla grafica contiene dei passaggi; ciascuno è un intervallo (*da 1:*, *a 1:*) e i campi che modifica. Vince il primo passaggio che copre la scala della vista e modifica solo i campi che imposta. **Semplifica alle scale piccole** aggiunge due passaggi da modificare (campitura grigia piatta da 1:100, tinta unita da 1:200). L’occhio su un passaggio mostra l’anteprima alla sua scala. Per tenere distinte le linee del nucleo e del rivestimento di un tipo di muro, qualunque siano i loro materiali, uno strato del tipo ha le proprie **Penne per scala** in [Tipi di muro](walls.md#wall-types).

![Passaggi per scala](shots/material-graphics-steps.webp)

### Taglio a scala ridotta

Per un’intera vista, **Taglio a scala piccola** in **Impostazioni vista** (e in ogni stile in **Stili di vista**) sceglie come si disegnano gli elementi tagliati a partire da una scala (**da 1:**, predefinito 1:200):

- **Come il materiale**: non cambia nulla.
- **Pieno**: ogni elemento è un’unica area in un solo colore.
- **Solo contorno**: nessun retino, nessuna campitura, solo il contorno dell’elemento.
- **Solo nucleo**: lo strato del nucleo campito, gli altri strati vuoti, tutte le linee conservate.

![Impostazioni della vista: spaziatura minima del retino, taglio a scala ridotta e set di grafica dei materiali](shots/view-material-graphics.webp)

![Lo stesso in Stili di vista](shots/view-styles-material-graphics.webp)

## Standard dei materiali

Uno standard è un elenco di regole, ciascuna delle quali abbina nomi di materiali (in più lingue, o una categoria) e assegna una grafica. **Gestisci → Standard dei materiali…** (anche **Materiali → Standard dei materiali…**) li elenca. La descrizione di uno standard mostra la sua prima riga; **Altre info** apre il resto. Aperta da **Materiali** o da **Standard di disegno → Materiali**, la finestra ha **Torna a Materiali** (sul materiale su cui eri) o **Torna a Standard di disegno** accanto al titolo e, come Materiali, può essere ridimensionata dall’angolo in basso a destra.

![Gli standard: quello di Lapin e quattro norme](shots/material-standards.webp)

- **Integrati:** *Lapin* (1.2, l’aspetto predefinito, che legge anche i nomi italiani ed evita che asfalto e appoggi in elastomeri denominati in italiano, spagnolo, francese, tedesco, portoghese o polacco vengano disegnati come una membrana o come calcestruzzo; 1.0 è ciò che mantengono i progetti creati prima del 18.11.2026), *ISO 128-50*, *DIN 1356*, *România (SR ISO 128-50)* e *BS 8888 / BS 1192*. Le norme sono ricavate da Lapin dai loro principi generali e contrassegnate come **Indicativo**: controllale rispetto alla norma che i tuoi disegni devono rispettare. Uno standard non viene mai scelto automaticamente in base alla tua lingua o al tuo paese.
- **Scegli a un nuovo progetto:** **Standard dei materiali** nella schermata iniziale e in **Preferenze → Lingua e nuovi progetti → Nuovi progetti** per ogni nuovo progetto. Un progetto creato prima disegna come faceva.

![Scelta dello standard nella schermata iniziale](shots/material-standard-start.webp)

![Nelle Preferenze](shots/preferences-material-standard.webp)

- **Applica…** mostra un’anteprima: per ogni materiale l’aspetto in taglio, in pianta e in prospetto prima e dopo. Senza **Sovrascrivi la grafica impostata a mano**, un materiale con una propria grafica la mantiene e lo standard assegna solo i materiali che non ne hanno alcuna. **Mostra solo ciò che cambia** nasconde il resto. Un solo passo di annullamento annulla tutto.

![Applicazione di uno standard, con la sua anteprima](shots/material-standard-apply.webp)

- **Duplica** uno standard integrato per modificarlo (quelli integrati sono di sola lettura). L’editor elenca le regole (vince la prima che corrisponde; trascina, sposta su o giù, duplica, rimuovi), ciascuna con i nomi per lingua, un filtro di categoria e la grafica che assegna, con gli stessi campi di un materiale. Uno standard porta anche i propri motivi **.pat**.

![Le regole di uno standard](shots/material-standard-editor.webp)

- **Salva la grafica del progetto come standard…** crea uno standard da ciò che hai impostato a mano sui materiali del progetto.

![Salvataggio della grafica del progetto come standard](shots/material-standard-from-project.webp)

- **Esporta** e **Importa…** trasferiscono uno standard come file; il file **.lapinstandards** lo porta con gli altri standard dello studio.
- **Dal negozio**: cerca nel catalogo per paese e norma; **Anteprima** disegna la sua tavola di riferimento, **Installa** lo conserva su questo computer, **Aggiorna** prende una versione più recente (il progetto non cambia finché non lo usi), **Usalo** lo porta nel progetto e apre l’anteprima. **Pubblica nello store…** nell’editor di uno standard salva i file e apre la pagina autore.

![La scheda dello store](shots/material-standard-store.webp)

## Set di grafica per stile di vista

Un **set di grafica dei materiali** stabilisce come i materiali si disegnano nelle viste che lo adottano, prevalendo su ciò che dicono i materiali stessi: calcestruzzo grigio pieno in una vista strutturale, finiture senza retino, isolante a mezzitoni. **Gestisci → Set di grafica dei materiali** li elenca. *Structure* e *MEP* sono integrati; crea i tuoi con **Nuovo set**, **Importa…**, **Rinomina**, duplica, esporta o elimina.

![I set di grafica dei materiali](shots/material-graphics-sets.webp)

Ogni voce abbina un materiale, un’espressione sul nome o una categoria e assegna la grafica per i tre tipi di vista; vince la voce più specifica. Uno stile di vista indica il proprio set (**Grafica dei materiali** in **Stili di vista**), e una vista può indicarne un altro o *nessuno* (**Impostazioni vista**). Gli stili Structural e MEP dei nuovi progetti usano *Structure* e *MEP*.

## Sottocategorie e filtri in Visibilità / Grafica

In **Visibilità / Grafica**, apri una categoria (un muro) per vederne le **sottocategorie**: nucleo, finiture, isolante, membrane e altri strati. Ciascuna ha **Colore linea**, **Spessore linea**, **Campitura**, **Retino di taglio** e **Mezzitoni**, così una vista può disegnare le finiture senza retino o l’isolante più chiaro.

![Le sottocategorie di un muro con la loro grafica](shots/vg-subcategory-graphics.webp)

Nella scheda **Filtri**, un filtro imposta anche **Retino di taglio**, **Riempimento di taglio**, **Colore retino**, **Mezzitoni del retino**, **Linea di taglio** e, per i prospetti, **Retino di superficie** e **Riempimento di superficie**. Il primo filtro nell’elenco che seleziona un elemento assegna ciascun campo.

![Un filtro che modifica retino e campitura](shots/vg-filter-hatch.webp)

Vince il livello più forte: quello proprio dell’elemento, i filtri della vista, la sottocategoria, il set di grafica della vista, il taglio a scala ridotta, lo strato del tipo di muro o solaio (le sue [penne per scala](walls.md#wall-types)), il passaggio per scala del materiale, il materiale, poi lo standard.

Per cambiare il retino di un solo elemento in una sola vista (la scala del retino di una fondazione continua, la rimozione del retino di un prospetto), selezionalo e usa **Grafica in questa vista…** (clic destro, oppure Proprietà → **Grafica nella vista**): è il livello più forte di tutti. Vedi [Grafica in questa vista](views.md#graphics-in-this-view).

## Motivi di retino

**Gestisci → Motivi di retino** elenca i motivi integrati, quelli di **Questo progetto** e **I miei motivi**. Oltre a **Importa .pat** ed **Esporta .pat**, **Nuovo motivo** ne crea uno dai suoi numeri: una famiglia di linee ha un **Angolo**, un’**Origine** (x, y), un **Delta** (x, y: lo scostamento della linea successiva) e dei **Tratti** (**+ Tratto**, **+ Spazio**, **+ Punto**); **Aggiungi una famiglia** ne incrocia un’altra. L’anteprima e la spaziatura reale si aggiornano mentre scrivi, e **Unità** e **Scala** stabiliscono come viene posato. **Crea motivo** lo salva; rinominare un motivo lo aggiorna in ogni materiale, standard, set e filtro che lo richiama. Un motivo in uso non viene eliminato senza conferma.

![Un motivo creato dai suoi numeri](shots/hatch-patterns-family.webp)

Fai clic sul nome di un motivo per aprirlo. I motivi di **Questo progetto** si modificano direttamente sul posto: cambia angolo, origine, delta e tratti, nome, descrizione o unità, poi **Salva**. Quelli integrati sono fissi (i loro campi sono disattivati); per modificarne uno, usalo come base per crearne uno tuo:

- **Duplica** (qualsiasi motivo con linee o un tassello, integrato o tuo) apre un nuovo motivo che parte come copia di quello, chiamato *NOME-COPY*; modificalo, poi **Crea motivo**. Prima di allora non viene salvato nulla.
- **Nuovo motivo → Parti da** fa lo stesso dall’elenco: scegli il motivo da cui partire, oppure *Vuoto* per una sola linea a 45°.

![Un nuovo motivo creato a partire da uno integrato](shots/hatch-patterns-start-from.webp)

**Elimina** (nell’editor, o il cestino accanto a un motivo del progetto nell’elenco) rimuove un motivo del progetto, dopo conferma. Un motivo in uso indica in quanti posti è richiamato: se lo elimini comunque, materiali, standard e set perdono quel retino, e i retini disegnati prendono le linee a 45° (*LINES45*); gli elementi stessi restano invariati e **Annulla** riporta tutto indietro in un solo passo. I motivi integrati non possono essere eliminati.

### Salva come motivo di retino

Disegna il motivo con linee, polilinee, archi e cerchi in una vista qualsiasi (un apparecchio murario, una fuga di piastrelle), selezionali e scegli **Disegno → Campitura → Salva come motivo di retino** (oppure digita **SAVEHATCH**). Fai clic su due angoli per la cella (oppure <kbd>Enter</kbd> per i limiti del disegno), quindi dagli un nome e scegli le unità **Da disegno** o **Dimensione reale**.

![Salvataggio di linee disegnate come motivo di retino](shots/save-hatch.webp)

Le linee dritte e i punti che si ripetono lungo la cella diventano famiglie di linee esatte, che un file **.pat** può portare verso un altro programma. Gli archi e i cerchi creano un motivo a tassello, che Lapin disegna, il DXF porta come linee e l’IFC come il tratteggio più vicino.

![Il motivo è nel progetto](shots/save-hatch-result.webp)

**Apri nell’editor** lo mostra, con le sue famiglie.

![Il motivo salvato nell’elenco](shots/hatch-patterns-saved.webp)

Vedi anche [Materiali, texture e retini](materials.md), [Sezioni, prospetti e 3D](views.md) e [Disegno 2D](drafting.md).
