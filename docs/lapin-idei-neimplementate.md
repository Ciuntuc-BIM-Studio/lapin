# Inventar idei de funcții și tool-uri neimplementate — Lapin

> **Actualizat:** 19.12.2026, verificat față de `origin/main` (`7892c1677`, până la decizia DP 3914), `docs/history.md`, `docs/plan-*.md`, `docs/todo.md`, `ui/src` și `engine/src`.
> **Surse:** Forum (`forum.lapinbim.com`), In-App Feedback (`reports.sh`), GitHub Issues (`Ciuntuc-BIM-Studio/lapin`), note locale (`.local/idei-amanate.md`, `.local/triage-2026-12-16.md`, `docs/todo.md`).
> **Exclus:** modulele premium/private (`lapin-platform`, `lapin-urban`, `lapin-mep`, `lapin-rail`, `lapin-planning`) și bug-urile pure.
> **Structură:** Duplicatele au fost comasate; ideile sunt împărțite în **A (deja gata)**, **B (80–95% gata — completări mici)**, **C (clustere de idei asemănătoare care împart același subsistem)**, **D (idei de sine stătătoare)** și **E (decizii deschise)**.

---

## A. Implementate până la capăt (scoase din backlog)

| Idee | Unde e construită |
|---|---|
| Navigare fixă (sticky) în Project Browser `[App #292]` | DP 3111 |
| Ribbon pin/unpin `[Forum #523]` | DP 3691 |
| „Back to sheet” / „Stay here” după un viewport `[App #308]` | DP 3690 |
| Cursoare per tool + hover highlight `[Forum #530]` | DP 3703 (`toolCursor.ts`) |
| Click-and-drag fără selecție prealabilă `[App #275, #313]` | DP 3707 (`dragMoves`, în vederi 2D) |
| Corpuri tăietoare (Cutter bodies) `[Amânate #34]` | DP 1233 |
| Ghost preview pentru „Opening from a shape” `[Forum #528]` | DP 3712 (și 3600) |
| Structură de lemn pe mai multe straturi (double stud) `[Forum #519]` | DP 3740–3742 |
| Plafoane cu straturi, fără limita de 100 mm `[App #328]` | DP 3708 |
| Wipeout dedicat `[App #310]` | DP 3728–3729 |
| Freehand `[App #311]` | DP 3718 |
| Poligon regulat `POL` `[Forum #497]` | DP 3681 |
| Mască pentru mobilier în plan `[Forum #294]` | DP 942 |
| Eurocoduri S4 (EN 1992/1993/1995, anexe naționale, grad de utilizare) `[GH #26, #120]` | DP 742, 745, 974, 1064 |
| Grosime izolație pe trasee MEP `[App #284]` | DP 3710 |
| Platformă pe teren: selecție prioritară + volume cut/fill `[App #306]` | DP 3350, 84, 726 |
| Analiză energetică (export gbXML / EnergyPlus IDF) `[Forum #32]` | DP 1440–1441 |
| Linked DXF ca obiect selectabil `[App #274]` | DP 3725 |
| Documente de referință în CDE + MCP pe Atrium Server | DP 878 (R1–R7, R6b) |
| MCP bridge pentru modele locale mici (S0–S5) `[Amânate #43]` | DP 2743 |
| Notebook Python partea 2 (etapele 1–8) `[Amânate #63]` | DP 3500–3507, 3513 |
| Puncte de referință pe stâlpi structurali `[App #347]` | `structure/columnAnchor.ts` (9 puncte) |

---

## B. Aproape gata (80–95% construite — completări mici peste cod existent)

Acestea nu cer subsisteme noi; mecanismul principal e deja pe `main`:

| Idee | Ce există deja | Ce lipsește efectiv |
|---|---|---|
| **MCP batch într-un Undo** `[App #356]` | **DONE (`feat/group-b-completions`)** — expus `steps` + `label` în `lapin_execute` → `edit.batch` + `docs/mcp.md`. | — |
| **BCF compatibilitate BIMvision** `[Forum #500]` | `extensions.xsd` în BCF 2.1 și 3.0 (DP 3711) | Doar testare efectivă în BIMvision. |
| **Lock view în Split View** `[Forum #561]` `[Amânate #78]` | **DONE (`feat/group-b-completions`)** — `subscribeLockSource` sincronizează live pan/zoom între panourile Split View. | — |
| **Layer Visibility Tool** `[App #326, #343, #350]` | **DONE parțial (`feat/group-b-completions`)** — adăugat `CadLayer.Greyed` + modul `G` (`Greyed`) în `LAYERVIS`. | Straturile Xref/blocuri. |
| **Secțiuni de familii pliabile** `[App #293]` | `DialogFrame` (DP 2550) + `Furniture types` (DP 3112) | Reutilizarea aceleiași componente în celelalte panouri și dialoguri de tip. |
| **Linii de siluetă S2–S3** `[Amânate #30]` | **DONE engine (`feat/group-b-completions`)** — `silhouetteLines` + `silhouetteWeight` în `ViewStyles`. | Comutator UI în View Styles + pagina din ghid. |
| **Marcaje porturi deschise MEP** `[App #285]` | **DONE engine (`feat/group-b-completions`)** — `mepOpenPorts` per vedere în `ViewStyles`. | Comutator UI per vedere. |
| **Litere switch-leg** `[App #267]` | **DONE (`feat/group-b-completions`)** — `legLetterSize` și `legLetterOffset` (paper mm) în `SwitchLegs.cs`. | — |
| **Billboard-uri** `[App #312]` | Atribut `face`, rotație 3D, dialog, categoria `Billboards` (DP 3727) | Biblioteca de imagini (decizie de conținut) + instanțiere prin shader. |
| **Group Manager extins** `[App #269]` | **DONE engine (`feat/group-b-completions`)** — `group.setParent` cu detecție de cicluri + `ParentOf`/`ChildrenOf`. | Afișare arbore în UI + underlays. |
| **Opțiuni ZOOM** `[App #277]` | `All`, `Scale`, `Left`, `Right`, `Dynamic`, `Entity` (DP 3682) | Doar `Cut` (scos din domeniu — practic închis). |
| **Simboluri** `[App #291]` `[Forum #145]` | Edit la dublu-click (DP 3110, 3695), constrângeri 2D (DP 1374), tabele în simboluri | Doar controale neprintabile clicabile. |
| **Parts Editor: selecție sub-părți** `[App #327]` | Selecție per corp în 3D (DP 3705) | Chei din motor pentru selecție și în plan/secțiune 2D. |
| **Catalog MEP** `[Forum #563]` `[App #341]` | **DONE (`feat/group-b-completions`)** — adăugate 9 preseturi de întrerupătoare și corpuri de iluminat în `DeviceTypes.cs`. | — |
| **Snap overrides în 3D** `[Forum #154, #538]` | `TT`, `FROM`, `M2P`, `.X`/`.Y` în toate vederile 2D (DP 3702) | Extinderea lor în viewport-ul 3D. |
| **Connect / Trim / Extend** `[App #320]` `[Forum #279, #235]` | **DONE (`feat/group-b-completions`)** — `TRIM` șterge elementul neintersectat (`deleteIfNoCrossing` + comutator `E`). | Mici opțiuni la `EXTEND`. |
| **Implicite de afișare** `[Forum #564]` `[App #288]` | Ambele funcții există deja | Un singur aspect Cut implicit pentru materiale noi (`#564`); „Entire model” implicit în plan (`#288`, cere aprobare — inversează decizia 500). |
| **Scări: reguli flexibile per scară** `[App #281]` | **DONE (`feat/group-b-completions`)** — `rules` override per instanță în `StairBuilder.SpecOf` și `updateStair`. | — |

---

## C. Clustere de idei asemănătoare (fără duplicate, grupate pe subsistem)

