---
title: Familjer
order: 86
summary: Familjer är nu delar — egna objekt med parametrar, ett bord, ett skåp, en bänk — som hanteras i Studio → Delar…, placeras som vilket element som helst och exporteras som den IFC-klass du väljer.
---

## Familjer är nu delar

Det som tidigare var en **familj** är nu en **del**. Ett projekt som sparats med familjer öppnar dem som delar med samma namn, värden och id:n, och objekten som placerats från dem ligger kvar där de var. Varje hörn som var en formel av parametrarna är en egen skiss för delen, med dess mått som begränsningar, så en del redigeras på plats i **Deleditor**: markera ett objekt av den och tryck på **Tab** (se sidan [Delar](studio-parts.md)). Äldre **`.lapinfamily`**-filer läses fortfarande och kommer in som delar.

En del är ett objekt som du definierar en gång och placerar så många gånger du behöver. Den har **parametrar** (en bredd, en höjd, ett ja/nej för ett hyllplan) och **kroppar**, där varje kropp är en sluten skiss som trycks ut till ett djup, och den kan även innehålla **element** såsom väggar eller möbler (se Delar). Varje placerat objekt behåller sina egna värden och följer delen när du ändrar den. En del tillhör projektet; för att använda den i andra projekt, spara den i ett bibliotek (nedan).

## Studio → Delar…

**Studio → Delar…** öppnar [Placera katalog](interface.md#placeringskatalogen) på delarna för att placera en; knappen **Delar…** öppnar hanteraren: projektets delar, var och en med antalet objekt som använder den.

![Dialogrutan Delar: projektets delar, och för den valda dess namn, klass och knappar](shots/parts-dialog.webp)

- **Ny** startar en låda med parametrarna W, H och D, redo att redigeras.
- **Namn**: skriv ett nytt namn och tryck på Enter. **IFC-klass** anger vad objektet exporteras som: Building element proxy (standard), Furnishing element, Column, Beam, Member, Plate, Slab, Wall, Flow terminal med flera. Resten av definitionen behålls.
- **Öppna i Deleditorn** stänger dialogrutan, växlar till 3D och öppnar delen i Deleditorn, där dess skisser, kroppar, steg, parametrar och element redigeras. När delen inte har något objekt ännu redigeras den på ett tillfälligt objekt som försvinner när editorn stängs; inget lämnas kvar i modellen.
- **Placera på en planritning**, **Exportera…**, **Behåll på den här datorn** och **Ta bort** finns nedan; borttagning nekas så länge det finns objekt av delen i projektet.
- **Importera…** läser en `.lapinpart`- eller en äldre `.lapinfamily`-fil genom importförhandsgranskningen.

Parametrarna, kropparna och deras formler redigeras inte längre i en tabell här: de finns i webbläsaren och Parametrar i Deleditorn (se Delar). En cell är fortfarande ett tal eller en formel av parametrarna, såsom `W - 0.04`, `H / 2` eller `2 * T`, och en kropps villkor **Skapas när** stänger fortfarande av den (`HasShelf`, eller en jämförelse som `W > 1.2`).

## Placera objekt

**Studio → Del** placerar ett objekt: välj delen i fältet, klicka på planen. **R** vrider det ett kvarts varv, **M** speglar det, och knapparna i fältet gör samma sak. En skuggbild av objektet, ritad med linjer, följer markören på planen, vriden och speglad enligt fältet och så bred som värdena i fältet anger. Fältet har också ett fält per parameter: skriv ett värde för nästa objekt, eller lämna det tomt för delens eget värde. **Redigera…** öppnar delen i hanteraren. **Placera på en planritning** i hanteraren startar samma verktyg.

![Skuggbilden av bordet vid markören, vridet ett kvarts varv](shots/part-place-ghost.webp)

![Verktyget Dels fält: delen, dess vridning, spegling och värden](shots/part-place-bar.webp)

Ett objekt flyttas, vrids, speglas, kopieras och tas bort som vilket element som helst. Det lagras på våningen där du placerade det. De gamla verktygsnamnen (**Familj**, **Familjer…**) fungerar fortfarande i kortkommandon, snabbverktyg och sparade gränssnitt.

## Ett objekts egenskaper

Markera ett objekt för att se dess avsnitt **Del** i egenskaperna. Det visar delen och dess IFC-klass, och **Delar…** öppnar hanteraren på den; knappen **Deleditor** nedan (eller **Tab**) öppnar editorn. Under det listar avsnittet **Parametrar** endast de parametrar som delen **publicerar**: en instansparameter är ett fält för det här objektet (ett tomt fält använder delens värde; skriv ett värde för att ge objektet ett eget, rensa det för att återgå), en typparameter är skrivskyddad och en härledd parameter visar sin formel. När flera objekt av en del är markerade sätts ett värde på alla samtidigt. En del med storlekar har en **Storlek**-väljare där, samt i fältet vid placering. Se [Delar](studio-parts.md) för att konfigurera parametrarna. Under det är **Rotation**, **Höjd över våningen** och **Spegelvänd** objektets egna fält.

![Ett objekts egenskaper: egen bredd, hyllan avstängd, delens värden i grått](shots/part-properties.webp)

![Bordsobjekten i 3D, stående i huset](shots/part-3d.webp)

En del kan inte tas bort så länge objekt av den finns i projektet: ta bort objekten först.

## Skapa del från skiss

Rita slutna konturer på en plan, en sektion eller en elevation med Rit-verktygen (slutna polylinjer, rektanglar och cirklar), markera dem och välj **Skapa del från skiss…** i gruppen **Del** på fliken Rita eller genom högerklick. Dialogrutan frågar efter **namn**, **djup** och **IFC-klass**. Konturer på en plan ligger plant, medan de på en sektion eller elevation står upp. Med **Bredd, höjd och djup som parametrar** på får delen parametrarna `W`, `H` och `D`, och konturens högra och övre hörn följer `W` och `H` så att den sträcker sig. Ritningen ligger kvar där den var. Den nya delen är vald i hanteraren; **Öppna i Deleditorn** öppnar dess skiss, ritad från din kontur och med begränsningar.

![Skapa del från skiss: namn, djup och IFC-klass](shots/part-from-sketch.webp)

![Den nya delen i sitt redigeringsläge: dess skiss är delens egen](shots/part-from-sketch-tree.webp)

## Filer och bibliotek

En del exporteras som en **`.lapinpart`**-fil (**Exportera…**) och läses tillbaka med **Importera…**; en `.lapinfamily`-fil skapad i en äldre version läses också. **Behåll på den här datorn** sparar en kopia som **Bibliotek** erbjuder i varje projekt (**Spara i bibliotek** i Deleditorn gör samma sak). I skrivbordsappen listar **Företagsmappar** i dialogrutan delarna i ditt företags mappar; ett klick lägger till en i projektet, och **Spara i företagsmapp…** skriver den valda delen till en skrivbar mapp. Se *Företagsmappar i biblioteksdialogerna* på sidan Gränssnitt.
