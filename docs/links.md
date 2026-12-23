# Legături (Manage → Links)

Un fișier legat (IFC sau DXF) intră în model ca orice import, dar aparține legăturii: fiecare entitate adusă poartă `linkId`, se desenează în vederi și în 3D, dar nu se editează și nu se șterge singură. Ca în Revit: contextul vine din fișierul altcuiva, se vede, nu se atinge.

## Cum se leagă

- IFC: File → Link IFC… (`project.importIfc` cu `mode: "link"`). Fișierul e importat ca la „auto” (elementele străine sunt recunoscute ca native unde se poate, restul referințe), apoi tot ce a adus e marcat al legăturii, într-un singur pas de undo. Pe desktop legătura ține minte calea; din browser doar octeții citiți o dată (nu se poate reciti).
- DXF: Import DXF… cu bifa „As a link” (`drafting.importDxf` cu `link: true`). Legătura ține minte vederea și opțiunile importului, ca să poată fi recitită identic.

## Ce se poate face cu o legătură

`LapinLink` (nume, `kind`, `file`, `path`, `visible`, `halftone`, `viewId`, `options`). Dialogul Manage → Links, pe fiecare rând:

- Shown: ascunsă, elementele ei ies din toate vederile 2D și din 3D (filtrul `IViewElementFilter` al platformei; desenele CAD în `Drafts.Marks`; 3D prin `LinksLook`).
- Halftone: liniile și umplerile ei se desenează gri (`#9ca3af`), în 3D fețele la 35% opacitate.
- Reload (desktop, cu cale): `project.reloadLink` scoate ce ținea și citește fișierul din nou; setările legăturii rămân.
- Convert to native: `link.convert` scoate `linkId` de pe elemente și șterge legătura; elementele rămân, editabile.
- Open separately (desktop, cu cale): comanda Tauri `open_separately` pornește altă instanță a aplicației cu `LAPIN_OPEN=<cale>`; instanța nouă face un proiect nou și importă fișierul nativ (DXF: deschide dialogul de import), de editat acolo și salvat ca proiect al lui.
- Unlink: `link.unlink` șterge legătura și tot ce a adus (etajele făcute de ea doar dacă nu mai stă nimic pe ele). Undo aduce totul înapoi.

## Blocarea editării

`CommandContext.EnsureEditable` refuză `Add`, `Replace` și `Remove` pe orice entitate cu `linkId`, cu mesaj („belongs to the link … unlink it, convert it to native, or open it on its own”), în afara comenzilor `link.*` și a importurilor care fac legături. Comenzile care ar atinge indirect un element legat (ștergere, mutare pe etaj, schimbarea tipului) cad pe același mesaj.

## Reguli de afișare în 3D

- Fog (View → Fog): scena se estompează cu distanța (`THREE.FogExp2`, culoarea fundalului temei), partajat între ferestrele aplicației.
- Halftone pe legătură: fețele la 35% opacitate, prin mecanismul `looks` (sursa `links`).
- 2D-ul din IFC (amprente, simboluri, umpleri, texte; docs/spec-ifc.md, Reprezentările 2D) vine și cu o legătură: planurile îl desenează în locul tăieturii, în halftone când legătura e în halftone.
- Un DXF legat stă în 3D pe planul vederii lui, ca unul importat (decizia 382, docs/dxf-import.md, În vederea 3D): gri când legătura e în halftone, deloc când e ascunsă sau are coloana **3D** debifată (`in3d`).

## Nori de puncte

Un nor de puncte e o legătură de tip `pointcloud` (decizia 395, `docs/plan-visibility-graphics.md`, etapa D): File → Link point cloud… (`pointcloud.link`, după cale sau octeți). Formate deschise doar: LAS 1.0–1.4, LAZ, E57, PLY, XYZ/PTS/CSV. Punctele nu intră în model: indexul (octree de dale, `Lapin.PointClouds`) stă în folderul utilizatorului (`PointClouds/<cheie>`), cheia pe legătură (`key`), iar vederea 3D aduce dalele după cameră (`pointcloud.tiles`). Legătura ține și `placement` (`mode` shared/origin/center, `units`, `offset`, `rotation`), `colorMode` (rgb, intensity, elevation, classification), `pointSize`, `cloud` (rezumatul indexului). Shown, Halftone și 3D ca la celelalte legături; Convert to native și Open separately nu se aplică; Reload recitește fișierul și reindexează doar dacă s-a schimbat (`pointcloud.reload`). Nu se exportă în IFC. În vederi (decizia 396): Visibility / Graphics → Point clouds (`graphics.pointClouds`), felia planurilor și secțiunilor desenată ca imagine sub desen cu punctele ca snap (`PointCloudSlices`), snap în 3D, Export 3D cu bifa Point clouds (GLB/glTF).

