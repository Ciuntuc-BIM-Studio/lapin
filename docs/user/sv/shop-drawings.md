---
title: Tillverkningsritningar
order: 105
summary: Skapa ett elements eget ritningsblad i en enda dialogruta: dess vyer ritade utifrån sina egna axlar, med dess yttermått och dess data, alltid uppdaterade.
---

<!-- video shop-drawings -->

## Vad en tillverkningsritning är

En tillverkningsritning är ritningen av **ett element**: en stålstång, en Studio-del, en plåt. Den har ett eget ritningsblad med ritningshuvudet, de vyer du bockat för, ritade utifrån elementets **egna axlar** (X längs delen, Y tvärs över den, Z uppåt) och inte utifrån projektets, elementets yttermått samt en tabell över dess data (namn, material, profil, vikt och liknande) ovanför ritningshuvudet.

Varje vy tas i det **enda koordinatsystemet**, så framifrån, ovanifrån, från sidan och isometriskt stämmer alltid överens, hur elementet än är vridet i byggnaden. En möbels axlar är de som den placerades med: X längs den, dess **framsida** den sida som vyn framifrån ser, Z uppåt. Ett element utan egna axlar (ett importerat) står upprätt om det inte verkligen lutar, som en taksparre. För att rita det så som planen ser det i stället väljer du **Axlar → Projektets UCS**.

Ritningen är alltid **levande**. Vyerna är vyer av modellen som alla andra, så när du ändrar elementet ändras ritningsbladet med det; ingenting är en kopia.

## Skapa en ritning

Markera **ett** element, högerklicka sedan på det och välj **Skapa ritning…**, eller klicka på **Tillverkningsritning** på fliken **Anteckna**. Om ingenting är markerat, eller fler än ett element, ber Lapin dig markera ett enda.

![Dialogrutan Skapa ritning: delen med en kryssruta på varje sida, sektionerna, valen och det levande ritningsbladet](shots/shop-drawing-dialog.webp)

Till vänster finns själva elementet, ritat av motorn i isometrisk vy med sina axlar: **X** röd, **Y** grön, **Z** blå. Var och en av dess sex sidor har en kryssruta: **Framifrån**, **Bakifrån**, **Ovanifrån**, **Underifrån**, **Vänster** och **Höger**. Bocka för en sida för att lägga vyn av den sidan på ritningsbladet. Rutan **Iso** lägger till den isometriska vyn.

Under den är **Sektioner** snitt parallella med sidorna. Varje axel har knappen **Lägg till**, och varje sektion du lägger till har ett skjutreglage längs den axeln, från ena änden av delen till den andra, med sitt läge i millimeter från delens origo. Lägg till så många du behöver; krysset i slutet av en rad tar bort en.

Till höger väljer du hur ritningsbladet skapas:

- **Regel**: den uppsättning vyer, mått och sektioner som elementets sort utgår ifrån. Dess egen sorts regel kommer först; en annan regel fyller i rutorna på nytt.
- **Skala**: **Auto**, eller 1:1 till 1:100.
- **Papper**: **Auto**, eller A4 till A0. Med **Auto** tar Lapin det minsta papper som vyerna får plats på.
- **Projektion**: **ISO E (första vinkeln)** är det europeiska sättet: vyn ovanifrån ritas **under** vyn framifrån, vänstervy till höger om den. **Tredje vinkeln** lägger varje vy på den sida den ses från. Projektets projektion är utgångsvalet.
- **Mått**: **Yttermått** ger delens längd, bredd och höjd på vyerna; **Inga** utelämnar dem.
- **Axlar**: **Elementets egna axlar** (det vanliga sättet för en del) eller **Projektets UCS**: X längs UCS:s X-axel i plan, Z uppåt, rutan runt elementet i de axlarna. Utan något UCS inställt är det planens egna axlar.
- **Föredra**: när båda inte kan behållas, om det papper eller den skala du valde ska vinna.

**Förhandsvisningen** under valen är det verkliga ritningsbladet, sammansatt av motorn varje gång du ändrar något. Under den läser du vilket papper och vilken skala den tog. Om vyerna inte får plats anger en varning det: välj ett större papper eller en mindre skala.

Valen utgår från regeln, så för det mesta kan du klicka på **Skapa** direkt.

## Ritningsbladet

**Skapa** skapar ritningen som ett steg och öppnar dess ritningsblad.

![Delens ritningsblad: tre vyer, yttermåtten och datatabellen ovanför ritningshuvudet](shots/shop-drawing-sheet.webp)

Vyerna är vanliga vyer på ett vanligt ritningsblad: flytta dem, ändra deras skala, redigera ritningshuvudet. Vyerna **visar bara sitt eget element**: resten av modellen ritas inte bakom det.

### Vrid en vy

