---
title: Dörrar och fönster
order: 30
summary: Placera dörrar och fönster i väggar, flytta dem, utforma deras typer i konfiguratorn, gör dem till burspråk, bågfönster eller lådburspråk och förse dem med solskydd.
---

<!-- video doors-windows -->

## Placera en dörr eller ett fönster

Varje öppning utgår från ett och samma verktyg, **Arkitektur → Öppning**. Dess första val, i kommandoradens fält och överst i egenskapspanelen, är vad som ska placeras: i en vägg en **Dörr**, ett **Fönster**, ett **Burspråk** eller en **Öppning med form** utan något i; i ett bjälklag en **Bjälklagsöppning**; i ett tak ett **Takfönster** eller en **Takkupa**. Varje sort placeras så som denna sida och [Bjälklag och tak](floors-roofs.md) beskriver. De gamla verktygens bokstäver startar det redan inställt: <kbd>DR</kbd> en dörr, <kbd>WN</kbd> ett fönster, <kbd>BW</kbd> ett burspråk, <kbd>WO</kbd> en öppning i en vägg, <kbd>SH</kbd> en öppning i ett bjälklag; snabbplatser och Mina verktyg som innehåller de gamla verktygen fortsätter att fungera.

![Verktyget Öppning: vad det placerar, valt utifrån värdelement, och den dörrtyp det placerar](shots/opening-tool.webp)

För en dörr eller ett fönster ställer du in **Öppning** på **Dörr** (<kbd>DR</kbd>) eller **Fönster** (<kbd>WN</kbd>) och klickar sedan på en vägg där du vill ha öppningen. Lapin skär ut öppningen genom väggens alla skikt och lägger till den överliggare som väggtypen begär.

Medan Dörr eller Fönster är aktivt visar egenskapspanelen den typ som kommer att placeras, med dess mått: välj en annan där innan du klickar på väggen.

