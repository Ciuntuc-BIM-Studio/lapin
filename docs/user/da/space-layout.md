---
title: Rumdisponering
order: 46
summary: Skitser et hus' rum på konstruktionens akser med snit, blokke og en pensel, kontrollér dem mod dine krav, ret dem til mod deres målarealer, og byg vægge, dæk, rum, døre, vinduer, trappen og taget i ét trin.
---

En rumdisponering er et hus' plan, før nogen væg findes: konstruktionens akser, de rum du ønsker med deres målarealer, og hver etages omrids skåret op i rum. Du tegner den groft, som med klodser; Lapin aflæser, hvem der rører hvem, kontrollerer den mod dine krav, retter den til på opfordring og bygger den. Disponeringen gemmes som en kort tekst, den samme i planværktøjet som i en notesbogs layoutcelle, så en lokal AI-model kan skrive et første udkast til dig.

Det fungerer to steder:

- **Arkitektur → Rumdisponering** (<kbd>SY</kbd>) i en planvisning, til at tegne med musen;
- en **layoutcelle** i Python-notesbogen, hvor den samme tegning ligger under sin tekst, ved siden af beregninger og kode (se [Python-scripts](python.md#space-layout-cells)).

## At tegne rummene

**Arkitektur → Rumdisponering** dæmper planen og sætter disponeringens knapper i stedet for Egenskaber; **Færdig** (eller <kbd>Esc</kbd>) forlader den. **Ny disponering** starter med tre fag gange to (akser A–D, 1–3), et lille hus' rumprogram og stueetagen som ét rum at skære op. Hver handling er ét trin, som **Fortryd** tager tilbage.

![Værktøjet Rumdisponering: et to-etagers hus på sine akser, programmet og kravene ved siden af](shots/space-layout-tool.webp)

- **Skær**: tegn en linje tværs over et rum. Den fanger nærmeste akse eller 10 cm-modulet og opdeler rummet; den mindste del bliver til det rum, der er valgt i programmet (vælg *Køkken*, og skær det derefter af stuen), eller et nyt rum.
- **Ordn**: træk en linje mellem to rum for at flytte den (det ene vokser, det andet skrumper, og den stopper, hvor et tredje rum begynder); træk et rum hen på et andet af lignende størrelse for at bytte dem; klik på et rum for at markere det.
- **Mal** og **Visk ud**: pensl kvadrater på 0,30 til 1,20 m ind i det valgte rum eller ud af alle rum, til L- og T-former.
- **Placér**: den kvadratiske knap ved siden af en programlinje placerer dens blok, tilpasset til dens målareal, på de ledige celler, hvor du klikker; dens sider fanger en akse eller et rums linje tæt ved. En terrasse ved huset placeres på denne måde.
- **Lås**: hængelåsen holder et rum, hvor det er: ingen handling flytter det, og det gør Justér heller ikke.
- **Etager**: én fane pr. etage; **+ Etage** tilføjer én ovenpå med trappen, hvor den er, og resten som ét rum at skære op. Etagen nedenunder vises som et stiplet spøgelse, så badeværelser og vægge kan stables. Trappen er én blok gennem alle etager: flyttet på én, flytter den på alle.

![Den øvre etage tegnet over stueetagens spøgelse; terrassen er et uderum](shots/space-layout-storeys.webp)

## Linjer og deres roller

Linjerne mellem rummene er væggenes referencelinjer. Hvert stykke linje har en rolle, som bygningen omdanner til et element:

| Rolle | Tegnet | Bliver til |
|---|---|---|
| Ydervæg (Shell wall) | tyk, sort | en ydervæg med isoleringen udad |
| Bærende (Structural) | tyk, grå | en indvendig bærende væg |
| Skillevæg (Partition) | tynd | en skillevæg |
| Åben (Open) | prikket | ingen væg: en rumadskillelseslinje (køkken og stue) |
| Glas (Glazed) | dobbelt, blå | en glasfacade |
| Rækværk (Railing) | med tværstreger | et rækværk |

Som standard er bygningens omrids (dens **silhuet**) ydervæg, en linje på en akse bærende, og de øvrige skillevægge. **Linjer** maler undtagelserne: vælg en rolle, klik på en linje (med <kbd>Shift</kbd>, hele skellet mellem dens to rum); *Fra kode* giver den sin standard tilbage.

## Krav

Under programmet viser **Krav** det, planen skal opfylde, ✓ opfyldt eller ✗ ikke opfyldt med begrundelse, efter hver handling. Hold musen over et for at lyse dets rum op i tegningen.

![Et krav under markøren: badeværelset ovenpå over brusebadeværelset nedenunder](shots/space-layout-checks.webp)

Listen rummer `need`-linjerne fra disponeringens tekst (et køkken åbent mod stuen, et soveværelse med dør til gangen, stuen mod syd, badeværelset over det nedenunder, en mindstebredde, et arealinterval: se [Python-scripts](python.md#requirements-what-the-layout-must-meet)), hvert rums målareal (opfyldt inden for 10 %, regnet **netto**, inden i væggene), trappen samme sted på hver etage og, mærket *vejledende*, de mål, et rum falder under Lapins egne grove minimumskrav: disse er kun advarsler, aldrig en norm. Når disponeringen har `brief`-linjer (en notesbogs prompt skriver dem: se [nedenfor](#projektprogrammet-kontrolleret)), starter listen med programmets kontroller, mærket *program*.

## Justér

**Justér** retter en grov tegning til. Den flytter linjerne hen imod hvert rums mål for nettoarealet, mens den bevarer, hvem der rører hvem: vægge på akser bliver på deres akser, de andre linjer går til 10 cm-trin, rum bevarer en fornuftig mindstebredde og proportion samt en dørbredde på deres væg mod gangen, og låste rum bliver liggende. Forslaget tegnes stiplet orange hen over din disponering, med de linjer, der flytter sig, tykkere, sammen med det, der ikke kunne opfyldes og hvorfor. **Acceptér** skriver det ind i disponeringen; **Kassér** lader den være, som den var.

Justér sigter også mod de **krav**, som flytning af linjer kan opfylde: en dørs 0,90 m mellem to rum (`need wc door hall`), en mindstebredde (læst på hver del af et L-formet rum, så et smalt ben også gøres bredere), et arealinterval, en proportion, en fælles side holdt lang nok til brug, en facadeside, et rum holdt over det nedenunder; samt mod hvert rums mål inden for 10 % og Lapins vejledende minimumskrav. Under forslaget står der, hvor mange krav der fejler som tegnet og med forslaget, hvilke det retter, og for hvert, det ikke kan opfylde, hvorfor: **Kræver et andet snit** (to rum, der ikke må røre hinanden, eller skal og ikke gør, et rum uden side på den ønskede facade: flytning af linjer bevarer, hvem der rører hvem, så skær igen eller flyt en blok), **Kræver en anden rolle på en side** (en `edge`-linje giver den), eller **Holdt tilbage af de øvrige krav**. Et krav, der er opfyldt som tegnet, brydes aldrig af forslaget.

![Justérs forslag hen over stueetagen: linjen mellem køkken og stue flyttet hen imod deres mål](shots/space-layout-adjust.webp)

## Byg

**Byg** laver huset i ét fortryd-trin:

- væggene efter rolle, med deres akse på disponeringens linjer, og ydervæggene vendt udad;
- et dæk på hver etage på bygningsskallens omrids, med trappens åbning;
- rummene inden i deres vægge, med deres navne og funktioner;
- trappen i sin blok, fra sin etage til den næste: ligeløbstrappe i en lang, smal blok, ellers halvsvingstrappe med repos;
- døre og vinduer ud fra hvert rums funktion, som rummets [egne døre og vinduer](rooms.md#doors-and-windows-from-the-room): et soveværelse en dør mod gangen og vinduer på sine ydervægge, indtil de når en ottendedel af gulvarealet, en stue vinduer på sine facader, et badeværelse en smal dør og et lille højt vindue, gangen entrédøren;
- uderum (en terrasse, en loggia, en altan, en veranda) som [uderum](rooms.md#outdoor-spaces), med eget dæk og et brystværn eller rækværk på de åbne sider;
- taget, valgt ved siden af Byg (*Intet tag*, valmtag, sadeltag, ensidig hældning eller fladt), på den øverste etages omrids.

![Huset bygget: vægge, dæk, rum, døre, vinduer, trappen og terrassen](shots/space-layout-built.webp)

Ændr disponeringen og **Byg** igen: huset bygges om, og dets elementer beholder deres id'er, så skemaer, mærker og henvisninger til dem bevares. En dør, du har flyttet eller vendt i hånden, bliver, hvor du satte den.

![Det samme hus i 3D, under sit valmtag](shots/space-layout-3d.webp)

Andelene, højderne og opbygningerne, som bygningen bruger, er vejledende: kontrollér dem mod din egen norm. Fra en notesbog tager bygningen regler (vægtyper og tykkelser, hvilket rum der får hvilken dør eller hvilket vindue, entréens side, trappens form, terrassens brystværn og fald, tagets hældning og udhæng): se [Python-scripts](python.md#space-layout-cells).

## I en notesbog: fra program til hus

Eksempelnotesbogen `python/examples/house_p1e.py` går hele vejen for en stueetage, én sal og et tag (P+1E):

1. en **beregningscelle** med aksernes fag, etagehøjden og væggenes tykkelser;
2. en **promptcelle** med programmet; **Generér** beder en lokal Ollama-model om en layoutcelle og en celle, der bygger den (`gemma4:12b` skrev de bedste disponeringer i vores forsøg);
3. **layoutcellen**: rumprogrammet, kravene og hver etages snittræ, tegnet nedenunder med de samme værktøjer som planværktøjet;
4. **Justér**, i cellen eller i kode;
5. **bygningen** med dens regler;
6. en **resultatcelle** med nettoarealerne op mod deres mål, glasarealet for hvert rum og kravene, gemt sammen med projektet.

### Projektprogrammet, kontrolleret

En lille lokal model kan skrive en disponering, der ser pæn ud, og stadig ignorere projektprogrammet: soveværelserne nedenunder, ingen trappe, et rum taget fra Lapins eget eksempel. Derfor sammenfatter modellen før disponeringen programmet i nogle få `brief`-linjer, én pr. etage, og Lapin kontrollerer disponeringen mod dem:

```
brief P: living, kitchen, bath, hall, stair
brief E: 2 bedroom, bath, hall, stair, terrace
```

Et punkt er et antal (når der er flere), et rums funktion (living, kitchen, dining, bedroom, bath, wc, hall, storage, office, technical, stair, terrace…) og, når programmet angiver et, et areal i m². Hvor programmet tydeligt angiver et tal (P+1E, et etplanshus, tre soveværelser, *trei dormitoare*), retter Lapin sammenfatningen efter det, og den tilføjer trappen og en gang til hver etage i et hus med flere etager. Linjerne lægges øverst i layoutcellen, hvor du læser og redigerer dem som enhver anden linje.

Kravlisten starter derefter med programmets kontroller, mærket *program*: etagerne, hvert rum programmet beder om på sin etage (og dets nettoareal inden for 15 %, når programmet angiver et), intet på en etage, som programmet ikke bad om (bortset fra gange), og trappen på hver etage. Hold musen over én for at lyse de rum op, den handler om. Når modellens disponering mangler dem, spørger Lapin den én gang til og fortæller den, hvad programmet bad om, og hvad disponeringen har ("the brief asks for 2 bedroom on E; the layout has none there; on P: bed1, bed2"), og beholder det svar, der mangler færrest. Små modeller overser stadig nogle: ret snittræerne i hånden, eller skriv en prompt nedenunder, der beder om at rette de fejlende kontroller.

![Eksemplets layoutcelle: stueetagen tegnet under sin tekst, kravene opfyldt](shots/space-layout-cell.webp)

Ændr en akse eller en tykkelse i beregningen, **Kør alle**, og huset følger med og beholder sine id'er.

![Resultatcellen: nettoarealer mod deres mål, glasareal, krav](shots/space-layout-result.webp)
