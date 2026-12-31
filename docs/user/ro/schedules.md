---
title: Extrase și grafice
order: 95
summary: Listezi uși, ferestre, buiandrugi, încăperi și tot ce numără un modul; adaugi rânduri și coloane proprii, scrii peste valorile modelului și faci un grafic din tabel.
---

## Cum scoți cantitățile

Tot ce modelează Lapin e măsurat din geometrie: lungimea, înălțimea, aria laterală brută și netă și volumul unui perete, aria și volumul fiecărui strat, ariile și volumul unei plăci, aria și perimetrul unei încăperi, numărul ușilor. Ai trei căi:

- **Un singur element.** Selectează-l: secțiunea **Cantități** din panoul Proprietăți arată ce măsoară, apoi fiecare strat sau parte a lui.
- **Tot modelul.** **Execuție → Antemăsurătoare** face (sau deschide) antemăsurătoarea: toate elementele pe care le măsoară modelul, adunate rând cu rând, cu numărul, lungimea, aria brută și netă, volumul brut și net și masa. Bara ei alege ce se adună la un loc: **Pe tip de element și tip** (implicit: pereții fiecărui tip de perete, plăcile fiecărui tip de placă…), **Pe material** (fiecare strat la materialul lui: cărămida, tencuiala și izolația pereților separat, betonul buiandrugilor), pe nivel sau combinate. **Toate elementele** alege ce tipuri de elemente listează (doar pereți și plăci, de exemplu). Antemăsurătoarea urmează modelul ca orice extras și primește rânduri și coloane proprii (o rezervă, un preț unitar).
- **Orice altă listă.** **Execuție → Extrase…** face orice extras oferă ediția: încăperi, finisaje, tâmplărie, alcătuiri de tipuri, lemn, armături, cofraje, oțel… Aceeași listă e la **+** lângă **Extrase** în navigatorul proiectului, cu extrasele extensiilor instalate (extrasul grădinii unei extensii, de pildă).

![Antemăsurătoarea grupată pe tip de element și material](shots/quantity-takeoff.webp)

**Disciplina unui extras.** Ca o vedere sau o planșă, un extras are o **Disciplină** în proprietăți, iar navigatorul proiectului îl listează în setul acelei discipline (un set Electrice care are extrasele printre tipurile lui listează extrasele de Electrice). Un extras făcut cu **+** dintr-un set al unei discipline ia disciplina setului; unul făcut în altă parte e de Arhitectură până o schimbi.

Pe material, un material măsurat după **arie** (vezi [Materiale](materials.md)) are câte un rând pentru fiecare grosime în care e pus, cu o coloană **Grosime (mm)**: *Vată minerală 150 mm: 84,20 m²*, *Vată minerală 200 mm: 31,00 m²*. Unul măsurat după volum are doar m³, după masă kg, după bucăți **Bucăți**. O coloană **Notă** spune când un strat nu are o grosime din catalogul materialului. Devizul face la fel: un articol pe un material se măsoară cum spune materialul, câte un rând pe grosime. Un material fără regulă se măsoară ca înainte.

**Execuție → Export XLSX** salvează direct antemăsurătoarea ca registru de calcul (în browser se descarcă).

## Cantitățile elementelor importate

Un element importat ca referință (din IFC, Fragments sau BIM Open Schema) păstrează corpul dat de fișierul lui, nu axa și straturile Lapin, așa că nu se măsoară ca un perete sau o placă nativă. Primește în schimb cantitățile fișierului: seturile de cantități date de fișier (*Qto_WallBaseQuantities*, *Qto_DoorBaseQuantities*…), aduse din unitățile fișierului în metri, metri pătrați și metri cubi. Ce nu dă fișierul se măsoară pe corp: volumul, când corpul e închis, și numărul. Nimic altceva nu e inventat: o referință al cărei fișier nu are lungimi sau arii nu are nici în antemăsurătoare. Tipul ei e cel dat de fișier, așa că antemăsurătoarea o listează sub numele acelui tip, iar un articol de deviz pus pe acel tip o evaluează (vezi [Devizul](cost.md)). Un proiect importat înainte de asta a venit fără cantitățile fișierului: importă din nou fișierul ca să le ai.

## Cantitățile pe planșă

Un extras se pune pe planșă ca o vedere și e desenat acolo cu toate rândurile și valorile, totalurile și graficele lui:

- **Pune pe planșă…** din bara extrasului: **Planșă nouă** face o planșă A3 cu tabelul pe ea și o deschide, sau alege o planșă pe care o ai.
- Sau trage extrasul din navigatorul proiectului pe o planșă deschisă: ajunge unde îl lași. Planurile, secțiunile și fațadele se trag la fel.
- Sau **Pune o vedere…** din bara planșei.

