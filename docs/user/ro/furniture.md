---
title: Mobilier
order: 47
summary: Canapele, canapele de colț, fotolii, scaune, paturi, dulapuri, comode, biblioteci, bufete, mese, birouri, bucătării în șase dispuneri și obiecte sanitare, din tipuri parametrice, puse lângă pereți cu un clic.
---

## Așezarea mobilierului

Tabul **Interior** are, după finisaje, o singură unealtă, **Plasează mobilier**, pentru orice fel de piesă: felul se alege în bara liniei de comandă (grupat în scaune și canapele, paturi, depozitare, mese și modele), iar fiecare fel își păstrează literele: **Sofa** (canapea, <kbd>SO</kbd>), **Corner sofa** (canapea de colț), **Armchair** (fotoliu, <kbd>AC</kbd>), **Chair** (scaun), **Bed** (pat, <kbd>BD</kbd>), **Bedside table** (noptieră), **Wardrobe** (dulap, <kbd>WD</kbd>), **Chest of drawers** (comodă), **Bookcase** (bibliotecă), **Sideboard** (bufet), **Table** (masă, <kbd>TB</kbd>), **Coffee table** (măsuță de cafea) și **Desk** (birou). Alegi felul și dai clic în plan.

Un clic lângă un perete lipește piesa de el. Spatele ei stă pe fața peretelui (pe tencuială, nu pe miez), fața ei privește spre încăpere și alunecă de-a lungul peretelui până nu mai intră în peretele din colț. Un clic mai departe de pereți pune piesa exact unde ai dat clic.

Cât timp unealta e pornită, bara liniei de comandă arată:

- **tipul** pe care îl pune unealta, ales dintre tipurile proiectului de acel fel (dacă nu există încă niciunul, primul se face când pui piesa);
- **rotația**, 0°, 90°, 180° sau 270°, pentru o piesă care stă liberă;
- **Against walls** (lângă pereți), pe care o poți opri ca piesa să stea exact unde dai clic, chiar lângă un perete.

Panoul de proprietăți arată același tip înainte de clic, cu dimensiunile lui și **Edit types…**.

![O cameră de zi, o bucătărie și un dormitor mobilate, în plan](shots/furniture-plan.webp)

Planurile desenează mobilierul prin simbolul lui, ca în convenția de desen, nu tăiat:

- canapeaua cu spătarul, brațele și pernele;
- patul cu tăblia, pernele și pilota întoarsă;
- dulapul cu bara de umerașe și ușile;
- bucătăria cu chiuveta și plita, iar corpurile de sus întrerupte.

Fațadele și secțiunile desenează corpurile, cu hașurile materialelor lor. În 3D piesele sunt corpuri low-poly făcute de Lapin.

![Casa mobilată în 3D](shots/furniture-3d.webp)

## Mobilier cu gazdă

O piesă de mobilier are o **gazdă**, cum are ușa peretele ei, ca să rămână unde îi e locul când clădirea se schimbă:

- ce **se prinde pe perete** — un WC, un bideu sau un lavoar suspendat, un mobilier de baie suspendat, corpuri „floating”, un port-prosop, o bară de sprijin, o oglindă, un model montat deasupra pardoselii — stă **pe fața peretelui** de care se sprijină. Muți, rotești sau îngroși peretele și piesa merge cu el; lungești sau scurtezi peretele și piesa rămâne pe loc; împarți peretele și ea rămâne pe partea ei. Trasă singură, alunecă de-a lungul peretelui sau trece pe fața altui perete dacă o lași mai aproape de acela;
- ce **stă pe pardoseală** — mese, paturi, canapele, dulapuri, echipamente — este **în încăperea** în care stă. O muți în altă încăpere și e în aceea. Înălțimea ei se măsoară de la pardoseala finită a încăperii.

**CU GAZDĂ** din bara liniei de comandă (pornit implicit) așază piesele așa; oprește-l ca să așezi o piesă liberă. O bucătărie nu are gazdă: se desenează de-a lungul peretelui și se potrivește cu el prin comenzile ei.

Selectează o piesă ca să vezi **Gazda** în Proprietăți: peretele sau încăperea (un clic o selectează), cum stă (pe fața peretelui, în încăpere) și butoanele **Schimbă fața** (pe cealaltă față a peretelui), **Desprinde** (liberă acolo unde stă) și **Alege gazda** (peretele pe care stă sau încăperea în care stă, păstrându-i locul).

O piesă pe perete are și valorile secțiunii Gazdă, ca ancorele din AutoCAD Architecture:

- **De-a lungul**: distanța ei de-a lungul peretelui, **măsurată de la** începutul, sfârșitul sau mijlocul peretelui, ori de la începutul sau sfârșitul deschiderii libere în care se află (între pereții care îl întâlnesc), **până la** începutul, mijlocul sau sfârșitul ei. Alegerea se păstrează pe piesă: măsurată de la capătul peretelui, își păstrează distanța față de acel capăt când peretele e lungit sau scurtat acolo. Scrie o valoare ca s-o muți.
- **În grosime**: cât stă depărtată de fața peretelui.
- **Pe verticală**: baza, mijlocul sau partea ei de sus deasupra pardoselii de la care se măsoară.
- **fx** lângă De-a lungul sau Pe verticală primește o formulă: `= host.length / 2`, `= (host.clearSpan - self.width) / 2`, `= host.spanStart + 0.3`, și parametrii piesei (`self.width`, `self.height`). Enter o calculează o dată; cu **Păstrează formula** bifat e păstrată (fx apare aprins) și calculată din nou de fiecare dată când se schimbă peretele, așa că o oglindă rămâne la mijlocul unui perete care crește. Cât timp formula e păstrată, piesa revine la ea dacă o muți de mână; scoate bifa (o formulă goală) ca s-o muți liber. O formulă păstrată care nu se mai poate calcula lasă piesa unde era, iar rândul De ce spune de ce.

