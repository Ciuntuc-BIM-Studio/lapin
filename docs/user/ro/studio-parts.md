---
title: Piese
order: 87
summary: Editorul de piese face o piesă din schițe și corpuri conduse de parametri cu nume și formule; fiecare obiect al piesei urmează, iar Biblioteca păstrează piesele de refolosit.
---

<!-- video studio-parts -->

## Ce este o piesă

O **piesă** este un obiect Studio cu o definiție în spate: schițe, corpurile desenate din ele, pașii făcuți asupra lor (racordări, goliri…) și **parametri** care le conduc pe toate. Piesa se plasează de câte ori ai nevoie, iar fiecare obiect își păstrează propriile valori. Revit îi spune familie, Inventor piesă cu iParts; aici e un singur lucru, editat în **Editorul de piese**.

**Familiile sunt piese.** Un proiect salvat cu familii se deschide cu aceleași obiecte ca piese, cu aceleași nume, valori și identificatori. **Studio → Piese…** le gestionează (o descrie pagina Familii).

## Fă o piesă, pas cu pas

O placă cu o fantă și o gaură, a cărei lungime de fantă este un parametru.

1. **Pornește.** În browserul proiectului deschide **Bibliotecă**, alege **Piese** și apasă **Piesă nouă**. Se deschide Editorul de piese pe piesa nouă. Piesa pornește ca o cutie cu parametrii **W** (lățime), **D** (adâncime) și **H** (înălțime). Nu se pune nimic în modelul tău: piesa se editează pe un obiect temporar, care dispare când termini.

   ![Editorul de piese pe o piesă nouă: navigatorul în stânga, Parametri în dreapta, uneltele deasupra vederii](shots/parts-editor-empty.webp)

2. **Schiță.** Apasă **Schiță** în bară, alege un plan (și, dacă vrei, cât de departe stă schița de el) și apasă **+ Schiță**. Camera se întoarce drept spre plan. Desenează cu uneltele Desen din bară: un **Dreptunghi** și un **Cerc** înăuntrul lui.

3. **Dă nume unei cote.** Alege o unealtă de cotare, alege latura de jos a dreptunghiului, apasă Enter și scrie `Slot = 400`. Piesa are acum un parametru **Slot** de 400 mm, iar cota e legată de el: schimbi parametrul și schița urmează. Numele este cheia folosită în formule.

   ![O cotă scrisă ca Slot = 400 în schița piesei](shots/studio-part-sketch-named.webp)

   ![Aceeași schiță cu cota făcută: piesa are un parametru Slot](shots/studio-part-sketch-named-done.webp)

4. **Termină schița** cu **Esc** (sau **Termină schița** în bara ei). Ești înapoi în editor.

5. **Extrudează.** Apasă **Extrudare**, scrie o adâncime (`50 mm` sau o formulă, ca `=Slot / 8`) și apasă **Adaugă**. Cercul din interiorul conturului devine o **gaură**: lasă pornit **Găuri din contururile interioare**. Placa e acum piesa, așa că scoate cutia de pornire cu **×** de pe rândul ei din navigator (o piesă păstrează cel puțin un corp).

   ![Formularul Extrudare: schița, Nou, adâncimea](shots/parts-editor-extrude.webp)

6. **Taie.** Fă o a doua schiță pe alt plan, desenează un dreptunghi, apoi **Extrudează**-l cu **Operație: Tăiere**: își scade forma din primul corp. **În ambele sensuri față de schiță** taie de ambele părți ale planului schiței.

   ![Formularul de tăiere și tăietura în piesă](shots/parts-editor-cut.webp)

   ![Piesa cu tăietura făcută](shots/studio-part-cut.webp)

7. **Formule.** În **Parametri** apasă **+ Parametru** și, în coloana **Formulă** a rândului nou, scrie `Slot / 2`. Parametrul e derivat: valoarea lui se calculează la fiecare cerere.

   ![Parametri: Slot și un parametru calculat din el](shots/studio-part-params-formula.webp)

8. **Finisaj.** Apasă **Termină piesa** (sau Tab, sau Esc). Piesa e în Bibliotecă, gata de plasat.

## Editorul de piese

Selectează în 3D un solid Studio sau o piesă plasată și fă una dintre acestea: apasă **Tab**, dă **dublu clic** pe ea sau folosește **Editorul de piese** din **Studio → Piese** ori din Proprietățile ei. **Piesă nouă** și **Deschide în editorul de piese** din Bibliotecă îl deschid și ele, fără niciun obiect ales.

