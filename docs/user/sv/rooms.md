---
title: Rum och rumsfärger
order: 45
summary: Placera ut rum med ett klick innanför väggar, namnge och numrera dem, och färglägg eller skraffera dem på en plan efter funktion eller avdelning, med en förklaring.
---

## Placera ut ett rum

Välj **Arkitektur → Rum** (<kbd>RM</kbd>) och klicka inuti ett utrymme som omsluts av väggar. Lapin hittar rummets kontur mellan ytorna på de väggar, glasväggar och pelare som omger punkten. Dörrar öppnar inte rummet: det sluter sig tvärs över dem. En pelare som står i rummet räknas bort från dess area.

Rummet följer med sina väggar. Flytta en vägg så växer eller krymper rummet med den. Om en vägg tas bort och inget längre sluter sig runt rummet behåller det den kontur det hade, och dess rumsstämpel blir röd. **Arkitektur → Uppdatera rum** lagrar de konturer som rummen hittar nu.

För ett utrymme utan väggar runt om, såsom en terrass eller ena änden av en öppen planlösning, använder du **Rum efter kontur** och klickar ut dess hörn. Det rummet behåller den kontur du ritar.

![En plan med två rum färglagda efter funktion och en färgförklaring](shots/rooms-plan.webp)

Ett ritat rums kanter kan vara krökta, precis som ett bjälklags: listen **Rum efter kontur** ritar en **Polygon** vars kanter kan vara bågar (**Bågar (Space)**), en **Rektangel** eller en **Cirkel**, och högerklick på det markerade rummet erbjuder **Gör till båge**, **Gör rak**, **Avrunda hörn…** och **Fasa hörn…**. Dess area och omkrets mäts längs de verkliga bågarna, och i IFC är dess rums profil den verkliga kurvan. Ett rum som hittats från sina väggar följer dem, så dess kontur redigeras inte på det här sättet.

**Ändra → Dela element** skär ett ritat rum i två delar längs en linje genom två punkter: den del du klickar på behåller rummet, den andra blir ett nytt rum med våningens nästa nummer, och deras areor summerar till ursprunget. **Ändra → Trimma/Förläng element** trimmar det mot en rak gräns. Ett rum som hittats från sina väggar delas i stället med en rumsavgränsningslinje.

![Ett ritat rum med en krökt kant och ett avrundat hörn, ett runt rum och en balkong med krökt framkant](shots/rooms-curved.webp)

## Rumsavgränsningslinjer

Ett kök och vardagsrum i öppen planlösning, de två ändarna av en hall, ett galleris vilplan: utrymmen utan vägg emellan som ändå ska vara egna rum. **Arkitektur → Rumsavgränsning** (<kbd>LS</kbd> för en linje) ritar en linje som avgränsar rum precis som en vägg skulle göra, utan egen kropp: en **linje** (kedjad, där varje klick blir starten på nästa; ställd till **Båge** i kommandoradens list blir den en båge: dess start, dess slut, en punkt den passerar genom), en **polylinje** (dess hörn, sedan <kbd>Enter</kbd>), en **rektangel** (två motstående hörn: zonen innanför blir ett eget rum) eller en **cirkel** (dess centrum, en punkt på den). Rita den från vägg till vägg; en ände ett hårstrå från en väggs yta sluter ändå an mot den.

![Ett kök och vardagsrum i öppen planlösning delade av en rumsavgränsningslinje, vart och ett med egen area](shots/room-dividers.webp)

Rummen runt omkring hittar sina konturer på nytt med en gång, utan **Uppdatera rum**: ett 6 × 4 m rum delat av en linje rakt över mitten blir två rum på 3 × 4 m, vart och ett med egen area, stämpel och ytskikt; placera ut ett rum på den andra sidan med **Rum**. Flytta linjen (rita den igen) eller ta bort den så följer rummen med: borttagen blir rummet helt igen. Rummen på ömse sidor möts exakt på linjen, så deras areor summerar till hela rummet. En linje som slutar mitt i ett rum avgränsar ingenting och ändrar ingenting.

En avgränsningslinje avgränsar golvet men är ingen vägg: ett rums **väggytskikt** och dess **golvsockel** stannar där de möter den och löper enbart längs väggarna, och ytskiktets mängder (puts, kakel, färg) utelämnar linjens längd. Golvbeläggningen täcker fortfarande hela rummet ända fram till linjen.

På planer för dess våning ritas den som en tunn streckad linje; den saknar kropp, så 3D-vyn, sektioner och byggnadens mängder lämnar den utanför (dess längd finns i dess egna mängder). Uppritade linjer blir också rumsavgränsningslinjer: **Rita → Konvertera → Konvertera till…**, **Rumsavgränsningslinjer**. I IFC är den ett **IfcVirtualElement** (BOUNDARY i IFC 4.3) med sin linje som en FootPrint-kurva, vilket Lapin läser tillbaka som en rumsavgränsningslinje.

## Ett rums egenskaper

Markera ett rum genom att klicka på dess stämpel eller var som helst inuti det. I egenskapspanelen:

- **Namn** och **Nummer.** Nya rum numreras per våning: 101, 102… på bottenvåningen. Ett rums namn är dess funktions namn tills du ger det ett eget; tömt går det tillbaka till funktionen.
- **Funktion**, **Avdelning** och **Golvbeläggning.** Skriv vad som helst, eller välj ett värde som andra rum redan har.
  Lämnad tom är ett rums **Golvbeläggning** med rumsytskikt dess ytskikts golv (materialet i dess översta skikt, visat gråtonat i fältet): dess etikett, dess formler och dokument läser `{finishFloor}` som det tills du skriver ett eget.
- **Höjd.** Tomt betyder våningens höjd.
- **Innertak**: vad rummets tak är. **bjälklaget ovanför** (standard) mäter det upp till bjälklaget, under dess rumsytskikts takskikt. **undertaket** använder undertaket över rummet, när det finns ett ([Undertak](ceilings.md)): rummets **Färdig rumshöjd** är undertakets undersida över dess färdiga golv, dess volym går upp till det, och dess väggars ytskikt som satts att gå upp till innertaket stannar under det (ytskiktets egna takskikt stannar under bjälklaget, i installationsutrymmet).
- **Egen färg** och **Egen skraffering** åsidosätter färgschemat för just det här rummet, och **Egen opacitet** dess färgs opacitet (tomt: som dess schema).

