# O variantă de interfață inspirată de ArchiCAD (propus, 16.12.2026)

Cerut în forum (subiectul 539, „Simple is the best UI”, postarea 5 a lui Ionuț: „I am a big fan of the ArchiCAD interface… I could make a version of UI inspired from it”) și de utilizatori în general. Nimic din acest plan nu e construit. Stilul Lapin rămâne cel implicit; varianta e **opțională** (extend, never break).

## 1. Ce spun utilizatorii (subiectul 539)

- **darlie (postarea 1):** cel mai bun UI e cel mai simplu, un singur ribbon sus; butoanele și barele în plus nu sunt necesare, cu My tools și Quick tools. Un ribbon e deja un meniu: File / Edit / Project / Tools dedesubt înseamnă un meniu în alt meniu. **Opțiunile unei comenzi (urmările, sub-opțiunile) să stea în linia de comandă**, nu în butoane care apar peste tot pe ecran; dacă linia de comandă pare veche, mai bine fără ea.
- **darlie (postarea 4):** îi place interfața ArchiCAD, mai ales **pictogramele**; dar pentru un utilizator nou trebuie știut ce înseamnă fiecare. Ca referință de simplitate: SolidCraft, cu logica Fusion 360, în care funcțiile se desfac **pas cu pas**, ca într-o linie de comandă, cu mai puține pictograme pe ecran odată.
- **mxw (postarea 2):** o interfață simplă pentru mulți utilizatori se obține în ani de iterații.

Concluzie: varianta ArchiCAD nu trebuie să fie „mai multe butoane”. Trebuie să fie un aranjament **clar**, cu pictograme bune, cu setările uneltei active la un loc, nu împrăștiate.

## 2. Ce există deja în Lapin

Stil de mouse ArchiCAD-like (status bar); paleta de metode a uneltei active (ca paleta Pet); spațiile de lucru și modurile de interfață (Comfortable, Compact, Focus, Flow); ribbon sus, la stânga sau la dreapta; panouri mutabile; bara plutitoare de unelte, cu divizoare și file; rastelul uneltelor rapide (1–9) și al uneltelor generale de modificare; Quad (Shift+F12); presetul de taste Revit sau Lapin clasic.

## 3. Ce lipsește

1. **Coloana de unelte** pe margine, grupată pe funcții (selectare, proiectare, documentare), ca alternativă la ribbon.
2. **Bara de informații contextuală** peste vedere: tipul, înălțimea, grosimea, metoda uneltei active, la un loc. Azi acestea stau în bara de comandă, în paleta de metode și în Properties.
3. **Navigatorul**: harta proiectului, a vederilor și a foilor într-un singur panou.
4. **Meniuri clasice** sus (File, Edit, View, Design, Document, Options, Window, Help), ca alternativă la ribbon; darlie o consideră inutilă dacă ribbon-ul rămâne, deci numai în varianta fără ribbon.
5. **Preset de taste ArchiCAD** pentru comenzile care există în Lapin.
6. **Un set de pictograme** curat, într-un stil propriu.

## 4. Reguli

- **Nicio copie Graphisoft.** Nu se folosesc pictograme, nume de panouri sau grafică ale ArchiCAD; aranjamentul se ia ca idee, cu **nume proprii** (de exemplu „Info bar”, „Tool column”, „Project map”), iar pictogramele se desenează de la zero într-un stil propriu (MIT). Darlie observă că pictogramele ArchiCAD sunt greu de egalat, dar copierea nu e posibilă, deci calitatea trebuie obținută prin desen și iterații, nu prin imitare.
- **Opțional.** Un nou „stil de interfață” alături de cele existente; stilul Lapin și toate datele proiectului rămân neschimbate. Alegerea se păstrează per utilizator.
- **Urmările comenzii în linia de comandă.** Orice bară nouă respectă ideea lui darlie: o sub-opțiune se oferă și în linia de comandă (acolo unde linia există), nu doar ca buton.
- **Cuvinte de interfață** în toate limbile din `ui/src/i18n`; termenii ArchiCAD (Story etc.) nu se adoptă fără decizie.
- **Ghidul** (`docs/user`, `docs/user/ro`) și o scenă în `scripts/user-docs/scenes.mjs` pentru fiecare piesă.

## 5. Etapele

- **A0. Cercetarea utilizatorilor.** Ce vor de fapt cei care cer varianta ArchiCAD: aspectul (coloană de unelte, bară de informații), tastele, pictogramele? Se întreabă în subiectul 539 și se adună din rapoarte. Fără cod.
- **A1. Presetul de taste ArchiCAD** (mic): al treilea preset, pentru comenzile existente în Lapin; cele care lipsesc rămân nemapate și se spune. *Construit (decizia 3760): „ArchiCAD-like” în Keyboard shortcuts → Preset.*
- **A2. Bara de informații** (mijlociu): un panou de sus, peste vedere, care arată și editează setările uneltei active (tipul, dimensiunile, metoda); aceleași câmpuri ca azi în bară și în Properties, un singur loc; de ascuns/arătat. *Construit (deciziile 3759 și 3762): cadrul aranjamentului opțional „Info bar layout” (`ui/src/app/layoutStyle.ts`, `ui/src/shell/layoutParts.tsx`) și bara (`ui/src/shell/InfoBar.tsx`). A3–A5 își adaugă piesa în `LAYOUT_PARTS`/`LAYOUT_COMPONENTS`.*
- **A3. Coloana de unelte** (mare): unelte grupate pe funcții pe marginea stângă, cu aceleași comenzi ca ribbon-ul; un mod de interfață „Coloană” care ascunde ribbon-ul. *Construit (decizia 3763), fără modul care ascunde ribbon-ul (decizia 3765): ribbon-ul rămâne mereu.*
- **A4. Navigatorul** (mijlociu): un panou cu harta proiectului, a vederilor și a foilor, peste ce arată deja browserul de proiect.
- **A5. Meniuri clasice** (mijlociu), numai în modul fără ribbon.
- **A6. Pictogramele proprii** (continuu): un set desenat de la zero, introdus treptat, cu verificare de lizibilitate la dimensiuni mici. *Început construit (deciziile 3764 și 3765): 29 de pictograme în `ui/src/icons/column.json`, la grosimea setului vechi (1,5), rafinate după un tabel de contact la 16, 24 și 64 px.*

## 6. Decizii pentru Ionuț

Răspunsurile lui Ionuț din 16.12.2026 (decizia 3765):

1. **Numele rămân:** „Info bar layout”, „Project map”, „Tool column”, iar grupurile coloanei Select / Design / Document / Organise.
2. **Pictogramele se rafinează din setul desenat** (`ui/src/icons/column.json` și `column.tsx`, 29 de pictograme), nu le redesenează altcineva.
3. **Grosimile se aliniază:** pictogramele coloanei au grosimea setului existent (1,5 pe grila de 24, valoarea implicită din `ui/src/icons/index.tsx`), nu 2.
4. **Ribbon-ul rămâne mereu, așa cum e construit:** nu există un mod „Coloană” care să-l ascundă. Meniurile clasice (A5, construite de altă sesiune) sunt cele care oferă meniuri în locul ribbon-ului.

Ordinea etapelor, felul în care se întreabă utilizatorii (A0) și părerea lui darlie despre meniurile clasice rămân cum au fost hotărâte în deciziile 3759–3764.
