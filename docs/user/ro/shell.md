---
title: Anvelopă
order: 46.5
summary: Modelezi o singură dată corpul clădirii, pe etaje, dintr-o piesă parametrică: amprenta fiecărui etaj e tăiată la înălțimea planului lui, urmează cotele etajelor, preia etajul de dedesubt până când retragi sau scoți o fațadă și se construiește în pereți, planșee și o încăpere pe etaj.
---

**Anvelopa** e corpul clădirii înainte de încăperi: câte o amprentă pe etaj, tăiată dintr-o piesă parametrică la înălțimea de secționare a planului fiecărui etaj. Rămâne doar în proiect și nu se scrie niciodată în IFC; pereții, planșeele și încăperile pe care le construiește sunt elemente obișnuite și se exportă ca de obicei.

Aceasta e prima parte a unei unelte mai mari. Ce merge acum: corpul, etajele lui, retragerile și consolele și construirea cu o încăpere pe etaj. Tăierea corpului în încăperi cu cuțite, alocarea încăperilor, Ajustarea și stilurile vin în etapele următoare; pașii lor se văd deja, estompați.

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

## Aplici, construiești, renunți

- **Aplică**, **Gata**, <kbd>Tab</kbd> sau <kbd>Esc</kbd> ies din modul de editare și aplică ce ai schimbat într-un **singur pas de anulare**. Anvelopa construiește pereți pe amprente, un planșeu pe fiecare etaj și o încăpere pe etaj, prin aceeași construire ca [compartimentarea](space-layout.md). La reconstruire, fiecare element își păstrează ID-ul. Dacă nu s-a schimbat nimic de la ultima construire, nu se reconstruiește nimic.
- **Construiește** aplică și construiește acum și rămâne în modul de editare.
- **Renunță** iese fără să aplice nimic.

Ca să revii, selectezi orice element construit de anvelopă și apeși <kbd>Tab</kbd>, sau folosești din nou unealta.

## Ce nu există încă

- Cuțitele, încăperile, rolurile, cerințele, Ajustarea și stilurile: etapele următoare. Deocamdată fiecare etaj se construiește ca o singură încăpere. Ca să împarți încăperile, folosește [compartimentarea](space-layout.md).
- Se construiesc doar amprentele ortogonale. O latură înclinată e citită și semnalată, dar etajul acela nu se construiește.
- O latură se mută întreagă: încă nu poți muta doar o parte din ea.
- Împingerea și tragerea în 3D, acoperișurile în pantă (mansardele) și dublele înălțimi vin mai târziu.
- Schița corpului se editează deocamdată doar prin parametrii ei. Editarea în editorul de piese vine mai târziu.

În Python, `lapin.shell.get("Shell 1")` citește amprentele pe etaje; vezi [Scripturi Python](python.md).
