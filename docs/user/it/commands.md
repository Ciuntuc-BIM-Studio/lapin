---
title: Comandi e parole della riga di comando
order: 81
summary: Un unico insieme di comandi di disegno e modellazione, digitati con i nomi di AutoCAD o di Rhino, avviati da Disegno o da Studio, uguali in ogni vista.
---

## Un unico insieme di comandi

Disegnare in Lapin usa un unico insieme di comandi, che tu disegni una pianta, schizzi su una faccia in 3D o definisca una parte. **Disegno** e **Studio** avviano gli stessi comandi: **Linea** della scheda Disegno, **Linea** della scheda Studio, <kbd>L</kbd>, **LINE** e **Line** di Rhino sono la stessa cosa. Disegna con i pulsanti oppure digita una parola sulla riga di comando e premi <kbd>Enter</kbd>.

I nomi di Rhino sono **alias** accanto a quelli di AutoCAD: non sostituiscono mai una parola che già digiti. <kbd>L</kbd> è sempre Linea e <kbd>A</kbd> è sempre Arco, e le parole che hai assegnato ai tuoi comandi (**File → Preferenze → Scorciatoie**) vengono mantenute. La tabella sotto elenca ogni comando con le sue parole; digitane una qualsiasi, in maiuscolo o in minuscolo.

<!-- commands -->

**Spingi/Tira** risponde alla parola **PushPull** (ed è <kbd>PU</kbd> della scheda Studio). Le **Booleane** agiscono sulla selezione: con solidi Studio selezionati, **BooleanUnion**, **BooleanDifference** e **BooleanIntersection** (oppure **UNION**, **SUBTRACT**, **INTERSECT**) creano la booleana parametrica di Studio, con il primo solido come obiettivo; con forme disegnate selezionate, in una vista, sommano, sottraggono e intersecano le forme.

## Aiuto sulla riga di comando

Digita **HELP** e premi <kbd>Enter</kbd>: chiede quale comando, e tu digiti la sua parola (una qualsiasi delle sue parole, anche quelle di Rhino, come `Sweep1`) e premi <kbd>Enter</kbd>. Scrive quindi le parole del comando, dove viene eseguito e cosa chiede, una richiesta dopo l’altra. <kbd>Enter</kbd> senza alcuna parola elenca ogni comando con le sue parole. `?loft` lo fa in un colpo solo. Le parole sono le stesse che la riga di comando suggerisce mentre digiti: il suggerimento per un comando mostra le altre sue parole e il tasto del suo pulsante.

![HELP Sweep1 nella cronologia dei comandi: le parole del comando, dove si esegue, cosa chiede](shots/commands-help.webp)

## La scheda Studio e la scheda Disegno

Il gruppo **Disegno** della scheda **Studio** avvia i comandi sopra:

