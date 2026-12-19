---
title: Importera tabeller
order: 111
summary: Hämta laster, lastfall, egenskapsvärden och klassificeringskoder från ett kalkylblad eller från celler du klistrar in, med gissade kolumner, inlästa enheter, radvis förhandsvisning och ett steg att ångra.
---

Ofta finns uppgifterna redan i ett kalkylblad: lasterna från en konstruktörs beräkning, brandklasserna i en dörrförteckning, ett klassificeringssystem. **Hantera → Dokument → Importera tabell…** läser in en CSV- eller Excel-fil (eller celler kopierade från ett kalkylblad) till det Lapin lagrar: laster, lastfall, parametrar på element, klassificeringsposter och koder. Ingenting ändras förrän du trycker på **Importera**, och hela importen är ett enda steg att ångra.

![Fliken Hantera, med Importera tabell… och Importera egenskapsvärden… i gruppen Dokument](shots/tables-ribbon.webp)

Samma dialogruta öppnas, redan inställd på sin tabell, där uppgifterna hör hemma:

- **Importera egenskapsvärden…**, bredvid **Importera tabell…**, samt i **Förteckningar…** längst ner i dialogrutan.
- **Importera materialdata…**, bredvid dem, samt **Importera data…** i **Hantera → Material** ([Material](materials.md)).
- **Importera laster…** och **Importera lastfall…** i gruppen **Laster** på fliken **Konstruktion**, samt i dialogrutan **Laster** ([Laster](loads.md)).
- **Importera poster från tabell…** och **Klassificera element från tabell…** i **Hantera → Projektinställningar… → Klassificeringar…**, för det klassificeringssystem du har valt där.

## Stegen

1. **Tabell** anger vad filen innehåller. Välj tabell, om inte verktyget du kom ifrån redan har valt den. **Hämta mall** sparar en CSV-fil med tabellens kolumner och några exempelrader att fylla i och importera.
2. **Välj en CSV- eller Excel-fil…**, eller klistra in celler kopierade från ett kalkylblad, med rubrikerna först, i **Eller klistra in** och tryck på **Använd de inklistrade cellerna**. Excels semikolon och decimalkomman läses också in; ett tal kan ha tusentalsavgränsare.
3. De första raderna i filen visas. **Rubrikrad** anger vilken rad som innehåller rubrikerna, när filen börjar med en titel eller tomma rader.
4. Lapin **gissar vad varje kolumn är** utifrån dess rubrik på engelska, rumänska, tyska, franska och andra språk (*Value*, *Valoare*, *Wert*, *Q*, *Load case*, *Caz*…). Under varje rubrik finns en lista: ändra det som blev fel, eller välj **(utelämna)** för en kolumn du inte behöver. En kolumn kan bara tilldelas en betydelse, så om du väljer samma för en annan kolumn tas den bort från den första. En obligatorisk kolumn är markerad med en asterisk, och **Kvar att koppla** listar de som ännu saknar kolumn.
5. Där en kolumn innehåller ett tal anger en andra lista dess **enhet**. Lämna den på **(enhet från rubriken eller raden)** så läser Lapin enheten där filen skriver den: i själva cellen (*4.5 kN/m*, *250 mm*), i en kolumn **Enhet** på varje rad (*kN/m*, *kPa*) eller i rubriken (*Width (cm)*). En enhet skriven i cellen går före radens **Enhet** och rubrikens. Längder kan anges i m, cm, mm, ft eller in; krafter i kN, N, daN, kgf, tf eller kip, per meter eller per kvadratmeter (kN/m², kPa, psf…).
6. Det som filen saknar och tabellen kräver frågar dialogrutan efter: en **Våning för varje rad** när lasterna saknar våningkolumn.
7. **Förhandsvisningen** räknar raderna som är klara och de **med fel**, och listar varje rad i ord, *Linjelast 4,5 kN/m … på Bottenvåning*, eller varför den inte kan läsas in. Den uppdateras vid varje ändring du gör i kolumnerna.
8. **Importera** utför importen. En rad med ett fel stoppar importen så att ingenting blir halvgjort; kryssa i **Hoppa över rader med fel** för att lämna dessa rader utanför och importera de övriga. Meddelandet talar om hur många rader som lästes in och hur många som lämnades utanför.

![Egenskapsvärden inklistrade från ett kalkylblad: gissade kolumner, radvis förhandsvisning, en rad med fel](shots/tables-properties.webp)

Lapin kommer ihåg, på den här datorn, hur du kopplade en tabells kolumner. Nästa tabell med samma rubriker, i valfri ordning, öppnas med samma koppling och enheter.

### Kopplingar i en fil

