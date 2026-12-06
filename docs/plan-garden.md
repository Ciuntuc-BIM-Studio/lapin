# Grădina și ferma mică: „test-fit 5D” (propus, decizia 1003)

Stare: **G1 făcut** (03.12.2026), **G2a (solarii și sere) făcută** (05.12.2026, decizia 1137, §8), întâi în extensia `../lapin-garden` (`ro.ciuntucbimstudio.garden`, nepublicată); **integrată în lapin-pro ca modulul deschis `garden`** (06.12.2026, decizia 1232, §9), în ediția `lapin`, gratuit, experimental și necomercial; G2–G7 propuse; răspunsurile lui Ionuț în §6. Cerut de Ionuț: specii uzuale de legume (porumbul inclus) și flori, un design al grădinii după climă, umbrire, sol și compatibilitatea plantelor, și predicția producției și a consumului de apă pe sezon; un fel de test-fit 5D pentru grădină și fermă.

## 1. Ținta

Utilizatorul desenează pe sit straturi, rânduri sau parcele și alege culturile. Lapin îi spune:
- dacă locul se potrivește culturii (ore de soare pe strat, după umbra clădirilor, a copacilor și a terenului; zilele fără îngheț; pH-ul și textura solului);
- vecinii buni și răi, cu tăria dovezii;
- calendarul (semănat, răsaduri, plantat, recoltat), după datele de îngheț ale locului;
- apa pe zi și pe sezon (litri pe strat), și producția așteptată (kg pe strat), indicative;
- cât costă și cât lucru cere (modulul `cost`, planificarea).

„5D” aici: geometria grădinii + timpul (sezonul, rotația pe ani) + costul și producția.

## 2. Ce există deja în Lapin

- Plantele și zonele de plantare (`LapinPlanting` → `IfcGeographicElement` VEGETATION, `Plantings.cs`), cu specii, densitate și sămânță; tabelul de plantare (`PlantingSchedule.cs`); simbolurile în plan.
- Terenul (TIN, pante), soarele (`Sun.cs`, formulele NOAA), umbrele; studiile de soare rămân în Atrium (decizia din 26.11.2026), dar orele de soare pe o suprafață sunt un calcul de motor.
- Vegetația detaliată în vederea realistă (decizia 983, `ui/src/viewport/vegetation.ts`): un fel nou de plantă (rând de legume, porumb, flori) e un generator în plus acolo.
- `cost` și `planning` pentru 5D și 4D.

## 3. Date și modele (cercetare, 03.12.2026)

Regula: ce se livrează în aplicație sau se portează e permisiv (MIT, BSD, Apache, CC0, CC-BY cu atribuire); ce e copyleft sau necomercial rămâne doar referință. Ce scrie „neverificat” trebuie confirmat înainte de folosire.

