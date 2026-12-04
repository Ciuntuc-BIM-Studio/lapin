# Plan: Viteză și performanță pentru modele mari (native și importuri IFC)

Creat pe 01.12.2026 în urma auditului complet al motorului C#, importatorului IFC, formatului `.lapin`, protocolului de transport și interfeței 3D/React (audit făcut de alt model, Gemini). Verificat pe cod la 04.12.2026: vezi §0; fiecare punct poartă marca verificării.

**Mărci:** ✓ confirmat în cod · ✗ nu e o problemă (de ce) · ~ deja făcut (unde) · ? de măsurat înainte de a lucra.

## 0. Verificat pe cod la 04.12.2026 (commit 0ae22becb)

Fiecare punct a fost citit în codul de pe `origin/main` (0ae22becb). Auditul inițial (Gemini) a avut dreptate în cele mai multe privințe, dar multe numere de linie erau vechi și câteva premise erau greșite sau deja tratate.

| Etapă | ✓ confirmat | ✗ greșit / nesigur ca propus | ~ deja făcut (total sau parțial) | ? de măsurat |
|---|---|---|---|---|
| S1 | 13 | 0 | 0 | 2 (3, 4: câștigul, nu problema) |
| S2 | 4 | 2 (excluderea copiilor LOD din pick; muchiile motorului pentru snap) | 2 (cache `EdgesGeometry`, throttle hover) | 0 |
| S3 | 3 | 0 (dar 3.3 riscant: muchiile la seam-uri) | 0 | 0 |
| S4 | 5 | 0 | 2 (`sendcut` încercat și amânat; matrice mici copiate) | 2 (`BoxGrid`, frame-uri ținute) |
| S5 | 10 | 1 (`BinaryArray` pentru corpuri: rupe formatul 3) | 0 | 2 (`Index.Scan` SIMD, `Welded`) |
| S6 | 6 | 1 (virtualizare `ProjectBrowser`: sute de rânduri, câștig mic) | 0 | 1 (`slice()` în worker) |
| S7 | 3 | 0 | 1 (cache `diskcache` există doar ca prototip, fedc6bdf9) | 1 (proiecție per corp partajat) |

**Afirmații greșite sau de corectat, cele mai importante:**
- S2.3: `new THREE.EdgesGeometry(g, 20)` **nu** se reface la fiecare `pointermove`: `edgesOf` (`ui/src/viewport/sketch/edges.ts:35-39`) îl ține într-un `WeakMap` pe geometrie. Rămâne reală traversarea completă a scenei (`scene3d.ts:57-66`). Muchiile `RenderPart.Edges` ale motorului nu pot înlocui snap-ul (sunt tăiate la seam-uri; snap-ul folosește pragul de 20°).
- S2.2: „exclude variantele LOD inactive din pick” ar pierde instanțele aflate departe (ele există doar în copia lor). Regula: pick-ul folosește părțile reale, deci BVH-ul trebuie să testeze geometria reală cu matricea instanței.
- S2.4: throttle-ul de 80 ms există deja (`Viewport3D.tsx:1780`), iar cu `planesOn` modelul e întrebat doar când un plan e sub cursor; ținta reală e calea face-tools (`pickAt` + `doc.query` la fiecare cadru).
- S3.3: instanțierea elementelor native intră în conflict cu muchiile tăiate la seam-uri per element (`Session.cs:1350-1376`) și cu filtrele de geometrie care renunță la `Instance` (`Session.cs:1226`).
- S4.3: `sendcut` a fost deja prototipat (`docs/experiment-editing-speed.md:85-112`: frame 1,5 MB → 60 KB, 3 teste rupte) și amânat până se măsoară costul aplicării diff-ului în UI.
- S5.2: liniile citate în `MeshRecognition.cs:152-161` sunt logica de umplere uși/ferestre; poarta e bucla secvențială de la `MeshRecognition.cs:230-250`. Refolosirea build-urilor din `Enforce` cere invalidarea vecinilor după un revert (îmbinările lor se schimbă).
- S5.4: corpurile stocate sunt deja base64 compact (`v64`/`t64`, `StoredBodies.cs:117-156`); o coloană Arrow `BinaryArray` schimbă schema formatului 3 (ar cere versiune nouă + `IProjectUpgrade`). Varianta sigură: aceleași intrări, necomprimate.
- S7.1: proiecția o singură dată per `LapinSharedBody` nu e sigură pentru HLR: ocluzia dintre instanțe cere fețele fiecărei instanțe; câștigul de la 62 s nu e măsurat.
- S1.5 (descoperit la verificare): `ForeignFurniture.Recognize` nu verifică clasa, iar `IfcImport` oferă fiecare element tuturor recunoscătorilor, deci nota de import „N left as reference: furniture given without its body as a mesh” număra practic toate elementele ne-mobilier. Corectat în S1 (recunoscătorul refuză alte clase fără să le numere).
- Descoperit la măsurare (nu era în audit): `RenderLod.Of` (`MeshSimplify.Levels`) durează ~66 s pe o foaie plană în V de 115.200 triunghiuri (grilă regulată), iar sesiunea o plătește la `Load` și din nou la `Snapshot`; un dom închis de 1,2M triunghiuri e rapid. Un teren sau un mesh importat cu zone plane mari poate cădea în același caz: de investigat (propus înaintea S2).

