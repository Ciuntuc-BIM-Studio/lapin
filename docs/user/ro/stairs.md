---
title: Scări și rampe
order: 42
summary: Pui o scară sau o rampă între etaje sau până la orice înălțime, o configurezi în tipul ei și faci cele câteva trepte până la o terasă sau o ușă.
---

## Scări

Alege **Arhitectură → Scară** (<kbd>ST</kbd>). Dă clic la piciorul scării (mijlocul primei contratrepte), apoi într-un punct spre care urcă. La o scară în L sau în U, al treilea clic, la stânga sau la dreapta rampei, alege încotro întoarce. Scara urcă de la etajul ei la etajul de deasupra. Lapin calculează numărul de contratrepte, înălțimea lor și lățimea treptei din înălțime și din regulile tipului.

Selectează scara ca s-o modifici în panoul de proprietăți:

- **Tip de scară.** Forma, regulile, alcătuirea și balustrada vin din tip, configurat în **Arhitectură → Tipuri de scări**.
- **Lățime**, **Întoarcere**, **Decalaj la bază** și **Decalaj la partea de sus.**
- **Diferența de nivel.** Lasă câmpul gol și scara urcă până la etajul de deasupra. Cu o valoare, scara are o diferență de nivel proprie, oricare ar fi etajele. Folosește-o pentru câteva trepte între două cote de pe același etaj.
- **Fixat.** Contratreptele, înălțimea contratreptei, lățimea treptei și lungimea podestului, când vrei să le fixezi. Lasă-le goale și le hotărăsc regulile.
- **Verificări.** Fiecare valoare comparată cu regulile tipului, cu verde sau cu roșu.
- **Reguli proprii.** Deschide **Reguli proprii** ca să dai scării reguli ale ei peste cele ale tipului: contratreapta, lățimea treptei, pasul, lățimea, treptele dintr-o rampă și înălțimea liberă, câmpurile din fila **Reguli** a tipului. Un câmp gol urmează tipul, a cărui valoare apare în gri; un număr scris acolo e al scării, iar **Folosește regulile tipului** le ia pe toate înapoi. Fiecare schimbare e un pas de anulare. Verificările de mai jos măsoară scara după regulile care se aplică. Dacă regulile tipului se schimbă așa încât cele ale scării nu se mai potrivesc (o valoare minimă peste una maximă), se aplică regulile tipului și o notă spune asta; schimbă regulile scării sau șterge-le.

![Regulile proprii ale unei scări: valorile tipului în gri, lățimea minimă a treptei dată de această scară](shots/stair-own-rules.webp)

![Regulile tipului s-au schimbat sub ea: nota spune că se aplică regulile tipului](shots/stair-own-rules-set-aside.webp)

Scara cere un gol în placa de deasupra ei. Debifează **Gol în placa de deasupra** dacă placa trebuie să rămână întreagă.

## Formele scărilor și tipurile gata făcute

În **Arhitectură → Tipuri de scări**, fila **Formă** oferă: **Dreaptă**, **Dreaptă cu podest**, **În L** și **În U** (fiecare cu podest sau cu **trepte balansate**; o scară în U fără gol între rampe e scara „dog-leg”), **În spirală** (în jurul unui stâlp sau fără el), **Curbă**, **Bifurcată**: o rampă principală pe mijloc până la un podest, apoi două rampe care se întorc, câte una de fiecare parte, și **Patru rampe (ochi pătrat)**: patru rampe în jurul unui ochi de scară, cu trei colțuri. La o scară în spirală sau curbă, **Se rotește cu (°)** spune cât se întoarce; gol, hotărăsc contratreptele și treapta, iar dat, treapta rezultă din el. Fiecare scară îl poate schimba și în proprietățile ei.

Cu **Vedere → Interfață… → Folosește noul cadru de dialog** bifat, **Tipuri de scări** se deschide în cadrul de dialog (vezi [Interfața](interface.md)): lista tipurilor, cele gata făcute din bibliotecă și cele două intrări **Nou…** sunt în stânga, numele deasupra taburilor, iar taburile sunt **Formă** (forma, **În plan**, **Urcă**), **Reguli**, **Construcție** (structura, finisajul, balustrada) și **Date** (marca și parametrii), fiecare cu grupurile lui care se deschid și se închid și spun într-o linie ce au înăuntru. În dreapta, planul și secțiunea motorului pentru înălțimea de încercat, numerele și verificările.

O **În U** întoarsă cu **trepte balansate** își alege fiecare colț: **Trepte balansate la primul colț**, **Trepte balansate la al doilea colț** și **Trepte drepte între colțuri**, treptele de pe latura scurtă dintre ele. Cu trepte între ele sau cu alt număr la fiecare colț, fiecare colț se întoarce singur, iar ochiul scării e cât acele trepte: balansate, apoi o treaptă sau două, apoi iar balansate. **Scară în U cu trepte balansate** din bibliotecă are două în fiecare colț și o treaptă dreaptă între ele. Selectată, o scară cu trepte balansate își schimbă aceleași numere din proprietăți (**Balansate, colțul 1**, **Balansate, colțul 2**, **Trepte între**; gol: ale tipului). Planul desenează fiecare contratreaptă, treptele balansate și linia de pas prin ambele colțuri; 3D-ul, cantitățile și IFC-ul urmează, câte un IfcStairFlight pentru fiecare rampă dreaptă și treptele balansate ca o rampă WINDER.

![O scară în U cu două trepte balansate în fiecare colț și o treaptă dreaptă între ele](shots/stair-winder-u.webp)

![U-ul cu trepte balansate în plan: balansate, treapta dintre ele, balansate, linia de pas prin ambele colțuri](shots/stair-winder-u-plan.webp)

![Proprietățile unei scări cu trepte balansate: balansatele de la fiecare colț și treptele dintre ele](shots/stair-winder-u-properties.webp)

**Patru rampe (ochi pătrat)** urcă în jurul unui ochi de scară pe patru laturi, cu un sfert de întoarcere la fiecare din cele trei colțuri, ca o scară dintr-o casă a scării. **Colțurile făcute cu** întoarce toate trei colțurile pe **podest** sau cu **trepte balansate**; cu trepte balansate, **Trepte balansate la primul colț**, **Trepte balansate la al doilea colț** și **Trepte balansate la al treilea colț** îl aleg pe fiecare (fiecare colț e un pătrat cât lățimea scării, treptele balansate pornind în evantai din colțul ochiului). Contratreptele se împart egal între cele patru rampe, primele luând ce nu se împarte; **Podest după treapta** dă primei rampe numărul ei, restul se împart egal. Fiecare latură a ochiului e cât rampele de pe ea, și cel puțin **Latura minimă a ochiului scării**: o rampă mai scurtă decât latura ei pornește cu atât mai departe de colț, podestul dinaintea ei fiind mai lung (după trepte balansate, un podest al lui între ele și rampă). Ultima rampă ajunge lângă piciorul primei. **Întoarcere** (stânga sau dreapta) din proprietățile scării spune în ce parte se învârte, iar o scară cu trepte balansate își schimbă tot acolo colțurile (**Balansate, colțul 1**, **2** și **3**). Planul desenează fiecare contratreaptă, podestele sau treptele balansate și linia de pas prin cele trei colțuri, tăiată și întreruptă unde o traversează planul de secționare; balustrada merge în jurul ochiului și pe exterior. Golul pe care îl cere în planșeul de deasupra cuprinde ochiul și rampele din înălțimea liberă de trecere, dar lasă planșeul la colțul unde ajunge ultima rampă, ca să se iasă de pe scară pe planșeu. În IFC e o THREE_QUARTER_TURN_STAIR (cu podeste) sau o THREE_QUARTER_WINDING_STAIR (cu trepte balansate): câte un IfcStairFlight pentru fiecare din cele patru rampe, treptele balansate ca o rampă WINDER și fiecare podest o placă LANDING. **Scară în patru rampe (podeste)** și **Scară în patru rampe (trepte balansate)** (trei balansate la fiecare colț) din bibliotecă sunt gata de pus.

