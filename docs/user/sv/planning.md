---
title: Planering
order: 97
summary: "Arbetstidplanen i ett Gantt-diagram: genererad från modellen eller skapad för hand, aktiviteter i en WBS, milstolpar, kopplingar med fördröjning, kritisk linje beräknad på en kalender med Rumäniens lagstadgade helgdagar; 4D-simuleringen av byggnaden som växer dag för dag, i vyer, på ritningsblad och som video; framsteg markerade på plats, även från en telefon, mot en baslinje; arbetslag, maskiner och formsatser på aktiviteterna, resurshistogram och resursutjämning; till och från MS Project, IFC och Excel."
---

## Fliken Konstruktion

![Fliken Konstruktion](shots/ribbon-planning.webp)

- **Generera tidplan…**: en hel tidplan skapad från modellen i ett enda steg (nedan).
- **Gantt**: öppnar tidplanen under vyn. Skärmen delas i två rader så att du ser modellen ovanför och tidplanen nedanför.
- **Kalender…**: arbetsdagar och arbetstider, helgdagar och vinteruppehåll (nedan).
- **Aktivitet** och **Milstolpe**: en ny aktivitet eller milstolpe före den aktivitet som är markerad i Gantt-schemat (eller sist).
- **Öka indrag**, **Minska indrag**, **Länk** och **Ta bort länk**: WBS-strukturen och kopplingarna för de markerade aktiviteterna.
- **Lägg till i aktivitet…** (TA) och **Element utan aktivitet**: modellens element i aktiviteterna (nedan).
- **Simulera**, **Etappblad…**, **Gantt på ritningsblad** och **Exportera video…**: 4D-simuleringen, modellen så som tidplanen visar den en viss dag (nedan).
- **Markera som klar** (MD), **Markera som påbörjad** (MS), **Markera som ej påbörjad**, **Spara baslinje**, **Rensa baslinje** och **Importera framsteg…**: framsteg och baslinjen (nedan).
- **Resurser**: **Resurser…** (arbetslag, maskiner, formsatser och vilka aktiviteter de ligger på), **Resursutjämna** och **Histogram**.
- **Importera MS Project…**, **Exportera MS Project…**, **Exportera XLSX** och **Exportera IFC…**: tidplanen till och från andra program (nedan).

Ett projekt har en tidplan. Den skapas första gången du lägger till en aktivitet eller genererar en, och börjar nästkommande måndag. Ändra dess startdatum i Gantt-schemats verktygsfält.

## Generera tidplanen från modellen

![Generera tidplan: mallarna, fliken Start och förhandsgranskningen](shots/planning-generate.webp)

**Konstruktion → Generera tidplan…** (finns även i Gantt-schemats verktygsfält) skapar en komplett tidplan från modellen: en aktivitet för varje arbetsmoment, och för varje våningsplan där momentet går plan för plan, där varje aktivitet redan innehåller sina element. Till vänster finns **mallarna**: **Betongstomme**, **Bärande murverk**, **Stålhall** och **Träregelstomme**. Lapin markerar den som modellen efterfrågar som *föreslagen*: en stålhall när modellen har en sådan, en trästomme när väggarna är regelstomme, bärande murverk när den saknar pelare, annars en betongstomme. Ovanför dem finns projektets egna stilar (**Spara som stil…** sparar den specifikation du ställt in, för detta projekt och nästa du skapar från det).

Till höger finns **förhandsgranskningen**: de aktiviteter generatorn skulle skapa, som staplar, var och en med den mängd som bestämde tiden, och under dem antalen:

- **Länkade element**: de element som aktiviteterna tar med av alla dem som behöver en aktivitet. Det är den viktigaste siffran här. När några lämnas utanför markerar **Visa elementen utan aktivitet** dem i vyn, och **Ett steg för dem** lägger till ett steg som tar med deras typer.
- **Varaktigheter från normer** och **Varaktigheter som standard (ingen norm)**: hur många aktiviteter som tidsattes av en norm och hur många som tog sitt stegs dagar.
- **Formsättning och ställningar på sina värdars aktiviteter** (nedan).

**Tillämpa** skriver tidplanen i ett enda ångra-steg. Skärmen delas då: modellen ovanför, Gantt-schemat nedanför.

### Fliken Start

- **Start**: tidplanens första dag.
- **Dela efter våning**: en aktivitet per våningsplan för de steg som går våning för våning (stomme, murverk, ytskikt); kryssa ur för en aktivitet per steg.
- **Rivning först**: de element som faserna river läggs i en **Rivning**-aktivitet före alla andra (dess IFC-sort DEMOLITION). Befintliga element som står kvar hör inte till någon aktivitet.
- **Form** och **Ställning**: om dessa tillfälliga element följer sina värdars aktiviteter (nedan).
- **Behåll aktiviteter gjorda för hand**: när tidplanen genereras på nytt (nedan).

### Fliken Sekvens

![Fliken Sekvens: stegen i ordning](shots/planning-generate-sequence.webp)

Mallens steg i ordning. Varje steg kan slås av, byta namn och flyttas upp eller ner med sina pilar. Det anger om det går **en gång** för byggnaden eller **per våningsplan**, och hur det följer på föregående steg på samma våningsplan: slut till start (FS), eller start till start (SS) med en fördröjning, för ytskikt som klättrar efter stommen. Pennan öppnar vad steget bygger: typerna av element, valda bland dem som modellen har, och **Del** av dem (hela elementen, deras stomme eller deras ytskikt, precis som en aktivitets del).

