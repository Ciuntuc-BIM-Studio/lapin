---
title: Skal
order: 46.5
summary: Modellera en byggnads kropp en gång, våning för våning, från en parametrisk del, i tre steg (Form, Rum, Utseende); dela in den i rum med linjer som behåller sina referenser, namnge dem med ett klick, välj väggarna mellan dem och se den byggas i realtid till väggar, bjälklag och rum med samma id:n varje gång.
---

**Skalet** (*Anvelopă*) är byggnadens kropp före dess rum: en kontur per våning, skuren ur en parametrisk del vid varje vånings snitthöjd för planen. Det sparas enbart i projektet och skrivs aldrig till IFC; de väggar, bjälklag och rum som det bygger är vanliga element och exporteras som vanligt.

Redigeringsläget har tre steg: **Form** (kroppen per våning), **Rum** (dela, namnge och slå ihop rum, väggarna mellan dem) samt **Utseende** (stil och tak), med kontrollerna alltid synliga under dem; huset byggs i realtid medan du redigerar.

## Starta ett skal

**Arkitektur → Rum → Byggnadsskal** (<kbd>AV</kbd>). Första gången skapar Lapin ett skal över projektets stomnät (från dess första till dess sista axel i varje riktning; 12 × 9 m när det inte finns något stomnät) och öppnar det i **redigeringsläge**.

Kroppen är en parametrisk del med en *Bredd* och ett *Djup*, från bottenvåningen till överkanten av den högsta våningen. Dess höjd ges av projektet: lägg till en våning, eller gör en högre eller lägre, så följer skalet med. Ingenting kopieras.

## Redigeringsläge

Redigeringsläget fungerar som i Blender: du redigerar den abstrakta modellen (schemat), och huset följer efter.

- Planen tonas ner, och skalets kontur på den valda våningen ritas ovanpå den, med våningen nedanför som en streckad skugga. En egen flik, **Skal**, visas i menyfliksområdet: de tre stegen, *Återställ till nedanför*, *Byggd modell*, **Klar** och **Avbryt**.
- **Tre steg:** **Form** (kroppen per våning), **Rum** (dela in våningarna i rum, namnge dem, välj väggarna mellan dem) och **Utseende** (stilen och taket). Under dem visas alltid **kontrollerna**.
- **Huset följer med i realtid.** Ett ögonblick efter varje ändring byggs huset om från schemat, med samma id:n. **Det skalet byggt är dolt** medan du redigerar; **Byggd modell → Tona byggd** visar det nedtonat bakom schemat, och det följer varje ändring.
- **Klar** (i menyfliksområdet eller i listen ovanför planen, eller <kbd>Tab</kbd>, <kbd>Esc</kbd>) lämnar redigeringsläget och sparar allt du ändrat som **ett ångringssteg**. **Avbryt** återställer huset så som det var, med samma id:n. Inne i redigeringsläget stegar <kbd>Ctrl</kbd>+<kbd>Z</kbd> och <kbd>Ctrl</kbd>+<kbd>Y</kbd> bakåt och framåt genom dina ändringar.

## Form

**Flytta en sida:** dra en sida av konturen. Den snäpper till stomnätets axlar, annars till 10 cm. Eller klicka på sidan och skriv in hur långt den ska flyttas (positivt är utåt). Flytten gäller bara den våningen; håll ner <kbd>Shift</kbd> medan du drar, eller tryck på *Och ovanför*, för varje våning ovanför också.

**Flytta en del av en sida:** <kbd>Alt</kbd>-klicka på en sida där den ska delas (på en axel, annars på 10 cm), dela den en gång till och dra delen mellan de två punkterna: bara den delen flyttas, ett steg i konturen. *Hela sidan* går tillbaka till hela sidan.

![Södra sidan delad två gånger och dess mittdel intryckt 1,50 m: ett steg i bottenvåningen](shots/shell-step.webp)

**Som nedanför:** en våning utan egna ändringar tar över dem från våningen nedanför (en länkikon på dess flik). *Återställ till nedanför* ger en våning sin länk tillbaka. Där en våning är indragen visas taket som lämnats nedanför i grönt som en **terrass**; där den går utanför våningen nedanför visas det i rött som en **utkragning**.

