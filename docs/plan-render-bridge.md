# Plan: legătura cu Twinmotion și D5 Render (propus, decizia 1009)

Stare: **propus, nimic făcut** (03.12.2026); răspunsurile lui Ionuț în §8. Cerut de Ionuț: „un bridge între Lapin și D5 și Twinmotion”, în varianta cea mai ușoară pentru utilizator. Varianta aleasă (a): Twinmotion prin GLB, din nucleu; D5 prin FBX, cu un scriitor propriu pus într-o extensie separată din store.

## 1. Ținta

Utilizatorul apasă **File → Send to renderer…**, alege Twinmotion sau D5 și un dosar, apoi lasă „Keep up to date” bifat. Lapin scrie fișierul o dată și apoi îl rescrie singur la fiecare salvare a proiectului, mereu la aceeași cale și cu același nume. În programul de randare utilizatorul apasă o dată reîncărcarea (Twinmotion: **Reimport**; D5: **Reload**), iar materialele, luminile și plantele puse acolo rămân pe obiecte.

Nu cere niciun plugin instalat în Twinmotion sau D5 și nicio dependență nouă în Lapin.

### Cum merge fără pluginurile oficiale

- **Ce fac programele singure.** Twinmotion reîncarcă un `.glb`/`.gltf` sau `.fbx` din aceeași cale și păstrează modificările făcute în el (materialele schimbate), cu excepția obiectelor al căror părinte s-a schimbat în fișier; când un material din fișier are același nume ca unul din scenă, dialogul de conflict oferă „Use scene material” (cu „Apply to all”). D5, cu **Reload** pe aceeași cale și același nume, actualizează modelul și păstrează materialele reglate în D5 (documentația lor, „how to re-import / replace models and keep the materials”).
- **Ce nu se poate fără ele.** Sincronizarea automată, fără niciun clic în programul de randare: Twinmotion o are doar prin Datasmith Direct Link („Auto Sync”), iar D5 doar prin pluginurile LiveSync. Niciunul nu are un API public de scripting prin care Lapin să-i ceară reîncărcarea. Un clic simulat în interfața lor (automatizare de UI) nu intră: s-ar strica la fiecare versiune a lor.
- **Deci:** un clic în programul de randare după salvare. Restul, adică un fișier pe care programul de randare îl reîncarcă fără să piardă nimic, e treaba lui Lapin (§4).

Sursele: dev.epicgames.com/documentation/twinmotion („reimporting content into twinmotion”, „resolving material conflicts”, „datasmith direct link workflow”); docs.d5render.com („how to re-import replace models and keep the materials modified in d5”, „how to sync update modified moved models to d5”); rapoartele utilizatorilor pe forumurile lor (materiale pierdute când se schimbă ierarhia, numele sau calea), pe care regulile din §4 le evită.

## 2. Ce acceptă programele (verificat pe 03.12.2026)

| | Twinmotion | D5 Render |
|---|---|---|
| Formate citite | glTF/GLB (cu luminile), `.udatasmith`, FBX, SKP și altele; din 2026.2 nu mai citește direct .3ds, .c4d, **.dae**, .dxf, .stl | .skp, **.fbx**, .3dm, .abc, .d5a; **nu** glTF, iar USD e doar „pe roadmap” |
| Legătura live a altora | Datasmith Direct Link (SDK-ul Epic, licența Unreal) | LiveSync, pluginuri făcute de D5 (Revit, Archicad, SketchUp, Rhino, Blender, 3ds Max, C4D, Vectorworks); fără SDK public |
| Calea Lapin | GLB, deja scris de `Lapin.Mesh` | FBX binar, de scris |

Surse: documentația Twinmotion (dev.epicgames.com/documentation/twinmotion: „overview of geometry”, „import process”, „Datasmith file import”); documentația D5 (docs.d5render.com: „how to import model files”, „model connection”); forumul D5 (topicurile „USD import”, „Import objects in .glTF format”).

## 3. Ce există deja

