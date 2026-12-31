---
title: Anvelopă
order: 46.5
summary: Modelezi o singură dată corpul clădirii, pe etaje, dintr-o piesă parametrică, în trei pași (Formă, Încăperi, Aspect), îl împarți în încăperi cu linii care își păstrează referințele, le denumești cu un clic, alegi pereții dintre ele și îl vezi construit pe loc în pereți, planșee și încăperi, cu aceleași ID-uri de fiecare dată.
---

**Anvelopa** e corpul clădirii înainte de încăperi: câte o amprentă pe etaj, tăiată dintr-o piesă parametrică la înălțimea de secționare a planului fiecărui etaj. Rămâne doar în proiect și nu se scrie niciodată în IFC; pereții, planșeele și încăperile pe care le construiește sunt elemente obișnuite și se exportă ca de obicei.

Modul de editare are trei pași: **Formă** (corpul pe etaje), **Încăperi** (împarți, denumești și unești încăperi, pereții dintre ele) și **Aspect** (stilul și acoperișul), cu verificările mereu la vedere sub ei; casa se construiește pe loc cât editezi.

## Pornești o anvelopă

**Arhitectură → Încăpere → Anvelopă** (<kbd>AV</kbd>). Prima dată, Lapin face o anvelopă peste axele proiectului (de la prima la ultima axă pe fiecare direcție; 12 × 9 m dacă nu există axe) și o deschide în **modul de editare**.

Corpul e o piesă parametrică cu *Lățime* și *Adâncime*, de la parter până în partea de sus a celui mai înalt etaj. Înălțimea lui o dă proiectul: adaugi un etaj sau faci unul mai înalt ori mai scund, iar anvelopa îl urmează. Nimic nu se copiază.

## Modul de editare

Modul de editare funcționează ca în Blender: editezi modelul abstract (schema), iar casa îl urmează.

- Planul se estompează, iar peste el se desenează amprenta anvelopei pe etajul ales, cu etajul de dedesubt ca fantomă punctată. În panglică apare o filă proprie, **Anvelopă**: cei trei pași, *Revino la „Ca dedesubt”*, *Model construit*, **Gata** și **Renunță**.
- **Trei pași:** **Formă** (corpul pe etaje), **Încăperi** (împarți etajele în încăperi, le denumești, alegi pereții dintre ele) și **Aspect** (stilul și acoperișul). Sub ei, mereu la vedere, **verificările**.
- **Casa urmează pe loc.** La o clipă după fiecare modificare, casa se construiește din nou din schemă, cu aceleași ID-uri. **Ce a construit anvelopa e ascuns** cât editezi; **Model construit → Estompează construitul** îl arată estompat în spatele schemei, urmând fiecare modificare.
- **Gata** (în panglică sau pe bara de deasupra planului, ori <kbd>Tab</kbd>, <kbd>Esc</kbd>) iese din modul de editare și păstrează tot ce ai schimbat ca **un singur pas de anulare**. **Renunță** pune casa înapoi cum era, cu aceleași ID-uri. În modul de editare, <kbd>Ctrl</kbd>+<kbd>Z</kbd> și <kbd>Ctrl</kbd>+<kbd>Y</kbd> merg înapoi și înainte prin modificările tale.

## Formă

**Muți o latură:** tragi de o latură a amprentei. Se prinde de axe, altfel la 10 cm. Sau dai clic pe latură și scrii cu cât o muți (pozitiv înseamnă în afară). Mutarea se aplică doar etajului acela; ține <kbd>Shift</kbd> când tragi sau apasă *Și cele de deasupra* ca să se aplice și etajelor de deasupra.

**Muți o parte dintr-o latură:** dai <kbd>Alt</kbd>-clic pe latură unde vrei s-o împarți (pe o axă, altfel la 10 cm), o mai împarți o dată și tragi de partea dintre cele două puncte: se mută doar partea aceea, un decroș în amprentă. *Toată latura* revine la latura întreagă.

![Latura de sud împărțită de două ori și partea din mijloc împinsă înăuntru cu 1,50 m: un decroș la parter](shots/shell-step.webp)

