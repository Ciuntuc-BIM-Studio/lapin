---
title: Trä
order: 54
summary: Träregelväggar från konfiguratorn: reglar på modul, syllar och hammarband, kortlingar och varje dörr och fönster inramat enligt sina regler.
---

## Träregelväggar

En väggtyp kan byggas som en träregelvägg: **Trä → Regelstomme** öppnar konfiguratorn med projektets väggtyper till vänster. Kryssa i **Regelstomme** så byggs typens kärna av reglar i stället för ett enda skikt: syll och hammarband, väggreglar på sin modul, kortlingsrader och runt varje dörr och fönster sidoreglar (helgående), upplagsreglar, överstycke och bröstningsregel. Övriga skikt (panel, vindskydd, skivor) förblir som de är, och isoleringen fyller facken mellan reglarna.

![Konfiguratorn för träregelstomme](shots/wood-frame.webp)

- **Förval**: **Nordisk** (45 × 145 med c/c 600 mm, C24) eller **Rumänsk** (50 × 150 med c/c 625 mm, C24, en kortlingsrad vid 1,25 m). Varje fält kan sedan ändras.
- **Reglar, centrumavstånd, hållfasthetsklass, syll/hammarband, ändreglar, kortlingsrader**. **Modul från** anger var reglarnas modul börjar: varje väggs start eller projektets origo, så att fasadens väggar delar samma modul.
- **Bärande**: en icke-bärande innervägg tar ingen last och får en liggande regel över sina öppningar i stället för ett bärande överstycke.

## Dörrar och fönster

Dörrarna och fönstren förblir arkitektens: flytta en eller ändra dess typ så följer regelverket med. Stommen mäts utifrån **håltagningen** (rough opening): dörren eller fönstret plus drevningsmån (vid sidorna, upptill och under ett fönster; en dörr går ner till golvet).

Varje öppning följer regeln för sitt **breddintervall** (tabellen under **Öppningar**: upp till 900 mm, upp till 1800 mm och däröver som standard): antal sidoreglar och upplagsreglar per sida, överstycke (inget, massivt trä, LVL eller limträ, dess dimension och antal delar) samt antal delar i bröstningsregeln. Reglar står aldrig inne i en håltagning; de korta reglarna över överstycket och under bröstningsregeln behåller modulen så att skivskarvarna fortfarande landar på reglar. Två öppningar närmare varandra än **smalaste väggpelare** delar samma överstycke och sina yttre sidoreglar. En öppning för nära väggens ände rapporteras i väggens egenskaper och flyttas aldrig.

**Dina egna dimensioner.** Listorna för reglar, överstycken och bjälklagsreglar innehåller förval, men valfri dimension kan skrivas in som bredd × höjd i mm (38x89 mm, 38x184 mm, 4.5x19.5 cm): det virke som säljs där du bygger. En dimension som skrivits in en gång sparas med projektet och erbjuds igen i varje lista, även för övriga väggtyper och öppningarnas egna regler. Ett överstycke är lika brett som sina delar sida vid sida: när de inte får plats i kärnan (två 45 mm delar i en 89 mm vägg) lägger stommen så många som får plats, centrerade, och konfiguratorn samt öppningens avsnitt **Trä** anger detta tillsammans med vad som kan ändras; ingenting nekas. Välj en smalare dimension (38 mm delar) eller färre delar för att få det överstycke du vill ha.

Markera en dörr eller ett fönster: dess avsnitt **Trä** visar håltagningen, vilken regel den använder och vad den får. Kryssa i **Egen regel** för att ge just den öppningen andra sido- eller upplagsreglar, annat överstycke eller annan bröstningsregel.

## Hörn, skivor och regelritning

- **Hörn**: där en annan vägg slutar mot denna väggs ände (ett stumt hörn) får den genomgående väggen **tre reglar** (en förbi den andra väggens insida), ett **Kalifornienhörn** (en regel lagd platt mot insidan som skivfäste) eller bara sina **ändreglar**. Ett gerat hörn behåller båda väggarnas ändreglar.
- **T-anslutningar**: där en vägg slutar mot denna vägg längs dess sträckning får denna vägg **en regel på varje sida** om den, eller **reglar och spikreglar** mellan dem.
- **Skivor**: kryssa i ett skikt i uppbyggnaden (OSB, träfiberskiva, gips) och ange dess skivstorlek: skiktet läggs som stående skivor med skarvarna på reglarnas modul, utskurna vid håltagningarna och längs överkanten. **Trä → Skivförteckning** räknar antalet skivor varje vägg kräver, deras nettoarea och spillet.
- **Regelritning**: i en regelväggs avsnitt **Trä** skapar knappen en sektion längs väggen genom mitten av dess kärna i skala 1:20, med varje del skuren, en måttkedja genom håltagningarna, reglarnas modul under samt storleken på varje håltagning. Placera den på ett ritblad som vilken vy som helst.

