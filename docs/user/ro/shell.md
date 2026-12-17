---
title: Anvelopă
order: 46.5
summary: Modelezi o singură dată corpul clădirii, pe etaje, dintr-o piesă parametrică, îl tai în celule cu cuțite care își păstrează referințele (o axă, o distanță față de axă, o valoare din notebook) și îl construiești în pereți, planșee și încăperi cu aceleași ID-uri de fiecare dată.
---

**Anvelopa** e corpul clădirii înainte de încăperi: câte o amprentă pe etaj, tăiată dintr-o piesă parametrică la înălțimea de secționare a planului fiecărui etaj. Rămâne doar în proiect și nu se scrie niciodată în IFC; pereții, planșeele și încăperile pe care le construiește sunt elemente obișnuite și se exportă ca de obicei.

Ce merge acum: corpul, etajele lui, retragerile, decroșurile și consolele, cuțitele care taie fiecare etaj în celule, încăperile făcute din celule, rolurile limitelor, cerințele și verificările, Ajustează pe cuțite, stilurile, corpul în 3D, schița corpului în editorul de piese, celulele de compartimentare ale notebook-ului desenate dintr-o anvelopă și construirea a tot.

## Pornești o anvelopă

**Arhitectură → Încăpere → Anvelopă** (<kbd>AV</kbd>). Prima dată, Lapin face o anvelopă peste axele proiectului (de la prima la ultima axă pe fiecare direcție; 12 × 9 m dacă nu există axe) și o deschide în **modul de editare**.

Corpul e o piesă parametrică cu *Lățime* și *Adâncime*, de la parter până în partea de sus a celui mai înalt etaj. Înălțimea lui o dă proiectul: adaugi un etaj sau faci unul mai înalt ori mai scund, iar anvelopa îl urmează. Nimic nu se copiază.

## Modul de editare

Modul de editare funcționează ca în Blender: editezi modelul abstract, iar modelul se schimbă doar când ieși.

- Planul se estompează, iar peste el se desenează amprenta anvelopei pe etajul ales, cu etajul de dedesubt ca fantomă punctată.
- În panglică apare o filă proprie, **Anvelopă**, cât timp e deschis modul de editare. Are pașii, *Revino la „Ca dedesubt”*, *Model construit*, *Construiește*, *Aplică* și *Renunță*.
- **Ce a construit anvelopa e ascuns** în plan, secțiuni și 3D cât editezi, ca să se vadă doar schema (corp, celule, cuțite, încăperi), peste restul modelului estompat ca până acum. Nu se șterge și nu se salvează nimic, iar la ieșirea din modul de editare totul revine. **Model construit → Estompează construitul** îl arată estompat în spatele schemei; **Ascunde construitul** îl ascunde din nou. Alegerea se ține pe durata sesiunii.
- Panoul din dreapta arată pașii (Corp, Cuțite, Încăperi, Roluri, Ajustare, Stil, Construire, Acoperiș), filele etajelor, aria amprentei și parametrii piesei.
- *Revino la „Ca dedesubt”* din panglică e activ doar pe un etaj cu modificări proprii și se actualizează imediat după fiecare modificare.

**Muți o latură:** tragi de o latură a amprentei. Se prinde de axe, altfel la 10 cm. Poți și să dai clic pe latură și să scrii cu cât o muți (pozitiv înseamnă în afară). Mutarea se aplică doar etajului acela; ține apăsat <kbd>Shift</kbd> când tragi sau apasă *Și cele de deasupra* ca să se aplice și tuturor etajelor de deasupra.

**Muți o parte dintr-o latură:** dai <kbd>Alt</kbd>-clic pe latură unde vrei s-o împarți; punctul se prinde de o axă, altfel la 10 cm, și e marcat peste latură. O mai împarți o dată și tragi de partea dintre cele două puncte: se mută doar partea aceea, iar amprenta capătă un decroș. O parte de la un colț are nevoie de o singură împărțire. Clic pe o parte ca s-o alegi, apoi scrii cu cât o muți, ca pentru o latură întreagă; *Toată latura* revine la latura întreagă.

