---
title: Jordväggar (experimentell)
order: 52.5
summary: Experimentell. Väggar av stampjord, adobe, lerhalm (cob) och komprimerade jordblock: deras material, föreskrivna regler (tjocklek, slankhet, öppningar, väggtäthet, sockel, krönbalk) och kontroller över strukturanalysen, enligt allmänna metoder med dina egna värden.
---

> **Experimentell.** Riktvärden och allmänna metoder; ersätter inte projektering av en behörig konstruktör; Ciuntuc BIM Studio tar inget ansvar för resultaten.

**Jordväggar…** i gruppen **Jord (experimentell)** på fliken **Konstruktion** öppnar projektets jordväggar: var och en med sina föreskrivna regler, mätta på modellen, och sina konstruktionskontroller, beräknade utifrån [strukturanalysen](analysis.md).

![Dialogrutan Jordväggar](shots/earth-walls.webp)

Lapin levererar **inga normvärden** och ingen text eller tabell från någon standard. Kontrollerna är allmänna beräkningsmetoder för oarmerat murverk, tillämpade på jord; varje faktor och varje gräns är din egen, inmatad från den standard eller vägledning du projekterar efter. Där Lapin har ett standardvärde är det ett eget avrundat riktvärde, och detta anges.

## Jordmaterialet

