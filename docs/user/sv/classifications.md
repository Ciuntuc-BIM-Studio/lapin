---
title: Klassificeringar och parametrar
order: 91
summary: Uniclass, OmniClass, CCI eller kontorets egna koder på element och typer, nyckelord, parametrar definierade en gång för hela projektet och hur de når IFC och etiketterna.
---

En klassificering ger varje element en kod från ett system som ditt kontor eller land använder: Uniclass `Ss_25_10`, ett OmniClass-nummer, en CCI-kod eller ett eget nyckelord. **Hantera → Projektinställningar… → Klassificeringar…** innehåller systemen och projektets delade parametrar.

![Hantera → Projektinställningar… → Klassificeringar](shots/classifications-dialog.webp)

> Lapin levereras **utan något klassificeringssystem**: deras licenser är dina. Du tar in ett system från en tabell du har, eller startar ett eget.

## System

Fliken **System** listar projektets klassificeringar, var och en med sitt antal poster och hur många element och typer som använder den.

1. **Ny** skapar ett tomt system. Namnge det och fyll i dess **Källa** (vems det är: utgivaren, kontoret) och dess **Utgåva**.
2. **Importera poster från tabell…** läser en CSV- eller Excel-fil, eller inklistrade celler: en kod, en titel och koden för överordnad post. Se *Importera tabell…* för hur kolumner matchas, förhandsgranskas och importeras.
3. Trädet visar posterna; **Hitta en kod eller en titel** söker i det.
4. **Klassificera element från tabell…** ger koder till många element på en gång: en tabell med element (efter GlobalId, märke eller namn) och deras koder i detta system.
5. **Exportera CSV…** skriver tillbaka systemet som en CSV-fil som Lapin kan läsa in igen. **Ta bort** tar bort ett system tillsammans med dess koder (det frågar och anger hur många element och typer som förlorar sina koder).

## Koder på element och typer

Markera ett element: **Egenskaper → Klassificering** har **Klassificera…**. Välj ett system, sök i dess träd efter koden och klicka på den. Varje system har en kod på ett element; **×** bredvid den tar bort koden. Flera markerade element av samma slag tar emot koden tillsammans.

En typs kod tillhör typen: elementen av typen bär den om de inte har en egen kod.

![Gruppen Klassificering i Egenskaper](shots/classification-properties.webp)

### Nyckelord

Ett system behöver inte komma från en utgivare. När du söker efter en kod som saknas i systemet lägger **Använd ”…” som ny kod** till den i systemet som en egen post, med den titel du skriver efter koden (`K12 Brandfogad anslutning`). Kontorets nyckelord växer allt eftersom du använder dem.

## I etiketter

En etikett, en förteckning eller en text läser koden: `{classification.code}` och `{classification.title}` skriver den första koden elementet har, och `{classification.Uniclass}` skriver koden från systemet med det namnet.

## IFC

Klassificeringar exporteras till IFC så som IFC självt lagrar dem: varje system som en `IfcClassification`, och varje kod som en `IfcClassificationReference` kopplad till de element och typer som bär den (med överordnade referenser nästlade). När Lapin öppnar en IFC-fil med sådana blir varje klassificering ett system i projektet och varje referens en av dess poster, lagd på de element och typer den hör till. En Lapin-modell behåller sina koder genom IFC och tillbaka.

## Delade parametrar

Fliken **Delade parametrar** håller projektets parameterdefinitioner, så att en parameter betyder samma sak överallt: etiketter, förteckningar och typer hittar den via dess namn.

En definition har ett **Namn**, ett **Slag** (text, tal, längd, area, vinkel, boolesk eller val), den **Egenskapsuppsättning** den hamnar i i IFC (tom: `Lapin_Parameters`; en egen uppsättning börjar aldrig med `Pset_`, som IFC reserverar för sina egna), dess **Val** för en valparameter (åtskilda med kommatecken) samt en **Beskrivning**. **Ny** öppnar formuläret, **Lägg till** eller **Spara** behåller den och ett klick på ett namn redigerar den. Tar du bort en definition lämnas parametrar som redan finns på element som de är.

En parameter du lägger till i Egenskaper med samma namn som en definition får dess slag och uppsättning. **Exportera .lapinparams…** och **Importera .lapinparams…** för över definitionerna till ett annat projekt.

![Delade parametrar](shots/classifications-params.webp)
