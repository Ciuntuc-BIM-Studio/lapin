---
title: Importér tabeller
order: 111
summary: Hent laster, lasttilfælde, egenskabsværdier og klassifikationskoder ind fra et regneark eller fra celler, du indsætter, med kolonnerne gættet, enhederne aflæst, forhåndsvisning række for række og ét trin til at fortryde.
---

Et regneark er ofte der, hvor dataene allerede ligger: lasterne fra en konstruktionsingeniørs beregning, brandklasserne fra et dørskema, et klassifikationssystem. **Administrer → Dokumenter → Importér tabel…** indlæser en CSV- eller Excel-fil (eller celler kopieret fra et regneark) i det, Lapin gemmer: laster, lasttilfælde, parametre på elementer, klassifikationspunkter og -koder. Intet ændres, før du trykker på **Importér**, og hele importen er ét fortryd-trin.

![Fanen Administrer, med Importér tabel… og Importér egenskabsværdier… i gruppen Dokumenter](shots/tables-ribbon.webp)

Den samme dialog åbner, allerede på sin tabel, derfra hvor dataene hører hjemme:

- **Importér egenskabsværdier…**, ved siden af **Importér tabel…**, og i **Skemaer…** nederst i dialogen.
- **Importér materialedata…**, ved siden af dem, og **Importér data…** i **Administrer → Materialer** ([Materialer](materials.md)).
- **Importér belastninger…** og **Importér lasttilfælde…** i gruppen **Belastninger** på fanen **Konstruktion**, og i dialogen **Belastninger** ([Belastninger](loads.md)).
- **Importér poster fra tabel…** og **Klassificér elementer fra tabel…** i **Administrer → Projektindstillinger… → Klassifikationer…**, for det klassifikationssystem du har valgt der.

## Trinene

1. **Tabel** siger, hvad filen er. Vælg den, medmindre det værktøj, du kom fra, har valgt den. **Download skabelon** gemmer en CSV med den tabels kolonner og nogle få eksempelrækker til at udfylde og importere.
2. **Vælg en CSV- eller Excel-fil…**, eller indsæt celler kopieret fra et regneark, med overskrifterne først, i **Eller indsæt** og tryk på **Brug de indsatte celler**. Excels semikoloner og decimalkommaer læses også; et tal må gerne have tusindtal grupperet.
3. De første rækker i filen vises. **Overskriftsrække** siger, hvilken række der rummer overskrifterne, når filen starter med en titel eller tomme linjer.
4. Lapin **gætter, hvad hver kolonne er** ud fra dens overskrift på engelsk, rumænsk, tysk, fransk og andre sprog (*Value*, *Valoare*, *Wert*, *Q*, *Load case*, *Caz*…). Under hver overskrift er en liste: ændr det, der er forkert, eller vælg **(udelad)** for en kolonne, du ikke har brug for. En kolonne kan kun gives én betydning, så hvis du vælger den til en anden kolonne, tages den fra den første. En påkrævet kolonne er markeret med en stjerne, og **Mangler at blive tilknyttet** lister dem, ingen kolonne har endnu.
5. Hvor en kolonne rummer et tal, giver en anden liste dens **enhed**. Lad den stå på **(enhed fra overskriften eller rækken)**, så læser Lapin enheden, hvor filen skriver den: i selve cellen (*4.5 kN/m*, *250 mm*), i en kolonne **Unit** på hver række (*kN/m*, *kPa*) eller i overskriften (*Width (cm)*). En enhed skrevet i cellen vinder over rækkens **Unit** og overskriftens. Længder kan være i m, cm, mm, ft eller in; kræfter i kN, N, daN, kgf, tf eller kip, pr. meter eller pr. kvadratmeter (kN/m², kPa, psf…).
6. Det, filen mangler, og som tabellen behøver, spørger dialogen om: en **Etage for hver række**, når lasterne ikke har nogen etagekolonne.
7. **Forhåndsvisningen** tæller de rækker, der er klar, og dem **med fejl**, og lister hver række i ord, *Linjelast 4,5 kN/m … på Stueetage*, eller hvorfor den ikke kan læses. Den følger hver ændring, du laver i kolonnerne.
8. **Importér** udfører det. En række med fejl stopper importen, så intet bliver gjort halvt; sæt flueben ved **Spring rækker med fejl over** for at udelade de rækker og importere de andre. Meddelelsen fortæller, hvor mange rækker der kom ind, og hvor mange der blev udeladt.

![Egenskabsværdier indsat fra et regneark: kolonnerne gættet, forhåndsvisningen række for række, én række med en fejl](shots/tables-properties.webp)

Lapin husker på denne computer, hvordan du knyttede en tabels kolonner. Næste tabel med de samme overskrifter, i vilkårlig rækkefølge, kommer med den samme tilknytning og de samme enheder.

### Tilknytninger i en fil

