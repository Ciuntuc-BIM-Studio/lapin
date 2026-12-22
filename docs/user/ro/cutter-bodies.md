---
title: Corpuri de tăiere
order: 88
summary: Un corp de tăiere este un corp negativ care găurește, canelează sau crestează celelalte piese ale ansamblului său, cum taie o ușă peretele. Un raft reglabil inserat într-un corp de mobilier își dă singur găurile pentru suporți, iar ele urmează dimensiunile corpului.
---

## Ce este un corp de tăiere

Un **corp de tăiere** (cutter) este un corp care scoate material. Taie celelalte piese ale **ansamblului său**, adică grupul în care stă (și instanța unei componente este un grup). Taie numai piesele pe care le atinge și niciodată ceva din afara grupului. O ușă își taie golul în perete la fel.

- O piesă poate avea **corpuri de tăiere**: găurile pentru suporții de raft, un canal pentru panoul din spate, o crestătură, o gaură pentru balama.
- Un solid Studio sau o piesă plasată întreagă poate deveni corp de tăiere, din Proprietăți.
- Un corp de tăiere taie și un **perete, un planșeu, un acoperiș, un stâlp, o grindă sau o fundație** din grupul său, dar numai când îl bifezi la **Only**: o nișă sau un gol de orice formă, înfundat sau străpuns. Peretele rămâne perete, cu straturile, cantitățile și planul lui, unde nișa apare în secțiune; în IFC se scrie ca un gol în perete. Nebifate, aceste elemente nu sunt tăiate niciodată, deci un corp de mobilier grupat cu peretele lui lasă peretele întreg.
- Tăietura se calculează din nou la orice schimbare. Muți corpul de mobilier, îi schimbi înălțimea sau grosimea panourilor, ori ștergi corpul de tăiere, și panourile urmează. Panourile își păstrează identitatea (GlobalId-urile).
- Un corp de tăiere se desenează ca o **fantomă**: muchiile lui portocalii, fără fețe, văzute prin panourile pe care le taie, în orice calitate de afișare. **Vedere → Corpuri de tăiere** ascunde fantomele în 3D și le arată din nou; ascunse, ele taie în continuare și nu se șterge nimic. Nu intră în cantități, în coliziuni sau în greutatea modelului și nu se exportă ca element.

## Piesele de mobilier ale lui Lapin

Biblioteca are trei piese și un set, gata de folosit. Dimensiunile lor sunt orientative (sistemul de 32 mm: găuri de 5 mm diametru și 12 mm adâncime, la 37 mm de muchia din față și din spate, la 32 mm una de alta). Schimbă-le cu ale tale.

| Piesă | Ce este |
|---|---|
| **Cabinet carcass** (corpul) | Două laterale, un fund și un capac între ele, un spate pus între laterale. Lățimea, adâncimea, înălțimea, grosimea panourilor și grosimea spatelui sunt parametri. |
| **Shelf pin holes** (găurile pentru suporți) | Un corp de tăiere: două rânduri de găuri pe fiecare laterală a corpului în care e inserat, de la înălțimea primei găuri până la ultima gaură sub capac, la fiecare pas. |
| **Adjustable shelf** (raftul reglabil) | Un raft pe patru suporți între laterale, cu găurile lui: rândurile întregi ale sistemului de 32 mm sau doar cele patru ale lui. |
| **Cabinet with adjustable shelf** (corp cu raft reglabil) | Un set: corpul, plasat cu un raft reglabil deja inserat. |

Găurile pentru suporți și raftul reglabil **urmează corpul**: lățimea, adâncimea, înălțimea și grosimea panourilor lor sunt ale corpului, așa că găurile sunt mereu în laterale, oricât de mare e corpul.

## Un corp cu raft reglabil, pas cu pas

1. Deschide fila **Library** a browserului proiectului, alege **From the libraries** și scrie `shelf` în căutare (sau alege sursa **Lapin**).

   ![Piesele de mobilier ale lui Lapin în Bibliotecă](shots/cutter-library.webp)

2. Apasă butonul cu pin (**Place**) de la **Cabinet with adjustable shelf**. Lapin adaugă corpul și raftul în proiect și îți pune corpul în mână. **R** îl rotește cu un sfert de tură, iar **M** îl oglindește.
3. Fă clic în plan (sau pe sol în 3D) unde vine colțul din stânga-față al corpului. Corpul se plasează cu raftul inserat, într-un singur pas. Un singur **Ctrl+Z** le ia pe amândouă.
4. Privește-l în 3D. Găurile pentru suporți urcă pe interiorul ambelor laterale, iar raftul stă pe gaura cea mai apropiată de înălțimea lui. Găurile se dau doar în laterale, niciodată în fund, în capac sau în spate.

   ![Corpul cu raftul reglabil: găurile date în ambele laterale](shots/cutter-cabinet.webp)

   De aproape, fiecare gaură e tăiată în laterală, cu fantoma portocalie a corpului de tăiere în jurul ei:

   ![Găurile din laterala dreaptă, de aproape](shots/cutter-holes.webp)

   ![Găurile din laterala stângă, de aproape](shots/cutter-holes-left.webp)

