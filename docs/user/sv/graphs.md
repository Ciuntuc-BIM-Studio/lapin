---
title: Visuella grafer
order: 128
summary: Koppla ihop noder till ett recept — tal, listor, punkter och verktygens egna kommandon — se vad det skulle skapa som ett spöke och baka det i ett ångra-steg.
---

<!-- video twisted-tower -->

## Vad en graf är

En **graf** är ett recept ritat som lådor och trådar. Varje låda är en **nod**: ett tal, ett intervall av tal, en punkt, en summa eller ett av verktygen själva (Vägg, Golv, Pelare… varje kommando i din utgåva). Trådar för det som en nod ger in i en annan. Lapin räknar ut grafen medan du ändrar den och visar vad den skulle skapa som ett **spöke** i planerna och 3D-vyn; inget skapas förrän du trycker på **Bake**, och då blir det ett enda ångra-steg.

Grafer kräver ingen programmering och ingen Python: Lapins motor utvärderar dem, likadant i skrivbordsappen som i Lapin för webbläsaren. De sparas tillsammans med projektet.

## Panelen Grafer

Öppna **Vy → Grafer**, eller knappen **Grafer** i snabbverktygslisten vid fönstrets vänstra kant (efter de nio numrerade verktygen; **Återställ snabbverktyg** tar tillbaka den om du ställt in en egen list). Panelen öppnas bredvid vyn: dra linjen mellan dem för att dela på bredden. På skrivbordet drar du ut fliken **Grafer** ur fönstret (eller trycker på fönsterknappen bredvid flikarna) för att ge panelen ett eget fönster, att låta flyta eller lägga på en andra skärm; spöket visas fortfarande i huvudfönstret.

![En graf som skapar en rad väggar: panelen bredvid planen, väggarna som ett spöke](shots/graphs-panel.webp)

- **Ovanför**: projektets grafer, **Ny graf**, grafens namn (skriv för att byta namn), **Ta bort graf**, ögat som visar eller döljer spöket, samt **Bake**.
- **Arbetsytan**: dubbelklicka på en tom plats för att lägga till en nod: skriv några bokstäver (`wall`, `range`, `point`) och tryck på **Enter**. Dra från en utgång (höger sida på en nod) till en ingång (vänster sida) för att koppla ihop dem. Dra en nod i dess titel; Shift-klicka för att markera fler, eller dra en ruta runt dem; **Ta bort** tar bort dem. Hjulet zoomar, mittknappen (eller **Rum** och dra) flyttar arbetsytan. Grafen anpassas till arbetsytan när den öppnas och när panelen ändrar storlek, tills du själv zoomar eller flyttar arbetsytan; knappen **Anpassa** i arbetsytans hörn (eller **F**, eller **Home**) anpassar den igen. Tal skrivs med decimalpunkt så som noderna visar dem; ett inskrivet decimalkomma läses också.
- **Inspektorn**, till höger: den markerade nodens ingångar som saknar tråd (skriv ett värde), vad den ger och varför den misslyckades om den gjorde det.

Varje ändring är ett ångra-steg: **Ctrl+Z** ångrar en nod som lagts till, flyttats eller kopplats på samma sätt som den ångrar en vägg.

## Portar och listor

Portar är färgkodade efter vad de bär: tal blåa, texter bärnstensgula, punkter gröna, element lila, listor gråa. En tråd mellan sorter som inte passar ihop nekas, med anledning.

Det finns inga dataträd. En **lista** som kopplas till en ingång som tar ett värde kör noden en gång för varje objekt: en **Serie** med tre tal in i en **Punkt**s X ger tre punkter, och tre punkter in i en **Vägg**s Start ger tre väggar. Flera listor körs sida vid sida; en kortare lista upprepar sitt sista objekt. En tråd som bär en lista ritas tjockare, med antalet objekt på den. Vissa ingångar tar hela listan i stället (**Antal**, **Summa**, **Objekt**, **Polylinje**). Ett verktygs list-ingång (elementen som **Plintar under pelare** arbetar på, ett golvs punkter) tar hela listan i en körning; en lista av listor kör den en gång för varje lista, och likadant för en lista av polylinjer kopplad till ett golvs punkter: ett golv för varje kontur.

