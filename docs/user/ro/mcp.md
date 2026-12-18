---
title: Conectează un agent AI
order: 129
summary: Lasă un agent AI (Claude Code, Claude Desktop, Gemini CLI, OpenCode cu un model local sau orice client MCP) să lucreze în Lapin-ul pe care îl ai deschis: ? → Conectează un agent AI îți dă comenzile de copiat; modificările lui apar imediat și fiecare este un singur pas de anulare.
---

Un agent AI poate conduce Lapin-ul pe care îl ai deschis, prin aceleași comenzi ca interfața. Citește modelul, adaugă și schimbă elemente, cere cantități și desene, scrie documente și salvează. Ce face apare imediat în fereastră, iar **fiecare modificare a lui este un singur pas de anulare**: Ctrl+Z o desface ca pe orice ai făcut tu.

Legătura folosește Model Context Protocol (MCP), felul standard în care clienții AI vorbesc cu programele, printr-un script mic care vine cu Lapin. Merge **doar cu aplicația desktop**: Lapin în browser nu are un motor pe calculatorul tău pe care agentul să-l poată ajunge.

## Ce îți trebuie

- Aplicația desktop Lapin, **deschisă** cât lucrează agentul. Dacă ai mai multe Lapin deschise, agentul spune care sunt deschise, iar tu o alegi pe una (vezi mai jos).
- **Node.js 22 sau mai nou** pe calculator (nodejs.org). Lapin nu îl instalează. Într-un terminal, `node --version` arată ce ai.
- Un client AI care rulează servere MCP pe calculatorul tău: Claude Code, Claude Desktop, Gemini CLI sau altul.

## Conectare din aplicația instalată

1. Deschide **? → Conectează un agent AI…** sau **Fișier → Conectează un agent AI…** (aceeași fereastră).
2. Fereastra caută Node.js pe calculatorul tău și spune ce a găsit: **Node 22.x găsit**, **Node X găsit, e nevoie de 22 sau mai nou** sau **Node nu a fost găsit**, cu adresa de unde îl iei (nodejs.org, cu un buton care copiază linkul). Verificarea nu blochează nimic: comenzile de mai jos rămân disponibile oricum.
3. Fereastra arată unde este scriptul în Lapin-ul tău instalat și câte o comandă pentru fiecare fel de client, cu un buton **Copiază**.
4. **Claude Code**: copiază comanda și rulează-o într-un terminal. Arată așa

   ```sh
   claude mcp add lapin -- node "/Applications/Lapin.app/Contents/Resources/resources/lapin-mcp.mjs"
   ```

   cu calea ta (are ghilimele pentru că o cale poate conține spații).
5. **Claude Desktop, Gemini CLI și alți clienți cu setarea `mcpServers`**: copiază JSON-ul în fișierul de setări al clientului, apoi repornește clientul.

   ```json
   {
     "mcpServers": {
       "lapin": { "command": "node", "args": ["<calea arătată în fereastră>"] }
     }
   }
   ```

   Claude Desktop citește `claude_desktop_config.json` (Settings → Developer → Edit Config îl deschide); Gemini CLI citește `settings.json` din folderul `.gemini`. Dacă fișierul are deja `mcpServers`, adaugă `lapin` lângă celelalte.
6. **OpenCode și un model local** (Ollama, LM Studio): copiază comanda pentru OpenCode și rulează-o într-un terminal. Adaugă același script cu **profilul mic**, făcut pentru modele care rulează pe calculatorul tău (vezi *Un model local* mai jos):

   ```sh
   opencode mcp add lapin -- node "<calea arătată în fereastră>" --profile small
   ```
7. Orice alt client care pornește un server MCP pe stdio primește aceleași două părți: comanda `node` și calea scriptului ca argument.

Apoi întreabă agentul despre modelul tău, de exemplu „listează pereții de la parter”. Un model mare începe cu `lapin_info`, care îi spune produsul, modulele lui și fiecare comandă cu argumentele ei; unul mic caută (`lapin_find`) și citește prezentarea proiectului (`lapin_overview`), care încape în mult mai puțin loc.

## Un model local (Ollama, LM Studio, OpenCode)

