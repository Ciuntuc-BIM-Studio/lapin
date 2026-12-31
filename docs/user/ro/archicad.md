---
title: Archicad
order: 128
summary: Iei în Lapin modelul unui Archicad deschis, prin add-on-ul gratuit Tapir, ca elemente native acolo unde Lapin refă corpurile proprii ale Archicad și ca referințe pentru restul, și trimiți IFC-ul din Archicad pe serverul Atrium al proiectului.
---

**Fișier → Colaborare → Archicad: Primește…** aduce în proiect elementele unui Archicad care rulează pe același calculator, în direct, fără un fișier IFC între ele. **Ia ultima versiune din Archicad** aduce apoi doar ce s-a schimbat în Archicad între timp, iar bara de stare spune când s-a schimbat. **Archicad: Trimite în Atrium…** pune Archicad să salveze un IFC și îl urcă pe serverul proiectului ca model de referință. Ambele sunt în aplicația desktop, nu în Lapin pentru browser, și ambele cer ca Archicad să fie deschis. **Fișier → Importă → Obiect de bibliotecă Archicad…** nu cere Archicad: citește obiecte de bibliotecă (`.gsm`) și face din ușile, ferestrele, stâlpii și grinzile lor tipuri ale proiectului ([Obiecte de bibliotecă](#obiecte-de-biblioteca)).

## Pregătirea

Lapin vorbește cu Archicad prin **Tapir**, un add-on gratuit (licență MIT) care adaugă comenzi la API-ul JSON propriu al Archicad.

1. Descarcă Tapir de pe [pagina lui de versiuni](https://github.com/ENZYME-APD/tapir-archicad-automation/releases): versiunea 2.0 sau mai nouă, pentru Archicad-ul tău (25 până la 30), pe Mac sau Windows. Instalează-l cum spune pagina lui.
2. Deschide Archicad cu proiectul pe care vrei să-l iei.
3. În Lapin, alege **Fișier → Colaborare → Archicad: Primește…**. Lapin caută Archicad-uri pe porturile 19723–19744 (un al doilea Archicad ia portul următor) și le listează pe fiecare cu proiectul, versiunea și portul.

Un Archicad fără Tapir, sau cu o versiune prea veche, apare cu ce e în neregulă și nu se poate primi din el până nu se repară. Dacă nu se găsește niciunul, dialogul spune asta și trimite la această pagină.

## Primirea

Alege Archicad-ul, iar dialogul îi citește modelul și spune ce ar face o primire: elementele pe tipuri, etajele, câte s-ar adăuga, actualiza sau șterge și ce rămâne pe dinafară. Apoi alegi:

- **Etaje**: **Fă etajele care lipsesc** (implicit) face câte un etaj Lapin pentru fiecare nivel (story) din Archicad pe care proiectul nu-l are și pune fiecare element pe al lui; **Doar etajele proiectului** pune totul pe etajele pe care proiectul le are deja.
- **Origine**: **Originea proiectului din Archicad** (implicit) sau **Punctul de teren din Archicad** (survey point), de unde încep coordonatele.
- **Recunoaște elementele** (pornit implicit): pereții (și cei curbi sau înclinați), planșeele, acoperișurile, stâlpii, grinzile, golurile și zonele devin elemente native Lapin acolo unde corespund corpului 3D al Archicad în limita a 1 mm sau 0,5 %; restul vin ca referințe. Oprește-l ca să primești totul ca referințe.
- **Georeferențiază proiectul după amplasamentul din Archicad** (bifat implicit): vezi [Georeferențierea](#georeferentierea).
- **Desenează 2D-ul din Archicad pe planul fiecărui nivel** (bifat implicit): vezi [Desenul 2D](#desenul-2d).
- **Primește ca o copie**, afișat doar când modelul din Archicad a fost trimis chiar din acest proiect: elementele vin cu id-uri proprii, lângă elementele de aici, care nu sunt atinse.

**Primește** rulează ca un singur pas de anulare, cu progres și un buton Anulează. Raportul spune câte elemente au venit native și câte ca referințe, ce s-a adăugat, actualizat, rămas neschimbat și șters, ce etaje s-au făcut și de ce au rămas elemente referințe (de exemplu un perete pe care Lapin nu l-a putut reface în toleranță).

Ca să păstrezi modelul primit pe server: primește-l, apoi **Fișier → Colaborare → Salvează pe server**.

### Datele proiectului

Primirea citește și **Project Info** din Archicad (File → Info → Project Info…) și o pune în datele proiectului din Lapin (**Gestionare → Datele proiectului…**), în același pas de anulare:

- Un câmp **gol** al proiectului se completează: numele proiectului din *Project Name*, numărul din *Project Number* (altfel *Project Code*, altfel *Project ID*), faza din *Project Status* când e una din fazele Lapin (DTAC, PT…; altfel devine numele fazei), beneficiarul și adresa lui, adresa amplasamentului (adresa completă, altfel rândurile, localitatea, județul, codul poștal și țara unite), proiectantul (*Company* din Archicad) cu adresa, numărul de înregistrare, telefonul și e-mailul, șeful de proiect (persoana de contact a firmei) și cine a desenat (*CAD Technician*).
- Un câmp pe care proiectul îl are **deja** cu altă valoare **nu se suprascrie niciodată**. Raportul îl arată cu ambele valori (În Lapin, În Archicad); bifează-le pe cele de luat și apasă **Ia valorile bifate** (încă un pas de anulare).
- Ce spune Archicad și nu ia niciun câmp (descrierea proiectului, cuvintele cheie, numele amplasamentului, autotextele proprii…) se păstrează separat, doar pentru citire: Datele proiectului le arată sub **Din Archicad**. Se înlocuiesc la fiecare primire.

Înainte de primire, dialogul spune câte câmpuri ar completa Archicad și câte diferă. Dacă Archicad are un dialog deschis (de exemplu chiar Project Info), Archicad nu răspunde la nimic până nu e închis: Lapin spune că Archicad e ocupat și ce dialog e deschis; închide-l și încearcă din nou.

Lapin și Atrium Server potrivesc câmpurile din Archicad după același tabel, așa că o valoare ajunge în același câmp de ambele părți.

### Georeferențierea

Când proiectul nu e încă georeferențiat (**Gestionare → Amplasament**), o primire ia amplasamentul din Archicad (în Archicad: Options → Project Preferences → Location Settings):

- **Punctul topografic** (survey point) din Archicad, când e pus (coordonate de hartă sau un sistem de coordonate numit), leagă proiectul de hartă: estul, nordul și cota lui, sistemul de coordonate când Lapin îl cunoaște (Stereo 70, UTM, Lambert-93…; altul păstrează coordonatele fără sistem, iar raportul o spune) și unghiul axei X a proiectului față de hartă, ca unghi față de nordul adevărat. Un punct topografic rotit față de originea proiectului se ia cu rotația lui.
- Altfel, **latitudinea și longitudinea** din Archicad așază punctul de bază al proiectului.
- Valoarea **implicită, neatinsă**, din Archicad nu se ia niciodată: un proiect Archicad nou stă la Budapesta (longitudine 19,05477, latitudine 47,5597), cu punctul topografic în origine și fără sistem de coordonate, ceea ce nu spune nimic despre modelul tău.

Un proiect deja georeferențiat își păstrează georeferențierea. Dialogul spune înainte de primire ce ar face cu amplasamentul din Archicad; debifează **Georeferențiază proiectul după amplasamentul din Archicad** ca să lași amplasamentul proiectului neatins. **Origine: Punctul de teren din Archicad** mută modelul în punctul topografic doar când acesta nu e rotit; cu unul rotit, primește din originea proiectului (rotația o poartă atunci amplasamentul proiectului).

### Ce devine nativ

- **Pereți**: pereți drepți, simpli și compoziți; pereții **curbi** (pe arcul lor, axa Lapin fiind arcul concentric prin mijlocul miezului) și cei **înclinați** (aplecați cum e corpul lor), când nu au uși sau ferestre. Un perete pe care Archicad îl **taie sub acoperiș** își păstrează partea de sus cum o are corpul din Archicad: planurile lui de sus, înclinate de-a lungul lui (un fronton) sau de-a curmezișul (sub o streașină), fiecare strat al unui compozit sub planul lui, tăiate pe toată grosimea cum le taie Archicad; înălțimea rămâne a lui, iar planurile iau ce e deasupra lor. Pereții vin **îmbinați acolo unde se întâlnesc**, cum îi lasă Archicad: un perete lipit de fața altuia se îmbină cu el, fiecare strat terminându-se unde îmbinarea taie tot peretele (corpurile din Archicad se termină așa, drept, la fața celuilalt perete), iar pereții desenați cap la cap într-un colț se îmbină cum întoarce Archicad colțul (unul merge până în colț, celălalt se oprește la fața lui); un perete compozit desenat cap la cap, ale cărui straturi Archicad le întoarce fiecare în felul lui (cărămida până în colț, tencuiala înaintea lui), își păstrează capetele fiecărui strat cum le are corpul din Archicad, fără îmbinare. Un perete curb se compară cu corpul din Archicad ca două fațetări ale aceluiași arc: Archicad desenează arcul din fațete plane, Lapin din fațetele lui, mai fine, iar verificarea ține seama de cât se abat fațetele corpului din Archicad de la arc (un corp care nu urmează arcul nu primește nicio toleranță în plus). Un perete înclinat diferit pe cele două fețe (profilul Trapez din Archicad), unul poligonal sau unul cu profil complex rămâne referință. Un perete compozit devine un tip de perete cu straturile (skin-urile) lui. Tipul păstrează GUID-ul compozitului din Archicad: o primire ulterioară îl găsește după el, iar când compozitul s-a schimbat în Archicad (straturile, materialele lor, numele), tipul se actualizează pe loc, iar pereții lui se refac pe el și se măsoară din nou, în loc să se facă un al doilea tip. Un material de construcție (building material) redenumit în Archicad își redenumește la fel materialul din Lapin.
- **Planșee**: cu golurile lor; un planșeu compozit devine un tip de planșeu. Unde pereții stau într-un planșeu, prioritatea mai mare a materialului de construcție o taie pe cea mai mică, ca în Archicad: un planșeu al cărui strat de sus are prioritatea sub materialele pereților (o pardoseală sub cărămidă) e tăiat de pereții care stau în el.
- **Acoperișuri**: un acoperiș cu mai multe pante (multi-plane) pe un singur nivel devine un acoperiș Lapin: poligonul de pivotare e conturul acoperișului, fiecare latură cu panta și streașina ei (streașină sau fronton), streșinile tăiate vertical sau perpendicular pe pantă, cum sunt laturile din Archicad (Vertical sau Perpendicular), straturile compozitului ca straturi ale lui, fără șarpantă, jgheaburi sau parazăpezi (nimic din ce Archicad nu a desenat). Un acoperiș cu o singură pantă devine un acoperiș într-o apă când latura lui de jos merge de-a lungul liniei de pivotare. Un acoperiș pe mai multe niveluri, cu goluri sau laturi curbe, ori cu o latură tăiată în alt unghi rămâne referință.
- **Stâlpi și grinzi** cu secțiuni dreptunghiulare sau rotunde (o grindă trece prin stâlpi, cum o face Archicad). Unul cu profil sau din mai multe segmente e citit din corpul lui și e nativ când Lapin are secțiunea lui.
- **Uși și ferestre**: golurile lor devin native, în pereții gazdă, cu parapetul deasupra bazei peretelui cum îl măsoară Archicad, oricum ar fi legat parapetul sau buiandrugul (o fereastră într-un perete coborât sub nivelul lui stă unde o arată Archicad) și cât de adânc e golul din Archicad: o ușă pe pardoseala finită, într-un perete despărțitor care stă în planșeu, are golul până la baza peretelui, cum îl taie Archicad. Ușa sau fereastra în sine e citită din corpul ei: Lapin îi găsește tocul, cerceveaua sau canatul și sticla și face o ușă sau o fereastră din configuratorul lui, deschisă cum spun parametrii piesei de bibliotecă (batantă, oscilobatantă, fixă, basculantă…, cu mâna și mânerul ei; parametrii GDL din Archicad rămân în proprietățile ei), cu același toc (lățime, adâncime, cât e retras de la fața peretelui), cu cerceveaua unde o are Archicad (decalată față de mijlocul tocului și petrecută peste muchia lui, dacă așa e în Archicad), cu aceeași sticlă și fără mâner dacă în corp nu e. Devine nativă când fiecare dintre aceste piese stă la cel mult 1 mm de a din Archicad; profilele fine pot diferi, iar raportul primirii spune cu cât diferă volumul. Vin și căptușeala unei uși pe grosimea peretelui, pervazurile pe una sau ambele fețe și un panou de sticlă retras mai mult jos decât pe laturi, apoi glafurile unei ferestre, interior și exterior (cât de groase și cât de jos sunt în Archicad), pervazurile doar pe montanți și pe buiandrug unde Archicad nu are piesă sub fereastră, pragul unei uși cu canatul așezat pe el și panourile glisate sau rabatate lângă o fereastră pe fațadă (obloanele lui Lapin, din scânduri, cât de late și cât de înalte sunt în Archicad). Rozeta mânerului de pe fața cealaltă e feronerie, nu pervaz. Unde o piesă nu e una pe care Lapin o face, ușa sau fereastra rămâne referință în golul ei nativ, iar raportul numește piesa.
- **Obiecte** și **corpuri de iluminat** (mobilier, obiecte sanitare, echipamente, lămpi): fiecare devine o piesă de mobilier Lapin, făcută din corpul ei: un model de mobilier al proiectului (în lista modelelor tale), un tip de mobilier din el la mărimea lui și piesa pusă unde o are Archicad, rotită la fel, la înălțimea ei. Obiectele aceleiași piese de bibliotecă cu aceeași formă împart modelul și tipul. Se mută, se copiază și își schimbă tipul ca orice piesă de mobilier, iar exportul IFC le scrie cu clasa IFC din Archicad (IfcFurnishingElement sau ce clasă îi dă Archicad; o lampă IfcLightFixture). Un produs fără mobilier le păstrează ca referințe.
- **Morph-uri** (închise): fiecare devine un solid Studio al tău: o cutie simplă, verticală, ca o cutie Studio (lățimea, lungimea, înălțimea și rotația ei, editabile ca la orice cutie), o extrudare (un L, o ramă cu gol, o bară înclinată, o prismă culcată sau una cu laturile teșite la fel) ca extrudare Studio, cu conturul și golurile desenate pe un plan orizontal doar al lor, numit „Sketches – <nivel>” (la Planuri de referință), când e verticală, altfel pe un plan perpendicular pe ea numit „Sketch – <nume>” (le editezi acolo, ca și adâncimea și teșirea, ca la orice extrudare), o formă rotită în jurul unei axe, verticale sau înclinate, o tură întreagă sau o parte din ea (o vază, un con, o bancă curbă), ca revoluție Studio de acel unghi, cu profilul și axa desenate pe un plan prin axă numit „Sketch – <nume>” (Lapin o rotește neted, așa că una cu puține fațete, al cărei volum diferă cu mai mult de 0,5 %, rămâne referință), orice altă formă ca un solid din corpul ei, pe care apoi îl editezi cu pașii, booleenele și împingerea/tragerea din Studio. Păstrează materialul de construcție și clasa IFC din Archicad și devine nativ când stă la cel mult 1 mm de corpul din Archicad. E nevoie de modulul Studio.
- **Pereți cortină** (drepți și verticali): peretele cortină Lapin cu rețeaua din Archicad (liniile pe care stau montanții), câte o secțiune pentru profilele de margine, montanți și traverse (cât de late și adânci sunt în Archicad și cât de departe stau de panouri) și panourile cu grosimea lor și cât intră în profile. Devine nativ când panourile și profilele stau la cel mult 1 mm de cele din Archicad; felul în care se îmbină profilele la o încrucișare e al fiecărui program.
- **Scări** (drepte, o rampă, pe o placă de beton): scara de beton Lapin cu contratreptele, treapta, lățimea, înălțimea și placa din Archicad, placată ca în Archicad: plăcile treptelor cu nasul lor, placajele contratreptelor, paturile dintre ele și beton și o treaptă la nivelul de sus. Devine nativă când placa, treptele și contratreptele stau fiecare la cel mult 1 mm de cele din Archicad și sunt tot atâtea.
- **Zonele** devin camere.
- **Balustrade** (drepte, un segment, pe pardoseală): balustrada Lapin făcută din piesele din Archicad: mâna curentă de sus, mâna curentă de lângă ea (pe console) și bara de jos, cu dimensiunile și înălțimile lor, prelungite dincolo de capete ca în Archicad, stâlpii și baluștrii la fel de groși și la aceleași distanțe. Devine nativă când fiecare fel de piesă stă la cel mult 1 mm de cel din Archicad și stâlpii și baluștrii sunt tot atâția; consolele sunt ale Lapin.
- Restul vine ca referințe, cu suprafețele Archicad ca materiale.

Acolo unde ordinea de tăiere din Lapin ia dintr-un element mai mult decât ia Archicad (un acoperiș cu prioritate peste pereți ia straturile pe care Archicad le duce în el), elementul e măsurat față de corpul din Archicad tăiat la fel, așa că modelul numără o singură dată ce au cele două în comun, la cel cu prioritate mai mare.

Un perete, o placă, un stâlp, o grindă sau un acoperiș care rămâne referință **taie elementele native peste care se suprapune, cum stă corpul lui din Archicad**. Archicad rezolvă singur întâlnirile elementelor, strat cu strat, după prioritățile materialelor de construcție, așa că corpurile lui nu se suprapun niciodată: o fundație care ia termoizolația unui perete până la ea sau o placă ce ia capul zidăriei îi fac același lucru peretelui nativ din Lapin, chiar dacă fundația sau placa sunt încă ale lui Archicad. Elementele care pot tăia pereți (acoperișuri, plăci, grinzi, stâlpi) se măsoară întâi, ca un perete să fie măsurat cum stă între ele; un element măsurat înainte ca ceva îmbinat cu el sau suprapus peste el să redevină referință se măsoară din nou, așa că ce raportul spune nativ e nativ în modelul primit. Obiectele, scările, ușile și ferestrele nu taie nimic. Între elementele native, Lapin taie **pe straturi** cu **prioritățile materialelor de construcție din Archicad** (o primire le copiază în **Gestionare → Setările proiectului… → Ordinea de tăiere** și bifează **Taie pe straturi**): betonul unei plăci ia talpa unui perete, iar peretele ia din placă șapa și finisajul, fiecare strat cum îl taie Archicad. Un perete care în Archicad trece printr-o îmbinare (prin celălalt perete sau până în colțul lui) trece și în Lapin, capetele lui fiind citite din corp la orice înălțime, iar celelalte elemente iau din el ce ia Archicad; când un perete cu care era îmbinat rămâne al lui Archicad, capătul lui revine unde se termină propriul corp.

Elementele păstrează **id-urile IFC proprii ale Archicad** drept GlobalId, deci sunt aceleași id-uri ca în exportul IFC al Archicad. O nouă primire lasă cum era ce nu s-a schimbat, actualizează pe loc ce s-a schimbat (își păstrează GlobalId-ul și e măsurat din nou) și șterge ce a dispărut din Archicad. Fiecare element își păstrează guid-ul, layer-ul și ID-ul din Archicad în setul de proprietăți **Archicad**, proprietățile proprii din Archicad în seturi numite ca grupurile lor, seturile de proprietăți IFC pe care Archicad i le atribuie sub numele lor IFC, și clasificarea.

### Desenul 2D

Cu **Desenează 2D-ul din Archicad pe planul fiecărui nivel** bifat, elementele 2D din Archicad devin desen Lapin pe planul nivelului lor, editabil ca orice desenat în Lapin:

| Archicad | Lapin |
|---|---|
| Linie, polilinie, arc, cerc, elipsă | linie, polilinie (segmentele curbe ca arce), arc, cerc, elipsă |
| Hașură (fill) | o hașură cu modelul cel mai apropiat din proiect după numele hașurii (cărămidă, beton, izolație, pământ…; una plină, plină; altfel linii la 45°), cu conturul ei când Archicad îl desenează |
| Text | un text, cu înălțimea pe hârtie și alinierea păstrate |
| Etichetă cu text | textul și linia ei de indicație |
| Cotă liniară | o cotă prin punctele ei |

Fiecare își păstrează **culoarea și grosimea peniței** și **tipul de linie** (cel mai apropiat dintre ale Lapin: continuă, întreruptă, punctată, linie-punct). **Layer-ele** din Archicad devin straturi de desen cu aceleași nume, iar fiecare element își păstrează layer-ul din Archicad în proprietăți. Curbele spline (Tapir le dă punctele, nu curba pe care Archicad o trage prin ele), etichetele cu simbol și cotele radiale, unghiulare și de nivel rămân pe dinafară și sunt numărate în raport. Ia ultima versiune din Archicad actualizează și 2D-ul pe loc, după guid-ul din Archicad, și șterge ce a fost șters.

### Cum se desenează secțiunile

O primire aduce cu ea și felul în care Archicad desenează pereții și plăcile tăiate, din **setul de penițe activ pentru vederile modelului** din Archicad:

| Archicad | Lapin |
|---|---|
| Hașura de secțiune a unui material de construcție | hașura de secțiune a materialului lui (**Gestionare → Materiale → Grafică 2D**, *Secțiune*): modelul din proiect cel mai apropiat de numele hașurii, ca la hașurile 2D de mai sus (un model al proiectului cu chiar numele hașurii are întâietate; o hașură plină, plină; una goală, fără hașură); un nume care nu numește niciun model lasă hașura pe care o dă numele materialului |
| Penița ei de prim-plan | culoarea și grosimea hașurii |
| Penița ei de fundal | culoarea de umplere de sub hașură |
| Orientarea hașurii | de unde pornește hașura: originea proiectului → vederea, originea elementului → elementul, potrivire pe strat → stratul |
| Liniile de contur exterior și interior ale unui compozit | liniile de secțiune ale primului și ultimului strat din tipul de perete sau de placă (culoarea peniței, grosimea, tipul de linie) |
| Liniile de separare ale unui compozit | liniile de separare ale straturilor (fiecare strat ia cea mai groasă dintre separările de o parte și de alta a lui: în Lapin liniile sunt pe strat, nu pe fiecare graniță) |
| Penița liniilor de capăt ale unui strat din mijloc | linia de secțiune a acelui strat |

**Setările tale au întâietate.** Un material sau un tip de perete pe care l-ai restilizat în Lapin își păstrează grafica la o primire ulterioară și la Ia ultima versiune; unul pe care nu l-ai atins urmează Archicad când i se schimbă acolo hașura sau penițele (Ia ultima versiune îl restilizează chiar dacă niciun element nu s-a schimbat). Un material pe care proiectul îl stilizase deja înainte de prima primire își păstrează stilul. **Resetează** un material (Gestionare → Materiale) și următoarea primire îl stilizează din nou după Archicad.

Nu vin, pentru că Tapir nu le dă: setul de penițe al unei anumite vederi (setul propriu al unei vederi din harta vederilor: se folosește setul modelului), modelul de linii propriu al unei hașuri (Lapin desenează modelul cel mai apropiat după nume; fă un model al proiectului cu numele hașurii ca să se potrivească exact), tipurile liniilor de capăt ale straturilor, hașurile de acoperire și setările liniilor netăiate.

## Ia ultima versiune din Archicad

După o primire, Lapin păstrează cu proiectul un semn al stării din Archicad (în istoricul lui, niciodată în model sau într-un commit). **Fișier → Colaborare → Ia ultima versiune din Archicad** întreabă Archicad ce s-a schimbat de la acel semn și citește doar elementele create sau modificate între timp (cu ușile și ferestrele unui perete și cu peretele unei uși sau ferestre), șterge pe cele șterse în Archicad și le actualizează pe celelalte pe loc, cu GlobalId-urile păstrate, măsurate de aceeași poartă de fidelitate ca la primire. E un singur pas de anulare. Elementele care nu s-au schimbat nu sunt atinse. Mutarea unui perete în Archicad schimbă de obicei și pereții îmbinați cu el și ferestrele din el; Lapin le citește din nou și le lasă cum sunt când nimic din ele nu s-a schimbat.

Ia ultima versiune citește tot modelul și compară fiecare element atunci când nu poate întreba ce s-a schimbat: Archicad a fost repornit sau proiectul închis și redeschis (Archicad își uită atunci semnele), modelul a fost primit înainte de această versiune sau proiectul s-a schimbat aici între timp (o anulare a unei primiri sau a unei actualizări). Dacă proiectul deschis în Archicad nu e cel primit (niciunul dintre elementele lui nu este), refuză și spune de ce: deschide acel proiect în Archicad sau primește-l pe acesta ca o copie.

Cât timp proiectul e legat de un model Archicad și fereastra se vede, bara de stare întreabă Archicad la fiecare 10 secunde dacă modelul s-a schimbat, fără să citească vreun element, și arată **Modelul Archicad s-a schimbat (N)** când s-a schimbat (N elemente create, modificate sau șterse). Un clic pe el rulează Ia ultima versiune din Archicad. Nu apare nimic cât timp Archicad e închis sau ocupat cu un dialog, nici cât rulează o primire sau o actualizare.

## Trimitere în Atrium

**Archicad: Trimite în Atrium…** cere ca proiectul să fie conectat la un server și să fii autentificat pe el (**Fișier → Colaborare…**). Alegi Archicad-ul și:

- **traducătorul IFC**, unul dintre cei din Archicad (cel făcut pentru previzualizări e oferit primul);
- **titlul** modelului (implicit numele proiectului din Archicad);
- **folderul** de pe server, implicit cel al modelelor de referință;
- **disciplina**, dacă vrei una;
- **numele fișierului**.

Lapin pune Archicad să salveze IFC-ul cu traducătorul ales, pune fișierul în depozitul proiectului de pe server, face acolo documentul lui de referință (un model, primit) și actualizează registrul documentelor de referință ale proiectului. Cu **Propune și datele proiectului** (bifat implicit), Project Info din Archicad merge apoi pe server ca **propunere** pentru datele proiectului: un proprietar o aplică, în parte sau toată, în **Publicare → Datele proiectului** ([Serverul CDE](cde-server.md#datele-proiectului)); până atunci nimic nu se schimbă pe server. Când Archicad nu spune nimic ce serverul nu are deja, nu se propune nimic. Dialogul spune fiecare pas și, la sfârșit, unde se află modelul. Un Archicad care nu poate salva (o copie demo sau educațională poate refuza; demo-ul Archicad 29 a salvat IFC când a fost încercat) dă mesajul lui, iar dialogul oferă celălalt drum: primești modelul, apoi **Fișier → Colaborare → Salvează pe server**.

## Obiecte de bibliotecă

**Fișier → Importă → Obiect de bibliotecă Archicad…** citește unul sau mai multe obiecte de bibliotecă Archicad (`.gsm`, cum le salvează Archicad sau le publică un producător) fără Archicad și arată ce ar deveni fiecare în Lapin:

- o **ușă** sau o **fereastră** devine un tip de ușă sau fereastră al configuratorului Lapin: lățimea (A) și înălțimea (B), lățimea și adâncimea tocului, ale cercevelei, grosimea foii și geamul, citite din parametrii obiectului prin harta de nume (mai jos); se deschide cum spune tipul de deschidere al obiectului (Side Hung, Top Hung, Tilt-Turn… ale Graphisoft și latura deschiderii), fără mâner când obiectul nu are;
- un **stâlp** sau o **grindă** devine un tip de stâlp sau grindă: cu profilul de catalog pe care îl numește obiectul (IPE 300, HEA 200…), altfel cu dimensiunile lui (un stâlp A × B, o grindă B × ZZYZX). Un profil pe care catalogul Lapin nu îl are e sărit și spus;
- un **obiect** (mobilier, echipament), un macro, o etichetă sau un marcaj e listat cu motivul pentru care nu e făcut: corpul unui obiect e desenat de scriptul lui 3D GDL, pe care Lapin nu îl rulează. Elementele lui vin cu corpurile Archicad când primești modelul din Archicad, sau prin IFC.

![Dialogul Obiecte de bibliotecă Archicad: o fereastră, o ușă, un stâlp și o grindă care devin tipuri Lapin, un scaun listat cu motivul, și formulele ferestrei în limbajul Lapin](shots/archicad-library-parts.webp)

Un clic pe un obiect îi arată formulele: parametrii pe care îi calculează scriptul master și cel de parametri (`PARAMETERS clearWidth = A - 2 * gs_frame_width`), fiecare în limbajul de formule Lapin când poate fi spus sigur (aritmetică, comparații, `AND`, `OR`, `NOT`, `IF … THEN … ELSE … ENDIF`, `SIN`, `COS`, `SQRT`, `MIN`, `MAX`, `INT`, `ROUND_INT`…), altfel textul GDL cu motivul (citește o variabilă globală Archicad ca `WALL_THICKNESS`, întreabă Archicad cu `REQUEST`, rulează într-o buclă sau un subprogram, ori setează parametrul doar sub o condiție). **Adaugă obiecte de bibliotecă…** adaugă altele; **Încarcă în tipurile proiectului** face toate tipurile pe care le poate face Lapin, într-un singur pas de anulare. Fiecare tip are parametrii vizibili ai obiectului (cu numele din GDL; un text cu listă de valori devine o alegere) cu formulele lor, așa că schimbarea lățimii tocului unui tip de fereastră făcut dintr-un obiect îi mută lumina cum ar face Archicad. Parametrii ascunși, numerele de atribute Archicad (suprafețe, peniţe, hașuri, tipuri de linie) și tablourile rămân pe dinafară, numărate în dialog.

**Harta de nume.** Un obiect de bibliotecă e al producătorului său: adâncimea tocului la Graphisoft e `gs_frame_thk`, la alt producător poate fi `FrameDepth`. Lapin citește obiectele printr-o hartă de nume, un fișier JSON cu numele pe care le poate avea fiecare câmp, cu biblioteca standard Graphisoft inclusă. **Hartă de nume…** alege o hartă a ta, citită înaintea celei din Lapin:

```json
{ "format": "lapin-archicad-name-map", "version": 1,
  "joinery": { "frameDepth": ["FrameDepth"], "frameWidth": ["FrameWidth"] },
  "windowOperations": [{ "parameter": "OpenType", "equals": "Kipp", "operation": "bottom-hung" }] }
```

Câmpurile ei: `joinery` (width, height, frameWidth, frameDepth, sashWidth, sashDepth, leafThickness, glassThickness, windowOperation, doorOperation, hand, windowHandle, doorHandle), `column` (width, depth, height, profile, diameter), `beam` (length, width, depth, profile), și reguli pentru deschidere (`windowOperations`, `doorOperations`: un parametru, `equals` sau `contains`, și operația configuratorului, ca `side-left`, `tilt-turn-right`, `top-hung`, `swing-left`). Primirea din Archicad îi cere lui Tapir aceleași nume.

## Limite

- Morph-urile deschise (suprafețe) și shell-urile rămân referințe, la fel balustradele cu mai multe segmente, curbe, înclinate sau care urcă pe o scară, la fel scările cu mai multe rampe, podeste, trepte balansate, curbe sau vange, la fel pereții cortină curbi, poligonali sau înclinați, la fel ușile și ferestrele însele ale căror piese configuratorul Lapin nu le face unde le are Archicad (golurile lor sunt native). Vezi [Ce devine nativ](#ce-devine-nativ).
- Pereții curbi și înclinați cu uși sau ferestre, pereții înclinați diferit pe cele două fețe (Trapez), cei poligonali și cei cu profil complex, precum și acoperișurile pe mai multe niveluri, cu goluri sau laturi curbe rămân referințe.
- Din 2D, curbele spline, etichetele cu simbol și cotele radiale, unghiulare și de nivel sunt lăsate deoparte (numărate în raport); marcajele și desenele nu se primesc.
- Modulele legate prin hotlink sunt aplatizate: elementele lor vin ca ale proiectului.
- Primirea, Ia ultima versiune și Trimiterea în Atrium cer Archicad deschis, pe același calculator, cu Tapir instalat; obiectele de bibliotecă nu.
- Obiecte de bibliotecă: obiectele sunt listate, nu făcute (Lapin nu rulează scripturile GDL); profilele absente din catalogul Lapin sunt sărite; valorile implicite ale dicționarelor nu se citesc; obiectele păstrate într-o arhivă `.pla` sau într-un container `.lcf` nu se citesc (salvează-le întâi ca `.gsm`).
- Există doar în aplicația desktop.