**Planuri existente pe care se sprijină:** `docs/plan-instancing.md` („Still open”: BVH pe instanțe, planul la 1M, solidul unei părți-mesh care rămâne în cache — exact S1.2), `docs/plan-display-precision.md` (LOD-urile, pick pe copie pentru instanțe îndepărtate), `docs/experiment-editing-speed.md` (`sendcut`, `diskcache`, `BoxGrid` 2–3 ms per diff pe gen-10, memo-uri).

**Modele de referință disponibile pe acest Mac (04.12.2026):** doar `Bloc-P-4.ifc` (în `~/Documents/GitHub/Lapin/modele/`); `gen-10` se generează cu `LAPIN_EDIT_BENCH_GEN` din el. `cubes_1m_fixed.ifc` și `02767_…ifc` nu sunt pe disc: măsurătorile S1 pe ele rămân de făcut; pentru S1.1–S1.3 s-au folosit corpuri sintetice în teste.

## 1. Context și ce există deja

Lapin are deja câteva fundații importante pentru modele mari, pe care acest plan le continuă fără să le dubleze:

- **Instanțiere IFC și corpuri partajate** (`docs/plan-instancing.md`): `LapinSharedBody`, dedup structural (`IfcMappedItem` / `IfcProductDefinitionShape`) + dedup prin hash pe translații, `InstancedMesh` în `instancing.ts`, frame-uri binare `LPF1` împărțite în pachete de 20.000.
- **Precizie și LOD-uri de ecran** (`docs/plan-display-precision.md`): `Chords` (1 mm), `MeshSimplify.Levels` pentru părți ≥ 256 triunghiuri, preseturi Fast / Balanced / Precise.
- **Viteză de editare și buget de memorie** (`docs/experiment-editing-speed.md`): cache de tăietoare (`ModuleCatalog.CandidatesOf`), `fsync` asincron pe jurnal, memo undo/redo cu versiuni exacte, curățarea tabelelor de seam-uri și eliberarea etajelor nefolosite (`SessionTuning`).
- **Optimizator IFC de la fișier la fișier** (`docs/ifc-optimize.md`): simplificare, curățare, hărți partajate și eliminare orfani.

**Ținta acestui plan:**
- **Modele native mari** (10.000–50.000+ elemente): editare fluidă (< 50 ms pe editare locală), 60 fps în viewport, selecție/picking instant (< 10 ms), deschidere/salvare rapidă.
- **Importuri IFC mari** (100.000–1.000.000+ elemente sau fișiere de 250 MB–1,2 GB+): timp de import și memorie RAM reduse cu 2–5×, fără blocaje în UI (arbore, selecție, orbit), desene 2D utilizabile.
- **Browser (WASM)**: fără OOM sub limita de 2 GB, fără blocaje pe jurnalul OPFS sau transferuri redundante.

## 2. Reguli care nu se schimbă

- **Geometrie și fidelitate identice**: optimizările nu schimbă volumele, GlobalId-urile, desenele 2D sau poarta `RecognitionFidelity`. Fiecare etapă pe motor trece testele de echivalență (`EditingSpeedTests`, `IfcBenchmarkTests`) și suita completă (`pnpm typecheck && pnpm test`).
- **MIT curat**: fără dependențe cu licențe incompatibile (`pnpm check:licenses`). `three-mesh-bvh` este deja instalat în `ui/package.json` (MIT).
- **Măsurare înainte și după**: fiecare etapă se validează în `Release` (`LAPIN_ENGINE_CONFIG=Release`) pe aceleași modele de referință (`Bloc-P-4`, `gen-10`, `cubes_1m_fixed.ifc`, `02767_0_IDP_EJE_ARQ+EST+MEP.ifc`) și se notează numerele măsurate.

---

## 3. Etapele planului

### S1. Quick Wins critice (bug-uri de memorie, O(N²) și blocaje de interacțiune)

Efort redus, risc mic, impact imediat vizibil atât pe modele native cât și pe IFC.

