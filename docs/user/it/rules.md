---
title: Regole
order: 53
summary: I limiti e le scelte da cui partono gli strumenti di Lapin, conservati come dati che puoi leggere e modificare — limiti delle scale, acciai per armatura, diametri e ganci, pendenze minime dei tetti, classi dei bulloni, coefficienti di carico e carichi imposti; un pacchetto per il tuo paese; verificati sul progetto, mai imposti.
---

Gli strumenti di Lapin lavorano a partire da numeri: quanto può essere alta al massimo un’alzata, di quali acciai può essere fatta una barra, la pendenza minima di un manto di copertura. **Gestisci → Impostazioni progetto… → Regole…** mostra quei numeri in tabelle, così puoi leggerli, adeguarli alla norma del tuo paese o alle consuetudini del tuo studio e conservarli con il progetto.

![Gestisci → Impostazioni progetto… → Regole](shots/rules-dialog.webp)

> Ogni valore in Regole è **indicativo**. Quelli forniti con Lapin sono scritti da Lapin, non ricavati da una raccolta normativa; quelli che imposti tu sono i tuoi. Verificali rispetto alla norma vigente prima di farvi affidamento.

## Nulla viene rifiutato

Una regola è una proposta. Lo strumento Scala mira all’alzata indicata dalle regole, una nuova barra prende l’acciaio che elencano, un tetto sotto la pendenza minima del suo manto viene segnalato con un avviso. Puoi sempre disegnare ciò che vuoi: gli strumenti propongono e avvisano, non rifiutano mai.

## I pacchetti

Un **pacchetto** è un insieme di regole, con un nome: tutte, oppure solo alcune (ciò che tralascia viene dai pacchetti sottostanti, poi da quelli di Lapin).

- **Romania (indicative)** è il pacchetto proprio di Lapin, contrassegnato *Lapin, indicativo*. Contiene i valori che gli strumenti hanno sempre usato (STAS 2965 e NP 063 per le scale, SR EN 1992-1-1 per le barre). È di sola lettura: **Duplica** ne crea una copia nel progetto da modificare.
- **Questo progetto** elenca i pacchetti creati da te. Viaggiano nel file di progetto.

Scegli un pacchetto nell’elenco a sinistra per vederlo. **Usa in questo progetto** lo rende quello letto dagli strumenti (*In uso* lo contrassegna). **Duplica** copia il pacchetto mostrato, **Elimina** rimuove uno dei tuoi (il progetto torna a quello di Lapin se era in uso), e **Nome** e **Descrizione** dei tuoi pacchetti possono essere modificati, insieme a ciò che il pacchetto dichiara di sé: il suo **Paese**, l’**Edizione delle regole** da cui sono stati letti i valori (le norme cambiano: un pacchetto indica quella che segue), la sua **Lingua** (un codice a due lettere come sv) e le **Fonti, una per riga**. Viaggiano con il pacchetto nel suo file.

**Esporta…** scrive il pacchetto come file `.lapinrules` e **Importa…** lo rilegge come pacchetto del progetto: è così che le regole di uno studio, o di un collega, viaggiano tra un progetto e l’altro.

## Più pacchetti insieme

Un progetto può leggere più pacchetti impilati uno sull’altro: il pacchetto di un paese in basso, quello dello studio sopra di esso, e i valori di Lapin sotto tutti. Ogni valore proviene dal pacchetto più in alto che lo contiene, poi da quelli sottostanti, poi da Lapin. Così un pacchetto non deve contenere tutto: un pacchetto di studio che cambia solo l’alzata delle scale residenziali lascia ogni altro valore ai pacchetti sottostanti.

**Pacchetti letti da questo progetto** elenca la pila, con quello in cima per primo. **Impila in cima** mette il pacchetto mostrato sopra quelli letti dal progetto; le frecce spostano un pacchetto su o giù e × lo toglie dalla pila (il pacchetto resta nel progetto). **Usa in questo progetto** rende il pacchetto mostrato l’unico letto dal progetto. Ogni modifica è un solo passo di annullamento.

**Da dove viene ogni valore** mostra, per la scheda aperta, ogni valore così come lo legge il progetto e il pacchetto da cui proviene (*Valori di Lapin* per quelli che nessun pacchetto fornisce). Un tuo pacchetto che contiene una scheda può cederla con **Lascia ai pacchetti sottostanti**: i suoi valori vengono allora dai pacchetti sotto di esso.

