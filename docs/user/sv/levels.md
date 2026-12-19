---
title: Nivåer och planer
order: 60
summary: Lägg till nivåer, ange deras höjder och se en annan nivå under den plan du ritar på.
---

<!-- video levels -->

## Nivåer

Projektutforskaren listar nivåerna överst, med den högsta först. **+** bredvid **Nivåer** lägger till en nivå ovanför den högsta. Pilen före **Nivåer** fäller ihop listan och öppnar den igen (sparas på denna dator, precis som utforskarens övriga avsnitt); från tretton nivåer och uppåt rullar den öppna listan för sig själv, cirka tolv rader hög, så att vyerna och ritningsbladen nedanför förblir inom räckhåll och den nivå du arbetar på hålls synlig.

**Flera nivåer på en gång.** Knappen bredvid **+** (eller **Annotera → Referens → Nya nivåer…**) öppnar **Nya nivåer**. Skriv **Våninghöjder** nedifrån och upp, åtskilda av mellanslag, på samma sätt som axelnätets avstånd skrivs: `3*3000 2800` skapar fyra våningar, tre 3000 höga och en 2800. Den första står på **Basnivå** (överkanten på den högsta nivån, om du inte skriver en annan); varje nästa står på den under. **Namn** är ett mönster där `{n}` är numret, räknat från **Första numret**: `Nivå {n}` från 3 ger Nivå 3, Nivå 4…. Listan bredvid visar varje ny nivå med dess höjd. De nivåer som redan finns lämnas som de är, och de nya är ett enda ångra-steg.

![Nya nivåer: fyra våningar utifrån sina höjder](shots/new-levels.webp)

**Byta namn på nivåer.** Högerklicka på en nivå i projektutforskaren och välj **Byt namn**, eller fokusera dess rad och tryck på <kbd>F2</kbd>; skriv namnet och tryck på <kbd>Enter</kbd> (<kbd>Esc</kbd> behåller det gamla). Ett dubbelklick öppnar fortfarande bara nivån.

**Alla nivåer i en tabell.** Knappen **Nivåer…** bredvid **+** (även **Hantera → Inställningar → Nivåer…**, **Hantera → Projektinställningar…**, eller `LEVELS` på kommandoraden) öppnar en tabell över varje nivå, den högsta först: **Namn**, **Basnivå**, **Höjd**, **Överkantsnivå** beräknad utifrån dem, samt nivåns planintervall: **Överkant**, **Snittplan**, **Underkant** och **Vydjup**. Klicka i en cell och skriv; <kbd>Enter</kbd> behåller ändringen och flyttar till cellen nedanför, så en hel kolumn med namn kan skrivas i ett svep. Varje ändring är ett ångra-steg och gör detsamma som samma fält gör på annat håll: namn som i utforskaren, basnivå och höjd som i nivåns egenskaper (att flytta basen håller toppen kvar där den är), och intervallet som i **Vy → Vyintervall**. Överkant, Nederkant och Vydjup är avstånd från den nivå som dialogen Vyintervall sätter dem på (en kolumns verktygstips namnger den); en nivå utan egen plan visar standardintervallet och får sin plan när du först ställer in ett intervall på den. Om projektet avvisar ett värde visas orsaken under tabellen. Två nivåer får dela namn; tabellen anger detta bredvid dem.

Markera en nivå för att se dess **basnivå** och **toppnivå**. Båda kan ligga över eller under ±0.00. Dess höjd är avståndet mellan dem. När du flyttar basen stannar toppen där den är. Ett nytt projekt börjar med Grund, Bottenvåning och Våning 1. En nivå är högst 100 m hög och ligger inom ±10 km från ±0.00: ett värde skrivet i fel enhet avvisas. En trappa som skulle stiga mer än 50 m till nivån ovanför stannar där och talar om varför.

![En nivås egenskaper: basnivå, toppnivå och höjd](shots/level-properties.webp)

