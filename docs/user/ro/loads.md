---
title: Încărcări
order: 51
summary: Cazuri de încărcare, încărcări pe suprafață, liniare și punctuale, încărcările utile ale încăperilor, încărcările derivate și combinațiile (CR 0-2012 sau EN 1990, cu coeficienții și combinațiile tale), pentru un calcul structural.
---

Grupul **Încărcări** din tabul **Structură** are încărcările pe care le preia un calcul structural: **Cazuri de încărcare…**, **Încărcare pe suprafață**, **Încărcare liniară** și **Încărcare punctuală**. Valorile sunt în kN, kN/m și kN/m².

![Grupul Încărcări din tabul Structură](shots/ribbon-loads.webp)

> Valorile pe care le livrează Lapin (încărcările utile din EN 1991-1-1 și coeficienții din EN 1990, cele recomandate) sunt **orientative**. Pune valorile anexei tale naționale și verifică-le înainte de a folosi rezultatele.

## Cazuri de încărcare

**Cazuri de încărcare…** deschide dialogul Încărcări. **Adaugă cazurile standard** face G1 (greutate proprie), G2 (finisaje și pereți despărțitori), Q-A (utilă, categoria A), S (zăpadă) și W (vânt).

![Fila Cazuri din dialogul Încărcări](shots/loads-cases.webp)

Un caz are un **Cod**, un **Nume**, un **Tip** (Permanentă, Variabilă sau Accidentală), o **Sursă** (Greutate proprie / încărcare permanentă, Finisaje, Utilă, Zăpadă, Vânt, Seism sau Definită de utilizator) și, pentru un caz de încărcare utilă, o **Categorie**. Cele trei câmpuri ψ0, ψ1 și ψ2 sunt coeficienții de combinare; lasă-le goale ca să se ia cei ai categoriei din tabel. O valoare care nu e un număr de la 0 la 1 e marcată și nu se păstrează.

**Adaugă cazurile lipsă** face un caz de încărcare utilă pentru fiecare categorie folosită de încăperi care nu are unul.

### Încărcarea pe zone (alternanță)

O acțiune variabilă, sau una permanentă pusă pe unele deschideri, pe o grindă sau o placă continuă dă cele mai mari momente în câmp când unele deschideri sunt încărcate și altele nu. Ca Lapin să încerce aceste așezări, dă cazului **Zone** în rândul lui: numele zonelor separate prin virgulă, în ordinea deschiderilor (de exemplu `L, C, R`; litere, cifre, `_` sau `-`, cel mult opt).

![Zonele lui Q-A și așezările lor în fila Cazuri](shots/loads-zones.webp)

Apoi, cât timp o unealtă de încărcare e pornită, bara oferă o **Zonă** lângă caz: alege deschiderea în care stă încărcarea sau **Întreg cazul** pentru o încărcare mereu prezentă.

Acolo unde cazul conduce o combinație la starea limită ultimă, Lapin face câte o combinație pentru fiecare așezare, cum recomandă SR EN 1992-1-1 5.1.3: toate zonele încărcate (păstrează combinația proprie a cazului, așa că oprirea ei înseamnă tot cea încărcată complet), zonele alternate încărcate și fiecare două zone vecine încărcate; un caz permanent cu zone ia γG,sup (1,35) pe zonele pe care le încarcă așezarea și γG,inf (0,80 în setul es, 1,00 în en) pe celelalte, așa că fiecare model de deschideri e o combinație proprie: zonele lui sunt luate ca acțiuni separate, partea favorabilă și cea nefavorabilă din SR EN 1990 6.4.3.1(4). Dă zone unui caz permanent doar unde se aplică asta, ca la o consolă și deschiderea din spatele ei; altfel SR EN 1990 (Tabelul A1.2(B), nota 3) ia toate acțiunile permanente din aceeași sursă cu un singur coeficient, iar SR EN 1992-1-1 5.1.3 păstrează γG pe toate deschiderile, ceea ce primește un caz permanent fără zone. Acestea sunt coeficienții acțiunilor permanente obișnuite; presiunea pământului, presiunea apei și celelalte seturi de coeficienți au ai lor (vezi ghidul de analiză). Greutatea proprie și orice încărcare pe tot cazul n-au zonă, deci în 6.10 și 6.10a rămân cu γG,sup în fiecare așezare; în 6.10b, fiecare acțiune permanentă nefavorabilă ia în schimb ξ·γG,sup (0,85 × 1,35 = 1,1475 cu valorile EN implicite), inclusiv greutatea proprie. Cu trei zone, o acțiune variabilă are cinci așezări. Alege **Toate așezările** lângă zone pentru fiecare dintre ele (7 pentru trei zone, 255 pentru opt): fiecare se rezolvă din nou în ordinul doi sau cu reazeme doar la compresiune, așa că rularea crește cu ele. Un caz permanent cu zone adaugă la așezările lui un model în plus, cel cu toate zonele la γG,inf: cu **Toate așezările**, 8 modele pentru trei zone și 256 pentru opt, iar modelele mai multor cazuri permanente cu zone se înmulțesc. Peste 256 de modele în total, Lapin nu face niciunul: cazurile permanente cu zone rămân cu γG,sup în fiecare zonă, iar o notă spune asta. Notele spun ce așezări s-au făcut și câte.

