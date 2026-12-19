---
title: Jordvægge (eksperimentel)
order: 52.5
summary: Eksperimentel. Vægge af stampet lerjord, adobe, cob og komprimerede jordblokke: deres materiale, deres præskriptive regler (tykkelse, slankhed, åbninger, vægtæthed, sokkel, ringbjælke) og deres kontroller ud fra konstruktionsberegningen, efter offentlige metoder med dine egne værdier.
---

> **Eksperimentel.** Vejledende værdier og offentlige metoder; erstatter ikke en projektering udført af en kvalificeret ingeniør; Ciuntuc BIM Studio påtager sig intet ansvar for resultaterne.

**Jordvægge…** i gruppen **Jord (eksperimentel)** på fanen **Konstruktion** åbner projektets jordvægge: hver med sine præskriptive regler, målt på modellen, og sine eftervisningskontroller, beregnet ud fra [konstruktionsberegningen](analysis.md).

![Dialogen Jordvægge](shots/earth-walls.webp)

Lapin leverer **ingen normværdier** og ingen tekst eller tabel fra nogen norm. Kontrollerne er offentlige ingeniørmetoder til uarmeret murværk anvendt på jord; hver faktor og hver grænse er din egen, indtastet fra den norm eller vejledning, du projekterer efter. Hvor Lapin har en standardværdi, er det en egen, afrundet, vejledende værdi, og det fremgår.

## Jordmaterialet