#### Motor C# & Import IFC
1. ✓ **Fix bug `Forget` / `MaintainMemory`** (`engine/src/Platform/Lapin.Platform/Session.cs:1384` în `Forget`, `Session.Builds.cs:249` în `MaintainMemory`; `GeometryPart.HasSolid` în `Module.cs:542`): verifică `p.HasSolid` înainte de a accesa `p.Solid` când cureți `_planes`, ca eliberarea de memorie să nu mai declanșeze materializarea `FaceSolid(v, t)` pe mesh-uri > 100k triunghiuri. *Verificat:* `_planes` nu ține niciodată solidul unei părți-mesh (`Emitted` sare peste `part.Mesh != null`, iar corpurile stocate nu au seam-uri: `Seamed`), deci accesul la `p.Solid` acolo doar construia solidul ca să-l caute degeaba.
2. ✓ **Nu reține permanent `_solid` pe mesh-uri mari în `StoredBodies._shared`** (cache-ul: `StoredBodies.cs:203`; părțile-mesh: `StoredBodies.cs:266-270`; păstrarea: `GeometryPart.Solid`, `Module.cs:532-539`): pentru părțile `> MeshFrom` (100k triunghiuri), construiește `Solid`-ul la cerere fără să-l salveze definitiv pe `GeometryPart`-ul din cache (sau folosește `WeakReference<Solid>`), eliberând sute de MB de Gen2 după un desen/export. *Verificat:* deschis și în `docs/plan-instancing.md` („Still open for such a file”: ~0,7 GB pentru uscătorul de 6,8M triunghiuri). `WeakReference` e sigur: cât timp cineva ține solidul, același obiect se întoarce (cache-urile pe identitate rămân valabile); `FaceSolid` e determinist.
3. ✓ ? **Sparge `lock (_meshes)` per-cheie** (`Session.cs:1390-1412`, `MeshOf` / `MeshOfLocked`): înlocuiește lock-ul global cu un lock per mesh id, ca thread-urile din `Parallel.For` (`BuildMany`, `Session.cs:1178`) să poată tesela și calcula `RenderLod.Of` în paralel. *Verificat:* teselarea și LOD-urile fiecărui corp partajat rulează sub lock-ul global; câștigul depinde de numărul de corpuri partajate distincte (de măsurat). `_meshesSent` (un `HashSet`) trebuie să rămână protejat.
4. ✓ ? **Elimină alocările per-vertex/triunghi în `ManifoldBooleans`** (`engine/src/Geometry/Lapin.Booleans/ManifoldBooleans.cs:100-138`): `SelectMany(v => new[] { ... })` (un tablou per vârf), `tris.AddRange([...])` (un tablou per triunghi) și `Enumerable.Range(...).Select(...).ToList()` la citire → bucle directe pe tablouri prealocate. Apelul `Check(m)` după `ToManifold` (liniile 59, 82) e redundant (`ToManifold` verifică deja, linia 112), dar e ieftin. Câștigul față de manifold însuși e de măsurat.
5. **Pre-filtru pe clasă în `PrepareForeign` + bailout `IFCPOLYGONALFACESET` + relații în `MeshRecognition`**:
   - ✓ În `IfcImport.Recognition.cs:406-420` (`PrepareForeign`) și `:66-88` (`Recognize`), filtrează candidații după `IIfcRecognizer.Takes` (există deja în contract, `Recognition.cs:260`, și e folosit de `MeshRecognition.cs:108`) *înainte* de `Foreign()` / `model.Prisms` / `model.Bounds`. Atenție: un element marcat componentă (`Lapin_Component`) e oferit ca `IfcFurniture` (`Foreign`, linia 560), deci filtrul ține cont de asta. Efect secundar: dispare nota falsă „furniture given without its body as a mesh” (vezi §0).
   - ✓ În `IfcShapes.cs:179-185`, adaugă limita `MaxPrismFaces` (4000, `IfcShapes.cs:114`) și pentru `IFCPOLYGONALFACESET`, ca pentru B-rep (linia 173).
   - ✓ În `MeshRecognition.cs:535-536` (`Related`, apelat la linia 181), `m.Relations` sortează toate relațiile la fiecare element (O(N·R log R)). Corecția: indexul pe care modelul îl are deja, `IModelView.RelatedBy(id)` (aceeași ordine de creare, același filtru), nu un dicționar construit o dată (modelul se schimbă în buclă).

