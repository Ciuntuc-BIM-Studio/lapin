# Importul DXF

Un DXF intră într-o vedere (plan, secțiune, fațadă) ca desen nativ Lapin: straturi de desen, linii, polilinii, cercuri, arce, hașuri, texte și cote, editabile ca orice formă desenată în Lapin. Nu rămâne nimic „imagine” sau „referință”. Comanda este `drafting.importDxf`, rezumatul dinainte de import `drafting.dxfInfo`; în aplicație: File → Import DXF…, sau butonul Import DXF din tab-ul Draft. Importul e un singur pas de undo.

## Ce devine ce

| DXF | Lapin |
|---|---|
| tabela LAYER (culoare ACI sau true color, grosime, tip de linie, înghețat/stins, blocat) | straturi de desen ale proiectului (`draftLayers`): culoare CSS, peniță în mm, `continuous`/`dashed`/`dotted`/`dashdot` după elementele LTYPE, vizibil, blocat. Un strat Lapin cu același nume rămâne cum era. |
| LINE | linie |
| LWPOLYLINE, POLYLINE (2D) | polilinie (închisă sau nu); segmentele cu bulge devin arce, iar runde drepte dintre ele polilinii |
| CIRCLE, ARC | cerc, arc |
| ELLIPSE, SPLINE (NURBS evaluat de Boor; punctele fit când nu are control points) | polilinie |
| TEXT, MTEXT (formatarea `\P \f \H {}` scoasă, `%%d %%p %%c \U+XXXX` traduse; fiecare paragraf MTEXT un text) | text cu înălțimea pe hârtie (înălțimea din desen ÷ scara vederii), aliniat după punctul de ancorare, mereu citibil |
| HATCH | hașură Lapin pe contururile tesselate (linii, arce, elipse, spline, polilinii cu bulge; text boxes sărite). SOLID → `SOLID`. Dacă fișierul poartă definiția liniilor pattern-ului (53/43–46/49), aceasta se normalizează (scara și unghiul hașurii scoase, offsetul adus pe direcția liniei, ca în `.pat`) și se înregistrează o singură dată în proiect sub numele din DXF (`ANSI31`, …; `-2` la coliziune cu altă definiție; `-M` dacă vederea o oglindește și pattern-ul nu e simetric). Fără definiție: `ANSI31→LINES45`, `ANSI37→CROSS`, `AR-CONC→CONCRETE`, `INSUL→BATT`, … altfel `LINES45`. |
| SOLID, TRACE | hașură SOLID |
| INSERT (+ ATTRIB) | blocul explodat: translație, rotație, scară (și negativă = oglindire), coloane/rânduri; entitățile de pe stratul `0` iau stratul insertului; culoarea BYBLOCK ia culoarea insertului; atributele vizibile devin texte |
| DIMENSION liniară (rotated) și aligned | cotă Lapin (`pts`, `at`, `dir`), nu asociată elementelor; cotele continue (DIMCONTINUE: câte una pe segment) devin un singur lanț, vezi mai jos; celelalte feluri (și toate, dacă se cere „geometry”) aduc liniile și textele din blocul `*D` |
| LEADER | polilinie deschisă |
| 3DFACE, POLYLINE polyface (flag 64) și polygon mesh (flag 16), MESH | suprafețe 3D: referințe în model (`IfcBuildingElementProxy` cu corp stocat), una pe strat pentru fețele 3D, una pe rețea cât sunt cel mult 500; vezi mai jos |
| POINT, IMAGE, WIPEOUT, REGION, MLEADER, 3DSOLID, BODY (ACIS), paper space… | lăsate afară și numărate în rezultat |

Culoarea unei entități (ACI sau true color) devine culoarea proprie a formei; BYLAYER înseamnă culoarea stratului. Tipul de linie și grosimea pe entitate nu se păstrează (sunt ale stratului).

## Suprafețe 3D (decizia 959)

