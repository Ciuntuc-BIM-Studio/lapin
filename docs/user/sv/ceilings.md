---
title: Undertak
order: 41
summary: Häng upp ett undertak i ett rum, välj ett rutnät med plattor eller slät gips, placera armaturer och luftdon i rutorna och räkna dem.
---

Ett undertak hänger under bjälklaget ovanför, på en höjd som du anger. Det ritas över en kontur eller över ett rum, och dess **typ** avgör hur det är uppbyggt: plattor lagda i ett synligt bärverk eller en slät gipsskiva. Armaturer och luftdon sitter i rutnätets rutor, och mängdförteckningarna räknar dem.

## Rita ett undertak

Verktygen finns under **Interiör → Undertak**:

- **Innertak** (<kbd>CG</kbd>) ritar ett undertak över en kontur: klicka ut hörnen och sedan på det första hörnet igen, eller tryck på <kbd>Enter</kbd>.
- **Innertak i ett rum** fyller det rum du klickar på och följer dess kontur mellan väggarnas ytor så som den ser ut nu: en rumsavgränsande linje avgränsar det precis som en vägg, så ett undertak som klickas i ett av två rum åtskilda av en linje täcker bara det rummet. Det måste finnas ett rum där ([Rum](rooms.md)); finns det inget säger Lapin till.

När något av verktygen är aktivt visar egenskapspanelen **Nytt element** med den undertakstyp som ska läggas, vilken väljs före klicket. Undertaket hamnar på den aktiva våningen och hänger så som dess typ placerar det: som standard strax under bjälklaget ovanför (dess typs **Plenumdjup** under det), eller 2700 mm över våningen där det inte finns något bjälklag ovanför. Markera undertaket så visar dess egenskaper **Innertakstyp** och **Höjd** över våningen; båda ändras där, och handtagen i hörnen omformar konturen.

**Mäts från.** Ett undertak placerat i ett rum kan mätas från rummets färdiga golv i stället för från våningen: välj **rummets färdiga golv** i dess egenskaper. Dess höjd räknas då över rummets golv, på samma sätt som **Höjd** för ett rums ytskiktsväggar, så om ett rum höjs med **Underkantsförskjutning** utgår båda från samma golv.

