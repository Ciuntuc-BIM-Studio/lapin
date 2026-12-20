# Inventar idei de funcții și tool-uri neimplementate — Lapin

> [!NOTE]
> **Actualizat:** 19.12.2026 (și cu ce a luat sesiunea din 17–19.12.2026: rândul din rezumatul de la final), verificat punct cu punct față de `origin/main` (`7892c1677`); lotul 1 din 19.12.2026 (`0380ac547`: decizii 3930, 3935, 3940, 3945, 3950) e trecut mai jos: `docs/decisions-pending.md` (DP, până la decizia 3914), `docs/history.md`, planurile `docs/plan-*.md`, `docs/todo.md` și codul din `ui/src` și `engine/src`.
> **Cum se citește:** punctele **gata până la capăt** au fost mutate în secțiunea A. La cele **parțiale**, textul spune acum doar **ce a rămas** (ce e construit e între paranteze, cu decizia). Cele **negăsite** au rămas neschimbate.
> **Rezervă:** la câteva puncte marcate „negăsit”, verdictul înseamnă „nu am găsit nicio decizie, doc sau cod”, nu o dovadă că lipsește.
> **Surse originale:** Forum (`forum.lapinbim.com`), In-App Feedback (`reports.sh`), GitHub Issues (`Ciuntuc-BIM-Studio/lapin`), note locale (`.local/idei-amanate.md`, `.local/triage-2026-12-16.md`, `docs/todo.md`, `docs/plan-*.md`).
> **Exclus:** modulele premium/private (`lapin-platform`, `lapin-urban`, `lapin-mep`, `lapin-rail`, `lapin-planning`) și bug-urile pure.

---

## În lucru acum: nu le lua

> [!WARNING]
> Lista e folosită de mai mulți agenți în paralel (Claude Code, Antigravity). Înainte să iei un punct, citește tabelul de mai jos pe `origin/main`; când iei unul, adaugă-l aici într-un commit separat împins pe main, înainte de a începe lucrul, iar când e gata, scoate-l de aici și mută-l în secțiunea A sau la punctul lui.

| Punct | Cine lucrează | De când | Ramură / PR |
|---|---|---|---|
| *(nimic acum)* | | | |

---

