# Șarpanta parametrică din lemn (extinderea acoperișului)

Cerut de utilizator la 01.11.2026, după propunerea unui tester (șarpante scandinave: *takstolar*, profile C24, interax 600/1200 mm, crestătura pe cosoroabă, grupare IFC). Decizia 229 în `decisions-pending.md`. Rebar e pe pauză până atunci.

## Ce exista

Un acoperiș cu `structure: rafters` își deriva singur șarpanta (`RoofParts.Framing`): căpriori pe fiecare pantă la interaxul dat, pane, coama, coame de dolie și astereală la luminatoare, cosoroabe pe pereții cu streașină. Secțiunile: o listă fixă în cm (8×16 … 12×22), căpriorii cutii cu capete în echer, totul într-o singură parte „Timber structure”, exportată ca un singur `IfcMember`.

## Ce adăugăm

### 1. Sistemul de șarpantă (`structure`)

- `rafters` (ca până acum): căpriori pe pane, cu coamă.
- `collar`: **căpriori cu clește** (*hanbjälke*): perechi de căpriori pe fiecare stație, fără pane și fără grindă de coamă, cu un clește orizontal la `collarHeight` din înălțimea acoperișului (implicit 0,66).
- `trusses`: **ferme prefabricate** (*takstolar*) la interax: talpa superioară pe pante, talpa inferioară pe cosoroabe, diagonale în W (Fink) la o fermă în două ape, ferma într-o apă cu montant la capătul înalt și diagonale în N; deschideri sub 3 m primesc doar un montant.
- `none`: placă fără șarpantă (ca până acum).

Stațiile (cleștii și fermele) merg de-a lungul coamei principale (cea mai lungă; la acoperișul într-o apă, de-a lungul streșinii); pantele paralele cu ea sunt cele principale. Unde o stație taie o pantă de șold (capetele unui acoperiș în patru ape), stația rămâne pe căpriori; pantele de șold au mereu căpriori, ca până acum.

### 2. Secțiuni și clasă

- `rafterSection` primește secțiunile nordice în mm: 45×95 … 45×245, 70×220 (scrise „45x195 mm”); cele vechi rămân în cm.
- `webSection`: secțiunea diagonalelor fermelor (implicit 45×95 mm).
- `timberGrade`: C14, C16, C18, C24, C30, GL24h, GL28h, GL30c (implicit C24), în extras și în IFC.
- Interaxul (`rafterSpacing`) rămâne același câmp: 0,6 sau 1,2 m la cele nordice.

### 3. Capetele căpriorilor

