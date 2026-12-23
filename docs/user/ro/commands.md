---
title: Comenzi și cuvintele liniei de comandă
order: 81
summary: Un singur set de comenzi de desenare și modelare, scrise cu numele din AutoCAD sau din Rhino, pornite din Desen sau din Studio, la fel în orice vedere.
---

## Un singur set de comenzi

Desenarea în Lapin este un singur set de comenzi, fie că desenezi un plan, schițezi pe o față în 3D sau definești o piesă. **Desen** și **Studio** pornesc aceleași comenzi: **Linie** din fila Desen, **Linie** din fila Studio, <kbd>L</kbd>, **LINE** și **Line** din Rhino sunt unul și același lucru. Desenezi cu butoanele sau scrii un cuvânt pe linia de comandă și apeși <kbd>Enter</kbd>.

Numele din Rhino sunt **sinonime** alături de cele din AutoCAD: nu înlocuiesc niciodată un cuvânt pe care îl scrii deja. <kbd>L</kbd> rămâne Linie și <kbd>A</kbd> rămâne Arc, iar cuvintele date de tine propriilor comenzi (**Fișier → Preferințe → Scurtături**) se păstrează. Tabelul de mai jos arată fiecare comandă cu cuvintele ei; scrie oricare dintre ele, cu majuscule sau nu.

<!-- commands -->

**Push/Pull** răspunde cuvântului **PushPull** (și este <kbd>PU</kbd> din fila Studio). **Booleenele** iau selecția: cu solide Studio selectate, **BooleanUnion**, **BooleanDifference** și **BooleanIntersection** (sau **UNION**, **SUBTRACT**, **INTERSECT**) fac operația booleană vie din Studio, primul solid fiind ținta; cu forme desenate selectate, într-o vedere, le adună, le scad și le intersectează.

