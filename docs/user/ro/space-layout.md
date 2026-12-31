---
title: Compartimentare
order: 46
summary: Schițezi încăperile unei case pe axele structurii cu tăieturi, blocuri și o pensulă, le verifici după cerințele tale, le îndrepți spre ariile dorite, apoi construiești pereții, planșeele, încăperile, ușile, ferestrele, scara și acoperișul dintr-un singur pas.
---

O compartimentare e planul unei case înainte să existe vreun perete: axele structurii, încăperile pe care le vrei cu ariile lor țintă și conturul fiecărui etaj tăiat în încăperi. O desenezi aproximativ, ca din cuburi; Lapin citește cine cu cine se învecinează, o verifică după cerințele tale, o îndreaptă când îi ceri și o construiește. Compartimentarea se păstrează ca un text scurt, același în unealta din plan și într-o celulă de compartimentare a notebook-ului, așa că un model AI local îți poate scrie o primă variantă.

O găsești în două locuri:

- **Arhitectură → Compartimentare** (<kbd>SY</kbd>) într-o vedere în plan, ca să desenezi cu mouse-ul;
- o **celulă de compartimentare** în notebook-ul Python, unde același desen stă sub textul lui, lângă calcule și cod (vezi [Scripturi Python](python.md#celule-de-compartimentare)).

## Desenezi încăperile

**Arhitectură → Compartimentare** estompează planul și pune comenzile compartimentării în locul Proprietăților; **Gata** (sau <kbd>Esc</kbd>) o închide. **Compartimentare nouă** pornește de la trei travei pe două (axele A–D, 1–3), programul unei case mici și parterul ca o singură încăpere de tăiat. Fiecare gest e un pas pe care **Anulare** îl ia înapoi. **Șterge compartimentarea** scoate din proiect compartimentarea afișată, după ce te întreabă: ce a construit rămâne, pereți, plăci și încăperi de sine stătătoare, iar **Anulare** aduce compartimentarea înapoi.

![Unealta de compartimentare: o casă cu două niveluri pe axele ei, programul și cerințele alături](shots/space-layout-tool.webp)

- **Tăietură**: desenezi o linie peste o încăpere. Se prinde de cea mai apropiată axă sau de modulul de 10 cm și împarte încăperea; partea mai mică devine încăperea aleasă în program (alegi *Bucătărie*, apoi o tai din living) sau o încăpere nouă.
- **Aranjează**: tragi linia dintre două încăperi ca s-o muți (una crește, cealaltă scade, iar linia se oprește unde începe o a treia încăpere); tragi o încăpere peste alta de mărime apropiată ca să le schimbi între ele; un clic pe o încăpere o selectează.
- **Pictează** și **Șterge**: pătrate de 0,30–1,20 m adăugate încăperii selectate sau scoase din orice încăpere, pentru forme în L și în T.
- **Plasează**: butonul pătrat de lângă un rând din program îi pune blocul, dimensionat după aria țintă, pe celulele libere unde dai clic; laturile lui se prind de o axă sau de linia unei încăperi din apropiere. Așa pui o terasă lângă casă.
- **Blochează**: lacătul ține o încăpere pe loc: niciun gest n-o mută, nici Ajustează.
- **Etaje**: câte un tab pe etaj; **+ Nivel** adaugă unul deasupra, cu scara unde este și restul o singură încăpere de tăiat. Etajul de dedesubt se vede punctat, ca să suprapui băile și pereții. Scara e un singur bloc prin toate etajele: mutată pe unul, se mută pe toate.

![Etajul desenat peste fantoma parterului; terasa e un spațiu exterior](shots/space-layout-storeys.webp)

## Liniile și rolurile lor

Liniile dintre încăperi sunt liniile de referință ale pereților. Fiecare bucată de linie are un rol, pe care construirea îl face element:

| Rol | Cum se desenează | Ce devine |
|---|---|---|
| Perete de anvelopă | gros, negru | un perete exterior, cu izolația spre exterior |
| Structural | gros, gri | un perete interior portant |
| Compartimentare | subțire | un perete de compartimentare |
| Deschis | punctat | niciun perete: o linie de separare a încăperilor (bucătărie și living) |
| Vitrat | dublu, albastru | un perete cortină |
| Balustradă | cu liniuțe | o balustradă |

Implicit conturul clădirii (**silueta**) e anvelopă, o linie pe o axă e structurală, celelalte sunt compartimentări. **Linii** pictează excepțiile: alegi un rol, dai clic pe o linie (cu <kbd>Shift</kbd>, toată limita dintre cele două încăperi); *Din cod* îi redă rolul implicit.

## Cerințe

Sub program, **Cerințe** arată ce trebuie să îndeplinească planul, ✓ îndeplinit sau ✗ nu, cu motivul, după fiecare gest. Treci cu mouse-ul peste una ca să-i luminezi încăperile în desen.

![O cerință sub mouse: baia de sus deasupra dușului de jos](shots/space-layout-checks.webp)

Lista cuprinde rândurile `need` din textul compartimentării (o bucătărie deschisă spre living, un dormitor cu ușă spre hol, livingul spre sud, baia deasupra celei de dedesubt, o lățime minimă, un interval de arie: vezi [Scripturi Python](python.md#cerinte-ce-trebuie-sa-indeplineasca-compartimentarea)), aria țintă a fiecărei încăperi (îndeplinită la 10 %, socotită **utilă**, între pereți), scara în același loc pe fiecare etaj și, marcate *orientativ*, dimensiunile la care o încăpere nu ajunge după minimele aproximative ale lui Lapin: sunt doar avertismente, niciodată un normativ. Când compartimentarea are rânduri `brief` (le scrie promptul unui notebook: vezi [mai jos](#tema-verificata)), lista începe cu verificările temei, marcate *temă*.

## Ajustează

**Ajustează** îndreaptă un desen aproximativ. Mută liniile spre aria utilă țintă a fiecărei încăperi, păstrând cine cu cine se învecinează: pereții de pe axe rămân pe axele lor, celelalte linii merg pe pași de 10 cm, încăperile își păstrează o lățime minimă și o proporție potrivite și lățimea unei uși pe peretele spre hol, încăperile blocate rămân pe loc. Propunerea e desenată cu portocaliu punctat peste compartimentarea ta, liniile care se mută mai groase, cu ce nu s-a putut respecta și de ce. **Acceptă** o scrie în compartimentare; **Renunță la el** o lasă cum era.

Ajustează țintește și **cerințele** pe care mutarea liniilor le poate îndeplini: cei 0,90 m ai unei uși între două încăperi (`need wc door hall`), o lățime minimă (citită pe fiecare parte a unei încăperi în L, deci și un braț îngust se lărgește), un interval de arie, o proporție, o latură comună păstrată destul de lungă ca să poată fi folosită, o latură pe fațadă, o încăpere păstrată deasupra celei de dedesubt; și ținta fiecărei încăperi în 10 % și minimele orientative ale Lapin. Sub propunere spune câte cerințe nu sunt îndeplinite în desen și cu propunerea, pe care le rezolvă și, pentru fiecare pe care nu o poate îndeplini, de ce: **Necesită o altă tăietură** (două încăperi care nu ar trebui să se atingă, sau ar trebui și nu se ating, o încăpere fără latură pe fațada cerută: mutarea liniilor păstrează cine cu cine se învecinează, deci taie din nou sau mută un bloc), **Necesită alt rol pe o latură** (o linie `edge` i-l dă) sau **Ținută de celelalte cerințe**. O cerință îndeplinită în desen nu e niciodată încălcată de propunere.

![Propunerea lui Ajustează peste parter: linia dintre bucătărie și living mutată spre ariile lor țintă](shots/space-layout-adjust.webp)

## Construiește

**Construiește** face casa într-un singur pas de anulare:

- pereții după rol, cu axa pe liniile compartimentării și pereții exteriori cu fața spre afară;
- un planșeu pe fiecare etaj, pe conturul anvelopei, cu golul scării;
- încăperile între pereții lor, cu nume și funcțiuni;
- scara în blocul ei, de la etajul ei la următorul: dreaptă într-un bloc lung și îngust, cu podest în rest;
- ușile și ferestrele după funcțiunea fiecărei încăperi, ca [uși și ferestre ale încăperii](rooms.md#usi-si-ferestre-din-incapere): un dormitor o ușă spre hol și ferestre pe pereții exteriori până ajung la o optime din pardoseală, un living ferestre pe fațade, o baie o ușă îngustă și o fereastră mică sus, holul intrarea;
- spațiile exterioare (terasă, logie, balcon, pridvor) ca [spații exterioare](rooms.md#spatii-exterioare), cu pardoseala lor și un parapet sau o balustradă pe laturile deschise;
- acoperișul, ales lângă Construiește (*Fără acoperiș*, în patru ape, în două ape, într-o apă sau terasă), pe conturul ultimului etaj.

![Casa construită: pereți, planșee, încăperi, uși, ferestre, scara și terasa](shots/space-layout-built.webp)

Fiecare etaj al compartimentării se construiește pe un nivel al proiectului. Unul numit ca un nivel al proiectului (`U1`, `Etaj 2`) se construiește pe acela; celelalte urmează în ordinea compartimentării, în sus de la cel dinainte și în jos de la cel de după. Fără un asemenea nume, primul etaj se construiește la ±0.00. O linie `ground: P1` spune care etaj stă la ±0.00: cele scrise înaintea lui coboară în subsoluri (făcute sub el când proiectul nu le are), cele de după urcă. Nivelurile care lipsesc deasupra se fac în vârf.

Schimbi compartimentarea și **Construiești** din nou: casa se reface, iar elementele își păstrează ID-urile, așa că extrasele, etichetele și legăturile spre ele rămân. O ușă mutată sau întoarsă de mână rămâne unde ai pus-o.

![Aceeași casă în 3D, sub acoperișul în patru ape](shots/space-layout-3d.webp)

Proporțiile, înălțimile și alcătuirile folosite sunt orientative: verifică-le după normativul tău. Dintr-un notebook, construirea primește reguli (tipurile și grosimile pereților, ce ușă sau fereastră primește fiecare încăpere, latura intrării, forma scării, parapetul și panta terasei, panta și streașina acoperișului): vezi [Scripturi Python](python.md#celule-de-compartimentare).

## Rotit, oblic și curb

O casă nu trebuie să stea drept pe axele proiectului. O linie `frame:` așază grila planului: `frame: 60, 0, 23.5` îi pune originea la x = 60 m, y = 0 și o rotește cu 23,5° în sens trigonometric; `frame: ucs` urmează sistemul de coordonate al utilizatorului din proiect. Unealta de plan o desenează rotită, iar Construiește așază după ea fiecare perete, planșeu, încăpere, ușă și fereastră și scara. Fațadele (`need living facade S`) și ferestrele cerute pe o latură se socotesc tot față de nordul real.

Nici o încăpere nu trebuie să fie dreptunghi. Un **bloc poligonal** își înșiră colțurile, iar `arc` înaintea unui punct curbează latura prin el:

```
P + living: poly A,1  C,1  C,3  A+2,3  A,1+2      un colț teșit
P + tower:  poly C,1  arc C+2,2  C,3              un bovindou semicircular pe fațada de est
P - poly A,1  A+1.5,1  A,1+1.5                    un colț tăiat
```

Colțurile sunt poziții ca oriunde altundeva (o axă, metri, `B+1.20`), păstrate cum sunt scrise: un colț măsurat nu se aliniază la modul. Unde axele au ca nume numere, un număr dintr-o poziție este o axă (`2+3` este axa 2 plus axa 3), așa că scrieți metrii singuri (`12.04`) sau după o axă cu literă. Ariile încăperilor sunt exacte, și ale arcelor; laturile dintre încăperi își iau rolurile ca pe grilă (compartimentare, structural pe o axă, anvelopa spre exterior), iar liniile `edge` le schimbă. Construiește face pereți oblici și pereți curbi, planșee care urmează arcele și încăperile din ele. Un etaj cu blocuri poligonale se schimbă în text: gesturile desenului și Ajustează îl lasă cum este.

Cuvintele pentru funcții din program sunt în engleză (Bedroom, Bath, Circulation…). Dă-le pe ale tale cu linii `function`, citite oriunde stă o funcție, un id sau un cuvânt din temă:

```
function dormitor = Bedroom
function baie = Bath
function scara = stair
dorm1 = room dormitor 12
brief E: 2 dormitor, baie, scara
```

## Într-un notebook: de la temă la casă

Notebook-ul de exemplu `python/examples/house_p1e.py` merge tot drumul pentru un parter, un etaj și acoperiș (P+1E):

1. o celulă de **calcul** cu traveile axelor, înălțimea de nivel și grosimile pereților;
2. o celulă **prompt** cu tema; **Generează** îi cere unui model Ollama local o celulă de compartimentare și o celulă care o construiește (`gemma4:12b` a scris cele mai bune compartimentări în încercările noastre);
3. celula de **compartimentare**: programul, cerințele și arborele de tăieturi al fiecărui etaj, desenate sub ea cu aceleași unelte ca în plan;
4. **Ajustează**, în celulă sau în cod;
5. **construirea** cu regulile ei;
6. o celulă de **rezultat** cu ariile utile față de cele țintă, vitrarea fiecărei încăperi și cerințele, păstrată cu proiectul.

### Tema, verificată

Un model local mic poate scrie o compartimentare care se citește bine și totuși ignoră tema: dormitoarele la parter, fără scară, o încăpere luată din exemplul lui Lapin. De aceea, înainte să scrie compartimentarea, modelul rezumă tema în câteva rânduri `brief`, câte unul pe nivel, iar Lapin verifică compartimentarea față de ele:

```
brief P: living, kitchen, bath, hall, stair
brief E: 2 bedroom, bath, hall, stair, terrace
```

Un element este un număr (când sunt mai multe), funcțiunea încăperii (living, kitchen, dining, bedroom, bath, wc, hall, storage, office, technical, stair, terrace…, în engleză, ca în restul textului) și, când tema o dă, o arie în m². Unde tema spune un număr limpede (P+1E, casă parter, trei dormitoare, *three bedrooms*), Lapin corectează rezumatul după el și adaugă scara și un hol pe fiecare nivel al unei case cu mai multe. Rândurile stau în capul celulei de compartimentare, unde le citești și le modifici ca pe orice alt rând.

Lista de cerințe începe apoi cu verificările temei, marcate *temă*: nivelurile, fiecare încăpere cerută pe nivelul ei (și aria ei utilă la 15 % când tema o dă), nimic pe un nivel în plus față de ce cere tema (holurile nu se socotesc) și scara pe fiecare nivel. Treci cu mouse-ul peste una ca să-i luminezi încăperile. Când compartimentarea modelului nu le îndeplinește, Lapin îl mai întreabă o dată, spunându-i ce a cerut tema și ce are compartimentarea („the brief asks for 2 bedroom on E; the layout has none there; on P: bed1, bed2”), și păstrează răspunsul care ratează mai puține. Modelele mici tot mai ratează unele: corectează arborii de tăieturi de mână sau scrie dedesubt un prompt care cere repararea verificărilor neîndeplinite.

![Celula de compartimentare a exemplului: parterul desenat sub textul lui, cerințele îndeplinite](shots/space-layout-cell.webp)

Schimbi o axă sau o grosime în calcul, **Rulează tot**, iar casa urmează, cu aceleași ID-uri.

![Celula de rezultat: arii utile față de cele țintă, vitrare, cerințe](shots/space-layout-result.webp)
