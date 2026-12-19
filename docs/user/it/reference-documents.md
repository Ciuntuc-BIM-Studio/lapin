---
title: Documenti di riferimento
order: 127
summary: Conserva i documenti che il progetto riceve (il certificato di urbanistica, i pareri e le autorizzazioni, gli estratti del libro fondiario, gli studi, i modelli di un consulente) in un unico registro con cartella, numero, date e validità, e la lista di controllo delle autorizzazioni del certificato.
---

Un progetto **riceve** documenti oltre a emetterli: il certificato di urbanistica, i pareri e le autorizzazioni che richiede, l’estratto del libro fondiario, il rilievo topografico, lo studio geotecnico, l’IFC di un consulente. **Gestisci → Documenti di riferimento…** li conserva in un registro dentro il progetto, accanto alle emissioni. Qui nulla è un contenitore del flusso ISO 19650: un documento ricevuto non passa da WIP a Published. Ha un proprio stato.

Il registro funziona nell’app desktop e nel browser, con o senza server. I documenti e i loro file sono conservati nel file di progetto.

![La cartella delle autorizzazioni, con il distintivo dell’autorizzazione](shots/reference-documents.webp)

## La finestra

A sinistra, l’**albero delle cartelle** con un contatore su ciascuna cartella. Le due cartelle in basso, *Documenti scritti emessi* e *Tavole emesse*, sono in grigio: mostrano ciò che il progetto ha emesso e lì non si trascina nulla. Al centro, l’**elenco** (tipo, titolo, emittente, numero, data, valido fino al, stato), filtrabile per testo, tipo, fase, stato o *In scadenza entro N giorni*; fai clic sull’intestazione di una colonna per ordinare. A destra, il documento selezionato.

## Aggiungere documenti

**Trascina i file ovunque nella finestra**, oppure usa **Aggiungi file…**. Ogni file diventa un documento, nella cartella che stai guardando (oppure nella cartella del suo tipo). Un file già contenuto in un altro documento viene aggiunto comunque, e la finestra lo segnala. Un file oltre il limite di dimensione non viene conservato nel file di progetto (solo la sua impronta lo è): la finestra indica quale.

**Nuova richiesta** crea un documento che hai richiesto e non hai ancora ricevuto, senza file. Quando arriva il file, allegalo e il documento diventa *Ricevuto*.

Trascina un documento (o più documenti, tenendo premuto Ctrl o Cmd) su una cartella per spostarlo. Quando il progetto ha una cartella (Gestisci → Impostazioni progetto… → Cartella di progetto), il file di ciascun documento viene copiato anche in `Reference/` lì dentro, nelle stesse cartelle, e si sposta con il documento.

## Il documento

La sua scheda contiene il titolo, il tipo, l’emittente, il numero, la data, la validità, le fasi, il ruolo e la cartella, oltre ai campi aggiuntivi del suo tipo. I suoi file possono essere visti in anteprima (un PDF pagina per pagina, un’immagine direttamente nella scheda), salvati come copia, rimossi dal documento o integrati con altri file. Un IFC (o un .ifczip) offre **Apri come collegamento**: si apre nel progetto come collegamento di sola lettura, come File → Collega IFC…. Un file che il progetto non conserva (uno oltre il limite di dimensione, su un server) viene prima scaricato dal server.

**Suggerisci** legge il testo del file e propone il numero, la data, l’emittente, il tipo e la validità, ciascuno con le parole da cui è stato letto. Spunti ciò che è giusto e lo applichi; nulla viene scritto senza la tua conferma. Una scansione non ha testo e non riceve suggerimenti. Nella scheda **Documenti** di un server CDE, **Suggerisci** chiede al server, che legge il testo del file con le stesse regole (un server troppo vecchio per questa funzione lo segnala). Una validità ricavata soltanto dalla durata abituale del tipo è segnata *indicativa*: contano le date scritte sul documento.

![Suggerisci, con le parole da cui è stato letto ciascun valore](shots/reference-suggest.webp)

Nulla viene eliminato definitivamente all’istante. **Sostituito da…** collega un documento alla sua versione più recente; **Ritira…** chiede il motivo e conserva la registrazione. **Elimina…** serve per un file aggiunto per errore.

## La lista di controllo del certificato

Un documento di tipo *Certificato di urbanistica* ha una scheda **Lista di controllo**: i pareri e gli studi che richiede. Spuntali dall’elenco oppure scrivi i tuoi. Collega ogni voce al documento che vi risponde, oppure premi **Richiedi** per creare un documento richiesto e collegarlo. Ogni voce è *mancante*, *richiesta*, *ricevuta* o *scaduta*, e il riepilogo indica quante mancano ancora.

![La lista di controllo: un’autorizzazione ricevuta, una richiesta, una mancante](shots/reference-checklist.webp)

L’elenco fornito con Lapin è indicativo. Le norme e i periodi di validità sono di tua responsabilità: Lapin non dichiara mai un termine legale.

L’elenco proposto è quello proprio del progetto: **Cartelle e tipi → Lista di controllo** lo modifica. Rinomina una voce, assegnale la cartella in cui va il documento richiesto per essa, ordina l’elenco, togli voci, aggiungi le tue (**Nuova voce**) e **Salva la lista di controllo**. **Elenco indicativo** riprende l’elenco di Lapin. Un certificato conserva le voci che ha spuntato qualunque cosa diventi l’elenco. Su un server CDE l’elenco è quello del server, modificato allo stesso modo dai suoi proprietari.