- `Lapin.Mesh` (`docs/plan-mesh-export.md`): `MeshScene` (ierarhia, un nod pe element cu părțile unite pe material, materialele, coordonatele reale pe rădăcină), `GltfWriter` (GLB cu `extras`: GlobalId, clasa, tipul, etajul; texturile materialelor), `UsdWriter`, `ColladaWriter`, `ObjWriter` (cu texturi); `project.exportMesh` cu „cum o arată vederea” (`hidden`, `planes`, `caps`).
- Luminile (S2 din `docs/plan-render.md`: `Lights.cs`, lumeni, kelvin, con, profil IES) și vederile 3D salvate cu camera lor. **GLB-ul nu le duce încă**: S6 din plan-render le cere (`KHR_lights_punctual`, camerele), dar nu e făcut.
- Diferențele sesiunii: fiecare comandă spune ce elemente s-au schimbat, deci știm când e de rescris fișierul.
- Extensiile de fel `module` (C#, semnate, ca `../lapin-revit`), cu `ProjectReference` la `Lapin.Platform`.

## 4. Regulile

- **Materialele puse în randare nu se pierd** (răspunsul la Î3). Twinmotion și D5 țin materialele utilizatorului după numele obiectului, după numele materialului și după ierarhie, deci Lapin le ține pe toate trei neschimbate de la o scriere la alta:
  - *Numele nodului* e cheia lui: GlobalId-ul elementului (plus numele lui, pentru ochi). GlobalId-urile sunt deja stabile (regula proiectului).
  - *Numele materialului* e înghețat la prima scriere: legătura (`LapinRenderLink`) ține tabelul material Lapin → numele scris. Dacă utilizatorul redenumește materialul în Lapin, fișierul păstrează numele vechi, ca randarea să nu-l piardă; „Rename in renderer too” din starea legăturii îl schimbă doar la cerere, cu avertismentul că programul de randare îl va vedea ca material nou. Un material nou primește numele lui; unul șters dispare din fișier.
  - *Ierarhia* e stabilă: rădăcina, apoi un grup pe etaj, apoi elementele. Un element mutat pe alt etaj își schimbă părintele, iar Twinmotion pierde atunci modificările făcute pe acel obiect: starea legăturii spune la scriere câte elemente și-au schimbat părintele, pe nume. Opțiunea „Flat (no storeys)” scrie toate elementele direct sub rădăcină, pentru cine mută des între etaje.
  - *Calea și numele fișierului* nu se schimbă niciodată pentru o legătură; o cale nouă e o legătură nouă.
  - *Materialele pleacă bogate din Lapin*: culoarea, texturile (baza, normala, rugozitatea), rugozitatea, metalicitatea, transparența și sticla (`KHR_materials_transmission`, `ior`), ca și un material resetat de programul de randare să arate bine.
  - *Testul* (`RenderLinkTests`): două scrieri ale aceluiași proiect, cu un perete mutat, un material redenumit și unul adăugat între ele, au aceleași nume de noduri și de materiale pentru tot ce n-a dispărut, aceeași ierarhie, iar raportul numește elementele care și-au schimbat părintele. Verificarea în Twinmotion și D5 se face de mână: un material schimbat acolo trebuie să rămână după Reimport sau Reload.
- **Același conținut ca exportul 3D.** Fișierul arată ce arată vederea 3D aleasă sau tot modelul pe fază, după aceeași rezolvare (`VisibilityGraphics`). Nu există o a doua regulă.
- **Fără dependență.** GLB după specificația Khronos. FBX după descrierea publică a formatului binar (vezi §6): nu SDK-ul Autodesk și nu cod din Blender (GPL) sau din alte cititoare. Tocmai pentru că FBX nu are o specificație publică, scriitorul stă într-o extensie, nu în nucleu: regula „formatele de schimb se scriu după specificațiile lor publice” rămâne adevărată pentru Lapin.
- **Fișierul se scrie atomic** (într-un fișier temporar alături, apoi redenumit), ca programul de randare să nu citească niciodată o jumătate de fișier.

## 5. Partea din nucleu: „Send to renderer” și fișierul viu (Twinmotion)

### R1. Luminile și camerele în GLB

Partea din S6 (plan-render) care nu ține de Blender:
- `KHR_lights_punctual`: lumina punct și spot (conul din `beam`/`field`), intensitatea în candela cum cere extensia, culoarea după kelvin (aceeași formulă ca vederea); luminile de suprafață ca spot sau punct echivalent, cu o notă în rezultat.
- Camerele vederilor 3D salvate (perspectivă, câmpul vizual), fiecare cu numele vederii.
- Soarele ca lumină direcțională, opțional, după data, ora și locul vederii.
- Teste în `MeshExportTests`: extensia declarată, unitățile, conul, camera cu ținta corectă după rotația Y-sus.

Twinmotion citește luminile din GLB (documentația lui); camerele sunt de verificat (Î2).

**Făcut (03.12.2026).** `MeshScene` duce luminile elementelor exportate (`MeshLights.Of`, după `Lights.Sources`: doar cele aprinse, ale elementelor pe care exportul le duce, deci filtrate ca geometria) și camerele vederilor 3D salvate; `GltfWriter` le scrie ca `KHR_lights_punctual` (declarată doar când există lumini) și `cameras`. Unitățile, ca în vederea 3D (`lights3d.ts`): punctul Φ/4π cd; spotul Φ/(2π(1−cos(câmp/2))) cd, conul exterior jumătate din câmp (2°–170°), cel interior jumătate din fascicul; lumina de suprafață ca spot pe o emisferă (exterior π/2, interior 0) cu Φ/2π cd, cu nota „N area light(s) written as spots”; un profil IES ca spot cu conul profilului (Φ/4π × vârful lui) sau punct, cu notă; culoarea după kelvin (`Kelvin.Rgb`, liniar). Nodul unei lumini stă sub nodul elementului ei și se numește „Light <GlobalId>”; camerele și soarele stau sub rădăcină, lângă clădire, deci originea (bază, intern, survey) le mută ca pe geometrie. Camera: ochiul ca în `camera.ts` (ținta minus privirea ori distanța), −Z spre țintă, +Y în sus fără rotire, `yfov` din vedere (45° implicit), `aspectRatio` dacă vederea îl știe, `znear` 0,05, fără `zfar`; vederea ortogonală ca `orthographic` (`ymag` = distanța × tan(fov/2), `xmag` după aspect). Soarele (opțiunea `sun`, cu `sunDate` și `sunHour`, implicit azi la 14:00 ca panoul Sun) e o lumină direcțională „Sun” de 100 000 lx, culoarea după înălțime ca în `render3d.ts`. `project.exportMesh` primește `lights` și `cameras` (implicit da) și `sun` (implicit nu), doar pentru GLB și glTF. Teste: `MeshLightsCamerasTests` (8). Dialogul (bifele) vine cu R3; verificarea în Twinmotion rămâne de făcut de mână.

### R2. Fișierul viu

- Comanda `render.link {target: "twinmotion"|"d5"|"other", path, viewId?, phase?, origin?, live}`: salvează legătura în proiect (`LapinRenderLink`, una sau mai multe, ca să supraviețuiască închiderii) și scrie fișierul prima dată. `render.unlink`, `render.links`.
- Rescrierea (răspunsul la Î4): **la salvarea proiectului**, și la cerere din starea legăturii („Rescrie acum”), niciodată la fiecare comandă. Se scrie în fundal, după salvare, deci salvarea nu așteaptă exportul; o scriere în curs e anulată de una mai nouă. Fișierul se rescrie doar dacă s-a schimbat ceva din ce duce (o cheie a scenei, ca la randarea S4). Timpul se măsoară pe `modele/Bloc-P-4.ifc`.
- Originea implicită: punctul de bază, ca modelul să nu fugă când se mută punctul de survey.
- În browser: nu există fișier viu (fără sistem de fișiere), doar descărcarea simplă.

### R3. Interfața

- **File → Send to renderer…**: alegerea programului (Twinmotion, D5, Altul), dosarul, vederea sau tot modelul, „Keep up to date”. D5 apare activ doar dacă extensia FBX e instalată; altfel are un link „Install from store” spre extensie.
- Dacă programul e găsit instalat, „Open in Twinmotion / D5” îl pornește (ca „Open in …” de azi); altfel Lapin spune unde e fișierul și cum se importă.
- Starea, în bara de jos: „Twinmotion · proiect.glb · actualizat 12:03”, cu meniu (Rescrie acum, Oprește, Deschide dosarul).
- Șirurile noi în toate limbile din `ui/src/i18n`.
- Ghidul: pagina „Send to Twinmotion or D5” în `docs/user` și `docs/user/ro`, cu scena ei în `scripts/user-docs/scenes.mjs` (dialogul și starea; programele de randare nu apar în poze).

### R4. Hook-ul pentru formate din extensii

În nucleu doar punctul de extensie: `MeshExportHooks.Register(format, writer)` în motor (un scriitor primește `MeshScene` și întoarce octeții sau fișierele) și formatul declarat de extensie în lista de formate din dialogurile Export 3D și Send to renderer. `project.exportMesh` și `render.link` cer formatul înregistrat; unul lipsă dă eroarea „install the extension …”.

**Făcut (03.12.2026).** Formatul e un serviciu al catalogului de module (`MeshExportHooks.Register(registry, new MeshFormat(id, nume, extensii, scriitor, binary, honours))`, în `Lapin.Mesh`, contractul 1.2), nu un registru static: trăiește cât produsul încărcat (modulele nu se descarcă, deci nu e nevoie de dezînregistrare), fiecare test are catalogul lui și o extensie care cade nu lasă nimic. Extensia trimite la `Lapin.Platform` și `Lapin.Mesh`. Un id al Lapin (glb, gltf, usdz, usda, dae, obj, frag, bos; și ifc, step, zip) e refuzat; al doilea format cu același id, din orice modul, e refuzat de `IModuleRegistry.Service` prin `IKeyedService` („The 3D format „fbx” is registered already, by „…””). `project.exportMesh` cu id-ul lui îi dă scriitorului scena făcută pentru el: luminile, camerele, soarele, muchiile și norii de puncte doar dacă le duce (`MeshOptions`), cu notă pentru cele cerute și lăsate; un scriitor cu mai multe fișiere le dă la zip (prima extensie „zip”); fișierul ia prima extensie. Un format necunoscut: „„fbx” is not a 3D format here: install the extension that adds it.” Interogarea `mesh.formats` (metodă a protocolului, ca `session.catalogue`, deci nu în `catalogue.json`, care ține comenzile și interogările modulelor) dă formatele Lapin în ordine, apoi pe cele înregistrate (`id`, `name`, `extensions`, `binary`, `options`, `builtIn`, `from`); orice oaspete al unei sesiuni partajate o poate citi, ca `session.info` (nimic al gazdei în ea), și poate exporta în formatul unei extensii, cum îi citește interogările (un export e doar octeți). Dialogul Export 3D ia lista de la motor (`meshFormats.ts`): formatele Lapin cu etichetele de azi, în aceeași ordine, cel înregistrat sub numele lui; muchiile și norii de puncte sunt gri unde formatul nu le duce; un motor mai vechi dă lista de azi. Teste: `MeshExportHooksTests` (6), `meshFormats.test.ts` (3). Send to renderer (R3) și `render.link` (R2) vor citi aceeași listă.

## 6. Extensia FBX (D5)

Depozit separat, `../lapin-fbx`, extensie gratuită în store, `kind: "module"`, MIT, cu `engine.assembly` `Lapin.Fbx.dll` și `ProjectReference` la `Lapin.Platform` și `Lapin.Mesh`, ca `lapin-revit`.

### F0. Proba (înainte de cod)

- Pe un calculator cu D5 (D5 e pentru Windows: Î1), un FBX făcut din aceeași casă de probă în Blender și importat în D5: se notează ce citește D5 (unitățile, Z sau Y în sus, materialele după nume, texturile încorporate sau alături, mai multe materiale pe un obiect, nodurile goale) și cum se reîncarcă un model păstrând materialele (Î3).
- Se fixează versiunea FBX scrisă: 7.4 (7400), citită de toate cititoarele curente.

### F1. Scriitorul FBX binar

După descrierea publică a formatului binar (articolul lui Campbell Barton, code.blender.org, 2013, și documentele care îl repetă): antetul `Kaydara FBX Binary  \0` + `0x1A 0x00` + versiunea; înregistrările de nod (offsetul de sfârșit, numărul și lungimea proprietăților, numele, proprietățile, nodurile copil, înregistrarea nulă de 13 octeți); proprietățile scalare (`Y C I F D L`), tablourile (`f d l i b`, comprimate cu zlib prin `ZLibStream` al .NET peste un prag) și `S`/`R`; subsolul fix.

Scena: `FBXHeaderExtension`, `GlobalSettings` (axa în sus, `UnitScaleFactor` = 100, adică metri, scris explicit), `Definitions`, `Objects` (un `Model` pe element, sub grupurile etajelor; `Geometry` cu `Vertices`, `PolygonVertexIndex` cu ultimul index al fiecărui triunghi negat, `LayerElementNormal`, `LayerElementUV`, `LayerElementMaterial` pe poligon; `Material` Phong sau Lambert cu culoarea și transparența; `Texture` + `Video` cu imaginea încorporată), `Connections` (`OO`, `OP` pentru textura difuză). Proprietățile Lapin (GlobalId, clasa, etajul) ca proprietăți utilizator pe `Model`.

Teste (în extensie, ca la `lapin-revit`): antetul și subsolul la octet; un cititor de test propriu care parcurge nodurile înapoi și găsește aceleași vârfuri, triunghiuri și materiale ca `MeshScene`; tablourile comprimate și necomprimate citite la fel; numele stabile între două scrieri ale aceluiași proiect. Verificare de dezvoltare, nu în produs: importul în Blender și în Autodesk FBX Review, dacă e la îndemână, și în D5.

### F2. Înregistrarea și D5

- `MeshExportHooks.Register("fbx", …)`: FBX apare în Export 3D… și în Send to renderer → D5.
- Pachetul în store după regulile catalogului (`../lapin-extensions`, pull request, `tools/publish.mjs --upload` semnat).

### F3. Ce rămâne pe mai târziu

- Luminile și camerele în FBX (`NodeAttribute` Light și Camera), dacă proba F0 arată că D5 le citește.
- Legătura live adevărată, fără reîncărcare: Twinmotion prin Datasmith Direct Link (doar ca extensie separată și doar după citirea licenței SDK-ului Epic); D5 prin LiveSync, doar dacă D5 dă un SDK sau un parteneriat (Î5).
- Dacă D5 adaugă importul USD sau glTF, Send to renderer → D5 folosește formatul deschis și extensia FBX rămâne opțională.

## 7. Etapele, în ordine

1. **R1** luminile și camerele în GLB (folosesc și S6/Blender). **Făcut 03.12.2026.**
2. **R4** hook-ul de format. **Făcut 03.12.2026.**
3. **R2 + R3** fișierul viu și dialogul, întâi pentru Twinmotion (GLB) și „Altul”.
4. **F0** proba în D5.
5. **F1 + F2** extensia FBX.
6. Ghidul și, la sfârșit, un tutorial video (Lapin → Twinmotion, Lapin → D5).

## 8. Întrebările și răspunsurile lui Ionuț (03.12.2026)

- **Î1.** D5 rulează doar pe Windows: proba F0 și verificarea finală se fac pe calculatorul de test Windows? **Da.**
- **Î2.** Camerele vederilor salvate trimise în Twinmotion? **Da** (R1; și în FBX, F3, dacă D5 le citește).
- **Î3.** Materialele la reîncărcare? **Să nu se piardă**: regulile din §4 (nume de noduri și de materiale înghețate, ierarhie stabilă, aceeași cale, materiale bogate), cu testul lor.
- **Î4.** Rescrierea pe modelele mari? **Doar la salvare** (și „Rescrie acum” la cerere), §5 R2.
- **Î5.** Cum merge fără pluginurile oficiale? Răspunsul e în §1: cu un clic de reîncărcare în programul de randare; sincronizarea fără clic cere Direct Link sau LiveSync. **Nu le scriem lui Epic și D5**: rămânem pe R1–R4 și F0–F2; legătura fără clic (F3) nu se urmărește.
