---
title: Kalkyl
order: 98
summary: Kalkylen från modellen: dina prislistor importerade från CSV eller Excel, artiklar på typer och regler på material, mängder från mängdavtagningen gånger á-priser uppdelade i material, arbetskraft, utrustning och transport, omkostnader, vinst och moms, RON eller EUR; de rumänska blanketterna F3, F2 och C6 till C9 på ritningsblad, i Excel och PDF; IFC-kostnadskalkyler.
---

## Fliken Konstruktion

![Fliken Konstruktion](shots/ribbon-cost.webp)

Kostnadsgrupperna finns på fliken **Konstruktion**, efter arbetstidplanens grupper (fliken hette tidigare **Mängder**, sedan **Kostnad**). De behåller mängderna och lägger till kalkylen:

- **Mängdavtagning**, **Förteckningar…** och **Exportera XLSX**: modellens mängder (se [Förteckningar och diagram](schedules.md)).
- **Prislistor…**: dina priser, importerade från en CSV- eller Excel-fil (nedan).
- **Koppla artiklar…**: vilken artikel som prissätter varje typ och varje material (nedan).
- **Kalkyl…**: öppnar kalkylen under vyn (den skapas första gången).
- **Blankett på ritningsblad**, **Kalkyl XLSX** och **Kalkyl PDF**: kalkylen och dess blanketter på ett ritningsblad, i en arbetsbok eller i en PDF (nedan).
- **Kostnad över tid**: kalkylen utlagd på arbetstidplanen, S-kurvan och månadstabellen (nedan).

Kalkylen beräknas om från modellen varje gång den ändras. En vägg du ritar nu finns direkt med i kalkylen, med sina mängder. Bara priserna, artiklarna på typerna, reglerna och dina egna rader lagras.

## Prislistor

![Importera en prislista: varje kolumns betydelse gissad från sin rubrik](shots/price-import.webp)

Priserna är dina: Lapin levererar ingen katalog med priser eller normer. **Konstruktion → Prislistor… → Importera…** läser en CSV- eller XLSX-fil, till exempel en export från ditt kalkylprogram eller en leverantörs lista. Lapin visar filens första rader under sina rubriker. Ovanför varje kolumn står det Lapin gissat att den innehåller, utifrån rubriken, på engelska eller rumänska:

- **Kod** och **Beskrivning** (*Cod*, *Simbol*, *Denumire*), **Enhet** (*U.M.*: m³ eller mc, m² eller mp, m, st eller buc, kg, t, 100 m²).
- Á-priset uppdelat i **Material**, **Arbetskraft**, **Utrustning** och **Transport** (*Material*, *Manoperă*, *Utilaj*, *Transport*), eller ett enda **Á-pris (inte uppdelat)**, som då räknas som material.
- Valfritt: **Mantimmar per enhet** (*Normă de timp*) och **Yrke** (*Meserie*), för arbetskraftslistan (C6).
- Valfritt: artikelns resurser, rader som anger vilken artikel de hör till (**Artikel den hör till**), sin **Typ av resurs** (M, Man, U, T) och sin **Förbrukning per enhet**. En artikel som bara anges genom sina resurser prissätts efter dem, och resurslistorna (C7 till C9) listar dem en och en.

Ändra de kolumner som gissats fel, välj vilken rad rubrikerna står på och om priserna är i RON eller EUR, och klicka sedan på **Importera**. Listan läggs in i projektet. Med **Behåll även i den här datorns bibliotek** ikryssad stannar den också på den här datorn: under **På den här datorn** tar **Lägg till i projektet** in den i ditt nästa projekt.

Valfritt är även: **Källa (leverantör)**, en **Länk** till dess sida och datumet då **Pris kontrollerat den**, som sparas med varje rad.