![Două scări în patru rampe în plan: una cu trei podeste, una cu trei trepte balansate la fiecare colț](shots/stair-four-flights-plan.webp)

![Scările în patru rampe în 3D](shots/stair-four-flights-3d.webp)

![Planșeul de deasupra scărilor în patru rampe, în plan: fiecare gol cuprinde ochiul și lasă colțul unde ajunge ultima rampă](shots/stair-four-flights-above.webp)

![Tipul scării în patru rampe: colțurile cu trepte balansate, balansatele de la fiecare colț, latura minimă a ochiului](shots/stair-four-flights-type.webp)

![Proprietățile unei scări în patru rampe cu trepte balansate: balansatele de la fiecare din cele trei colțuri](shots/stair-four-flights-properties.webp)

Biblioteca adaugă în proiect tipuri gata făcute: scară în U fără gol, scară cu trepte balansate, scară în U cu trepte balansate, scară în spirală, scară curbă, scară cu trepte în consolă, scară bifurcată și cele două scări în patru rampe.

În fila **Construcție**, **Alcătuire** alege placa sub trepte, treptele pline pe teren, **Trepte libere (în consolă, „plutitoare”)** (fiecare treaptă o placă prinsă în perete) sau **Trepte pe vange**.

**Balustrada** își are **Modelul**: **Stâlpi și mână curentă**, **Baluștri** (la cel mult **Distanța între baluștri**), **Panouri de sticlă**, **Cabluri** sau **Parapet plin**; **Mâna curentă** pătrată sau rotundă, înălțimea, **Retras de la margine**, cât **Continuă dincolo de capete** și culoarea. În panoul de proprietăți, **Balustradă** o pune pe alte părți decât tipul, pentru o singură scară.

![Tipul scării în spirală, cu treptele numerotate](shots/stair-spiral.webp)

### Scara în spirală sau curbă: dimensiunile, stâlpul, treapta interioară, intradosul

**Dimensionată după**, în fila **Formă**, spune ce două dimensiuni dai: **Raza interioară și lățimea** (ca înainte), **Raza exterioară și lățimea** (raza interioară e ce rămâne; o scară cu altă lățime în proprietățile ei își păstrează raza exterioară) sau **Raza interioară și cea exterioară** (lățimea e între ele, iar o lățime dată în proprietățile scării nu se ia în seamă). A treia dimensiune e scrisă sub câmpuri. La spirală, **În jurul unui stâlp** e bifat implicit; debifează-l pentru o spirală fără stâlp (cu treptele purtate de un perete, de o vangă sau de placă): 3D-ul și planul nu mai au stâlpul.

În fila **Reguli**, o scară în spirală sau curbă are **Treapta minimă pe latura interioară**: cea mai îngustă treaptă permisă pe latura dinspre centru, cum cer unele norme. **Măsurată de la marginea interioară** spune unde se măsoară: 0 chiar pe marginea interioară, sau cât de departe de ea cer normele tale. Verificarea *Treapta pe latura interioară* se adaugă celorlalte în listă și pe scară; 0 o lasă deoparte.

În fila **Construcție**, o scară în spirală sau curbă făcută cu **Placă înclinată sub trepte** poate avea **Intrados neted (placă elicoidală)**: placa trece pe sub trepte la o grosime sub colțurile lor interioare, o singură suprafață elicoidală, în loc ca fiecare treaptă să fie în trepte sub următoarea. Are mai puțin beton; cantitățile îl măsoară. Treptele libere și cele pe vange nu au placă, deci nici această opțiune.

### Balustradele, una câte una

Fiecare balustradă a unei scări poate fi selectată singură: dă clic pe ea într-un plan sau în 3D. Panoul de proprietăți arată atunci doar acea balustradă: **Partea** (stânga sau dreapta la urcare), **Felul** (o **Balustradă**, sau o **Mână curentă pe perete**: mâna curentă pe console, fără montanți, pentru partea de lângă un perete), **Înălțimea**, **Modelul** și **Mâna curentă**. Lăsate goale, fiecare e a tipului scării. **Delete** (sau **Șterge balustrada**) scoate balustrada de pe acea parte și o lasă pe cealaltă; **Pune-o la loc** o aduce înapoi. **Selectează scara** te întoarce la scara întreagă.

Înălțimea balustradei se măsoară pe verticală de la linia nasurilor treptelor până la axa mâinii curente, iar mâna curentă merge paralel cu panta. La picior începe cu o jumătate de treaptă înaintea primului nas, tot pe pantă, și coboară acolo la montantul ei de pe pardoseală; sus se termină cu o jumătate de treaptă după ultimul nas, orizontal, la înălțimea ei peste pardoseală. La podest merge orizontal la înălțimea ei peste podest, pe exteriorul întoarcerii sau drept peste gol, și urcă pe rampa următoare cu o jumătate de treaptă înaintea primului ei nas: fără întreruperi și niciodată mai jos decât înălțimea ei. **Continuă dincolo de capete** o duce mai departe, orizontal, la ambele capete.

![O scară în U fără gol: un clic pe balustrada din dreapta selectează doar acea balustradă](shots/stair-railing-properties.webp)

![Scara în plan, cu balustrada selectată evidențiată](shots/stair-dogleg-plan.webp)

![Scara în 3D: balustrada selectată singură, pe cealaltă parte o mână curentă pe perete](shots/stair-dogleg-3d.webp)

### Placa unei scări în U fără gol

O scară de beton e o singură placă: placa fiecărei rampe intră în podest, astfel că intradosul rampei întâlnește intradosul podestului într-o singură linie, fără crestătură la marginea podestului, fără treaptă și fără beton numărat de două ori. În fila **Construcție**, **Fundație sub prima rampă** pune piciorul primei rampe pe o fundație proprie (cu **Adâncimea fundației** sub pardoseală și **Lățimea tălpii** sub prima treaptă, la fața primei contratrepte), exportată în IFC ca IfcFooting. În IFC fiecare balustradă e un IfcRailing al scării (BALUSTRADE, sau HANDRAIL pe perete) cu partea, felul și înălțimea ei, și își păstrează GlobalId-ul când scara se schimbă.