Ett material räknas som jord när dess namn eller kategori anger det (stampjord, rammed earth, pisé, Stampflehm, pământ bătut, tapial, taipa, adobe, mud brick, Lehmstein, chirpici, vălătuci, cob, bauge, CSEB, CEB, BTC, lättjord, Leichtlehm, lerklining, lerputs), eller när det har Lapins egen egenskapsuppsättning **Lapin_Earth**. Ett importerat IFC-material med ett sådant namn läses som jord endast för kontrollerna; inget läggs till i de importerade väggarna. Tills du ger ett jordmaterial en egen färg ritas det i en varm ockra (#b3875c, färgen på en stampjordsvägg) med ett grovt, matt utseende i 3D och vid rendering; färgen du ställer in i materialet gäller alltid i första hand.

Fliken **Material** i dialogrutan listar jordmaterialen och deras värden, vart och ett med uppgift om varifrån det hämtats:

![Värden för ett jordmaterial](shots/earth-material.webp)

- **Teknik**: stampjord, adobe, lerhalm (cob), komprimerade jordblock (CSEB), lättjord, lerklining, lerputs. De tre sista är inte bärande.
- **fc**: tryckhållfasthet (MPa), karakteristisk eller provad; **ft**: böjdraghållfasthet (0 eller tomt: ingen draghållfasthet); **c** och **μ**: kohesion och friktion i fogar eller stampade skikt; **E** (MPa); **densitet** (kg/m³).
- **Stabiliseringsmedel** (inget, cement, kalk, annat), **Provat**, samt hållfasthets- och användningsklasser så som du namnger dem.
- **Riktvärden** fyller i teknikens fc och densitet från publicerad forskning: stampjord fc 0,9 MPa (Bui & Morel 2014: 0,9–1,35 MPa), densitet 1900 kg/m³ (Gerard et al. 2015: 1732–2020 kg/m³); adobe 0,77 MPa (Varum et al.: murkroppar 0,77–1,57 MPa); cob 1,45 MPa och 1676 kg/m³ (Plymouth-avhandlingar, overifierade); CSEB 1,5 MPa (Auroville Earth Institute, våt, overifierad). Dina egna värden gäller alltid i första hand.

Utan ett eget E är materialets E lika med **K_E · fc**, där K_E är 150 som standard (Bui & Morel 2014:s E/fc för stampjord, riktvärde; **Jordvärden → K_E**). ν är 0,22 (Bui & Morel 2014). Varje ändring är ett ångringssteg (`earth.setMaterial`).

## I analysen

Jordväggar analyseras som skalelement, på samma sätt som murade väggar: linjärelastiska, isotropa, med materialets E. Jord tar ingen dragning; de elastiska skalelementen modellerar inte det, utan kontrollerna nedan hanterar det. Jordens låga E gör väggarna veka, så styvare bjälklag ovanpå dem tar mer av lasten: körningens anmärkningar anger detta. En vägg som inte anger något om sin lastbärande funktion antas vara bärande när den är av jord, precis som för murverk.

Analysens **Kontroller** listar jordväggarna i väggtabellen, och **Färglägg modellen efter utnyttjande** färglägger dem, med anmärkningen under teckenförklaringen:

![Jordväggar färglagda efter utnyttjandegrad](shots/earth-utilisation.webp)

## Kontrollerna och varifrån varje kontroll kommer

Varje kontroll läser krafterna i varje vägg vid dess fot, halva höjd och överkant i varje lastkombination (brottgränstillståndets kombinationer; de karakteristiska vid tillåten spänning) och behåller det ogynnsammaste värdet.

- **Dimensionerande hållfasthet** f_d enligt det **säkerhetsformat** du väljer: **Partialkoefficienter** f / γM (γM 2,0 som standard: Lapins avrundade riktvärde, inte från en norm), **Kapacitetsreduktion** φ · f (φ för tryck, skjuvning och böjning: ditt eget värde, inget standardvärde), **Tillåten spänning** f / FS (FS ditt eget värde, inget standardvärde; läser de karakteristiska kombinationerna). Utan sin faktor kontrollerar ett format ingenting och anger det.
- **Tryck vid överkant och fot**: ett tvärsnitt utan draghållfasthet bär N med excentriciteten e endast över bredden t − 2e, så N_Rd = Φ · f_d · l · t med Φ = 1 − 2e/t, e = m/n + ea (ea = t/30 som standard). Detta är lärobokens spänningsblock för ett material utan draghållfasthet (Heymans murverksanalys).
- **Tryck med slankhet vid halva höjden**, enligt den **Φ-metod** du väljer: **Elastisk knäckning (som murverk)**, den reduktion som Lapins murverkskontroller använder, tillämpad på jord genom analogi; **Förenklad**: Φ = a − b (h_ef/t)², med dina värden på a och b; **Din k-tabell**: Φ = k(h_ef/t, e/t), din tabell, interpolerad. h_ef = ρ h, med ρ = 1 som standard (den fria höjden).
- **Glidning** i väggens plan: Coulombs friktionslag i en fog eller ett skikt, τ = c + μσ över den tryckta längden (hela längden så länge e ≤ l/6, annars 3(l/2 − e)); V_Rd = faktor · τ · t · l_c. **Fuktisoleringsmembran vid foten** sätter μ = 0 där; **Skjuvspänningstak** begränsar τ.
- **Böjning i väggens plan** med N: den tryckta zonen är ett rektangulärt block med α f_d (α 0,85 som standard, Lapins värde), x = N/(α f_d t), M_Rd = N (l − x)/2.
- **Böjning vinkelrätt mot väggens plan**, per meter: samma block över tjockleken, m_Rd = n (t − x)/2. **Låt ett provat ft räknas** lägger till Naviers elastiska m_Rd = f_t,d t²/6 + n t/6, och det största värdet tas.
- **Upplagstryck under en stång** som vilar på väggen (en balk, en överliggare, en bjälke): σ = F/(b a) ≤ f_d, med ändens hela kraft, b stångens bredd och a upplagslängden (väggens tjocklek som standard).

## De föreskrivna reglerna

Mäts på modellen vid varje förfrågan, var och en mot den gräns du anger i **Jordvärden → Gränser för föreskrivna regler** (inga gränser levereras: är ett fält tomt mäts regeln men får inget omdöme):

![Jordvärdena](shots/earth-values.webp)

- **Tjocklek**: kärnans.
- **Slankhet h/t**: h är väggens höjd minus dess krönbalkszon.
- **Ostödd längd L/t**: den längsta sträckan mellan väggar som stagar den (som ansluter i 60° eller mer och är minst **Stagande vägglängd**); regeln namnger dem.
- **Våningsplan** med jordväggar och **Vägghöjd**.
- **Öppningar**: den bredaste, deras summa över väggens längd, det minsta avståndet till ett hörn och den smalaste pelaren mellan två öppningar.
- **Väggtäthet per riktning**: jordväggarnas planarea (L · t) längs X och längs Y (±30°) delad med våningsplanets golvarea.
- **Krönbalk**: en krönbalkszon överst i väggtypen eller en balk längs dess överkant; **Krönbalk krävs** gör det till en regel.
- **Sockelhöjd**: väggtypens understa zoner av ett material som inte är jord (en betongsockelzon).

En jordvägg på en betongsockel under en krönbalk är en vanlig zonindelad väggtyp: **Lägg till riktväggstyperna** lägger till fyra stycken som riktvärden: Stampjord 450 på betongsockel, Adobe 400 + lerputs 2 × 20, Cob 500, CSEB 300 + kalkputs.

## Väggens egenskaper och förteckningen

En markerad jordvägg visar **Jordkontroller (experimentell)** i sina egenskaper: sina regler, sina kontroller och anmärkningen. En förteckning av typen **Jordväggar (experimentell)** lägger tabellen på en ritning och i PDF:en, med anmärkningen i sin sista rad.

Allt detta beräknas från modellen vid varje förfrågan och lagras aldrig. Varje ändring av jordvärdena är ett ångringssteg (`earth.setProject`); en gäst i en delad session som har redigeringsrätt kan också ändra dem.