Ett verktygs nod tar samma ingångar som dess kommando: en **Vägg** har **Start**- och **Slut**-punkter, en höjd, en våning, en typ. Dess utgångar är **Skapade element** och **Resultat** (det som kommandot svarade).

## Listnoder

Utöver **Intervall**, **Serie**, **Antal**, **Objekt**, **Vänd**, **Jämna ut**, **Summa**, **Minsta och största** och **Filter** har gruppen **Listor**:

- **Lista**: en lista du skriver in, med objekten mellan semikolon eller vart och ett på en egen rad: `3; 4,5; 6`. Decimalkomma eller decimalpunkt går båda bra. **Slag** **Auto** ger tal när varje objekt är ett tal, annars texter; **Tal** talar om vilket objekt som inte är ett tal; **Texter** behåller allt som text.
- **Sammanfoga listor**: listorna som kopplats till A, B, C och D efter varandra. Ett enskilt värde räknas som en lista med ett objekt, så den samlar också ihop några värden till en lista; en tom ingång utelämnas.
- **Sortera**: tal efter storlek, texter alfabetiskt, med talen i dem efter storlek (W2 före W10, oavsett versaler). Koppla en annan lista till **Efter** för att sortera efter dess värden, plats för plats: väggarna av en klass efter sin höjd (**Egenskap** `height` in i Efter). **Fallande** vänder ordningen. Lika värden behåller sin ordning; ett tomt objekt hamnar sist. **Ordning** anger var varje objekt fanns, från 0.
- **Del av en lista**: **Antal** objekt från **Start** (från 0). En negativ start räknar från slutet; inget antal tar allt till slutet. De tre första: start 0, antal 3; de tre sista: start -3.
- **Unika**: varje värde en gång, i den ordning det först sågs, och **Hur många** gånger vart och ett förekom. Tal en miljarddel ifrån varandra eller mindre är lika, likaså punkter; texter jämförs som skrivna (versaler räknas), och talet 1 är inte texten ”1”.
- **Alla med alla**: varje par av ett objekt från A och ett objekt från B. Dess utgångar A och B är lika långa som paren (A:s objekt upprepade vart och ett, B:s om och om igen), så nästa nod som får båda körs en gång för varje par: en **Lista** med X-värden och en med Y-värden in i Alla med alla, sedan in i en **Punkt**, ger en punkt i varje korsning. Högst 10 000 par.

## Geometrinoder

Gruppen **Geometri** skapar punkter och enkla former: **Punkt**, **Punktens koordinater**, **Flytta punkt**, **Avstånd**, **Dela linje**, **Punktrutnät**, **Punkter på en cirkel**, **Linje**, **Polylinje**, **Rektangel** och **Hörn**, samt dessa som ändrar punkter och polylinjer:

- **Rotera**: punkter eller polylinjer vridna kring lodlinjen genom **Centrum** med **Vinkel** i grader, moturs (utan centrum: origo). En lista med vinklar och en kontur ger en vriden kontur för varje vinkel; en lista med konturer och en lista med vinklar vrider varje kontur med sin egen vinkel.
- **Skala**: punkter eller polylinjer gjorda större eller mindre kring **Centrum** med **Faktor** (2 fördubblar dem, 0,5 halverar dem; utan centrum: origo). En **Z-faktor**, när den anges, skalar höjderna separat från planet.
- **Centrum**: mitten på rutan runt de angivna punkterna eller polylinjerna, alla tillsammans: en rektangels centrum, punkten att vrida eller skala den kring.
- **Punkter på en cirkel** har en **Startvinkel** i grader: var dess första punkt ligger, räknat moturs från X (0, standard, lägger den längs X).

## En vriden skyskrapa

Klassikern: golv från en serie, vart och ett vridet lite mer än det under, avsmalnande om du vill, med reglage för antal våningar, våningshöjd, vridning och storlek.


