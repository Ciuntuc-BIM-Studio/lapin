---
title: Tablă de idei
order: 46.4
summary: Schițezi încăperile unei case ca poligoane pe o tablă a lor, cu note, decizii și conectori; vezi cine se învecinează cu cine, apoi construiești anvelopa din încăperi într-un singur pas.
---

O **tablă de idei** e o foaie pentru prima idee a unui plan: încăperi desenate aproximativ ca poligoane, note, cartonașe de decizie și pași, și săgeți între ele. Lapin citește încăperile ca pe un plan: conturul, laturile comune a două încăperi, cine se învecinează cu cine și ariile. Când ideea se leagă, **Construiește anvelopa** trimite încăperile în [Anvelopă](shell.md), care construiește pereții, planșeele și încăperile. Tabla e o schiță în fața anvelopei, nu o a doua anvelopă: tot ce urmează se editează în anvelopă.

Tabla rămâne doar în proiect. Nimic de pe ea nu se desenează în planuri sau în 3D și nimic nu ajunge în IFC. Ce construiește anvelopa din ea se exportă ca de obicei.

## Deschizi o tablă

**Arhitectură → Tablă de idei** deschide tabla lângă vederea în care lucrezi. Prima dată face o tablă nouă pe nivelul activ. Browserul de proiect arată tablele la **Table de idei** (în **Toate** și **Altele**). Un clic deschide o tablă, iar **+** face una nouă. În bara tablei, lista alege o tablă și **+** face încă una.

![O tablă de idei: patru încăperi care se ating, un cartonaș de decizie și doi conectori](shots/ideation-board.webp)

## Desenezi

Uneltele din bară:

- **Selectează și mută**: un clic selectează un element, iar o tragere îl mută. O tragere pe o parte goală a tablei o deplasează, iar rotița mărește sau micșorează. <kbd>Delete</kbd> șterge ce e selectat.
- **Panoramare**: tragi ca să muți tabla.
- **Încăpere**: desenează implicit un **Dreptunghi**. Dai clic într-un colț și apoi în cel opus, sau tragi de la unul la celălalt. După primul colț poți scrie în schimb lățimea și adâncimea, ca la uneltele de desen: `4000,3000` și <kbd>Enter</kbd> (în unitatea proiectului, aici milimetri; virgula trece la adâncime, la fel <kbd>Tab</kbd>). Lista de lângă unealtă trece pe **Poligon**: dai clic în colțuri, apoi din nou în primul colț, dublu clic sau <kbd>Enter</kbd> ca s-o închizi. O lungime scrisă în timp ce desenezi un poligon (`3500` <kbd>Enter</kbd>) face latura exact atât de lungă, în direcția cursorului. <kbd>Backspace</kbd> ia înapoi ultimul colț, iar <kbd>Esc</kbd> renunță la încăpere. Colțurile se prind de grila de 10 cm și de colțurile încăperilor deja desenate, așa că încăperile se întâlnesc exact. Cât desenezi, dimensiunile apar lângă încăpere ca cote temporare și în caseta de lângă cursor.
- **Notă**, **Decizie** și **Pas**: un clic unde vrei cartonașul.
- **Conectează**: un clic pe două încăperi sau note. Lista de lângă unealtă spune ce înseamnă săgeata: **Alăturat de**, **Ușă între**, **Depinde de** sau **Decizie**. Un conector leagă doar două elemente de pe aceeași tablă.

Încăperile care se ating au o latură comună. Latura comună se desenează subțire, iar conturul gros. Încăperile ale căror colțuri sunt la cel mult un milimetru una de alta se socotesc lipite, chiar și când una se oprește de-a lungul laturii alteia, ca într-un T. Două încăperi care se suprapun sunt arătate sub câmpurile tablei, ca să le desenezi una lângă alta.

Fiecare gest e un pas pe care **Anulează** îl ia înapoi. Când ștergi o încăpere sau o notă, pleacă și conectorii ei. **Șterge tabla** o șterge cu tot ce e pe ea, iar anvelopa construită din ea rămâne.

## Schimbi forma unei încăperi