## A. Implementate până la capăt (scoase din listă)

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
| Eurocoduri S4 (EN 1992/1993/1995, anexe naționale ca profile, grad de utilizare) `[GH #26, #120]` | DP 742, 745, 974, 1064 |
| Grosime izolație pe trasee MEP `[App #284]` | DP 3710 |
| Platformă pe teren: selecție prioritară + volume cut/fill `[App #306]` | DP 3350, 84, 726 |
| Analiză energetică (export gbXML / EnergyPlus IDF) `[Forum #32]` | DP 1440–1441 (funcție de bază, nu extensie) |
| Linked DXF ca obiect selectabil `[App #274]` | DP 3725 |
| Documente de referință în CDE + MCP pe Atrium Server | DP 878 (R1–R7, R6b) |
| MCP bridge pentru modele locale mici (S0–S5) `[Amânate #43]` | DP 2743 |
| Notebook Python partea 2 (etapele 1–8) `[Amânate #63]` | DP 3500–3507, 3513 |
| Copy / Paste între proiecte, S1–S3 `[Amânate #16]` `[Forum #435]` | DP 3940 (`clip.copy` / `clip.paste`, Ctrl+C / V / Shift+V; rămân: geometria reală pe cursor pentru un clip din altă fereastră, grupurile ca componente) |
| Meniu nativ macOS `[Forum #573]` | DP 3945 (construit și testat prin `cargo check` și teste; **neîncercat într-o fereastră reală**, vezi mai jos); DP 3958: dacă bara nu se poate instala, preferința se oprește și utilizatorul e anunțat (ideea din PR #268, închis în favoarea lui 3945, sesiunea din 19.12.2026) |
| MCP batch într-un singur Undo `[App #356]` | DP 4082, PR #271 (`lapin_execute {steps, label}` → `edit.batch`) |
| Lock view între planuri, live în Split View `[Forum #561]` `[Amânate #78]` | DP 3869 și DP 4082, PR #271 (`subscribeLockSource`) |
| Trim care șterge ce nu intersectează nimic `[Forum #279]` | DP 4082, PR #271 (`deleteIfNoCrossing`, pornit implicit, `E` îl oprește) |
| Catalog de întrerupătoare și corpuri de iluminat `[Forum #563]` `[App #341]` | DP 4082, PR #271 (cap-scară, cruce, buton, spot LED, șină, panou LED, siguranță, proiector; fără senzor de mișcare, care ar fi IfcSensor) |
| Puncte de referință pe stâlpi structurali `[App #347]` | `structure/columnAnchor.ts` (ancora de inserție, 9 puncte; raportul în sine nu l-am putut lega) |

---

## B. Încercate în PR-urile #271–#279 și neintrate (19.12.2026)

> [!IMPORTANT]
> PR-urile #271, #274, #275 și #276 au fost verificate și unite pe main pe 19.12.2026 (decizii 4082–4085). Ce e mai jos **nu** a intrat: codul lor fie dubla ce era deja pe main, fie salva date pe care nu le citea nimic, fie mergea împotriva planului funcției. Punctele rămân deschise în secțiunile de mai jos; aici e de ce n-au intrat și ce trebuie pentru a le face cum trebuie. Înainte să reiei unul: citește planul numit, caută pe main dacă există deja ceva și leagă funcția de motor, de interfață, de IFC și de desene până la capăt.

| Idee | PR | De ce n-a intrat | Cum trebuie făcută |
|---|---|---|---|
| Grupuri imbricate (ierarhie) | #271 | `group.setParent` salva un `parentId` pe care nimic nu-l folosea (selecție, mutare, export), rămânea agățat când părintele era șters; `docs/groups.md` spune că grupurile nu se imbrică | Grup inclus în grup ca în IFC (IfcRelAssignsToGroup), cu selecție, mutare, degrupare și export împreună; întâi decizia utilizatorului |
| Linii de siluetă S2 și porturi MEP deschise pe vedere | #271 | `silhouetteLines` / `silhouetteWeight` / `mepOpenPorts` în stilurile de vedere: nimic nu desena după ele, `view.setStyle` arunca la o grosime numerică | `docs/plan-silhouette-lines.md` S2 (`silhouettes`, cu rol de linie și strat DXF); marcajele de capete deschise prin același stil |
| Senzor de mișcare | #271 | Era un întrerupător (`IfcSwitchingDevice`) desenat ca spot | Rol de senzor `IfcSensor` MOVEMENTSENSOR care poate comanda luminile |
| Scope boxes (axe și niveluri limitate la o cutie) | #274 | `scopeBoxId` nu era citit de nimic; axele stau în IfcGrid, nu sunt entități; lipseau offseturile pe laturi | `docs/plan-modelling-workflow-421.md` §5b |
| Vederi înghețate | #274 | Flagul era salvat, dar vederea urma tot modelul | O vedere care își păstrează desenul la o revizie, cu „Actualizează” |
| Picking BVH | #274 | Nelegat de nimic; picking-ul după cutii ar schimba ce se alege | Doar ca accelerare a picking-ului pe piesele reale, cu teste că alege același lucru |
| Vopsea pe o față oarecare | #274 | Fețele erau numite după indexul din B-rep, deci finisajul sărea pe altă față după o editare; schimba ElementParts, PlaneHosts și cofrajele pentru toate clasele | `docs/plan-face-finishes.md` §4: fiecare modul își numește fețele |
| Descriptorii Properties pentru placă, ușă, acoperiș | #274 | Layouturile n-aveau rânduri proprii: tipul, grosimea, lățimea, panta ar fi dispărut din panou | `docs/plan-properties-descriptors.md` pasul 4, cu rânduri reale, câte o clasă |
| Pre-plasare și pachete de workspace | #274 | `prePlacement.ts`, `workspacePack.ts` nelegate de nimic | De reluat de la cerință |
| Butoane pentru Blender LiveSync, elevații libere, presetări de planșă | #274 | Intrate doar în motor (Python/MCP) | **Construite toate:** „Send to Blender…” și presetările de planșă (DP 4089); elevația liberă (DP 4090): View → Free elevation, desenată în plan ca o secțiune, marcajul pe linia desenată; Direction în Properties (nord, sud, est, vest sau Custom cu unghiul) |
| Aliniere de fețe 3D, blocare plan de lucru, distanța de îmbinare, AISC H1 | #275 | Existau deja pe main (`element.align` 4040, `arrowLock3`, `joinCapture` 1076, `AiscDesign` 1179) | Nimic de făcut; A3 (blocare pe o față numită) rămâne în §2 |
| Umpluturi 3D (`LapinFill3D`) | #275 | Entități pe care nimic nu le desena, exporta sau punea pe planșe | Decizia 3223 |
| Previzualizare helix pentru matrice | #275 | Interogare pe care n-o apela nimic | Legată de matricele existente |
| Găzduire unitară (host.attach) și EQ | #275 | `hostId` salvat, dar nimic nu urma gazda, nu se elibera la ștergere, nu ieșea în IFC; EQ dubla Align and distribute (1270) și muta doar în plan | `docs/plan-hosting.md` H1/H2: cheia `host` și serviciul `IHosts` cu urmăritori |
| Modele de perete cortină (hexagon etc.) | #275 | Interogare nefolosită; panourile hexagonale ieșeau tăiate strâmb la margini | `docs/plan-curtain-unified.md` U7: generatorul în `Lapin.Geometry`, comun cu domurile, cu piese reale de cortină |
| Celule Shell | #275 | Nefolosite de Shell | Decizia 3831: `Shell/ShellArrangement.cs`, cu id-urile păstrate |
| Stâlpi ACI, etapa 2 | #275 | Interacțiune P–M în linie dreaptă, în afara calculului de dimensionare | `docs/plan-aci-aisc.md` etapa 2: compatibilitatea deformațiilor, biaxial, zvelteță, etrieri |
| Limite naționale (U, foc) RO, SE, PL, IN, TH | #275 | Valori scrise în cod, fără surse, nemarcate orientativ, needitabile, nefolosite de vreo verificare (RO perete U 0,56 e valoarea veche din C107) | `docs/plan-national-packs.md` N4/N5: secțiuni de pachet de reguli cu valori introduse de utilizator |
| Interfață pentru Glaser lunar: **construită** (DP 4090) | #275 | Metoda e în motor (`thermal.condensationMonthly`, 4083), fără loc pentru clima lunară | Clima lunară în Thermal settings și un bloc lunar în secțiunea Thermal; pagină în ghid. **Făcut**: clima lunară a proiectului (12 luni, valorile utilizatorului, lipire din tabel), blocul lunar cu acumularea pe interfețe, maximul și luna lui, uscarea în an, mucegaiul și graficul; ghidul (walls.md) |
| Variante de design: comparare și acceptare | #276 | Modulul `options` are deja O1–O3 (4020–4023); PR-ul adăuga un al doilea `DesignOptions.cs`, care nu compila | `docs/plan-design-options.md` O4 și O6: versiune salvată înainte de acceptare, ștergere prin `element.delete`, dialogul, ghidul |
| Section box cu limite tastate | #276 | „Fit to selection” exista deja; cutia PR-ului nu era forma pe care o citește vederea 3D | Un formular în interfață care scrie prin `view.setSectionBox` |
| Mai multe parcele | #276 | Lista `parcels[]` nu era citită de nimic; pe main parcela ține de teren | De reluat după `docs/site-plans.md`, `docs/spec-site.md` |
| Coordonate absolute și relative ale sitului | #276 | Un al doilea punct de survey lângă `project.location`, care putea să nu coincidă; `project.geo` convertește deja | Nimic de făcut decât dacă apare o cerință nouă |
| Intersecții de alei J2–J3 | #276 | Doar sume de lungimi și arii, fără corp 3D | `docs/plan-modelling-workflow-421.md`: aleea secundară oprită, borduri și rigole, terenul tăiat |
| Reguli LOD (oțel ca linie, simboluri de sit) | #276 | `view.lodDisplay` dădea etichete nefolosite, în afara `VisibilityGraphics` | Prin rezolvatorul unic `VisibilityGraphics` |
| BOS cu Brotli în versiunea web | #276 | Hook-ul nu era setat niciodată și era sincron, iar `DecompressionStream` e asincron | Citire asincronă sau un decodor Brotli al lui Lapin după RFC 7932; are nevoie de workload-ul wasm-tools |
| Primitive SubD în piese (`primitive: sphere \| torus \| tube`) | #279 | Mărimea dată era a cuștii, nu a suprafeței netezite (o „sferă” de rază 0,5 ieșea mai mică); cușca nu era salvată, deci `subdEdit` și `addPartSubD` nu o puteau edita; „sfera” era de fapt un cub netezit | Mărimea dată să fie a suprafeței netede; cușca generată salvată în corp și editabilă prin `addPartSubD` / `subdEdit`; o sferă adevărată (cușcă de sferă, nu cub) |
| `taperToApex` (extrudare cu înclinare până la vârf) | #279 | Când laturile se întâlneau, inelul era micșorat la 0,5 % în jurul mijlocului, la adâncimea dată, nu la vârful real | Să se închidă într-un vârf sau o coamă adevărată (pentru un dreptunghi), la înălțimea pe care o dă unghiul, cu volumul piramidei |
| Ordinea în Project Browser, promptul de comandă, atașamente la rapoarte | #276 | Importate doar de testele lor; ordinea era în localStorage, nu în proiect; serverul de rapoarte primește o captură de max. 4 MB | Ordinea salvată în proiect; atașamente multiple după ce serverul de rapoarte își mărește limita |

---

## 1. Interfață (UI/UX), Navigare & Workspace

- **Reordonare drag-and-drop în Project Browser** — ordine manuală pentru vederi, layout-uri și planșe. Negăsit (drag există doar în My tools, harta DXF și ProjectMap). `[Forum #574]` `[App #268]`
- **Secțiuni de familii pliabile** în panouri. Parțial: DP 3112 pliază grupurile doar în dialogul Furniture types, iar DialogFrame (DP 2550) are grupuri pliabile. **Rămân** celelalte panouri și dialoguri de tip. `[App #293]`
- **Workspace-uri / pachete de UI partajabile** — parțial: workspace-uri (DP 243, 367) și bara plutitoare cu separatoare, grupuri și tab-uri (DP 3719). **Rămân** mai multe bare cu nume, culori, nume per tool, export/import de pachet UI și partajarea configurațiilor de ribbon, palete și panouri. `[Forum #539, #454, #67]`
- **Properties panel pe descriptori — etapele rămase** — construit doar pasii 1–2 (pereți, tabel de straturi, registru JSON; DP 3881). **Rămân** celelalte clase, tab „My properties”, tab IFC, catalog unic `propertyId` partajat cu Python/JSON, retragerea „Compact Properties”. `[Forum #571]` `[plan-properties-descriptors.md]`
- **Bară contextuală dinamică (stil BricsCAD Quad)** — construit: `app.quad`, `Shift+F12`, click-dreapta opțional, furnizori (DP 3151); niveluri la hover, editor Quad (Preferences → Quad), seturi pe clasă după un tabel și învățare pe utilizator, ambele opționale și oprite implicit (DP 3950, 19.12.2026). Quad pe planșe și desene (vedere așezată, planșă și cartuș, text, cotă, formă desenată) și seturile editorului alese „pentru mine” sau „în proiect” (`project.setQuadSettings`) — construite (DP 4180–4181, 20.12.2026). **Rămân** editorul care listează comenzile celorlalte clase abia după ce Quad-ul a fost deschis o dată pe ele, catalogul de comenzi al motorului ca sursă. `[App #296]` `[Amânate #21]`
- **Aceeași bară de control în toate vederile** — etapa 1 construită (DP 3873). Tragerea cubului și săgețile de 90° construite (PR #274, DP 4084). **Rămân** ordinea fixă, lista de stiluri, separarea aspectului vederii de nivelurile de performanță. `[Forum #551]` `[Amânate #82]`
- **Unificarea prompt-urilor, input-ului și istoricului de comenzi** în toate tool-urile. Negăsit (există doar istoricul de prompt pe F2, DP 1591). `[Forum #498]` `[App #247]`
- **Proprietăți complete ale elementului înainte de plasare** (acum doar tipul, la perete/plafon). Negăsit. `[App #331]`
- **Opțiuni ZOOM** — construite `All`, `Scale`, `Left`, `Right`, `Dynamic`, `Entity` (DP 3682). **Rămâne** `Cut` (scos din domeniu). `[App #277]`
- **Gizmo mai bun de rotație a vederii** (pe lângă View Cube). Parțial: cubul se trage pentru orbită și are săgeți de 90° (PR #274, DP 4084). **Rămâne** un gizmo de rotație separat de cub, dacă mai e dorit. `[App #278]` `[Forum #469]`
- **Group Manager extins** — construit: afișare per vedere, tab Groups, linked DXF în aceeași listă (DP 3725). **Rămân** grupurile imbricate (ierarhie) și underlays. `[App #269]`
- **Layer Visibility Tool interactiv** — construit `LAYERVIS` cu hover și Invisible/Locked/Visible (DP 3717); butoane de layer în bara de stare (DP 2530). `Greyed` construit (DP 4082, PR #271: semiton, blocat, coloană în Draft → Layers). **Rămân** straturile Xref/blocuri. `[App #326, #343, #350]`
- **Suport 3D Mouse (SpaceMouse)** — doar S0 (notă în ghid, DP 870). S1 WebHID și hook-urile de navigare din SDK 1.6 vin prin **PR #269 (MariusFal)**: **construit**: PR #269 de MariusFal, îmbinat la 19.12.2026 (decizii 3990–3992). Merge doar unde există WebHID (Chromium: ediția web, probabil Windows); nu în aplicația desktop pe macOS și Linux. `[Forum #520, #261]` `[Amânate #14]`

---

## 2. Modelare 3D, Studio, Gizmo & Flux de lucru (BIM + Freeform)

- **Strat unic de modelare (Unified Modelling)** — U1–U7 construite (DP 3813, 3822, 3880, 3901, 3917, 3955, 3982; **U7 făcut în sesiunea din 19.12.2026**: Save as part / Explode part, `studio.partFromSelection`, `studio.explodePart`, corpuri fixe din triunghiuri). **Rămân** U8, resturile U6 din §16 al planului (Make driving pe segmente de șir, curățarea EQ la ștergerea șirului, Roles pe bara comună, Alt pe forme întregi, `make_driving` în Python) și resturile U7 din §17 (axele piesei din planul de lucru activ, câmp de adâncime în dialog, cota numită `W = …` făcută parametru, explodarea unei piese oglindite doar în solide-corp, sweep/loft păstrate ca rețetă, `part.from_selection` în Python). `[Forum #548, #506]` `[Amânate #50]`
- ~~**Align to faces în 3D — A3**~~ — **construit** 20.12.2026 (DP 4150–4151): blocarea pe o față numită (elementul urmează latura peretelui, fața de sus a plăcii), Ctrl/Shift pentru mai multe, fața unei plase luminată întreagă; A1–A2 erau DP 4040–4041 (`plan-modelling-workflow-421.md` §4). `[Forum #421]` `[Amânate #17]`
- **Planuri de lucru: blocare plan vertical cu ← / →**. Lăsat la „stage P” (DP 1082), neatins de U2/U3. `[Forum #362]` `[Amânate #20]`
- **Manipulator Universal (Gizmo 3D extins)** — construit: mutare, rotație pe verticală, scalare și rotație pe solide Studio, World/Local/Plane (DP 3726). **Rămân** inelele-sfert de cerc, `Mirror`, rotație/scalare liberă pentru elemente native. `[Forum #570, #541]` `[App #322]`
- **Modelare directă 3D + BIM hibrid** — construit: push/pull, regiuni, selecție de față (DP 3220–3222), clasificare și conversie (DP 1193, 1400–1402). **Rămân** fill-urile în 3D (DP 3223) și editarea liberă după conversia în element BIM (doar parțială). `[Forum #569]` `[App #232, #297, #324]`
- **Suprafețe liber formate: SubD și NURBS** — construit: SubD F1a–F1c și kernel B-spline/NURBS F2a (DP 780, 781). **Rămân** etapele următoare (F1e suprafață de teren, fit pe scanare, arbore de construcție). `[App #324]` `[Amânate #72]` `[plan-studio-freeform.md]`
- **Studio parametric P2, P4, STEP / FreeCAD** — P0, P1, P3 și C0–C3 construite (DP 520, 633). **Rămân** P2 (legături la model, familii adaptive), P4 (părți imbricate în părți) și X1–X4 (interop STEP / FreeCAD). `[Amânate #54]` `[plan-studio-parametric.md]`
- **Domuri Studio — etapele 2+** (doar etapa 1, DP 1138). `[Amânate #55]` `[plan-studio-domes.md]`
- **Array în 3D** — doar etapa 1 (DP 1176–1178). **Rămân** căi în spațiu, helix, gizmo de editare 3D, grip-uri de array. `[Amânate #56]` `[plan-array-sweep-3d.md]`
- **Parts Editor: selecție sub-părți** — construit: un corp se alege în 3D (DP 3705). **Rămâne** alegerea în plan/secțiune 2D (cere chei din motor). `[App #327]`
- **Fill-uri / hașuri 2D în 3D** — „descris, nu construit” (DP 3223). `[Amânate #57]` `[plan-direct-3d-modelling.md]`
- **Profile Manager unic — etapele P2–P7** — construite P1 (DP 3721) și profil custom pentru plintă (parte din P4, DP 3722). **Rămân** P2 profile parametrice, P3 balustrade și cornișe de plafon, P5 tâmplărie și pereți cortină, P6, P7. `[Forum #529, #528]` `[Amânate #33]` `[plan-profile-manager.md]`
- **Hosting unitar (`IHosts`), host-aware snaps, Align & Distribute (EQ), categoria Host** — doar propus (DP 1662). EQ există doar pe lanțuri de cote (DP 3715). `[Forum #413]` `[App #321]` `[Amânate #46]` `[plan-hosting.md]`
- **Opțiuni de proiectare (Design Options)** — O1–O6 construite (DP 4020–4023, 19.12.2026; DP 4114–4117, 20.12.2026): modulul `options`, vederi, îmbinări/încăperi/interferențe separate, interfața, extrase pe variante și Compară variantele, IFC doar principalele sau toate variantele ca IfcGroup (citite înapoi), acceptarea (ștergerea setului acceptă principala), etichetele variantelor ascunse. Rămân O7 (legături, componente, Python/grafuri, urban) și, din O2, îmbinarea per vedere și booleenele Studio/golurile MEP. `[Forum #422]` `[Amânate #51]` `[plan-design-options.md]`
- **Section Box — precizie și îmbunătățiri de flux**. Negăsit (doar corecturi apropiate, DP 3904 și 1059). `[App #335]`
- **Snap overrides** — construit în plan, secțiune, elevație și desen: `TT`, `FROM`, `M2P`, `.X`/`.Y` (DP 3702); From merge și pentru comenzi, nu doar pentru tool-uri (DP 3887, **făcut în sesiunea din 18–19.12.2026**, topicul 538). **Rămâne** suportul în 3D. `[Forum #154, #538]`
- **Actualizarea elementelor în fundal** (fără blocarea UI) — construit doar mesajul care numește operația și elimină repetările (DP 838). **Rămâne** actualizarea care nu blochează. `[App #348, #187]`

---

## 3. Arhitectură (Pereți, Cortină, Tâmplărie, Plafoane, Acoperișuri, Scări, Anvelopă)

### Pereți
- **Grosime variabilă pe lungime (L3) și perete cu 4 colțuri (L3g)** — L3a–L3e construite (DP 1480–1482). **Rămân** L3f (pereți din releveu), L3g (`faceEnds`, tăieturi libere de capăt), L3h (Archicad); `faceEnds` apare doar în documente. `[Amânate #45]` `[plan-tapered-walls.md]`
- **Îmbinări complexe de pereți** — pereți de grosimi diferite cap la cap (treaptă în fațadă), nod de trei capete, deschidere simplă cu închidere de tip: „propus, neconstruit” (`plan-wall-joins-near-corners.md` §3; DP 2725 a rezolvat doar colțurile apropiate ca T). `[Amânate #26]`
- **Stratul unui perete peste fețele lui** — etapa 1 construită (DP 3868, doar pozitiv). **Rămân** îmbinările la colțuri, cantitățile, hașurile. `[Forum #508]` `[Amânate #15]`
- **Faze diferite (Existent / Nou) pe straturi ale aceluiași tip de perete**. Negăsit. `[Forum #194]`
- **Parametru reglabil pentru distanța de auto-join la pereți**. Negăsit. `[Forum #213]`
- **Goluri de ventilație și claustra (Vents & breeze blocks)** — configurator dedicat, arie liberă de ventilare, extrase și IFC. Încă în `docs/todo.md`.
- **Goluri în pereți curbi** — construit: un gol cu formă taie propriul contur și are previzualizare (DP 3600, 3712). **Rămân** finisajul glafurilor pe pereți curbi și în plan, păstrarea capului ascuțit și a etichetelor la conversia ușă/fereastră → gol. `[docs/todo.md]`

### Pereți cortină
- **Perete cortină unificat** — U0–U3 construite (DP 1810–1813) și sistemele de cortină pe grile orizontale/înclinate (S0–S4, S6 pe fețe). **Rămân** U4 (preseturi dus-întors cu ferestre/uși), U5 (părți imbricate), U6 (fețe Studio), U7 (plase diagrid / hex / Voronoi; diagrid există doar la domurile Studio). `[Forum #542]` `[Amânate #47]` `[plan-curtain-unified.md]` `[plan-curtain-systems.md]`
- **Deblocare panou perete cortină — etapele 2–5** — doar etapa 1 (DP 1175) și diviziunile (DP 1320–1323). **Rămân** membri ca elemente proprii, grilă live în 3D, părți în panouri, flux „generează apoi deblochează”. `[Amânate #36]` `[plan-curtain-unlock.md]`

### Uși & Ferestre
- **Tip fereastră: lățimi separate pentru traversă superioară, inferioară și montanți**. Negăsit. `[App #354]`
- **Tip fereastră: ochi fix cu cercevea proprie, adâncime configurabilă a șprosurilor**. Negăsit. `[App #357]`
- **Ferestre cu jaluzele** — S1, desene, cantități și S5 construite (DP 1569, scena `louvre-window`). **Rămân** unghiul propriu al elementului, comutatorul deschis/închis al stilului de vedere, secțiuni de lamele desenate sau din bibliotecă, formule, plasă și bare, recunoașterea ferestrelor cu jaluzele din IFC. `[Amânate #29]` `[plan-louvred-windows.md]`
- **Style Manager pentru uși și ferestre** — construit: clasificare, simboluri de plan pe LOD, dialogul Styles (DP 943, 957). **Rămân** etapele J1–J7 din `plan-joinery-components.md` (componente, unghiuri de deschidere, profile pe poziție) și reprezentări 2D/3D separate per stil. `[Forum #313]` `[Amânate #59]`
- **Fișa de tâmplărie: tipurile cu arc desenate drept dreptunghiuri** + bay windows per nivel. Încă în `docs/todo.md`.

### Plafoane, Acoperișuri, Scări, Ascensoare & Anvelopă
- **Plan de șarpantă și plan de pod** — construit: planul de acoperiș cu etichete de pantă (DP 1100, 1186–1189, 3867), subcategorii V/G (DP 3601), tăiere de acoperiș (DP 1155). **Rămân** planul de șarpantă cu etichete și cote (etapa 2, „propusă”), planul de pod tăiat sub cotă, jgheabul în jurul tăierii și pereții-obraz. `[Amânate #27, #28]` `[plan-roof-drawings.md]` `[plan-roof-cutout.md]`
- **Export IFC acoperiș: tip și parametri pe fiecare `IfcSlab (ROOF)` de pantă** — împărțirea pe pante și `IfcRoofType` pe `IfcRoof` sunt făcute (DP 889). Punctul rămâne deschis în DP 2865. `[GH #139]`
- **Scări** — construit: trepte balansate (DP 390), scară rotundă cu stâlp opțional și intrados neted (DP 3706), rampa de la etajul inferior continuu/întrerupt/halftone (DP 3714). Regulile proprii ale unei scări peste ale tipului construite în motor (DP 4082, PR #271: `architecture.updateStair {rules}`). **Rămâne** câmpul lor în Proprietăți. `[App #281, #323]` `[Forum #501]`
- **Ascensoare: actualizări de configurare/funcționalitate**. Negăsit, formulare vagă. `[App #337]`
- **Anvelopă (Shell) — etapele rămase** — construit mult din etapele 3–7 (DP 3743–3747, 3754–3756, 3770, 3785, 3811–3815, 3840–3848; cuțite cu referințe, cote temporare, Lock: DP 3848, 3878). **Rămân** celulele din aranjament planar (DP 3831), solverul de constrângeri (DP 3828, 3830), cuțite poligonale/oblice cu schițatorul (DP 3826, 3834) și S3–S7 din `plan-shell-engine.md`, amânate în DP 3848. `[Amânate #53]`
- **Clădiri din pământ — S2+** și **berm de pământ + arce rotunde de uși (B1–B5)** — doar S1 (DP 1225) și B0 (DP 1234). `[Amânate #61, #62]` `[plan-earth-buildings.md]` `[plan-earth-berm.md]`
- **Rute de evacuare — E2–E6** — doar E1 (DP 1870–1876). **Rămân** graful de rute, distanțe, fundături, legături între etaje, export IFC. `[Amânate #39]` `[plan-escape-routes.md]`
- **Balcon de colț mai flexibil**. Negăsit. `[Forum #193]`

---

## 4. Desenare 2D (Drafting), Adnotări, Cote, Text & Planșe

- **Plan Regions (R5)** — R1 (motorul) și R2 (uneltele) gata (decizia 4000), R3 (cote, etichete, selecție și snap prin desenul comun, cote de nivel și scări la secționarea regiunii) și R4 (planșe, PDF, DXF, tipărirea conturului în stilurile de vedere, duplicare cu adnotări; hașuri de pardoseală, umbre și măști pe fiecare parte; Din încăpere cu Shift-clic) gata pe `feat/b3-regions` (deciziile 4123–4127, `plan-plan-regions.md`); rămâne R5 (regiunea care urmează încăperea). `[Forum #414, #253]` `[Amânate #38]`
- **Trace & Reference** — construit (16.12): comutator Trace (Alt+T), `view.setUnderlay` cu `viewId` pentru planuri, References B1–B2. **Rămân** referințe pentru secțiuni, elevații și detalii, bara contextuală (etapa 5), B3 și B4. `[Forum #436, #270]` `[Amânate #52]` `[plan-trace-reference.md]`
- **Elevații pe direcție liberă** — trasate ca o secțiune, în orice unghi. Motorul construit: `view.addFreeElevation {start, end}` (PR #274, DP 4084). **Rămâne** unealta din interfață (trasarea liniei în plan). `[App #319]`
- **Crop poligonal pentru vederi**, cu tip de linie propriu — există crop poligonal pe viewport de planșă și pe detail callout. **Neconfirmat:** crop poligonal al unei vederi de plan sau secțiune cu tip de linie. `[Forum #402]`
- **Vederi înghețate (Frozen Views)**. Negăsit. `[App #338]`
- **Salvarea pozițiilor vederilor pe planșe** — motorul construit: preseturi de așezare (`sheet.saveLayoutPreset`, `sheet.applyLayoutPreset`, `sheet.listLayoutPresets`; PR #274, DP 4084). **Interfața e făcută** (butonul Layout din bara planșei: salvare și aplicare; DP 4089). Redenumirea și ștergerea presetărilor nu există în motor. `[Forum #211]`
- **Scope box pentru grile, capete legate, opțiunea „Z”, mâner offset etichetă, dublu-click pe text etichetă, poziții per etaj** — construit doar mutarea tuturor capetelor unei familii cu Shift-drag (DP 3860) și excluderea adnotărilor din underlay (DP 3859). `LapinScopeBox` nu există în cod. `[Forum #421, #362, #540]` `[Amânate #18, #19]`
- **Cote** — construit: lanțuri D1–D4 (DP 3565–3568, D5a–c pe `r1207/dimseg`), EQ minimal fără constrângere păstrată (DP 3715), cota de înălțime a golului sub linie (DP 338). **Rămân** cotele temporare pe pereți curbi (lungime arc + rază), restul lanțurilor (A–F după D1–D2) și textul de cotă deasupra liniei (doar parțial, DP 601, 1241). `[Forum #415, #518, #399, #229]` `[App #321]` `[Amânate #44]`
- **Cote temporare la joncțiuni** — construit: rânduri întrerupte la pereții care se întâlnesc, cu lacăt (DP 3713, 3865, 3876). **Rămân** întreruperea pe fața dinspre cameră în unghi ascuțit și decizia privind cota permanentă strict read-only. `[Forum #509]` `[Amânate #85, #87]`
- **Text bogat (Rich Text)** — T1–T4 construite (DP 2357–2362: runs, paragrafe, liste, simboluri, ștergere formatare). **Rămân** T5 (același editor în etichete, tabele, title blocks), T6 (text asociat, DP 2589), coloane, chenar per latură, fracții stivuite, tab stops, grip de rotație. `[GH #95]` `[Forum #148]` `[Amânate #32]` `[plan-rich-text.md]`
- **Fonturi SHX (single-stroke)** — etapa 4 din `plan-fonts.md` e „propusă”; nu există cititor SHX (doar `LinFile.cs`). `[Amânate #31]`
- **Connect / Trim / Extend** — construit `CONNECT` cu Combine (DP 3716); Trim și Extend cu cuvântul Boundary existau. Trim care șterge ce nu intersectează nimic construit (DP 4082, PR #271). **Rămâne** Extend extins. `[App #320]` `[Forum #279, #235]`
- **Desenare curbe extinsă** pentru toate elementele bazate pe linii — există metode cu arc pentru pereți, grinzi, fundații continue și linii de separare a încăperilor, iar `IPolylinePieces` acoperă balustrade, MEP, alei și drumuri (DP 634). Nu am verificat toate elementele. `[Forum #293]`
- **Simboluri** — construit: Edit symbol prin dublu-click / click-dreapta (DP 3110, 3695), constrângeri 2D în foaia simbolului (DP 1374), tabele care se desenează în simboluri (history 656–659). **Rămân** controalele neprintabile clicabile (`plan-backlog-general.md` §11). `[App #291]` `[Forum #145]`
- **Visibility / Graphics extins** — construit: tab-uri pentru categorii de adnotări și importate (DP 393), tab pentru nori de puncte (DP 396). **Rămân** (din `docs/todo.md`) culoare și hașură pe subcategorie, grosime de linie pe filtre, override în linkuri Custom, link ca underlay, halftone pentru imagini trasate, DXF 3D după categorii. `[Amânate #68]`
- **Area Plans** — etapele 1–2 (DP 1205) și R1, R3, R4 (DP 1570) construite; blocul cu lista de planșe e practic acoperit de schedule-ul index de planșe (DP 3320). **Rămân** R2 (suprascriere de față per perete, linie de proprietate) și sumarele automate de informații ale clădirii. `[Forum #200]` `[App #300]` `[Amânate #67]`
- **Disciplină „Coordination”** în proiect/vederi. Negăsit (există un stil de vedere „Coordination” și o coloană de disciplină la numerotarea planșelor, dar nu disciplină de proiect sau de vedere). `[Forum #273]`

---

## 5. Vizualizare, Materiale, Texturi & Randare

- **Mapare de texturi 3D** — construit (DP 3935, 19.12.2026): proiecții box, flat, cilindru, sferă prin `Lapin.Geometry.TextureProjection`, folosită de vederea 3D și de toate exporturile de mesh; proiecție implicită pe material (`textureProjection`) și mapare proprie pe element sau strat (`textureMap`: proiecție, origine, rotație; `element.setTextureMap`); fila Materials a devenit „3D appearance”; butonul cu pensulă pe fiecare strat de perete. **Rămân** „fit to layer width” din #245 (fețele 3D nu au lățime de strat; de decis dacă mai e dorit), panou pentru maparea elementelor care nu sunt pereți (comanda o acceptă), coordonatele de textură din IFC (poartă doar rotația materialului), copiile instanțiate rotite își rotesc textura odată cu ele. Rotația unui strat se adaugă la a materialului. `[GH #265, #266, #245]`
- **Un singur aspect implicit de tăiere (Cut) pentru materiale noi**. Negăsit. `[Forum #564]`
- **Afișare implicită „Entire model” în plan** pentru proiecte noi (cere aprobare; inversează decizia 500, care rămâne regula). `[App #288]`
- **Finisaje de față** — construit pictorul de finisaje (DP 573, 1122) pentru pereți, planșee, stâlpi, grinzi. **Rămân** (din `plan-face-finishes.md`): muchie curbă ca o singură față, muchii pictabile la goluri și deschideri, Paint face pentru acoperișuri, scări și solide Studio (fețe numite de module, nu după index). Vopseaua fără grosime construită: `Paint (0 mm)` (PR #274, DP 4084). `[Amânate #25]`
- **Linii de siluetă — S2–S3** — S0 și S1 construite (DP 1770, 1773). **Rămân** comutatorul și grosimea în stilul de vedere (S2) și ghidul (S3). `[Amânate #30]` `[plan-silhouette-lines.md]`
- **Billboard-uri cu bibliotecă de componente** — construit: atributul `face`, rotația 3D, dialogul, categoria Billboards, grupurile Plants și Animals (DP 3727). **Rămân** biblioteca de imagini (așteaptă decizia ta) și instanțierea prin shader (amânată). `[App #312]`
- **Punte de randare (Render Bridge)** — R1–R5 construite (DP 1009, 1090). **Rămân** scriitorul FBX într-o extensie de magazin pentru D5 (F1–F3; nu există în `lapin-extensions`) și sincronizarea live fără clic de reîncărcare. `[Amânate #75]` `[plan-render-bridge.md]`
- **Blender LiveSync** — motorul și add-on-ul construite: `project.blenderSync {folder}` și `scripts/blender-livesync/lapin_livesync.py` (PR #274, DP 4084). **Interfața e făcută**: Fișier → Export → Trimite la Blender…, dosar ținut minte pe proiect, „Keep syncing” după fiecare modificare (DP 4089). `[Forum #319]` `[Amânate #65]`
- **Instanțiere 3D (puncte rămase)** — construit: etapele 1–5 (DP 166), instanțe ascunse fără cost (DP 2160), mobilier ca copii (DP 2406–2408). glTF/USD/COLLADA cu instanțiere reală construite (Export 3D → Forme repetate, PR #274, DP 4084). **Rămân** (din `plan-instancing.md`): planul la 1M elemente (62 s), picking BVH la 1M, sacadări la rotire la 1M; barele de armătură ascunse costă încă actualizări de matrice. `[GH #202]` `[Amânate #42]`
- **LOD — puncte rămase** — oțelul ca linie în 3D, simbolurile de sit după LOD vs scară. Încă în `docs/todo.md`.

---

## 6. Structură, Analiză, Termică & Pachete Naționale

- **Verificări ACI 318-25 și AISC 360-22** — construită etapa 1 (registru de standarde, combinații ASCE 7, grinzi ACI, profile I dublu simetrice și HSS AISC; DP 1179). **Rămân** stâlpi, plăci, pereți și detalii de forfecare ACI; profile U, L, T, secțiuni compuse și zvelte, torsiune și verificări combinate AISC; etapele 2–3 din `plan-aci-aisc.md`. `[GH #190]`
- **Stâlpi și grinzi înclinate — S4–S8** — S1 construit (DP 3809–3810, 17.12.2026). **S2 construit** (DP 3980–3981, 19.12.2026): grinda pe secțiuni, fațade, planuri de referință și în 3D (`structure.addBeam` cu `viewId`), Linie de referință și Sub acoperiș în bara uneltei, `structure.beamToPlanes` (o dată, nu urmărește acoperișul), tăieturi de capăt `startCut`/`endCut` (vertical, în echer, orizontal), grip-uri pe cotele capetelor în 3D și în secțiuni, Convertește în… → Grinzi pe secțiuni și fațade, capete metalice și găuri pe grinzi înclinate. **S3 construit** (DP 4080–4081, 19.12.2026): stâlpi înclinați `lean`/`leanToward` din punctul bazei, capete orizontale sau în echer, atașate pe axa înclinată, grinzile oprite la fața lor, IFC cu axă 3D, Înclinare și Spre în bara uneltei, Convertește în… → Stâlpi pe secțiuni și fațade. **S4 și S5 construite** (DP 4160–4163, 20.12.2026): etrierii grinzilor înclinate în echer cu axa pe lungimea reală, etrierii și barele stâlpilor înclinați de-a lungul axei, cutia gazdei barelor libere înclinată; portalul analizat, verificat de mână și față de PyNite; fantoma înclinată și Vârful prin clic la unealta Stâlp. **Rămân** S6 import IFC/Archicad, S7 grinzi atașate live acoperișului și cadrul mansardei, S8 rotire în jurul axei, secțiune verticală, grinzi curbe sau cu vută înclinate; din S2: fantoma motorului la desenare, snap dedicat pe centrul stâlpului în 3D, tăieturile în bara uneltei; din S3: stâlpi înclinați cu capitel, straturi sau capete metalice. `[Forum #544]` `[Amânate #48]` `[plan-slanted-members.md]`
- **Membri din linii (ferme și cadre) — M2–M4** — doar M1 (DP 3266). `[Forum #502]` `[Amânate #49]` `[plan-members-from-lines.md]`
- **Armătură liberă 3D nativă și seturi stil AutoCAD** — construit: `FreeBars.cs` în modulul `rebar` (axă 3D, cârlige, mandrină, seturi după număr și pas, IFC4 `IfcSweptDiskSolid`; DP 1420) și `LapinRebarSet` (DP 730); din planul 928 sunt făcute S1, S4–S6 și o parte din S7. **Rămân** BF3D și restul etapelor, plus decizia limitei open vs premium. `[Forum #175, #23]` `[Amânate #58]`
- **Verificare condens interstițial (Glaser, EN ISO 13788)** — etapa 1 construită (DP 3930, 19.12.2026): interogarea `thermal.condensation` (θ, p_sat, p la fiecare interfață, planuri de condens, cantitate de condensat, f_Rsi față de minimul pentru mucegai), condiție de calcul pe tip / proiect / implicită indicativă, bloc în secțiunea Thermal cu grafic p / p_sat, valori μ indicative pe nume de material. Etapa 2, metoda lunară (EN ISO 13788 § 6), construită în motor (DP 4083, PR #275): interogarea `thermal.condensationMonthly` (12 luni date de apelant, acumulare și uscare pe interfețe). Clima lunară pe proiect și blocul lunar din interfață **construite** (DP 4090, 20.12.2026). **Rămân** sd declarat pe strat (acum bariera de vapori are nevoie de o grosime), montanții (omiși) și elementele spre pământ (doar notă). `[GH #262]`
- **Date de ansamblu — Etapa 2** — etapa 1 (pereți, DP 1670) și etapa 3 (straturi cu punți, EN ISO 6946, DP 1880–1882) construite. **Rămâne** etapa 2: date pentru plăci și acoperișuri, coloane în schedule „Type assemblies”, import IFC `Pset_*Common`, proprietățile ρ, c, μ, sd. `[GH #124]` `[Forum #411]` `[Amânate #22]` `[plan-assembly-data.md]`
- **Pachete naționale & standarde** — construit: N0–N3 (DP 869), notații P1 (DP 1381), oțeluri P2 (DP 1384), pachete stivuite P3 (DP 1380), combinații explicite P4 (DP 1382), `fyk` din oțel P6 (DP 1385), `RulePackBaseUpgrade`. **Rămân** N4 (foc), N5 (limite U), N7 (pachet suedez), pachetele India (#161), Thailanda faza 2 (#170) și Polonia, colecții în store, P5, P8 și P9 (parțial). `[GH #161, #170, #218]` `[App #339]` `[Forum #342, #261]` `[Amânate #23, #24]`

---

## 7. MEP (Instalații)

- **Tubulaturi și țevi la dimensiune reală în plan (double-line)** cu fitinguri și simboluri ISO 4067 — „rămân de făcut” (spus în DP 3710). `[App #283]`
- **Marcaje de porturi deschise** — construit: se afișează doar pentru sistemul editat, cu un comutator global (DP 3692). **Rămâne** comutatorul per vedere (ar cere o proprietate de vedere în motor). `[App #285]`
- **Dimensiune și offset pentru literele de circuit/întrerupător** — construite în motor (DP 4082, PR #271: `mep.legLetterStyle`, mm pe hârtie). **Câmpurile din Proprietăți sunt făcute** (DP 4089). `[App #267]`

---

## 8. Teren, Sit & Dezvoltare Urbană (Land Development)

- **Parcele multiple pe un singur teren** — terenul are o singură `parcel`; munca pe parcele e în planul premium urban. `[App #346]`
- **Joncțiuni de alei — J2–J3** — J1 (contur în plan, uniune și racordări) construit (DP 3877). **Rămân** J2 (suprafață și rânduri în 3D) și J3 (borduri, rigole, trotuare). `[Forum #421]` `[Amânate #86]`
- **Teren din curbe CAD plate — cazuri de margine / insule** — construit: DP 2783, 3441, 3442. Insulele netraversate de linia trasată sunt listate și lăsate nesetate, fără cotă ghicită. **Rămân** cotele din textele de lângă curbe și curbele în mai multe bucăți. `[GH #208]` `[Forum #144]`
- **Coordonate absolute și relative pentru sit** — există georeferențierea (`GeoRef`, `IfcProjectedCRS`), comutatorul punctelor de coordonate (DP 445) și snap-ul Origin pe punctul de bază/de relevare (DP 3680). **Lipsește** afișarea sau introducerea explicită a coordonatelor absolute/relative. `[Forum #295]`

---

## 9. Mobilier & Tâmplărie (Furniture Design & Woodworking)

- **Panouri rapide și inserare inteligentă de piese** — construit: corp conducător, panouri din fețe, uneltele Vertical/Horizontal/Frontal (DP 3180–3184), îmbinări la orice unghi (DP 3187), fibra pe canvas (DP 3188). **Rămân** (din `plan-studio-furniture-panels.md`): lista de îmbinări per colț, tăieturi și canale, rotația globală a fibrei, alte tipuri de corp conducător (S4), inserarea pe o față (S5), schimbarea (S6) și inserarea într-un corp conducător sau nișă (S7). `[Forum #493]` `[Amânate #35]`
- **Inserarea componentelor cu puncte de ancorare** — e S5 (și S6) din același plan; niciun cod de puncte de ancorare. `[Forum #492]`
- **Adaosuri de debitare (Part Cutting Allowances)** — negăsit. `[Forum #494]`
- **Structură de proiect și BOM pentru mobilier** — există lista de piese pentru lemn (DP 1572, 1573, 2880, 2881: fibră, lungime pe fibră, STEP pe proprietate). **Lipsesc** vederea de structură de proiect și coloanele de cant (woodworking S2). `[Forum #495]`
- **Bibliotecă de materiale pentru mobilier** (miez, acoperiri, finisaje) — cantul și finisajele pe față sunt woodworking S2, încă planificat. `[Forum #496]`
- **Creare vederi de desen prin secționarea unei vederi de bază** — negăsit. `[Forum #515]`

---

## 10. Interoperabilitate, Import/Export, Formate & Extensii

- **Podul Revit / Archicad → elemente native** — Archicad prin Tapir live, A0–A4 (DP 882, 955, 975); Revit B0–B5, B7 și acoperișuri (DP 1011–1032), în extensia locală `../lapin-revit`, nepublicată și fără cititor `.rvt` propriu (DP 1095). **Rămân** `.gsm`/`.pln` offline, pereți cortină, balustrade și scări Archicad, publicarea. Antetul `plan-bim-bridge.md` spune încă „nimic construit”. `[Forum #128, #324]` `[Amânate #69, #70]` `[plan-archicad.md]`
- **Mapping Manager reutilizabil** — „cere o specificație întâi” (`plan-heavy-order.md`, punctul 9). `[App #318]`
- **Plugin-uri de format (F1b–F4)** — F1 construit (DP 3250, tab-ul Formats). **Rămân** F2 (formate integrate listate), F3, F4, DWG prin plugin și cititorul `.vwx` (cere decizie legală/strategică). `[App #299]` `[Amânate #41, #71]` `[plan-format-plugins.md]`
- **Experiență de import pentru fișiere mari (S1–S4) și performanță (P1–P5)** — ambele planuri sunt „propuse” (DP 2702, 2723); pe main e doar corectura idle-trim (DP 2700). **Lipsesc** rezumatul importului, linia de cost și „Add more from this file…”. `[Forum #274]` `[Amânate #37, #76]` `[plan-import-experience.md]` `[plan-import-performance.md]`
- **Extensii instalate din zip — E3–E5** — E1 (DP 3551) și E2 (`Install from file…` cu insigna „Not verified”, DP 3560) construite. **Rămân** E3 (șabloane și documentație), E4 (SDK, DP 3511 încă „propus”), E5 (verificări pe platforme, notarizare/SmartScreen). `[Amânate #40]` `[plan-extension-sideload.md]`
- **Nori de puncte — puncte rămase** — toate patru încă în `docs/todo.md`: index păstrat lângă proiect, secțiuni desfășurate, export DXF cu felia de nor, snap în schițe 3D Studio.
- **Scan-to-BIM & Gaussian Splats → elemente native cu AI local** — S0–S5 (DP 1693–2356) și splats G1–G4 (DP 812–832) construite. **Rămân** G5 (export pentru browser, amânat de tine) și obiecte de bibliotecă din etichete de viziune. `[Amânate #73]` `[plan-scan-to-bim.md]` `[plan-gaussian-splats.md]`
- **BIM Open Schema (`.bos`) comprimat Brotli în web** — încă în `docs/todo.md`; `docs/bos.md` spune că un astfel de fișier e refuzat în browser.
- **BCF — compatibilitate BIMvision** — listele din `extensions.xsd` sunt construite în BCF 2.1 și 3.0 (DP 3711). **Rămâne** testul efectiv cu BIMvision. `[Forum #500]`

---

## 11. Scripting (Python), MCP, AI Local & Colaborare

- **MCP bridge pentru modele locale mici — S6** — S0–S5 construite (DP 2743); S6 (embeddings) e „făcut în parte”, oprit implicit (`--embed`). `[Amânate #43]` `[plan-mcp-small-models.md]`
- **Model AI local (Devstral + LoRA/MLX)** — „nimic construit” (`plan-local-model.md`, DP 3749). `[Amânate #74]`
- **Multiplayer & motor în browser — etapele rămase** — motorul în browser, etapele 1–4 construite (se livrează în build-ul web); multiplayer are o primă formă (DP 153) și un releu LAN (DP 1115). Nu am stabilit exact ce etape rămân. `[Amânate #77]` `[plan-multiplayer.md]` `[plan-browser-engine.md]`
- **Legături web — etapele următoare** — doar etapa 1, partea de motor (asociere, origini, roluri, `sites.set`). **Rămân** dialogul Allow/Deny din fereastră, Preferences → Connected sites (nu sunt în `ui/src`), iar linkurile din date inline sunt neconfirmate. `[Amânate #66]` `[plan-web-connect.md]`
- **Lapin pe Flathub** — „nimic construit” (`plan-flathub.md`, DP 967). **Linux arm64**: pachetele A1–A3 construite (DP 1330: job CI, variantă Docker, fără denoiser); **rămân** testarea pe hardware real, lansarea și etapa Flathub aarch64. `[GH #168]` `[Forum #331]` `[Amânate #64]`

---

## 12. Documentație, Limbi & Altele

- **Ghidul de utilizare în celelalte limbi** — **DONE (`feat/guide-translations`)**: toate cele 69 pagini traduse complet în `da`, `de`, `es`, `fr`, `it`, `pl`, `pt`, `lo`, `sv` și `el`, iar `lo`, `sv`, `el` au fost adăugate în `scripts/user-docs/languages.mjs`. `[Forum #261, #209]` `[Amânate #9]`
- **Atașare mai multor fișiere / capturi la un raport in-app** (`Report an issue`). Negăsit. `[App #317]`

---

## Rezumat rapid: „Quick wins” vs. „Cele mai cerute”

| Categorie | Ce a rămas |
|---|---|
| **Quick wins (ore – 1 zi)** | • Mai multe capturi per raport in-app (`App #317`)<br>*Gata din lista veche:* Back to sheet, Project Browser sticky, `POL`, Edit symbol la dublu-click, Open-port marks pe sistemul curent. Secțiunile pliabile (`App #293`) sunt făcute doar în dialogul Furniture types. |
| **Cele mai cerute de utilizatori** | • **Plan Regions** (`Forum #414, #253`)<br>• **Design Options** (`Forum #422`)<br>• **Align to faces 3D A3** (A1–A2 gata) și **Unified Modelling U8** (`Forum #421, #548`; U7 gata)<br>• **Elemente înclinate S3–S8** (`Forum #544`; S2 gata)<br>• ~~Quad pe planșe și desene~~ (`App #296`; gata, DP 4180–4181) |
| **Cele mai cerute de utilizatori** | • **Plan Regions** (`Forum #414, #253`)<br>• **Design Options** (`Forum #422`)<br>• **Align to faces 3D** și **Unified Modelling U8** (`Forum #421, #548`; U7 gata)<br>• **Elemente înclinate S4–S8** (`Forum #544`; S3 gata)<br>• ~~Quad pe planșe și desene~~ (`App #296`; gata, DP 4180–4181) |
| **Cele mai cerute de utilizatori** | • **Plan Regions** (`Forum #414, #253`)<br>• **Design Options** (`Forum #422`)<br>• **Align to faces 3D A3** (A1–A2 gata) și **Unified Modelling U8** (`Forum #421, #548`; U7 gata)<br>• **Elemente înclinate S3–S8** (`Forum #544`; S2 gata)<br>• **Quad pe planșe și desene** (`App #296`) |
| **Cele mai cerute de utilizatori** | • **Plan Regions** (`Forum #414, #253`)<br>• **Design Options** (`Forum #422`)<br>• **Align to faces 3D** și **Unified Modelling U8** (`Forum #421, #548`; U7 gata)<br>• **Elemente înclinate S6–S8** (`Forum #544`; S5 gata)<br>• **Quad pe planșe și desene** (`App #296`) |
| **Cele mai cerute de utilizatori** | • **Plan Regions** (`Forum #414, #253`)<br>• **Design Options** (`Forum #422`)<br>• **Unified Modelling U8** (Align to faces 3D A3 gata, DP 4150) (`Forum #421, #548`; U7 gata)<br>• **Elemente înclinate S3–S8** (`Forum #544`; S2 gata)<br>• **Quad pe planșe și desene** (`App #296`) |
| **Cele mai cerute de utilizatori** | • **Plan Regions** (`Forum #414, #253`)<br>• **Design Options** (`Forum #422`)<br>• **Align to faces 3D** și **Unified Modelling U8** (`Forum #421, #548`; U7 gata)<br>• **Elemente înclinate S4–S8** (`Forum #544`; S3 gata)<br>• **Quad pe planșe și desene** (`App #296`) |
| **Luate în sesiunea 17–19.12.2026** (forum 528, 538, 544, 548; GitHub; rapoarte) | **Făcute:** Unified Modelling U1–U7 (DP 3813, 3822, 3880, 3901, 3917, 3955, 3982), grinzi înclinate S1 (DP 3809–3810) și S2 (DP 3980–3981), From pentru comenzi (DP 3887), Convert to → Wall opening pe fațade (topicul 528), meniul macOS care se anunță când nu poate fi instalat (DP 3958). **În lucru:** mouse 3D S1 prin PR #269. Bug-urile din aceeași sesiune (GitHub #233, #236, #237, #238, #241–#244, #256, #257, #263; rapoarte #342, #344, #349, #351, #352) nu sunt în această listă (bug-urile pure sunt excluse). |
| **Făcute la 19.12.2026 (lotul 1)** | Copy/Paste între proiecte (DP 3940), Meniu nativ macOS (DP 3945; de încercat pe Mac), Quad: editor, hover și învățare (DP 3950), Mapare de texturi 3D (DP 3935), Glaser etapa 1 (DP 3930) |
| **Grupa B, PR #271 (19.12.2026)** | **Făcute:** MCP batch (`App #356`), Lock view live în Split View (`Forum #561`), LAYERVIS Greyed (`App #326`), Trim care șterge ce nu e intersectat (`Forum #279`), litera circuitului: mărime și poziție în motor (`App #267`), întrerupătoare și corpuri de iluminat noi (`Forum #563`, `App #341`), regulile proprii ale unei scări în motor (`App #281`); DP 4082. **Scoase la revizie, rămân deschise:** comutatorul de siluete S2 și marcajele de porturi deschise per vedere (câmpuri de stil fără efect), grupurile imbricate (`App #269`: un atribut `parentId` fără efect, în timp ce grupurile nu se imbrică; în IFC ar fi un grup atribuit unui grup), senzorul de mișcare (ar fi IfcSensor). |