Un agent nu trebuie să fie în cloud. OpenCode rulează pe calculatorul tău și găsește singur modelele din **Ollama** și **LM Studio**, deci cu unul dintre ele pornit, un model de 14–32 de miliarde de parametri poate lucra în Lapin-ul tău fără ca ceva să iasă din calculator. Încearcă modele care cheamă bine uneltele, cum e Qwen3-Coder; sub vreo 7 miliarde apelurile devin nesigure.

Un model mic are puțin loc de citit, de aceea podul are un **profil mic** (`--profile small`, sau `LAPIN_MCP_PROFILE=small` în mediul scriptului):

- 26 de unelte, fiecare descrisă într-o linie, în loc de toată lista de comenzi: modelul *caută* ce-i trebuie (`lapin_find`, `lapin_describe`), citește proiectul în câteva rânduri (`lapin_overview`, `lapin_elements`, `lapin_pick`) și ia fiecare număr de la motor (`lapin_aggregate`), niciodată din propriile adunări.
- O unealtă proprie pentru modificările obișnuite: pereți, uși, ferestre, planșee, stâlpi, grinzi, camere, niveluri, redenumire, ștergere, mutare, copiere pe niveluri și tipul de perete. Restul trece prin `lapin_execute`, cu comanda găsită prin căutare.
- Un apel eșuat spune ce a fost greșit și ce există („Nu există nivelul G1. Nivelurile existente: Parter …”), ca modelul să poată încerca din nou corect.

Dă-i lui Ollama un context de **cel puțin 16.000 de tokeni** (pornește-l cu `OLLAMA_CONTEXT_LENGTH=16384`); cu valoarea lui implicită, scurtă, modelul uită începutul conversației. Un model mic mai ghicește uneori: uită-te la ce a făcut și anulează ce nu vrei.

## Conectare din folderul sursă

Dacă rulezi Lapin din sursă (`pnpm dev`), folosește în schimb scriptul din depozit, același pe care îl poartă aplicația:

```sh
claude mcp add lapin -- node /calea/către/lapin-pro/scripts/lapin-mcp.mjs
```

Scriptul aplicației este o copie a acestuia, făcută când se construiește aplicația, deci cele două se comportă la fel.

## Ce primește agentul

| Unealta | Ce face |
|---|---|
| `lapin_find`, `lapin_describe`, `lapin_related` | Caută comenzile după ce vrei să faci, apoi citește una: argumentele ei, un exemplu și ce comenzi fac ce-i trebuie. |
| `lapin_overview`, `lapin_elements`, `lapin_aggregate` | Proiectul în câteva rânduri (niveluri cu id-uri, elemente pe clase, tipuri); o pagină de elemente alese după clasă, nivel, tip sau condiții; numărători, sume și medii calculate de motor. |
| `lapin_neighbors`, `lapin_path`, `lapin_pick` | Cu ce e legat un element, cum sunt legate două elemente și elemente găsite din cuvinte („ușa de la etajul întâi”). |
| `lapin_info` | Produsul, modulele lui, fiecare comandă cu argumentele pe care le citește, interogările și clasele cu câmpurile lor. Agentul o cheamă prima. |
| `lapin_model` | Elementele (id, clasă, nume, nivel, atribute), eventual doar unele clase. |
| `lapin_execute` | O comandă, de exemplu `architecture.addWall`. Lungimile sunt în metri. |
| `lapin_query` | O întrebare care nu schimbă nimic: un desen, un tabel, cota terenului într-un punct, din ce este făcut un element. |
| `lapin_quantities` | Cantitățile unui element. |
| `lapin_documents`, `lapin_document_export` | Documentele scrise ale proiectului și unul scris ca DOCX, ODT sau PDF la o cale de pe calculatorul tău. |
| `lapin_export_jg` | Modelul analitic ca JSON de schimb JG Structures, cu raportul verificărilor lui. |
| `lapin_undo`, `lapin_redo` | Un pas înapoi sau înainte. |
| `lapin_save` | Salvează proiectul. |

Lista completă, cu detaliile fiecăreia, este în `docs/mcp.md` din sursă.

