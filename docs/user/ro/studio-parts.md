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

1. **Pornește.** În browserul proiectului deschide **Bibliotecă**, alege **Piese** și apasă **Piesă nouă…**: se deschide fereastra Editorului de piese pe piesa nouă (vezi [O piesă nouă](#o-piesa-noua-un-singur-editor-pentru-orice-fel)). **Nouă pe loc**, alături, deschide piesa nouă aici, în vizualizarea proiectului; pașii sunt aceiași în ambele, iar imaginile de mai jos o arată pe loc. Piesa pornește ca o cutie cu parametrii **W** (lățime), **D** (adâncime) și **H** (înălțime); cutia este corpul ei director, o referință albastră din care faci panouri (vezi [Panouri dintr-un corp director](#panouri-dintr-un-corp-director)). Nu se pune nimic în modelul tău: în fereastră, proiectul primește piesa când apeși **Încarcă în proiect**; pe loc, piesa se editează pe un obiect temporar, care dispare când termini.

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

## Forme speciale

O piesă nu e doar cutii și extrudări. O schiță poate avea o curbă liberă, o extrudare se poate strânge sau răsuci, o măturare poate urca ca mâna curentă a unei scări, iar un corp poate fi modelat cu mâna ca lutul. Toate urmează în continuare parametrii piesei.

### Un contur liber cu Spline

Un blat de masă în formă de rinichi, gros de 40 mm, cu una dintre cote făcută parametru.

1. În Editorul de piese apasă **Schiță**, alege planul și apasă **+ Schiță**. În bara schiței alege **Spline** (sau **Desen → Spline**, sau scrie `SPL`).
2. Dă clic pe punctele prin care trebuie să treacă curba, unul după altul. Curba e netedă prin fiecare punct. <kbd>U</kbd> scoate ultimul punct, <kbd>C</kbd> închide curba într-un contur (de la trei puncte), <kbd>Enter</kbd> o lasă deschisă.
3. Alege unealta de cotare, alege două dintre punctele ei și scrie `Span = 730`: piesa are un parametru **Span**, iar cota ține. Trage apoi un punct: curba îl urmează, iar cota rămâne.

   ![Un spline închis în schița unei piese, două dintre punctele lui cotate ca Span](shots/parts-shapes-spline.webp)

4. Termină schița și **Extrudează**-o. Un spline închis e un contur ca oricare altul, deci poate avea găuri în interior.

   ![Spline-ul extrudat 40 mm: un blat de masă](shots/parts-shapes-spline-body.webp)

Punctele unui spline primesc constrângeri și cote; curba dintre ele nu. **Elipsa** e în aceeași bară: centrul ei și capetele celor două semiaxe primesc constrângeri, iar semiaxele primesc cote.

### Înclinare și răsucire

O coloană pătrată care se răsucește cu 90 de grade pe înălțime și se subțiază ușor spre vârf.

1. Desenează pătratul într-o schiță și apasă **Extrudare**.
2. Scrie adâncimea, deschide **Mai multe** și completează **Înclinare a laturilor (°)** și **Răsucire (°)**. Înclinarea strânge laturile cu acel unghi (un unghi negativ le desface). Răsucirea întoarce secțiunea cu acel unghi până la capătul îndepărtat, în jurul mijlocului ei. Amândouă primesc o valoare sau o formulă, ca `=A`. **Dimensiunea la capăt** mărește sau micșorează secțiunea până la capătul îndepărtat (`0.5`: pe jumătate). **Se rotește în jurul lui u** și **Se rotește în jurul lui v** dau punctul în jurul căruia se rotește și crește, pe schiță: `0` și `0` rotește o pană desenată departe de origine în jurul ei, o rampă elicoidală care urcă în jurul unui stâlp. Lasă-le pe amândouă goale ca să se rotească în jurul mijlocului conturului. O răsucire e făcută la fel de fin ca orice curbă din Lapin, după cât de departe merg colțurile ei; **Pașii răsucirii** dau tu numărul de pași (mai puțini pentru un model mai ușor).

   ![Extrudare cu înclinare și răsucire sub Mai multe](shots/parts-shapes-twist-form.webp)

3. Apasă **Adaugă**.

   ![Coloana răsucită](shots/parts-shapes-twist.webp)

### O mână curentă în spirală

Un cerc care urcă, cu o țeavă rotundă de-a lungul lui.

1. Schițează un cerc pe planul de sus pentru traseu și o altă schiță pe planul frontal, cu un cerc mic acolo unde începe traseul (secțiunea țevii).
2. Apasă **Măturare**, alege cercul mic ca **Schiță** și pe cel mare ca **Schița traseului**.
3. Sub **Mai multe** scrie **Diferența de nivel** `=H` (cât urcă traseul) și **Spire** `3`. Un cerc care urcă e o spirală. **Răsucire** întoarce secțiunea pe traseu, iar **Dimensiunea la capăt** o face mai mare sau mai mică spre capăt. **Traseu: Puncte în spațiu** primește un traseu dat prin puncte, în loc de o schiță.

   ![Măturare cu urcare și spire sub Mai multe](shots/parts-shapes-spiral-form.webp)

   ![Piesa plasată în model: o mână curentă în spirală](shots/parts-shapes-spiral.webp)

### Lofturi: suprafețe riglate, colț cu colț

Un **Loft** drept duce fiecare punct al unui profil drept la punctul lui de pe următorul. O latură ale cărei colțuri nu stau într-un plan e o față strâmbă, riglată (un paraboloid hiperbolic între două linii înclinate una față de alta), iar Lapin o așază în bucăți la fel de fine ca orice curbă, ca să urmeze suprafața; laturile plane rămân cum sunt.

- **Potrivirea profilelor**, sub schițele loftului, spune cum se aliniază profilele. **Colț cu colț** unește colțul 1 al fiecărui profil cu colțul 1 al următorului și așa mai departe, așa cum sunt desenate: fiecare profil are nevoie de tot atâtea colțuri, desenate în același sens. Două poligoane egale, cel de sus rotit, dau astfel un hiperboloid riglat, iar benzile subțiri înclinate una față de alta (un paraboloid hiperbolic, un acoperiș din multe benzi) ies cum sunt desenate. **După lungime** face ca punctele profilelor să se întâlnească la aceeași fracțiune din lungimea fiecărui contur, numărată de unde o linie spre est din mijlocul lui îl taie, pentru profile cu număr diferit de colțuri. **Automat**, implicit, înseamnă colț cu colț când fiecare profil are tot atâtea colțuri desenate în același sens și după lungime în rest (și pentru un loft neted prin trei profile sau mai multe, ca să rămână suprafața lui exactă). Un proiect salvat de un Lapin mai vechi își păstrează lofturile cum erau: se deschid pe **După lungime**.
- Un profil scris în definiția piesei (`profiles: [{points, plane, offset}]`) stă la decalajul corpului plus `offset`-ul lui: decalajul lui se măsoară de la al corpului, nu de la originea piesei. La fel și al unei schițe de profil.
- Profilele vin unul după altul de-a lungul loftului. Un loft ale cărui profile se intersectează sau se întorc unul peste altul e refuzat, iar Lapin spune la ce profil, în loc să-l construiască deschis.

### Un corp liber

O pernă care rămâne atât de lată și de adâncă cât spune piesa, ridicată la mijloc.

1. Apasă **Formă liberă**. **Pornește de la** o **Cutie** (sau un **Cilindru**, un **Plan** cu grosime sau **Un solid al modelului**). Dimensiunile pornesc ca `=W`, `=D` și `=H`: corpul urmează lățimea, adâncimea și înălțimea piesei. Aici înălțimea e `=H / 6`.

   ![Formularul Formă liberă](shots/parts-shapes-free-form.webp)

2. Apasă **Adaugă și modelează**. Cușca se deschide peste corp, ca la un solid SubD (pagina Studio descrie uneltele cuștii). Alege un punct.
3. În **X**, **Y** și **Z** din bară scrie o lungime sau o formulă a parametrilor: `=H / 2` în **Z** ridică mijlocul feței de sus la jumătate din înălțime, oricât de mare e piesa. Corpul neted urmează cușca de departe: un punct mutat singur mută suprafața de sub el cu mai puțin de jumătate din cât l-ai mutat, așa că mută-l mult dincolo de unde vrei suprafața (sau mută mai multe puncte deodată) ca forma să se vadă. O coordonată ținută de o formulă o spune și nu se mută prin tragere. **Simetria** modelează o jumătate și cealaltă o urmează; **Nivelul** spune cât de neted e corpul; **Grosimea** dă un corp unei suprafețe deschise.

   ![Cușca unei perne, punctul de sus ținut de =H / 2](shots/parts-shapes-free-cage.webp)

4. Apasă **Gata**. Schimbă **Lățime** în Parametri, sau lățimea unui obiect plasat: toată forma se întinde, iar punctul ținut rămâne la formula lui. **Editează forma**, sub corp în navigator, revine la cușcă.

   ![Aceeași pernă plasată de două ori, una lată de 1,6 m](shots/parts-shapes-free-wide.webp)

Butonul **Fă o piesă** din fișa unui solid SubD (pagina Studio) face același lucru dintr-un corp pe care l-ai modelat deja în model.

### Corpuri rotunde: Sferă și Tor

Un bec, un glob, o coroniță: **Sferă** și **Tor** din uneltele editorului adaugă un corp rotund, fără schiță. Sfera are **Raza**; torul **Raza inelului** (până la mijlocul tubului), **Raza tubului** și **Axa** (verticală: culcat, sau pe x ori y: în picioare). **Centru x**, **y** și **z** îl așază față de originea piesei. Fiecare număr ia o lungime sau o formulă a parametrilor (`=R`), iar corpul se îmbină, taie sau intersectează cu celelalte ca orice corp. Amândouă sunt la fel de fine ca orice altă curbă a modelului și închise.

## Editorul de piese

O piesă se editează în două feluri:

- **Editează piesa** o deschide în **fereastra Editorului de piese**, separat de proiect (secțiunea următoare). E în **Studio → Piese**, în Proprietățile unei piese plasate, pe cartela piesei din Bibliotecă și în dialogul Piese.
- **Editare pe loc** o editează aici, în vizualizarea proiectului, cu modelul în jur. Selectează în 3D un solid Studio sau o piesă plasată și apasă **Tab**, dă **dublu clic** pe ea sau folosește **Editare pe loc** din **Studio → Piese** ori din Proprietățile ei. **Nouă pe loc** din Bibliotecă deschide o piesă nouă în acest fel, fără niciun obiect ales.

Editorul e același în ambele, cu aceleași unelte; diferă unde ajung modificările. Pe loc, fiecare modificare intră direct în proiect. În fereastră, proiectul nu se schimbă până nu apeși **Încarcă în proiect**.

![O masă în model, selectată](shots/studio-part-model.webp)

![Editorul de piese: navigatorul în stânga, uneltele și piesa deasupra vederii, Parametri în dreapta](shots/studio-part-edit.webp)

- **Navigatorul** ia locul browserului proiectului, în stânga (secțiunea următoare).
- **Parametri** iau locul proprietăților, în dreapta: **Nume | Valoare | Formulă**, ca Family Types din Revit.
- **Bara** de deasupra vederii 3D are numele piesei (îl redenumești acolo), **Arată modelul**, **Salvează în bibliotecă** și **Termină piesa**, iar dedesubt uneltele.

Restul modelului se estompează și nu poate fi selectat, dar te poți prinde de el; **Arată modelul** îl oprește de tot (pornește oprit pentru o piesă deschisă din Bibliotecă). Fiecare modificare e un pas de anulare. Ca să ieși apasă **Termină piesa**, **Tab** sau **Esc**. Tab nu face nimic special cât timp un câmp de text are focusul, cât timp e deschis un dialog sau cât timp rulează o unealtă.

### Fereastra Editorului de piese

**Editează piesa** deschide piesa într-o fereastră proprie (în browser, un tab propriu). Fereastra ține doar piesa: un obiect al ei în origine, pe un nivel numit **Ref. Level**, cu valorile obiectului din care ai deschis-o. Pereții, camerele și celelalte obiecte ale tale nu sunt acolo, iar nimic din ce faci în fereastră nu ajunge în proiect până nu încarci piesa. Fereastra are propria anulare, așa că o anulare acolo nu anulează niciodată munca din proiect, și propria recuperare: dacă aplicația se oprește, modificările neîncărcate ale piesei se păstrează.

![Fereastra Editorului de piese: piesa singură, navigatorul în stânga, Parametri în dreapta, Încarcă în proiect în bară](shots/parts-window.webp)

Bara de deasupra vederii spune dacă piesa are **Modificări neîncărcate în proiect**. Butoanele ei:

- **Încarcă în proiect** pune piesa în proiect: fiecare obiect plasat al ei urmează și își păstrează id-ul, într-un singur pas de anulare al proiectului. Fereastra rămâne deschisă pentru alte modificări.
- **Încarcă și închide** face același lucru, apoi închide fereastra.
- **Salvează în bibliotecă** păstrează piesa pe acest calculator ca fișier `.lapinpart`, pe care **Biblioteca** îl oferă în fiecare proiect. Nu schimbă proiectul.
- **Închide** închide fereastra. Dacă piesa are modificări nici încărcate, nici salvate, întreabă înainte: **Încarcă în proiect**, **Salvează în bibliotecă**, **Renunță la el** (modificările se pierd) sau **Renunță**.

![Înapoi în proiect după Încarcă în proiect: ambele birouri au noua înălțime](shots/parts-window-loaded.webp)

#### Ce face Încarcă în proiect cu obiectele plasate

Piesa e găsită în proiect după identitatea ei, nu după nume: o piesă redenumită în fereastră își actualizează tot obiectele plasate. Fiecare obiect plasat își păstrează valorile proprii și mărimea și urmează ce ai făcut în fereastră:

- un parametru **redenumit** duce valoarea proprie a fiecărui obiect la noul nume (*Redenumit: Depth → D, 14 valori urmate*);
- un parametru **șters** elimină valorile proprii ale obiectelor pentru el, la fel unul făcut formulă sau parametru de tip;
- o mărime **redenumită** e urmată de obiectele care o numesc; o mărime **ștearsă** le lasă să revină la valorile implicite ale piesei (valorile lor proprii rămân);
- o valoare în afara noului minim sau maxim al unui parametru e păstrată, nu limitată, și e listată; un obiect care nu s-ar construi cu valorile lui e listat cu motivul.

Materialele, tipurile de pereți și seturile de straturi pe care le numește piesa (tipurile membrilor ei, materialele corpurilor) se întorc în proiect fără copii: se folosesc cele ale proiectului când sunt la fel. Unul pe care proiectul îl are cu același nume, dar făcut altfel, e listat și alegi: **Păstrează-l pe al proiectului** (implicit) sau **Adu-le pe cele ale piesei ca o copie** (intră ca *Oak (2)*, iar piesa îl folosește pe acela).

Când s-ar pierde ceva sau o resursă cere o alegere, **Încarcă în proiect** arată întâi ce va face: câte obiecte plasate se schimbă, valorile urmate și eliminate, mărimile redenumite sau șterse și obiectele care nu s-ar construi. **Încarcă în proiect** merge mai departe, **Renunță** nu schimbă nimic. Fără pierderi, încarcă imediat. După aceea, fereastra proiectului spune ce s-a încărcat.

![Raportul Încarcă în proiect: un parametru redenumit, unul șters și o mărime ștearsă, înainte de încărcare](shots/parts-window-report.webp)

Dacă piesa a fost schimbată între timp în proiect (editată pe loc sau încărcată din altă fereastră), **Încarcă în proiect** întreabă ce să facă: **Suprascrie** piesa din proiect cu aceasta, **Încarcă ca piesă nouă** (piesa din proiect rămâne cum e, iar aceasta intră lângă ea sub un nume liber) sau **Renunță**; același raport arată ce ar face suprascrierea. Dacă piesa a fost ștearsă din proiect, oferă s-o încarce ca piesă nouă.

![Încarcă în proiect, când piesa din proiect a fost schimbată între timp: Suprascrie, Încarcă ca piesă nouă sau Renunță](shots/parts-window-conflict.webp)

Deschiderea unei piese care are deja o fereastră aduce acea fereastră în față. Fereastra cere aplicația desktop sau un browser cu motorul pornit pe calculatorul tău; în ediția web și pentru un invitat al unei sesiuni partajate, **Editează piesa** deschide piesa pe loc. Cât timp fereastra unei piese e deschisă, fereastra proiectului arată o etichetă a ei lângă taburi (cu un punct când are modificări neîncărcate); un clic aduce fereastra în față. **Ctrl+S** (Cmd+S) în fereastra piesei înseamnă **Salvează în bibliotecă**, iar pe Mac bara de meniu e a ferestrei din față, așa că acolo Cmd+Z anulează în piesă, niciodată în proiect. Dacă aplicația s-a oprit cu modificări ale unei piese nici încărcate, nici salvate, ecranul de start le arată la **Lucru nesalvat** (**Piesă: Birou**): **Recuperează** redeschide fereastra ei cu modificările, butonul coș le aruncă.

#### O piesă nouă: un singur editor pentru orice fel

**Piesă nouă…** (la **Piese** în Bibliotecă, în **Studio → Piese** și în dialogul Piese) deschide fereastra Editorului de piese pe o piesă nouă: o cutie cu **W**, **D** și **H**, ca mai sus. Nu există șabloane din care să alegi și nimic de pregătit înainte: editorul are toate uneltele (schițe, corpuri, pași, panouri, forme libere, membri, parametri), orice ar fi piesa: o masă, un stâlp, o lampă sau o ușă. Proiectul nu are nimic din piesa nouă până nu apeși **Încarcă în proiect**, care o adaugă; după aceea, fiecare **Încarcă în proiect** actualizează aceeași piesă. O piesă de la care vrei să pornești e o piesă din bibliotecă: **Duplic-o**.

Ce este piesa alegi în **Parametri**, fără nimic selectat: **clasa IFC**, **tipul predefinit** (lista tipurilor clasei ei în IFC, **Niciunul** ca să-l lași deoparte) și, sub ele, **categoria**, care urmează clasa (Mobilier, Stâlpi, Uși…: după ea merg Vizibilitate / Grafică și stilurile de linie ale desenelor). Fiecare schimbare e un pas de anulare al piesei și ajunge la toate obiectele ei plasate când o încarci în proiect; exportul IFC scrie fiecare obiect cu acea clasă și acel tip predefinit.

![O piesă nouă în fereastra Editorului de piese: fără șablon, cu toate uneltele; fără nimic selectat, Parametri are clasa piesei](shots/parts-window-new.webp)

![Clasa piesei în Parametri: o ușă, o poartă, în categoria Uși; plasarea într-o gazdă vine într-o etapă ulterioară](shots/parts-window-class.webp)

O ușă sau o fereastră stă într-un perete, iar un lavoar sau o lampă atârnă adesea de unul: pentru aceste clase, Parametri spune că plasarea piesei într-o gazdă vine într-o etapă ulterioară. Deocamdată o astfel de piesă se plasează liber, unde o pui, și nu taie nimic. Ușile și ferestrele Lapin (uneltele **Ușă** și **Fereastră**) nu sunt piese și rămân cum sunt.

În ediția web și pentru un invitat al unei sesiuni partajate, **Piesă nouă…** face piesa în proiect și o deschide pe loc.

#### O piesă fără proiect

O piesă nu are nevoie de un proiect. Pe ecranul de start, **Deschide o piesă…** deschide un fișier `.lapinpart` (sau un `.lapinfamily` mai vechi) în fereastra Editorului de piese, iar **Piesă nouă** face una nouă acolo; și **Fișier → Deschide…** primește un fișier de piesă, iar pe desktop un dublu clic pe un `.lapinpart` în managerul de fișiere îl deschide în Lapin la fel. Ecranul de start, sau proiectul deschis în fereastra principală, rămâne cum e: o piesă nu înlocuiește niciodată proiectul.

![Ecranul de start: Deschide o piesă… și Piesă nouă, lângă butoanele proiectelor](shots/parts-start.webp)

În fereastră piesa se editează ca oricare alta, cu anularea și recuperarea ei. Bara are **Salvează**: scrie piesa înapoi în fișierul din care a venit (prima dată, pentru o piesă care nu are încă fișier, e **Salvează ca…** și întreabă unde; într-un browser fișierul se descarcă). **Ctrl+S** (Cmd+S) salvează și el fișierul, pentru o piesă care are unul; pentru o piesă deschisă dintr-un proiect rămâne **Salvează în bibliotecă**. **Salvează în bibliotecă** păstrează o copie în Bibliotecă, ca înainte.

![O piesă deschisă din fișierul ei, fără niciun proiect în spate: doar filele piesei, planurile ei de referință cu numele lor](shots/parts-window-file.webp)

Cât timp nu e deschis niciun proiect, **Încarcă în proiect** așteaptă: bara spune *Niciun proiect deschis*. Deschide sau începe un proiect în fereastra principală (butoanele ecranului de start, **Fișier → Deschide…**) și butonul se aprinde: încarcă piesa în acel proiect, unde e găsită după identitatea ei (o piesă redenumită între timp își actualizează tot obiectele plasate), altfel după nume, altfel ca piesă nouă, cu același raport și aceleași alegeri ca mai sus. O piesă deschisă dintr-un proiect și încărcată după ce s-a deschis altul merge la fel în cel nou. La închidere, o piesă cu schimbări nesalvate întreabă **Salvează** (sau **Salvează în bibliotecă**), **Renunță la el** sau **Renunță**, și **Încarcă în proiect** cât timp e deschis un proiect.

Panglica ferestrei are doar filele piesei: **Desen** și **Studio**, filele ale căror unelte fac membrii unei piese (**Arhitectură**, **Interior**, **Structură**), **Adnotări**, **Vedere** și **Gestionare**. Filele proiectului (**Teren**, **Instalații**, **Construcție**, **Randează**, oțel, lemn și armături) nu sunt acolo. Numele planurilor de referință din vederea 3D au aceeași mărime pe ecran la orice zoom.

În ediția web, un fișier de piesă deschis așa intră în proiect (unul nou, când nu e deschis niciunul) și se deschide pe loc, cum face acolo **Editează piesa**.

#### Vederi și planuri de referință

Fereastra piesei se deschide cu vederile unui editor de familii, listate în capul navigatorului: **Ref. Level** (planul nivelului piesei), **Front**, **Right**, **Back**, **Left** (fațade pe originea proprie a piesei) și **{3D}**. Fiecare arată **planurile de referință** ale piesei ca linii întrerupte cu numele lor: cele trei planuri ale originii (**Ref. Level**, **Center (Front/Back)**, **Center (Left/Right)**), care rămân pe loc, și planurile pe care le adaugi.

![Planurile de referință ale piesei în fațada Front: o cotă între două dintre ele etichetată W](shots/parts-window-planes.webp)

La **Planuri de referință** în navigator, **+ Plan** adaugă unul, paralel cu nivelul (xy), cu fața (xz) sau cu o latură (yz), la distanța pe care o scrii. Fiecare plan poate fi redenumit, mutat (distanța lui, măsurată de la planul originii sau de la alt plan paralel ales de tine), **blocat** (nu se mai mută) sau șters (nu cât timp o schiță sau un corp stă pe el). În vederi, un plan se alege, se trage, se fixează (blocat) și se redenumește ca orice plan de referință.

**Etichetează** (butonul cu etichetă) leagă cota de la planul de la care se măsoară până la plan de un parametru, ca în Revit: alege una dintre lungimile piesei sau scrie un nume nou și **Fă** (parametrul se face cu distanța de acum). De atunci planul stă unde îl pune parametrul, cota se desenează în vederi etichetată cu parametrul, iar schimbarea parametrului în **Parametri** mută planul și tot ce e schițat pe el. Un plan etichetat nu se mută de mână; **×** de lângă eticheta lui o scoate și lasă planul unde este.

O schiță nouă (**+ Schiță**) poate fi pusă pe unul dintre aceste planuri în loc de un plan al originii: e desenată pe plan și se mută odată cu el. Planurile unei piese merg cu ea în proiect și în fișierul ei `.lapinpart`; o piesă făcută înainte nu are niciunul și rămâne cum era.

#### Tipuri de familie și Flex

**Tipuri de familie…** din bara ferestrei deschide mărimile piesei una lângă alta, ca dialogul Family Types din Revit: un rând pentru fiecare parametru, o coloană pentru **Valori implicite** ale piesei și câte una pentru fiecare mărime. Celula unei mărimi ține valoarea pe care o dă ea; una goală ia valoarea implicită, arătată estompat. Rândul unei formule arată formula și, în fiecare coloană, valoarea la care ajunge pentru acea mărime: se citește, nu se scrie. Un parametru de tip (o singură valoare pentru toată piesa) se dă doar în coloana valorilor implicite. În capul unei mărimi, creionul o redenumește (sau un dublu clic pe nume), butonul de copiere o duplică (**Large 2**, cu aceleași valori), coșul o șterge; **Adaugă mărime** adaugă una goală. Fiecare schimbare e un pas de anulare al piesei, anulat cu Ctrl+Z în fereastră.

![Tipuri de familie: mărimile piesei pe coloane, coloana Test în stânga, rândul unei formule calculat pentru fiecare mărime](shots/parts-window-types.webp)

Coloana **Test** este **Flex** în fereastră: valorile cu care piesa e arătată acolo. Lista ei alege mărimea pe care o ia (sau valorile implicite), iar celulele ei primesc valori proprii; piesa se reconstruiește imediat în toate vederile. O valoare care nu dă o piesă e refuzată și spusă sub tabel, cu motivul motorului: o valoare în afara minimului sau maximului unui parametru, un corp care nu se mai construiește sau un plan de referință etichetat împins peste altul (*Cu aceste valori planul „Right” trece de „Left”…*). **Resetează** pune valorile de probă înapoi la valorile implicite ale piesei. Valorile de probă rămân în fereastră: nu sunt piesa, iar Încarcă în proiect nu le ia.

**Flex pe toate mărimile** construiește piesa o dată cu fiecare mărime, pe o copie, și marchează fiecare coloană **OK** sau **Nu se construiește**, listând-o pe fiecare care eșuează cu motivul ei; nimic nu se schimbă. O modificare a piesei care ar strica o mărime sau o piesă plasată e refuzată ca înainte, numind-o; o mărime care deja nu se construia (cum poate aduce un fișier) nu mai oprește celelalte modificări, așa că mărimile listate de Flex pe toate mărimile pot fi îndreptate pe rând.

![Flex pe toate mărimile: fiecare mărime marcată OK sau Nu se construiește, cea care eșuează listată cu motivul ei](shots/parts-window-flex-all.webp)

Mărimile merg cu piesa: **Salvează în bibliotecă** le păstrează în fișierul ei `.lapinpart`, iar **Încarcă în proiect** le pune în piesa din proiect, unde fiecare obiect plasat își păstrează mărimea pe care o numește.

### Uneltele

| Unealtă | Ce face |
|---|---|
| **Schiță** | O schiță pe un plan al originii piesei, cu o decalare opțională (o lungime sau `=formulă`). |
| **Extrudare**, **Revoluție**, **Măturare**, **Loft** | Un corp dintr-o schiță: pe o adâncime (sau în ambele sensuri), în jurul unei axe cu un unghi, de-a lungul unei schițe-traseu sau prin mai multe schițe. Fiecare are **Operație**: **Nou**, **Îmbină** (îl unește cu corpul dinainte sau cu cel ales), **Tăiere** (îl scade din ele) sau **Intersectează** (păstrează doar ce are în comun cu el). **Găuri din contururile interioare** face gaură din orice contur închis din interiorul celui al corpului, și din unul desenat mai târziu. Un corp poate avea **Material** propriu. |
| **Racordare**, **Teșire**, **Împinge/Trage**, **Coajă**, **Oglindește**, **Repetare** | Uneltele 3D ale Studio. În Editorul de piese ce fac ele e un **pas al piesei**, deci îl are fiecare obiect al piesei și urmează parametrii. |
| **Sferă**, **Tor** | Un corp rotund fără schiță: raza (la tor razele inelului și tubului și axa) și centrul, fiecare o lungime sau `=formulă`. Vezi [Corpuri rotunde](#corpuri-rotunde-sferă-și-tor). |
| **Panou dintr-o față**, **Panou vertical**, **Panou orizontal**, **Panou frontal** | Panouri făcute din fețele corpului director: vezi [Panouri dintr-un corp director](#panouri-dintr-un-corp-director). |

Adâncimea, unghiul și decalările primesc o valoare în unitatea proiectului sau o formulă a parametrilor, cu sau fără `=` în față (`=W / 2` și `W / 2` sunt același lucru); la fel colțurile unei piese scrise de mână sau dintr-un script.

**Aceleași comenzi ca în model.** EXTRUDE, REVOLVE, SWEEP și LOFT, scrise sau din fila Studio, cer în editorul de piese ce cer în model și fac un corp al piesei. Deschide o schiță a piesei, desenează profilul închis și rulează comanda: alege profilul, apoi scrie adâncimea (sau alege axa, traseul, celelalte schițe). Schița se termină singură și corpul se adaugă, într-un singur pas de anulare. Fără nicio schiță deschisă, comanda îți cere una dintre schițele piesei după nume (**S1**, **S2**…). Scrie **NEW**, **J** (**Join**, îmbină), **CUT** (tăiere) sau **INT** (**Intersect**, intersectează) la orice prompt ca să alegi operația; pornește ca Nou. O revoluție se poate roti în jurul axei proprii **U** sau **V** a schiței, o măturare poate merge de-a lungul altei schițe a piesei, iar un loft trece prin celelalte schițe ale piesei, în ordine. Booleenele fac la fel cu corpurile piesei: dă clic pe un corp în vederea 3D, apoi **SUBTRACT**, **UNION** sau **INTERSECT** (sau **BooleanDifference**, **BooleanUnion**, **BooleanIntersection**) îl face să taie, să se îmbine sau să se intersecteze cu corpul dinaintea lui, cum face un solid în model. Un corp are aceeași mărime oricum a fost făcut.

**Un singur corp din mai multe.** Un corp pe care îl intersectează un corp de după el (secțiunea unui stâlp răsucită într-un sens și în celălalt, cele două păstrate doar unde se suprapun) nu poate fi pur și simplu îmbinat cu cel dinaintea lui: intersecția l-ar tăia apoi și pe acela. **UNION** pe un asemenea corp adaugă în schimb un pas **Unește** al piesei, după ce sunt făcute toate corpurile, iar corpurile ies ca un singur corp închis; alte corpuri unite cu același intră în același pas. Un pas de unire numește corpurile pe care le unește, sau toate corpurile piesei când nu numește niciunul; primul numit își păstrează materialul.

![Editorul de piese: un profil desenat pe schița piesei, EXTRUDE pe linia de comandă cu cuvintele New/Join/Cut/Intersect](shots/parts-editor-commands.webp)

**Mai multe regiuni ale schiței.** O schiță poate ține liniile mai multor corpuri, ca în Inventor: o desenezi o dată, apoi faci fiecare corp din regiunile de care are nevoie. La primul prompt al lui EXTRUDE, REVOLVE, SWEEP sau LOFT scrie **RE** (**REgions**, regiuni) și dă clic în interiorul regiunilor: Shift sau Ctrl+clic adaugă una sau o scoate pe una deja aleasă, Ctrl+Shift+clic doar scoate, **U** scoate ultima, iar **C** le golește. Regiunile care se ating devin un singur contur; o regiune din interiorul alteia rămâne gol dacă nu o alegi și pe ea. Enter trece la adâncime (sau la axă și unghi, la traseu, la celelalte schițe ale loftului), unde **NEW**, **J**, **CUT**, **INT** sau **EACH** (**Câte un solid**: un corp pentru fiecare contur separat, la EXTRUDE și REVOLVE) aleg ce fac; o măturare și un loft iau regiunile alese, unite, ca profil; Îmbină, Tăietură și Intersectează lucrează pe corpul dinainte, ca celelalte corpuri ale piesei. Corpul își ține minte regiunile după liniile schiței din jurul lor, nu după contururi: schimbi o cotă a schiței și corpul o urmează. Când o schimbare lasă o regiune fără linii care să se închidă în jurul ei, corpul nu se construiește și Problemele piesei îl numesc, ca nimic să nu se schimbe fără să știi; alege-i din nou regiunile.

![Schița unei piese cu regiunile alese umplute, pe linia de comandă REgions al lui EXTRUDE](shots/part-regions-pick.webp)

### Navigatorul

![Navigatorul: origine, corpuri cu schițele lor, pași](shots/studio-part-tree.webp)

- **Origine**: cele trei planuri ale piesei, sus (xy), față (xz) și dreapta (yz). Du cursorul pe unul ca să-l vezi în 3D, sau dă clic ca să rămână afișat.
- **Corpuri**, în ordine, fiecare cu schița lui dedesubt. Butoanele unui corp îl schimbă (operație, adâncime, material, nume), îl mută mai devreme sau mai târziu ori îl scot. Un corp făcut doar când se îndeplinește o condiție o arată (*făcut când HasShelf*) și e cenușiu cât timp e oprit. Un clic pe o schiță o redeschide; lângă ea sunt decalarea, redenumirea și eliminarea. Dă clic pe numele unui corp, sau pe corpul însuși în vederea 3D, ca să-l selectezi singur: se luminează în vedere și rândul lui e marcat; un clic din nou te întoarce la piesa întreagă. (Într-un plan sau o secțiune piesa e un singur desen: corpurile se aleg în 3D sau în browser.)
- **Pași**: ce au făcut uneltele 3D. Poți opri sau porni un pas, îl muți sau îl scoți; numerele lui se editează în rândul lui.
- **Elemente**: ce ține piesa (mai jos).

## Parametri

![Parametri: grupe, o valoare, un parametru derivat cu formula lui](shots/studio-part-params.webp)

Fiecare rând are un **Nume** (eticheta și, lângă ea, cheia folosită în formule), o **Valoare** și o **Formulă**.

- **Valoarea** este valoarea proprie a piesei, de la care pornește fiecare obiect. Scrie un număr (o lungime în unitatea proiectului, sau cu unitate: `1600`, `1.6m`).
- **Formula** face parametrul **derivat**: scrie o formulă a celorlalți parametri (`W / 2`) și valoarea se calculează la fiecare cerere, niciodată stocată. Golește formula ca s-o iei.
- `Slot = 400` scris în cota unei schițe face parametrul și leagă cota de el, ca în pașii de mai sus.
- Meniul **⋯** al rândului deschide restul: **Instanță** (fiecare obiect poate avea valoarea lui) sau tip (valoarea piesei pentru toate), **Publicat** (apare în Proprietățile obiectului în model), **Măsurat ca** (mai jos), cheia, eticheta, descrierea, grupa, minimul și maximul, felul și unitatea, **Mută în sus**, **Mută în jos** și **Șterge**. Motorul refuză **Șterge** cât timp o formulă sau o cotă mai folosește parametrul și spune unde.
- **+ Parametru** adaugă unul de felul ales alături: lungime, număr, unghi, da/nu, text sau număr întreg. **Clasa IFC** de deasupra rândurilor este ce e piesa în IFC, cu **tipul predefinit** și **categoria** ei (vezi [O piesă nouă](#o-piesa-noua-un-singur-editor-pentru-orice-fel)); schimbate, ajung la obiectele deja plasate. O piesă plasată cu o clasă (o fereastră, de exemplu) e acea clasă peste tot: în tabele și filtre, în seturile de proprietăți standard pe care le oferă (Pset_WindowCommon), în listele asistentului și ale conexiunii MCP și în exportul IFC. O piesă plasată se desenează ca copii ale unui singur corp, așa că ordinea de tăiere o lasă întreagă: un perete, un stâlp, un planșeu sau o piesă cu clasa de acoperiș care stă în ea nu o taie, iar fiecare copie rămâne același corp (doar un tăietor sau un gol al ei îi iau ceva). Ca elementele cu prioritate mai mare să o taie, bifează **Tăiat de elementele cu prioritate mai mare** în proprietățile unei copii, **Copii tăiate de elementele cu prioritate mai mare** la tipul piesei sau **Taie piesele plasate** în **Gestionare → Setările proiectului… → Ordinea de tăiere** pentru toate piesele; contează întâi setarea copiei, apoi a tipului, apoi a proiectului. Un proiect făcut înainte își păstrează piesele tăiate, cum le desena, cu **Taie piesele plasate** bifat. O copie tăiată astfel e un corp aparte, spune în proprietățile ei ce elemente au tăiat-o și rămâne închisă: o tăiere care ar lăsa-o deschisă nu se face și îți spune asta. O piesă plasată într-un gol de perete nu e tăiată de perete nici atunci: golul e gol, așa că doar peretele din jurul lui taie ce atinge. Una pe care ordinea de tăiere o taie cu totul îți spune asta în proprietățile ei.

**Valorile unui obiect** nu se editează aici: selectează obiectul în model și setează-le în Proprietăți (secțiunea următoare). Când obiectul editat are o valoare proprie, rândul spune *here* și valoarea, cu un × ca s-o lase să urmeze din nou piesa.

### Mărimi

O **mărime** este un set cu nume de valori (tipurile de familie din Revit, rândurile iPart din Inventor). Deasupra rândurilor, **Mărime** alege ce arată și ce editează coloana Valoare: **Valori implicite** (valorile proprii ale piesei) sau o mărime, ale cărei valori le editează atunci coloana. **+** adaugă o mărime, pornind de la valorile curente, iar creionul și coșul o redenumesc și o șterg. Butonul de tabel arată valorile tuturor mărimilor alăturat, ca să le editezi acolo. Un obiect plasat își alege mărimea cu selectorul **Mărime** din Proprietăți (și din bară la plasare); ia valorile ei, iar valorile proprii le acoperă pe ale mărimii.

## Flex

**Flex** (comutatorul de sus din Parametri) te lasă să încerci valori fără să schimbi piesa. Cât timp e pornit, schimbarea unei valori cere motorului doar o **previzualizare**: piesa cu acele valori se desenează ca o **fantomă** punctată peste piesă în 3D, iar **volumul** ei apare sub tabel. O valoare care nu dă o piesă (o adâncime nepozitivă, o formulă care eșuează) arată motivul motorului în locul fantomei.

**Păstrează** face din valorile încercate noile valori implicite ale piesei, într-un singur pas de anulare. **Pune înapoi** le uită; oprirea Flex-ului face la fel.

![Flex: lățimea schimbată la 2 m, fantoma punctată peste masă, volumul sub tabel](shots/studio-part-flex.webp)

## În model: parametrii publicați

În model, Proprietățile unei piese plasate arată **doar parametrii ei publicați**. Un parametru de instanță e un câmp de editat pentru acest obiect (un câmp gol e valoarea piesei); unul de tip e doar de citit, cu insigna *type*; unul derivat e doar de citit, cu insigna *formula* și formula la trecerea cursorului. **Editează piesa** și **Editare pe loc (Tab)**, în secțiunea **Piesă** din capul Proprietăților, intră în editor, unde se pregătește restul. Cu mai multe obiecte ale unei piese selectate, o valoare se setează pe toate. Dacă piesa are mărimi, un selector **Mărime** de acolo o alege pentru obiect.

## Valorile piesei în extrase, filtre și deviz

**Parametrii publicați** ai unei piese puse, și cei derivați, sunt câmpuri ale elementului, numite după cheile lor: coloana **L** a unui extras de câmpuri listează lungimea fiecărei piese puse, **N** numărul ei derivat de stâlpi, o coloană-formulă `= L * N` le calculează, regula unui filtru *L este mai mare decât 10* le ia pe cele mai lungi, iar o etichetă sau un text viu scrie `{L}` (în unitatea proiectului). Se calculează la fiecare cerere din piesă și din valorile proprii ale obiectului, așa că un extras urmărește pe loc o valoare schimbată; nimic nu se păstrează pe element. În alegătorul de câmpuri sunt la **Parametrii lui**, în setul `Lapin_PartParameters` (`Lapin_PartParameters.L` îl numește când alt câmp are același nume). Un parametru nepublicat nu e câmp.

Un parametru marcat la **Măsurat ca** în meniul rândului este și o **cantitate** a piesei puse, în setul propriu Lapin `Lapin_PartQuantities` (`Lapin_PartQuantities.L` într-un extras, la cantități în alegătorul de câmpuri). Articolele de deviz de pe piesă (**Execuție → Atribuie articole…**; piesa e un tip ca oricare altul) o citesc întâi: o piesă de gard al cărei **L** e marcat Lungime, prețuită de un articol pe metru, costă 20 m pentru un gard cu L = 20 m, nu după volumul lui; un număr întreg **N** marcat Număr, prețuit pe bucată, dă N bucăți pe piesă pusă. Un articol după o măsură pe care piesa n-a marcat-o citește corpul piesei, ca înainte (volumul, suprafața). Exportul IFC scrie parametrii marcați ca setul de cantități `Lapin_PartQuantities` al elementului, lângă cantitățile lui de bază.

## Piesele din Bibliotecă

Fila **Bibliotecă** a browserului (se numea Catalog) listează piesele sub chip-ul **Piese**, fiecare ca o cartelă cu o imagine mică a piesei.

![Piesele din Bibliotecă: piesele proiectului ca cartele](shots/parts-library.webp)

- **Piesă nouă…** face una și o deschide în fereastra Editorului de piese; **Nouă pe loc** o deschide aici, în vizualizarea proiectului.
- Pe o cartelă: **Plasează** (și un clic pe cartelă) o pune în mână ca s-o plasezi, **Editează piesa** o editează în fereastra Editorului de piese, **Duplică** face o copie de schimbat, iar **Salvează în bibliotecă** o păstrează pe acest calculator ca fișier `.lapinpart`. **Șterge** scoate piesa din proiect; o piesă folosită (obiecte din ea sau un tip de aparat desenat cu ea) cere o altă piesă care să-i ia locul, iar obiectele ei își păstrează id-urile. **Curăță nefolosite**, lângă **Piesă nouă**, șterge dintr-odată fiecare piesă pe care nu o folosește nimic. Fiecare e un singur pas de anulare.
- Sub **Din biblioteci**, piesele păstrate (și cele din folderele firmei și din extensii) au aceeași imagine și un buton **Plasează**: piesa e adăugată în proiect și pusă imediat în mână.

O piesă pe care n-a plasat-o nimeni se editează pe un **obiect temporar**, care dispare când se închide editorul; piesa rămâne.

## Fibra lemnului, tipul piesei și lista de piese

Corpurile unei piese sunt **plăcile** ei când faci mobilier: lateralele, fundul, capacul și spatele unui corp. Fiecare placă are o **fibră** și un **tip de piesă**, iar lista de piese le numără.

- **Fibra lemnului**: încotro merge fibra pe placă. **În lungul laturii celei mai lungi** e ce are orice placă până pui altceva. **Vertical** merge în sus pe o placă în picioare și din față în spate pe una culcată (un raft, un blat); **Orizontal** merge de-a curmezișul unei plăci în picioare și de-a lungul corpului pe una culcată; o **Direcție desenată** e formată din trei numere în axele proprii ale piesei (x, y, z), așezată pe fața fiecărei plăci.
- **Tipul piesei**: un cuvânt pentru ce e placa (Lateral, Raft, Spate, Ușă, Front de sertar…). Lapin sugerează câteva; orice cuvânt al tău rămâne.

Le pui pentru o placă în Editorul de piese: formularul corpului are **Fibra lemnului** și **Tipul piesei**, așa că orice copie plasată a piesei le are. Le pui pentru o piesă plasată (sau pentru orice solid Studio) în secțiunea ei **Placă** din Proprietăți: fibra de acolo e pentru toate plăcile ei și are întâietate față de a piesei. Secțiunea listează și plăcile așa cum le măsoară Lapin, lungimea în lungul fibrei × lățimea × grosimea. O placă cu fibra dată își arată textura materialului așezată în lungul ei în 3D; una fără se desenează ca întotdeauna.

![Secțiunea Placă a unui corp de dulap: fibra verticală, tipul piesei, cele cinci plăci măsurate](shots/woodworking-board.webp)

### Rotește fibra: întoarce fibra unei plăci cu un clic

**Studio → Piese → Rotește fibra** (și **Interior → Plăci → Rotește fibra**, sau scrie **GRAIN** în linia de comandă) rotește fibra unei plăci cu 90° dintr-un clic:

1. Pornește unealta și treci peste o placă în vederea 3D. Fața ei se luminează, cu o săgeată de-a lungul fibrei de acum, iar lângă cursor scrie ce face un clic din ea (*Left side: Longest side → Horizontal*, numele plăcii și fibrele așa cum le scrie lista de piese).
2. Dă clic. Fibra se rotește cu un sfert: **Vertical** devine **Orizontal** și invers; **În lungul laturii celei mai lungi** devine direcția de-a curmezișul ei; o direcție desenată se rotește în unghi drept pe fața plăcii. Textura din 3D urmează imediat, iar lista de piese măsoară noua lungime și lățime a plăcii data viitoare când o vezi.
3. Dă clic pe alte plăci sau din nou pe aceeași. Fiecare clic este un pas de anulare. **Esc** iese din unealtă.

Pe o piesă plasată cu mai multe plăci (un corp, un kit) se rotește doar placa pe care dai clic: celelalte își păstrează fibra. Ca să rotești multe plăci deodată, selectează-le întâi și dă clic pe una dintre ele, sau selectează-le și scrie **GRAIN**: se rotește fiecare placă a fiecărei piese selectate. O fibră aleasă în secțiunea **Placă** o pune iar pentru toată piesa și înlocuiește rotirile făcute placă cu placă.

![Rotește fibra peste lateralul unui corp: săgeata fibrei și ce face un clic din ea](shots/rotate-grain-hover.webp)

![Secțiunea Placă după un clic: lateralul stâng are 560 lungime, fibra de-a curmezișul](shots/rotate-grain-board.webp)

**Studio → Piese → Listă de piese** (și **Interior → Listă de piese**) face un extras cu fiecare placă a pieselor plasate și a solidelor Studio care sunt mobilier sau au o fibră ori un tip de piesă al lor: ansamblul (grupul în care stă), piesa, placa, tipul piesei, materialul, lungimea în lungul fibrei, lățimea și grosimea în milimetri, fibra și câte sunt. Plăcile egale sunt un singur rând cu numărul lor, ca în lista de debitare a mobilierului. Dimensiunile sunt măsurate pe fiecare placă așa cum e construită, așa că un panou mai gros sau o placă tăiată de un decupaj apare cu dimensiunea ei reală. Îl exporți în CSV sau XLSX ca pe orice extras.

![Lista de piese: două corpuri, unul cu panouri mai groase, plăcile lor grupate](shots/woodworking-part-list.webp)

Ca să trimiți plăcile la un program CNC, exportă-le ca STEP după proprietăți: vezi [STEP după proprietăți](import-export.md#step-dupa-proprietati).

## Panouri dintr-un corp director

Mobilierul se face mai repede în jurul unui volum decât placă cu placă. Un **corp director** este acel volum: o referință în jurul căreia se construiește piesa, niciodată un corp al piesei. Nu are material, volum, cantități, IFC și nu intră în lista de piese; se desenează ca un contur albastru (albastru și cât timp piesa e selectată), cu un **triunghi pe fața din față, cu vârful în sus**, ca să vezi mereu care e fața (−Y al piesei) și unde e sus. Cutia unei piese noi este corpul ei director; ca să faci din orice corp unul, sau ca să faci din nou cutia un solid, schimbă-i **Operația** în **Corp director (referință)** sau înapoi în **Nou**.

![O piesă de corp nouă în Editorul de piese: cutia ei directoare în albastru, triunghiul pe față](shots/studio-panels-driving.webp)

Din fețele lui se fac **panourile**. Uneltele de panouri sunt la capătul uneltelor Editorului de piese (și în **Studio → Piese → Panouri**):

| Unealtă | Ce apeși, apoi ce stabilești |
|---|---|
| **Panou dintr-o față** | Orice față a corpului director. Panoul se previzualizează ca un contur punctat pe ea; trage sau scrie **grosimea**: pozitivă merge spre interior, negativă stă în afara feței. **Centrat** din eticheta de lângă cursor îl centrează pe față. |
| **Panou vertical** | Fața stângă sau dreaptă a corpului director. Planul intră dinspre ea cât tragi; scrie **decalajul** (`300`) și apasă Enter: acolo stă un perete despărțitor. |
| **Panou orizontal** | Fața de jos sau de sus: un raft, decalajul în sus sau în jos de la ea. |
| **Panou frontal** | Fața din față sau din spate: un spate sau un front retras. |

Apeși prin conturul albastru: Lapin găsește fața corpului director de sub cursor, chiar și în spatele panourilor deja făcute. Panourile verticale, orizontale și frontale au 18 mm grosime, sau cât parametrul **T** (sau **Thickness**) al piesei, când îl are.

Un panou **se oprește la panourile făcute înaintea lui** pe care le întâlnește: fă întâi lateralele, apoi fundul și capacul intră între ele, iar spatele între toate patru. Asta e îmbinarea de la colț, cap la cap, cu panoul de dinainte trecând mai departe.

![Un corp îmbrăcat cu laterale, fund, capac, un spate retras cu 10 mm și un perete despărțitor](shots/studio-panels-carcass.webp)

Schimbă un panou cu creionul de pe rândul lui din navigator:

- **Grosime** și cum **Stă**: în interiorul feței, centrat pe ea sau în afara ei (o ușă).
- **Decalaj**: cât de în interior față de fața lui stă (`10 mm` pentru un spate retras; negativ iese în afară).
- **Se oprește la**: panourile în care se îmbină cap la cap. Ca să întorci o îmbinare, debifează lateralul aici și bifează acest panou în formularul lateralului. La orice unghi capătul stă pe fața celuilalt panou pe toată grosimea, iar panoul care trece mai departe închide colțul, și la un colț înclinat sau interior (concav).
- **Pe gerung cu**: panourile cu care se îmbină pe gerung: amândouă se taie pe planul de la jumătatea dintre ele, la orice unghi și cu grosimi diferite. Bifa pune gerungul pe ambele panouri odată (un singur pas de anulare) și scoate îmbinarea lor cap la cap.
- **Margini retrase**: stânga, dreapta, față, spate, jos, sus, fiecare o lungime sau `=formulă` (un raft retras `20 mm` de la față).
- **Activă**: oprit, panoul nu intră în piesă, în listele ei și în IFC; **Făcut când** primește o formulă a parametrilor (`HasShelf`), ca o singură piesă să poată fi corp de dulap sau cutie de sertar.
- **Fibra de-a lungul**: muchia panoului de-a lungul căreia merge fibra (latura din stânga, din dreapta, din față, din spate, de jos sau de sus). Rămâne pe acea muchie când se schimbă mărimile piesei, textura lemnului o urmează, iar lista de piese măsoară lungimea panoului de-a lungul ei. În coloana **Fibra lemnului** a listei de piese panoul apare *În lungul laturii de jos* (sau a laturii pe care ai ales-o). Gol: fibra cum e setată la orice placă (Rotește fibra, secțiunea **Placă**).
- **Material** și numele. Tipul piesei se pune ca la orice placă.

**Fibra panoului** (lângă uneltele de panouri) alege muchia fibrei în 3D: treci peste un panou al unei piese așezate, o săgeată groasă, chihlimbarie, cu margine închisă, merge de-a lungul muchiei celei mai apropiate de cursor, desenată peste tot, ca să se vadă pe orice culoare a panoului; dă clic ca fibra să meargă de-a lungul ei. Fiecare clic e un pas de anulare; **Esc** iese din unealtă.

![Formularul unui panou: grosimea, decalajul, panourile la care se oprește și marginile retrase](shots/studio-panels-form.webp)

Orice număr poate fi o formulă și fiecare panou se calculează din nou din corpul director, așa că schimbarea lui **W**, **D** sau **H** (sau a valorilor unei copii puse în model) mută toate panourile odată cu el. Dacă fața din care s-a făcut un panou nu mai există (conturul director a pierdut o latură), restul piesei se construiește și panoul e numit la problemele piesei: alege-i altă față sau șterge-l. Un corp director din care s-au făcut panouri nu se poate șterge; oprește-l sau șterge întâi panourile. Panourile sunt plăci adevărate: au material, IFC, cantități, fibră și intră în lista de piese.

## Constrânge piesa: schițele proprii ale piesei

O piesă ale cărei corpuri sunt scrise ca colțuri (`[W, D]`, `[W - L, L]`…) poate deveni o piesă cu **schițe proprii**. În navigator apasă **Constrânge piesa**, sub Corpuri. Conturul fiecărui corp devine o schiță pe planul lui, fiecare colț ținut de cote orizontale și verticale care poartă aceleași formule, așa că piesa își păstrează exact forma și volumul. Navigatorul listează apoi schițele, cu cât de libere sunt, iar butonul dispare. Este un singur pas de anulare.

![Navigatorul după Constrânge piesa: schițele piesei, fiecare complet constrânsă](shots/studio-part-constrained.webp)

## Editarea schiței unei piese

Apasă o schiță a piesei în navigator. Schița se deschide pe **aceeași planșetă de schiță ca orice altă schiță din Lapin** (desenul pe un plan, Editează schița unei plăci, schița pe o față):

- camera 3D se întoarce lin să privească drept spre planul schiței și revine unde era când ieși;
- restul piesei rămâne estompat în spate, iar schița e desenată pe planul ei: formele colorate după cât de libere sunt (albastru libere, închis complet fixate, roșu în conflict), glifele constrângerilor și cotele;
- bara de la baza vederii, pe un singur rând peste promptul uneltei, spune câte **grade de libertate** mai are schița și ține uneltele din Desen, **Termină schița** și **Renunță**; ce nu încape în rând (uneltele de constrângere, numele schiței, **Deschide în 2D**) e sub butonul ei **⋯**;
- schița e a **piesei**, așa că toate obiectele ei urmează când termini. E arătată cum o păstrează piesa, cu valorile **implicite**: când obiectul are valori proprii (o lățime de 1600 unde implicit e 1200), o notă spune *Editezi piesa: valorile arătate sunt cele implicite*, iar conturul propriu al obiectului e desenat estompat în spate.

![Schița unei piese pe planșeta de schiță: camera drept spre plan, formele, glifele și bara](shots/studio-part-sketch.webp)

- **Desenezi și modifici** cu comenzile din Desen, din bară, din fila Desen sau scrise în linia de comandă: **Linie**, **Polilinie**, **Spline**, **Dreptunghi**, **Cerc**, **Arc**, **Elipsă**, **Paralelă**, **Taie**, **Prelungește**, **Racordare**, **Teșire**, **Șterge**, plus Mută, Copiază, Rotește, Oglindește. Atragerile, urmărirea și lungimile scrise merg ca pe un plan. Un punct pus pe unul existent rămâne **coincident** cu el (ține Ctrl la clic ca să-l pui liber), laturile unui dreptunghi rămân orizontale și verticale. Fiecare comandă e un pas de anulare. Schița unei piese ia linii, polilinii, spline-uri, cercuri, arce și elipse: o hașură, un text sau o linie ajutătoare e refuzată la terminare.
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

**Editarea.** Deschide editorul de piese (**Editează piesa** sau, pe loc, **Tab**) și elementele pot fi alese și editate acolo, cu orice comandă: schimbi grosimea peretelui, îl muți, îi dai un tip. Schimbarea se scrie înapoi în piesă și ajunge în fiecare piesă plasată. În afara editorului, un clic pe un element al unei piese alege piesa; proprietățile lui spun ce piesă îl ține, cu **Editează piesa**.

**Elementele în navigator.** Navigatorul are o secțiune **Elemente** care listează fiecare element cu clasa lui. **Selectează** îl alege, iar **Eliberează** îl lasă liber: rămâne în acest obiect ca element obișnuit și dispare din celelalte obiecte.

**Comenzi (drives).** Un atribut al unui element poate urma o formulă din parametrii piesei: alege atributul (de pildă `length` sau `height` la un perete), scrie formula (`W`, `H / 2`) și apasă **Set**; butonul coș de gunoi o oprește. Cu `length = W`, peretele are lungimea cât lățimea băncii, în fiecare obiect, oricare ar fi lățimea. O valoare comandată urmează formula ei.

![Navigatorul: peretele sub Elemente, lungimea lui comandată de W](shots/part-members-tree.webp)

**Ce se mișcă odată cu piesa.** Mutarea, rotirea, oglindirea, copierea și ștergerea unui obiect al piesei îi iau elementele cu el. O piesă doar din elemente nu are nevoie de corp propriu.

**În IFC.** Elementele se scriu ca propriile clase (un IfcWall rămâne IfcWall). Fiecare e parte a piesei plasate printr-o relație de agregare (`IfcRelAggregates`), iar o piesă doar din elemente se scrie ca `IfcElementAssembly`. Cantitățile se numără o singură dată, pe elemente, nu din nou pe piesă.

**Limite.** Îmbinările cu pereți din afara piesei nu se păstrează când piesa se reconstruiește. Nu se pot adăuga un element venit dintr-un fișier, un solid Studio, o deschidere dintr-un perete (alege peretele, care o aduce) sau o piesă plasată.

## Salvează ca piesă și explodează piesa

Nu trebuie să începi în editorul de piese. Modelezi pe loc, cu solide, schițe și elemente, apoi **salvezi ce ai făcut ca piesă**: o consolă desenată dintr-o placă, un montant și o gaură devine o singură piesă plasată, pe care o poți plasa din nou, o schimbi prin parametri și o treci în extrase.

1. Selectează ce alcătuiește piesa: solide Studio (cu boolenele vii care le taie), schițe închise și elemente native.
2. Apasă **Studio → Piese → Salvează ca piesă**, alege **Salvează ca piesă…** din meniul clic-dreapta sau scrie **SAVEPART** (cuvântul Rhino: **Block**).
3. Lapin cere **originea** piesei: dă clic pe un punct sau apasă <kbd>Enter</kbd> pentru colțul cel mai de jos al selecției, la cota nivelului ei. Axele piesei sunt cele ale modelului.
4. Dialogul **Salvează ca piesă** cere **numele** și **clasa IFC** (cea a primului solid) și enumeră tot ce e selectat, cu ce devine fiecare. **Păstrează originalele** le lasă unde sunt și așază piesa peste ele. Apasă **Salvează ca piesă**.

![Dialogul Salvează ca piesă: numele Bracket, clasa lui și o placă, un montant, o tăietură și o gaură enumerate cu ce devine fiecare](shots/save-as-part-dialog.webp)

O singură piesă plasată stă acolo unde era selecția și rămâne selectată. Tot pasul este **un singur pas de anulare**.

![Consola ca piesă plasată: un singur obiect în model, selectat](shots/save-as-part-3d.webp)

**Ce devine ce.**

- Un **solid Studio** devine un **corp** al piesei. O extrudare sau o revoluție își păstrează rețeta: schița ei se copiază în piesă împreună cu constrângerile, cu adâncimea sau unghiul și cu pașii (racordări, coji); un paralelipiped și un cilindru devin schița extrudată care sunt. Lapin păstrează rețeta doar dacă piesa iese cu volumul solidului, la 1 mm³. O **booleană vie** devine **Join**, **Cut** sau **Intersect** al piesei, asupra corpului pe care acționa.
- O **schiță închisă** cu rolul **Hole** (gaură) devine un corp care taie. Orice altă schiță închisă devine un corp împins pe 0,5 m.
- Un **element nativ** (un perete, o placă, o piesă de mobilier) devine **membru** al piesei, ca la Adaugă la piesă; o ușă sau o fereastră vine cu peretele ei. Cotele și textele rămân pe dinafară.
- Orice alt solid (o plasă, un SubD, un sweep, un loft, o sferă, un solid schițat pe un plan înclinat) se păstrează ca **corp fix** din triunghiurile lui: își păstrează forma, dar nu îl conduce niciun parametru. Lapin le numește la sfârșit.

**GlobalId.** Piesa plasată ia **GlobalId-ul primului solid** (cel pe care celelalte îl taie sau i se alătură), deci rămâne același obiect pentru extrase și IFC. Membrii și-l păstrează pe al lor. Celelalte solide dispar, ca formele unite prin Add. Cu **Păstrează originalele**, piesa primește unul nou.

**Refuzat, cu numele elementului.** O piesă plasată (deschide-o în editorul de piese), un element de pe alt nivel decât restul, o booleană cu ceva neselectat, o schiță deschisă, o ușă fără peretele ei: Lapin spune care și nu schimbă nimic.

**Piesă din schiță** și **Adaugă la piesă** rămân, pentru obișnuință și scripturi: pe panglică stau sub săgeata lui **Salvează ca piesă**, iar **Piesă din schiță** e în continuare și în fila Desen.

### Explodează piesa

**Studio → Piese → Explodează piesa** (sau **EXPLODEPART**, cuvântul Rhino **ExplodeBlock**, sau <kbd>EXPLODE</kbd> când sunt selectate doar piese plasate) dă piesa înapoi ca lucruri obișnuite: corpurile ei devin **solide Studio**, cu schițele pe planurile de referință unde le avea piesa, iar membrii ei devin elemente obișnuite. Piesa rămâne în proiect (**Studio → Piese…**), gata de plasat din nou. Este **un singur pas de anulare**.

![Piesa explodată: placa, montantul, tăietura și gaura sunt din nou solide, fiecare selectat](shots/save-as-part-exploded.webp)

## Piese care urmează liniile unui plan

**Desen → Piesă → Piese din regiuni** (sau **MPR**) face piese din regiunile liniilor unui plan și le ține legate de acele linii, cum face *Make Components* din Inventor pornind de la o schiță schelet. Desenează o dată așezarea pe un plan (un blat împărțit în plăcile lui, o placă în ochiurile ei), rulează comanda și dă clic în interiorul regiunilor, după aceeași regulă ca la Push/Pull: Shift sau Ctrl+clic adaugă una sau o scoate pe una deja aleasă, Ctrl+Shift+clic doar scoate, **U** scoate ultima, **C** le golește; **G** începe un grup nou. Enter trece la adâncime, unde alegi ce fac:

- **EACH** (implicit): o piesă pentru fiecare contur separat (regiunile care se ating devin una);
- **ONE**: o singură piesă, cu un corp pentru fiecare contur;
- **GROUPS**: o piesă pentru fiecare grup adunat cu **G**;
- **INTO**: cu o piesă plasată selectată, regiunile devin corpuri noi ale ei.

**PUB** (**PUBlish**) face din cotele de comandă ale planului parametrii pieselor (**D1**, **D2**…, pe care îi poți redenumi în editorul de piese), citiți din plan, așa că o adâncime scrisă `=D1 / 4` urmează și ea o cotă.

Fiecare piesă nouă se plasează acolo unde îi sunt regiunile. Muți o linie a planului sau îi schimbi o cotă, și fiecare piesă legată se reconstruiește în același pas de anulare, rămânând aceleași piese cu aceleași id-uri (extrasele, etichetele și legăturile le găsesc mai departe). Când o schimbare lasă o regiune a unei piese fără linii care să se închidă în jurul ei, piesa o spune în Problemele ei: selecteaz-o și rulează **Alege din nou regiunile** (**REPICK**) ca să-i alegi din nou regiunile. **Dezleagă de schița principală** dezleagă o piesă: de atunci schița ei e a ei, ca la una făcută cu **Piesă din schiță**.

![Trei piese făcute din regiunile unui singur plan; o linie mutată, toate trei o urmează](shots/parts-from-regions.webp)

## Modelare sculpturală și ieșire CNC

**Editorul de piese** include grupul de unelte **Sculptural & CNC** pentru piese ornamentale și pregătite pentru frezare CNC:

- **Braid (Împletitură)**: generează funii răsucite, împletituri plate sau țesături tubulare cu `N` fire de-a lungul oricărei curbe 3D sau schițe, cu pas, amplitudine, profil și sens (S/Z) comandate prin formule. **Laturile tubului** stabilește câte laturi are un fir rotund: lăsat gol, decide regula unică a curbelor din Lapin (24 pentru un șnur subțire), ca până acum; un număr mai mic (de pildă 8) face o funie lungă, în jurul unei clădiri întregi, de trei ori mai ușoară, unul mai mare face un șnur scurt mai rotund. Orice împletitură iese un singur solid închis, oricât de lung ar fi drumul ei, și își păstrează valurile netede cu 16 inele pe pas; doar una foarte lungă (peste vreo 500 de pași cu laturile regulii) e ținută la o limită, pe care mai puține laturi ale tubului o ridică.
- **Carve (Crestare)**: mătură un profil de freză (V-bit, ball-nose, freză dreaptă sau daltă/gouge) cu adâncime variabilă (*ramp-in / ramp-out*) pentru caneluri și ornamente, plus degajări *dogbone / T-bone* pentru colțuri interioare 2.5D.
- **Relief (Basorelief)**: transformă orice imagine PNG heightmap (8-bit sau 16-bit) într-un basorelief plan sau cilindric etanș (*watertight*), cu estompare pe margini și netezire. Dacă este instalată o extensie de estimare a adâncimii (`@lapin/sdk` `addDepthProvider`), butonul **Generate depth map** generează harta de adâncime local dintr-o fotografie.
- **Deform** (`Bend`, `Twist`, `Taper`) și **Flow** (`Flow along curve`): deformează sau înfășoară orice corp sculptural pe o curbă păstrând etanșeitatea.
- **Trace**: extrage contururi închise dintr-o imagine PNG de referință direct într-o schiță editabilă a piesei.
- **CNC**: verifică subtăierile pe 3 axe (`-Z`), colțurile interioare prea strânse față de diametrul frezei, pereții subțiri și pierderea de material; exportă **STL binar**, **3MF** (milimetri, Z-up, origine `G54`) și **heightmap PNG 16-bit**; împarte piesele mari în **plăci pe dimensiunea mesei CNC cu găuri de dibluri** sau le **feliază** în straturi 2.5D exportate ca **DXF**.

## Șiruri de lumini

Un șir de becuri pe streașină, ghirlande pe un gard, o instalație în jurul unui brad: selectează o piesă așezată (un bec făcut cu **Sferă**), apoi **Studio → Modifică → Multiplicări ▾ → Șir de lumini**.

![O instalație în spirală pe un brad și un șir în ghirlande de-a lungul unui gard, cu cablul lui](shots/light-strings-3d.webp)

![Dialogul Șir de lumini](shots/light-strings-dialog.webp)

- **Linie**: **Puncte alese într-un plan** (la **Înălțimea punctelor** deasupra nivelului piesei; Enter le încheie), **De-a lungul unei linii alese într-un plan** (o linie, o polilinie, un arc, un perete sau un traseu 3D: înălțimile traseului 3D se păstrează, deci un șir urcă pe un fronton) sau **O spirală în jurul unei axe verticale** (centrul, **Înălțimea de jos**, **Înălțimea spiralei**, numărul de ture și o **Raza la bază** și **la vârf**: un con, pentru un brad).
- **Copii date de** **Pasul lor** (măsurat de-a lungul șirului) sau **Numărul lor** (împărțite de la un capăt la altul).
- **Săgeata dintre puncte**: cât atârnă șirul la mijlocul fiecărei deschideri, ca un cablu real (**Un lănțișor**) sau ca o parabolă. **Cârlige la fiecare** îl agață de mai multe puncte pe fiecare porțiune dreaptă: ghirlandele unui gard între stâlpi.
- **Raza cablului**: un cablu subțire și închis de-a lungul șirului, refăcut odată cu el (0: fără).

Șirul e un singur pas de anulare și rămâne o singură aranjare: becul selectat e prima lui copie, iar toate copiile sunt aceeași piesă, desenate ca instanțe ale unui singur corp oricâte ar fi. Îl schimbi în **Proprietăți → Repetare** sau muți traseul pe care îl urmează: copiile merg în noile locuri și își păstrează identitatea (și GlobalId-urile în IFC). Mai multe piese care alternează pe un șir (roșu, auriu, verde, albastru) se fac dintr-un script, cu `typeIds`.

## Mai departe

Pagina Studio spune cum modelezi solide, iar pagina Familii cum funcționează managerul de piese, plasarea și Fă piesă din schiță. Schițele dintr-o piesă se țin cu **constrângeri** și cote: vezi [Constrângerile schiței](sketch-constraints.md).
