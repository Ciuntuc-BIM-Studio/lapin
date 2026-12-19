---
title: Konstruktion
order: 50
summary: Pelare, balkar och grundläggningar, deras typer och hur de möts.
---

Fliken **Konstruktion** samlar stommen och grundläggningen.

![Fliken Konstruktion](shots/ribbon-structure.webp)

## Stomme

- **Pelare** (<kbd>CL</kbd>): klicka där den ska stå. En pelare går från sin nivå till nivån ovanför. **Basförskjutning** i verktygets list anger före placering var pelarnas bas står i förhållande till sin nivå: 0 ställer den på nivån, ett negativt värde sänker den (ner i exempelvis en grundplatta); det är samma fält som **Basförskjutning** i Egenskaper, använder projektets enheter och sparas på den här datorn. Precis som i Egenskaper behåller pelaren sin höjd, så dess ovankant flyttas med samma förskjutning; för att hålla ovankanten mot nivån ovanför ger du den en egen **Höjd** i Egenskaper eller ansluter dess ovankant.
- **Verktygsegenskaper** (fliken som öppnas med verktyget): medan **Pelare** eller **Balk** är aktiv visar den vad nästa element får: dess **Typ** (projektets standard, eller en av dess typer, med **Redigera typer…** bredvid), en pelares **Basförskjutning**, en balks **Överkantsförskjutning**, **Slutöverkant** och **Lutning**. Det är samma fält som i kommandoradens list, så en ändring i det ena syns i det andra.
- **Balk** (<kbd>BM</kbd>): klicka på dess två ändar; med **Båge** i kommandoradens list (**Linje** / **Båge**), klicka på dess två ändar och sedan på en punkt som bågen passerar genom. **Böjd balk** (<kbd>BC</kbd>) startar Balk-verktyget redan inställt på **Båge**. **Överkantsförskjutning** i verktygets list anger före placering var balkarnas ovankant ligger i förhållande till ovankanten på deras nivå (där nivån ovanför börjar): 0 lägger den där, ett negativt värde sänker den; det är samma fält som **Överkantsförskjutning** i Egenskaper, använder projektets enheter och sparas på den här datorn.
  En balk hänger från nivån ovanför: dess ovankant ligger vid nivåns ovankant (nivåns **Toppnivå**, där nivån ovanför börjar). **Egenskaper → Placering → Överkantsförskjutning (från nivån ovanför)** flyttar den därifrån: 0 behåller dess ovankant vid nivån ovanför, −50 sänker den 50 mm; **Överkantshöjd** visar var dess ovankant ligger över ±0,00, och du kan skriva in den i stället. Om en balk inte hamnar där du förväntar dig, kontrollera nivåernas höjder först ([Nivåer](levels.md)).
- **Pelare vid axelkors** placerar en pelare i varje korsning i axelnätet. För att rita axlarna, använd **Anteckna → Axelnätslinje** (<kbd>GR</kbd>).

**Ändra en pelares eller balks typ och dimension.** Markera den: **Egenskaper → Modell (3D) → Konstruktion** har dess **Typ** (flera markerade ändras tillsammans) och dess material. Tvärsnittets dimension hör till typen: **Konstruktionstyper…** bredvid listan ändrar den för varje element av typen, eller skapar en ny typ för den här.

## Lutande balkar

En balk kan luta: ge dess ände en egen ovankant. Lutande betongbalkar under taksparrar, en vindsstomme, en portals lutande balk ritas med samma **Balk**-verktyg, i plan.

- **I verktygets list**: **Slutöverkant** är ovankanten vid balkens ände (ditt andra klick), mätt på samma sätt som **Överkantsförskjutning** från nivåns ovankant; tomt håller balken vågrät. Eller skriv dess **Lutning**, i % eller ° (`25%`, `14°`): ändens ovankant räknas ut för varje balk du ritar och stiger från första klicket till det andra (en negativ lutning faller). Att ange det ena rensar det andra; båda sparas på den här datorn.
- **I Egenskaper** (markera balken: **Egenskaper → Modell (3D) → Mått**): **Överkantsförskjutning** är startens, **Överkantsförskjutning (slut)** är ändens, båda mätta från ovankanten på balkens nivå (på en vågrät balk är **Överkantsförskjutning (slut)** tomt: skriv ett värde för att få den att luta, töm fältet för att göra balken vågrät igen); **Lutning** visar lutningen beräknad från de två värdena och balkens längd i plan, och tar emot en ny i % eller °: varje markerad balk får sin egen slutöverkant utifrån sin egen längd, i ett enda ångrasteg. **Referenslinje** anger vilken linje i tvärsnittet som höjderna avser: dess **ovankant** (det vanliga), dess **centrum** eller dess **underkant** (praktiskt när balken vilar på en lutande undersida).
- **Från ett skript eller en AI-agent** (Python, MCP-servern): `structure.addBeam` tar ändarnas höjder i modellen som `z1` och `z2` (eller `topOffset` och `topOffsetEnd` från nivåns ovankant), och `structure.setBeamEnds` ändrar en befintlig balks ändar: `{"ids": [...], "z1": 3.0, "z2": 4.5}` sätter startens och ändens höjd i modellen, endera ensamt behåller den andra, i ett ångrasteg; `structure.setBeamSlope` tar en lutning (`0.25` är 25 %).
- **Tvärsnittet förblir vinkelrätt mot balken**, så som en gjuten lutande balk ser ut: en 250 × 400-balk är 400 hög tvärs över sin lutning, så den är högre mätt lodrätt (400 / cos α). Dess sidor förblir lodräta och **dess ändar kapas lodrätt**: två halvor som möts vid en nock möts mot en vertikal yta, och hörn och T-möten med andra balkar i plan fungerar som för vågräta balkar.
- **Pelare**: en lutande balk stannar mot ytan på en pelare den möter vid sin egen höjd där, precis som en vågrät balk gör.
- **Mängderna** tar den **verkliga längden** längs lutningen: en balk som är 6 m lång i plan och stiger 1,5 m är 6,185 m lång, och dess volym är tvärsnittet gånger den längden.
- **IFC**: balken är en IfcBeam vars axel löper i rummet (en 3D-linje genom dess två ändar) och vars kropp är dess profil svept längs lutningen och lodrätt kapad i ändarna; dess slutöverkant följer med i dess `Lapin_Intent`-uppsättning, så Lapin läser tillbaka den som samma lutande balk.
- Ännu inte: en **böjd** balk kan inte luta (den förblir vågrät på startens höjd, och Egenskaper säger varför), och en stålbalks avsmalning byggs inte på en lutande balk (dess ståländar och hål byggs). Lutande pelare, och en balk som följer sitt tak när taket ändras, kommer härnäst.

