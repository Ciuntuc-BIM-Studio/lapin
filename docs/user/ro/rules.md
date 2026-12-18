---
title: Reguli
order: 53
summary: Limitele și alegerile de la care pornesc uneltele lui Lapin, păstrate ca date pe care le poți citi și schimba — limitele scărilor, oțelurile, diametrele și cârligele armăturii, pantele minime ale acoperișurilor, clasele șuruburilor; verificate față de proiect, niciodată impuse.
---

Uneltele lui Lapin lucrează cu numere: cât poate fi cel mult o contratreaptă, din ce oțeluri se poate face o bară, care e panta minimă a unei învelitori. **Gestionare → Setările proiectului… → Reguli…** arată aceste numere ca tabele, ca să le vezi, să le schimbi după norma țării tale sau obiceiul biroului și să le ții odată cu proiectul.

![Gestionare → Setările proiectului… → Reguli](shots/rules-dialog.webp)

> Orice valoare din Reguli este **orientativă**. Cele pe care le livrează Lapin sunt scrise de Lapin, nu luate dintr-un indicator de norme; cele pe care le pui tu sunt ale tale. Verifică-le față de norma în vigoare înainte să te bazezi pe ele.

## Nimic nu e refuzat

O regulă e o propunere. Unealta Scară țintește contratreapta pe care o spun regulile, o bară nouă ia oțelul din listă, un acoperiș sub panta minimă a învelitorii lui e semnalat. Poți desena oricând ce vrei: uneltele propun și avertizează, nu refuză.

## Pachetele

Un **pachet** e un set de reguli, cu un nume: toate, sau doar unele (ce lasă deoparte vine din pachetele de sub el, apoi de la Lapin).

- **Romania (indicative)** e pachetul lui Lapin, marcat *Lapin, orientativ*. Ține valorile pe care uneltele le-au folosit mereu (STAS 2965 și NP 063 la scări, SR EN 1992-1-1 la bare). E doar de citit: **Duplică** face în proiect o copie de schimbat.
- **Acest proiect** listează pachetele făcute de tine. Ele călătoresc în fișierul proiectului.

Alege un pachet din lista din stânga ca să-l vezi. **Folosește în acest proiect** îl face pachetul pe care îl citesc uneltele (*În uz* îl marchează). **Duplică** copiază pachetul arătat, **Șterge** scoate unul de-al tău (proiectul revine la cel al lui Lapin dacă era în uz), iar **Nume** și **Descriere** ale pachetelor tale se pot edita, împreună cu ce spune pachetul despre el: **Țară**, **Ediția normelor** din care au fost citite valorile (regulile se schimbă: un pachet o numește pe cea pe care o urmează), **Limba** (un cod de două litere, ca sv) și **Surse, câte una pe rând**. Ele călătoresc cu pachetul în fișierul lui.

**Exportă…** scrie pachetul ca fișier `.lapinrules`, iar **Importă…** citește un fișier înapoi ca pachet al proiectului: așa trec între proiecte regulile unei firme sau ale unui coleg.

## Mai multe pachete deodată

Un proiect poate citi mai multe pachete puse unul peste altul: pachetul unei țări jos, al unui birou peste el, iar valorile lui Lapin sub toate. Fiecare valoare vine din pachetul cel mai de sus care o are, apoi din cele de sub el, apoi de la Lapin. Așa că un pachet nu trebuie să țină tot: un pachet de birou care schimbă doar contratreapta scărilor rezidențiale lasă toate celelalte valori pe seama pachetelor de dedesubt.

**Pachetele pe care le citește proiectul** arată stiva, cel de sus primul. **Pune deasupra** așază pachetul arătat peste cele pe care le citește proiectul; săgețile mută un pachet în sus sau în jos, iar × îl scoate din stivă (pachetul rămâne în proiect). **Folosește în acest proiect** face din pachetul arătat singurul pe care îl citește proiectul. Fiecare schimbare e un pas de anulare.

**De unde vine fiecare valoare** arată, pentru tabul deschis, fiecare valoare așa cum o citește proiectul și pachetul din care vine (*Valorile lui Lapin* pentru una pe care n-o dă niciun pachet). Un pachet de-al tău care ține un tab poate renunța la el cu **Lasă pe seama pachetelor de dedesubt**: valorile lui vin atunci din pachetele de sub el.