Mängderna nedan visar rummets nettoarea (utan pelarna; med ett rumsytskikt, fram till ytskiktet: se [Rumsytskikt](#room-finishes)), dess omkrets och dess volym. Dra greppet på stämpeln för att flytta stämpeln.

![Ett rums egenskaper](shots/room-properties.webp)

## Dörrar och fönster från rummet

Du kan välja ett rums dörrar och fönster direkt från själva rummet. Kryssa i **Dörrar och fönster från rummet** i dess egenskaper, som är av som standard. En liten plan numrerar rummets sidor. **Lägg till dörr** eller **Lägg till fönster** lägger till en rad där du väljer typ, sida och **Förskjutning** från mitten av den sidan, samt ett fönsters **Bröstningshöjd**.

Varje rad skapar en vanlig dörr eller ett vanligt fönster i väggen på den sidan: den markeras, vänds, förtecknas och exporteras precis som vilken annan som helst, och att placera ut dörrar på väggar fungerar som förut. En dörr öppnas in i rummet. Avmarkera valet så tar rummet bort sina dörrar och fönster, men behåller listan; kryssa i det igen så kommer de tillbaka. Endast raka väggar tar emot dem än så länge.

En [rumsplanering](python.md#space-layout-cells) fyller i dessa listor utifrån varje rums funktion och dess regler: ändra dem här som för vilket rum som helst; när huset byggs om behåller en dörr du flyttat eller vänt den plats du satte den på och en rad du lagt till ligger kvar.

I en [lägenhetstyp](groups.md) följer dessa dörrar och fönster med rummet: varje instans har sina egna i väggen på den sidan, oavsett om väggen tillhör lägenheten eller byggnaden. Där ingen vägg kan ta emot en meddelar raden detta.

![Ett rums dörrar och fönster, efter typ och sida](shots/room-openings.webp)

![Dörren och fönstret i planen: dörren öppnas in i rummet](shots/room-openings-plan.webp)

## Uteutrymmen

En terrass, loggia, balkong eller veranda skapad av en [rumsplanering](python.md#space-layout-cells) är ett **uteutrymme**: ett rum som är exteriört i IFC och räknas skilt från bruksarean. Dess egenskaper håller dess egna inställningar, och en ändring gör om det som hör till det, i ett enda ångrasteg:

- **Uteutrymme**: terrass, loggia, balkong eller veranda.
- **Täckt**: under våningen ovanför (en loggia) eller öppen mot himlen.
- **Golv under**: byggnadens bjälklagstyp (*building*, en loggia), ett eget golv (*own*: plattor på avjämningsmassa med fall över betong, en veranda eller en balkong), en takterrass (*roof*: över ett rum under, med tätskikt och isolering) eller *none*.
- **Fall mot brunn (%)**: dess avjämningsmassa lutar mot en brunn vid dess öppna sida.
- **Öppna sidor**: ett *räcke* eller en *bröstningsvägg* längs de sidor som vetter utåt (inte de mot huset), eller *ingen*, med **Räckes- eller bröstningshöjd**.

Uppbyggnaderna och höjderna är vägledande: kontrollera dem mot din egen norm. Vid ombyggnad behåller huset det du ställt in här om inte planlösningens regler säger annat.

## Rumsetikett

**Arkitektur → Rumsetikett** (eller **Rumsetikett…** i ett rums egenskaper) anger vad varje rums stämpel visar på planer, rad för rad: namn, nummer, funktion, avdelning, area, bruttoarea, omkrets, höjd, volym eller golvbeläggning, eller en egen text. Den första raden är fetstilad. **Ritningsstandarder → Etiketter** visar samma etikett som text: `{name}|{number}|{area}`.

![Dialogrutan Rumsetikett](shots/room-tag.webp)

En rad kan också visa rummets egna parametrar, dess vånings och projektets: listan erbjuder dem under **Parametrar**, **Dess våning** och **Projektet** så snart ett rum har dem. En vånings parameter läses av varje rum på den: ge våningen parametern *code* = K1 så skriver ett rums rad `{storey.code}.{number}` ut *K1.1*; ändra den till K2 så följer varje stämpel efter. Ett rums parameter kan räknas ut med en formel från dem (*Rumsindex* = `{storey.code}.{Hall}.{Flat}.{number}`), och rumsförteckningen har en kolumn för varje rumsparameter: se [Parametrar beräknade med formler](interface.md#texts-worked-out).

**Kompakta stämplar, decimaler, skalor och DXF-lager.** Ovanför raderna:
- **Radavstånd**: från en rad till nästa, i texthöjder. Lapin ritar 1,5; 1,0–1,2 ger en kompakt stämpel.
- **Areadecimaler**: 0, 1 eller 2 (*4 m²*, *4.3 m²*, *4.36 m²*). **Så som projektet avrundar areor** följer **Hantera → Ritningsstandarder → Projekt → Areaavrundning**, som avrundar till 0,1, 0,5 eller 1 m² först. Båda tillsammans: arean avrundas till steget och skrivs sedan med dessa decimaler.
- **Decimaltecken**: **Komma** skriver *4,36 m²*, så som de nordiska länderna och större delen av Europa gör. Det ändrar area, omkrets, höjd och volym i stämpeln; en formel i stämpeln läser dem fortfarande som tal.

Varje rad har sina skalor, **Visas från 1:** … **till 1:** (tomt: valfri). Till exempel: numret alltid, namnet upp till 1:200, arean upp till 1:100. Stämpeln visar då enbart numret i 1:500, nummer och namn i 1:200 och alla tre i 1:100 och större, och anpassar sig när du ändrar vyns skala. **Varje rad på sitt eget DXF-lager** lägger varje rads text på ett lager uppkallat efter dess fält: *ROOM-TAG-NUMBER*, *ROOM-TAG-NAME*, *ROOM-TAG-AREA* (*ROOM-TAG-LINE4* för en egen text). Ett lager som skrivs under **DXF-lager** vinner för den raden. Utan någotdera stannar texterna på *TEXT*, som förut. Skärm, ritningsblad, PDF och DXF visar alla samma stämpel.

![Rumsetikett: en kompakt stämpel med arean med en decimal och decimalkomma](shots/room-tag-format.webp)

**Ritad som** en egen symbol ser stämpeln ut precis så som du ritade den: rutor, linjer och texter som rymmer fälten (`{storey.code}.{number}`, `{name}`, `{area}`, `{Floor finish}`). Rita den i **Symboler…**, och välj den sedan under **Ritad som**; **Raderna nedan** går tillbaka till raderna. Se [En etikett ritad med en symbol](drafting.md#a-tag-drawn-by-a-symbol).

![En rumsstämpel ritad med en egen symbol](shots/room-tag-symbol.webp)

## Areaavrundning

Rum visar sin area med en hundradels kvadratmeters noggrannhet. **Hantera → Ritningsstandarder → Projekt → Areaavrundning** avrundar den i stället till **0,1 m²**, **0,5 m²** eller **1 m²**, halvt uppåt, så som de nordiska länderna skriver rumsareor (12,27 m² blir 12,5 m² vid 0,5 och 12 m² vid 1). Det gäller varje rumsarea som Lapin visar: stämplar på planer och ritningsblad, färgförklaringen och dialogrutan Rumsfärger, rumsförteckningen, golvareorna i ett rums mängder samt de areor som ett dokument fyller i. Varje rum avrundas för sig och en totalsumma adderar de avrundade rummen, så förteckningens kolumn summerar till sin totalsumma. Modellen behåller den exakta arean: IFC-filen, volymerna och övriga mängder avrundas aldrig. I ett projekt i fot anges steget i kvadratfot.

## Rumsfärger

**Vy → Rumsfärger** färglägger rummen i en plan. Välj ett schema, välj vad det färgar efter (**Funktion**, **Namn**, **Avdelning**, **Nummer** eller **Golvbeläggning**) och ställ in **Denna plan visar** på schemat. Varje värde som rummen har får en rad med:

- en **Färg**, och dess **Opacitet** (0–100 %; tomt är heltäckande): under 100 % lyser planens linjer igenom den, vilket håller en plan läsbar mot det mörka temats bakgrund,
- en **Skraffering** från projektets mönster, med dess **Skala** och **Bläckfärg**,
- samt en förhandsgranskning av hur det ser ut.

**Fyll i saknade färger** ger varje värde utan färg en färg från en mjuk palett. **Ny** och **Duplicera** skapar fler scheman, till exempel ett för en kundpresentation och ett per avdelning.

![Dialogrutan Rumsfärger](shots/room-colors.webp)

Färgerna ritas under väggarna, möblerna och dörrarnas slagbågar, så att planen förblir läsbar. De skrivs ut på ritningsblad och följer med till PDF- och DXF-exporter; PDF:en behåller deras opacitet, medan DXF:en ritar dem heltäckande. En ny plan visar inga rumsfärger förrän du väljer ett schema för den, i **Rumsfärger** eller i planens egenskaper.

## Färgförklaring

**Annotera → Färgförklaring**: klicka där förklaringen ska stå på planen. Den listar de färger som planens rum använder, med sina namn, och följer varje ändring i schemat. Flytta den med **Flytta**.

## Areaplaner

Bygglov granskas ofta mot areor som inte är rummens nettoareor: en bruttoarea fram till väggarnas utsida, ett exploateringstal (FAR) där trappor och schakt räknas bort. **Areaplaner** håller dessa som egna areor, i **areascheman** som är oberoende av varandra och av rummen.

- **Arkitektur → Areascheman** listar schemana. Ett nytt projekt har två: **Bruttoarea** (typerna Gross, Shared, Open) och **FAR-area** (Counted, Exempt: stair, Exempt: lift shaft, Exempt: service shaft, Exempt: plant room, Exempt: shelter, Void). **Ny** och **Duplicera** skapar fler (till exempel Uthyrningsbar).
- Varje schema har sina **typer**. En typ **räknas som** Inräknad, Undantagen eller Utesluten, och har sin egen färg och skraffering. Byt namn på en typ så följer dess areor med.
- **Ny areaplan** skapar en plan för den aktuella våningen som visar det schemats areor (en plan per schema och våning). Rum ritas inte i den. Vilken plan som helst kan bli en areaplan i sina egenskaper (**Areaplan för**).

I en areaplan:

- **Arkitektur → Area** (<kbd>AA</kbd>): klicka inuti byggnaden. Areans kontur hittas från ytterväggarna runt klicket, längs den sida som valts i verktygets list: **Utsida**, **Centrumlinje** eller **Insida**. Innerväggarna delar inte upp den. Arean stannar på väggarna: flytta en vägg så följer arean med. Om väggarna tas bort behåller den sin senaste kontur och dess etikett blir röd.
- **Area efter kontur** ritar en area hörn för hörn (en balkong, en öppning, ett undantaget schakt).
- Areor från olika scheman kan överlappa; varje plan visar enbart sitt eget schema. En areas typ väljs i dess egenskaper.
- Varje area fylls med sin typs färg och märks med sitt namn och sin area. Etiketten är schemats (**Etikett** i Areascheman), med fält som `{name}`, `{number}`, `{areaType}`, `{area}`, `{perimeter}` och formler `{= …}`.
- **Areaförklaring**: klicka där den ska stå. Den listar de typer som används på planen med sina summor, sedan summorna för inräknat, undantaget och uteslutet (den undantagna som en andel av den inräknade) samt schemats kontroller, uppfyllda (✓) eller inte (✗).

**Kontroller** är formler av `counted`, `exempt`, `excluded` och `total` som måste gälla. FAR-areaschemat börjar med *Undantagna areor upp till 30 % av den inräknade arean*: `exempt <= 0.3 * counted`. Redigera dem i Areascheman.

**Areaförteckning** (i Areascheman, eller projektbläddrarens lista för nya förteckningar) listar ett schemas areor per våning och typ, med varje vånings summa, summorna per typ och per kategori, den undantagna andelen och kontrollerna. Namn, nummer och typer som skrivs in i den går in i areorna. Areor avrundas på samma sätt som projektet avrundar rumsareor.

I en IFC-export är varje area en IfcSpace (GFA för ett schema markerat **Bruttoarea i IFC**, annars användardefinierad), med sina mängder och setet Lapin_Area (schema, typ, kategori). Varje schema är en IfcZone som grupperar sina areor.

![En FAR-areaplan: den inräknade arean, en undantagen trappa, förklaringen med sin kontroll](shots/area-plan.webp)

![Dialogrutan Areascheman](shots/area-schemes.webp)

### Tomt, koefficienter och mål

Inget i reglerna är låst: varje schema räknar ut sina egna summor och mål med formler som du skriver, eftersom reglerna skiljer sig mellan länder och kommuner. Du kan sätta upp dem på projektets första dag, innan någon plan ens existerar, så kontrolleras varje ändring i modellen mot dem.

I **Areascheman**, under **Tomt och mål**:

- **Tomtarea**: skriv in den, eller välj en fastighet ritad på en terräng (Tomt → Fastighet). Ett schema länkat till en fastighet följer den när fastigheten ändras.
- **Koefficienter**: egna värden med ett namn som formlerna använder, såsom `maxFar` 1.50, `exemptCap` 0.30 och `maxCoverage` 0.40.
- **Tak**: en pott på en status (vanligen Undantagen), skriven som en formel såsom `exemptCap * farArea`. Den del av den statusen som ryms upp till taket är `within`; den del som ligger över det är `overflow`, som en summa kan räkna in på annat håll.
- **Summor**: schemats egna summor, såsom `far = counted + overflow`.
- **Mål**: vad som är **tillåtet** och vad som är **utnyttjat**, båda formler, såsom *Max FAR-area*: tillåtet `maxFar * site`, utnyttjat `far`. Dialogrutan visar varje mål uppfyllt (✓) eller inte (✗), med vad som återstår.
- **Byggnadsarea**: byggnadens kontur på bottenvåningen, tagen från väggarna. Om du kryssar i **Byggnadsarea** på en areatyp används areorna av den typen i stället (till exempel för en utkragning). Exploateringsgraden blir då `footprint / site`.

Formler kan använda `counted`, `exempt`, `excluded`, `total`, `areas` (hur många), en enskild typs summa som `type.Exempt_stair` (typens namn med understreck i stället för mellanslag och tecken), `site`, `footprint`, koefficienterna, summorna och målen vid namn (`farArea`, `farArea.used`, `farArea.remaining`), samt, när schemat har ett tak, `pool`, `overflow` och `within`. En formel kan skrivas rakt av eller som `{= …}`. Kontroller kan använda samma namn: `far <= farArea`. En formel som inte går att läsa, använder ett okänt namn eller refererar till sig själv nekas, och meddelandet anger vilken.

**Från en förinställning…** skapar ett färdigt schema. *FAR med en undantagen pott (Turkiet, vägledande)* följer en verklig regel: balkonger, schakt och galleriöppningar är undantagna endast upp till 0,30 × den tillåtna FAR-arean, allt däröver räknas in i FAR, och vissa källaranvändningar räknas inte in i någotdera. Det är bara ett exempel: kontrollera dess koefficienter och formler mot dina egna bestämmelser.

**Areaförteckningen** anger tomtarean, byggnadsarean, koefficienterna, potten och överskottet samt summorna. För varje mål visar den utnyttjat, **Tillåtet**, **Återstår** och **Status** (OK / UPPFYLLS EJ). En areaförklaring lägger till tomtarean, potten, summorna och varje mål (till exempel *✓ Max FAR-area: 980.00 m² av 1500.00 m² (520.00 m² kvar)*). Mål och kontroller omfattar alltid hela byggnaden. I IFC bär schemats IfcZone setet Lapin_AreaScheme, med tomtarea, byggnadsarea, koefficienter, pott och överskott, summor samt varje måls tillåtna, utnyttjade och återstående värden och dess status. Zonen skrivs redan innan schemat har några areor.

![Tomt och mål i Areascheman: den turkiska förinställningen med sina mål](shots/area-targets.webp)

### Väggar efter roll, grupper och justeringar

**Väggar efter roll.** Regler mäter ofta varje vägg på sitt eget sätt: fasader till utsidan, gemensamma väggar eller tomtgränsväggar till centrumlinjen, staket och stödmurar inte alls. Välj **Efter väggroll** i Area-verktygets list (eller som areans **Väggsida**): varje yttervägg runt klicket mäts då till den sida som dess roll får i schemat.

- En väggs **Arearoll** finns i dess egenskaper: **Yttervägg**, **Innervägg**, **Gemensam vägg eller tomtgränsvägg** eller **Tomt (staket, stödmur)**. Lämnad på automatisk räknas den ut varje gång och visas som *Automatisk (yttervägg)*: en vägg vars IsExternal är satt är yttervägg, en stödmur eller bröstning, eller en vägg med öppen mark på båda sidor (ett staket), är en tomtvägg, en vägg längs kanten på tomtens fastighet är en gemensam vägg/tomtgränsvägg, en vägg på byggnadens ytterkant är yttervägg, övriga är innerväggar. En väggtyp kan bära en roll för alla sina väggar (en typ för gemensam vägg, en stakettyp).
- I **Areascheman**, under **Väggar efter roll**, anger schemat vilken sida varje roll mäts till: Utsida, Centrumlinje, Insida eller Ignorerad. Som standard går ytterväggar till utsidan, gemensamma väggar till centrumlinjen, och inner- samt tomtväggar ignoreras. Två regelverk är två scheman; väggarna förblir som de är.
- En ignorerad vägg sluter ingenting, så ett staket som rör vid två byggnader slår inte längre ihop dem till en enda area.
- För att lämna en enskild vägg utanför varje areasökning, oavsett vilken sida arean följer, ställer du in dess Arearoll på **Tomt**.

**Grupper.** Varje byggnad på bottenvåningen är en grupp, numrerad från väster till öster (*Byggnad 1*, *Byggnad 2*); en area räknas i den byggnad den står i, på vilken våning som helst. I Areascheman, under **Grupper**, ger du en byggnad ett eget namn eller lägger till grupper såsom *Garage* eller ett skede, och skriver in en i en areas **Grupp** (i dess egenskaper eller i förteckningens kolumn Grupp; tömd går arean tillbaka till sin byggnad). När ett schemas areor hamnar i två eller fler grupper listar **areaförteckningen** dem grupp för grupp, varje våning och typ därunder, med varje grupps summor och byggnadsarea, och sedan tomtens summor. Formler läser en grupps summor bredvid tomtens: `Building_1.counted`, `Building_2.footprint`, `Garage.type.Counted`; ett mål som *max byggnadsarea för byggnad 1* har tillåtet `300`, utnyttjat `Building_1.footprint`. Tomtens FAR, exploateringsgrad och mål gäller fortfarande hela tomten. I IFC finns areans grupp i Lapin_Area, och varje grupp är en IfcZone inuti sitt schemas zon.

**Justeringar.** För specialfallen behåller du den automatiska konturen och justerar den: markera arean och använd **Lägg till i area** (en utkragning som räknas) eller **Dra ifrån area** (en öppning, ett schakt) och rita området över eller intill dess kontur. Areans slutliga kontur är den automatiska med de tillagda områdena och utan de bortdragna, och den följer fortfarande väggarna. Areans egenskaper visar automatisk + justering = slutlig, med **Återställ till automatisk**. Etiketten lägger till raden *justerad: …* (eller använd `{areaAuto}`, `{areaAdjust}` och `{adjusted}` i schemats etikett), förteckningen lägger till kolumnerna **Automatisk** och **Justering**, och summor, kontroller och mål använder den slutliga arean. Om väggarna flyttas så att ett område inte längre rör vid konturen blir areans etikett röd tills du kontrollerar den.

![En area justerad för hand: ett schakt bortdraget, vilket dess etikett anger](shots/area-adjusted.webp)

## Rumsplanering: rum på axlarna

**Arkitektur → Rumsplanering** (SY) skissar upp ett hus rum innan någon vägg finns, och bygger dem sedan; [Rumsplanering](space-layout.md) går igenom det med bilder. Planen tonas ned, planlösningen ritas över den och dess reglage tar platsen från Egenskaper; **Klar** (eller Esc) lämnar läget. **Ny planlösning** startar från tre fack gånger två (axlarna A–D, 1–3) med ett litet hus rumsprogram och bottenvåningen som ett enda rum att dela upp. Planlösningen sparas i projektet som en kort text (samma text som en anteckningsboks planlösningscell, se Python): varje åtgärd är ett steg som **Ångra** tar tillbaka.

- **Ordna**: dra en linje mellan två rum för att flytta den (det ena växer, det andra krymper; den stannar där ett tredje rum tar vid); dra ett rum till ett annat av liknande storlek för att byta plats på dem; klicka på ett rum för att markera det.
- **Dela**: rita en linje tvärs över ett rum. Den snappar till närmaste axel (en bärande vägg) eller till 10 cm-modulen och delar rummet; den mindre delen blir det rum som valts i programmet (välj *Kök* och skär av det från vardagsrummet) eller ett nytt rum.
- **Måla** och **Sudda**: måla rutor (0,30 till 1,20 m) in i det markerade rummet eller bort från varje rum, för L- och T-former.
- **Linjer**: klicka på en linje för att ge den en roll (yttervägg, bärande, mellanvägg, öppen, glasad, räcke); med Shift hela gränsen mellan dess två rum; *Från kod* återställer den till den roll som planlösningen ger den (konturen yttervägg, en linje på en axel bärande, övriga mellanväggar).
- **Programmet**: varje rum med sin area mellan linjerna mot sitt mål (röd när den avviker med mer än 15 %). Fyrkantsknappen **placerar** dess block: dimensionerat efter sin målarea läggs det på de fria cellerna där du klickar (en terrass bredvid huset). Hänglåset **låser** ett rum: ingen åtgärd flyttar det, och inte heller Justera (ordet `locked` på dess rad i texten).
- **Våningar**: en flik per våning; **+ Våning** lägger till en ovanpå med trappan där den är och resten som ett enda rum att dela. Våningen under syns som ett streckat spöke för att stapla badrum och väggar. Trappan är ett enda block genom alla våningar: flyttad på en flyttas den på alla.

Under programmet: våningens rums- och uteareor, siluetten (byggnadens kontur), terrasser som våningen ovanför lämnar och utkragningar över våningen under, samt planlösningens varningar. **Bygg** skapar väggar, bjälklag, rum och uteutrymmen, trappan, dörrarna och fönstren samt det tak som valts bredvid (*Inget tak* om du inte väljer ett); byggda på nytt efter en ändring behåller de sina id:n. **Justera** föreslår linjerna flyttade mot varje rums målarea, samtidigt som grannskapet mellan rummen bevaras: förslaget ritas streckat tills du väljer **Godkänn** eller **Kassera**.

I en anteckningsbok visar en planlösningscell samma ritning och samma verktyg: varje åtgärd skriver om cellens text, **Ångra** under den stegar tillbaka och **Text** öppnar texten.

## Rumsmått

**Annotera → Rumsmått** (<kbd>ID</kbd>) måttsätter insidan av rummen på en plan på en gång. Varje sida av ett rum får en parallell måttkedja strax innanför den. Kedjan har en punkt vid varje hörn av sidan och vid karmarna till varje dörr och fönster i den.

- Med rum markerade måttsätts bara dessa. Utan något markerat måttsätts varje rum på planens våning.
- Begärd på en situationsplan, som ser hela modellen uppifrån och inte skär någon vägg, hamnar kedjorna i stället på våningens planritning. Ett måtts texthöjd kan ställas in för sig i Egenskaper (**Texthöjd**, mm på papperet; tomt: dess måttstils). Texthöjder gäller på papperet, så på en situationsplan i 1:500 är samma text fem gånger större i modellen än på en plan i 1:100.
- Punkterna fäster på väggarna, precis som för vilket mått som helst. Flytta en vägg så följer kedjorna med den.
- Kör det igen på ett rum för att skapa dess kedjor på nytt, till exempel efter att ha lagt till en dörr. De gamla kedjorna ersätts, inte dubbleras.
- Mycket korta sidor, under 30 cm, utelämnas. Redigera eller ta bort vilken kedja som helst precis som en du ritat själv.
- Rum i rad kan dela en enda kedja tvärs över väggarna mellan sig, förd genom ytterväggarna i ändarna, och en längd som anges två gånger (tvärs över en delad vägg, eller på ett rums motsatta sida) utelämnas: **Kedja rum i rad**, **Väggtjocklek vid ändarna** och **Inga dubblettkedjor** i måttreglerna (den sista påslagen i nya projekt).
- Vilka kedjor som skapas, deras ordning, avstånd, mellanrum och stil ställs in i **Annotera → Måttregler…**; se [Yttermått och måttregler](drafting.md#exterior-dimensions-and-dimension-rules). Byggnadens utsida har sitt eget verktyg, **Yttermått**.

![Två rum måttsätta invändigt: varje sidas kedja med dörren och fönstren på den](shots/room-dimensions.webp)

## Rumsytskikt

**Interiör → Ytskikt på rum** (<kbd>FR</kbd>) lägger ett ytskikt i det rum du klickar på: dess golv, dess väggars ytskikt och dess innertak, vart och ett följande rummets kontur precis som rummet gör. Flytta en vägg så följer ytskikten med den. **Interiör → Rumsytskikt** redigerar ytskikten; **Från biblioteket** tar in färdiga: Vardagsrum, Sovrum, Badrum, Kök, Bottenvåning på platta och Teknikrum. Medan verktyget är aktivt visar egenskapspanelen vilket ytskikt det lägger, så att du kan välja före klicket. Ett rums **Ytskikt**, i dess egenskaper, lägger ett annat eller tar bort det.

Ett ytskikt har:

- **Golv**, dess skikt från det färdiga golvet och nedåt (klinker, fästmassa, avjämningsmassa…). Bjälklagets öppningar i rummet (ett trapphus) räknas bort. **Genom dörrarna, till väggens axel** för golvet vidare under varje dörr, så att nästa rums golv möter det vid väggens axel.
- **Väggar**, dess skikt från väggens yta in i rummet, även runt rummets öar. Varje skikt kan byta material längs sin höjd, precis som en väggtyps skikt gör: i Badrum, färg ovanför kakel upp till 2100 (13 mm tjockt, kakel och fästmassa); i Kök, ett band av kakel från 900 till 1500. En del utan material lämnar inget där. Dörrar och fönster i väggarna runt rummet skärs ut, och deras smygar kläs med samma skikt, från rummets yta till karmen (en ren öppnings till väggens axel); ett fönsters underkant också, om inte en fönsterbänk täcker den på rummets sida. En krökt väggs dörrar och fönster skärs ut också, med sina sidor vinkelräta mot bågen så som väggens hål är (en dörr 900 bred på väggens axel blir något smalare på rummets sida i ett runt rum), och golvet löper genom dess dörrar till axeln längs bågen. **Höjd**: tom, upp till innertaket.
- **Innertak**, dess skikt från bjälklaget ovanför rummet och nedåt (från rummets höjd när det inte finns något bjälklag), med dess öppningar borträknade.
- **Golvsockel**: en golvsockeltyp lagd runt rummet, avbruten vid dess dörrar (se Golvsocklar, under Bjälklag och tak).
- **En bärande platta under golvet**: ett eget armerat betongbjälklag under golvets skikt, med sin tjocklek och hur långt förbi rummets kontur det går (under väggarna). Det är ett bjälklag som vilket annat som helst, i konstruktionen och dess förteckning.

**Spara** ändrar ytskiktet, och varje rum som har det läggs om. **Lägg ytskikt på markerade rum** lägger det i de markerade rummen. **Duplicera** gör en kopia av ytskiktet för ändring (*Badrum 2*), pilarna flyttar det uppåt och nedåt i listan, och **Spara till bibliotek** sparar det i datorns typpaket (eller en företagsmapp) för att ta in i andra projekt, precis som andra typer ([Spara till bibliotek](interface.md#save-to-library-at-a-type-configurator)).

**En egen typ för golv, väggar och innertak.** Som standard är ett ytskikt en enda typ för sina tre delar. Ikryssad har varje del en egen typ, uppkallad efter ytskiktet (*Badrum · Golv*, *Badrum · Väggar*, *Badrum · Innertak*), så att en förteckning eller ett annat program skiljer avjämningsmassan från putsen; att byta namn på ytskiktet byter namn på dem, och att avmarkera det delar ytskiktets typ igen (delarnas typer och deras parametrar sparas). **Typparametrar** listar ytskiktets parametrar, och varje deltyps när de har egna, som vilken typs som helst (en kod, en brandklass, en egenskap i IFC:s standardset).

**Planskraffering.** På planer skrafferas ett rums golv med ytskikt så som dess ytskikt anger, under väggarna, så att ritningsblad, PDF och DXF skriver ut den (lager FINISH-HATCH). I ytskiktets **Golv** väljer **Planskraffering** **från sitt material** (standard: det översta skiktets ytmönster, dess skraffering för fasader, där den syns, i **Hantera → Material**, annars en som dess namn antyder: rutor för plattor, brädor för parkett och laminat, ett kryss för matta, linjer för vinyl, prickar för ett gjutet golv, annars diagonala linjer), ett **eget mönster** (valfritt mönster i projektet, med dess skala, vinkel och färg) eller **inte skrafferad**; en skala och en vinkel gäller även materialets mönster. En plan sedd underifrån (en speglad takplan) skrafferar innertaken i stället, efter **Innertakets** **Planskraffering** på samma sätt. Ett rums **Golvskraffering**, i dess egenskaper, stänger av den för det rummet. En vystils **Golvbeläggningsskrafferingar** (**Vy → Vyinställningar**, **Hantera → Vystilar**) stänger av den för hela vyer: den är på i Arkitektur, av i Konstruktion, Installation och Samordning. Med rumsfärger på planen fyller färgen rummet och skrafferingen ritas ovanpå den. Där vystilens **Golvyteskrafferingar** skrafferar bjälklagen efter sitt material ([Bjälklag](floors-roofs.md#floors)) visar ett rum med ytskikt enbart sitt ytskikts skraffering: ytskiktet ligger ovanpå bjälklaget.

**Var plattorna börjar.** Utan närmare angivelse utgår ett ytskikts skraffering från projektets origo, så dess första platta kapas varhelst rummet råkar ligga. För att börja hela plattor i ett hörn markerar du rummet: **Skrafferingsorigo** i dess egenskaper tar två längder, höger (x) och uppåt (y) från det nedersta vänstra hörnet av rummets kontur (i projektets riktningar, även för en vriden plan), och **Vid hörnet** lägger den på rummets nedersta vänstra hörn så som planen framför dig visar det. I en plan visar det markerade rummet också ett **grepp för skrafferingsorigo**: dra det dit en platta ska börja, en fog eller en dörrtröskel. Origot flyttar med rummet när dess väggar flyttas; återställningsknappen bredvid det för tillbaka skrafferingen till projektets origo. Samma origo startar innertakets skraffering i en plan sedd underifrån. Se även [Materialgrafik](material-graphics.md#hatch-origin).

![En plan med badrummets golv skrafferat som plattor och vardagsrummets som brädor](shots/room-finish-hatch.webp)

Varje ytskikt mäter, per material, sin **bruttoarea** (rummets kontur, inget avdraget: golvets area, väggarnas omkrets gånger varje dels höjd) och sin **nettoarea** (det som byggs: dörrar, fönster och bjälklagsöppningar borträknade, smygar och golv genom dörrarna tillagda; smygarnas andel finns i mängderna som RevealArea), samt sin volym. **Interiör → Ytskiktsförteckning** listar varje rum med ytskikt per del och material, med summor per material i slutet; precis som vilken förteckning som helst skapar den diagram, exporteras och läggs på ett ritningsblad. I IFC är ett ytskikt en IfcCovering: FLOORING, CLADDING eller CEILING, vart och ett med sina skikt som en IfcMaterialLayerSet (varje skikt sitt material och sin tjocklek, så som väggar och bjälklag har; ett skikts delar längs höjden, kakel till 2100, angivna i sin beskrivning). En del med en egen typ bär samma skiktuppsättning på sin IfcCoveringType.

Ett ytskikt klär det som rummets väggar redan har: om väggtyperna bär sin egen puts ger du rummets väggar bara det som går ovanpå den (färg, kakel), eller använder väggtyper med enbart stommen.

**Ett rums fält från dess ytskikt.** En etikett, en förtecknings formel eller en symbols text läser det som rummets ytskikt visar: `{finish.name}` ytskiktets namn, `{finish.floor}` dess golvs översta skikt (*Keramiska plattor*), `{finish.walls}` och `{finish.ceiling}` det skikt som vetter mot rummet. **Rumsetikett** erbjuder dem som **Ytskikt**, **Ytskikt: golv**, **Ytskikt: väggar** och **Ytskikt: innertak**. De beräknas varje gång, lagras aldrig: lägg ett annat ytskikt så följer stämplarna med. En dörr läser sitt rums via `{room.finish.floor}`.

**Ett rum med ytskikt mäts till sina ytskikt.** Dess area, omkrets och volym, i dess mängder, på dess stämpel, i rumsförteckningen, färgförklaringen och ett dokuments bruksarea, mäts fram till den färdiga ytan på dess väggar: väggarnas ytskikt vid golvet (plattorna på fästmassan, säg 1,5 cm) dras in längs varje sida, så att ett 4 × 5 m rum med sådant ytskikt får 3,97 × 4,97 m. Volymen går upp till det färdiga innertaket (innertakets skikt under bjälklaget ovanför, annars under rummets höjd). Dörrarnas nischer hör inte till rummet: den färdiga ytan löper vidare tvärs över dem, även när golvet löper vidare genom dörrarna. Måtten fram till väggarna finns kvar i mängderna som brutto golvarea, omkrets och bruttovolym. Ändra ytskiktet eller ta bort det så följer rummets area med direkt, utan **Uppdatera rum**.

![Rumsytskikten: Badrummets golv, väggar med kakel upp till 2100, och innertak](shots/room-finishes.webp)

![Ett rums egenskaper med dess ytskikt](shots/room-finish-properties.webp)

## Ytskiktsmålare

Rumsytskikt klär hela rum. **Ytskiktsmålaren** målar ytor: en väggs sidor, invändigt och **utvändigt** (en fasads putsade isoleringssystem ETICS, en sockel av sten), ett bjälklags ovansida och dess undersida (ett tak), ett bjälklags kanter, en pelares sidor, var och en hel eller i delar som du delar upp den i. **Interiör → Ytskiktsmålare** (<kbd>FP</kbd>), eller **Ytskiktsmålare…** i **Rumsytskikt**, öppnar den som ett redigeringsläge: väggar, bjälklag, pelare, balkar och det som är målat står kvar, resten tonas ned, och **Klar** (<kbd>Esc</kbd>) lämnar läget. Dess panel innehåller verktygen och **paletten**:

- **Ytytskikt**: projektets egna, vart och ett med sina skikt från ytan och utåt. **Biblioteket** tar in färdiga (vägledande uppbyggnader): ETICS EPS 100 (fästmassa, 10 cm EPS, puts), ETICS mineralull 100, Kalkputs 25, Väggkakel, Stenbeklädnad 30, Färg, Golvklinker, Gipsinnertak.
- **Rumsytskikt**: varje rumsytskikt i projektet uppdelat i sina väggar, golv och innertak (golvets skikt vända, från bjälklaget och uppåt). Ändra rumsytskiktet så följer de ytor som målats med det med. Dess delar längs höjden (kakel till 2100) används inte på en yta: dela ytan i stället.
- **Väggytskikt**: varje väggtyps ytskikt utanför sin kärna (**utsida**) och innanför den (**insida**), från kärnan och utåt, läst från typen varje gång: ett bjälklags kant eller en bröstning tar fasadens puts och följer väggtypen när den ändras. Ett bjälklags kanter och undersida får ytskikt på en gång med **Lägg ytskikt på kanter…** (se [Ett ytskikt på ett bjälklags kant](floors-roofs.md#a-finish-on-a-floors-edge)).
- **Ett material**: ett material och en tjocklek i millimeter, **Måla med det**.

Verktygen:

- **Pensel**: klicka på en yta så målas området under markören med det valda ytskiktet; i 3D tänds området när markören rör sig över det. Med **Hel yta** på målas hela ytan och ersätter det som fanns på den. Ett klick på ett redan målat ytskikt målar ytan under det. I en plan målar penseln en väggs sida (den som är närmast klicket) eller ett bjälklags ovansida.
- **Dela med rektangel**, **Dela med linje**: rita direkt på en yta i 3D, precis som Studios Rektangel och Linje gör (samma hjälplinjer, ett inskrivet mått); ytan delas längs den, och varje del målas för sig. En rektangel inuti en yta blir en egen panel, utskuren ur delen runt den. En delning som ritas efter målning delar upp det som var målat: området under penseln får det nya ytskiktet.
- **Pipett**: klicka på en yta så väljs dess ytskikt i paletten.
- **Rensa**: klicka på ett område så tas dess ytskikt bort (med **Hel yta**, hela ytans; dess delningar stannar kvar).

Varje klick är ett ångrasteg. Det som målats tillhör ytan, sparat i ytans egna koordinater: flytta, förläng eller byt typ på väggen så följer dess ytskikt med den; ta bort den så försvinner de också. En spegelvänd vägg behåller sina ytskikt på samma sida av byggnaden.

Varje målat område byggs: dess skikt är kroppar av sitt eget material från ytan och utåt, ytans dörrar och fönster skärs ut ur dem, så planer och sektioner snittar och skrafferar dem efter material (en stil som lämnar ytskikten utanför planer lämnar dem utanför också), fasader och 3D visar dem, och IFC exporterar vart och ett som en IfcCovering (CLADDING på en vägg, FLOORING på ett bjälklags ovansida, CEILING under det) kopplad till det element den täcker (IfcRelCoversBldgElements). Vid en byggnads ytterhörn geras skikten på två fasader ihop och möts (rätvinkliga hörn). En krökt väggs sidor målas på samma sätt: ytskiktet följer krökningen (i samma fasetter som själva väggen), dess dörrar och fönster skärs ut, det mäts på själva ytan (dess längd längs kurvan gånger dess höjd), delas på en höjd eller av former ritade på den, och geras där väggen möter en annan vid ett ytterhörn; en rak vägg som står mot en krökt delar dess yta där. Ett ytskikt står aldrig utanför sin yta: på en vägg som reser sig till ett taks gavel eller är ansluten till ett tak eller en annan kropp följer det väggens överkant, inklusive lutningar och steg, och när väggens överkant ändras senare (ansluts, lossas, taket ändras) följer det som målats med den; en delning ritad förbi väggens överkant målar bara delen på väggen. Vart och ett mäter, per skikt och material, sin nettoarea (öppningar borträknade), sin bruttoarea och volym; **Interiör → Ytytskiktsförteckning** listar dem per element, yta och material med summor, och kostnadskalkylen tar in dem som ytskikt.

Ett rum fortsätter att mätas fram till sitt rumsytskikt: en yta som målats inuti det ändrar inte dess area.

![Ytskiktsmålaren: fasaderna målade med ETICS, sockeln delad vid 900 och klädd i sten](shots/finish-painter.webp)

## Rum i 3D och i IFC

Rum är dolda i 3D-vyn så att de inte täcker byggnaden. **Synlighet / Grafik** i 3D-vyn kan visa dem.

I en IFC-export är varje rum en IfcSpace, med sitt nummer, sitt namn, sin funktion, sina areor och sin volym.

## Rum från en IFC-fil

**Arkiv → Importera → Importera IFC…** tar in filens utrymmen som rum, oavsett vilket program som skrev dem (Revit, ArchiCAD, Allplan, Bonsai…):

- vart och ett hamnar på **sin egen våning**, den som filen lägger det på;
- dess **kontur** kommer från dess form (en extrudering, en B-rep eller ett nät, eller fotavtrycket ritat bredvid den); det behåller den konturen och följer inte väggar;
- dess **namn** är utrymmets långa namn och dess **nummer** dess namn (så som Revit och ArchiCAD skriver dem); dess **höjd**, och dess **basförskjutning** när det börjar ovanför sin våning (ett galleri, ett installationsgolv), kommer från dess form;
- dess **funktion**, **avdelning** och **golvbeläggning** kommer från filen där den anger dem (objekttypen eller utrymmeskategorin, en Department-egenskap, golvbeläggningen), så att ett färgschema efter funktion eller avdelning färgar dem på en gång;
- allt annat som utrymmet hade i filen, dess egenskapsset och mängder (Pset_SpaceCommon, BaseQuantities, programmets egna set), bevaras och listas, skrivskyddat, under **IFC-egenskaper** i dess egenskaper, med ett filter när det finns många.

Importens meddelande anger hur många rum som kom in. Leta efter dem på deras våningars planer (varje visar sin stämpel), i en **Rum**-förteckning (**+** under Förteckningar i bläddraren) eller i bläddrarens IFC-flik; 3D-vyn döljer rum.

Ett utrymme vars form inte ger någon kontur kommer ändå in, med sitt namn och sina egenskaper, som ett rum utan kontur: det listas i förteckningen men ritas ingenstans. Markera det (bläddrarens IFC-flik), öppna dess vånings plan och använd **Hitta med ett klick** (klicka inuti dess väggar) eller **Rita kontur** i dess egenskaper.
