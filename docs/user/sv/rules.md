---
title: Regler
order: 53
summary: De gränser och val som Lapins verktyg föreslår utifrån, sparade som data som du kan läsa och ändra — trappgränser, armeringsstål, diametrar och krokar, taks minsta lutningar, skruvkvaliteter, lastfaktorer och nyttiga laster; ett paket för ditt land; kontrollerat mot projektet, aldrig påtvingat.
---

Lapins verktyg arbetar utifrån siffror: hur högt ett sättsteg högst får vara, vilka stålsorter ett järn kan bestå av, den minsta lutningen för en taktäckning. **Hantera → Projektinställningar… → Regler…** visar dessa siffror som tabeller, så att du kan se dem, ändra dem efter ditt lands norm eller ditt kontors praxis och spara dem med projektet.

![Hantera → Projektinställningar… → Regler](shots/rules-dialog.webp)

> Varje värde i Regler är **vägledande**. De som följer med Lapin är skrivna av Lapin, inte hämtade ur någon normbok; de du ställer in är dina. Kontrollera dem mot gällande norm innan du förlitar dig på dem.

## Inget nekas

En regel är ett förslag. Trappverktyget siktar på det sättsteg som reglerna anger, ett nytt järn tar det stål de listar, ett tak under sin täcknings minsta lutning får en varning. Du kan alltid rita som du vill: verktygen föreslår och varnar, de nekar aldrig.

## Paketen

Ett **paket** är en uppsättning regler, med ett namn: alla regler, eller bara några (det som utelämnas hämtas från paketen under det, och därefter från Lapins).

- **Rumänien (vägledande)** är Lapins eget paket, markerat *Lapin, vägledande*. Det innehåller de värden som verktygen alltid har använt (STAS 2965 och NP 063 för trappor, SR EN 1992-1-1 för järn). Det är skrivskyddat: **Duplicera** skapar en kopia i projektet att ändra i.
- **Det här projektet** listar de paket du har skapat. De reser med projektfilen.

Välj ett paket i listan till vänster för att se det. **Använd i det här projektet** gör det till det paket verktygen läser (*Används* markerar det). **Duplicera** kopierar det visade paketet, **Ta bort** tar bort ett av dina (projektet går tillbaka till Lapins om det användes), och **Namn** samt **Beskrivning** på dina egna paket kan redigeras, tillsammans med det paketet säger om sig självt: dess **Land**, **Utgåva av reglerna** som dess värden lästs ur (regler ändras: ett paket namnger den utgåva det följer), dess **Språk** (en tvåbokstavskod som sv) och dess **Källor, en per rad**. De reser med paketet i dess fil.

**Exportera…** skriver paketet som en `.lapinrules`-fil och **Importera…** läser tillbaka en som ett paket i projektet: så reser ett företags regler, eller en kollegas, mellan projekt.

## Flera paket samtidigt

Ett projekt kan läsa flera paket staplade ovanpå varandra: ett lands paket längst ned, ett kontors ovanpå det och Lapins värden under dem alla. Varje värde kommer från det översta paketet som har det, sedan de under det, och därefter Lapins. Ett paket behöver alltså inte innehålla allting: ett kontorspaket som bara ändrar sättsteget i bostadstrappor överlåter alla andra värden till paketen under det.

**Paket som det här projektet läser** listar stapeln, överst först. **Lägg överst** lägger det visade paketet över de som projektet läser; pilarna flyttar ett paket uppåt eller nedåt, och × tar bort det ur stapeln (paketet stannar kvar i projektet). **Använd i det här projektet** gör det visade paketet till det enda projektet läser. Varje ändring är ett ångrasteg.

**Varifrån varje värde kommer** visar, för den öppna fliken, varje värde så som projektet läser det och vilket paket det kommer från (*Lapins värden* för ett som inget paket anger). Ett eget paket som håller en flik kan lämna över den med **Överlåt åt paketen nedanför**: dess värden kommer då från paketen under det.

![Två paket staplade och varifrån varje värde kommer](shots/rules-stack.webp)