### Podestul

La o scară în L, în U sau bifurcată, și la una dreaptă cu podest, locul podestului îl alegi tu. **Podest după treapta** (în **Tipuri de scări**, în fila **Formă**, și în proprietățile scării) spune după care contratreaptă a primei rampe vine podestul; gol, vine la jumătate. La o scară **în L** cu podest (nu cu trepte balansate), **Lățimea podestului** dă cât se întinde podestul în sensul întoarcerii, separat: gol sau 0, e cât lățimea scării. **Lungimea podestului** rămâne cât se întinde pe lungul primei rampe. Scara în spirală și cea curbă n-au podest, deci n-au nici unul dintre aceste câmpuri.

### Podestul

La o scară în L, în U sau bifurcată, și la una dreaptă cu podest, locul podestului îl alegi tu. **Podest după treapta** (în **Tipuri de scări**, în fila **Formă**, și în proprietățile scării) spune după care contratreaptă a primei rampe vine podestul; gol, vine la jumătate. La o scară **în L** cu podest (nu cu trepte balansate), **Lățimea podestului** dă cât se întinde podestul în sensul întoarcerii, separat: gol sau 0, e cât lățimea scării. **Lungimea podestului** rămâne cât se întinde pe lungul primei rampe. Scara în spirală și cea curbă n-au podest, deci n-au nici unul dintre aceste câmpuri.

### Treapta de sosire

Când placa de sus are o alcătuire groasă (încălzire în pardoseală, izolație la zgomot de impact) care nu poate prelua ultima contratreaptă, scara se poate termina cu o treaptă a ei la nivelul acelui etaj. În fila **Construcție**, la **Finisajul treptei**, bifează **Treaptă de sosire la nivelul etajului**: după ultima contratreaptă mai vine o treaptă, cu fața la nivelul etajului de sus, cu același finisaj și aceeași grosime ca celelalte trepte, pe betonul scării. Contratreptele rămân aceleași; scara e cu o treaptă mai lungă în plan, iar sosirea ei și golul din placa de deasupra se mută cu o treaptă mai departe. Planul desenează treapta și marginea ei din spate, de unde începe pardoseala; numărul ultimei trepte stă pe ea. Cantitățile o numără (o treaptă în plus în rampă, lungimea și finisajul treptelor mai mari), iar Pset_StairCommon din IFC are o treaptă în plus. Termină ultima rampă a unei scări drepte, în L, în U sau bifurcate; scara în spirală, cea curbă și cea din schiță n-o au.

![Un tip de scară care se termină cu o treaptă de sosire la nivelul etajului](shots/stair-top-tread-type.webp)

![Scara în plan: treapta de sosire după ultima contratreaptă, treptele numerotate sub tăietură, eticheta ei și o etichetă de scară](shots/stair-top-tread-plan.webp)

### Nasul treptei, finisajul contratreptei și stratul de pozare

Înălțimea contratreptei și lățimea treptei se măsoară pe treptele finite, pe care se calcă. În fila **Construcție** spui cum e alcătuit finisajul, iar betonul se ia după el:

- **Nasul treptei modelat pe finisaj**: finisajul fiecărei trepte trece de linia contratreptei cu **Nasul treptei**, deci placa are adâncimea treptei plus nasul (plus grosimea finisajului contratreptei următoare: placa se oprește la fața din spate a acestuia). Debifat, nasul e doar scris în proprietăți, ca până acum.
- **Finisajul contratreptei**: o grosime și un material al lui (implicit cel al treptei). Finisajul fiecărei contratrepte stă pe treapta de dedesubt, cu fața pe linia contratreptei, până sub finisajul treptei ei.
- **Strat de pozare (mortar sau adeziv)**: o grosime (și un material, implicit Mortar) sub finisajul treptei și în spatele finisajului contratreptei, până la beton: finisajul treptei se oprește la spatele finisajului contratreptei care stă pe el, iar golul din spate e strat de pozare.

Betonul coboară cu finisajul treptei și stratul lui și se retrage cu finisajul contratreptei și stratul lui, astfel încât treptele finite păstrează înălțimea și lățimea din verificări, de la prima treaptă de pe pardoseală până la ultima, spre etajul de sus. Placa podestului se retrage acolo unde ajunge o rampă, iar finisajul lui trece peste ultima contratreaptă cu nasul. Secțiunile și 3D arată straturile; planul desenează fața fiecărei trepte la nasul ei. Cantitățile adaugă adâncimea finisajului treptei de executat, nasul, înălțimea și aria finisajului contratreptelor și volumul stratului de pozare, separat de beton; IFC exportă finisajul contratreptelor ca IfcCovering (CLADDING), stratul de pozare ca un IfcCovering separat, iar nasul în Pset_StairCommon. Finisajul contratreptei e pentru rampele și podestele de beton (placă sau plină); treptele balansate, scara în spirală, cea curbă și cea din schiță primesc doar stratul de pozare sub finisajul treptei. Totul e oprit implicit, deci o scară desenată înainte rămâne cum era.

![Un tip de scară cu nasul pe finisajul treptei, finisaj de contratreaptă și strat de mortar](shots/stair-finish-layers-type.webp)

![O secțiune de-a lungul scării: treptele finite, finisajul contratreptelor, stratul de pozare și betonul retras](shots/stair-finish-layers-section.webp)

### Extrasul de trepte și contratrepte

Treptele și contratreptele se fac la bucată, pe măsura scării, nu se cumpără la metru pătrat. **Arhitectură → Extras de trepte și contratrepte** (la **Circulații**) face un extras cu câmpuri din șablonul livrat **Trepte și contratrepte**: pentru fiecare scară (după marcajul ei) câte un rând pentru fiecare fel de piesă de aceeași mărime și finisaj, piesele așa cum se execută: o treaptă lungă cât lățimea rampei și adâncă cât lățimea treptei plus nasul modelat pe ea și grosimea finisajului contratreptei următoare, sub care intră, un finisaj de contratreaptă înalt cât contratreapta minus finisajul treptei, treapta de sosire, și treptele cu formă ale treptelor balansate și ale scărilor în spirală (măsurate după placa din care se taie). Fiecare rând are prima și ultima treaptă pe care le cuprinde, cum le numerotează planul, ca piesa să fie găsită pe desen; grosimea, nasul, finisajul, câte sunt și aria lor. **Configurează…** îl schimbă ca pe orice extras cu câmpuri; rândurile lui sunt piesele **Trepte și contratrepte ale scărilor** (**Rânduri** în editor), fiecare cu câmpurile ei: **stairPiece**, **stairPieceStep**, **stairPieceFlight**, **stairPieceLength**, **stairPieceDepth**, **stairPieceThickness**, **stairPieceMaterial**, **stairPieceNosing**, **stairPieceArea**, **stairPieceShaped**, **stairPieceCount** și **stairPieceRef** (marcajul scării și numărul treptei, de exemplu *ST1/7*). O scară fără finisaj al treptelor nu are niciuna.