1. Fem indatanoder: **Heltal** ”Våningar” (12), **Tal** ”Våningshöjd” (3,2, meter), **Tal** ”Total vridning” (90, grader), **Tal** ”Bredd” (24, meter), **Tal** ”Avsmalning” (0,7: översta våningens storlek, där nedersta är 1).
2. **Serie** ”Nivåer”: Start ← Våningshöjd, Steg ← Våningshöjd, Antal ← en **Formel** `a - 1` av Våningar. Sedan verktyget **Ny våning**s nod: Höjd ← Nivåer, Våningshöjd ← Våningshöjd. Den skapar en våning på varje nivå ovanför marken. Ett nytt projekt har redan sin våning på nivå 0, som bär det första golvet: en nod **Våningar**, en **Jämför** (dess nivåer `=` 0) och ett **Filter** plockar ut den, och **Sammanfoga listor** lägger den före de nya våningarna.
3. **Rektangel**: Bredd och Djup ← Bredd. **Centrum** ← rektangelns Kontur: punkten golven vrids kring.
4. Vridningarna: en **Formel** `a / max(b - 1, 1)`, a ← Total vridning, b ← Våningar (översta våningen vrids hela vridningen); en **Serie** ”Vridningar”: Start 0, Steg ← Formel, Antal ← Våningar.
5. Storlekarna: en **Formel** `(a - 1) / max(b - 1, 1)`, a ← Avsmalning, b ← Våningar; en **Serie** ”Storlekar”: Start 1, Steg ← Formel, Antal ← Våningar.
6. **Skala**: Punkter eller polylinje ← rektangelns Kontur, Centrum ← Centrum, Faktor ← Storlekar. Sedan **Rotera**: Punkter eller polylinje ← Skala, Centrum ← Centrum, Vinkel ← Vridningar: en kontur per våning, var och en vriden och skalad.
7. Verktyget **Golv**s nod: Punkter ← Rotera, Våning ← de sammanfogade våningarna. Ett golv på varje våning, det första på bottenvåningen.
8. Pelare, om du vill: en **Skala** med Faktor 0,85 av de vridna konturerna kring Centrum, dess **Hörn**s Punkter in i en **Pelare**s Punkt, Våning ← de sammanfogade våningarna, Rotation ← Vridningar.

Gör den till ett verktyg (**Visa i Mina verktyg**), ge de fem indatanoderna ett minsta och ett största värde, så vrider och smalnar palettens reglage av tornet medan du drar i dem; **Bake** skapar våningarna, golven och pelarna i ett ångra-steg. Trettio våningar med sina pelare förhandsgranskas på ungefär en tredjedels sekund.

## Exempel

**Ny från exempel…**, bredvid **Ny graf** (och på den tomma panelen), listar de grafer som följer med Lapin, var och en med en rad om vad den skapar. Välj en så sparas en kopia i projektet, med ett namn som inte är upptaget ännu, och öppnas anpassad på arbetsytan: ändra den, tryck på **Bake**, eller öppna dess palett. Kopian är din; själva exemplet ändras aldrig, och projektet tillhör värden precis som varje graf.

- **Vriden skyskrapa**: den ovan, färdig: antal våningar, höjd, vridning, bredd och avsmalning som reglage; den skapar våningarna, ett golv på varje och fyra pelare på varje golv, med första golvet på projektets bottenvåning.
- **Pelare på ett rutnät**: ett **Punktrutnät** in i en **Pelare**; hur många pelare åt vardera hållet och deras centrumavstånd som reglage.
- **Väggar runt en rektangel**: en **Rektangel**s **Hörn** in i en **Vägg**s Start och Slut; bredd och djup som reglage.

## Läsa modellen