**Reglar på en enskild vägg.** Stommen är sin typs regel och räknas om varje gång väggen ändras; en enskild vägg kan ändå skilja sig från den. Markera väggen i sin regelritning: varje regel har ett grepp. Dra en regel längs väggen för att flytta den, Ctrl/⌘-klicka på den för att ta bort den; varje öppnings yttre sidoregel och yttre upplagsregel har också ett grepp som kan dras utåt eller inåt för fler eller färre (öppningen behåller då sin egen regel, som i sitt avsnitt **Trä**). En regel som skulle stå på en annan del nekas. **Återställ reglar** i väggens avsnitt **Trä** sätter tillbaka reglarna på typens modul. En vägg som delas i två behåller sina egna reglar på respektive del.

![En regelritning med väggen markerad: ett grepp på varje regel, en regel flyttad utanför modulen](shots/wood-frame-grips.webp)

## Dubbelregelväggar

En väggtyps stomme kan omfatta mer än ett skikt, för dubbelregelväggar (lägenhetsskiljande väggar, ljudväggar). Under **Ytterligare regelrader** listar konfiguratorn de skikt i uppbyggnaden som varken är kärnan eller lagda som skivor; kryssa i ett skikt så blir det en andra rad med reglar, uppbyggd som den första: egna syllar och hammarband, ändreglar, kortlingsrader och runt varje dörr och fönster egna sido- och upplagsreglar, överstycke och bröstningsregel, eftersom öppningarna går genom båda raderna. Skiktet mellan raderna (en luftspalt, en isolerskiva) förblir ett vanligt skikt: dess tjocklek är mellanrummet.

Varje rad kan få sin egen **dimension**, sitt **centrumavstånd** och sin **hållfasthetsklass** (tomt: typens), samt en **förskjutning** som förskjuter dess modul från den första radens, för förskjutna reglar. **Isolerad** fyller dess fack med skiktets eget material (avmarkera för ett tomt installationsutrymme). Exempelväggen ritar varje rad under den första, med sina varningar: en rad vars reglar är djupare än dess skikt anger det. Väggens avsnitt **Trä** räknar delarna för varje rad.

**Virkesförteckningen** anger varje dels rad på en vägg med fler än en (Regel (rad 1), Regel (rad 2)), varje rad med sin hållfasthetsklass; en fältförteckning kan lägga till kolumnen **Rad**. Per material räknar varje rads skikt sin isolering minus sina reglar och håltagningarna. På en prefabricerad vägg kapas de ytterligare raderna vid den första radens skarvar så att ett väggelement håller samman båda. I IFC är varje rads delar IfcMember under väggen, med **Row** i sin uppsättning Lapin_Timber. En typ med en rad fungerar som tidigare.

## Prefabricerade väggelement

Kryssa i **Prefabricerade element** för att tillverka stommen i fabrik: ange **längsta element** (så långt som fabrikens bord och lastbilen tillåter) och **kortaste**. Varje vägg delas in i väggelement vid den längsta skarven inom den längden, på reglarnas modul där det går, aldrig genom en öppnings sidoreglar, upplagsreglar, överstycke eller bröstningsregel, och aldrig genom spikregeln vid en T-anslutning. Varje element byggs för sig, med egna ändreglar, syll och hammarband vid skarvarna. Ett element som inte kan hållas inom längden (en öppning för bred för den) förblir helt, och väggen anger det.

![En prefabricerad vägg i konfiguratorn](shots/wood-panels.webp)

Elementen betecknas med väggens namn och sitt nummer längs den (W3-P1, W3-P2…). Väggens avsnitt **Trä** listar deras längder; regelritningen ritar skarvarna och beteckningarna över väggen; **Trä → Väggelement** listar varje element med dess vägg, längd, höjd, öppningar, delar, virkesvolym och massa, så att de kan beställas, tillverkas och lyftas i tur och ordning. Skivorna på ett element bär också dess beteckning. I IFC är varje element en IfcElementAssembly (Timber frame panel) som håller sina reglar och skivor.

## KL-trä (CLT)

