---
title: Instalații
order: 57
summary: Desenează instalațiile de încălzire, apă, canalizare, electrice, ventilație, gaze și motorină ca scheme pe plan, cu surse, consumatori și traseele dintre ele, alimentarea cu gaz din stradă, și exportă-le ca rețea IFC.
---

Fila **Instalații** desenează instalațiile clădirii așa cum le schițează un inginer: un sistem pentru fiecare serviciu, **sursa** lui (o centrală, un apometru, o coloană, un tablou electric, un ventilator), **consumatorii** (radiatoare, lavoare, WC-uri, prize, corpuri de iluminat, difuzoare) și **traseele** dintre ei. Fiecare nod e un element IFC adevărat, cu porturile lui; fiecare traseu e un segment de conductă, tubulatură sau cablu; conexiunile țin când muți lucrurile.

![Fila Instalații](shots/ribbon-mep.webp)

## Un sistem dintr-un clic

Fila Instalații își adună uneltele în trei grupuri: **Sistem** (**Sistem nou** ▾ cu serviciile, **Editează sistemul**, **Sisteme…**, **Plan instalații**, **Porturi libere**, **Etichetează sistemul** și **Extrase** ▾), **Trasee** (**Traseu**, **Plasează nod**, editările traseului, **Închide bucla** și **Stradă** ▾) și **Suporturi de cabluri și ventilatoare** (**Jgheab de cabluri**, **Ventilatoare** ▾, **Pozează în suportul de cabluri**, **Tub spre gura de evacuare**, **Tipuri de ventilatoare**). Un buton cu ▾ deschide lista lui; fiecare unealtă își păstrează literele, iar **Comenzi…** și **Uneltele mele** o găsesc ca până acum.

Sub **Sistem nou**, alege serviciul (**Încălzire**, **Apă**, **Apă caldă**, **Canalizare**, **Electrice**, **Ventilație**) și dă clic în plan. Lapin plasează sistemul întreg: sursa unde ai dat clic, un prim consumator la câțiva metri și traseul dintre ei. Sistemul se deschide pentru editare.

![Un sistem de încălzire pe planul parterului: centrala, două radiatoare sub ferestre și traseele dintre ele](shots/mep-plan.webp)

În modul de editare tot ce nu e sistemul e estompat și doar nodurile și traseele lui pot fi alese. Trage sursa și consumatorul unde trebuie: traseul lor urmează. Adaugă consumatori cu **+ Radiator**, **+ Lavoar**… din panoul de proprietăți, sau cu **Noduri → Plasează nod**, care pune orice rol alegi în bara liniei de comandă (încălzire, sanitare, electrice, aer, fitinguri, gaz, păcură, alarmă de incendiu, hidranți; fiecare rol își păstrează literele, de exemplu <kbd>RA</kbd> pentru radiator): fiecare consumator nou se leagă la sistem printr-un traseu propriu, de la cel mai apropiat port liber al sursei, sau de la cel mai apropiat traseu (un teu). O priză sau un corp de iluminat se leagă în continuare de la cel mai apropiat de felul lui deja cablat (sau de la tablou ori de la un întrerupător, care e mai aproape), niciodată printr-un teu: o doză electrică primește mai multe cabluri. **Gata** (sau <kbd>Esc</kbd>) iese din editare și îți spune câte coturi și teuri face sistemul și ce a rămas liber. **Editează sistemul** (<kbd>ES</kbd>) îl deschide din nou.

## Trasee

**Traseu** (<kbd>RN</kbd>) desenează un traseu punct cu punct; apasă <kbd>Enter</kbd> ca să termini. Un capăt care cade pe un port care îl poate primi se conectează la el; un capăt care cade pe un traseu al aceluiași sistem se ramifică din el. Unde două porturi ale unui nod sunt cam la fel de aproape (*in* și *out* ale unui întrerupător), traseul ia primul port disponibil al nodului în sensul potrivit: un traseu care pleacă dintr-un nod ia un port care dă, unul care sosește ia un port care primește.

### Întâi porturile

Cât timp **Traseu** e pornit, porturile vin primele. Adu cursorul lângă un port care mai poate lua un traseu (al serviciului traseului, din orice sistem) și se prinde acolo înaintea oricărui perete, muchii sau fețe, cu un marcaj rotund și numele nodului și al portului lângă el (**503 1 · top**). Într-o vedere 3D portul se ia chiar și când un perete stă în fața lui, astfel că o doză din perete se atinge din orice parte, iar porturile **sus** și **jos** ale unei doze, unul deasupra celuilalt, se deosebesc după locul în care dai clic. Un capăt pus pe un port merge pe acel port. Mânerul de capăt al unui traseu tras pe un port (la cel mult 15 cm) îl leagă acolo, într-un singur pas de anulare; ține <kbd>Shift</kbd> ca să-l tragi liber.

**Numele porturilor** (grupul Trasee) scrie lângă fiecare port numele lui în vederile 3D, ca să vezi care port e care înainte să desenezi; apasă din nou ca să le ascunzi. Alegerea se păstrează pe acest calculator.

![Traseu pornit: cursorul lângă o doză din perete se prinde de portul ei, cu numele lui](shots/mep-port-snap.webp)

![Numele porturilor pornit: porturile fiecărei doze numite în 3D](shots/mep-port-names-3d.webp)

### Mai multe trasee pe un nod

Un port de țeavă sau de tubulatură primește un singur traseu: o ramificație e un teu. Un port **electric** (al tabloului, al prizei, al corpului de iluminat, al întrerupătorului) primește **mai multe trasee**, cum o doză primește mai multe tuburi prin preștanțări: desenează alimentarea până la o priză, apoi traseul următor din aceeași priză la următoarea, și prizele se leagă una după alta fără teu. Portul *out* al tabloului primește toate circuitele care pleacă din el. În panoul de proprietăți un astfel de port e marcat ⧉ și spune câte trasee are (**conectat ×3**). O buclă de alarmă de incendiu rămâne un traseu care intră și unul care iese din fiecare aparat.

### Desenarea pe înălțime

Un traseu stă pe un plan al sistemului său: pardoseala, tavanul sau peretele, fiecare la cota pe care o dă **Sisteme…** (implicit 0,20 m, 2,40 m și 1,10 m peste nivel). Cât desenezi, caseta de lângă cursor arată lungimea și unghiul tronsonului și, după ele, planul și cota lui (**tavan +2400**); pe un nivel care nu e la cota zero a proiectului arată și cota față de zero (**±0 +5400**). Bara liniei de comandă stabilește planul pe care pornește un traseu nou (**ca sistemul**, **pardoseală**, **tavan**, **perete**, sau o **cotă** pe care o tastezi).

După ce ai pus primul punct, apasă o tastă ca să schimbi planul tronsonului pe care îl desenezi:

| Tasta | Tronsonul de la ultimul punct |
|---|---|
| <kbd>F</kbd> | pe pardoseală |
| <kbd>C</kbd> | pe tavan |
| <kbd>W</kbd> | pe perete |
| <kbd>E</kbd> | la o cotă pe care o tastezi, apoi <kbd>Enter</kbd> (<kbd>Esc</kbd> renunță) |

Cât unealta desenează, literele acestea sunt opțiunile ei, ca opțiunile unei comenzi: nu pornesc altă unealtă. Înainte de primul punct sunt scurtăturile obișnuite. După o lungime tastată, litera unei unități rămâne a unității: 2400c înseamnă 2400 cm.

Când planul se schimbă după ce ai desenat câteva tronsoane, traseul urcă sau coboară în ultimul punct pus: acolo apare un tronson vertical, cu câte o curbă la fiecare capăt. Caseta arată saltul (**↑ +2200**). Rămâne un singur traseu, făcut într-un singur pas de anulare, iar planul marchează locul cu semnul de urcare / coborâre: un cerc cu punct unde traseul urcă, cu un x unde coboară. **Redesenează traseul** primește aceleași taste pentru traseul nou.

![Desenarea unui traseu: după al doilea punct, C duce tronsonul următor pe tavan; caseta arată planul, cota lui și urcarea](shots/mep-run-heights.webp)

![Același traseu în 3D: pe pardoseală, drept în sus la colț, apoi pe tavan](shots/mep-run-rise-3d.webp)

Tronsoanele unui traseu rămân în unghi drept față de axele planului, dacă materialul lui nu are reguli de pozare (cu MEP Pro: cupru în pași de 45°, PVC cu cel mult 45° pe colț). Oprește **Ortho** în bară ca să desenezi în orice unghi. O lungime sau un unghi tastate în casetă se iau exact cum le-ai tastat, ca la pereți.

Un traseu stă în planul lui (pardoseală, tavan, perete) sau la cota lui și urcă ori coboară la port la fiecare capăt. Bifează **Port la port** în bară ca să-l desenezi **drept de la port la port**: capetele lui merg pe porturi așa cum sunt, iar cota lui trece uniform de la un port la celălalt, fără să coboare la plan, astfel că două doze dintr-un perete la aceeași înălțime se leagă printr-un singur tub orizontal (oprește și **Ortho** pentru unul oblic). Un traseu deja desenat se schimbă la fel cu **Drept de la port la port** în proprietățile lui.

### Capete libere

**Conectează** leagă capătul unui traseu la un nod sau la alt traseu; **Deconectează** îl eliberează. Pe un nod, Conectează ia primul lui port disponibil. **Porturi libere** selectează tot ce e încă neconectat.

Ca să muți capătul unui traseu pe **alt port** al aceluiași nod, selectează traseul: în panoul de proprietăți fiecare capăt aflat pe un nod are o listă cu porturile nodului pe care poate merge (cele libere și cele care primesc mai multe trasee); alege unul și traseul îl urmează, într-un singur pas de anulare. Scripturile fac același lucru cu `mep.connect` și portul numit.

Cât un sistem e în modul de editare, fiecare port liber și fiecare capăt de traseu neconectat are un mic semn roșu. Bara de editare le numără (**2 capete libere**); dă clic pe număr ca să le selectezi. Capetele deschise ale altor sisteme nu se marchează în planuri, ca lucrul neterminat în altă parte să nu le încarce; **Marcaje de capete deschise** (grupul Sistem) trece la semnele tuturor sistemelor în planurile disciplinei instalații, și înapoi. Semnele apar doar pe ecran: planșele, PDF-ul și exporturile nu le arată niciodată.

![Un sistem în modul de editare: cele două capete libere marcate, numărul lor în bară](shots/mep-open-ends.webp)

## Modelarea unui traseu

Selectează un traseu: punctele lui stau pe linie așa cum e desenată, chiar și după ce muți nodurile pe care le leagă.

- **Trage un punct** ca să muți colțul acela liber.
- **Trage mijlocul unui tronson** ca să-l muți lateral; tronsoanele vecine se lungesc, așa că un traseu în unghi drept rămâne în unghi drept. Dacă muți primul sau ultimul tronson, Lapin face acolo un decroș, iar capătul rămâne pe port.
- **Ctrl-clic** pe un punct îl scoate, pe mijlocul unui tronson adaugă unul; **Adaugă punct** pune unul unde dai clic.
- **Ocolire** (<kbd>DU</kbd>) duce un traseu pe lângă ceva care îi stă în cale: dă clic pe traseu unde începe ocolirea, apoi unde se termină, pe același tronson, apoi mergi în partea în care iese și dă clic (sau scrie distanța). Traseul iese, merge paralel și revine, cu patru colțuri noi; conexiunile rămân.
- **Redesenează traseul** (<kbd>RP</kbd>) dă unui traseu un drum nou: selectează-l (sau începe pe el) și desenează drumul punct cu punct, <kbd>Enter</kbd> ca să termini. Traseul își păstrează sistemul, dimensiunea și conexiunile, iar capetele revin pe porturi.
- **Modifică → Împarte elementul** taie un traseu în două unde dai clic: o **mufă** (un fiting pe traseu, IfcPipeFitting CONNECTOR) leagă cele două părți la tăietură, cu capetele în mijlocul ei, ca lungimile lor să facă cât traseul. A doua parte preia ce era la capătul traseului, iar fiecare ramificație rămâne pe partea în care se leagă. Un traseu pereche (tur și retur) rămâne acolo cu două capete libere. **Modifică → Taie/Prelungește elemente** aduce capătul unui traseu la o limită (capătul se desprinde de racordul pe care era), iar **Paralelă** copiază un traseu paralel. O ramificație pe partea pe care o taie un trim refuză.
- **Continuă traseul.** Clic dreapta pe mânerul de la un capăt al unei balustrade, al unui traseu MEP, al unei alei, al unui drum sau al unui zid de sprijin → **Continuă traseul** (ori scrie **CONTINUE** cu elementul selectat și dă clic lângă un capăt): clicurile următoare adaugă puncte dincolo de acel capăt, cu lungimi și unghiuri scrise ca la orice punct, iar **A** le desenează pe următoarele ca arce tangente la linie (**L** înapoi la linii drepte, **U** retrage ultimul punct). **Enter** le adaugă pe toate deodată, un singur pas de anulare; **Esc** renunță la ele. Elementul își păstrează identitatea: stâlpii unei balustrade se așază pe toată linia, ramificațiile unui traseu rămân unde erau pe el (capătul lui lasă portul pe care era), stațiile unei alei continuă (continuată de la început, începe mai devreme). Pereții, grinzile și celelalte elemente dintr-un singur segment se desenează mai departe de la un capăt cu unealta lor, ca înainte.