Kopplingarna kommer från ordningen: varje aktivitet följer på föregående steg på samma våningsplan och på samma steg på våningsplanet under. I bärande murverk och trästommar väntar dessutom ett våningsplans väggar på bjälklaget från våningsplanet under.

Varje aktivitet skapas med en **regel** (dess typer, dess våningsplan), så den behåller sina element: en vägg som ritas efter genereringen ansluter sig själv till sin aktivitet utan att du behöver generera om.

### Fliken Varaktigheter

![Fliken Varaktigheter: normerna och varje stegs norm, arbetslag och dagar](shots/planning-generate-durations.webp)

En aktivitets varaktighet kommer från dess elements mängd (från mängdavtagningen: stommens volym, ytskiktens area, dörrar och fönster per styck, stålet efter vikt) och en **tidsnorm**:

*varaktighet = mängd × mantimmar per enhet ÷ (arbetslag × timmar per dag)*, i hela arbetsdagar. Till exempel blir 4,5 m³ murverk vid 4 mantimmar per kubikmeter, med ett arbetslag om 2 som arbetar 8 timmar, 18 ÷ 16 = 1,125, alltså 2 dagar.

Normerna är dina egna. Lapin skickar inte med någon normbok. **Importera normer…** läser in din tabell från en CSV- eller XLSX-fil: en kolumn för koden, en för texten, en för enheten (m3, mc, m2, mp, m, ml, buc, pcs, kg, t…), en för mantimmar per enhet (eller en produktivitet i enheter per timme), och valfritt en för arbetslaget. Rubrikerna får vara på engelska eller rumänska. **Mall (CSV)** sparar kolumnerna med några rader ungefärliga värden skrivna av Lapin, var och en markerad som *vägledande*. **Använd Lapins riktvärden** lägger in de raderna i projektet för att prova generatorn; dialogrutan varnar då för att varaktigheterna kommer från vägledande värden, inte från en norm.

Under normerna väljer varje steg sin **Norm**, sitt **Arbetslag** (0: normens eget) och sina **Dagar**, som används när ingen norm tidsätter det. Fliken Kalender visar den kalender varaktigheterna räknas i; dess timmar per dag delar mantimmarna.

### Genererad på nytt

Öppna generatorn igen och klicka på **Tillämpa**: tidplanen skapas på nytt över samma aktiviteter, så att deras ID:n bevaras. Det du har ändrat för hand finns kvar:

- en genererad aktivitet du redigerat (dess namn, varaktighet, datum, regel, del) är **Behållen som redigerad**, ikryssad i dess Egenskaper; kryssa ur den för att återskapa den från sitt steg;
- de element du lagt till i en aktivitet eller tagit bort för hand stannar kvar som dess undantag;
- de aktiviteter och kopplingar du skapat själv ligger kvar; kryssa ur **Behåll aktiviteter gjorda för hand** för att bara behålla de genererade.

![En genererad aktivitet: dess varaktighet utifrån mängd och norm](shots/planning-generated.webp)

I Egenskaper anger en genererad aktivitet var dess varaktighet kom ifrån: mängden, normen och arbetslaget, eller stegets dagar när ingen norm tidsatte den.

![En genererad aktivitet i Egenskaper](shots/planning-generated-task.webp)

### Formar och ställningar

En form eller en ställning från **Markarbeten** har ingen egen aktivitet: den följer aktiviteterna för det den betjänar. En form sätts upp när dess bjälklag, balk eller vägg börjar byggas, och rivs när de dagar som angetts på dess typ har gått efter att den är färdig (**Riven efter**, i arbetsdagar: 21 för bjälklag och balkar, 7 för väggar, pelare och fundament om inte typen anger annat). En ställning står från den första aktiviteten på dess väggar till den sista, inklusive deras ytskikt. Markera en sådan så visar dess Egenskaper när den är **På plats** och vilka aktiviteter den **Följer**.

Andra tillfälliga arbeten som byggs och tas bort inom en enda fas, utan något de står vid (en fass betongsuggor, skyltar, flaggvakter), planeras som vilket element som helst: en aktivitets regel tar med dem (efter klass, efter **Faser** eller **Rivd i**), **Generera tidplan…** placerar ut dem, och **Element utan aktivitet** listar de som ännu saknar aktivitet.

## Gantt-schemat

![Gantt-schemat under 3D-vyn, en aktivitet markerad](shots/planning-gantt.webp)

Till vänster finns aktivitetstabellen: radnummer, **WBS**-kod, namn, **Varaktighet** i arbetsdagar, **Start** och **Slut**, **Föregångare** samt totalt **Slack**. Till höger är varje aktivitet en stapel på tidsskalan:

- en **aktivitet** är en blå stapel, röd när den ligger på den kritiska linjen;
- en **sammanfattningsaktivitet** (en aktivitet med underordnade aktiviteter) är en mörk klammer från sin första aktivitets start till sin sista aktivitets slut;
- en **milstolpe** är en romb;
- en **insatsaktivitet** är en tunn linje med ett märke i varje ände (se nedan).

Arbetsfria dagar är skuggade och dagens datum är en streckad linje. **Dagar**, **Veckor**, **Månader** och **Kvartal** ändrar skalan, liksom <kbd>Ctrl</kbd> + mushjulet. Knappen med fyra hörn visar hela tidplanen och **Idag** rullar till dagens datum. **Kritisk linje** slår på och av den röda färgen. Pilen bredvid en sammanfattningsaktivitets namn fäller ihop och vecklar ut aktiviteterna under den.