| Ce | Sursa | Licența | Hotărârea |
|---|---|---|---|
| Atributele culturilor | tabelul propriu al lui Lapin (~60–80 de culturi uzuale: distanțe, înălțime, zile până la recoltă, soare, îngheț, pH, Kc pe faze), din surse publice și FAO-56 | al nostru, marcat indicativ, editabil | **de scris** |
| | USDA PLANTS | domeniu public (neverificat) | sursă pentru tabel, slabă la legume |
| | Trefle | datele CC-BY 4.0, codul AGPL | datele cu atribuire, codul niciodată |
| | FAO EcoCrop / GAEZ v4 | nedeclarată pentru EcoCrop | referință până confirmă FAO |
| | OpenFarm (închis 04.2025, repo arhivat) | cod MIT, date CC0 după un fork (neverificat) | doar dacă există o arhivă CC0 confirmată |
| | PFAF, Practical Plants, Growstuff | comercial / BY-NC-SA / BY-SA | doar referință |
| Compatibilitatea | tabel propriu, fiecare pereche cu „dovadă: studiată / tradițională” | al nostru | **de scris**; listele publice sunt mai mult folclor; dovezi există pentru leguminoase + cereale („trei surori”), culturi capcană (crăițe și nematozi), umbra plantelor înalte |
| | Wikipedia, ghidurile universităților | CC-BY-SA / nedeclarată | doar referință |
| Apa | FAO-56 (Allen et al., 1998): ET0 Penman-Monteith, Kc pe faze, bilanțul apei în sol | metoda e liberă, valorile Kc sunt fapte citate | **reimplementat în C#**; radiația pe strat scade cu umbra calculată de Lapin |
| Producția | SIMPLE (Zhao et al. 2019, Eur. J. Agron. 104:97–106): 13 parametri pe cultură, pas zilnic, căldură, secetă, CO₂ | metodă publicată; parametrii a 14 culturi în articol | **reimplementat după articol**: pe măsura unei grădini, pornește de la radiație, deci umbra intră direct |
| | AquaCrop (FAO / KU Leuven) și AquaCrop-OSPy | BSD-3 / Apache-2.0 | mod „detaliat” pentru culturi de câmp (porumbul), port permis |
| | DSSAT | BSD-3 | referință, prea greu pentru o grădină |
| | WOFOST/PCSE, APSIM | EUPL / necomercial | doar referință |
| Clima | Open-Meteo (istoric, ERA5) | datele CC-BY 4.0; API-ul gratuit doar necomercial (neverificat pentru o aplicație MIT gratuită); serverul AGPL | cu atribuire, cerut de pe calculatorul utilizatorului; de lămurit „comercial” |
| | PVGIS (JRC): radiație, an meteorologic tipic | reutilizare cu atribuire | da |
| | ERA5 / Copernicus | atribuire, comercial permis | da |
| Solul | SoilGrids 2.0 (ISRIC): pH, textură, carbon, 250 m | CC-BY 4.0 (de reverificat) | implicit; utilizatorul îl înlocuiește cu analiza lui |
| | ICPA SIGSTAR-200, ESDAC | contract / înregistrare | doar referință |
| Îngheț și zone | calculate pe loc din minimele zilnice pe 30 de ani (Open-Meteo/ERA5) | | **în locul unei hărți**; în România culturile calde după mijlocul lui mai (Sfinții Mihail și Gavril / sfinții de gheață) |

Aplicații de studiat pentru interfață (fără cod): GrowVeg / Garden Planner (standardul: straturi trase cu mouse-ul, cercuri de distanță, date de îngheț după loc, succesiune, rotație), Tend; LiteFarm (GPL-3.0), farmOS (GPL), Kitchen Garden Aid 2 (GPLv3), Garden OS (licență necunoscută).

Culturi uzuale în România, pentru tabelul de pornire: roșii, ardei, vinete, castraveți, fasole, cartofi, ceapă, usturoi, varză, morcovi, pătrunjel, mărar, salată, dovlecei, dovleci, porumb, floarea-soarelui. Flori: crăițe, gălbenele, cârciumărese, petunii, trandafiri, lalele, lavandă.

## 4. Modelul

- Un **strat** (sau rând, parcelă): o clasă Lapin cu `exportAs` `IfcGeographicElement` (ca plantarea), un contur, cultura sau culturile pe zone, distanțele, data plantării, irigația. Exemplarele se așază determinist, ca la plantare.
- O **cultură**: o intrare în biblioteca de culturi, ca speciile plantărilor; cele livrate sunt indicative, utilizatorul le editează și adaugă (regula din `plan-user-extensibility.md`: cele codate rămân implicite).
- Locul: clima și solul ale proiectului, cerute o dată și ținute în proiect (fără rețea la deschidere), înlocuibile de utilizator.
- Derivat la cerere, nestocat: orele de soare pe strat, apa, producția, calendarul, compatibilitatea.

## 5. Etapele propuse