![Două pachete suprapuse și de unde vine fiecare valoare](shots/rules-stack.webp)

## Ce ține un pachet

Câte un tab pentru fiecare parte a pachetului pe care o citesc modulele proiectului:

- **Scări.** O coloană pentru fiecare **Set de scări** (residential, public, entrance și ramp, plus seturile adăugate de tine la **Numele setului nou**): contratreapta, treapta și pasul (2 contratrepte + o treaptă), fiecare cu valoarea minimă, țintă și maximă, lățimea minimă, înălțimea liberă, numărul minim și maxim de contratrepte într-o rampă și panta maximă. O valoare minimă peste cea maximă e refuzată, cu explicație. Un tip de scară își ia setul în tabul **Reguli** (vezi [Scări și rampe](stairs.md)).
- **Armare.** **Oțeluri oferite** și **Oțelul unei bare noi**; pentru fiecare oțel **Simbol**, **fyk** și **Ductilitate** proprii (un oțel cu simbol își scrie barele cu el, așa că `4-RB9` și `4-DB16` stau în același proiect, restul etichetei cum spune notația; fyk-ul lui e cel pe care îl iau verificările de beton când Valorile de calcul spun *fyk din oțelul barelor*; gol: simbolul notației, fyk-ul lui Lapin pentru oțelurile lui), **Diametre oferite**, **Dorn** (diametrul de îndoire, un factor de Ø după diametrul barei) și **Ciocuri** (coada dreaptă, un factor de Ø după unghiul cârligului), plus **Coada minimă a cârligului**. Listele de oțel și de diametru ale uneltelor de bare și ale Proprietăților sunt acestea; o bară nouă ia de aici oțelul, cozile cârligelor și, când dornul diferă de al lui Lapin, raza de îndoire (vezi [Armare simplă](rebar.md)).

![Simbolul, fyk și ductilitatea fiecărui oțel](shots/rules-steels.webp)

- **Acoperișuri.** **Panta minimă** a fiecărei **Învelitori**: un acoperiș sub ea e semnalat, fiindcă s-ar putea să nu scurgă apa.
- **Încărcări.** **Seturile de coeficienți** pe care le citesc combinațiile de încărcări (vezi [Încărcări](loads.md)): `en` (EN 1990 Anexa A1, valori recomandate) și `cr0` (CR 0-2012) ale lui Lapin, plus seturile adăugate de tine la **Numele setului nou** (fiecare pornit din cel arătat). Pentru setul ales: **Etichetă**, γG,sup, γG,inf, γQ, ξ și **Expresia** (6.10 sau 6.10a și 6.10b) cu care pornește un proiect; **γd pe clase de siguranță**, pentru regulile care pun clasa de siguranță pe partea încărcărilor (γd înmulțește acțiunile nefavorabile ale combinațiilor ultime; fără clasă, γd 1); **ψ al zăpezii după s0,k al amplasamentului**, pentru regulile care dau ψ al zăpezii după încărcarea din zăpadă (fără zone: ψ din tabel; cu zone, s0,k al amplasamentului ia ultima zonă pe care o atinge); **ψ pe categorii**; și **Încărcări utile, qk** ale fiecărei categorii de folosință. Un proiect își alege setul și clasa de siguranță în Încărcări → Combinații. Cele două seturi ale lui Lapin țin exact valorile folosite mereu de combinații, așa că un proiect dă aceleași combinații cu pachetul lui Lapin ca și cu o copie a lui.

  Acolo unde regulile tale scriu combinațiile ca listă, nu ca expresia din EN 1990 (un coeficient pe fiecare grupă de acțiuni, ca 1,5 (DL + LL) și 1,2 (DL + LL + WL)), scrie-le la **Combinații enumerate**, câte una pe rând: `nume | G=1.5 Q=1.5`, sau `nume | sls-characteristic | G=1 Q=1` pentru una de exploatare. G sunt acțiunile permanente, Q cele utile, S zăpada, W vântul; o grupă pe care un rând nu o numește nu participă. Un set cu listă își face combinațiile ultime din listă (câte una pentru fiecare direcție a vântului sau dispunere a zăpezii), nu din expresie și γ; fără rânduri de exploatare, acelea se fac în continuare din ψ. Combinațiile seismice rămân ale proiectului.

