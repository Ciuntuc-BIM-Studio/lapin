---
title: Desene de execuție
order: 105
summary: Faci planșa proprie a unui element într-o singură fereastră: vederile lui desenate după axele lui, cu cotele de gabarit și datele lui, mereu vii.
---

## Ce este un desen de execuție

Un desen de execuție e desenul **unui singur element**: un profil de oțel, o piesă Studio, o placă. Are propria planșă cu cartuș, vederile pe care le-ai bifat, desenate după **axele proprii** ale elementului (X de-a lungul piesei, Y peste ea, Z în sus) și nu după cele ale proiectului, cotele de gabarit ale elementului și un tabel cu datele lui (nume, material, profil, greutate și altele) deasupra cartușului.

Toate vederile se iau în **același sistem de axe**, așa că vederea din față, cea de sus, cea laterală și izometria se potrivesc mereu, oricum ar fi rotit elementul în clădire. Axele unei piese de mobilier sunt cele cu care a fost așezată: X de-a lungul ei, **fața** ei e fața pe care o vede vederea din față, Z în sus. Un element fără axe proprii (unul importat) stă drept, în afară de cazul în care chiar e înclinat, ca un căprior. Ca să-l desenezi cum îl vede planul, alege **Axe → UCS-ul proiectului**.

Desenul e mereu **viu**. Vederile sunt vederi ale modelului ca oricare altele, deci când schimbi elementul se schimbă și planșa; nimic nu e o copie.

## Fă un desen

Selectează **un singur** element, apoi dă clic dreapta pe el și alege **Fă desenul…**, sau apasă **Desen de execuție** în fila **Adnotări**. Dacă nu e selectat nimic, sau sunt mai multe elemente, Lapin îți cere să alegi unul singur.

Dă clic dreapta pe un element și alege **Vederile elementului…** pentru o vedere doar a lui: vederile pe care le are sunt listate întâi după nume (una aleasă se deschide), apoi cele pe care le poate avea (fața, spatele, sus, jos, stânga sau dreapta, o secțiune transversală, longitudinală sau orizontală, o secțiune transversală la o poziție, izometria lui, și cele ale unui modul: fațada unui cadru sau planul ancorelor unei hale, învelitoarea desfășurată a unui acoperiș); una aleasă se face, un singur pas de anulare, și se deschide, izometria în 3D.

![Vederile elementului…: vederile pe care le are un element, apoi cele pe care le poate avea](shots/element-views-ask.webp)

![Fereastra Fă desenul: piesa cu o bifă pe fiecare față, secțiunile, alegerile și planșa vie](shots/shop-drawing-dialog.webp)

În stânga e elementul însuși, desenat de motor în izometrie, cu axele lui: **X** roșu, **Y** verde, **Z** albastru. Fiecare dintre cele șase fețe are o bifă: **Față**, **Spate**, **Sus**, **Jos**, **Stânga** și **Dreapta**. Bifează o față ca să pui pe planșă vederea ei. Bifa **Izometric** adaugă vederea izometrică.

Dedesubt, **Secțiunile** sunt tăieturi paralele cu fețele. Fiecare axă are un buton **Adaugă**, iar fiecare secțiune adăugată are un glisor pe axa ei, de la un capăt la celălalt al piesei, cu poziția în milimetri față de originea piesei. Adaugă câte ai nevoie; crucea de la capătul rândului scoate una.

În dreapta alegi cum se face planșa:

- **Regulă**: setul de vederi, cote și secțiuni de la care pornește felul elementului. Prima e regula felului lui; altă regulă umple din nou bifele.
- **Scara**: **Automat**, sau de la 1:1 la 1:100.
- **Format**: **Automat**, sau de la A4 la A0. Cu **Automat**, Lapin ia cel mai mic format pe care încap vederile.
- **Proiecția**: **ISO E (prima proiecție)** e felul european: vederea de sus se desenează **sub** vederea din față, cea din stânga la dreapta ei. **A treia proiecție** pune fiecare vedere pe partea dinspre care se vede. Proiecția proiectului e alegerea de pornire.
- **Dimensiuni**: **Total** dă lungimea, lățimea și înălțimea piesei pe vederi; **Niciunul** le lasă deoparte.
- **Axe**: **Axele proprii ale elementului** (felul obișnuit pentru o piesă) sau **UCS-ul proiectului**: X după axa X a UCS-ului în plan, Z în sus, gabaritul elementului măsurat în aceste axe. Fără UCS, acestea sunt chiar axele planului.
- **Preferă**: când nu se pot păstra amândouă, dacă primează formatul sau scara pe care le-ai ales.

**Previzualizarea** de sub alegeri e planșa adevărată, compusă de motor la fiecare schimbare. Dedesubt citești formatul și scara alese. Dacă vederile nu încap, un avertisment o spune: alege un format mai mare sau o scară mai mică.

Alegerile pornesc de la regulă, așa că de cele mai multe ori poți apăsa **Creează** de la început.

## Planșa

**Creează** face desenul într-un singur pas și deschide planșa.

![Planșa piesei: trei vederi, cotele de gabarit și tabelul de date deasupra cartușului](shots/shop-drawing-sheet.webp)

Vederile sunt vederi obișnuite pe o planșă obișnuită: mută-le, schimbă-le scara, completează cartușul. Vederile **arată doar elementul lor**: restul modelului nu se desenează în spatele lui.

### Întoarce o vedere

O vedere a piesei (nu cea izometrică) se poate întoarce pe hârtie, de exemplu ca o bară lungă să stea în picioare. Deschide vederea și apasă săgeata de rotire din bara ei, sau clic dreapta pe vedere pe planșă, și alege **Întoarce vederea 90° în sens antiorar**, **Întoarce vederea 90° în sens orar**, **Întoarce vederea 180°** sau **Întoarce vederea cu un unghi…**; **Vedere neîntoarsă** o pune înapoi. Cu vederea deschisă, comanda **PLAN** cere și ea unghiul. Vederea se întoarce pe ecran, pe planșă, în PDF și în DXF, cu cotele ei, iar planșa se așază din nou în jurul ei. Întoarcerea rămâne când actualizezi desenul.

### Marcatorii secțiunilor

Secțiunile pe care le face un desen sunt marcate doar în vederile desenului, niciodată pe planurile proiectului. Ca să arăți una și în altă parte, selecteaz-o și pune **Marcator arătat în** pe **all** în proprietățile ei.

## Bare metalice: găuri, degajări și capete tăiate

O bară metalică (o bară, sau o grindă ori un stâlp din profil metalic) se desenează după regula **Steel member**: vederile din față și de sus, o izometrie, și **elementele** ei cotate. O placă metalică se desenează după regula **Steel plate**: fața și muchia ei.

- **Găurile** văzute din față se cotează pe șiruri: un lanț de la capătul barei, prin prima și ultima gaură a fiecărui șir, până la celălalt capăt, un șir cu pas egal scris **4×80 = 320**; deasupra lui **cotele de la origine** ale fiecărei găuri, măsurate de la începutul barei; în stânga, unde sunt rândurile de găuri pe înălțime; lângă fiecare șir, numărul și diametrul găurilor (**5× Ø22**).
- O **degajare** (un capăt crestat) primește lungimea și adâncimea ei, iar **Secțiuni prin degajări** adaugă o secțiune prin mijlocul fiecăreia.
- Un capăt **tăiat oblic** își arată unghiul în vederea care îl vede: din față unghiul în plan vertical, de sus unghiul în plan.

Alege **Dimensiuni → Elementele (găuri, degajări)** pentru orice element; simplul **Total** dă doar lungimea și înălțimea. Găurile unei plăci și ale unei piese Studio se găsesc din corpul lor.