![O masă în model, selectată](shots/studio-part-model.webp)

![Editorul de piese: navigatorul în stânga, uneltele și piesa deasupra vederii, Parametri în dreapta](shots/studio-part-edit.webp)

- **Navigatorul** ia locul browserului proiectului, în stânga (secțiunea următoare).
- **Parametri** iau locul proprietăților, în dreapta: **Nume | Valoare | Formulă**, ca Family Types din Revit.
- **Bara** de deasupra vederii 3D are numele piesei (îl redenumești acolo), **Arată modelul**, **Salvează în bibliotecă** și **Termină piesa**, iar dedesubt uneltele.

Restul modelului se estompează și nu poate fi selectat, dar te poți prinde de el; **Arată modelul** îl oprește de tot (pornește oprit pentru o piesă deschisă din Bibliotecă). Fiecare modificare e un pas de anulare. Ca să ieși apasă **Termină piesa**, **Tab** sau **Esc**. Tab nu face nimic special cât timp un câmp de text are focusul, cât timp e deschis un dialog sau cât timp rulează o unealtă.

### Uneltele

| Unealtă | Ce face |
|---|---|
| **Schiță** | O schiță pe un plan al originii piesei, cu o decalare opțională (o lungime sau `=formulă`). |
| **Extrudare**, **Revoluție**, **Măturare**, **Loft** | Un corp dintr-o schiță: pe o adâncime (sau în ambele sensuri), în jurul unei axe cu un unghi, de-a lungul unei schițe-traseu sau prin mai multe schițe. Fiecare are **Operație**: **Nou**, **Îmbină** (îl unește cu corpul dinainte sau cu cel ales) sau **Tăiere** (îl scade din ele). **Găuri din contururile interioare** face gaură din orice contur închis din interiorul celui al corpului, și din unul desenat mai târziu. Un corp poate avea **Material** propriu. |
| **Racordare**, **Teșire**, **Împinge/Trage**, **Coajă**, **Oglindește**, **Repetare** | Uneltele 3D ale Studio. În Editorul de piese ce fac ele e un **pas al piesei**, deci îl are fiecare obiect al piesei și urmează parametrii. |

Adâncimea, unghiul și decalările primesc o valoare în unitatea proiectului sau o formulă a parametrilor.

### Navigatorul

![Navigatorul: origine, corpuri cu schițele lor, pași](shots/studio-part-tree.webp)

- **Origine**: cele trei planuri ale piesei, sus (xy), față (xz) și dreapta (yz). Du cursorul pe unul ca să-l vezi în 3D, sau dă clic ca să rămână afișat.
- **Corpuri**, în ordine, fiecare cu schița lui dedesubt. Butoanele unui corp îl schimbă (operație, adâncime, material, nume), îl mută mai devreme sau mai târziu ori îl scot. Un corp făcut doar când se îndeplinește o condiție o arată (*făcut când HasShelf*) și e cenușiu cât timp e oprit. Un clic pe o schiță o redeschide; lângă ea sunt decalarea, redenumirea și eliminarea.
- **Pași**: ce au făcut uneltele 3D. Poți opri sau porni un pas, îl muți sau îl scoți; numerele lui se editează în rândul lui.
- **Elemente**: ce ține piesa (mai jos).

## Parametri

![Parametri: grupe, o valoare, un parametru derivat cu formula lui](shots/studio-part-params.webp)

Fiecare rând are un **Nume** (eticheta și, lângă ea, cheia folosită în formule), o **Valoare** și o **Formulă**.

- **Valoarea** este valoarea proprie a piesei, de la care pornește fiecare obiect. Scrie un număr (o lungime în unitatea proiectului, sau cu unitate: `1600`, `1.6m`).
- **Formula** face parametrul **derivat**: scrie o formulă a celorlalți parametri (`W / 2`) și valoarea se calculează la fiecare cerere, niciodată stocată. Golește formula ca s-o iei.
- `Slot = 400` scris în cota unei schițe face parametrul și leagă cota de el, ca în pașii de mai sus.
- Meniul **⋯** al rândului deschide restul: **Instanță** (fiecare obiect poate avea valoarea lui) sau tip (valoarea piesei pentru toate), **Publicat** (apare în Proprietățile obiectului în model), **Măsurat ca** (mai jos), cheia, eticheta, descrierea, grupa, minimul și maximul, felul și unitatea, **Mută în sus**, **Mută în jos** și **Șterge**. Motorul refuză **Șterge** cât timp o formulă sau o cotă mai folosește parametrul și spune unde.
- **+ Parametru** adaugă unul de felul ales alături: lungime, număr, unghi, da/nu, text sau număr întreg. **Clasa IFC** de deasupra rândurilor este ce e piesa în IFC; schimbată, ajunge la obiectele deja plasate.