Un utilizator a întrebat de DXF 3D (un teren din 100.000 de 3DFACE, un model exportat ca rețele). Suprafețele intră în **model**, nu în desen: fiecare devine o referință (`IfcBuildingElementProxy` cu corpul în atributul `body`, `StoredBodies`, ca un OBJ/glTF importat), pe nivelul vederii de plan (dintr-o secțiune sau fațadă: pe cel mai de jos), cu `dxfLayer` (stratul DXF), `layer` (stratul de desen făcut din el), `source` (fișierul) și `dxfImport` (importul, sau cheia legăturii). Se selectează, se mută, se copiază, se ascunde, se vede în 3D, în planuri și în tabele ca orice referință; Studio o face solid editabil; Vizibilitate / Grafică o ascunde cu importul sau cu stratul lui din import.

- **Ce se citește.** `3DFACE`: colțurile 10–13 (al patrulea = al treilea la triunghi), în WCS (direcția de extrudare 210 nu se folosește). `POLYLINE` cu flag 64 (polyface): vârfurile (VERTEX 64+128) și fețele (VERTEX 128, indicii 71–74 de la 1, negativ = muchie invizibilă, semnul scos, 0 = nefolosit). `POLYLINE` cu flag 16 (polygon mesh): M × N vârfuri (71, 72) rând cu rând, închis pe M (flag 1) și/sau pe N (flag 32), un patrulater între fiecare patru vecini; una netezită (75) dă vârfurile suprafeței (73 × 74), punctele de control (VERTEX flag 16) lăsate. `MESH` (AC1027): cușca de nivel 0 (92 vârfuri, 93 lista fețelor: număr de colțuri, apoi colțurile de la 0); nivelul de subdivizare (91), muchiile (94) și creasele (95/140) nu se citesc. **3DSOLID, BODY, REGION și familia SURFACE (ACIS) nu se citesc**: numărate în `skipped`, iar `notes` spune de ce și ce e de făcut (MESHSMOOTH în CAD sau export OBJ/STL).
- **Cum se grupează.** Fețele 3D ale unui strat sunt un singur element (numele stratului). Rețelele (polyface, polygon, MESH) sunt câte un element fiecare (`<strat> mesh <n>`) cât sunt cel mult `DxfImport.MeshesApart` = 500 în import (un model exportat scrie o rețea pe obiect); peste, se unesc și ele pe strat (o suprafață tăiată în bucăți: o mie de elemente pe strat ar fi zgomot în browser și în tabele). În element, o parte pe culoare: culoarea proprie a entității (ACI sau true color, BYBLOCK = a insertului), altfel a stratului DXF.
- **Geometria.** Colțurile se sudează la 0,01 mm (ca la importul de rețele); o față rămâne cu colțurile ei: triunghi cum e, patrulater împărțit pe diagonala mai scurtă (doar pentru teselare), poligon mai mare (MESH) prin triangulator (evantai dacă nu se poate). Muchiile invizibile nu se păstrează ca date: vederea 3D desenează doar pliurile peste 20° și muchiile libere, deci diagonala unui patrulater plan și muchiile dintre fețele coplanare ale unei fețe tăiate nu apar, adică exact ce marchează flagurile. Fețele fără arie sunt numărate (`degenerate`). O rețea închisă (cubul unui MESH) devine un solid cu fețe plane unite (`SolidFromMesh`).
- **Poziție.** Într-un plan suprafețele stau unde stă desenul: `units`, `scale`, `rotation`, `at`, coordonatele hărții (`map`) și insert-urile blocurilor explodate (translație, rotație, scară, oglindire: ordinea colțurilor se inversează ca fața să privească tot în afară). Z = z din fișier × unitate × `scale`, absolut (ca liniile cu cote). Într-o secțiune sau fațadă planul desenului e al vederii, deci acolo suprafețele stau doar după coordonatele fișierului (unitate × scară; `at`, rotația și oglindirea vederii nu se aplică). În blocuri contează și înălțimea insertului (decizia 960): z = z<sub>insert</sub> + scara Z (43, implicit 1) × (z − z-ul punctului de bază al blocului), compusă prin blocurile imbricate; o scară Z negativă oglindește pe înălțime și întoarce ordinea colțurilor (ca oglindirea în plan; amândouă deodată sunt o jumătate de rotire în jurul lui y, deci nu). Un insert extrudat după −Z (230 = −1) are x-ul și z-ul OCS-ului întoarse: x-ul punctului de inserție, rotația și scara X negate (ca până acum), iar acum și înălțimea lui și scara Z. Alte direcții de extrudare (oblice) nu se aplică, nici la desenul 2D.
- **Opțiunea `surfaces`** (implicit true; în dialog: 3D surfaces → into the model, arătată doar când fișierul are suprafețe) le lasă afară cu false (numărate în `skipped` după fel: `3DFACE`, `polyface mesh`, `polygon mesh`, `MESH`). `drafting.dxfInfo` le numără în `counts.faces3d` și `counts.meshes` („3D faces: N”, „Meshes: N” în dialog). Rezultatul importului: `surfaces {faces3d, meshes, faces, triangles, elements, degenerate}` și `notes`.
- **Neschimbat.** Un DXF fără suprafețe intră exact ca înainte (verificat entitate cu entitate pe `Podkład PPowt.dxf`, 5,5 MB, și pe desenul testelor, cu id-uri însămânțate; `DxfSurfaceTests` compară importul cu `surfaces` true și false). Blocurile păstrate ca simboluri nu își aduc suprafețele (simbolul e desen 2D; dialogul o spune lângă „keep as symbols” când fișierul are suprafețe).
- **Viteză.** Un teren sintetic de 200.000 de 3DFACE (32,6 MB, grilă 400 × 250, două triunghiuri pe celulă): `dxfInfo` 1,75 s, importul 2,1 s în Release (3,4 s în Debug), pe un M1 Max; un element cu 100.651 de vârfuri sudate și 200.000 de triunghiuri (desenat ca rețea, `GeometryPart.Mesh`). `LAPIN_DXF_PERF=1` rulează testul la această mărime; altfel 20.000 de fețe.
- Teste: `DxfSurfaceTests` (13), `DxfTerrainTests` (13).

