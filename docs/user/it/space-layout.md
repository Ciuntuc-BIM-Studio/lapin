---
title: Schema degli spazi
order: 46
summary: Abbozza i locali di una casa sugli assi della struttura con tagli, blocchi e un pennello, verificane la conformità ai tuoi requisiti, adattali alle superfici obiettivo, poi costruisci muri, solai, locali, porte, finestre, la scala e il tetto in un solo passo.
---

Uno schema degli spazi è la pianta di una casa prima che esista qualsiasi muro: gli assi della struttura, i locali che desideri con le loro superfici obiettivo e il contorno di ciascun piano suddiviso in locali. Lo tracci a grandi linee, come con dei blocchi; Lapin legge chi confina con chi, lo verifica rispetto ai tuoi requisiti, lo raddrizza su richiesta e lo costruisce. Lo schema è conservato come un breve testo, lo stesso nello strumento in pianta e nella cella layout di un notebook, così un modello di IA locale può scrivertene una prima bozza.

Funziona in due posti:

- **Architettura → Schema degli spazi** (<kbd>SY</kbd>) in una vista in pianta, per disegnare con il mouse;
- una **cella layout** del notebook Python, dove lo stesso disegno sta sotto il suo testo, accanto a calcoli e codice (vedi [Script Python](python.md#space-layout-cells)).

## Disegnare i locali

**Architettura → Schema degli spazi** attenua la pianta e mette i controlli dello schema al posto di Proprietà; **Fatto** (oppure <kbd>Esc</kbd>) ne esce. **Nuova distribuzione** parte da tre campate per due (assi A–D, 1–3), dal programma di una piccola casa e dal piano terra come unico locale da dividere. Ogni gesto è un passo che **Annulla** riporta indietro.

![Lo strumento Schema degli spazi: una casa a due piani sui suoi assi, il programma e i requisiti accanto](shots/space-layout-tool.webp)

- **Taglia**: disegna una linea attraverso un locale. Si aggancia all’asse più vicino o al modulo di 10 cm e divide il locale; la parte più piccola diventa il locale scelto nel programma (scegli *Cucina*, poi ritagliala dal soggiorno) oppure un nuovo locale.
- **Disponi**: trascina una linea tra due locali per spostarla (uno cresce, l’altro si restringe, e si ferma dove inizia un terzo locale); trascina un locale su un altro di dimensioni simili per scambiarli; fai clic su un locale per selezionarlo.
- **Dipingi** e **Cancella**: pennella quadrati da 0,30 a 1,20 m dentro il locale selezionato o fuori da ogni locale, per forme a L e a T.
- **Posiziona**: il pulsante quadrato accanto a una voce del programma posa il suo blocco, dimensionato sulla sua superficie obiettivo, sulle celle libere dove fai clic; i suoi lati si agganciano a un asse o alla linea di un locale vicino. Una terrazza accanto alla casa si posiziona così.
- **Blocca**: il lucchetto mantiene un locale dov’è: nessun gesto lo sposta, né lo fa Adatta.
- **Piani**: una scheda per piano; **+ Piano** ne aggiunge uno sopra con la scala dov’è e il resto come unico locale da dividere. Il piano sottostante appare come sagoma tratteggiata, per impilare bagni e muri. La scala è un unico blocco attraverso tutti i piani: spostata su uno, si sposta su tutti.

![Il piano superiore disegnato sopra la sagoma del piano terra; la terrazza è uno spazio esterno](shots/space-layout-storeys.webp)

## Linee e loro ruoli

Le linee tra i locali sono le linee di riferimento dei muri. Ogni tratto di linea ha un ruolo, che la costruzione trasforma in un elemento:

| Ruolo | Disegnata | Diventa |
|---|---|---|
| Muro d’involucro | spessa, nera | un muro esterno, con l’isolamento verso l’esterno |
| Strutturale | spessa, grigia | un muro portante interno |
| Tramezza | sottile | una tramezza |
| Aperto | punteggiata | nessun muro: una linea di separazione dei locali (cucina e soggiorno) |
| Vetrato | doppia, blu | una facciata continua |
| Parapetto | con trattini | un parapetto |

Per impostazione predefinita il contorno dell’edificio (la sua **sagoma**) è muro d’involucro, una linea su un asse è strutturale, le altre sono tramezze. **Linee** assegna le eccezioni: scegli un ruolo, fai clic su una linea (con <kbd>Shift</kbd>, l’intero confine tra i due locali); *Da codice* le restituisce il ruolo predefinito.

## Requisiti

Sotto il programma, **Requisiti** elenca ciò che la pianta deve soddisfare, ✓ soddisfatto o ✗ no con il motivo, dopo ogni gesto. Passaci sopra con il cursore per illuminarne i locali nel disegno.

![Un requisito puntato: il bagno al piano superiore sopra il locale doccia sottostante](shots/space-layout-checks.webp)

L’elenco contiene le righe `need` del testo dello schema (una cucina aperta sul soggiorno, una camera con porta sull’atrio, il soggiorno rivolto a sud, il bagno sopra quello sottostante, una larghezza minima, un intervallo di superficie: vedi [Script Python](python.md#requirements-what-the-layout-must-meet)), la superficie obiettivo di ogni locale (soddisfatta entro il 10 %, conteggiata **netta**, all’interno dei muri), la scala nella stessa posizione su ogni piano e, contrassegnate come *indicativo*, le dimensioni sotto cui un locale scende rispetto ai minimi approssimativi di Lapin: sono soltanto avvisi, mai una norma. Quando lo schema contiene righe `brief` (il prompt di un notebook le scrive: vedi [sotto](#il-tema-progettuale-verificato)), l’elenco inizia con le verifiche del tema progettuale, contrassegnate *brief*.

## Adatta

**Regola** raddrizza un disegno approssimativo. Sposta le linee verso la superficie netta obiettivo di ciascun locale, mantenendo chi confina con chi: i muri sugli assi restano sui loro assi, le altre linee vanno su passi di 10 cm, i locali mantengono una larghezza minima sensata, una proporzione e la larghezza di una porta sul muro con l’atrio, i locali bloccati restano fermi. La proposta è disegnata in arancione tratteggiato sopra il tuo schema, con le linee che si spostano più spesse, indicando ciò che non è stato possibile soddisfare e perché. **Accetta** la scrive nello schema; **Scarta** lo lascia com’era.

Adatta punta anche ai **requisiti** che lo spostamento delle linee può soddisfare: i 0,90 m di una porta tra due locali (`need wc door hall`), una larghezza minima (letta su ogni parte di un locale a L, così viene allargato anche un braccio stretto), un intervallo di superficie, una proporzione, un lato condiviso mantenuto abbastanza lungo da essere utilizzabile, un lato di facciata, un locale mantenuto sopra quello sottostante; e l’obiettivo di ogni locale entro il 10 % nonché i minimi indicativi di Lapin. Sotto la proposta indica quanti requisiti falliscono così come disegnati e con la proposta, quali sistema e, per ciascuno che non riesce a soddisfare, perché: **Richiede un altro taglio** (due locali che non dovrebbero toccarsi, o che dovrebbero e non lo fanno, un locale senza alcun lato sulla facciata richiesta: spostare le linee mantiene chi tocca chi, quindi taglia di nuovo o sposta un blocco), **Richiede un altro ruolo su un lato** (una riga `edge` lo fornisce), oppure **Trattenuto dagli altri requisiti**. Un requisito soddisfatto così come disegnato non viene mai rotto dalla proposta.

![La proposta di Adatta sopra il piano terra: la linea tra cucina e soggiorno spostata verso i rispettivi obiettivi](shots/space-layout-adjust.webp)

## Costruisci

**Costruisci** realizza la casa in un solo passo di annullamento:

- i muri per ruolo, con l’asse sulle linee dello schema e i muri esterni rivolti verso l’esterno;
- un solaio su ciascun piano sul contorno dell’involucro, con il foro per la scala;
- i locali dentro i propri muri, con i loro nomi e le loro funzioni;
- la scala nel proprio blocco, dal suo piano al successivo: dritta in un blocco lungo e stretto, a due rampe altrimenti;
- le porte e le finestre dalla funzione di ciascun locale, come le [porte e finestre proprie del locale](rooms.md#doors-and-windows-from-the-room): una camera una porta sull’atrio e finestre sui muri esterni fino a raggiungere un ottavo del pavimento, un soggiorno finestre sulle facciate, un bagno una porta stretta e una finestrella alta, l’atrio il portoncino d’ingresso;
- gli spazi esterni (una terrazza, una loggia, un balcone, un portico) come [spazi esterni](rooms.md#outdoor-spaces), con il proprio pavimento e un parapetto o ringhiera sui lati aperti;
- il tetto, scelto accanto a Costruisci (*Nessun tetto*, a padiglione, a due falde, a una falda o piano), sul contorno del piano superiore.

![La casa costruita: muri, solai, locali, porte, finestre, la scala e la terrazza](shots/space-layout-built.webp)

Modifica lo schema e premi di nuovo **Costruisci**: la casa viene ricostruita e i suoi elementi conservano i propri ID, così abachi, etichette e collegamenti restano validi. Una porta spostata o capovolta a mano resta dove l’hai messa.

![La stessa casa in 3D, sotto il suo tetto a padiglione](shots/space-layout-3d.webp)

Le quote, le altezze e le stratigrafie usate dalla costruzione sono indicative: verificale rispetto alla tua normativa. Da un notebook la costruzione accetta regole (tipi e spessori dei muri, quale locale riceve quale porta o finestra, il lato dell’ingresso, la forma della scala, il parapetto e la pendenza della terrazza, la pendenza e la sporgenza del tetto): vedi [Script Python](python.md#space-layout-cells).

## In un notebook: da un tema progettuale a una casa

Il notebook di esempio `python/examples/house_p1e.py` compie l’intero percorso per un piano terra, un piano superiore e un tetto (P+1E):

1. una cella di **calcolo** con le campate degli assi, l’altezza di piano e gli spessori dei muri;
2. una cella **prompt** con il tema progettuale; **Genera** chiede a un modello locale Ollama una cella layout e una cella che la costruisce (`gemma4:12b` ha scritto gli schemi migliori nelle nostre prove);
3. la cella **layout**: il programma, i requisiti e l’albero dei tagli di ciascun piano, disegnato sotto di essa con gli stessi strumenti dello strumento in pianta;
4. **Regola**, nella cella o da codice;
5. la **costruzione** con le sue regole;
6. una cella **risultato** con le superfici nette rispetto agli obiettivi, la finestratura di ogni locale e i requisiti, conservata con il progetto.

### Il tema progettuale, verificato

Un piccolo modello locale può scrivere uno schema che si legge bene eppure ignora il tema: le camere al piano terra, nessuna scala, un locale preso dall’esempio di Lapin. Così, prima di scrivere lo schema, il modello riassume il tema in poche righe `brief`, una per piano, e Lapin verifica lo schema rispetto ad esse:

```
brief P: living, kitchen, bath, hall, stair
brief E: 2 bedroom, bath, hall, stair, terrace
```

Ogni voce è un conteggio (quando è più di uno), la funzione di un locale (living, kitchen, dining, bedroom, bath, wc, hall, storage, office, technical, stair, terrace…) e, quando il tema ne indica una, una superficie in m². Dove il tema dichiara chiaramente un numero (P+1E, una casa a un piano, tre camere, *trei dormitoare*), Lapin corregge il riepilogo con esso e aggiunge la scala e un atrio a ogni piano di una casa a più piani. Le righe vanno in cima alla cella layout, dove le leggi e modifichi come qualsiasi altra riga.

L’elenco dei requisiti inizia quindi con le verifiche del tema, contrassegnate *brief*: i piani, ogni locale richiesto dal tema sul rispettivo piano (e la sua superficie netta entro il 15 % quando il tema ne indica una), nulla su un piano che il tema non abbia chiesto (atri a parte), e la scala su ogni piano. Passa il cursore su una verifica per illuminare i locali interessati. Quando lo schema del modello non le soddisfa, Lapin glielo chiede ancora una volta, indicandogli cosa chiedeva il tema e cosa contiene lo schema ("il tema chiede 2 camere su E; lo schema non ne ha lì; su P: bed1, bed2"), e conserva la risposta che ne manca di meno. I modelli piccoli ne mancano ancora alcune: correggi a mano gli alberi dei tagli, oppure scrivi sotto un prompt che chieda di sistemare le verifiche non superate.

![La cella layout dell’esempio: il piano terra disegnato sotto il suo testo, i requisiti soddisfatti](shots/space-layout-cell.webp)

Cambia un asse o uno spessore nel calcolo, premi **Esegui tutto**, e la casa segue mantenendo i propri ID.

![La cella risultato: superfici nette rispetto agli obiettivi, finestratura, requisiti](shots/space-layout-result.webp)