![Due pacchetti impilati e da dove viene ogni valore](shots/rules-stack.webp)

## Che cosa contiene un pacchetto

Una scheda per ogni parte del pacchetto letta dai moduli del progetto:

- **Scale.** Una colonna per ciascun **Set scale** (residenziale, pubblico, ingresso e rampa, più i set che aggiungi con **Nome nuovo set**): alzata, pedata e passo (2 alzate + una pedata), ciascuno con valore minimo, desiderato e massimo, larghezza minima, altezza libera di passaggio, numero minimo e massimo di alzate in una rampa e pendenza massima. Un valore minimo superiore al massimo viene rifiutato, segnalandolo. Un tipo di scala sceglie il proprio set nella scheda **Regole** (vedi [Scale](stairs.md)).
- **Armature.** Gli **Acciai proposti** e l’**Acciaio di una nuova barra**; per ciascun acciaio il proprio **Simbolo**, **fyk** e **Duttilità** (un acciaio con un simbolo scrive le proprie barre con esso, così `4-RB9` e `4-DB16` convivono in uno stesso progetto, mentre il resto dell’etichetta segue la notazione; il suo fyk è quello preso dalle verifiche del calcestruzzo quando i Valori di progetto dicono *fyk dall’acciaio delle barre*; vuoto: il simbolo della notazione, e l’fyk di Lapin per i suoi acciai), i **Diametri proposti**, il **Mandrino** (il diametro di piegatura, fattore di Ø per diametro della barra) e i **Ganci** (il tratto dritto terminale, fattore di Ø per angolo del gancio), e la **Lunghezza minima del gancio**. Gli elenchi Acciaio e Diametro degli strumenti per barre e delle Proprietà provengono da qui; una nuova barra prende da qui l’acciaio, i tratti dritti dei ganci e, quando il mandrino differisce da quello di Lapin, il raggio di piegatura (vedi [Armature semplici](rebar.md)).

![Simbolo, fyk e duttilità propri di un acciaio](shots/rules-steels.webp)

- **Tetti.** La **Pendenza minima** di ciascun **Manto**: un tetto al di sotto viene segnalato con un avviso, poiché potrebbe non smaltire l’acqua.
- **Carichi.** I **set di coefficienti** letti dalle combinazioni di carico (vedi [Carichi](loads.md)): `en` di Lapin (EN 1990 Annex A1, valori raccomandati) e `cr0` (CR 0-2012), e i set che aggiungi con **Nome nuovo set** (ciascuno avviato da quello mostrato). Per il set scelto: la sua **Etichetta**, γG,sup, γG,inf, γQ, ξ e l’**Espressione** (6.10, oppure 6.10a e 6.10b) con cui parte un progetto; **γd per classe di sicurezza**, per le norme che mettono la classe di sicurezza sul lato dei carichi (γd moltiplica le azioni sfavorevoli delle combinazioni ultime; senza classe, γd 1); **ψ della neve secondo s0,k del sito**, per le norme che danno ψ della neve in funzione del carico da neve (senza zona: il ψ della tabella; con zone, s0,k del sito prende l’ultima zona che raggiunge); **ψ per categoria**; e i **Carichi imposti, qk** di ciascuna categoria d’uso. Un progetto sceglie il proprio set e la propria classe di sicurezza in Carichi → Combinazioni. I due set di Lapin contengono esattamente i valori che le combinazioni hanno sempre usato, quindi un progetto produce le stesse combinazioni con il pacchetto di Lapin e con una sua copia.

  Dove le tue norme scrivono le combinazioni come elenco anziché come espressione dell’EN 1990 (un coefficiente per ogni gruppo di azioni, come 1.5 (DL + LL) e 1.2 (DL + LL + WL)), scrivile in **Combinazioni elencate**, una per riga: `nome | G=1.5 Q=1.5`, oppure `nome | sls-characteristic | G=1 Q=1` per una di esercizio. G sono le azioni permanenti, Q quelle imposte, S la neve, W il vento; un gruppo che una riga non nomina non partecipa. Un set con un elenco crea le proprie combinazioni ultime dall’elenco (una per ciascuna direzione del vento o disposizione della neve), non dall’espressione e da γ; senza righe di esercizio, quelle continuano a essere generate da ψ. Le combinazioni sismiche restano proprie del progetto.

