---
title: Studio
order: 85
summary: Modellera fria solider, skissade på valfri yta eller plan, och tryck, dra, runda av, gröp ur, dela och upprepa dem sedan i 3D.
---

## Fliken Studio

Fliken **Studio** skapar solider som ingen annan flik bygger: en bänk, ett skärmtak, en ledstång, en fontän, en sockel på en fasad. Varje solid börjar från en skiss eller en grundkropp. Du förändrar den sedan i 3D steg för steg, och varje steg förblir redigerbart.

![Fliken Studio](shots/ribbon-studio.webp)

Dess verktyg står i sju grupper: **Skissa** (linjer, rektanglar, cirklar, **Bågar** ▾, förskjut, och därunder skissa på en yta eller ett plan, **Skissredigeringar** ▾, **Arbetsplan** ▾ och **På yta** ▾), **Begränsningar** (listorna **Geometriska** ▾ och **Mått** ▾), **Solider** (extrudera, svep, rotera, lofta, redigera skiss, **Tjock** ▾ och **Grundkroppar** ▾), **Delar** (placera och redigera delar), **Ändra** (tryck/dra, avrundning, fasning, skal, dela, **Matriser** ▾ och **Flytta, rotera, spegla** ▾), **BIM** (**Klassificera och konvertera**) samt **Booleska**. En knapp med ▾ öppnar sin lista; varje verktyg behåller sina bokstäver, och **Kommandon…** samt **Mina verktyg** hittar det precis som tidigare.

En Studio-solid har en IFC-klass, som vilket element som helst. Välj den i dess egenskaper: en stång/regel, en platta, en beklädnad, ett räcke, ett bjälklag, en dörr, ett fönster eller någon annan. Dess mängder och dess export följer den klassen.

## Var du skissar

Du skissar en solids kontur med **Rita**-verktygen, som slutna polylinjer, rektanglar och cirklar. Linjer och bågar som möts ände mot ände bildar också en sluten kontur. En sluten form inuti konturen blir ett hål.

Du kan skissa i fyra sorters vyer:

- **En plan** ritar på sin vånings nivå.
- **En sektion** ritar på sin snittlinje, upprätt.
- **En elevation** eller **ett referensplan**: se *Referensplan* nedan.

### Rita på en fasad, steg för steg

Lapin har inget globalt arbetsplan (UCS) som du ställer in och återställer efteråt. Varje skiss får sitt eget plan. När du lämnar skissen går verktygen tillbaka till våningens nivå, så det finns inget att återställa. Det finns tre sätt att rita en solid på en fasad:

1. **På själva elevationen.** Öppna elevationen från projektbläddraren och rita en sluten kontur med **Rita**-verktygen. Kör sedan **Studio → Extrudera**, klicka på konturen och skriv in djupet: ett positivt djup kommer mot dig, ett negativt går in i byggnaden. Elevationens plan ligger längst fram i modellen. För att flytta det, och dess solider, ändrar du **Skissplanets djup** i elevationens egenskaper.
2. **Ett tillfälligt arbetsplan på en yta, i 3D.** Detta är närmast en CAD-UCS.
   - Kör **Skissa på yta** (KF) och klicka på fasaden. Den tänds som arbetsplan.
   - Kör **Se rakt på planet** (KP) för att se den rakt framifrån.
   - Rita med **Linje**, **Rektangel** eller **Cirkel**, eller skriv in kommandona. Koordinaterna är planets egna: x går åt höger, y går uppåt längs ytan, så `@1500,0` går 1,5 m åt höger.
   - Kör **Slutför skiss** (<kbd>Enter</kbd>) och dra i tryck/dra-pilen, eller skriv in ett avstånd.
   - Tryck på <kbd>Esc</kbd> för att lämna skissen. Det är din återgång till ”Världen”. Se *Skissa i 3D* nedan.
3. **Ett referensplan som du behåller.** Under **Studio → Arbetsplan** ▾ väljer du **Plan från vy** (parallellt med elevationen, på det avstånd du anger), **Plan på yta** eller **Plan genom 3 punkter**. Planet öppnas i en egen vy, där du ritar och extruderar som på en elevation. I 3D använder du **Skissa på plan** med planet markerat. Planet ligger kvar under **Referensplan** i projektbläddraren. Det som ritas på det följer med när det flyttas. Se *Referensplan* nedan.

## Skapa en solid

- **Extrudera** (EXTRUDE) skjuter ut konturen rakt fram. Skriv S för båda riktningarna från skissen, T för en släppningsvinkel som lutar sidorna inåt, och Cut för att skära bort från de element du markerat i förväg. För att köra ut den ända till ett annat elements yta använder du **Upp till → en yta…** i dess egenskaper, eller **Extrudera upp till yta**. Djup, höjder och tjocklekar skrivs in i projektets enhet, precis som kommandoraden säger (`Depth (mm)`: `2000` är 2 m).
- **Svep** (SWEEP) drar en profil längs en bana. TWist vrider tvärsnittet längs vägen, SCale förstorar det och RIse lyfter det. En cirkel som stiger blir en spiral och går runt TUrns varv.
  - **Längs kanterna på ett annat element**: vid *Välj banan* skriver du **E** (**Edges**), klickar sedan på kanterna i 3D-vyn en efter en (på en yta, nära kanten: kommandoraden namnger varje kant och dess längd; **U** tar tillbaka den senaste) och trycker på <kbd>Enter</kbd>. Välj den slutna profilen, ritad där svepet börjar (på bjälklagets ändyta, med det automatiska arbetsplanet): den sveps från där den står. Svepet **följer** elementet: gör bjälklaget längre, flytta det, höj det eller gör väggen högre så löper nosen eller krönet längs kanten igen, i samma ångra-steg. Skriv **C** (**Copy**) innan du väljer profilen för att svepa längs en egen 3D-bana i stället, som ligger kvar där den är. **Släpp** (DISSOCIATE) gör om ett svep som följer till ett längs en egen 3D-bana där det befinner sig nu. Om elementet tas bort behåller svepet sin senaste bana och talar om det.

  ![En nos svept längs bjälklagets övre kant, klickad i 3D med SWEEP → Kanter](shots/studio-sweep-edges.webp)

  ![Bjälklaget förlängt till 8 m: nosen löper längs hela kanten igen](shots/studio-sweep-edges-follow.webp)

