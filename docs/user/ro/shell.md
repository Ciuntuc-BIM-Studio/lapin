---
title: Anvelopă
order: 46.5
summary: Modelezi o singură dată corpul clădirii, pe etaje, dintr-o piesă parametrică, îl tai în celule cu cuțite care își păstrează referințele (o axă, o distanță față de axă, o valoare din notebook) și îl construiești în pereți, planșee și încăperi cu aceleași ID-uri de fiecare dată.
---

**Anvelopa** e corpul clădirii înainte de încăperi: câte o amprentă pe etaj, tăiată dintr-o piesă parametrică la înălțimea de secționare a planului fiecărui etaj. Rămâne doar în proiect și nu se scrie niciodată în IFC; pereții, planșeele și încăperile pe care le construiește sunt elemente obișnuite și se exportă ca de obicei.

Ce merge acum: corpul, etajele lui, retragerile și consolele, cuțitele care taie fiecare etaj în celule, încăperile făcute din celule, cerințele și verificările, Ajustează pe cuțite și construirea a tot. Pașii care urmează se văd estompați.

## Pornești o anvelopă

**Arhitectură → Încăpere → Anvelopă** (<kbd>AV</kbd>). Prima dată, Lapin face o anvelopă peste axele proiectului (de la prima la ultima axă pe fiecare direcție; 12 × 9 m dacă nu există axe) și o deschide în **modul de editare**.

Corpul e o piesă parametrică cu *Lățime* și *Adâncime*, de la parter până în partea de sus a celui mai înalt etaj. Înălțimea lui o dă proiectul: adaugi un etaj sau faci unul mai înalt ori mai scund, iar anvelopa îl urmează. Nimic nu se copiază.

## Modul de editare

Modul de editare funcționează ca în Blender: editezi modelul abstract, iar modelul se schimbă doar când ieși.

- Planul se estompează, iar peste el se desenează amprenta anvelopei pe etajul ales, cu etajul de dedesubt ca fantomă punctată.
- În panglică apare o filă proprie, **Anvelopă**, cât timp e deschis modul de editare. Are pașii, *Revino la „Ca dedesubt”*, *Construiește*, *Aplică* și *Renunță*.
- Panoul din dreapta arată pașii (Corp, Cuțite, Încăperi, Ajustare, Stil, Construire, Acoperiș), filele etajelor, aria amprentei și parametrii piesei.

**Muți o latură:** tragi de o latură a amprentei. Se prinde de axe, altfel la 10 cm. Poți și să dai clic pe latură și să scrii cu cât o muți (pozitiv înseamnă în afară). Mutarea se aplică doar etajului acela; ține apăsat <kbd>Shift</kbd> când tragi sau apasă *Și cele de deasupra* ca să se aplice și tuturor etajelor de deasupra.

**Ca dedesubt:** un etaj fără modificări proprii le preia pe cele ale etajului de dedesubt (o iconiță de legătură pe fila lui). Când modifici un etaj, cel de deasupra rămâne cum era. *Revino la „Ca dedesubt”* îi redă unui etaj legătura.

**Terase și console:** unde un etaj e retras, acoperișul rămas dedesubt apare cu verde, ca terasă; unde iese peste etajul de dedesubt, apare cu roșu, ca consolă, pentru structură.

**Parametri:** scrii o nouă *Lățime* sau *Adâncime*. Modificările tale urmează, fiindcă fiecare își amintește încotro e orientată latura ei.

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

## Încăperi

Alege **Încăperi** ca să dai celulele încăperilor dorite. Panoul arată **programul** ca o paletă: fiecare încăpere cu culoarea ei, aria ei pe etajul acesta și aria țintă.

