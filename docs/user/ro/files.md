---
title: Fișiere, versiuni și recuperare
order: 120
summary: Salvezi și deschizi proiecte, pornești proiecte noi din șabloanele tale, copiezi și lipești elemente dintr-un proiect în altul, recuperezi lucrul nesalvat după o cădere și păstrezi versiuni în fișierul proiectului.
---

<!-- video files -->

## Salvare și deschidere

**Fișier → Salvează** (<kbd>Ctrl</kbd> <kbd>S</kbd>) scrie un fișier `.lapin`, iar **Fișier → Deschide…** (<kbd>Ctrl</kbd> <kbd>O</kbd>) deschide unul.

Dacă fișierul e deja deschis într-o altă fereastră Lapin pe acest calculator, Lapin spune asta înainte să-l deschidă: salvarea în ambele ferestre scrie munca uneia peste a celeilalte. **Cancel** îl lasă nedeschis aici; **OK** îl deschide oricum. Un Lapin care s-a închis (sau s-a oprit brusc) nu contează.

- **Aplicația desktop.** Fișierul se salvează unde alegi.
- **În browser, Chrome și Edge.** Lapin salvează de fiecare dată în același fișier.
- **În browser, Safari și Firefox.** Fiecare salvare cere numele fișierului într-o căsuță mică, cu numele proiectului completat, și descarcă fișierul.

Orice export și orice fișier salvat de Lapin cere întâi numele, cu numele proiectului ca sugestie: dialogul de salvare al desktopului, în Chrome și Edge dialogul de salvare al browserului, în celelalte browsere căsuța Lapin.

Un fișier `.lapin` ține tot proiectul: modelul, vederile, planșele, materialele cu imaginile lor proprii și versiunile.

**Copia de dinainte.** În aplicația desktop, fiecare salvare peste un fișier păstrează lângă el fișierul așa cum era înaintea acelei salvări, cu `.bak` adăugat la nume: salvarea lui `casa.lapin` păstrează copia de dinainte ca `casa.lapin.bak`. E o singură copie, înlocuită la fiecare salvare. Dacă o salvare a ieșit greșit (s-a salvat alt model sau fișierul nu se mai deschide), redenumește `casa.lapin.bak` cu un nume al lui, terminat în `.lapin`, de exemplu `casa-inainte.lapin`, și deschide-l. Browserul nu păstrează o astfel de copie: acolo fiecare salvare e un fișier al ei.

## Șabloane de proiect

Un șablon e configurarea unui proiect fără modelul lui, ca tipurile și setările pe care le faci o dată să pornească orice proiect nou. **Fișier → Salvează ca șablon…** păstrează proiectul deschis sub un nume: tipurile de pereți, planșee, uși, ferestre, scări, tavane și structură, materialele și profilele, unitățile și standardele de desen (stiluri de text, de cote și de etichete, straturi), stilurile de vedere, etajele, vederile, planșele și cartușele, iar din informațiile proiectului ce ține de birou (proiectantul, cine semnează). Nu păstrează niciun element (niciun perete, niciun desen, nicio încăpere), nicio problemă sau observație, niciun deviz sau grafic și nici informațiile proprii lucrării (numărul, beneficiarul, amplasamentul și autorizația).

