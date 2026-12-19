---
title: Förteckningar och diagram
order: 95
summary: Lista dörrar, fönster, överliggare, rum och allt som en modul räknar; lägg till egna rader och kolumner, skriv över modellens värden och skapa diagram av tabellen.
---

## Hämta mängder

Allt Lapin modellerar mäts utifrån sin geometri: en väggs längd, höjd, brutto- och nettoarea på sidorna samt volym, varje skikts area och volym, ett bjälklags areor och volym, ett rums area och omkrets, en dörrs antal. Det finns tre sätt att få fram siffrorna:

- **Ett element.** Markera det: avsnittet **Mängder** i egenskapspanelen listar det som mäts för elementet, och därefter vart och ett av dess skikt eller delar.
- **Hela modellen.** **Konstruktion → Mängdavtagning** skapar (eller öppnar) mängdavtagningen: varje element som modellen mäter, summerat rad för rad, med antal, längd, brutto- och nettoarea, brutto- och nettovolym samt vikt. Dess verktygsfält väljer vad som summeras tillsammans: **Per sort och typ** (standard: väggarna av varje väggtyp, bjälklagen av varje bjälklagstyp…), **Per material** (varje skikt under sitt eget material: teglet, putsen och väggarnas isolering var för sig, överliggarnas betong), per våningsplan, eller en blandning av dem. **Alla element** väljer vilka sorter som ska listas (till exempel bara väggar och bjälklag). Mängdavtagningen följer modellen som vilken förteckning som helst och tar emot egna rader och kolumner (en avsättning, ett á-pris).
- **Vilken annan lista som helst.** **Konstruktion → Förteckningar…** skapar valfri förteckning som den här utgåvan erbjuder: rum, rumsytskikt, snickerier, typuppbyggnader, virke, armering, formsättning, stål… Samma lista finns under **+** bredvid **Förteckningar** i projektutforskaren, tillsammans med förteckningarna från de tillägg du har installerat (till exempel ett tilläggs trädgårdsförteckning).

![Mängdavtagningen grupperad per sort och material](shots/quantity-takeoff.webp)

**En förtecknings disciplin.** Precis som en vy eller ett ritningsblad har en förteckning en **Disciplin** i sina egenskaper, och projektutforskaren listar den under den disciplinens uppsättning (en El-uppsättning med förteckningar bland sina sorter listar el-förteckningarna). En förteckning som skapas med **+** inne i en disciplins uppsättning får den uppsättningens disciplin; en som skapas någon annanstans tillhör Arkitektur tills du ändrar den.

Per material får ett material som mäts efter **area** (se [Material](materials.md)) en rad för varje tjocklek det läggs i, med kolumnen **Tjocklek (mm)**: *Mineralull 150 mm: 84,20 m²*, *Mineralull 200 mm: 31,00 m²*. Ett som mäts efter volym får bara sina m³, efter massa sina kg, efter antal sina **Stycken**. Kolumnen **Anmärkning** anger när ett skikt inte har någon av materialets katalogtjocklekar. Kalkylen gör på samma sätt: en artikel på ett material mäts så som materialet anger, en rad per tjocklek. Ett material utan regel mäts som tidigare.

**Konstruktion → Exportera XLSX** sparar genast mängdavtagningen som en arbetsbok (laddas ner i en webbläsare).

## Mängder för importerade element

Ett element som importerats som referens (från IFC, Fragments eller BIM Open Schema) behåller den kropp som dess fil gav det, inte Lapins axel och skikt, så det mäts inte på samma sätt som en egen vägg eller ett eget bjälklag. Det hämtar i stället sin egen fils mängder: de mängduppsättningar som filen gav det (*Qto_WallBaseQuantities*, *Qto_DoorBaseQuantities*…), omvandlade från filens enheter till meter, kvadratmeter och kubikmeter. Det som filen inte anger mäts på dess kropp: dess volym när kroppen är sluten, samt antalet. Inget annat hittas på: en referens vars fil saknar längder eller areor har inga i mängdavtagningen. Dess typ är den som dess fil ger den, så mängdavtagningen listar den under den typens namn och en kalkylartikel som sätts på den typen prissätter den (se [Kalkyl](cost.md)). Ett projekt som importerades innan detta kom in saknar sin fils mängder: importera filen igen för att få dem.

