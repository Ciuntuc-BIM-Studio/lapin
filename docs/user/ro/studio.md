---
title: Studio
order: 85
summary: Modelează solide libere, schițate pe orice față sau plan, apoi împinge, trage, racordează, golește, împarte și repetă-le în 3D.
---

## Fila Studio

Fila **Studio** face solide pe care nu le construiește nicio altă filă: o bancă, o copertină, o mână curentă, o fântână, un soclu pe o fațadă. Fiecare solid pornește de la o schiță sau de la o primitivă. Apoi îl schimbi în 3D prin pași, și fiecare pas rămâne editabil.

![Fila Studio](shots/ribbon-studio.webp)

Uneltele ei stau în șapte grupuri: **Schiță** (linii, dreptunghiuri, cercuri, **Arce** ▾, decalare și, sub ele, schițarea pe o față sau pe un plan, **Editări de schiță** ▾, **Planuri de lucru** ▾ și **Pe față** ▾), **Constrângeri** (listele **Geometrice** ▾ și **Dimensiuni** ▾), **Solide** (extrudare, baleiere, revoluție, loft, editare schiță, **Cu grosime** ▾ și **Primitive** ▾), **Părți** (plasarea și editarea pieselor), **Modifică** (împinge/trage, rotunjire, șanfren, coajă, divizare, **Multiplicări** ▾ și **Mută, rotește, oglindește** ▾), **BIM** (**Clasifică și convertește**) și **Booleene**. Un buton cu ▾ deschide lista lui; fiecare unealtă își păstrează literele, iar **Comenzi…** și **Uneltele mele** o găsesc ca până acum.

Un solid Studio are o clasă IFC, ca orice element. O alegi în proprietățile lui: element de structură, placă, finisaj, balustradă, placă de planșeu, ușă, fereastră sau oricare alta. Cantitățile și exportul lui urmează clasa aleasă.

## Unde schițezi

Conturul unui solid îl desenezi cu uneltele din **Desen**, ca polilinii închise, dreptunghiuri și cercuri. Liniile și arcele care se întâlnesc cap la cap fac și ele un contur închis. O formă închisă aflată în interiorul conturului e un gol.

Poți schița pe patru feluri de vederi:

- **Un plan** desenează la cota etajului lui.
- **O secțiune** desenează pe linia ei de tăiere, vertical.
- **O elevație** sau **un plan de referință**: vezi *Planuri de referință* mai jos.

### Desen pe o fațadă, pas cu pas

Lapin nu are un plan de lucru global (UCS) pe care să-l setezi și apoi să-l resetezi. Fiecare schiță își ia planul ei. Când ieși din schiță, uneltele revin la nivelul etajului, deci nu ai ce reseta. Poți desena un solid pe o fațadă în trei feluri:

1. **Direct pe fațadă.** Deschide fațada din navigator și desenează un contur închis cu uneltele din **Desen**. Apoi pornește **Studio → Extrudare**, alege conturul și scrie adâncimea: o adâncime pozitivă vine spre tine, una negativă intră în clădire. Planul fațadei stă în fața modelului. Ca să-l muți, împreună cu solidele lui, schimbă **Adâncimea planului de schiță** în proprietățile fațadei.
2. **Un plan de lucru temporar pe o față, în 3D.** E cel mai apropiat de un UCS din CAD.
   - Pornește **Schiță pe față** (KF) și dă clic pe fațadă. Fațada se luminează: ea e acum planul de lucru.
   - Pornește **Privește planul** (KP) ca s-o vezi drept.
   - Desenează cu **Linie**, **Dreptunghi** sau **Cerc**, ori scrie comenzile. Coordonatele sunt ale planului: x merge spre dreapta, y în sus pe față, deci `@1500,0` merge 1,5 m spre dreapta.
   - Pornește **Termină schița** (<kbd>Enter</kbd>) și trage săgeata de împingere/tragere sau scrie o distanță.
   - Apasă <kbd>Esc</kbd> ca să ieși din schiță. Așa revii la planul general. Vezi *Schițare în 3D* mai jos.
3. **Un plan de referință pe care îl păstrezi.** La **Studio → Planuri de lucru** ▾ alege **Plan din vedere** (paralel cu fațada, la distanța pe care o scrii), **Plan pe față** sau **Plan prin 3 puncte**. Planul se deschide în vederea lui, unde desenezi și extrudezi ca pe o fațadă. În 3D, selectează planul și folosește **Schiță pe plan**. Planul rămâne la **Planuri de referință** în navigator. Ce desenezi pe el se mută odată cu el. Vezi *Planuri de referință* mai jos.

## Cum faci un solid

- **Extrudare** (EXTRUDE) împinge conturul drept în afară. Scrie S pentru ambele sensuri față de schiță, T pentru o înclinare care strânge laturile spre interior, TW pentru o răsucire (secțiunea se rotește cu acel unghi până la capătul îndepărtat, în jurul mijlocului ei) și SC pentru dimensiunea ei la capăt, și Cut ca să taie elementele selectate înainte. Ca să meargă până la fața altui element, folosește **Până la → o față…** din proprietățile lui, sau **Extrudează până la față**. Adâncimea, înălțimile și grosimile se scriu în unitatea proiectului, cum spune mesajul (`Depth (mm)`: `2000` înseamnă 2 m). **Răsucire (°)** și **Scară la capăt** sunt apoi în proprietățile solidului; se răsucește exact ca extrudarea unei piese, la fel de fin ca orice curbă.
- **Măturare** (SWEEP) duce un profil de-a lungul unui traseu. TWist rotește secțiunea pe drum, SCale o crește, iar RIse o ridică. Un cerc care urcă devine elice și face TUrns ture.
  - **De-a lungul muchiilor altui element**: la *Pick the path* scrie **E** (**Edges**), apoi dă clic pe muchii în vederea 3D, una după alta, pe o față lângă muchie. Muchia pe care ar lua-o clicul se aprinde sub cursor, întreruptă, iar fiecare muchie aleasă e desenată apăsat și numerotată. Linia de comandă numește fiecare muchie și lungimea ei; **U** o ia înapoi pe ultima. Apasă <kbd>Enter</kbd>.
  - **Profilul**: dă clic pe profilul închis în vederea 3D, pe orice plan a fost desenat; se aprinde sub cursor. Sau scrie **PR** (**Profile**), apoi numele unui profil al proiectului sau al unui profil de oțel (`IPE 200`), și apasă <kbd>Enter</kbd>.
    - Un profil desenat acolo unde începe măturarea (pe fața de capăt a plăcii, cu planul de lucru automat) este măturat de unde stă.
    - Un profil desenat într-o secțiune de-a curmezișul elementului, departe de capătul lui, e alunecat de-a lungul muchiilor până la începutul lor. Merge pe toată lungimea, acolo unde îl arată secțiunea.
    - Un profil desenat în altă parte (altă vedere, un plan) e așezat perpendicular pe muchii la începutul lor, cu colțul din stânga jos, ca un profil din bibliotecă.
    - **D**, **SL** și **SQ** aleg între cele trei (cum e desenat, alunecat, perpendicular). **T** rotește profilul, **MI** îl oglindește, **AC** și **UP** îl mută transversal pe traseu (spre stânga lui) și în sus.
    - După aceea, proprietățile solidului au aceleași: **Profilul la începutul traseului**, **Profil rotit (°)**, **Profil în oglindă**, **Profil mutat transversal** și **Profil mutat în sus**.
  - Măturarea **urmează** elementul: lungește placa, mut-o, ridic-o sau fă peretele mai înalt, și nasul de treaptă sau coronamentul merge iar de-a lungul muchiei, în același pas de anulare. Scrie **C** (**Copy**) înainte să alegi profilul ca să mături de-a lungul unui traseu 3D al lui, care rămâne unde este. **Eliberează** (DISSOCIATE) face dintr-o măturare care urmează una de-a lungul propriului traseu 3D, acolo unde e acum. Dacă elementul e șters, măturarea își păstrează ultimul traseu și spune asta.

  ![SWEEP → Edges: muchia aleasă desenată apăsat și numerotată, următoarea aprinsă sub cursor](shots/studio-sweep-edges-picking.webp)

  ![Un nas de treaptă măturat de-a lungul muchiei de sus a plăcii, aleasă în 3D cu SWEEP → Edges](shots/studio-sweep-edges.webp)

  ![Placa lungită la 8 m: nasul de treaptă merge iar de-a lungul întregii muchii](shots/studio-sweep-edges-follow.webp)

  ![Un coronament desenat într-o secțiune prin mijlocul plăcii, alunecat de-a lungul muchiei: merge pe toată muchia](shots/studio-sweep-edges-slid.webp)