Acolo unde cazul **însoțește** o altă acțiune, sau în 6.10a, ia aceste așezări sau niciuna: fiecare combinație ultimă care îl ia se face o dată pentru fiecare (EN 1990 6.4.3.2). Peste 1024 de combinații ultime, Lapin încarcă în schimb toate zonele fiecărui caz însoțitor, iar o notă o spune. În combinațiile caracteristice, frecvente și cvasipermanente, într-o combinație a ta, în combinațiile listate de reguli și în cele ASCE 7 încarcă **toate zonele lui**. Un caz permanent în 6.10a își păstrează coeficienții modelelor de deschideri. Combinațiile listate de reguli, cele ASCE 7 și ale tale nu iau niciodată modele de deschideri. O zonă fără încărcare e lăsată deoparte. În fișierul IFC fiecare zonă e un caz de încărcare separat (codul lui `Q-A:L`), așa că fiecare combinație a unei așezări numește zonele pe care le încarcă.

## Așezarea încărcărilor

- **Încărcare pe suprafață**: dă clic pe colțuri, apoi apasă <kbd>Enter</kbd>.
- **Încărcare liniară**: dă clic pe cele două capete.
- **Încărcare punctuală**: dă clic unde acționează.

Cât timp o unealtă e pornită, bara liniei de comandă oferă **valoarea** încărcării și **cazul de încărcare** în care intră (implicit **Încărcare utilă (Q-A)**). Încărcarea intră pe nivelul activ.

**O încărcare mobilă.** O încărcare punctuală care poate sta în mai multe locuri (roata unui vehicul, un palan, o mașină grea) e încercată în fiecare dintre ele. Cu **Încărcare punctuală**, scrie celelalte poziții în **Mobilă, și la** ca deplasări în metri față de punctul pe care dai clic: perechi `dx, dy` separate prin `;` (de exemplu `3, 0; 6, 0` o încearcă unde dai clic, la 3 m și la 6 m mai departe pe x). Lasă câmpul gol pentru o încărcare fixă. Un caz are cel mult o încărcare mobilă, cel mult 24 de poziții, și nu are zone. Pozițiile sunt alternative, niciodată adunate: acolo unde cazul conduce o combinație, fiecare poziție e o combinație separată (`uls/…:@1`, `:@2`, …), ca acțiune însoțitoare fiecare combinație ia o poziție, o combinație a ta sau una ASCE 7 se face o dată pentru fiecare poziție, iar rezultatele cazului sunt înfășurătoarea pozițiilor lui. În fișierul IFC fiecare poziție e un caz de încărcare separat, iar încărcarea e marcată ca mobilă, cu toate pozițiile ei.

![O încărcare pe suprafață de 2,5 kN/m² desenată în living](shots/loads-plan.webp)

## Ce calculează Lapin pentru tine

Pe acestea nu le desenezi; Lapin le deduce din model de fiecare dată când le ceri, și urmează orice schimbare:

