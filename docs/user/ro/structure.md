---
title: Structură
order: 50
summary: Stâlpi, grinzi și fundații, tipurile lor și cum se îmbină.
---

Tabul **Structură** are cadrele și fundațiile.

![Tabul Structură](shots/ribbon-structure.webp)

## Cadre

- **Stâlp** (<kbd>CL</kbd>): un clic unde stă. Un stâlp urcă până la **Sus**, ca un perete: **Etajul de deasupra** (implicit: partea de sus a nivelului lui, de unde începe nivelul de deasupra), un etaj al proiectului sau **Înălțime neconectată** (o înălțime proprie). **Decalaj la bază** din bara uneltei fixează, înainte de plasare, unde stă baza stâlpilor față de nivelul lor: 0 îi așază pe nivel, o valoare negativă îi coboară (într-o fundație, de pildă); e același câmp ca **Decalaj la bază** din Proprietăți, folosește unitățile proiectului și se păstrează pe acest calculator. Alături, **Sus: ca tipul** (etajul de deasupra, dacă tipul stâlpului nu are o înălțime proprie), **Sus: etajul de deasupra**, un etaj al proiectului sau **Sus: înălțime neconectată** cu **Înălțimea** lui; și **Decalaj la partea de sus**, unde stă capul față de acel nivel: 0 îl ține pe nivel, o valoare negativă îl coboară, oricare ar fi decalajul bazei. La un stâlp care merge la un nivel, înălțimea urmează acel nivel când se schimbă etajele ([Niveluri](levels.md)). Aceleași câmpuri sunt în Proprietăți (**Dimensiuni**: **Sus**, **Decalaj la partea de sus** și **Înălțime (proprie)** când e neconectat); alegerea **Înălțime neconectată** păstrează înălțimea pe care o avea stâlpul, iar o **Înălțime (proprie)** scrisă la un stâlp care merge la un nivel îl desprinde la acea înălțime. Un cap la sau sub bază e refuzat, cu numele stâlpului. Un cap legat de o placă, un acoperiș sau o grindă îl urmează în continuare. Stâlpii din proiectele salvate înainte își păstrează înălțimile.
- **Proprietățile uneltei** (fila care se deschide odată cu unealta): cât timp **Stâlp** sau **Grindă** e pornită, arată ce primește următorul element: **Tipul** lui (cel implicit al proiectului sau unul din tipurile lui, cu **Editează tipurile…** alături), **Decalaj la bază**, **Sus** și **Decalaj la partea de sus** la stâlp, **Decalaj la partea de sus**, **Sus la capăt** și **Pantă** la grindă. Sunt aceleași câmpuri ca în bara liniei de comandă, deci o schimbare dintr-una se vede în cealaltă.
- **Grindă** (<kbd>BM</kbd>): un clic la fiecare capăt; cu **Arc** în bara liniei de comandă (**Linie** / **Arc**), dai clic pe cele două capete, apoi pe un punct prin care trece arcul. **Grindă curbă** (<kbd>BC</kbd>) pornește unealta Grindă deja pe **Arc**. **Decalaj sus** din bara uneltei fixează, înainte de plasare, unde stă fața de sus a grinzilor față de partea de sus a nivelului lor (de unde începe nivelul de deasupra): 0 o pune acolo, o valoare negativă o coboară; e același câmp ca **Decalaj sus** din Proprietăți, folosește unitățile proiectului și se păstrează pe acest calculator.
  O grindă atârnă de nivelul de deasupra: fața ei de sus e la partea de sus a nivelului ei (**Cota superioară** a nivelului, unde începe nivelul de deasupra). **Proprietăți → Amplasare → Decalaj sus (de la nivelul de deasupra)** o mută de acolo: 0 îi ține fața de sus pe nivelul de deasupra, −50 o coboară cu 50 mm; **Cota superioară** arată unde e fața ei de sus față de ±0,00 și o poți scrie pe aceea. Dacă o grindă nu e unde te aștepți, verifică întâi înălțimile nivelurilor ([Niveluri](levels.md)).
- **Stâlpi pe axe** pune câte un stâlp la fiecare intersecție a axelor. Axele le desenezi cu **Adnotări → Axă** (<kbd>GR</kbd>).

![Sus (un etaj al proiectului) și Decalajul la partea de sus ale unui stâlp în Proprietăți, cu baza la 0,5 m sub nivel](shots/structure-column-top-offset-properties.webp)

![Decalaj la bază, Sus și Decalaj la partea de sus în bara uneltei Stâlp](shots/structure-column-top-offset-tool.webp)

**Schimbarea tipului și a mărimii unui stâlp sau a unei grinzi.** Selectează-l: **Proprietăți → Model (3D) → Structură** are **Tipul** lui (mai multe selectate se schimbă împreună) și materialul. Mărimea secțiunii ține de tip: **Tipuri de structură…** de lângă listă o schimbă pentru toate elementele tipului sau face un tip nou pentru acesta.

## Grinzi înclinate

O grindă poate fi înclinată: dă-i capătului o față de sus a lui. Grinzile înclinate de beton de sub căpriorii unui acoperiș, cadrul unei mansarde, grinda înclinată a unui portal se desenează cu aceeași unealtă **Grindă**, în plan.