- **G1. Straturi și culturi** (făcut 03.12.2026: 74 de culturi, straturi, rânduri și parcele de câmp, tabelul Garden schedule, generatoarele de legume, porumb și flori prin SDK 1.2). Stratul, biblioteca de ~60 de culturi, distanțele și numărătoarea, simbolurile în plan, rânduri de legume și porumb în vederea realistă (generatoare noi în `vegetation.ts`), tabelul (cultură, plante, arie).
- **G2a. Solarii și sere simple** (făcută pe ramura `greenhouses`, 05.12.2026, decizia 1137, §8): un configurator de solarii și sere, cu straturile de sub ele marcate „protejate”.
- **G2. Calendarul.** Datele de îngheț ale locului, semănat / plantat / recoltat pe cultură, succesiunea pe strat, rotația pe ani (familii de plante).
- **G3. Soarele și locul.** Orele de soare pe strat din umbrele modelului (pe zile, pe sezon), potrivirea cu nevoile culturii, colorată în plan; solul (SoilGrids sau analiza utilizatorului) față de pH-ul culturii.
- **G4. Vecinii.** Tabelul de compatibilitate cu tăria dovezii, avertismente în plan, plus efectele fizice din geometrie (umbra plantelor înalte, înălțimea).
- **G5. Apa.** ET0 FAO-56 din clima locului, Kc pe faze, radiația scăzută de umbră, bilanțul solului; litri pe zi și pe sezon pe strat, necesarul de irigație.
- **G6. Producția.** SIMPLE pe strat (kg, indicativ), cu umbra și apa din etapele de mai sus; AquaCrop ca mod detaliat pentru porumb și culturi de câmp.
- **G7. 5D.** Costul (semințe, răsaduri, apă, ore de lucru) în `cost`, producția față de consum, lucrările în `planning`.

## 6. Întrebări pentru Ionuț

1. Modul: deschis (în `civil` sau un modul nou `garden`), sau premium (ferma, predicțiile)?
2. Prima țintă: grădina de legume de lângă casă, sau și ferma mică (hectare, porumb în câmp)?
3. Datele climei: e acceptabil ca Lapin să ceară date de la Open-Meteo / PVGIS de pe calculatorul utilizatorului, cu atribuire? (De lămurit dacă API-ul gratuit Open-Meteo e permis unei aplicații gratuite.)
4. Biblioteca de culturi: o scriem noi (indicativă, editabilă), cu ce culturi pe lângă lista de mai sus?
5. Compatibilitatea: arătăm și perechile doar tradiționale (marcate așa), sau doar cele studiate?
6. Unitățile și calendarul: zonele românești (câmpie, deal, munte) ca preset, peste datele calculate?

### Răspunsurile (Ionuț, 03.12.2026)

1. **O extensie gratuită în store**, marcată **experimentală** și **fără scop comercial** (`docs/plan-extensions.md`). Codul stă într-un repo propriu, ca `../lapin-convergeifc`; în lapin-pro intră doar cârligele de care are nevoie, iar modulele deschise nu depind de ea.
2. **Grădina și ferma mică** (parcele de câmp, porumbul în rânduri), nu doar grădina de lângă casă.
3. **Da, datele climei de la Open-Meteo**, cerute de pe calculatorul utilizatorului, cu respectarea termenilor lor: API-ul gratuit doar pentru uz necomercial (extensia e gratuită și necomercială), limitele de apeluri, atribuirea CC-BY 4.0 vizibilă în extensie („Weather data by Open-Meteo.com”, cu legătura). Cererile se țin în proiect, ca să nu se repete. Termenii se recitesc la publicare.
4. **Culturile uzuale în România** (lista din §3), marcate indicative, editabile.
5. **Da, și perechile tradiționale**, marcate „tradițională” lângă cele „studiate”.
6. **Da, zone românești gata făcute** (câmpie, deal, munte) ca preset, peste datele calculate pe loc; utilizatorul alege presetul sau datele locului.

## 7. Surse

