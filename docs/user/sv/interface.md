---
title: Gränssnittet och kortkommandon
order: 15
summary: Lägena Bekvämt, Kompakt och Fokus, att fälla ihop sidopanelerna och kortkommandona du kan ändra.
---

<!-- video interface -->

## Arbetsytor

En arbetsyta visar bara de flikar i menyfliksområdet som ditt arbete behöver, i den ordning arbetet använder dem. Välj den från knappen bredvid snabbåtkomstikonerna, som namnger den arbetsyta du befinner dig i, eller på startskärmen, överst i **Vy → Gränssnitt…**, eller från **Kommandon…** (Arbetsyta: …): **Alla** (varje flik i din utgåva), **Arkitektur**, **Konstruktion & armering**, **Installationer**, **Tomt & markarbete** eller **Rita 2D**. Projektet förblir ett och samma: verktygen på en dold flik finns fortfarande i Kommandon… och bland kortkommandona, och en modell skapad i en arbetsyta öppnas hel i en annan.

![Arbetsytorna i Vy → Gränssnitt…](shots/workspaces.webp)

Varianter av samma element ligger under en knapp markerad med en liten pil: **Utfackningsvägg** (även från linjer, ett utfackningssystem, ett utfackningssystem på en yta), **Anslut till tak** (och Koppla loss), **Anslut nederkant** (och Koppla loss), **Area efter kontur** (med Lägg till i area och Dra ifrån area), **Höjdpunkt** (med Höjdlinje, Fallpil för bjälklag och Bjälklagsområde), **Entrétrappa** (och Entréramp) samt förteckningarna för trappor och för solavskärmning. Klicka på knappen för att öppna listan och välja variant; knappen visar sedan den du valde senast, och varje variant finns fortfarande i **Kommandon…**, i Mina verktyg och under sina tangenter. Huvudverktygen (Vägg, Öppning, Bjälklag, Tak, Rum, Area, Trappa, Ramp) ligger kvar ett klick bort. **Vägg** och **Tak** är delade knappar: ett klick på själva knappen startar verktyget den visar (Vägg eller Tak, eller den variant du valde senast), och den lilla pilen bredvid öppnar listan över de övriga (Svängd vägg och Vägg från solider; Takkonfigurator). Pilen är en egen knapp, så tangentbordet når den med <kbd>Tab</kbd> och öppnar den med <kbd>Enter</kbd> eller <kbd>Space</kbd>.

De andra flikarna samlar sina varianter på samma sätt (en ▾ markerar en rullgardinsmeny, samma lista öppnas oavsett hur du når den). **Interiör**: **Ytskiktspensel** (en delad knapp med Pensel, Pipett och Rensa; **Dela med rektangel** och **Dela med linje** under samma knapp), **Undertak** (med Undertak i ett rum; **Ljuspanel** och **Luftdon** under samma knapp), **Golvlist i rum** (med Golvlist), **Placera** (med Stolar runt) och möbelförteckningarna under **Möbelförteckning**. **Arkitektur**: **Förena väggar** (en delad knapp, med Gera nya hörn och Fångstavstånd för förenande…), **Balkong** (med Balkong efter kontur och Loftgångskant), **Vägglist** (med List på markerade väggar) och **Väggspår** (med Spår på markerade väggar). **Konstruktion**: **Pelare** (med Pelare vid axelkors), **Grundplatta** (med Grundplattor under pelare), **Påle** (med Pålelement och Pålar under grundplattor), samt analysens tre laster (Area, Linje, Punkt) med de två importerna. **Trä**: de fem förteckningarna under **Virkesförteckning**. **Stål**: **Stång** (med Pelare och Fackverksbalk), **Gera** (med Passa in) och de två förteckningarna. **Enkel armering**: de raka, L-, U-, polylinje-, bygel- och formade järnen under en knapp, **Järn i sektion** (med Samma järn i sektion), **Fritt järn**, **Armeringsgrupp** (med Armeringsgrupp i område) och **Armeringsförteckning** (med Bockningslista och Armeringsformer). **Tomt**: terräng på kontur (med vald kontur), **Plattform** (med Hål i plattform), **Höj** (med Sänk, Plana ut, Jämna ut och Pensel), **Gångväg** (med Väg från linjer och Korridor), **Markbeläggning**, **Växt**, rännan och kantstenen med sina längs-en-linje-varianter, **Staffage** (med Rad och Yta), **Importera terräng** (DEM / GeoTIFF, höjdkarta, punktmoln, DXF-punkter), **Importera kartdata** (ortofoto, GeoJSON, CityJSON, byggnader från punktmoln), och i gruppen **Trädgård** odlingsbädden, grödraden och odlingslotten under samma knapp; formsättning och byggnadsställning på samma sätt. **Rita** och **Annotera**: **Lägg ihop former** (med Dra ifrån, Skärning och Slå samman), **Skraffering** (med Skraffering via punkter), linjeredigeringarna, punkterna på en måttkedja, dörr- och fönstertaggarna samt ritningsbladets teckenförklaring, skalstock, norrpil och revisionsmoln. **Vy**: **Rendera** (med dess inställningar, panorama och video, kön), **Sektionsbox**, **Detaljvy** (med dess cirkel och polygon), **Dölj** (med Isolera och Visa alla), våningarna i 3D och panelernas sex layouter. **Hantera**: **Profiler** (med Profilbibliotek) och **Fas för markering**. En sida som nämner ett verktyg bredvid ett annat kan därför syfta på det under dess pil; vart och ett finns fortfarande i **Kommandon…**, i Mina verktyg, under sina tangenter och i sidolisterna.

När verktygen i menyfliksområdet är bredare än fönstret rullar mushjulet över dem dem i sidled.

Flikarna stannar på en rad. När fönstret är för smalt för alla hamnar de sista under **Mer** i slutet av raden; den flik du står på och **Vy** (sektionsboxen, fönstren, Gränssnitt…) förblir alltid synliga.

Flikarna är grupperade efter det arbete de betjänar. **Interiör** innehåller ytskikt och möbler. **Tomt** innehåller terräng, landskap och markarbete (ställning och formsättning). **Konstruktion** innehåller tidplan och kalkyl (4D och 5D).

Visa, dölj eller flytta en flik under **Flikar** i samma dialog så blir valet **Min arbetsyta**, som sparas på denna dator till nästa gång; de övriga arbetsytorna finns fortfarande kvar att växla till. **Vy** stannar alltid kvar, eftersom Gränssnitt… finns där.

## Tre lägen