## Vad ett paket innehåller

En flik för varje del av paketet som projektets moduler läser:

- **Trappor.** En kolumn för varje **Trappuppsättning** (bostad, offentlig, entré och ramp, samt de set du lägger till med **Den nya uppsättningens namn**): sättsteg, plansteg och stegformel (2 sättsteg + ett plansteg), vart och ett med sitt minsta, eftersträvade och största värde, minsta bredd, fri höjd, minsta och största antal sättsteg i ett lopp samt brantaste lutning. Ett minsta värde över sitt största nekas, med besked om det. En trapptyp väljer sitt set i sin flik **Regler** (se [Trappor](stairs.md)).
- **Armering.** **Erbjudna stål** och **Stål för ett nytt järn**; för varje stål dess egen **Symbol**, **fyk** och **Duktilitet** (ett stål med en symbol skriver sina järn med den, så `4-RB9` och `4-DB16` samsas i samma projekt, med resten av etiketten som beteckningarna anger; dess fyk är det betongkontrollerna använder när Dimensioneringsvärden anger *fyk från järnens stål*; tomt: beteckningarnas symbol, Lapins fyk för dess egna stål), **Erbjudna diametrar**, **Dorn** (bockningsdiametern, en faktor av Ø per stångdiameter) och **Krokar** (den raka änden, en faktor av Ø per krokvinkel), samt **Minsta krokssvans**. Listorna Stål och Diameter i järnverktygen och i Egenskaper är dessa; ett nytt järn hämtar stål, krokändar och, när dornen avviker från Lapins, bockningsradie härifrån (se [Enkel armering](rebar.md)).

![Ett ståls egen symbol, fyk och duktilitet](shots/rules-steels.webp)

- **Tak.** **Minsta lutning** för varje **Täckning**: ett tak under den får en varning, eftersom det kanske inte leder bort vatten.
- **Laster.** **Faktorseten** som lastkombinationerna läser (se [Laster](loads.md)): Lapins `en` (EN 1990 bilaga A1, rekommenderade värden) och `cr0` (CR 0-2012), samt de set du lägger till med **Den nya uppsättningens namn** (vart och ett startat från det visade). För det valda setet: dess **Etikett**, γG,sup, γG,inf, γQ, ξ och det **Uttryck** (6.10, eller 6.10a och 6.10b) ett projekt startar med; **γd per säkerhetsklass**, för regler som lägger säkerhetsklassen på lastsidan (γd multiplicerar de ogynnsamma lasterna i brottgränstillståndskombinationerna; ingen klass, γd 1); **ψ för snö efter platsens s0,k**, för regler som ger ψ för snö utifrån snölasten (ingen zon: tabellens ψ; med zoner tar platsens s0,k den sista zon den når); **ψ per kategori**; samt **Nyttiga laster, qk** för varje användningskategori. Ett projekt väljer sitt set och sin säkerhetsklass i Laster → Kombinationer. Lapins två set innehåller exakt de värden kombinationerna alltid har använt, så ett projekt ger samma kombinationer med Lapins paket som med en kopia av det.

  Där dina regler skriver sina kombinationer som en lista i stället för som EN 1990:s uttryck (en faktor på varje lastgrupp, såsom 1.5 (DL + LL) och 1.2 (DL + LL + WL)), skriver du in dem under **Angivna kombinationer**, en per rad: `name | G=1.5 Q=1.5`, eller `name | sls-characteristic | G=1 Q=1` för en i bruksgränstillstånd. G är permanenta laster, Q nyttiga, S snö, W vind; en grupp som en rad inte nämner deltar inte. Ett set med en lista skapar sina brottgränstillståndskombinationer från listan (en för varje vindriktning eller snöuppställning), inte från uttrycket och γ; utan rader för bruksgränstillstånd skapas de fortfarande från ψ. Seismiska kombinationer förblir projektets egna.

![Listade kombinationer i ett set](shots/rules-combinations.webp)

