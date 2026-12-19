---
title: Importa tabelle
order: 111
summary: Porta dentro carichi, casi di carico, valori di proprietà e codici di classificazione da un foglio di calcolo o da celle incollate, con le colonne riconosciute automaticamente, le unità lette, un’anteprima riga per riga e un solo passo per annullare.
---

Spesso i dati si trovano già in un foglio di calcolo: i carichi del calcolo di uno strutturista, le classi di resistenza al fuoco di un abaco porte, un sistema di classificazione. **Gestisci → Documenti → Importa tabella…** legge un file CSV o Excel (oppure celle copiate da un foglio di calcolo) in ciò che Lapin conserva: carichi, casi di carico, parametri sugli elementi, voci e codici di classificazione. Nulla cambia finché non premi **Importa**, e l’intera importazione è un solo passo di annullamento.

![La scheda Gestisci, con Importa tabella… e Importa valori di proprietà… nel gruppo Documenti](shots/tables-ribbon.webp)

La stessa finestra di dialogo si apre, già posizionata sulla relativa tabella, da dove appartengono i dati:

- **Importa valori delle proprietà…**, accanto a **Importa tabella…**, e in **Abachi…** in fondo alla finestra.
- **Importa dati dei materiali…**, accanto ad essi, e **Importa dati…** in **Gestisci → Materiali** ([Materiali](materials.md)).
- **Importa carichi…** e **Importa casi di carico…** nel gruppo **Carichi** della scheda **Struttura**, e nella finestra **Carichi** ([Carichi](loads.md)).
- **Importa voci da tabella…** e **Classifica gli elementi da tabella…** in **Gestisci → Impostazioni progetto… → Classificazioni…**, per il sistema di classificazione lì selezionato.

## I passi

1. **Tabella** indica cos’è il file. Sceglila, a meno che non l’abbia già scelta lo strumento da cui arrivi. **Scarica il modello** salva un CSV con le colonne di quella tabella e alcune righe di esempio, da compilare e importare.
2. **Scegli un file CSV o Excel…**, oppure incolla celle copiate da un foglio di calcolo, con le intestazioni per prime, in **Oppure incolla** e premi **Usa le celle incollate**. Vengono letti anche i punto e virgola e le virgole decimali di Excel; un numero può avere i separatori delle migliaia.
3. Vengono mostrate le prime righe del file. **Riga delle intestazioni** indica quale riga contiene le intestazioni, quando il file inizia con un titolo o con righe vuote.
4. Lapin **riconosce cosa è ciascuna colonna** dalla sua intestazione, in inglese, rumeno, tedesco, francese e altre lingue (*Value*, *Valoare*, *Wert*, *Q*, *Load case*, *Caz*…). Sotto ogni intestazione c’è un elenco: correggi ciò che è sbagliato, oppure scegli **(escludi)** per una colonna che non ti serve. Una colonna può essere assegnata a un solo significato, quindi sceglierlo per un’altra colonna lo toglie dalla prima. Una colonna obbligatoria è contrassegnata da un asterisco, e **Ancora da associare** elenca quelle a cui non corrisponde ancora nessuna colonna.
5. Dove una colonna porta un numero, un secondo elenco indica la sua **unità**. Lascialo su **(unità dall’intestazione o dalla riga)** e Lapin legge l’unità dove la scrive il file: nella cella stessa (*4.5 kN/m*, *250 mm*), in una colonna **Unità** su ogni riga (*kN/m*, *kPa*) o nell’intestazione (*Width (cm)*). Un’unità scritta nella cella prevale su **Unità** della riga e sull’intestazione. Le lunghezze possono essere in m, cm, mm, ft o in; le forze in kN, N, daN, kgf, tf o kip, al metro o al metro quadrato (kN/m², kPa, psf…).
6. Ciò che manca al file e serve alla tabella viene chiesto dalla finestra: un **Piano per ogni riga** quando i carichi non hanno una colonna piano.
7. L’**anteprima** conta le righe pronte e quelle **con errori**, ed elenca ogni riga a parole, *Carico lineare 4,5 kN/m … su Piano terra*, oppure perché non può essere letta. Segue ogni modifica che apporti alle colonne.
8. **Importa** esegue l’importazione. Una riga con un errore ferma l’importazione, così nulla viene fatto a metà; spunta **Salta le righe con errori** per escludere quelle righe e importare le altre. Il messaggio dice quante righe sono entrate e quante sono state escluse.

![Valori di proprietà incollati da un foglio di calcolo: colonne riconosciute, anteprima riga per riga, una riga con un errore](shots/tables-properties.webp)

Lapin ricorda, su questo computer, come hai mappato le colonne di una tabella. La tabella successiva con le stesse intestazioni, in qualsiasi ordine, si presenta con la stessa mappatura e le stesse unità.

### Mappature in un file