Gruppen **Modell** läser de element du väljer (**Valda element** och **Använd markeringen**, eller **Element av en klass**) som referenser. Varje nod tar ett element eller en lista med dem; ett element av fel sort misslyckas på sitt eget objekt och talar om varför, medan de andra läses. Modellen läses som den är nu: flytta en vägg så flyttas även förhandsgranskningen av det som grafen skapar från den. Kurvor kommer som punkter enligt samma regel som varje kurva i Lapin (ingen korda mer än en millimeter ifrån).

- **Axel**: axeln för en vägg (även en böjd), en balk, en grundbalk eller ett räcke, eller varje axel i ett rutnät, som en polylinje, med dess **Start** och **Slut**. En väggs axel ligger vid dess bas, en balks vid dess ovansida.
- **Kontur**: den slutna konturen av ett golv, ett rum, ett tak eller en tomtzon (en plantering), på dess nivå, samt dess **Hörn**.
- **Plats**: var en pelare, en plint, en möbel, en dörr eller ett fönster står, och dess **Rotation** i grader. En dörr eller ett fönster sitter på sin väggs axel, vid sin bröstning.
- **Begränsningsruta**: rutan runt valfritt elements kropp så som Lapin bygger den: dess lägsta och högsta hörn, dess centrum, dess storlek längs X och Y och dess höjd.
- **Ritgeometri**: en linje, polylinje, rektangel, båge eller cirkel ritad med ritverktygen, eller linjeverket från en importerad DXF, i modellen: på sin vys nivå (en plans på dess vånings nivå), bågar och cirklar som punkter. Den ger **Linje**, dess **Punkter**, **Start**, **Slut** samt **Centrum** för en båge eller en cirkel. Markera formerna i planen, tryck på **Använd markeringen** på en Valda element-nod och koppla in den: en ritad polylinje in i **Hörn**, sedan dess segmentstarter och -slut in i en **Vägg**, skapar en vägg längs varje sida; en ritad linje in i **Dela linje**, sedan in i en **Pelare**, skapar pelare vid dess delningspunkter.

## En graf som ett verktyg

En graf kan vara ett eget verktyg: dess indata blir fälten i en liten **palett** som räknar ut och bakar den utan arbetsytan, likadant i skrivbordsappen som i Lapin för webbläsaren.

![Raden av väggar som ett verktyg: dess palett, med väggarnas antal och höjd, de skapade väggarna och spöket i planen](shots/graphs-palette.webp)

- **Gör den till ett verktyg**: klicka på en tom plats på arbetsytan, och under **Grafen som ett verktyg** i inspektorn kryssar du i **Visa i Mina verktyg**. Dess knapp hamnar i **Mina verktyg**, i gruppen **Grafer** om du inte anger en annan, med det namn du ger den (annars grafens), en ikon (`wall`, `grid`, `star`… eller en bokstav) och ett verktygstips. Palettknappen ovanför arbetsytan öppnar också paletten.
- **Fälten** är grafens indatanoder: **Tal** (med sin enhet, meter eller grader; med ett **Minst** och ett **Mest** får det ett reglage), **Heltal**, **Text**, **Ja eller nej**, **Val**, **Valda element** (med **Använd markering**), **Våning** (vyns, om ingen väljs) och **En typ** (en väggtyp, en golvtyp… för ett verktygs Typ). Markera en indatanod och ange, under **I paletten**, om den visas där, dess etikett, dess **Ordning** (de utan ordning följer efter, uppifrån och ner som på arbetsytan), och ett tals minsta, största och steg.
- **Vad den ger**: varje **Bevaka**-nod visar sitt värde i paletten, under fälten; kryssa i **Visa dess värden i paletten** på vilken annan nod som helst (ett **Antal** av skapade väggar, en **Summa** av längder) för att visa det också. En lista visar sina första objekt och hur många det finns totalt, en lista av listor som en liten tabell.
- **Använda den**: ändra ett fält så följer spöket med direkt, med modellen orörd. Släpp taget om det (släpp reglaget, tryck på **Enter**, kryssa i en ruta, välj) så skrivs värdet in i grafen: ett ångra-steg, och arbetsytan visar det också. **Bake** skapar det som spöket visar, i ett ångra-steg.