## Mängder på ett ritningsblad

En förteckning läggs på ett ritningsblad precis som en vy, och ritas där med alla sina rader och värden, sina summor och sina diagram:

- **Placera på ritningsblad…** i förteckningens verktygsfält: **Nytt ritningsblad** skapar ett A3-blad med tabellen på och öppnar det, eller välj ett ritningsblad du redan har.
- Eller dra förteckningen från projektutforskaren till ett öppet ritningsblad: den hamnar där du släpper den. Planer, sektioner och fasader dras på samma sätt.
- Eller **Placera vy…** i själva ritningsbladets verktygsfält.

På ritningsbladet drar du i tabellen för att flytta den; en tabell som är längre än ramen fortsätter över flera sidor (ritningsbladet anger det, och **placera den på ett nytt ritningsblad** fortsätter den). Tabellen följer modellen: lägg till en vägg så ändras siffrorna på ritningsbladet. Den skrivs ut med **Skriv ut** och hamnar i ritningsbladets PDF och DXF exakt så som den är ritad.

![Mängdavtagningen placerad på ett nytt ritningsblad](shots/takeoff-sheet.webp)

## Skapa en förteckning

En förteckning är en tabell som modellen fyller i: dörrar och fönster, överliggare, rum, armering, virke, formsättning med mera. Klicka på **+** bredvid **Förteckningar** i projektutforskaren och välj vad den ska lista, eller använd en moduls verktyg (Trä → Virkesförteckning, Tomt → Formförteckning…). Dubbelklicka på den i utforskaren för att öppna den i en flik. En förteckning följer modellen: flytta en vägg eller lägg till ett fönster så ändras tabellen med den.

Förteckningar för **Snickeri**, **dörr**, **fönster** och **överliggare** visar ett kort för varje typ, med dess ritning (som standard sedd inifrån) och dess värden rad för rad. Övriga förteckningar är en vanlig tabell, en rad per post och en summarad längst ner.

En dörr eller ett fönster som spegelvänts till den andra hängningen av sin typ (**Hängning**, eller en spegelpil; spegelvänd åt båda hållen är den bara vänd runt) är spegelbilden av sin typ och får ett eget kort: dess littera slutar på **-M** (D-M), dess namn på ”(spegelvänd)” och dess rad **Öppning**, ritning och antal avser den andra hängningen. Spegla tillbaka den så återgår den till sin typs kort. En dörrs rad **Öppning** namnger dess slagning så som planen visar den: sett från handtaget mot gångjärnen är ett dörrblad som öppnas åt vänster *vänsterhängd*, ett som öppnas åt höger *högerhängd*; ett par dörrblad är *pardörr*. Ett fönsters vänster och höger ses inifrån, den sida dit bågarna öppnas: *Sidohängt höger (gångjärn till vänster)* i konfiguratorn, vars rutnät ses utifrån. IFC skriver samma fönster som vänsterhängt. Ritningarna visar varje dörr så som den står i modellen, sedd inifrån, från den sida den öppnas mot. En anmärkning under korten anger detta.

![En snickeriförteckning med sina rader för brandklass och tillverkare](shots/joinery-schedule.webp)

## Brandklasser, tillverkare och andra parametrar

En dörrs eller ett fönsters parametrar förs över till snickeriförteckningen av sig själva:

- **Brandklass.** Raden **Brandklass** läser en parameter som heter Fire rating, Fire Rated, FireRating eller Fire resistance. Lägg den på typen så får varje dörr av typen den. I **Arkitektur → Dörrar & fönster** lägger **Parametrar · i förteckningar** → **+ Brandklass** till typens FireRating i Pset_DoorCommon (Pset_WindowCommon för ett fönster), där IFC sparar den. En parameter du själv lägger till på en enskild dörr, i dess egenskaper, visas också.
- **Vilken annan parameter som helst.** **+ Tillverkare**, **+ Produktkod**, **+ Webbplats**, eller en egen parameter, blir en egen rad i varje snickeriförteckning. En dörrs eget värde visas bredvid typens när dörrarna av en typ skiljer sig åt.
- **Inskriven i förteckningen.** Ett värde som skrivs in i en parameters rad (i kursiv) förs in på typen, och varje dörr av typen följer med. Töm det för att ta bort parametern från typen.

