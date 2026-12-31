---
title: Materiale, texturi și hașuri
order: 90
summary: Setezi culoarea, hașurile și rosturile fiecărui material, pui pe el o imagine proprie și îți aduci propriile hașuri .pat.
---

**Gestionare → Materiale** listează materialele proiectului. Alege unul ca să-l modifici. Trage de colțul din dreapta jos al ferestrei ca s-o mărești: lista materialelor crește odată cu ea, iar câmpurile din dreapta se rearanjează. **Standarde de materiale…**, sus, deschide standardele; **Înapoi la Materiale** de acolo te aduce înapoi pe același material.

![Fereastra Materiale](shots/materials-dialog.webp)

Ca să reglezi un material privind planul, apasă **Fixează ca panou** lângă crucea ferestrei: Materialele devin un tab al panoului Proprietăți, cu fiecare schimbare aplicată pe loc (**Deschide ca dialog** le readuce).

## Aspect 3D: cum se randează un material

Fila **Aspect 3D** setează cum arată materialul în 3D și în programele de randare în care exporți. Fila **Grafică 2D** setează hașurile, umplerile, liniile și penițele; vezi [Grafica materialelor](material-graphics.md).

![Aspectul unui material, cu previzualizarea lui](shots/material-appearance.webp)

- **Culoare** și **Textură**: o textură desenată (cărămidă, scânduri de lemn, plăci…) sau imaginea ta. Săgeata de lângă culoare deschide mostrele: culori recente, paleta proiectului și ale tale, cu **Adaugă culorile materialelor folosite** (vezi [Mostre de culoare](interface.md#mostre-de-culoare)). **W** și **H** spun cât de mare stă o placă pe model, în metri; **Rotirea** o întoarce; **Proiecția texturii** spune cum se așază (vezi [Proiecția și alinierea texturii](#proiectia-si-alinierea-texturii)).
- **Rugozitate**: 0 e o oglindă, 1 e cretă. **Metalicitate**: 1 pentru metal neacoperit (aluminiu eloxat, oțel, crom), 0 pentru tot ce e vopsit sau vopsit în câmp electrostatic, lemn și piatră.
- **Transparență**: cât se vede prin el. La 100 % fețele nu se mai văd în 3D, nici muchiile lor (un strat de aer între două rânduri de cărămidă). **Sticlă (transmisie)** și **IOR** (1,52 pentru sticlă) fac sticla să refracte într-un program de randare.
- **Strălucește** emite lumină, ca difuzorul unei lămpi.

Sfera arată rezultatul imediat. Ce nu setezi vine din nume: un material numit *sticlă* e transparent, *oțel* e metalic, *parchet* și *laminat* sunt scânduri de lemn. **Aspectul din nume** scoate din nou valorile tale.

## Proiecția și alinierea texturii

O textură se așază pe fețe printr-o **proiecție**, aceeași în vederea 3D și în fiecare export 3D (GLB, glTF, USDZ, DAE, FBX, OBJ), așa că o randare arată ce arată vederea 3D.

- **Proiecție cutie** (ce aveau toate materialele, și rămâne implicită): fiecare față ia textura din latura cea mai apropiată: o pardoseală de sus, un perete din față sau din lateral.
- **Plană**: un singur plan pentru tot elementul. Pe un perete merge de-a lungul axei peretelui și în sus, oricum ar fi orientat peretele, așa că un perete la 45° își arată scândurile drepte; capetele și creasta lui se întind.
- **Cilindrică**: în jurul unei axe verticale, pentru stâlpi rotunzi și pereți curbi (în jurul centrului peretelui). Textura își păstrează mărimea în metri pe ambele fețe ale unui perete curb; fața de sus și cea de jos se așază plan.
- **Sferică**: în jurul mijlocului elementului, pentru cupole și sfere.

Proiecția unui material se pune în Gestionare → **Materiale** → **Aspect 3D** → **Proiecția texturii**. Un perete își poate așeza fiecare strat în felul lui: selectează peretele și, la **Straturi**, apasă pensula de lângă un strat. Acolo pui **Proiecția texturii** stratului (gol: a materialului), **Originea texturii**, **de-a lungul (u)** peretelui de la început și **în sus (v)** de la baza stratului, cum se pune originea hașurii în grafica 2D, și **Rotirea texturii**, adunată la cea a materialului. Plăcile sau placajul încep atunci întregi în acel punct, pe toți pereții selectați deodată (un pas de anulare). Săgeata de lângă rotire readuce valorile materialului.

![Textura unui strat de perete: proiecția, originea și rotirea](shots/layer-texture.webp)

## Din bibliotecă

**Din bibliotecă…** oferă materiale gata făcute: metale (aluminiu RAL 7016 antracit, eloxat, oțel, cupru…), sticlă (clară, albastră, verde, gri, mată, reflectorizantă), lemn în scânduri, beton, cărămidă, tencuială și vopsea, plăci și piatră, plastic și textile. Un clic adaugă unul în proiect; îl schimbi ca pe oricare altul.

![Biblioteca de materiale](shots/material-library.webp)

## Date: descriere, parametri, cum se măsoară

Tabul **Date** ține ce spune materialul despre el. Îl scrii o dată; îl citește fiecare tip în care e materialul: eticheta de stratificație, antemăsurătoarea, devizul, exportul IFC.

![Datele unui material: descrierea, parametrii, cum se măsoară și grosimile din catalog](shots/material-data.webp)

- **Descriere**: textul de specificație, pe mai multe rânduri (*Plăci de vată minerală, λ = 0,035 W/mK, prinse cu dibluri*). O etichetă de stratificație îl scrie în locul numelui.
- **Parametri**: un nume, un fel și o valoare, ca la elemente. **Adaugă unul obișnuit…** oferă **Conductivitate termică λ**, **Rezistență la vapori μ**, **Densitate** și **Capacitate termică masică c**, care merg în IFC cu numele lor standard (*Pset_MaterialThermal.ThermalConductivity*, *Pset_MaterialHygroscopic.UpperVaporResistanceFactor*, *Pset_MaterialCommon.MassDensity*, *Pset_MaterialThermal.SpecificHeatCapacity*, în unități SI), și **Reacția la foc** și **Rezistență la compresiune**, care rămân ale tale. Parametrii tăi merg în IFC ca *Lapin_Material*.
- **Măsurat după** spune cum îl numără **Execuție → Antemăsurătoare** (pe material) și devizul: **arie** (m², un rând pe grosime: plăci, termoizolații, membrane), **volum** (m³: beton, balast, șapă), **masă** (kg, din densitate) sau **bucăți** (plăci de mărimea pe care o dai). Lăsat gol, se măsoară cum se măsoară elementele lui.
- **Grosimi din catalog (mm)**: grosimile în care îl face producătorul, de exemplu *50, 80, 100, 150, 200, 240*. Tabelele de straturi din **Tipuri de pereți** și **Tipuri de plăci** le oferă lângă grosime (poți scrie și alta), iar un strat de altă grosime e marcat cu un semn de avertizare.

**Conductivitatea termică λ** este ce folosește Lapin pentru rezistența termică și valoarea U a pereților, planșeelor și acoperișurilor; un material fără ea e luat după nume, marcat orientativ, sau lasă valoarea U incompletă (vezi [Rezistența termică și valoarea U](walls.md#rezistența-termică-și-valoarea-u)).

Exportul IFC scrie descrierea ca Description a materialului și parametrii ca seturile lui de proprietăți; importul le citește înapoi, și din fișierul altui program.

## Datele mai multor materiale deodată: Importă date… și Exportă date…

Când datele sunt în foaia unui furnizor sau în tabelul biroului tău, nu trebuie să le scrii material cu material. **Exportă date…**, în coloana de sub lista materialelor, salvează fiecare material ca un rând al unui registru Excel (**CSV**, alături, salvează același tabel ca CSV): **Material**, **Categorie**, **Descriere**, câte o coloană pentru fiecare parametru pe care îl au materialele și **Id** la sfârșit. Completează-l, adaugă coloane, apoi **Importă date…** îl citește înapoi.

![Datele materialelor dintr-un tabel: rândurile potrivite, unde merge fiecare coloană, previzualizarea rând cu rând](shots/material-import-data.webp)

- **Rândurile** își găsesc materialul după **Id** când fișierul are această coloană, altfel după **nume**, fără a ține cont de majuscule și spații (*eps 100  f* e *EPS 100 F*). Un fișier cu coloana Id și un nume schimbat redenumește materialul.
- **Rândurile fără un astfel de material** sunt sărite implicit; alege **Creează** ca să fie făcute materiale noi.
- **Coloanele** sunt parametri, după antetul lor. *Pset_MaterialThermal.ThermalConductivity* merge în acel set de proprietăți standard (doar cu numele proprietăților lui, în unități SI); orice alt *Set.Nume* într-un set al tău; un antet simplu e un parametru al materialului. Cei obișnuiți sunt găsiți după nume și simboluri, cum îi pune **Adaugă unul obișnuit…**: *λ*, *Conductivitate termică*, *Densitate*, *ρ*, *μ*, *E*, *Modul de elasticitate*, *fck*, *fy*, *Reacția la foc*.
- **Unitățile** dintre paranteze după antet sunt convertite în unitatea în care e ținută valoarea: *E (GPa)* merge în **Young's modulus** în MPa, *λ (mW/(m·K))* în W/(m·K), *Densitate (t/m³)* în kg/m³, *Pset_MaterialMechanical.YoungModulus (MPa)* în pascali. O unitate scrisă în celulă (*31 GPa*) are întâietate față de cea din antet.
- O **celulă goală** lasă valoarea cum era; ceilalți parametri ai materialului rămân.

Previzualizarea numără rândurile **potrivite**, **noi** și **sărite**, spune **unde merge fiecare coloană** și arată orice valoare care nu e număr sau orice antet care nu e o proprietate a unui set standard, cu rândul ei. **Importă** schimbă totul într-un singur pas de anulare. Același tabel este **Gestionare → Documente → Importă datele materialelor…** ([Importă tabele](tables.md)).

## Un singur material pentru toate tocurile și toată sticla

Ușile și ferestrele noi sunt făcute din materiale comune, parte cu parte: **Window frame**, **Door frame**, **Glass**, **Door leaf**, **Window board** și **Hardware**. Schimbi **Window frame** o dată și se schimbă tocul tuturor ferestrelor.

Ca să folosești alte materiale, deschide **Arhitectură → Uși și ferestre**, alege **Materialul tocului**, **Materialul sticlei** și celelalte pentru un tip și apasă **Folosește pentru toate ferestrele** (sau **Folosește pentru toate ușile**). Toate tipurile de acel fel le primesc, într-un singur pas de anulare. Pereții cortină au și ei un material de cadru și unul de sticlă.

![Materialele părților în configuratorul de uși și ferestre](shots/joinery-materials.webp)

## Duplică, înlocuiește, selectează

- **Duplică** copiază un material sub un nume nou.
- **Înlocuiește cu** un material, apoi **Înlocuiește**: fiecare strat, tip, ușă, fereastră și element care îl folosea pe primul îl folosește acum pe al doilea, într-un singur pas de anulare. **Înlocuiește și șterge** îl scoate și pe primul. Altfel, un material folosit nu se poate șterge.
- **Selectează elementele** selectează toate elementele care au o parte din acel material.
- **Caută materiale** și lista categoriilor filtrează lista.

## Materiale pentru randare

Twinmotion, Lumion, Enscape, Blender și alte programe de randare înlocuiesc materialele după nume. Lapin scrie fiecare material **o singură dată, sub numele lui**, cu culoarea, textura, rugozitatea, metalicitatea și sticla lui, și împarte plasa fiecărui element pe materiale.

1. Numește materialele cum le vrei în programul de randare, de exemplu *Aluminium RAL 7016 anthracite* pentru toate tocurile și *Glass blue tinted* pentru toată sticla.
2. **Fișier → Exportă → Export 3D (glTF, USD, DAE)…** și alege **GLB** (recomandat: un fișier cu texturile, numele exacte și sticla), **USDZ** sau **OBJ + MTL** (un .zip cu texturile; spațiile din nume devin liniuțe jos).
3. Importă fișierul în programul de randare. Toate tocurile au acolo un singur material; îl înlocuiești o dată cu metalul programului și se schimbă toate.

![O casă cu tocuri gri închis și sticlă albastră](shots/materials-render-3d.webp)

Și exportul IFC numește stilul de suprafață al fiecărui material după el, cu transparența și felul în care reflectă. Ușile și ferestrele duc și materialul fiecărei părți: un set de constituenți de material numiți **Frame** (tocul), **Sash** (cerceveaua), **Glazing** (sticla), **Panel** (foaia), **Board** (glaful) și **Hardware** (feroneria), pe fiecare ușă și fereastră și pe tipul ei, așa că un vizualizator sau un program de randare care citește IFC-ul găsește metalul tocului și sticla pe părți. Când imporți un astfel de fișier (din Lapin sau din alt program care scrie **Lining**, **Framing** și **Glazing** din IFC4), tipurile de uși și ferestre primesc din nou acele materiale.

Un fișier IFC din alt program își aduce sticla transparentă: transparența stilului de suprafață al unui material, sau a stilului de pe un corp, devine **Transparența** materialului (stilul unui corp dă părții lui un material numit după stil). Fișierul importat nu se schimbă niciodată.

## Ce setează un material

Culoarea, grosimea, tipul de linie, opacitatea și halftone-ul hașurii, fundalul și al doilea model, conturul tăieturii, modelele în mărime reală, pașii după scară și standardele de materiale sunt în [Grafica materialelor](material-graphics.md). Stratul unui tip de perete poate desena cu linii proprii peste ale materialului, după scară: **Penițe după scară** în [Tipuri de pereți](walls.md#tipurile-de-pereti). Lista de mai jos spune pe scurt ce setează un material.

- **Culoare (3D)** și fețele desenate pe el în 3D. Lapin le ghicește din nume, de exemplu rândurile unei cărămizi sau rosturile unei plăci de faianță. **Capete** și **Sus și jos** pot arăta altfel decât fețele.
- **Hașura** pentru fiecare loc în care se desenează: secționat într-o secțiune, secționat într-un plan, și văzut într-o fațadă. Fiecare are scara, unghiul, alinierea, umplutura și penița ei. O hașură **SOLID** umple în culoarea umpluturii ei (**Umplutură → culoare…**, de exemplu galben pentru izolație), în planuri, secțiuni, planșe și tăietura din 3D; fără umplutură e neagră. Până nu i-o dai, o tăietură ia modelul pe care îl sugerează numele ei, ca materialele implicite din Revit: cărămidă, zidărie și piatră linii la 45° (MASONRY), blocuri de beton și beton celular o hașură încrucișată în diagonală (BLOCK), beton, turnat pe loc sau armat, punctat (CONCRETE), izolație rigidă (EPS, XPS, PIR) o grilă fină pătrată (RIGID), vată minerală BATT, gips și tencuială un punctat (GYPSUM), nisip unul des (SAND), lemn WOOD, placaj, OSB și CLT WOODCROSS, oțel STEEL, pământ EARTH, pietriș GRAVEL, plăcile și țiglele TILES; sticlă, aer, vopsea, membrane și orice alt nume nimic. Rândurile cărămizii sunt ale unei fațade. Un proiect făcut înainte păstrează hașurile pe care le avea. O fațadă sau o secțiune hașurează fețele pe care le vede cu hașura de fațadă, unde nimic mai apropiat nu le ascunde (Vederi, Hașurile suprafețelor); până nu i-o dai, numele îi propune una (cărămidă BRICK, piatră STONE, lemn BOARDS, placare metalică VERTICAL), niciodată BATT-ul izolației.
- **Categoria**, de exemplu finisaj, izolație sau structură. Stilurile de vedere o folosesc ca să lase finisajele afară dintr-o vedere de structură.
- **Se desenează ca**: cum îl desenează standardul de materiale al proiectului, oricare ar fi limba numelui său. Implicit (*după nume*) standardul citește numele, în engleză sau în română, iar de la versiunea 1.2 a standardului Lapin și în italiană. Un nume pe care nu-l cunoaște, sau pe care îl citește greșit (un *Conglomerato bituminoso* italian e asfalt, nu membrana pe care ar sugera-o *bituminoso*), se desenează ca tipul ales: beton, beton armat, zidărie, blocuri, piatră, oțel, lemn, izolație, membrană, sticlă, tencuială, plăci ceramice, nisip, pietriș, pământ, asfalt, elastomer sau nimic. Grafica proprie a materialului are în continuare prioritate.
- **Membrană** desenează un strat subțire ca linie întreruptă în loc de bandă.
- **Desenează rosturile.** Implicit, un material trece de la un element la următorul fără linie, ca doi pereți în prelungire, o tencuială peste două etaje sau un perete curb continuat lin de unul drept (unde două fețe se întâlnesc tangent; un colț, chiar ușor, între doi pereți drepți își păstrează linia). Bifează ca să se deseneze rostul. Când elementul în care continuă e ascuns în vederea 3D (etajul lui lăsat deoparte, elementul ascuns, cutia de secțiune care îl scoate), nu mai continuă nimic acolo, deci linia se desenează: un perete peste un etaj ascuns își păstrează muchia de jos. Planșele și PDF-ul lor urmează aceeași regulă ca vederea 3D, și o vedere 3D pusă pe planșă și privită oblic. O suprafață curbă își arată conturul acolo unde se întoarce de la tine, în vederea 3D ca în desene (linia se mută când rotești).

  ![Un perete curb continuat lin de unul drept: fără linie unde se întâlnesc](shots/tangent-seam.webp)
- **Se îmbină cu alte elemente.** Bifat implicit: elementele din acest material se îmbină unde întâlnesc altele. Pereții se îmbină la colțuri și grinzile în stâlpi, ordinea de tăiere lasă un element să taie altul (un stâlp printr-o grindă, o grindă în capul unui perete), iar un desen unește într-o singură suprafață tăieturile elementelor alăturate din același material. Debifează pentru elementele care trebuie să-și păstreze forma, ca grinzile de oțel sau fermele de lemn. Elementele lor nu se mai îmbină automat, nimic nu le taie și nu taie nimic, iar planurile și secțiunile desenează conturul fiecăruia. O grindă se oprește la fețele stâlpilor în care stau capetele ei, dar trece întreagă printr-un stâlp pe care îl traversează. Debifarea scoate îmbinările pereților, grinzilor și fundațiilor continue făcute în principal din acest material; bifarea din nou le îmbină cu ce întâlnesc. Le poți anula pe oricare într-un singur pas. Materialele de oțel și lemn din bibliotecă se îmbină implicit, ca până acum.

## Seturi de texturi

Fila Aspect 3D oferă douăsprezece **seturi de texturi**: materiale fotografiate, cu relieful lor, de la [ambientCG](https://ambientcg.com) (CC0, libere pentru orice folosință). Sunt cărămidă roșie, beton, tencuială, o pardoseală de lemn, plăci albe, pavele de piatră, oțel periat, textil, țigle de lut, placare din lemn, pământ și pietriș.

Apasă pe o imagine ca să pui setul pe material. Într-un singur pas, anulat la fel, materialul primește cinci hărți:

- imaginea lui de culoare;
- **harta de normale** (relieful);
- **harta de rugozitate** (unde e lucios, unde e mat);
- **harta de ocluzie** (umbra din rosturi și adâncituri);
- harta de înălțime, păstrată ca **hartă de relief**.

Stau la mărimea reală a setului: cărămida are 2,4 × 1,2 m pe placă, deci cărămizile ies cât cele adevărate. **Rugozitatea** de mai jos se pune la 1, pentru că ea înmulțește harta de rugozitate.

![Materiale → Aspect 3D: seturile de texturi, cu Cărămidă roșie aleasă](shots/texture-sets.webp)

Imaginile setului se copiază în proiect la mărimea cu care le livrează Lapin, câteva sute de kilobytes fiecare. Proiectul arată atunci la fel pe alt calculator și în browser, iar exporturile 3D și IFC le duc cu ele. Două materiale cu același set împart o singură copie. **Scoate hărțile** le ia pe toate cinci, iar culoarea și textura desenată a materialului se văd din nou.

**Rezoluție completă, la cerere.** Fiecare set există și la 2K (2048 de pixeli) în biblioteca online a Lapin. Lapin nu le livrează, ca aplicația să rămână mică: când alegi un set și când pornește o randare, Lapin preia hărțile 2K de culoare, normală și rugozitate ale seturilor din scenă, le verifică și le păstrează pe acest calculator, așa că vin de pe internet o singură dată. Cât timp vin, randarea arată *Se preiau texturi cu rezoluție mai mare…* și continuă cu hărțile livrate; fără internet le păstrează pe acestea. Vederea 3D obișnuită folosește mereu hărțile livrate (iau mult mai puțină memorie grafică). **Încorporează rezoluția completă**, sub seturi, copiază în schimb hărțile 2K în proiect, pentru un proiect care trebuie să se randeze la fel pe un calculator fără internet sau să le exporte la acea mărime; proiectul crește cu câțiva megaocteți.

### Texturi fotografiate implicit

Într-un proiect nou, materialele fără textură proprie arată în 3D și în randare un set fotografiat în locul texturii desenate de Lapin: cărămida, betonul, tencuiala, lemnul (o pardoseală, sau o placare când numele o spune), plăcile, piatra, metalul, pământul, țiglele, pietrișul și textilul își iau fiecare setul, colorat cu culoarea materialului, așa că o tencuială galbenă rămâne galbenă. Nimic nu se copiază în proiect. E alegerea proiectului: Vedere → **Calitate afișare** → **Texturi fotografiate** o oprește sau o pornește (un pas de anulare, la fel pentru toți cei care împart proiectul). Un proiect făcut înainte păstrează texturile desenate pe care le arăta până o bifezi. Un material cu imagine sau set propriu, sau cu *Fără textură*, îl păstrează.

Hărțile se văd în vederile **Mediu** și **Realist** (Vedere → **Calitate afișare**). Vederea **Desen** își păstrează aspectul plat: imaginea de culoare și relieful, fără rugozitate și fără umbre. Vezi [Realist, cu soarele](views.md#realist-cu-soarele) pentru un zid de cărămidă sub un soare jos.

## O imagine proprie pe un material

Un material poate purta o imagine a ta: o fotografie a cărămizii, a lemnului sau a pietrei adevărate.

1. Alege materialul și apasă **Imagine proprie → Importă o imagine…**. Alege un fișier PNG sau JPEG.
2. Setează **W** și **H**: cât de lată și cât de înaltă, în metri, stă o copie a imaginii pe model. Imaginea se repetă pe fețe.

![Imaginea proprie a unui material, pusă la 1,2 × 1,2 m](shots/own-image.webp)

Imaginea se vede în vederea 3D și e salvată în fișierul proiectului. Merge și în exporturile 3D: **GLB**, **glTF** și **USDZ** o duc cu ele. **DAE** și **USDA** sunt fișiere unice, fără loc pentru imagini, așa că păstrează culoarea materialului.

![Aceeași casă cu imaginea proprie a materialului în 3D](shots/own-image-3d.webp)

Imaginile mai mari de 2048 de pixeli se micșorează la această mărime când le imporți. Butonul cu coș de gunoi scoate imaginea de pe material.

**Pe planșe și în desene.** Desenele, planșele și PDF-ul lor umplu fețele cu culori plate, nu cu imagini. Un material cu o imagine (a ta sau a unui set de texturi) și fără o culoare a lui se umple cu **culoarea medie** a imaginii: o fotografie de cărămidă iese roșu-cărămiziu, nu gri, într-o vedere 3D pusă pe culorile materialelor pe o planșă, și într-o secțiune a cărei umplutură e culoarea materialului. Lapin calculează culoarea când imaginea intră în proiect, iar pentru imaginile aflate deja într-un proiect prima dată când îl deschizi în această versiune (un pas în lista de anulare, *Image colours*). O culoare pe care o pui în **Aspect 3D** are mereu întâietate, așa că dă-i materialului una când media nu e culoarea pe care o vrei pe hârtie.

### Decoruri lemnoase și fibra

Fibra unei plăci (vezi [Fibra lemnului, tipul piesei și lista de piese](studio-parts.md#fibra-lemnului-tipul-piesei-si-lista-de-piese)) hotărăște cum se așază pe ea o imagine de lemn. Regula lui Lapin e simplă: **în imaginea proprie a unui material, fibra merge de la stânga la dreapta**, pe lățimea imaginii. Dacă în imaginea ta fibra merge de sus în jos, spune asta în loc să rotești imaginea: pune **Fibra în imagine** (lângă **Rotire**, apare când materialul are o imagine proprie) pe **Verticală (de sus în jos)**.

Ce înseamnă asta când faci un material dintr-un decor de producător (un PAL melaminat Egger, Kronospan sau asemănător):

- Imaginile de decor de la producători sunt de obicei scanări ale plăcii, cu fibra pe latura lungă a imaginii. Uită-te la a ta: dacă e lată, cu fibra de la stânga la dreapta, lasă **Fibra în imagine** pe **Orizontală**; dacă e înaltă, cu fibra în sus, alege **Verticală**. Nu trebuie să rotești fișierele într-un editor de imagini și nici să fie toate la fel: fiecare material spune încotro merge fibra în imaginea lui.
- Pune **W** și **H** la mărimea reală pe care o arată imaginea (cifra producătorului pentru scanare), ca desenul fibrei să se repete la scara corectă.
- Lasă **Rotire** la 0 pentru decoruri. Rotirea întoarce imaginea peste tot, și pe pereți, și pe plăcile fără fibră dată; **Fibra în imagine** îi spune doar lui Lapin încotro merge lemnul în imagine.
- Pe o placă cu fibra dată (în secțiunea ei **Placă**, în Editorul de piese sau rotită cu **Rotește fibra**), imaginea se așază așa încât fibra ei să urmeze fibra plăcii: în sus pe o ușă cu fibra verticală, de-a curmezișul cu una orizontală. Pe o placă fără fibră dată, pe corpurile din configurator și pe orice alt element, imaginea se așază ca înainte, în axele modelului.
- Imaginea ține doar de aspect. Lista de piese, dimensiunile de debitare (lungimea pe fibră × lățimea) și plăcile STEP pentru nesting vin din fibra plăcii, niciodată din imagine, așa că un program CNC primește aceeași fibră oricum ar fi fost scanată imaginea.

## Hărți de normale, de relief, de rugozitate și de ocluzie

Sub imaginea proprie, un material poate primi patru hărți, fiecare un PNG sau JPEG al tău (un set de texturi le dă pe toate odată):

- **Hartă de normale**: imaginea mov-albăstruie pe care programele de randare și site-urile de texturi o dau cu un material (spațiul tangent, verde în sus, cum o citește glTF). Fețele se umbresc ca și cum ar avea relieful ei: rosturile unei cărămizi, fibra unui lemn, asperitățile unei pietre.
- **Hartă de relief**: o imagine gri, albul sus și negrul jos. Fețele se umbresc ca și cum ar fi ridicate unde e deschisă.
- **Hartă de rugozitate**: o imagine gri, albul aspru și negrul lucios. **Rugozitatea** o înmulțește, ca în glTF: la 1 imaginea se ia cum e.
- **Hartă de ocluzie**: o imagine gri, albul deschis și negrul închis. Lumina din jur ajunge mai puțin în părțile ei întunecate, ca într-un rost dintre cărămizi.

Apasă **Importă o imagine…** lângă una și alege fișierul. Toate stau pe model ca imaginea proprie, la **W** × **H** și rotite cu **Rotire**; prima hartă pe un material fără mărime îi dă una de 1 m lățime, înaltă cât proporția imaginii. **Intensitate** spune cât de tare se văd harta de normale și cea de relief (1 cum spune imaginea, 0 plat, până la 10) și cât întunecă harta de ocluzie (de la 0 la 1). Sfera de previzualizare și vederea 3D le arată, iar butonul cu coș de gunoi scoate una. Hărțile de rugozitate și de ocluzie se văd doar în vederile Mediu și Realist.

În exporturi:

- **GLB** și **glTF** duc harta de normale ca textura de normale a materialului, la intensitatea ei, și harta de ocluzie ca textura lui de ocluzie. Harta de rugozitate merge ca textura metalic-rugozitate când materialul nu e un metal. O imagine gri ar face metalicitatea unui metal să urmeze rugozitatea, așa că un metal o lasă afară.
- **USDZ** împachetează hărțile lângă model și leagă hărțile de normale, de rugozitate și de ocluzie de suprafață.
- **OBJ + MTL** scrie harta de normale ca `norm`, harta de relief ca `map_Bump` cu intensitatea ei (`-bm`) și harta de rugozitate ca `map_Pr`. Un material cu hartă de normale și fără hartă de relief scrie harta de normale și ca `map_Bump`, unde o citesc Blender și majoritatea programelor de randare.
- glTF nu are hartă de relief, așa că GLB, glTF și USD o lasă afară; **DAE** și **USDA** nu duc deloc imagini, așa că acolo nu merge nicio hartă.
- **IFC** duce toate hărțile în fișier, ca texturile stilului de suprafață al materialului (`IfcSurfaceStyleWithTextures`, câte un `IfcBlobTexture` pe hartă, la mărimea plăcii). Un proiect exportat în IFC și deschis din nou în Lapin își primește hărțile înapoi.

## Hașurile tale (.pat)

**Importă .pat** citește un fișier de hașuri AutoCAD. Fiecare model din el intră în proiect, gata să fie ales ca hașură a unui material.

Lapin păstrează fișierul și în **Modelele mele**, pe calculatorul tău. În orice alt proiect, **Adaugă în acest proiect** aduce din nou acele modele. Un proiect își păstrează modelele folosite, așa că se deschide la fel pe alt calculator.

![Modelele mele: fișierele .pat importate, păstrate pentru orice proiect](shots/my-patterns.webp)