![Fliken Laster i ett paket](shots/rules-loads.webp)

- **Klimat.** En lista över regioner, för Sverige kommunen, för ett annat land dess län eller ort: **Regionerna är** namnger dem (Kommun, Län), och varje rad anger en regions **sk** (karakteristisk snölast på mark, kN/m²) och **vb,0** (referensvindhastighet, m/s; qb = ½ · 1.25 kg/m³ · vb,0² visas bredvid den) eller, där dina regler anger trycket, dess **qb** (kN/m²). Lägg till en region med **Ny regions namn**, eller **Klistra in en lista…** av rader kopierade från ett kalkylblad (namn, sk, vb,0, kolumnerna åtskilda av tabbar eller semikolon; en rubrikrad utelämnas, en region som redan finns tar de inklistrade värdena). Ett projekt väljer sin region i Laster → Snö och vind (se [Laster](loads.md)). Lapins eget paket listar inga regioner.

![Fliken Klimat i ett paket](shots/rules-climate.webp)

- **Tillgänglighet.** Minsta fria bredd på en dörr (innanför karmen, så som dess etiketter skriver `{clearWidth}`), minsta bredd på en korridor (ett rum med de funktioner som **Korridorer är rum med funktionerna** namnger, Cirkulation som standard, på dess smalaste ställe, till dess ytskikt), **Vändcirkel, diameter** som ett rum med de namngivna funktionerna måste rymma (vardagsrum, sovrum, kök, bad, WC och korridorer som standard), samt om **Ramper** kontrolleras mot trappornas set ramp (dess brantaste lutning och minsta bredd, så att gränsen skrivs en gång). Ett tomt värde kontrolleras inte: Lapins eget paket kontrollerar inget av detta, så ett projekts kontroll förblir som den var tills ett pakets värden säger annat.

![Fliken Tillgänglighet i ett paket](shots/rules-accessibility.webp)

- **Utrymningsvägar.** Vad din brandskyddsnorm säger om utgångar och bredder (etapp 1 för utrymningsvägarna: kapaciteter, inga vägar spårade ännu). **Personer efter rummets funktion**: den golvarea en person tar upp (m² per person) eller ett fast antal, efter rummens funktioner; lägg till en funktion, eller **Klistra in en lista…** (funktion, m² per person, eller personer i en tredje kolumn). **Bredder**: den fria bredd personerna behöver, per person och i steg (en minsta bredd upp till så många personer, sedan en bredd tillagd för varje påbörjat så många personer; den största av de två tas), en utrymningsdörrs minsta fria bredd, en skyddad trappas minsta bredd, det personantal från vilket ett rums dörrar dimensioneras tillsammans, och en stor lokals dörrars minsta fria höjd. **Ett våningsplans utgångar**: den bredaste räknad som blockerad när en våning har två eller fler (den försiktiga standarden medan vägarna inte är spårade), eller alla räknade. **Avstånd** (mätta från etapp 3): längs gånglinjen, på ett säkerhetsavstånd från väggarna, eller rakt × en faktor. **Byggnadens klasser och deras gränser för gångavstånd**: de brandklasser och rutt-kategorier din norm skiljer mellan, och för varje klass (och kategori) det längsta gångavståndet med en väg ut, med fler, samt den längsta återvändsgränden. Lapins eget paket innehåller inget av detta, så inget kontrolleras förrän ditt paket anger det. Ett exempel på ett ungerskt paket (OTSZ, vägledande, från en användares värden: breddtabellen, 900 mm-dörren, 1,95 m-dörrarna för rum över 50 personer, klasserna A–E) finns i `docs/examples/escape-routes/` i Lapins arkiv: importera det och fyll i personfaktorer och gångavståndsgränser ur gällande författning.

