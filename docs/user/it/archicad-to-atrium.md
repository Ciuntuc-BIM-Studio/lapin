---
title: Da Archicad al CDE
order: 128
summary: Invia il modello aperto in Archicad al tuo progetto CDE come documento di riferimento con un solo comando, senza aprire Lapin, usando Tapir e un token di accesso personale.
---

Se il tuo studio disegna in Archicad e conserva i propri documenti su un server CDE (Atrium Server, come cde.lapinbim.com), un piccolo script può salvare il modello aperto come file IFC e aggiungerlo a un progetto come **documento di riferimento di tipo Modello**, dal terminale e con Lapin chiuso. Lo script è `scripts/archicad-to-atrium.mjs` nel repository di Lapin. Richiede Node 22 e nient’altro (nessun pacchetto aggiuntivo).

Con Lapin aperto, l’altra strada è **File → Archicad → Ricevi…**, poi **Salva sul server**; questa pagina riguarda il caso in cui vuoi soltanto inviare il file al CDE.

## Configurazione iniziale (una sola volta)

1. **Installa Tapir** in Archicad: scarica il componente aggiuntivo per la tua versione di Archicad dalle [release di Tapir](https://github.com/ENZYME-APD/tapir-archicad-automation/releases) (licenza MIT), copialo nella cartella degli add-on di Archicad e riavvia Archicad. Lo script richiede **Tapir 2.0 o successivo**; ti avvisa se è più vecchio.
2. **Crea un token di accesso** nel CDE: accedi al server, apri **Token di accesso**, **Nuovo token**, dagli un nome, l’ambito **lettura+scrittura** e una scadenza, quindi copialo quando viene mostrato (viene mostrato una sola volta).
3. **Imposta il token nell’ambiente**, mai sulla riga di comando, in un progetto o in una chat:

   ```sh
   export ATRIUM_TOKEN=atrium_pat_…
   ```

   Su Windows PowerShell: `$env:ATRIUM_TOKEN = "atrium_pat_…"`. Un token scade alla data impostata e puoi revocarlo in qualsiasi momento dallo stesso pannello.

## Esecuzione

Apri il progetto in Archicad, poi, dalla cartella di Lapin:

```sh
node scripts/archicad-to-atrium.mjs --project <id del progetto>
```

Lo script trova l’istanza di Archicad in esecuzione (porte 19723–19744), salva l’IFC in un file temporaneo usando il traduttore di esportazione che userebbe la normale finestra Salva di Archicad, lo invia al server e stampa ciò che ha aggiunto: dimensione del file, SHA-256, ID del documento e relativa cartella. Il file temporaneo viene poi eliminato. Senza `--project` usa il tuo unico progetto, oppure li elenca.

| Opzione | Cosa fa |
|---|---|
| `--server <url>` | L’indirizzo del CDE; `https://cde.lapinbim.com` per impostazione predefinita. Per un server sul tuo computer, `http://127.0.0.1:5280`. |
| `--project <id>` | Il progetto; se omesso e hai più progetti, lo script li elenca. |
| `--title`, `--discipline`, `--phase`, `--folder` | I campi del documento. La cartella predefinita è quella del tipo Modello. |
| `--port <n>` | Quale istanza di Archicad usare quando ne sono aperte più d’una; `--list-instances` le elenca con i nomi dei rispettivi progetti. |
| `--translator <name>` | Un traduttore di esportazione IFC per nome; `--list-translators` li elenca. `--elements` sceglie poi cosa esportare. |
| `--ifczip` | Salva un `.ifczip` compresso (scritto da Archicad), molto più leggero. |
| `--out <file>` | Conserva l’IFC in questo percorso. |
| `--no-project-info` | Non propone le Informazioni progetto di Archicad (vedi sotto). |
| `--dry-run` | Esporta il file e si ferma; non invia nulla al server. |

Codici di uscita: 0 riuscito, 1 errore, 2 uso errato, 3 Archicad o Tapir, 4 server (token, permessi, rifiuto).

Dopo il modello, lo script legge le **Informazioni progetto** di Archicad e le propone per le informazioni del progetto sul server (lo strumento MCP `cde_project_info_propose`, fonte Archicad, indicando il documento appena aggiunto). Stampa il numero della proposta e quante modifiche contiene, oppure segnala che non c’è alcuna differenza. Un proprietario la applica nella scheda **Pubblicazione → Informazioni sul progetto** del CDE; fino ad allora sul server non cambia nulla. Se Archicad ha una finestra di dialogo aperta, oppure il server è precedente a questa funzione, lo script lo segnala e il modello resta comunque aggiunto. `--no-project-info` salta questo passaggio.

## Buono a sapersi

- Lo script si limita a **leggere** da Archicad e a salvare un file nella cartella temporanea. Non salva, non modifica e non chiude il progetto.
- Archicad risponde "ongoing user input" mentre è aperto un comando o una finestra di dialogo; lo script attende che si liberi.
- La **modalità demo** di Archicad esporta normalmente il modello. Un traduttore indicato per nome può essere rifiutato (l’esportazione risponde allora "Failed to save the project as IFC"); ometti `--translator` per usare quello predefinito di Archicad.
- Un file fino a 12 MiB passa direttamente nella chiamata; uno più grande usa il caricamento riprendibile del server, a blocchi, e riparte da dove si era interrotto se lo esegui di nuovo.
- Il token raggiunge soltanto l’indirizzo MCP del server; lo script non lo scrive mai su disco.

## Dalla palette Python di Archicad

Lo script è un programma da riga di comando. Se la tua palette Python esegue un Python normale, può avviarlo con `subprocess.run(["node", "scripts/archicad-to-atrium.mjs", "--project", "<id>"], env={**os.environ, "ATRIUM_TOKEN": token})`, prendendo il token dall’ambiente. Non abbiamo testato questa modalità dalla palette, quindi eseguilo da terminale se lì non dovesse funzionare.
