# Vânătoarea de bug-uri din 02.01.2027: engine-ul

Pornită de la `main` la 35e527415 (deciziile 5352–5360), pe patru fire în paralel:
- **A:** cititorul STEP, `Chords.ForBody` și contractul 1.5/1.6 (`IPartImports`);
- **B:** fundațiile sub pereți, săpăturile și sumarul clădirii (`AreaPlans.BuildingSpace`);
- **C:** `studio.moveSub`, linia pe fața unui solid, `Pins.Owners` și `RefuseParts`;
- **D:** suita completă, `DrawingDates`, verificările mecanice (catalogul, `Pset_`, `AllowedRemote`, câmpurile statice).

Regula e cea din [auditul din 28.12](audit-2026-12-28.md):
- un bug contează doar dacă un test îl face să pice;
- reparația e făcută la cauză, după care testul trece;
- ce nu a putut fi făcut să pice e trecut ca propunere sau bănuială, fără cod.

Fișierele lucrării paralele la editorul de piese (`PartDocuments`, `PartLoad`, `PartFlex`, `EngineHub.Parts`) nu au fost atinse.

## Baza: suita completă pe 35e527415

**11.238 de teste trec, 48 sunt sărite, unul pică.**
- Cel căzut: `CdeReferencesTests.Update_move_supersede_withdraw_and_delete_are_each_one_undo_step`. Avizul din test era valabil până la 2027-01-01, iar starea „expirat” e calculată față de ziua de azi, așa că testul a început să pice pe 02.01.2027. Nu e un bug al engine-ului.
- Reparat între timp de altă lucrare, în 452c27e13 (data mutată în 2099). Celelalte teste cu date citesc o zi `today` dată explicit, deci nu depind de calendar.
- Cele 48 de teste sărite sunt exemplele lucrate din Eurocod care așteaptă valori de confirmat și cele două teste MEP din 28.12 care așteaptă decizia proprietarului. Nimic nou.
- Build-ul are `TreatWarningsAsErrors`, deci nu există avertismente.

**Verificări mecanice, fără nimic găsit:**
- `node scripts/command-catalogue.mjs --check`: catalogul e la zi.
- Seturile de proprietăți `Pset_` adăugate din 15.12 încoace sunt toate standardul IFC (`Pset_ChimneyCommon`, `Pset_MaterialHygroscopic` și celelalte). Seturile proprii au nume `Lapin_` (`Lapin_BuildingSummary`).
- `EngineDispatcher.AllowedRemote`: nicio metodă nouă nu e lăsată prin listă fără să fie numită. Comenzile noi trec prin regula editorului de la `doc.execute`.
- Dicționarele statice schimbate de curând (cache-ul de suprafețe al terenului, `PackageBases.Holds`) sunt sub `lock`. Celelalte sunt `ConditionalWeakTable` sau doar citite.
- `DrawingDates`: tipare, majuscule, nume de luni în 12 limbi, câmpul cu tiparul lui (`[ThreadStatic]`, restabilit în `finally`). Nu am găsit bug-uri; o observație minoră e la propuneri (P12).

## Bug-uri reparate