**Mall** sparar en CSV-fil med kolumnerna och några rader av Lapins egna ungefärliga värden, märkta *vägledande*: fyll i den med dina priser och importera den. Under **Mallar** lägger **Lägg till i projektet** in en färdig lista i projektet: **Lapins vägledande priser** (de där ungefärliga värdena, för att prova kalkylen innan du har dina egna) och de listor utgåvans moduler för med sig, såsom **Bilka – Dedeman (vägledande, 24.11.2026)** för [takpaneler](roof-panels.md#what-it-costs), varje rad med sin källa och sitt datum. En mall läggs bara till när du ber om det, och är märkt *vägledande*: ersätt dess priser innan du skickar en kalkyl till någon.

## Artiklar på typer, regler på material

![Koppla artiklar: varje typ och material med sin artikel](shots/map-articles.webp)

En kalkylrad kommer från en **artikel**: en kod från din prislista. Det finns två sätt att ge element en artikel:

- **På en typ.** Varje element av typen prissätts efter den. Artikeln anger vad den mäter: hela elementet eller en del av det (en skiktad typs **kärna**, eller dess **ytskikt**), och med vilket mått (efter prisets enhet, eller netto- eller bruttovolym, netto- eller bruttoarea, längd, antal, vikt). Den kan också lägga till en faktor och spillet (%).
- **På ett material (en regel).** Varje skikt av det materialet, oavsett typ, prissätts efter den: en enda regel för kalkputsen prissätter putsen på alla dina väggar.

En Studio-del är också en typ. Dess parametrar märkta **Mät som** i delens Parametrar (Längd, Antal, Area, Volym) läses i första hand av en artikel med det måttet på hela delen: en staketdel med L = 20 m, prissatt per meter, ger 20 m (se [Delar](studio-parts.md#a-parts-values-in-schedules-filters-and-the-estimate)).

Typens artikel går före. Ett skikt som typens artiklar redan mäter prissätts inte igen av en regel. En artikel på hela elementet prissätter hela det, så reglerna står åt sidan. För en skiktad vägg ger du typen en artikel på dess **kärna** (murverket efter volym) och regler för dess ytskikt (putsen efter area). Väggen prissätts då skikt för skikt: murverket under **Väggar**, putsen under **Ytskikt och isolering**.

**Konstruktion → Koppla artiklar…** listar projektets typer som används av element, samt skiktens material. Varje rad börjar med den artikel den har, eller den du valde för en typ eller ett material med samma namn i ett tidigare projekt, eller den Lapin föreslår: en kod skriven i dess namn, eller den artikel som delar flest ord med den (*zidărie*, *BCA*, *tencuială*, *C25/30*). För en skiktad typ föreslås kärnan. Skriv eller välj en kod, välj delen och måttet, kryssa i de rader du vill ha och klicka på **Tillämpa**: ett steg att ångra. Dina val kommer ihåg på den här datorn för dina nästa projekt.

Form- och ställningstyperna för platsarbetena (fliken **Plats**) hade redan en artikelkod (beslut 152): det är en artikel på typen, mätt efter prisets enhet.

Faserna räknas: ett element som fanns före arbetena (skapat i en *befintlig* fas) prissätts inte. Ett rivet element prissätts bara av sin typs artikel vars del är **Dess rivning (bara när den rivs)**, under kapitlet **Rivning**.

### Artiklar prissatta efter tiden på byggarbetsplatsen

Etablerings- och säkerhetsposter hyrs ofta efter den tid de står på arbetsplatsen: ett staket per meter och månad (*m × månad*), en skylt per styck och dag, en kran per timme. Kolumnen **× Varaktighet** i Koppla artiklar multiplicerar en artikels mängd (ett antal, en längd, en area…) med hur länge dess element finns på arbetsplatsen, hämtat från arbetstidplanen (se [Planering](planning.md#the-cost-of-the-tasks)):

- **Efter prisets enhet** (standard): tiden i prisets enhet, om den har någon. *m × lună*, *m x month*, *cad × mese* är en längd eller ett antal gånger månader; *buc/zi* kalenderdagar; *buc/zi lucrătoare* arbetsdagar; *oră* eller *h* timmar. En enhet utan tid multipliceras inte, precis som tidigare.
- **Ingen varaktighet**: enhetens tid lämnas utanför, en ren mängd.
- **Månader på arbetsplatsen**: hela kalendermånader från starten, resten som en andel av sin månad (1 mars till 31 maj är 3 månader).
- **Arbetsdagar på arbetsplatsen**: arbetsdagarna i projektets kalender (dess veckodagar, helgdagar och undantag).
- **Kalenderdagar på arbetsplatsen**: varje dag, båda ändar räknade.
- **Arbetstimmar på arbetsplatsen**: arbetsdagarna gånger kalenderns timmar per dag.

Ett element finns på arbetsplatsen från starten av den första aktiviteten som tar emot det till slutet av den sista (aktiviteter tar element efter sin regel eller manuellt, se [Planering](planning.md#the-models-elements-in-the-tasks)). Det räknas om varje gång kalkylen visas: flytta en aktivitet eller ändra kalendern, så följer mängden med. Ett 20 m staket i en aktivitet på tre månader, prissatt *m × lună*, ger 60.

Raden visar den varaktighet som använts efter sin beskrivning (**× 3 månader**; minst och högst när dess element skiljer sig), i kalkylen, dess blanketter (XLSX, PDF), HTML-exporten och IFC. Ett element som ingen aktivitet tar behåller sin mängd, omultiplicerad, och raden anger detta (**1 element i ingen aktivitet i tidplanen**), så att inget prissätts till noll utan att det sägs. Utan tidplan anger raden att projektet saknar en; i en utgåva utan modulen Planering prissätts en artikel som går efter sin enhet som tidigare, och en som är inställd på en varaktighet anger varför den inte har någon.

## Kalkylen

![Kalkylen: kapitel, rader, satser och summor](shots/estimate.webp)

**Konstruktion → Kalkyl…** öppnar kalkylen under vyn, likt Gantt-schemat. Dess rader är grupperade i **kapitel** efter typ av arbete: schakt- och markarbeten, grundläggning, stomme, väggar, tak, dörrar och fönster, ytskikt och isolering, installationer, platsarbeten, övrigt. En artikel kan ange ett eget kapitel. **Efter våning och typ av arbete** sätter våningen före varje kapitel.

Varje rad visar koden, beskrivningen och enheten från prislistan, **mängden** från modellen (samma som mängdavtagningens), á-priset uppdelat i **Material**, **Arbetskraft**, **Utrustning** och **Transport**, á-priset och **värdet**. Klicka på en rad för att markera dess element i vyerna. Markerar du element i en vy markeras deras rader i kalkylen.

Under raderna står summorna, så som rumänska kalkyler ställs upp:

1. **Direkta kostnader**: summan av raderna.
2. **Avgifter på arbetskraft (CAM)**: 2,25 % på arbetskraften, som standard.
3. **Omkostnader** (*cheltuieli indirecte*): 10 % på de direkta kostnaderna med avgifterna, som standard.
4. **Vinst**: 5 % på de direkta kostnaderna och omkostnaderna, som standard.
5. **Totalt utan moms**, **Moms** (21 % som standard) och **Totalt med moms**.

Ändra vilken sats som helst i verktygsfältet. Varje värde avrundas till två decimaler, så som en kalkyl skrivs ut.

Kalkylen är i **RON** eller **EUR**. **1 EUR =** är projektets växelkurs: en prislista i den andra valutan räknas om med den, och rutan bredvid visar varje värde även i den andra valutan.

Verktygsfältet varnar också för det som inte är prissatt: **N typ(er) oprissatta** (klicka på den för att öppna Koppla artiklar), och de koder som ingen prislista har. **En egen rad** lägger till arbete som modellen inte har (byggstaket, en avsättning): skriv dess kod, beskrivning, enhet, mängd och priser. En rad med en kod och utan priser hämtar dem från prislistan.

### Tidsberoende poster

Vissa kostnader löper så länge arbetena pågår: platschef, arbetsledning, platskontor, hyrd kran, bevakning. En procentsats för omkostnader kan inte visa att en försening gör dem dyrare. **En tidsberoende post (pris × varaktighet)**, under raderna, lägger till en sådan: ett pris per **vecka**, **månad**, **arbetsdag** eller **kalenderdag** (välj det bredvid beskrivningen) gånger hur länge dess aktivitet varar. Välj aktiviteten bredvid: oftast en [löpande aktivitet](planning.md) (platsledning från första arbetena till överlämnandet), valfri aktivitet eller **Hela projektet**. Dess mängd är den tiden, beräknad från tidplanen vid varje ändring, och de dagar den drar över visas bredvid beskrivningen: när arbetena glider varar posten längre och kostar mer. Skriv dess pris i priskolumnerna (Material för ett fast pris, Arbetskraft för personal betald per timme på plats, så som du prissätter den).

Den hamnar i ett eget kapitel, **Tidsberoende kostnader / etableringskostnader**, om du inte anger ett annat, och läggs till de direkta kostnaderna som vilken rad som helst. Omkostnader, vinst och moms förblir procentsatser, som förut: en tidsberoende post står vid sidan av dem, inte i stället för dem. Utan tidplan (eller utan modulen Planering) är dess mängd den du skriver in, och en anmärkning förklarar varför.

## De rumänska blanketterna

![Mängdförteckningen (F3) för samma kalkyl](shots/estimate-f3.webp)

Listan ovanför kalkylen visar själva kalkylen eller en av dess blanketter. De är grupperingar av samma kalkyl, så de summerar till samma totalsummor. De har rubriker på rumänska, så som de lämnas in i Rumänien:

- **Mängdförteckning (F3)**: *Lista cu cantitățile de lucrări pe categorii de lucrări*, kapitel för kapitel, á-priserna och värdena uppdelade i material, arbetskraft, utrustning och transport, och summorna under dem.
- **Objektkalkyl (F2)**: *Deviz pe obiect*, varje kapitels värde utan moms, dess moms och dess värde med moms.
- **Arbetskraft (C6)**: timmar och värde per yrke (från prislistans yrke och mantimmar, eller dess arbetskraftsresurser).
- **Material (C7)**, **Utrustning (C8)** och **Transport (C9)**: resurserna med sina mängder, á-priser och värden. En artikel utan resurser räknas som en egen resurs.
- **Material (C7)** listar också de material som ännu saknar pris, lästa från elementens skikt och material (samma mängder som Förteckningar → Mängdavtagning, *Efter material*): vart och ett med sin mängd och enhet, samt ett streck för pris och värde, under rubriken *Fără preț* (utan pris). De lägger inget till summan. Ett skikt vars material en prissatt rad redan betalar för (en materialresurs i prislistan, eller artikelns materialpris; en artikel på hela elementet täcker alla dess skikt) listas inte igen, så inget räknas dubbelt. Det som finns före arbetena eller rivs utelämnas.

Blanketterna följer gängse praxis enligt metodiken i förordning 863/2008. Kontrollera dem mot vad din beställare eller finansieringsprogrammet begär: fråga oss om du behöver en annan uppställning.

**Placera på ritningsblad** lägger tabellen som visas på ett nytt ritningsblad, färdig att skrivas ut med de andra. **XLSX** sparar kalkylen och alla blanketter i en arbetsbok, ett blad var. **PDF** sparar dem som en PDF, liggande A4, färdig att skrivas ut.

## Kostnad över tid

![Kostnad över tid: S-kurvan över månadsstaplarna, månadstabellen under](shots/cost-time.webp)

Med en arbetstidplan i projektet (fliken **Konstruktion**) läggs kalkylen ut på den utan någon egen länkning. Varje rads värde delas mellan dess element, och varje elements andel går till de aktiviteter som bygger den del raden mäter: murverkets artikel till aktiviteten som tar väggarnas kärna, putsens till den som tar deras ytskikt. En artikel på hela elementet, byggt i två aktiviteter, delas lika mellan dem. En egen rad går till den aktivitet du väljer bredvid dess beskrivning (**I ingen aktivitet** som standard). En aktivitets kostnad fördelas jämnt över dess arbetsdagar, så inget spenderas på en helg, en helgdag eller, för en våt aktivitet, under vinteruppehållet.

**Konstruktion → Kostnad över tid** öppnas under vyn:

- **S-kurvan**: den planerade ackumulerade kostnaden över tidplanen, **baslinjens** (streckad) när en sådan är sparad, samt **utfört arbete** (tjock) fram till statusdatumet: varje aktivitets kostnad gånger dess % klart, fördelad från dess faktiska start;
- månadsstaplarna, mot den högra skalan: planerat och utfört;
- ovanför den, **budget vid färdigställande** (kalkylens direkta kostnader), **kostnad hittills** och vad som är **ej tidplanerat**, om något: rader vars element ingen aktivitet bygger (klicka på den för att öppna kalkylen);
- under den, **månadstabellen**: varje kapitels kostnad per månad, vad som är ej tidplanerat och dess summa.

En tidsberoende post fördelas över arbetsdagarna för sin aktivitet, eller över hela projektet när den inte anger någon; över hela projektet är dess utförda del den andel av dessa dagar som ligger fram till statusdatumet. Värdena är direkta kostnader, liksom kalkylens rader. Gantt-schemat visar varje aktivitets kostnad i kolumnen **Kostnad** (se [Planering](planning.md)).

![S-kurvan på ett ritningsblad](shots/cost-curve-sheet.webp)

**Placera på ritningsblad** lägger kurvan på ett nytt ritningsblad, ritad som vektorer med sin teckenförklaring. **Månadstabell på ritningsblad** placerar månadstabellen, som också är blanketten **Kostnad per månad** i kalkylens lista: kapitlen månad för månad, sedan direkta kostnader, summorna utan moms och med moms (proportionellt fördelade), de ackumulerade kostnaderna och, vid uppföljning, utfört arbete. Varje rad summerar till kalkylens totalsumma. **XLSX** sparar kurvan dag för dag, månadstabellen och aktiviteternas kostnader i en arbetsbok; **PDF** sparar kurvan och månadstabellen.

**Hantera → Versioner → Jämför** anger, vid sidan av elementen och tidplanen, vad som ändrades i kalkylen: totalsumman med moms, de direkta kostnaderna och skillnaden, varje kapitel vars kostnad ändrades samt de rader som lagts till, tagits bort eller ändrats (deras mängd och värde).

Månatliga betalningsunderlag (*situații de lucrări*), intjänat värde och flera baslinjer hör till premiumutgåvan.

## IFC

**Arkiv → Exportera → Exportera IFC, Fragments eller BOS…** skriver kalkylen som ett **IfcCostSchedule**: dess kapitel och rader som **IfcCostItem**, varje rads mängd och dess á-priser som fyra **IfcCostValue** (Material, Arbetskraft, Utrustning, Transport), de element varje rad mäter tilldelade den (**IfcRelAssignsToControl**), och valutan som projektets **IfcMonetaryUnit**. En tidsberoende post bär sitt pris enhet i `Lapin_CostItem` (*Per*) och sin aktivitet som radens aktivitet, så när den läses in igen fortsätter den att följa tidplanen. Importerad behåller en kalkyl raderna så som filen har dem, med samma summor. Kryssa i **Rader från modellen** för att lägga till de rader din modell ger.

Med en arbetstidplan tilldelas varje rad också till de aktiviteter där den utförs (**IfcRelAssignsToControl** till deras **IfcTask**). Importerad behåller raderna sina aktiviteter, så S-kurvan kommer tillbaka likadan. En rad prissatt efter tiden på arbetsplatsen bär sitt **Time** och **Duration** i **Lapin_CostItem**.