![Combinazioni elencate in un set](shots/rules-combinations.webp)

![La scheda Carichi di un pacchetto](shots/rules-loads.webp)

- **Clima.** Un elenco di regioni, per la Svezia il kommun, per un altro paese la provincia o la località: **Le regioni sono** le denomina (Kommun, Provincia), e ogni riga indica **sk** della regione (il carico caratteristico della neve al suolo, kN/m²) e **vb,0** (la velocità base di riferimento del vento, m/s; accanto è mostrato qb = ½ · 1.25 kg/m³ · vb,0²) oppure, dove le norme indicano la pressione, il suo **qb** (kN/m²). Aggiungi una regione con **Nome nuova regione**, oppure **Incolla un elenco…** di righe copiate da un foglio di calcolo (nome, sk, vb,0, colonne separate da tabulazioni o punto e virgola; una riga di intestazione viene esclusa, una regione già presente assume i valori incollati). Un progetto sceglie la propria regione in Carichi → Neve e vento (vedi [Carichi](loads.md)). Il pacchetto di Lapin non elenca alcuna regione.

![La scheda Clima di un pacchetto](shots/rules-climate.webp)

- **Accessibilità.** La larghezza netta minima di una porta (dentro il telaio, come scrivono le etichette `{clearWidth}`), la larghezza minima di un corridoio (un locale con le funzioni indicate in **I corridoi sono locali delle funzioni**, Circolazione per impostazione predefinita, nel punto più stretto, fino alle finiture), il **Cerchio di rotazione, diametro** che deve contenere un locale delle funzioni indicate (soggiorni, camere da letto, cucine, bagni, WC e corridoi per impostazione predefinita), e se le **Rampe** sono verificate rispetto al set rampa delle scale (la sua pendenza massima e larghezza minima, così il limite si scrive una volta sola). Un valore vuoto non viene verificato: il pacchetto di Lapin non verifica nessuno di questi valori, quindi la verifica del progetto resta invariata finché i valori di un pacchetto non dispongono diversamente.

![La scheda Accessibilità di un pacchetto](shots/rules-accessibility.webp)

- **Vie di esodo.** Ciò che il tuo codice antincendio stabilisce per uscite e larghezze (fase 1 delle vie di esodo: capacità, nessun percorso tracciato ancora). **Occupanti per funzione del locale**: la superficie occupata da una persona (m² per persona) o un conteggio fisso, in base alle funzioni dei locali; aggiungi una funzione, oppure **Incolla un elenco…** (funzione, m² per persona, oppure persone in una terza colonna). **Larghezze**: la larghezza utile necessaria agli occupanti, per persona e per scaglioni (una larghezza minima fino a un dato numero di persone, poi una larghezza aggiunta per ogni blocco di persone iniziato; viene preso il maggiore dei due), la larghezza utile minima di una porta di esodo, la larghezza minima di una scala protetta, il numero di persone oltre il quale le porte di un locale vengono dimensionate insieme, e l’altezza utile minima delle porte di un locale grande. **Le uscite di un piano**: la più larga considerata bloccata quando un piano ne ha due o più (l’impostazione prudenziale finché i percorsi non sono tracciati), oppure tutte conteggiate. **Distanze** (misurate dalla fase 3): lungo la linea di percorso, a una distanza libera dalle pareti, oppure in linea retta × un fattore. **Le classi dell’edificio e i loro limiti di percorso**: le classi antincendio e le categorie di percorso distinte dal tuo codice, e per ogni classe (e categoria) il percorso massimo con una sola via d’uscita, con più vie, e il tratto cieco massimo. Il pacchetto di Lapin non ne contiene alcuno, quindi nulla viene verificato finché un tuo pacchetto non lo imposta. Un esempio di pacchetto ungherese (OTSZ, indicativo, dai valori di un utente: la tabella delle larghezze, la porta da 900 mm, le porte da 1,95 m per locali oltre 50 persone, le classi A–E) si trova in `docs/examples/escape-routes/` del repository di Lapin: importalo e compila i fattori di affollamento e i limiti di percorso dal testo vigente.