I samma konfigurator kan en vägg- eller bjälklagstyp byggas **i KL-träelement (CLT)**: ange skikten (tjockleken för vart och ett, 3, 5, 7 eller 9 skikt), hållfasthetsklassen, det längsta och det högsta (eller bredaste) element som pressen tillverkar, fogen mellan elementen (stumfog, halvspont, lös fjäder), hur långt från ett elements kant en öppning måste hålla sig samt dess drevningsmån. En vägg delas i element längs sin sträckning med fogarna flyttade fritt från öppningarna; varje element är kärnans egen kropp med dess håltagningar utskurna. Ett bjälklag delas i element tvärs över spännvidden (den korta vägen, eller längs x eller y). **Trä → KL-träelement** listar varje element med beteckning, storlek, skikt, klass, fog, area och volym; i IFC är vart och ett en IfcBuildingElementPart benämnd CLT panel.

- **Fogar**: i en **halvspont** överlappar de två halvorna med falsen; en **lös fjäder** har en fals på ena sidan och en plywoodremsa i den, som en egen del. Båda modelleras i elementen, så deras volymer och förteckningen visar exakt det fabriken sågar.
- **Öppningshörn**: en fräs kan inte fräsa ett skarpt innerhörn. **Fräsens radie** lämnar radien kvar i varje hörn; en **dogbone-urfräsning** fräser en cirkel i varje hörn så att en rektangulär karm ändå passar. Konfiguratorn ritar fräsningarna.
- **Elementritning**: en KL-träväggs avsnitt **Trä** skapar en sektion längs den i skala 1:20, med elementens fogar och beteckningar samt håltagningarnas mått.
- **KL-trätak**: markera ett lutande tak och kryssa i **KL-träelement** i dess avsnitt **Trä**: dess takfall läggs som KL-träskivor i stället för takstolar eller sparrar (hammarbanden och taktäckningen behålls), dess takfönster och takkupor skärs ut, i band lika breda som elementets bredd längs takfoten, skarvade ände mot ände där ett takfall är längre än ett element.

## Bjälklag på reglar

En golvtyp kan byggas **på bjälkar/reglar**: välj den i konfiguratorn och välj **på reglar**. Ange bjälkarnas dimension, centrumavstånd och hållfasthetsklass, åt vilket håll de spänner (den korta vägen, eller längs x eller y), om en **kantbalk** stänger kanterna, **kortlingsraderna** och runt varje öppning i bjälklaget (ett trapphus, ett schakt) **växelbjälkarna** på varje sida samt **avväxlingsreglarna** vid dess ändar. De bjälkar som kapas av en öppning (stickbjälkar) stannar vid avväxlingen, och en extra bjälke läggs in där växelbjälkarna lämnar ett mellanrum bredare än centrumavståndet. **Fyll facken** lägger kärnans material mellan bjälkarna. Konfiguratorn visar ett exempelbjälklag med ett trapphus.

![En golvtyp på reglar](shots/wood-joists.webp)

Bjälkarna ersätter bjälklagets kärna; skikten över och under behålls. Deras delar ingår i Virkesförteckningen, och i IFC är varje del en IfcBeam (JOIST, samt kantbalk eller avväxling med namn) under bjälklaget.

## Virkesförteckningen

**Trä → Virkesförteckning** skapar en kaplista för varje virkesstycke i projektet: väggarnas reglar, takens bärverk och fackverk av trä ritade som linjer ([Fackverk och ramar från linjer](structure.md#trusses-and-frames-from-lines), även **Trä → Fackverk från linjer**): del, dimension, hållfasthetsklass, längd, antal, totallängd och volym, med summor per dimension. I IFC är varje del en IfcMember (STUD, PLATE, samt överstycke eller bröstningsregel med namn) under sin vägg, och isoleringen en IfcCovering INSULATION.

Längderna skrivs avrundade till 10 mm, och totallängden summerar de exakta längderna. I mängdavtagningen per material (**Bygg → Mängdavtagning**) räknas en träregelväggs skivklädda skikt under sina egna material, precis som på en vägg utan stomme, och isoleringen under kärnans material minus reglarna och håltagningarna; själva reglarna räknas endast här, i Virkesförteckningen.

## Takstolar och takbärverk

**Trä → Takbärverk** öppnar takkonfiguratorn på fliken **Bärverk** för det markerade taket (eller projektets enda tak): uppbyggnaden, dimensionerna på sparrar, åsar, nockbalk, hammarband och hanbjälkar, takfotssprånget och upplagsjacket. **Trä → Takvirke** skapar takens kaplista som en förteckning, som återfinns i projektbläddraren under **Förteckningar**. Se *Timmerbärverk* på sidan Bjälklag och tak.