![Typens parametrar i dörr- och fönsterkonfiguratorn](shots/joinery-params.webp)

**Oanvända typer.** En typ som ingen dörr eller inget fönster i modellen använder utelämnas ur förteckningen. **Oanvända typer** i förteckningens verktygsfält visar dem igen, tillsammans med hur många de är.

**Lång text radbryts.** Ett namn, en öppning eller en anmärkning som är bredare än sin kolumn, till exempel *Dörr 900×2100 (spegelvänd)*, fortsätter på nästa rad inne i sin cell: raden växer för att rymma texten, texten stannar högst upp i cellen och varje cell i den raden blir lika hög som raden. Det blir likadant på skärmen, på ett ritningsblad, i PDF:en och i DXF:en, och i alla förteckningar och tabeller, inte bara snickeri. **Radbryt text** i förteckningens verktygsfält är på som standard; stäng av det så skrivs en lång text på en rad, mindre, som tidigare.

## Egna rader och kolumner

Varje förteckning kan fyllas i för hand, precis som ett kalkylblad:

- **Rad** lägger till en egen rad. I en snickeriförteckning har den en etikett och du skriver in dess värde för varje typ (Leverantör, Leveransdatum…). I alla andra förteckningar är det en hel rad som skrivs in cell för cell (en terrass som inte modellerats, en avsättning); den lägger sig ovanför summaraden.
- **Kolumn** lägger till en egen kolumn. I en snickeriförteckning är den ett kort utan någon typ bakom, där varje värde skrivs in för hand (en garageport som beställs separat). I alla andra förteckningar är det en kolumn efter modellens egna (Golvbeläggning, Anteckningar…).
- **Varje cell** i tabellen under ritningen kan skrivas över. Ett värde som skrivits över modellens markeras; **↺** ger tillbaka modellens värde. Det du skriver följer med sin rad: ett rums anteckningar följer med rummet när listan sorteras eller rummet döps om. I en förteckning för **Rum** går ett nummer, namn, en funktion, avdelning, golvbeläggning eller höjd som skrivs in i ett rums rad in i själva rummet, som om det skrivits i dess egenskaper; planens rumsstämpel och alla andra förteckningar följer efter.
- **×** bredvid en egen rad eller kolumn tar bort den tillsammans med det som skrivits i den.
- Pilarna i en tabells rubrik **sorterar** dess rader efter den kolumnen: en gång för stigande, en gång till för fallande, en tredje gång för modellens ordning. Summaraden stannar alltid sist.

Allt skrivs ut: på ett ritningsblad, i PDF och DXF, samt i CSV- och XLSX-exporter.

## Radnamn och deras språk

En förteckning för dörrar, fönster eller överliggare skriver sina egna ord: radernas namn (*Name*, *Size W × H (mm)*, *Opening*, *Sill height (mm)*, *Fire rating*, *Lintel*…), de värden den skapar (*tilt & turn right*, *swing left*, *Precast*, *floor spring 100 kg*…), anmärkningarna under korten samt rubrikerna i dess CSV och XLSX. De skrivs på projektets ritningsspråk, aldrig gränssnittets, eftersom en förteckning ska skrivas ut:

- **Hantera → Ritningsstandarder → Projekt → Projektspråk (ritningar)** väljer det: engelska som standard, så att ett projekt du skapat tidigare skrivs ut som det gjort; *Română* skriver *Marcaj*, *Denumire*, *Dimensiuni L × H (mm)*, *Deschidere*, *Înălțime parapet (mm)*, *oscilobatantă dreapta*. Siffrorna och enheterna behålls som de är. Samma inställning skriver de övriga ord som ritningar skapar av sig själva (en dräneringsrännas nivå, en lågpunkt).
- **Byt namn på en rad** för en förteckning: öppna dess **Inställningar** (förteckningens verktygsfält) och skriv namnet i radens ruta under **Rader**; eller skriv över radens namn i **Tabellredigeraren** under förteckningen. Den tomma rutan visar standardnamnet i grått; ditt namn går före språket, på ritningen, på ritningsbladet, i PDF:en och i CSV:n. Töm rutan, eller klicka på **↺** bredvid namnet i tabellredigeraren, för att få tillbaka standardnamnet. En vånings rad (en per våning, namngiven efter våningen) och en parameters rad (*Tillverkare*) byts namn på i tabellredigeraren på samma sätt, och likaså **Littera** över korten (den första cellen i tabellredigerarens rubrik). En egen rad byts namn på på samma sätt, men behåller alltid ett namn.
- En förtecknings **titel** är dess namn: byt namn på den i projektutforskaren. En ny förteckning får sitt namn på ritningsspråket (*Tabel uși*); en som skapats tidigare behåller sitt namn.