### Suprafețele ca teren (decizia 960)

Utilizatorul a răspuns „da” la întrebarea deschisă: fețele 3D (și rețelele) pot deveni **terenul** proiectului, nu doar o referință.

- **Opțiunea `surfacesTo`**: `proxy` (implicit, ca până acum) sau `terrain`. În dialog, lângă „3D surfaces … into the model”: **Model reference (proxy)** / **Terrain**, arătat doar când ediția are modulul `civil`, dezactivat pentru o legătură. Se alege la fiecare import.
- **Cum se face terenul.** Prin comanda terenului însuși, `civil.addTerrain`, chemată din `drafting.importDxf` prin catalogul de comenzi (ca `drafting.convert`), în același pas de anulare. `drafting` nu depinde de `civil`: fără el (sau pentru o legătură, al cărei conținut e doar de citit) importul cu `terrain` e refuzat cu motivul. Un teren pe strat DXF (numele stratului), fețele 3D și rețelele lui împreună; colțurile sudate ca la referințe (0,01 mm) sunt punctele, triunghiurile lui sunt oferite ca `faces`.
- **`civil.addTerrain` primește acum `faces`** ([[a, b, c], …] în `points`) și `datum: "auto"`. `TerrainFaces.Of` verifică dacă triunghiurile sunt suprafața unui teren: nicio față verticală (normala la mai puțin de 10⁻⁶ de orizontală), niciun loc din plan cu două cote (0,01 mm în plan, peste 1 mm diferență), nicio pereche de fețe una peste alta în plan (axele separatoare ale celor două triunghiuri, toleranță 1 µm, pe o grilă cât un triunghi). Fețele fără arie se scot, cele în sens orar se întorc, punctele nefolosite se lasă. Atunci triunghiurile devin TIN-ul terenului (`faces`, ca la LandXML: golurile și marginea concavă rămân). Altfel terenul se triangulează din colțuri cu metoda lui (Delaunay), un loc cu mai multe cote păstrând-o pe cea mai înaltă (terenul unui model de amplasament e fața lui de sus), iar rezultatul spune de ce (`facesRefused`; în import, o notă pe strat). Un strat ale cărui colțuri stau pe o linie în plan nu face teren (notă), celelalte da.
- **Reperul** (`datum: "auto"`): al primului teren al proiectului; altfel altitudinea proiectului, dacă are; altfel cea mai joasă cotă rotunjită în jos la metru, iar proiectul cu altitudinea 0 o primește (`AdoptAltitude`, ca la celelalte importuri de teren).
- **Un teren existent** rămâne neatins (cel mai sigur: nimic nu se pierde, nimic nu se amestecă): terenul nou stă lângă el, pe reperul lui, iar importul spune asta. A-l extinde sau înlocui rămâne o comandă separată (Teren din DXF cu `terrainId`, unirea terenurilor).
- **Poziția** e a suprafețelor: unități, `at`, rotație, scară, hartă, insert-uri (cu înălțimea și scara Z), pe nivelul vederii.
- **Rezultatul**: `surfaces.terrains [{id, name, layer, points, triangles, kept, datum}]` (`kept` = triunghiurile păstrate ca TIN, 0 când a fost triangulat) și `elements` 0; dialogul adaugă „N terrain(s) from 3D surfaces (K of T triangles kept as the TIN)”.
- **Viteză** (M1 Max, Release, 200.000 de 3DFACE, 31,8 MB): importul ca teren 5,1 s, față de 2,7 s ca referință în aceeași rulare. Verificarea fețelor ia 0,09 s, JSON-ul punctelor și fețelor ~0,2 s; restul e terenul însuși, la fel pentru orice teren de 200.000 de triunghiuri (un LandXML): corpul (`SolidFromMesh`, ~0,8 s) și reprezentarea 3D cu nivelurile ei de detaliu (`RenderLod`/`MeshSimplify`, cea mai mare parte). `LAPIN_DXF_PERF=1` rulează `A_big_terrain_of_3d_faces_becomes_a_terrain_in_seconds` la această mărime.