- R. G. Allen, L. S. Pereira, D. Raes, M. Smith, *Crop evapotranspiration*, FAO Irrigation and Drainage Paper 56 (1998).
- C. Zhao et al., „A SIMPLE crop model”, *European Journal of Agronomy* 104 (2019) 97–106.
- AquaCrop (FAO, KU Leuven), BSD-3; AquaCrop-OSPy, Apache-2.0.
- ISRIC SoilGrids 2.0; Open-Meteo; PVGIS (JRC); ERA5 (Copernicus).

## 8. Etapa G2a: solarii și sere simple (decizia 1137, 05.12.2026)

Cerut de Ionuț: „șabloane noi pentru grădină: un configurator de solarii și sere simple”. Făcută în extensie (ramura `greenhouses` din `../lapin-garden`), cu două cârlige generale în lapin-pro (ramura `r1205/garden-sdk`).

**Tipurile.** O bibliotecă de tipuri ca biblioteca de culturi: tipurile lui Lapin (indicative, mărimi uzuale în România) și tipurile proiectului (resurse `LapinGreenhouseType`; una cu cheia unui tip livrat îl înlocuiește), export și import JSON (`lapin-garden-greenhouses`). Patru feluri: solar cu arc rotund (semicerc când înălțimea arcului e jumătate din lățime, altfel semi-elipsă), solar gotic (două arce care se întâlnesc în vârf, cu panta la vârf dată), seră în două ape (pereți verticali) și seră lipită de perete (o apă, spatele pe perete). Tipurile livrate: solar 6 × 20 m arc rotund la 1,5 m (arce Ø40 × 1,5), solar 4 × 10 m eliptic la 1 m, solar gotic 8 × 30 m la 2 m cu laterale rulabile și folie dublă, seră 3 × 4 m în două ape din policarbonat 4 mm, seră 3,2 × 6 m din sticlă pe lemn, seră lipită de perete 2 × 4 m.

**Parametrii.** Lățime, lungime (ale tipului, iar exemplarul desenat le are pe ale lui), înălțimea la vârf (la spate pentru cea lipită), picioare drepte sau pereți laterali, panta la vârf a arcului gotic, distanța dintre arce sau cadre; profilele (țeavă rotundă Ø × perete, țeavă rectangulară, lemn) pentru arce sau cadre, pentru pane, talpă și tocurile ușilor, pentru contravântuiri și ramele ferestrelor; numărul de pane (la solar cu cea de coamă, la seră pe fiecare apă pe lângă streșini și coamă), deschiderile contravântuite la fiecare capăt; învelitoarea (folie de polietilenă simplă sau dublă cu grosimea ei, îngroparea la picior și petrecerea peste cadrele de capăt; policarbonat cu grosimea și foaia 2,1 × 6 m; sticlă cu geamul 0,6 × 1,2 m); ușile în fiecare capăt (număr, lățime, înălțime, batante sau glisante); aerisirea (laterale rulabile până la o înălțime, ferestre în acoperiș, ferestre în fiecare fronton); ancorarea (țăruși cu adâncimea lor, talpă pe țăruși, fundație continuă cu lățimea și adâncimea ei); orientarea e a exemplarului (rotația lui, uneltele Move, Rotate, Mirror prin `IElementPlacement`).

**Desenarea.** Site → Garden → **Greenhouse**: două puncte pe o latură lungă, al treilea pe partea pe care stă (lățimea); dreptunghiul se vede cât se mișcă cursorul. La seră lipită de perete, latura desenată e spatele. În Properties, cât timp unealta e activă: tipul și previzualizarea motorului. Mânere la mijlocul capetelor (lungimea) și al laturilor (lățimea), cealaltă latură stă pe loc. Stă pe teren (`IGround`, cel mai jos punct sub colțuri), altfel pe etaj.

**Configuratorul.** **Greenhouse types**: lista pe feluri, câmpurile felului ales, salvarea în proiect, „înapoi la valorile lui Lapin”, tip nou dintr-un fel, import și export. Previzualizarea (plan, secțiune, 3D) e a motorului: `types.preview` (decizia 529) construiește tipul nesalvat cu comanda modulului într-un proiect de lucru, prin `ITypePreview`-ul extensiei, deci e același cod ca elementul (principiul configuratorului).