![Treptele și contratreptele de comandat, pe scară, piesă, mărime și finisaj](shots/stair-pieces-schedule.webp)

### Treptele numerotate

La **În plan**, în fila **Formă**: **Numerotează treptele** scrie numărul fiecărei trepte într-un cerc, de la prima contratreaptă în sus; **Etichetă** scrie contratreptele, înălțimea și lățimea treptei și lățimea scării lângă picior; **„UP” la piciorul săgeții** arată de unde pornește. Planurile și planșele le arată. Cuvintele săgeții, **UP** la picior și **DN** acolo unde planul etajului de deasupra o vede coborând, se scriu în limba desenelor proiectului (**Gestionare → Standarde de desen → Limba desenelor**: **URCĂ** și **COBOARĂ** în română, **SUBE** și **BAJA** în spaniolă); scrieți cuvinte proprii tipului în **Cuvânt pentru urcare** și **Cuvânt pentru coborâre** ca să fie folosite acelea, sau lăsați-le goale ca să urmeze limba. Numerele stau lângă linia de pas, niciodată pe ea: în dreapta ei la urcare pe o scară dreaptă, pe partea exterioară a unei întoarceri, spre exterior pe o scară în spirală.

**Eticheta** scrie ce spune tipul de etichetă **Scară** al proiectului, implicit `Risers {stairRisers} × {stairRiserHeight}|Tread {stairTread}|Width {stairWidth}`: aceleași rânduri ca până acum. Schimbă acel șablon în **Gestionare → Standarde de desen → Etichete** și eticheta fiecărei scări îl urmează. Același tip de etichetă etichetează o scară în orice vedere: **Adnotări → Etichetă**, cu **Scară** aleasă în lista din bară, scrie acele rânduri într-o casetă cu linie de indicație. Câmpurile ei sunt calculate din scara așa cum e acum: `{stairRisers}` (contratreptele), `{stairRiserHeight}` (înălțimea contratreptei), `{stairTread}` (lățimea treptei), `{stairTreads}` (treptele), `{stairWidth}` (lățimea) și `{stairHeight}` (înălțimea urcată), lungimile în milimetri; rezistența la foc e `{Pset_StairCommon.FireRating}` (sau parametrul tău **Fire rating**, `{FireRating}`), iar orice alt parametru sau formulă se citește ca în orice etichetă. Un proiect ale cărui tipuri de etichete au fost schimbate înainte n-are tipul **Scară**: adaugă unul pentru **IfcStair** cu acel șablon.

![Trepte numerotate în plan, o scară bifurcată și una cu trepte în consolă](shots/stair-numbers-plan.webp)

![O scară în spirală, una bifurcată și una cu trepte în consolă, în 3D](shots/stair-shapes-3d.webp)

### Scara în plan: tăiată la planul de secționare

Un plan taie scara acolo unde o traversează planul lui de secționare (1,20 m peste etaj, dacă vederea nu are altă înălțime de tăiere), ca în standardele de desen. Treptele de sub tăietură se desenează văzute; o linie de întrerupere traversează rampa, oblic, acolo unde nasurile treptelor ajung la înălțimea tăieturii; treptele de deasupra se desenează cu linie întreruptă, ca tot ce e deasupra tăieturii. Linia de pas continuă până sus, întreruptă după linia de întrerupere, cu săgeata sus. Când tăietura cade pe trepte balansate sau pe o scară în spirală, linia de întrerupere traversează drept linia de pas în acel loc. O scară aflată toată sub tăietură (treptele de la intrare) se desenează întreagă.

La **În plan**, **Deasupra planului de secționare** alege **Cu linie întreruptă**, **Nedesenat** (scara se oprește la linia de întrerupere, cu săgeata pe ea, iar numerele de deasupra tăieturii lipsesc) sau **Scara întreagă, fără tăietură**; **Linia de întrerupere** e **În zigzag** sau **Două linii paralele**. Cu **Cu linie întreruptă** și treptele numerotate, debifează **Numerotează și treptele de deasupra planului de secționare** ca să numerotezi doar treptele de sub tăietură: cele de deasupra se desenează mai departe, cu linie întreruptă, fără numere. Planul de pe ecran, planșele și PDF-ul lor sunt desenate de același motor, deci arată aceeași scară. **Rampa de la nivelul inferior în planurile de sus** spune cum desenează un plan al nivelului de deasupra o scară care urcă de jos: partea de sub secționarea propriului ei nivel (rampa dinaintea liniei de întrerupere, cea desenată deja în planul de dedesubt) **Continuu** (ca restul, toată scara ca înainte), **Cu linie întreruptă** sau **Halftone** (griul estompat al proiectului); partea de deasupra întreruperii, treptele care ajung la acest nivel, rămâne continuă, iar balustradele urmează aceeași împărțire. Un tip de scară nou e **Cu linie întreruptă**; tipurile făcute înainte păstrează **Continuu**, deci niciun plan nu se schimbă singur. **Aplică la toate tipurile de scară** pune alegerea afișată pe toate tipurile de scară din proiect deodată (rampele rămân cum sunt), un singur pas de anulare. Ca restul tipului, merge cu **Salvează în bibliotecă**.

![Tipul care numerotează doar treptele de sub tăietură](shots/stair-numbers-under-cut-type.webp)

### Scara pe etajul de deasupra

Planul etajului în care ajunge o scară o arată și pe ea: partea scării care ajunge la acel etaj, tăiată de plan, cu trepte, podest și linia de pas, iar săgeata se încheie cu **DN** (în jos) la ultima treaptă, în loc de **UP** la picior. **Eticheta** cu mărimile scării se scrie doar în planul etajului de la care pornește. Treptele numerotate și celelalte alegeri de la **În plan** urmează tipul scării, ca pe etajul ei. Placa etajului ascunde ce e sub ea: planul arată doar partea scării care se vede prin golul din placă, iar restul, de sub placă, nu se desenează. Golul pe care îl cere scara cuprinde doar ce intră în înălțimea liberă, deci e de obicei mai scurt decât scara.

### Unde scara întâlnește o grindă, o placă sau un perete

O scară sau o rampă cedează în fața structurii în care intră. Acolo unde placa ei înclinată urcă în grinda care o reazemă, unde un podest intră într-o placă sau unde o rampă a scării intră într-un perete ori într-un stâlp, scara se oprește la fața acelui element: grinda, placa sau peretele rămân întregi. O secțiune desenează atunci cele două betoane ca o singură suprafață când sunt din același material (fără linie între ele, iar intradosul înclinat al scării se oprește la grindă) și păstrează linia dintre ele când materialele diferă. Volumul de beton al scării, în cantitățile ei și în deviz, lasă deoparte ce se află în grindă sau în placă, deci e numărat o singură dată. Scările și rampele au rangul 45 în **Gestionare → Setările proiectului… → Ordinea de tăiere**, sub pereți (50), plăci (60), grinzi (80) și stâlpi (90), și nu taie nimic. O grindă, o placă sau un perete dintr-un material la care **Se îmbină cu alte elemente** e debifat nu taie scara.

