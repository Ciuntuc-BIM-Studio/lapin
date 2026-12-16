---
title: Grupuri și curățare
order: 112
summary: Ține elementele împreună într-un grup, deschide un grup ca să-l editezi, selectează cu o regiune sau un lasou în 3D și ascunde ce îți stă în cale.
---

## Grupuri

Un grup ține elementele împreună. Selectează-le și apasă **Grup → Creează grup** (<kbd>GP</kbd>). Un clic pe oricare membru selectează apoi tot grupul, în planuri și în 3D. Grupul se mută, se copiază, se rotește, se oglindește și se șterge ca un întreg, iar o copie e un grup al ei. În IFC un grup e un IfcGroup, așa că îl văd și alte programe.

Meniul de clic dreapta dintr-un plan, o secțiune sau o fațadă are aceleași comenzi: **Creează grup** pentru selecție, iar pe un grup **Degrupează** și **Editează grupul**. Se grupează și liniile, textele și hașurile desenate pe o vedere, printre ele liniile unui plan DXF importat, așa că un desen întreg se mută dintr-o bucată.

![Linii desenate pe plan, grupate din meniul de clic dreapta](shots/group-drafting.webp)

Proprietățile unui grup selectat arată câte elemente are, cu trei butoane: **Editează grupul**, **Degrupează** și **Selectează membrii**.

![Un grup selectat: membrii lui luminați, proprietățile lui](shots/group-selected.webp)

## Group Manager

Fila **Groups** din browserul proiectului e Group Manager-ul (și **Gestionare → Group Manager**, sau **Group Manager** în proprietățile unui grup). Se mută, se andochează și plutește odată cu browserul. Arată întâi **Grupurile cu nume**, apoi **Grupurile fără nume** (*Group 1*, *Group 2*…), apoi **Referințele legate – underlay-uri** (fișierele DXF, IFC, Lapin și norii de puncte legați). Un clic pe nume îl redenumește: un grup căruia îi dai un nume propriu urcă printre cele cu nume. Grupurile pe care nu le numești merg ca înainte; nimic nu trebuie organizat.

Fiecare rând are trei butoane, **V** (vizibil), **G** (gri) și **I** (invizibil):

- Primul set e al întregului proiect: un grup gri își desenează membrii în griul semitonului în fiecare plan, secțiune, planșă și PDF, și transparenți în 3D; un grup invizibil lipsește din ele.
- Al doilea set e al vederii deschise (un plan, o secțiune, o fațadă sau o vedere 3D). **—** înseamnă că vederea urmează proiectul, de unde pornește orice vedere nouă. O vedere care spune **V** păstrează grupul afișat acolo chiar când proiectul îl ascunde.
- Pentru un fișier legat, cele trei butoane sunt **Shown** și **Halftone** din **Gestionare → Legături**, pentru tot proiectul.

Butoanele de la capăt selectează grupul, îl deschid pentru editare (**Editează grupul**, ca un dublu-clic) și încadrează vederea pe el.

## Editarea unui grup

Dă dublu-clic pe un membru sau apasă **Editează grupul** (<kbd>EG</kbd>). Restul modelului se desenează estompat și nu se poate selecta, iar un clic selectează câte un membru. Șterge, mută sau schimbă membrii ca de obicei. **Scoate din grup** scoate membrii selectați. **Gata** sau <kbd>Esc</kbd> închide grupul. Un grup dispare când i se șterge ultimul membru.

![Un grup deschis pentru editare: zidul grădinii, din afara lui, estompat](shots/group-edit.webp)

## Un grup ca un singur element: clasa lui IFC

Un grup sau o componentă poate fi un singur element al unei clase IFC: un birou de recepție sau un tejghea făcute din cutii Studio, un dulap, o bancă. Selectează grupul și alege-i **Clasa IFC** în proprietăți, **Mobilier** pentru un birou. **Tipul predefinit** al clasei (birou, masă, raft…) și un nume de **Tip**, *Birou recepție*, sunt opționale.