**Eksportér tilknytning…** gemmer tilknytningen som en `.lapinmapping`-fil, og **Importér tilknytning…** anvender én på tabellen i dialogen. Den matcher på overskrift, ikke på kolonnenummer, så en kollegas fil med de samme overskrifter i en anden rækkefølge knyttes som din, og kun de overskrifter, den finder, knyttes. En `.lapinmapping`-fil gemmer også lagoversættelsen fra **Konvertér lag…** ([Tegning](drafting.md)); en tilknytning lavet til en anden tabel afvises med en sætning, der siger det.

## Tabellerne

### Laster

Én række pr. last. **Værdi** er den eneste kolonne, der skal være der.

| Kolonne | Hvad den indeholder |
| --- | --- |
| **Art** | *area*, *line* eller *point*, på ethvert sprog. Udeladt aflæses den fra koordinaterne: ét punkt er en punktlast, to en linjelast, et omrids en fladelast. |
| **Lasttilfælde** | Tilfældet ved kode eller navn. Et tilfælde, projektet ikke har, oprettes én gang for hele tabellen som permanent, variabel eller ulykke efter **Lasttilfældets påvirkning** (variabel, når kolonnen mangler). |
| **Etage** | Ved navn. Uden kolonnen giver **Etage for hver række** den. |
| **x**, **y**, **x1**, **y1**, **x2**, **y2** | En punktlasts placering, eller en linjelasts to ender, som standard i meter. |
| **Konturpunkter** | En fladelasts hjørner, skrevet *x y; x y; …* i én celle. |
| **Værdi**, **Enhed** | Størrelsen, med sin enhed i cellen (*4.5 kN/m*), i overskriften eller i kolonnen **Unit**. En negativ værdi virker den modsatte vej. |
| **Retning** | Den retning, lasten virker i: nedad (når tom), opad, +x, −x, +y eller −y. |
| **Højde over etagen** | Lastens højde over gulvet. |

![Laster fra et regneark: enheden skrevet på hver række, og en punktlast uden placering udeladt](shots/tables-loads.webp)

### Lasttilfælde

**Lasttilfælde** (dets kode eller navn) er påkrævet. **Beskrivelse**, **Påvirkning** (permanent, variabel eller ulykke), **Kilde** (egenvægt, færdiggørelse, nyttelast, sne, vind, jordskælv eller brugerdefineret) og **Anvendelseskategori** er valgfrie. Et tilfælde, der findes, ændres; alle andre oprettes.

### Egenskabsværdier

Udfylder eller ændrer parametre på elementer. Den første kolonne, **Element**, finder dem ved deres **GlobalId**, deres **mærke** eller deres **navn** (hvert element med det navn). Hver anden kolonne er en parameter, taget ved sin overskrift: vælg **Som egenskab** for den. En overskrift skrevet *Pset_WallCommon.FireRating* (et sæt, et punktum, en egenskab) lægger værdien i det egenskabssæt, og enhver anden overskrift er en egen parameter, hvis art (tekst, tal, ja eller nej) aflæses fra værdierne. En kolonne knyttet til **Navn** omdøber elementerne. En række, hvis element ikke findes i modellen, er en fejl i forhåndsvisningen.

De værdier, du importerer, er dem, [Egenskaber](interface.md) viser, og en formelparameter beregnes ud fra dem ([Parametre beregnet med formler](interface.md)).

### Materialedata

Udfylder eller ændrer dataene for projektets materialer, som deres fane **Data** indeholder dem. **Materiale** finder hvert ved navn (uanset store/små bogstaver og mellemrum), eller **Materiale-id** ved dets id; **Beskrivelse** og **Kategori** er deres, og hver anden kolonne er en parameter: *Sæt.Navn* til et egenskabssæt (*Pset_MaterialThermal.ThermalConductivity*), en ren overskrift til materialets egen, en enhed i parentes omregnet (*E (GPa)*). **Rækker uden et sådant materiale** siger, om disse rækker springes over eller opretter nye materialer. Forhåndsvisningen tæller de matchede, nye og oversprungne rækker og siger, hvor hver kolonne lander. **Eksportér data…** i **Administrer → Materialer** skriver den samme tabel til at udfylde ([Materialer](materials.md)).

### Klassifikationspunkter og -koder

**Importér poster fra tabel…** (i **Administrer → Projektindstillinger… → Klassifikationer…**) henter et systems tabel: en **Kode** og en **Titel**, en **Overordnet kode** til at bygge træet, og **Klassifikation**-systemet, når filen rummer flere. **Klassificér elementer fra tabel…** sætter disse koder på elementer: et **Element** (GlobalId, mærke eller navn; også en types navn), dets **Kode** og **Klassifikationen**. Når kolonnen mangler, bruges det system, der er valgt i dialogen.

## Når noget ikke kan læses

Forhåndsvisningen siger, hvorfor en række fejler (en enhed, Lapin ikke kender, et tal, der ikke er et tal, en etage eller et element, der ikke findes). Ret cellen i filen og vælg den igen, eller ændr kolonnens enhed i dialogen; **Spring rækker med fejl over** importerer resten. Hvis hele filen ikke kan læses, siger dialogen det under valget af fil.
