---
title: Niveluri și planuri
order: 60
summary: Adaugi niveluri, le setezi cotele și vezi alt nivel sub planul pe care desenezi.
---

<!-- video levels -->

## Niveluri

Navigatorul proiectului listează nivelurile sus, cel mai înalt primul. **+** de lângă **Niveluri** adaugă un nivel peste cel mai înalt. Săgeata dinaintea **Niveluri** strânge lista și o deschide din nou (păstrat pe acest calculator, ca la celelalte secțiuni ale navigatorului); de la treisprezece niveluri în sus lista deschisă se derulează singură, înaltă de vreo douăsprezece rânduri, ca vederile și planșele de dedesubt să rămână la îndemână, iar nivelul pe care lucrezi rămâne la vedere.

**Mai multe niveluri deodată.** Butonul de lângă **+** (sau **Adnotări → Repere → Niveluri noi…**) deschide **Niveluri noi**. Scrie **Înălțimile de etaje** de jos în sus, despărțite prin spații, cum se scriu distanțele în Rețea de axe: `3*3000 2800` face patru etaje, trei de 3000 și unul de 2800. Primul stă pe **Cota de bază** (partea de sus a celui mai înalt nivel, dacă nu scrii alta); fiecare următor stă pe cel de dedesubt. **Nume** e un model în care `{n}` e numărul, numărat de la **Primul număr**: `Level {n}` de la 3 dă Level 3, Level 4…. Lista de alături arată fiecare nivel nou cu cota lui. Nivelurile care există rămân cum sunt, iar cele noi sunt un singur pas de anulare.

![Niveluri noi: patru etaje din înălțimile lor](shots/new-levels.webp)

**Redenumirea nivelurilor.** Click dreapta pe un nivel în browserul de proiect și alege **Redenumește**, sau pune focusul pe rând și apasă <kbd>F2</kbd>; scrie numele și apasă <kbd>Enter</kbd> (<kbd>Esc</kbd> păstrează numele vechi). Dublu clic deschide în continuare doar nivelul.

**Ștergerea unui nivel.** Apasă coșul de la capătul rândului lui în browserul de proiect sau dă click dreapta pe nivel și alege **Șterge nivelul**; Lapin întreabă întâi (<kbd>Delete</kbd> pe un rând cu focus face la fel). Vederile lui în plan se șterg odată cu el, într-un singur pas de anulare (<kbd>Ctrl</kbd>+<kbd>Z</kbd> aduce totul înapoi). Un nivel care mai are elemente pe el nu se șterge: Lapin spune asta, iar tu muți sau ștergi mai întâi elementele. **Șterge** din Proprietățile nivelului și coșul din bara de selecție fac același lucru.

**Toate nivelurile într-un tabel.** Butonul **Niveluri…** de lângă **+** (și **Gestionare → Setări → Niveluri…**, **Gestionare → Setările proiectului…**, sau `LEVELS` în linia de comandă) deschide un tabel cu toate nivelurile, cel mai înalt primul: **Nume**, **Cota de bază**, **Înălțime**, **Cota de sus** calculată din ele și intervalul de vizibilitate al planului nivelului: **Sus**, **Plan de secțiune**, **Jos** și **Adâncimea vederii**. Fă clic într-o celulă și scrie; <kbd>Enter</kbd> păstrează modificarea și trece în celula de dedesubt, deci o coloană întreagă de nume se scrie dintr-o suflare. Fiecare modificare este un pas de anulare și face ce face același câmp în altă parte: numele ca în browser, cota de bază și înălțimea ca în proprietățile nivelului (mutarea bazei păstrează cota de sus), intervalul ca în **Vizualizare → Interval de vizibilitate**. Sus, Jos și Adâncimea vederii sunt decalaje față de nivelul pe care le fixează dialogul Interval de vizibilitate (sfatul coloanei îl numește); un nivel fără plan propriu arată intervalul implicit și primește planul când îi stabilești prima dată un interval. Dacă proiectul refuză o valoare, motivul apare sub tabel. Două niveluri pot avea același nume; tabelul o spune lângă ele.