### 1. UV Mapping 3D, Texturi & Finisaje de față
*Toate cer un model unic de UV mapping / aliniere per față sau strat, sincronizat între viewport-ul 3D și exporturi (`MeshScene.BoxUv`).*
- **Basic 3D Texture Mapping** — proiecții `Flat`, `Box`, `Cylinder`, `Sphere` per material/element. `[GH #265]`
- **Origine și rotație a texturii la nivel de strat de perete** (pentru placări/faianță aliniate exact). `[GH #266]`
- **Aliniere textură 3D în „Appearance” după modelul „2D graphics”** (încadrare pe lățimea stratului). `[GH #245]`
- **Finisaje de față (rest)** — muchie curbă ca o singură față, muchii pictabile la goluri, Paint face pe acoperișuri/scări/Studio, vopsea fără grosime (`plan-face-finishes.md`). `[Amânate #25]`

### 2. Panou Properties, Workspace & Bară de control 3D
- **Properties panel pe descriptori (rest)** — extindere de la pereți (DP 3881) la celelalte clase, tab „My properties”, tab IFC, catalog unic `propertyId` partajat cu Python/JSON, retragerea „Compact Properties” (`plan-properties-descriptors.md`). `[Forum #571]`
- **Proprietăți complete ale elementului înainte de plasare** (acum doar tipul la perete/plafon; rezolvabil natural prin motorul pe descriptori). `[App #331]`
- **Aceeași bară de control în toate vederile + Gizmo rotație vedere** *(comasat `#551` + `#278` + `#469`)* — etapa 1 construită (DP 3873); **rămân** tragerea View Cube-ului și săgețile de rotație, ordinea fixă, lista de stiluri, separarea aspectului de nivelurile de performanță. `[Forum #551, #469]` `[App #278]` `[Amânate #82]`
- **Bară contextuală dinamică (BricsCAD Quad, rest)** — `app.quad` / `Shift+F12` construit (DP 3151); **rămân** nivelurile la hover, editorul Quad, seturi pe clasă, învățarea pe utilizator, planșe și desene. `[App #296]` `[Amânate #21]`
- **Workspace-uri / pachete de UI partajabile (rest)** — workspace-uri (DP 243, 367) și bara plutitoare (DP 3719) construite; **rămân** mai multe bare cu nume, culori, nume per tool, export/import pachet UI. `[Forum #539, #454, #67]`

### 3. Modelare 3D directă, Unified Modelling & Work Planes
- **Strat unic de modelare (Unified Modelling U6–U8)** — U1–U5 construite (DP 3813–3917); **rămân** U6 (constrângeri pe bara comună), U7 (`Save selection as part` / `Explode part`), U8. `[Forum #548, #506]` `[Amânate #50]`
- **Modelare directă 3D + Fill-uri 2D în 3D** *(comasat `#569` + `Amânate #57`)* — fill-urile în 3D (DP 3223, neconstruit) și editarea liberă păstrată după conversia în element BIM. `[Forum #569]` `[App #232, #297, #324]` `[Amânate #57]`
- **Align to faces în 3D** — `element.align` cu plane, unealtă 3D, blocare pe față numită (`plan-modelling-workflow-421.md` §4). `[Forum #421]` `[Amânate #17]`
- **Planuri de lucru: blocare plan vertical cu ← / →** (stage P, DP 1082). `[Forum #362]` `[Amânate #20]`
- **Manipulator Universal (Gizmo 3D extins, rest)** — mutare/rotație/scalare de bază construite (DP 3726); **rămân** inelele sfert de cerc, `Mirror`, rotație/scalare liberă pe elemente native. `[Forum #570, #541]` `[App #322]`
- **SubD/NURBS (rest)** — SubD F1a–F1c și B-spline F2a construite (DP 780, 781); **rămân** F1e suprafață de teren, fit pe scanare, arbore de construcție (`plan-studio-freeform.md`). `[App #324]` `[Amânate #72]`
- **Domuri Studio (etapele 2+)** (DP 1138) și **Array în 3D (etapele 2+: căi în spațiu, helix, gizmo și grip-uri de array)** (`plan-array-sweep-3d.md`). `[Amânate #55, #56]`