**Ca dedesubt:** un etaj fără modificări proprii le preia pe cele ale etajului de dedesubt (o iconiță de legătură pe fila lui). *Revino la „Ca dedesubt”* îi redă unui etaj legătura. Unde un etaj e retras, acoperișul rămas dedesubt apare cu verde, ca **terasă**; unde iese peste etajul de dedesubt, cu roșu, ca **consolă**.

**Adaugă etaj deasupra** (în panou și în grupul *Nivel* al filei Anvelopă) face un etaj nou peste cel mai de sus al anvelopei, la fel de înalt, și îi copiază planul: conturul, ca dedesubt (rămâne legat: o latură mutată jos cu *Și cele de deasupra* îl mută și pe el), liniile cu referințele lor (la o axă, o distanță, un lacăt), încăperile ca încăperi proprii pe aceleași zone (aceeași funcțiune, același nume și aceeași suprafață țintă; id-urile lor se termină în `_2`, `_3`…, locul etajului), pereții aleși între ele și **scara**, care urcă mai departe: casa se construiește cu o scară de la etajul de dedesubt, cu sosirea în holul copiat. Numește noile încăperi cum vrei; o linie mutată pe un etaj se mută doar acolo. Spațiile pe două niveluri și cerințele nu se copiază. Etajul primește numele după cel de dedesubt: *Etaj 1* peste *Parter*, *Etaj 3* peste *Etaj 2*, *First floor* peste *Ground floor*, *Level 4* peste *Level 3*; un nume fără un asemenea tipar primește numele pe care îl dă *Nivel nou deasupra* din navigatorul proiectului (*Level N*). Pasul Încăperi arată încăperile etajului afișat și pe cele încă nepictate, așa că fiecare nume apare o singură dată. **Renunță** îl elimină odată cu restul; **Gata** îl păstrează în același pas de anulare. *Elimină etajul de sus* îl elimină pe cel adăugat în această sesiune.

![Adaugă etaj deasupra: parterul copiat pe un etaj nou, cu holul, încăperile și scara care urcă mai departe](shots/shell-add-storey.webp)

**Distanțe exacte:** o latură selectată își arată **cotele temporare** până la cea mai apropiată axă sau linie de fiecare parte. Dai clic pe o valoare și scrii distanța: latura se mută exact acolo.

**Parametri:** scrii o nouă *Lățime* sau *Adâncime*; modificările tale urmează. **Editează corpul…** deschide corpul în **editorul de piese** din Studio (schița, constrângerile, pașii și parametrii lui). Un corp ținut în anvelopă devine întâi o piesă a proiectului (*Shell 1 body*), într-un singur pas de anulare; *Termină piesa* te aduce înapoi în anvelopă, citită din nou din piesă.

![Corpul anvelopei în editorul de piese: schița complet constrânsă, parametrii ei](shots/shell-body-part.webp)

**În 3D** corpul e desenat pe etaje, translucid, liniile încăperilor ca planuri verticale, iar etajul pe care îl editezi mai luminos. În *Formă* vezi și **corpul însuși înainte de a fi tăiat**, gri-albastru, cu felia fiecărui etaj în roșu la tăietura planului, unde e citită amprenta; un acoperiș în pantă al corpului e desenat întreg.

![Pasul Formă în 3D: un corp cu acoperiș în două ape, întreg, cu feliile etajelor înăuntru, la tăieturile planurilor](shots/shell-source-3d.webp)

Tragi de o față a fațadei în 3D: se mută pe normala ei, doar în banda etajului ei, cu prinderile din plan (<kbd>Shift</kbd> când dai drumul: acest etaj și toate cele de deasupra). <kbd>Alt</kbd>-clic pe o față o împarte ca în plan, iar o parte se trage singură.

![Fața de nord a parterului împărțită de două ori în 3D și partea din mijloc trasă singură în afară](shots/shell-hand-3d.webp)

![Fața de sud a etajului de sus trasă în afară cu 1,50 m în 3D: etajul evidențiat, consola lui spusă în panou](shots/shell-3d.webp)

## Încăperi

