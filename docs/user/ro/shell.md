---
title: Anvelopă
order: 46.5
summary: Modelezi o singură dată corpul clădirii, pe etaje, dintr-o piesă parametrică, în trei pași (Formă, Încăperi, Aspect), îl tai în încăperi cu cuțite care își păstrează referințele, alegi pereții dintre încăperi cu un clic și îl vezi construit pe loc în pereți, planșee și încăperi, cu aceleași ID-uri de fiecare dată.
---

**Anvelopa** e corpul clădirii înainte de încăperi: câte o amprentă pe etaj, tăiată dintr-o piesă parametrică la înălțimea de secționare a planului fiecărui etaj. Rămâne doar în proiect și nu se scrie niciodată în IFC; pereții, planșeele și încăperile pe care le construiește sunt elemente obișnuite și se exportă ca de obicei.

Modul de editare are trei pași: **Formă** (corpul pe etaje), **Încăperi** (tăierea în celule, încăperile, pereții dintre ele) și **Aspect** (stilul și acoperișul), cu verificările mereu la vedere sub ei; casa se construiește pe loc cât editezi.

## Pornești o anvelopă

**Arhitectură → Încăpere → Anvelopă** (<kbd>AV</kbd>). Prima dată, Lapin face o anvelopă peste axele proiectului (de la prima la ultima axă pe fiecare direcție; 12 × 9 m dacă nu există axe) și o deschide în **modul de editare**.

Corpul e o piesă parametrică cu *Lățime* și *Adâncime*, de la parter până în partea de sus a celui mai înalt etaj. Înălțimea lui o dă proiectul: adaugi un etaj sau faci unul mai înalt ori mai scund, iar anvelopa îl urmează. Nimic nu se copiază.

## Modul de editare

Modul de editare funcționează ca în Blender: editezi modelul abstract (schema), iar casa îl urmează.

- Planul se estompează, iar peste el se desenează amprenta anvelopei pe etajul ales, cu etajul de dedesubt ca fantomă punctată. În panglică apare o filă proprie, **Anvelopă**: cei trei pași, *Revino la „Ca dedesubt”*, *Model construit*, **Gata** și **Renunță**.
- **Trei pași:** **Formă** (corpul pe etaje), **Încăperi** (tai etajele, dai celulele încăperilor, alegi pereții dintre ele) și **Aspect** (stilul și acoperișul). Sub ei, mereu la vedere, **verificările**.
- **Casa urmează pe loc.** La o clipă după fiecare modificare, casa se construiește din nou din schemă, cu aceleași ID-uri. **Ce a construit anvelopa e ascuns** cât editezi; **Model construit → Estompează construitul** îl arată estompat în spatele schemei, urmând fiecare modificare.
- **Gata** (sau <kbd>Tab</kbd>, <kbd>Esc</kbd>) iese din modul de editare și păstrează tot ce ai schimbat ca **un singur pas de anulare**. **Renunță** pune casa înapoi cum era, cu aceleași ID-uri. În modul de editare, <kbd>Ctrl</kbd>+<kbd>Z</kbd> și <kbd>Ctrl</kbd>+<kbd>Y</kbd> merg înapoi și înainte prin modificările tale.

## Formă

**Muți o latură:** tragi de o latură a amprentei. Se prinde de axe, altfel la 10 cm. Sau dai clic pe latură și scrii cu cât o muți (pozitiv înseamnă în afară). Mutarea se aplică doar etajului acela; ține <kbd>Shift</kbd> când tragi sau apasă *Și cele de deasupra* ca să se aplice și etajelor de deasupra.

**Muți o parte dintr-o latură:** dai <kbd>Alt</kbd>-clic pe latură unde vrei s-o împarți (pe o axă, altfel la 10 cm), o mai împarți o dată și tragi de partea dintre cele două puncte: se mută doar partea aceea, un decroș în amprentă. *Toată latura* revine la latura întreagă.

![Latura de sud împărțită de două ori și partea din mijloc împinsă înăuntru cu 1,50 m: un decroș la parter](shots/shell-step.webp)

**Ca dedesubt:** un etaj fără modificări proprii le preia pe cele ale etajului de dedesubt (o iconiță de legătură pe fila lui). *Revino la „Ca dedesubt”* îi redă unui etaj legătura. Unde un etaj e retras, acoperișul rămas dedesubt apare cu verde, ca **terasă**; unde iese peste etajul de dedesubt, cu roșu, ca **consolă**.