**MOVE** în vederea 3D, cu o muchie, un colț sau o linie de-a curmezișul unei fețe aleasă (**Selectează fețe și muchii**), o mută, cu fețele din jur după ea; **MOVEEDGE** și **MOVEVERTEX** (**MoveEdge** și **MoveVertex** din Rhino) fac la fel, iar fără nimic ales deschid filtrul și mută ce alegi apoi ([Mutarea muchiilor și vârfurilor](studio.md#mutarea-muchiilor-și-vârfurilor)).

## Ajutor pe linia de comandă

Scrie **HELP** și apasă <kbd>Enter</kbd>: te întreabă ce comandă, iar tu scrii cuvântul ei (oricare dintre cuvintele ei, și cele din Rhino, ca `Sweep1`) și apeși <kbd>Enter</kbd>. Scrie apoi cuvintele comenzii, unde merge și ce cere, întrebare după întrebare. <kbd>Enter</kbd> fără niciun cuvânt arată toate comenzile cu cuvintele lor. `?loft` o face dintr-o dată. Cuvintele sunt aceleași pe care le sugerează linia de comandă în timp ce scrii: sugestia unei comenzi arată celelalte cuvinte ale ei și tasta butonului ei.

![HELP Sweep1 în istoricul comenzilor: cuvintele comenzii, unde merge, ce cere](shots/commands-help.webp)

## Fila Studio și fila Desen

Grupul **Desenează** din fila **Studio** pornește comenzile de mai sus:

- **Linie**, **Dreptunghi**, **Cerc**, **Paralelă** și **Polilinie**, **Arcul prin 3 puncte**, iar **Taie**, **Prelungește** și **Racordare** sub **Editări de schiță**, în vederea din fața ta: într-un plan, o secțiune sau o fațadă sunt comenzile filei Desen, desenând în acea vedere; pe un plan de lucru în 3D desenează pe el.
- **Introducerea directă**, un buton lângă ele, e comutatorul dintre desenarea lor în felul SketchUp și ca comenzi CAD ([mai jos](#introducere-directă)). Pornită în vederea 3D, butoanele Linie, Dreptunghi, Cerc și Ofset desenează direct pe fața de sub cursor, ca în SketchUp ([Schițare în 3D](studio.md#schițare-în-3d)).
- Tastele lor, <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KA</kbd> și <kbd>KO</kbd>, rămân cum erau.

## Introducere directă

**Introducerea directă** e un comutator peste aceleași comenzi, nu alte unelte: **Studio → Desenează → Introducere directă**, plus un buton pe eticheta planului de lucru și pe cea a unei unelte care desenează în 3D. Se păstrează pentru acest calculator: pornită pentru vederea 3D și oprită pentru vederile 2D până o schimbi (comutatorul din fața ta e cel al vederii în care ești).

- **Pornită, în vederea 3D**, Linie, Dreptunghi, Cerc și Ofset (din oricare filă, scrise ca `L`, `REC`, `C`, `O` sau `LINE`, ori cu <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KO</kbd>) desenează în felul SketchUp: cursorul deduce capete, mijloace, muchii și axele roșie, verde și albastră din plan (săgețile blochează una), iar o valoare se scrie fără să dai clic într-o casetă. O formă închisă primește îndată săgeata de împinge/trage. Peste o față plană, fața e planul; cu un plan numit ca plan de lucru (**CPLANE**, **Alege o față**, un plan de referință selectat) desenează pe el. Ofsetul lucrează pe o față, deci pe un plan numit e comanda OFFSET însăși. Cât o schiță e deschisă (Schiță pe față, schița unei piese sau a unui contur) rămân comenzile CAD, care îi păstrează constrângerile.
- **Oprită**, sunt doar comenzile CAD: capturile, ortogonalul și urmărirea unui plan pe planul de lucru, și valorile tastate ale liniei de comandă. Doar unul dintre cele două feluri de captură merge odată.
- **Valorile tastate** au două feluri, iar introducerea directă alege care citește ce scrii la un colț sau la o lungime:

| Scrii | Oprită (linia de comandă) | Pornită |
|---|---|---|
| `1200,600` după primul colț al unui dreptunghi | colțul opus la x 1200, y 600 | un dreptunghi de 1200 lățime și 600 înălțime, spre cursor |
| `@1200,600` | dimensiunea față de primul colț | la fel |
| `1200<30` după primul punct al unei linii | un punct la 1200 și 30° față de origine | următorul punct, la 1200 pe 30° de ultimul |
| `r300` pentru un cerc | nu se citește | o rază de 300 |
| `1200` | o distanță spre cursor | la fel |

`@` și `#` înseamnă mereu cel al liniei de comandă, orice ar spune comutatorul.

![Introducerea directă pornită: RECTANGLE cu primul colț pus și dimensiunea scrisă 3 m, 2 m; eticheta arată comutatorul apăsat](shots/commands-direct-input.webp)

## Planuri de lucru în 3D

În vederea 3D o comandă desenează pe un **plan de lucru**, iar o singură etichetă sus spune care: *Plan de lucru: Parter · Automat*.

- **Automat**, ca planul de construcție automat din Rhino și fețele din SketchUp: când niciun plan nu e numit, primul punct al comenzii alege planul. Deasupra unei fețe plane a modelului, eticheta numește deja planul feței (*Perete 1, fața de sud*); dai clic, iar linia, dreptunghiul sau cercul se desenează pe fața aceea. În spațiul gol este cota nivelului activ. Planul ales rămâne pentru comanda aceea și pentru cele de după ea; <kbd>Esc</kbd> fără nicio comandă pornită revine la automat. Ține <kbd>Shift</kbd> la primul clic ca să păstrezi planul folosit înainte.
- Planul unei fețe se face o singură dată. Când alegi din nou aceeași față (prin planul automat, **Alege o față** din etichetă, **Plan pe față** sau **Schiță pe față** din Studio), se găsește planul care stă deja acolo, în loc să se facă altul.
- **CPLANE** (cuvântul din Rhino, sau **WP**) numește planul, prin cuvintele lui cheie: **Face** (clic pe o față plană), **3Point** (originea, un punct pe axa x, un punct pe plan), **View** (perpendicular pe direcția camerei în 3D; într-un plan, o secțiune sau o fațadă, planul vederii), **Elevation** (planul pe care e desenată o fațadă: North, South, East sau West), **Offset** (paralel cu planul pe care desenezi acum, la o distanță), **World** (**Top**: cota nivelului; **Front** și **Right**: prin origine), **Named** (un plan de referință al proiectului, după nume sau după numărul din listă), **Previous** și **Auto** (<kbd>Enter</kbd>). Un plan numit rămâne până la **×** din etichetă. **Privește planul** întoarce vederea drept spre el, **Deschide în 2D** îl deschide ca vedere. Într-un plan sau o secțiune, CPLANE deschide planul pe care îl face. **UCS** își păstrează sensul în planuri.
- Studio → **Planuri de lucru** are **Plan de lucru (CPLANE)** lângă celelalte feluri de a face un plan.

![Planul de lucru automat: primul punct pe fața peretelui i-a luat planul, iar eticheta îl numește](shots/commands-work-plane.webp)

### Curăță planurile nefolosite

Înainte de această versiune, alegerea unei fețe făcea un plan nou la fiecare clic. **Gestionare → Curăță planurile nefolosite** (și sub Studio → **Planuri de lucru**) arată planurile de referință pe care nu e desenat, găzduit sau blocat nimic și pe care nu le arată nicio planșă. Bifează-le pe cele de șters și apasă **Șterge bifatele**: o anulare le aduce înapoi. Lapin nu face asta niciodată singur.

![Curăță planurile nefolosite: planurile pe care nu le folosește nimic, bifate](shots/commands-purge-planes.webp)

## Găzduit sau liber

Ce e desenat pe un plan de referință se mută cu el: mută sau rotește planul (din Proprietăți, cu gizmo-ul) și liniile lui și solidele Studio schițate pe el merg și ele. Un plan făcut pe fața unui element (de planul de lucru automat, **CPLANE Face**, **Alege o față** sau **Schiță pe față**) este **găzduit** de fața aceea: mută sau rotește peretele, ori fă-l mai gros, și planul își urmează fața, cu tot ce e pe el, în același pas de anulare. Dacă fața nu mai există (peretele a fost șters), planul rămâne unde era, iar solidele de pe el spun asta.

Proprietățile arată asta pe un singur rând, pentru o formă desenată, un solid, un plan și un element legat de o axă sau de un plan: **Găzduit pe**, cu numele elementului și al feței (ca *Brick wall 285, south face*, planul pe care e desenat), și două butoane.

- **Eliberează** (comanda **DISSOCIATE**, sau **LetGo**): rămâne exact unde este și nu mai urmează. Formele și solidele trec pe un plan liber al lor (care nu apare printre planurile de referință); un solid își ia cu el toată schița, și golurile. Un plan eliberat nu-și mai urmează fața; un element se dezleagă.
- **Găzduiește pe…** (comanda **REHOST**, sau **HostOn**): dă clic pe o față plană în vederea 3D sau scrie numele ori numărul unui plan de referință. Ce stă pe planul acela (la cel mult 1 mm, rotit cu mai puțin de 0,1°) este găzduit pe el și îl urmează de acum. Dacă e mai departe, Lapin spune cât și îl lasă; scrie întâi **P** (**Project**) la prompt și este mutat pe plan de-a lungul normalei lui.

Fiecare este un singur pas de anulare, iar formele și solidele își păstrează identitatea (GlobalId-urile). Proiectele salvate înainte de această versiune își păstrează planurile cum erau: planul unei fețe făcut atunci rămâne liber până îl găzduiești.

![Găzduit sau liber: schița de pe fața peretelui, Proprietățile arătând Găzduit pe, cu Eliberează și Găzduiește pe…](shots/commands-hosted.webp)

## Comenzile 3D în orice loc

**EXTRUDE**, **REVOLVE**, **SWEEP** și **LOFT** (și cuvintele Rhino **ExtrudeCrv**, **Revolve**, **Sweep1**, **Loft**) cer aceleași lucruri oriunde le rulezi. Locul în care ești hotărăște ce fac: în model un solid Studio, în editorul de piese un corp al piesei, cu **NEW**, **J** (Join, îmbină), **CUT** (tăiere) și **INT** (Intersect, intersectează) drept cuvinte-cheie ([Editorul de piese](studio-parts.md#editorul-de-piese)). Booleenele fac la fel: solide Studio în model, corpurile piesei în editorul de piese. **SWEEP** merge și de-a lungul muchiilor altui element alese în 3D, urmându-l când se schimbă ([Cum faci un solid](studio.md#cum-faci-un-solid)).

## Salvează ca piesă și înapoi

**SAVEPART** (cuvântul Rhino **Block**) face din selecția făcută pe loc o singură piesă plasată; **EXPLODEPART** (**ExplodeBlock**) o dă înapoi ca solide și elemente obișnuite. **EXPLODE**, cu doar piese plasate selectate, face la fel. Ambele sunt descrise în [Salvează ca piesă și explodează piesa](studio-parts.md#salveaza-ca-piesa-si-explodeaza-piesa).
