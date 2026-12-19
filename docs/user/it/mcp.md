---
title: Collega un agente IA
order: 129
summary: Consenti a un agente IA (Claude Code, Claude Desktop, Gemini CLI, OpenCode con un modello locale o qualsiasi client MCP) di lavorare nel Lapin che hai aperto: ? → Collega un agente IA fornisce i comandi da copiare; le sue modifiche appaiono subito e ciascuna è un solo passo di annullamento.
---

Un agente IA può guidare il Lapin che hai aperto, attraverso gli stessi comandi dell’interfaccia. Legge il modello, aggiunge e modifica elementi, richiede quantità e disegni, scrive documenti e salva. Ciò che fa compare subito nella finestra e **ciascuna delle sue modifiche è un solo passo di annullamento**, quindi Ctrl+Z la annulla come qualsiasi cosa fatta da te.

La connessione utilizza il Model Context Protocol (MCP), il modo standard con cui i client IA parlano ai programmi, tramite un piccolo script fornito con Lapin. Funziona **solo con l’app desktop**: la versione browser di Lapin non dispone di un motore sul tuo computer raggiungibile da un agente.

## Che cosa serve

- L’app desktop di Lapin, **aperta** mentre l’agente lavora. Con più istanze di Lapin aperte, l’agente indica quali sono aperte e tu ne nomini una (vedi sotto).
- **Node.js 22 o successivo** sul computer (nodejs.org). Lapin non lo installa. In un terminale, `node --version` mostra la versione installata.
- Un client IA che esegue server MCP sul tuo computer: Claude Code, Claude Desktop, Gemini CLI o un altro.

## Collegarsi dall’app installata

1. Apri **? → Collega un agente IA…**, oppure **File → Collega un agente IA…** (la stessa finestra).
2. La finestra verifica la presenza di Node.js sul tuo computer e lo segnala: **Node 22.x trovato**, **Trovato Node X, serve 22 o successivo**, oppure **Node non trovato** con l’indirizzo per scaricarlo (nodejs.org, con un pulsante che copia il link). Il controllo non blocca mai nulla: i comandi sottostanti restano comunque disponibili.
3. Mostra dove si trova lo script nel tuo Lapin installato e un comando per ciascun tipo di client, con un pulsante **Copia**.
4. **Claude Code**: copia il comando ed eseguilo in un terminale. Ha questa forma

   ```sh
   claude mcp add lapin -- node "/Applications/Lapin.app/Contents/Resources/resources/lapin-mcp.mjs"
   ```

   con il tuo percorso (ha le virgolette perché un percorso può contenere spazi).
5. **Claude Desktop, Gemini CLI e altri client con un’impostazione `mcpServers`**: copia il JSON nel file delle impostazioni del client, poi riavvia il client.

   ```json
   {
     "mcpServers": {
       "lapin": { "command": "node", "args": ["<il percorso mostrato nella finestra>"] }
     }
   }
   ```

   Claude Desktop legge `claude_desktop_config.json` (il suo menu Impostazioni → Sviluppatore → Modifica configurazione lo apre); Gemini CLI legge `settings.json` nella sua cartella `.gemini`. Se il file contiene già `mcpServers`, aggiungi `lapin` accanto agli altri.
6. **OpenCode e un modello locale** (Ollama, LM Studio): copia il comando OpenCode ed eseguilo in un terminale. Aggiunge lo stesso script con il **profilo piccolo**, pensato per i modelli eseguiti sul tuo computer (vedi *Un modello locale* sotto):

   ```sh
   opencode mcp add lapin -- node "<il percorso mostrato nella finestra>" --profile small
   ```
7. Qualsiasi altro client che avvia un server MCP stdio accetta le stesse due parti: il comando `node` e il percorso dello script come argomento.

Poi chiedi all’agente qualcosa sul tuo modello, per esempio «elenca i muri del piano terra». Un modello grande inizia con `lapin_info`, che gli descrive il prodotto, i suoi moduli e ogni comando con i relativi argomenti; uno piccolo invece cerca (`lapin_find`) e legge il riepilogo del progetto (`lapin_overview`), che occupa molto meno spazio.

## Un modello locale (Ollama, LM Studio, OpenCode)