![Traseul unui radiator dus pe lângă un obstacol cu Ocolire: iese, merge paralel și revine](shots/mep-detour.webp)


## Noduri

Fiecare nod are un **rol**: centrală, radiator, distribuitor, apometru, lavoar, chiuvetă, WC, duș, cadă, coloană, piesă de curățire, tablou electric, priză, corp de iluminat, întrerupător, ventilator, difuzor, grilă de evacuare, robinet, urcare/coborâre, capac. Rolul îi dă clasa IFC, porturile, dimensiunea și simbolul pe plan. Un robinet, un apometru sau un întrerupător lăsat pe un traseu îl taie în două și stă la mijloc. O **urcare/coborâre** duce un traseu la altă cotă sau la nivelul de deasupra.

![Proprietățile unui radiator: sistemul, rolul și puterea, porturile și legăturile lor](shots/mep-radiator-properties.webp)

În panoul de proprietăți un nod arată sistemul, rolul și porturile lui (libere sau conectate, și câte trasee are un port care primește mai multe); un traseu arată cele două capete, cu portul pe care e fiecare. Amândouă iau valorile implicite ale sistemului dacă nu le dai o valoare proprie: dimensiune, cotă, planul în care merg (pardoseală, tavan, perete), pereche sau simplu, material, pantă.

