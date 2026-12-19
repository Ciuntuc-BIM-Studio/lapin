---
title: Anslut en AI-agent
order: 129
summary: "Låt en AI-agent (Claude Code, Claude Desktop, Gemini CLI, OpenCode med en lokal modell eller valfri MCP-klient) arbeta i det Lapin du har öppet: ? → Anslut en AI-agent ger kommandona att kopiera; dess ändringar syns direkt och är ett ångra-steg vardera."
---

En AI-agent kan styra det Lapin du har öppet genom samma kommandon som gränssnittet använder. Den läser modellen, lägger till och ändrar element, begär mängder och ritningar, skriver dokument och sparar. Det den gör syns i fönstret på en gång, och **var och en av dess ändringar är ett ångra-steg**, så Ctrl+Z tar tillbaka det precis som allt du gör själv.

Anslutningen använder Model Context Protocol (MCP), standardsättet för AI-klienter att prata med program, via ett litet skript som följer med Lapin. Det fungerar **endast med skrivbordsappen**: webbläsarversionen av Lapin har ingen motor på din dator som en agent kan nå.

## Det du behöver

- Skrivbordsappen Lapin, **öppen** medan agenten arbetar. Med flera Lapin öppna anger agenten vilka som är öppna och du namnger ett (se nedan).
- **Node.js 22 eller nyare** på datorn (nodejs.org). Lapin installerar det inte. I en terminal visar `node --version` vad du har.
- En AI-klient som kör MCP-servrar på din dator: Claude Code, Claude Desktop, Gemini CLI eller en annan.

## Anslut från den installerade appen

1. Öppna **? → Anslut en AI-agent…**, eller **Arkiv → Anslut en AI-agent…** (samma fönster).
2. Fönstret letar efter Node.js på datorn och visar resultatet: **Node 22.x hittad**, **Node X hittad, 22 eller nyare krävs**, eller **Node hittades inte** med adressen för att hämta det (nodejs.org, med en knapp som kopierar länken). Kontrollen blockerar aldrig någonting: kommandona nedan är tillgängliga oavsett vilket.
3. Det visar var skriptet ligger i ditt installerade Lapin och ett kommando för varje typ av klient, med en knapp för **Kopiera**.
4. **Claude Code**: kopiera kommandot och kör det i en terminal. Det ser ut som

   ```sh
   claude mcp add lapin -- node "/Applications/Lapin.app/Contents/Resources/resources/lapin-mcp.mjs"
   ```

   med din egen sökväg (den har citattecken eftersom en sökväg kan innehålla mellanslag).
5. **Claude Desktop, Gemini CLI och andra klienter med en `mcpServers`-inställning**: kopiera JSON-koden till klientens inställningsfil och starta sedan om klienten.

   ```json
   {
     "mcpServers": {
       "lapin": { "command": "node", "args": ["<the path shown in the window>"] }
     }
   }
   ```

   Claude Desktop läser `claude_desktop_config.json` (dess Settings → Developer → Edit Config öppnar den); Gemini CLI läser `settings.json` i sin `.gemini`-mapp. Om filen redan har `mcpServers` lägger du till `lapin` bredvid de andra.
6. **OpenCode och en lokal modell** (Ollama, LM Studio): kopiera OpenCode-kommandot och kör det i en terminal. Det lägger till samma skript med **small-profilen**, gjord för modeller som körs på din egen dator (se *En lokal modell* nedan):

   ```sh
   opencode mcp add lapin -- node "<the path shown in the window>" --profile small
   ```
7. Varje annan klient som startar en stdio-baserad MCP-server tar samma två delar: kommandot `node` och skriptets sökväg som argument.

Fråga sedan agenten om din modell, till exempel "lista väggarna på bottenvåningen". En stor modell börjar med `lapin_info`, som talar om produkten, dess moduler och varje kommando med dess argument; en liten söker i stället (`lapin_find`) och läser projektets översikt (`lapin_overview`), vilket får plats på betydligt mindre utrymme.