#### Viewport 3D & UI
6. ✓ **`shadowMap.autoUpdate = false`** (`ui/src/viewport/Viewport3D.tsx:1009-1010`): umbra soarelui e încadrată pe model (`fitShadow`), nu pe cameră, deci nu trebuie refăcută la fiecare cadru de orbitare. Se marchează `needsUpdate` la orice invalidare care nu vine din cameră, la schimbarea LOD-urilor (elemente, instanțe, vegetație), la reîncadrarea umbrei și cât timp lămpile camerei (rig-ul) aruncă umbre.
7. ✓ **Dezactivează raycast pe `LineSegments` native** (`ui/src/viewport/Viewport3D.tsx:289`, în `meshOf`): muchiile nu au `nodeId`, deci orice lovitură în ele e aruncată de `pickAt` (`nodeOfHit`), dar e calculată cu pragul de ~6 px. Linework-ul (linia 318) rămâne pickabil.
8. ✓ **Decuplează `useEffect`-ul monolitic din `Viewport3D.tsx`** (acum `Viewport3D.tsx:2557-2622`): un click de selecție re-rulează tot (traversarea fiecărui element, `diagramLooks`/`xrayLooks`, `flatTextures()` cu `scene.traverse()`, `boxDirty`). *Verificat:* `highlight` atinge doar emisia, `look` doar culoarea/opacitatea/vizibilitatea, deci o schimbare doar de selecție (fără X-ray, unde aspectul depinde de selecție) poate re-evidenția doar elementele care și-au schimbat starea.
9. **Fix O(N²) în arborele IFC și remount-uri React**:
   - ✓ În `ui/src/shell/ifcTreeModel.ts:42,50,59`, înlocuiește `[...(map.get(k) ?? []), n]` cu `arr.push(n)`.
   - ✓ Componentele definite în corpul render-ului (`Fold`, `Leaf`, `Element` din `IfcTree.tsx:38-84`; `Row`, `Dup`, `Kind`, `SetGroup` din `ProjectBrowser.tsx:201-300`) se remontează la fiecare render (tip nou de componentă). În `IfcTree` contează (mii de rânduri, plus `selected.includes` per rând); în `ProjectBrowser` sunt sute de rânduri, câștig mic.
   - ✓ `const ui = useUi()` din `ProjectBrowser.tsx:61` și `PropertiesPanel.tsx:265` (`FrontViewPanel`) se abonează la tot store-ul: selectori granulari (`useShallow`).

**Verificare S1:** timpi pe `gen-10`, `cubes_1m_fixed.ifc` și `02767_...ifc`; selecție/orbit în DevTools Performance fără spike-uri de > 16 ms; memorie după plan 2D pe fișierul de 1,2 GB. *Pe 04.12.2026 doar Bloc-P-4 și gen-10 sunt pe disc (vezi §0 și rezultatele S1 la final).*

---

### S2. Picking, Hover și Snap 3D instantaneu (`three-mesh-bvh`)

Țintă: picking de la 0,8–1,8 s → **< 5 ms**, snap 3D fără blocaje la `pointermove`, 60 fps și cu `GTAOPass`.

1. ✓ **BVH pe geometrii (`three-mesh-bvh`)**: `three-mesh-bvh` 0.9.18 e în `ui/package.json:34`, dar nefolosit în cod (doar printr-un comentariu din `pathTraceView.ts`, venit cu `three-gpu-pathtracer`). Picking-ul (`Viewport3D.tsx:1645-1659`) e `intersectObjects` simplu. Construiește `MeshBVH` (asincron sau la cerere, peste un prag) pe mesh-urile native grele și pe geometriile partajate din `instancing.ts`, cu `firstHitOnly` acolo unde se cere doar prima lovitură (nu în `hitsAt`, Tab).
2. **BVH / grilă spațială pe instanțe în `instancing.ts`** (`ui/src/viewport/instancing.ts:393-397`):
   - ✓ Înlocuiește scanarea liniară a tuturor instanțelor cu un BVH pe cutiile instanțelor vizibile (deschis și în `docs/plan-instancing.md`, „Still open”).
   - ✓ Exclude din `pickables()` variantele goale (`faded` cu 0 instanțe). ✗ **Nu** exclude variantele LOD: o instanță îndepărtată există doar în copia ei. Pentru regula „pick pe părțile reale”, BVH-ul testează geometria reală cu matricea instanței.
3. **Optimizare 3D Snap (`ui/src/viewport/scene3d.ts:57-118`)**:
   - ✓ Înlocuiește traversarea completă a scenei (`meshes()` cu `traverseVisible` la fiecare apel, `segmentsNear()`) cu interogare pe BVH / frustum în jurul cursorului. Notă: `meshes()` lasă deoparte `InstancedMesh`, deci snap-ul 3D ignoră azi instanțele.
   - ~ `EdgesGeometry` e deja în cache per geometrie (`sketch/edges.ts:35-39`, `WeakMap`). ✗ Muchiile `RenderPart.Edges` nu-l pot înlocui (alt prag, tăiate la seam-uri).