**Valorile unui obiect** nu se editează aici: selectează obiectul în model și setează-le în Proprietăți (secțiunea următoare). Când obiectul editat are o valoare proprie, rândul spune *here* și valoarea, cu un × ca s-o lase să urmeze din nou piesa.

### Mărimi

O **mărime** este un set cu nume de valori (tipurile de familie din Revit, rândurile iPart din Inventor). Deasupra rândurilor, **Mărime** alege ce arată și ce editează coloana Valoare: **Valori implicite** (valorile proprii ale piesei) sau o mărime, ale cărei valori le editează atunci coloana. **+** adaugă o mărime, pornind de la valorile curente, iar creionul și coșul o redenumesc și o șterg. Butonul de tabel arată valorile tuturor mărimilor alăturat, ca să le editezi acolo. Un obiect plasat își alege mărimea cu selectorul **Mărime** din Proprietăți (și din bară la plasare); ia valorile ei, iar valorile proprii le acoperă pe ale mărimii.

## Flex

**Flex** (comutatorul de sus din Parametri) te lasă să încerci valori fără să schimbi piesa. Cât timp e pornit, schimbarea unei valori cere motorului doar o **previzualizare**: piesa cu acele valori se desenează ca o **fantomă** punctată peste piesă în 3D, iar **volumul** ei apare sub tabel. O valoare care nu dă o piesă (o adâncime nepozitivă, o formulă care eșuează) arată motivul motorului în locul fantomei.

**Păstrează** face din valorile încercate noile valori implicite ale piesei, într-un singur pas de anulare. **Pune înapoi** le uită; oprirea Flex-ului face la fel.

![Flex: lățimea schimbată la 2 m, fantoma punctată peste masă, volumul sub tabel](shots/studio-part-flex.webp)

## În model: parametrii publicați

În model, Proprietățile unei piese plasate arată **doar parametrii ei publicați**. Un parametru de instanță e un câmp de editat pentru acest obiect (un câmp gol e valoarea piesei); unul de tip e doar de citit, cu insigna *type*; unul derivat e doar de citit, cu insigna *formula* și formula la trecerea cursorului. **Editorul de piese (Tab)** intră în editor, unde se pregătește restul. Cu mai multe obiecte ale unei piese selectate, o valoare se setează pe toate. Dacă piesa are mărimi, un selector **Mărime** de acolo o alege pentru obiect.

## Valorile piesei în extrase, filtre și deviz

**Parametrii publicați** ai unei piese puse, și cei derivați, sunt câmpuri ale elementului, numite după cheile lor: coloana **L** a unui extras de câmpuri listează lungimea fiecărei piese puse, **N** numărul ei derivat de stâlpi, o coloană-formulă `= L * N` le calculează, regula unui filtru *L este mai mare decât 10* le ia pe cele mai lungi, iar o etichetă sau un text viu scrie `{L}` (în unitatea proiectului). Se calculează la fiecare cerere din piesă și din valorile proprii ale obiectului, așa că un extras urmărește pe loc o valoare schimbată; nimic nu se păstrează pe element. În alegătorul de câmpuri sunt la **Parametrii lui**, în setul `Lapin_PartParameters` (`Lapin_PartParameters.L` îl numește când alt câmp are același nume). Un parametru nepublicat nu e câmp.

Un parametru marcat la **Măsurat ca** în meniul rândului este și o **cantitate** a piesei puse, în setul propriu Lapin `Lapin_PartQuantities` (`Lapin_PartQuantities.L` într-un extras, la cantități în alegătorul de câmpuri). Articolele de deviz de pe piesă (**Execuție → Atribuie articole…**; piesa e un tip ca oricare altul) o citesc întâi: o piesă de gard al cărei **L** e marcat Lungime, prețuită de un articol pe metru, costă 20 m pentru un gard cu L = 20 m, nu după volumul lui; un număr întreg **N** marcat Număr, prețuit pe bucată, dă N bucăți pe piesă pusă. Un articol după o măsură pe care piesa n-a marcat-o citește corpul piesei, ca înainte (volumul, suprafața). Exportul IFC scrie parametrii marcați ca setul de cantități `Lapin_PartQuantities` al elementului, lângă cantitățile lui de bază.