## O casă dintr-un desen (skill pentru Claude Code)

Sursa Lapin are un **skill pentru Claude Code**, *plan-to-shell*, care face dintr-un desen al planului unei case (PNG sau JPG, PDF, o poză a unei schițe) un model în Lapin-ul deschis, prin [Anvelopă](shell.md). Claude citește planul și scara lui (o cotă scrisă, niciodată una ghicită), îți arată ce a înțeles într-un tabel (axele, etajele, fiecare încăpere cu aria ei, holul, scara, limitele deschise și cele vitrate) și **așteaptă să confirmi sau să corectezi**. Apoi scrie un notebook și îl rulează: vezi anvelopa în fereastră pas cu pas (corpul, liniile, încăperile, pereții dintre ele, etajul, stilul), casa se construiește ca un singur grup, iar Claude o compară cu desenul încăpere cu încăpere, spune diferențele și propune corecturi, pe care le aplică doar după ce alegi.

Ca să-l folosești din orice folder:

1. Copiază folderul `.claude/skills/plan-to-shell` din sursa Lapin ([pe GitHub](https://github.com/Ciuntuc-BIM-Studio/lapin/tree/main/.claude/skills/plan-to-shell)) în `~/.claude/skills/` (pe Windows `%USERPROFILE%\.claude\skills\`), ca să ai `~/.claude/skills/plan-to-shell/SKILL.md`.
2. Ai nevoie de Python 3.11 sau mai nou (`python3 --version`). Skill-ul folosește pachetul `lapinbim` din aplicația instalată; pe macOS îl găsește singur, în rest Claude îți cere folderul: folderul `python` de lângă calea scriptului pe care o arată **? → Conectează un agent AI**.
3. Deschide Lapin cu un proiect nou (**Fișier → Nou**) și, dacă vrei, conectează-l ca mai sus, ca Claude să poată citi modelul și prin MCP.
4. În Claude Code, dă-i desenul și cere: *„fă casa din planul ăsta în Lapin”*, *„modelează casa din schiță”*. Skill-ul pornește singur la cuvinte ca plan, desen, schiță, anvelopă; îl poți chema și pe nume, `/plan-to-shell`.

Notebook-ul pe care îl scrie e salvat în scripturile tale (panoul Script → **Ale mele**): schimbă un număr în prima lui celulă și dă **Rulează tot**, iar casa se reface cu aceleași ID-uri. Dublu-click pe casă o deschide în modul de editare al anvelopei; **Explode** o desface în elemente simple. Skill-ul cere un Lapin destul de nou ca să aibă **Adaugă etaj deasupra** în anvelopă; cu unul mai vechi îți spune.

## Mai multe Lapin deschise

Cu un singur Lapin deschis, scriptul îl găsește singur. Cu mai multe, răspunsul agentului le listează; ca să alegi unul, setează o variabilă de mediu pentru script: `LAPIN_PROJECT` (o parte din numele sau calea proiectului) sau `LAPIN_PORT`. În Claude Code:

```sh
claude mcp add lapin -e LAPIN_PROJECT=Casa -- node "<calea>"
```

Într-o setare `mcpServers`, adaugă `"env": { "LAPIN_PROJECT": "Casa" }` lângă `command` și `args`.

## Bine de știut

- Agentul ajunge doar la Lapin pe **propriul tău calculator**: motorul ascultă pe 127.0.0.1 și scriptul nu trimite nimic nicăieri. Ce trimite clientul AI însuși furnizorului lui ține de acel client, așa că citește-i condițiile înainte să-l lași să vadă un proiect confidențial.
- Un agent poate greși. Uită-te la ce a făcut și anulează orice pas nu îl vrei.
- Este separat de **adresa MCP a serverului CDE**, care lasă un client AI să ajungă la documentele și problemele unui proiect de pe Atrium Server, fără Lapin deschis. Aceea se configurează în [Lucrul pe un server CDE](cde-server.md).

Dintr-un notebook Python, nu de la un agent, vezi [Notebook-uri Jupyter](python.md#notebook-uri-jupyter): același Lapin poate fi comandat de ambele deodată.