5. Selectează corpul și schimbă-i **Height** (H) sau **Panel thickness** (T) în Proprietăți. Rândurile de găuri cresc sau scad odată cu înălțimea și se mută cu fețele interioare ale lateralelor. Raftul se îngustează când lateralele se îngroașă.

   ![Același corp mai înalt, cu panouri mai groase: găurile au urmat](shots/cutter-cabinet-taller.webp)

6. Selectează raftul (dublu clic pe corp ca să-i deschizi grupul, apoi clic pe raft). Proprietățile lui au **Shelf height**. Pe rânduri întregi raftul sare pe gaura cea mai apropiată, din 32 în 32 mm. Oprește **Full rows (32 mm system)** ca să se dea doar cele patru găuri de sub raft.

   ![Proprietățile raftului: secțiunea Cutter, ce taie și ce urmează](shots/cutter-properties.webp)

## Inserează un raft sau găuri într-un corp

Un element inserabil este o piesă cu un corp de tăiere sau o piesă care urmează un corp de mobilier. Intră într-un corp cum intră o ușă într-un perete:

1. În Bibliotecă, apasă **Place** la **Adjustable shelf** (sau la **Shelf pin holes**).
2. Fă clic **în interiorul** conturului corpului, în plan. Raftul ia locul, rotirea și dimensiunile corpului, intră în grupul lui și își dă găurile. Un clic în afara oricărui corp îl plasează de unul singur, iar Lapin îți spune asta.

Adaugă câte rafturi vrei: fiecare își dă găurile lui. Ca să muți un raft deja plasat în alt corp, folosește **Insert into** din Proprietățile lui.

## Secțiunea Cutter din Proprietăți

Orice solid Studio și orice piesă plasată are secțiunea **Cutter**:

- **Make it a cutter** / **Cuts its assembly**: obiectul întreg devine corp de tăiere sau încetează să mai fie. O piesă cu corpuri de tăiere spune *Its part's cutter bodies cut its assembly*.
- **Assembly**: grupul în care taie și câte piese are.
- **Cuts**: ce taie acum. **Cut by**: la o piesă tăiată, corpurile care o taie, fiecare cu un buton care îl selectează.
- **Only**: piesele ansamblului pe care le poate tăia. Fără nicio bifă, taie toate piesele Studio pe care le atinge; un perete, un planșeu, un acoperiș, un stâlp, o grindă sau o fundație se taie numai când este bifat. Un corp de tăiere pus să taie ceva din afara grupului său o spune în avertismentele lui, în loc să-l lase întreg fără un cuvânt. La fel face un corp de tăiere care ajunge la un corp pe care nu-l poate tăia (un corp care nu e închis, cum e o rețea cu o gaură în ea, sau o tăietură care nu reușește): corpul rămâne întreg, iar avertismentele lui și ale corpului de tăiere îl numesc. Un corp de tăiere care doar atinge o față, cu un colț sau cu o muchie (o fereastră în arc frânt al cărei vârf ajunge la fața de sus a unui brâu), taie corpul și îl lasă închis.
- **Bodies named**: un cuvânt pe care corpurile tăiate trebuie să-l aibă în nume, în numele piesei, al materialului sau în clasă. Găurile lui Lapin taie doar corpurile numite *side*.
- **Follows**: valorile pe care un element inserat le ia de la corpul său.
- **Insert into**: corpurile în care poate intra acest element inserabil.

## Corpuri de tăiere proprii

În **Editorul de piese** orice corp poate fi corp de tăiere. Alege **Operation: Cutter (cuts the assembly)** când îl extrudezi, rotești, extinzi pe traseu sau faci loft. Browserul îl marchează *Cutter*, iar volumul piesei nu îl numără. Pașii lucrează pe el ca pe orice corp. Găurile lui Lapin sunt un singur cerc extrudat ca corp de tăiere, apoi multiplicat în sus pe laterală, peste, pe cealaltă laterală, și pe rândul din spate.

Ca un element inserabil să urmeze corpul de mobilier, deschide meniul **⋯** al unui parametru și pornește **Follows the assembly**. Dă-i parametrului aceeași cheie ca parametrul corpului (W, D, H, T). Când piesa plasată stă într-un grup, ia valoarea de la prima piesă plasată a grupului care nu urmează nimic. O valoare scrisă pe piesa plasată rămâne totuși a ei.

Merg și solidele Studio obișnuite. Desenează un cilindru, grupează-l cu panourile pe care trebuie să le găurească și bifează **Make it a cutter**.

## În IFC

Fiecare piesă tăiată se scrie întreagă. Fiecare tăietură devine un **IfcOpeningElement** care o golește (IfcRelVoidsElement), cum e golit un perete de golul ușii. GlobalId-ul lui e același la fiecare export. Corpul de tăiere însuși nu se scrie. Un raft cu găuri se scrie doar cu placa lui.

## Limite

- Se taie doar solidele Studio și piesele plasate: pereții, plăcile și mobilierul din Interior nu.
- Grupurile nu se pot pune unele în altele, așa că un element inserat intră în grupul corpului, nu își păstrează un grup al lui.
- Mutat singur, în grupul lui, corpul de mobilier lasă rafturile pe loc. Mută tot grupul.
- Fantoma unei piese care are și un corp al ei (găurile raftului) nu se poate ascunde separat deocamdată: Vedere → Corpuri de tăiere ascunde dintr-odată fantomele tuturor corpurilor de tăiere.