Pentru un proiect deja început, **Fișier → Importă → Importă tipuri dintr-un proiect…** aduce doar tipurile pe care le alegi din alt `.lapin`, cu materialele lor, și lasă acel fișier cum era: vezi [Tipuri din alt proiect](extensions.md#tipuri-din-alt-proiect).

**Fișier → Nou din șablon…** (și pe ecranul de start) arată șabloanele, primul fiind **Implicit Lapin**. **Proiect nou** pe un rând pornește un proiect din el: nu are încă fișier și are GlobalId-uri proprii. Alege un șablon în stânga rândului său sau în **Fișier → Preferințe… → General → Proiecte noi**, iar **Fișier → Proiect nou** pornește de fiecare dată din el; **Implicit Lapin** revine la pornirea proprie a lui Lapin.

![Șabloane de proiect: implicitul Lapin și ale tale](shots/project-templates.webp)

- **Aplicația desktop.** Șabloanele sunt fișiere `.lapin` în dosarul tău Lapin, păstrate împreună cu preferințele tale.
- **În browser.** Șabloanele se păstrează în browser: exportă-le ca să ai un fișier.

**Exportă** salvează un șablon ca fișier `.lapin`, de copiat pe alt calculator sau de împărțit cu un birou, iar **Importă…** îl aduce înapoi. Merge și fișierul `.lapin` al oricărui proiect: modelul lui e lăsat deoparte. **Nou dintr-un fișier…** pornește un proiect dintr-un astfel de fișier fără să-l păstreze.

## Recuperarea lucrului nesalvat

Lapin îți păstrează lucrul nesalvat pe măsură ce lucrezi. Dacă aplicația sau calculatorul se oprește înainte să salvezi, ecranul de start îți oferă data viitoare să-l recuperezi.

## Salvare automată

**Fișier → Preferințe → Limbă și proiecte noi → Salvare → Salvare automată** salvează un proiect cu modificări nesalvate în propriul lui fișier la fiecare 5, 10, 15 sau 30 de minute. Implicit e oprită. Funcționează în aplicația desktop, după ce proiectul are un fișier: salvează o dată un proiect nou cu **Fișier → Salvează ca…**, iar de acolo salvarea automată ține fișierul la zi și spune în treacăt *Autosaved*. Cât rulează un import nu se salvează nimic. În browser fiecare salvare e o descărcare, așa că salvarea automată nu rulează acolo; jurnalul de recuperare de mai sus îți păstrează în continuare lucrul.

## Versiuni

O versiune e proiectul așa cum e în clipa în care îl salvezi ca versiune: înaintea unei întâlniri cu beneficiarul sau la sfârșitul unei faze de proiectare. Deschide **Fișier → Salvează o versiune…** sau **Gestionare → Versiuni**.

![Versiuni: salvezi proiectul așa cum e acum](shots/versions.webp)

Versiunile stau în fișierul proiectului, iar părțile pe care o versiune le are în comun cu proiectul se păstrează o singură dată. Din listă poți:

- redenumi o versiune;
- o aduce la starea curentă, cu o revizie;
- o compara cu proiectul, element cu element;
- o restaura, ca un singur pas pe care îl poți anula;
- o exporta sau deschide separat;
- o șterge.

## Copiere și lipire, și între proiecte

Selectează elemente și apasă <kbd>Ctrl</kbd> <kbd>C</kbd> (sau **Edit → Copy the selection**), deschide alt proiect, în aceeași fereastră sau în alta, și apasă <kbd>Ctrl</kbd> <kbd>V</kbd> (**Edit → Paste**). Conturul a ce ai copiat urmează cursorul de la punctul lui de bază, colțul cel mai de jos în plan: dă clic unde vrei să ajungă sau apasă <kbd>Enter</kbd> ca să-l pui unde era. <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>V</kbd> (**Edit → Paste in place**) îl pune imediat la coordonatele lui. Lipirea e un singur pas pe care îl poți anula.

![Lipire: pereții copiați pe cursor, în alt proiect](shots/clip-paste.webp)

- **Ce vine.** Elementele selectate cu ce găzduiesc (goluri, uși, ferestre), părțile lor, finisajele unei încăperi și etichetele și cotele care numesc doar elemente copiate. Vin și tipurile lor, seturile de straturi, materialele, profilele și stilurile de text și de cotă ale textelor copiate.
- **Ce are deja proiectul.** Un material cu același nume e al proiectului. Un tip la fel cu unul al proiectului e acela; un tip cu același nume, dar altfel, vine ca „Nume (2)”. Un stil de text sau de cotă cu același nume e al proiectului.
- **Pe ce nivel.** Din alt proiect, fiecare element merge pe nivelul cu același nume când proiectul are unul, altfel pe nivelul activ, la aceeași înălțime peste el. În același proiect merge pe nivelul activ, așa că poți copia o încăpere și o poți lipi la etajul de deasupra. Formele desenate merg pe planul acelui nivel sau pe vederea activă, când au fost desenate pe o secțiune, o fațadă sau o planșă.
- **Într-o vedere de desen.** Formele desenate merg pe vederea de desen, iar elementele modelului vin ca desenul pe care l-a făcut din ele planul, secțiunea sau fațada în care le-ai copiat: linii, arce și hașuri într-un grup, elementele rămânând unde erau (vezi [Păstrarea unui detaliu din model într-o vedere de desen](drafting.md#pastrarea-unui-detaliu-din-model-intr-o-vedere-de-desen)).
- **Pe o planșă.** Pe o planșă sau pe hârtia ei deschisă cu **Annotate**, lipirea merge pe hârtia planșei: ce a fost desenat pe o planșă își păstrează mărimea, iar ce a fost desenat într-o vedere (desen și elementele modelului ca desenul lor) e scalat după scara acelei vederi, ca să se tipărească la mărimea la care se tipărea (vezi [Lipirea pe o planșă](drafting.md#lipirea-pe-o-plansa)). Elementele modelului însele nu ajung niciodată pe o planșă.
- **Ce nu vine.** Nivelurile însele, o legătură cu un element pe care nu l-ai copiat (îmbinarea unui perete cu un perete rămas în urmă), extrasele, planurile de faze și regulile de cost. Fiecare copie are un GlobalId nou. Un element al cărui modul nu există în ediția ta de Lapin e lăsat deoparte, iar Lapin spune ce a lăsat deoparte.

Copia ajunge în clipboardul sistemului ca text, așa că trece dintr-o fereastră a aplicației desktop în alta și dintr-un tab de browser în altul. Fără nimic selectat sau într-un câmp de text, <kbd>Ctrl</kbd> <kbd>C</kbd> și <kbd>Ctrl</kbd> <kbd>V</kbd> copiază și lipesc text ca întotdeauna. Dacă browserul nu-i dă voie lui Lapin să citească clipboardul, o lipire în aceeași fereastră ia tot ce ai copiat ultima dată acolo.

## Anulare

<kbd>Ctrl</kbd> <kbd>Z</kbd> anulează, iar <kbd>Ctrl</kbd> <kbd>Y</kbd> sau <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>Z</kbd> reface. Pictogramele **Anulează** și **Refă** din bara de sus, lângă numele Lapin, fac același lucru în orice mod al interfeței, iar indicația lor spune ce anulează; la fel paleta de comenzi (<kbd>Ctrl</kbd> <kbd>K</kbd>, scrie „anulează”).