| # | Commit | Gravitate | Ce se întâmpla | Unde | Test |
|---|---|---|---|---|---|
| E1 | 0a474fa32 | medie spre gravă | **Un fișier STEP în inchi intra de 25,4 ori mai mic, fără niciun avertisment.** Se lua primul `LENGTH_UNIT` din fișier, iar fișierele în inchi scriu adesea întâi milimetrul, baza inchului. În plus, orice unitate în afară de mm, cm, dm, m și km era citită ca metri și scalată abia după. Regula coardelor și `Chords.ForBody` lucrau astfel pe un corp de 39,37 ori mai mare: un bolț de 10 in avea 223 de laturi, unde regula dă 50. Acum contează unitatea pe care o dă contextul geometric (`GLOBAL_UNIT_ASSIGNED_CONTEXT`). O unitate convertită e citită din măsura ei (25,4 × mm), apoi din nume (INCH/IN, FOOT/FT, YARD, MIL). Cititorul lucrează direct la mărimea reală. Fișierele în mm, cm, dm, m și km urmează exact drumul de dinainte. | `Lapin.Ifc/StepBreps.cs` `LengthUnit`, `UnitSize`, începutul lui `ReadSolids` | `StepUnitsTests` (3: unitatea din context, piciorul din măsura lui, aceeași piesă în inchi și în mm dă aceleași triunghiuri) |
| E2 | c2a7dac52 | medie | **Un tip de piesă adus întâi parametric (contractul 1.6), apoi din nou ca corpuri fixe (1.5), păstra parametrii, teșiturile, schițele și mărimile vechi** lângă corpul nou. `Defined` rula numai când era dată o definiție. | `Lapin.Studio/ExtensionParts.cs` | `ExtensionPartsTests.A_parametric_type_brought_in_again_as_fixed_bodies_keeps_nothing_of_its_definition` |
| E3 | c2a7dac52 | minoră | **O definiție care nu se construia** (o teșitură pe o muchie inexistentă) lăsa totuși în proiect materialele ei, nefolosite. Asta contrazicea regula „nimic pe jumătate”. Materialele sunt făcute acum doar după ce verificarea trece. | idem | `A_definition_that_does_not_build_makes_none_of_its_materials` |
| E4 | c2a7dac52 | minoră spre medie | **`IPartImports.Evaluate` ignora o valoare pentru un parametru pe care definiția nu-l are:** o cheie scrisă greșit măsura valorile implicite, fără niciun semn. Acum e refuzată cu „The part has no parameter…”, ca la `studio.setPartValues`. | idem | `A_definition_measured_with_a_value_for_no_parameter_is_refused` |
| E5 | 9f94288e4 | medie | **Un nivel putea măsura 0 m² în sumarul clădirii.** Când `BuildingSpace` scoate un perete (rol „site”, un gard sau un zid de grădină), reface spațiul liber al nivelului. Îl refăcea însă numai din pereții nivelului, nu și din pereții altor niveluri care trec prin planul lui, așa cum îi ia `RoomBounds` (de exemplu un perete pe două niveluri, pus pe cel de jos). Conturul se prăbușea și nivelul ieșea cu aria brută, amprenta și volumul 0. Era greșită și amprenta schemelor de arii. Pereții celorlalte niveluri sunt luați acum prin `NearReads.AtLevel`, numai pe ramura refacerii, deci cazul obișnuit nu costă nimic în plus. | `Lapin.Architecture/BuildingWalls.cs` `BuildingSpace`; `NearReads.Past` | `BuildingSummaryTests.A_site_wall_left_out_keeps_the_walls_of_the_storey_below_that_rise_through_the_storey` (înainte 0, acum 80) |
| E6 | 11bd4e74b | medie | **O fundație ștearsă rămânea numită în săpăturile ei** (lista `footings` a săpăturii și a decopertării). După ștergerea ultimei fundații, săpătura rămânea în model fără să construiască nimic, dar apărea în tabele și în IFC. E aceeași problemă ca la parasolarul din I2 (28.12). Acum lista e curățată în același pas de undo, iar săpătura rămasă fără fundații se șterge odată cu ultima. E o alegere de comportament, după precedentul parasolarului. | `Lapin.SiteWorks/ExcavationServices.cs` `ExcavationFootingsGoing`, înregistrat în `SiteWorksModule.cs` | `ExcavationTests.A_footing_deleted_leaves_its_excavations_list_and_the_excavation_goes_with_its_last_footing`; noul scenariu permanent `InvariantSweepExcavationTests.Foundations_under_walls_and_their_excavations_on_a_terrain` (pereți, fundații sub pereți, săpături cu decopertare pe teren, actualizare, refacere ca groapă, salvare și redeschidere, IFC dus-întors, fiecare ștergere). Înainte de reparație, scenariul găsea exact cele două referințe moarte. |
| E7 | 071fdab9f | minoră | **Felul săpăturii schimbat în Properties lăsa numele și tipul IFC vechi.** Un „Foundation trench 1” devenit groapă rămânea cu numele vechi și `PredefinedType` TRENCH, iar IFC-ul scria o groapă cu ObjectType „Trench”. Acum numele și tipul se schimbă, ca la o săpătură așezată din nou. Un nume dat de utilizator rămâne; „auto” e tot hotărât la construire. | `Lapin.SiteWorks/ExcavationCommands.cs` `Update` | `ExcavationTests.A_kind_changed_on_an_excavation_renames_it_and_sets_its_ifc_type` |
| E8 | a716eacfc | medie | **Axele unui caroiaj fixat (Pin) se mutau și se ștergeau totuși.** c2e253061 păzea doar `element.transform` și `element.delete` pe `grid#tag`. Comenzile axelor, cele pe care le trimite interfața, nu verificau fixarea: `drafting.updateAxis` cu capete noi (câmpurile din Properties și cota tastată între axe), `moveAxisEnds`, `alignAxes`, `removeAxis` și `makeGrid` cu `replace`, care ștergea tot caroiajul. Acum sunt refuzate. O etichetă nouă și adăugarea unei axe rămân permise, cum sunt parametrii unui element fixat. | `Lapin.Drafting/DraftingModule.cs` | `PinTests.A_pinned_grids_axes_are_not_moved_lined_up_nor_removed_by_the_axis_commands_but_are_renamed` |
| E9 | a716eacfc | medie | **Redenumirea sau renumerotarea unei axe rupea legătura elementelor blocate pe ea.** `Grids.Retag` urmărea doar capetele cotelor (`{kind: grid}`), nu și blocajele pe axă (`{kind: axis, gridId, tag}`), așa că `Pins.FollowAxis` nu mai muta elementele după axă. | `Lapin.Drafting/Grids.cs` `Retag` | `PinTests.An_element_linked_to_an_axis_follows_it_after_the_axis_is_renamed_or_renumbered` |
| E10 | de74cab90 | medie | **`studio.moveSub` ignora o linie fixată:** o linie fixată peste o față era alunecată sau, ridicată în coamă, absorbită (ștearsă). La fel erau șterse și liniile tăiate printr-un capăt de coamă ales. | `Lapin.Studio/StudioModule.MoveSub.cs` | `StudioMoveSubTests.A_pinned_line_across_a_face_is_neither_slid_nor_absorbed_by_a_move` |
| E11 | de74cab90 | minoră | **Colțuri urcate 0,25 și coborâte 0,25** se contopeau într-un pas „Move edge 0.00 m” care nu făcea nimic, dar rămânea în istoria solidului. Acum pasul dispare, iar Undo aduce înapoi pasul de 0,25. | idem | `A_move_undone_by_the_next_move_of_the_same_corners_leaves_no_step` |