Et materiale er jord, når dets navn eller kategori siger det (rammed earth, pisé, Stampflehm, pământ bătut, tapial, taipa, adobe, mud brick, Lehmstein, chirpici, vălătuci, cob, bauge, CSEB, CEB, BTC, light earth, Leichtlehm, wattle and daub, earth plaster), eller når det bærer Lapins eget sæt **Lapin_Earth**. Et importeret IFC-materiale med et sådant navn læses kun som jord til kontrollerne; intet tilføjes til de importerede vægge. Indtil du selv giver et jordmateriale en farve, tegnes det i en varm okker (#b3875c, farven på en stampet jordvæg) med et ru, mat udseende i 3D og i renderinger; den farve, du vælger i materialet, vinder altid.

Fanen **Materialer** i dialogen oplister jordmaterialerne og deres værdier, hver med oplysning om, hvor den er læst fra:

![Et jordmateriales værdier](shots/earth-material.webp)

- **Teknik**: stampet lerjord, adobe, cob, komprimerede jordblokke (CSEB), let ler, lerklinet fletværk, lerpuds. De sidste tre er ikke bærende.
- **fc**: trykstyrken (MPa), karakteristisk eller prøvet; **ft**: bøjningstrækstyrken (0 eller tom: intet træk); **c** og **μ**: kohæsion og friktion i liggefuger eller lag; **E** (MPa); **densiteten** (kg/m³).
- **Stabilisator** (ingen, cement, kalk, anden), **Prøvet**, samt styrke- og anvendelsesklasser, som du navngiver dem.
- **Vejledende værdier** udfylder teknikkens fc og densitet fra offentlig forskning: stampet lerjord fc 0,9 MPa (Bui & Morel 2014: 0,9–1,35 MPa), densitet 1900 kg/m³ (Gerard et al. 2015: 1732–2020 kg/m³); adobe 0,77 MPa (Varum et al.: murstykker 0,77–1,57 MPa); cob 1,45 MPa og 1676 kg/m³ (Plymouth-afhandlinger, uverificeret); CSEB 1,5 MPa (Auroville Earth Institute, våd, uverificeret). Dine egne værdier vinder altid.

Uden eget E er materialets E lig **K_E · fc**, med K_E 150 som standard (Bui & Morel 2014's E/fc for stampet lerjord, vejledende; **Jordværdier → K_E**). ν er 0,22 (Bui & Morel 2014). Hver ændring er ét fortryd-trin (`earth.setMaterial`).

## I analysen

Jordvægge analyseres som skaller, ligesom murede vægge: lineært elastiske, isotrope, med materialets E. Jord optager intet træk; de elastiske skaller modellerer ikke det, og kontrollerne nedenfor tager højde for det. Jordens lave E gør væggene bløde, så stivere dæk på dem trækker mere af lasten til sig: kørslens noter siger det. En væg, der intet siger om sin last, regnes som bærende, når den er af jord, ligesom ved murværk.

Analysens **Kontroller** oplister jordvæggene i væggenes tabel, og **Farv modellen efter udnyttelse** farver dem, med bemærkningen under signaturforklaringen:

![Jordvægge farvet efter udnyttelse](shots/earth-utilisation.webp)

## Kontrollerne, og hvor hver enkelt kommer fra

Hver kontrol læser kræfterne i hver væg ved dens fod, midterhøjde og top i hver kombination (de ultimative; de karakteristiske i formatet tilladelig spænding) og beholder den værste.

- **Regningsmæssig styrke** f_d efter det **sikkerhedsformat**, du vælger: **Partialkoefficienter** f / γM (γM 2,0 som standard: Lapins afrundede, vejledende værdi, ikke en norms), **Kapacitetsreduktion** φ · f (φ for tryk, forskydning og bøjning: dine egne, ingen standard), **Tilladelig spænding** f / FS (FS din egen, ingen standard; læser de karakteristiske kombinationer). Uden sin faktor kontrollerer et format intet og siger det.
- **Tryk ved top og fod**: et tværsnit uden træk optager N med excentriciteten e kun over bredden t − 2e, så N_Rd = Φ · f_d · l · t med Φ = 1 − 2e/t, e = m/n + ea (ea = t/30 som standard). Dette er lærebogens spændingsblok for et materiale uden træk (Heymans analyse af murværk).
- **Tryk med slankhed ved midterhøjde**, efter den **Φ-metode**, du vælger: **Elastisk søjleudbøjning (som murværk)**, den reduktion Lapins murværkskontroller bruger, anvendt analogt på jord; **Forenklet**: Φ = a − b (h_ef/t)², med dine a og b; **Din k-tabel**: Φ = k(h_ef/t, e/t), din tabel, interpoleret. h_ef = ρ h, med ρ 1 som standard (den frie højde).
- **Glidning** i væggens plan: Coulombs friktionslov i en fuge eller et lag, τ = c + μσ over den trykkede længde (hele længden mens e ≤ l/6, ellers 3(l/2 − e)); V_Rd = faktor · τ · t · l_c. **Fugtspærre ved foden** sætter μ = 0 der; **Forskydningsloft** begrænser τ.
- **Bøjning i væggens plan** med N: den trykkede zone som en rektangulær blok med α f_d (α 0,85 som standard, Lapins værdi), x = N/(α f_d t), M_Rd = N (l − x)/2.
- **Bøjning ud af væggens plan**, pr. meter: samme blok over tykkelsen, m_Rd = n (t − x)/2. **Lad et prøvet ft tælle med** tilføjer Naviers elastiske m_Rd = f_t,d t²/6 + n t/6, og den største tages.
- **Tryk under en stang**, der hviler på væggen (en bjælke, en overligger, en strø): σ = F/(b a) ≤ f_d, med hele endekraften, b stangens bredde og a vederlagslængden (væggens tykkelse som standard).

## De præskriptive regler

Måles på modellen ved hver forespørgsel, hver imod den grænse, du angiver under **Jordværdier → Grænser for de præskriptive regler** (ingen medfølger: er den tom, måles reglen og får ingen bedømmelse):

![Jordværdierne](shots/earth-values.webp)

- **Tykkelse**: kernens tykkelse.
- **Slankhed h/t**: h er væggens højde minus dens ringbjælkezone.
- **Ikke-understøttet længde L/t**: det længste stykke mellem vægge, der afstiver den (møder den i 60° eller mere og har mindst **Afstivende væglængde**); reglen navngiver dem.
- **Etager** med jordvægge, og **Væghøjde**.
- **Åbninger**: den bredeste, deres sum over væggens længde, den mindste afstand til et hjørne, den smalleste pille mellem to.
- **Vægtæthed pr. retning**: jordvæggenes areal i plan (L · t) langs X og langs Y (±30°) over etagens gulve.
- **Ringbjælke**: en ringbjælkezone øverst i væggens type eller en bjælke langs dens top; **En ringbjælke er påkrævet** gør det til en regel.
- **Sokkelhøjde**: typens nederste zoner af et materiale, der ikke er jord (en betonsokkelzone).

En jordvæg på en betonsokkel under en ringbjælke er en almindelig vægtype med zoner: **Tilføj de vejledende vægtyper** tilføjer fire, vejledende: Stampet lerjord 450 på betonsokkel, Adobe 400 + lerpuds 2 × 20, Cob 500, CSEB 300 + kalkpuds.

## Væggens egenskaber og skemaet

En markeret jordvæg viser **Jordkontroller (eksperimentel)** i sine egenskaber: dens regler, dens kontroller og bemærkningen. Et skema af arten **Jordvægge (eksperimentel)** lægger tabellen på et ark og i PDF'en, med bemærkningen i sin sidste række.

Alt sammen udledes fra modellen ved hver forespørgsel og gemmes aldrig. Hver ændring af jordværdierne er ét fortryd-trin (`earth.setProject`); en gæst i en delt session, som må redigere, kan også ændre dem.
