---
title: Sektioner, fasader och 3D
order: 70
summary: Skapa sektioner och fasader, öppna 3D-vyer och ställ in vad varje vy visar och hur.
---

Alla vyer finns i projektutforskaren, sorterade under sin disciplin: Arkitektur, Konstruktion eller Installationer. Dubbelklicka på en vy för att öppna den i en flik. En liten blå kvadrat före en vys namn anger att den är placerad på ett ritningsblad (hovra för att se vilket). I en lång utforskare högerklickar du i en öppen vy eller på dess flik och väljer **Hitta i projektutforskaren**: utforskaren fälls ut, öppnar vyns grupp, rullar fram till den och lyser upp den. **Placera på ritningsblad…** i samma meny lägger vyn på ett ritningsblad du väljer, eller på ett nytt (se Ritningsblad). En vy på ett ritningsblad kan inte raderas förrän den har tagits bort från ritningsbladet.

**Byta namn på en vy.** Högerklicka på dess rad i projektutforskaren och välj **Byt namn**, eller markera raden och tryck på **F2**: namnet blir ett redigeringsfält på plats. Enter behåller namnet, Esc lämnar det gamla, liksom att klicka utanför med tomt eller oförändrat namn. Det fungerar för varje plan, sektion, fasad, detaljvy, 3D-vy, ritningsblad och förteckning (ett ritningsblads nummer behålls, bara dess namn skrivs in); dubbelklicka på en vys flik för att byta namn på den där. Ett ångrasteg. Den inbyggda **3D** har ingen egen vy att byta namn på: högerklicka på den och välj **Spara som 3D-vy…** för att spara kameran som en vy och namnge den direkt. En nivås egen plan (Våning 1, Bottenvåning…) har ingen egen vy, så dess namn är nivåns: **Byt namn** på dess rad byter namn på nivån. Högerklicksmenyn innehåller också de två sätten att kopiera en vy (**Duplicera** och **Duplicera med detaljering**, som tar med mått, texter och linjeredigeringar); själva raden visar en kopieringsknapp.

![Projektutforskaren med en sektion och en fasad](shots/browser.webp)

Ovanför trädet har fliken **Projekt** en rad med sex knappar: **Alla | Modell | Vyer | Layouter | Publicera | Övrigt**. **Alla** är hela utforskaren och är det du ser tills du väljer något annat. **Modell** visar nivåerna och tomten; **Vyer** planerna, sektionerna, fasaderna, detaljvyerna och 3D-vyerna i varje uppsättning; **Layouter** ritningsbladen och förteckningarna; **Övrigt** dokumenten. **Publicera** har knapparna **Publicera…** och **Utgåva…** (samma som i Hantera). Valet döljer bara det som de övriga knapparna äger: ingenting flyttas, och Lapin kommer ihåg den knapp du använde senast. Piltangenterna flyttar mellan knapparna; hovra över en för att se vad den innehåller. Flikarna och denna rad stannar överst i utforskaren medan en lång lista rullar under dem.

## Sektioner

Välj **Vy → Sektion** (<kbd>SE</kbd>), eller klicka på **+** bredvid **Sektioner** i utforskaren. Rita sedan snittlinjen i en plan med två klick, och klicka en tredje gång på den sida sektionen tittar åt: efter det andra klicket visar pilar vid båda ändarna av linjen den sidan medan du flyttar pekaren. Sektionerna ritas från modellen och hålls uppdaterade när du ändrar den.

![Det tredje klicket: pilarna visar den sida sektionen kommer att titta åt](shots/section-direction.webp)

![Sektion A-A genom huset](shots/section-view.webp)

**Vänd riktning.** För att vända en sektion senare markerar du den i en plan och klickar på dess vändpil bredvid mitten av linjen, eller klickar på **Vänd riktning** i dess inställningar (**Vy → Vyinställningar**, eller dess egenskaper). Den tittar åt andra hållet från samma linje, dess ändmarkörer stannar där de var, och det är ett steg att ångra. En sektion som följer ett element tittar i elementets riktning och kan därför inte vändas; en sektion tvärs över en balk eller en pelare vänds på samma sätt.

En sektion behöver inte vara en enda rak linje. **Hoptagen sektion** (<kbd>SJ</kbd>) ritar den som en polylinje, klick efter klick, och <kbd>Enter</kbd> avslutar. Den ritas **projicerad** som standard, som i Revit: de delar som är parallella med den första snittar modellen och ser bara sin egen sträcka, sprången mellan dem snittar ingenting och lägger inte till någon bredd, och allt ritas i en enda bild längs den första delen, så en axelnätslinje eller en pelare står i sektionen exakt där den korsar i plan. En del inom 1° från den första räknas som parallell; varje annan del är ett språng, och där den löper i vinkel flyttar snittet från en parallell del till nästa vid dess mitt. Ställ in **Hoptagen** till **Utvecklad** i vyns inställningar för att i stället snitta längs varje del, även sprången, var och en med sikt enbart mellan sina egna ändar, ritade sida vid sida i sina verkliga längder med en tunn streckad linje som markerar varje språng (en linje som vänder tillbaka över sig själv ritas alltid utbredd). **Kurvad sektion** (<kbd>SV</kbd>) ritar en båge genom tre punkter (start, slut, en punkt på den) och rullar ut den på samma sätt, så att en krökt fasad läses i sin sanna längd. **Sektion längs** (<kbd>SA</kbd>) väljer ett element med en linje i plan, en väg eller en gångväg, ett dike, en stödmur, en vägg, en balk, en grundsula eller en ritad polylinje, och följer det så som det ser ut nu; den skriver ut längdmätningen längs nederkanten (0+020, varje tiondel av skalan, eller det steg du ställer in under **Stationer** i vyns inställningar). I planen är en sektions punkter grepp: dra i en, dra i mitten av ett stycke för att lägga till ett språng, Ctrl/⌘-klicka på en punkt för att ta bort den. Visad i 3D snittar en bruten eller utbredd sektion modellen längs sitt första stycke och lägger ut sin ritning stycke för stycke, vart och ett på sitt eget plan.

![En bruten sektion genom huset, projicerad: de två delarna parallella med den första snittar, språnget mellan dem snittar ingenting](shots/section-jogged.webp)

![Inställningarna för en bruten sektion: Bruten, projicerad eller utbredd](shots/section-jogged-setting.webp)

![Samma sektion utbredd: dess tre stycken sida vid sida, sprången markerade](shots/section-jogged-developed.webp)

Markera sektionen i utforskaren för att ställa in dess skala, djup, disciplin och stil i egenskapspanelen.

### Hur brett en sektion ser

En rak sektion är **begränsad till sina ändar**: den snittar och ser bara remsan mellan linjens två ändar, dess längd, över hela sitt djup. En lång terräng, en väg eller grannbyggnaden som sträcker sig förbi ändarna ritas inte där, så en 10 m-sektion genom en vägg är 10 m bred även på en 70 m-tomt. En ny sektion har **Begränsa till dess ändar** ikryssad i vyns inställningar. Avmarkera den för att rita allt som sektionens plan korsar, hur brett det än är. En sektion sparad innan detta alternativ fanns öppnas avmarkerad och ritas exakt som tidigare; kryssa i den när du vill ha det. Varje ändring är ett steg att ångra. Markerad i en plan visar en begränsad sektion remsan den ser: dess två sidor, från dess ändar ut till dess bortre linje (ut till dess bortre grepp när den ser obegränsat långt). Axelnätslinjer och andra sektioners markeringar utanför dess ändar utelämnas ur den, och ritningsblad, PDF och DXF skriver ut vad vyn visar. En bruten, svängd eller längdföljande sektion har ingen sådan ruta: vart och ett av dess stycken ser alltid enbart mellan sina egna ändar.

![Sektion E-E begränsad till sina ändar: väggen och terrängen mellan linjens två ändar](shots/section-limit-ends.webp)

![Sektionens inställningar: Begränsa till sina ändar](shots/section-limit-ends-setting.webp)

![Samma sektion utan den: terrängen ritad över hela sin bredd, väggen liten i mitten](shots/section-limit-ends-off.webp)

![Sektionen markerad i plan: remsan den ser, från sin linje ut till sin bortre linje](shots/section-limit-ends-plan.webp)

### Hur långt en sektion ser

En sektion ritar vad dess plan snittar och, bakom det, allt den ser upp till sitt **djup**. Tomt har djupet inget slut. Ställ in det under **Djup** i vyns inställningar (**Vy → Vyinställningar**, eller sektionens egenskaper). Du kan också dra det i en plan: markera sektionen så står ett grepp på dess bortre linje, på mitten. Dra greppet mot snittet eller bort från det. En streckad linje visar var sektionen slutar se. En sektion utan djup har greppet ute framför sin linje, redo att dras in. Ctrl/⌘-klicka på greppet så ser sektionen utan slut igen. Varje ändring är ett steg att ångra.

**Bortom snittet** i vyns inställningar anger vad sektionen ritar upp till sitt djup:

- **Fullt djup**: allt den ser, i pennan för synliga linjer. Detta är standard och så som sektioner ritades tidigare.
- **Snitt + nära**: det som ligger inom **Närdjup** från snittet (1 m om du inte ställer in det) ritas som vanligt. Ett element som ligger helt längre bort ritas i bakgrundspennan, tunt och grått, med även sina ytskrafferingar nedtonade i grått, som ArchiCADs markerade fjärrzon. Använd det för att hålla snittet läsbart med byggnaden i bakgrunden.
- **Endast snitt**: enbart det som sektionsplanet snittar, utan att något syns bortom det. Använd det för detaljer. Väggar, plattor och balkar behåller sina snittskrafferingar. Ingenting längre bort ritas: inga ytskrafferingar, skuggor, silhuetter eller öppningar.

En vystil anger det för alla sina vyer (**Hantera → Vystilar**: kolumnerna **Bortom snittet** och **Närdjup**), och en vy kan ange sitt eget över sin stil. Knappen bredvid fältet sätter tillbaka vyn på sin stil. Bakgrundslinjerna ligger på ett eget lager (*BEYOND*). **Hantera → Objektstilar** kan ge dem en annan penna eller färg. Ritningsblad, PDF och DXF skriver ut exakt vad vyn visar. **Visa i 3D** snittar modellen och håller sig till sektionens djup.

En fasad har samma inställningar. Dess **Djup** mäts från modellens framsida, eller från dess markörs linje när markören har flyttats in i byggnaden. När den har ett djup har dess bortre linje ett grepp i planen också. **Snitt + nära** lägger det som ligger längre bort än det nära djupet i bakgrunden. **Endast snitt** gäller bara när markören har flyttats in i byggnaden, så att fasaden snittar. En fasad utanför byggnaden snittar ingenting och ritar allt.

![En sektions inställningar: Bortom snittet satt till Snitt + nära, dess nära djup och dess djup](shots/section-depth-settings.webp)

![Snitt + nära: de snittade väggarna ritade som vanligt, norra väggen 6 m bort i den tunna grå bakgrundspennan](shots/section-depth.webp)

![Endast snitt: samma sektion med enbart det som dess plan snittar](shots/section-cut-only.webp)

![En sektion markerad i plan: dess bortre linje streckad, med greppet som drar dess djup](shots/section-far-grip.webp)

