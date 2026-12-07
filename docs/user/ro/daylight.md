---
title: Studii de lumină naturală
order: 58.5
summary: Orele de soare, factorul de lumină naturală și iluminarea în camere și pe fețele alese, calculate de motorul Lapin, desenate pe planuri și planșe, arătate în 3D, listate pe cameră și exportate în CSV. Valori orientative de proiectare.
---

**View → Daylight studies** calculează câtă lumină și cât soare primesc camerele. Un studiu pune o grilă de celule pe planul de lucru al fiecărei camere (implicit la 0,70 m peste pardoseală) și pe fețele elementelor alese (un teren, o fațadă, un acoperiș), apoi trimite raze din fiecare celulă spre model: pereți, plăci, acoperișuri, tocurile ferestrelor, clădirile vecine, terenul. Sticla lasă lumina să treacă după transmisia ei vizibilă.

Valorile sunt **orientative, de proiectare**, bune pentru a compara variante devreme: un cer și un soare geometrice, o singură reflexie afară și o reflexie medie în fiecare cameră. Nu sunt o simulare de conformitate (Radiance și uneltele asemănătoare modelează lumina în detaliu).

![Un studiu al factorului de lumină naturală și camerele lui](shots/daylight-dialog.webp)

## Un studiu nou

Alege o presetare din **New study…**; fiecare completează ce se calculează, ziua și o țintă, toate modificabile:

- **Ordinul MS 119/2014, art. 3**: cel puțin 1½ ore de soare în camerele de locuit la solstițiul de iarnă;
- **SR EN 17037, expunerea la soare (minim)**: 1,5 ore într-o zi între 1 februarie și 21 martie;
- **Factor de lumină naturală de 2 %** pe jumătate din fiecare cameră;
- **SR EN 17037, iluminare (minim)**: 300 lx pe jumătate din cameră, jumătate din orele de zi, într-o zi senină.

Aceste valori sunt doar punctul de plecare al presetărilor, marcate orientative: regulile care se aplică proiectului tău și metoda lor exactă de măsurare le verifici și le stabilești tu.

Apoi alegi:

- **Computes**: **Sun hours** (orele de soare direct), **Daylight factor** (% din lumina de afară sub un cer acoperit) sau **Illuminance** (lucși sub un cer senin, cu soarele).
- **Rooms**: toate camerele proiectului, toate camerele unui nivel sau camerele selectate. **Faces of → Use the selection** adaugă fețele elementelor selectate (cele întoarse în sus sau lateral; cele întoarse în jos rămân pe dinafară).
- **Day** și **Hours** (pentru orele de soare și iluminare), cu pasul de 5, 10 sau 15 minute; fiecare eșantion stă la mijlocul pasului. Orele de soare pot lua și un interval de zile (**to**, **every** n zile): fiecare celulă arată atunci media orelor pe zi.
- **Grid**: 100, 250, 500 sau 1000 mm. Grila pornește din originea proiectului, ca grilele camerelor vecine să se potrivească. Un studiu are cel mult 80.000 de celule.
- **Glass blocks the sun** (orele de soare): oprit implicit, deci soarele intră în cameră prin ferestre.
- **Rays** pe celulă (128, 256 sau 512) și **Reflectances** ale camerei (tavan 0,7, pereți 0,5, pardoseală 0,2 implicit) pentru factorul de lumină naturală și iluminare.
- **Target**: o celulă trece când atinge valoarea (o celulă de iluminare, pentru partea din orele de zi pe care o alegi); o cameră trece când partea din suprafața ei pe care o alegi trece (0: oriunde în cameră).

Soarele este al proiectului: Manage → **Location** stabilește locul, iar fusul orar și ora de vară îl urmează (fără loc, București).

## Rularea

**Run** calculează studiul. Un studiu mare durează: progresul se vede, iar **Cancel** îl oprește fără să schimbe nimic. Rezultatele rămân în proiect; nimic nu se recalculează singur. Când modelul sau studiul se schimbă, dialogul spune că rezultatele sunt **out of date**: rulează-l din nou.

Pentru fiecare cameră, tabelul dă **media**, **minimul** și **maximul**, **uniformitatea** (minim ÷ medie), partea din suprafață care atinge ținta și dacă trece. La factorul de lumină naturală și la iluminare, fiecare cameră arată și vitrajul (W), transmisia sticlei (τ), reflectanța medie (R) și componenta reflectată interior (IRC).

**Show in 3D** colorează celulele în vederea 3D, cu legenda în colț: cele zece culori Ladybug de la albastru la roșu (ore de soare 0–7 h, factor de lumină naturală 0–5 %, iluminare 0–2000 lx), sau verde și roșu când studiul are o țintă.

![Factorul de lumină naturală în 3D, cu acoperișul ascuns](shots/daylight-3d.webp)

## Pe planuri, planșe și extrase

Studiul se desenează pe planurile nivelului camerelor lui, pe pardoseala fiecărei camere, cu legenda și media fiecărei camere alături; fiindcă îl desenează motorul, un plan pus pe o planșă îl tipărește și el, inclusiv în PDF. Debifează **The map on its rooms' plans** ca un studiu să nu apară pe planuri; planurile arată studiul rulat ultimul.

![Orele de soare la solstițiul de iarnă, pe plan](shots/daylight-plan.webp)

Extrasul **Daylight by room** listează fiecare cameră a studiului rulat ultimul (sau a studiului numit în extras): aceleași valori ca în dialog. **CSV** scrie fiecare celulă: numărul, camera sau elementul, coordonatele, normala, valoarea și, cu o țintă, dacă trece.

## Cum se calculează

- **Orele de soare**: pentru fiecare eșantion de timp, o rază din celulă spre soare (până la 1500 m), numărată când soarele e deasupra orizontului, nu bate razant pe fața celulei și nu e oprit.
- **Factorul de lumină naturală**: razele celulei se împart pe jumătatea ei de cer (ponderate cu cosinusul), sub cerul acoperit standard CIE, a cărui strălucire crește de la orizont la zenit ca (1 + 2 sin α) / 3. O rază care ajunge la cer adaugă strălucirea peticului ei; una care ajunge la sol sub orizont adaugă lumina solului (reflectanța 0,2); una care întâlnește o suprafață exterioară adaugă lumina ei (reflectanța 0,2). Sticla de pe drum înmulțește cu transmisia ei vizibilă. Razele care se termină în camera celulei sunt lăsate **componentei reflectate interior**, calculată pentru toată camera cu formula BRE split-flux: IRC = τ W / (A (1 − R)) × (39 Rfw + 5 Rcw), unde W este suprafața vitrată, A toate suprafețele camerei, R reflectanța lor medie, Rfw cea a pardoselii și a jumătății de jos a pereților, Rcw cea a tavanului și a jumătății de sus a pereților, iar τ transmisia vitrajului.
- **Iluminarea**: aceleași raze sub cerul senin CIE al fiecărui eșantion de timp, scalat la lumina difuză a cerului senin, plus soarele direct prin sticlă și soarele reflectat de pardoseala camerei (după aceeași regulă split-flux). Valoarea unei celule este media ei pe orele de zi.

**Transmisia vizibilă a luminii** a unui material este valoarea sticlei lui: în **Materials**, completează **Light transmittance (VLT)** din datele producătorului. Fără ea, Lapin o ia din aspectul materialului (sticlă clară: 0,70).