Pe planșă, trage tabelul ca să-l muți; un tabel mai lung decât chenarul continuă pe alte pagini (planșa îți spune, iar **pune-l pe o planșă nouă** îl continuă). Tabelul urmează modelul: adaugi un perete și cifrele de pe planșă se schimbă. Se tipărește cu **Tipărește** și intră în PDF-ul și DXF-ul planșei exact cum e desenat.

![Antemăsurătoarea pusă pe o planșă nouă](shots/takeoff-sheet.webp)

## Cum faci un extras

Un extras e un tabel pe care îl umple modelul: uși și ferestre, buiandrugi, încăperi, armături, lemn, cofraje și altele. Dă clic pe **+** de lângă **Extrase** în navigator și alege ce listează, sau folosește unealta unui modul (Lemn → Extras de lemn, Teren → Extras de cofraje…). Dă dublu clic pe el în navigator ca să-l deschizi într-un tab. Extrasul urmează modelul: muți un perete, adaugi o fereastră, și tabelul se schimbă odată cu ele.

Extrasele de **tâmplărie**, de **uși**, de **ferestre** și de **buiandrugi** arată o fișă pentru fiecare tip, cu desenul lui (implicit vederea interioară) și valorile lui rând cu rând. Celelalte extrase sunt un tabel simplu, un rând pe element și un rând de totaluri la sfârșit.

O ușă sau o fereastră întoarsă pe cealaltă mână a tipului ei (**Balamale** sau o singură săgeată de întoarcere; întoarsă pe ambele axe, e doar rotită) e imaginea în oglindă a tipului și primește o fișă a ei: marca se termină în **-M** (D-M), numele în „(mirrored)”, iar rândul **Opening**, desenul și numărătoarea sunt ale celeilalte mâini. Întoarce-o la loc și revine pe fișa tipului ei. Rândul **Opening** al unei uși îi numește deschiderea așa cum o arată planul: privind de la mâner spre balamale, o foaie care se deschide la stânga e *swing left*, una care se deschide la dreapta *swing right*; o pereche de foi e *double swing*. Stânga și dreapta unei ferestre se văd din interior, partea spre care se deschid canatele: *Batant dreapta (balamale în stânga)* în configurator, a cărui grilă se vede din exterior. IFC scrie aceeași fereastră ca stânga. Desenele arată fiecare ușă așa cum stă în model, văzută din interior, partea spre care se deschide. O notă sub fișe spune asta.

![Un extras de tâmplărie cu rândurile de rezistență la foc și producător](shots/joinery-schedule.webp)

## Rezistență la foc, producători și alți parametri

Parametrii unei uși sau ai unei ferestre intră singuri în extrasul de tâmplărie:

- **Rezistența la foc.** Rândul **Rezistență la foc** citește un parametru numit Fire rating, Fire Rated, FireRating sau Fire resistance. Pune-l pe tip, ca toate ușile tipului să-l aibă. În **Arhitectură → Uși și ferestre**, **Parametri · în extrase** → **+ Rezistență la foc** adaugă FireRating-ul tipului în Pset_DoorCommon (Pset_WindowCommon la o fereastră), unde îl ține IFC. Se vede și un parametru pe care îl adaugi tu unei singure uși, în proprietățile ei.
- **Orice alt parametru.** **+ Producător**, **+ Cod produs**, **+ Site web** sau un parametru al tău devine un rând separat în fiecare extras de tâmplărie. Valoarea proprie a unei uși apare lângă cea a tipului, când ușile unui tip diferă.
- **Scris în extras.** O valoare scrisă în rândul unui parametru (cu italice) intră în tip, și toate ușile tipului o urmează. Golește-o ca să scoți parametrul de pe tip.

![Parametrii tipului în configuratorul de uși și ferestre](shots/joinery-params.webp)

**Tipuri nefolosite.** Un tip pe care nu-l folosește nicio ușă sau fereastră din model e lăsat afară din extras. **Tipuri nefolosite** din bara extrasului le arată din nou, cu numărul lor.

**Textul lung trece pe rândul următor.** Un nume, o deschidere sau o observație mai late decât coloana lor, ca *Door 900×2100 (mirrored)*, continuă pe rândul următor în aceeași celulă: rândul crește cât să le cuprindă, textul rămâne sus în celulă, iar toate celulele rândului au înălțimea rândului. La fel pe ecran, pe planșă, în PDF și în DXF, în orice extras și tabel, nu doar la tâmplărie. **Wrap text** din bara extrasului e pornit implicit; oprit, un text lung se tipărește pe un singur rând, mai mic, ca înainte.