Varje nivå har sin egen plan under **Planritningar**. Dubbelklicka på en plan för att rita på den nivån. Nivån du ritar på visas i rutan längst upp till vänster i vyn.

I sektioner och fasader markeras varje nivå till höger med sitt namn och sin höjdnivå. Klicka på en nivås linje där för att markera den och dra den sedan upp eller ner (eller använd **Flytta**, <kbd>M</kbd>): nivån och allt på den går upp eller ner lika mycket, med bibehållen höjd, i ett ångra-steg. En nivå flyttas bara upp eller ner; för att kopiera en använder du dupliceringsknappen bredvid den i projektutforskaren. **Hantera → Objektstilar → Dolda linjer** ställer också in **nivåmarkören**: en öppen triangel, en triangel med vänstra halvan svart (så som den rumänska standarden ritar den), en svart triangel eller ett streck, samt dess storlek på papper.

**Granska en nivåflytt i 3D.** Innan en nivå flyttas (dess **basnivå**, **toppnivå** eller höjd skriven, eller dess linje dragen eller flyttad i en sektion eller fasad) räknar Lapin ut vad ändringen skulle göra med modellen och visar den, när det har betydelse, i 3D-vyn först. Allt som ändringen inte berör bleks. **Rött** är det som skulle tas bort eller lämnas med ett problem (exempelvis en vägg vars topp skulle hamna under dess bas). **Grönt** är det som skulle förlängas eller skapas: väggarna som går upp till den nivå du höjer växer, och en färgad låda visar vart var och en skulle nå. **Gult** är det som i övrigt skulle ändras i höjd eller förskjutning, såsom väggarna på en nivå vars topp ligger kvar medan dess bas höjs. Det som bara följer med upp eller ner med sin nivå behåller sina egna färger. En list överst i vyn räknar varje färg. Tryck på <kbd>Enter</kbd> eller **Bekräfta** för att utföra ändringen, i ett ångra-steg; <kbd>Esc</kbd> eller **Avbryt** lämnar modellen som den är. **Arkiv → Inställningar → Allmänt → Nivåändringar** styr när detta visas: **När den tar bort, bryter eller omformar många element** (standard: något tas bort eller går sönder, eller tio eller fler element som ändrar form), **Alltid** eller **Aldrig**.

![Våning 1 höjd 400 mm: väggarna som går upp till den i grönt, resten blekt, och listen för att bekräfta](shots/level-move-review.webp)