![En snickeriförteckning på rumänska, med bröstningsraden omdöpt i inställningarna](shots/schedule-row-names.webp)

**Fältnamn är inte rubriker.** **Hantera → Projektinställningar… → Fältnamn…** ger en egenskap ett namn som ditt kontor använder överallt (*Phase* för `Pset_Firma.Etapa`), för formler, etiketter, filter och fältförteckningar (se [Kontorets egna fältnamn](#field-names-of-your-office)). Det ändrar inte vad en dörr- eller fönsterförteckning skriver på sina rader: byt namn på dem så som beskrivs ovan.

## Diagram

**Diagram** i förteckningens verktygsfält öppnar diagrammen bredvid tabellen. **Nytt diagram** skapar ett utifrån tabellen:

- **Staplar**, **Liggande staplar**, **Cirkel** eller **Linje**.
- **Kategorier från**: den kolumn som namnger varje stapel eller tårtbit (Funktion, Namn, Littera, Våning…).
- **Hur**: **Summa**, **Medel**, **Minst** eller **Störst** av en kolumn (Area, Totalt, Volym…), eller **Antal rader**.
- **Högst**: behåller bara de största kategorierna och summerar resten som Övrigt.
- **Titel**: en egen titel, eller den som skapas automatiskt (Summa av Area per Funktion).

Motorn ritar varje diagram efter tabellerna, så det visas i förteckningen, på ett ritningsblad som placerar förteckningen, och i PDF:en, exakt likadant. Det följer modellen och det du skrivit in: ändra ett rums area eller lägg till en egen rad så ändras diagrammet med den. **✎** ändrar ett diagram, **×** tar bort det.

![En rumsförteckning med en egen rad och ett cirkeldiagram över areorna per funktion](shots/schedule-chart.webp)

## Typuppbyggnader

Förteckningen **Typuppbyggnader** (**+** → **Typuppbyggnader**) listar varje vägg- och bjälklagstyp: dess littera, dess totala tjocklek, hur många element som använder den, och därefter dess skikt i ordning med sina material och tjocklekar.

**Uppbyggnadsritningar**, i dess verktygsfält, ritar varje typ efter tabellen, genomskuren genom sina skikt i förteckningens skala (1:50 om du inte väljer en annan): en vägg så som en plan skär den, ett bjälklag så som en sektion gör, med skikt 1 överst. Varje skikt fylls och skrafferas så som dess material ritas i sektioner, kärnans sidor ritas grövre, den totala tjockleken måttsätts och varje skikt namnges bredvid så som tabellen namnger det. Ritningarna skrivs ut tillsammans med tabellen, på ett ritningsblad och i PDF:en. En ny förteckning för typuppbyggnader ritar dem; avmarkera **Uppbyggnadsritningar** för att behålla bara tabellen.

Ritningarna **På varje kort** (vy inifrån, vy utifrån, plan, sektion), i en förtecknings **Inställningar**, hör till snickeriförteckningarnas kort; en vanlig tabell har inga kort, så de erbjuds inte där.

![Förteckningen för typuppbyggnader med varje typs uppbyggnad](shots/type-assemblies.webp)

När bara resultatet behövs klickar du på **Tabellredigerare** ovanför redigeringstabellen under förteckningen: den fälls ihop till en list längst ner i vyn och förteckningen tar upp hela vyn. Klicka på listen för att öppna den igen. Lapin kommer ihåg valet på den här datorn. Pilen i slutet av snabbverktygen döljer dem över ritningsblad och förteckningar också (se [Gränssnittet och kortkommandon](interface.md)).

![Bara förteckningen: tabellredigeraren ihopfälld till sin list, snabbverktygen dolda](shots/schedule-result-only.webp)

## Vägglister

Förteckningen **Vägglister** (**Arkitektur → Vägglistförteckning**, eller **Konstruktion → Förteckningar…** → **Vägglister**) summerar projektets vägglister och väggspår per profil, sort och material: hur många de är, deras delar (en list som skärs av öppningar blir flera), deras längd längs ytorna och deras volym; för ett väggspår den volym det tar ur väggen. En summa för listerna och en för spåren avslutar tabellen. Dess verktygsfält summerar dem **per profil**, **per våning** eller **per väggtyp** först. Återgångar räknas in i volymen, inte i längden.

## Förteckningar över valfritt fält

En **Fältförteckning** listar valfritt fält hos elementen: modellens egna (namn, typ, våning, längd, area…), de mängder och egenskaper en fil för med sig (en `Pset_`-egenskap från en importerad IFC-, Fragments- eller BOS-fil) samt dina egna parametrar. Klicka på **+** bredvid **Förteckningar** i projektutforskaren och välj **Fältförteckning** (eller **Konstruktion → Förteckningar…**); dess redigerare öppnas. **Konfigurera…** i förteckningens verktygsfält öppnar den igen.

- **Rader.** En rad för varje element, eller för varje del av elementen: planteringarnas växter, virkesdelarna i takstolar, regelväggar och träbjälklag, KL-träskivorna (med modulen Trä), stålstängerna samt förbandens plåtar, skruvar, ankare och svetsar (Stål), armeringsjärnen som ritats i vyer eller lagts ut av typerna (Armering). En del har egna fält (en växts art, en stångs tvärsnitt, hållfasthetsklass och längd) och läser alla övriga fält från sitt element (dess namn, dess våning).
- **Vilka element.** Avgränsa efter sort, typ, våning, material, grupp eller fas (skriv ett värde eller välj ett från projektet), och sedan **Lägg till en regel**, i den redigerare som Snabbmarkering och vyfiltren använder (se [Snabbmarkering](interface.md#quick-select)): ett fält (ett av projektets, eller ett elements typ, våning, material och de övriga), en operator (är, innehåller, börjar med, är större än, är mellan, är ett av, har ett värde…) och ett värde; alla regler eller någon av dem, samt **Lägg till en grupp** för egna regler inuti. Fältväljaren är sökbar och visar, för varje fält, hur många element som har det samt några av dess värden, grupperade så som modellen har dem: Lapins egna, typens, mängder, parametrar, varje egenskapsuppsättning från filerna samt dina fältnamn.
- **Gruppera efter.** Ett eller flera fält i ordning: en rad för varje unikt värde (varje våning, varje etapp). Utan något blir det en rad per element. Avmarkera **Visa grupperingsfälten som de första kolumnerna** för att visa bara kolumnerna, där en grupps värde i en kolumn summeras som *första*.
- **Kolumner.** Ett fält eller en formel (**=**, till exempel `NetSideArea * 1.1`), med egen rubrik, en aggregering (summa, medel, minsta, största, antal, antal olika, första, lista av värden, antal poster; standard är summa för tal och listan för texter), en enhet (m, cm, mm, m², m³, l, kg, t… omvandlad åt dig) och antalet decimaler, eller ett **Format** i deras ställe (`0.##`: högst två decimaler; `0.00`: alltid två). Listan efter **Format** skriver en kolumns värden som nivåer, så som ritningarna skriver dem (enligt projektets inställning, relativt ±0,00, höjder över havet eller båda; se [Nivåer och planer](levels.md)); en nivåkolumn listar sina värden och summeras aldrig. Flytta kolumner upp och ner, ta bort dem.
- **Sortera efter.** De fält som raderna ordnas efter, vart och ett stigande eller fallande; rader som är lika på dem behåller modellens ordning. Utan något sorteras raderna efter sina celler, från vänster till höger.
- **Delsummor efter.** En summarad för varje värde på dessa fält efter raderna (varje dimension och kvalitet av virke, till exempel).
- **Summarad** och **Antalskolumn** kan stängas av; **Summarad även under en enda rad** behåller den när det bara finns en rad.

**Tillämpa** ändrar förteckningen i ett steg (ett ångringssteg). Förteckningen följer modellen som alla andra: diagram, placering på ritningsblad, CSV och XLSX fungerar alla.

![En fältförteckning: väggarna grupperade efter etappen i sin egen egenskap, med längder och en volym](shots/field-schedule.webp)

![Fältförteckningens redigerare](shots/field-schedule-editor.webp)

För att summera en importerad IFC efter en av sina egenskaper skapar du en fältförteckning, lägger till villkoret **Pset_Firma.Etapa** *finns*, grupperar efter det fältet och lägger till kolumnen **Length** (eller **NetSideArea**) som summa. Siffror är i meter, kvadratmeter, kubikmeter och kilogram; en kolumn **Enhet** omvandlar dem för visning.

En placerad Studio-dels publicerade parametrar är också fält, namngivna efter delens nycklar (**L**, ett härlett **N**), uträknade vid varje fråga; de som dess upphovsman märkt som ett mått är också mängder (`Lapin_PartQuantities.L`). Se [Delar](studio-parts.md#a-parts-values-in-schedules-filters-and-the-estimate).

**Mängdavtagningen** kan också gruppera efter valfritt fält: i dess verktygsfält avslutas grupperingslistan med **Annat fält…**.

**Mallar.** **Mall…** i en fältförtecknings verktygsfält sparar dess inställningar (filter, gruppering, kolumner) som en `.lapinschedule`-fil, eller sparar dem i den här datorns bibliotek. **Från mall…** i **+**-listan (eller i **Konstruktion → Förteckningar…**) skapar en förteckning från en som sparats på den här datorn, från en fil eller från kontorets mappar (se [Gränssnittet och kortkommandon](interface.md)). En mall namnger typer, våningsplan, material, grupper och faser, inte id:n, så den fungerar i ett annat projekt. När projektet redan har en fältförteckning med mallens namn som är inställd på ett annat sätt frågar **Förhandsgranskning av import**, precis som för varje biblioteksfil: behåll båda (den nya ”Namn (2)”), ersätt den (dess filter, kolumner och diagram uppdateras på plats) eller hoppa över; en som är inställd likadant öppnas helt enkelt.

**Medföljande mallar.** De förteckningar i modulerna som listar en rad per element eller per del är fältförteckningar skapade från mallar som följer med Lapin: solavskärmning, rulljalusier (**Arkitektur → Rulljalusiförteckning**), portar, balkonger, golvlister, hissar, möbler, MEP-utrustning, ställningar, planteringar, takvirke, virke och KL-träskivor. **Fönsterbänkar** listar fönstrens invändiga och utvändiga fönsterbänkar, en rad per sort med antal och fönster, för fönsterbänkarnas leverantör (**Arkitektur → Fönsterbänksförteckning**; se [Dörrar och fönster](doors-windows.md#frame-position-and-sills)). Deras knappar i menyfliksområdet (**Solavskärmningsförteckning**, **Portförteckning**, **Virkesförteckning**…) och **+**-listan skapar fältförteckningen, med samma kolumner, ordning och summor som tidigare; **Konfigurera…** ändrar den sedan som vilken annan som helst, och **Mall…** sparar din version som din egen mall. **Från mall…** listar dem under **Levereras med Lapin**. Förteckningar skapade av en tidigare version fortsätter att öppnas som förut. Tre ytterligare mallar erbjuds bredvid förteckningar som förblir som de är: **Stålstänger** (den fasta listan lägger till en summa under varje hall), **Ståldelar** (dess summarad räknar även svetsarna) och **Järn efter littera** (bockningslistans rader, med en summarad per diameter; den fasta förteckningen behåller sina anteckningar och sin etappkolumn). Snickerikorten, bockningslistan, formsättningen och kalkylblanketterna förblir som de är.

![Solavskärmningsförteckningen, en fältförteckning skapad från sin medföljande mall](shots/shipped-sunshade-schedule.webp)

![Från mall…: mallarna som levereras med Lapin, och därefter de på den här datorn](shots/shipped-templates.webp)

## Kontorets egna fältnamn

Kontor namnger samma sak på olika sätt: *Phase* kan heta `Pset_Firma.Etapa` i en fil och `ArchiCADProperties.Faza` i en annan. **Hantera → Projektinställningar… → Fältnamn…** (eller **Fältnamn…** i en fältförtecknings verktygsfält) rymmer kontorets namn: vart och ett har ett namn, sina källor i ordning och en beskrivning. Ett namn läser den första källa som ett element har, så en förteckning, en etikett, en formel eller ett filter frågar efter **Phase** och får rätt egenskap oavsett vilken fil elementet kommer ifrån. Ett namn som också är en standardmängd (Length, NetSideArea…) fyller i den mängden för importerade element vars fil saknar den, så att mängdavtagningen och kalkylen ser den. Fältnamn är namn att fråga efter en egenskap med; de byter inte namn på raderna i en dörr- eller fönsterförteckning (se [Radnamn och deras språk](#row-names-and-their-language)).

![Tabellen för fältnamn](shots/field-names.webp)

**Tillämpa** ersätter tabellen i ett steg. **Importera…** och **Exportera…** läser och skriver en `.lapinaliases`-fil; **Behåll i den här datorns bibliotek** sparar uppsättningen för andra projekt, och dialogen läser och skriver även kontorets mappar.

## Ritningsförteckning

En **Ritningsförteckning** listar projektets ritningsblad: ritningslistan på ett försättsblad. Skapa den med **+** bredvid **Förteckningar** i projektutforskaren (**Ritningsförteckning**) eller **Konstruktion → Förteckningar…**, och placera den på ett ritningsblad som vilken förteckning som helst (**Placera på ritningsblad…**). Den räknas om utifrån ritningsbladen varje gång den ritas: lägg till ett ritningsblad, numrera om ritningsbladen eller byt titel på ett, så ändras förteckningen på försättsbladet, i dess PDF och i dess CSV med dem. Det ritningsblad som den ligger på listas också.

Som standard visar den **Number**, **Title**, **Scale**, **Revision** och **Issue date**, med ritningsbladen efter nummer (A-2 före A-10), under en rubrik för varje disciplin. Dess verktygsfält ställer in resten:

- **Per disciplin**: en fet rubrikrad över hela tabellen för varje disciplin, med sina ritningsblad under; rensa rutan för en enda lista. Ett ritningsblad utan disciplin hamnar under projektets första (Arkitektur), precis som i projektutforskaren.
- **Disciplinernas ordning**: skriv deras namn eller deras koder från **Ritningsnumrering**, åtskilda med kommatecken: `A, P, M, E, G`. De discipliner du inte nämner följer efter, i projektets ordning.
- **Kolumner**: bocka för de kolumner som ska visas (de skrivs ut under dessa engelska namn, precis som alla modulers tabeller gör), bland Number, Title, Discipline, Kind (typen av ritning från Ritningsnumrering), Scale (varje skala för vyerna på ritningsbladet, `1:50, 1:100`), Revision och Status (ritningshuvudets, som en leverans skriver), Issue date och Last issue (datumet och namnet på den senaste leveransen ritningsbladet gick ut i, från **Leverera…**), samt Paper. En kolumn som bockas för läggs sist.
- **Alla typer**: bocka av de typer av ritningar som förteckningen ska utelämna, till exempel tillverkningsritningar eller detaljer. Typerna kommer från Ritningsnumrering (ritningsbladets egen, annars dess första vys).

Skriv i tabellredigeraren för att ändra ett ritningsblad: det **Number**, den **Title** och den **Discipline** du skriver in går direkt in på själva ritningsbladet (ett ångringssteg; ett nummer som ett annat ritningsblad redan har nekas). Alla andra celler du skriver i stannar i förteckningen, ovanpå ritningsbladets värde. En sortering efter en kolumn behåller varje disciplins ritningsblad under sin rubrik. Text som är längre än sin kolumn radbryts och raden växer (**Radbryt text**), precis som i alla förteckningar. En **rittabell** radbryts också: dess text radbryts vid kolumnens bredd, och en rad växer för att rymma den när dess höjd är satt till **anpassa efter text** (standard för en ny tabell); en rad med fast höjd behåller sin höjd, så bocka för **anpassa efter text** för en tabell som ett skript skapat med fasta rader.

![Ritningsförteckningen på ett försättsblad, grupperad per disciplin](shots/sheet-index.webp)

## Exportera

**CSV** och **XLSX** i verktygsfältet exporterar förteckningen som ett kalkylblad (en XLSX har ett blad för varje tabell). I skrivbordsappen frågar Lapin var filen ska sparas och föreslår förteckningens namn; i en webbläsare laddas filen ner. Exporterade vägg- och bjälklagstyper sparas på samma sätt.
