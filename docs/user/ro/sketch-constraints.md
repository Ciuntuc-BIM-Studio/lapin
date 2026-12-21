---
title: Constrângerile schiței
order: 88
summary: Ține împreună formele unei schițe cu constrângeri (orizontală, tangentă, egală, fixă…) și cote, vezi cât de liberă mai este și lasă o cotă schimbată să miște solidul construit din ea.
---

## Ce sunt constrângerile

O schiță este mulțimea formelor desenate pe o vedere: un plan, o secțiune, o fațadă sau un plan de referință. O **constrângere** este o regulă despre acele forme, care rămâne adevărată cât le editezi: *latura asta e orizontală*, *astea două sunt egale*, *punctul acesta stă pe cercul acela*. O **cotă** este o constrângere cu un număr: *latura asta are 4 m*. Motorul rezolvă schița la fiecare schimbare, așa că ce leagă regulile se mișcă laolaltă, iar un solid, o baleiere sau o piesă construite din schiță o urmează.

Constrângerile aparțin schiței și se salvează cu proiectul. Nu se scriu în IFC; se scriu formele, așa cum au fost rezolvate.

## Uneltele Constrângeri

**Studio → Constrângeri**, și același grup din fila **Desen**, are câte o unealtă pentru fiecare fel, în două liste: **Geometrice** ▾ și **Dimensiuni** ▾; literele lor (CNC, CNH…) le pornesc ca înainte. Fiecare cere în vedere ce îi trebuie: clic pe un punct, o muchie, un cerc sau un arc. Partea de sub cursor se luminează și își spune numele (*vertex*, *start*, *end*, *centru*, *muchie*, *curbă*) și se prinde ca la desenare. Când alegerile sunt complete, constrângerea se face, iar unealta rămâne pornită pentru următoarea; **Esc** o oprește.

![O unealtă luminează muchia de sub cursor și o numește](shots/sketch-constraints-pick.webp)

![Grupul Constrângeri din fila Studio](shots/sketch-constraints-ribbon.webp)

| Unealta | Alegi | Rezultat |
|---|---|---|
| Coincidentă | două puncte | un singur punct |
| Punct pe obiect | un punct, apoi o dreaptă, un cerc sau un arc | punctul rămâne pe el |
| Orizontală, Verticală | o dreaptă sau două puncte | la nivel, la plumb |
| Paralelă, Perpendiculară | două drepte | |
| Tangentă | o dreaptă și un arc, două arce sau două capete (o latură în arc a unei polilinii contează ca arc aici și la Egală, Punct pe obiect, Rază și Diametru) | se ating, nu se taie |
| Egală | două drepte sau două cercuri ori arce | aceeași lungime sau rază |
| Simetrică | două puncte, apoi o dreaptă sau un punct | oglindite față de ea |
| Mijloc | un punct, apoi o dreaptă | la mijlocul ei |
| Fixează | un punct, o dreaptă, un cerc sau o polilinie întreagă | ținut unde este |

Dacă a doua alegere se poate lua în mai multe feluri (două forme se întâlnesc într-un colț), clicul înseamnă prima parte a primei forme care se potrivește; clic din nou pe cealaltă ca s-o iei pe ea. O alegere care nu poate face constrângerea e refuzată în linia de comandă, cu ce primește unealta.

Merge și tastând comanda: `CNHORIZONTAL`, `CNFIX`, `CDIM`… sunt în indiciul fiecărei unelte.

Grupul mai are **Fă conducătoare**, **Fă condusă**, **EQ** și **Înregistrează constrângeri** (mai jos). Merg la fel pe desenele unui plan, unei secțiuni, unei fațade sau unui plan de referință, pe o schiță pe o față în 3D și în schița unei piese:

| Unde | Constrângeri | Cote conducătoare | Formule | EQ | Fixează |
|---|---|---|---|---|---|
| Desenele unui plan, unei secțiuni, unei fațade sau unui plan de referință | păstrate | da | numere | păstrat (Egală pe lanț) | da |
| O schiță pe o față în 3D | păstrate | da | numere | păstrat | da |
| Schița unei piese | păstrate în piesă | da | parametrii piesei (`=W/2`) | păstrat | da |
| Planșele de contur, scară și profil de perete | ajutor la desenare, scoase la Termină | da | nu | da | da |