## En lokal modell (Ollama, LM Studio, OpenCode)

En agent behöver inte ligga i molnet. OpenCode körs på din dator och hittar modellerna i **Ollama** och **LM Studio** av sig självt, så med en av dem igång kan en modell med 14 till 32 miljarder parametrar arbeta i ditt Lapin utan att något lämnar datorn. Modeller som är bra på verktygsanrop, som Qwen3-Coder, är de man bör testa; under ungefär 7 miljarder blir anropen opålitliga.

En liten modell har begränsat utrymme att läsa, så bryggan har en **small-profil** (`--profile small`, eller `LAPIN_MCP_PROFILE=small` i skriptets miljö):

- 26 verktyg, vart och ett beskrivet på en rad, i stället för hela listan med kommandon: modellen *söker* efter det den behöver (`lapin_find`, `lapin_describe`), läser projektet på några rader (`lapin_overview`, `lapin_elements`, `lapin_pick`) och hämtar alla siffror från motorn (`lapin_aggregate`), aldrig från sina egna summor.
- Ett eget verktyg för de vanliga ändringarna: väggar, dörrar, fönster, bjälklag, pelare, balkar, rum, våningar, byta namn, ta bort, flytta, kopiera till våningar samt väggtyp. Allt annat går via `lapin_execute`, med det kommando som hittats genom sökning.
- Ett misslyckat anrop talar om vad som blev fel och vad som finns ("There is no storey G1. The storeys there are: Ground floor …"), så att modellen kan försöka igen på rätt sätt.

Ge Ollama en kontext på **minst 16 000 tokens** (starta den med `OLLAMA_CONTEXT_LENGTH=16384`); med dess korta standardvärde glömmer modellen början av konversationen. En liten modell gissar fortfarande ibland: titta på vad den gjorde och ångra det du inte vill behålla.

## Anslut från källkodsmappen

Om du kör Lapin från källkoden (`pnpm dev`) använder du i stället skriptet i arkivet, samma som appen bär med sig:

```sh
claude mcp add lapin -- node /path/to/lapin-pro/scripts/lapin-mcp.mjs
```

Appens skript är en kopia av detta, skapad när appen byggs, så de två beter sig alltid likadant.

## Det agenten får tillgång till

| Verktyg | Vad det gör |
|---|---|
| `lapin_find`, `lapin_describe`, `lapin_related` | Söker bland kommandona efter vad du vill göra och läser sedan ett: dess argument, ett exempel och vilka kommandon som skapar det som behövs. |
| `lapin_overview`, `lapin_elements`, `lapin_aggregate` | Projektet på några rader (våningar med id:n, element per klass, typer); en sida med element valda efter klass, våning, typ eller villkor; antal, summor och medelvärden beräknade av motorn. |
| `lapin_neighbors`, `lapin_path`, `lapin_pick` | Vad ett element är kopplat till, hur två element hänger ihop, och element hittade utifrån ord ("dörren på första våningen"). |
| `lapin_info` | Produkten, dess moduler, varje kommando med argumenten det läser, frågorna och klasserna med deras fält. Agenten anropar detta först. |
| `lapin_model` | Elementen (id, klass, namn, våning, attribut), valfritt bara vissa klasser. |
| `lapin_execute` | Ett kommando, till exempel `architecture.addWall`. Längder anges i meter. |
| `lapin_query` | En fråga som inte ändrar något: en ritning, en förteckning, markhöjden i en punkt, vad ett element är uppbyggt av. |
| `lapin_quantities` | Ett elements mängder. |
| `lapin_documents`, `lapin_document_export` | Projektets skrivna dokument, samt export av ett dokument som DOCX, ODT eller PDF till en sökväg på datorn. |
| `lapin_export_jg` | Den analytiska modellen som JG Structures utbytes-JSON, med rapporten från dess kontroller. |
| `lapin_undo`, `lapin_redo` | Ett steg bakåt eller framåt. |
| `lapin_save` | Sparar projektet. |

Hela listan, med detaljer för varje verktyg, finns i `docs/mcp.md` i källkoden.

