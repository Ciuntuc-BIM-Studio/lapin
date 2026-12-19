---
title: Grupper och upprensning
order: 112
summary: Håll ihop element som en grupp, öppna en grupp för att redigera den, markera med område eller lasso i 3D och dölj det som är i vägen.
---

## Grupper

En grupp håller ihop element. Markera dem och klicka på **Grupp → Skapa grupp** (<kbd>GP</kbd>). Ett klick på vilken medlem som helst markerar sedan hela gruppen, både i planer och i 3D. Gruppen flyttas, kopieras, roteras, speglas och tas bort som en enhet, och en kopia blir en egen grupp. I IFC är en grupp en IfcGroup, så andra program ser den också.

Högerklicksmenyn i en plan, en sektion eller en fasad har samma kommandon: **Skapa grupp** för markeringen, och på en grupp **Upplös grupp** och **Redigera grupp**. Linjer, texter och skrafferingar som ritats i en vy grupperas också, inklusive linjerna från en importerad DXF-plan, så att en hel ritning kan flyttas som en enhet.

![Linjer ritade i planen, grupperade från högerklicksmenyn](shots/group-drafting.webp)

Egenskaperna för en markerad grupp visar antalet element den innehåller, med tre knappar: **Redigera grupp**, **Upplös grupp** och **Markera medlemmar**.

![En markerad grupp: dess medlemmar tända, dess egenskaper](shots/group-selected.webp)

## Grupphanteraren

Projektutforskarens flik **Grupper** är Grupphanteraren (även **Hantera → Grupphanteraren**, eller **Grupphanteraren** i en grupps egenskaper). Den flyttas, dockas och flyter tillsammans med utforskaren. Den listar först **Namngivna grupper**, sedan **Namnlösa grupper** (*Grupp 1*, *Grupp 2*…) och därefter **Länkade referenser – underlägg** (de länkade DXF-, IFC-, Lapin- och punktmolnsfilerna). Klicka på ett namn för att byta namn på det: en grupp som får ett eget namn flyttas upp till de namngivna. Grupper du aldrig namnger fungerar som tidigare; ingenting behöver organiseras.

Varje rad har tre knappar, **V** (synlig), **G** (grå) och **I** (osynlig):

- Den första uppsättningen gäller hela projektet: en grå grupp ritar sina medlemmar i halvtonsgrått på varje plan, sektion, ritningsblad och PDF, och halvtransparent i 3D; en osynlig grupp utelämnas ur dem.
- Den andra uppsättningen gäller enbart den öppna vyn (en plan, en sektion, en fasad eller en 3D-vy). **—** betyder att vyn följer projektet, vilket är utgångsläget för varje ny vy. En vy som visar **V** håller gruppen synlig där även när projektet döljer den.
- För en länkad fil motsvarar de tre knapparna dess **Visad** och **Halvton** från **Hantera → Länkar**, för hela projektet.

Knapparna i slutet markerar gruppen, öppnar den för redigering (**Redigera grupp**, precis som ett dubbelklick gör) och zoomar vyn till den.

## Redigera en grupp

Dubbelklicka på en medlem, eller klicka på **Redigera grupp** (<kbd>EG</kbd>). Resten av modellen ritas blekt och går inte att markera, och ett klick markerar en medlem i taget. Ta bort, flytta eller ändra medlemmar som vanligt. **Ta bort från grupp** tar ut de markerade medlemmarna. **Klar**, eller <kbd>Esc</kbd>, stänger gruppen. En grupp försvinner när dess sista medlem tas bort.

![En grupp öppen för redigering: trädgårdsmuren utanför den blekt](shots/group-edit.webp)

## En grupp som ett enda element: dess IFC-klass

En grupp eller en komponent kan vara ett enda element av en IFC-klass: en receptionsdisk eller en bardisk byggd av Studio-lådor, ett skåp, en bänk. Markera gruppen och välj dess **IFC-klass** i dess egenskaper, **Möbler** för en disk. Klassens **Fördefinierad typ** (ett skrivbord, ett bord, en hylla…) och ett **Typ**-namn, *Receptionsdisk*, är valfria.