![Combinații enumerate într-un set](shots/rules-combinations.webp)

![Fila Încărcări a unui pachet](shots/rules-loads.webp)

- **Climă.** O listă de regiuni, pentru Suedia comuna (kommun), pentru altă țară județul sau localitatea: **Regiunile sunt** le dă numele (Kommun, County), iar fiecare rând dă pentru o regiune **sk** (încărcarea caracteristică din zăpadă pe sol, kN/m²) și **vb,0** (viteza de bază a vântului, m/s; alături se arată qb = ½ · 1.25 kg/m³ · vb,0²) sau, acolo unde regulile tale dau presiunea, **qb** (kN/m²). Adaugi o regiune la **Numele noii regiuni** sau cu **Lipește o listă…** din rânduri copiate dintr-un tabel (nume, sk, vb,0, coloanele separate prin tab-uri sau punct și virgulă; un rând de antet e lăsat deoparte, o regiune deja în listă preia valorile lipite). Un proiect își alege regiunea în Încărcări → Zăpadă și vânt (vezi [Încărcări](loads.md)). Pachetul lui Lapin nu are regiuni.

![Fila Climă a unui pachet](shots/rules-climate.webp)

- **Accesibilitate.** Lățimea liberă minimă a unei uși (în interiorul tocului, cum o scriu etichetele ei cu `{clearWidth}`), lățimea minimă a unui coridor (o încăpere cu funcțiunile date la **Coridoarele sunt încăperile cu funcțiunile**, implicit Circulation, în locul cel mai îngust, până la finisaje), **Cerc de girație, diametru** pe care trebuie să-l cuprindă o încăpere cu funcțiunile numite (implicit camere de zi, dormitoare, bucătării, băi, WC-uri și coridoare) și dacă **Rampele** se verifică după setul ramp din fila Scări (panta lui maximă și lățimea minimă, ca limita să fie scrisă o singură dată). O valoare goală nu se verifică: pachetul lui Lapin nu verifică nimic din acestea, așa că verificarea unui proiect rămâne cum era până când valorile unui pachet spun altfel.

![Fila Accesibilitate a unui pachet](shots/rules-accessibility.webp)

- **Căi de evacuare.** Ce spune normativul tău de incendiu despre ieșiri și lățimi (etapa 1 a căilor de evacuare: capacități, fără trasee încă). **Ocupanți după funcțiunea încăperii**: aria care revine unei persoane (m² de persoană) sau un număr fix, după funcțiunile încăperilor; adaugă o funcțiune sau **Lipește o listă…** (funcțiune, m² de persoană, sau persoane în a treia coloană). **Lățimi**: lățimea liberă de care au nevoie ocupanții, pe persoană și în trepte (o lățime minimă până la un număr de persoane, apoi o lățime adăugată pentru fiecare grup de persoane început; se ia cea mai mare dintre cele două), lățimea liberă minimă a unei uși de evacuare, lățimea minimă a unei scări protejate, numărul de persoane de la care ușile unei încăperi se dimensionează împreună și înălțimea liberă minimă a ușilor unei încăperi mari. **Ieșirile unui nivel**: cea mai lată considerată blocată când nivelul are două sau mai multe (implicit, prudent, cât timp traseele nu sunt trasate) sau toate numărate. **Distanțe** (măsurate de la etapa 3): de-a lungul liniei de mers, la o distanță de pereți, sau în linie dreaptă × un factor. **Clasele clădirii și limitele lor de parcurs**: clasele de incendiu și categoriile de căi pe care le deosebește normativul și, pentru fiecare clasă (și categorie), cel mai lung parcurs cu o singură ieșire, cu mai multe și cea mai lungă fundătură. Pachetul lui Lapin nu are nimic din acestea, deci nu se verifică nimic până nu o cere pachetul tău. Un exemplu de pachet maghiar (OTSZ, orientativ, din valorile unui utilizator: tabelul lățimilor, ușa de 900 mm, ușile de 1,95 m ale încăperilor de peste 50 de persoane, clasele A–E) este în `docs/examples/escape-routes/` din depozitul Lapin: importă-l și completează factorii de ocupare și limitele de parcurs din textul în vigoare.