1. Desenează piesele: cutii Studio sau orice solide.
2. Selectează-le pe toate și apasă **Grup → Creează grup** (<kbd>GP</kbd>), sau **Grup → Fă componentă** (<kbd>CK</kbd>) ca să-l repeți.
3. În proprietățile grupului, pune **Clasa IFC** pe **Mobilier** și scrie-i **Tipul**.
4. Fă un **Extras de mobilier** (**Execuție → Extrase…**, sau **+** lângă **Extrase** în navigatorul proiectului): biroul e un rând, cu tipul, felul, dimensiunile (lățime × adâncime × înălțime) și camera în care stă.

Un grup cu clasă apare o singură dată în extrase, ca un element al clasei lui, cu numele, tipul, dimensiunile și materialele membrilor; membrii lui nu sunt rânduri separate. Exportul IFC îl scrie ca un singur element al acelei clase, un IfcFurniture pentru mobilier, cu GlobalId-ul grupului: corpurile membrilor sunt corpul lui și nu sunt scrise separat. Rămâne un grup: deschide-l ca să schimbi o piesă. La o componentă, clasa este a componentei: fiecare instanță e o piesă de mobilier de tipul componentei, iar extrasul le numără. Un grup făcut componentă își dă clasa mai departe. **Niciuna (un grup)** îl face din nou un grup simplu.

![Un birou de recepție din cutii, grupat și clasificat ca mobilier](shots/group-classed.webp)

## Componente

O componentă e un grup ale cărui copii rămân la fel, ca în SketchUp sau ca un model group în Revit: schimbi una și se schimbă toate. Se potrivește pentru ce repeți de multe ori: o jardinieră, o travee de copertină sau de fațadă, o insulă de bucătărie, un luminator, o baie tip. Primește elementele proiectului de orice fel: **pereți** (cu ușile și ferestrele din ei), plăci, încăperi, mobilier, solide Studio. Elementele luate ca referință dintr-un fișier importat nu pot face parte dintr-una: rămân unde le-a pus fișierul.

Selectează elementele și alege **Grup → Fă componentă** (<kbd>CK</kbd>). Apoi o copiezi ca pe orice: **Copy**, **Rotate**, **Copy to storeys**. Fiecare copie e o **instanță**.

- **Dublu clic** pe o instanță o deschide, ca pe un grup. Ce schimbi înăuntru (un contur, o înălțime, un push/pull, un element nou sau șters) se schimbă în toate instanțele, într-un singur pas de undo.
- **Muți și rotești** o instanță separat: celelalte rămân unde sunt, iar o modificare ajunge rotită la o instanță rotită.
- **Fă unică**, din proprietăți, lasă o instanță să o ia pe drumul ei. **Selectează instanțele** le selectează pe toate.
- **Mirror** o păstrează instanță, cu mâna schimbată: ce modifici în oricare ajunge oglindit în cealaltă.
- **Pereții** dintr-o componentă se îmbină între ei cum i-ai desenat, în fiecare instanță. Unde unul întâlnește un perete care nu face parte din nicio instanță, se oprește în el: capătul lui se taie la fața acelui perete, iar celălalt perete rămâne cum e, așa că mutarea sau editarea unei instanțe nu schimbă pereții din jur. Selectează ușa împreună cu peretele ei: o ușă singură nu poate face parte dintr-o componentă.

![O travee de fațadă din pereți făcută componentă, copiată și oglindită de-a lungul fațadei, cu notele ei într-un set de detalii](shots/component-walls-plan.webp)

### Seturi de detalii

O componentă poate purta cu ea informație 2D, ca grupurile de detaliu atașate din Revit: linii, hașuri, texte, simboluri, etichete și cote desenate pe un plan, o secțiune sau o fațadă, strânse în **seturi de detalii** cu nume, de pildă *Tehnic* sau *Vânzare*. Fiecare instanță le desenează la locul ei, rotite sau oglindite odată cu ea: notele unui plan în fiecare plan al nivelului ei, ale unei secțiuni sau fațade pe acea latură a instanței.