1. Rita delarna: Studio-lådor eller valfria solider.
2. Markera alla och klicka på **Grupp → Skapa grupp** (<kbd>GP</kbd>), eller **Grupp → Skapa komponent** (<kbd>CK</kbd>) för att upprepa den.
3. I gruppens egenskaper sätter du **IFC-klass** till **Möbler** och skriver dess **Typ**.
4. Skapa en **Möbelförteckning** (**Konstruktion → Förteckningar…**, eller **+** bredvid **Förteckningar** i projektutforskaren): disken visas som en rad, med sin typ, sort, storlek (bredd × djup × höjd) och rummet den står i.

En klassad grupp listas en gång i förteckningar, som ett enda element av sin klass, med sitt namn, sin typ, sin storlek och sina medlemmars material; dess medlemmar får inga egna rader. IFC-exporten skriver den som ett enda element av den klassen, en IfcFurniture för möbler, med gruppens GlobalId: medlemmarnas kroppar blir dess kropp och skrivs inte ut separat. Den förblir en grupp: öppna den för att ändra en del. För en komponent tillhör klassen komponenten: varje instans blir en möbel av komponentens typ, och förteckningen räknar dem. En grupp som görs till komponent för vidare sin klass. **Ingen (en grupp)** gör den till en vanlig grupp igen.

![En receptionsdisk byggd av lådor, grupperad och klassad som möbel](shots/group-classed.webp)

## Komponenter

En komponent är en grupp vars kopior förblir likadana, som i SketchUp eller som en modellgrupp i Revit: ändra en så ändras alla. Den passar för sådant du upprepar många gånger: en planteringslåda, ett fack i ett skärmtak eller en fasad, en köksö, ett takfönster, ett typbadrum. Den tar projektets egna element av alla slag: **väggar** (med dörrar och fönster i dem), bjälklag, rum, möbler, Studio-solider. Element som refereras från en importerad fil kan inte ingå i en komponent: de stannar där filen placerade dem.

Markera elementen och välj **Grupp → Skapa komponent** (<kbd>CK</kbd>). Kopiera den sedan som du kopierar vad som helst: **Kopiera**, **Rotera**, **Kopiera till våningar**. Varje kopia är en **instans**.

- **Dubbelklicka** på en instans för att öppna den, som en grupp. Det du ändrar inuti (en kontur, en höjd, en tryck/drag-ändring, en ny eller borttagen medlem) ändras i varje instans, i ett enda ångra-steg.
- **Flytta och vrid** en instans på egen hand: de andra stannar där de är, och en ändring når en vriden instans i dess vridna läge.
- **Gör unik**, i dess egenskaper, låter en instans gå sin egen väg. **Markera instanser** markerar dem alla.
- **Spegla** behåller den som en instans, spegelvänd: det du ändrar i den ena når den andra spegelvänt.
- **Väggar** i en komponent ansluts sinsemellan som du ritade dem, i varje instans. Där en av dem möter en vägg som inte ingår i någon instans stannar den i den: dess ände kapas vid den väggens yta och den andra väggen lämnas som den är, så att flytta eller redigera en instans aldrig ändrar väggarna runt omkring den. Markera en dörr tillsammans med sin vägg: en dörr ensam kan inte ingå i en komponent.

![Ett fasadfack av väggar gjort till komponent, kopierat och speglat längs fasaden, med noter i en detaljuppsättning](shots/component-walls-plan.webp)

### Detaljuppsättningar

En komponent kan bära med sig 2D-information, precis som Revits kopplade detaljgrupper: linjer, skrafferingar, texter, symboler, taggar och måttsättningar som ritats i en plan, en sektion eller en fasad, samlade i namngivna **detaljuppsättningar** såsom *Teknisk* eller *Sälj*. Varje instans ritar dem på sin egen plats, vriden eller speglad med den: en plans noter på varje plan för dess våning, en sektions eller fasads noter på den sidan av instansen.

