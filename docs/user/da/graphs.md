---
title: Visuelle grafer
order: 128
summary: Forbind noder til en opskrift — tal, lister, punkter og værktøjernes egne kommandoer — se, hvad den vil lave som et spøgelsesbillede, og bag den i ét fortryd-trin.
---

<!-- video twisted-tower -->

## Hvad en graf er

En **graf** er en opskrift tegnet som kasser og tråde. Hver kasse er en **node**: et tal, et talinterval, et punkt, en sum eller et af selve værktøjerne (Væg, Dæk, Søjle… hver kommando i din udgave). Tråde fører det, én node giver, ind i en anden. Lapin beregner grafen, mens du ændrer den, og viser, hvad den vil lave, som et **spøgelsesbillede** på planerne og i 3D-visningen; intet oprettes, før du trykker på **Generér**, og da er det ét fortryd-trin.

Grafer kræver ingen programmering og ingen Python: Lapins beregningskerne evaluerer dem, både i skrivebordsprogrammet og i Lapin i browseren. De gemmes sammen med projektet.

## Panelet Grafer

Åbn **Vis → Grafer**, eller knappen **Grafer** i hurtigværktøjernes skinne ved vinduets venstre kant (efter de ni nummererede værktøjer; **Nulstil hurtigværktøjer** bringer den tilbage, hvis du har sat din egen skinne). Panelet åbner ved siden af visningen: træk stregen imellem dem for at fordele bredden. På skrivebordet kan du trække fanen **Grafer** ud af vinduet (eller trykke på vinduesknappen ved siden af fanerne) for at give panelet sit eget vindue, så det svæver eller ligger på en anden skærm; spøgelsesbilledet vises stadig i hovedvinduet.

![En graf, der laver en række vægge: panelet ved siden af planen, væggene som spøgelsesbillede](shots/graphs-panel.webp)

- **Øverst**: projektets grafer, **Ny graf**, grafens navn (skriv for at omdøbe den), **Slet graf**, øjet der viser eller skjuler spøgelsesbilledet, og **Generér**.
- **Lærredet**: dobbeltklik på et tomt sted for at tilføje en node: skriv et par bogstaver (`wall`, `range`, `point`), og tryk på **Enter**. Træk fra en udgang (højre side af en node) til en indgang (venstre side) for at forbinde dem. Træk en node i dens titel; Skift-klik for at markere flere, eller træk en boks rundt om dem; **Delete** fjerner dem. Hjulet zoomer, midterknappen (eller **Space** og træk) flytter lærredet. Grafen tilpasses lærredet, når den åbner, og når panelets størrelse ændres, indtil du selv zoomer eller flytter lærredet; knappen **Tilpas** i lærredets hjørne (eller **F**, eller **Home**) tilpasser den igen. Tal skrives med decimalpunktum, som noderne viser dem; et indtastet decimalkomma læses også.
- **Inspektøren**, til højre: den markerede nodes indgange uden tråd (skriv en værdi), hvad den giver, og hvorfor den fejlede, hvis den gjorde.

Hver ændring er ét fortryd-trin: **Ctrl+Z** fortryder en tilføjet, flyttet eller forbundet node, ligesom den fortryder en væg.

## Porte og lister

Porte er farvet efter det, de bærer: tal blå, tekster ravgul, punkter grøn, elementer lilla, lister grå. En tråd mellem typer, der ikke passer sammen, afvises med begrundelsen.

Der findes ingen datatræer. En **liste** forbundet til en indgang, der tager én værdi, kører noden én gang for hvert element: en **Række** på tre tal ind i et **Punkt**s X giver tre punkter, og tre punkter ind i en **Væg**s Start giver tre vægge. Flere lister kører side om side; en kortere liste gentager sit sidste element. En tråd, der bærer en liste, tegnes tykkere, med antallet af elementer på sig. Nogle indgange tager i stedet hele listen (**Antal**, **Sum**, **Listeelement**, **Polylinje**). Et værktøjs listeindgang (de elementer, **Punktfundamenter under søjler** arbejder på, et dæks punkter) tager hele listen i én kørsel; en liste af lister kører det én gang for hver liste, og det samme gør en liste af polylinjer forbundet til et dæks punkter: ét dæk for hvert omrids.