- **Notazione.** I testi che scrivono disegni e abachi, per un paese o uno studio: il simbolo della barra e come un’etichetta scrive il conteggio (`4-DB16`), la spaziatura (`@ 150 c/c`), le intestazioni di un abaco, il segno di un livello. I testi del pacchetto stanno sotto quelli propri del progetto (il blocco **Notazione** delle impostazioni Armature e di Livelli: un preset o un testo scelto lì prevale su quello del pacchetto; un testo fornito dal pacchetto lì è segnato *Dalle regole*). Ciascuna notazione (Armature, Livelli…) mostra il **Preset** del pacchetto e un campo per ciascun testo, con i segnaposto che legge: scrivi lì il testo del pacchetto, oppure lascialo vuoto per usare quello del preset o di Lapin; **Azzera questa notazione** toglie preset e testi del pacchetto. Un testo che nomina un segnaposto non letto dalla propria notazione è segnato con un `{token} ?` rosso, e la verifica delle regole lo segnala. **Prendi la notazione del progetto** copia ciò che contiene la notazione del progetto nel pacchetto, così puoi anche impostare la notazione una volta dove la vedi disegnata e poi conservarla nel pacchetto. Una formula funziona nel testo di un pacchetto come in quello del progetto: `{= if(steel == 'SR24', 'RB', 'DB')}{d}` scrive RB prima del diametro di una barra liscia e DB prima delle altre. Il pacchetto di Lapin non ne contiene alcuno.

![La scheda Notazione di un pacchetto](shots/rules-notation.webp)

- **Bulloni.** Le classi dei bulloni assegnabili a un collegamento in acciaio (4.6, 5.6, 8.8 e 10.9 di Lapin; le tue, come A325 o A490, aggiunte al pacchetto). La scheda elenca le classi come una colonna di nomi: modifica un nome sul posto, **Togli questa classe dall’elenco** con la × (una classe resta sempre), oppure digita una **Nuova classe** e premi Invio o **Aggiungi la classe**. L’elenco delle classi di un collegamento in acciaio, nelle sue proprietà e nei collegamenti del capannone, è questo elenco (una classe già presente in un collegamento resta disponibile per esso). Il pacchetto di Lapin è di sola lettura: duplicalo per modificare le classi.

## Verifica il progetto

**Verifica il progetto** elenca ciò che nel progetto differisce dalle regole in uso, raggruppato per modulo: un tipo di scala la cui alzata non è quella del pacchetto, una barra di un acciaio non offerto dal pacchetto, un tetto sotto la pendenza minima, un collegamento in acciaio con una classe di bulloni mancante nel pacchetto e, quando la scheda Accessibilità del pacchetto lo stabilisce, una porta più stretta della larghezza utile minima, una rampa più ripida (o più stretta) del set rampa, un corridoio più stretto della larghezza minima, un locale che non può contenere il cerchio di rotazione e, quando la scheda Vie di esodo del pacchetto lo stabilisce, un piano le cui uscite sono troppo strette per i suoi occupanti (o che non ne ha), una porta di esodo più stretta della larghezza minima, le porte di un locale grande troppo strette insieme o troppo basse, una scala protetta troppo stretta, una classe antincendio di progetto non elencata nel pacchetto e, per ogni piano verificato, una nota che indica che raggiungibilità e indipendenza delle uscite non sono ancora verificate. Fai clic su una riga per selezionare l’elemento a cui si riferisce. La verifica non modifica nulla.

## Capacità di esodo

**Architettura → Locale → Capacità di esodo…** mostra la fase 1 delle vie di esodo per l’intero progetto, calcolata dalle regole in uso ogni volta che si apre (nulla viene salvato):

- **L’edificio**: la **Classe antincendio**, la **Categoria di percorso** e gli **Sprinkler** del progetto, in base ai quali vengono letti i limiti di percorso delle regole; i limiti per quella classe sono mostrati (vengono verificati una volta tracciati i percorsi). Una classe non elencata dal pacchetto viene mantenuta, e Verifica il progetto lo segnala.
- **Piani**: gli occupanti di ciascun piano (i locali di una funzione non elencata sono mostrati come `+n ?`), le uscite con le loro larghezze utili, la larghezza necessaria agli occupanti, ciò che danno le uscite (meno la più larga, quando viene considerata bloccata) e se è sufficiente.
- **Abaco capacità di esodo** e **Abaco carichi di affollamento** creano le due tabelle come abachi (nel browser di progetto, sotto Abachi), per tavole ed esportazioni.