![Latura de sud împărțită de două ori și partea din mijloc împinsă înăuntru cu 1,50 m: un decroș la parter](shots/shell-step.webp)

**Ca dedesubt:** un etaj fără modificări proprii le preia pe cele ale etajului de dedesubt (o iconiță de legătură pe fila lui). Când modifici un etaj, cel de deasupra rămâne cum era. *Revino la „Ca dedesubt”* îi redă unui etaj legătura.

**Terase și console:** unde un etaj e retras, acoperișul rămas dedesubt apare cu verde, ca terasă; unde iese peste etajul de dedesubt, apare cu roșu, ca consolă, pentru structură.

**Parametri:** scrii o nouă *Lățime* sau *Adâncime*. Modificările tale urmează, fiindcă fiecare își amintește încotro e orientată latura ei.

**Editează corpul…** deschide corpul în **editorul de piese** din Studio: schița cu constrângerile ei, pașii și parametrii, ca la orice piesă. Un corp ținut în anvelopă (cum e al unei anvelope noi) devine întâi o piesă a proiectului, numită după anvelopă (*Shell 1 body*), într-un singur pas de anulare împreună cu ce schimbaseși; de atunci anvelopa citește piesa aceea. Editezi schița, adaugi un pas (o împingere/tragere, o operație booleană), schimbi o valoare implicită, apoi *Termină piesa*: revii în modul de editare al anvelopei, citită din nou din piesă. Piesa apare printre piesele proiectului, deci poate fi exportată sau folosită din nou.

![Corpul anvelopei în editorul de piese: schița complet constrânsă, parametrii ei](shots/shell-body-part.webp)

## Corpul în 3D

Deschide vederea 3D cât timp e deschis modul de editare: corpul e desenat pe etaje, translucid, conturat la nivelul fiecărui etaj, unde e tăiat, cuțitele ca planuri verticale, iar etajul pe care îl editezi mai luminos. Ce a construit anvelopa e ascuns, ca în plan (sau estompat, cu *Model construit → Estompează construitul*).

Tot în pasul *Corp* vezi și **corpul însuși, înainte de a fi tăiat**: piesa așa cum e construită, gri-albastru, translucidă, cu muchiile ei, iar înăuntru felia fiecărui etaj, în roșu, la tăietura planului, unde e citită amprenta. Un acoperiș înclinat al corpului (în două ape sau în patru ape) e desenat întreg, deasupra tăieturilor. Urmează orice schimbare: o valoare din panou, schița piesei editată în editorul de piese, înălțimea unui etaj care mută vârful, sau editările unui script cât timp e arătat.

![Pasul Corp în 3D: un corp cu acoperiș în două ape, întreg, cu feliile etajelor înăuntru, la tăieturile planurilor](shots/shell-source-3d.webp)

În pasul *Corp*, tragi de o față a fațadei: se mută pe normala ei, doar în banda etajului ei, cu prinderile din plan (axe, altfel 10 cm), iar etajul de deasupra rămâne cum era. Ține <kbd>Shift</kbd> când dai drumul ca s-o muți pe acest etaj și pe toate cele de deasupra. Un clic pe o față alege etajul și latura ei în panou.

<kbd>Alt</kbd>+clic pe o față o împarte unde ai dat clic, ca în plan (pe o axă din apropiere, altfel pe modulul de 10 cm): o linie verticală subțire arată împărțirea. Tragi de o parte și se mută doar partea aceea, făcând un decroș în fațadă; împărțirile sunt cele din plan, așa că poți împărți într-o vedere și trage în cealaltă.

![Fața de nord a parterului împărțită de două ori în 3D și partea din mijloc trasă singură în afară](shots/shell-hand-3d.webp)

![Fața de sud a etajului de sus trasă în afară cu 1,50 m în 3D: etajul evidențiat, consola lui spusă în panou](shots/shell-3d.webp)

## Cuțite