**Lägg till våning ovanför** (i panelen, och i Skal-flikens grupp *Våning*) skapar en ny våning ovanpå skalets högsta, lika hög som den, och kopierar den våningens plan till den: dess kontur som nedanför (fortfarande länkad: en sida som flyttas nedanför med *Och ovanför* flyttar den också), dess linjer med sina referenser (till en axel, en förskjutning, ett hänglås), dess rum som egna rum på samma ytor (samma funktion, namn och målyta; deras id:n slutar på `_2`, `_3`…, våningens ordningstal), väggarna som valts mellan dem samt **trappan**, som fortsätter uppåt: huset byggs med en trappa från våningen nedanför som anländer i den kopierade hallen. Namnge de nya rummen som du vill; en linje som flyttas på en våning flyttas bara där. Dubbelhöjder och krav kopieras inte. Våningen namnges efter den nedanför: *First floor* över *Ground floor*, *Second floor* över *First floor*, *Etaj 1* över *Parter*, *Etaj 3* över *Etaj 2*, *Level 4* över *Level 3*; ett namn utan ett sådant mönster får det namn *Ny nivå ovanför* i projektutforskaren ger (*Level N*). Steget Rum listar rummen på den visade våningen, samt de som ännu inte målats ut, så varje namn visas en gång. **Avbryt** tar bort den tillsammans med resten; **Klar** behåller den i samma ångringssteg. *Ta bort översta våningen* tar bort den som lagts till i denna session.

![Lägg till våning ovanför: bottenvåningen kopierad till en ny våning, dess hall, rum och trappan som fortsätter uppåt](shots/shell-add-storey.webp)

**Exakta mått:** en markerad sida visar sina **temporära mått** till närmaste axel eller linje på varje sida. Klicka på ett värde och skriv in avståndet: sidan flyttas exakt dit.

**Parametrar:** skriv in en ny *Bredd* eller ett nytt *Djup*; dina ändringar följer med. **Redigera kropp…** öppnar kroppen i Studios **Delredigerare** (dess skiss, begränsningar, steg och parametrar). En kropp som sparats inne i skalet blir först en del i projektet (*Shell 1 body*), i ett ångringssteg; *Slutför del* tar dig tillbaka till skalet, inläst på nytt från delen.

![Skalets kropp i Delredigeraren: dess skiss fullt begränsad, dess parametrar](shots/shell-body-part.webp)

**I 3D** ritas kroppen våning för våning, halvgenomskinlig, med rummens linjer som vertikala plan och den våning du redigerar ljusare. I *Form* ser du även **själva kroppen innan den skärs**, i gråblått, med varje vånings snitt i rött vid dess plansnitthöjd, där konturen läses av; en lutande översida ritas hel.

![Steget Form i 3D: en sadeltakskropp hel, våningarnas snitt inuti den vid sina plansnitt](shots/shell-source-3d.webp)

Dra en fasadyta i 3D: den flyttas längs sin normal enbart på sin vånings band, snäppt som i plan (<kbd>Shift</kbd> när du släpper: denna våning och varje våning ovanför). <kbd>Alt</kbd>-klicka på en yta för att dela den som i plan, och dra en del för sig.

![Bottenvåningens norra yta delad två gånger i 3D och dess mittdel utdragen för sig](shots/shell-hand-3d.webp)

![Övervåningens södra yta utdragen 1,50 m i 3D: våningen markerad, dess utkragning angiven i panelen](shots/shell-3d.webp)

## Rum

Våningen visas som **rum**: färgade ytor med sitt namn, sin area på den här våningen och sin målyta med ✓ eller ✗. En yta som ännu inte tilldelats ett rum skrafferas i rött och säger *onamngiven*.