## Piesele din Bibliotecă

Fila **Bibliotecă** a browserului (se numea Catalog) listează piesele sub chip-ul **Piese**, fiecare ca o cartelă cu o imagine mică a piesei.

![Piesele din Bibliotecă: piesele proiectului ca cartele](shots/parts-library.webp)

- **Piesă nouă** face una și o deschide în Editorul de piese.
- Pe o cartelă: **Plasează** (și un clic pe cartelă) o pune în mână ca s-o plasezi, **Deschide în editorul de piese** o editează, **Duplică** face o copie de schimbat, iar **Salvează în bibliotecă** o păstrează pe acest calculator ca fișier `.lapinpart`.
- Sub **Din biblioteci**, piesele păstrate (și cele din folderele firmei și din extensii) au aceeași imagine și un buton **Plasează**: piesa e adăugată în proiect și pusă imediat în mână.

O piesă pe care n-a plasat-o nimeni se editează pe un **obiect temporar**, care dispare când se închide editorul; piesa rămâne.

## Constrânge piesa: schițele proprii ale piesei

O piesă ale cărei corpuri sunt scrise ca colțuri (`[W, D]`, `[W - L, L]`…) poate deveni o piesă cu **schițe proprii**. În navigator apasă **Constrânge piesa**, sub Corpuri. Conturul fiecărui corp devine o schiță pe planul lui, fiecare colț ținut de cote orizontale și verticale care poartă aceleași formule, așa că piesa își păstrează exact forma și volumul. Navigatorul listează apoi schițele, cu cât de libere sunt, iar butonul dispare. Este un singur pas de anulare.

![Navigatorul după Constrânge piesa: schițele piesei, fiecare complet constrânsă](shots/studio-part-constrained.webp)

## Editarea schiței unei piese

Apasă o schiță a piesei în navigator. Schița se deschide pe **aceeași planșetă de schiță ca orice altă schiță din Lapin** (desenul pe un plan, Editează schița unei plăci, schița pe o față):

- camera 3D se întoarce lin să privească drept spre planul schiței și revine unde era când ieși;
- restul piesei rămâne estompat în spate, iar schița e desenată pe planul ei: formele colorate după cât de libere sunt (albastru libere, închis complet fixate, roșu în conflict), glifele constrângerilor și cotele;
- bara de jos numește schița, spune câte **grade de libertate** mai are și ține uneltele: uneltele din Desen, uneltele de constrângere, **Termină schița** și **Renunță**;
- schița e a **piesei**, așa că toate obiectele ei urmează când termini. E arătată cum o păstrează piesa, cu valorile **implicite**: când obiectul are valori proprii (o lățime de 1600 unde implicit e 1200), o notă spune *Editezi piesa: valorile arătate sunt cele implicite*, iar conturul propriu al obiectului e desenat estompat în spate.

![Schița unei piese pe planșeta de schiță: camera drept spre plan, formele, glifele și bara](shots/studio-part-sketch.webp)

- **Desenezi și modifici** cu comenzile din Desen, din bară, din fila Desen sau scrise în linia de comandă: **Linie**, **Polilinie**, **Dreptunghi**, **Cerc**, **Arc**, **Paralelă**, **Taie**, **Prelungește**, **Racordare**, **Teșire**, **Șterge**, plus Mută, Copiază, Rotește, Oglindește. Atragerile, urmărirea și lungimile scrise merg ca pe un plan. Un punct pus pe unul existent rămâne **coincident** cu el (ține Ctrl la clic ca să-l pui liber), laturile unui dreptunghi rămân orizontale și verticale. Fiecare comandă e un pas de anulare. Schița unei piese ia linii, polilinii, cercuri și arce: o elipsă, o hașură, un text sau o linie ajutătoare e refuzată la terminare.
- **Muți un punct** selectând o formă și trăgând de mânerul ei: motorul rezolvă constrângerile când îi dai drumul.
- **Constrângeri**: aceleași unelte ca în schița unui plan (Coincident, Orizontal, Egal, Fixează… și cotele). Dublu clic pe o cotă îi schimbă valoarea, sau scrii `=` și o formulă a parametrilor piesei, ori `Nume = valoare` ca să faci un parametru (`=W - 2*L`). Vezi [Constrângerile schiței](sketch-constraints.md).
- **Deschide în 2D** arată aceeași schiță plat, pe vederea proprie a planului ei; **Înapoi la 3D** te întoarce.