**Parametri:** scrii o nouă *Lățime* sau *Adâncime*; modificările tale urmează. **Editează corpul…** deschide corpul în **editorul de piese** din Studio (schița, constrângerile, pașii și parametrii lui). Un corp ținut în anvelopă devine întâi o piesă a proiectului (*Shell 1 body*), într-un singur pas de anulare; *Termină piesa* te aduce înapoi în anvelopă, citită din nou din piesă.

![Corpul anvelopei în editorul de piese: schița complet constrânsă, parametrii ei](shots/shell-body-part.webp)

**În 3D** corpul e desenat pe etaje, translucid, cuțitele ca planuri verticale, iar etajul pe care îl editezi mai luminos. În *Formă* vezi și **corpul însuși înainte de a fi tăiat**, gri-albastru, cu felia fiecărui etaj în roșu la tăietura planului, unde e citită amprenta; un acoperiș în pantă al corpului e desenat întreg.

![Pasul Formă în 3D: un corp cu acoperiș în două ape, întreg, cu feliile etajelor înăuntru, la tăieturile planurilor](shots/shell-source-3d.webp)

Tragi de o față a fațadei în 3D: se mută pe normala ei, doar în banda etajului ei, cu prinderile din plan (<kbd>Shift</kbd> când dai drumul: acest etaj și toate cele de deasupra). <kbd>Alt</kbd>-clic pe o față o împarte ca în plan, iar o parte se trage singură.

![Fața de nord a parterului împărțită de două ori în 3D și partea din mijloc trasă singură în afară](shots/shell-hand-3d.webp)

![Fața de sud a etajului de sus trasă în afară cu 1,50 m în 3D: etajul evidențiat, consola lui spusă în panou](shots/shell-3d.webp)

## Încăperi

Pasul Încăperi are două unelte sus în panou: **Taie** (desenezi linii care taie etajul în celule) și **Atribuie** (dai celulele încăperilor și alegi pereții dintre ele).

### Taie

Un **cuțit** e o tăietură verticală prin corp, desenată în plan ca o linie; cuțitele taie fiecare etaj în **celule**.

- **Axele grilei taie singure fiecare etaj.** Un etaj peste o grilă de două travee pe două pornește cu patru celule. Debifează *Axele grilei taie fiecare etaj* ca să lucrezi fără ele.
- **Desenezi un cuțit:** tragi o linie peste amprentă. Lângă o axă păstrează axa; în alt loc e liber, pe modulul de 10 cm. Un capăt care se oprește pe alt cuțit face un **T**. Un cuțit nou taie etajul pe care îl editezi; bifează *Cuțite noi pe fiecare etaj* (sau *Fiecare etaj* pe un cuțit selectat) pentru toate.
- **Referința lui:** un cuțit își amintește de la ce e măsurat: o axă (`B`), o axă și o distanță (`B + 1.20`, urmează axa), o valoare din notebook (`B + hall_w`, Run all îl mută) sau liber (`5.40`).

![Un cuțit la o distanță față de axa 2: cota până la axa lui se vede sub plan](shots/shell-knife-offset.webp)

- **Selectezi și muți:** dai clic pe un cuțit; i se vede cota până la axă, iar panoul îi arată referința, distanța, etajele și capetele. Îl tragi: pe o axă păstrează axa și își schimbă distanța; liber, se mută pe modulul de 10 cm. <kbd>Alt</kbd> cât tragi îl desprinde; lăsat pe o axă, se leagă de ea. În panou poți și să alegi axa, să scrii distanța sau poziția ori să numești o **valoare din notebook**.
- **Celulele** au ID-ul și aria scrise pe ele; ID-ul numește ce mărginește colțul de sud-vest (`2.A`, `k1.k2`) și rămâne cât timp cuțitele se mută fără să se încrucișeze.

![Cuțitele taie parterul în șapte celule: axele, un cuțit la o distanță față de axa 2 și un T care se oprește la el](shots/shell-knives.webp)

**Fațade înclinate și cuțite oblice.** O amprentă cu o latură înclinată se taie în **celule poligonale**. Un gest la mai mult de 15° față de ambele axe trasează un **cuțit oblic** prin cele două capete ale lui; îl selectezi și tragi de un capăt (mânerele rotunde) sau de corpul lui. Celulele tăiate primesc încăperi, cerințe și stiluri ca celelalte și se construiesc la fel.

![O fațadă estică înclinată, un cuțit peste x și un cuțit oblic care se oprește la el: trei celule tăiate](shots/shell-cut.webp)