## Unități, poziție, rotație

- `units`: `auto` (implicit), `mm`, `cm`, `m`, `in`, `ft` sau factorul numeric (metri pe unitate). `auto` ia `$INSUNITS`; dacă lipsește, ghicește din întindere (peste 2000 de unități → mm, peste 300 → cm, altfel m). Dacă fișierul declară o unitate care ar da un desen sub 1 m (ArchiCAD scrie metri sub `$INSUNITS = 4`), se ia ghicirea și rezultatul spune `unitsGuessed`.
- `at` [x, y] în metri în vedere: unde ajunge originea DXF-ului (implicit 0, 0). `rotation` în grade. `scale` factor suplimentar.
- `layers`: lista straturilor DXF de adus (implicit toate). `layerPrefix`: prefix pentru numele straturilor create. `texts`, `hatches` (implicit true). `dimensions`: `native` (implicit), `geometry`, `skip`. `joinDimensions` (implicit true; în dialog: Continued → joined into strings): cotele continue din AutoCAD se unesc într-un singur lanț de puncte, un obiect, cum le face Lapin: cele de pe același strat, liniare cu aceeași direcție (sau aliniate paralele), cu linia de cotă pe aceeași dreaptă, fiecare pornind de unde se termină alta (toleranță 0,01 mm); cotele de bază (baseline) au linii diferite și rămân separate. Rezultatul spune `dimensionStrings` (câte lanțuri s-au făcut); `dimensions` numără în continuare cotele din fișier.

## Secțiuni și fațade: planul DXF pe planul de tăiere

Formele desenate pe o secțiune sau fațadă trăiesc în coordonatele vederii: `u` de-a lungul liniei de secțiune (de la start la end), `v` = cota. Un DXF desenat în planul x–y se proiectează pe acest plan vertical: x → u, y → v, deci `y = 0` din DXF cade pe ±0.00.

