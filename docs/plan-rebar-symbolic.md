# Armarea reprezentată simbolic: ce bare se văd dintr-o distribuție, simbolurile capetelor, etichetele barelor libere

Cerută de utilizator (14.12.2026): armarea trebuie să se poată reprezenta **simbolic**, ca în Revit și în alte programe de detaliere și ca în vechiul său *Configurator Armare*: într-o vedere, o distribuție de bare arată doar câteva bare (de pildă trei din mijloc sau una singură, aleasă de utilizator), cu simboluri ca de cotă la începutul și la sfârșitul distribuției, plus etichetele și baloanele ei; totul configurabil. Deciziile 3480–3484 în `decisions-pending.md`.

**Stadiul (14.12.2026): S1–S6 făcute** pe ramura `rebar-symbolic`. Rămase: șirul unui set liber pe traseu curb merge pe coardă; textul șirului stă peste bare (ca la seturile 2D); suprascrierea pe vedere nu are încă o bifă în Proprietăți (comanda `rebar.display {viewId}` și `rebar.showBar {thisView}` o fac).

## Ce există (verificat pe origin/main e3a6fa12c)

- **Barele desenate** (`LapinRebar`, `LapinRebarRun`, `LapinRebarSet`, adnotări pe o vedere; `engine/src/Modules/Structure/Lapin.Rebar/`): `show` pe o distribuție (`RebarModule.RunMark`) și pe un set (`RebarSets.Marks`) = `all` | `ends` (prima, mijlocul, ultima) | `one` (cea din mijloc), `Rebars.Shows`. La set, doar când e văzut din față (`faceOn`: ambele direcții ale setului văzute); văzut altfel (secțiune transversală), toate barele, ca puncte. Implicit: distribuția `all`, setul `one`. La o distribuție cu mai puține bare desenate, traseul punctat.
- **Șirul de cotă al distribuției** (decizia 222, `RebarLabels.DrawString`): linie paralelă, liniuțe de 2 mm hârtie (`TickMm`) la fiecare stație dată și la capete, fără valori; textul deasupra, balonul la început. Distribuțiile dau stațiile tuturor pozițiilor; seturile dau o listă goală, deci doar liniuțele capetelor. Stilul (`LabelStyle`: `parts`, `balloon`, `direction`, `side`, `offset`, `leader`, `line`) se rezolvă implicit → setările proiectului pe fel (`rebarSettings.labels[kind]`, felurile `bars`, `stirrups`, `columnBars`, `runs`, `sets`) → tip → element (`label.style`); locul etichetei pe element sau pe vedere (`rebarLabels["<owner>:<key>"] = {at, elbow, offset}`), cu gripuri.
- **Barele libere** (`IfcReinforcingBar`, `FreeBars.cs`, docs/plan-rebar-free.md): un element = o bară sau un set (`count`, `spacing`, `direction` sau `path`, `alignToPath`), fiecare copie o parte `bar:<k>` a geometriei (un singur corp mutat, decizia 2786). În vederi, de la LOD 300, corpurile lor sunt desenate de trecerea de linii ascunse (`Views.Gather` → `Generator.Draw`; barele „subțiri”, decizia 3475): **toate copiile, mereu**. **Etichetele există** (decizia 1426, `Rebar3D.Marks`, cheia `model`): textul după stilul felului `bars` („3Ø16 L=…”), baloanele cu marca, locul pe vedere cu gripuri (`rebarLabels["<id>:model"]`). **Nu există**: afișarea simbolică (o parte din copii), șirul de cotă al setului, pasul în text, un stil al etichetei pe bară (`updateBar` nu primește `label`), un fel de etichetă propriu seturilor libere. Etapa S4 din plan-rebar-free.md („etichetele și baloanele după labelStyle”) e deci făcută pentru etichetă și balon, nu și pentru șir și afișarea simbolică; o notă acolo trimite aici.
- **Simbolurile desenate de utilizator** (docs/plan-user-extensibility.md, etapele 1–2): `LapinSymbol` (`Symbols.DefOf`), sloturile marcajelor (`SymbolSlots.Draw(c, mk, id, at, up, flip, size, layer, color, tokens)`) care pun un simbol cu +y pe o direcție. Capetele unui șir de armare nu sunt încă un slot.
- **Filtrul de părți pe vedere** (`IViewPartFilter.Hides(q, view, element, partKey)`, folosit de `Views.Gather` și de `MeshScene` pentru vederile 3D): o parte ascunsă nu intră în trecerea de linii ascunse.