### 4. Pereți cortină, Tâmplărie, Profile & Hosting
- **Hosting unitar (`IHosts`), host-aware snaps, Align & Distribute (`EQ`), categoria Host** *(comasat `#413` + `#321` EQ)* — propus (DP 1662); e baza pentru cortină `U5`. `[Forum #413]` `[App #321]` `[Amânate #46]` `[plan-hosting.md]`
- **Perete cortină unificat U4–U7 + Deblocare panou 2–5** — U0–U3 construite; **rămân** U4 (preseturi dus-întors cu ferestre/uși), U5 (părți imbricate), U6 (fețe Studio), U7 (plase diagrid/hex/Voronoi), membri ca elemente proprii și grilă live în 3D (`plan-curtain-unified.md`, `plan-curtain-unlock.md`). `[Forum #542]` `[Amânate #36, #47]`
- **Profile Manager unic P2–P7** — P1 și plinta construite (DP 3721–3722); **rămân** P2 profile parametrice, P3 balustrade și cornișe, P5 tâmplărie și cortină, P6–P7 (`plan-profile-manager.md`). `[Forum #529, #528]` `[Amânate #33]`
- **Style Manager uși/ferestre (J1–J7) + Tipuri fereastră + Jaluzele (rest)**:
  - Etapele J1–J7 (`plan-joinery-components.md`) și reprezentări 2D/3D separate per stil. `[Forum #313]` `[Amânate #59]`
  - Lățimi separate traversă superioară/inferioară/montanți `[App #354]` și ochi fix cu cercevea proprie + adâncime șprosuri `[App #357]`.
  - Ferestre cu jaluzele (rest după S1/S5): unghi propriu al elementului, comutator deschis/închis în stilul de vedere, lamele desenate/bibliotecă, formule, recunoaștere IFC (`plan-louvred-windows.md`). `[Amânate #29]`
  - Fișa de tâmplărie: tipuri cu arc desenate corect (nu dreptunghiuri) + bay windows per nivel (`docs/todo.md`).

### 5. Mobilier, Parts & Woodworking S2
- **Panouri rapide, ancore & inserare inteligentă (S4–S7)** *(comasat `#492` + `#493`)* — S1–S3 construite (DP 3180–3188); **rămân** lista de îmbinări per colț, tăieturi și canale, rotație globală a fibrei, alte tipuri de corp conducător (S4), puncte de ancorare + inserare pe față (S5), swap (S6), inserare în corp conducător / nișă (S7) (`plan-studio-furniture-panels.md`). `[Forum #492, #493]` `[Amânate #35]`
- **Studio parametric P2, P4 & interop STEP/FreeCAD (X1–X4)** — **rămân** P2 (legături la model, familii adaptive), P4 (părți imbricate în părți) și X1–X4 (`plan-studio-parametric.md`). `[Amânate #54]`
- **Woodworking S2: BOM, materiale mobilier & adaosuri** — vedere structură proiect + coloane de cant `[Forum #495]`, bibliotecă materiale miez/acoperiri/finisaje `[Forum #496]`, adaosuri de debitare `[Forum #494]`.

### 6. Pereți, Acoperișuri & Anvelopă (Arhitectură)
- **Pereți: grosime variabilă L3f–L3h & îmbinări complexe** — L3f (releveu), L3g (`faceEnds`), L3h (Archicad) (`plan-tapered-walls.md`); pereți de grosimi diferite cap la cap, nod de 3 capete, deschidere simplă cu închidere de tip (`plan-wall-joins-near-corners.md` §3); strat peste fețele peretelui (îmbinări la colțuri, cantități, hașuri — etapa 1 e DP 3868). `[Forum #508]` `[Amânate #15, #26, #45]`
- **Pereți: detalii rămase** — faze diferite (Existent/Nou) pe straturi ale aceluiași tip `[Forum #194]`, distanță auto-join reglabilă `[Forum #213]`, finisaj glafuri pe pereți curbi + păstrare cap ascuțit/etichete la conversia în gol (`docs/todo.md`).
- **Acoperișuri (rest)** — plan de șarpantă cu etichete și cote (etapa 2), plan de pod tăiat sub cotă, jgheab în jurul tăierii, pereți-obraz (`plan-roof-drawings.md`, `plan-roof-cutout.md`) `[Amânate #27, #28]`; tip și parametri IFC pe fiecare `IfcSlab (ROOF)` de pantă (DP 2865) `[GH #139]`.
- **Anvelopă (Shell — rest)** — celule din aranjament planar (DP 3831), solver de constrângeri (DP 3828, 3830), cuțite poligonale/oblice cu schițatorul (DP 3826, 3834), S3–S7 din `plan-shell-engine.md`. `[Amânate #53]`