- **Beteckningar.** De texter som ritningar och förteckningar skriver, för ett land eller ett kontor: stångsymbolen och hur en etikett skriver antalet (`4-DB16`), delningen (`@ 150 c/c`), en förtecknings rubriker, en nivås tecken. Paketets texter ligger under projektets egna (avsnittet **Beteckningar** i Armeringsinställningar och i Nivåer: en förinställning eller en text som valts där går före paketets; en text som paketet ger markeras *Från reglerna* där). Varje beteckning (Armering, Nivåer…) visar paketets **Förinställning** och ett fält för varje text, med de platsmarkörer den läser: skriv in paketets egen text där, eller lämna den tom för förinställningens eller Lapins; **Töm de här beteckningarna** tar bort paketets förinställning och texter. En text som namnger en platsmarkör som dess beteckning inte läser markeras med ett rött `{token} ?`, och reglernas kontroll rapporterar det. **Ta projektets beteckningar** kopierar det som projektets beteckningar innehåller in i paketet, så att du också kan ställa in beteckningarna en gång där du ser dem ritas och sedan spara dem i paketet. En formel fungerar i ett pakets text precis som i projektets: `{= if(steel == 'SR24', 'RB', 'DB')}{d}` skriver RB före ett slätt järns diameter och DB före övriga. Lapins eget paket innehåller inga.

![Fliken Beteckningar i ett paket](shots/rules-notation.webp)

- **Skruvar.** De skruvkvaliteter som ett stålförband kan ges (Lapins 4.6, 5.6, 8.8 och 10.9; dina, såsom A325 eller A490, tillagda i paketet). Fliken listar kvaliteterna som en kolumn med namn: ändra ett namn direkt på plats, **Ta bort den här kvaliteten från listan** med × (en kvalitet stannar alltid kvar), eller skriv in en **Ny kvalitet** och tryck på Enter eller **Lägg till kvaliteten**. Ett stålförbands kvalitetslista, i dess egenskaper och i hallens förband, är den här listan (en kvalitet som ett förband redan håller fortsätter att erbjudas för det). Lapins eget paket är skrivskyddat: Duplicera det för att ändra kvaliteterna.

## Kontrollera projektet

**Kontrollera projektet** listar vad projektet har som avviker från de regler som används, grupperat per modul: en trapptyp vars sättsteg inte följer paketets, ett järn av ett stål som paketet inte erbjuder, ett tak under sin minsta lutning, ett stålförband med en skruvkvalitet som paketet saknar, och, när paketets Tillgänglighet säger det, en dörr smalare än sin minsta fria bredd, en ramp brantare (eller smalare) än rampsetet, en korridor smalare än sin minsta bredd, ett rum som inte rymmer vändcirkeln, och, när paketets Utrymningsvägar säger det, en våning vars utgångar är för smala för sina personer (eller som saknar sådana), en utrymningsdörr smalare än sin minsta bredd, en stor lokals dörrar för smala tillsammans eller för låga, en skyddad trappa för smal, en projektbrandklass som paketet inte listar, samt för varje kontrollerad våning en anmärkning om att nåbarhet och utgångarnas oberoende ännu inte är verifierade. Klicka på en rad för att markera det element den handlar om. Kontrollen ändrar ingenting.

## Utrymningskapacitet

**Arkitektur → Rum → Utrymningskapacitet…** visar utrymningsvägarnas etapp 1 för hela projektet, uträknad från de regler som används varje gång den öppnas (inget lagras):

- **Byggnaden**: projektets **Brandklass**, **Vägkategori** och **Sprinkler**, som reglernas gångavståndsgränser läses efter; gränserna för den klassen visas (de kontrolleras när vägarna väl är spårade). En klass som paketet inte listar behålls, och Kontrollera projektet säger det.
- **Våningar**: varje vånings personer (rum med en olistad funktion visas som `+n ?`), dess utgångar med sina fria bredder, den bredd dess personer behöver, vad utgångarna ger (minus den bredaste, när den räknas som blockerad) och om det räcker.
- **Förteckning över utrymningskapacitet** och **Förteckning över personantal** skapar de två tabellerna som förteckningar (projektbläddraren, under Förteckningar), för ritningsblad och exporter.

