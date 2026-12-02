# Plan: importul COLLADA (.dae, .zae)

Cerut pe 02.12.2026 (utilizatorul a întrebat dacă fișierele 3D precum .dae și .dxf se importă). Starea de la întrebare: DXF se importă (desenul 2D și suprafețele 3D, decizia 959); COLLADA se **exportă** de la 26.10.2026 (decizia 142, `ColladaWriter`), dar nu se importă. Decizia 142 lăsase importul „pe mai târziu, dacă va fi nevoie”. Acest plan îl face.

## Ce există deja

- `Lapin.Mesh.MeshImport` citește OBJ, STL, glTF/GLB și PLY în `MeshPiece` (nume, culoare, vârfuri, triunghiuri) și le pune în model ca **referințe** (`IfcBuildingElementProxy` cu corpul în `StoredBodies`), într-un grup numit după fișier, pe nivelul ales. Opțiunile (`scale`, `up`, `at`, `oneElement`, `editable`, `storeyId`) sunt comune tuturor formatelor; `Formats` și `Run` sunt singurele locuri care enumeră formatele.
- `ColladaWriter` (COLLADA 1.4.1, Z_UP, metri) scrie exact subsetul pe care cititorul îl închide într-un ciclu: geometrii `triangles`, materiale cu culoare difuză și transparență, o ierarhie de noduri.
- UI: `ui/src/engine/files.ts` (~linia 699) listează extensiile mesh și dialogul de import cu unitățile și axa în sus.

## Ce se citește

COLLADA 1.4.1; 1.5 se citește tolerant (aceleași elemente de geometrie și de scenă). Fără dependențe: `System.Xml` din framework (`XmlReader`, `DtdProcessing.Prohibit`, `XmlResolver = null`), iar pentru `.zae` (zip cu un `.dae` și texturile lui) `System.IO.Compression`, tot din framework.

| COLLADA | Lapin |
|---|---|
| `asset/unit@meter` | unitatea fișierului: înmulțește `scale` (implicit 1) |
| `asset/up_axis` (`X_UP`, `Y_UP`, `Z_UP`; implicit `Y_UP`) | axa în sus a fișierului: fișierul o spune, deci `up` implicit vine din el (ca la glTF), cu `up` din opțiuni doar dacă utilizatorul îl dă |
| `library_geometries/geometry/mesh`: `triangles`, `polylist`, `polygons`, `trifans`, `tristrips` | triunghiuri; poligoanele se triangulează în evantai (convexe) sau cu triangulatorul motorului când nu sunt |
| `source` + `vertices` + `input` (semantica `VERTEX`, offseturile `offset`, `p` intercalat) | pozițiile din `POSITION` (normalele, UV-urile și culorile pe vârf se ignoră: Lapin recalculează normalele) |
| `lines`, `linestrips`, `points`, `spline`, `convex_mesh` | sărite, numărate în note |
| `library_visual_scenes` + `scene/instance_visual_scene`; `node` imbricate cu `matrix`, `translate`, `rotate`, `scale`, `lookat`, `skew` | transformarea cumulată (înmulțită în ordinea din fișier) pusă pe vârfuri |
| `instance_geometry`, `instance_node` + `library_nodes`, `instance_material` cu `bind_material` | o piesă pe instanță și pe material; aceeași geometrie instanțiată de n ori dă n piese (corpurile identice le unește „Keep a repeated body once” din importul de mesh) |
| `library_materials` → `library_effects`: `phong`, `blinn`, `lambert`, `constant` | culoarea difuză (sau a emisiei la `constant`) și transparența (`transparency`, `opaque` `A_ONE` / `RGB_ZERO`, inversarea după regula COLLADA) |
| texturi (`library_images`, `sampler2D`) | nu se citesc; nota spune câte materiale aveau textură |
| animații, controllere (skin, morph), camere, lumini, fizică, kinematică | sărite, numărate în note |

Un nod numit dă numele piesei; piesele aceluiași nod cu mai multe materiale sunt părțile unui singur element (`MeshPiece.Element`), ca la PLY. Un fișier fără nicio scenă vizuală (doar geometrii) își pune geometriile direct, fără transformare.

## Siguranță (fișierul e din afară)

- XML fără DTD și fără rezolvator extern (nicio entitate externă, nicio expansiune: XXE și „billion laughs” respinse), cu limita de dimensiune a textului.
- Indici din afara sursei, `count` care nu se potrivește, `stride` zero, numere negative sau neparse: mesaj, nu eșec al motorului (`MeshImport.Run` prinde deja `FormatException`, `IndexOutOfRangeException`, `InvalidDataException` etc.).
- Ierarhia de noduri și lanțul `instance_node` au adâncime limitată și detectează ciclurile.
- Un `.zae` cu mai mult de un `.dae` ia primul din `manifest.xml` (sau cel de la rădăcină); căile din arhivă nu ies din ea (zip slip); dimensiunea decomprimată e limitată.

## Etape

1. **Cititorul** (`Lapin.Mesh/ColladaReader.cs`): `Read(bytes, name, notes)` → `List<MeshPiece>` plus unitatea și axa fișierului. Teste (`ColladaReaderTests`), cu cifrele calculate de mână: un cub `triangles` și unul `polylist`; ierarhie cu `translate` + `rotate` + `scale`; `matrix`; aceeași geometrie instanțiată de două ori; `instance_node`; unitatea (centimetri → metri) și `Y_UP`/`Z_UP`; culoare și transparență; `trifans`/`tristrips`; **ciclu complet cu `ColladaWriter`** (un model scris și citit are aceleași triunghiuri și culori); fișiere stricate; XXE; ciclu de instanțe; `.zae`.
2. **Integrarea**: `MeshImport.Formats` primește `dae` și `zae`; `Run` le citește; unitatea și axa fișierului intră în `scale`/`up` (fișierul le spune, deci utilizatorul nu le mai alege, dar poate suprascrie); mesajul „is not a mesh Lapin reads” le enumeră; `project.importMesh` și catalogul de comenzi (`node scripts/command-catalogue.mjs --check`) la zi; dispecerul nu se schimbă.
3. **Interfața și documentația**: `ui/src/engine/files.ts` (extensiile și dialogul: pentru `dae` nu cere unitatea și axa, le arată din fișier), `ui/src/help/faq.ts` (cuvinte-cheie), `docs/user/import-export.md` și `docs/user/ro/import-export.md` (o linie de format și limitele), `docs/plan-mesh-export.md` („importul COLLADA: vezi plan-collada-import”), `docs/decisions-pending.md` și `docs/history.md`. Șirurile noi de interfață în toate limbile din `ui/src/i18n`.

## Ce rămâne în afară

Texturile și materialele procedurale (importul păstrează doar culoarea), animațiile, scheletele, camerele și luminile, fizica. Importul de glTF cu texturi nu se schimbă. Importul **editabil** (`editable`) și gruparea (`oneElement`) merg ca la celelalte formate, fără cod nou. SKP rămâne exclus (decizia 140: fără specificație publică).

## Teste de acceptare

`ColladaReaderTests` și testele de import de mesh existente trec; `pnpm typecheck`, lint-ul UI și testele UI trec; `node scripts/command-catalogue.mjs --check` trece; un fișier scris de `ColladaWriter` din testul de export se citește înapoi cu aceleași triunghiuri.