### 7. Vederi, Cote, Text, Planșe & Performanță
- **Plan Regions (R1–R5)** — zonă din plan cu propriul view range (`plan-plan-regions.md`, DP 1661). `[Forum #414, #253]` `[Amânate #38]`
- **Trace & Reference (rest)** — referințe pentru secțiuni, elevații și detalii, bara contextuală (etapa 5), B3–B4 (`plan-trace-reference.md`). `[Forum #436, #270]` `[Amânate #52]`
- **Vederi derivate & Crop** — elevații pe direcție liberă `[App #319]`, creare vederi prin secționarea unei vederi de bază `[Forum #515]`, crop poligonal pe plan/secțiune cu tip de linie propriu `[Forum #402]`, salvarea pozițiilor vederilor pe planșe `[Forum #211]`.
- **Vederi înghețate (Frozen Views)** `[App #338]` + **Actualizarea elementelor în fundal** (fără blocarea UI) `[App #348, #187]`.
- **Scope box & Grile (rest)** — `LapinScopeBox`, capete legate, opțiunea „Z”, mâner offset etichetă, dublu-click pe text etichetă, poziții per etaj. `[Forum #421, #362, #540]` `[Amânate #18, #19]`
- **Cote & Cote temporare (rest)** — cote temporare pe pereți curbi (lungime arc + rază), restul lanțurilor A–F, text de cotă deasupra liniei `[Forum #415, #518, #399, #229]` `[Amânate #44]`; întrerupere pe fața dinspre cameră în unghi ascuțit + decizia pentru cota permanentă read-only `[Forum #509]` `[Amânate #85, #87]`.
- **Text bogat (Rich Text T5–T6)** — T1–T4 construite (DP 2357–2362); **rămân** T5 (etichete, tabele, title blocks), T6 (text asociat, DP 2589), coloane, chenar per latură, fracții stivuite, tab stops, grip de rotație (`plan-rich-text.md`). `[GH #95]` `[Forum #148]` `[Amânate #32]`
- **Visibility / Graphics (rest din `docs/todo.md`)** — culoare/hașură pe subcategorie, grosime linie pe filtre, override în linkuri Custom, link ca underlay, halftone pentru imagini trasate, DXF 3D după categorii. `[Amânate #68]`
- **Area Plans (rest)** — R2 (suprascriere față per perete, linie de proprietate) + sumare automate ale clădirii. `[Forum #200]` `[Amânate #67]`

### 8. Structură, Termică & Pachete Naționale
- **Bare structurale 3D** — **Stâlpi și grinzi înclinate S2–S8** (capete, plasare, stâlpi înclinați, armătură, analiză, IFC, atașare acoperiș; `plan-slanted-members.md`) `[Forum #544]` `[Amânate #48]` + **Membri din linii M2–M4** (`plan-members-from-lines.md`) `[Forum #502]` `[Amânate #49]`.
- **Verificări ACI 318-25 & AISC 360-22 (etapele 2–3)** — stâlpi, plăci, pereți, forfecare ACI; profile U/L/T, secțiuni compuse/zvelte, torsiune, verificări combinate AISC (`plan-aci-aisc.md`). `[GH #190]`
- **Armătură liberă 3D (rest)** — BF3D și restul etapelor din planul 928 + decizia open vs premium. `[Forum #175, #23]` `[Amânate #58]`
- **Termică & Condens**:
  - **Date de ansamblu Etapa 2** — plăci și acoperișuri, coloane în schedule „Type assemblies”, import IFC `Pset_*Common`, proprietățile `ρ, c, μ, sd` (`plan-assembly-data.md`). `[GH #124]` `[Forum #411]` `[Amânate #22]`
  - **Verificare condens interstițial (Glaser, EN ISO 13788)** — etapa 1: condiție de calcul (θ, p_sat, p, f_Rsi, tabel + grafic); etapa 2: metoda lunară cu date climatice per proiect. `[GH #262]`