Et værktøjs node tager de samme indgange som dets kommando: en **Væg** har punkterne **Start** og **Slut**, en højde, en etage og en type. Dens udgange er **Lavede elementer** og **Resultat** (hvad kommandoen svarede).

## Listenoder

Ud over **Interval**, **Række**, **Antal**, **Listeelement**, **Vend**, **Flad ud**, **Sum**, **Mindste og største** og **Filter** har gruppen **Lister**:

- **Liste**: en liste, du selv skriver, med dens elementer mellem semikolon eller hvert på sin egen linje: `3; 4,5; 6`. Et decimalkomma eller punktum går begge an. **Art** **Auto** giver tal, når hvert element er et tal, ellers tekster; **Tal** siger, hvilket element der ikke er et tal; **Tekster** beholder alt som tekst.
- **Saml lister**: de lister, der er forbundet til A, B, C og D, efter hinanden. En enkelt værdi tæller som en liste på én, så den samler også et par værdier til en liste; en tom indgang springes over.
- **Sortér**: tal efter størrelse, tekster alfabetisk, med tallene i dem efter størrelse (W2 før W10, store bogstaver eller ej). Forbind en anden liste til **Efter** for at sortere efter dens værdier, plads for plads: væggene af en klasse efter deres højde (**Egenskab** `height` ind i Efter). **Faldende** vender rækkefølgen om. Ens værdier beholder deres orden; et tomt element kommer sidst. **Rækkefølge** siger, hvor hvert element var, fra 0.
- **Del af en liste**: **Antal** elementer fra **Start** (fra 0). En negativ start tæller fra slutningen; intet antal tager alt til slutningen. De første tre: start 0, antal 3; de sidste tre: start -3.
- **Unikke**: hver værdi én gang i den rækkefølge, den først blev set, og **Hvor mange gange** gange hver var der. Tal en milliardtedel fra hinanden eller mindre er ens, punkter ligeledes; tekster sammenlignes som skrevet (store/små bogstaver tæller), og tallet 1 er ikke teksten »1«.
- **Hver med hver**: hvert par af et element fra A og et element fra B. Dens udgange A og B er så lange som parrene (A's elementer gentaget hver for sig, B's igen og igen), så den næste node, der får begge, kører én gang for hvert par: en **Liste** af X-værdier og én af Y-værdier ind i Alle med alle og derefter ind i et **Punkt** giver et punkt i hvert kryds. Højst 10.000 par.

## Geometrinoder

Gruppen **Geometri** laver punkter og enkle former: **Punkt**, **Punktets koordinater**, **Flyt punkt**, **Afstand**, **Del linje**, **Punktgitter**, **Punkter på en cirkel**, **Linje**, **Polylinje**, **Rektangel** og **Hjørner**, samt disse, der ændrer punkter og polylinjer:

- **Rotér**: punkter eller polylinjer drejet om lodlinjen gennem **Centrum** med **Vinkel** i grader, mod uret (intet centrum: origo). En liste af vinkler og ét omrids giver ét drejet omrids for hver vinkel; en liste af omrids og en liste af vinkler drejer hvert omrids med sin egen vinkel.
- **Skalér**: punkter eller polylinjer gjort større eller mindre om **Centrum** med **Faktor** (2 fordobler dem, 0,5 halverer dem; intet centrum: origo). En **Z-faktor**, når den er angivet, skalerer højderne adskilt fra planen.
- **Centrum**: midten af kassen omkring de givne punkter eller polylinjer, alle sammen: et rektangels centrum, det punkt man drejer eller skalerer det om.
- **Punkter på en cirkel** har en **Startvinkel** i grader: hvor dens første punkt ligger, talt mod uret fra X (0, standarden, lægger det langs X).

## Et snoet tårn

Klassikeren: dæk fra en serie, hvert drejet lidt mere end det under, eventuelt spidsende til, med skydere for etagerne, deres højde, vridningen og størrelsen.