## Ett hus från en ritning (Claude Code skill)

Lapins källkod innehåller en **Claude Code skill**, *plan-to-shell*, som omvandlar en ritning av en husplan (en PNG eller JPG, en PDF, ett foto av en skiss) till en modell i det Lapin du har öppet, via [Skal](shell.md). Claude läser av planen och dess skala (ett utskrivet mått, aldrig ett gissat), visar dig vad den uppfattat i en tabell (axlar, våningar, varje rum med dess area, hall, trappa, öppna och glasade gränser) och **väntar på att du ska bekräfta eller korrigera**. Sedan skriver den en anteckningsbok och kör den: du ser skalet i fönstret steg för steg (kroppen, linjerna, rummen, väggarna mellan dem, övervåningen, stilen), huset byggs som en enda grupp, och Claude jämför det med ritningen rum för rum, listar skillnaderna och föreslår åtgärder som bara verkställs när du väljer dem.

För att använda den från valfri mapp:

1. Kopiera mappen `.claude/skills/plan-to-shell` från Lapins källkod ([på GitHub](https://github.com/Ciuntuc-BIM-Studio/lapin/tree/main/.claude/skills/plan-to-shell)) till `~/.claude/skills/` (på Windows `%USERPROFILE%\.claude\skills\`), så att du har `~/.claude/skills/plan-to-shell/SKILL.md`.
2. Ha Python 3.11 eller nyare på datorn (`python3 --version`). Denna skill använder paketet `lapinbim` som finns inne i den installerade appen; på macOS hittar den det själv, på andra system frågar Claude efter mappen: mappen `python` bredvid skriptsökvägen som **? → Anslut en AI-agent** visar.
3. Öppna Lapin med ett nytt projekt (**Arkiv → Nytt**), och anslut det eventuellt enligt ovan så att Claude även kan läsa modellen via MCP.
4. I Claude Code ger du den ritningen och ber: *"model this house in Lapin from this plan"*, *"fă casa din planul ăsta"*. Denna skill startar av sig själv på ord som plan, drawing, sketch, shell; du kan också anropa den vid namn, `/plan-to-shell`.

Anteckningsboken den skriver sparas i dina skript (Skriptpanelen → **Mina**): ändra en siffra i dess första cell och kör **Kör alla**, så följer huset med samma ID:n. Dubbelklicka på huset för att ändra det i skalets redigeringsläge; **Spräng** gör vanliga element av det. Denna skill kräver ett Lapin som är tillräckligt nytt för att ha **Lägg till våning ovanpå** i skalet; med en äldre version säger den till om det.

## Flera Lapin öppna

Med ett Lapin öppet hittar skriptet det själv. Med flera öppna listar agentens svar dem; för att välja ett ställer du in en miljövariabel för skriptet: `LAPIN_PROJECT` (en del av projektets namn eller sökväg) eller `LAPIN_PORT`. I Claude Code:

```sh
claude mcp add lapin -e LAPIN_PROJECT=House -- node "<path>"
```

I en `mcpServers`-inställning lägger du till `"env": { "LAPIN_PROJECT": "House" }` bredvid `command` och `args`.

## Bra att veta

- Agenten når bara Lapin på **din egen dator**: motorn lyssnar på 127.0.0.1 och inget skickas någonstans av skriptet. Vad AI-klienten själv skickar till sin leverantör är klientens sak, så läs dess villkor innan du låter den se ett konfidentiellt projekt.
- En agent kan göra misstag. Titta på vad den gjorde och ångra de steg du inte vill ha.
- Detta är separat från **CDE-serverns MCP-adress**, som låter en AI-klient nå ett projekts dokument och ärenden på Atrium Server utan att Lapin är öppet. Den konfigureras i [Arbeta på en CDE-server](cde-server.md).

För en Python-anteckningsbok i stället för en agent, se [Jupyter-anteckningsböcker](python.md#jupyter-anteckningsbocker): samma Lapin kan styras av båda samtidigt.