Selectează un nivel ca să vezi **cota de bază** și **cota superioară**. Oricare poate fi deasupra sau dedesubtul cotei ±0,00. Înălțimea nivelului e distanța dintre ele. Când muți baza, partea de sus rămâne pe loc. Un proiect nou începe cu Foundations, Ground floor și First floor. Un nivel are cel mult 100 m înălțime și stă în ±10 km față de ±0,00: o valoare scrisă în altă unitate e refuzată. O scară care ar urca mai mult de 50 m până la nivelul de deasupra se oprește acolo și spune de ce.

![Proprietățile unui nivel: cota de bază, cota superioară și înălțimea](shots/level-properties.webp)

Fiecare nivel are planul lui sub **Planuri**. Dublu clic pe un plan ca să desenezi pe acel nivel. Nivelul pe care desenezi apare în caseta din stânga sus a vederii.

În secțiuni și fațade fiecare nivel e marcat în dreapta cu numele și cota lui. Clic pe linia unui nivel acolo îl selectează; trageți-l apoi în sus sau în jos (sau folosiți **Move**, <kbd>M</kbd>): nivelul și tot ce stă pe el urcă sau coboară cu atât, cu înălțimea păstrată, iar etajul de sub el își păstrează partea de sus pe el, într-un singur pas de anulare. Un nivel se mută doar în sus sau în jos; pentru o copie, folosiți butonul de duplicare de lângă el din browserul proiectului. **Gestionare → Stiluri de obiecte → Linii ascunse** stabilește și **semnul cotei de nivel**: triunghi gol, triunghi cu jumătatea stângă neagră (cum îl desenează standardul românesc), triunghi negru sau liniuță, și mărimea lui pe hârtie.

**Cota unui nivel tastată într-o secțiune sau o fațadă.** Un nivel selectat acolo își arată distanțele temporare: până la nivelul de dedesubt și până la cel de deasupra, în unitățile vederii. Clic pe una, tastați distanța și apăsați <kbd>Enter</kbd>: nivelul se mută ca să fie la acea distanță de vecinul lui. Un clic pe numărul semnului de nivel (cota lui, +3.00) cere în schimb noua cotă. În ambele cazuri nivelul se mută între vecinii lui, care rămân pe loc: etajul de sub el își păstrează partea de sus pe el (înălțimea lui urmează), iar nivelul însuși își păstrează partea de sus unde era. Un clic pe punctul de la capătul unei distanțe face ca nivelurile de deasupra să se mute odată cu acesta (încă un clic le lasă unde sunt), iar caseta deschisă din numărul semnului are aceeași alegere, **Nivelurile de deasupra**: **rămân unde sunt** sau **se mută odată cu el**. Mutându-se odată cu el, nivelurile de deasupra urcă sau coboară cu tot atât și fiecare etaj își păstrează înălțimea; distanța până la nivelul de deasupra mută atunci nivelurile de deasupra, acesta rămânând pe loc. Un nivel se mută doar între vecinii lui (sau, mutând și pe cele de deasupra, niciodată sub cel de dedesubt): o mutare care l-ar trece de altul e refuzată, la fel una care ar lăsa un element fără înălțime, iar mesajul numește elementul.

**Ce fac elementele când se mută un nivel.** Tot ce se raportează la nivel îl urmează. Ce stă pe nivel (pereți, plăci, stâlpi, uși) își păstrează decalajul bazei și se mută cu el. Un perete sau un stâlp cu partea de sus pe acel nivel (**Sus** e **Etajul de deasupra** sau acel etaj) se lungește sau se scurtează, cu decalajul de sus păstrat; la fel grinzile de sub el. Un perete sau un stâlp cu înălțime proprie (**Înălțime neconectată**) își păstrează înălțimea. Fiecare mutare e un singur pas de anulare, iar elementele își păstrează identificatorii.

