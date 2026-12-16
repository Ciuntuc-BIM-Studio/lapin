---
title: Lemn
order: 54
summary: Pereți pe cadre din lemn din configurator: montanți pe modul, tălpi, rigle, și fiecare ușă și fereastră încadrată după regulile ei.
---

## Pereți pe cadre din lemn

Un tip de perete poate fi construit pe cadre din lemn: **Wood → Timber frame** deschide configuratorul, cu tipurile de pereți ale proiectului în stânga. Bifezi **Timber frame** și miezul tipului se face din piese în loc de un singur strat: tălpile, montanții pe modulul lor, rândurile de rigle și, în jurul fiecărei uși și ferestre, montanții întregi, montanții de sprijin, buiandrugul și pervazul. Celelalte straturi (placarea, plăcile, gips-cartonul) rămân cum sunt, iar izolația umple golurile dintre piese.

![Configuratorul de cadre din lemn](shots/wood-frame.webp)

- **Presetări**: **nordică** (45 × 145 la 600 mm, C24) sau **românească** (50 × 150 la 625 mm, C24, un rând de rigle la 1,25 m). Orice câmp se poate schimba apoi.
- **Montanți, interax, clasă, tălpi, montanți de capăt, rânduri de rigle**. **Modulul de la** spune de unde pornește modulul montanților: de la începutul fiecărui perete sau de la originea proiectului, ca pereții unei fațade să-l aibă pe același.
- **Portant**: un perete despărțitor nu duce nimic și primește peste goluri o piesă culcată în loc de buiandrug.

## Uși și ferestre

Ușile și ferestrele rămân ale arhitectului: muți una sau îi schimbi tipul, și încadrarea ei o urmează. Cadrul se măsoară de la **golul brut**: ușa sau fereastra plus jocurile de montaj (lateral, sus, sub fereastră; ușa coboară până la placă).

Fiecare gol ia regula **treptei lui de lățime** (tabelul de sub **Openings**: până la 900 mm, până la 1800 mm, peste, implicit): montanții întregi și de sprijin pe fiecare parte, buiandrugul (niciunul, masiv, LVL sau lamelar, secțiunea și bucățile alăturate) și pervazul. În golul brut nu stă niciun montant; cei scurți de deasupra buiandrugului și de sub pervaz păstrează modulul, ca rosturile plăcilor să cadă tot pe montanți. Două goluri mai apropiate decât **spaletul minim** au un buiandrug comun și montanții întregi de la capete. Un gol prea aproape de capătul peretelui apare în proprietățile peretelui, nu se mută.

**Secțiunile tale.** Secțiunile montanților, buiandrugilor și grinzilor de planșeu au liste de presetări, dar poți scrie orice secțiune lățime × înălțime în mm (38x89 mm, 38x184 mm, 4.5x19.5 cm): lemnul care se vinde unde construiești. O secțiune scrisă o dată se salvează în proiect și apare din nou în toate listele, și la celelalte tipuri de pereți, și la regulile proprii ale golurilor. Un buiandrug e cât de lat sunt bucățile lui alăturate: când nu încap în miez (două bucăți de 45 mm într-un perete de 89 mm), cadrul pune câte încap, centrate, iar configuratorul și secțiunea **Wood** a golului o spun, cu ce e de schimbat; nimic nu e refuzat. Alege o secțiune mai îngustă (bucăți de 38 mm) sau mai puține bucăți ca să ai buiandrugul dorit.

Selectezi o ușă sau o fereastră: secțiunea **Wood** arată golul brut, regula pe care o ia și ce primește. Bifezi **Regulă proprie** ca doar golul acela să aibă alți montanți, alt buiandrug sau alt pervaz.

## Colțuri, plăci și elevația de cadru

- **Colțuri**: unde alt perete se oprește în capătul acestuia (colț cap la cap), peretele care trece primește **trei montanți** (unul după fața interioară a celuilalt), colț **California** (un montant culcat pe fața interioară, pentru placare) sau **doar montanții de capăt**. Un colț la 45° păstrează montanții de capăt ai ambilor pereți.
- **Îmbinări în T**: unde un perete se oprește în lungul acestuia, acesta primește **câte un montant de fiecare parte** a lui sau **montanți și rigle-scară** între ei.
- **Plăci**: bifezi un strat al alcătuirii (OSB, plăci fibrolemnoase, gips-carton) și îi dai mărimea foii: stratul se pune din foi verticale, cu rosturile pe modulul montanților, tăiate la golurile brute și de-a lungul coronamentului. **Wood → Boards schedule** numără foile fiecărui perete, aria netă și ce se taie.
- **Elevația de cadru**: în secțiunea **Wood** a unui perete pe cadre, butonul face o secțiune de-a lungul peretelui prin mijlocul miezului, la 1:20, cu toate piesele tăiate, cu un lanț de cote prin golurile brute, modulul montanților sub el și mărimea fiecărui gol brut. O pui pe planșă ca pe orice vedere.