![Capătul unui cuțit oblic lăsat pe axa de la x 6, apoi corpul lui mutat cu jumătate de metru](shots/shell-diagonal.webp)

![Construit: peretele înclinat, peretele despărțitor oblic și o încăpere pe celulă](shots/shell-cut-built.webp)

### Atribuie

Panoul arată **programul** ca o paletă: fiecare încăpere cu culoarea ei, aria ei pe etajul acesta și aria țintă.

- **Adaugi o încăpere:** alegi *Încăpere* și funcția ei, *Scară* sau *Spațiu exterior*, scrii o arie țintă dacă ai una și apeși *Adaugă*. Încăperea nouă devine pensula.
- **Îi dai celule:** dai clic pe o celulă sau tragi peste mai multe. Celulele aceleiași încăperi formează o singură încăpere, fără perete între ele (două celule fac un L). Un clic pe o celulă pe care încăperea o are deja o eliberează; *Radiera* eliberează ce pictezi. Celulele neatribuite sunt hașurate cu roșu.
- **Spațiu exterior:** o terasă sau o logie rămâne în afara conturului încălzit; pereții anvelopei o ocolesc.
- **Dublă înălțime:** pe un etaj superior, pensula *Dublă înălțime (gol)* deschide celulele spre încăperea de dedesubt (un gol în planșeu, cu balustradă în jur).

![Pasul Încăperi: programul ca paletă, livingul pe două celule, celulele neatribuite hașurate, cerințele verificate](shots/shell-rooms.webp)

**Pereții dintre încăperi.** Dai clic pe limita dintre două încăperi (sau dintre o încăpere și exterior): un meniu mic oferă **Perete**, **Deschis (fără perete)**, **Sticlă** (un perete cortină) și **Balustradă**. Ține <kbd>Shift</kbd> când dai clic ca alegerea să meargă pe toată limita dintre cele două încăperi. *Perete* e peretele pe care îl deduce Lapin: de anvelopă pe contur, structural pe o axă, de compartimentare în rest; ca să alegi tu tipul, deschizi *Tipul peretelui* în meniu. O limită cu alegere proprie e desenată în stilul ei, cu un punct la mijloc; limitele înclinate merg la fel.

![Meniul limitei la etaj: o bucată vitrată și, cu Shift, toată limita dintre două încăperi](shots/shell-roles.webp)

![Pe un etaj tăiat de un cuțit oblic, o bucată a cuțitului vitrată](shots/shell-roles-cut.webp)

Odată ce o încăpere are celule, construirea îi pune ușile și ferestrele după funcție, ca la [compartimentare](space-layout.md). O scară din program se construiește ca scară.

## Verificări și Îmbunătățește

Sub pași, mereu la vedere, **verificările** spun ✓ sau ✗ după fiecare modificare: cerințele, spuse ca propoziții (*Bucătărie lângă Living*), aria țintă a fiecărei încăperi (utilă, cu 10 % toleranță), scara în același loc pe fiecare etaj, minimele orientative ale lui Lapin când o încăpere nu le atinge, aria neatribuită a etajului și, la o mansardă, ariile ei după înălțimea liberă.