Ett rum kan använda sitt undertak som tak (för färdig rumshöjd, volym och väggarnas ytskikt upp till undertaket): ställ in rummets **Tak** på **undertaket** ([Rum](rooms.md#a-rooms-properties)).


**Flytta eller vrida rutnätet.** Rutnätet börjar som standard en halv ruta från konturens mitt, så att passbitarna längs kanterna blir lika stora. För att lägga det någon annanstans utan att röra konturen, markera undertaket: i en planvy sitter ett handtag i rutnätets origo (ett hörn av dess rutor) och ett annat en ruta bort längs rutnätet. Dra i det första så flyttas rutnätet med; dra i det andra runt det första så vrids rutnätet kring det. Dess egenskaper lagrar samma värden som siffror: **Rutnätets origo X**, **Rutnätets origo Y** och **Rutnätets vridning** (grader, utöver typens rotation); **Centrera rutnätet** sätter tillbaka origo där det var som standard och **Rutnät som typen vrider det** tar bort den egna vridningen. Varje ändring är ett ångersteg, och armaturer och luftdon stannar kvar i sina rutor.

![Ett undertaks rutnät flyttat med sitt origohandtag, med oförändrad kontur](shots/ceiling-grid-origin.webp)

Ett undertak följer inget automatiskt när det väl har ritats: om du flyttar en vägg behöver du också flytta undertakets hörn.

## Undertakstyper

**Interiör → Undertakstyper** (eller **Innertakstyper…** i ett undertaks egenskaper) listar projektets typer till vänster, tillsammans med hur många undertak som använder respektive typ. Välj en för att redigera den, eller utgå från **Nytt rastertak** eller **Nytt gipstak**. **Spara typ** ändrar alla undertak av den typen på en gång; **Placera med den** gör att verktygen lägger den framöver. Ett projekt får sin första typ, ett rutorundertak, när du ritar det första undertaket.

![Dialogrutan för undertakstyper: platta, bärverk och pendlar för ett rutorundertak](shots/ceilings-types.webp)

**System** bestämmer hur det är uppbyggt:

- **Plattor i synligt bärverk.** Standarden, **Grid ceiling 600×600**: iläggsplattor i ett bärverk av T-profiler.
  - **Plattbredd** och **Plattlängd** (600 × 600), **Tjocklek** (15 mm), plattans **Material** och **Färg**.
  - **Raster**: T-profilernas **Synlig bredd** (24 mm) och **Höjd** (38 mm), en **Rotation (°)** för hela rutnätet, **Rastermaterial** och **Rasterfärg**. T-profilerna löper i båda riktningarna längs varje rutlinje, med en kantlist runt undertakets ytterkant.
  - **Upphängning till stommen**, med **Upphängningsavstånd** (1200 mm): stänger från bärverket upp till våningens överkant.
- **Slät gips.** Standarden, **Plasterboard ceiling**, är en enda skiva med undertakets kontur, 12,5 mm tjock, utan bärverk och utan pendlar. Dess modulbredd och -längd skapar fortfarande de rutor som armaturer och don använder.
  - Dess **Tjocklek** går upp till 1000 mm (tidigare stannade den vid 100 mm), så att en tjock skiva eller kraftig isolering ryms i ett och samma undertak.
  - **Skikt** ger det en skiktuppbyggnad i stället för en enda skiva: exempelvis isolering ovanpå skivan. Skikten listas uppifrån och ned, där det sista är undertakets undersida, vart och ett med **Material**, **Tjocklek**, **Kärna** (det skikt som bär undertaket, skivan som standard) och **Kategori**; **Skikt** lägger till ett överst, pilarna flyttar ett skikt och papperskorgen tar bort ett. **Totalt** är undertakets tjocklek, upp till 1000 mm. Varje skikt är en egen kropp i 3D, snittas och skraffas enligt sitt material i sektioner och mäts för sig (area och volym) i förteckningar och mängder; IFC tar med typens skiktuppsättning och varje undertaks användning av den. Avmarkera **Skikt** för att gå tillbaka till en enda skiva.

**Placerad** anger var ett nytt undertak av typen hänger när du placerar det: **Under bjälklaget ovanför**, med dess ovankant en **Plenumdjup** under bjälklagets undersida (0: dikt an under det), annars på **Höjd utan bjälklag ovanför** (2700) över våningen; eller **Över det färdiga golvet**, på dess **Höjd över det färdiga golvet**, mätt från golvet i det rum det placeras i. Ett undertak behåller sin höjd när det väl är placerat: ändra den i dess egenskaper.

**I rutorna** väljer färgerna för armaturerna och luftdonen.

Rutnätet är centrerat på undertaket, så att de kapade plattorna längs kanterna blir lika stora på båda sidor. Vrid rutnätet med dess **Rotation (°)** så vrids rutorna kring undertakets mitt.

## Armaturer och luftdon

**Armatur** och **Luftdon**, bredvid undertaksverktygen, placerar en enhet i den ruta du klickar på. En enhet tar upp en hel ruta: plattan där tas bort, en armatur fyller rutan och ett luftdon är en spridarplatta med sin fyrkantiga anslutningshals. En ruta som kapas av undertakets kant kan inte ta någon enhet (Lapin säger till). Om du klickar med det andra verktyget på en ruta som redan har en enhet byts den ut.

För att fylla ett undertak på en gång, markera det och ange under **Lägg ut** i dess egenskaper **Var** *n*:te **ruta** och tryck på **Armaturer** eller **Luftdon**. Respektive knapp lägger en enhet av sin typ i var *n*:te hel ruta, i båda riktningarna, och ersätter tidigare utlagda enheter av samma typ. Armaturerna börjar en ruta in från hörnet och luftdonen i hörnet, så med samma *n* hamnar de i olika rutor. **Rensa** tar bort alla enheter.

Egenskapspanelen räknar antalet armaturer och luftdon.

![Ett undertaks egenskaper: typ, höjd och armaturer/don](shots/ceiling-properties.webp)

![Rutorundertak med armaturer och luftdon i 3D](shots/ceilings-3d.webp)

Sett underifrån i 3D: ett 600 × 1200 rutorundertak med en armatur och ett luftdon i var tredje ruta, och ett gipsundertak med armaturer i rummet intill:

![Ett rutorundertak sett underifrån, med armaturer och luftdon](shots/ceilings-grid-3d.webp)

## På planer

På en planvy ritas ett undertak som konturen av det som ligger ovanför snittplanet, precis som andra överliggande element, om vyns stil visar överliggande (**Visa → Vyinställningar**). För att se undertaken underifrån ställer du in planens **Sedd från** på **underifrån (undertaksplan)** i **Visa → Vyinställningar**: en reflekterad undertaksplan. Se [Vyer](views.md).

**Markera ett undertak i en plan.** I en undertaksplan markerar ett klick var som helst innanför ett undertaks kontur undertaket, inte bara dess kant: det som är snittat eller ritat ovanför det (en vägg, en pelare, symbolen för en armatur) väljs först, och ett rums area eller golvbjälklaget under det kommer efter undertaket. I en planritning är undertakets yta det sista ett klick väljer, så ett klick i ett rum markerar rummet; för att välja undertaket där trycker du på <kbd>Tab</kbd> med pekaren över det (det markerar nästa element under pekaren, <kbd>Shift</kbd> <kbd>Tab</kbd> det föregående, och ett klick väljer det belysta elementet: se [Gränssnitt](interface.md)).

![Undertaken i en reflekterad undertaksplan](shots/ceilings-plan.webp)

## Mängder och IFC

Markera ett undertak så listar dess **Mängder**:

- **bruttoarea** och **nettoarea** (konturens) samt tjocklek, enligt IFC:s täckningsmängder;
- **omkrets**;
- **hela plattor** (ett rutorundertaks hela rutor, minus de som tas upp av en armatur eller ett don; kapade plattor räknas inte);
- **armaturer** och **luftdon**.

**Bygg → Mängdavtagning** summerar undertaken per typ, och kalkylen sorterar dem under ytskikt ([Förteckningar](schedules.md), [Kostnad](cost.md)).

I IFC är ett undertak en **IfcCovering** med den fördefinierade typen **CEILING**, av en **IfcCoveringType** (dess undertakstyp), med sina plattor, sitt bärverk, sina pendlar, armaturer och don som täckningens geometri. Armaturerna och donen är inte separata IFC-element.

Ett rums **takbeklädnad** ([Rum](rooms.md)) är en annan sak: skikt som ligger direkt under bjälklaget. Ett undertak är avsett för ett nedpendlat system med armaturer och don; använd takbeklädnad när det bara handlar om ett ytskikt.