## Rânduri și coloane proprii

Orice extras poate fi completat de mână, ca un tabel de calcul:

- **Rând** adaugă un rând al tău. Într-un extras de tâmplărie are o etichetă, și îi scrii valoarea pentru fiecare tip (Furnizor, Data livrării…). În orice alt extras e un rând întreg, scris celulă cu celulă (o terasă nemodelată, o rezervă); stă deasupra rândului de totaluri.
- **Coloană** adaugă o coloană a ta. Într-un extras de tâmplărie e o fișă fără niciun tip în spate, cu toate valorile scrise (o ușă de garaj comandată separat). În orice alt extras e o coloană după cele ale modelului (Finisajul pardoselii, Observații…).
- **Orice celulă** din tabelul de sub desen poate fi scrisă peste. O valoare scrisă peste cea a modelului e marcată; **↺** aduce înapoi valoarea modelului. Ce scrii rămâne la rândul lui: observațiile unei încăperi o urmează când lista e sortată sau încăperea e redenumită. Într-un tabel **Rooms**, un număr, nume, funcțiune, departament, finisaj al pardoselii sau o înălțime scrise pe rândul unei încăperi intră în încăperea însăși, ca și cum ar fi scrise în proprietățile ei; eticheta din plan și celelalte tabele le urmează.
- **×** de lângă un rând sau o coloană a ta o scoate, cu tot ce era scris în ea.
- Săgețile din capul unui tabel îi **sortează** rândurile după acea coloană: o dată crescător, încă o dată descrescător, a treia oară în ordinea modelului. Rândul de totaluri rămâne ultimul.

Toate se tipăresc: pe o planșă, în PDF și DXF, și în exporturile CSV și XLSX.

## Numele rândurilor și limba lor

Un extras de uși, ferestre sau buiandrugi își scrie singur cuvintele: numele rândurilor (*Denumire*, *Dimensiuni L × H (mm)*, *Deschidere*, *Înălțime parapet (mm)*, *Rezistență la foc*, *Buiandrug*…), valorile pe care le alcătuiește (*oscilobatantă dreapta*, *batantă stânga*, *Prefabricat*, *amortizor de pardoseală 100 kg*…), notele de sub fișe și capul de tabel al CSV-ului și XLSX-ului. Le scrie în limba desenelor proiectului, nu în limba interfeței, pentru că un extras se tipărește:

- **Gestionare → Standarde de desen → Proiect → Limba proiectului (desene)** o alege: engleza implicit, deci un proiect făcut înainte se tipărește la fel; *Română* scrie *Marcaj*, *Denumire*, *Dimensiuni L × H (mm)*, *Deschidere*, *Înălțime parapet (mm)*, *oscilobatantă dreapta*. Numerele și unitățile rămân cum sunt. Aceeași setare scrie și celelalte cuvinte pe care desenele le pun singure (cota unei rigole, un punct jos).
- **Redenumește un rând** pentru un extras: deschide-i **Setările** (din bara extrasului) și scrie numele în căsuța rândului, la **Rânduri**; sau scrie peste numele rândului în **Editorul tabelului** de sub extras. Căsuța goală arată cu gri numele implicit; numele tău are întâietate față de limbă, pe desen, pe planșă, în PDF și în CSV. Golește căsuța, sau apasă **↺** de lângă nume în editorul tabelului, ca să revii la cel implicit. Rândul unui nivel (câte unul pe nivel, cu numele nivelului) și rândul unui parametru (*Manufacturer*) se redenumesc la fel în editorul tabelului, ca și **Marcaj** de deasupra fișelor (prima celulă din capul editorului tabelului). Un rând al tău se redenumește la fel, dar păstrează mereu un nume.
- **Titlul** unui extras e numele lui: îl redenumești în browserul proiectului. Un extras nou primește numele în limba desenelor (*Tabel uși*); unul făcut înainte își păstrează numele.

![Un extras de tâmplărie în română, cu rândul parapetului redenumit din setări](shots/schedule-row-names.webp)