![Två lutande balkar som möts vid en nock mellan två pelare](shots/structure-sloped-beam-3d.webp)

![En lutande balks Lutning i Egenskaper](shots/structure-sloped-beam-properties.webp)

![Balkverktygets Slutöverkant och Lutning](shots/structure-sloped-beam-tool.webp)

### Balkar i sektioner, fasader och 3D

- **På en sektion, en fasad eller ett referensplan** ritar verktyget **Balk** där du klickar: dess två klick är balkens ändar i modellen, på sina höjder, så en portals balk eller en vindsbalk som lutar ritas så som den ses. Balken hamnar på den nivå som håller dess nedre ände (en överkant på en nivå hör till nivån under). **Referenslinje** i verktygets list anger vilken linje av balken dina klick ger: dess **Överkant**, dess **Centrum** eller dess **Underkant** (rita den till exempel längs dess undersida, under ett lutande innertak). Snappa till det vyn visar: en pelares topp, en annan balks ände, ett taks undersida.
- **I 3D-vyn** får en ände du snappar till något utanför nivån den höjden (en pelares översta hörn, en balks ände, ett takhörn); en ände som klickas på nivån tar listens **Överkantsförskjutning** eller **Slutöverkant**, som i en plan.
- **Under taket**: markera det i verktygets list så hamnar varje balk du placerar under taket ovanför den: båda dess ovankanter på takets undersida vid ändarna (den lägsta tvärs över dess bredd, så ingen kant sticker upp), minus förskjutningen som skrivs bredvid. För balkar som redan är ritade gör motorns `structure.beamToPlanes` detsamma för en markering, under taket ovanför dem eller under ett tak, en platta eller en balk du namnger, i ett ångrasteg. Det görs en gång: om taket ändras senare stannar balken där den är.
- **Dra ändarnas höjder**: markera en rak balk och dra greppet i endera änden uppåt eller nedåt, i 3D eller i en sektion eller fasad som ser den på längden; varje dragning är ett ångrasteg.
- **Ändkapningar**: i **Egenskaper** anger **Startsnitt** och **Slutsnitt** hur en lutande balks fria ände kapas: **lod** (tomt, det vanliga: en lodrät yta), **vinkelrätt** mot balken, eller **plan** (en vågrät yta, balken vilande på ett upplag på den höjden, eller under en plan platta vid dess överkant). Snittet går genom ändens punkt på referenslinjen. En sammanfogad ände behåller fogens snitt, och en ände som stannar mot en pelares yta stannar där; en plan ände på en så svag lutning att den skulle löpa mer än halva balken förbi sin punkt kapas lodrätt, och Egenskaper säger varför. Mängderna följer: längden är balkens centrumlinje mellan dess två ändytor, så volymen är fortfarande dess tvärsnitt gånger dess längd.
- **Konvertera till…** på en sektion eller en fasad (rita linjerna med **Rita**, markera dem, **Konvertera till… → Balkar**): varje rak bit blir en balk mellan sina två ändar, lutande när de skiljer sig i höjd; **Linje ritad** anger vilken linje av balken linjerna är, och en bit som är brantare än **Brantaste stycket som blir en balk (°)** (60° som standard) lämnas som ritad.
- **Stålbalkar**: en lutande balk med stålprofil får sina ståländar (snitt, förlängning, urtag) och hål längs sin lutning.

![Två lutande balkar i en portal ritade på en sektion, en markerad med sina greppar för ändhöjd](shots/structure-beam-in-section.webp)

![Balkverktygets Referenslinje och Under taket](shots/structure-beam-tool-place.webp)

![Balkar placerade under ett tak i 3D, en med plan ände](shots/structure-beam-under-roof.webp)

## Fackverk och ramar från linjer

Rita ett fackverk (eller valfri ram av stänger: stagning, en fackverksbalk, en pergolas stomme) som linjer, ge linjerna profiler, så skapar Lapin ett enda element av det.

