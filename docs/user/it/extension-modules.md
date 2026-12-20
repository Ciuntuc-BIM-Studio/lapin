---
title: Moduli di estensione
order: 126.5
summary: Installa un modulo di estensione da Lapin Extensions nell'app desktop: cosa può fare, licenza e contratto di licenza, riavvio, disattivazione, aggiornamento e rimozione, e perché Lapin può rifiutare di caricarne uno.
---

## Che cos'è un modulo di estensione

Un **modulo di estensione** aggiunge strumenti direttamente a Lapin, non solo contenuti alle tue librerie: schede e pulsanti nella barra multifunzione, viste, finestre di dialogo e comandi, con il relativo codice dietro di essi. Un modulo ha una parte di motore (codice .NET compilato), una parte di interfaccia (un plug-in), oppure entrambe. I pacchetti di contenuti (arredi, tipi, tratteggi…) sono solo letti da Lapin; un modulo viene **eseguito**.

Un modulo può quindi fare sul tuo computer **tutto ciò che puoi fare tu**: leggere e modificare i tuoi file, usare la rete, avviare programmi. Lapin lo segnala ovunque lo mostri: **Esegue codice con accesso completo**. Per questo i moduli sono trattati diversamente da tutto il resto del catalogo:

- possono pubblicarne uno solo gli autori inseriti dal curatore del catalogo, e il suo **codice sorgente completo** viene letto e approvato da un revisore prima di entrare nell'elenco;
- il catalogo **ricompila il pacchetto da quel sorgente** e lo pubblica solo se il risultato coincide, byte per byte, con il pacchetto inviato;
- il catalogo lo **firma**, e Lapin verifica la firma e **ogni singolo file** di un modulo installato a ogni avvio.

I moduli funzionano **solo nell'app desktop**. Lapin nel browser li mostra nel catalogo ma non offre **Installa**.

## Prima di installare

Apri **File → Estensioni…**, cerca il modulo in **Sfoglia** e fai clic su di esso. I suoi dettagli indicano, oltre all'autore, alla licenza e alle versioni di Lapin con cui funziona:

- che *un modulo di estensione esegue codice con tutto ciò che puoi fare su questo computer*, che Lapin Extensions ne ha esaminato il sorgente e lo ha firmato, e che è solo per desktop;
- **Chiede di**: che cosa fa con quell'accesso, secondo quanto dichiarato dal suo autore (modificare il progetto aperto, accedere a internet…);
- che cosa contiene, quando il suo autore lo elenca.

