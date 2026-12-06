---
title: Pereți din pământ (experimental)
order: 52.5
summary: Experimental. Pereți din pământ bătut, chirpici, vălătuci și blocuri de pământ presat: materialul lor, regulile prescriptive (grosime, zveltețe, goluri, densitatea pereților, soclu, centură) și verificările pe baza calculului structural, cu metode publice și valorile tale.
---

> **Experimental.** Valori orientative și metode publice; nu înlocuiește proiectarea de către un inginer calificat; Ciuntuc BIM Studio nu își asumă nicio răspundere pentru rezultate.

**Pereți din pământ…** din grupul **Pământ (experimental)** al tab-ului **Structură** deschide pereții din pământ ai proiectului: fiecare cu regulile prescriptive, măsurate pe model, și cu verificările de proiectare, calculate pe baza [calculului structural](analysis.md).

![Dialogul Pereți din pământ](shots/earth-walls.webp)

Lapin **nu vine cu valori din norme** și nici cu text sau tabele din vreo normă. Verificările sunt metode inginerești publice pentru zidăria nearmată, aplicate pământului; fiecare coeficient și fiecare limită sunt ale tale, introduse din norma sau ghidul după care proiectezi. Unde Lapin are o valoare implicită, ea este o valoare rotundă, orientativă, a lui Lapin și spune asta.

## Materialul din pământ

