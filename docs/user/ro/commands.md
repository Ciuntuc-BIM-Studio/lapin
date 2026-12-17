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