Selectează o încăpere cu **Selectează și mută** ca să-i vezi mânerele: o bandă de-a lungul fiecărei laturi, un punct în fiecare colț și, pe o latură în arc, un romb la mijloc. Gestul fiecărui mâner e un pas pe care **Anulează** îl ia înapoi. Cât tragi de un mâner, laturile încăperii își arată lungimile ca cote temporare, o latură împinsă arată cât e de departe de latura din fața ei, iar caseta de lângă cursor arată distanța cu care s-a mutat. Scrie o valoare în timp ce tragi și apasă <kbd>Enter</kbd> ca s-o muți exact cu atât, în unitatea proiectului (`1250` sau `1.25m`). <kbd>Tab</kbd> ține mânerul, așa că urmează cursorul fără buton: dai clic ca să-l lași, sau scrii o valoare și apeși <kbd>Enter</kbd>. <kbd>Esc</kbd> lasă încăperea cum era.

- **Împingi sau tragi o latură**: tragi de o latură. Se mută drept în afară sau înăuntru, iar laturile vecine se lungesc pe direcția lor, așa că un dreptunghi rămâne dreptunghi și o încăpere ortogonală rămâne ortogonală și închisă. Latura se prinde de grila de 10 cm și de colțurile celorlalte încăperi.
- **Un L, o retragere sau un ieșind**: ții <kbd>Alt</kbd> cât tragi de o latură. Se mută doar partea de la cursor la colțul mai apropiat, ceea ce face un L. Ca să muți o parte din mijloc, dai dublu clic pe latură ca s-o împarți acolo (un colț pe latură, care așteaptă), o mai împarți o dată și tragi de partea dintre cele două împărțiri: în afară face un ieșind, înăuntru o retragere. **Împarte latura aici** din meniul de clic dreapta al laturii face același lucru.
- **Muți un colț**: tragi de un colț. Un colț drept rămâne drept: amândouă laturile lui se mută paralel cu ele însele. Ține <kbd>Shift</kbd> ca să muți colțul liber. Dublu clic pe un colț, sau clic dreapta pe el și **Elimină colțul**, îl scoate.
- **Laturi în arc**: clic dreapta pe o latură și **Fă un arc**. Trage de rombul din mijloc ca să stabilești cât se bombează (săgeata), în afară sau înăuntru, sau scrie valoarea. **Fă-o dreaptă** din același meniu o readuce dreaptă. O latură în arc se împinge întreagă și nu se poate împărți.
- **Scrii lungimea unei laturi**: cu încăperea selectată, dai clic pe cota temporară a unei laturi și scrii o lungime nouă. Capătul laturii se mută, iar latura de după se mută cu el, rămânând în unghi drept. Pe o latură în arc, cota e săgeata ei.

După fiecare schimbare, colțurile rămase pe aceeași linie cu laturile lor și laturile fără lungime sunt scoase, așa că nu rămân colțuri inutile. O împărțire făcută de tine rămâne până tragi de una din părțile ei. O schimbare care ar face încăperea să se intersecteze sau să dispară e refuzată, iar mesajul spune de ce.

Aria unei încăperi cu laturi în arc se calculează exact. Două încăperi ale căror laturi sunt același arc se ating de-a lungul lui.

![O încăpere schimbată din mânere: o latură împinsă, un L, o latură în arc, cotele temporare ale laturilor](shots/ideation-shape.webp)

## Câmpurile unei încăperi

Selectezi o încăpere ca să-i vezi câmpurile lângă tablă: **Nume**, **Funcțiune** (Living, Bucătărie, Dormitor, … și cele exterioare: Terasă, Balcon, Logie, Pridvor), **Stare** (Ciornă, Propusă, Aprobată, Blocată), **Aria țintă** și aria desenată. O notă are **Titlu** și **Text**.

![O încăpere selectată: numele, funcțiunea, starea și aria țintă](shots/ideation-room.webp)

## Construiești anvelopa

**Construiește anvelopa** (**Actualizează anvelopa** după ce e construită) face din încăperi o anvelopă, într-un singur pas de anulare:

- corpul anvelopei e conturul încăperilor, pe **Nivelul** tablei, cât e de înalt acel nivel;
- fiecare încăpere devine o încăpere a anvelopei, cu numele și funcțiunea ei. O terasă, un balcon, o logie sau un pridvor devin spațiu exterior, iar o scară devine scara;
- de-a lungul fiecărei laturi comune se trage o linie, așa că pereții stau între încăperi. Între două bucăți ale aceleiași încăperi nu e perete;
- dintre conectorii dintre încăperi, **Alăturat de** devine cerința ca cele două încăperi să se atingă, iar **Ușă între** cerința unei uși între ele. Amândouă se verifică la **Verificări** în anvelopă.

Apoi vine în față planul nivelului, cu casa. Dublu clic pe ea ca s-o editezi în anvelopă, ca pe orice anvelopă. Dacă construiești din nou după ce tabla s-a schimbat, se rescrie aceeași anvelopă. Pereții și încăperile își păstrează ID-urile, iar ce ai pus în anvelopă (stilul, regulile, cerințele adăugate) rămâne. Ce ai modificat în anvelopă la corp sau la linii e înlocuit cu ce e pe tablă la următorul **Actualizează anvelopa**.

Ce trece de la o încăpere: numele, funcțiunea, aria țintă și, când le-a pus un script, lățimea minimă și proporția cea mai mare. O încăpere blocată rămâne blocată în anvelopă. Ușile și ferestrele pe laturi și finisajele puse de un script pe o încăpere a tablei nu trec: ușile și ferestrele le pun regulile anvelopei, iar finisajele se pun pe încăperile pe care le construiește.

Încăperile trebuie să facă un singur contur: încăperile despărțite sau suprapuse sunt refuzate cu un mesaj. O curte lăsată în mijlocul încăperilor e umplută de corp și rămâne nealocată. Desenează-o ca încăpere exterioară.

O latură în arc pe contur ajunge în anvelopă ca bucăți drepte de circa 1,2 m, cu colțurile pe arc, așa că pereții ei sunt pereți drepți de-a lungul arcului. Bucăți mai scurte ar face pereți mai scurți decât sunt de groși. Deocamdată corpul anvelopei are doar laturi drepte. O latură comună a două încăperi nu poate fi arc când construiești, pentru că liniile anvelopei dintre încăperi sunt drepte. **Construiește anvelopa** spune care sunt încăperile. Fă latura dreaptă întâi, sau ține arcele pe contur.

![Anvelopa construită din tablă: pereții și încăperile ei în plan](shots/ideation-shell.webp)

## Nivelurile

O tablă poate schița mai multe niveluri ale casei. Fiecare **nivel** al tablei e un nivel al proiectului. O tablă nouă are un singur nivel, **Nivelul** din câmpurile tablei, iar o tablă făcută înainte de niveluri rămâne așa.

- Lista din bară alege nivelul pe care desenezi. Încăperile, notele și deciziile merg pe acel nivel. **+** de lângă ea adaugă un nivel: **Nivel nou deasupra** (nivelul proiectului de imediat deasupra celui mai înalt nivel al tablei, sau un nivel nou peste cel mai înalt), **Duplică acest nivel** (un nivel nou deasupra cu o copie a încăperilor, ca să le schimbi separat), **La fel ca acest nivel** (un nivel nou deasupra care arată aceleași încăperi) sau unul din nivelurile proiectului care nu e încă pe tablă.
- Nivelul de dedesubt apare estompat sub cel pe care desenezi, iar colțurile se prind și de el, așa că schițezi etajul peste parter. Lista de lângă arată sub el alt nivel, sau nimic.
- **Toate nivelurile alăturate** (ultima intrare din listă, sau butonul de lângă) așază planul fiecărui nivel lângă celelalte, cel mai de jos în stânga, fiecare cu numele și aria lui. Acolo poți selecta, muta și remodela încăperi, iar un conector între două niveluri se desenează de la un plan la celălalt. Ca să desenezi o încăpere sau o notă nouă, alege întâi un nivel.
- Câmpurile **Niveluri** de lângă tablă arată aria fiecărui nivel și totalul. Pentru nivelul pe care desenezi: **Numele**, **Cota** și **Înălțimea** nivelului (schimbă nivelul proiectului), **La fel ca** și **Elimină nivelul**. Eliminarea unui nivel îi scoate încăperile și notele de pe tablă. Nivelul rămâne în proiect.