![Secțiune printr-o scară de beton care intră în grinda care o reazemă: un singur beton, fără linie între ele](shots/stair-meets-beam-section.webp)

## Scara din schiță

Când nicio formă gata făcută nu se potrivește, desenează scara ca în Revit. **Arhitectură → Circulații → Scară din schiță** (sau scrie `STS`) deschide o planșă proprie: un plan al nivelului, cu formularul lateral al scării alături. Desenează cu uneltele din Desen linii de patru roluri, alese cu butoanele din capul formularului:

- **Limită** (desenată verde): cele două laturi ale scării, o linie sau arce cap la cap pe fiecare parte. O linie fără rol se socotește limită.
- **Contratreaptă**: câte o linie pentru fiecare contratreaptă, de la o latură la cealaltă. Dacă nu desenezi nici una, regulile tipului hotărăsc câte sunt, iar ele se distribuie uniform pe linia de la mijlocul distanței dintre laturi.
- **Traseu**: arată doar în ce sens urcă scara, de la începutul traseului. **Urcă în sens invers** îl întoarce.
- **Podest** (desenat albastru): un contur închis, de exemplu un dreptunghi, în jurul unui podest, între cele două contratrepte de la capetele lui. Treapta din interior devine podest oricât de adâncă ar fi: o placă orizontală de grosimea podestului din tipul scării, pe care secțiunile o taie ca pe orice podest. Fără contratrepte desenate, la fiecare capăt al podestului vine o contratreaptă, iar celelalte se împart pe rampele dinainte și de după.

![Planșa scării: două linii de limită verzi, formularul lateral cu valorile pe care le dau](shots/stair-sketch-board.webp)

Pe măsură ce desenezi, formularul lateral arată ce fac liniile: contratrepte (cele desenate și câte cere înălțimea), contratreapta și treapta, lățimea și podestele, sau ce nu e în regulă. Un contur **Podest** sau un spațiu mare între două contratrepte devine **podest**; laturile curbe (arce) dau trepte balansate care se răsucesc în jurul curbei. Dacă unele valori ies din regulile tipului de scară, **Verificările** scării spun care.

**Termină schița** face scara într-un singur pas de anulare sau spune de ce nu se poate (planșa rămâne deschisă); **Renunță** renunță la schiță. Scara este apoi ca oricare alta: simbolul ei în plan e tăiat la planul de secționare, primește balustrade, golul din placa de deasupra, cantitățile și IFC-ul ei. Alcătuită ca **Placă înclinată sub trepte** (**Construcție** din tipul ei), stă pe o placă înclinată de grosimea plăcii, sub trepte, ca o rampă de forma tipului; podestele ei sunt plăci orizontale.

![Scara în plan](shots/stair-sketch-plan.webp)

![Scara în 3D](shots/stair-sketch-3d.webp)

Ca s-o schimbi, selectează scara și alege **Editează schița** (clic dreapta, sau în proprietăți): se deschide din nou planșa cu liniile scării. La o scară cu forma tipului ei, **Desenează din schiță** începe o schiță pe ea, iar **Folosește forma tipului** scoate schița de pe scară. O scară desenată din schiță arată în proprietăți contratreptele, înălțimea contratreptei, treapta și lungimea în plan, în loc de valorile fixe ale tipului.

![O scară desenată din schiță, în proprietăți](shots/stair-sketch-properties.webp)

## Trepte de intrare (o terasă)

Treptele până la ușa de la intrare au o diferență de nivel proprie: urcă de la teren, aflat cu câteva trepte sub parter, până la ±0.00. Lapin are pentru ele un tip de scară gata făcut, **Trepte de intrare**: lat de 2 m, trei contratrepte de 150 mm, din beton plin turnat pe teren, fără balustradă.

![Trepte de intrare în fața unei terase, în plan](shots/entrance-steps-plan.webp)

1. **Terasa.** Desenează podestul ca placă: alege **Arhitectură → Placă** (<kbd>SB</kbd>) și dă clic pe conturul ei în afara peretelui, în fața ușii. Fața de sus a plăcii e la cota etajului ei (±0.00 la parter), iar tipul ei îi dă grosimea. Ca să schimbi grosimea, fă un tip de placă pentru terase în **Arhitectură → Tipuri de plăci**, de exemplu 150 mm de beton.
2. **Treptele.** Alege **Arhitectură → Trepte de intrare**. Dă clic pe mijlocul marginii terasei, apoi în partea spre care ies treptele. Treptele urcă până la marginea terasei și se termină la ±0.00. Pornesc cu 450 mm mai jos: **Decalajul la bază** e −450 mm.
3. **Înălțimea.** Selectează treptele. La **Diferența de nivel** scrie diferența reală dintre teren și terasă, de exemplu 300. Capătul de sus rămâne la terasă și piciorul se ridică: decalajul la bază devine −300 mm, iar treptele au două contratrepte. Cu **Lățime** le faci cât terasa de late, de exemplu 2400.

![Proprietățile treptelor de intrare: diferența de nivel, decalajul la bază, cotele](shots/entrance-steps-properties.webp)

**Niveluri** arată unde pornesc și unde se termină treptele, de exemplu −0.45 → ±0.00. Cu o singură contratreaptă (o diferență de nivel de 150 mm), treapta este chiar marginea terasei și nu mai rămâne nicio treaptă de construit. Dă-le două contratrepte sau mai multe ca să ai trepte în fața terasei.

Tipul intră în proiect prima oară când îl folosești. Ca să-l schimbi, deschide **Arhitectură → Tipuri de scări** și alege **Trepte de intrare**:

- **Formă → Urcă → O înălțime proprie.** Diferența de nivel a tipului, urcată **Până la cota etajului, de dedesubt (o intrare)**; fiecare scară o poate schimba în continuare la **Diferența de nivel**.
- **Reguli → Setul de reguli → trepte de intrare.** Contratrepte de 120–170 mm și trepte de 300–400 mm, cu voie pentru o singură contratreaptă.
- **Construcție → Alcătuire.** **Plin, turnat pe teren** umple treptele până la bază. **Placă înclinată sub trepte** le face ca pe o scară interioară.

![Tipul Trepte de intrare în configuratorul de scări](shots/stair-types.webp)

Ca orice alt tip de scară să urce o înălțime proprie, alege **Urcă → Până la → O înălțime proprie** în fila lui **Formă** (vezi secțiunea următoare). Ca să transformi o scară deja pusă în trepte de intrare, alege-i **Trepte de intrare** la **Tip de scară**: coboară astfel încât capătul ei de sus să fie la cota etajului.

![Casa cu terasa și treptele de intrare, în 3D](shots/entrance-steps-3d.webp)

În IFC, treptele sunt un IfcStair de tipul STRAIGHT_RUN_STAIR. Rampa lui e un IfcStairFlight cu NumberOfRisers, NumberOfTreads, RiserHeight și TreadLength, iar Pset_StairCommon are aceleași valori. Terasa e un IfcSlab.

## O scară până la orice înălțime

