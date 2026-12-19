---
title: Materialgrafik
order: 91
summary: "Ställ in hur varje material skrafferas, fylls och konturtecknas i snitt, planer och elevationer, i verklig storlek och efter skala; välj, redigera och dela materialstandarder; grafikuppsättningar per vystil; skrafferingsmönster som du ritar själv."
---

En ritning är inte bättre än det sätt dess material ser ut på. Varje material anger hur det ritas, och en **materialstandard** anger det för alla material som inte säger något själva: teglets skraffering, betongens prickning, isoleringens slingor. Du kan ställa in allt för hand, välja en standard eller göra både och.

## De tre vytyperna

Varje material har sin grafik på tre ställen, under **Hantera → Material → 2D-grafik**:

- **Snitt (sektion)**: det som visas i en sektion och för skurna skikt i en vägg eller ett bjälklag överallt.
- **Snitt (plan)**: samma sak i en plan. Det utgår från sektionens och ändrar bara de fält du ställer in.
- **Elevation**: de ytor som en elevation eller en sektion ser bortom snittet.

![Grafiken för ett material: de tre vytyperna, förhandsgranskningen och skrafferingen](shots/material-graphics-hatch.webp)

Det du lämnar oangivet kommer från materialets standard och därefter från dess namn, som tidigare. Ett fält du ställer in får fet etikett och en pil för att återställa det till standardvärdet; standardvärdet visas som grå text i fältet.

![En väggtyp skuren i en sektion: tegel skrafferat med 0,35 mm och ett andra mönster under](shots/material-graphics-section.webp)

## Skraffering

