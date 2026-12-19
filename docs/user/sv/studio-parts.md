---
title: Delar
order: 87
summary: Deleditorn skapar en del av skisser och kroppar styrda av namngivna parametrar och formler; varje objekt av delen följer efter, och Biblioteket sparar delarna för återanvändning.
---

<!-- video studio-parts -->

## Vad en del är

En **del** är ett Studio-objekt med en definition bakom sig: skisser, kropparna som ritats från dem, stegen som gjorts på dem (avrundningar, skal…) och **parametrar** som styr alltihop. En del placeras så många gånger du behöver, och varje objekt behåller sina egna parametervärden. Revit kallar det en familj och Inventor en part med iParts; här är det en och samma sak, redigerad i **Deleditor**.

**Familjer är delar.** Ett projekt sparat med familjer öppnas med samma objekt som delar, med samma namn, värden och id:n. **Studio → Delar…** hanterar dem (sidan Familjer beskriver det).

## Skapa en del, steg för steg

En platta med ett spår och ett hål, där spårets längd är en parameter.

1. **Börja.** I projektutforskaren öppnar du **Bibliotek**, väljer **Delar** och trycker på **Ny del**. Deleditorn öppnas på den nya delen. Delen börjar som en låda med parametrarna **W** (bredd), **D** (djup) och **H** (höjd); lådan är dess styrkropp, en blå referens att skapa paneler utifrån (se [Paneler från en styrkropp](#panels-from-a-driving-body)). Ingenting placeras i din modell: delen redigeras på ett tillfälligt objekt som försvinner när du är klar.

   ![Deleditorn på en ny del: bläddraren till vänster, Parametrar till höger, verktygen över vyn](shots/parts-editor-empty.webp)

2. **Skiss.** Tryck på **Skiss** i listen, välj ett plan (och om du vill, hur långt från det skissen ska stå) och tryck på **+ Skiss**. Kameran vrids vinkelrätt mot planet. Rita med Rita-verktygen i listen: en **Rektangel** och en **Cirkel** inuti den.

3. **Namnge ett mått.** Välj ett måttsättningsverktyg, peka på rektangelns undersida, tryck på Enter och skriv `Slot = 400`. Delen har nu en parameter **Slot** på 400 mm, och måttet är bundet till den: ändra parametern så följer skissen med. Namnet är nyckeln som används i formler.

   ![Ett mått inskrivet som Slot = 400 i delens skiss](shots/studio-part-sketch-named.webp)

   ![Samma skiss med måttet skapat: delen har en parameter Slot](shots/studio-part-sketch-named-done.webp)

4. **Avsluta skissen** med **Esc** (eller **Slutför skiss** i dess list). Du är tillbaka i editorn.

5. **Extrudera.** Tryck på **Extrudera**, skriv ett djup (`50 mm`, eller en formel som `=Slot / 8`) och tryck på **Lägg till**. Cirkeln inuti konturen blir ett **hål**: lämna **Hål från inre konturer** påslagen. Plattan är nu delen, så ta bort startlådan (styrkroppen) med **×** på dess rad i bläddraren (en del behåller minst en kropp).

   ![Formuläret Extrudera: skissen, Ny, djupet](shots/parts-editor-extrude.webp)

6. **Skär.** Skapa en andra skiss på ett annat plan, rita en rektangel och **Extrudera** den med **Operation: Skär**: den tar bort sin form från den första kroppen. **Åt båda hållen från skissen** skär åt båda sidor om skissens plan.

   ![Formuläret Skär, och urtaget i delen](shots/parts-editor-cut.webp)

   ![Delen med urtaget gjort](shots/studio-part-cut.webp)

7. **Formler.** Under **Parametrar** trycker du på **+ Parameter** och skriver `Slot / 2` i den nya radens **Formel**-kolumn. Parametern är härledd: dess värde räknas ut varje gång det efterfrågas.

   ![Parametrar: Slot, och en parameter beräknad utifrån den](shots/studio-part-params-formula.webp)

8. **Slutför.** Tryck på **Avsluta del** (eller Tab, eller Esc). Delen finns i Biblioteket, redo att placeras.

## Särskilda former

En del består inte bara av lådor och extruderingar. En skiss kan ha en fri kurva, en extrudering kan luta inåt eller vrida sig, ett svep kan klättra som en ledstång i en trappa, och en kropp kan formas för hand som lera. Alltihop följer fortfarande delens parametrar.

### En fri kontur med Spline

En njurformad bordsskiva, 40 mm tjock, med ett av sina mått som parameter.

1. I Deleditorn trycker du på **Skiss**, väljer planet och trycker på **+ Skiss**. På skissens list väljer du **Spline** (eller **Rita → Spline**, eller skriver `SPL`).
2. Klicka på punkterna som kurvan ska passera genom, en efter en. Kurvan löper mjukt genom varje punkt. <kbd>U</kbd> ångrar den sista punkten, <kbd>C</kbd> sluter kurvan till en kontur (tre punkter eller fler), <kbd>Enter</kbd> lämnar den öppen.
3. Välj måttsättningsverktyget, peka på två av dess punkter och skriv `Span = 730`: delen har en parameter **Spännvidd**, och måttet håller. Dra i en punkt efteråt: kurvan följer med och måttet består.

   ![En sluten spline i en dels skiss, med två av sina punkter måttsatta som Span](shots/parts-shapes-spline.webp)

4. Avsluta skissen och **Extrudera** den. En sluten spline är en kontur som vilken annan som helst, så den kan ha hål inuti.

   ![Splinen extruderad 40 mm: en bordsskiva](shots/parts-shapes-spline-body.webp)

En splines punkter tar tvång och mått; kurvan mellan dem gör det inte. **Ellips** finns i samma list: dess centrum och ändarna av dess två halvaxlar tar tvång, och halvaxlarna tar mått.

### Släppning och vridning

En kvadratisk pelare som vrider sig 90 grader över sin höjd och smalnar av något uppåt.

1. Rita kvadraten i en skiss och tryck på **Extrudera**.
2. Skriv djupet, öppna **Mer** och fyll i **Avsmalning (°)** och **Vridning (°)**. Släppning lutar sidorna inåt med den vinkeln (en negativ vinkel lutar dem utåt). Vridning vrider tvärsnittet med den vinkeln vid bortre änden, kring dess mitt. Båda tar ett värde eller en formel som `=A`.

   ![Extrudera med Släppning och Vridning under Mer](shots/parts-shapes-twist-form.webp)

3. Tryck på **Lägg till**.

   ![Den vridna pelaren](shots/parts-shapes-twist.webp)

### En spiralformad ledstång

En cirkel som klättrar uppåt, med en rund stång längs den.

1. Skissa en cirkel på toppplanet för banan, och en annan skiss på frontplanet med en liten cirkel där banan börjar (ledstångens tvärsnitt).
2. Tryck på **Svep**, välj den lilla cirkeln som **Skiss** och den stora som **Banskiss**.
3. Under **Mer** skriver du **Stighöjd** `=H` (hur högt banan klättrar) och **Varv** `3`. En cirkel som stiger blir en spiral. **Vridning** vrider tvärsnittet längs banan och **Storlek i änden** gör det större eller mindre vid slutet. **Bana: Punkter i rummet** tar en bana angiven som punkter i stället för en skiss.

   ![Svep med Stigning och Varv under Mer](shots/parts-shapes-spiral-form.webp)

   ![Delen placerad i modellen: en spiralformad ledstång](shots/parts-shapes-spiral.webp)

### En friformskropp

En dyna som håller sig lika bred och djup som delen anger, upphöjd på mitten.

1. Tryck på **Fri form**. **Börja från** ett **Rätblock** (även en **Cylinder**, ett **Plan** med tjocklek, eller **En solid i modellen**). Måtten börjar som `=W`, `=D` och `=H`: kroppen följer delens bredd, djup och höjd. Här är höjden `=H / 6`.

   ![Formuläret Fri form](shots/parts-shapes-free-form.webp)

2. Tryck på **Lägg till och forma**. Kontrollnätet öppnas över kroppen, precis som för en SubD-solid (sidan Studio beskriver nätets verktyg). Välj en punkt.
3. I listfälten **X**, **Y** och **Z** skriver du en längd eller en formel med parametrarna: `=H / 2` i **Z** lyfter ovansidans mitt till halva höjden, oavsett delens storlek. Den mjuka kroppen följer sitt nät löst: en punkt som flyttas ensam flyttar ytan under sig mindre än hälften så långt, så flytta den gott och väl förbi dit du vill ha ytan (eller flytta flera punkter tillsammans) för en form som syns. En koordinat som hålls av en formel anger detta och flyttas inte genom dragning. **Symmetri** formar ena halvan så att den andra följer med; **Nivå** anger hur slät kroppen är; **Tjocklek** ger en öppen yta en kropp.

   ![Nätet för en dyna, med dess översta punkt styrd av =H / 2](shots/parts-shapes-free-cage.webp)

4. Tryck på **Klar**. Ändra **Bredd** i Parametrar, eller bredden på ett placerat objekt: hela formen sträcks ut, medan den låsta punkten stannar vid sin formel. **Redigera form** under kroppen i bläddraren går tillbaka till nätet.

   ![Samma dyna placerad två gånger, varav den ena 1,6 m bred](shots/parts-shapes-free-wide.webp)

Knappen **Skapa en del** på en SubD-solids kort (sidan Studio) gör samma sak utifrån en kropp som du redan har format i modellen.

## Deleditorn

Markera en Studio-solid eller en placerad del i 3D och gör något av följande: tryck på **Tab**, **dubbelklicka** på den, eller använd **Deleditor** i **Studio → Delar** eller i dess Egenskaper. **Ny del** och **Öppna i Deleditorn** i Biblioteket öppnar den också, utan något objekt valt.

![Ett bord i modellen, markerat](shots/studio-part-model.webp)

![Deleditorn: bläddraren till vänster, verktygen och delen över vyn, Parametrar till höger](shots/studio-part-edit.webp)

- **Bläddraren** tar projektutforskarens plats till vänster (nästa avsnitt).
- **Parametrar** tar egenskapernas plats till höger: **Namn | Värde | Formel**, som Revits Family Types.
- **Listen** över 3D-vyn har delens namn (byt namn där), **Visa modell**, **Spara i bibliotek** och **Avsluta del**, samt verktygen därunder.

Resten av modellen tonas ner och kan inte markeras, men du kan snäppa mot den; **Visa modell** stänger av den helt (den startar avstängd för en del öppnad från Biblioteket). Varje ändring är ett ångrasteg. För att lämna editorn trycker du på **Avsluta del**, **Tab** eller **Esc**. Tab gör ingenting särskilt medan ett textfält har fokus, medan en dialogruta är öppen eller medan ett verktyg körs.

### Verktygen

| Verktyg | Vad det gör |
|---|---|
| **Skiss** | En skiss på ett av delens origoplan, med en valfri förskjutning (en längd eller `=formel`). |
| **Extrudera**, **Rotera**, **Svep**, **Lofta** | En kropp från en skiss: längs ett djup (eller åt båda håll), runt en axel med en vinkel, längs en banskiss eller genom flera skisser. Var och en har **Drift**: **Ny**, **Förena** (slå samman med kroppen före den, eller den du väljer), **Skär** (dra ifrån dem) eller **Skärning** (behåll bara det som delas med den). **Hål från inre konturer** gör varje sluten kontur inuti kroppens egen till ett hål, även en som ritats senare. En kropp kan ha sitt eget **Material**. |
| **Avrunda**, **Fasning**, **Tryck/dra**, **Skal**, **Spegla**, **Mönster** | Studios 3D-verktyg. I Deleditorn blir det de skapar ett **steg i delen**, så varje objekt av delen har det och det följer parametrarna. |
| **Skiva från yta**, **Lodrät skiva**, **Vågrät skiva**, **Frontskiva** | Paneler skapade från styrkroppens ytor: se [Paneler från en styrkropp](#panels-from-a-driving-body). |

Djup, vinkel och förskjutningar tar emot ett värde i projektets enhet eller en formel med parametrarna.

**Samma kommandon som i modellen.** EXTRUDE, REVOLVE, SWEEP och LOFT, inskrivna eller från fliken Studio, frågar efter samma saker i Deleditorn som i modellen och skapar en kropp i delen. Öppna en skiss i delen, rita den slutna profilen och kör kommandot: peka ut profilen och skriv sedan djupet (eller peka ut axeln, banan, de andra skisserna). Skissen avslutas åt dig och kroppen läggs till, i ett ångrasteg. Utan någon skiss öppen frågar kommandot efter en av delens skisser vid dess namn (**S1**, **S2**…). Skriv **NEW**, **J** (**Förena**), **CUT** eller **INT** (**Skärning**) vid valfri fråga för att välja operation; den börjar som Ny. En rotation kan vridas kring skissens egen **U**- eller **V**-axel, ett svep löpa längs en annan skiss i delen och en loftning gå genom delens andra skisser i ordning. De booleska operationerna gör samma sak med delens kroppar: klicka på en kropp i 3D-vyn, sedan får **SUBTRACT**, **UNION** eller **INTERSECT** (eller **BooleanDifference**, **BooleanUnion**, **BooleanIntersection**) den att skära, förena eller skära samman med kroppen före den, precis som en solid gör i modellen. En kropp får samma storlek oavsett vilket sätt den skapades på.

![Deleditorn: en profil ritad på delens skiss, EXTRUDE på kommandoraden med sina nyckelord New/Join/Cut/Intersect](shots/parts-editor-commands.webp)

### Bläddraren

![Bläddraren: origo, kroppar med sina skisser, steg](shots/studio-part-tree.webp)

- **Origo**: delens tre plan, topp (xy), front (xz) och höger (yz). Peka på ett för att se det i 3D, eller klicka på det för att hålla det synligt.
- **Kroppar**, i ordning, var och en med sin skiss under sig. Knapparna för en kropp ändrar den (operation, djup, material, namn), flyttar den tidigare eller senare eller tar bort den. En kropp som bara skapas när ett villkor gäller visar det (*skapas när HasShelf*) och är nedtonad medan det är av. Klicka på en skiss för att rita i den igen; bredvid den finns dess förskjutning, byt namn och ta bort. Klicka på en kropps namn, eller på själva kroppen i 3D-vyn, för att markera den ensam: den tänds i vyn och dess rad markeras; klicka på den igen för att gå tillbaka till hela delen. (I en plan eller en sektion är delen en enda ritning: kroppar väljs i 3D eller i bläddraren.)
- **Steg**: vad 3D-verktygen gjorde. Slå av eller på ett, flytta eller ta bort det; dess siffror redigeras på dess rad.
- **Element**: vad delen innehåller (nedan).

## Parametrar

![Parametrar: grupper, ett värde, en härledd parameter med sin formel](shots/studio-part-params.webp)

Varje rad har ett **Namn** (etiketten och, bredvid den, nyckeln som används i formler), ett **Värde** och en **Formel**.

- **Värde** är delens eget värde, som varje objekt utgår från. Skriv ett tal (en längd i projektets enhet, eller med enhet: `1600`, `1.6m`).
- **Formel** gör parametern **härledd**: skriv en formel av övriga parametrar (`W / 2`) så räknas värdet ut varje gång det efterfrågas och lagras aldrig. Töm formeln för att ta bort den.
- `Slot = 400` inskrivet i en skiss mått skapar parametern och binder måttet till den, som i stegen ovan.
- Menyn **⋯** på en rad öppnar resten: **Instans** (varje objekt kan ha sitt eget värde) eller typ (delens värde för alla), **Publicerad** (visas i objektets Egenskaper i modellen), **Mäts som** (nedan), nyckel, etikett, beskrivning, grupp, minimum och maximum, typ och enhet, **Flytta upp**, **Flytta ner** och **Radera**. Motorn nekar **Radera** så länge en formel eller ett mått fortfarande använder parametern, och säger var.
- **+ Parameter** lägger till en av sorten bredvid den: längd, tal, vinkel, ja/nej, text eller heltal. **IFC-klass** ovanför raderna är vad delen är i IFC; att ändra den når de redan placerade objekten.

**Ett objekts egna värden** redigeras inte här: markera objektet i modellen och ange dem i Egenskaper (nästa avsnitt). När objektet som redigeras har ett eget värde säger dess rad *här* och värdet, med ett × för att låta det följa delen igen.

### Storlekar

En **storlek** är en namngiven uppsättning värden (Revits family types, Inventors iPart-rader). Ovanför raderna väljer **Storlek** vad kolumnen Värde visar och redigerar: **Standardvärden** (delens egna värden) eller en storlek, vars värden kolumnen då redigerar. **+** lägger till en storlek utifrån de aktuella värdena, och pennan samt papperskorgen byter namn på och raderar den. Tabellknappen visar varje storleks värden sida vid sida för att redigera dem där. Ett placerat objekt väljer sin storlek med väljaren **Storlek** i sina Egenskaper (och i listen vid placering); det tar storlekens värden, och egna värden går före storlekens.

## Prova (Flex)

**Prova** (reglaget högst upp i Parametrar) låter dig testa värden utan att ändra delen. Medan det är på begär en ändring av ett värde bara en **förhandsvisning** från motorn: delen med de värdena ritas som en streckad **skuggbild** över delen i 3D, med dess **volym** under tabellen. Ett värde som inte ger någon del (ett djup som inte är positivt, en formel som misslyckas) visar motorns orsak i stället för en skuggbild.

**Behåll** gör de provade värdena till delens nya standardvärden, i ett ångrasteg. **Sätt tillbaka** glömmer dem; att slå av Prova gör samma sak.

![Prova: Bredd ändrad till 2 m, skuggbilden ritad streckad över bordet, volymen under tabellen](shots/studio-part-flex.webp)


## I modellen: de publicerade parametrarna

Tillbaka i modellen visar en placerad dels Egenskaper **enbart dess publicerade parametrar**. En instansparameter är ett fält att redigera för detta objekt (ett tomt fält är delens värde); en typparameter är skrivskyddad, med märket *typ*; en härledd parameter är skrivskyddad med märket *formel* och visar sin formel när man hovrar. **Deleditor (Tab)**, i avsnittet **Del** högst upp i Egenskaper, går in i editorn där resten ställs in. Med flera objekt av en del markerade sätts ett värde på alla. Om delen har storlekar väljer rutan **Storlek** där en storlek för objektet.

## En dels värden i förteckningar, filter och kalkylen

En placerad dels **publicerade parametrar**, även härledda sådana, är fält på elementet, namngivna efter sina nycklar: en fältförtecknings kolumn **L** listar varje placerad dels längd, **N** dess härledda antal stolpar, en formelkolumn `= L * N` räknar ut dem, ett filters regel *L är större än 10* tar de längre, och en etikett eller levande text skriver `{L}` (i projektets enhet). De räknas ut varje gång de efterfrågas från delen och objektets egna värden, så en förteckning följer genast ett värde du ändrar; ingenting lagras på elementet. I fältväljaren finns de bland **Dess parametrar**, i uppsättningen `Lapin_PartParameters` (`Lapin_PartParameters.L` namnger en när ett annat fält har samma namn). En opublicerad parameter är inget fält.

En parameter markerad **Mäts som** i sin radmeny är också en **mängd** för den placerade delen, i Lapins egen uppsättning `Lapin_PartQuantities` (`Lapin_PartQuantities.L` i en förteckning, mängdernas grupp i fältväljaren). Kalkylens artiklar på delen (**Bygg → Koppla artiklar…**, delen är en typ som vilken annan som helst) läser den först: en staketdel vars **L** är markerad Längd, prissatt med en artikel per meter, kostar 20 m för ett staket med L = 20 m, inte dess volym; ett heltal **N** markerat Antal, prissatt per styck, ger N stycken per placerad del. En artikel med en mätstorhet som delen inte har markerat läser delens kropp som tidigare (dess volym, dess yta). IFC-exporten skriver de markerade parametrarna som elementets mängduppsättning `Lapin_PartQuantities`, bredvid dess basmängder.


## Bibliotekets delar

Bläddrarens flik **Bibliotek** (den kallades Katalog) listar delarna under brickan **Delar**, var och en som ett kort med en liten bild av delen.

![Bibliotekets delar: projektets delar som kort](shots/parts-library.webp)

- **Ny del** skapar en och öppnar den i Deleditorn.
- På ett kort: **Placera** (även ett klick på kortet) lägger den i handen för placering, **Öppna i Deleditorn** redigerar den, **Duplicera** gör en kopia att ändra, och **Spara i bibliotek** sparar den på den här datorn som en `.lapinpart`-fil.
- Under **Från biblioteken** har de sparade delarna (samt de från företagets mappar och från tillägg) samma bild och en **Placera**-knapp: delen läggs till i projektet och läggs direkt i handen.

En del som ingen har placerat redigeras på ett **tillfälligt objekt**, som försvinner när editorn stängs; delen stannar kvar.

## Fiberriktning, deltyp och stycklistan

En dels kroppar är dess **skivor** när du ritar möbler: en stommes sidor, botten, topp och rygg. Varje skiva har en **fiberriktning** och en **deltyp**, och stycklistan räknar dem.

- **Fiberriktning**: åt vilket håll träets fibrer löper på skivan. **Längs den längsta sidan** är vad varje skiva har tills du ställer in något annat. **Vertikal** löper uppåt på en stående skiva och framifrån och bakåt på en liggande (ett hyllplan, en toppskiva); **Horisontell** löper tvärs över en stående skiva och tvärs över skåpet på en liggande; en **Ritad riktning** är tre tal i delens egna axlar (x, y, z), lagd på varje skivas yta.
- **Detaljtyp**: ett ord för vad skivan är (Skåpsida, Hyllplan, Rygg, Dörr, Lådfront…). Lapin föreslår några; vilket ord som helst från dig sparas.

Ställ in dem för en skiva i Deleditorn: kroppens formulär har **Fiberriktning** och **Detaljtyp**, så varje placerad kopia av delen har dem. Ställ in dem för en placerad del (eller valfri Studio-solid) i dess avsnitt **Skiva** i Egenskaper: dess fiberriktning där gäller för alla dess skivor och går före delens. Avsnittet listar också dess skivor så som Lapin mäter dem, längd längs fiberriktningen × bredd × tjocklek. En skiva med angiven fiberriktning visar sitt materials textur lagd längs den i 3D; en skiva utan ritas som den alltid gjort.

![Avsnittet Skiva för en skåpstomme: vertikal fiberriktning, deltyp, dess fem skivor uppmätta](shots/woodworking-board.webp)

### Vrid fiberriktning: vrid en skivas fiberriktning med ett klick

**Studio → Delar → Vrid fiberriktning** (även **Interiör → Skivor → Vrid fiberriktning**, eller skriv **GRAIN** på kommandoraden) vrider en skivas fiberriktning 90° med ett klick:

1. Starta verktyget och för markören över en skiva i 3D-vyn. Dess yta tänds med en pil längs sin nuvarande fiberriktning, och bredvid markören visas vad ett klick gör av den (*Vänster sida: Längsta sidan → Horisontell*).
2. Klicka. Fiberriktningen vrids ett kvarts varv: **Vertikal** blir **Horisontell** och tillbaka; **Längs den längsta sidan** blir riktningen tvärs över den; en ritad riktning vrids vinkelrätt mot sig själv på skivans yta. Texturen i 3D följer genast efter, och stycklistan mäter skivans nya längd och bredd nästa gång den visas.
3. Klicka på fler skivor, eller på samma igen. Varje klick är ett ångrasteg. **Esc** lämnar verktyget.

På en placerad del med flera skivor (en stomme, en sats) vrids bara den skiva du klickar på: de andra behåller sin fiberriktning. För att vrida många skivor på en gång markerar du dem först och klickar på en av dem, eller markerar dem och skriver **GRAIN**: varje skiva i varje markerad del vrids. Att välja en fiberriktning i avsnittet **Skiva** ställer in den för hela delen igen och ersätter vridningarna gjorda skiva för skiva.

![Vrid fiberriktning över en stommes sida: fiberriktningspilen och vad ett klick gör av den](shots/rotate-grain-hover.webp)

![Avsnittet Skiva efter ett klick: vänstra sidan 560 lång, dess fiberriktning tvärs över](shots/rotate-grain-board.webp)

**Studio → Delar → Stycklista** (och **Interiör → Stycklista**) skapar en förteckning över varje skiva i de placerade delarna, samt över de Studio-solider som är möbler eller har en egen fiberriktning eller deltyp: dess sammansättning (gruppen den står i), del, skiva, deltyp, material, längd längs fiberriktningen, bredd och tjocklek i millimeter, fiberriktning och antal. Lika skivor blir en enda rad med sitt antal, så som snickeriets kaplista vill ha dem. Måtten mäts på varje skiva så som den är byggd, så en tjockare skiva eller en skiva kapad av en skärare listar sitt verkliga mått. Exportera den till CSV eller XLSX som vilken förteckning som helst.

![Stycklistan: två stommar, den ena med tjockare skivor, deras skivor grupperade](shots/woodworking-part-list.webp)

För att skicka skivorna till ett CNC-program exporterar du dem som STEP per egenskap: se [STEP per egenskap](import-export.md#step-efter-egenskap).

## Paneler från en styrkropp

Möbler går snabbare att bygga runt en volym än skiva för skiva. En **styrkropp** är den volymen: en referens som delen byggs runt, aldrig en kropp i själva delen. Den har inget material, ingen volym, inga mängder, inget IFC och ingen plats i stycklistan; den ritas som en blå kontur (blå även medan dess del är markerad), med en **triangel på sin framsida som pekar uppåt** så att du alltid ser vilken sida som är framsidan (delens −Y) och vad som är upp. En ny dels låda är dess styrkropp; för att göra valfri kropp till en styrkropp, eller göra lådan till en solid igen, ändrar du dess **Drift** till **Styrkropp (referens)** eller tillbaka till **Ny**.

![En ny stommedel i Deleditorn: dess styrlåda i blått, triangeln på dess framsida](shots/studio-panels-driving.webp)

Dess ytor är där **paneler** kommer ifrån. Panelverktygen finns i slutet av Deleditorns verktyg (och i **Studio → Delar → Paneler**):

| Verktyg | Vad du klickar på, och sedan ställer in |
|---|---|
| **Skiva från yta** | Valfri yta på styrkroppen. Panelen förhandsvisas som en streckad kontur på den; dra eller skriv dess **tjocklek**: positiv går inåt, negativ står utanför ytan. Brickan **Centrerad** centrerar den på ytan. |
| **Lodrät skiva** | Styrkroppens vänstra eller högra yta. Planet flyttas inåt från den medan du drar; skriv **förskjutningen** (`300`) och tryck på Enter: en mellanvägg står där. |
| **Vågrät skiva** | Dess under- eller överyta: ett hyllplan, förskjutningen uppåt eller nedåt från den. |
| **Frontskiva** | Dess fram- eller baksida: en rygg eller en front indragen. |

Du klickar genom den blå konturen: Lapin hittar ytan på styrkroppen under markören, även bakom redan skapade paneler. De vertikala, horisontella och frontala panelerna är 18 mm tjocka, eller lika tjocka som delens parameter **T** (eller **Tjocklek**) när den har en sådan.

En panel **stannar vid de paneler som skapats före den** och som den möter: gör sidorna först, så går botten och toppen mellan dem, och en rygg mellan alla fyra. Det är hörnförbandet, ett stumt förband där den tidigare panelen löper förbi.

![En stomme klädd med sidor, botten, topp, en rygg indragen 10 mm och en mellanvägg](shots/studio-panels-carcass.webp)

Ändra en panel med pennan på dess rad i bläddraren:

- **Tjocklek**, och hur den **Står**: innanför ytan, centrerad på den eller utanför den (en dörr).
- **Förskjutning**: hur långt in från sin yta den står (`10 mm` för en indragen rygg; negativ går utåt).
- **Stannar vid**: de paneler den stöter emot. För att vända ett hörnförband avmarkerar du sidan här och kryssar i den här panelen i sidans formulär. I valfri vinkel ligger änden mot den andra panelens yta genom hela tjockleken, och panelen som löper förbi stänger hörnet, även vid ett lutande hörn eller ett inre (konkavt) hörn.
- **Gering med**: de paneler den möter i gering: båda kapas i planet halvvägs mellan dem, i valfri vinkel och med olika tjocklek. Att kryssa i det ställer in geringen på båda panelerna på en gång (ett ångrasteg) och släpper deras stumma förband.
- **Indragna kanter**: vänster, höger, fram, bak, botten, topp, var och en en längd eller `=formel` (ett hyllplan `20 mm` indraget från framkanten).
- **Aktiv**: av, panelen utelämnas ur delen, dess listor och IFC; **Skapas när** tar en formel av parametrarna (`HasShelf`), så att en och samma del kan vara ett skåp eller en lådlåda.
- **Fibrer längs**: den kant på panelen som dess fiberriktning löper längs (vänster, höger, fram, bak, botten eller toppkant). Den stannar på den kanten när delens mått ändras, trätexturen följer den och stycklistan mäter panelens längd längs den. I stycklistans kolumn **Fiberriktning** står det *Längs dess underkant* (eller den kant du valde). Tomt: fiberriktningen så som den ställs in på valfri skiva (Vrid fiberriktning, avsnittet **Skiva**).
- **Material** och namnet. Deltypen ställs in som på vilken skiva som helst.

**Panelens fiberriktning** (bland panelverktygen) väljer fiberriktningens kant i 3D: för markören över en panel på en placerad del, så löper en tjock bärnstensfärgad pil med mörk kant längs kanten närmast markören, ritad ovanpå allt så att den syns på varje panelfärg; klicka för att låta fiberriktningen löpa längs den. Varje klick är ett ångrasteg; **Esc** lämnar verktyget.

![En panels formulär: dess tjocklek, förskjutning, panelerna den stannar vid och dess indragna kanter](shots/studio-panels-form.webp)

Varje siffra kan vara en formel, och varje panel räknas ut på nytt från styrkroppen, så att ändra **W**, **D** eller **H** (eller en placerad kopias värden) flyttar varje panel med den. Om ytan som en panel skapades från försvinner (styrkonturen förlorade en sida) byggs resten av delen ändå och panelen namnges under delens problem: välj en annan yta åt den eller ta bort den. En styrkropp med paneler skapade från sig kan inte tas bort; slå av den eller ta bort dess paneler först. Paneler är verkliga skivor: de har material, IFC, mängder, fiberriktning och de finns med i stycklistan.

## Tvångssätt del: delens egna skisser


En del vars kroppar är skrivna som hörn (`[W, D]`, `[W - L, L]`…) kan göras om till en del med **egna skisser**. I bläddraren trycker du på **Villkora del** under Kroppar. Varje kropps kontur blir en skiss på sitt plan, där varje hörn hålls fast av horisontella och vertikala mått som bär samma formler, så att delen behåller exakt den form och volym den hade. Bläddraren listar sedan dessa skisser, med hur fri var och en är, och knappen försvinner. Det är ett ångrasteg.

![Bläddraren efter Tvångssätt del: delens skisser, var och en fullt tvångssatt](shots/studio-part-constrained.webp)


## Redigera en dels skiss

En dels skiss öppnas på **samma skissyta som varje annan skiss i Lapin**:

- 3D-kameran vrids för att titta rakt mot skissens plan, och går tillbaka när du lämnar;
- resten av delen förblir nedtonad, och skissen ritas på sitt plan: dess former färgade efter hur fria de är (blå fri, mörk fullt låst, röd i konflikt), dess tvångssymboler och dess mått;
- listen längst ner namnger skissen, anger hur många **frihetsgrader** den fortfarande har och rymmer Rita-verktygen, tvångsverktygen, **Slutför skiss** och **Avbryt**;
- skissen är **delens**, så varje objekt av den följer efter när du avslutar. Den visas med delens **standardvärden**: när detta objekt har egna värden säger en anmärkning *Redigerar delen: värden som visas är dess standardvärden*.

![En dels skiss på skissytan: kameran vinkelrätt mot dess plan, formerna, symbolerna och listen](shots/studio-part-sketch.webp)

- **Rita och redigera** med Ritas kommandon: **Linje**, **Polylinje**, **Spline**, **Rektangel**, **Cirkel**, **Båge**, **Ellips**, **Förskjut**, **Beskär**, **Förläng**, **Avrunda**, **Fasning**, **Radera** samt Flytta, Kopiera, Rotera, Spegla. En punkt som placeras på en befintlig punkt förblir **sammanfallande** med den (håll ner Ctrl för att placera den fritt). En dels skiss tar linjer, polylinjer, splinar, cirklar, bågar och ellipser: en skraffering, en text eller en konstruktionslinje nekas när du avslutar.
- **Begränsningar**: samma verktyg som i en plans skiss. Dubbelklicka på ett mått för att ändra dess värde, eller skriv `=` och en formel av parametrarna (`=W - 2*L`), eller `Namn = värde` för att skapa en parameter. Se [Skisstvång](sketch-constraints.md).
- **Öppna i 2D** visar samma skiss plant; **Tillbaka till 3D** återvänder.

![En linje ritad med Ritas Linje på delens skiss](shots/studio-part-sketch-line.webp)

**Slutför skiss** (eller **Esc** utan något aktivt kommando) skriver skissen till delen i **ett ångrasteg**: varje objekt av delen följer med, och formerna som redan fanns där behåller sin identitet. Om skissen inte kan behållas (den löser inte ekvationssystemet, en kropp förlorar sin kontur) säger Lapin varför och skissen förblir öppen. **Avbryt** släpper det som ritats.

## Element som en del innehåller

En del kan innehålla **nativa element**: väggar, plattor, möbler, installationsutrustning och vad som helst som står på ett våningsplan. Gör en bänk, lägg väggen bakom den i delen, så har varje objekt av delen sin egen vägg.

1. Placera ett objekt av delen och rita eller placera elementen bredvid det, på samma våningsplan.
2. Markera den placerade delen tillsammans med elementen och välj **Studio → Lägg till i del**. Utan en placerad del och andra element markerade säger ett meddelande vad som ska markeras.
3. Elementen tillhör nu delen: varje annat objekt av delen får sin egen kopia, placerad på samma sätt som delen.

![En bänk med en vägg bakom sig, det andra objektet vridet och bredare](shots/part-members-3d.webp)

**Redigera.** Öppna Deleditorn (**Tab**) så kan elementen väljas och redigeras där, med vilket kommando som helst: ändra väggens tjocklek, flytta den, ge den en typ. Ändringen skrivs tillbaka till delen och når varje placerad del. Utanför editorn markerar ett klick på ett element i en del hela delen; dess Egenskaper anger vilken del som håller det, med **Deleditor**.

**Element i bläddraren.** Bläddraren har ett avsnitt **Element** som listar varje element med dess klass. **Markera** väljer det, och **Släpp** frigör det: det stannar i detta objekt som ett vanligt element och försvinner från de andra objekten.

**Styrningar.** Ett elements attribut kan följa en formel av delens parametrar: välj attributet (till exempel en väggs `length` eller `height`), skriv formeln (`W`, `H / 2`) och tryck på **Uppsättning**; papperskorgsknappen stoppar den. Med `length = W` är väggen lika lång som bänken är bred, i varje objekt, oavsett dess bredd. Ett styrt värde följer sin formel.

![Bläddraren: väggen under Element, dess längd styrd av W](shots/part-members-tree.webp)

**Vad som flyttas med delen.** Att flytta, vrida, spegla, kopiera och radera ett objekt av delen tar dess element med sig. En del av enbart element behöver ingen egen kropp.

**I IFC.** Elementen skrivs ut som sina egna klasser (en IfcWall förblir en IfcWall). Vart och ett är en del av den placerade delen genom en aggregeringsrelation (`IfcRelAggregates`), och en del av enbart element skrivs som en `IfcElementAssembly`. Mängder räknas en gång, på elementen, inte en gång till på delen.

**Begränsningar.** Möten med väggar utanför delen behålls inte när delen byggs om. Ett element som kom från en fil, en Studio-solid, en väggöppning (välj dess vägg, som tar den med sig) eller en placerad del kan inte läggas till.

## Spara som del och spräng del

Du behöver inte börja i Deleditorn. Modellera på plats, med solider, skisser och element, och **spara sedan det du gjort som en del**: ett fäste ritat som en platta, en stolpe och ett hål blir en enda placerad del som du kan placera igen, ändra med dess parametrar och ta med i förteckningar.

1. Markera det som utgör delen: Studio-solider (med de levande booleska operationerna som skär dem), slutna skisser och nativa element.
2. Tryck på **Studio → Delar → Spara som del**, välj **Spara som del…** i högerklicksmenyn, eller skriv **SAVEPART** (Rhinos **Block**).
3. Lapin frågar efter delens **origo**: klicka på en punkt, eller tryck på <kbd>Enter</kbd> för markeringens lägsta hörn, på dess våningsplans nivå. Delens axlar är modellens.
4. Dialogrutan **Spara som del** frågar efter **namn** och **IFC-klass** (den första solidens), och listar allt markerat med vad det blir. **Behåll originalen** lämnar dem där de är och placerar delen över dem. Tryck på **Spara som del**.

![Dialogrutan Spara som del: namnet Fäste, dess klass, och en platta, en stolpe, ett snitt och ett hål listade med vad var och en blir](shots/save-as-part-dialog.webp)

En placerad del står där markeringen var, och den är markerad. Hela steget är **ett ångrasteg**.

![Fästet som en placerad del: ett objekt i modellen, markerat](shots/save-as-part-3d.webp)

**Vad som blir vad.**

- En **Studio-solid** blir en **kropp** i delen. En extrusion eller en rotation behåller sitt recept: dess skiss kopieras in i delen med sina tvång, med sitt djup eller sin vinkel och sina steg (rundningar, urholkningar); en låda och en cylinder blir den extruderade skiss de är. Lapin behåller ett recept bara när delen får solidens volym, inom 1 mm³. En **levande boolesk operation** blir delens **Förena**, **Skär** eller **Skärning** av den kropp den verkade på.
- En **sluten skiss** med rollen **Hål** blir en kropp som skär. Varje annan sluten skiss blir en kropp som skjuts 0,5 m.
- Ett **nativt element** (en vägg, en platta, en möbel) blir en **medlem** i delen, som med Lägg till i del; en dörr eller ett fönster följer med sin vägg. Mått och texter utelämnas.
- Varje annan solid (ett nät, en SubD, en svepning, en loft, en sfär, en solid skissad på ett lutande plan) behålls som en **fast kropp** av sina trianglar: den behåller sin form, men ingen parameter styr den. Lapin namnger dessa när det är klart.

**GlobalId.** Den placerade delen tar **den första solidens GlobalId** (den solid de andra skär eller fogar), så den förblir samma objekt för förteckningar och IFC. Medlemmar behåller sina. De andra soliderna försvinner, som former som slagits samman med Lägg till. Med **Behåll originalen** får delen ett nytt.

**Avvisas, med elementets namn.** En placerad del (öppna den i Deleditorn i stället), ett element på ett annat våningsplan än de övriga, en boolesk operation med något som inte är markerat, en öppen skiss, en dörr utan sin vägg: Lapin säger vilket och ändrar ingenting.

**Del från skiss** och **Lägg till i del** finns kvar, av gammal vana och för skript: i menyfliksområdet ligger de under pilen på **Spara som del**, och **Del från skiss** finns fortfarande på fliken Rita.

### Spräng del

**Studio → Delar → Spräng del** (eller **EXPLODEPART**, Rhinos **ExplodeBlock**, eller <kbd>EXPLODE</kbd> med enbart placerade delar markerade) ger tillbaka delen som vanliga saker: dess kroppar blir **Studio-solider** med sina skisser på referensplan där delen hade dem, och dess medlemmar blir vanliga element. Själva delen finns kvar i projektet (**Studio → Delar…**), redo att placeras igen. Det är **ett ångrasteg**.

![Delen sprängd: plattan, stolpen, snittet och hålet är solider igen, var och en markerad](shots/save-as-part-exploded.webp)

## Skulpturell modellering och CNC-utdata

**Deleditor** har en verktygsgrupp **Skulptur och CNC** för ornamentala och CNC-klara delar:

- **Fläta**: skapar flersträngade tvinnade rep, platta flätor eller rörformade korgflätningar längs vilken 3D-kurva eller skiss som helst, med formelstyrd stigning, amplitud, profil och vridriktning (S/Z).
- **Snida**: för en V-fräs, kulfräs, planfräs eller en holkjärnsprofil med varierande djup (mjuk inramp / utramp) för att snida räfflor och ornament, samt som tillval 2.5D CNC-hörnavlastningar (dogbone/T-bone) på extruderade skisser.
- **Relief**: gör vilken PNG-höjdkarta som helst (8 eller 16 bitar) till en vattentät plan eller cylindrisk basrelief med kanttoning och utjämning. När ett tillägg för djupkartor är installerat (`@lapin/sdk` `addDepthProvider`) gör en knapp **Skapa djupkarta** ett fotografi till en höjdkarta lokalt.
- **Deformera** (`Bend`, `Twist`, `Taper`) och **Flöde** (`Flow along curve`): deformerar eller lindar vilken skulpturell kropp som helst längs en kurva med bibehållen vattentäthet.
- **Spåra**: spårar slutna konturer från en PNG-referens direkt till en redigerbar delskiss.
- **CNC**: kontrollerar underskärningar i 3-axlig lodrät riktning (`-Z`), snäva innerhörn, tunna väggar och ämnesspill; exporterar binär **STL**, **3MF** (millimeter, Z uppåt, G54-origo) och **16-bitars PNG-höjdkartor**; delar upp för stora delar i **plattor med hål för styrstift** i bordets storlek; eller **skivar** en solid i 2.5D-arklager som en nästlad **DXF**.

## Vart du går härnäst

Sidan Studio berättar hur du modellerar solider, och sidan Familjer hur Delhanteraren, placering och Skapa del från skiss fungerar. Skisser i en del hålls samman med **tvång** och mått: se [Skisstvång](sketch-constraints.md).