Un **corp de iluminat** pus de acum luminează vederile 3D Mediu și Realist, 1000 lm la 3500 K de sub el; secțiunea lui **Corp de iluminat** îi stabilește lumenii, temperatura de culoare, felul (punct, spot, panou) și distribuția, inclusiv un fișier IES. Vezi [Lumini și noaptea](views.md#lumini-și-noaptea).

### Noduri ale tale: o piesă cu porturile ei

Un nod nu se oprește la cutiile rolurilor Lapin. Modelează-i corpul în **editorul de piese** (un tablou, o doză de derivație, un distribuitor al producătorului tău), apoi în **Instalații → Tipuri de aparate…**, la **Dintr-o piesă**, alege piesa și **rolul** pe care îl are (tablou, priză, robinet, centrală…: rolul îi dă clasa IFC și ce este în sistem) și **Tip nou de nod**. Tipul ia piesa drept corp, dimensiunea din piesă și porturile rolului mutate pe cutia piesei; **Corp** schimbă mai târziu piesa oricărui tip de aparat.

Porturile se pun **oriunde pe corp**: selectează un nod într-o vedere 3D, **Adaugă port** în proprietățile lui (sau **Instalații → Adaugă port**) și dă clic pe fața lui unde intră tubul sau țeava; portul privește în afara feței, ia serviciul sistemului și ambele sensuri. Pe un nod cu tip merge pe **tip**, pus o dată pentru toate nodurile lui; pe un nod fără tip, doar pe acel nod. În **Tipuri de aparate…** lista **Porturi** le editează pe fiecare (cheie, serviciu, intrare, ieșire sau ambele, locul pe lățime, adâncime și înălțime de la bază, direcția, dimensiunea și **⧉**, mai multe trasee pe el); **Porturi proprii** pornește lista tipului de la a rolului, **Ale rolului** se întoarce la ele. Un port scos eliberează traseele de pe el (capetele lor rămân libere); totul e un singur pas de anulare. Un nod cu dimensiuni proprii (**Lățime**, **Adâncime**, **Înălțime**) își ia porturile cu corpul: un port de pe o față rămâne pe fața aceea, proporțional (un tablou făcut mai înalt își păstrează portul de sus pe partea de sus), unul din afara corpului își păstrează distanța față de el, iar traseele de pe ele le urmează.

Tipurile tale de noduri sunt **biblioteca** ta: **Gestionare → Setările proiectului… → Pachete de tipuri…** exportă tipurile alese într-un fișier `.lapintypes`, cu piesele și porturile lor, și le aduce în orice alt proiect.

### Datele tale pe un nod

Un nod poartă date ale tale pentru sarcini, antemăsurători sau calculul unui plugin: în panoul lui de proprietăți, **Parametri** → adaugă un parametru (un nume, felul: număr, lungime, text, da/nu, alegere) și scrie **setul de proprietăți** în care intră, de exemplu `Acme_Electrical` cu *Rated current* și *Circuits*. Un set al tău nu începe niciodată cu `Pset_` (IFC păstrează prefixul pentru seturile lui standard); fără set, merge în `Lapin_Parameters`. Pe un **tip de aparat** (selectează un aparat, apoi parametrii tipului) un parametru e al tipului pentru toate aparatele lui sau, cu **Implicită pentru instanțe** bifat, ce primește fiecare aparat pus cu tipul și apoi păstrează ca al lui (sarcina unei prize, schimbată pe o singură priză). O formulă îl calculează din celelalte valori ale nodului.

Exportul IFC scrie fiecare set cu numele lui pe element (pe al tipului, pe IfcOutletType…), iar rețeaua pe care o citesc scripturile, clienții MCP și pluginurile (`mep.network`) dă fiecărui nod `properties` pe seturi și `typeId`, așa că un plugin adună sarcinile unui circuit sau numără articolele fără să deschidă fișierul.

### Clasa IFC și seturile de proprietăți

Fiecare nod, doză, tablou, traseu, jgheab de cabluri și piesă folosită ca nod se scrie în IFC cu clasa rolului lui (o doză ca IfcJunctionBox, un traseu de cablu ca IfcCableSegment). Ca să-l scrii altfel, selectează-l și deschide fila **IFC**: **Clasă IFC** oferă elementele de distribuție din IFC4 potrivite pentru el (pentru un nod: IfcOutlet, IfcSwitchingDevice, IfcElectricDistributionBoard, IfcProtectiveDevice, IfcLightFixture, IfcSensor, fitingurile…; pentru un traseu sau un jgheab: IfcCableSegment, IfcCableCarrierSegment, IfcPipeSegment, IfcDuctSegment), **Tip predefinit** pe cele ale clasei (POWEROUTLET, CONDUITSEGMENT…), iar *USERDEFINED* cere **Tipul de obiect** care îl numește. Elementul rămâne ce e în Lapin: rolul, porturile, sistemul, corpul și GlobalId-ul nu se schimbă, doar fișierul spune clasa aleasă; **Înapoi la clasa proprie** o anulează. Un aparat cu tip ia clasa tipului: schimb-o în parametrii tipului (sau pe tipul selectat în browserul proiectului) și toate aparatele tipului urmează; tipul predefinit poate fi totuși al lui. **Parametri** oferă apoi proprietățile standard ale clasei alese (*Adaugă o proprietate standard…*: NumberOfSockets din Pset_OutletTypeCommon, NumberOfGangs din Pset_SwitchingDeviceTypeCommon…), doar cu numele pe care le dă IFC; o valoare standard pe care noua clasă nu o are se șterge când se schimbă clasa (Anulează o aduce înapoi). Creionul de lângă un parametru îl redenumește, cel de lângă un set redenumește setul sau îi mută parametrii în altul (într-un set standard doar când fiecare e una dintre proprietățile lui), iar câmpul **Set** al unui parametru nou face un set al tău. Exportul IFC scrie clasa, tipul predefinit, tipul de obiect și seturile pe element și pe tipul lui (un IfcOutletType pentru tipul unei prize), iar un fișier citit înapoi în Lapin le păstrează. Fiecare valoare standard se scrie cu tipul de date pe care IFC4 îl dă proprietății ei: numărul de prize ca număr întreg, o putere în wați, un da sau nu ca boolean, iar **Status** sau un tip de montaj ca una dintre valorile listate de IFC (*NEW*, *EXISTING*…; un cuvânt al tău pe care IFC nu-l are se scrie *OTHER*, cu cuvântul tău alături). Clasa aleasă e și cea folosită de exporturile 3D (glTF, GLB, OBJ, COLLADA, USD, Fragments, BOS) și de **Layere după clasa IFC**, și clasa pe care o citește o hartă de layere DXF.

![Grupul IFC din fila IFC a tipului unei doze: scris ca IfcOutlet, POWEROUTLET](shots/mep-ifc-class.webp)

![Parametrii tipului: Pset_OutletTypeCommon, un set standard al clasei alese, cu o valoare](shots/mep-ifc-params.webp)

## Corpuri de iluminat, întrerupătoare și prize

Un corp de iluminat, un întrerupător, o priză, o gură de refulare, un sprinkler sau un detector pot sta **pe o gazdă**: fața unui perete, un tavan sau o placă. **Instalații → Aparate → Aparat** (DV) așază unul dintr-un clic: în bara lui alegi ce așază, **Gazda** (Auto pune un corp de iluminat, un terminal sau un detector sub tavanul de deasupra clicului, iar orice alt aparat pe fața de perete cea mai apropiată de clic, până la 0,6 m), **Înălțimea** și **Doză îngropată** pentru o doză tăiată în peretele din spate. Fără gazdă acolo, stă liber.

![Un întrerupător lângă ușă și prize pe fețele pereților, două corpuri de iluminat sub tavanul livingului, circuitul de comandă al întrerupătorului desenat până la ele](shots/mep-devices-plan.webp)

Un aparat pe perete își ține spatele pe față și fața spre cameră, la **înălțimea de montaj**: până la centrul lui, peste pardoseala finită a camerei în care se află (prizele la 0,30 m, întrerupătoarele la 1,10 m implicit; **Înălțime de la** o poate măsura de la cota nivelului, **Înălțime până la** până la baza lui). Sub un tavan stă lipit de fața lui de jos, sau atârnă cât spune înălțimea de montaj (o pendulă). Își urmează gazda: muți sau rotești peretele și merge cu el, îngroși peretele și rămâne pe față, împarți peretele și rămâne pe partea lui, scurtezi peretele și rămâne unde e. Muți aparatul însuși și alunecă de-a lungul peretelui; îl urci sau cobori și i se schimbă înălțimea de montaj. Ștergi gazda și aparatul rămâne unde era, fără gazdă.

Pe plan, simbolul unui aparat de perete atinge fața și se deschide spre cameră, de aceeași mărime pe hârtie la orice scară. Un plan de tavan reflectat arată corpurile de iluminat și terminalele de sub tavan și întrerupătoarele care le comandă, nu și prizele.

**Guri și grile pe perete.** O gură de refulare sau o grilă de evacuare e **montată pe** tavan (fața în jos, racordul deasupra), pe **perete** (fața verticală spre cameră, racordul în spate) sau pe **pardoseală** (fața în sus, racordul dedesubt). O așezi cu unealta Aparat și **Gazda: Perete** (sau cu un clic pe fața unui perete în 3D), ori schimbi **Montat pe** în Proprietăți: trece pe fața de perete cea mai apropiată, cu partea de sus la 150 mm sub tavan dacă nu-i dai o înălțime, și își urmează peretele ca o priză. Pe perete **Lățimea** e de-a lungul feței, **Înălțimea** pe verticală, iar **Adâncimea** spre perete (o gură de 600 × 150 de pe tavan, mutată pe perete, rămâne 600 × 150). Planul o desenează lipită de față, cu o săgeată în sensul aerului (din gura de refulare spre cameră, spre grila de evacuare dinspre cameră); un set de simboluri MEP al tău le poate da simboluri proprii (**Gură de refulare pe perete (introducere)**, **Grilă pe perete (evacuare)**). În IFC o gură de introducere pe perete e un IfcAirTerminal REGISTER, o grilă de evacuare GRILLE, o gură de pe tavan DIFFUSER.

**Comandă corpuri de iluminat** (SWL) desenează un **circuit de comandă**: dai clic pe un întrerupător, apoi pe corpurile de iluminat pe care le comandă (Esc încheie). Planul desenează un arc punctat de la întrerupător la cel mai apropiat corp, apoi de la corp la corp, cu litera circuitului lângă fiecare (2,5 mm pe hârtie, la 2 mm sus și la dreapta; selectează întrerupătorul și setează **Mărimea literei** și **Decalajul literei** în Proprietăți: un câmp gol înseamnă valoarea implicită, arătată în gri, iar săgeata de lângă ele aduce litera la loc); muți un corp și arcul lui îl urmează. În Proprietăți un aparat arată pe ce e **montat** (Schimbă partea, Desprinde de gazdă, sau Alege gazda când n-are) iar un întrerupător circuitul lui (Scoate din comandă). Mutat de-a lungul peretelui, un aparat ia locurile snap-ului **Gazdă** (mijlocul peretelui, mijlocul și capetele deschiderii libere, spații egale între vecini), iar **Centrează pe gazdă** și modurile de gazdă din Aliniază și distribuie aliniază mai multe pe pereții lor (vezi [De-a lungul peretelui](doors-windows.md#de-a-lungul-peretelui-snap-uri-de-gazda-eq-centreaza-pe-gazda)); peretele șters îl lasă pe loc, cu *Fără gazdă: era pe …* pe rândul De ce.

**Tipuri de aparate.** Ce așază unealta Aparat e un tip: priza, priza dublă, întrerupătorul simplu și dublu, comutatorul cap-scară și cel cruce, butonul, variatorul, spotul încastrat, spotul LED, pendulul, corpul liniar, corpul pe șină, panoul LED de tavan, aplica, corpul de iluminat de siguranță și proiectorul exterior lui Lapin (orientative), sau unul al proiectului. **Tipuri de aparate…** dă tipurile proiectului: unul nou dintr-un fel, un duplicat, și pentru fiecare montajul (perete, tavan, placă), mărimea, înălțimea de montaj și de unde se măsoară, doza îngropată, clapele, puterea și un **simbol** al tău (îl desenezi, **Salvează ca simbol**, îl alegi aici) care desenează tipul pe planuri în locul simbolurilor MEP. Valoarea proprie a aparatului are întâietate față de a tipului; schimbi tipul și toate aparatele lui se mută. Un aparat așezat poate primi alt tip cu același rol: selectează-l și alege-l la **Tip** în Proprietăți (sau cu **Schimbă tipul**); preia corpul, porturile și simbolul tipului, într-un singur pas de anulare. Fiecare fel are corpul lui în 3D (o ramă cu prizele sau clapele ei, rama unui spot, cablul și abajurul unui pendul) și simbolul lui pe planuri. **Șterge** scoate un tip făcut din greșeală (Anularea îl aduce înapoi); unul încă folosit cere un alt tip cu același rol care să-i preia aparatele (**Înlocuiește și șterge**): ele își păstrează id-urile și iau corpul, porturile și simbolul acelui tip, într-un singur pas de anulare.

![Dialogul Tipuri de aparate: montajul, mărimea, înălțimea, doza îngropată și clapele unei prize duble](shots/mep-device-types.webp)

**Aparat pe o față** așază prin clic pe fața unui perete, pe un tavan sau pe o placă în vederea 3D: aparatul merge pe ce ai ales, la înălțimea unde ai dat clic (la 5 mm). În 3D un aparat selectat are un **mâner de înălțime**: îl tragi în sus sau în jos și i se schimbă înălțimea de montaj. **Etichetează aparatele** pune pe plan eticheta cu înălțimea fiecărui aparat, în afară de cele lipite de tavan sau de placă („h=1.10 FFL”, tipul de etichetă *Înălțime aparat MEP*, al tău de schimbat; `{mepMountLevel}` o scrie față de ±0.00). **Comutator cap-scară**: alegi un întrerupător, apoi al doilea; amândouă comandă corpurile circuitului și un arc le unește.

**Dispunere** are **Aparate de-a lungul unui perete** (alegi peretele pe partea unde merg: un număr distribuit egal, sau @ și o distanță), **Corpuri de iluminat într-o cameră** (clic în cameră: rânduri × coloane sub tavanul ei) și **Aparate deasupra tăieturii** (la fiecare clic: desenate întregi, punctate sau ascunse pe acest plan). Vizibilitate / Grafică are subcategoriile MEP **Iluminat**, **Prize**, **Comutație** și **Circuite de comandă**, așa că un plan de prize poate ascunde corpurile de iluminat, iar unul de iluminat prizele.

**Extrase → Corpuri de iluminat, întrerupătoare și prize** dă fiecare aparat cu camera lui, pe ce e montat, înălțimea („1.10 FFL”) și circuitul de comandă. În IFC un aparat își păstrează clasa (IfcOutlet, IfcSwitchingDevice, IfcLightFixture…), spune pe ce e montat printr-un IfcRelConnectsElements numit „Mounted on”, iar fiecare circuit de comandă e un IfcDistributionCircuit de tip LIGHTING care grupează întrerupătorul și corpurile lui; un fișier Lapin citit înapoi își are aparatele din nou pe gazde.

### Întâi dozele, apoi aparatajul

Planul electricianului pentru constructor arată ce intră în pereți: **dozele** (doze îngropate, doze aparente, rame de montaj) și tuburile dintre ele. Ce se montează în fiecare doză e un al doilea desen sau o listă. Lapin lucrează la fel:

1. Așază dozele cu **Aparate → Doză de aparataj** (MB): pornește **Aparat** setat pe o doză (tipul de doză al proiectului, dacă are unul, altfel doza îngropată cu 3 module a Lapin), pe care o schimbi în bara lui. Și **Aparat** (DV) așază una, alegând **Doză de aparataj** sau una din dozele îngropate ale Lapin (rotundă, cu 3, 4 sau 7 module; orientative). Pe un perete doza intră în el, cu fața în planul feței peretelui și cu o nișă cât adâncimea ei.
2. Leagă dozele cu tuburi: **Traseu** cu **Port la port** dă un tub orizontal între două doze, la înălțimea lor. Porturile **sus** și **jos** ale unei doze iau oricâte tuburi fiecare.
3. Selectează o doză: Proprietăți arată **Module** (folosite / disponibile) și **Aparataj**. **Adaugă aparat…** pune în ea o priză, un întrerupător, un variator sau un corp de iluminat (un tip al proiectului, unul din Lapin sau unul simplu). Fiecare aparat își ia locul de-a lungul dozei, se rotește și se mută cu ea și dispare când doza e ștearsă; **Scoate din doză** (crucea) îl lasă din nou de sine stătător. O doză cu mai multe module folosite decât are arată **depășit**.
![O doză selectată: modulele folosite, priza și întrerupătorul montate în ea](shots/mep-frame-properties.webp)

4. **Dispunere → Plan de aparataj** face un plan al etajului care desenează aparatele fiecărei doze pe un rând în fața ei; planurile pe care le aveai arată în continuare doar dozele și tuburile. **Doze sau aparataj** comută planul din față între cele două. **Extrase → Doze și aparatajul lor** listează fiecare doză cu camera, înălțimea și modulele ei și aparatele din ea.

![Un plan de aparataj: dozele de pe peretele din față cu tubul dintre ele, priza și întrerupătorul desenate în fața primei doze](shots/mep-equipment-plan.webp)

Așezarea unui aparat de sine stătător merge ca înainte; un astfel de aparat apare pe toate planurile și poate fi montat mai târziu într-o doză (`mep.fitDevice` cu id-ul lui îi mută traseele pe doză). În IFC doza e un IfcJunctionBox (POWER), iar aparatele sunt părțile ei (IfcRelAggregates).

### Calculul electric: sarcini, curenți și cădere de tensiune

Lapin calculează fiecare circuit electric din model, de fiecare dată când te uiți, fără să-l păstreze: schimbi un traseu, o sarcină sau o valoare și cifrele urmează.

- Un **tablou** e un tablou de apartament (sau un nod al tău cu acest rol). Fiecare traseu care pleacă din el începe un **circuit**: tot ce se atinge din acel traseu prin trasee, ramificații, doze și întrerupătoare, până la alt tablou (un tablou secundar contează ca o sarcină, cererea lui).
- **Sarcina** unui aparat e Puterea lui, altfel puterea tipului, altfel a rolului; a unei doze e a aparatelor din ea.
- Selectează primul traseu al circuitului ca să vezi circuitul în Proprietăți: puterea instalată, cea cerută (× **coeficientul de cerere**), curentul, **căderea de tensiune** la cea mai depărtată sarcină și verificarea față de **limită** (cu roșu când e depășită). Tot acolo îi dai **numele**, **utilizarea** (iluminat, prize/forță, altele; Auto: iluminat când toate sarcinile sunt corpuri de iluminat), monofazat sau trifazat, **cos φ**, coeficientul de cerere, **secțiunea** și conductorul (cupru, aluminiu) și limita proprie. Orice alt traseu arată curentul, lungimea și căderea pe el și poate avea secțiunea lui. Un tablou arată circuitele și puterea cerută cu **simultaneitatea** (a lui, altfel după numărul de circuite). O doză sau un aparat arată sarcina, circuitul și căderea în punctul lui. Când îi dai datele pe primul traseu, circuitul devine un circuit propriu (mai jos), cu aceleași cifre.
- **Cabluri**: fiecare circuit și fiecare traseu își verifică curentul față de cât suportă secțiunea lui (tabelul de cabluri al sistemului, cupru sau aluminiu; o secțiune între două rânduri ia rândul de sub ea) și spune cea mai mică secțiune care îl suportă: *10 A ≤ 20 A · 1.5 mm² would do* (ajunge), sau cu roșu *30.4 A > 20 A · 6 mm² needed* (necesară). Un tablou primește un **Curent nominal** (întrerupătorul general sau aparatul de intrare): curentul cerut peste el apare **supraîncărcat**. Propunerea ține seama doar de curent; căderea de tensiune se verifică separat.
- **Pozare și protecție**: ce suportă un cablu așa cum e pozat, **Iz**, e curentul din tabel × factorul **modului de pozare** × factorul de **grupare** (circuitele pozate împreună cu el) × factorul de temperatură √((θmax − θa) / (θmax − θref)). Le dai pe primul traseu al circuitului (**Mod de pozare**: modul, circuitele grupate, temperatura mediului) sau pe orice traseu pozat altfel; lăsate goale, primul mod al sistemului, un singur circuit și temperatura sistemului păstrează curentul din tabel neschimbat. La **Aparat** dai aparatul de protecție al circuitului: **întrerupător automat (MCB)**, **RCBO** sau **siguranță fuzibilă**, curentul nominal **In** (sugestia e cel mai mic din valorile sistemului care duce curentul), curba sau clasa (B, C, D, K, Z, gG, aM), capacitatea de rupere (kA) și curentul diferențial (mA). **Protecție** verifică apoi *Ib ≤ In ≤ Iz* față de cel mai slab cablu al circuitului și *I2 ≤ 1,45 Iz* (I2 = 1,45 In la un întrerupător, 1,6 In la o siguranță), iar capacitatea de rupere față de **Curentul de defect** al tabloului (kA, curentul de scurtcircuit prezumat pe care i-l dai tabloului); cu un aparat, secțiunea propusă duce și In. În IFC aparatul e un IfcProtectiveDevice în tabloul lui (`Lapin_ProtectiveDevice`).
- Formulele: I = P / (U₀ cos φ), trifazat P / (√3 U cos φ); ΔU = b (ρ₁ L / S cos φ + λ L sin φ) I cu b = 2 la monofazat și 1 la trifazat (IEC 60364-5-52, anexa G), L lungimea fiecărui traseu așa cum e construit. Fiecare bucată de traseu duce curentul a ceea ce e după ea.
- **Instalații → Calcul electric…** ține valorile sistemului: U₀ 230 V, U 400 V, cos φ 0,9, ρ₁ 0,0225 (cupru) și 0,036 (aluminiu) Ω mm²/m, λ 0,08 mΩ/m, limite de 3 % la iluminat și 5 % la celelalte, coeficienții de cerere (iluminat 1, prize 0,5, altele 1), secțiuni implicite, tabelul de simultaneitate al tablourilor (1:1, 2:0,9, 4:0,8, 6:0,7, 10:0,6) și curenții admisibili ai cablurilor (scriși secțiune:curent; cei ai Lapin sunt o scară prudentă proprie, cupru 1.5:16, 2.5:20, 4:25, 6:32, 10:50…, nu tabelul normei: introdu-i pe cei ai instalației tale din normativ, după modul de pozare, gruparea și temperatură); **modurile de pozare** (nume:factor, primul e cel implicit: aplicat direct 1, în tub 0,85, perete izolat termic 0,7, pe jgheab sau în aer liber 1, îngropat în tub 0,85), **factorii de grupare** (1:1, 2:0,75, 3:0,65, 4:0,6, 6:0,5, 9:0,45, 12:0,4), temperatura mediului 30 °C față de 30 °C ale tabelelor și 70 °C ale conductorului, curenții nominali ai aparatelor (6, 10, 13, 16, 20, 25, 32, 40, 50, 63, 80, 100, 125 A) și I2 / In (1,45 la întrerupătoare, 1,6 la siguranțe, cel mult 1,45 Iz). Modurile de pozare și factorii de grupare ai Lapin sunt valori rotunde prudente proprii, nu tabelele normei. Valorile Lapin sunt marcate **orientativ**: normele și coeficienții sunt ale tale, de verificat și schimbat pentru proiect.
- **Extrase → Circuite electrice** listează fiecare circuit sub tabloul lui, cu sarcinile, puterea cerută, curentul, secțiunea, curentul admisibil, secțiunea propusă, lungimea, ΔU și verificarea (ΔU, cablu sau amândouă depășite), plus totalurile fiecărui tablou cu curentul lui nominal; apoi modul de pozare, factorul de corecție, Iz, aparatul, In propus și verificarea *Ib ≤ In ≤ Iz*. În IFC fiecare circuit e un IfcDistributionCircuit, iar rezultatele pleacă în seturi de proprietăți ale Lapin (`Lapin_ElectricalCircuit`, `Lapin_ElectricalRun`, `Lapin_ElectricalBoard`, `Lapin_ElectricalFrame`).

![Un traseu selectat: cele două circuite pe care le poartă, fiecare cu curentul lui acolo și căderea de tensiune, și pozarea traseului](shots/mep-circuit-properties.webp)

#### Circuite proprii: mai multe pe un traseu

Un **circuit** poate fi o înregistrare de sine stătătoare, separată de trasee: un IfcDistributionCircuit cu numele lui, **sistemul electric** din care face parte (un sistem ca *Bucătărie* are mai multe circuite: iluminatul bucătăriei, linia cuptorului), **tabloul** din care pleacă și datele lui (utilizare, faze, **tensiune nominală**, cos φ, coeficient de cerere, cablu, limita căderii, pozare, aparat de protecție). Un **traseu poartă mai multe circuite**, oriunde, nu doar unde pleacă dintr-un tablou; un **aparat** (sau o doză, ale cărei aparate îl iau atunci) e atribuit unui circuit.

- **Instalații → Circuite…** listează circuitele pe sisteme: **Circuit nou** (C1, C2… sau un nume pe care îl scrii, în sistemul electric curent), redenumire pe loc, mutare în alt sistem electric, **Selectează**, sau ștergere (traseele și aparatele lui îl lasă).
- Selectezi un traseu: **Circuite** listează fiecare circuit pe care îl poartă, cu curentul pe care îl duce acolo și ΔU; **Adaugă un circuit…** mai pune unul pe traseu (sau **Circuit nou**), crucea scoate unul. Un traseu care pleacă dintr-un tablou și nu poartă niciun circuit al tău începe în continuare un circuit dedus din el, ca înainte; **Fă-l circuit** îl transformă în înregistrare, cu datele și GlobalId-ul păstrate.
- Selectezi un aparat sau o doză: **Circuit atribuit** îi alege circuitul. Un aparat neatribuit intră în circuitul ale cărui trasee singure ajung la el.
- Selectezi un circuit (după numele lui din lista unui traseu, sau **Selectează** în Circuite…): **sarcina** lui e suma aparatelor lui, **lungimea** suma lungimilor traseelor care îl poartă, curentul și căderea de tensiune de-a lungul **traseelor lui** de la tablou; un aparat atribuit la care traseele lui nu ajung intră în sarcină și e semnalat (*nu sunt pe traseele lui*). Datele se dau acolo, fiecare peste valorile sistemului; tensiunea nominală lăsată goală e a sistemului (U₀, sau U la trifazat).
- Un traseu cu mai multe circuite le grupează: factorul de grupare al cablului lui e cel puțin numărul circuitelor de pe el. Secțiunea lui proprie contează doar cât poartă un singur circuit.
- **Extrase → Circuite electrice** dă și sistemul fiecărui circuit, numărul traseelor și tensiunea. În IFC fiecare circuit e un IfcDistributionCircuit cu propriul GlobalId, cu traseele, aparatele și aparatul de protecție ca membri, **agregat de sistemul lui**, cu `Lapin_ElectricalCircuit` pe el; un traseu cu mai multe circuite scrie un singur `Lapin_ElectricalRun` care le numește. Cablurile convertite dintr-un fișier IFC (**Convertește în trasee MEP**) aduc circuitele cărora fișierul le atribuie, cu GlobalId-urile lor.
- Un proiect salvat de o versiune mai veche se deschide cu fiecare circuit ale cărui date erau date pe primul traseu făcut circuit propriu, cu aceleași cifre și aceleași GlobalId-uri.

![Un circuit selectat: sarcina, lungimea, curentul și căderea de tensiune de-a lungul traseelor lui, sistemul, tabloul și datele lui](shots/mep-circuit-record.webp)

### Alimentare cu apă și canalizare: debite, dimensiuni, presiune și pante

Lapin calculează fiecare sistem de apă rece, apă caldă și canalizare din model, de fiecare dată când te uiți, fără să păstreze rezultatul. **Instalații → Calcul instalații sanitare…** ține valorile sistemului; ale Lapin sunt proprii, marcate **orientativ**: normele și coeficienții sunt ale tale.

- **Apă**: alimentarea e sursa sistemului, altfel un nod care dă apa în afară (un boiler în apa caldă), altfel un apometru cu intrarea liberă, altfel un traseu care nu pornește din nimic. **Unitățile de încărcare** (LU) ale unui obiect sanitar sunt ale lui, altfel debitul lui împărțit la 0,1 L/s al unei unități (lavoar 1, spălător sau duș 2, cadă 3, WC 1). Fiecare bucată de traseu duce **debitul de calcul** al obiectelor de după ea, citit din curba ΣLU a sistemului (a Lapin: suma debitelor până la 4 unități, apoi 0,2 √ΣLU: 1:0,1, 4:0,4, 10:0,63, 100:2 L/s…), niciodată peste suma debitelor și nici sub cel mai mare. Un boiler ia din apa rece cât iau obiectele lui de apă caldă.
- Selectează un traseu de apă: LU, debitul, dimensiunea, **viteza** față de limită (2 m/s rece, 1,5 m/s caldă), gradientul de frecare R (Darcy–Weisbach, Colebrook–White, țeavă de plastic 0,007 mm) și pierderile (frecare plus rezistențe locale: ζ 0,5 la fiecare colț, 1,5 la fiecare ramificație) și cea mai mică dimensiune din lista sistemului care se încadrează în viteză. Un obiect sanitar arată presiunea de care are nevoie la alimentare: pierderile pe drum + ρ g Δz + presiunea lui minimă (100 kPa); cel care cere cel mai mult e obiectul critic (★). Dă sistemului **presiunea disponibilă la alimentare** și se verifică.
- **Canalizare**: **unitățile de descărcare** (DU, L/s) ale unui obiect sunt ale lui, altfel după dimensiunea scurgerii (40 mm 0,5, 50 mm 0,8, 75 mm 1,5, 110 mm 2,5). O conductă duce Q = K √ΣDU din ce se scurge prin ea (K 0,5), niciodată sub al celui mai mare obiect. **Capacitatea** ei la panta ei, pe jumătate plină, e după Manning (n 0,010); panta se verifică față de minima pentru dimensiunea ei (75 mm 2 %, 110 mm 1 %, mai mari 0,5 %), o conductă mai mică decât o scurgere pe care o preia e semnalată și se propune cea mai mică dimensiune care duce debitul. O **coloană** își arată debitul față de capacitate (tabelul Lapin: 75 mm 1,2, 110 mm 3, 125 mm 4,5, 160 mm 7,5, 200 mm 12 L/s) și dimensiunea aerisirii (cea a coloanei).
- LU, DU și presiunea minimă proprii ale unui obiect se dau în Proprietățile lui (**Unități ale obiectelor sanitare**).
- **Extrase → Alimentare cu apă** și **Extrase → Conducte și coloane de canalizare** listează fiecare traseu cu unitățile, debitul, dimensiunea și verificarea; IFC poartă seturi proprii ale Lapin (`Lapin_WaterRun`, `Lapin_WaterFixture`, `Lapin_DrainageRun`, `Lapin_DrainageStack`).

![Un traseu de apă selectat: unitățile de încărcare, debitul, viteza, frecarea și dimensiunea care ar ajunge](shots/mep-plumbing-properties.webp)

![Calcul instalații sanitare…: valorile sistemului de apă, cele ale Lapin marcate orientativ](shots/mep-plumbing-settings.webp)

### Ventilație: aerul camerelor, tubulaturile și ventilatorul

Lapin calculează aerul camerelor și fiecare sistem de refulare și de aspirație din model, de fiecare dată când te uiți, fără să păstreze rezultatul. **Instalații → Calcul ventilație…** ține valorile tubulaturilor sistemului de aer curent și tabelul proiectului cu ce cere fiecare destinație de cameră; valorile Lapin sunt proprii, prudente, marcate **orientativ**: normele sunt ale tale.

- **Camere**: o cameră preia rândul din tabel al funcției ei, altfel al numelui ei, altfel *Orice altă destinație*. Are nevoie la refulare de cea mai mare dintre persoanele ei × refularea pe persoană, suprafața ei × refularea pe m² și volumul ei × schimburile de aer, iar la aspirație de cea mai mare dintre aspirația destinației ei și volumul ei × schimburile de aer la aspirație (ale Lapin: camera de zi și sufrageria 7 L/s pe persoană la câte 10 m², dormitoarele 7 L/s pe persoană la câte 6 m², birourile 10 L/s pe persoană la câte 10 m², cel puțin 0,5 schimburi de aer; aspirația unei bucătării 30 L/s sau 6 schimburi, a unei băi 15 L/s sau 8, a unui WC 7 L/s sau 6). Adaugă o destinație proprie (o sală de clasă) și dă oricărui rând valorile tale. Ce dau gurile de refulare, grilele și ventilatoarele de evacuare din ea se compară cu ce cere; camerele unui **departament** (un apartament) se verifică pentru echilibrul dintre refulare și aspirație (în 10 %).
- Selectează o cameră: destinația, persoanele și volumul, refularea și aspirația de care are nevoie și cele pe care le primește, echilibrul departamentului ei. Persoanele, refularea și aspirația ei proprii se dau acolo (**Valori proprii ale camerei**).
- **Tubulaturi**: debitele gurilor se adună de-a lungul tubulaturilor de la ventilator (altfel de la capătul liber de tubulatură din care se ajunge la cele mai multe guri). Selectează o tubulatură: debitul, dimensiunea, **viteza** față de limită (3 m/s o ramificație, 5 m/s o magistrală care alimentează mai multe guri), gradientul de frecare R (Darcy–Weisbach, Colebrook–White pe diametrul hidraulic, tablă zincată 0,15 mm) față de **rata de frecare** (1 Pa/m; cu 0 se dimensionează doar după viteză), pierderile (frecare plus rezistențe locale: ζ 0,3 la fiecare colț, 0,7 la fiecare ramificație) și cea mai mică dimensiune din listă care le respectă pe amândouă (o tubulatură dreptunghiulară își păstrează înălțimea, i se alege lățimea). O gură arată presiunea de care are nevoie la ventilator (pierderile până la ea plus cei 30 Pa ai ei); cea care cere cel mai mult e gura critică (★).
- **Ventilatorul** își arată regimul: debitul sistemului față de al lui, presiunea gurii critice cu o rezervă de 10 % și puterea pe care o consumă (Q Δp / η, η 0,5). Un ventilator pus într-un sistem de aspirație trage aerul aspirat.
- **Extrase → Tubulaturi** și **Extrase → Debitele de aer ale camerelor** listează fiecare tubulatură și cameră cu verificările lor și echilibrul fiecărui departament; IFC poartă seturi proprii ale Lapin (`Lapin_DuctRun`, `Lapin_AirTerminal`, `Lapin_Fan`, `Lapin_SpaceVentilation`).

![O tubulatură de refulare selectată: debitul, dimensiunea, viteza, frecarea și dimensiunea care ar ajunge](shots/mep-ventilation-properties.webp)

![O cameră selectată: destinația și persoanele, refularea și aspirația de care are nevoie și pe care le primește, echilibrul apartamentului ei](shots/mep-ventilation-room.webp)

![Calcul ventilație…: valorile tubulaturilor și tabelul camerelor, cele ale Lapin marcate orientativ](shots/mep-ventilation-settings.webp)

### Încălzire: pierderile de căldură ale camerelor, corpurile de încălzire, conductele și pompa

Lapin calculează pierderile de căldură ale fiecărei camere și fiecare sistem de încălzire din model, de fiecare dată când te uiți, fără să păstreze rezultatul. **Instalații → Calcul încălzire…** ține valorile sistemului de încălzire curent, valorile de căldură ale proiectului și temperatura de calcul a fiecărei destinații de cameră; ale Lapin sunt proprii, prudente, marcate **orientativ**: normele sunt ale tale.

- **Pierderile unei camere** (în spiritul SR EN 12831): prin fiecare parte a anvelopei ei, U × A × (θi − temperatura de dincolo), părțile fiind cele ale modelului energetic (aceleași ca la **Fișier → Exportă → Model energetic…**: pereții după ce e dincolo de ei, pardoselile, acoperișurile, ferestrele și ușile, U din straturi sau al ferestrei); un acoperiș în pante cu aria lui înclinată (panta învelitorii deasupra camerei, nu planul camerei), spre sol cu **factorul solului** (0,5), ce dă spre exterior sau spre sol cu 0,1 W/m²K în plus pentru punțile termice, nimic spre o cameră mai caldă. Aerul ei: 0,34 × (n × V + debitul gurilor de refulare din ea, mai puțin ce dă înapoi **recuperarea de căldură**) × (θi − θe), n 0,5 schimburi de aer. Camerele sunt la 20 °C (baia 24, circulațiile 18, depozitarea 15, garajul 5; balconul nu e încălzit), exteriorul −15 °C. O parte ale cărei straturi nu au λ e numită și nu se socotește (**U lipsă**).
- Selectează o cameră: temperatura, pierderile prin transmisie și prin aer și puterea caloriferelor din ea. Temperatura și schimburile de aer proprii se dau acolo (**Valori proprii de încălzire**).
- **Un corp de încălzire** dă puterea lui nominală (debitul lui, altfel cei 1200 W ai radiatorului, la 75/65/20 °C) înmulțită cu (ΔTlm / ΔTlm,nominal)^1,3 la cei 70/55 °C ai sistemului, în camera lui. Debitul lui duce partea lui din sarcina camerei (altfel puterea lui) la ΔT 15 K.
- **Conducte**: debitele se adună de la cazan; selectează o conductă: căldura, debitul, dimensiunea, viteza față de 0,7 m/s, R față de 200 Pa/m (Colebrook–White, tur și retur), pierderile și cea mai mică dimensiune care le respectă pe amândouă. Un corp are nevoie de pierderile circuitului lui plus 10 kPa pentru el și robinetul lui; cel care cere cel mai mult e corpul critic (★), iar **pompa** preia circuitul lui cu o rezervă de 10 %. Robinetul fiecărui alt corp preia ce rămâne: căderea lui de presiune și **Kv**-ul la care se prereglează.
- Cazanul își arată căldura dată față de puterea lui, debitul și înălțimea de pompare.
- **Extrase → Pierderi de căldură ale camerelor**, **Conducte de încălzire** și **Corpuri de încălzire și robinete** listează camerele, conductele și corpurile cu verificările lor; IFC poartă seturi proprii ale Lapin (`Lapin_SpaceHeatLoss`, `Lapin_HeatingRun`, `Lapin_SpaceHeater`, `Lapin_HeatSource`).

![O conductă de încălzire selectată: căldura, debitul, viteza, frecarea și dimensiunea care ar ajunge](shots/mep-heating-properties.webp)

![O cameră selectată: temperatura, pierderile prin transmisie și prin aer față de calorifer](shots/mep-heating-room.webp)

![Calcul încălzire…: valorile sistemului, ale proiectului și temperaturile camerelor, cele ale Lapin marcate orientativ](shots/mep-heating-settings.webp)

## Sisteme

**Sisteme…** arată sistemele proiectului și valorile implicite ale celui curent: dimensiunea, planul și cota fiecărui plan, panta (canalizare), dacă traseele se desenează în pereche (încălzire: tur și retur) și la ce distanță, materialul și izolația. Schimbă o valoare implicită și fiecare nod și traseu fără o valoare proprie urmează.

**Izolația.** Un traseu e îmbrăcat în izolația sistemului său sau în a lui: **Izolație** în panoul de proprietăți al unui traseu selectat dă grosimea din jurul fiecărei țevi sau tubulaturi (0: fără; golit din nou: a sistemului). Izolația e un corp separat în jurul țevii, gol pe interior, care îi urmează curbele, iar în jurul unei tubulaturi dreptunghiulare o cutie crescută pe toate laturile: vederea 3D, secțiunile și verificarea coliziunilor văd exteriorul real al traseului, ordinea de tăiere taie golul în jurul ei, iar exportul IFC o scrie ca **IfcCovering** (WRAPPING). Cantitățile traseului dau **InsulationThickness** și **InsulationLength**. O țeavă de combustibil nu ia izolație (trece prin tuburi de protecție), iar un traseu fără sistem nici el.

Fiecare sistem are și **grafica de plan**: culoarea și tipul de linie al liniei lui (**Linia de tur** și **Linia de retur** la un sistem în pereche) și tipul de linie pe care traseele îl iau **peste planul de secționare**, pe tavan. Fiecare instalație pornește cu cele obișnuite, alese așa încât planul să se citească și tipărit alb-negru:

| Instalație | Culoare | Linie | Peste planul de secționare |
|---|---|---|---|
| Încălzire tur / retur | roșu / albastru | continuă / întreruptă | liniuțe de deasupra / linie-două puncte |
| Apă rece | verde | linie de ax | punctată |
| Apă caldă | magenta | linie-punct | punctată |
| Canalizare | maro, mai groasă | continuă | liniuțe de deasupra |
| Gaze | galben | linie-două puncte | punctată |
| Motorină | maro | linie-două puncte | punctată |
| Electrice | portocaliu | liniuțe scurte | punctată |
| Aer introdus / aer evacuat | albastru / verde, mai groase | continuă / întreruptă | liniuțe de deasupra / linie-două puncte |
| Semnalizare incendiu | roșu | linie-punct | punctată |
| Hidranți | roșu închis, mai groasă | linie de ax | punctată |

**Culorile instalației** le aduce înapoi. **Vizibilitate / Grafică** a vederii câștigă în continuare: o culoare sau o linie dată acolo categoriei MEP, unui filtru sau unui element se desenează peste cea a sistemului.

![Dialogul Sisteme](shots/mep-systems.webp)

## Planuri, liste și IFC

**Plan instalații** face un plan al disciplinei MEP pentru nivel, pus în setul MEP din navigator. În el pereții, ușile, mobilierul și tot ce nu ține de instalații se desenează gri (estompat), cu instalațiile peste ele în culorile lor. Oprește asta cu **Celelalte specialități estompate** din setările vederii (sau pentru toate vederile MEP din **Stiluri de vedere**); o culoare dată unei categorii în **Vizibilitate / Grafică** câștigă în fața griului.

Pe orice plan, un traseu aflat în întregime peste planul de secționare (pe tavan) se desenează întrerupt, ca elementele de deasupra, cu tipul de linie al sistemului lui peste planul de secționare; unul sub nivel (sub pardoseală) se desenează ca ce se vede dincolo. Echipamentele și fitingurile de peste planul de secționare se desenează întrerupt la fel; terminalele de pe tavan (corpuri de iluminat, difuzoare, detectoare) își păstrează simbolurile întregi, cum le desenează planurile de instalații. Un plan secționat mai sus (**Domeniul vederii…**) desenează traseele de pe tavan ca văzute.

Simbolurile robinetelor, contoarelor, întrerupătoarelor, prizelor, corpurilor de iluminat, detectoarelor, sprinklerelor, urcărilor și coborârilor, și semnele teurilor și ale tuburilor de protecție au mărimea dată pe hârtie, ca textul: un plan la 1:100 le tipărește la fel de mari ca unul la 1:50 (se desenează la mărimea de la 1:50 și cresc cu scara). Ce un plan desenează la mărimea reală rămâne așa la orice scară: centralele, radiatoarele, distribuitoarele, obiectele sanitare, aragazele, încălzitoarele de apă, firidele și contoarele de gaz, tablourile, difuzoarele și grilele, rezervoarele, pompele și cutiile de hidrant, și racordurile flexibile pe lungimea lor.

**Etichetează sistemul** etichetează planul din față: fiecare traseu cu materialul și dimensiunea lui și cu panta acolo unde are pantă (`PP-R 20`, `PVC 110` / `i=2 %`), fiecare urcare sau coborâre cu cota la care ajunge (`↑ +2.40`), fiecare radiator, terminal sau aparat cu puterea sau debitul lui (`P=1200 W`). Etichetează sistemul pe care îl editezi (altfel pe cel curent; fără niciunul, toate sistemele), sare peste ce are deja o etichetă pe acest plan și este un singur pas de anulare. Fiecare etichetă merge acolo unde textul ei, și linia de indicație a unui nod, taie cel mai puțin din plan: pereți, ferestre, trasee, simboluri și celelalte etichete; trage-o unde o vrei. Etichetele sunt cele din Adnotare, de trei tipuri de etichetă pe care le adaugă proiectului, **Traseu de instalații**, **Urcare / coborâre** și **Terminal de instalații**: schimbă-le textul în **Standarde de desenare → Tipuri de etichete** cu câmpurile `{mepSize}`, `{mepSlope}`, `{mepRise}` și `{mepDutyText}` sau oricare altele. Ca orice etichetă, își urmează elementul când acesta se mută.

![Un plan de instalații: casa estompată, turul încălzirii roșu și returul albastru întrerupt, fiecare traseu etichetat cu dimensiunea lui și fiecare radiator cu puterea lui](shots/mep-plan-tags.webp) **Lista de echipamente** și **lista de trasee** de sub **Sistem → Extrase** sunt tabele ca oricare altele: merg pe planșe și se exportă cu ele.

### Simboluri de instalații

**Simboluri de instalații…** (grupul Sistem) alege setul cu care toate planurile proiectului își desenează simbolurile de instalații. Setul Lapin urmează ISO 4067 pentru conducte și canale și IEC 60617 pentru aparatele electrice; este cel implicit și desenează ce desenau planurile și până acum.

Ca să desenezi un rol cu un simbol al tău, desenează-l cu uneltele de Desen (la mărimea tipărită sau, pentru un aparat, la mărimea reală), selectează-l și alege **Salvează ca simbol…** din meniul de clic dreapta: punctul de bază este locul unde stă nodul, unghiul este direcția nodului, iar scara spune dacă are mărimea dată pe hârtie (**Adnotare**) sau pe model (**Model**). Apoi, în **Simboluri de instalații…**, alege-l pe rândul rolului. Proiectul primește un set al lui, **Project symbols**, care folosește setul Lapin pentru fiecare rol pe care îl lași așa cum e. Planurile desenează simbolul tău în culoarea sistemului lui, cum îl desenează și pe cel Lapin; dacă alegi din nou **ca setul pe care se sprijină** sau ștergi simbolul, revine cel Lapin. O urcare și o coborâre au fiecare simbolul ei, pentru nodurile de urcare și pentru urcările și coborârile din interiorul traseelor.

**Set nou** face un alt set; **Se sprijină pe** alege setul din care își ia rolurile pe care nu le desenează. **Exportă…** scrie setul cu simbolurile lui ca fișier `.lapinsymbols`, pe care alt proiect sau alt birou îl aduce cu **Importă…** (Gestionare → Setările proiectului… → Simboluri… citește același fișier doar pentru simboluri).

Lapin nu desenează încă simbolurile STAS românești. **Începe un set românesc (STAS)** face un set cu acest nume care se sprijină pe ISO, ca să dai fiecărui rol simbolul pe care biroul tău îl desenează după standard.

![Simboluri de instalații: robinetul desenat cu un simbol al proiectului, toate celelalte roluri cu setul ISO Lapin](shots/mep-symbols.webp)

### Legenda instalațiilor

**Legendă instalații** (grupul Sistem) pune o legendă unde dai clic, pe un plan sau pe o planșă: linia fiecărei instalații pe care o desenează vederea, în culoarea și tipul de linie ale sistemului ei (turul și returul unui traseu pereche separat), apoi simbolul fiecărui rol pe care îl desenează, așa cum îl desenează setul proiectului (urcarea și coborârea separat). Listează doar ce arată vederea și se schimbă odată cu modelul. Pe o planșă listează vederile planșei; **A vederii** din proprietățile ei numește în schimb o singură vedere. Cuvintele ei se scriu în limba interfeței de când a fost pusă; **Limba** din proprietăți le schimbă. **Liste** transformă și legenda de materiale sau de linii a unei planșe într-o legendă de instalații.

![Un plan de instalații cu legenda lui: turul și returul încălzirii, apa rece, radiatoarele, apometrul și robinetul desenat cu simbolul proiectului](shots/mep-legend.webp)

La exportul IFC fiecare sistem e un IfcDistributionSystem, fiecare nod și traseu își are porturile IfcDistributionPort, iar conexiunile se scriu între porturi, așa că rețeaua ajunge în alt program conectată de la sursă la ultimul consumator. Un port cu mai multe trasee se scrie ca un IfcDistributionPort pentru fiecare traseu (primul traseu pe portul însuși, celelalte pe `in/<traseu>`), fiindcă IFC leagă un port de un singur alt port.

### Tubulatură și conducte dintr-un fișier IFC

Tubulatura și conductele scrise de alt program (FreeCAD, modelul unui fabricant) vin ca referințe: arată bine în 3D, dar nu au un traseu de editat. **Convertește în trasee MEP…** (grupul Sistem) le face trasee: pe cele selectate sau, când nu e selectat nimic, fiecare segment de tubulatură, conductă și cablu pe care proiectul îl are ca referință.

Întâi listează ce a citit și desenează axa fiecăruia în vederea 3D (verde: se convertește; portocaliu: de verificat): secțiunea fiecărui segment (diametrul unuia rotund, lățimea și înălțimea unuia dreptunghiular), înălțimea fiecărui capăt peste etajul lui (un traseu orizontal, unul în pantă, o coloană verticală), sistemul în care îl pune fișierul și eticheta lui. Segmentele legate prin porturile lor, direct sau printr-un fiting, au același număr de lanț. Ce nu poate face traseu rămâne referință și spune de ce: o reducție (capete de două mărimi), o curbă sau orice corp care nu e drept, o secțiune goală (o țeavă desenată cu peretele ei), o tubulatură dreptunghiulară rotită în jurul axei, un jgheab de cabluri (se face cu **Jgheab de cabluri**), un fiting. Un port al cărui capăt celălalt nu e în proiect e semnalat; segmentul lui se convertește totuși.

**Convertește** face traseele listate într-un singur pas (o singură anulare). Fiecare rămâne același element: GlobalId-ul, numele, clasa, etajul și grupul, Tag-ul ca marcă, seturile de proprietăți, tipul și materialul așa cum le-a scris fișierul. Sistemul lui e cel din fișier, făcut sistem Lapin cu numele și GlobalId-ul din fișier (ventilarea ca aer introdus, evacuarea ca aer evacuat, apa uzată ca canalizare…; un fișier fără sisteme primește câte unul pe serviciu, numit `… (from IFC)`). Porturile își păstrează GlobalId-urile la capetele lui, așa că exportul IFC scrie din nou legăturile din fișier, și cu fitingurile rămase referințe. Fiecare traseu e măsurat față de corpul din fișier ca la un import: unul care ar diferi cu mai mult de 1 mm sau 0,5 % e pus înapoi referința care era și listat la **Rămase referințe**. Un traseu făcut așa se editează ca oricare altul: trage-i capetele, adaugă mânere, leagă-l de echipamente.

![Convertește în trasee MEP: magistrala, coloana și ramificația se convertesc, reducția e de verificat](shots/mep-convert-runs.webp)

![Axele citite, desenate peste referințe în vederea 3D](shots/mep-convert-runs-3d.webp)

Același lucru e deschis scripturilor și asistentului: `mep.convertPreview` listează ce citește, `mep.convertToRuns` convertește (`ids`, altfel toate; `systemId` ca să le pună pe toate într-un sistem al tău).

## Gaze și motorină

**Gaz** și **Motorină** sunt servicii separate sub **Sistem nou**. Un sistem de gaz își spune gazul (**Gaz natural** sau **GPL**) și **Treapta de presiune** (joasă în casă, medie pe stradă) în **Sisteme…**; țevile lui sunt implicit din oțel negru, pe pereți, la 2,1 m, și pot fi din cupru, multistrat sau **PE 100** pentru ce se îngroapă. Motorina merge prin cupru.

Instalația de gaz a unei case pornește din **firida de branșament** de pe fațadă. Apasă **Sistem nou → Gaz**: firida se pune unde dai clic, iar o **centrală pe gaz** înăuntru, legată printr-un traseu. Pe drum, uneltele din **Gaz** pun pe traseu **regulatorul de gaz**, **contorul de gaz**, **robinetul general de gaz**, **robinetele de consumator** și **racordurile flexibile**, care îl taie ca orice fiting; **aragazul** și **încălzitorul de apă pe gaz** se leagă de instalație printr-un traseu propriu. Unde o țeavă de gaz sau de motorină trece printr-un perete, trece printr-un **tub de protecție**, desenat și numărat cu traseul. O centrală pe gaz desenată în sistemul de încălzire ca sursă se leagă de instalația de gaz din proprietățile ei (butonul **+** cu numele sistemului de gaz).

![Instalația de gaz a unei case: firida, regulatorul și contorul afară, centrala și aragazul în bucătărie](shots/mep-gas-plan.webp)

Fiecare aparat își păstrează **consumul** (m³/h) și **tipul aparatului** după evacuarea gazelor arse (A fără coș, B cu coș, C etanș), pentru liste și dimensionare.

**Motorină** pune un **rezervor de motorină** (interior, exterior sau îngropat) și o **centrală pe motorină**; **racordul de umplere** și **căciula de aerisire** se leagă de umplerea și aerisirea rezervorului, iar **filtrul de motorină** stă pe tur.

### Alimentarea din stradă

Din **Trasee → Stradă**, **Conductă de gaz de-a lungul…** (<kbd>GM</kbd>) pozează o conductă de gaz de-a lungul a ce alegi — un drum, un aliniament, o linie desenată, un perete — la **distanța față de linie** și **adâncimea (acoperirea)** din bara liniei de comandă; sub un teren adâncimea se ia de la sol, altfel de la nivel. **Conductă de gaz** o desenează punct cu punct. Conducta intră într-un sistem de gaz de presiune medie, din țeavă de PE, cu **banda de avertizare**.

**Branșament** (<kbd>GS</kbd>): alege conducta, apoi firida. Lapin pune un **teu de branșament** pe conductă, pozează țeava de branșament perpendicular pe ea la adâncimea ei și mai departe până la firidă, și urcă în firidă acolo.

![Branșamentul de la conducta din stradă la firidă, selectat](shots/mep-gas-street.webp)

![Conducta și branșamentul sub pământ, instalația pe fațadă](shots/mep-gas-3d.webp)

![Proprietățile unui branșament: sistemul, de la teul de branșament la firidă](shots/mep-gas-service-properties.webp)

![Valorile implicite ale unui sistem de gaz: gazul și treapta de presiune](shots/mep-gas-systems.webp)

**Antemăsurătoare gaze și motorină** din **Sistem → Extrase** listează, sistem cu sistem, țevile pe material și diametru cu lungimea lor (și din ea coloanele), coturile, teurile și tuburile de protecție, banda de avertizare, robinetele, contoarele și firidele, și aparatele cu consumul și puterea instalate. În IFC un sistem de gaz este un IfcDistributionSystem de tip GAS, iar unul de motorină FUEL; firida este un IfcDistributionChamberElement, contorul un IfcFlowMeter GASMETER, robinetele IfcValve, aragazul un IfcBurner, rezervorul un IfcTank.

![Antemăsurătoarea de gaze și motorină](shots/mep-gas-list.webp)

Dimensionarea țevilor după consumul aparatelor și verificarea căderii de presiune țin de inginerie, în ediția **Lapin MEP**.

## Protecție la incendiu

**Semnalizare incendiu** și **Hidranți** sunt servicii separate sub **Sistem nou**, dispozitivele lor se pun cu **Plasează nod**, iar bucla se închide cu **Închide bucla** în grupul **Trasee**.

**Sistem nou → Semnalizare incendiu** pune **centrala de detectare și semnalizare incendiu** unde dai clic și un prim **detector de fum** lângă ea, legate prin cablul buclei. Fiecare dispozitiv pus după aceea (**Detector de fum** <kbd>SD</kbd>, **Detector de temperatură** <kbd>HD</kbd>, **Declanșator manual de alarmă** <kbd>MC</kbd>, **Sirenă**, **Sirenă cu flash**) se leagă la capătul liber al buclei, adică la dispozitivul pus înaintea lui. Cablul merge de la un dispozitiv la următorul în ordinea în care le pui. **Închide bucla** aduce cablul de la ultimul dispozitiv înapoi la returul centralei, așa că bucla e alimentată de la ambele capete. Cablul este un cablu rezistent la foc, pe tavan.

![O buclă de semnalizare incendiu: centrala lângă intrare, detectoarele cu acoperirea lor, un declanșator manual și o sirenă, bucla închisă înapoi la centrală](shots/mep-fire-plan.webp)

Fiecare detector are **acoperirea** lui, un cerc pal în jurul lui. Implicit doar detectoarele selectate o arată, pe ecran, ca planul să rămână lizibil; **Sisteme… → Cercuri de acoperire** o desenează pe fiecare dispozitiv al sistemului (și tipărit) sau pe niciunul, iar **Acest plan → Cercuri de acoperire** o stabilește pentru un singur plan, peste setarea sistemelor. Implicit raza vine din tabelul de proiectare pentru un tavan plan de până la 6 m: 5,8 m pentru un detector de fum, 3,6 m pentru un detector de temperatură. Dă unui detector propria **Raza de acoperire** în proprietățile lui când încăperea, înălțimea ei sau tavanul cer altă valoare.

**Sistem nou → Hidranți** pune un **grup de pompare pentru incendiu** și un prim **hidrant interior** legat de el printr-o țeavă din oțel zincat (implicit DN 50). Fiecare hidrant pus după el se leagă de rețea printr-un teu. **Rezerva intangibilă de apă** alimentează pompa prin racordul de aspirație al pompei, iar **racordul pentru autospecialele de pompieri** se leagă de mână cu **Traseu**. **Hidrant exterior** și **Sprinkler** completează rețeaua. Un hidrant interior are raza lui de acțiune, un cerc de acoperire ca al unui detector (aici pe fiecare dispozitiv): **Lungimea furtunului** (implicit 20 m) plus **Jet compact** (6 m). Pune-le pe amândouă cum cere normativul pentru clădire.

![Hidranți interiori alimentați din grupul de pompare, cu raza lor de acțiune desenată pe plan](shots/mep-fire-hydrants.webp)

![Bucla de semnalizare incendiu și hidranții în 3D](shots/mep-fire-3d.webp)

**Antemăsurătoare protecție la incendiu** din **Sistem → Extrase** listează, sistem cu sistem:

- centralele, detectoarele, declanșatoarele manuale și sirenele;
- cablul buclei cu lungimea lui și dacă fiecare buclă e închisă;
- rezerva, grupurile de pompare, hidranții și sprinklerele;
- țevile pe material și diametru, cu coturile și teurile lor.

În IFC ambele sisteme sunt de tip FIREPROTECTION. Centrala este un IfcUnitaryControlElement ALARMPANEL, detectoarele IfcSensor (SMOKESENSOR, HEATSENSOR), declanșatoarele manuale și sirenele IfcAlarm, hidranții și sprinklerele IfcFireSuppressionTerminal, iar cablul buclei un IfcCableSegment.

![Antemăsurătoarea instalațiilor de stingere și semnalizare incendiu](shots/mep-fire-list.webp)

Amplasarea detectoarelor încăpere cu încăpere după tabelul de proiectare și verificarea că fiecare încăpere e acoperită de detectoare și hidranți țin de inginerie, în ediția **Lapin MEP**.

## Ventilatoare de evacuare

**Ventilatoare** (din grupul **Suporturi de cabluri și ventilatoare** al filei Instalații) pune ventilatoare de baie și de bucătărie ca elemente ale lor, fiecare de un tip pe care îl configurezi:

- **Ventilator de perete** (<kbd>VF</kbd>): un ventilator axial pe perete, care suflă direct prin el;
- **Ventilator de tavan**: un ventilator sub tavan, cu un tub care iese din lateral;
- **Ventilator de tubulatură**: un ventilator în tub, în plenul tavanului, pe traseul tubului;
- **Ventilator de geam**: un ventilator montat în geamul unei ferestre;
- **Ventilator de tavan cu lumină**: un ventilator de tavan cu o lumină în grilă;
- **Ventilator cu panou cu lamele**: un panou de perete cu lamele lângă ventilator și un capac sub el.

Alege o unealtă și dă clic. Un ventilator de perete, de geam sau cu panou se pune pe fața peretelui cea mai apropiată de clic (până la 600 mm), cu fața spre încăpere și mijlocul la 2,1 m peste pardoseală (cel de geam la 1,9 m). Un ventilator de tavan se pune unde dai clic, sub tavanul încăperii; unul de tubulatură cu 250 mm deasupra lui. Bara liniei de comandă alege tipul pe care îl pune unealta, dintre tipurile proiectului sau cele incluse în Lapin (un ventilator de perete Ø100 cu senzor de umiditate, unul de tavan cu lumină și senzor de mișcare, unul de tubulatură pentru două băi…).

Un ventilator de perete taie prin perete un gol rotund, cu 20 mm mai larg decât tubul lui: golul prevăzut al peretelui, ca al unui traseu de instalații (apare ca volum de gol în planuri și intră în IFC ca gol al peretelui). E găsit după locul în care stă ventilatorul, deci un ventilator mutat de-a lungul peretelui își ia golul cu el. Un ventilator de geam stă în geam și nu taie nimic.

![O baie cu un ventilator de perete, un ventilator de tavan cu lumină scos prin perete și un ventilator cu panou cu lamele](shots/fans-plan.webp)

Planurile desenează ventilatorul prin simbolul lui de instalații: un cerc cu palele, fața pe perete, manșonul punctat prin perete și o săgeată în sensul aerului; grila unui ventilator de tavan e punctată, fiind deasupra secționării. Planurile de tavan, secțiunile, fațadele și 3D-ul desenează corpurile.

**Tub spre gura de evacuare** scoate aerul unui ventilator de tavan sau de tubulatură: dă clic pe ventilator, apoi unde iese tubul. Tubul e un traseu al sistemului **Bathroom extract** al proiectului (făcut odată cu primul tub; taie pereții prin care trece), cât tubul ventilatorului de larg, la înălțimea racordului. Se termină cu o gură pe fața exterioară a peretelui sau, cu **Prin acoperiș** pornit în bară, cu o țeavă care urcă la o căciulă. Mutat sau ridicat, ventilatorul ia începutul tubului cu el.

![Ventilatoarele în 3D: tubul până la gura de afară, grila ventilatorului de perete pe fațadă](shots/fans-3d.webp)

### Tipurile de ventilatoare

**Tipuri de ventilatoare** deschide tipurile: ale proiectului și cele incluse, de adăugat cu un clic. Un tip stabilește:

- **montajul** (cele pe care le ia felul lui) și **diametrul tubului** (Ø100, 125, 150 sau 200 mm);
- **forma** grilei (rotundă sau pătrată), **mărimea**, **modelul** (lamele, fante, inele sau simplă) și **finisajul** (alb, argintiu, negru, inox sau crom);
- **debitul de aer** (m³/h) și **puterea** (W);
- **comanda**: întrerupător, senzor de umiditate, temporizator, amândouă sau senzor de mișcare;
- o **clapetă antiretur**, iar **lumina** unui ventilator de tavan, lungimea corpului unuia de tubulatură, lățimea și înălțimea unui panou cu lamele apar doar unde se aplică.

Previzualizarea de alături e a motorului: simbolul din plan sus, fața jos. Fiecare ventilator de un tip urmează o schimbare.

![Tipurile de ventilatoare, cu previzualizarea unui panou cu lamele](shots/fans-types.webp)

Selectează un ventilator ca să-i schimbi tipul, **înălțimea peste pardoseală**, rotația și, după ce are tub, **gura de evacuare** (perete sau acoperiș) și cât urcă ea deasupra tubului. Trage de mânerul din mijloc ca să-l muți, de cel din fața lui ca să-l rotești.

![Proprietățile unui ventilator de tavan](shots/fans-properties.webp)

### Extrase, cost și IFC

**Extrasul de ventilatoare** arată fiecare ventilator cu încăperea, felul, mărimea, debitul, montajul, comanda, înălțimea și gura de evacuare, plus debitul total. **Verificarea evacuării pe încăperi** arată fiecare încăpere a cărei destinație cere aspirație (și fiecare încăpere cu ventilator) cu volumul, debitul necesar și cât dau ventilatoarele ei. Debitul necesar e cel din tabelul camerelor din **Instalații → Calcul ventilație…**, aceleași valori pe care le citește ventilația (întâi aspirația proprie a camerei): ale Lapin sunt o baie 8 schimburi de aer pe oră și cel puțin 15 L/s (54 m³/h), un WC 6 și 7 L/s (25,2 m³/h), o bucătărie 6 și 30 L/s (108 m³/h). Sunt valori orientative; verifică-le după normativul după care proiectezi.

Un tip nou are articolul de deviz `LAP-FAN`, numărat pe bucată (Execuție → Atribuie articole… îl schimbă).

IFC scrie un ventilator ca **IfcFan** al unui **IfcFanType**, cu felul lui predefinit (PROPELLORAXIAL pentru unul de perete sau de geam, CENTRIFUGALRADIAL pentru unul de tavan, TUBEAXIAL pentru unul de tubulatură) și **Pset_FanTypeCommon** (NominalAirFlowRate, NominalPowerRate); golul din perete ca IfcOpeningElement. Lapin le citește înapoi ca ventilatoarele lui.

## Jgheaburi de cabluri și canale

Grupul **Suporturi de cabluri și ventilatoare** din fila Instalații desenează ce poartă cablurile: **scări de cabluri**, **jgheaburi perforate** și **pline**, **canale de cablu** (o cutie închisă, cu capac) și **tuburi de protecție**.

**Jgheab de cabluri** (<kbd>CT</kbd>) desenează un suport ca pe un traseu: clic pe punctele lui în plan, Enter (sau un clic pe ultimul punct) îl încheie. Tronsoanele se așază în pași de 45°, deci se întoarce la 45° sau 90°. Bara liniei de comandă alege tipul și **cota** (2,4 m peste nivel, implicit). Tipurile sunt cele ale proiectului și cele incluse în Lapin, grupate pe feluri: jgheaburi 100×60, 200×60, 300×60 și 400×100, un jgheab plin 200×60, scări 300×100 și 600×100, canale 40×40, 60×40 și 100×60, tuburi Ø20, Ø25 și Ø32. Dimensiunile și limitele incluse sunt orientative: verificați-le cu datele producătorului.

Un capăt care cade pe alt suport se leagă de el: în lungul lui un **teu** (o **cruce** acolo unde două se întâlnesc față în față), la capătul lui o **reducție** când dimensiunile diferă. Fiecare colț este un **cot** cu raza interioară a tipului. Fitingurile rezultă din suporturi, nu se desenează de mână: mutați un suport și ele îl urmează.

![Un jgheab pe hol care cotește spre nord, o ramificație din el în camera de est, un canal de cablu lângă peretele de nord](shots/mep-carriers-plan.webp)

Planurile desenează conturul suportului și axa lui linie-punct; secțiunea unui tronson vertical, tăiată în cruce. Etichetele (Adnotări → Etichetă) îi scriu tipul, ca pentru orice element.

Selectați un suport ca să-i schimbați tipul, **cota** sau o dimensiune proprie (**Lățime** și **Înălțime**, **Diametru** la tub); **Salvează dimensiunea ca tip** păstrează dimensiunea ca tip al dumneavoastră. Trageți de puncte ca să-l remodelați. La **Cote** fiecare punct poate avea cota lui (gol: cota suportului): suportul urcă sau coboară acolo printr-un tronson vertical, cu câte un cot. Clic dreapta pe mânerul unui capăt: **Conectează la jgheabul de cabluri din apropiere** îl leagă de traseul principal pe care îl atinge (acolo apare un teu, iar capătul urmează traseul când acesta se mută), **Deconectează acest capăt** îl eliberează. Creionul de lângă tip editează tipul însuși (numele și mărimea) pentru toate suporturile lui; un tip livrat de Lapin devine al dumneavoastră.

**Cabluri în suport.** Un traseu de cablu spune în ce suport stă: alegeți-l la **Suport** în proprietățile traseului, sau selectați traseele de cablu și folosiți **Pozează în suportul de cabluri**, apoi clic pe suport. Suportul își arată **gradul de umplere**: secțiunile cablurilor (dimensiunea fiecărui traseu e diametrul cablului) raportate la aria utilă a suportului, față de limita tipului (orientativă: 50 % la jgheaburi și scări, 45 % la canale, 40 % la tuburi). O umplere peste limită este semnalată.

![Proprietățile unui jgheab: tipul, dimensiunea și gradul de umplere](shots/mep-carriers-properties.webp)

![Jgheaburile și canalul în 3D: U-ul deschis al jgheaburilor cu coturile și teul, capacul canalului](shots/mep-carriers-3d.webp)

**Lista suporturilor de cabluri** dă fiecare suport cu tipul, felul, dimensiunea, nivelul, lungimea, coturile, teurile, crucile și reducțiile și gradul de umplere, cu totaluri pe tip. IFC scrie un suport ca **IfcCableCarrierSegment** (CABLELADDERSEGMENT, CABLETRAYSEGMENT, CABLETRUNKINGSEGMENT sau CONDUITSEGMENT) al unui **IfcCableCarrierSegmentType**, fitingurile ca **IfcCableCarrierFitting** (BEND, TEE, CROSS, REDUCER) agregate în el, porturile (CABLECARRIER) și legăturile lor. Verificarea coliziunilor și volumele de gol văd suporturile ca pe celelalte elemente de instalații.

## Coordonare: volume de gol și verificarea coliziunilor

Fiecare gol dintr-un perete, o placă sau un acoperiș poate fi un **volum de gol** al lui: un solid cât golul, prin toată grosimea elementului-gazdă, cu finisaje cu tot. Programele de coliziuni (Navisworks, Solibri, BIMcollab) verifică instalațiile față de astfel de volume cu „complet în interior”: o țeavă, o tubulatură sau un jgheab de cabluri aflat în întregime într-un volum trece; unul care iese din el, sau care trece printr-un perete unde nu e niciun gol, e o coliziune. Lapin face aceeași verificare singur.

**Gestionare → Detectarea coliziunilor → Goluri pentru instalații** (o singură fereastră cu testele de coliziune) rulează verificarea doar la cerere: nimic nu o pornește singur, nici o modificare, nici **Gestionare → Verificare**. Fila **Setări** stabilește pentru ce goluri se fac volume (goluri în pereți, de uși, de ferestre, în plăci și în acoperiș), cu cât sunt mai mari sau mai mici decât golurile lor (**Decalajul golului**) și **Distanța liberă** pe care un element de instalații trebuie s-o păstreze față de laturile unui gol. **Rulează verificarea coliziunilor** trece o dată prin fiecare țeavă, tubulatură și jgheab de cabluri — traseele Lapin și segmentele unui model de instalații importat deopotrivă, și golurile prevăzute ale unui model de instalații — și păstrează ce a găsit ca **raportul de coliziuni** al proiectului, cu data rulării, până rulează din nou. Când modelul se schimbă după aceea, raportul spune că e **învechit**. Problemele lui sunt grupate pe feluri și numerotate, fiecare număr păstrat de la o rulare la alta:

- **Fără gol**: trece prin gazdă unde aceasta nu are gol;
- **Netăiate: portante sau ordinea de tăiere**: fără gol, pentru că golurile proprii ale traseelor (mai jos) nu taie acea gazdă;
- **Gol prea mic**: trece printr-un gol dar iese din el, cu distanța liberă inclusă; **Lipsă** spune cu câți milimetri pe partea cea mai rea;
- **Gol neocupat** (cu **Goluri neocupate** bifat în **Setări**): un gol din perete sau placă prin care nu trece nimic (un gol de scară nu e niciodată unul).

![Raportul de coliziuni: fără gol, un gol prea mic și un gol neocupat, fiecare numerotat](shots/mep-voids-check.webp)

Fiecare problemă e **De corectat**, **Rezolvată** sau **Ignorată**, cu un comentariu. Un clic pe un rând arată perechea în 3D, amândouă selectate (**singure în 3D** ascunde restul pentru moment); săgețile duc la cea anterioară și la cea următoare. **Marchează în vedere** (și **Vedere → Marcaje coliziuni**) desenează fiecare problemă deschisă în planul, secțiunea sau fațada din față ca un nor roșu cu numărul ei, doar pe ecran.

![Planul cu coliziunile marcate: nori roșii cu numerele lor](shots/mep-voids-clouds.webp)

**Fă gol** taie un gol simplu în jurul elementului, în perete (rotund pentru o țeavă sau un cablu, dreptunghiular pentru o tubulatură) sau în placă, cu laturile la distanța liberă și dimensiunea rotunjită în sus cum spune regula de instalații din ordinea de tăiere; **Mărește golul** mărește golul prea mic. **Corectează selecția** face asta pentru fiecare rând bifat, **Ignoră** și **Redeschide** le schimbă starea; fiecare e un singur pas de anulat. Raportul spune apoi că e învechit: rulează-l din nou, iar ce s-a corectat apare **Rezolvată** (**arată rezolvatele**). Rândul ei spune atunci la ce rulare a fost găsită rezolvată și cum e acum: golul prin care trece și dimensiunea traseului în el (**Resolved at the run of 04.11.2026 15:20: opening V1 200 mm, run 160 mm.**), sau că traseul nu mai trece; fiecare rulare de după aduce dimensiunile la zi.

![Rulat din nou după corecturi: cele două coliziuni rezolvate](shots/mep-voids-fixed.webp)

**BCF** face din coliziunile deschise observații de tip **Clash** cu punctele lor de vedere (**Gestionare → Observații pe model…**) și le salvează ca fișier BCF; rulat din nou, actualizează aceleași observații. **CSV** și **PDF** salvează raportul ca listă. **Gestionare → Verificare** doar citește raportul: coliziunile lui deschise sunt avertismente, la fel și un raport învechit.

### Trasee care își taie singure golurile

Ordinea de tăiere (**Gestionare → Setările proiectului… → Ordinea de tăiere**) cuprinde și traseele de instalații, deasupra pereților, plăcilor și acoperișurilor. Cu **Traseele taie pereți, plăci și acoperișuri** pornit, un traseu care trece printr-un perete, o placă sau un acoperiș își taie acolo golul lui: rotund pentru o țeavă sau un cablu care trece drept, dreptunghiular pentru o tubulatură sau un traseu oblic, cât exteriorul traseului (izolația, tubul de protecție al unei țevi de gaz) plus **Distanța liberă** în jur, rotunjit în sus la pas, niciodată sub **Cel mai mic gol**. Golul nu e ținut separat: se mută și crește odată cu traseul și dispare când traseul dispare sau nu mai trece. E un volum de gol ca oricare (desenat, listat, verificat), iar exportul IFC îl scrie ca **IfcOpeningElement** cu **Lapin_ProvisionOpening** (și ca gol prevăzut cu **Volume de gol** bifat), așa că o verificare rulată din nou nu mai găsește nimic de raportat. Un perete, o placă sau un acoperiș pus deasupra traseelor în ordinea de tăiere (după clasă sau după material) nu se taie, nici una portantă (LoadBearing în Pset_…Common) dacă **taie-le și pe ele** nu e bifat: verificarea coliziunilor le raportează ca **Netăiate**. Un traseu demolat nu taie nimic, iar unde un traseu trece deja printr-un gol nu se mai taie altul. Un sistem poate hotărî altfel în **Instalații → Sisteme…** (**Traseele taie pereți, plăci și acoperișuri**: ca ordinea de tăiere, da, nu). E pornit într-un proiect nou; un proiect făcut înainte îl ține oprit până e pornit.

Într-un perete curb golul se găsește unde traseul întâlnește arcul, cu lățimea măsurată de-a lungul lui; unul dreptunghiular are laturile radiale, ca al unei uși sau ferestre. Într-un acoperiș se taie în panta prin care trece traseul: vertical pentru o țeavă care stă în picioare (o aerisire), alungit pe direcția traseului pentru una oblică, ca într-o placă; panele și coama de sub pantă nu se taie, iar verificarea coliziunilor raportează un traseu prin ele. Mutarea sau redimensionarea unui traseu reconstruiește doar pereții, plăcile și acoperișurile pe care le traversa sau le traversează acum, oricât de mare e modelul. IFC-ul propriu al lui Lapin, citit înapoi, nu mai ia aceste goluri când vin și traseele lor (traseele le taie din nou, niciodată de două ori); fără traseul lor (lăsat în afara importului, sau un proiect ale cărui trasee nu taie nimic) fiecare intră ca gol al gazdei lui, așa că nu se pierde nimic.

![Traseele de instalații în ordinea de tăiere](shots/mep-voids-cut-order.webp)

Fila **Volume** listează fiecare volum cu marca lui (V1, V2… etaj cu etaj), gazda, ușa sau fereastra din el, dimensiunea și adâncimea; un clic îi selectează golul.

![Volumele listate cu mărcile și dimensiunile lor](shots/mep-voids-list.webp)

**Vedere → Volume de gol** cu vederea 3D în față le desenează în 3D, violet transparent, cu mărcile lor; un clic pe unul îi selectează golul.

![Volumele din peretele interior, cu țevile prin ele](shots/mep-voids-3d.webp)

Cu un plan, o secțiune sau o fațadă în față, **Vedere → Volume de gol** le desenează în acea vedere, cum arată un plan de coordonare golurile prevăzute: secționate unde vederea le taie (golul din perete pe toată grosimea peretelui, cel din placă prin placă), văzute unde le vede (un gol din placă sub planul de secționare, un gol din perete pe fața spre care privește fațada), punctate când un gol din perete e sub secționare sau unul din placă deasupra ei; fiecare cu diagonale, cu marca și, sub ea, dimensiunea și cota de jos a unui gol din perete (**400×200 +0.90**, **Ø200**). Le desenează motorul, odată cu restul desenului, așa că planșele, PDF-ul și DXF-ul (layerul **VOIDS**) le tipăresc cum le arată ecranul.

![Planul cu volumele de gol: secționate prin pereți, golul din placă văzut, fiecare cu diagonale și marcă](shots/mep-voids-plan.webp)

Eticheta unui gol stă lângă el, de-a curmezișul peretelui, unde nu e deja desenat altceva: deschiderea unei uși, marcajul ușii sau al ferestrei, alte etichete. Când ambele părți ale peretelui sunt ocupate, se mută de-a lungul peretelui, după gol, altfel mai departe.

![Golul unei uși: eticheta lui ferită de deschiderea ușii și de marcajul ei](shots/void-label.webp)

Ca să muți o etichetă, dă clic pe ea (sau pe gol): asta selectează golul, a cărui etichetă are un mâner pătrat ca s-o muți și unul rotund ca s-o rotești. Ctrl/⌘-clic pe un mâner pune eticheta înapoi unde stă implicit, sau din nou orizontală. O etichetă mutată e păstrată de acea vedere, de-a lungul și de-a curmezișul peretelui față de mijlocul golului, așa că urmează golul când se mută peretele; planșele și PDF-ul o tipăresc unde ai pus-o.

![Eticheta golului mutată de mânerul ei](shots/void-label-moved.webp)

E o setare a vederii, și în proprietățile ei (**Vedere → Setările vederii**): **Volume de gol**, și **Dimensiunile golurilor** pentru dimensiunea de sub marcă. Implicit nicio vedere nu le desenează; stilul de vedere **Coordonare** (**Gestionare → Stiluri de vedere**, ales ca **Stil** al vederii) le desenează în fiecare vedere care îl ia. Liniile lor sunt categoria **Volume**: creioanele și culorile în **Gestionare → Stiluri de obiecte** (linii secționate, în proiecție, ascunse, deasupra), arătate sau ascunse pe vedere în **Vedere → Vizibilitate / Grafică…**.

Ca să dai volumele unui program de coliziuni, bifează **Volume de gol** în **Fișier → Exportă → Exportă IFC, Fragments sau BOS…** (sau **Export 3D…**). În IFC fiecare volum e un **IfcBuildingElementProxy** de tip **PROVISIONFORVOID** cu **Pset_ProvisionForVoid** (Shape, Width, Height, Diameter pentru unul rotund, Depth) și setul Lapin **Lapin_OpeningVoid** (marca, felul, gazda, golul și decalajul), legat de gazda lui; golurile înseși rămân IfcOpeningElement ca întotdeauna. Fiecare volum își păstrează GlobalId-ul de la un export la altul, așa că programul de coliziuni îl urmărește. Într-un export de suprafețe 3D ele sunt un grup aparte, **Opening voids**. Fără bifă, exporturile sunt ca înainte.

## Instalații Pro

Ingineria pe rețea — cererea pe care o duce fiecare traseu și dimensiunea care o preia, verificările (capete libere, coturi strânse, pante de canalizare, surse supraîncărcate), regulile de pozare pe material (cupru în pași de 45°, PVC cu coturi de cel mult 45°), radiatoarele propuse sub ferestre, traseele sugerate ocolind pereții, profilul unui traseu și izometria unui sistem — e în ediția **Lapin MEP**, care adaugă grupurile **Inginerie** și **Asistenți** în această filă.