- **Mönster**, **Skala** och **Vinkel**. **Justering**: *Med elementet* (i en plan vrider sig skrafferingen med varje vägg: en vägg i 30° får sina 45°-linjer i 75°, sina skift längs väggen, och skiktens skrafferingar fortsätter från ett skikt till nästa), *Fast mot vyn* (skrafferingen behåller sin vinkel på ritningsbladet oavsett väggens vinkel och fortsätter från ett element till nästa) eller *Varje skikt* (den börjar vid varje band längs dess längsta kant). Med *Varje skikt* väljer **Börja på** var tvärs över skiktet den börjar: bandets **Längsta kant** (som tidigare), **Utsida** (sidan mot elementets första skikt: en väggs utsida, ett bjälklags eller taks ovansida) eller **Insida**. Mönstret läggs då från den sidan in i skiktet, så ett blockmönster i verklig storlek vars skift är lika högt som skiktet är tjockt fyller det exakt, ett skift per skikt, i både planer och sektioner. Ett skikt utan grannskikt i vyn (en enskiktsvägg) börjar på sin längsta kant. **Vinkel** vrider det ytterligare. Ett projekt skapat sedan november 2026 justeras med elementet om inget annat anges på materialet; ett projekt sparat före dess behåller sina skrafferingar fasta mot vyn, så som det ritade dem, tills du ställer in ett material på *Med elementet*. Bjälklag, pelare och allt i en sektion saknar riktning i vyn och ritas som *Med elementet* på samma sätt som *Fast mot vyn*; en böjd väggs skraffering följer dess korda.
- **Isolering** (mönstret BATT) är mineralullens vågsymbol: en kedja av droppformade slingor, den ena med sitt runda huvud mot skiktets ena sida, nästa mot den andra. Huvudena på respektive sida vidrör varandra, och varje slinga har två raka sidor som löper tvärs över skiktet till en spets där två huvuden på motsatt sida möts, så att sidorna bildar en sicksack av parallella par. Huvudena är 0,4 av skiktets bredd och slingbredden anpassas så att ett helt antal slingor fyller skiktet från ände till ände, utan halv slinga i någondera änden. Endast hela slingor ritas. Där två väggars skikt av samma isolering och tjocklek möts i ett hörn (gerade eller stumma, från en svag böjning till ett skarpt 45°-hörn) löper isoleringen vidare runt hörnet i ett stycke: varje väggs kedja går fram till innerhörnet och slingorna svänger runt det, med spetsarna runt innerhörnet och huvudena mot ytterkanterna och varje slingas sidor parallella med grannarnas. Vid rät vinkel blir det en slinga på diagonalen vars huvud fyller ytterhörnet. Där ett skikt skärs av en öppning, slutar fritt, möter en annan vägg i ett T-möte eller möter ett skikt med annan tjocklek eller ett skarpare hörn slutar kedjan på en hel slinga så nära änden som en får plats. I en plan löper den längs varje väggs egen axel, i valfri vinkel och runt en böjd vägg (huvudena följer bågen), mellan skiktets sidor oavsett hur dess ändar är skurna. Det första huvudet ligger mot skiktets vänstra sida sett från väggens startpunkt (på ett fristående band mot ovansidan, eller vänstersidan när det löper uppåt på sidan); en skrafferings-**vinkel** på 180 placerar det på den andra sidan (i ett hörn avgör svängen vilken sida huvudena ligger mot), och skrafferings-**skalan** gör slingorna bredare (upp till 1,15) eller smalare (ner till 0,5). I IFC skrivs den som närmaste linjeskraffering med namnet BATT, vilket Lapin läser tillbaka.
- **Övriga isoleringsmönster** kan väljas i skrafferingslistan (inget tilldelas utifrån materialnamnet; mineralull behåller BATT, och EPS, XPS och PIR behåller RIGID): FOAMBOARD (ett rutnät av cirklar), REFLECTIVE (rader av sicksack), BLANKET (ett tätt rombgaller), FIBERGLASS (rader av fjäll), BLOWNIN (en vaxkaka), RIGIDFOAM (rundade kvadrater med små romber i hörnen), ACOUSTIC (sammanflätade rader av spetsiga ovaler), RIGIDFIBER (band av linjer som korsar varandra i flacka vinklar) och COTTONFIBER (ett galler av långa linser). Deras skala styr storleken, som för alla skrafferingar. FOAMBOARD:s cirklar och RIGIDFOAM:s kvadrater och romber ritas hela eller inte alls där ett skikt slutar, aldrig skurna mitt itu.
- **Färg**: automatisk använder kategorins färg.
- **Linjebredd, mm**: skrafferingslinjernas bredd på papper, ur ISO-serien (0,13, 0,18, 0,25, 0,35, 0,5, 0,7, 1,0) eller valfritt värde från 0,05 till 5. Den gäller före **Penna**.
- **Linjetyp**: heldragen, streckad, prickad eller en egen; **standard** tar bort materialets egen linjetyp igen.
- **Opacitet** och **Halvton**: skrafferingen som en ljusare ton, som bakgrund.

![Varje skikt, börjat på utsidan](shots/material-graphics-layer-face.webp)

![En blockvägg i en sektion: ett skift block tvärs över skiktet, från utsidan](shots/material-graphics-layer-face-section.webp)

![Bakgrunden: fyllning och ett andra mönster](shots/material-graphics-background.webp)

## Bakgrund, kontur och skiljelinjer

- **Fyllning**: *ingen*, *materialfärg* eller en egen färg, med dess **opacitet**. En fyllning utan skraffering blir en enfärgad ton.
- **Andra mönster**: en skraffering under den första, med egen skala, vinkel, färg och linjebredd, på samma sätt som Revits bakgrunds- och förgrundsmönster.
- **Snittkontur** och **Skiljelinjer**: färg, linjebredd och linjetyp för linjen runt ett skuret element och för linjen mellan två skikt. Där två material möts och båda anger en linjebredd vinner den tjockare.

![Snittkontur och skiljelinjer](shots/material-graphics-lines.webp)