Etajul se vede ca **încăperi**: zone colorate cu numele lor, aria lor pe etajul acesta și aria țintă cu ✓ sau ✗. O zonă care nu e încă a unei încăperi e hașurată cu roșu și scrie *fără nume*.

- **Împarți o încăpere:** desenezi o linie peste ea. Lângă o axă linia ia axa; în alt loc e liberă, pe modulul de 10 cm. Un capăt care se oprește pe altă linie face un **T**, așa că o linie trasă de la un perete la altul împarte doar încăperea aceea. Un gest la mai mult de 15° față de ambele axe trasează o linie **oblică**; o fațadă înclinată dă zone poligonale, care merg ca celelalte.
- **Denumești o zonă:** dai clic pe ea. Se deschide acolo o casetă mică: **funcțiunea** (sau *Scară*, *Spațiu exterior*), un **nume** și o **arie țintă**; *Denumește* face încăperea. Pe o zonă cu nume, aceeași casetă îi schimbă încăperea, *Fără nume* o eliberează, iar lista de sub ea dă zona altei încăperi. Pe un etaj superior, *Dublă înălțime (gol)* deschide zona spre încăperea de dedesubt (un gol în planșeu, cu balustradă în jur).
- **Unești zone:** tragi dintr-o zonă în alta: devin o singură încăpere, fără perete între ele (două zone fac un L). Două zone fără nume unite deschid caseta pentru amândouă. Cât tragi, Lapin arată ce se va întâmpla: ambele zone se luminează cu **Unește zonele** când tragerea a pornit din interiorul unei zone și ajunge bine în interiorul alteia (chiar lângă o linie), iar o linie se trasează când a pornit de pe o linie sau din afara conturului.
- **Muți o linie:** dai clic pe ea ca s-o selectezi, apoi o tragi: se prinde de axe, altfel de 10 cm (pe o axă păstrează axa și își schimbă distanța). <kbd>Alt</kbd> cât tragi o desprinde; lăsată pe o axă, se leagă de ea. *Șterge linia* (în panou sau în meniul limitei) o scoate.
- **Distanțe exacte:** o linie selectată își arată **cotele temporare**, ca în Revit: până la cea mai apropiată axă, linie sau fațadă de fiecare parte, alese pentru tine. Dai clic pe o valoare și o scrii: linia se mută exact acolo, fără rotunjire. **Lacătul** de pe o cotă păstrează distanța aceea definitiv: linia urmează de acum axa, linia sau fațada aceea (*1.50 de linia holului*, *0.90 de fața de nord*), așa că dacă o muți pe aceea, se mută și linia. O linie ținută de o fațadă urmează fațada fiecărui etaj, și acolo unde un etaj de sus e retras. Un clic pe un lacăt închis eliberează linia acolo unde stă. O buclă (două linii care se urmează una pe alta) e refuzată și numită. Dacă ștergi o linie pe care o urmează altele, ele rămân pe loc, măsurate de la ce urma ea.

![Linia băii scrisă la 1.37 de linia holului, cu lacătul închis: de acum urmează linia holului](shots/shell-dims.webp)

![O linie trasă de la o linie până la fațadă: se oprește acolo, un T](shots/shell-split.webp)

![Caseta de nume peste o zonă: funcțiunea, numele și aria țintă, și încăperile cărora le poate fi dată](shots/shell-name-box.webp)

![Încăperi denumite și unite: livingul pe două zone, fiecare încăpere cu aria și ținta ei, o zonă încă fără nume hașurată, cerințele verificate](shots/shell-rooms.webp)

**Pereții dintre încăperi.** Un clic pe linia dintre două încăperi (sau dintre o încăpere și exterior) deschide un meniu mic: **Perete**, **Deschis (fără perete)**, **Sticlă** (un perete cortină) și **Balustradă**. Ține <kbd>Shift</kbd> ca alegerea să meargă pe toată limita dintre cele două încăperi. *Perete* e peretele pe care îl deduce Lapin: de anvelopă pe contur, structural pe o axă, de compartimentare în rest; *Tipul peretelui* din meniu îl alegi tu. O limită cu alegere proprie e desenată în stilul ei, cu un punct la mijloc.