**Vyns skala.** Överst i en plan, en sektion eller en fasad, bredvid zoomen (dess storlek på skärmen mot papperet; en plan zoomar in till minst 7000 % av pappersstorlek), visar skalväljaren vyns skala och ändrar den: en av projektets standardskalor, eller **Anpassad…** för en egen (1:75; i ett projekt i fot även `1/4" = 1'-0"`, se [Enheter](getting-started.md#skalor-areor-och-volymer-i-fot)), i ett steg att ångra. På ett ritningsblad väljer du en vy så visas dess skala där också; att ändra den ändrar vyn, på varje ritningsblad som visar den. **Standardskalor…** öppnar **Hantera → Ritningsstandarder → Projekt**: **Standardskalor** är de skalor väljaren erbjuder, och **Nya planer i 1:**, **Nya sektioner i 1:** och **Nya fasader i 1:** den skala varje ny vy tar (tomt: 1:100). En nivås plan utan egen vy ritas i planskalan.

![Skalväljaren överst i en sektion, bredvid zoomen](shots/view-scale.webp)

### Var en sektion markeras

En sektions linje ritas i varje plan, och sektionen markeras i varje annan sektion och fasad som dess plan korsar: en tunn streckad linje där planet snittar vyn, med sektionens namn och en pil som tittar åt det håll sektionen tittar vid dess topp, lika stor på papper som i en plan. En sektion markeras aldrig i sig själv. Klicka på en markering för att markera sektionen, dubbelklicka på den för att öppna den.

**Markörstorlek.** **Hantera → Ritningsstandarder → Projekt** ställer in hur stora markörerna ritas, i pappersmillimeter, för sektioner och fasader var för sig: **Sektionsmarkörens storlek** (en sektions pilar är 0,7 av den) och **Sektionsmarkörens text**, **Fasadmarkörens storlek** (fasadens cirkel tvärs över) och **Fasadmarkörens text**; 10 mm och standardtextstilens höjd tills du ställer in dem. Ett projekt som hade en enda markörstorlek behåller den för båda. En sektion eller en fasad med egen storlek har **Markörstorlek (mm)** och **Markörtext (mm)** i sina egenskaper; tomt tar den projektets. Motorn ritar markörerna, så planer, de sektioner de korsar, ritningsblad, PDF och DXF följer alla efter.

**Markörens text.** Lapins eget sektionshuvud, och markören i de sektioner och fasader den korsar, skriver sektionens namn (*Sektion 1* för en ny). För att ändra det markerar du sektionen och skriver i **Märkning**, under **Markörsymbol** i dess egenskaper: fältet visar nedtonat vad markören skriver nu, och det du skriver skrivs i stället, på båda huvudena, i varje vy, på ritningsblad, i PDF och i DXF, medan sektionen behåller sitt namn i projektutforskaren och på sitt ritningsblads titel. Töm **Märkning** igen så blir markören automatisk som tidigare. Att byta namn på sektionen (högst upp i egenskapspanelen, eller i projektutforskaren) ändrar den automatiska texten. Med en huvudsymbol (**Markörsymbol**, exempelvis Lapins *Sektionshuvud (bubbla och pil)*) skriver symbolen sektionens nummer på det ritningsblad den ligger på (`{mark.number}`) och det ritningsbladets nummer: **Märkning** kommer före det numret, även i detaljhänvisningar och vytitlar som skriver det. En fasad har samma **Märkning** för sin markör. Ett steg att ångra.

![En sektions Littera i dess egenskaper, under dess markörsymbol](shots/section-mark.webp)

**Flytta en sektion.** Markera sektionen i en plan och flytta den med **Flytta** (eller dra den i dess linje): precis som i Revit snittar den där du sätter den, och vriden eller speglad tittar den åt det vridna eller speglade hållet. Varje huvud (dess pil och namn) har ett eget grepp: dra i det för att flytta huvudet bort från linjens ände, till exempel fritt från ett mått, så ansluter en tunn hänvisningslinje det tillbaka; sektionen snittar likadant. <kbd>Ctrl</kbd>/<kbd>⌘</kbd>-klicka på greppet för att sätta tillbaka huvudet. En sektion tvärs över eller längs ett element följer elementet och flyttas med det.

**Flytta en sektions markering i en sektion eller en fasad.** Där en annan sektion korsar en sektion eller en fasad kan dess markering där (en streckad linje, dess pil och namn upptill) flyttas fritt från axelnätslinjerna och övriga anteckningar, enbart i den vyn. Markera markeringen: dess övre och undre ände har grepp; dra i ett längs linjen för att rita den längre eller kortare där. Greppet på dess pil flyttar huvudet bort från övre änden, med en tunn hänvisningslinje tillbaka. <kbd>Ctrl</kbd>/<kbd>⌘</kbd>-klicka på ett grepp för att sätta tillbaka den delen som ritad. Endast markeringen flyttas, aldrig sektionens snitt, och de andra vyerna ritar markeringen som tidigare. Varje dragning är ett ångrasteg, och ritningsblad, PDF och DXF skriver ut markeringen där vyn visar den.

Varje sektion ligger på ett **markörlager** (**Sektioner** från början; **Markörlager** i sektionens egenskaper ändrar det), och varje vy väljer vad den markerar. **Vy → Sektioner…** listar projektets sektioner per lager för vyn framför dig, med en kryssruta per lager och per sektion enbart för denna vy, varje sektions lager (ett befintligt eller **Nytt lager…**), samt i hur många vyer var och en är dold. Ett ritningsblad markerar det som dess vyer markerar.

**Var en sektions markering visas, för varje vy på en gång.** En sektion skapad för en enda ritning (till exempel en detalj på en verkstadsritning) behöver inte markeras på varje plan. **Markör visad i** i sektionens egenskaper anger var dess markering går: **alla** (varje plan, och varje sektion och fasad den korsar, som tidigare), **vyer** (enbart de vyer den listar) eller **inga**. Markera sektionens markering i en plan, en sektion eller en fasad och högerklicka på den: **Visa markören bara i den här vyn** listar den vyn ensam (nivåns plan står för den nivåns planritning), **Dölj markören i alla vyer** sätter **inga**, och **Visa markören i alla vyer** lägger tillbaka den överallt. **Dölj i vyn** i samma meny döljer den markerade markeringen enbart i den vyn, och **Sektionsmarkeringar** i **Synlighet / Grafik** (<kbd>VV</kbd>) döljer varje sektions markering i en vy. En vys egen döljning gäller fortfarande över sektionens inställning. Var och en är ett ångrasteg, och ritningsblad, PDF och DXF markerar det som vyerna markerar.

**En sektions huvuden och snittlinje.** En sektion kan markeras i bara ena änden, med sin linje ritad hel, som korta grova streck vid ändarna eller inte alls, så som GB/T 50001 markerar ett detaljsnitt på ena sidan (fig. 7.2.2). Markera sektionen och, i dess egenskaper under **Markörsymbol**, placerar **Huvuden** dem **I båda ändar** (som alltid), **Vid början**, **Vid slutet** eller **Ingen**, och **Snittlinje** ritar den **Hel**, **Bara ändarna** eller **Ritas inte**; **Snittlinjens ändar (mm)** anger hur långa dessa ändar är på papper, 10 mm tills det ställs in, i ändarnas grova penna. Med endast dess ändar släpper en ände utan huvud även sitt streck, så ett huvud lämnar ett kort snitt; utan huvud behåller båda ändarna sina. **Starthuvud** och **Sluthuvud** ger varje ände en egen symbol utöver sektionens **Sektionshuvud** (**Projektets val**: sektionens huvud, sedan projektets **Snitthuvud vid början** eller **vid slut**, sedan dess **Sektionshuvud**). **Projektets val** hämtar **Hantera → Ritningsstandarder → Projekt**: **Snitthuvuden**, **Snittlinje** och **Snittlinjens ändar** ställer in varje sektion som inte säger något (och, under **Markörsymboler**, **Snitthuvud vid början** och **Snitthuvud vid slutet**). En vy kan också rita en sektion på sitt eget sätt: högerklicka på dess markering → **Snittmarkering i denna vy** eller **Alla snittmarkeringar i denna vy** (**Huvud vid början**, **Huvud vid slutet**, **Huvuden i båda ändar**, **Inget huvud**, **Snittlinje hel**, **Snittlinje bara vid ändarna**, **Ingen snittlinje**, **Som standard**), över sektionens. Där en sektion markeras i en annan sektion eller en fasad behåller dess markering sitt huvud upptill om inte sektionen saknar huvud helt; den vyns eget val räknas nerifrån (**Huvud nederst**) och uppåt. Ett huvud behåller sitt grepp och sin tunna hänvisningslinje, en symbols `{mark.number}` och `{mark.sheet}` förblir levande, och ett dubbelklick öppnar fortfarande sektionen. En markering utan huvud och utan linje nekas: **Markör visad i** **inga** döljer den. Varje ändring är ett ångrasteg, och ritningsblad, PDF och DXF skriver ut vad vyn visar.

För att rita den ensidiga GB/T-detaljmarkeringen: gör en symbol av detaljindexet (en tunn hänvisningslinje längs snittet, en cirkel med `{mark.number}` över `{mark.sheet}`) som i [Vyernas markeringar](drafting.md#vyernas-markningar), välj den som sektionens **Sluthuvud**, ställ in **Huvuden** till **Vid slutet**, **Snittlinje** till **Bara ändarna** och **Snittlinjens ändar (mm)** till 6–10, och dra sedan huvudets grepp en aning ut från änden åt det håll sektionen tittar åt.

![En sektion markerad i ena änden, som GB/T 50001 fig. 7.2.2: ett kort grovt snitt, detaljindexet ritat av en användarsymbol med sektionens nummer över dess ritningsblads](shots/section-one-sided.webp)

![Sektionens Starthuvud och Sluthuvud, dess Huvuden, Snittlinje och ändarnas längd i dess egenskaper](shots/section-ends-properties.webp)

**Axlar och nivåer ritade delvis.** En vy kan visa endast en del av en axelnätslinje eller av en nivås markering. Markera en axel eller en nivås markering i en plan, en sektion eller en fasad och högerklicka på den: **Axel i den här vyn** (eller **Nivå i den här vyn**) väljer **Bubbla i början**, **Bubbla i slutet**, **Bubblor i båda ändar** eller **Ingen bubbla** (för en nivå: dess markör **till vänster**, **till höger**, **på båda sidor** eller **Ingen markör**), och **Linje ritad** ritar linjen eller utelämnar den, så att en nivå bara kan visa sin triangel och sin text, eller en axel en bubbla i ena änden. **Varje axel i den här vyn** och **Varje nivå i den här vyn** ställer in samma sak för alla i vyn, och axelns eller nivåns eget val går före det. **Som standard** sätter tillbaka den. I en sektion eller en fasad börjar en axel nedtill och en nivå till vänster; i en plan börjar en axel där den ritades från, och nivåer ritas inte. En markering behåller en ände eller sin linje: för att dölja den helt använder du **Dölj i vyn**. Utan inställning ritar en vy dem som tidigare: i en plan axelns egna **Axelbubblor**, i en sektion eller en fasad bubblan upptill och nivåns markör till höger. Varje ändring är ett ångrasteg, och ritningsblad, PDF och DXF skriver ut vad vyn visar.

En sektion skuren tvärs över en balk eller en pelare (**Sektion här**, **Sektion tvärs** på fliken Enkel armering) har grepp i plan också: dra i någondera änden längs linjen för att ge den sidan mer eller mindre marginal, dra i mitten längs elementet för att flytta läget där den snittar. Sektionens fönster följer med.

![Vy → Sektioner… för sydfasaden](shots/sections-dialog.webp)

## Fasader

<!-- video elevations-entourage -->

**+** bredvid **Fasader** skapar byggnadens fyra fasader på en gång.

![Sydfasaden](shots/elevation-view.webp)

Varje plan markerar varje fasad framför byggnaden, fri från sektionernas huvuden där: en tunn punktstreckad linje tvärs över synriktningen, och i mitten en cirkel vars svarta pil pekar mot byggnaden, med fasadens namn bakom sig. Klicka på markeringen för att markera fasaden, dubbelklicka på den för att öppna den. **Elevationsmarkeringar** i **Synlighet / Grafik** (<kbd>VV</kbd>) döljer dem i en vy.

**Hur långt en fasad sträcker sig.** Markera fasaden i en plan: dess linje har ett grepp i varje ände. Dra i ett längs linjen för att sträcka ut eller korta ner fasaden på den sidan; fasaden ritar då bara det som ligger mellan de två ändarna, och dess ritningsblad och PDF följer med. Varje dragning är ett ångrasteg. Tills du drar i dem spänner linjen över hela byggnaden och växer med den.

**Flytta en fasads markering.** Dra i cirkelns grepp, eller markera fasaden och använd **Flytta**: markeringen flyttas dit du sätter den, längre ut från byggnaden eller längs sin linje, i ett ångrasteg. Precis som i Revit är markeringens linje där fasaden börjar se. Lämnad utanför byggnaden, där en ny fasads markering står, ser den hela byggnaden. Flyttad in i byggnaden visar den bara det som ligger bortom dess linje, och det som linjen skär ritas skuret, med materialens snittskrafferingar, som i en sektion: en interiörfasad (vägguppställning). Dess utsträckning längs linjen behåller sina egna grepp. Flytta vrider eller speglar inte en fasad: den tittar mot norr, söder, öster eller väster, eller i en egen vinkel (nedan). En fastlåst fasad eller sektion (**Ändra → Lås fast**) flyttas inte förrän den låses upp.

![Sydfasadens markering flyttad in i huset: fasaden därifrån, innerväggen skuren](shots/elevation-clipped.webp)

![En fasads markering i plan, utflyttad från huset, dess linje förkortad, en sektions huvud flyttat från sin ände](shots/elevation-marker.webp)

### Fria fasader

**Vy → Fri fasad** (<kbd>E</kbd> <kbd>F</kbd>) gör en fasad som tittar i valfri vinkel, för en flygel snett eller en fasad som inte vetter mot något väderstreck. Den ritas i en plan som en sektion: klicka på markeringslinjens början, dess slut och sedan en punkt på den sida den tittar mot; pilar visar den sidan medan pekaren rör sig. Fasaden öppnas, och i planen står dess markering på linjen du ritade och räcker lika långt, med samma grepp som alla fasaders: ändarna förlänger eller förkortar den, cirkeln flyttar den. Ritad framför byggnaden ser den hela byggnaden; ritad tvärs över byggnaden börjar den se vid sin linje, som en markering som flyttats in. Ett ångrasteg.

![En fri fasad ritad snett framför huset: markeringen på linjen, ett grepp i varje ände](shots/free-elevation-plan.webp)

![Den fria fasaden: södra fasaden sedd lite från öster, östra väggens fönster i kanten](shots/free-elevation.webp)

**Riktning.** Markera en fasad: dess **Riktning** (fliken 2D / Vy) är **Norr**, **Söder**, **Öster**, **Väster** eller **Anpassad**. Anpassad lägger till **Ser mot (°)**, riktningen fasaden tittar i, i grader moturs från +X (öster): 90 tittar mot norr, som en södra fasad. En fri fasad visar Anpassad med vinkeln den ritades i. Att ändra riktningen är ett ångrasteg; en markering på en egen linje (flyttad, med sin räckvidd satt eller ritad med verktyget) vrids kring linjens mitt och behåller sin räckvidd, alla andra står framför byggnaden igen. Nyckelplanens pil visar vart den tittar.

![En fasads Riktning: Anpassad, ser mot 96,52°](shots/elevation-direction.webp)

### Solskuggor

En planritning, en fasad, en sektion eller en situationsplan kan rita de skuggor som solen kastar på det den ser, fyllda under dess linjer, så att de skrivs ut på ritningsblad och i PDF och DXF. Välj dem i vyns egenskaper, under **Solskuggor**:

- **egen sol**: en sol som tillhör vyn själv. Som standard enligt ritningskonventionen: solen över vänster axel, dess strålar längs en kubs diagonal (från 45°, 35,26° högt), så att en skugga blir lika djup som det som kastar den sticker ut. **Sol från** och **Solhöjd** vrider den; **Ritkonvention** tar tillbaka den.
- **projektsol**: solen för projektets plats (Hantera → Plats) på en dag och vid en timme för vyn själv. **Som i Sol och skuggor** tar dagen och timmen från Vy → Sol och skuggor.

En sektion kastar och tar bara emot det som ligger bortom dess snitt. En planritning tar emot skuggor på det som ligger under dess snittplan, ner till botten av dess vyintervall, precis som dess linjer gör: ingenting under den botten tar emot skugga, och ett lutande golv, en ramp eller en terräng som korsar den skuggas bara ner till den. Det den skär kastar skugga med hela sin kropp, så som det står i byggnaden: en 3 m hög vägg kastar skuggan av sin topp, inte av snittet, så skuggan blir så lång som solen gör den. Det som står helt ovanför snittet (taket, en platta ovanför, våningen över) kastar ingen. Slås den på i en vånings egen plan sparas planen som en egen vy. En speglad takplan (som tittar uppåt) ritar inga skuggor.

![Sydfasaden med takets skugga](shots/elevation-shadows.webp)

![En vys solskuggor](shots/view-shadows.webp)

### Ytskrafferingar

En fasad eller en sektion skrafferar varje yta den ser med dess materials **Fasad**-skraffering (**Hantera → Material**, fliken **2D-grafik**): dess mönster, skala, vinkel, penna och fyllning. Endast den del av en yta som inget närmare element skymmer skrafferas, så en fasads puts eller tegel syns runt dess dörrar och fönster, och en sektion skrafferar det den ser bortom sitt snitt, inte bakom de element den snittar. En vägg i flera skikt visar sitt yttersta skikts material. Skrafferingen ritas under linjerna, så den skrivs ut på ritningsblad och i PDF och DXF (lagren SURFACE-HATCH och SURFACE-FILL).

Med **Placering** *vy* fortsätter mönstret från en yta till nästa; med *skikt* ligger det på själva ytan, längs dess nivålinje från dess nedre hörn, och en yta sedd snett visar det förkortat. Ett material som löper vidare i ett plan över flera element skrafferas som ett enda, om inte vystilens **Förena material** är avstängd.

Tills du väljer en kommer ett materials fasadskraffering **från namnet**, precis som dess snittskraffering gör, och **Hantera → Material** visar vilken (*från namnet (BRICK)*): tegel och murverk BRICK, sten STONE, trä BOARDS, plåtbeklädnad VERTICAL, takpannor, shingel och skiffer HORIZONTAL, kakel/klinker TILES, grus och jord som i sektioner. Isolering, tätskikt, gips/puts, färg och betong får ingen: isoleringens BATT är en sektions skraffering och föreslås aldrig för en yta (vald för hand ritas den). Välj **ingen** för att inte rita något. En bruten, svängd eller längs-ett-element-sektion skrafferar vart och ett av sina stycken mellan styckets ändar och ritar deras solskuggor på samma sätt. Vystilens **Ytskraffering** (**Vy → Vyinställningar**, **Hantera → Vystilar**) slår av dem för hela vyer: på i Arkitektur, av i Konstruktion, Installationer och Samordning. Planer behåller sina egna snitt- och planskrafferingar. Ett taks taktäckning skrafferas efter sitt taktäckningsmaterial, så ett tegeltak visar sina rader på de takfall som vyn ser, och inga på dem som är vända bort.

Planer skrafferar golven de ser på samma sätt: ovansidan av ett golv under snittet tar sitt övre skikts ytmönster, under väggarna och det som planen skär, på lagret FLOOR-HATCH. Vystilens **Golvytskraffering** slår av det för hela vyer: på i Arkitektur, av i Konstruktion, Installationer och Samordning, samt av i varje stil för ett projekt skapat tidigare. Se [Bjälklag och tak](floors-roofs.md#golv). Under möbler och sanitetsporslin stannar båda skrafferingarna vid pjäsens kontur när stilens **Mask under möbler** är på (på i varje stil i ett nytt projekt, av i ett projekt skapat tidigare); se [Möbler](furniture.md).

![Sydfasaden, dess fasadtegel skrafferat så som dess namn föreslår](shots/elevation-surface-hatch.webp)

![En bruten sektion som skrafferar trädgårdsmuren som dess sista stycke ser](shots/section-developed-surface-hatch.webp)

![Ytskrafferingar i vyns inställningar](shots/view-surface-hatch.webp)

## 3D-vyer

<!-- video section-3d -->

Dubbelklicka på **3D** för att öppna 3D-vyn. Dra med vänster musknapp för att rotera runt modellen. Nyckelplanen uppe till höger visar varifrån du tittar. **Plan**, **Persp** och **Anpassa** ändrar kameran. Zoomen finns där den är i varje vy, längst ner till höger: **Anpassa** (och <kbd>ZE</kbd>) ramar in modellen, och **Zoom**-menyn bredvid innehåller *Zooma till allt*, *Zooma till markering* (<kbd>Shift</kbd>+<kbd>Z</kbd>, ZS), *Zooma område*, *Zooma in* och *Zooma ut* (<kbd>+</kbd> och <kbd>-</kbd>) samt *Föregående zoom* (ZP tar tillbaka kameran före senaste zoomning). En plan, en sektion och en fasad har samma två kontroller, med *Pappersstorlek* tillagt. **Visning**, överst bredvid läges- och nivåkoret, samlar 3D-utseendet: den visuella stilen (*Skuggad*, *Skuggad med kanter*, *Trådram*), **Röntgen** (att slå av den återgår till den stil den slogs på över), **Dimma**, **Visningskvalitet…**, **Himmel och landskap** samt **Sol och skuggor**. Menyfliksområdets knappar för dem finns kvar.

**Zooma till område.** För att titta närmare på en del av modellen väljer du **Vy → Zooma område** eller skriver <kbd>ZW</kbd> (eller ZOOM, som i en plan) och drar en ruta över skärmen runt det du vill se, eller klickar på dess två hörn. Kameran flyger dit så att rutan fyller vyn: i perspektiv vrids den mot rutans mitt och rör sig mot modellen under den, och i den ortografiska vyn (**Persp** av) glider den i sidled och snävar in. Vyn zoomar aldrig ut på detta sätt, och stannar strax före att passera genom det som ligger under rutan. <kbd>Esc</kbd> avbryter, och ZP tar kameran tillbaka till tidigare läge. För att spara en kamera duplicerar du 3D-vyn.

**Tvåpunktsperspektiv.** I perspektiv håller knappen **2P** bredvid **Persp** i nyckelplanen (och på ViewCube, när den visas) vertikala kanter vertikala, precis som en arkitektkamera med shift-objektiv gör: kameran tittar horisontellt från där den står och bilden förskjuts uppåt eller nedåt så att punkten den roterar kring stannar i mitten. Rotation, zoom och panorering fungerar som tidigare; endast bilden tas vågrätt. **2P** igen går tillbaka till vanligt perspektiv; den ortografiska vyn har inga flyktpunkter och behöver den inte. En 3D-vy sparad med **2P** på behåller den, och dess ritning på ett ritningsblad och i PDF:en är samma tvåpunktsbild. Tittar du brantare ner eller upp än 60° förskjuts bilden inte längre, så den roterade punkten lämnar mitten. Kommandot **Tvåpunktsperspektiv (3D)** bland kortkommandona växlar den också.

![Samma vy i tvåpunktsperspektiv: dess vertikala kanter förblir vertikala](shots/two-point.webp)

Mushjulet zoomar mot den punkt på modellen som ligger under markören, som stannar där den är på skärmen; zoomen stannar strax före den punkten och passerar aldrig genom den. En dragning med vänsterknappen vrider vyn runt de markerade elementens mitt, som stannar där den är på skärmen, så att du kan se på dem från alla sidor; utan markering vrider den runt den punkt på modellen under markören där dragningen börjar, och runt mitten av vyn om markören är över tomt utrymme. **Vy → Zooma till markör** och **Vy → Rotera kring markering** slår av var och en (hjulet zoomar då mot mitten av vyn, och vyn vrids runt sin mitt), liksom kryssrutorna i en 3D-vys egenskaper. Valet sparas på den här datorn.

**Rotationshastighet.** **Arkiv → Inställningar → Mus och navigering → Rotationshastighet** anger hur långt en dragning över 3D-vyns höjd vrider den: 180° som standard (Lapin vred 360° tidigare), från 90° till 720°. **Långsammare på nära håll**, påslagen som standard, vrider mjukare när den punkt vyn vrids kring ligger inom 10 m från kameran, ner till en tredjedel av hastigheten vid en meter eller mindre, så att en närbild av en vägg eller en detalj inte snurrar ur sikte. Sparas på den här datorn.

### En 3D-mus (3Dconnexion SpaceMouse)

Lapin läser ännu inte 3D-möss: den har ingen inmatning för enhetens sex axlar, så den kan inte rotera eller panorera med en sådan. Det som fungerar idag kommer från drivrutinen **3DxWare**, som får enheten att agera som ett mushjul och ett tangentbord.

- **Tryck och drag** når Lapin som mushjulsrullningar, så de zoomar. Lapin begränsar hur långt en skur av hjulhändelser kan zooma, så ett hårt tryck inte kastar vyn tvärs över modellen. Lutning, vridning och sidledsförflyttning gör ingenting i Lapin.
- **Knappar.** I 3DxWare-inställningarna kan du ge en knapp en tangenttryckning. Lapins tangenter för vyn är: <kbd>+</kbd> och <kbd>-</kbd> (zooma in och ut), <kbd>Shift</kbd> <kbd>Z</kbd> (zooma till markeringen) samt bokstäverna <kbd>ZE</kbd> (rama in allt, som knappen **Anpassa** gör; de är två skrivna bokstäver, så knappen måste skicka dem efter varandra och fungerar bara medan inget fält eller verktyg väntar på text). Det finns ännu ingen tangent för **Topp**, **Front** eller en isometrisk vy: välj dem med knappen **PLAN** eller kompasslägena i nyckelplanen. Gång startas från ett rums högerklicksmeny, **Gå i 3D** (under gången är <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd>, <kbd>Shift</kbd> och <kbd>Space</kbd> dess tangenter).
- **Stöds ännu inte:** rotation, panorering och lutning från enheten, dess egna knappar samt känslighets- eller axelinställningar. De väntar på en testare med en enhet: om du har en SpaceMouse, berätta på forumet (tråd 261) ditt operativsystem, modellen och 3DxWare-versionen.

### Röntgen, eller en genomskinlig vy

Vy → **Visuell stil** växlar mellan skuggad, skuggad med kanter, **Röntgen** och trådram; Vy → **Röntgen** slår av och på röntgen direkt. I röntgen ritas varje yta i modellen genomskinlig med sina kanter bevarade, så att du kan se genom väggar och bjälklag till det som finns bakom dem. Det som är markerat förblir solitt och framhävt, och ett klick väljer fortfarande elementet under markören. Stilen tillhör 3D-vyn, enbart för visning: den ändrar ingenting i modellen, ritningarna eller exporterna. För att bara göra vissa kategorier genomskinliga (taket, plattorna, väggarna) ställer du in deras genomskinlighet per kategori i **Synlighet / Grafik** (<kbd>VV</kbd>); den når även ritningsblad och exporter.

![Ett hus i röntgen, en vägg markerad](shots/view-xray.webp)

### En sektion i 3D

Högerklicka på en sektion i utforskaren och välj **Visa i 3D**. 3D-vyn skär modellen längs sektionens linje. Den behåller den sida sektionen tittar åt, upp till sektionens djup om den har ett sådant. Varje skuret element sluts där det skärs, skikt för skikt, varje skikt i sitt eget material: en vägg visar sin tegelkärna och sin puts, lika solid som väggen är. **Skraffering** på brickan längst ner i 3D-vyn lägger i stället sektionens ritning på snittet, med de snittfyllningar och skrafferingar som ett ritningsblad skriver ut. Sektionens mått, nivåmarkörer, etiketter och texter ligger på samma plan, i samma storlek och på samma plats som i sektionen. Linjer behåller sina penntjocklekar och sina fulla streckmönster. De som ritats bredvid byggnaden står i luften bredvid snittet. **Anteckningar** på brickan längst ner i 3D-vyn döljer dem eller visar dem igen. En fasads **Visa i 3D** vrider kameran så att den tittar åt det håll fasaden gör.

![Sektionens högerklicksmeny i utforskaren](shots/section-3d-menu.webp)

![Sektion B-B sedd i 3D](shots/section-3d.webp)

För att se hela modellen igen klickar du på **×** på brickan **Sektion** längst ner i 3D-vyn, eller väljer **Visa i 3D** igen.

![Sektion B-B med Skrafferingar på: snittet så som ritningsbladet skriver ut det](shots/section-3d-hatches.webp)

### Sektionsboxen

**Vy → Sektionsbox** (kortkommando BX) beskär 3D-vyn till en låda. Lådan börjar runt hela modellen. Varje yta har en pil på mitten: dra i den för att flytta den ytan. Varje element som lådan skär sluts på den ytan, skikt för skikt, i sina material, och ytorna möts rent vid lådans kanter. **Snitta vid planen** sätter lådans topp vid den aktiva nivåns plansnitt (dess vyintervall), så att nivån läses i 3D så som dess plan skär den. **Anpassa** sätter tillbaka lådan runt hela modellen; **Anpassa till markeringen** (även i kommandopaletten, *Sektionsbox: anpassa till markering*) sätter den runt de markerade elementen med en liten marginal, ett ångrasteg som varje lådändring, och slår på lådan om den var avstängd. För att vrida lådan drar du det runda handtaget förbi dess övre hörn (grad för grad; håll Shift för steg om 15°), eller markerar en vägg och klickar på **Justera**: lådan vrids i väggens riktning. **Skraffering** ritar lådans snitt så som ett ritningsblad gör, i stället för materialen: en vågrät yta (lådans topp eller botten) med varje materials **Snitt (plan)**-fyllning och skraffering, så som en plan ritar den, och en upprätt yta med dess **Snitt (sektion)**-grafik. En sparad 3D-vy behåller sin sektionsbox: spara vyn med lådan på, eller öppna en sparad vy och ställ in dess låda, så finns lådan där varje gång vyn öppnas. **Dölj ruta** på brickan **Sektionsruta** döljer lådans ram och handtag så att de inte står i bilden, medan snittet förblir aktivt; **Visa ruta** tar tillbaka dem (valet sparas inte med en vy). **×** på brickan stänger av lådan.

**Vyer från lådan.** Högerklicka på en ytas pil för en 2D-vy skapad från den sidan av lådan: **Skapa sektion här** på en sidoyta (en sektion på ytan, som tittar in i lådan, lika djup som lådan, med dess beskärningsområde som ytan), **Skapa fasad här** på en sidoyta som tittar mot norr, söder, öster eller väster (fasaden för den sidan, dess markering på ytan, lika bred som ytan når och lika djup som lådan; vrid lådan vinkelrätt mot kompassen först, använd annars en sektion), **Skapa planritning här** på toppytan (en plan av våningsplanet som ytan står i, skuren vid ytan och med sikt ner till lådans botten) och **Skapa takplan här** på bottenytan (skuren där, med sikt upp till toppen). En plan vrids på samma sätt som lådan, så dess beskärningsområde är lådans kontur. Var och en är ett ångrasteg och öppnas direkt; det är en vanlig vy, där dess linje, djup, vyintervall och beskärningsområde redigeras som på vilken annan som helst, och den blir aldrig våningsplanets egen plan. Att flytta lådan efteråt flyttar inte vyn.

![Högerklick på en sektionsboxytas pil: Skapa sektion här, Skapa fasad här](shots/section-box-views-menu.webp)

![Sektionsboxen skuren vid bottenvåningens plan, dess östra yta indragen](shots/section-box.webp)

![Samma låda med Skrafferingar på: snitten så som ett ritningsblad ritar dem](shots/section-box-hatches.webp)

### En våning i taget

För att titta in i byggnaden visar du bara några av dess våningar. Högerklicka på en nivå i projektutforskaren och välj **Visa bara den här nivån i 3D**, eller **Visa den här nivån och under i 3D** för att se byggnaden skuren vid den nivån. Nivån blir den aktiva, och 3D-vyn följer den aktiva nivån: klicka på en annan nivå i utforskaren för att gå upp eller ner en våning.

![Nivåns högerklicksmeny i utforskaren](shots/storeys-3d-menu.webp)

![Bottenvåningen ensam i 3D](shots/storeys-3d.webp)

**Vy → Visade våningar**, eller 3D-vyns egenskaper, ställer in resten:

- **Visa**: varje våning, de ikryssade våningarna, enbart den aktiva våningen, eller den aktiva våningen och de under den.
- **På ingen våning**: det som inte står på någon våning (tomten, terrängen, länkade filer) visas eller döljs.
- **Snitt ovanför sin nivå**: modellen skärs så långt ovanför den högsta visade våningen, 1,20 m från början, så som en plan skär den. Varje element som skärs där sluts på snittet, skikt för skikt, i sina material, precis som en sektion visad i 3D.

![Bottenvåningen skuren vid 1,20 m: dess väggar slutna, skikt för skikt](shots/storeys-3d-cut.webp)

De dolda våningarna ritas inte, och du kan inte markera dem, anpassa till dem eller gå på dem. Det som ett snitt tar bort (snittet ovanför de visade våningarna, en sektion visad i 3D, sektionsboxen) finns inte där för en promenad heller: du går förbi en väggs övre del som snittet har tagit bort, och locken på snittet sluter det som öppnats. **Arkiv → Exportera 3D…** tar 3D-vyn så som den visas (se [Import och export](import-export.md)). En sparad 3D-vy behåller sitt eget val. Brickan **Våningar** längst ner i 3D-vyn anger vad som visas; dess **×** visar varje våning igen.

### Utan ytskikt, eller enbart kärnorna

En 3D-vy kan visa enbart byggnadens stomme, precis som en konstruktionsplan gör. I 3D-vyns egenskaper (utan något markerat), eller i **Vy → Vyinställningar** med 3D-vyn framför dig, visar **Partiell bärverksvisning**:

- **Hela modellen**: väggarna, golven och grundläggningen så som de är byggda;
- **Utan ytskikt**: utan de skikt vars material är ett ytskikt (puts, spackel, färg, kakel/klinker, skivor, golvbeläggningar, eller ett material vars kategori är Ytskikt i Hantera → Material); isoleringen stannar kvar;
- **Endast kärna**: enbart det skikt som är markerat som kärna (teglet, betongplattan);
- **Endast kärnan i bärande element**: kärnorna enbart i de bärande elementen (se [Partiell strukturvisning](#partial-structure-display)).

![Ett hus i 3D med enbart kärnan: väggarna är sitt tegel, golven sin platta](shots/layers-3d-core.webp)

Varje behållet skikt förblir en sluten solid i sitt eget material, så ett snitt eller sektionsboxen sluter det som tidigare. Dörrar och fönster stannar kvar i sina öppningar; en smyg klädd med ett ytskikt följer med väggens ytskikt. En 3D-vy tar sina skikt från sin stil, som en plan: sätt dess **Disciplin** till Konstruktion så visar den enbart kärnorna; ställ in **Partiell bärverksvisning** för att välja annorlunda, och knappen bredvid går tillbaka till stilens. Brickan **Visade skikt** längst ner i 3D-vyn anger vad som utelämnats; dess **×** visar varje skikt igen. De dolda skikten markeras inte och stoppar inte vid gång, och **Arkiv → Exportera 3D…** så som vyn visar den exporterar samma skikt.

### Gå in i ett rum

I en plan högerklickar du inuti ett rum och väljer **Gå i 3D**. 3D-vyn placerar dig inuti rummet, 1,60 m över dess golv, tittande längs dess längsta sida.

![Ett rums högerklicksmeny i planen](shots/room-walk-menu.webp)

![Stående i vardagsrummet](shots/room-walk.webp)

- Dra med vänsterknappen för att se dig omkring.
- <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> eller piltangenterna går. Håll ner <kbd>Shift</kbd> för att springa. <kbd>Space</kbd> hoppar.
- Mushjulet tar steg framåt och bakåt.

Du går som en person skulle göra. Väggar, pelare, möbler och stängda fönster stoppar dig, och du glider längs dem. Du står på golv, går upp och ner för trappor och ramper, och faller om du går över en kant. Dörrar är öppna för dig: gå genom deras öppningar. Endast det som 3D-vyn ritar stoppar dig: dolda element, de våningar den inte visar och det som dess snitt tar bort är inte i vägen.

![Gående mot sovrummets dörr](shots/room-walk-door.webp)

![Uppför trappan](shots/room-walk-stair.webp)

**Flyg** på promenadbrickan, eller <kbd>F</kbd>, låter dig flyga i stället: ingen gravitation, och du passerar genom väggar och golv. <kbd>E</kbd> och <kbd>Q</kbd> går uppåt och nedåt. Tryck på <kbd>F</kbd> igen för att gå; du faller ner på golvet under dig.

Promenadens tangenter (<kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd>, <kbd>Q</kbd>, <kbd>E</kbd>, <kbd>F</kbd>) följer sin plats på tangentbordet, som i spel, inte den bokstav som är tryckt på dem: på ett QWERTZ-tangentbord är det samma tangenter, på AZERTY är det <kbd>Z</kbd> <kbd>Q</kbd> <kbd>S</kbd> <kbd>D</kbd> för att gå och <kbd>A</kbd> och <kbd>E</kbd> för att flyga upp och ner.

<kbd>Esc</kbd> eller **Avsluta gång** tar tillbaka den kamera du hade innan.

### Realistisk, med solen

Vy → **Visningskvalitet** anger hur 3D-vyn renderas, på den här datorn:

- **Ritning**: ritningsbladets palett och ett jämnt ljus, så som Lapin alltid ritade. Snabb på vilken dator som helst.
- **Medel**: solens skuggor, skugga i hörnen där ytor möts, och ljus från himlen.
- **Realistisk**: himlen bakom modellen och en mark under den (där projektet saknar terräng), samt glas som ljuset kommer igenom. För presentationer, på ett bra grafikkort.
- **Diagram**: mjuka volymer som en pappmodell, med solens mjuka skuggor och tunna ljusgrå kanter mot en ljus bakgrund. För volym- och massstudier (se *Diagramvisning* nedan).

I varje visning ritar 3D-vyn de element som liknar varandra tillsammans: ytor av samma material och kanter över några våningar skickas till grafikkortet på en gång, inte element för element, och likaså konturerna av böjda möbler samt glaset i fönster, dörrar och möbler, oavsett nyans. Ett torn på trettio våningar visat helt vrids lika mjukt som ett hus. Ingenting ändras i vad du ser eller markerar: ett element du markerar, hovrar, döljer eller flyttar ritas för sig medan du arbetar med det, och förenas med de andra igen ett ögonblick senare.

Sedda på långt håll utelämnar samma visningar också det du ändå inte skulle kunna urskilja: kanterna på små element (fönster, dörrar, möbler) när de bara är några millimeter på skärmen, samt element som bara är några pixlar stora. Väggar, golv och fasader behåller sina kanter, så byggnaden behåller sin kontur och sina våningar. Kom närmare så ritas allt igen; det du markerar eller hovrar behåller alltid alla sina kanter, och medan element är isolerade eller vyn är skuren av en sektionsbox utelämnas ingenting. **Visningsprecision** (Projektinställningar → **Projekt**, eller knappen i Vy → **Visningskvalitet**) avgör hur mycket: **Snabb** utelämnar lite mer, **Balanserad** (standard) som beskrivet, **Exakt** ritar allt på vilket avstånd som helst.

I **Medel** och **Realistisk** når solens skuggor över hela tomten: Vy → **Visningskvalitet** → **Solskuggor** är **Automatisk** som standard, vilket ritar dem i två kartor, en skarp runt det du tittar på (som tidigare) och en grövre över resten av modellen, så att avlägsna byggnader på en stor tomt också kastar sina skuggor i stället för inga alls. Att vrida runt modellen håller båda kvar där de är, så de ritas inte om medan du vrider. **Skarpa kaskader** gör båda skarpare, för ett bra grafikkort; **Bara nära kameran** behåller den enda kartan runt det du tittar på. Ett svagt grafikchip behåller den enda kartan om du inte väljer kaskader. Sparas på den här datorn.

![Ett torn och dess grannar i den realistiska vyn, där varje byggnad kastar sin skugga](shots/view-sun-cascades.webp)

Medan kameran rör sig kan en vy som har många pixlar att fylla (Medel och Realistisk, med skuggor, skugga i hörn och reflektioner, på en stor skärm eller Retina-skärm) rita färre av dem, så att den fortsätter vrida sig mjukt: Vy → **Visningskvalitet** → *Upplösning vid rörelse* är **Automatisk** som standard. Vyn är då något mjukare medan den vrids, roterar, panorerar, zoomar eller går, bara när bildrutorna kommer långsamt, som mest ner till halva skärmens täthet; så snart kameran stannar ritas den en gång till i full upplösning. Där vyn redan vrids mjukt ändras ingenting. En stillastående vy, bilder, renderingar, videor och exporter har alltid full upplösning. Välj **Av** för att behålla full upplösning även vid rörelse. Sparas på den här datorn.

En stor modell (ett torn på många våningar, tusentals element) kan hållas tillbaka av det som vyn skickar till grafikkortet varje bildruta snarare än av sina pixlar: Vy → **Visningskvalitet** → *Effekter vid rörelse* är **Automatisk** som standard. Medan kameran rör sig utelämnar vyn skuggan i hörn och glöden, och reflektionerna samt det studsade ljuset i rummen väntar (de bilder som redan skapats behålls); när bildrutorna ändå tar lång tid att skapa ritar den också de små elementen långt bort så som precisionen **Snabb** gör. Så snart kameran stannar ritar den allt igen, så en stillastående vy är samma bild som med inställningen **Av**. Sparas på den här datorn.

Ett stort fönster fyller inte längre grafikminnet: Vy → **Visningskvalitet** → *Minne i stora fönster* är **Automatisk** som standard. 3D-vyn håller sina buffertar (duken med sina sampel och, i Medel, Realistisk och Diagram, skuggan i hörn och glöden) i fönstrets storlek i pixlar, så ett mycket stort fönster på en Retina-skärm kunde ta mer än en gigabyte minne oavsett modell. I ett sådant fönster ritas vyn nu med något lägre täthet än skärmens, så att dess minne håller sig kring 1 GB; upp till ett fönster på omkring 2000 × 1200 punkter ritas den med full täthet, och ritningsvyn, som kostar mindre, gör nästan alltid det. **Full täthet** ritar alltid med skärmens täthet. Blad, renderingar och exporter ritas aldrig med lägre täthet. Sparas på den här datorn.

En långsam vy kan mätas i stället för att gissas om: Vy → **Visningskvalitet** → *Prestandastatus* → **Visa prestandastatus i 3D-vyn** lägger en liten panel i hörnet av 3D-vyn med bildrutor per sekund, tiden mellan bildrutor (genomsnitt och de långsammaste 5 %), tiden sidan tar för att rita en bildruta (*CPU*), tiden grafikkortet tar (*GPU*, där webbläsaren erbjuder sin timer; annars står det n/a), ritningsanrop, trianglar, linjer och punkter som ritats, geometrier och texturer i minnet, samt hur många element projektet har, hur många av dem som slagits samman och hur många som ritats som instanser. Den sparas på den här datorn, mäter bara medan den är på och kostar ingenting när den är av. Vyn ritar vid behov, så siffrorna följer kameran: vrid modellen för att se dem. **Exportera prestandalogg** (i panelen, i den dialogrutan och i Hjälp → Om) sparar en liten JSON-fil med grafiken, systemet, visningsinställningarna, antalen och statistiken för de senaste 300 bildrutorna: ingenting om dig eller ditt projekt (inga namn, sökvägar eller id:n). Bifoga den till en felrapport om en långsam vy.

Pjäserna av en möbeltyp, och dörrar och fönster som är byggda likadant (samma typ, storlek, hängning och vägg), ritas som kopior av en enda form: Lapin skickar formen en gång samt varje elements plats, och 3D-vyn ritar alla kopior av ett material på en gång. Ett torns möbler, dörrar och fönster öppnas snabbare och vrids lättare tack vare det; var och en kan fortfarande pekas ut, markeras, döljas, färgas och flyttas för sig, och planer, sektioner, förteckningar och exporter bygger fortfarande var och en där den står. En textur på en pjäs, ett dörrblad eller en karm ligger på själva elementet och vrids med det, precis som på en placerad del. En dörr eller ett fönster i en lutande eller svängd vägg ritas som sig själv.

![Ett hus i den realistiska vyn](shots/view-realistic.webp)

#### Diagramvisning

Välj **Diagram** i Vy → **Visningskvalitet**, och sedan hur den färglägger:

- **Vit modell**: varje element i ljust vitgrått, som en pappmodell.
- **Pastell per kategori**: väggar, bjälklag och golv, tak, pelare och balkar, dörrar och fönster, terräng och tomt, växtlighet och möbler samt allt annat får varsin dämpad pastellfärg.

![Ett hus som vit modell](shots/view-diagram-white.webp)

![Samma hus i pastell per kategori](shots/view-diagram-pastel.webp)

![Pastell per kategori vid middagstid](shots/view-diagram-noon.webp)

3D-visningen ändrar bara skärmen: ritningar, ritningsblad, PDF:en, exporter och modellen behåller sina egna färger, om inte en vy själv ritas som ett diagram (nedan). En färg som du ställer in för ett element i **Synlighet/Grafik** vinner fortfarande, så du kan framhäva några saker (tomten i grönt, en byggnad markerad); glas förblir genomskinligt och markeringen lyser fortfarande upp. Redigera pastellfärgerna i **Inställningar → Utseende → Diagramfärger** (en färg per kategori, **Standardfärger** sätter tillbaka dem; varje ändring är ett steg att ångra). Pastellfärgerna sparas i projektet, så planer, sektioner och fasader ritade som diagram (nedan) skriver ut samma färger på vilken dator som helst; valet av Vit modell eller Pastell för 3D sparas på den här datorn. Ljuset är neutralt och jämnt, så en yta vänd från solen förblir ljus och skuggorna förblir mjuka; visningen har inga texturer (en terrängs foto, ett materials bild), bara de plana färgerna, och en utskuren figur behåller sin kontur i sin färg. Den har inga lampor och ingen natt, och den erbjuder inte Rendera.

#### Diagramutseendet i planer, sektioner och fasader

En plan, en sektion eller en fasad kan ritas med samma utseende, för presentationer och kunddokument som stämmer med 3D-vyn: i **Vy → Vyinställningar** (eller vyns egenskaper) ställer du in **Diagram** till **Vit modell** eller **Pastell per kategori**. Det väljs vy för vy, så en plan kan förbli en teknisk ritning medan dess fasader är diagram; en vystil kan ange det för alla sina vyer (**Hantera → Vystilar**, kolumnen **Diagram**), och knappen bredvid fältet sätter tillbaka en vy på sin stil.

- Det som vyn skär fylls med sin kategoris färg (den vita modellens ljusgrå, eller pastellfärgen), varje element som en mjuk yta: dess skikt sammanslagna, ingen skraffering, ingen tätskiktslinje.
- Det som den ser fylls på samma sätt: en fasads eller sektions ytor bortom snittet, och de golv, den terräng och de övriga element en plan ser under sitt snitt, där inget närmare skymmer dem.
- Konturerna är tunna och ljusa: snittet 0,25 mm i mellangrått, det synliga 0,13 mm i ljusgrått. Projektets **Objektstilar** (den tekniska ritningens pennor) gäller inte.
- Ytskrafferingarna, golvens skrafferingar och rummens golvytskiktskrafferingar är avstängda: fyllningarna ersätter dem. Kryssa i dem i vyns egna inställningar för att rita dem ovanpå fyllningarna.
- En färg som du ställer in för vyn i **Synlighet/Grafik** vinner över paletten: en kategoris fyllnings- eller linjefärg, ett filters färg, ett elements egen grafik, en fas färg. Rum, anteckningar, mått och etiketter ritas som tidigare.

Ritningsblad, PDF, SVG och DXF skriver ut exakt vad vyn visar. En vy satt till **av** (standard) ritar exakt som tidigare.

Solen är 3D-vyns: var den står för projektets plats (Hantera → **Plats**) på vyns dag vid dess timme. Vy → **Sol och skuggor** ställer in dagen (dagjämning och solstånd ligger ett klick bort) och timmen för 3D-vyn framför dig, spelar upp dagen och slår på solen i ritningsvyn också. Varje sparad 3D-vy behåller sin egen sol med sig i projektet, som i Revit och Archicad: en morgonvy och en kvällsvy av samma modell. En vy som inte har valt någon dag eller timme visar projektets standard, satt i Projektinställningar → **Projekt** → **Solens standardvärden** (eller med **Gör dem till projektets standardvärden** i Sol och skuggor); utan någon visas dagens datum kl. 14:00. En uppspelad dag visas bara: den timme den stannar vid behålls. Utan koordinatsystem och mätpunkt är platsen Bukarest. Tidszonen följer platsens longitud, med europeisk sommartid i Europa.

![Sol och skuggor](shots/sun-dialog.webp)

#### Himmel och landskap

I den realistiska vyn, och i dess renderingar, kan himlen ha moln och horisonten ett landskap. Välj dem under **Himmel och landskap** i Vy → **Sol och skuggor** (eller i Vy → **Visningskvalitet** med Realistisk vald):

- **Himmel**: **Klar himmel** (som tidigare), **Spridda moln**, **Molnigt**, **Mulet**, eller **Egen bild**. Molnen följer solen: deras solbelysta sidor är ljusa, deras undersidor grå, och solskivan dämpas bakom dem. De dämpar solens ljus också, så skuggorna mjuknar när himlen tätnar; en mulen himmel lämnar nästan inga alls, och exponeringen öppnas en aning så som en kamera skulle göra. Knappen bredvid listan ritar andra moln av samma täckning.
- **Horisont**: **Ingen**, **Kullar**, **Skogsbryn** eller **Berg**, ritade av Lapin (knappen bredvid listan ritar ett annat av samma sort), eller **Egen bild**. **Dis** tonar ut de avlägsna åsarna i himlens färg; **Vridning** vrider landskapet runt horisonten.

Landskapet ligger långt borta: det står stilla när du går runt modellen, som verkliga kullar gör. Det är inte en del av modellen: det kan inte markeras, en sektion skär det inte, och exporter, ritningar och mängder utelämnar det. Din egen bild kan vara ett panorama (2 : 1 för en hel himmel; 4 : 1 eller bredare för ett landskap runt hela horisonten) eller ett foto, PNG eller JPEG; ett smalare foto upprepas runt horisonten, speglat så att det möter sig självt, och dess överkant tonar in i himlen. Ett landskap med himlen bortklippt (en genomskinlig PNG) passar bäst. Bilderna sparas i projektet, och likaså valet, så att alla som öppnar projektet ser samma himmel; ett projekt som aldrig valde behåller den klara himlen och inget landskap. Reflektionerna och renderingen visar samma moln och kullar. Ritning, Medel och Diagram visar dem aldrig.

![Spridda moln över kullarna i den realistiska vyn](shots/sky-scattered-hills.webp)

![En mulen himmel över ett skogsbryn: mjukt ljus, nästan inga skuggor](shots/sky-overcast-forest.webp)

![Samma hus renderat under spridda moln, med berg vid horisonten](shots/sky-render.webp)

![Himmel och landskap i Sol och skuggor](shots/sky-dialog.webp)

Ett material med en **texturuppsättning** eller egna kartor (Hantera → **Material** → 3D-utseende, se [Texturuppsättningar](materials.md#texturuppsattningar)) visar sin relief, sina blanka och matta delar och skuggan i sina fogar i vyerna Medel och Realistisk. En låg sol längs en vägg visar det bäst: murbruksfogarna faller i skugga och tegelstenarna fångar ljuset. Samma vägg, först med tegeltexturen som Lapin ritar själv, sedan med uppsättningen **Rött tegel**:

![En tegelvägg i låg kvällssol, med Lapins egenritade tegeltextur](shots/texture-wall-before.webp)

![Samma vägg med texturuppsättningen Rött tegel: relief, råhet och skugga i fogarna](shots/texture-wall-after.webp)

Den realistiska vyn hämtar några av sina värden (skuggan i hörn, skuggornas kvalitet, solens färg) från [BimGo](https://github.com/aussieBIMguru/BimGo), av Aussie BIM Guru (MIT-0).

### Ljus och natten

I vyerna Medel och Realistisk lyser ljusarmaturerna upp modellen: en installations-**lampa** (se [Installationer](mep.md#noder)), en lampa från möbelbiblioteket så snart du ger den ljusdata, samt allt tillverkat av ett material som **Lyser** (Hantera → **Material** → 3D-utseende, bredvid **Lyser**). Markera en så visar dess avsnitt **Ljus** i egenskaperna vad den avger:

- **Slag**: en **punkt** som lyser åt alla håll (en bar glödlampa), en **spot** med sin **Strålvinkel** (fullt ljus innanför den) och **Fältvinkel** (inget ljus utanför den), eller en **panel** som lyser ut ur sin yta, med sin egen storlek eller armaturens.
- **Ljusflöde** i lumen, så som tillverkaren anger det, och **Färgtemperatur** i kelvin (2700 K en varm lampa, 4000 K neutralt, 6500 K dagsljus); färgprovet visar färgen.
- **Fördelning**: sortens egen, en av Lapins fem (smal- och medelspridande downlights, en bred strålkastare, en väggtvättare, en pendel som lyser uppåt och nedåt), eller en tillverkares **IES-fil** (LM-63, typ C) inläst med knappen bredvid; filen sparas i projektet.
- **Från** (under armaturen, dess mitt, nära toppen som i en lampskärm) och **Riktad** (nedåt eller uppåt), samt **På**.

På en armatur med en typ tillhör uppgifterna typen, så varje armatur av typen lyser likadant; **På** tillhör varje enskild armatur. En lampa placerad från Installationsfliken börjar på 1000 lm och 3500 K; armaturer placerade i äldre projekt, och allt utan data, ger inget ljus förrän du ger dem data (**Gör den till en ljuskälla**). IFC-exporter bär med sig uppgifterna som **Lapin_Light** och som IFC-ljuskällor.

![En lampas avsnitt Ljus](shots/light-properties.webp)

Ställ in en timme efter solnedgången i Vy → **Sol och skuggor** så visar vyn natten: himlen blir mörkblå med sina stjärnor, solen slocknar och exponeringen öppnas, så rummen lyses upp av sina lampor. På dagen är samma lampor svaga bredvid dagsljuset, precis som i verkligheten.

![Ett vardagsrum på natten, upplyst av två taklampor, en pendel och en spotlight i bortre hörnet](shots/lights-night.webp)

![Samma rum kl. 13:00](shots/lights-day.webp)

Vy → **Visningskvalitet** har, för vyerna Medel och Realistisk, kamerans **Exponering** (steg ljusare eller mörkare än den automatiska exponeringen) och dess **Vitbalans** (automatisk: dagsljus på dagen och 4000 K på natten, så att varma lampor förblir varma; eller en egen färgtemperatur), **Glöd** (en mjuk gloria runt lampor på natten, solen och dess reflexer, så som en kameralins ger; aldrig runt en solbelyst vägg eller himlen) och **Reflekterat ljus**: **Från lamporna** (standard), **Från solen, himlen och lamporna**, eller **Av**. Allt sparas på den här datorn.

Vyn ritar de lampor som är närmast dig och det du tittar på först, några av dem med skuggor, de övriga utan, och inga längre bort än 30 m (Medel) eller 60 m (Realistisk); dess nedre högra hörn anger hur många (*12 / 48 lampor, 4 med skuggor*). En lampa ritad utan skuggor lyser bara upp det rum den står i (rummen placerade i modellen, se Rum): den lyser inte in i nästa rum genom väggen, och inte heller våningen ovanför. En lampa utanför varje rum, eller i en modell utan rum, lyser så långt den når.

Med **Reflekterat ljus** på lyser det ljus som golv, väggar och innertak kastar tillbaka också upp rummet: ett innertak ovanför downlights är inte längre mörkt, och själva ljusarmaturerna lyser. Lapin mäter det i några punkter i varje rum nära dig (ungefär en var 1,5 m), några åt gången, när ljuset eller modellen ändras, aldrig medan du rör dig, så att bilden förblir stilla. **Från lamporna** lägger bara till lampornas studsade ljus, så att ett projekt utan lampor ser ut som det alltid gjort; **Från solen, himlen och lamporna** tar också in dagsljuset genom fönstren, så att ett rum lyses upp av sina fönster och är mörkare längre bort från dem, i stället för lika ljust som himlen utanför. Det kräver rum; ett svagt grafikchip får färre, grövre punkter. En [rendering](render.md) spårar fortfarande varje ljus exakt, vart och ett med sin skugga, och studsar så ofta som den gör.

![Ett vardagsrum på natten: innertaket upplyst av ljuset som golvet kastar tillbaka, armaturerna glödande](shots/live-light-night.webp)

![Samma rum med Glöd och Studsat ljus avstängda](shots/live-light-before.webp)

### Reflektioner

I vyerna Medel och Realistisk speglar ett blankt golv, en polerad bänkskiva eller en metall det rum det befinner sig i: dess fönster där fönstren finns, möblerna, solens ljusfläckar, lamporna på natten. Det som räknas som blankt är ett material vars **Råhet** är under 0,3, eller vars **Metallisk karaktär** är över 0,3 (Hantera → **Material** → 3D-utseende); med en texturuppsättning multiplicerar råheten uppsättningens egen karta, så ett lackat ekgolv är ekuppsättningen med en råhet på omkring 0,15. Glas behåller sitt eget utseende. Ett projekt vars material alla är matta ser ut som det alltid gjort.

Reflektionen kommer från projektets [rum](rooms.md): varje rum som innehåller något blankt får en *sond (probe)*, rummet sett från 1,70 m över dess golv, och ett rum längre än 12 m en var 8:e meter. Reflektionerna passas in mot rummets låda, så ett fönster speglas i golvet framför det snarare än någonstans på himlen, och de tonar över en vägg eller en dörröppning in i nästa rums reflektion över omkring en meter. En blank yta utanför varje rum (en terrass, en modell utan rum) speglar en mjuk studio, som tidigare. Sonderna skapas utifrån modellen så som den ser ut nu och sparas aldrig: några bildrutor efter att du öppnar vyn, ändrar modellen, flyttar solen eller tänder en lampa ritas reflektionerna om, det närmaste rummet först; till dess stannar de gamla kvar.

![Vardagsrummet med sitt matta ekgolv](shots/reflections-before.webp)

![Samma golv lackat (råhet 0,15): det speglar rummet, solfläckarna lyser](shots/reflections-after.webp)

![Samma rum i skymningen under sina lampor, dess sond återskapad för natten](shots/reflections-dusk.webp)

Varje sond ritas med vyns egna lampor, sol och himmel, och rymmer upp till 10 rum nära dig åt gången (6 i Medel; färre och mindre på ett svagt grafikchip). De är levande approximationer: en reflektion är exakt bara på rummets väggar, och en blank yta speglar inte de andra blanka ytorna. En [rendering](render.md) spårar varje reflektion exakt, inklusive speglar och glas.

## Modellera i 3D

3D-vyn är en plats att modellera i, inte bara att titta på: element flyttas och kopieras där precis som i en plan, snäppta mot de andra elementens hörn, kanter och ytor.

### Flytta och kopiera i 3D

Markera elementen och välj sedan **Flytta** (M) eller **Kopiera** (CO) med 3D-vyn framför dig. Klicka på baspunkten: ett hörn, en kant eller en yta på det du flyttar. Markören anger vad den snäpper mot: **Ändpunkt**, **Mittpunkt**, **På kant**, **På yta**, eller **På nivå** i tomt utrymme; det som ligger bakom ytan under markören tas inte. Linjerna från en importerad DXF som visas i 3D snäpps det till också, liksom axelnätets axlar och måttbandets hjälplinjer (**På hjälplinje**), med deras korsningar med varandra och med elementens kanter (**Skärning**). Klicka sedan dit det ska, till exempel hörnet på ett golv: markeringen följer markören i 3D, även uppåt och nedåt, och placeras där. Från baspunkten härleds de röda, gröna och blå axlarna när markören löper längs en av dem; → ← ↑ låser den röda, gröna eller blå axeln (samma tangent släpper den), och Shift håller den härledda axeln. Med en axel låst förs ett hörn du hovrar över in på axeln, för att rikta in förflyttningen mot den utan att gå dit.

Skriv ett värde när som helst, utan att klicka i någon ruta: en längd går längs det håll markören pekar åt (1200), och dx,dy eller dx,dy,dz är själva förskjutningen (0,0,450 lyfter 450 mm). Enter verkställer den, Esc avbryter. Kopiera fortsätter kopiera från samma baspunkt tills Enter eller Esc. <kbd>Ctrl</kbd>, nedtryckt och släppt ensam, växlar en förflyttning till en kopia och tillbaka, som i SketchUp. Efter en kopia skriver du `*5` (eller `5x`) och trycker på Enter för fem kopior totalt i rad med det avståndet, eller `/5` för fem jämnt fördelade upp till kopian: ett ångrasteg.

Det som har en egen höjd går upp eller ner med förflyttningen: en väggs, pelares eller ett objekts bas, en trappas bas och topp (dess stigning behållen), en balks ovankant, ett golvs överkantsförskjutning, ett taks hammarband; en Studio-solid tar ett flyttsteg. En dörr eller ett fönster glider längs sin vägg.

Det som står på sin nivå (en vägg, en trappa, en pelare, ett golv, en balk, ett räcke, ett tak, en möbel, en dörr eller ett fönster) behåller sin nivå när förflyttningen snäpper från en punkt till en annan: det hamnar där endast i plan, så en trappa flyttad i sitt översta stegs hörn till ett golvs hörn klättrar inte de få centimetrarna mellan trappans stomme och golvets ytskikt (en trappas topp landar redan i liv med ytskiktet på den nivå den klättrar till). För att flytta det uppåt eller nedåt följer eller låser du den blå axeln (↑), eller skriver dx,dy,dz; brickan talar om när nivån behålls. Utan något markerat frågar Flytta och Kopiera efter elementen: klicka på dem i 3D och tryck sedan på Enter.

En dragning i 3D roterar alltid vyn, även när markören är på ett element. För att flytta ett markerat element genom att dra i det trycker du på det och håller stilla ett ögonblick (markören förvandlas till en flyttmarkör), och drar sedan: det flyttas på samma sätt, från punkten du tryckte på, snäppt, och placeras där du släpper. **Vy → Dra för att flytta i 3D** stänger av detta, så att en dragning på markeringen roterar vyn även efter att du hållit stilla.

#### Gizmon

**Vy → Gizmo** (även i **Inställningar → Mus**) sätter en gizmo på markeringen i 3D, i mitten av det som är markerat. Den är ett tillägg: grepp, Flytta och Rotera finns kvar som de är, och den är avstängd tills du slår på den.

- De **röda, gröna och blå pilarna** flyttar markeringen längs X, Y eller Z; **kvadraterna** mellan två pilar flyttar den i deras plan. Ett hörn, en mittpunkt eller en korsning i modellen nära markören ger förflyttningen dess punkt, annars avrundar rutnätets snäppsteg den.
- **Ringarna** vrider den. Den blå ringen (kring lodlinjen) vrider vilket element som helst, precis som Rotera gör; de röda och gröna ringarna, samt de **små vita kuberna** som skalar den (längs en axel, eller åt alla håll med kuben mellan de röda och gröna pilarna), finns där när varje markerat element är en Studio-solid: varje vridning eller skalning blir ett steg på soliden (**Rotera**, **Skala**), listat med dess övriga steg och omgjort när dess skiss ändras. Håll ner <kbd>Shift</kbd> för att hålla en vridning till 15° och en skalning till tiondelar.
- Skriv ett värde medan du drar, eller klicka på ett handtag utan att dra och skriv i rutan som öppnas: en längd för en pil, `a, b` för en kvadrat, grader för en ring (`90` lägger en Studio-solid på sidan), en faktor eller en procent för en skala (`2`, `150%`). <kbd>Enter</kbd> verkställer det, <kbd>Esc</kbd> släpper det.
- Håll ner <kbd>Ctrl</kbd> när du släpper för att lämna originalet där det var och skapa en kopia (förflyttningar och vridningar kring lodlinjen).
- Dra i den **vita pricken** i mitten för att sätta vridpunkten på en punkt i modellen (till exempel ett hörn att vrida kring) utan att flytta någonting; ett dubbelklick sätter tillbaka den i mitten.
- **Värld**, **Lokal** och **Plan** under gizmon vrider den längs modellens axlar, längs det första elementets egen riktning (en väggs linje, ett objekts vridning), eller in på Studio-arbetsplanet när ett sådant är aktivt (Skissa på yta, ett referensplan).

Varje dragning är ett ångrasteg.

![En trappa flyttad i 3D i sitt översta stegs hörn till golvets hörn](shots/model-3d-move.webp)

### Placera element i 3D

Varje verktyg som tar punkter i en plan fungerar i 3D-vyn också: väggar, utfackningsväggar, golv, tak, undertak, bjälklagsöppningar, rum, pelare, balkar, grundläggningar, räcken, golvlister, möbler, hissar, vägar, växter och resten. Punkterna hamnar på den aktiva nivån: markören snäpper mot modellen som en förflyttning gör (ett golvs hörn, en balks ände, mitten av en kant, en DXF:s linjer) och punkten tas rakt under den på nivån, med en streckad linje som visar var när den snäpper ovanför eller nedanför. Punkterna och den kontur de bildar ritas på nivån allt eftersom: en väggs linje, ett golvs kontur som sluts tillbaka till sin första punkt, en båge genom sin tredje punkt. Från den sista punkten härleds de röda och gröna axlarna; → och ← låser dem.

Skriv ett värde när som helst: en längd går från sista punkten åt det håll markören pekar (3000, eller 3000<30 med en vinkel), en rektangels bredd,höjd från dess första hörn. Enter verkställer det, sluter ett golv eller avslutar ett räcke; Backspace tar tillbaka sista punkten; Esc släpper punkterna, och en gång till avslutar verktyget. En dragning vrider fortfarande vyn, så du kan vrida runt modellen mellan två klick. Brickan längst ner anger vilken nivå punkterna hamnar på.

Dörrar och fönster hamnar där du klickar på en väggs yta i 3D, på den plats längs väggen du klickade på.

![En vägg påbörjad i golvets hörn i 3D, med den gröna axeln härledd från dess start](shots/model-3d-wall.webp)

### Grepp och komponenter i 3D

Ett markerat elements grepp (en väggs ändar, ett golvs hörn) dras i 3D som i en plan, och snäpper som Flytta gör: ett hörn först, sedan en mittpunkt, sedan en kant inom räckhåll, sedan de röda och gröna axlarna genom greppets start, sedan en yta. Punkten markeras och namnges vid markören och tas på greppets egen höjd. Skriv en längd eller en vinkel medan du drar, som i en plan; Enter sätter greppet där.

Vissa grepp finns bara i 3D, vart och ett med en liten dubbelpil som visar åt vilket håll det rör sig:

- en markerad väggs **ovankant** (mitt på dess övre kant): dra den uppåt eller nedåt. En vägg vars ovankant går till en våning ändrar sin **Överkantsförskjutning**; en oansluten vägg ändrar sin höjd.
- en markerad väggs två **ytor** (halvvägs upp på vardera sidan): dra tvärs över väggen för att flytta den i sidled; anslutna väggar följer med. På en krökt vägg ändrar ytgreppet radien och behåller centrum.
- ett markerat golvs **ovankant**: dra den uppåt eller nedåt för att ändra dess förskjutning från våningen (dess tjocklek kommer från dess typ).
- ett markerat taks **takfot**: dra den uppåt eller nedåt för att ändra dess hammarband över våningens ovankant.

Dessa grepp snäpper mot hörn, mittpunkter och kanter på andra element, och ytgreppen även mot deras ytor, så att en väggs ovankant kan föras till ett annat elements höjd, eller dess yta riktas in mot en annan yta. Medan du drar skriver du ett avstånd och trycker på <kbd>Enter</kbd>; att släppa är ett ångrasteg. Shift-dra mitten på en konturs kant för att förskjuta hela konturen (se [Bjälklag och tak](floors-roofs.md)).

![En väggs ovankant dragen i 3D, med dess ytgrepp på vardera sidan](shots/grips-3d-wall.webp)

Dra ett kort från **Bibliotek** eller ett verktyg från menyfliksområdet in i 3D-vyn: dess verktyg startar med den typen. Ett verktyg som placeras med ett klick (en pelare, en grundplatta, en möbel, en hiss, en växt) placeras direkt där du släpper det, snäppt mot modellen. Släppt, eller klickat, på ett golv på en annan våning hamnar elementet på den våningen: ett bord ställt på våning 1:s bjälklag tillhör våning 1, oavsett vilken nivå som är aktiv.

## Vrida en plan

En plan kan vridas så att en vägg i vinkel ligger längs skärmen, precis som AutoCADs **PLAN**, Revits roterade beskärning och ArchiCADs **Set Orientation** gör. Planens knapp **Vrid vy** (den vridande pilen i dess list) erbjuder:

- **Nord uppåt (ej vriden)**: planen så som den ritats, med sin X-axel åt höger.
- **Vrid vy…**: den riktning som ska visas horisontell, i grader från X-axeln (30 vrider en vägg ritad i 30° vågrätt).
- **Vrid vyn så att den följer en kant**: klicka på två punkter, till exempel en väggs två hörn; deras riktning blir horisontell, och vrider planen som mest 90°.
- **Följ UKS**: planens horisontella riktning är UCS:ens X-axel, och följer den när UCS ändras (se [Snäpp och hjälpfunktioner](drafting.md#snapp-och-hjalpmedel)).
- **Sann nord uppåt**, när projektet är vridet i förhållande till verkligt norr.

På kommandoraden frågar **PLAN** efter **Aktuellt UCS** (Enter), **Värld** (norr uppåt igen), **Vinkel**, **Kant** eller **Geografisk norr**. Varje ändring är ett ångrasteg. En nivås standardplan blir dess planvy när den vrids, med det som ritats på den.

![Rotera vy i planens list](shots/plan-orientation-menu.webp)

Orienteringen tillhör vyn: den sparas med projektet och vyns ritningsblad, och dess PDF och DXF (i planens egna koordinater) skriver ut den så som skärmen visar den. DXF:en från baspunkten eller i kartkoordinater stannar i de systemen. Allt annat fortsätter fungera vridet: panorering och zoomning, grepp, snäpp, markeringsfönster och korsningsfönster, temporära mått, nyckelplanen (som visar den vridna skärmen på en norr-uppåt-karta) och norrpilen. Orto, polär spårning och rutnätet följer skärmens axlar, eller UCS:ens när en sådan är inställd; inskrivna koordinater stannar i UCS. Texter, etiketter, mått och rumsnamn vrids med planen och förblir läsbara: en text som annars skulle läsas upp och ner vänds rätt där den står, så som ritningspraxis kräver (rättvänd inom ±90°). Skrafferingar vrids så som ritningen ritar dem.

![Ett hus i 30° vridet så att dess frontvägg ligger längs skärmen](shots/plan-orientation.webp)

![Samma plan på sitt ritningsblad, utskriven så som den visas](shots/plan-orientation-sheet.webp)

Endast planer vrids (planritningar, undertaksplaner, grundläggningsplaner, situationsplaner och lägesplaner); en sektion eller en fasad tittar åt det håll dess linje eller sida anger. En vygräns förblir vinkelrät mot planens axlar: på ett ritningsblad visar en plan som vridits annat än ett kvarts varv rutan runt den, och gränsen beskärs i vyn.

## Beskärningsområde

En plan, en sektion, en fasad eller ett referensplan kan beskäras till en rektangel, så som Revits **Beskär vy** gör. I vyns **Vyinställningar** (i dess egenskaper, eller **Vy → Vyinställningar**):

- **Beskär vy** slår beskärningen på eller av. När den slås på första gången ritas området runt det som vyn visar, med en halv meter tillgodo. Endast det som ligger inuti det ritas, med väggarnas och golvens linjer och skrafferingar kapade vid kanten; avslagen ritar vyn allt igen och behåller området till nästa gång.
- **Beskärningsområde synligt** ritar områdets ram, på skärmen och på ritningsblad. Klicka på ramen för att markera vyn: dess hörn och kanter har grepp att dra i, och dess mitt flyttar den hel. Dold ritas eller skrivs ramen inte ut, och vyn förblir beskuren.
- **Beskärningsområde** visar dess hörn (vänster, botten, höger, topp) för exakt inmatning, samt dess storlek.
- **Anteckningsbeskärning** lägger till en andra rektangel runt området, bredare med **Anteckningsförskjutningar** (millimeter på papper: vänster, botten, höger, topp; 10 mm vardera som standard). En anteckning (ett mått, en etikett, en text, en symbol) helt utanför den ritas inte; en som korsar dess kant kapas där. Utan den ritas anteckningar var de än ligger. Ett rums namn och area följer med sitt rum: när rummet delvis ligger innanför området och dess vanliga punkt inte gör det står de i delen inuti; ett rum helt utanför området visar ingendera.

Varje ändring är ett ångrasteg. En nivås standardplan blir dess planvy när den beskärs, med det som ritats på den. Motorn beskär ritningen, så vyns ritningsblad, dess PDF och dess DXF skriver ut vad skärmen visar; på ett ritningsblad är vyporten beskärningsområdet (anteckningsbeskärningen när den är på), utan marginal. En vriden plans område förblir vinkelrätt mot skärmen. En beskuren plan öppnas inramad på sitt område, och **Anpassa** (ZE) ramar in området också. 3D-vyn behåller sin sektionsbox i stället.

![En plan beskuren till västra flygeln, med sin ram visad; måttet utanför anteckningsbeskärningen utelämnas](shots/view-crop.webp)

![Beskär vy i Vyinställningar](shots/view-crop-settings.webp)

## Infällda vyer

En detalj behöver ofta en annan vy bredvid sig i sin egen skala: en väggsektion bredvid planen, en knutpunkt i 1:5 i en sektion i 1:50, en trappas plan i sin sektion. **Vy → Infälld vy** (eller skriv **IV**) ritar valfri annan vy inuti den du befinner dig i, levande: klicka där den ska vara och välj sedan vyn i listan (varje plan, sektion, fasad och referensplans vy, samt varje nivås egen plan). Den ritas där runt ditt klick, i den visade vyns egen skala, så att den har den storlek den har på sitt eget ritningsblad, i en tunn ram med sitt namn och sin skala under sig.

- **Den följer modellen.** Den infällda vyn är den andra vyn ritad så som den ser ut nu: ändra en vägg så ändras båda vyerna. En infälld vy visar inte de infällda vyerna i den vy den visar.
- **Rita över den, så hamnar det i den vyn.** Ett mått, en text, en linje, en rektangel eller ett armeringsjärn som ritas över en infälld vy läggs i den vy som den infällda vyn visar, i dess egna koordinater, så att det passar det som ritas där och syns i den vyn också. I en plan gör anteckningsverktygen (Rita, Anteckna, Enkel armering) detta; modellverktygen (väggar, golv) stannar på planen.
- **Redigera genom den.** Det som ritats på den visade vyn markeras genom den infällda vyn; dess grepp finns där den infällda vyn visar dem, och att dra i ett, eller i själva formen, ändrar det i dess egen vy, i dess egen storlek.
- **Flytta den** i dess grepp (dess punkt), eller med Flytta.
- **Dess egenskaper** (markera dess ram): **Visad vy** byter vy; **Skala 1:** ger den en egen skala (tomt: den visade vyns); **Ramad** ritar eller döljer dess ram och titel; **Pennvikt**, **Linjefärg** och **Linjetyp** ritar dess ram som du väljer (valfri av projektets linjetyper, även en punktstreckad; **standard** är projektets, se nedan); **Beskär** skär den till en del av den visade vyn: dra i beskärningens hörn i vyn. Den visade vyns eget beskärningsområde behålls också.

Varje ändring är ett ångrasteg. Motorn ritar den infällda vyn tillsammans med vyn, så ritningsblad, PDF och DXF skriver ut den så som skärmen visar den, med dess linjer kapade till sin beskärning, och det som den visade vyn behåller för skärmen (dess referensplan) utelämnas på papper. Synlighet / Grafik visar eller döljer infällda vyer tillsammans med detaljhänvisningarna.

![En plan med sin väggs sektion infälld i 1:20, beskuren, med ett mått ritat över den](shots/inset-view.webp)

## Detaljhänvisningar

<!-- video detail-callouts -->

En grundläggning, en takfot, ett fönsters överkant: vissa delar behöver ritas om större, med alla sina mått och anteckningar. **Vy → Detaljhänvisning** (eller skriv **DC**) hänvisar till ett område i en plan, en sektion eller en fasad, så som Revits och ArchiCADs callouts gör: rita en rektangel runt det (två motstående hörn). Verktygets list ritar i stället en **Cirkel** (dess centrum, sedan en punkt på den) eller en **Polygon** (dess hörn, sedan Enter).

Lapin skapar en **detaljvy** av det: en vy av samma slag, med inställningarna från den vy den kallades ifrån, beskuren till området, i en större skala (1:20, eller projektets nästa standardskala under vyns; välj en annan i listen) och på den finaste detaljeringsnivån. Den listas i projektutforskaren under **Detaljer**, namngiven Detalj 1, Detalj 2 och så vidare (byt namn på den som på vilken vy som helst).

- **Det är en verklig vy.** Mått, texter, etiketter, ritade linjer och skrafferingar som ritas i den stannar i den, och dess Synlighet / Grafik är dess egen. Dess modell förblir levande: ändra en vägg så visar detaljen det. När den vy den kallades ifrån ändrar sitt snitt, sitt intervall eller sin linje (en sektion flyttad) följer detaljen med; dess skala, beskärning och grafik förblir dess egna.
- **Hänvisningsmarkeringen.** Vyn du ritade i visar gränsen, en hänvisningslinje och ett huvud med detaljens nummer och dess ritningsblad: ”3 / A-501” när detaljen har placerats på ett ritningsblad, ”–” innan dess. Det ändras av sig självt när detaljen placeras, flyttas till ett annat ritningsblad eller numreras om. Välj ditt eget huvud i dess **Markörsymbol** (platsen Huvud för detaljhänvisning, även för hela projektet i Ritstandarder); Lapins Detaljbubbla skriver numret över ritningsbladet.
- **Öppna detaljen.** Dubbelklicka på detaljhänvisningen, eller markera den och högerklicka → **Öppna vy**, eller **Öppna vy** i dess egenskaper.
- **Forma om den.** Markera detaljhänvisningen: dra i dess hörn, kanter eller mitt (en cirkels centrum och radie, en polygons hörn) så beskärs detaljen på nytt; dra i dess huvud för att flytta det bort från gränsen. Att ändra detaljens egen beskärning i dess Vyinställningar flyttar en rektangulär detaljhänvisning med den.
- **Hänvisa till en vy som redan finns.** Välj en vy i listan **Hänvisa till** i listen (en ritningsvy, en annan detalj) innan du ritar, eller i detaljhänvisningens egenskaper: detaljhänvisningen pekar på den och skapar ingen vy, som Revits reference callouts. Huvudet skriver den vyns nummer och ritningsblad.
- **Radera den.** Att radera en detaljhänvisning frågar om dess detaljvy också ska bort, eller stanna kvar. Att radera detaljvyn från projektutforskaren tar dess detaljhänvisningar med sig.
- **Gränsens linje.** I detaljhänvisningens egenskaper ritar **Pennvikt**, **Linjefärg** och **Linjetyp** dess gräns så som du väljer: en 0,5-penna, röd, punktstreckad eller en av projektets egna linjetyper (Ritstandarder → Linjetyper). **standard** tar projektets.

Projektets egen standard för båda finns i **Hantera → Ritningsstandarder → Projekt**: **Gräns för detaljutropare** och **Ram för inskjuten vy**, var och en med sin penntjocklek, färg och linjetyp. Ett fält som lämnas tomt där är Lapins eget: en detaljhänvisnings gräns 0,35 svart (grå och streckad medan den inte hänvisar till någon vy), en infälld vys ram 0,18 grå. En detaljhänvisnings eller en infälld vys eget val går före projektets; huvudet, dess hänvisningslinje och den infällda vyns titel behåller sin färg. En standardfil (.lapinstandards) bär med sig standarderna, som förs in med projektets alternativ.

Varje ändring är ett ångrasteg: att rita en detaljhänvisning skapar den och dess detaljvy i ett enda steg. Motorn ritar markeringen med vyn, så ritningsblad, PDF och DXF skriver ut den så som skärmen visar den; Synlighet / Grafik visar eller döljer den med **Utsnitt**. En cirkel eller en polygon beskär detaljen till rektangeln runt den.

![En plan med en detaljhänvisning på ett vägghörn, och detaljen i 1:20 bredvid den](shots/callout.webp)

## Ritningsvyer

Vissa ritningar hör inte till någon nivå: en typisk väggsektion, en trappas stegnos, en attikas plåtbeslag, en standardanmärkning. En **ritningsvy** är en egen rityta för dem, skild från varje nivå och från modellen, som Revits drafting views: det du ritar i den är allt den visar. Skapa en med **+** bredvid **Ritvyer** i projektutforskaren (under varje uppsättning), eller **Vy → Ritningsvy**: den får namnet *Ritningsvy 1*, *Ritningsvy 2*… (byt namn på den som på vilken vy som helst, F2 eller högerklick → **Byt namn**), ritas i 1:20 tills du väljer en annan skala, och öppnas direkt.

- **Rita i den.** Varje verktyg under Rita och Anteckna fungerar där precis som i en plan: linjer, polylinjer, bågar, skrafferingar och fyllningar, texter, mått, symboler och tabeller. **Arkiv → Importera** hämtar in en DXF, en PDF eller en bild i den, att kalkera över eller behålla som den är.
- **Dess skala.** Skalväljaren överst i vyn ställer in den, som för vilken vy som helst; texter, mått och linjetyper följer den, och likaså det ritningsblad den ligger på.
- **På ett ritningsblad.** Dra den från projektutforskaren till ett ritningsblad, eller högerklicka på den → **Placera på ritningsblad…**: den får en vyport, en titel och ett nummer som vilken vy som helst (se [Ritningsblad](sheets.md)). Motorn ritar den, så ritningsbladet, dess PDF och dess DXF skriver ut den så som vyn visar den.
- **Peka en detaljhänvisning på den.** En detaljhänvisnings lista **Hänvisa till** erbjuder ritningsvyerna: detaljhänvisningens huvud skriver då ritningsvyns nummer och ritningsblad (se [Detaljhänvisningar](#detail-callouts)).
- **Kopiera eller radera den.** Högerklick → **Duplicera med detaljering** kopierar den med allt som ritats i den; **Duplicera vyn (dess inställningar)** skapar en tom med dess inställningar. Att radera den tar det som ritats i den med sig, i ett ångrasteg; en ritningsvy på ett ritningsblad tas bort från ritningsbladet först, som vilken vy som helst.

Att skapa en är ett ångrasteg. Ritningsvyer hålls isär från **Referenser** (ritningar som visas under eller över planer): de stannar i sin egen grupp i projektutforskaren.

## Vad en vy visar

Fliken **Vy** ställer in vad vyn framför dig visar och hur den ser ut.

**Rutnät** (<kbd>F7</kbd>) döljer eller visar planens bakgrundsrutnät, och **TUNN** i kommandoradens list (<kbd>TL</kbd>, *Tunna linjer*) ritar varje linje en pixel tjock, för att läsa en tät ritning. Båda gäller enbart skärmen: ritningsblad, PDF och DXF behåller sina pennor, och snäppet till rutnätet finns kvar. 3D-vyns markrutnät följer samma växel.

![Fliken Vy](shots/ribbon-view.webp)

- **Vyinställningar.** Vyns disciplin och stil, dess intervall (snitthöjd och djup) samt dess grafik.
- **Vystilar.** (Var och en anger också minsta skrafferingsavstånd, småskaliga snitt och materialgrafikuppsättning: se [Materialgrafik](material-graphics.md).) Arkitektur, Konstruktion (enbart kärnorna), Installationer eller din egen. Varje stil väljer vilka skikt som ritas (dess partiella strukturvisning, för planer, sektioner och 3D-vyer var för sig) och hur material möts.
- **IFC 2D-symboler.** Element som importerats eller länkats från en IFC-fil och som har med sin egen planritning (ett fotavtryck, en dörrs slaglinje, en armaturs symbol, med filens färger, fyllningar och texter) ritar den i planer i stället för sitt snitt. Avmarkera den i Vyinställningar (eller i en vystil) för att rita deras 3D-snitt i stället.
- **Synlighet** (<kbd>VV</kbd>) och **Grafik** (<kbd>VG</kbd>). De visar eller döljer kategorier och ställer in deras pennor, linjetyper och fyllningar; en kategoris underkategorier samt filtren ställer också in snittskraffering och fyllning ([Materialgrafik](material-graphics.md)).
- **Dela** och **Fönster.** De visar två vyer sida vid sida, eller öppnar en vy i ett separat fönster.
- **Visningskvalitet.** Hur 3D-vyn renderas (**Ritning**, **Medel**, **Realistisk** eller **Diagram**, sparat på den här datorn: se *Realistisk, med solen*), samt dess upplösning och effekter vid rörelse, allt sparat på den här datorn. **Visningsprecision** (en knapp i den, och i Projektinställningar → **Projekt**) är hur 3D-vyn ritar delar med många trianglar (en importerad växt, möbler, rör) när de är långt borta. **Balanserad** ritar en avlägsen del grövre bara där skillnaden är under en pixel. **Snabb** låter den avvika upp till 3 pixlar, för stora modeller och långsammare datorer. **Exakt** ritar varje del så som den är. Precisionen hör till projektet. Modellen, dess ritningar, exporter och mängder görs aldrig grövre: en kurva består av raka stycken som avviker högst en millimeter från den.
- **Sol och skuggor.** 3D-vyns sol på en dag vid en timme, som lyser upp den med sina skuggor, sparad med vyn (se *Realistisk, med solen*).

![Visningskvalitet](shots/display-quality.webp)

### Partiell strukturvisning

Varje vy anger vilka skikt av väggar, golv och tak den ritar, precis som ArchiCADs partiella strukturvisning gör. **Partiell bärverksvisning** erbjuder fyra förval:

- **Hela modellen**: varje skikt, så som det är byggt;
- **Utan ytskikt**: ytskikten utelämnade (puts, spackel, golvbeläggningar och avjämningsmassor vars **Kategori** är **Ytskikt**), och tillsammans med dem de ytskikt som lagts som egna element: ett rums golv-, vägg- och takytor, golvlister, en beklädnad som är golvbeläggning, fasadbeklädnad eller innertak, samt ett länkat element gjort helt av ett ytskiktsmaterial; isolering, tätskikt och stomme ritas;
- **Endast kärna**: enbart kärnorna, mellan sina avgränsningar; isoleringen tas bort också, liksom ett element gjort helt av isolering eller av ett tätskikt;
- **Endast kärnan i bärande element**: kärnorna enbart i de bärande elementen. Ett element som inte bär last (en mellanvägg, en beklädnad, ett rums ytskikt) ritas inte alls, och dörrar, fönster och öppningar i en utelämnad vägg försvinner med den. En vägg bär last om inte **LoadBearing** är avmarkerad i dess egenskaper (Pset_WallCommon), på den eller på dess typ, eller om dess IFC-typ är en mellanvägg (PARTITIONING): så en vägg som inte säger något ritas, och förvalet går att använda innan varje vägg har märkts. Avmarkera **LoadBearing** på dina mellanväggstyper. Pelare, balkar, grundläggningar, golv och tak bär last om de inte säger att de inte gör det. Konstruktionsanalysen behåller sin egen regel: där bär en vägg som inte säger något last bara när den är av murverk eller betong med en kärna på 10 cm eller mer, och de övriga är mellanväggar vars tyngd går ner på golven (se [Konstruktionsanalys](analysis.md)).

Ett ytskikt är ett skikt vars egen **Kategori** i sin typ är **Ytskikt**, annars det skikt vars materials kategori är det (**Hantera → Material**). I ett nytt projekt ritas planer utan ytskikt, och sektioner, fasader och 3D-vyer visar hela modellen, den klassiska uppsättningen för arkitektritningar: putsen utelämnad ur planer medan värmeisoleringen syns, sektioner och detaljer med allt. Ett projekt skapat tidigare ritar som det gjorde.

**Hantera → Vystilar** ställer in det för varje stil var för sig: **Bärverk i planritningar**, **Bärverk i sektioner** (sektioner och fasader) och **Bärverk i 3D** (3D-vyer och resten), så varje vy av stilen följer med. En vy ställer in sitt eget val i **Vyinställningar**, och knappen bredvid tar stilens igen. Det finns också överst i en plan, en sektion eller en fasad, bredvid skalan: välj ett annat förval där, i ett steg att ångra. På ett ritningsblad väljer du en placerad ritning så visas dess förval där också, så att varje ritning på ett ritningsblad anger sitt eget. En nivås plan utan egen vy blir nivåns planvy med det.

En plan tillämpar det på vad dess snittplan skär: ett golv sett under snittet visas som det är, med sitt ytskikt överst, liksom ett rums golvytskikt och dess golvlister, medan rummens väggytskikt som planet skär utelämnas. Ritningsblad, PDF, DXF och snäppen följer det som ritas: en plan utan väggytskikten snäpper mot kärnornas ytor. Modellen är oförändrad: mängder och IFC behåller varje skikt och varje ytskikt. Ett projekt skapat tidigare ritar sina rums ytskikt och golvlister som det gjorde: kryssa i **Ytskiktselement** i **Hantera → Vystilar** för att utelämna dem tillsammans med ytskiktslagren, som ett nytt projekt gör.

![Hantera → Vystilar: partiell strukturvisning för planer, sektioner och 3D-vyer](shots/view-styles-structure.webp)

![Partiell strukturvisning överst i en plan, bredvid skalan](shots/structure-picker.webp)

![En plan med enbart kärnan: väggarna är sitt tegel](shots/structure-plan-core.webp)

![En sektion med hela modellen: väggarnas puts och golvets beläggning och avjämning](shots/finishes-section.webp)

**Per elementslag.** Under förvalet har **Vyinställningar** för en plan, en sektion eller en fasad **Väggytskikt** och **Golvytskikt**, och **Hantera → Vystilar** har **Väggytskikt i planer**, **Golvytskikt i planer**, **Väggytskikt i sektioner** och **Golvytskikt i sektioner**: avmarkerade utelämnar vyn även väggarnas eller golvens ytskikt (samt rummens vägg- eller golvytskikt) oavsett sitt förval. Alla är ikryssade som standard. Polska ritningar, till exempel, skrivs ut med planer utan några ytskikt och sektioner med golvens ytskikt men inte väggarnas: planer **Utan ytskikt**, sektioner **Hela modellen** med **Väggytskikt i sektioner** avmarkerad.

### Synlighet / Grafik

**Synlighet** (<kbd>VV</kbd>) eller **Grafik** (<kbd>VG</kbd>) öppnar Synlighet / Grafik för vyn framför dig, för en plan, en sektion, en fasad eller en 3D-vy. Det den döljer döljs på vyns ritningsblad, i dess PDF och DXF, och även i en 3D-export.

- **Modellkategorier.** Varje kategori visas eller döljs, med sin linjefärg, linjebredd, fyllning och snittskraffering. Pilen bredvid en kategori öppnar dess underkategorier: en väggs, ett golvs eller ett taks **Kärna**, **Ytskikt**, **Isolering**, **Membran** och **Övriga lager** (efter varje skikts material och dess kategori i Hantera → Material), ett taks **Takstomme** (taksparrar, takåsar, takstolar, hammarband) och **Takbeläggning** (taktäckningen och underlagstaket), en dörrs eller ett fönsters **Smygar**. Avmarkera **Ytskikt** under **Väggar** så försvinner putsen medan teglet stannar kvar. Avmarkera **Takbeläggning** i en plan som tittar ner på ett tak så ritas dess bärverk: en takstols-/taklagsplan, med taket bevarat helt. En speglad takplan ritar ett tak över den sett underifrån, dess bärverk och undersidan av dess underlagstak. Armering, rumsytskikt (Beklädnader), formsättning, byggnadsställningar, installationer, stålförband, hissar och solskydd är egna kategorier.
- **Skiktlinjer.** Linjerna som ritas mellan skikten i ett skuret element (en väggs puts och tegel, ett golvs avjämning och platta) har sin egen **penna** (från penntabellen), **linjetyp** och **färg**, i kolumnen **Skiktlinjer** för en kategori; konturen behåller snittlinjerna. Lämnade tomma ritas de som tidigare: tunnare än konturen, eller som kategorins snittlinjer när de är inställda (× sätter tillbaka dem). För hela projektet har **Hantera → Objektstilar** en kolumn **Skiktlinjer** bredvid **Snitt** och **Projektion**; en vys inställning vinner över den. Ett materials egna linjer (**Hantera → Material → 2D-grafik**) och en väggtyps skikts **Pennor per skala** ([Väggtyper](walls.md#vaggtyper)) vinner över båda, i vyns skala.
- **Överliggande linjer, och alla kategorier på en gång.** Det som ligger ovanför en plans snitt (en balk, ett trapplopp över snittet, en plattas kant över en öppning) ritas med linjerna **Ovanför**: streckade och grå som standard. Deras penna, färg och linjetyp ställs in per kategori i **Hantera → Objektstilar**, och dess första rad, **Alla kategorier**, ställer in dem för varje kategori vars egen rad lämnar dem tomma. Där överliggande konstruktioner ritas punktstreckade (som i Finland) väljer du **dashdot** i kolumnen **Ovanför** under **Alla kategorier**: trappor, balkar, plattor och allt annat ovanför snittet följer med, på skärmen, på ritningsblad, i PDF och DXF. En kategoris egen rad och en vys Synlighet / Grafik vinner fortfarande över den.
- **Anteckningskategorier.** Mått, texter, etiketter, rumsetiketter, axelnät, nivåer, sektions- och fasadmarkeringar, detaljhänvisningar, referensplan, vygränser och teckenförklaringar, var och en visad eller dold i denna vy, samt **Nordpilar och skalstockar**. **Endast den här vyns egna anteckningar** utelämnar det som kommer från annat håll (axelnäten, nivåernas markörer, rummens stämplar, andra vyers sektions-, fasad- och detaljhänvisningsmarkeringar) och behåller vyns egna texter, mått, etiketter, symboler, norrpil och skalstock. För att dölja en enda anteckning markerar du den och väljer **Dölj i vyn**.
- **Sortera A–Ö.** Rutan i slutet av flikarna listar modell- och anteckningskategorierna i bokstavsordning, på gränssnittets språk; en kategoris underkategorier stannar under den. Av, ligger de i Lapins egen ordning. Lapin kommer ihåg valet.
- **Importerade kategorier.** Varje DXF importerad i vyn, efter sin fil: visad, i halvton, och dess lager ett efter ett (pilen bredvid den). En PDF eller en bild som kalkerats över vyn visas eller döljs här också.
- **Filter.** Regelbaserade, som i Revit: **Nytt filter**, sedan dess regler, i den editor som Snabbmarkering använder (se [Snabbmarkering](interface.md#snabbmarkering)): ett elements IFC-klass, kategori, typ, namn, material, våning, grupp, länkade fil, fas skapad eller riven, fördefinierad typ, en parameter som text, som *Brandklass* eller *Pset_WallCommon.IsExternal*, eller valfritt fält i projektet; är, innehåller, börjar med, är större än, är mellan, är en av, har ett värde…; alla eller någon. Vyn använder filtren i sin lista i tur och ordning; det första som fångar ett element avgör om det visas. **Hantera → Vyfilter** öppnar den här fliken.
- **Länkar.** Varje länkad fil, med **Visad** och **Halvton** enbart för denna vy. **Visning** är **Efter värdvy** (länken tar denna vys kategorier) eller **Anpassad**: då ger **Kategorier…** länken sina egna kategorier, underkategorier och IFC-klasser i denna vy. En arkitekts plan döljer konstruktionslänkens armering; en konstruktörs döljer arkitektlänkens ytskikt.
- **IFC-klasser.** Klasserna för projektets egna element, visade eller dolda.
- **Grafiska åsidosättningar.** En kategori tar också ett **Mönster** för sina snitt- och projektionslinjer, **Halvton** och en **Transparens** (i 3D, 0 ogenomskinlig till 95); en anteckningskategori en **Färg** och **Halvton**; ett filter en **Färg**, ett **Mönster**, **Halvton** och en **Transparens** för det som det fångar, där det första filtret i listan ger vart och ett. **Detaljeringsnivå** är nästa punkt.
- **Detaljeringsnivå (LOD).** Ett sätt att betrakta vyn, aldrig hämtat från skalan: en vy ritas på den nivå dess stil ger den (Hantera → Vystilar: 350, en konstruktionsstil 400) eller på sin egen (Vy → Vyinställningar, eller överst i Synlighet / Grafik, även en 3D-vys). **LOD 100** (volym) ritar väggar, golv och tak som en enda kontur skrafferad som sin kärna, stålstänger som en enkel linje längs sin axel, och en dörr eller ett fönster som sin öppning och sin slaglinje; **LOD 200** (skikt) lägger till skikten, samt karmar och bågar på dörrar och fönster förenklade (inga spröjs, inga beslag); **LOD 300** (detaljer) deras fulla profiler och deras detaljer (smygar, fönsterbleck, omfattningar, trösklar, fönsterbänkar, beslag, fönsterluckor, galler) samt öppningarnas inklädnader; **LOD 350** (förband) stålförbandens plåtar, bultar och förankringsbultar; **LOD 400** (tillverkning) en länkad konstruktionsmodells armeringsjärn och stålstängernas verkliga tvärsnitt: hålkälsradier, tåradier, lutande flänsar. Ett projekt skapat tidigare behåller hur dess vyer ritades: varje vy får den nivå dess skala gav den då (1:50 LOD 400, 1:100 LOD 200, 1:200 LOD 100), en 3D-vy LOD 400. En länkad eller importerad IFC:s väggar och golv delas upp efter de skiktuppsättningar deras fil ger dem, så att deras **Ytskikt**, **Isolering** och **Kärna** döljs som en nativ väggs och Konstruktionsstilens ritning med enbart kärnor når dem; en väggs puts som kommit som en egen del, eller en beklädnad av ett enda ytskikt, följer med **Ytskikt**. Varje 3D-vy utelämnar **Armering** tills den visas.

Inställningarna hör till vyn, eller till en namngiven uppsättning som flera vyer delar (**Spara som uppsättning…**). En vystil kan namnge en uppsättning (Hantera → Vystilar): en vy utan egna inställningar tar sin stils uppsättning, som Revits view templates gör; **Gör dem till den här vyns egna** startar dess egna utifrån den. Ge en vy en annan stil så tar den den nya stilens uppsättning, även om den själv hade tagit en uppsättning; endast grafik som verkligen ändrats i vyn stannar som dess egen. **Återställ till stil** (visas när stilen namnger en uppsättning och vyn inte följer den) släpper vyns egna inställningar och uppsättning, och vyn följer sin stils uppsättning igen.

Medan en vy följer en uppsättning som andra vyer också använder säger en anmärkning överst i dialogrutan det, med antalet vyer som använder den: att avmarkera en kategori eller ändra en rad där ändrar uppsättningen i varenda en av dem. **Gör dem till den här vyns egna** behåller ändringen för denna vy; **Fortsätt redigera den delade uppsättningen** stänger anmärkningen och lämnar en smal påminnelse.

![Synlighet / Grafik: en uppsättning delad av två vyer](shots/vg-shared-set.webp)

![Synlighet / Grafik: en väggs ytskikt avstängda](shots/vg-categories.webp)

![En länkad konstruktion visad anpassat i en vy](shots/vg-links.webp)

![Ett filter som döljer vad dess regler fångar](shots/vg-filters.webp)

![Anteckningskategorier](shots/vg-annotations.webp)

![En DXF-import per lager](shots/vg-imports.webp)

![Ett filters färg och mönster i planen](shots/vg-overrides.webp)

![Planen med sitt filter](shots/vg-plan.webp)

![En plan på sin stils LOD 350: väggarnas skikt och fönstrets detaljer](shots/detail-fine.webp)

![Samma plan på LOD 100: en enda kontur skrafferad som kärnan](shots/detail-coarse.webp)

### Grafik i denna vy

**Grafik i den här vyn…** ställer in hur ett enskilt element ritas i en enskild vy, precis som Revits *Override Graphics in View → By Element*. Markera ett eller flera element (en grundsula, en pelare, en vägg, ett golv, valfritt element) och högerklicka i en plan, en sektion eller en fasad, sedan **Grafik i den här vyn…**; eller, i **Egenskaper**, öppna gruppen **Grafik i vyn** och tryck på **Grafik i den här vyn…**. Den gruppen anger också om elementet har egen grafik i vyn framför dig, och dess återställningsknapp tar bort den.

![Gruppen Grafik i vy i Egenskaper](shots/element-graphics-properties.webp)

Dialogrutan ställer in, för de markerade elementen i vyn framför dig:

- **Snitt** (planer, sektioner): **mönster** (som materialet, inget eller ett mönster), dess **skala** (1 är mönstrets egen storlek), dess **vinkel** och **fyllning** (som materialet, ingen eller en färg).
- **Synliga ytor** (fasader): samma fyra, för de ytor som en fasad ser. Sätt mönstret till **inget** så ritas en skrafferad fasad slät.
- **Skraffering**: skrafferingens **färg** och **halvton**.
- **Snittlinjer** och **Projektionslinjer**: **färg**, **tjocklek** i mm och **linjetyp**.
- **Halvton**: hela elementet ritat i grått.
- **Tillämpa på**: **denna vy**, eller **varje plan, sektion och fasad**.

![Dialogrutan Grafik i denna vy: väggens snitt oskrafferat och fyllt svart](shots/element-graphics-dialog.webp)

**Tillämpa** är ett ångrasteg. **Återställ** tar de markerade elementen tillbaka till sitt materials grafik och vyns.

Detta är den starkaste nivån: den vinner över materialets grafik (Hantera → Material → 2D-grafik, se [Materialgrafik](material-graphics.md)) och över vyns Synlighet / Grafik, dess kategorier, underkategorier och filter. Den stannar med vyn, inte med en grafikuppsättning eller en vystil. Ritningar, ritningsblad, PDF och DXF skriver ut vad den ställer in.

**Kopior behåller den.** Ett kopierat element tar med sig originalets grafik i varje vy som har den, även i 3D: Kopiera (och dess upprepning, `*5`), Matris, Kopiera till våningar, Förskjut, en dörr eller ett fönster kopierat längs sin vägg eller med sin vägg, en grupp eller en komponent som kopieras. Den ingår i kopians ena ångrasteg. **Matcha egenskaper** (<kbd>MA</kbd>) för den vidare också, under **Grafik i vyer**.

![En plan med en väggs snitt oskrafferat och fyllt svart](shots/element-graphics-plan.webp)

### Punktmoln i vyer

Ett länkat punktmoln (*Import och export*, Punktmoln) visas i varje vy. En **plan** ritar den skiva dess snitt tar, 10 cm runt snittplanet, som prickar under väggarna; en **sektion** skivan strax bakom sitt plan; en **fasad** varje punkt den vetter emot, de närmaste längst fram. Prickarna har skanningens egna färger, mörknade för att vara läsbara på papper, och de skrivs ut på ritningsblad och i PDF:en så som skärmen visar dem. Deras punkter är snäppunkter: rita väggar över en skannings skiva så landar de på dess ytor. I **3D-vy** snäpper placeringsverktygen och Flytta mot molnets punkter som mot hörn. En ny plan öppnas inramad på modellen, eller på molnets skiva när den inte har något annat; bara den del av skivan som syns på skärmen ritas, så att en skanning av en hel stadsdel förblir snabb när du zoomar in på en enda byggnad.

**Synlighet / Grafik** (<kbd>VV</kbd>) har en flik **Punktmoln**: per moln, enbart för denna vy, **Visad**, **Halvton**, dess **Färger** (som sin länk, RGB, intensitet, höjd eller klassificering), **Skivan** en plan eller sektion ritar (cm, upp till 100 m: en flygburen skannings fasader behöver en tjock skiva), samt **Klasser…**: de ASPRS-klasser dess punkter har (mark, växtlighet, byggnad, brus…), var och en visad eller dold. En 3D-vys flik styr vad 3D ritar. **Exportera 3D…** tar ett urval av de visade molnen (högst 5 miljoner punkter) som punkter i GLB och glTF när **Punktmoln** är ikryssad; ingen annan export bär med dem.

![En skannings skiva i planen, en vägg kalkerad över den](shots/point-cloud-plan.webp)

![Synlighet / Grafik: ett molns växtlighet dold i en vy](shots/point-cloud-vg.webp)
