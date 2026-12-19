---
title: Nedhængte lofter
order: 41
summary: Hæng et nedhængt loft under dækket i et rum, vælg mellem skinnesystem med plader eller gennemgående gipsplade, sæt lysarmaturer og luftarmaturer i felterne, og tæl dem op.
---

Et nedhængt loft hænger under dækket ovenover i en højde, du selv angiver. Det tegnes over et omrids eller over et rum, og dets **type** afgør, hvordan det er bygget op: loftplader lagt i et synligt skinnesystem eller en gennemgående gipsplade. Lysarmaturer og luftarmaturer placeres i skinnesystemets felter, og mængdeudtrækket tæller dem med.

## At tegne et loft

Værktøjerne findes under **Interiør → Loft**:

- **Loft** (<kbd>CG</kbd>) tegner et loft over et omrids: klik på hjørnerne, og klik derefter på det første igen, eller tryk på <kbd>Enter</kbd>.
- **Loft i et rum** udfylder det rum, du klikker i, og følger rummets nuværende omrids mellem væggenes flader: en rumadskillelseslinje afgrænser det ligesom en væg, så et loft, der klikkes i ét af to rum adskilt af en linje, kun dækker det pågældende rum. Der skal være et rum på stedet ([Rum og rumfarver](rooms.md)); hvis der ikke er noget, giver Lapin besked.

Mens et af værktøjerne er aktivt, viser egenskabspanelet **Nyt element** med den lofttype, der skal lægges, så du kan vælge den før klikket. Loftet placeres på det aktive niveau og hænger, som typen bestemmer: som standard lige under dækket ovenover (typens **Plenumdybde** under det), eller 2700 mm over niveauet, hvor der ikke er noget dæk ovenover. Markér loftet, så viser dets egenskaber dets **Lofttype** og dets **Højde** over niveauet; begge kan ændres dér, og grebene på hjørnerne ændrer omridset.

**Målt fra.** Et loft placeret i et rum kan måles fra rummets færdige gulv i stedet for niveauet: **rummets færdige gulv** i dets egenskaber. Dets højde er så over rummets gulv, ligesom **Højde** for en rumoverflades vægge er, så når et rum hæves med sin **Bundforskydning**, måles begge fra det samme gulv.