- **Crestătura pe cosoroabă** (*bird's mouth*): talpa orizontală pe cosoroabă și călcâiul vertical la fața ei exterioară, cel mult o treime din înălțimea căpriorului (`rafterSeat: birdsmouth | none`).
- **Capătul la streașină** (`rafterTail`): vertical (*plumb*, implicit) sau în echer cu căpriorul (*square*).
- La coamă căpriorii se taie vertical și se întâlnesc pe linia coamei.

### 4. Fiecare piesă e a ei

Fiecare piesă e o parte a acoperișului, cu rolul ei, astfel că intră în cantități și în IFC una câte una:

- IFC: `IfcMember` cu tipul lui (RAFTER, PURLIN, PLATE, COLLAR, CHORD, MEMBER pentru diagonale, USERDEFINED pentru coamă, dolie, astereală), fiecare fermă un `IfcElementAssembly` (TRUSS) cu piesele ei, totul sub `IfcRoof`.
- Setul de proprietăți `Lapin_Timber` pe fiecare piesă: rolul, secțiunea, clasa, lungimea.
- Cantitățile acoperișului (`Lapin_RoofStructureQuantities`): volumul, numărul de căpriori, de ferme, de clești, lungimile pe rol.
- Extrasul **Roof timber** (`IScheduleSource` kind `roofTimber`): acoperiș, rol, secțiune, clasă, lungime (la 10 mm), bucăți, lungimea totală, volumul — o listă de debitare.

### 5. Stiluri

Două stiluri noi în catalog, care își aduc și șarpanta: **Swedish truss roof** (ferme la 1,2 m, tălpi 45×170 mm, diagonale 45×95 mm, C24, 27°, țiglă de beton) și **Nordic collar-tie roof** (căpriori cu clește 45×195 mm la 0,6 m, C24, 38°, tablă). Un stil cu șarpantă o aplică și pe un acoperiș existent; celelalte păstrează șarpanta acoperișului.

## Configuratorul (decizia 231, făcut)

Architecture → Roof configurator, sau butonul de lângă stil: stilurile în stânga; Formă, Învelitoare și ape, Șarpantă, Goluri; planul acoperișului cu laturile de clicat și secțiunea peste coamă prin șarpantă, din `architecture.roofPreview`; Apply, un singur pas.

## Stilurile proiectului (decizia 233, făcut)

Salvează ca stil… / Actualizează stilul în configurator: acoperișul configurat devine un stil al proiectului (`roofStyles`), pus pe alte acoperișuri și pe cele noi; rescris, își duce acoperișurile după el; redenumit, șters.

## Etapa: scândura de streașină și scândura de fronton (forum, topicul 321; decizia 944, propus, nefăcut)

Aprobat de utilizator la 30.11.2026. Configuratorul de acoperiș construiește **scândura de streașină** (*fascia board*) pe streșini și **scândurile de fronton** (*barge boards*, *verge boards*) pe laturile de fronton, la capetele căpriorilor, ca piese ale șarpantei, așa cum construiește azi căpriorii, panele și cosoroabele.

**Ce există (verificat pe origin/main 3a091c0cc).** Nicio scândură de streașină sau de fronton în motor: `RoofParts` nu are rolul (rolurile: rafter, purlin, ridge, hip, valley, plate, collar, topChord, bottomChord, web, astereala); „fascia” apare doar ca vorbă în comentarii (`RoofParts.cs:677`, spatele jgheabului, care azi stă pe linia streșinii; `RoofJunctions.cs:13,47`, fața de sub streașina acoperișului de deasupra) și la balcoane (`balcony-fascia` → `IfcCovering CLADDING`, `IfcExport.cs:1984`, altă piesă). Capetele căpriorilor: `rafterTail` cu `RoofParts.TailTypes` = plumb, square, level, bevel, stepped, curved (`RoofParts.cs:99`). Laturile acoperișului își țin regulile pe latură (`edges`: kind, pitch, overhang, gutter; `RoofEdges`).

**Ce construim.**

- **Scândura de streașină**: pe fiecare latură de tip streașină a unui acoperiș cu șarpantă (`structure` ≠ `none`), de-a lungul capetelor căpriorilor, fața ei interioară lipită de tăietura căpriorului. Planul scândurii urmează capătul: `plumb` → verticală; `square` → în echer cu căpriorul (înclinată cu panta); `level`, `bevel`, `stepped`, `curved` → verticală, la punctul cel mai din afară al capătului. Câmpul `fasciaPlane: auto | plumb | square` (implicit `auto`, după capăt) lasă utilizatorul să pună o scândură verticală și pe căpriori tăiați în echer (cu pană).
- **Scândura de fronton**: pe fiecare latură de fronton, pe panta acoperișului, de la streașină la coamă, în afara ultimului căprior (sau a scării de fronton, când streașina laterală > 0), cu muchia de sus sub astereală sau la fața ei (`bargeTop: underDeck | flush`). Două la coamă se întâlnesc vertical pe linia coamei, ca și căpriorii.
- **Colțul streașină–fronton**: `corner: bargeOver | fasciaOver | mitre` (implicit `bargeOver`: scândura de fronton acoperă capătul scândurii de streașină, cum se face de obicei). La acoperișul în patru ape, scândurile de streașină se întâlnesc în ungi la colțuri; la dolii nu e nimic de făcut (nu sunt pe contur).
- **Parametrii** (pe acoperiș, pe stil, în `ProjectRoofStyles`): `fascia: bool`, `fasciaHeight` (implicit: adâncimea tăieturii verticale a căpriorului, rotunjită în sus la 10 mm), `fasciaThickness` (implicit 25 mm), `fasciaMaterial`, `barge: bool`, `bargeHeight`, `bargeThickness`, `bargeMaterial`, `fasciaDrop` (cât coboară sub capătul căpriorului, implicit 0). Pe latură, `edges[i].fascia: false` o scoate de pe o latură anume (o latură lipită de alt acoperiș, un perete de calcan).
- **Configurabil desenând** (`docs/plan-user-extensibility.md`, principiul din CLAUDE.md): secțiunea implicită e dreptunghiul înălțime × grosime; în locul lui se poate alege un **profil salvat** din bibliotecile de profile (un contur desenat în Drafting sau citit din DXF, `docs/plan-profile-libraries.md` §3: profilul `outline`), deci o scândură profilată sau un profil de tablă (fascia metalică) fără cod nou. Profilul e măturat de-a lungul scândurii; cu dreptunghiul, rezultatul e identic cu cel codat. Înălțimea și grosimea iau atunci cutia profilului.
- **Jgheabul**: cu scândura de streașină pornită, spatele jgheabului (`Drainage.Gutter`) trece pe fața ei exterioară, nu pe linia streșinii. Proiectele existente nu au `fascia`, deci jgheaburile lor nu se mișcă (fără `IProjectUpgrade`: câmpul lipsă = oprit; doar stilurile noi și acoperișurile noi îl pornesc, dacă utilizatorul vrea; propunere: oprit implicit și în stilurile încorporate, pornit în cele două stiluri nordice).

**IFC (verificat în IFC 4.3).** Am citit sursele standardului (buildingSMART/IFC4.3.x-development: `IfcMemberTypeEnum.md`, `IfcRoof.md`, `IfcCoveringTypeEnum` din lista lui Lapin, `IfcPredefinedTypes.cs:23,105`):

- `IfcMemberTypeEnum` (4.3) are BRACE, CHORD, COLLAR, MEMBER, MULLION, PLATE, POST, PURLIN, RAFTER, STRINGER, STRUT, STUD, STIFFENING_RIB, ARCH_SEGMENT, cablurile, TIEBAR, USERDEFINED, NOTDEFINED: **nu există FASCIA sau BARGEBOARD**. Deci: `IfcMember` cu `PredefinedType = USERDEFINED` și `ObjectType = "FASCIA"` sau `"BARGEBOARD"` (regula `CorrectPredefinedType` cere `ObjectType` la USERDEFINED), cu un `IfcMemberType` USERDEFINED pe secțiune și material (`ElementType` la fel). Același lucru în IFC2x3 (enumerarea are USERDEFINED).
- Alternativa cântărită: `IfcCovering` MOLDING sau CLADDING (o scândură de bordaj e și finisaj). Rămâne `IfcMember`, cum a cerut utilizatorul: e o piesă liniară de lemn a șarpantei, purtată de căpriori, cu secțiune și lungime, la fel ca celelalte piese ale ei; o fascia de tablă dintr-un profil salvat rămâne tot `IfcMember` (materialul o spune).
- `IfcRoof` (4.3): fie un ansamblu care își agregă toate părțile prin `IfcRelAggregates` (textul numește plăcile, căpriorii și panele, acoperișurile incluse, și trimite la „alte subtipuri ale lui `IfcBuiltElement`”), fie un singur element fără descompunere; ca ansamblu, `IfcRoof` nu are corp propriu („Body” e suma părților). Lapin exportă deja șarpanta așa (§4): scândurile intră în aceeași agregare, alături de căpriori, cu `ObjectPlacement` relativ la acoperiș.
- Proprietăți: `Lapin_Timber` (rolul `fascia`/`barge`, secțiunea sau numele profilului, clasa, lungimea), `Qto_MemberBaseQuantities` (Length, CrossSectionArea, OuterSurfaceArea, NetVolume).
- De verificat la implementare: `Roof.cs:831` (descompunerea acoperișului în corpuri) pune orice piesă `timber:`/`truss:` ca `IfcMember RAFTER`; scândurile au nevoie de rolul lor acolo, cum îl au în `IfcExport.cs:2031`.

**Cantități, extras, deviz.** Fiecare scândură e o parte a acoperișului cu rolul ei: în `Lapin_RoofStructureQuantities` lungimile pe rol (`FasciaLength`, `BargeLength`), în extrasul **Roof timber** (`RoofTimberSchedule`) rânduri pentru rolurile noi (secțiune sau profil, clasă, lungime, bucăți, lungime totală, volum, și aria vopsită: fața exterioară + muchia de jos), deci lista de debitare le are. Devizul (`cost`) le ia pe lungime (m) sau pe arie (vopsitorie) prin aceeași legare pe rol ca celelalte piese ale șarpantei; normele și prețurile sunt ale utilizatorului (marcate orientative).

**Desene.** Plan: scândurile sunt piese ale acoperișului, deci planul le desenează din corpurile lor ca pe restul acoperișului (văzute deasupra tăieturii după stilul vederii: linie punctată „deasupra”; tăiate, la un plan al podului, cu hașura materialului). Secțiune: scândura tăiată cu hașura lemnului, lipită de capătul căpriorului, jgheabul în fața ei. Fațade: văzute. Fără cod de desen nou: `Views.Gather` ia părțile ca pe celelalte; de verificat doar că previzualizarea configuratorului (secțiunea prin coamă, `architecture.roofPreview`) le arată, fiindcă e construită de același cod.

**Testele întâi** (`RoofFasciaTests`, xUnit):

1. Acoperiș în două ape 10 × 8 m, 35°, streașină 0,50 m, frontoane cu 0,30 m, căpriori 50 × 150 mm, capăt `plumb`: o scândură de streașină pe fiecare streașină, verticală, lungimea = streașina + 2 × 0,30 + grosimea scândurilor de fronton (`bargeOver`); înălțimea implicită = tăietura verticală a căpriorului (150 / cos 35° = 183,1 → 190 mm); fața interioară la 1 mm de capetele căpriorilor.
2. Același cu `square`: scândura în echer cu căpriorul; cu `fasciaPlane: plumb`: verticală.
3. Scândurile de fronton: patru, lungimea pantei de la streașină la coamă (calculată de mână), tăiate vertical la coamă și întâlnite pe linia ei; `mitre` și `fasciaOver` schimbă lungimile cu grosimile.
4. Acoperiș în patru ape: doar scânduri de streașină, în ungi la colțuri, fără fronton.
5. `edges[i].fascia: false` scoate scândura de pe acea latură; un acoperiș fără `fascia` e identic cu cel de azi (golden: corpurile și IFC-ul neschimbate).
6. Un profil salvat (un contur de 25 × 200 cu o teșitură) în locul dreptunghiului: volumul = aria profilului × lungimea; cu dreptunghiul, corpul e identic cu cel codat.
7. Jgheabul cu scândura pornită: spatele lui pe fața exterioară a scândurii.
8. Reconstruit (alt unghi, altă streașină): GlobalId-urile scândurilor rămân aceleași.
9. IFC: `IfcMember` USERDEFINED cu `ObjectType` FASCIA / BARGEBOARD, agregate în `IfcRoof`, `Lapin_Timber`, cantitățile; citit înapoi de cititorul lui Lapin.
10. Extrasul Roof timber: rândurile rolurilor noi, totalurile pe exemplul 1.

Apoi interfața: grupa „Fascia and barge boards” în tab-ul Șarpantă al configuratorului (bife, dimensiuni, material, alegătorul de profil), câmpul pe latură în lista laturilor, textele în toate limbile din `ui/src/i18n`; ghidul (`docs/user/roofs.md`, en și ro) și scena lui în `scripts/user-docs/scenes.mjs`; catalogul de comenzi dacă apare o comandă nouă (nu e nevoie: câmpurile trec prin `architecture.updateRoof`).

**Efort:** M (motorul cu testele 2–3 zile, interfața și ghidul o zi). Doar motorul pe Opus.

**Mai târziu, nu în etapă:** tavanul streșinii (*soffit*), grilele de ventilare, contraşipcile și șipca de fronton, scândura de streașină la acoperișurile fără șarpantă (`structure: none`: ar avea nevoie de o „coadă” de căprior fictivă).

## Mai târziu

- Ferme de șold și căpriori de colț cu tăieturi compuse (acum căpriorii se opresc în echer la linia de șold).
- Plăcile multiplex, contravântuirile, căpriorii dubli la goluri, ancorajele (o listă de feronerie).
- Planul șarpantei ca desen propriu, cu mărcile pieselor; verificarea secțiunilor (EC5) e premium.
