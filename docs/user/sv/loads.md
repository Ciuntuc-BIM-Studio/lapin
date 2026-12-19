---
title: Laster
order: 51
summary: Lastfall, yt-, linje- och punktlaster, rummens nyttiga laster, härledda laster och lastkombinationer (CR 0-2012 eller EN 1990, med egna faktorer och kombinationer) för en konstruktionsanalys.
---

Gruppen **Laster** under fliken **Konstruktion** innehåller de laster som används vid en konstruktionsanalys: **Lastfall…**, **Ytlast**, **Linjelast** och **Punktlast**. Värdena anges i kN, kN/m och kN/m².

![Gruppen Laster under fliken Konstruktion](shots/ribbon-loads.webp)

> De värden som följer med Lapin (rekommenderade nyttiga laster enligt EN 1991-1-1 och faktorer enligt EN 1990) är **vägledande**. Ange värdena från din nationella bilaga och kontrollera dem innan du använder resultaten.

## Lastfall

**Lastfall…** öppnar dialogrutan Laster. **Lägg till standardfall** skapar G1 (egenvikt), G2 (ytskikt och icke-bärande väggar), Q-A (nyttig last, kategori A), S (snö) och W (vind).

![Fliken Fall i dialogrutan Laster](shots/loads-cases.webp)

Ett lastfall har en **Kod**, ett **Namn**, en **Typ** (Permanent, Variabel eller Olyckslast), en **Källa** (Egenvikt / permanent last, Komplettering (ytskikt), Nyttig last, Snö, Vind, Jordbävning eller Egen) samt, för ett nyttigt lastfall, en **Kategori**. De tre fälten ψ0, ψ1 och ψ2 är kombinationsfaktorerna; lämna dem tomma för att hämta kategorins värden från tabellen. Ett värde som inte är ett tal mellan 0 och 1 markeras och sparas inte.

**Lägg till saknade fall** skapar ett lastfall för nyttig last för varje kategori som rummen använder men som saknar lastfall.

### Mönsterlast: zoner

En variabel last på en kontinuerlig balk eller platta ger sina största fältmoment när vissa spann är belastade och andra inte. För att Lapin ska pröva de uppställningarna, ge fallet **Zoner** i sin rad: zonernas namn avgränsade med kommatecken, i spännens ordning (till exempel `L, C, R`; bokstäver, siffror, `_` eller `-`, högst åtta).

![Zonerna för Q-A och deras uppställningar i fliken Fall](shots/loads-zones.webp)

När ett lastverktyg är aktivt erbjuder fältet sedan en **Zon** bredvid fallet: välj det spann lasten ligger i, eller **Hela fallet** för en last som alltid är på.

Där fallet leder en kombination i brottgränsen gör Lapin en kombination för varje uppställning, som EN 1992-1-1 5.1.3 rekommenderar: alla zoner belastade (den behåller fallets egen kombination, så att stänga av den fortfarande betyder den fullt belastade), varannan zon belastad, och varje två intilliggande zoner belastade; de permanenta lasterna förblir på γG i varje spann. Med tre zoner blir det fem kombinationer. Välj **Alla uppställningar** bredvid zonerna för varenda en (7 för tre zoner, 255 för åtta): var och en löses om vid andra ordningen eller med stöd som endast tar tryck, så körningen växer med dem. Anmärkningarna säger vilka uppställningar som gjordes och hur många.

I alla andra fall belastar fallet **alla sina zoner**: som medföljande last, i 6.10a, i de karakteristiska, frekventa och kvasipermanenta kombinationerna, i en egen kombination, i reglernas listade kombinationer och i ASCE 7:s. En zon utan last utelämnas. I IFC-filen är varje zon ett eget lastfall (dess kod `Q-A:L`), så varje uppställnings kombination namnger de zoner den belastar.

## Placera laster

- **Ytlast**: klicka på hörnen och tryck sedan på <kbd>Enter</kbd>.
- **Linjelast**: klicka på dess två ändpunkter.
- **Punktlast**: klicka där den verkar.

När ett verktyg är aktivt visar kommandoradens fält lastens **värde** och det **lastfall** den läggs i (som standard **Nyttig last (Q-A)**). Lasten placeras på det aktiva våningsplanet.

