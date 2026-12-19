---
title: Tilslut en AI-agent
order: 129
summary: Lad en AI-agent (Claude Code, Claude Desktop, Gemini CLI, OpenCode med en lokal model eller enhver MCP-klient) arbejde i den Lapin, du har åben: ? → Tilslut en AI-agent giver kommandoerne til at kopiere; dens ændringer vises med det samme og udgør ét fortryd-trin hver.
---

En AI-agent kan styre den Lapin, du har åben, gennem de samme kommandoer som brugerfladen. Den læser modellen, tilføjer og ændrer elementer, beder om mængder og tegninger, skriver dokumenter og gemmer. Det, den gør, ses i vinduet med det samme, og **hver af dens ændringer er ét fortryd-trin**, så Ctrl+Z tager det tilbage ligesom alt, du selv har gjort.

Forbindelsen bruger Model Context Protocol (MCP), den standardmåde AI-klienter taler med programmer på, via et lille script, der følger med Lapin. Det virker **kun med desktop-appen**: browserversionen af Lapin har ingen motor på din computer, som en agent kan nå.

## Det skal du bruge

- Lapin desktop-appen, **åben** mens agenten arbejder. Med flere Lapin-vinduer åbne fortæller agenten, hvilke der er åbne, og du nævner ét (se nedenfor).
- **Node.js 22 eller nyere** på computeren (nodejs.org). Lapin installerer den ikke. I en terminal viser `node --version`, hvad du har.
- En AI-klient, der kører MCP-servere på din computer: Claude Code, Claude Desktop, Gemini CLI eller en anden.

## Tilslut fra det installerede program

1. Åbn **? → Tilslut en AI-agent…** eller **Filer → Tilslut en AI-agent…** (det samme vindue).
2. Vinduet tjekker for Node.js på din computer og fortæller resultatet: **Node 22.x fundet**, **Node X fundet, 22 eller nyere kræves** eller **Node ikke fundet** med adressen til at hente den (nodejs.org, med en knap der kopierer linket). Tjekket blokerer aldrig noget: kommandoerne nedenfor forbliver tilgængelige uanset hvad.
3. Det viser, hvor scriptet ligger i din installerede Lapin, og en kommando til hver slags klient med en **Kopiér**-knap.
4. **Claude Code**: kopiér kommandoen og kør den i en terminal. Den ser sådan ud

   ```sh
   claude mcp add lapin -- node "/Applications/Lapin.app/Contents/Resources/resources/lapin-mcp.mjs"
   ```

   med din egen sti (den har anførselstegn, fordi en sti kan indeholde mellemrum).
5. **Claude Desktop, Gemini CLI og andre klienter med en `mcpServers`-indstilling**: kopiér JSON-koden ind i klientens indstillingsfil, og genstart derefter klienten.

   ```json
   {
     "mcpServers": {
       "lapin": { "command": "node", "args": ["<the path shown in the window>"] }
     }
   }
   ```

   Claude Desktop læser `claude_desktop_config.json` (dens Settings → Developer → Edit Config åbner den); Gemini CLI læser `settings.json` i sin `.gemini`-mappe. Hvis filen allerede har `mcpServers`, tilføjes `lapin` ved siden af de øvrige.
6. **OpenCode og en lokal model** (Ollama, LM Studio): kopiér OpenCode-kommandoen og kør den i en terminal. Den tilføjer det samme script med den **lille profil**, lavet til modeller, der kører på din egen computer (se *En lokal model* nedenfor):

   ```sh
   opencode mcp add lapin -- node "<the path shown in the window>" --profile small
   ```
7. Enhver anden klient, der starter en stdio MCP-server, tager de samme to dele: kommandoen `node` og stien til scriptet som argument.

Spørg derefter agenten om din model, for eksempel "list the walls of the ground floor". En stor model starter med `lapin_info`, som fortæller den om produktet, dets moduler og hver kommando med dens argumenter; en lille model søger (`lapin_find`) og læser projektets oversigt (`lapin_overview`) i stedet, hvilket fylder langt mindre.

