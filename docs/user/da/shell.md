---
title: Bygningsskal
order: 46.5
summary: Modellér en bygnings krop én gang, etage for etage, ud fra en parametrisk del i tre trin (Form, Rum, Udseende); opdel den i rum med linjer, der bevarer deres referencer, navngiv dem med et klik, vælg væggene imellem dem, og se den bygget direkte som vægge, dæk og rum med de samme id'er hver gang.
---

**Bygningsskallen** (*Anvelopă*) er bygningens krop før dens rum: ét aftryk pr. etage, skåret fra en parametrisk del i hver etages snithøjde for planen. Den gemmes kun i projektet og skrives aldrig til IFC; de vægge, dæk og rum, den bygger, er almindelige elementer og eksporteres som sædvanlig.

Redigeringstilstanden har tre trin: **Form** (kroppen etage for etage), **Rum** (opdel, navngiv og flet rum, samt væggene imellem dem) og **Udseende** (stil og tag), med kontrollerne vist nedenunder hele tiden; huset bygges direkte, mens du redigerer.

## Start en bygningsskal

**Arkitektur → Rum → Bygningsskal** (<kbd>AV</kbd>). Første gang opretter Lapin en bygningsskal hen over projektets akser (fra første til sidste akse i hver retning; 12 × 9 m, når der ikke er nogen akser) og åbner den i **redigeringstilstand**.

Kroppen er en parametrisk del med en *Bredde* (*Width*) og en *Dybde* (*Depth*), fra stueetagen til toppen af den øverste etage. Dens højde gives af projektet: tilføj en etage, eller gør en højere eller lavere, og bygningsskallen følger med. Intet kopieres.

## Redigeringstilstand

Redigeringstilstanden fungerer som i Blender: du redigerer den abstrakte model (skemaet), og huset følger efter.

- Planen dæmpes, og bygningsskallens aftryk på den valgte etage tegnes hen over den, med etagen nedenunder som et stiplet spøgelse. En egen fane, **Bygningsskal**, vises i båndet: de tre trin, *Nulstil til nedenunder*, *Bygget model*, **Færdig** og **Annuller**.
- **Tre trin:** **Form** (kroppen etage for etage), **Rum** (opdel etagerne i rum, navngiv dem, vælg væggene imellem dem) og **Udseende** (stilen og taget). Under dem vises **kontrollerne** altid.
- **Huset følger med direkte.** Et øjeblik efter hver ændring bygges huset igen ud fra skemaet med de samme id'er. **Det, bygningsskallen har bygget, er skjult**, mens du redigerer; **Bygget model → Dæmp bygget** viser det dæmpet bag skemaet og følger hver ændring.
- **Færdig** (i båndet eller på bjælken over planen, eller <kbd>Tab</kbd>, <kbd>Esc</kbd>) forlader redigeringstilstanden og beholder alt, hvad du har ændret, som **ét fortryd-trin**. **Annuller** sætter huset tilbage, som det var, med de samme id'er. Inde i redigeringstilstanden går <kbd>Ctrl</kbd>+<kbd>Z</kbd> og <kbd>Ctrl</kbd>+<kbd>Y</kbd> tilbage og frem gennem dine ændringer.

## Form

**Flyt en side:** Træk en side af aftrykket. Den fanger aksenettets akser, ellers til 10 cm. Eller klik på siden og skriv, hvor langt den skal flyttes (positiv er udad). Flytningen gælder kun den etage; hold <kbd>Shift</kbd> nede, mens du trækker, eller tryk på *Og ovenover*, så den også gælder alle etager ovenover.

**Flyt en del af en side:** <kbd>Alt</kbd>-klik på en side, hvor den skal deles (på en akse, ellers på 10 cm), del den én gang til, og træk stykket mellem de to punkter: kun det stykke flyttes, som et spring i aftrykket. *Hel side* går tilbage til hele siden.

![Sydsiden delt to gange og dens midterste stykke skubbet 1,50 m ind: et spring i stueetagen](shots/shell-step.webp)

**Som nedenunder:** En etage uden egne ændringer overtager ændringerne fra etagen nedenunder (et kædeikon på dens fane). *Nulstil til nedenunder* giver en etage sin kæde tilbage. Hvor en etage er trukket tilbage, vises taget nedenunder med grønt som en **terrasse**; hvor den rager ud over etagen nedenunder, vises det med rødt som en **udkragning**.