**La fel sau diferit.** Un nivel **La fel ca** altul e un nivel curent: nu are încăperi proprii și arată încăperile celuilalt nivel. Editezi oricare din ele și se schimbă amândouă, iar o încăpere desenată pe el merge în planul comun. Încăperile lui se desenează punctat. **Fă-l independent** copiază încăperile pe nivel, așa că de acum se schimbă separat. **Duplică acest nivel** îl face independent de la început. Un nivel care are încăperi proprii nu poate fi făcut la fel ca altul: scoate-i întâi încăperile, sau adaugă un nivel nou care e la fel.

**Construiește anvelopa** construiește fiecare nivel în nivelul lui, într-un singur pas de anulare. Corpul anvelopei merge de la cel mai de jos nivel până în vârful celui mai înalt. Fiecare nivel își ia conturul, liniile și încăperile, iar un nivel curent construiește aceleași încăperi pe fiecare din nivelurile lui. Construite din nou, încăperile își păstrează ID-urile. Fiecare nivel se verifică separat: încăperile se pot suprapune peste nivelul de dedesubt, dar nu între ele pe același nivel. Nivelurile trebuie să stea unul peste altul în plan, ca o singură clădire. Un conector între încăperi de pe niveluri diferite rămâne pe tablă, dar nu devine o cerință a anvelopei.

![Două niveluri ale unei table alăturate: parterul și etajul, fiecare cu numele și aria lui](shots/ideation-levels.webp)

## Jurnalul

**Păstrează un jurnal al autorilor și deciziilor** e oprit pe orice tablă nouă. Pornit, tabla ține minte cine a făcut ce și când: cine a adăugat, a schimbat, a mutat, a legat sau a șters un element, cu textul deciziei dat de un script. Autorul e cel care rulează Lapin: numele de utilizator al calculatorului tău sau, într-o [sesiune comună](sharing.md), invitatul care a făcut schimbarea. Nimeni nu-l poate scrie în locul altcuiva. **Numele și orele se păstrează în fișierul proiectului**, așa că pornește-l doar când cei care lucrează la proiect sunt de acord.

Jurnalul păstrează cele mai noi 500 de intrări. Cele vechi pleacă singure, iar **Golește jurnalul** îl golește. Intrările unei încăperi șterse rămân în jurnalul tablei.

## Pentru asistent și scripturi

**Copiază rezumatul** copiază tabla ca un text scurt (încăperi, arii, cine se învecinează cu cine, note, decizii, conectori și jurnalul când e pornit), ca să-l lipești unui asistent. Același rezumat și toate comenzile tablei (`ideation.create`, `ideation.addCell`, `ideation.connect`, `ideation.buildShell`…) sunt în catalogul de comenzi pe care îl folosesc asistentul, scripturile Python și [MCP](mcp.md).

Forma unei încăperi are comenzile ei, fiecare un pas de anulare. Primesc `id`-ul încăperii, iar laturile și colțurile se numără în sens trigonometric de la primul colț pe care îl dă `ideation.read`:

- `ideation.addCell` primește `rect: [x, y, lățime, adâncime]` în loc de `polygon`, și `arcs`, câte o săgeată pentru fiecare latură (pozitivă la stânga sensului laturii, ca la planșee);
- `ideation.pushEdge {edge, by, from?, to?}` împinge o latură cu `by` metri (pozitiv în afară). Cu `from` și `to` (metri de-a lungul laturii) împinge doar acea parte;
- `ideation.splitEdge {edge, at}`, `ideation.moveCorner {corner, to | by, free?}` și `ideation.removeCorner {corner}`;
- `ideation.setArc {edge, sagitta}` pune bombarea spre exterior în metri, iar `0` face latura dreaptă;
- `ideation.setSideLength {edge, length}` face ce face o cotă temporară scrisă.

Nivelurile au comenzile lor: `ideation.addLevel {storeyId? | name?, height?, sameAs?, copyFrom?}`, `ideation.setLevel {storeyId, sameAs}` (`null` îl face independent) și `ideation.removeLevel {storeyId}`. `ideation.addCell` și `ideation.addNote` primesc `storeyId`-ul unui nivel, iar `ideation.read` dă aria fiecărui nivel.