Uppgifterna kommer från elementens egenskaper, i deras avsnitt **Utrymning**, där varje ändring är ett ångrasteg: en dörr är en **Våningsutgång**, en **Slutlig utgång**, **Inte en utrymningsdörr** (en hissdörr, en skåpdörr: utelämnad ur kontrollerna) eller en vanlig dörr på vägen, med sitt fria öppningsmått visat; ett rum visar sina personer och varifrån de kommer, tar emot ett eget antal (**Personer, skrivna**) och kan vara ett **Säkert område** (ett skyddat förrum, det fria: det räknar ingen); en trappa kan vara en **Skyddad trappa**. I IFC skriver en utrymningsdörr `Pset_DoorCommon.FireExit`, en skyddad trappa `Pset_StairCommon.FireExit`, ett rum sitt `Pset_SpaceOccupancyRequirements.OccupancyNumber`, och Lapins set `Lapin_Egress` anger utgångens slag och det säkra området.

Om varje rum når en utgång, gångavstånden och återvändsgränderna kommer med nästa etapper (docs/plan-escape-routes.md); fram till dess säger kontrollen att nåbarhet och utgångarnas oberoende inte är verifierade.

## Tillämpa på trapptyper

En trapptyp behåller de regler den skapades med, så en ändring i paketet flyttar inte en trappa som redan är ritad. **Tillämpa på trapptyper** kopierar de regler som används in i varje trapptyp, där var och en behåller sitt set, i ett enda ångrasteg. Lapin talar om hur många typer som ändrades, eller att varje typ redan följer reglerna.

![Kontrollera projektet](shots/rules-check.webp)

## Ett paket för ditt land

Lapin levererar ett paket, Rumäniens, och dess värden är vägledande. För att arbeta efter ett annat lands regler skapar du ett paket av dem. Ett lands regler kan komma som ett enda paket eller som små delar (laster, trappor, armering, beteckningar…), där varje del bara innehåller sina egna flikar så att en användare staplar de delar som behövs:

1. **Duplicera** *Rumänien (vägledande)* och döp kopian efter landet, delen och utgåvan, såsom *India, loads (IS 875-2)*. Fyll i dess **Land**, **Utgåva av reglerna**, **Språk** och **Källor, en per rad** (författningen, dess årtal, en länk).
2. Ändra flikarna till dina regler: trapp-, ramp- och entréseten, stål, diametrar och krokar, takens minsta lutningar, skruvkvaliteterna, lasterna (ett eget faktorset med dess γd per säkerhetsklass och dess ψ för snö efter s0,k, eller dess listade kombinationer; de nyttiga lasterna), klimatet (sk och vb,0 per region), tillgänglighet (dörr- och korridorbredder, vändcirkel, kontrollerade ramper) och beteckningar (skriv in dem i fliken Beteckningar, eller ställ in dem i projektets avsnitt Beteckningar och klicka sedan på **Ta projektets beteckningar**). För en del använder du **Överlåt åt paketen nedanför** på varje flik den inte ändrar.
3. **Använd i det här projektet** (eller **Lägg överst** över en annan del), välj sedan det nya faktorsetet i Laster → Kombinationer och platsens region i Laster → Snö och vind, och **Kontrollera projektet**.

Skriv in värdena själv, ett i taget, från gällande utgåva. Kopiera inte en norms text eller hela tabeller in i ett paket: vissa myndigheters föreskrifter är fria att citera, men standarder (EN och deras nationella utgåvor) är upphovsrättsskyddade, och ett paket hålls litet, med sina källor angivna. Ett paket är alltid markerat vägledande: dess värden är dina att kontrollera.

För att dela paketet väljer du **Exportera…** som en `.lapinrules`-fil för dina kollegor, eller erbjuder det till varje Lapin-användare via [tilläggsbutiken](extensions.md): dess manifest är av slaget `rules`, anger `"indicative": true`, ger en licens såsom `CC0-1.0` eller `CC-BY-4.0` och språken för dess texter (`"languages": ["sv"]`), och skickas in som en pull-begäran till katalogen. Den granskas innan den listas.