- **În bara uneltei**: **Sus la capăt** e fața de sus a capătului grinzii (al doilea clic), măsurată ca **Decalaj sus**, de la partea de sus a nivelului ei; gol lasă grinda orizontală. Sau scrie-i **Panta**, în % sau ° (`25%`, `14°`): fața de sus a capătului se calculează pentru fiecare grindă desenată, urcând de la primul clic la al doilea (o pantă negativă coboară). Fixarea uneia o golește pe cealaltă; amândouă se păstrează pe acest calculator.
- **În Proprietăți** (selectează grinda: **Proprietăți → Model (3D) → Dimensiuni**): **Decalaj sus** e al începutului, **Decalaj sus (capăt)** al capătului, amândouă măsurate de la partea de sus a nivelului grinzii (la o grindă orizontală **Decalaj sus (capăt)** e gol: scrie o valoare ca s-o înclini, golește-l ca grinda să fie din nou orizontală); **Panta** arată panta calculată din cele două și din lungimea în plan și primește una nouă în % sau °: fiecare grindă selectată își ia fața de sus a capătului din propria lungime, într-un singur pas de anulare. **Linia de referință** spune ce linie a secțiunii dau cotele: **sus** (de obicei), **centru** sau **jos** (util când grinda stă pe un intrados înclinat).
- **Dintr-un script sau de la un agent AI** (Python, serverul MCP): `structure.addBeam` primește cotele capetelor în model ca `z1` și `z2` (sau `topOffset` și `topOffsetEnd` de la partea de sus a nivelului), iar `structure.setBeamEnds` le schimbă pe ale unei grinzi existente: `{"ids": [...], "z1": 3.0, "z2": 4.5}` fixează cotele în model ale începutului și capătului, doar una o păstrează pe cealaltă, într-un singur pas de anulare; `structure.setBeamSlope` primește o pantă (`0.25` înseamnă 25 %).
- **Secțiunea rămâne perpendiculară pe grindă**, cum e turnată o grindă înclinată: o grindă de 250 × 400 are 400 înălțime perpendicular pe pantă, deci e mai înaltă măsurată pe verticală (400 / cos α). Fețele laterale rămân verticale și **capetele sunt tăiate vertical**: două jumătăți care se întâlnesc la coamă se îmbină pe o față verticală, iar colțurile și îmbinările în T cu alte grinzi în plan merg ca la grinzile orizontale.
- **Stâlpi**: o grindă înclinată se oprește la fața unui stâlp pe care îl întâlnește la înălțimea ei de acolo, ca o grindă orizontală.
- **Cantitățile** iau **lungimea reală** pe pantă: o grindă de 6 m în plan care urcă 1,5 m are 6,185 m, iar volumul ei e secțiunea înmulțită cu lungimea aceasta.
- **IFC**: grinda e un IfcBeam cu axa în spațiu (o linie 3D prin cele două capete) și corpul profilului extrudat pe pantă și tăiat vertical la capete; fața de sus a capătului merge în setul `Lapin_Intent`, așa că Lapin o citește înapoi ca aceeași grindă înclinată.
- Încă nu: o grindă **curbă** nu poate fi înclinată (rămâne orizontală la înălțimea începutului, iar Proprietățile spun de ce), iar variația de înălțime a unei grinzi metalice nu se construiește pe o grindă înclinată (capetele metalice și găurile da). O grindă care urmează acoperișul când acesta se schimbă urmează.

![Două grinzi înclinate care se întâlnesc la coamă între doi stâlpi](shots/structure-sloped-beam-3d.webp)

![Panta unei grinzi înclinate în Proprietăți](shots/structure-sloped-beam-properties.webp)

![Sus la capăt și Panta în unealta Grindă](shots/structure-sloped-beam-tool.webp)

### Grinzi în secțiuni, fațade și 3D

- **Pe o secțiune, o fațadă sau un plan de referință** unealta **Grindă** desenează unde dai clic: cele două clicuri sunt capetele grinzii în model, la cotele lor, așa că grinda unui portal sau grinda înclinată a unei mansarde se desenează cum se vede. Grinda merge pe nivelul care îi ține capătul de jos (o față de sus aflată pe un nivel ține de nivelul de sub el). **Linie de referință** din bara uneltei spune ce linie a grinzii dau clicurile: **Sus**, **Centru** sau **Jos** (de pildă o desenezi după intrados, sub un tavan înclinat). Prinde-te de ce arată vederea: partea de sus a unui stâlp, capătul altei grinzi, fața de dedesubt a unui acoperiș.
- **În vederea 3D** un capăt prins de ceva aflat în afara nivelului (colțul de sus al unui stâlp, capătul unei grinzi, colțul unui acoperiș) ia cota aceea; un capăt dat cu clic pe nivel ia **Decalaj sus** sau **Sus la capăt** din bară, ca în plan.
- **Sub acoperiș**: bifează-l în bara uneltei și fiecare grindă pusă trece sub acoperișul de deasupra ei: ambele fețe de sus pe fața de dedesubt a acoperișului la capete (cea mai joasă pe lățimea grinzii, ca nicio muchie să nu iasă prin el), minus decalajul scris lângă. Pentru grinzi deja desenate, selectează-le și dă clic dreapta: **Pune sub acoperiș** face la fel, într-un singur pas de anulare (**…, cu un decalaj…** întreabă cât de jos); cu un acoperiș sau o placă selectate împreună cu ele, scrie **Pune sub acoperișul sau placa selectată**. Se face o singură dată: dacă acoperișul se schimbă apoi, grinda rămâne unde e.
- **Trage cotele capetelor**: selectează o grindă dreaptă și trage în sus sau în jos mânerul de la oricare capăt, în 3D sau într-o secțiune ori fațadă care o vede în lung; fiecare tragere e un pas de anulare.
- **Tăieturile capetelor**: în **Proprietăți**, **Tăietura la început** și **Tăietura la capăt** spun cum e tăiat capătul liber al unei grinzi înclinate: **vertical** (gol, obișnuit: o față verticală), **în echer** cu grinda sau **orizontal** (o față orizontală: grinda stă pe un reazem la cota aceea, sau sub o placă orizontală la partea ei de sus). Tăietura trece prin punctul capătului de pe linia de referință. Un capăt îmbinat păstrează tăietura îmbinării, iar un capăt oprit la fața unui stâlp se oprește acolo; un capăt orizontal pe o pantă atât de mică încât ar trece de punctul lui cu mai mult de jumătate din grindă e tăiat vertical, iar Proprietățile spun de ce. Cantitățile urmează: lungimea e axa centrală a grinzii între cele două fețe de capăt, deci volumul rămâne secțiunea înmulțită cu lungimea.
- **Convertește în…** pe o secțiune sau o fațadă (desenează liniile cu **Desen**, selectează-le, **Convertește în… → Grinzi**): fiecare bucată dreaptă devine o grindă între cele două capete ale ei, înclinată când au cote diferite; **Linia desenată** spune ce linie a grinzii sunt liniile, iar o bucată mai abruptă decât **Bucata cea mai abruptă făcută grindă** (60° implicit) rămâne cum e desenată.
- **Grinzi metalice**: o grindă înclinată cu profil metalic își ia capetele metalice (tăietură, prelungire, decupare) și găurile pe pantă.

![Cele două grinzi înclinate ale unui portal desenate pe o secțiune, una selectată cu mânerele cotelor capetelor](shots/structure-beam-in-section.webp)

![Linie de referință și Sub acoperiș în unealta Grindă](shots/structure-beam-tool-place.webp)

![Grinzi puse sub un acoperiș în 3D, una cu un capăt orizontal](shots/structure-beam-under-roof.webp)

