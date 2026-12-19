---
title: Enkel armering
order: 52
summary: Armering ritad på sektioner och planer, järn längs ett elements kanter, egna böjformer, tvärsnitt skurna där du klickar, bockningslista enligt din standard och BVBS.
---

Fliken **Enkel armering** ritar armering på samma sätt som en armeringsspecifikation görs: järn som former med sina mått, byglar fördelade längs en balk, positioner i ballonger och en förteckning som summerar dem. Det fungerar i valfri vy: en sektion, en plan, en fasad.

![Fliken Enkel armering](shots/ribbon-rebar.webp)

## En sektion där du arbetar

Armering kräver tvärsnittet bredvid längdsektionen. **Sektion här** gör båda delarna: peka på en balk, en pelare eller en vägg i den vy du befinner dig i, så skärs en sektion *tvärs* över den där du klickar, vinkelrätt mot dess axel, och ritas bredvid ditt klick i samma vy med en halv meter av det som omger den (bjälklaget, pelaren). En pelare skärs horisontellt på den höjd du klickade. Klicka inuti elementets snittyta, inte bara på dess kant: i en sektion eller fasad, liksom i en plan, väljer klicket det element vars snittyta omsluter det.

Den infällda vyn följer elementet: flytta balken så flyttar sektionen med den. Dra den infällda vyn i dess grepp; dess egenskaper ger den en skalfaktor och en ram. **Sektion tvärs** skapar samma sektion som en egen vy, och **Infälld vy** placerar valfri befintlig vy i den du befinner dig i, i verklig storlek och med värdvyns skala, så att de järn du ritar över den passar dess betong. Infällda vyer hör inte bara till armeringen: **Vy → Infälld vy** fungerar i vilken plan, sektion eller fasad som helst, med en egen skala och ett eget beskärningsområde (se [Infällda vyer](views.md#inset-views)).

![En balks längdsektion med sitt infällda tvärsnitt och sin armering](shots/rebar-section.webp)

## Järn

**Rakt järn**, **L-järn**, **U-järn**, **Bygel**, **Förbindare** och **Polylinjejärn** placeras ut med ett klick (polylinjen med sina brytpunkter). Vart och ett är en form med parametrar: dra i ett grepp så följer det mått det står för med; skriv in det i egenskapspanelen i millimeter. Järnen ritas så tjocka som de är, i en färg för varje diameter (Armeringsinställningar), och bockas med den radie som SR EN 1992-1-1 kräver: en dorn på 4Ø upp till Ø16, 7Ø däröver.

Krokar anges i varje ände: 90°, 135° eller 180°, med sin raka ändlängd enligt praxis (12Ø, 10Ø, 5Ø, aldrig under 50 mm), på den andra sidan vid behov. En bygel skapas med två 135°-krokar vända inåt.

**Förankringsgrepp.** Ett markerat järn sett framifrån visar, bredvid sina grepp, orangea romber som står *utanför* det med **täckskiktet**: en vid dess ursprung och en vid varje fri ände (en ände med krok har ingen). De står för formsidan: dra en av dem till elementets snittyta — dess hörn, dess yta; ritningen snappar dit — så slutar järnet täckskiktsavståndet innanför den. Ändens ankare bestämmer järnets längd, ursprungets flyttar hela järnet. Täckskiktet är järnets eget, inskrivet i fältet **Täckskikt** i dess egenskaper (töm det för att gå tillbaka), annars bygeltäckskiktet för dess värds typ plus bygeln, annars det i Armeringsinställningar; fältet visar vilket som gäller som en ledtråd.

**Järn i sektion** är ett järn sett rakt framifrån: en punkt med dess diameter och den längd det har längs järnet. **Samma järn i sektion** placerar det markerade järnet som en punkt på ett annat ställe, utan att räkna det två gånger. En **Matris** i egenskaperna upprepar ett järn med så många millimeters mellanrum, som järnen i en rad i ett tvärsnitt.

Positionsballongen visar positionsnumret och vad järnet är: `4Ø12 L=2450`. Dra ballongen dit den är som lättast att läsa.

**Etikettens** stil anger vad den skriver och var den står: dess delar i ordning (antal, diameter, delning, längd, position, stål, fri text), ballongen, om texten löper horisontellt, längs järnen eller i en vinkel, vilken sida om järnen den står på och hur långt ifrån dem, samt hänvisningslinjen. Det ställs in i **Armeringsinställningar** för varje slag (järn, byglar på typen, pelarjärn, fördelningar), på en typ bredvid dess byglar och på ett järn i dess egenskaper, där den mest specifika vinner. En ballong ritas aldrig utan en position. Etiketterna för en typs byglar, för en pelares järn och för ett järn som syns i en annan vy har också grepp: dra ett så behåller det den platsen i den vyn (**Lägg tillbaka etiketten** i egenskaperna ångrar det); fram till dess staplas etiketter som skulle mötas under varandra i sina positioners ordning.

En **fördelning** — byglar på en typ, byglar längs en bana — markeras som en **måttkedja** utan värden: en linje parallell med järnen utanför dem, ett kort streck där varje järn korsar den samt i båda ändar, etiketten ovanför linjen längs med den, och ballongen som rör vid dess början. Dra ballongen dit den läses bäst; dra måttkedjans mitt för att flytta den bort från järnen. **Markerad med** i etikettens stil slår av måttkedjan och lämnar texten och ballongen bredvid järnen. **Hänvisningslinjen** kan vara ingen, en linje, eller en linje till varje järn sett som en punkt (standard för järn i ett tvärsnitt: ett järn, en linje; över sexton, bara ändarna och det mittersta). Dra mitten på en hänvisningslinje för att böja den där; knäcken får då ett eget grepp, och Ctrl/⌘-klick på det tar bort den.

Längderna är de nominella, mätta längs järnets axel mellan dess hörn, inklusive krokar; den utvecklade längden runt bockningarna anges i egenskapspanelen.

**Dela järn** kapar ett längsgående järn som är längre än den lagerlängd det levereras i (12 m, eller 6 m, i **Armeringsinställningar**). Var de två delarna överlappar varandra är ditt beslut, inte Lapins: ett underkantsjärn skarvas nära stöden, ett överkantsjärn bort från dem. Du anger därför själv skarvzonen: klicka på järnet vid ena änden av skarven och sedan vid den andra; eller klicka där det första järnet slutar och skriv in skarvlängden (800 för 800 mm), mätt längs järnet; Enter eller Escape efter det första klicket avslutar inställningarnas **skarvlängd** (50Ø om inget annat angetts, eller de diametrar som inställningarna anger) vid det klicket. I järnets egenskaper skrivs samma zon som **Skarv från … till …** i millimeter från järnets början, med skarvlängden bredvid dem (ändras den behålls *till* och *från* flyttas); det första järnet slutar vid *till*, det andra börjar vid *från*, och de två längderna visas medan du skriver, före **Dela järnet**. Det första behåller järnets position och startkrok, det andra får nästa position och slutkroken, och förteckningen räknar dem som två positioner med egna längder. Den andra delen ritas ett hårstrå bredvid den första så att skarven syns tydligt. Ett järn som överstiger lagerlängden får en varning i sina egenskaper, med **Kapa vid lagerlängd** som avslutar skarven vid lagerlängden så att den första delen blir exakt så lång.

## Egna böjformer

Formerna i gruppen **Järn** följer Eurokod. Ett företag som följer en annan standard (BS 8666, ISO 4066, en tysk eller amerikansk standard) eller har sin egen lista med formkoder skapar dem i **Enkel armering → Böjformer…**. Dialogrutan listar **Detta projekts** former (med hur många järn som använder var och en) och **Lapins** egna, och har knapparna **Ny**, **Importera…** och **Exportera…**.

En form har:

- en **Kod**, så som din standard benämner den (21, 11, 41…), ett **Namn** och den **Standard** den hör till;
- **Parametrar**: en nyckel (A, B, C…), en etikett, ett **Standardvärde** och ett **Minsta värde**, i projektets längdenhet;
- **Skänklar**: varje skänkels **Längd**, vilket är en parameters nyckel (`A`) eller en formel (`A - 2 * R1`), och **Vridningen** i grader, moturs, från den skänkeln till nästa (den sista har ingen);
- en valfri **krok** i vardera änden: 90°, 135° eller 180°.

**Förhandsgranskningen** bredvid dem är motorns egen ritning av formen, omritad medan du skriver. Om definitionen inte går att läsa (en nyckel som inte är en parameter, en vridning som motorn inte kan bocka) står det varför i rött och **Spara** väntar. **Lägg till i projektet** (eller **Spara**) behåller den; **Ta bort** tar bort den, och järnen av den behåller sin egen kopia.

![Böjformer: BS 8666:s form 21 med sina parametrar, skänklar och ritning](shots/rebar-shapes.webp)

En form används med verktyget **Järn av en form** (under de små verktygen i gruppen **Järn**): välj formen i kommandoradens list och klicka där järnet ska ligga. Dess parametrar finns sedan i järnets egenskaper, i millimeter, precis som för de andra järnen, och dess grepp drar i dem. Ett järn behåller sin forms definition och följer en ändring du gör i formen. Former reser i en **.lapinbarshapes**-fil: **Exportera…** skriver en sådan, och **Importera…** lägger till de former projektet saknar och uppdaterar dem med samma kod.

![Verktyget Järn av en forms list, med formen vald](shots/rebar-shape-tool.webp)

## Järn längs ett elements kanter

**Järn längs kanter** (**Enkel armering → Järn**, under de små verktygen) lägger ett järn längs sidorna på ett elements snittyta, där en sektion skär det: en balks bygel, järnen vid dess undersida. Arbeta i en sektion tvärs över elementet (**Sektion här** och **Sektion tvärs** skapar en). Kommandoradens list har:

- **Täckskikt**, i millimeter: hur långt innanför betongytan järnet ligger, till järnets ytterkant (motorn drar in konturen med täckskiktet plus halva järnets diameter);
- **Diameter**, från diametrarna i projektets regelpaket (se **Regler** nedan), och **Stål**;
- **Runtom** eller **Välj kanter**;
- det **Delområde** nya järn hamnar i, precis som för de andra verktygen.

Klicka inuti elementets snittyta, i betongen, inte på dess kant, och tryck på <kbd>Enter</kbd>. Med **Runtom** blir järnet en sluten bygel längs hela konturen: en rektangel i en rektangulär balk, valfri kontur i ett annat element. Med **Välj kanter** anger det första klicket bara vilken snittyta det gäller; varje efterföljande klick, nära en sida, väljer den sidan eller, klickat igen, släpper den; <kbd>Enter</kbd> lägger sedan ett öppet järn längs de valda sidorna. De måste följa på varandra runt konturen (enbart undersidan, eller undersidan och de två sidorna bredvid den). Järnet stannar vid täckskiktet från de ytor det möter. Det läggs in i sin värd precis som vilket järn som helst ritat i dess snitt, räknas i förteckningen och ritas som en punkt i de andra sektionerna. Ett ångrasteg tar tillbaka det.

![Balk skuren tvärs med en bygel runtom och ett järn längs undersidan, samt verktygets list](shots/rebar-along-edges.webp)

![Kommandoradens list för Järn längs kanter](shots/rebar-along-edges-bar.webp)

## Byglar på balkens eller pelarens typ

Byglar ritas inte en och en: de hör till **typen**. I Konstruktion → Konstruktionstyper tar en rektangulär balk- eller pelartyp **Byglar på denna typ**: deras diameter, betongtäckskikt och hur de läggs — en delning genomgående, eller **tre zoner**, var och en en andel av längden (en tredjedel som standard) med sin egen delning, tätare vid ändarna. Varje element av typen visar dem sedan i varje sektion allteftersom vyn ligger i förhållande till axeln: rektangeln innanför täckskiktet i ett tvärsnitt, en linje för varje bygel i en längdsektion, linjer över balken i en konstruktionsplan; med etiketten `41Ø8/150` och positionsballongen. De räknas in i armeringsförteckningen under typens position. En **pelares** byglar kan vara enbart ytterbygeln, **med en romb inuti** (dess hörn vid sidornas mittpunkter) eller **med två inuti, en åt vardera hållet**, där varje sort får en egen position. En pelare armeras våning för våning, så dess **längsgående järn** ligger på dess typ också: så många på varje sida med delade hörn, deras diameter, och **anslutningsjärnen** som sticker upp över överkanten (1 m som standard) för pelaren ovanför; punkter i dess horisontella snitt och i en konstruktionsplan, linjer i en vertikal sektion. **Vid överkanten** anger hur de avslutas: **Efter pelaren ovanför** (standard) låter dem fortsätta som anslutningsjärn där det står en pelare på den här och, där ingen gör det (översta våningen), avslutar dem under överkanten, innanför täckskiktet, med en 90°-krok (12Ø) bockad inåt; **Anslutningsjärn förbi överkanten** och **90°-krokar innanför överkanten** väljer det ena eller det andra oavsett vad som står ovanför. Ett bockat järn är ett L-järn i förteckningen, med dess krok inräknad i längden.

En balks **längsgående järn** ligger inte på typen (de löper över flera spann): rita dem i längdsektionen eller i planen, med sina krokar. Ett järn som ritas inuti en balks snittyta hör till den balken och står i rummet: **Tvärs över ritningen** lägger det så många gånger längs vyns riktning, **efter täckskiktet** (det första och det sista vid sidorna, innanför täckskiktet och bygeln, resten jämnt fördelade) eller **med ett steg**. Tvärsnittet visar då järnen som punkter där de sitter, en konstruktionsplan som linjer, och förteckningen räknar dem alla: `3Ø16 L=6400`. Samma sak gäller ett järn som ritas i snittet för en pelare, en vägg, ett bjälklag, en grundplatta eller en trappa. I en trappa läggs järnen mellan betongytorna för dess lopp och vilplan, aldrig i dess räcken eller ytbehandling.

**Stänger i 3D** (Vy → Stänger i 3D, eller knappen i denna flik) visar eller döljer 3D-vyns kategori **Armering**, samma som dess rad i Synlighet / Grafik (<kbd>VV</kbd>): varje järn i rummet som ett rör av dess diameter svept längs dess bockade form, i dess färg, typens byglar på sina platser, pelarens järn och de järn du ritade med sina kopior. Varje 3D-vy lämnar järnen utanför tills du visar dem, oavsett dess stil; en dold balk tar med sig sina byglar. En länkad eller importerad konstruktions-IFC:s järn (IfcReinforcingBar) ligger i samma kategori: de visas och döljs tillsammans med dessa, delade där de upprepas så att tusentals snurrar mjukt, och planer och sektioner ritar dem först vid LOD 400 (en konstruktionsstils). Den här flikens järn är en bild för skärmen som begärs från motorn medan de visas: de går inte att markera, exporteras inte, och bortom två miljoner trianglar ritas bara de första. Egna järn i modellen är de **fria stängerna** nedan; att generera dem från typerna, med optimerare och konfiguratorer, ingår i premiumversionen Rebar BIM.

## Pålkorgar

En påles korg ligger på dess **typ**, precis som en pelares järn. I Konstruktion → Konstruktionstyper → Pålar tar en rund eller rektangulär påltyp sina **Järn**: kryssa i **En korg på denna typ** och ange sedan **Längsgående järn** (hur många, 4 till 60, och deras diameter; 8 × Ø16 som standard), **Täckskikt** (75 mm, en grävpåles), **Stål** (B500C, B500B, BST 500S, PC52 eller OB37, ett slätt järn) och hur långt järnen går **In i fundamentet**. En rund påle har **en spiral runt järnen** (Ø8 med 200 mm stigning som standard), en rektangulär **byglar** med det avståndet; avmarkera för ingetdera.

Järnen löper från täckskiktet över spetsen (ovanför en breddad fot, som inte får några) upp till fundamentets undersida och vidare in i fundamentet med sin förankring. Om fältet lämnas tomt följer förankringen NP 123 9.4.4 för typens **Huvud i fundamentet** (vägledande, ditt eget att ändra):

- **Ledad** (9.4.4.1): minst 25 cm.
- **Inspänd** (9.4.4.2): genom beräkning, den dimensionerande förankringslängden lbd enligt SR EN 1992-1-1 8.4.4 med fundamentets betongklass (C25/30 när dess material inte anger den), dock minst 20 Ø för kamjärn eller 40 Ø för släta järn (OB37).

Fältets anmärkning anger vilken regel som gäller; en längd som skrivs in i fältet används i stället. Markera en påle: dess avsnitt **Pålkorg** i Egenskaper anger hur många järn den har och hur långt vart och ett är, hur långt de går in i fundamentet och enligt vilken regel (med lbd och betongens fck för ett inspänt huvud), samt spiralens längd eller antalet byglar. En påle vars typ saknar järn meddelar det, med en knapp till typen.

Korgen ritas som en pelares järn: punkter och spiralens ring i ett plans snitt, linjer längs en sektion (underkategorierna **längsgående** och **bygel** i Synlighet / Grafik), rör i **Stänger i 3D**, och den räknas i armeringsförteckningen under typens positioner: järnen som ett *Rakt järn*, spiralen som en *Spiral* med sin utvecklade längd, byglar som *Bygel*. Precis som en pelares järn exporteras den inte till IFC.

## Byglar längs en balk

**Byglar längs** tar de två ändarna av en sträcka; byglarna fördelas så att en står i vardera änden, med det steg du anger (150 mm som standard). **Zoner** ändrar steget längs vägen: **Tredjedelar** ger ett hälften så stort steg i vardera änden, som en seismisk balk kräver; etiketten skriver `25Ø8/100-200`. Visa alla, enbart ändarna och mitten med en streckad linje emellan, ett, några i mitten eller de du väljer (se [Visade stänger](#shown-bars-and-the-strings-ends)).

## Förteckningen

**Armeringsförteckning** skapar en förteckning över varje järn efter position: diameter, form, antal, längd per styck, total längd och massa, med summor per diameter. En position vars järn skiljer sig åt i diameter eller längd anmärks. Det är en förteckning som alla andra: på ritningsblad, i CSV och XLSX.

## Bockningslistan enligt standarden

**Armeringsförteckning** (ovan) är projektets förteckning över järn. **Bockningslista (standard)** skriver ut positionerna på samma sätt som din standards armeringslista gör, en rad för varje position: **position**, **diameter**, **formkod**, måtten **A, B, C…** för formens parametrar, **antal**, **längd**, **totalt** och **massa**. Den listar de järn som ritats från en form (de i gruppen **Järn** och dina egna former). De järn som lagts ut av en typ (byglar, pelarjärn) har ingen ritad form och ingår inte i den.

**Exportera CSV…** skriver tabellen för ett kalkylblad (UTF-8, med byteordningsmarkering så att ett kalkylblad öppnar den rätt). **Exportera BVBS (.abs)…**, här och i flikens förteckningsgrupp, skriver positionerna för bockningsmaskinen i BVBS, den tyska föreningens format (BF2D-poster, enligt den offentliga riktlinjen 3.1, med dess kontrollsumma). Meddelandet anger hur många poster den skapade och hur många järn som lagts av typer som lämnades utanför.

![Bockningslistan enligt standarden: positioner, formkoder och mått](shots/rebar-bending-schedule.webp)

## Regler, och järn från ritade linjer

De stålsorter och diametrar verktygen erbjuder, standardstålet samt dornen och ändkrokarna som nya järn får kommer från projektets **regelpaket** (**Hantera → Projektinställningar… → Regler…**; se [Regler](rules.md)): ändra en diameter där så följer varje väljare med. Inget nekas på grund av en regel: Lapin föreslår och varnar.

Linjer, polylinjer och cirklar som ritats i en vy, eller importerats från en DXF, kan göras om till järn med **Konvertera ritning till…** (se [Ritning](drafting.md)): en rak linje blir ett rakt järn, en polylinje blir ett järn av den form den har (ett L, ett U eller en bygel känns igen, annars ett polylinjejärn), lagt i vyn precis som vilket järn som helst. **Konvertera lager…** gör det för en hel ritning och väljer vad varje lager ska bli.

## Delområden

Ett **delområde** sorterar järn i egna mängder, precis som i Revit: balkbyglar, balkens längsgående järn, väggjärn, en våning. Det är en text på varje järn eller fördelning (**Delområde** i Egenskaper).

- **Att rita i ett:** ritverktygens list har en ruta **Delområde**. Nya järn hamnar i det delområde som skrivs där, och den listar de som modellen redan har.
- **Positioner:** varje delområde numrerar sina järn från 1, så position 1 kan finnas i flera.
- **På typer:** byglar och pelarjärn som ställts in på en typ har varsitt delområde i dialogrutan Konstruktionstyper.
- **Förteckningen:** med delområden får den kolumnen **Delområde**, listar vart och etts positioner för sig och lägger till dess massa efter dem. Dess verktygslist visar alla delområden eller ett.
- **Vyer:** ett vyfilter med en parameterregel på **Delområde** (Hantera → Vyfilter) döljer eller färgar ett delområdes järn, precis som vilket annat filter som helst.

![Armeringsförteckningen med två delområden](shots/rebar-partitions.webp)

## Armering i planer

En konstruktionsplan visar armeringen enbart för **sin egen våning**: ett järn hör till våningen för den grundplatta, balk, platta eller vägg det sitter i, och ett järn utan värd visas utifrån planens vyområde. Järn på våningen under hålls utanför bilden.

I **Synlighet/Grafik** har kategorin **Armering** tre underkategorier: **Längsgående järn**, **Byglar och förbindare** samt **Armeringsuppsättningar**. Avmarkera en för att dölja de järnen enbart i den vyn. **Dölj i vy** på en grundplatta eller en balk döljer dess järn tillsammans med den.

## Positionsprefix

Järnpositioner kan börja med bokstäver efter järnets form, så som armeringsspecifikationer vanligen skrivs: R1, R2 för raka järn, U1 för U-järn, S1 för byglar. I **Armeringsinställningar → Positioner**:

- **Positionsmönster:** hur en position skrivs, `{prefix}{n}` som regel. Platsmarkörerna är `{prefix}`, `{n}`, `{partition}`, `{d}` (diametern) och `{shape}`; en formel som `{prefix}{= n | 00}` fyller ut numret (R01, R02…). Ett mönster måste innehålla numret.
- **Ett prefix för varje grupp:** raka järn (och järn i sektion), L-järn, U-järn, byglar, förbindare, polylinjejärn och övriga former (projektets egna). Pelarjärn tar de raka järnens prefix. Ett prefix är högst åtta tecken långt.
- **Eget prefix:** ett järn, en fördelning eller ett fritt stångset har ett **Positionsprefix** i sina egenskaper; lämnas det tomt används det för dess form.

Positioner numreras var för sig inom varje prefix och delområde: R1, R2… bredvid U1, U2…. Nummer som redan delats ut ändras aldrig av sig själva; **Numrera om positioner** börjar om från 1 i varje delområde och prefix, och talar om hur många positioner som ändrades.

## Beteckningar

De symboler som armeringsspecifikationer skrivs med skiljer sig från ett land till ett annat: `5Ø12/200` i Rumänien, `5H12-200` i Storbritannien, `5 #13 @ 200` i USA, `12 Ø 10 c/c 200` på andra håll. Lapin skriver dem på sitt eget sätt om du inte ändrar det i **Armeringsinställningar → Beteckningar**, för hela projektet:

![Armeringsinställningar, Beteckningar: Storbritanniens förinställning, texterna med sina exempel](shots/rebar-notation.webp)

- **Förinställning:** ett lands beteckningssätt som utgångspunkt (Rumänien och Eurokod, som är Lapins eget; Storbritannien enligt BS 8666; USA enligt ACI 318 med metriska stångstorlekar; centrumavstånd c/c). Förinställningarna är vägledande: kontrollera dem mot den standard du arbetar efter.
- **Diametersymbol:** välj Ø, ⌀, φ, H, T, Y, R, B eller #, eller skriv din egen.
- **Diameter, Antal, Delning, Längd, Stålkvalitet:** var och en en text med platsmarkörer inom klammerparenteser: `{symbol}{d}` skriver Ø12, `/{step}` skriver /200, `L={length}` skriver L=2500, `{steel}` stålet. Diameterns text läser även järnets stål, så att symbolen kan följa kvaliteten: `{= if(steel == 'SR24', 'RB', 'DB')}{d}` skriver RB9 för ett slätt SR24-järn och DB16 för övriga (thailändsk praxis), och `{symbol}{d} ({steel})` skriver Ø16 (B500C). En text som ska stå med ett mellanslag emellan inleds med ett mellanslag (` @ {step}`). En formel fungerar också: `{= round(d / 25.4; 2)}` skriver diametern i tum. Ett stål som fått sin egen symbol i reglerna (Hantera → Regler → Armering) skriver den i stället för beteckningarnas, utan formel.
- **Förteckning:** bockningslistans rubrik, dess kolumnrubriker, dess summarad och anmärkningen på en position som avviker. Bockningslistan enligt standarden tar samma rubriker.

En text du skriver går före förinställningen; lämnad tom går den tillbaka till förinställningens. **Tillbaka till Lapins beteckningar** återställer allt. Etiketternas delar anger fortfarande vad en etikett innehåller och i vilken ordning; beteckningarna anger hur varje del skrivs. Etiketter på ritningar och blad, förteckningarna och deras exporter läser alla samma beteckningar.

![En sektion med Storbritanniens beteckningar: 3H16 L=4000 och 21H8-200](shots/rebar-notation-drawing.webp)

## Armeringsuppsättningar

En **armeringsuppsättning** lägger järnen i en hel platta, grundplatta eller vägg som ett nät, med ett enda klick, och ritas och räknas utifrån sin värd: ändra plattan så följer järnen med. Gruppen **Uppsättningar** på fliken Enkel armering har två verktyg:

- **Armeringsuppsättning:** klicka på en platta, en grundplatta eller en vägg.
- **Armeringsuppsättning i område:** rita en polygon i en plan; uppsättningen täcker det området av plattan under den.

Verktygets list väljer **Skikt**, **Riktning**, **Diameter** och **Delning** som nya uppsättningar får; lämnad på **Standard** är en plattas första uppsättning det undre skiktet längs x, och en andra uppsättning tar den korsande riktningen.

**Skikt.** En platta eller en grundplatta har **B1** och **B2** (underkant, det första längs skiktets riktning, det andra tvärs det) samt **T1** och **T2** (överkant). En vägg har **E1** och **E2** på sin utsida och **I1** och **I2** på sin insida.

**Riktning.** En plattas uppsättning löper längs x, längs y eller i en vinkel i plan; en väggs horisontellt eller vertikalt.

**Delning eller antal.** Järn läggs med en delning (30 mm till 2 m) eller som ett antal, fördelade över värden. **Täckskiktet** är inställningarnas om inte uppsättningen har ett eget. Öppningar i plattan stannar järnen vid öppningens kant, vart och ett med täckskiktet.

**Skänklar.** En längd under **Skänklar** viker in järnets ändar i värden, vilket gör det till ett U-järn.

**Skarvad vid lagerlängden.** Ett järn som överstiger lagerlängden i Armeringsinställningar kapas med en skarv (inställningarnas skarv); avmarkera för att behålla ett långt järn. Uppsättningen kan ha en egen **Skarv**, som längd eller i diametrar (40 för 40Ø), före inställningarnas; **Förskjutna skarvar** flyttar varannat järns skarvar med 1,3 skarvlängder (EC2 räknar skarvar närmare än så som ett enda snitt), så att grannskarvar inte ligger sida vid sida: de järnen börjar med en bit som är så mycket kortare. I Armeringsinställningar anges skarven som en längd eller **I diametrar** (50Ø om du inte skriver ett annat tal). Ett skripts `rebar.add` lägger också ett ritat järn tvärs över sin ritning med en `offset` (`across: {count, mode, step, offset}`, meter från ritningens plan).

**Vad planer och sektioner visar.** **Visade** väljer vilka järn en plan ritar: **Ett järn** med etiketten (det mittersta om du inte väljer ett annat), **Ändarna**, **Alla järn**, **Järn i mitten** eller **Valda järn** (se [Visade stänger](#shown-bars-and-the-strings-ends)). I en sektion tvärs över värden är järnen de punkter de är.

**Etiketten.** En uppsättning märks med sitt antal, sin diameter, sin delning och sitt skikt: `28Ø12/150 B1`, med sin position i en ballong och en måttkedja längs järnen. Placera och dra dem med deras grepp; måttkedjans grepp skjuter den längs järnen. Etikettens stil är slaget **Armeringsuppsättningar** bland etiketterna i Armeringsinställningar (och uppsättningens egen).

![En platta med en öppning och två uppsättningar, B1 längs x och B2 längs y, märkta i sin konstruktionsplan](shots/rebar-sets.webp)

Uppsättningens egenskaper anger dess längder och massa:

![En armeringsuppsättnings egenskaper: skikt, riktning, delning, täckskikt, skänklar, position samt dess längder och massa](shots/rebar-set-properties.webp)

**Förteckningarna.** Armeringsförteckningen får en rad för varje längd i en uppsättning; bockningslistan enligt standarden numrerar varje längd som en underposition till uppsättningens (12a, 12b…). Uppsättningar exporteras inte till IFC av den kostnadsfria modulen. De övre uppsättningarna är det som en betongplattas genomstansningskontroll räknar som sin dragarmering ρl: de övre uppsättningarna (T1, T2) vid 0° längs x och vid 90° längs y, i pelarens strimla (se [Dimensioneringskontroller](analysis.md#design-checks)).

**Armeringsinställningar** innehåller projektets val: en färg för varje diameter, text- och ballongstorlekar på papperet, stålet, täckskiktet, delsträckorna som skrivs längs järnen samt etiketternas stil för varje slag.

## Visade stänger och måttkedjans ändar

En plan eller sektion av en platta med hundratals stänger blir lättare att läsa, och ritas snabbare, när en fördelning bara visar några av sina stänger, på samma sätt som en konstruktionsritare ritar för hand: en stång eller tre i mitten, en måttkedja från den första stången till den sista med en markering i varje ände, etiketten och ballongen. Varje fördelning har sin **Visade** i sina egenskaper: en fördelning av byglar längs en bana, en armeringsuppsättning och ett fritt stångset.

- **Alla järn**, **Ändarna** (den första, den mittersta och den sista), **Ett järn** (den mittersta, eller den du skriver i **Vilken**, räknad från 1 vid början), **Järn i mitten** (så många som du skriver in, runt mitten) eller **Valda järn** (deras nummer inskrivna, `1 5 9`).
- **Välj i vyn**, klicka sedan på en stång i fördelningen i en plan eller en sektion: den stången blir den som visas. **Lägg till i vyn** lägger till den stång du klickar på till de visade (ett andra klick på den tar bort den).
- **Tillbaka till projektets** återgår till projektets val, som anges för varje slag i **Armeringsinställningar → Visas som standard** (fördelningar visar alla sina stänger, armeringsuppsättningar en, fria stångset alla, tills du väljer annat).

Endast en vy som ser fördelningen framifrån ritar färre stänger: en plan av en platta, en sektion längs en vägg. En sektion tvärs över stängerna skär fortfarande var och en till sin punkt. Förteckningen, mängderna, IFC-exporten och 3D räknar alltid varje stång. Ett fritt stångset som bara visar några av sina stänger utelämnar övriga helt ur ritningen, vilket gör en plan med tusentals stänger snabb att rita. Ett skript kan ställa in en egen vy för sig (`rebar.display {id, viewId, display}`).

**Måttkedjans ändar.** En fördelnings eller uppsättnings måttkedja markeras i sina ändar med ett kort streck, precis som ett mått. I etikettstilen (**Markerad med: En måttkedja**) väljer **Ändar** markeringen vid början och vid slutet: **Streck**, **Snedstreck**, **Öppen pil**, **Fylld pil**, **Punkt**, **Inget** eller en av **Detta projekts symboler** (en symbol du ritat och sparat, lagd pekande ut från kedjan, i sin egen storlek när storleken lämnas tom eller 2 mm); därefter deras storlek i mm på papperet, deras linjetjocklek och deras färg. Ställ in det för projektet i Armeringsinställningar (varje slags etikett), eller för en enskild fördelning i dess egenskaper.

![Ett set med tolv fria stänger i en konstruktionsplan som visar sina tre mittersta stänger, sin måttkedja med fyllda pilspetsar i ändarna, etiketten 12Ø12/200 och positionsballongen](shots/rebar-symbolic.webp)

![Avsnittet Visade i en uppsättnings egenskaper: läget, Välj i vyn och Lägg till i vyn](shots/rebar-shown-properties.webp)

## Fria stänger i modellen

En **fri stång** är ett järn i modellen, inte i en ritning: ett IFC-armeringsjärn (IfcReinforcingBar) med en centrumlinje i rummet som du formar punkt för punkt, plant eller bockat i 3D, så som armeringen i en krökt balk, en ramp, en trappa eller ett valv kräver. Gruppen **Fria stänger** på fliken Enkel armering har två verktyg:

- **Fri stång** (<kbd>FB</kbd>): klicka ut dess punkter. I 3D hamnar de där du snappar dem, på en värds hörn och kanter på deras höjder; i en plan hamnar de på **Höjden** i verktygets list över våningens nivå. <kbd>Enter</kbd> avslutar stången.
- **Stång från en linje:** rita en linje, en polylinje eller en båge i valfri vy (i en sektion ligger den i sektionens plan) och peka på den: stången tar dess punkter. Linjen förblir en linje; stången behåller ingen länk till den.

Verktygets list väljer **Diameter**, hur många **Stänger** (fler än en skapar ett set, lagt ut med angiven delning) och delområdet. Ett sets stänger är kopior av den första, lagda tvärs över dess plan; ge det en bana i stället (ett skripts `path`) så följer de banan. Längs en bana flyttas de, alla vridna åt samma håll som den första; kryssa i **Vriden längs banan** i dess egenskaper (ett skripts `alignToPath: true`) så vrider sig varje stång även med banans riktning där den står (dess bäring och dess lutning, aldrig rullad), så att de tvärgående järnen i en krökt brobana förblir vinkelräta mot den: några få set i stället för tusentals enskilda stänger. En bana som anges med punkter på en kurva vrider dem med själva kurvan, inte korda för korda; vid ett hörn på mer än 15° behåller varje del sin egen riktning.

Stången bockas vid varje punkt med dornradien från projektets regler (4Ø upp till Ø16, 7Ø däröver, precis som Rebar 2D bockar), om du inte ger den en egen **Bockningsradie**. **Krokar** i dess början och slut (90°, 135° eller 180°) bockas in i stångens sista bockning, med ändlängder enligt reglerna.

**Redigering.** Markera stången: i 3D har varje punkt ett grepp som flyttar den ut ur stångens plan och uppåt (tvärs över, för en stång som ligger plant); i en plan, sektion eller fasad flyttas dess punkter tvärs över vyn och greppet mellan två punkter lägger till en ny där; ett högerklick på en punkt tar bort den. I egenskaperna kan varje punkt skrivas in (x, y, z), läggas till efter en annan eller tas bort.

**Bockningskontrollen.** Egenskaperna anger stångens **form** (rak, L, U eller polylinje när den är en sådan och ligger i ett plan, **Fri form** när den är bockad i 3D), dess **nominella längd** (polygonen och krokarna, så som förteckningen räknar) och dess **utvecklade** längd (längs bockningarna), dess massa och vad som inte går ihop: en bockning med för lite rak stång intill sig för sin radie, en radie mindre än dornens, en stång som vänder tillbaka på sig själv. Dessa listas, men nekas aldrig: stången behåller den form du gav den.

![Fyra Ø16 fria stänger på ett valv, med en punkt flyttad ut ur sitt plan, markerade i 3D med sina grepp](shots/free-bars-3d.webp)

![En fri stångs egenskaper: form, nominell och utvecklad längd, massa, diameter, stål, bockningsradie, krokar, set och punkter](shots/free-bar-properties.webp)

**I sin värd.** Med **I sin värd** ikryssat i verktygets list får en stång som värd den balk, pelare, platta, vägg, grundplatta eller trappa som dess första punkt ligger i, och **följer** den: när värden flyttas, vrids, blir längre eller tjockare behåller varje punkt sitt avstånd till den yta den låg närmast, så att täckskiktet bevaras och ändarna följer värdens ändar, i samma ångrasteg som värdens ändring. Egenskaperna kontrollerar sedan **täckskiktet** (stångens eget, annars inställningarnas): en punkt närmare en yta än täckskiktet, eller utanför värden, listas. Avmarkera **Följer sin värd** för att låta stången ligga kvar där den är. En kropp skapad av ett skript (en balk, en pelare eller en brobana skapad med `element.createBody` / `element.setBody`) är också en värd: dess låda tas i den riktning som dess placering vrider den mot, längs dess egen längsta planriktning, och täckskiktet mäts mot själva dess ytor, så att en rund pelares järn kontrolleras mot dess krökta yta och järnen följer med när skriptet sätter dess kropp på nytt (flyttad, vriden, djupare).

**Förankrad i.** Armering fortsätter in i byggnadsdelarna omkring den: en pelares järn står i fundamentet och slutar i oket, en väggs järn står i sin sula, en brobanas järn viker ned i landfästmuren. Låt en sådan stång ha den byggnadsdel den tillhör som värd och lista de andra under **Förankrad i** i dess egenskaper: **Välj i vyn** och klicka på varje byggnadsdel i en plan eller i 3D (ett andra klick tar bort den; × gör det också). En punkt på stången utanför dess värd kontrolleras då mot den byggnadsdel den ligger i, med täckskiktet mätt mot *den* byggnadsdelens ytor; en punkt som inte ligger i någon av dem listas som utanför. Bredvid varje byggnadsdel visar egenskaperna längden av stången inuti den, inklusive dess bockningar och krokändar. Skriv in en **Förankring** för att få en kortare sådan listad; lämnas den tom visas bara längderna (Lapin antar ingen egen förankringslängd). Stången följer bara sin värd: flytta pelaren så följer dess järn med den, med sina längder i fundamentet och oket mätta på nytt; flytta bara fundamentet så stannar järnen kvar där de är, listade om de inte längre ligger i det, eftersom det är ditt beslut att flytta dem. Flyttade tillsammans tar pelaren, fundamentet och oket med sig järnen en gång. I IFC kopplas varje byggnadsdel till stången (IfcRelConnectsElements namngiven *Anchorage*, värdens namngiven *Host*).

![En pelarstångs egenskaper: förankrad i fundamentet och oket, med den längd den har i vardera](shots/free-bar-anchored.webp)

**Egen area eller massa.** En lina eller ett specialjärn har inte cirkelarean av sin diameter: en 15,7 mm spännlina är 150 mm², inte 194. Skriv in dess **Egen area** (mm²) eller **Egen massa** (kg/m, före arean) i dess egenskaper (ett skripts `area` eller `massPerMetre`): dess massa, mängderna, förteckningarna och IFC-tvärsnittet räknar då med detta, medan den fortfarande ritas och byggs med sin diameter. Tomt: diametern gäller.

**Ritade järn till modellen.** **Järn till modellen** gör de järn som markerats i en ritning till stänger i modellen: vart och ett behåller sin position, diameter, sitt stål, sina krokar och sin värd, dess kopior tvärs över sin värd eller dess matris blir dess set, och det ritade järnet (med dess kopior visade i andra vyer) ersätts i ett enda ångrasteg. Förteckningen behåller samma rader. Byglar och förbindare förblir ritade (deras modelljärn kommer från balkens eller pelarens typ).

**Ritningar.** Fria stänger är modellelement i kategorin Armering: planer, sektioner och fasader snittar och ser dem som vilken kropp som helst från LOD 300 (en länkad modells järn från LOD 400), märkta som de ritade järnen (`1Ø16 L=5400`, med positionen i en ballong; dra etiketten med dess grepp), och 3D-vyn visar dem när den visar kategorin Armering (att placera ut en i 3D slår på den). Ett fritt stångset märks på samma sätt som en armeringsuppsättning, enligt etikett slaget **Fria stångset**: dess antal, diameter och delning (`3Ø16/80`), och, sett framifrån, en måttkedja från den första stången till den sista; det kan visa bara några av sina stänger (se [Visade stänger](#shown-bars-and-the-strings-ends)). Stångens egen etikettstil finns i dess egenskaper.

![En balks tvärsnitt vid LOD 300 som skär tre modellstänger skapade från ett ritat järn, märkta 3Ø16/80](shots/free-bars-section.webp)

**Förteckningar och tillverkning.** Armeringsförteckningen listar fria stänger efter sin position med sin nominella längd, och den utvecklade i sin anmärkning (skriven enligt projektets beteckningar: Armeringsinställningar → Beteckningar); bockningslistan enligt standarden ger en stång som ligger i ett plan dess skänklar, och en stång bockad i 3D koden **free** utan mått. BVBS-exporten skriver en plan stång som en BF2D-post; en stång bockad i 3D kan inte skrivas som BF2D och lämnas utanför, med besked om det.

**IFC.** En fri stång exporteras som en IfcReinforcingBar vars kropp är en svept skiva (IfcSweptDiskSolid) av dess radie längs dess verkliga centrumlinje (linjer och bågar, en IfcIndexedPolyCurve), en för varje stång i dess set, dess punkter som sin 3D-axel, dess stål, diameter och längd, en IfcReinforcingBarType för varje position, och egenskapssetet Lapin_Rebar (position, form, längder, massa). Lapin läser tillbaka den som samma stång, under samma GlobalId.