**În vederea 3D** o constrângere sau o cotă alege ce e desenat pe planul de lucru, implicit nivelul; dă clic pe o linie lăsată pe o față de Linia, Dreptunghiul sau Cercul din Studio, iar planul acelei fețe devine planul de lucru, așa că alegerea merge acolo. Cât timp merge unealta, simbolurile și cotele se desenează pe acel plan, iar linia de comandă spune fiecare aplicată (*Constrângere aplicată: Orizontal.*). Un clic pe muchiile unui solid sau pe nimic desenat spune ce ia unealta: constrângerile țin liniile, arcele și cercurile unei schițe, nu muchiile unui solid.

![Orizontal pe o linie desenată pe fața de sus a unei cutii, aleasă în 3D: simbolul ei pe față](shots/sketch-constraints-3d-face.webp)

![Grupul Constrângeri din fila Desen](shots/sketch-constraints-draft-ribbon.webp)

## O cotă din Desen care conduce

O cotă trasă cu uneltele din Desen (`DIMLINEAR`, `DIMALIGNED`) ale cărei două capete se țin de puncte desenate (capetele unei linii, colțurile unei polilinii) poate deveni o cotă a schiței: selecteaz-o și apasă **Fă conducătoare** (e și în meniul de clic dreapta, sau tastează `DRIVING` și alege-o). Devine cota conducătoare a schiței, cu valoarea pe care o măsoară, desenată unde stătea (cele orizontale și verticale rămân orizontale și verticale); dublu clic pe valoare ca s-o schimbi, iar forma o urmează. O cotă pe un perete sau pe alt element rămâne a elementului.

Selectează o cotă a schiței și apasă **Fă condusă** (sau **D**, ori insigna **D** de lângă ea): una venită dintr-o cotă din Desen redevine acea cotă, care doar măsoară, același obiect ca înainte; oricare alta devine o referință, arătată în paranteze. **D** pe una condusă o face din nou conducătoare, la cât măsoară. Fiecare este un singur pas de anulare.

![O cotă din Desen făcută conducătoare, pusă la 3 m](shots/sketch-constraints-driving.webp)

## EQ într-o schiță

**EQ** pe un lanț de cote din Desen al cărui fiecare punct se ține de puncte desenate (clic dreapta **EQ: distanțe egale**, butonul **EQ** sau `EQ` cu lanțul selectat) îi distanțează punctele egal, capetele rămânând pe loc, și le ține așa: schița primește o constrângere Egală pe fiecare trei puncte la rând, măsurată de-a lungul lanțului, iar orice editare de mai târziu păstrează distanțarea. **EQ: arată valorile** le scoate. Pe un lanț ținut de pereți sau alte elemente, EQ le distanțează o dată, ca înainte. Fără un lanț selectat, **EQ** este unealta Egală: două drepte, sau două cercuri ori arce, ținute la aceeași lungime sau rază.

## Cotele

**Cotă** este unealta deșteaptă: ce alegi spune ce măsoară. Două puncte, sau un punct și o dreaptă: distanța. O dreaptă: lungimea ei (apeși **Enter**), sau o a doua dreaptă pentru unghiul dintre ele. Un cerc sau un arc: raza. Apoi tastezi valoarea:

- un număr, cu unitatea dacă vrei (`4 m`, `250 mm`, `45°`);
- `=formulă`, în parametrii piesei a cărei rețetă folosește schița (`=W / 2`);
- `Nume = valoare` (`Slot = 400`), într-o schiță de piesă din Editorul de piese: piesa primește un parametru cu acel nume și acea valoare, iar cota e legată de el, într-un singur pas de anulare. Dacă piesa are deja un parametru cu acel nume, îi ia valoarea;
- `Nume = valoare` (`Slot = 400`), într-o schiță de piesă din Editorul de piese: piesa primește un parametru cu acel nume și acea valoare, iar cota e legată de el, într-un singur pas de anulare. Dacă piesa are deja un parametru cu acel nume, îi ia valoarea;
- **Enter** ca să păstrezi mărimea pe care o are forma acum;
- `Driven`, pentru o **referință**: măsoară și nu conduce.