1. Fem inddatanoder: **Heltal** »Etager« (12), **Tal** »Etagehøjde« (3,2, meter), **Tal** »Samlet vridning« (90, grader), **Tal** »Bredde« (24, meter), **Tal** »Tilspidsning« (0,7: øverste etages størrelse, idet nederstes er 1).
2. **Række** »Niveauer«: Start ← Etagehøjde, Trin ← Etagehøjde, Antal ← en **Formel** `a - 1` af Etager. Derefter værktøjet **Ny etage**s node: Kote ← Niveauer, Højde ← Etagehøjde. Den laver en etage i hvert niveau over terræn. Et nyt projekt har allerede sin etage på kote 0, som bærer det første dæk: en **Etager**-node, en **Sammenlign** (dens koter `=` 0) og et **Filter** vælger den ud, og **Saml lister** sætter den før de nye etager.
3. **Rektangel**: Bredde og Dybde ← Bredde. **Centrum** ← rektanglets Omrids: det punkt, dækkene drejer om.
4. Drejningerne: en **Formel** `a / max(b - 1, 1)`, a ← Samlet vridning, b ← Etager (øverste etage drejer hele vridningen); en **Række** »Drejninger«: Start 0, Trin ← Formel, Antal ← Etager.
5. Størrelserne: en **Formel** `(a - 1) / max(b - 1, 1)`, a ← Tilspidsning, b ← Etager; en **Række** »Størrelser«: Start 1, Trin ← Formel, Antal ← Etager.
6. **Skalér**: Punkter eller polylinje ← rektanglets Omrids, Centrum ← Centrum, Faktor ← Størrelser. Derefter **Rotér**: Punkter eller polylinje ← Skalér, Centrum ← Centrum, Vinkel ← Drejninger: ét omrids pr. etage, hvert drejet og skaleret.
7. Værktøjet **Dæk**s node: Punkter ← Rotér, Etage ← de samlede etager. Ét dæk på hver etage, det første på stueetagen.
8. Søjler, hvis du vil: en **Skalér** med Faktor 0,85 af de drejede omrids om Centrum, dens **Hjørner**s Punkter ind i en **Søjle**s Punkt, Etage ← de samlede etager, Drejning ← Drejninger.

Gør den til et værktøj (**Vis i Mine værktøjer**), giv de fem inddata en mindste- og en størsteverdi, og palettens skydere drejer og tilspidser tårnet, mens du trækker dem; **Generér** laver etagerne, dækkene og søjlerne i ét fortryd-trin. Tredive etager med deres søjler vises som forhåndsvisning på omkring en tredjedel af et sekund.

## Eksempler

**Ny fra et eksempel…**, ved siden af **Ny graf** (og på det tomme panel), oplister de grafer, der følger med Lapin, hver med en linje om, hvad den laver. Vælg en, og en kopi gemmes i projektet med et navn, der ikke er taget endnu, og åbner på lærredet, tilpasset: ændr den, tryk på **Generér**, eller åbn dens palet. Kopien er din; selve eksemplet ændrer sig aldrig, og projektet er værtens ligesom enhver graf.

- **Snoet tårn**: det ovenfor, klar: etager, højde, vridning, bredde og tilspidsning som skydere; det laver etagerne, et dæk på hver og fire søjler på hvert dæk, det første dæk på projektets stueetage.
- **Søjler på et gitter**: et **Punktgitter** ind i en **Søjle**; hvor mange søjler hver vej og deres afstand som skydere.
- **Vægge rundt om et rektangel**: et **Rektangel**s **Hjørner** ind i en **Væg**s Start og Slut; bredde og dybde som skydere.

## At læse modellen

Gruppen **Model** læser de elementer, du vælger (**Valgte elementer** og **Brug markeringen**, eller **Elementer af en klasse**) som referencer. Hver node tager ét element eller en liste af dem; et element af en forkert art fejler på sit eget element og siger hvorfor, de andre læses. Modellen læses, som den står nu: flyt en væg, og forhåndsvisningen af det, grafen laver ud fra den, flytter også. Kurver kommer som punkter efter samme regel som enhver kurve i Lapin (ingen korde mere end én millimeter ved siden af).