O scară nu trebuie să meargă neapărat de la un etaj la următorul. În fila **Formă** a tipului, **Urcă → Până la** alege **Etajul de deasupra** sau **O înălțime proprie**, cu **Diferența de nivel**, iar **Pornește** spune de unde pornește:

- **Până la cota etajului, de dedesubt (o intrare).** Se termină la cota etajului și pornește mai jos cu diferența de nivel, ca treptele de intrare.
- **De la cota etajului în sus (o terasă, o platformă).** Pornește de la cota etajului și urcă diferența de nivel: de exemplu 1,20 m până la o terasă sau o rampă de descărcare.

Fiecare scară pusă poate urca altă înălțime: scrie-o la **Diferența de nivel** în proprietățile ei (gol: a tipului). Când urcă de la cotă, o diferență nouă păstrează piciorul pe loc; când vine de dedesubt, păstrează capătul de sus.

## Spațiul de sub scară

Spațiul de sub o rampă se poate mobila: un dulap de depozitare, un birou în dulap, un colț de lectură, un hol de intrare cu bancă și cuiere, o căsuță de joacă pentru cei mici sau un culcuș pentru câine. Selectează o scară cu rampe drepte și dă clic pe **Spațiul de sub scară…** jos în proprietățile ei (sau **Arhitectură → Spațiu sub scară**).

![Configuratorul spațiului de sub scară: colțul de lectură sub rampă](shots/under-stair-dialog.webp)

Configuratorul arată stilurile gata făcute în stânga: **Dulap de depozitare**, **Birou în dulap**, **Colț de lectură**, **Hol de intrare**, **Căsuță de joacă pentru cei mici** și **Culcuș pentru câine**, iar deasupra lor stilurile proiectului. Alege unul și schimbă-l la mijloc:

- **Amplasare.** **Sub rampa** (la o scară în L sau U), **Latura deschisă** (implicit cea opusă întoarcerii), unde **Începe la** și **Se termină la** de-a lungul rampei (gol: de unde intradosul e la 300 mm peste pardoseală, până la ultima contratreaptă) și **Adâncimea** (gol: cât lățimea scării).
- **Fața.** **Partea joasă** închisă cu **Uși de dulap** (fiecare cam de **Lățimea ușii**, cu **Rafturi în spatele ușilor**), un **Panou închis** sau **Lăsat deschis**; o **Bibliotecă la capătul înalt**.
- **Element principal.** Un **Birou cu un raft** (și o lampă), o **Bancă cu perne** (cu sertare în față), o **Bancă de hol și cuiere** (cu compartimente pentru pantofi dedesubt), o **Ușă de căsuță de joacă** (și o **Fereastră lângă ușă**) sau un **Pat de câine** în spatele unui gol ancadrat, fiecare cu dimensiunile lui.
- **Materiale.** **Grosimea plăcii de mobilier** și materialele pentru **Corp**, **Fronturi** și **Țesătură**, din cele ale proiectului.

În dreapta, previzualizarea arată spațiul văzut din latura deschisă, sub intradosul rampei, și de sus, lungimea, adâncimea și înălțimile lui și piesele. Fiecare piesă e tăiată de pantă; o piesă care nu are loc (un birou unde scara e prea joasă) e lăsată deoparte, iar previzualizarea spune asta. **Creează** sau **Aplică** e un singur pas de anulare. **Salvează ca stil…** păstrează mobilierul ca stil al proiectului; **Actualizează stilul** îl salvează din nou, iar toate spațiile stilului îl urmează.

![Spațiul de sub scară în panoul de proprietăți](shots/under-stair-properties.webp)

Spațiul e un element separat, găzduit de scara lui. Când scara se schimbă (lățime, rotire, trepte, tip), spațiul se reface sub ea, iar odată cu scara se șterge și el. Câmpurile de amplasare sunt în panoul de proprietăți, iar **Configurează…** redeschide configuratorul.

![Cele șase stiluri, sub șase scări](shots/under-stair-3d.webp)

Planurile, secțiunile, fațadele și planșele îl desenează ca pe orice alt element: secționat unde îl taie planul, văzut dedesubt.

![Colțul de lectură în plan, celelalte alături](shots/under-stair-plan.webp)

![O secțiune de-a lungul rampei prin colțul de lectură](shots/under-stair-section.webp)

**Arhitectură → Extrasul spațiilor sub scară** listează piesele fiecărui spațiu, cu bucățile, materialul și volumul lor, și totalurile pe material. În IFC, spațiul e un IfcElementAssembly („Under-stair space”) din IfcFurniture (rafturi, birou, bancă, perne, pat), IfcDoor, IfcPlate, IfcDiscreteAccessory (mânere, cuiere) și IfcLightFixture, legat de IfcStair-ul lui.

## Rampe

Alege **Arhitectură → Rampă** (<kbd>RU</kbd>). Dă clic pe mijlocul capătului de jos al rampei, apoi pe un punct în direcția în care urcă; pentru una în L sau în zigzag, un al treilea clic la stânga sau la dreapta tronsonului spune încotro întoarce. Prima dată, proiectul primește din bibliotecă **Ramp 6 %**: lată de 1,20 m, cu panta de 6 %, în tronsoane de cel mult 9 m cu podeste de 1,50 m între ele, o placă de beton armat sub un finisaj, mâini curente pe ambele părți. Urcă până la etajul de deasupra, dacă tipul sau **Diferența de nivel** nu spun altceva.

**Arhitectură → Rampă de intrare** se pune ca treptele de intrare: dă clic pe mijlocul marginii terasei, apoi în partea spre care iese rampa. Urcă 450 mm de la teren până la ±0,00, plină, turnată pe teren, iar **Diferența de nivel** o schimbă ca la trepte.

Tipurile de rampe se fac în același configurator, **Arhitectură → Tipuri de scări**, cu **Tip de rampă nou**, sau din bibliotecă: **Switchback ramp** (în zigzag) și **Entrance ramp** (de intrare):

- **Formă.** **Dreaptă**, **Dreaptă, cu podeste**, **În L** sau **În zigzag (dus-întors)** cu **Ochiul scării** dintre tronsoane; **Lățimea**, **Panta** în procente, **Cea mai lungă rampă** (mai lungă, rampa se împarte în tronsoane egale cu podeste între ele) și **Lungimea podestului**. Lungimea în plan e înălțimea împărțită la pantă: 3 m la 6 % înseamnă 50 m. **Urcă** merge ca la scări.
- **Reguli.** **Panta cea mai mare** (8 % implicit), **Lățimea minimă** și **Înălțimea liberă**. Verificările arată cu roșu o pantă mai mare decât permit regulile, un tronson mai lung decât cel mai lung și un podest mai scurt de 1,50 m sau decât lățimea rampei.
- **Construcție.** **O placă înclinată din beton armat**, cu **Grosimea plăcii**, sau **Plin, turnat pe teren**; finisajul și balustrada ca la scări.

![Rampa în zigzag în configurator](shots/ramp-types.webp)