![O linie desenată cu Linie din Desen pe schița piesei](shots/studio-part-sketch-line.webp)

**Termină schița** (sau **Esc** fără nicio comandă pornită, sau **Tab**) scrie schița în piesă într-un **singur pas de anulare**: toate obiectele piesei urmează, formele care erau își păstrează identitatea (corpurile desenate din ele rămân), iar tu revii în modul de editare al piesei, cu camera ca înainte. Dacă schița nu se poate păstra (nu se rezolvă, un corp își pierde conturul, valorile unui obiect nu s-ar construi), Lapin spune de ce și schița rămâne deschisă. **Renunță** aruncă ce s-a desenat: piesa rămâne cum era. Anularea după Termină readuce schița cum ai lăsat-o.

## Elemente pe care le ține o piesă

O piesă poate ține **elemente native**: pereți, planșee, mobilier, echipamente de instalații și orice altceva stă pe un nivel. Fă o bancă, pune în piesă peretele din spatele ei și fiecare obiect al piesei are peretele lui.

1. Plasează un obiect al piesei și desenează sau plasează elementele lângă el, pe același nivel.
2. Selectează piesa plasată împreună cu elementele și alege **Studio → Adaugă la piesă**. Fără o piesă plasată și alte elemente selectate, o notificare spune ce să selectezi.
3. Elementele sunt acum ale piesei: fiecare alt obiect al piesei primește propria copie, așezată cum e așezată piesa.

![O bancă cu un perete în spate, al doilea obiect rotit și mai lat](shots/part-members-3d.webp)

**Editarea.** Deschide editorul de piese (**Tab**) și elementele pot fi alese și editate acolo, cu orice comandă: schimbi grosimea peretelui, îl muți, îi dai un tip. Schimbarea se scrie înapoi în piesă și ajunge în fiecare piesă plasată. În afara editorului, un clic pe un element al unei piese alege piesa; proprietățile lui spun ce piesă îl ține, cu **Editează piesa**.

**Elementele în navigator.** Navigatorul are o secțiune **Elemente** care listează fiecare element cu clasa lui. **Selectează** îl alege, iar **Eliberează** îl lasă liber: rămâne în acest obiect ca element obișnuit și dispare din celelalte obiecte.

**Comenzi (drives).** Un atribut al unui element poate urma o formulă din parametrii piesei: alege atributul (de pildă `length` sau `height` la un perete), scrie formula (`W`, `H / 2`) și apasă **Set**; butonul coș de gunoi o oprește. Cu `length = W`, peretele are lungimea cât lățimea băncii, în fiecare obiect, oricare ar fi lățimea. O valoare comandată urmează formula ei.

![Navigatorul: peretele sub Elemente, lungimea lui comandată de W](shots/part-members-tree.webp)

**Ce se mișcă odată cu piesa.** Mutarea, rotirea, oglindirea, copierea și ștergerea unui obiect al piesei îi iau elementele cu el. O piesă doar din elemente nu are nevoie de corp propriu.

**În IFC.** Elementele se scriu ca propriile clase (un IfcWall rămâne IfcWall). Fiecare e parte a piesei plasate printr-o relație de agregare (`IfcRelAggregates`), iar o piesă doar din elemente se scrie ca `IfcElementAssembly`. Cantitățile se numără o singură dată, pe elemente, nu din nou pe piesă.

**Limite.** Îmbinările cu pereți din afara piesei nu se păstrează când piesa se reconstruiește. Nu se pot adăuga un element venit dintr-un fișier, un solid Studio, o deschidere dintr-un perete (alege peretele, care o aduce) sau o piesă plasată.

## Mai departe

Pagina Studio spune cum modelezi solide, iar pagina Familii cum funcționează managerul de piese, plasarea și Fă piesă din schiță. Schițele dintr-o piesă se țin cu **constrângeri** și cote: vezi [Constrângerile schiței](sketch-constraints.md).