Gantt-schemat är en vy precis som de andra: det har en flik, och på skrivbordet kan det öppnas i ett eget fönster för en andra skärm.

### Redigera i tabellen

Dubbelklicka på en cell för att skriva i den. <kbd>Enter</kbd> behåller värdet och <kbd>Escape</kbd> avbryter.

- **Varaktighet**: arbetsdagar; 0 gör aktiviteten till en milstolpe.
- **Start**: aktiviteten börjar tidigast den dagen (ett villkor, se nedan).
- **Slut**: varaktigheten blir antalet arbetsdagar från starten till den dagen.
- **Föregångare**: som i MS Project, radnummer åtskilda med kommatecken, vart och ett med typ och fördröjning: `3`, `5SS`, `7FF+2`, `2FS-1d`.

Tangentbordet fungerar som i en tabell: <kbd>↑</kbd> och <kbd>↓</kbd> flyttar markeringen, <kbd>Insert</kbd> lägger till en aktivitet före den markerade (<kbd>Shift</kbd>+<kbd>Insert</kbd> en milstolpe), <kbd>Delete</kbd> tar bort de markerade aktiviteterna tillsammans med det som ligger under dem, <kbd>Tab</kbd> ökar indrag och <kbd>Shift</kbd>+<kbd>Tab</kbd> minskar indrag, <kbd>F2</kbd> byter namn.

### Redigera i diagrammet

- **Dra en stapel** för att flytta aktiviteten. Den börjar då tidigast den dag du släpper den på. Datumet visas medan du drar.
- **Dra i en stapels ände** för att ändra dess varaktighet. Antalet arbetsdagar visas medan du drar.
- **Länka två aktiviteter**: håll musen över en stapel och dra sedan från den lilla cirkeln i ena änden till en annan stapel. Vilka ändar du förbinder avgör typen: från slutet till den andras start är slut-till-start (FS), start till start SS, slut till slut FF, start till slut SF.
- **Klicka på en pil** för att ändra kopplingens typ och fördröjning (i arbetsdagar; negativt är en överlappning) eller för att ta bort den.

Varje ändring är ett ångra-steg.

## En aktivitet i Egenskaper

![En aktivitet i Egenskaper](shots/planning-task.webp)

Markera en aktivitet så visar Egenskaper den: dess namn, dess IFC-sort, dess varaktighet, om den är en milstolpe, dess datum samt:

- **Villkor**: **Så tidigt som möjligt** (standard), **Så sent som möjligt**, **Start tidigast** ett datum eller **Måste starta den** ett datum. En aktivitet som måste börja innan dess föregångare slutar tar bort glapp från dem. Deras glapp blir då negativt och de blir kritiska. En aktivitet **så sent som möjligt** flyttas så sent som det som följer efter och projektets slut tillåter: utan något efter sig, till sina sena datum; före andra aktiviteter, fram till deras start. Dess fria glapp förbrukas då (0) och föregångarnas växer, men totalt glapp, projektets slut och den kritiska linjen förblir oförändrade. Använd det för arbete du vill ha utfört just in time, som en leverans eller en tillfällig konstruktion.
- **Insatsaktivitet**: se nedan.
- **Våtarbeten**: betong, avjämningsmassa, puts. En våt aktivitet arbetar inte under kalenderns vinteruppehåll när uppehållet är påslaget.
- **Total slack** och **Fri slack**: hur många arbetsdagar aktiviteten kan försenas utan att flytta slutet, respektive utan att flytta det som följer efter den. **Sen start** och **Sent slut** är de senaste datumen som bevarar slutet.
- **Föregångare**: varje ingående länk, med typ och fördröjning att ändra eller ta bort. **Efterföljare** listar det som följer efter aktiviteten.

## Insatsaktiviteter

En **insatsaktivitet** (en *hammock*) är arbete som pågår lika länge som annat arbete: platsledning, arbetsledning, en hyrd kran, en byggbod. Den har ingen egen varaktighet. Den startar när dess **Från aktivitet** startar och slutar när dess **Till aktivitet** slutar, och när dessa flyttar sig följer den med dem. Den styr ingenting (en länk från den håller ingen aktivitet tillbaka), har inget glapp och ligger aldrig på den kritiska linjen.

För att skapa en sådan markerar du i Gantt-schemat de aktiviteter den spänner över (den första och den sista räcker) och klickar på **Insatsaktivitet** i Gantt-schemats verktygsfält: den nya aktiviteten startar med den som startar först och slutar med den som slutar sist. Eller markera valfri aktivitet och kryssa i **Insatsaktivitet** i Egenskaper och välj dess **Från aktivitet** och **Till aktivitet**. I stället för att välja dem kan du länka den som i MS Project: en start-till-start-länk från aktiviteten den börjar med och en slut-till-slut-länk från den den slutar med (fördröjningar räknas). Utan ett slut behåller den sin egen varaktighet från starten; utan en start börjar den med projektet.

Dess **Varaktighet** i tabellen och i Egenskaper är antalet arbetsdagar den spänner över, beräknat och inte inskrivet; dess stapel dras inte. Den kan ligga under en sammanfattningsaktivitet: sammanfattningen spänner över den, men tar sitt glapp och sin kritiska markering från sina övriga aktiviteter. En sammanfattningsaktivitet i sig kan inte vara en insatsaktivitet.