- **Adaugă o cerință…** alege două încăperi și cum se leagă: lângă, deschis spre, departe de, are ușă spre, deasupra, sau dă spre un punct cardinal. × de lângă o cerință o șterge. La **Avansat**, cerințele sunt rândurile de text ale [compartimentării](space-layout.md#cerinte) (`kitchen ~ living`, `bed1 facade S`, `bath over bath`, o lățime, o arie).
- **Îmbunătățește** propune locuri mai bune pentru cuțitele libere și cele la o distanță de o axă, spre ariile țintă, lățimile și proporțiile încăperilor (un cuțit pe o axă, la o valoare din notebook și laturile amprentei rămân). Cuțitele care s-ar muta sunt listate și desenate punctat, cu verde; *Acceptă* le păstrează, *Renunță la el* le abandonează.

## Mansarde, acoperișuri și spații pe două niveluri

**Mansarda.** Când partea de sus a corpului e în pantă peste un etaj, **înălțimea liberă** a fiecărei celule se citește din corp, iar verificările numără aria etajului pe trei benzi: la 2,20 m sau mai mult, între 1,80 și 2,20 m, sub 1,80 m. Sunt valorile orientative ale lui Lapin, nu o normă: scrie alături limitele tale (săgeata le pune înapoi pe ale lui Lapin). **Aria utilă** a unei încăperi lasă deoparte banda joasă și numără banda din mijloc întreagă (regula orientativă a lui Lapin; ponderea fiecărei benzi o stabilești tu, de la 0 la 1). Ștampila, tabelele și cantitățile IFC (`NetFloorArea`, benzile în `Lapin_SpaceClearHeightQuantities`) citesc același număr. În Python: `.attic_counts(low=0, reduced=0.5)`.

![O mansardă sub un corp cu două ape: ariile după înălțimea liberă și celula de vest deschisă ca spațiu pe două niveluri](shots/shell-attic.webp)

## Aspect

**Acoperișul.** Aspect arată acoperișul propus de fețele înclinate ale corpului (într-o apă, în două ape sau în patru ape, cu panta lor medie); *Folosește acoperișul corpului* îl scrie în regulile anvelopei, iar casa îl primește pe ultimul etaj.

![Acoperișul propus de corp](shots/shell-roof.webp)

**Stilul.** Un **stil** e un set de reguli de construire cu un nume, păstrat în proiect: tipurile de pereți pe roluri, planșeul, ușile și ferestrele după funcție, scara, spațiile exterioare, acoperișul. Alegi unul pentru anvelopă sau apeși *Editează stilurile…* ca să le faci și să le schimbi.

![Dialogul Stiluri de compartimentare: numele unui stil și regulile lui](shots/shell-styles.webp)

Regulile se scriu ca la construirea dintr-un notebook (vezi [Scripturi Python](python.md)), de exemplu:

```json
{ "types": { "shell": 0.38, "partition": 0.10 }, "slab": 0.2, "roof": { "kind": "hipped", "pitch": 35 } }
```

Regulile proprii ale anvelopei au întâietate față de stilul ei, cheie cu cheie. O încăpere poate avea un stil al ei pe linia ei din program (`living = room Living 25 style=glazed-south`).

**Modern**, stilul lui Lapin (marcat *predefinit*), construiește aceleași încăperi ca o casă contemporană: acoperiș terasă cu atic de 0,60 m, blocuri ceramice de 380 mm cu tencuială deschisă la culoare, livingul vitrat de la pardoseală la tavan cu ferestre glisante panoramice spre sud, ferestre înalte și înguste la dormitoare și birouri, pereții exteriori ai unui spațiu pe două niveluri din sticlă, terasele cu balustrade de sticlă, ușa de intrare din stejar sub o copertină plată, tâmplărie antracit. Ca să-l schimbi, îl salvezi în *Editează stilurile…* (copia proiectului are întâietate) sau sub alt nume; într-un notebook, `casa.style("Modern")`. Dimensiunile și proporțiile sunt orientative.

![O casă construită din anvelopă în stilul Modern: acoperiș terasă cu atic, livingul vitrat spre grădină, spațiul pe două niveluri vitrat, balustrade de sticlă pe terasă](shots/shell-modern.webp)

## Într-un notebook

O **celulă de compartimentare** din notebook poate fi desenată dintr-o anvelopă. Prima ei linie o numește, iar celula conține doar ce adaugă: încăperile, celulele pe care le iau, cerințele și rolurile. Cuțitele rămân ale anvelopei.

```
shell: Shell 1
living  = room Living 50 "Living room"
kitchen = room Kitchen 25
assign L1 living: 1.A, 1.B
assign L1 kitchen: 2.A
need kitchen ~ living
```

`assign` numește un etaj (numele lui sau `L1`, `L2`… de la cel mai de jos etaj al anvelopei), o încăpere și celulele ei. Celula se desenează doar pentru citire; *Editează anvelopa* de lângă ea deschide modul de editare al anvelopei. Un cuțit la o valoare din notebook (`hall_w`) ia numărul din notebook la Run all. Construirea celulei scrie încăperile și cerințele ei în anvelopă și construiește anvelopa, cu aceleași ID-uri: anvelopa e legătura dintre proiect și notebook.

![Celula de compartimentare a unui notebook, desenată dintr-o anvelopă, cu încăperile date prin linii assign](shots/shell-notebook.webp)

În cod, `style("Brick house", roof={"pitch": 30})` dă un stil al proiectului cu o schimbare locală, iar `lapin.styles.save(name, rules)` scrie unul.

**Vezi cum o construiește scriptul.** Într-un notebook Python, `body.show("knives")` (sau `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) deschide anvelopa în fereastră așa cum o arată modul de editare, la pasul și etajul cerute, și o urmărește în continuare: fiecare modificare făcută de celulele următoare se desenează singură în plan, în 3D și în panou. Numele vechi ale pașilor deschid pașii noi: `body` deschide Formă, `knives` Încăperi cu Taie, `rooms` și `roles` Încăperi cu Atribuie, `style` și `roof` Aspect. Panoul spune *Urmărește scriptul*; <kbd>Esc</kbd> sau **Gata** iese și nu aplică nimic. Dacă modifici tu anvelopa cât timp e urmărită, modificările tale se păstrează și urmărirea se oprește până apeși Gata sau Renunță.

![Anvelopa urmărită cât timp un script o taie: cuțitul făcut de script, desenat singur](shots/shell-show.webp)

![Pasul Formă în 3D: felia corpului fiecărui etaj la cota de secționare a planului, cuțitele pe fiecare planșeu](shots/shell-show-3d.webp)

## Casa construită

Anvelopa construiește pereți pe amprente și pe cuțite (pe o axă un perete structural, în alt loc un perete despărțitor), un planșeu pe fiecare etaj și o încăpere pe celulă, prin aceeași construire ca [compartimentarea](space-layout.md). La reconstruire, fiecare element își păstrează ID-ul; dacă nu s-a schimbat nimic, nu se reconstruiește nimic.

![Construită: pereți pe amprentă și pe cuțite, o încăpere pe celulă](shots/shell-built.webp)

**Un singur grup, schimbat prin anvelopă.** Tot ce construiește anvelopa (pereți, planșee, încăperi, uși, ferestre, scări, acoperișuri, pardoseala și balustrada unei terase) e un singur grup, cu numele anvelopei, același la fiecare construire. Un clic pe oricare dintre ele selectează grupul; **dublu-clic** pe el (sau îl selectezi și apeși <kbd>Tab</kbd>, sau folosești din nou unealta) te readuce în modul de editare. Elementele lui se schimbă doar prin anvelopă: mutarea, redenumirea, schimbarea tipului sau ștergerea unuia dintre ele e refuzată cu un mesaj care spune unde să mergi (dublu-clic pe casă, sau Explodează). Clic dreapta → **Editează grupul** te lasă în continuare să le alegi una câte una ca să le citești proprietățile; fiecare știe pentru ce a fost construit: un perete, cuțitul sau latura lui; o încăpere, celulele ei. O copie a unuia dintre ele e un element simplu, al tău.

**Explodează.** Clic dreapta → **Explodează** (sau *Explodează* în proprietățile grupului) face din elementele lui elemente Lapin simple, fără nicio legătură cu anvelopa, într-un singur pas de anulare, după ce te întreabă. Anvelopa rămâne în proiect, neconstruită: construită din nou, face elemente noi într-un grup nou, așa că mută sau șterge întâi elementele explodate (ar sta acolo unde vin cele noi). Ștergerea anvelopei lasă elementele ei simple la fel. Exportul IFC scrie întotdeauna elementele anvelopei ca elemente simple: fără grup și fără nimic din anvelopă.

![Grupul anvelopei selectat: Editează anvelopa, Editează grupul și Explodează în proprietățile lui](shots/shell-group.webp)

**Proiecte mai vechi.** O anvelopă construită înainte de această regulă poate avea pereți mutați manual. Prima dată când îi deschizi modul de editare, ei sunt preluați așa cum sunt: un cuțit merge exact unde e peretele lui, o latură e împinsă până la peretele ei, iar un perete mutat de pe o axă, sau orice altceva ai schimbat manual, rămâne cum e. Nu se întreabă nimic, iar casa se construiește la fel.

## Ce nu există încă

- Îmbunătățește (Ajustează) pe o celulă de compartimentare desenată dintr-o anvelopă e refuzat: folosește Îmbunătățește în modul de editare al anvelopei sau `.adjust()`.
- Meniul limitei e doar în plan; în 3D limitele se desenează, dar nu se pot alege cu clic.
- În 3D o față se mută în banda etajului ei (sau, cu <kbd>Shift</kbd>, pe acest etaj și pe cele de deasupra); fețele mai multor etaje nu se trag deodată.

În Python, `lapin.shell.get("Shell 1")` citește amprentele, cuțitele și celulele pe etaje; `.knife("x", axis="B", offset=1.2)` adaugă un cuțit, `.inputs(hall_w=1.5)` dă valorile din notebook, `.room("living", "Living", 28)` și `.assign("Ground floor", ["1.A", "1.B"], "living")` dau celule unei încăperi, `.needs("kitchen ~ living")` stabilește cerințele, `.build()` o construiește, iar `lapin.layout_from_shell("Shell 1")` returnează textul compartimentării din care construiește anvelopa; vezi [Scripturi Python](python.md).
