---
title: Primii pași
order: 10
summary: Ecranul de start, un proiect nou, părțile ferestrei, cum te miști într-un desen și cum alegi unitățile.
---

## Cât pornește Lapin

Un Lapin care pornește arată sigla, versiunea și o linie care spune ce face (încarcă modulele, pornește motorul, deschide spațiul de lucru) până când ecranul de start e gata; pe un calculator lent poate dura câteva secunde. Dacă motorul nu poate porni, sau pornirea durează mult mai mult ca de obicei, linia spune de ce, cu locul jurnalului motorului (`lapin-host.log` în dosarul de jurnale al aplicației), iar **Închide** scoate ecranul de pornire.

## Ecranul de start

Când pornește, Lapin arată ecranul de start. **Proiect nou** începe o clădire goală. **Deschide un proiect…** deschide un fișier `.lapin`. Proiectele deschise înainte sunt sub **Recente**, fiecare cu o poză mică a vederii 3D așa cum era când l-ai salvat (o pictogramă până când proiectul a fost salvat o dată de pe acest calculator). Crucea de lângă un proiect îl scoate din listă (de pildă un fișier care nu mai există; fișierul în sine nu e atins), iar **Șterge lista** golește lista.

Cu un proiect deschis, apasă **Înapoi la** *(numele lui)*, primul buton, sau <kbd>Esc</kbd>, ca să te întorci la el; **Proiect nou** e atunci un buton obișnuit. **Spațiu de lucru**, sub butoane, alege ce taburi ale panglicii arată fereastra (vezi [Interfața și scurtăturile](interface.md)). Limba se alege din lista de la baza ecranului, fiecare numită în limba ei; toată interfața se schimbă pe loc.

**La prima pornire**, Lapin întreabă ce stil de interfață ți se potrivește: **Începător** (puține taburi, vederea pe primul loc și sfaturi pe parcurs; prima alegere), **Ca în Revit** (taburile de arhitectură, scurtături din două litere precum WA, DR și WN, mouse-ul din Revit), **Ca în AutoCAD** (toate taburile, comenzi tastate în linia de comandă precum L, C sau TR și Enter, mouse-ul din AutoCAD) sau **Ca în SketchUp** (puține taburi, unelte dintr-o literă precum L, R, P, M și Q, mouse-ul din SketchUp). Un stil stabilește modul interfeței, taburile spațiului de lucru, setul de scurtături și dacă literele tastate pornesc o unealtă, și navigarea cu mouse-ul; fiecare rămâne de schimbat separat după aceea, iar scurtăturile și aliasurile tale se păstrează. **Sari peste** lasă totul cum este. Se întreabă o singură dată; **Fișier → Preferințe… → General → Stilul interfeței…** aduce înapoi alegerea. Spațiul de lucru **Începător** (și în lista **Spațiu de lucru**) arată Arhitectură, Interior, Studio, Adnotări și Vedere.

![Alegerea stilului interfeței](shots/interface-style.webp)

**Pornește de la** dă un proiect nou pregătit pentru lucrul lui: **Casă parter** (fundații și parter), **Casă P+1** (și un etaj), **Bloc de locuințe** (parter și patru etaje), **Hală sau structură** (un nivel înalt de 6 m, în spațiul de lucru Structură și armare), **Doar desen 2D** (un nivel, în spațiul de lucru Desen 2D) și **Pornește de la un IFC** (un proiect nou, apoi fișierul IFC de importat). Fiecare își alege și spațiul de lucru; nivelurile se pot redenumi, adăuga sau șterge apoi, ca în orice proiect.