**Förhandsgranskningen** högst upp ritar materialet mellan två enkla grannar (**Remsa**) eller som ett band mellan skikt (**Band**), i den skala du väljer, med exakt samma kod som en vy.

![Förhandsgranskningen i skala 1:50](shots/material-graphics-preview.webp)

## Flera material och kopiering

Kryssa i rutorna bredvid flera material så går **ändringar till alla** på en gång, i ett enda ångra-steg. **Kopiera grafik från…** överför ett annat materials egen grafik (sektion, plan och elevation) till materialet eller de ikryssade materialen.

![Två material ikryssade: en ändring går till båda](shots/material-multi.webp)

![Kopiera grafik från ett annat material](shots/material-copy-graphics.webp)

Samma redigerare öppnas bredvid ett skikts skrafferingsruta i **Väggtyper** och **Bjälklagstyper**, så att du kan ändra ett material direkt där du väljer det.

![Grafikredigeraren bredvid ett skikts ruta](shots/layer-swatch-graphics.webp)

## Verklig storlek och ritningsmönster

Ett mönster anges i **pappersmillimeter** (*Ritning*: samma avstånd vid varje skala, som för ett snitt i en sektion) eller i **verkliga** millimeter (*Verklig storlek*: ett tegelskift är 63 mm högt vid 1:20, 1:50 och 1:100, så det blir finare ju mindre skalan är). **Enheter** i materialets grafik väljer detta; *mönstrets egna* följer mönstret. I verklig storlek är **Skala** 1 objektets verkliga storlek och 2 dubbelt så stort.

En skraffering som ska behålla sin proportion i ritningen när vyns skala ändras (inställd vid 1:50, samma mönster på objektet vid 1:100 och 1:10) är alltså i **Verklig storlek**; ett **Ritnings**-mönster behåller i stället sitt utseende på papperet, samma avstånd i millimeter i varje skala. En skraffering som du ritar själv (**Rita → Skraffering**) har samma **Enheter** i sina egenskaper: om du byter enhet behåller den sitt utseende i vyns skala (skala 1 i ritningsenheter vid 1:50 blir 50 i verklig storlek), och därefter följer den skalan enligt ditt val.

Lapin levereras med mönster i verklig storlek: fasadtegel i tre format (240 × 63, 240 × 71 och 215 × 65), block, plattor på 300 och 600 mm, brädor, sten, takpannor och stående falsat plåttak. Nya projekts fasader och golvbeläggningar hämtar dem utifrån materialnamnen; projekt skapade före behåller de ritningsskrafferingar de hade.

**Minsta skrafferingsavstånd** (**Vyinställningar**, **Hantera → Vystilar**) hindrar en skraffering i verklig storlek från att bli en svart bläckfläck: linjer som ligger tätare än detta på papper (standard 0,7 mm) ritas inte, och ytan visas som en kontur med enfärgad fyllning. 0 ritar alla linjer.

### Skrafferingens origo

Ett mönster i verklig storlek börjar sina skift vid elementets bas, så att tegelstenarna i en vägg fortsätter in i nästa. För att börja dem någon annanstans markerar du elementet: **Skrafferingens origo** i egenskapspanelen (fliken **2D / Vy**) tar två längder, längs elementet och uppåt från dess bas, och **automatisk** innebär basen.

![Raden Skrafferingens origo i egenskapspanelen](shots/hatch-origin-panel.webp)

I en plan, en elevation eller en sektion visar ett markerat element också ett **handtag för skrafferingens origo**: dra i det till den punkt där ett skift ska börja.