1. Öppna en **sektion**, en **fasad** eller ett **referensplan** där fackverket står (en plan fungerar också, för en horisontell ram), och rita varje stångs axel med verktygen under **Rita**: linjer eller polylinjer som möts i sina ändar eller slutar mot en annan stångs linje. För att ge linjerna en profil medan du ritar lägger du dem på ett lager namngivet efter profilen: `45x195 mm`, `45x95 mm`, `IPE 200`, `RHS 100×100×5`.
2. Markera linjerna och klicka på **Konstruktion → Fackverk från linjer** (finns också på fliken **Trä**). **Omvandla till…** öppnas på **Stångram (fackverk)**: välj profil för flänsarna/ramstängerna och för liven (virkesdimensioner eller stålprofiler), hållfasthetsklass/materialkvalitet, om ett lager namngivet som en profil ska ge sina linjer den profilen, samt sort (fackverk, stagad ram, balk…). Listan visar vad som kommer att skapas; **Omvandla** skapar det, i ett steg att ångra.

Varje linje blir en stång. Linjer längs konturen är **flänsar** (över- och underfläns) eller **ändstolpar**; linjer inuti är **liv** (vertikala sådana är stolpar). I varje knut kapas stängerna: flänsar som möter flänsar geras (i linje kapas de rakt), ett liv stannar mot en fläns yta, en stolpe under nocken stannar mot båda överflänsarna. Hela fackverket är ett enda element; dess stänger listas i Egenskaper med sina **kaplängder**.

**Egenskaper → Stänger** för ett fackverk:

- **Typ**: fackverkets linjer och profiler hör till typen, så varje fackverk av typen följer en ändring. **Redigera typen** öppnar den (material, kvalitet, sort för IFC).
- **Stångtabellen**: varje stångs roll, profil och kvalitet (tom: typens kvalitet). En ändring sker i ett steg och varje fackverk av typen följer efter.
- **Upprepa**: ett centrumavstånd och ett antal skapar kopior längs fackverkets normal (en rad takstolar längs byggnaden, exempelvis på c/c 600 mm), var och en som ett eget element av samma typ; **Omvänd** går åt andra hållet. **Flytta**, **Kopiera**, **Rotera** och **Matris** fungerar också på fackverk, så en matris längs nockens linje placerar dem längs den.
- **Redigera linjer**: med en sektion eller ett referensplan genom fackverket framför dig ritas dess linjer där som ritade linjer på lager namngivna efter sina profiler. Flytta, lägg till eller ta bort linjer med Rita-verktygen, markera fackverket och de nya linjerna tillsammans och klicka på **Konstruktion → Ersätt ramlinjer** (under **Fackverk från linjer**). En linje där en stång fanns förblir den stången (med sin profil och sitt IFC-id); en ny linje blir en ny stång.

Träfackverk listas i **Trä → Virkesförteckning** (ram, stång, tvärsnitt, klass, längd, antal, volym; upprepningar lägger till sina delar). **Konstruktion → Stångramsförteckning** listar varje ram, av trä eller stål. I IFC är ett fackverk en IfcElementAssembly (TRUSS, eller den valda sorten) av IfcMembers (CHORD, POST, MEMBER…), var och en med sin roll, tvärsnitt, kvalitet och längd i `Lapin_FrameMember`.

Ännu inte: överlappsförband och knut- eller spikplåtar, en enkel enlinjesymbol i stomplaner, fackverk som själva följer ett taks lutningar, samt parametriska mallar (spännvidd och höjd som formler).

## Temporära mått

