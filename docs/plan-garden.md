# Grădina și ferma mică: „test-fit 5D” (propus, decizia 1003)

Stare: **G1 făcut** (03.12.2026) în extensia `../lapin-garden` (`ro.ciuntucbimstudio.garden`, locală, nepublicată), cu SDK 1.2 (decizia 1004) în lapin-pro; G2–G7 propuse; răspunsurile lui Ionuț în §6: o extensie gratuită și experimentală în store. Cerut de Ionuț: specii uzuale de legume (porumbul inclus) și flori, un design al grădinii după climă, umbrire, sol și compatibilitatea plantelor, și predicția producției și a consumului de apă pe sezon; un fel de test-fit 5D pentru grădină și fermă.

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
