# Plan: legătura cu Twinmotion și D5 Render (propus, decizia 1009)

Stare: **în lucru** (04.12.2026): R1, R4, R2 (motorul), R3 (interfața) și R5 (versiunea realistă) făcute, extensia FBX rămâne; răspunsurile lui Ionuț în §8. Cerut de Ionuț: „un bridge între Lapin și D5 și Twinmotion”, în varianta cea mai ușoară pentru utilizator. Varianta aleasă (a): Twinmotion prin GLB, din nucleu; D5 prin FBX, cu un scriitor propriu pus într-o extensie separată din store.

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

**Făcut în motor (03.12.2026).** Legătura e o resursă a proiectului, clasa `LapinRenderLink` (`RenderLinks.cs`, în nucleu; `Kind: "resource"`, fără geometrie, deci nu intră în exportul IFC; nu intră nici în șabloane). Ce ține: `target` (`twinmotion`, `d5`, `other`), `format` (`glb` implicit; pentru D5 `fbx`, al extensiei), `path` (absolută, fixă cât trăiește legătura), `viewId`, `phase`, `origin` (`base` implicit), `lights`, `cameras` (implicit da), `sun`, `sunDate`, `sunHour`, `flat`, `live` (implicit da) și `materialNames`, numele luate în fișier la cerere („Rename in renderer too”). Ce rămâne de la fiecare scriere (numele de materiale scrise prima dată, numele și părintele fiecărui nod, hash-ul fișierului, starea) nu e în model și nici în undo: e starea acestei copii (`ICopyState`, cheia `renderLink:<id>`, în `history/remotes.json` din fișierul proiectului), ținută în memorie de scriitor și pusă acolo înaintea fiecărei salvări. Scrierea e `RenderLinkWriter` (`Lapin.Mesh`), făcut de dispecerul desktop; în browser nu există.