- **Palettvärden**, under **Grafen som ett verktyg**, anger vems värdena är:
  - **Delade** (standard): det du släpper i paletten skrivs in i grafen, som ovan. Värdena tillhör grafen, sparade i projektet: en kollega som öppnar det får samma verktyg, samma fält och de senast använda värdena.
  - **Varje användares egna**: grafens värden är bara standardvärdena. Det du ändrar i paletten sparas på din dator, för det här projektet och den här grafen, och skrivs aldrig in i grafen; en kollega ser grafens värden, eller sina egna. En liten prick bredvid ett fält markerar ett av dina värden som skiljer sig från grafens. Spöket och **Bake** använder dina värden, och Bake skapar bara elementen: grafen förblir som den var, och ångra-steget är fortfarande ”Baka graf”. **Återställ till grafens värden** glömmer dina; **Spara som grafens värden** skriver in dem i grafen för alla, i ett ångra-steg. Ett av dina värden som inte längre passar (dess indatanod borttagen eller ändrad, ett val inte längre erbjudet, ett tal utanför sitt minsta och största, en våning eller en typ borta) viker undan för grafens.

I en delad session får gästerna ingen palett, liksom de inte får någon graf.

## Grupper

Markera några noder och tryck på **G** (eller gruppknappen i arbetsytans hörn) för att fälla ihop dem till en enda nod: en **grupp**. Dess ingångar är de trådar som kom in i noderna utifrån, dess utgångar de som lämnade dem; grafen räknar ut samma resultat. Markera gruppen och tryck på **Expandera gruppen** i inspektorn för att få tillbaka dess noder, där gruppen står. Indatanoderna inuti en grupp är fortfarande fält i paletten.

## Fel

En nod som misslyckas blir röd och talar om varför i inspektorn (och när du hovrar): en vägg utan längd, en division med noll. Noderna efter den anger vilken ingång som saknar värde; resten av grafen räknas fortfarande ut. När bara vissa objekt i en lista misslyckas blir noden bärnstensgul och anger hur många.

## Meddelanden

Under arbetsytan listar en remsa kallad Meddelanden vad den senaste utvärderingen hittade: varje nod som misslyckades eller varnade, med dess namn och orsak; noder som lämnats utan något att arbeta på eftersom en ingång före dem misslyckades; de gränser grafen nådde; samt en rad med hur många kommandon den körde och hur lång tid det tog. Öppna den med dess pil, filtrera efter Fel, Varningar eller Alla, kopiera raderna som ren text eller rensa dem. Klicka på en rad för att markera dess nod och föra den till mitten av arbetsytan. Varje utvärdering ersätter raderna från den föregående, så redigering svämmar aldrig över listan; Bake lägger till sin egen rad, hur många element den skapade i ett ångra-steg eller varför den nekade. Hopfälld är remsan en rad med det senaste meddelandet och antalet fel. Dess höjd, och om den är öppen, kommer ihåg. Gäster har ingen Grafer-panel, så inget ändras för dem.

## Bake

**Bake** skapar det som spöket visar, i ett ångra-steg som heter **Baka graf**. Om någon av verktygens noder misslyckas skapas ingenting och Lapin talar om vilken nod som misslyckades. När det är bakat döljs spöket (ögat visar det igen).

![Raden av väggar bakad: tre väggar, ett ångra-steg](shots/graphs-baked.webp)
 Baka igen efter en ändring så skapar grafen nya element; de som skapats tidigare förblir som de är (en graf som håller sina element uppdaterade är planerad).

## Bra att veta

- En graf kör ingen kod och kan inte läsa eller skriva filer: verktyg som importerar, exporterar eller öppnar projekt erbjuds inte som noder.
- En graf utvärderas i högst 5 sekunder och kör högst 2 000 kommandon på en gång; en lista rymmer högst 10 000 objekt.
- I en delad session tillhör grafer värden, precis som skript: en gäst kan inte öppna, förhandsgranska, baka, byta namn på eller ta bort dem; deras Grafer-panel talar om det.