- **Notație.** Textele pe care le scriu planșele și extrasele, pentru o țară sau un birou: simbolul barei și felul în care o etichetă scrie numărul (`4-DB16`), pasul (`@ 150 c/c`), antetele unui extras, semnul unei cote. Textele pachetului stau sub cele ale proiectului (blocul **Notație** din Setări armare și din Niveluri: o presetare sau un text ales acolo trece peste cel al pachetului; un text dat de pachet e marcat acolo *Din reguli*). Fiecare notație (Armare, Niveluri…) arată **Presetarea** pachetului și un câmp pentru fiecare text, cu tokenurile pe care le citește: scrii acolo textul pachetului sau îl lași gol pentru cel al presetării ori al lui Lapin; **Golește această notație** scoate presetarea și textele pachetului. Un text care numește un token pe care notația lui nu îl citește e marcat cu un `{token} ?` roșu, iar verificarea regulilor îl semnalează. **Preia notația proiectului** copiază în pachet ce ține notația proiectului, așa că poți și să stabilești notația o dată, acolo unde o vezi desenată, apoi să o păstrezi în pachet. O formulă merge în textul unui pachet ca în cel al proiectului: `{= if(steel == 'SR24', 'RB', 'DB')}{d}` scrie RB înaintea diametrului unei bare netede și DB înaintea celorlalte. Pachetul lui Lapin nu are niciuna.

![Tabul Notație al unui pachet](shots/rules-notation.webp)

- **Șuruburi.** Clasele de șuruburi pe care le poate primi o îmbinare metalică (4.6, 5.6, 8.8 și 10.9 ale lui Lapin; ale tale, ca A325 sau A490, adăugate pachetului). Tabul listează clasele ca o coloană de nume: schimbi un nume direct în câmp, **Scoate această clasă din listă** cu ×-ul (o clasă rămâne mereu), sau scrii o **Clasă nouă** și apeși Enter ori **Adaugă clasa**. Lista de clase a unei îmbinări metalice, în proprietățile ei și în îmbinările halei, este aceasta (o clasă pe care o îmbinare o are deja rămâne oferită pentru ea). Pachetul lui Lapin e doar pentru citire: Duplică-l ca să schimbi clasele.

## Verifică proiectul

**Verifică proiectul** listează ce are proiectul diferit de regulile în uz, pe module: un tip de scară a cărui contratreaptă nu e a pachetului, o bară de un oțel pe care pachetul nu-l oferă, un acoperiș sub panta minimă, o îmbinare metalică cu o clasă de șuruburi pe care pachetul n-o are și, când Accesibilitatea pachetului o cere, o ușă mai îngustă decât lățimea liberă minimă, o rampă mai abruptă (sau mai îngustă) decât setul ramp, un coridor mai îngust decât lățimea minimă, o încăpere care nu cuprinde cercul de girație și, când Căile de evacuare ale pachetului o cer, un nivel ale cărui ieșiri sunt prea înguste pentru ocupanții lui (sau care nu are niciuna), o ușă de evacuare mai îngustă decât lățimea ei minimă, ușile unei încăperi mari prea înguste împreună sau prea joase, o scară protejată prea îngustă, o clasă de incendiu a proiectului pe care pachetul nu o listează și, pentru fiecare nivel verificat, o notă că accesul la ieșiri și independența lor nu sunt verificate încă. Dă clic pe un rând ca să selectezi elementul despre care vorbește. Verificarea nu schimbă nimic.

## Capacități de evacuare

**Arhitectură → Încăpere → Capacități de evacuare…** arată etapa 1 a căilor de evacuare pentru tot proiectul, calculată din regulile în uz de fiecare dată când se deschide (nimic nu se salvează):

- **Clădirea**: **Clasa de incendiu**, **Categoria căii** și **Sprinklerele** proiectului, după care se citesc limitele de parcurs din reguli; limitele pentru clasa aleasă sunt afișate (se verifică după ce traseele sunt trasate). O clasă pe care pachetul nu o listează e păstrată, iar Verifică proiectul o semnalează.
- **Niveluri**: ocupanții fiecărui nivel (încăperile cu o funcțiune netrecută în reguli apar ca `+n ?`), ieșirile lui cu lățimile libere, lățimea de care au nevoie ocupanții, cât dau ieșirile (fără cea mai lată, când e considerată blocată) și dacă e suficient.
- **Extras al capacităților de evacuare** și **Extras al ocupanților** fac cele două tabele ca extrase (în browserul proiectului, la Extrase), pentru planșe și exporturi.

