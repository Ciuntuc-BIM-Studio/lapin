---
title: Armare simplă
order: 52
summary: Armătura desenată pe secțiuni și planuri, bare pe muchiile unui element, formele tale de bare, secțiuni transversale tăiate unde apeși, lista de îndoire după standardul tău și BVBS.
---

Tabul **Armare simplă** desenează armătura așa cum se face un extras: bare ca forme cu dimensiunile lor, etrieri distribuiți pe o grindă, mărci în baloane și un tabel care le adună. Merge pe orice vedere: o secțiune, un plan, o fațadă.

![Tabul Armare simplă](shots/ribbon-rebar.webp)

## O secțiune acolo unde lucrezi

Armarea are nevoie de secțiunea transversală lângă cea longitudinală. **Secțiune aici** le face pe amândouă: alegi o grindă, un stâlp sau un perete în vederea în care ești, iar acolo unde apeși se taie o secțiune *transversală*, perpendiculară pe axa lui, desenată lângă punctul apăsat, în aceeași vedere, cu o jumătate de metru din ce e în jur (placa, stâlpul). Un stâlp se taie orizontal, la înălțimea apăsată. Apasă înăuntrul tăieturii elementului, nu doar pe muchia ei: într-o secțiune sau o fațadă, ca în plan, clicul ia elementul a cărui tăietură îl cuprinde.