- **Greutatea proprie** a planșeelor, pereților, stâlpilor și grinzilor, din densitățile materialelor lor, în cazul a cărui sursă e greutatea proprie (G1).
- **Finisajele planșeelor**, din straturile lor, și **pereții neportanți** (LoadBearing debifat, sau un perete care nu spune nimic și e mai subțire de 10 cm ori nu e din zidărie sau beton: vezi [Calculul structural](analysis.md)), ca încărcări liniare, în cazul care enumeră finisajele și pereții despărțitori (G2).
- **Încăperile**: încărcarea utilă a categoriei unei încăperi pe aria ei, în cazul acelei categorii (Q-A, Q-B…).
- **Zăpada** și **vântul**, de îndată ce dai valorile amplasamentului (vezi [Zăpadă și vânt](#zăpadă-și-vânt)).

Un material fără densitate e lăsat pe dinafară, iar Rezumatul spune care.

## Încărcarea utilă a unei încăperi

Selectează o încăpere: proprietățile ei au o secțiune **Încărcare utilă**. **Categoria** ei e **Din funcție** (un living, un dormitor sau o bucătărie e A, un birou B, un depozit E1, un garaj F) dacă nu alegi alta, sau **None**. Dedesubt e **qk** dat de categorie.

![Încărcarea utilă a unei încăperi în proprietățile ei](shots/loads-room.webp)

## Tabelul încărcărilor utile

Fila **Încărcări utile** enumeră fiecare categorie cu folosința ei și **qk** în kN/m², cum recomandă EN 1991-1-1. Scrie în câmp valoarea anexei tale naționale; **Modificat** revine la valoarea implicită, care e cea a pachetului de reguli în uz (al lui Lapin: cea din EN 1991-1-1; a unui pachet propriu, în fila lui Încărcări, vezi [Reguli](rules.md)).

![Fila Încărcări utile](shots/loads-imposed.webp)

## Zăpadă și vânt

Fila **Zăpadă și vânt** are clima amplasamentului. Lapin nu livrează hărțile naționale: citește valorile amplasamentului tău din **CR 1-1-3/2012** (zăpada, figura 3.1 sau anexa A) și **CR 1-1-4/2012** (vântul, figura 2.1 sau anexa A), ori din anexa națională după care lucrezi, și scrie-le.

![Fila Zăpadă și vânt](shots/loads-climate.webp)

- **Zăpada**: **Încărcarea din zăpadă pe sol s0,k (kN/m²)**, **Expunerea Ce** (completă 0,8, parțială 1,0, redusă 1,2), **Coeficientul termic Ct** (1,0, în afară de cazul unui acoperiș vitrat care pierde căldură) și **Factorul de importanță γIs** (1,0 pentru clădirile obișnuite). **Aplică zăpada**.
- **Vântul**: **Presiunea de referință a vântului qb (kN/m²)**, **Categoria de teren** (de la 0 la IV, de la mare până în centrul unui oraș) și **Factorul de importanță γIw**. **Aplică vântul**.

Când pachetul de reguli folosit are regiuni (Gestionare → Setările proiectului… → Reguli → Climă, pentru Suedia comunele), deasupra apare **Alege din lista pachetului**: scrie sau alege regiunea și **Folosește regiunea**. Lapin completează s0,k al amplasamentului din sk al regiunii și qb din vb,0 al ei (qb = ½ · 1.25 kg/m³ · vb,0²), păstrează expunerea, coeficientul termic, terenul și factorii de importanță și face cazurile, într-un singur pas de anulare. Fila spune apoi că valorile amplasamentului sunt ale regiunii; scrie o valoare peste ele și regiunea nu mai e numită. Valorile regiunilor sunt ale pachetului, orientative: verifică-le cu ediția în vigoare.

![Alegerea regiunii amplasamentului](shots/loads-climate-region.webp)

Aplicarea lor face cazurile în care intră încărcările:

- **S**, zăpada netroienită, și **S+X**, **S-X**, **S+Y**, **S-Y**, zăpada troienită de un vânt care suflă spre fiecare latură: pe un acoperiș în două ape, panta dinspre vânt ia jumătate. Un troian care nu schimbă nimic aici (nicio pantă nu e expusă acelui vânt) e lăsat pe dinafară, iar Rezumatul spune asta.
- **W+X/s**, **W+X/p** și tot așa pentru cele patru direcții: vântul care suflă spre +X, −X, +Y, −Y, o dată cu **aspirația** acoperișurilor (/s) și o dată cu **presiunea** lor (/p).

Aranjamentele zăpezii și direcțiile vântului sunt alternative: o combinație ia doar una din fiecare.

Ce deduce Lapin din ele, de fiecare dată când le ceri:

- **Zăpada** pe fiecare pantă de acoperiș, pe m² în plan: s = γIs · μ1 · Ce · Ct · s0,k, cu μ1 = 0,8 până la 30°, apoi mai puțin, 0 la 60° și mai abrupt; pe un planșeu pe care nu-l acoperă nimic (o terasă, un acoperiș plat) μ1 = 0,8.
- **Vântul** pe pereți și acoperișuri: conturul clădirii e anvelopa convexă a pereților și stâlpilor; fațadele iau zonele A–E, acoperișurile plate F–I, un acoperiș în două ape F–J, după coeficienții din EN 1991-1-4, la presiunea înălțimii clădirii pentru categoria de teren. O fațadă își trece vântul grinzilor, riglelor și marginilor de planșeu de-a lungul ei, fâșia ei cea mai de jos terenului; un acoperiș, căpriorilor sau panelor lui. Acoperișurile în patru ape, presiunea interioară și troienele la parapeți nu sunt încă derivate.

> Aceste valori sunt **orientative**: coeficienții sunt cei recomandați de norme. Verifică-i după anexa ta națională.

## Rezumat

Fila **Rezumat** arată, pentru fiecare caz, încărcările desenate și totalul în kN, în total și pe fiecare nivel, apoi încărcările derivate una câte una, cu sursa lor. Te avertizează de încăperile a căror categorie nu are caz și notează ce a rămas pe dinafară.

![Fila Rezumat](shots/loads-summary.webp)

## Combinații

Fila **Combinații** enumeră combinațiile cazurilor, așa cum le scrie norma, orientative: pentru starea limită ultimă 1,35 pe acțiunile permanente și 1,5 pe cea variabilă conducătoare, celelalte cu ψ0 al lor; pentru starea limită de serviciu cele caracteristice, frecvente și cvasipermanente. Un caz care nu conține nimic nu participă. Grupul stării limită ultime cuprinde și combinațiile accidentale și seismice pe care le adaugi. Combinațiile de echilibru (EQU) au un grup al lor, când le ceri.

![Fila Combinații](shots/loads-combinations.webp)

### Coeficienții

Secțiunea **Coeficienți** din capul filei stabilește coeficienții parțiali γ și coeficienții de combinare ψ pe care îi folosesc combinațiile. Sunt ai tăi de verificat: seturile livrate de Lapin sunt orientative.

- **Set de coeficienți.** Un proiect nou ia **CR 0-2012 (România)**; un proiect făcut înainte de această setare rămâne cu **EN 1990 Anexa A1, valori recomandate**, deci combinațiile lui nu se schimbă. Cele două diferă prin ψ: CR 0-2012 ia zăpada cu 0,7, 0,5, 0,4, vântul cu 0,7, 0,2, 0 și acoperișurile (categoria H) cu ψ0 0,7, acolo unde EN are 0,5, 0,2, 0 la zăpadă, 0,6, 0,2, 0 la vânt și 0 la acoperișuri. Lista oferă și seturile pachetului de reguli în uz (Gestionare → Setările proiectului… → Reguli…, fila lui Încărcări): un set al țării tale, cu γ, ψ, expresia și ξ proprii. Un pachet le poate schimba și pe cele două ale lui Lapin; cu pachetul lui Lapin, sau cu o copie lăsată neschimbată, ele dau exact combinațiile pe care le-au dat mereu. Un proiect care numește un set pe care pachetul în uz nu-l are ia setul EN, iar notele spun asta.
- **Spania.** **CTE DB SE (Spania)** ia coeficienții parțiali și ψ din Documento Básico SE al Código Técnico de la Edificación, Tabelele 4.1 și 4.2: γG,inf 0,80, ψ1 al vântului 0,5 și împingerea pământului și presiunea apei cu coeficienți proprii pe cazurile permanente de aceste feluri. Se alege separat de NDP beton; [Analiza](analysis.md) spune ce conține și ce lasă deoparte.
- **Clasa de siguranță.** Apare când setul dă γd pe clase de siguranță: alege clasa proiectului, iar γd-ul ei înmulțește acțiunile nefavorabile ale combinațiilor ultime (acțiunile permanente cu γG,sup, cele variabile cu γQ, în 6.10 sau în 6.10a și 6.10b); acțiunile permanente favorabile ale ridicării din vânt își păstrează γG,inf, iar combinațiile de serviciu nu se schimbă. **Niciuna (γd 1)** lasă coeficienții așa cum sunt. Când setul dă ψ al zăpezii după s0,k, îl alege s0,k al amplasamentului (Zăpadă și vânt), iar notele spun care.
- **γG,sup, γG,inf, γQ.** Fiecare câmp arată valoarea în vigoare. Scrie valoarea ta și câmpul e marcat cu **Resetează**, care readuce valoarea setului.
- **Expresia.** **6.10** (implicit) sau **6.10a și 6.10b**: două expresii, a doua cu ξ (0,85 recomandat, între 0,5 și 1) pe acțiunile permanente. CR 0-2012 are doar expresia ei 6.9 (6.10 din EN), așa că 6.10a și 6.10b rămân alegerea ta.
- **ψ pe categorii.** Deschide tabelul ca să dai ψ0, ψ1 și ψ2 pentru o categorie (categoriile încărcărilor utile, zăpada, vântul); un rând gol ia valorile setului. ψ-ul propriu al unui caz (în fila Cazuri) are prioritate față de cel al categoriei.
- **Combinații de echilibru (EQU).** Oprite dacă nu le bifezi. Vezi mai jos.

![Coeficienții proiectului](shots/loads-combination-factors.webp)

Fiecare schimbare e un pas de undo; rulează din nou calculul ca să vezi efectul.

### Echilibru (EQU)

Bifează **Combinații de echilibru (EQU)** ca să verifici răsturnarea, alunecarea și ridicarea (EN 1990 6.4.2). Lapin face atunci aceste combinații pe lângă celelalte:

- Fiecare caz permanent, și fiecare zonă a unuia cu zone, este o acțiune de sine stătătoare. Ia γG,sup acolo unde destabilizează și γG,inf acolo unde stabilizează, și se face fiecare amestec al celor două.
- O acțiune variabilă se ia numai acolo unde destabilizează: cea conducătoare cu γQ, celelalte cu γQ ψ0, fiecare zonă pornită sau oprită. Acolo unde stabilizează, e lăsată deoparte.

Coeficienții sunt un tabel aparte, deci γG,sup, γG,inf și γQ ai proiectului nu îi schimbă:

| Set de coeficienți | γG,sup | γG,inf | γQ | Tabel |
|---|---|---|---|---|
| EN 1990 | 1,10 | 0,90 | 1,50 | A1.2(A) |
| CR 0-2012 | 1,10 | 0,90 | 1,50 | 7.3 (ECH) |
| CTE DB SE | 1,10 | 0,90 | 1,50 | 4.1, stabilitate |

La CTE DB SE, împingerea pământului ia 1,35 și 0,80, iar presiunea apei 1,05 și 0,95. ASCE/SEI 7 nu are un astfel de tabel, deci nu se face nicio combinație, iar o notă o spune. Peste 2048 de combinații de echilibru nu se face niciuna, iar o notă o spune.

Combinațiile de echilibru au înfășurătoarea lor, **Echilibru, EQU (înfășurătoare)**, în rezultate. Ele nu fac parte din înfășurătoarea ultimă, iar verificările de calcul nu le folosesc: compară reacțiunile cu ce ține structura jos.

### Oprirea unei combinații

Caseta **Pornit** de la începutul unui rând oprește sau pornește o combinație. O combinație oprită rămâne în listă, estompată, dar nu participă la rezultate, la înfășurători, la verificări și la export; notele spun câte sunt oprite.

### Combinațiile tale

**Adaugă o combinație** cere un nume, un **fel** și un coeficient pentru fiecare caz de încărcare; un câmp gol lasă cazul deoparte. Felul spune unde merge combinația:

- **Ultimă (SLU)** și **Accidentală**: înfășurătoarea ultimă și verificările (una accidentală se verifică cu γM al situației persistente, în favoarea siguranței).
- **Caracteristică**, **Frecventă** și **Cvasipermanentă (SLS)**: înfășurătoarea de serviciu; cea caracteristică și verificările de săgeată.
- **Seismică (cu AEd)**: coeficienții ei ± AEd, în înfășurătoarele seismică și ultimă, după ce sunt dați parametrii seismici.
- **Echilibru (EQU)**: numai înfășurătoarea de echilibru.

În rândul ei o poți redenumi, îi poți schimba felul, îi poți modifica coeficienții (creionul) sau o poți șterge. Dacă un caz de încărcare pe care îl numește a fost șters, rândul arată **Numește un caz de încărcare care nu mai există**, iar combinația rămâne în afara rezultatelor până îi dai din nou coeficienții. Un caz cu zone apare în rând ca cazul cu coeficientul scris de tine; analiza încarcă toate zonele cu acest coeficient.

## Încărcări dintr-un tabel

**Importă încărcări…** și **Importă cazuri de încărcare…** (în grup și în dialogul Încărcări) citesc încărcări și cazuri dintr-un fișier CSV sau Excel, ori din celule lipite dintr-un tabel: câte o coloană pentru fel, caz, nivel, coordonate, valoare și unitatea ei. Lapin ghicește coloanele, citește unități ca *4,5 kN/m* sau *2,5 kPa*, arată fiecare rând înainte de import, iar importul întreg este un singur pas de anulat. Vezi [Importul tabelelor](tables.md).

## Calculul

**Rulează calculul** (în același grup și în dialogul Încărcări) calculează cadrul sub aceste încărcări: vezi [Calcul structural](analysis.md).

## În fișierul IFC

**Exportă IFC, Fragments sau BOS…** are **Structural Analysis View (model analitic și încărcări)**: fișierul poartă atunci modelul analitic al pereților portanți, planșeelor, stâlpilor și grinzilor, cu cazurile de încărcare, încărcările și combinațiile, ca IFC Structural Analysis View. Vezi [Import și export](import-export.md).