En dörr eller ett fönster i en utfackningsväggs ruta placeras därifrån via utfackningsväggen: markera den, **Paneler, dörrar och fönster…**, välj rutorna och **Dörr** eller **Fönster** (se [En utfackningsväggs avgränsning och profiler](walls.md#a-curtain-walls-boundary-and-members)). Dess typ är en dörr- eller fönstertyp som vilken annan som helst och redigeras här i konfiguratorn.

Planen visar dörren eller fönstret innan du klickar. **Den sida av väggen som markören är på är den sida den öppnas åt**, och markören kan befinna sig bredvid väggen likaväl som på den, så en tunn vägg är lätt att placera i. **Space** flyttar gångjärnen till den andra karmen och behåller det så tills du trycker igen. I 3D-vyn avgör den väggyta du klickar på sidan, och Space fungerar likadant, utan förhandsvisning. Du kan fortfarande ändra båda efteråt med **Hängning** och **Sida**.

![En dörr visad före klicket, som öppnas åt den sida markören är på](shots/fill-ghost.webp)

![Nästa dörr, utanför väggen, omhängd efter Space](shots/fill-ghost-other.webp)

![Båda dörrarna placerade så som de visades](shots/fill-placed.webp)

![En plan med en dörr och fönster](shots/openings-plan.webp)

För att flytta en dörr eller ett fönster längs sin vägg, markera den och dra den. För att ändra den använder du egenskapspanelen: dess typ, dess bröstningshöjd och åt vilken sida den öppnas (**Sida**). När flera dörrar och fönster är markerade ändrar **Hängning**, **Sida**, bröstningshöjden och typen alla i ett steg, och det gör även en vändpil i planen.

**Bröstning mätt från.** En bröstningshöjd mäts från väggens **stomhöjd** (dess underkant) eller från **färdigt golv** ovanför den, vilket du nu arbetar utifrån. Markera en dörr, ett fönster eller en öppning och välj **Bröstning mätt från** i egenskapspanelen (även i **Redigera öppningen…** och i verktyget Öppnings alternativ innan du placerar en). Om du bara ändrar valet ligger elementet kvar där det är och bröstningsmåttet räknas om utifrån den nya referensen; skriver du in ett nytt bröstningsmått flyttas det. Det färdiga golvet över en väggs underkant är väggens **Färdigt golv över underkant** (0 till 1 m, i väggens egenskaper), annars dess väggtyps (i **Väggtyper…**), annars 0: tills ett värde angetts ger ”Färdigt golv” samma höjder som ”Stomhöjd”, och en anmärkning anger det. Nya dörrar, fönster och öppningar tar projektets standardvärde, som ställs in i **Hantera → Ritningsstandarder → Projekt** under **Dörr- och fönsterbröstningar mätta från**; varje element behåller sedan sitt eget. Importerade IFC-element mäts från stomhöjden, så som filen anger dem.

**Öppning ner till stommen.** En dörr eller ett fönster som mäts från färdigt golv lämnar som standard en remsa vägg under sig lika hög som det golvet, där öppningen börjar där elementet börjar. Bocka för **Ner till stommen** (under **Bröstning mätt från**, visas när den är inställd på **Färdigt golv**) så går dess väggöppning ner till väggens underkant, så att avjämningen och golvbeläggningen löper under dörren och väggens mängder förlorar remsan; dörren eller fönstret står kvar på det färdiga golvet och dess bröstning behåller sitt värde.

**En typ, många storlekar.** En dörrs eller ett fönsters **Bredd** och **Höjd** i egenskapspanelen är dess egna: en typ håller konstruktionen (karm, bågar, profiler, material, data) och den storlek som nya placeras med, så en typ kan betjäna varje storlek av samma fönster, 1200 × 1200, 900 × 1500 och 1800 × 1200 på samma sätt. Skriv in en bredd eller höjd, eller dra endera karmen på den markerade dörren eller fönstret i planen medan den andra karmen står still: öppningen, plansymbolen, 3D-vyn, mängderna, etiketterna och IFC-exporten (dess `OverallWidth` och `OverallHeight`) följer med, och den måste få plats i sin vägg precis som en flyttad. Den behåller sin typ: en ändring av typen (dess profiler, rutor, material) når den, och en ändring av typens storlek når bara dem som fortfarande har typens storlek. **Typens storlek** återställer dess egen storlek. Förteckningarna listar en typ en gång per använd storlek.

För ett exakt avstånd använder du **Flytta** (<kbd>M</kbd>) eller **Kopiera** (<kbd>CO</kbd>) på kommandoraden, som för vilket element som helst: markera dörren, fönstret eller väggöppningen, klicka på en baspunkt och skriv sedan avståndet (`500`) eller klicka på en andra punkt. Endast den del av förflyttningen som går längs väggen räknas: öppningen glider längs sin vägg och behåller sin bröstningshöjd. Om den flyttas till en annan vägg på samma våningsplan går den in i den väggen och öppnas fortfarande på samma sätt i rummet. Att dra fungerar likadant: dra en markerad dörr eller ett fönster (<kbd>Ctrl</kbd>/<kbd>⌘</kbd>-dra för en kopia) och släpp över en annan vägg, så går den in i den väggen, även när du tog tag i dörren i dörrbladet eller slagbågen snarare än i väggen. En kopia blir en ny dörr eller ett nytt fönster av samma typ, med nästa nummer. Om den inte får plats (förbi väggens ände eller över en annan öppning) flyttas inget. **Rotera** och **Spegla** placerar den på samma sätt, och en spegling ändrar dess hängning.

![En dörrs egenskaper](shots/door-properties.webp)

**Öppen eller stängd.** En dörrs eller ett fönsters **Tillstånd** i egenskapspanelen (när det kan redigeras) väljer hur den visas: **Standard (plan öppen, 3D stängd)**, **Öppen (plan & 3D)** eller **Stängd (plan & 3D)**; när flera är markerade ställs alla in samtidigt. När den är öppen står ett gångjärnsförsett dörrblad vridet ett kvarts varv inåt i 3D och ett skjutblad är skjutet åt sidan, nästan hela rutans bredd; karmen står kvar. I plan ritar **Öppen** dörrbladet öppet med sin slagbåge, och **Stängd** ritar det stängt utan slagbåge.

**Skjutfönster.** Bågarna i ett skjutfönster löper, när en rad har fler än en, på två spår: varannan båge på det inre och resten på det yttre, så att de passerar varandra och står i olika plan i 3D, sektion och plan.

**Öppen eller stängd.** En dörrs eller ett fönsters **Tillstånd** i egenskapspanelen (när det kan redigeras) väljer hur den visas: **Standard (plan öppen, 3D stängd)**, **Öppen (plan & 3D)** eller **Stängd (plan & 3D)**; när flera är markerade ställs alla in samtidigt. När den är öppen står ett gångjärnsförsett dörrblad vridet ett kvarts varv inåt i 3D och ett skjutblad är skjutet åt sidan, nästan hela rutans bredd; karmen står kvar. I plan ritar **Öppen** dörrbladet öppet med sin slagbåge, och **Stängd** ritar det stängt utan slagbåge.

**Skjutfönster.** Bågarna i ett skjutfönster löper, när en rad har fler än en, på två spår: varannan båge på det inre och resten på det yttre, så att de passerar varandra och står i olika plan i 3D, sektion och plan.

### Temporära mått

Markera en dörr, ett fönster eller en väggöppning i en planvy så ritar Lapin **temporära mått** längs dess vägg, på den sida dit väggarna som möter den kommer in: från var och en av dess kanter till närmaste yta på en vägg som möter eller korsar dess vägg (eller till väggens egen ände), och, när en annan öppning i samma vägg är närmare, ett andra, streckat mått till den öppningen. De följer öppningen medan du drar den, och de visas medan du placerar en med **Dörr** eller **Fönster**, före klicket.

- **Klicka på ett värde** för att skriva in det, i projektets enhet (summor som `1200+300` fungerar), och tryck på **Enter**: öppningen glider längs sin vägg tills måttet visar det värdet, medan den andra änden ligger kvar. Ett ångringssteg. **Escape** lämnar den som den var. Om öppningen inte längre får plats (förbi väggens ände eller över en annan öppning) flyttas inget och meddelandet anger varför.
- **Var de börjar** är en inställning för dig, som i Revit: **Anteckna → Temporära mått…** → **Dörrar och fönster**: **Öppningar** (standard) mäter från öppningens kanter, **Centrumlinjer** från dess mitt till en annan öppnings mitt. Deras ändpunkter på en vägg följer valet under **Väggar** i samma dialogruta: väggens yta, dess kärnas yta (standard, **Kärnans ytor**), mitten av dess kärna eller dess axel (se [Måttreferens](walls.md#dimension-reference-core-face-to-core-face)).
- **Klicka på punkten vid öppningens ände** för att mäta från dess mitt i stället för dess kant (eller från dess kant, med **Centrumlinjer**).
- **Klicka på punkten vid den andra änden** för att mäta till nästa sak där: en väggs nära yta, dess bortre yta, dess kärnas ytor (en skiktad vägg), dess axel, mitten av dess kärna (när den ligger utanför axeln); en annan öppnings nära kant, dess mitt eller dess bortre kant.
- **Klicka på hänglåset** bredvid ett värde för att behålla det som ett permanent mått i planen, fäst vid det som dess ändpunkter ligger på, som ett mått ritat med **Anteckna → Mått**. Det låser inte avståndet: öppningen kan fortfarande flyttas.

Så ”detta fönsters hörn 1500 från den väggens yta” blir: markera fönstret, klicka på värdet mot väggen, skriv `1500`, Enter. ”Detta fönsters axel 2500 från det andra fönstrets axel” blir: klicka på punkten vid fönstrets ände och punkten vid det andra fönstrets ände tills båda mäter centrum, skriv sedan `2500`.

I en **krökt vägg** löper de längs bågen, koncentriskt med den, och visar längden längs den yta de är ritade på (den yttre ytan är längre än den inre); ett inskrivet värde flyttar öppningen runt bågen. Deras hänglås skapar ett båglängdsmått i planen, som behåller det värde som ritades: det följer inte väggen.

I en **sektion eller fasad** som ser öppningens vägg rakt framifrån (väggen löper längs vyn, inom 10°) har den markerade öppningen sina mått längs väggen ovanför sin överkant, till samma väggar och öppningar, på den yta vyn ser, samt två längs sidan: från våningsplanets nivå till dess underkant (**bröstningshöjd**) och till dess överkant (**överkantshöjd**). Att skriva in något av dem flyttar öppningen upp eller ner; det andra måttet följer med. En vägg som skärs snett eller ses från kanten, en krökt vägg samt en bruten eller krökt sektion visar inga.

![Ett markerat fönster mätt till hörnets inre yta och till nästa fönster](shots/temp-dims.webp)

![Efter att 1500 skrivits in: dess hörn 1500 från väggens yta](shots/temp-dims-typed.webp)

![Det andra fönstrets axel 2500 från det förstas](shots/temp-dims-axes.webp)

![Ett fönster i en krökt vägg mätt längs bågen, 1000 från den korsande väggens yta](shots/temp-dims-curved.webp)

![Ett fönster markerat i sydfasaden: längs väggen, samt dess bröstnings- och överkantshöjder](shots/temp-dims-elevation.webp)

## Öppningar utan dörr eller fönster

**Arkitektur → Öppning** inställt på **Öppning med form** (<kbd>WO</kbd>) skär en enbart öppen öppning genom en vägg där du klickar: en passage, en lucka, ett hål för en dörr som kommer senare. Ställ in dess bredd, höjd och bröstning i egenskapspanelen före klicket. När den är markerad ändras dess storlek, läge längs väggen och bröstning där; precis som en dörr måste den få plats i väggen och hålla sig fri från väggens övriga öppningar. I IFC är den en öppning som tar hål i väggen, utan något som fyller den.

Precis som med en dörr eller ett fönster visar planen öppningen före klicket: dess smygar tvärs över väggen och väggens ytor däremellan, följande kurvan i en krökt vägg. Väljaren i kommandoradens fält (eller <kbd>F4</kbd>) sätter dess vänsterkant, mitt eller högerkant vid markören, och den flyttas längs väggen i rutnätets steg.

När en öppning är markerad har den grepp som ett fönster: dra i dess mitt för att skjuta den längs väggen, eller i en smygkant för att göra den bredare eller smalare medan den andra smygkanten står still; längden bredvid muspekaren kan skrivas in, som när du ritar. Den väljs med ett klick i sitt mellanrum i planen, eller i sitt hål i 3D-vyn, där dess kontur lyses upp. **Flytta** (<kbd>M</kbd>) skjuter den längs väggen med ett angivet avstånd, och dess höjd och bröstning finns i egenskapspanelen.

**Längs väggen** i egenskapspanelen (för en öppning, dörr eller fönster) är ett avstånd med två val bredvid sig: **Mätt från** (väggens start, ytan på närmaste anslutande vägg eller den väggens kärnyta) och **Mätt till** (öppningens start, mitt eller slut). Att skriva in ett värde flyttar öppningen så att detta avstånd visar det värdet, medan referensen ligger kvar, i ett ångringssteg. Valen ändrar bara hur samma läge avläses, så inget lagras i modellen; Lapin kommer ihåg ditt senaste val.

![Ett fönsters Längs väggen i egenskaperna: avståndet, mätt från och till](shots/along-field.webp)

**Överstycke** formar dess överkant: **Rektangel**, **Segmentbåge** (en flack båge), **Elliptisk båge** (en halv ellips, en fjärdedel av bredden hög om du inte anger annat), **Halvcirkel**, **Rundade hörn** (en plan överkant med rundade övre hörn) eller **Cirkel** (ett runt hål, för ett rör eller ett fönster). **Bågens pilhöjd** anger hur högt en segment- eller elliptisk båge reser sig, **Hörnradie** hur runda hörnen är (150 mm om inget anges, aldrig mer än halva bredden); tomt ger sortens eget standardvärde. Väggens öppning följer konturen i 3D, i fasader och sektioner samt i IFC; en planvy visar smygarna som tidigare.

**Smygbeklädnad** klär dess smygar och överkant inne i hålet: **Puts** (15 mm om inget anges) eller **Infodring** (20 mm trä), med dess **Beklädnadstjocklek** och **Beklädnadsmaterial**; en öppning ovanför golvet bekläds även under till. Beklädnaden är en del av väggens kropp, i 3D, fasader, sektioner och mängder, och den fria öppningen är vad den lämnar kvar. **Överliggare** är **Väggens regel** (den överliggare väggtypen begär, som över en dörr) eller **Ingen**. Flera markerade öppningar ändras tillsammans, i ett ångringssteg.

**Redigera öppningen…** öppnar dess konfigurator: samma fält över en bild av öppningen i sin vägg, som verkställs tillsammans. **Ändra till dörr…** och **Ändra till fönster…** fyller den med en dörr eller ett fönster av en typ du väljer, där den sitter: dess plats, dess bröstning och dess `GlobalId` behålls, och **Anpassa typen till öppningen** ger den en typ av dess storlek och överstycke (projektets av den storleken, annars en som skapas från den valda typen och namnges efter sin storlek). Åt andra hållet tar en markerad dörrs eller ett fönsters **Ändra till öppning** bort elementet och lämnar dess hål som en öppning med samma storlek och överstycke. Var och en är ett ångringssteg.

![En väggöppning i sin konfigurator: halvcirkelformat överstycke, smygen putsad](shots/wall-opening-dialog.webp)

En öppning kan också ha **en egen kontur**, vilken form som helst: rita den sluten i en sektion eller fasad som ser väggen rakt framifrån (**Rita**: en polylinje, en rektangel, en cirkel, bågar), markera den och välj **Rita → Konvertera till… → Väggöppning**. Öppningen placeras i den raka väggen bakom formen, dess bredd, höjd, läge längs väggen och bröstning tas från konturens ytterram, och själva konturen skärs genom väggen (dess bågar längs den verkliga kurvan). Ändras storleken sträcks den med sin ram; ett annat överstycke som väljs i dess egenskaper ersätter konturen. I IFC är den ett `IfcOpeningElement` med den formen, och läses tillbaka som den var.

![En väggöppning med egen kontur, uppritad i en sektion](shots/wall-opening-outline.webp)

### Öppningar genom flera väggar

En dörr, ett fönster eller en öppning skär igenom varje vägg som dess hål passerar, inte bara den vägg den sitter i: en vägg som står ovanpå den (en dörr som börjar i en 1 m armerad betongvägg och fortsätter upp genom murverket på den), en vägg under den eller en försättsvägg mot dess yta. Varje vägg som ligger längs öppningens vägg — parallell med den, vidrörande eller överlappande den — skärs där hålet når in i den, genom hela sin tjocklek, i 3D, planer, sektioner, fasader och mängder, och överliggaren går in i den vägg där överstycket sitter. Inget lagras för detta: flytta öppningen, eller flytta väggarna, så följer urtaget med; en vägg som hålet inte längre når blir hel igen. Så en dörr kan sträcka sig utanför sin egen vägg in i de väggar den skär, men inte ut i tomma intet.

**Skär även väggar den passerar**, i egenskapspanelen för en dörr, ett fönster eller en öppning, är påslagen om du inte stänger av den; avstängd skär den enbart sin egen vägg och måste få plats i den igen. I IFC får varje genomskuren vägg ett eget öppningselement. Väggar som importerats från en IFC-fil från ett annat program behåller filens hål och skärs inte på detta sätt. Väggar som möts i ett hörn, krökta väggar, bjälklag, balkar och pelare skärs inte av detta.

## Konfiguratorn

**Arkitektur → Dörrar & fönster** öppnar konfiguratorn. Projektets alla dörr- och fönstertyper listas till vänster. Du kan ändra:

- typens namn och littera (bokstaven i etiketterna);
- dess bredd och höjd;
- karmens djup och bredd;
- dess kolumner och rader av fält, och hur varje fält öppnas;
- smygbeklädnaden, omfattningen på fasaden, tröskeln och färgerna.

Med **Visa → Gränssnitt… → Använd den nya dialogramen** ikryssad öppnas konfiguratorn i en ny ram i stället (se [Gränssnittet](interface.md)): samma fält, i flikarna **Geometri** (typen, dess form, karm, båge, fält och glas), **Utseende** (material, färger, beslag), **Fasaddetaljer** (överliggare, smyg och infodringar, fönsterbänkar, foder, vingar, omfattning, tröskel, fönsterluckor och resten), **2D** (vad planen ritar) och **Data**. Listan över typer och **Ny…**-knapparna ligger till vänster, motorns ritningar (fasad, plan, sektion och 3D) till höger.

I en **krökt vägg** följer smygbeklädnaden, fönsterbänkarna, omfattningen och tröskeln väggen. Dörren eller fönstret står plant, på väggens tangent vid dess mitt; beklädnadens smygar ligger längs linjerna tvärs över väggen genom hålets sidor (mot bågens centrum), och dess överstycke och fönsterbänkar löper runt bågen, från karmen till väggens verkliga ytor utifrån dess skikt, precis som i en rak vägg; omfattningen följer fasaden. De ingår i kroppen i 3D, planer, fasader, sektioner, mängder (smygens area så som den står, fönsterbänkarnas längder längs den yta de ligger på) och IFC, och den fria öppningen är vad de lämnar kvar. Fönsterluckor, galler, blomlådor, skärmtak och omfattningen kring ett välvt eller runt fönster är plana delar och utelämnas i en krökt vägg. Hålet för en välvd eller rund dörr eller fönster, eller för en öppning med format överstycke (segment-, rund-, elliptisk, rundhörnad, spets-, gavelbåge, cirkel eller egen kontur), utgörs av dess kontur lagd på väggens yta och förd tvärs över väggen mot bågens centrum, så att den följer kurvan; att ändra överstycket ändrar hålet. En egen kontur som en vertikal linje längs ytan korsar mer än en gång skär fortfarande sin omskrivande rektangel.

En dörrs tröskel ligger under planens snitthöjd, så planer ritar den inte. Bocka för **Tröskel ritad i plan** på en dörrtyp för att rita den sedd uppifrån (vid LOD 200 och högre): den detaljerade tröskeln tvärs över väggen när typen har en sådan, annars karmens bottenstycke mellan karmbenen. Sektioner skär tröskeln så som dörren har den, vare sig rutan är ikryssad eller inte.

Ett fönsters **bänkar/bleck** ligger också under planens snitthöjd. Planer vid LOD 300 och högre ritar dem sedda uppifrån där fönstret har dem: **Invändig fönsterbänk** från karmen in i rummet förbi väggens yta, **Utvändigt fönsterbleck** förbi fasaden, vart och ett så långt som öppningen inuti väggen och, utanför ytan, så långt som bänken/blecket med sitt utsprång förbi karmbenen; en typ utan detaljerade bänkar visar sina enkla skivor. Vid LOD 200 utelämnar planer dem, precis som andra detaljer; bocka för **Bänkar/bleck ritade i plan vid LOD 200** på en fönstertyp för att rita dem där också. Ritningar, PDF:en och exporterna ritar vad vyn visar.

En fönsterbänk döljer det som ligger under den: i planer vid LOD 300 och högre ritas inte linjerna för bröstningens skikt som syns under snittet (putsens och isoleringens kanter under ett utvändigt fönsterbleck, invändig puts under en fönsterbänk) innanför bänkens/bleckets kontur, och inte heller under en typs enkla skivor. Smygbeklädnaden skärs i planer vid LOD 300 och högre som ritar alla väggens skikt, på samma sätt som väggen (en plan som visar väggarna utan ytskikt utelämnar den tillsammans med dem): klädd i väggens ytmaterial (väggens ytskikt, eller **Ett material** som är detsamma som väggens ytskikt) ansluter den till väggens skikt utan linje emellan dem, precis som skikt av samma material gör på andra ställen; en öppningsanslutnings omslag visas vid smygarna.

En dörrs **Tröskel** (under **Tröskelhöjd** och **Tröskelmaterial**) har även en **Tröskelbredd**: hur långt den löper tvärs över väggen, på samma sätt som ett fönsterbleck har sitt utsprång. Tomt löper den över hela väggen, som tidigare. Med en angiven bredd centreras den på karmen; **Tröskelförskjutning** flyttar den mot utsidan (+) eller insidan (−), och den sticker aldrig utanför väggens ytor. Ställd till karmens djup ligger den enbart mellan karmbenen; en 200 mm tröskel med 50 mm förskjutning i en 300 mm vägg med karmen i mitten når ut till utsidans yta. Planen, sektioner och 3D följer den; dess längd i förteckningarna förblir öppningens bredd. I plan löper tröskeln mellan karmbenen där de står på den, och öppningens bredd bredvid karmen.

Ritningarna till höger visar typen så som den kommer att ritas i fasad, plan och sektion medan du ändrar den. Under dem visar en **3D-förhandsvisning** typen stående i ett stycke vägg av projektets första väggtyp, med smyg, bänkar/bleck, infodring och material, medan du ändrar den (även ett burspråk, bågfönster eller lådburspråk): dra för att vrida, använd hjulet för att zooma, högerdra för att panorera. Den börjar från utsidan.

**Vänster och höger.** En dörrs slagriktning benämns så som arkitekter benämner den: titta från handtaget mot gångjärnen; ett dörrblad som öppnas åt vänster om den linjen är vänsterhängt, ett som öppnas åt höger är högerhängt. Konfiguratorns val för ett blad säger det så, med gångjärnens sida i ett fälts **Öppnas**, sett från utsidan, den sida fälten trycks inifrån mot: *Slår åt höger (gångjärn till vänster)*. En IFC-fil benämner hängningen på sitt eget sätt (gångjärnen sedda i den riktning bladet öppnas), så samma dörr skrivs där som `SINGLE_SWING_LEFT`; Lapin översätter det ena till det andra när den skriver och läser IFC. Ett fönsters vänster och höger ses inifrån, den sida dess bågar öppnas åt: *Sidohängt höger (gångjärn till vänster)* i konfiguratorn, vars fält ses utifrån. IFC skriver samma fönster som vänsterhängt. Fasaden ses inifrån, den sida fälten öppnas åt, om inte **Utifrån** är ikryssat; precis som planen visar den dörren så som den står i modellen. En dörr som vänds till andra hängningen (**Hängning**, eller en vändpil längs väggen) är spegelbilden av sin typ; förteckningarna listar den på ett eget kort (se [Förteckningar](schedules.md)).

![Konfiguratorn för dörrar och fönster](shots/joinery-configurator.webp)

**Spara typ** sparar dina ändringar. Varje dörr eller fönster av den typen följer dem. **Placera med den** stänger konfiguratorn och börjar placera den typen.

### Fält, poster och profiler

En dörr eller ett fönster är ett rutnät av fält. Varje fält väljer hur det öppnas och vad som fyller det, så en och samma typ kan innehålla ett par dörrblad med sidoljus och överljus över dem, eller ett fönster med en tät fyllning under en båge.

**Kolumner (relativa)** och **Rader (relativa)** delar upp öppningen snabbt: `1 1` ger två lika breda fält, `1 1 1` tre, `2 1` ett brett bredvid ett smalt. Rader räknas nedifrån och upp.

**Kolumnbredder** och **Radhöjder** ger samma storlekar i millimeter. Skriv in en så tar den sista upp resten. I fasadritningen kan du också dra en mittpost eller en tvärpost; avståndet visas medan du drar.

**Mittpostbredd** och **Tvärpostbredd** är egna mått, skilda från **Karmbredd**. En karm på 50 mm med mittposter på 50 mm läses som 50 mm överallt.

**Fält** listar varje fält. Klicka på ett, i listan eller i fasadritningen, för att redigera det:

- **Öppnas**: fast, en båge (sidohängd, dreh-kipp, bottenhängd, topphängd, pivåhängd, skjutbar) eller, på en dörr, ett dörrblad.
- **Fyllning**: **Glas** eller **Tät fyllning**. En dörrs blad och sidofält kan vara täta, och det kan även ett fönsterfält vara (en fyllning under en båge, ett opakt fält).
- **Dela**: **I kolumner** eller **I rader**, på ett avstånd i millimeter från fältets vänstra eller nedre kant (hälften som standard). Delat på tvären behåller ett dörrblad sin nedre del och den övre delen blir ett fast glasat överljus.
- **Slå samman**: med fältet bredvid, ovanför eller nedanför, när de delar en hel kant. Mittposter och tvärposter som inget fält längre behöver försvinner.

![En butiksdörr i en typ: två blad, sidoljus och ett överljus tvärs över](shots/joinery-panes.webp)

**Bredd på en enskild mittpost eller tvärpost.** Klicka på en mittpost eller tvärpost i fasadritningen (ett klick, inte ett drag) så väljs den: dess **Bredd** visas, med **Ingen mittpost** (**Ingen tvärpost**) för att ta bort den så att de två fälten möts, och **Standard (karmens)** för att ge den den gemensamma **Mittpostbredden** igen. Var och en behåller sin egen bredd när du lägger till, delar eller slår samman kolumner och rader.

### Pardörrar och mötande dörrblad

**Ny pardörr** skapar ett par dörrblad utan mittpost emellan dem (1500 × 2100 mm). Vilka två dörrblad som helst, ett vänsterhängt och ett högerhängt, möts när mittposten mellan dem är 0; sidoljusen bredvid dem behåller sina mittposter.

Där två blad möts anger **Bladmöte** hur:

- **Stumt**: bladen ligger helt enkelt mot varandra.
- **Falsat**: ett anslag, där det aktiva bladet överlappar det passiva med **Falsöverlapp**.
- **Täcklist**: en anslagslist (täcklist) över fogen, med dess **bredd** och **tjocklek**.

Det **Aktiva bladet** (**Vänster** eller **Höger**, så som rutnätet läses, där det vänstra är gångjärnsupphängt till vänster sett utifrån) öppnas först och har trycket; **Kantreglar på det passiva bladet** sätter reglar i det andra bladet. En inställning gäller alla par av typen, och blad som pendlar åt båda hållen möts alltid stumt. En typ som skapats före detta behåller sina blad stumma, båda med trycken. **Spalt mellan bladen** lämnar så mycket fritt mellan dem, där varje blad stannar hälften av det före möteslinjen, och då löper bladen över karmen (**Blad över karmen**) enbart vid sina ytterkanter; tomt möts de, som tidigare. En dörrs **Blad över karmen** kan vara mindre än 0: bladet står då så långt innanför karmens innerkant (en luftspalt). En pardörr som tas emot från Speckle kommer in med dessa inställningar så som dess kropp har dem.

![En pardörr: ingen mittpost mellan bladen, falsad, höger blad aktivt](shots/joinery-double-door.webp)

### Dörrar och fönster i samma karm

Dörrblad och fönsterbågar kan dela samma karm: en balkongdörr med sitt fönster, en entrédörr med sidoljus och överljus, ett lyft- och skjutparti. Under **Öppnas** är listan grupperad i **Dörrblad**, **Fönsterbågar**, **Lamellgaller** och, på en dörr, **Garageportar**, och varje fält i en dörr eller ett fönster kan ta vilket som helst av dem. Det förblir ett objekt med ett littera och en rad i förteckningen:

- Med minst ett dörrblad är det en **dörr** (ett `IfcDoor`). En ny fönstertyp som får ett dörrblad blir en dörr; raden under ritningarna anger vilket, **IfcDoor** eller **IfcWindow**.
- Med fönsterbågar och inget dörrblad är det ett **fönster**. Ett fält som enbart är fast behåller det som det skapades som.
- En sparad typ behåller sin klass: en fönstertyp kan inte ta emot ett dörrblad på plats. **Skapa som ny typ** skapar dörren (eller fönstret) bredvid den.

En båge i en dörrs understa rad står på ett **bottenstycke**, karmens bredd över tröskeln, precis som ett fönsters båge gör; dörrbladen behåller tröskeln. Fönsterbänkarna (**Invändig bänk över bröstningen**, **Utvändigt bleck över bröstningen**) löper bara över en **tät fyllning** längst ner i en dörrkolumn (bröstningen under dess fönsterdel), på tvärposten ovanför; där glaset eller ett blad når golvet finns inga. En båge i en dörr har ett fönsterhandtag; dörrbladen behåller dörrens trycke.

Förinställningarna: **Ny balkongdörr + fönster** (ett glasat blad och bredvid det en dreh-kipp-båge över en tät bröstningsfyllning, PVC, 4-16-4), **Ny dörr med sidoljus och överljus**, **Nytt lyft- och skjutparti (HS)** och **Nytt franskt fönster** (två sidohängda bågar till golv, inga fönsterbänkar; ett fönster).

**Lyft & skjut (HS)**- och **Kipp & skjut (PSK)**-blad löper på karmens inre spår, över det fasta fältet bredvid dem på det yttre spåret; deras långa handtag sitter på den ramdel du drar i. De står på tröskeln, så de hör hemma i den nedersta raden; HS-partiets tröskel är infälld i nivå. Deras fasadsymbol är pilen för riktningen de löper i, med lyftet (HS) eller kippen (PSK). Inget står i vägen för bladet: mittposten mellan bladet och det fasta fältet är det fasta fältets karm, enbart på det yttre spåret, och bladet når över den så att deras mötande ramdelar överlappar varandra, så som tillverkarna ritar det, i planer, sektioner, 3D och konfiguratorns förhandsvisning. Ett skjutfönsters bågar passerar varandra på samma sätt: mittposten mellan två bågar på sina två spår håller sig utanför båda spåren.

![En balkongdörr och dess fönster i samma karm: ett dörrblad, en dreh-kipp-båge över en bröstningsfyllning, glasad 4-16-4](shots/joinery-balcony-door.webp)

![Ett lyft- och skjutparti: bladet på det inre spåret löper åt vänster över det fasta fältet](shots/joinery-lift-slide.webp)

**Glaset.** Under **Glas** anges **Glasuppbyggnad** så som tillverkarna skriver den: glasrutor och spalter i millimeter, utifrån och in, `4-16-4` tvåglas, `4-12-4-12-4` treglas, `33.1-16-4` med ett laminerat glas utvändigt (33.1 är två 3 mm rutor och ett mellanskikt). Det ställer in glasets tjocklek i 3D, i sektioner och i planer, som visas bredvid; utan sådan uppbyggnad skriver du in en **Glastjocklek**. En uppbyggnad som är tjockare än bågen och karmen kan rymma avvisas. U-värde, g-värde och säkerhetsglas hör till typens [Data](#data-u-value-fire-rating-fittings).

**Bågarnas slagriktning i plan.** Franska fönster och balkongdörrar ritas ofta med bågarnas slagbågar streckade. Listan under ritningarna ställer in det för hela projektet: **Bågslagning: streckat ner till golvet** (standard: sidohängda och dreh-kipp-bågar vars underkant ligger inom 150 mm från golvet), **ingen**, **alla streckade** eller **alla heldragna**. Ett dörrblads båge ritas alltid; skjutbågar behåller sin pil.

![Ett franskt fönster: bågarnas slagbågar streckade i planen](shots/joinery-french-window.webp)

I IFC är elementet ett `IfcDoor` vars `OperationType` är den närmaste som IFC har (en enkelslagdörr, en slagdörr med fast sidofält, en skjutdörr för ett lyft- och skjutparti), och varje fält är en `IfcDoorPanelProperties`: ett dörrblads egen funktion, ett fast fält `FIXEDPANEL`, en båge `USERDEFINED`. Det som IFC inte kan uttrycka läggs i typens uppsättning `Lapin_Joinery`: **PanelOperations** (varje fält i IFC:s fönstertermer, `SIDEHUNGRIGHTHAND`, `TILTANDTURNLEFTHAND`…, eller `LIFTANDSLIDE`), **Opening** (lyft- och skjut) och **Glazing** (glasuppbyggnaden); glaset finns också i `Pset_DoorWindowGlazingType` (rutorna, deras tjocklekar, laminerat eller inte). Lapin läser tillbaka sin egen fil hel, samt fältens egna funktioner från `Lapin_Joinery` i en fil från annat håll.

**Profilsystem** utgår för typen från en profil i **PVC**, **Aluminium**, **Trä** eller **Stål (smal)**: det ställer in måtten för karm, mittpost, tvärpost och båge och ger profilerna deras finare form. Karmen har ett **Anslag (fals)** som bågen stänger mot, bågen överlappar karmen med sitt **Bågöverlapp**, **Glaslister** håller glaset och ett fönster har en droppnäsa under sitt bottenstycke. Varje mått förblir redigerbart. **Enkel (släta profiler)** behåller enkla rektangulära delar, som tidigare.

**Karm från bibliotek** och **Båge från bibliotek** hämtar en profil från dina [profilbibliotek](profiles.md) (till exempel en aluminium- eller PVC-sektion inläst från en DXF): raka karm- och bågdelar får då dess verkliga kontur, inklusive hålrum, i 3D, i sektioner och i planer, med dess bredd och djup. Den ersätter det som den är den verkliga formen av, systemets anslag, läpp och droppnäsor; glaslister ligger kvar. Välvda överstycken och runda fönster behåller ett slätt band, och det gör även detta rutnäts mittposter och tvärposter. **Slät** återgår till en rektangel med den storleken.

![Ett PVC-fönster: bågarna överlappar karmen, glaslisterna, en tät fyllning under ett fast ljus](shots/joinery-profiles-3d.webp)

Under **Detaljer** slår **Invändig fönsterbänk** och **Utvändigt fönsterbleck** på och av fönsterbänkar/-bleck, och **Smyginfodringar** slår på och av smygbeklädnaden på smygar och överkant. Där bänkar och infodringar inte används bockar du av dem.

**Karmvingar över väggen** förlänger karmens sidostycken förbi öppningen ut över väggens yta, i ett stycke med karmen och i dess material (som vissa dörrkarmar har, bland annat Revits brandutgångsdörrar): på den **Utvändiga** eller **Invändiga** ytan, **Vingar förbi öppningen**, **Vingar ut från ytan**, **Vingar över öppningen** (hur långt de når in) och **Vingar över överstycket** för att dra dem över överstycket också; **Vinghöjd** stoppar dem på den höjden från underkanten (en karms fötter). **Blad över överstycket** ger bladet ett eget överlapp över överstycket när det inte är samma som vid sidorna; **Blad längs väggen** flyttar det längs väggen från karmens mitt. En dörr som tas emot från Speckle vars karm är i ett stycke tar med sin karms egen sektion som typens karmprofil (visas under **Karm från bibliotek**, dess tröskel en slät stång). **Blad från golv** (under bladets inställningar) ställer ett dörrblad så långt över golvet eller dess tröskel; tomt står det på det. Ingetdera ändrar en dörr som inte använder det.

**Infodringsskivor i öppningen** klär öppningens sidor och överkant med skivor av **Infodringstjockleken**, från karmens ytor till väggens ytor inuti öppningen (även ett fönsters nederkant), som en dörrs karmfoder bakom sin karm. **Foder invändigt** och **Foder utvändigt** sätter en list runt öppningen på väggens in- eller utsida: dess **Foderbredd**, **Fodertjocklek** (hur långt det sticker ut) och **Foder över öppningen** (hur långt det når in över karmen eller infodringen); en dörrs foder stannar vid golvet. Vart och ett har sitt material. Ovanför, vid karmens mått, flyttar **Båge från karmens mitt** (en dörrs **Blad från karmens mitt**) bågen eller bladet tvärs över väggen, + mot utsidan, och **Båge över karmen** (**Blad över karmen**) låter det löpa över karmens innerkant, på en dörr vid dess sidor och överstycke; ett glasat dörrblads glas kan **fällas in nedtill** och **upptill** mer än vid sidorna, med dess ramträ ifyllda. Tomt behåller vart och ett den enkla formen. Dörrar och fönster som läses in från en Archicad-modell kommer in med dessa inställda så som deras kroppar har dem ([Archicad](archicad.md)).

### Fönsterluckor, galler, blomlådor och skärmtak

<!-- video window-dressings -->

Under **På fasaden** kan en fönstertyp ha:

- **Fönsterluckor**: jalusi, spegel eller brädor, ett eller två blad, visade öppna (vikta mot väggen bredvid fönstret) eller stängda över det;
- ett **Säkerhetsgaller**: i smygen på rummets sida (standard, där säkerhetsgaller vanligen sitter), i smygen på gatans sida, på fasaden eller på insidan, med horisontella eller vertikala stänger eller båda, deras dimension och delning;
- en **Blomlåda** under fönstret;
- ett **Skärmtak** över det, med sitt utsprång och sin lutning.

Var och en sitter vid väggens verkliga ytor där fönstret sitter, utifrån väggens skikt, så att den förblir rätt på vilken väggtyp som helst. När fönstret har en omfattning står det som sitter på fasaden utanför omfattningen. Du kan flytta varje del för hand: **Från väggytan** anger hur långt den står ut från väggen (för ett galler i smygen anger **Indraget från ytan** hur långt in det sitter), **Från fönstrets axel** flyttar den längs väggen och **Upp eller ner** flyttar den i höjdled. De syns i 3D, i planer, fasader och sektioner, och förteckningarna mäter dem.

![Fönsterluckor, ett galler, en blomlåda och ett skärmtak i konfiguratorn](shots/joinery-dressings.webp)

![Fönstren klädda på fasaden, i 3D](shots/window-dressings-3d.webp)

### Former, stilar och ornament

**Form** ger en dörr eller ett fönster ett välvt överstycke (**Rundbåge**, **Segmentbåge**, **Elliptisk båge**, **Rundade hörn**, **Spetsbåge**, **Triangulärt överstycke**) eller gör det till ett **Runt eller ovalt** fönster (runt när bredd och höjd är lika). En välvd typ behåller sina fält under en tvärpost vid bågens anfang, och ovanför den ett fast överljus som följer överstycket, med spröjs om du vill ha det: en **Solstråle**, **Mittposterna förda uppåt** eller ett **Kors**. **Bågens pilhöjd** anger hur högt en segment-, elliptisk, spets- eller triangulär båge reser sig, **Hörnradie** hur runda hörnen är på ett rundhörnat överstycke. Väggens öppning, karmen, glaset, omfattningen och ritningarna följer alla konturen.

**Tvärpost vid anfanget**, som är ikryssad som standard, behåller den tvärposten och det fasta överljuset ovanför den. Bocka av den för en bågedelad välvd båge: den översta raden fält når ända upp i överstycket, och karmen, bågen, dess glas, spröjsen och öppningssymbolen följer bågen hela vägen runt, utan någon tvärpost under den. Fältet öppnas så som du ställer in det (sidohängt, dreh-kipp, fast), mittposterna löper upp till bågen, och planer, sektioner, fasader, 3D-förhandsvisningen och IFC visar det så. Stilen **Välvd båge** ställer direkt in en segmentbåge med en sidohängd båge.

![En välvd båge: en sidohängd båge som följer en segmentbåge, utan tvärpost under](shots/joinery-arched-casement.webp)

För en sparad **fönstertyp** öppnar **Rita kontur…** (under **Form** i konfiguratorn) typens fasadvy på ett ritbord: sedd utifrån, med dess nederkant på bröstningslinjen, den aktuella konturen som en sluten polylinje och karmens innerlinje streckad. Rita en sluten kontur (en polylinje, en cirkel, en ellips, eller linjer och bågar som möts ände mot ände; hjälplinjer får ligga kvar) och välj **Slutför skiss**. Typen antar den konturen i ett ångringssteg: dess bredd och höjd blir konturens ytterram, en karm följer den hela vägen runt och ett fast glasfält sitter inuti. Varje fönster av typen följer med, och listan **Form** säger då **Ritad kontur**. Att rita en rektangel ger tillbaka rektangeln. Dörrar behåller rektangeln och formerna för överstycket. Rutnätet för formuläret behåller standardsättet.

![Ritbordet för en fönsterkontur ritad i konfiguratorn](shots/joinery-outline-board.webp)

![Fönster med den konturen i 3D](shots/joinery-outline-3d.webp)

### Utan karm

**Utan karm (bladen bär sin egen)** skapar en dörr utan karm runt sin öppning: dess dörrblad fyller öppningen från sida till sida och från golvet till överkanten, utan karmben, karmöverstycke eller tröskel, där varje glasat blad ramas in av egna sidostycken och tvärstycken runt sitt glas (som Revits entrédörrar i utfackningsväggar). Karmens djup och läge tvärs över väggen behålls som platsen där bladen står. Det kräver en rektangel av dörrblad i en rad som möts utan mittpost emellan dem (ett blad eller en pardörr); ett fast fält, en fönsterbåge, ett format överstycke eller en karmprofil avvisas med uppgift om varför. **Spalt mellan bladen** och **Blad över karmen** (under 0, ett spel mot öppningens sidor) fungerar som för alla dörrar. En pardörr av ramade blad i en utfackningsväggs ruta som tas emot från Speckle kommer in på detta sätt, mätt efter sina blad, sitt glas och deras form.

![En ny dörr med Utan karm ikryssad i konfiguratorn](shots/joinery-no-frame.webp)

### Ramlöst glas

**Ramlöst glas** skapar en dörr eller ett fönster av enbart härdat glas, utan karm och utan båge; stilen **Ramlöst glas** ställer in det direkt, med ett blad på pivågångjärn. För en dörr anger **Infästning** vad som håller ett blad: **Pivå- och hörnbeslag** (en golvjäder och en övre pivåtapp, ett beslag i varje hörn på gångjärnssidan och ett låsbeslag längst ner mittemot) eller **Glasgångjärn** (två, tre på ett blad högre än 2,30 m, klämda på glaset och fästa i smygen eller rutan bredvid), eller **Ingen (beslag ej modellerade)**: enbart glaset och dess handtag, inga beslag, u-profiler eller skenor, så som en modell som utelämnar dem har det (en glasdörr från Revit mottagen via Speckle kommer in på det sättet). **Glastjocklek** är 6 till 25 mm (12 mm som standard), **Spalt runt glaset** är spelet mot öppningen och mellan fälten, **Spalt under bladet** det ovanför golvet. Ett blad svänger, pendlar åt båda hållen eller skjuts; ett fält bredvid eller ovanför det är fast, stående i en u-profil på golvet och under överkanten. Ett skjutblad hänger i en skena tvärs över överkanten, framför de fasta fälten mot rummet, och löper 50 mm förbi dem, som på en glasvägg eller en duschskärm. Handtaget är ett draghandtag på båda sidor om du inte väljer ett annat. Ett ramlöst fönster är fast glasning. Planer ritar ett öppet blad som dess glas, fasader ritar beslagen och skenan; i IFC har typen ingen infodring (dess tjocklek är glasets).

![En ramlös glasdörr på pivå med hörnbeslag, i konfiguratorn](shots/joinery-frameless-door.webp)

**Golvfjäder (golvgångjärn)** hänger ett svängande blad på en golvfjäder infälld i golvet under dess pivå, med en övre pivåtapp och ett hörnbeslag över den; **Ny ramlös dörr på golvfjäder** skapar en sådan (1000 × 2100, dubbelslående, uppställd vid 90°). **Golvfjäder** väljer modell efter det tyngsta och bredaste blad den bär och dess stängningskraft (EN 1154); **Automatisk (den lättaste som bär bladet)** väljer åt dig (12 mm glas väger 30 kg/m²), och en modell som är för klen för bladet avvisas. **Öppningsfunktion** är **Enkelslående** eller **Dubbelslående (pendlar åt båda hållen)**, med båda slagbågarna ritade i plan; **Pivå från kanten** är 55 mm som standard (30 till 150 mm); **Nedre beslag** är ett **Nedre hörnbeslag** eller en **Hälskena**; **Uppställningsläge** är inget, 80°, 90°, 105° eller 120°. Golvfjäderns låda ligger under golvbeläggningen: planer ritar dess täckplatta och vrider bladet kring sin pivå, fasader ritar lådan streckad och pivåns axel. Dörrförteckningen namnger upphängningen, och IFC skriver den i uppsättningen `Lapin_FloorSpring` (modellen, bladets vikt, pivåns förskjutning, beslagen, uppställningsvinkeln). Modellerna är riktvärden: kontrollera tillverkarens data.

![En ramlös glasdörr på golvfjäder, dubbelslående, med hälskena, i konfiguratorn](shots/joinery-floor-spring.webp)

**Spröjs** delar in rutorna: **Rutnät (kolonialstil)** med antal rutor på bredden och höjden, **Prärie** med spröjs nära kanterna, eller ett **Rombiskt spröjsnät**.

På fasaden kan ett fönster förutom omfattningen ha en **Slutsten**, ett **Krön över öppningen** (en **Kornisch**, en **Gavel (fronton)**, en **Segmentfronton** eller en **Kranslist** som följer ett välvt överstycke) och ett **Bröstningsfält under bänken** med dess konsoler.

**Använd en stil…** ställer in form, spröjs och ornament på en gång: Modern, Klassisk, Georgiansk, Viktoriansk, Romansk, Barock, Gotisk, Tudor, Prärie, Traditionell eller ett runt fönster. Allt den ställer in förblir redigerbart. Väljaren visar sedan den stil typen har; så snart du ändrar något som stilen ställt in står det *Georgiansk (ändrad)*, och om du väljer stilen igen tillämpas den på nytt.

![Ett barockfönster: en rundbåge med solstråle, slutsten och segmentfronton](shots/joinery-styles.webp)

![Välvda fönster i 3D](shots/window-styles-3d.webp)

### Garageportar

**Ny garageport** skapar en takskjutport, 2400 × 2100, den typ som en isolerad sektionsport av stål är. Under **Garageport** gör **Typ** den till en **Takskjutport** (horisontella sektioner som löper uppåt och bakåt under taket på två skenor), en **Rullport** (en matta av lameller som rullas upp på en vals i en låda över överkanten), en **Vipport** (ett blad som tippas uppåt) eller en **Sidogående takskjutport** som löper åt vänster eller åt höger (vertikala sektioner som löper runt hörnet längs en sidovägg). **Vanligt mått** erbjuder Australiens 2400, 2700, 3000, 4800 och 5400 × 2100 samt Europas 2375 × 2000 och 2500, 3000 och 5000 × 2125; valfritt annat mått skrivs in i **Bredd** och **Höjd**. **Yta** är **Räfflad**, **Slät**, **V-spår** eller ett **Glasat toppfält**; **Sektioner** beräknas från portens höjd (cirka 610 mm vardera) om du inte anger ett antal. En takskjutport har ett **Skensystem** (**Standard**, **Låg överhöjd** eller **Hög lyft** som först går upp en **Extra lyft**) och kan ha en **Gångdörr** (600 till 1200 mm bred, till vänster, i mitten eller till höger sett inifrån); en rullports **Rullåda** sitter **Inuti** eller **Utanpå**; en vipports **Mekanism** är **Utåtgående (Canopy)** (en del av den sticker ut när den är öppen) eller **Inåtgående (Retractable)** (den löper in på skenor). **Överhöjd ovanför öppningen**, **Djup inåt (Backroom)** (hur långt in i garaget den når från väggen) och **Sidoutrymme** beräknas från typen; skriv in tillverkarens egna värden, så återställer **Auto** de beräknade. **Skenor i 3D** visar eller döljer skenornas kroppar.

En garageport hänger bakom sin öppning: karmens innerkant mot väggens invändiga ytskikt (**Läge i väggen** → **Från det invändiga ytskiktet**). Planer ritar den som CAD-bibliotek gör: portbladet i öppningen, och streckat ovanför en takskjutports två skenor bakåt med porten öppen under taket, en rullports låda, en vipports öppna blad, eller en sidogående ports skena runt hörnet och porten parkerad längs sidoväggen. Fasader ritar sektionsfogarna, räfflorna, fönstren och gångdörren; sektioner ritar portbladet skuret och skenorna sedda i vy. Dörrförteckningen namnger funktionen och, på raden Upphängning, sektioner, yta, skena eller låda samt det utrymme porten kräver; mängderna lägger till uppsättningen `Lapin_GarageDoor` (portbladets area, sektionerna, överhöjd, djup inåt och sidoutrymme). I IFC är det ett `IfcDoor` vars `OperationType` är den bästa respektive schema har: `ROLLINGUP` för en rullport i båda; `LIFTING_HORIZONTAL` för en takskjut- eller vipport i IFC4X3, `USERDEFINED` med `SECTIONAL_OVERHEAD` eller `UP_AND_OVER` i IFC4; `USERDEFINED` med `SECTIONAL_SIDE_LEFT` eller `…_RIGHT` för en sidogående. Lapin läser tillbaka sin egen fil hel, och en främmande fils rull- eller lyftport som en garageport. **Ny slagport för garage** skapar ett par dörrblad i garagestorlek (2400 × 2100) som möts falsat. Storlekarna och frigångsmåtten är riktvärden: kontrollera tillverkarens.

![En takskjutport, 2700 × 2100 med gångdörr, i konfiguratorn](shots/joinery-garage-door.webp)

![Garageporten i plan: skenorna streckade bakåt i utrymmet](shots/garage-door-plan.webp)

![Takskjutporten i 3D](shots/garage-door-3d.webp)

### Lamellfönster (jalusifönster)

**Nytt lamellfönster** skapar ett fönster med ett lamellfält, 600 × 1200: glaslameller 152 mm breda som överlappar 12 mm, i en aluminiumkarm, visade stängda. Vilket fält som helst i vilket fönster som helst kan vara ett lamellfält: under **Öppnas** innehåller gruppen **Lameller** både **Lamellfönster (jalusi)** (lamellerna vrids tillsammans med spak eller vev) och **Fast lamellgaller** (ett ventilationsfält), så ett lamellfält kan sitta under ett fast ljus, bredvid en fönsterbåge eller två bredvid varandra. Under **Lameller**: **Lameller** (**Glas**, **Aluminium** eller **Trä**), **Lamellbredd** (102, 127 och 152 mm är tillverkarnas vanliga), **Lamelltjocklek** (6 mm glas, 12 mm aluminium, 18 mm trä om inget skrivs in), **Överlapp** i stängt läge, **Antal lameller** (tomt: så många som får plats med bredden minus överlappet; inskrivet: fördelade över fältet, där överlappet följer), **Vinkel** (lamellerna som typen visar dem, 0° stängda) och **Största vinkel** (85° om inget skrivs in), samt **Manöverdon** (en spak till vänster eller till höger sett inifrån, en vev nertill, eller inget). Under dem anger motorn hur många lameller som får plats, deras delning och den fria ventilationsarean; en glaslamell längre än 1 m (1,5 m för aluminium eller trä) får en anmärkning: en mittpost kortar av den. **Lamellmaterial** namnger lamellernas material (glaslameller är annars typens glas). Värdena är riktvärden: kontrollera tillverkarens.

Lamellerna byggs av samma kod överallt: i 3D och i konfiguratorns förhandsvisning är varje lamell sitt verkliga tvärsnitt i sin vinkel mellan två hållare, och stängda överlappar de varandra som takpannor (den övre lamellens nederkant utanför den undres överkant, så att regn rinner av utåt). Planer vid LOD 300 skär den lamell som planens snitthöjd korsar genom sitt verkliga tvärsnitt (tunt för glas), vid LOD 200 fram- och bakkanten av lamellernas svep; fasader ritar jalusisymbolen, en linje vid varje lamells kant mellan hållarna; sektioner ritar varje lamell skuren i sin vinkel. Förteckningen namnger funktionen **lamell** och, på raden Upphängning, lamellerna (hur många, av vad, hur breda) och den största vinkeln; mängderna lägger till uppsättningen `Lapin_Louvre` (antal lameller, lamellängd, totallängd och area, fri ventilationsarea vid största vinkeln och vid den visade vinkeln). Klassificeringen är **W-73 Lamellfönster**. I IFC är det ett `IfcWindow` vars lamellfält är `OTHEROPERATION` (IFC har ingen lamellterm); `Lapin_Joinery` anger `LOUVRE` eller `LOUVREFIXED` per fält och lamellernas inställningar, lamellerna är komponenten `Blade` i dess materialuppsättning, och Lapin läser tillbaka sin egen fil hel.

För en fasad av vridna fenor snarare än ett fönster vrider en utfackningsväggtyps **Mittpostprofil: läge** (i **Utfackningsväggar…**) dess mittposter med en **Rotation**, även släta sådana; **Profiler…** vrider utvalda profiler. Solskyddet **Lameller (brise-soleil)** förblir det fasta lamellgallret utanför ett fönster.

![Ett lamellfönster i konfiguratorn: glaslameller i 45°](shots/joinery-louvre-window.webp)

![Lamellfönstret i 3D](shots/louvre-window-3d.webp)

### Burspråk, bågfönster och lådburspråk

En fönstertyp kan skjuta ut från sin vägg. I konfiguratorn gör **Skjuter ut** den till ett **Burspråk** (ett mittparti och två sidor i vinkel mot väggen), ett **Bågfönster** (lika breda fält på en cirkelbåge) eller ett **Lådburspråk** (sidor vinkelräta mot väggen), och **Nytt burspråk** skapar en ny typ som ett 45° burspråk. Fönstret fyller fortfarande en öppning i väggen, lika brett och högt som typen: det placeras, flyttas, kopieras, vänds, numreras och förtecknas som vilket fönster som helst. **Arkitektur → Öppning** inställt på **Burspråk** (<kbd>BW</kbd>) sätter in ett i väggen du klickar på: den typ som valts i konfiguratorn när den skjuter ut, annars projektets första burspråk, annars ett 45° burspråk.

Rutnätets kolumner är dess sidor. Ett burspråks och ett lådburspråks första och sista kolumn är dess sidor och kolumnerna däremellan dess mittparti; ett bågfönster har en sida per kolumn, där deras bredder delar på bågen. Varje fält öppnas så som dess **Öppnas** anger, så ett burspråk kan ha öppningsbara sidor och ett fast mittparti. Därefter:

- **Utsprång**, från väggens utsida till karmarnas utsida, och för ett burspråk vinkeln **Sidor mot väggen** (15° till 90°);
- **Sidor**: ett lådburspråks sidor glasade eller täta, med sitt material;
- **Sittbänk invändigt**: skivan vid bröstningen, hur långt den löper in i rummet, dess material;
- **Fönsterbleck utvändigt** under sidorna;
- **Botten**: ingen (hängande på väggen), **väggar ner till golvet**, **en utkragande platta**, eller **en platta på konsoler**, med dess tjocklek, hur långt den sticker ut förbi sidorna och dess material;
- **Överbyggnad**: ett **valmat**, **pulpet-** eller **platt tak**, eller en **platta**, dess tjocklek vid takfot, utsprång, lutning och material, samt en **plåtanslutning mot väggen**.

Karmar, bågar, glas och handtag är typens, så dess material och handtag gäller på varje sida. **Burspråksstil** ställer in allt på en gång: ett 45° eller flackt 30° burspråk, ett brutet burspråk ner till golvet, ett bågfönster med fem eller fyra fält, ett lådburspråk med glasade eller täta sidor, en karnap på konsoler. Precis som **Använd en stil…** visar väljaren vilken burspråksstil fönstret har, *(ändrad)* så snart du ändrar något som den ställt in. **Spara som burspråksstil…** sparar det du konfigurerat som en stil i projektet, som erbjuds bredvid Lapins; byt namn på den eller ta bort den i listan under fälten.

I en planvy skärs sidorna, sittbänken, blecket och botten ritas under snittet och taket streckat ovanför; fasader, sektioner och 3D visar hela kroppen. Fönsterförteckningen har ett kort för typen, med sidorna utbredda, med en rad för **Utskjutande** (variant, utsprång, sidor); dess area är de glasade sidornas och dess detaljer mäter taket, sittbänken och botten. I IFC är det ett `IfcWindow` med en användardefinierad indelning (*Bay 45°, projection 600, 3 faces, 4 panels*) vars kropp är hela burspråket, med dess fält listade sida för sida; Lapin läser tillbaka burspråket därifrån.

![Ett bågfönster i konfiguratorn](shots/bay-configurator.webp)

![Burspråk, bågfönster, lådburspråk och karnap i plan](shots/bay-plan.webp)

![Burspråk, bågfönster, lådburspråk och karnap i 3D](shots/bay-3d.webp)

### Handtag och trycken

**Handtag** väljer typens handtag: ett **Trycke**, en **Knopp**, ett **Draghandtag** eller ett **Fönsterhandtag**, eller **Inget**. Som standard har en dörr ett trycke och ett fönster ett fönsterhandtag. En dörr har sitt trycke på båda sidor, på den **Handtagshöjd** du ställer in; **Handtagsfärg** ställer in färgen. Handtag syns i 3D, i sektioner och fasader, samt i konfiguratorns ritningar när **Beslag** är ikryssat.

### Karmläge och fönsterbänkar

**Läge i väggen** anger var karmen sitter tvärs över väggen som ett värde, inte bara centrerad: välj **Från det utvändiga ytskiktet**, **Från kärnan** eller **Från väggens mitt**, samt **Indragning**, hur långt karmens utsida sitter bakom den referensen (från mitten, hur långt karmens mitt sitter). *Från det utvändiga ytskiktet* och 50 mm sätter karmen 50 mm bakom putsen. Karmen, smygarna, fönsterbänkarna och öppningssymbolerna flyttar med den, i planer, sektioner, 3D och IFC. En typ som skapats utan ett läge förblir **Centrerad i väggen**. I egenskapspanelen har en dörr eller ett fönster **Karm i väggen** för att få ett eget läge (**Som typen** återställer det) och **Indragning** för sitt avstånd.

![Konfiguratorn med karmen indragen 50 mm från det utvändiga ytskiktet](shots/joinery-position.webp)

En fönsterbänks eller ett blecks djup anges på ett av två sätt, under **Djup mätt från**: **Väggens yta** (standard) tar **Utsprång**, hur långt bänken eller blecket sticker ut förbi väggens yta, så en fönstertyp passar väggar av valfri tjocklek (40 mm utsprång i en 300 mm och i en 400 mm vägg); **Karmen** tar **Djup**, bänkens eller bleckets totala djup från karmens yta, lika i varje vägg (en bänk köpt i fast mått). Ett djup som stannar innanför fasaden slutar där. En typ med de enkla skivorna visar deras djup från karmen, så att redigering av ett fält håller bänken där den är.

**Utvändigt fönsterbleck** har en **Lutning** i grader (5° som start; 15° för ett plåtbleck). Ett lutande bleck faller utåt från karmen och tar bort allt ovanför det ur väggen: putsen, kärnan och den invändiga putsen skärs efter dess lutande översida, i 3D, i sektioner och fasader samt i mängderna.

**Etikettering och förteckning av bänkar och bleck.** Ett fönsters invändiga bänk och utvändiga bleck (dess detaljerade bänkar/bleck, annars typens enkla skivor) förblir en del av fönstret och kan etiketteras och listas för sig, till fönsterbänksleverantören:

- **Arkitektur → Fönsterbänksförteckning** skapar en fältförteckning från den medföljande mallen **Fönsterbänkar**: en rad för varje sorts bänk/bleck (sida, material, längd, djup tvärs över väggen, tjocklek, lutning), antal, fönstrens littera, totallängd och area. **Konfigurera…** ändrar den som vilken fältförteckning som helst; dess rader är **Fönsterbänkar**-delarna (**Rader** i redigeraren), var och en med sina fält: **sillSide**, **sillMaterial**, **sillLength**, **sillDepth**, **sillProjection** (förbi väggens yta), **sillThickness**, **sillOverhang** (förbi varje smyg), **sillSlope**, **sillArea**, **sillCount**.
- **Anteckna → Etikett** på en bänk eller ett bleck: klicka på bänken i en plan eller sektion, eller välj **Ett fönsters invändiga fönsterbänk** eller **Ett fönsters utvändiga fönsterbleck** i etikettverktygets fält och klicka på fönstret. Etiketten beskriver bänken/blecket med några ord (*Utvändigt fönsterbleck 1260 × 120 · Granit*), dess hänvisningslinje pekar mot bänken, och **Visar** eller **Text** i dess egenskaper läser bänkens fält (`{sillMaterial}`, `{sillLength}`) såväl som fönstrets (`{mark}`). Dess egenskaper namnger **Etiketterad del**.
- Ett fönsters egna fält läser också dess bänkar/bleck, för dess etiketter och förteckningar: **sillInteriorMaterial**, **sillInteriorLength**, **sillInteriorDepth**, **sillInteriorThickness** och motsvarande för **sillExterior…** (längder i millimeter).

I IFC förblir fönsterbänkarna inuti fönstret, som tidigare: dess kropp, deras längder i dess mängder (`SillInsideLength`, `SillOutsideLength`) och dess skivmaterial. IFC4 har inget element avsett för en fönsterbänk (`IfcCovering`:s typer har ingen), och att skriva dem som egna element skulle ge dem dubbelt i ett program som läser tillbaka filen.

![Fönsterbänksförteckningen: varje sort, antal och fönster](shots/window-sill-schedule.webp)

### Öppningsanslutningar: väggens skikt vid smygar och överkant

Som standard avslutas en dörrs eller ett fönsters smyg så som dess typ anger (smyginfodringarna: respektive sidas yttersta väggskikt, upp till 25 mm, eller ett eget material). En **öppningsanslutning** anger i stället vad vart och ett av väggens skikt gör vid öppningen, skikt för skikt, på utsidan och insidan. **Arkitektur → Typer av byggnadsdelar → Öppningsanslutningar** listar Lapins anslutningar (riktvärden: **Väggytskikt (Lapin)**, som bygger det standarden bygger, **ETICS, isolering över karm**, **ETICS, isoleringsomslag**, **Synlig utsida, puts insida**) och projektets egna. På varje sida räknas skikten från den ytan (1 är det yttersta skiktet med tjocklek), så en anslutning passar alla väggtyper som är uppbyggda på samma sätt:

- **Omslag** med en tjocklek: skiktet viker in i smygen och klär, fram till karmens yta, ändarna på de skikt som ligger mellan det och karmen, vilka dras tillbaka med dess tjocklek. Ett omslag kan vara tunnare än sitt skikt (150 mm isolering, ett 30 mm omslag). Omslag nästlas utifrån och in: putsens omslag omsluter änden av isoleringens omslag eller överlapp.
- **Överlapp över karm** med ett avstånd: skiktet går förbi öppningens kant, över karmens yta (utvändig isolering över en karm ställd på kärnan: ställ karmen **Från kärnan**, under **Karm i väggen**). Endast ett skikt som helt ligger utanför karmens yta kan göra detta.
- **I liv**, samt varje skikt som inte nämns: skärs vid öppningen.

Ett värde är en längd i millimeter, eller en formel i meter som börjar med = (`= min(0.025, layer.thickness)`), som kan läsa `layer.thickness`, `wall.thickness`, `frame.depth` och `frame.offset`. **Spara som ny** kopierar en av Lapins anslutningar för att ändra den; en ändrad anslutning ändrar varje dörr och fönster som använder den.

Ge en anslutning till en väggtyp (**Öppningarnas anslutning** i Väggtyper: varje dörr och fönster i dess väggar), eller till en dörr eller ett fönster (**Anslutning** i dess Egenskaper, flera samtidigt; tomt lämnar tillbaka den till sin väggtyp). En dörrs eller ett fönsters egen anslutning vinner; en väggtyps anslutning når bara dörrar och fönster vars typ avslutar smygen utifrån väggen (inte **material** eller **ingen**, vilket element från en IFC-import har). Delarna blir delar av dörren eller fönstret, var och en i sitt skikts material (**Smyg (utsida)**, **Smyg (insida)**), så 3D, planer, sektioner, mängder och IFC visar dem, och väggens skikt skärs tillbaka där de klär dem; väggens IFC-skiktuppsättning ändras inte och anslutningen går till IFC i dörrens eller fönstrets avsikt. En regel som inte kan byggas (ett överlapp av ett skikt bakom karmen, ett skikt som väggen inte har) lämnas i liv och panelen Problem anger varför. Reglerna gäller smygarna, överkanten och, när den tilldelats en, underkanten; krökta väggar samt välvda eller runda öppningar behåller smygens standard tills vidare.

Dialogrutans **Förhandsvisning** visar anslutningen medan du redigerar den, byggd av motorn som ett placerat fönster: den vänstra smygen i plan (utsida nedåt), överkanten och underkanten i sektion (utsida åt vänster), på ett stycke av den väggtyp du väljer (projektets första som standard), med karmen från kärnan, utsidans ytskikt eller väggens mitt, med eller utan fönsterbänkar.

Under **Montagefog och anslag** kan en anslutning också ge **Montagefog** runt karmen (dess bredd och dess material vid namn, PU-skum om det lämnas tomt): hålet växer med den vid smygarna, överkanten och ett fönsters underkant medan karmen behåller sin storlek, fogen ritas och mäts i sitt material, och fönstrets mängder anger dess längd (**InstallationJointLength**, för fogskum eller drevremsa). Med en anslutning mäter fönstrets detaljer också sina delar per material (**RevealVolume Render**, **RevealVolume EPS**…) och totalt (**RevealVolume**). **Anslag (fals)** (ett djup och en bredd) låter kärnan framför karmen sticka ut så långt i öppningen på utsidan och skydda karmen; ställ karmen **Från kärnan**, indragen minst lika mycket som anslagets djup, annars säger panelen Problem att den saknar utrymme. I plan ritas aldrig väggens skikt inuti öppningen, vare sig under ett fönsterbleck eller inte, så inget av väggen syns under ett utvändigt fönsterbleck.

Varje kant av en dörr eller ett fönster kan också ha en egen anslutning: under **Anslutning** i dess Egenskaper finns **Vänster smyg**, **Höger smyg**, **Överkant** och **Underkant** (vänster och höger så som typen ritas, så de följer dörrens eller fönstrets hängning; markera flera för att ställa in alla). En kant som lämnas som **Som helheten** tar dörrens eller fönstrets anslutning, dess väggtyps, eller smygens standard. Underkanten är **Lämnad öppen** (inget klär bröstningens överkant, som tidigare) tills den får en anslutning; då klär dess omslag även bröstningen, och hörnen sluter mot smygarna. Där ett fönster har ett utvändigt fönsterbleck eller en invändig bänk hör den sidans underkant till bänken/blecket: en regel **Under bänken/blecket** på underkanten lägger i stället ett skikt under den (till exempel 30 mm av den utvändiga isoleringen under det utvändiga fönsterblecket), och väggen ger vika för den. En dörr har ingen underkant för bröstning: dess nederkant hör till tröskeln.

![Öppningsanslutningar: Lapins ETICS-anslutning, putsen inviken och isoleringen över karmen](shots/opening-closures-dialog.webp)

### Data: U-värde, brandklass, beslag

**Data…**, under typen i konfiguratorn (och i egenskapspanelen, för de markerade dörrarna och fönstren), öppnar en ruta med fritext: **U-värde**, **g-värde**, **Säkerhetsglas** (laminerat invändigt, härdat båda sidor…), **Brandklass** (EI 30, EI2 60-C5…) och **Beslag**; **Mer data** lägger till valfria egna uppgifter, som *Bastufönster* eller *Frostat glas*. Inget väljs från någon lista. En dörrs eller ett fönsters eget värde vinner över typens; ett tomt fält faller tillbaka på typens (visat gråtonat).

![Datarutan för en fönstertyp](shots/joinery-data.webp)

De utgör typens parametrar: dörr- och fönsterförteckningarna visar var och en som en rad, etiketter läser dem som `{U-value}`, `{g-value}`, `{Safety glass}`, `{Fire rating}` och `{Fittings}`, och IFC bevarar dem. Brandklassen är `FireRating` i `Pset_WindowCommon` eller `Pset_DoorCommon`; ett U-värde som kan läsas som ett tal (0,9 eller *0,9 W/m²K*) är även `ThermalTransmittance` där, med `GlazingAreaFraction` för ett fönster; resten ligger i uppsättningen `Lapin_Joinery`.

![Ett fönsters egna data i egenskapspanelen](shots/joinery-data-properties.webp)

### Parametrar

**Parametrar · i förteckningar**, längst ner i konfiguratorn, innehåller typens egna parametrar: **+ Brandklass** (bevaras i IFC:s `Pset_DoorCommon` eller `Pset_WindowCommon` som `FireRating`), **+ Tillverkare**, **+ Produktkod**, **+ Webbplats**, eller valfri parameter du namnger. Typens dörrar och fönster ärver dem, och var och en blir en rad i snickeriförteckningarna: se [Förteckningar och diagram](schedules.md).

### Dörr- och fönsterstilar: klassificering och plansymboler

**Arkitektur → Typer → Typer av byggnadsdelar → Dörr- & fönsterstilar** (eller **Stilar…** bredvid litteran i konfiguratorn) listar projektets dörr- och fönstertyper efter **Kategori** (dörr, fönster, parti, utfackningsvägg) och **Typ** (gångjärn och slagdörr, pivå, skjut, infälld skjut, vik, special, öppning för dörrar; fast, sidohängt, överkantshängt, underkantshängt, skjut, pivå, dubbelt skjut i höjdled, special, öppning för fönster). För den typ du väljer:

- **Klassificering**: dess kategori, typ, **Undertyp** (en kod som D-01 *Enkelslagdörr*, D-24 *Flerbladig skjutdörr*, W-12 *Dreh-kipp*) och **Manövrering** (manuell eller automatisk / motordriven). En typ som du inte har klassificerat beräknas utifrån sina fält (en dörr med ett slagblad är D-01, en garageport D-51, standardfönstret W-12), och följer med när de ändras. När du väl väljer ett fält blir klassificeringen typens egen: att ändra fälten senare ändrar den inte. **Beräkna utifrån fälten** återställer detta. Det som inte gäller för en typ visas inte: en dörröppning eller ett fast fönster har ingen manövrering, och konfiguratorn erbjuder för en typ med egen klassificering bara dess familjs fältfunktioner (en skjutdörrs blad, inga slagblad), samtidigt som den behåller dem som dess fält redan har.
- **Plansymboler**: Lapin ritar sin egen symbol på varje detaljeringsnivå. **Lägg till plansymbol** anger en av dina sparade symboler (**Lapins symbol** för ingen) och de nivåer den gäller för: **LOD 100**, **LOD 200**, **LOD 300+** (300 står även för 350 och 400). En vy på den nivån ritar din symbol vid varje dörr eller fönster av typen, i öppningens mitt på väggens centrumlinje, med symbolens ovansida åt det håll dörren öppnas, speglad med elementets hängning och sida; **Anpassa till bredd** sträcker den längs väggen till öppningen. Inget modelleras om: ställ in en vys detaljeringsnivå (Vy → Vyinställningar, eller överst i Synlighet / Grafik) så växlar dess planer. En symbol som du tar bort lämnar Lapins i sitt ställe.
- Förhandsvisningen ritar den plan som motorn skapar vid LOD 100, 200 och 300 så som typen är sparad.

**Verkställ** sparar klassificeringen och symbolerna i ett ångringssteg; **Redigera geometri…** öppnar typen i konfiguratorn.

**Klassificeringen och fälten.** Planen och 3D ritar alltid typens fält, aldrig dess kod. När koden eller typen du valt inte stämmer med vad fälten bildar (D-02 *Pardörr* på en typ med ett blad, ett fast fönster vars båge öppnas) anger dialogrutan det i en orange anmärkning, **Fälten bildar** bredvid **Vald**, och listan markerar typen med ett varningstecken; inget ändras. Du väljer åt vilket håll du vill gå:

- **Tillämpa dess geometri** bygger om typens fält till den valda koden, i ett ångringssteg: D-02 ger två lika blad som möts i mitten med sina slagbågar, över typens bredd. Storleken, karmen, detaljerna, beslagen, materialen, plansymbolerna och klassificeringen behålls, och varje dörr eller fönster av typen byggs om, precis som efter varje typändring. En dörr behåller sin hängning och sitt blads fyllning, och ett överljus över bladen behålls som ett fält över dem; sidoljus försvinner. Detta erbjuds för koder med entydig geometri: dörrar D-01, D-02, D-20, D-40, D-41; fönster W-01, W-10, W-11, W-12, W-20, W-30, W-40, W-50, W-51, W-60, W-61. Övriga koder lämnar ett val (hur ojämn en halv-och-hel pardörr är, hur många blad som skjuts eller viks, var ett fast ljus sitter, en karuselldörrs eller garageports inställningar), så dialogrutan anger *Denna kod har ingen entydig geometri att tillämpa*: rita den med **Redigera geometri…**.
- **Beräkna utifrån fälten** går åt andra hållet: klassificeringen följer fälten igen.

Enbart glasning är ingen avvikelse (två glasade lika blad är fortfarande en D-02), och koder som fälten inte kan skilja åt (en centrumpivå, en karuselldörr, ett parti) kontrolleras enbart mot sin familjs fält.

Dialogrutan behåller samma storlek oavsett vad du väljer: listan över typer, formuläret och förhandsvisningen rullar var för sig i sin egen ruta.

![Dörr- och fönsterstilar: en dörr klassificerad D-05, dess plan vid LOD 100 ritad med användarens symbol](shots/joinery-style-manager.webp)

I IFC bär en typ som du klassificerat `Category`, `Family`, `ClassificationCode` och `OperationMode` i `Lapin_Joinery`, och dess dörrar och fönster bär `HasDrive` i `Pset_DoorCommon` eller `Pset_WindowCommon` (sant när den är automatisk); en karuselldörr (D-50) skrivs med `OperationType` satt till `REVOLVING`. En typ som lämnats att beräknas exporteras som tidigare.

## Solskydd

**Arkitektur → Solskydd** (<kbd>SN</kbd>) sätter ett solskydd på den dörr eller det fönster du klickar på: anpassat till öppningens storlek, förbi dess smygar, över dess överkant eller tvärs över den, och det följer fönstret när det flyttas. **Solskydd längs en fasad** tar två punkter: på en vägg löper det längs den väggens utsida, annars längs linjen ut åt höger. Fältet för båda verktygen väljer typ, eller en stil som en ny typ skapas från. Medan något av verktygen är aktivt visar **Egenskaper** vad som kommer att placeras före klicket, på samma sätt som ett vägg- eller bjälklagsverktyg gör: typen (eller stilen, med **Skapa typen nu**), typens parametrar (en ändring där går till typen, så alla solskydd av den följer med) och detta solskydds egna värden: **På andra ytan**, dess eget **Utsprång**, en jalusis eller persienns **Nedsänkt**, samt längs en fasad dess **Höjd**; **Typens värden** rensar dem, **Redigera typer…** öppnar typerna.

Varianterna:

- **Skärmtak**: en skiva, lameller eller glas, med sitt utsprång, tjocklek, lutning och en framkant, på konsoler, dragstag eller stolpar;
- **Vertikala fenor**: deras djup, tjocklek, delning och vinkel, med skenor upptill och nertill;
- **Lameller (brise-soleil)**: horisontella blad, plana, droppformade eller lådformade, deras djup, delning och vinkel, utanför väggen, mellan gavelplåtar;
- **Raster (egg-crate)**: horisontella och vertikala skivor tillsammans;
- **Perforerad skärm**: en plåt utanför väggen, med runda eller kvadratiska hål eller slitsar, deras storlek och delning;
- **Markis**: väv i lutning, kappa, kassett och vikarmar;
- **Pergola**: reglar, en bärlina, ribbor ovanpå och stolpar ner till golvet;
- **Utvändig persienn**: lameller, hur långt den är nedsänkt, kassett och styrskenor; dess lameller vrids upp till 90°, stängda. Ett negativt värde på **Utanför väggen (negativt: in i smygen)** sätter den i smygen, mellan smygkanterna, med kassetten överst i öppningen;
- **Rulljalusi**: en kassett, en jalusimatta av lameller (PVC eller aluminium) i sina styrskenor och en bottenlist. **Kassett** anger var kassetten sitter: **Monoblock (över fönstret, i väggen)**, den vanliga i nybyggnad, en isolerad låda ovanpå fönsterkarmen inuti väggens tjocklek, bakom överliggaren och fasadens ytskikt; väggens öppning växer med kassettens höjd, fönstret står kvar där det stod och överliggaren går över kassetten; **På fasaden**, kantig eller rundad, över öppningen, med sina skenor bredvid smygarna (för ett befintligt fönster); **I smygen**, överst i öppningen. Dess kassetthöjd och -djup, hur långt den är indragen i smygen, skenornas bredd och djup, lamellernas höjd och tjocklek, bottenlisten, kassettens U-värde och ljudreduktion Rw (riktvärden: ange din tillverkares), samt materialen för matta, kassett och skenor. En monoblock-kassett som sitter indragen i smygen har väggen framför sig (**Vägg framför kassetten**, påslagen som standard): över kassettens höjd löper väggens yttre skikt vidare tvärs över öppningen så djupt som kassetten är indragen och sluter nischen, så att utifrån bara lamellerna och styrskenorna syns: fasadens ytskikt, och även teglet när kassetten sitter djupare än ytskiktet. Planer skär genom kassetten, och sektioner, 3D, väggens ytor och dess mängder visar allt; bocka av den för att lämna nischen öppen. Under den täckningen viker fasadens ytskikt in, från ytan bakåt till kassettens framsida, precis som fönstrets smyg gör vid ett överstycke (**Ytskikt invikt under kassetten**, påslagen som standard: kassettens framsida är bara en inspektionslucka); bocka av den för att lämna täckningens undersida bar. Smygen löper aldrig in i kassetten, och en kassett utan vägg framför sig har inget ytskikt vid överkanten på sin sida.

**Solskyddstyper** (under Typer) redigerar en typ: dess variant och varje parameter, dess material, bredvid ritningen av den utifrån, i sektion och i plan. Ändringar väntar i dialogrutan tills **Spara typ** (ett ångringssteg; alla solskydd av typen följer med), precis som i **Bjälklagstyper**; om du lämnar en typ eller dialogrutan med osparade ändringar frågar programmet först. Bredvid finns **Duplicera** och pilarna som flyttar typen i sin lista, **Spara i bibliotek** (ett typpaket för andra projekt), **Ta bort typ** (nekas så länge solskydd använder den) och **Rita med den** (solskyddsverktygen placerar den från och med nu). En ny typ startar från en stil: ett skärmtak i betong, ett skärmtak i trä på konsoler, ett skärmtak i glas på dragstag, ett lamellskärmtak, en tegelklädd huv, en brise-soleil, vertikala fenor, ett betongraster, en perforerad Corten-skärm, en tygmarkis, en träpergola, en utvändig persienn, en rulljalusi med monoblock-kassett, på fasaden eller i smygen; **Spara som stil…** sparar en typ som en stil i projektet.

![Ett skärmtaks egenskaper efter middagshjälpen](shots/sunshade-properties.webp)

När ett solskydd är markerat visar det sin typ, vad det sitter på och sitt eget **Utsprång** (tomt: typens). En rulljalusi eller persienn visar **Nedsänkt**: 0 uppe (öppen), 1 nere (stängd), allt däremellan delvis nedsänkt, enbart för detta solskydd; **Upp** och **Ner** ställer in det direkt, **Typens läge** ger tillbaka det till typen, vars **Nedsänkt (0–1)** alla exemplar följer. **Full skugga vid middag, 21 juni** räknar ut, för ett skärmtak, en markis eller en pergola över ett fönster, hur långt det måste skjuta ut för att hela fönstret ska ligga i skugga när solen står som högst på den längsta dagen, på projektets plats (**Hantera → Plats**; Bukarest tills en plats angetts), och ställer in det. På en sydfasad vid 45° N står solen 68,4° högt då: ett 1,5 m högt fönster under ett skärmtak 150 mm över dess överkant behöver 650 mm. Dess grepp drar dess ändar längs väggen eller linjen samt dess utsprång.

![Solskyddstyperna: lameller, utifrån, i sektion och i plan](shots/sunshade-types.webp)

Planer ritar ett solskydd ovanför snitthöjden streckat, ett som korsar snittet skuret (fenor, en skärm) och ett under snittet sett i vy; fasader, sektioner och 3D visar dess kropp, med skrafferingen för dess material, och det kastar sin skugga med resten (**Visa → Sol och skuggor**). **Solskyddsförteckning** listar dem per typ med var de sitter, deras längd och utsprång, hur många och den area de skuggar; deras mängder (längd, utsprång, area, volym) tar kostnadsartiklarna för sin typ. **Rulljalusiförteckning** listar rulljalusierna per typ och storlek, med deras kassett, fönstren de sitter på, hur många, kassettens längd, mattans area (mellan skenorna, ner till fönsterblecket), styrskenornas längd och kassettens U-värde; ett fönsters eller en dörrs fält **Rulljalusi** namnger dess jalusi i snickeriförteckningarna. I IFC är de `IfcShadingDevice` av en `IfcShadingDeviceType`: en markis `AWNING`, en utvändig persienn `JALOUSIE`, en rulljalusi `SHUTTER` (skriven över sina delar, kassetten, mattan, styrskenorna och bottenlisten, med kassetten och dess U-värde och Rw i `Lapin_RollerShutterBox`), lameller `LOUVER` i IFC 4.3 (användardefinierat i IFC4), övriga användardefinierade (Canopy, Fins, Egg-crate, Screen, Pergola); Lapin läser tillbaka dem som de var.

![Solskydd i plan](shots/sunshades-plan.webp)

![Ett skärmtak, lameller, fenor, en markis, en pergola och en persienn i 3D](shots/sunshades-3d.webp)

![Rulljalusier: en monoblock-kassett över fönstret i väggen, en kassett på fasaden, en kassett i smygen](shots/roller-shutters.webp)

## Etiketter i plan

**Anteckna → Dörr- & fönsteretiketter** sätter en märkning på varje dörr och fönster i en plan: en linje tvärs över väggen, litterat på utsidan, och mått och bröstningshöjd på insidan. För att ändra hur etiketterna ser ut, gå till **Hantera → Ritningsstandarder → Etiketter**.

### Mått som en etikett kan skriva

En märknings texter (**Text (utsida)**, **Insida**) läser dessa mått på dörren eller fönstret, i etikettypens enhet:

- `{width}`, `{height}`: dörrens eller fönstrets mått, som tidigare.
- `{openingWidth}`, `{openingHeight}`: väggöppningen, det hål dörren eller fönstret fyller (det hål en importerad fil skär runt den, där det skiljer sig).
- `{clearWidth}`, `{clearHeight}`: den fria öppningen inuti karmen, så som polska och tjeckiska ritningar anger den (dörr 800/1970). Bredden är bredden minus karmens bredd på båda smygarna; höjden är höjden minus karmöverstycket och, nertill, en dörrs tröskel eller ett fönsters bottenkarm. För ett välvt överstycke går höjden upp till innerkantens topp i mitten; ett runt fönster tar ringens insida. En 900 × 2100-dörr med en 60 mm karm och en 20 mm tröskel är 780 × 2020 fritt. Där den lokala regeln lämnar kvar tröskeln (den tjeckiska: hålet minus enbart karmen, 2050 med 50 mm karm är 2000) bockar du av **Hantera → Ritningsstandarder → Projekt → Dörrs fria höjd minus tröskeln**: samma dörr är då 780 × 2040, i etiketter, regler, förteckningar och formler på samma sätt. Ett fönsters bottenkarm dras av oavsett.
- `{sill}`: bröstningen över det den mäts från; `{sillFinished}`: över väggens färdiga golv, oavsett vad bröstningen mäts från.
- `{frameWidth}`, `{frameDepth}`: karmens synliga bredd (det som varje sidostycke och överstycket tar från öppningen) och dess djup tvärs över väggen. Ramlöst glas har ingen bredd (0) och är lika djupt som sitt glas. En formel drar av karmen från ett mått: `{= openingHeight - frameWidth}` skriver 2040 för en 2100-dörr med 60 mm karm.

Etikettypens **Enhet** är **mm**, **cm**, **dm**, **m**, **ft-in**, **in** eller **som projektet**. Decimeter skriver måtten så som nordiska ritningar anger dem: en 900 × 2100-dörr är *9×21*, ett 1000 × 1300-fönster *10×13*. Varje fönsters egen bröstning ryms i samma text: en **Insida** med `W{width}×{height}/{sillFinished}` i decimeter skriver *W10×13/8* för ett fönster vars bröstning är 800 mm över färdigt golv, och varje fönster av typen skriver sin egen bröstning.

En symbol ritad som märkningen läser dem också. Etikettregler läser dem i meter (`clearWidth < 0.8`). På andra ställen (rametiketter, texter, förteckningar, formler) är `clearWidth`, `clearHeight`, `openingWidth`, `openingHeight`, `sillFinished`, `frameWidth` och `frameDepth` beräknade fält i millimeter, som listas i fältväljarna.

### Inbyggda märkningar och bubbellayouten

Under **Hantera → Ritningsstandarder → Etiketter** lägger **+ Inbyggd märkning…** till en färdig märkning efter nationell praxis, som en egen etikettyp att ändra:

- **Dörrmärkning (polsk: bubbla, fri öppning)**: en linje från karmens mitt, 60 cm ut, till en 30 cm bubbla som rymmer litterat. Den fria bredden hamnar över linjen och den fria höjden under den, med bredden alltid överst oavsett åt vilket håll dörren vänder. Brandklassen (`{FireRating}`) hamnar vid karmens mitt, enbart på dörrar som har en sådan.
- **Fönstermärkning (polsk: bubbla, väggöppning, bröstning)**: samma linje, som dessutom fortsätter in i rummet till 10 cm förbi väggens invändiga yta. Väggöppningens bredd hamnar över linjen och dess höjd under den, och bröstningen över färdigt golv sitter vid linjens invändiga ände.
- **Dörrmärkning (tjeckisk: fri öppning 800/1970)**: den vanliga märkningen, med litterat på utsidan och det fria måttet i millimeter på insidan.

Välj typen i **Anteckna → Dörr- & fönsteretiketter**, eller via en etikettregel. Om du lägger till en igen skapas en numrerad kopia. De märkningar ett projekt startar med behåller sin form.

![Polska dörr- och fönstermärkningar: linjer från karmarna till bubblor med littera, fria mått och väggöppningsmått över och under dem, bröstningarna på insidan](shots/tag-bubble-markers.webp)

**Märkning…** bredvid en öppnings etikettyp ställer in dess layout: **linje tvärs över väggen** (den vanliga) eller **linje till en bubbla**. För en bubbla ställer den in texterna **Över linjen**, **Under linjen** och **Vid origo**, samt längderna i byggnadens centimeter (ritningen skalar dem): **Linjelängd**, **Förskjutning av linjens start** (ut ur byggnaden +, in i den −), **Linje inåt förbi väggen** (tomt: linjen börjar vid sitt origo), **Bubbeldiameter** (0: enbart litterat), **Textförskjutning vid origo** och **Inre textförskjutning**. **Text (utsida)** hamnar i bubblan och **Insida** vid linjens invändiga ände. Varje text behåller sina grepp i planen.

![Märkning… för den polska dörrmärkningen: bubbellayouten, dess texter och längder](shots/tag-marker-editor.webp)

### Redigera en märkning på skärmen

Varje märkning kan justeras för hand, del för del. Klicka på dess linje eller en av dess texter för att markera den: varje text har då ett fyrkantigt grepp (dra i det för att flytta texten) och ett runt bortom dess ände (dra i det för att vrida texten), och varje ände av linjen har ett grepp (dra i det för att förlänga eller korta av linjen; texten i den änden följer med). Ctrl/⌘-klicka på ett grepp för att återställa den delen som den var. Varje dragning är ett ångringssteg. När flera märkningar i samma plan är markerade ändrar en del som dras på en samma del på dem alla.

![En dörrs märkning markerad: ett grepp för varje text, dess vridgrepp, och ett i varje ände av linjen](shots/marker-grips.webp)

![Litterat flyttat och vridet, linjens yttre ände utdragen](shots/marker-edited.webp)

Ändringarna tillhör märkningen, och därmed den planen: samma dörr kan läggas upp annorlunda i en annan plan. De lagras längs och tvärs över väggen, så de följer dörren när den flyttas, vrids eller vänds till andra sidan. I märkningens egenskaper listar **Märkning** dess delar: skriv in en texts vridning i grader eller en ändes utsträckning i pappersmillimeter, återställ en del med ↺, eller alla med **Återställ etiketten**. Motorn ritar märkningarna som de redigerats, så ritningar, PDF och DXF skriver ut dem likadant.

![En märknings delar i dess egenskaper](shots/marker-properties.webp)

Huruvida texterna ligger tvärs över märkningens linje (längs väggen, som standard) eller längs med den ställs in för varje etikettyp under **Hantera → Ritningsstandarder → Etiketter**, kolumnen **Textriktning**: **vinkelrätt mot etikettlinjen** eller **längs etikettlinjen**. På båda sätten ritas de rättvända, aldrig upp och ner; även en text som vridits för hand hålls rättvänd.

![Dörrmärkningens texter längs etikettlinjen](shots/marker-along.webp)