Höjdnivåer skrivs i projektets enheter: i meter (+3.00) i ett metriskt projekt, så som ritningar skriver nivåer, och i fot och tum (+9'-10 1/8") i ett imperiellt. Utforskaren, rutan längst upp till vänster i vyn, nivåmarkeringarna i sektioner och fasader och höjdmåtten följer alla med.

## Relativa eller absoluta nivåer

Nivåer skrivs relativt ±0.00 om du inte anger annat. **Hantera → Plats → Nivåer** ställer in hur hela projektet skriver dem:

- **Nivåer skrivna som**: **Relativt ±0.00** (+3.00, standard), **Höjder (absoluta)** (+653.00, höjden över havet, som en bygglovssektion visar den) eller **Båda** (+3.00 (+653.00)).
- **Nollnivåns våning**: den våning vars nivå är ±0.00 på ritningar (exempelvis bottenvåningen). **Ingen** behåller modellens 0.00. Modellen flyttas inte.
- **±0.00 =**: höjden över havet för ±0.00. Skriv 650.00 så sätts baspunktens höjd så att ±0.00 hamnar på 650.00; modellen flyttas inte. Bredvid den står kopplingsnoten som ritningar skriver den: ±0.00 = +650.00.

![Hantera → Plats → Nivåer: båda, ±0.00 = 650.00 och beteckningssättet](shots/level-datum.webp)

Höjden över havet är alltid baspunktens höjd; mätpunktens höjd är enbart informativ. Varje nivå följer efter: nivåmarkeringarna i sektioner och fasader, höjdmåtten, punkthöjderna, plattformarna, höjdkurvornas texter, rännornas bottenhöjder, hålens bottnar samt nivåplatshållarna i symboler, dokument och ritningshuvuden.

![En sektion vars nivåmarkeringar visar +0.00 (+650.00)](shots/level-datum-section.webp)

En vy kan ange ett eget sätt: **Nivåer** i vyns egenskaper (som projektets, relativt, absolut eller båda). På ett ritningsblad ställer **Nivåer i dess vyer** in varje vy som lagts på det på en gång, och varje vy behåller det. Ett enskilt höjdmått anger sitt eget i **Skrivs som**, och likaså en terrängs punkthöjder: **Skrivs som** bredvid **Höjdpunkter** i terrängens egenskaper ställer in alla på en gång (som vyns, relativt, absolut eller båda). Teckenförklaringen till en terrängs höjdanalys skriver sina nivåer på det sätt som den öppna vyn gör.

**I förteckningar.** En fältförtecknings kolumn med nivåer (en vånings höjd, `storey.elevation`, eller någon annan höjd i modellen) tar ett nivåformat på sin rad (listan efter **Format**): **inte en nivå** skriver dess tal som tidigare; **som projektets**, **relativt ±0.00**, **absolut (höjder över havet)** eller **båda** skriver den som ritningarna skriver nivåer. En nivåkolumn listar sina värden och summeras aldrig på totalraden.

**Beteckningssättet.** Under **Nivåer** ställer blocket **Beteckningar** in texterna: den relativa nivån `{level}`, höjden över havet `{altitude}`, båda `{level} ({altitude})`, kopplingsnoten `{level} = {altitude}`, nolltecknet ±, plustecknet, minustecknet och plustecknet före en absolut höjd. Förinställningarna är vägledande och bör kontrolleras mot den praxis du arbetar efter: **Frankrike (NGF)** skriver 653.00 NGF utan plustecken; **Rumänien (MN75)** +653.00 MN75; **Tyskland (NHN)** 653.00 ü. NHN. En symbol eller ett ritningshuvud läser `{level.altitude}`, `{level.relative}`, `{level.tie}`, `{project.altitude}` och `{project.levelTie}`; ett dokument `{{project.altitude}}`, `{{project.levelTie}}` och, för varje våning, `{{storey.altitude}}` och `{{storey.level}}`.

**I IFC.** Exporten skriver höjden över havet som IfcBuildings ElevationOfRefHeight (och, som tidigare, IfcSites RefElevation samt kartomvandlingens höjd); våningarnas höjder förblir modellens. Läget och nollvåningen följer med i Lapins egna data och kommer tillbaka när Lapin läser filen. En IFC från ett annat program utan kartomvandling ger ett projekt utan egen höjd dess höjd från ElevationOfRefHeight, annars från RefElevation.

Ingenting sparas förrän du ändrar något: ett projekt skapat i en äldre version skriver sina nivåer som tidigare.

## Se nivån under

För att se en annan nivå medan du ritar väljer du den under **Underlag** i planens list. Den nivåns plan ritas under, blekt och grå, så som dess planvy visar den: det som ritats på den och även en DXF som importerats till den. Bara dess element följer med, inte dess anteckningar: dess axlar, nivåmarkeringar, måttsättningar, taggar, texter, rumsnamn och sektionsmarkeringar stannar på sin egen plan, så att ett axelnät som delas av båda nivåerna ritas en gång, av den plan du befinner dig i (en DXF som importerats på den nivån kommer ändå med hel, inklusive dess texter). Du kan snäppa mot den, men du kan inte markera den.

För att kontrollera att väggar och öppningar linjerar kan du tona underlaget: bredvid listan **Underlag** målar färgknappen det i en enda färg (**×** bredvid återgår till grått) och skjutreglaget ställer in hur starkt det är, från 5 till 100 %. Varje ändring är ett ångra-steg. Utseendet tillhör planvyn självt, sparas med projektet och kommer tillbaka på en annan dator och för dem du delar projektet med. En nivås plan som ännu inte har någon egen vy blir dess planvy när du ändrar utseendet, med den nivån vald i **Underlag**. Ett utseende som den här datorn kom ihåg för en plan från en tidigare version visas fortfarande och sparas i vyn första gången du ändrar det.

![Våning 1 ritad över bottenvåningen, visad som underlag](shots/underlay.webp)

**Trace** i planens list (<kbd>Alt</kbd>+<kbd>T</kbd>) döljer underlaget och visar det igen med ett klick, utan att ändra projektet, precis som Archicads Trace gör; pilknappen bredvid (<kbd>Alt</kbd>+<kbd>Shift</kbd>+<kbd>T</kbd>) stegar underlaget till nivån under, nivån över och ingen. Listan **Underlag** erbjuder också **Vyer och referenser**: vilken annan planvy som helst (en speglad takplan, en annan plan av en nivå med sitt eget vyintervall) eller en referens (nedan) kan vara underlag, en i taget.

**Lås vyn mellan planer** (Arkiv → Inställningar → Mus och navigering, av som standard) håller samma punkt i byggnaden mitt på skärmen, med samma zoom, när du växlar från en plan till en annan, vare sig en annan våning eller en annan plan av samma våning. Endast planer deltar: sektioner, fasader, ritningsvyer, ritningsblad och 3D behåller sin egen kamera. Planer som är öppna sida vid sida (delad vy) följer varandra när du panorerar och zoomar en av dem. Med växeln påslagen visar planens list **Låst**; klicka på den för att låta just den planen behålla sin egen zoom och position (en detaljplan), och klicka igen för att ta tillbaka det.

Underlaget hjälper dig bara att rita; det skrivs inte ut. För att skriva ut andra nivåers element på en plan öppnar du planvyns egenskaper och väljer dem i **Visade våningar**. Du kan visa några nivåer eller alla, i halvton om du vill. Deras dörrar, fönster, trappor, möbler och övriga element som en plan ritar med en symbol ritar den symbolen, som på sin egen vånings plan (också i halvton när det valts), och planens eget bjälklag döljer dem inte. En plan vars vyintervall når under sin egen nivå (**Vyintervall**: **Underkant** eller **Vydjup** på nivån under, eller obegränsat) ritar också det som ligger i det intervallet, oavsett vilken nivå det står på, sett ovanifrån så som en sektion ritar det dess intervall rymmer; med sitt intervall på det egna bjälklaget (standard) visar den bara sin egen nivå. Trappor, dörrar, fönster, möbler och övriga element som en plan ritar med en symbol behåller den symbolen där, på planens detaljnivå, som på sin egen vånings plan (en hel trappa, med sin gånglinje och sina räcken, eftersom hela trappan ligger under snittet); när det bara är vyintervallet som visar dem döljs de där något som planen ser ligger över dem, såsom ett mellanliggande bjälklag eller väggen över en dörr. Väggar, bjälklag och övriga element ritas med sina konturer sedda ovanifrån.

## Referenser

Projektutforskarens **Referenser** håller ritningar åtskilda från varje vy: en inmätning, en situationsplan, en skannad ritning eller PDF som du ritar av. De skräpar aldrig ner en plans eget ritlager, och varje plan kommer ihåg vilka den visar.

- **+** skapar en referens och öppnar den. Importera en PDF, en bild eller en DXF till den (**Arkiv → Importera**), eller rita i den, som i vilken ritningsvy som helst; dess koordinater är planens. **Bakgrund** i dess list lägger en nivås plan, eller en planvy, blekt bakom den för att passa in ritningen mot den; du kan snäppa mot bakgrunden. Den plan du skapade den från visar den direkt.
- I listan verkar varje rad på den öppna planen: ögat visar eller döljer den där, skjutreglaget ställer in dess opacitet, **U**/**O** ritar den under eller över planen, och skrivaren skriver ut den på den planens ritningsblad (av från början: en referens stannar på skärmen tills du ber om annat). Ett dubbelklick, eller **Redigera referens** i dess högerklicksmeny, öppnar den; **Inte i denna plan** och **Ta bort referens** finns också där.
- En plan snäpper mot de referenser den visar; de markeras aldrig i den.
- En länkad DXF (**Arkiv → Importera → Länka DXF…**) listas också: dess öga, opacitet och **U**/**O** fungerar likadant, plan för plan, och dess skrivare är länkens egen **Skrivs ut på ritningsblad**.
- Referenser är arbetsritningar, inte byggnadselement: de skrivs inte till IFC och räknas aldrig med.

## Kopiera till andra nivåer

För att upprepa väggar, bjälklag eller en hel planlösning på andra nivåer markerar du den (väggar med sina dörrar och fönster, bjälklag, rum, en grupp…) och väljer **Ändra → Kopiera till våningar**. Du kan också skriva `COPYSTOREY` på kommandoraden, eller högerklicka på markeringen i en plan eller i 3D-vyn. Bocka i de nivåer du vill kopiera till. **Alla ovanför** och **Alla under** bockar i varje nivå över eller under markeringens, och ett Shift-klick bockar i varje nivå mellan den och den du klickade på senast. Nivån som markeringen står på går inte att bocka i.

![Kopiera till våningar: två nivåer ibockade och alternativen](shots/copy-to-storeys.webp)

- **Relativ** (standard): varje kopia står på samma höjd över sin nya nivå som originalet över sin egen. En vägg ritad på bottenvåningen står på våning 1.
- **Absolut**: varje kopia stannar där originalet är i rymden, på den nya nivån. Dess basförskjutning tar upp skillnaden.
- **Även värdelementens underordnade**: dörrar och fönster följer med sina väggar, och öppningar med det de skär i. Taggarna och måttsättningarna för de kopierade elementen går från sin nivås plan till den nya nivåns plan. Ett rum tar med sina ytskikt och en trappa utrymmet under sig. Bocka ur alternativet för att kopiera väggarna utan deras dörrar och fönster.
- **Återskapa relationer mellan kopiorna**: väggar som möts i ett hörn eller ett T ansluts på samma sätt på varje ny nivå. En vägg ansluten till ett bjälklag eller ett tak som kopieras med den ansluts till den kopian. En grupp blir en grupp av kopiorna, och en sammanställning kopieras hel. En trappa stiger till nivån ovanför sin nya nivå och skär sitt eget hål i bjälklaget där.
- **Hoppa över dubbletter**: en nivå som redan har samma element på samma plats får inget andra. Meddelandet längst ner säger hur många som hoppades över.

Kopiorna använder samma typer som originalen och får nya IFC GlobalId:n. Alla kopior är ett enda steg att ångra och förblir markerade efteråt, så att du kan flytta eller ändra dem tillsammans. I en delad session kan en gästs kopior bara ångras av den gästen.

![Bottenvåningens väggar och bjälklag kopierade till de två nivåerna ovanför, i 3D](shots/copy-to-storeys-3d.webp)

För att i stället flytta markeringen till en annan nivå väljer du **Ändra → Flytta till våning**. Den behåller elementens höjder över den nya nivån, eller håller kvar dem där de är i rymden.

## Ett elements höjd

Ett element på en nivå står på nivåns höjd plus en förskjutning från den. **Egenskaper → Placering** visar dess **Våning**, dess **Förskjutning från nivå** och dess **Höjd** över ±0.00: underkanten på en vägg eller pelare, överkanten på ett bjälklag eller en balk (en balks förskjutning räknas från nivåns topp, där nivån ovanför börjar, så den visas som **Överkantsförskjutning (från nivån ovanför)**), underkanten på en grundplatta (dess typs bottennivå under nivån, plus förskjutningen). Skriv in ettdera värdet så följer det andra med: elementet flyttas i varje vy, i ett ångra-steg. För att lägga ett element på en annan nivå ändrar du dess **Våning**. Det du ritar i en plan hamnar på den planens nivå.