- **Loft** (LOFT) unește profile desenate pe vederi diferite. Scrie S ca să treacă neted prin ele: prin trei profile sau mai multe e o singură suprafață B-spline care trece exact prin fiecare, cu arcele păstrate ca arce, pe care un export IFC sau STEP o poate scrie cum e ([Suprafețe exacte](import-export.md#ifc-și-fragments)). O linie selectată cu rolul *al doilea traseu* îl îndoaie, ca ghidaj. Când fiecare profil are tot atâtea colțuri, desenate în același sens, colțul 1 al fiecăruia întâlnește colțul 1 al următorului, așa cum sunt desenate: două poligoane egale, cel de sus rotit, dau un hiperboloid riglat. Altfel punctele profilelor se întâlnesc la aceeași fracțiune din lungimea fiecărui contur. Scrie C (**Corners**) ca să ceri colț cu colț (fiecare profil cu tot atâtea colțuri) sau L (**Length**) pentru fracțiunile de lungime oricare ar fi colțurile; **Potrivirea profilelor** a solidului, în Proprietăți, o schimbă mai târziu (**auto**, **index**, **length**). Lofturile unui proiect salvat de un Lapin mai vechi se deschid pe **length**, așa că își păstrează forma. Un loft drept urmează o latură strâmbă (un paraboloid hiperbolic între două linii înclinate una față de alta) în bucăți la fel de fine ca orice curbă; profilele care se intersectează sau se întorc unul peste altul sunt refuzate, iar Lapin spune unde.
- **Revoluție** (REVOLVE) rotește un profil în jurul unei linii-axă.
- **Aceleași comenzi în editorul de piese.** Extrudare, Revoluție, Măturare și Loft cer aceleași lucruri în editorul de piese, iar ce fac este un corp al piesei, nu un solid în model: desenează profilul pe schița piesei și rulează comanda ([Editorul de piese](studio-parts.md#editorul-de-piese)). Booleenele lucrează și pe corpurile ei.
- **Primitivele** așază cu un clic un cub, un cilindru, o sferă, un con, un tor, o pană sau o piramidă. Dimensiunile și poziția lor le schimbi în proprietăți.

![O mână curentă măturată pe un cerc care urcă 3 m în două ture](shots/studio-helix.webp)

Fiecare solid rămâne legat de schița lui. Schimbi forma și solidul o urmează, cu același GlobalId. Selectează un solid ca să-i schimbi clasa IFC, tipul predefinit și tipul în panoul de proprietăți. **Editează schița** deschide vederea pe care stă schița.

Un solid abia făcut e selectat, deci se luminează cu mânerele schiței lui. Într-un plan, o secțiune sau o fațadă, acolo unde vederea taie un solid, tăietura lui e umplută cu alb: liniile schiței devin o formă care se vede că e plină. Un material cu umplutură sau hașură proprie o desenează cu ele, în locul albului.

**Material.** Alege materialul unui solid la **Material** în panoul de proprietăți, dintre materialele proiectului, sau fă unul nou cu **Material nou…**; cu mai multe solide selectate, se aplică tuturor. Materialul colorează solidul în 3D, îi dă tăieturii hașura și umplutura materialului și după el se fac antemăsurătoarea, costul și ordinea de tăiere pe materiale; exportul IFC îl asociază elementului. Și un tip de solid are **Material**: solidele de acel tip care nu au unul propriu îl iau și îl urmează când se schimbă. Materialul propriu al unui solid are mereu întâietate față de cel al tipului; alege **niciunul** ca să revii la cel al tipului. La o piesă plasată, **Materialul** ei propriu se folosește pentru toate corpurile ei; **Materialul** tipului de piesă se folosește pentru corpurile care nu au material în definiția piesei.

## Inel, Cutie și Fâșie de perete

Aceste trei unelte dau unei forme desenate o grosime în planul ei, apoi o înălțime față de acel plan:

- **Inel** (<kbd>RING</kbd>) ia un cerc, un arc sau un contur închis și face un inel sau un tub. Grosimea lui e la **interior**, la **exterior** sau **pe mijloc** față de formă.
- **Cutie** (<kbd>BOX</kbd>) ia un dreptunghi, o polilinie închisă sau un cerc și face pereții din jurul lui. Fundul (**Jos**) și capacul (**Sus**) sunt opționale, fiecare cu grosimea lui.
- **Fâșie de perete** (<kbd>TWALL</kbd>) ia o linie, o polilinie sau un arc și face o fâșie de perete. Grosimea ei e **la stânga**, **la dreapta** sau **pe mijloc**, privind în lungul liniei în sensul în care ai desenat-o. Colțurile ei sunt îmbinate pe bisectoare.

Pornește unealta și dă clic pe formă. Linia de comandă îți dă opțiunile ca litere: <kbd>I</kbd>, <kbd>O</kbd> și <kbd>C</kbd> (sau <kbd>L</kbd>, <kbd>R</kbd> și <kbd>C</kbd>) pentru unde e grosimea, iar la o cutie <kbd>B</kbd> și <kbd>T</kbd> ca să pornești sau să oprești fundul și capacul. Apoi scrie grosimea și înălțimea, în metri, sau apasă <kbd>Enter</kbd> ca să păstrezi valoarea arătată.

**Într-un plan**, uneltele fac implicit pereți nativi, de tipul de perete ales în **Arhitectură**. O formă închisă devine o buclă de pereți îmbinați la colțuri, o polilinie un șir de pereți, iar un arc sau un cerc pereți curbi. Unde e grosimea hotărăște unde stau pereții: toată grosimea tipului de perete merge pe partea aleasă. Fundul și capacul unei cutii devin plăci. Scrie <kbd>S</kbd> înainte să alegi forma ca să faci în schimb un solid Studio.

**Într-o secțiune, o fațadă sau un plan de referință**, uneltele fac un solid Studio de clasa IFC IfcWall; fundul și capacul unei cutii sunt plăci separate (IfcSlab). Înălțimea merge pe normala planului, spre tine; o înălțime negativă merge în partea opusă, ca la **Extrudare**. Ca să dai un tip unui astfel de perete, selectează-l și alege sau fă unul la **Tip** în panoul de proprietăți.

![Un inel de pereți curbi nativi în jurul unui cerc, o cutie cu fundul și capacul ei și o fâșie de perete, în planul parterului](shots/studio-thick-plan.webp)

Totul rămâne parametric. Selectează solidul și schimbă-i **Grosime**, **Înălțime** și **Grosimea e** în panoul de proprietăți. La o cutie, bifează **Jos** sau **Sus** și pune-le grosimile: Lapin adaugă sau scoate plăcile. O cutie cu fund sau capac e grupată cu ele într-un ansamblu (IfcElementAssembly). Trage grip-urile formei sau editeaz-o în vederea ei, și solidul se reface.

![Proprietățile unei cutii: grosimea, înălțimea, fundul și capacul](shots/studio-box-properties.webp)

## Planuri de referință

Un plan de referință e un plan oriunde în model, cu o vedere a lui. Desenezi pe el cu Desen, ca într-o secțiune, iar Studio face solide pe el. Fă unul din tabul **Studio**:

- **Plan din vedere** (<kbd>REFPLANE</kbd>) stă paralel cu planul, secțiunea, fațada sau planul de referință din față. Scrie cât de departe e spre tine (o valoare negativă merge în partea opusă).
- **Plan pe față**: în vederea 3D, dă clic pe o față a oricărui element. Planul stă pe față, orientat spre exteriorul ei.
- **Plan prin 3 puncte**: în vederea 3D, dă clic pe trei puncte ale modelului. Planul trece prin ele.

Planul nou se deschide imediat. Apare la **Planuri de referință** în navigator. Desenul lui e o secțiune pe plan, privind dinspre partea spre care e orientat.

În vederea 3D, fiecare plan de referință e desenat ca o foaie translucidă cu numele lui, cât e modelul pe el (sau cât spun **Lățime desenată (3D)** și **Înălțime desenată (3D)**, cel puțin 2 × 2 m), luminată sub cursor. Dă clic pe ea ca să selectezi planul, dublu clic ca să-i deschizi vederea. Cu planul selectat, trage săgeata din mijlocul lui ca să-l muți pe normala lui: decalajul se citește lângă săgeată, iar ce e desenat pe plan merge cu el. **Vedere → Planuri de referință** ascunde și arată foile; ele nu intră niciodată în exporturi, randări sau imagini. În planuri, secțiuni și fațade, un plan care taie vederea e desenat ca o linie întreruptă cu numele lui, pe toată întinderea vederii: clic pe ea selectează planul, dublu clic îl deschide. Un plan paralel cu vederea nu e desenat acolo (nu taie nimic din ea). Liniile acestea sunt doar pentru ecran: planșele nu le tipăresc niciodată.

![Un plan de referință pe fațada de sud, cu un inel desenat pe el](shots/studio-plane.webp)

Selectează planul în navigator ca să-l muți. **Origine x**, **y** și **z** îl așază. **Orientat** e direcția din plan spre care privește, **Înclinare** cât se lasă pe spate (la 90° stă culcat, cu fața în sus), iar **Rotire în plan** îi rotește desenul în jurul normalei. **Mută pe normala lui…** și **Rotește în jurul verticalei…** fac același lucru dintr-un pas. Ce e desenat pe plan și fiecare solid făcut din el se mută odată cu el.

![Proprietățile unui plan de referință](shots/studio-plane-properties.webp)

Și secțiunile și fațadele sunt planuri. Un solid schițat într-o secțiune stă pe linia ei de secționare și o urmează când o muți. Într-o secțiune desfășurată, stă pe bucata pe care e desenat. O fațadă își ia un plan al ei prima dată când faci un solid pe ea: în fața modelului, cu x-ul cum e desenat acum. Schimbă **Adâncimea planului de schiță** în proprietățile fațadei ca să muți planul, și solidele lui, în lungul vederii.

![Casa cu solidele ei Studio în 3D](shots/studio-3d.webp)

În IFC, un inel, pereții unei cutii și o fâșie de perete sunt elemente IfcWall, fundul și capacul unei cutii elemente IfcSlab, iar o cutie cu ele un IfcElementAssembly cu IfcRelAggregates; tipurile lor se scriu ca IfcWallType și IfcSlabType. Fiecare export 3D (IFC, Fragments, glTF, USD, COLLADA) scrie un solid Studio acolo unde stă în model, oricare ar fi planul pe care a fost schițat, cu golurile lui; un ansamblu e un nod-grup peste părțile lui. Deschis din nou, IFC-ul propriu al lui Lapin aduce solidele înapoi ca referințe, la locul lor, cu clasa, tipul și ansamblul lor, dar nu mai pot fi editate (schițele lor nu sunt în fișier). Istoria fiecărui solid e păstrată în setul de proprietăți al lui Lapin, Lapin_Intent. Solidele Studio iau doar tipuri simple, fără straturi: asta e modelarea liberă pentru care sunt făcute; pereții cu straturi sunt pereții nativi ai lui Lapin.
## Cum schimbi un solid în 3D

Uneltele acestea lucrează pe fețele și muchiile corpului așa cum e construit acum. Fața de sub mouse se luminează.

**Împinge/Trage**, **Împarte**, **Retează** și **Mută 3D** se lucrează direct pe model. Dai clic pe o față și pe ea apare o săgeată: mouse-ul mută fața de-a lungul săgeții, iar ce va face pasul se desenează pe loc. Împinge/Trage desenează cu verde ce adaugă și cu roșu ce scoate. O împărțire sau o retezare își desenează planul cu galben. Distanța se citește lângă săgeată. Scrie o valoare ca s-o dai exact, de exemplu 500 sau -250. Dai clic sau apeși <kbd>Enter</kbd> ca s-o aplici, sau <kbd>Esc</kbd> ca să renunți; unealta rămâne pornită pentru fața următoare. <kbd>Enter</kbd> fără nimic mutat sau scris repetă ultima distanță. Când tragi, pasul e de un centimetru, sau de 10 cm cu <kbd>Shift</kbd>. Peste un colț, mijlocul unei muchii sau o intersecție a modelului (de exemplu colțul de jos al unui stâlp), distanța se ia până la acel punct de-a lungul săgeții, o linie punctată arătând de unde; <kbd>Shift</kbd> îl lasă. Butonul din dreapta și cel din mijloc rotesc și mută vederea în continuare. Celelalte unelte își cer valoarea într-o casetă mică lângă cursor.

- **Împinge/Trage** (PU) mută o față în afară, sau înăuntru când distanța e negativă. La o extrudare, capătul îi schimbă adâncimea, iar latura mută muchia schiței de sub ea. La un perete sau la orice alt element, tragerea adaugă un solid în materialul feței, iar împingerea taie în element. O formă desenată pe o față care trece dincolo de ea (un dreptunghi de pe capul unui stâlp până la următorul) nu se taie în față când o împingi: devine un solid separat care coboară, o grindă între stâlpi. Un solid rotit în plan sau înclinat în 3D (**Rotește 3D**, sau gizmo-ul vederii 3D rotindu-l în jurul axei roșii ori verzi) își mută tot fiecare față pe direcția ei: o cutie înclinată la 30° se îngroașă perpendicular pe fața de sus înclinată, iar o latură își mută latura, rotirea rămânând un pas după ea.
- **Un solid nou cu Ctrl.** Ține apăsat <kbd>Ctrl</kbd> (<kbd>⌘</kbd> pe Mac) când dai clic sau apeși <kbd>Enter</kbd> ca să aplici **Împinge/Trage**, sau pornește **Solid nou** în bara lui: fața devine un solid nou de sine stătător, iar elementul din care vine rămâne exact cum era. Solidul nou se desenează cu albastru cât tragi. Merge în sensul în care tragi, în afara feței sau în element (atunci se suprapune cu el și nu taie nimic). Ia materialul feței, se scrie în IFC cu clasa sursei (prelungirea unei plăci e o placă) și nu urmează elementul când acesta se mută: e un obiect separat, ca atunci când prelungești o placă existentă cu una nouă.
- **Extrudează solid nou (DME)** (DME, în **Modifică**) face același lucru ca o comandă separată, ca Direct Modeling Extrude din BricsCAD: dai clic pe o față, tragi sau scrii distanța, dai clic sau apeși <kbd>Enter</kbd>. Unde ediția are faze, bara oferă **Fază**: alegi faza în care e creat solidul nou (de pildă *Construcție nouă* lângă o placă *Existentă*); alegerea rămâne pentru următorul. Distanța, clasa și faza lui sunt apoi în proprietăți, ca la orice element.
- **Contururi închise pe nivel.** Liniile, dreptunghiurile, cercurile și arcele desenate pe nivel (**Dreptunghi** din Studio în spațiul gol, sau uneltele de desen în 3D) fac regiuni închise acolo unde se întâlnesc: un dreptunghi e o regiune, o linie trasă peste el îl împarte în două, iar o buclă închisă dintr-o regiune îi e gol (și o regiune separată). Cu **Împinge/Trage** sau **Extrudează solid nou (DME)**, dă clic într-o regiune unde nu e nicio față sub cursor: săgeata stă doar pe acea regiune, care devine un solid nou de sine stătător. Nu se schimbă nimic, pentru că o regiune nu e încă un solid: liniile rămân cum le-ai desenat. Liniile care se opresc înainte de celelalte nu închid nimic.
- **Racordează muchia** (FE) rotunjește muchia cea mai apropiată de clic, iar **Teșește muchia** (CE) o teșește. Alege *de jur împrejurul feței* ca să faci toate muchiile feței deodată.
- **Coajă** golește solidele selectate, cu pereți groși cât scrii. Poate rămâne închisă sau poate fi lăsată deschisă la capăt, la schiță sau la ambele.
- **Împarte** taie un solid în două după un plan paralel cu fața aleasă, cât de adânc în față tragi sau scrii. Ambele părți păstrează schița. **Retează** păstrează doar o parte: alege **Păstrează în spate** sau **Păstrează în față** în bara de jos a vederii.
- **Repetare** repetă solidul pe un rând, sau în rețea când **Rânduri** e mai mult de unu (copiile sunt atunci coloanele, iar pasul între rânduri merge de la un rând la următorul), iar **Matrice polară** îl repetă în jurul unei verticale. Cu orice altceva selectat (o referință, un grup, un perete), fac în schimb copii ale lui, ca Modifică → **Repetare**: **Pe un șir**, un pas pe x, y și z, sau **În jurul unui centru**, unghiul pe care îl umplu copiile (360° le împarte pe o tură întreagă). Copiile care se ating, față pe față, de-a lungul unei muchii sau doar într-un colț (arce în jurul unui pătrat), devin un singur corp închis, pe care îl iau corpurile de tăiere și celelalte operații pe solide.
- **Rotește 3D** rotește solidul în jurul unei muchii alese. **Oglindește 3D** îl oglindește în planul unei fețe. **Mută 3D** pune săgeți pe x, y și z pe selecție (solide, referințe, grupuri sau orice element): tragi de una sau scrii o distanță pentru axa arătată lângă valoare (<kbd>Tab</kbd> trece la axa următoare).

![Împinge/Trage: fața de sus trasă în sus, ce adaugă desenat cu verde și distanța lângă săgeată](shots/studio-push-pull.webp)

![Ctrl + Împinge/Trage: un solid nou tras din fața de sus a blocului, desenat cu albastru, blocul neschimbat](shots/direct-new-solid.webp)

![Extrudează solid nou (DME): latura de est a blocului extrudată într-un solid nou, cu faza aleasă în bară](shots/direct-dme.webp)

![Împinge/Trage într-o regiune a nivelului: un dreptunghi împărțit de o linie, partea mai mare trasă în sus într-un solid nou](shots/direct-region.webp)

**Mai multe regiuni deodată.** **Împinge/Trage** și **Extrudează solid nou (DME)** iau împreună mai multe regiuni (sau fețe) ale aceluiași plan, cum fac profilele din Inventor și Fusion. Un clic simplu ia în continuare doar regiunea de sub el, pe loc. <kbd>Shift</kbd>+clic sau <kbd>Ctrl</kbd>+clic (<kbd>⌘</kbd> pe Mac) adaugă o regiune; pe o regiune deja aleasă o scoate din nou. <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+clic doar scoate, nu adaugă niciodată, pentru o schiță deasă. Un dreptunghi tras cu <kbd>Shift</kbd> adaugă toate regiunile aflate în întregime în el, iar cu <kbd>Ctrl</kbd>+<kbd>Shift</kbd> le scoate. Regiunile alese sunt umplute, cea de sub cursor mai deschis, cu un **+** sau **−** lângă cursor care spune ce ar face un clic; eticheta de jos spune câte sunt și aria lor (*3 regiuni, 12.40 m²*), cu **Extrudare** și **Golește**. <kbd>Backspace</kbd> scoate ultima regiune aleasă, <kbd>Esc</kbd> le golește (al doilea <kbd>Esc</kbd> închide unealta), iar <kbd>Enter</kbd> (sau un clic dreapta) trece la distanță. Regiunile care se ating devin un singur contur (două jumătăți ale unui dreptunghi fac un singur bloc, nu două lipite), cele depărtate rămân separate, iar o insulă dintr-o regiune aleasă rămâne gol dacă nu o alegi și pe ea. Bara alege apoi ce devin: **Îmbină** (adăugate la solidul pe care stau sau la cel selectat), **Tăietură** (scoase din el), **Intersectează** (rămâne doar ce au în comun cu el), **Solid nou** (un singur solid din toate) sau **Câte un solid** (unul pentru fiecare contur separat); **Împinge/Trage** pe o față pornește cu **Afară adaugă, înăuntru taie**. Scrie cuvântul ei în caseta distanței în loc de un număr ca s-o alegi: J, CUT, INT, NEW, EACH. E un singur pas de anulat, iar **Ajustează ultima operație** oferă apoi distanța și alegerea. Îmbină, Tăietură și Intersectează rămân operații vii ale solidului, ca [Booleenele](#booleene). În filtrul de selecție, <kbd>Shift</kbd>-clic adaugă la fel fețe și regiuni ale aceluiași plan, iar **Împinge/Trage** și **Extrudează solid nou (DME)** din etichetă le iau pe toate. Le ia și **Extrudează** (EXTRUDE): scrie RE (*REgions*) la primul ei mesaj, dă clic în regiuni (aceleași taste adaugă și scot; U scoate ultima, C le golește), apoi <kbd>Enter</kbd> și adâncimea, cu NEW, EACH, J, CUT sau INT.

![Mai multe regiuni ale unei schițe alese cu Shift, umplute, numărul și aria în etichetă](shots/sketch-regions-pick.webp)

**Fețe, muchii și contururi ca selecție.** **Selectează fețe și muchii** (în **Modifică**) deschide filtrul de selecție, o bandă mică pe marginea stângă a vederii (deasupra liniei de comandă, ca mijlocul vederii să rămână liber) cu patru moduri, fiecare pornit sau oprit separat: **Fețe**, **Muchii**, **Vârfuri** și **Contururi**. Cu un mod pornit și nicio unealtă activă, sub mouse se luminează ce ia modul, în locul obiectului întreg: o muchie aflată la câțiva pixeli de cursor, altfel fața (sau regiunea ei, unde liniile o împart), altfel o regiune închisă a contururilor desenate pe nivel. Un clic o alege, iar o etichetă o numește cu ce poți face: **Împinge/Trage** și **Extrudează solid nou (DME)** pe o față sau o regiune (săgeata apare pe loc), **Racordează muchia** și **Teșește muchia** pe muchia unui solid Studio, **Mută** pe o muchie, un colț sau o linie de-a curmezișul unei fețe ([Mutarea muchiilor și vârfurilor](#mutarea-muchiilor-și-vârfurilor)). <kbd>Esc</kbd> renunță la alegere. Oprește modurile sau închide bara, și un clic selectează din nou obiecte întregi. **Ctrl** din bandă (alege fețe și muchii) face ca <kbd>Ctrl</kbd> (<kbd>⌘</kbd> pe Mac) să facă asta pentru o clipă: cu modurile oprite, ține-l apăsat peste model ca să luminezi fața sau muchia de sub cursor și dă clic ca s-o alegi; când îl lași, sub mouse e din nou obiectul. E oprit până îl pornești, pentru că altfel <kbd>Ctrl</kbd>-clic adaugă la selecție sau scoate din ea. Bara și alegerile ei rămân pe acest calculator.

![Filtrul de selecție deasupra vederii 3D: Fețe pornit, fața de sus a blocului aleasă, eticheta ei oferind Împinge/Trage și DME](shots/direct-select-faces.webp)

![Muchia racordată: rotunjirea urmează blocul când i se schimbă adâncimea](shots/studio-fillet.webp)

## Desen pe o față

În vederea 3D poți desena direct pe o față și apoi împingi sau tragi ce ai desenat. **Studio → Plan de lucru → Pe față** ▾ are **Dreptunghi pe față** (FRE), **Cerc pe față** (FCI) și **Poligon pe față** (FPL).

1. Dă clic pe o față a oricărui element: un solid Studio, un perete, o placă sau un stâlp. Clicul e primul punct: colțul dreptunghiului, centrul cercului sau primul colț al poligonului. Fața rămâne conturată cât timp desenezi.
2. Mișcă mouse-ul. Forma îl urmează pe față, cu dimensiunea ei alături. Punctele se prind de colțurile feței, de mijloacele muchiilor ei și de mijlocul ei; altfel merg din centimetru în centimetru, sau din 10 în 10 cm cu <kbd>Shift</kbd>. Dă clic pe colțul opus sau pe un punct al cercului. Poți și să scrii dimensiunea: lățimea și înălțimea dreptunghiului ca `1200, 600`, sau raza cercului. Un poligon ia câte un clic la fiecare colț, sau o lungime scrisă pe direcția mouse-ului. Dă clic pe primul colț sau apasă <kbd>Enter</kbd> ca să-l închizi; <kbd>Backspace</kbd> ia înapoi ultimul colț.
3. Imediat ce forma e închisă, pe ea apare o săgeată, ca la **Împinge/Trage**. Trage-o în afară și devine un solid care stă pe față, în materialul feței. Împinge-o înăuntru și devine o tăietură în element: o nișă, un buzunar sau o gaură când trece dintr-o parte în alta. O formă care trece dincolo de față, împinsă, este un solid separat care merge în acea parte (o grindă desenată de pe capul unui stâlp pe al celuilalt), afară de cazul în care e împinsă prin tot elementul: atunci taie ce acoperă, așa că un triunghi desenat peste capătul unui perete, dincolo de el, și împins prin perete îi taie colțul. Dă clic sau apasă <kbd>Enter</kbd> ca s-o aplici. <kbd>Esc</kbd>, sau o distanță de 0, lasă forma pe față ca schiță, s-o extrudezi mai târziu.

Forma e o schiță pe un plan de referință care stă pe față. Planul poartă numele elementului și al feței, de exemplu *Extrude 1, north face*, iar formele desenate pe aceeași față îl folosesc pe același. Vederea 3D nu desenează aceste planuri, pentru că fața arată deja unde sunt. Deschide unul din navigator ca să schimbi schița în 2D; solidul sau tăietura o urmează. **Împinge/Trage** pe capătul solidului îi schimbă adâncimea. **Împinge/Trage** pe fundul unui buzunar face tăietura mai adâncă sau mai puțin adâncă, în loc să adauge la element.

![Un dreptunghi desenat pe latura unui bloc, cu dimensiunea lângă cursor](shots/studio-on-face.webp)

## Schițare în 3D

Grupurile **Desenează** și **Plan de lucru** din fila **Studio** desenează linii și forme direct în vederea 3D, în două feluri care păstrează același lucru: o schiță pe planul de referință al feței, ca mai sus.

Butoanele sunt comenzile filei Desen: **Linie**, **Dreptunghi**, **Cerc**, **Paralelă** și **Polilinie** pornesc aceleași LINE, RECTANGLE, CIRCLE, OFFSET și PLINE pe care le scrii, în vederea din fața ta, și răspund și numelor din Rhino ([Comenzi și cuvintele liniei de comandă](commands.md)). **Introducerea directă** (lângă ele) e comutatorul dintre cele două feluri de a le desena în 3D: pornită, cum e în vederea 3D până o oprești, Linie, Dreptunghi, Cerc și Ofset desenează direct, felul SketchUp de mai jos, fie că apeși butonul, scrii cuvântul sau apeși KL; oprită, sunt comenzile CAD, pe planul de lucru ([Introducere directă](commands.md#introducere-directă)).

**Direct pe față, ca în SketchUp.** Cu introducerea directă pornită și fără nicio schiță deschisă, **Linie** (KL), **Dreptunghi** (KR) și **Cerc** (KC) desenează pe o față orizontală de sub cursor (fața de sus a unei plăci sau a unei cutii), care se luminează când treci peste ea; în spațiul gol, sau peste latura unui perete ori a unui stâlp, desenezi la cota etajului activ, așa că un desen pe pardoseală nu urcă singur pe latura unui stâlp. Ca să desenezi pe o latură sau pe un acoperiș înclinat, treci peste ea și apasă <kbd>↓</kbd> sau <kbd>Shift</kbd> înainte de primul clic: planul acelei fețe se blochează și se luminează, oricare i-ar fi panta. <kbd>↑</kbd> blochează în schimb cota etajului; aceeași tastă îl eliberează. Primul clic fixează planul.

- Cursorul deduce pe ce se află și spune asta lângă el: **Capăt**, **Mijloc**, **Pe muchie**, **Intersecție**, **Pe față**. De la ultimul punct urmărește axele modelului care stau pe față, desenate în culorile lor (roșu x, verde y, albastru z), și merge **Paralel cu muchia** sau **Perpendicular pe muchie** în magenta.
- Axele rețelei, liniile de ghidaj și muchiile celorlalte corpuri care stau în plan se prind de la primul punct, la fel și locurile unde se încrucișează între ele sau cu muchiile feței (**Intersecție**): un dreptunghi pornește dintr-o intersecție a rețelei sau de unde o linie de ghidaj întâlnește muchia unei cutii.
- După primul punct, <kbd>→</kbd> sau <kbd>X</kbd> blochează roșu, <kbd>←</kbd> sau <kbd>Y</kbd> verde, <kbd>↑</kbd> sau <kbd>Z</kbd> albastru (săgețile din SketchUp și literele din Blender, păstrate amândouă; o literă doar cât nu e nimic scris, deci `5x` rămâne o valoare), <kbd>↓</kbd> direcția muchiei dedusă ultima oară; aceeași tastă îl eliberează. Ține apăsat <kbd>Shift</kbd> ca să păstrezi direcția dedusă acum. **Mută** și **Copiază** în 3D iau aceleași litere. Eticheta oferă doar tastele care merg acolo unde desenezi.
- **Vertical, de pe nivel.** Pe nivel, pe o placă sau pe un acoperiș înclinat albastrul nu stă în plan, așa că după primul punct <kbd>↑</kbd> sau <kbd>Z</kbd> ridică planul vertical: un plan vertical prin acel punct, de-a lungul roșului sau al verdelui, care e mai mult cu fața spre tine. **Linie** și ruleta urcă atunci direct pe albastru; **Dreptunghi**, **Cerc** și **Arc** se desenează în picioare în acel plan (un dreptunghi scris ca `lățime,înălțime` e atât de lat și de înalt). Aceeași tastă îl culcă la loc cât timp e pus doar primul punct. Ce desenezi acolo rămâne pe un plan de referință făcut în acel loc (în lista **Planuri de referință**, găsit din nou pentru următoarea formă de acolo), iar o formă închisă primește săgeata de împinge/trage ca de obicei.
- Cu **Linie**, <kbd>Ctrl</kbd>+clic pe o muchie (înainte de primul punct) face din toată muchia o linie; <kbd>Ctrl</kbd>+clic pe o față face din conturul ei o polilinie închisă pe ea, păstrată ca schiță de împins, de tras sau de desenat peste. Blochează întâi latura unui perete cu <kbd>Shift</kbd> sau <kbd>↓</kbd> ca să-i iei muchiile.
- Scrie o valoare oricând, fără să dai clic într-o casetă, și apasă <kbd>Enter</kbd>: `1200` e lungimea segmentului următor pe direcția în care arată mouse-ul (`1000<30` la 30°), `1200,600` lățimea și înălțimea unui dreptunghi, `300` sau `r300` raza unui cerc.
- O linie merge punct cu punct. Înapoi pe primul punct, bucla se închide și săgeata de împinge/trage stă imediat pe ea; <kbd>Esc</kbd> o păstrează schiță. <kbd>Enter</kbd> sau <kbd>Esc</kbd> înainte de asta lasă linia deschisă, ca schiță pe față. <kbd>Backspace</kbd> ia înapoi ultimul punct. Unealta rămâne pornită pentru forma următoare; <kbd>Esc</kbd> fără nimic desenat o oprește.

![Un dreptunghi desenat vertical: primul colț pe nivel, ↑ a ridicat planul](shots/studio-sketch-upright.webp)

![O linie desenată pe latura unui bloc, axa roșie dedusă din ultimul ei punct](shots/studio-sketch-3d.webp)

**Pe un plan de lucru, ca în CAD.** **Schiță pe față** (KF) și un clic pe o față fac din acea față planul de lucru activ: se luminează, iar bara schiței spune *Schiță pe* fața respectivă: aceeași bară ca la orice schiță din Lapin (Editează schița unei plăci, schița unei piese), cu uneltele din Desen (Linie, Polilinie, Dreptunghi, Cerc, Arc, Elipsă, Paralelă, Taie, Prelungește, Racordare, Teșire, Șterge), **Termină schița**, **Renunță** (ce ai desenat de la începutul schiței pleacă, într-un pas de anulare), **Privește planul** și **Deschide în 2D** (vederea proprie a planului, aceeași schiță). **Schiță pe plan** face la fel cu planul de referință selectat. Cât e activ, **Linie**, **Dreptunghi**, **Cerc** pornesc pe el LINE, RECTANGLE și CIRCLE ale liniei de comandă (o schiță deschisă le păstrează comenzi CAD orice ar spune introducerea directă, ca să i se înregistreze constrângerile), iar orice comandă din **Desen** pe care o scrii merge pe el, în coordonatele proprii ale planului, cu prinderile la obiecte, ortogonalul și urmărirea dintr-un plan, între ele și muchiile feței. **Termină schița** (KE, sau <kbd>Enter</kbd> fără nicio comandă în curs) sudează liniile desenate și pune săgeata de împinge/trage pe ultima formă închisă desenată; <kbd>Esc</kbd> lasă întâi selecția, apoi iese din schiță, iar ce ai desenat rămâne. **Privește planul** (KP) întoarce vederea drept spre plan. Pe o față, x-ul planului merge de la stânga la dreapta cum vezi fața din afară, orizontal, iar y-ul urcă pe față (pe o față de sus x e spre est și y spre nord), deci `@1500,0` merge spre dreapta, iar dimensiunile scrise se citesc la fel în ambele căi.

Cele două arce fac fiecare un singur lucru, cu schiță sau fără: **Arc din 2 puncte** (KA) este cel din SketchUp (mai jos), **Arc din 3 puncte** pornește ARC al liniei de comandă prin trei puncte, pe planul de lucru când e unul activ, altfel la nivelul etajului.

![Schiță pe față: fața de sus a unui bloc luminată ca plan de lucru, cu un dreptunghi desenat pe ea din linia de comandă](shots/studio-sketch-plane.webp)

**Liniile împart fețele.** O linie trasă peste o față, de la o muchie la alta (sau o buclă închisă de linii și arce în interiorul ei), o împarte în regiuni. Fața se luminează regiune cu regiune sub cursor, iar **Împinge/Trage** pe o regiune o împinge sau o trage doar pe ea: un solid separat pe față, sau o tăietură în ea. Liniile care se opresc înainte de o muchie nu împart nimic. O buclă închisă trasă în interiorul unei fețe (sau al unei regiuni) este o gaură a ei, ca în SketchUp: **Împinge/Trage** pe fața din jurul ei lasă bucla deoparte, iar bucla se împinge sau se trage separat. O cutie desenată la cota etajului cu **Dreptunghi** și trasă își păstrează conturul ca schiță pe plan: vederea 3D nu îl desenează, așa că o cutie mutată în sus nu lasă nimic în urmă la cota etajului, iar ștergerea cutiei îi șterge și conturul (dacă nu mai e făcut din el alt solid). Conturul unei regiuni împinse sau trase rămâne schița solidului pe planul feței, unde îl editezi (din vederea acelui plan sau din browserul proiectului); vederea 3D nu îl desenează, așa că nimic nu rămâne atârnat deasupra unei părți împinse. Liniile trase de tine rămân desenate.

- **Arc din 2 puncte** (KA) desenează pe fața de sub cursor, ca în SketchUp: dai clic pe început, pe sfârșit, apoi cât se curbează (sau scrii lungimea coardei, apoi curbura).
- **Paralelă** (KO) dă clic pe o față sau pe o regiune a ei și îi desenează din nou conturul spre interior sau spre exterior prin cursor, sau cu distanța scrisă; forma închisă primește imediat săgeata de împinge/trage.
- Cu o schiță deschisă, **Paralelă**, **Taie**, **Prelungește** și **Racordare** rulează pe planul de lucru comenzile OFFSET, TRIM, EXTEND și FILLET ale liniei de comandă.
- O formă desenată pe un plan de referință și selectată în vederea 3D își arată punctele acolo. Trage unul: se mută pe plan, cu prinderile uneltelor de schiță, iar solidul făcut din schiță îl urmează.
- Ambele variante prind și de muchiile altor elemente aflate în plan, cum e latura unui bloc vecin la același nivel cu fața.

![O linie peste latura unui bloc o împarte: regiunea de sub ea e trasă singură](shots/studio-sketch-region.webp)

**Ruleta, ghidajele și Urmează calea.**

- **Ruletă** (KM) măsoară și lasă ghidaje, ca în SketchUp. Dă clic pe o muchie, depărtează-te de ea și dă clic: o linie de ghidaj trece paralel cu muchia prin acel punct, sau la distanța pe care o scrii. Dă clic pe un punct în schimb, iar al doilea clic arată distanța și lasă acolo un punct de ghidaj. Ghidajele sunt punctate, ambele feluri de a schița le prind (și unde se încrucișează cu fața), la fel **Mută**, **Copiază** și uneltele care pun puncte în 3D (**Pe ghidaj**, și **Intersecție** unde un ghidaj taie o muchie, o axă a rețelei sau alt ghidaj); se păstrează în proiect și nu se exportă și nu se tipăresc niciodată. Ca să măsori pe latura unui perete, treci peste ea și apasă <kbd>Shift</kbd> (sau <kbd>↓</kbd>) înainte de primul clic: planul ruletei se blochează pe ea. **Șterge ghidajele** le ia pe toate.
- **Urmează calea** (FM) trage un profil de-a lungul unei căi, pentru ce nu are o unealtă a lui: un șorț de tablă, o balustradă în spirală, un burlan cotit, un tub de ventilație. Bara ei alege **Profilul**: **O față aleasă** (dă clic pe față sau pe o regiune a ei împărțită de linii: e trasă chiar unde stă), **O schiță închisă aleasă** (un contur închis desenat pe orice vedere) sau **Din biblioteca de profile** (un profil din **Gestionare → Profile…**, sau un profil de oțel scris după nume, *IPE 200*, *HEA 160*; e pus în echer pe cale la începutul ei, drept, rotit cu **Rotire (°)**). Și **Calea**: **O linie, curbă liberă, cale 3D sau față aleasă** (o linie, polilinie, arc, cerc sau curbă liberă desenată, o cale 3D, sau o altă față ale cărei muchii le urmează de jur împrejur, cum e o față de sus pentru o cornișă), **Muchiile modelului** (dă clic pe muchii una după alta, din nou ca să renunți la una, apoi <kbd>Enter</kbd>: se leagă cap la cap într-o cale 3D, în orice ordine) sau **Desenată în 3D** (polilinia 3D, mai jos). Colțurile sunt în unghi, și cele intrânde ale unei căi închise, cu profilul de o parte a căii, de cealaltă sau peste ea. Un colț pe care profilul nu-l poate lua (intră în cot mai mult decât e de lungă latura de lângă el, ca într-o nișă mai îngustă decât e profilul de adânc) e refuzat: mesajul spune latura și cu cât e prea scurtă, în loc să facă un solid care se pliază peste el. De-a lungul unui traseu în spațiu (o elice, o curbă 3D) profilul e purtat așa cum stă față de traseu, astfel că o bandă verticală pe o elice face un elicoid (al unei scări sau rampe în spirală), fiecare punct al ei rotindu-se la raza lui; un profil care trece dincolo de centrul în jurul căruia se întoarce traseul (peste axa elicei) e refuzat, cu un mesaj care spune asta. Un profil al cărui spate intră puțin în pereți (o bandă încastrată într-o fațadă) e tăiat de ei, ca orice solid Studio, și rămâne un singur corp închis acolo unde doi pereți se întâlnesc cap la cap. **Păstrează profilul drept** ține susul secțiunii drept susul lumii pe toată calea, deci o cale care se întoarce și urcă nu o răsucește; **Ascunde calea** scoate calea din planuri și din 3D, arătată doar cât solidul e selectat. Amândouă sunt apoi în proprietățile solidului. Rezultatul e un singur solid Studio care urmează profilul și calea: modifică-le și se reconstruiește.
- **Polilinie 3D** (K3) desenează o linie sau o polilinie în spațiu, un clic pe punct, prinzându-se ca **Mută** (capete, mijloace, muchii, fețe, axele de la ultimul punct); <kbd>→</kbd> <kbd>←</kbd> <kbd>↑</kbd> sau <kbd>X</kbd> <kbd>Y</kbd> <kbd>Z</kbd> blochează o axă, o lungime scrisă merge în direcția cursorului (sau `dx,dy,dz`), <kbd>Ctrl</kbd>+clic pe o muchie adaugă toată muchia, **Curbă netedă** o face o curbă netedă prin puncte, iar un clic înapoi pe primul punct o închide. <kbd>Enter</kbd> sau <kbd>Esc</kbd> o termină. E o *cale 3D*: desenată în 3D, umbra ei punctată în plan, exportată în IFC ca o curbă de adnotare, și calea de-a lungul căreia trage Urmează calea.
  O cale 3D selectată are un mâner pe fiecare punct: în plan un punct se mută în plan, cu înălțimea păstrată; în 3D în sus sau în jos și de-a latul căii (<kbd>Shift</kbd>: doar de-a latul). **Închis** și **Curbă netedă prin puncte** sunt în Proprietățile ei. Un solid tras de-a lungul ei o urmează, fiecare schimbare un singur pas de anulare.

![Un profil IPE tras cu Urmează calea de-a lungul unei căi 3D care se întoarce și urcă, păstrat drept, calea lui ascunsă arătată cât e selectat; bara Urmează calea](shots/studio-follow-path.webp)
- **Scurtături SketchUp** pornește în vederea 3D tastele de o literă ale SketchUp, pentru acest calculator: <kbd>L</kbd> linie, <kbd>R</kbd> dreptunghi, <kbd>C</kbd> cerc, <kbd>A</kbd> arc, <kbd>P</kbd> împinge/trage, <kbd>F</kbd> paralelă, <kbd>T</kbd> ruletă, <kbd>M</kbd> mută, <kbd>E</kbd> șterge, <kbd>Spațiu</kbd> selectează. Sunt oprite implicit, fiindcă ar lua locul scurtăturilor de două litere ale Lapin care încep cu acele litere în vederea 3D; scurtăturile de două litere și linia de comandă merg ca înainte oriunde în alt loc.

![Un ghidaj la o distanță scrisă de muchia blocului și o cornișă trasă pe sus cu Urmează calea](shots/studio-sketch-follow.webp)

## Mutarea muchiilor și vârfurilor

Alege o muchie, un colț sau o linie trasă de-a curmezișul unei fețe a unui solid Studio și mut-o: fețele din jur o urmează, ca în SketchUp. O cutie devine o casă cu fronton când ridici o linie trasă peste fața ei de sus; un bloc își schimbă forma când îi tragi un colț.

**Trasarea liniei.** În vederea 3D, ia **Linie** (**Studio → Desenează**), dă clic pe o margine a feței de sus, apoi pe marginea opusă, și apasă <kbd>Esc</kbd>: linia rămâne pe fața de sus ca schiță, gata de ales. Un clic chiar pe margine ia fața pe care poate sta linia (cea de sus), chiar dacă indicatorul atinge latura cu un pixel, așa că linia nu cade niciodată pe terenul de dedesubt.

![O linie trasă peste fața de sus a unei cutii, ridicată 2 m: coama unei case cu două ape, fețele de capăt frontoane](shots/studio-move-line.webp)

**Alegerea.** **Selectează fețe și muchii** (**Studio → Modifică**) deschide filtrul de selecție; pornește **Muchii** sau **Vârfuri** (sau amândouă). Peste un solid Studio, un colț aflat la câțiva pixeli de cursor se luminează ca un punct, altfel o muchie ca o linie groasă, altfel fața. O linie trasă de la o margine la alta a unei fețe se alege ca linie: împarte fața, deci se luminează ca o muchie. Un clic o alege; eticheta o numește (**Vârf**, **Muchie**, **Linie de-a curmezișul feței**) și are **Mută**. **Mută** e gri când ce ai ales nu se poate muta, iar indicația lui spune de ce.

**Mutarea.** **Mută** din etichetă, **MOVE** (<kbd>M</kbd>) cu o muchie sau un colț ales, sau **MOVEEDGE** / **MOVEVERTEX** (**MoveEdge** și **MoveVertex** din Rhino: fără nimic ales deschid filtrul, iar mutarea începe de îndată ce alegi). Mutarea pornește din punctul ales; fețele din jur urmează cursorul, iar un clic o încheie. Ca la mutarea punctelor unei cuști SubD:

- <kbd>→</kbd> ține axa roșie, <kbd>←</kbd> pe cea verde, <kbd>↑</kbd> pe cea albastră; aceeași tastă le eliberează. <kbd>Tab</kbd> ține mutarea fără buton.
- O distanță tastată și <kbd>Enter</kbd> merge în direcția în care arată cursorul; `dx,dy,dz` este mutarea însăși. După clic, o distanță tastată și <kbd>Enter</kbd> face aceeași mutare cu acea lungime, tot un singur pas de anulare; indicația care spune asta dispare la următorul clic sau la următoarea alegere, cu <kbd>Esc</kbd>, ori când pornește alt instrument sau se schimbă selecția, ca după tragerea unei cuști SubD.
- Agățările modelului (capete, mijloace, muchii, axe) merg ca la **Mută**, plus una nouă: **În planul** unei fețe vecine. Peste o față laterală pe care o vezi mai din față decât nivelul, colțul e tras în planul ei, în sus și în jos ca pe ea; aproape de planul unei fețe, punctul e adus în el. În ambele cazuri fața se luminează magenta și rămâne plană; între două astfel de fețe, punctul merge pe linia în care se întâlnesc.
- Fețele sunt desenate cum vor fi cât timp muți; o față care trebuie pliată își arată linia de pliere punctat. <kbd>Alt</kbd> (<kbd>⌥</kbd> pe Mac) o pliază pe cealaltă diagonală.

**Ce rămâne plan și ce se pliază.** O față rămâne o singură față plană ori de câte ori mutarea o lasă plană: muchia de sus a unei cutii ridicată drept în sus lasă fața de sus o singură față înclinată, iar cele două capete plane. O față care nu poate rămâne plană e pliată, niciodată strâmbată: un colț mutat din planul ei taie triunghiul de la acel colț, două (o muchie) pliază fâșia dintre ele pe o diagonală. Liniile de pliere sunt muchii reale ale solidului: taie în secțiuni, contează la cantități și ajung în IFC.

**O linie de-a curmezișul unei fețe.** Trage o linie peste fața de sus a unei cutii, de la o margine la alta (**Linie** din Studio), alege-o și mut-o în sus: linia devine coama, fața de sus se pliază în două ape, iar fețele de capăt devin frontoane. Linia e preluată în solid (nu mai e o linie desenată; **Anulează** le aduce pe amândouă înapoi). Mutată în planul feței, doar alunecă pe ea și împarte fața din nou. O linie care se oprește înainte de marginile feței nu mută nimic.

**Mai multe deodată.** <kbd>Shift</kbd>-clic adaugă la ce e ales încă o muchie, un colț sau o linie a aceluiași solid, ori o scoate; eticheta spune câte sunt alese, iar **Mută** le mută pe toate împreună, într-un singur pas de anulare. Două muchii opuse de sus ale unei cutii, ridicate împreună, ridică toată fața de sus, plană; muchia din față ridicată și cea din spate coborâtă o înclină.

**O coamă cu muchii de șarpantă.** Trage coama în interiorul feței de sus și câte o linie din fiecare capăt al ei până la colțurile feței (fiecare linie separat, în orice ordine). Cu **Vârfuri** pornit, capetele coamei se luminează ca niște colțuri, deși nu sunt încă ale cutiei: alege unul, dă <kbd>Shift</kbd>-clic pe celălalt și mută-le în sus. Liniile care se întâlnesc acolo sunt preluate în solid, cele două capete se ridică, iar fața de sus devine patru ape plane: un acoperiș în patru ape. Se mută doar punctele alese; picioarele muchiilor rămân în colțuri. Cu **Linie** se desenează din clicuri: un colț al feței de sus, cele două capete ale coamei (<kbd>→</kbd> ține coama pe roșu), colțul următor, <kbd>Esc</kbd>; apoi fiecare din celelalte două colțuri și capătul coamei până la care merge, <kbd>Esc</kbd>. O linie începută într-un colț rămâne pe fața de sus chiar acolo unde cursorul trece chiar pe lângă cutie, iar capătul unei linii se agață de capetele liniilor deja desenate pe față, așa că muchiile de șarpantă întâlnesc coama exact; capetele aflate la mai puțin de un milimetru de un colț sau unul de altul contează ca același punct.

![Un acoperiș în patru ape: cele două capete ale coamei alese cu Shift-clic și ridicate, fața de sus în patru ape plane](shots/studio-move-hip.webp)

**O buclă ridicată ca un platou.** O formă închisă trasă în interiorul unei fețe (un cerc, un dreptunghi, o polilinie), departe de marginile ei, se alege ca buclă. Mutată în afara feței, se ridică într-un platou care stă pe ea, cu laturile câte o față plană pentru fiecare latură a buclei (un cerc face un cilindru, cu fațetele cercului desenat); mutată în față, se adâncește într-un buzunar; mutată oblic, se înclină. Mutată în planul feței, alunecă pe ea.

![Un cerc tras pe fața de sus a unui bloc, ridicat: un cilindru care stă pe ea](shots/studio-move-plateau.webp)

**O muchie curbă întreagă.** Marginea unui cilindru, sau muchia lăsată de un arc tras de-a curmezișul unei fețe, se alege întreagă: se luminează pe toată lungimea și se mută dintr-o bucată, toate punctele ei cu același vector, așa că bucățile ei rămân ale aceleiași curbe. Cercul de sus al unui cilindru mutat lateral face un cilindru oblic, cu laturile tot plane.

**Gizmo-ul.** Pe o muchie, un colț, o linie peste o față sau o față aleasă, dacă **View → Gizmo** nu e oprit, săgețile roșie, verde și albastră stau la mijlocul a ce e ales. Trage o săgeată ca să muți doar de-a lungul acelei axe, cu aceeași previzualizare și aceleași refuzuri ca la **Mută**, distanța scrisă lângă cursor; când eliberezi butonul, mutarea se face (un singur pas de anulare; **Adjust last operation** oferă apoi din nou deplasarea). În timp ce tragi, tastează o distanță, ca în Blender: fixează distanța exactă de-a lungul săgeții, cu semn (`500`, `-0.3`, `50cm`), <kbd>Enter</kbd> o face, <kbd>Esc</kbd> sau un clic dreapta renunță. Un clic pe o săgeată (o mică tremurătură a mâinii tot clic rămâne) o face **axa activă**: desenată aprins, cu axa punctată prin pivot, rămâne aleasă, iar ce ai ales rămâne ales. Tastează o distanță și <kbd>Enter</kbd> ca mutarea să se facă exact atât în sensul săgeții, sau în sens invers pentru o distanță negativă (fețele urmează pe măsură ce tastezi), sau pornește **Mută** (<kbd>M</kbd>, **Mută** din cip) pe o muchie, un colț sau o linie: începe ținut pe acea axă. Clic din nou pe aceeași săgeată, sau <kbd>Esc</kbd>, o eliberează.

![Săgeata albastră apăsată: axa activă, desenată aprins și punctată prin pivot; colțul rămâne ales](shots/studio-gizmo-active.webp)

**O față mutată.** O față aleasă (**Fețe** în filtru) se mută întreagă cu săgețile gizmo-ului, vecinele urmând-o ca la o muchie: pe direcția ei e împinsă în afară sau înăuntru (săgeata albastră pe fața de sus a unei cutii ridică fața), de-a curmezișul ei fața alunecă, iar laturile de lângă ea se înclină, rămânând plane. O față a unei suprafețe curbe (o fațetă a laturii unui cilindru) nu se mută singură. **Împinge/Trage** și **Mută** de pe etichetă rămân ca înainte.

![Fața de sus a unui bloc aleasă și mutată 1 m pe săgeata roșie: fața a alunecat, laturile de lângă ea s-au înclinat](shots/studio-move-face.webp)

![Un colț al unui bloc tras în sus și în afară pe fața lui laterală cu agățarea În planul: acea față luminată și păstrată plană, fața de sus și cea pe care o părăsește, pliate](shots/studio-move-vertex.webp)

**Ce se refuză.** O mutare care ar strica solidul e refuzată, previzualizarea se face roșie, iar eticheta spune de ce înainte de clic: un colț adus peste altul, o față închisă, întoarsă pe dos sau care se intersectează cu ea însăși, solidul intersectat cu el însuși (un colț împins prin fața de jos). Nu se schimbă nimic. Cât timp cursorul se mișcă liber, refuzul așteaptă să se oprească, așa că o poziție doar traversată nu se înroșește; cu o axă ținută, o distanță tastată sau <kbd>Tab</kbd>, apare imediat, iar un clic unde mutarea e refuzată nu o face niciodată.

![Un colț împins prin fața de jos a blocului: previzualizarea roșie și eticheta care spune de ce](shots/studio-move-refused.webp)

**Pași și corpuri simple.** Pe un solid Studio cu istoric (o extrudare, o măturare, un loft, o primitivă…), o mutare e un pas, **Move edge**, **Move vertex**, **Move line**, **Move curved edge** sau **Move 2 edges** (mai multe alese) cu distanța lui: schimbă schița sau adâncimea și se face din nou pe corpul nou (o cutie adâncită cu 20 cm își păstrează frontonul, coama cu 20 cm mai sus). În fișa pasului îi schimbi distanța sau `x`, `y`, `z`; mutările acelorași colțuri una după alta sunt un singur pas. **Fă-l corp simplu**, în proprietățile solidului, îi păstrează corpul așa cum e acum și renunță la schiță și pași (id-ul, materialul și layerul rămân; un singur pas de anulare): mutările lui schimbă apoi corpul însuși.

**Ce nu se mută așa.** Pereții, plăcile, acoperișurile, scările, grinzile, stâlpii și celelalte elemente native se schimbă din mânere, din profil sau din proprietăți; fă din unul un **solid Studio** ca să-i editezi corpul liber. Punctele, muchiile și fețele unui solid SubD se mută în cușca lui (<kbd>Tab</kbd>). Inelul, Cutia și Fâșia de perete își păstrează uneltele proprii, o piesă plasată se schimbă în Editorul de piese, iar referințele din fișiere nu se editează niciodată. Colțurile și muchiile din interiorul unei fețe curbe (fațetele unui cilindru) nu se oferă, iar un colț al unei muchii curbe nu se mută singur: bucățile unei curbe sunt ale regulii coardelor, așa că o curbă se mută întreagă.

## Pașii

Proprietățile unui solid Studio îi arată pașii în ordine. Fiecare pas poate fi oprit, mutat mai devreme sau mai târziu, schimbat sau scos. Schimbă schița, și fiecare pas se face din nou pe corpul nou. Un pas care nu-și mai găsește fața sau muchia spune asta la **Probleme**.

![Un cilindru golit într-o țeavă și repetat de trei ori: cei doi pași ai lui în proprietăți](shots/studio-steps.webp)

Proprietățile unei polilinii îi arată laturile. Scrie lungimea unei laturi, și capătul ei se mută de-a lungul ei. Laturile de după o urmează, până la următoarea latură paralelă cu ea, așa că un dreptunghi rămâne dreptunghi. Un solid desenat pe ea urmează și el.

## Solide SubD

Un **solid SubD** este un corp neted, liber, modelat dintr-o **cușcă** grosieră de puncte, muchii și fețe (subdivizare Catmull–Clark). Trageți câteva puncte ale cuștii și tot corpul le urmează într-o curbă netedă. Este un solid Studio ca celelalte: primește booleene, rotunjiri, cantități și export IFC și își păstrează identitatea când îl editați.

*Inspirație:* instrumentele de forme libere din Studio datorează idei add-on-ului [blender-nurbs](https://github.com/cekuhnen/blender-nurbs), creat de cekuhnen pentru modelare NURBS în Blender. Codul Lapin este propriu: au fost preluate doar ideile, nu și codul.

**Studio → Solide → SubD** oferă **Cutie SubD**, **Cilindru SubD** și **Plan SubD** (o suprafață deschisă, 4 × 4 patrulatere): faceți clic în plan sau pe sol în 3D pentru a-l plasa. **SubD din solid** transformă fețele solidului Studio selectat în cușca unui solid SubD nou (sursa rămâne; doar corpuri mici).

### Editarea cuștii

Selectați un solid SubD în 3D și apăsați **Tab**, faceți dublu clic pe el sau apăsați **Editează cușca** în fișa lui. Cușca este desenată peste corpul neted ca o structură de linii: punctele, muchiile, muchiile pliate mai groase și colorate (portocaliu pentru semi-ascuțit, roșu pentru ascuțit), marginea unei suprafețe deschise întreruptă.

- Alegeți ce selectați cu butoanele **Vârf**, **Muchie** și **Față** din bară sau cu tastele **1**, **2** și **3**.
- Clic alege, **Shift**-clic adaugă sau scoate. Un clic în gol renunță la alegere.
- Trageți ce este ales: se fixează pe capetele, mijloacele și muchiile modelului și pe celelalte puncte ale cuștii, iar săgețile blochează o axă (dreapta pentru roșu, stânga pentru verde, sus pentru albastru), exact ca la Mută 3D. Tastați o distanță sau `dx,dy,dz` și apăsați Enter. Eliberarea este un singur pas de anulare; corpul neted se redesenează atunci. După eliberare, o distanță tastată și Enter schimbă mutarea pe aceeași direcție (tot un singur pas de anulare); un click în altă parte sau Esc o lasă cum e. <kbd>Tab</kbd> în timpul tragerii pornește menținerea automată: punctele urmează cursorul fără buton, iar un click sau Enter le pune jos.
- **Scară** și **Rotire (°)** din bară lucrează asupra punctelor alese, față de mijlocul lor: tastați o valoare și apăsați Enter.
- **Extrudează** împinge fețele alese cu distanța de lângă (negativă: spre interior). **Inserează buclă** taie o buclă de muchii peste inelul de patrulatere pe care îl începe muchia aleasă. **Șterge fețele** deschide cușca acolo. **Pliu** dă muchiilor alese o ascuțime: Neted scoate pliul, Semi-ascuțit 1–3 îl rotunjește după atâtea subdiviziuni, Ascuțit rămâne ascuțit.
- **Esc** sau **Gata** părăsește modul. Părăsirea nu este un pas de anulare.

![Un plan SubD în 3D cu cușca desenată peste el și un punct ales](shots/studio-subd-cage.webp)

### Fișa lui

Fișa SubD arată punctele și fețele cuștii și dacă este deschisă sau închisă, **Nivelul** la care e făcut corpul și **Abaterea** lui față de suprafața limită (corpul se subdivizează până se află în toleranță, cel mult **Niveluri SubD (cel mult)**, din câmpurile Studio), precum și:

- **Grosime** și **Latură** (Spre exterior, Spre interior, Centrat): o suprafață deschisă devine un solid de acea grosime. O cușcă închisă este deja solid, deci acestea contează doar la suprafețele deschise.
- **Simetrie** (Niciuna, x, y, z): editați o jumătate, iar cealaltă o urmează. Dacă o față taie planul, Lapin spune asta: inserați o buclă sau faceți cușca cu mai multe segmente și încercați din nou.

![Fișa unui solid SubD](shots/studio-subd-properties.webp)

**Fă o piesă.** **Fă o piesă** din fișă face din corp o piesă cu lățimea, adâncimea și înălțimea ca parametri și o deschide în Editorul de piese. O piesă poate ține un corp liber încă de la început: unealta ei **Formă liberă** pornește de la o cutie, un cilindru, un plan sau un solid SubD, urmează parametrii (`=W`, `=D`, `=H`) și lasă punctele cuștii să fie ținute de formule. Vezi [Piese](studio-parts.md#forme-speciale).

## Cupole și învelișuri cu panouri

**Studio → Solide → Cupole → Cupolă…** deschide configuratorul unei cupole sau al unui înveliș cu panouri: setările în dreapta, previzualizarea făcută de motor (plan, secțiune, 3D) lângă ele și cifrele în stânga. **Așază…** îl închide și plasează cupola cu un clic: mijlocul bazei, pe nivelul activ.

- **Formă** (**Forma cupolei**): **Semisferă**, **Calotă sferică** (cu **Deschidere** și **Săgeata cupolei**) sau **Semielipsoid**; o **Deschidere transversală** diferită de deschidere face planul eliptic.
- **Rețea**: **Geodezică** (triunghiuri, frecvență 1 până la 8), **Goldberg** (hexagoane și șase pentagoane, duala rețelei geodezice), **Nervurată** (patrulatere între meridiane și inele), **Schwedler** (patrulaterele acelea înjumătățite), **Lamelară** (romburi), **Voronoi** (celule crescute din puncte: câte, numărul de sămânță, treceri de relaxare pentru celule egale, mai dese la bază sau sus) și **Fagure** (o mărime a celulei).
- **Planeitate**: sticla e plană, iar o celulă desenată pe o cupolă curbă nu este. **Plane tangente (exact)** face fiecare celulă Goldberg, Voronoi sau fagure bucata din planul tangent în punctul ei pe care o lasă planele vecine, așa că fiecare panou e exact plan; **De o parte și de alta a cupolei** mută planele înăuntru, ca panourile să stea de ambele părți ale cupolei. **Iterativă** mută nodurile până când fiecare celulă e plană în limita **Toleranței** (patrulatere, romburi, orice rețea), ținându-le cât de aproape de cupolă cere **Apropierea**. **Fără** lasă celulele pe cupolă. Triunghiurile sunt mereu plane, la fel patrulaterele nervurate.
- **Bare** (o țeavă, un dreptunghi sau un profil din bibliotecă, cu materialul lor), **Noduri** (sfere, plăci sau fără), **Panouri** (grosime, retragere față de axa barelor, materialele sticlei și panoului opac). Panourile care ies din planul lor cu mai mult decât toleranța sunt desenate portocaliu, dacă nu debifezi **Marchează panourile ieșite din plan**.
- **Umplutură**: fiecare celulă e **Sticlă**, **Opac**, **Deschis (fără panou)** sau **Aerisire**, după o regulă: toate de un fel, alternativ, o proporție aleatoare (aceeași de fiecare dată pentru aceeași sămânță), după înălțime (celulele sub o înălțime) sau după orientare (celulele orientate spre o direcție, 0° nord, după nordul geografic al proiectului). **Deschiderea aerisirilor (°)** (la Panouri) ține aerisirile deschise cu acel unghi, fiecare rotită în afară în jurul laturii ei de sus, ca un ochi de fereastră suspendat, astfel că o fațadă cinetică se vede în 3D și în randări (0, implicit: închise).
- **Intrare**: o lățime, o înălțime și direcția spre care e orientată: celulele de acolo rămân deschise, iar barele lor lipsesc.

Cifrele: celulele după umplutură, ariile de sticlă și opace, barele și lungimea lor, nodurile după câte bare se întâlnesc în ele, **Panouri distincte** (câte forme diferite sunt de tăiat), amprenta, suprafața, volumul închis, planeitatea înainte și după și cât de departe de cupolă se abate cel mult. Sunt orientative.

Setările sistemului unei cupole (rețea, planeitate, bare, panouri, umplutură) sunt ale **tipului** ei, comune cupolelor de acel tip; forma, mărimea, intrarea și celulele alese sunt ale ei. Selectează o cupolă: fișa ei arată cifrele, **Configurează…** deschide configuratorul pe ea (**Aplică** o schimbă pe loc), iar **Alege celule** dă celulei pe care dai clic umplutura aleasă alături (**Umplutura următoare** trece prin sticlă, opac, deschis și aerisire; **Cum spune regula** dă celula înapoi regulii). Fiecare clic e un pas de anulare, iar o celulă aleasă își păstrează umplutura când cupola se reconstruiește.

În IFC o cupolă e un IfcElementAssembly cu barele (IfcMember), panourile (IfcPlate) și nodurile ei; fiecare își păstrează GlobalId-ul când o schimbare păstrează celulele (o altă deschidere sau săgeată).

![Configuratorul cupolei: o semisferă geodezică, previzualizarea și cifrele ei](shots/studio-dome-dialog.webp)

![O cupolă Voronoi cu panouri plane, celulele orientate spre nord opace](shots/studio-dome-3d.webp)

![Fișa unei cupole](shots/studio-dome-properties.webp)

## Rețele din alte programe

**Fișier → Importă → Importă rețea (OBJ, STL, glTF, PLY, DAE)…** aduce o rețea ca referințe pe care le vezi și la care te prinzi. Un fișier OBJ, STL sau PLY nu spune în ce unitate e și care axă e în sus, așa că Lapin întreabă. O referință se mută, se rotește, se oglindește și se copiază așa cum e, ca orice element. Ca să-i schimbi forma, selecteaz-o și apasă **Fă solid Studio**. Primește apoi împinge/trage, racordări, booleene și ceilalți pași. Aceeași unealtă merge pe pereți, plăci, acoperișuri și elemente din fișiere IFC. Un element din bucăți care se ating (pantele unui acoperiș, pe coame și coame de șold, învelitoarea pe căpriori, straturile unui perete) devine un singur solid închis, cu același volum, așa că un corp de tăiere îl taie. La fel o rețea ale cărei corpuri se întâlnesc doar pe o muchie sau într-un colț: fiecare rămâne închis acolo. O rețea se desenează cum o are fișierul: unde booleana unui program de modelare a lăsat triunghiuri suprapuse în același plan (des în modelele exportate din Blender), triunghiurile acelea se desenează așa cum sunt, niciodată unite într-o față care să treacă peste o deschidere.

## Fișiere STEP din programe CAD

**Fișier → Importă → Importă STEP…** aduce solidele unui fișier STEP (`.step` sau `.stp`, AP203, AP214 ori AP242, cum îl scriu FreeCAD, Inventor, SolidWorks, Fusion și majoritatea programelor CAD) ca solide Studio pe care le poți împinge, trage, racorda și tăia de îndată. Fiecare solid ajunge unde îl așază fișierul: o piesă folosită de mai multe ori într-un ansamblu intră o dată pentru fiecare loc, rotită cum o rotește ansamblul. Unitatea fișierului se citește din el (milimetri, metri, inchi…), deci nu se întreabă nimic. Solidele merg pe nivelul din față, ca un singur grup cu numele fișierului, într-un singur pas de anulare, fiecare cu numele piesei lui și în culoarea ei.

STEP descrie fețele pe suprafețe exacte: planele, cilindrii, conurile, sferele, torii și suprafețele B-spline se citesc, cele curbe la fel de fin ca orice curbă a modelului: o muchie e tăiată în aceleași bucăți pentru ambele fețe de lângă ea, așa că fiecare solid intră închis. Ca orice curbă din Lapin, bucățile unei fețe rotunde au colțurile pe curbă, deci o piesă rotundă intră puțin mai mică decât cea exactă din fișier (cam 1 % la un cilindru mic, până la cam 2 % la o bilă sau un tor mic, mult mai puțin la cele mari), iar o scobitură rotunjită puțin mai mare; intră oricum. Fiecare față e orientată cum spune fișierul, așa că un buzunar sau un gol își scade volumul; un fișier ale cărui fețe nu se potrivesc între ele e întors cu fețele în afară. După import, Lapin spune ce a citit: câte fețe, câte citite așa cum le are fișierul, pe cele desenate doar aproximativ (o muchie pe o curbă pe care Lapin nu o citește e desenată dreaptă) și pe cele lăsate deoparte, fiecare cu motivul. Ca la un fișier IFC, un solid pe care Lapin nu îl poate reproduce întreg (o față lăsată deoparte sau peste 50.000 de triunghiuri) rămâne referință: îl vezi și te prinzi de el, iar **Fă solid Studio** îl face editabil când vrei. Alege **Ca: referințe** în fereastră ca să rămână toate solidele referințe. Lapin doar citește fișierul; ca să trimiți solide în sens invers, folosește **STEP** din **Exportă IFC, Fragments sau BOS…** (vezi [Import și export](import-export.md)).

![Importă STEP: o placă, patru stâlpi și o bilă dintr-un fișier STEP, ca solide Studio](shots/studio-step-import.webp)

## De la 3D la BIM

Modelează liber întâi și spune după aceea ce este fiecare solid. Selectează solide Studio, rețele importate sau corpuri din alte programe (un grup sau o componentă selectată e o singură unitate, clasificată ca un singur element) și apasă **Studio → BIM → Clasifică și convertește** (literele BF). Lapin citește fiecare după forma lui:

- o **placă**, subțire în ambele sensuri față de cele două laturi mari: **în picioare**, perete; **culcată**, placă de planșeu; **înclinată**, acoperiș;
- o **bară**, cel puțin de două ori mai lungă decât e de lată sau de înaltă: **verticală**, stâlp; **orizontală**, grindă; **înclinată**, element de structură (o contravântuire, un căprior);
- orice altceva e un **bloc**: un proxy, forma lui nu spune nimic.

O placă subțire în picioare în interiorul unui perete (un solid în formă de perete selectat sau un perete nativ) e citită ca **ușă** când stă pe baza peretelui, altfel ca **fereastră**.

Fiecare rând arată clasa propusă și cât de sigur e Lapin: cât din cutia lui umple solidul, cât de limpede e subțire sau lung și cât de drept stă. Un rând sub 60 % pornește nebifat, ca să te uiți întâi la el. Un solid deja clasificat (de tine sau de fișierul lui) își păstrează clasa. Poți schimba orice clasă din listă: sunt oferite și ușa, fereastra, fundația, finisajul și celelalte clase ale unui solid Studio.

Un grup sau o componentă e un singur rând, cu piesele citite împreună: mai multe piese care fac un bloc, sau care umplu puțin din cutia lor (blatul unui birou pe laturile lui), sunt propuse ca **Mobilier**. **Clasifică** îi dă grupului clasa, așa că extrasele și IFC îl iau ca un singur element al acelei clase (vezi [Un grup ca un singur element](groups.md#un-grup-ca-un-singur-element-clasa-lui-ifc)). Un grup nu e făcut niciodată nativ.

![Clasifică și convertește, fiecare cutie cu clasa propusă de forma ei](shots/studio-bimify-dialog.webp)

**Clasifică** dă fiecărui solid bifat clasa lui: cantitățile, prioritatea la tăiere și exportul IFC o urmează. Unde **Nativ** e bifat, un perete, o placă, un acoperiș, un stâlp sau o grindă devine și element nativ Lapin, editabil ca unul desenat cu unealta lui, cu același GlobalId. O placă înclinată clasificată acoperiș devine un acoperiș cu o singură apă: panta ei, streașina pe muchia ei de jos, capătul de sus și streașina tăiate perpendicular pe pantă ca ale plăcii, un strat cât grosimea plăcii, din materialul ei; o placă înclinată în două direcții sau care nu e o cutie rămâne solid clasificat. O ușă sau o fereastră devine una adevărată: se taie un gol prin peretele nativ în care stă (unul făcut nativ în același clic sau unul care era deja), cât de lat și de înalt e solidul, de la fața lui de jos, umplut cu primul tip de ușă sau fereastră al proiectului la acea mărime, cu GlobalId-ul solidului. Una care nu stă în niciun perete nativ drept sau nu încape în el rămâne solid clasificat și spune de ce. Devine nativ doar când elementul nativ este solidul cu cel mult 1 mm și 0,5 % din volum diferență, ca la un element IFC importat; altfel solidul rămâne, clasificat, iar rezultatul spune de ce (o margine teșită, un corp care nu e prismă). Un solid dintr-o operație booleană, o piesă plasată și pereții unei cutii sunt clasificați, dar nu devin nativi. O schiță pe plan folosită doar de solid pleacă odată cu el. Totul e un singur pas de anulare.

![Ce a fost clasificat și făcut nativ](shots/studio-bimify-result.webp)

### Layere după clasa IFC

Bifează **Pune-le pe layere numite după clasa lor IFC** în dialog și fiecare element clasificat merge și pe layerul clasei lui: pereții pe **Walls**, plăcile pe **Slabs**, ușile pe **Doors**, ferestrele pe **Windows**, acoperișurile pe **Roofs**, stâlpii pe **Columns**, grinzile pe **Beams** și așa mai departe. Layerele care lipsesc sunt create. E oprit implicit: lasă-l oprit când layerele tale sunt pe clădiri, niveluri sau specialități.

**Gestionare → Layere după clasa IFC** (și sub **Studio → BIM**) ține corespondența. Schimbă numele unui layer în tabel, adaugă o clasă sau **Importă CSV…** un fișier cu rânduri `ClasăIfc,Nume layer`, câte unul pe clasă (de exemplu `IfcWall,Pereți`, `IfcSlab,Plăci`); **Exportă CSV…** scrie corespondența proiectului ca s-o dai mai departe. **Aplică selecției** sau **Aplică tuturor elementelor** mută elementele deja clasificate, și pe cele importate: se schimbă doar layerul lor, niciodată clasa sau altceva. O clasă care nu e în corespondență își păstrează layerul. **Corespondența lui Lapin** aduce înapoi valorile implicite.

![Layere după clasa IFC, corespondența și elementele mutate](shots/class-layers-dialog.webp)

Layerul unui element apare și în proprietățile lui (**Strat**). Sunt layerele proiectului, cele din **Desen → Layere**: oprește un layer acolo și elementele lui sunt ascunse în toate vederile. Exportul IFC scrie fiecare layer ca IfcPresentationLayerAssignment, iar un import IFC citește layerele altui program pe elementele lui.

## Booleene

**Scade**, **Unește** și **Intersectează** combină orice elemente, primul selectat fiind ținta. Uneltele rămân editabile, iar rezultatul le urmează. **Arată operanzii** arată uneltele ascunse ale unei uniri, ca să le editezi. **Anulează operația** separă din nou elementele.

Fără nimic selectat, scrie `SUBTRACT` și dă clic pe elementul de tăiat (un solid sau un perete), apoi pe elementele cu care îl tai, în 3D sau într-un plan, și apasă <kbd>Enter</kbd>.

**Copierea păstrează ce vezi.** Un solid copiat fără solidul care îl taie (Copiază, Oglindește cu copie, o matrice, Copiază pe niveluri) rămâne tăiat la fel: copia ia cu ea o copie a solidului care taie, care doar taie și nu se desenează, așa că arată ca originalul și nu mai are nevoie de solidul care tăia originalul. Selectează solidul tăiat: **Operațiile** din Proprietăți îl arată. Copiază și solidul care taie și copia lui rămâne un solid de sine stătător, ca originalul.

**Aplică operația** (**Modifică → Operații cu solide**, sau legătura de lângă **Anulează operația** din Proprietăți) păstrează rezultatul unui solid așa cum este acum: operațiile dispar și devine un solid din corpul lui, cu același id, nume, clasă și material. Solidul care l-a tăiat rămâne și poate fi șters; uneltele ascunse ale unei uniri pleacă odată cu operația. Pașii și schița nu se mai pot edita, deci aplică doar când forma e definitivă. Un perete sau alt element de construcție își păstrează operațiile vii, ca să rămână perete.

## Piese și familii

O **piesă** (ceea ce se numea **familie**) este un solid propriu cu parametri, așezat de câte ori ai nevoie, din **Studio → Piese…**. Vezi pagina Familii pentru manager și pagina Piese: selectează un obiect al ei și apasă Tab ca s-o editezi pe loc.

## Piese

Selectează în 3D un solid sau o piesă plasată și apasă **Tab**, dă dublu clic pe ea sau folosește **Studio → Părți → Editorul de piese**: restul modelului se estompează, navigatorul arată originea, corpurile, schițele și pașii, Parametri iau locul proprietăților, iar o bară cu uneltele de schiță, extrudare, racordare și altele stă deasupra vederii. Vezi pagina Piese.