**Geometria.** Fiecare arc sau cadru, pană, contravântuire, toc de ușă și ramă de fereastră e o parte a lui; arcele urmează regula `Chords` (coarde la cel mult 1 mm de arc, iar secțiunea țevii cu îngăduința pentru bare subțiri). Învelitoarea e o suprafață subțire peste arce, la capete în afara cadrelor de capăt, cu un material „văzut prin” (transparența materialului, făcut odată cu el). Țărușii sub fiecare picior, sau fundația sub laturi și capete. În plan: conturul, arcele sau cadrele, coama, ușile cu deschiderea lor (batantă: foaia și arcul; glisantă: foaia și săgeata), ferestrele din acoperiș punctate; desenat după simbol, oricât de înalt (`PlanBySymbol`), și pe planurile de situație.

**Straturile.** Un strat al cărui mijloc e sub un solar sau o seră e **protejat**: derivat la cerere (`garden.bed` dă `protected` și solarul), nestocat, pentru calendarul și înghețul etapelor următoare. **Fill with beds**: straturi de-a lungul ei, late cât spui, cu poteci între ele, la o margine de laturi (0,3 m la solar, 0,1 m la seră) și la o potecă de capete, toate într-un singur pas de undo.

**Ce măsoară** (derivat, nestocat, marcat indicativ): numărul de arce sau cadre și lungimea unuia, elementele pe rol și profil cu lungimea și masa lor (oțel 7 850 kg/m³, lemn 500 kg/m³), folia (lățimea foii peste arc cu îngroparea, rola de comandat din lățimile uzuale 4–16 m, aria cu petrecerile și capetele, înmulțită cu straturile de folie) sau plăcile (bucățile în care se taie fiecare față și foile din care ies, cele mai lungi întâi), ușile, ferestrele, țărușii, fundația, aria acoperită, volumul de aer, straturile de sub ea. În Properties, în cantitățile `Lapin_GreenhouseQuantities` și în două tabele: **Greenhouse schedule** (unul pe rând) și **Greenhouse members** (pe rol și profil, cu totalurile pe profil). Pentru solarul de 6 × 20 m la 1,5 m: 15 arce la 1,43 m, un arc de 9,42 m, folie de 10,02 m lățime (rola de 12 m), 242,4 m² cu îngroparea și petrecerile, 120 m² acoperiți, 283 m³ de aer, 30 de țăruși. Sera de 3 × 4 m: 5 cadre, 12 plăci de policarbonat din 5 foi de 2,1 × 6 m.

**IFC.** `IfcElementAssembly` USERDEFINED cu ObjectType „Polytunnel”, „Gothic polytunnel”, „Gable greenhouse” sau „Lean-to greenhouse”, cu părțile ca elemente proprii (IfcRelAggregates): arcele `IfcMember` USERDEFINED „Hoop” (cadrele „Frame”), panele `IfcMember` PURLIN, contravântuirile BRACE, talpa și barele de rulare `IfcMember` USERDEFINED, folia `IfcCovering` ROOFING peste arce și CLADDING la capete (policarbonatul și sticla `IfcPlate` SHEET), ușile `IfcDoor` DOOR, ferestrele `IfcWindow` SKYLIGHT și WINDOW, țărușii `IfcDiscreteAccessory` USERDEFINED „Ground anchor”, fundația `IfcFooting` STRIP_FOOTING. De ce așa: un solar nu e o clădire (fără IfcBuilding și etaje proprii) și nici un singur proxy: e un ansamblu de elemente pe care un deviz sau un alt program le numără (arce, folie, uși), exact ce face IfcElementAssembly cu părțile lui. GlobalId-ul fiecărei părți vine din cel al solarului și din cheia părții (`hoop:3`), deci rămâne la o schimbare de parametri (arcele care rămân își păstrează id-urile, testat).