Fiecare test nou a fost văzut picând pe codul vechi, înainte de reparație. Formatul fișierului nu se schimbă, iar proiectele vechi nu au nevoie de un `IProjectUpgrade`: niciun câmp stocat nu e nou.

**Ce văd proiectele existente:**
- după E6, o săpătură care numea doar fundații deja șterse rămâne în model până la următoarea ștergere a unei fundații (nu e curățată la deschidere);
- după E1, o piesă STEP în inchi adusă înainte rămâne cum a fost adusă; numai importurile noi ies la mărimea reală.

## Propuneri și bănuieli, fără cod (ordonate după valoare / efort)

| # | Ce | Dovada | Gravitate | Mărime | Stare |
|---|---|---|---|---|---|
| P1 | **Un solid Studio fixat primește totuși `studio.moveSub` și `studio.pushPull`.** Regula fixării spune „capetele și conturul nu se trag”, dar și că parametrii se schimbă, iar interfața ascunde mânerele unui element fixat. | sondă în firul C: ambele comenzi trec pe un solid fixat | medie | ~5 rânduri + un test | **de decis:** refuzăm? |
| P2 | **O săpătură refăcută pe o parte din fundațiile ei** (`excavationFromFoundations` cu doar unele dintre ele) își rescrie lista cu acea parte, așa că fundațiile lăsate afară își pierd săpătura fără niciun mesaj. Pe deasupra, casele sunt grupate după argumentele date, nu după spațiul de lucru și panta săpăturii existente. | citire, `ExcavationCommands` | medie | mică | **de decis:** comportamentul dorit |
| P3 | **Sumarul clădirii și schemele de arii nu țin minte nimic:** `BuildingSpace` nu e pus în cache, iar `AreaPlans.Evaluate` calculează un `BuildingSummary` întreg pentru fiecare schemă a cărei formulă numește `building.*`. Pe un model mare, asta e o trecere prin toți pereții pentru fiecare schemă. | citire; nemăsurat cu `perf:guard` | medie (performanță) | medie: un `RevisionCache` pe nivel | propus |
| P4 | **`updateExcavation` primește o umflare peste 3 și adâncimea 0,** deși clasa spune 1–3 și cel puțin 0,01. `SpecOf` ridică adâncimea la 0,01, dar umflarea nu are limită de sus, deci volumele afânate pot ieși oricât de mari. | citire | minoră | ~10 rânduri | propus |
| P5 | **Două săpături pot avea același nume:** una nouă se numește după „câte sunt de felul ei + 1”, așa că după o ștergere numele se repetă („Foundation trench 2” de două ori). | citire, `ExcavationCommands.Upsert` | minoră | ~10 rânduri | propus |
| P6 | **`BuildingSummary.Read` face `o["switches"]?[k]`,** care aruncă o excepție dacă `switches` a fost scris ca altceva decât un obiect, printr-un `element.update` brut. | citire | minoră | 1 rând | propus |
| P7 | **Regula corpurilor mici ratează plăcile subțiri rotite.** `IfcModel.SmallestExtent` măsoară cutia aliniată la axe, așa că o placă subțire înclinată pare mare: e corectă, dar aproximată la 1 mm în loc de mai fin. | citire, `IfcAdvanced.cs` | minoră | 1–2 ore: cea mai mică întindere după axele principale ale punctelor | propus |
| P8 | **Un B-rep avansat dintr-un `IfcMappedItem` scalat** e aproximat la mărimea sursei, nu la cea din lume: mai grosier decât cere regula dacă harta mărește, mai fin dacă micșorează. E dinainte de decizia 5283 și e rar. | citire, `IfcModel.Operator` | minoră | ~2 ore + un test | propus |
| P9 | **Reimportul unui tip de piesă poate rămâne aplicat pe jumătate:** o `CommandException` aruncată după `Parts.Update`, în ramura de actualizare din `ImportType`, e prinsă pe tip. Definiția rămâne actualizată, dar tipul lipsește din `made` și eticheta lui nu e rescrisă. Nu am găsit o intrare reală care s-o declanșeze. | citire | medie, nedovedită | mică | bănuială |
| P10 | **`Remap`-ul extensiei e luat drept schimbarea utilizatorului,** așa că un import ulterior nu mai actualizează acel nume sau acea clasă. Poate fi intenționat: documentația numește „al utilizatorului” un profil aplicat din nou. | citire | minoră | mică | **de decis** |
| P11 | **Axe și linii:** `Pins.FollowAxis` mută elementele blocate doar cu deplasarea mijlocului axei, deci o axă rotită le duce doar în lateral. Un element blocat pe o axă ștearsă rămâne cu un `lockedTo` care nu mai numește nimic. La `moveSub`, o linie aleasă nu e verificată față de solidul numit de `id` (e verificat doar planul ei), dar nicio cale din interfață nu ajunge acolo. | citire | minoră | mică fiecare | propus |
| P12 | **`DrawingDates.Read` cu un tipar propriu** încearcă toate zilele dintre acum 3 ani și peste 2 ani (~1826 de scrieri) la fiecare citire a unei date tastate pe o planșă. O dată mai veche de 3 ani nu se mai citește și rămâne cum a fost tastată, în tiparul proiectului, nu al câmpului. | citire, `DrawingDates.cs:129–135` | minoră | mică: un parser pe tokenii tiparului | propus |
| P13 | **Teste care depind de calendar:** cel din `CdeReferencesTests` a picat pe 02.01.2027 și a fost reparat de 452c27e13. O regulă de lint (niciun `validUntil` fără `today` în teste) ar prinde următorul. | suita | minoră | mică | propus |