Origot flyttar också snittskrafferingen i en plan: längs en väggs axel när skrafferingen följer elementet, och när skrafferingen är *Fast mot vyn* utgår den från den punkt handtaget visar (längs axeln och åt vänster för en vägg eller balk, åt höger och uppåt från det nedre vänstra hörnet för en pelare eller ett bjälklag), så att ett eget mönster linjerar med elementet i stället för ritningens origo. I en sektion, och för ett bjälklag eller en pelare i en plan, gäller samma sak för en skraffering *Med elementet*, som läggs utifrån vyn där: varje skikt i elementet flyttar med origot, även dina egna mönster. En skraffering på *Varje skikt* flyttar längs skiktet från origot och stannar kvar på sin egen kant eller sida tvärs över det. Utan angivet origo ritas skrafferingen som tidigare.

Ett rum har också ett origo för sin golvbeläggnings skraffering i plan: åt höger och uppåt från konturens nedre vänstra hörn, med **Vid hörnet** för att börja plattorna i dess hörn (se [Rum](rooms.md#room-finishes)).

![Handtaget för skrafferingens origo på en markerad vägg](shots/hatch-origin-grip.webp)

## Efter skala

En ritning i 1:200 ska inte se ut som en i 1:20. **Efter skala** längst ned i grafiken innehåller steg; varje steg är ett intervall (*från 1:*, *till 1:*) och de fält det ändrar. Det första steget som täcker vyns skala vinner och ändrar endast de fält det anger. **Förenkla i små skalor** lägger till två steg (enfärgad grå fyllning från 1:100, solid från 1:200) att redigera. Ögat på ett steg visar förhandsgranskningen i den skalan. För att styra linjerna i stommen och beklädnaden i en väggtyp var för sig, oavsett deras material, har ett skikt i typen sina egna **Pennor efter skala** i [Väggtyper](walls.md#wall-types).

![Steg efter skala](shots/material-graphics-steps.webp)

### Snitt i liten skala

För en hel vy väljer **Snitt i liten skala** i **Vyinställningar** (och varje stil i **Vystilar**) hur skurna element ritas från en viss skala (**från 1:**, standard 1:200):

- **Som material**: inget ändras.
- **Solid**: varje element som en enda yta i en färg.
- **Endast kontur**: ingen skraffering, ingen fyllning, bara elementets kontur.
- **Endast stomme**: stomskiktet fyllt, övriga skikt tomma, alla linjer behållna.

![Vyinställningarna: minsta skrafferingsavstånd, snitt i liten skala och materialgrafikuppsättning](shots/view-material-graphics.webp)

![Samma inställningar i Vystilar](shots/view-styles-material-graphics.webp)

## Materialstandarder

En standard är en lista med regler där varje regel matchar materialnamn (på flera språk, eller en kategori) och ger grafik. **Hantera → Materialstandarder…** (även **Material → Materialstandarder…**) listar dem. En standards beskrivning visar sin första rad; **Mer information** vecklar ut resten. När dialogrutan öppnas från **Material** eller från **Ritningsstandarder → Material** har den knappen **Tillbaka till Material** (till det material du var på) eller **Tillbaka till Ritningsstandarder** bredvid rubriken, och precis som Material kan storleken ändras via det nedre högra hörnet.

![Standarderna: Lapins egen och fyra normer](shots/material-standards.webp)

- **Inbyggda:** *Lapin* (1.2, standardutseendet, som även läser italienska namn och hindrar asfalt och elastomerlager namngivna på italienska, spanska, franska, tyska, portugisiska eller polska från att ritas som tätskikt eller betong; 1.0 är det som projekt skapade före 18.11.2026 behåller), *ISO 128-50*, *DIN 1356*, *România (SR ISO 128-50)* och *BS 8888 / BS 1192*. Normerna har ritats av Lapin utifrån deras allmänna principer och är markerade som **Vägledande**: kontrollera dem mot den standard dina ritningar måste följa. En standard väljs aldrig automatiskt åt dig efter språk eller land.
- **Välj vid nytt projekt:** **Materialstandard** på startskärmen, och under **Inställningar → Språk och nya projekt → Nya projekt** för alla nya projekt. Ett projekt skapat tidigare ritas som det gjorde förut.

![Välja standard på startskärmen](shots/material-standard-start.webp)

![I Inställningar](shots/preferences-material-standard.webp)

- **Tillämpa…** visar en förhandsgranskning: för varje material utseendet i snitt, plan och elevation före och efter. Utan **Skriv över grafik inställd för hand** behåller ett material med egen grafik den, och standarden ger bara grafik till de material som saknar det. **Visa bara det som ändras** döljer resten. Ett enda ångra-steg återställer allt.

![Tillämpa en standard, med förhandsgranskning](shots/material-standard-apply.webp)

- **Duplicera** en inbyggd standard för att redigera den (inbyggda är skrivskyddade). Redigeraren listar reglerna (den första som matchar vinner; dra, flytta upp eller ner, duplicera, ta bort), var och en med sina namn per språk, ett kategorifilter och den grafik den ger, med samma fält som ett material. En standard bär också sina egna **.pat**-mönster.

![En standards regler](shots/material-standard-editor.webp)

- **Spara projektets grafik som en standard…** skapar en standard av det du har ställt in för hand på projektets material.

![Spara projektets grafik som en standard](shots/material-standard-from-project.webp)

- **Exportera** och **Importera…** flyttar en standard som en fil; filen **.lapinstandards** bär den tillsammans med kontorets övriga standarder.
- **Från butiken**: sök i katalogen efter land och norm; **Förhandsgranska** ritar dess referensblad, **Installera** sparar den på den här datorn, **Uppdatera** hämtar en nyare version (projektet ändras inte förrän du använder den), **Använd** tar in den i projektet och öppnar förhandsgranskningen. **Publicera till butiken…** i en standards redigerare sparar filerna och öppnar författarsidan.

![Fliken Butik](shots/material-standard-store.webp)

## Grafikuppsättningar per vystil

En **materialgrafikuppsättning** anger hur material ritas i de vyer som använder den, utöver vad materialen själva anger: massivt grå betong i en konstruktionsvy, ytskikt utan skraffering, isolering i halvton. **Hantera → Materialgrafikuppsättningar** listar dem. *Konstruktion* och *MEP* är inbyggda; skapa dina egna med **Ny uppsättning**, **Importera…**, **Byt namn**, duplicera, exportera eller ta bort.

![Materialgrafikuppsättningarna](shots/material-graphics-sets.webp)

Varje post matchar ett material, ett namnuttryck eller en kategori och ger grafik för de tre vytyperna; den mest specifika posten vinner. En vystil anger sin uppsättning (**Materialgrafik** i **Vystilar**), och en enskild vy kan ange en annan eller *ingen* (**Vyinställningar**). Nya projekts stilar för Konstruktion och MEP använder *Konstruktion* och *MEP*.

## Underkategorier och filter i Synlighet / Grafik

I **Synlighet / Grafik** kan du fälla ut en kategori (t.ex. en vägg) för att se dess **underkategorier**: stomme, ytskikt, isolering, tätskikt och övriga skikt. Var och en har **Linjefärg**, **Linjebredd**, **Fyllning**, **Snittskraffering** och **Halvton**, så att en vy kan rita ytskikten utan skraffering eller isoleringen ljusare.

![En väggs underkategorier med deras grafik](shots/vg-subcategory-graphics.webp)

På fliken **Filter** kan ett filter också ange **Snittskraffering**, **Snittfyllning**, **Skrafferingsfärg**, **Skraffering i halvton**, **Snittlinje** och, för elevationer, **Ytskraffering** och **Ytfyllning**. Det första filtret i listan som träffar ett element ger varje fält.

![Ett filter som ändrar skraffering och fyllning](shots/vg-filter-hatch.webp)

Det starkaste vinner: elementets egen grafik, vyns filter, underkategorin, vyns grafikuppsättning, snitt i liten skala, vägg- eller bjälklagstypens skikt (dess [pennor efter skala](walls.md#wall-types)), materialets steg, materialet och sist standarden.

För att ändra ett enskilt elements skraffering i en enda vy (en grundmurs skrafferingsskala, borttagen skraffering på en elevation), markera det och använd **Grafik i den här vyn…** (högerklick eller Egenskaper → **Grafik i vyn**): det är den starkaste nivån av alla. Se [Grafik i den här vyn](views.md#graphics-in-this-view).

## Skrafferingsmönster

**Hantera → Skrafferingsmönster** listar de inbyggda mönstren, **Detta projekts** egna och **Mina mönster**. Förutom **Importera .pat** och **Exportera .pat** kan **Nytt mönster** skapa ett mönster från dess siffror: en linjefamilj består av **Vinkel**, **Origo** (x, y), **Delta** (x, y: förskjutningen till nästa linje) och **Streck** (**+ Streck**, **+ Mellanrum**, **+ Punkt**); **Lägg till en familj** lägger till korsande linjer. Förhandsgranskningen och det verkliga avståndet visas medan du skriver, och **Enheter** och **Skala** anger hur det läggs ut. **Skapa mönster** sparar det; om du byter namn på ett mönster följer det med till varje material, standard, uppsättning och filter som nämner det. Ett mönster som används tas inte bort utan att fråga först.

![Ett mönster skapat från sina siffror](shots/hatch-patterns-family.webp)

Klicka på ett mönsters namn för att öppna det. **Detta projekts** egna mönster redigeras direkt på plats: ändra vinkel, origo, delta och streck, namn, beskrivning eller enheter och klicka på **Spara**. De inbyggda mönstren är fasta (deras fält är nedtonade); för att ändra ett sådant använder du det som utgångspunkt för ditt eget:

- **Duplicera** (valfritt mönster med linjer eller en ruta, inbyggt eller eget) öppnar ett nytt mönster som börjar som en kopia av det, med namnet *NAMN-KOPIA*; ändra det och klicka på **Skapa mönster**. Inget sparas före det.
- **Nytt mönster → Börja från** gör samma sak från listan: välj det mönster du vill utgå från, eller *Tomt* för en linje i 45°.

![Ett nytt mönster påbörjat från ett inbyggt mönster](shots/hatch-patterns-start-from.webp)

**Ta bort** (i redigeraren, eller papperskorgen bredvid ett projektmönster i listan) tar bort ett projektmönster efter bekräftelse. Om mönstret används visas i hur många ställen det anges: om det tas bort ändå förlorar material, standarder och uppsättningar den skrafferingen, och ritade skrafferingar får 45°-linjer (*LINES45*); själva elementen förblir orörda och **Ångra** återställer allt i ett enda steg. De inbyggda mönstren kan inte tas bort.

### Spara som skrafferingsmönster

Rita mönstret med linjer, polylinjer, bågar och cirklar i valfri vy (ett murförband, en plattfog), markera dem och välj **Rita → Fyllning → Spara som skrafferingsmönster** (eller skriv **SAVEHATCH**). Klicka på två hörn för cellen (eller tryck <kbd>Enter</kbd> för ritningens yttergränser), namnge det och välj enheterna **Ritning** eller **Verklig storlek**.

![Spara ritade linjer som ett mönster](shots/save-hatch.webp)

Raka linjer och punkter som upprepas längs cellen blir exakta linjefamiljer, som kan exporteras i en **.pat**-fil till ett annat program. Bågar och cirklar skapar ett rutbaserat mönster, som Lapin ritar, DXF överför som linjer och IFC som närmaste skraffering.

![Mönstret finns i projektet](shots/save-hatch-result.webp)

**Öppna i redigeraren** visar det med dess linjefamiljer.

![Det sparade mönstret i listan](shots/hatch-patterns-saved.webp)

Se även [Material, texturer och skrafferingar](materials.md), [Vyer och sektioner](views.md) och [Ritning](drafting.md).