## En lokal model (Ollama, LM Studio, OpenCode)

En agent behøver ikke ligge i skyen. OpenCode kører på din computer og finder selv modellerne fra **Ollama** og **LM Studio**, så med en af dem kørende kan en model på 14 til 32 milliarder parametre arbejde i din Lapin, uden at noget forlader computeren. Modeller, der kalder værktøjer godt, såsom Qwen3-Coder, er dem, man bør prøve; under omkring 7 milliarder bliver kaldene upålidelige.

En lille model har lidt plads at læse på, så broen har en **lille profil** (`--profile small`, eller `LAPIN_MCP_PROFILE=small` i scriptets miljø):

- 26 værktøjer, hvert beskrevet på én linje, i stedet for hele kommandolisten: modellen *søger* efter det, den har brug for (`lapin_find`, `lapin_describe`), læser projektet på få linjer (`lapin_overview`, `lapin_elements`, `lapin_pick`) og får alle tal fra motoren (`lapin_aggregate`), aldrig fra sine egne sammentællinger.
- Et eget værktøj til de gængse ændringer: vægge, døre, vinduer, dæk, søjler, bjælker, rum, etager, omdøb, slet, flyt, kopiér til etager og vægtypen. Alt andet går gennem `lapin_execute` med den kommando, der findes via søgning.
- Et fejlslagent kald fortæller, hvad der var galt, og hvad der findes ("There is no storey G1. The storeys there are: Ground floor …"), så modellen kan prøve rigtigt næste gang.

Giv Ollama en kontekst på **mindst 16.000 tokens** (start den med `OLLAMA_CONTEXT_LENGTH=16384`); med dens korte standardværdi glemmer modellen begyndelsen af samtalen. En lille model gætter stadig nogle gange: se på det, den gjorde, og fortryd det, du ikke vil beholde.

## Tilslut fra kildemappen

Hvis du kører Lapin fra dens kildekode (`pnpm dev`), bruger du i stedet scriptet i repositoriet, det samme som appen bærer:

```sh
claude mcp add lapin -- node /path/to/lapin-pro/scripts/lapin-mcp.mjs
```

Appens script er en kopi af dette, lavet når appen bygges, så de to opfører sig altid ens.

## Hvad agenten får