La sua pagina sullo store, [store.lapinbim.com](https://store.lapinbim.com), riporta le stesse informazioni in forma più estesa, i moduli di Lapin di cui ha bisogno (un'edizione che ne è priva non può caricarlo), il commit del sorgente da cui il pacchetto è compilato, il testo della licenza e il suo **contratto di licenza**. Scaricare il file da lì chiede prima di accettare tale contratto; non ti serve scaricare il file manualmente, perché Lapin lo scarica per te.

## Installazione

1. Fai clic su **Installa**. Lapin scarica il pacchetto e ne controlla dimensione, SHA-256 e firma del catalogo; un file modificato lungo il percorso viene rifiutato e non si installa nulla.
2. Lapin mostra **Esegue codice con accesso completo** con la licenza del modulo: **OK** prosegue, **Annulla** interrompe.
3. Quando il modulo ha un **contratto di licenza**, Lapin lo mostra subito dopo, con la sua versione: accettalo per installare. Se annulli uno dei due passaggi, il modulo non viene installato (*Non installato: i termini non sono stati accettati.*).
4. **Installate** ora lo elenca con *Si carica al riavvio di Lapin.*, e in cima all'elenco compare *Le modifiche ai moduli di estensione hanno effetto al riavvio di Lapin.* Fai clic su **Riavvia ora**: Lapin salva il tuo lavoro (o lo chiede), si chiude e si riavvia.

Dopo il riavvio, gli strumenti del modulo compaiono dove li ha collocati il suo autore (un proprio gruppo in una scheda della barra multifunzione, un pannello, una finestra). Lapin conserva la versione del contratto che hai accettato; un aggiornamento il cui contratto abbia una nuova versione te lo richiede di nuovo.

## Installate: attiva, disattiva, aggiorna, disinstalla

Ogni modulo in **Installate** mostra **Esegue codice con accesso completo**, un interruttore **Attivo** e ciò che ne ha fatto questo avvio. Ogni modifica ha effetto al riavvio successivo, e **Riavvia ora** compare appena ce n'è una in attesa:

- **Attivo** spento: *Si disattiva al riavvio di Lapin.*, poi *Disattivato.* Il modulo resta installato ma non viene caricato. Riattivalo allo stesso modo.
- **Aggiorna**, quando il catalogo ha una versione più recente: la nuova versione viene scaricata e verificata accanto a quella in esecuzione (*La nuova versione si carica al riavvio di Lapin:* con il suo numero); la vecchia viene rimossa all'avvio successivo.
- **Disinstalla**: *Rimosso al riavvio di Lapin.* I suoi file vengono eliminati al prossimo avvio, prima che venga caricato qualsiasi modulo.

Un progetto in cui hai usato un modulo si apre comunque anche senza di esso, in un'edizione che ne è priva o dopo averlo disinstallato: Lapin mantiene invariato ciò che il modulo ha creato nel progetto e lo risalva così com'è, in modo che nulla vada perso se il modulo viene reinstallato.

## Quando Lapin non carica un modulo

Lapin verifica ogni modulo installato a ogni avvio, e uno che non supera un controllo non viene caricato: Lapin si avvia senza di esso e **Installate** indica *Non caricato:* con il motivo. I motivi più comuni:

| Cosa dice | Cosa fare |
|---|---|
| un suo file *è stato modificato*, oppure *manca* | installalo di nuovo (disinstalla, riavvia, installa) |
| *richiede* un modulo *che questa edizione non possiede* | usa un'edizione di Lapin con quel modulo (Pianificazione e Costi, per un modulo di pianificazione) |
| è stato realizzato per un Lapin più recente | aggiorna Lapin (Aiuto → Controlla aggiornamenti) |
| *Impossibile caricarlo* o *Impossibile avviarlo*, con un errore | è stato compilato contro una versione del motore di Lapin che è cambiata: attendi un aggiornamento o segnalalo al suo autore |

Quando la sua parte di interfaccia non può essere eseguita (richiede un Lapin più recente o fallisce durante il caricamento), Lapin si avvia senza quella parte, avvisa *Estensioni: le loro interfacce non sono state caricate:* con i relativi nomi, e **Installate** mostra *La sua interfaccia è stata esclusa:* con il motivo.

Una versione ritirata da Lapin Extensions dopo la pubblicazione non viene più offerta nel catalogo e Lapin non la installa. Lapin legge l'elenco delle versioni ritirate insieme al catalogo, verifica che sia firmato da Lapin Extensions e lo conserva su questo computer, così vale anche offline. Un modulo di estensione ritirato indica *Ritirato da Lapin Extensions; sarà disattivato al riavvio di Lapin:* con il motivo, e dal riavvio successivo *Ritirato da Lapin Extensions:* (non viene più caricato). Un pacchetto di contenuti ritirato resta installato e lo segnala con il motivo.

Se apri un progetto che contiene i dati di un'estensione che non hai installato (o che hai disattivato), Lapin lo segnala una volta: *Questo progetto usa … (estensione), che non è installata. I suoi dati sono conservati e intatti.* I suoi dati restano nel progetto e vengono salvati com'erano; **Apri Estensioni** porta al catalogo (oppure a **Installate**, se l'avevi solo disattivata) per installarla o riattivarla. Chiudi l'avviso con ✕.

Vedi anche [Estensioni](extensions.md) per il catalogo, i pacchetti di contenuti, gli script e le estensioni a pagamento.