![Un nivel selectat într-o secțiune: distanțele până la nivelurile de dedesubt și de deasupra și numărul semnului lui](shots/level-move-section.webp)

![Etajul 1 tastat la +3.30: pereții și stâlpul parterului au urcat cu el](shots/level-move-section-after.webp)

**Verificarea în 3D a mutării unui nivel.** Înainte ca un nivel să se mute (când îi scrii **cota de bază**, **cota superioară** sau înălțimea, ori îi tragi sau îi muți linia într-o secțiune sau o fațadă), Lapin calculează ce ar face modificarea în model și, când contează, o arată întâi în vederea 3D. Tot ce nu e atins de modificare apare estompat. Cu **roșu** e ce ar fi eliminat sau ar rămâne cu o problemă (de exemplu un perete al cărui capăt de sus ar ajunge sub bază). Cu **verde** e ce ar fi prelungit sau creat: pereții care urcă până la nivelul pe care îl ridici cresc, iar o cutie colorată arată până unde ar ajunge fiecare. Cu **galben-portocaliu** e ce și-ar schimba altfel înălțimea sau decalajul, cum sunt pereții unui nivel a cărui parte de sus rămâne pe loc când baza urcă. Ce doar urcă sau coboară odată cu nivelul își păstrează culorile. O bară în partea de sus a vederii numără fiecare culoare. Apasă <kbd>Enter</kbd> sau **Confirmă** ca să faci modificarea, într-un singur pas de anulare; <kbd>Esc</kbd> sau **Renunță** lasă modelul cum este. **Fișier → Preferințe → General → Modificări de nivel** stabilește când: **Când elimină, strică sau remodelează multe elemente** (implicit: ceva eliminat sau stricat, ori zece sau mai multe elemente care își schimbă forma), **Mereu** sau **Niciodată**.

![Etajul ridicat cu 400 mm: pereții care urcă până la el cu verde, restul estompat, și bara de confirmare](shots/level-move-review.webp)