![Secțiunea Gazdă a oglinzii: De-a lungul cu formula păstrată (fx aprins), În grosime și Pe verticală](shots/furniture-host-formula.webp)

Aparatele (prize, întrerupătoare, corpuri de iluminat pe perete) au aceleași valori sub **Montat pe**, iar ușile, ferestrele și golurile păstrează aceleași repere când sunt date prin `host.setRef` (câmpul lor **De-a lungul peretelui** rămâne cum era).

Dacă gazda e ștearsă, sau încăperea e redesenată încât nu mai cuprinde piesa, piesa rămâne exact unde era, liberă, iar rândul „De ce” din Proprietăți spune **Fără gazdă: era pe W12**, cu **Alege gazda** alături. **Anulează** aduce gazda înapoi cu piesa pe ea.

În IFC, o piesă de pe perete se scrie cu un `IfcRelConnectsElements` numit „Mounted on”; o piesă dintr-o încăpere rămâne în nivelul ei și e referită în `IfcSpace`-ul încăperii (`IfcRelReferencedInSpatialStructure`). Amândouă sunt citite înapoi când fișierul e deschis în Lapin.

![Un WC suspendat și o oglindă pe peretele lor, mutate odată cu el; masa rămâne în încăperea ei](shots/furniture-hosted.webp)

![Gazda WC-ului în Proprietăți](shots/furniture-host-properties.webp)

## Scaune în jurul mesei și bucătăria

**Chairs round a table** (scaune în jurul mesei): dai clic pe o masă sau pe un birou. Scaunele se pun pe laturile lungi, cam câte unul la 600 mm, și câte unul la fiecare capăt, dacă e destul de lat; masa rotundă le primește pe un cerc. Fiecare scaun privește spre masă. Biroul primește scaune doar în față. Scaunele sunt de tipul ales pentru unealta **Chair**.

**Kitchen** (bucătăria, <kbd>KT</kbd>) se desenează cu două puncte de-a lungul unui perete:

- lungimea liniei e lungimea bucătăriei, iar spatele ei stă pe fața peretelui;
- corpurile de jos se împart egal, la aproximativ 600 mm;
- are blat, chiuvetă și plită (locul lor de-a lungul bucătăriei se alege pe tip), corpuri sus și o coloană pentru frigider la un capăt.

**Length** (lungimea) bucătăriei rămâne de modificat în proprietăți, iar corpurile se împart din nou.

### Dispunerile bucătăriei

Un tip de bucătărie are o **Layout** (dispunere): **One wall** (rândul drept), **Galley** (două rânduri paralele cu un culoar între ele), **L-shaped**, **U-shaped**, **Island** (un rând pe peretele din spate și o insulă separată, cu culoarul ei) sau **Peninsula** (un L cu un rând care iese din braț, cu blatul în consolă pentru scaune înalte). Alegerea ei pornește tipul de la mărimile dispunerii, iar fiecare rămâne editabilă lângă previzualizare: lungimile brațelor de la peretele din spate, culoarul dintre rânduri, lungimea rândului opus, lungimea, adâncimea și locul insulei, lungimea și consola peninsulei și, la un L sau o peninsulă, colțul pe stânga sau pe dreapta.

![Cele șase dispuneri în plan: pe un perete, paralelă, în L, în U, cu insulă și cu peninsulă](shots/kitchen-layouts.webp)

**Sink on** și **Hob on** le pun pe rândul principal sau pe cealaltă parte (braț, rândul opus, insulă, peninsulă), **Sink at** și **Hob at** spun unde de-a lungul ei, iar **Tall unit (fridge)** stă la un capăt liber. Corpurile de colț sunt oarbe; corpurile de sus sunt doar pe rândurile lipite de un perete, nu pe insulă sau pe peninsulă.

![Un tip de bucătărie: în L](shots/kitchen-layout-types.webp)

**Kitchen** (<kbd>KT</kbd>) desenează orice dispunere cu două puncte de-a lungul peretelui pe care stă rândul principal: linia îi dă lungimea, spatele pe fața peretelui, iar un L, o peninsulă, un U sau o bucătărie paralelă se strecoară în colțul sau între pereții lângă care e trasă. **Flip** dă unui L sau unei peninsule colțul pe cealaltă parte. Extrasul de mobilier numește dispunerea și arată adâncimea amprentei. În IFC rămâne un IfcFurniture de un tip Kitchen definit de utilizator.

### Corpurile și aparatele bucătăriei

Un tip de bucătărie își poate înșira propriile **corpuri** sub parametrii lui, în **Furniture types**, pe două rânduri:

- **Base line** (rândul de jos): corpurile rândului principal, de la stânga privind din față (după un colț orb);
- **Wall line** (rândul de sus): corpurile agățate deasupra lui.

**Add** adaugă un corp de felul ales la capătul rândului. **Typical run** pornește rândul de jos de la o chiuvetă, o mașină de spălat vase, un corp cu sertare și o plită peste cuptor. Săgețile mută un corp la stânga sau la dreapta, iar coșul îl scoate.

Fiecare corp are o **lățime**. Un corp de mobilier ia orice lățime între 100 și 800 mm: alegi 150, 200, 300, 400, 450, 500, 600 sau 800 ori scrii alta. Un aparat ia dimensiunile în care se fabrică. Pe rândul de jos sunt:

- **Base unit** (corp de jos), cu **Front** (fața): un sertar peste o ușă, uși (una sau două, cu partea pe care are balamalele o ușă singură, **Hinged on the**), sertare (1–4), sertare pentru oale (un sertar mic peste două adânci) sau rafturi deschise;
- **Sink unit** (corp cu chiuvetă): chiuvetă simplă, cu 1½ cuve, dublă (de la 800) sau de colț, cu baterie obișnuită, cu duș extractibil sau fără. Chiuveta de colț intră în colțul orb când stă lângă el.
- **Hob over an oven** (plită peste cuptor), de 600, 800 sau 900, cu inducție sau pe gaz, cu sau fără cuptor dedesubt;
- **Freestanding cooker** (aragaz de sine stătător), de 500, 600 sau 900, cu inducție sau pe gaz. Blatul se oprește de o parte și de alta a lui.
- **Dishwasher** (mașină de spălat vase) încorporată, de 450 sau 600, în spatele unei fețe pe toată înălțimea, ca celelalte;
- **Fridge** (frigider): sub blat, înalt încorporat (ușa frigiderului peste ușa congelatorului) sau de sine stătător;
- **Oven tall unit** (coloană pentru cuptor), cu sertare sub cuptor și o ușă deasupra;
- **Tall unit** (coloană), cu uși sau rafturi deschise;
- **Filler** (panou de completare) și **Gap** (gol).

O coloană, un frigider sau o coloană pentru cuptor are **Height** (înălțimea) ei. Pe rândul de sus, un **Wall unit** (corp sus) are uși, uși vitrate sau rafturi deschise, **Height** (înălțimea) lui și **From the floor** (înălțimea de la pardoseală). Lăsate goale, iau valorile rândului. **Hood** (hota) e cu coș (la 650 deasupra blatului, cu tubul până sus la corpurile de sus) sau integrată într-un corp sus. **Gap** lasă peretele liber. Corpurile de sus ocolesc coloanele.

Fără un rând de sus înșirat, fiecare corp de jos primește un corp sus de lățimea lui, iar o plită sau un aragaz primește o hotă cu coș. La insulă sau peninsulă, **Hood over the hob there** agață o hotă deasupra plitei de pe ea.

Ce lasă corpurile din rând se împarte egal, ca înainte, iar sub 100 mm devine panou de completare. Corpurile care nu încap în rând sunt lăsate deoparte, iar previzualizarea și elementul o spun. **Fit to units** (potrivește la corpuri), din proprietățile bucătăriei, îi dă lungimea de care au nevoie corpurile: a lor, plus colțul orb și coloana de la capăt. Un tip fără corpuri proprii se construiește ca înainte.

În plan, fiecare corp are simbolul lui:

- deschiderea ușilor de jos, întreruptă și doar la detaliul cel mai fin;
- cuvele chiuvetei și bateria;
- zonele plitei sau arzătoarele;
- coloanele, cu diagonale;
- **DW** pe mașina de spălat vase, **F** pe frigider și **OV** pe coloana pentru cuptor;
- corpurile sus și hotele, ca linii de deasupra.

Fațadele și 3D-ul arată fiecare față, mâner și aparat.

Materialele au două roluri în plus: **Plinth** (soclul) și **Handles** (mânerele), pe lângă fronturi, corp, blat, metal și sticlă. Un tip de bucătărie făcut înainte de asta ia pentru soclu materialul corpului, iar pentru mânere pe cel al metalului.

![Corpurile unui tip de bucătărie: rândul de jos și cel de sus, cu previzualizarea motorului](shots/kitchen-units-types.webp)

![O bucătărie cu corpuri și aparate amestecate, în 3D](shots/kitchen-units-3d.webp)

**Interior → Kitchen units** face un extras cu corpurile fiecărei bucătării, de la stânga, rândul de jos apoi cel de sus, cu lățimea, înălțimea și fața sau aparatul. În IFC bucătăria rămâne un singur IfcFurniture de tipul ei, iar corpurile merg cu tipul, deci Lapin le citește înapoi.

## Corpuri de mobilier și mobilier modern

**Interior → Plasează mobilier**, cu felul pus pe **Corpuri de mobilier** (la Depozitare), pune mobilier făcut din plăci: dulapuri, biblioteci, bufete, comode TV, comode, mobilier de baie cu lavoar, birouri, mobilier de hol, paturi și noptiere. Fiecare se configurează în **Tipuri de mobilier**. Alege acolo **Corpuri de mobilier** și o **Presetare**, apoi **Tip nou**. Presetarea dă dimensiunile, baza, blatul și corpurile, iar fiecare valoare rămâne de modificat. Dacă alegi mai târziu altă presetare, tipul repornește din valorile ei și își păstrează materialele.

O piesă e făcută din unul sau mai multe **corpuri** alăturate, de la stânga, privit din față:

- **Corp** adaugă unul la capăt, butonul de împărțire îl taie în două jumătăți, săgețile îl mută, iar coșul îl scoate.
- Un corp cu **Lățime** și-o păstrează. Corpurile fără lățime împart ce lasă celelalte din lățimea piesei. **Potrivește lățimea** face piesa cât corpurile ei de lată, când toate au lățime. Corpurile care nu încap sunt lăsate deoparte, iar previzualizarea o spune.
- Un corp cu **Înălțime** proprie e mai jos decât piesa, ca partea joasă a unui mobilier de hol.
- Un **Spațiu pentru picioare** e un corp fără cutie, ca locul de sub un birou. Blatul trece peste el, iar la capătul piesei o laterală susține blatul.

Fiecare corp are **zone** suprapuse de jos în sus, cu un separator între fiecare două. Lista le arată așa cum stau, cea de sus prima. Săgeata adaugă o zonă peste cea de sus. O zonă are **Înălțimea** ei sau o **Parte din rest**, și **Fața**:

- **Rafturi deschise**;
- **Uși**: de la 1 la 4, o singură ușă cu **Balamale pe partea** stângă sau dreaptă, **Vitrate** sau nu;
- **Sertare**: de la 1 la 6, fiecare cu cutia lui în spate. **Înălțimi în proporție, de sus** le dă înălțimile: 1:1:2 face sertarul de jos de două ori mai înalt decât celelalte. Gol, sunt toate la fel.
- **Clapetă**, care **se ridică** sau **se coboară**.