Convenția de semn: o secțiune sau fațadă care privește spre +X sau +Y (componenta dominantă a direcției de privire pozitivă) primește desenul așa cum e. Una care privește spre −X sau −Y primește desenul oglindit după axa y a DXF-ului (x → −x), ca ceea ce fișierul a desenat la stânga să rămână la stânga privitorului. O secțiune privește la stânga liniei ei (desenată de la start la end); fațada de sud privește spre +Y, cea de nord spre −Y, cea de vest spre +X, cea de est spre −X. Regula se poate suprascrie cu `flip: true/false`; dialogul o arată („by the view: mirrored / as drawn”). Oglindirea păstrează punctele arcelor (li se schimbă capetele), hașurile (familiile oglindite) și lasă textele citibile.

## În vederea 3D

Raportul #106 al unui tester, decizia 382. Desenul plat al unui DXF (formele și hașurile lui, marcate `dxf`) stă și în vederea 3D, pe planul vederii în care a intrat (`Views.PlaneOf`: planul la cota nivelului, secțiunea pe linia ei, bucată cu bucată când e desfășurată, fațada fixată, planul de referință), ridicat 2 mm spre partea din care se vede. Nu e un element pe formă, cum sunt desenele de mână (`Drafts.Geometry3d`): `drafting.underlays3d` (`Cad/Underlays3d.cs`) le dă în loturi, unul pe planul unei vederi (o bucată de secțiune desfășurată), import și strat, fiecare un buffer de segmente cu o culoare pe vârf (float32 și octeți rgb în base64), iar hașurile triunghiuri (bucla din alta e gaură, după paritate). Interfața (`ui/src/viewport/underlays3d.ts`) face din fiecare lot un `LineSegments` și o plasă estompată (opacitate 0,25, fără depth write), neatinse de clic, și le cere din nou numai când se schimbă ce le face (formele DXF, proiectul, legăturile, vederile, nivelurile). Albul ACI 7 apare închis pe tema deschisă și negrul deschis pe cea întunecată. Snap-ul din schița 3D și din desenul în 3D (`sceneSegments`) ia segmentele aflate în planul de lucru.

