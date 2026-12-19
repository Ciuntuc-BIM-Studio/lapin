---
title: Dele
order: 87
summary: Dele-editoren laver en del ud fra skitser og legemer styret af navngivne parametre og formler; hvert objekt af delen følger med, og Biblioteket gemmer delene til genbrug.
---

<!-- video studio-parts -->

## Hvad en del er

En **del** er et Studio-objekt med en definition bag sig: skitser, legemerne trukket ud fra dem, de trin der er udført på dem (afrundinger, skaller…) og **parametre**, der styrer det hele. En del placeres så mange gange, du har brug for, og hvert objekt beholder sine egne parameterværdier. Revit kalder det en familie og Inventor en part med iParts; her er det én ting, der redigeres i **Dele-editoren**.

**Familier er dele.** Et projekt gemt med familier åbner med de samme objekter som dele, med samme navne, værdier og id'er. **Studio → Dele…** styrer dem (siden Familier beskriver det).

## Lav en del, trin for trin

En plade med et aflangt hul (en not) og et rundt hul, hvor notens længde er en parameter.

1. **Start.** Åbn **Bibliotek** i projektbrowseren, vælg **Dele** og tryk på **Ny del**. Dele-editoren åbner på den nye del. Delen starter som en kasse med parametrene **W** (bredde), **D** (dybde) og **H** (højde); kassen er dens styrende legeme, en blå reference til at lave plader ud fra (se [Plader fra et styrende legeme](#plader-fra-et-styrende-legeme)). Intet placeres i din model: delen redigeres på et midlertidigt objekt, der forsvinder, når du afslutter.

   ![Dele-editoren på en ny del: browseren til venstre, Parametre til højre, værktøjerne over visningen](shots/parts-editor-empty.webp)

2. **Skitse.** Tryk på **Skitse** på bjælken, vælg et plan (og, hvis du vil, hvor langt skitsen står fra det) og tryk på **+ Skitse**. Kameraet drejer vinkelret ind mod planet. Tegn med Tegning-værktøjerne på bjælken: et **Rektangel** og en **Cirkel** inden i det.

3. **Navngiv et mål.** Vælg et målværktøj, vælg rektanglets bundside, tryk på Enter og skriv `Slot = 400`. Delen har nu en parameter **Slot** på 400 mm, og målet er bundet til den: ændr parameteren, og skitsen følger med. Navnet er den nøgle, der bruges i formler.

   ![Et mål indtastet som Slot = 400 i delens skitse](shots/studio-part-sketch-named.webp)

   ![Den samme skitse med målet oprettet: delen har en parameter Slot](shots/studio-part-sketch-named-done.webp)

4. **Afslut skitsen** med **Esc** (eller **Afslut skitse** på dens bjælke). Du er tilbage i editoren.

5. **Ekstrudér.** Tryk på **Ekstrudér**, skriv en dybde (`50 mm`, eller en formel som `=Slot / 8`) og tryk på **Tilføj**. Cirklen inde i omridset bliver et **hul**: lad **Huller fra indre omrids** være slået til. Pladen er delen nu, så fjern startkassen (det styrende legeme) med **×** på dens række i browseren (en del beholder mindst ét legeme).

   ![Formularen Ekstrudér: skitsen, Ny, dybden](shots/parts-editor-extrude.webp)

6. **Skær.** Lav en anden skitse på et andet plan, tegn et rektangel, og **Ekstrudér** det med **Handling: Skær**: det fjerner sin form fra det første legeme. **Begge veje fra skitsen** skærer til begge sider af skitsens plan.

   ![Formularen Skær, og udskæringen i delen](shots/parts-editor-cut.webp)

   ![Delen med udskæringen udført](shots/studio-part-cut.webp)

7. **Formler.** Under **Parametre** trykker du på **+ Parameter** og skriver `Slot / 2` i den nye rækkes kolonne **Formel**. Parameteren er afledt: dens værdi beregnes ved hver forespørgsel.

   ![Parametre: Slot, og en parameter beregnet ud fra den](shots/studio-part-params-formula.webp)

8. **Afslut.** Tryk på **Afslut del** (eller Tab, eller Esc). Delen ligger i Biblioteket, klar til at blive placeret.

## Særlige former

En del er ikke kun kasser og ekstruderinger. En skitse kan have en fri kurve, en ekstrudering kan skråne ind eller dreje, et sweep kan stige som en trappehåndliste, og et legeme kan formes i hånden som ler. Alt sammen følger stadig delens parametre.

### Et frit omrids med Spline

En nyreformet bordplade, 40 mm tyk, hvor ét af dens mål er en parameter.

1. I Dele-editoren trykker du på **Skitse**, vælger planet og trykker på **+ Skitse**. På skitsens bjælke vælger du **Spline** (eller **Tegning → Spline**, eller skriv `SPL`).
2. Klik på de punkter, kurven skal gå igennem, ét efter ét. Kurven går glat gennem hvert punkt. <kbd>U</kbd> tager det sidste punkt tilbage, <kbd>C</kbd> lukker kurven til et omrids (tre punkter eller flere), <kbd>Enter</kbd> lader den være åben.
3. Vælg målværktøjet, vælg to af dens punkter og skriv `Span = 730`: delen har en parameter **Span**, og målet holder fast. Træk et punkt bagefter: kurven følger med, og målet bliver.

   ![En lukket spline i en dels skitse, to af dens punkter målsat som Span](shots/parts-shapes-spline.webp)

4. Afslut skitsen og **Ekstrudér** den. En lukket spline er et omrids som alle andre, så den kan have huller indeni.

   ![Splinen ekstruderet 40 mm: en bordplade](shots/parts-shapes-spline-body.webp)

En splines punkter tager bindinger og mål; kurven imellem dem gør ikke. **Ellipse** findes på samme bjælke: dens centrum og enderne af dens to halvakser tager bindinger, og halvakserne tager mål.

### Konicitet og vridning

En firkantet søjle, der drejer 90 grader over sin højde og bliver lidt slankere mod toppen.

1. Tegn kvadratet i en skitse og tryk på **Ekstrudér**.
2. Skriv dybden, åbn **Mere** og udfyld **Konicitet (°)** og **Vridning (°)**. Konicitet hælder siderne ind med den vinkel (en negativ vinkel hælder dem ud). Vridning drejer snittet med den vinkel ved den fjerneste ende omkring dets midte. Begge tager en værdi eller en formel som `=A`.

   ![Ekstrudér med Konicitet og Vridning under Mere](shots/parts-shapes-twist-form.webp)

3. Tryk på **Tilføj**.

   ![Den vredne søjle](shots/parts-shapes-twist.webp)

### En spiralhåndliste

En cirkel, der stiger, med en rund håndliste langs den.

1. Skitser en cirkel på topplanet til stien, og en anden skitse på frontplanet med en lille cirkel, hvor stien starter (håndlistens snit).
2. Tryk på **Sweep**, vælg den lille cirkel som **Skitse** og den store som **Stiskitse**.
3. Under **Mere** skriver du **Stigning** `=H` (hvor langt stien stiger) og **Omgange** `3`. En cirkel, der stiger, er en spiral. **Vridning** drejer snittet langs stien, og **Størrelse ved enden** gør det større eller mindre mod enden. **Sti: Punkter i rummet** tager en sti angivet som punkter i stedet for en skitse.

   ![Sweep med Stigning og Omgange under Mere](shots/parts-shapes-spiral-form.webp)

   ![Delen placeret i modellen: en spiralhåndliste](shots/parts-shapes-spiral.webp)

### Et frit formet legeme

En pude, der forbliver lige så bred og dyb, som delen siger, hævet i midten.

1. Tryk på **Fri form**. **Start fra** en **Kasse** (også en **Cylinder**, et **Plan** med en tykkelse eller **Et legeme i modellen**). Målene starter som `=W`, `=D` og `=H`: legemet følger delens bredde, dybde og højde. Her er højden `=H / 6`.

   ![Formularen Fri form](shots/parts-shapes-free-form.webp)

2. Tryk på **Tilføj og form**. Buret åbner over legemet, som for et SubD-legeme (siden Studio fortæller om burets værktøjer). Vælg et punkt.
3. I bjælkens **X**, **Y** og **Z** skriver du en længde eller en formel af parametrene: `=H / 2` i **Z** løfter midten af oversiden til halvdelen af højden, uanset delens størrelse. Det glatte legeme følger sit bur løst: et punkt flyttet alene flytter overfladen under det mindre end halvt så meget, så flyt det et godt stykke forbi der, hvor du vil have overfladen (eller flyt flere punkter sammen) for en form, der ses. En koordinat holdt af en formel siger det og flyttes ikke ved træk. **Symmetri** former den ene halvdel, og den anden følger med; **Niveau** siger, hvor glat legemet er; **Tykkelse** giver en åben overflade et legeme.

   ![Buret for en pude, dets toppunkt holdt af =H / 2](shots/parts-shapes-free-cage.webp)

4. Tryk på **Færdig**. Ændr **Bredde** i Parametre, eller bredden på ét placeret objekt: hele formen strækkes, mens det fastholdte punkt bliver på sin formel. **Redigér form** under legemet i browseren går tilbage til buret.

   ![Den samme pude placeret to gange, den ene 1,6 m bred](shots/parts-shapes-free-wide.webp)

Knappen **Lav en del** på kortet for et SubD-legeme (siden Studio) gør det samme ud fra et legeme, du allerede har formet i modellen.

## Dele-editoren

Markér et Studio-legeme eller en placeret del i 3D og gør én af disse ting: tryk på **Tab**, **dobbeltklik** på den, eller brug **Dele-editor** under **Studio → Dele** eller i dens Egenskaber. **Ny del** og **Åbn i Dele-editor** i Biblioteket åbner den også, uden noget objekt valgt.

![Et bord i modellen, markeret](shots/studio-part-model.webp)

![Dele-editoren: browseren til venstre, værktøjerne og delen over visningen, Parametre til højre](shots/studio-part-edit.webp)

- **Browseren** tager projektbrowserens plads til venstre (næste afsnit).
- **Parametre** tager egenskabernes plads til højre: **Navn | Værdi | Formel**, som Revits Family Types.
- **Bjælken** over 3D-visningen har delens navn (omdøb den der), **Vis model**, **Gem i bibliotek** og **Afslut del**, og under dem værktøjerne.

Resten af modellen dæmpes og kan ikke markeres, men du kan fange til den; **Vis model** slår den helt fra (den starter slået fra for en del åbnet fra Biblioteket). Hver ændring er ét fortryd-trin. For at forlade trykker du på **Afslut del**, **Tab** eller **Esc**. Tab gør intet særligt, mens et tekstfelt har fokus, mens en dialog er åben, eller mens et værktøj kører.

### Værktøjerne

| Værktøj | Hvad det gør |
|---|---|
| **Skitse** | En skitse på et plan i delens origo, med en valgfri forskydning (en længde eller `=formel`). |
| **Ekstrudér**, **Drej**, **Sweep**, **Overgangsform** | Et legeme ud fra en skitse: langs en dybde (eller begge veje), omkring en akse med en vinkel, langs en stiskitse eller gennem flere skitser. Hver har **Handling**: **Ny**, **Foren** (samle det med legemet før det, eller det du vælger), **Skær** (trække det fra dem) eller **Fællesmængde** (beholde kun det, det deler med det). **Huller fra indre omrids** gør hvert lukket omrids inde i legemets eget til et hul, også ét tegnet senere. Et legeme kan have sit eget **Materiale**. |
| **Afrund kant**, **Affas kant**, **Skub/Træk**, **Skal**, **Spejl**, **Række** | Studios 3D-værktøjer. I Dele-editoren bliver det, de laver, et **trin i delen**, så hvert objekt af delen har det, og det følger parametrene. |
| **Plade fra flade**, **Lodret plade**, **Vandret plade**, **Frontplade** | Plader lavet ud fra fladerne på det styrende legeme: se [Plader fra et styrende legeme](#plader-fra-et-styrende-legeme). |

Dybde, vinkel og forskydninger accepterer en værdi i projektets enhed eller en formel af parametrene.

**De samme kommandoer som i modellen.** EXTRUDE, REVOLVE, SWEEP og LOFT, indtastet eller fra fanen Studio, spørger i Dele-editoren om det samme, som de spørger om i modellen, og laver et legeme i delen. Åbn en skitse i delen, tegn den lukkede profil, og kør kommandoen: vælg profilen, og skriv derefter dybden (eller vælg aksen, stien, de andre skitser). Skitsen afsluttes for dig, og legemet tilføjes i ét fortryd-trin. Uden en skitse åben beder kommandoen om en af delens skitser ved dens navn (**S1**, **S2**…). Skriv **NEW**, **J** (**Join**), **CUT** eller **INT** (**Intersect**) ved enhver prompt for at vælge handlingen; den starter som New. En drejning kan dreje om skitsens egen **U**- eller **V**-akse, et sweep løbe langs en anden af delens skitser, og en overgangsform gå gennem delens andre skitser i rækkefølge. De booleske operationer gør det samme ved delens legemer: klik på et legeme i 3D-visningen, og derefter får **SUBTRACT**, **UNION** eller **INTERSECT** (eller **BooleanDifference**, **BooleanUnion**, **BooleanIntersection**) det til at skære, forene eller danne fællesmængde med legemet før det, ligesom et legeme i modellen. Et legeme får samme størrelse, uanset hvilken vej det blev lavet.

![Dele-editoren: en profil tegnet på delens skitse, EXTRUDE på kommandolinjen med sine nøgleord New/Join/Cut/Intersect](shots/parts-editor-commands.webp)

### Browseren

![Browseren: origo, legemer med deres skitser, trin](shots/studio-part-tree.webp)

- **Origo**: delens tre planer, top (xy), front (xz) og højre (yz). Peg på ét for at se det i 3D, eller klik på det for at holde det vist.
- **Legemer**, i rækkefølge, hvert med sin skitse under sig. Knapperne på et legeme ændrer det (handling, dybde, materiale, navn), flytter det tidligere eller senere eller fjerner det. Et legeme, der kun laves, når en betingelse er opfyldt, viser det (*lavet når HasShelf*) og er nedtonet, mens det er slået fra. Klik på en skitse for at tegne i den igen; ved siden af den er dens forskydning, omdøb og fjern. Klik på et legemes navn, eller på selve legemet i 3D-visningen, for at markere det alene: det lyser op i visningen, og dets række markeres; klik på det igen for at gå tilbage til hele delen. (I en plan eller et snit er delen én tegning: legemer vælges i 3D eller i browseren.)
- **Trin**: hvad 3D-værktøjerne har gjort. Slå ét fra eller til, flyt eller fjern det; dets tal redigeres på dets række.
- **Elementer**: hvad delen indeholder (nedenfor).

## Parametre

![Parametre: grupper, en værdi, en afledt parameter med sin formel](shots/studio-part-params.webp)

Hver række har et **Navn** (etiketten og, ved siden af den, nøglen brugt i formler), en **Værdi** og en **Formel**.

- **Værdi** er delens egen værdi, som hvert objekt starter med. Skriv et tal (en længde i projektets enhed, eller med en enhed: `1600`, `1.6m`).
- **Formel** gør parameteren **afledt**: skriv en formel af de andre parametre (`W / 2`), og værdien beregnes ved hver forespørgsel og gemmes aldrig. Tøm formlen for at fjerne den.
- `Slot = 400` indtastet i et skitses mål opretter parameteren og binder målet til den, som i trinene ovenfor.
- Menuen **⋯** på en række åbner resten: **Instans** (hvert objekt kan have sin egen værdi) eller type (delens værdi for alle), **Offentliggjort** (vises i objektets Egenskaber i modellen), **Mål som** (nedenfor), nøglen, etiketten, beskrivelsen, gruppen, minimum og maksimum, art og enhed, **Flyt op**, **Flyt ned** og **Slet**. Motoren afviser en **Slet**, så længe en formel eller et mål stadig bruger parameteren, og siger hvor.
- **+ Parameter** tilføjer én af den art, der står ved siden af: længde, tal, vinkel, ja/nej, tekst eller heltal. **IFC-klasse** over rækkerne er, hvad delen er i IFC; en ændring når også de objekter, der allerede er placeret.

**Et enkelt objekts værdier** redigeres ikke her: markér objektet i modellen, og indstil dem i Egenskaber (næste afsnit). Når det objekt, der redigeres, har en egen værdi, viser dets række *her* og værdien, med et × til at lade det følge delen igen.

### Størrelser

En **størrelse** er et navngivet sæt værdier (Revits family types, Inventors iPart-rækker). Over rækkerne vælger **Størrelse**, hvad kolonnen Værdi viser og redigerer: **Standarder** (delens egne værdier) eller en størrelse, hvis værdier kolonnen derefter redigerer. **+** tilføjer en størrelse ud fra de aktuelle værdier, og blyanten og skraldespanden omdøber og sletter den. Tabelknappen viser alle størrelsers værdier side om side, så de kan redigeres der. Et placeret objekt vælger sin størrelse med listen **Størrelse** i sine Egenskaber (og i bjælken under placering); det overtager størrelsens værdier, og objektets egne værdier går forud for størrelsens.

## Prøv (Flex)

**Prøv** (kontakten øverst i Parametre) lader dig afprøve værdier uden at ændre delen. Mens den er slået til, beder en ændring af en værdi kun motoren om en **forhåndsvisning**: delen med de værdier tegnes som et stiplet **spøgelse** hen over delen i 3D, med sit **volumen** under tabellen. En værdi, der ikke giver en del (en dybde, der ikke er positiv, en formel der fejler), viser motorens årsag i stedet for et spøgelse.

**Behold** gør de afprøvede værdier til delens nye standarder i ét fortryd-trin. **Sæt tilbage** glemmer dem; at slå Prøv fra gør det samme.

![Prøv: Bredde ændret til 2 m, spøgelset tegnet stiplet hen over bordet, volumenet under tabellen](shots/studio-part-flex.webp)


## I modellen: de offentliggjorte parametre

Tilbage i modellen viser en placeret dels Egenskaber **kun dens offentliggjorte parametre**. En instansparameter er et felt, der kan redigeres for dette objekt (et tomt felt er delens værdi); en typeparameter er skrivebeskyttet med et *type*-mærke; en afledt er skrivebeskyttet med et *formel*-mærke og sin formel, når du holder musen over den. **Dele-editor (Tab)**, i sektionen **Del** øverst i Egenskaber, går ind i editoren, hvor resten sættes op. Med flere objekter af en del markeret sættes en værdi på dem alle. Hvis delen har størrelser, vælger en **Størrelse**-liste der én for objektet.

## En dels værdier i skemaer, filtre og overslaget

En placeret dels **offentliggjorte parametre**, også de afledte, er felter på elementet, navngivet med deres nøgler: en kolonne **L** i et feltskema lister hver placeret dels længde, **N** dens afledte antal stolper, en formelkolonne `= L * N` regner dem ud, en filterregel *L er større end 10* tager de længere, og et mærke eller en levende tekst skriver `{L}` (i projektets enhed). De beregnes ved hver forespørgsel ud fra delen og objektets egne værdier, så et skema straks følger en værdi, du ændrer; intet gemmes på elementet. I feltvælgeren findes de under **Dens parametre**, i sættet `Lapin_PartParameters` (`Lapin_PartParameters.L` navngiver én, når et andet felt har samme navn). En ikke-offentliggjort parameter er ikke et felt.

En parameter mærket **Mål som** i sin rækkemenu er også en **mængde** på den placerede del, i Lapins eget sæt `Lapin_PartQuantities` (`Lapin_PartQuantities.L` i et skema, mængdernes gruppe i feltvælgeren). Overslagets artikler på delen (**Udførelse → Knyt artikler…**, delen er en type som enhver anden) læser den først: en hegn-del, hvis **L** er mærket Længde, prissat efter en artikel i meter, koster 20 m for et hegn med L = 20 m, ikke efter sit volumen; et heltal **N** mærket Antal, prissat pr. stk., giver N stykker pr. placeret del. En artikel efter en måling, som delen ikke har mærket, læser delens legeme som før (dets volumen, dets overflade). IFC-eksporten skriver de mærkede parametre som elementets mængdesæt `Lapin_PartQuantities`, ved siden af dets basismængder.


## Bibliotekets dele

Browserens fane **Bibliotek** (den hed Katalog før) viser delene under brikken **Dele**, hver som et kort med et lille billede af delen.

![Bibliotekets dele: projektets dele som kort](shots/parts-library.webp)

- **Ny del** laver én og åbner den i Dele-editoren.
- På et kort: **Placér** (også et klik på kortet) lægger den klar til at blive placeret, **Åbn i Dele-editor** redigerer den, **Duplikér** laver en kopi til at ændre, og **Gem i bibliotek** gemmer den på denne computer som en `.lapinpart`-fil.
- Under **Fra bibliotekerne** har de gemte dele (og dem fra firmaets mapper og udvidelser) det samme billede og en knap **Placér**: delen føjes til projektet og lægges klar med det samme.

En del, ingen har placeret, redigeres på et **midlertidigt objekt**, som forsvinder, når editoren lukker; delen bliver.

## Fiberretning, deltype og styklisten

En dels legemer er dens **plader** (brædder), når du laver møbler: et korpus' sider, bund, top og bagklædning. Hver plade har en **fiberretning** og en **deltype**, og styklisten tæller dem.

- **Fiberretning**: hvilken vej træets årer løber på pladen. **Langs den længste side** er, hvad enhver plade har, indtil du vælger andet. **Lodret** løber opad på en stående plade og forfra-bagtil på en liggende (en hylde, en topplade); **Vandret** løber på tværs af en stående plade og på tværs af skabet på en liggende; en **Tegnet retning** er tre tal i delens egne akser (x, y, z), lagt på hver plades flade.
- **Deltype**: et ord for, hvad pladen er (Sidelåge/Side, Hylde, Bagklædning, Låge, Skuffefront…). Lapin foreslår nogle; ethvert eget ord bevares.

Sæt dem for én plade i Dele-editoren: legemets formular har **Fiberretning** og **Deltype**, så hver placeret kopi af delen har dem. Sæt dem for en placeret del (eller et vilkårligt Studio-legeme) i dens sektion **Plade** i Egenskaber: dens fiberretning der gælder for alle dens plader og vinder over delens. Sektionen lister også dens plader, som Lapin måler dem: længde langs fiberretningen × bredde × tykkelse. En plade med en valgt fiberretning viser sit materiales tekstur lagt langs den i 3D; en plade uden tegnes som altid.

![Sektionen Plade for et skabskorpus: dets fiberretning lodret, dets deltype, dets fem plader målt](shots/woodworking-board.webp)

### Drej fiberretning: vend en plades fiberretning med et klik

**Studio → Dele → Drej fiberretning** (også **Interiør → Plader → Drej fiberretning**, eller skriv **GRAIN** på kommandolinjen) drejer en plades fiberretning 90° med ét klik:

1. Start værktøjet og før musen hen over en plade i 3D-visningen. Dens flade lyser op med en pil langs dens nuværende fiberretning, og ved markøren står, hvad et klik gør den til (*Venstre side: Længste side → Vandret*).
2. Klik. Fiberretningen drejer en kvart omgang: **Lodret** bliver til **Vandret** og tilbage; **Langs den længste side** bliver retningen på tværs af den; en tegnet retning drejer vinkelret på sig selv på pladens flade. Teksturen i 3D følger straks med, og styklisten måler pladens nye længde og bredde næste gang den vises.
3. Klik på flere plader, eller på den samme igen. Hvert klik er ét fortryd-trin. **Esc** forlader værktøjet.

På en placeret del med flere plader (et korpus, et sæt) drejer kun den plade, du klikker på: de andre beholder deres fiberretning. For at dreje mange plader på én gang markeres de først, og du klikker på én af dem, eller markér dem og skriv **GRAIN**: hver plade i hver markeret del drejer. Vælger du en fiberretning i sektionen **Plade**, sættes den for hele delen igen og erstatter de drejninger, der er lavet plade for plade.

![Drej fiberretning hen over et korpus' side: dens fiberpil og hvad et klik gør ved den](shots/rotate-grain-hover.webp)

![Sektionen Plade efter ét klik: venstre side 560 lang, dens fiberretning på tværs](shots/rotate-grain-board.webp)

**Studio → Dele → Stykliste** (og **Interiør → Stykliste**) laver et skema over hver plade i de placerede dele samt de Studio-legemer, der er møbler eller har egen fiberretning eller deltype: dens samling (gruppen den står i), del, plade, deltype, materiale, længde langs fiberretningen, bredde og tykkelse i millimeter, fiberretning og antal. Ens plader er én række med deres antal, ligesom snedkeriets skæreliste har dem. Målene tages på hver plade, som den er bygget, så en tykkere plade eller en plade skåret af en udskæring viser sit virkelige mål. Eksportér den til CSV eller XLSX som ethvert skema.

![Styklisten: to korpusser, det ene med tykkere plader, deres plader grupperet](shots/woodworking-part-list.webp)

For at sende pladerne til et CNC-program eksporteres de som STEP efter egenskab: se [STEP efter egenskab](import-export.md#step-by-property).

## Plader fra et styrende legeme

Møbler er hurtigere at bygge omkring et volumen end plade for plade. Et **styrende legeme** er det volumen: en reference, delen bygges omkring, aldrig et legeme i selve delen. Det har intet materiale, volumen, mængder, IFC eller plads i styklisten; det tegnes som et blåt omrids (blåt også mens dets del er markeret), med en **trekant på forsiden, der peger opad**, så du altid ser, hvilken side der er forsiden (delens −Y), og hvilken vej der er op. En ny dels kasse er dens styrende legeme; for at gøre et vilkårligt legeme til et, eller gøre kassen til et fast legeme igen, ændres dets **Handling** til **Styrende legeme (reference)** eller tilbage til **Ny**.

![En ny korpusdel i Dele-editoren: dens styrende kasse i blåt, trekanten på dens forside](shots/studio-panels-driving.webp)

Dets flader er der, hvor **plader** kommer fra. Pladeværktøjerne ligger for enden af Dele-editorens værktøjer (og i **Studio → Dele → Plader**):

| Værktøj | Hvad du klikker på, og hvad du derefter indstiller |
|---|---|
| **Plade fra flade** | En vilkårlig flade på det styrende legeme. Pladen forhåndsvises som et stiplet omrids på den; træk eller skriv dens **tykkelse**: positiv går indad, negativ står uden for fladen. Brikkens **Centreret** centrerer den på fladen. |
| **Lodret plade** | Det styrende legemes venstre eller højre flade. Planet flytter sig indad fra den, mens du trækker; skriv **forskydningen** (`300`) og tryk på Enter: der står en skillevæg der. |
| **Vandret plade** | Dets bund- eller topflade: en hylde, forskydningen op eller ned fra den. |
| **Frontplade** | Dets for- eller bagflade: en bagklædning eller en front sat ind. |

Du klikker igennem det blå omrids: Lapin finder den flade på det styrende legeme, der er under markøren, også bag plader, der allerede er lavet. De lodrette, vandrette og frontpladerne er 18 mm tykke, eller lige så tykke som delens parameter **T** (eller **Thickness**), når den har en.

En plade **stopper ved de plader, der er lavet før den**, som den møder: lav siderne først, så går bund og top ind imellem dem, og en bagklædning ind imellem alle fire. Det er hjørnesamlingen, en stødning, hvor den tidligere plade løber forbi.

![Et korpus beklædt med sider, bund, top, en bagklædning sat 10 mm ind og en skillevæg](shots/studio-panels-carcass.webp)

Ændr en plade med blyanten på dens række i browseren:

- **Tykkelse**, og hvordan den **Står**: inden i fladen, centreret på den eller uden for den (en låge).
- **Forskydning**: hvor langt inde fra sin flade den står (`10 mm` for en indfældet bagklædning; negativ går ud).
- **Stopper ved**: de plader, den støder op til. For at vende en samling fjerner du fluebenet ved siden her og sætter flueben ved denne plade i sidens formular. Ved enhver vinkel ligger enden an mod den anden plades flade gennem hele tykkelsen, og den plade, der løber forbi, lukker hjørnet — også ved et skråt eller et indadgående (konkavt) hjørne.
- **Gering med**: de plader, den møder i gering: begge skæres i planet midt imellem dem, i enhver vinkel og med forskellige tykkelser. Sætter du flueben her, sættes geringen på begge plader på én gang (ét fortryd-trin) og fjerner deres stødning.
- **Kanter trukket tilbage**: venstre, højre, for, bag, bund, top, hver en længde eller `=formel` (en hylde `20 mm` tilbage fra fronten).
- **Aktiv**: slået fra udelades pladen af delen, dens lister og IFC; **Lavet når** tager en formel af parametrene (`HasShelf`), så én del kan være et skab eller en skuffekasse.
- **Fiberretning langs**: den kant af pladen, dens fiberretning løber langs (dens venstre, højre, for-, bag-, bund- eller topkant). Den bliver på den kant, når delens mål ændres, træteksturen følger den, og styklisten måler pladens længde langs den. I styklisterens kolonne **Fiberretning** står pladen som *Langs bundkanten* (eller hvilken kant du valgte). Tom: fiberretningen som sat på enhver plade (Drej fiberretning, sektionen **Plade**).
- **Materiale** og navnet. Deltypen sættes som på enhver plade.

**Pladefiberretning** (blandt pladeværktøjerne) vælger fiberretningens kant i 3D: før musen hen over en plade på en placeret del, så løber en tyk gul pil med mørk kant langs den kant nærmest markøren, tegnet oven på alt, så den ses på enhver pladefarve; klik for at lade fiberretningen løbe langs den. Hvert klik er ét fortryd-trin; **Esc** forlader værktøjet.

![En plades formular: dens tykkelse, forskydning, pladerne den stopper ved og dens kanter trukket tilbage](shots/studio-panels-form.webp)

Hvert tal kan være en formel, og hver plade beregnes på ny ud fra det styrende legeme, så når **W**, **D** eller **H** (eller en placeret kopis værdier) ændres, flytter hver plade med. Hvis den flade, en plade blev lavet ud fra, er forsvundet (det styrende omrids mistede en side), bygges resten af delen stadig, og pladen nævnes under delens problemer: vælg en anden flade til den eller fjern den. Et styrende legeme med plader lavet ud fra det kan ikke fjernes; slå det fra eller fjern dets plader først. Plader er rigtige brædder: de har materiale, IFC, mængder, fiberretning, og de står på styklisten.

## Bind del: en dels egne skitser


En del, hvis legemer er skrevet som hjørner (`[W, D]`, `[W - L, L]`…), kan omdannes til én med **egne skitser**. I browseren trykker du på **Bind del** under Legemer. Hvert legemes omrids bliver til en skitse på sit plan, med hvert hjørne holdt af vandrette og lodrette mål, der bærer de samme formler, så delen beholder præcis den form og det volumen, den havde. Browseren lister derefter disse skitser med, hvor fri hver enkelt er, og knappen forsvinder. Det er ét fortryd-trin.

![Browseren efter Bind del: delens skitser, hver fuldt bundet](shots/studio-part-constrained.webp)


## At redigere en dels skitse

En dels skitse åbner på det **samme skitselærred som enhver anden skitse i Lapin**:

- 3D-kameraet drejer for at se lige ind på skitsens plan og vender tilbage, når du forlader;
- resten af delen forbliver dæmpet, og skitsen tegnes på sit plan: dens former farvet efter, hvor frie de er (blå frie, mørke fuldt bundne, røde i konflikt), dens bindingssymboler og dens mål;
- bjælken nederst navngiver skitsen, fortæller hvor mange **frihedsgrader** den stadig har, og rummer Tegning-værktøjerne, bindingsværktøjerne, **Afslut skitse** og **Annuller**;
- skitsen er **delens**, så hvert objekt af den følger med, når du afslutter. Den vises med delens **standardværdier**: når dette objekt har sine egne værdier, siger en note *Redigerer delen: viste værdier er standarderne*.

![En dels skitse på skitselærredet: kameraet vinkelret på dens plan, formerne, symbolerne og bjælken](shots/studio-part-sketch.webp)

- **Tegn og redigér** med Tegnings kommandoer: **Linje**, **Polylinje**, **Spline**, **Rektangel**, **Cirkel**, **Bue**, **Ellipse**, **Forskyd**, **Trim**, **Forlæng**, **Afrunding**, **Affasning**, **Visk ud**, samt Flyt, Kopiér, Rotér, Spejl. Et punkt placeret på et eksisterende forbliver **sammenfaldende** med det (hold Ctrl nede for at placere det frit). En dels skitse tager linjer, polylinjer, splines, cirkler, buer og ellipser: en skravering, en tekst eller en hjælpelinje afvises, når du afslutter.
- **Bindinger**: de samme værktøjer som i en plans skitse. Dobbeltklik på et mål for at ændre dets værdi, eller skriv `=` og en formel af parametrene (`=W - 2*L`), eller `Navn = værdi` for at oprette en parameter. Se [Skitsebindinger](sketch-constraints.md).
- **Åbn i 2D** viser den samme skitse fladt; **Tilbage til 3D** vender tilbage.

![En linje tegnet med Tegnings Linje på delens skitse](shots/studio-part-sketch-line.webp)

**Afslut skitse** (eller **Esc**, når ingen kommando kører) skriver skitsen tilbage i delen i **ét fortryd-trin**: hvert objekt af delen følger med, og de former, der allerede var der, beholder deres identitet. Hvis skitsen ikke kan bevares (den kan ikke løses, et legeme mister sit omrids), siger Lapin hvorfor, og skitsen bliver åben. **Annuller** kasserer det, der blev tegnet.

## Elementer, en del indeholder

En del kan indeholde **native elementer**: vægge, dæk, møbler, installationsudstyr og hvad der ellers står på en etage. Lav en bænk, læg væggen bag den ind i delen, og hvert objekt af delen har sin egen væg.

1. Placér et objekt af delen, og tegn eller placér elementerne ved siden af det på samme etage.
2. Markér den placerede del sammen med elementerne, og vælg **Studio → Føj til del**. Uden en placeret del og andre elementer markeret siger en meddelelse, hvad der skal markeres.
3. Elementerne tilhører delen nu: hvert andet objekt af delen får sin egen kopi, placeret på samme måde som delen.

![En bænk med en væg bag sig, det andet objekt drejet og bredere](shots/part-members-3d.webp)

**Redigering.** Åbn Dele-editoren (**Tab**), og elementerne kan vælges og redigeres der med enhver kommando: ændr væggens tykkelse, flyt den, giv den en type. Ændringen skrives tilbage til delen og når ud til alle placerede dele. Uden for editoren vælger et klik på et elements del selve delen; dens Egenskaber siger, hvilken del der indeholder den, med **Dele-editor**.

**Elementer i browseren.** Browseren har en sektion **Elementer**, der lister hvert element med dets klasse. **Markér** vælger det, og **Slip** frigør det: det forbliver i dette objekt som et almindeligt element og forsvinder fra de andre objekter.

**Styrer.** Et elements attribut kan følge en formel af delens parametre: vælg attributten (for eksempel en vægs `length` eller `height`), skriv formlen (`W`, `H / 2`) og tryk på **Indstil**; skraldespandsknappen stopper den. Med `length = W` er væggen lige så lang, som bænken er bred, i hvert objekt, uanset dets bredde. En styret værdi følger sin formel.

![Browseren: væggen under Elementer, dens længde styret af W](shots/part-members-tree.webp)

**Hvad der flytter med delen.** At flytte, dreje, spejle, kopiere og slette et objekt af delen tager dets elementer med. En del af elementer alene behøver ikke noget eget legeme.

**I IFC.** Elementerne skrives som deres egne klasser (en IfcWall forbliver en IfcWall). Hvert er en del af den placerede del gennem en samlingsrelation (`IfcRelAggregates`), og en del bestående af elementer alene skrives som en `IfcElementAssembly`. Mængderne tælles én gang på elementerne, ikke igen på delen.

**Begrænsninger.** Samlinger til vægge uden for delen bevares ikke, når delen bygges om. Et element fra en fil, et Studio-legeme, en vægåbning (vælg dens væg, som bringer den med) eller en placeret del kan ikke tilføjes.

## Gem som del og Opdel del

Du behøver ikke starte i Dele-editoren. Modellér på stedet med legemer, skitser og elementer, og **gem det, du har lavet, som en del**: et beslag tegnet som en plade, en støtte og et hul bliver til én placeret del, som du kan placere igen, ændre med dens parametre og tage med i skemaer.

1. Markér det, der udgør delen: Studio-legemer (med de levende booleske operationer, der skærer dem), lukkede tegninger og native elementer.
2. Tryk på **Studio → Dele → Gem som del**, vælg **Gem som del…** i højreklikmenuen, eller skriv **SAVEPART** (Rhinos **Block**).
3. Lapin spørger om delens **origo**: klik på et punkt, eller tryk <kbd>Enter</kbd> for markeringens laveste hjørne, i dens etages niveau. Delens akser er modellens.
4. Dialogen **Gem som del** spørger om **navn** og **IFC-klasse** (det første legemes) og viser alt markeret med det, det bliver til. **Behold originalerne** lader dem blive, hvor de er, og placerer delen oven på dem. Tryk på **Gem som del**.

![Dialogen Gem som del: navnet Beslag, dens klasse og en plade, en støtte, en udskæring og et hul vist med det, hver bliver til](shots/save-as-part-dialog.webp)

Én placeret del står, hvor markeringen var, og er markeret. Hele trinnet er **ét fortrydelsestrin**.

![Beslaget som en placeret del: ét objekt i modellen, markeret](shots/save-as-part-3d.webp)

**Hvad bliver til hvad.**

- Et **Studio-legeme** bliver til et **legeme** i delen. En ekstrudering eller en omdrejning beholder sin opskrift: dens skitse kopieres ind i delen med sine bindinger, med dybde eller vinkel og sine trin (afrundinger, skaller); en kasse og en cylinder bliver til den ekstruderede skitse, de er. Lapin beholder kun en opskrift, når delen får legemets volumen, inden for 1 mm³. En **levende boolesk operation** bliver til delens **Join**, **Cut** eller **Intersect** af det legeme, den virkede på.
- En **lukket tegning** med rollen **Hul** bliver til et legeme, der skærer. Enhver anden lukket tegning bliver til et legeme skubbet 0,5 m.
- Et **nativt element** (en væg, et dæk, et møbel) bliver til et **medlem** af delen, som med Føj til del; en dør eller et vindue kommer med sin væg. Mål og tekster udelades.
- Ethvert andet legeme (et mesh, en SubD, en sweep, en loft, en kugle, et legeme skitseret på et skråt plan) beholdes som et **fast legeme** af sine trekanter: det beholder sin form, men ingen parameter styrer det. Lapin nævner dem, når det er færdigt.

**GlobalIds.** Den placerede del får **det første legemes GlobalId** (det legeme, de andre skærer eller samler med), så den forbliver det samme objekt i skemaer og IFC. Medlemmer beholder deres. De andre legemer er væk, som former sammenlagt med Føj er det. Med **Behold originalerne** får delen et nyt.

**Afvist, med navn på elementet.** En placeret del (åbn den i Dele-editoren i stedet), et element på en anden etage end resten, en boolesk operation med noget, der ikke er markeret, en åben tegning, en dør uden sin væg: Lapin siger hvilket og ændrer intet.

**Del fra skitse** og **Føj til del** består, af vane og til scripts: på båndet står de under pilen på **Gem som del**, og **Del fra skitse** er stadig på fanen Tegning.

### Opdel del

**Studio → Dele → Opdel del** (eller **EXPLODEPART**, Rhinos **ExplodeBlock**, eller <kbd>EXPLODE</kbd> med kun placerede dele markeret) giver delen tilbage som almindelige ting: dens legemer bliver til **Studio-legemer** med deres skitser på referenceplaner, hvor delen havde dem, og dens medlemmer bliver til almindelige elementer. Selve delen bliver i projektet (**Studio → Dele…**), klar til at blive placeret igen. Det er **ét fortrydelsestrin**.

![Delen opdelt: pladen, støtten, udskæringen og hullet er legemer igen, hver markeret](shots/save-as-part-exploded.webp)

## Skulpturel modellering og CNC-output

**Dele-editoren** har en værktøjsgruppe **Sculptural & CNC** til ornamentale og CNC-klare dele:

- **Fletning** (Braid): laver snoede reb med flere tråde, flade fletninger eller rørformede kurvfletninger langs en vilkårlig 3D-kurve eller skitse, med stigning, amplitude, profil og drejning (S/Z) styret af formler.
- **Udskæring** (Carve): fører en V-bit-, kugleende-, flad fræser- eller huljernsprofil med variabel dybde (blød indløbs- og udløbsrampe) for at skære riller og ornamenter, plus valgfri 2,5D CNC-hjørneaflastninger (dogbone/T-bone) på ekstruderede skitser.
- **Relief**: gør et vilkårligt PNG-højdekort (8 eller 16 bit) til et vandtæt plant eller cylindrisk basrelief med kantudtoning og udjævning. Når en dybdekort-udvidelse er installeret (`@lapin/sdk` `addDepthProvider`), gør en knap **Generate depth map** et fotografi til et højdekort lokalt.
- **Deform** (`Bend`, `Twist`, `Taper`) og **Flow** (`Flow along curve`): deformerer eller vikler et vilkårligt skulpturelt legeme langs en kurve og bevarer vandtætheden.
- **Trace**: tegner lukkede konturer op fra en PNG-reference direkte til en redigerbar delskitse.
- **CNC**: kontrollerer 3-akset lodret (`-Z`) underskæring, snævre indvendige hjørner, tynde vægge og råemnespild; eksporterer binær **STL**, **3MF** (millimeter, Z op, G54-origo) og **16-bit PNG-højdekort**; opdeler for store dele i **fliser i sengestørrelse med justeringshuller til tappe**; eller **skærer** et legeme i 2,5D-pladelag som en indlejret **DXF**.

## Hvor du går hen herfra

Siden Studio fortæller, hvordan man modellerer legemer, og siden Familier hvordan Dele-håndtering, placering og Lav del ud fra skitse fungerer. Skitser i en del holdes sammen med **bindinger** og mål: se [Skitsebindinger](sketch-constraints.md).