În spatele rafturilor deschise, al ușilor sau al unei clapete, o zonă poate avea **Rafturi** (reglabile, dacă nu debifezi **Rafturi reglabile**) și o **Bară de umerașe**. În spatele ușilor poate avea și **Sertare interioare**, jos. Sertarele sub uși sunt două zone în același corp: sertarele jos, cu înălțimea lor, și ușile deasupra.

Secțiunile de sub presetare dau restul:

- **Construcție**: grosimea plăcilor corpului, a panoului din spate, a rafturilor și a fronturilor; blatul și fundul corpului **între laterale** sau **peste laterale**; spatele **încastrat** (la 10 mm de muchia din spate) sau **aplicat pe spate**.
- **Bază**: un **Soclu**, cu înălțimea și retragerea lui; **Picioare** (metal subțire, lemn conic sau o sanie), cu înălțimea lor; **Suspendat pe perete**, cu înălțimea feței de jos; sau **Niciunul**. Pe soclu sau pe picioare, înălțimea piesei e până la blatul ei. Suspendată, înălțimea e a piesei, iar **Agățat la** spune unde e fața ei de jos.
- **Blat**: **Niciunul** (capacele corpurilor), **Cu consolă** (depășește fața și capetele cu consola lui) sau un **Blat de lucru** (depășește doar fața), cu grosimea lui. **Decupaj pentru lavoar în blat** taie locul lavoarului unui mobilier de baie și îl desenează cu bateria lui.
- **Fronturi**: **Placă**, **Cu ramă** (montanți și traverse în jurul unei tăblii retrase) sau **Canelat** (caneluri verticale tăiate în front). Mânerele pot fi **Niciunul** (push-to-open), un **Profil J** frezat în muchia fronturilor, o **Bară**, un **Buton** sau un **Mâner pe muchie**. **Uși glisante pe toată lățimea** pune atâtea uși glisante pe două șine, în fața tuturor corpurilor, ca la un dulap.

Un pat făcut din presetarea **Pat** are cadrul, o tăblie cât tipul de înaltă, o placă de bază, salteaua și pernele. Are **Înălțimea saltelei** și sertare dedesubt, pe ambele părți, pe stânga sau pe dreapta.

Butoanele din **Stiluri** aplică un aspect modern peste valorile tipului, într-un singur pas:

- **Fără mânere, push-to-open**;
- **Profil J (mâner integrat)**;
- **Picioare subțiri de metal**;
- **Suspendat, prins de perete**;
- **Fronturi canelate**;
- **Bicolor, lemn și culoare**: corpul și blatul de stejar, fronturile verde salvie;
- **Fronturi cu ramă, butoni**.

Materialele au rolurile lor: corpul, fronturile, blatul, spatele, soclul, picioarele, mânerele, sticla, metalul (bara, bateria) și lenjeria (salteaua patului). Materialele cu care pornește Lapin sunt orientative: numește-le pe ale tale.

Fiecare placă e un solid din materialul ei. În plan piesa își arată conturul, linia fronturilor, îmbinările dintre corpuri și, la detaliul cel mai fin, deschiderea ușilor, întreruptă. O piesă agățată mai sus de 1,2 m se desenează ca element de deasupra planului de secțiune. Fațadele și 3D-ul arată plăcile, fronturile și mânerele.