Blocurile păstrate ca simboluri (issue #103) intră în aceleași loturi: copiile marcate `dxf` sau cu `dxfImport` sunt ale DXF-ului (`Underlays3d.IsUnderlay`), cu liniile și buclele umpluturilor desenate de `SymbolInstances.Linework` acolo unde stau, sub comutatorul importului sau al legăturii; un simbol așezat de mână (sau salvat din desen) e un element, ca formele desenate: `SymbolInstances.Geometry3d`, liniile lui pe planul vederii.

Rămân afară: un strat stins, stratul de construcție, o legătură ascunsă, un import sau o legătură cu 3D oprit, liniile cu cote (ele sunt deja elemente în spațiu), textele și cotele. O legătură halftone e gri. Fiecare import e înregistrat pe proiect (`dxfImports`: id → `{file, viewId, at, in3d}`) și fiecare entitate a lui poartă `dxfImport`; `drafting.setUnderlay3d {id, shown}` comută un import sau o legătură (`in3d`, și din `link.update`). În interfață: Vedere → DXF în 3D (`useDisplay.dxf3d`, pornit implicit), În 3D în proprietățile oricărei forme a importului, coloana 3D din Gestionare → Legături. Importurile de dinainte (fără `dxfImport`) apar și ele, comutate doar global; hașurile lor nu erau marcate `dxf` și rămân pe vedere.

## Păstrat în proiect (raportul #113, decizia 386)

Desenul importat e desen al proiectului: se salvează în `.lapin` cu straturile, hașurile, textele, înregistrarea importului (`dxfImports`) și grupurile făcute din el (`DxfKeptTests`: salvat și redeschis prin `project.save` / `project.open`, entitate cu entitate; `LAPIN_DXF_KEPT=<fișier>` face același lucru pe un desen real). Importul intră în vederea de plan proprie a nivelului (făcută la primul import dacă nu există); de atunci ea e planul nivelului (`StoreyPlans`, `ui/src/viewport/storeyPlan.ts`): interfața o arată când nu e aleasă altă vedere de plan, uneltele desenează pe ea, iar ce era desenat pe planul implicit `plan:<nivel>` trece pe ea la crearea ei și, pentru proiectele salvate înainte, la deschidere (`StoreyPlans.DefaultPlanUpgrade`).

## Join

`drafting.join` (în linia de comandă `JOIN` sau `J`, și butonul Join din grupul Edit) sudează liniile și poliliniile deschise selectate, cap la cap, în polilinii: capetele aflate la mai puțin de `tolerance` (implicit 0,5 mm) se ating; lanțul se oprește acolo unde se întâlnesc trei sau mai multe bucăți (nu se ghicește) și se închide când revine la început. Polilinia rămâne pe entitatea primei bucăți (stratul și culoarea ei); celelalte dispar. Arcele și cercurile nu intră (polilinia Lapin are doar segmente drepte). Dacă o polilinie e închisă sau nu se vede și se schimbă din panoul de proprietăți (Closed).

## Testat pe

`plan fundatii.dxf` (ArchiCAD, AC1021, 4 MB, 4127 entități: 2818 polilinii, 1014 hașuri, 285 texte, 3 blocuri; declară mm, e în metri): 185 ms importul, 10 straturi, desenul în plan corect (`DxfImportSvgTests`, cu `LAPIN_DXF_SAMPLE` și `LAPIN_DXF_SVG_DIR`).

## Fișiere pe care nu le citește (forumul, subiectul 217)

Dialogul de import întreabă motorul `drafting.dxfInfo` și arată fie rezumatul, fie de ce nu îl are (`ui/src/modules/drafting/dxfInfo.ts`); nu rămâne niciodată pe „Reading the file…”. Așteaptă cât un import (10 minute), cu secundele scurse arătate după 3 s. Motorul refuză cu o frază: un DXF binar (santinela `AutoCAD Binary DXF`: de salvat ca text), un DWG redenumit `.dxf`, un fișier fără nicio secțiune DXF, și un desen ale cărui blocuri se desfac în peste 2.000.000 de entități (`DxfImport.MaxPlaced`: blocuri în blocuri sau un MINSERT de mii de rânduri și coloane; numește blocul). Un BOM UTF-8 la început e ignorat (ascundea antetul: versiunea și unitățile); unghiurile absurde ale unui arc (1e17°) nu mai țin bucla de normalizare la nesfârșit (`DxfCurves.Sweep`). Teste: `DxfReadingTests`, `dxfInfo.test.ts`.

## Legat fără import (XREF)

File → Link DXF… (decizia 2400) leagă un DXF fără să-l importe: o singură legătură în model, desenul citit de motor în dale și desenat de plan sub desenul lui; Import it now îl trece prin importul de aici. Vezi docs/links.md, „DXF legat fără import”.

## Rămase

- DXF binar citit direct (acum: refuzat cu motivul).

- DIMENSION unghiulare, radiale, ordonate ca cote native (acum: geometria din blocul lor).
- Tipul de linie și grosimea pe entitate (acum ale stratului).
- MLEADER, IMAGE/WIPEOUT, XLINE/RAY.
- Solidele ACIS (3DSOLID, BODY, REGION, SURFACE): ar cere un cititor SAT/SAB.
- Extinderea unui teren existent cu suprafețele unui DXF (acum: un teren nou lângă el).
- Direcțiile de extrudare oblice (210/220/230 altele decât ±Z), la desen și la inserturi. De verificat: LINE are coordonatele în WCS după referința DXF, dar cititorul o oglindește în x sub o extrudare −Z, ca pe entitățile în OCS (LWPOLYLINE, CIRCLE, ARC, INSERT).
- Plasarea prin clic în vedere (acum: punctul `at` din dialog).
- Polilinii cu arce ca o singură entitate (ar cere bulge în polilinia Lapin).