**Cârligele din lapin-pro.** Contractul **1.4**: `GeometryPart.Ifc` (`PartIfcClass`), clasa IFC a unei părți spusă de modulul care o face, înaintea tabelului de chei al exportului (în care o extensie nu poate adăuga); o clasă pe care schema n-o are devine proxy numit, un tip predefinit pe care clasa nu-l are devine USERDEFINED. SDK **1.3**: `TypePreview`, previzualizarea configuratoarelor de tipuri, pentru pluginurile extensiilor. Restul (`ITypePreview`, `IElementPlacement`, `IScheduleSource`, `PlanBySymbol`) era deja deschis extensiilor.

**Teste.** Motorul: solarul 6 × 20 la 1,5 m (15 arce, arcul de 3π m în coarde, folia cu îngroparea și petrecerile, rola, aerul, țărușii), sera 3 × 4 (5 cadre, 12 plăci din 5 foi, aria capătului 6,9 m²), secțiunile celor patru feluri, GlobalId-urile stabile la lungime și distanță schimbate, un pas de undo pe comandă (adăugare, schimbare, Fill with beds, tip), biblioteca de tipuri, desenarea din ambele părți și oglindirea seră lipite, straturile protejate și tabelele, părțile și planul pe teren, previzualizarea configuratorului; lapin-pro: `PartIfcClassTests`. Interfața: ajutoarele pure (câmpurile pe fel, profilele, fișierul de tipuri, dreptunghiul, mânerele), pluginul încărcat de aplicație, testul cap-coadă cu pachetul semnat de test.

### Întrebări deschise, cu răspunsurile recomandate

**Răspuns (Ionuț, 05.12.2026): se iau toate răspunsurile recomandate de mai jos.**

1. **Tipurile: resurse ale extensiei (ca la culturi) sau tipuri IFC adevărate (`IfcElementAssemblyType` legat prin IfcRelDefinesByType)?** Recomandat: resurse acum, ca biblioteca de culturi și exportul ei JSON; tipul IFC când exportul va ști să scrie tipul unui ansamblu de extensie (o etapă mică în lapin-pro).
2. **Arcele: o parte pe arc (un `IfcMember` fiecare, id-uri stabile) sau o singură parte cu copii (`Unit` + `Instances`)?** Recomandat: o parte pe arc, cum e acum; la 15 arce, copiile mai grosiere pentru ecran (MeshSimplify) costă cel mai mult dintr-o comandă (aici ~1,3 s, dar mașina era foarte încărcată). Dacă se simte lent la solarii mari, copii ale unui singur arc, cu IFC-ul tot pe arce.
3. **Valorile livrate** (profile Ø40 × 1,5 la 6 m, Ø60 × 2 la solarul gotic, folie 180 µm, țăruși 0,6 m, foi de policarbonat 2,1 × 6 m, geam 0,6 × 1,2 m, lățimile de folie 4–16 m): le confirmi sau le înlocuiești cu ale furnizorilor tăi? Recomandat: rămân indicative și editabile; nu e un calcul structural (vânt, zăpadă), și textul o spune.
4. **Ușile pe frontoane: doar pe capete, sau și pe laturi (la sere mari)?** Recomandat: doar pe capete în G2a; o ușă laterală la G2b, împreună cu ferestrele laterale.
5. **Straturile „protejate” după mijlocul stratului sau după tot conturul?** Recomandat: după mijloc (simplu și previzibil); un strat care iese pe jumătate de sub solar e o greșeală de desen pe care o va semnala calendarul.
6. **Fill with beds: și o potecă pe mijloc la solarii late (8–10 m), sau doar straturi egale cu poteci între ele?** Recomandat: straturi egale cu poteci între ele, cum e acum; potecile se văd și se pot muta straturile cu mânerele lor.
7. **Desenarea prin formule sau prin desen** (regula `plan-user-extensibility.md`): profilul arcului desenat de utilizator ca schiță? Recomandat: da, într-o etapă viitoare, un fel „după schiță” lângă cele patru codate, care rămân implicite.

## 9. Integrată în Lapin (decizia 1232, 06.12.2026)