- Rita noterna i en plan över en instans. Markera dem tillsammans med instansen (eller öppna instansen först) och välj **Grupp → Lägg till i detaljuppsättning** (<kbd>DS</kbd>), eller **Lägg till i detaljuppsättning** i instansens egenskaper. Skriv uppsättningens namn: ett nytt namn skapar en ny uppsättning. Ritningsobjekt som markeras med elementen när du skapar komponenten hamnar i en uppsättning som heter *Detaljer*.
- Redigera dem inuti vilken instans som helst, som vilken medlem som helst: flytta en linje, ändra en text, ta bort en skraffering. Varje instans följer efter, i ett enda ångra-steg. En tagg i en uppsättning taggar samma element i varje instans.
- Varje vy väljer vilka uppsättningar den visar: **Synlighet / Grafik → Anteckningar → Detaljuppsättningar för komponenter**. En ny vy visar alla; bocka ur *Sälj* på de tekniska planerna och *Teknisk* på säljritningarna. Grafikuppsättningen i en vymall gör detta för alla sina vyer.
- Noter som ritats i en sektion eller en fasad hör till den sida av komponenten som vyn tittar på: framsida, baksida, vänster eller höger. Varje sektion och fasad som ser på den sidan av en instans, och ser den, ritar dem: en not ritad på södra fasaden av ett fack visas på norra fasaden av en vänd kopia, och spegelvänt på dess speglade kopior. En vy som ser instansen snett tar inga sidonoter. Flytta, vrid eller spegla dem i vyn med Ändra-verktygen.
- **Ta bort från grupp** eller **Upplös grupp** gör om en detalj till vanligt ritningsobjekt: en plans på sin vånings plan, en sektions eller fasads i en vy som ser den sidan, där den låg.

![En vys detaljuppsättningar i Synlighet / Grafik](shots/component-detail-sets.webp)

### Lägenhetstyper

En **lägenhetstyp** är en komponent som namnges och listas som en lägenhet. Markera en lägenhets väggar, rum och möbler och välj **Grupp → Skapa lägenhetstyp** (<kbd>CU</kbd>). Dörrar och fönster i dessa väggar följer med. Kopiera den, rotera den eller **Spegla** den, som lägenheten på andra sidan av ett trapphus: en ändring i den ena når de andra, spegelvänt där de ligger, och varje element behåller sin identitet i IFC.

En lägenhetstyp innehåller innerväggarna, dörrarna mellan rummen, rummen och möblerna. Byggnaden innehåller fasaden, väggarna mellan lägenheter och korridoren. Mötet mellan de två tillhör varje instans:

- En innervägg stannar i den byggnadsvägg den når: dess ände kapas vid den väggens yta och byggnadsväggen lämnas som den är. Detta beräknas om varje gång en instans placeras, flyttas eller speglas, och när en byggnadsvägg ritas eller flyttas intill den. Att flytta en byggnadsvägg ändrar bara den lägenhet som berör den.
- Entrédörrar och fasadfönster hör till rummet, inte till väggen: välj dem i rummets egenskaper (se [Dörrar och fönster från rummet](rooms.md)). Varje instans får då sin egen dörr i byggnadsväggen på den sidan, spegelvänd i en speglad instans. Att flytta eller vända en sådan dörr för hand, eller ändra dess typ, ändrar den i varje instans. Där ingen vägg kan ta emot den anges det i rummets egenskaper.

En lägenhetstyp har en fast storlek: den sträcks inte ut för att passa ett bredare eller smalare utrymme.