En vy av delen (inte den isometriska) kan vridas på pappret, till exempel för att ställa en lång stång upprätt. Öppna vyn och klicka på vridningspilen i dess list, eller högerklicka på vyn på ritningsbladet, och välj **Vrid vy 90° moturs**, **Vrid vy 90° medurs**, **Vrid vy 180°** eller **Vrid vy i vinkel…**; **Vy ej vriden** sätter tillbaka den. Med vyn öppen frågar även kommandot **PLAN** efter vinkeln. Vyn vrids på skärmen, på ritningsbladet, i PDF:en och DXF:en, dess mått följer med, och ritningsbladet läggs ut på nytt runt den. Vridningen behålls när du uppdaterar ritningen.

### Sektionsmarkeringar

De sektioner en ritning skapar markeras bara i ritningens egna vyer, aldrig på projektets planer. För att visa en någon annanstans markerar du den och sätter **Markering visas i** till **alla** i dess egenskaper.

## Stålstänger: hål, urtag och kapade ändar

En stålstång (en stång, eller en stålbalk eller stålpelare) ritas enligt regeln **Stålstång**: sina vyer framifrån och ovanifrån, en isometrisk vy samt sina **detaljer** måttsatta. En stålplåt ritas enligt regeln **Stålplåt**: sin yta och sin kant.

- **Hål** sedda rakt mot ytan måttsätts i rader: en måttkedja från stångens ände genom det första och sista hålet i varje rad till dess andra ände, en rad med lika delning skriven **4×80 = 320**; ovanför den **koordinaterna** för varje hål från stångens start; till vänster var hålraderna ligger tvärs över stången; vid varje rad dess antal och diameter (**5× Ø22**).
- Ett **urtag** (en ände utskuren tillbaka) får sin längd och sitt djup, och **Sektioner vid urtagen** lägger till ett snitt genom mitten av varje.
- En ände **kapad vinkelrätt eller snett** visar sin vinkel i den vy som ser den: kring sidan framifrån, kring uppåt ovanifrån.

Välj **Mått → Detaljer (hål, urtag)** för vilket element som helst; vanliga **Yttermått** ger bara längden och höjden. En plåts hål och en Studio-dels hål hämtas från dess kropp.

Hål borras i en rad med kommandot `steel.addHoles` (läge, antal, delning, diameter, genom livet eller en fläns), från Python eller assistenten; en SDNF-fils hål kommer in med sina stänger.

Måtten räknas ut varje gång vyn ritas, så de följer stången: borra ett hål någon annanstans eller förläng den, så visar ritningsbladet det. En måttkedja du flyttar stannar kvar där du lade den när stången ändras (`drawing.moveDimension`).

## Litteror: identiska delar

Identiska delar delar samma **littera** (P12, C3, PL4…) och en ritning anger hur många de är. Två delar är identiska när de har samma form i sina egna axlar, inom en halv millimeter, samma material och samma ytbehandling, oavsett hur de ligger i byggnaden: en kopia som vridits eller flyttats, eller en stång ritad från sin andra ände, är samma del. En **spegelbild** är det inte: den får en egen littera.

**Anteckna → Numrera delar** numrerar projektets ståldelar och varje del som har en tillverkningsritning; **Skapa ritning…** numrerar sin del av sig själv. Ritningsbladets nummer är litteran, dess namn är delens sort och littera, och datatabellen visar litteran och **antalet**. Etiketter, förteckningar och filter läser dem som fälten `{mark}` och `{qty}`.

Litteror flyttar inte när de väl getts, precis som delarnas id:n:

- en ny sorts del tar nästa nummer för sitt prefix (de största delarna först);
- en del du redigerar behåller sin littera när den var den enda av den; när litteran har andra delar tar den redigerade en ny littera och de andra behåller sin;
- när en dels ritningsblad väl har gått ut i en leverans är dess littera **fryst**: en redigerad del tar en ny littera;
- en littera vars alla delar raderats förblir ledig tills du numrerar om (kommandot `marks.renumber`, som bara värden i en delad session kan köra).

Ett stålprojekt som numreras för första gången behåller de litteror som dess stålstångsförteckning visade (C1, R1, P1…), utom där en littera där innehöll spegelbilder: den andra tar ett nytt nummer.

Vilken sida av en del som är dess framsida räknas ut från delen; för att vrida den för alla delar med dess littera använder du `marks.setFrame` (ett kvarts varv kring sin höjd, eller upp och ner). Den sparas med litteran, aldrig på delen, så en del från en IFC-fil skrivs det aldrig till.

## Skapa den igen

Öppna **Skapa ritning…** på samma element så lyder knappen **Uppdatera**. Att uppdatera behåller ritningsbladet och dess vyer, samt dina egna redigeringar i dem (en omdöpt vy, en linje eller en anteckning ritad på en vy, element som dolts i den); vyerna läggs ut på ritningsbladet igen. Ett **Ångra** tar bort hela ritningen: ritningsbladet, dess vyer och själva ritningen.

> Ritningar av sammanställningar med sin stycklista, och alla projektets delar på en gång, kommer i en senare version.