Previzualizarea arată **Lista de debitare** a tipului: fiecare piesă (laterale, fund, capac, spate, separatoare, rafturi, soclu, cutiile sertarelor, apoi fronturile separat) cu corpul ei, lungimea pe direcția fibrei × lățimea × grosimea și câte sunt. **Interior → Listă de debitare** face lista de debitare a tuturor tipurilor de corpuri din proiect, înmulțită cu piesele lor. Listează doar plăcile: glisierele, balamalele, picioarele și mânerele sunt feronerie. Fibra plăcilor corpurilor vine din configurator: lateralele, laturile de capăt și spatele merg în sus, fundul, capacul, rafturile și soclul de-a lungul corpului, cutiile sertarelor pe lungimea lateralelor lor, iar fiecare front după stilul lui. **Rotește fibra** lucrează pe piesele și solidele Studio, nu pe plăcile configuratorului: pentru un corp ale cărui plăci vrei să le rotești una câte una, folosește o piesă din **Studio → Piese** (de exemplu corpul de dulap din Bibliotecă) și vezi [Rotește fibra](studio-parts.md#roteste-fibra-intoarce-fibra-unei-placi-cu-un-clic).

![Configuratorul de corpuri de mobilier: presetarea, stilurile, construcția, corpurile și zonele lor, lângă previzualizarea motorului și lista de debitare](shots/casework-types.webp)

![Corpuri de mobilier în 3D: un bufet pe picioare conice, o comodă TV canelată suspendată, un dulap și un birou](shots/casework-3d.webp)

În IFC o piesă de mobilier din corpuri e un IfcFurniture al tipului ei, cu tipul predefinit al presetării (SHELF pentru o bibliotecă, DESK, BED sau USERDEFINED cu Wardrobe, Sideboard, TV unit, Bathroom vanity…). Corpurile ei călătoresc cu tipul, așa că Lapin le citește înapoi. Felurile dulap, bufet și comodă făcute înainte rămân cum erau.

## Mobilier din modele

**Interior → Dintr-un model** pune mobilier moale și cu forme, făcut din modele gata: canapele, o canapea cu șezlong, secțiuni de canapea de colț, un taburet, fotolii, un fotoliu reclinabil, scaune, un scaun de birou, scaune de bar, bănci, mese de dining, rotunde și de cafea, o măsuță laterală, lămpi de podea, de masă, suspendate și aplice, plante în ghiveci și covoare. Modelele sunt rețele de triunghiuri simple, sub licența CC0 (Furniture Kit de la Kenney), livrate cu Lapin, cu sursa și licența fiecăruia înregistrate.

Un model se **întinde pe zone**: pe fiecare axă are o bandă care se întinde, iar ce e înainte și după ea își păstrează mărimea. Dacă lățești o canapea, brațele și picioarele rămân cum sunt și crește șezutul, așa că o canapea de două locuri devine una de trei. Dacă faci o masă mai înaltă, cresc doar picioarele, iar blatul își păstrează grosimea. Mesele rotunde, abajururile lămpilor și plantele se scalează întregi pe orizontală. Fiecare model are o mărime minimă și una maximă; o mărime dincolo de ele rămâne la limită.

Cel mai repede ajungi la unul din [catalogul de pus](interface.md#catalogul-de-pus) (**Interior → Mobilierul meu…**): fiecare model e acolo separat, cu imaginea lui, în grupa lui (canapele, fotolii, scaune, mese, lămpi, plante, covoare). Dai clic pe unul și unealta **Plasează mobilier** îl așază; prima piesă face tipul lui în proiect, iar următoarele folosesc același tip.

În **Tipuri de mobilier**, alege **Dintr-un model** și un model, apoi **Tip nou**. Un tip dintr-un model are:

- **galeria** de modele pe grupe (canapele, fotolii, scaune, mese, lămpi, plante, covoare): dă clic pe alt model ca să schimbi modelul tipului, iar tipul ia mărimea și materialele acelui model;
- **lățimea**, **adâncimea** și **înălțimea**, fiecare între limitele modelului (ține mouse-ul pe un câmp ca să le vezi). Previzualizarea de alături e a motorului, așa că arată întinderea pe măsură ce scrii: planul văzut de sus și fața în culorile tipului;
- **Agățat la**, pentru o lampă suspendată, o aplică sau o lampă de masă: înălțimea feței de jos;
- **Stilurile** (Nordic, Închis, Cald, Delicat), care pun materialele tuturor părților dintr-un singur pas, și câte un rând de culori pentru fiecare parte: tapițeria, accentul (bordura unui covor, a doua țesătură), corpul, blatul, picioarele, metalul, sticla, abajurul, frunzișul și ghiveciul. Materialele sunt orientative: scrie-le pe ale tale în materialele de dedesubt.

În plan o piesă dintr-un model e corpul ei văzut de sus, desenat de motor fără liniile ascunse; o canapea își arată și locurile, la 1:50 și mai fin. O lampă agățată mai sus de 1,2 m se desenează ca element de deasupra planului de secțiune. Mesele, scaunele, covoarele și lămpile de sine stătătoare stau unde dai clic; canapelele, fotoliile și măsuțele laterale se lipesc de cel mai apropiat perete, ca restul mobilierului.

O lampă luminează vederile 3D Mediu și Realist după ce are date de lumină: selecteaz-o și alege **Fă-l sursă de lumină** în secțiunea ei **Corp de iluminat** (pe tipul ei, deci toate lămpile tipului luminează), apoi lumenii și temperatura de culoare, iar la **De la** aproape de vârf, pentru un abajur. Vezi [Lumini și noaptea](views.md#lumini-și-noaptea).

![Dialogul Tipuri de mobilier cu o canapea dintr-un model: galeria, mărimea, stilurile și culorile, lângă previzualizarea motorului](shots/furniture-models-types.webp)

![O cameră de zi mobilată din modele: o canapea întinsă la 2,6 m, fotolii, o măsuță de cafea pe un covor, o lampă de podea și plante](shots/furniture-models-3d.webp)

În IFC o piesă dintr-un model e un IfcFurniture al tipului ei, cu tipul predefinit al modelului (SOFA, CHAIR, TABLE sau USERDEFINED cu Floor lamp, Plant, Rug…), iar corpul ei e rețeaua întinsă, ca B-rep fațetat sau ca set de fețe, după cum cere exportul. Modelul și mărimea călătoresc cu tipul, așa că Lapin le citește înapoi. Extrasul de mobilier le listează pe grupe și modele.

## Modele proprii

Un model făcut de tine, cumpărat sau descărcat (o canapea dintr-un catalog, o lampă pe care ai modelat-o) poate fi folosit ca modelele lui Lapin, dacă e un **GLB** (glTF binar). În **Tipuri de mobilier**, **Importă model (GLB)…** deschide **Modelele tale de mobilier**: lista lor în stânga și, sus în dreapta, butonul **Înapoi la tipurile de mobilier** (cel de închidere).

**Importul.** Alegi fișierul. Lapin îi citește dimensiunea și materialele și cere:

- un **Nume**;
- **Licența**: al cui e modelul și în ce condiții (CC0-1.0, CC-BY-4.0, propriu…). E obligatorie, așa că **Importă** rămâne gri fără ea: un model intră cu condițiile lui, iar ele călătoresc cu el oriunde ajunge;
- **Sursa**: autorul, site-ul, adresa de unde a fost descărcat;
- **Grupul** sub care apare în galerie (**Modelele mele** dacă îl lași gol).

![Importul unui GLB: numele, licența, sursa și grupul](shots/furniture-model-import.webp)

**Setările modelului.** Îl alegi din listă ca să schimbi:

- **Dimensiune (lățime, adâncime, înălțime)**: cu ce pornește un tip nou al lui, și **Dimensiune minimă** și **Dimensiune maximă** pe care le poate lua;
- **Agățat la**: înălțimea părții de jos, pentru o aplică sau un pendul (0: pe podea);
- **Se sprijină de un perete** și **Locuri**, ca la canapelele și fotoliile lui Lapin;
- **Materialele fișierului → roluri**: fiecare material din fișier primește un rol (upholstery, accent, body, top, legs, metal, glass, shade, foliage, pot, adică tapițerie, accent, corp, blat, picioare, metal, sticlă, abajur, frunziș, ghiveci). Un tip al modelului dă un material fiecărui rol, deci toate materialele cu același rol iau aceeași culoare, iar aspectele și culorile din dialogul de tipuri ajung la model;
- **Zone de întindere**: pentru fiecare axă o bifezi și tragi cele două cursoare ca să spui ce bandă se întinde. În afara benzii modelul își păstrează dimensiunea (brațele unei canapele, picioarele unei mese); înăuntru crește odată cu piesa. O axă fără zonă **se scalează întreagă**.

**Salvează** păstrează schimbările, iar tipurile făcute din model le urmează. **Șterge** scoate modelul, când nu mai e niciun tip făcut din el.

![Setările unui model: dimensiunile, rolurile materialelor și zonele de întindere](shots/furniture-model-editor.webp)

Înapoi în **Tipuri de mobilier**, modelele tale sunt în galerie după cele ale lui Lapin, în grupul lor; faci un tip dintr-unul cu **Dintr-un model**, ca la celelalte, și îi dai dimensiunea și culorile. Modelele tale merg cu proiectul și cu tipurile pe care le salvezi în **Mobilierul meu**.

### Un simbol pentru plan

Implicit, un plan desenează o piesă ca pe corpul ei văzut de sus. Un tip poate folosi în schimb un simbol al tău (vezi [Desen](drafting.md), Simboluri): în **Tipuri de mobilier**, **Simbol în plan** arată întâi simbolurile din categoria **Mobilier**, apoi pe celelalte; **Desenat de sus** se întoarce la corp. Simbolul e scalat la dimensiunea piesei, deci fiecare piesă a tipului urmează când tipul sau simbolul se schimbă. E pentru plan; **Simboluri pe vederi**, mai jos, dă și celorlalte niveluri și fațadelor simbolurile lor.

![Un tip dintr-un model propriu, cu simbolul lui în plan](shots/furniture-plan-symbol-field.webp)

![O canapea dintr-un model propriu, în plan, desenată de simbolul ei](shots/furniture-plan-symbol.webp)

### Simboluri pe vederi

Un singur tip poate ține toate desenele unui obiect: un contur simplu în planurile generale, unul detaliat în planurile de detaliu, linii curate în fațade și corpul lui în 3D. Desenează-le pe fiecare și păstrează-l cu **Salvează ca simbol…**: un simbol de plan cu punctul de inserție în mijlocul piesei, un simbol de fațadă cu punctul de inserție la mijlocul bazei piesei. Apoi alege-le în **Tipuri de mobilier**, la **Simboluri pe vederi**:

- **Plan la LOD 100**, **Plan la LOD 200** și **Plan la LOD 300**: simbolul pe care îl desenează un plan la acel nivel de dezvoltare (Setările vederii sau Vizibilitate / Grafică → nivelul de dezvoltare). Un plan la LOD 350 sau 400 desenează simbolul de la LOD 300. Un nivel fără simbol ia simbolul nivelului mai grosier, apoi **Simbol în plan**, apoi corpul văzut de sus.
- **Fațadă din față**, **Fațadă laterală** și **Fațadă din spate**: ce desenează fațadele și secțiunile în locul corpului, după latura pe care o văd. Simbolul lateral e desenat cum se vede din dreapta piesei și în oglindă din stânga ei. O latură fără simbol arată corpul proiectat, ca înainte.

O secțiune al cărei plan trece prin piesă îi taie în continuare corpul. Vederile 3D și desenele de execuție arată corpul. Previzualizarea arată simbolul din față în locul feței corpului. Planșele și PDF-ul tipăresc ce arată fiecare vedere, iar fiecare piesă a tipului urmează o schimbare a lui. Un tip fără niciunul dintre ele se desenează ca înainte.

![Simbolurile pe vederi ale unui tip de canapea: un contur pentru planurile la LOD 100 și fața ei pentru fațade](shots/furniture-symbols-by-view.webp)

### O mască sub piesă

O piesă de mobilier sau un obiect sanitar ascunde în plan ce e sub el: hașura finisajului de pardoseală al camerei și hașura suprafeței planșeului se opresc la conturul lui, în loc să treacă prin pat, masă sau vasul WC. Conturul e al piesei, din simbolul ei în plan (corpul văzut de sus sau simbolul tău): linia exterioară când una cuprinde tot simbolul, altfel cea mai mică formă din jurul lui. Planșele, PDF-ul și DXF-ul îl tipăresc la fel, fiindcă motorul le desenează pe toate. Culoarea unei camere rămâne sub piesă.

E **Mască sub mobilier** din stilul vederii (**Vedere → Setările vederii** pentru o vedere, **Gestionare → Stiluri de vedere** pentru toate vederile unui stil): pornită în fiecare stil al unui proiect nou. Un proiect făcut înainte de această opțiune își păstrează planurile cum erau, cu masca oprită în fiecare stil: bifeaz-o ca să mascheze. În **Tipuri de mobilier**, **Mască în plan** o oprește pentru un tip (hașura se vede prin el, ca înainte), iar **Umplere în plan** umple conturul piesei cu o culoare aleasă de tine, sub liniile ei.

## Obiecte sanitare

Grupul **Sanitare** din tabul **Interior** are **Obiect sanitar**: aceeași unealtă de plasare, pusă pe obiectele sanitare, pe care bara le arată sub **Sanitare**:

- un **WC**, suspendat sau pe pardoseală, cu rezervor încastrat (clapeta lui pe perete) sau monobloc;
- un **bideu**, suspendat sau pe pardoseală, cu baterie sau fără;
- un **lavoar**, dreptunghiular sau oval, pe perete, pe piedestal sau pe semipiedestal, cu bateria pe blat, din perete sau fără;
- un **mobilier de baie cu lavoar**: un corp cu sertare, suspendat sau pe soclu, cu lavoarul în blatul lui;
- un **duș**: cădiță dreptunghiulară sau semirotundă, înălțimea ei și paravanul: ușă batantă, panouri glisante, perete walk-in sau niciunul; bateria, bara și para pe peretele din spate;
- o **cadă**, cu panou frontal sau fără (fără el stă pe picioare), cu bateria pe margine, din perete sau fără;
- o **chiuvetă de bucătărie**, încastrată în blat: una sau două cuve, picurătorul la stânga sau la dreapta, bateria;
- **accesorii de baie**: port-prosop, bară de sprijin, oglindă și suport de hârtie igienică, fiecare agățat la înălțimea lui.

Un clic lângă un perete lipește obiectul de el, ca la mobilier: spatele unui WC sau al unui lavoar pe fața peretelui, fața spre încăpere, mutat cât să nu intre în peretele din colț. Un duș semirotund dat cu clic lângă un colț se așază în el.

Planurile desenează fiecare obiect cu simbolul obișnuit: vasul și capacul WC-ului, cu rezervorul; cuva, scurgerea și bateria lavoarului; marginea cădiței de duș, crucea care coboară spre sifon și deschiderea ușii (de la 1:200 în jos); cuva, scurgerea și bateria căzii; cuvele și picurătorul chiuvetei. Secțiunile, fațadele și 3D arată corpurile, cu materialele lor.

![O baie și o chiuvetă de bucătărie în plan](shots/furniture-sanitary-plan.webp)

![Baia în 3D](shots/furniture-sanitary-3d.webp)

În **Tipuri de mobilier** obiectele sanitare au grupul lor, **Sanitare**. Pe lângă lățime, adâncime și înălțime (la WC înălțimea e a capacului, la lavoar și la chiuvetă a marginii, la cadă a marginii de sus, la duș a parei), un tip de obiect sanitar are **Mărime uzuală**: dimensiunile în care se găsesc de obicei aceste obiecte, care dau tipului dimensiunile (și montajul care le însoțește) dintr-o singură alegere. Sunt **orientative**: dimensiunile unui producător sunt în catalogul lui, iar un tip poate lua orice dimensiune. **Proprie** înseamnă că dimensiunile tipului nu sunt dintre cele din listă. Materialele sunt pe roluri: ceramica, capacul WC-ului, bateriile și accesoriile, sticla dușului, oțelul chiuvetei, sticla oglinzii.

**Simbol în plan** arată întâi simbolurile din categoria **Sanitare**: un tip poate fi desenat cu un simbol desenat de tine, ca orice piesă de mobilier.

![Un tip de duș: dimensiunile uzuale și previzualizarea](shots/furniture-sanitary-types.webp)

În IFC un obiect sanitar e un **IfcSanitaryTerminal** al tipului lui, **IfcSanitaryTerminalType**, cu tipul predefinit: TOILETPAN, BIDET, WASHHANDBASIN (lavoarul și mobilierul cu lavoar), SHOWER, BATH sau SINK. Are punctele de racord ca **IfcDistributionPort**: apă rece și caldă la intrare (WC-ul doar rece, la rezervor), scurgerea la ieșire, în perete sau prin pardoseală, cu diametrul obișnuit (110 mm la WC). Un program de instalații, sau mai târziu modulul MEP al lui Lapin, își poate lega țevile de ele. Accesoriile sunt **IfcFurniture**, USERDEFINED cu felul lor (Towel rail, Grab bar, Mirror, Toilet roll holder). Lapin își citește înapoi obiectele sanitare ca piese native, editabile; panoul Proprietăți arată clasa cu care e scrisă o piesă.

Obiectele sanitare intră în extrasele de mobilier, cu celelalte piese.

## Proprietățile unei piese

Când selectezi o piesă, vezi:

- **Type** (tipul), felul și dimensiunile ei;
- **Rotation** (rotația);
- **Above the floor** (deasupra pardoselii), pentru o piesă ridicată pe un podest (la o piesă cu gazdă, înălțimea peste pardoseala finită);
- **Gazda**, peretele sau încăperea căreia îi aparține (vezi [Mobilier cu gazdă](#mobilier-cu-gazda));
- **Length** (lungimea), la bucătărie.

**Flip** (întoarce) dă piesei cealaltă mână, pe loc: șezlongul pe partea cealaltă, frigiderul la celălalt capăt, colțul canapelei pe partea cealaltă. Fața ei rămâne unde era. **Modify → Mirror** face același lucru.

**Rotește 90°** (lângă Flip, în Proprietăți) întoarce piesele selectate cu un sfert de tură pe loc; cu <kbd>Shift</kbd> apăsat le întoarce în sens invers. Câmpul **Rotation** primește orice unghi.

Mânerul din mijlocul piesei o mută; mânerul din fața ei o rotește, cu fața spre cursor.

![Proprietățile unei canapele](shots/furniture-properties.webp)

## Tipurile de mobilier

**Interior → Tipuri de mobilier** arată tipurile proiectului pe grupe (șezut, paturi, depozitare, mese, bucătărie), fiecare cu numărul de piese care îl folosesc. Alegi un fel și **New type** (tip nou), sau **Duplicate** (duplică) un tip ca să modifici o copie. Un tip are:

Un clic pe titlul unei grupe o strânge, iar încă unul o desface, ca o listă lungă să arate doar grupa pe care o cauți; Lapin ține minte ce e strâns până închizi aplicația.

- **numele**, **lățimea**, **adâncimea** și **înălțimea** (la canapea, a spătarului; la pat, a tăbliei; la bucătărie, a blatului);
- parametrii felului lui:
  - canapelele și fotoliile: locuri, brațe, lățimea brațului, înălțimea șezutului, un șezlong în stânga sau în dreapta cu lungimea lui, picioare;
  - canapeaua de colț: partea pe care e colțul și lungimea acelei laturi;
  - patul: înălțimea saltelei, tăblia, tăblia de la picioare, pernele, pilota întoarsă;
  - dulapul: numărul de uși, batante sau glisante, sertare jos, soclu;
  - comoda: rânduri și coloane de sertare;
  - biblioteca: rafturi și uși jos, până la o înălțime;
  - bufetul: uși și sertare;
  - masa: dreptunghiulară, rotundă sau ovală, pe patru picioare sau pe un picior central;
  - biroul: un corp cu sertare în stânga sau în dreapta;
  - bucătăria: lățimea corpurilor de jos, soclul, blatul, locul chiuvetei și al plitei, corpurile de sus, coloana și propriile corpuri (mai sus);
- **materialele** pe roluri: corp, tapițerie, blat, fronturi, lenjerie, metal, sticlă și, la bucătărie, soclu și mânere. Scrii orice nume de material; unul pe care proiectul nu-l are se face, iar **Manage → Materials** îi stabilește culoarea și hașurile.

Previzualizarea de lângă câmpuri arată simbolul din plan și fața tipului pe măsură ce îl schimbi. Toate piesele unui tip urmează orice schimbare a lui.

![Dialogul Furniture types cu o canapea și șezlongul ei](shots/furniture-types.webp)

## Biblioteca mea de mobilier

Un tip configurat bine (o bucătărie, un dulap, un birou din plăci, o canapea) poate fi păstrat pentru orice proiect în **Mobilierul meu**, biblioteca ta de pe acest calculator.

**Salvează în biblioteca mea…** din **Tipuri de mobilier** păstrează tipul ales. Îi dai:

- un **nume**;
- o **categorie**: bucătărie, living, dormitor, baie, birou, depozitare sau altele;
- **etichete**, despărțite prin virgulă (stejar, modern…);
- un **cod de articol** și un **preț orientativ**, dacă vrei. Amândouă sunt ale tale: Lapin nu vine cu prețuri.

Miniatura e desenată din previzualizarea tipului. Tipul pleacă cu tot ce îi trebuie: configurația și materialele lui, cu culorile, hașurile și imaginile lor.

![Salvează în biblioteca mea: numele, categoria, etichetele, codul de articol și prețul, lângă miniatură](shots/furniture-save-library.webp)

**Interior → Mobilierul meu…** deschide [catalogul de pus](interface.md#catalogul-de-pus) pe mobilier (tipurile proiectului, biblioteca, felurile Lapin și fiecare model, căutate împreună); butonul lui **Mobilierul meu…**, sau **Mobilierul meu…** din Tipuri de mobilier, arată biblioteca în miniaturi. O cauți după nume, etichetă, articol sau fel și o filtrezi după categorie și după etichetă. Pentru fiecare element:

- **Inserează** pune tipul în proiectul deschis și îl alege pentru unealta lui. Un material pe care proiectul îl are deja cu acel nume e folosit așa cum e, iar celelalte se creează. Dacă proiectul are deja un tip identic, se folosește acela și nu se face o copie. Fiecare inserare e un singur pas de anulare.
- **Așază** îl inserează și pornește unealta lui, ca următorul clic să pună o piesă. O bucătărie se desenează de-a lungul unui perete.
- **Redenumește**, **Etichete**, **Duplică** și **Șterge** schimbă doar biblioteca. Proiectele care au deja tipul îl păstrează.
- **Exportă** scrie elementul ca fișier `.lapinlib`. **Exportă tot…** scrie toată biblioteca, iar **Importă…** citește un fișier înapoi. Un element care e deja în bibliotecă neschimbat rămâne cum e. Când fișierul are un element pe care îl ai, dar schimbat între timp (același id), sau alt element cu numele unuia de-al tău, previzualizarea importului întreabă întâi: **Înlocuiește** (implicit pentru același element), **Păstrează-le pe amândouă** (implicit pentru același nume: *Scaun (2)*) sau **Sari peste**; vezi [Importul unui fișier de bibliotecă](interface.md#importul-unui-fisier-de-biblioteca-o-singura-previzualizare-aceleasi-alegeri).
- **Adaugă într-un șablon…** pune tipul într-unul din șabloanele tale de proiect, ca orice proiect pornit din el să aibă tipul.

![Mobilierul meu: miniaturile bibliotecii, căutate și filtrate, fiecare gata de inserat sau de așezat](shots/furniture-library.webp)

Pe desktop biblioteca e păstrată în dosarul tău Lapin, câte un fișier pentru fiecare element. În browser o păstrează browserul. Ca s-o muți între cele două sau pe alt calculator, o exporți și imporți fișierul. Un șablon de proiect păstrează tipurile de mobilier ale proiectului din care e salvat. **Salvează ca șablon…** poate adăuga și toate tipurile din Mobilierul meu (**Adaugă toate tipurile din Mobilierul meu**).

În aplicația desktop, **Mobilierul meu** are și un bloc **Folderele firmei**: fișierele `.lapinlib` din folderele firmei, un clic adăugând piesele lor în bibliotecă prin aceeași previzualizare a importului, iar **Salvează în folderul firmei…** scriind toată biblioteca sau o piesă într-un folder care poate fi scris.

![Mobilierul meu: fișierul din folderul firmei](shots/furniture-firm-folder.webp)

## Extrase și IFC

**Furniture schedule** (extrasul de mobilier) arată fiecare tip cu felul, dimensiunile, numărul de piese și încăperile în care stau, plus totalul. **Furniture by room** (mobilierul pe încăperi) arată ce stă în fiecare încăpere. Amândouă sunt în navigatorul proiectului, la **Schedules**, și se tipăresc și se exportă ca orice extras. Un tip de mobilier cu articol de deviz se plătește pe bucată în deviz.

În IFC o piesă e **IfcFurniture**, cu tipul predefinit al felului ei (SOFA, CHAIR, BED, TABLE, DESK, SHELF, sau USERDEFINED cu Wardrobe, Kitchen…). **IfcFurnitureType** e legat prin IfcRelDefinesByType, iar corpurile au materialele lor. Lapin își citește înapoi propriul mobilier ca piese native, care se pot edita. Mobilierul din alte programe intră ca referințe.