4. **Hover & GTAO**:
   - ~ Throttle-ul de 80 ms există (`Viewport3D.tsx:1760-1820`, linia 1780); cu `planesOn` modelul e întrebat doar când un plan e sub cursor. ✓ Rămâne calea face-tools (de la 1795): `pickAt` + `doc.query` la fiecare cadru.
   - ✓ `scene.traverse()` la fiecare randare GTAO (`render3d.ts:189-205`, nu 152-160). Mai sigur decât o listă explicită: rezultatul ținut în cache și invalidat la restyle (o listă separată riscă să iasă din pas cu fazele și `VisibilityGraphics`).

**Verificare S2:** benchmark `pickAt` și `snap` pe 100k și 1M instanțe + modelul de 1,2 GB (țintă < 10 ms p95); test vitest pentru acuratețea `faceHit` și a normalei transformate pe instanțe.

---

### S3. Reducerea draw calls pentru modele native (Material Pooling, Batching & Instancing Nativ)

Țintă: reducerea draw calls pe modele native de 10k–50k elemente de la 20k–150k+ la **câteva sute**.

1. ✓ **Material Pooling pentru elemente native** (`Viewport3D.tsx:220, 240` → `standardMaterial`, `materialLook.ts:39`, un material per mesh și per față; instanțele împart deja unul per parte, `instancing.ts:86-87, 298`):
   - Partajează materialele după o cheie de aspect.
   - Atenție: `highlight`, `look`/`tint` mută azi materialul fiecărui mesh (emisie, culoare, opacitate); cu pooling, selecția și aspectele trebuie mutate pe overlay sau atribut per obiect.
2. ✓ **Batching pentru geometria nativă statică** (nu există `BatchedMesh`/`mergeGeometries` în cod; amânat explicit în `docs/plan-instancing.md:44` și `docs/plan-display-precision.md:50`, „de măsurat întâi”).
3. ✓ **Instancing nativ (`SharedInstance`) în motor** (azi emis doar de `StoredBodies.cs:187` și `Studio/Lapin.Studio/Parts.cs:317`). **Riscant:** muchiile elementelor native sunt tăiate per element la seam-uri (`Session.cs:1350-1376`), iar orice filtru de geometrie care schimbă părțile renunță la `Instance` (`Session.cs:1226-1227`); instanțierea ar schimba muchiile desenate sau ar fi abandonată în practică. Doar pentru elemente fără seam-uri (mobilier, corpuri de iluminat, componente).

**Verificare S3:** comparație `renderer.info.render.calls` și FPS pe `gen-10` (13.670 elemente native) și pe un model arhitectural cu 30k+ elemente; verificarea vizuală a selecției, X-ray, fazelor, clipping planes și `VisibilityGraphics`.

---

### S4. Motor nativ: Editare incrementală, Memorie pe instanțe & Transport eficient

Țintă: editări locale O(k) în loc de O(N), trafic WebSocket redus cu 80–95% pe editări, RAM redus pe IFC cu 100k–1M instanțe.

1. ✓ **Elimină clonarea și pinning-ul de `Solid` pe instanțele `LapinSharedBody`** (`StoredBodies.cs:184` cu `Place`, `StoredBodies.cs:223-237`; `Session.cs:1237` `pinned = g?.Instance != null`; `Session.Builds.cs:183, 238` nu eliberează build-urile fixate). Atenție:
   - cutiile din cele 8 colțuri transformate sunt mai largi decât cele din vârfuri (schimbă ce găsesc `BoxGrid` și vecinii): exacte pentru transformări rigide;
   - filtrele `IGeometryFilter` citesc `g.Parts` la build: solidul leneș trebuie să le rămână disponibil;
   - fixarea a fost adăugată pentru un bug (redo pierdea mesh-ul instanței, `docs/experiment-editing-speed.md:96`).
2. ✓ ? **`BoxGrid` incremental în `Session`** (`new BoxGrid(_built)` la `Session.cs:941` în `Snapshot` și `:1108` în `DiffOf`; clasa la `:1272-1300`). Măsurat 2–3 ms per diff pe gen-10 (`docs/experiment-editing-speed.md:26`); de măsurat la 1M.
3. ~ **`sendcut` curat în `DiffOf`** (`Session.cs:989-1119`, `Emitted` la `:1350`): deja prototipat și neadoptat (`docs/experiment-editing-speed.md:85-112`: 1,5 MB → 60 KB, 3 teste rupte; versiunea reală cere o listă separată „rebuilt”). De reluat după ce se măsoară costul aplicării diff-ului în UI.
4. **Transport `LPF1` & aplicare diff în UI**:
   - ✓ `Session.Parts` (`Session.cs:952-967`) pune tot `d.Meshes` în primul pachet; `EngineDispatcher.cs:762` codifică toate pachetele în `_callerFrames` deodată (`:692`), la fel `EngineHub.Broadcast` (`:371-383`).
   - ✓ `double[]` (`PlanItemDto.Points`, `Wire.cs:20`; `RenderItem.Snaps`, `Wire.cs:74`) merg ca numere JSON (`BinaryFrame.cs:69-78` are convertoare doar pentru `float[]` și `int[]`). Trebuie să rămână float64, altfel se schimbă desenele.
   - ✓ `ui/src/engine/session.ts:59-80` (`applyDiff`, legat la `:193`): `new Map(...)` × 3 și `setState` per pachet. ~ ? `frame.ts:10-40` copiază deja tablourile mici (≤ 64 de numere, `docs/plan-instancing.md`); cele mari rămân vederi pe frame intenționat; efectul de reținere nu e măsurat.