I dati provengono dalle proprietà degli elementi, nella loro sezione **Esodo**, ogni modifica un solo passo di annullamento: una porta è un’**Uscita di piano**, un’**Uscita finale**, **Non è una porta di esodo** (quella di un ascensore, di un ripostiglio: esclusa dalle verifiche) oppure una porta ordinaria lungo il percorso, con la sua luce netta mostrata; un locale mostra i propri occupanti e da dove derivano, accetta un conteggio proprio (**Persone, digitate**) e può essere un’**Area sicura** (un disimpegno protetto, l’esterno: non conta nessuno); una scala può essere una **Scala protetta**. In IFC, una porta di esodo scrive `Pset_DoorCommon.FireExit`, una scala protetta `Pset_StairCommon.FireExit`, un locale il proprio `Pset_SpaceOccupancyRequirements.OccupancyNumber`, e l’insieme `Lapin_Egress` di Lapin indica il tipo di uscita e l’area sicura.

La verifica che ogni locale raggiunga un’uscita, le distanze di percorso e i tratti ciechi arriveranno con le fasi successive (docs/plan-escape-routes.md); fino ad allora la verifica segnala che raggiungibilità e indipendenza delle uscite non sono verificate.

## Applica ai tipi di scala

Un tipo di scala conserva le regole con cui è stato creato, quindi una modifica al pacchetto non sposta una scala già disegnata. **Applica ai tipi di scala** copia le regole in uso in ogni tipo di scala, ciascuno mantenendo il proprio set, in un solo passo di annullamento. Lapin indica quanti tipi sono cambiati, oppure che ciascuno segue già le regole.

![Verifica il progetto](shots/rules-check.webp)

## Un pacchetto per il tuo paese

Lapin include un solo pacchetto, quello della Romania, e i suoi valori sono indicativi. Per lavorare secondo le regole di un altro paese, crea un pacchetto con esse. Le regole di un paese possono stare in un unico pacchetto oppure in piccole parti (carichi, scale, armature, notazione…), ciascuna contenente solo le proprie schede, così l’utente impila le parti che gli servono:

1. **Duplica** *Romania (indicative)* e dai alla copia il nome del paese, della parte e dell’edizione, come *India, loads (IS 875-2)*. Compila **Paese**, **Edizione delle regole**, **Lingua** e **Fonti, una per riga** (la norma, il suo anno, un link).
2. Modifica le schede secondo le tue regole: i set di scale, rampe e ingressi, gli acciai, diametri e ganci, le pendenze minime dei tetti, le classi dei bulloni, i carichi (un set di coefficienti tuo con il suo γd per classe di sicurezza e il suo ψ della neve per s0,k, oppure le combinazioni elencate; i carichi imposti), il clima (sk e vb,0 per regione), l’accessibilità (larghezze di porte e corridoi, cerchio di rotazione, rampe verificate) e la notazione (digitala nella scheda Notazione, oppure impostala nei blocchi Notazione del progetto, poi **Prendi la notazione del progetto**). Per una parte, usa **Lascia ai pacchetti sottostanti** su ogni scheda che non modifica.
3. **Usa in questo progetto** (oppure **Impila in cima** sopra un’altra parte), poi scegli il nuovo set di coefficienti in Carichi → Combinazioni e la regione del sito in Carichi → Neve e vento, ed esegui **Verifica il progetto**.

Digita i valori tu stesso, uno per uno, dall’edizione vigente. Non copiare il testo o intere tabelle di una norma dentro un pacchetto: i regolamenti di alcune autorità possono essere citati liberamente, ma le norme (EN e relative edizioni nazionali) sono protette da copyright, e un pacchetto resta snello, con le sue fonti indicate. Un pacchetto è sempre contrassegnato come indicativo: i suoi valori restano sotto la tua responsabilità di verifica.

Per condividere il pacchetto, **Esporta…** come file `.lapinrules` per i tuoi colleghi, oppure offrilo a ogni utente di Lapin tramite lo [store delle estensioni](extensions.md): il suo manifest è di tipo `rules`, indica `"indicative": true`, fornisce una licenza come `CC0-1.0` o `CC-BY-4.0` e le lingue dei suoi testi (`"languages": ["sv"]`), e arriva tramite una pull request sul catalogo. Viene revisionato prima di essere pubblicato.
