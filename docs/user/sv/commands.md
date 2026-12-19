---
title: Kommandon och kommandoradens ord
order: 81
summary: En enda uppsättning rit- och modelleringskommandon som skrivs med AutoCADs eller Rhinos namn, startas från Rita eller från Studio och fungerar likadant i varje vy.
---

## En enda uppsättning kommandon

Att rita i Lapin är en enda uppsättning kommandon, oavsett om du ritar en plan, skissar på en yta i 3D eller definierar en del. **Rita** och **Studio** startar samma kommandon: **Linje** på fliken Rita, **Linje** på fliken Studio, <kbd>L</kbd>, **LINE** och Rhinos **Linje** är samma sak. Rita med knapparna, eller skriv ett ord på kommandoraden och tryck <kbd>Enter</kbd>.

Rhinos namn är **alias** vid sidan av AutoCADs: de ersätter aldrig ett ord du redan skriver. <kbd>L</kbd> är fortfarande Linje och <kbd>A</kbd> är fortfarande Båge, och de ord du själv har gett dina kommandon (**Arkiv → Inställningar → Kortkommandon**) behålls. Tabellen nedan listar varje kommando med dess ord; skriv vilket som helst av dem, med stora eller små bokstäver.

<!-- commands -->

**Tryck/dra** svarar på ordet **PushPull** (och är Studio-flikens <kbd>PU</kbd>). **Booleska operationer** använder markeringen: med Studio-solider markerade skapar **BooleanUnion**, **BooleanDifference** och **BooleanIntersection** (eller **UNION**, **SUBTRACT**, **INTERSECT**) den levande booleska operationen i Studio, med den första soliden som mål; med ritade former markerade i en vy adderar, subtraherar och snittar de formerna.

## Hjälp på kommandoraden

Skriv **HELP** och tryck <kbd>Enter</kbd>: den frågar efter vilket kommando, och du skriver dess ord (även Rhinos, som `Sweep1`) och trycker <kbd>Enter</kbd>. Den skriver sedan ut kommandots ord, var det körs och vad det frågar efter, en uppmaning i taget. <kbd>Enter</kbd> utan något ord listar varje kommando med dess ord. `?loft` gör det på en gång. Orden är desamma som kommandoraden föreslår medan du skriver: förslaget för ett kommando visar dess andra ord och tangenten för dess knapp.

![HELP Sweep1 i kommandohistoriken: kommandots ord, var det körs och vad det frågar efter](shots/commands-help.webp)

## Fliken Studio och fliken Rita

Gruppen **Rita** på fliken **Studio** startar kommandona ovan:

- **Linje**, **Rektangel**, **Cirkel**, **Förskjutning** och **Polylinje**, **3-punktsbåge** samt **Beskär**, **Förläng** och **Rundning** under **Skissredigeringar**, i vyn framför dig: i en plan, en sektion eller en fasad är de fliken Ritas kommandon som ritar i den vyn; på ett arbetsplan i 3D ritar de på det.
- **Direktinmatning**, en knapp bredvid dem, växlar mellan att rita dem på SketchUps sätt och som CAD-kommando ([nedan](#direct-input)). Påslagen i 3D-vyn ritar knapparna Linje, Rektangel, Cirkel och Förskjutning direkt på ytan under markören, som i SketchUp ([Skissa i 3D](studio.md#skissa-i-3d)).
- Deras tangenter, <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KA</kbd> och <kbd>KO</kbd>, förblir som de var.

## Direktinmatning

**Direktinmatning** är en omkopplare för samma kommandon, inte andra verktyg: **Studio → Rita → Direktinmatning**, samt en knapp på arbetsplansbrickan och på brickan för ett verktyg som ritar i 3D. Den sparas för den här datorn: på för 3D-vyn och av för 2D-vyerna tills du ändrar den (omkopplaren framför dig gäller den vy du befinner dig i).

- **På, i 3D-vyn**, ritar Linje, Rektangel, Cirkel och Förskjutning (från endera fliken, skrivna som `L`, `REC`, `C`, `O` eller `LINE`, eller med <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KO</kbd>) på SketchUps sätt: markören härleder ändpunkter, mittpunkter, kanter och de röda, gröna och blå axlarna som ligger i planet (piltangenterna låser en), och ett värde skrivs in utan att någon ruta klickas. En sluten form får direkt pilen för tryck/dra. Över en plan yta är ytan planet; med ett plan angivet som arbetsplan (**CPLANE**, **Välj en yta**, ett markerat referensplan) ritar de på det. Förskjutning fungerar på en yta, så på ett namngivet plan är det kommandots egen OFFSET. Medan en skiss är öppen (Skissa på yta, en dels eller en konturs skiss) förblir de CAD-kommandona, som behåller dess begränsningar.
- **Av**, är de enbart CAD-kommandona: en plans fästpunkter, orto och spårning på arbetsplanet, samt kommandoradens egna inskrivna värden. Bara ett av de två sätten att snäppa körs åt gången.
- **Inskrivna värden** fungerar på två sätt, och Direktinmatning avgör vilket som läser det du skriver vid ett hörn eller en längd:

| Du skriver | Direktinmatning av (kommandoraden) | Direktinmatning på |
|---|---|---|
| `1200,600` efter en rektangels första hörn | det motstående hörnet vid x 1200, y 600 | en rektangel 1200 bred och 600 hög, mot markören |
| `@1200,600` | storleken från det första hörnet | samma |
| `1200<30` efter en linjes första punkt | en punkt på avståndet 1200 och 30° från origo | nästa punkt, 1200 längs 30° från den förra |
| `r300` för en cirkel | läses inte | en radie på 300 |
| `1200` | ett avstånd mot markören | samma |

`@` och `#` betyder alltid kommandoradens sätt, oavsett hur omkopplaren står.

![Direktinmatning på: RECTANGLE med första hörnet placerat och storleken skriven som 3 m, 2 m; brickan visar omkopplaren nedtryckt](shots/commands-direct-input.webp)

## Arbetsplan i 3D

I 3D-vyn ritar ett kommando på ett **arbetsplan**, och en bricka längst upp visar vilket: *Arbetsplan: Bottenvåning · Auto*.

- **Auto**, som Rhinos automatiska konstruktionsplan och SketchUps ytor: utan ett angivet plan väljer kommandots första punkt planet. Över en plan yta på modellen namnger brickan redan ytans plan (*Vägg 1, södra ytan*); klicka, så ritas linjen, rektangeln eller cirkeln på den ytan. I tom rymd är det den aktiva våningens nivå. Det valda planet ligger kvar för det kommandot och de efterföljande; <kbd>Esc</kbd> utan aktivt kommando återgår till auto. Håll <kbd>Shift</kbd> vid det första klicket för att behålla planet som användes före.
- En ytas plan skapas en gång. Att välja samma yta igen (med autoplanet, **Välj en yta** i brickan, Studios **Plan på yta** eller **Skissa på yta**) hittar det plan som redan ligger där i stället för att skapa ett nytt.
- **CPLANE** (Rhinos ord, eller **WP**) anger planet med sina nyckelord: **Yta** (klicka på en plan yta), **3Point** (origo, en punkt på x-axeln, en punkt på planet), **Vy** (vinkelrätt mot kameran i 3D; i en plan, en sektion eller en fasad, vyns eget plan), **Elevation** (planet som en fasad ritas på: Nord, Syd, Öst eller Väst), **Förskjut** (parallellt med det plan man ritar på nu, på ett avstånd), **Värld** (**Överkant**: våningens nivå; **Front** och **Höger**: genom origo), **Namngivet** (ett referensplan i projektet, med sitt namn eller nummer i listan), **Previous** och **Auto** (<kbd>Enter</kbd>). Ett namngivet plan ligger kvar tills du klickar på **×** i brickan. **Titta på planet** vrider vyn vinkelrätt mot det, **Öppna i 2D** öppnar det som en vy. I en plan eller en sektion öppnar CPLANE planet det skapar. **UCS** behåller sin betydelse i planer.
- Studio → **Arbetsplan** har **Arbetsplan (CPLANE)** vid sidan av de andra sätten att skapa ett plan.

![Det automatiska arbetsplanet: första punkten på väggens yta tog dess plan, och brickan namnger det](shots/commands-work-plane.webp)

### Rensa oanvända plan

Före den här versionen skapades ett nytt plan varje gång man valde en yta. **Hantera → Rensa oanvända plan** (även under Studio → **Arbetsplan**) listar de referensplan som inget är ritat på, värdat på eller låst till, och som inget ritningsblad visar. Kryssa i de som ska tas bort och tryck **Ta bort ikryssade**: ett ångrasteg tar tillbaka dem. Lapin gör det aldrig av sig självt.

![Rensa oanvända plan: planen som inget använder, ikryssade](shots/commands-purge-planes.webp)

## Värdade eller fria

Det som ritas på ett referensplan följer med det: flytta eller vrid planet (dess Egenskaper, manipulatorn), så följer dess linjer och de Studio-solider som skissats på det med. Ett plan som skapats på ett elements yta (med det automatiska arbetsplanet, **CPLANE Face**, **Välj en yta** eller **Skissa på yta**) är **värdat** på den ytan: flytta eller vrid väggen, eller gör den tjockare, så följer planet sin yta, med allt på det, i samma ångrasteg. Om ytan försvinner (väggen tas bort) stannar planet kvar där det var och soliderna på det anger detta.

Egenskaper visar det på en rad, för en ritad form, en solid, ett plan och ett element knutet till en axel eller ett plan: **Värd** *Tegelvägg 285, södra ytan* (planet det är ritat på), med två knappar.

- **Släpp** (kommandot **DISSOCIATE**, eller **LetGo**): det stannar exakt där det är och slutar följa. Former och solider hamnar på ett eget fritt plan (som inte listas bland referensplanen); en solid tar med sig hela sin skiss, även sina hål. Ett plan som släpps slutar följa sin yta; ett element kopplas loss.
- **Fäst på…** (kommandot **REHOST**, eller **HostOn**): klicka på en plan yta i 3D-vyn, eller skriv ett referensplans namn eller nummer. Det som ligger på det planet (inom 1 mm, vridet mindre än 0,1°) fästs på det och följer det från och med då. Längre bort anger Lapin avståndet och lämnar det; skriv **P** (**Projekt**) vid uppmaningen först så flyttas det till planet längs dess normal.

Varje åtgärd är ett ångrasteg, och formerna och soliderna behåller sin identitet (sina GlobalId). Projekt som sparats före den här versionen behåller sina plan som de var: ett ytplan som skapades då förblir fritt tills du fäster det.

![Värdat eller fritt: skissen på väggens yta, Egenskaper som visar Värd med Släpp och Fäst på…](shots/commands-hosted.webp)

## 3D-kommandon på varje plats

**EXTRUDE**, **REVOLVE**, **SWEEP** och **LOFT** (och Rhinos **ExtrudeCrv**, **Rotationsforma**, **Sweep1**, **Loft**) frågar om samma sak var du än kör dem. Var du befinner dig avgör vad de skapar: i modellen en Studio-solid, i Deleditorn en kropp i delen, med **NEW**, **J** (Join), **CUT** och **INT** (Intersect) som nyckelord ([Deleditorn](studio-parts.md#deleditorn)). De booleska operationerna gör samma sak: Studio-solider i modellen, delens kroppar i Deleditorn. **SWEEP** körs också längs kanter på ett annat element som klickas i 3D och följer det när det ändras ([Skapa en solid](studio.md#skapa-en-solid)).

## Spara som del och tillbaka

**SAVEPART** (Rhinos **Block**) gör markeringen, skapad på plats, till en enda placerad del; **EXPLODEPART** (**ExplodeBlock**) ger tillbaka den som vanliga solider och element. **EXPLODE** med enbart placerade delar markerade gör detsamma. Båda beskrivs i [Spara som del och spräng del](studio-parts.md#spara-som-del-och-sprang-del).
