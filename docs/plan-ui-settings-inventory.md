# Inventarul setărilor (T0 din `plan-ui-consolidation.md`)

Statut: **inventar; pașii 0–3 din §6 făcuți pe 10.12.2026 (deciziile 2540–2544), pașii 4–6 așteaptă**; fost: inventar, fără cod nou (10.12.2026, decizia 2500). Bază pentru T3 (Project settings și Preferences, așa cum le-a schițat ravk în topicul 439). Etichetele de interfață sunt cele din aplicație, în engleză.

**Cum s-a făcut.** Citit din cod (`ui/src/app/prefs.ts`, `PreferencesDialog.tsx`, `InterfaceDialog.tsx`, `StandardsDialog.tsx`, `display.ts`, `highlight.ts`, `viewport/diagram.ts`, grupurile Manage și View din `modules/core/index.tsx`, `viewport/cad/CommandLine.tsx`, `ViewSettings.tsx`, `PlanView.tsx`), plus ghidul (`docs/user`, fără paginile traduse) și scenele (`scripts/user-docs/scenes.mjs`, 446 de scene, parcurse cu un script care taie fișierul la `id:`). **Nu s-a rulat aplicația**: ce se spune despre unde se salvează o setare vine din comentariile și din apelurile din cod (`localStorage` → computerul; `execute('…')` către motor → proiectul). Ce n-am putut verifica e marcat „neverificat”.

## 0. Rezumat

