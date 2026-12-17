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

## Ajutor pe linia de comandă

Scrie **HELP** și apasă <kbd>Enter</kbd>: te întreabă ce comandă, iar tu scrii cuvântul ei (oricare dintre cuvintele ei, și cele din Rhino, ca `Sweep1`) și apeși <kbd>Enter</kbd>. Scrie apoi cuvintele comenzii, unde merge și ce cere, întrebare după întrebare. <kbd>Enter</kbd> fără niciun cuvânt arată toate comenzile cu cuvintele lor. `?loft` o face dintr-o dată. Cuvintele sunt aceleași pe care le sugerează linia de comandă în timp ce scrii: sugestia unei comenzi arată celelalte cuvinte ale ei și tasta butonului ei.

![HELP Sweep1 în istoricul comenzilor: cuvintele comenzii, unde merge, ce cere](shots/commands-help.webp)

## Fila Studio și fila Desen

Grupul **Schiță** din fila **Studio** pornește comenzile de mai sus:

- **Linie**, **Dreptunghi**, **Cerc**, **Paralelă** și **Polilinie**, **Arcul prin 3 puncte**, iar **Taie**, **Prelungește** și **Racordare** sub **Editări de schiță**, în vederea din fața ta: într-un plan, o secțiune sau o fațadă sunt comenzile filei Desen, desenând în acea vedere; pe un plan de lucru în 3D desenează pe el.
- În vederea 3D fără plan de lucru (nicio față schițată, niciun plan de referință activ), butoanele Linie, Dreptunghi, Cerc și Ofset desenează direct pe fața de sub cursor, ca în SketchUp ([Schițare în 3D](studio.md#schițare-în-3d)).
- Tastele lor, <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KA</kbd> și <kbd>KO</kbd>, rămân cum erau.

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