- Desenează notele pe un plan, peste o instanță. Selectează-le împreună cu instanța (sau deschide mai întâi instanța) și alege **Grup → Adaugă în setul de detalii** (<kbd>DS</kbd>), sau **Adaugă în setul de detalii** din proprietățile instanței. Scrie numele setului: un nume nou face un set nou. Desenul selectat împreună cu elementele când faci componenta intră într-un set numit *Details*.
- Le editezi în oricare instanță, ca pe orice membru: muți o linie, schimbi un text, ștergi o hașură. Toate instanțele urmează, într-un singur pas de undo. O etichetă dintr-un set etichetează același element în fiecare instanță.
- Fiecare vedere alege ce seturi arată: **Vizibilitate / Grafică → Adnotări → Seturi de detalii ale componentelor**. O vedere nouă le arată pe toate; debifează *Vânzare* pe planurile tehnice și *Tehnic* pe planurile de vânzare. Setul de grafică al unui șablon de vedere face asta pentru toate vederile lui.
- Notele desenate într-o secțiune sau o fațadă țin de latura componentei spre care privește vederea: față, spate, stânga sau dreapta. Le desenează fiecare secțiune și fațadă care privește spre acea latură a unei instanțe și o vede: o notă desenată pe fațada de sud a unei travei apare pe fațada de nord a unei copii întoarse, iar pe copiile oglindite, oglindită. O vedere care privește instanța pieziș nu primește note de latură. Le muți, rotești sau oglindești în vedere cu uneltele din Modifică.
- **Scoate din grup** sau **Degrupează** face dintr-un detaliu desen 2D obișnuit: al unui plan pe planul nivelului lui, al unei secțiuni sau fațade pe o vedere care vede acea latură, unde era.

![Seturile de detalii ale unei vederi în Vizibilitate / Grafică](shots/component-detail-sets.webp)

### Tipuri de apartament

Un **tip de apartament** e o componentă numită și listată ca apartament. Selectează pereții, încăperile și mobilierul unui apartament și alege **Grup → Fă tip de apartament** (<kbd>CU</kbd>). Ușile și ferestrele din acei pereți vin cu ei. Copiază-l, rotește-l sau oglindește-l cu **Mirror**, ca apartamentul de pe cealaltă parte a casei scării: o schimbare într-unul ajunge în celelalte, oglindită acolo unde sunt oglindite, iar fiecare element își păstrează identitatea în IFC.

Tipul de apartament ține pereții interiori, ușile dintre camere, camerele și mobilierul. Clădirea ține fațada, pereții dintre apartamente și coridorul. Locul unde se întâlnesc ține de fiecare instanță:

- Un perete interior se oprește în peretele clădirii la care ajunge: capătul lui se taie la fața acelui perete, iar peretele clădirii rămâne cum e. Oprirea se caută din nou de fiecare dată când așezi, muți sau oglindești o instanță și când desenezi sau muți un perete al clădirii în apropiere. Dacă muți un perete al clădirii, se schimbă doar apartamentul care îl atinge.
- Ușile de intrare și ferestrele de pe fațadă țin de cameră, nu de perete: le alegi în proprietățile camerei (vezi [Uși și ferestre din încăpere](rooms.md)). Fiecare instanță are atunci ușa ei în peretele clădirii de pe latura aceea, cu mâna inversă într-o instanță oglindită. Dacă muți sau întorci de mână o astfel de ușă ori îi schimbi tipul, schimbarea apare în toate instanțele. Unde niciun perete nu o poate primi, îți spun proprietățile camerei.

Un tip de apartament are dimensiuni fixe: nu se întinde după un loc mai lat sau mai îngust.

**Copiază pe niveluri** face din copie altă instanță, care se oprește în pereții acelui nivel. În IFC o instanță e un grup de elemente obișnuite, cu setul de proprietăți `Lapin_Unit` (`Lapin_Component` la orice altă componentă); importă fișierul din nou cu **Ca un singur grup** nebifat și e din nou o instanță; cu opțiunea bifată, cum e implicit, elementele lui rămân membri obișnuiți ai grupului fișierului.