Cuvintele-cheie după o alegere schimbă felul: `X` și `Y` pentru distanța orizontală sau verticală, `D` pentru diametru. **Distanță orizontală**, **Distanță verticală**, **Rază**, **Diametru** și **Unghi** sunt aceeași unealtă pentru câte un fel.

O cotă se desenează ca o cotă de desen, cu valoarea ei. Una **condusă de alta** (referință) e în paranteze și punctată. Cota cu formulă își arată valoarea, iar formula când treci cu cursorul peste ea. Unghiurile au semn, antiorar, în grade.

## Simboluri, selectare și editare

Fiecare altă constrângere are un simbol mic lângă ce ține: **H**, **V**, **∥**, **⊥**, un lacăt pentru fix și desene pentru coincidentă, punct pe obiect, tangentă și simetrică. Simbolurile aflate împreună se desfac în evantai ca să nu se ascundă unul pe altul.

- Clic pe un simbol sau pe o cotă o selectează (Shift adaugă); **Delete** șterge selecția, ca un singur pas de anulare.
- **Dublu clic** pe o cotă îi editează valoarea pe loc, în câmpul care se deschide: un număr sau `=formulă`. O cotă de referință devine conducătoare când îi dai o valoare, dacă prin asta schița nu e supra-constrânsă.
- **Trage** o cotă de valoare sau de linie ca s-o așezi: urmează cursorul și rămâne unde îi dai drumul, ca un singur pas de anulare. O cotă pe care n-ai așezat-o stă în afara formelor ei, de partea dinspre exterior. Una așezată își păstrează locul față de ce măsoară și se mută, se rotește și se oglindește cu formele ei.
- O cotă pe care ai așezat-o poate reveni: selecteaz-o și apasă **A**, sau fă clic pe butonul mic **A** de lângă valoare (*Poziție automată*); stă din nou în afara formelor ei, ca un singur pas de anulare.
- Ochiul de pe insigna de jos ascunde constrângerile în această vedere și le arată din nou. Se ține minte pentru vedere.

![O cotă editată pe loc](shots/sketch-constraints-edit.webp)

## Cât de liberă e schița

O insignă în josul vederii spune ce a găsit rezolvitorul, cât timp vederea are constrângeri sau o unealtă de constrângeri e pornită:

- **N grade de libertate**: schița se mai poate mișca sau schimba în N feluri. Formele care se mai pot mișca sunt albastre, iar punctele lor libere au câte un punct albastru.
- **Complet constrâns**: nimic nu se mai mișcă. Formele sunt desenate cu cerneală.
- **Constrângeri în conflict**: două reguli nu pot fi adevărate amândouă. Formele și simbolurile implicate sunt roșii, iar ultima constrângere încercată a fost refuzată cu un mesaj care le numește.
- **Constrângeri redundante**: o regulă pe care alta o face deja adevărată; simbolul ei e chihlimbar. Nu strică și poate fi ștearsă.

![Schița după Orizontală și Verticală: mai rămân patru grade de libertate, iar formele ei libere sunt albastre](shots/sketch-constraints-free.webp)

![Insigna](shots/sketch-constraints-chip.webp)

![Complet constrâns: simbolurile, cele două cote și insigna](shots/sketch-constraints-fixed.webp)

În navigatorul Editorului de piese (**Studio → Părți → Editorul de piese**), fiecare schiță arată numărul ei de constrângeri și aceleași cuvinte.

## O cotă conduce solidul

Schimbi o cotă și schița o urmează, la fel tot ce e construit din ea: aici lățimea trece de la 4 m la 6 m, iar blocul extrudat odată cu ea.

![Aceeași schiță, lată de 6 m](shots/sketch-constraints-wide.webp)

![Solidul construit din ea](shots/sketch-constraints-3d.webp)

## Tragerea