Un agente non deve necessariamente trovarsi nel cloud. OpenCode gira sul tuo computer e individua da solo i modelli di **Ollama** e **LM Studio**, quindi con uno di essi in esecuzione, un modello da 14 a 32 miliardi di parametri può lavorare nel tuo Lapin e nulla esce dal computer. I modelli che chiamano bene gli strumenti, come Qwen3-Coder, sono quelli da provare; sotto circa 7 miliardi le chiamate diventano inaffidabili.

Un modello piccolo ha poco spazio di lettura, quindi il bridge dispone di un **profilo piccolo** (`--profile small`, oppure `LAPIN_MCP_PROFILE=small` nell’ambiente dello script):

- 26 strumenti, ciascuno descritto in una riga, al posto dell’intero elenco di comandi: il modello *cerca* ciò che gli serve (`lapin_find`, `lapin_describe`), legge il progetto in poche righe (`lapin_overview`, `lapin_elements`, `lapin_pick`) e ottiene ogni numero dal motore (`lapin_aggregate`), mai dai propri calcoli.
- Uno strumento dedicato per le modifiche comuni: muri, porte, finestre, solai, pilastri, travi, locali, piani, rinomina, elimina, sposta, copia sui piani e tipo di muro. Tutto il resto passa attraverso `lapin_execute`, con il comando trovato tramite ricerca.
- Una chiamata non riuscita indica cosa non andava e che cosa esiste («Non esiste il piano G1. I piani presenti sono: Piano terra…»), così il modello può riprovare nel modo giusto.

Dai a Ollama un contesto di **almeno 16.000 token** (avvialo con `OLLAMA_CONTEXT_LENGTH=16384`); con il suo valore predefinito breve il modello dimentica l’inizio della conversazione. Un modello piccolo tira ancora a indovinare a volte: controlla quello che ha fatto e annulla ciò che non vuoi.

## Collegarsi dalla cartella dei sorgenti

Se esegui Lapin dai sorgenti (`pnpm dev`), usa invece lo script nel repository, lo stesso che viene incluso nell’app:

```sh
claude mcp add lapin -- node /path/to/lapin-pro/scripts/lapin-mcp.mjs
```

Lo script dell’app è una copia di questo, creata durante la compilazione dell’app, quindi i due si comportano sempre allo stesso modo.

## Che cosa riceve l’agente

| Strumento | Che cosa fa |
|---|---|
| `lapin_find`, `lapin_describe`, `lapin_related` | Cerca i comandi in base a ciò che vuoi fare, poi leggine uno: i suoi argomenti, un esempio e quali comandi creano ciò di cui ha bisogno. |
| `lapin_overview`, `lapin_elements`, `lapin_aggregate` | Il progetto in poche righe (piani con id, elementi per classe, tipi); una pagina di elementi filtrati per classe, piano, tipo o condizioni; conteggi, somme e medie calcolati dal motore. |
| `lapin_neighbors`, `lapin_path`, `lapin_pick` | A che cosa è collegato un elemento, come sono collegati due elementi ed elementi trovati a partire da parole («la porta al primo piano»). |
| `lapin_info` | Il prodotto, i suoi moduli, ogni comando con gli argomenti che legge, le query e le classi con i rispettivi campi. L’agente lo chiama per primo. |
| `lapin_model` | Gli elementi (id, classe, nome, piano, attributi), facoltativamente solo alcune classi. |
| `lapin_execute` | Un comando, per esempio `architecture.addWall`. Le lunghezze sono in metri. |
| `lapin_query` | Una domanda che non modifica nulla: un disegno, un abaco, la quota del terreno in un punto, da che cosa è composto un elemento. |
| `lapin_quantities` | Le quantità di un elemento. |
| `lapin_documents`, `lapin_document_export` | I documenti scritti del progetto e uno esportato come DOCX, ODT o PDF in un percorso sul tuo computer. |
| `lapin_export_jg` | Il modello analitico come JSON di scambio di JG Structures, con il report delle relative verifiche. |
| `lapin_undo`, `lapin_redo` | Un passo indietro o avanti. |
| `lapin_save` | Salva il progetto. |

L’elenco completo, con i dettagli di ciascuno, si trova in `docs/mcp.md` dei sorgenti.