Hotărârea lui Ionuț (06.12.2026): grădina trece din extensia de store în aplicație, ca **modul deschis `garden`**, ca să intre în următoarea versiune. Răspunsul 1 din §6 (o extensie în store) se schimbă doar în ce privește livrarea: rămâne **gratuită, experimentală și necomercială**, cu valori orientative și avertismentul în interfață, iar extensia nu se mai publică.

- **Motorul:** `engine/src/Modules/Site/Lapin.Garden` (`module.json`: `garden`, `requires: ["core"]`), codul extensiei mutat neschimbat: aceleași comenzi (`garden.addBed`, `updateBed`, `setCrop`, `importCrops`, `removeCrop`, `addGreenhouse`, `updateGreenhouse`, `fillGreenhouse`, `setGreenhouseType`, `importGreenhouseTypes`, `removeGreenhouseType`), aceleași interogări, clase (`LapinGardenBed`, `LapinGardenCrop`, `LapinGreenhouse`, `LapinGreenhouseType`), atribute, maparea IFC și GlobalId-uri, deci proiectele făcute cu extensia se deschid neschimbate, fără `IProjectUpgrade`; la următoarea salvare modulul e scris ca al lui Lapin, fără extensie. Comenzile lui sunt acum ale unui modul inclus: un invitat-editor al unei sesiuni partajate le poate rula, ca pe celelalte (refuzul era doar pentru codul extensiilor, decizia 1005).
- **Interfața:** `ui/src/modules/garden`, fișierele pluginului cu importurile din `@lapin/sdk` înlocuite cu ale aplicației (`engine/session`, `app/store`, `i18n`, `engine/files`, `TypePreview`, `addPlantKind`, `addPlantSource`); dialogurile se încarcă la prima deschidere (`lazyPart`). Scurtăturile extensiei GB, GR și GP se ciocneau cu ale aplicației (Grade between, axa, grupul): acum GD (strat), GW (rând), GF (parcelă); GH (seră) rămâne. Frazele extensiei (187 noi, 13 modele) au intrat în cele 16 limbi din `ui/src/i18n`; „extension” din avertisment a devenit „module”.
- **Extensia instalată alături:** motorul o lasă oprită la pornire, cu motivul („Its module „garden” has the id of a module Lapin has already (built in): Lapin's own is used, and this extension can be uninstalled.”); regula exista deja (id-urile modulelor incluse sunt rezervate), doar mesajul e nou. SDK-ul extensiilor (1.2, 1.3) și contractul 1.4 rămân neschimbate pentru alte extensii.
- **Open-Meteo:** G1 și G2a nu cer date de climă; regula din §6.3 rămâne pentru G2/G5 (cerute de pe calculatorul utilizatorului, cu atribuirea CC-BY, niciodată pe server și niciodată într-o ediție plătită).
- **Licențe:** codul extensiei e MIT, al Ciuntuc BIM Studio, un singur autor; valorile culturilor și ale serelor sunt tabelele proprii ale lui Lapin (rotunjite din practica uzuală, nu din PFAF, Practical Plants, Growstuff, OpenFarm, Wikipedia; WOFOST, APSIM, LiteFarm, farmOS doar referință, nefolosite); nicio dependență nouă.
- **Teste:** cele 26 de teste ale extensiei (biblioteca, straturile, rândurile, câmpurile, comenzile și undo, terenul, tabelul, IFC; solarul 6 × 20 la 1,5 m, sera 3 × 4, GlobalId-urile stabile, previzualizarea configuratorului) în `engine/tests/Lapin.Engine.Tests/Garden`, plus `GardenBuiltInTests` (un proiect salvat cu extensia se deschide neschimbat) și cazul grădinii în `ExtensionLoaderTests`; testele pluginului în `ui/src/modules/garden`, testul de încărcare în aplicație portat ca `module.test.ts`.
- **Ghidul:** `docs/user/garden.md`, `docs/user/ro/garden.md`, scena `garden`.
