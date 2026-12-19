---
title: Verifiche IDS
order: 127
summary: Verifica il modello rispetto a un file IDS (buildingSMART IDS 1.0), i requisiti informativi consegnati da un committente o da un BIM manager; vedi cosa non va e dove, trasforma le non conformità in osservazioni, esporta un report ed esegui le verifiche prima che un’emissione parta verso il server CDE.
---

Un **IDS** (Information Delivery Specification) è un piccolo file, `.ids`, che stabilisce che cosa deve contenere un modello: quali classi e tipi, quali attributi, insiemi di proprietà e valori, classificazioni, materiali e che cosa fa parte di che cosa. I committenti e i BIM manager li scrivono con qualsiasi editor IDS; Lapin legge IDS 1.0, lo standard buildingSMART, e verifica il modello rispetto a esso.

Lapin verifica il modello **così come lo scrive la sua esportazione IFC**: quello che un altro strumento troverebbe nell’IFC che consegni. Gli insiemi di proprietà propri di Lapin (`Lapin_Intent`, `Lapin_Parameters`, i tuoi insiemi), i tipi, gli insiemi di strati con i loro materiali, le classificazioni che hai assegnato e i piani possono essere tutti richiesti.

## Aggiungere un file IDS

Apri **Gestisci → IDS…** e fai clic su **Aggiungi file IDS…**. Il file viene conservato nel progetto, quindi viaggia con il file `.lapin` e con i salvataggi su un server CDE. Aggiungerlo di nuovo (una versione più recente con lo stesso nome di file) lo sostituisce; il pulsante del cestino lo rimuove. Ogni operazione può essere annullata.

Un file che non è IDS 1.0 viene rifiutato, indicando ogni problema e la relativa riga: una versione IFC sconosciuta, una proprietà con un valore ma senza tipo di dati, un requisito facoltativo senza nulla da verificare, un valore che non è un numero dove è richiesto un numero, un’espressione regolare non valida.

## Eseguire la verifica

Fai clic su **Esegui la verifica**. Ogni specifica di ciascun file mostra:

- **Superata**, **Non superata** o **Saltata** (scritta per una versione IFC diversa da quella del modello);
- a quanti elementi si applica e quanti la superano. Una specifica *obbligatoria* non è superata quando nessun elemento del modello corrisponde a ciò a cui si applica; una specifica *proibita* non è superata quando ne corrisponde almeno uno.

![IDS: le specifiche con il loro risultato, una non superata aperta](shots/ids-results.webp)

Fai clic su una specifica per aprirla: la sua descrizione, le istruzioni, i requisiti e ogni non conformità, con l’elemento, ciò che possiede e ciò che è richiesto (per esempio *nessun Office_Data.Code — Office_Data.Code*). Fai clic su una non conformità per selezionare l’elemento e vederlo in 3D; **Seleziona gli elementi non conformi** li seleziona tutti. Un modello grande elenca le prime non conformità; **Altre** carica le restanti.

La verifica legge i valori come stabilisce IDS: i testi esattamente, i numeri in metri, metri quadrati e metri cubi qualunque siano le unità usate dal modello, entro un milionesimo; **true** e **false** per sì e no. Non modifica nulla nel modello.

## Osservazioni e report

**Crea osservazioni** crea un’osservazione (un topic BCF) per ogni specifica non superata, con i suoi elementi non conformi selezionati e le non conformità nella descrizione, in un solo passo di annullamento. Eseguire di nuovo la verifica e creare di nuovo le osservazioni aggiorna le stesse osservazioni anziché aggiungerne di nuove. Su un progetto conservato su un server CDE le osservazioni vengono inviate al server con **Sincronizza osservazioni**, subito quando hai effettuato l’accesso.

**Report (XLSX)** scrive una cartella di lavoro: un riepilogo, ogni specifica, ogni non conformità con il proprio GlobalId.

## Prima che un’emissione parta verso il server CDE

Quando il progetto contiene file IDS, **Gestisci → Emetti… → Sul server CDE** li esegue prima di **Invia per approvazione** ed elenca ciò che non è superato. Con l’impostazione del progetto attiva (**Una specifica non superata ferma l’invio**, in Gestisci → IDS…), l’invio attende che le non conformità siano risolte, oppure che tu spunti **Invia nonostante le non conformità IDS** e scriva il motivo: la nota parte con l’invio, così l’approvatore può leggerla. Lo stesso vale per **Crea subito il tag di emissione**. **Esegui prima di Invia per approvazione** disattiva la verifica per il progetto.

In **File → Collabora → Collabora… → Pubblicazione**, la scheda **IDS** è lo stesso pannello.

## File IDS sul server CDE

Un server CDE può conservare propri file IDS per un progetto e verificare il modello di ogni invio rispetto a essi, tenendo conto dei risultati nell’approvazione: vedi [IDS sul server](cde-server.md#ids-on-the-server). **Verifica sul server**, in Gestisci → Emetti… → Sul server CDE, li esegue sul commit appena salvato prima dell’invio. I file conservati nel progetto (questo pannello) e quelli sul server sono separati, e vengono copiati tra loro solo quando lo richiedi: **Porta i file IDS del server in questo progetto** (in questo pannello, per editor e proprietari, quando il server del progetto offre IDS) elenca i file del server, ciascuno indicato come **Nuovo**, **Uguale** o **Modificato** (un file con lo stesso nome qui ma contenuto diverso); spunta quelli che vuoi e fai clic su **Copia i file spuntati**. La sostituzione di un file modificato viene prima confermata, ed entrano tutti in un solo passo di annullamento. Nell’altro senso, i proprietari usano **Metti i file IDS di questo progetto sul server** in Pubblicazione → IDS sul server.

## Che cosa non verifica IDS 1.0

IDS 1.0 non legge la geometria, le interferenze né i calcoli: per quelli, usa [Rilevamento interferenze](clash.md) e le [verifiche prima di un’emissione](cde.md). La mappatura di IFC2X3 dalle classi di occorrenza ai tipi non viene applicata (Lapin scrive IFC4).