Trage un punct al unei forme constrânse de mânerul lui: restul schiței urmează regulile cât muți, arătat pe măsură ce tragi, iar rezultatul este un singur pas de anulare la eliberare. Dacă regulile nu lasă punctul acolo (un punct fix, o cotă care s-ar strica), tragerea se arată în roșu cu motivul și e refuzată. Celelalte editări (mutare, tăiere, prelungire, decalare, racordare) se rezolvă la fel. O regulă care nu poate urma o editare (forma ei a fost tăiată) se scoate cu o notificare care spune care și de ce; nu rămâne niciodată greșită.

**Tragere liberă**: ține **Alt** cât tragi un punct și tragerea se face chiar unde regulile ar refuza-o. Regulile din calea ei se scot (previzualizarea le numește: *Tragerea liberă renunță la: distance, fix*), iar o notificare spune care; celelalte rămân, așa că restul schiței își păstrează forma. Un **Undo** aduce înapoi punctul și regulile.

## Constrângeri în timp ce desenezi

Într-o schiță (o vedere ale cărei forme construiesc un solid Studio, o vedere care are deja constrângeri, schița unei piese sau când desenezi cu un rol, de pildă *profile*), ce găsește inferența pe măsură ce faci clic se păstrează ca constrângeri, implicit pornit. Pe desenul simplu (un plan, o secțiune sau o fațadă care nu e încă o schiță) e oprit implicit, ca un desen CAD să nu se umple de constrângeri: pornește **Înregistrează constrângeri** (în grupul Constrângeri, sau comutatorul **CNSTR** din linia de comandă) ca să le păstrezi și acolo. Comutatorul se citește pentru vederea pe care desenezi: cel al schițelor și cel al desenului simplu sunt separate. Ce se păstrează:

- o prindere de **capăt** sau de **centru** face punctul coincident cu el; o prindere de **mijloc** îl face mijlocul acelei muchii; **pe muchie**, **cadran** și **intersecție** pun punctul pe obiect; **perpendicular** îl pune pe muchie și face latura perpendiculară pe ea;
- o latură trasă pe linia **ortho** sau pe una **polară** este orizontală sau verticală;
- o linie trasă lângă o altă linie desenată, într-o direcție la câteva grade de a ei, se fixează pe ea și arată indiciul **Paralelă**: cele două laturi devin paralele. O linie începută pe un arc sau pe un cerc și trasă pe tangenta lui, sau care se termină unde ar atinge doar cercul, arată indiciul **Tangentă** și devine tangentă la el (capăt la capăt când începe la un capăt al arcului). Niciuna nu se oferă cu ortho pornit;
- o lungime sau un unghi tastat devine o cotă conducătoare; o rază tastată, o rază; un dreptunghi tastat ca `@lățime,înălțime` păstrează ambele dimensiuni ca distanțe conducătoare;
- **Arc → Tangent** (sau Enter la primul mesaj) continuă din capătul ultimei linii sau ultimului arc desenat: se alege doar punctul final, se arată tangenta pe care pornește, iar îmbinarea devine coincidentă și tangentă capăt la capăt;
- o regulă pe care rezolvitorul o refuză cât desenezi rămâne în afara desenului, nu desenul însuși, iar o notificare spune care și de ce (*2 constrângeri lăsate deoparte: horizontal — …*);
- un dreptunghi are două laturi orizontale și două verticale, iar o linie începută unde s-a sfârșit precedenta se leagă de ea.

Ține apăsat **Ctrl** (⌘ pe Mac) la clic ca să pui punctul acela fără constrângeri. Comutatorul **CNSTR** din linia de comandă (Înregistrează constrângeri) îl pornește și îl oprește pentru locul în care desenezi. Forma și constrângerile ei sunt un singur pas: un **Undo** le scoate pe amândouă. O constrângere care ar intra în conflict cu schița e lăsată deoparte; forma se desenează oricum.

![O linie trasă din colț pe linia ortho](shots/sketch-constraints-drawing.webp)

## Mai departe

Pagina Piese spune cum devine o schiță o piesă cu parametri, pe care îi folosesc formulele din cote.