Un **cuțit** e o tăietură verticală prin corp, desenată în plan ca o linie. Cuțitele taie amprenta fiecărui etaj în **celule**, iar fiecare celulă devine o încăpere cu pereți pe cuțite. Alegi **Cuțite** în pașii panoului sau în fila *Anvelopă*.

- **Axele grilei taie singure fiecare etaj.** Ele sunt structura, desenată o singură dată. Un etaj peste o grilă de două travee pe două pornește cu patru celule. Debifează *Axele grilei taie fiecare etaj* ca să lucrezi fără ele.
- **Desenezi un cuțit:** tragi o linie peste amprentă. Lângă o axă, cuțitul se așază pe axă și o păstrează; în alt loc e liber, pe modulul de 10 cm. Un capăt care se oprește pe alt cuțit face un **T**: cuțitul merge doar până la acel cuțit, ca un perete despărțitor care se oprește la coridor. Altfel merge peste toată amprenta.
- **Pe ce etaje:** un cuțit nou taie etajul pe care îl editezi. Bifează *Cuțite noi pe fiecare etaj*, sau apasă *Fiecare etaj* pe un cuțit selectat, ca să taie toate etajele.
- **Referința lui:** fiecare cuțit își amintește de la ce e măsurat, niciodată o coordonată izolată:

| Referință | Arătată ca | Când se mută referința |
|---|---|---|
| O axă | B | cuțitul rămâne pe axă |
| O axă și o distanță față de axă | B + 1.20 | urmează axa și păstrează distanța |
| O valoare din notebook | B + hall_w | Run all din notebook îl mută |
| Liber | 5.40 | rămâne unde e; Ajustează îl poate muta |

![Un cuțit la o distanță față de axa 2: cota până la axa lui se vede sub plan](shots/shell-knife-offset.webp)

- **Selectezi și muți:** dai clic pe un cuțit ca să-l selectezi. Cota lui până la axă se vede sub plan, iar panoul arată referința, distanța față de axă, etajele și capetele lui. Tragi cuțitul selectat ca să-l muți: un cuțit pe o axă păstrează axa și își schimbă distanța; unul liber se mută pe modulul de 10 cm. Ține apăsat <kbd>Alt</kbd> când tragi ca să-l desprinzi de axă; lasă-l pe o axă ca să-l legi de ea. Un gest care începe pe un cuțit neselectat desenează de acolo un cuțit nou.
- **Îl scrii:** în panou, alegi axa (sau *Liber (pe modul)*), scrii distanța față de axă sau poziția, ori numești o **valoare din notebook** (`hall_w`). Până rulează notebook-ul, scrie lângă ea numărul valorii.
- **Celule:** fiecare celulă are ID-ul și aria. ID-ul numește ce mărginește colțul ei de sud-vest, de exemplu `2.A` (la est de axa 2, la nord de axa A) sau `k1.k2`. Rămâne la fel cât timp cuțitele se mută fără să se încrucișeze.

![Cuțitele taie parterul în șapte celule: axele, un cuțit la o distanță față de axa 2 și un T care se oprește la el](shots/shell-knives.webp)

**Ajustează** propune locuri mai bune pentru cuțite, spre ariile țintă, lățimile și proporțiile încăperilor, ca [Ajustează din compartimentare](space-layout.md). Se mută doar cuțitele libere și cele cu distanță față de axă. Un cuțit pe o axă, un cuțit la o valoare din notebook și laturile amprentei rămân unde sunt. Cuțitele care s-ar muta sunt listate cu locul unde merg și desenate punctat, cu verde. *Acceptă* le păstrează în schiță, iar *Renunță la el* le abandonează.

## Fațade înclinate și cuțite oblice

O amprentă cu o latură înclinată (o fațadă în unghi) se taie în **celule poligonale**: fiecare celulă ia forma pe care i-o dau fațada și cuțitele. Un gest desenat la mai mult de 15° față de ambele axe trasează un **cuțit oblic** prin cele două capete ale lui, pe modulul de 10 cm; un capăt pe alt cuțit se oprește acolo, ca un T. Un etaj cu un cuțit oblic se taie tot în poligoane.