**Numele de câmpuri nu sunt capete de rând.** **Gestionare → Setările proiectului… → Nume de câmpuri…** dă unei proprietăți un nume folosit peste tot în birou (*Faza* pentru `Pset_Firma.Etapa`), pentru formule, etichete, filtre și extrase de câmpuri (vezi [Numele de câmpuri ale biroului](#numele-de-campuri-ale-biroului)). Nu schimbă ce scrie un extras de uși și ferestre pe rândurile lui: pe acelea le redenumești ca mai sus.

## Grafice

**Grafice** din bara extrasului deschide graficele lângă tabel. **Grafic nou** face unul din tabel:

- **Coloane**, **Bare**, **Sectoare** sau **Linie**.
- **Categorii din**: coloana care dă numele fiecărei bare sau fiecărui sector (Funcțiune, Nume, Marcă, Nivel…).
- **Cum**: **Sumă**, **Medie**, **Minim** sau **Maxim** dintr-o coloană (Arie, Total, Volum…), sau **Număr de rânduri**.
- **Cel mult**: păstrează doar categoriile cele mai mari și le adună pe celelalte la Altele.
- **Titlu**: un titlu al lui, sau cel pe care îl face singur (Suma Ariei după Funcțiune).

Motorul desenează fiecare grafic după tabele, așa că apare în extras, pe o planșă care pune extrasul și în PDF, exact la fel. Urmează modelul și ce ai scris: schimbi aria unei încăperi sau adaugi un rând al tău, și graficul se schimbă odată cu ele. **✎** schimbă un grafic, **×** îl scoate.

![Un extras de încăperi cu un rând propriu și un grafic cu sectoare al ariilor după funcțiune](shots/schedule-chart.webp)

## Alcătuirile tipurilor

Extrasul **Alcătuirile tipurilor** (**+** → **Alcătuirile tipurilor**) listează fiecare tip de perete și de placă: marca, grosimea totală, câte elemente îl folosesc, apoi straturile lui în ordine, cu materialele și grosimile lor.

**Desenele alcătuirilor**, în bara extrasului, desenează fiecare tip după tabel, secționat prin straturile lui la scara extrasului (1:50 dacă nu alegi alta): peretele așa cum îl taie un plan, placa așa cum o taie o secțiune, stratul 1 sus. Fiecare strat e umplut și hașurat ca materialul lui în secțiuni, fețele miezului se desenează mai groase, grosimea totală e cotată, iar fiecare strat e numit alături așa cum îl numește tabelul. Desenele se tipăresc cu tabelul, pe planșă și în PDF. Un extras nou de alcătuiri le desenează; debifează **Desenele alcătuirilor** ca să rămână doar tabelul.

Desenele **Pe fiecare fișă** (vedere din interior, vedere din exterior, plan, secțiune), din **Setări**, țin de fișele extraselor de tâmplărie; un tabel simplu nu are fișe, așa că acolo nu sunt oferite.

![Extrasul alcătuirilor tipurilor cu alcătuirea fiecărui tip](shots/type-assemblies.webp)

Când vrei doar rezultatul, apasă **Editorul tabelului** deasupra tabelului de editare de sub extras: se strânge într-o bară subțire jos, iar extrasul ocupă toată vederea. Un clic pe bară îl deschide din nou. Lapin ține minte alegerea pe acest calculator. Săgeata de la capătul uneltelor rapide le ascunde și peste planșe și extrase (vezi [Interfața](interface.md)).

![Doar extrasul: editorul tabelului strâns în bara lui, uneltele rapide ascunse](shots/schedule-result-only.webp)

## Profile de perete

Extrasul **Profile de perete** (**Arhitectură → Extras de profile de perete**, sau **Execuție → Extrase…** → **Profile de perete**) adună profilele și canalele din pereții proiectului pe profil, fel și material: câte sunt, bucățile lor (un profil tăiat de goluri e mai multe), lungimea de-a lungul fețelor și volumul; la un canal, volumul scos din perete. Un total pentru profile și unul pentru canale încheie tabelul. Bara lui le adună întâi **pe profil**, **pe nivel** sau **pe tip de perete**. Întoarcerile intră în volum, nu în lungime.

## Extrase după orice câmp

Un **Extras de câmpuri** listează orice câmp al elementelor: pe cele ale modelului (nume, tip, nivel, lungime, arie…), cantitățile și proprietățile aduse de un fișier (o proprietate `Pset_` dintr-un IFC, Fragments sau BOS importat) și parametrii tăi. Apasă **+** lângă **Extrase** în browserul proiectului și alege **Extras de câmpuri** (sau **Execuție → Extrase…**); se deschide editorul lui. **Configurează…** din bara extrasului îl deschide din nou.

- **Rânduri.** Un rând pentru fiecare element sau pentru fiecare piesă a elementelor: plantele plantărilor, elementele de lemn ale acoperișurilor pe structură, ale pereților pe cadre din lemn și ale planșeelor pe grinzi, panourile CLT (cu modulul Lemn), barele metalice și plăcile, șuruburile, ancorele și sudurile îmbinărilor (Oțel), barele de armătură desenate pe vederi sau puse de tipuri (Armare). O piesă are câmpurile ei (specia unei plante, secțiunea, clasa și lungimea unui element de lemn) și citește orice alt câmp din elementul ei (numele, nivelul).
- **Care elemente.** Restrânge după fel, tip, nivel, material, grup sau fază (scrie o valoare sau alege una din cele ale proiectului), sau după **Pe planșe** (mai jos), apoi **Adaugă o regulă**, în editorul pe care îl folosesc Selecția rapidă și filtrele vederilor (vezi [Selecție rapidă](interface.md#selecția-rapidă)): un câmp (unul al proiectului, sau tipul, nivelul, materialul elementului și celelalte), un operator (este, conține, începe cu, este mai mare decât, este între, este unul din, are o valoare…) și o valoare; toate regulile sau oricare dintre ele, și **Adaugă un grup** pentru reguli proprii înăuntru. Alegătorul de câmpuri se poate căuta și arată, la fiecare câmp, câte elemente îl au și câteva valori, în grupurile modelului: câmpurile Lapin, ale tipului, cantități, parametri, fiecare set de proprietăți al fișierelor și numele tale de câmpuri.
- **Pe planșe.** Alege una sau mai multe planșe, sau **Această planșă** (fiecare planșă pe care e pus extrasul însuși): extrasul listează doar elementele pe care le arată vederile de pe acele planșe, așa cum le arată desenele lor, deci un element ascuns de o vedere (prin Vizibilitate / Grafică sau ascuns de mână în vedere) nu apare, iar un plan pus pe planșă își aduce pereții. Urmează modelul și planșele: pune altă vedere pe planșă și elementele ei se adaugă. Un șablon numește planșele după numărul lor, ca alt proiect să le găsească pe ale lui.
- **Grupează după.** Unul sau mai multe câmpuri, în ordine: un rând pentru fiecare valoare diferită (fiecare nivel, fiecare etapă). Fără nimic, un rând pentru fiecare element. Debifează **Arată câmpurile de grupare ca primele coloane** ca să vezi doar coloanele, valoarea grupului într-o coloană adunată ca *prima*.
- **Coloane.** Un câmp sau o formulă (**=**, de pildă `NetSideArea * 1.1`), cu titlu propriu, o agregare (sumă, medie, minim, maxim, număr, număr de valori diferite, prima, lista valorilor, număr de elemente; implicit suma pentru numere și lista pentru texte), o unitate (m, cm, mm, m², m³, l, kg, t… convertite pentru tine) și zecimalele, sau un **Format** în locul lor (`0.##`: cel mult două zecimale; `0.00`: mereu două). Lista de după **Format** scrie valorile unei coloane drept cote, cum le scriu planșele (ca proiectul, relative la ±0.00, altitudini sau ambele; vezi [Niveluri și planuri](levels.md)); o coloană de cote își listează valorile și nu se adună niciodată. Coloanele se mută în sus și în jos și se șterg. O formulă poate folosi două sume: `@total(câmp)`, suma câmpului pe tot extrasul, și `@group(câmp)`, suma lui pe grupul rândului (valorile de subtotal ale rândului; fără subtotaluri, gruparea lui; fără niciuna, tot extrasul): `= Area / @total(Area) * 100` scrie partea fiecărei încăperi din total, în procente, `= @group(Area) * 1.1` aria unui grup cu 10 % pierderi. Merg și într-o formulă de text (`{storey.name}: {= @group(Area)} m²`). Butonul cu ochiul tăiat de pe rândul unei coloane o ascunde doar **pe planșe**: rămâne în extras (gri în editorul tabelului), în CSV și în XLSX, iar formulele și sortările o pot folosi, dar planșa, PDF-ul și DXF-ul ei o lasă deoparte (o coloană de cost intern, de pildă).
- **Sortează după.** Câmpurile după care se ordonează rândurile, fiecare crescător sau descrescător; rândurile egale după ele rămân în ordinea modelului. Fără nimic, rândurile merg după celulele lor, de la stânga la dreapta.
- **Subtotaluri după.** Un rând de totaluri pentru fiecare valoare a acestor câmpuri, după rânduri (fiecare secțiune și clasă de lemn, de pildă). Bifează **Totaluri sub fiecare grup** și fiecare rând de totaluri stă chiar sub rândurile valorii sale, un subsol pentru fiecare grup (camerele unui nivel, apoi totalul nivelului), totalul general la urmă; rândurile unei valori rămân împreună, în ordinea dată de **Sortează după**. Cu două câmpuri sau mai multe (nivelul, apoi tipul), e un subsol la fiecare nivel: totalul fiecărui tip sub rândurile lui, apoi al nivelului sub tipurile lui. **Titluri de grup** pune un rând de titlu îngroșat deasupra rândurilor fiecărei valori, la fiecare nivel. O coloană sortată în editorul tabelului păstrează rândurile fiecărui grup între titlul și subsolul lui.
- **Rândul de total** și **coloana de număr** se pot opri; **Rând de total și sub un singur rând** îl păstrează și când e un singur rând.
- **Îmbină valorile repetate.** Butonul de îmbinare de pe rândul unei coloane (și **Îmbină valorile lor repetate** sub câmpurile de grupare) scrie o valoare care se repetă pe rândurile următoare o singură dată, într-o celulă înaltă peste acele rânduri, cu textul la mijloc: un nivel peste camerele lui, un apartament peste camerele lui. O coloană se îmbină în interiorul coloanelor îmbinate din stânga ei, așa că apartamentul 1 de la K1 și apartamentul 1 de la K2 rămân două celule; o coloană care nu se îmbină nu le desparte pe cele din dreapta ei. Rândurile se îmbină în ordinea în care sunt arătate (după **Sortează după** sau după o coloană apăsată în editorul tabelului); un rând de total sau subtotal, un rând propriu și o celulă goală nu se îmbină niciodată. Editorul tabelului, planșa, PDF-ul și DXF-ul arată aceleași celule îmbinate; XLSX-ul îmbină și el celulele, iar CSV-ul păstrează valoarea pe fiecare rând. Ce scrii într-o celulă îmbinată din editorul tabelului schimbă toate rândurile peste care se întinde, dintr-un singur pas. Un număr care numește ceva (un apartament, o cameră) se adună în rândul de total ca orice număr: dă coloanei lui agregarea *prima* ca să rămână afară.

**Aplică** schimbă extrasul dintr-un singur pas (o anulare). Extrasul urmărește modelul ca oricare altul: graficele, planșa, CSV și XLSX merg la fel.

![Camerele după nivel și apartament: nivelul și apartamentul îmbinate peste rândurile lor](shots/field-schedule-merged.webp)

**Duplicarea unui extras.** Butonul de copiere de pe rândul unui extras din browserul proiectului (sau clic dreapta → **Duplică extrasul**) face o copie cu tot ce are setat (ce listează, regulile, coloanele, ordinea, îmbinările, celulele scrise, rândurile și coloanele proprii, graficele), numită „… copy”, și o deschide. Orice fel de extras se poate duplica. Ca să împarți un extras lung în tabele mai mici, duplică-l și dă fiecărei copii o regulă: una cu **Storey** *este* K1, una cu K2, una cu K1 și **Room name** *este unul din* Alpha, Beta. Fiecare copie se pune pe planșă separat.

![O copie a extrasului camerelor cu o regulă, Storey este K2](shots/field-schedule-split.webp)

![Camerele pe niveluri, cu totalul fiecărui nivel sub camerele lui](shots/field-schedule-footers.webp)

![Încăperile pe niveluri și funcțiuni: un titlu peste fiecare grup, un subsol la fiecare nivel, partea fiecărei încăperi din grupul ei](shots/field-schedule-nested.webp)

![O listă de încăperi pe planșa parterului: doar încăperile pe care le arată planul ei, coloana de cod intern lăsată în afara planșei](shots/field-schedule-on-sheet.webp)

![Editorul: Pe planșe, Această planșă și coloana ascunsă pe planșe](shots/field-schedule-sheet-editor.webp)

![Un extras de câmpuri: pereții grupați după etapa din proprietatea lor, cu lungimi și un volum](shots/field-schedule.webp)

![Editorul extrasului de câmpuri](shots/field-schedule-editor.webp)

Ca să aduni un IFC importat după una din proprietățile lui, fă un extras de câmpuri, adaugă condiția **Pset_Firma.Etapa** *există*, grupează după acel câmp și adaugă coloana **Length** (sau **NetSideArea**) ca sumă. Numerele sunt în metri, metri pătrați, metri cubi și kilograme; coloana **Unitate** le convertește pentru afișare.

Parametrii publicați ai unei piese Studio puse sunt și ei câmpuri, numite după cheile piesei (**L**, un **N** derivat), calculate la fiecare cerere; cei marcați de autor ca măsură sunt și cantități (`Lapin_PartQuantities.L`). Vezi [Piese](studio-parts.md#valorile-piesei-în-extrase-filtre-și-deviz).

**Antemăsurătoarea** poate grupa și ea după orice câmp: în bara ei, lista de grupări se încheie cu **Alt câmp…**.

**Șabloane.** **Șablon…** din bara unui extras de câmpuri îi păstrează configurarea (filtrul, gruparea, coloanele) într-un fișier `.lapinschedule` sau în biblioteca acestui calculator. **Din șablon…** din lista **+** (sau din **Execuție → Extrase…**) face un extras dintr-unul păstrat pe acest calculator, dintr-un fișier sau din folderele firmei (vezi [Interfața](interface.md)). Un șablon numește tipurile, nivelurile, materialele, grupurile și fazele, nu id-urile, așa că merge în alt proiect. Când proiectul are deja un extras pe câmpuri cu numele șablonului, configurat altfel, **Previzualizarea importului** întreabă, ca la orice fișier de bibliotecă: le păstrezi pe amândouă (cel nou „Nume (2)”), îl înlocuiești (filtrul, coloanele și graficele lui actualizate pe loc) sau sari peste; unul configurat la fel doar se deschide.

**Șabloane livrate.** Extrasele modulelor care listează un rând pe element sau pe piesă sunt extrase de câmpuri făcute din șabloane livrate cu Lapin: parasolare, rulouri exterioare (**Architecture → Roller shutter schedule**), porți, balcoane, plinte, lifturi, mobilier, echipamente MEP, schele, plantări, lemnul acoperișurilor, lemnul și panourile CLT. **Glafuri și solbancuri** listează glafurile și solbancurile ferestrelor, un rând pentru fiecare fel, cu câte sunt și ferestrele lor, pentru furnizor (**Architecture → Extras de glafuri și solbancuri**; vezi [Uși și ferestre](doors-windows.md#poziția-tocului-și-solbancurile)). Butoanele lor din panglică (**Extras de parasolare**, **Extras de porți**, **Extras de lemn**…) și lista **+** fac extrasul de câmpuri, cu aceleași coloane, ordine și totaluri ca înainte; **Configurează…** îl schimbă apoi ca pe oricare altul, iar **Șablon…** îți păstrează varianta ca șablon propriu. **Din șablon…** le arată la **Livrate cu Lapin**. Extrasele făcute de o versiune mai veche se deschid la fel ca înainte. Încă trei șabloane sunt oferite alături de extrase care rămân cum sunt: **Bare metalice** (lista fixă pune un total sub fiecare hală), **Piese metalice** (linia de totaluri numără și sudurile) și **Bare pe poziții** (rândurile extrasului de armătură, cu o linie de totaluri pe diametru; extrasul fix își păstrează notele și coloana partițiilor). Cartelele de tâmplărie, extrasul de armătură, cofrajele și formularele de deviz rămân cum sunt. Patru liste editabile sunt oferite alături de extrasele fixe, care rămân cum sunt: **Listă de încăperi** (coloanele, ordinea și aria totală a extrasului de încăperi), **Listă de uși** și **Listă de ferestre** (lista extrasului de tâmplărie fără cartele, un rând pentru fiecare tip cu numărul lui total; numărul pe niveluri rămâne în cel fix) și **Listă de tipuri de pereți** (fiecare tip de perete folosit, cu marca, grosimea, numărul de pereți, R și U; straturile rămân în **Alcătuiri de tipuri**). Fă una cu **Execuție → Extrase… → Din șablon…**, la **Livrate cu Lapin**, apoi schimb-o cu **Configurează…** ca pe orice extras de câmpuri.

![Extrasul de parasolare, un extras de câmpuri făcut din șablonul lui livrat](shots/shipped-sunshade-schedule.webp)

![Din șablon…: șabloanele livrate cu Lapin, apoi cele de pe acest calculator](shots/shipped-templates.webp)

## Numele de câmpuri ale biroului

Birourile numesc diferit același lucru: *Faza* poate fi `Pset_Firma.Etapa` într-un fișier și `ArchiCADProperties.Faza` în altul. **Gestionare → Setările proiectului… → Nume de câmpuri…** (sau **Nume de câmpuri…** din bara unui extras de câmpuri) ține numele biroului tău: fiecare are un nume, sursele lui în ordine și o descriere. Un nume citește prima sursă pe care o are elementul, deci un extras, o etichetă, o formulă sau un filtru cere **Phase** și primește proprietatea potrivită din orice fișier vine elementul. Un nume care e și o cantitate standard (Length, NetSideArea…) completează acea cantitate pentru elementele importate al căror fișier n-o are, deci o văd antemăsurătoarea și devizul. Numele de câmpuri sunt nume după care ceri o proprietate; nu redenumesc rândurile unui extras de uși sau ferestre (vezi [Numele rândurilor și limba lor](#numele-randurilor-si-limba-lor)).

![Tabelul numelor de câmpuri](shots/field-names.webp)

**Aplică** înlocuiește tabelul dintr-un singur pas. **Importă…** și **Exportă…** citesc și scriu un fișier `.lapinaliases`; **Păstrează în biblioteca acestui calculator** păstrează setul pentru alte proiecte, iar dialogul citește și scrie și folderele firmei.

## Borderoul planșelor

Un **Borderou planșe** listează planșele proiectului: lista de desene de pe foaia de capăt. Îl faci cu **+** de lângă **Extrase** în browserul proiectului (**Borderou planșe**) sau din **Construcție → Extrase…**, și îl pui pe o planșă ca orice extras (**Pune pe planșă…**). Se calculează din planșe de fiecare dată când e desenat: adaugi o planșă, renumerotezi planșele sau schimbi un titlu, și borderoul de pe foaia de capăt, PDF-ul și CSV-ul lui se schimbă odată cu ele. Planșa pe care stă e listată și ea.

Implicit arată coloanele **Number** (numărul), **Title** (titlul), **Scale** (scara), **Revision** (revizia) și **Issue date** (data emiterii), planșele în ordinea numerelor (A-2 înainte de A-10), sub câte un titlu pentru fiecare disciplină. Bara lui de unelte stabilește restul:

- **După disciplină**: un rând de titlu îngroșat, pe toată lățimea tabelului, pentru fiecare disciplină, cu planșele ei dedesubt; debifează-l pentru o singură listă. O planșă fără disciplină intră la prima disciplină a proiectului (Arhitectură), ca în browserul proiectului.
- **Ordinea disciplinelor**: scrie numele lor sau codurile din **Numerotarea planșelor**, separate prin virgulă: `A, P, M, E, G`. Disciplinele pe care nu le numești urmează, în ordinea proiectului.
- **Coloane**: bifează coloanele de arătat (se tipăresc cu aceste nume în engleză, ca tabelul oricărui modul), dintre Number (numărul), Title (titlul), Discipline (disciplina), Kind (tipul de desen din Numerotarea planșelor), Scale (fiecare scară a vederilor de pe planșă, `1:50, 1:100`), Revision și Status (revizia și starea din cartuș, pe care o emitere le scrie), Issue date și Last issue (data și numele ultimei emiteri în care a plecat planșa, din **Emite…**) și Paper (formatul). O coloană bifată se adaugă la sfârșit.
- **Toate felurile**: debifează tipurile de desen pe care borderoul le lasă deoparte, de pildă desenele de execuție sau detaliile. Tipurile sunt cele din Numerotarea planșelor (al planșei, altfel al primei ei vederi).

Scrie în **Editorul tabelului** ca să schimbi o planșă: numărul, titlul și disciplina pe care le scrii intră în planșa însăși (un singur pas de anulare; un număr pe care îl are altă planșă e refuzat). Orice altă celulă scrisă rămâne pe borderou, peste valoarea planșei. O sortare după o coloană păstrează planșele fiecărei discipline sub titlul ei. Un text mai lung decât coloana trece pe rândul următor și rândul crește (**Text pe mai multe rânduri**), ca în orice extras. Un **tabel de desen** face la fel: textul se încadrează la lățimea coloanei, iar un rând crește ca să-l cuprindă când înălțimea lui e **potrivit textului** (implicit pentru un tabel nou); un rând cu înălțime fixă își păstrează înălțimea, așa că bifează **potrivit textului** la un tabel făcut de un script cu rânduri fixe.

![Borderoul planșelor pe foaia de capăt, pe discipline](shots/sheet-index.webp)

## Exportul

**CSV** și **XLSX** din bară exportă extrasul ca tabel de calcul (un XLSX are câte o foaie pentru fiecare tabel). Celulele îmbinate ale unui extras de câmpuri sunt îmbinate și în XLSX; CSV-ul scrie valoarea pe fiecare rând. În aplicația desktop, Lapin te întreabă unde să salveze fișierul și propune numele extrasului; în browser fișierul se descarcă. Tipurile de pereți și de plăci exportate se salvează la fel.