**Citite sau sondate fără bug găsit:**
- **`Chords.cs`:** `ForBody` și `Scope`, valori NaN, zero și negative, imbricarea; valoarea asincronă trece în `Parallel.For` și e restabilită la ieșire și la excepție.
- **STEP:** `MeshOrientation.Outward`, plasările, golurile și culorile din `StepBreps`, `StepProducts.Read`, `StepImport.Run` (un singur pas de undo). 180 de copii trunchiate sau stricate ale fixture-urilor nu au dat nicio excepție neprinsă.
- **`ExtensionParts`:** `Types`, `Check`, `Pose`, `RemoveMissing`.
- **Săpături:** piesele, gropile, intersecția cu terenul, `NearReads`, cantitățile, `TemporaryLives` și `TaskLives`, tăietura terenului.
- **`FootingsUnderWalls` și `BuildingSummary`:** setările, suprascrierile, `UnderRoof`, pantele, valorile IFC în radiani și metri.
- **`moveSub`:** intrările NaN, prea mari sau care prăbușesc solidul sunt refuzate curat; alegerile duble se mută o singură dată; `dryRun` nu scrie nimic.
- **`Pins.Owners` și `RefuseParts`** pe `element.transform`, `delete` și `align`; `PushedThrough` (3ec629127).

## Rulat

- **Fiecare reparație:** testele filtrate ale zonei ei, pe firul ei (77 pentru STEP și piese; 147 și 672 pentru săpături, sumar, camere și invarianți; 145 pentru `moveSub`, Pin și caroiaje). Toate trec.
- **Suita completă, o dată,** pe toate reparațiile după rebase pe main (aceleași surse ca 1e6d81b8e): 11.298 de teste trec, 48 sunt sărite (aceleași) și unul pică.
  - Testul căzut e `SurveyMergeTests.A_large_survey_is_joined_in_the_band_alone_and_faces_go_by_their_own_points`, un test de timp (sub 60 s) adus azi de PR-ul #392: a durat 1 min 48 s cu mașina încărcată de alți agenți. Nu atinge codul acestor reparații. Rularea lui singur nu s-a făcut: slotul engine a rămas ocupat de alte lucrări peste 30 de minute.
- **Nerulat:** `pnpm perf:guard`. Reparațiile nu ating vederea 3D și nici construirea elementelor, în afară de `BuildingSpace`, care costă în plus doar pe ramura cu un perete scos.