![O fațadă estică înclinată, un cuțit peste x și un cuțit oblic care se oprește la el: trei celule tăiate](shots/shell-cut.webp)

**Muți un cuțit oblic:** îl selectezi, apoi tragi de unul din capete (mânerele rotunde) sau de corpul lui. Capetele rămân pe modulul de 10 cm; un capăt lăsat pe alt cuțit trece pe linia lui și se oprește acolo, un T. Tras de corp, se mută ambele capete împreună.

![Capătul unui cuțit oblic lăsat pe axa de la x 6, apoi corpul lui mutat cu jumătate de metru](shots/shell-diagonal.webp)

Celulele tăiate primesc încăperi, cerințe și stiluri ca celelalte. Anvelopa le construiește singură și le dă tot ce primesc etajele pe grilă:

- un perete pe fiecare latură a amprentei (și pe cea înclinată) unde înăuntru e o încăpere, un perete unde se întâlnesc două încăperi (pe o axă unul structural, altfel un perete despărțitor), un perete de anvelopă între o încăpere și un spațiu exterior, o balustradă în jurul unui spațiu pe două niveluri;
- planșeul până la fața exterioară a miezului pereților de anvelopă, cu un gol peste fiecare spațiu pe două niveluri și peste scara care urcă de dedesubt;
- ușile și ferestrele încăperilor după funcțiune sau cum cer regulile ori un stil (`toward` spre o încăpere sau pe o fațadă, `facade`: o latură înclinată privește în direcția cea mai apropiată de ea);
- scara până la etajul de deasupra, așezată în celula ei;
- spațiile exterioare cu pardoseala și marginile lor (un atic sau o balustradă pe laturile deschise) și terasele lăsate de o retragere, când regulile le construiesc;
- **Ajustează**: cuțitele libere și cele la o distanță de o axă se mută pe modulul de 10 cm spre ariile țintă ale încăperilor (niciodată mai departe decât limita lui Ajustează); un cuțit oblic rămâne prin cele două puncte ale lui.

![Construit: peretele înclinat, peretele despărțitor oblic și o încăpere pe celulă](shots/shell-cut-built.webp)

## Încăperi

Alege **Încăperi** ca să dai celulele încăperilor dorite. Panoul arată **programul** ca o paletă: fiecare încăpere cu culoarea ei, aria ei pe etajul acesta și aria țintă.

