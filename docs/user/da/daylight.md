---
title: Dagslysstudier
order: 58.5
summary: Soltimer, dagslysfaktor og belysningsstyrke i dine rum og på flader, du vælger, beregnet af Lapins beregningskerne, tegnet på planer og ark, vist i 3D, listet pr. rum og eksporteret som CSV. Vejledende beregningstal.
---

**Vis → Dagslysstudier** beregner, hvor meget sol og dagslys dine rum får. Et studie lægger et net af celler over hvert rums arbejdsplan (som standard 0,70 m over gulvet) og over fladerne på elementer, du vælger (et terræn, en facade, et tag), og sender derefter stråler fra hver celle mod modellen: vægge, dæk, tage, vinduesrammer, naboernes bygninger og terrænet. Glas slipper lys igennem svarende til sin synlige lystransmittans.

Tallene er **vejledende beregningstal**, gode til at sammenligne løsninger tidligt i forløbet: en geometrisk himmel og sol, én refleksion ude og en gennemsnitlig refleksion inde i hvert rum. De er ikke en eftervisningssimulering (Radiance og lignende værktøjer modellerer lyset i detaljer).

![Et dagslysfaktorstudie og dets rum](shots/daylight-dialog.webp)

## Opret et studie

Vælg en forudindstilling under **Ny studie…**; hver udfylder, hvad der beregnes, dagen og et mål, som du alt sammen kan ændre:

- **Bekendtgørelse MS 119/2014, art. 3**: mindst 1½ times sol i beboelsesrummene ved vintersolhverv;
- **SR EN 17037, sollysindfald (minimum)**: 1,5 timer på en dag mellem 1. februar og 21. marts;
- **Dagslysfaktor på 2 %** over halvdelen af hvert rum;
- **SR EN 17037, belysningsstyrke (minimum)**: 300 lx over halvdelen af rummet i halvdelen af dagslystimerne, på en klar dag.

Disse værdier er forudindstillingernes udgangspunkter og er markeret som vejledende: de regler, der gælder for dit projekt, og deres nøjagtige målemetode skal du selv kontrollere og angive.

Vælg derefter:

- **Beregner**: **Solskinstimer** (timer med direkte sol), **Dagslysfaktor** (% af udelyset under en overskyet himmel) eller **Belysningsstyrke** (lux under en klar himmel, med solen).
- **Rum**: alle projektets rum, alle rum på en etage eller de valgte rum. **Flader på → Brug markeringen** tilføjer fladerne på de markerede elementer (vendt opad eller til siden; flader vendt nedad udelades).
- **Dag** og **Timer** (soltimer og belysningsstyrke), med et trin på 5, 10 eller 15 minutter; hver måling ligger midt i sit trin. Soltimer kan også bruge et interval af dage (**til**, **hver** n dage): hver celle viser derefter gennemsnitlige timer pr. dag.
- **Net**: 100, 250, 500 eller 1000 mm. Et net starter i projektets origo, så nettene i naborum flugter. Et studie har højst 80.000 celler.
- **Glas blokerer solen** (soltimer): slået fra som standard, så solen når ind i rummet gennem vinduerne.
- **Stråler** pr. celle (128, 256 eller 512) og rummets **Refleksionsfaktorer** (loft 0,7, vægge 0,5, gulv 0,2 som standard) for dagslysfaktor og belysningsstyrke.
- **Mål**: en celle består, når den når værdien (en belysningsstyrkecelle i den andel af dagslystimerne, du angiver); et rum består, når den andel af dets areal, du angiver, består (0: hvor som helst i rummet).

Solen er projektets egen: Administrer → **Placering** fastsætter stedet, og dets tidszone og sommertid følger med (uden sted bruges Bukarest).

## Kør studiet

**Kør** beregner studiet. Et stort studie tager lidt tid: fremdriften vises, og **Annuller** stopper det uden at ændre noget. Resultaterne bliver i projektet; intet køres igen af sig selv. Når modellen eller studiet ændres, siger dialogen, at resultaterne er **forældede**: kør det igen.

For hvert rum giver tabellen **gennemsnit**, **minimum** og **maksimum**, **ensartethed** (minimum ÷ gennemsnit), den andel af arealet, der når målet, og om det består. Under et dagslysfaktor- eller belysningsstyrkestudie viser hvert rum også sit glasareal (W), glassets transmittans (τ), sin gennemsnitlige refleksion (R) og sin indvendigt reflekterede komponent (IRC).

**Vis i 3D** farver cellerne i 3D-visningen med signaturforklaringen i hjørnet: Ladybugs ti farver fra blå til rød (soltimer 0–7 t, dagslysfaktor 0–5 %, belysningsstyrke 0–2000 lx), eller grøn og rød, når studiet har et mål.

![Dagslysfaktoren i 3D, med taget skjult](shots/daylight-3d.webp)

## På planer, ark og i skemaer

Et studie tegnes på planerne for dets rums etage, på hvert rums gulv, med sin signaturforklaring og hvert rums gennemsnit ved siden af; da beregningskernen tegner det, udskrives det også på en plan placeret på et ark, og kommer med i PDF'en. Fjern fluebenet ved **Kortet på dets rums planer** for at holde et studie væk fra planerne; planerne viser det studie, der blev kørt sidst.

![Soltimer ved vintersolhverv, på planen](shots/daylight-plan.webp)

Skemaet **Dagslys pr. rum** opfører hvert rum i det sidst kørte studie (eller i det studie, der er navngivet i skemaet): de samme tal som i dialogen. **CSV** skriver hver celle: dens nummer, rum eller element, koordinater, normal, værdi og, med et mål, om den består.

## Sådan beregnes det

- **Solskinstimer**: for hver tidsprøve sendes én stråle fra cellen mod solen (op til 1500 m), som tælles med, når solen er over horisonten, ikke stryger langs cellens flade og ikke er blokeret.
- **Dagslysfaktor**: cellens stråler spredes over dens halvdel af himlen (cosinusvægtet) under CIE-standardens overskyede himmel, hvis luminans stiger fra horisonten til zenit som (1 + 2 sin α) / 3. En stråle, der når himlen, bidrager med sit felts lysstyrke; en, der rammer jorden under horisonten, bidrager med jordens lys (refleksion 0,2); en, der møder en udvendig flade, bidrager med dens lys (refleksion 0,2). Glas undervejs ganger med sin synlige transmittans. Stråler, der ender inde i cellens eget rum, overlades til den **indvendigt reflekterede komponent**, beregnet for hele rummet med BRE's split-flux-formel: IRC = τ W / (A (1 − R)) × (39 Rfw + 5 Rcw), hvor W er glasarealet, A alle rummets overflader, R deres gennemsnitlige refleksion, Rfw gulvets og den nedre væghalvdels refleksion, Rcw loftets og den øvre væghalvdels refleksion, og τ er glassets transmittans.
- **Belysningsstyrke**: de samme stråler under CIE's klare himmel for hver tidsprøve, skaleret til den klare himmels diffuse lys, plus den direkte sol gennem glas og solen reflekteret fra rummets gulv (efter samme split-flux-regel). En celles værdi er dens gennemsnit over dagslystimerne.

Et materiales **synlige lystransmittans** er dets glas' eget tal: i **Materialer** angives **Lystransmittans (VLT)** ud fra producentens data. Uden en sådan værdi tager Lapin den fra materialets udseende (klart glas: 0,70).