Markera en pelare i en plan så ritar Lapin dess **temporära mått**, längs var och en av dess egna axlar, till närmaste parallella väggyta, pelare eller axelnätslinje på vardera sidan; markera en rak balk så löper de tvärs över den till de parallella balkar, väggar och axelnätslinjer som ligger på vardera sidan, och från varje fri ände längs den till den balk eller vägg den löper emot, på samma sätt som en [väggs](walls.md#temporary-dimensions) temporära mått gör.

Var de börjar och slutar följer din [måttreferens](walls.md#dimension-reference-core-face-to-core-face) (**Anteckna → Temporära mått…**): med **Kärnans ytor** mäter en pelare från sitt tvärsnitts yta (dess [ytskikt](#finish-layers-on-columns) utelämnade) till väggens kärnyta, med **Ytor** från dess puts till väggens ytskikt, med **Centrumlinjer** från dess centrum, med **Kärnans mitt** från mitten av dess tvärsnitt (dess centrum, om inte tvärsnittet är förskjutet från insättningspunkten). En balks kärnytor är dess sidor. En markerad rak balk som möter en annan balk eller en vägg i vinkel visar den vinkeln också, som kan skrivas in för att vrida den, precis som en [väggs](walls.md#angular-temporary-dimensions). Klicka på ett värde, skriv ett avstånd och tryck på <kbd>Enter</kbd>: pelaren flyttas vinkelrätt mot den mätta linjen, balken vinkelrätt mot sig själv (som när du drar den: anslutna balkar och väggar följer med) eller dess ände längs med den, i ett steg att ångra. Prickarna och hänglåset fungerar som på väggar.

Medan du placerar en pelare visas måtten, skrivskyddade, från pelaren under markören (typens tvärsnitt och ytskikt); medan du ritar en balk, från den ritade linjen. Listan **Temporära mått** i Pelar- och Balkverktygens lister väljer referensen.

![En pelares temporära mått, kärnyta till kärnyta](shots/column-temp-dimensions.webp)

## Grundläggning

- **Grundsula** (<kbd>SF</kbd>) löper under väggar. Dess yttre skikt geras i hörnen.
  Precis som balken har den **Linje** / **Båge** i listen; **Böjd grundsula** (<kbd>CF</kbd>) startar den inställd på **Båge**.
- **Grundplatta** (<kbd>PF</kbd>): klicka under en pelare. Medan verktyget är aktivt snäpper det till centrum på pelarna på planens nivå och på nivån ovanför.
- **Grundplattor under pelare** sätter en grundplatta under varje markerad pelare som saknar en, vid dess centrum och vriden med den. Utan markerad pelare tar det pelarna på planens nivå (i en grundläggningsplan, pelarna på nivån ovanför).

Rita grundläggningen på nivån **Grund**, eller ge den en egen plan.

**En grundsula består enbart av betongen** om du inte begär väggen. Medan **Grundsula** är aktiv erbjuder kommandoradens list **Enbart sula** (standard: en 600 × 400 mm betongsula, en profiltyp som skapas första gången) eller **Med vägg** (grundmuren av en sulatyp på den, med dess skikt), samt vilken sulatyp med vägg som ska användas. Valet sparas. En redan ritad sula ändras med sin typ i **Konstruktionstyper**.

![Grundsulaverktygets val i kommandoraden: enbart sula eller med vägg](shots/structure-strip-option.webp)

**I planerna.** En grundläggning ligger under bjälklaget, så en plan ritar den streckad i planen för den nivå den står på, precis som en byggnadsplan visar det som ligger under den. För att se den skuren och i vy använder du en **grundläggningsplan**: i projektutforskaren skapar **+** bredvid **Planritningar** en sådan för den aktiva nivån (skuren 0,50 m under den, med sikt 2,50 m nedåt).

**Rita i en grundläggningsplan.** Den visar även nivån under sig, och det du ritar där med ett golv-, vägg-, pelar- eller balkverktyg hamnar på den nivån (Grunden i ett nytt projekt, på −1,50); grundläggningsverktygen behåller planens egen nivå. En grundplatta som ritas där under en pelare stiger upp till pelarens bas; en grundsulas underkant ligger vid typens underkant under nivån.

**En grundplatta stiger upp till sin pelare.** En grundplatta vars punkt ligger inom en pelares tvärsnitt (inom en millimeter) får sin ovankant vid pelarens bas: pelarens nivå plus dess **Basförskjutning**, med klackarna under sig. Flytta pelaren, ändra dess nivå eller dess basförskjutning, så följer plattan med. Under pelare som står på varandra följer den den lägsta; av två lika låga, den vars centrum ligger närmast. En grundplatta utan pelare ovanför står på sin egen nivå, med typens **Underkant** under den. **Grundplattor under pelare** lägger varje platta i den högsta nivån vid eller under dess underkant (Grunden i ett nytt projekt), annars i den lägsta. En grundplatta importerad från en IFC-fil stannar där filen placerar den.

I **Egenskaper** visar en grundplatta sin **Ovankant** och **Underkant** som höjdnivåer samt den pelare den följer. Skriv en **Ovankant** för att ge den en egen: den följer då inte längre pelaren. **Vid pelarens bas** kopplar tillbaka den.

![En grundplattas nivå i Egenskaper: vid basen av sin pelare](shots/structure-pad-level.webp)

![Pelare, balkar och grundplattor i 3D](shots/structure-3d.webp)

Balkar och grundsulor kapas och flyttas med samma verktyg som väggar (se [Trimma, förlänga, dela och förskjuta väggar](walls.md)): **Ändra → Dela element** delar ett element i två där du klickar, **Ändra → Trimma/Förläng element** trimmar tillbaka det till en gräns eller förlänger det dit (en böjd grundsula fortsätter längs sin cirkel; förd till en annan balks axel förenas de två), och **Ändra → Förskjut element** kopierar det parallellt, efter dess axel eller mellan dess ytor.

## Pålar och pålelement

Tre verktyg i gruppen **Grundläggning** placerar pålar (IFC:s *IfcPile*):

- **Påle** (<kbd>PI</kbd>): klicka där den står. Listen erbjuder påltypen och en **Överkantsförskjutning (utan fundament)**.
- **Pålelement** (<kbd>PK</kbd>): klicka där pålelementets centrum ska ligga. Det placerar ett pålelement (en *IfcFooting* PILE_CAP) på pålar längs × tvärs (**Pålar**, 2 × 2 som standard), **Plinthöjd** hög (800 mm), med ovankanten på nivån. Pålarna står med det avstånd som NP 123 9.3.1 föreskriver: tre bredder för slagna pålar och två bredder plus en hundradel av längden för övriga, och deras axlar innanför pålelementets sidor med en halv bredd plus en bredd eller 25 cm, vilket som är störst, så att en påles sida är minst en bredd och 25 cm från kanten (NP 123 9.4.3); ett steg att ångra. Precis som grundplatteverktyget snäpper det till pelarna på planens nivå och nivån ovanför.
- **Pålar under grundplattor**: markera grundplattor eller pålelement, kör verktyget och ange antalet pålar längs och tvärs: varje fundament som ännu saknar pålar får det mönstret under sin lägsta klack, vridet med fundamentet, med pålarna lika långt in från sidorna som verktyget Pålelement placerar dem. De senast angivna talen sparas.

**En påle bär upp fundamentet ovanför den.** En påle som placeras under ett pålelement, en grundplatta eller en grundsula bär upp den: dess oskadade betonghuvud går in i fundamentet enligt NP 123 9.4.4 utifrån typens **Huvud i fundament**: 5 cm för ett **Ledat** huvud (tryck, små horisontalkrafter), 15 cm för ett **Fast inspänt** (lyft, stora horisontalkrafter). Dessa är vägledande: typens eget **In i fundamentet**, eller pålens eget i Egenskaper, går före dem, och att tömma pålens fält ger tillbaka typens värde. Dess ovankant följer fundamentet när fundamentet byter nivå, och pålarna följer med sitt fundament när det flyttas, vrids eller speglas (genom att dra, via dess grepp, dess egenskaper, Flytta, Rotera eller Spegla), i samma ångrasteg: ett speglat fundament tar med sina pålar över linjen, vridna så som det är. Ett fundament som kopieras (Kopiera, Matris eller Spegla med originalet kvar) tar med kopior av sina pålar under kopian; dess spets hamnar dess längd lägre. En påle utan fundament över sig hänger från sin nivå: dess ovankant är nivån plus dess **Överkantsförskjutning**. I **Egenskaper** visar en påle sin **Ovankantshöjd** och **Spetshöjd**, sitt **Huvud i fundament** och hur långt huvudet är **ingjutet** (samt vems värde det är), minsta förankring för dess armeringsjärn i fundamentet (NP 123 9.4.4: minst 25 cm för ett ledat huvud; för ett fast inspänt genom beräkning, EN 1992-1-1 8.4.4, men minst 20 Ø; med Armeringsmodulen lägger typens **Järn** en pålkorg utifrån detta, se [Armering](rebar.md)), det fundament den bär upp, samt **Frigör från fundamentet**, som i stället får den att hänga från sin nivå. **Längd (egen)** ger en enskild påle en annan längd än typens. Dra i en påles grepp för att flytta den, i det runda greppet för att vrida den.

**Påltyper** finns under **Konstruktionstyper → Pålar**: ett runt eller rektangulärt tvärsnitt (eller ett från ett profilbibliotek), **Pållängd**, **Sort** (IFC:s PredefinedType: grävd/borrad, slagen, jetinjekterad, kohesion, friktion, spetsburen), **Utförande** (IFC:s ConstructionType: platsgjuten, samverkan, prefabricerad betong, prefabricerat stål), **Huvud i fundament** (ledat eller fast inspänt) och **In i fundamentet**, lämnat tomt för NP 123:s 5 eller 15 cm. En rund påle kan ha en **Klackfot (utvidgad fot)**, en förstorad bas vid dess spets: dess diameter, höjden på konen som vidgar ut till den samt dess fot. Med Armeringsmodulen tar typen också sina **Järn**, pålkorgen (se [Armering](rebar.md#pile-cages)). Förhandsvisningen bredvid fälten ritar en påle av typen under ett pålelement, så som ritningarna ritar den.

![Konstruktionstyper: en grävd påltyp med utvidgad fot](shots/structure-types-piles.webp)

**Jorden under en påle.** Typens **Jord** anger vad den geotekniska undersökningen ger för pålens eftergivlighet, som konstruktionsanalysen använder för dess axialfjäder (se [Analys](analysis.md)):

- **Ingen: enbart pålkroppen (E·A/L)**, standard: pålen trycks ihop som en betong- eller stålstång, där jorden antas vara styv, det styvaste den kan vara.
- **Jordstyvhet k (geoteknisk undersökning)**: jordens axiella styvhet under pålen i kN/m (mantelfriktion och spetsmotstånd tillsammans), så som undersökningen anger den. Den seriekopplas med kroppen: 1/k = 1/(E·A/L) + 1/k jord.
- **Statisk provbelastning (Q, s)**: ett provs last **Q** i kN och **Sättningen s** för pålhuvudet under den i mm (SR EN 1997-1 7.5 och 7.6.4, NP 123 kap. 7). Q/s är huvudets styvhet som den är: kroppens hoptryckning ingår redan i sättningen.

Sparas med **Spara typ** (eller **Skapa typ**). En påle kan ha sin egen under **Egenskaper → Jord**, exempelvis en provbelastning utförd på just den pålen; **Som typen** ger tillbaka typens värde. Dessa värden är dina egna, från din undersökning: Lapin ger inga egna.

- **Planer.** En påle ligger under bjälklaget: planen för dess nivå ritar den streckad, precis som den ritar grundläggningar, med konturen korsad hörn till hörn; en utvidgad fot visas som en streckad cirkel. En grundläggningsplan skär den.
- **Mängder.** *Qto_PileBaseQuantities*: längd, tvärsnittsarea, yttre yta och bruttoarea, brutto- och nettovolym (den utvidgade foten mätt som sin sanna kon).
- **IFC.** En påle exporteras som en *IfcPile* typad av sin *IfcPileType*, med sin sort och sitt utförande; ett pålelement som en *IfcFooting* PILE_CAP. Pålar från en importerad IFC-fil kommer in som nativa pålar där filen ger deras form.

![Ett pålelement på fyra pålar i 3D](shots/pile-cap-3d.webp)

## Typer och hörn

**Konstruktionstyper** anger tvärsnitten för pelare, balkar och grundläggningar: betongtvärsnitt och stålprofiler. En pelares **Tvärsnitt** är en **Rektangel**, en **Cirkel** eller en **Polygon**, en regelbunden sådan angiven med sitt **Antal sidor** och sin **Diameter** tvärs över hörnen (en åttkantig stolpe, som en importerad IFC kan ha). Klicka på en typ i listan för att ändra dess storlek eller namn, och sedan **Spara typ**: varje element av typen följer med; **Ny typ** går tillbaka till att skapa en. En typ som skapas utan namn namnges efter sin storlek i projektets enheter (**Hantera → Ritstandarder → Projekt → Enheter**): en 400 × 400-pelare blir *Pelare 400×400* i millimeter, *Pelare 40×40* i centimeter; en typ som fortfarande är namngiven efter sin storlek tar den nya storlekens namn när storleken ändras, och att ändra enheter byter inte namn på någonting.

**Material** är vad typens element är gjorda av: armerad betong för en ny typ, eller profilens eget material för en från ett profilbibliotek (stål, trä, aluminium), tills du väljer ett annat. Välj ett av projektets material, eller **Nytt material…** för att skapa ett. Deras färg, skraffering, möten, mängder och IFC-export följer detta. En sulatyps material är **Sulans material** (dess grundmur behåller sina skikt); en grundplattas är dess klackars. **Egenskaper** visar en pelares, balks eller grundläggnings material under dess typ; **Ändra i typ…** öppnar typen här.

**Duplicera** bredvid namnet kopierar typen som „Namn 2” („IPE 300 (2)” när namnet slutar på en siffra), och **↑** **↓** flyttar den upp och ner i listorna över dess typer, precis som i [Väggtyper](walls.md#wall-types).

Balkar och grundläggningar förenas av sig själva där de möts, ett hörn som en gering. En balk som ritas från pelaraxel till pelaraxel stannar vid pelarnas ytor; dess längd, volym och byglar räknar det fria spannet mellan dem. **Gera**, **Stumt** och **Byt** (gruppen **Möten**, samma som betjänar väggar) ändrar hur två balkar eller två grundläggningar möts. **Matcha egenskaper** (<kbd>MA</kbd>) kopierar ett elements typ och inställningar till andra, och **Skapa liknande** (<kbd>CS</kbd>) börjar rita ännu ett element av samma typ.

Alla andra profiler kommer från biblioteken: **Från ett profilbibliotek…** söker igenom alla (se [Profilbibliotek](profiles.md)).

## Typer från en tabell

**Importera…** under listan över pelar- och balktyper läser in en CSV-fil eller en Excel-arbetsbok, en rad per typ: dess namn, dess sort (balk, pelare eller överliggare), dess profil, eller dess höjd h och bredd b för en rektangel, dess material och littera, och för en överliggare dess upplagslängd, tillverkare, kod samt de längder den tillverkas i. Lapin gissar varje kolumn utifrån dess rubrik, på engelska, rumänska, tyska, franska eller tjeckiska (*Název*, *Výška*, *Šířka*, *Uložení*…), och läser en tillverkares export med kolumner som *height.value* och *height.unit*; dialogrutan visar vad den valde, och du kan ge ett fält en annan kolumn eller en annan enhet. En profil söks i projektet, i dina profilbibliotek och i Lapins katalog (IPE 300, HEA 240…); en rad vars profil inget bibliotek har visas som oläst. Rader som inte anger någon sort blir det du väljer (balkar, pelare eller prefabricerade överliggare). **En typ för längderna av ett tvärsnitt** gör rader med samma tvärsnitt, material och tillverkare, vars namn bara skiljer sig genom sin längd, till en enda typ med alla dess lagerlängder och koden för var och en (*KP 7 - 100*, *KP 7 - 125*… blir *KP 7* med 1000 och 1250); Lapin bockar för den när filen har sådana rader.

Förhandsvisningen listar varje typ som **Ny**, **Redan i projektet** (lämnas som den är) eller **Skiljer sig**, med vad som skiljer sig (*tvärsnitt*, *längder*, *material*…); för dessa väljer du, precis som för väggtyperna, **Uppdatera projektets** (dess element och de överliggare som använder den följer med), **Behåll båda** (*Namn (2)*) eller **Hoppa över**. Importen är ett steg att ångra. **Exportera CSV** skriver typerna i samma kolumner, så att en lista kan gå till ett kalkylark och komma tillbaka.

![Konstruktionstyper: en prefabricerad överliggartyp importerad från en tillverkares tabell, dess littera, upplag och lagerlängder](shots/structure-types-lintel.webp)

## Ytskikt på pelare

En pelartyp har **Ytskikt, utåt** i **Konstruktionstyper** (fliken **Pelare**): puts, brandskyddsskivor eller isolering runt kärnan. Varje rad är ett **material**, en **tjocklek** och de **sidor** det täcker: **+X**, **−X**, **+Y** och **−Y**, tvärsnittets egna axlar (X längs bredden, Y längs längden). Alla ikryssade betyder runt om; avmarkera en sida som står mot en vägg. **Lägg till skikt** lägger till en rad, papperskorgen tar bort en, och den första raden är den innersta.

![Konstruktionstyper: en pelartyp med putsskikt runt om och en brandskyddsskiva på ena sidan](shots/column-layers-types.webp)

- **Stålprofiler.** En stål-I- eller H-profil kläs in i låda runt sin kontur, så som brandskyddsskivor monteras.
- **Planer och sektioner.** Varje skikt ritas runt kärnan med sitt eget materials skraffering ([Materialgrafik](material-graphics.md)).
- **Synlighet / Grafik.** Skikten faller under pelarkategorins underkategorier (kärna, ytskikt, isolering…) och följer vystilarnas skiktlägen precis som en väggs skikt. Ett nytt projekts planer utelämnar ytskikten som standard, precis som de gör med väggarnas puts.
- **3D.** Skikten visas i 3D.
- **Mängder.** De mäts skikt för skikt i pelarens mängder (*Lapin_ColumnLayerQuantities*): bredd, sidoyta och volym.
- **IFC.** En pelare med skikt exporteras med ett *IfcMaterialConstituentSet*: *Core* och en beståndsdel per skikt.
- **Väggar.** En vägg som möter en pelare stannar vid dess yttersta skikt.

![En plan med två skurna pelare och deras skikt skrafferade runt kärnan](shots/column-layers-plan.webp)

## Pelarhuvuden och kapitälplattor

En pelartyp med rektangulärt, runt eller polygonalt tvärsnitt kan bära ett **Pelarhuvud (kapitäl)** och en **Kapitälplatta (drop panel)** (**Konstruktionstyper → Pelare**, **Pelarhuvud och kapitälplatta**). Ett pelarhuvud är **Koniskt (utkragat)**, där sidorna löper rakt ut från pelarens tvärsnitt till dess överkant, eller **Stegat**, ett rätblock; ange dess längd och bredd (för en rund pelare: dess diameter) och dess höjd. En kapitälplatta är en platta i pelarens topp, under bjälklaget: dess längd, bredd och tjocklek. Ett pelarhuvud är minst lika stort som pelarens tvärsnitt, och en kapitälplatta minst lika stor som pelarhuvudets ovankant. En pelare av en profil från ett bibliotek tar ingendera.

![Konstruktionstyper: en pelartyp med ett koniskt pelarhuvud och en kapitälplatta](shots/column-capital-types.webp)

Pelarens ovankant stannar där den var (under bjälklaget): kapitälplattan sitter under den, pelarhuvudet under kapitälplattan och pelarskaftet stannar under dem. Varje pelare av typen följer med.

- **Mängder.** Skaftet behåller pelarens mängder; pelarhuvudet och kapitälplattan mäts vart och ett i *Lapin_ColumnHeadQuantities* (volym och storlek).
- **IFC.** Pelaren förblir en enda *IfcColumn* vars kropp innehåller skaftet, pelarhuvudet och kapitälplattan. En importerad pelare vars kropp är ett skaft med ett stegat pelarhuvud och en kapitälplatta staplade som extruderingar kommer in som en nativ pelare med sitt huvud; en konisk sådan från ett annat program förblir en referens.

![En pelare med ett koniskt pelarhuvud och en kapitälplatta i 3D](shots/column-capital-3d.webp)

## Balktyper som överliggare

En balktyp kan vara produkten för en prefabricerad överliggare. I **Väggtyper** eller i en dörrs eller ett fönsters konfigurator listar **Överliggare → Prefabricerad**, sedan pilen, **Produkt** först **Balktyperna**: överliggaren tar typens tvärsnitt (dess bredd tvärs över väggen, dess höjd), den kortaste av dess längder som täcker öppningen och båda upplagen (en typ utan längder kapas till rätt längd), samt dess material om inte regeln anger ett. Dess upplagslängd är typens egen: upplagsfältet visar den nedtonad, och ett värde som skrivs in där är regelns eget tills du rensar det. Klickar du på den i **Konstruktionstyper** visar en balktyp sin **Littera**, sitt **Upplag** och sina **Lagerlängder** (millimeter, åtskilda av mellanslag eller |) att ändra; överliggarna följer typen. Att importera en tillverkares överliggarkatalog (knappen bredvid **Produkt**) gör varje produkt till en balktyp också, så överliggare och balktyper utgör en enda lista; produkter som importerats tidigare fungerar fortfarande.

![En väggtyps överliggare: prefabricerad, med balktypen KP 7 som produkt](shots/lintel-beam-type.webp)

Överliggarna förblir delar av sin vägg, som tidigare; i IFC är var och en en *IfcBeam* LINTEL typad av sin *IfcBeamType*, och överliggarförteckningen listar dem efter typens littera och namn, med koden för den längd var och en använder.

## Grafik för grundsula i en vy

En grundsulas skraffering kommer från dess material. För att ändra den i en enda vy (skrafferingens skala eller vinkel, ingen skraffering, en färg), eller för att rita en skrafferad fasad av den slät, markera grundsulan och välj **Grafik i denna vy…** (högerklicka i planen, sektionen eller fasaden, eller **Egenskaper → Grafik i vy**): **Snitt** ställer in vad planer och sektioner skrafferar, **Synliga ytor** vad en fasad skrafferar. Se [Grafik i denna vy](views.md#graphics-in-this-view).

## Grundsula med profil

En grundsulatyp är antingen standardtypen, en grundmur med sina skikt på en sula, eller valfri profil svept längs grundsulans axel, precis som Revits grundsulaprofiler. I **Konstruktionstyper → Grundsula**, välj **Form: Profil** och välj en profil: en från katalogen (rektangulär, avtrappad i 2 eller 3 steg, med lutande ovansida, excentrisk med grundmuren vid ena kanten, med grundmur), skapad med sina mått, eller en från projektet (**Hantera → Profiler**, där du också kan skriva in dess hörn eller läsa av en ritad kontur). Profilens insättningspunkt hamnar på grundsulans axel vid typens **Underkant**-nivå.

Profilgrundsulor löper rakt eller böjt. Två som möts i ett hörn geras, och en som slutar mot en annans sträckning fortsätter in i den och skärs av dess kropp, så att varje steg möter den andras steg. Planer, sektioner och fasader skär den svepta kroppen. Mängderna ger dess längd, tvärsnittsarea och volym, och dess upprätta sidor är de ytor som Markarbete formar. I IFC är en rak sula en IfcFooting STRIP_FOOTING vars kropp är dess profil extruderad (en IfcArbitraryClosedProfileDef), beskuren av hörnens plan; en böjd sula exporteras via sina ytor. Välj **Standard** för att gå tillbaka till grundmuren på en sula.

![Avtrappade grundsulor under ett hus, gerade i hörnen](shots/footing-profile-3d.webp)

![En grundsulatyp av en profil](shots/footing-profile-type.webp)

## Bärande eller inte

Varje vägg, golv, tak, pelare, balk och grundläggning har **Bärande** i sina **Egenskaper**: ikryssad bär den last; avmarkerad gör den det inte; oangiven avgör regeln och rutan visas nedtonad, tillsammans med varifrån dess värde kom. Regeln: en vägg är bärande om den inte är en mellanvägg (dess IFC-typ PARTITIONING), golv, tak, pelare, balkar och grundläggningar är det; beklädnader och rumsytskikt är det aldrig. Analysen behåller sin egen regel för en oangiven vägg: den tar en vägg av murverk eller betong med en kärna på 10 cm eller mer (se [Konstruktionsanalys](analysis.md)).

![Kryssrutan Bärande i Egenskaper, satt på väggen](shots/structural-usage-properties.webp)

- **Typ bärande**, under den, sätter kryssrutan på elementens typ: varje element av typen som självt inte säger något tar över det.
- I **Väggtyper**, **Bjälklagstyper** och **Konstruktionstyper** sätter **Bärande** under typens littera kryssrutan på själva typen, direkt och som ett enda ångrasteg: halvmarkerad och nedtonad medan regeln avgör, ett klick för bärande, ännu ett för icke-bärande, pilen tillbaka till regeln.
- **Bärande vägg** och **Bärande golv**, i gruppen **Väggar och bjälklag** på fliken Konstruktion, ritar Arkitekturs väggar och golv redan ikryssade; avmarkera **Bärande** i kommandoradens list för att lämna dem till regeln. Arkitekturflikens Vägg och Golv lämnar den oangiven.
- **Ändra → Bärande** och **Icke-bärande** sätter det på markeringen.
- Kryssrutan är IFC:s **Pset_…Common.LoadBearing**: ett värde som skrivits där, eller kommit från en importerad IFC-fil, räknas också (kryssrutan vinner över det, och Egenskaper säger till när de inte stämmer överens). IFC-exporten skriver kryssrutan i den gemensamma egenskapsuppsättningen; **Skriv härlett LoadBearing** i exportens alternativ skriver även regelns värde på de andra (en CDE-leverans och en IDS-kontroll gör det alltid).
- Filter, Snabbmarkering, kollisionsuppsättningar och förteckningar läser fältet **Bärande** (ja eller nej). **Synlighet / Grafik → Filter → Bärande funktion** lägger till ett filter för det som inte är bärande, ritat i halvton i vyn.
- Ett golv, ett tak, en pelare eller en balk vars kryssruta är avmarkerad (eller vars LoadBearing är falskt) utelämnas ur analysen, och dess rapport talar om det.

![Fliken Konstruktions Bärande vägg, med kryssrutan i kommandoradens list](shots/structural-usage-wall-tool.webp)

## En konstruktionsvy

En vys disciplin avgör vad den visar. En **Konstruktion**-vy visar enbart de bärande kärnorna, utan ytskikten. Du väljer disciplinen i vyns egenskaper. Se [Vyer](views.md). Med **Övriga discipliner i halvton** påslaget i dess vyinställningar ritas det som inte är bärande (en mellanvägg, en vägg vars kryssruta är avmarkerad) i halvton tillsammans med de övriga disciplinerna.

![En konstruktionsplan: mellanväggen i halvton, de bärande väggarna i full styrka](shots/structural-usage-plan.webp)

## Laster

Gruppen **Laster** innehåller vad en konstruktionsanalys behöver: lastfall, yt-, linje- och punktlaster samt kombinationerna. Se [Laster](loads.md).