- **Pachete naționale (rest)** — N4 (foc), N5 (limite U), N7 (suedez), India (`#161`), Thailanda faza 2 (`#170`, `#218`), Polonia (`#339`), România starter template (`#342`), colecții în store, P5/P8/P9. `[GH #161, #170, #218]` `[App #339]` `[Forum #342, #261]` `[Amânate #23, #24]`

### 9. Randare & Export 3D Live
- **Punte de randare (Render Bridge — rest)** — scriitorul FBX într-o extensie de magazin pentru D5 (F1–F3) și sincronizarea live fără reîncărcare manuală (`plan-render-bridge.md`). `[Amânate #75]`
- **Blender LiveSync** (S6, neconstruit). `[Forum #319]` `[Amânate #65]`
- **Instanțiere 3D (puncte rămase)** — glTF/USD/COLLADA cu instanțiere reală, plan și picking BVH la 1M elemente, sacadări la rotire, bare de armătură ascunse (`plan-instancing.md`). `[GH #202]` `[Amânate #42]`

### 10. Import, Poduri BIM, Formate & Nori de puncte
- **Podul Revit / Archicad (rest)** — `.gsm`/`.pln` offline, pereți cortină/balustrade/scări Archicad, publicarea extensiei (`plan-bim-bridge.md`, `plan-archicad.md`). `[Forum #128, #324]` `[Amânate #69, #70]`
- **Mapping Manager reutilizabil** (hărți de import clase/parametri — necesită spec). `[App #318]`
- **Plugin-uri de format (F2–F4)** — formate integrate listate, DWG prin plugin, cititor `.vwx` (cere decizie legală/strategică) (`plan-format-plugins.md`). `[App #299]` `[Amânate #41, #71]`
- **Import fișiere mari: experiență (S1–S4) & performanță (P1–P5)** — rezumat import, linie de cost, „Add more from this file…”, pre-pass paralel (`plan-import-experience.md`, `plan-import-performance.md`). `[Forum #274]` `[Amânate #37, #76]`
- **Nori de puncte & Scan-to-BIM (rest)** — index păstrat lângă proiect, secțiuni desfășurate, export DXF cu felia de nor, snap în schițe 3D Studio (`docs/todo.md`); Gaussian Splats G5 (export browser) și obiecte de bibliotecă din etichete de viziune. `[Amânate #73]`

### 11. AI Local, Extensii & Web/Multiplayer
- **MCP modele mici S6 (embeddings)** (parțial, oprit implicit) + **Model AI local (Devstral + LoRA/MLX)** (`plan-local-model.md`). `[Amânate #43, #74]`
- **Extensii din zip (E3–E5)** — șabloane/doc (E3), SDK (E4, DP 3511), verificări platforme / notarizare / SmartScreen (E5). `[Amânate #40]`
- **Legături web (rest)** — dialog Allow/Deny, `Preferences → Connected sites`, linkuri din date inline (`plan-web-connect.md`). `[Amânate #66]`
- **Multiplayer & motor în browser (rest)** — verificarea etapelor rămase din `plan-multiplayer.md` / `plan-browser-engine.md`. `[Amânate #77]`

---

## D. Idei de sine stătătoare (negrupate)

- **Extensii noi propuse:**
  - **Canvas de ideare stil Miro → Celule → Shell (cu context AI & MCP)** `[Idee Ionuț, 19.12.2026]` — extensie Lapin cu un canvas liber în aplicație pentru idearea timpurie a planului unei clădiri folosind unelte *loose*:
    - poligoane libere tratate ca **celule**; celulele așezate una lângă alta formează un **complex de celule** care generează/conduce un **Shell (Anvelopă)** (aliniat cu `plan-shell-simple.md` / `plan-space-layout.md`);
    - fiecare celulă configurabilă asemeni unei **încăperi (`Room`)**: funcțiune, uși, ferestre, finisaje interioare;
    - elemente de whiteboard stil Miro pe același canvas: **notițe** (sticky notes/text), **scheme logice**, conexiuni/adiacențe și diagrame funcționale;
    - **citibil de AI & MCP**: textul, notițele, schemele logice și structura complexului de celule sunt expuse ca context atât pentru **asistenții AI din aplicație**, cât și pentru **Lapin MCP** (pentru generare/rafinare ghidată de tema de proiectare).
