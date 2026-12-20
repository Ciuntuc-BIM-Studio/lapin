---
title: Variante de proiectare
order: 112.5
summary: Ține în același proiect alternative ale unei părți din proiect (două configurații de bucătărie, două volume), fiecare vedere și extras arătând varianta aleasă, compară-le, acceptă una; în IFC cea principală, sau toate variantele ca grupuri.
---

# Variante de proiectare

O variantă de proiectare este o alternativă a unei părți din proiect: o bucătărie cu insulă sau liniară, o fațadă cu două feluri de ferestre, două volume pentru o extindere. În loc să salvezi proiectul ca „varianta 1” și „varianta 2”, le ții pe amândouă în același proiect, le vezi una lângă alta pe aceeași planșă și hotărăști mai târziu.

Variantele unei părți formează un **set de variante** („Configurație bucătărie”). Dintr-un set se construiește o singură variantă: varianta **principală** a setului, proiectul așa cum este acum. Ce nu e în nicio variantă este **modelul principal**, comun tuturor variantelor: pereții exteriori, planșeele, scările.

## Un set și variantele lui

**Gestionare → Variante de proiectare…** (și în meniul **Proiect**) arată seturile proiectului. **Set nou de variante** face unul cu două variante, *Option 1* și *Option 2*, prima fiind principală. Fiecare set are variantele lui în ordine: redenumește una pe rândul ei, **Adaugă variantă**, **Duplică varianta** (o variantă nouă cu o copie a fiecărui element al celei alese, de modificat de acolo) sau **Șterge varianta** (cu elementele ei, după ce ești întrebat). Butonul rotund face o variantă principală.

![Gestionare → Variante de proiectare…: setul Kitchen layout cu cele două variante, Island principală](shots/design-options-dialog.webp)

Ca să desenezi o variantă, alege-o la **Editare** în dialog sau apasă creionul de pe rândul ei. Cât timp editezi o variantă, bara de stare o spune, iar tot ce desenezi intră în ea: pereți, uși, încăperi, mobilier, solide. Planurile și vederea 3D pe *Automat* arată acea variantă. Apasă crucea de lângă eticheta din bara de stare sau alege **Modelul principal** ca să desenezi din nou în modelul principal.

Elementele deja desenate intră într-o variantă cu **Mută în variantă…** din meniul de clic dreapta al unei selecții sau cu câmpul **Variantă de proiectare** din proprietățile lor; **Mută în modelul principal** le scoate. Un element își păstrează identitatea (GlobalId-ul) când intră într-o variantă sau iese din ea.

O ușă sau o fereastră își urmează peretele: într-un perete al unei variante este în acea variantă și nu poate fi pusă în alta. Într-un perete al modelului principal poate fi în orice variantă (o ușă nouă într-un perete existent).

## Variantele stau separat

Variantele aceluiași set nu se întâlnesc niciodată, fiindcă se construiește doar una:

- pereții lor nu se îmbină între ei, dar fiecare se îmbină cu pereții modelului principal pe care îi întâlnește;
- o încăpere dintr-o variantă e mărginită de modelul principal și de pereții variantei ei; o încăpere a modelului principal, de modelul principal și de variantele principale, deci aria ei e cea a proiectului de acum;
- un test de interferențe nu verifică o variantă față de altă variantă a aceluiași set.

Variantele din seturi diferite (o bucătărie și o fațadă) se întâlnesc ca orice elemente.

## Ce arată fiecare vedere

O vedere arată, pentru fiecare set, varianta **principală** (*Automat*, implicit) sau o variantă aleasă de tine: selectează vederea și deschide tabelul **Variante de proiectare** din proprietățile ei, la *2D / Vedere*. Două planuri ale aceluiași etaj, câte unul pe variantă, pe aceeași planșă, e felul obișnuit de a-i arăta unui client două configurații: duplică planul și alege cealaltă variantă în copie.

![Un plan pe Automat arată varianta principală, Island](shots/design-options-plan-a.webp)

![Tabelul Variante de proiectare al unui plan, pe Galley](shots/design-options-view.webp)

![Același etaj cu varianta Galley](shots/design-options-plan-b.webp)

Când faci principală altă variantă, se schimbă deodată toate vederile pe *Automat*, încăperile modelului principal și exportul IFC.

## Extrase și compararea variantelor

Un extras numără proiectul așa cum este acum: din fiecare set, varianta principală, cu modelul principal. Un extras pe câmpuri sau o antemăsurătoare poate lista în schimb o altă variantă, sau toate variantele unui set: selectează extrasul și alege în secțiunea **Variante de proiectare** din proprietățile lui, pentru fiecare set, *Automat (principala)*, o variantă, sau **Toate variantele**. Grupează rândurile după câmpul `option` (numele variantei; `optionSet` este al setului ei) și un singur extras arată variantele una lângă alta. Aceleași două sunt și fațete ale filtrelor și ale selecției rapide (**Variantă de proiectare**, **Set de variante de proiectare**), iar etichetele pot scrie `{option}`.

![Secțiunea Variante de proiectare a unui extras, pe Toate variantele](shots/design-options-schedule-choice.webp)

![Pereții grupați după varianta lor](shots/design-options-schedule.webp)

**Compară variantele** (butonul cu grafic de pe rândul unui set, în **Gestionare → Variante de proiectare…**) pune variantele unui set una lângă alta: pentru fiecare variantă, elementele ei pe tipuri (câte sunt, lungimea, aria și volumul lor), încăperile ei și aria lor, și, când ediția are devize și proiectul un deviz, cât costă elementele ei după prețurile acelui deviz. Modelul principal este același în toate variantele, așa că nu apare. Nimic nu se stochează: tabelul se calculează din model de fiecare dată când se deschide.

![Compară variantele: Island și Galley una lângă alta](shots/design-options-compare.webp)

Devizul pune preț doar pe variantele principale, cum le numără și extrasele.

## Acceptarea unei variante

Când alegerea e făcută, **Acceptă** (bifa de pe rândul unei variante) face din acea variantă model principal: elementele ei ies din set și își păstrează identitatea (GlobalId-urile), elementele celorlalte variante se șterg, setul dispare, iar vederile care alegeau una dintre variantele lui arată din nou totul. Lapin întreabă întâi, apoi salvează o versiune a proiectului, *Before accepting Kitchen layout*, ca celelalte variante să rămână la un **Restaurează** distanță (**Fișier → Salvează o versiune…**, vezi Versiuni). Acceptarea este un singur pas de anulare.

**Șterge setul** (coșul de lângă numele setului) este același lucru cu acceptarea variantei lui principale.

## IFC și alte exporturi

Exportul IFC scrie modelul principal și doar varianta principală a fiecărui set, așa că celelalte programe primesc proiectul așa cum este acum. Exporturile 3D ale întregului model (GLB, OBJ) fac la fel; un export făcut dintr-o vedere urmează ce arată vederea.

Cât timp proiectul are variante de proiectare, opțiunile exportului IFC oferă **Variante de proiectare: toate variantele, fiecare un IfcGroup**. Se scriu atunci toate elementele, fiecare variantă un IfcGroup numit după set și variantă („Kitchen layout: Galley”) care îi ține elementele, iar setul Lapin_Intent al fiecărui element își numește varianta (`designOptionSet`, `designOption`, `designOptionPrimary`). Celelalte programe desenează toate variantele una peste alta, de aceea nu este implicit; Lapin, citind fișierul înapoi, refăce seturile, cu aceleași variante, aceeași principală și aceleași elemente.