![O grindă orizontală selectată: clicul dreapta oferă Pune sub acoperiș](shots/structure-beam-under-roof-menu.webp)

## Stâlpi înclinați

Un stâlp se poate înclina: cei doi stâlpi ai unui cadru portal înclinați spre grinda înclinată de deasupra lor, un stâlp oblic sub o copertină.

- **În bara uneltei Stâlp** (și în **Proprietățile uneltei**): **Înclinare** e cât se înclină stâlpul față de verticală, în grade (0 până la 60; gol pentru un stâlp vertical), iar **Spre** direcția în plan spre care se înclină, în grade față de axa x (0 est, 90 nord). Stâlpul se înclină din **punctul bazei**, punctul pe care dai clic: baza lui rămâne pe fundație. Cât timp îl așezi, planul îl arată cum va sta: tăietura lui la bază, tăietura la vârf mutată de înclinare și săgeata de înclinare între ele.
- **Vârful prin clic** în aceeași bară: unealta ia două clicuri, punctul bazei, apoi locul vârfului în plan; înclinarea și direcția ei se calculează din înălțimea stâlpului (a tipului, altfel a nivelului), iar planul arată stâlpul înclinat spre cursor înainte de al doilea clic.
- **În Proprietăți** (selectează stâlpul: **Proprietăți → Model (3D) → Dimensiuni**): **Înclinare**, **Înclinat spre**, **Tăietura la bază** și **Tăietura la vârf**. Mai mulți stâlpi selectați se schimbă împreună. **Înclinat spre** e absolut: rotirea secțiunii cu **Rotire** nu îi mută înclinarea; rotirea sau oglindirea stâlpului în model îi rotește înclinarea odată cu el.
- **Înălțimea lui rămâne verticală**: un stâlp de 3 m înclinat cu 10° merge tot de la nivelul lui la nivelul de deasupra; vârful lui stă la 3 · tg 10° = 0,529 m de punctul bazei, iar **lungimea lui reală** e 3 / cos 10° = 3,046 m.
- **Secțiunea lui rămâne în echer cu axa**, rotită în jurul ei de rotirea lui, ca la un stâlp turnat înclinat.
- **Capetele lui sunt orizontale** implicit (stă pe fundația izolată și sub placă); **Tăietura la bază** și **Tăietura la vârf** le pot face **în echer** cu axa. Un capăt **atașat** de o placă, un acoperiș sau o grindă îl urmează de-a lungul axei înclinate, ca la un stâlp vertical.
- **Grinzile** se opresc la fața unui stâlp înclinat, la înălțimea lor, ca la un stâlp vertical.
- **Dintr-un script sau de la un agent AI**: `structure.addColumn` primește `lean` și `leanToward`, sau punctul vârfului în plan `topX`, `topY` (calculate din înălțimea stâlpului), și `baseCut`, `topCut`.
- **Convertește în…** pe o secțiune sau o fațadă (desenează liniile cu **Desen**, selectează-le, **Convertește în… → Stâlpi**): fiecare bucată dreaptă mai abruptă de 45° devine un stâlp care stă pe capătul de jos, înalt cât urcă bucata, înclinat spre capătul de sus; o bucată aflată la cel mult **Bucăți verticale în limita a** (1° implicit) de verticală rămâne verticală, iar o bucată mai culcată e lăsată cum e desenată (fă-o grindă).
- **În plan** stâlpul e tăiat unde îl taie planul, iar simbolul lui arată o **săgeată de înclinare** de la punctul bazei spre vârf.
- **Cantitățile** iau lungimea reală; volumul e secțiunea ori acea lungime. **IFC**: un IfcColumn a cărui axă merge în spațiu (o linie 3D de la bază la vârf) și al cărui corp e profilul extrudat de-a lungul axei și tăiat de planele capetelor; înclinarea lui merge în setul `Lapin_Intent`, așa că Lapin îl citește înapoi ca același stâlp înclinat.
- Încă nu: un stâlp cu **capitel sau îngroșare de placă**, cu **straturi de finisaj** sau cu **capete metalice** rămâne vertical (înclinarea i se păstrează, iar Proprietățile spun de ce); analiza îi ia axa înclinată (vezi [Calculul](analysis.md#ce-se-calculează)), iar etrierii și barele tipului îi urmează axa (vezi [Armarea](rebar.md#etrierii-pe-tipul-de-grindă-sau-de-stâlp)).

![Un cadru portal: doi stâlpi înclinați pe fundații izolate și o grindă înclinată peste ei](shots/structure-portal-frame.webp)

![Înclinarea, direcția și tăieturile capetelor unui stâlp înclinat în Proprietăți](shots/structure-leaning-column-properties.webp)

![Înclinare și Spre în bara uneltei Stâlp](shots/structure-leaning-column-tool.webp)

## Ferme și cadre din linii

Desenează o fermă (sau orice cadru din bare: contravântuiri, o grindă cu zăbrele, cadrul unei pergole) ca linii, dă liniilor profile, iar Lapin face din ea un singur element.

1. Deschide o **secțiune**, o **fațadă** sau un **plan de referință** unde stă ferma (merge și un plan, pentru un cadru orizontal) și desenează axa fiecărei bare cu uneltele **Desen**: linii sau polilinii, care se întâlnesc la capete sau se opresc pe linia altei bare. Ca să dai liniilor un profil chiar când desenezi, pune-le pe un strat numit după el: `45x195 mm`, `45x95 mm`, `IPE 200`, `RHS 100×100×5`.
2. Selectează liniile și apasă **Structură → Fermă din linii** (e și în tabul **Lemn**). **Convertește în…** se deschide pe **Cadru din bare (fermă)**: alegi profilul tălpilor și al zăbrelelor (secțiuni de lemn sau profile metalice), clasa, dacă un strat numit ca un profil dă liniilor lui acel profil, și felul (fermă, cadru contravântuit, grindă cu zăbrele…). Lista arată ce se va face; **Convertește** o face, un singur pas de anulare.

Fiecare linie devine o bară. Liniile de pe contur sunt **tălpi** (superioare și inferioare) sau **montanți** de capăt; liniile din interior sunt **diagonale** (cele verticale, montanți). La fiecare nod barele se taie: tălpile care se întâlnesc se taie în unghi (în prelungire, drept), o diagonală se oprește pe fața unei tălpi, montantul de sub coamă se oprește pe fețele ambelor tălpi superioare. Toată ferma e un singur element; barele ei apar în Proprietăți cu **lungimile de debitare**.

**Proprietăți → Bare** ale unei ferme:

- **Tip**: liniile și profilele fermei țin de tipul ei, deci toate fermele tipului urmează o schimbare. **Editează tipul** îl deschide (material, clasă, felul pentru IFC).
- **Tabelul barelor**: rolul, profilul și clasa fiecărei bare (gol: clasa tipului). O schimbare e un pas și toate fermele tipului o urmează.
- **Repetare**: o distanță și un număr fac copii de-a lungul normalei fermei (un șir de ferme pe lungimea clădirii, la 600 mm de pildă), fiecare un element al ei, de același tip; **Invers** merge în partea cealaltă. **Mută**, **Copiază**, **Rotește** și **Repetare** (Array) merg și pe ferme, deci o repetare pe linia coamei le așază de-a lungul ei.
- **Editează liniile**: cu o secțiune sau un plan de referință prin fermă în față, liniile ei se desenează acolo ca linii de desen, pe straturi numite după profilele lor. Mută, adaugă sau șterge linii cu uneltele Desen, selectează ferma împreună cu liniile noi și apasă **Structură → Înlocuiește liniile cadrului** (sub **Fermă din linii**). O linie unde era o bară rămâne bara aceea (profilul și id-ul ei IFC); o linie nouă e o bară nouă.

Fermele de lemn apar în **Lemn → Extras de lemn** (cadru, bară, secțiune, clasă, lungime, bucăți, volum; repetările își adună bucățile). **Structură → Extras cadre din bare** listează toate cadrele, de lemn sau de oțel. În IFC o fermă e un IfcElementAssembly (TRUSS, sau felul ales) din IfcMember (CHORD, POST, MEMBER…), fiecare cu rolul, secțiunea, clasa și lungimea în `Lapin_FrameMember`.

Încă nu: îmbinările prin suprapunere și plăcile de îmbinare sau cu cuie, un simbol dintr-o linie în planurile de șarpantă, ferme care urmează singure pantele unui acoperiș și șabloanele parametrice (deschiderea și înălțimea ca formule).

## Cote temporare

Selectează un stâlp într-un plan și Lapin îi desenează **cotele temporare**, pe fiecare din axele lui, la cea mai apropiată față de perete, stâlp sau ax de caroiaj paralel de fiecare parte; selectează o grindă dreaptă și ele merg de-a curmezișul ei la grinzile, pereții și axele paralele de o parte și de alta, și de la fiecare capăt liber în lungul ei la grinda sau peretele spre care merge, ca la [pereți](walls.md#cote-temporare).

De unde pornesc și unde se opresc urmează [referința cotelor](walls.md#referinta-cotelor-de-la-fata-miezului-la-fata-miezului) aleasă de tine (**Adnotări → Cote temporare…**): cu **Fețele miezului** un stâlp se măsoară de la fața secțiunii lui (fără [straturile de finisaj](#straturi-de-finisaj-la-stalpi)) la fața miezului peretelui, cu **Fețe** de la tencuiala lui la finisajul peretelui, cu **Axe** de la centrul lui, cu **Centrul miezului** de la mijlocul secțiunii (centrul lui, dacă secțiunea nu e deplasată față de punctul de inserție). Fețele miezului unei grinzi sunt laturile ei. O grindă dreaptă selectată care întâlnește în unghi altă grindă sau un perete arată și acel unghi, scris ca s-o rotească, la fel ca la [pereți](walls.md#cote-temporare-unghiulare). Dă clic pe o valoare, scrie o distanță și apasă <kbd>Enter</kbd>: stâlpul se mută perpendicular pe linia măsurată, grinda perpendicular pe ea (ca atunci când o tragi: grinzile și pereții îmbinați cu ea o urmează) sau capătul ei în lung, un singur pas de anulare. Punctele și lacătul merg ca la pereți.

Cât pui un stâlp, cotele apar, doar de citit, de la stâlpul de sub cursor (secțiunea și straturile de finisaj ale tipului lui); cât desenezi o grindă, de la linia desenată. Lista **Cote temporare** din bara uneltelor Stâlp și Grindă alege referința.

![Cotele temporare ale unui stâlp, de la fața miezului la fața miezului](shots/column-temp-dimensions.webp)

## Fundații

- **Fundație continuă** (<kbd>SF</kbd>) merge sub pereți. Straturile ei exterioare se îmbină la 45° în colțuri.
  Ca grinda, are **Linie** / **Arc** în bară; **Fundație continuă curbă** (<kbd>CF</kbd>) o pornește pe **Arc**.
- **Fundație izolată** (<kbd>PF</kbd>): dă clic sub un stâlp. Cât timp unealta e pornită, se agață de centrele stâlpilor nivelului planului și ai nivelului de deasupra.
- **Fundații izolate sub stâlpi** pune o fundație izolată sub fiecare stâlp selectat care nu are una, în centrul lui și rotită ca el. Fără stâlpi selectați, ia stâlpii nivelului planului (într-un plan de fundații, pe cei ai nivelului de deasupra).
- **Fundații sub pereți** (sub săgeata **Fundație continuă**) pune o fundație continuă sub fiecare perete selectat, altfel sub toți pereții nivelului activ. Axa ei e pe mijlocul miezului portant al peretelui, oricare ar fi linia de referință a peretelui, așa că talpa și soclul stau exact sub miez; liniile miezurilor, drepte sau curbe, se întâlnesc în colțuri și în T (fundația unui perete curb rămâne pe cercul lui), deci fundațiile se îmbină acolo. Merg pe nivelul ales, implicit cel de sub nivelul pereților, iar partea lor de sus e la baza peretelui (**Decalaj față de nivel** al fundației face diferența). Rulează din nou după ce muți pereții: fundația fiecărui perete se mută sub el și își păstrează identitatea.

  ![Fundații continue sub pereții parterului](shots/footings-under-walls.webp)

Desenează fundațiile pe nivelul **Foundations** sau dă-le un plan propriu.

**O fundație continuă e doar betonul**, dacă nu ceri peretele. Cât timp **Fundație continuă** e pornită, bara liniei de comandă oferă **Doar fundația** (implicit: o talpă de beton de 600 × 400 mm, un tip cu profil făcut prima dată) sau **Cu perete** (soclul unui tip de fundație continuă deasupra, cu straturile lui) și tipul cu perete de folosit. Alegerea se ține minte. O fundație deja desenată se schimbă cu tipul ei în **Tipuri structurale**.

![Opțiunea uneltei fundație continuă în linia de comandă: doar fundația sau cu perete](shots/structure-strip-option.webp)

**În planuri.** O fundație stă sub planșeu, deci planul o desenează întrerupt în planul nivelului pe care stă, cum arată planul unei clădiri ce e dedesubt. Ca s-o vezi tăiată și văzută, folosește un **plan de fundații**: în browserul proiectului, **+** de lângă **Planuri** face unul pentru nivelul activ (tăiat la 0,50 m sub el, privind 2,50 m în jos).

**Desenând într-un plan de fundații.** Arată și nivelul de dedesubt, iar ce desenezi acolo cu o unealtă de placă, perete, stâlp sau grindă stă pe acel nivel (Fundații la un proiect nou, la −1,50); uneltele de fundații păstrează nivelul planului. O fundație izolată desenată acolo sub un stâlp urcă la baza stâlpului; fața de jos a unei fundații continue e cea a tipului ei sub nivel.

**O fundație izolată urcă la stâlpul ei.** O fundație izolată al cărei punct cade în secțiunea unui stâlp (la un milimetru) are fața de sus la baza stâlpului: nivelul stâlpului plus **Decalaj la bază**, treptele sub ea. Muți stâlpul, îi schimbi nivelul sau decalajul bazei, și fundația îl urmează. Sub stâlpi așezați unul pe altul îl urmează pe cel mai de jos; din doi la fel de jos, pe cel cu centrul mai aproape. O fundație fără stâlp deasupra stă pe nivelul ei, cu **Baza** tipului ei sub el. **Fundații izolate sub stâlpi** pune fiecare fundație în cel mai înalt nivel aflat la sau sub fața ei de jos (Fundații la un proiect nou), altfel în cel mai de jos. O fundație izolată importată dintr-un fișier IFC rămâne unde o pune fișierul.

În **Proprietăți** o fundație izolată își arată cotele **Sus** și **Jos** și stâlpul pe care îl urmează. Scrie o cotă **Sus** ca să-i dai una proprie: nu mai urmează stâlpul. **La baza stâlpului** o leagă din nou.

![Cota unei fundații izolate în Proprietăți: la baza stâlpului ei](shots/structure-pad-level.webp)

![Stâlpi, grinzi și fundații izolate în 3D](shots/structure-3d.webp)

Grinzile și fundațiile continue se taie și se mută cu aceleași unelte ca pereții (vezi [Tăierea, prelungirea, împărțirea și paralela pereților](walls.md)): **Modifică → Împarte elementul** taie una în două unde dai clic, **Modifică → Taie/Prelungește elemente** o taie până la o limită sau o prelungește până la ea (o fundație continuă curbă continuă pe cercul ei; adusă pe axa altei grinzi, cele două se îmbină), iar **Modifică → Paralelă din element** o copiază paralel, de la axă sau între fețe.

## Piloți și radiere pe piloți

Trei unelte din grupul **Fundații** pun piloți (*IfcPile* în IFC):

- **Piloț** (<kbd>PI</kbd>): dă clic unde stă. Bara oferă tipul de piloț și un **Decalaj sus (fără fundație)**.
- **Radier pe piloți** (<kbd>PK</kbd>): dă clic unde vine centrul radierului. Pune un radier pe piloți (un *IfcFooting* PILE_CAP) pe piloți pe lungime × pe lățime (**Piloți**, 2 × 2 implicit), gros cât **Grosimea radierului** (800 mm), cu fața de sus la nivel. Piloții stau la distanța cerută de NP 123 9.3.1, trei diametre pentru piloții bătuți și două diametre plus a suta parte din lungime pentru ceilalți, iar axele lor la o jumătate de diametru plus un diametru sau 25 cm, cât e mai mult, de marginile radierului, așa că fața unui piloț e la cel puțin un diametru și 25 cm de margine (NP 123 9.4.3); un singur pas de anulat. Ca unealta de fundație izolată, se agață de stâlpii nivelului planului și ai nivelului de deasupra.
- **Piloți sub fundații**: selectează fundații izolate sau radiere pe piloți, pornește unealta și dă numărul de piloți pe lungime și pe lățime: fiecare fundație care nu are încă piloți primește acest model sub treapta ei de jos, rotit cu ea, cu piloții la aceeași distanță de margini ca la unealta Radier pe piloți. Ultimele numere se țin minte.

**Un piloț poartă fundația de deasupra lui.** Un piloț pus sub un radier, o fundație izolată sau una continuă o poartă: capul lui de beton sănătos intră în fundație cum spune NP 123 9.4.4 pentru **Capul în fundație** al tipului: 5 cm pentru un cap **Articulat** (compresiune, forțe orizontale mici), 15 cm pentru unul **Încastrat** (smulgere, forțe orizontale mari). Valorile sunt orientative: **În fundație** al tipului sau al piloțului însuși, din Proprietăți, are întâietate, iar golirea câmpului piloțului îi redă valoarea tipului. Partea lui de sus urmează fundația când aceasta își schimbă cota, iar piloții merg cu fundația lor când e mutată, rotită sau oglindită (trăgând de ea, de mânerele ei, din proprietăți, cu Mută, Rotește sau Oglindește), în același pas de anulare: o fundație oglindită își duce piloții de partea cealaltă a liniei, rotiți ca ea. O fundație copiată (Copiază, Repetare sau Oglindește păstrând originalul) primește copii ale piloților ei sub copie; vârful e cu lungimea lui mai jos. Un piloț sub nicio fundație atârnă de nivelul lui: partea lui de sus e nivelul plus **Decalajul sus**. În **Proprietăți** un piloț își arată **Cota superioară** și **Cota vârfului**, **Capul în fundație** și cât e **înglobat** capul (și a cui e valoarea), ancorajul minim al barelor lui în fundație (NP 123 9.4.4: cel puțin 25 cm pentru un cap articulat; pentru unul încastrat prin calcul, SR EN 1992-1-1 8.4.4, dar cel puțin 20 Ø; cu modulul de armare, **Barele** tipului pun o carcasă a piloțului după el, vezi [Armare](rebar.md)), fundația pe care o poartă și **Desprinde de fundație**, care îl face să atârne de nivelul lui. **Lungime (proprie)** dă unui piloț altă lungime decât a tipului. Trage de mânerul unui piloț ca să-l muți, de cel rotund ca să-l rotești.

**Tipurile de piloți** sunt în **Tipuri structurale → Piloți**: o secțiune rotundă sau dreptunghiulară (sau una dintr-o bibliotecă de profile), **Lungimea piloțului**, **Felul** (PredefinedType din IFC: forat, bătut, jet grouting, prin coeziune, prin frecare, suport) **Construcția** (ConstructionType din IFC: turnat pe loc, compozit, beton prefabricat, oțel prefabricat), **Capul în fundație** (articulat sau încastrat) și **În fundație**, lăsat gol pentru cei 5 sau 15 cm din NP 123. Un piloț rotund poate avea un **Bulb**, o bază lărgită la vârf: diametrul lui, înălțimea trunchiului de con care se lărgește până la el și piciorul lui. Cu modulul de armare, tipul primește și **Barele**, carcasa piloțului (vezi [Armare](rebar.md)). Previzualizarea de lângă câmpuri desenează un piloț al tipului sub un radier, cum îl desenează desenele.

![Tipuri structurale: un tip de piloț forat cu bulb](shots/structure-types-piles.webp)

**Terenul de sub un piloț.** **Terenul** tipului spune ce dă studiul geotehnic pentru cedarea piloțului, pe care analiza structurală o ia pentru arcul lui axial (vezi [Analiză](analysis.md)):

- **Niciunul: doar corpul piloțului (E·A/L)**, implicit: piloțul se scurtează ca o bară de beton sau de oțel, cu terenul luat rigid, cel mai rigid cu putință.
- **Rigiditatea terenului k (studiu geotehnic)**: rigiditatea axială a terenului sub piloț în kN/m (frecarea pe fus și vârful împreună), cum o dă studiul. Se ia în serie cu corpul: 1/k = 1/(E·A/L) + 1/k teren.
- **Încercare statică de probă (Q, s)**: încărcarea **Q** a unei încercări în kN și **Tasarea s** a capului piloțului sub ea în mm (SR EN 1997-1 7.5 și 7.6.4, NP 123 cap. 7). Q/s e rigiditatea capului așa cum e: scurtarea corpului e deja în tasare.

Se salvează cu **Salvează tipul** (sau **Creează tipul**). Un piloț poate avea propriul teren în **Proprietăți → Teren**, de pildă o încercare făcută chiar pe el; **Ca tipul lui** îi redă valoarea tipului. Valorile sunt ale tale, din studiul tău: Lapin nu dă niciuna de la el.

- **Planuri.** Un piloț stă sub planșeu: planul nivelului lui îl desenează întrerupt, ca pe fundații, cu conturul tăiat în cruce de la colț la colț; un bulb apare ca un cerc întrerupt. Un plan de fundații îl secționează.
- **Cantități.** *Qto_PileBaseQuantities*: lungime, aria secțiunii, suprafața exterioară și cea brută, volumul brut și cel net (bulbul măsurat ca trunchiul de con adevărat).
- **IFC.** Un piloț iese ca *IfcPile* cu tipul lui *IfcPileType*, cu felul și construcția; un radier pe piloți ca *IfcFooting* PILE_CAP. Piloții unui fișier IFC importat intră ca piloți nativi acolo unde fișierul le dă forma.

![Un radier pe patru piloți în 3D](shots/pile-cap-3d.webp)

## Tipuri și colțuri

**Tipuri structurale** setează secțiunile stâlpilor, grinzilor și fundațiilor: secțiuni de beton și profile metalice. **Secțiunea** unui stâlp e un **Dreptunghi**, un **Cerc** sau un **Poligon**, unul regulat, dat de **Laturi** și **Diametru** (prin colțuri) (un stâlpișor octogonal, cum îl poate avea un IFC importat). Dă clic pe un tip din listă ca să-i schimbi dimensiunea sau numele, apoi **Salvează tipul**: toate elementele de acel tip îl urmează; **Tip nou** te întoarce la crearea unui tip. Un tip creat fără nume primește numele după dimensiunea lui, în unitățile proiectului (**Gestionare → Standarde de desen → Proiect → Unități**): un stâlp de 400 × 400 e *Column 400×400* în milimetri, *Column 40×40* în centimetri; un tip care încă poartă numele dimensiunii primește numele noii dimensiuni când i se schimbă mărimea, iar schimbarea unităților nu redenumește nimic.

**Material** e din ce sunt făcute elementele tipului: beton armat pentru un tip nou, sau materialul profilului pentru unul dintr-o bibliotecă de profile (oțel, lemn, aluminiu), până alegi altul. Alege unul dintre materialele proiectului, sau **Material nou…** ca să faci unul. Culoarea, hașura, îmbinările, cantitățile și exportul IFC ale elementelor îl urmează. La un tip de fundație continuă e **Materialul tălpii** (elevația își păstrează straturile); la o fundație izolată e al treptelor. **Proprietăți** arată materialul unui stâlp, al unei grinzi sau al unei fundații sub tipul lui; **Schimbă în tip…** deschide tipul aici.

**Duplică** de lângă nume copiază tipul ca „Nume 2” („IPE 300 (2)” când numele se termină cu un număr), iar **↑** **↓** îl mută în sus și în jos în listele tipurilor lui, ca la [Tipurile de pereți](walls.md#tipurile-de-pereți).

Grinzile și fundațiile se îmbină singure unde se întâlnesc, un colț la 45°. O grindă trasată din axul unui stâlp în axul altuia se oprește la fețele stâlpilor; lungimea, volumul și etrierii ei numără deschiderea liberă dintre ele. **La 45°**, **Cap la cap** și **Inversează** (grupul **Îmbinări**, același care servește și pereții) schimbă cum se întâlnesc două grinzi sau două fundații; la 45° taie ambele grinzi pe linia care împarte colțul în două, la orice unghi și oricare le-ar fi secțiunea (un dreptunghi de beton sau un profil metalic, inclusiv cele țevi), în 3D, în planuri și în secțiuni. **Preia proprietățile** (<kbd>MA</kbd>) copiază tipul și setările unui element pe altele, iar **Creează similar** (<kbd>CS</kbd>) începe desenarea unui alt element de același tip.

![Două grinzi IPE tăiate pe bisectoare într-un colț de 60°](shots/structure-beam-mitre-3d.webp)

Orice alt profil vine din biblioteci: **Dintr-o bibliotecă de profile…** caută în toate (vezi [Biblioteci de profile](profiles.md)).

## Tipuri dintr-un tabel

**Importă…** sub lista tipurilor de stâlpi și grinzi citește un CSV sau un registru Excel, un rând un tip: numele, felul (grindă, stâlp sau buiandrug), profilul, ori înălțimea h și lățimea b pentru un dreptunghi, materialul și marcajul, iar pentru un buiandrug rezemarea, producătorul, codul și lungimile în care se face. Lapin ghicește fiecare coloană după antet, în engleză, română, germană, franceză sau cehă (*Název*, *Výška*, *Šířka*, *Uložení*…), și citește exportul unui producător cu coloane ca *height.value* și *height.unit*; dialogul arată ce a luat, iar tu poți da unui câmp altă coloană sau altă unitate. Profilul e căutat în proiect, în bibliotecile tale de profile și în catalogul Lapin (IPE 300, HEA 240…); un rând al cărui profil nu e în nicio bibliotecă apare ca necitit. Rândurile care nu spun felul sunt ce alegi tu (grinzi, stâlpi sau buiandrugi prefabricați). **Un tip pentru lungimile unei secțiuni** face din rândurile unei secțiuni, unui material și unui producător, ale căror nume diferă doar prin lungime, un singur tip cu toate lungimile de stoc și codul fiecăreia (*KP 7 - 100*, *KP 7 - 125*… devin *KP 7* cu 1000 și 1250); Lapin o bifează când fișierul are astfel de rânduri.

Previzualizarea arată fiecare tip ca **Nou**, **Există deja în proiect** (lăsat cum e) sau **Diferă**, cu ce diferă (*secțiune*, *lungimi*, *material*…); pentru acestea alegi, ca la tipurile de pereți, **Actualizează-l pe al proiectului** (elementele lui și buiandrugii care îl folosesc îl urmează), **Păstrează-le pe amândouă** (*Nume (2)*) sau **Sari peste**. Importul e un singur pas de anulat. **Exportă CSV** scrie tipurile în aceleași coloane, ca o listă să poată merge într-un tabel și să se întoarcă.

![Tipuri structurale: un tip de buiandrug prefabricat importat din tabelul unui producător, cu marca, rezemarea și lungimile de stoc](shots/structure-types-lintel.webp)

## Straturi de finisaj la stâlpi

Un tip de stâlp are **Finish layers, outward** (straturi de finisaj, spre exterior) în **Tipuri structurale** (fila **Stâlpi**): tencuială, plăci antifoc sau izolație în jurul miezului. Fiecare rând are un **material**, o **grosime** și **fețele** pe care le acoperă: **+X**, **−X**, **+Y** și **−Y**, axele proprii ale secțiunii (X pe lățimea ei, Y pe lungime). Cu toate bifate, stratul merge pe tot conturul; debifează o față care stă lipită de un perete. **Add layer** adaugă un rând, coșul îl șterge, iar primul rând e cel mai din interior.

![Tipuri structurale: un tip de stâlp cu un strat de tencuială peste tot și o placă antifoc pe o față](shots/column-layers-types.webp)

- **Secțiuni metalice.** O secțiune I sau H de oțel e învelită în jurul conturului ei, cum se fac plăcile antifoc.
- **Planuri și secțiuni.** Fiecare strat se desenează în jurul miezului cu hașura propriului material ([Grafica materialelor](material-graphics.md)).
- **Visibility / Graphics.** Straturile intră în subcategoriile categoriei stâlpilor (miez, finisaje, izolație…) și ascultă de modurile de straturi ale stilurilor de vedere, ca straturile unui perete. Planurile unui proiect nou lasă finisajele deoparte implicit, ca tencuiala pereților.
- **3D.** Straturile se văd în 3D.
- **Cantități.** Se măsoară pe straturi în cantitățile stâlpului (*Lapin_ColumnLayerQuantities*): lățime, arie laterală și volum.
- **IFC.** Un stâlp cu straturi iese cu un *IfcMaterialConstituentSet*: *Core* și câte un constituent pentru fiecare strat.
- **Pereți.** Un perete care întâlnește un stâlp se oprește la stratul lui cel mai exterior.

![Un plan cu doi stâlpi secționați, straturile lor hașurate în jurul miezului](shots/column-layers-plan.webp)

## Capiteluri și îngroșări de placă

Un tip de stâlp cu secțiune dreptunghiulară, rotundă sau poligonală poate avea un **Capitel** și o **Îngroșare de placă** (**Tipuri structurale → Stâlpi**, **Capitel și îngroșare de placă**). Un capitel e **Evazat**, cu laturile ducând drept de la secțiunea stâlpului până la fața lui de sus, sau **În trepte**, un bloc; dă-i lungimea și lățimea (la un stâlp rotund: diametrul) și înălțimea. O îngroșare de placă e o placă la capul stâlpului, sub planșeu: lungimea, lățimea și grosimea ei. Un capitel e cel puțin cât secțiunea stâlpului, iar o îngroșare cel puțin cât fața de sus a capitelului. Un stâlp cu profil dintr-o bibliotecă nu le primește.

![Tipuri structurale: un tip de stâlp cu capitel evazat și îngroșare de placă](shots/column-capital-types.webp)

Capul stâlpului rămâne unde era (sub planșeu): îngroșarea stă sub el, capitelul sub îngroșare, iar fusul se oprește sub ele. Toți stâlpii tipului urmează.

- **Cantități.** Fusul păstrează cantitățile stâlpului; capitelul și îngroșarea se măsoară fiecare în *Lapin_ColumnHeadQuantities* (volum și dimensiuni).
- **IFC.** Stâlpul rămâne un singur *IfcColumn* al cărui corp cuprinde fusul, capitelul și îngroșarea. Un stâlp importat al cărui corp e un fus cu un capitel în trepte și o îngroșare suprapuse ca extrudări intră ca stâlp nativ cu capul lui; unul evazat dintr-un alt program rămâne o referință.

![Un stâlp cu capitel evazat și îngroșare de placă în 3D](shots/column-capital-3d.webp)

## Tipuri de grinzi ca buiandrugi

Un tip de grindă poate fi produsul unui buiandrug prefabricat. În **Tipuri de pereți** sau în configuratorul unei uși ori ferestre, **Buiandrugi → Prefabricat**, apoi săgeata: **Produs** arată întâi **Tipurile de grinzi**: buiandrugul ia secțiunea tipului (lățimea pe grosimea peretelui, înălțimea), cea mai scurtă dintre lungimile lui care acoperă golul și ambele rezemări (un tip fără lungimi se taie la lungime) și materialul lui, dacă regula nu numește altul. Rezemarea e a tipului: câmpul de rezemare o arată estompat, iar o valoare scrisă acolo e a regulii, până o ștergi. Ales în **Tipuri structurale**, un tip de grindă își arată **Marca**, **Rezemarea** și **Lungimile de stoc** (milimetri, separați prin spații sau |) ca să le schimbi; buiandrugii urmează tipul. Importul catalogului de buiandrugi al unui producător (butonul de lângă **Produs**) face din fiecare produs și un tip de grindă, așa că buiandrugii și tipurile de grinzi sunt o singură listă; produsele importate înainte merg mai departe.

![Buiandrugii unui tip de perete: prefabricați, tipul de grindă KP 7 ca produs](shots/lintel-beam-type.webp)

Buiandrugii rămân părți ale peretelui lor, ca până acum; în IFC fiecare e un *IfcBeam* LINTEL cu tipul său *IfcBeamType*, iar tabelul buiandrugilor îi listează după marcajul și numele tipului, cu codul lungimii pe care o ia fiecare.

## Grafica unei fundații continue într-o vedere

Hașura unei fundații continue e cea a materialului ei. Ca s-o schimbi într-o singură vedere (scara sau unghiul hașurii, fără hașură, o culoare), sau ca să desenezi simplu o fațadă hașurată a ei, selectează fundația și alege **Graphics in this view…** (clic dreapta într-un plan, o secțiune sau o fațadă, sau **Properties → Graphics in view**): **Cut** setează ce hașurează planurile și secțiunile, **Seen faces** ce hașurează o fațadă. Vezi [Grafică în această vedere](views.md#grafică-în-această-vedere).

## Fundații continue cu profil

Un tip de fundație continuă e fie cel standard, o elevație cu straturile ei pe o talpă, fie orice profil extrudat de-a lungul axului fundației, ca profilele de fundație din Revit. În **Tipuri structurale → Strip**, alegi **Formă: Profil** și un profil: unul din catalog (dreptunghiulară, în 2 sau 3 trepte, cu fața de sus înclinată, excentrică cu elevația la o margine, cu elevație), făcut cu dimensiunile lui, sau unul al proiectului (**Gestionare → Profile**, unde poți și să-i tastezi colțurile sau să citești un contur desenat). Punctul de inserție al profilului stă pe axul fundației, la cota **Jos** a tipului.

Fundațiile cu profil merg drept sau curb. Două care se întâlnesc într-un colț se taie pe bisectoare, iar una care se oprește în alta intră în ea și e tăiată de corpul ei, așa că fiecare treaptă se întâlnește cu treapta celeilalte. Planurile, secțiunile și fațadele taie corpul extrudat. Cantitățile dau lungimea, aria secțiunii și volumul, iar fețele ei verticale sunt cele pe care Organizarea de șantier le cofrează. În IFC una dreaptă e un IfcFooting STRIP_FOOTING al cărui corp e profilul extrudat (un IfcArbitraryClosedProfileDef), tăiat de planele colțurilor; una curbă merge ca fețele ei. Alegi **Standard** ca să te întorci la elevația pe talpă.

![Fundații continue în trepte sub o casă, tăiate pe bisectoare la colțuri](shots/footing-profile-3d.webp)

![Un tip de fundație continuă cu profil](shots/footing-profile-type.webp)

## Structural sau nu

Orice perete, planșeu, acoperiș, stâlp, grindă și fundație are **Structural (portant)** în **Proprietăți**: bifat, poartă încărcări; debifat, nu poartă; nesetat, decide regula, iar căsuța apare estompată, cu sursa valorii. Regula: un perete e structural dacă nu e despărțitor (tipul lui IFC PARTITIONING), planșeele, acoperișurile, stâlpii, grinzile și fundațiile sunt; placajele și finisajele încăperilor nu sunt niciodată. Analiza își păstrează regula ei pentru un perete nesetat: îl ia dacă e din zidărie sau beton cu miezul de 10 cm sau mai mult (vezi [Calculul structural](analysis.md)).

![Bifa Structural în Proprietăți, setată pe perete](shots/structural-usage-properties.webp)

- **Tip structural**, dedesubt, pune bifa pe tipul elementelor: o iau toate elementele tipului care nu spun nimic ele însele.
- În **Tipuri de pereți**, **Tipuri de plăci** și **Tipuri structurale**, **Structural (portant)** sub marca tipului pune bifa pe tipul însuși, imediat și într-un singur pas de anulare: pe jumătate bifată și estompată cât timp decide regula, un clic pentru structural, încă unul pentru nestructural, săgeata înapoi la regulă.
- **Perete structural** și **Placă structurală**, în grupul **Pereți și plăci** al tabului Structură, desenează pereții și planșeele din Arhitectură deja bifate; debifați **Structural** în bara liniei de comandă ca să rămână după regulă. Peretele și Placa din tabul Arhitectură o lasă nesetată.
- **Modifică → Structural** și **Nestructural** o pun pe selecție.
- Bifa este **Pset_…Common.LoadBearing** din IFC: contează și o valoare scrisă acolo sau venită dintr-un fișier IFC importat (bifa câștigă, iar Proprietățile spun când nu se potrivesc). Exportul IFC scrie bifa în setul comun; **Scrie LoadBearing dedus** din opțiunile exportului scrie și valoarea regulii pe celelalte (o emitere în CDE și o verificare IDS o fac mereu).
- Filtrele, Selecția rapidă, seturile de coliziuni și extrasele citesc câmpul **Structural** (yes sau no). **Vizibilitate / Grafică → Filtre → Utilizare structurală** adaugă un filtru al celor nestructurale, desenate estompat în vedere.
- Un planșeu, un acoperiș, un stâlp sau o grindă cu bifa debifată (sau cu LoadBearing false) iese din analiză, iar raportul ei spune asta.

![Peretele structural din tabul Structură, cu bifa lui în bara liniei de comandă](shots/structural-usage-wall-tool.webp)

## O vedere de structură

Disciplina unei vederi decide ce arată. O vedere **Structură** arată doar miezurile portante, fără finisaje. Disciplina o alegi în proprietățile vederii. Vezi [Secțiuni, fațade și 3D](views.md). Cu **Celelalte specialități estompate** pornit în setările vederii, ce nu e structural (un perete despărțitor, un perete cu bifa debifată) se desenează estompat, cu celelalte discipline.

![Un plan de structură: peretele despărțitor estompat, pereții portanți întregi](shots/structural-usage-plan.webp)

## Încărcări

Grupul **Încărcări** are ce îi trebuie unui calcul structural: cazuri de încărcare, încărcări pe suprafață, liniare și punctuale, și combinațiile. Vezi [Încărcări](loads.md).