Un material este din pământ când numele sau categoria lui o spun (pământ bătut, rammed earth, pisé, Stampflehm, tapial, taipa, chirpici, adobe, mud brick, Lehmstein, vălătuci, cob, bauge, CSEB, CEB, BTC, pământ ușor, Leichtlehm, paiantă, tencuială de pământ) sau când are setul propriu al lui Lapin, **Lapin_Earth**. Un material IFC importat cu un astfel de nume este citit ca pământ doar pentru verificări; pereților importați nu li se adaugă nimic. Până când îi dați o culoare proprie, un material din pământ este desenat într-un ocru cald (#b3875c, culoarea unui perete de pământ bătut), aspru și mat în 3D și în randări; culoarea pe care o setați în material are întotdeauna prioritate.

Tab-ul **Materiale** al dialogului listează materialele din pământ și valorile lor, fiecare cu locul de unde a fost citită:

![Valorile unui material din pământ](shots/earth-material.webp)

- **Tehnică**: pământ bătut, chirpici, vălătuci, blocuri de pământ presat (CSEB), pământ ușor, paiantă, tencuială de pământ. Ultimele trei nu sunt portante.
- **fc**: rezistența la compresiune (MPa), caracteristică sau încercată; **ft**: rezistența la întindere din încovoiere (0 sau gol: fără întindere); **c** și **μ**: coeziunea și frecarea pe rosturi sau straturi; **E** (MPa); **densitatea** (kg/m³).
- **Stabilizator** (niciunul, ciment, var, altul), **Încercat** și clasele de rezistență și de utilizare, așa cum le numești.
- **Valori orientative** completează fc și densitatea tehnicii din cercetarea publică: pământ bătut fc 0,9 MPa (Bui & Morel 2014: 0,9–1,35 MPa), densitate 1900 kg/m³ (Gerard et al. 2015: 1732–2020 kg/m³); chirpici 0,77 MPa (Varum et al.: panouri 0,77–1,57 MPa); vălătuci 1,45 MPa și 1676 kg/m³ (teze Plymouth, neverificat); CSEB 1,5 MPa (Auroville Earth Institute, în stare umedă, neverificat). Valorile tale au întotdeauna prioritate.

Fără un E propriu, E-ul materialului este **K_E · fc**, cu K_E 150 implicit (raportul E/fc al pământului bătut după Bui & Morel 2014, orientativ; **Valori pentru pământ → K_E**). ν este 0,22 (Bui & Morel 2014). Fiecare schimbare este un pas de anulare (`earth.setMaterial`).

## În calcul

Pereții din pământ sunt calculați ca plăci, ca pereții de zidărie: liniar elastici, izotropi, cu E-ul materialului. Pământul nu preia întinderi; plăcile elastice nu modelează asta, iar verificările de mai jos țin seama de ea. E-ul mic al pământului face pereții moi, așa că plăcile mai rigide de pe ei preiau mai mult din încărcare: notele calculului o spun. Un perete care nu spune nimic despre încărcarea lui este luat ca portant când e din pământ, ca la zidărie.

**Verificările** calculului listează pereții din pământ în tabelul pereților, iar **Colorează modelul după gradul de utilizare** îi colorează, cu avertismentul sub legendă:

![Pereți din pământ colorați după gradul de utilizare](shots/earth-utilisation.webp)

## Verificările și de unde vine fiecare

Fiecare verificare citește eforturile fiecărui perete la bază, la jumătatea înălțimii și la vârf în fiecare combinație (cele ultime; cele caracteristice în formatul cu rezistențe admisibile) și o păstrează pe cea mai defavorabilă.

- **Rezistența de calcul** f_d după **formatul de siguranță** ales: **Coeficienți parțiali** f / γM (γM 2,0 implicit: valoarea rotundă, orientativă, a lui Lapin, nu a vreunei norme), **Reducerea capacității** φ · f (φ la compresiune, forfecare și încovoiere: ale tale, fără valoare implicită), **Rezistențe admisibile** f / FS (FS al tău, fără valoare implicită; citește combinațiile caracteristice). Fără coeficientul lui, un format nu verifică nimic și spune asta.
- **Compresiunea la vârf și la bază**: o secțiune care nu preia întinderi duce N la o excentricitate e doar pe lățimea t − 2e, deci N_Rd = Φ · f_d · l · t cu Φ = 1 − 2e/t, e = m/n + ea (ea = t/30 implicit). Este blocul de tensiuni din manuale pentru un material fără întindere (analiza zidăriei a lui Heyman).
- **Compresiunea cu zveltețe la jumătatea înălțimii**, după **metoda Φ** aleasă: **Flambaj elastic (ca zidăria)**, reducerea pe care o folosesc verificările de zidărie ale lui Lapin, aplicată prin analogie; **Simplificat**: Φ = a − b (h_ef/t)², cu a și b ale tale; **Tabelul tău k**: Φ = k(h_ef/t, e/t), tabelul tău, interpolat. h_ef = ρ h, cu ρ 1 implicit (înălțimea liberă).
- **Lunecarea** în planul peretelui: legea frecării a lui Coulomb pe un rost sau strat, τ = c + μσ pe lungimea comprimată (toată lungimea cât timp e ≤ l/6, altfel 3(l/2 − e)); V_Rd = coeficient · τ · t · l_c. **Hidroizolație la bază** ia acolo μ = 0; **Limita forfecării** limitează τ.
- **Încovoierea în planul peretelui** cu N: zona comprimată un bloc dreptunghiular de α f_d (α 0,85 implicit, al lui Lapin), x = N/(α f_d t), M_Rd = N (l − x)/2.
- **Încovoierea din planul peretelui**, pe metru: același bloc pe grosime, m_Rd = n (t − x)/2. **Ia în calcul un ft încercat** adaugă m_Rd elastic al lui Navier, f_t,d t²/6 + n t/6, și se ia cel mai mare.
- **Strivirea sub o bară** care reazemă pe perete (o grindă, o buiandrugă, o grindă de planșeu): σ = F/(b a) ≤ f_d, cu toată forța capătului, b lățimea barei și a lungimea de rezemare (grosimea peretelui implicit).

## Regulile prescriptive

Se măsoară pe model la fiecare cerere, fiecare față de limita pe care o dai în **Valori pentru pământ → Limitele regulilor prescriptive** (nu vine niciuna: goală, o regulă e măsurată și nu primește verdict):

![Valorile pentru pământ](shots/earth-values.webp)

- **Grosime**: a miezului.
- **Zveltețe h/t**: h înălțimea peretelui fără zona de centură.
- **Lungime nesprijinită L/t**: cea mai lungă porțiune între pereții care îl rigidizează (care îl întâlnesc la 60° sau mai mult, de cel puțin **Lungimea peretelui de rigidizare**); regula îi numește.
- **Niveluri** cu pereți din pământ și **Înălțimea peretelui**.
- **Goluri**: cel mai lat, suma lor raportată la lungimea peretelui, cea mai mică distanță până la un colț, cel mai îngust spalet între două.
- **Densitatea pereților pe direcție**: aria în plan (L · t) a pereților din pământ pe X și pe Y (±30°) raportată la planșeele nivelului.
- **Centură**: o zonă de centură în vârful tipului peretelui sau o grindă de-a lungul vârfului lui; **Centura este obligatorie** o face regulă.
- **Înălțimea soclului**: zonele de jos ale tipului dintr-un material care nu e pământ (o zonă de soclu din beton).

Un perete din pământ pe un soclu de beton, sub o centură, este un tip obișnuit de perete cu zone: **Adaugă tipurile de pereți orientative** adaugă patru, orientative: Rammed earth 450 on concrete plinth, Adobe 400 + earth plaster 2 × 20, Cob 500, CSEB 300 + lime plaster.

## Proprietățile peretelui și tabelul

Un perete din pământ selectat arată **Verificări pământ (experimental)** în proprietăți: regulile, verificările și avertismentul. Un tabel de tipul **Earth walls (experimental)** pune tabelul pe o planșă și în PDF, cu avertismentul în ultimul rând.

Totul este derivat din model la fiecare cerere, niciodată stocat. Fiecare schimbare a valorilor pentru pământ este un pas de anulare (`earth.setProject`); un invitat al unei sesiuni partajate care are voie să editeze le poate schimba și el.