![Un tip de apartament în două instanțe, a doua oglindită](shots/units-plan.webp)

**Gestionare → Componente** deschide [catalogul de pus](interface.md#catalogul-de-pus) pe componente: o carte copiază o instanță de la un punct de bază. Butonul lui **Componente…** listează componentele proiectului și câte instanțe are fiecare. Acolo le redenumești sau le selectezi instanțele. Instanțele sunt elemente obișnuite în planuri, secțiuni, liste, cantități și exporturi, fiecare cu GlobalId-ul ei.

![O componentă în patru instanțe, una rotită: conturul schimbat într-una, urmat de toate](shots/components-3d.webp)

![Proprietățile unei instanțe: componenta, Selectează instanțele, Fă unică](shots/component-properties.webp)

## Repetări

**Modificare → Repetare** face copii ale selecției, orice element sau grup, în patru feluri. **Pe un șir** cere un pas pe x, y și z. **În rețea** cere coloane × rânduri (și niveluri, dacă vrei mai multe): pasul x, y, z merge de la o coloană la următoarea, pasul între rânduri de la un rând la următorul, iar pasul între niveluri ridică fiecare nivel. **În jurul unui centru** cere unghiul pe care îl umplu copiile și centrul (360° le împarte pe un cerc întreg). **Pe un traseu** le pune de-a lungul unei linii pe care dai clic.

Dialogul arată doar ce îi trebuie felului ales și se schimbă odată cu el: un șir cere pasul, o rețea coloanele, rândurile, nivelurile și pașii, în jurul unui centru copiile, unghiul și centrul, pe un traseu ce e descris mai jos. Când un răspuns nu poate face o repetare, caseta rămâne deschisă, marchează câmpul și spune ce îi trebuie, *Pas x: Dă pasul de la o copie la următoarea*. Trage caseta de titlu ca să vezi desenul de sub ea.

În jurul unui centru, **Centrul dat prin** e **Clic pe el într-un plan** când e deschis un plan, o secțiune sau o vedere de desen: după **OK**, copiile sunt desenate în jurul cursorului cât îl muți, iar un clic (sau `x,y` tastat în linia de comandă) pune centrul acolo. **Tastare** cere în schimb **Centru x** și **Centru y** în dialog, ca în vederea 3D.

![Un dreptunghi desenat, repetat în jurul unui centru: copiile desenate în jurul cursorului înainte de clic](shots/array-polar.webp)

Pentru un șir sau o rețea, **Pasul dat prin** alege cum vine pasul: tastat sau prin **clic pe două puncte într-un plan**. Cu clic: dai primul punct, apoi al doilea, pasul până la copia următoare (în rețea, până la coloana următoare). Tastează o distanță în locul celui de-al doilea clic, de pildă 100 mm, și pasul merge atât pe direcția cursorului. Într-o rețea cu mai multe rânduri, un al treilea punct dă pasul până la rândul următor, pornind din primul punct. Cât timp muți cursorul, selecția e desenată în fiecare loc pe care îl vor lua copiile.

![O rețea de stâlpi, o copie selectată](shots/array-grid.webp)

Pentru un traseu, fereastra cere:

- **Copii (cu prima)** și **Pas**. Doar numărul de copii le împarte egal de la începutul traseului până la capăt. Doar pasul pune câte încap. Cu amândouă, obții atâtea copii la acel pas.
- **Distanță de început** și **Distanță de sfârșit** lasă liberă atâta parte din capetele traseului.
- **Decalaj față de traseu**: o valoare pozitivă merge în stânga direcției traseului.
- **Orientare**: **Pe direcția traseului** întoarce fiecare copie odată cu direcția traseului, față de primul loc; **Fixă** păstrează fiecare copie ca originalul. **Întoarce** inversează direcția.

Apoi dai clic pe traseu, într-un plan. Poate fi o linie, o polilinie, un arc sau un cerc desenat de tine, axa unui perete sau a unei grinzi, linia unui drum, a unei alei, a unui șanț sau a unui zid de sprijin din Civil, ori o linie caracteristică a terenului. O umbră arată traseul și unde va sta fiecare copie cât timp muți cursorul. Apoi dai clic pe punctul selecției care ajunge pe traseu sau apeși <kbd>Enter</kbd> ca să lași selecția unde e: copiile păstrează atunci decalajul ei față de începutul traseului.

**Între două puncte** (a treia alegere a unui șir, **Punctele de început și de sfârșit (ultima pe sfârșit)**, ca *Last* din Revit): dă clic pe punctul de bază de pe selecție, apoi unde merge ultima copie (sau scrie distanța în direcția cursorului). Cu **Copii (cu prima)** copiile împart distanța, ultima pe sfârșit; cu un **Pas** peste 0 sunt atâtea copii câte încap de la început la acel pas. După aceea, proprietățile repetării arată sfârșitul față de început (**Sfârșitul pe x**, **Sfârșitul pe y**) și pasul de schimbat, iar în plan un mâner pe sfârșit: trage-l și copiile împart din nou noua distanță (sau, cu un pas dat, se adaugă ori se scot copii la capăt), păstrându-și identificatorii. Traseul poate fi și o curbă liberă desenată.

![Un șir de stâlpi între două puncte: ultimul pe sfârșit, secțiunea Repetare arătând sfârșitul față de început](shots/array-between.webp)

![Stâlpi de-a lungul unui arc, unul selectat, cu secțiunea Repetare](shots/array-path.webp)

O repetare rămâne o aranjare și se alege ca un tot, ca un grup: un clic pe orice copie selectează toată repetarea (se aprind toate copiile), iar proprietățile ei arată o secțiune **Repetare** (pe fila **Model (3D)**, la **Avansat**): felul ei, numărul de copii și regula (pasul, coloanele, rândurile și nivelurile unei rețele cu pașii lor, unghiul și centrul, sau pasul, începutul, sfârșitul, decalajul, orientarea și numele traseului). Schimbă numărul și se adaugă sau se șterg copii (într-o rețea, o coloană în plus adaugă câte una pe fiecare rând, iar fiecare copie își păstrează locul); schimbă pasul sau decalajul și copiile se mută. Copiile își păstrează identificatorii, deci ce se referă la ele continuă să funcționeze. Modifică traseul oricum (mută un punct, adaugă unul, schimbă un arc, lungește un perete, schimbă aliniamentul unui drum, ori mută-l, rotește-l sau oglindește-l întreg) și copiile îl urmează, în același pas de anulare. Șterge traseul și copiile rămân unde sunt: repetarea păstrează linia pe care o avea traseul, iar secțiunea ei **Repetare** spune că traseul a fost șters (**Schimbă calea** îi dă altul). O copie mutată de mână își păstrează decalajul față de locul ei când regula se schimbă, iar una ștearsă rămâne un gol. Selectată ca un tot, toată repetarea se mută, se rotește, se oglindește sau se șterge deodată (și cu **Mută**, **Rotește** și **Oglindește** din desen): mutată, rotită sau oglindită, regula merge cu ea (pașii, centrul, punctele), așa că un număr schimbat după aceea pune copiile noi în rând cu celelalte. Selectează și traseul cu ea și se mută împreună; mutată departe de traseul pe care îl urmează, repetarea își păstrează distanța față de el. Copiată întreagă (**Copiază**, **Copiază pe niveluri**), copiile sunt o repetare a lor, de-a lungul copiei traseului dacă ai copiat și traseul, altfel de-a lungul aceluiași traseu. Schimbă originalul (primul element: tipul, grosimea, înălțimea sau alte mărimi, proprietățile) și fiecare copie care avea încă ce avea originalul primește schimbarea, în același pas de anulare. O copie pe care ai schimbat-o tu își păstrează ce i-ai dat și primește restul. Locul fiecărei copii rămâne al ei: originalul lungit sau mutat nu lungește și nu mută copiile. Merge membru cu membru și pentru o repetare de grupuri sau de mai multe elemente repetate împreună: o schimbare la un perete al grupului original ajunge la același perete din fiecare copie. (Ca fiecare copie să se schimbe oricând se schimbă oricare dintre ele, în tot proiectul, fă în schimb din original o componentă, **Grup → Fă componentă**.) **Explodează** încheie aranjarea: copiile rămân elemente obișnuite. O repetare pe un traseu are în plan două mânere pe prima copie, începutul și sfârșitul: trage-l pe oricare de-a lungul traseului și distanța de la început sau de la sfârșit urmează (copiile își păstrează identificatorii), iar **Schimbă calea** din proprietăți ia altă linie, polilinie, arc sau curbă liberă pe care dai clic, copiile mergând de-a lungul ei.

### Modul de editare al unei repetări

Dublu clic pe orice copie (sau **Editează repetarea** din proprietăți) deschide repetarea, cum deschizi un grup: restul modelului se estompează, bara de deasupra vederii spune *Editare Repetare · Array 3 › elementul 5*, iar un clic alege câte un element (un element-grup întreg). Primul element e **Sursa**, marcată așa în proprietăți:

- **Modifici sursa** și fiecare copie o urmează, inclusiv locul și forma: lungești peretele sursă, îl muți, schimbi forma unei linii desenate, iar fiecare copie se schimbă la fel acolo unde stă (în jurul unui centru, rotită odată cu ea), într-un singur pas de anulare. Tipul, mărimile și proprietățile ajung la copii ca întotdeauna.
- **Modifici o copie** și schimbarea e doar a ei, o abatere: bara de stare spune *Elementul 5 diferă acum de repetare*, iar secțiunea **Repetare** a copiei arată ce diferă (o mărime, **Poziție și formă**). Copia o păstrează când se schimbă sursa sau regula. Un buton mic lângă fiecare rând o resetează, iar **Readu la repetare** le resetează pe toate: copia revine la ce îi dă repetarea.

Apasă <kbd>Esc</kbd>, **Gata** sau dublu clic în afara repetării ca să ieși. În afara modului de editare, sursa mutată sau lungită singură își păstrează locul ei, ca orice copie.

![O repetare de stâlpi deschisă pentru editare: bara numește elementul, o copie arată ce diferă de repetare](shots/array-edit.webp)

### Repetări ale desenului

Repetarea merge și pe desen: linii, polilinii, dreptunghiuri, cercuri, arce și hașuri desenate, texte și simboluri, într-un plan, o secțiune, o fațadă sau o vedere de desen. Selectează-le și alege **Modificare → Repetare**, sau **Desen → Modificare → Repetare**, ori tastează `ARRAY`. Cele patru feluri sunt aceleași, în coordonatele vederii: pasul dat prin clic se dă în vedere, centrul e un punct al ei, iar traseul poate fi o linie, o polilinie sau un arc desenat pe ea. Copiile rămân o aranjare ca ale unui element, cu aceeași secțiune **Repetare** în proprietăți, iar toată repetarea e un singur pas de anulare.

Într-un plan, elementele și desenul selectate împreună se repetă împreună, fiindcă au aceleași x și y ale modelului. Într-o secțiune, o fațadă sau o vedere de desen se repetă doar desenul (elementele se repetă într-un plan sau în 3D), iar în vederea 3D doar elementele. Cotele și etichetele rămân deoparte, fiindcă măsoară sau numesc elementele lor. Lapin spune ce a lăsat deoparte.

![Dreptunghiuri desenate pe un plan, repetate pe un șir, o copie selectată](shots/array-draft.webp)

## Selecția pe niveluri de ansamblu

Unele elemente sunt părți ale unui întreg: stâlpii, riglele și panele unei hale metalice, părțile unui ansamblu (o cutie din Studio, un ansamblu citit dintr-un fișier IFC) și membrii unui grup. **Vedere → Selecție pe niveluri de ansamblu**, oprită la început, le alege așa cum e construit întregul. Primul clic pe o parte selectează întregul de sus: grupul sau hala. Cât timp e selectat, un clic în interiorul lui selectează partea cu un nivel mai jos, pe drumul spre ce ai atins, iar fiecare clic următor coboară încă un nivel, până la elementul însuși. Un clic pe altă parte a aceluiași întreg o selectează la același nivel. <kbd>Esc</kbd> urcă un nivel, iar sus renunță la selecție; și un clic în gol renunță. <kbd>Ctrl</kbd>+clic (<kbd>Cmd</kbd>+clic pe Mac) selectează direct elementul, iar <kbd>Shift</kbd> adaugă la selecție întregul de sus. Deasupra vederii, un șir de niveluri le numește, de la etaj la selecție: un clic pe unul îl selectează. Cât timp e selectată o parte dintr-un întreg, restul modelului se desenează ușor estompat. Funcționează la fel în 3D, în planuri, secțiuni și fațade. Un dreptunghi sau un lasou de selecție ia întregurile de sus. Dublu-clicul deschide în continuare un grup pentru editare; în interiorul lui, coborârea pornește de sub grup. Alegerea se păstrează pe acest calculator și se află și în **Vedere → Setările vederii**.

![Coborât într-o hală metalică: rigla selectată, șirul de niveluri deasupra vederii 3D](shots/drill-select.webp)

## Fișierele importate

Fiecare fișier IFC, Fragments sau rețea pe care îl imporți intră ca un singur grup, cu numele fișierului. Debifează **Ca un singur grup** la importul IFC ca să aduci elementele libere. Un fișier legat nu se grupează: e deja o legătură, doar pentru citire (vezi [Import și export](import-export.md)). Elementele citite dintr-un fișier ca referințe (dintr-un IFC, dintr-o rețea) se mută, se rotesc, se oglindesc și se copiază împreună cu grupul lor ca orice element; forma lor rămâne cea din fișier.

## Selectarea unei regiuni în 3D

**Vedere → Selectare regiune** (<kbd>SR</kbd>) face din tragerea cu butonul stâng în 3D o selecție, ca în planuri. Trasă spre dreapta, o fereastră ia ce e cuprins în întregime în ea. Trasă spre stânga, un crossing ia tot ce atinge. Apasă <kbd>Space</kbd> în timp ce tragi ca să desenezi un lasou, și <kbd>Shift</kbd> ca să adaugi la selecție. Cât e pornită, butonul drept rotește vederea, iar cel din mijloc o mută. **×** de pe eticheta ei, sau din nou <kbd>SR</kbd>, o oprește. Ia și liniile desenate arătate în 3D și axele rețelei, fiecare axă separat, așa că **Move** și **Copy** le mută în 3D.

În stilul de navigare al Lapin, <kbd>Alt</kbd> + tragere cu stânga desenează aceeași regiune, fără un mod de pornit; în stilurile Revit-like, AutoCAD-like, ArchiCAD-like, SketchUp-like, Blender-like și Rhino-like o face o simplă tragere cu stânga (vezi *Stiluri de navigare cu mouse-ul* în Interfața și scurtăturile).

![Un crossing tras peste casă în 3D](shots/select-region-3d.webp)

## Ascunderea temporară

**Vedere → Ascunde** (<kbd>HH</kbd>) ascunde selecția în vederea 3D. **Izolează** (<kbd>HI</kbd>) ascunde tot restul; ce desenezi cât timp e pornit se arată, luat în izolare. **Arată tot** (<kbd>HR</kbd>), sau **×** de pe etichetă, aduce totul înapoi. Nimic nu se salvează și nu se șterge: e un mod de a ajunge la ce e în interiorul unui model importat cât timp îl cureți. Clic dreapta în vederea 3D oferă aceleași intrări (**Ascunde**, **Izolează** și, cât timp ceva e ascuns, **Arată tot**): ce e sub cursor se selectează întâi, dacă nu e deja selectat.
