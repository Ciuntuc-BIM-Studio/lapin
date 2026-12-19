---
title: Lavorare su un server CDE
order: 126
summary: Accedi al server CDE del tuo studio (Atrium Server, come cde.lapinbim.com), clona un progetto, salva il tuo lavoro sul server e scarica quello degli altri, mantieni allineate le osservazioni, collega un client IA tramite l’indirizzo del server o con un token di accesso e, come amministratore, gestisci account e progetti.
---

Un server CDE raccoglie in un unico posto i progetti del tuo studio: ogni salvataggio con autore e nota, le versioni e i tag di emissione, i membri di ciascun progetto con i rispettivi ruoli e le osservazioni (topic BCF) a cui tutti rispondono. Lapin ci lavora sia dall’app desktop sia dal browser. Il server aziendale si trova su **cde.lapinbim.com**; il tuo studio può gestirne uno proprio, Atrium Server, che è gratuito.

Non esiste registrazione autonoma: l’amministratore del server crea il tuo account e ti consegna una prima password, che cambierai dopo l’accesso.

## Accesso

**Nel browser**, apri l’indirizzo del server. La schermata iniziale chiede il tuo indirizzo e-mail e la password. Chiudere la scheda ti disconnette; ricaricarla ti mantiene connesso.

**Sul desktop**, apri **File → Collabora → Collabora…**, scegli **Server**, digita l’indirizzo del server e accedi. Quando il server lo offre, **Accedi con il browser** apre la pagina di accesso del server nel tuo browser: controlla che la barra degli indirizzi mostri il tuo server, accedi lì e autorizza Lapin; la password viene digitata sulla pagina del server e non passa mai da Lapin, e Lapin prosegue da solo quando il browser ritorna (**Annulla** interrompe l’attesa). Accanto resta comunque il modulo con e-mail e password. L’app conserva l’accesso per la volta successiva su questo computer, mai dentro il progetto.

Una volta connesso, **Cambia password…** imposta la tua password; gli altri tuoi accessi vengono terminati.

## I progetti e le loro pagine

Nel browser, la schermata iniziale elenca i progetti di cui fai parte, con il tuo ruolo in ciascuno:

- un **Osservatore** consulta, scarica copie e commenta le osservazioni;
- un **Editor** salva anche sul server e crea e modifica le osservazioni;
- un **Proprietario** fa tutto e gestisce membri e regole del progetto.

La pagina di un progetto mostra la cronologia della linea principale (chi ha salvato, quando, con quale nota, e le versioni e i tag di emissione creati da ciascun salvataggio), i rami in corso, l’**Attività**, i **Membri** e le **Regole**.

Sul desktop, File → Collabora → Collabora… mostra la Pubblicazione, l’Attività e le Regole del progetto a cui è collegato il file.

Un **tag di emissione** è un’emissione creata con **Gestisci → Emetti…** (revisione, stato, contenitore e file) una volta arrivata sul server; non cambia mai.

**Attività** elenca, dal più recente, i salvataggi sul server, le versioni e i tag di emissione, le proposte di pubblicazione con le relative decisioni e ogni modifica a un’osservazione: chi l’ha creata, ha commentato, ne ha cambiato lo stato o l’ha assegnata. **Altro** carica le voci più vecchie.

**Membri**: i proprietari aggiungono qualcuno che ha un account sul server (tramite indirizzo e-mail), cambiano un ruolo o rimuovono un membro. Un progetto mantiene sempre almeno un proprietario.

**Regole** (le modificano i proprietari; gli altri le leggono):

- chi salva su main: editor e proprietari, oppure solo proprietari;
- chi crea direttamente tag di emissione: solo proprietari, oppure editor e proprietari;
- chi approva le proposte di pubblicazione: solo proprietari, oppure editor e proprietari;
- chi commenta le osservazioni: tutti, inclusi gli osservatori, oppure editor e proprietari;
- chi chiude un’osservazione: il suo autore e i proprietari, oppure chiunque possa modificarla;
- se **Resolved** richiede un commento che spieghi come è stata risolta.

## Clonare, salvare sul server, scaricare le ultime modifiche

**Clona per lavorarci** porta con sé il progetto e la sua cronologia. Nel browser la copia vive nel browser finché non salvi sul server; sul desktop finisce in un nuovo file.