Vad en insatsaktivitet kostar medan den pågår (en platschef per vecka) går in i kalkylen som en **tidsbunden post**: se [Kostnadskalkyl](cost.md).

## Planera efter egna fält

![Gantt-schemat färgat efter fältet Sector, med förklaring och en Sector-kolumn](shots/planning-gantt-fields.webp)

Kontor namnger egenskaper på sitt eget sätt, och tidplanen följer med. Överallt där en aktivitet, ett steg eller Gantt-schemat frågar efter ett **fält** väljer du bland projektets fält: modellens egna, en egenskap från en importerad IFC-, Fragments- eller BOS-fil (`Pset_Firma.Etapa`), en mängd, en formel eller ett av ditt kontors namn (**Hantera → Projektinställningar… → Fältnamn…**, se [Förteckningar](schedules.md)). En fils egenskap och din egen parameter fungerar likadant.

### Regler efter valfritt fält

![En aktivitets regel med villkor på ett fält](shots/planning-rule-fields.webp)

Under **Element** i Egenskaper, under **Hitta dem med en regel**, lägger **Villkor** till regler i den redigerare som Snabbval och vyfilter använder (se [Snabbval](interface.md#snabbmarkering)): ett fält, en operator (är, innehåller, börjar med, är större än, är mellan, är ett av, har ett värde…) och ett värde, föreslaget utifrån vad modellen innehåller. Alla villkor måste vara uppfyllda, tillsammans med sorter, våningsplan och övriga. Det är regeln som sparas, inte elementen: en vägg som ritas senare med det fältet ansluter sig själv till aktiviteten.

### Dela upp ett genererat steg efter ett fält

I **Generera tidplan…** öppnar pennan på ett steg **Bara elementen med** (samma villkor), **Dela upp efter** (upp till fyra fält, i ordning), **Varaktighet från fält** och **Mängd från fält**. Ett steg uppdelat efter *Sector* skapar en aktivitet för varje sektor (*Masonry · Sector A*, *Masonry · Sector B*, och *no Sector* för väggarna utan sektor), under en sammanfattningsaktivitet; sektorerna på ett våningsplan arbetar parallellt. När schemat genereras på nytt behåller varje värde sin aktivitet.

**Varaktighet från fält** tar de dagar varje element bär på (ett fält eller en formel som `= Firma.Volum * 2`), summerat och avrundat uppåt. **Mängd från fält** ersätter det inbyggda måttet under stegets norm. Båda kan även ställas in på en aktivitet i Egenskaper, med dess **Norm** och **Arbetslag**. Varaktigheten sparas på aktiviteten: efter att modellen ändrats räknar **Tidsätt om från fält** (i Gantt-schemats verktygsfält eller under fliken Konstruktion) ut varje sådan aktivitet på nytt.

### Gantt-schemat efter fält

**Visning…** i Gantt-schemats verktygsfält:

- **Färglägg efter** ett fält färgar staplarna efter värde, med en förklaring under verktygsfältet. Varje värdes färg kan ändras; aktiviteter vars element har olika värden blir grå, och kritiska staplar behåller en röd kontur.
- **Gruppera efter** ett fält grupperar raderna under en rubrik för varje värde, som du kan fälla ihop. Endast de aktiviteter som utför arbetet listas; fönstret ändras, medan ett ritningsblad behåller WBS-ordningen.
- **Kolumner** lägger till upp till sex fältkolumner i tabellen, bredvid de inbyggda.

**Återställ** tar bort visningen; **Fältnamn…** öppnar ditt kontors namn. Gantt-schemat på ett ritningsblad ritar det som fönstret visar.

## Den kritiska linjen

Lapin beräknar tidplanen efter varje ändring. En framåträkning hittar de tidigaste datumen och en bakåträkning de senaste. Aktiviteterna utan glapp utgör den kritiska linjen, och en försening av någon av dem flyttar slutet. En länk till en sammanfattningsaktivitet håller tillbaka varje aktivitet under den. En länk från en sammanfattningsaktivitet startar vid dess första aktivitets start och slutar vid dess sista aktivitets slut. Lapin nekar en länk som skulle skapa en slinga. Aktiviteter med "så sent som möjligt" flyttas därefter till sina senaste datum, den sista först, och insatsaktiviteter placeras på de aktiviteter de spänner över. Ingetdera ändrar de övriga aktiviteternas datum, slutet eller den kritiska linjen.

## Modellens element i aktiviteterna

![Aktiviteten Murverk markerad: dess väggar markerade i 3D](shots/planning-links.webp)

En aktivitet innehåller element ur modellen så att tidplanen vet vad som byggs när. Markera en aktivitet så ritas dess element markerade i 3D och i planerna; dubbelklicka på dess stapel för att markera och zooma in dem. Markera element i en vy så markeras raderna för deras aktiviteter i Gantt-schemat. Kolumnen **Element** räknar varje aktivitets element (en sammanfattnings med dem i aktiviteterna under den).

### En regel

![En aktivitets element i Egenskaper](shots/planning-task-elements.webp)

Under **Element** i Egenskaper kryssar du i **Hitta dem med en regel** och väljer vad aktiviteten tar med, på samma sätt som i en förtecknings filter: **Slag**, **Våningar**, **Typer**, **Material**, **Grupper** och **Faser**, där varje värde visar hur många element som har det. Alla villkor du anger måste gälla; ett som lämnas tomt släpper igenom allt. Det är regeln som sparas, inte elementen: en vägg som ritas i morgon på bottenvåningen ansluter sig själv till aktiviteten "Murverk bottenvåning". **Regel från markeringen** skapar en regel utifrån de markerade elementens sorter och våningsplan.

### Produkter och platser

En regel kan också ange **produkter** och **platser**. En produkt är en kod i projektets produktuppdelning (PBS): den klassificering som heter *PBS*, annars projektets enda klassificering. En kod tar även med posterna under sig. En plats är byggnaden, ett våningsplan eller ett rum. Aktiviteten tar då de element som är märkta med en av dessa produkter och står på en av dessa platser. Ett rum innehåller det som står i det samt de dörrar och väggar som ligger i dess kant (upp till 30 cm från dess kontur). Sådana regler kommer från en fil (IFC, MS Project) eller ett skript, och Lapin behåller dem och hittar deras element som vilken annan regel som helst. Du märker typer eller enskilda element under **Egenskaper → Klassificering**. Ett elements egen kod går före dess typs, och koderna följer med till IFC och tillbaka.

### En del av elementen

**Del** anger vad aktiviteten tar av varje element: **hela elementen**, deras **stomme** (det bärande skiktet), deras **ytskikt** (alla skikt utom stommen), skikten av ett material, eller de som tillhör en materialkategori (Ytskikt, Isolering…). Så byggs en flerskiktsvägg i en Murverksaktivitet (dess stomme) och putsas i en Putsaktivitet (dess ytskikt). Ett element utan skikt är sin egen stomme och har inga ytskikt.

Ett tak byggs också i skikt: dess stomme (underlagstaket på ett platt tak, ett valv eller ett tak utan takstolar; takstolarna eller sparrarna på ett regelbyggt) är dess stomme, medan dess taktäckning (inklusive takkupornas tak) och läkt är dess ytskikt. En aktivitet **Takstomme** (stomme) och en aktivitet **Takbeläggning** (ytskikt) tar var sin del, en regel efter material hittar takplattan efter dess betong, och simuleringen samt en vy vid ett visst datum visar täckningen först när den är lagd. Generatorns mallar bygger ett tak i dessa två steg, vart och ett tidsatt efter sin egen dels area, och stuprören i ett eget steg (**Hängrännor och stuprör**); en stålhalls **Takbeklädnad** förblir ett enda steg.

### För hand

![Markeringens kort över 3D-vyn, en väggs två aktiviteter markerade i Gantt-schemat](shots/planning-element-tasks.webp)

Medan Gantt-schemat är öppet visar ett kort över modellvyn hur många element som är markerade och vilka aktiviteter de tillhör. Dra det i handtaget till en aktivitets rad: elementen hamnar i den aktiviteten. Håll nere <kbd>Shift</kbd> när du släpper för att ta bort dem ur den. **Lägg till i aktivitet…** (<kbd>T</kbd> <kbd>A</kbd>, även på fliken Konstruktion) väljer aktiviteten från en lista.

![Lägg till i aktivitet](shots/planning-assign.webp)

Det du lägger till eller tar bort för hand blir aktivitetens **undantag**: regeln förblir som den är. Egenskaper räknar dem, och × bredvid varje tar bort undantaget. Ett elements egna Egenskaper listar dess aktiviteter under **Arbetstidplan**, var och en med ett × för att ta bort den. Varje ändring är ett ångra-steg.

### Element utan aktivitet

Så snart en aktivitet innehåller element visar Gantt-schemats verktygsfält hur många element som saknar aktivitet, eller har skikt som ingen aktivitet tar; ett klick markerar dem, redo att dras till en aktivitet. **Konstruktion → Element utan aktivitet** gör samma sak, och med en PBS visar den hur många av varje produkt som återstår ("40.20 Dörrar 3, ingen kod 2"). **Hantera → Kontrollera** listar dem också, under *Element med en aktivitet*: en varning för varje, som anger dess produkt om den har en, där ett klick markerar det. Befintliga element som står kvar behöver ingen aktivitet.

### I IFC och MS Project

IFC-exporten skriver vad varje aktivitet bygger som en IfcRelAssignsToProduct (elementet med de aktiviteter som bygger det), och vad en rivnings-, borttagnings- eller demonteringsaktivitet verkar på som en IfcRelAssignsToProcess. Regeln, delen och undantagen följer med i `Lapin_Task`, så Lapin läser tillbaka regeln; en fil från ett annat program ger aktiviteter med de element filen tilldelar dem. MS Project XML bär dem i fältet Text1 med namnet *Lapin elements*, och en aktivitets produkter i Text2 med namnet *Lapin PBS*, för gruppering eller filtrering i MS Project. Arbetsboken har en **Element**- och en **Regel**-kolumn.

## 4D-simuleringen

![Huset på en dag i tidplanen: första våningens bjälklag pågår i sin form, väggarna ovanför ej påbörjade](shots/planning-simulation.webp)

**Konstruktion → Simulera** (även **Simulera** i Gantt-schemats verktygsfält) visar modellen så som tidplanen har den en viss dag. Gantt-schemat öppnas under vyn om det inte redan är öppet, med spelaren överst och dagen som ett band över diagrammet:

- det som är **ej påbörjat** döljs (eller visas som en blek skuggbild, enligt inställningarna);
- det som är **pågående** ritas i sin färg (bärnsten);
- det som är **byggt** ritas som det är;
- det som **rivs** är rött medan dess aktivitet pågår, sedan är det borta;
- **formar och ställningar** står uppställda, i sin färg (blå), bara mellan de dagar deras värdars aktiviteter ger dem: ett bjälklags form från gjutningens start till rivningen, en ställning från den första aktiviteten på dess väggar till den sista.

En flerskiktsvägg som byggs i en aktivitet och putsas i en annan växer fram i två steg: stommen först, putsen senare. Element som ingen aktivitet tar står kvar som de är. Ett kort över modellvyn anger dagen, vad varje färg betyder och hur många element som befinner sig i varje tillstånd.

### Spela upp den

![Spelaren överst i Gantt-schemat](shots/planning-simulation-bar.webp)

- **Spela upp** (▶) stegar igenom dagarna i vald hastighet (1 till 60 dagar per sekund) fram till slutet; **Paus** stoppar den.
- Pilarna på varje sida stegar bakåt eller framåt **en dag** eller **en vecka**.
- Dra i skjutreglaget, skriv ett datum eller klicka och dra på Gantt-schemats tidsskala: bandet över diagrammet och modellen följer med.
- Bredvid datumet: de aktiviteter som pågår den dagen.

Endast elementens färger och synlighet ändras från en dag till nästa: inget byggs om, så en stor modell spelas upp lika smidigt som en liten.

### Dess färger

![Simuleringens inställningar](shots/planning-simulation-settings.webp)

Kugghjulet öppnar simuleringens inställningar, sparade i projektet: färgerna för pågående, under rivning, formar och ställningar samt skuggbilder; om det som är **ej påbörjat** döljs eller visas **som skuggbilder**; om **element utan aktivitet** visas eller döljs; och om **skikt byggda separat** visas separat. **Standardfärger** återställer Lapins egna.

### Tillstånd vid datum i vyer och på ritningsblad

![En plans Tillstånd vid datum i dess egenskaper](shots/planning-view-date.webp)

En plan, sektion, elevation eller sparad 3D-vy har **Tillstånd vid datum** i sina egenskaper: vyn ritar då modellen så som tidplanen har den den dagen, i samma färger, och dess ritningsblad skriver ut den så (PDF:en visar det skärmen visar). När simuleringen körs följer **markörens datum** dess dag. En vy vid ett datum ritar tidplanens tillstånd, inte sin fas. Krysset × bredvid datumet återställer modellen till hur den är. En 3D-vy med ett datum visar den dagen även när simuleringen är avstängd.

### Etappbladet

![Etappblad: datumen från kapitlens slut](shots/planning-stages-dialog.webp)

**Konstruktion → Etappblad…** (även i spelaren) lägger modellen vid flera datum sida vid sida på ett nytt ritningsblad. Det ritas utifrån **3D-vyn, som den ser ut nu** (en bild vid varje datum) eller från en plan, sektion eller elevation, som motorn ritar vid varje datum. Datumen är **slutet av varje kapitel** (varje aktivitet överst i WBS), **slutet av varje månad** eller **valda** datum. Varje ruta märks med sitt datum och de pågående aktiviteterna.

![Ett etappblad](shots/planning-stages-sheet.webp)

### Gantt på ritningsblad

![Gantt på ett ritningsblad](shots/planning-gantt-sheet.webp)

**Konstruktion → Gantt på ritningsblad** lägger tidplanen på ett nytt ritningsblad: tabellen (rad, WBS och aktivitet, dagar, start, slut) och staplarna på en tidsskala, med kritiska aktiviteter i rött, sammanfattningar som klamrar, milstolpar som romber och länkarna. En tidplan som är högre än ritningsbladet fördelas över så många ritningsblad som behövs, med rubriken på varje. Det ritas som vektorer, liksom vyerna, och skrivs ut i PDF:en.

### Exportera video

![Exportera video](shots/planning-video.webp)

**Konstruktion → Exportera video…** (även i spelaren) spelar in 3D-vyn från dess nuvarande vinkel, från en dag till en annan, **en dag** eller **en vecka** per bildruta, med datum och pågående aktiviteter skrivna under den. Filen blir en WebM-video, eller MP4 där systemet bara erbjuder det (macOS-appen). En webbläsare som inte kan spela in video sparar i stället bildrutorna som PNG-filer i en ZIP.

## Framsteg

![Gantt-schemat med framsteg: %-kolumnen, den färdiga delen mörk i varje stapel, baslinjen under den och avvikelsen](shots/planning-progress.webp)

Allt eftersom arbetet fortskrider visar tidplanen hur långt det har kommit och flyttar det som återstår:

- **Statusdatumet**, i Gantt-schemats verktygsfält, är den dag framstegen rapporteras fram till. Återstående arbete börjar arbetsdagen efter det: en aktivitet som inte påbörjats kan inte starta tidigare, och en pågående aktivitet gör det som återstår av den från och med då. Diagrammet ritar det som en blå linje.
- En aktivitets **% färdig** skrivs in i dess kolumn eller i Egenskaper. Utan ett inskrivet värde kommer det från dess element markerade på plats: den färdiga mängden av aktivitetens mängd (i dess enhet, när generatorn gav den en), annars deras antal. En sammanfattnings värde kommer från dess aktiviteter, viktat efter deras varaktigheter.
- En aktivitets **faktiska start** och **faktiska slut** skrivs in i Egenskaper. Lämnas de tomma kommer de från markeringarna: den första dagen ett element markerades, och det sista elementets dag när alla är klara. En avslutad aktivitet står kvar på sina faktiska datum, utanför den kritiska linjen.
- En pågående aktivitet behåller sin faktiska start och utför den del av sin varaktighet som ännu inte är klar (avrundad uppåt) efter statusdatumet; efterföljande aktiviteter flyttar med den.

Staplarna visar den färdiga delen mörkare. Egenskaper anger var en procentsats kom ifrån och hur många arbetsdagar som återstår.

![En aktivitets framsteg i Egenskaper](shots/planning-progress-task.webp)

### Markera element på plats

**Konstruktion → Markera som klar** (MD) och **Markera som påbörjad** (MS) markerar de element som är markerade i 3D eller i en plan, på statusdatumet (dagens datum om inget finns), i varje aktivitet som innehåller dem; **Markera som ej påbörjad** tar bort markeringarna. Ett markerat elements egenskaper visar dess status på plats med samma tre knappar, och för var och en av dess aktiviteter den dag det blev klart eller påbörjades, med en knapp för att markera det klart enbart i den aktiviteten. En flerskiktsvägg i en murverksaktivitet och en putsaktivitet markeras i båda, eller i en av dem från dess rad.

![En väggs markeringar i dess egenskaper](shots/planning-element-marks.webp)

På byggarbetsplatsen, från en telefon: anslut till projektets delade session från webbläsaren (**Arkiv → Samarbeta → Dela session…** på datorn som har det öppet). En gäst som bara anslutit för att titta kan ändå markera element och ange en aktivitets framsteg: markering är den enda redigering som är öppen för alla gäster. Foton och rapporter på aktiviteter ingår i premiumutgåvan.

### Baslinjen

**Konstruktion → Spara baslinje** sparar varje aktivitets datum och varaktighet som de är nu; sparas den igen ersätts den (en baslinje: flera baslinjer och scenarier ingår i premiumutgåvan). Gantt-schemat ritar den då som en tunn grå stapel under varje aktivitets stapel (**Baslinje** i verktygsfältet döljer den), lägger till kolumnen **Avvikelse** (antalet arbetsdagar som slutet flyttats: positivt betyder försenat, raden markerad i rött) och anger i verktygsfältet hur många aktiviteter som är försenade och hur mycket slutet flyttats. Egenskaper ger baslinjens datum samt start- och slutavvikelserna. **Rensa baslinje** tar bort den.

### Försenad och före i simuleringen

![Simuleringen på statusdatumet: fönstren försenade mot baslinjen](shots/planning-progress-simulation.webp)

Med en baslinje jämför simuleringen: ett element som inte är byggt (eller inte påbörjat) en dag då baslinjen hade det så är **försenat** (karmosinrött), och ett som pågår eller är byggt innan baslinjen lät det börja är **före** (grönt). Fram till statusdatumet står elementen på sina faktiska dagar: ett som markerats som klart byggs den dag det markerades. **Jämfört med baslinjen**, i simuleringens inställningar, stänger av det; dess två färger ställs in där också. Vyer och ritningsblad vid ett datum visar samma sak.

### Framsteg i filerna

- **Exportera XLSX** lägger till kolumnerna **% färdig**, **Faktisk start**, **Faktiskt slut**, **Baslinjestart**, **Baslinjeslut**, **Slutavvikelse** och **GlobalId**. Fyll i dem på plats och läs tillbaka dem med **Konstruktion → Importera framsteg…**: raderna hittas via GlobalId, WBS eller ID, och ett *Statusdatum* skrivet ovanför tabellen ställer in statusdatumet. En CSV fungerar också.
- **MS Project XML** bär statusdatumet, varje aktivitets procentsats, faktiska start och slut, återstående varaktighet samt baslinjen (Baseline 0); elementens markeringar följer med elementen i *Lapin elements*.
- **IFC** skriver dem i varje aktivitets IfcTaskTime (statustid, faktisk start och slut, återstående tid, färdigställandegrad), och baslinjen som en andra IfcWorkSchedule av typen BASELINE; Lapins egna fält (inskriven procentsats, markeringarna) går in i `Lapin_Task`. Båda kommer tillbaka med samma datum.
- **Hantera → Versioner → Jämför** anger, vid sidan av elementen, vad som ändrats i tidplanen: slutet, arbetsdagarna, statusdatumet samt vilka aktiviteter som lagts till, tagits bort, flyttats (med hur många arbetsdagar), fått ändrad varaktighet eller fått ändrade framsteg.

## Resurser

![Resurserna och deras aktiviteter](shots/planning-resources.webp)

En resurs är ett **arbetslag** (arbetare), en **maskin** (en kran, en betongpump) eller en uppsättning **form**. Var och en har hur många enheter som finns tillgängliga per dag, sin enhet och vad en enhet kostar per dag.

1. Markera aktiviteterna i Gantt-schemat.
2. I **Resurser…** anger du enheterna och klickar sedan på **+ markerade aktiviteter** på resursens rad. En resurs som läggs på en sammanfattningsaktivitet går ut till varje aktivitet under den.
3. För form är **Kvar efter** det antal arbetsdagar en formsats stannar på plats efter sin aktivitet, tills den rivs.

**Form från platsarbeten** skapar en formresurs från de formar du lagt ut i Byggplats: en sats per form, hållen av den aktivitet som gjuter dess värd tills den rivs. Ange hur många satser du har och resursutjämna sedan.

Tabellen visar varje resurs toppbelastning och de dagar då det råder brist. En aktivitets resurser visas också i Egenskaper.

## Histogram och resursutjämning

![Ett arbetslag med större efterfrågan än tillgång: bristdagarna i rött](shots/planning-histogram.webp)

**Histogrammet** visar för varje resurs de enheter som efterfrågas varje dag. Gränsen är den streckade linjen, och dagar över den är röda.

**Resursutjämna** flyttar de aktiviteter som ännu inte påbörjats så att ingen resurs efterfrågas mer än den finns tillgänglig. Den går igenom aktiviteterna i ordning. Den aktivitet som kan börja först går först, därefter den med minst glapp. Varje aktivitet placeras på den första dag dess länkar tillåter där alla resurser den kräver är lediga, under alla dess dagar och under de dagar en formsats stannar efteråt. Aktiviteter som redan påbörjats, är klara eller måste börja ett visst datum ligger kvar där de är.

![Samma arbetslag efter resursutjämning](shots/planning-histogram-levelled.webp)

En aktivitet som flyttats behåller sin start som en utjämningsstart. Dess länkar kan fortfarande skjuta den framåt. **Rensa utjämning** sätter tillbaka aktiviteterna. Om en aktivitet kräver mer av en resurs än vad som finns totalt flyttas den inte: den placeras enbart efter sina länkar, och meddelandet namnger den. Resursutjämning är ett enda steg, så Ångra tar tillbaka den.

## Aktiviteternas kostnad

![Gantt-schemat med kolumnen Kostnad](shots/planning-cost.webp)

Med en kalkyl (**Konstruktion → Kalkyl…**) får Gantt-schemat en **Kostnad**-kolumn: varje aktivitets andel av kalkylen, från de rader som prissätter dess element (en sammanfattnings är dess aktiviteters). Verktygsfältet visar **budgeten** (kalkylens direkta kostnader) och kostnaden **hittills** (varje aktivitets kostnad multiplicerad med dess % färdig); Egenskaper visar en aktivitets kostnad och den färdiga delen. **Konstruktion → Kostnad över tid** ritar S-kurvan och månadstabellen (se [Kostnadskalkyl](cost.md)).

Tidplanen ger också kalkylen den tid varje element är på plats: från starten av den första aktivitet som tar med det till slutet av den sista. En post inställd på **× Varaktighet** (eller prissatt i en tidsenhet, *m × lună*, *buc/zi*, *oră*) multiplicerar sin mängd med den, i månader, arbetsdagar, kalenderdagar eller arbetstimmar enligt kalendern nedan, omräknat varje gång en aktivitet eller kalendern ändras. Ett element utan aktivitet behåller sin mängd och dess kalkylrad anger det (se [Poster prissatta efter tid på plats](cost.md#artiklar-prissatta-efter-tiden-pa-byggarbetsplatsen)).

## Kalendern

![Arbetskalendern](shots/planning-calendar.webp)

**Konstruktion → Kalender…** ställer in:

- veckans **arbetsdagar** (måndag till fredag som standard) och dagens **arbetstider** (8 från 08:00);
- **helgdagar**: Rumäniens lagstadgade helgdagar, beräknade för varje år (inklusive ortodox långfredag, påsk och pingst), eller inga. Listan under dem visar ett års helgdagar för kontroll;
- **vinteruppehållet** för våta arbeten, avstängt som standard: från 15 december till 1 mars om du inte anger andra dagar;
- **undantag**: lediga dagar för projektet (en stängd byggarbetsplats), eller arbetsdagar som annars inte skulle vara det (en lördag).

Varaktigheter och fördröjningar räknar arbetsdagar i denna kalender; det gör också kalkylens poster prissatta efter arbetsdagar eller arbetstimmar på plats.

## Utbyta tidplanen

- **Exportera MS Project…** skriver en MS Project XML-fil. MS Project, ProjectLibre och GanttProject öppnar den, och Primavera P6 importerar den. Den innehåller aktiviteterna med deras WBS, varaktigheter, datum, villkor och glapp, länkarna med deras typer och fördröjningar, samt kalendern med varje helgdag som ett undantag. **Importera MS Project…** läser in en sådan fil i stället för projektets tidplan. En tidplan skriven av Lapin och inläst igen behåller sina aktiviteters ID:n och datum.
- **Exportera IFC…** (även under **Arkiv → Exportera**) skriver in tidplanen i IFC-filen tillsammans med modellen: en IfcWorkSchedule, dess IfcTasks med deras tider, kopplingarna IfcRelSequence och IfcWorkCalendar. Att importera en IFC-fil som har en tidplan tar med den också.
- **Exportera XLSX** skriver en arbetsbok: Gantt-schemats tabell och kalenderns lediga dagar.

Lapins egna fält som andra program saknar plats för (en aktivitets villkor, om den är våt, om den är en insatsaktivitet och de aktiviteter den spänner över, vinteruppehållet) följer med i IFC som property sets `Lapin_Task` och `Lapin_Calendar`. MS Project har inga våta aktiviteter, så vinteruppehållet stannar i Lapin. Så sent som möjligt är MS Projects eget villkor (ALAP). MS Project har inga insatsaktiviteter: det får en sådan som en aktivitet över de dagar den spänner över som börjar tidigast vid dess start, markerad i det egna fältet Text2 (*Lapin effort*), så att Lapin läser tillbaka den som en insatsaktivitet. IFC har inte heller den typen av aktivitet, så Lapin skriver aldrig någon påhittad sådan.

## Vad som kommer härnäst

Kostnaden över tid finns i [Kostnadskalkyl](cost.md). Intjänat värde, månatlig avräkning av framsteg, flera baslinjer och scenarier, dagbok på byggplatsen samt Primavera P6 ingår i premiumutgåvan.