Et rum kan bruge sit nedhængte loft som sit loft (dets færdige loftshøjde, dets volumen og væggenes overflade op til loftet): sæt rummets **Loft** til **det nedhængte loft** ([Rum og rumfarver](rooms.md#a-rooms-properties)).

**At flytte eller dreje skinnesystemet.** Skinnesystemet starter som standard et halvt felt fra midten af omridset, så de tilskårne plader langs kanterne bliver lige brede. For at lægge det et andet sted uden at ændre omridset skal du markere loftet: på en plan sidder der et greb i skinnesystemets origo (et hjørne af dets felter) og et andet ét felt henne langs skinnesystemet. Træk i det første, og skinnesystemet flytter med; træk i det andet rundt om det første, og skinnesystemet drejer om det. Egenskaberne rummer det samme som tal: **Origo X for skinnesystem**, **Origo Y for skinnesystem** og **Drejning af skinnesystem** (grader, oven i typens rotation); **Centrér skinnesystem** sætter origo tilbage til standarden, og **Skinnesystem som typen drejer det** nulstiller dets egen drejning. Hver ændring er ét fortrydelsestrin, og lysarmaturerne og luftarmaturerne bliver i deres felter.

![Et lofts skinnesystem flyttet med sit origogreb, mens omridset er uændret](shots/ceiling-grid-origin.webp)

Et loft følger intet, når det først er tegnet: hvis du flytter en væg, skal du også flytte loftets hjørner.

## Lofttyper

**Interiør → Lofttyper** (eller **Lofttyper…** i et lofts egenskaber) lister projektets typer til venstre med antallet af lofter, der bruger hver type. Vælg en for at redigere den, eller start fra **Nyt kassetteloft** eller **Nyt gipsloft**. **Gem type** ændrer alle lofter af typen på én gang; **Placér med den** får værktøjerne til at lægge den fremover. Et projekt får sin første type, et kassetteloft, når du tegner det første loft.

![Dialogen Lofttyper: plade, skinnesystem og ophæng for et kassetteloft](shots/ceilings-types.webp)

**System** vælger, hvordan loftet er bygget op:

- **Plader i synligt skinnesystem.** Standarden, **Kassetteloft 600×600**: nedlagte plader på et skinnesystem af T-profiler.
  - **Pladebredde** og **Pladelængde** (600 × 600), **Tykkelse** (15 mm), pladens **Materiale** og **Farve**.
  - **Skinnesystem**: **Synlig bredde** (24 mm) og **Højde** (38 mm) for T-profilerne, en **Rotation (°)** for hele skinnesystemet, **Materiale for skinnesystem** og **Farve for skinnesystem**. T-profilerne løber på begge leder ved hver feltlinje med et vinkelprofil langs loftets kant.
  - **Ophæng op til konstruktion**, ved **Afstand mellem ophæng** (1200 mm): stænger fra T-profilerne op til etagens top.
- **Gipsplade, gennemgående.** Standarden, **Gipsloft**, er én plade med loftets omrids, 12,5 mm tyk, uden skinnesystem og uden ophæng. Dets modulbredde og -længde danner stadig de felter, som armaturerne bruger.
  - Dets **Tykkelse** går op til 1000 mm (før stoppede den ved 100 mm), så en tyk plade eller kraftig isolering kan rummes i ét loft.
  - **Lag** giver det en lagopbygning i stedet for en enkelt plade: f.eks. isolering over pladen. Lagene listes oppefra og ned, hvor det sidste er loftets underside, hver med sit **Materiale**, **Tykkelse**, **Kerne** (det lag, der bærer loftet, som standard pladen) og **Kategori**; **Lag** tilføjer et øverst, pilene flytter et lag, og skraldespanden fjerner et. **I alt** er loftets tykkelse, op til 1000 mm. Hvert lag er sit eget legeme i 3D, skåret og skraveret efter sit materiale i snit og målt særskilt (areal og volumen) i skemaer og mængdeudtræk; IFC bærer typens lagsæt og hvert lofts brug af det. Fjern fluebenet ved **Lag** for at vende tilbage til én enkelt plade.

**Placeret** bestemmer, hvor et nyt loft af typen hænger, når du placerer det: **Under dækket ovenover**, med oversiden en **Plenumdybde** under dækkets underside (0: lige under det), ellers i **Højde uden dæk ovenover** (2700) over niveauet; eller **Over færdigt gulv**, i sin **Højde over færdigt gulv**, målt fra gulvet i det rum, det placeres i. Et loft beholder sin højde, når det først er placeret: ændr den i dets egenskaber.

**I felterne** vælger farverne på lysarmaturerne og luftarmaturerne.

Skinnesystemet er centreret på loftet, så de plader, der skæres til ved kanterne, bliver lige store på begge sider. Drejer du skinnesystemet med dets **Rotation (°)**, drejer felterne om loftets midte.

## Lysarmaturer og luftarmaturer

**Lysarmatur** og **Luftarmatur**, ved siden af loftværktøjerne, sætter ét i det felt, du klikker i. Et armatur fylder et helt felt: loftpladen dér viger pladsen, et lysarmatur udfylder det, og et luftarmatur er en plade med sin firkantede studs. Et felt, som loftets kant skærer over, kan ikke tage et armatur (Lapin giver besked). Klikker du med det andet værktøj på et felt, der allerede har et armatur, skifter det til det nye.

For at fylde et loft på én gang skal du markere det og under **Fordeling** i dets egenskaber sætte **Hvert** *n*-te **felt** og trykke på **Lysarmaturer** eller **Luftarmaturer**. Hver knap sætter ét armatur af sin slags i hvert *n*-te hele felt i begge retninger og erstatter dem af samme slags, der var lagt før. Lysarmaturerne starter ét felt inde fra hjørnet og luftarmaturerne i hjørnet, så med samme *n* havner de i forskellige felter. **Ryd** fjerner alle armaturerne.

Egenskabspanelet tæller lysarmaturerne og luftarmaturerne op.

![Et lofts egenskaber: type, højde og armaturer](shots/ceiling-properties.webp)

![Kassettelofter med lysarmaturer og luftarmaturer i 3D](shots/ceilings-3d.webp)

Set nedefra i 3D: et kassetteloft på 600 × 1200 med et lysarmatur og et luftarmatur i hvert tredje felt samt et gipsloft med lysarmaturer i naborummet:

![Et kassetteloft set nedefra med lysarmaturer og luftarmaturer](shots/ceilings-grid-3d.webp)

## På planer

På en plan tegnes et loft som omridset af det, der ligger over snittet, ligesom andre overliggende elementer, hvis visningens stil viser overliggende dele (**Vis → Visningsindstillinger**). For at se lofterne nedefra skal du sætte planens **Set fra** til **nedefra (loftsplan)** under **Vis → Visningsindstillinger**: en reflekteret loftsplan. Se [Visninger](views.md).

**At markere et loft på en plan.** På en loftsplan markerer et klik hvor som helst inde i et lofts omrids selve loftet, ikke kun dets kant: det, der skæres eller tegnes over det (en væg, en søjle, et lysarmaturs symbol), tages først, og et rums areal eller gulvdækket under det kommer efter loftet. På en grundplan er loftets areal det sidste, et klik rammer, så et klik i et rum markerer rummet; for at vælge loftet dér skal du trykke på <kbd>Tab</kbd> med markøren over det (den fremhæver næste element under markøren, <kbd>Shift</kbd> <kbd>Tab</kbd> det forrige, og et klik vælger det fremhævede: se [Brugerfladen og genveje](interface.md)).

![Lofterne på en reflekteret loftsplan](shots/ceilings-plan.webp)

## Mængder og IFC

Markér et loft, så viser **Mængder**:

- **bruttoareal** og **nettoareal** (omridsets) samt tykkelsen, som IFC's beklædningsmængder;
- **omkreds**;
- **hele plader** (et kassettelofts hele felter minus dem, et armatur optager; tilskårne plader tælles ikke med);
- **lysarmaturer** og **luftarmaturer**.

**Udførelse → Mængdeudtræk** lægger lofterne sammen efter type, og overslaget sorterer dem under overflader ([Skemaer](schedules.md), [Overslag](cost.md)).

I IFC er et loft en **IfcCovering** med foruddefineret type **CEILING**, af en **IfcCoveringType** (dets lofttype), med dets plader, skinnesystem, ophæng, lysarmaturer og luftarmaturer som beklædningens form. Armaturerne er ikke særskilte IFC-elementer.

Et rums **loftsoverflade** ([Rum og rumfarver](rooms.md)) er noget andet: lag beklædt direkte under dækket. Et nedhængt loft bruges til et ophængt system med armaturer; brug rumoverfladen, når en belægning er det hele.