**Esporta associazione…** salva la mappatura come file `.lapinmapping`, e **Importa associazione…** ne applica una alla tabella nella finestra. Effettua la corrispondenza per intestazione, non per numero di colonna, così il file di un collega con le stesse intestazioni in un altro ordine si mappa come il tuo, e vengono mappate solo le intestazioni che trova. Un file `.lapinmapping` conserva anche la mappa dei layer di **Converti i layer…** ([Disegno](drafting.md)); una mappatura creata per un’altra tabella viene rifiutata, con una frase che lo spiega.

## Le tabelle

### Carichi

Una riga per carico. **Valore** è l’unica colonna che deve essere presente.

| Colonna | Cosa contiene |
| --- | --- |
| **Tipo** | *area*, *line* o *point*, in qualsiasi lingua. Se omesso, viene letto dalle coordinate: un punto è un carico puntuale, due un carico lineare, un contorno un carico superficiale. |
| **Caso di carico** | Il caso per codice o nome. Un caso che il progetto non ha viene creato una volta sola per l’intera tabella, come permanente, variabile o accidentale in base ad **Azione del caso** (variabile quando manca la colonna). |
| **Piano** | Per nome. Senza la colonna, **Piano per ogni riga** lo fornisce. |
| **x**, **y**, **x1**, **y1**, **x2**, **y2** | La posizione di un carico puntuale, o le due estremità di un carico lineare, in metri per impostazione predefinita. |
| **Punti del contorno** | I vertici di un carico superficiale, scritti *x y; x y; …* in una sola cella. |
| **Valore**, **Unità** | L’intensità, con la sua unità nella cella (*4.5 kN/m*), nell’intestazione o nella colonna **Unità**. Un valore negativo agisce nel verso opposto. |
| **Direzione** | La direzione in cui agisce il carico: giù (quando vuoto), su, +x, −x, +y o −y. |
| **Altezza sopra il piano** | L’altezza del carico sopra il solaio. |

![Carichi da un foglio di calcolo: l’unità scritta su ciascuna riga e un carico puntuale privo di posizione escluso](shots/tables-loads.webp)

### Casi di carico

**Caso di carico** (il suo codice o nome) è obbligatorio. **Descrizione**, **Azione** (permanente, variabile o accidentale), **Origine** (peso proprio, finiture, variabile d’uso, neve, vento, sisma o utente) e **Categoria d’uso** sono facoltativi. Un caso già esistente viene modificato; qualsiasi altro viene creato.

### Valori di proprietà

Compila o modifica parametri sugli elementi. La prima colonna, **Elemento**, li trova tramite **GlobalId**, **marca** o **nome** (ogni elemento con quel nome). Ogni altra colonna è un parametro, preso dalla sua intestazione: scegli **Come proprietà** per esso. Un’intestazione scritta *Pset_WallCommon.FireRating* (un set, un punto, una proprietà) mette il valore in quel property set, e qualsiasi altra intestazione è un parametro tuo, con il tipo (testo, numero, sì o no) letto dai valori. Una colonna mappata a **Nome** rinomina gli elementi. Una riga il cui elemento non è nel modello è un errore nell’anteprima.

I valori che importi sono quelli mostrati da [Proprietà](interface.md), e un parametro con formula viene calcolato a partire da essi ([Parametri calcolati da formule](interface.md)).

### Dati materiali

Compila o modifica i dati dei materiali del progetto, così come li contiene la loro scheda **Dati**. **Materiale** trova ciascuno per nome (senza badare a maiuscole e spazi), oppure **Id materiale** per ID; **Descrizione** e **Categoria** sono i loro campi, e ogni altra colonna è un parametro: *Set.Name* per un property set (*Pset_MaterialThermal.ThermalConductivity*), un’intestazione semplice per il parametro proprio del materiale, un’unità tra parentesi convertita (*E (GPa)*). **Righe senza tale materiale** indica se quelle righe vengono saltate o creano nuovi materiali. L’anteprima conta le righe trovate, nuove e saltate e indica dove va ogni colonna. **Esporta dati…** in **Gestisci → Materiali** scrive la stessa tabella da compilare ([Materiali](materials.md)).

### Voci e codici di classificazione

**Importa voci da tabella…** (in **Gestisci → Impostazioni progetto… → Classificazioni…**) porta la tabella di un sistema: un **Codice** e un **Titolo**, un **Codice padre** per costruire l’albero e il sistema di **Classificazione** quando il file ne contiene più d’uno. **Classifica gli elementi da tabella…** assegna quei codici agli elementi: un **Elemento** (GlobalId, marca o nome; anche il nome di un tipo), il suo **Codice** e la **Classificazione**. Quando manca la colonna, viene usato il sistema scelto nella finestra di dialogo.

## Quando qualcosa non si legge

L’anteprima dice perché una riga fallisce (un’unità che Lapin non conosce, un numero che non è un numero, un piano o un elemento che non c’è). Correggi la cella nel file e sceglilo di nuovo, oppure cambia l’unità della colonna nella finestra di dialogo; **Salta le righe con errori** importa il resto. Se l’intero file non riesce a essere letto, la finestra lo segnala sotto la scelta del file.