**Verificare S4:** `EditingSpeedTests` (echivalență 100% + benchmark pe `gen-10`), RAM pe `cubes_1m_fixed.ifc` (țintă < 3–4 GB managed față de 9,7 GB), dimensiune frame diff pe drag/height.

---

### S5. Import IFC mai rapid & Persistență `.lapin` paralelă

Țintă: import IFC de 2–4× mai rapid cu vârf RAM mai mic; salvare/deschidere `.lapin` de 3–5× mai rapidă.

#### Import IFC (`Lapin.Ifc`)
1. **Fast-path zero-boxing pentru `IfcTriangulatedFaceSet`, `IfcPolygonalFaceSet` și `IfcCartesianPointList3D`** (`IfcModel.cs:648-688`; parserul `StepFile.cs:19, 460, 516`):
   - ✓ Fiecare coordonată și index e un `double`/`long` boxat într-o `List<object?>`, citit apoi prin LINQ (`Num()`, `IfcModel.cs:196`). Parsarea rapidă trebuie să dea exact aceleași `double`-uri ca parserul de azi.
   - ? `Index.Scan` (`StepFile.cs:274-319`) merge octet cu octet până la `;` urmărind ghilimelele; rulează deja în paralel pe bucăți (`StepFile.cs:216`). De măsurat înainte.
2. **Eliminarea dublei construiri la `RecognitionFidelity`** (`Gate` la `IfcImport.Recognition.cs:196-208`, `Enforce` la `:213-237`; `RecognitionFidelity.NativeGeometry`, `RecognitionFidelity.cs:111`):
   - ✓ Fiecare element nativ e construit în `Enforce` și din nou de sesiune. Atenție: revert-urile și `WriteContainment` rulează după verificări (231-232) și un revert schimbă îmbinările vecinilor; build-urile refolosite trebuie invalidate pentru ei.
   - ✓ Poarta din `MeshRecognition` e bucla secvențială de la `MeshRecognition.cs:230-250` (nu 152-161).
3. **Reducerea vârfului de RAM la import**:
   - ✓ `File.ReadAllBytes` la `IfcImport.cs:79` și `StepFile.cs:113`. `MemoryMappedFile` nu e un înlocuitor direct: `StepFile` e construit pe `byte[] _bytes` și `Array.IndexOf`; refactor mare, iar browserul primește oricum octeți.
   - ✓ `IfcModel._shapes` (`IfcModel.cs:442, 456`, `ConcurrentDictionary` de `Lazy<…>`) nu se golește niciodată; loturile trebuie să păstreze refolosirea corpurilor partajate. ✓ `_byType` ține lista `IFCLOCALPLACEMENT` (`StepFile.cs:59, 73`, umplută de `Warm()`, `IfcShared.cs:102`): reținere pură.
   - ? Apeluri `MeshBuilder.Welded()` (`IfcModel.cs:46`; apelat la `IfcImport.cs:1322/1421/1425`, `RecognitionFidelity.cs:146/218/271/327`, `BodyIntents.cs:226/329/353/368`): probabil același corp e sudat în Prepare și din nou în poartă. Un marcaj „sudat” e sigur (ieșire deterministă); de măsurat.

#### Persistență `.lapin` (`Lapin.Package`)
4. **Paralelizare și streaming în `LapinPackage`**:
   - ✓ `PackageBuild.Parts` e o listă de tablouri (`LapinPackage.cs:63`, umplută la 161-178). `ZipArchive` nu se poate scrie din mai multe fire: doar construirea tabelelor Arrow și hash-urile pot rula în paralel.
   - ✓ `CompressionLevel.Optimal` la `LapinPackage.cs:221, 297`; `Fastest` nu schimbă formatul. ✗ `BinaryArray` pentru `StoredBodies` schimbă schema formatului 3 (vezi §0); varianta sigură: intrările lor necomprimate.
   - ✓ La deschidere (`EngineDispatcher.cs:140-161`): `LegacyPackage.Is`, `LapinPackage.Read` (314), `PackageVersions.Of` (63/104/158), `PackageIssues.Of`, `ReferencesOf`, `PackageForeign.Of`: 6+ deschideri ale aceleiași arhive. ✓ `LapinPackage.Content` (345-360) citește, verifică și parsează părțile pe rând; `ArrowTables.cs:149, 227` face `JsonNode.Parse(GetString(...))`.