- **Akse**: aksen af en væg (også en buet), en bjælke, et stribefundament eller et rækværk, eller hver akse i et aksenet, som en polylinje, med dens **Start** og **Slut**. En vægs ligger ved dens fod, en bjælkes ved dens top.
- **Omrids**: det lukkede omrids af et dæk, et rum, et tag eller en grundzone (en beplantning), i dens kote, samt dens **Hjørner**.
- **Placering**: hvor en søjle, et punktfundament, et møbel, en dør eller et vindue står, og dens **Drejning** i grader. En dør eller et vindue ligger på sin vægs akse ved sin brystning.
- **Omsluttende kasse**: boksen omkring ethvert elements legeme, som Lapin bygger den: dens laveste og højeste hjørner, dens centrum, dens størrelse langs X og Y og dens højde.
- **Tegningsgeometri**: en linje, polylinje, et rektangel, en bue eller en cirkel tegnet med tegneværktøjerne, eller stregtegningen fra en importeret DXF i modellen: i sin visnings højde (en plans i sin etages højde), buer og cirkler som punkter. Den giver **Linjen**, dens **Punkter**, **Start**, **Slut** og **Centrum** for en bue eller cirkel. Markér formerne i planen, tryk på **Brug markeringen** på en node af typen Valgte elementer, og forbind den: en tegnet polylinje ind i **Hjørner**, derefter dens segmenters start og slut ind i en **Væg**, laver en væg langs hver side; en tegnet linje ind i **Del linje** og derefter ind i en **Søjle**, laver søjler ved dens delingspunkter.

## En graf som værktøj

En graf kan være sit eget værktøj: dens inddata bliver til felterne i en lille **palet**, der beregner den og bager den uden lærredet, både i skrivebordsprogrammet og i Lapin i browseren.

![Rækken af vægge som værktøj: dens palet med væggenes antal og højde, de lavede vægge og spøgelsesbilledet i planen](shots/graphs-palette.webp)

- **Gør den til et værktøj**: klik på et tomt sted på lærredet, og sæt flueben ved **Vis i Mine værktøjer** under **Grafen som værktøj** i inspektøren. Dens knap kommer i **Mine værktøjer**, i gruppen **Grafer**, medmindre du navngiver en anden, med det navn du giver den (ellers grafens), et ikon (`wall`, `grid`, `star`… eller et bogstav) og et værktøjstip. Paletknappen over lærredet åbner også paletten.
- **Felterne** er grafens inddatanoder: **Tal** (med sin enhed, meter eller grader; med en **Mindste** og en **Største** får det en skyder), **Heltal**, **Tekst**, **Ja eller nej**, **Valg**, **Valgte elementer** (med **Brug markering**), **Etage** (visningens, medmindre en vælges) og **En type** (en vægtype, en dæktype… til et værktøjs Type). Markér en inddatanode, og indstil under **I paletten**, om den vises der, dens etiket, dens **Rækkefølge** (dem uden følger efter, oppefra og ned som på lærredet), og et tals mindste, største og trin.
- **Hvad den giver**: hver **Vis værdi**-node viser sin værdi i paletten under felterne; sæt flueben ved **Vis dens værdier i paletten** på enhver anden node (et **Antal** af de lavede vægge, en **Sum** af længder) for også at vise den. En liste viser sine første elementer og hvor mange i alt, en liste af lister som en lille tabel.
- **Brug af den**: ændr et felt, og spøgelsesbilledet følger straks med, mens modellen er urørt. Slip det (slip skyderen, tryk på **Enter**, sæt et flueben, vælg), så skrives værdien ind i grafen: ét fortryd-trin, og lærredet viser det også. **Generér** laver det, spøgelsesbilledet viser, i ét fortryd-trin.