![La lista di controllo proposta, in Cartelle e tipi](shots/reference-checklist-offered.webp)

## Validità

Un documento ricevuto oltre la sua data *valido fino al* è **scaduto**; uno che termina entro 30 giorni è *in scadenza*. La barra di stato li conta; un clic apre la finestra filtrata su di essi. Quando non ve ne sono, non viene mostrato nulla.

![Il contatore della barra di stato](shots/reference-expiring.webp)

## Cartelle e tipi

**Cartelle e tipi** modifica la copia del progetto dell’albero delle cartelle (rinomina, aggiungi, ordina, rimuovi: una cartella che contiene documenti resta finché non li sposti), la lingua in cui le cartelle sono denominate su disco, l’elenco dei tipi di documento con la loro cartella, la validità abituale e i campi aggiuntivi, e la dimensione oltre la quale un file non viene conservato nel file di progetto. Un progetto creato in un’interfaccia rumena parte con i nomi delle cartelle in rumeno.

## Esamina cartella

Sul desktop, quando il progetto ha una cartella, **Scansiona la cartella** elenca i file nella sua `Reference/` che il registro non contiene, con la cartella e il tipo suggeriti dal percorso, così puoi aggiungerli. Elenca anche le copie del registro che mancano lì o che si trovano in un’altra cartella. Il registro fa fede: un file sparito dal disco è un avviso, mai un’eliminazione.

## Nei documenti scritti

I documenti leggono il registro (vedi [Documenti](documents.md#reference-documents-in-a-document)):

- **Campi** `{{ref.<type>.number}}`, `.date`, `.issuer`, `.validUntil` e `.title` forniscono l’ultimo documento ricevuto di un tipo che è ancora valido (secondo la sua data): `{{ref.cu.number}}` è il numero del certificato di urbanistica. I documenti scaduti, sostituiti, ritirati e richiesti non vengono mai letti. `{{ref.<type>.count}}` indica quanti validi ve ne sono. Le date sono scritte nella lingua del documento.
- **Ripeti su** *Documenti di riferimento* (`{{reference.title}}`, `.number`, `.issuer`, `.date`, `.status`, `.folderPath`, `.pages`, i campi aggiuntivi del tipo…) e sulla *Lista di controllo del certificato di urbanistica* (`{{check.label}}`, `.stateText`, e il numero, la data e l’emittente del documento che vi risponde).
- **Tabelle**: *Pareri e autorizzazioni* (la lista di controllo del certificato con i documenti che vi rispondono) e *Documenti di riferimento* (filtrati per tipo, cartella e stato).

Il certificato letto da questi è l’ultimo certificato ricevuto ancora valido.

![L’elenco dei pareri e delle autorizzazioni, compilato dal registro](shots/documents-permits.webp)

## Inviarli con un’emissione

**Gestisci → Emetti…** contiene **Includi i documenti di riferimento**. Spunta i documenti uno per uno, oppure una cartella per spuntare i documenti al suo interno e nelle sue sottocartelle (un documento richiesto non ha file e non può partire; una cartella non prende quelli sostituiti o ritirati). I loro file partono con l’emissione come copie con il loro nome (un secondo file con lo stesso nome riceve un numero; la finestra elenca i nomi che avranno i file, segnando quelli numerati), elencati nella lettera di trasmissione (tipo `REF`, con numero e titolo del documento) e nel manifest con il loro SHA-256. Su un server CDE sono file dell’emissione, non documenti del registro.

![Emissione: il certificato e la cartella delle autorizzazioni spuntati](shots/issue-references.webp)

Un file oltre il limite di dimensione non è nel file di progetto. Viene prima scaricato dal server del progetto. Senza un server, viene usata la copia nella cartella di progetto o il file da cui è stato aggiunto. Quando non viene trovato da nessuna parte, viene escluso dall’emissione e Lapin indica quale.

## Con un server

Su un progetto conservato su un server CDE, anche i documenti sono conservati lì, e il **server fa fede**. **Sincronizza i problemi e i documenti** (File → Collabora → Collabora…) porta i documenti del server nel progetto e invia i tuoi; **Salva sul server** e **Ottieni l’ultima versione** fanno lo stesso insieme alle osservazioni. I documenti vengono abbinati tramite il loro id e uniti campo per campo: quando due persone hanno modificato lo stesso campo, resta il valore di chi ha scritto per ultimo, e Lapin indica quante modifiche hanno incontrato quelle di qualcun altro. Ciò che gli altri hanno modificato è indicato per nome.

- Un file oltre il limite di dimensione resta sul server e non nel tuo file di progetto. Viene scaricato quando lo apri, lo vedi in anteprima o ne salvi una copia.
- L’eliminazione segue i ruoli: i visualizzatori leggono, gli editor aggiungono e modificano i documenti che hanno aggiunto, i proprietari modificano qualsiasi documento, ne eliminano uno e modificano cartelle e tipi. Una modifica rifiutata dal server (il tuo ruolo non la consente) torna com’era e Lapin spiega perché.
- Lo stesso registro si trova nella pagina del progetto nel browser, nella scheda **Documenti**, senza nemmeno aprire il progetto: vedi [Server CDE](cde-server.md). Lì l’IFC di un consulente si apre nel 3D di sola lettura del browser, da solo o collegato nell’ultimo commit del progetto, con il report IDS prodotto dal server.