**Tilføj etage ovenover** (i panelet og i Bygningsskal-fanens gruppe *Etage*) opretter en ny etage oven på bygningsskallens øverste, lige så høj som den, og kopierer den etages plan op på den: dens aftryk som nedenunder (stadig kædet: en side flyttet nedenunder med *Og ovenover* flytter den også), dens linjer med deres referencer (til en akse, en forskydning, en hængelås), dens rum som selvstændige rum på de samme områder (samme funktion, navn og mål; deres id'er slutter på `_2`, `_3`…, etagens plads), de valgte vægge imellem dem og **trappen**, som fortsætter opad: huset bygges med en trappe fra etagen nedenunder, der ankommer i den kopierede gang. Navngiv de nye rum, som du vil; en linje flyttet på én etage flyttes kun dér. Dobbelte højder og krav kopieres ikke. Etagen navngives efter den nedenunder: *First floor* over *Ground floor*, *Second floor* over *First floor*, *Etaj 1* over *Parter*, *Etaj 3* over *Etaj 2*, *Level 4* over *Level 3*; et navn uden et sådant mønster giver det navn, *Nyt niveau ovenover* i projektbrowseren giver (*Level N*). Trinet Rum viser rummene på den viste etage samt dem, der endnu ikke er malet, så hvert navn kun står én gang. **Annuller** fjerner den sammen med resten; **Færdig** beholder den i samme fortryd-trin. *Fjern øverste etage* fjerner den, der blev tilføjet i denne session.

![Tilføj etage ovenover: stueetagen kopieret op på en ny etage, dens gang, rum og trappen, der fortsætter opad](shots/shell-add-storey.webp)

**Nøjagtige afstande:** En markeret side viser sine **midlertidige mål** til nærmeste akse eller linje på hver side. Klik på en værdi, og skriv afstanden: siden flyttes præcis dertil.

**Parametre:** Skriv en ny *Bredde* eller *Dybde*; dine ændringer følger med. **Redigér krop…** åbner kroppen i Studios **Dele-editor** (dens skitse, bindinger, trin og parametre). En krop, der opbevares inde i bygningsskallen, bliver først til en del i projektet (*Shell 1 body*) i ét fortryd-trin; *Afslut del* bringer dig tilbage til bygningsskallen, indlæst fra delen igen.

![Bygningsskallens krop i Dele-editoren: dens skitse fuldt bundet, dens parametre](shots/shell-body-part.webp)

**I 3D** tegnes kroppen etage for etage, halvgennemsigtig, rummenes linjer som lodrette planer og den etage, du redigerer, lysere. Under *Form* ser du også **selve kroppen, før den skæres**, i gråblå, med hver etages snit i rødt i dens plansnithøjde, hvor aftrykket aflæses; en skrå overside tegnes hel.

![Trinet Form i 3D: en krop med sadeltag i sin helhed, etagernes snit inde i den i deres plansnithøjder](shots/shell-source-3d.webp)

Træk en facadeflade i 3D: den flyttes langs sin normal kun på sin etages bånd, fanget som i plan (<kbd>Shift</kbd>, når du slipper: denne etage og alle over den). <kbd>Alt</kbd>-klik på en flade for at dele den som i plan, og træk én del alene.

![Stueetagens nordflade delt to gange i 3D og dens midterste stykke trukket ud alene](shots/shell-hand-3d.webp)

![Den øverste etages sydflade trukket 1,50 m ud i 3D: etagen fremhævet, dens udkragning nævnt i panelet](shots/shell-3d.webp)

## Rum

Etagen vises som **rum**: farvede områder med deres navn, deres areal på denne etage og deres mål med ✓ eller ✗. Et område, der endnu ikke er tildelt et rum, er skraveret med rødt og viser *unavngivet*.

- **Opdel et rum:** Tegn en linje tværs over det. Tæt på en akse tager linjen aksen; andre steder er den fri på 10 cm-modulet. En ende, der stopper på en anden linje, danner et **T**, så en linje tegnet fra væg til væg kun opdeler det rum. Et strøg mere end 15° fra begge akser tegner en **diagonal** linje; en skrå facade giver polygonområder, der fungerer som de andre.
- **Navngiv et område:** Klik på det. En lille boks åbner dér: dets **funktion** (eller *Trappe*, *Uderum*), et **navn** og et **målareal**; *Navngiv det* opretter rummet. På et navngivet område ændrer samme boks dets rum, *Fjern navn* frigør det, og listen under den giver området til et andet rum. På en øvre etage åbner *Dobbelthøjde (hulrum)* området ned til rummet nedenunder (et hul i dækket med rækværk omkring).
- **Flet områder:** Træk fra inde i ét område ind i et andet: de bliver ét rum uden væg imellem (to områder danner et L). To unavngivne områder, der flettes, åbner navneboksen for begge. Mens du trækker, viser Lapin, hvad der sker: begge områder lyser op med **Flet områder**, når trækket startede inde i et område og nu er godt inde i et andet (selv tæt på en linje), og der tegnes en linje, når det startede på en linje eller uden for aftrykket. Mens du trækker, viser Lapin, hvad der sker: begge områder lyser op med **Flet områder**, når trækket startede inde i et område og nu er godt inde i et andet (selv tæt på en linje), og en linje, når det startede på en linje eller uden for aftrykket.
- **Flyt en linje:** Klik på den for at markere den, og træk den derefter: den fanger akserne, ellers 10 cm (på en akse beholder den aksen og ændrer sin forskydning). <kbd>Alt</kbd> under træk frigør den; sluppet på en akse bindes den der. *Slet linje* (i panelet eller grænsemenuen) fjerner den.
- **Nøjagtige afstande:** En markeret linje viser sine **midlertidige mål**, ligesom i Revit: til nærmeste akse, linje eller facade på hver side, valgt for dig. Klik på en værdi, og skriv den: linjen flyttes præcis dertil, aldrig afrundet. **Hængelåsen** på et mål fastholder afstanden fremover: linjen følger nu den akse, linje eller facade (*1,50 fra gangens linje*, *0,90 fra nordfladen*), så når den flyttes, flytter linjen med. En linje fastholdt til en facade følger hver etages egen facade, også hvor en øvre etage træder tilbage. Klik på en lukket hængelås for at frigøre linjen, hvor den står. En løkke (to linjer, der følger hinanden) afvises og navngives. Sletter du en linje, som andre følger, bliver de stående, hvor de er, målt fra det, den fulgte.

![Badeværelsets linje indtastet som 1,37 fra gangens linje, dens hængelås lukket: den følger gangens linje fremover](shots/shell-dims.webp)

![En linje tegnet fra en linje til facaden: den stopper dér, et T](shots/shell-split.webp)

![Navneboksen over et område: dets funktion, navn og målareal samt de rum, det kan gives til](shots/shell-name-box.webp)

![Rum navngivet og flettet: stuen på to områder, hvert rum med sit areal og mål, et område endnu ikke navngivet skraveret, kravene kontrolleret](shots/shell-rooms.webp)

**Væggene mellem rum.** Et klik på linjen mellem to rum (eller et rum og det fri) åbner en lille menu: **Væg**, **Åben (ingen væg)**, **Glas** (en glasfacade) og **Rækværk**. Hold <kbd>Shift</kbd> nede for at give valget til hele skellet mellem de to rum. *Væg* er den væg, Lapin beregner: en ydervæg på omridset, bærende på en akse, en skillevæg andre steder; *Vægtype* i menuen sætter den selv. Et skel med sit eget valg tegnes i sin stil med en prik i midten.

![Grænsemenuen på første sal: et stykke med glas, og med Shift hele skellet mellem to rum](shots/shell-roles.webp)

![På en etage delt af en diagonal linje, et stykke af den med glas](shots/shell-roles-cut.webp)

![En skrå østfacade, en linje på tværs af x og en diagonal linje, der stopper ved den: tre områder](shots/shell-cut.webp)

![En diagonal linjes ende sluppet på aksen ved x 6, og derefter dens krop flyttet en halv meter](shots/shell-diagonal.webp)

![Bygget: den skrå væg, den diagonale skillevæg og ét rum pr. område](shots/shell-cut-built.webp)

Et **uderum** (en terrasse, en loggia) holdes uden for det opvarmede omrids; ydervæggene går rundt om det. Panelet viser rumprogrammet: hvert rum med sin farve og sit areal på denne etage i forhold til sit mål.

**Avanceret.** Under overfladen er linjerne **knive** (lodrette snit gennem kroppen), og områderne består af **celler**. *Vis celler og linjer* mærker hver celle med sit id (`2.A`: det, der afgrænser dens sydvestlige hjørne, som notesbøgernes `assign`-linjer navngiver det) og lister knivene med deres referencer: en akse (`B`), en akse og en forskydning (`B + 1.20`, den følger aksen), en notesbogsværdi (`B + hall_w`, Kør alle flytter den) eller fri (`5.40`). En markeret knivs reference, forskydning eller placering, etager og ender kan skrives der; en kniv fastholdt af en hængelås står som `k1 + 1.50` eller `N face − 0.90`. En placering, som en hængelås giver, holdes nøjagtig, uden for 10 cm-modulet om nødvendigt, og kontrollerne viser den som oplysning. *Aksenettets akser skærer hver etage* (akserne skærer hver etage af sig selv), *Nye knive på alle etager* og *Tilføj et rum til programmet* (et rum uden område endnu) findes også der.

![En linje med en forskydning fra akse 2: målet til dens akse vises under planen](shots/shell-knife-offset.webp)

![Vis celler og linjer: cellernes id'er og listen over knive med deres referencer](shots/shell-knives.webp)

Når et rum har celler, placerer bygningen dets døre og vinduer efter funktion, ligesom [rumdisponering](space-layout.md) gør. En trappe i programmet bygges som en trappe.

## Kontroller og Forbedr

Under trinene vises **kontrollerne** altid med ✓ eller ✗ efter hver ændring: kravene, sagt som sætninger (*Køkken ved siden af Stue*), hvert rums målareal (netto, inden for 10 %), trappen samme sted på alle etager, Lapins vejledende minimumsmål, når et rum ikke når dem, de områder på etagen, der endnu ikke er navngivet, og på en tagetage dens arealer efter frihøjde.

- **Tilføj et krav…** vælger to rum og, hvordan de forholder sig: ved siden af, åben mod, adskilt fra, har en dør til, over eller vender mod et verdenshjørne. Krydset × ud for et krav fjerner det. Under **Avanceret** er kravene tekstlinjerne fra [rumdisponering](space-layout.md#requirements) (`kitchen ~ living`, `bed1 facade S`, `bath over bath`, en bredde, et areal).
- **Forbedr** foreslår bedre placeringer for de frit tegnede linjer og dem med en forskydning, hen imod rummenes mål, bredder og proportioner (en linje på en akse, på en notesbogsværdi og aftrykkets sider bliver stående). De linjer, der vil flytte sig, vises i listen og tegnes stiplet med grønt; *Acceptér* beholder dem, *Kassér* forkaster dem.

## Tagetager, tage og dobbelthøjder

**Tagetage.** Når kroppens overside skråner hen over en etage, aflæses hver celles **frihøjde** fra kroppen, og kontrollerne tæller etagens areal i tre bånd: ved 2,20 m eller mere, mellem 1,80 og 2,20 m, og under 1,80 m. Det er Lapins vejledende værdier, ikke en norm: skriv dine egne grænser ved siden af dem (pilen sætter Lapins tilbage). Et rums **nettoareal** udelader det lave bånd og tæller det midterste bånd fuldt ud (Lapins vejledende regel; andelen af hvert bånd er op til dig, fra 0 til 1). Dets stempel, skemaer og IFC-mængder (`NetFloorArea`, båndene i `Lapin_SpaceClearHeightQuantities`) læser det tal. I Python: `.attic_counts(low=0, reduced=0.5)`.

![En tagetage under en krop med sadeltag: arealerne efter frihøjde, og det vestlige område åbnet som en dobbelthøjde](shots/shell-attic.webp)

## Udseende

**Tag.** Udseende viser det tag, kroppens skrå flader foreslår (ensidig hældning, sadeltag eller valmtag med deres gennemsnitshældning); *Brug kroppens tag* skriver det ind i bygningsskallens regler, og huset får det på sin øverste etage.

![Det tag, kroppen foreslår](shots/shell-roof.webp)

**Stil.** Stilene er **kort**, hvert med et billede tegnet ud fra sine regler: **Modern**, **Traditional** (pudsede teglblokke, sadeltag, hvide rammer), **Brick** (blank mur, valmtag, mørkebrune rammer) og projektets egne; *Lapins standarder* bygger uden stil. Klik på et kort, og huset bygges i den stil. Under det valgte kort er tre felter: **Vægtykkelse** (ydervæggene; en væg med lag beholder dem, dens kerne tager forskellen), **Tag** (fladt med brystværn, sadeltag, valmtag, intet) og **Rammernes farve** (vinduer og yderdøre). Ændrer du en af dem, gemmes projektets egen kopi af stilen, som vinder over Lapins. De værdier, Lapin leverer, er vejledende.

![Trinet Udseende: stilene som kort, Traditional valgt med sine tre felter](shots/shell-style-cards.webp)

**Avanceret → Redigér stile…** viser og ændrer en stils regler i fuld længde: vægtyper efter rolle, dækket, døre og vinduer efter funktion, trappen, uderum, taget.

![Dialogen Layouts-stile: en stils navn og dens regler](shots/shell-styles.webp)

Reglerne skrives som i en notesbogs bygning (se [Python-scripts](python.md)), for eksempel:

```json
{ "types": { "shell": 0.38, "partition": 0.10 }, "slab": 0.2, "roof": { "kind": "hipped", "pitch": 35 } }
```

Bygningsskallens egne regler vinder over dens stil, nøgle for nøgle. Et rum kan have sin egen stil på sin programlinje (`living = room Living 25 style=glazed-south`).

**Modern**, Lapins egen stil (mærket *indbygget*), bygger de samme rum som et moderne hus: fladt tag bag et 0,60 m brystværn, 380 mm termoblokke med lys puds, stuen med glas fra gulv til loft og skydbare panoramavinduer mod syd, høje smalle vinduer i soveværelser og kontorer, en dobbelthøjdes ydervægge i glas, terrasserne med glasværn, en entrédør i eg under et fladt halvtag, antracitrammer. For at ændre den gemmer du den i *Redigér stile…* (projektets kopi vinder) eller under et andet navn; i en notesbog, `casa.style("Modern")`. Størrelserne og andelene er vejledende.

![Et hus bygget ud fra bygningsskallen i stilen Modern: fladt tag bag brystværn, stuen med glas mod haven, en dobbelthøjde i glas, glasværn på terrassen](shots/shell-modern.webp)

## I en notesbog

En notesbogs **layoutcelle** kan hentes fra bygningsskallen. Dens første linje navngiver den, og cellen rummer kun det, den tilføjer: rum, hvilke celler de tager, krav og roller. Knivene forbliver bygningsskallens.

```
shell: Shell 1
living  = room Living 50 "Living room"
kitchen = room Kitchen 25
assign L1 living: 1.A, 1.B
assign L1 kitchen: 2.A
need kitchen ~ living
```

`assign` nævner en etage (dens navn, eller `L1`, `L2`… fra bygningsskallens nederste etage), et rum og dets celler. Cellen vises skrivebeskyttet; *Redigér bygningsskal* ved siden af den åbner bygningsskallens redigeringstilstand. En kniv på en notesbogsværdi (`hall_w`) tager notesbogens tal ved Kør alle. Når cellen bygges, skrives dens rum og krav ind i bygningsskallen, og bygningsskallen bygges med de samme id'er: bygningsskallen er bindeleddet mellem projektet og notesbogen.

![En notesbogs layoutcelle hentet fra bygningsskallen, dens rum givet ved assign-linjer](shots/shell-notebook.webp)

I kode giver `style("Brick house", roof={"pitch": 30})` en projektstil med en lokal ændring, og `lapin.styles.save(name, rules)` skriver en.

Linjernes referencer og mål findes også i Python: `body.knife("x", ref="k1", offset=1.5)` (1,50 fra en anden linje), `body.knife("y", ref="face:N", offset=-0.9)` (0,90 inden for hver etages nordflade), `body.dims("k2", "Ground floor")` (de midlertidige mål som data), `body.set_dim("k2", to="k1", value=1.37)`, `body.lock("k2", to="k1")` og `body.unlock("k2")`.

**Se scriptet bygge den.** I en Python-notesbog åbner `body.show("knives")` (eller `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) bygningsskallen i vinduet, som redigeringstilstanden viser den, på det trin og den etage, og bliver ved med at følge den: hver ændring, de næste celler laver, tegnes af sig selv i plan, i 3D og i panelet. De gamle trinnavne åbner de nye trin: `body` åbner Form, `knives` Rum med celler og linjer vist, `rooms` og `roles` Rum, `style` og `roof` Udseende. Panelet siger *Følger scriptet*; <kbd>Esc</kbd> eller **Færdig** forlader det og anvender intet. Hvis du selv ændrer bygningsskallen, mens den følger, bevares dine ændringer, og den holder op med at følge, indtil du trykker på Færdig eller Annuller.

![Bygningsskallen fulgt, mens et script skærer den: kniven, scriptet lavede, tegnet af sig selv](shots/shell-show.webp)

![Trinet Form i 3D: hver etages snit af kroppen i dens plansnithøjde, knivene på hver etage](shots/shell-show-3d.webp)

## Det byggede hus

Bygningsskallen bygger vægge på sine aftryk og sine knive (på en akse en bærende væg, andre steder en skillevæg), et dæk på hver etage og ét rum pr. celle gennem den samme bygning som [rumdisponering](space-layout.md). Bygges den igen, beholder hvert element sit id; når intet er ændret, bygges intet om.

![Bygget: vægge på aftrykket og knivene, ét rum pr. celle](shots/shell-built.webp)

**Én gruppe, ændret gennem bygningsskallen.** Alt, hvad bygningsskallen bygger (vægge, dæk, rum, døre, vinduer, trapper, tage, en terrasses dæk og rækværk), er én gruppe, opkaldt efter bygningsskallen, den samme gruppe ved hver bygning. Et klik på noget af det vælger gruppen; **dobbeltklik** på den (eller markér den og tryk på <kbd>Tab</kbd>, eller brug værktøjet igen) for at vende tilbage til redigeringstilstand. Dens elementer ændres kun gennem bygningsskallen: at flytte, omdøbe, ændre type på eller slette et af dem afvises med en besked, der fortæller, hvor du skal gå hen (dobbeltklik på huset, eller Eksplodér). Højreklik → **Redigér gruppe** lader dig stadig vælge dem én for én for at læse deres egenskaber; hvert ved, hvad det blev bygget til: en væg sin kniv eller side, et rum sine celler. En kopi af et af dem er et almindeligt element for dig.

**Eksplodér.** Højreklik → **Eksplodér** (eller *Eksplodér* i gruppens egenskaber) gør dens elementer til almindelige Lapin-elementer uden bånd til bygningsskallen i ét fortryd-trin, efter bekræftelse. Bygningsskallen bliver i projektet, ubygget: at bygge den igen laver nye elementer i en ny gruppe, så flyt eller slet de eksploderede først (de vil stå, hvor de nye kommer). Slettes bygningsskallen, efterlades dens elementer som almindelige på samme måde. IFC-eksporten skriver altid bygningsskallens elementer som almindelige elementer: ingen gruppe og intet af bygningsskallen.

![Bygningsskallens gruppe markeret: Redigér bygningsskal, Redigér gruppe og Eksplodér i dens egenskaber](shots/shell-group.webp)

**Ældre projekter.** En bygningsskal bygget før denne regel kan indeholde vægge, du har flyttet i hånden. Første gang du åbner dens redigeringstilstand, tages de ind, som de er: en kniv går præcis derhen, hvor dens væg står, en side skubbes hen til sin væg, og en væg flyttet fra en akse, eller alt andet du har ændret i hånden, beholdes, som det er. Der bliver ikke spurgt om noget, og huset bygges på samme måde.

## Hvad der endnu ikke er med

- Forbedr (Justér) på en layoutcelle hentet fra en bygningsskal afvises: brug Forbedr i bygningsskallens redigeringstilstand eller `.adjust()`.
- Grænsemenuen findes kun i plan; i 3D tegnes grænserne, men kan ikke klikkes på.
- I 3D flyttes en flade på sin egen etages bånd (eller med <kbd>Shift</kbd>, denne etage og dem ovenover); flere etagers flader trækkes ikke på én gang.

I Python læser `lapin.shell.get("Shell 1")` aftrykkene, knivene og cellerne pr. etage; `.knife("x", axis="B", offset=1.2)` tilføjer en kniv, `.inputs(hall_w=1.5)` giver notesbogens værdier, `.room("living", "Living", 28)` og `.assign("Ground floor", ["1.A", "1.B"], "living")` giver celler til et rum, `.needs("kitchen ~ living")` sætter kravene, `.build()` bygger den, og `lapin.layout_from_shell("Shell 1")` returnerer den rumdisponeringstekst, bygningsskallen bygger ud fra; se [Python-scripts](python.md).