**Verificare S5:** `LAPIN_IFC_BENCH` pe `cubes_1m_fixed.ifc` și `02767_...ifc` (import, vârf RAM, save `.lapin`, open `.lapin`); teste dus-întors `.lapin` și compatibilitate backwards cu proiectele format 3 existente.

---

### S6. Virtualizare UI, Stare eficientă & Browser WASM

Țintă: interfață responsivă și în browser la 100k+ elemente, fără blocaje DOM sau OOM.

1. **Virtualizare liste/arbori/tabele** (nu există niciun virtualizator în `ui/package.json` sau `ui/src`):
   - ✓ `IfcTree.tsx` (filtrul recalculează tot arborele, liniile 89-101) și `ScheduleView.tsx` (un `CellInput` per rând × coloană, liniile 49-53, 232+). ✗ `ProjectBrowser.tsx`: vederi și planșe, sute de rânduri, câștig mic.
   - ✓ La filtrare/căutare în `IfcTree`, randarea rămâne virtualizată.
2. **Indecși incrementali în store și `looks` compact**:
   - ✓ `ui/src/engine/model.ts:25-32` (`ofClass`), 48-58 (`relatingOf`/`relatedOf` scanează toate relațiile cu `related.includes`); `session.ts` nu ține indecși.
   - ✓ `ui/src/viewport/temporary.ts:17-22` scrie câte un `{hidden:true}` per id ne-izolat, iar `apply()` (24-26) rulează la fiecare schimbare; `xray.ts:29-33` copiază toate aspectele.
3. **Browser WASM (`engine/src/Host/Lapin.Browser/`, `ui/src/engine/worker/`)**:
   - ? A doua copie `bytes.slice()` în `engine.worker.ts:107-110`: .NET dă un tablou JS nou (`Lapin.Browser/Program.cs:24`), deci probabil redundantă; de verificat că tabloul își deține tot bufferul (offset 0, lungimi egale).
   - ✓ Jurnalul OPFS (`engine.worker.ts:81-94`) rescrie tot fișierul la fiecare linie (O(E²)). `FileSystemSyncAccessHandle` merge (worker dedicat); atenție la lock-ul exclusiv între tab-uri (61-71).
   - ✓ Fișierele merg ca base64 (`ui/src/engine/files.ts:87-90, 287` și ~10 alți apelanți; decodat la `EngineDispatcher.cs:1190`); cere un `[JSExport]` nou care primește `byte[]` (`Call` primește un string).

**Verificare S6:** profilare React + memorie pe 100k elemente (deschidere `IfcTree`, căutare, Isolate, deschidere `ScheduleView` cu 5k rânduri) și `pnpm build:web lapin && pnpm check:web`.

---

### S7. Desene 2D / HLR & Scalare extremă (1M+ elemente / modele GB+)

Țintă: planuri/secțiuni rapide pe 100k–1M elemente, randare scalabilă și deschidere aproape instantanee pe proiecte native mari.

1. **Desene 2D / HLR (`Views.cs`, `Generator.cs`, `Projection.cs`)**:
   - ✓ **Culling spațial înainte de `q.Geometry(e.Id)`**: `Views.cs:614` cere geometria fiecărui element înainte de orice culling; un element eliberat e rehidratat unul câte unul (`Session.cs:659`). `Rehydrate` primește deja un lot și construiește pe toate nucleele (`Session.Builds.cs:255-274`), iar cutiile rămân pe build-uri: corecția e sigură. În `HiddenLines.Draw` (`Lapin.Geometry/Projection.cs:167`) `span`/`rise` se taie per solid (183-194), `maxDepth`/planul de tăiere doar per muchie (271-272).
   - ? **Proiecție unică per `LapinSharedBody`**: ocluzia dintre instanțe cere fețele fiecărei instanțe ca ocluzori, iar cusăturile de coardă (`Welded`, `ChordSeams`, linia 232) urmează regula unică `Chords`. Riscă să schimbe desenele; 62 s → câteva secunde nu e măsurat.
   - ✓ **Paralelizare `HiddenLines.Draw` + grilă adaptivă**: a doua interogare `grid.Near` la `Projection.cs:318`, plafonul 128 la `:502`. `Grid.Near` împarte un singur `_seen` (linia 496): un `Parallel.For` cere câte unul per fir, iar ordinea ieșirii trebuie să rămână deterministă.