**Montanții unui perete.** Cadrul este regula tipului, refăcută ori de câte ori se schimbă peretele; un perete poate totuși să difere de ea. Selectează peretele în elevația lui de cadru: fiecare montant are un mâner. Trage-l de-a lungul peretelui ca să-l muți, Ctrl/⌘-clic ca să-l scoți; montantul principal exterior și montantul de buiandrug exterior ale fiecărui gol au și ele un mâner, trase în afară sau înăuntru pentru mai mulți sau mai puțini (golul își păstrează atunci regula proprie, ca în secțiunea lui **Lemn**). Un montant care ar sta pe alt element e refuzat. **Resetează montanții** din secțiunea **Lemn** a peretelui îi pune înapoi pe modulul tipului. Un perete împărțit în două își păstrează montanții proprii pe părțile lui.

![O elevație de cadru cu peretele selectat: un mâner pe fiecare montant, un montant mutat de pe modul](shots/wood-frame-grips.webp)

## Pereți cu montanți dubli

Cadrul unui tip de perete poate acoperi mai multe straturi, pentru pereții cu montanți dubli (pereții despărțitori dintre apartamente, pereții fonici). La **Further rows of studs** configuratorul listează straturile alcătuirii care nu sunt miezul și nici nu sunt puse ca plăci; bifezi unul și devine al doilea rând de montanți, încadrat ca primul: tălpile lui, montanții de capăt, rândurile de rigle și, la fiecare ușă și fereastră, montanții întregi și de sprijin, buiandrugul și pervazul lui, pentru că golurile trec prin ambele rânduri. Stratul dintre rânduri (o lamă de aer, o placă de izolație) rămâne un strat simplu: grosimea lui e distanța dintre rânduri.

Fiecare rând poate avea **secțiunea**, **interaxul** și **clasa** lui (gol: ale tipului) și un **decalaj** care îi mută modulul față de al primului rând, pentru montanți decalați. **Insulated** îi umple golurile cu materialul stratului (debifat, pentru un gol de instalații). Peretele de probă desenează fiecare rând sub primul, cu avertismentele lui: un rând cu montanți mai adânci decât stratul o spune. Secțiunea **Wood** a peretelui numără piesele fiecărui rând.

**Extrasul de lemn** numește rândul fiecărei piese pe un perete cu mai multe rânduri (Stud (row 1), Stud (row 2)), fiecare rând cu clasa lui; un tabel pe câmpuri poate adăuga coloana **Row**. Pe materiale, stratul fiecărui rând își numără izolația, fără piese și fără golurile brute. Pe un perete prefabricat, rândurile în plus se taie la rosturile primului rând, ca un panou să le țină pe amândouă. În IFC piesele fiecărui rând sunt IfcMember sub perete, cu **Row** în setul Lapin_Timber. Un tip cu un singur rând funcționează ca înainte.

## Panouri prefabricate

Bifează **Prefabricated panels** ca structura să fie făcută în atelier: dă **cel mai lung panou** (cât permit masa atelierului și camionul) și **cel mai scurt**. Fiecare perete e tăiat în panouri la cel mai lung rost care încape în lungimea dată, pe modulul montanților unde se poate, niciodată prin montanții întregi, montanții de sprijin, buiandrugul sau pervazul unui gol și nici prin dublura unei intersecții în T. Fiecare panou e încadrat separat, cu montanții de capăt și tălpile lui la rosturi. Un panou care nu poate rămâne în lungime (un gol prea lat pentru el) rămâne întreg, iar peretele o spune.

![Un perete prefabricat în configurator](shots/wood-panels.webp)

Panourile sunt marcate cu numele peretelui și numărul lor de-a lungul lui (W3-P1, W3-P2…). Secțiunea **Wood** a peretelui le arată lungimile, elevația de cadru desenează rosturile și marcajele deasupra peretelui, iar **Wood → Wall panels** listează fiecare panou cu peretele, lungimea, înălțimea, golurile, piesele, volumul de lemn și masa, ca să poată fi comandate, făcute și ridicate pe rând. Plăcile de pe un panou poartă și ele marcajul lui. În IFC fiecare panou e un IfcElementAssembly (Timber frame panel) cu piesele și plăcile lui.

## CLT