Selectează o rampă ca să-i vezi tipul, **Lățime**, **Întoarcere**, **Decalaj la bază** și **Diferența de nivel**, o **Pantă** și o **Lungime a podestului** proprii (goale: ale tipului), lungimile tronsoanelor și verificările. Planurile îi desenează tronsoanele și podestele, săgeata de urcare și panta în procente de-a lungul fiecărui tronson. O rampă care urcă până la etajul de deasupra cere un gol în placa acestuia, ca o scară.

![Rampa în zigzag și rampa de intrare în plan, cu panta pe fiecare tronson](shots/ramps-plan.webp)

![Rampele în 3D](shots/ramps-3d.webp)

În IFC o rampă e un IfcRamp (STRAIGHT_RUN_RAMP, TWO_STRAIGHT_RUN_RAMP, QUARTER_TURN_RAMP sau HALF_TURN_RAMP) de tipul unui IfcRampType, alcătuit din IfcRampFlight, podeste (IfcSlab LANDING) și IfcRailing.

## Balustrade

**Architecture → Railing** (<kbd>RL</kbd>) desenează o balustradă de sine stătătoare pe marginea unui balcon, a unei terase sau a unei galerii: dai clic pe punctele ei, Enter termină. Are modelele balustradelor de scară (stâlpișori și mână curentă, baluștri, sticlă, cabluri sau panou plin), înălțimea (implicit 1 m), decalajul bazei, profilul și mărimile mâinii curente și distanța între stâlpișori în proprietăți; punctele se trag de gripuri (Ctrl/⌘-clic pe mijlocul unei laturi adaugă unul). În IFC e un IfcRailing (GUARDRAIL).

Segmentele unei balustrade pot fi arce. Clic dreapta lângă un segment al unei balustrade selectate pentru **Fă arc** (sau **Fă dreaptă**), apoi trage mânerul rotund din mijlocul arcului ca să-l curbezi printr-un punct; clic dreapta pe mânerul unui colț pentru **Racordează colțul…** sau **Teșește colțul…**. **Fillet** și **Chamfer** (FILLET, CHAMFER) iau și balustrade: dă clic pe o balustradă pe cele două segmente de o parte și de alta a unui colț, sau pe două balustrade ale căror capete se întâlnesc, sau s-ar întâlni prelungite: devin o singură balustradă, prima, în jurul arcului. Mâna curentă, barele și sticla ei urmează arcul în bucăți drepte scurte, la cel mult un milimetru de el, stâlpii și balustrii sunt distanțați de-a lungul arcului ca pe un segment drept, iar lungimea ei este cea a arcului. **Draft → Convert → Railing** păstrează arcul unei racordări: liniile, arcele și poliliniile care se întâlnesc cap la cap devin o singură balustradă (debifează **O singură balustradă unde se întâlnesc cap la cap** pentru câte una). În IFC curba adevărată este axa ei. Balustradele scărilor și balcoanelor urmează scara sau balconul lor.

O balustradă se împarte, se taie, se prelungește și se copiază paralel cu uneltele pereților: **Modifică → Împarte elementul** o taie în două unde dai clic (un arc în două arce ale aceluiași cerc; prima păstrează id-ul), **Modifică → Taie/Prelungește elemente** aduce capătul de dincolo de o limită înapoi la ea sau duce capătul mai apropiat mai departe pe ultimul segment (un arc pe cercul lui), iar **Paralelă** o copiază paralel, arcele concentrice, colțurile unde se întâlnesc segmentele mutate. Lungimile părților fac cât balustrada.

**Continuă traseul.** Clic dreapta pe mânerul de la un capăt al unei balustrade, al unui traseu MEP, al unei alei, al unui drum sau al unui zid de sprijin → **Continuă traseul** (ori scrie **CONTINUE** cu elementul selectat și dă clic lângă un capăt): clicurile următoare adaugă puncte dincolo de acel capăt, cu lungimi și unghiuri scrise ca la orice punct, iar **A** le desenează pe următoarele ca arce tangente la linie (**L** înapoi la linii drepte, **U** retrage ultimul punct). **Enter** le adaugă pe toate deodată, un singur pas de anulare; **Esc** renunță la ele. Elementul își păstrează identitatea: stâlpii unei balustrade se așază pe toată linia, ramificațiile unui traseu rămân unde erau pe el (capătul lui lasă portul pe care era), stațiile unei alei continuă (continuată de la început, începe mai devreme). Pereții, grinzile și celelalte elemente dintr-un singur segment se desenează mai departe de la un capăt cu unealta lor, ca înainte.

![O balustradă cu un arc împărțită în două pe arc](shots/railing-split.webp)

![O balustradă cu un colț rotunjit](shots/railing-fillet.webp)

## Balcoane

**Architecture → Balcony** (<kbd>BY</kbd>) prinde un balcon de un perete: alegi stilul în bara liniei de comandă și dai clic în afara feței peretelui, acolo unde vine; balconul stă pe acea parte a peretelui, la cota pardoselii etajului. Un **balcon franțuzesc** (Juliet) pus lângă o ușă sau o fereastră se centrează pe ea, cu 200 mm mai lat. Unde nu e niciun perete aproape, balconul stă unde dai clic. **Balcony by outline** desenează orice formă: dai clic pe colțuri, prima latură e lipită de clădire. **Gallery edge** desenează marginea unui mezanin peste un spațiu cu înălțime dublă, din două puncte (golul la stânga, galeria la dreapta).

Laturile unui balcon desenat pot fi și ele arce: **Balcony by outline** are aceleași forme ca bara instrumentului Floor, iar colțurile și laturile balconului selectat primesc **Fillet corner…**, **Chamfer corner…** și **Make arc** din clicul dreapta; placa lui se construiește după arce, iar aria se măsoară pe ele. Balustrada urmează o latură în arc (și un front curb sau rotunjit) cu stâlpii sau balustrii la distanța dintre stâlpi de-a lungul arcului, ca pe o latură dreaptă: la colțuri, la capete și la distanța dată între ele, nu la fiecare bucată dreaptă scurtă în care e desenată curba.

**Ce laturi ale unui balcon desenat au balustradă.** Prima latură e lipită de clădire și nu are niciodată balustradă. Laturile de lângă ea care pleacă de la clădire (mai mult spre afară decât de-a lungul ei) sunt **laturile** balconului; celelalte sunt **frontul**. Așa că **Railing on** (Balustradă pe) merge ca la orice balcon: **front** lasă întoarcerile laterale deschise, **all** le pune și lor balustradă. O latură oblică, precum obrazul la 45° al unui bovindou, ține de front; unde nicio latură nu e limpede frontul (un triunghi), frontul sunt laturile cele mai depărtate de clădire. Ca să alegi singur laturile, selectează balconul într-un plan: lângă fiecare latură în afară de prima stă, puțin înăuntru, un punct mic, marcat **R** unde e balustradă și **–** unde nu e; un clic pe punct pune balustrada pe acea latură sau o scoate (câte un pas de anulare). Laturile alese de mână rămân așa până când **Railing edges as Railing on says** din proprietățile balconului le readuce; la fel face și redesenarea conturului cu alt număr de colțuri.