- **Dela ett rum:** rita en linje tvärs över det. Nära en axel tar linjen axeln; annars är den fri, på 10 cm-modulen. En ände som stannar på en annan linje bildar ett **T**, så en linje dragen från vägg till vägg delar enbart det rummet. Ett drag mer än 15° från båda axlarna ritar en **diagonal** linje; en lutande fasad ger polygona ytor, som fungerar precis som de andra.
- **Namnge en yta:** klicka på den. En liten ruta öppnas där: dess **funktion** (eller *Trappa*, *Uteutrymme*), ett **namn** och en **målyta**; *Namnge den* skapar rummet. På ett namngivet rum ändrar samma ruta rummet, *Ta bort namn* frigör ytan, och listan under den ger ytan till ett annat rum. På en övre våning öppnar *Dubbel takhöjd (öppning)* ytan mot rummet nedanför (ett hål i bjälklaget, ett räcke runt det).
- **Slå ihop ytor:** dra inifrån en yta in i en annan: de blir ett rum, utan vägg emellan (två ytor bildar ett L). Två onamngivna ytor som slås ihop öppnar namnrutan för båda. Medan du drar visar Lapin vad som kommer att hända: båda ytorna lyses upp med **Slå ihop ytor** när dragningen började inuti en yta och nu befinner sig väl inne i en annan (även nära en linje), och en linje ritas när den började på en linje eller utanför konturen.
- **Flytta en linje:** klicka på den för att markera den och dra den sedan: den snäpper till axlarna, annars till 10 cm (på en axel behåller den axeln och ändrar sin förskjutning). <kbd>Alt</kbd> medan du drar lossar den; släppt på en axel binds den där. *Radera linje* (i panelen eller i gränsmenyn) tar bort den.
- **Exakta mått:** en markerad linje visar sina **temporära mått**, som Revit gör: till närmaste axel, linje eller fasad på varje sida, valda åt dig. Klicka på ett värde och skriv in det: linjen flyttas exakt dit, aldrig avrundad. **Hänglåset** på ett mått behåller det avståndet för gott: linjen följer nu den axeln, linjen eller fasaden (*1,50 från hallens linje*, *0,90 från norra fasaden*), så att flytta den flyttar även linjen. En linje som hålls från en fasad följer varje vånings egen fasad, även där en övre våning dras in. Klicka på ett stängt hänglås för att släppa linjen fri där den står. En slinga (två linjer som följer varandra) nekas och namnges. Raderar du en linje som andra följer stannar de kvar där de står, mätta från det den följde.

![Badrummets linje inskriven 1,37 från hallens linje, med stängt hänglås: den följer hallens linje hädanefter](shots/shell-dims.webp)

![En linje dragen från en linje till fasaden: den stannar där, ett T](shots/shell-split.webp)

![Namnrutan över en yta: dess funktion, namn och målyta, samt de rum den kan ges till](shots/shell-name-box.webp)

![Rum namngivna och sammanslagna: vardagsrummet på två ytor, varje rum med sin area och sitt mål, en yta som ännu inte namngivits skrafferad, kraven kontrollerade](shots/shell-rooms.webp)

**Väggarna mellan rummen.** Ett klick på linjen mellan två rum (eller ett rum och utsidan) öppnar en liten meny: **Vägg**, **Öppen (ingen vägg)**, **Glas** (en utfackningsvägg) och **Räcke**. Håll ner <kbd>Shift</kbd> för att ge valet till hela gränsen mellan de två rummen. *Vägg* är den vägg Lapin räknar ut: en skalvägg på konturen, bärande på en axel, en innervägg på övriga ställen; *Väggtyp* i menyn ställer du in själv. En gräns med ett eget val ritas i sin stil med en punkt i mitten.

![Gränsmenyn på övervåningen: en bit glasad, och med Shift hela gränsen mellan två rum](shots/shell-roles.webp)

![På en våning delad av en diagonal linje, en bit av den glasad](shots/shell-roles-cut.webp)

![En lutande östra fasad, en linje tvärs över x och en diagonal linje som stannar vid den: tre ytor](shots/shell-cut.webp)

![En diagonal linjes ände släppt på axeln vid x 6, sedan dess kropp flyttad en halv meter](shots/shell-diagonal.webp)

![Byggt: den lutande väggen, den diagonala innerväggen och ett rum per yta](shots/shell-cut-built.webp)

Ett **uteutrymme** (en terrass, en loggia) stannar utanför den uppvärmda konturen; skalväggarna går runt det. Panelen listar rumsprogrammet: varje rum med sin färg och sin area på den här våningen mot sin målyta.