Ca să dai găuri, selectează o bară metalică și, la **Găuri** în fila **Date / Info** a Proprietăților, apasă **Găuri…**: spune unde este prima (**De la început**), câte sunt (**Găuri**), **Distanța dintre găuri**, **Diametrul**, prin ce față trec (**Prin**: inima sau o talpă) și cât sunt **Față de mijloc**. **Executate** numără găurile barei, iar **Elimină găurile** le scoate pe toate. Fiecare șir de găuri este un singur pas de anulare. Găurile unui fișier SDNF vin odată cu barele, iar Python sau asistentul le pot da și ele.

![Găuri…: unde e prima gaură, câte sunt, distanța dintre ele, diametrul și fața](shots/steel-holes-ask.webp)

![Găurile barei în Proprietăți: câte sunt date, Găuri… și Elimină găurile](shots/steel-holes-properties.webp)

Cotele se calculează la fiecare desenare a vederii, deci urmează bara: dă o gaură în alt loc, lungește bara, și planșa arată asta. Trage un șir de cote din locul lui pe vedere (se luminează sub cursor) și rămâne unde l-ai pus când bara se schimbă; clic dreapta pe un șir mutat și alege **Cota înapoi la locul ei** ca să-l readuci. Fiecare mutare este un singur pas de anulare.

![Lanțul de cote al găurilor tras în jos pe vederea din față; își păstrează locul când bara se schimbă](shots/shop-drawing-dim-moved.webp)

## Mărci: piese identice

Piesele identice au aceeași **marcă** (P12, C3, PL4…), iar desenul spune câte sunt. Două piese sunt identice când au aceeași formă în axele lor, la jumătate de milimetru, același material și aceeași finisare, oricum ar sta în clădire: o copie rotită sau mutată, ori o bară desenată de la celălalt capăt, este aceeași piesă. O piesă **în oglindă** nu este: primește marca ei.

**Adnotări → Numerotează piesele** numerotează piesele metalice ale proiectului și fiecare piesă care are un desen de execuție; **Fă desenul…** își numerotează singur piesa. Numărul planșei este marca, numele ei felul piesei și marca, iar tabelul piesei arată marca și **cantitatea**. Etichetele, extrasele și filtrele le citesc drept câmpurile `{mark}` și `{qty}`.

Mărcile nu se mai mută odată date, ca id-urile pieselor:

- un fel nou de piesă ia următorul număr al prefixului său (piesele cele mai mari întâi);
- o piesă pe care o modifici își păstrează marca dacă era singura cu ea; dacă marca mai are piese, cea modificată primește o marcă nouă, iar celelalte o păstrează pe a lor;
- odată ce planșa unei piese a fost emisă, marca ei este **înghețată**: o piesă modificată primește o marcă nouă;
- o marcă ale cărei piese au fost toate șterse rămâne liberă până renumerotezi: **Adnotări → Renumerotează piesele** numerotează din nou mărcile de la 1, le păstrează pe cele înghețate și le scoate pe cele fără nicio piesă (întreabă întâi; doar gazda unei sesiuni partajate o poate face).

Un proiect metalic numerotat prima dată păstrează mărcile pe care le arăta extrasul barelor metalice (C1, R1, P1…), în afară de cazul în care o marcă de acolo cuprindea piese în oglindă: a doua primește un număr nou.

Care latură a piesei este fața se deduce din piesă; ca s-o întorci pentru toate piesele mărcii ei, selectează piesa și, la **Marcă** în Proprietăți, alege **Rotește piesa** (câte un sfert de tură în jurul înălțimii) sau bifează **Întoarsă invers**. Se ține la marcă, niciodată pe piesă, deci o piesă dintr-un fișier IFC nu este scrisă niciodată.

## Fă-l din nou

Deschide **Fă desenul…** pe același element și butonul se numește **Actualizează**. Actualizarea păstrează planșa și vederile ei, și modificările tale pe ele (o vedere redenumită, o linie sau o notă desenată pe o vedere, elemente ascunse în ea); vederile se așază din nou pe planșă. Un singur **Anulează** (Undo) scoate tot desenul: planșa, vederile și desenul însuși.

> Desenele de ansamblu cu lista pieselor și toate piesele proiectului deodată vin într-o versiune ulterioară.
