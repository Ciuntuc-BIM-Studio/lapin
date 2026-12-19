---
title: Klassifikationer og parametre
order: 91
summary: Uniclass, OmniClass, CCI eller tegnestuens egne koder på elementer og typer, nøglebemærkninger, parametre defineret én gang for hele projektet, og hvordan de når frem til IFC og mærker.
---

En klassifikation giver hvert element en kode fra et system, din tegnestue eller dit land bruger: Uniclass `Ss_25_10`, et OmniClass-nummer, en CCI-kode eller en af dine egne nøglebemærkninger. **Manage → Projektindstillinger… → Klassifikationer…** rummer systemerne og projektets delte parametre.

![Manage → Projektindstillinger… → Klassifikationer](shots/classifications-dialog.webp)

> Lapin leverer **intet klassifikationssystem**: deres licenser er dine egne. Du henter et system ind fra en tabel, du ligger inde med, eller opretter dit eget.

## Systemer

Fanen **Systemer** lister projektets klassifikationer med antallet af poster og hvor mange elementer og typer der bruger hver enkelt.

1. **Ny** opretter et tomt system. Giv det et navn, og udfyld dets **Kilde** (hvem der står bag det: udgiveren, tegnestuen) og dets **Udgave**.
2. **Importér poster fra tabel…** indlæser en CSV- eller Excel-fil eller indsatte celler: en kode, en titel og koden på det overordnede punkt. Se *Importér tabel…* for, hvordan kolonner matches, forhåndsvises og importeres.
3. Træet viser posterne; **Find en kode eller en titel** søger i det.
4. **Klassificér elementer fra tabel…** giver koder til mange elementer på én gang: en tabel over elementer (efter GlobalId, mærke eller navn) og deres koder i dette system.
5. **Eksportér CSV…** skriver systemet ud igen som en CSV, som Lapin kan læse igen. **Slet** fjerner et system sammen med dets koder (den spørger først og fortæller, hvor mange elementer og typer der mister deres).

## Koder på elementer og typer

Markér et element: **Egenskaber → Klassifikation** har **Klassificér…**. Vælg et system, søg i træet efter koden, og klik på den. Hvert system har én kode på et element; **×** ved siden af fjerner koden. Flere markerede elementer af samme slags tager den sammen.

En types kode tilhører typen: elementerne af den type bærer den videre, medmindre de har fået deres egen kode.

![Gruppen Klassifikation i Egenskaber](shots/classification-properties.webp)

### Nøglebemærkninger

Et system behøver ikke komme fra en udgiver. Når du søger efter en kode, som systemet mangler, tilføjer **Brug “…” som en ny kode** den til systemet som en post af din egen, med den titel du skriver efter koden (`K12 Brandhæmmende fuge`). Tegnestuens nøglebemærkninger vokser, efterhånden som du bruger dem.

## I mærker

Et mærke, et skema eller en tekst læser koden: `{classification.code}` og `{classification.title}` skriver den første kode, elementet har, og `{classification.Uniclass}` skriver koden fra systemet med det navn.

## IFC

Klassifikationer kommer med ud i IFC, sådan som IFC selv gemmer dem: hvert system som en `IfcClassification` og hver kode som en `IfcClassificationReference` knyttet til de elementer og typer, der bærer den (med de overordnede referencer indlejret). Når Lapin åbner en IFC-fil med dem, bliver hver klassifikation til et system i projektet og hver reference til en af dets poster, sat på de elementer og typer, den er knyttet til. En Lapin-model beholder sine koder gennem IFC og tilbage igen.

## Delte parametre

Fanen **Delte parametre** gemmer projektets parameterdefinitioner, så en parameter betyder det samme overalt: mærker, skemaer og typer finder den ved dens navn.

En definition har et **Navn**, en **Type** (tekst, tal, længde, areal, vinkel, boolesk eller valg), det **Egenskabssæt**, den sendes til i IFC (tomt: `Lapin_Parameters`; et sæt af dine egne må aldrig starte med `Pset_`, som IFC forbeholder sine egne), dens **Valgmuligheder** for en valgparameter (adskilt af kommaer) samt en **Beskrivelse**. **Ny** åbner formularen, **Tilføj** eller **Gem** beholder den, og et klik på et navn redigerer den. Hvis du fjerner en definition, forbliver de parametre, der allerede er sat på elementer, som de er.

En parameter, du tilføjer i Egenskaber med samme navn som en definition, overtager dens type og dens sæt. **Eksportér .lapinparams…** og **Importér .lapinparams…** fører definitionerne med over i et andet projekt.

![Delte parametre](shots/classifications-params.webp)