**File → Collabora → Salva sul server…** chiede una breve nota e invia il tuo lavoro. La barra di stato mostra **Non salvato sul server** mentre hai modifiche che il server non ha ancora; un clic apre Salva sul server.

**File → Collabora → Scarica le ultime modifiche dal server** porta nel tuo progetto i salvataggi degli altri, in un unico passo di annullamento.

**Apri l’ultima versione, sola lettura** (nel browser) apre l’ultimo salvataggio per consultarlo: nulla torna sul server. Ogni salvataggio può anche essere scaricato come file `.lapin` o come relativa copia IFC.

## Quando due persone hanno salvato

Se qualcuno ha salvato sul server dopo l’ultima volta che hai scaricato le ultime modifiche, il tuo salvataggio viene rifiutato e **File → Collabora → Collabora…** si apre sulle scelte:

- **Conserva il mio lavoro come ramo** invia il tuo lavoro al server come ramo in corso (chiamato con il tuo nome e la data), poi porta il tuo progetto all’ultima versione del server;
- **Scarta i miei commit** porta il tuo progetto all’ultima versione del server; i tuoi commit restano nel file come ramo locale.

## Osservazioni

Su un progetto il cui remoto è un server CDE, **Gestisci → Osservazioni sul modello…** mostra le osservazioni del server. Le osservazioni nel progetto e quelle sul server sono gli stessi topic, tenuti allineati dal loro GUID; il server è il riferimento e il progetto ne conserva una copia per lavorare offline.

**Sincronizza osservazioni** (nella finestra delle osservazioni) scarica ciò che è cambiato sul server (in un unico passo di annullamento) e invia ciò che hai modificato tu. In File → Collabora → Collabora… il pulsante è **Sincronizza osservazioni e documenti**: sincronizza anche i [documenti di riferimento](reference-documents.md) del progetto con quelli del server (il server fa fede, campo per campo, vince chi scrive per ultimo; i file oltre il limite di dimensione del progetto restano sul server e vengono scaricati quando li apri). Anche Salva sul server e Scarica le ultime modifiche sincronizzano osservazioni e documenti. Un server che non conserva i documenti di riferimento lo segnala e non succede nient’altro.

- Due persone che modificano **campi diversi** della stessa osservazione (una la priorità, l’altra la descrizione) mantengono entrambe la propria modifica.
- Quando due persone modificano **lo stesso campo**, vince chi sincronizza per ultimo. L’Attività mostra chi ha modificato cosa.
- Un nuovo commento va al server prima di un cambio di stato, così **Resolved** trova il commento che lo spiega.
- Un’osservazione che elimini viene eliminata sul server quando il tuo ruolo lo consente (proprietari); altrimenti ritorna alla sincronizzazione successiva.

Ciò che il tuo ruolo non consente è disattivato:

- gli osservatori non creano osservazioni; un osservatore assegnato a un’osservazione ne modifica solo lo stato;
- gli editor modificano le osservazioni che hanno creato o a cui sono assegnati;
- solo l’autore dell’osservazione o un proprietario la chiude (a meno che le regole del progetto permettano di chiuderla a chiunque possa modificarla);
- solo i proprietari eliminano osservazioni.

I tipi, gli stati, le priorità e le etichette proposti sono quelli del progetto sul server, e **Assegnata a** elenca i membri del progetto. Quando il server rifiuta una modifica spiega il motivo (per esempio *Say how it was resolved: add a comment, then set Resolved.*): un valore che il tuo ruolo non può impostare torna com’è sul server; uno stato in attesa del suo commento resta nel tuo progetto finché non aggiungi il commento e sincronizzi di nuovo.

## Pubblicazione

Su un server CDE un’emissione passa da Lapin al server in due modi, entrambi al fondo di **Gestisci → Emetti…**, sotto **Sul server CDE**. In entrambi i casi il progetto viene prima salvato sul server, così l’emissione corrisponde a un salvataggio conservato sul server; i file conservati dal progetto (i PDF, la lettera di trasmissione, l’IFC quando conservato) viaggiano insieme a essa.

- **Invia per l’approvazione** chiede a un approvatore di pubblicare l’emissione. Resta in attesa in **Proposte** del progetto finché un approvatore non la approva (il server crea allora il suo tag di emissione) o la respinge. Inviano editor e proprietari.
- **Crea subito il tag di emissione** mette immediatamente il tag di emissione sul server, senza approvazione, dove le regole del progetto te lo consentono (i proprietari per impostazione predefinita). Su una cartella remota questa è l’unica via.

