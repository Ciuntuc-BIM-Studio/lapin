---
title: Trädgård och småbruk (experimentell)
order: 52.2
summary: Experimentellt. Odlingsbäddar, grödrader och fältskiften sådda med grödor som är vanliga i Rumänien, plasttunnlar och enkla växthus över dem, räknade och ritade i plan och i 3D. Vägledande värden, fritt och icke-kommersiellt.
---

> **Experimentellt.** Ett första steg i en större plan (kalender, sol och jord, grannväxter, vatten, skörd): dess värden och beteende kommer att ändras. Varje gröd- och växthusvärde är **vägledande**: kontrollera det för din plats, sort och leverantör, och ändra det vid behov. Ett växthus här är **inte en konstruktionsberäkning**: kontrollera stomme, förankring och täckning för vind- och snölast på din tomt. Erbjuds fritt och utan kommersiellt syfte.

Gruppen **Trädgård** på fliken **Tomt** ritar en trädgård eller ett småbruk på tomten: bäddar, rader och skiften sådda med grödor, samt plasttunnlar och växthus över dem. Lapin räknar plantor, areor och första skörd, samt växthusens bågar, folie, skivor och markspett, vid varje förfrågan utifrån det som är ritat.

![En trädgård: bäddar i zoner, en rad med tomater, ett majsfält och en plasttunnel fylld med bäddar](shots/garden-plan.webp)

## Bäddar, rader och skiften

- **Odlingsbädd** (GD): dess kontur, sådd i rader tvärs över den med den valda grödan.
- **Grödrad** (GW): en sträckning, en gröda längs den, en eller flera rader sida vid sida.
- **Fältskifte** (GF): en kontur sådd med en fältgröda (majs, potatis, vete).

Medan ett verktyg är aktivt visar Egenskaper den gröda det sår. En bädd sås i rader längs sin längsta kant, eller i den riktning du anger (**Radernas riktning**), ett halvt radavstånd in från kanterna, med så många plantor som får plats med grödans avstånd i raden och mellan raderna.

En bädd kan delas in i **zoner** sida vid sida: varje zon med sin gröda, sin andel av bäddens bredd och sitt eget avstånd eller grödans avstånd. **Upphöjd med** lyfter en upphöjd bädd (odlingslåda) så att jorden ritas under plantorna. **Planteringsdatum** ger den första skörden (datumet plus grödans dagar). **Frö** är bäddens placeringsvariant: samma frö odlar alltid bädden på samma sätt, medan ett annat flyttar plantorna en aning, dock aldrig antalet.

![En bädds zoner, dess plantor och dess första skörd](shots/garden-bed-properties.webp)

Plantorna står på terrängen (se [Tomten och dess data](site.md)), annars på våningen. Dra greppen på en bädds kontur för att ändra den; varje ändring är ett ångra-steg.

## Vad som räknas

Inget lagras i förväg: plantorna och arean för varje gröda, raderna och deras längd samt den första skörden beräknas varje gång de efterfrågas. De visas i Egenskaper, i mängderna (`Lapin_GardenQuantities`) och i **Trädgårdskalender** (Konstruktion → Förteckningar…): en rad per bädd och gröda, med summor.

## Grödbiblioteket

**Grödbibliotek** listar omkring sjuttiofyra grödor som är vanliga i Rumänien: grönsaker (majs, potatis, tomater, paprika, gurka, bönor, lök, vitlök, kål, morötter, persilja, dill, sallat, zucchini, pumpa, solros…), fältgrödor, kryddörter, blommor (tagetes, ringblommor, zinnia, petunia, rosor, tulpaner, lavendel…) och jordgubbar, var och en med sina engelska, rumänska och latinska namn, sin växtfamilj, höjd, utbredning, plant- och radavstånd, dagar till skörd, solbehov, frosttålighet och jord-pH.

![Grödbiblioteket](shots/garden-crop-library.webp)