![Un balcon desenat după contur: Railing on front lasă întoarcerile laterale deschise; s-a dat clic pe punctul de pe latura dreaptă, așa că și ea are balustradă](shots/balcony-rail-edges.webp)

Stilurile predefinite acoperă felurile de balcoane cerute:

- **Juliet balcony**: o balustradă cu baluștri în fața unei uși-fereastră, peste o mică placă de piatră pe două console.
- **Cantilevered slab, glass**: o placă de beton în consolă din planșeu, printr-o întrerupere de punte termică, placată cu pantă, cu lăcrimar sub margine, sticlă pe trei laturi.
- **Stacked, on posts**: o placă pe stâlpi de oțel în față, care stau pe balconul de dedesubt (sau pe teren); repetată etaj peste etaj.
- **On steel brackets**, **Hung from tie rods** (tiranți de la colțurile din față până în perete), **Rounded corners**, **Curved front** cu parapet plin.
- **Loggia** (logie): retrasă în fațadă. Își taie golul prin perete (un gol cât logia de lat și cât **Recess height** de înalt), își face pereții laterali și o placă de tavan în spatele feței și își ridică propriul **Back wall** (de tipul peretelui, la fel de înalt) la adâncimea logiei, acolo unde vine ușa. Balustrada e la față.
- **Corner balcony**: de-a lungul peretelui și în jurul colțului clădirii, înapoi pe peretele lateral; pus lângă capătul unui perete, îl înconjoară.
- **Mezzanine gallery edge**: placa galeriei în spatele marginii, o fascie peste margine și o balustradă cu bare.

![Balcoane la etaj: un balcon franțuzesc la ușă, unul pe stâlpi, unul de colț, o logie, unul curb, unul rotunjit și unul suspendat; balconul etajului de deasupra, întrerupt](shots/balconies-plan.webp)

Planul desenează placa, finisajul și balustrada unui balcon cum le taie sau le vede, iar balcoanele etajului de deasupra cu linie întreruptă, deasupra secțiunii. Secțiunile și fațadele desenează placa, balustrada, stâlpii și consolele.

### Configuratorul

**Architecture → Balcony configurator** (sau rotița de lângă **Style** în proprietățile balconului) lucrează ca acela al acoperișului: stilurile în stânga (întâi ale proiectului, apoi cele predefinite), câmpurile balconului pe file în dreapta, peste planul lui sau o secțiune prin mijloc, așa cum le-ar construi ciorna:

- **Shape**: **Kind** (franțuzesc, consolă, stâlpi, console, logie, colț, mezanin), **Outline** (dreptunghi, colțuri rotunjite cu **Corner radius**, front curb cu **Front bulge** sau poligonul desenat), **Width** și **Depth**, întoarcerea pe latură a balconului de colț, placa și **Fascia height** ale galeriei.
- **Slab and finish**: **Slab thickness** și materialul plăcii, **Edge** (dreaptă, cu **drip** — lăcrimar — sub ea, cu **nosing** — finisajul trecut peste — sau **tapered**, subțiată până la **Edge thickness**), grosimea și materialul finisajului și **Fall (%)** spre față (finisajul mai gros la perete), intradosul și **Thermal break** (80 mm între placă și planșeul din interior; o spun tabelul și IFC-ul).
- **Railing**: modelele balustradelor (stâlpișori și mână curentă, baluștri, sticlă, cabluri, panou plin) sau un **parapet** cu grosimea și materialul lui, sau nimic; înălțimea, doar în față sau și pe laturi, cât e retrasă de la margine, mâna curentă și stâlpișorii, culoarea.
- **Supports**: **Carried by** nimic (consolă), **posts** (rotunzi sau pătrați, mărimea și distanța), **brackets** (adâncimea, înălțimea și distanța) sau **hangers** (înălțimea peste placă la care se prind tiranții) și materialul lor.
- **Loggia**: înălțimea golului, grosimea pereților laterali, placa peste fața peretelui, placa de tavan și peretele din spate.

![Configuratorul de balcon: stilurile, forma și planul](shots/balcony-configurator.webp)

![Susținerile, peste o secțiune prin balcon](shots/balcony-configurator-section.webp)

**Apply** schimbă balconul într-un singur pas. **Save as style…** îl păstrează ca stil al proiectului (un tip de balcon), oferit în bara uneltei și în proprietăți; **Update style** îl salvează din nou în stilul lui și toate balcoanele stilului îl iau; lângă numele unui stil îl redenumești sau îl ștergi (balcoanele lui rămân cum sunt). Un stil e un tip: articolele de deviz de pe el (Execuție → Map articles) măsoară balcoanele lui.

![Proprietățile unui balcon: stilul și toate câmpurile felului lui](shots/balcony-properties.webp)

În panoul de proprietăți un balcon arată doar câmpurile pe care felul lui le folosește (golul logiei, adâncimea consolei doar pe console). Gripurile îl trag de-a lungul peretelui, mijlocul frontului dă adâncimea (la logie, cât de adânc intră golul), mijloacele laturilor lățimea; unul desenat se trage de colțuri. Golul și peretele din spate ale logiei o urmează și pleacă odată cu ea când e ștearsă.

**Stack on storeys above** (în configurator, în proprietăți sau **Architecture → Stack on storeys above**) copiază balcoanele selectate pe toate etajele de deasupra într-un singur pas, cu Copy to storeys: copia se prinde de peretele etajului ei care stă unde stă peretele original, o logie suprapusă taie peretele acelui etaj, stâlpii stau pe balconul de dedesubt.

![Fațada de sud în 3D: balconul franțuzesc, balcoanele suprapuse pe stâlpi, cel de colț și cel suspendat în tiranți](shots/balconies-3d.webp)

![Dinspre nord: logia tăiată în perete, balconul curb cu parapetul și cel rotunjit](shots/balconies-3d-north.webp)

**Architecture → Balcony schedule** listează fiecare balcon cu etajul, stilul, felul, lățimea, adâncimea, aria, lungimea și modelul balustradei, ce îl susține și întreruperea de punte termică, cu totalurile. În IFC un balcon e un IfcElementAssembly (USERDEFINED, „Balcony”) de tipul unui IfcElementAssemblyType, alcătuit din părțile lui: placa un IfcSlab (FLOOR), finisajul și intradosul IfcCovering (FLOORING, CEILING), balustrada un IfcRailing (GUARDRAIL) sau parapetul un IfcWall (PARAPET), stâlpii IfcColumn, consolele IfcDiscreteAccessory (BRACKET), tiranții IfcMember, întreruperea de punte termică un IfcBuildingElementPart; golul logiei e un IfcOpeningElement în peretele ei. Lapin își citește înapoi propriile balcoane ca balcoane.

Limitele după care e verificată o scară (contratreaptă, treaptă, lățime, înălțime liberă, pantă) sunt regulile **Scări** ale proiectului: vezi [Reguli](rules.md), unde **Aplică la tipurile de scări** copiază un pachet schimbat în tipurile deja făcute.