- **Trei depozite de setări**: (1) computerul: `localStorage` cu cheile `lapin.*`, copiate în desktop în `settings.json` (`app/userSettings.ts`); (2) proiectul `.lapin`, prin comenzi către motor (`standards.options`, `view.*`, `project.setDisplayQuality`, `diagram.setPalette`…); (3) fișiere de schimb (`.lapinstandards`, `.lapintypes`, `.lapinmapping`, `.lapinaliases`, `.lin`, `.pat`) și folderele firmei. Nicio fereastră nu spune limpede în care dintre ele scrie, în afară de câteva note ocazionale.
- **Preferences** are 9 pagini (General, Grid and snaps, Coordinates, Display, Colours, Profiles, Libraries, Python, Sharing) și peste 60 de câmpuri (numărate după `Prefs` și pagini). Jos scrie mereu „Kept on this computer, for every project.”, **neadevărat pentru două grupuri** (Diagram colours și „The project's points”, ambele ale proiectului).
- **Proiectul** nu are o fereastră a lui: setările lui sunt împrăștiate în `Drafting standards` (8 file + Project), în 14 butoane din Manage → Settings, în 8–10 butoane din restul tabului Manage, în View → Graphics (comutatoare), în View settings și în Properties ale elementelor.
- **Cele mai multe dubluri**: temporary dimensions (5 locuri), comutatoarele de afișare din View (3 locuri), panel sides (3), Keyboard shortcuts și Interface… (4 locuri fiecare), liniile și marcajele (10–12 locuri, vezi §3).
- **Cele mai mari grupuri de mutat**: Drafting standards + Manage → Settings (proiect); Preferences → General (are 8 teme amestecate); Display quality (amestecă computerul cu proiectul).

## 1. Unde stă fiecare setare azi

### 1.1 Preferences (File → Preferences…, Ctrl+,)

Depozit: `lapin.prefs` (store `usePrefs`, `readPrefs` validează), în afară de `lapin.display` (`useDisplay`), `lapin.highlight`, `lapin.diagram` (și proiectul), `lapin.elevationReadout`, `lapin.lang`, `lapin.shortcuts`. Valorile implicite sunt cele din `DEFAULT_PREFS`.

| Pagină | Câmpuri (implicit) | Cheie |
|---|---|---|
| **General** | Theme (paper; `As the system is` posibil), Viewport (same as the panels), Language, New projects: Start from (Lapin default), material standard of a new project (Lapin's own), buton Project templates…; Saving: Autosave (Off); Interface: butoanele Interface style…, Interface…, Keyboard shortcuts…; „Open Properties when something is selected or a tool starts” (on); Keyboard: Letter shortcuts (Revit-style; on), „A click outside an input box accepts it” (off); Mouse: „A double click on an element opens its edit mode” (on); Developer extras (on, decizia 2480; buton Python… când e pornit); **Flow extras** (11 comutatoare, toate on, plus Turn all on/off), Quick tools chosen for the workspace (off), Tactile feedback sounds (off) | `lapin.prefs`; Language `lapin.lang`; Letter shortcuts `lapin.shortcuts` |
| **Grid and snaps** | Grid: Adaptive / Fixed (adaptive), Step, Heavier line every (5), Snap to the grid (on); Object snaps (13 module, toate on în afară de Divisions și Distance), All / None, Divisions (3, 4), Distance from an end (0,5 m); **Snap markers** (text size, colour, bold, outline, marker size, line); Cursor: Crosshair (off), tool cursor (system crosshair), object cursor (pointing hand); Drawing methods palette (on; poziție fixed); Polar tracking (45°); **Temporary dimensions** (Show: on; Where they measure from: core faces / faces / axis / core centre / reference line, și pentru uși și ferestre: edges / centre); Nudge (follows the zoom) | `lapin.prefs` (`snapLook` ca obiect) |
| **Coordinates** | Coordinates at the cursor (internal / project / survey / UCS), „The project's points” (Show the internal origin, the base point and the survey point; buton Location…), Elevations at points, UCS (Set in the view…, World) | `coords` în `lapin.prefs`; punctele și UCS: proiectul (via `useLocation`/`setLocationShown`); Elevations: `lapin.elevationReadout` |
| **Display** | Display (9 comutatoare: Grid in plans and 3D (F7), Thin lines (TL), Drafts in 3D, DXF in 3D, wheel zooms to the cursor in 3D, Orbit round the selection in 3D, Hold a selected element … drag to move in 3D, Clicks drill into assemblies, SketchUp's one-letter keys in 3D), buton Display quality…; **Diagram colours** (8 categorii); Selection and preselection (preselect on, 2 culori); Outline being edited (culoare, grosime px); **Mouse navigation** (Lapin's own / Revit / AutoCAD / ArchiCAD / SketchUp / Blender / Rhino); Orbit speed (180°), Slower close up (on) | `lapin.display`, `lapin.highlight`, **Diagram colours: proiectul** (`diagram.setPalette`, decizia 885), `lapin.prefs` |
| **Colours** | Colour swatches (paleta proiectului, paletele proprii, culorile recente) | `lapin.colours` + proiect (paleta proiectului) |
| **Profiles** | Standards a new project offers; Shown in the pickers | `lapin.prefs` (`newProjectProfileStandards`, `profileStandardsHidden`) |
| **Libraries** | Firm folders (listă de foldere, Writable) | `firmFolders` (cheie neverificată; desktop) |
| **Python** | Python-ul rulat de Script panel, External editor | `pythonPath`, `externalEditor` |
| **Sharing** | Your own relay, Port în rețeaua locală | `shareRelay`, `shareLanPort` |

Prefs care există în `Prefs` dar **nu au câmp în Preferences**: `dynamicInput` (comutatorul DYN, F12), `showArcCenters` (CEN), `constrainWhileDrawing` (CNSTR), `openingAlong` (câmpul „Along the wall” din Properties al unei deschideri), `suggestTools` și `suggestNearCursor` (doar în Interface…), `methodPaletteFolded`/`methodPalettePos` (starea paletei), `interfaceStyle`/`styleAsked` (dialogul Interface style…, ecranul de start), `tempDimsOn` e și în Preferences, și într-o comandă din paleta Commands….

### 1.2 View → Interface… (Ctrl+.) și vecinii

Depozit: `lapin.interface` (preset + părți), `lapin.panels` (laturile panourilor), `lapin.ribbonDock` (poziția panglicii, bara plutitoare), `lapin.bars` (bara rapidă ascunsă, bara dreaptă restrânsă, editorul de tabele), `lapin.hotbar` (uneltele rapide pe spațiu de lucru și lista barei din dreapta, `@right`), `lapin.myTools`, `lapin.ribbon.hidden`, `lapin.railFold`, `lapin.toolSuggest` (ce a învățat), `lapin.shortcuts`.

Interface… conține: Workspace (Architect, Structural, Site, MEP, Drafting, All, My workspace), 4 presetări (Comfortable, Compact, Focus, Flow) + Custom, 10 părți (Ribbon, Quick tools, General tools, Command line, HUD, Tool prompt and inputs, Key plan, Panels, Property rows, Keys on tools), Ribbon position, Floating toolbar, Suggest tools (2 comutatoare, Forget what it learned), Panel sides, Tabs (arătate, ascunse, mutate). Butoane în subsol: Keyboard shortcuts…

Alte ferestre ale aceleiași familii: **Quick tools…** (sloturile 1–9 și după), **Customize My tools…**, **Keyboard shortcuts…** (taste, aliasuri, export `lapin-shortcuts.json`), **Interface style…** (la primul start și din Preferences). Toate pe computer; **None în proiect**.

### 1.3 Drafting standards (Manage → Settings → Drafting standards; `openStandards`)

Fereastra `StandardsDialog` (proiectul, prin `standards.set` / `standards.options` / `standards.remove`; un pas de undo). Se deschide și din bara de stare (Units: …), din Ask Lapin, din „Edit style…” al unei cote, al unui text sau al unei etichete și din Annotate → Datum → Axis styles…. File (chips): **Text** (nume, înălțime mm, font, B, I, culoare; + panoul Project fonts), **Dimensions** (formular cu grupuri: săgeată, text, prefix/sufix zero, deschideri, extension și dimension line cu culori/grosimi, plasarea textului, Arrow fit), **Grid axes**, **Tags** (șabloane `{…}`, Leader…, Marker…, Build-up…, simbol, câmpuri, clasificare, + Tag rules), **Layers** (culoare, Pen mm, Line, Group, On), **Line types** (dungi și goluri, import/export `.lin`), **Tables** (stiluri de tabele), **Project**, plus butonul **Materials** (deschide Material standards), Export/Import standards (`.lapinstandards`) și Firm folders.

Fila **Project** (`options`): Units, Area rounding, Area unit, Volume unit, Suppress trailing zeros, Level decimals, Level trailing zeros, Spot level marks (+ Polish practice, On a finish, On the structure), Floor slope marks, **Drawing language**, Material key format, Door clear height less threshold, Door and window sill from (opțiune a modulului architecture), **Line ends**, **Standard scales**, scara implicită pe fel de vedere (SCALE_ROWS), mărimea și înălțimea textului marcajelor de secțiune și de fațadă (MARK_ROWS), **Marker symbols** (slot-uri, `MarkerSymbolsStandards`), **Frame lines** (conturul callout-urilor și al inset-urilor).

### 1.4 Restul ferestrelor de proiect (Manage → Settings și vecinii)

Fiecare spune că e a proiectului (un pas de undo) dacă nu s-a notat altfel. Instrument = id-ul uneltei din panglică.

| Fereastră (buton) | Tool id | Ce setează | Depozit |
|---|---|---|---|
| Materials ▾ (Materials, Material graphics sets, Material standards) | `manage.materialsMenu` | materiale, seturi de grafică, standarde | proiect (+ biblioteci pe computer) |
| All types | `manage.types` | listă a tipurilor tuturor modulelor | proiect |
| Drafting standards | `manage.standards` | §1.3 | proiect |
| DXF export profiles | `manage.dxfProfiles` | profiluri și hărți de straturi | proiect (+ `.lapinmapping`) |
| Hatch patterns | `manage.hatchPatterns` | hașuri ale proiectului, My patterns | proiect + computer (`lapin.myPatterns`) |
| Object styles | `manage.objectStyles` | per categorie: cut / layer / projection / hidden / overhead / beyond (pen 1–16, culoare, model), **tabelul de pene**, linii ascunse implicit | proiect |
| Location | `manage.location` | base point, survey point, CRS, true north | proiect |
| Cut order | `manage.cutOrder` | ce clasă taie pe care | proiect |
| Layers by IFC class | `manage.classLayers` | harta clasă IFC → strat | proiect |
| Temporary dimensions… | `manage.tempDimensions` (și `drafting.tempDimensions` în Annotate) | de unde măsoară cotele temporare | **computer** (aceleași `tempDimRef`/`tempDimOpeningRef` ca în Preferences) |
| View styles | `manage.viewStyles` | stilurile de vedere (Architectural, Structural, MEP, ale proiectului) | proiect |
| View filters | `manage.viewFilters` | filtre de vizibilitate | proiect |
| Profiles | `manage.profiles` | profile 2D ale proiectului (baleiaje, ștreașină) | proiect |
| Profile libraries | `manage.profileLibraries` | biblioteci de profile și standardele proiectului | proiect (cele noi: Preferences → Profiles) |
| Links, Components, Versions | `manage.links`, `manage.components`, `manage.versions` | legături, componente, versiuni | proiect |
| Field names | `manage.fieldAliases` | numele câmpurilor firmei (`.lapinaliases`) | proiect |
| Mark rules | `manage.markRules` | reguli de mărci (prefix, sufix, tipar) | proiect |
| Thermal settings | `manage.thermalSettings` | Rsi, Rse, λ implicit | proiect |
| Map imported types, Type packs | `manage.mapTypes`, `manage.typePacks` | alegeri la importuri, pachete de tipuri | proiect |
| Project information… | `manage.projectInfo` | datele proiectului citite de documente și plăcuțe | proiect |
| Documents…, Document templates…, Title blocks…, Symbols… | `manage.documents`, `manage.documentTemplates`, `manage.titleBlocks`, `manage.symbols` | biblioteci Lapin / proiect / computer | mixt (3 niveluri) |
| Rules… | `manage.rules` | norme citite de configuratoare (indicative) | proiect |
| Classifications… | `manage.classifications` | sisteme de clasificare, keynote-uri | proiect |
| Project folder, Reference documents…, Check, IDS…, Publish…, Issue… | `manage.projectFolder`, `manage.references`, `manage.check`, `manage.ids`, `manage.publish`, `manage.issue` | denumirea folderului, registrul, verificări, seturi de publicare | proiect |
| Phases | `phases.manage` | fazele | proiect |
| Calendar…, Stages… (Planning) | `planning.calendar`, `planning.stages` | calendarul de lucru, etapele | proiect |
| Price lists…, Map articles… (Cost) | `cost.prices`, `cost.map` | prețuri, articole | proiect + computer (`lapin.priceLists`) |
| Rebar settings | `rebar.settings` | setările armăturii | neverificat (dialog `rebarSettings`) |

### 1.5 View → Render și Graphics (setări în panglică)

| Buton | Tool id | Depozit |
|---|---|---|
| Display quality | `view.displayQuality` | **mixt**: Rendering (Drawing / Medium / Realistic / Diagram, expunere, white balance, glow, umbre, bounce, vegetation) = computer; Resolution while moving și Effects while moving = computer; **Precision** (Fast / Balanced / …) = **proiect** (`project.setDisplayQuality`) |
| Render settings | `view.renderSettings` | presetarea cu vederea 3D (`renderPreset`), calitatea pe computer (`lapin.render.settings`), decizia 2632 |
| Sun and shadows | `view.sun` | vederea 3D (`sun`), implicitele în proiect (`sunDefaults`), decizia 2630; înainte doar în sesiune (`useSun`, fără cheie) |
| Panorama and video, Render queue | `view.renderMovie`, `view.renderQueue` | acțiuni + `lapin.render.movie`, `lapin.render.queue` |
| Grid, Drafts in 3D, DXF in 3D, Zoom to cursor, Orbit around selection, Drag to move in 3D, Drill into assemblies, Drawing methods palette | `view.grid`, `view.drafts3d`, `view.dxf3d`, `view.zoomToCursor`, `view.orbitSelection`, `view.dragMove3d`, `view.drillSelect`, `view.methodPalette` | computer (`lapin.display`, `lapin.prefs`) |
| Fog, Reference planes, Cutters, Clash marks, Opening voids, Bars in 3D, Coordinate points, Key plan | `view.fog`, `view.refPlanes`, `view.cutters`, `view.clashMarks`, `view.openingVoids`, `view.rebar3d`, `view.locationPoints`, `view.keyPlan` | sesiune (`useUi`), cu excepția Coordinate points (proiect, un pas de undo) |
| Visibility (VV), Graphics (VG), View range, View settings, Storeys shown, Sections… | `view.layers`, `view.graphicsVg`, `view.range`, `view.settings`, `view.storeys`, `view.sections` | vedere (în proiect) |
| Browser left, Properties right… (6 butoane) | `view.panels.*` | computer (`lapin.panels`) |
| Interface…, Preferences…, Keyboard shortcuts…, Quick tools…, Customize My tools… | `app.interface`, `app.preferences`, `app.shortcuts`, `app.quickTools`, `app.myTools` | deschid ferestre de computer |

### 1.6 Setările pe vedere

**Bara vederii** (plan): Underlay (alt nivel, colorat și cu opacitate), view range, Drawing/Modelling lines (`planDrawing`, sesiune), scara (Scale picker) și Partial structure display (StructurePicker), plus ScaleChip (% față de hârtie). **View settings** (View → View settings, și în Properties ale vederii): Discipline, Style (stilul dă totul, vederea îl suprascrie), Level of development, Min. hatch spacing, Small-scale cut, Material graphics set, Levels, Diagram, Vegetation, Partial structure display, Join materials, People/cars/plants (stil, Silhouette fill), Overhead, IFC 2D, Floor finish hatches, Roof slope arrows, Reflected ceiling, Cut plane and depth, Reference level, Opening voids (+ Void sizes), Graphics (VV). La o vedere 3D: Drafts in 3D, DXF in 3D, Drill, Zoom to cursor, Orbit (care sunt de fapt ale computerului, vezi §3).

Depozit: proprietățile nodului vederii în proiect (`view.*`), cu **excepția**: Underlay-ul unui plan fără vedere proprie (`lapin.underlay` per nivel). **Culoarea și opacitatea underlay-ului** (`underlayStyle`) și **nordul adevărat în sus** (`trueNorth`, doar pe ecran) sunt ale vederii din decizia 2591 (pasul 4a); înainte erau `lapin.underlay.style` și `lapin.trueNorth` pe computer, citite acum doar ca rezervă până la prima schimbare.

### 1.7 Bara de comandă și bara de stare

- Comutatoare (în `CommandLine.tsx`): **SNAP** (+ clic dreapta și ▾ → meniul cu cele 13 snap-uri, Grid only, pasul grilei, Polar, Preferences…), **GRID** (grid only), chip-ul pasului grilei, **ORTHO**, UCS/WCS, **POLAR**, **DYN**, **THIN**, **CEN**, **CNSTR**, stratul și rolul formelor noi.
- Stare: osnap, ortho, polar și gridOnly sunt în `useCad` (nu am găsit persistare; **niciuna dintre cheile `lapin.*` nu e a lui**: la repornire revin la valorile implicite). Persistă însă `snapModes` și `polarStep` (în Preferences), `thinLines`, `dynamicInput`, `showArcCenters`, `constrainWhileDrawing`.
- **Bara de stare**: coordonatele la cursor (clic alege sistemul), meniul de navigare cu mouse-ul (`NavStyleMenu`), Model health, sunetele (doar când sunt pornite), **Units** (deschide Drafting standards → Project), numărul de elemente.

### 1.8 Panoul Properties, Tool Properties și barele uneltelor

- **Properties**: ~100 de secțiuni pe clase, în module (`propertySections`, 28 în architecture, 14 în core, 12 în civil, 7 în drafting…), plus parametrii tipului și ai grupurilor. E locul „proprietăților elementului”; aici intră doar rezumatul.
- **Tool Properties** (tab lângă Properties): tipul și valorile elementului nou; opțiunile uneltei stau doar în bara liniei de comandă (decizia din 16.11.2026).
- **Barele uneltelor** (`ToolDef.options`): zeci de componente `options` (perete: linia de referință, decalaj, forma îmbinării; stâlp: decalaj bază; grindă; cotare: baseline, continuous; piloți; armătură: partiție; Match properties; măsurare). Se **țin pe computer** (`lapin.wallLine`, `lapin.wallLineLayer`, `lapin.wallLineOffset`, `lapin.wallRememberLine`, `lapin.wallJoinStyle`, `lapin.strip.wall`, `lapin.curtainLine`, `lapin.curtainLineOffset`, `lapin.column.baseOffset`, `lapin.beam.topOffset`, `lapin.piles`, `lapin.rebar.partition`, `lapin.dimension.baseline`, `lapin.dimension.continuous`, `lapin.matchProperties`, `lapin.architecture.add_wall`, `lapin.structure.add_column`) și le șterge „Reset preferences”.

### 1.9 My Tools, Quick tools, rails, workspace-uri

`lapin.myTools` (un tab propriu cu grupuri), `lapin.hotbar` (slot-uri per spațiu de lucru, 9–40, și bara din dreapta `@right`), `lapin.ribbon.hidden`, `lapin.ribbonDock`, `lapin.interface` (spațiu de lucru „My workspace”, tab-uri arătate/mutate), `lapin.toolSuggest`. Ferestrele de editat: Quick tools…, Customize My tools…, Interface… (Tabs). Nicio parte nu intră în proiect.

### 1.10 Biblioteci ale utilizatorului (pe computer), de ținut separat de „setări”

Chei `lapin.*` care sunt biblioteci, nu preferințe, și pe care Reset preferences le păstrează: `lapin.symbols`, `lapin.titleBlocks`, `lapin.documentTemplates`, `lapin.priceLists`, `lapin.roofTemplates`, `lapin.myPatterns`, `lapin.colours`, `lapin.profileFolders`, `lapin.tableMappings`, `lapin.profileTableMappings`, `lapin.dxfProfile`, `lapin.importIfc.rules`; proiectele recente (`lapin.recent`) se păstrează la fel. Plus cele din `settings.json` al desktopului (copie), proiectele-șablon de pe computer (`Project templates…`) și folderele firmei (Preferences → Libraries). (Rolul exact al ultimelor trei chei de mai sus: neverificat, doar după nume.)

## 2. Tabelul: setare, locuri, depozit, loc propus

Legendă loc propus: **Pref** = Preferences (aplicație), **Proj** = Project settings (proiect), **Prop** = Properties (element), **Bară** = bara uneltei (cât lucrezi), **Vedere** = bara sau View settings ale vederii. Depozit: **app** (computer), **proiect**, **vedere**, **element**.

| Setare | Unde e azi (toate locurile) | Depozit | Loc propus | Note |
|---|---|---|---|---|
| Theme, Viewport theme | Preferences → General; luna/soarele de la dreapta panglicii | app | Pref → Appearance | doc: interface |
| Language | Preferences → General | app | Pref → Language and new projects | nume apropiat de „Drawing language” (proiect), vezi §3 |
| Drawing language | Drafting standards → Project | proiect | Proj → Drafting standards | numele cere clarificare: „Language of generated drawing text” |
| New project template / material standard / profile standards | Preferences → General, Profiles; File → Save as template… | app | Pref → Language and new projects | alături de Project templates… |
| Autosave | Preferences → General | app | Pref → Language and new projects (sau Files) | |
| Interface style, Interface…, workspaces, presets, rails, ribbon position | Preferences → General (butoane), View → Interface…, ecranul de start | app | Pref → Interface (fereastra Interface… rămâne ca pagină) | 3 intrări spre aceeași familie |
| Panel sides | View → Panels (6 butoane), Interface…, `lapin.panels` | app | Pref → Interface | 3 locuri, 6 butoane în panglică |
| Keyboard shortcuts, Letter shortcuts | Preferences → General, Interface…, View → Interface (panglică), Ctrl | app | Pref → Keyboard and commands | 4 intrări |
| Quick tools, My tools | View → Interface, Interface… (floating toolbar), `Customize My tools…`, clic dreapta pe unealtă | app | Pref → Interface | ravk le vrea ca pagină „Quick tools” |
| Flow extras, tactile sounds, Developer extras | Preferences → General | app | Pref → Interface / Advanced | Developer extras → Advanced |
| Mouse navigation, Orbit speed, Slower close up | Preferences → Display (pagina greșită), meniul din bara de stare | app | Pref → Mouse and navigation | numele paginii „Display” nu spune „mouse” |
| Zoom to cursor, Orbit around selection, Drag to move in 3D, Drill into assemblies, SketchUp keys, double click edits, click-out accepts, nudge | Preferences → Display / General / Grid and snaps; View ribbon (4 din ele); View settings 3D (3 din ele) | app | Pref → Mouse and navigation | **3 locuri** (§3) |
| Grid (F7), Thin lines, Drafts in 3D, DXF in 3D | Preferences → Display; View ribbon; THIN în linia de comandă; View settings 3D | app | Pref → Drawing, cu comutatorul rapid rămas în bară | |
| Grid mode, step, major, Snap to the grid | Preferences → Grid and snaps; chip-ul pasului grilei; meniul SNAP; GRID | app | Pref → Drawing (grid and snaps) | numele „Grid” e dublu: pasul vs afișarea |
| Object snaps, Divisions, Distance, snap markers, Polar, Crosshair, cursor, Nudge | Preferences → Grid and snaps; meniul SNAP (clic dreapta / ▾); POLAR | app | Pref → Drawing | „markers” (aici) ≠ marcajele de secțiune (proiect) |
| Dynamic input, CEN, CNSTR | doar bara de comandă (F12) | app | Bară (rămân), listate și în Pref → Drawing | nu au câmp în Preferences |
| Drawing methods palette | Preferences → Grid and snaps; View → Drawing methods palette; paleta însăși | app | Pref → Drawing | |
| Coordinates at the cursor, Elevations at points | Preferences → Coordinates; bara de stare | app | Pref → Drawing (coordinates) | |
| Show origin / base / survey points | Preferences → Coordinates; View → Coordinate points | **proiect** | Proj → Project (Location) | în Preferences, deși e al proiectului |
| UCS | Preferences → Coordinates; chip-ul UCS/WCS | proiect? (neverificat) | Vedere | |
| Temporary dimensions (show, references) | Preferences → Grid and snaps; Manage → Temporary dimensions…; Annotate → Temporary dimensions… (alt id); bara uneltei; clic dreapta pe punctul cotei; comandă în Commands… | app | Pref → Drawing; fereastra rămâne ca pagină | **5 locuri**, 2 ferestre identice în panglică |
| Selection / preselection colours, Outline being edited | Preferences → Display | app | Pref → Appearance | |
| Diagram colours | Preferences → Display | **proiect** | Proj → Display (sau Materials and graphics) | în Preferences, dar se salvează în proiect |
| Colour swatches | Preferences → Colours | app + proiect | Pref → Appearance (a mea) / Proj (a proiectului) | pagina amestecă ambele |
| Display quality: rendering, resolution, effects | View → Display quality; Preferences → Display (buton) | app | Pref → Appearance | |
| Display quality: Precision | Project settings → Project → Display precision (buton și în View → Display quality) | **proiect** | Proj → Display | fereastră a ei din decizia 2633 |
| Render settings | View → Render settings | **mixt** (decizia 2632): presetarea = vederea 3D; Done after, Denoise = computer | rămâne în View | în `render.md` |
| Sun and shadows | View → Sun and shadows; Project settings → Project → Sun defaults | **vederea 3D** (decizia 2630); implicitele = proiect (2631) | rămâne în View | locul e al proiectului; înainte, ziua și ora trăiau doar în sesiune |
| Profile standards shown / offered | Preferences → Profiles; Manage → Profile libraries; chips în picker | app + proiect | Pref → Language and new projects (noile); Proj → Materials and profiles | a doua fereastră e a proiectului, clar descrisă |
| Firm folders | Preferences → Libraries; Drafting standards (jos); biblioteci | app | Pref → Libraries and sharing | |
| Python, External editor | Preferences → Python | app | Pref → Advanced | |
| Sharing relay, LAN port | Preferences → Sharing | app | Pref → Libraries and sharing | |
| Units, Area / Volume unit, Area rounding, Level decimals, zero suppression | Drafting standards → Project; bara de stare (Units) | proiect | Proj → Project | |
| Standard scales, scale per view kind | Drafting standards → Project; scale picker în vedere | proiect | Proj → Drafting standards | |
| Text, Dimensions, Grid axes, Tags, Tables styles | Drafting standards (file); Annotate → Axis styles…, Dimension rules…; „Edit style…” din Properties | proiect | Proj → Drafting standards | |
| Layers (pen, line type) | Drafting standards → Layers; Draft → Layers (`drafting.layers`, alt dialog) | proiect | Proj → Drafting standards | **2 ferestre** pentru aceeași listă (`LAYER_HELP` spune că sunt „the same”) |
| Line types | Drafting standards → Line types | proiect | Proj → Drafting standards | |
| Object styles, pen table | Manage → Object styles | proiect | Proj → Drafting standards (pens and lines) | nu e în Drafting standards, deși tot „pene” |
| Hatch patterns, Material graphics sets, Material standards | Manage → Hatch patterns, Materials ▾; butonul Materials din Drafting standards; Preferences (standard nou) | proiect (+ app) | Proj → Materials and profiles | 3 intrări |
| View styles, View filters | Manage → View styles, View filters; View settings (alege stilul); Visibility | proiect | Proj → Drafting standards | |
| Section / elevation marker size, Marker symbols, Frame lines | Drafting standards → Project; Properties („Marker symbol” al vederii, axei, nivelului, inset-ului, callout-ului) | proiect + element | Proj → Drafting standards; Prop | vezi §3, marcajele |
| Location, Project information | Manage → Location, Project information; Preferences → Coordinates (butonul Location…) | proiect | Proj → Project | |
| Cut order, Layers by IFC class, DXF export profiles, Map imported types | Manage → Settings / Files | proiect | Proj → Export and mapping / Naming and rules | |
| Field names, Mark rules, Classifications, Rules…, Thermal settings | Manage → Files / Documents | proiect | Proj → Naming and rules / Disciplines | |
| Phases, Calendar, Stages | Manage → Phases; Planning | proiect | Proj → Disciplines | |
| Underlay (nivelul) | bara planului (`view.setUnderlay` pe vedere proprie, altfel `lapin.underlay`) | vedere sau app | Vedere | duplicare de depozit |
| Underlay colour, opacity | bara planului | vedere (`view.setUnderlayStyle`; înainte app, `lapin.underlay.style`) | Vedere | făcut, pasul 4a (2591) |
| True north up | bara planului | vedere (`view.setTrueNorth`; înainte app, `lapin.trueNorth`) | Vedere | făcut, pasul 4a (2591) |
| View style, structure, scale, range, graphics | bara vederii; View ribbon; View settings; Properties ale vederii | vedere | Vedere | |
| Wall line, offsets, join style, column/beam offsets, dimension baseline | bara uneltei | app | Bară | rămân; sunt „ce ai ales ultima dată” |

## 3. Dubluri, aproape-dubluri, depozite surprinzătoare

### 3.1 Dubluri (aceeași setare, 2+ locuri)

1. **Temporary dimensions**: Preferences → Grid and snaps; Manage → Temporary dimensions… (`manage.tempDimensions`); Annotate → Temporary dimensions… (`drafting.tempDimensions`, alt id, aceeași fereastră); bara uneltei de perete; clic dreapta pe punctul cotei. Un buton de două ori în panglică, în Manage și în Annotate.
2. **Comutatoarele de afișare** (Grid, Drafts in 3D, DXF in 3D, Zoom to cursor, Orbit around selection, Drill into assemblies): View → Graphics (panglica), Preferences → Display, **View settings** al unei vederi 3D (5 dintre ele); în plus THIN în linia de comandă. Toate sunt `lapin.display`, deci aceeași valoare, dar fereastra „View settings” pare a vederii (nu e).
3. **Panel sides** (laturile panourilor): 6 butoane în View → Panels, plus Interface… → Panel sides, plus partea `panels` a presetului.
4. **Keyboard shortcuts…**: Preferences → General, Interface… (subsol), View → Interface (panglică), Ctrl+tastă. **Interface…**: Preferences, View → Interface, Ctrl+., ecranul de start (Interface style…).
5. **Layers**: Standards → Layers și Draft → Layers (`drafting.layers`, `LayersDialog`).
6. **Symbols…**: `manage.symbols` și `drafting.symbols` (Annotate → Symbols); **Place from catalogue…** deschide aceeași familie.
7. **Axis styles**: Annotate → Datum → Axis styles… (`drafting.axisStyles`) deschide fila Grid axes din Drafting standards; la fel „Edit style…” din Properties ale unei cote, text sau etichete: trei drumuri spre aceeași fereastră, ceea ce e bine, dar numai Standards o numește pe nume.
8. **Grid**: „Grid in plans and 3D (F7)” (afișarea; Display) și „Grid” (pasul și snap-ul; Grid and snaps): același cuvânt, două pagini, plus chip-ul pasului, comutatorul GRID (grid only) și butonul View → Grid.
9. **Mouse navigation**: pagina Preferences → **Display** (nume înșelător) și meniul `NavStyleMenu` din bara de stare.
10. **Display quality**: butonul din Preferences → Display și din View → Render, același dialog.
11. **Profile**: Preferences → Profiles („standardele pe care le oferă un proiect nou”) și Manage → Profile libraries („ale proiectului deschis”): conceptual bine despărțite (notă în pagină), dar cu aproape același nume.
12. **Materials**: Manage → Materials ▾, butonul Materials din Drafting standards (Material standards), Preferences → General (standardul unui proiect nou), Properties („Material graphics” în View settings).

### 3.2 Liniile și marcajele (exemplul de pe forum)

**Linii** (aceeași idee, 11 locuri): Drafting standards → **Layers** (pen, line type); → **Line types** (definiția); → **Dimensions** (culori și grosimi ale cotelor, `DIM_LINE_COLS`); → **Grid axes** (Line); → **Project** (Line ends, Frame lines); **Object styles** (pene 1–16, cut / layer / projection / hidden / overhead / beyond, tabelul de pene, linii ascunse implicit); Visibility/Graphics (suprascrieri pe vedere); Material graphics (linii și hașuri după material); View styles; **Thin lines** (THIN, Preferences → Display); **Outline being edited** (Preferences → Display: culoare și grosime în px, nu legată de pene); DXF export profiles (straturile la export); Layers by IFC class. Pentru un utilizator „unde pun grosimea liniei?” are minimum 5 răspunsuri.

**Marcaje** (patru sensuri ale cuvântului): (a) **marcaje de secțiune și de fațadă**: mărimea simbolului și înălțimea textului (Drafting standards → Project, MARK_ROWS), simbolul (Marker symbols, Properties → „Marker symbol” al vederii, axei, nivelului, inset-ului, callout-ului), forma frame-ului (Frame lines); (b) **marcajele etichetelor de ușă și fereastră** (Drafting standards → Tags → Marker…); (c) **bule de axe** (Grid axes → Bubble); (d) **snap markers** (Preferences → Grid and snaps → Snap markers: mărimea, culoarea, textul), care n-au nicio legătură cu celelalte trei. Propunerea: Project settings → Drafting standards primește **toate** (a)–(c) sub „Markers”, iar (d) rămâne în Preferences → Drawing sub numele „Snap markers”, nu „Markers”.

### 3.3 Depozite surprinzătoare

| Ce pare | Ce e | Dovadă |
|---|---|---|
| **Diagram colours** în Preferences („kept on this computer”) | **al proiectului**, ca planșele să tipărească aceleași culori | `viewport/diagram.ts` (decizia 885; o paletă locală veche încă acoperă un proiect fără paletă proprie) și textul paginii: „Kept in the project” |
| Preferences → Coordinates → „Show the internal origin, base point and survey point” | al proiectului (`setLocationShown`, un pas de undo; View → Coordinate points e aceeași) | `modules/core/index.tsx` `view.locationPoints` |
| Footer-ul Preferences „Kept on this computer, for every project.” | fals pentru cele două de mai sus și pentru paleta proiectului din Colours | `PreferencesDialog.tsx`, subsol |
| **Display quality** | un dialog, două depozite: randare, rezoluție, efecte = computer; **Precision = proiect** | `DisplayQualityDialog.tsx` (antet) |
| **Temporary dimensions** (nume „Properties” ca la Revit) | computer, nu proiect: o setare de proiect care se comportă ca preferință | `TempDimPropertiesDialog.tsx` |
| **Culoarea și opacitatea underlay-ului** | ~~computer~~ vedere, în proiect, din decizia 2591 | `underlay.ts`, `PlanView.tsx`, `view.setUnderlayStyle` |
| **Nordul adevărat în sus** pe un plan | ~~computer, pe plan~~ vedere, în proiect, din decizia 2591 | `location.ts`, `view.setTrueNorth` |
| **Tool bar options** (linia de referință a peretelui etc.) | computer, deși par „ale elementului nou” | `safeMode.ts`, lista `lapin.wallLine…` |
| **SNAP / ORTHO / POLAR / GRID-only** | sesiune; dar felurile de snap și pasul polar se țin | `useCad` fără persistare (neverificat în adâncime) |
| **View settings** al unei vederi 3D | arată cinci comutatoare care sunt ale computerului, nu ale vederii | `ViewSettings.tsx` (Drafts3dField etc.) |
| **Drawing language** (Drafting standards → Project) vs **Language** (Preferences) | primul e al proiectului, al doilea al aplicației; nume aproape identice | `StandardsDialog.tsx`, `PreferencesDialog.tsx` |
| **Standards a new project offers** (Preferences → Profiles) | app, dar rezultatul intră în proiect la creare | `PreferencesDialog.tsx` |
| **Door and window sill from** în Drafting standards → Project | opțiune a modulului `architecture`, apare condiționat într-o fereastră din `core` | `openingSillFrom != null` |

## 4. Gruparea propusă pentru cele două ferestre ale lui ravk

### 4.1 Preferences (aplicație, pe computer)

| Grup (ravk) | Ce intră din ce există azi | Ce nu încape |
|---|---|---|
| **Language and new projects** | Language; New projects (template, material standard, profile standards noi); Project templates…; Autosave | Drawing language rămâne în Proj |
| **Appearance** | Theme, Viewport; Selection and preselection; Outline being edited; Colour swatches (cele ale mele); Display quality (randare, rezoluție, efecte); Render settings; Diagram *variant* (nu paleta) | Diagram colours (proiect) |
| **Interface** | Interface…, Interface style…; presetări; workspace; rails; Quick tools; My tools; Panel sides; Property rows; Flow extras; Tactile sounds | |
| **Mouse and navigation** | Mouse navigation; Orbit speed, Slower close up; Zoom to cursor; Orbit around selection; Drag to move in 3D; Drill; double click edits; SketchUp keys; Nudge; cursors | |
| **Keyboard and commands** | Keyboard shortcuts…; Letter shortcuts; click-out accepts; aliasuri; Commands… | |
| **Drawing (grid and snaps, coordinates)** | Grid (mod, pas, major, snap); Object snaps, Divisions, Distance; Snap markers; Polar; Crosshair; Drawing methods palette; Temporary dimensions; Dynamic input, Constrain (CEN, CNSTR nu au câmp azi); Coordinates at the cursor; Elevations at points | Show origin/base/survey (proiect), UCS (proiect?) |
| **Libraries and sharing** | Firm folders; Libraries (biblioteci pe computer: symbols, title blocks, patterns, price lists…); Sharing (relay, port); Extensions | |
| **Advanced** | Developer extras; Python; External editor; Reset preferences; Safe mode | |

### 4.2 Project settings (în proiect)

| Grup (ravk) | Ce intră | Ce lipsește / de decis |
|---|---|---|
| **Project** | Project information…; Location (base point, survey, CRS, north); Units și rotunjiri; Show points; Phases | UCS; Sun (loc și dată) |
| **Drafting standards** | Text, Dimensions, Grid axes, Tags, Layers, Line types, Tables; Object styles și tabelul de pene; Hatch patterns; View styles; View filters; Cut order; markere, scări, Frame lines | Diagram colours; Precision |
| **Materials and profiles** | Materials; Material graphics sets; Material standards; Profiles; Profile libraries; Type packs | Hatch patterns (ravk le pune la standarde) |
| **Naming and rules** | Field names; Mark rules; Classifications; Rules…; Project folder naming | |
| **Export and mapping** | DXF export profiles; Layers by IFC class; Map imported types; Table mappings | |
| **Disciplines** | Thermal settings; Rebar settings; Calendar; Stages; Price lists | Planning, cost, rebar: fiecare cu al lui modul |

### 4.3 Ce nu încape în niciuna

Setările **de vedere** (bara vederii, View settings, scara, view range, Visibility/Graphics) rămân la vedere. Setările **de element** rămân în Properties. Setările **de unealtă** (linia de referință, decalajele) rămân în bara uneltei. Acțiunile din panglică care nu sunt setări (Render, Panorama and video, Render queue, Publish, Issue…) rămân unde sunt. Fișierele de schimb (`.lapinstandards`, `.lapinmapping`, `.lapinaliases`) merg cu grupul lor, nu într-un grup propriu. **Sun and shadows** și **Render settings** sunt cele mai grele de plasat: acțiuni de lucru, dar cu setări.

## 5. Butoane din panglică care sunt de fapt setări

Tool id-urile rămân (Commands…, linia de comandă, scurtături, My tools, scenele, `findTool`): se poate scoate un buton din panglică fără să strice scena care îl pornește prin id.

| Tab → grup | Butoane (tool id) | Unde ar merge |
|---|---|---|
| **Manage → Settings** (14) | Materials ▾ (`manage.materialsMenu`), All types (`manage.types`), Drafting standards (`manage.standards`), DXF export profiles (`manage.dxfProfiles`), Hatch patterns (`manage.hatchPatterns`), Object styles (`manage.objectStyles`), Location (`manage.location`), Cut order (`manage.cutOrder`), Layers by IFC class (`manage.classLayers`), Temporary dimensions… (`manage.tempDimensions`), View styles (`manage.viewStyles`), View filters (`manage.viewFilters`), Profiles (`manage.profiles`), Profile libraries (`manage.profileLibraries`) | tot grupul → Project settings (cu Temporary dimensions → Preferences) |
| **Manage → Files** (4 din 9) | Field names (`manage.fieldAliases`), Mark rules (`manage.markRules`), Thermal settings (`manage.thermalSettings`), Map imported types (`manage.mapTypes`); Type packs (`manage.typePacks`) la limită | Project settings → Naming and rules / Export and mapping |
| **Manage → Documents** (3 din 12) | Project information… (`manage.projectInfo`), Rules… (`manage.rules`), Classifications… (`manage.classifications`) | Project settings → Project / Naming and rules |
| **Manage → Issue** (1) | Project folder (`manage.projectFolder`) | Project settings → Naming and rules |
| **Manage → Phases** | Phases (`phases.manage`) | Project settings → Project |
| **View → Render** (3) | Display quality (`view.displayQuality`), Render settings (`view.renderSettings`), Sun and shadows (`view.sun`) | Preferences → Appearance (primele două) și Project settings → Project (Sun); butonul Render rămâne |
| **View → Graphics** (comutatoare) | Grid (`view.grid`), Drafts in 3D (`view.drafts3d`), DXF in 3D (`view.dxf3d`), Zoom to cursor (`view.zoomToCursor`), Orbit around selection (`view.orbitSelection`), Drag to move in 3D (`view.dragMove3d`), Drill into assemblies (`view.drillSelect`), Drawing methods palette (`view.methodPalette`) | Preferences → Mouse and navigation / Drawing; pot rămâne ca comutator în bara de stare sau în meniu |
| **View → Panels** (6) | `view.panels.default`, `.swapped`, `.bothLeft`, `.bothRight`, `.floatBrowser`, `.floatProps` | un singur control „Panel sides” în Preferences → Interface |
| **View → Interface** (5) | Interface… (`app.interface`), Preferences… (`app.preferences`), Keyboard shortcuts… (`app.shortcuts`), Quick tools… (`app.quickTools`), Customize My tools… (`app.myTools`) | un meniu Preferences; sunt deja și în Commands… |
| **Annotate → Dimension / Datum** | Temporary dimensions… (`drafting.tempDimensions`, dublura din Manage), Dimension rules… (`drafting.dimensionRules`), Axis styles… (`drafting.axisStyles`), New levels… (`drafting.newLevels`) | primele trei → Project settings → Drafting standards; New levels e o acțiune |
| **Draft → Layers** | Layers (`drafting.layers`) | dublura filei Layers: o singură fereastră |
| **Rebar → Schedule** | Rebar settings (`rebar.settings`) | Project settings → Disciplines |
| **Construction** (cost, planning) | Calendar… (`planning.calendar`), Price lists… (`cost.prices`), Map articles… (`cost.map`) | Project settings → Disciplines (opțional: sunt și lucru de zi cu zi) |

**Riscuri (ghid și scene).** Pagini care numesc ferestrele (căutat în `docs/user`, fără traduceri): *Preferences* (14 pagini: getting-started, interface, drafting, walls, views, floors-roofs, profiles, python, sharing, site, material-graphics, files, archicad, roof-panels), *Drafting standards* (13: interface, drafting, views, schedules, rooms, stairs, doors-windows, floors-roofs, mep, extensions, site, material-graphics, getting-started), *Interface…* (getting-started, interface), *Display quality* (render, views, materials, site, import-export, send-to-renderer), *Temporary dimensions* (drafting, walls, structure, doors-windows, interface), *Sun and shadows* (render, views, doors-windows, send-to-renderer), *Manage → Location* (9), *View settings* (12), *Object styles* (6), *View styles* (7), *Cut order* (6), *Project information* (7), *Rules…* (4). Traducerile din `docs/user/ro` și celelalte limbi urmează aceleași pagini.

Scene care se sprijină pe locul unei setări (de reluat cu `--only` la fiecare mutare):

- Pagini ale Preferences, cu `data-field=prefs-<pagină>` (id-urile paginilor sunt `general`, `grid`, `coords`, `display`, `colours`, `profiles`, `libraries`, `python`, `sharing`, deci **a le redenumi strică scenele**): `preferences`, `themes`, `profile-standards`, `sharing-lan`, `python-console`, `libraries-firm`, `colour-swatches`, `matgfx-patterns`.
- `manage.standards` / fila Drafting standards: `standards`, `standards-imperial`, `views-elevation-marker`, `buildup-tag`, `dimension-opening-height`, `dimension-extension-lines`, `marker-symbols`, `line-types`, `line-types-complex`, `tag-rules`, `tag-bubble-markers`.
- Display quality (prin `displayQuality` în scenă): `views`, `views-xray`, `views-sun-cascades`; Sun: `views-realistic`, `sky-landscape`.
- Location: `site`, `level-datums`; Project information: `title-blocks`, `documents`.
- Alte `manage.*`: `mark-rules`, `dxf-standards-dialog`, `class-layers`, `import-types`, `profiles`, `wall-sweeps`, `mep-voids`, `clash`, `rules*`, `classifications`, `finishes-by-view`, `matgfx-views`, `matgfx-sets-patterns`.
- Interface: `interface`, `ribbon-dock`, `interface-style`, `my-tools`, `python-tools`; comutatoare View: `views`, `drill-select`, `dxf-3d`; View settings: `floor-plan-hatch`, `views-crop`.
- Scenele pornesc uneltele prin `findTool(id)` + `activate` (nu clic pe panglică), deci scoaterea unui buton din panglică, cu id-ul păstrat, **nu le strică**; le strică mutarea câmpurilor din Preferences (`prefs-*`), a testid-urilor din ferestre și schimbarea textelor căutate.

## 6. Ordinea propusă pentru T3 (pași mici, fiecare cu ghid EN și RO și scene reluate)

Regula comună: nimic nu dispare; la locul vechi rămâne o notă „s-a mutat în …” cu un buton care deschide locul nou; id-urile uneltelor și `data-field` rămân.

0. **(făcut, decizia 2540)** **Etichete de depozit** (fără mutări). În subsolul fiecărei ferestre, o frază: „Kept on this computer” sau „Kept in this project”; Preferences își corectează subsolul pe pagini (Diagram colours, Coordinates → points). Display quality: două secțiuni cu fraza fiecăreia. E cel mai ieftin pas și deschide discuția.
1. **(făcut, 2541)** **Preferences, regrupat** (fără schimbare de depozit): General se împarte în *Language and new projects*, *Interface*, *Mouse and navigation*, *Keyboard and commands*, *Advanced*; Display și Grid and snaps se regrupează în *Appearance*, *Mouse and navigation*, *Drawing*. Se păstrează `data-field` vechi (alias) ca scenele să meargă, sau se retaie scenele în același PR. Câmpurile care azi sunt doar în bară primesc o listă (Dynamic input, CEN, CNSTR). O căutare în fereastră.
2. **(făcut, 2542; Layers: două ferestre legate, nu una, pentru că nu au aceleași câmpuri)** **Dublurile din panglică și din ferestre**: o singură fereastră Temporary dimensions; Draft → Layers și fila Layers deschid aceeași fereastră; View settings (3D) își pierde cele cinci comutatoare ale computerului (rămân în Preferences și în View); View → Panels devine un singur control. Note la locurile vechi.
3. **(făcut, 2543)** **Project settings ca index** (o fereastră nouă, fără stocare nouă): lista din stânga cu cele 6 grupuri ale lui ravk, fiecare deschizând ferestrele existente (Drafting standards, Object styles, Hatch patterns…) în același cadru; căutare. Manage → Settings primește un singur buton „Project settings”; celelalte rămân în Commands…, cu nota „s-a mutat”.
4. **Proiectul își ia ce era pe computer pe nedrept**: Diagram colours și Show points ies din Preferences (nota rămâne); Display quality se desparte în *Appearance* (computer) și *Precision* (proiect). Sun and shadows în Project → Project.
   - **4a (făcut, decizia 2591)**: culoarea și opacitatea underlay-ului și nordul adevărat în sus sunt ale vederii planului (`underlayStyle`, `trueNorth`; comenzile `view.setUnderlayStyle` și `view.setTrueNorth`, un pas de anulare fiecare). Fără `IProjectUpgrade`: lipsa înseamnă gri 32 % și nordul proiectului. Ce ținea browserul se citește ca rezervă cât vederea nu are valoare și intră în vedere la prima schimbare; cheile vechi nu se mai scriu.
   - **4b (făcut, deciziile 2630–2633)**: soarele e al vederii 3D (`sun` {on, date, hour}; `view.setSun`), cu ziua și ora implicite ale proiectului (`sunDefaults`; `project.setSunDefaults`, fereastra Sun defaults la Project settings → Project); lipsa înseamnă azi la 14:00, soarele oprit, ca înainte (când starea panoului trăia doar în sesiune). Presetarea de randare (mărime, fișier, adâncimea câmpului, expunere, balans de alb) e a vederii 3D (`renderPreset`; `view.setRenderPreset`); „Done after” și Denoise rămân pe computer (`lapin.render.settings`), iar câmpurile de presetare vechi de acolo se citesc ca rezervă cât vederea n-are presetare și intră în vedere la prima schimbare. {3D} le ține în `view3d` al proiectului. Precision e o fereastră a ei, Display precision (`manage.displayPrecision`, Project settings → Project), iar Display quality păstrează doar ce e al computerului, cu o notă și un buton către ea. Fără `IProjectUpgrade`.
   - Rămân din pasul 4: Diagram colours și Show points ies din Preferences.
5. **Grupurile mici din Manage** (Files, Documents, Issue, Phases, Disciplines) se mută în grupurile Project settings; panglica Manage se golește treptat (id-urile rămân).
6. **Liniile și marcajele**: Object styles, Line types, Layers, markerele și Frame lines într-un singur grup „Lines and markers” sub Drafting standards (aici e unirea cu T2, cadrul de dialog).
7. Ghidul: paginile `interface`, `drafting`, `getting-started` sunt reașezate o dată, la sfârșit; celelalte (≈20) își primesc corecturile de nume cu fiecare pas.

Estimare de risc: pașii 0–2 sunt mici și independenți; 3 e prima fereastră nouă; 4 e singurul care schimbă ce vede un utilizator existent (Diagram colours mută); 5–6 sunt lungi dar mecanici.

## 7. Întrebări pentru utilizator (răspunsuri 10.12.2026, decizia 2544)

1. **Project settings = fereastră modală.** *Răspuns: modală. Făcut (pasul 3).*
2. **View → Interface…** *Fără răspuns: rămâne fereastră separată, legată din Preferences → Interface.*
3. **Display quality.** *Răspuns: Precision trece la proiect; randarea, rezoluția și efectele rămân pe computer. Făcut (pasul 4b, decizia 2633): fereastra Display precision, la Project settings → Project; Display quality are în locul ei o notă și un buton.*
4. **Diagram colours.** *Fără răspuns: rămân ale proiectului, în Preferences → Appearance, marcate „Saved in the project”.*
5. **Underlay colour/opacity și nordul adevărat în sus.** *Răspuns: se salvează în vedere. Făcut (pasul 4a, decizia 2591); `IProjectUpgrade` n-a fost nevoie, lipsa valorii înseamnă implicitul.*
6. **Temporary dimensions.** *Fără răspuns: rămân preferință pe utilizator; eticheta spune „Kept on this computer”.*
7. **Comutatoarele View → Graphics.** *Fără răspuns: rămân în panglică.*
8. **Sun and shadows și Render settings.** *Răspuns: soarele pe vedere 3D (ca Revit și ArchiCAD), cu loc și dată implicite la Project settings → Project; Render settings: presetare de randare ținută cu vederea, calitatea dependentă de hardware pe computer. Făcut (pasul 4b, deciziile 2630–2632).*
9. **Biblioteci pe computer.** *Răspuns: sunt setări. Căile în Preferences → Libraries and sharing, ce e încărcat în proiect la Project settings → Materials and profiles (Symbols, Title blocks, Document templates listate acolo).*
10. **Calendar, Price lists, Rebar settings.** *Răspuns: grupul Disciplines. Făcut.*
11. **„Drawing language”.** *Răspuns: „Project language (drawings)”. Făcut (eticheta, toate limbile, ghidul; id-ul neschimbat).*
12. **Lista pe forum.** *Răspuns: o postează coordonatorul.*

## 8. Ce nu s-a verificat

- Dacă `UCS` și `Rebar settings` sunt salvate în proiect (citite doar după nume și comentarii). `Sun and shadows` nu era salvat nicăieri (doar în sesiune) până la decizia 2630.
- Cheia `firmFolders` și rolul exact al cheilor `lapin.layerMap`, `lapin.anchors`, `lapin.tableMappings`, `lapin.piles` în afara a ce spun comentariile.
- Că `useCad` nu se salvează nicăieri (am căutat cheile `lapin.*`, n-am găsit una a lui).
- Traducerile ferestrelor în celelalte 17 limbi (`ui/src/i18n`) și textul paginilor traduse din ghid.
- Comportarea în aplicația pornită.