Datele vin din proprietățile elementelor, în secțiunea lor **Evacuare**, fiecare schimbare un pas de anulare: o ușă e **Ieșire de nivel**, **Ieșire finală**, **Nu e ușă de evacuare** (a unui lift, a unui dulap: lăsată deoparte la verificări) sau o ușă obișnuită pe traseu, cu golul ei liber afișat; o încăpere își arată ocupanții și de unde vin, primește un număr propriu (**Persoane, introduse**) și poate fi **Zonă sigură** (un hol protejat, exteriorul: nu numără pe nimeni); o scară poate fi **Scară protejată**. În IFC, o ușă de ieșire scrie `Pset_DoorCommon.FireExit`, o scară protejată `Pset_StairCommon.FireExit`, o încăpere `Pset_SpaceOccupancyRequirements.OccupancyNumber`, iar setul lui Lapin `Lapin_Egress` felul ieșirii și zona sigură.

Dacă fiecare încăpere ajunge la o ieșire, distanțele de parcurs și fundăturile vin cu etapele următoare (docs/plan-escape-routes.md); până atunci verificarea spune că accesul la ieșiri și independența lor nu sunt verificate.

## Aplică la tipurile de scări

Un tip de scară își păstrează regulile cu care a fost făcut, așa că o schimbare a pachetului nu mută o scară deja desenată. **Aplică la tipurile de scări** copiază regulile în uz în fiecare tip de scară, fiecare păstrându-și setul, într-un singur pas de anulare. Lapin spune câte tipuri s-au schimbat sau că fiecare urmează deja regulile.

![Verifică proiectul](shots/rules-check.webp)

## Un pachet pentru țara ta

Lapin livrează un singur pachet, al României, iar valorile lui sunt orientative. Ca să lucrezi după regulile altei țări, fă-ți un pachet cu ele. Regulile unei țări pot veni ca un singur pachet sau ca părți mici (încărcări, scări, armare, notație…), fiecare cu doar filele ei, ca un utilizator să pună una peste alta părțile de care are nevoie:

1. **Duplică** *Romania (indicative)* și numește copia după țară, parte și ediție, de pildă *India, loads (IS 875-2)*. Completează **Țară**, **Ediția normelor**, **Limba** și **Surse, câte una pe rând** (reglementarea, anul ei, o adresă).
2. Schimbă filele după regulile tale: seturile de scări, rampe și intrări, oțelurile, diametrele și ciocurile, pantele minime ale acoperișurilor, clasele de șuruburi, încărcările (un set de coeficienți al tău, cu γd pe clase de siguranță și ψ al zăpezii după s0,k, sau cu combinațiile enumerate; încărcările utile), clima (sk și vb,0 pe regiuni), accesibilitatea (lățimile ușilor și coridoarelor, cercul de girație, rampele verificate) și notația (scrie-o în fila Notație sau stabilește-o în blocurile Notație ale proiectului, apoi **Preia notația proiectului**). Pentru o parte, **Lasă pe seama pachetelor de dedesubt** fiecare tab pe care nu îl schimbă.
3. **Folosește în acest proiect** (sau **Pune deasupra** peste altă parte), apoi alege noul set de coeficienți în Încărcări → Combinații și regiunea amplasamentului în Încărcări → Zăpadă și vânt, și **Verifică proiectul**.

Scrie valorile tu, una câte una, din ediția în vigoare. Nu copia într-un pachet textul unei norme sau tabele întregi: reglementările unor autorități se pot cita liber, dar standardele (EN și edițiile lor naționale) sunt protejate de drepturi de autor, iar un pachet rămâne mic, cu sursele numite. Un pachet e mereu marcat orientativ: valorile lui sunt ale tale de verificat.

Ca să împarți pachetul, **Exportă…** un fișier `.lapinrules` pentru colegi sau oferă-l tuturor utilizatorilor Lapin prin [magazinul de extensii](extensions.md): manifestul lui e de tipul `rules`, spune `"indicative": true`, dă o licență ca `CC0-1.0` sau `CC-BY-4.0` și limbile textelor lui (`"languages": ["sv"]`) și vine printr-un pull request în catalog. E verificat înainte să fie listat.