- **UI / Platformă:**
  - **Meniu nativ macOS** — mutarea meniurilor Lapin în bara nativă macOS (fără două rânduri). `[Forum #573]`
  - **Reordonare drag-and-drop în Project Browser** (vederi, layout-uri, planșe). `[Forum #574]` `[App #268]`
  - **Unificarea prompt-urilor, input-ului și istoricului de comenzi** în toate tool-urile. `[Forum #498]` `[App #247]`
  - **Suport 3D Mouse (SpaceMouse) S1 WebHID / 6DOF** (așteaptă tester cu dispozitiv). `[Forum #520, #261]` `[Amânate #14]`
  - **Copy / Paste între proiecte (`Ctrl+C` / `Ctrl+V`)** (`plan-copy-between-projects.md`, DP 2293). `[Amânate #16]`
  - **Opțiuni de proiectare (Design Options)** (`plan-design-options.md`, DP 1800). `[Forum #422]` `[Amânate #51]`
  - **Section Box — precizie și îmbunătățiri de flux**. `[App #335]`
  - **Lapin pe Flathub + testare/lansare Linux arm64** (`plan-flathub.md`). `[GH #168]` `[Forum #331]` `[Amânate #64]`
  - **Atașare mai multor fișiere / capturi la un raport in-app**. `[App #317]`
- **Arhitectură / Sit / MEP / Drafting:**
  - **Goluri de ventilație și claustra (Vents & breeze blocks)** (`docs/todo.md`).
  - **Rute de evacuare E2–E6** (graf, distanțe, fundături, între etaje, IFC; `plan-escape-routes.md`). `[Amânate #39]`
  - **Clădiri din pământ (S2+) & berm de pământ + arce rotunde (B1–B5)**. `[Amânate #61, #62]`
  - **Balcon de colț mai flexibil** `[Forum #193]` și **Ascensoare: actualizări** (vague) `[App #337]`.
  - **Fonturi SHX (single-stroke) clean-room** (`plan-fonts.md` stage 4). `[Amânate #31]`
  - **Disciplină „Coordination”** la nivel de proiect/vedere `[Forum #273]` și **Desenare curbe extinsă** (verificare pe toate elementele) `[Forum #293]`.
  - **Tubulaturi și țevi double-line în plan** cu fitinguri și simboluri ISO 4067. `[App #283]`
  - **Joncțiuni de alei J2–J3** (3D + borduri/rigole/trotuare) `[Forum #421]` `[Amânate #86]`, **Parcele multiple pe un teren** `[App #346]`, **Teren din curbe CAD plate** (cote din texte + curbe din mai multe bucăți) `[GH #208]`, **Coordonate absolute și relative** (afișare/introducere explicită) `[Forum #295]`.
  - **LOD (rest):** oțelul ca linie în 3D, simboluri de sit după LOD vs scară (`docs/todo.md`).
  - **BIM Open Schema (`.bos`) comprimat Brotli în web** (`docs/todo.md`).
- **Documentație:**
  - **Ghidul de utilizare în celelalte limbi** — 27 pagini lipsă pe limbă în `da, de, es, fr, it, pl, pt, lo`; `sv` și `el` nu au ghid deloc. `[Forum #261, #209]` `[Amânate #9]`

---

## E. Decizii deschise (așteaptă aprobarea ta)

1. **Cota permanentă strict read-only** (`Forum #509`) — contrazice decizia 96.
2. **„Entire model” ca afișare implicită în plan** (`App #288`) — inversează decizia 500 și schimbă imaginile din ghid/golden tests.
3. **Armătura liberă 3D (`BF3D` / `LapinFreeBar`)** (`Amânate #58`) — limita între modulele open și cele premium.
4. **Vectorworks `.vwx` (reader Rodeo)** (`App #299`, `Amânate #71`) — decizie legală/strategică.
5. **Biblioteca de imagini pentru Billboards** (`App #312`) — ce pachet de imagini intră în aplicație.
