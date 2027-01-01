---
title: Încăperi și culorile lor
order: 45
summary: Pui încăperi cu un clic între pereți, le dai nume și numere și le colorezi sau hașurezi pe plan după funcțiune sau departament, cu o legendă.
---

## Cum pui o încăpere

Alege **Arhitectură → Încăpere** (<kbd>RM</kbd>) și dă clic într-un spațiu închis de pereți. Lapin găsește conturul încăperii între fețele pereților, ale pereților cortină și ale stâlpilor din jurul punctului. Ușile nu deschid încăperea: conturul se închide peste ele. Un stâlp din încăpere nu intră în aria ei.

Încăperea se ține după pereți. Muți un perete și încăperea crește sau scade odată cu el. Dacă un perete e șters și încăperea nu mai e închisă de nimic, păstrează conturul pe care îl avea, iar eticheta ei se face roșie. **Arhitectură → Actualizează încăperile** salvează conturul pe care îl găsesc încăperile acum.

Pe un plan cu [regiuni de plan](views.md#regiuni-de-plan), bara uneltei Încăpere arată **În regiune**: alege o regiune (cea selectată vine prima) și un clic pune încăperea doar în interiorul conturului ei, pe ce desenează regiunea: pe celălalt nivel pe care îl arată regiunea sau între pereții pe care îi taie secționarea ei proprie (încăperea unui mezanin peste încăperea de dedesubt). **Umple regiunea** pune o încăpere în fiecare spațiu închis de pereți din regiune care nu are încă una, într-un singur pas de anulare. O încăpere care ar ieși din contur e refuzată, nu tăiată.

Pentru un spațiu care nu e închis de pereți peste tot, cum e o terasă sau un capăt al unui spațiu deschis, folosește **Încăpere după contur** și dă clic în colțurile lui. Încăperea aceasta păstrează conturul pe care îl desenezi.

![Un plan cu două încăperi colorate după funcțiune și legenda culorilor](shots/rooms-plan.webp)

Laturile unei încăperi desenate pot fi curbe, ca ale unui planșeu: bara lui **Room by outline** desenează un **Polygon** ale cărui laturi pot fi arce (**Arcs (Space)**), un **Rectangle** sau un **Circle**, iar clicul dreapta pe încăperea selectată oferă **Make arc**, **Make straight**, **Fillet corner…** și **Chamfer corner…**. Aria și perimetrul ei se măsoară pe arcele adevărate, iar în IFC profilul spațiului este curba adevărată. O încăpere găsită din pereții ei îi urmează, așa că conturul ei nu se editează astfel.

**Modifică → Împarte elementul** taie o încăpere desenată în două după o linie de două puncte: partea pe care dai clic rămâne încăperea, cealaltă e o încăpere nouă cu următorul număr al nivelului, iar ariile lor fac cât încăperea. **Modifică → Taie/Prelungește elemente** o taie după o limită dreaptă. O încăpere găsită din pereții ei se împarte în schimb cu o linie de separare.

![O încăpere desenată cu o latură curbă și un colț racordat, o încăpere rotundă și un balcon cu fața curbă](shots/rooms-curved.webp)

## Linii de separare a încăperilor

O bucătărie deschisă spre living, cele două capete ale unui hol, palierul unei galerii: spații fără perete între ele care trebuie totuși să fie încăperi separate. **Arhitectură → Separare încăperi** (<kbd>LS</kbd> pentru o linie) desenează o linie care mărginește încăperile cum ar face-o un perete, fără corp: o **linie** (înlănțuită, fiecare clic e începutul următoarei; cu **Arc** în bara liniei de comandă e un arc: începutul, sfârșitul, un punct prin care trece), o **polilinie** (colțurile ei, apoi <kbd>Enter</kbd>), un **dreptunghi** (două colțuri opuse: zona din interior devine o încăpere a ei) sau un **cerc** (centrul, un punct pe el). Desenează-o de la perete la perete; un capăt care se oprește la un fir de fața peretelui se închide totuși pe ea.

![O bucătărie deschisă spre living, despărțite de o linie de separare, fiecare încăpere cu aria ei](shots/room-dividers.webp)

Încăperile din jur își găsesc imediat conturul din nou, fără **Actualizează încăperile**: o încăpere de 6 × 4 m tăiată de o linie pe mijloc devine două încăperi de 3 × 4 m, fiecare cu aria, eticheta și finisajul ei; pune o încăpere de cealaltă parte cu **Încăpere**. Selectezi linia și îi tragi de mânere (capetele unei linii, colțurile și laturile unei polilinii, centrul și raza unui cerc, capetele și mijlocul unui arc) sau o ștergi, și încăperile urmează: ștearsă, încăperea e din nou întreagă. Încăperile de o parte și de alta se întâlnesc exact pe linie, așa că ariile lor se adună la încăperea întreagă. O linie care se oprește în mijlocul unei încăperi nu mărginește nimic și nu schimbă nimic.

![Linia de separare selectată, capătul ei de est tras un metru spre sud: bucătăria și livingul urmează](shots/room-divider-grips.webp)

O linie de separare mărginește pardoseala, dar nu este un perete: **finisajul pereților** unei încăperi și **plinta** ei se opresc acolo unde o întâlnesc și merg doar de-a lungul pereților, iar cantitățile finisajului (tencuială, faianță, vopsea) nu includ lungimea liniei. Finisajul pardoselii acoperă în continuare toată încăperea, până la linie.

În planurile nivelului ei se desenează ca o linie subțire întreruptă; nu are corp, așa că vederea 3D, secțiunile și cantitățile clădirii o lasă deoparte (lungimea ei e în cantitățile ei). Și desenul 2D devine linii de separare: **Desen → Convertește → Convertește în…**, **Room separation lines**. În IFC este un **IfcVirtualElement** (BOUNDARY în IFC 4.3) cu linia ca o curbă FootPrint, pe care Lapin o citește înapoi ca linie de separare.

## Proprietățile unei încăperi

Selectezi o încăpere cu un clic pe eticheta ei sau oriunde în interiorul ei. În panoul de proprietăți:

- **Nume** și **Număr.** Încăperile noi sunt numerotate pe niveluri: 101, 102… la parter. Numele încăperii e cel al funcțiunii până îi dai unul al tău; golit, revine la funcțiune.
- **Funcțiune**, **Departament** și **Finisajul pardoselii.** Scrii ce vrei sau alegi o valoare pe care o au deja alte încăperi.
  Lăsat gol, **Finisajul pardoselii** unei încăperi finisate este pardoseala finisajului ei (materialul stratului de sus, arătat estompat în câmp): eticheta, formulele și documentele ei citesc `{finishFloor}` astfel până scrii unul al tău.
- **Utilă**: dacă încăperea intră în aria utilă a [sintezei clădirii](#sinteza-cladirii). Goală, decide funcțiunea: camerele tehnice, ghenele și circulațiile nu sunt utile decât dacă alegi **da**; orice altă încăpere este, decât dacă alegi **nu**.
- **Înălțime.** Gol înseamnă înălțimea nivelului.
- **Tavan**: ce e tavanul încăperii. **placa de deasupra** (implicit) o măsoară până la placă, sub straturile de tavan ale finisajului ei. **tavanul fals** ia tavanul fals de deasupra încăperii, când are unul ([Tavane false](ceilings.md)): **Înălțimea tavanului finit** a încăperii e intradosul tavanului fals peste pardoseala ei finită, volumul merge până la el, iar finisajul pereților pus să urce până la tavan se oprește sub el (straturile de tavan ale finisajului rămân sub placă, în plenum).
- **Culoare proprie** și **Hașură proprie** înlocuiesc schema de culori doar pentru această încăpere, iar **Opacitate proprie** opacitatea culorii ei (gol: ca în schemă).

Cantitățile de dedesubt arată aria netă a încăperii (fără stâlpi; cu un finisaj, la finisaj: vezi [Finisajele încăperilor](#finisajele-incaperilor)), perimetrul și volumul ei. Ca să muți eticheta, trage de punctul de pe ea.

![Proprietățile unei încăperi](shots/room-properties.webp)

## Uși și ferestre din încăpere

Poți alege ușile și ferestrele unei încăperi chiar din încăpere. Bifează **Uși și ferestre din încăpere** în proprietățile ei; implicit e oprită. Un plan mic numerotează laturile încăperii. **Adaugă ușă** sau **Adaugă fereastră** adaugă un rând în care alegi tipul, latura și **Offset**-ul față de mijlocul laturii, iar la fereastră și **Parapetul**.

Fiecare rând face o ușă sau o fereastră obișnuită în peretele de pe acea latură: se selectează, se întoarce, intră în extrase și se exportă ca oricare alta, iar așezarea ușilor pe pereți merge ca înainte. Ușa se deschide spre încăpere. Dacă debifezi opțiunea, încăperea își scoate ușile și ferestrele și păstrează lista; dacă o bifezi din nou, revin. Deocamdată merg doar pe pereți drepți.

O [compartimentare](python.md#celule-de-compartimentare) completează aceste liste după funcțiunea fiecărei încăperi și după regulile ei: le schimbi aici ca la orice încăpere; când casa se reface, o ușă mutată sau întoarsă rămâne unde ai pus-o, iar un rând adăugat rămâne.

Într-un [tip de apartament](groups.md), aceste uși și ferestre merg cu camera: fiecare instanță le are pe ale ei în peretele de pe latura aceea, fie că peretele ține de apartament, fie de clădire. Unde niciun perete nu poate primi una, rândul ei îți spune.

![Ușile și ferestrele unei încăperi, după tip și latură](shots/room-openings.webp)

![Ușa și fereastra în plan: ușa se deschide spre încăpere](shots/room-openings-plan.webp)

## Spații exterioare

O terasă, logie, balcon sau pridvor făcut de o [compartimentare](python.md#celule-de-compartimentare) e un **spațiu exterior**: o încăpere exterioară în IFC, numărată separat de aria utilă. Proprietățile lui îi țin setările proprii, iar schimbarea uneia reface ce are, într-un singur pas de anulare:

- **Spațiu exterior**: terasă, logie, balcon sau pridvor.
- **Acoperit**: sub placa etajului de deasupra (o logie) sau deschis spre cer.
- **Placa de sub el**: tipul de placă al clădirii (*a clădirii*, o logie), o placă proprie (*proprie*: gresie pe șapă în pantă peste beton, un pridvor sau un balcon), o terasă peste o încăpere (*acoperiș*: cu hidroizolație și termoizolație) sau *niciuna*.
- **Pantă spre sifon (%)**: șapa are pantă spre un sifon lângă latura liberă.
- **Laturile libere**: o *balustradă* sau un *parapet* pe laturile spre exterior (nu pe cele lipite de casă), sau *niciuna*, la **Înălțimea parapetului sau a balustradei**.

Straturile și înălțimile sunt orientative: verifică-le după normativul tău. Când casa se reface, păstrează ce ai setat aici, dacă regulile compartimentării nu spun altceva.

## Eticheta încăperii

**Arhitectură → Eticheta încăperii** (sau **Eticheta încăperii…** în proprietățile unei încăperi) alege ce arată eticheta fiecărei încăperi în planuri, rând cu rând: numele, numărul, funcțiunea, departamentul, aria, aria brută, perimetrul, înălțimea, volumul sau finisajul pardoselii, ori un text al tău. Primul rând e îngroșat. **Standarde de desen → Etichete** arată aceeași etichetă ca text: `{name}|{number}|{area}`.

![Dialogul Eticheta încăperii](shots/room-tag.webp)

Un rând poate arăta și parametrii proprii ai încăperii, ai nivelului ei și ai proiectului: lista îi oferă la **Parametri**, **Nivelul lui** și **Proiectul** de îndată ce o încăpere îi are. Parametrul unui nivel e citit de toate încăperile de pe el: dă nivelului un parametru *code* = K1, iar rândul `{storey.code}.{number}` al unei încăperi scrie *K1.1*; schimbă-l în K2 și toate etichetele urmează. Un parametru al încăperii poate fi calculat dintr-o formulă din ele (*Room index* = `{storey.code}.{Hall}.{Flat}.{number}`), iar extrasul încăperilor are câte o coloană pentru fiecare parametru al încăperilor: vezi [Parametri calculați prin formule](interface.md#texte-calculate).

**Etichete compacte, zecimale, scări și straturi DXF.** Deasupra rândurilor:
- **Distanța între rânduri**: de la un rând la următorul, în înălțimi de text. Lapin desenează 1,5; 1,0–1,2 dă o etichetă compactă.
- **Zecimalele ariei**: 0, 1 sau 2 (*4 m²*, *4,3 m²*, *4,36 m²*). **Ca rotunjirea ariilor din proiect** urmează **Gestionare → Standarde de desen → Proiect → Rotunjirea ariilor**, care rotunjește întâi la 0,1, 0,5 sau 1 m². Amândouă: aria se rotunjește la pas, apoi se scrie cu aceste zecimale.
- **Separatorul zecimal**: **Virgulă** scrie *4,36 m²*, ca în țările nordice și în cea mai mare parte a Europei. Schimbă aria, perimetrul, înălțimea și volumul din etichetă; o formulă din etichetă le citește în continuare ca numere.

Fiecare rând are scările lui, **Arătat de la 1:** … **până la 1:** (gol: oricare). De exemplu: numărul mereu, numele până la 1:200, aria până la 1:100. Eticheta arată atunci doar numărul la 1:500, numărul și numele la 1:200 și toate trei la 1:100 și mai mare, și se schimbă singură când schimbi scara vederii. **Fiecare rând pe stratul lui DXF** pune textul fiecărui rând pe un strat numit după câmpul lui: *ROOM-TAG-NUMBER*, *ROOM-TAG-NAME*, *ROOM-TAG-AREA* (*ROOM-TAG-LINE4* pentru un text al tău). Un strat scris la **Strat DXF** are prioritate pentru acel rând. Fără ele, textele rămân pe *TEXT*, ca înainte. Ecranul, planșele, PDF-ul și DXF-ul arată aceeași etichetă.

![Eticheta încăperii: o etichetă compactă, cu aria la o zecimală și virgulă](shots/room-tag-format.webp)

**Desenat ca** un simbol al tău, eticheta arată cum ai desenat-o: casete, linii și texte care țin câmpurile (`{storey.code}.{number}`, `{name}`, `{area}`, `{Floor finish}`). Desenează-l în **Simboluri…**, apoi alege-l la **Desenat ca**; **Rândurile de mai jos** te întoarce la rânduri. Vezi [O etichetă desenată ca simbol](drafting.md#o-etichetă-desenată-ca-simbol).

![Eticheta unei încăperi desenată ca simbol propriu](shots/room-tag-symbol.webp)

## Rotunjirea ariilor

Încăperile își arată aria la sutimea de metru pătrat. **Gestionare → Standarde de desen → Proiect → Rotunjirea ariilor** o rotunjește în schimb la **0,1 m²**, **0,5 m²** sau **1 m²**, jumătatea în sus, cum scriu țările nordice ariile încăperilor (12,27 m² devine 12,5 m² la 0,5 și 12 m² la 1). Se aplică oricărei arii de încăpere pe care o arată Lapin: etichetele din planuri și planșe, legenda culorilor și dialogul Culorile încăperilor, extrasul de încăperi, ariile de pardoseală din cantitățile unei încăperi și ariile pe care le completează un document. Fiecare încăpere se rotunjește separat, iar un total adună încăperile rotunjite, așa că coloana extrasului dă totalul ei. Modelul păstrează aria exactă: fișierul IFC, volumele și celelalte cantități nu se rotunjesc niciodată. Într-un proiect în picioare, pasul e în picioare pătrate.

## Culorile încăperilor

**Vedere → Culorile încăperilor** colorează încăperile unui plan. Alege o schemă, alege în **Colorează după** ce anume colorează (**Funcțiune**, **Nume**, **Departament**, **Număr** sau **Finisajul pardoselii**) și alege schema la **Planul acesta arată**. Fiecare valoare pe care o au încăperile primește un rând cu:

- o **Culoare** și **Opacitatea** ei (0–100 %; gol înseamnă opacă): sub 100 % liniile planului se văd prin ea, ceea ce ține planul ușor de citit pe fundalul întunecat al temei închise,
- o **Hașură** din modelele proiectului, cu scara ei (**Scalează**) și culoarea liniilor (**Cerneală**),
- și o previzualizare a felului în care arată.

**Completează culorile lipsă** dă fiecărei valori fără culoare una dintr-o paletă discretă. **Nou** și **Duplică** fac alte scheme, de exemplu una pentru prezentarea la client și una pe departamente.

![Dialogul Culorile încăperilor](shots/room-colors.webp)

Culorile se desenează sub pereți, sub mobilier și sub deschiderile ușilor, așa că planul rămâne ușor de citit. Se tipăresc pe planșe și intră în exporturile PDF și DXF; PDF-ul le păstrează opacitatea, DXF-ul le desenează opace. Un plan nou nu arată culorile încăperilor până nu îi alegi o schemă, în **Culorile încăperilor** sau în proprietățile planului.

## Legenda culorilor

**Adnotări → Legenda culorilor**: dă clic pe plan unde vrei legenda. Ea listează culorile pe care le folosesc încăperile planului, cu numele lor, și urmează orice schimbare a schemei. O muți cu **Mută**.

## Planuri de arii

Autorizațiile de construire se verifică adesea pe arii care nu sunt ariile utile ale încăperilor: aria construită până la fața exterioară a pereților, aria pentru CUT/POT din care se scad scările și ghenele. **Planurile de arii** le țin ca arii proprii, în **scheme de arii** independente una de alta și de încăperi.

- **Arhitectură → Scheme de arii** arată schemele. Un proiect nou are două: **Gross floor area** (tipurile Gross, Shared, Open) și **FAR area** (Counted, Exempt: stair, Exempt: lift shaft, Exempt: service shaft, Exempt: plant room, Exempt: shelter, Void). **Nou** și **Duplică** fac altele (de exemplu aria utilă închiriabilă). Numele schemelor și ale tipurilor sunt ale tale: le poți scrie în română.
- Fiecare schemă are **tipurile** ei. Un tip **se socotește ca** Socotite, Scutite sau Excluse și are culoarea și hașura lui. Redenumești un tip și ariile lui îl urmează.
- **Plan de arii nou** face un plan al nivelului curent care arată ariile acelei scheme (un plan pe schemă și pe nivel). Încăperile nu se desenează în el. Orice plan poate deveni plan de arii din proprietățile lui (**Plan de arii pentru**).

Într-un plan de arii:

- **Arhitectură → Arie** (<kbd>AA</kbd>): un clic în interiorul clădirii. Conturul ariei se găsește din pereții exteriori din jurul clicului, pe fața aleasă în bara uneltei: **Fața exterioară**, **Axă** sau **Fața interioară**. Pereții despărțitori din interior nu o împart. Aria rămâne pe pereți: muți un perete și aria îl urmează. Dacă pereții dispar, își păstrează ultimul contur și eticheta se face roșie.
- **Arie după contur** desenează o arie colț cu colț (un balcon, un gol, o ghenă scutită).
- Ariile din scheme diferite se pot suprapune; fiecare plan arată doar schema lui. Tipul unei arii se alege în proprietățile ei.
- Fiecare arie se umple cu culoarea tipului ei și primește o etichetă cu numele și aria. Eticheta e a schemei (**Etichetă** în Scheme de arii), cu câmpuri ca `{name}`, `{number}`, `{areaType}`, `{area}`, `{perimeter}` și formule `{= …}`.
- **Legenda ariilor**: un clic unde stă. Arată tipurile folosite pe plan cu totalurile lor, apoi totalurile socotit, scutit și exclus (scutitul și ca procent din socotit) și verificările schemei, îndeplinite (✓) sau nu (✗).

**Verificările** sunt formule cu `counted`, `exempt`, `excluded` și `total` care trebuie să fie adevărate. Schema FAR area pornește cu *Exempt areas up to 30 % of the counted area*: `exempt <= 0.3 * counted`. Le schimbi în Scheme de arii.

**Extrasul ariilor** (din Scheme de arii, sau din lista de extrase noi a navigatorului proiectului) arată ariile unei scheme pe niveluri și tipuri, cu totalul fiecărui nivel, totalurile pe tip și pe categorie, procentul scutit și verificările. Numele, numerele și tipurile scrise în el ajung în arii. Ariile se rotunjesc cum rotunjește proiectul ariile încăperilor.

În exportul IFC fiecare arie e un IfcSpace (GFA pentru o schemă marcată **Arie construită în IFC**, altfel definit de utilizator), cu cantitățile ei și setul Lapin_Area (schema, tipul, categoria). Fiecare schemă e un IfcZone care îi grupează ariile.

![Un plan de arii FAR: aria socotită, o scară scutită, legenda cu verificarea ei](shots/area-plan.webp)

![Fereastra Scheme de arii](shots/area-schemes.webp)

### Teren, coeficienți și ținte

Nimic din reguli nu e fixat: fiecare schemă își calculează totalurile și țintele cu formule pe care le scrii tu, pentru că regulile diferă de la o țară la alta și de la o primărie la alta. Le poți pune din prima zi a proiectului, înainte să existe vreun plan, iar fiecare schimbare a modelului se verifică față de ele.

În **Scheme de arii**, la **Teren și ținte**:

- **Suprafața terenului**: o scrii, sau alegi o parcelă desenată pe un teren (Sit → Parcelă). O schemă legată de o parcelă o urmează când parcela se schimbă.
- **Coeficienți**: valori ale tale, fiecare cu un nume pe care îl folosesc formulele, de exemplu `maxFar` 1,50 (CUT), `exemptCap` 0,30 și `maxCoverage` 0,40 (POT).
- **Plafon**: un plafon pe un singur statut (de obicei Scutite), scris ca formulă, de exemplu `exemptCap * farArea`. Partea din acel statut până la plafon este `within`; partea de peste plafon este `overflow`, pe care un total o poate socoti în altă parte.
- **Totaluri**: sumele proprii ale schemei, de exemplu `far = counted + overflow`.
- **Ținte**: ce e **admis** și ce e **folosit**, amândouă formule, de exemplu *Max FAR area*: admis `maxFar * site`, folosit `far`. Fereastra arată fiecare țintă îndeplinită (✓) sau nu (✗) și cât a rămas.
- **Amprenta la sol**: conturul clădirii la parter, luat din pereți (fără gard sau zid de grădină, ca în [Sinteza clădirii](#sinteza-cladirii)). Dacă bifezi **Amprentă** la un tip de arie, se folosesc în schimb ariile acelui tip (de exemplu pentru o consolă). Procentul de ocupare (POT) este atunci `footprint / site`.

Formulele pot folosi `counted`, `exempt`, `excluded`, `total`, `areas` (câte sunt), totalul unui singur tip ca `type.Exempt_stair` (numele tipului, cu liniuță jos în locul spațiilor și semnelor), `site`, `footprint`, coeficienții, totalurile și țintele după nume (`farArea`, `farArea.used`, `farArea.remaining`) și, când schema are un plafon, `pool`, `overflow` și `within`. O formulă se poate scrie simplu sau ca `{= …}`. Verificările pot folosi aceleași nume: `far <= farArea`. O formulă care nu se poate citi, folosește un nume necunoscut sau se referă la ea însăși este refuzată, iar mesajul o numește.

**Dintr-un șablon…** face o schemă gata făcută. *FAR with an exempt pool (Turkey, indicative)* urmează o regulă reală: balcoanele, ghenele și golurile de galerie sunt scutite doar până la 0,30 × aria CUT permisă, ce depășește se socotește în CUT, iar unele folosințe de la subsol nu intră în niciuna. Este doar un exemplu: verifică-i coeficienții și formulele după regulamentul tău.

**Extrasul ariilor** dă suprafața terenului, amprenta, coeficienții, plafonul și depășirea, și totalurile. Pentru fiecare țintă arată ce e folosit, apoi **Allowed** (admis), **Remaining** (rămas) și **Status** (OK / NOT MET). O legendă de arii adaugă suprafața terenului, plafonul, totalurile și fiecare țintă (de exemplu *✓ Max FAR area: 980.00 m² of 1500.00 m² (520.00 m² left)*). Țintele și verificările acoperă întotdeauna toată clădirea. În IFC, IfcZone-ul schemei poartă setul Lapin_AreaScheme, cu suprafața terenului, amprenta, coeficienții, plafonul și depășirea, totalurile și, pentru fiecare țintă, valorile admis, folosit și rămas și starea ei. Zona se scrie chiar înainte ca schema să aibă vreo arie.

![Teren și ținte în Scheme de arii: șablonul turcesc cu țintele lui](shots/area-targets.webp)

### Pereți după rol, grupuri și ajustări

**Pereți după rol.** Regulamentele măsoară adesea fiecare perete altfel: fațadele la fața exterioară, pereții comuni sau de la limita proprietății la axă, gardurile și zidurile de sprijin deloc. Alege **După rolul peretelui** în bara uneltei Arie (sau ca **Fața peretelui** a ariei): fiecare perete exterior din jurul clicului se măsoară atunci la fața pe care schema o dă rolului lui.

- **Rolul în arii** al unui perete e în proprietățile lui: **Exterior**, **Interior**, **Comun sau la limită** sau **Incintă (gard, zid de sprijin)**. Lăsat automat, se calculează de fiecare dată și se arată ca *Automat (Exterior)*: un perete cu IsExternal bifat e exterior, un zid de sprijin sau un parapet, ori un perete cu teren liber de ambele părți (un gard), e de incintă, un perete de-a lungul marginii parcelei e comun, un perete pe conturul exterior al clădirii e exterior, restul sunt interioare. Un tip de perete poate da un rol tuturor pereților lui (un tip de perete comun, un tip de gard).
- În **Scheme de arii**, la **Pereți după rol**, schema spune la ce față se măsoară fiecare rol: fața exterioară, axă, fața interioară sau ignorat. Implicit pereții exteriori merg la fața exterioară, cei comuni la axă, cei interiori și de incintă se ignoră. Două regulamente înseamnă două scheme; pereții rămân cum sunt.
- Un perete ignorat nu închide nimic, deci un gard care atinge două clădiri nu le mai unește într-o singură arie.
- Ca să scoți un perete din orice căutare de contur, oricare ar fi fața ariei, pune-i rolul **Incintă**.

**Grupuri.** Fiecare clădire de la parter e un grup, numerotat de la vest la est (*Building 1*, *Building 2*); o arie se socotește în clădirea în care stă, pe orice nivel. În Scheme de arii, la **Grupuri**, dai unei clădiri un nume propriu sau adaugi grupuri ca *Garaj* ori o etapă, și scrii unul în **Grupul** unei arii (în proprietățile ei sau în coloana Group a extrasului; golit, aria revine la clădirea ei). Când ariile unei scheme sunt în două grupuri sau mai multe, **extrasul ariilor** le arată grup cu grup, cu nivelurile și tipurile sub fiecare, cu totalurile și amprenta fiecărui grup, apoi totalurile terenului. Formulele citesc totalurile unui grup alături de ale terenului: `Building_1.counted`, `Building_2.footprint`, `Garaj.type.Counted`; o țintă ca *amprenta maximă a clădirii 1* are admis `300`, folosit `Building_1.footprint`. CUT-ul, POT-ul și țintele terenului rămân ale întregului teren. În IFC grupul ariei e în Lapin_Area, iar fiecare grup e un IfcZone în zona schemei lui.

**Ajustări.** Pentru cazurile speciale păstrezi conturul automat și îl ajustezi: selectezi aria, apoi **Adaugă la arie** (o consolă care se socotește) sau **Scade din arie** (un gol, o ghenă) și desenezi zona peste conturul ei sau lipită de el. Conturul final al ariei e cel automat cu zonele adăugate și fără cele scoase, și urmează în continuare pereții. Proprietățile ariei arată automat + ajustare = final, cu **Resetează la automat**. Eticheta adaugă o linie *adjusted: …* (sau folosești `{areaAuto}`, `{areaAdjust}` și `{adjusted}` în eticheta schemei), extrasul adaugă coloanele **Automatic** și **Adjustment**, iar totalurile, verificările și țintele folosesc aria finală. Dacă pereții se mută așa încât o zonă nu mai atinge conturul, eticheta ariei se face roșie până o verifici.

![O arie ajustată de mână: o ghenă scoasă, eticheta o spune](shots/area-adjusted.webp)

## Sinteza clădirii

**Proiect → Sinteza clădirii** (și în **Arhitectură → Arie**, sub **Scheme de arii**) adună cifrele cerute de o autorizație de construire, calculate din model la fiecare schimbare și niciodată stocate. Fiecare cifră spune cum a fost măsurată; scrie o valoare peste una și ea e marcată **Introdusă** (golește-o și revine valoarea măsurată). Regulile diferă de la o țară la alta: ce se numără și unde stabilești tu, iar setările de sub cifre sunt doar un punct de plecare.

- **Amprentă**: proiecția verticală pe teren a nivelurilor supraterane, până la fața exterioară a pereților (PN-ISO 9836). Părțile subterane, treptele și rampele exterioare și balcoanele deschise sunt lăsate deoparte, dacă nu le bifezi. Alături, amprenta din schemele de arii ([Teren, coeficienți și ținte](#teren-coeficienti-si-tinte)); **Procentul citește** alege pe care o folosește procentul de ocupare. Un gard sau un zid de grădină desenat din pereți nu e clădirea: pe un nivel cu încăperi, un perete care nu închide niciuna e lăsat deoparte din amprentă și din aria desfășurată (amândouă o spun), la fel un perete cu rolul de arie **site**; dă pereților unei anexe fără încăperi rolul **external** ca să fie numărați.
- **Aria desfășurată**: fiecare nivel până la fața exterioară a pereților, însumate, cu cifra fiecărui nivel dedesubt. Subsolurile, podurile (mansardele) și garajele subterane intră, dacă nu le debifezi; terasele, balcoanele și logiile nu intră, dacă nu le bifezi. Un nivel aflat mai mult de jumătate sub cota terenului de referință e subsol; unul numit attic, loft, pod sau mansardă e mansardă; un subsol ale cărui încăperi sunt mai ales garaje e garaj subteran.
- **Aria utilă**: încăperile utile, până la fețele lor finite. Proprietatea **Utilă** a unei încăperi spune da sau nu; lăsată goală, decide funcțiunea, iar **Neutile după funcțiune** listează funcțiunile care nu sunt utile (la început Technical, Circulation, Shaft).
- **Arii exterioare**: terasele, balcoanele, logiile și pridvoarele ([spații exterioare](#spatii-exterioare)) și balcoanele desenate, separat de aria utilă.
- **Volum brut**: conturul fiecărui nivel până la nivelul următor (cel de sus până la înălțimea lui, cel de sub un acoperiș în pante până la talpa șarpantei), plus spațiul de sub planurile acoperișurilor în pante.
- **Înălțimile** de la **Cota terenului de referință**: o cotă pe care o scrii (față de ±0,00) sau baza unei uși pe care o alegi (intrarea principală). **Înălțimea coamei** merge până la cel mai înalt punct al acoperișurilor, **Înălțimea la cornișă** până unde un acoperiș în pante întâlnește fața exterioară a pereților (vârful unui acoperiș terasă), **Înălțimea la atic** până la vârful pereților de tip atic (parapet); **Înălțimea merge până la** alege care dintre ele e **Înălțimea clădirii**.
- **Niveluri supraterane** și **subterane**, numărate față de cota terenului de referință.
- **Cea mai mică** și **cea mai mare pantă a acoperișului**: pantele streașinilor fiecărui acoperiș; un acoperiș terasă contează 0°, iar unul importat e citit din fețele lui.
- **Suprafața terenului** (scrisă aici sau o parcelă; goală, terenul primei scheme de arii, altfel prima parcelă a proiectului) și **Procentul de ocupare**, amprenta ÷ teren.

**Extrasul sintezei clădirii** face un extras cu aceleași cifre (și în lista de extrase noi din browserul proiectului): îl pui pe o planșă sau îl exporți în CSV ori într-un registru de calcul, ca pe orice extras. Un număr scris în coloana **Valoare** a lui e pus peste cifră. Formulele schemelor de arii citesc cifrele ca `building.` urmat de numele cifrei: `building.coverage <= maxCoverage`, `building.height <= maxHeight`, `building.footprint`, `building.grossArea`, `building.usableArea`, `building.volume`, `building.storeysAbove`. La exportul IFC, IfcBuilding poartă setul **Lapin_BuildingSummary** cu fiecare cifră care are o valoare (unghiurile în radiani), punctul până la care merge înălțimea și numele celor introduse de mână. Elementele unui IFC importat sunt citite așa cum sunt; nu li se adaugă nimic.

![Sinteza clădirii: cifrele, cum e măsurată fiecare, comutatoarele](shots/building-summary.webp)

## Compartimentare: încăperi pe axe

**Arhitectură → Compartimentare** (SY) schițează încăperile unei case înainte să existe vreun perete, apoi le construiește; [Compartimentare](space-layout.md) o arată pas cu pas, cu imagini. Planul se estompează, compartimentarea se desenează peste el, iar comenzile ei iau locul Proprietăților; **Done** (sau Esc) o închide. **Compartimentare nouă** pornește de la trei travei pe două (axele A–D, 1–3) cu programul unei case mici și parterul ca o singură încăpere de tăiat. Compartimentarea se păstrează în proiect ca un text scurt (același text ca într-o celulă de compartimentare a unui notebook, vezi Python): fiecare gest e un pas pe care **Anulare** îl ia înapoi.

- **Aranjează**: tragi o linie dintre două încăperi ca s-o muți (una crește, cealaltă scade; se oprește unde începe o a treia); tragi o încăpere peste alta de mărime apropiată ca să le schimbi; clic pe o încăpere o selectează.
- **Taie**: desenezi o linie peste o încăpere. Se prinde de cea mai apropiată axă (un perete structural) sau de modulul de 10 cm și împarte încăperea; partea mai mică devine încăperea aleasă din program (alegi *Kitchen*, apoi o tai din living) sau o încăpere nouă.
- **Pictează** și **Șterge**: pătrate (de la 0,30 la 1,20 m) adăugate încăperii selectate sau scoase din orice încăpere, pentru forme în L și T.
- **Linii**: clic pe o linie ca să-i dai un rol (perete de anvelopă, structural, compartimentare, deschis, vitrat, balustradă); cu Shift, toată limita dintre cele două încăperi; *Din cod* o readuce la rolul dat de compartimentare (conturul perete de anvelopă, o linie pe axă structural, celelalte compartimentări).
- **Programul**: fiecare încăpere cu aria ei între linii față de țintă (roșie când diferă cu peste 15 %). Butonul pătrat îi **plasează** blocul: dimensionat după aria țintă, se așază pe celulele libere unde dai clic (o terasă lângă casă). Lacătul **blochează** o încăpere: niciun gest n-o mută, nici Ajustează (cuvântul `locked` pe rândul ei din text).
- **Etaje**: o filă pe etaj; **+ Etaj** adaugă unul deasupra, cu scara unde este și restul o încăpere de tăiat. Etajul de dedesubt apare ca o fantomă punctată, ca să suprapui băile și pereții. Scara e un singur bloc pe toate etajele: mutată pe unul, se mută pe toate.

Sub program: ariile încăperilor și ale spațiilor exterioare ale etajului, silueta (conturul clădirii), terasele lăsate de etajul de deasupra și consolele peste etajul de dedesubt, avertismentele compartimentării. **Construiește** face pereții, planșeele, încăperile și spațiile exterioare, scara, ușile și ferestrele și acoperișul ales alături (*Fără acoperiș* dacă nu alegi unul); reconstruite după o schimbare, își păstrează ID-urile. **Ajustează** propune liniile mutate spre aria țintă a fiecărei încăperi, păstrând cine cu cine se învecinează: propunerea e desenată punctat până o **Accepți** sau **Renunți** la ea.

Într-un notebook, o celulă de compartimentare arată același desen și aceleași unelte: fiecare gest rescrie textul celulei, **Anulare** de sub ea dă înapoi, **Text** deschide textul.

## Cotele încăperilor

**Annotate → Room dimensions** (<kbd>ID</kbd>) cotează dintr-o dată interiorul încăperilor de pe un plan. Fiecare latură a unei încăperi primește un lanț de cote aliniat, chiar în interiorul ei. Lanțul are câte un punct la fiecare colț al laturii și la golurile fiecărei uși și ferestre din ea.

- Cu încăperi selectate, se cotează doar acelea. Cu o [regiune de plan](views.md#regiuni-de-plan) selectată, se cotează încăperile din ea, iar cotele celorlalte rămân cum sunt. Fără selecție, se cotează toate încăperile nivelului planului.
- Cerută pe o planimetrie, care vede tot modelul de sus și nu taie niciun perete, cotarea se face pe planul nivelului. Înălțimea textului unei cote se poate da separat în Proprietăți (**Text height**, mm pe hârtie; gol: cea a stilului de cotare). Înălțimile textelor sunt pe hârtie, deci pe o planimetrie la 1:500 același text e de cinci ori mai mare în model decât pe un plan la 1:100.
- Punctele se țin de pereți, ca la orice cotă. Muți un perete și lanțurile îl urmează.
- Rulează din nou comanda pe o încăpere ca să-i refaci lanțurile, de exemplu după ce ai adăugat o ușă. Lanțurile vechi sunt înlocuite, nu dublate.
- Laturile foarte scurte, sub 30 cm, sunt lăsate deoparte. Orice lanț se editează sau se șterge ca unul desenat de mână.
- Camerele în șir pot avea un singur lanț peste pereții dintre ele, continuat prin pereții exteriori la capete, iar o lungime spusă de două ori (peste un perete comun sau pe latura opusă a unei încăperi) e lăsată deoparte: **Lanț peste camerele în șir**, **Grosimea peretelui la capete** și **Fără șiruri duble** în regulile de cotare (ultima pornită în proiectele noi).
- O încăpere finisată se poate cota la finisaje în locul pereților: **Măsoară până la → Fețele finisate** în tabul Cotele încăperilor al regulilor de cotare. Fiecare latură se citește atunci ca aria încăperii, cu finisajul pereților de la nivelul pardoselii scăzut (o cameră de 4 × 5 m placată cu 1,5 cm: 3,97 × 4,97); o încăpere fără finisaj rămâne cotată la fețele pereților.
- Ce lanțuri se fac, ordinea, distanța, spațierea și stilul lor se setează în **Annotate → Dimension rules…**; vezi [Cote exterioare și reguli de cotare](drafting.md#cote-exterioare-și-reguli-de-cotare). Exteriorul clădirii are propria unealtă, **Exterior dimensions**.

![Două încăperi cotate în interior: câte un lanț pentru fiecare lungime, cu ușa și ferestrele pe el](shots/room-dimensions.webp)

## Finisajele încăperilor

**Interior → Finisează încăperea** (<kbd>FR</kbd>) pune un finisaj în încăperea pe care dai clic: pardoseala, finisajul pereților și tavanul, fiecare urmând conturul încăperii, ca și încăperea. Muți un perete și finisajele merg cu el. **Interior → Finisajele încăperilor** editează finisajele; **Din bibliotecă** aduce unele gata făcute: Living, Dormitor, Baie, Bucătărie, Parter pe placă și Cameră tehnică. Cât unealta e pornită, panoul de proprietăți arată finisajul pe care îl pune, ca să-l alegi înainte de clic. **Finisajul** unei încăperi, în proprietățile ei, pune altul sau îl scoate.

Un finisaj are:

- **Pardoseala**, straturile ei de la cota pardoselii finite în jos (gresie, adeziv, șapă…). Golurile din placă din încăpere (o casă a scării) sunt scoase. **Prin uși, până la axul peretelui** duce pardoseala mai departe pe sub fiecare ușă, ca pardoseala încăperii de alături s-o întâlnească în axul peretelui.
- **Pereții**, straturile lor de la fața peretelui spre încăpere, și în jurul insulelor încăperii. Fiecare strat își poate schimba materialul pe înălțime, ca stratul unui tip de perete: la Baie, vopsea deasupra faianței până la 2100 (13 mm grosime, faianță și adeziv); la Bucătărie, o bandă de faianță de la 900 la 1500. O bucată fără material nu lasă nimic acolo. Ușile și ferestrele pereților din jurul încăperii sunt decupate, iar glafurile lor îmbrăcate cu aceleași straturi, de la fața camerei până la toc (la un gol fără toc, până la axul peretelui); la o fereastră și partea de jos, dacă nu o acoperă un glaf de pervaz pe partea camerei. Ușile și ferestrele unui perete curb sunt decupate și ele, cu laturile pe rază, ca golul din perete (o ușă de 900 în axul peretelui e puțin mai îngustă pe partea dinspre o încăpere rotundă), iar pardoseala trece prin ușile lui până la ax, de-a lungul arcului. **Înălțimea**: goală, până la tavan.
- **Tavanul**, straturile lui de la placa de deasupra încăperii în jos (de la înălțimea încăperii când nu e placă), cu golurile ei scoase.
- **Plinta**: un tip de plintă pus în jurul încăperii, întrerupt la uși (vezi Plintele, la Plăci și acoperișuri).
- **O placă structurală sub pardoseală**: o placă de beton armat a ei sub straturile pardoselii, cu grosimea ei și cât iese dincolo de conturul încăperii (sub pereți). E o placă ca oricare alta, în structură, și în extrasul ei.

**Salvează** schimbă finisajul, iar fiecare încăpere care îl are e refăcută. **Finisează încăperile selectate** îl pune în încăperile selectate. **Duplică** face o copie a finisajului de schimbat (*Bathroom 2*), săgețile îl mută în sus și în jos în listă, iar **Salvează în bibliotecă** îl păstrează în pachetele de tipuri ale acestui calculator (sau într-un folder al firmei), ca să-l aduci în alte proiecte, ca pe celelalte tipuri ([Salvează în bibliotecă](interface.md#salvează-în-bibliotecă-la-configuratorul-unui-tip)).

**Un tip propriu pentru pardoseală, pereți și tavan.** Implicit, un finisaj e un singur tip pentru cele trei părți. Bifat, fiecare parte are tipul ei, numit după finisaj (*Bathroom · Floor*, *Bathroom · Walls*, *Bathroom · Ceiling*), așa că un extras sau alt program deosebește șapa de tencuială; redenumirea finisajului le redenumește, iar debifat, părțile folosesc din nou tipul finisajului (tipurile părților și parametrii lor se păstrează). **Parametrii tipului** listează parametrii finisajului și pe ai fiecărui tip de parte, când au tipul lor, ca la orice tip (un cod, o rezistență la foc, o proprietate din seturile standard IFC).

**Hașura în plan.** Pe planuri, pardoseala unei încăperi finisate e hașurată cum spune finisajul ei, sub pereți, deci planșele, PDF-ul și DXF-ul o tipăresc (layerul FINISH-HATCH). La **Pardoseala** finisajului, **Hașura în plan** alege **după material** (implicit: modelul de suprafață al stratului de deasupra, hașura lui pentru fațade, unde e văzut, din **Gestionare → Materiale**, altfel una sugerată de nume: plăci pentru gresie, scânduri pentru parchet și laminat, o rețea în cruce pentru mochetă, linii pentru vinil, puncte pentru o pardoseală turnată, altfel linii oblice), **model propriu** (orice model al proiectului, cu scara, unghiul și culoarea lui) sau **fără hașură**; scara și unghiul se aplică și modelului materialului. Un plan văzut de jos (un plan de tavan reflectat) hașurează în schimb tavanele, după **Hașura în plan** de la **Tavanul** finisajului, la fel. **Hașură pardoseală**, în proprietățile încăperii, o oprește pentru acea încăpere. **Hașurile finisajelor de pardoseală** ale unui stil de vedere (**Vedere → Setările vederii**, **Gestionare → Stiluri de vedere**) o opresc pentru vederi întregi: e pornită în Architectural, oprită în Structural, MEP și Coordination. Cu culorile încăperilor pe plan, culoarea umple încăperea și hașura se desenează peste ea. Unde **Hașurile suprafeței planșeelor** din stilul vederii hașurează plăcile după material ([Plăci](floors-roofs.md)), o încăpere finisată arată doar hașura finisajului ei: finisajul stă pe placă.

**De unde încep plăcile.** Fără altceva, hașura unui finisaj pornește din originea proiectului, deci prima placă e tăiată oriunde s-ar afla încăperea. Ca să începi cu plăci întregi dintr-un colț, selectează încăperea: **Originea hașurii** din proprietățile ei primește două lungimi, spre dreapta (x) și în sus (y) de la colțul din stânga jos al conturului încăperii (pe direcțiile proiectului, și într-un plan rotit), iar **La colț** o pune în colțul din stânga jos al încăperii, cum îl arată planul din față. Într-un plan, încăperea selectată arată și un **mâner al originii hașurii**: trage-l unde ar trebui să înceapă o placă, la un rost sau la pragul unei uși. Originea se mută cu încăperea când i se mută pereții; butonul de resetare de lângă ea duce hașura înapoi la originea proiectului. Aceeași origine pornește și hașura tavanului într-un plan văzut de jos. Vezi și [Grafica materialelor](material-graphics.md#originea-hasurii).

![Un plan cu pardoseala băii hașurată ca plăci și a livingului ca scânduri](shots/room-finish-hatch.webp)

Fiecare finisaj măsoară, pe material, suprafața **brută** (conturul încăperii, nimic scăzut: aria pardoselii, perimetrul pereților înmulțit cu înălțimea fiecărei bucăți) și cea **netă** (ce e construit: ușile, ferestrele și golurile din placă scoase, glafurile și pardoseala de sub uși adăugate; partea glafurilor e în cantități, ca RevealArea), și volumul. **Interior → Extrasul finisajelor** listează fiecare încăpere finisată pe parte și material, cu totalurile pe material la sfârșit; ca orice extras, face grafice, se exportă și merge pe o planșă. În IFC un finisaj e un IfcCovering: FLOORING, CLADDING sau CEILING, fiecare cu straturile lui ca IfcMaterialLayerSet (fiecare strat cu materialul și grosimea lui, ca la pereți și plăci; bucățile unui strat pe înălțime, faianța până la 2100, spuse în descrierea lui). O parte cu tipul ei poartă același set de straturi pe IfcCoveringType-ul ei.

Un finisaj îmbracă ce au deja pereții încăperii: dacă tipurile de pereți au tencuiala lor, dă pereților încăperii doar ce vine peste ea (vopsea, faianță), sau folosește tipuri de pereți doar cu miezul.

**Câmpurile unei încăperi din finisajul ei.** O etichetă, formula unui extras sau textul unui simbol citește ce arată finisajul încăperii: `{finish.name}` numele finisajului, `{finish.floor}` stratul de sus al pardoselii (*Ceramic tiles*), `{finish.walls}` și `{finish.ceiling}` stratul dinspre încăpere. **Eticheta încăperii** le oferă ca **Finisaj**, **Finisaj: pardoseală**, **Finisaj: pereți** și **Finisaj: tavan**. Se calculează de fiecare dată, nu se păstrează: pune alt finisaj și etichetele urmează. O ușă le citește pe ale încăperii ei prin `{room.finish.floor}`.

**O încăpere finisată se măsoară la finisaje.** Aria, perimetrul și volumul ei, în cantități, pe etichetă, în extrasul de încăperi, în legenda culorilor și în aria utilă a unui document, se măsoară la fața finisată a pereților: finisajul pereților de la pardoseală (faianța pe adeziv, de exemplu 1,5 cm) se scade pe fiecare latură, deci o încăpere de 4 × 5 m finisată așa are 3,97 × 4,97 m. Volumul merge până la tavanul finisat (straturile tavanului sub placa de deasupra, altfel sub înălțimea încăperii). Golurile ușilor nu sunt ale încăperii: fața finisată trece peste ele, chiar și când pardoseala trece prin uși. Măsurile la pereți rămân în cantități: aria brută a pardoselii, perimetrul și volumul brut. Schimbi finisajul sau îl scoți și aria încăperii urmează imediat, fără **Actualizează încăperile**.

![Finisajele încăperilor: pardoseala Băii, pereții cu faianță până la 2100 și tavanul](shots/room-finishes.webp)

![Proprietățile unei încăperi cu finisajul ei](shots/room-finish-properties.webp)

## Pictorul de finisaje

Finisajele încăperilor îmbracă încăperi întregi. **Pictorul de finisaje** pictează fețe: laturile unui perete, înăuntru și **afară** (termosistemul unei fațade, un soclu de piatră), fața de sus a unei plăci și cea de dedesubt (un tavan), muchiile unei plăci, laturile unui stâlp, fiecare întreagă sau pe părțile în care o împarți. **Interior → Pictorul de finisaje** (<kbd>FP</kbd>), sau **Pictorul de finisaje…** din **Finisajele încăperilor**, îl deschide ca mod de editare: pereții, plăcile, stâlpii, grinzile și ce e pictat rămân, restul se estompează, iar **Gata** (<kbd>Esc</kbd>) iese din el. Panoul lui are uneltele și **paleta**:

- **Finisaje de suprafață**: ale proiectului, fiecare cu straturile de la față spre exterior. **Biblioteca** (Bibliotecă) aduce unele gata făcute (alcătuiri orientative): ETICS EPS 100 (adeziv, 10 cm EPS, tencuială), ETICS vată minerală 100, Tencuială de var 25, Faianță, Placare cu piatră 30, Vopsea, Gresie, Tavan din gips-carton. **+** de lângă filtrul paletei (**Finisaj de suprafață nou…**) face unul al tău: numele, la ce e (pereți, pardoseli, tavane sau orice față, ceea ce doar ordonează paleta) și straturile, câte unul pe rând de la față spre exterior, un material și grosimea lui în milimetri (*Polistiren expandat 100*). Creionul de lângă un finisaj al proiectului îl schimbă la fel, iar fiecare față pictată cu el îl urmează. Fiecare e un pas de anulare.

  ![Finisaj de suprafață nou…: numele, la ce e și straturile, câte unul pe rând](shots/surface-finish-new.webp)
- **Finisajele încăperilor**: fiecare finisaj de încăpere al proiectului, împărțit în pereți, pardoseală și tavan (straturile pardoselii întoarse, de la placă în sus). Schimbi finisajul încăperii și fețele pictate cu el urmează. Bucățile pe înălțime (faianța până la 2100) nu se folosesc pe o față: împarte fața în locul lor.
- **Finisaje pereți**: finisajul fiecărui tip de perete din afara miezului (**exterior**) și dinăuntrul lui (**interior**), de la miez spre exterior, citit din tip de fiecare dată: muchia unei plăci sau un parapet primesc tencuielile fațadei și urmează tipul de perete când se schimbă. Laturile și intradosul unei plăci se finisează deodată cu **Finisează laturile…** (vezi [Un finisaj pe muchia unei plăci](floors-roofs.md#un-finisaj-pe-muchia-plăcii)).
- **Un material**: un material și o grosime în milimetri, **Pictează cu el**.

Uneltele:

- **Pensulă**: dai clic pe o față și regiunea de sub cursor se pictează cu finisajul ales; în 3D regiunea se luminează când treci cu cursorul peste ea. Cu **Toată fața** bifat, se pictează toată fața, în locul a ce era pe ea. Un clic pe un finisaj deja pictat pictează fața de sub el. Pe un plan, pensula pictează latura unui perete (cea mai apropiată de clic) sau fața de sus a unei plăci.
- **Împarte cu dreptunghi**, **Împarte cu linie**: desenezi direct pe o față, în 3D, ca Dreptunghiul și Linia din Studio (aceleași inferențe, o mărime tastată); fața se împarte după desen, iar fiecare parte se pictează separat. Un dreptunghi în interiorul unei fețe e un panou al lui, scos din partea din jur. O împărțire desenată după pictare împarte ce era pictat: regiunea de sub pensulă ia finisajul nou.
- **Pipetă**: dai clic pe o față și finisajul ei se alege în paletă.
- **Șterge**: dai clic pe o regiune și finisajul ei se scoate (cu **Toată fața**, al feței; împărțirile rămân).

Fiecare clic e un singur pas de anulare. Ce e pictat ține de față, păstrat în coordonatele feței: muți, lungești sau schimbi tipul peretelui și finisajele merg cu el; îl ștergi și pleacă și ele. Un perete întors își păstrează finisajele pe aceeași parte a clădirii.

Fiecare regiune pictată se construiește: straturile ei sunt corpuri din materialul lor, de la față spre exterior, cu ușile și ferestrele feței decupate, deci planurile și secțiunile le taie și le hașurează după material (un stil care scoate finisajele din planuri le scoate și pe acestea), fațadele și 3D-ul le arată, iar IFC-ul le exportă pe fiecare ca IfcCovering (CLADDING pe un perete, FLOORING pe fața de sus a unei plăci, CEILING sub ea) legat de elementul pe care îl acoperă (IfcRelCoversBldgElements). La un colț exterior al clădirii, straturile a două fațade se îmbină la 45° și se întâlnesc (colțuri în unghi drept). Laturile unui perete curb se pictează la fel: finisajul urmează curba (în aceleași fațete ca peretele însuși), cu ușile și ferestrele decupate, se măsoară pe fața însăși (lungimea ei de-a lungul curbei pe înălțime), se împarte la o înălțime sau după formele desenate pe ea și se îmbină la 45° unde peretele întâlnește altul la un colț exterior; un perete drept care se sprijină de unul curb îi împarte fața acolo. Un finisaj nu iese niciodată din fața lui: pe un perete care urcă la frontonul unui acoperiș sau e atașat de un acoperiș ori de alt corp, urmează vârful peretelui, cu pante și trepte cu tot, iar când vârful peretelui se schimbă mai târziu (atașat, detașat, acoperișul schimbat), ce s-a pictat îl urmează; o împărțire desenată peste vârful peretelui pictează doar partea de pe perete. Fiecare se măsoară, pe strat și material: aria netă (fără goluri), aria brută și volumul; **Interior → Extrasul finisajelor de suprafață** le listează pe element, față și material, cu totalurile, iar devizul le ia ca finisaje.

O încăpere se măsoară în continuare la finisajul ei de încăpere: o față pictată în ea nu îi schimbă aria.

![Pictorul de finisaje: fațadele pictate cu termosistem, soclul împărțit la 900 și placat cu piatră](shots/finish-painter.webp)

## Încăperile în 3D și în IFC

Încăperile sunt ascunse în vederea 3D, ca să nu acopere clădirea. **Vizibilitate / Grafică** în vederea 3D le poate arăta.

La exportul IFC fiecare încăpere e un IfcSpace, cu numărul, numele, funcțiunea, ariile și volumul ei.

## Încăperi dintr-un fișier IFC

**Fișier → Importă → Importă IFC…** aduce spațiile fișierului ca încăperi, oricare ar fi programul care le-a scris (Revit, ArchiCAD, Allplan, Bonsai…):

- fiecare ajunge pe **nivelul ei**, cel în care o pune fișierul;
- **conturul** ei vine din forma ei (o extrudare, un B-rep sau o rețea de fețe, ori amprenta desenată lângă ea); îl păstrează, nu urmează pereții;
- **numele** ei e numele lung al spațiului, iar **numărul** e numele lui (așa le scriu Revit și ArchiCAD); **înălțimea** și, când începe deasupra nivelului (o galerie, o pardoseală înălțată), **decalajul la bază** vin din forma ei;
- **funcțiunea**, **departamentul** și **finisajul pardoselii** vin din fișier, acolo unde el le spune (tipul obiectului sau categoria spațiului, o proprietate Department, pardoseala), așa că o schemă de culori după funcțiune sau după departament le colorează imediat;
- tot restul pe care spațiul îl avea în fișier, seturile de proprietăți și cantitățile lui (Pset_SpaceCommon, BaseQuantities, seturile proprii ale programului), se păstrează și e listat, needitabil, la **Proprietăți IFC** în proprietățile ei, cu un filtru când sunt multe.

Mesajul importului spune câte încăperi au intrat. Le găsești pe planurile nivelurilor lor (fiecare își arată eticheta), într-un extras **Încăperi** (**+** de lângă **Extrase** în navigator) sau în tabul IFC al navigatorului; vederea 3D ascunde încăperile.

Un spațiu a cărui formă nu dă un contur intră totuși, cu numele și proprietățile lui, ca încăpere fără contur: apare în extras, dar nu se desenează nicăieri. Selectează-l (din tabul IFC al navigatorului), deschide planul nivelului lui, apoi **Găsește printr-un clic** (clic între pereții lui) sau **Desenează conturul** în proprietățile lui.