2. ✓ **Instancing compactat & spatial chunking (`ui/src/viewport/instancing.ts`)**: ascundere prin matrice zero (`ZERO`, linia 30; 186-194), `frustumCulled = false` (57, 90), fără `addUpdateRange`. Compactarea schimbă maparea instanță → id pe care se bazează pick-ul.
3. ~ **Cache opțional de geometrie/LOD (`derived/`)**: există doar ca prototip în commit-ul fedc6bdf9 (`LAPIN_EXP=diskcache`, `docs/experiment-editing-speed.md:74-86`), nu pe main. `docs/format-lapin.md:78/139` și `PackageForeign.cs:26` rezervă deja `derived/`. Trebuie să rămână opțional, în afara listei SHA, reconstruit liber.

---

## 3b. S1 făcut (04.12.2026, decizia 1101, branch `perf/s1`)

Toate cele 13 puncte confirmate din S1 sunt făcute. Măsurat pe M1 Max (10 nuclee), Release, cu alte sesiuni pe mașină (load average 5–160 în timpul lucrului; numerele de mai jos sunt luate la load 5–13, mediane din 3 runde alternate bază/fix, bază = 0ae22becb):

| Punct | Măsurătoare | Înainte | După |
|---|---|---|---|
| S1.1 | ștergerea unui element cu un corp de 1,2M triunghiuri al cărui solid nu fusese cerut | 126 ms, +169 MB alocați | 0 ms, 0 MB |
| S1.2 | memorie managed rămasă după ce un consumator a cerut solidul acelui corp și l-a lăsat | +165 MB | +23 MB |
| S1.3 | `Load` (construiește) 64 de corpuri partajate × ~20k triunghiuri × 4 instanțe | 3,47 s | 1,25 s |
| S1.4 | o diferență manifold (dom de ~9.000 fețe minus 12 domuri) | 47,3 MB alocați, ~160 ms | 44,7 MB, ~155 ms (timpul e al manifold, în zgomot); rezultatele identice bit cu bit |
| S1.5 | import Bloc-P-4 (`IfcBenchmarkTests`) | 2,18 s | 2,14 s (în zgomot: fișierul are puține elemente pe care nu le ia niciun recunoscător); modelul identic entitate cu entitate |
| S1.9 | `ifcTree` pe un etaj de 100.000 de elemente (vitest) | 31,2 s | 0,28 s |

Nemăsurate aici: `cubes_1m_fixed.ifc` și `02767_…ifc` nu sunt pe acest Mac; S1.6–S1.8 (viewport) sunt verificate prin `tsc` și vitest, nu în aplicație cu DevTools (de făcut înainte de release: orbitare cu soare, selecție pe gen-10, X-ray, umbre după mutarea unui element și după schimbarea soarelui).

## 4. Matrice de benchmark-uri și ținte

| Scenariu / Model | Metrică cheie | Etape relevante | Țintă orientativă |
|---|---|---|---|
| `gen-10` (13.670 elem. native) | Edit local (mută fereastră / drag) | S1, S4 | < 20 ms motor + frame diff < 50 KB |
| `gen-10` (13.670 elem. native) | Draw calls & FPS orbit (Mediu) | S1, S3 | < 500 draw calls, 60 fps constant |
| `gen-10` (13.670 elem. native) | Deschidere `.lapin` | S5, S7 | < 1,5 s (fără cache) / < 0,6 s (cu cache) |
| `cubes_1m_fixed.ifc` (1M instanțe) | Picking (`pickAt`) | S1, S2 | 1,8 s → < 10 ms |
| `cubes_1m_fixed.ifc` (1M instanțe) | RAM managed după import | S1, S4, S5 | 9,7 GB → < 3,5 GB |
| `cubes_1m_fixed.ifc` (1M instanțe) | Plan 2D (HLR) | S7 | 62 s → < 5 s |
| `02767_...ifc` (1,2 GB, 20,9M ent.) | Timp import + save/open `.lapin` | S1, S5 | import < 10 s, save/open 3–5× mai rapid |
| `IfcTree` + selecție (100k elem.) | Timp click / deschidere arbore | S1, S6 | < 16 ms (fără freeze) |

## 5. Ordinea recomandată de execuție

1. **S1** imediat (curăță bug-urile reale de memorie și O(N²) și stabilește un baseline curat).
2. **S2** (cel mai mare câștig perceptibil în interacțiunea zilnică: picking și snap instant).
3. **S4** + **S5** (editare incrementală, RAM pe instanțe, import IFC și `.lapin` rapid).
4. **S3** (batching + instancing nativ — necesită grijă la picking/highlight/visibility, mai ușor de construit după ce S1–S2 sunt stabile).
5. **S6** și **S7** (virtualizare completă, browser WASM, HLR și scalare la 1M+).