**Nou din șablon…** pornește dintr-un șablon de proiect al tău: tipurile, materialele, unitățile, stilurile, etajele și planșele pregătite o dată, fără niciun element. Șabloanele tale apar și sub **Pornește de la**, iar cel ales în **Fișier → Preferințe…** e cel din care pornește **Proiect nou**. Vezi [Fișiere, versiuni și recuperare](files.md#sabloane-de-proiect).

![Ecranul de start](shots/start-screen.webp)

**Rolul tău și ce ești obișnuit să folosești.** Cărțile de rol (**Arhitect**, **Inginer structurist**, **Drumuri și teren**, **Inginer instalații**, **Desen 2D**, **Toate disciplinele**) aleg tab-urile panglicii. Un al doilea rând sub ele, **Obișnuit cu**, ia programul din care vii: **Revit**, **Archicad**, **AutoCAD**, **SketchUp**, **Vectorworks** sau **niciunul**. Un clic setează stilul mouse-ului, setul de scurtături (și dacă literele tastate pornesc o unealtă) cum le are acel program, iar **Comenzi…** (<kbd>Ctrl</kbd> <kbd>K</kbd>) găsește apoi întâi după cuvântul acelui program (scrii *grid* și îți oferă **Axă**, numind cuvântul Lapin). **niciunul** pune înapoi setările Lapin. Fiecare rămâne schimbabil apoi în **Fișier → Preferințe**; fereastra rămâne în Comfortable. Pentru Arhitect, Inginer structurist, Inginer instalații și Drumuri și teren, cartea pornește și panglica în **Esențiale** ([Vizualizare → Interfață](interface.md#densitatea-panglicii)).

Un proiect nou are deja trei niveluri: **Foundations** (−1,50), **Ground floor** (±0,00) și **First floor** (+3,00). Le poți redenumi. Proiectul se deschide pe planul parterului, gata pentru primul perete.

![Rândul Obișnuit cu sub cărțile de rol](shots/used-to.webp)

**Primii pași.** Într-un proiect nou, gol, planul arată sus o bandă: **Desenează un perete**, **Plasează o ușă**, **Adaugă cote**, **Fă o secțiune**, **Pune vederile pe o planșă**. Fiecare buton armează acea unealtă (literele ei sunt în sfatul de pe buton). Banda apare o singură dată: dispare definitiv la primul perete desenat sau cu **×** (**Ascunde aceste sugestii**) și nu mai revine în alte proiecte.

![Primii pași peste un plan gol](shots/first-steps.webp)

## Fereastra

![Părțile ferestrei Lapin](shots/workspace.webp)

1. **Taburile panglicii.** Desen, Arhitectură, Interior, Structură, Teren, Studio, Adnotări, Gestionare, Execuție și Vedere își grupează fiecare uneltele. **Fișier** deschide, salvează, importă și exportă. Lângă numele Lapin sunt, ca pictograme, **Deschide**, **Salvează**, **Anulează**, **Refă** și **Publică…** (**Anulează** și **Refă** cu <kbd>Ctrl</kbd> <kbd>Z</kbd>, <kbd>Ctrl</kbd> <kbd>Y</kbd>).
2. **Panglica.** Are uneltele tabului curent. Ține mouse-ul peste o unealtă ca să vezi numele și literele ei de la tastatură; ține apăsat <kbd>Alt</kbd> ca să vezi dintr-o dată literele tuturor uneltelor mari. Când o bandă e mai lată decât fereastra, uneltele mici arată doar pictogramele; lărgește fereastra și numele revin.
3. **Navigatorul proiectului.** Listează nivelurile, planurile, secțiunile, fațadele, vederile 3D, planșele și extrasele. Dublu clic pe una o deschide într-un tab. Un proiect se deschide pe planul parterului, cu vederea 3D într-un tab alături.
4. **Vederea.** Aici desenezi: un plan, o secțiune, o vedere 3D sau o planșă. Poți deschide mai multe vederi alăturate cu cele două butoane din dreapta sus a vederii.
5. **Bara rapidă.** Are uneltele cele mai folosite pe tastele <kbd>1</kbd>–<kbd>9</kbd>.
6. **Linia de comandă.** Scrie aici literele unei unelte și apasă <kbd>Enter</kbd>. Cât lucrează o unealtă, linia îți spune ce îi trebuie mai departe. Vezi [Desen și linia de comandă](drafting.md).
7. **Panoul de proprietăți.** Arată ce e selectat. Când nu e nimic selectat, arată vederea din față.
8. **Ask Me.** Asistentul de ajutor al Lapin. Vezi [Ajutor și feedback](help.md).

Vrei mai mult loc pentru desen? **Vedere → Interfață…** alege o fereastră mai compactă, iar panourile laterale se pliază. Vezi [Interfața și scurtăturile](interface.md).

## Cum te miști

- **Zoom.** Rotița mouse-ului sau ciupit pe trackpad. Lapin face zoom unde e cursorul.
- **Deplasare.** Trage cu butonul din mijloc sau din dreapta, sau cu două degete pe trackpad.
- **Rotire în 3D.** Trage cu butonul stâng. Cu elemente selectate, vederea se rotește în jurul lor; altfel, în jurul punctului modelului de sub cursor. Ca să muți un element selectat trăgându-l, apasă și ține apăsat o clipă pe el, apoi trage; o tragere simplă rotește mereu vederea.
- **Arată modelul.** Butonul **Încadrează** sau dublu clic cu butonul din mijloc: vederea încadrează corpul principal al modelului, ca clădirea să o umple chiar dacă ceva stă departe (un punct topografic la kilometri distanță, un text lăsat de un desen importat în originea lui, o linie rătăcită). Ce rămâne afară e numărat într-un mesaj. <kbd>ZE</kbd> încadrează tot, inclusiv acele obiecte îndepărtate. Un plan se deschide încadrat la fel, la fel și vederea 3D. **ZOOM** (<kbd>Z</kbd>) în linia de comandă ia o fereastră cu două colțuri, iar într-un plan, o secțiune, o fațadă sau o vedere de desen are aceleași opțiuni ca în CAD: <kbd>All</kbd> (sau <kbd>E</kbd>) încadrează tot, <kbd>S</kbd> selecția, <kbd>P</kbd> vederea dinainte, <kbd>A</kbd> mărimea de pe hârtie, <kbd>SC</kbd> **Scale** cu un factor (<kbd>2</kbd> e dublul întregului desen, <kbd>0.5X</kbd> jumătate din vederea de acum), <kbd>L</kbd> și <kbd>R</kbd> **Left** și **Right** (colțul din stânga jos sau din dreapta jos al vederii noi, apoi înălțimea ei, un punct sau o valoare, iar Enter păstrează înălțimea de acum), <kbd>D</kbd> **Dynamic** (centrul unei casete arătate la mărimea vederii, apoi mărimea ei dintr-un punct, Enter o păstrează) și <kbd>EN</kbd> **Entity** (dai clic pe o formă desenată sau pe un element: vederea îl încadrează). Left, Right și Dynamic nu merg într-un plan rotit sau pe o planșă, unde comanda spune asta.

## Unitățile

Lapin lucrează în milimetri dacă nu alegi altceva. Ca să schimbi unitățile, deschide **Gestionare → Standarde de desen → Proiect → Unități**, sau apasă pe **Unități** în bara de stare de jos. Poți alege milimetri, centimetri, metri, picioare și țoli, sau țoli. **Rotunjirea ariilor**, pe același tab, rotunjește ariile încăperilor la 0,1, 0,5 sau 1 m² ([Încăperi](rooms.md#rotunjirea-ariilor)).

![Standarde de desen, tabul Proiect: unitățile proiectului](shots/standards-project.webp)

Toate lungimile urmează setarea: panourile, valorile pe care le scrii când desenezi, linia de comandă și cotele. Modelul în sine e ținut în metri, așa că schimbarea unităților nu-ți schimbă niciodată clădirea. Nivelurile și axele o urmează și ele.

În milimetri, centimetri și metri, lungimile sunt ținute și arătate la o zecime de milimetru: o placă de 12,5 mm rămâne 12.5 mm (1.25 cm), iar valorile întregi se scriu fără zecimale. Picioarele și țolii merg la cea mai apropiată 1/16". Cotele de pe desene se rotunjesc cum spune stilul lor de cotare.

**Cum scrii picioare și țoli.** În picioare și țoli sau în țoli scrii o lungime cum se scrie, cu fracțiile ei: `5'-6 1/2"`, `5' 6-1/2"`, `5'6.5"`, `6 1/2"`, `1/2"` sau `9/16"`, în panouri, în caseta de lângă cursor când desenezi, în linia de comandă și în uneltele 3D. Un număr fără semn e în unitatea proiectului: picioare în picioare și țoli (`5 3/8` înseamnă 5 3/8 picioare), țoli în țoli. Între numărul întreg și fracția lui merge un spațiu sau o liniuță; în linia de comandă, unde Space rulează ce e scris, folosește liniuța (`5-3/8`). O lungime își poate numi și acum unitatea (`5 3/8in`, `240cm`), iar sumele ca `10 1/2+1/2` se adună.

### Scări, arii și volume în picioare

În picioare și țoli sau în țoli, restul proiectului urmează și el:

- **Scările** se scriu cum le scriu arhitecții și inginerii în picioare: **1/4" = 1'-0"** (adică 1:48), **1/8" = 1'-0"**, **3/16" = 1'-0"** și celelalte de la 1/16" la 3", și **1" = 10'-0"** până la **1" = 100'-0"**. Alegerea scării din vedere le oferă pe acestea, la fel vederile noi, detaliile, cartușele (`{scale}`), titlurile vederilor pe planșe și scările grafice, care măsoară în picioare. O scară e ținută ca număr (1/4" = 1'-0" este 1:48), așa că planșa și PDF-ul tipăresc exact scara aleasă. O scară din afara lor se scrie 1:n, iar una o poți scrie oricând în oricare notație: `1/4"`, `1/4" = 1'-0"`, `1" = 20'` sau `1:50`. **Scările standard** proprii le pot amesteca.
- **Ariile** se arată în picioare pătrate (ft²) și **volumele** în picioare cubice (ft³): etichetele încăperilor, tabelul încăperilor, antemăsurătoarea, Cantitățile din panoul de proprietăți, unealta de măsurare și ariile formelor desenate. **Rotunjirea ariilor** rotunjește atunci la 0,1, 0,5 sau 1 ft².
- **Unitatea ariilor** și **Unitatea volumelor**, pe același tab **Unități**, schimbă asta când biroul lucrează altfel: metri pătrați într-un proiect în picioare, sau **yarzi cubi (yd³)** pentru beton. Lăsate pe **ca unitatea lungimilor**, urmează unitățile de mai sus.

Modelul, cantitățile și fișierul IFC păstrează metri, metri pătrați și metri cubi (IFC cere SI), așa că nimic nu e convertit de două ori. Un proiect metric arată exact ce arăta înainte. Tabelele cu câmpuri pot arăta și o coloană în ft, in, ft², yd², ac, ft³, yd³, gal sau lb.

![Standarde de desen, tabul Proiect, în picioare și țoli: unitățile ariilor și volumelor, scările arhitecturale](shots/standards-imperial.webp)

## Salvarea

**Fișier → Salvează** (<kbd>Ctrl</kbd> <kbd>S</kbd>) scrie un fișier `.lapin`. Vezi [Fișiere, versiuni și recuperare](files.md).