## Ce se cere

1. Barele libere și seturile lor primesc afișarea simbolică, șirul de cotă și etichetele cu baloane, prin aceleași `LabelStyle` și `LabelRequest` (nu o copie a lor).
2. Submulțimea arătată se alege: `all`, `ends`, `one` (care: după index sau aleasă cu un clic), `middle` N (N bare în jurul mijlocului) și o listă explicită de indici; gestul în interfață: clic pe o bară a distribuției ca ea să fie cea arătată.
3. Simbolurile de început și de sfârșit ale distribuției: din setul încorporat (liniuță, săgeată deschisă, săgeată plină, punct, bară oblică, nimic) și un simbol desenat de utilizator; mărimea, grosimea liniei și culoarea din stil. Liniuța de 2 mm rămâne implicită, cu desenul identic.
4. Totul în Proprietăți (bară, distribuție, set), în Setări armare (implicitele proiectului) și, pe vedere, o suprascriere.
5. Planșele și PDF-ul tipăresc ce arată vederea (desenul e al motorului); vizibilitatea rămâne a categoriei Rebar și subcategoriilor ei.
6. Modelele mari rămân fluide: barele pe care un set simbolic nu le arată nu intră deloc în trecerea de linii ascunse; un set arătat `all` și secțiunile transversale se desenează ca azi; extrasul, cantitățile și 3D-ul nu se schimbă după afișare.

## Modelul de date

**`display`** pe `LapinRebarRun`, `LapinRebarSet` și pe o bară liberă cu `count > 1` (obiect, toate câmpurile opționale):

| Câmp | Sens |
|---|---|
| `mode` | `all` \| `ends` (prima, mijlocul, ultima, ca `show: "ends"`) \| `one` \| `middle` \| `list` |
| `index` | la `one`: a câta bară de la începutul distribuției (0 = prima); lipsă = cea din mijloc (`n / 2`, ca azi); un index peste capăt se ia ultimul |
| `count` | la `middle`: câte bare în jurul mijlocului (implicit 3), de la `n/2 − count/2`, ținute în distribuție |
| `indices` | la `list`: indicii arătați (cei din afară ignorați; niciunul valabil = cel din mijloc) |

- **Vechiul `show`** rămâne citit când nu există `display` (`all`, `ends`, `one` = aceleași bare ca azi); comenzile îl primesc mai departe și îl scriu ca azi. Un `display` dat îl înlocuiește (`show` șters). Niciun proiect salvat nu se schimbă, deci **fără `IProjectUpgrade`**.
- **Implicitele proiectului**: `rebarSettings.display {runs, sets, freeSets}` (același obiect); lipsă: `runs` = `all`, `sets` = `one`, `freeSets` = `all` (barele libere se desenează ca azi până alege cineva altfel).
- **Pe vedere**: `rebarDisplay {"<id>": display}` pe vedere, peste al elementului (cel mai specific câștigă: vedere → element → proiect → implicit).
- **Simbolurile capetelor** în `LabelStyle` (deci la proiect pe fel, la tip, la element, prin același `Patch`/`Apply`): `startSymbol`, `endSymbol` = `tick` (implicit) \| `slash` \| `arrow` \| `closedArrow` \| `dot` \| `none` \| `symbol:<id>`; `symbolSize` (mm hârtie; lipsă: 2 la liniuță, 3 la bara oblică, 2,5 la săgeți, 1,2 la punct), `symbolWeight` (mm, lipsă 0,25 = `LeaderWidth`), `symbolColor` (`#rrggbb`, lipsă: culoarea etichetei). Un simbol desenat (`symbol:<id>`, un `LapinSymbol` al proiectului sau unul încorporat) se pune în capăt cu +y spre exteriorul șirului, la mărimea lui × `symbolSize / 2`.
- **Felul de etichetă `freeSets`**: setul liber (`count > 1`), implicit ca `sets` (`count diameter step`, `along`, șir, leader `one`, decalaj 0); bara liberă singură rămâne pe `bars`. Pasul în text: `spacing` în mm („4Ø16/120”), întins pe traseu când `spacing` = 0.
- **Stilul pe bara liberă**: `rebar.updateBar {label: {style}}`, ca la celelalte (locul rămâne al vederii, cheia `model`).

