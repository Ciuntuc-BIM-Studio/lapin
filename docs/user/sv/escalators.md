---
title: Rulltrappor och rullband
order: 44
summary: Rulltrappor och rullband mellan två våningsplan eller längs en sträcka, från sex stilar med riktvärden efter EN 115-1, med fackverk, grop, steg eller lameller, räcken och handledare, bjälklagsöppningar, plansymboler med riktningspil, förteckning och IFC.
---

## Placera en rulltrappa eller ett rullband

**Arkitektur → Rulltrappa** (<kbd>EK</kbd>) tar två klick i en planvy: rulltrappans nedre ände och sedan riktningen den stiger åt. Den stiger från planens våningsplan till våningsplanet ovanför; dess längd följer av stighöjden och lutningen, oavsett avståndet mellan klicken. Ett horisontellt rullband blir lika långt som avståndet mellan de två klicken.

Medan verktyget är aktivt visar kommandoradens fält och egenskapspanelen **stilen** som placeras:

| Stil | Bredd | Lutning | Användning |
|---|---|---|---|
| Rulltrappa 1000, 30° | 1000 mm steg | 30° | två personer per steg: butiker, stationer, flygplatser |
| Rulltrappa 800, 30° | 800 mm steg | 30° | kontor, mindre butiker |
| Rulltrappa 600, 30° | 600 mm steg | 30° | där det finns ont om plats |
| Rulltrappa 1000, 35° | 1000 mm steg | 35° | brantare och kortare, upp till en stighöjd på 6 m |
| Rullband 1000, horisontellt | 1000 mm lameller | 0° | flygplatser och långa korridorer |
| Lutande rullband 1000, 12° | 1000 mm lameller | 12° | kundvagnar mellan två våningsplan |

Alla mått är **riktvärden**: tillverkarens data och EN 115-1 avgör.

## Dess delar

En rulltrappa byggs från sin nedre ände: en avstigningsplatta (1 m), horisontella steg (0,4 m vardera, två som standard), övergångskurvan in i lutningen, själva lutningen (stighöjden delad med tangens av lutningen), och samma sak upptill. Under stegen löper fackverket, med sin nedre ände i en grop under golvet; bredvid stegen sitter sockellister och inner-/ytterdäck, och därefter räckena (glas eller metall) med sina handledare. Ett rullband har lameller utan steg.

![En rulltrappa i 3D, som stiger till nästa våningsplan genom sin öppning](shots/escalator-3d.webp)

Bjälklagen öppnar sig för den automatiskt: det nedre bjälklaget för gropen och det övre bjälklaget där det annars skulle lämna mindre än 2,30 m fri höjd över stegen. När du flyttar, vrider, kopierar eller ändrar den följer öppningarna med; ett bjälklag som ritas efteråt öppnas med **Bjälklagsöppningar** i dess egenskaper (eller **Arkitektur → Schaktöppningar**).

## I ritningarna

![En rulltrappa i planen för det nedre våningsplanet: stegen upp till snitthöjden, brytlinjen, resten ovanför och pilen](shots/escalator-plan.webp)

Planen för det nedre våningsplanet ritar stegen upp till planens snitthöjd, en brytlinje, resten av rulltrappan ovanför samt pilen i åkriktningen (från en liten cirkel vid svansen). Planen för våningsplanet ovanför ritar den del som syns genom bjälklagsöppningen, ner till det övre planet, med sin pil. Sektioner och fasader ritar hela kroppen: fackverket, stegen, räckena och handledarna.

![Samma rulltrappa i planen för våningsplanet ovanför](shots/escalator-plan-upper.webp)

## Egenskaper, förteckning och IFC

![En rulltrappas egenskaper: stil, våningsplan, profil och mått](shots/escalator-properties.webp)

Markera den för att ändra stil, nedre våningsplan och det våningsplan den stiger till (eller **Ingen: egen höjdskillnad**, med stighöjden angiven i dess fält). Dess längdprofil ritas ovanför måtten: stighöjd, totallängd och totalbredd, lutning, steg- eller lamellbredd, kapacitet i personer per timme (EN 115-1:s tabell, riktvärde) samt antalet steg i lutningen. Vad EN 115-1 kräver står under profilen: 35° endast upp till en stighöjd på 6 m och 0,5 m/s, tre horisontella steg över 0,5 m/s eller en stighöjd på 6 m, högst 0,75 m/s, och ett lutande rullband över 6° högst 0,5 m/s.

Därefter följer fälten: lutning, steg- eller lamellbredd, horisontella steg vid varje plan, riktning (upp eller ner), räcke, handledarhöjd, fackverksdjup, gropdjup, egen stighöjd, längd för horisontellt rullband samt hastighet. Dra i den nedre ändens grepp för att flytta den och i greppet längs med den för att vrida den.

**Arkitektur → Rulltrappeförteckning** listar varje rulltrappa och rullband med typ, bredd, lutning, stighöjd, längd, hastighet, kapacitet och våningsplan.

Var och en har en typ skapad utifrån variant, bredd och lutning (Rulltrappa 1000, 30°), som delas av likadana, så en prisartikel som läggs på typen prissätter dem alla. I IFC är det ett **IfcTransportElement** med den fördefinierade typen **ESCALATOR** eller **MOVINGWALKWAY**, av en **IfcTransportElementType**, med **Pset_TransportElementCommon**; bjälklagens öppningar är `IfcOpeningElement` i plattorna. Lapin läser tillbaka sin egen fil som en inbyggd rulltrappa.