## Una casa da una pianta (skill di Claude Code)

I sorgenti di Lapin includono una **skill di Claude Code**, *plan-to-shell*, che trasforma il disegno della pianta di una casa (un PNG o JPG, un PDF, la foto di uno schizzo) in un modello nel Lapin che hai aperto, tramite lo [Shell](shell.md). Claude legge la pianta e la sua scala (una quota scritta, mai una stimata), ti mostra ciò che ha capito in una tabella (assi, piani, ogni locale con la sua superficie, l’atrio, la scala, i confini aperti e vetrati) e **attende che tu lo confermi o lo corregga**. Poi scrive un notebook e lo esegue: osservi lo shell nella finestra passo dopo passo (il volume, le linee, i locali, i muri tra essi, il piano superiore, lo stile), la casa viene costruita come un unico gruppo e Claude la confronta locale per locale con il disegno, elenca le differenze e propone correzioni, che applica solo quando le scegli tu.

Per usarla da qualsiasi cartella:

1. Copia la cartella `.claude/skills/plan-to-shell` dei sorgenti di Lapin ([su GitHub](https://github.com/Ciuntuc-BIM-Studio/lapin/tree/main/.claude/skills/plan-to-shell)) in `~/.claude/skills/` (su Windows `%USERPROFILE%\.claude\skills\`), in modo da avere `~/.claude/skills/plan-to-shell/SKILL.md`.
2. Assicurati di avere Python 3.11 o successivo sul computer (`python3 --version`). La skill usa il pacchetto `lapinbim` contenuto all’interno dell’app installata; su macOS lo trova da sola, altrove Claude chiede la cartella: la cartella `python` accanto al percorso dello script mostrato da **? → Collega un agente IA**.
3. Apri Lapin con un nuovo progetto (**File → Nuovo**) e, facoltativamente, collegalo come sopra in modo che Claude possa anche leggere il modello tramite MCP.
4. In Claude Code, dagli il disegno e chiedi: *«modella questa casa in Lapin da questa pianta»*, *«model this house in Lapin from this plan»*, *«fă casa din planul ăsta»*. La skill si avvia da sola su parole come plan, drawing, sketch, shell; puoi anche richiamarla per nome, `/plan-to-shell`.

Il notebook che scrive viene salvato nei tuoi script (pannello Script → **Miei**): cambia un numero nella sua prima cella ed **Esegui tutto**, e la casa si aggiorna mantenendo gli stessi ID. Fai doppio clic sulla casa per modificarla nella modalità di modifica dello shell; **Esplodi** la trasforma in elementi normali. La skill richiede un Lapin abbastanza recente da avere **Aggiungi piano sopra** nello shell; con una versione più vecchia lo segnala.

## Più istanze di Lapin aperte

Con una sola istanza di Lapin aperta lo script la trova da solo. Con più istanze aperte, la risposta dell’agente le elenca; per sceglierne una, imposta una variabile d’ambiente per lo script: `LAPIN_PROJECT` (una parte del nome o del percorso del progetto) oppure `LAPIN_PORT`. In Claude Code:

```sh
claude mcp add lapin -e LAPIN_PROJECT=House -- node "<percorso>"
```

In un’impostazione `mcpServers`, aggiungi `"env": { "LAPIN_PROJECT": "House" }` accanto a `command` e `args`.

## Buono a sapersi

- L’agente raggiunge Lapin solo sul **tuo computer**: il motore è in ascolto su 127.0.0.1 e nulla viene inviato altrove dallo script. Ciò che il client IA stesso invia al proprio fornitore riguarda quel client, quindi leggine i termini prima di fargli vedere un progetto riservato.
- Un agente può commettere errori. Controlla ciò che ha fatto e annulla qualsiasi passaggio che non desideri.
- Questo è separato dall’**indirizzo MCP del server CDE**, che consente a un client IA di accedere ai documenti e alle emissioni di un progetto su Atrium Server, senza Lapin aperto. Quello si configura in [Lavorare su un server CDE](cde-server.md).

Per usare un notebook Python al posto di un agente, vedi [Notebook Jupyter](python.md#jupyter-notebooks): lo stesso Lapin può essere guidato da entrambi contemporaneamente.
