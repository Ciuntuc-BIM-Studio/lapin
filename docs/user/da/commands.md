---
title: Kommandoer og kommandolinjens ord
order: 81
summary: Ét samlet sæt tegne- og modelleringskommandoer, indtastet med AutoCADs eller Rhinos navne, startet fra Tegn eller fra Studio, ens i hver visning.
---

## Ét sæt kommandoer

Tegning i Lapin er ét sæt kommandoer, uanset om du tegner en plan, skitserer på en flade i 3D eller definerer en del. **Tegn** og **Studio** starter de samme kommandoer: fanen Tegns **Linje**, fanen Studios **Linje**, <kbd>L</kbd>, **LINE** og Rhinos **Line** er én og samme ting. Tegn med knapperne, eller skriv et ord på kommandolinjen og tryk på <kbd>Enter</kbd>.

Rhinos navne er **aliasser** ved siden af AutoCADs: de erstatter aldrig et ord, du allerede skriver. <kbd>L</kbd> er stadig Linje og <kbd>A</kbd> er stadig Bue, og de ord, du har givet dine egne kommandoer (**Filer → Indstillinger → Genveje**), bevares. Tabellen nedenfor lister hver kommando med dens ord; skriv hvilket som helst af dem, med store eller små bogstaver.

<!-- commands -->

**Skub/træk** svarer på ordet **PushPull** (og er Studio-fanens <kbd>PU</kbd>). **Booleske** tager markeringen: med Studio-legemer markeret laver **BooleanUnion**, **BooleanDifference** og **BooleanIntersection** (eller **UNION**, **SUBTRACT**, **INTERSECT**) Studios levende booleske operation med det første legeme som mål; med tegnede former markeret i en visning lægger de formerne sammen, trækker dem fra hinanden eller danner snit af dem.

## Hjælp på kommandolinjen

Skriv **HELP** og tryk på <kbd>Enter</kbd>: den spørger efter hvilken kommando, og du skriver dens ord (et hvilket som helst af dens ord, også Rhinos, såsom `Sweep1`) og trykker på <kbd>Enter</kbd>. Den skriver derefter kommandoens ord, hvor den kører, og hvad den beder om, trin for trin. <kbd>Enter</kbd> uden ord lister hver kommando med dens ord. `?loft` gør det i ét hug. Ordene er de samme, som kommandolinjen foreslår, mens du skriver: forslaget til en kommando viser dens andre ord og tasten til dens knap.

![HELP Sweep1 i prompt-historikken: kommandoens ord, hvor den kører, og hvad den beder om](shots/commands-help.webp)

## Fanen Studio og fanen Tegn

Gruppen **Skitse** på fanen **Studio** starter kommandoerne ovenfor:

- **Linje**, **Rektangel**, **Cirkel**, **Forskydning** og **Polylinje**, **3-punktsbue**, samt **Trim**, **Forlæng** og **Afrunding** under **Skitseredigering**, i den visning du har foran dig: i en plan, et snit eller en facade er de fanen Tegns kommandoer, der tegner i den visning; på et arbejdsplan i 3D tegner de på det.
- **Direkte indtastning**, en knap ved siden af dem, skifter mellem at tegne dem på SketchUp-måden og som CAD-kommandoer ([nedenfor](#direct-input)). Når den er slået til i 3D-visningen, tegner knapperne Linje, Rektangel, Cirkel og Forskydning direkte på fladen under markøren som i SketchUp ([Skitsering i 3D](studio.md#sketching-in-3d)).
- Deres taster, <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KA</kbd> og <kbd>KO</kbd>, forbliver, som de var.

## Direkte indtastning

**Direkte indtastning** er en omskifter over de samme kommandoer, ikke andre værktøjer: **Studio → Skitse → Direkte indtastning**, og en knap på arbejdsplan-brikken og på brikken for et værktøj, der tegner i 3D. Tilstanden gemmes for denne computer: slået til for 3D-visningen og slået fra for 2D-visningerne, indtil du ændrer den (omskifteren foran dig gælder for den visning, du står i).

- **Slået til, i 3D-visningen**, tegner Linje, Rektangel, Cirkel og Forskydning (fra begge faner, indtastet som `L`, `REC`, `C`, `O` eller `LINE`, eller med <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KO</kbd>) på SketchUp-måden: markøren udleder endepunkter, midtpunkter, kanter samt den røde, grønne og blå akse, der ligger i planet (piletasterne låser én), og en værdi skrives uden at klikke i noget felt. En lukket form får straks skub/træk-pilen. Over en plan flade er fladen planet; med et plan valgt som arbejdsplan (**CPLANE**, **Vælg en flade**, et markeret referenceplan) tegner de på det. Forskydning virker på en flade, så på et navngivet plan er det kommandoens egen OFFSET. Mens en skitse er åben (Skitse på flade, en dels eller et omrids' skitse), forbliver de CAD-kommandoerne, som bevarer dens bånd.
- **Slået fra**, er de udelukkende CAD-kommandoer: fang, ortho og sporing fra en plan lagt på arbejdsplanet, og kommandolinjens egne indtastede værdier. Kun én af de to fang-måder kører ad gangen.
- **Indtastede værdier** har to måder, og Direkte indtastning vælger, hvilken der læser det, du skriver ved et hjørne eller en længde:

| Du skriver | Direkte indtastning fra (kommandolinjen) | Direkte indtastning til |
|---|---|---|
| `1200,600` efter et rektangels første hjørne | det modstående hjørne i x 1200, y 600 | et rektangel 1200 bredt og 600 højt, mod markøren |
| `@1200,600` | størrelsen fra det første hjørne | det samme |
| `1200<30` efter en linjes første punkt | et punkt i afstand 1200 og 30° fra origo | næste punkt, 1200 langs 30° fra det forrige |
| `r300` for en cirkel | læses ikke | en radius på 300 |
| `1200` | en afstand mod markøren | det samme |

`@` og `#` betyder altid kommandolinjens værdier, uanset hvad omskifteren står på.

![Direkte indtastning til: RECTANGLE med første hjørne sat og størrelsen skrevet som 3 m, 2 m; brikken viser omskifteren trykket ind](shots/commands-direct-input.webp)

## Arbejdsplaner i 3D

I 3D-visningen tegner en kommando på et **arbejdsplan**, og én brik øverst fortæller hvilket: *Arbejdsplan: Stueetage · Auto*.

- **Auto**, som Rhinos automatiske konstruktionsplan og SketchUps flader: når intet plan er valgt, bestemmer kommandoens første punkt planet. Over en plan flade på modellen navngiver brikken allerede fladens plan (*Væg 1, sydflade*); klik, og linjen, rektanglet eller cirklen tegnes på den flade. I tomt rum er det den aktive etages niveau. Det valgte plan bliver ved for den kommando og de følgende; <kbd>Esc</kbd> uden en aktiv kommando vender tilbage til auto. Hold <kbd>Shift</kbd> nede ved det første klik for at beholde det plan, der blev brugt før.
- En flades plan oprettes én gang. Vælger du den samme flade igen (med auto-planet, **Vælg en flade** i brikken, Studios **Plan på flade** eller **Skitse på flade**), findes det plan, der allerede ligger dér, i stedet for at lave et nyt.
- **CPLANE** (Rhinos ord, eller **WP**) navngiver planet med sine nøgleord: **Face** (klik på en plan flade), **3Point** (origo, et punkt på x-aksen, et punkt på planet), **View** (vinkelret på kameraet i 3D; i en plan, et snit eller en facade visningens eget plan), **Elevation** (det plan, en facade tegnes på: Nord, Syd, Øst eller Vest), **Offset** (parallelt med det plan, der tegnes på nu, i en afstand), **World** (**Top**: etagens niveau; **Front** og **Right**: gennem origo), **Named** (et af projektets referenceplaner efter navn eller nummer i listen), **Previous** og **Auto** (<kbd>Enter</kbd>). Et navngivet plan bliver stående indtil **×** på brikken. **Se på plan** drejer visningen vinkelret på det, og **Åbn i 2D** åbner det som en visning. I en plan eller et snit åbner CPLANE det plan, den laver. **UCS** beholder sin betydning i planer.
- Studio → **Arbejdsplaner** har **Arbejdsplan (CPLANE)** ved siden af de andre måder at lave et plan på.

![Det automatiske arbejdsplan: det første punkt på væggens flade tog dens plan, og brikken navngiver det](shots/commands-work-plane.webp)

### Ryd ubrugte planer

Før denne version oprettede hvert klik på en flade et nyt plan. **Manage → Ryd ubrugte planer** (også under Studio → **Arbejdsplaner**) lister de referenceplaner, som intet er tegnet på, bundet til eller låst til, og som intet ark viser. Sæt flueben ved dem, der skal fjernes, og tryk på **Fjern markerede**: ét fortryd henter dem tilbage. Lapin gør det aldrig af sig selv.

![Ryd ubrugte planer: de planer, intet bruger, markeret](shots/commands-purge-planes.webp)

## Bundet eller frit

Det, der er tegnet på et referenceplan, flytter med det: flyt eller drej planet (dets Egenskaber, gizmoen), så følger dets linjer og de Studio-legemer, der er skitseret på det, med. Et plan oprettet på et elements flade (med det automatiske arbejdsplan, **CPLANE Face**, **Vælg en flade** eller **Skitse på flade**) er **bundet** til den flade: flyt eller drej væggen, eller gør den tykkere, og planet følger dens flade med alt på det i samme fortrydelsestrin. Hvis fladen forsvinder (væggen slettes), bliver planet hvor det var, og legemerne på det giver besked.

Egenskaber viser det på én række for en tegnet form, et legeme, et plan og et element koblet til en akse eller et plan: **Bundet til** *Murstensvæg 285, sydflade* (det plan, det er tegnet på), med to knapper.

- **Slip** (kommandoen **DISSOCIATE**, eller **LetGo**): det bliver præcis, hvor det er, og holder op med at følge med. Former og legemer går over på deres eget frie plan (ikke listet blandt referenceplanerne); et legeme tager hele sin skitse med sig, også sine huller. Et plan, der slippes, holder op med at følge sin flade; et element afkobles.
- **Bind til…** (kommandoen **REHOST**, eller **HostOn**): klik på en plan flade i 3D-visningen, eller skriv navnet eller nummeret på et referenceplan. Det, der ligger på det plan (inden for 1 mm og drejet mindre end 0,1°), bindes til det og følger det fremover. Ligger det længere væk, siger Lapin hvor langt og lader det være; skriv først **P** (**Project**) ved prompten, så flyttes det ind på planet langs dets normal.

Hver handling er ét fortrydelsestrin, og former og legemer beholder deres identitet (deres GlobalIds). Projekter gemt før denne version beholder deres planer, som de var: en flades plan lavet dengang forbliver frit, indtil du binder det.

![Bundet eller frit: skitsen på væggens flade, hvor Egenskaber viser Bundet til med Slip og Bind til…](shots/commands-hosted.webp)

## 3D-kommandoer alle steder

**EXTRUDE**, **REVOLVE**, **SWEEP** og **LOFT** (og Rhinos **ExtrudeCrv**, **Revolve**, **Sweep1**, **Loft**) spørger om det samme, uanset hvor du kører dem. Hvor du befinder dig, afgør, hvad de laver: i modellen et Studio-legeme, i Delredigeringen et legeme i delen, med **NEW**, **J** (Join), **CUT** og **INT** (Intersect) som nøgleord ([Delredigeringen](studio-parts.md#the-parts-editor)). De booleske kommandoer gør det samme: Studio-legemer i modellen, delens legemer i Delredigeringen. **SWEEP** kører også langs kanter på et andet element klikket i 3D og følger det, når det ændrer sig ([At lave et legeme](studio.md#making-a-solid)).

## Gem som del og tilbage

**SAVEPART** (Rhinos **Block**) gør markeringen, lavet på stedet, til én placeret del; **EXPLODEPART** (**ExplodeBlock**) giver den tilbage som almindelige legemer og elementer. **EXPLODE** med kun placerede dele markeret gør det samme. Begge er beskrevet i [Gem som del og Opdel del](studio-parts.md#gem-som-del-og-opdel-del).