![Meniul limitei la etaj: o bucată vitrată și, cu Shift, toată limita dintre două încăperi](shots/shell-roles.webp)

![Pe un etaj împărțit de o linie oblică, o bucată a ei vitrată](shots/shell-roles-cut.webp)

![O fațadă estică înclinată, o linie peste x și o linie oblică care se oprește la ea: trei zone](shots/shell-cut.webp)

![Capătul unei linii oblice lăsat pe axa de la x 6, apoi corpul ei mutat cu jumătate de metru](shots/shell-diagonal.webp)

![Construit: peretele înclinat, peretele despărțitor oblic și o încăpere pe zonă](shots/shell-cut-built.webp)

Un **spațiu exterior** (o terasă, o logie) rămâne în afara conturului încălzit; pereții anvelopei îl ocolesc. Panoul arată programul: fiecare încăpere cu culoarea ei și aria ei pe etajul acesta față de aria țintă.

**Avansat.** Dedesubt, liniile sunt **cuțite** (tăieturi verticale prin corp), iar zonele sunt făcute din **celule**. *Arată celulele și liniile* scrie pe fiecare celulă ID-ul ei (`2.A`: ce mărginește colțul de sud-vest, cum îl numesc liniile `assign` din notebook) și listează cuțitele cu referințele lor: o axă (`B`), o axă și o distanță (`B + 1.20`, urmează axa), o valoare din notebook (`B + hall_w`, Run all îl mută) sau liber (`5.40`). Referința, distanța sau poziția, etajele și capetele unui cuțit selectat se pot scrie acolo; un cuțit ținut de un lacăt se citește `k1 + 1.50` sau `N face − 0.90`. O poziție dată de un lacăt rămâne exactă, chiar în afara modulului de 10 cm, iar verificările o listează ca informație. Tot acolo sunt *Axele grilei taie fiecare etaj* (axele taie singure fiecare etaj), *Cuțite noi pe fiecare etaj* și *Adaugă o încăpere în program* (o încăpere încă fără arie).

![O linie la o distanță față de axa 2: cota până la axa ei se vede sub plan](shots/shell-knife-offset.webp)

![Arată celulele și liniile: ID-urile celulelor și lista cuțitelor cu referințele lor](shots/shell-knives.webp)

Odată ce o încăpere are celule, construirea îi pune ușile și ferestrele după funcție, ca la [compartimentare](space-layout.md). O scară din program se construiește ca scară.

## Verificări și Îmbunătățește

Sub pași, mereu la vedere, **verificările** spun ✓ sau ✗ după fiecare modificare: cerințele, spuse ca propoziții (*Bucătărie lângă Living*), aria țintă a fiecărei încăperi (utilă, cu 10 % toleranță), scara în același loc pe fiecare etaj, minimele orientative ale lui Lapin când o încăpere nu le atinge, zonele etajului încă fără nume și, la o mansardă, ariile ei după înălțimea liberă.