**En rörlig last.** En punktlast som kan stå på flera ställen (ett fordons hjul, en lyft, en tung maskin) prövas på vart och ett av dem. Med **Punktlast**, skriv dess andra lägen i **Rörlig, även vid** som förskjutningar i meter från punkten du klickar på: par `dx, dy` avgränsade med `;` (till exempel `3, 0; 6, 0` prövar den där du klickar, samt 3 m och 6 m längre fram längs x). Lämna fältet tomt för en fast last. Ett fall innehåller en rörlig last, högst 24 lägen och inga zoner. Lägena är alternativ, aldrig adderade: där fallet leder en kombination blir varje läge en egen kombination (`uls/…:@1`, `:@2`, …), som medföljande last tar varje kombination ett läge, en egen kombination eller en från ASCE 7 görs en gång per läge, och fallets resultat är enveloppen av dess lägen. I IFC-filen är varje läge ett eget lastfall, med lasten markerad som rörlig med alla sina lägen.

![En ytlast på 2,5 kN/m² ritad i vardagsrummet](shots/loads-plan.webp)

## Det Lapin beräknar åt dig

Dessa laster ritar du inte själv; Lapin härleder dem ur modellen varje gång du begär det, och de följer med vid varje ändring:

- **Egenvikt** för bjälklag, väggar, pelare och balkar, utifrån deras materials densitet, i det lastfall som har egenvikt som källa (G1).
- **Golvbeläggningar**, utifrån bjälklagens skikt, samt **icke-bärande väggar** (där LoadBearing inte är ikryssat, eller en vägg utan angivelse som är tunnare än 10 cm eller inte består av murverk eller betong: se [Konstruktionsanalys](analysis.md)), som linjelaster i det lastfall som avser ytskikt och innerväggar (G2).
- **Rum**: den nyttiga lasten för rummets kategori över dess area, i respektive kategoris lastfall (Q-A, Q-B…).
- **Snö** och **vind**, när du har angett platsens värden (se [Snö och vind](#snö-och-vind)).

Ett material utan densitet utelämnas, och sammanfattningen anger vilket.

## Ett rums nyttiga last

Markera ett rum: i dess egenskaper finns avsnittet **Nyttig last**. Dess **Kategori** är **Från funktion** (ett vardagsrum, sovrum eller kök är A, ett kontor B, ett förråd E1, ett garage F) om du inte väljer en annan, eller **Ingen**. Under den visas det **qk** som kategorin ger.

![Ett rums nyttiga last i dess egenskaper](shots/loads-room.webp)

## Tabellen för nyttiga laster

Fliken **Nyttiga laster** visar varje kategori med dess användning och dess **qk** i kN/m², enligt rekommendationerna i EN 1991-1-1. Skriv in din nationella bilagas värde i fältet; **Åsidosatt** återställer till standardvärdet, vilket är värdet från det regelpaket som används (Lapins egna: EN 1991-1-1; ett pakets egna finns i dess flik Laster, se [Regler](rules.md)).

![Fliken Nyttiga laster](shots/loads-imposed.webp)

## Snö och vind

Fliken **Snö och vind** innehåller platsens klimatdata. Lapin levereras inte med nationella kartor: läs av värdena för din plats i **CR 1-1-3/2012** (snö, figur 3.1 eller bilaga A) och **CR 1-1-4/2012** (vind, figur 2.1 eller bilaga A), eller i den nationella bilaga du arbetar efter, och skriv in dem.

![Fliken Snö och vind](shots/loads-climate.webp)

- **Snö**: **snölast på mark s0,k** (kN/m²), **exponeringskoefficient Ce** (utsatt 0,8, normal 1,0, skyddad 1,2), **termisk koefficient Ct** (1,0 om inte taket är glasat och släpper ut värme) och **säkerhetsfaktor γIs** (1,0 för vanliga byggnader). **Tillämpa snön**.
- **Vind**: **referensvindtryck qb** (kN/m²), **terrängtyp** (0 till IV, från hav till stadskärna) och **säkerhetsfaktor γIw**. **Tillämpa vinden**.

När det regelpaket som används innehåller regioner (Hantera → Projektinställningar… → Regler → Klimat, för Sverige kommunerna) visas **Välj från paketets lista** ovanför: skriv eller välj regionen och klicka på **Använd regionen**. Lapin fyller i platsens s0,k från regionens sk och qb från dess vb,0 (qb = ½ · 1,25 kg/m³ · vb,0²), behåller exponering, termisk koefficient, terrängtyp och säkerhetsfaktorer och skapar lastfallen i ett enda ångra-steg. Fliken anger då att platsens värden kommer från regionen; om du skriver över ett värde tas regionnamnet bort. Regionernas värden är paketets vägledande värden: kontrollera dem mot gällande utgåva.

![Välja platsens region](shots/loads-climate-region.webp)

När de tillämpas skapas de lastfall som lasterna läggs i:

- **S**, jämn snölast, samt **S+X**, **S-X**, **S+Y**, **S-Y**, snö driven av vind från respektive håll: på ett sadeltak tar den lovartade taksidan halva lasten. En snödrift som inte påverkar byggnaden (inget takfall vetter mot den vinden) utelämnas, och sammanfattningen anger det.
- **W+X/s**, **W+X/p** och så vidare för de fyra riktningarna: vind som blåser mot +X, −X, +Y, −Y, en gång med takens **sug** (/s) och en gång med deras **tryck** (/p).

Snölastfallen och vindriktningarna är alternativ: en kombination tar bara med ett av varje.

Det Lapin beräknar utifrån dem varje gång du begär det:

- **Snö** på varje takfall, per m² planarea: s = γIs · μ1 · Ce · Ct · s0,k, där μ1 = 0,8 upp till 30°, sedan lägre och 0 vid 60° eller brantare; på ett bjälklag utan tak över (en terrass, ett platt tak) gäller μ1 = 0,8.
- **Vind** på väggar och tak: byggnadens kontur är det omslutande skalet av dess väggar och pelare; fasaderna får zonerna A till E, platta tak F till I och sadeltak F till J enligt koefficienterna i EN 1991-1-4, vid vindtrycket för byggnadens höjd i vald terrängtyp. En fasad för över sin vindlast till balkar, reglar och bjälklagskanter längs den, och dess nedersta remsa till marken; ett tak till sina takstolar eller åsar. Valmade tak, invändigt tryck och snöfickor vid sargkanter härleds inte ännu.

> Dessa värden är **vägledande**: koefficienterna är normernas rekommenderade värden. Kontrollera dem mot din nationella bilaga.

## Sammanfattning

Fliken **Sammanfattning** visar för varje lastfall de laster du har ritat och summan i kN, totalt och per våningsplan, och därefter de härledda lasterna en efter en med vad de kommer ifrån. Den varnar för rum vars kategori saknar lastfall och anger vad som har utelämnats.

![Fliken Sammanfattning](shots/loads-summary.webp)

## Kombinationer

Fliken **Kombinationer** listar kombinationerna av lastfallen enligt standardens skrivning, som vägledning: för brottgränstillstånd 1,35 på permanenta laster och 1,5 på den dominerande variabla lasten samt övriga med sina ψ0; för bruksgränstillstånd de karakteristiska, frekventa och kvasipermanenta kombinationerna. Ett lastfall utan innehåll deltar inte. Brottgruppen innehåller även de olycks- och seismiska kombinationer du lägger till.

![Fliken Kombinationer](shots/loads-combinations.webp)

### Faktorerna

Avsnittet **Faktorer** högst upp anger de partialkoefficienter γ och kombinationsfaktorer ψ som kombinationerna använder. Du ansvarar själv för att kontrollera dem: de uppsättningar Lapin levereras med är vägledande.

- **Uppsättning faktorer.** Ett nytt projekt använder **CR 0-2012 (Rumänien)**; ett projekt skapat före denna inställning behåller **EN 1990 bilaga A1, rekommenderade**, så att dess kombinationer inte ändras. De två skiljer sig åt i ψ: CR 0-2012 har snö på 0,7, 0,5, 0,4, vind på 0,7, 0,2, 0 och tak (kategori H) med ψ0 0,7, medan EN har 0,5, 0,2, 0 för snö, 0,6, 0,2, 0 för vind och 0 för tak. Listan innehåller även de uppsättningar som finns i det regelpaket som används (Hantera → Projektinställningar… → Regler…, dess flik Laster): en uppsättning för ditt land, med egna γ, ψ, uttryck och ξ. Ett paket kan också ändra Lapins två; med Lapins eget paket, eller en oförändrad kopia, ger de exakt samma kombinationer som tidigare. Ett projekt som anger en uppsättning som saknas i det aktiva paketet använder EN:s värden, och anteckningarna anger detta.
- **Spanien.** **CTE DB SE (Spanien)** använder partialkoefficienterna och ψ ur Código Técnico de la Edificación, Documento Básico SE, tabell 4.1 och 4.2: γG,inf 0,80, ψ1 för vind 0,5 samt jord- och vattentryck med egna faktorer på permanenta lastfall av dessa slag. Detta väljs separat från betongens nationella val (NDP); [Analys](analysis.md) anger vad som ingår och vad som utelämnas.
- **Säkerhetsklass.** Visas när uppsättningen anger γd efter säkerhetsklass: välj projektets klass, så multipliceras de ogynnsamma lasterna i brottgränskombinationerna med γd (permanenta laster med γG,sup, variabla med γQ, i 6.10 eller 6.10a och 6.10b); gynnsamma permanenta laster vid vindlyft behåller γG,inf, och bruksgränskombinationerna ändras inte. **Ingen (γd 1)** lämnar faktorerna som de är. När uppsättningen anger ψ för snö efter s0,k väljer platsens s0,k (Snö och vind) rätt värde, och anteckningarna anger vilket.
- **γG,sup, γG,inf, γQ.** Varje fält visar det gällande värdet. Skriv in ditt eget så markeras det med **Återställ**, som återgår till uppsättningens värde.
- **Uttryck.** **6.10** (standard) eller **6.10a och 6.10b**: två uttryck, det andra med ξ (0,85 rekommenderat, 0,5 till 1) på de permanenta lasterna. CR 0-2012 har bara sitt uttryck 6.9 (EN:s 6.10), så 6.10a och 6.10b är ditt eget val.
- **ψ per kategori.** Öppna tabellen för att ange ψ0, ψ1 och ψ2 för en kategori (kategorierna för nyttig last, snö, vind); en tom rad hämtar uppsättningens värden. Ett lastfalls eget ψ (under fliken Fall) går före kategorins.

![Projektets faktorer](shots/loads-combination-factors.webp)

Varje ändring är ett ångra-steg; kör analysen igen för att se dess effekt.

### Stänga av en kombination

Kryssrutan **På** i början av en rad slår av eller på en kombination. En avstängd kombination ligger kvar i listan, nedtonad, men ingår inte i resultaten, envelopperna, kontrollerna eller exporten; anteckningarna anger hur många som är avstängda.

### Egna kombinationer

**Lägg till en kombination** tar ett namn, en **typ** och en faktor för varje lastfall; ett tomt fält lämnar ute lastfallet. Typen styr var kombinationen används:

- **Brottgräns (ULS)** och **Olyckslast**: brottgränsenveloppen och kontrollerna (en olyckskombination kontrolleras med det varaktiga dimensioneringstillståndets γM, på den säkra sidan).
- **Karakteristisk**, **Frekvent** och **Kvasipermanent (SLS)**: bruksgränsenveloppen; den karakteristiska används även för nedböjningskontroller.
- **Seismisk (med AEd)**: dess faktorer ± AEd, i de seismiska och brottgränsenvelopperna, så snart de seismiska parametrarna är angivna.

På raden kan du byta namn på den, ändra dess typ, redigera dess faktorer (pennan) eller ta bort den. Om ett lastfall den hänvisar till tas bort visar raden **Nämner ett lastfall som saknas**, och kombinationen utelämnas ur resultaten tills du anger dess faktorer på nytt.

## Laster från ett kalkylblad

**Importera laster…** och **Importera lastfall…** (i gruppen och i dialogrutan Laster) läser in laster och lastfall från en CSV- eller Excel-fil, eller från celler klistrade från ett kalkylblad: en kolumn för typen, lastfallet, våningsplanet, koordinaterna, värdet och dess enhet. Lapin gissar kolumnerna, läser enheter som *4.5 kN/m* eller *2.5 kPa*, visar varje rad innan något importeras, och hela importen är ett enda ångra-steg. Se [Importera tabeller](tables.md).

## Analysera

**Kör analys** (i samma grupp och i dialogrutan Laster) beräknar stommen under dessa laster: se [Konstruktionsanalys](analysis.md).

## I IFC-filen

**Exportera IFC, Fragments eller BOS…** har alternativet **Vy för konstruktionsanalys (analytisk modell och laster)**: filen innehåller då den analytiska modellen av bärande väggar, bjälklag, pelare och balkar tillsammans med lastfallen, lasterna och kombinationerna som en IFC Structural Analysis View. Se [Import och export](import-export.md).