## Motorul

- `RebarDisplay` (nou, `RebarDisplay.cs`): `Display` (citit din `display`/`show`, `Patch`, `ToJson`), `Pick(n, display) → int[]` (pur), `Resolve(view, element, kind, settings)`, `FaceOn(frame, …)`.
- **Distribuțiile și seturile 2D**: `RunMark` și `RebarSets.Marks` aleg pozițiile prin `Pick` (același rezultat pentru `all/ends/one`).
- **Setul liber**: un `IViewPartFilter` al modulului ascunde, într-un plan, o secțiune sau o fațadă (niciodată într-o vedere 3D), părțile `bar:<k>` pe care afișarea nu le arată, **doar când setul e văzut din față**: direcția setului (de la prima la ultima copie) se vede (proiecția vectorului unitar ≥ 0,5) și bara se vede pe lungime (lungimea poligonului proiectată ≥ 0,3 din cea reală). Văzut altfel (barele tăiate ca puncte, sau suprapuse privind de-a lungul setului), toate, ca azi. Direcțiile vederii se iau din `Views.Spec` (fără părți) și se țin pe revizia modelului, iar rezultatul pe (vedere, element), deci un set de mii de copii costă un singur calcul pe desen. `Rebar3D.Marks` desenează eticheta din aceleași copii arătate și, pentru un set văzut din față, șirul (`LabelString` de la prima la ultima copie, peste mijlocul barelor, ca la seturile 2D).
- **Simbolurile capetelor**: `RebarLabels.DrawString` desenează liniuțele interioare ca azi și capetele prin `EndSymbol`; cu liniuțe implicite la ambele capete merge pe drumul de azi (desen identic, testat).
- **Clicul pe bară**: `rebar.showBar {id, viewId, at: [x, y], add?}`: poziția cea mai apropiată de punct (în coordonatele vederii) devine `display {mode: one, index}`, sau, cu `add`, intră în (sau iese din) lista `list`. `rebar.display {id, viewId?, display}`: afișarea pe element sau, cu `viewId`, pe vedere (`null` o scoate). `display` e primit și de `updateRun`, `updateSet`, `updateBar`. `describe*` spun `display` rezolvat și câte bare se arată.
- **Planșe și PDF**: desenul vederii e al motorului, deci tipăresc același lucru; categoria Rebar și subcategoriile (`longitudinal`, `stirrups`, `sets`) rămân cum sunt.

## Interfața

- Blocul **Shown** în proprietățile distribuției, setului și barei libere (set): felul (`All bars`, `The ends`, `One bar`, `Bars in the middle`, `Chosen bars`), indexul (*Which*), numărul, lista („2 5 9”), butonul **Pick in the view** (unealta `rebar.pickShown`: clic pe distribuție → `rebar.showBar`; Shift+clic adaugă la listă) și, când vederea activă are suprascrierea ei, *This view only*.
- În `LabelStyleFields`, la felurile cu șir: **Ends** (început, sfârșit: lista încorporată plus simbolurile proiectului), mărimea, grosimea, culoarea.
- În Setări armare: felul `Free bar sets` la etichete, și blocul **Shown by default** (distribuții, seturi, seturi libere).
- Traducerile în toate limbile din `ui/src/i18n`; ghidul `docs/user/rebar.md` și `docs/user/ro/rebar.md`; catalogul comenzilor.

## Etape (testele întâi)