Vederea inserată urmărește elementul: muți grinda și secțiunea se mută cu ea. Tragi inserarea de gripul ei; proprietățile îi dau un factor de scară și un chenar. **Secțiune transversală** face aceeași secțiune ca vedere de sine stătătoare, iar **Vedere inserată** pune orice vedere existentă în cea în care ești, la mărime reală și la scara gazdei, ca barele desenate peste ea să se potrivească pe beton. Vederile inserate nu sunt doar ale armării: **Vedere → Vedere inserată** merge în orice plan, secțiune sau fațadă, cu o scară și un decupaj proprii (vezi [Vederi inserate](views.md#vederi-inserate)).

![Secțiunea longitudinală a unei grinzi cu secțiunea transversală inserată și armătura ei](shots/rebar-section.webp)

## Bare

**Bară dreaptă**, **Bară în L**, **Bară în U**, **Etrier**, **Agrafă** și **Bară polilinie** se pun cu un clic (polilinia prin vârfurile ei). Fiecare e o formă cu parametri: tragi de un grip și dimensiunea lui urmează; o scrii în panoul de proprietăți, în milimetri. Barele se desenează cu grosimea lor, într-o culoare pentru fiecare diametru (Setări armare), și se îndoaie la raza cerută de SR EN 1992-1-1: dorn de 4Ø până la Ø16, 7Ø peste.

Ciocurile se dau la fiecare capăt: 90°, 135° sau 180°, cu lungimea dreaptă din practică (12Ø, 10Ø, 5Ø, niciodată sub 50 mm), pe cealaltă parte când ceri. Un etrier se naște cu două ciocuri de 135° întoarse înăuntru.

**Gripurile de ancoraj.** O bară selectată, văzută din față, arată, pe lângă gripurile ei, romburi portocalii care stau *în afara* ei la distanța **acoperirii**: unul la origine și câte unul la fiecare capăt liber (un capăt cu cioc nu are). Ele țin locul feței cofrajului: trage unul pe tăietura elementului — colțul, fața; desenul prinde acolo — și bara se oprește la acoperire înăuntru. Ancorajul capătului dă lungimea barei și, la o bară L sau U, aduce ultimul ei braț la acoperire înăuntrul feței de-a lungul căreia merge, așa că pus pe colțul cofrajului brațul se termină la acoperire înăuntrul ambelor fețe; cel al originii mută toată bara. Acoperirea e a barei, scrisă în câmpul **Acoperire** din proprietăți (golește-l ca să revii), altfel acoperirea etrierilor de pe tipul gazdei plus etrierul, altfel cea din Setări armare; câmpul spune de unde vine. O altă acoperire tastată lasă ancorele unde sunt, cum rămâne și cofrajul: bara intră (sau iese) astfel încât noua acoperire să fie păstrată perpendicular pe fiecare față; un U prins de colțul unui perete își ține ancorele pe colț, iar spatele și picioarele lui se scurtează.

**Bară în secțiune** e o bară văzută din capăt: un punct de diametrul ei, cu lungimea pe care o are de-a lungul barei. **Aceeași bară în secțiune** pune bara selectată ca punct în altă parte, fără s-o numere de două ori. **Repetare**, în proprietăți, repetă o bară la câțiva milimetri, ca barele unui rând dintr-o secțiune transversală.

Balonul mărcii arată numărul mărcii și ce e bara: `4Ø12 L=2450`. Tragi balonul unde se citește mai bine. Dacă tragi mânerul liniei de legătură (mijlocul ei, sau cotul când are unul), linia se mută împreună cu balonul; cu **Alt** apăsat îndoi doar linia, balonul rămânând pe loc.

Stilul **etichetei** spune ce scrie și unde stă: jetoanele ei în ordine (număr, diametru, pas, lungime, marcă, oțel, text liber), balonul, dacă textul merge orizontal, pe direcția barelor sau la un unghi, pe ce parte a barelor stă și la câți milimetri de ele, linia de indicație. Se dă în **Setări armare** pentru fiecare fel (bare, etrierii de pe tip, barele stâlpului, distribuții), pe un tip lângă etrierii lui și pe o bară în proprietățile ei, cel mai specific câștigând. Un balon nu se desenează niciodată fără marcă. Etichetele etrierilor de pe tip, ale barelor stâlpului și ale unei bare văzute în altă vedere au și ele gripuri: tragi una și își ține locul pe acea vedere (**Pune eticheta la loc** din proprietăți o întoarce); până atunci, etichetele care s-ar întâlni se înșiră una sub alta în ordinea mărcilor.

O **distribuție** — etrierii de pe tip, etrierii pe traseu — se marchează ca un **șir de cotă** fără valori: o linie paralelă cu barele, în afara lor, cu câte o liniuță scurtă acolo unde o taie fiecare bară și la capete, eticheta deasupra liniei pe direcția ei, balonul lipit de capătul de început. Trage balonul unde se citește mai bine; trage mijlocul șirului ca să-l depărtezi de bare. **Marcată prin** din stilul etichetei oprește șirul și lasă textul cu balonul lângă bare. **Linia de indicație** poate lipsi, poate fi una singură sau câte una la fiecare bară văzută ca punct (implicit la barele din secțiunea transversală: o bară, o linie; peste șaisprezece, doar la capete și la mijloc). Trage mijlocul unei linii de indicație ca să o îndoi acolo; cotul are apoi gripul lui, iar Ctrl/⌘-clic pe el îl scoate.

**Locul unei etichete e al vederii.** Aceeași bară e etichetată în fiecare vedere care o arată, iar fiecare etichetă se așază și se rotește acolo, singură. O etichetă selectată are, după capătul textului, un **grip rotund de rotire**: trage-l în jur și textul se rotește doar în vederea aceasta, prinzându-se de orizontală și de direcția barelor (Ctrl/⌘-clic pe el îi dă înapoi **Textul merge** al barei, care rămâne implicit în orice vedere unde nu l-ai rotit). Așa, textul unei bare poate sta orizontal în plan și pe direcția barei în secțiune. Pe un șir de cotă, textul are gripul lui: trage-l de-a lungul șirului ca să-l aluneci acolo (dincolo de capătul șirului, șirul se prelungește sub el), sau în afara șirului ca să-l pui lângă el, orizontal, pe un umăr scurt, cu o linie de indicație înapoi la șir. Etichetele înghesuite în secțiunea unui perete subțire se pot astfel depărta sau scoate pe hârtia liberă. Trage-l înapoi pe șir ca să-l pui din nou pe șir. Un script le așază cu `rebar.placeLabel {viewId, owner, key, direction, slide, text}` (eticheta proprie a unei bare cu `rebar.update {label: {direction, slide, text}}`).

![Cele patru seturi ale unui perete în planul lui de structură: o etichetă alunecată pe șirul ei, una pusă lângă el pe un umăr, una rotită](shots/rebar-label-places.webp)

Lungimile sunt cele nominale, măsurate pe axa barei între colțuri, cu ciocurile; lungimea desfășurată, pe îndoituri, e spusă în panoul de proprietăți.

**Taie bara** taie o bară longitudinală mai lungă decât lungimea la care se livrează (12 m sau 6 m, în **Setări armare**). Unde se suprapun cele două bucăți e decizia ta, nu a lui Lapin: o bară de jos se înnădește lângă reazeme, una de sus departe de ele. Așa că zona de suprapunere o dai tu: apeși pe bară la un capăt al suprapunerii, apoi la celălalt; sau apeși unde se termină prima bară și scrii lungimea suprapunerii (800 pentru 800 mm), măsurată pe bară; Enter sau Escape după primul clic termină **lungimea de suprapunere** din setări (50Ø dacă nu e dată) la acel clic. În proprietățile barei aceeași zonă se scrie ca **Suprapunerea de la … până la …** în milimetri de la începutul barei, cu lungimea suprapunerii alături (dacă o schimbi, „până la” rămâne și se mută „de la”); prima bară se termină la *până la*, a doua începe la *de la*, iar cele două lungimi se arată în timp ce scrii, înainte de **Taie bara**. Prima păstrează marca și ciocul de la început, a doua primește marca următoare și ciocul de la capăt, iar extrasul le numără ca două mărci cu lungimile lor. A doua bucată se desenează puțin lângă prima, ca suprapunerea să se citească. O bară peste lungimea de livrare e semnalată în proprietăți, iar **Taie la lungimea de livrare** termină suprapunerea la lungimea de livrare, ca prima bucată să fie exact atât de lungă.

## Forme de bare ale tale

Formele din grupul **Bare** sunt cele din Eurocod. O firmă care urmează alt standard (BS 8666, ISO 4066, unul german sau american) sau are propria listă de coduri de formă le face în **Armare simplă → Forme de bare…**. Dialogul arată formele **Ale acestui proiect** (cu câte bare folosesc fiecare) și pe cele **Ale Lapin**, și are **Nou**, **Importă…** și **Exportă…**.

O formă are:

- un **Cod**, așa cum îl numește standardul tău (21, 11, 41…), un **Nume** și **Standardul** din care face parte;
- **Parametri**: o cheie (A, B, C…), o etichetă, o valoare **Implicit** și una **Minim**, în unitatea de lungime a proiectului;
- **Brațe**: **Lungimea** fiecărui braț, care e cheia unui parametru (`A`) sau o formulă (`A - 2 * R1`), și **Întoarcerea** în grade, în sens trigonometric, de la acel braț la următorul (ultimul n-are);
- un **cârlig** opțional la fiecare capăt: 90°, 135° sau 180°.

**Previzualizarea** de alături e desenul formei făcut de motor, refăcut pe măsură ce scrii. Dacă definiția nu poate fi citită (o cheie care nu e parametru, o întoarcere pe care motorul n-o poate îndoi), spune de ce, cu roșu, iar **Salvează** așteaptă. **Adaugă în proiect** (sau **Salvează**) o păstrează; **Șterge** o scoate, iar barele ei își păstrează propria copie.

![Forme de bare: forma 21 din BS 8666 cu parametrii, brațele și desenul ei](shots/rebar-shapes.webp)

O formă se folosește cu unealta **Bara unei forme** (printre uneltele mici ale grupului **Bare**): alegi forma în bara liniei de comandă și apeși unde vine bara. Parametrii ei sunt apoi în proprietățile barei, în milimetri, ca la celelalte bare, iar gripurile îi trag. O bară își păstrează definiția formei și urmează o schimbare pe care o faci formei. Formele călătoresc într-un fișier **.lapinbarshapes**: **Exportă…** scrie unul, iar **Importă…** adaugă formele pe care proiectul nu le are și le actualizează pe cele cu același cod.

![Bara liniei de comandă a uneltei Bara unei forme, cu forma aleasă](shots/rebar-shape-tool.webp)

## Bare pe muchiile unui element

**Bare pe muchii** (**Armare simplă → Bare**, printre uneltele mici) așază o bară de-a lungul laturilor tăieturii unui element, acolo unde o secțiune îl taie: etrierul unei grinzi, barele de la fața ei de jos. Lucrezi într-o secțiune transversală prin element (**Secțiune aici** și **Secțiune transversală** fac una). Bara liniei de comandă are:

- **Acoperire**, în milimetri: cât stă bara înăuntru față de fața betonului, până la marginea barei (motorul aduce conturul înăuntru cu acoperirea și jumătate din diametrul barei);
- **Diametru**, din diametrele pachetului de reguli al proiectului (vezi **Reguli** mai jos), și **Oțel**;
- **Pe tot conturul** sau **Alege muchiile**;
- **Partiția** în care intră barele noi, ca la celelalte unelte.

Apasă în interiorul tăieturii elementului, în beton, nu pe margine, și apasă <kbd>Enter</kbd>. Cu **Pe tot conturul** bara e un etrier închis pe tot conturul: un dreptunghi la o grindă dreptunghiulară, orice contur la oricare alta. Cu **Alege muchiile** primul clic spune doar care tăietură; fiecare clic următor, lângă o latură, o alege sau, apăsat din nou, o lasă; <kbd>Enter</kbd> așază apoi o bară deschisă de-a lungul laturilor alese. Ele trebuie să se urmeze pe contur (doar latura de jos, sau cea de jos și cele două de lângă ea). Bara se oprește la acoperire de fețele pe care le întâlnește. Se așază în gazda ei ca orice bară desenată în tăietura ei, intră în extras și apare ca un punct în celelalte secțiuni. Un pas de anulare o ia înapoi.

![Grindă tăiată transversal, cu un etrier pe tot conturul și o bară pe latura de jos, și bara uneltei](shots/rebar-along-edges.webp)

![Bara liniei de comandă a uneltei Bare pe muchii](shots/rebar-along-edges-bar.webp)

## Etrierii pe tipul de grindă sau de stâlp

Etrierii nu se desenează unul câte unul: țin de **tip**. În Structură → Tipuri de structură, un tip dreptunghiular de grindă sau de stâlp primește **Etrieri pe acest tip**: diametrul, acoperirea de beton și modul de așezare — un pas pe toată lungimea sau **trei zone**, fiecare cu partea ei din lungime (implicit o treime) și pasul ei, mai des la capete. Fiecare element al tipului îi arată apoi în orice secțiune după cum stă vederea față de axă: dreptunghiul din interiorul acoperirii în secțiunea transversală, câte o linie pentru fiecare etrier în cea longitudinală, linii peste grindă în planul de structură; cu eticheta `41Ø8/150` și balonul mărcii. Intră în extras sub marca tipului. Etrierii unui **stâlp** pot fi doar perimetrali, **cu un romb înscris** (colțurile la mijlocul laturilor) sau **cu doi interiori, câte unul pe direcție**, fiecare fel cu marca lui. Stâlpul se armează pe tronson de etaj, așa că **barele lui longitudinale** stau tot pe tip: câte atâtea pe fiecare față cu colțurile comune, diametrul lor și **mustățile** care ies peste nivelul de sus (implicit 1 m) pentru stâlpul de deasupra; puncte în tăietura orizontală și în planul de structură, linii în secțiunea verticală. **Sus** spune cum se termină: **După stâlpul de deasupra** (implicit) le continuă ca mustăți acolo unde pe stâlp stă alt stâlp, iar unde nu stă niciunul (ultimul etaj) le oprește sub fața de sus, în acoperire, cu un cioc de 90° (12Ø) îndoit spre interior; **Mustăți peste nivelul de sus** și **Ciocuri de 90° sub fața de sus** aleg una dintre ele orice ar fi deasupra. O bară cu cioc e o bară în L în extras, cu ciocul socotit în lungime.

**Barele longitudinale** ale grinzii nu stau pe tip (merg peste mai multe deschideri): le desenezi în secțiunea longitudinală sau în plan, cu ciocurile lor. O bară desenată în tăietura unei grinzi ține de grinda aceea și stă în spațiu: **Peste desen** o așază de atâtea ori pe direcția vederii, **după acoperire** (prima și ultima la fețe, în interiorul acoperirii și al etrierului, restul la distanțe egale) sau **la un pas**. Secțiunea transversală arată apoi barele ca puncte acolo unde sunt, planul de structură ca linii, iar extrasul le numără pe toate: `3Ø16 L=6400`. La fel pentru o bară desenată în tăietura unui stâlp, a unui perete, a unei plăci, a unei fundații sau a unei scări. La scară barele se așază între fețele de beton ale rampelor și podestelor, nu ale balustradelor sau ale finisajului.

**La un pas după acoperire.** A treia alegere din **Peste desen** cere un pas în loc de un număr: tastezi 150 mm și Lapin așază câte bare încap între acoperirile gazdei la cel mult pasul acela, la distanțe egale (numărul e deschiderea dintre acoperiri împărțită la pas, rotunjită în sus, plus unu; deci pasul așezat e cel tastat sau puțin mai mic, ca la o distribuție). Numărul se calculează din gazdă de fiecare dată: coboară peretele sau îngustează grinda și eticheta, extrasul și 3D-ul urmează, fără nimic de retastat. Are nevoie de o gazdă de măsurat, așa că e oferit pentru o bară desenată într-un element.

**Pe o linie.** O bară se poate repeta și pe o linie din propriul desen, nu doar peste el: selectează bara, ia **Distribuie pe o linie** (Armare simplă → Bare) și desenează linia, prinsă de muchia gazdei, de exemplu capătul oblic al unui perete în plan. Copiile urmează direcția liniei, fiecare stând ca bara, după aceleași trei alegeri: **după acoperiri** (un număr, prima și ultima copie la acoperire de capetele liniei), **la un pas** (un număr, de la bara desenată) sau **la un pas după acoperiri** (numărul calculat din lungimea liniei). Capetele liniei au gripuri; **Elimină** din proprietăți scoate linia. Extrasul, eticheta și 3D-ul numără fiecare copie, peste desen și pe linie deopotrivă.

![O bară în U la capătul unui perete, în planul lui, la un pas după acoperire pe înălțimea peretelui și distribuită pe o linie](shots/rebar-spread.webp)

![Peste desen la un pas după acoperire, cu numărul calculat, și Pe o linie](shots/rebar-spread-properties.webp)

**Unde stă o bară peste desen.** O bară, oglindită sau nu, stă în 3D acolo unde o arată vederea ei, în planul vederii. Peste desen, o singură bară **după acoperire** stă la mijlocul gazdei (la jumătatea înălțimii unui perete desenat în plan, nu la tăietura planului), iar fiecare copie se așază drept pe direcția vederii. Așa, într-un perete al cărui capăt se înclină pe înălțime (un colț tăiat cu Studio), o bară desenată lângă capăt în plan se potrivește capătului doar la tăietura planului; mai sus capătul s-a retras și bara iese din beton. Desenează asemenea bare acolo unde încap, la un pas în jurul tăieturii planului (**la un pas**), sau cu câte o bară pentru fiecare parte a înălțimii.

**Bare în 3D** (Vedere → Bare în 3D, sau butonul din acest tab) arată sau ascunde categoria **Armături** a vederii 3D, la fel ca rândul ei din Vizibilitate / Grafică (<kbd>VV</kbd>): fiecare bară din spațiu ca un tub de diametrul ei măturat pe forma ei îndoită, în culoarea ei, etrierii tipului la stațiile lor, barele stâlpului, barele desenate de tine cu copiile lor. Orice vedere 3D lasă barele deoparte până le arăți, oricare i-ar fi stilul; o grindă ascunsă își ia etrierii cu ea. Barele unui IFC de structură legat sau importat (IfcReinforcingBar) sunt în aceeași categorie: se arată și se ascund cu acestea, comune unde se repetă, așa că mii de bare se rotesc fluent, iar planurile și secțiunile le desenează doar la LOD 400 (al stilului de structură). Barele acestui tab sunt un desen pentru ecran, cerut motorului cât se văd: nu se selectează, nu se exportă, iar peste două milioane de triunghiuri se desenează doar primele. Barele ca elemente proprii în model sunt **barele libere** de mai jos; generarea lor din tipuri, cu optimizatoare și configuratoare, e a variantei premium Rebar BIM.

**Grinzi înclinate și stâlpi înclinați.** Etrierii unei grinzi înclinate stau **în echer cu axa ei**, cu lățimea orizontală și înălțimea de-a curmezișul pantei, la pasul măsurat **pe lungimea ei reală**; primul și ultimul din fiecare deschidere liberă stau mai înăuntru cu cât se apleacă etrierul peste capătul vertical al grinzii, ca niciun colț să nu iasă din beton (jumătate din înălțimea etrierului ori panta: 43 mm la o grindă de 400 mm care urcă 1 la 4). Etrierii unui stâlp înclinat stau în echer cu axa lui înclinată, pe lungimea lui reală, primul și ultimul mai înăuntru față de capetele orizontale cu cât ar coborî sau urca peste ele colțul lor cel mai de jos sau de sus; **barele longitudinale** merg paralel cu axa, de la cota bazei la cea a vârfului și mai departe cu lungimea mustăților de-a lungul axei, sau cu cârlig sub vârf, cârligul în echer cu bara. Extrasul le numără cu lungimile lor reale; formele rămân ale tipului, deci lista de îndoire nu se schimbă.

![Etrierii unei grinzi înclinate în echer cu axa și etrierii și barele unui stâlp înclinat de-a lungul axei, într-o secțiune longitudinală](shots/rebar-sloped-beam.webp)

## Carcasele piloților

Carcasa unui piloț stă pe **tipul** lui, ca barele unui stâlp. În Structură → Tipuri structurale → Piloți, un tip de piloț rotund sau dreptunghiular își primește **Barele**: bifează **O carcasă pe acest tip**, apoi dă **Barele longitudinale** (câte, între 4 și 60, și diametrul lor; implicit 8 × Ø16), **Acoperirea** (75 mm, a unui piloț forat), **Oțelul** (B500C, B500B, BST 500S, PC52 sau OB37, o bară netedă) și cât intră barele **În fundație**. Un piloț rotund are **o spirală în jurul barelor** (implicit Ø8 cu pasul de 200 mm), unul dreptunghiular **etrieri** la acel pas; debifeaz-o pentru niciuna.

Barele merg de la acoperirea de deasupra vârfului (peste un bulb, care nu primește bare) până la fața de jos a fundației și mai departe în fundație cu ancorajul lor. Lăsat gol, ancorajul urmează NP 123 9.4.4 pentru **Capul în fundație** al tipului (orientativ, îl poți schimba):

- **Articulat** (9.4.4.1): cel puțin 25 cm.
- **Încastrat** (9.4.4.2): prin calcul, lungimea de ancorare de calcul lbd din SR EN 1992-1-1 8.4.4 cu clasa betonului fundației (C25/30 când materialul ei nu o spune), dar cel puțin 20 Ø pentru barele profilate sau 40 Ø pentru cele netede (OB37).

Nota câmpului spune ce regulă se aplică; o lungime scrisă în el se folosește în locul ei. Selectează un piloț: secțiunea **Carcasa piloțului** din Proprietăți spune câte bare are și cât e de lungă fiecare, cât intră în fundație și după ce regulă (cu lbd și fck-ul betonului pentru un cap încastrat) și lungimea spiralei sau numărul de etrieri. Un piloț al cărui tip nu are bare o spune, cu un buton spre tip.

Carcasa se desenează ca barele unui stâlp: puncte și inelul spiralei în tăietura unui plan, linii în sus într-o secțiune (subcategoriile **longitudinale** și **etrieri** din Vizibilitate / Grafică), tuburi în **Bare în 3D**, și se numără în extrasul de armare sub mărcile tipului: barele ca *Bară dreaptă*, spirala ca o singură *Spirală* cu lungimea ei desfășurată, etrierii ca *Etrier*. Ca barele unui stâlp, nu se exportă în IFC.

## Etrieri pe o grindă

**Etrieri pe traseu** ia cele două capete ale unui traseu; etrierii se întind așa încât unul să stea la fiecare capăt, la pasul ales (150 mm implicit). **Zonele** schimbă pasul pe parcurs: **Treimi** pune la fiecare capăt un pas de două ori mai des, cum cere o grindă seismică; eticheta spune `25Ø8/100-200`. Îi arăți pe toți, doar capetele și mijlocul cu o linie întreruptă între ele, unul, câțiva din mijloc sau pe cei aleși de tine (vezi [Barele arătate](#barele-aratate-si-capetele-sirului)).

## Extrasul

**Extras de armare** face un tabel cu fiecare bară pe mărci: diametru, formă, număr, lungimea uneia, lungimea totală și masa, cu totalurile pe diametre. O marcă ale cărei bare diferă la diametru sau lungime e notată. E un tabel ca celelalte: pe planșe, în CSV și XLSX.

## Lista de îndoire după standard

**Extras de armare** (mai sus) e extrasul de bare al proiectului. **Listă de îndoire (standard)** scrie mărcile cum le scrie lista de bare a standardului tău, un rând pe marcă: **marca**, **diametrul**, **codul formei**, dimensiunile **A, B, C…** ale parametrilor formei, **numărul**, **lungimea**, **totalul** și **masa**. Ea cuprinde barele desenate dintr-o formă (cele din grupul **Bare** și din formele tale). Barele așezate de un tip (etrieri, bare de stâlp) n-au formă desenată și nu sunt în ea.

**Exportă CSV…** scrie tabelul pentru un program de calcul tabelar (UTF-8, cu marca de ordine a octeților, ca să-l deschidă corect). **Exportă BVBS (.abs)…**, aici și în grupul de extrase al tabului, scrie mărcile pentru mașina de îndoit în BVBS, formatul asociației germane (înregistrări BF2D, după ghidul public 3.1, cu suma lui de control). Notificarea spune câte înregistrări a făcut și câte bare așezate de tipuri a lăsat deoparte.

![Lista de îndoire după standard: mărci, coduri de formă și dimensiuni](shots/rebar-bending-schedule.webp)

## Reguli și bare din linii desenate

Oțelurile și diametrele pe care le oferă uneltele, oțelul implicit, dornul și cozile ciocurilor pe care le iau barele noi vin din **pachetul de reguli** al proiectului (**Gestionare → Setările proiectului… → Reguli…**; vezi [Reguli](rules.md)): schimbi un diametru acolo și fiecare selector îl urmează. Nimic nu e refuzat din cauza unei reguli: Lapin propune și avertizează.

Liniile, poliliniile și cercurile desenate într-o vedere sau aduse dintr-un DXF pot deveni bare cu **Convertește desenul în…** (vezi [Desen](drafting.md)): o linie dreaptă devine o bară dreaptă, o polilinie o bară de forma pe care o are (un L, un U sau un etrier sunt recunoscute, altfel o bară polilinie), așezată în vedere ca orice bară. **Convertește layerele…** o face pentru un desen întreg, alegând în ce se face fiecare layer.

## Partiții

O **partiție** împarte barele în seturi separate, ca în Revit: etrierii grinzilor, barele longitudinale ale grinzilor, barele pereților, un etaj. E un text pe fiecare bară sau distribuție (**Partiție** în Proprietăți).

- **Desenat într-una:** bara uneltelor de desenare are o casetă **Partiție**. Barele noi intră în partiția scrisă acolo, iar caseta arată partițiile pe care le are deja modelul.
- **Mărci:** fiecare partiție își numerotează barele de la 1, deci marca 1 poate exista în mai multe.
- **Pe tipuri:** etrierii și barele stâlpilor setate pe un tip au fiecare partiția lor, în dialogul tipurilor de structură.
- **Extrasul:** cu partiții, primește o coloană **Partiție**, listează mărcile fiecăreia separat și adaugă masa ei după ele. Din bara lui de unelte arată toate partițiile sau una.
- **Vederi:** un filtru de vedere cu o regulă de parametru pe **Partition** (Manage → View filters) ascunde sau colorează barele unei partiții, ca orice alt filtru.

![Extrasul de armare cu două partiții](shots/rebar-partitions.webp)

## Armarea în planuri

Un plan de structură arată armătura **etajului său** și atât: o bară aparține etajului fundației, grinzii, plăcii sau peretelui în care stă, iar o bară fără gazdă e arătată după domeniul vederii planului. Barele etajului de dedesubt rămân în afara imaginii.

În **Visibility/Graphics**, categoria **Armare** are trei subcategorii: **Bare longitudinale**, **Etrieri și agrafe** și **Seturi de armare**. Debifează una ca să ascunzi acele bare doar în vederea respectivă. **Ascunde în vedere** pe o fundație sau o grindă ascunde și barele ei.

## Prefixe de mărci

Mărcile barelor pot începe cu litere după forma barei, cum se scriu de obicei listele de armare: R1, R2 pentru bare drepte, U1 pentru bare în U, S1 pentru etrieri. În **Setări armare → Mărci**:

- **Model de marcă:** cum se scrie o marcă, de regulă `{prefix}{n}`. Jetoanele sunt `{prefix}`, `{n}`, `{partition}`, `{d}` (diametrul) și `{shape}`; o formulă precum `{prefix}{= n | 00}` completează numărul cu zerouri (R01, R02…). Un model trebuie să conțină numărul.
- **Un prefix pentru fiecare grup:** bare drepte (și bare în secțiune), bare în L, bare în U, etrieri, agrafe, bare polilinie și alte forme (cele proprii ale proiectului). Barele stâlpilor iau prefixul barelor drepte. Un prefix are cel mult opt caractere.
- **Prefix propriu:** o bară, o distribuție sau un set de armare are în proprietăți **Prefix de marcă**; gol, ia prefixul formei sale.

Mărcile sunt numerotate separat în fiecare prefix și partiție: R1, R2… lângă U1, U2…. Numerele deja date nu se schimbă singure; **Renumerotează mărcile** o ia de la 1 în fiecare partiție și prefix și spune câte mărci s-au schimbat.

## Notația

Simbolurile cu care se scriu listele de armare diferă de la o țară la alta: `5Ø12/200` în România, `5H12-200` în Regatul Unit, `5 #13 @ 200` în Statele Unite, `12 Ø 10 c/c 200` în alte părți. Lapin le scrie în felul lui dacă nu îl schimbi, în **Setări armare → Notație**, pentru tot proiectul:

![Setări armare, Notație: presetarea Regatului Unit, textele cu exemplele lor](shots/rebar-notation.webp)

- **Presetare:** notația unei țări ca punct de plecare (România și Eurocodul, adică a lui Lapin; Regatul Unit după BS 8666; Statele Unite după ACI 318 cu diametrele metrice; distanță interax). Presetările sunt orientative: verifică-le după standardul după care lucrezi.
- **Simbolul diametrului:** alegi Ø, ⌀, φ, H, T, Y, R, B sau #, ori scrii unul al tău.
- **Diametru, Număr, Distanță, Lungime, Marca oțelului:** fiecare e un text cu jetoane între acolade: `{symbol}{d}` scrie Ø12, `/{step}` scrie /200, `L={length}` scrie L=2500, `{steel}` oțelul. Textul Diametrului citește și oțelul barei, așa că simbolul poate urma marca: `{= if(steel == 'SR24', 'RB', 'DB')}{d}` scrie RB9 pentru o bară netedă SR24 și DB16 pentru celelalte (practica thailandeză), iar `{symbol}{d} ({steel})` scrie Ø16 (B500C). Un text care trebuie să stea la un spațiu distanță începe cu un spațiu (` @ {step}`). Merge și o formulă: `{= round(d / 25.4; 2)}` scrie diametrul în inci. Un oțel căruia regulile îi dau un simbol propriu (Gestionare → Reguli → Armare) îl scrie în locul celui al notației, fără formulă.
- **Extras:** titlul extrasului de armătură, antetele coloanelor, rândul de total și observația la o marcă ce diferă. Extrasul după standard ia aceleași antete.

Un text pe care îl scrii trece peste presetare; gol, revine la cel al presetării. **Înapoi la notația Lapin** pune totul la loc. Jetoanele etichetei spun în continuare ce scrie eticheta și în ce ordine; notația spune cum se scrie fiecare. Etichetele de pe desene și planșe, extrasele și exporturile lor citesc aceeași notație.

![O secțiune cu notația Regatului Unit: 3H16 L=4000 și 21H8-200](shots/rebar-notation-drawing.webp)

## Seturi de armare

Un **set de armare** așază dintr-un clic barele unei plăci, fundații sau perete întreg, ca o plasă, și e desenat și numărat de la gazdă: schimbi placa și barele o urmează. Grupul **Seturi** din fila Armare simplă are două unelte:

- **Set de armare:** apasă pe o placă, o fundație sau un perete.
- **Set de armare în zonă:** într-un plan, desenează un poligon; setul acoperă zona plăcii de sub el.

Bara uneltei alege **Stratul**, **Direcția**, **Diametrul** și **Distanța** cu care se fac seturile noi; lăsate pe **Implicit**, primul set al unei plăci e stratul de jos pe x, iar un al doilea set ia direcția care îl încrucișează.

**Straturi.** O placă sau o fundație are **B1** și **B2** (jos, primul pe direcția stratului, al doilea peste el) și **T1** și **T2** (sus). Un perete are **E1** și **E2** pe fața exterioară și **I1** și **I2** pe cea interioară.

**Direcție.** Setul unei plăci merge pe x, pe y sau sub un unghi în plan; al unui perete, orizontal sau vertical.

**Distanță sau număr.** Barele se așază la o distanță (de la 30 mm la 2 m) sau într-un număr, repartizate pe gazdă. **Acoperirea** e cea din setări, dacă setul nu o are pe a lui. Golurile din placă opresc barele la marginea golului, fiecare cu acoperirea ei. Setul unui perete stă în peretele așa cum e de fapt: un colț tăiat cu Studio (**Schiță pe față**, împins până la capăt), o crestătură sau un capăt înclinat opresc fiecare bară la acoperire în interiorul feței pe care o întâlnește, măsurată perpendicular pe fața aceea, deci o bară care întâlnește un capăt înclinat e cu atât mai scurtă cu cât stă mai sus; setul urmează tăietura când e făcută, schimbată sau anulată, în desene, în extras și în **Bare în 3D** deopotrivă.

**Picioare.** O lungime în **Picioare** îndoaie capetele barei în gazdă, ceea ce o face bară în U.

**Sus, la un perete.** Setul vertical al unui perete se termină implicit sub fața de sus a peretelui. **Sus** alege altfel, ca la barele unui stâlp: **După peretele de deasupra** duce barele mai departe într-un perete care stă pe acesta (o casă a scării sau a liftului, un perete structural etaj peste etaj), dincolo de baza lui cu suprapunerea setului (decalată cu 1,3 suprapuneri când e bifat **Înnădiri decalate**) și, unde deasupra nu stă niciun perete, le oprește sub fața de sus cu un cioc de 90° (12Ø) întors spre cealaltă față; **Mustăți peste nivelul de sus** le duce mereu peste fața de sus, cu o lungime proprie sau cu suprapunerea; **Ciocuri de 90° sub fața de sus** le îndoaie mereu. Barele mai lungi și cele cu cioc se numără în extras sub marca setului, desenate ca linii în secțiune și ca puncte în plan. Unde peretele de deasupra nu are un set vertical cu o bară în locul unei mustăți, proprietățile spun câte mustăți nu întâlnesc nimic, ca fiecare suprapunere să fie completă.

![O secțiune printr-un perete de casă a scării pe două etaje: barele verticale ale peretelui de jos continuă în cel de sus cu suprapunerea, cele ale peretelui de sus au cioc sub fața lui de sus](shots/rebar-wall-starters.webp)

![Sus, la setul unui perete: După peretele de deasupra](shots/rebar-wall-starters-properties.webp)

**Suprapus la lungimea de livrare.** O bară mai lungă decât lungimea de livrare din Setări armare e tăiată cu suprapunere (cea din setări); debifează ca să păstrezi o singură bară lungă. Setul poate avea o **Suprapunere** proprie, ca lungime sau în diametre (40 pentru 40Ø), înaintea celei din setări; **Înnădiri decalate** mută înnădirile fiecărei a doua bare cu 1,3 suprapuneri (EC2 socotește suprapunerile mai apropiate de atât ca fiind în aceeași secțiune), ca suprapunerile vecine să nu stea una lângă alta: acele bare încep cu o bucată mai scurtă cu atât. În Setări armare suprapunerea e o lungime sau **În diametre** (50Ø dacă nu scrii alt număr). `rebar.add` dintr-un script așază o bară desenată de-a curmezișul desenului și la un `offset` (`across: {count, mode, step, offset}`, metri față de planul desenului).

**Ce arată planurile și secțiunile.** **Vizibil** alege ce bare desenează un plan: **O bară** cu eticheta (cea din mijloc, dacă nu alegi alta), **Capetele**, **Toate barele**, **Bare din mijloc** sau **Bare alese** (vezi [Barele arătate](#barele-aratate-si-capetele-sirului)). Într-o secțiune prin gazdă, barele sunt punctele care sunt. Un plan desenează setul unui perete cum vede peretele: barele de la secțiunea lui sau de sub ea; o bară aflată în întregime deasupra secțiunii (dincolo de un capăt oblic tăiat cu Studio din baza peretelui) nu se desenează, ca și acea parte a peretelui.

**Eticheta.** Un set e etichetat cu numărul, diametrul, distanța și stratul: `28Ø12/150 B1`, cu marca într-un balon și un șir de cotă de-a lungul barelor. Le plasezi și le tragi cu mânerele lor; mânerul șirului îl alunecă de-a lungul barelor. Stilul etichetei e felul **Seturi de armare** al etichetelor din Setări armare (și al setului însuși).

![O placă cu un gol și două seturi, B1 pe x și B2 pe y, etichetate în planul ei de structură](shots/rebar-sets.webp)

Proprietățile setului dau lungimile și masa lui:

![Proprietățile unui set de armare: strat, direcție, distanță, acoperire, picioare, marcă, lungimile și masa](shots/rebar-set-properties.webp)

**Extrasele.** Extrasul de armare primește câte un rând pentru fiecare lungime a unui set; lista de îndoire după standard numerotează fiecare lungime ca submarcă a setului (12a, 12b…). Seturile nu se exportă în IFC din modulul liber. Seturile de sus sunt armătura întinsă ρl pe care o numără verificarea la punzonare a unei plăci de beton: seturile T1 și T2 la 0° pe x și la 90° pe y, în fâșia stâlpului (vezi [Verificări de calcul](analysis.md#verificari-de-calcul)).

**Setări armare** ține alegerile proiectului: o culoare pentru fiecare diametru, mărimile textului și ale balonului pe hârtie, oțelul, acoperirea, lungimile segmentelor scrise pe bare și stilul etichetelor pentru fiecare fel.

## Barele arătate și capetele șirului

Un plan sau o secțiune a unei plăci cu sute de bare se citește mai bine, și se desenează mai repede, când o distribuție arată doar câteva dintre bare, cum le desenează de mână un proiectant: o bară sau trei din mijloc, un șir de la prima bară la ultima cu un semn la fiecare capăt, eticheta și balonul. Fiecare distribuție are **Vizibil** în proprietățile ei: o distribuție de etrieri pe un traseu, un set de armare și un set de bare libere.

- **Toate barele**, **Capetele** (prima, cea din mijloc și ultima), **O bară** (cea din mijloc sau cea pe care o scrii la **Care**, numărată de la 1 de la început), **Bare din mijloc** (câte scrii, în jurul mijlocului) sau **Bare alese** (numerele lor, `1 5 9`).
- **Alege în vedere**, apoi dai clic pe o bară a distribuției într-un plan sau o secțiune: bara aceea e cea arătată. **Adaugă în vedere** adaugă bara pe care dai clic la cele arătate (al doilea clic pe ea o scoate).
- **Înapoi la cel al proiectului** revine la alegerea proiectului, pusă pentru fiecare fel în **Setări armare → Arătate implicit** (distribuțiile își arată toate barele, seturile de armare una, seturile de bare libere toate, până alegi altfel).

Doar o vedere care vede distribuția din față desenează mai puține bare: planul unei plăci, o secțiune de-a lungul unui perete. O secțiune transversală pe bare le taie în continuare pe toate, fiecare în punctul ei. Extrasul, cantitățile, exportul IFC și 3D-ul numără mereu toate barele. Un set de bare libere care arată doar câteva lasă celelalte cu totul în afara desenului, așa că un plan cu mii de bare se desenează repede. Un script poate pune deoparte o vedere a lui (`rebar.display {id, viewId, display}`).

**Capetele șirului.** Șirul unei distribuții sau al unui set e marcat la capete de o liniuță scurtă, ca o cotă. În stilul etichetei (**Marcată prin: Un șir de cotă**), **Capete** alege semnul de la început și de la sfârșit: **Liniuță**, **Bară oblică**, **Săgeată deschisă**, **Săgeată plină**, **Punct**, **Nimic** sau unul dintre **Simbolurile acestui proiect** (un simbol desenat și salvat de tine, pus cu vârful în afara șirului, la mărimea lui când mărimea e goală sau 2 mm); apoi mărimea lor în mm pe hârtie, grosimea și culoarea. Le pui pentru proiect în Setări armare (fiecare fel de etichetă) sau pentru o distribuție în proprietățile ei.

![Un set de douăsprezece bare libere într-un plan de structură arătând cele trei bare din mijloc, șirul lui cu săgeți pline la capete, eticheta 12Ø12/200 și balonul mărcii](shots/rebar-symbolic.webp)

![Blocul Vizibil din proprietățile unui set: felul, Alege în vedere și Adaugă în vedere](shots/rebar-shown-properties.webp)

## Bare libere în model

O **bară liberă** este o bară a modelului, nu a unui desen: o bară de armătură IFC (IfcReinforcingBar) cu o axă în spațiu pe care o formezi punct cu punct, plană sau îndoită în 3D, cum cere armarea unei grinzi curbe, a unei rampe, a unei scări sau a unui arc. Grupul **Bare libere** din tabul Armare simplă are două unelte:

- **Bară liberă** (<kbd>FB</kbd>): dai clic pe punctele ei. În 3D stau unde le prinzi, pe colțurile și muchiile unei gazde, la înălțimile lor; într-un plan, la **Înălțimea** din bara uneltei peste cota nivelului. <kbd>Enter</kbd> încheie bara.
- **Bară dintr-o linie:** desenează o linie, o polilinie sau un arc pe orice vedere (într-o secțiune stă în planul secțiunii) și alege-o: bara îi ia punctele. Linia rămâne linie; bara nu păstrează nicio legătură cu ea.

Bara uneltei alege **Diametrul**, câte **Bare** (mai mult de una face un set, așezat la distanța dată) și partiția. Barele unui set sunt copii ale primei, așezate de-a curmezișul planului ei; dă-i în schimb un traseu (`path` dintr-un script) și ele urmează traseul. Pe un traseu ele sunt mutate, fiecare la fel întoarsă ca prima; bifează **Rotite după traseu** în proprietățile ei (`alignToPath: true` dintr-un script) și fiecare se rotește și după direcția traseului acolo unde stă (orientarea în plan și panta, niciodată răsucită), ca barele transversale ale unei plăci de pod în curbă să rămână perpendiculare pe ea: câteva seturi în loc de mii de bare separate. Un traseu dat prin puncte pe o curbă le rotește după curba însăși, nu coardă cu coardă; la un colț de peste 15° fiecare bucată își păstrează direcția ei.

Bara se îndoaie în fiecare punct cu raza dornului din regulile proiectului (4Ø până la Ø16, 7Ø peste, ca la Rebar 2D), dacă nu îi dai o **Rază de cot** proprie. **Ciocurile** de la început și de la capăt (Cârlig la început, Cârlig la sfârșit: 90°, 135° sau 180°) se îndoaie spre ultima îndoire a barei, cu lungimile din reguli.

**Editarea.** Selectează bara: în 3D fiecare punct are un grip care îl mută în afara planului barei și în sus (de-a curmezișul, la o bară culcată); într-un plan, o secțiune sau o fațadă punctele se mută în planul vederii, iar gripul dintre două puncte adaugă unul acolo; clic dreapta pe un punct îl șterge. În proprietăți fiecare punct se poate scrie (x, y, z), adăuga după altul sau șterge.

**Verificarea îndoirilor.** Proprietățile spun **forma** barei (dreaptă, L, U sau polilinie când este una și stă într-un plan, **Formă liberă** când e îndoită în 3D), **lungimea nominală** (poligonul și ciocurile, cum numără extrasul) și cea **desfășurată** (pe îndoiri), masa și ce nu se potrivește: o îndoire cu prea puțină bară dreaptă lângă ea pentru raza ei, o rază sub cea a dornului, o bară care se întoarce peste ea însăși. Acestea sunt listate, niciodată refuzate: bara păstrează forma pe care i-ai dat-o.

![Patru bare libere Ø16 pe un arc, cu un punct mutat din planul lui, selectate în 3D cu gripurile lor](shots/free-bars-3d.webp)

![Proprietățile unei bare libere: forma, lungimile nominală și desfășurată, masa, diametrul, oțelul, raza de cot, ciocurile, setul și punctele](shots/free-bar-properties.webp)

**În gazda ei.** Cu **În gazda ei** bifat în bara uneltei, bara e găzduită în grinda, stâlpul, placa, peretele, fundația sau scara în care stă primul ei punct și o **urmează**: când gazda se mută, se rotește, se lungește sau se îngroașă, fiecare punct își păstrează distanța față de fața de care era cel mai aproape, deci acoperirea rămâne, iar capetele urmează capetele gazdei, în același pas de undo cu schimbarea gazdei. Proprietățile verifică atunci **acoperirea** (a barei, altfel cea din setări): un punct mai aproape de o față decât acoperirea, sau în afara gazdei, e listat. Debifează **Urmează gazda** ca bara să rămână unde e. Un corp făcut de un script (o grindă, o pilă sau o placă de pod puse cu `element.createBody` / `element.setBody`) e și el gazdă: cutia lui se ia în direcția în care îl rotește amplasarea, pe cea mai lungă direcție a lui în plan, iar acoperirea se măsoară până la fețele lui, deci barele unei pile rotunde sunt verificate față de fața ei curbă, iar barele urmează când scriptul îi pune din nou corpul (mutat, rotit, mai înalt). O **grindă înclinată** sau un **stâlp înclinat** își păstrează cutia de-a lungul axei proprii, înclinată cu ea: o bară pusă la 40 mm deasupra intradosului unei grinzi înclinate rămâne la 40 mm de el, măsurat în echer, când capătul grinzii e ridicat sau coborât, iar acoperirea se verifică în echer cu fețele.

**Ancorată în.** Armătura continuă în elementele din jur: barele unui stâlp stau în fundație și se termină în căpătâi, barele unui perete stau în fundația lui, barele unui tablier coboară în peretele culeei. Lasă o astfel de bară găzduită în elementul căruia îi aparține și pune-le pe celelalte la **Ancorată în**, în proprietățile ei: **Alege în vedere** și fă clic pe fiecare element într-un plan sau în 3D (al doilea clic îl scoate; la fel ×). Un punct al barei aflat în afara gazdei se verifică atunci față de elementul în care se află, cu acoperirea măsurată până la fețele *acelui* element; un punct care nu e în niciunul e listat ca fiind în afară. Lângă fiecare element, proprietățile arată lungimea barei din el, cu îndoiturile și cozile cârligelor. Scrie o **Lungime de ancorare** ca să fie listată una mai scurtă; lăsată goală, lungimile doar se arată (Lapin nu presupune o lungime de ancorare a lui). Bara urmează doar gazda: muți stâlpul și barele vin cu el, iar lungimile lor din fundație și din căpătâi se măsoară din nou; muți doar fundația și barele rămân pe loc, listate dacă nu mai sunt în ea, fiindcă mutarea lor e decizia ta. Mutate împreună, stâlpul, fundația și căpătâiul iau barele cu ele o singură dată. În IFC, fiecare element e legat de bară (IfcRelConnectsElements cu numele *Anchorage*, iar gazda cu numele *Host*).

![Proprietățile unei bare de stâlp: ancorată în fundație și în căpătâi, cu lungimea din fiecare](shots/free-bar-anchored.webp)

**Arie sau masă proprie.** O toroană sau o bară specială nu e cercul diametrului ei: o toroană de precomprimare de 15,7 mm are 150 mm², nu 194. Scrie-i **Arie proprie** (mm²) sau **Masa proprie** (kg/m, înaintea ariei) în proprietăți (`area` sau `massPerMetre` dintr-un script): masa ei, cantitățile, extrasele și secțiunea din IFC o numără așa, iar ea se desenează și se construiește tot la diametrul ei. Gol: după diametru.

**Bare desenate în model.** **Bară în model** face din barele selectate într-un desen bare ale modelului: fiecare își păstrează marca, diametrul, oțelul, ciocurile și gazda, copiile ei de-a curmezișul gazdei sau multiplicarea devin setul ei, iar bara desenată (cu copiile ei arătate în alte vederi) e înlocuită, într-un singur pas de undo. Extrasul păstrează aceleași rânduri. Etrierii și agrafele rămân desenați (barele lor din model vin din tipul grinzii sau al stâlpului).

**Desenele.** Barele libere sunt elemente ale modelului în categoria Armături: planurile, secțiunile și fațadele le taie și le văd ca pe orice corp de la LOD 300 (barele unui model legat de la LOD 400), etichetate ca barele desenate (`1Ø16 L=5400`, cu marca într-un balon; eticheta se trage de gripurile ei), iar vederea 3D le arată când arată categoria Armături (așezarea uneia în 3D o pornește). Un set de bare libere e etichetat ca un set de armare, după felul **Seturi de bare libere** al etichetelor: numărul, diametrul și distanța (`3Ø16/80`) și, văzut din față, un șir de la prima bară la ultima; poate arăta doar câteva dintre bare (vezi [Barele arătate](#barele-aratate-si-capetele-sirului)). Stilul etichetei barei e în proprietățile ei.

![Secțiunea transversală a unei grinzi la LOD 300 tăind trei bare din model făcute dintr-o bară desenată, etichetate 3Ø16/80](shots/free-bars-section.webp)

**Extrase și fasonare.** Extrasul de armare listează barele libere după marcă, cu lungimea nominală și cea desfășurată în notă (scrisă după notația proiectului: Setări armare → Notația); lista de îndoire după standard dă unei bare dintr-un plan laturile ei, iar uneia îndoite în 3D codul **free**, fără dimensiuni. Exportul BVBS scrie o bară plană ca înregistrare BF2D; o bară îndoită în 3D nu se poate scrie ca BF2D și rămâne pe dinafară, cu mențiune.

**IFC.** O bară liberă se exportă ca IfcReinforcingBar al cărei corp e un disc măturat (IfcSweptDiskSolid) de raza ei pe axa ei adevărată (linii și arce, un IfcIndexedPolyCurve), câte unul pentru fiecare bară a setului, punctele ei ca axă 3D, oțelul, diametrul și lungimea, un IfcReinforcingBarType pentru fiecare marcă și setul de proprietăți Lapin_Rebar (marcă, formă, lungimi, masă). Lapin o citește înapoi ca aceeași bară, sub același GlobalId.
