---
title: Material, texturer och skrafferingar
order: 90
summary: Ställ in varje materials färg, skrafferingar och fogar, lägg din egen bild på det och ta in dina egna .pat-skrafferingsmönster.
---

**Hantera → Material** listar projektets material. Välj ett för att ändra det. Dra i dialogrutans nedre högra hörn för att göra den större: materiallistan växer med den och fälten till höger anpassar sig. **Materialstandarder…** högst upp öppnar standarderna; deras knapp **Tillbaka till Material** tar dig tillbaka till samma material.

![Dialogrutan Material](shots/materials-dialog.webp)

## 3D-utseende: hur ett material renderas

Fliken **3D-utseende** anger hur materialet ser ut i 3D och i de renderingsprogram du exporterar till. Fliken **2D-grafik** ställer in skrafferingar, fyllningar, linjer och pennor; se [Materialgrafik](material-graphics.md).

![Ett materials utseende med förhandsgranskning i realtid](shots/material-appearance.webp)

- **Färg** och **Textur**: en ritad textur (tegel, träplankor, plattor…) eller en egen bild. Pilen bredvid färgen öppnar färgrutorna: senaste färger, projektets palett och dina egna, med **Lägg till färgerna från använda material** (se [Färgrutor](interface.md#colour-swatches)). **B** och **H** anger hur stor en ruta ligger på modellen i meter; **Rotation** vrider den; **Texturprojektion** anger hur den läggs på (se [Texturprojektion och justering](#texturprojektion-och-justering)).
- **Ytfinhet (Råhet)**: 0 är en spegel, 1 är krita. **Metallisk**: 1 för obehandlad metall (eloxerad aluminium, stål, krom), 0 för allt målat eller pulverlackerat, trä och sten.
- **Transparens**: hur mycket som lyser igenom. Vid 100 % syns varken ytorna eller deras kanter i 3D (en luftspalt mellan två tegelskal). **Glas (transmission)** och **Brytningsindex (IOR)** (1,52 för glas) får glas att bryta ljus i en renderare.
- **Självlysande** ger ifrån sig ljus, som en lampskärm eller diffusor.

Sfären visar resultatet direkt. Det du inte ställer in hämtas från namnet: ett material som heter *glass* är genomskinligt, *steel* är metalliskt, *parquet* och *laminate* är träplankor. **Utseende från namnet** tar bort dina värden igen.

## Texturprojektion och justering

En textur läggs på ytorna med en **projektion**, densamma i 3D-vyn och i varje 3D-export (GLB, glTF, USDZ, DAE, FBX, OBJ), så att en rendering visar samma sak som 3D-vyn.

- **Lådprojektion** (det alla material hade, och fortfarande standard): varje yta tar texturen från sin närmaste sida: ett bjälklag ovanifrån, en vägg framifrån eller från sidan.
- **Plan**: ett enda plan för hela elementet. På en vägg löper det längs väggens axel och uppåt, oavsett väggens riktning, så att en vägg i 45° visar sina brädor rakt; dess ändar och ovansida sträcks ut.
- **Cylindrisk**: runt en lodrät axel, för runda pelare och böjda väggar (runt väggens eget centrum). Texturen behåller sin storlek i meter på båda sidorna av en böjd vägg; ovansida och undersida läggs platt.
- **Sfärisk**: runt elementets mittpunkt, för kupoler och klot.

Ställ in ett materials projektion i Hantera → **Material** → **3D-utseende** → **Texturprojektion**. En vägg kan lägga vart och ett av sina skikt på sitt eget sätt: markera väggen och klicka på penseln bredvid ett skikt under **Skikt**. Där anger du skiktets **Texturprojektion** (tom: materialets), dess **Texturens origo**, **längs (u)** väggen från dess början och **uppåt (v)** från skiktets underkant, på samma sätt som skrafferingens origo ställs in i 2D-grafiken, samt dess **Texturens rotation**, som läggs till materialets. Plattorna eller beklädnaden börjar då hela vid den punkten på alla markerade väggar på en gång (ett ångra-steg). Pilen bredvid rotationen återställer materialets.

![Ett väggskikts textur: dess projektion, origo och rotation](shots/layer-texture.webp)

## Från biblioteket

**Från biblioteket…** erbjuder färdiga material: metaller (aluminium RAL 7016 antracit, eloxerad, stål, koppar…), glas (klart, blått, grönt, grått, frostat, reflekterande), träslag som plankor, betong, tegel, puts och färg, kakel och sten, plast och textil. Ett klick lägger till ett i projektet; ändra det som vilket annat material som helst.

![Materialbiblioteket](shots/material-library.webp)

## Data: beskrivning, parametrar, hur det mäts

Fliken **Data** innehåller det materialet uppger om sig själv. Du skriver det en gång; varje typ som materialet ingår i läser det: uppbyggnadsetiketten, mängdavtagningen, kalkylen och IFC-exporten.

![Ett materials data: dess beskrivning, parametrar, hur det mäts och katalogtjocklekar](shots/material-data.webp)

- **Beskrivning**: föreskriftstexten, på flera rader (*Mineralullsskivor, λ = 0,035 W/mK, fästa med plugg*). En uppbyggnadsetikett skriver denna i stället för namnet.
- **Parametrar**: ett namn, en typ och ett värde, precis som på element. **Lägg till en vanlig…** erbjuder **Värmekonduktivitet λ**, **Ånggenomgångsmotstånd μ**, **Densitet** och **Specifik värmekapacitet c**, som exporteras till IFC under sina standardnamn (*Pset_MaterialThermal.ThermalConductivity*, *Pset_MaterialHygroscopic.UpperVaporResistanceFactor*, *Pset_MaterialCommon.MassDensity*, *Pset_MaterialThermal.SpecificHeatCapacity*, i SI-enheter), samt **Brandteknisk klass** och **Tryckhållfasthet**, som förblir dina egna. Dina egna parametrar exporteras till IFC som *Lapin_Material*.
- **Mäts efter** anger hur **Konstruktion → Mängdavtagning** (per material) och kalkylen räknar det: **area** (m², en rad per tjocklek: skivor, isolering, tätskikt), **volym** (m³: betong, makadam, avjämning), **massa** (kg, utifrån dess densitet) eller **antal** (stycken av en skiva i den storlek du anger). Om fältet lämnas tomt mäts det på samma sätt som sina element.
- **Katalogtjocklekar (mm)**: de tjocklekar som tillverkaren erbjuder, till exempel *50, 80, 100, 150, 200, 240*. Skikttabellerna i **Väggtyper** och **Bjälklagstyper** föreslår dem bredvid tjockleken (du kan fortfarande skriva en annan), och ett skikt med en annan tjocklek markeras med en varningssymbol.

**Värmekonduktivitet λ** är det värde Lapin använder för värmemotstånd och U-värde för väggar, bjälklag och tak; ett material utan detta värde hämtas från namnet, markerat som vägledande, eller lämnar U-värdet ofullständigt (se [Värmemotstånd och U-värde](walls.md#thermal-resistance-and-u-value)).

IFC-exporten skriver beskrivningen som materialets Description och parametrarna som dess property sets; en import läser tillbaka dem, även från ett annat programs fil.

## Data för många material samtidigt: Importera data… och Exportera data…

När uppgifterna finns i en leverantörs blad eller ditt kontors kalkylblad behöver du inte skriva in dem material för material. **Exportera data…**, i kolumnen under materiallistan, sparar varje material som en rad i en Excel-arbetsbok (**CSV** bredvid sparar samma tabell som CSV): **Material**, **Kategori**, **Beskrivning**, en kolumn för varje parameter som materialen har, och **Id** sist. Fyll i den, lägg till kolumner och låt sedan **Importera data…** läsa in den igen.

![Materialdata från ett kalkylblad: matchade rader, kolumnernas mål, förhandsgranskning rad för rad](shots/material-import-data.webp)

- **Rader** hittar sitt material via **Id** när filen har ett sådant, annars via **namn**, oavsett skiftläge och mellanslag (*eps 100  f* är *EPS 100 F*). En fil med en Id-kolumn och ett ändrat namn byter namn på materialet.
- **Rader utan motsvarande material** hoppas över som standard; välj **Skapa** för att lägga till dem som nya material.
- **Kolumner** är parametrar utifrån sina rubriker. *Pset_MaterialThermal.ThermalConductivity* går till det standard-property setet (endast dess egna egenskapsnamn, i SI-enheter); varje annat *Set.Namn* går till en egen uppsättning; en ensam rubrik är en av materialets egna parametrar. De vanliga hittas genom sina namn och symboler, på samma sätt som **Lägg till en vanlig…** lägger in dem: *λ*, *Thermal conductivity*, *Density*, *ρ*, *μ*, *E*, *Young's modulus*, *fck*, *fy*, *Reaction to fire*.
- **Enheter** inom parentes efter en rubrik räknas om till den enhet värdet lagras i: *E (GPa)* går in i **Elasticitetsmodul** i MPa, *λ (mW/(m·K))* till W/(m·K), *Density (t/m³)* till kg/m³, *Pset_MaterialMechanical.YoungModulus (MPa)* till pascal. En enhet skriven direkt i cellen (*31 GPa*) går före rubrikens.
- En **tom cell** lämnar värdet som det var; materialets övriga parametrar ligger kvar.

Förhandsgranskningen räknar **matchade**, **nya** och **överhoppade** rader, anger **vart varje kolumn går** och listar varje värde som inte är ett tal eller varje rubrik som inte tillhör en standarduppsättnings egenskaper, med dess radnummer. **Importera** ändrar allt i ett enda ångra-steg. Samma tabell finns under **Hantera → Dokument → Importera materialdata…** ([Importera tabeller](tables.md)).

## Ett material för alla karmar och allt glas

Nya dörrar och fönster görs av delade material, del för del: **Fönsterkarm**, **Dörrkarm**, **Glas**, **Dörrblad**, **Fönsterbänk** och **Beslag**. Ändra **Fönsterkarm** en gång så ändras varje fönsterkarm.

För att använda andra material öppnar du **Arkitektur → Dörrar och fönster**, väljer **Karmmaterial**, **Glasmaterial** och de övriga för en typ och klickar på **Använd för alla fönster** (eller **Använd för alla dörrar**). Varje typ av det slaget tar över dem i ett enda ångra-steg. Utfackningsväggar har också ett karm- och ett glasmaterial.

![Delarnas material i dörr- och fönsterkonfiguratorn](shots/joinery-materials.webp)

## Duplicera, ersätt, markera

- **Duplicera** kopierar ett material under ett nytt namn.
- **Ersätt med** ett material och klicka på **Ersätt**: varje skikt, typ, dörr, fönster och element som använde det första använder nu det andra, i ett enda ångra-steg. **Ersätt och ta bort** tar även bort det första. Ett material som används kan inte tas bort på annat sätt.
- **Markera element** markerar varje element med en del i materialet.
- **Sök material** och kategorilistan filtrerar listan.

## Material för rendering

Twinmotion, Lumion, Enscape, Blender och andra renderare byter material efter namn. Lapin skriver varje material **en gång, under sitt eget namn**, med dess färg, textur, råhet, metalliskhet och glas, och delar upp varje elements nät per material.

1. Namnge dina material så som du vill ha dem i renderaren, till exempel *Aluminium RAL 7016 antracit* för alla karmar och *Glas blåtonat* för allt glas.
2. **Arkiv → Exportera → Exportera 3D (glTF, USD, DAE)…** och välj **GLB** (rekommenderas: en fil med texturer, exakta namn och glas), **USDZ**, eller **OBJ + MTL** (en .zip med texturerna; mellanslag i namn blir understreck).
3. Importera filen till renderaren. Varje karm delar där ett och samma material; byt ut det en gång mot renderarens egen metall, så ändras alla karmar.

![Ett hus med mörkgrå karmar och blått glas](shots/materials-render-3d.webp)

IFC-exporten namnger också varje materials ytstil efter det, med dess transparens och hur det reflekterar ljus. Dörrar och fönster bär även sina material del för del: en materialuppsättning med namnen **Frame**, **Sash**, **Glazing**, **Panel**, **Board** och **Hardware**, på varje dörr och fönster samt på dess typ, så att en visare eller renderare som läser IFC hittar karmens metall och glaset per del. Att importera en sådan fil (från Lapin, eller från ett annat program som skriver IFC4:s **Lining**, **Framing** och **Glazing**) ger dörr- och fönstertyperna dessa material igen.

En IFC-fil från ett annat program tar med sig sitt genomskinliga glas: transparensen i ett materials ytstil, eller i stilen på en kropp, blir materialets **Transparens** (en kropps stil ger sin del ett material namngivet efter stilen). Själva den importerade filen ändras aldrig.

## Vad ett material ställer in

Skrafferingsfärg, linjebredd, linjetyp, opacitet och halvton, bakgrund och andra mönster, snittkontur, mönster i verklig storlek, steg efter skala och materialstandarder beskrivs i [Materialgrafik](material-graphics.md). Ett skikt i en väggtyp kan ritas med egna linjer före materialets, efter skala: **Pennor efter skala** i [Väggtyper](walls.md#wall-types). Listan nedan sammanfattar vad ett material ställer in.

- **Färg (3D)** och de ytor som ritas på det i 3D. Lapin gissar dem utifrån namnet, till exempel ett tegels skift eller plattors rutnät. **Ändar** och **Ovansida och undersida** kan se annorlunda ut än ytorna.
- **Skraffering** för varje ställe där det ritas: skuret i en sektion, skuret i en plan och sett i en elevation. Var och en har sin skala, vinkel, justering, fyllning och penna. En **SOLID**-skraffering fyller i med sin fyllningsfärg (**Fyllning → färg…**, till exempel gult för isolering), i planer, sektioner, ritningsblad och 3D-snittet; utan fyllning blir den svart. Tills du anger en annan tar ett snitt det mönster namnet antyder, på samma sätt som Revits standardmaterial: tegel, murverk och sten 45°-linjer (MASONRY), betongblock och lättbetong ett diagonalt kryssmönster (BLOCK), betong, platsgjuten eller armerad, prickad (CONCRETE), cellplastisolering (EPS, XPS, PIR) ett fint kvadratnät (RIGID), mineralull BATT, gips och puts en finprickning (GYPSUM), sand en tät prickning (SAND), trä WOOD, plywood, OSB och KL-trä WOODCROSS, stål STEEL, jord EARTH, grus GRAVEL, plattor TILES; glas, luft, färg, tätskikt och alla andra namn inget. Tegelskift hör till en elevation. Projekt skapade tidigare behåller de skrafferingar de hade. En elevation eller sektion skrafferar de ytor den ser med elevationsskrafferingen där inget närmare döljer dem (Vyer, Ytskrafferingar); tills du anger en egen föreslår namnet en (tegel BRICK, sten STONE, trä BOARDS, plåtbeklädnad VERTICAL), aldrig isoleringens BATT.
- **Kategori**, till exempel ytskikt, isolering eller stomme. Vystilarna använder den för att utelämna ytskikten i en konstruktionsvy.
- **Ritas som**: det som projektets materialstandard ritar det som, oavsett vilket språk namnet är skrivet på. Som standard (*efter sitt namn*) läser standarden namnet på engelska eller rumänska, och sedan version 1.2 av Lapins standard även på italienska. Ett namn den inte känner igen, eller ett som feltolkas (ett italienskt *Conglomerato bituminoso* är asfalt, inte det tätskikt som *bituminoso* skulle antyda), ritas som den sort du väljer: betong, armerad betong, murverk, block, sten, stål, trä, isolering, tätskikt, glas, puts, plattor, sand, grus, jord, asfalt, elastomer eller ingenting. Materialets egen grafik kommer fortfarande först.
- **Tätskikt** ritar ett tunt skikt som en streckad linje i stället för ett band.
- **Rita fogar.** Som standard fortsätter ett material från ett element till nästa utan linje, som två väggar i linje, puts över två våningar eller en böjd vägg som mjukt övergår i en rak (där två ytor möts tangentiellt; ett hörn, även ett litet mellan två raka väggar, behåller sin linje). Kryssa i den för att rita fogen. När det element det fortsätter in i är dolt i 3D-vyn (dess våning bortvald, elementet dolt, snittboxen tar bort det) fortsätter inget där längre, så linjen ritas: en vägg över en dold våning behåller sin nederkant. Ritningsblad och deras PDF följer samma regel som 3D-vyn, även en 3D-vy placerad på ett ritningsblad och sedd i vinkel. En böjd yta visar sin kontur där den vänder bort från dig, i 3D-vyn liksom på ritningarna (linjen flyttar sig när du roterar vyn).

  ![En böjd vägg som mjukt övergår i en rak: ingen linje där de möts](shots/tangent-seam.webp)
- **Förenas med andra element.** På som standard: element av detta material förenas där de möter andra. Väggar möts i sina hörn och balkar i pelare, snittordningen låter ett element skära ett annat (en pelare genom en balk, en balk in i ett väggavslut) och en ritning slår ihop snitten av angränsande element av samma material till en yta. Kryssa ur den för delar som måste behålla sin form, såsom stålbalkar eller trätakstolar. Deras element förenas då inte automatiskt, inget skär dem och de skär inget, och planer och sektioner ritar vars och ens egen kontur. En balk stannar vid sidorna av de pelare dess ändar vilar i, men löper hel genom en pelare den passerar. Att kryssa ur den tar bort fogarna på väggar, balkar och grundmurar som huvudsakligen består av detta material; att kryssa i den igen förenar dem med vad de möter. Du kan ångra båda i ett enda steg. Bibliotekets stål- och trämaterial förenas som standard, precis som förut.

## Texturuppsättningar

Fliken 3D-utseende erbjuder åtta **texturuppsättningar**: fotograferade material med deras relief, från [ambientCG](https://ambientcg.com) (CC0, fria för all användning). De är rött tegel, betong, puts, ett trägolv, vita plattor, gatsten, borstat stål och textil.

Klicka på en bild för att lägga den uppsättningen på materialet. I ett enda steg, och ett ångra-steg, får materialet fem kartor:

- dess färgbild;
- dess **normalkarta** (reliefen);
- dess **råhetskarta** (var det är blankt, var det är matt);
- dess **ocklusionskarta** (skuggan i fogar och fördjupningar);
- dess höjdkarta, bevarad som **bumpkarta**.

De läggs i uppsättningens verkliga storlek: teglet är 2,4 × 1,2 m per ruta, så tegelstenarna blir lika stora som verkliga tegelstenar. **Ytfinhet (Råhet)** nedan ställs in på 1, eftersom den multiplicerar råhetskartan.

![Material → 3D-utseende: texturuppsättningarna, Rött tegel valt](shots/texture-sets.webp)

Uppsättningens bilder kopieras in i projektet, några hundra kilobyte vardera. Projektet ser sedan likadant ut på en annan dator och i webbläsaren, och 3D-exporterna samt IFC bär med sig dem. Två material med samma uppsättning delar en enda kopia. **Ta bort kartorna** tar bort alla fem kartorna, och materialets färg och ritade textur visas igen.

Kartorna syns i vyerna **Medium** och **Realistisk** (Vy → Visningskvalitet). Vyn **Ritning** behåller sitt platta utseende: färgbilden och reliefen, utan råheten och skuggan. Se [Realistisk, med solen](views.md#realistic-with-the-sun) för en tegelvägg i lågt solljus.

## Egen bild på ett material

Ett material kan bära en egen bild: ett foto av det verkliga teglet, träet eller stenen.

1. Välj materialet och klicka på **Egen bild → Importera bild…**. Välj en PNG- eller JPEG-fil.
2. Ange **B** och **H**: hur bred och hur hög, i meter, en upprepning av bilden är på modellen. Bilden upprepas över ytorna.

![Ett materials egen bild, lagd i 1,2 × 1,2 m](shots/own-image.webp)

Bilden visas i 3D-vyn och sparas inuti projektfilen. Den följer också med i 3D-exporterna: **GLB**, **glTF** och **USDZ** bär med sig den. **DAE** och **USDA** är enstaka filer utan plats för bilder, så de behåller materialets färg.

![Samma hus med materialets egen bild i 3D](shots/own-image-3d.webp)

Bilder större än 2048 pixlar förminskas till den storleken när du importerar dem. Papperskorgsknappen tar bort bilden från materialet.

**På ritningsblad och ritningar.** Ritningar, ritningsblad och deras PDF fyller ytor med jämna färger, inte med bilder. Ett material med en bild (sin egen eller en texturuppsättnings) och utan egen färg fylls med bildens **medelfärg**: ett tegelfoto skrivs ut som tegelrött, inte grått, i en 3D-vy med materialens färger på ett ritningsblad, och i ett snitt vars fyllning är materialets färg. Lapin räknar ut den färgen när bilden kommer in, och för bilder som redan finns i ett projekt första gången det öppnas i den här versionen (ett steg i ångra-listan, *Bildfärger*). En färg du anger i **3D-utseende** kommer alltid först, så ge materialet en sådan när medelfärgen inte är den färg du vill ha på papper.

### Trädekorer och fiberriktning

En skivas fiberriktning (se [Fiberriktning, detaljtyp och detaljlistan](studio-parts.md#grain-part-type-and-the-part-list)) avgör åt vilket håll en träbild ligger på den. Lapins regel är enkel: **i ett materials egen bild löper fiberriktningen från vänster till höger**, längs bildens bredd. Om din bild har sin fiberriktning uppifrån och ner ska du ange det i stället för att vrida bilden: ställ in **Fiberriktning i bilden** (bredvid **Rotation**, som visas så snart materialet har en egen bild) på **Lodrät (uppifrån och ner)**.

Vad detta innebär när du skapar ett material från en tillverkares dekor (en melaminskiva från Egger, Kronospan eller liknande):

- Dekorbilder från tillverkarna är oftast inskanningar av skivan med fibrerna längs bildens långsida. Titta på din bild: om den är bred med fibrerna från vänster till höger lämnar du **Fiberriktning i bilden** på **Vågrät**; om den är hög med fibrerna uppåt väljer du **Lodrät**. Du behöver inte rotera filerna i ett bildprogram, och alla behöver inte ligga åt samma håll: varje material anger hur dess egen bild löper.
- Ange **B** och **H** till den verkliga storlek bilden visar (tillverkarens mått för skanningen), så att ådringsmönstret upprepas i rätt skala.
- Lämna **Rotation** på 0 för dekorer. Rotation vrider bilden överallt, även på väggar och på skivor utan angiven fiberriktning; **Fiberriktning i bilden** talar bara om för Lapin åt vilket håll träet löper i bilden.
- På en skiva vars fiberriktning är angiven (i dess avsnitt **Skiva**, i Detaljredigeraren, eller vriden med **Rotera fiberriktning**) läggs bilden så att dess fiberriktning följer skivans fiberriktning: uppåt på en lucka med lodrät fiberriktning, tvärs över den med vågrät. På en skiva utan angiven fiberriktning, på konfiguratorns skåpinredning och på alla andra element läggs bilden som förut, längs modellens axlar.
- Bilden gäller bara utseendet. Detaljlistan, kapmåtten (längd längs fibrerna × bredd) och STEP-skivorna för nesting hämtas alltid från skivans fiberriktning, aldrig från bilden, så ett CNC-program får samma fiberriktning oavsett hur bilden skannades.

## Normal-, bump-, råhets- och ocklusionskartor

Under den egna bilden kan ett material ta emot fyra kartor, var och en en egen PNG eller JPEG (en texturuppsättning ger alla på en gång):

- **Normalkarta**: den lila-blå bild som renderare och textursajter ger med ett material (tangent space, grönt uppåt, som glTF läser den). Ytorna skuggas som om de hade dess relief: ett tegels murbruksfogar, ett träslags ådring, en stens grovhet.
- **Bumpkarta**: en gråskalebild där vitt är högt och svart lågt. Ytorna skuggas som upphöjda där den är ljus.
- **Råhetskarta**: en gråskalebild där vitt är matt/strävt och svart är blankt. **Ytfinhet (Råhet)** multiplicerar den, som glTF gör: vid 1 tas bilden som den är.
- **Ocklusionskarta**: en gråskalebild där vitt är öppet och svart är instängt. Omgivningsljuset når de mörka delarna i mindre grad, som i en fog mellan tegelstenar.

Klicka på **Importera bild…** bredvid en av dem och välj filen. Alla läggs på modellen precis som den egna bilden, med **B** × **H** och vridna med **Rotation**; en första karta på ett material utan storlek ger det en bredd på 1 m och höjd efter bildens proportioner. **Styrka** anger hur kraftigt normal- och bumpkartan syns (1 som bilden anger, 0 platt, upp till 10) och hur mycket ocklusionskartan mörkar ner (0 till 1). Förhandsgranskningssfären och 3D-vyn visar dem, och papperskorgsknappen tar bort en karta. Råhets- och ocklusionskartorna syns bara i vyerna Medium och Realistisk.

I exporterna:

- **GLB** och **glTF** bär normalkartan som materialets normaltextur i angiven styrka och ocklusionskartan som dess ocklusionstextur. Råhetskartan följer med som metallic-roughness-textur när materialet inte är en metall. En gråskalebild skulle få en metalls metalliskhet att följa dess råhet, så en metall utelämnar den.
- **USDZ** packar kartorna bredvid modellen och kopplar normal-, råhets- och ocklusionskartorna till ytan.
- **OBJ + MTL** skriver normalkartan som `norm`, bumpkartan som `map_Bump` med sin styrka (`-bm`) och råhetskartan som `map_Pr`. Ett material med en normalkarta och utan bumpkarta skriver normalkartan även som `map_Bump`, där Blender och de flesta renderare läser den.
- glTF har ingen bumpkarta, så GLB, glTF och USD utelämnar den; **DAE** och **USDA** bär inga bilder alls, så inga kartor följer med dit.
- **IFC** bär med sig varje karta inuti filen som texturer på materialets ytstil (`IfcSurfaceStyleWithTextures`, en `IfcBlobTexture` per karta i rutans storlek). Ett projekt som exporteras till IFC och öppnas igen i Lapin får tillbaka sina kartor.

## Dina egna skrafferingsmönster (.pat)

**Importera .pat** läser in en AutoCAD-fil med skrafferingsmönster. Varje mönster i den läggs till i projektet, redo att väljas som ett materials skraffering.

Lapin sparar även filen under **Mina mönster** på din dator. I vilket annat projekt som helst tar **Lägg till i detta projekt** in dessa mönster igen. Ett projekt behåller de mönster det använder, så det öppnas likadant på en annan dator.

![Mina mönster: de .pat-filer du importerat, sparade för varje projekt](shots/my-patterns.webp)