Un’emissione WIP resta nel progetto: emetti in Shared o Published per portarla sul server.

Quando il progetto contiene file IDS, questi vengono controllati prima di **Invia per l’approvazione**, e una specifica non superata ferma l’invio a meno che tu non indichi perché: vedi [Verifiche IDS](ids.md).

Emettere di nuovo le stesse tavole crea una **nuova revisione della stessa emissione** (Emetti… lo propone: **Emetti come** → *Nuova revisione dell’emissione #n*, la revisione successiva all’ultima): la proposta e il tag di emissione mantengono il numero e l’identità di quell’emissione, `#1 P01`, poi `#1 P02`. Una volta pubblicata la revisione successiva, la precedente in Published passa ad **Archived**. **Nuova emissione** dà invece ai documenti un nuovo numero.

La pagina del progetto (nel browser) e **File → Collabora → Collabora… → Pubblicazione** (sul desktop) hanno queste schede:

- **Contenitori**: i contenitori ISO 19650. **WIP** elenca i rami in corso; **Shared** e **Published** elencano i tag di emissione con revisione, stato, data e chi li ha emessi (**approvata** quando è passata dalla coda); una revisione Published passa ad **Archived** quando la stessa emissione viene pubblicata di nuovo a una revisione successiva. **Apri** apre una revisione in sola lettura; **.lapin** e **IFC** la scaricano; **file** elenca i file emessi, ciascuno scaricabile. Un’emissione di file inviati da disco è contrassegnata **File da disco**: non ha un modello proprio, quindi il suo **IFC** è il file IFC che ha emesso (nessuno se non ha emesso alcun IFC), mai il modello del progetto. **Raggruppa per cartella** (quando il server conserva i documenti di riferimento) raggruppa gli elementi di ciascun contenitore nella cartella del loro ruolo: il ruolo viene letto dal nome ISO 19650 (il sesto campo, come in `PRJ-ORG-ZZ-XX-DR-A-0001`) e mappato tramite le impostazioni di cartelle e tipi del progetto (Documenti → Cartelle e tipi); un ruolo non accolto da alcuna cartella va sotto *Altro*.
- **Documenti**: i documenti di riferimento del progetto, direttamente sul server, senza aprire il progetto (solo nel browser, e solo quando il server li conserva). Le stesse cartelle, elenco e scheda di Gestisci → Documenti di riferimento…: trascina i file per caricarli, modifica i campi di un documento, allega o rimuovi file, sostituisci o ritira un documento, spunta l’elenco di controllo del certificato. Un file viene letto in background (il suo testo, l’intestazione di un IFC): il documento indica *Lettura dei file in corso…* finché non termina. Gli osservatori leggono; gli editor aggiungono e modificano i documenti aggiunti da loro; i proprietari modificano qualsiasi documento, ne eliminano uno e modificano cartelle e tipi. Se qualcuno ha modificato il documento nello stesso momento, viene riletto e ripeti la modifica.
  - **Un modello di riferimento** (un IFC o un .ifczip di un consulente, di solito di tipo *Modello*) mostra ciò che il server ne ha letto (schema, programma che lo ha scritto, progetto IFC) e, quando la regola IDS del progetto è attiva, i suoi conteggi **IDS**; **Mostra il rapporto** elenca ogni specifica non superata con i relativi elementi. **Apri nel visualizzatore** lo apre nel 3D del browser, in sola lettura, come un progetto a sé: ogni elemento così come lo dà il file. **Apri con il progetto** apre in sola lettura l’ultimo commit del progetto e vi collega il modello (un collegamento di sola lettura, disegnato nelle viste e in 3D: vedi [Collegamenti](import-export.md#links)). Nulla torna sul server; Salva ne conserva una copia su questo computer. Una fascia in basso a sinistra nomina il modello e apre il suo rapporto IDS accanto al 3D; × chiude la fascia.
- **Proposte**: la coda, con quelle in attesa per prime (**Mostra** sceglie le altre: approvate, respinte, ritirate, tutte). **Invia file…** (editor e proprietari) mette in coda disegni e modelli di un altro programma, come avviene per le emissioni di Lapin: **Scegli file…** seleziona PDF, DXF e IFC da questo computer, poi la **Revisione** (P01, C01…), il **Contenitore** (Shared o Published) e il suo **Stato** (S1–S7, oppure A1–A9, B1–B9, CR), il **Numero emissione** (vuoto per il successivo) e una **Nota**; **Invia per l’approvazione** li spedisce. I file mantengono i loro nomi. L’emissione che diventano fa riferimento all’ultimo commit del progetto sul server, quindi un progetto richiede prima almeno un salvataggio sul server. Passano gli stessi controlli (le tavole di un PDF o di un DXF, il nome di ogni file rispetto alla regola di denominazione, gli IFC attraverso i file IDS del progetto, non il modello del progetto stesso) e lo stesso cancello e approvazione; la coda li contrassegna **File da disco**. Fai clic su una proposta per vederne commit, documenti, file e **cancello**: le osservazioni aperte che la bloccano. Un’osservazione è legata a un documento da un collegamento di riferimento `lapin-document:<nome documento>`, impostato da Lapin stesso: un’osservazione creata davanti a una tavola viene legata al documento di quella tavola, e la finestra delle osservazioni mostra, aggiunge e rimuove i documenti di un’osservazione (vedi [Osservazioni](cde.md)); Sincronizza osservazioni invia i legami al server. Senza documenti, la blocca ogni osservazione aperta con priorità Critical. Fai clic su un’osservazione del cancello per aprirla in Osservazioni sul modello (nel progetto aperto qui, dopo Sincronizza osservazioni).
  - **Approva** (con una nota facoltativa) crea il tag di emissione; le osservazioni risolte legate alla proposta vengono chiuse. Finché il cancello non è superato, solo un proprietario approva, spuntando **Approva nonostante le osservazioni aperte** e scrivendo una nota: la deroga e la sua nota vengono conservate.
  - **Respingi** richiede il motivo.
  - **Ritira** spetta all’autore.
  - Ciò che il tuo ruolo e le regole del progetto non consentono è disattivato; l’autore non approva la propria proposta (a meno che non sia l’unico proprietario del progetto).
- **Confronto di consegna**: scegli due revisioni emesse, **Confronta**: i documenti aggiunti, rimossi, modificati (un altro file) e invariati tra le due, e quante parti del modello sono cambiate. **Esporta in XLSX** scrive il rapporto di consegna con questo confronto.
- **Informazioni sul progetto** (quando il server le conserva; vedi [Informazioni sul progetto](#informazioni-sul-progetto) sotto).
- **Registro** (quando il server verifica i documenti): il registro dei documenti del progetto. I proprietari fanno clic su **Importa un registro (CSV o XLSX)…**: la prima riga nomina le colonne, il codice (obbligatorio: `code`, `document`, `cod`…), il titolo, la revisione attesa e qualsiasi valore che il cartiglio deve mostrare (`client`, `beneficiar`…). La scheda mostra i documenti, quali colonne sono state lette e gli **avvisi di importazione** (una riga senza codice, un codice incontrato due volte). Importarlo di nuovo lo sostituisce; **Elimina** lo rimuove. I membri lo leggono.

**Rapporto di consegna (XLSX)** scrive una cartella di lavoro Excel del progetto aperto qui: un foglio **Report** (progetto, server, quando, da chi, i conteggi), **Issues** (numero, titolo, tipo, stato, priorità, assegnatario, scadenza, etichette, date e autori, commenti), **Comments**, il **Journal** (ogni modifica alle osservazioni sul server: chi, quando, valore vecchio e valore nuovo) e, dal Confronto di consegna, il foglio **Handover diff**. Lapin lo scrive da sé; si apre in Excel, LibreOffice e Numbers.

## Informazioni sul progetto

Il server conserva una scheda **informazioni sul progetto** per progetto, con gli stessi campi di **Gestisci → Informazioni sul progetto…** di Lapin: nome del progetto, numero e fase, committente, sito e relativo permesso, progettista, firmatari e parametri propri del progetto. **Salva sul server**, **Scarica le ultime modifiche** e **Sincronizza osservazioni e documenti** li sincronizzano con il progetto aperto in Lapin, campo per campo: un campo modificato in Lapin va sul server, un campo modificato sul server arriva in Lapin (un passo di annullamento), e quando due persone modificano lo stesso campo vince chi salva per ultimo. Una sincronizzazione che porta campi dal server non è una modifica da salvare di nuovo. Alla prima sincronizzazione i valori del server vengono mantenuti e Lapin invia solo i campi che mancano al server.

La scheda **Informazioni sul progetto** di Pubblicazione (nel browser, e in **File → Collabora → Collabora… → Pubblicazione** sul desktop) mostra la scheda:

- **I campi**: gli osservatori li leggono; editor e proprietari li modificano e fanno clic su **Salva**. Vengono inviati solo i campi che hai modificato. Se qualcuno ha modificato la scheda nello stesso momento, viene riletta, le tue modifiche restano nel modulo e salvi di nuovo. Sul desktop, il progetto aperto acquisisce subito la modifica.
- **Proposte aperte**: valori proposti da Archicad ([Invia ad Atrium](archicad.md#send-to-atrium), oppure lo [script da Archicad ad Atrium](archicad-to-atrium.md)) o da un modello IFC caricato nel progetto. Ogni modifica mostra il valore attuale e quello proposto. I proprietari spuntano i valori da acquisire e fanno clic su **Applica i valori spuntati**; i proprietari, e chiunque abbia creato una proposta, possono **Scartarla**. Una proposta più recente dalla stessa fonte sostituisce quella aperta.
- **Dai modelli**: ciò che Archicad o i modelli IFC hanno dichiarato e che nessun campo accoglie (una descrizione, parole chiave, il nome del sito…), in sola lettura.

I parametri propri del progetto sono elencati; li modifichi in Lapin.


Un server CDE come cde.lapinbim.com verifica ogni tavola PDF e DXF emessa da una proposta, spesso proveniente da altri strumenti, non appena viene inviata. Solo gli **errori** bloccano l’approvazione; avvisi e note vengono mostrati.

- **V1**, nomi e revisioni: il codice del file corrisponde alla regola di denominazione del progetto ed è nel registro; la sua revisione è quella della proposta e del registro, e non torna indietro; numero di disegno e revisione nel cartiglio corrispondono a quelli del nome del file.
- **V2**, il cartiglio: trovato, campi obbligatori presenti, revisione, scala e data scritti come tali, data non nel futuro, valori attesi dal registro o dalle impostazioni. Una pagina priva di testo (una scansione) non può essere letta.
- **V3**, una tavola vuota, oppure il disegno spostato fuori dalla pagina al momento della stampa.
- **V4**, un segnaposto: una tavola che contiene poco più di una croce.
- **V5**, una tavola di un altro progetto: il cartiglio nomina un altro progetto, codice o numero di progetto, oppure nella pagina compare una parola chiave di un altro progetto.

Dopo **Invia per l’approvazione**, Gestisci → Emetti… attende le verifiche e mostra ciò che hanno trovato. In **Proposte**, una proposta mostra **Verifiche:** con i conteggi nella coda e, aperta, le verifiche accanto alle osservazioni del cancello e al rapporto: ogni file, cosa non va nell’intero file, poi errori, avvisi e note, ciascuno con la sua pagina. **pagina n** mostra la pagina con ogni riscontro disegnato sopra come un riquadro etichettato con il suo codice; passa il puntatore su un riquadro per leggere cosa segnala; **−** e **+** fanno zoom. Un DXF è mostrato come la sua pagina con il cartiglio letto dal server, non il suo disegno.

Quando le verifiche trovano errori, correggi il file e invialo di nuovo; oppure, se erano errati il registro o le impostazioni di verifica, correggili e fai clic su **Esegui di nuovo le verifiche** (l’autore o un approvatore, mentre la proposta è in attesa): la proposta viene verificata di nuovo con essi. Un proprietario può comunque approvare con **Approva nonostante gli errori** e una nota, come per le osservazioni aperte.

**Regole → Verifiche sui documenti** (le modificano i proprietari; gli altri le leggono):

- **Regola di denominazione**: un’espressione regolare a cui l’intero codice deve corrispondere, come `(?<project>EL24)-[A-Z]{3}-L2-[A-Z0-9]{2}-[A-Z]{2}-[A-Z]-\d{4}` (il gruppo `project` è il campo progetto del codice). **Prova un codice** dice subito se un codice corrisponde.
- **Codice progetto**, **Numero progetto**, **Nome progetto**: ciò con cui confronta V5; **Parole chiave di un altro progetto**, una per riga (il codice o il luogo di un progetto precedente).
- **Valori attesi**: righe `campo = valore` che ogni cartiglio di tavola deve mostrare (le colonne del registro prevalgono su di esse).
- **Una data nel futuro oltre** tot giorni; **Verifiche eseguite**: da V1 a V5, ciascuna attiva o disattiva.
- **Cartiglio**: *Trovato dalle sue etichette* (predefinito: DRAWING NO, TITLE, REVISION, DATE, SCALE, PROJECT e le rispettive forme rumene), oppure *Descritto qui*: un’area fissa in un angolo della pagina (dimensioni e margini in mm) e i campi, ciascuno con il proprio tipo, le etichette dopo cui è stampato, se è obbligatorio, la sua zona nell’area e gli attributi DXF che lo forniscono.

**Salva le impostazioni di verifica** le invia; un valore non accettato dal server viene segnalato accanto al suo campo. Attività mostra ogni esecuzione delle verifiche con quanto trovato.

## IDS sul server

Un server che lo offre (Atrium Server da W6b, come cde.lapinbim.com) verifica anche il modello di ogni proposta rispetto ai **file IDS** del progetto (buildingSMART IDS 1.0, vedi [Verifiche IDS](ids.md)): la copia IFC che Lapin salva con ogni commit, e ciascun file `.ifc` o `.ifczip` emesso dalla proposta.

**Pubblicazione → IDS sul server** elenca i file IDS del progetto con titolo, versione, versioni IFC, quante specifiche contengono, chi li ha caricati e quando. I proprietari fanno clic su **Aggiungi un file IDS…** (un file con lo stesso nome sostituisce quello presente) e sull’icona del cestino per eliminarne uno; gli altri li leggono. Il pulsante di scaricamento conserva una copia; il pulsante elenco apre le specifiche del file: a cosa si applica ciascuna e cosa richiede. Un file non conforme a IDS 1.0 viene rifiutato, con ogni problema rilevato dal server e la relativa riga.

Con un progetto aperto (File → Collabora → Collabora…), i proprietari hanno anche **Metti i file IDS di questo progetto sul server**: elenca i file IDS conservati nel progetto (Gestisci → IDS…), ciascuno **Nuovo** sul server, **Uguale** a uno già lì, oppure **Modificato** (un file con quel nome sul server con contenuto diverso). Spunta quelli da inviare e fai clic su **Copia i file spuntati**; la sostituzione di un file modificato viene prima confermata. Ogni file viaggia per conto suo: uno rifiutato dal server mostra i suoi problemi accanto a sé, mentre gli altri vengono comunque inviati. L’operazione inversa, **Porta i file IDS del server in questo progetto**, è in Gestisci → IDS… (editor e proprietari).

**Regole** ha due interruttori (li modificano i proprietari): **I file IDS vengono eseguiti a ogni proposta**, e **Una specifica IDS non superata blocca l’approvazione** (disattivato, una specifica non superata è un avviso, non un errore).

Le verifiche di una proposta mostrano un gruppo **IDS** dopo i documenti: quante specifiche sono superate e quante falliscono, poi ogni file IDS su ciascun modello, specifica per specifica, **Superata**, **Fallita** o **Saltata** (scritta per un’altra versione IFC). Una non superata mostra cosa richiede, gli elementi non conformi (GlobalId, classe e nome, il requisito, cosa ha l’elemento e cosa è atteso; i primi 50, e quanti altri) e **GlobalId non conformi**, con un pulsante che li copia. Note e avvisi segnalano quando il commit non ha alcuna copia IFC sul server, oppure quando un modello non è stato letto, era troppo grande o ha richiesto troppo tempo.

Prima di inviare, **Gestisci → Emetti… → Sul server CDE → Verifica sul server** (editor e proprietari) salva il progetto sul server ed esegue lì i suoi file IDS su quel commit, mostrando lo stesso rapporto; nulla viene inviato. È la verifica del server stesso, quella che conta per l’approvazione; i file IDS propri del progetto (Gestisci → IDS…) continuano a girare qui prima di Invia per l’approvazione come facevano prima.

## Verifiche interferenze sul server

Un server dotato del motore di Lapin (Atrium Server dove la sua distribuzione ne dispone) esegue anche le **verifiche interferenze** del progetto a ogni proposta: i test impostati in Lapin (Gestisci → Verifica interferenze: insiemi di ricerca, test hard, di gioco e aperture con le rispettive tolleranze, e gli stati assegnati alle interferenze), eseguiti dallo stesso motore del desktop sul commit inviato. Sul server non si configura nulla: modifica i test in Lapin e salva sul server.

Le verifiche di una proposta mostrano un gruppo **Verifiche interferenze sul server**: quante interferenze sono aperte, quante sono **nuove dall’esecuzione precedente** (l’esecuzione della proposta precedente su un altro commit) e quante sono state risolte, poi ciascun test con i suoi conteggi (un test disattivato mostra **non eseguito**). **Mostra le interferenze** le elenca, le nuove per prime: test e numero dell’interferenza, stato, entrambi gli elementi (nome, classe, piano e GlobalId) e di quanto si intersecano. Il pulsante accanto ai conteggi esegue nuovamente i test sul server su quel commit (editor e proprietari); provare così un commit non cambia mai ciò con cui verrà confrontata la proposta successiva. Alla prima esecuzione del progetto sul server ogni interferenza è nuova.

**Regole** ha due righe in più dove il server lo offre (le modificano i proprietari): **Le verifiche interferenze girano a ogni proposta**, e **Nuove interferenze hard bloccano l’approvazione** con **Nuove interferenze hard consentite** (0 per impostazione predefinita). Attivo, una proposta con più nuove interferenze hard (di test hard e aperture, nuove o attive: non quelle verificate o approvate in Lapin) di quante consentite non supera il cancello di pubblicazione, come accade per una specifica IDS non superata; un proprietario può comunque approvarla con una nota. Se il motore del server non riesce a girare, le verifiche lo segnalano come avviso: non blocca mai una proposta.

## Studio del soleggiamento sul server

Dove il server lo offre (la sua distribuzione dispone del modulo urbano di Lapin e della relativa licenza), **Pubblicazione → Studio del soleggiamento** esegue uno studio del soleggiamento sull’ultimo commit del progetto: scegli il **Giorno** (il prossimo solstizio d’inverno per impostazione predefinita) e le **Ore** (locali, `9, 12, 15` oppure `9:30, 14`), e fai clic su **Esegui studio del soleggiamento** (editor e proprietari). Il server calcola le ombre sul terreno a ciascuna ora nel luogo del progetto (la sua georeferenziazione, Gestisci → Posizione; il luogo predefinito di Lapin quando non ne ha una, segnalato dallo studio) e le mostra come immagine, con le ombre di ciascuna ora campite dal chiaro allo scuro, insieme a una tabella per ogni ora: altezza e direzione del sole (azimut da nord) e area delle ombre. Gli studi creati restano elencati dal più recente; lo stesso giorno e le stesse ore richiesti di nuovo sullo stesso commit sostituiscono il relativo studio. La licenza è del server: li vedono tutti i membri del progetto.

## Token di accesso e client IA

Un client IA (Claude Code, Claude Desktop o un altro client del Model Context Protocol) può lavorare per te sui progetti del server: leggere i documenti di riferimento e il testo dei loro file, il registro, i contenitori, le proposte e le osservazioni, e, quando gli consenti di scrivere, aggiungere e compilare documenti di riferimento e commentare le osservazioni. Accede **tramite l’indirizzo del server**, passando da una pagina di accesso del server nel tuo browser (i connettori di claude.ai e gli altri client che accedono da sé), oppure con un **token di accesso** creato da te (Claude Code, script); ha quindi il ruolo del tuo account in ogni progetto, non di più. Approvare e respingere proposte, sostituire, ritirare o eliminare documenti e modificare regole o membri resta alle persone.

**Token di accesso…** (accanto a **Cambia password…**, nella schermata iniziale del browser e in **File → Collabora → Collabora…** sul desktop, una volta connesso al server) elenca i tuoi token: nome, ambito, scadenza e ultimo utilizzo. Compare quando il server offre i token di accesso.

Per collegare un client:

1. Digita un nome per il client (*Claude Code sul portatile d’ufficio*: compare nell’attività del progetto accanto a ciò che il client ha modificato), scegli **Solo lettura** oppure **Lettura e scrittura**, scegli la durata del token (da 30 giorni a un anno; 90 giorni per impostazione predefinita) e fai clic su **Crea un token**.
2. Il token viene mostrato **una sola volta**. Copialo con il pulsante accanto; non può essere mostrato di nuovo (se lo perdi, revocalo e creane un altro).
3. Incollalo **solo nella configurazione del client IA**: mai in una chat, in un documento, in un’e-mail o in un progetto. Chiunque lo possieda opera sul server come te finché non scade o lo revochi. Per Claude Code, il pannello mostra il comando da eseguire, con il token già inserito:

   ```sh
   claude mcp add --transport http atrium https://cde.lapinbim.com/mcp --header "Authorization: Bearer <token>"
   ```

Il pulsante cestino **revoca** un token: i client che lo usano si fermano immediatamente. Cambiare la password, o la disabilitazione del tuo account da parte di un amministratore, revoca anche tutti i tuoi token.

### Collegare un’app tramite l’indirizzo del server

I client che accedono da sé (connettori personalizzati di claude.ai, altri client MCP che seguono il suo accesso) non richiedono alcun token: dai loro l’indirizzo MCP del server, `https://cde.lapinbim.com/mcp` (l’elenco **App connesse** lo mostra con un pulsante di copia). In claude.ai: Impostazioni → Connettori → **Aggiungi connettore personalizzato**, incolla l’indirizzo e collegati.

1. Il client apre la **pagina di accesso del server** nel tuo browser. Controlla che la barra degli indirizzi mostri il tuo server (`cde.lapinbim.com`), poi accedi con e-mail e password. La password va solo al server, mai all’app.
2. La **pagina di consenso** mostra il nome dell’app, il sito a cui torna il browser subito dopo (`claude.ai` per claude.ai), il tuo account e cosa può fare l’app: **leggere** documenti di riferimento, registro, contenitori, proposte e osservazioni dei progetti e, se lo chiede, **modificarli** (aggiungere e compilare documenti di riferimento, commentare osservazioni). Un’app registratasi da sola è contrassegnata: il suo nome è quello dichiarato da essa, quindi prosegui solo se hai avviato tu l’operazione da un’app di cui ti fidi. Anche un’app in esecuzione su questo computer riceve un avviso.
3. Fai clic su **Consenti**, **Consenti solo lettura** (non potrà modificare nulla) o **Nega**. Il browser torna all’app, che ora è collegata.

**App connesse** (in **Token di accesso…**, quando il server lo offre) elenca le app collegate: nome, sito di ritorno, accesso, data di collegamento e ultimo utilizzo. Il pulsante cestino **revoca** un’app: si ferma subito e funziona di nuovo solo se la colleghi ancora. Cambiare la password, o la disabilitazione del tuo account da parte di un amministratore, revoca anche tutte le tue app. Un’app inutilizzata per 30 giorni deve accedere di nuovo.

Ciò che il client modifica compare nell’**Attività** del progetto come qualsiasi altra modifica, indicato come eseguito tramite MCP con il nome del token o dell’app.

Tutto ciò che un client legge viene inviato al fornitore del suo modello: il testo dei documenti e le persone nominate in certificati, estratti tavolari e contratti. Usa un client a cui il tuo studio può inviare tali dati, assegna a un token **Solo lettura** (a un’app **Consenti solo lettura**) a meno che non debba scrivere, e revocalo a lavoro finito. Per gli sviluppatori, gli strumenti e un esempio sono in docs/mcp.md.

## Amministrazione

Un amministratore del server vede **Amministrazione** (nella schermata iniziale del browser; **File → Collabora → Collabora… → Amministrazione…** sul desktop):

- **Account**: ogni account con i suoi progetti. **Crea account** ne crea uno da indirizzo e-mail e nome; il server genera la prima password e la mostra **una sola volta**: copiala e consegnala alla persona. **Disabilita** termina gli accessi della persona e rifiuta i nuovi (progetti, salvataggi e osservazioni restano); **Abilita** la riammette. Il pulsante con la chiave imposta una nuova password, mostrata una sola volta. **Amministratore** assegna o toglie l’amministrazione (non puoi togliertela da solo, né disabilitare te stesso).
- **Nuovo progetto**: un progetto creato sul server, con te come proprietario. Apri la sua pagina per aggiungere i membri.
- **Posta in uscita**: le e-mail scritte dal server (una proposta ai suoi approvatori, approvazione o rifiuto al suo autore, un’osservazione al suo nuovo assegnatario), con il relativo stato. L’invio è disattivato finché l’amministratore del server non configura le impostazioni SMTP; fino ad allora le e-mail restano in attesa nella posta in uscita e nulla va perso.

Il browser non conserva nulla delle password: vengono mostrate una sola volta e poi spariscono.