**Avancerat.** Under huven är linjerna **knivar** (vertikala snitt genom kroppen) och ytorna består av **celler**. *Visa celler och linjer* märker varje cell med dess ID (`2.A`: vad som begränsar dess sydvästra hörn, så som anteckningsböckernas `assign`-rader namnger den) och listar knivarna med sina referenser: en axel (`B`), en axel och en förskjutning (`B + 1.20`, den följer axeln), ett anteckningsboksvärde (`B + hall_w`, Kör alla flyttar den), eller fri (`5.40`). En markerad knivs referens, förskjutning eller läge, våningar och ändar kan skrivas in där; en kniv som hålls av ett hänglås lyder `k1 + 1.50` eller `N face − 0.90`. Ett läge som ett hänglås ger behålls exakt, utanför 10 cm-modulen om det behövs, och kontrollerna listar det som information. *Stomnätets axlar skär varje våning* (axlarna skär varje våning av sig själva), *Nya knivar på varje våning* och *Lägg till ett rum i programmet* (ett rum utan yta ännu) finns där också.

![En linje med förskjutning från axel 2: måttet till dess axel visas under planen](shots/shell-knife-offset.webp)

![Visa celler och linjer: cellernas ID:n och knivarnas lista med sina referenser](shots/shell-knives.webp)

När ett rum väl har celler placerar bygget ut dess dörrar och fönster efter funktion, precis som [rumsplaneringen](space-layout.md) gör. En trappa i programmet byggs som en trappa.

## Kontroller och Förbättra

Under stegen visar **kontrollerna**, alltid synliga, ✓ eller ✗ efter varje ändring: kraven, uttryckta som meningar (*Kök intill Vardagsrum*), varje rums målyta (netto, inom 10 %), trappan på samma plats på varje våning, Lapins vägledande minimimått när ett rum saknar dem, de ytor på våningen som ännu inte namngivits, och på en vind dess ytor efter fri höjd.

