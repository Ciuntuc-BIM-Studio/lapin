---
title: IDS-kontroller
order: 127
summary: Kontrollér modellen op mod en IDS-fil (buildingSMART IDS 1.0), de informationskrav en bygherre eller en BIM-manager udleverer; se hvad der fejler og hvor, lav fejlene om til bemærkninger, eksportér en rapport, og lad kontrollerne køre, før en udgivelse sendes til CDE-serveren.
---

En **IDS** (Information Delivery Specification) er en lille fil, `.ids`, der siger, hvad en model skal indeholde: hvilke klasser og typer, hvilke attributter, egenskabssæt og værdier, klassifikationer, materialer, og hvad der er en del af hvad. Bygherrer og BIM-managere skriver dem i en hvilken som helst IDS-editor; Lapin læser IDS 1.0, buildingSMART-standarden, og kontrollerer modellen op mod den.

Lapin kontrollerer modellen, **som dens IFC-eksport skriver den**: det, et andet værktøj vil finde i den IFC, du afleverer. Lapins egne egenskabssæt (`Lapin_Intent`, `Lapin_Parameters`, dine egne sæt), typerne, lagsættene og deres materialer, de klassifikationer du har tildelt, og etagerne kan alle efterspørges.

## Tilføjelse af en IDS-fil

Åbn **Administrer → IDS…** og klik på **Tilføj IDS-fil…**. Filen gemmes i projektet, så den følger med `.lapin`-filen og med gemninger til en CDE-server. Tilføjer du den igen (en nyere udgave med samme filnavn), erstatter den den gamle; papirkurvsknappen fjerner den. Hvert trin kan fortrydes.

En fil, der ikke er IDS 1.0, afvises med hvert problem og dets linje: en ukendt IFC-version, en egenskab med en værdi men ingen datatype, et valgfrit krav uden noget at kontrollere, en værdi der ikke er et tal, hvor der kræves et tal, eller et mønster der ikke kan læses.

## Kørsel af kontrollen

Klik på **Kør kontrollen**. Hver specifikation i hver fil viser:

- **Opfyldt**, **Fejler** eller **Sprunget over** (skrevet til en anden IFC-version end modellens);
- hvor mange elementer den gælder for, og hvor mange der består. En *påkrævet* specifikation fejler, når intet i modellen er det, den gælder for; en *forbudt* fejler, når noget er det.

![IDS: specifikationerne med deres resultat, en fejlet åbnet](shots/ids-results.webp)

Klik på en specifikation for at åbne den: dens beskrivelse, dens vejledning, dens krav og hver fejl med elementet, hvad det har, og hvad der kræves (for eksempel *no Office_Data.Code — Office_Data.Code*). Klik på en fejl for at markere elementet og se det i 3D; **Vælg de elementer, der fejler** vælger dem alle. En stor model viser de første fejl; **Flere** henter resten.

Kontrollen læser værdierne, som IDS siger: tekster nøjagtigt, tal i meter, kvadratmeter og kubikmeter uanset hvilke enheder modellen bruger, inden for en milliontedel; **true** og **false** for ja og nej. Den ændrer intet i modellen.

## Bemærkninger og rapporten

**Lav bemærkninger** opretter én bemærkning (et BCF-emne) for hver fejlet specifikation, med dens fejlede elementer valgt og fejlene i beskrivelsen, i ét fortryd-trin. Kører du kontrollen igen og laver bemærkningerne igen, opdateres de samme bemærkninger i stedet for at oprette nye. På et projekt, der ligger på en CDE-server, sendes bemærkningerne til serveren med **Synkroniser problemer**, med det samme når du er logget ind.

**Rapport (XLSX)** skriver en projektmappe: et sammendrag, hver specifikation og hver fejl med dens GlobalId.

## Før en udgivelse sendes til CDE-serveren

Når projektet har IDS-filer, kører **Administrer → Udgivelse… → På CDE-serveren** dem før **Indsend til godkendelse** og viser, hvad der fejler. Når projektets indstilling er slået til (**En fejlet specifikation stopper indsendelsen**, under Administrer → IDS…), venter indsendelsen, indtil fejlene er rettet, eller indtil du sætter flueben ved **Indsend trods IDS-fejl** og skriver hvorfor: noten følger med indsendelsen, så godkenderen læser den. Det samme gælder **Lav udgivelses-tagget nu**. **Kør før Send til godkendelse** slår kontrollen fra for projektet.

Under **Filer → Samarbejd → Samarbejd… → Udgivelse** er fanen **IDS** det samme panel.

## IDS-filer på CDE-serveren

En CDE-server kan have sine egne IDS-filer til et projekt og kontrollere hver indsendelses model op mod dem, så godkendelsen tæller det, den finder: se [IDS på serveren](cde-server.md#ids-pa-serveren). **Kontrollér på serveren**, under Administrer → Udgivelse… → På CDE-serveren, kører dem på det commit, der lige blev gemt, før du sender. De filer, der ligger i projektet (dette panel), og dem på serveren er adskilte og kopieres kun imellem dem, når du beder om det: **Hent serverens IDS-filer ind i dette projekt** (i dette panel, for redaktører og ejere, når projektets server tilbyder IDS) viser serverens filer, hver som **Ny**, **Ens** eller **Ændret** (en fil med det navn her med andet indhold); sæt flueben ved dem, du vil have, og klik på **Kopiér de afkrydsede filer**. At erstatte en ændret fil bekræftes først, og de kommer alle ind i ét fortryd-trin. Den anden vej bruger ejere **Læg dette projekts IDS-filer på serveren** under Udgivelse → IDS på serveren.

## Hvad IDS 1.0 ikke kontrollerer

IDS 1.0 læser ingen geometri, ingen kollisioner og ingen beregninger: brug til det [Kollisionsdetektion](clash.md) og [kontrollerne før en udgivelse](cde.md). IFC2X3's kobling af forekomstklasser til typer anvendes ikke (Lapin skriver IFC4).