**Vy → Gränssnitt…** (<kbd>Ctrl</kbd> <kbd>.</kbd>) väljer hur mycket som står runt vyn. Välj ett av de tre lägena överst i dialogen; ändringen syns direkt. Lapin startar i **Bekvämt**; det fjärde läget, **Flow** ([nedan](#flow-and-its-extras)), är ett klick bort. Snabbverktygens list vid vänstra kanten och de allmänna verktygens list vid högra kanten visas i varje läge; du kan fälla ihop eller dölja dem själv.

![Dialogen Gränssnitt: de tre lägena, och varje del för sig](shots/interface-dialog.webp)

- **Bekvämt** är fönstret så som de övriga sidorna visar det: menyfliksområdet med stora verktyg och deras namn, en kommandorad under varje ritning samt HUD:en, tipset, längd- och vinkelfälten, nyckelplanen och snabbverktygen över vyn.
- **Kompakt** ger vyn större delen av fönstret:

![Kompakt: mer plats för ritningen](shots/interface-compact.webp)

1. **Menyfliksområdet** är en enda remsa av ikoner. Tunna linjer skiljer grupperna åt. Håll pekaren över ett verktyg för att se dess namn, dess tangenter och dess grupp.
2. **Projektutforskaren** fälls ihop till en list. Dess ikoner öppnar projektet, nivåerna eller IFC-trädet över vyn för en stund.
3. **Snabbverktygen** står i en list vid fönstrets vänstra kant, och **de allmänna verktygen** (Flytta, Kopiera, Rotera, Mönster…) i en vid dess högra kant (se nedan).
4. **Nyckelplanen** är en knapp. Klicka på den för att öppna kartan, och på dess × för att fälla ihop den igen.
5. **En enda statusrad** håller verktygets namn och vad det ber om, det du skriver, längd- och vinkelfälten medan du ritar, SNAP, ORTHO och POLAR, nivån och vyn, och sedan projektet.

- **Fokus** behåller bara flikarna och en tunn kommandorad. Klicka på en flik så faller dess verktyg ner över vyn; remsan fälls ihop igen när du valt ett verktyg, eller med <kbd>Esc</kbd> eller ett klick någon annanstans. Panelerna döljs. När något är markerat visar ett litet kort vad det är och dess första egenskaper; **Alla egenskaper…** öppnar egenskapspanelen över vyn. <kbd>Tab</kbd> tar tillbaka båda panelerna, och döljer dem igen.

![Fokus: markeringen i ett kort](shots/interface-focus.webp)

Menyfliksområdets stora verktyg visar sina tangentbordsbokstäver medan du håller ner <kbd>Alt</kbd> ensamt, precis som Offices tangenttips gör; deras verktygstips har dem alltid. **Vy → Gränssnitt → Tangenter på verktyg** kan visa dem **Alltid** i stället för **Medan Alt hålls**, som är standard, eller **Växla med Alt**: ett kort tryck på <kbd>Alt</kbd> visar bokstäverna och nästa tryck döljer dem (varje annan tangent, <kbd>Esc</kbd>, ett klick eller att lämna fönstret döljer dem också), och webbläsarens egen menyrad tar inte fokus. I Bekvämt visar en remsa som är bredare än fönstret sina små verktyg enbart som ikoner, med deras namn i verktygstipsen, tills fönstret blir tillräckligt brett igen. Panelen **Grupp**, på de flikar som har den, innehåller **Skapa grupp**, **Skapa komponent**, **Skapa lägenhetstyp**, **Lägg till i detaljuppsättning**, **Upplös grupp**, **Redigera grupp** och **Ta bort från grupp**.

**Verktygstips med en förklarande rad.** Vila pekaren på en verktygsknapp (i menyfliksområdet, Mina verktyg, menyfliksområdet på en sida eller någon av verktygslistarna) så visar ett litet kort efter en kort paus dess namn, dess tangenter och en rad som säger vad det är till för. Ett verktyg utan förklaring visar bara sitt namn och sina tangenter. I **Bekvämt** visar fliken **Rita** sina verktyg som knappar med namn igen (det första i varje grupp stort, resten små); **Kompakt** behåller Rita som en låg remsa av ikoner.

I varje läge behåller översta raden **Ångra** och **Gör om** längst till höger: med sina namn i Bekvämt, som två pilar i Kompakt och Fokus (<kbd>Ctrl</kbd> <kbd>Z</kbd> och <kbd>Ctrl</kbd> <kbd>Y</kbd>; deras verktygstips säger vad de ångrar).

**Ångrahistoriken.** Den lilla pilen bredvid **Ångra** listar de steg du kan ångra vid namn, det senaste först (*Byt namn*, *Vägg*, *Flytta*…); pilen bredvid **Gör om** listar de du kan göra om. Peka på ett steg så markeras det tillsammans med varje steg ovanför det, och längst ner i listan står hur många ett klick tar; klicka på det så ångras (eller görs om) alla på en gång, som om du hade tryckt Ångra så många gånger. Listan visar de senaste 50 stegen och talar om hur många äldre det finns. **Redigera → Ångrahistorik…** och **Gör om-historik…** öppnar samma listor. I en delad session listar och ångrar varje person bara sina egna steg. Medan ett redigeringsläge med eget ångra är öppet (en skiss, skalets ritning) är pilarna dolda: Ångra tar då det lägets steg.

Hur många steg som sparas ställs in i **Inställningar → Allmänt → Ångra → Sparade ångra-steg**: **Alla (ingen gräns)** som standard, som tidigare, eller 20 till 1000. Utöver gränsen släpps de äldsta stegen och minnet de håller frigörs; själva ändringarna stannar kvar i modellen. En delad session sparar varje steg oavsett gräns.

Under lägena kan varje del ställas in för sig: menyfliksområdet, snabbverktygen (eller inga: siffertangenterna fungerar ändå), de allmänna verktygens list, kommandoraden, HUD:en, verktygets fråga och fält, nyckelplanen, panelerna och höjden på egenskapsraderna. Att ändra en del gör valet till **Anpassat**.

När menyfliksområdet är satt till **Öppnas från sin flik** håller nålen bredvid flikarna (eller **Fastnålad öppen** under **Menyfliksområde när det öppnas** i samma dialog) remsan öppen under flikarna; utan nål öppnas remsan över vyn från en flik och fälls ihop efter ett verktyg, på <kbd>Esc</kbd> eller vid ett klick utanför. **Menyfliksområde när det öppnas** väljer också om det öppnas som **Endast ikoner** eller **Stora med namn**. Dessa två hålls åtskilda från lägena, så att ändra läge gör dem inte ogjorda.

Under delarna, **Flikar**: bocka ur de flikar i menyfliksområdet som du klarar dig utan (en arkitekt kan dölja Konstruktion, Enkel armering och Installationer, en konstruktör Arkitektur och Tomt). Vy stannar alltid kvar, eftersom Gränssnitt… finns där. Verktygen på en dold flik finns fortfarande i Kommandon… och bland kortkommandona.

**Dialoger.** **Använd den nya dialogramen** (i samma dialog) visar dörr- och fönsterkonfiguratorn i en ram med tre zoner i stället för ett enda långt formulär, och övriga dialoger följer en efter en (vägg-, bjälklags-, trapp-, konstruktions- och möbeltyperna finns där nu). Till vänster väljer en smal remsa av ikoner vad listan bredvid visar (projektets typer eller stilarna); listan döljs med knappen längst ner på remsan, medan remsan stannar kvar. I mitten ligger inställningarna i flikar (**Geometri**, **Utseende**, **Fasaddetaljer**, **2D**, **Data**), och i varje flik i grupper efter del (karm, båge, fyllningar, glas, fönsterbänkar…) som öppnas och stängs; en stängd grupp säger på en rad vad som finns inuti, såsom `70 × 60 · PVC`. En grupp vars värden inte längre stämmer med typens stil bär en prick och en knapp som tar tillbaka stilens värden. Till höger är förhandsvisningen motorns egen ritning, i flikar (fasad, plan, sektion, 3D); ett klick på en ruta eller på karmen i fasaden tar fram den delens inställningar. Dialogen kan ändras i storlek i hörnet och rullas upp till sin titelrad med knappen bredvid krysset, och den kommer ihåg sin flik och vilka grupper som var stängda. Alternativet är av tills du bockar i det, och den gamla dialogen förblir som den var.

Lapin sparar ditt val på denna dator, åt dig. Skrivbordsappen och webbläsaren sparar sina var för sig.

## Flow och dess tillägg

Lapin startar i **Bekvämt**, det fullständiga gränssnittet, med **Flow-tilläggen** nedan påslagna. **Flow** är det lättare alternativet: vyn först, menyfliksområdet som fälls ner från sina flikar och båda sidopanelerna ihopfällda till lister, medan snabbverktygens list (vänster) och de allmänna verktygens list (höger) stannar kvar, som i varje läge. Välj det på startskärmen, under **Arbetsyta**, eller i **Vy → Gränssnitt…**. Att bocka ur **Flow** på startskärmen stänger av tilläggen och tar tillbaka Bekvämt. Den flytande raden med snabbverktyg längst ner i vyn finns fortfarande som ett val under **Snabbverktyg** i samma dialog, men inget läge använder den. En kopia av Lapin som hade Flow valt behåller Flow, med snabbverktygens list dockad; en som aldrig valt något läge startar i Bekvämt.

Flow är också det fjärde läget i **Vy → Gränssnitt…**: att välja det slår på tilläggen också, och att välja ett annat läge efteråt lämnar dem som de är. Varje tillägg kan slås på eller av för sig i **Arkiv → Inställningar… → Allmänt → Flow-tillägg** (**Slå på alla** och **Stäng av alla** finns där också). Lapin sparar ditt val.

- **ViewCube i 3D-vyn**: en liten kub längst upp till höger i 3D-vyn; klicka på en sida för Över, Under, de fyra sidorna, **ISO**, samt **PERSP**/**ORTHO** för att växla projektion. Den står till vänster om nyckelplanen, eller om dess knapp, så att båda förblir inom räckhåll.
- **Samma reglage i varje vy** (forumtråd 551): **Passa in** och en **Zoom**-meny längst ner till höger i en plan, en sektion, en fasad och 3D-vyn; i 3D en meny **Visning** överst, bredvid läges- och nivårutan. Se *3D-vyn* i Vyer.
- **Markeringsverktygslist över vyn**: med något markerat och inget verktyg igång, en rad längst ner till höger, ovanför Zoom och Passa in, med Flytta, Kopiera, Rotera, Välj & skapa liknande, Isolera, Dölj och Ta bort. Dess verktygstips visar dina egna tangenter (Kortkommandon…). Ta bort gör det som tangenten <kbd>Delete</kbd> gör.
- **Modellhälsa i statusraden**: ett piller som räknar mycket korta väggar, väggar som ligger ovanpå varandra (varje par en gång, uträknat av motorn: [Väggar ovanpå varandra](walls.md#drawing-walls)), pelare på samma punkt och element utan nivå; klicka på den för listan, så markerar hårkorset bredvid en post den och zoomar till den.
- **Ett kortkommandotips efter att samma verktyg i menyfliksområdet klickats tre gånger**: en gång per verktyg, en notis med dess tangenter.
- **Knapparna Gå och Plan + 3D före vyflikarna**: Gå startar vandring i 3D (i den aktiva nivåns första rum, annars dit 3D-vyn tittar); Plan + 3D delar vyn i planen och 3D-vyn, och ett andra klick stänger den delningen. En delning du gjort själv lämnas ifred.
- **Tangenter visade som tangentkapslar i verktygstipset**: Shift, Space, Enter, Esc… ritade som tangenter, tända medan de hålls ner.
- **Volymförhandsvisning vid placering i 3D**: väggar och bjälklag som ritas i 3D visar sin höjd som en genomskinlig volym före klicket.
- **Håll X i 3D för att se igenom med röntgen**: håll ner <kbd>X</kbd> en stund så slår 3D-vyn om till röntgenläge tills du släpper; ett snabbt tryck på X går fortfarande till kommandoraden (EXPLODE), och den nedhållna tangenten skriver inget mer.
- **Dra i ett fälts enhet för att ändra dess värde**: dra åt vänster eller höger på enheten efter ett längd- eller sifferfält (eller <kbd>Alt</kbd>-dra i fältet); <kbd>Shift</kbd> ger finare steg, <kbd>Ctrl</kbd> grövre, och värdet sparas en gång, som ett ångra-steg, när du släpper. Ett fält med heltal förblir heltal.
- **Rollkort på startskärmen**: Arkitekt, Konstruktör, Vägar & tomt, VVS/El-ingenjör, Rita 2D eller Alla discipliner, läget, musstilen och **Guidad sandlåda** (en liten påbörjad modell med **Hjälp → Interaktiva uppdrag…** för den rollen, ett ångra-steg).

Två till står för sig själva, av tills de väljs där: **Snabbverktyg valda för arbetsytan** (varje arbetsytas 1–9 verktyg utvalda för den disciplinen; på när du väljer ett rollkort; de platser du själv fyllt i stannar kvar), samt **Taktila återkopplingsljud (snäpp, placera, ångra)**; medan de är på tystar en högtalare i statusraden dem.

Oavsett läge innehåller Kommandon… (<kbd>Ctrl</kbd> <kbd>K</kbd>) **Radiell meny** (<kbd>Alt</kbd> <kbd>Q</kbd>: de vanliga verktygen, eller markeringens åtgärder, i en ring vid pekaren), **Välj & skapa liknande** (<kbd>Alt</kbd> <kbd>I</kbd>: det markerade elementets verktyg med dess typ), **Bygguppspelning (time-lapse)** samt kamerabokmärkena: <kbd>Alt</kbd> <kbd>Shift</kbd> <kbd>1</kbd>–<kbd>4</kbd> sparar 3D-vyn i ett bokmärke, <kbd>Alt</kbd> <kbd>1</kbd>–<kbd>4</kbd> går tillbaka till den. Alla kan bindas om till andra tangenter i Kortkommandon….

## Infofältslayouten (valfri)

**Vy → Gränssnitt… → Layout** erbjuder en andra utformning vid sidan av Lapins egen: **Infofältslayout**. Den är av om du inte slår på den, sparas åt dig på denna dator (skrivbordsappen och webbläsaren var för sig), och den ändrar aldrig ett projekt. Menyfliksområdet, kommandoraden, panelerna och listerna stannar där de är; layouten lägger bara till delar. **Lapin (som det är)** stänger av den igen.

![Layout-raden i Vy → Gränssnitt…](shots/info-bar-choice.webp)

Dess första del är **Infofältet**, en remsa under menyfliksområdet som visar inställningarna för det du håller på med, samlat på ett ställe:

- **Ett verktyg**, såsom Vägg: dess namn, dess **typ** (samma lista som Verktygsegenskaper, med **Redigera typer…**), vad typen består av (dess skikt och tjocklek) samt verktygets egen list: ritmetoden (linje, bågar, rektangel…), linjen den ritas längs, dess ovankant och resten som kommandoradens list erbjuder. En ändring i fältet är verktygets ändring, så kommandoraden, Verktygsegenskaper och ritmetodspaletten visar den direkt.
- **Ett kommando** skrivet på kommandoraden (LINE, MOVE…): dess namn och dess alternativ.
- **En markering**: dess klass, hur många som är markerade, dess namn och dess huvudfält (de som markeringskortet visar i Fokusläget, och några till ur samma lista), redigerade som i Egenskaper: en ändring går till varje markerat element av det slaget, i ett ångra-steg.

Längst till höger upprepar fältet vad kommandoraden frågar efter just nu. Kommandoraden förblir platsen där ett kommandos följdalternativ skrivs in: varje alternativ fältet visar kan också väljas där, med sin bokstav eller ett värde, som tidigare. Pilen i fältets vänstra ände fäller ihop det till en rad (verktygets eller markeringens namn och frågan); Lapin kommer ihåg det.

![Infofältet medan verktyget Vägg är aktivt](shots/info-bar-tool.webp)

Layoutens övriga delar är **Verktygskolumnen**, **Projektkartan** och **Klassiska menyer**, var och en en separat kryssruta i samma rad.

## Textstorlek i gränssnittet

Om menyfliksområdet, panelerna och listerna är för små att läsa har **Vy → Gränssnitt…** inställningen **Textstorlek i gränssnitt**, ett reglage från 90 % till 150 % i steg om 5 (100 %, standard, är gränssnittet som det alltid varit). Den skalar menyfliksområdet, projektutforskaren och Egenskaper, verktygslistarna och verktygskolumnen, dialogerna och statusraden på en gång; själva ritningen (planen, 3D-vyn, ritningsbladen) skalas inte, och panelerna växer med sin text. Tangentbordet gör det också: <kbd>Ctrl</kbd> <kbd>=</kbd> gör texten större, <kbd>Ctrl</kbd> <kbd>-</kbd> mindre och <kbd>Ctrl</kbd> <kbd>0</kbd> går tillbaka till 100 %, och statusraden säger den nya storleken. Lapin sparar den på denna dator, densamma för varje projekt.

## Ritmetodspaletten

Medan ett ritverktyg som har flera sätt att rita är aktivt flyter dess metoder över vyn som ikoner, precis som Archicads husdjurspalett (pet palette) gör: en vägg, en balk, en grundsula eller en rumsavgränsningslinje erbjuder **Linje**, **Båge (3 punkter)**, **Båge / Cirkel (Centrum)**, **Båge (Tangent)** och **Båge (2 tangenter + pkt)**; ett bjälklag, ett undertak, en bjälklagsöppning, ett rum efter kontur, en terräng, en markbeläggning eller en balkong erbjuder **Polygon** (med **Bågar**, <kbd>Space</kbd>), **Rektangel**, **Roterad rektangel** (tre klick: starten, en punkt som ger riktningen och första sidan, sedan bredden), **Cirkel**, **Ellips** där verktyget har det, **Inuti väggar**, **Från ritad form** och **Från rum**; **Rektangel** (RECTANGLE) erbjuder **Rektangel** och **Roterad rektangel**; **Polylinje** (PLINE) erbjuder **Linje** och **Båge**, och i bågläge bågens **Vinkel**, **Riktning**, **Andra punkt**, **Radie** och **Centrum**. Ett klick på en ikon väljer metoden, exakt som listan eller knapparna i kommandoradens list gör (de är samma val: ändra i ena så följer det andra med); håll pekaren över en ikon för vad den ber om och dess tangent. Ett verktyg med bara ett sätt att rita visar ingen palett.

**Parallell och Vinkelrät.** Ett verktyg eller kommando som ritar raka segment i en plan (en vägg, en balk, en grundsula, en rumsavgränsningslinje, ett bjälklags eller rums kontur, en polylinje, **LINE**, **PLINE**) har också två knappar i paletten, **Parallell** (<kbd>Alt</kbd> <kbd>P</kbd>) och **Vinkelrät** (<kbd>Alt</kbd> <kbd>Shift</kbd> <kbd>P</kbd>), precis som Archicads husdjurspalett har. Klicka på en av dem och klicka sedan på en rak kant i planen: en väggs sida eller axel, en ritad linje, en polylinjes sida, ett bjälklags eller rums kant eller en sida av det du håller på att rita. Kanten ritas streckad i magenta med ∥ eller ⊥, och segmentet som ritas hålls parallellt med eller vinkelrätt mot den från sin sista punkt; klicka på dess slutpunkt, eller skriv dess längd. Låsningen gäller bara det segmentet: när dess ände placerats släpper den, så att varje segment kan ta sin egen referens, och övriga metoder (en båge efter det, tangent) fortsätter som tidigare. Den kan väljas före första punkten också; då håller den från den punkten. Knappen igen, eller <kbd>Esc</kbd>, släpper den. Klickad där ingen rak kant finns väntar den på en.

![En vägg hållen vinkelrätt mot en sned vägg vald med Vinkelrät](shots/ref-perpendicular.webp)

![Väggverktygets metodpalett över planen medan en vägg ritas](shots/method-palette.webp)

- Dra den i dess grepp (prickarna till vänster) så stannar den där, för varje verktyg, på denna dator.
- Pekarknappen bredvid ikonerna får den att **följa markören**: den står då bredvid den senaste punkt du klickade, så att metoderna alltid bara är en kort rörelse bort; klicka på den igen för att hålla den på ett ställe.
- Dubbelpilen fäller ihop den till en enda ikon, den aktiva metoden; klicka på den ikonen för att se alla igen.
- Krysset döljer den. **Vy → Ritmetodspalett** visar den igen (och döljer den), och **Inställningar → Rita → Ritmetodspalett** har samma växel samt valet mellan fast läge och att följa markören.

![Ihopfälld till den aktiva metoden](shots/method-palette-folded.webp)

## Snabbverktyg

Snabbverktygen är en list av fack längst ut vid fönstrets vänstra kant, till vänster om projektutforskaren (Vy → Gränssnitt… kan i stället låta de första nio flyta längst ner i vyn, eller stänga av dem). Tangenterna <kbd>1</kbd>–<kbd>9</kbd> startar de första nio; listen är inte begränsad till nio: den listar så många fack som du fyller, så många som ryms i fönstrets höjd, och en **⋯**-knapp längst ner öppnar resten som en meny. Verktygen efter det nionde har ingen siffertangent. Ytterligare fyra står efter det nionde, för varje arbetsyta: **Skript** (Python-redigeraren), **Grafer**, **Text** (annoteringstexten) och **Tabell** (en tabell i vyn, som den på fliken Rita), när din utgåva har dem; de har ingen siffertangent, och deras verktygstips anger deras namn och tangenter (<kbd>TX</kbd>, <kbd>TT</kbd>). En list du själv ställt in behåller sina verktyg som de är; **Återställ snabbverktyg** tar tillbaka dessa. Varje arbetsyta har sina egna: de börjar så som din utgåva ger dem, och du väljer dem själv:

- dra ett verktyg från menyfliksområdet till ett fack. Ett verktyg står bara i ett fack, så det lämnar det fack det stod i;
- dra ett fack till ett annat för att byta plats på dem;
- högerklicka på ett fack: **Välj ett verktyg…**, **Töm detta fack** eller **Återställ snabbverktyg**;
- **Verktyg → Snabbverktyg…** ställer in facken från listor (**Lägg till ett fack** ger ett till, upp till 40), och **Återställ till utgåvans** tar tillbaka din utgåvas egna.
- ett verktyg som placerar element av en typ (en vägg, en dörr, ett bjälklag, en trappa…) kan hålla en av projektets typer: välj den i fackets högerklicksmeny, eller bredvid verktyget i **Verktyg → Snabbverktyg…**. Facket visar då typens namn, och ett tryck på det startar verktyget med den typen, så att ett fack kan hålla tegelväggarna och ett annat mellanväggarna. Typen sparas efter sitt namn: facket fungerar i varje projekt som har en typ med det namnet, och i ett utan den tar verktyget sin aktuella typ.

Flytande längst ner visar vart och ett av de nio facken sitt verktygs namn; på listen står verktygets namn och tangenter i dess verktygstips. Ett tomt fack efter det sista väntar på ett verktyg. Lapin sparar dina snabbverktyg på denna dator, åt dig.

Pilen längst ner på listen döljer snabbverktygen; ett tunt handtag stannar vid fönstrets kant och tar tillbaka dem. De döljs separat i modellens vyer (planer, 3D, sektioner) och i ritningsblad och förteckningar, så att du kan hålla dem borta från dokumenten och framme på ritningarna.

![Snabbverktygen: en väggtyp i fack 3, trappan i fack 7, fack 2 tomt](shots/quick-tools.webp)

![Verktyg → Snabbverktyg…](shots/quick-tools-dialog.webp)

## Allmänna verktyg

De allmänna verktygen är en andra list, längst ut vid fönstrets högra kant, till höger om egenskapspanelen. Den innehåller hela gruppen **Ändra**, som menyfliksområdet enbart visar på fliken **Arkitektur**. De mest använda är enskilda knappar: **Flytta**, **Kopiera**, **Rotera**, **Spegla**, **Skala**, **Linjera**, **Trimma/Förläng element** och **Ta bort**. Resten sitter i grupper som fälls ut på plats: **Transformera** (Sträck, Mönster, Förskjut element), **Redigera** (Linjera och fördela, Dela element, Matcha egenskaper), **Element** (Lås fast, Lås upp, Bärande, Ej bärande, Skapa liknande, Flytta till våning, Kopiera till våningar, Konvertera till inbyggt) samt **Solidoperationer** när utgåvan har Studio. En grupp är en knapp med egen ikon och en liten pil; klicka på den så listas dess verktyg rakt under den, vart och ett som en egen knapp, och de stannar där tills du klickar på gruppen igen, så att du kan lämna flera öppna och se verktygen. **Transformera** och **Redigera** börjar öppna, de övriga hopfällda; det du lämnar öppet koms ihåg. Högerklicka på en grupps knapp för **Fäll ut alla** och **Fäll ihop alla**. Om de öppna grupperna inte ryms på höjden hamnar resten under **⋯**-knappen (en grupp som inte ryms hel visas hopfälld, med sina verktyg i den knappens lista). Att dra i en grupps knapp flyttar hela gruppen; dess verktyg dras inte ut ett och ett. Listen beter sig som snabbverktygens list: riktiga knappar med verktygets namn och tangenter i verktygstipset, så många som ryms på höjden med en **⋯**-knapp för resten. Listan är densamma i varje arbetsyta. Ställ in den i andra halvan av **Verktyg → Snabbverktyg…** (**Allmänna verktyg**), genom att dra ett verktyg från menyfliksområdet till ett fack, genom att dra ett fack till ett annat för att byta plats på dem, eller från ett facks högerklicksmeny (**Dölj denna list** finns också där). Vilket verktyg som helst, inklusive en grupp, kan stå i vilket fack som helst, så du kan ta ut ett verktyg ur en rullgardinslista genom att lägga det i ett eget fack. En lista du själv ställt in förblir din; **Återställ allmänna verktyg** tar tillbaka standarden, även för att få den nya standarden om du ställde in listan innan hela Ändra-gruppen flyttades hit.

**Vy → Gränssnitt… → Allmänna verktyg** visar eller döljer listen. Den är på i varje förinställning. Om du döljer den finns Ändra-verktygen kvar i **Kommandon…**, på kommandoraden, under sina tangenter och på fliken Arkitektur.

**Fälla ihop, dölja och vika ihop är tre olika saker.** Pilen längst ner på **endera** listen **fäller ihop** den till en fullhöjdsremsa vid fönstrets kant, vilket ger vyn dess bredd tillbaka; klicka var som helst på remsan (den har en vinkelhake, tänds under pekaren och säger vad den gör) för att fälla ut den igen, och Lapin kommer ihåg det till nästa session. Vänstra listen fälls ihop separat för modellens vyer och för ritningsblad och förteckningar; högra listen har ett enda tillstånd. **Att dölja** en list är inställningen i **Vy → Gränssnitt…**, som stänger av den helt och hållet (en hopfälld list är fortfarande på, bara smal). **Att vika ihop** är vad en grupps knapp gör inuti listen, och vad projektutforskarens och Egenskapers egna knappar gör med sina paneler.

## Dölja knappar i menyfliksområdet

Varje flik i menyfliksområdet slutar med knappen **⚙**. Den öppnar **Verktyg i menyfliksområdet**, listan över flikens verktyg, grupperade som menyfliksområdet grupperar dem, vart och ett med en kryssruta: ibockad visas, urbockad döljs. En rullgardins- eller delad knapp (Vägg ▾, Tak ▾) kan döljas hel eller en variant i taget (öppna den med pilen bredvid dess namn); dölj alla dess varianter så försvinner den hel. En grupp utan något verktyg kvar försvinner. Sökrutan överst hittar ett verktyg efter namn, och menyn **Flik** går till en annan fliks lista. En liten prick på ⚙ talar om att något är dolt på den fliken.

- Ett verktyg döljs **efter sitt namn, på varje flik** som har det: att dölja Flytta i Ändra-gruppen döljer det överallt där menyfliksområdet visar det; listerna följer inte efter.
- Att dölja är **enbart visuellt**. Ett dolt verktyg stannar kvar i **Kommandon…** (Ctrl K), på kommandoraden med sina alias, under sitt kortkommando, i **Mina verktyg** och på sidolisterna. De två listerna har sina egna listor, och ett verktyg kan stå på en list och vara dolt i menyfliksområdet, eller tvärtom.
- Listan är **en för hela applikationen**: densamma i varje arbetsyta och projekt, bevarad mellan sessioner (i skrivbordsappen och i webbläsaren). Gränssnittslägena (Bekvämt, Kompakt, Fokus, Flow) ändrar den aldrig. Ett verktyg som en uppdatering lägger till visas som standard.
- **Återställ denna flik** visar flikens verktyg igen; **Återställ alla flikar** visar alla verktyg. Själva ⚙ kan inte döljas.

## Mina verktyg

<!-- video my-tools -->

**Mina verktyg** är en egen flik i menyfliksområdet, den första i flikraden: du lägger i den bara de verktyg du använder, hämtade från valfri flik, i grupper du namnger.

- **Lägga in verktyg.** Högerklicka på valfritt verktyg i menyfliksområdet → **Lägg till i Mina verktyg**, **Lägg till i Mina verktyg i…** en grupp, eller **Lägg till i en ny grupp i Mina verktyg**. Eller dra ett verktyg från en annan flik till fliken **Mina verktyg**: håll det över den ett ögonblick så öppnas fliken, och släpp verktyget där en linje visar att det landar.
- **Ordna dem direkt i menyfliksområdet.** Dra ett verktyg före eller efter ett annat, i sin grupp eller till en annan grupp; dra en grupp i dess namn för att flytta den bland grupperna. En linje visar var den landar, de andra glider åt sidan, och att släppa någon annanstans ändrar ingenting. Dubbelklicka på en grupps namn för att byta namn på den. Högerklicka på ett verktyg för **Gör liten** eller **Gör stor**, **Flytta tidigare**, **Flytta senare** och **Ta bort från Mina verktyg**; högerklicka på en grupps namn för **Byt namn på grupp**, **Ta bort grupp**, **Ny grupp** och **Ångra senaste ändring**. Med tangenter flyttar <kbd>Alt</kbd> <kbd>←</kbd> eller <kbd>→</kbd> det fokuserade verktyget och <kbd>Delete</kbd> tar bort det.
- **Anpassa Mina verktyg…** (kugghjulet i slutet av fliken, Vy → Gränssnitt eller Kommandon…) visar applikationens alla verktyg till vänster, sökbara och grupperade efter flik, och din flik till höger. Dra över verktyg, eller tryck på **+** (eller <kbd>Enter</kbd>) för att lägga till ett; dra inom högersidan för att ändra ordning; dra tillbaka ett verktyg till vänster för att ta ut det. Varje rad har också knappar för att flytta den upp eller ner, visa den som ett stort eller litet verktyg, en lista för att flytta den till en annan grupp samt **×** för att ta bort den. Med tangenter flyttar <kbd>Alt</kbd> <kbd>↑</kbd> <kbd>↓</kbd> det fokuserade verktyget (även över ändarna av dess grupp), <kbd>Alt</kbd> <kbd>←</kbd> <kbd>→</kbd> flyttar det till gruppen före eller efter, <kbd>Delete</kbd> tar bort det och <kbd>Ctrl</kbd> <kbd>Z</kbd> ångrar senaste ändring. **Ångra** och **Återställ** finns längst ner, så att ett felaktigt släpp inte förlorar någonting.
- **Exportera…** och **Importera…** sparar fliken som en liten fil som du kan ta med till en annan dator eller ge till en kollega.

Lapin sparar Mina verktyg på denna dator, åt dig (skrivbordsappen och webbläsaren var för sig). Ett verktyg som din utgåva saknar är dolt, inte förlorat: det kommer tillbaka med sin modul.

**Fler än en egen flik.** **Ny anpassad flik…** (i dialogen Mina verktyg, i menyn för ett verktyg eller flikens remsa, eller i en fliks högerklicksmeny) skapar ännu en flik, namngiven som du vill: *Interiörer*, *Tomt*… De nya flikarna står efter arbetsytans flikar, var och en med sina egna grupper och verktyg; högerklicka på en, eller dubbelklicka på dess namn, för att byta namn på den på plats; dess meny flyttar den också åt vänster eller höger och tar bort den (efter att ha frågat: **Ångra** i Mina verktyg tar tillbaka den). **Mina verktyg**, den första, kan döpas om men inte tas bort. Ett verktygs högerklicksmeny erbjuder **Lägg till i en anpassad flik…**. En flik skapad i en äldre version förblir den första. Mushjulet rullar dessa flikar i sidled när de är bredare än fönstret, precis som de andra flikarna.

![Mina verktyg](shots/my-tools-empty.webp)

![Mina verktyg](shots/my-tools-menu.webp)

![Mina verktyg: två grupper, Väggar och Öppningar](shots/my-tools-tab.webp)

![Vy → Gränssnitt → Anpassa Mina verktyg…](shots/my-tools-dialog.webp)

**Arkitektur → Öppning** är varje öppning: dess första val är vad som ska sättas in, efter värdelement (en dörr, ett fönster, ett burspråk eller en formad öppning i en vägg; en bjälklagsöppning; ett takfönster eller en takkupa), och de gamla verktygen (Dörr, Fönster, Burspråk, Väggöppning, Bjälklagsöppning, Takfönster, Takkupa) startar det inställt på sitt slag, med sina bokstäver. **Förena väggar** (<kbd>JW</kbd>) förenar två väggar; Ritas **Förena**, **Trimma** och **Förläng** verkar på ritade linjer, och gruppen Linjearbetes **Förena linjearbete**, **Trimma linjearbete** och **Förläng linjearbete** på de linjer en vy ritar av modellen.

**Hantera → Alla typer** listar typdialogerna från varje flik (Väggtyper, Bjälklagstyper, Dörrar & fönster, Konstruktionstyper, Möbeltyper…) på ett ställe; varje flik behåller sin egen Typer-grupp.

### Enter och Esc

En enda regel i varje vy, för varje verktyg och kommando:

- <kbd>Enter</kbd> **avslutar**: det sluter en kontur (ett bjälklag, ett rum, en bjälklagsöppning: tre punkter eller fler), avslutar en polylinje eller en sträcka, avslutar en kedja (väggar, balkar: de ritade delarna stannar kvar), avslutar ett verktyg som väljer ett element och sedan en punkt vid valet, och avslutar ett ritkommando. Ett högerklick medan du ritar gör detsamma; när ingenting placerats ännu öppnar det vyns meny.
- <kbd>Esc</kbd> **avbryter det pågående steget**: punkterna för det som inte skapats ännu försvinner, det som en kedja eller ett kommando redan skapat stannar kvar. När ingenting pågår lämnar <kbd>Esc</kbd> verktyget; utan något verktyg igång släpper det markeringen.

## Placeringskatalogen

**Hantera → Placera från katalog…** är ett enda fönster för allt som kan sättas in i en vy, från varje modul i utgåvan: projektets **Typer** (som Biblioteket nedan), **Symboler** (Lapins, projektets med de block en DXF-fil tog med, denna dators), **Komponenter** och lägenhetstyper, **Delar** (Studios delar, tidigare familjer), **Möbler** (projektets typer, Mina möbler, Lapins sorter) och **Installationsutrustning**. En enda sökning överst söker genom alla (varje ord du skriver måste finnas i namnet, gruppen eller beskrivningen); brickorna under den visar en källa i taget. Ett kort startar placeringen av det, med sitt verktyg. **Symboler…** (Hantera och Annotera), **Komponenter** (Hantera), **Delar…** (Studio) och **Mina möbler…** (Interiör) öppnar katalogen på sin källa; dess knapp längst upp till höger (**Symboler…**, **Komponenter…**, **Delar…**, **Mina möbler…**) öppnar dialogen som skapar och redigerar dem.

![Placeringskatalogen: en sökning över symbolerna, möblerna och installationsutrustningen](shots/place-catalogue.webp)

## Biblioteket

Projektutforskarens flik **Bibliotek** (tidigare kallad Katalog) visar projektets typer för varje verktyg som placerar typade element: väggar, dörrar, fönster, bjälklag, utfackningsväggar, trappor, ramper, undertak och golvlister. Varje typ ritas i litet format (en väggs skikt som dess plansnitt, ett bjälklags som dess sektion, en dörrs eller ett fönsters fasad, en golvlists profil), med vad den är med några få ord.

- klicka på ett kort för att placera element av den typen: verktyget startar med den;
- dra ett kort till ett snabbfack för att behålla verktyget med den typen där;
- **Delar**, den sista brickan, listar projektets delar som kort (se [Delar](studio-parts.md#the-librarys-parts)): **Ny del**, **Placera**, **Öppna i Delredigeraren**, **Duplicera** och **Spara i bibliotek**; de sparade delarna finns under **Från biblioteken**, där en del kan placeras direkt från sitt kort.
- **Redigera typer…**, i slutet av raden med slag, öppnar dialogen där dessa typer skapas och ändras; högerklicka på ett kort för **Redigera typ…** (dialogen öppnad på den typen) och **Duplicera**.

![Biblioteket: väggtyperna](shots/catalog.webp)

![Fönstertyperna, ritade efter sin fasad](shots/catalog-windows.webp)

**Från biblioteken** överst på fliken listar vad som kan läggas till i projektet från varje källa: Lapins egna, **Denna dator**, **kontorsmapparna** och de installerade **tilläggen**. Det finns poster för typer, symboler, linjetyper, ritningsstandarder, regelpaket, armeringsformer, delade parametrar, skrafferingsmönster och familjer, med sökning, slag- och källfilter, symbolerna ritade i litet format samt varje posts källa och licens. **Lägg till i projekt** tar in den genom bibliotekets egen import, i ett steg att ångra; en typ tar med det den består av (material, profiler).

![Bibliotekets bibliotek: kontorsmappens linjetyper och symbol](shots/catalog-libraries.webp)

### Kontorsmappar i biblioteksdialogerna

Varje biblioteksdialog (**Symboler…**, **Typpaket…**, **Linjetyper** i Ritningsstandarder, **Ritningsstandarder**, **Regler…**, **Armeringsformer…**, **Delade parametrar**, **Material** för `.pat`-filer, **Prislistor…**, **Studio → Delar…**, **Hantera → Projektinställningar… → Ritningshuvuden…** och **Interiör → Mina möbler…**) har ett block **Kontorsmappar** som listar filerna av dess slag i dina kontorsmappar. Ett klick läser filen genom den gemensamma importförhandsvisningen, med samma val som **Importera…** (se nedan). **Spara i kontorsmapp…** skriver bibliotekets egen export till en skrivbar mapp och ersätter en fil med samma namn. Den lilla diskettknappen sparar en kopia av en fil på denna dator.

![Symboler: kontorsmappens fil bredvid Detta projekt och Denna dator](shots/symbols-firm-folder.webp)

### Importera en biblioteksfil: en förhandsvisning, samma val

Varje biblioteksfil kommer in på samma sätt, oavsett vilken dialog, kontorsmapp eller Bibliotekspost som tar in den: symboler, typpaket, vägg- och bjälklagstypernas JSON, ritningsstandarder, `.lin`-linjetyper, `.pat`-skrafferingar, regelpaket, delade parametrar, fältnamn, ritningshuvuden, armeringsformer, delar (och de äldre familjerna) samt Mina möblers `.lapinlib`. När allt är nytt för projektet, eller redan finns där likadant, kommer det rakt in. När något redan finns där men är gjort på annat sätt listar **Importförhandsvisning** filen, post för post: **Ny**, **Samma**, **Samma namn** (en annan post med det namnet) eller **Samma post, ändrad** (samma stil, linjetyp, parameter, armeringsform eller möbelpost, redigerad sedan dess), med vad som skiljer sig. För var och en som skiljer sig väljer du:

- **Behåll båda**: filens kommer in bredvid den som redan finns, med (2) efter sitt namn (*Bubbla (2)*). Standard för en post med samma namn.
- **Ersätt**: den som finns tar över filens på plats; det som använder den följer efter (de placerade symbolerna, väggarna av en typ, ritningsbladen för ett ritningshuvud). Standard för samma post som ändrats.
- **Hoppa över**: den som finns stannar som den är.

**Tillämpa på alla…** sätter ett val för varje post som erbjuder det (en armeringsform namnges efter sin kod, så den ersätts eller hoppas över, behålls aldrig dubbelt; ett typpakets material behåller projektets som standard). **Importera** tar in filen, i ett steg att ångra, och en notis räknar vad som lades till, uppdaterades, behölls och hoppades över, samt vad som behölls bredvid under ett nytt namn.

![Importförhandsvisningen: ett regelpaket som projektet har under samma namn, båda behålls som standard](shots/library-import-preview.webp)

En fil skriven av denna version säger överst vem som skrev den: *Written by Lapin 0.1.1300 on 2026-11-16, from Bloc P+4* (det projekt den kom ifrån). En fil sparad före denna version har ingen sådan rad (*Written by an earlier Lapin*) och läses som den alltid gjort. En fil från en nyare Lapin avvisas med en mening: uppdatera Lapin för att läsa den.

### Spara i bibliotek i en typkonfigurator

Dialogerna som skapar typer (vägg-, bjälklags-, dörr- och fönster-, trapp-, utfackningsväggs-, pelar- och balk-, stål- och möbeltyper, rumsytskikt) har **Spara i bibliotek**: den valda typen skrivs som en `.lapintypes` med sina skikt, material, profiler och parametrar till **Denna dator** eller en skrivbar kontorsmapp. Den dyker sedan upp i Biblioteket, redo att läggas till i ett annat projekt med ett klick.

![Spara i bibliotek i väggtyperna](shots/save-type-library.webp)

## Fälla ihop sidopanelerna

I varje läge fälls projektutforskaren och egenskapspanelen ihop till en tunn list på sin sida:

- knappen längst upp till höger på panelen fäller ihop den, och pilen på dess list fäller ut den;
- dubbelklicka på kanten mellan panelen och vyn;
- <kbd>Ctrl</kbd> <kbd>B</kbd> fäller ihop eller ut utforskaren, <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>B</kbd> egenskaperna, och <kbd>Tab</kbd> båda.

Klicka på en ikon på en hopfälld panels list för att öppna panelen över vyn utan att fälla ut den. Den försvinner med <kbd>Esc</kbd> eller ett klick någon annanstans; dess nål håller den öppen. Dra i kanten av en panel för att göra den bredare; Lapin kommer ihåg bredden.

![En hopfälld utforskare öppnad över vyn från sin list](shots/browser-overlay.webp)

## Paneler på valfri sida

**Vy → Paneler** (en knapp med valen i sin lista; **Vy → Gränssnitt…** har samma fyra) placerar projektutforskaren och egenskapspanelen där du vill ha dem, som i Revit: **Utforskare vänster, Egenskaper höger** (standard), **Utforskare höger, Egenskaper vänster**, **Båda panelerna till vänster** eller **Båda panelerna till höger**. Med båda på samma sida står de under varandra; dra avdelaren mellan dem för att fördela höjden (dubbelklicka på den för hälften var), och dra sidans kant för att göra den bredare. Varje panel kan fortfarande fällas ihop för sig: en hopfälld är en tunn remsa i stapeln, eller en list när båda är hopfällda. Assistentfliken (skrivbord) stannar med egenskaperna. Lapin kommer ihåg placeringen på denna dator. Samma fyra val finns i **Vy → Gränssnitt…**, under **Panelsidor**, bredvid gränssnittets övriga delar.

**Flytta en panel med musen.** Dra en panel i dess huvud (den tomma delen av titelraden eller av flikraden): zoner tänds där den kan landa. Över den andra panelen lägger dess övre halva den dragna panelen ovanför den och dess nedre halva nedanför den; vid vyns vänstra eller högra ände dockar panelen på den sidan (ovanför eller nedanför det som redan står där); var som helst annars över vyn flyter den. Släpp för att lägga den där; <kbd>Esc</kbd> avbryter. En **flytande panel** är ett fönster över vyn: dra dess huvud för att flytta den, dess nedre högra hörn för att ändra storlek, och tryck på dess dockningsknapp (eller dra den till en zon) för att lägga tillbaka den på en sida. Den tar ingen plats från vyn, och Lapin håller den kvar inuti fönstret när du ändrar storlek på det. Lapin kommer ihåg var varje panel står, och de fyra layouterna ovan är förinställningar som sätter ordning på sakerna igen. Utan mus gör **Vy → Paneler → Låt projektutforskaren flyta eller docka** (och **…egenskaperna**) själva flyttningen, och de fyra layouterna gör resten.

![Utforskare och egenskaper staplade till vänster](shots/panel-layouts.webp)

![Drar egenskaperna i huvudet: nedre halvan av utforskaren tänds](shots/panel-drag.webp)

![Egenskaperna flytande över vyn](shots/panel-float.webp)

### Projektkartan

**Vy → Paneler → Projektkarta** (eller **Vy → Gränssnitt…**, under **Panelsidor**, **Visa projektkartan**; eller kommandot **Projektkarta: visa eller dölj** i **Kommandon…**) öppnar ett fönster över vyn som visar hela projektet som ett enda träd: **Nivåer**, var och en med sin planritning, sedan **Sektioner**, **Fasader**, **3D-vyer**, **Förteckningar**, **Ritningsblad** (vart och ett med de vyer som placerats på det, invikta under det) och **Tomt**. Det är projektutforskaren sedd på ett annat sätt, inte en andra lista: den läser samma vyer, ritningsblad och nivåer och skickar samma kommandon, så att ett namnbyte eller en ny vy syns i båda. Projektutforskaren förblir som den är.

- **Dubbelklicka** på en rad (eller markera den och tryck Enter) för att öppna den; den vy som är öppen är markerad. Ett klick på en nivå gör den till den aktiva.
- **F2** byter namn på den markerade raden, som i utforskaren.
- **Dra** en plan, sektion, fasad eller förteckning från kartan till ett öppet ritningsblad för att placera den där, precis som från utforskaren.
- **+** på en grupps rubrik skapar det som utforskarens **+** skapar: en nivå, en sektionslinje, de fyra fasaderna, en 3D-vy från kameran så som den står nu, ett ritningsblad, en förteckning eller en tomtritning. Pilen bredvid en grupp viker ihop den.
- Sökfältet ovanför trädet behåller de rader vars namn innehåller det du skriver, tillsammans med den nivå eller det ritningsblad de hör till; Esc rensar det.

Dra fönstret i dess titelrad och ändra storlek från hörnet; Lapin kommer ihåg var det var, om det visades och vilka grupper som var hopvikta. Med den valfria **Infofältslayouten** påslagen (**Vy → Gränssnitt…**, **Layout**) visas kartan som standard, och dess kryssruta där döljer den igen; när du väl själv har visat eller dolt den stannar ditt val kvar.

![Projektkartan över vyn](shots/project-map.webp)

### Verktygskolumnen (valfri)

**Vy → Paneler → Verktygskolumn** (eller kommandot **Verktygskolumn: visa eller dölj**, eller **Vy → Gränssnitt… → Verktygskolumn**) sätter en smal kolumn med verktyg vid fönstrets vänstra kant, bredvid snabbverktygen. Den har inga egna verktyg: den är menyfliksområdets verktyg ordnade efter vad de är till för, så den listar samma kommandon som menyfliksområdet, med de du dolde med ⚙ utelämnade och de en modul lägger till medräknade.

- **Markera** innehåller grupperna Ändra, Redigera, Grupp och Markera; **Design** modellerings- och ritflikarna (Rita, Arkitektur, Konstruktion, Tomt, Installationer…); **Dokumentera** fliken Annotera och fliken Vys Vyer och Skär; **Organisera** fliken Hantera, planeringsflikarna och resten av Vy.
- En grupp är en enda knapp tills du öppnar den; att öppna den visar dess verktyg i **avsnitt**, ett för varje grupp i menyfliksområdet (Bygg, Rita…), och ett avsnitt öppnas med sitt namn. Bara det första avsnittet i en grupp, och det med det aktiva verktyget, är öppet tills du öppnar fler. Lapin kommer ihåg vad du öppnat.
- Det verktyg som är igång är markerat. Håll pekaren över ett verktyg för dess namn och tangent; där två flikar har ett kommando med samma namn (Flytta på Rita och på Arkitektur) anger tipset vilken flik det kommer ifrån.
- Klicka på ett verktyg som i menyfliksområdet. Det som frågas härnäst frågas där det alltid gjorts: på kommandoraden och i alternativlisten. **Högerklicka** på ett verktyg för menyfliksområdets meny, med **Lägg till i flytande verktygsrad**; högerklicka på kolumnens bakgrund för att dölja den.
- Ett verktyg med egen ritad ikon (vägg, dörr, fönster, bjälklag, pelare, balk, tak, trappa, rum, måttsättning, text, linje, polylinje, rektangel, cirkel, skraffering, sektion, fasad, 3D, flytta, kopiera, rotera, spegla, trimma, förskjut) visar den; alla andra behåller den ikon dess knapp i menyfliksområdet har.

Med den valfria **Infofältslayouten** påslagen (**Vy → Gränssnitt…**, **Layout**) visas kolumnen som standard och dess kryssruta där döljer den; när du väl själv har visat eller dolt den stannar ditt val kvar. Menyfliksområdet döljs inte: det fungerar som tidigare, och menyfliksområdets egen plats (**Menyfliksområdets läge**, eller Fokusläget) är fortfarande din att välja.

![Verktygskolumnen med gruppen Design öppen](shots/tool-column.webp)

### Klassiska menyer (valfritt)

Med den valfria **Infofältslayouten** påslagen erbjuder **Vy → Gränssnitt… → Layout** **Klassiska menyer**, av tills du bockar i den: en menyrad ovanför menyfliksområdet med **Arkiv, Redigera, Vy, Design, Dokumentera, Alternativ, Fönster** och **Hjälp**. Menyerna innehåller inga egna kommandon: de är samma som i menyfliksområdet, Arkiv-menyn och Kommandon-listan, i en annan ordning, så att varje kommando bara finns i en meny, visar de tangenter det har i den aktiva kortkommandouppsättningen och är gråmarkerat när det inte kan användas nu (Ångra när det inte finns något att ångra, ett verktyg som kräver en markering).

- **Arkiv** är Arkiv-menyn. **Redigera** har Ångra och Gör om, markeringskommandona, Ta bort samt verktygen Ändra och Grupp. **Vy** har fliken Vys grupper och zoom. **Design** har en undermeny för varje modelleringsflik din utgåva har (Arkitektur, Konstruktion, Interiör, Studio, Installationer, Tomt…), med menyfliksområdets grupper som rubriker; en utgåva utan dessa moduler har ingen Design-meny. **Dokumentera** har Rita, Annotera (måttsättningar, text, ritningsblad), Konstruktion, projektets filer, ärende och faser samt **Förteckningar**, varje moduls förteckningsverktyg på ett ställe. **Alternativ** har Inställningar, Gränssnitt…, Kortkommandon…, projektets inställningar och standarder. **Fönster** har panelerna, arbetsytorna, layoutens val, de öppna vyerna samt nästa och föregående vy. **Hjälp** är ?-menyn i översta raden.
- Med tangentbordet: <kbd>Alt</kbd> och den understrukna bokstaven i en menys namn öppnar den (en bokstav som redan har ett Alt-kortkommando hoppas över); <kbd>↑</kbd> <kbd>↓</kbd> flyttar, <kbd>→</kbd> öppnar en undermeny eller går till nästa meny, <kbd>←</kbd> stänger den eller går tillbaka, <kbd>Enter</kbd> kör kommandot, <kbd>Esc</kbd> stänger.
- En menyrad under ett menyfliksområde är en meny inuti en meny, så menyfliksområdet stannar kvar om du inte väljer annat: bocka i **Menyer i stället för menyfliksområdet** (i samma rad, eller i **Fönster**) så döljs menyfliksområdets flikar och verktyg, menyerna tar deras plats på samma rad, och logotypen, Öppna, Spara, Ångra, Gör om, Kommandon… och temat stannar kvar. Bocka ur den, eller välj **Fönster → Menyer i stället för menyfliksområdet** igen, så är menyfliksområdet tillbaka; att stänga av layouten eller de klassiska menyerna tar också tillbaka det, så att det aldrig blir ett fönster utan någondera.

![Design-menyn med sina undermenyer](shots/classic-menus-design.webp)

![Menyer i stället för menyfliksområdet](shots/classic-menus-instead.webp)

### Menyerna i macOS-menyraden

På en Mac lägger skrivbordsappen menyerna i menyraden högst upp på skärmen, precis som varje Mac-program gör, och inte i fönstret, så att fönstret ger arbetsytan den rad de tog upp (forumtråd 573). Menyraden innehåller **Lapin**-menyn (Om Lapin, Inställningar…, Tjänster, Dölj, Avsluta) och sedan samma menyer som de klassiska menyerna ovan: **Arkiv, Redigera, Vy, Design, Dokumentera, Alternativ, Fönster** och **Hjälp**, byggda av samma kommandon, med sina tangenter, gråmarkerade när ett kommando inte kan användas nu, ibockade när det är ett val som är på, och på gränssnittets språk. Menyn Redigera slutar med systemets **Klipp ut**, **Kopiera** och **Klistra in** för textfälten; **Fönster** slutar med **Minimera** och **Zooma**. Tangenterna <kbd>⌘</kbd> <kbd>A</kbd>, <kbd>C</kbd>, <kbd>X</kbd>, <kbd>V</kbd> och <kbd>Z</kbd> stannar kvar hos det textfält du skriver i, och en tangent som är en bokstav eller en <kbd>⌥</kbd>-kombination visas inte i menyraden men fungerar som tidigare. **Avsluta** frågar om osparat arbete, precis som att stänga fönstret gör. För att ha menyerna i fönstret igen, som på Windows och Linux, bockar du ur **Inställningar → Gränssnitt → Använd macOS-menyraden för menyerna**; det träder i kraft direkt. Windows, Linux och webbläsarversionen har alltid sina menyer i fönstret. Om menyraden inte kan ställas in behåller Lapin menyerna i fönstret, avmarkerar den rutan så att den inte försöker igen vid varje start, och talar om det en gång; du kan markera den för att försöka igen.

## Menyfliksområdet på en sida och den flytande verktygsraden

**Menyfliksområdet till vänster eller höger.** **Vy → Gränssnitt… → Menyfliksområdets läge** lägger menyfliksområdet **Överst** (standard), **Till vänster** eller **Till höger**, för den arbetsyta du befinner dig i (varje arbetsyta kommer ihåg sin egen). På en sida blir flikarna en remsa av ikoner bredvid vyn: håll pekaren över en för dess namn, klicka på den så öppnas dess grupper som en utfällbar panel bredvid remsan; panelen fälls ihop efter ett verktyg, på <kbd>Esc</kbd> eller vid ett klick någon annanstans. Översta raden behåller logotypen, arbetsytan, Kommandon… och resten. Det fungerar i varje läge, inklusive Flow och Bekvämt.

**Den flytande verktygsraden.** Högerklicka på valfritt verktyg i menyfliksområdet → **Lägg till i flytande verktygsrad** (eller dra ett verktyg till raden). En liten rad dyker upp över vyn med de verktyg du valt: dra den i dess grepp för att flytta den, tryck på vinkelhaken för att fälla ihop den, högerklicka på ett verktyg för att ta bort det, eller **×** för att ta bort hela raden. Lapin sparar den per arbetsyta, på denna dator. Den är av tills du lägger till ett verktyg.

**Avdelare, grupper och flikar på den flytande verktygsraden.** Högerklicka på raden, eller på ett verktyg på den, för att forma den (forumtråd 454). **Lägg till avdelare** sätter ett streck mellan verktyg, så många du vill; **Lägg till namngiven avdelare…** sätter ett streck med en rubrik, som namnger gruppen av verktyg efter det (ett verktygs egen meny erbjuder båda **efter** det verktyget). Högerklicka på en avdelare för att **Byta namn** på den eller **Ta bort** den. **Ny flik…** lägger till en egen flik på raden, med egna verktyg och avdelare: flikarna står på radens sida, ett klick tar fram en, ett högerklick på en **Byter namn** på eller **Tar bort** den, och verktyg du drar eller lägger till hamnar på den flik som är framme. Den första fliken heter **Verktyg** tills du byter namn på den. Ett verktyg kan finnas på flera flikar; **Ta bort från flytande verktygsrad** i menyfliksområdets meny tar bort det från alla. Allt sparas per arbetsyta tillsammans med raden. Flera rader, färger, att exportera en rad och att klona **Mina verktyg** till en flik är inte byggt ännu.

**Föreslå verktyg.** I **Vy → Gränssnitt… → Föreslå verktyg** bockar du i **På den flytande verktygsraden** så lägger raden till en andra rad med verktyg du brukar trycka på härnäst: efter det slag av element som är markerat (Flytta, Kopiera… med en vägg markerad) och efter det senaste verktyget (Dörr efter Vägg), vanligast först. Från början, med något markerat, erbjuder den Flytta, Kopiera och Rotera. Bocka i **Nära markören när något är markerat** så öppnas även en liten rad av dem vid markören när du markerar, och fälls ihop av sig själv. Högerklicka på ett förslag för att fästa det på raden. Det den lär sig räknas enbart på denna dator (ingenting skickas) och **Glöm vad den lärt sig** rensar det. Båda är av som standard.

**Ikonfärger.** I **Vy → Gränssnitt… → Ikonfärger** tonar **Efter disciplin** strecken i ikonerna för en disciplins verktyg: i menyfliksområdet (varje läge), Mina verktyg, sidolisterna, den flytande raden och kommandopaletten. Den är av som standard, så ingenting ändras förrän du väljer den. Bara strecket tonas, aldrig en bakgrund, formerna förblir det som skiljer en ikon från en annan, och de allmänna verktygen (ritning, annotering, vy, ändra, Studio, planering, kostnad) behåller sin vanliga färg, så att en färg alltid betyder en disciplin. Ett verktygs disciplin kommer från den modul som äger det, och ett allmänt verktyg som sitter i en disciplins grupp (Gera, Stumt och Växla i Arkitekturs Anslutningar) tar gruppens, så att en grupp får en enda färg; grupperna Ändra och Grupp samt flikarna Hantera, Vy, Annotera och Rita förblir som de är. I Installationer avgörs det av det medium dess namn talar om (kanaler och fläktar ventilation/mekanik, uttag och armaturer el, rör och armaturer VVS, detektorer, sprinklers och brandposter brandskydd, datauttag och nätverkspunkter telekom). Moduler tillagda utifrån har ingen. Ett andra val väljer palett: standard, eller en som valts för att hållas åtskild för personer som ser färg annorlunda. Varje nyans har minst 3:1 i kontrast mot panelen i varje tema (7:1 i högkontrasttemat).

**Kompakta egenskaper.** I **Vy → Gränssnitt… → Kompakta egenskaper** tar egenskapspanelen samma rader och grupper som konfigurationsdialogerna: rader som är 18 pixlar höga, grupper som fälls ihop och, hopfällda, säger på en rad vad som finns inuti (de första måtten, nivån och höjden), samt en prick med en återställningsknapp på ett värde som skiljer sig från sin typs, vilken tar tillbaka typens värde. Elementets egna grupper och typens (**Typparametrar**) hålls åtskilda, som tidigare, och filtret hittar rader i båda. Den är av som standard, så panelen förblir som den är tills du väljer den.

**Fliken stannar kvar.** Egenskaper behåller den flik du använde senast medan du klickar från ett element till nästa: välj **Data / Info** på en vägg så öppnas nästa vägg, en dörr eller ett bjälklag också på **Data / Info**, så att en rad element kan kontrolleras eller redigeras på samma slags data utan att klicka på fliken varje gång. En vy har en egen flik att komma ihåg (den öppnas på **2D / Vy** tills du väljer en annan). Lapin glömmer valet när det stängs och startar på **Modell (3D)** igen.

| Disciplin | Ljusa teman | Grafit | Färgblindhetssäkert (ljust) |
|---|---|---|---|
| Arkitektur | blå `#2a63b0` | `#6fa3e8` | blå `#0060a8` |
| Konstruktion | skiffer `#4f5864` | `#aab3bf` | grå `#505050` |
| Mekanik / VVS | grön `#2c7d3f` | `#6cc47f` | grön `#007a5a` |
| El | olivguld `#8a6d00` | `#e8c040` | oliv `#7a6a00` |
| Sanitet / Rör | turkos `#0a7690` | `#4cc3dc` | lila `#a8467f` |
| Anläggning och tomt | violett `#7a3fb0` | `#b690f0` | violett `#7a45c8` |

![Menyfliksområdet som en remsa till vänster, en flik öppen som en utfällbar panel](shots/ribbon-rail.webp)

![Den flytande verktygsraden över vyn](shots/floating-toolbar.webp)

![Den flytande verktygsraden med en rad föreslagna verktyg](shots/floating-suggested.webp)

## Ljust, mörkt, Klassiskt och Hög kontrast

Månen i högra änden av menyfliksområdet gör gränssnittet mörkt (grafit); solen vänder tillbaka det till det ljusa tema du använde senast (papper, Klassiskt eller Hög kontrast). I det mörka temat ligger planer, sektioner och fasader mot den mörka bakgrunden, med sina svarta pennor i ljust bläck; ritningsblad förblir papper. Konfiguratorernas små ritningar (en dörrs eller ett fönsters plan, sektion och fasad, ett taks, en balkongs, en hisses, en halls, en trappas…) samt förhandsvisningarna av taggar, ritningshuvuden och material ritas på ett ljust papperskort i båda temana, så att deras linjer, texter och måttsättningar läses som på en utskriven ritning.

Temat sparas: Lapin startar om i det du lämnade det i. **Arkiv → Inställningar…** listar **Ljust tema**, **Mörkt tema**, **Klassiskt tema**, **Högkontrasttema** och **Som systemet**, som följer datorns egen ljusa eller mörka inställning. Under det ställer **Vyfönster** in utseendet för enbart ritytorna (3D, planer, sektioner, fasader, ritningsblad samt de knappar, grepp och markörer som sitter på dem): **Samma som panelerna** (standard), **Papper (ljust)** eller **Grafit (mörkt)**. Så du kan ha mörka paneler runt ett vitt vyfönster, eller tvärtom; det ändras direkt. Utskrift, ritningsblad, PDF och exporter förblir på papper oavsett vad du väljer.

**Klassiskt** är ett neutralt grått skrivbordsutseende och passar användare som kommer från andra BIM-program för skrivbordet: grått menyfliksområde, flikar och dialoger, vita paneler, en vit plan- och sektionsyta med svarta linjer, blå accent och markering, systemets eget typsnitt något mindre, räta hörn och enkla etiketter.

![En plan med en vägg markerad i det Klassiska temat](shots/theme-classic.webp)

**Hög kontrast** är vitt och svart med en djupblå accent. All text och alla ramar når en kontrast på 7:1 eller mer, tangentbordsfokus är en 3 px kontur, ett markerat element ritas kraftigare i planer och i 3D, och rutnätet förblir diskret men synligt. Underlag och halvtoner förblir läsbara.

![Samma plan i temat Hög kontrast](shots/theme-contrast.webp)

![Inställningar → Utseende: temalistan](shots/theme-list.webp)

## Inställningar

**Arkiv → Inställningar…** (<kbd>Ctrl</kbd>+<kbd>,</kbd>, även i **Vy → Gränssnitt**) rymmer dina egna inställningar, sparade på denna dator för varje projekt och tillämpade direkt, på åtta sidor. En sökruta överst hittar varje ställe ett ord dyker upp på (skriv *linje* och se rutnätets grövre linje, snäppmarkörernas linje, markören, konturen som redigeras…); ett klick på ett resultat öppnar dess sida och lyser upp inställningen. Två grupper av fält sparas i projektet, inte på datorn, och säger så med **Sparat i projektet**: **Diagramfärger** och **Projektets punkter**. Det öppna projektets inställningar finns i [Projektinställningar](#project-settings).


- **Språk och nya projekt**: språket, projektmallen och materialstandarden som Arkiv → Nytt utgår från, de profilstandarder ett nytt projekt erbjuder, autospara och hur många ångra-steg som sparas.
- **Utseende**: temat (ljust, mörkt, Klassiskt, Hög kontrast eller som systemet), vyfönstret, **Visningskvalitet…**, **Diagramfärger**, markeringsfärgerna, konturen som redigeras och färgrutorna (nedan).
- **Gränssnitt**: **Gränssnittsstil…**, **Gränssnitt…** (arbetsytor, förinställningar, lister och panelsidor), om Egenskaper öppnas av sig själv samt Flow-tilläggen.
- **Tangentbord och kommandon**: **Bokstavskortkommandon (Revit-stil)**, **Kortkommandon…** och därtill **Ett klick utanför en inmatningsruta godkänner den** (av som standard): med ett värde skrivet i rutan bredvid markören (en längd, en vinkel, en bredd) eller på kommandoraden tar ett vänsterklick någon annanstans emot värdet som <kbd>Enter</kbd> gör, och det klicket är förbrukat, så att det inte sätter någon egen punkt; <kbd>Esc</kbd> eller ett högerklick kastar i stället bort det skrivna värdet. I en plan eller en ritning tar klicket i vyn redan emot en skriven längd, där klicket ger riktningen, oavsett hur detta är inställt. Fält i egenskapspanelen tar alltid emot sitt värde när du klickar bort.
- **Rita**: planens rutnät, adaptivt eller fast, snäppning till det, vilka objektsnäpp markören tar samt vinkeln för polär spårning (se [Snäpp och hjälpfunktioner](drafting.md#snaps-and-helpers)). Under **Mus och navigering → Markör** väljer du hur markören ser ut: medan ett verktyg är på, systemets hårkors eller **Ett tunt exakt kors** (ett enda märke, exakt vid pekaren), och över element i 3D och över ett tillfälligt mått, pekfingret eller **Endast pilen** (som tidigare: handen och hårkorset). **Hårkors över hela vyn** förblir en separat växel. Under **Snäppmarkörer** ställer du in hur snäppmarkörerna och deras texter ser ut över vyerna: textens **Textstorlek** (tom: som tidigare), **Textfärg**, **Fet**, en **Kontur** runt bokstäverna med sin färg och opacitet (den håller texten läsbar över en tät ritning) samt markörens **storlek**, **linje**-tjocklek och **färg**; ett prov visar resultatet och **Som tidigare** går tillbaka till de gröna markörerna. Under **Tillfälliga mått** stänger **Visa tillfälliga mått** (på, som tidigare) av varje tillfälligt mått när du inte vill ha dem över ritningen: inga ritas, så inga kan klickas eller skrivas i; kommandot **Tillfälliga mått på eller av** i kommandopaletten (Ctrl+K) växlar dem utan att öppna dialogen. Under den samma val som **Annotera → Tillfälliga mått…**: var de tillfälliga måtten för väggar, pelare och balkar mäter från och till (**Centrumlinjer**, **Ytor**, **Centrum av stomme**, **Ytor av stomme** eller **Referenslinje**), samt de för dörrar och fönster (**Centrumlinjer** eller **Öppningar**); se [Måttreferens](walls.md#dimension-reference-core-face-to-core-face).
- Även under **Rita**, **Koordinater**: vad statusraden läser vid markören, om projektets punkter visas (sparas i projektet), UCS (se [Verkliga koordinater](site.md#real-coordinates)) och **Höjder vid punkter**: vad en terrängpunkt, ett hörn på en terrängkontur eller ett hörn på en markbeläggning skriver när du väljer eller klickar på den, **Relativt ±0.00**, dess **Höjd över havet (absolut)** (kopplingen i Hantera → Plats) eller **Båda** (se [Tomt](site.md#the-terrain-boundary-slopes-and-grading)).
- **Mus och navigering**: navigeringsstilen, kretsloppshastigheten, 3D-växlarna (hjulet zoomar mot markören, kretslopp kring markeringen, dra för att flytta, borra ner i sammanställningar, SketchUps tangenter), dubbelklicket, markören och stegvis flytt (nudge). Växlarna i Vy → Grafik för rutnätet, tunna linjer, ritlager och DXF i 3D finns under **Rita**. På **Utseende**, under **Markering och förmarkering**: **Förmarkeringsbelysning** tänder det som markören ligger över innan du klickar, i planer, sektioner, ritningsblad och 3D (ritade former, måttsättningar, taggar, symboler, infällda vyer och ritningsbladsvyer också; den är av medan ett verktyg väntar på en punkt), och **Förmarkeringsfärg** och **Markeringsfärg** väljer du själv; **Standardfärger** tar tillbaka temats. Under **Kontur som redigeras**, **Färg** och **Tjocklek** på den kontur du redigerar: den vars hörn eller sida markören ligger på, som du drar, eller vars kantpalett är öppen ritas över i dem (magenta, 2,5 px som standard), så att du ser om du redigerar en terrängs gräns eller dess tomtlott, ett bjälklag eller rummet under det; **Standard** tar tillbaka dem.
- **Utseende → Färgrutor**: de färgrutor färgfälten erbjuder, nedan.
- **Språk och nya projekt → Standarder ett nytt projekt erbjuder**: de profilstandarder ett nytt projekt erbjuder och de som väljarna visar (se [Profilbibliotek](profiles.md#standards)).
- **Bibliotek och delning** (skrivbordsappen): **kontorsmapparna**, valfritt antal lokala mappar, nätverksmappar eller synkade mappar som håller biblioteksfiler (symboler, typer, linjetyper, standarder, regelpaket, armeringsformer, parametrar, skrafferingar, prislistor, profiler, delar). Bocka i **skrivbar** för att låta Lapin spara till en mapp. Biblioteksdialogerna och Biblioteket läser dem (nedan).

- **Avancerat**: **Utvecklartillägg** (panel Skript), den Python den kör (se [Python](python.md)) och den externa redigeraren. Delningsreläet och porten för lokalt nätverk (se [Delning](sharing.md)) finns under **Bibliotek och delning**.

### Färgrutor

Varje färgfält i Lapin (material, lager, rumsfärger, skrafferingar, vyskuggor, förteckningar…) är systemets färgfält med en liten pil bredvid. Pilen öppnar färgrutorna: skriv en hex-färg eller välj en av

- **Senaste**: de färger du valt på sistone, sparade åt dig automatiskt.
- **Projektpalett**: färgrutor sparade i projektet, så att alla som öppnar det ser dem. Varje ändring är ett ångra-steg.
- **Dina paletter**: valfritt antal, sparade på denna dator för varje projekt.

**+** bredvid en palett lägger till färgen i fältet i den. **Redigera paletter…** (även **Arkiv → Inställningar → Utseende**) skapar, byter namn på, flyttar och tar bort dina paletter, lägger till eller tar bort en färg i en palett och ändrar ordningen på dess färger (markera en ruta och sedan pilarna), och **Lägg till färgerna från materialen i bruk** lägger varje färg från de material projektet använder i en palett. Egna paletter ingår inte i standardfilen (`.lapinstandards`); för att dela en uppsättning färger med ett team lägger du dem i projektpaletten.

En palett kan också fyllas från en fil: en färgbok (`.acb`, AutoCADs eller Adobes), en Adobe-färgrutefil (`.ase`), eller en `.csv`- eller `.txt`-fil med `#rrggbb`- eller `R,G,B`-värden. Klicka på **Importera färger från en fil…** under paletten i **Redigera paletter…** (projektets eller en av dina), eller släpp filen på paletten; färgerna läggs till i slutet av den. Färgböckerna som AutoCAD levererar krypterade (vissa licensierade) kan inte läsas: Lapin säger att det inte hittade några färger.

![Färgrutorna: senaste färger, projektpaletten och en egen palett](shots/colour-swatches.webp)

![Arkiv → Inställningar → Utseende: markerings- och förmarkeringsfärgerna](shots/preferences-highlight.webp)

![Arkiv → Inställningar → Bibliotek och delning: en kontorsmapp](shots/preferences-libraries.webp)

![Arkiv → Inställningar: rutnät och snäpp](shots/preferences.webp)

## Menyerna Redigera, Projekt och Verktyg

**Arkiv**, **Redigera**, **Projekt** och **Verktyg** står på samma rad som flikarna, före dem; deras listor öppnas nedåt över menyfliksområdet. De tre sista är egna menyer. De innehåller sådant som inte är ritverktyg och öppnar det som menyfliksområdet, **Kommandon…** och tangentbordet redan kör, så ingenting i dem är nytt beteende och de fungerar likadant när du döljer en knapp i menyfliksområdet med dess ⚙.

![Redigera-menyn](shots/menu-edit.webp)

- **Redigera**: Ångra och Gör om (med stegets namn), Ångrahistorik… och Gör om-historik…, Kopiera markeringen (<kbd>Ctrl</kbd>+<kbd>C</kbd>), Klistra in (<kbd>Ctrl</kbd>+<kbd>V</kbd>) och Klistra in på plats (<kbd>Ctrl</kbd>+<kbd>⇧</kbd>+<kbd>V</kbd>), Markera alla, Markera liknande i denna vy, Markera föregående markering, Snabbmarkering, Sök på GlobalId, Hitta i projektutforskaren, Ta bort, kommandoradens Kommandohistorik (<kbd>F2</kbd>) och Inställningar… (<kbd>Ctrl</kbd>+<kbd>,</kbd>).
- **Projekt**: Projektinformation, Projektinställningar…, Nivåer, Plats, Ritningsstandarder, Material, Profiler, Länkar, Versioner, Faser (där din utgåva har dem), Kontrollera och Spara som mall…
- **Verktyg**: Kommandon… (<kbd>Ctrl</kbd>+<kbd>K</kbd>), panelerna Skript och Grafer (där din utgåva har dem), Anpassa Mina verktyg, Snabbverktyg, Tillägg…, Gränssnitt… och Kortkommandon….

Varje post visar de tangenter den har nu, inklusive de du ändrat. Öppna en meny med musen, eller fokusera dess namn och tryck på <kbd>↓</kbd>; <kbd>↑</kbd>, <kbd>↓</kbd>, <kbd>Home</kbd> och <kbd>End</kbd> flyttar mellan poster, <kbd>Enter</kbd> kör en och <kbd>Esc</kbd> stänger menyn. En post som din utgåva saknar utelämnas. I en delad session ser en gäst bara det som markerar, kopierar, söker och (för en redigerare) klistrar in, ångrar eller tar bort; menyerna Projekt och Verktyg tillhör värden. **Kortkommandon…** finns också i **?**-menyn.

## Projektinställningar

**Hantera → Inställningar → Projektinställningar…** (även i kommandopaletten, <kbd>Ctrl</kbd>+<kbd>K</kbd>) är ett enda fönster som listar projektets inställningar i grupper och öppnar den du väljer: **Projekt** (information, plats, enheter, nya nivåer, faser, solstandarder, visningsprecision), **Ritningsstandarder** (text, måttsättningar, axelnät, taggar, lager, måttsättningsregler, objektstilar och pennor, skrafferingsmönster, vystilar och filter, snittordning), **Material och profiler** (material, grafikuppsättningar, standarder, profiler och deras bibliotek, typer, symboler, ritningshuvuden, dokumentmallar), **Namngivning och regler** (fältnamn, märkningsregler, klassifikationer, regler, projektmapp), **Export och mappning** (DXF-exportprofiler, lager efter IFC-klass, importerade typer) samt **Discipliner** (termiska inställningar, armering, arbetskalender, etapper, prislistor). Sökrutan överst hittar en post efter dess namn eller efter vad den innehåller (*pennor*, *prefix*, *kalender*). Fönstret sparar ingenting självt: varje post öppnar samma dialog som dess knapp alltid öppnat, som under sig säger var den sparar sina värden. Det som är ditt, sparat på denna dator, finns i **Inställningar…**, en knapp längst ner i fönstret. Under Projekt finns också projektets **länkar**, **komponenter**, **versioner**, **dokument** och **referensdokument**. Under Ritningsstandarder samlar **Linjer och markörer** varje ställe som ställer in hur en linje ritas eller hur en markör ser ut: objektstilar och pennor, lager, linjetyper, linjeavslut, ramlinjer, sektions- och fasadmarkörernas symboler, dörr- och fönstermarkörerna (i Taggar) och axelbubblorna (i Axelnät); sök på *tjocklek* eller *markör* för att se dem. Markörens snäppmarkörer är dina, inte projektets: de stannar i Inställningar → Rita. Knapparna som enbart öppnade någon av dessa inställningar (fältnamn, märkningsregler, termiska inställningar, importerade typer, typpaket, DXF-exportprofiler, lager efter IFC-klass, snittordning, dokumentmallar, ritningshuvuden, symboler, regler, klassifikationer, projektmapp) finns inte längre på menyfliksområdet **Hantera**: de listas här, och **Kommandon…**, Mina verktyg, snabbfack och kortkommandon når dem fortfarande. Var och en av deras dialoger säger under sig att Projektinställningar också listar den. **Visningsprecision** är projektets, en egen dialog; resten av Vy → **Visningskvalitet** (rendering, upplösning och effekter vid rörelse) stannar på datorn och länkar till den. **Solstandarder** är den dag och timme en 3D-vy visar tills den väljer sin egen: varje 3D-vy sparar sin egen sol, och sin renderingsförinställning, med sig i projektet (Vy → **Sol och skuggor**, Vy → **Renderingsinställningar**).

Varje inställningsdialog säger längst ner på skärmen var den sparar det den ställer in: *Sparas på denna dator, för varje projekt*, *Sparas i detta projekt*, eller, för de med en utbytesfil (Ritningsstandarder, DXF-exportprofiler, Fältnamn, importerade typer, typpaket), *Sparas i detta projekt; utbytesfiler för över kopior till andra projekt*. **Tillfälliga mått…** (Annotera) är din, inte projektets. **Ritningsspråk** heter nu **Projektspråk (ritningar)**, för att skilja det från applikationens språk.

## Vyflikar och fönster

Tre snabbknappar står före flikarna: **3D** öppnar 3D-vyn, **Sektion** (<kbd>SE</kbd>) startar sektionsverktyget och **Mät** (<kbd>ME</kbd>) mätverktyget, så att de tre mest använda vyerna och verktygen ligger ett klick bort från varje vy.

Varje öppnad vy har en flik ovanför vyn. Dra en flik för att lägga vyn någon annanstans. Dragen ut ur fönstret, eller till dess kant, öppnas den i ett **eget fönster** där du släpper den, för en andra skärm (skrivbordsappen). Släppt på högra eller nedre fjärdedelen av en vy delar den vyn och öppnas bredvid eller under den. Släppt på den andra rutan öppnas den där. Medan du drar tänds och namnges den plats den skulle hamna på. Ett klick på en flik öppnar den fortfarande bara.

<kbd>Ctrl</kbd> <kbd>Tab</kbd> tar fram nästa flik och <kbd>Ctrl</kbd> <kbd>Shift</kbd> <kbd>Tab</kbd> den föregående (även <kbd>Ctrl</kbd> <kbd>Page Down</kbd> och <kbd>Page Up</kbd>), och går runt från den sista till den första; på en Mac är det <kbd>Control</kbd>-tangenten, eftersom <kbd>⌘</kbd> <kbd>Tab</kbd> tillhör systemet. De gör ingenting medan du skriver i ett fält. De är kommandon (**Nästa vyflik**, **Föregående vyflik**) som du kan binda om i kortkommandona.

**Tabba över överlappande element.** I en plan, sektion, fasad eller 3D-vyn, när fler än ett element ligger under pekaren (en vägg över ett bjälklag över ett rum; i 3D väggen längst fram och det som står bakom den längs pekarens siktlinje), tänder <kbd>Tab</kbd> nästa och <kbd>Shift</kbd> <kbd>Tab</kbd> det föregående, i en rundgång; statusraden talar om vilket (”2 av 3: Bjälklag Våning 1”), och ett klick markerar det tända. Flytta pekaren så återgår den till att välja det som ligger under den. I 3D-vyn tar det tända elementet förmarkeringsfärgen (även med förmarkering av), närmast först och sedan djupare längs pekarens linje, med allt som en sektionsbox eller ett snitt döljer utelämnat. Med ingenting eller ett enda element under pekaren fungerar <kbd>Tab</kbd> även medan ett verktyg eller kommando väljer element (Flytta, Kopiera, Dela element, ett verktyg som väljer en vägg eller ett bjälklag); medan det väntar på en punkt eller ett inskrivet värde behåller <kbd>Tab</kbd> sina andra betydelser: det fäller ihop panelerna, och över ett grepp som delas av flera element stegar det igenom dem. Medan du drar är det automatiskt grepp-tangenten (autohold, nedan). **Tänd föregående element under pekaren** är kommandot att binda om om du vill ha en annan tangent.

**Behålla en ändes vinkel.** Medan du drar i ett ändgrepp håller du ner <kbd>Ctrl</kbd> (<kbd>⌘</kbd> på Mac) för att hålla den på elementets egen linje och skriver in längdändringen (eller `=` och totalen); se [Väggar](walls.md#keep-its-angle-while-you-stretch).

![Tab tänder det andra av två element under pekaren i en plan](shots/tab-cycle.webp)

![Tab i 3D-vyn: elementet bakom främre väggen tänt](shots/tab-cycle-3d.webp)

**Håll Tab för listan.** Ett lätt tryck på <kbd>Tab</kbd> tänder nästa element, som ovan. **Håll** den nertryckt en kvarts sekund i stället så öppnas en liten lista bredvid pekaren med varje element under den: det aktuella är fyllt i blått och markerat med en pil, de övriga har kontur. Vrid mushjulet för att stega genom listan (hjulet neråt: nästa), flytta pekaren så följer listan med, och släpp <kbd>Tab</kbd> för att ta det aktuella elementet på samma sätt som ett klick skulle göra: det markeras, eller lämnas över till det verktyg som väljer. Med bara ett element under pekaren när du trycker på den visas ingen lista och <kbd>Tab</kbd> fungerar som tidigare. När listan väl är öppen förblir den öppen medan du håller tangenten, även om pekaren glider av elementen (den visar då vad som ligger under pekaren nu, eller *Inget under pekaren*, och fylls igen när du flyttar tillbaka); släpp över ingenting så väljs ingenting. Listan hör till att markera och välja: under en dragning betyder <kbd>Tab</kbd> automatiskt grepp (autohold).

**Dra utan att hålla ner musknappen (autohold).** När du väl börjat en dragning (kroppen av en markering, eller ett grepp) trycker du på <kbd>Tab</kbd>: dragningen fortsätter som om knappen fortfarande var nere, och följer pekaren; rutan vid pekaren säger **Autohold**. Släpp knappen och fortsätt.
- Ett vänsterklick släpper dragningen där pekaren är (med sitt snäpp), eller vid de värden du skrivit in.
- <kbd>Tab</kbd> igen stegar genom fälten i den levande inmatningsrutan (längd, vinkel, vinkeln mot referensen), precis som när du ritar ett segment; skriv in de exakta värdena med pekaren stilla, så följer förhandsvisningen siffrorna.
- <kbd>Enter</kbd> godkänner: vid de inskrivna värdena, eller vid pekaren när inget skrivits. Ett klick utanför rutorna godkänner också. <kbd>Esc</kbd> avbryter dragningen.

Så <kbd>Tab</kbd> i den levande inmatningsrutan är nästa fält överallt, utom allra först i en dragning, där det första trycket slår på autohold. Dragningar utförda med kommando (Flytta, Kopiera, med sina två klick) behövde aldrig knappen; detta är till för att dra markeringen eller ett grepp.


En 3D-flik behåller sitt tillstånd medan du arbetar i en annan vy: kameran (varifrån den tittar, perspektiv eller ortografisk) och **sektionsboxen**, på eller av och där du lämnade den, är som de var när du kommer tillbaka från en plan eller ett ritningsblad. Varje 3D-vy (den vanliga 3D:n och varje sparad) behåller sin egen, så länge projektet är öppet; en sparad vys egen kamera och box öppnar den när inget sparats ännu.

Ett högerklick på en flik erbjuder detsamma: **Öppna i nytt fönster**, **Dela: öppna bredvid**, **Dela: öppna under** (eller **Öppna i andra rutan** när vyn är delad), **Stäng** och **Stäng övriga**. Fönsterknappen till höger om flikarna, och **Vy → Nytt fönster**, öppnar den öppna vyn i ett eget fönster. Fönstren delar modellen, markeringen, våningen och verktyget; vart och ett behåller sin egen zoom.

## Vad ett klick markerar

**Ctrl+A** (**Markera alla**) markerar allt som den öppna vyn visar som ett klick skulle kunna ta: i en plan, en sektion, en fasad eller en ritningsvy allt som ett markeringsfönster över hela vyn skulle ta; i 3D de visade elementen (inte de som döljs av vyn eller lagts undan med Dölj / Isolera). I ett textfält markerar det fältets text, som vanligt.

Med ett verktyg aktivt som placerar element av en enda klass markerar **Ctrl+A** bara dem som vyn visar: starta verktyget **Vägg** och tryck på **Ctrl+A**, så markeras varje vägg i vyn; verktyget avslutas, så att du kan arbeta med dem direkt. Detsamma gäller dörrar, fönster, bjälklag, pelare och övriga verktyg som placerar en typ.

Ett klick, en markeringsruta eller ett lasso tar bara det vyn visar, i planer, sektioner, fasader, ritningsblads vyer och 3D. Ett element som vyns Synlighet / Grafik döljer (dess kategori, en underkategori, ett filter), ett som lagts undan med Dölj / Isolera eller av vyns fas, ett utanför vyintervall eller beskärning, på en nivå, länk eller grupp som inte visas, eller bortskuret av en sektionsbox, hoppas över: klicket tar det som ritas under det, och det element under markören som tänds är ett som du kan se. Med **Borra ner i sammanställningar** på stegar ett klick inuti en helhet ändå in i dess delar. Med modelleringslinjerna visade i stället för ritningen (pennknappen överst i planen) kan allt på skärmen väljas. Projektutforskaren, en förteckning, en länk i egenskapspanelen och beroendena markerar fortfarande ett element efter dess namn, dolt eller ej; egenskapspanelen säger då *Visas inte i denna vy*.

## Högerklick på en markering

Ett högerklick på ett markerat element (i en plan, en ritning eller 3D-vyn) erbjuder det som gäller för det:

- **Markera liknande i denna vy** och **Markera liknande i hela projektet** markerar elementen av samma klass och samma typ (de av samma klass när elementet saknar typ; en ritad form, en måttsättning eller en text, samma slag: en cirkels liknande är cirklarna, inte linjerna, måttsättningarna och texterna bredvid dem). I vyn räknas bara det vyn visar, och i en plan bara den nivå du är på. **Markera liknande i denna vy** har också en tangent: <kbd>Ctrl</kbd> <kbd>Shift</kbd> <kbd>A</kbd> (ändringsbar i **Kortkommandon**).
- **Markera alla med samma…** öppnar en lista över det som skiljer elementet från andra. Dess första post, **Samma klass, i denna vy**, markerar varje element av klassen som vyn visar oavsett dess typ (alla väggar, alla pelare); de övriga är dess typ, dess bredd, dess stommaterial, dess material, dess våning. Varje post visar elementets värde; att välja den markerar varje element i klassen som har samma värde, oavsett resten.
- **Redigera typ…** öppnar typdialogen för elementets typ (den som **Redigera typer…** öppnar) direkt på den typen, gjord till den aktuella: en dörr eller ett fönster öppnar **Dörrar och fönster** på sin egen typ, inte den första i listan, och detsamma gör bjälklag, trappor och ramper, undertak, golvlister, utfackningsväggar, pelare, balkar och grundplattor (**Konstruktionstyper**), möbler, solavskärmning, grindar, frånluftsfläktar, byggnadsställningar och formsättning. Kugghjulsknappen bredvid **Typ** i ett elements egenskaper gör samma sak.
- **Föregående markeringar** listar de tio senaste markeringarna, den nyaste först. En markering hamnar i listan när du rensar den eller väljer något annat; en som tagits igen flyttas längst fram, och element som är borta faller ur. Klicka på en för att markera den igen. Kommandot **Markera föregående markering** (<kbd>Ctrl</kbd> <kbd>Alt</kbd> <kbd>Z</kbd>, ändringsbart i **Kortkommandon**) tar den nyaste utan menyn.
- I 3D fungerar **Dölj**, **Isolera** och **Visa alla** (HH, HI, HR) som i Revit, för tillfället.

## Quad

**Quad** är en panel vid markören för det som är markerat, i fyra delar:

![Quad över en markerad vägg](shots/quad.webp)

- **Egenskaper** (uppe till vänster): elementets klass, dess namn (skriv ett nytt och tryck <kbd>Enter</kbd>), dess nivå och upp till fyra av dess viktigaste egenskaper, redigerade rakt på plats som i egenskapspanelen (en väggs höjd eller tjocklek, en dörrs bredd).
- **Redigera** (uppe till höger): kommandona som ändrar det: Flytta, Kopiera, Rotera, Spegla, Skala och Ta bort, sedan det som ett högerklick också skulle erbjuda för det (snabbmenyns poster; en med ▸ öppnar sin egen lista).
- **Senaste**: de kommandon du kört från Quad nyligen, nyast först.
- **Markering**: vad som kan göras med markeringen som helhet: Skapa grupp, Markera liknande, Dölj och Isolera.

Öppna den med <kbd>Shift</kbd> <kbd>F12</kbd> (ändringsbar i **Kortkommandon**, som **Quad**): den öppnas vid pekaren för den aktuella markeringen, och samma tangent stänger den. Den stängs också med <kbd>Esc</kbd>, ett klick någon annanstans eller när fönstret ändrar storlek. Ett kommando du klickar på körs och stänger den.

Högerklicket är oförändrat: det öppnar snabbmenyn som alltid. Om du föredrar Quad där bockar du i **Inställningar → Mus och navigering → Quad → Ett högerklick på en markering öppnar Quad** (av som standard); menyns poster hamnar då i Quads del Redigera. Med ingenting markerat öppnar högerklicket alltid menyn.

### Nivåer, Quad-redigeraren och inlärning

![Quad i sin första nivå, sedan Quad-redigeraren](shots/quad-editor.webp)

Som standard visar Quad allt på en gång, som ovan. Tre inställningar i **Inställningar → Mus och navigering → Quad** ändrar det, alla av tills du bockar i dem:

- **Quad öppnas liten och vidgas när pekaren stannar eller svävar.** Den öppnas enbart med den första nivån: elementets egenskaper samt Flytta, Kopiera och Ta bort. Om pekaren stannar omkring en halv sekund, eller om du rör dig över panelen, kommer den andra nivån (Rotera, Spegla, Skala, det som ett högerklick också skulle erbjuda samt delen Senaste); efter omkring en och en halv sekund, eller lite längre svävande, den tredje (delen Markering). **Mer…** längst ner vidgar den en nivå för hand. Den smalnar aldrig av igen förrän den stängs.
- **Quad lägger de kommandon jag väljer oftast först.** Quad räknar, för varje klass av element (väggar, dörrar, fönster…), hur ofta du väljer varje kommando från den och listar de oftast valda först inom varje del. Räkneverken stannar på denna dator. **Glöm vad Quad lärt sig** rensar dem.
- **Quad-redigeraren…** öppnar redigeraren: välj en **Klass** (eller **Alla klasser**) och ge varje kommando en **Nivå** (1, 2 eller 3) eller **Dold**. **Lägg till kommando…** lägger till valfritt kommando ur ritordlistan (Linje, Trimma, Förskjut…) till en klass del Redigera eller Markering på en nivå. En klass listar Quads egna kommandon och de som dess Quad har visat, så öppna Quad en gång på ett element av en klass för att se dess andra kommandon där. Bara dina ändringar sparas, på denna dator; **Återställ denna klass** och **Återställ alla** går tillbaka till vad Quad visade tidigare, och **Exportera…** och **Importera…** flyttar inställningarna som en fil (`lapin-quad.json`) till en annan dator.

Utan nivåerna förblir dolda kommandon dolda och tillagda kommandon dyker upp i sin del, så att redigeraren fungerar oavsett.

## Dubbelklicka för att redigera

Ett dubbelklick på ett element öppnar det som det redigeras i, likadant i en plan, en sektion, en fasad eller 3D-vyn:

- ett **bjälklag**, ett **undertak**, en bjälklags**öppning**, ett ritat **rum**, en **plattform** eller en **markbeläggning**: dess kontur som en skiss (samma som högerklick → **Redigera skiss**), i en egen vy, avslutad med **Slutför skiss**;
- ett **tak** eller en **balkong**: dess konfigurator;
- en **trappa** ritad som skiss: dess skiss; en annan trappa eller en ramp, en **dörr** eller ett **fönster**: dess typs dialog, på sin typ (som **Redigera typ…**);
- en **utfackningsvägg**: dess **Paneler, dörrar och fönster**;
- en **terräng**: dess punkter, att dra eller ge en höjd (som **redigera i 3D** i dess egenskaper);
- en **Studio**-solid eller -del: dess redigeringsläge (ett andra dubbelklick på den öppnar dess skiss);
- en medlem i en **grupp** eller i en komponents instans: gruppen, för redigering;
- en sektions-, fasad- eller detaljvys markering: dess vy; en **måttsättning**: dess värde; en **text** eller en texttagg: dess ord; en tabell: dess redigerare.

Ett dubbelklick på tom yta, eller på något utanför det redigeringsläge du är i, lämnar redigeringsläget, precis som <kbd>Esc</kbd> och **Klar** gör. **Inställningar → Mus och navigering → Ett dubbelklick på ett element öppnar dess redigeringsläge** stänger av detta: ett dubbelklick öppnar då bara en grupp, en vys markering, en måttsättning och, i 3D, en Studio-solid, som tidigare.

![Ett dubbelklick på ett bjälklag öppnar dess kontur som en skiss](shots/double-click-edit.webp)

## Flera element på en gång

Markera flera element (Shift-klick, eller dra en ruta) så visar egenskapspanelen det senast valda, med **N markerade** bredvid dess klass. Ett värde de delar visas; ett som skiljer sig står som *varierar*. Ändra ett fält så tar varje markerat element som har det över det nya värdet, i ett steg som **Ångra** tar tillbaka: höjden och basförskjutningen för väggar, typen för varje markerad vägg, dörr eller balk, bröstningshöjden för fönster, faserna för varje markerat element oavsett klass, lagret och färgen för ritade linjer, stilen för texter. Det som är varje elements eget förblir dess eget: ett rums nummer, en väggs längd, en dörrs läge längs sin vägg.

## Egenskapspanelen

Överkanten av egenskapspanelen stannar kvar medan dess fält rullar: elementets klass och namn, dess märkning, **Filtrera egenskaper**, och tre snabbåtgärder, **Matcha egenskaper (MA)**, **Isolera markering** och **Markera liknande**. Flikar längs dess sida sorterar vad den visar:

- **Modell (3D)**: elementets egna avsnitt, **Mått** (med en liten ritning som namnger dem för väggar, dörrar, fönster och bjälklag), **Placering**, **Typparametrar**, samt det som färre behöver under **Avancerat** (hopfällt från början: **Förena automatiskt**, **Mönster**, **Grupp**, ljuskällor).
- **2D / Vy**: hur den öppna vyn ritar det: **Grafik i vy**, **Skrafferingsorigo**, en vys egna inställningar. En markerad vy öppnas på denna flik.
- **Data / Info**: **Parametrar**, **Klassifikation**, beroendena, IFC-egenskapsuppsättningarna och disciplinavsnitten (termiskt, konstruktion, analys).
- **4D / 5D**: faser, planering, mängder och kostnad.

**Enkel och Avancerad (väggar först).** En väggs flik **Modell (3D)** är byggd från två små filer, en som säger vad varje egenskap är (dess etikett, slag, enhet, vad den återställs till) och en som säger var den hamnar (forumtråd 571). Den har två huvudkategorier: **Enkel**, med samma grupper för varje element (**Allmänt**, **Geometri**, **Placering**), och **Avancerad**, med det som är elementets eget (en väggs **Ändar**, **Anslutningar**, **Konstruktion**…). Ett avsnitt som en modul lägger till och filen inte placerar visas under **Avancerad**, eller på sin flik som tidigare. Varje rad har samma uppbyggnad: ett värde som skiljer sig från sin typs eller från sin standard har en prick och en återställningspil. En grupp med en bild har en knapp i sin rubrik som visar den, med bokstäverna på de rader den mäter. De övriga elementen behåller panelen så som den beskrivs ovan tills de får en egen fil.

**Den öppnas av sig själv.** En hopfälld egenskapspanel fälls ut när du markerar något eller startar ett verktyg med inställningar, så att dess värden kan ändras innan du fortsätter. Fäll ihop den igen så stannar den hopfälld tills nästa markering; **Arkiv → Inställningar → Gränssnitt → Öppna Egenskaper när något markeras eller ett verktyg startar** stänger av detta.

Ett filter skrivet i rutan söker igenom varje flik: en flik som innehåller ett matchande fält markeras med en prick.

## Dölja i en plan eller en sektion

Ett högerklick i en plan, en sektion eller en fasad, med något markerat, erbjuder att lägga undan det:

- **Dölj i vy** döljer markeringen i denna vy för gott, som Revits *Hide in view*: det sparas med projektet, och vyns ritningsblad, PDF och DXF utelämnar det också. Varje döljning är ett ångra-steg. En nivås standardplan blir dess planvy när något döljs i den. Anteckningar går samma väg: en text, en måttsättning, en tagg, en nivås markering, en annan vys sektions- eller fasadmarkering, en norrpil och en enskild axel ensam (bara den axeln, bara i denna vy).
- **Dölj tillfälligt** (<kbd>HH</kbd>) och **Isolera tillfälligt** (<kbd>HI</kbd>) döljer markeringen, eller allt annat, enbart i denna vy tills **Återställ tillfällig dölj/isolera** (<kbd>HR</kbd>). Isolera tar med det som ritats i vyn också (linjer, polylinjer, placerade symboler, texter): det du isolerar stannar, resten döljs. Det du ritar medan något är isolerat visas, taget med i isoleringen. De sparas eller ångras inte, och skriver inte ut något annorlunda. Samma tangenter i 3D döljer och isolerar i 3D-vyn, som tidigare.
- **Visa dolda** ritar det som vyn döljer i magenta, så att det kan väljas: markera det och välj **Sluta dölja i vy** för att visa det igen. Välj **Visa dolda** igen för att stänga av det.

## Snabbmarkering

**Snabbmarkering…** (i högerklicksmenyn för en vy, eller **Vy → Markera → Snabbmarkering**, <kbd>QS</kbd>) markerar element enligt regler, på samma sätt som AutoCADs QSELECT och Revits filter gör. Dess regler skrivs i samma redigerare som vyfiltren, kollisionernas sökuppsättningar, en fältförtecknings filter och en aktivitets regel: varje regel väljer ett fält (ett elements **IFC-klass**, **Typ**, **Våning**, **Material**, **Namn**, **Kategori**, **Grupp**, **Länkad fil**, **Skapad i fas** eller **Riven i fas**, **Fördefinierad typ**, en **Parameter (som text)** vid dess namn, såsom en brandklass, eller vilket fält som helst i projektet, inklusive dess mängder) och jämför det: är, är inte, innehåller, innehåller inte, börjar med, är mindre än, är högst, är större än, är minst, är mellan (endera änden får lämnas tom), är ett av, är inget av, har ett värde, har inget värde. En lista tar sina värden åtskilda med kommatecken. Värderutan föreslår de värden modellen har. **GlobalId** hittar element via deras IFC GlobalId, exakt som skrivet (versaler räknas): med **är ett av** klistrar du in de ID:n en kontrollant eller ett annat program rapporterar, ett per rad eller åtskilda med kommatecken eller mellanslag. Element måste matcha **alla regler** eller **någon av reglerna**. **Leta i** väljer vad den öppna vyn visar (dess beskärning, vad den döljer och vad som är dolt tillfälligt räknas) eller hela projektet. Antalet hittade element följer med medan du skriver; **Markera** markerar dem, eller lägger till dem i markeringen med **Lägg till i markeringen** ibockad.

**Sök på GlobalId…** (**Vy → Markera**, samt en vys högerklicksmeny) tar ett GlobalId, eller flera inklistrade från en kontrollants rapport (ett per rad, eller åtskilda med kommatecken eller mellanslag), markerar dessa element och zoomar till dem i den öppna vyn. När inget av dem är synligt där (beskuret, dolt, på en annan våning) säger den så och erbjuder **Öppna den** för den första vy som visar dem: planen för elementets våning, sedan 3D, sedan de övriga planerna. ID:n som projektet inte innehåller listas under **Inte i projektet**.

![Snabbmarkering: väggarna av en enda typ i hela projektet](shots/quick-select.webp)

## Musnavigeringsstilar

Statusraden längst ner namnger den musnavigeringsstil som används (*Lapin* från början). Klicka på den för att välja en annan: **Revit-liknande**, **AutoCAD-liknande**, **ArchiCAD-liknande**, **SketchUp-liknande**, **Blender-liknande** eller **Rhino-liknande**, var och en listad med sina huvudgester. **Arkiv → Inställningar → Mus och navigering** ställer in den också. Den sparas åt dig, på denna dator, för varje projekt, och gäller både 3D-vyn och planer, sektioner, fasader och ritningsblad.

![Statusradens meny för navigeringsstilar](shots/nav-styles-menu.webp)

| Stil | Kretslopp (3D) | Panorera | Zooma | Markera | Område |
|---|---|---|---|---|---|
| Lapin | vänsterdra | högerdra (även Shift eller Ctrl + vänsterdra) | hjul; mittendra | klick; <kbd>Shift</kbd> växlar; <kbd>Ctrl</kbd> väljer delen | <kbd>Alt</kbd> + vänsterdra |
| Revit-liknande | <kbd>Shift</kbd> + mittendra | mittendra | hjul | <kbd>Ctrl</kbd> lägger till, <kbd>Shift</kbd> tar bort | vänsterdra |
| AutoCAD-liknande | <kbd>Shift</kbd> + mittendra | mittendra | hjul | <kbd>Shift</kbd> tar bort, <kbd>Ctrl</kbd> lägger till (även vanligt klick, om inställt i Inställningar) | vänsterdra |
| ArchiCAD-liknande | <kbd>Shift</kbd> + mittendra | mittendra | hjul | <kbd>Shift</kbd> lägger till eller tar bort | vänsterdra |
| SketchUp-liknande | mittendra | <kbd>Shift</kbd> + mittendra | hjul | <kbd>Ctrl</kbd> lägger till, <kbd>Shift</kbd> växlar, <kbd>Ctrl</kbd> + <kbd>Shift</kbd> tar bort | vänsterdra |
| Blender-liknande | mittendra | <kbd>Shift</kbd> + mittendra | hjul (mot vyns mitt); <kbd>Ctrl</kbd> + mittendra | <kbd>Shift</kbd> växlar | vänsterdra (en ruta) |
| Rhino-liknande | högerdra | <kbd>Shift</kbd> + högerdra | hjul | <kbd>Shift</kbd> lägger till, <kbd>Ctrl</kbd> tar bort | vänsterdra |

**Lapin** är det sätt Lapin alltid fungerat på och förblir standard: ingenting ändras förrän du väljer en annan. I de andra ritar en vänsterdragning som börjar på tom yta (eller på ett element som inte är markerat) ett markeringsområde i 3D-vyn, precis som i planer: dragen åt höger tar ett fönster (en heldragen kontur) de element vars hela synliga geometri ligger inuti det; dragen åt vänster tar en korsande ruta (streckad) varje element den vidrör. Blender-liknande tar alltid det rutan vidrör, oavsett åt vilket håll den dras. <kbd>Space</kbd> medan du drar gör om rutan till ett lasso. Tangenterna i tabellens kolumn *Markera* anger hur området förenas med markeringen: med <kbd>Ctrl</kbd> i Revit-liknande lägger det till, med <kbd>Shift</kbd> tar det bort; hållet utan tangent ersätter det. Att trycka på ett markerat element, hålla kvar ett ögonblick och dra flyttar det fortfarande, i varje stil. Bara det vyn visar räknas: ett element som är dolt, bortisolerat, bortskuret av en sektionsbox eller i en annan fas tas aldrig med, och en grupp eller sammanställning tas så som ett klick skulle ta den.

**Markera i planer, ritningar och 3D.** I Lapins egen stil lämnar <kbd>Shift</kbd> nedtryckt på tom yta markeringen som den är (bara ett vanligt klick på ingenting släpper den), och ett område (en ruta eller ett lasso) ritat med <kbd>Ctrl</kbd> (<kbd>⌘</kbd> på Mac) tar bort det som det möter ur markeringen, medan <kbd>Shift</kbd> lägger till i den; ett klick med <kbd>Ctrl</kbd> väljer fortfarande delen. Ett tryck som bara rör sig några få pixlar är ett klick på platsen där du tryckte, inte en ruta, och en ruta som inte fångar något släpper aldrig markeringen. I planer och ritningar tänds det element som ett klick skulle markera under markören och markören är en pekande hand; snäppmarkören visas bara där ett kommando frågar efter en punkt. <kbd>Esc</kbd> avslutar det som körs först (ett kommando, ett verktyg); utan något som körs stegar det uppåt ur en nedborrad markering, och rensar sedan markeringen. **Shift + klick och musstilen:** i Lapins egen stil, och i ArchiCAD-liknande, SketchUp-liknande, Blender-liknande och Rhino-liknande, lägger <kbd>Shift</kbd> + klick till elementet i markeringen (eller tar bort det igen om det var med), för såväl väggar och bjälklag som ritade former och texter, och upprepade klick fortsätter att lägga till. I Revit-liknande och AutoCAD-liknande är det <kbd>Ctrl</kbd> som lägger till och <kbd>Shift</kbd> som tar bort, som i de programmen; ett <kbd>Shift</kbd> + klick på något som inte är markerat ändrar ingenting där och statusraden säger så. I AutoCAD-liknande stil kan du också få ett vanligt klick att lägga till, som AutoCADs PICKADD gör: bocka i **Klick lägger till i markeringen** i **Arkiv → Inställningar → Mus och navigering** (av som standard, och bara AutoCAD-liknande stil läser den). Ett klick på ett element lägger då till det (att klicka på ett redan markerat behåller det), <kbd>Shift</kbd> + klick tar bort det, <kbd>Ctrl</kbd> + klick lägger fortfarande till, ett klick på tom yta rensar markeringen och en ruta ersätter den fortfarande. Välj den stil som passar dig i tabellen ovan.

**Dra flyttar ett element utan att markera det först.** I **Arkiv → Inställningar → Mus och navigering** bockar du i *Dra flyttar ett element utan att markera det först* (rapporter #275 och #313; av som standard, och alltid på i Revit-liknande stil) så markerar och flyttar ett tryck på ett omarkerat element följt av en dragning det i en enda gest, i en plan, sektion, fasad eller ritningsvy, precis som i Vectorworks. En fylld yta, en skraffering och en text räknas som elementet: tryck var som helst på dem. Ett tryck på tom yta ritar fortfarande markeringsfönstret; <kbd>Shift</kbd> och <kbd>Alt</kbd> behåller sin betydelse, så <kbd>Alt</kbd> + dra är fortfarande fönstret i Lapins egen stil; <kbd>Ctrl</kbd> eller <kbd>⌘</kbd> hållet medan du drar kopierar, precis som det gör för en markering; greppen på ett markerat element fungerar som tidigare, och likaså att markera först och sedan dra. Ett tryck som inte rör sig är ett vanligt klick. 3D-vyn påverkas inte.

![En korsande markering dragen över huset i 3D med Revit-liknande stil](shots/nav-3d-crossing.webp)

I planer, sektioner, fasader och ritningsblad väljer stilen vilken knapp som panorerar och vilka tangenter som lägger till i eller tar bort från markeringen; en vänsterdragning ritar fortfarande ett fönster eller en korsande ruta, och mittenknappen tryckt två gånger passar fortfarande in vyn (i 3D också, i Revit-liknande och AutoCAD-liknande). De övriga stilarna förutsätter en mus med tre knappar: på en styrplatta, utan mittenknapp, behåller du Lapins. Endast reglagen är lånade: namnen är enkla etiketter, och ingenting annat från de programmen härmas.

## Ändra i högra listen, Anslutningar på två flikar

Gruppen **Ändra** (Flytta, Kopiera, Rotera, Spegla, Mönster, Ta bort, Lås fast, **Skapa liknande**, Matcha egenskaper och resten) finns i den högra listen, se [Allmänna verktyg](#general-tools), och på fliken **Arkitektur**, som är den enda flik i menyfliksområdet som har den. Rita och Studio behåller sina egna Ändra-grupper (Rita: Skala, Mönster och Radera; Studio: Flytta 3D, Rotera 3D, Spegla 3D och sitt eget Mönster, som skapar solidens parametriska mönster). Panelen **Grupp** stannar på de flikar som har den. **Skapa liknande** fungerar på allt som ett verktyg placerar: den startar det verktyget inställt som det markerade elementet (en väggs eller pelares typ, en balks båge, en möbels sort och typ, en installationsnods roll, en sträckas system, en vägs mall, ett armeringsjärns form, en placerad dels del och värden, en lasts värde). Den är gråmarkerad tills markeringen är något den kan starta ifrån.

Gruppen **Anslutningar** (**Gera**, **Stumt**, **Växla**) är densamma på Arkitektur och Konstruktion och verkar på det som är markerat: hörnen på de markerade väggarna, balkarna och grundsulorna. Ståls egna **Gera** och **Passa in** förenar två stänger och stannar på fliken Stål.

Ett verktyg som tidigare var flera knappar är nu ett med ett val i kommandoradens list: **Vägg**, **Balk**, **Grundsula** och rums**avgränsningslinjen** har **Linje** / **Båge**; **Gångväg** har **Gångväg** / **Väg**; **Placera möbel** (Interiör) och **Placera nod** (Installationer) väljer sort av möbel eller nod. De gamla namnen (Svängd vägg, Väg, Soffa, Radiator…) fungerar fortfarande som snabbfack, poster i Mina verktyg, kortkommandon och i sparade gränssnitt: de startar samma verktyg redan inställt på det valet.

## Matcha egenskaper

**Ändra → Matcha egenskaper** (<kbd>MA</kbd>, eller `MATCHPROP` på kommandoraden som i AutoCAD; Revit kallar det Match Type) ger andra element det som ett element har. Markera elementet att kopiera ifrån, eller starta kommandot och klicka på det först; klicka sedan på varje element som ska ta över dess egenskaper. Elementet under markören tänds innan du klickar, i planer, sektioner och 3D. Varje klick är ett steg som **Ångra** tar tillbaka. **Tillämpa på markeringen** ger dem till varje annat markerat element på en gång. Tryck på <kbd>Enter</kbd> eller <kbd>Esc</kbd> när du är klar.

Kugghjulet i kommandoradens list listar det som förs över, och Lapin kommer ihåg ditt val: **Typ** (till ett element av samma klass), **Mått och inställningar** (höjd, förskjutningar, material, skärningsprioritet, en texts stil, en dörrs eller ett fönsters karmplacering och bröstning; till en annan klass bara de fält den också har), **Parametrar** (dina egna; en standarduppsättnings bara till samma klass), **Faser**, **Lager, färg och skraffering** (ritade former), **Grafik i vyer** (det som **Grafik i denna vy…** ställde in för den, i varje vy och i 3D; en vy där källan inte har något tar bort målets) och **Namn** (av från början). Var ett element står, dess form och dess GlobalId förs aldrig över. Ett fastlåst element tar ändå emot dem: en låsning håller ett element på plats, inte dess inställningar.

![Matcha egenskaper i plan: väggen det kopieras ifrån, väggen under markören tänd och det som förs över](shots/match-properties.webp)

För att ta bort en hel egenskapsuppsättning från ett element eller en typ använder du knappen namngiven efter uppsättningen under dess parametrar i **Egenskaper → Parametrar** (uppsättningens namn bredvid en papperskorg): varje parameter i den uppsättningen försvinner i ett ångra-steg.

## Parametrar beräknade med formler

En egen parameter som är ett tal, en längd, en area, en vinkel, ett ja/nej eller en text (inte ett urval) kan beräknas i stället för att skrivas in. I **Egenskaper → Parametrar** trycker du på knappen **Σ** före dess värde: värdet blir ett **formel**-fält. Skriv in formeln och tryck på <kbd>Enter</kbd> (eller lämna fältet) för att spara den. Under fältet visar Lapin vad formeln ger, *= 21*, eller varför den inte går att läsa; en formel som inte går att läsa sparas inte. Tryck på **Σ** igen för att gå tillbaka till ett värde: det senaste resultatet stannar kvar som värde.

![En Reglar-parameter beräknad från väggens längd och en Avstånd-parameter](shots/param-formula.webp)

En formel sparas som den skrivits och beräknas på nytt varje gång den efterfrågas, så den följer elementet: ändra väggens längd eller *Avstånd* så ändras *Reglar* med dem. Taggar, förteckningar och IFC-exporten läser resultatet. Vad en formel får använda:

- **Namn**: elementets andra parametrar och dess typs, samt elementets egna tal (*Höjd*, *Bredd*). Ett namn med mellanslag får skrivas utan dem: *Brandklass* eller *BrandKlass*. En parameter får använda en annan som är en formel.
- **Mängder**, när elementet har dem: *Length*, *Width*, *Height*, *GrossArea*, *NetArea*, *GrossVolume*, *NetVolume*.
- **Funktioner**: *min*, *max*, *round*, *floor*, *ceil*, *sqrt*, *sin*, *cos*, *tan*, *atan2*, *if* och *clamp*, med + − × ÷ och parenteser. Decimaler skrivs med punkt; argument åtskiljs med kommatecken eller semikolon.

**Namn och funktioner** under fältet listar de namn detta element erbjuder. En ja/nej-formel är ja när dess resultat är skilt från noll (*if(Height > 3, 1, 0)*).

![En formel som inte går att läsa talar om varför](shots/param-formula-error.webp)

Samma språk fungerar i den levande texten för [symboler och taggar](drafting.md), skrivet `{= attr.w * 2 | 0.00}`.

### Beräknade texter

En textparameters formel ger en text. Skriv den på något av två sätt:

- **En text med fält i klammerparenteser**, så som en tagg skriver dem: `{storey.code}.{Hall}.{Flat}.{number}` ger *K1.A.3.1* för ett rum numrerat 1 med parametrarna *Hall* = A och *Flat* = 3 på en våning vars *code* är K1. Det som står utanför klamrarna skrivs som det är.
- **Ett uttryck med texter**: texter inom citattecken (`"K"` eller `'K'`), sammanslagna med `&` (`storey.code & "." & number`) eller med *concat* (`concat(storey.code; "."; number)`).

Funktionerna för texter: *text(x; "00")* skriver ett tal som ett format anger (*7* → *07*; `"0.00"` två decimaler), *pad(x; 3)* fyller ut det till tre tecken med nollor framför, *upper*, *lower*, *trim*, *left(x; n)*, *right(x; n)* och *len*. Två texter jämförs som texter, oberoende av gemener/versaler: `if(storey.code == "K1"; "källare"; "övre")`. En formel given till en ny parameter utan slag gör den till en text när den ger en.

### Läsa andra element: våningen, projektet, värden, rummen

Ett namn kan läsa ett annat elements parameter eller fält, skrivet före en punkt:

- `storey.…` våningen som elementet står på (`storey.code`, `storey.name`, `storey.elevation`); `building.…` och `site.…` ovanför den;
- `project.…` projektets information (`project.number`, `project.client`) och dess egna parametrar;
- `type.…` elementets typ; `group.…` gruppen det ligger i; `assembly.…` helheten det är en del av;
- `host.…` en dörrs eller ett fönsters vägg (`host.FireRating`);
- `room.…` rummet elementet står i (en dörrs eller ett fönsters på dess insida); `fromRoom.…` och `toRoom.…` rummen på en dörrs ut- och insida (de byter sida när dörren vänds).

**Projektets egna parametrar är globala.** Lägg till dem i **Hantera → Projektinformation…**, under **Projektets egna parametrar** längst ner (en nyckel, en etikett, en typ och ett värde): vilket elements formel eller tagg som helst läser en sådan med enbart sin nyckel (`zone`), eller som `project.zone`.

Ingenting av detta lagras på elementet: det läses varje gång det efterfrågas. Ändra våningens *code* från K1 till K2 så säger varje rums formel, stämpel, tagg, förteckning och IFC-exporten K2 direkt. En formel som läser sig själv, direkt eller via andra, ger inget värde och talar om det.

![Ett rums index beräknat från dess vånings kod och dess egna parametrar](shots/param-scopes.webp)

### Parameterinspektören

Vilka namn kan ett element läsa? **Egenskaper → Parametrar → Parameterinspektör** listar varenda ett, med dess nuvarande värde: de fält varje element har (`{name}`, `{mark}`, `{type}`, `{class}`), dess attribut (ett rums `{number}`, en väggs `{height}`), vad dess modul räknar ut (ett rums `{finish.floor}`), dess mängder, dess egna parametrar, standard-IFC-egenskaperna för dess klass, projektets parametrar efter nyckel, och sedan, grupp för grupp, det den läser via sin våning, byggnad, tomt, projektet, sin typ, grupp, sammanställning, värd och rum (`{storey.code}`, `{project.number}`, `{room.name}`, `{host.FireRating}`…). Skriv i **Sök bland fälten** för att begränsa listan; håll pekaren över ett fält för vad det är. Klicka på ett för att kopiera det och klistra sedan in det i en tagg, ett ritningshuvud, en symbols text eller en formel.

![Parameterinspektören för ett rum: dess egna fält, sedan dess vånings och projektets](shots/fields-inspector.webp)

Medan en formel är öppen öppnar knappen **{ }** bredvid den (**Infoga fält…**) samma lista under den: ett klick lägger in fältet där markören står, `{storey.code}` i en text med fält, det rena namnet (`storey.code`, *FireRating*) i ett uttryck. En mängd läses bara av formler: i en text hamnar den som `{= NetArea}`.

## Kortkommandon

**Verktyg → Kortkommandon…** (<kbd>KS</kbd>; även i **?**-menyn) listar varje kommando som tangentbordet når, efter flik. Varje rad visar kommandots kortkommandon.

![Kortkommandon, sökta på "wall"](shots/shortcuts-dialog.webp)

- **Sök** efter ett kommandos namn eller efter en tangent.
- **+** lägger till ett kortkommando: tryck på en kombination (<kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>W</kbd>, <kbd>F4</kbd>), eller skriv upp till tre bokstäver och tryck på <kbd>Enter</kbd>. <kbd>Esc</kbd> avbryter.
- Om ett annat kommando redan har kortkommandot säger Lapin vilket. **Tilldela om** tar det från det kommandot, **Behåll båda** lämnar det till båda (det första i listan vinner), **Avbryt** ändrar ingenting.
- **×** tar bort ett kortkommando. Pilen i slutet av en rad ställer tillbaka det kommandot som förinställningen har det, och **Återställ alla** gör det för varje kommando.
- **Förinställning** väljer den uppsättning du utgår från: **Revit-stil** (standard: Revits vanliga bokstäver, där Lapin har kommandot) eller **Lapin klassisk** (Lapins egna bokstäver från tidigare).
- **ArchiCAD-liknande** är en tredje förinställning: ArchiCADs standardtangenter där Lapin har kommandot. <kbd>Ctrl</kbd> <kbd>D</kbd> flyttar, <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>D</kbd> kopierar, <kbd>Ctrl</kbd> <kbd>E</kbd> roterar och <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>E</kbd> roterar en kopia (som i varje förinställning); <kbd>Ctrl</kbd> <kbd>M</kbd> speglar, <kbd>Ctrl</kbd> <kbd>H</kbd> sträcker, <kbd>Ctrl</kbd> <kbd>U</kbd> är Mönster (ArchiCADs Multiply), <kbd>Ctrl</kbd> <kbd>G</kbd> och <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>G</kbd> grupperar och upplöser grupp, <kbd>Alt</kbd> <kbd>C</kbd> är Välj & skapa liknande och <kbd>Ctrl</kbd> <kbd>Alt</kbd> <kbd>C</kbd> Matcha egenskaper (ArchiCADs hämta och injicera parametrar), <kbd>Ctrl</kbd> <kbd>'</kbd> zoomar till allt, <kbd>Ctrl</kbd> <kbd>L</kbd> öppnar Lager, <kbd>F2</kbd> visar planen och <kbd>F3</kbd> 3D-vyn. I denna förinställning öppnar därför <kbd>F2</kbd> och <kbd>F3</kbd> inte längre kommandohistoriken eller växlar objektsnäppet (knappen SNAP under vyn och **Kommandon…** gör det fortfarande). ArchiCAD ger som standard inga bokstäver till sina verktyg, så verktygen behåller Lapins (<kbd>WA</kbd>, <kbd>DR</kbd>…). Omappsatt behålls, så som Lapin har dem: Ändra storlek (<kbd>Ctrl</kbd> <kbd>K</kbd> förblir **Kommandon…**), föregående zoom (<kbd>Ctrl</kbd> <kbd>[</kbd> förblir ritordningens), zooma till markering, upprepa senaste kommando (<kbd>Ctrl</kbd> <kbd>B</kbd> förblir utforskarens hopfällning), samt de kommandon Lapin inte har (Elevate, Split med flera). I webbläsarversionen kan webbläsaren behålla några av dessa tangenter (<kbd>Ctrl</kbd> <kbd>L</kbd>, <kbd>Ctrl</kbd> <kbd>H</kbd>, <kbd>Ctrl</kbd> <kbd>U</kbd>) för sig själv; skrivbordsappen har dem alla.
- **Exportera…** skriver dina kortkommandon till en fil, och **Importera…** läser in en, för en annan dator eller en kollega.

Verktygstips, menyer och kommandopaletten (<kbd>Ctrl</kbd> <kbd>K</kbd>) visar alltid kortkommandona så som de är just nu.

### Funktionstangenter

Funktionstangenterna följer AutoCAD och BricsCAD där Lapin har samma funktion; var och en är ett kommando som de andra, så den kan ändras här:

| Tangent | Kommando |
| --- | --- |
| <kbd>F1</kbd> | Hjälp: Fråga Lapin |
| <kbd>F2</kbd> | Kommandorad: Kommandohistorik |
| <kbd>F3</kbd> | Objektsnäpp på och av |
| <kbd>F4</kbd> | Infogningsankare: nästa (<kbd>Shift</kbd> <kbd>F4</kbd>: föregående) |
| <kbd>F6</kbd> | Tillfällig referenspunkt vid markören |
| <kbd>F7</kbd> | Rutnät |
| <kbd>F8</kbd> | Orto |
| <kbd>F9</kbd> | Endast rutnät: endast rutnätets axlar, skärningar och ändar snäpper (knappen GRID under vyn) |
| <kbd>F10</kbd> | Polär spårning |
| <kbd>F12</kbd> | Dynamisk inmatning (<kbd>Shift</kbd> <kbd>F12</kbd>: Quad) |

<kbd>F5</kbd> (isometriskt plan) och <kbd>F11</kbd> (objektsnäppspårning på och av) är lediga: Lapin har inga isometriska ritplan, och dess spårningsguider är alltid på.

### Bokstäver och kommandoraden

Det finns två sätt att skriva ett kommando. **Bokstäver** som <kbd>WA</kbd> fungerar när inget fält har fokus och kommandoraden är tom: skriv dem över vyn. Kommandot körs direkt. När ett kommandoradskommando börjar med samma bokstäver (<kbd>DI</kbd> och <kbd>DIMADD</kbd>) väntar Lapin ett ögonblick: fortsätt skriva för det längre kommandot, eller tryck på <kbd>Enter</kbd> eller <kbd>Space</kbd> för att köra det kortare nu. Medan ett kommando frågar efter en punkt eller ett värde går bokstäver och siffror dit. **Kommandoradskommandon** som <kbd>L</kbd>, <kbd>M</kbd> eller <kbd>TRIM</kbd> följda av <kbd>Enter</kbd> fungerar i varje förinställning. <kbd>Esc</kbd> avbryter alltid.

Medan du skriver öppnas en lista ovanför kommandoraden med vad ordet kan vara: varje rad visar namnet, vad det gör, ordet som skriver det (<kbd>LINE</kbd>, <kbd>L</kbd>, <kbd>WA</kbd>) och dess tangenter, samt fliken eller delen av Lapin det kommer ifrån. Bästa träffen kommer först: ett ord som är exakt ett alias, ett kortkommando eller namnet; sedan namn och alias som börjar med det; sedan namn som innehåller det; sedan beskrivningar och flikar. Kommandon du körde nyligen kommer först bland likvärdiga. Listan täcker kommandoradskommandona, varje verktyg i menyfliksområdet (ett verktyg du dolde från menyfliksområdet hittas fortfarande) och appens kommandon, vart och ett en gång. Tryck på <kbd>↑</kbd> eller <kbd>↓</kbd> för att välja en rad, <kbd>Tab</kbd> för att skriva in dess ord i raden, <kbd>Enter</kbd> för att köra den valda raden, eller klicka på en rad. **Ingenting körs från ett ofullständigt ord på egen hand**: <kbd>Enter</kbd> utan någon rad vald kör exakt det du skrivit, som tidigare. Det ordet kan också vara ett kommandos hela namn så som listan visar det på gränssnittets språk: på italienska kör *testo* och <kbd>Enter</kbd> **Testo** (Text), precis som att välja dess rad gör. Medan ett kommando frågar efter en punkt eller ett värde hålls listan stängd. Klicka på prompten (eller tryck på <kbd>`</kbd>) så listar den tomma raden de kommandon du körde senast och, med något markerat, det som markeringen erbjuder.

Raden kommer ihåg de senaste 50 kommandon du körde, ett av varje, åt dig på denna dator (webbversionen också, i webbläsarens lagring). När raden fått all inmatning (<kbd>`</kbd>) stegar <kbd>↑</kbd> och <kbd>↓</kbd> på en tom rad igenom dem så som AutoCAD gör och lägger vart och ett i raden att köra med <kbd>Enter</kbd>. Under en 2D-vy visar loggen ovanför prompten kommandon, frågor och meddelanden; dra i greppet på dess övre kant för att göra den högre (upp till omkring 40 % av fönstret) eller lägre (minst en rad), dubbelklicka på greppet för standardens två rader, eller fokusera den och använd <kbd>↑</kbd> och <kbd>↓</kbd> (<kbd>Home</kbd>, <kbd>End</kbd>). Höjden behålls mellan sessioner. Enradskommandoraden i lägena Kompakt och Fokus har förslagen och historiken men ingen logg.

När de två krockar väljer du hur de delar på tangentbordet:

- **Bokstavskortkommandon (Revit-stil)**, i denna dialog och i **Inställningar → Tangentbord och kommandon**, är på som standard. Stäng av den för att bara behålla kommandoraden: varje bokstav du skriver går dit, och <kbd>Enter</kbd> eller <kbd>Space</kbd> kör ett kommando, ett eget alias eller, när texten inte är någotdera, det kommando vars bokstäver det är (<kbd>WA</kbd> <kbd>Enter</kbd> startar fortfarande väggen). Tangentkombinationer (<kbd>Ctrl</kbd> + en tangent, funktionstangenterna, <kbd>Delete</kbd>) och snabbverktygens siffertangenter fortsätter att fungera.
- Tangenten <kbd>`</kbd> (den till vänster om <kbd>1</kbd>, hittad efter sin plats på varje layout, och ett kortkommando som de övriga: **Kommandorad: ta all inmatning**) ger kommandoraden all tangentbordsinmatning, oavsett om bokstäverna är på eller av. Kommandoraden får en kontur och säger så; inga bokstäver startar något verktyg, ingen siffra väljer något snabbverktyg. <kbd>Enter</kbd> kör det du skrev och ger tillbaka inmatningen, såvida inte ett kommando då frågar efter en punkt eller ett värde: läget stannar tills det kommandot avslutas. <kbd>Esc</kbd> eller samma tangent lämnar det.

### Kommandoalias

Sidan **Kommandoalias** i dialogen håller egna namn på kommandon. Skriv 1 till 12 bokstäver eller siffror (den första en bokstav), hitta kommandot i listan (ett kommandoradskommando som <kbd>LINE</kbd>, eller valfritt menyfliksområdes- eller appkommando) och tryck på **Lägg till alias**. Skriv aliaset på kommandoraden och tryck på <kbd>Enter</kbd> eller <kbd>Space</kbd>. Dina egna kommer före de inbyggda namnen. Sidan säger vad ett alias ersätter: ett inbyggt kommandoradsnamn, ett kortkommando med samma bokstäver eller ett kortkommando det får att vänta (med bokstäverna på väntar ett kortkommando som är ett alias, eller början på ett, ett ögonblick så att du kan skriva vidare och trycka på <kbd>Enter</kbd>). Alias sparas med dina kortkommandon, även i **Exportera…** och **Importera…**.

![Kommandoalias, med vad ett alias skuggar](shots/shortcuts-aliases.webp)

### Standardkortkommandon

Detta är de Revit-liknande kortkommandona, så som Lapin har dem nu:

<!-- shortcuts -->

Siffertangenterna <kbd>1</kbd>–<kbd>9</kbd> väljer snabbverktygen.

Ytterligare fyra ligger på Ändra-verktygen i båda förinställningarna: <kbd>Ctrl</kbd> <kbd>D</kbd> drar (Flytta), <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>D</kbd> drar en kopia (Kopiera), <kbd>Ctrl</kbd> <kbd>E</kbd> roterar (Rotera) och <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>E</kbd> roterar en kopia (**Rotera en kopia**, samma med Kopiera redan på). Flytta och Kopiera växlar mellan varandra medan de körs: skriv <kbd>C</kbd> och <kbd>Enter</kbd> vid baspunkten eller den andra punkten, så talar remsan över vyn om vilket läge som är på, så att en flytt startad med <kbd>Ctrl</kbd> <kbd>D</kbd> fortfarande kan lämna originalet där det var. På Mac tar <kbd>⌘</kbd> platsen för <kbd>Ctrl</kbd>. Ändra dem som vilket annat kortkommando som helst.

### Andra tangentbordslayouter

Kortkommandon följer ditt tangentbords layout, så som systemet har den: en bokstav är den som är tryckt på tangenten. På ett tyskt, schweiziskt eller tjeckiskt tangentbord (QWERTZ) ångrar <kbd>Ctrl</kbd> <kbd>Z</kbd> och gör <kbd>Ctrl</kbd> <kbd>Y</kbd> om, och på ett franskt tangentbord (AZERTY) ligger <kbd>Ctrl</kbd> <kbd>A</kbd>, <kbd>Ctrl</kbd> <kbd>W</kbd> och de övriga där deras bokstäver sitter; inskrivna bokstäver som <kbd>WA</kbd> har alltid gjort det. På en layout utan latinska bokstäver (rysk, grekisk, bulgarisk…) tar ett kortkommando den tangent där ett QWERTY-tangentbord har sin bokstav, precis som andra program gör. Två undantag går efter tangentens plats: kommandoradens tangent <kbd>`</kbd> och vandringens tangenter i 3D. På Mac skriver <kbd>⌥</kbd> andra tecken (<kbd>⌥</kbd> <kbd>B</kbd> skriver ∫); skrivbordsappen tar då tangentens plats på ett QWERTY-tangentbord, så med QWERTZ byts <kbd>⌥</kbd> <kbd>Z</kbd> och <kbd>⌥</kbd> <kbd>Y</kbd> där (Lapin i Chrome eller Edge läser layouten och har inget sådant undantag). Om något av dessa kortkommandon hamnar på en obekväm tangent ger du det en annan i denna dialog.

## Flytta en dialog

Varje dialog flyttas i sin titelrad, precis som ett fönster gör: tryck på titeln och dra, med musen eller ett finger. Den stannar inuti fönstret, öppnas igen där du lämnade den så länge programmet är öppet, och ett dubbelklick på titeln lägger den i mitten igen. På så sätt kan du flytta undan en dialog från den del av modellen du arbetar med, eller titta på modellen bakom den.

## Snabbreglage i statusraden

Till höger i statusraden visar två knappar vad den öppna vyn använder och växlar det utan någon dialog. Var och en öppnar en liten lista ovanför raden; piltangenterna flyttar i den, **Enter** eller **Space** väljer, **Esc** stänger.

- **Lager: Alla** (eller *3/5* när några är dolda) listar ritlagren. Bocka i ett lager för att visa det, avmarkera det för att dölja det, eller tryck på **Gör aktuellt** för att lägga nya former på det. **Lager…** öppnar den fullständiga Lager-dialogen.
- **Grafiska åsidosättanden: Inga** namnger vyns grafik: den delade uppsättning den använder, *Egen* när vyn åsidosätter saker själv, eller *Inga*. Dess lista har två grupper: **Vystil** (efter disciplin, eller en av projektets stilar) och **Grafikuppsättning** (vyns egen, eller en uppsättning delad av flera vyer). **Synlighet / Grafik…** och **Vystilar…** öppnar de fullständiga dialogerna; vyns filter redigeras där. Varje val är ett ångra-steg.

I ett smalt fönster kortas knapparna ner till sin ikon och sitt värde, sedan till sin ikon; verktygstipset säger resten. **Vy → Gränssnitt… → Statusrad** visar eller döljer var och en (båda visas från början); den sparas åt dig och beror inte på förinställningarna. Designalternativ kommer att ansluta sig till dem när de finns.

På hebreiska speglas gränssnittet: projektutforskaren och egenskapspanelen byter sida och text, menyer och dialoger läses från höger till vänster, medan vyer, ritningar, siffror och kommandoraden förblir vänster till höger; att välja ett annat språk återställer den vanliga layouten direkt.