- **Adaugi o încăpere:** alegi *Încăpere* și funcția ei (Living, Dormitor, Baie…), *Scară* sau *Spațiu exterior*, scrii o arie țintă dacă ai una și apeși *Adaugă*. Încăperea nouă devine pensula.
- **Îi dai celule:** dai clic pe o celulă sau tragi peste mai multe. Celulele aceleiași încăperi formează o singură încăpere, fără perete între ele, așa că două celule fac un L. Un clic pe o celulă pe care încăperea o are deja o eliberează. *Radieră (neatribuit)* eliberează fiecare celulă pe care o pictezi.
- **Celulele neatribuite** sunt hașurate cu roșu și listate sub paletă, cu aria lor. Verificările o spun și ele (*27.0 m² neatribuit la Parter*). La construire, fiecare rămâne o încăpere separată, așa că amprenta rămâne întreagă.
- **Spațiu exterior:** o celulă dată unui spațiu exterior (o terasă, o logie) rămâne în afara conturului încălzit. Pereții anvelopei o ocolesc.
- **Cerințe:** scrii cerințele, câte una pe rând, ca în [compartimentare](space-layout.md#cerinte): `kitchen ~ living`, `bed1 facade S`, `bath over bath`. Verificările de sub ele arată ✓ sau ✗ după fiecare modificare, cu țintele și minimele orientative ale lui Lapin.

![Pasul Încăperi: programul ca paletă, livingul pe două celule, celulele neatribuite hașurate, cerințele verificate](shots/shell-rooms.webp)

Odată ce o încăpere are celule, construirea îi pune ușile și ferestrele după funcție, prin configuratorul de încăperi, ca la compartimentare. O scară din program se construiește ca scară.

## Roluri

Pasul **Roluri** e [pensula de segmente a compartimentării](space-layout.md) pe anvelopă. Limitele sunt desenate cu stilurile de linie ale rolurilor lor din plan: linie groasă pentru anvelopă, gri pentru structural, subțire pentru un perete despărțitor, punctată pentru deschis (fără perete), albastră și dublă pentru vitrat, cu liniuțe pentru o balustradă. Implicit, conturul anvelopei e perete de anvelopă, o linie pe o axă e structurală, iar celelalte sunt despărțitoare.

- Alegi un rol: *Perete de anvelopă*, *Structural*, *Partiție*, *Deschis (fără perete)*, *Vitrate* sau *Balustradă*, apoi dai clic pe o limită: bucata aceea îl primește.
- Ține <kbd>Shift</kbd> ca să-l dai întregii limite dintre cele două încăperi (sau celule) de o parte și de alta.
- *Din cod* ia înapoi rolul propriu al unei bucăți. O bucată cu rol propriu are un punct la mijloc.

Rolurile se păstrează în anvelopă și se construiesc: o limită vitrată devine perete cortină, o balustradă devine balustradă, una deschisă o linie de separare a încăperilor.

Pe un etaj tăiat de o latură înclinată sau de un cuțit oblic pensula merge la fel, și de-a lungul liniilor înclinate: dai clic pe o bucată a fațadei înclinate sau a unui cuțit oblic și bucata aceea primește rolul (o bucată vitrată dintr-o fațadă înclinată se construiește ca perete cortină între doi pereți înclinați).

![Pe un etaj tăiat de un cuțit oblic, o bucată a cuțitului vitrată](shots/shell-roles-cut.webp)

![Pasul Roluri: o bucată vitrată și, cu Shift, toată limita dintre două încăperi deschisă](shots/shell-roles.webp)

## Mansarde, acoperișuri și spații pe două niveluri

**Mansarda.** Când partea de sus a corpului este în pantă peste un etaj (un corp modelat cu două ape, în patru ape sau într-o apă), **înălțimea liberă** a fiecărei celule se citește din corp: cea mai mică și cea mai mare se arată pe celulă, iar pasul Încăperi numără aria etajului pe benzi: la 2,20 m sau mai mult, între 1,80 și 2,20 m și sub 1,80 m. Sunt valorile indicative ale lui Lapin, nu o normă: scrie alături limitele tale (săgeata le pune înapoi pe ale lui Lapin). Verificările spun și ele cele trei arii. Ariile sunt exacte: fiecare celulă e tăiată de fețele corpului și de liniile pe care fiecare față ajunge la cele două limite.

**Ce numără aria unei încăperi.** O încăpere construită sub un acoperiș în pantă lasă banda de sub limita de jos în afara **ariei utile** (regula indicativă a lui Lapin: banda joasă contează 0, banda dintre limite în întregime). Ștampila, tabelul, aria utilă și cantitățile IFC (`NetFloorArea`, cu cele trei benzi și aria lăsată deoparte în setul propriu `Lapin_SpaceClearHeightQuantities`) citesc același număr. În pasul Încăperi, fiecare încăpere din program de pe un etaj de mansardă își arată cele trei benzi și cât numără aria ei utilă, iar etajul spune cât numără încăperile lui în total. Sub limite, **ponderea cu care contează fiecare bandă** o stabilești tu (de la 0 la 1: sub limita de jos, între limite); panoul spune dacă e regula indicativă a lui Lapin sau a ta, iar săgeata o pune înapoi pe a lui Lapin. Verifică regula locală. În Python: `.attic_counts(low=0, reduced=0.5)`.

O încăpere desenată manual pe un etaj de mansardă, sub corp, se măsoară sub același acoperiș în pantă: aria utilă, ștampila și cantitățile ei numără pe aceleași benzi și după aceeași regulă.

![O mansardă sub un corp cu două ape: ariile după înălțimea liberă și celula de vest deschisă ca spațiu pe două niveluri](shots/shell-attic.webp)

**Acoperișul.** Pasul **Acoperiș** arată acoperișul propus de fețele înclinate ale corpului: într-o apă când ele privesc într-o singură parte, în două ape pentru două, în patru ape pentru mai multe, cu panta lor medie. *Folosește acoperișul corpului* îl scrie în regulile anvelopei, iar Construiește îl face pe ultimul etaj prin unealta de acoperiș. Un stil sau regulile pot cere altul.

![Acoperișul propus de corp](shots/shell-roof.webp)

**Spațiul pe două niveluri.** În pasul Încăperi al unui etaj superior, pensula *Dublă înălțime (gol)* deschide celulele spre încăperea de dedesubt: planșeul etajului primește un gol peste ele, cu o balustradă spre încăperile vecine. Pictează din nou aceleași celule ca să le închizi.

## Stiluri

Un **stil** e un set de reguli de construire cu un nume, păstrat în proiect: tipurile de pereți pe roluri, planșeul, ușile și ferestrele după funcție, scara, spațiile exterioare, acoperișul. Alegi **Stil** în pași, alegi unul pentru anvelopă sau apeși *Editează stilurile…* ca să le faci și să le schimbi.

![Dialogul Stiluri de compartimentare: numele unui stil și regulile lui](shots/shell-styles.webp)

Regulile se scriu ca la construirea dintr-un notebook (vezi [Scripturi Python](python.md)), de exemplu:

```json
{ "types": { "shell": 0.38, "partition": 0.10 }, "slab": 0.2, "roof": { "kind": "hipped", "pitch": 35 } }
```

Regulile proprii ale anvelopei au prioritate față de stilul ei, cheie cu cheie. Dacă schimbi un stil, fiecare anvelopă care îl folosește devine depășită: aplicarea o construiește din nou. O încăpere poate avea un stil al ei pe linia ei din program (`living = room Living 25 style=glazed-south`): ia ușile și ferestrele acelui stil.

### Stilul Modern

Lapin aduce un stil al lui, **Modern**, în lista stilurilor proiectului (marcat *predefinit*). Îl alegi pentru anvelopă și aceleași încăperi se construiesc ca o casă contemporană:

- **acoperiș terasă cu atic**: pereții exteriori ai ultimului etaj urcă 0,60 m peste acoperiș;
- pereți din blocuri ceramice de 380 mm cu **tencuială deschisă la culoare**;
- livingul vitrat **de la pardoseală la tavan**, cu ferestre glisante panoramice pe latura de sud (altfel pe prima dintre vest, est, nord pe care o are), bucătăria cu o fereastră lată deasupra blatului, dormitoarele și birourile cu **ferestre înalte și înguste** cu un ochi fix jos, ca parapet, băile cu o fereastră îngustă sus;
- pereții exteriori ai unui spațiu pe două niveluri din **sticlă**, cu un perete deasupra sticlei care duce aticul;
- terasele lăsate de etaj se construiesc, cu **balustrade de sticlă**, la fel balustradele din jurul spațiului pe două niveluri;
- ușa de intrare de 1,20 × 2,40 cu foaie de stejar, sub o **copertină** plată; tâmplărie antracit.

![O casă construită din anvelopă în stilul Modern: acoperiș terasă cu atic, livingul vitrat spre grădină, spațiul pe două niveluri vitrat, balustrade de sticlă pe terasă](shots/shell-modern.webp)

Regulile lui se văd în *Editează stilurile…*: ca să le schimbi, îl salvezi acolo (devine copia proiectului, cu același nume, care are întâietate față de cel predefinit) sau îl salvezi sub alt nume. Într-un notebook, `casa.style("Modern")` sau o variantă: `lapin.styles.save("Modern, al meu", lapin.styles("Modern", roof={"parapet": 0.9}))`. Dimensiunile și proporțiile sunt orientative.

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

**Vezi cum o construiește scriptul.** Într-un notebook Python, `body.show("knives")` (sau `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) deschide anvelopa în fereastră așa cum o arată modul de editare, la pasul și etajul cerute, și o urmărește în continuare: fiecare modificare făcută de celulele următoare (o latură împinsă, un cuțit, celule date încăperilor) se desenează singură în plan, în 3D și în panou, iar scriptul merge mai departe. În 3D, pasul **Corp** arată felia corpului fiecărui etaj la cota de secționare a planului, acolo unde i se citește amprenta, iar fiecare pas arată cuțitele pe fiecare planșeu, ca să vezi celulele. Panoul spune *Urmărește scriptul*. <kbd>Esc</kbd> sau **Gata** iese și nu aplică nimic. Dacă modifici tu anvelopa cât timp e urmărită, modificările tale se păstrează și urmărirea se oprește până le aplici sau renunți la ele.

![Anvelopa urmărită cât timp un script o taie: cuțitul făcut de script, desenat singur](shots/shell-show.webp)

![Pasul Corp în 3D: felia corpului fiecărui etaj la cota de secționare a planului, cuțitele pe fiecare planșeu](shots/shell-show-3d.webp)

## Aplici, construiești, renunți

- **Aplică**, **Gata**, <kbd>Tab</kbd> sau <kbd>Esc</kbd> ies din modul de editare și aplică ce ai schimbat într-un **singur pas de anulare**. Anvelopa construiește pereți pe amprente și pe cuțite (pe o axă un perete structural, în alt loc un perete despărțitor), un planșeu pe fiecare etaj și o încăpere pe celulă, prin aceeași construire ca [compartimentarea](space-layout.md). La reconstruire, fiecare element își păstrează ID-ul. Dacă nu s-a schimbat nimic de la ultima construire, nu se reconstruiește nimic.
- **Construiește** aplică și construiește acum și rămâne în modul de editare.
- **Renunță** iese fără să aplice nimic.

![Construită: pereți pe amprentă și pe cuțite, o încăpere pe celulă](shots/shell-built.webp)

**Un singur grup.** Tot ce construiește anvelopa (pereți, planșee, încăperi, uși, ferestre, scări, acoperișuri, pardoseala și balustrada unei terase) e un singur grup, cu numele anvelopei, și rămâne același grup la fiecare construire. Un clic pe oricare dintre ele selectează grupul; **dublu-clic** pe el (sau îl selectezi și apeși <kbd>Tab</kbd>, sau folosești din nou unealta) te readuce în modul de editare. Ca să alegi elementele una câte una, clic dreapta → **Editează grupul** (sau din proprietățile grupului); fiecare element știe pentru ce a fost construit: un perete, cuțitul sau latura lui; o încăpere, celulele ei.

Grupul e al anvelopei: elementele lui nu pot fi puse în alt grup, scoase din el pe rând sau făcute componentă, nimic altceva nu intră în el și nu se mută ca întreg (îl așază anvelopa: muți corpul în modul de editare). O copie a unui element al lui e un element simplu, al tău.

**Explodează.** Clic dreapta → **Explodează** (sau *Explodează* în proprietățile grupului) face din elementele lui elemente Lapin simple, fără nicio legătură cu anvelopa, într-un singur pas de anulare, după ce te întreabă. Anvelopa rămâne în proiect, neconstruită: construită din nou, face elemente noi într-un grup nou, așa că mută sau șterge întâi elementele explodate (ar sta acolo unde vin cele noi). Ștergerea anvelopei lasă elementele ei simple la fel. Exportul IFC scrie întotdeauna elementele anvelopei ca elemente simple: fără grup și fără nimic din anvelopă.

![Grupul anvelopei selectat: Editează anvelopa, Editează grupul și Explodează în proprietățile lui](shots/shell-group.webp)

**Modificate manual:** dacă editezi un element construit de anvelopă (redenumești un perete, îi schimbi tipul), următoarea construire întreabă mai întâi, ca la celulele unui notebook:

- *Înlocuiește (construiește-le din nou)* le construiește din nou din anvelopă, cu același ID; modificarea ta se pierde.
- *Le păstrez pe ale mele (așa cum sunt)* le lasă cum sunt, iar orice construire de după nu le mai atinge.
- <kbd>Esc</kbd> oprește: nu se aplică nimic.

![Un perete modificat manual: anvelopa întreabă înainte să-l construiască din nou](shots/shell-conflict.webp)

**Mutate manual:** un perete construit de anvelopă pe un cuțit și doar mutat (fără altă schimbare) se întoarce în anvelopă în loc să întrebe:

- un perete pe un cuțit liber mută cuțitul (pe modulul de 10 cm, dacă nu-l păstrezi exact: mai jos);
- un perete pe un cuțit la o distanță de o axă schimbă distanța (`B + 1.20` devine `B + 1.70`);
- un perete pe un cuțit oblic mută cele două puncte ale cuțitului;
- un perete pe latura amprentei împinge latura, doar pe etajul acela: toată latura când ai mutat tot peretele, altfel doar bucata de-a lungul căreia mergea peretele mutat (un decroș);
- un perete pe o axă întreabă: *Mută axa* (axa grilei se mută și tot ce stă pe ea odată cu ea) sau *Păstrează peretele* unde l-ai pus.

Întrebarea vine într-o singură casetă când aplici sau construiești: câte un rând pentru fiecare axă cu un perete mutat pe ea, *Înlocuiește* / *Le păstrez pe ale mele* pentru orice altceva schimbat manual, iar deasupra lor lista pereților care își vor urma singuri cuțitele sau își vor împinge laturile, ca să vezi ce se schimbă înainte să se schimbe.

![Construire după ce ai mutat pereți manual: peretele de pe axa B întreabă, cuțitul care urmează singur e în listă](shots/shell-hand-axis.webp)

**Exact sau pe modul.** Când peretele unui cuțit liber a fost mutat cu o distanță care nu e un număr întreg de 10 cm, ești întrebat dacă îl rotunjești (*Rotunjește la 10 cm*, implicit) sau păstrezi cuțitul *Exact unde sunt pereții*, la milimetru. Un cuțit păstrat exact e marcat așa (*Exact (nu pe modulul de 10 cm)* în pasul Cuțite, unde poți debifa ca să-l pui înapoi pe modul), iar mutările următoare îl păstrează exact fără să mai întrebe.

![Modul de editare deschis după ce un perete a fost mutat cu 0,37 m: cuțitul păstrat exact sau rotunjit](shots/shell-hand-exact.webp)

**Modul de editare** deschis după ce ai mutat pereți preia mutările în modelul abstract imediat, așa că cuțitele și laturile pe care le vezi sunt acolo unde sunt pereții. O celulă de compartimentare dintr-un notebook desenată din anvelopă preia mutările la fel când o construiești, în loc să întrebe.

Pereții doar lungiți sau scurtați pe linia lor, lângă el, se construiesc din nou odată cu el. Un perete pe un cuțit la o valoare din notebook, un perete pe o latură înclinată sau un perete schimbat altfel întreabă în continuare *Înlocuiește* / *Le păstrez pe ale mele*.

## Ce nu există încă

- Ajustează pe o celulă de compartimentare desenată dintr-o anvelopă e refuzat: ajustezi cuțitele anvelopei în modul ei de editare sau cu `.adjust()`.
- În 3D o față se mută în banda etajului ei (sau, cu <kbd>Shift</kbd>, pe acest etaj și pe cele de deasupra); fețele mai multor etaje nu se trag deodată.

În Python, `lapin.shell.get("Shell 1")` citește amprentele, cuțitele și celulele pe etaje; `.knife("x", axis="B", offset=1.2)` adaugă un cuțit, `.inputs(hall_w=1.5)` dă valorile din notebook, `.room("living", "Living", 28)` și `.assign("Ground floor", ["1.A", "1.B"], "living")` dau celule unei încăperi, `.needs("kitchen ~ living")` stabilește cerințele, `.build(on_conflict="keep")` răspunde la întrebare, iar `lapin.layout_from_shell("Shell 1")` returnează textul compartimentării din care construiește anvelopa; vezi [Scripturi Python](python.md).