În același configurator, un tip de perete sau de placă poate fi construit **din panouri CLT**: dai straturile (grosimea fiecăruia, 3, 5, 7 sau 9), clasa, panoul cel mai lung și cel mai înalt (sau cel mai lat) pe care îl face presa, îmbinarea dintre panouri (cap la cap, falț pe jumătate, lambă), cât stă un gol de marginea panoului și jocul de montaj. Peretele se taie în panouri pe lungimea lui, cu rosturile mutate departe de goluri; fiecare panou e chiar corpul miezului, cu golurile brute decupate. Placa se taie în panouri peste deschiderea ei (pe direcția scurtă, pe x sau pe y). **Wood → CLT panels** dă fiecare panou cu marca, dimensiunile, straturile, clasa, îmbinarea, aria și volumul; în IFC fiecare e un IfcBuildingElementPart numit CLT panel.

- **Îmbinări**: la **suprapunere pe jumătate** (half lap) cele două jumătăți se suprapun cu lungimea dată; o îmbinare cu **lamelă** (spline) are un fălțuit pe o față și o fâșie de placaj în el, ca piesă separată. Amândouă sunt modelate în panouri, deci volumele și tabelul sunt ce taie atelierul.
- **Colțurile golurilor**: o freză nu poate tăia un colț interior drept. **Raza frezei** o lasă în fiecare colț; **degajarea „dog-bone”** taie un cerc în fiecare colț, ca o tâmplărie dreptunghiulară să încapă. Configuratorul desenează conturul tăieturii.
- **Elevația panourilor**: secțiunea **Wood** a unui perete CLT face o secțiune de-a lungul lui la 1:20, cu rosturile și marcajele panourilor și dimensiunile golurilor brute.
- **Acoperișuri CLT**: selectează un acoperiș în pante și bifează **CLT panels** în secțiunea lui **Wood**: pantele lui sunt făcute din plăci CLT în locul căpriorilor sau fermelor (cosoroabele și învelitoarea rămân), cu golurile ferestrelor de acoperiș și lucarnelor tăiate, în fâșii late cât panoul de-a lungul streașinii, îmbinate cap la cap unde panta e mai lungă decât un panou.

## Planșee pe grinzișoare

Un tip de planșeu poate fi făcut **pe grinzișoare**: alege-l în configurator și alege **on joists**. Dă secțiunea, distanța și clasa grinzișoarelor, direcția pe care descarcă (pe latura scurtă sau după x ori y), dacă o **grindă de bordură** închide marginile, **rândurile de distanțieri** și, în jurul fiecărui gol din planșeu (un gol de scară, un ghenă), **grinzile de schimb** de fiecare parte și **straturile grinzii de capăt** la capete. Grinzișoarele întrerupte de gol se opresc în grinda de capăt, iar o grinzișoară în plus se pune unde grinzile de schimb lasă un spațiu mai mare decât distanța dată. **Fill the cavities** pune materialul miezului între grinzișoare. Configuratorul arată un planșeu de probă cu un gol de scară.

![Un tip de planșeu pe grinzișoare](shots/wood-joists.webp)

Grinzișoarele înlocuiesc miezul planșeului; straturile de deasupra și de dedesubt rămân. Piesele lor apar în extrasul de lemn, iar în IFC fiecare e un IfcBeam (JOIST, grindă de bordură sau grindă de capăt după nume) sub planșeu.

## Extrasul de lemn

**Wood → Timber schedule** face lista de debitare a întregului lemn din proiect, piesele pereților, ale șarpantelor și ale fermelor de lemn desenate ca linii ([Ferme și cadre din linii](structure.md#ferme-și-cadre-din-linii), și **Lemn → Fermă din linii**): piesa, secțiunea, clasa, lungimea, bucățile, lungimea totală și volumul, cu totalurile pe secțiune. În IFC fiecare piesă e un IfcMember (STUD, PLATE, buiandrugul și pervazul cu numele lor) sub peretele ei, iar izolația un IfcCovering INSULATION.

Lungimile sunt scrise la 10 mm, iar lungimea totală adună lungimile exacte. În antemăsurătoarea pe materiale (**Execuție → Antemăsurătoare**), straturile cu plăci ale unui perete pe structură de lemn se numără la materialul lor, ca la un perete fără structură, iar izolația la materialul miezului, fără piese și fără golurile brute; piesele se numără doar aici, în lista de lemn.

## Șarpanta

**Lemn → Șarpanta acoperișului** deschide configuratorul de acoperiș pe fila lui **Șarpantă** pentru acoperișul selectat (sau pentru singurul din proiect): structura, secțiunile căpriorilor, panelor, grinzii de coamă, cosoroabelor și cleștilor, capetele și așezarea. **Lemn → Lemnăria acoperișului** face lista de debitare a acoperișurilor ca extras, găsit în browserul proiectului la **Extrase**. Vezi *Șarpanta din lemn* în pagina Plăci și acoperișuri.