- **Paletværdier**, under **Grafen som værktøj**, siger, hvis værdierne er:
  - **Fælles** (standard): det, du slipper i paletten, skrives ind i grafen, som ovenfor. Værdierne tilhører grafen og gemmes med projektet: en kollega, der åbner det, får det samme værktøj, de samme felter og de sidst brugte værdier.
  - **Hver brugers egne**: grafens værdier er kun standardværdier. Det, du ændrer i paletten, gemmes på din computer, for dette projekt og denne graf, og skrives aldrig ind i grafen; en kollega ser grafens værdier eller sine egne. En lille prik ved siden af et felt markerer en værdi af dine, der afviger fra grafens. Spøgelsesbilledet og **Generér** bruger dine værdier, og Bag laver kun elementerne: grafen forbliver, som den var, og fortryd-trinnet hedder stadig »Bag graf«. **Nulstil til grafens værdier** glemmer dine; **Gem som grafens værdier** skriver dem ind i grafen for alle, i ét fortryd-trin. En værdi af dine, der ikke længere passer (dens inddatanode slettet eller ændret, et valg der ikke længere tilbydes, et tal uden for mindste og største, en etage eller en type der er væk), viger for grafens.

I en delt session får gæsterne ingen palet, ligesom de ikke får nogen graf.

## Grupper

Markér nogle noder, og tryk på **G** (eller gruppeknappen i lærredets hjørne) for at folde dem sammen til én node: en **gruppe**. Dens indgange er de tråde, der kom ind i noderne udefra, dens udgange dem, der forlod dem; grafen beregnes på samme måde. Markér gruppen, og tryk på **Opløs gruppen** i inspektøren for at få dens noder tilbage, dér hvor gruppen står. Inddatanoderne inde i en gruppe er stadig felter i paletten.

## Fejl

En node, der fejler, bliver rød og siger hvorfor i inspektøren (og når markøren holdes over den): en væg uden længde, division med nul. Noderne efter den siger, hvilken indgang der intet har; resten af grafen beregnes stadig. Når kun nogle elementer i en liste fejler, bliver noden ravgul og siger hvor mange.

## Meddelelser

Under lærredet oplister en bjælke kaldet Meddelelser, hvad den seneste evaluering fandt: hver node, der fejlede eller advarede, med sit navn og årsagen; noder, der stod uden noget at arbejde på, fordi en indgang før dem fejlede; de grænser, grafen nåede; samt én linje med, hvor mange kommandoer den kørte, og hvor lang tid det tog. Åbn den med dens pil, filtrér efter Fejl, Advarsler eller Alle, kopiér rækkerne som ren tekst, eller ryd dem. Klik på en række for at markere dens node og bringe den ind midt på lærredet. Hver evaluering erstatter rækkerne fra den foregående, så redigering aldrig oversvømmer listen; Bag tilføjer sin egen række med, hvor mange elementer den lavede i ét fortryd-trin, eller hvorfor den afviste det. Sammenfoldet er bjælken én linje med den seneste meddelelse og antallet af fejl. Dens højde, og om den er åben, huskes. Gæster har intet Grafer-panel, så intet ændres for dem.

## Bag

**Generér** laver det, spøgelsesbilledet viser, i ét fortryd-trin kaldet **Generér graf**. Hvis nogen af værktøjernes noder fejler, laves intet, og Lapin siger, hvilken node der fejlede. Når der er bagt, skjules spøgelsesbilledet (øjet viser det igen).

![Rækken af vægge bagt: tre vægge, ét fortryd-trin](shots/graphs-baked.webp)
 Bag igen efter en ændring, og grafen laver nye elementer; de tidligere lavede bliver, som de er (en graf, der holder sine elementer opdateret, er planlagt).

## Godt at vide

- En graf kører ikke kode og kan ikke læse eller skrive filer: værktøjer, der importerer, eksporterer eller åbner projekter, tilbydes ikke som noder.
- En graf evalueres i højst 5 sekunder og kører højst 2.000 kommandoer ad gangen; en liste rummer højst 10.000 elementer.
- I en delt session er grafer værtens, ligesom scripts: en gæst kan ikke åbne, forhåndsvise, bage, omdøbe eller slette dem; deres Grafer-panel siger det.