**Exportera tilldelning…** sparar kopplingen som en `.lapinmapping`-fil, och **Importera tilldelning…** tillämpar en sådan på tabellen i dialogrutan. Den matchar på rubrik, inte på kolumnnummer, så en kollegas fil med samma rubriker i en annan ordning kopplas på samma sätt som din, och endast de rubriker den hittar kopplas. En `.lapinmapping`-fil sparar även lagerkopplingen från **Konvertera lager…** ([Ritning och kommandoraden](drafting.md)); en koppling gjord för en annan tabell nekas med ett meddelande som talar om varför.

## Tabellerna

### Laster

En rad per last. **Värde** är den enda kolumn som måste finnas med.

| Kolumn | Vad den innehåller |
| --- | --- |
| **Typ** | *area*, *line* eller *point*, på valfritt språk. Utelämnas den läses den av från koordinaterna: en punkt är en punktlast, två en linjelast, en kontur en arealast. |
| **Lastfall** | Lastfallet med kod eller namn. Ett lastfall som projektet inte har skapas en gång för hela tabellen som permanent, variabelt eller exceptionellt enligt **Fallets verkan** (variabelt när kolumnen saknas). |
| **Våning** | Med namn. Utan kolumnen anges den av **Våning för varje rad**. |
| **x**, **y**, **x1**, **y1**, **x2**, **y2** | En punktlasts läge eller en linjelasts två ändpunkter, i meter som standard. |
| **Konturpunkter** | En arealasts hörn, skrivna *x y; x y; …* i en cell. |
| **Värde**, **Enhet** | Storleken, med sin enhet i cellen (*4.5 kN/m*), i rubriken eller i kolumnen **Enhet**. Ett negativt värde verkar åt motsatt håll. |
| **Riktning** | Riktningen lasten verkar i: nedåt (när tom), uppåt, +x, −x, +y eller −y. |
| **Höjd över våningen** | Lastens höjd över bjälklaget. |

![Laster från ett kalkylblad: enheten skriven på varje rad och en punktlast utan läge utelämnad](shots/tables-loads.webp)

### Lastfall

**Lastfall** (dess kod eller namn) är obligatoriskt. **Beskrivning**, **Verkan** (permanent, variabel eller exceptionell), **Källa** (egenvikt, komplettering, nyttig last, snö, vind, jordbävning eller användare) och **Användningskategori** är valfria. Ett lastfall som redan finns ändras; alla andra skapas.

### Egenskapsvärden

Fyller i eller ändrar parametrar på element. Den första kolumnen, **Element**, hittar dem via deras **GlobalId**, deras **beteckning** eller deras **namn** (varje element med det namnet). Varje annan kolumn är en parameter tagen från sin rubrik: välj **Som en egenskap** för den. En rubrik skriven *Pset_WallCommon.FireRating* (en uppsättning, en punkt, en egenskap) lägger värdet i den egenskapsuppsättningen, och varje annan rubrik blir en egen parameter vars typ (text, tal, ja eller nej) läses av från värdena. En kolumn kopplad till **Namn** byter namn på elementen. En rad vars element inte finns i modellen blir ett fel i förhandsvisningen.

De värden du importerar är de som [Egenskaper](interface.md) visar, och en formelparameter beräknas utifrån dem ([Parametrar beräknade med formler](interface.md)).

### Materialdata

Fyller i eller ändrar data för projektets material så som deras flik **Data** lagrar dem. **Material** hittar varje material via namn (oberoende av skiftläge och mellanslag), eller **Material-id** via dess id; **Beskrivning** och **Kategori** hör till materialet, och varje annan kolumn är en parameter: *Uppsättning.Namn* för en egenskapsuppsättning (*Pset_MaterialThermal.ThermalConductivity*), en ren rubrik för materialets egen, med enhet inom parentes konverterad (*E (GPa)*). **Rader utan sådant material** anger om sådana rader ska hoppas över eller skapa nya material. Förhandsvisningen räknar matchade, nya och överhoppade rader och visar vart varje kolumn går. **Exportera data…** i **Hantera → Material** skriver ut samma tabell att fylla i ([Material](materials.md)).

### Klassificeringsposter och koder

**Importera poster från tabell…** (i **Hantera → Projektinställningar… → Klassificeringar…**) hämtar ett systems tabell: en **Kod** och en **Titel**, en **Överordnad kod** för att bygga trädet samt **Klassificering** när filen innehåller flera system. **Klassificera element från tabell…** sätter dessa koder på element: ett **Element** (GlobalId, beteckning eller namn; även en typs namn), dess **Kod** samt **Klassificering**. När kolumnen saknas används det system som valts i dialogrutan.

## När något inte går att läsa in

Förhandsvisningen anger varför en rad misslyckas (en enhet Lapin inte känner igen, ett tal som inte är ett tal, en våning eller ett element som inte finns). Rätta cellen i filen och välj den igen, eller ändra kolumnens enhet i dialogrutan; **Hoppa över rader med fel** importerar resten. Om hela filen misslyckas att läsas in anger dialogrutan det under filvalet.