- **Linea**, **Rettangolo**, **Cerchio**, **Offset** e **Polilinea**, l’**Arco per 3 punti**, e **Taglia**, **Estendi** e **Raccorda** sotto **Modifiche dello schizzo**, nella vista davanti a te: in una pianta, una sezione o un prospetto sono i comandi della scheda Disegno, che disegnano in quella vista; su un piano di lavoro in 3D disegnano su di esso.
- **Inserimento diretto**, un pulsante accanto a essi, è l’interruttore tra disegnarli alla maniera di SketchUp e come comandi CAD ([sotto](#inserimento-diretto)). Attivo nella vista 3D, i pulsanti Linea, Rettangolo, Cerchio e Offset disegnano direttamente sulla faccia sotto il cursore, come in SketchUp ([Schizzare in 3D](studio.md#sketching-in-3d)).
- I loro tasti, <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KA</kbd> e <kbd>KO</kbd>, restano invariati.

## Inserimento diretto

**Inserimento diretto** è un interruttore sugli stessi comandi, non altri strumenti: **Studio → Disegno → Inserimento diretto**, e un pulsante sul chip del piano di lavoro e sul chip di uno strumento che disegna in 3D. Viene conservato su questo computer: attivo per la vista 3D e disattivato per le viste 2D finché non lo cambi (l’interruttore davanti a te è quello della vista in cui ti trovi).

- **Attivo, nella vista 3D**, Linea, Rettangolo, Cerchio e Offset (da una scheda o dall’altra, digitati come `L`, `REC`, `C`, `O` o `LINE`, oppure con <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KO</kbd>) disegnano alla maniera di SketchUp: il cursore deduce estremi, punti medi, spigoli e gli assi rosso, verde e blu che giacciono nel piano (le frecce ne bloccano uno), e un valore si digita senza fare clic su alcuna casella. Una forma chiusa riceve subito la freccia di spingi/tira. Sopra una faccia piana il piano è la faccia stessa; con un piano nominato come piano di lavoro (**CPLANE**, **Scegli una faccia**, un piano di riferimento selezionato) disegnano su di esso. Offset lavora su una faccia, quindi su un piano nominato è il comando OFFSET vero e proprio. Mentre è aperto uno schizzo (Schizzo su faccia, lo schizzo di una parte o di un contorno) restano i comandi CAD, che mantengono i relativi vincoli.
- **Disattivato**, sono soltanto i comandi CAD: gli snap, l’orto e il tracciamento di una pianta sul piano di lavoro, e i valori digitati propri della riga di comando. Solo uno dei due modi di aggancio è attivo alla volta.
- **I valori digitati** funzionano in due modi, e Inserimento diretto sceglie quale dei due legge ciò che digiti in corrispondenza di un angolo o di una lunghezza:

| Cosa digiti | Inserimento diretto disattivato (riga di comando) | Inserimento diretto attivo |
|---|---|---|
| `1200,600` dopo il primo angolo di un rettangolo | l’angolo opposto a x 1200, y 600 | un rettangolo largo 1200 e alto 600, verso il cursore |
| `@1200,600` | la dimensione dal primo angolo | lo stesso |
| `1200<30` dopo il primo punto di una linea | un punto a 1200 e 30° dall’origine | il punto successivo, a 1200 lungo 30° dall’ultimo |
| `r300` per un cerchio | non letto | un raggio di 300 |
| `1200` | una distanza verso il cursore | lo stesso |

`@` e `#` mantengono sempre il significato della riga di comando, qualunque cosa dica l’interruttore.

![Inserimento diretto attivo: RECTANGLE con il primo angolo posato e la dimensione digitata come 3 m, 2 m; il chip mostra l’interruttore premuto](shots/commands-direct-input.webp)

## Piani di lavoro in 3D

Nella vista 3D un comando disegna su un **piano di lavoro**, e un chip in alto indica quale: *Piano di lavoro: Piano terra · Auto*.

- **Auto**, come il piano di costruzione automatico di Rhino e le facce di SketchUp: senza alcun piano nominato, il primo punto di un comando sceglie il piano. Sopra una faccia piana del modello il chip nomina già il piano della faccia (*Muro 1, faccia sud*); fai clic, e la linea, il rettangolo o il cerchio viene disegnato su quella faccia. Nello spazio vuoto è il livello del piano attivo. Il piano scelto resta valido per quel comando e per quelli successivi; <kbd>Esc</kbd> senza comandi in corso torna in modalità auto. Tieni premuto <kbd>Shift</kbd> al primo clic per mantenere il piano usato prima.
- Il piano di una faccia viene creato una sola volta. Scegliere di nuovo la stessa faccia (con il piano automatico, **Scegli una faccia** nel chip, **Piano su faccia** di Studio o **Schizzo su faccia**) ritrova il piano già presente lì invece di crearne un altro.
- **CPLANE** (la parola di Rhino, oppure **WP**) nomina il piano tramite le sue parole chiave: **Face** (fai clic su una faccia piana), **3Point** (l’origine, un punto sull’asse x, un punto sul piano), **View** (ortogonale alla camera in 3D; in una pianta, una sezione o un prospetto, il piano stesso della vista), **Elevation** (il piano su cui è disegnato un prospetto: Nord, Sud, Est o Ovest), **Offset** (parallelo al piano su cui si sta disegnando ora, a una distanza), **World** (**Top**: il livello del piano; **Front** e **Right**: passanti per l’origine), **Named** (un piano di riferimento del progetto, tramite nome o numero nell’elenco), **Previous**, e **Auto** (<kbd>Enter</kbd>). Un piano nominato resta attivo finché non premi **×** nel chip. **Guarda il piano** orienta la vista ortogonale a esso, **Apri in 2D** lo apre come vista. In una pianta o in una sezione, CPLANE apre il piano che crea. **UCS** mantiene il suo significato nelle piante.
- Studio → **Piani di lavoro** ha **Piano di lavoro (CPLANE)** accanto agli altri modi per creare un piano.

![Il piano di lavoro automatico: il primo punto sulla faccia del muro ha preso il suo piano e il chip lo nomina](shots/commands-work-plane.webp)

### Elimina piani non utilizzati

Prima di questa versione, scegliere una faccia creava un nuovo piano a ogni clic. **Gestisci → Elimina piani non utilizzati** (anche sotto Studio → **Piani di lavoro**) elenca i piani di riferimento su cui nulla è disegnato, ospitato o bloccato, e che nessuna tavola mostra. Spunta quelli da rimuovere e premi **Rimuovi selezionati**: un annullamento li riporta indietro. Lapin non lo fa mai da solo.

![Elimina piani non utilizzati: i piani che nulla usa, spuntati](shots/commands-purge-planes.webp)

## Ospitato o libero

Ciò che è disegnato su un piano di riferimento si sposta con esso: sposta o ruota il piano (le sue Proprietà, il gizmo) e le sue linee e i solidi Studio schizzati su di esso lo seguono. Un piano creato sulla faccia di un elemento (dal piano di lavoro automatico, **CPLANE Face**, **Scegli una faccia** o **Schizzo su faccia**) è **ospitato** da quella faccia: sposta o ruota il muro, oppure rendilo più spesso, e il piano segue la sua faccia, con tutto ciò che contiene, nello stesso passo di annullamento. Se la faccia sparisce (il muro viene eliminato), il piano resta dov’era e i solidi su di esso lo segnalano.

Le Proprietà lo mostrano in una riga, per una forma disegnata, un solido, un piano e un elemento collegato a un asse o a un piano: **Ospitato su** *Muro in mattoni 285, faccia sud* (il piano su cui è disegnato), con due pulsanti.

- **Scollega** (il comando **DISSOCIATE**, oppure **LetGo**): resta esattamente dov’è e smette di seguire. Forme e solidi passano su un proprio piano libero (non elencato tra i piani di riferimento); un solido porta con sé l’intero schizzo, fori compresi. Un piano scollegato smette di seguire la propria faccia; un elemento viene scollegato.
- **Ospita su…** (il comando **REHOST**, oppure **HostOn**): fai clic su una faccia piana nella vista 3D, oppure digita il nome o il numero di un piano di riferimento. Ciò che giace su quel piano (entro 1 mm, ruotato di meno di 0,1°) viene ospitato su di esso e da quel momento lo segue. Se è più lontano, Lapin dice di quanto e lo lascia fermo; digita prima **P** (**Project**) alla richiesta e viene spostato sul piano lungo la sua normale.

Ciascuna operazione è un passo di annullamento, e forme e solidi mantengono la propria identità (i loro GlobalId). I progetti salvati prima di questa versione mantengono i loro piani com’erano: il piano di una faccia creato allora resta libero finché non lo ospiti.

![Ospitato o libero: lo schizzo sulla faccia del muro, le Proprietà che mostrano Ospitato su con Scollega e Ospita su…](shots/commands-hosted.webp)

## Comandi 3D in ogni luogo

**EXTRUDE**, **REVOLVE**, **SWEEP** e **LOFT** (e **ExtrudeCrv**, **Revolve**, **Sweep1**, **Loft** di Rhino) chiedono le stesse cose ovunque li esegui. Dove ti trovi decide cosa creano: nel modello un solido Studio, nell’Editor delle parti un corpo della parte, con **NEW**, **J** (Join), **CUT** e **INT** (Intersect) come parole chiave ([L’Editor delle parti](studio-parts.md#the-parts-editor)). Le Booleane fanno lo stesso: solidi Studio nel modello, i corpi della parte nell’Editor delle parti. **SWEEP** corre anche lungo gli spigoli di un altro elemento su cui fai clic in 3D, seguendolo quando cambia ([Creare un solido](studio.md#making-a-solid)).

## Salva come componente e ritorno

**SAVEPART** (**Block** di Rhino) trasforma la selezione, fatta sul posto, in un unico componente posizionato; **EXPLODEPART** (**ExplodeBlock**) la restituisce come solidi ed elementi semplici. **EXPLODE** con selezionati soltanto componenti posizionati fa lo stesso. Entrambi sono descritti in [Salva come componente e Scomponi componente](studio-parts.md#salva-come-componente-e-scomponi-componente).