- **Lägg till ett krav…** väljer två rum och hur de förhåller sig till varandra: intill, öppet mot, skilt från, har dörr till, ovanför, eller vetter mot ett väderstreck. Krysset × bredvid ett krav tar bort det. Under **Avancerat** är kraven [rumsplaneringens](space-layout.md#requirements) textrader (`kitchen ~ living`, `bed1 facade S`, `bath over bath`, en bredd, en area).
- **Förbättra** föreslår bättre lägen för de linjer som ritats fritt och de med en förskjutning, mot rummens målytor, bredder och proportioner (en linje på en axel, vid ett anteckningsboksvärde samt konturens sidor ligger kvar). De linjer som skulle flyttas listas och ritas streckade i grönt; *Acceptera* behåller dem, *Kassera* slänger dem.

## Vindar, tak och dubbelhöjder

**Vind.** När kroppens översida lutar över en våning läses varje cells **fria höjd** av från kroppen och kontrollerna räknar våningens area i tre band: vid 2,20 m eller mer, mellan 1,80 och 2,20 m, under 1,80 m. Detta är Lapins vägledande värden, inte en norm: skriv in dina egna gränser bredvid dem (pilen sätter tillbaka Lapins). Ett rums **nettoarea** utelämnar det låga bandet och räknar mellanbandet fullt ut (Lapins vägledande regel; andelen av varje band ställer du in själv, 0 till 1). Dess rumsstämpel, förteckningar och IFC-mängder (`NetFloorArea`, banden i `Lapin_SpaceClearHeightQuantities`) läser det talet. I Python: `.attic_counts(low=0, reduced=0.5)`.

![En vind under en sadeltakskropp: areorna efter fri höjd, och den västra ytan öppnad som dubbelhöjd](shots/shell-attic.webp)

## Utseende

**Tak.** Utseende visar det tak som kroppens lutande ytor föreslår (pulpettak, sadeltak eller valmat tak, med sin medellutning); *Använd kroppens tak* skriver in det i skalets regler, och huset får det på sin översta våning.

![Taket som kroppen föreslår](shots/shell-roof.webp)

**Stil.** Stilarna är **kort**, vart och ett med en bild ritad utifrån sina regler: **Modern**, **Traditionell** (putsade tegelblock, sadeltak, vita bågar), **Tegel** (fasadtegel, valmat tak, mörkbruna bågar) samt projektets egna; *Lapins standard* bygger utan någon. Klicka på ett kort så byggs huset i den stilen. Under det valda kortet finns tre fält: **Väggtjocklek** (ytterväggarna; en vägg med skikt behåller dem, dess kärna tar skillnaden), **Tak** (platt med parapet, sadeltak, valmat, inget) och **Karmars färg** (fönster och ytterdörrar). Att ändra ett fält sparar projektets egen kopia av stilen, som går före Lapins. De värden Lapin levererar med är vägledande.

![Steget Utseende: stilarna som kort, Traditionell vald med sina tre fält](shots/shell-style-cards.webp)

**Avancerat → Redigera stilar…** visar och ändrar en stils regler i sin helhet: väggtyper efter roll, bjälklaget, dörrar och fönster efter funktion, trappan, uteutrymmen, taket.

![Dialogrutan Layoutstilar: en stils namn och dess regler](shots/shell-styles.webp)

Reglerna skrivs som i en anteckningsboks bygge (se [Python-skript](python.md)), till exempel:

```json
{ "types": { "shell": 0.38, "partition": 0.10 }, "slab": 0.2, "roof": { "kind": "hipped", "pitch": 35 } }
```

Skalets egna regler går före dess stil, nyckel för nyckel. Ett rum kan bära en egen stil på sin programrad (`living = room Living 25 style=glazed-south`).

**Modern**, Lapins egen stil (märkt *inbyggd*), bygger samma rum som ett modernt hus: ett platt tak bakom en 0,60 m parapet, 380 mm värmeisolerande block i ljus puts, vardagsrummet glasat från golv till tak med skjutbara panoramafönster mot söder, höga smala fönster i sovrum och arbetsrum, en dubbelhöjds ytterväggar i glas, terrasserna med glasräcken, en entrédörr i ek under ett platt skärmtak, antracitfärgade bågar. För att ändra den sparar du den i *Redigera stilar…* (projektets kopia vinner) eller under ett annat namn; i en anteckningsbok `casa.style("Modern")`. Måtten och andelarna är vägledande.

![Ett hus byggt från skalet i stilen Modern: ett platt tak bakom en parapet, vardagsrummet glasat mot trädgården, en glasad dubbelhöjd, glasräcken på terrassen](shots/shell-modern.webp)

## I en anteckningsbok

En anteckningsboks **layoutcell** kan hämtas från skalet. Dess första rad namnger det, och cellen innehåller bara det den lägger till: rum, vilka celler de tar, krav och roller. Knivarna förblir skalets.

```
shell: Shell 1
living  = room Living 50 "Living room"
kitchen = room Kitchen 25
assign L1 living: 1.A, 1.B
assign L1 kitchen: 2.A
need kitchen ~ living
```

`assign` namnger en våning (dess namn, eller `L1`, `L2`… från skalets lägsta våning), ett rum och dess celler. Cellen ritas skrivskyddad; *Redigera skal* bredvid den öppnar skalets redigeringsläge. En kniv vid ett anteckningsboksvärde (`hall_w`) hämtar anteckningsbokens tal vid Kör alla. Att bygga cellen skriver dess rum och krav in i skalet och bygger skalet, med samma id:n: skalet är länken mellan projektet och anteckningsboken.

![En anteckningsboks layoutcell hämtad från skalet, dess rum angivna med assign-rader](shots/shell-notebook.webp)

I kod ger `style("Brick house", roof={"pitch": 30})` en projektstil med en lokal ändring, och `lapin.styles.save(name, rules)` skriver en.

Linjernas referenser och mått finns i Python också: `body.knife("x", ref="k1", offset=1.5)` (1,50 från en annan linje), `body.knife("y", ref="face:N", offset=-0.9)` (0,90 innanför varje vånings norra fasad), `body.dims("k2", "Ground floor")` (de temporära måtten som data), `body.set_dim("k2", to="k1", value=1.37)`, `body.lock("k2", to="k1")` och `body.unlock("k2")`.

**Se skriptet bygga det.** I en Python-anteckningsbok öppnar `body.show("knives")` (eller `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) skalet i fönstret så som redigeringsläget visar det, på det steget och den våningen, och fortsätter att följa det: varje ändring som nästa celler gör ritas av sig själv i plan, i 3D och i panelen. De gamla stegnamnen öppnar de nya stegen: `body` öppnar Form, `knives` Rum med dess celler och linjer visade, `rooms` och `roles` Rum, `style` och `roof` Utseende. Panelen säger *Följer skriptet*; <kbd>Esc</kbd> eller **Klar** lämnar den och tillämpar ingenting. Om du ändrar skalet själv medan det följer behålls dina ändringar och det slutar följa tills du trycker på Klar eller Avbryt.

![Skalet följs medan ett skript skär det: kniven skriptet skapade ritad av sig själv](shots/shell-show.webp)

![Steget Form i 3D: varje vånings snitt av kroppen vid dess plansnitt, knivarna på varje våning](shots/shell-show-3d.webp)

## Det byggda huset

Skalet bygger väggar på sina konturer och sina knivar (på en axel en bärande vägg, annars en innervägg), ett bjälklag på varje våning och ett rum per cell, genom samma bygge som [rumsplaneringen](space-layout.md). När det byggs igen behåller varje element sitt ID; när ingenting ändrats byggs ingenting om.

![Byggt: väggar på konturen och knivarna, ett rum per cell](shots/shell-built.webp)

**En grupp, ändrad genom skalet.** Allt som skalet bygger (väggar, bjälklag, rum, dörrar, fönster, trappor, tak, en terrass golv och räcken) är en enda grupp, namngiven efter skalet, samma grupp vid varje bygge. Ett klick på något av det markerar gruppen; **dubbelklicka** på den (eller markera den och tryck på <kbd>Tab</kbd>, eller använd verktyget igen) för att komma tillbaka till redigeringsläget. Dess element ändras bara genom skalet: att flytta, byta namn på, byta typ på eller radera ett av dem nekas med ett meddelande som säger vart du ska gå (dubbelklicka på huset, eller Upplös). Högerklick → **Redigera grupp** låter dig fortfarande markera dem ett och ett för att läsa deras egenskaper; vart och ett vet vad det byggdes för: en vägg sin kniv eller sida, ett rum sina celler. En kopia av ett av dem är ett eget vanligt element.

**Upplös.** Högerklick → **Upplös** (eller *Upplös* i gruppens egenskaper) gör dess element till vanliga Lapin-element utan koppling till skalet, i ett ångringssteg, efter att ha frågat. Skalet stannar kvar i projektet, obygget: att bygga det igen skapar nya element i en ny grupp, så flytta eller radera de upplösta först (de skulle annars stå där de nya hamnar). Att radera skalet lämnar dess element vanliga på samma sätt. IFC-exporten skriver alltid skalets element som vanliga element: ingen grupp och ingenting av skalet.

![Skalets grupp markerad: Redigera skal, Redigera grupp och Upplös i dess egenskaper](shots/shell-group.webp)

**Äldre projekt.** Ett skal byggt före den här regeln kan innehålla väggar som du flyttat för hand. Första gången du öppnar dess redigeringsläge tas de in så som de står: en kniv hamnar exakt där dess vägg står, en sida skjuts ut till sin vägg, och en vägg flyttad från en axel, eller något annat du ändrat för hand, behålls så som det står. Ingenting efterfrågas, och huset byggs likadant.

## Vad som inte finns ännu

- Förbättra (Justera) på en layoutcell hämtad från ett skal nekas: använd Förbättra i skalets redigeringsläge eller `.adjust()`.
- Gränsmenyn finns bara i plan; i 3D ritas gränserna men kan inte klickas på.
- I 3D flyttas en yta på sin egen vånings band (eller med <kbd>Shift</kbd>, denna våning och de ovanför); flera våningars ytor dras inte samtidigt.

I Python läser `lapin.shell.get("Shell 1")` konturer, knivar och celler per våning; `.knife("x", axis="B", offset=1.2)` lägger till en kniv, `.inputs(hall_w=1.5)` ger anteckningsbokens värden, och `.room("living", "Living", 28)` och `.assign("Ground floor", ["1.A", "1.B"], "living")` ger celler till ett rum, `.needs("kitchen ~ living")` anger kraven, `.build()` bygger det, och `lapin.layout_from_shell("Shell 1")` returnerar rumsplaneringens text som skalet bygger utifrån; se [Python-skript](python.md).