- **Lofta** (LOFT) förenar profiler ritade i olika vyer. Skriv S för att göra den mjuk genom dem: genom tre eller fler profiler blir den en enda B-spline-yta som går exakt genom varje profil, med bågar bevarade som bågar, vilket en IFC- eller STEP-export kan skriva ut som den är ([Exakta ytor](import-export.md#ifc-and-fragments)). En linje markerad med rollen *styrkurva* (rail) böjer den som en ledlinje.
- **Rotera** (REVOLVE) vrider en profil runt en axellinje.
- **Samma kommandon i Deleditorn.** Extrudera, Rotera, Svep och Lofta frågar efter samma saker i Deleditorn, och det de skapar blir en kropp i delen, inte en solid i modellen: rita profilen på delens skiss och kör kommandot ([Deleditorn](studio-parts.md#the-parts-editor)). De booleska operationerna fungerar på dess kroppar också.
- **Grundkroppar** placerar ett rätblock, en cylinder, en sfär, en kon, en torus, en kil eller en pyramid med ett klick. Ändra deras mått och läge i egenskaperna.

![En ledstång svept längs en cirkel som stiger 3 m på två varv](shots/studio-helix.webp)

Varje solid förblir kopplad till sin skiss. Ändra formen så följer soliden med, med samma GlobalId. Markera en solid för att ändra dess IFC-klass, fördefinierade typ och typ i egenskapspanelen. **Redigera skiss** öppnar vyn som skissen ligger på.

En nyss skapad solid är markerad, så den tänds med skissens grepp. I en plan, en sektion eller en elevation, där vyn skär en solid, fylls snittet vitt: skissens linjer blir en form som du ser är massiv. Ett material med egen fyllning eller skraffering ritar den i det i stället.

**Material.** Välj en solids material under **Material** i egenskapspanelen från projektets material, eller skapa ett nytt med **Nytt material…**; med flera solider markerade går det till alla. Materialet färgsätter soliden i 3D, ger dess snitt materialets skraffering och fyllning, och styr mängdavtagningen, kalkylen och skärordningen per material; IFC-exporten kopplar det till elementet. En solidtyp har också ett **Material**: de solider av den typen som saknar eget tar det, och följer det när det ändras. En solids eget material går alltid före typens; välj **inget** för att återgå till typens. På en utplacerad del används dess eget **Material** för alla dess kroppar; deltypens **Material** används för de kroppar som saknar material i delens definition.

## Ring, låda och väggband

Dessa tre verktyg ger en ritad form en tjocklek i sitt eget plan och sedan en höjd ut från det planet:

- **Ring** (<kbd>RING</kbd>) tar en cirkel, en båge eller en sluten kontur och skapar en ring eller ett rör. Dess tjocklek ligger **invändigt**, **utvändigt** eller **centrerat** på formen.
- **Låda** (<kbd>BOX</kbd>) tar en rektangel, en sluten polylinje eller en cirkel och bygger väggarna runt den. En **botten** och ett **tak** är valfria, med var sin tjocklek.
- **Väggband** (<kbd>TWALL</kbd>) tar en linje, en polylinje eller en båge och skapar ett väggband. Dess tjocklek ligger åt **vänster**, åt **höger** eller **centrerat**, sett när du går längs linjen så som du ritade den. Dess hörn geras.

Starta verktyget och klicka på formen. Kommandoraden erbjuder alternativen som bokstäver: <kbd>I</kbd>, <kbd>O</kbd> och <kbd>C</kbd> (eller <kbd>L</kbd>, <kbd>R</kbd> och <kbd>C</kbd>) för var tjockleken ligger, och för en låda <kbd>B</kbd> och <kbd>T</kbd> för att slå på eller av botten och tak. Skriv sedan in tjockleken och höjden i meter, eller tryck på <kbd>Enter</kbd> för att behålla det visade värdet.

**På en plan** skapar verktygen som standard verkliga väggar av den väggtyp som valts under **Arkitektur**. En sluten form blir en slinga väggar förenade i hörnen, en polylinje en kedja väggar, och en båge eller cirkel svängda väggar. Var tjockleken ligger avgör var väggarna står: väggtypens hela tjocklek hamnar på den sida du valde. En lådas botten och tak blir bjälklag. Skriv <kbd>S</kbd> innan du klickar på formen för att skapa en Studio-solid i stället.

**På en sektion, en elevation eller ett referensplan** skapar verktygen en Studio-solid med IFC-klassen IfcWall; en lådas botten och tak blir separata plattor (IfcSlab). Höjden går längs planets normal, mot dig; en negativ höjd går bort från dig, som med **Extrudera**. För att ge en sådan vägg en typ markerar du den och väljer eller skapar en under **Typ** i egenskapspanelen.

![En ring av verkliga svängda väggar runt en cirkel, en låda med botten och tak och ett väggband på bottenvåningens plan](shots/studio-thick-plan.webp)

Allt förblir parametriskt. Markera soliden och ändra **Tjocklek**, **Höjd** och **Tjockleken ligger** i egenskapspanelen. För en låda kryssar du i **Botten** eller **Tak** och anger deras tjocklek: Lapin lägger till eller tar bort plattorna. En låda med botten eller tak grupperas med dem i en sammansättning (IfcElementAssembly). Dra i formens grepp, eller redigera den i sin vy, så byggs soliden om.

![En lådas egenskaper: tjocklek, höjd, botten och tak](shots/studio-box-properties.webp)

## Referensplan

Ett referensplan är ett plan var som helst i modellen med en egen vy. Du ritar på det med Rita, som på en sektion, och Studio skapar solider på det. Skapa ett från fliken **Studio**:

- **Plan från vy** (<kbd>REFPLANE</kbd>) ligger parallellt med planen, sektionen, elevationen eller planet framför dig. Skriv in hur långt framför det ligger mot dig (ett negativt värde går bortåt).
- **Plan på yta**: klicka i 3D-vyn på en yta på valfritt element. Planet lägger sig på ytan, riktat ut från den.
- **Plan genom 3 punkter**: klicka i 3D-vyn på tre punkter på modellen. Planet går genom dem.

Det nya planet öppnas genast. Det listas under **Referensplan** i projektbläddraren. Dess ritning är en sektion på planet som tittar mot den sida planet vetter åt.

I 3D-vyn ritas varje referensplan som en halvgenomskinlig skiva med sitt namn, lika stor som modellen är på det (eller dess **Ritad bredd (3D)** och **Ritad höjd (3D)**, minst 2 × 2 m), och tänds under markören. Klicka på den för att markera planet, dubbelklicka för att öppna dess vy. Med planet markerat drar du i pilen i mitten för att flytta det längs dess normal: förskjutningen visas bredvid pilen, och allt som ritats på planet följer med. **Vy → Referensplan** döljer och visar skivorna; de följer aldrig med i exporter, renderingar eller bilder. I planer, sektioner och elevationer ritas ett plan som skär vyn som en streckad linje med sitt namn tvärs över hela vyn: klicka på linjen för att markera planet, dubbelklicka för att öppna det. Ett plan parallellt med vyn ritas inte där (det skär ingenting av den). Dessa linjer är bara för skärmen: ritblad skriver aldrig ut dem.

![Ett referensplan på söderfasaden, med en ring ritad på det](shots/studio-plane.webp)

Markera planet i bläddraren för att flytta det. **Origo x**, **y** och **z** placerar det. **Vetter mot** är planriktningen det vetter åt, **Lutning** hur mycket det lutar bakåt (90° ligger plant, riktat uppåt) och **Vridning** vrider ritningen runt dess normal. **Flytta längs dess normal…** och **Vrid runt lodlinjen…** gör samma sak i ett steg. Det som ritats på planet, och varje solid som gjorts från det, flyttas med det.

![Ett referensplans egenskaper](shots/studio-plane-properties.webp)

Sektioner och elevationer är också plan. En solid skissad på en sektion står på dess snittlinje och följer linjen när du flyttar den. På en utbredd sektion står den på den del den är ritad på. En elevation får ett eget plan första gången du gör en solid på den: längst fram i modellen, med sitt x så som den ritas nu. Ändra dess **Skissplanets djup** i elevationens egenskaper för att flytta planet, och dess solider, längs vyn.

![Huset med sina Studio-solider i 3D](shots/studio-3d.webp)

I IFC är en ring, en lådas väggar och ett väggband IfcWall-element, en lådas botten och tak IfcSlab-element, och en låda med dem en IfcElementAssembly med IfcRelAggregates; deras typer skrivs som IfcWallType och IfcSlabType. Varje 3D-export (IFC, Fragments, glTF, USD, COLLADA) skriver en Studio-solid där den står i modellen, oavsett vilket plan den skissades på, med dess hål; en sammansättning blir en gruppnod över sina delar. Att öppna Lapins egen IFC igen tar tillbaka soliderna som referenser, på plats, under sin klass, typ och sammansättning, men inte längre redigerbara (deras skisser finns inte i filen). Historiken för varje solid sparas i Lapins egen egenskapsuppsättning, Lapin_Intent. Studio-solider tar bara enkla typer, utan skikt: det är den fria modelleringen de är till för; väggar med skikt är Lapins egna väggar.

## Ändra en solid i 3D

Dessa verktyg arbetar på ytorna och kanterna på kroppen så som den är uppbyggd nu. Ytan under musen tänds.

**Tryck/dra**, **Dela**, **Skär av** och **Flytta 3D** styrs direkt på själva modellen. Klicka på en yta så står en pil på den: musen flyttar ytan längs pilen, och det som steget kommer att skapa ritas ut medan du drar. Tryck/dra ritar det som läggs till i grönt och det som tas bort i rött; en delning eller avskärning ritar sitt plan i gult. Avståndet visas bredvid pilen. Skriv in ett värde för att sätta det exakt, som 500 eller -250. Klicka eller tryck på <kbd>Enter</kbd> för att verkställa det, eller tryck på <kbd>Esc</kbd> för att släppa det; verktyget förblir aktivt för nästa yta. <kbd>Enter</kbd> utan att något flyttats eller skrivits upprepar det senaste avståndet. En dragning går centimetervis, eller i steg om 10 cm med <kbd>Shift</kbd>. Över ett hörn, mitten av en kant eller en skärning i modellen (till exempel bottenhörnet på en pelare) tas avståndet till den punkten längs pilen, med en streckad linje som visar varifrån; <kbd>Shift</kbd> släpper den. Höger och mittersta musknappen vrider och flyttar fortfarande vyn. Övriga verktyg frågar efter sitt värde i en liten ruta bredvid markören.

- **Tryck/dra** (PU) flyttar en yta utåt, eller inåt när avståndet är negativt. På en extrudering ändrar dess ände djupet och dess sida flyttar skissens kant under den. På en vägg eller något annat element lägger dragning utåt till en solid i ytans material, och tryckning inåt skär in i elementet. En form ritad på en yta som når utanför den (en rektangel från en pelares topp över till nästa) skärs inte in i ytan när den trycks inåt: den blir en egen solid som går neråt, en balk mellan pelarna.
- **En ny solid med Ctrl.** Håll <kbd>Ctrl</kbd> (<kbd>⌘</kbd> på Mac) när du klickar eller trycker på <kbd>Enter</kbd> för att verkställa **Tryck/dra**, eller slå på **Ny solid** i dess fält: ytan blir en egen ny solid, och elementet den kom från förblir exakt som det var. Den nya soliden ritas i blått medan du drar. Den går åt det håll du drar, ut från ytan eller in i elementet (då överlappar den och skär ingenting). Den tar ytans material och skrivs till IFC som sin källas klass (en förlängning av ett bjälklag blir ett bjälklag), och den följer inte elementet när det flyttas: det är ett separat objekt, som när du förlänger ett befintligt bjälklag med ett nytt.
- **Extrudera ny solid (DME)** (DME, under **Ändra**) gör samma sak som ett eget kommando, som BricsCADs Direct Modeling Extrude: klicka på en yta, dra eller skriv in avståndet, klicka eller tryck på <kbd>Enter</kbd>. Där utgåvan har faser erbjuder fältet **Fas**: välj den fas den nya soliden skapas i (*Nybyggnad* bredvid ett *Befintligt* bjälklag, exempelvis); valet behålls till nästa gång. Dess avstånd, klass och fas finns sedan i dess egenskaper, som för vilket element som helst.
- **Slutna konturer på nivån.** Linjer, rektanglar, cirklar och bågar ritade på nivån (Studios **Rektangel** i tomt utrymme, eller ritverktygen i 3D) bildar slutna områden där de möts: en rektangel är ett område, en linje dragen tvärs över den delar den i två, och en sluten slinga inuti ett område är dess hål (och ett eget område). Med **Tryck/dra** eller **Extrudera ny solid (DME)** klickar du inne i ett område där ingen yta finns under markören: pilen ställer sig på enbart det området, och det blir en egen ny solid. Ingenting ändras, eftersom ett område inte är en solid ännu: linjerna ligger kvar som du ritade dem. Linjer som stannar kort om de andra sluter ingenting.
- **Avrunda kant** (FE) rundar av kanten närmast ditt klick, och **Fasa kant** (CE) fasar den. Välj *hela varvet runt ytan* för att göra alla kanter på ytan samtidigt.
- **Skal** gröper ur de markerade soliderna med så tjocka väggar som du anger. Det kan förbli slutet eller lämnas öppet i sin ände, vid sin skiss eller i båda.
- **Dela** skär en solid i två längs ett plan parallellt med den yta du väljer, så långt in i ytan som du drar eller anger. Båda delarna behåller skissen. **Skär av** behåller endast ena sidan: välj **Behåll bakom** eller **Behåll framför** i fältet längst ner i vyn.
- **Matris** upprepar soliden i en rad, eller i ett rutnät när **Rader** är fler än ett (kopiorna är då dess kolumner, radsteget går från en rad till nästa), och **Polär matris** upprepar den runt en lodlinje. Med något annat markerat (en referens, en grupp, en vägg) skapar de kopior av det i stället, precis som **Ändra → Matris** gör: **I en rad**, ett steg längs x, y och z, eller **Runt en mittpunkt**, den vinkel kopiorna fyller (360° fördelar ett helt varv).
- **Rotera 3D** vrider soliden runt en kant du väljer. **Spegla 3D** speglar den i en ytas plan. **Flytta 3D** sätter pilar längs x, y och z på markeringen (solider, referenser, grupper eller valfritt element): dra i en, eller skriv in ett avstånd för den axel som visas bredvid värdet (<kbd>Tab</kbd> går till nästa axel).

![Tryck/dra: ovansidan uppdragen, det som läggs till ritat i grönt och avståndet bredvid pilen](shots/studio-push-pull.webp)

![Ctrl + Tryck/dra: en ny solid uppdragen från blockets ovansida, ritad i blått, blocket oförändrat](shots/direct-new-solid.webp)

![Extrudera ny solid (DME): blockets östra sida extruderad till en ny solid, dess fas vald i fältet](shots/direct-dme.webp)

![Tryck/dra inne i ett område på nivån: en rektangel delad av en linje, den större delen uppdragen till en ny solid](shots/direct-region.webp)

**Ytor, kanter och avgränsningar som markering.** **Markera ytor och kanter** (under **Ändra**) öppnar markeringsfiltret, ett fält över 3D-vyn med tre lägen som vart och ett kan slås på eller av för sig: **Ytor**, **Kanter** och **Avgränsningar**. Med ett läge på och inget verktyg igång tänds det som läget väljer under musen i stället för hela objektet: en kant inom några pixlar från markören, annars ytan (eller dess delområde där linjer delar den), annars ett slutet område av de konturer som ritats på nivån. Ett klick markerar det, och en bricka namnger det med vad du kan göra: **Tryck/dra** och **Extrudera ny solid (DME)** på en yta eller ett område (pilen ställer sig på den direkt), **Avrunda kant** och **Fasa kant** på en Studio-solids kant. <kbd>Esc</kbd> släpper det. Slå av lägena eller stäng fältet så markerar ett klick hela objekt igen. **Ctrl väljer ytor och kanter** i fältet gör att <kbd>Ctrl</kbd> (<kbd>⌘</kbd> på Mac) gör detta tillfälligt: med lägena av, håll ner tangenten över modellen för att tända ytan eller kanten under markören och klicka för att välja den; släpp, så är det objektet som tänds igen. Funktionen är av tills du slår på den, eftersom <kbd>Ctrl</kbd>-klick annars lägger till i eller tar bort från markeringen. Fältet och dess val sparas på den här datorn.

![Markeringsfiltret över 3D-vyn: Ytor på, blockets ovansida markerad, dess bricka erbjuder Tryck/dra och DME](shots/direct-select-faces.webp)

![Kanten avrundad: rundningen följer blocket när dess djup ändras](shots/studio-fillet.webp)

## Rita på en yta

I 3D-vyn kan du rita direkt på en yta och trycka eller dra i det du ritat. **Studio → Arbetsplan → På yta** ▾ innehåller **Rektangel på yta** (FRE), **Cirkel på yta** (FCI) och **Polygon på yta** (FPL).

1. Klicka på en yta på valfritt element: en Studio-solid, en vägg, ett bjälklag eller en pelare. Klicket blir den första punkten: en rektangels hörn, en cirkels medelpunkt eller en polygons första hörn. Ytan får en kontur medan du ritar.
2. Flytta musen. Formen följer den på ytan med sitt mått bredvid. Punkter snäpper till ytans hörn, kanternas mittpunkter och ytans mitt; annars går de centimetervis, eller i steg om 10 cm med <kbd>Shift</kbd>. Klicka på motsatt hörn eller på en punkt på cirkeln. Du kan också skriva in måttet: en rektangels bredd och höjd som `1200, 600`, eller en cirkels radie. En polygon tar ett klick i varje hörn eller en inskriven längd längs musens riktning. Klicka på första hörnet eller tryck på <kbd>Enter</kbd> för att sluta den; <kbd>Backspace</kbd> tar tillbaka det senaste hörnet.
3. Så snart formen är sluten ställer sig en pil på den, som med **Tryck/dra**. Dra ut den så blir den en solid som står på ytan i ytans material. Tryck in den så blir den en ursparing i elementet: en nisch, en ficka eller ett hål när den går rakt igenom. En form som når utanför ytan och trycks inåt blir en egen solid som går åt det hållet. Klicka eller tryck på <kbd>Enter</kbd> för att verkställa. <kbd>Esc</kbd>, eller avståndet 0, lämnar formen kvar på ytan som en skiss att extrudera senare.

Formen är en skiss på ett referensplan som ligger på ytan. Planet namnges efter elementet och ytan, som *Extrude 1, north face*, och former ritade på samma yta delar det. 3D-vyn ritar inte dessa plan eftersom ytan redan visar var de ligger. Öppna ett från projektbläddraren för att ändra skissen i 2D; soliden eller ursparingen följer med. **Tryck/dra** på solidens ände ändrar dess djup. **Tryck/dra** på en fickas botten gör ursparingen djupare eller grundare i stället för att lägga till på elementet.

![En rektangel ritad på sidan av ett block, med sitt mått bredvid markören](shots/studio-on-face.webp)

## Skissa i 3D

Grupperna **Rita** och **Arbetsplan** på fliken **Studio** ritar linjer och former direkt i 3D-vyn, på två sätt som lagrar samma sak: en skiss på ytans referensplan, enligt ovan.

Knapparna är kommandona på fliken Rita: **Linje**, **Rektangel**, **Cirkel**, **Förskjut** och **Polylinje** startar samma LINE, RECTANGLE, CIRCLE, OFFSET och PLINE som du skriver in i vyn framför dig, och svarar på Rhinos namn också ([Kommandon och kommandoradens ord](commands.md)). **Direktinmatning** (bredvid dem) är växeln mellan de två sätten att rita dem i 3D: på, vilket den är i 3D-vyn tills du slår av den, ritar Linje, Rektangel, Cirkel och Förskjut på det direkta SketchUp-sättet nedan, vare sig du trycker på knappen, skriver ordet eller trycker KL; av är de CAD-kommandona på arbetsplanet ([Direktinmatning](commands.md#direct-input)).

**Direkt på ytan, som i SketchUp.** Med Direktinmatning på och ingen skiss öppen ritar **Linje** (KL), **Rektangel** (KR) och **Cirkel** (KC) på en plan yta under markören (ovansidan av ett bjälklag eller ett block), som tänds när du för muspekaren över den; i tomt utrymme, eller över sidan på en vägg eller pelare, ritar du på den aktiva våningens nivå, så att en layout på golvet aldrig råkar vända upp längs sidan på en pelare av sig själv. För att rita på en sida eller ett lutande tak för du muspekaren över ytan och trycker på <kbd>↓</kbd> eller <kbd>Shift</kbd> före första klicket: den ytans plan låses och tänds, oavsett dess lutning. <kbd>↑</kbd> låser nivån i stället; samma tangent igen släpper låsningen. Det första klicket låser planet.

- Markören härleder vad den befinner sig på och skriver det bredvid: **Ändpunkt**, **Mittpunkt**, **På kant**, **Skärning**, **På yta**. Från den senaste punkten följer den modellens axlar som ligger i ytan, ritade i sina färger (röd x, grön y, blå z), och löper **Parallell med kant** eller **Vinkelrät mot kant** i magenta.
- Rutnätets axlar, hjälplinjerna och kanterna på övriga kroppar som ligger i planet snäpps det till från första punkten, och likaså där de korsar varandra eller ytans kanter (**Skärning**): en rektangel startar i ett axelkors, eller där en hjälplinje möter kanten på ett block.
- Efter första punkten låser <kbd>→</kbd> eller <kbd>X</kbd> röd, <kbd>←</kbd> eller <kbd>Y</kbd> grön, <kbd>↑</kbd> eller <kbd>Z</kbd> blå (SketchUps pilar och Blenders bokstäver, båda behållna; en bokstav bara medan inget är inskrivet, så `5x` förblir ett värde), och <kbd>↓</kbd> riktningen för den kant som senast härleddes; samma tangent släpper låsningen. Håll <kbd>Shift</kbd> för att behålla den riktning som härleds just nu. **Flytta** och **Kopiera** i 3D tar samma bokstäver.
- Med **Linje** gör <kbd>Ctrl</kbd>+klick på en kant (före första punkten) hela kanten till en linje; <kbd>Ctrl</kbd>+klick på en yta gör dess avgränsning till en sluten polylinje på den, sparad som en skiss att trycka, dra eller rita över. Lås en väggs sida först med <kbd>Shift</kbd> eller <kbd>↓</kbd> för att ta dess kanter.
- Skriv in ett värde när som helst, utan att klicka i någon ruta, och tryck på <kbd>Enter</kbd>: `1200` är nästa segments längd längs den riktning musen pekar (`1000<30` i 30°), `1200,600` en rektangels bredd och höjd, `300` eller `r300` en cirkels radie.
- En linje fortsätter punkt för punkt. Tillbaka på sin första punkt sluts slingan och tryck/dra-pilen ställer sig på den genast; <kbd>Esc</kbd> behåller den som en skiss. <kbd>Enter</kbd> eller <kbd>Esc</kbd> före det lämnar linjen öppen, som en skiss på ytan. <kbd>Backspace</kbd> tar tillbaka den senaste punkten. Verktyget förblir igång för nästa form; <kbd>Esc</kbd> utan något ritat avslutar det.

![En linje ritad på sidan av ett block, med den röda axeln härledd från den senaste punkten](shots/studio-sketch-3d.webp)

**På ett arbetsplan, som i CAD.** **Skissa på yta** (KF) och ett klick på en yta gör den ytan till det aktiva arbetsplanet: den tänds, och skissfältet säger *Skissar på* ytan: samma fält som för varje skiss i Lapin (ett golvs Redigera skiss, en dels skiss), med Ritas verktyg (Linje, Polylinje, Rektangel, Cirkel, Båge, Ellips, Förskjut, Trimma, Förläng, Avrunda, Fasa, Radera), **Slutför skiss**, **Avbryt** (det du ritat sedan skissen började försvinner i ett ångra-steg), **Se rakt på planet** och **Öppna i 2D** (planets egen vy, samma skiss). **Skissa på plan** gör samma sak med det referensplan du markerat. Medan det är aktivt startar **Linje**, **Rektangel** och **Cirkel** kommandoradens egna LINE, RECTANGLE och CIRCLE på det (en öppen skiss behåller dem som CAD-kommandona oavsett vad Direktinmatning står på, så att dess begränsningar sparas), och varje Rita-kommando du skriver fungerar på det i planets egna koordinater, med objektsnäpp, orto och spårning som i en plan, inklusive ytans kanter. **Slutför skiss** (KE, eller <kbd>Enter</kbd> när inget kommando körs) fogar samman de ritade linjerna och sätter tryck/dra-pilen på den senast ritade slutna formen; <kbd>Esc</kbd> släpper markeringen och lämnar sedan skissen, medan det du ritat ligger kvar. **Se rakt på planet** (KP) vrider vyn vinkelrätt mot planet. På en yta går planets x från vänster till höger så som du ser ytan utifrån, vågrätt, och dess y går uppåt längs ytan (på en ovansida är x österut och y norrut), så `@1500,0` går åt höger och de inskrivna måtten läses likadant på båda sätten.

De två bågarna gör var sin sak, skiss eller ej: **2-punktsbåge** (KA) är SketchUps (nedan), **3-punktsbåge** kör kommandoradens ARC genom tre punkter, på arbetsplanet när ett är aktivt, annars på våningens nivå.

![Skissa på yta: ovansidan av ett block tänd som arbetsplan, en rektangel ritad på det via kommandoraden](shots/studio-sketch-plane.webp)

**Linjer delar ytor.** En linje dragen tvärs över en yta, från kant till kant (eller en sluten slinga av linjer och bågar inuti den), delar upp den i områden. Ytan tänds område för område under markören, och **Tryck/dra** på ett område trycker eller drar enbart det området: en egen solid på ytan, eller en ursparing i den. Linjer som stannar kort om en kant delar ingenting. En sluten slinga ritad inuti en yta (eller ett område) blir ett hål i den, som i SketchUp: **Tryck/dra** på ytan runt den lämnar slingan utanför, och slingan trycks eller dras för sig. En låda ritad på nivån med **Rektangel** och uppdragen behåller sin kontur som sin skiss på planen: 3D-vyn ritar den inte, så en låda som flyttas uppåt lämnar inget kvar på nivån, och att ta bort lådan tar även bort dess kontur (om inte en annan solid har gjorts från den). Konturen av ett område som tryckts eller dragits sparas som solidens skiss på ytans plan, där du redigerar den (från det planets vy eller projektbläddraren); 3D-vyn ritar den inte, så inget hänger kvar över en del som tryckts bort. Linjerna du ritade ligger kvar ritade.

- **2-punktsbåge** (KA) ritar på ytan under markören på SketchUps sätt: klicka på startpunkten, slutpunkten och sedan hur långt den buktar ut (eller skriv kordans längd, sedan bukthöjden).
- **Förskjut** (KO) klickar på en yta, eller ett delområde av den, och ritar dess kontur på nytt inåt eller utåt genom markören, eller med det avstånd du anger; den slutna formen får tryck/dra-pilen genast.
- Med en skiss öppen kör **Förskjut**, **Trimma**, **Förläng** och **Avrunda** kommandoradens egna OFFSET, TRIM, EXTEND och FILLET på arbetsplanet.
- En form ritad på ett referensplan, markerad i 3D-vyn, visar sina punkter där. Dra i en: den flyttas på planet med samma snäpp som skissverktygen, och soliden som gjorts från skissen följer med.
- Båda sätten snäpper också till kanterna på andra element som ligger i planet, som sidan på ett intilliggande block i liv med ytan.

![En linje tvärs över sidan på ett block delar upp den: området under dras ut för sig](shots/studio-sketch-region.webp)

**Måttband, hjälplinjer och Följ mig.**

- **Måttband** (KM) mäter och lämnar hjälplinjer, som SketchUps. Klicka på en kant, flytta bort från den och klicka: en hjälplinje löper parallellt med kanten genom den punkten, eller på det avstånd du anger. Klicka på en punkt i stället så visar det andra klicket avståndet och lämnar en hjälppunkt där. Hjälplinjer är streckade, båda sätten att skissa snäpper till dem (och till var de korsar ytan), och likaså gör **Flytta**, **Kopiera** och verktygen som placerar punkter i 3D (**På hjälplinje**, samt **Skärning** där en hjälplinje korsar en kant, en rutnätsaxel eller en annan hjälplinje); de sparas med projektet och exporteras eller skrivs aldrig ut. För att mäta på en väggs sida för du muspekaren över den och trycker på <kbd>Shift</kbd> (eller <kbd>↓</kbd>) före första klicket: måttbandets plan låses då till den. **Radera hjälplinjer** tar bort dem alla.
- **Följ mig** (FM) sveper en profil längs en bana, för det som saknar eget verktyg: en plåtbeslagning på tak, en spiralhandledare, ett böjt stuprör, en kanal. Dess fält väljer **Profil**: **En vald yta** (klicka på ytan, eller ett område av den delat av linjer: den sveps där den står), **En vald sluten skiss** (en ritad sluten kontur i valfri vy), eller **Från profilbiblioteket** (en profil från **Hantera → Profiler…**, eller en stålprofil inskriven med sitt namn, *IPE 200*, *HEA 160*; den placeras vinkelrätt mot banan vid dess start, upprätt, vriden med **Vridning (°)**). Och **Bana**: **En vald linje, spline, 3D-bana eller yta** (en ritad linje, polylinje, båge, cirkel eller spline, en 3D-bana, eller en annan yta vars kanter den följer runt, såsom en ovansida för en gesims), **Modellens kanter** (klicka på kanterna en efter en, igen för att välja bort en, sedan <kbd>Enter</kbd>: de fogas ände mot ände till en 3D-bana i valfri ordning), eller **Ritad i 3D** (3D-polylinjen nedan). Hörn geras. **Håll profilen upprätt** håller tvärsnittets uppåt mot världens uppåt hela vägen, så att en bana som svänger och stiger aldrig vrider den; **Dölj banan** lämnar banan utanför planer och 3D, och visar den bara medan soliden är markerad. Båda finns i solidens egenskaper efteråt. Resultatet är en enda Studio-solid som följer sin profil och sin bana: redigera endera så byggs den om.
- **3D-polylinje** (K3) ritar en linje eller polylinje i rymden, ett klick per punkt, med samma snäpp som **Flytta** (ändar, mittpunkter, kanter, ytor, axlarna från senaste punkten); <kbd>→</kbd> <kbd>←</kbd> <kbd>↑</kbd> eller <kbd>X</kbd> <kbd>Y</kbd> <kbd>Z</kbd> låser en axel, en inskriven längd går längs pekarens riktning (eller `dx,dy,dz`), <kbd>Ctrl</kbd>+klick på en kant lägger till hela kanten, **Mjuk kurva** gör den till en mjuk kurva genom punkterna, och ett klick tillbaka på första punkten sluter den. <kbd>Enter</kbd> eller <kbd>Esc</kbd> avslutar den. Det blir en *3D-bana*: ritad i 3D, med sin skugga streckad i plan, exporterad till IFC som en anteckningskurva, och det som Följ mig sveper längs.

![En IPE-profil svept med Följ mig längs en 3D-bana som svänger och stiger, hållen upprätt, med den dolda banan visad medan den är markerad; fältet Följ mig](shots/studio-follow-path.webp)
- **SketchUp-kortkommandon** slår på SketchUps enbokstavstangenter i 3D-vyn för den här datorn: <kbd>L</kbd> linje, <kbd>R</kbd> rektangel, <kbd>C</kbd> cirkel, <kbd>A</kbd> båge, <kbd>P</kbd> tryck/dra, <kbd>F</kbd> förskjut, <kbd>T</kbd> måttband, <kbd>M</kbd> flytta, <kbd>E</kbd> radera, <kbd>Space</kbd> markera. De är av som standard eftersom de annars skulle ta platsen för Lapins tvåbokstavskortkommandon som börjar med de bokstäverna i 3D-vyn; tvåbokstavskortkommandona och kommandoraden fungerar som tidigare överallt annars.

![En hjälplinje på inskrivet avstånd från blockets kant, och en gesims svept runt ovansidan med Följ mig](shots/studio-sketch-follow.webp)

## Stegen

Egenskaperna för en Studio-solid listar dess steg i ordning. Varje steg kan slås av, flyttas tidigare eller senare, ändras eller tas bort. Ändra skissen, så görs varje steg om på den nya kroppen. Ett steg som inte längre hittar sin yta eller kant anger det under **Problem**.

![En cylinder urgröpt till ett rör och upprepad tre gånger: dess två steg i egenskaperna](shots/studio-steps.webp)

En polylinjes egenskaper listar dess sidor. Skriv in en sidas längd så flyttas dess ände längs den. Sidorna efter den följer med, ända till nästa sida som går åt samma håll, så en rektangel förblir en rektangel. En solid ritad på den följer också med.

## SubD-solider

En **SubD-solid** är en mjuk, friformad kropp formad utifrån ett grovt **kontrollnät** (cage) av punkter, kanter och ytor (Catmull–Clark-subdivision). Dra i några punkter i kontrollnätet så följer hela kroppen med i en mjuk kurva. Det är en Studio-solid som de andra: den tar booleska operationer, avrundningar, mängder och IFC-export, och den behåller sin identitet när du redigerar den.

*Inspiration:* friformsverktygen i Studio har hämtat idéer från [blender-nurbs](https://github.com/cekuhnen/blender-nurbs) av cekuhnen, ett tillägg för NURBS-modellering i Blender. Lapins kod är helt egen: bara idéerna hämtades, inte koden.

**Studio → Solider → SubD** erbjuder **SubD-rätblock**, **SubD-cylinder** och **SubD-plan** (en öppen yta, 4 × 4 fyrhörningar): klicka på planen eller på marken i 3D för att placera en. **SubD från solid** gör ytorna på den markerade Studio-soliden till kontrollnätet för en ny SubD-solid (källan ligger kvar; endast små kroppar).

### Redigera kontrollnätet

Markera en SubD-solid i 3D och tryck på **Tab**, dubbelklicka på den eller klicka på **Redigera kontrollnät** på dess kort. Kontrollnätet ritas över den mjuka kroppen som ett trådnät: dess punkter, dess kanter, veckade kanter tjockare och färgade (orange för halvskarp, röd för skarp) och kanten på en öppen yta streckad.

- Välj vad du plockar med knapparna **Hörn** (Vertex), **Kant** och **Yta** i fältet, eller tangenterna **1**, **2** och **3**.
- Klicka för att välja, **Shift**-klicka för att lägga till eller ta bort. Ett klick i tomt utrymme släpper.
- Dra det som valts: det snäpper till modellens ändpunkter, mittpunkter och kanter samt till övriga punkter i kontrollnätet, och pilarna låser en axel (höger för röd, vänster för grön, uppåt för blå), precis som i Flytta 3D. Skriv in ett avstånd, eller `dx,dy,dz`, och tryck på Enter. Att släppa är ett ångra-steg; den mjuka kroppen ritas då om. Efter att du släppt ändrar ett inskrivet avstånd och Enter den förflyttningen längs samma riktning (fortfarande ett ångra-steg); ett klick någon annanstans eller Esc behåller den som den är. <kbd>Tab</kbd> under dragningen är autohåll: punkterna följer pekaren utan att knappen hålls ner, och ett klick eller Enter sätter ner dem.
- **Skala** och **Vrid (°)** i fältet verkar på de valda punkterna runt deras mitt: skriv in ett värde och tryck på Enter.
- **Extrudera** skjuter ut de valda ytorna med avståndet bredvid (negativt: inåt). **Infoga slinga** skär en kantslinga tvärs över den ring av fyrhörningar som den valda kanten startar. **Ta bort ytor** öppnar kontrollnätet där. **Vecka** ger de valda kanterna en skärpa: Mjuk tar bort ett veck, Halvskarp 1 till 3 rundar av det efter så många uppdelningar, Skarp förblir skarp.
- **Esc** eller **Klar** lämnar läget. Att lämna är inget ångra-steg.

![Ett SubD-plan i 3D med sitt kontrollnät ritat över och en punkt vald](shots/studio-subd-cage.webp)

### Dess kort

SubD-kortet listar kontrollnätets punkter och ytor samt om det är öppet eller slutet, **Nivån** kroppen byggts vid och dess **Avvikelse** från gränsytan (kroppen delas upp tills den ligger inom toleransen, högst **SubD-nivåer (högst)**, inställt i Studio-fälten), samt:

- **Tjocklek** och **Sida** (Utåt, Inåt, Mitten): en öppen yta blir en solid med den tjockleken. Ett slutet kontrollnät är redan en solid, så detta spelar bara roll för öppna ytor.
- **Symmetri** (Ingen, x, y, z): redigera ena halvan så följer den andra med. Om en yta korsar planet talar Lapin om det: infoga en slinga eller gör kontrollnätet med fler segment, och försök igen.

![Kortet för en SubD-solid](shots/studio-subd-properties.webp)

**Gör till del.** **Gör till del** på kortet gör om kroppen till en del med bredd, djup och höjd som parametrar och öppnar den i Deleditorn. En del kan också innehålla en friformad kropp från början: dess verktyg **Fri form** utgår från ett rätblock, en cylinder, ett plan eller en SubD-solid, följer parametrarna (`=W`, `=D`, `=H`) och låter kontrollnätets punkter styras av formler. Se [Delar](studio-parts.md#special-shapes).

## Kupoler och panelerade skal

**Studio → Solider → Kupoler → Kupol…** öppnar konfiguratorn för en kupol eller ett panelerat skal: inställningarna till höger, motorns egen förhandsvisning (plan, sektion, 3D) bredvid dem och siffrorna till vänster. **Placera…** stänger den och placerar kupolen med ett klick: mitten av dess bas, på den aktiva våningen.

- **Form** (**Skalform**): en **Halvsfär**, en **Sfärisk kalott** (dess **Spännvidd** och **Kupolhöjd**) eller en **Halvellipsoid**; en **Tvärspännvidd** som skiljer sig från spännvidden gör planen till en ellips.
- **Nät**: **Geodetiskt** (trianglar, frekvens 1 till 8), **Goldberg** (sexkanter och sex femkanter, det geodetiska nätets dual), **Ribbat** (fyrhörningar mellan meridianer och ringar), **Schwedler** (dessa fyrhörningar halverade), **Lamella** (romber), **Voronoi** (celler utvuxna från frön: hur många, frötalet, avslappningssteg för jämna celler, tätare vid basen eller vid toppen) och **Bikaka** (en cellstorlek).
- **Planhet**: glas är plant, och en cell ritad på ett krökt skal är inte det. **Tangentplan (exakt)** gör varje Goldberg-, Voronoi- eller bikakecell till den del av tangentplanet vid sitt frö som grannplanen lämnar kvar, så att varje panel blir exakt plan; **Gränsle över skalet** flyttar in planen så att panelerna ligger på båda sidor om skalet. **Iterativ** flyttar noderna tills varje cell är plan inom **Toleransen** (fyrhörningar, romber, valfritt nät) och håller dem så nära skalet som **Närhet** kräver. **Ingen** lämnar cellerna kvar på skalet. Trianglar är alltid plana, och det är även ribbade fyrhörningar.
- **Stänger** (ett rör, en rektangel eller en profil ur biblioteket, dess material), **Noder** (sfärer, plåtar eller inga), **Paneler** (tjocklek, indrag från stängernas centrumlinje, glas- och täta material). Paneler som ligger utanför sitt plan med mer än toleransen ritas orange, om du inte avmarkerar **Markera paneler utanför sitt plan**.
- **Fyllning**: varje cell är **Glas**, **Tät**, **Öppen (ingen panel)** eller ett **Spjäll/Ventil** enligt en regel: alla av samma slag, alternerande, en slumpmässig andel (samma varje gång för samma frö), efter höjd (cellerna under en höjd) eller efter väderstreck (cellerna vända åt en riktning, 0° norr, enligt projektets verkliga norr).
- **Entré**: en bredd, en höjd och den riktning den vetter åt: cellerna där lämnas öppna och deras stänger utelämnas.

Siffrorna: celler per fyllning, glas- och täta areor, stänger och deras längd, noder efter hur många stänger som möts där, **Unika paneler** (hur många olika former som ska skäras), avtryck, mantelyta, innesluten volym, planheten före och efter samt hur långt utanför sitt skal kupolen ligger som mest. De är riktvärden.

En kupols inställningar för sitt system (nät, planhet, stänger, paneler, fyllning) tillhör dess **typ** och delas av kupolerna av den typen; dess skal, storlek, entré och enskilt valda celler är dess egna. Markera en kupol: dess kort visar dess siffror, **Konfigurera…** öppnar konfiguratorn på den (**Verkställ** ändrar den på plats), och **Välj celler** ger den cell du klickar på den fyllning som valts bredvid (**Nästa fyllning** stegar genom glas, tät, öppen och ventil; **Som regeln säger** ger cellen tillbaka till regeln). Varje klick är ett ångra-steg, och en vald cell behåller sin fyllning när kupolen byggs om.

I IFC är en kupol en IfcElementAssembly av sina stänger (IfcMember), paneler (IfcPlate) och noder; var och en behåller sitt GlobalId när en ändring behåller cellerna (en ny spännvidd eller höjd).

![Kupolkonfiguratorn: en geodetisk halvsfär, dess förhandsvisning och dess siffror](shots/studio-dome-dialog.webp)

![En Voronoi-kupol med plana paneler, med cellerna vända mot norr täta](shots/studio-dome-3d.webp)

![En kupols kort](shots/studio-dome-properties.webp)

## Mesh från andra program

**Arkiv → Importera → Importera mesh (OBJ, STL, glTF, PLY, DAE)…** hämtar in en mesh som referenser du kan se och snäppa till. En OBJ-, STL- eller PLY-fil anger inte sin enhet eller vilket håll som är uppåt, så Lapin frågar. En referens flyttas, vrids, speglas och kopieras som den är, likt vilket element som helst. För att ändra dess form markerar du den och klickar på **Gör till Studio-solid**. Den tar då tryck/dra, avrundningar, booleska operationer och övriga steg. Samma verktyg fungerar på väggar, bjälklag och element från IFC-filer.

## Från 3D till BIM

Modellera fritt först och tala om vad varje solid är efteråt. Markera Studio-solider, importerade meshar eller kroppar från andra program (en markerad grupp eller komponent är en enda enhet och klassas som ett enda element) och klicka på **Studio → BIM → Klassificera och konvertera** (bokstäverna BF). Lapin läser av varje kropp utifrån dess form:

- en **platta**, tunn åt båda hållen tvärs över sina två större sidor: **stående**, en vägg; **liggande**, ett bjälklag; **lutande**, ett tak;
- en **stång**, minst dubbelt så lång som den är bred eller djup: **upprätt**, en pelare; **vågrät**, en balk; **lutande**, en stång (en sträva, en taksparre);
- allt annat är ett **block**: en proxy, dess form säger ingenting.

En tunn platta som står inne i en vägg (en markerad väggformad solid eller en verklig vägg) läses som en **dörr** när den står på väggens bas, annars som ett **fönster**.

Varje rad visar den föreslagna klassen och hur säker Lapin är: hur stor del av sin omslutande låda soliden fyller, hur tydligt den är tunn eller lång och hur vinkelrätt den står. En rad under 60 % börjar avmarkerad för att du ska granska den först. En solid som redan är klassad (av dig eller av sin fil) behåller sin klass. Ändra valfri klass i listan: dörr, fönster, grundplatta, beklädnad och de övriga klasserna för en Studio-solid erbjuds också.

En grupp eller en komponent blir en rad, med dess delar avlästa tillsammans: flera delar som bildar ett block, eller som fyller lite av sin låda (en bordsskiva på sina ben), föreslås som **Möbler**. **Klassificera** ger gruppen dess klass, så att förteckningar och IFC tar den som ett enda element av den klassen (se [En grupp som ett enda element](groups.md#a-group-as-one-element-its-ifc-class)). En grupp görs aldrig till ett nativt element.

![Klassificera och konvertera, varje låda med den klass dess form föreslår](shots/studio-bimify-dialog.webp)

**Klassificera** ger varje ikryssad solid sin klass: dess mängder, skärordning och IFC-export följer den. Där **Nativ** är ikryssat görs en vägg, ett bjälklag, ett tak, en pelare eller en balk också till ett nativt Lapin-element, redigerbart som ett som ritats med sitt eget verktyg, med samma GlobalId. En lutande platta klassad som ett tak blir ett tak med ett enda takfall: dess lutning, dess takfot på plattans låga kant, dess höga ände och takfotens kapning vinkelrät mot lutningen så som plattans är, ett skikt lika tjockt som plattan i dess material; en platta som lutar åt två håll, eller en som inte är ett rätblock, förblir en klassad solid. En dörr eller ett fönster blir ett verkligt sådant: ett hål skärs genom den nativa vägg den står i (en som gjorts nativ med samma klick, eller en som redan finns där), lika brett och lika högt som soliden från dess undersida, och fylls med projektets första dörr- eller fönstertyp i den storleken, med solidens GlobalId. En som inte står i någon rak nativ vägg, eller inte får plats i den, förblir en klassad solid och anger varför. Ett nativt element skapas bara när det stämmer med soliden inom 1 mm och 0,5 % av dess volym, på samma sätt som ett importerat IFC-element; annars förblir soliden kvar, klassad, och resultatet anger varför (en sned kant, en kropp som inte är ett prisma). En solid i en boolesk operation, en utplacerad del och en lådas väggar klassificeras men görs inte nativa. En skiss på en plan som endast den soliden använde följer med den. Allt är ett ångra-steg.

![Det som klassificerades och gjordes nativt](shots/studio-bimify-result.webp)

### Lager efter IFC-klass

Kryssa i **Lägg dem på lager namngivna efter sin IFC-klass** i dialogrutan så hamnar varje klassificerat element också på sin klass lager: väggar på **Walls**, bjälklag på **Slabs**, dörrar på **Doors**, fönster på **Windows**, tak på **Roofs**, pelare på **Columns**, balkar på **Beams** och så vidare. De lager som saknas skapas. Det är av som standard: behåll det av när dina lager är ordnade efter byggnad, våning eller disciplin.

**Hantera → Projektinställningar… → Lager efter IFC-klass** (även under **Studio → BIM**) innehåller kopplingen. Ändra ett lagers namn i tabellen, lägg till en klass, eller **Importera CSV…** med en fil av rader på formen `IfcClass,Lagernamn`, en per klass (ett svenskt kontors `IfcWall,Väggar`, `IfcSlab,Bjälklag`); **Exportera CSV…** skriver projektets koppling för att dela den. **Tillämpa på markeringen** eller **Tillämpa på varje element** flyttar element som redan är klassificerade, även importerade: bara deras lager ändras, aldrig deras klass eller något annat. En klass som kopplingen inte listar behåller sitt lager. **Lapins koppling** återställer standardinställningarna.

![Lager efter IFC-klass, kopplingen och de flyttade elementen](shots/class-layers-dialog.webp)

Ett elements lager finns också i dess egenskaper (**Lager**). Det här är projektets lager, desamma som i **Rita → Lager**: slå av ett lager där så döljs dess element i varje vy. IFC-exporten skriver varje lager som en IfcPresentationLayerAssignment, och en IFC-import läser in ett annat programs lager på dess element.

## Booleska operationer

**Dra ifrån**, **Slå samman** och **Skärning** kombinerar valfria element, med det först markerade som mål. Verktygen förblir redigerbara och resultatet följer dem. **Visa operander** visar de dolda verktygen i en sammanslagning för redigering. **Ta bort operation** skiljer elementen åt igen.

## Delar och familjer

En **del** (det som tidigare kallades en **familj**) är en egen solid med parametrar som placeras så många gånger du behöver från **Studio → Delar…**. Se sidan Familjer för hanteraren och sidan Delar: markera ett objekt av en sådan och tryck på Tab för att redigera den på plats.

## Delar

Markera en solid eller en utplacerad del i 3D och tryck på **Tab**, dubbelklicka på den eller använd **Studio → Delar → Deleditorn**: resten av modellen tonas ner, bläddraren listar delens origo, kroppar, skisser och steg, Parametrar tar egenskapernas plats och ett fält med skiss-, extruderings-, avrundnings- och övriga verktyg står över vyn. Se sidan Delar.
