---
title: Scări și benzi rulante
order: 44
summary: Scări rulante și benzi rulante între două niveluri sau pe o lungime, din șase stiluri cu dimensiuni orientative după EN 115-1, cu grinda cu zăbrele, groapa, treptele sau paletele, balustradele și mâinile curente, golurile din plăci, simbolul din plan cu săgeata sensului, extras și IFC.
---

## Așezarea

**Architecture → Escalator** (<kbd>EK</kbd>) cere două clicuri în plan: capătul de jos al scării, apoi sensul în care urcă. Urcă de la nivelul planului la nivelul de deasupra; lungimea rezultă din diferența de nivel și înclinare, oricât de departe ar fi cele două clicuri. O bandă rulantă orizontală e atât de lungă cât sunt de departe clicurile.

Cât unealta e pornită, bara liniei de comandă și panoul de proprietăți arată **stilul** pe care îl pune:

| Stil | Lățime | Înclinare | Folosire |
|---|---|---|---|
| Scară rulantă 1000, 30° | trepte de 1000 mm | 30° | două persoane pe treaptă: magazine, gări, aeroporturi |
| Scară rulantă 800, 30° | trepte de 800 mm | 30° | birouri, magazine mai mici |
| Scară rulantă 600, 30° | trepte de 600 mm | 30° | unde rămâne puțin loc |
| Scară rulantă 1000, 35° | trepte de 1000 mm | 35° | mai abruptă și mai scurtă, până la 6 m diferență de nivel |
| Bandă rulantă 1000, orizontală | palete de 1000 mm | 0° | aeroporturi și coridoare lungi |
| Bandă înclinată 1000, 12° | palete de 1000 mm | 12° | cărucioare între două niveluri |

Toate dimensiunile sunt **orientative**: decid datele producătorului și EN 115-1.

## Părțile ei

O scară rulantă se construiește de la capătul de jos: o placă de palier (1 m), treptele orizontale (0,4 m fiecare, două implicit), curba spre porțiunea înclinată, porțiunea înclinată (diferența de nivel împărțită la tangenta înclinării) și la fel sus. Sub trepte e grinda cu zăbrele, cu capătul de jos într-o groapă sub placă; lângă trepte, plintele și capacele, apoi balustradele (sticlă sau metal) cu mâinile curente. O bandă rulantă are palete fără trepte.

![O scară rulantă în 3D, urcând la etaj prin golul ei](shots/escalator-3d.webp)

Plăcile se deschid singure pentru ea: placa de jos pentru groapă, placa de sus acolo unde ar lăsa deasupra treptelor mai puțin de 2,30 m liber. Când o muți, o rotești, o copiezi sau o schimbi, golurile o urmează; o placă desenată după ea se deschide cu **Floor openings** din proprietățile ei (sau **Architecture → Shaft openings**).

## În desene

![O scară rulantă în planul nivelului de jos: treptele până la planul de secționare, linia de rupere, restul deasupra, săgeata](shots/escalator-plan.webp)

Planul nivelului de jos desenează treptele până la planul de secționare, o linie de rupere, restul deasupra (overhead) și săgeata în sensul de mers (cu un cerculeț la coadă). Planul nivelului de deasupra desenează partea care se vede prin golul plăcii, până la palierul de sus, cu săgeata ei. Secțiunile și fațadele îi desenează corpul: grinda, treptele, balustradele și mâinile curente.

![Aceeași scară rulantă în planul nivelului de deasupra](shots/escalator-plan-upper.webp)

## Proprietăți, extras și IFC

![Proprietățile unei scări rulante: stilul, nivelurile, profilul și dimensiunile](shots/escalator-properties.webp)

Selecteaz-o ca să-i schimbi stilul, nivelul de jos și nivelul până la care urcă (sau **None: its own rise**, cu diferența de nivel scrisă în câmpurile ei). Profilul pe lungime e desenat deasupra dimensiunilor: diferența de nivel, lungimea și lățimea totală, înclinarea, lățimea treptei sau a paletei, capacitatea în persoane pe oră (tabelul din EN 115-1, orientativ) și treptele de pe porțiunea înclinată. Sub ele e spus ce cere EN 115-1: 35° doar până la 6 m diferență de nivel și 0,5 m/s, trei trepte orizontale peste 0,5 m/s sau peste 6 m, cel mult 0,75 m/s, o bandă înclinată peste 6° cel mult la 0,5 m/s.

Urmează câmpurile ei: înclinarea, lățimea treptei sau a paletei, treptele orizontale la fiecare capăt, sensul (sus sau jos), balustrada, înălțimea mâinii curente, înălțimea grinzii, adâncimea gropii, o diferență de nivel proprie, lungimea unei benzi orizontale și viteza. Trage de mânerul capătului de jos ca s-o muți și de cel de pe lungimea ei ca s-o rotești.

**Architecture → Escalator schedule** listează fiecare scară și bandă rulantă cu felul, lățimea, înclinarea, diferența de nivel, lungimea, viteza, capacitatea și nivelurile.

Fiecare are un tip făcut din fel, lățime și înclinare (Escalator 1000, 30°), comun celor la fel, așa că un articol de preț pus pe tip le prețuiește pe toate. În IFC e un **IfcTransportElement** cu tipul predefinit **ESCALATOR** sau **MOVINGWALKWAY**, al unui **IfcTransportElementType**, cu **Pset_TransportElementCommon**; golurile din plăci sunt IfcOpeningElement ale plăcilor. Lapin își citește înapoi propriul fișier ca scară rulantă nativă.