Värdena är Lapins egen vägledande tabell, avrundad från allmän trädgårdspraxis. Ändra en gröda och klicka på **Spara i det här projektet**: projektet behåller sin egen kopia, som dess bäddar sedan använder; **Tillbaka till Lapins värden** hämtar tillbaka Lapins värden. Lägg till egna grödor och **Exportera…** eller **Importera…** projektets grödor som en fil för att föra över dem till ett annat projekt.

## Plasttunnlar och växthus

**Växthus** (GH) ritar en plasttunnel eller ett växthus av den valda typen: två punkter längs ena långsidan och sedan en tredje på den sida det står åt (dess bredd). Ett pulpetväxthus baksida är den ritade sidan. Medan verktyget är aktivt visar Egenskaper vilken typ det ritar och motorns förhandsgranskning av det.

Fyra sorter: en plasttunnel med rund båge (en halvcirkel, eller en halv ellips när pilhöjden inte är halva bredden), en plasttunnel med gotisk (spetsig) båge, ett sadelväxthus och ett pulpetväxthus. **Växthustyper** öppnar konfiguratorn: Lapins sex typer (en 6 × 20 m tunnel på 1,5 m, en 4 × 10 m elliptisk tunnel, en 8 × 30 m gotisk tunnel, ett 3 × 4 m växthus i kanalplast, ett 3,2 × 6 m växthus i glas och trä samt ett 2 × 4 m pulpetväxthus) och projektets egna, med motorns förhandsgranskning i plan, sektion och 3D.

![Växthuskonfiguratorn](shots/garden-greenhouse-types.webp)

En typ anger bredd, längd och höjd, ben eller sidoväggar, båg- eller ramavstånd, profiler (runt eller rektangulärt rör, trä), åsar och stagade fack, täckning (polyetenfolie i ett eller två skikt, polykarbonatskivor eller glasrutor), dörrar i vardera gaveln, upprullningsbara sidor och luckor/ventiler samt förankring (markspett, bottenram på spett, betongsula). Det ritade växthuset behåller sin egen längd och bredd; dess grepp flyttar dess ändar och sidor, och **Rotera** eller dess **Rotation** vrider det.

En bädd vars mitt ligger under ett växthus är **skyddad**. **Fyll med bäddar** lägger ut bäddar längs växthuset med gångar emellan, i ett steg.

![En plasttunnels mängder](shots/garden-greenhouse-properties.webp)

Det som ett växthus mäter, vägledande: dess bågar eller ramar, delarna per roll och profil med längd och vikt, folien (dess bredd över bågen inklusive nedgrävning, rullen som ska beställas, dess area med överlapp och gavlar) eller skivorna varje yta kapas i och de standardark de kommer från, dörrar, ventiler och spett, täckt area, luftvolym samt bäddarna under det. I Egenskaper, i `Lapin_GreenhouseQuantities`, samt i **Växthusförteckning** och **Växthusdelar**.

## I 3D

Plantorna ritas en och en, annars som radremsor, annars som ett block per zon för ett stort fält. I den realistiska vyn växer grönsaksrader, majs och blommor upp som detaljerade plantor. Ett växthus visar sina ramar, sina dörrar och ventiler samt sin genomskinliga täckning.

![Trädgården i 3D](shots/garden-3d.webp)

## I IFC

En bädd är ett `IfcGeographicElement` (VEGETATION), precis som planteringar. Ett växthus är en `IfcElementAssembly` (Polytunnel, Gothic polytunnel, Gable greenhouse, Lean-to greenhouse) bestående av sina delar, täckningar eller skivor, dörrar, fönster (ventiler), markförankringar och grund; varje del behåller sitt GlobalId när växthusets värden ändras.

## Tillägget Trädgård

Trädgård erbjöds först som tillägget *Trädgård och småbruk (experimentell)*. Lapin har det nu inbyggt: projekt som skapats med tillägget öppnas oförändrade, och om tillägget är installerat lämnas det avstängt vid start (**Tillägg** berättar varför). Avinstallera det där.