- *Numele.* Nodul unui element se numește „Nume [GlobalId]” la prima scriere și își păstrează numele (redenumit în Lapin, rămâne cel vechi în fișier, ca drumul lui în programul de randare să nu se schimbe); la fel grupurile etajelor, rădăcina și clădirea. Un material păstrează numele de la prima scriere (cheia: id-ul materialului Lapin, sau „colour:#rrggbb” pentru o parte fără material, `MeshMaterial.Key`); unul nou intră cu numele lui, făcut unic între ale fișierului („Stone (2)”); unul șters nu mai apare. Numele se pun pe scenă (`MeshExport.Write(session, options, shape)`), deci GLB și orice format înregistrat le primesc la fel.
- *Ierarhia.* Rădăcina (proiectul), clădirea, un grup pe etaj, elementele (părțile unui ansamblu sub el); `flat`: elementele direct sub clădire (`MeshScene.Flat`, citit de GLB/glTF și de scriitorii înregistrați). Starea numește elementele al căror părinte s-a schimbat față de scrierea de dinainte (`reparented`); în modul flat, o mutare între etaje nu schimbă părintele.
- *Cheia scenei.* Nu există una pentru randarea S4, deci: întâi revizia modelului plus opțiunile legăturii (doar în sesiunea curentă; dacă nu s-a schimbat nimic și fișierul de pe disc are lungimea și ora scrierii, nici scena nu se construiește), apoi SHA-256 al octeților: aceiași octeți și același fișier pe disc, fișierul nu se atinge (starea `unchanged`).
- *Scrierea* e atomică (`AtomicFile`: alături, cu nume temporar, apoi mutat peste); dosarul lipsă se face. O eroare (fișier blocat pe Windows, fără drept de scriere) e starea `failed` cu mesajul, niciodată o eroare a salvării sau a comenzii.
- *Când.* După `project.save` reușit (și după salvarea automată a sesiunii partajate, care trece prin el), pentru fiecare legătură `live`: scena se construiește între apelurile gazdei (`EngineHub`, după răspunsul salvării; sesiunea are un singur fir), fișierul se scrie pe alt fir; o scriere nouă a aceleiași legături o oprește pe una mai veche care așteaptă sau rulează. Niciodată la o comandă. Și la cerere: `render.write`.
- *Oaspeții* unei sesiuni partajate nu ajung la nimic din `render.*` (comenzi și interogare, în `HostOnlyCommands`/`HostOnlyQueries`): fiecare legătură numește un fișier de pe discul gazdei și scrie acolo.

Protocolul pentru R3 (comenzile prin `doc.execute`, interogarea prin `doc.query`; toate în `catalogue.json`):

- `render.link {target, path, format?, name?, viewId?, phase?, origin?, lights?, cameras?, sun?, sunDate?, sunHour?, flat?, live?}` (un pas de undo) → `{link, write}`: legătura (forma de mai jos) și starea primei scrieri. O cale fără extensie o primește pe a formatului; cu alta, refuz („This renderer's file is .glb, not .ifc.”); o cale relativă, un fișier pe care proiectul îl citește (o legătură, sursa unui import) sau pe care îl scrie deja altă legătură, refuz. D5 fără extensia FBX: „D5 Render reads FBX, which Lapin writes through the free FBX extension (lapin-fbx): install it from the store (Extensions → Store), then send to D5 again.” În browser: „Send to renderer needs the desktop app …”.
- `render.update {id, name?, viewId?, phase?, origin?, lights?, cameras?, sun?, sunDate?, sunHour?, flat?, live?}` (un pas; `viewId`/`phase` goale: tot modelul, fără fază) → legătura. Nu primește `path`, `target`, `format` (altă legătură). Nu scrie: la următoarea salvare, sau `render.write`.
- `render.unlink {id}` (un pas) → `{id, path}`; fișierul rămâne pe disc.
- `render.renameMaterials {id, materialIds?}` (un pas, doar dacă redenumește ceva) → `{renamed: [{id, from, to}], warning}`; `warning` („Twinmotion will see this material as a new one at the next reload: what was set on it there is not carried over.”) e de arătat înainte sau după, cu undo.
- `render.write {id}` (nu schimbă modelul) → starea: scrie acum, chiar dacă nimic nu s-a schimbat.
- `render.links` → `{available, links: [legătura]}`; `available` e fals în browser (lista vine atunci din starea păstrată în fișier).
- Legătura: `{id, name, target, format, path, file, viewId, phase, origin, lights, cameras, sun, sunDate, sunHour, flat, live, renamedMaterials, state}`.
- Starea, și evenimentul `render.linkState` (trimis ferestrelor proprii, nu oaspeților, la fiecare schimbare: `writing` când pleacă o scriere, apoi `written`, `unchanged` sau `failed`): `{id, state: none|writing|written|unchanged|failed, at, writtenAt, message, notes, reparented, path, exists, bytes}` (`at`: când a ajuns în starea asta; `writtenAt`: ultima scriere reală a fișierului; `notes`: ale exportului; `reparented`: numele nodurilor; `exists`, `bytes`: fișierul acum).

Teste: `RenderLinkTests` (11). Rămân: măsurarea pe `modele/Bloc-P-4.ifc` și verificarea de mână în Twinmotion.

### R3. Interfața

- **File → Send to renderer…**: alegerea programului (Twinmotion, D5, Altul), dosarul, vederea sau tot modelul, „Keep up to date”. D5 apare activ doar dacă extensia FBX e instalată; altfel are un link „Install from store” spre extensie.
- Dacă programul e găsit instalat, „Open in Twinmotion / D5” îl pornește (ca „Open in …” de azi); altfel Lapin spune unde e fișierul și cum se importă.
- Starea, în bara de jos: „Twinmotion · proiect.glb · actualizat 12:03”, cu meniu (Rescrie acum, Oprește, Deschide dosarul).
- Șirurile noi în toate limbile din `ui/src/i18n`.
- Ghidul: pagina „Send to Twinmotion or D5” în `docs/user` și `docs/user/ro`, cu scena ei în `scripts/user-docs/scenes.mjs` (dialogul și starea; programele de randare nu apar în poze).

**Făcut (03.12.2026).** **File → Export → Send to renderer…** (`SendToRendererDialog.tsx`, ascuns în browser, unde `render.links` dă `available: false`): programul (Twinmotion, D5 Render, Other (GLB)); D5 e activ doar dacă `mesh.formats` are `fbx`, altfel e gri cu „Needs the FBX extension” și butonul **Install from store**, care deschide File → Extensions… pe Browse, căutat „FBX” și cu intrarea `lapin-fbx` aleasă (`requestExtensionsEntry`, nou în `absent.ts`; până apare extensia în catalog, căutarea nu găsește nimic). Fișierul: implicit `<proiect>.render.glb`/`.fbx` lângă proiect, scris de mână sau ales cu **Choose…** (dialogul de salvare al desktopului). Vederea (tot modelul sau o vedere 3D salvată), faza (cu modulul de faze), originea, bifele **model lights**, **view cameras**, **the sun** (gri unde formatul nu le duce; soarele cu ziua și ora din `useSun`, panoul View → Sun and shadows), **Flat (no storeys)** cu rândul lui de explicație și **Keep up to date (rewrite on save)** bifat implicit; rândul „After saving in Lapin, press Reimport in Twinmotion or Reload in D5…”. OK: `render.link`; un program care are deja o legătură e editat (`render.update`, apoi `render.write`), calea arătată doar de citit, cu **New link…** pentru alta; notele scrierii (lumini de suprafață ca spoturi) rămân în dialog, o scriere eșuată arată mesajul. În bara de jos (`RenderLinksStatus.tsx`, lângă documentele de referință): un cip pe legătură, „Twinmotion · casa.render.glb · 12:03” (ora ultimei scrieri reale), care se învârte la `writing`, e roșu la `failed` cu mesajul ca descriere și are un semn de avertisment când `reparented` nu e gol (elementele în descriere). Meniul cipului: Write now, Edit…, Rename materials in renderer… (întâi o confirmare cu avertismentul, apoi `render.renameMaterials` și lista „din → în” într-o notificare; motorul nu are o probă fără schimbare, deci numele înghețate care diferă nu pot fi arătate înainte), Show in folder și Open in Twinmotion / D5 Render prin comanda Tauri `open_path` (dosarul; fișierul cu programul pe care sistemul îl dă acelui fel de fișier: fără detectarea programului instalat; `fbx` adăugat la documentele pe care `open_path` le deschide), Stop (`render.unlink`, fișierul rămâne). Legăturile se cer (`render.links`) la conectare și ori de câte ori se schimbă un nod `LapinRenderLink` (deschiderea proiectului, o comandă de legătură și undo/redo-ul ei); stările vin din `render.linkState` (`reduceLinkState`: o scriere care pleacă păstrează ora și notele celei de dinainte). Șirurile noi (45) în toate cele 16 limbi. Teste: `renderLinks.test.ts` (9). Ghidul: `send-to-renderer.md` în engleză, română și celelalte opt limbi ale ghidului, legat din Import și export; scena `send-to-renderer` (dialogul cu Twinmotion ales, cipul cu meniul lui). Rămân: verificarea de mână în Twinmotion și, cu extensia FBX, în D5.

### R4. Hook-ul pentru formate din extensii

În nucleu doar punctul de extensie: `MeshExportHooks.Register(format, writer)` în motor (un scriitor primește `MeshScene` și întoarce octeții sau fișierele) și formatul declarat de extensie în lista de formate din dialogurile Export 3D și Send to renderer. `project.exportMesh` și `render.link` cer formatul înregistrat; unul lipsă dă eroarea „install the extension …”.

**Făcut (03.12.2026).** Formatul e un serviciu al catalogului de module (`MeshExportHooks.Register(registry, new MeshFormat(id, nume, extensii, scriitor, binary, honours))`, în `Lapin.Mesh`, contractul 1.2), nu un registru static: trăiește cât produsul încărcat (modulele nu se descarcă, deci nu e nevoie de dezînregistrare), fiecare test are catalogul lui și o extensie care cade nu lasă nimic. Extensia trimite la `Lapin.Platform` și `Lapin.Mesh`. Un id al Lapin (glb, gltf, usdz, usda, dae, obj, frag, bos; și ifc, step, zip) e refuzat; al doilea format cu același id, din orice modul, e refuzat de `IModuleRegistry.Service` prin `IKeyedService` („The 3D format „fbx” is registered already, by „…””). `project.exportMesh` cu id-ul lui îi dă scriitorului scena făcută pentru el: luminile, camerele, soarele, muchiile și norii de puncte doar dacă le duce (`MeshOptions`), cu notă pentru cele cerute și lăsate; un scriitor cu mai multe fișiere le dă la zip (prima extensie „zip”); fișierul ia prima extensie. Un format necunoscut: „„fbx” is not a 3D format here: install the extension that adds it.” Interogarea `mesh.formats` (metodă a protocolului, ca `session.catalogue`, deci nu în `catalogue.json`, care ține comenzile și interogările modulelor) dă formatele Lapin în ordine, apoi pe cele înregistrate (`id`, `name`, `extensions`, `binary`, `options`, `builtIn`, `from`); orice oaspete al unei sesiuni partajate o poate citi, ca `session.info` (nimic al gazdei în ea), și poate exporta în formatul unei extensii, cum îi citește interogările (un export e doar octeți). Dialogul Export 3D ia lista de la motor (`meshFormats.ts`): formatele Lapin cu etichetele de azi, în aceeași ordine, cel înregistrat sub numele lui; muchiile și norii de puncte sunt gri unde formatul nu le duce; un motor mai vechi dă lista de azi. Teste: `MeshExportHooksTests` (6), `meshFormats.test.ts` (3). Send to renderer (R3) și `render.link` (R2) vor citi aceeași listă.

### R5. Versiunea realistă în fișier (decizia 1090)

Cerut de Ionuț (04.12.2026): fișierul trimis la randare să aibă versiunea realistă a modelului, cea pe care o arată vederea 3D în calitatea Realistic (plantele detaliate, și ale extensiilor, materialele cu texturile lor), nu corpurile simple de azi.

**Ce arată vederea realistă și GLB-ul nu avea** (analiza din 04.12.2026):

| Ce | Unde se face | În GLB până acum |
|---|---|---|
| Plantele detaliate: trunchiul, ramurile, cardurile de frunze, iarba (`vegetation.ts`), crescute din sămânța fiecărei plante; și felurile adăugate de extensii (SDK 1.2 `addPlantKind`/`addPlantSource`: roșiile, porumbul, florile grădinii) | interfața: geometria în `vegetation.ts` (pur, fără three.js), atlasul de frunze și scoarța desenate pe canvas (`vegetationTextures.ts`), așezarea în `vegetation3d.ts` | corpul colorat al plantației (`Plantings.Body`) sau macheta (decizia 818) |
| Texturile desenate ale materialelor (cărămidă, beton, lemn, tencuială, piatră, metal, izolație, pământ, plăci), nuanțate cu culoarea materialului, așezate în metri (`textures.ts`) | interfața (canvas) | doar culoarea; imaginea proprie a materialului da |
| Rugozitatea, metalul, sticla (transmisie, ior), emisia, hărțile de relief (normală, rugozitate, ocluzie) | motorul (`MaterialLook`) | da, de dinainte |
| Luminile, camerele vederilor, soarele | motorul | da (R1) |
| Ortofoto pe teren, figurile de entourage cu poza lor | interfața, din imaginile modelului | nu: rămân pe mai târziu (le poate face motorul singur, fără interfață) |
| Cerul, norii, pajiștea de sub model unde nu e teren, ocluzia ecranului, strălucirea, sondele de reflexie, ceața | efecte ale vederii | nu, și nici nu trebuie: programul de randare are cerul, solul și efectele lui |

**Decizia: un singur generator, cel din interfață; motorul scrie.** Plantele și texturile desenate se fac numai în interfață, iar fișierul viu îl scrie motorul la salvare, fără interfață pe drum (și la salvarea automată a sesiunii partajate). Variantele cântărite:
- *Generatorul portat în C#*, ca motorul să crească singur plantele: două generatoare care se despart cu timpul, și imposibil pentru plantele extensiilor, al căror cod e JavaScript. Refuzat.
- *Motorul cere plantele interfeței la scriere*: scrierea e după salvare, pe firul gazdei, și uneori fără fereastră (salvarea automată). Refuzat.
- **Ales: interfața dă motorului „aspectul realist”, motorul îl ține și îl folosește la fiecare scriere.** Metoda protocolului `mesh.realistic` (doar gazda; nu începe cu `render.`, pe care gazda le răspunde singură, în afara cozii; nu e comandă, nu intră în undo, în model sau în fișierul proiectului; nu e în `catalogue.json`, ca `mesh.formats`) primește: prototipurile plantelor (geometria nivelului 0, după cheia lor, `prototypeKey`), atlasul de frunze și scoarța (pixelii RGBA, pe care motorul îi face PNG, ca octeții să fie aceiași de la o scriere la alta), plantațiile (pentru fiecare: interogarea din care au venit plantele și răspunsul ei, părțile corpului care rămân văzute, ca pământul unui strat înălțat, speciile cu culoarea frunzelor și a scoarței, și fiecare plantă: prototipul, locul, rotirea, scara, nuanța) și texturile desenate ale materialelor (felul, culoarea, mărimea în metri, pixelii). Răspunsul spune ce ține motorul și `epoch`-ul lui (se schimbă la deschiderea altui proiect, când interfața trimite din nou tot).
- *Prospețimea*: la fiecare scriere motorul pune din nou întrebarea sursei (`civil.plantInstances`, `garden.plantInstances`…) pentru plantațiile pe care le ține și o compară, număr cu număr, cu răspunsul din care a crescut interfața plantele. O plantație schimbată între timp, sau pe care interfața n-a trimis-o încă, pleacă în fișier cu corpul ei, cu nota „N plantation(s) went as their simple bodies: …”; o textură a cărei culoare nu mai e a materialului nu se pune. Fișierul nu arată niciodată plante în alt loc decât modelul.
- *Când trimite interfața*: doar dacă proiectul are o legătură cu plantele realiste; la conectare și la deschiderea proiectului, la fiecare schimbare a modelului (după o pauză scurtă), înainte de fiecare salvare din interfață, înainte de `render.link` și „Write now”. Trimite doar ce s-a schimbat (o amprentă pe plantație și pe material).

**Forma în GLB: instanțe glTF din nucleul specificației.** Un prototip are geometria o singură dată (`POSITION`, `NORMAL`, `TEXCOORD_0`, indicii), iar fiecare plantă e un nod care trimite la o plasă: Twinmotion (Unreal) face din fiecare plasă un singur obiect cu instanțe, deci un lan de porumb de o mie de plante costă câteva prototipuri. `EXT_mesh_gpu_instancing` nu: un cititor care nu-l știe ar arăta o singură plantă pe tot lanul. Nuanța fiecărei plante (cele 16 trepte ale `placementOf`) e un `COLOR_0` al combinației prototip × nuanță, lângă aceleași poziții și indici, înmulțit cum îl înmulțește vederea (culoarea speciei liniară în materialul frunzelor, nuanța și umbrirea în vârfuri); un cititor care ignoră `COLOR_0` are frunzele în culoarea speciei. Materialele sunt puține, ca să fie ușor de înlocuit în programul de randare: „Leaves (specie)” (atlasul, `alphaMode: MASK`, `alphaCutoff` 0,45, pe ambele fețe), „Grass (specie)” (fără imagine), „Bark (fel)” (scoarța); numele lor sunt înghețate ca ale celorlalte (cheile `plant:…`). Nodurile: sub nodul plantației („Nume [GlobalId]”), câte unul pe plantă, „Specie n”, cu poziția, rotirea în jurul verticalei și scara, și `extras` (`kind: plant`, specia, sămânța); părțile păstrate ale corpului rămân plasa plantației.

**Opțiunea legăturii:** `plants`: `realistic` (implicit) sau `simple` (corpurile simple, de înlocuit cu plantele programului de randare). Dialogul Send to renderer are rândul **Plants**: „Lapin's realistic plants” / „Simple bodies (to replace in the renderer)”. FBX-ul pentru D5 nu duce plantele realiste (scriitorul lui nu știe de instanțe, F3): plantele pleacă acolo ca corpuri, cu notă; texturile desenate ale materialelor merg în orice format care duce imagini.

**Făcut (04.12.2026).** Motorul: `RealisticLook` (Lapin.Mesh, ținut de `RenderLinkWriter`, lăsat la deschiderea altui proiect), `MeshPng`, plantele în `MeshScene` (`MeshElement.Plants`, `MeshScene.Prototypes`) și în `GltfWriter` (normalele făcute unitare, `TEXCOORD_0` doar unde materialul are imagine, o imagine o singură dată oricâte materiale o poartă), opțiunea `plants` a legăturii. Interfața: `realisticLook.ts` (forma pentru motor, din regulile vederii: `prototype`, `placementOf`, `leafColour`, `barkOf`, `plainLeaves`), `renderRealistic.ts` (ce s-a schimbat, trimis; epoch-ul), rândul **Plants** din dialog. Măsurat pe `garden-farm-test.lapin` (casa, terenul, livada, arbuștii, lanul de porumb, straturile grădinii): 12 plantații și straturi, 2 702 plante din 46 de prototipuri, 13 texturi desenate; GLB-ul de la 8,9 MB (corpurile) la 7,5 MB (plantele realiste și texturile; corpurile cu texturile: 9,3 MB); validatorul Khronos: nicio eroare, niciun avertisment; GLTFLoader-ul din three.js îl arată ca vederea realistă. Trimiterea: 1,1 s; scrierea: 0,3 s. Teste: `RenderRealisticTests` (6), `realisticLook.test.ts` (6). Rămâne verificarea de mână în Twinmotion (Reimport: instanțele, decuparea frunzelor, culorile din vârfuri). **Plantele furnizorilor (14.12.2026, decizia 3477, `docs/plan-plant-providers.md` S6):** un prototip al unui furnizor de plante (TreeGen) pleacă cu geometria lui în cadrul plantei, cu tangentele și cu imaginile lui (albedo, normal, ORM) pe materiale proprii („Leaves (Tei, 2)”, „Bark (Tei, 2)”), fără nuanță când își păstrează culorile; instanțele rămân cele din nucleul glTF.

**Ce rămâne:** fețele de capăt și de sus cu textura lor (capătul cărămizii, al lemnului) primesc textura feței lungi, ca să nu se înmulțească materialele; ortofoto-ul și pozele figurilor de entourage (le poate face motorul); exportul simplu File → Export 3D rămâne cum era.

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
3. **R2 + R3** fișierul viu și dialogul, întâi pentru Twinmotion (GLB) și „Altul”. **R2 (motorul) și R3 (interfața) făcute 03.12.2026.**
4. **R5** versiunea realistă în fișier: plantele detaliate și texturile desenate (decizia 1090). **Făcut 04.12.2026.**
5. **F0** proba în D5.
6. **F1 + F2** extensia FBX.
7. Ghidul și, la sfârșit, un tutorial video (Lapin → Twinmotion, Lapin → D5).

## 8. Întrebările și răspunsurile lui Ionuț (03.12.2026)

- **Î1.** D5 rulează doar pe Windows: proba F0 și verificarea finală se fac pe calculatorul de test Windows? **Da.**
- **Î2.** Camerele vederilor salvate trimise în Twinmotion? **Da** (R1; și în FBX, F3, dacă D5 le citește).
- **Î3.** Materialele la reîncărcare? **Să nu se piardă**: regulile din §4 (nume de noduri și de materiale înghețate, ierarhie stabilă, aceeași cale, materiale bogate), cu testul lor.
- **Î4.** Rescrierea pe modelele mari? **Doar la salvare** (și „Rescrie acum” la cerere), §5 R2.
- **Î5.** Cum merge fără pluginurile oficiale? Răspunsul e în §1: cu un clic de reîncărcare în programul de randare; sincronizarea fără clic cere Direct Link sau LiveSync. **Nu le scriem lui Epic și D5**: rămânem pe R1–R4 și F0–F2; legătura fără clic (F3) nu se urmărește.