Cotele de nivel se scriu în unitățile proiectului: în metri (+3.00) într-un proiect metric, cum le scriu planșele, și în picioare și țoli (+9'-10 1/8") într-unul imperial. Le urmează browserul, caseta din stânga sus a vederii, marcajele de nivel din secțiuni și fațade și cotele de nivel.

## Cote relative sau absolute

Cotele se scriu relativ la ±0,00, dacă nu spui altfel. **Gestionare → Amplasament → Niveluri** stabilește cum le scrie tot proiectul:

- **Cotele scrise ca**: **Relative la ±0.00** (+3.00, implicit), **Altitudini (absolute)** (+653.00, înălțimea față de nivelul mării, cum o cere secțiunea de racordare dintr-o autorizație de construire) sau **Ambele** (+3.00 (+653.00)).
- **Nivelul cotei zero**: nivelul a cărui cotă e ±0,00 pe planșe (parterul, de exemplu). **Niciunul** păstrează 0,00 al modelului. Modelul nu se mută.
- **±0.00 =**: altitudinea cotei ±0,00. Scrie 650.00 și cota punctului de bază se stabilește astfel încât ±0,00 să fie la 650,00; modelul nu se mută. Alături, nota de legare cum o scriu planșele: ±0.00 = +650.00.

![Gestionare → Amplasament → Niveluri: ambele, ±0.00 = 650.00 și notația](shots/level-datum.webp)

Altitudinea e întotdeauna cota punctului de bază; cota punctului topografic e doar informativă. Toate cotele o urmează: semnele de nivel din secțiuni și fațade, cotele de nivel, cotele punctuale, platformele, etichetele curbelor de nivel, cotele radierelor rigolelor, baza golurilor, jetoanele de cotă ale simbolurilor, documentele și indicatoarele.

![O secțiune cu semnele de nivel +0.00 (+650.00)](shots/level-datum-section.webp)

O vedere poate spune altfel: **Niveluri** în proprietățile vederii (ca proiectul, relative, absolute sau ambele). Pe o planșă, **Cotele în vederile ei** le setează pe toate vederile puse pe ea deodată, iar fiecare vedere păstrează alegerea. O singură cotă de nivel își alege reperul în **Scrisă ca**, la fel cotele punctuale ale unui teren: **Scrisă ca** lângă **Cote punctuale** în proprietățile terenului le setează pe toate (ca vederea, relative, absolute sau ambele). Legenda analizei de cote a unui teren scrie cotele cum le scrie vederea din față.

**În extrase.** O coloană de cote a unui extras de câmpuri (cota unui nivel, `storey.elevation`, sau orice altă înălțime din model) primește un format de cotă în rândul ei (lista de după **Format**): **nu e cotă** scrie numărul ca înainte; **ca proiectul**, **relative la ±0.00**, **absolute (altitudini)** sau **ambele** o scriu cum scriu planșele cotele. O coloană de cote își listează valorile și nu se adună niciodată în linia de total.

**Notația.** Sub **Niveluri**, blocul **Notație** stabilește textele: cota relativă `{level}`, altitudinea `{altitude}`, ambele `{level} ({altitude})`, nota de legare `{level} = {altitude}`, semnul zero ±, plusul, minusul și plusul dinaintea unei altitudini. Presetările sunt orientative, de verificat după practica după care lucrezi: **Franța (NGF)** scrie 653.00 NGF, fără plus; **România (MN75)** +653.00 MN75; **Germania (NHN)** 653.00 ü. NHN. Un simbol sau un indicator citește `{level.altitude}`, `{level.relative}`, `{level.tie}`, `{project.altitude}` și `{project.levelTie}`; un document `{{project.altitude}}`, `{{project.levelTie}}` și, pentru fiecare nivel, `{{storey.altitude}}` și `{{storey.level}}`.

**În IFC.** Exportul scrie altitudinea ca ElevationOfRefHeight al IfcBuilding (și, ca înainte, RefElevation al IfcSite și înălțimea conversiei de hartă); cotele nivelurilor rămân ale modelului. Modul și nivelul cotei zero merg cu datele proprii ale lui Lapin și revin când Lapin citește fișierul. Un IFC din alt program, fără conversie de hartă, dă unui proiect fără altitudine altitudinea lui, din ElevationOfRefHeight, altfel din RefElevation.

Nimic nu se salvează până nu schimbi ceva: un proiect făcut de o versiune mai veche își scrie cotele ca înainte.

## Nivelul de dedesubt

Ca să vezi alt nivel în timp ce desenezi, alege-l în lista **Fundal** din bara planului. Planul acelui nivel se desenează dedesubt, estompat și gri, așa cum îl arată vederea lui de plan: cu ce e desenat pe ea și cu un DXF importat în ea. Vin doar elementele lui, nu și adnotările: axele, cotele de nivel, cotele, etichetele, textele, numele încăperilor și marcajele secțiunilor rămân pe planul lor, așa că o axă comună ambelor niveluri se desenează o singură dată, de planul în care ești (un DXF importat pe acel nivel vine tot întreg, cu textele lui). Te poți prinde (snap) de el, dar nu-l poți selecta.

Ca să vezi dacă pereții și golurile se aliniază, colorează fundalul: lângă lista **Fundal**, butonul de culoare îl pictează într-o singură culoare (**×** de lângă el revine la gri), iar cursorul îi fixează intensitatea, de la 5 la 100 %. Fiecare schimbare e un pas de anulare. Aspectul ține de vederea planului și se salvează cu proiectul, deci revine pe alt calculator și la cei cu care împarți proiectul. Planul unui nivel care nu are încă o vedere proprie devine vederea lui de plan când îi schimbi aspectul, cu nivelul ales la **Fundal** cu tot. Un aspect pe care acest calculator l-a ținut minte pentru un plan dintr-o versiune mai veche se vede în continuare și intră în vedere prima dată când îl schimbi.

![Etajul desenat peste parter, cu parterul ca fundal](shots/underlay.webp)

**Trace** din bara planului (<kbd>Alt</kbd>+<kbd>T</kbd>) ascunde fundalul și îl arată din nou dintr-un clic, fără să schimbe proiectul, ca Trace din Archicad; butonul cu săgeți de lângă el (<kbd>Alt</kbd>+<kbd>Shift</kbd>+<kbd>T</kbd>) trece fundalul la nivelul de dedesubt, la cel de deasupra și la niciunul. Lista **Fundal** oferă și **Vederi și referințe**: orice altă vedere în plan (un plan de tavan reflectat, alt plan al unui nivel cu domeniul lui) sau o referință (mai jos) poate fi fundalul, câte una o dată.

**Blochează vederea între planuri** (Fișier → Preferințe → Navigare cu mouse-ul, dezactivat implicit) păstrează același punct al clădirii în centrul ecranului, cu același zoom, când treci de la un plan la altul, fie alt etaj, fie alt plan al aceluiași etaj. Participă doar planurile: secțiunile, fațadele, vederile de desen, planșele și 3D își păstrează camera. Planurile deschise alăturat (Split View) se urmează unul pe altul cât timp panoramezi și faci zoom pe unul dintre ele. Cu comutatorul pornit, bara planului arată **Blocat**; un clic pe el face ca planul să-și păstreze zoom-ul și poziția proprii (un plan de detaliu), iar un al doilea clic îl readuce.

Fundalul doar te ajută să desenezi; nu se tipărește. Ca să tipărești pe un plan elementele altor niveluri, deschide proprietățile vederii de plan și alege-le în **Etaje afișate**. Poți arăta câteva niveluri sau pe toate, în halftone dacă vrei. Ușile, ferestrele, scările, mobilierul și celelalte elemente ale lor pe care un plan le desenează printr-un simbol își desenează simbolul, ca pe planul propriului nivel (tot în halftone când l-ai ales), iar pardoseala planului nu le ascunde. Un plan al cărui domeniu al vederii coboară sub propriul nivel (**Domeniul vederii**: **Jos** sau **Adâncimea vederii** pe nivelul de dedesubt, ori nelimitat) desenează și tot ce se află în acel domeniu, pe orice nivel ar sta, văzut de sus, cum desenează o secțiune ce îi cuprinde domeniul; cu domeniul pe propria pardoseală (implicit) arată doar nivelul lui. Scările, ușile, ferestrele, mobilierul și celelalte elemente pe care un plan le desenează printr-un simbol își păstrează acolo simbolul, la nivelul de detaliu al planului, ca pe planul propriului nivel (o scară întreagă, cu linia de pas și mâinile curente, fiindcă stă toată sub tăietură); când doar domeniul vederii le arată, sunt ascunse unde ceva văzut de plan stă deasupra lor, de exemplu un planșeu între ele sau peretele de deasupra unei uși. Pereții, planșeele și celelalte elemente se desenează prin conturul lor văzut de sus.

## Referințe

**Referințele** din browserul proiectului țin desene separat de orice vedere: o ridicare, un plan de situație, un desen scanat sau un PDF peste care calchiezi. Nu încarcă niciodată desenul propriu al unui plan, iar fiecare plan ține minte pe care le arată.

- **+** face o referință și o deschide. Importă în ea un PDF, o imagine sau un DXF (**Fișier → Import**) sau desenează în ea, ca în orice vedere de desen; coordonatele ei sunt ale planului. **Fundal de așezare** din bara ei pune în spate, estompat, planul unui nivel sau o vedere în plan, ca să așezi desenul față de el; te poți prinde de el. Planul din care ai făcut-o o arată imediat.
- În listă, fiecare rând lucrează pe planul din față: ochiul o arată sau o ascunde acolo, cursorul îi fixează opacitatea, **U**/**O** o desenează sub plan sau peste el, iar imprimanta o tipărește pe planșele acelui plan (oprită la început: o referință rămâne pe ecran până ceri altfel). Un dublu-clic sau **Editează referința** din meniul de clic dreapta o deschide; tot acolo sunt **Nu în acest plan** și **Șterge referința**.
- Un plan se prinde de referințele pe care le arată; ele nu se selectează niciodată în el.
- Un DXF legat (**Fișier → Import → Leagă DXF sau DWG…**) apare și el: ochiul, opacitatea și **U**/**O** merg la fel, plan cu plan, iar imprimanta lui e **Printed on sheets** al legăturii.
- Referințele sunt desene de lucru, nu elemente de construcție: nu se scriu în IFC și nu se cuantifică.

## Copierea pe alte niveluri

Ca să repeți pereți, plăci sau un plan întreg pe alte niveluri, selectează-le (pereți cu ușile și ferestrele lor, plăci, încăperi, un grup…) și alege **Modifică → Copiază pe niveluri**. Poți și să scrii `COPYSTOREY` în linia de comandă sau să dai clic dreapta pe selecție într-un plan sau în vederea 3D. Bifează nivelurile pe care copiezi. **Toate deasupra** și **Toate dedesubt** bifează toate nivelurile de peste sau de sub nivelul selecției, iar Shift-clic bifează toate nivelurile dintre cel pe care dai clic și ultimul pe care ai dat clic. Nivelul pe care stă selecția nu se poate bifa.

![Copiază pe niveluri: două niveluri bifate și opțiunile](shots/copy-to-storeys.webp)

- **Relativ** (implicit): fiecare copie stă la aceeași înălțime peste nivelul ei nou ca originalul peste al lui. Un perete desenat la parter stă pe etaj.
- **Absolut**: fiecare copie rămâne unde e originalul în spațiu, pe nivelul nou. Decalajul bazei ei compensează diferența.
- **Și elementele găzduite**: ușile și ferestrele merg cu pereții lor, iar golurile cu ce taie. Etichetele și cotele elementelor copiate trec din planul nivelului lor în planul nivelului nou. O încăpere își ia finisajele, iar o scară spațiul de sub ea. Debifează opțiunea ca să copiezi pereții fără uși și ferestre.
- **Refă relațiile dintre copii**: pereții îmbinați într-un colț sau într-un T se îmbină la fel pe fiecare nivel nou. Un perete atașat de o placă sau de un acoperiș copiat împreună cu el se atașează de copia lui. Un grup devine un grup al copiilor, iar un ansamblu se copiază întreg. O scară urcă până la nivelul de deasupra celui nou și își face golul ei în placa de acolo.
- **Sari peste duplicate**: un nivel care are deja același element în același loc nu primește încă unul. Mesajul de jos spune câte au fost sărite.

Copiile folosesc aceleași tipuri ca originalele și primesc GlobalId-uri IFC noi. Toate copiile sunt un singur pas de anulare și rămân selectate după aceea, ca să le poți muta sau schimba împreună. Într-o sesiune comună, copiile unui invitat le anulează doar invitatul.

![Pereții și placa parterului copiate pe cele două niveluri de deasupra, în 3D](shots/copy-to-storeys-3d.webp)

Ca să muți selecția pe alt nivel, alege **Modifică → Mută pe nivel**. Păstrează înălțimile elementelor peste nivelul nou sau le lasă unde sunt în spațiu.

## Cota unui element

Un element de pe un nivel stă la cota nivelului și la un decalaj față de ea. **Proprietăți → Amplasare** arată **Nivel**, **Decalaj față de nivel** și **Cotă** față de ±0,00: baza unui perete sau stâlp, fața de sus a unei plăci sau grinzi (decalajul grinzii e față de fața de sus a nivelului, unde începe nivelul de deasupra, așa că apare ca **Decalaj sus (de la nivelul de deasupra)**), fața de jos a unei fundații (nivelul de jos al tipului ei sub nivel, plus decalajul). Scrie oricare dintre cifre și cealaltă o urmează: elementul se mută în toate vederile, într-un singur pas de anulare. Ca să pui un element pe alt nivel, schimbă-i **Nivel**. Ce desenezi într-un plan stă pe nivelul acelui plan.
