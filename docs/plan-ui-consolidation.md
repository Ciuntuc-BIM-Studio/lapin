# Interfața pusă în ordine: un sistem pentru setări, dialoguri și panglică

Pornit de forum, topic 438 (ravk: „Is anyone steering this ship?") și brainstormul din topic 439 (10.12.2026, 13 postări: ravk, Leo9idas, Rychlas, benlungu, Alex, Manymarius73). Statut: **propus**, nimic construit. Planul promis pe forum înainte de orice schimbare. Se leagă de `plan-ux-hybrid.md` (interfața hibridă) și `plan-ux-game-like.md`.

## Ce se cere (sinteza forumului)

1. **Un singur cadru pentru dialoguri** (Leo9idas, ravk): toate bibliotecile și managerele (materiale, hașuri, tipuri de linie, simboluri și etichete, părți, mobilier, profile) cu același aspect și același flux. Leo9idas propune trei zone: *alegi în stânga, setezi în centru, vezi în dreapta*; aceleași butoane pick/edit într-o coloană fixă; punct și reset când o valoare diferă de stilul ei; rânduri de 18 px; grupuri pliabile cu rezumat pe un rând; previzualizare interactivă (elevație, plan, secțiune, 3D).
2. **Panglică mai curată** (ravk, Rychlas, benlungu, Manymarius73, Alex): variantele aceleiași unelte (pereți cortină și panouri, acoperișuri, îmbinări, deschideri) într-un singur buton cu săgeată; grupuri extensibile; setările scoase din panglică.
3. **Un tab Modify comun** (ravk, Rychlas): apare la selecție, fixat în dreapta, ca în Revit.
4. **Setările pe locuri previzibile** (ravk, Alex): ce nu e unealtă merge în Preferences sau într-o fereastră Project Settings; setări pe două niveluri (cele mai folosite întâi, restul într-un panou secundar), cu diagrame.
5. **Contextual** (Leo9idas): panglica, meniul clic-dreapta și Properties se adaptează la elementul ales; Properties mai compact, cu mai multe date.
6. **Navigatorul de proiect** (Alex): Model, View Sets, Layouts, Publish, Other.
7. **Workspace-uri pe disciplină** (Alex) și taburi de disciplină adăugate din My Tools.
8. **Bara de stare** (Alex): acces rapid la Layer Settings, Design Options, Graphic Override Combinations.
9. **Iconițe** (Rychlas, Leo9idas): colorate sau 3D; Leo9idas: cod de culoare pe 5–6 funcții, lizibil în tonuri de gri, dar *mai târziu*. Rychlas: risc de infringement dacă imită iconițele Revit, deci rămân 2D și proprii.
10. **Ritm** (Leo9idas): în fiecare versiune o parte fixă pentru interfață și organizare, apoi optimizare, apoi restul după urgență.
11. Căutare în dialoguri: punte în timpul curățeniei, nu înlocuitor al ordinii bune (Leo9idas).

Consens: 1, 2 și 4. Disputat: iconițe colorate (Leo9idas „mai târziu", Rychlas acum). Fără răspuns încă: cât timp de mai puține funcții noi per versiune, ce setări sunt găsite greu, sondajul din topic nu are voturi.

## Ce există deja (de verificat înainte de fiecare treaptă)

Din citirea fișierelor din `ui/src/shell`; nu s-a măsurat cât acoperă fiecare:

- **Pulldown-uri de unelte** (decizia 528, `ToolDef.items`, `pulldown.ts`): un buton deschide lista variantelor, ultima aleasă rămâne afișată (forum 296). Punctul 2 e deci în mare parte o chestiune de a grupa uneltele existente, nu de infrastructură nouă.
- **Workspace-uri** (decizia 243, `WorkspacePicker.tsx`, `app/interface.ts`): Architect, Structural, Site, MEP, Drafting, All, plus presetări (Flow, Comfortable, Compact, Focus). Punctul 7 există; ce lipsește e să fie ușor de găsit și să lase adăugarea de taburi din alte discipline.
- **My Tools** (`MyToolsBand.tsx`, `MyToolsDialog.tsx`), **Commands…** (`CommandPalette.tsx`), **Preferences** (`PreferencesDialog.tsx`), **View → Interface…** (`InterfaceDialog.tsx`), meniu contextual (`ContextMenu.tsx`), un `Dialog.tsx` comun.
- Nu s-a găsit nicio urmă de tab Modify contextual și nicio fereastră Project Settings.

## Propunerile primite (citite 10.12.2026: arhivele, machetele și imaginile din topic 439)

- **ravk, `Lapin_UI.zip`** (`Lapin.html`, `Preferences.html`; machete clicabile făcute cu Claude). Panglică redusă la taburile *My tools, Draft, Architecture, Interior, Structure, Terrain, MEP, Studio, Annotate, Manage, View, Modify*, cu fiecare grup ca pulldown (`Wall ▾`, `Roof ▾`, `Curtain wall ▾`, `Stair ▾` …). **Modify** e un tab contextual (nota lui în poloneză: apare la selecție și înlocuiește Modify și Group din taburile de disciplină), cu Transform, Align ▾, Trim ▾, Match ▾, Storey ▾, Pin ▾, Group. O fereastră **Project settings** (salvat în proiect): informații de proiect, locație, standarde de desen (text, cote, axe; etichete, straturi, tipuri de linie; reguli de cotare, stiluri de axe, stiluri de obiecte, hașuri, stiluri de vedere, filtre, ordine de tăiere), materiale și profile (biblioteci), denumiri și reguli (câmpuri, mărci, clasificări), export și mapare (profile DXF, tipuri importate), discipline (termic, armătură), calendar de lucru. **Preferences** (păstrat pe computer, pentru toate proiectele): limbă și proiecte noi, aspect (temă, viewport, calitate), interfață (panouri, extra: ViewCube, bara de selecție, sănătatea modelului), mouse și navigare, tastatură și comenzi, desen (grilă și snap-uri, coordonate), biblioteci și partajare, avansat. Împărțirea *proiect* contra *computer* e exact cea din principiile Lapin (setări în proiect, preferințe în aplicație) și e o bază bună pentru T3.
- **Leo9idas, `Dialog framework mockup.zip`** (un HTML, ușă/fereastră): temă închisă, trei zone (rail și browser stânga, grila de proprietăți în centru, previzualizare dreapta), grupuri pe componente (Frame, Sash, Glass, Sills, Facade items, Handle, Classification), coloana pick/edit pe fiecare rând, previzualizarea în Plan, Elevație, Secțiune cu clic pe panou care deschide setările lui, indicator „Differs from style", bara de acțiuni (stare, Cancel, Create type). E macheta de pornire pentru T2.
- **Alex** (două imagini, făcute cu AI): *Quick Tools* fix deasupra panglicii, workspace pe rol, tab My Tools și taburi de disciplină pe același rând, navigator Model / View Sets / Layouts / Publish / Other, proprietăți pe două niveluri (cele comune și ale uneltei, apoi „Full Settings"), cu diagrame; plus Quick Options Bar în bara de stare.
- **benlungu** (captură și macheta sa online): panglica `Build: Wall ▾ Opening ▾ Floor ▾ Roof ▾`, `Curtain & envelope`, `Spaces: Room ▾ Area ▾`, `Slopes & joins`, `Stair & Ramp ▾`: variantele în pulldown. E aceeași direcție ca la ravk, deci T1 are două surse de acord.
- **Rychlas** (captură adnotată): Modify într-un bloc fix în dreapta, tăiat din panglica taburilor; unelte rar folosite șterse; References jos-stânga; iconițe colorate. **Leo9idas** a adăugat reguli de culoare (8 discipline, o culoare per disciplină) ca pentru T7.

**Observații pentru plan**

1. ravk, benlungu și Alex ajung independent la aceleași două lucruri: *pulldown-uri în panglică* și *tab Modify contextual*. Cu cât sunt trei surse în acord, T1 poate începe fără așteptare, iar T4 are o formă propusă.
2. ravk separă *Preferences* (pe computer) și *Project settings* (în proiect). T3 poate prelua împărțirea ca atare: clasificarea fiecărei setări ca de aplicație sau de proiect decide și unde se salvează.
3. Machetele lui ravk grupează uneltele după taburile pe care Lapin le are azi (Draft, Architecture, Structure, Terrain, MEP, Studio, Annotate, Manage, View), deci nu cer taburi noi, ci mai puține și mai ordonate butoane. Se verifică la T1 care dintre grupurile lui sunt deja pulldown-uri (decizia 528).
4. Machetele sunt ale utilizatorilor și arată intenția, nu implementarea. Nicio unealtă nu e construită după ele; fiecare treaptă începe cu o comparație pe machetă, cu autorul în discuție.
5. Un singur loc de verificat: macheta lui Alex adaugă *Quick Tools* fix (Trim, Measure, Move, Rotate, Copy, Offset, Mirror, Align); Lapin are deja My Tools și un quick tools (`Customize My tools`, „Quick tools" în Preferences din macheta lui ravk). De cercetat în cod ce e acolo azi.

## Decizii luate de utilizator, 10.12.2026

**Ascunderea butoanelor, T1b.** Fiecare tab de sus are un buton de setări (⚙) care deschide lista tuturor uneltelor tabului, grupate ca în panglică, cu o bifă simplă la fiecare: bifată = vizibilă, debifată = ascunsă. Alegeri:

- **O singură listă** pentru toată aplicația (nu pe workspace), salvată ca preferință de utilizator, între sesiuni și între proiecte. Se salvează uneltele *ascunse* (nu cele vizibile), ca uneltele noi dintr-o actualizare să apară implicit. „Reset to default" și un indicator pe ⚙ când ceva e ascuns.
- **Ascunsul e doar vizual**: o unealtă ascunsă rămâne în Commands…, în linia de comandă cu alias-urile ei, în scurtături și în My Tools. Un grup rămas gol dispare. Un pulldown se poate ascunde întreg sau pe variante.
- **Fiecare zonă are regula ei, independentă**: panglica (taburile de sus), bara rapidă din stânga și bara generală din dreapta au fiecare propria listă. O unealtă poate fi în bara laterală și absentă din panglică, sau invers, sau în ambele; nicio zonă nu depinde de alta și nicio presetare nu rescrie alegerea utilizatorului într-una din ele. Presetările de interfață rămân punct de pornire, aplicate o dată, apoi alegerile utilizatorului au prioritate.
- **Ordinea de lucru**: după bara laterală stângă și dreapta (aceeași zonă de cod: panglica, `interface.ts`, preferințe), ca să nu lucreze două sesiuni în aceleași fișiere.
- **Făcut (decizia 2440)**: ⚙ la capătul fiecărui tab, dialogul „Ribbon tools”, lista unică în `localStorage` (`lapin.ribbon.hidden`, id-uri ascunse, după id în fiecare tab care repetă unealta), resetare pe tab și peste tot, punct pe ⚙. Vezi `ui/src/app/hiddenTools.ts`.
- **Mai târziu**: export și import al listei, presetări („fără MEP", „doar modelare").

**Bara de comandă și meniurile (în discuție, nehotărât).** Bara de comandă extensibilă pe înălțime, cu istoric: recomandată. Asistentul (doar local, doar desktop, nu rulează comenzi, decizia 171) rămâne panou separat până se decide dacă are voie să propună comenzi. Meniuri pentru ce nu e unealtă (Edit, View, Project, Tools, Help), nu duplicate ale panglicii, odată cu T3.

## Principii

- **Extindem, nu stricăm** (regula user-extensibility): ce are azi utilizatorul rămâne la locul lui până când noul loc e gata și arătat; nimic mutat fără un pas de tranziție (o notă la locul vechi: „s-a mutat în …").
- **Un pas mic odată.** Fiecare treaptă e livrabilă separat, cu ghidul (EN și RO) și scenele ei reluate. Mutarea setărilor rupe poze din ghid, deci se face pe grupuri, nu toate odată.
- **Se discută pe machetă înainte de cod.** ravk lucrează la o propunere (`Lapin_UI.zip`, Project Settings, Modify comun, Resource Manager/Editor); Leo9idas are o machetă clicabilă de cadru de dialog; Rychlas pregătește o machetă de iconițe. Nimic din acestea nu se construiește fără să fie citit de utilizator.
- **Nu copiem Revit, Archicad sau AutoCAD** (Leo9idas): luăm ce e bun și îl adaptăm; iconițele rămân proprii, 2D.
- **Ce se configurează la locul lucrului rămâne acolo** (bara unei unelte, Properties ale elementului ales): nu totul într-un dialog uriaș. Topicul însuși a notat riscul.
- Fiecare șir nou în toate limbile din `ui/src/i18n`. Fiecare comandă un pas de undo. Orice listă (taburi, grupuri) rămâne configurabilă de utilizator.

## Trepte

**T0. Inventarul** (fără cod nou). O listă a setărilor duplicate sau în mai multe locuri (liniile și marcajele sunt exemplul dat), a uneltelor care sunt variante ale aceleiași unelte, și a dialogurilor după felul lor (gestionar de bibliotecă, dialog de element, setări). Rezultă din cod, din ghid și din răspunsurile de pe forum. Se postează pe forum pentru corecturi. **Făcut parțial (10.12.2026, decizia 2500): setările, în `docs/plan-ui-settings-inventory.md`** (dublurile, depozitele, gruparea pentru T3); uneltele-variante și dialogurile după fel nu sunt încă inventariate; nepostat pe forum, așteaptă utilizatorul.

**T1. Variantele într-un singur buton.** Grupăm în pulldown-uri unelte care sunt variante: pereții cortină și panourile, acoperișurile și pantele, îmbinările, ferestrele/ușile/deschiderile într-un perete (exemplele din forum). Se poate face cu `ToolDef.items`, fără mecanism nou; se face în ordinea cerută de utilizatori și se publică într-o versiune. Verificare: ghidul și scenele care apasă unealta.

**T2. Cadrul de dialog.** Un singur dialog de bibliotecă/element: `Dialog.tsx` extins cu cele trei zone (alegere stânga, grupuri pliabile în centru, previzualizare dreapta), coloana fixă pick/edit, indicatorul „diferă de stil" cu reset, rânduri compacte. Se începe cu **un** dialog (ușă/fereastră, ca în macheta lui Leo9idas), apoi tipurile de element (pereți, plăci), apoi bibliotecile (materiale, hașuri, tipuri de linie, simboluri, profile, părți, mobilier), câte unul pe versiune. Fiecare vechi dialog rămâne până îl înlocuiește cel nou. Previzualizarea e cea a motorului (principiul „previzualizarea configuratorului e a motorului"). Decizie de luat: macheta lui Leo9idas și cea a lui ravk (Resource Manager/Editor) se compară înainte de T2.

**T3. Setările puse la locul lor.** Pe baza T0: ce nu e unealtă iese din panglică în Preferences (ale aplicației) sau într-un Project Settings (ale proiectului: standarde de desen, unități, nivele, faze etc.). Căutare în aceste ferestre (punct 11) ca punte. Se face pe grupuri de setări, fiecare cu nota de mutare la locul vechi. **Făcut 10.12.2026 (deciziile 2540–2544): pașii 0–3 ai inventarului** (etichete de depozit, Preferences în opt pagini cu căutare, dublurile, Project settings ca index modal). Pasul 4a făcut (decizia 2591): culoarea și opacitatea underlay-ului și nordul adevărat în sus sunt ale vederii. Pasul 4b făcut (deciziile 2630–2633): soarele și presetarea de randare sunt ale vederii 3D, ziua și ora implicite și Display precision la Project settings → Project. Rămân pașii 4–6 (Diagram colours și Show points în proiect, grupurile din Manage, liniile și marcajele); răspunsurile utilizatorului sunt în `docs/plan-ui-settings-inventory.md` §7.

**T4. Modify contextual.** Un tab Modify care apare la selecție cu uneltele de editare ale elementului ales (și meniul clic-dreapta la fel). Propunere de proiectat cu ravk: care unelte intră, ce se întâmplă cu uneltele deja în tabul fiecărui modul, cum arată pentru mai multe clase alese. Se verifică ce face azi meniul contextual și bara contextuală (`docs/plan-direct-editing.md`) ca să nu se dubleze.

**T5. Properties mai compact.** Mai multe date pe același spațiu, cu cadrul din T2 (rânduri de 18 px, grupuri pliabile cu rezumat).

**T6. Navigator și bară de stare.** Navigatorul în Model / View Sets / Layouts / Publish / Other (după cum se potrivește cu ce are azi `ProjectBrowser.tsx`); Layer Settings, Design Options și Graphic Overrides în bara de stare. Mai mari: se propun separat.

**T7. Iconițe.** La urmă: cod de culoare pe categorii (reguli ale lui Leo9idas: o culoare per categorie, 5–6 categorii, lizibil în gri și pentru daltonism, subtil), configurabil de utilizator pentru barele proprii. Iconițe proprii; nu se imită Revit.

*T7 construit (decizia 2510, 10.12.2026) ca opțiune opt-in, oprită implicit:* View → Interface… → Icon colours (Off / By discipline + paletă implicită sau pentru daltonism); șase nuanțe pe contur după disciplina modulului (MEP după serviciu), ≥3:1 pe panou în fiecare temă; uneltele generale rămân neutre. Rămase: foc și telecom ca discipline, bare plutitoare configurate de utilizator, iconițe 3D.

## Două bare verticale de unelte (decizia 2430, cererea lui Ionuț după forum 439)

Rychlas a cerut Modify fixat în dreapta și unelte rapide; ravk și Alex tot unelte rapide. Pasul: două benzi verticale la marginile ferestrei, fără să scoatem nimic din panglică.

- **Stânga: uneltele rapide**, mutate din vedere (unde pluteau lipite de browser) la marginea de tot din stânga a ferestrei, la stânga browserului. Nu mai sunt limitate la nouă: câte locuri a completat utilizatorul, câte încap pe înălțime (`fitCount`/`railShown`), restul sub un buton ⋯ (meniu). Tastele 1–9 merg la primele nouă; după a noua nu e cifră. Modul `docked` înseamnă acum bara aceasta; `floating` rămâne cum era (primele nouă, jos); `off` la fel. Lista salvată de o versiune veche (nouă locuri) se citește la fel, primele nouă ținându-și locurile; maximum 40.
- **Dreapta: uneltele generale**, o bară nouă la marginea ferestrei, la dreapta panoului Proprietăți (nu în panou: ar sta în calea panoului pliat sau ascuns, iar la margine stă lângă bara din stânga în oglindă). Lista ei (`@right` în același depozit `lapin.hotbar`, aceeași pentru orice spațiu de lucru) pornește din grupul Modify: Move, Copy, Rotate, Mirror, Scale (cad), Array, Align, Stretch, Trim/Extend, Split, Offset, Delete, Match properties, Pin; ce lipsește ediției se lasă deoparte. Se alege în a doua jumătate a View → Quick tools…, prin tragere din panglică, prin schimb între locuri și din meniul de clic dreapta.
- **Setare:** o parte nouă a interfeței, `rightRail` (`shown`/`off`), în View → Interface…; pornită în Comfortable și Compact (unde cele rapide sunt `docked`), oprită în Focus și Flow. Un setări salvate înainte de bară rămân presetul lor (`initialSettings`).
- **Duplicat în panglică (hotărât de utilizator, 10.12.2026, decizia 2450):** grupul comun Modify (circa 25 de unelte) stătea în 10 taburi. Acum e în tabul Architecture (tabul principal de modelare) și, întreg, în bara dreaptă, care e pornită implicit în toate presetările. Bara pune ca butoane simple uneltele des folosite (Move, Copy, Rotate, Mirror, Scale, Align, Trim/Extend, Delete) și restul în trei liste derulante (Transform, Edit, Element) plus Solid operations, ca să încapă pe înălțime. Draft și Studio își păstrează grupurile proprii. Toate id-urile rămân (Commands…, linia de comandă, scurtături, Uneltele mele). **T4 (Modify contextual) rămâne viitor**; bara dreaptă e acum locul lui firesc pentru uneltele de editare, deci T4 ar putea doar umple aceeași bară cu uneltele clasei alese.

## Ritm

Fiecare versiune: o parte fixă pentru interfață (ordinea de mai sus), apoi optimizare, apoi cererile după urgență. Nu o perioadă fără funcții noi; o parte mereu rezervată (cum a cerut Leo9idas). De confirmat pe forum cât din fiecare versiune.

## Întrebări pentru utilizatori (de postat)

1. Ce setare ați căutat și ați găsit în două locuri sau greu? (dați exemple)
2. Unde ați aștepta liniile și marcajele, stilurile de text și cotare, hașurile și materialele, șabloanele de vedere?
3. Se potrivește macheta lui ravk (Modify comun, Project Settings, Preferences) cu cea a lui Leo9idas (cadru de dialog)? Ce lipsește?
4. Ordinea T1–T7 vi se pare bună? Ce ați muta mai sus?
5. Cât din fiecare versiune pentru interfață e acceptabil?

## Ce nu se face aici

Nu se schimbă geometria, motorul, formatul `.lapin`. Dacă un pas cere o schimbare de proiect salvat, trece printr-un `IProjectUpgrade`. Iconițele 3D nu intră înainte de T7.
- **Grupuri care se desfac în bară (hotărât de utilizator, 10.12.2026, decizia 2460):** dropdown-urile din barele laterale (Transform, Edit, Element, Solid operations) sunt acum secțiuni pliabile pe loc, nu butoane cu meniu: antet cu iconița grupului și o săgeată, uneltele dedesubt, mai multe deschise odată, starea ținută între sesiuni. Implicit deschise: Transform și Edit. Un grup deschis care nu încape pe înălțime se arată strâns, restul în ⋯. Antetul se trage ca un slot; uneltele din el nu.
- **Restrângerea barelor (cererea utilizatorului, 10.12.2026, decizia 2471):** fiecare bară laterală are la bază o săgeată care o restrânge într-o fâșie de 12 px la marginea ferestrei, cu o săgeată de readus. Mecanismul bării din stânga (`quickToolsHidden`, separat pentru vederile modelului și pentru planșe/tabele) a fost generalizat, nu dublat: bara din dreapta primește `rightRailCollapsed` în același `lapin.bars`, o singură stare (nu are rost separarea pe tip de vedere acolo). Lipsa câmpului = desfăcută. Restrâns ≠ oprit: setarea „Hide this rail” din View → Interface… rămâne, iar grupurile își păstrează pliul propriu. Fâșia e în afara panourilor Browser/Properties, deci nu se suprapune cu butoanele lor de pliere, în orice mod `panels`. Nu s-a înregistrat o comandă de tip „Collapse rail”: registerCommand e al liniei de comandă CAD, nu al paletei Commands…; butonul e în ordinea tab.
- **Script și Grafuri în bara din stânga, active implicit (hotărât de utilizator, 10.12.2026, decizia 2480):** butoanele care deschid editorul Python (`scripting.panel`) și grafurile (`graphs.panel`) stau implicit în bara de unelte rapide din stânga, după primele nouă locuri (de la locul 10, fără tastă cu cifră; un loc cu o unealtă pe care ediția n-o are se omite), în fiecare spațiu de lucru. „Extra pentru dezvoltatori” (panoul Script și pagina Python) e pornit implicit; o alegere a utilizatorului (`developerChosen`) se păstrează, ca la extra-urile Flow. O bară salvată de utilizator nu se atinge; Resetează uneltele rapide aduce noile implicite. Butoanele din panglică rămân (Vedere → Developer / Automation). Doar interfață.
- **Linia de comandă, partea 1 (decizia 2520, cererea utilizatorului 10.12.2026; „Ask” cu AI nu face parte din acest pas):** sugestii deterministe, offline (și în web), într-o listă deasupra liniei: comenzile liniei de comandă, uneltele panglicii (și cele ascunse din panglică) și comenzile aplicației, fiecare o dată (`viewport/cad/suggestSources.ts`); clasarea e o funcție pură (`suggest.ts`): alias/scurtătură/nume exact, apoi prefix de nume sau alias, apoi conține, apoi descriere/filă; recentele câștigă la egalitate. Săgețile aleg, Tab scrie cuvântul, Enter rulează rândul ales; fără rând ales Enter rulează exact ce e tastat. Linia goală (cu ` sau clic pe prompt): recentele, apoi ce oferă selecția (`selectionMenu`). Istoric de 50 de comenzi în `localStorage` (`lapin.cmdline.history`), parcurs cu ↑↓ ca în AutoCAD. Înălțimea jurnalului (`lapin.cmdline.height`): mâner pe marginea de sus (separator, tastatură), minimum un rând, maximum circa 40 % din fereastră, dublu clic = implicit (două rânduri); doar pentru linia proprie sub vederile 2D (în 3D și în modul „în linia de stare” rămâne un rând). Asistentul local rămâne tab separat și neatins; dacă poate propune comenzi se hotărăște separat.

**T6 partea 2 făcută (decizia 2530):** în bara de stare sunt Layers și Graphic overrides (stilul de vedere și setul de grafică al vederii din față), fiecare cu valoarea curentă și o fereastră de schimbat, cu tastatura (Enter/Spațiu deschide, Esc închide, săgețile se mută); afișate sau ascunse din View → Interface… → Status bar. **Design options** se adaugă când funcția există (`docs/plan-design-options.md`, propusă). Filtrele vederii se editează tot în Visibility / Graphics.


## T1, pasul taburilor (decizia 2490, 10.12.2026)

Grupat în Interior, Architecture (balcoane, profile), Structure, Wood, Steel, Simple rebar, Site, Draft, Annotate, View, Manage, Phases, Analysis; lista și motivele nelăsatelor în `docs/decisions-pending.md` (2490). Regula: unealta mare implicită rămâne la un clic (buton împărțit), variantele egale stau în pulldown; niciun id nu se schimbă. Rămase de decis cu utilizatorul: Joins (Mitre new corners, Join capture distance: sunt setări, nu variante), Grading (Feature line, Contour, Grade between edges, Slope to ground, Graded area, Grade road), grupul Parts din Studio, Frame din Wood (dialogul + Roof framing), MEP/Studio (deja pulldown-uri la S14).

### T1, completare (decizia 2560, 10.12.2026)

Răspunsurile utilizatorului la întrebările pasului taburilor: Join walls devine buton împărțit (`architecture.joinTools`) cu Mitre new corners și Join capture distance… ca variante (id-urile uneltelor neschimbate); Site → Grading, Studio → Parts, primitivele din Draft și comutatoarele View → Graphics rămân cum sunt; cele două pulldown-uri din Site → Import au etichete neutre, „Import terrain” și „Import map data” (șiruri noi în toate limbile), în loc de numele primei unelte.

### Draft, butoane mici (decizia 2570, 10.12.2026)

La cererea utilizatorului, tabul Draft nu mai are butoane mari: Draw, Modify, Edit, Shapes, Fill, Symbol, Order, Linework, Convert, Layers și Import sunt toate butoane mici (coloane de trei), așa că banda e joasă. Order în Annotate rămâne neschimbat. Testul din `ribbonTabsPulldowns.test.ts` cere zero butoane mari în grupurile Draft.

## T2, prima treaptă: cadrul de dialog și configuratorul de uși și ferestre (deciziile 2550–2552, 10.12.2026)

Cadrul e în `ui/src/shell/DialogFrame.tsx` (cu `dialogFrame.css` și starea în `dialogFrameState.ts`): `DialogFrame` (antet cu strângere în bara de titlu și închidere, redimensionabil din colț cu `.dialog.resizable`), `FrameTabs` (tablist, săgeți, Home/End, panourile rămân în pagină), `FrameGroup` (titlu, rezumat pe o linie când e închis, punct „diferă de stil” și resetare), `FrameRow` (etichetă, control, coloana fixă Reset/Pick/Edit), `PreviewPane` (tab-uri de vederi), `ActionBar` (stare, butoane). Stânga: o bară de icoane (Types, Styles) și lista din dreptul ei, ascunsă cu butonul de la baza barei; ce a lăsat utilizatorul (lista ascunsă, tab, vedere, grupurile închise) se ține pe dialog în `localStorage` (`lapin.dialogFrame`). Rândurile au 18 px (`--dframe-row`, 16 px în rândurile dense din Interface).

Portat: dialogul de tipuri de uși și ferestre (`JoineryDialog.tsx`). Câmpurile lui sunt aceleași, o singură listă (`frags`) care serește ambele aranjamente: cel vechi le arată în ordinea lor, cel nou le pune pe tab și grup după `joineryFrameTabs.ts` (Geometry, Look, Facade items, 2D, Data). Niciun câmp nu are un alt cod în cadru; singurele rânduri făcute cu `FrameRow` sunt Classification (Edit deschide Styles…) și Style (punct și resetare pe stilul aplicat). Punctul „diferă de stil” e pe grupurile ale căror chei le setează stilul (`styleDifferences`, aceeași comparație ca „(modified)”); resetarea readuce doar cheile acelea. Previzualizarea e a motorului (`architecture.joineryPreview`), un clic pe un panou sau pe o piesă a elevației deschide grupul ei (`PREVIEW_PARTS`). Preferința „Use the new dialog frame” (View → Interface…, `useDialogFrames.newFrame`) e **oprită** implicit: scenele ghidului și testele de interfață caută câmpuri în dialogul vechi, iar în cel nou câmpurile din grupurile închise sau din alte taburi sunt ascunse.

Ce lipsește cadrului pentru următoarele dialoguri: un browser cu previzualizare de material (Library, Materials, Profiles ca elemente ale barei), un selector plutitor „Pick” cu „New…” (acum Pick e butonul câmpului existent, de pildă ProfilePickerField, nu un selector comun), butoane Pick/Edit pe fiecare câmp de piesă (acum doar pe două rânduri), o stare „diferă de stil” pe câmp, nu doar pe grup, și selecția pe piesă în vederile din plan și secțiune. Următoarele de portat, în ordine: tipuri de pereți (`WallTypesDialog`), plăci (`SlabTypesDialog`), scări (`StairTypesDialog`), apoi bibliotecile (hașuri, pixuri/tipuri de linie, materiale, profile, părți).

## Defecte găsite la rularea interfeței noi (deciziile 2581–2586, 10.12.2026)

Interfața nouă a fost rulată în aplicație (Comfortable la 1600 și 1280 px, Flow, Compact, culorile iconițelor pornite) și au ieșit defecte, reparate fiecare cu comitul ei:

1. **Culori pe discipline.** Unealtă generală într-un grup al unei discipline (Mitre, Butt, Swap din Architecture → Joins, ale modulului `core`) rămânea portocalie, deci un grup arăta pe jumătate albastru. Acum `mergeTabs` (`platform/ribbon.ts`) deduce disciplina grupului din (modul, tab, grup): grupul modulului unei discipline o ia pe a lui, iar grupul unui modul general dintr-un tab de disciplină o ia pe a tabului (disciplina cu cele mai multe grupuri în tab: pe Site, `civil`); grupurile partajate `modify` și `groups` rămân neutre, iar tabele Manage, View, Annotate, Draft nu au disciplină. Butonul ia culoarea la desenare (`iconInGroup`), uneltele nu se copiază. Cauza reală la Site: unealtele erau etichetate `civil`, dar `civil` era maro (`#8a4f22`), la fel cu accentul portocaliu; acum e violet în toate paletele (și amberul electricității s-a mutat spre măsliniu, ca să nu semene cu accentul), cu un test că nicio nuanță nu seamănă cu accentul pe temele calde. Liftul și scara rulantă (`transport`) merg acum cu Architecture, nu cu civil. Implicit rămâne oprit.
2. **Bara de unelte a planului la 1280 px.** Bara se împătură pe două rânduri (de la comitul 35137278b, 23.11.2026, care a mutat-o la dreapta cardului HUD) și planul-cheie era la `top: 44px` fix (din 25.10.2026), deci acoperea zoom, reîmprospătarea și DXF. `useBelowToolbar` (`viewport/belowToolbar.ts`) pune planul-cheie, butonul lui și bannerul uneltei sub ultimul rând al barei, cu ResizeObserver.
3. **Unealta Wall în Comfortable.** Căsuța goală cu contur albastru era jurnalul liniei de comandă (`.cad-log`, `tabindex=-1`, comitul din T6) primind focusul. Fără contur acum. Câmpurile de lungime din bara de opțiuni (`.cell-wrap` cu `width: 100%`) ocupau câte un rând; au lățime proprie și etichetele rămân cu câmpurile (`.cad-opt`), rândurile scad de la patru la trei la 1600 px. Paleta metodelor de desen (din 03.12.2026) pornea sub bara sus-stânga și acoperea bannerul și cardul HUD; acum pornește sub ele și sub planul-cheie când se suprapun pe orizontală.
4. **Sugestiile liniei de comandă.** „Wall” dubla: unealta rapidă (WA) și meniul-săgeată al butonului Wall. Un buton cu meniu care poartă numele uneltei lui (Wall, Join walls) e acum același rând cu unealta; o comandă din linia de comandă și unealta cu același nume (Coincident, Extrude, Join walls) la fel (`foldTwins`); un nume cu două unelte ale unor taburi diferite rămâne cu două rânduri. O unealtă rapidă care e variantă într-un meniu stă la tabul ei, nu la „Quick tools”. Textul „All typing goes to the command line” se taie înaintea comutatoarelor; eticheta „Command” are cel puțin 8 caractere (nu mai „Comm…” în Compact și Flow).
5. **Rotița ⚙.** Era lipită peste ultimul buton al benzii. Acum e lângă banda care derulează (`.band-shell`), nu deasupra ei; în flyout și în banda coborâtă rămâne în bandă.
6. **Barele pliate.** Fâșia pe toată înălțimea, 14 px, cu săgeată (16 px, culoarea cernelii) și luminare la cursor, în loc de un buton de 60 px aproape transparent.
7. **Meniurile ⋯ ale barelor.** Au titluri de grup (Transform, Edit, Element, Solid operations) și iconițe; titlul e un tip nou de intrare în `ContextMenu` (`heading`), meniul lung derulează în fereastră.


## T6, partea 3: navigatorul în cinci secțiuni (decizia 2600, 10.12.2026)

Propunerea lui Alex (forum topic 439, după Archicad): Model, Views, Layouts, Publish, Other. Făcută ca **filtru** peste arborele de azi, nu ca o mutare: un control segmentat deasupra arborelui din tabul Project (nu și în IFC sau Library), cu **All** primul și implicit, ca să nu se schimbe nimic pentru cine nu apasă. Segmentul ales se ține pe utilizator (`lapin.browser.segment`, lipsă = All). Logica e în `ui/src/shell/browserSegments.ts` (pură, testată). Nimic nu-și schimbă id-ul, tragerea, meniul, contorul sau butonul „+”.

- **Model**: Levels și Site (planurile de situație sunt vederi, dar stau la Site, deci aici).
- **Views**: în fiecare set, Floor plans, Sections, Elevations, Details, Reference planes, 3D views, Profile drawings.
- **Layouts**: în fiecare set, Sheets și Schedules (planșele își păstrează „+”).
- **Publish**: nu există o listă de emiteri în proiect, deci un panou scurt cu butoanele Publish… și Issue… (aceleași acțiuni ca din Manage), nu o listă inventată.
- **Other**: Documents; un fel de element necunoscut cade tot aici.

Control: grup radio (`role="radiogroup"`), săgeți, Home/End, o singură oprire în ordinea tabului; șase celule egale care se micșorează cu panoul (la 270 px etichetele se taie, sfatul spune ce conține segmentul). Un „Find in project browser” spre o vedere ascunsă de segment trece pe All. Verificat doar cu teste și typecheck, nu în aplicația pornită.

### T2, a doua treaptă: pereți, plăci, scări (deciziile 2610–2613, 10.12.2026)

Cadrul a primit piese mici și refolosibile: `FrameLayerStack` (`ui/src/shell/FrameLayerStack.tsx`, regulile pure în `layerStackOps.ts`: adaugă, șterge, mută, miez, total, rezumat) pentru tipurile care sunt stive de straturi, un rând pe strat (număr, material cu Pick și hașurile ca Edit, grosime, Core, săgeți, coș) cu o săgeată care deschide restul câmpurilor stratului; `FramePicker`/`PickButton` (`FramePicker.tsx`, regulile în `framePickerState.ts`: căutare, săgeți, plasare) cu „New…” la bază; `FrameRow` primește `pickNode` și `editNode` pentru butoane cu popover propriu. Portate, în spatele aceleiași preferințe (oprită implicit, aranjamentul vechi neatins): `WallTypesDialog` (taburi Layers, Geometry, Openings, Data; previzualizarea motorului în dreapta, cu stratul luminat), `SlabTypesDialog` (Layers, Data; fără previzualizare, motorul n-are `types.preview` pentru plăci) și `StairTypesDialog` (Shape, Rules, Construction, Data; planul și secțiunea motorului în taburi). Fiecare dialog păstrează un singur set de câmpuri: scara are o listă de fragmente (`frags`) pe tab și grup, folosită de ambele aranjamente; peretele și placa reiau în aranjamentul nou aceleași componente de câmp. Aranjamentele sunt în `typeFrameTabs.ts`, cu rezumatele grupurilor (numere și nume, nu cuvinte compuse, ca traducătorul să le găsească).

Rămas din lista primei trepte: punctul „diferă de stil” pe fiecare câmp (pereții, plăcile și scările n-au stiluri de comparat), selecția pieselor în previzualizare (previzualizarea tipurilor nu spune ce strat s-a atins; doar rândul luminează stratul), lista câmpurilor unui grup închis pentru căutare, și elementele Library, Materials și Profiles ale barei din stânga cu previzualizare vie a materialului (au nevoie de listele și editoarele lor, nu doar de cadru). Următoarele dialoguri: tipurile de stâlpi, grinzi și fundații (`StructureTypesDialog`), acoperișurile, balustradele, mobilierul, apoi bibliotecile.


## Default interface and rails (decision 2620)

The first start is Comfortable, not Flow, and every preset docks the quick tools (left rail) and shows the general tools (right rail); Flow is the lighter alternative (dropdown ribbon, panels folded to rails). The floating quick bar remains a part choice. INTERFACE_REV 4 moves old Flow users once (see docs/decisions-pending.md, 2620).

### T2, a treia treaptă: structură și mobilier (deciziile 2650–2652, 10.12.2026)

Portate în spatele aceleiași preferințe (oprită implicit): `StructureTypesDialog` (taburi Shape, Construction, Data; previzualizarea motorului pentru stâlpi și piloți) și `FurnitureTypesDialog` (Size, Symbols, Materials, Parts; `furniture.preview`). Aranjamentele sunt în `modules/structure/structureFrameTabs.ts` și `modules/furniture/furnitureFrameTabs.ts`, cu rezumatele grupurilor. Rămas: configuratorul de acoperișuri (`RoofDialog`, un element cu ciornă, nu un tip), balustradele, bibliotecile cu elementele Library, Materials, Profiles ale barei și previzualizarea vie a materialului (cadrul n-are încă browserul cu previzualizare).

### T2, a patra treaptă: browserul din bară, Materials și Profiles (deciziile 2670–2672, 10.12.2026)

`FrameBrowser` (`ui/src/shell/FrameBrowser.tsx`, regulile în `frameBrowserState.ts`) e browserul barei din stânga, cu previzualizare vie a elementului de sub cursor; `MaterialsDialog` (Materials, Library, Profiles) și `ProfilesDialog` (Profiles, Library) îl folosesc în spatele preferinței. Punctul „diferă” are cuvintele lui (`differsLabel`, `resetLabel`). Rămas: bibliotecile de hașuri, tipuri de linie, simboluri, părți și mobilier; selectorul plutitor „Pick” comun; balustradele (nu există un dialog de tipuri).

### T2, a cincea treaptă: hașuri, simboluri, piese Archicad, mobilier (deciziile 2690–2692, 10.12.2026)

Portate în cadru, în spatele aceleiași preferințe: `HatchPatternsDialog`, `SymbolsDialog`, `LibraryPartsDialog` (Archicad) și `FurnitureLibraryDialog`, toate cu `FrameBrowser` în bară. Din Materials, bara Profiles duce în Profiles și înapoi (`openProfilesFrom`). Neportate: tipurile de linie (tab, nu dialog), `LibraryChoices` (componentă), Save to my library (formular scurt). Rămas: selectorul plutitor „Pick” comun, balustradele.
### Rularea cadrului într-un browser real (decizia 2680, 10.12.2026)

Cu preferința pornită, 53 de scene ale ghidului care ating dialogurile portate: la prima rulare 29 picau (câmpuri în taburi ascunse sau grupuri închise, `.stair-tabs`, `.dialog.wide`, `data-dialog=furniture-types`, detaliile straturilor din spatele săgeții). După runner (`revealInFrames`) și scene adaptate, rămân 1 scenă pică din cauza cadrului (`beam-type-lintels`: în Structure types, după clic pe tipul „KP 7” al listei Beams apare un tip nou gol, nu cel ales; lista arată doar „KP 11,5”) și 6 pică și cu preferința oprită (`floor-layers`, `walls`, `walls-shapes`, `walls-split-trim`, `room-finishes`, `structural-usage`, existente înainte). Neverificat în Romanian/alte limbi pe scene.

## T4, meniurile Edit, Project și Tools (deciziile 2890–2891, 12.12.2026)

Cererea din topic 439 (mai multe meniuri decât File: Edit, Project, Tools, Help pentru ce nu e unealtă, ca să nu dubleze panglica), aprobată de Ionuț. Meniurile stau lângă **File** în bara de sus (`shell/TopMenus.tsx`) și sunt date, nu cod: `shell/menus.ts` listează intrările pe grupuri. O intrare e o comandă din registru (`app.*` sau id-ul unei unelte) sau o acțiune File; numele și tastele vin din registru (tastele schimbate de utilizator apar), deci nu există texte noi de tradus și nicio comportare nouă. Fiecare intrare rulează ce rulează butonul din panglică, deci merge și cu butonul ascuns prin ⚙ (nu citește panglica). O intrare pe care ediția nu o are (Script, Graphs, Phases) lipsește; un meniu fără intrări nu apare. Un oaspete al unei sesiuni partajate vede doar intrările marcate `guest` (selecție, căutare; undo, redo și ștergere doar editorul); Project și Tools sunt ale gazdei. Aceleași meniuri în varianta web (nu depind de desktop). Tastatura: ↓ pe numele meniului îl deschide pe prima intrare; ↑ ↓ Home End mută, Esc închide.

- **Edit:** Undo și Redo (cu numele pasului), Select all, Select similar in this view, Select the previous selection, Quick select, Find by GlobalId, Find in project browser, Delete, Prompt history (F2), Preferences… (la sfârșit, unde îl așteaptă utilizatorii).
- **Project:** Project information, Project settings…, Levels, Location, Drafting standards (unde sunt și unitățile), Materials, Profiles, Links, Versions, Phases, Check, Save as template…
- **Tools:** Commands… (Ctrl K), Script, Graphs, Customize My tools, Quick tools, Extensions…, Interface…, Keyboard shortcuts….
- **Help:** meniul **?** rămâne meniul Help; primește Keyboard shortcuts… (restul exista: ghid, raportare, actualizări, conectarea unui agent AI, About).
- **Lăsat pe dinafară:** Cut/Copy/Paste (nu există comenzi de clipboard pentru elemente; Copy și Move sunt unelte de desen în Modify), Deselect (Esc), Units (e o filă din Drafting standards, nu o comandă a ei), Purge/Audit (nu există), Design options (planul încă propus), Project language (e în Drafting standards), What's new și Videos (nu există o comandă sau o legătură în aplicație; ghidul are pagina Videos). Testul `menus.test.ts` verifică ca fiecare intrare să existe în registru (o comandă redenumită îl pică), că ele rămân cu panglica goală, că oaspetele vede doar ce trebuie și că numele sunt traduse în toate limbile. Scena `top-menus` din ghid deschide fiecare meniu și folosește tastatura.