| Værktøj | Hvad det gør |
|---|---|
| `lapin_find`, `lapin_describe`, `lapin_related` | Søg i kommandoerne ud fra, hvad du vil gøre, og læs derefter én: dens argumenter, et eksempel og hvilke kommandoer der laver det, den behøver. |
| `lapin_overview`, `lapin_elements`, `lapin_aggregate` | Projektet på få linjer (etager med id'er, elementer efter klasse, typer); en side med elementer valgt efter klasse, etage, type eller betingelser; optællinger, summer og gennemsnit udregnet af motoren. |
| `lapin_neighbors`, `lapin_path`, `lapin_pick` | Hvad et element er bundet til, hvordan to elementer er forbundet, og elementer fundet ud fra ord ("the door on the first floor"). |
| `lapin_info` | Produktet, dets moduler, hver kommando med de argumenter den læser, forespørgslerne og klasserne med deres felter. Agenten kalder den først. |
| `lapin_model` | Elementerne (id, klasse, navn, etage, attributter), valgfrit kun nogle klasser. |
| `lapin_execute` | Én kommando, for eksempel `architecture.addWall`. Længder er i meter. |
| `lapin_query` | Et spørgsmål, der intet ændrer: en tegning, et skema, terrænhøjden i et punkt, hvad et element er bygget af. |
| `lapin_quantities` | Et elements mængder. |
| `lapin_documents`, `lapin_document_export` | Projektets skriftlige dokumenter, og ét skrevet som DOCX, ODT eller PDF til en sti på din computer. |
| `lapin_export_jg` | Analysemodellen som JG Structures' udvekslings-JSON, med rapporten over dens kontroller. |
| `lapin_undo`, `lapin_redo` | Et trin tilbage eller frem. |
| `lapin_save` | Gem projektet. |

Den fulde liste med detaljerne for hvert værktøj findes i `docs/mcp.md` i kildekoden.

## Et hus ud fra en tegning (Claude Code-skill)

Lapins kildekode indeholder en **Claude Code-skill**, *plan-to-shell*, der forvandler en tegning af en husplan (en PNG eller JPG, en PDF, et foto af en skitse) til en model i den Lapin, du har åben, gennem [Skallen](shell.md). Claude aflæser planen og dens målestok (et påskrevet mål, aldrig et gæt), viser dig i en tabel, hvad den har forstået (akser, etager, hvert rum med areal, gang, trappe, åbne og glasafgrænsninger), og **venter på, at du bekræfter eller retter det**. Derefter skriver den en notesbog og kører den: du følger skallen i vinduet trin for trin (bygningskroppen, linjerne, rummene, væggene imellem dem, overetagen, stilen), huset bygges som én gruppe, og Claude sammenligner det med tegningen rum for rum, oplister forskellene og foreslår rettelser, som den kun udfører, når du vælger dem.

Sådan bruger du den fra en hvilken som helst mappe:

1. Kopiér mappen `.claude/skills/plan-to-shell` fra Lapins kildekode ([på GitHub](https://github.com/Ciuntuc-BIM-Studio/lapin/tree/main/.claude/skills/plan-to-shell)) ind i `~/.claude/skills/` (på Windows `%USERPROFILE%\.claude\skills\`), så du har `~/.claude/skills/plan-to-shell/SKILL.md`.
2. Hav Python 3.11 eller nyere på computeren (`python3 --version`). Skillen bruger pakken `lapinbim`, som ligger inde i den installerede app; på macOS finder den den selv, andre steder spørger Claude efter mappen: mappen `python` ved siden af scriptstien, som **? → Tilslut en AI-agent** viser.
3. Åbn Lapin med et nyt projekt (**Filer → Nyt**), og tilslut den eventuelt som ovenfor, så Claude også kan læse modellen via MCP.
4. I Claude Code giver du den tegningen og beder om: *"model this house in Lapin from this plan"*, *"fă casa din planul ăsta"*. Skillen starter af sig selv på ord som plan, tegning, skitse, shell; du kan også kalde den ved navn, `/plan-to-shell`.

Notesbogen, den skriver, gemmes i dine scripts (Script-panelet → **Mine**): ændr et tal i dens første celle og kør **Kør alle**, så følger huset med de samme ID'er. Dobbeltklik på huset for at ændre det i skallens redigeringstilstand; **Eksplodér** gør det til almindelige elementer. Skillen kræver en Lapin, der er ny nok til at have **Tilføj etage ovenpå** i skallen; med en ældre udgave siger den det.

## Flere Lapin-vinduer åbne

Med én Lapin åben finder scriptet den selv. Med flere åbne oplister agentens svar dem; for at vælge én sætter du en miljøvariabel til scriptet: `LAPIN_PROJECT` (en del af projektets navn eller sti) eller `LAPIN_PORT`. I Claude Code:

```sh
claude mcp add lapin -e LAPIN_PROJECT=House -- node "<path>"
```

I en `mcpServers`-indstilling tilføjer du `"env": { "LAPIN_PROJECT": "House" }` ved siden af `command` og `args`.

## Godt at vide

- Agenten når kun Lapin på **din egen computer**: motoren lytter på 127.0.0.1, og intet sendes nogen steder hen af scriptet. Hvad AI-klienten selv sender til sin udbyder, er den klients sag, så læs dens vilkår, før du lader den se et fortroligt projekt.
- En agent kan begå fejl. Se efter, hvad den har gjort, og fortryd ethvert trin, du ikke ønsker.
- Dette er adskilt fra **CDE-serverens MCP-adresse**, som lader en AI-klient nå et projekts dokumenter og udgivelser på Atrium Server uden nogen Lapin åben. Den sættes op i [Arbejde på en CDE-server](cde-server.md).

Fra en Python-notesbog i stedet for en agent, se [Jupyter-notesbøger](python.md#jupyter-notebooks): den samme Lapin kan styres af begge på én gang.