| Etapa | Conținut | Testele scrise întâi | Efort |
|---|---|---|---|
| S1 | `RebarDisplay`, modurile, indexul, mijlocul N, lista; distribuții, seturi 2D, seturi libere (filtrul de părți, eticheta din copiile arătate, șirul setului liber, felul `freeSets`), implicitele proiectului, suprascrierea pe vedere, `rebar.display`, `rebar.showBar` | `RebarSymbolicTests`: `Pick` pe cazuri (n = 1, 2, 3, 10; `ends` = vechiul; `middle` 3 din 10 = 4, 5, 6); `show` vechi = același desen; setul liber de 10 în plan cu `one` desenează o bară (o parte), `all` zece, secțiunea transversală zece puncte oricum; 3D și extrasul neschimbate; vederea suprascrie elementul; `showBar` alege indexul cel mai apropiat | M |
| S2 | Simbolurile capetelor în `LabelStyle`, desenate în `DrawString` | liniuța implicită = desenul de azi (aceleași linii); săgeata plină umple un triunghi la fiecare capăt; `none` nu desenează nimic la capăt; mărimea, grosimea și culoarea respectate; `Patch` refuză un nume necunoscut | S |
| S3 | Etichetele barelor libere: `updateBar {label}`, felul `freeSets` cu pasul, marca, gripurile prin `data.labels` | textul „4Ø16/120” pe setul liber, balonul cu marca, stilul elementului peste al proiectului | S |
| S4 | `symbol:<id>`: simbolul desenat de utilizator pe capete (`SymbolSlots.Draw`), o listă a simbolurilor oferite (`rebar.endSymbols`) | un `LapinSymbol` salvat apare la ambele capete, întors pe direcția șirului; un simbol șters revine la liniuță | S |
| S5 | Interfața: blocul Shown, alegerea cu clicul, capetele în stil, setările, traduceri, ghidul, catalogul | `display.test.ts` (modurile ↔ argumentele comenzii, lista tastată) | M |
| S6 | Performanța pe pod (`python/examples/bridge_rebar.py`): planul și o secțiune a podului întreg cu setările proiectului `freeSets: one`, înainte și după; `pnpm perf:guard` | timpul măsurat, raportat în decizie | S |

## Riscuri

- **Performanța**: filtrul e întrebat pentru fiecare parte; răspunde imediat pentru orice altă clasă și ține rezultatul pe revizie, vedere și element. Un set nesimbolic (`all`) nu e atins.
- **Compatibilitatea**: `show` rămâne citit și scris; `display` lipsă = comportamentul de azi; barele libere implicit `all`.
- **Secțiunile dezvoltate** (mai multe bucăți): direcțiile se iau din prima bucată, ca și cadrul lor; o bucată în alt unghi poate arăta toate barele.
- **Seturile pe traseu**: șirul merge pe coarda de la prima la ultima copie (nu pe traseul curb); ajunge pentru seturile drepte, cele curbe rămân de rafinat.

## Întrebări pentru utilizator (răspunsurile recomandate, luate deocamdată)

1. Seturile libere existente: rămân `all` implicit, sau trec la `one` ca seturile 2D? **Rămân `all`** (nimic nu se schimbă în proiectele de azi); proiectul alege în Setări armare.
2. `ends` rămâne „prima, mijlocul, ultima” (ca azi) sau devine „prima și ultima”? **Rămâne** (desenele vechi identice); „prima și ultima” se face cu lista (`0` și ultimul indice).
3. Liniuțele șirului la un set (2D sau liber): doar la capete (ca azi la seturi) sau la fiecare bară? **Doar la capete** la seturi, la fiecare poziție la distribuții, ca azi.
4. Bara aleasă se ține după index (de la început) și, dacă setul se micșorează, se ia ultima? **Da.**
5. Suprascrierea pe vedere: **da**, ieftină (`rebarDisplay` pe vedere).
6. Simbolul desenat: mărimea lui la `symbolSize` = 2 mm e cea desenată? **Da** (scara = `symbolSize / 2`).