**Kopiera till våningar** kopierar en instans som en ny instans, som stannar i den våningens väggar. I IFC är en instans en grupp av vanliga element med egenskapsuppsättningen `Lapin_Unit` (`Lapin_Component` för andra komponenter). Importera filen igen med **Som en grupp** urbockat så blir den en instans igen; med alternativet ibockat, som är standard, förblir elementen vanliga medlemmar i filens enda grupp.

![En lägenhetstyp i två instanser, den andra speglad](shots/units-plan.webp)

**Hantera → Komponenter** öppnar [Placeringskatalogen](interface.md#placeringskatalogen) på komponenterna: ett kort kopierar en instans från en baspunkt. Dess knapp **Komponenter…** listar projektets komponenter och hur många instanser var och en har. Byt namn på dem där, eller markera alla instanser av en komponent. Instanserna är vanliga element i planer, sektioner, förteckningar, mängder och exporter, var och en med sitt eget GlobalId.

![En komponent i fyra instanser, en vriden: konturen ändrad i en, följd av alla](shots/components-3d.webp)

![Egenskaper för en instans: komponenten, Markera instanser, Gör unik](shots/component-properties.webp)

## Mönster

**Ändra → Mönster** gör kopior av markeringen, vilket element eller vilken grupp som helst, på ett av fyra sätt. **I rad** ger ett steg längs x, y och z. **I ett rutnät** ger kolumner × rader (och våningar, om du vill ha fler än en): steget x, y, z går från en kolumn till nästa, radsteget från en rad till nästa och nivåsteget lyfter varje nivå. **Runt en centrumpunkt** ger vinkeln som kopiorna fyller och centrum (360° fördelar ett helt varv). **Längs en bana** placerar dem längs en linje du klickar på.

Dialogrutan visar bara det som det valda sättet behöver och ändras med det: en rad frågar efter sitt steg, ett rutnät efter sina kolumner, rader, nivåer och steg, runt ett centrum efter kopiorna, vinkeln och centrum, längs en bana efter det som listas nedan. När ett svar inte kan skapa ett mönster förblir rutan öppen, markerar fältet och talar om vad den behöver, *Steg x: Ange steget från en kopia till nästa*. Dra rutan i dess titelrad för att se ritningen under den.

För runt ett centrum är **Centrum anges genom** inställt på **Klick i en planritning** när en plan, en sektion eller en ritningsvy är öppen: efter **OK** ritas kopiorna runt pekaren medan du flyttar den, och ett klick (eller `x,y` skrivet på kommandoraden) sätter centrum där. **Att skriva det** frågar i stället efter **Centrum x** och **Centrum y** i dialogrutan, liksom i 3D-vyn.

![En ritad rektangel i ett mönster runt ett centrum: kopiorna ritade runt pekaren före klicket](shots/array-polar.webp)

För en rad eller ett rutnät väljer **Steget anges av** hur steget kommer in: genom att skriva det, eller genom **att klicka på två punkter i en plan**. Klicka: ange första punkten och sedan den andra, steget till nästa kopia (i ett rutnät till nästa kolumn). Skriv ett avstånd i stället för det andra klicket, exempelvis 100 mm, så går det så långt i pekarens riktning. I ett rutnät med fler än en rad ger en tredje punkt steget till nästa rad, från första punkten. Medan du flyttar pekaren ritas markeringen på varje plats som kopiorna kommer att inta.

**Mellan två punkter** (en rads tredje val, **Start- och slutpunkt (den sista på slutet)**, som Revits *Last*): klicka på baspunkten på markeringen och sedan där den sista kopian ska ligga (eller skriv avståndet längs pekarens riktning). Med **Kopior (med den första)** fördelar kopiorna sträckan mellan sig med den sista på slutpunkten; med ett **Avstånd** över 0 skapas så många kopior som ryms från starten med det avståndet. Efteråt visar mönstrets egenskaper slutpunkten från starten (**Slut x**, **Slut y**) och avståndet för ändring, samt ett grepp vid slutpunkten i planen: dra i det så fördelas kopiorna om över den nya sträckan (eller, vid fast avstånd, läggs kopior till eller tas bort i slutet), med bibehållna ID:n.

![En rad pelare mellan två punkter: den sista på slutet, avsnittet Mönster visar slutet från starten](shots/array-between.webp)

![Ett rutnät av pelare, en kopia markerad](shots/array-grid.webp)

För en bana frågar dialogrutan efter följande:

- **Kopior (med den första)** och **Avstånd**. Enbart antal fördelar kopiorna jämnt från banans start till dess slut. Enbart avstånd placerar så många som får plats. Båda tillsammans ger det antalet kopior med det avståndet.
- **Startavstånd** och **Slutavstånd** lämnar så mycket fritt i banans ändar.
- **Förskjutning från banan**: ett positivt värde går åt vänster sett i banans riktning.
- **Orientering**: **Längs banan** vrider varje kopia med banans riktning, relativt den första platsen; **Fast** håller varje kopia som originalet står. **Vänd om** vänder riktningen.

Klicka sedan på banan i en plan. Den kan vara en linje, en polylinje, en båge, en cirkel eller en spline du ritat, axeln för en vägg eller en balk, eller linjen för en väg, en gångväg, ett dike eller en stödmur från Anläggning, eller en terränglinje. En spökbild visar banan och var varje kopia kommer att stå medan du flyttar pekaren. Klicka därefter på den punkt i markeringen som ska ligga på banan, eller tryck på <kbd>Enter</kbd> för att lämna markeringen där den är: kopiorna behåller då dess förskjutning från banans start.

![Pelare längs en båge, en markerad med sitt Mönster-avsnitt](shots/array-path.webp)

Ett mönster förblir ett ordnat arrangemang och markeras som en enhet, precis som en grupp: ett klick på vilken kopia som helst markerar hela mönstret (alla kopior tänds) och dess egenskaper visar avsnittet **Mönster** (på fliken **Modell (3D)**, under **Avancerat**): dess typ, antalet kopior och dess regel (steget, ett rutnäts kolumner, rader, nivåer och deras steg, vinkeln och centrum, eller avståndet, start, slut, förskjutning, orientering och banans namn). Ändra antalet så läggs kopior till eller tas bort (i ett rutnät lägger en kolumn till en i varje rad, och varje kopia behåller sin plats); ändra avståndet eller förskjutningen så flyttas kopiorna. Kopiorna behåller sina ID:n, så det som hänvisar till dem fortsätter att fungera. Redigera banan på valfritt sätt (flytta en punkt, lägg till en punkt, ändra en båge, förläng en vägg, ändra en vägs linjeföring, eller flytta, vrid eller spegla hela banan), så följer kopiorna med i samma ångra-steg. Ta bort banan så stannar kopiorna där de är: mönstret behåller den linje banan hade och dess avsnitt **Mönster** säger att banan togs bort (**Byt banan** ger det en annan). En kopia som du flyttat för hand behåller sin förskjutning från sin plats när regeln ändras, och en kopia som du tagit bort förblir en lucka. Markerat som en enhet flyttas, vrids, speglas eller tas hela mönstret bort på en gång (även med ritverktygens **Flytta**, **Rotera** och **Spegla**): när det flyttas, vrids eller speglas följer regeln med (dess steg, dess centrum, dess punkter), så att en ändring av antalet efteråt lägger de nya kopiorna i linje med resten. Markera banan tillsammans med det så flyttas de två ihop; flyttas det bort från banan det följer behåller mönstret sitt avstånd till den. Kopierat som en helhet (**Kopiera**, **Kopiera till våningar**) blir kopiorna ett eget mönster, längs kopian av banan om du kopierade banan också, annars längs samma bana. Ändra originalet (det första objektet: dess typ, tjocklek, höjd eller andra mått, dess egenskaper) så tar varje kopia som fortfarande hade det originalet hade över ändringen, i samma ångra-steg. En kopia som du ändrat själv behåller det du gav den och tar över resten. Varje kopias plats förblir dess egen: att förlänga eller flytta originalet förlänger eller flyttar inte kopiorna. Detta fungerar medlem för medlem för ett mönster av grupper, eller för flera element som lagts i mönster tillsammans: en ändring på en vägg i originalgruppen når samma vägg i varje kopia. (För att få varje kopia att ändras när vilken som helst av dem ändras, i hela projektet, gör originalet till en komponent i stället, **Grupp → Skapa komponent**.) **Spräng** avslutar arrangemanget: kopiorna blir kvar som vanliga element. Ett mönster längs en bana har två grepp i planen på sin första kopia, dess start och dess slut: dra endera längs banan så följer start- eller slutavståndet med (kopiorna behåller sina ID:n), och **Byt banan** i dess egenskaper tar en annan linje, polylinje, båge eller spline du klickar på, varpå kopiorna går längs den.

### Ett mönsters redigeringsläge

Dubbelklicka på vilken kopia som helst (eller **Redigera mönstret** i dess egenskaper) för att öppna mönstret, precis som du öppnar en grupp: resten av modellen bleks, fältet över vyn säger *Redigerar mönster · Mönster 3 › objekt 5*, och ett klick markerar ett objekt i taget (ett gruppobjekt som en helhet). Det första objektet är **Källa**, markerat så i sina egenskaper:

- **Redigera källan** så följer varje kopia efter, även till plats och form: förläng källväggen, flytta den, omforma en ritad linje, så ändras varje kopia på samma sätt där den står (runt ett centrum, vriden med det), i ett enda ångra-steg. Dess typ, mått och egenskaper når kopiorna som alltid.
- **Redigera en kopia** så blir ändringen den kopians egen, en åsidosättning: statusraden säger *Objekt 5 skiljer sig nu från mönstret*, och kopians avsnitt **Mönster** listar vad som skiljer sig (ett mått, **Läge och form**). Kopian behåller det när källan eller regeln ändras. En liten knapp bredvid varje rad återställer den, och **Återställ till mönstret** återställer alla: kopian går tillbaka till vad mönstret ger den.

Tryck på <kbd>Esc</kbd>, **Klar**, eller dubbelklicka utanför mönstret för att lämna läget. Utanför redigeringsläget behåller källan sin egen plats om den flyttas eller förlängs ensam, som vilken kopia som helst.

![Ett mönster av pelare öppnat för redigering: fältet namnger objektet, en kopia listar vad som skiljer sig från mönstret](shots/array-edit.webp)

### Mönster av ritobjekt

Mönster fungerar även på ritobjekt: ritade linjer, polylinjer, rektanglar, cirklar, bågar och skrafferingar, texter och symboler, i en plan, en sektion, en fasad eller en ritningsvy. Markera dem och välj **Ändra → Mönster**, eller **Rita → Ändra → Mönster**, eller skriv `ARRAY`. De fyra sätten är desamma, i vyns egna koordinater: ett klickat steg klickas i vyn, ett centrum är en punkt i den, och banan kan vara en linje, en polylinje eller en båge som ritats i den. Kopiorna förblir ett arrangemang precis som elementkopior, med samma avsnitt **Mönster** i sina egenskaper, och hela mönstret är ett ångra-steg.

I en plan läggs element och ritobjekt som markerats tillsammans i mönster ihop, eftersom de delar modellens x och y. I en sektion, en fasad eller en ritningsvy läggs enbart ritobjekten i mönster (element läggs i mönster i en plan eller i 3D), och i 3D-vyn enbart elementen. Måttsättningar och taggar utelämnas, eftersom de mäter eller namnger sina egna element. Lapin talar om vad den utelämnade.

![Rektanglar ritade i en plan, lagda i mönster i en rad, en kopia markerad](shots/array-draft.webp)

## Borra ner i sammanställningar

Vissa element är delar av en helhet: pelare, takstolar och åsar i en stålhall, delarna i en sammanställning (en Studio-låda, en sammanställning inläst från en IFC-fil) och medlemmarna i en grupp. **Vy → Borra ner i sammanställningar**, av från början, markerar dem på det sätt helheten är uppbyggd. Första klicket på en del markerar helheten överst: gruppen eller hallen. Medan den är markerad väljer ett klick inuti den delen en nivå ner på vägen mot det du klickade på, och varje ytterligare klick går en nivå djupare, ner till själva elementet. Ett klick på en annan del av samma helhet markerar den delen på samma nivå. <kbd>Esc</kbd> stegar en nivå uppåt, och släpper markeringen överst; ett klick på tom yta släpper den också. <kbd>Ctrl</kbd>+klick (<kbd>Cmd</kbd>+klick på Mac) markerar själva elementet direkt, och <kbd>Shift</kbd> lägger till helheten överst i markeringen. En länkstig över vyn namnger nivåerna, från våningen till markeringen: klicka på en för att markera den. Medan en del inne i en helhet är markerad ritas resten av modellen svagt blekt. Det fungerar likadant i 3D, planer, sektioner och fasader. En markeringsruta eller ett lasso tar helheterna överst. Ett dubbelklick öppnar fortfarande en grupp för redigering; inuti den börjar nedborrningen under gruppen. Valet sparas på denna dator och finns också i **Vy → Vyinställningar**.

![Nedborrad i en stålhall: takstolen markerad, länkstigen över 3D-vyn](shots/drill-select.webp)

## Importerade filer

Varje IFC-, Fragments- eller nätfil du importerar kommer in som en enda grupp namngiven efter filen. Bocka ur **Som en grupp** vid IFC-importen för att ta in elementen löst. En länkad fil grupperas inte: den är redan en enda länk, skrivskyddad (se [Import och export](import-export.md)). Element som lästs in från en fil som referenser (från en IFC-fil eller ett nät) flyttas, vrids, speglas och kopieras med sin grupp som vilket element som helst; deras form förblir filens.

## Markera ett område i 3D

**Vy → Markera område** (<kbd>SR</kbd>) gör om vänsterdragning i 3D-vyn till en markering, som i planer. Dras den åt höger tar ett fönster det som ligger helt inuti. Dras den åt vänster tar en korsande ruta det som den vidrör. Tryck på <kbd>Space</kbd> medan du drar för att rita ett lasso, och <kbd>Shift</kbd> för att lägga till i markeringen. Medan läget är på vrider höger musknapp vyn och mittenknappen panorerar den. Krysset **×** på dess bricka, eller <kbd>SR</kbd> igen, stänger av det. Det tar även med ritade linjer som visas i 3D och rutnätets axlar, varje axel för sig, så att **Flytta** och **Kopiera** tar dem med i 3D.

I Lapins egen navigeringsstil ritar <kbd>Alt</kbd> + vänsterdragning samma område utan att något läge behöver slås på; i de Revit-liknande, AutoCAD-liknande, ArchiCAD-liknande, SketchUp-liknande, Blender-liknande och Rhino-liknande stilarna gör en vanlig vänsterdragning det (se *Musnavigeringsstilar* i Gränssnittet och kortkommandon).

![En korsande markering dragen över huset i 3D](shots/select-region-3d.webp)

## Dölja tillfälligt

**Vy → Dölj** (<kbd>HH</kbd>) döljer markeringen i 3D-vyn. **Isolera** (<kbd>HI</kbd>) döljer allt annat; det du ritar medan läget är på visas och tas med i isoleringen. **Visa alla** (<kbd>HR</kbd>), eller **×** på brickan, tar fram allt igen. Ingenting sparas eller tas bort: det är ett sätt att komma åt det som ligger inuti en importerad modell medan du rensar upp den. Högerklicka i 3D-vyn för samma val (**Dölj**, **Isolera** och **Visa alla** medan något är dolt): det som ligger under markören markeras först om det inte redan är markerat.