- **Adaugă o cerință…** alege două încăperi și cum se leagă: lângă, deschis spre, departe de, are ușă spre, deasupra, sau dă spre un punct cardinal. × de lângă o cerință o șterge. La **Avansat**, cerințele sunt rândurile de text ale [compartimentării](space-layout.md#cerinte) (`kitchen ~ living`, `bed1 facade S`, `bath over bath`, o lățime, o arie).
- **Îmbunătățește** propune locuri mai bune pentru liniile desenate libere și cele la o distanță de o axă, spre ariile țintă, lățimile și proporțiile încăperilor (o linie pe o axă, la o valoare din notebook și laturile amprentei rămân). Liniile care s-ar muta sunt listate și desenate punctat, cu verde; *Acceptă* le păstrează, *Renunță la el* le abandonează.

## Mansarde, acoperișuri și spații pe două niveluri

**Mansarda.** Când partea de sus a corpului e în pantă peste un etaj, **înălțimea liberă** a fiecărei celule se citește din corp, iar verificările numără aria etajului pe trei benzi: la 2,20 m sau mai mult, între 1,80 și 2,20 m, sub 1,80 m. Sunt valorile orientative ale lui Lapin, nu o normă: scrie alături limitele tale (săgeata le pune înapoi pe ale lui Lapin). **Aria utilă** a unei încăperi lasă deoparte banda joasă și numără banda din mijloc întreagă (regula orientativă a lui Lapin; ponderea fiecărei benzi o stabilești tu, de la 0 la 1). Ștampila, tabelele și cantitățile IFC (`NetFloorArea`, benzile în `Lapin_SpaceClearHeightQuantities`) citesc același număr. În Python: `.attic_counts(low=0, reduced=0.5)`.

![O mansardă sub un corp cu două ape: ariile după înălțimea liberă și zona de vest deschisă ca spațiu pe două niveluri](shots/shell-attic.webp)

## Aspect

**Acoperișul.** Aspect arată acoperișul propus de fețele înclinate ale corpului (într-o apă, în două ape sau în patru ape, cu panta lor medie); *Folosește acoperișul corpului* îl scrie în regulile anvelopei, iar casa îl primește pe ultimul etaj.

![Acoperișul propus de corp](shots/shell-roof.webp)

**Stilul.** Stilurile sunt **carduri**, fiecare cu o imagine desenată din regulile lui: **Modern**, **Traditional** (blocuri ceramice tencuite, acoperiș în două ape, tâmplărie albă), **Brick** (cărămidă aparentă, acoperiș în patru ape, tâmplărie maro închis) și cele proprii ale proiectului; *Valorile implicite Lapin* construiește fără stil. Dai clic pe un card și casa se construiește în el. Sub cardul ales, trei câmpuri: **Grosimea pereților** (pereții exteriori; un perete cu straturi și le păstrează, miezul ia diferența), **Acoperiș** (plat cu aticul, în două ape, în patru ape, fără) și **Culoarea tâmplăriei** (ferestrele și ușile exterioare). Dacă schimbi unul, se salvează copia proprie a proiectului pentru acel stil, care are întâietate față de cea din Lapin. Valorile livrate cu Lapin sunt orientative.

![Pasul Aspect: stilurile ca carduri, Traditional ales, cu cele trei câmpuri ale lui](shots/shell-style-cards.webp)

**Avansat → Editează stilurile…** arată și schimbă regulile unui stil în întregime: tipurile de pereți pe roluri, planșeul, ușile și ferestrele după funcție, scara, spațiile exterioare, acoperișul.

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

Referințele și cotele liniilor sunt și în Python: `body.knife("x", ref="k1", offset=1.5)` (1.50 de altă linie), `body.knife("y", ref="face:N", offset=-0.9)` (0.90 înăuntrul fețelor de nord ale fiecărui etaj), `body.dims("k2", "Parter")` (cotele temporare ca date), `body.set_dim("k2", to="k1", value=1.37)`, `body.lock("k2", to="k1")` și `body.unlock("k2")`.

**Vezi cum o construiește scriptul.** Într-un notebook Python, `body.show("knives")` (sau `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) deschide anvelopa în fereastră așa cum o arată modul de editare, la pasul și etajul cerute, și o urmărește în continuare: fiecare modificare făcută de celulele următoare se desenează singură în plan, în 3D și în panou. Numele vechi ale pașilor deschid pașii noi: `body` deschide Formă, `knives` Încăperi cu celulele și liniile la vedere, `rooms` și `roles` Încăperi, `style` și `roof` Aspect. Panoul spune *Urmărește scriptul*; <kbd>Esc</kbd> sau **Gata** iese și nu aplică nimic. Dacă modifici tu anvelopa cât timp e urmărită, modificările tale se păstrează și urmărirea se oprește până apeși Gata sau Renunță.

![Anvelopa urmărită cât timp un script o taie: cuțitul făcut de script, desenat singur](shots/shell-show.webp)

![Pasul Formă în 3D: felia corpului fiecărui etaj la cota de secționare a planului, cuțitele pe fiecare planșeu](shots/shell-show-3d.webp)

## Casa construită

Anvelopa construiește pereți pe amprente și pe cuțite (pe o axă un perete structural, în alt loc un perete despărțitor), un planșeu pe fiecare etaj și o încăpere pe celulă, prin aceeași construire ca [compartimentarea](space-layout.md). La reconstruire, fiecare element își păstrează ID-ul; dacă nu s-a schimbat nimic, nu se reconstruiește nimic.

![Construită: pereți pe amprentă și pe cuțite, o încăpere pe celulă](shots/shell-built.webp)

**Un singur grup, schimbat prin anvelopă.** Tot ce construiește anvelopa (pereți, planșee, încăperi, uși, ferestre, scări, acoperișuri, pardoseala și balustrada unei terase) e un singur grup, cu numele anvelopei, același la fiecare construire. Un clic pe oricare dintre ele selectează grupul; **dublu-clic** pe el (sau îl selectezi și apeși <kbd>Tab</kbd>, sau folosești din nou unealta) te readuce în modul de editare. Elementele lui se schimbă doar prin anvelopă: mutarea, redenumirea, schimbarea tipului sau ștergerea unuia dintre ele e refuzată cu un mesaj care spune unde să mergi (dublu-clic pe casă, sau Explodează). Clic dreapta → **Editează grupul** te lasă în continuare să le alegi una câte una ca să le citești proprietățile; fiecare știe pentru ce a fost construit: un perete, cuțitul sau latura lui; o încăpere, celulele ei. O copie a unuia dintre ele e un element simplu, al tău.

**Explodează.** Clic dreapta → **Explodează** (sau *Explodează* în proprietățile grupului) face din elementele lui elemente Lapin simple, fără nicio legătură cu anvelopa, într-un singur pas de anulare, după ce te întreabă. Anvelopa rămâne în proiect, neconstruită: construită din nou, face elemente noi într-un grup nou, așa că mută sau șterge întâi elementele explodate (ar sta acolo unde vin cele noi). **Șterge anvelopa, păstrează ce a construit** (clic dreapta pe grup, sau în proprietățile lui) le face pe amândouă deodată, după ce te întreabă: anvelopa pleacă, iar elementele ei rămân elemente simple, scoase din grupul ei; **Anulare** aduce anvelopa înapoi. Exportul IFC scrie întotdeauna elementele anvelopei ca elemente simple: fără grup și fără nimic din anvelopă.

![Grupul anvelopei selectat: Editează anvelopa, Editează grupul și Explodează în proprietățile lui](shots/shell-group.webp)

**Proiecte mai vechi.** O anvelopă construită înainte de această regulă poate avea pereți mutați manual. Prima dată când îi deschizi modul de editare, ei sunt preluați așa cum sunt: un cuțit merge exact unde e peretele lui, o latură e împinsă până la peretele ei, iar un perete mutat de pe o axă, sau orice altceva ai schimbat manual, rămâne cum e. Nu se întreabă nimic, iar casa se construiește la fel.

## Ce nu există încă

- Îmbunătățește (Ajustează) pe o celulă de compartimentare desenată dintr-o anvelopă e refuzat: folosește Îmbunătățește în modul de editare al anvelopei sau `.adjust()`.
- Meniul limitei e doar în plan; în 3D limitele se desenează, dar nu se pot alege cu clic.
- În 3D o față se mută în banda etajului ei (sau, cu <kbd>Shift</kbd>, pe acest etaj și pe cele de deasupra); fețele mai multor etaje nu se trag deodată.

În Python, `lapin.shell.get("Shell 1")` citește amprentele, cuțitele și celulele pe etaje; `.knife("x", axis="B", offset=1.2)` adaugă un cuțit, `.inputs(hall_w=1.5)` dă valorile din notebook, `.room("living", "Living", 28)` și `.assign("Ground floor", ["1.A", "1.B"], "living")` dau celule unei încăperi, `.needs("kitchen ~ living")` stabilește cerințele, `.build()` o construiește, iar `lapin.layout_from_shell("Shell 1")` returnează textul compartimentării din care construiește anvelopa; vezi [Scripturi Python](python.md).