## DXF legat fără import (XREF; forum topic 434, deciziile 2400–2405)

File → Link DXF… (`drafting.linkDxf`, `Cad/DxfXrefs.cs`), cerut de un utilizator cu un DXF de 9 MB (≈230.000 de obiecte cu blocurile explodate) care, importat, făcea fiecare editare să redeseneze și să retrimită tot desenul. Spre deosebire de „Import DXF… cu As a link” (entitățile intră în model, cu `linkId`), un XREF ține în model **o singură entitate**: `LapinLink` cu `kind: "xref"`, `path` (absolută), `relPath` (față de proiect, la legare), `file`, `storeyId`, `options` (`units`, `at`, `rotation`, `scale`, `map`), `layersOff`, `print` (implicit da), `in3d` (implicit nu), `hash` (amprenta conținutului la legare) și, din browser, `key` (octeții țin doar sesiunea). Fișierul nu se scrie niciodată.

- **Citirea.** Motorul citește fișierul o dată (`DxfReader`, același `Walk` cu blocurile explodate ca importul, aceleași unități, același cadru și aceeași hartă) într-un `Store`: segmente (curbele în coarde prin `Chords`, prin `Drafts.Flatten`), umpluturi pline (SOLID, hașuri SOLID) și texte, în coordonatele planului; cotele ca liniile și textele blocului lor; hașurile cu model sărite (numărate). Documentul și store-ul se țin în memorie după cheia fișierului (cale + lungime + dată) și a așezării (ultimele câteva).
- **Dale și detaliu.** Extinderea e împărțită în pătrate (~3.000 de segmente pe dală, cel mult 128 pe latură); într-o dală, segmentele fiecărui strat și culori stau cele mai lungi întâi, deci o copie mai grosieră e un prefix: la nivelul k se trimit cele de cel puțin latura/2^(k+4), la 16 toate. Planul cere (`drafting.xrefTiles {id, version, lod, tiles}`) doar dalele pe care le arată, la nivelul al cărui prag e sub un pixel (`DxfXrefs.Lod`), le ține (`ui/src/viewport/xrefs.ts`) și le desenează pe un canvas sub desenul lui (`XrefCanvas.tsx`). Copia mai grosieră e doar pentru ecran.
- **Snap.** Liniile din dalele primite, de lângă cursor (`xrefShapesNear`), intră în snap-urile obiect prin `near` al `useCadCanvas` (nu se indexează dinainte).
- **Editarea rămâne rapidă.** Desenul planului (`view.drawing`) nu conține nimic din XREF; o editare nu-l atinge.
- **Tipărirea (aleasă: ca legăturile, tipărit).** Ca restul legăturilor, care se desenează în vederi și deci pe planșe: un XREF cu `print` se desenează pe planșele care arată un plan al nivelului lui și în PDF-ul lor, complet, sub model (`DxfXrefs.PrintMarks`, doar când `ViewContext.Print`), straturile stinse lăsate afară, gri în halftone. Exportul DXF al vederii nu îl conține.
- **3D.** Coloana 3D din Manage → Links (oprită la început) îl pune în loturile `drafting.underlays3d`, pe planul nivelului.
- **Schimbări pe disc.** Versiunea store-ului include cheia fișierului: la revenirea ferestrei în față planul întreabă din nou (`drafting.xrefs`) și, dacă s-a schimbat, cere dalele noi. Reload (`project.reloadLink` / `drafting.xrefReload`) golește ce se ține și recitește.
- **Calea.** Întâi `path`; dacă lipsește, `relPath` față de folderul proiectului; apoi un fișier cu același nume lângă proiect. Lipsă: rândul spune de ce, nimic nu se desenează; butonul cu folderul alege fișierul din nou (`drafting.updateXref {path | data}`).
- **Import it now** (`drafting.importXref`): `DxfImport.Import` cu așezarea și straturile aprinse ale legăturii, pe planul nivelului, apoi legătura se șterge: un pas de anulare. Convert to native nu se aplică (refuzat cu motivul).
- **Un obiect al planului (raportul din aplicație #274).** Un clic pe o linie a lui, unde planul nu are nimic al modelului, selectează legătura (`xrefAt`, din dalele primite), încadrată punctat; secțiunea ei de proprietăți (`XrefSection.tsx`) are nivelul, așezarea (origine sau hartă), unitățile, X, Y, rotirea, factorul, afișarea (Vizibil, Gri, Invizibil = Shown și Halftone), 3D, straturile și tipărirea, Reload, Choose file, Import it now, Unlink, fiecare un pas de anulare. `DxfXrefs.Driver` (un `IDrivenElements`) face `element.transform` pe legătură: mutarea și rotirea schimbă `options.at` și `options.rotation`, copia e o legătură nouă la același fișier (aceeași cheie, aceleași straturi), `element.delete` o scoate; o legătură așezată după hartă nu se mută, niciuna nu se oglindește, iar mutarea pe alt etaj, alinierea, matricea și gruparea sunt refuzate cu motivul. Lipsesc: Z (stă pe planul nivelului), tragerea cu mouse-ul și scalarea cu unealta (factorul se scrie în proprietăți).
- **Versiuni mai vechi.** O legătură cu `kind` necunoscut apare în Manage → Links și nu aduce nimic; nu e nevoie de `IProjectUpgrade`.

## Hotlink-uri: alt proiect Lapin

File → Link Lapin project… (`project.linkLapin`, `Lapin.Protocol/HotLinks.cs`, cerut de un tester, 09.11.2026, ca hotlink-ul din ArchiCAD): un alt `.lapin` legat, doar pentru citire, ca un modul așezat unde spui (x, y, rotație). Se repetă astfel clădiri sau apartamente întregi cu pereți, ceea ce componentele nu fac (`docs/components.md`).

- **Cum intră.** Sursa se citește într-o sesiune separată, se mută și se rotește acolo (`element.transform`), se scrie ca IFC cu intenția Lapin și intră prin `IfcImport.Link`, cu `kind: "lapin"`. Pereții, ușile și plăcile vin astfel native, cu simbolurile lor în plan. Ce leagă sursa la rândul ei intră ca al ei, în afară de ce e ascuns acolo (`HotLinks.OwnAll`), iar referințele din fișiere se mută odată cu restul: corpurile, și cele netăiate și ale golurilor, instanțele corpurilor partajate și 2D-ul lor (`HotLinks.Carry`).
- **GlobalId-uri proprii.** Fiecare legătură are un `seed` în `options`, iar `HotLinks.Seeded` derivă din el toate GlobalId-urile fișierului, oriunde sunt numite. Același proiect se poate lega de câte ori vrei, iar o copie a chiar proiectului deschis nu îi atinge elementele. La recitire, același `seed` dă aceleași id-uri.
- **Când se schimbă sursa.** `options.modified` ține data fișierului citit; `project.linksChanged` listează legăturile a căror sursă s-a schimbat, iar Manage → Links arată „The source changed: read it again”. Recitirea nu se face singură, dar la întoarcerea în fereastră un mesaj anunță schimbarea (`LinkedProjectsWatch`).
- **Oglindire.** `mirror` la legare și la reașezare: stânga și dreapta schimbate față de originea sursei, apoi rotirea, apoi mutarea. Elementele native trec prin `element.transform`; referințele își inversează triunghiurile, iar o instanță a unui corp partajat primește corp propriu.
- **Înălțimea (forum topic 394, decizia 1221).** `elevation` în `options`: `absolute` (implicit la o legătură nouă) pune ±0.00 al sursei la altitudinea ei, adică ridicată cu cota punctului de bază al sursei minus a gazdei (`HotLinks.Raise`; 0 când una din ele nu are cotă), calculată din nou la fiecare recitire; `fixed` ridică cu `z` cât e dat. `z` ține ridicarea făcută. O legătură de dinainte nu are nici `elevation`, nici `z`: stă origine la origine, ca înainte. Ridicarea mută nivelurile sursei (elementele stau pe ele) și triunghiurile referințelor, în sesiunea sursei, înainte de exportul IFC.
- **Gazda rămâne a ei (decizia 1222).** O legătură (IFC sau Lapin) nu mai scrie proiectul gazdei: numele, amplasamentul, fazele și nivelul ±0.00 ale sursei nu se mai copiază (înainte, un proiect Lapin legat își punea amplasamentul și numele peste ale gazdei). Un nivel al fișierului e al gazdei doar la aceeași cotă (±1 mm; întâi nivelurile gazdei, întâi după nume) și nu se mută, nici nu se redenumește; altfel e un nivel nou al legăturii, la cota fișierului (înainte, un nivel cu același nume la altă cotă muta nivelul gazdei, cu pereții ei).
- **Reașezare.** `project.reloadLink {id, x?, y?, rotation?, mirror?, z?, elevation?, data?}`: același `seed`, deci aceleași id-uri, iar ce e cotat sau legat de ele rămâne. Butonul Place din Manage → Links.
- **În browser.** Pagina nu ține calea fișierului: recitirea și reașezarea cer fișierul din nou (`data`).
- **Editarea sursei.** Open separately o deschide ca proiect în altă fereastră (`openStartupFile`, care înainte o trata ca IFC); editarea din interiorul gazdei nu se face, pentru că ar însemna două proiecte deschise într-o sesiune.

## Hotlink ținut separat (docs/plan-federation-chunks.md, S2a; deciziile 4376, 4379, 4380)

`project.linkLapin {…, separate: true}` (deocamdată doar cerut explicit: Python, MCP; meniul leagă încă prin import): sursa se citește o dată într-un model doar pentru citire, al ei, ținut de motor lângă proiect (`Lapin.Platform/LinkedModels.cs`), iar în proiect intră doar `LapinLink`, cu `options.separate` și `options.hash` (SHA-256 al conținutului sursei) pe lângă așezare și `seed`. Nimic din sursă nu intră în entitățile, relațiile, construcțiile sau istoricul de anulare ale proiectului: legarea, recitirea, reașezarea și ștergerea sunt fiecare un pas de anulare pe legătură.

- **O dată pe conținut.** Același fișier legat de 40 de ori (un tip de casă) se ține o dată; fiecare legătură are așezarea și `seed`-ul ei. O sursă pe care nu o mai numește nicio legătură (după recitire, după Unlink) se eliberează; un Undo o recitește din fișier.
- **3D.** `link.meshes {id}`: randarea sursei unită pe culori (poziții, normale, indici, muchii, în base64) și intervalele elementelor (pentru alegere după (linkId, GlobalId)), plus matricea legăturii; vederea 3D cere o dată pe sursă și desenează fiecare legătură cu aceleași geometrii sub matricea ei (`ui/src/viewport/linkedModels3d.ts`), în halftone la 35 %, ascunsă când legătura e ascunsă.
- **Planuri.** Un plan al unui nivel arată planul sursei al nivelului de la aceeași cotă (±1 mm, ridicarea legăturii socotită), desenat de sursă cu resolverul ei (planul ei salvat al nivelului, altfel planul nivelului tăiat la înălțimea vederii gazdei), fără marcajele ei (axe, niveluri, etichete), mutat, rotit și oglindit ca legătura, gri în halftone, nimic când e ascunsă sau rândul planului o ascunde; pe ecran și pe planșe la fel (`LinkedModels.PlanMarks`, un `IViewAnnotations`). Planurile sursei se țin în cache (sursa nu se schimbă cât e ținută).
- **GlobalId-uri.** Un element al legăturii e numit (linkId, GlobalId), iar GlobalId-ul e cel pe care i l-ar da importul (`LinkedModels.IdOf(seed, id)` = `HotLinks.Seeded`).
- **Convert to native** importă sursa ca hotlink-urile de azi, sub același `seed` (deci aceleași id-uri), și face elementele native, legătura ștearsă: un pas de anulare.
- **Găsirea sursei** după deschiderea proiectului: calea, apoi `relPath` față de proiect, apoi un fișier cu același nume lângă proiect; din browser octeții rămân în sesiune.
- `link.models`: sursele ținute (hash, fișier, legăturile care le folosesc, elemente, octeți estimați); `session.memory` are `linkedSources` și `linkedBytes`.
- Lipsesc (S2b, S2c): alegerea, snap-ul și etichetele pe elementele legăturii după (linkId, GlobalId), proprietățile lor, secțiunile și fațadele (acum doar planurile), legăturile IFC ținute separat, `IProjectUpgrade` care face separate hotlink-urile importate și opțiunea din dialogul File → Link Lapin project….

## Rămase

- Poziționarea unei legături (translație/rotație a unui IFC legat) și legături imbricate.
- Recitirea automată când fișierul se schimbă pe disc.
- Mapări de etaje între fișier și proiect alese de utilizator (acum un nivel al fișierului e al proiectului doar la aceeași cotă, altfel al legăturii).
- Altitudinea și la un IFC legat (din `IfcSite.RefElevation` / `IfcBuilding.ElevationOfRefHeight`): acum doar legăturile de proiecte Lapin o țin.
- XREF (DXF legat fără import), rămase după deciziile 2400–2405: legarea pe o secțiune, fațadă sau detaliu (acum doar pe planurile unui nivel); „Bind” (fișierul păstrat în `.lapin`, ca să călătorească fără cale); hașurile cu model desenate (acum sărite); tipurile de linie și grosimile pe ecran (acum linii subțiri continue); un cache pe disc al store-ului (acum doar în memorie: 230.000 de obiecte se recitesc în câteva secunde la deschidere); citirea în fundal cu progres (acum `drafting.linkDxf` și prima cerere după deschidere țin motorul cât se citește); Visibility / Graphics pe vedere pentru un XREF (acum Shown / Halftone ale legăturii, pentru toate planurile nivelului); un XREF imbricat (alt DXF legat dintr-un DXF).