- **Adaugi o încăpere:** alegi *Încăpere* și funcția ei (Living, Dormitor, Baie…), *Scară* sau *Spațiu exterior*, scrii o arie țintă dacă ai una și apeși *Adaugă*. Încăperea nouă devine pensula.
- **Îi dai celule:** dai clic pe o celulă sau tragi peste mai multe. Celulele aceleiași încăperi formează o singură încăpere, fără perete între ele, așa că două celule fac un L. Un clic pe o celulă pe care încăperea o are deja o eliberează. *Radieră (neatribuit)* eliberează fiecare celulă pe care o pictezi.
- **Celulele neatribuite** sunt hașurate cu roșu și listate sub paletă, cu aria lor. Verificările o spun și ele (*27.0 m² neatribuit la Parter*). La construire, fiecare rămâne o încăpere separată, așa că amprenta rămâne întreagă.
- **Spațiu exterior:** o celulă dată unui spațiu exterior (o terasă, o logie) rămâne în afara conturului încălzit. Pereții anvelopei o ocolesc.
- **Cerințe:** scrii cerințele, câte una pe rând, ca în [compartimentare](space-layout.md#cerinte): `kitchen ~ living`, `bed1 facade S`, `bath over bath`. Verificările de sub ele arată ✓ sau ✗ după fiecare modificare, cu țintele și minimele orientative ale lui Lapin.

![Pasul Încăperi: programul ca paletă, livingul pe două celule, celulele neatribuite hașurate, cerințele verificate](shots/shell-rooms.webp)

Odată ce o încăpere are celule, construirea îi pune ușile și ferestrele după funcție, prin configuratorul de încăperi, ca la compartimentare. O scară din program se construiește ca scară.

## Aplici, construiești, renunți

- **Aplică**, **Gata**, <kbd>Tab</kbd> sau <kbd>Esc</kbd> ies din modul de editare și aplică ce ai schimbat într-un **singur pas de anulare**. Anvelopa construiește pereți pe amprente și pe cuțite (pe o axă un perete structural, în alt loc un perete despărțitor), un planșeu pe fiecare etaj și o încăpere pe celulă, prin aceeași construire ca [compartimentarea](space-layout.md). La reconstruire, fiecare element își păstrează ID-ul. Dacă nu s-a schimbat nimic de la ultima construire, nu se reconstruiește nimic.
- **Construiește** aplică și construiește acum și rămâne în modul de editare.
- **Renunță** iese fără să aplice nimic.

![Construită: pereți pe amprentă și pe cuțite, o încăpere pe celulă](shots/shell-built.webp)

Ca să revii, selectezi orice element construit de anvelopă și apeși <kbd>Tab</kbd>, sau folosești din nou unealta. Fiecare element știe pentru ce a fost construit: un perete, cuțitul sau latura lui; o încăpere, celulele ei.

**Modificate manual:** dacă editezi un element construit de anvelopă (redenumești un perete, îi schimbi tipul), următoarea construire întreabă mai întâi, ca la celulele unui notebook:

- *Înlocuiește (construiește-le din nou)* le construiește din nou din anvelopă, cu același ID; modificarea ta se pierde.
- *Le păstrez pe ale mele (așa cum sunt)* le lasă cum sunt, iar orice construire de după nu le mai atinge.
- <kbd>Esc</kbd> oprește: nu se aplică nimic.

![Un perete modificat manual: anvelopa întreabă înainte să-l construiască din nou](shots/shell-conflict.webp)

## Ce nu există încă

- Rolurile (deschis, vitrat) se stabilesc deocamdată doar în Python (`edge`); stilurile vin în etapa următoare.
- Un perete mutat manual e păstrat sau înlocuit; încă nu își mută cuțitul.
- Cuțitele merg doar pe x sau pe y.
- Se construiesc doar amprentele ortogonale. O latură înclinată e citită și semnalată, dar etajul acela nu se construiește.
- O latură se mută întreagă: încă nu poți muta doar o parte din ea.
- Împingerea și tragerea în 3D, acoperișurile în pantă (mansardele) și dublele înălțimi vin mai târziu.
- Schița corpului se editează deocamdată doar prin parametrii ei. Editarea în editorul de piese vine mai târziu.

În Python, `lapin.shell.get("Shell 1")` citește amprentele, cuțitele și celulele pe etaje; `.knife("x", axis="B", offset=1.2)` adaugă un cuțit, `.inputs(hall_w=1.5)` dă valorile din notebook, `.room("living", "Living", 28)` și `.assign("Ground floor", ["1.A", "1.B"], "living")` dau celule unei încăperi, `.needs("kitchen ~ living")` stabilește cerințele, `.build(on_conflict="keep")` răspunde la întrebare, iar `lapin.layout_from_shell("Shell 1")` returnează textul compartimentării din care construiește anvelopa; vezi [Scripturi Python](python.md).
