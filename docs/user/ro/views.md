---
title: Secțiuni, fațade și 3D
order: 70
summary: Faci secțiuni și fațade, deschizi vederi 3D și setezi ce arată fiecare vedere și cum.
---

Toate vederile sunt în navigatorul proiectului, puse sub disciplina lor: Arhitectură, Structură sau Instalații. Dublu clic pe o vedere o deschide într-un tab. Un pătrățel albastru înaintea numelui unei vederi arată că e pusă pe o planșă (ține mouse-ul pe el ca să vezi pe care). Într-un browser lung, clic dreapta într-o vedere deschisă sau pe tabul ei și alegi **Găsește în browserul proiectului**: browserul se desface, deschide grupul vederii, ajunge la ea și o luminează. **Pune pe planșă…** din același meniu pune vederea pe o planșă pe care o alegi, sau pe una nouă (vezi Planșe). O vedere de pe o planșă nu se poate șterge până nu e scoasă de pe planșă.

**Redenumirea unei vederi.** Clic dreapta pe rândul ei în navigatorul proiectului și alege **Redenumește**, sau selectează rândul și apasă **F2**: numele devine un câmp chiar acolo. Enter păstrează numele, Esc îl lasă pe cel vechi, la fel și un clic în altă parte pe un nume gol sau neschimbat. Merge pentru orice plan, secțiune, elevație, detaliu, vedere 3D, planșă și tabel (la planșă numărul rămâne, se scrie doar numele); dublu clic pe tabul unei vederi o redenumește acolo. Un singur pas de anulare. **3D**-ul implicit nu are o vedere proprie de redenumit: clic dreapta pe el și alege **Salvează ca vedere 3D…** ca să salvezi camera ca vedere și să-i dai numele pe loc.

![Navigatorul proiectului cu o secțiune și o fațadă](shots/browser.webp)

Deasupra arborelui, tabul **Project** are un rând de șase butoane: **Toate | Model | Vederi | Planșe | Publică | Altele**. **Toate** e tot navigatorul și e ce vezi până alegi altceva. **Model** arată nivelurile și amplasamentul; **Vederi** planurile, secțiunile, fațadele, detaliile și vederile 3D ale fiecărui set; **Planșe** planșele și tabelele; **Altele** documentele. **Publică** are butoanele **Publish…** și **Issue…** (aceleași ca în Manage). Alegerea doar ascunde ce țin celelalte butoane: nu se mută nimic, iar Lapin ține ultimul buton folosit. Săgețile mută între butoane; ține mouse-ul pe unul ca să vezi ce conține. Filele și acest rând rămân sus în browser cât timp o listă lungă derulează sub ele.

## Secțiuni

Alege **Vedere → Secțiune** (<kbd>SE</kbd>) sau apasă **+** lângă **Secțiuni** în navigator. Apoi desenează linia de secționare într-un plan cu două clicuri, și dă un al treilea clic pe partea spre care privește secțiunea: după al doilea clic, săgețile de la cele două capete ale liniei arată acea parte pe măsură ce miști cursorul. Secțiunea e desenată din model și rămâne la zi pe măsură ce îl schimbi.

![Al treilea clic: săgețile arată partea spre care va privi secțiunea](shots/section-direction.webp)

![Secțiunea A-A prin casă](shots/section-view.webp)

**Întoarce direcția.** Ca să întorci mai târziu o secțiune, selecteaz-o într-un plan și dă clic pe săgeata ei de întoarcere de lângă mijlocul liniei, sau pe **Întoarce direcția** în setările ei (**Vedere → Setările vederii** sau proprietățile ei). Privește în partea cealaltă de pe aceeași linie, capetele ei rămân unde erau și e un singur pas de anulare. O secțiune care urmează un element privește în sensul în care merge elementul, deci nu se întoarce; o secțiune transversală printr-o grindă sau un stâlp se întoarce la fel.

O secțiune nu trebuie să fie o singură linie dreaptă. **Secțiune în trepte** (<kbd>SJ</kbd>) o desenează ca polilinie, clic după clic, iar <kbd>Enter</kbd> încheie. Implicit e desenată **proiectată**, ca în Revit: bucățile paralele cu prima taie modelul, fiecare văzând doar porțiunea ei, treptele dintre ele nu taie nimic și nu adaugă lățime, iar totul se desenează într-un singur cadru, pe prima bucată, așa că o axă sau un stâlp stă în secțiune exact unde îl taie în plan. O bucată la cel mult 1° de prima contează ca paralelă; orice altă bucată e o treaptă, iar unde treapta e oblică tăietura trece de la o bucată paralelă la următoarea la mijlocul ei. Pune **În trepte** pe **Desfășurată** în setările vederii ca să taie pe fiecare bucată, și pe trepte, fiecare văzând doar între capetele ei, desenate una lângă alta la lungimile lor reale, cu o linie subțire întreruptă la fiecare treaptă (o linie care se întoarce peste ea însăși e desenată mereu desfășurată). **Secțiune curbă** (<kbd>SV</kbd>) desenează un arc prin trei puncte (începutul, sfârșitul, un punct de pe el) și îl desfășoară la fel, ca o fațadă curbă să se citească la lungimea ei adevărată. **Secțiune pe lungul** (<kbd>SA</kbd>) alege un element cu o linie în plan, un drum sau o alee, un șanț, un zid de sprijin, un perete, o grindă, o fundație sau o polilinie desenată, și îl urmărește așa cum e acum; scrie pichetajul jos (0+020, din zecime în zecime de scară, sau pasul pe care îl pui la **Pichetaj** în setările vederii). În plan, punctele unei secțiuni sunt grip-uri: trage unul, trage mijlocul unei bucăți ca să adaugi o treaptă, Ctrl/⌘-clic pe un punct ca să-l scoți. Arătată în 3D, o secțiune în trepte sau desfășurată taie modelul pe prima ei bucată și își așază desenul bucată cu bucată, fiecare pe planul ei.

![O secțiune în trepte prin casă, proiectată: cele două bucăți paralele cu prima taie, treapta dintre ele nu taie nimic](shots/section-jogged.webp)

![Setările unei secțiuni în trepte: În trepte, proiectată sau desfășurată](shots/section-jogged-setting.webp)

![Aceeași secțiune desfășurată: cele trei bucăți una lângă alta, treptele marcate](shots/section-jogged-developed.webp)

Selectează secțiunea în navigator ca să-i setezi scara, adâncimea, disciplina și stilul în panoul de proprietăți.

### Cât de lat vede o secțiune

O secțiune dreaptă e **limitată la capete**: taie și vede doar fâșia dintre cele două capete ale liniei ei, cât e de lungă, pe toată adâncimea. Un teren lung, un drum sau clădirea vecină care trec de capetele ei nu se mai desenează acolo, așa că o secțiune de 10 m printr-un perete are 10 m lățime chiar și pe un teren de 70 m. O secțiune nouă are bifat **Limitată la capete** în setările vederii. Debifează ca să desenezi tot ce traversează planul secțiunii, oricât de lat. O secțiune salvată înainte de această opțiune se deschide cu ea debifată, desenată exact cum era; bifeaz-o când vrei. Fiecare schimbare e un pas de anulare. Selectată într-un plan, o secțiune limitată arată fâșia pe care o vede: cele două laturi, de la capete până la linia ei îndepărtată (până la grip-ul de adâncime când vede fără capăt). Axele și marcajele altor secțiuni de dincolo de capete nu apar în ea, iar planșele, PDF-ul și DXF-ul tipăresc ce arată vederea. O secțiune în trepte, curbă sau pe lungul unui element nu are această bifă: fiecare bucată a ei vede mereu doar între capetele ei.

![Secțiunea E-E limitată la capete: peretele și terenul dintre cele două capete ale liniei](shots/section-limit-ends.webp)

![Setările secțiunii: Limitată la capete](shots/section-limit-ends-setting.webp)

![Aceeași secțiune fără ea: terenul desenat pe toată lățimea, peretele mic la mijloc](shots/section-limit-ends-off.webp)

![Secțiunea selectată în plan: fâșia pe care o vede, de la linia ei până la linia îndepărtată](shots/section-limit-ends-plan.webp)

### Cât de departe vede o secțiune

O secțiune desenează ce taie planul ei și, în spatele lui, tot ce vede până la **adâncimea** ei. Dacă adâncimea e goală, secțiunea vede fără capăt. Adâncimea se setează la **Adâncime**, în setările vederii (**Vedere → Setările vederii** sau proprietățile secțiunii). O poți și trage într-un plan: selectează secțiunea și apare o prindere pe linia ei îndepărtată, la mijloc. Trage prinderea spre tăietură sau departe de ea. O linie întreruptă arată unde secțiunea se oprește din văzut. La o secțiune fără adâncime, prinderea stă în fața liniei ei, gata de tras înăuntru. Ctrl/⌘-clic pe prindere și secțiunea vede din nou fără capăt. Fiecare schimbare e un singur pas de anulare.

**Dincolo de tăietură**, în setările vederii, spune ce desenează secțiunea până la adâncimea ei:

- **Toată adâncimea**: tot ce vede, cu creionul liniilor văzute. E varianta implicită și felul în care se desenau secțiunile înainte.
- **Tăietură + aproape**: ce se află la mai puțin de **Adâncimea apropiată** de tăietură (1 m, dacă nu o setezi) se desenează ca de obicei. Un element aflat în întregime mai departe se desenează cu creionul de fundal, subțire și gri, cu hașurile suprafețelor lui tot în gri, ca zona îndepărtată marcată din ArchiCAD. Folosește-o ca tăietura să rămână ușor de citit, cu clădirea în fundal.
- **Doar tăietura**: doar ce taie planul secțiunii, fără nimic văzut dincolo de el. Folosește-o pentru detalii. Pereții, plăcile și grinzile își păstrează hașurile de secțiune. Nimic mai îndepărtat nu se desenează: nici hașuri de suprafață, nici umbre, nici siluete, nici goluri.

Un stil de vedere spune asta pentru toate vederile lui (**Gestionare → Stiluri de vedere**: coloanele **Dincolo de tăietură** și **Adâncimea apropiată**), iar o vedere își poate seta propria alegere peste stilul ei. Butonul de lângă câmp pune vederea înapoi pe stilul ei. Liniile de fundal stau pe stratul lor (*BEYOND*). **Gestionare → Stiluri de obiecte** le poate da alt creion sau altă culoare. Planșele, PDF-ul și DXF-ul tipăresc exact ce arată vederea. **Arată în 3D** taie modelul și se oprește la adâncimea secțiunii.

O fațadă are aceleași setări. **Adâncimea** ei se măsoară de la fața modelului sau, după ce marcatorul e mutat în clădire, de la linia marcatorului. După ce are o adâncime, linia ei îndepărtată are și ea o prindere în plan. **Tăietură + aproape** trece în fundal ce se află mai departe decât adâncimea apropiată. **Doar tăietura** se aplică doar după ce marcatorul a fost mutat în clădire, ca fațada să taie. O fațadă din afara clădirii nu taie nimic și desenează tot.

![Setările unei secțiuni: Dincolo de tăietură pe Tăietură + aproape, adâncimea apropiată și adâncimea](shots/section-depth-settings.webp)

![Tăietură + aproape: pereții tăiați desenați ca de obicei, peretele de nord, la 6 m, cu creionul de fundal subțire și gri](shots/section-depth.webp)

![Doar tăietura: aceeași secțiune doar cu ce taie planul ei](shots/section-cut-only.webp)

![O secțiune selectată în plan: linia ei îndepărtată întreruptă, cu prinderea care îi trage adâncimea](shots/section-far-grip.webp)

**Scara vederii.** În capul unui plan, al unei secțiuni sau al unei fațade, lângă zoom (cât de mare se vede pe ecran față de hârtie; un plan se apropie cel puțin până la 7000 % din mărimea pe hârtie), alegerea scării arată scara vederii și o schimbă: una dintre scările standard ale proiectului, sau **Alta…** pentru una a ta (1:75; într-un proiect în picioare și `1/4" = 1'-0"`, vezi [Unitățile](getting-started.md#scari-arii-si-volume-in-picioare)), într-un singur pas de anulare. Pe o planșă, alege o vedere și scara ei apare acolo; schimbată, se schimbă vederea, pe fiecare planșă care o arată. **Scări implicite…** deschide **Gestionare → Standarde de desen → Proiect**: **Scări standard** sunt scările pe care le oferă alegerea, iar **Planuri noi la 1:**, **Secțiuni noi la 1:** și **Fațade noi la 1:** scara pe care o ia fiecare vedere nouă (gol: 1:100). Planul unui nivel fără vedere proprie se desenează la scara planurilor.

![Alegerea scării în capul unei secțiuni, lângă zoom](shots/view-scale.webp)

### Unde se marchează o secțiune

Linia unei secțiuni se desenează în fiecare plan, iar secțiunea se marchează în fiecare altă secțiune și fațadă pe care o taie planul ei: o linie subțire întreruptă acolo unde planul taie vederea, cu numele secțiunii și o săgeată care privește încotro privește secțiunea, sus, la aceeași mărime pe hârtie ca în plan. O secțiune nu se marchează niciodată în ea însăși. Clic pe un marcator selectează secțiunea, dublu-clic o deschide.

**Dimensiunea marcatorilor.** **Gestionare → Standarde de desen → Proiect** stabilește cât de mari se desenează marcatorii, în milimetri pe hârtie, separat pentru secțiuni și fațade: **Dimensiune marcator secțiune** (săgețile unei secțiuni au 0,7 din ea) și **Text marcator secțiune**, **Dimensiune marcator fațadă** (diametrul cercului fațadei) și **Text marcator fațadă**; 10 mm și înălțimea stilului de text standard până nu le stabilești. Un proiect care avea o singură dimensiune a marcatorilor o păstrează pentru amândouă. O secțiune sau o fațadă cu mărime proprie are **Dimensiune marcator (mm)** și **Text marcator (mm)** în proprietăți; goale, ia valorile proiectului. Motorul desenează marcatorii, așa că planurile, secțiunile pe care le taie, planșele, PDF-ul și DXF-ul îi urmează.

**Textul marcatorului.** Capul propriu Lapin al unei secțiuni, și marcatorul ei din secțiunile și fațadele pe care le taie, scriu numele secțiunii (*Section 1* pentru una nouă). Ca să-l schimbi, selectează secțiunea și scrie în **Marcă**, sub **Simbol de marcaj** în proprietățile ei: câmpul arată estompat ce scrie acum marcatorul, iar ce scrii tu se scrie în locul lui, pe ambele capete, în fiecare vedere, pe planșe, în PDF și în DXF, în timp ce secțiunea își păstrează numele în browserul proiectului și în titlul de pe planșă. Golește din nou **Marcă** și marcatorul redevine automat, ca înainte. Redenumirea secțiunii (în capul panoului de proprietăți sau în browserul proiectului) schimbă textul automat. Cu un simbol de cap (**Simbol de marcaj**, de exemplu *Capăt de secțiune (bulă și săgeată)* al lui Lapin), simbolul scrie numărul secțiunii pe planșa pe care e pusă (`{mark.number}`) și numărul acelei planșe: **Marcă** are întâietate față de acel număr, și în trimiterile (callout) și titlurile de vedere care îl scriu. O fațadă are aceeași **Marcă** pentru marcatorul ei. Un singur pas de anulare.

![Marca unei secțiuni în proprietățile ei, sub simbolul de marcaj](shots/section-mark.webp)

**Mutarea unei secțiuni.** Selectează secțiunea într-un plan și mut-o cu **Mută** (sau trage-o de linia ei): ca în Revit, taie unde o pui, iar rotită sau oglindită privește în sensul rotit sau oglindit. Fiecare cap (săgeata și numele ei) are propriul grip: trage-l ca să muți capul de la capătul liniei, de exemplu ca să nu stea peste o cotă, iar o linie de legătură subțire îl unește la loc; secțiunea taie la fel. <kbd>Ctrl</kbd>/<kbd>⌘</kbd>-clic pe grip pune capul înapoi. O secțiune de-a curmezișul sau de-a lungul unui element urmează elementul și se mută odată cu el.

**Mutarea marcajului unei secțiuni într-o secțiune sau o fațadă.** Unde o altă secțiune traversează o secțiune sau o fațadă, marcajul ei de acolo (o linie întreruptă, cu săgeata și numele sus) se poate muta ca să nu stea peste axe și alte adnotări, doar în acea vedere. Selectează marcajul: capetele lui de sus și de jos au gripuri; trage unul în lungul liniei ca s-o desenezi mai lungă sau mai scurtă acolo. Gripul de pe săgeată mută capul de la capătul de sus, iar o linie de legătură subțire îl unește la loc. <kbd>Ctrl</kbd>/<kbd>⌘</kbd>-clic pe un grip pune acea parte înapoi cum era desenată. Se mută doar marcajul, niciodată tăietura secțiunii, iar celelalte vederi desenează marcajul ca înainte. Fiecare tragere e un pas de anulare, iar planșele, PDF-ul și DXF-ul tipăresc marcajul unde îl arată vederea.

Fiecare secțiune stă pe un **strat de marcatori** (**Sections** la început; **Strat de marcator** din proprietățile secțiunii îl schimbă), iar fiecare vedere alege ce marchează. **Vedere → Secțiuni…** listează secțiunile proiectului pe straturi, pentru vederea din față, cu o bifă pe strat și pe secțiune doar pentru această vedere, stratul fiecărei secțiuni (unul existent sau **Strat nou…**) și în câte vederi e ascunsă fiecare. O planșă marchează ce marchează vederile ei.

**Unde se vede marcatorul unei secțiuni, pentru toate vederile deodată.** O secțiune făcută pentru un singur desen (un detaliu dintr-un desen de execuție, de exemplu) nu trebuie marcată pe fiecare plan. **Marcator arătat în** din proprietățile secțiunii spune unde apare marcatorul ei: **all** (pe fiecare plan și în fiecare secțiune și fațadă pe care o traversează, ca până acum), **views** (doar în vederile pe care le listează) sau **none**. Selectează marcatorul secțiunii într-un plan, o secțiune sau o fațadă și dă clic dreapta pe el: **Arată marcatorul doar în această vedere** listează numai acea vedere (planul nivelului ține locul planului de nivel), **Ascunde marcatorul în toate vederile** pune **none**, iar **Arată marcatorul în toate vederile** îl readuce peste tot. **Ascunde în vedere** din același meniu ascunde marcatorul selectat doar în acea vedere, iar **Marcaje de secțiune** din **Vizibilitate / Grafică** (<kbd>VV</kbd>) ascunde marcatorii tuturor secțiunilor într-o vedere. Ce ascunde o vedere se aplică în continuare peste setarea secțiunii. Fiecare e un singur pas de anulare, iar planșele, PDF-ul și DXF-ul marchează ce marchează vederile.

**Capetele unei secțiuni și linia ei de secțiune.** O secțiune poate fi marcată la un singur capăt, cu linia desenată întreagă, ca segmente scurte și groase la capete sau deloc, cum marchează GB/T 50001 un detaliu tăiat pe o singură parte (fig. 7.2.2). Selectează secțiunea și, în proprietățile ei sub **Simbol de marcaj**, **Capete** le pune **La ambele capete** (ca întotdeauna), **La început**, **La capăt** sau **Niciunul**, iar **Linia tăieturii** o desenează **Desenată întreagă**, **Doar la capete** sau **Nedesenat**; **Capetele liniei (mm)** spune cât de lungi sunt acele capete pe hârtie, 10 mm până le setezi, cu penița groasă a capetelor liniei. Doar la capete, un capăt fără cap își pierde și segmentul, așa că un singur cap lasă o singură tăietură scurtă; fără niciun cap, ambele capete își păstrează segmentul. **Capul de început** și **Capul de sfârșit** dau fiecărui capăt un simbol propriu, peste **Capăt de secțiune** al secțiunii (**Alegerea proiectului**: capul secțiunii, apoi **Capăt de secțiune la început** sau **la sfârșit** al proiectului, apoi **Capăt de secțiune** al lui). **Alegerea proiectului** ia ce spune **Gestionare → Standarde de desen → Proiect**: **Capetele secțiunilor**, **Linia de secțiune** și **Capetele liniei de secțiune** se aplică fiecărei secțiuni care nu spune nimic (iar sub **Simboluri de marcaj**, **Capăt de secțiune la început** și **Capăt de secțiune la sfârșit**). Și o vedere poate desena o secțiune în felul ei: clic dreapta pe marcator → **Marcajul secțiunii în această vedere** sau **Toate marcajele de secțiune în această vedere** (**Capul la început**, **Capul la sfârșit**, **Capete la ambele extremități**, **Fără cap**, **Linia de secțiune desenată întreagă**, **Linia de secțiune doar la capete**, **Fără linie de secțiune**, **Ca implicit**), peste alegerea secțiunii. Unde o secțiune e marcată într-o altă secțiune sau într-o fațadă, marcajul își păstrează capul sus, afară de cazul în care secțiunea nu are niciun cap; alegerea acelei vederi numără de jos (**Capul jos**) în sus. Un cap își păstrează gripul și linia de legătură subțire, `{mark.number}` și `{mark.sheet}` dintr-un simbol rămân vii, iar dublu-clic deschide în continuare secțiunea. Un marcator fără cap și fără linie e refuzat: **Marcator arătat în** **none** îl ascunde. Fiecare schimbare e un pas de anulare, iar planșele, PDF-ul și DXF-ul tipăresc ce arată vederea.

Ca să desenezi marcajul GB/T de detaliu pe o singură parte: fă un simbol al indexului de detaliu (o linie de legătură subțire în lungul tăieturii, un cerc cu `{mark.number}` deasupra lui `{mark.sheet}`) ca în [Marcajele vederilor](drafting.md#marcajele-vederilor), alege-l drept **Capul de sfârșit** al secțiunii, pune **Capete** pe **La capăt**, **Linia tăieturii** pe **Doar la capete** și **Capetele liniei (mm)** pe 6–10, apoi trage puțin gripul capului de la capăt, spre partea în care privește secțiunea.

![O secțiune marcată la un singur capăt, ca în GB/T 50001 fig. 7.2.2: o tăietură scurtă și groasă, indexul de detaliu desenat de un simbol al utilizatorului, cu numărul secțiunii deasupra numărului planșei](shots/section-one-sided.webp)

![Capul de început și Capul de sfârșit ale secțiunii, Capetele, Linia tăieturii și lungimea capetelor ei, în proprietățile secțiunii](shots/section-ends-properties.webp)

**Axe și niveluri desenate în parte.** O vedere poate arăta doar o parte dintr-o axă sau din marcajul unui nivel. Selectează o axă sau marcajul unui nivel într-un plan, o secțiune sau o fațadă și dă clic dreapta pe el: **Axa în această vedere** (sau **Nivelul în această vedere**) alege **Bulina la început**, **Bulina la sfârșit**, **Buline la ambele capete** sau **Fără bulină** (pentru un nivel: marcajul **în stânga**, **în dreapta**, **pe ambele părți** sau **Fără marcaj**), iar **Linia desenată** desenează linia sau o lasă deoparte, așa că un nivel poate arăta doar triunghiul și textul lui, iar o axă o bulină la un singur capăt. **Toate axele în această vedere** și **Toate nivelurile în această vedere** stabilesc același lucru pentru toate din vedere, iar alegerea axei sau a nivelului are întâietate. **Ca implicit** le pune înapoi. Într-o secțiune sau o fațadă, o axă începe jos și un nivel în stânga; într-un plan, o axă începe de unde a fost desenată, iar nivelurile nu se desenează. Un marcaj păstrează un capăt sau linia: ca să-l ascunzi cu totul, folosește **Ascunde în vedere**. Fără nicio alegere, vederea le desenează ca înainte: într-un plan cu **Bulinele** axei, într-o secțiune sau o fațadă cu bulina sus și marcajul nivelului în dreapta. Fiecare schimbare e un pas de anulare, iar planșele, PDF-ul și DXF-ul tipăresc ce arată vederea.

O secțiune tăiată transversal printr-o grindă sau un stâlp (**Secțiune aici**, **Secțiune transversală** din tabul Armare simplă) are și ea grip-uri în plan: trage oricare capăt de-a lungul liniei ca să dai părții aceleia mai multă sau mai puțină margine, trage mijlocul de-a lungul elementului ca să muți stația la care taie. Fereastra secțiunii urmează.

![Vedere → Secțiuni… pentru fațada de sud](shots/sections-dialog.webp)

## Fațade

**+** lângă **Fațade** face dintr-o dată cele patru fațade ale clădirii.

![Fațada de sud](shots/elevation-view.webp)

Fiecare plan marchează fiecare fațadă din fața clădirii, ferit de capetele secțiunilor de acolo: o linie subțire punct-linie de-a curmezișul direcției în care privește și, în mijlocul ei, un cerc a cărui săgeată neagră arată spre clădire, cu numele fațadei în spatele ei. Clic pe marcator selectează fațada, dublu-clic o deschide. **Marcaje de fațadă** din **Vizibilitate / Grafică** (<kbd>VV</kbd>) le ascunde într-o vedere.

**Cât de departe ajunge o fațadă.** Selectează fațada într-un plan: linia ei are câte un grip la fiecare capăt. Trage unul de-a lungul liniei ca să lungești sau să scurtezi fațada pe partea aceea; fațada desenează atunci doar ce se află între cele două capete, iar planșele ei și PDF-ul urmează. Fiecare tragere este un pas de anulare. Până nu le tragi, linia cuprinde toată clădirea și crește odată cu ea.

**Mutarea marcajului unei fațade.** Trage gripul cercului sau selectează fațada și folosește **Mută**: marcajul merge unde îl pui, mai departe de clădire sau de-a lungul liniei lui, într-un singur pas de anulare. Ca în Revit, linia marcajului este locul de unde fațada începe să vadă. Lăsată în exteriorul clădirii, unde stă marcajul unei fațade noi, vede toată clădirea. Mutată în clădire, arată doar ce se află dincolo de linia ei, iar ce taie linia se desenează tăiat, cu hașurile de tăiere ale materialelor, ca într-o secțiune: o fațadă interioară. Întinderea ei de-a lungul liniei își păstrează gripurile proprii. Mutarea nu rotește și nu oglindește o fațadă: ea privește spre nord, sud, est sau vest, ori la un unghi al ei (mai jos). O fațadă sau o secțiune fixată (**Modifică → Fixează**) nu se mută până nu e eliberată.

![Marcajul fațadei de sud mutat în casă: fațada văzută de acolo, peretele interior tăiat](shots/elevation-clipped.webp)

![Marcajul unei fațade în plan, mutat mai departe de casă, cu linia scurtată și capul unei secțiuni mutat de la capătul ei](shots/elevation-marker.webp)

### Fațade libere

**Vedere → Fațadă liberă** (<kbd>E</kbd> <kbd>F</kbd>) face o fațadă care privește la orice unghi, pentru o aripă oblică sau o fațadă care nu dă spre niciun punct cardinal. Se desenează în plan ca o secțiune: clic pe începutul liniei marcajului, pe capătul ei, apoi pe un punct din partea spre care privește; săgețile arată acea parte cât miști mouse-ul. Fațada se deschide, iar în plan marcajul ei stă pe linia desenată și ajunge cât ea, cu gripurile oricărei fațade: capetele o lungesc sau o scurtează, cercul o mută. Desenată în fața clădirii, o vede toată; desenată peste clădire, începe să vadă de la linia ei, ca un marcaj mutat înăuntru. Un singur pas de anulare.

![O fațadă liberă desenată oblic în fața casei: marcajul pe linie, câte un grip la fiecare capăt](shots/free-elevation-plan.webp)

![Fațada liberă: fațada de sud văzută puțin dinspre est, fereastra peretelui de est la margine](shots/free-elevation.webp)

**Direcția.** Selectează o fațadă: **Direcție** (fila 2D / Vedere) e **Nord**, **Sud**, **Est**, **Vest** sau **Personalizat**. Personalizat adaugă **Privește la (°)**, direcția în care privește fațada, în grade în sens trigonometric de la +X (est): 90 privește spre nord, ca o fațadă sud. O fațadă liberă arată Personalizat cu unghiul la care a fost desenată. Schimbarea direcției e un pas de anulare; un marcaj aflat pe o linie a lui (mutat, cu întinderea setată sau desenat cu unealta) se rotește în jurul mijlocului liniei și își păstrează întinderea, oricare altul revine în fața clădirii. Săgeata din planul-cheie arată încotro privește.

![Direcția unei fațade: Personalizat, privind la 96,52°](shots/elevation-direction.webp)

### Umbre de soare

Un plan de nivel, o fațadă, o secțiune sau un plan de situație pot desena umbrele pe care soarele le aruncă pe ce văd, pline sub liniile lor, așa că se tipăresc pe planșe, în PDF și DXF. Le alegi în proprietățile vederii, la **Umbre de soare**:

- **soare propriu**: un soare al vederii. Implicit convenția de desen: soarele peste umărul stâng, cu razele pe diagonala unui cub (din 45°, la 35,26° înălțime), deci o umbră e cât de adânc iese ce o aruncă. **Soarele din** și **Înălțimea soarelui** îl rotesc; **Convenția de desen** îl readuce.
- **soarele proiectului**: soarele locului proiectului (Gestionare → Amplasament) într-o zi și la o oră ale vederii. **Ca în Soare și umbre** ia ziua și ora din Vedere → Soare și umbre.

O secțiune aruncă și primește umbre doar din ce e dincolo de tăietura ei. Un plan de nivel primește umbre pe ce e sub planul lui de tăiere, până la baza domeniului de vedere, ca liniile lui: nimic de sub această bază nu primește umbre, iar o pardoseală în pantă, o rampă sau un teren care o traversează e umbrit doar până la ea. Ce taie aruncă umbra cu tot corpul lui, așa cum stă în clădire: un perete înalt de 3 m aruncă umbra vârfului, nu a tăieturii, deci umbra e cât de lungă o face soarele. Ce e cu totul deasupra tăieturii (acoperișul, o placă de deasupra, nivelul de deasupra) nu aruncă niciuna. Pornite în planul propriu al unui nivel, planul e păstrat ca vedere proprie. Un plan de tavan reflectat (privind în sus) nu desenează umbre.

![Fațada sudică cu umbra acoperișului](shots/elevation-shadows.webp)

![Umbrele de soare ale unei vederi](shots/view-shadows.webp)

### Hașurile suprafețelor

O fațadă sau o secțiune hașurează fiecare față pe care o vede cu hașura **Elevation** a materialului ei (**Gestionare → Materiale**, fila **2D graphics**): modelul, scara, unghiul, penița și umplerea. Se hașurează doar partea feței pe care nu o ascunde un element mai apropiat, deci tencuiala sau cărămida unei fațade se vede în jurul ușilor și ferestrelor, iar o secțiune hașurează ce vede dincolo de tăietură, nu în spatele elementelor pe care le taie. Un perete stratificat arată materialul stratului lui exterior. Hașura se desenează sub linii, deci se tipărește pe planșe, în PDF și în DXF (layerele SURFACE-HATCH și SURFACE-FILL).

Cu **Alignment** *view* modelul continuă de la o față la alta; cu *layer* stă pe față, de-a lungul orizontalei ei, din colțul ei de jos, iar o față văzută oblic îl arată scurtat. Un material care continuă în același plan peste mai multe elemente se hașurează ca unul singur, dacă **Join materials** din stilul vederii e pornit.

Până alegi una, hașura de fațadă a unui material vine **după nume**, ca hașura lui de secțiune, iar **Gestionare → Materials** arată care (*după nume (BRICK)*): cărămida și zidăria BRICK, piatra STONE, lemnul BOARDS, placările metalice VERTICAL, țigla, șindrila și ardezia HORIZONTAL, plăcile ceramice TILES, pietrișul și pământul ca în secțiuni. Izolația, membranele, tencuiala, vopseaua și betonul nu primesc niciuna: BATT-ul izolației e o hașură de secțiune, nu se propune niciodată pentru o suprafață (aleasă de mână, se desenează). Alege **none** ca să nu se deseneze nimic. O secțiune în trepte, curbă sau după un element hașurează fiecare bucată a ei între capetele bucății și îi desenează la fel umbrele de soare. **Surface hatches** din stilul vederii (**Vedere → View settings**, **Gestionare → View styles**) le oprește pentru vederi întregi: pornit în Architectural, oprit în Structural, MEP și Coordination. Planurile își păstrează hașurile lor de secțiune și de plan. Învelitoarea unui acoperiș se hașurează după materialul ei, deci un acoperiș de țiglă își arată asizele pe pantele pe care vederea le vede și niciuna pe cele întoarse.

Planurile hașurează la fel plăcile pe care le văd: fața de sus a unei plăci de sub planul de secționare ia modelul de suprafață al stratului ei de sus, sub pereți și ce taie planul, pe layerul FLOOR-HATCH. **Hașurile suprafeței planșeelor** din stilul vederii le opresc pentru vederi întregi: pornite în Architectural, oprite în Structural, MEP și Coordination, și oprite în fiecare stil al unui proiect făcut înainte. Vezi [Plăci](floors-roofs.md). Sub mobilier și obiectele sanitare ambele hașuri se opresc la conturul piesei când **Mască sub mobilier** din stil e pornită (pornită în fiecare stil al unui proiect nou, oprită într-un proiect făcut înainte); vezi [Mobilier](furniture.md).

![Fațada de sud, cu cărămida aparentă hașurată după numele ei](shots/elevation-surface-hatch.webp)

![O secțiune în trepte care hașurează zidul de grădină văzut de ultima ei bucată](shots/section-developed-surface-hatch.webp)

![Hașurile suprafețelor în setările vederii](shots/view-surface-hatch.webp)

## Vederi 3D

<!-- video section-3d -->

Dublu clic pe **3D** deschide vederea 3D. Trage cu butonul stâng ca să te rotești în jurul modelului. Planul-cheie din dreapta sus arată de unde privești. **Plan**, **Persp** și **Încadrează** schimbă camera. Zoomul e în același loc în orice vedere, jos în dreapta: **Încadrează** (și <kbd>ZE</kbd>) încadrează modelul, iar meniul **Zoom** de lângă el are *Zoom pe tot*, *Zoom pe selecție* (<kbd>Shift</kbd>+<kbd>Z</kbd>, ZS), *Zoom pe zonă*, *Apropie* și *Depărtează* (<kbd>+</kbd> și <kbd>-</kbd>) și *Zoomul dinainte* (ZP aduce înapoi camera dinaintea ultimului zoom). Un plan, o secțiune și o fațadă au aceleași două controale, cu *Mărimea de pe hârtie* în plus. **Afișare**, sus, lângă cardul cu modul și nivel, adună aspectul 3D: stilul vizual (*Umbrit*, *Umbrit cu muchii*, *Hidden line*, *Schelet*), **Raze X** (oprit, se întoarce la stilul peste care a fost pornit), **Ceață**, apoi la *Look* **White model** (fiecare element de un alb-gri deschis; aspectul Diagram), **Cer și peisaj** și **Soare și umbre**, iar separat, la *This computer*, **Calitatea afișării…** (cât se străduiește acest calculator pentru aspect). Un plan, o secțiune și o fațadă au un buton **Afișare** în același loc, cu *Visibility / Graphics…*, *View settings…*, *Object styles…* și, pentru plan, *View range…* și *Storeys shown…*. Butoanele panglicii pentru ele rămân.

![Meniul Afișare din 3D](shots/display-menu-3d.webp)

![Meniul Afișare al unui plan](shots/display-menu-plan.webp)

**Zoom pe zonă.** Ca să privești de aproape o parte a modelului, alege **Vizualizare → Zoom pe zonă** sau scrie <kbd>ZW</kbd> (ori ZOOM, ca într-un plan) și trage un dreptunghi pe ecran în jurul a ce vrei să vezi, sau fă clic pe cele două colțuri. Camera zboară acolo, iar dreptunghiul umple vederea: în perspectivă se întoarce spre mijlocul dreptunghiului și înaintează spre modelul de sub el, iar în vederea ortogonală (**Persp** oprit) alunecă lateral și se strânge. Vederea nu se depărtează niciodată așa și se oprește înainte să treacă prin ce e sub dreptunghi. <kbd>Esc</kbd> renunță, iar ZP aduce camera înapoi. Ca să păstrezi o cameră, duplică vederea 3D.

**Perspectivă cu două puncte de fugă.** În perspectivă, butonul **2P** de lângă **Persp** din planul cheie (și de pe ViewCube, când e afișat) ține muchiile verticale verticale, ca o cameră de arhitectură cu obiectiv decalabil: camera privește orizontal de unde stă, iar imaginea ei e decalată în sus sau în jos ca punctul în jurul căruia orbitează să rămână la mijloc. Orbitarea, zoomul și deplasarea merg ca înainte; doar imaginea e luată orizontal. **2P** din nou revine la perspectiva obișnuită; vederea ortogonală nu are puncte de fugă și nu are nevoie de el. O vedere 3D salvată cu **2P** pornit îl păstrează, iar desenul ei pe o planșă și în PDF e aceeași imagine cu două puncte de fugă. Privind în jos sau în sus mai abrupt de 60°, imaginea nu se mai decalează, așa că punctul orbitat iese de la mijloc. Comanda **Perspectivă cu două puncte de fugă (3D)** din scurtăturile de tastatură îl comută și ea.

![Aceeași vedere în perspectivă cu două puncte de fugă: muchiile verticale rămân verticale](shots/two-point.webp)

Rotița mouse-ului face zoom spre punctul modelului de sub cursor, care rămâne pe loc pe ecran; zoomul se oprește chiar înainte de punct și nu trece niciodată prin el. O tragere cu butonul stâng rotește vederea în jurul mijlocului elementelor selectate, care rămâne pe loc pe ecran, ca să le vezi din toate părțile; fără nimic selectat se rotește în jurul punctului modelului de sub cursor de unde începe tragerea, iar în jurul mijlocului vederii dacă sub cursor nu e nimic. **Vedere → Zoom la cursor** și **Vedere → Rotire în jurul selecției** le opresc pe fiecare (rotița face atunci zoom spre mijlocul vederii, iar vederea se rotește în jurul mijlocului ei), la fel și casetele din proprietățile unei vederi 3D. Alegerea se păstrează pe acest calculator.

**Viteza de orbitare.** **Fișier → Preferințe → Mouse și navigare → Viteza de orbitare** stabilește cât rotește vederea 3D o tragere pe toată înălțimea ei: 180° implicit (înainte Lapin rotea 360°), de la 90° la 720°. **Mai lent de aproape**, pornit implicit, rotește mai blând când punctul în jurul căruia se rotește vederea e la mai puțin de 10 m de cameră, până la o treime din viteză la un metru sau mai puțin, ca o vedere de aproape a unui perete sau a unui detaliu să nu se învârtă în afara privirii. Se păstrează pe acest calculator.

### Un mouse 3D (3Dconnexion SpaceMouse)

În Chrome și Edge, Lapin citește singur un mouse 3D, prin browser (WebHID), fără niciun software 3Dconnexion. **Fișier → Preferințe → Mouse și navigare → Mouse 3D → Conectează un mouse 3D…** deschide lista de dispozitive a browserului: alege-l pe al tău o dată, iar Lapin îl deschide singur la vizitele următoare. Alte browsere nu pot citi dispozitivul, iar aplicația desktop nu a fost încă încercată cu unul.

- **În vederea 3D:** răsucește capacul ca să rotești în jurul verticalei, înclină-l înainte și înapoi ca să privești în sus și în jos, ambele în jurul punctului de sub cursor; împinge-l și trage-l ca să faci zoom, mișcă-l lateral și în sus și în jos ca să deplasezi vederea.
- **Setări:** **Viteză** (0,25× până la 4×), **Inversează** pentru o axă care merge în sens greșit (dispozitivele și driverele nu cad de acord asupra semnelor) și **O singură axă odată**, care urmează doar mișcarea cea mai puternică. Cât timp dispozitivul e conectat, rândul de sub ele arată axele așa cum le trimite. Se păstrează pe acest calculator.
- **Butoanele.** **Atribuie un buton…** așteaptă un buton al dispozitivului: apasă-l, apoi alege ce face: o vedere (sus, față, spate, stânga, dreapta, un colț izometric), rotirea vederii cu 90°, o încadrare, plan sau izometric, perspectivă sau ortografic, Escape sau orice comandă. Implicit butonul 1 este **Încadrează: tot modelul**, iar butonul 2 **Plan sau izometric**. Un buton apare în listă după ce a fost apăsat. Driverul 3DxWare poate păstra unele butoane pentru el (meniul lui, de exemplu): nu le da nimic în setările driverului pentru Chrome sau închide driverul, și Lapin le vede.
- Cât timp dispozitivul se mișcă, rotirile de rotiță pe care driverul 3DxWare le face din împingere și tragere sunt ignorate, ca zoomul să nu se dubleze.
- Planurile, secțiunile și planșele nu sunt încă mișcate de dispozitiv. Acolo, și într-un browser fără WebHID, driverul transformă în continuare împingerea și tragerea în rotița mouse-ului, iar în setările lui unui buton i se poate da una dintre tastele Lapin: <kbd>+</kbd> și <kbd>-</kbd> (zoom înainte și înapoi), <kbd>Shift</kbd> <kbd>Z</kbd> (zoom pe selecție) și literele <kbd>ZE</kbd> (încadrează tot).
- **Extensiile** pot mișca orice vedere dintr-un dispozitiv prin driverul propriu al producătorului (furnizorii de navigare din SDK-ul extensiilor, versiunea 1.6). Cât timp o face una, citirea proprie a dispozitivului de către Lapin se dă la o parte, ca nimic să nu se miște de două ori.

### Raze X, sau o vedere transparentă

View → **Visual style** trece pe rând prin umbrit, umbrit cu muchii, **X-ray**, wireframe și **linii ascunse**; View → **X-ray** pornește și oprește direct raze X. În X-ray toate suprafețele modelului sunt desenate transparent, cu muchiile păstrate, deci vezi prin pereți și planșee ce e în spatele lor. Ce e selectat rămâne opac și evidențiat, iar un clic alege tot elementul de sub cursor. Stilul e al vederii 3D, doar pentru privit: nu schimbă nimic în model, în desene sau în exporturi. Ca să faci transparente doar anumite categorii (acoperișul, planșeele, pereții), setează transparența pe categorii în **Visibility / Graphics** (<kbd>VV</kbd>); aceea ajunge și în planșe și în exporturi.

![O casă în X-ray, un perete selectat](shots/view-xray.webp)

### Linii ascunse (Hidden line)

**Hidden line** este stilul vederii 3D care seamănă cu un desen, ca Hidden Line din Revit: toate fețele albe, toate muchiile vizibile negre, muchiile din spatele unei fețe ascunse, fără umbrire, fără umbre și fără cer. Îl alegi din meniul **Display** din stânga sus a vederii 3D (**Visual style → Hidden line**) sau cu View → **Visual style** (vine după wireframe). Ca celelalte, e doar pentru ecran: modelul, desenele și exporturile nu se schimbă, iar **Display quality** ales revine când alegi alt stil. O culoare setată în **Visibility / Graphics** nu se vede în el (toate fețele sunt albe); un element ascuns rămâne ascuns.

![O casă în stilul Hidden line](shots/view-hidden-line.webp)

### O secțiune în 3D

Clic dreapta pe o secțiune în navigator și alege **Arată în 3D**. Vederea 3D taie modelul după linia secțiunii. Păstrează partea spre care privește secțiunea, până la adâncimea ei, dacă are una. Fiecare element tăiat e închis acolo unde e tăiat, strat cu strat, fiecare strat în materialul lui: un perete își arată miezul de cărămidă și tencuielile, plin, cum e peretele. **Hașuri**, pe eticheta din josul vederii 3D, pune în schimb pe tăietură desenul secțiunii, cu umpluturile și hașurile de secțiune pe care le tipărește o planșă. Cotele, semnele de nivel, etichetele și textele ei stau în același plan, la fel de mari și în același loc ca în secțiune. Liniile își păstrează grosimea peniței și modelul complet de linie întreruptă. Cele desenate lângă clădire stau în aer, lângă tăietură. **Adnotări**, pe eticheta din josul vederii 3D, le ascunde sau le arată din nou. La o fațadă, **Arată în 3D** întoarce camera să privească în direcția fațadei.

![Meniul de clic dreapta al secțiunii în navigator](shots/section-3d-menu.webp)

![Secțiunea B-B văzută în 3D](shots/section-3d.webp)

Ca să vezi din nou tot modelul, apasă **×** pe eticheta **Secțiune** din josul vederii 3D sau alege din nou **Arată în 3D**.

![Secțiunea B-B cu Hașuri: tăietura cum o tipărește planșa](shots/section-3d-hatches.webp)

### Cutia de secțiune

**Vedere → Cutie de secțiune** (scurtătura BX) taie vederea 3D după o cutie. Cutia pornește în jurul întregului model. Fiecare față are o săgeată la mijloc: trage de ea ca să muți fața. Fiecare element tăiat de cutie e închis pe fața aceea, strat cu strat, în materialele lui, iar fețele se întâlnesc curat la muchiile cutiei. Un clic pe o astfel de față tăiată selectează elementul pe care îl închide, iar mouse-ul deasupra ei luminează acel element, ca pe fețele lui proprii. **Taie la plan** pune capacul cutiei la tăietura planului nivelului activ (din domeniul lui de vedere), ca nivelul să se citească în 3D cum îl taie planul. **Încadrează** pune cutia din nou în jurul întregului model; **Încadrează pe selecție** (și în paleta de comenzi, *Cutie de secțiune: încadrează pe selecție*) o pune în jurul elementelor selectate, cu o mică marjă, un singur pas de anulare ca orice schimbare a cutiei, și pornește cutia dacă era oprită. Ca să rotești cutia, trage de mânerul rotund de lângă colțul ei de sus (din grad în grad; cu Shift, din 15° în 15°), sau selectează un perete și apasă **Aliniază**: cutia se rotește pe direcția peretelui. **Hașuri** desenează tăieturile cutiei ca pe planșă, în locul materialelor: o față orizontală (capacul sau fundul cutiei) cu umplutura și hașura **Secționat (plan)** a fiecărui material, cum le desenează planul, iar o față verticală cu cele de **Secționat (secțiune)**. O vedere 3D salvată își păstrează cutia de secțiune: salvează vederea cu cutia pornită, sau deschide o vedere salvată și pune-i cutia, iar cutia e acolo de fiecare dată când deschizi vederea. **Ascunde cutia**, pe eticheta **Cutie de secțiune**, ascunde cadrul și mânerele cutiei ca să nu stea în cadru, iar tăietura rămâne activă; **Arată cutia** le readuce (alegerea nu se salvează cu vederea). **×** pe etichetă oprește cutia.

**Vederi din cutie.** Clic dreapta pe săgeata unei fețe dă o vedere 2D făcută din latura aceea a cutiei: **Creează secțiune aici** pe o față laterală (o secțiune pe față, privind în cutie, adâncă cât cutia, cu regiunea de decupare cât fața), **Creează fațadă aici** pe o față laterală care privește spre nord, sud, est sau vest (fațada laturii aceleia, cu marcajul pe față, lungă cât fața și adâncă cât cutia; întoarce întâi cutia drept spre punctele cardinale, altfel folosește o secțiune), **Creează plan de nivel aici** pe fața de sus (un plan al etajului în care stă fața, tăiat la față și văzând în jos până la fundul cutiei) și **Creează plan de tavan aici** pe fața de jos (tăiat acolo, văzând în sus până la capac). Un plan e rotit cum e rotită cutia, așa că regiunea lui de decupare e conturul cutiei. Fiecare e un singur pas de anulare și se deschide imediat; e o vedere obișnuită, cu linia, adâncimea, domeniul de vedere și regiunea de decupare editabile ca la oricare alta, și nu devine niciodată planul etajului. Dacă muți cutia după aceea, vederea nu se mută.

![Clic dreapta pe o față a cutiei de secțiune: Creează secțiune aici, Creează fațadă aici](shots/section-box-views-menu.webp)

![Cutia de secțiune tăiată la planul parterului, cu fața de est trasă înăuntru](shots/section-box.webp)

![Aceeași cutie cu Hașuri: tăieturile cum le desenează planșa](shots/section-box-hatches.webp)

### Câte un etaj

Ca să te uiți în interiorul clădirii, arată doar unele dintre etajele ei. Clic dreapta pe un nivel în navigator și alege **Arată doar acest nivel în 3D** sau **Arată acest nivel și cele de dedesubt în 3D**, ca să vezi clădirea tăiată la acel nivel. Nivelul devine cel activ, iar vederea 3D urmează nivelul activ: dă clic pe alt nivel în navigator ca să urci sau să cobori un etaj.

![Meniul de clic dreapta al unui nivel în navigator](shots/storeys-3d-menu.webp)

![Doar parterul în 3D](shots/storeys-3d.webp)

**Vedere → Etaje afișate** sau proprietățile vederii 3D stabilesc restul:

- **Arată**: toate etajele, etajele bifate, doar etajul activ sau etajul activ și cele de dedesubt.
- **Fără etaj**: ce nu stă pe niciun etaj (amplasamentul, terenul, fișierele legate) se arată sau se ascunde.
- **Secționat deasupra nivelului**: modelul e tăiat la atât deasupra celui mai înalt etaj afișat, la început 1,20 m, cum îl taie un plan. Fiecare element tăiat acolo e închis pe tăietură, strat cu strat, în materialele lui, ca o secțiune arătată în 3D.

![Parterul tăiat la 1,20 m: pereții închiși, strat cu strat](shots/storeys-3d-cut.webp)

Etajele ascunse nu se desenează și nu le poți selecta, încadra sau călca pe ele. Ce taie o tăietură (cea de deasupra etajelor afișate, o secțiune arătată în 3D, cutia de secțiune) nu mai e nici în calea plimbării: treci pe lângă partea de sus a unui perete pe care tăietura a înlăturat-o, iar capacele de pe tăietură închid ce deschide ea. **Fișier → Exportă 3D…** ia vederea 3D așa cum o arată (vezi [Import și export](import-export.md)). O vedere 3D salvată își păstrează propria alegere. Eticheta **Etaje** din josul vederii 3D spune ce se vede; **×** de pe ea arată din nou toate etajele.

### Fără finisaje sau doar miezurile

O vedere 3D poate arăta doar structura clădirii, cum o arată un plan de structură. În proprietățile vederii 3D (fără nimic selectat) sau în **Vedere → Setările vederii** cu vederea 3D în față, câmpul **Afișare parțială a structurii** arată:

- **Întregul model**: pereții, planșeele și fundațiile cum sunt construite;
- **Fără finisaje**: fără straturile din materiale de finisaj (tencuială, vopsea, faianță, gresie, rigips, pardoseli sau un material cu categoria Finish în Manage → Materials); izolația rămâne;
- **Doar miezul**: doar stratul marcat ca miez (zidăria, placa de beton);
- **Doar miezul elementelor portante**: miezurile elementelor portante, și numai ele (vezi [Afișare parțială a structurii](#afișare-parțială-a-structurii)).

![O casă în 3D doar cu miezul: pereții sunt zidăria lor, planșeele placa lor](shots/layers-3d-core.webp)

Fiecare strat păstrat rămâne un solid închis, în materialul lui, așa că o tăietură sau cutia de secțiune îl închide ca înainte. Ușile și ferestrele rămân în golurile lor; un șpalet finisat dispare odată cu finisajele peretelui. O vedere 3D își ia straturile din stilul ei, ca un plan: cu **Disciplina** Structure arată doar miezurile; din **Afișare parțială a structurii** alegi altfel, iar butonul de lângă câmp o întoarce la stil. Eticheta **Straturi afișate** din josul vederii 3D spune ce lipsește; **×** de pe ea arată din nou toate straturile. Straturile ascunse nu se selectează și nu te opresc la plimbare, iar **Fișier → Exportă 3D…** cum o arată vederea exportă aceleași straturi.

### Plimbare printr-o încăpere

Într-un plan, clic dreapta într-o încăpere și alege **Plimbă-te în 3D**. Vederea 3D te pune în încăpere, la 1,60 m deasupra pardoselii, privind de-a lungul laturii ei celei mai lungi.

![Meniul de clic dreapta al unei încăperi în plan](shots/room-walk-menu.webp)

![În camera de zi](shots/room-walk.webp)

- Trage cu butonul stâng ca să privești în jur.
- <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> sau săgețile te poartă înainte, înapoi și în lateral. Ține <kbd>Shift</kbd> ca să alergi. <kbd>Spațiu</kbd> sare.
- Rotița mouse-ului face un pas înainte sau înapoi.

Mergi cum ar merge un om. Pereții, stâlpii, mobilierul și ferestrele închise te opresc, iar tu aluneci de-a lungul lor. Stai pe pardoseli, urci și cobori scări și rampe și cazi dacă pășești peste o margine. Ușile îți sunt deschise: treci prin golurile lor. Te oprește doar ce desenează vederea 3D: elementele ascunse, etajele pe care nu le arată și ce taie tăieturile ei nu-ți stau în cale.

![Spre ușa dormitorului](shots/room-walk-door.webp)

![Pe scară în sus](shots/room-walk-stair.webp)

**Zbor** din eticheta plimbării, sau <kbd>F</kbd>, te lasă să zbori: fără gravitație, treci prin pereți și planșee. <kbd>E</kbd> și <kbd>Q</kbd> urcă și coboară. Apasă din nou <kbd>F</kbd> ca să mergi; cobori pe pardoseala de sub tine.

Tastele plimbării (<kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd>, <kbd>Q</kbd>, <kbd>E</kbd>, <kbd>F</kbd>) se iau după locul lor pe tastatură, ca în jocuri, nu după litera scrisă pe ele: pe o tastatură QWERTZ sunt aceleași taste, pe AZERTY sunt <kbd>Z</kbd> <kbd>Q</kbd> <kbd>S</kbd> <kbd>D</kbd> pentru mers și <kbd>A</kbd> și <kbd>E</kbd> pentru urcat și coborât în zbor.

<kbd>Esc</kbd> sau **Ieși din plimbare** aduce înapoi camera pe care o aveai.

### Realist, cu soarele

Vedere → **Calitate afișare** stabilește cum se desenează vederea 3D, pe acest calculator:

- **Desen**: paleta planșei și o lumină egală, cum a desenat Lapin dintotdeauna. Rapid pe orice calculator.
- **Mediu**: umbrele soarelui, umbră în colțurile unde se întâlnesc fețele și lumină din cer.
- **Realist**: cerul în spatele modelului și un teren sub el (unde proiectul nu are teren), și sticlă prin care trece lumina. Pentru prezentări, pe o placă grafică bună.
- **Diagramă**: volume moi, ca o machetă din carton, cu umbrele line ale soarelui și muchii subțiri, gri deschis, pe fundal luminos. Pentru studii de volumetrie (vezi *Afișarea ca diagramă*, mai jos).

În toate modurile de afișare, vederea 3D desenează împreună elementele care arată la fel: fețele unui material și muchiile câtorva etaje pleacă spre placa grafică dintr-odată, nu element cu element, la fel contururile mobilierului curb și sticla ferestrelor, ușilor și mobilierului, oricare i-ar fi nuanța. Un turn de treizeci de etaje văzut întreg se rotește la fel de lin ca o casă. Nu se schimbă nimic din ce vezi sau selectezi: un element pe care îl selectezi, peste care treci cu mouse-ul, pe care îl ascunzi sau îl muți se desenează singur cât lucrezi cu el și se alătură celorlalte puțin după aceea.

Privite de departe, aceleași afișări lasă deoparte și ce oricum nu s-ar distinge: muchiile elementelor mici (ferestre, uși, mobilier) când au pe ecran doar câțiva milimetri și elementele de doar câțiva pixeli. Pereții, planșeele și fațadele își păstrează muchiile, așa că clădirea își păstrează conturul și etajele. Când te apropii, totul se desenează din nou; ce selectezi sau ce ai sub mouse își păstrează mereu toate muchiile, iar cât timp elementele sunt izolate sau vederea e tăiată de o cutie de secțiune nu se lasă nimic deoparte. **Precizia afișării** (Setările proiectului → **Proiect**, sau butonul din Vedere → **Calitate afișare**) hotărăște cât: **Rapid** lasă deoparte puțin mai mult, **Echilibrat** (implicit) cum e descris, **Precis** desenează tot, la orice distanță.

Cât timp camera se mișcă, o vedere cu mulți pixeli de umplut (Mediu și Realist, cu umbre, umbrire în colțuri și reflexii, pe un ecran mare sau Retina) poate desena mai puțini, ca să se rotească în continuare fluid: Vedere → **Calitate afișare** → *Rezoluție în mișcare* este **Automat** implicit. Vederea e atunci puțin mai moale cât se rotește, orbitează, se deplasează, face zoom sau mergi prin ea, doar când cadrele vin încet, cel mult până la jumătate din densitatea ecranului; de îndată ce camera se oprește, se desenează încă o dată la rezoluția întreagă. Unde vederea se rotește deja fluid nu se schimbă nimic. O vedere nemișcată, imaginile, randările, videoclipurile și exporturile sunt mereu la rezoluția întreagă. Alege **Oprit** ca să păstrezi rezoluția întreagă și în mișcare. Se păstrează pe acest calculator.

Un model mare (un bloc cu multe etaje, mii de elemente) poate fi ținut în loc de ce trimite vederea plăcii grafice la fiecare cadru, nu de pixelii ei: Vedere → **Calitate afișare** → *Efecte în mișcare* este **Automat** implicit. Cât timp camera se mișcă, vederea lasă deoparte umbrirea din colțuri și strălucirea, iar reflexiile și lumina reflectată în încăperi așteaptă (imaginile deja făcute se păstrează); când cadrele tot se fac greu, desenează și elementele mici de departe cum face precizia **Rapid**. De îndată ce camera se oprește desenează din nou totul, așa că o vedere nemișcată este aceeași imagine ca atunci când setarea e pe **Oprit**. Se păstrează pe acest calculator.

O fereastră mare nu mai umple memoria grafică: Vedere → **Calitate afișare** → *Memorie pe ferestre mari* este **Automat** implicit. Vederea 3D își ține zonele de memorie (pânza cu eșantioanele ei și, în Medie, Realistă și Diagramă, umbrirea din colțuri și strălucirea) la mărimea ferestrei în pixeli, așa că o fereastră foarte mare pe un ecran Retina putea lua peste un gigaoctet, oricare ar fi modelul. Pe o astfel de fereastră vederea se desenează acum la o densitate puțin sub cea a ecranului, ca memoria ei să rămână în jur de 1 GB; până la o fereastră de circa 2000 × 1200 de puncte se desenează la densitatea întreagă, iar vederea Desen, care costă mai puțin, aproape întotdeauna. **Densitate întreagă** desenează mereu la densitatea ecranului. Planșele, randările și exporturile nu se desenează niciodată la o densitate mai mică. Se păstrează pe acest calculator.

O vedere lentă se poate măsura în loc să fie ghicită: Vedere → **Calitate afișare** → *Stare de performanță* → **Arată starea de performanță în vederea 3D** pune un mic panou în colțul vederii 3D, cu cadrele pe secundă, timpul dintre cadre (media și cele mai lente 5 %), timpul în care pagina desenează un cadru (*CPU*), timpul plăcii grafice (*GPU*, acolo unde browserul oferă cronometrul; altfel scrie n/a: se măsoară de la prima la ultima comandă a cadrului pe placă, inclusiv timpul în care placa așteaptă comenzile, deci un cadru cu multe apeluri de desenare arată aproape cât *CPU*, iar munca plăcii însăși e doar când e cu mult sub *CPU*; o spune și eticheta lui), apelurile de desenare, triunghiurile, liniile și punctele desenate, geometriile și texturile ținute câte elemente are proiectul, câte sunt îmbinate și câte desenate ca instanțe, *cadrele lungi* (peste 100 ms din ultimele 120 și câte dintre ele au trecut mai mult în afara desenării: altă muncă a paginii, printre care pauzele de eliberare a memoriei, pe care *CPU* nu le numără) și, în aplicația desktop și în browserele Chromium, memoria paginii (*JS heap*). Se păstrează pe acest calculator, măsoară doar cât e pornită și nu costă nimic când e oprită. Vederea desenează la cerere, deci cifrele urmează camera: rotește modelul ca să le vezi. **Exportă jurnalul de performanță** (în panou, în acel dialog și în Ajutor → Despre) salvează un mic fișier JSON cu placa grafică, sistemul, setările de afișare, numerele și statisticile ultimelor 300 de cadre (cu timpul fiecăruia în afara desenării, cadrele lungi și memoria paginii, cu eliberările văzute): nimic despre tine sau proiectul tău (fără nume, căi sau id-uri). Atașează-l la o raportare despre o vedere lentă.

Piesele unui tip de mobilier, și ușile și ferestrele construite la fel (același tip, aceeași mărime, mână și același perete), se desenează ca niște copii ale aceleiași forme: Lapin trimite forma o singură dată și locul fiecărui element, iar vederea 3D desenează deodată toate copiile de același material. Mobilierul, ușile și ferestrele unui bloc înalt se deschid astfel mai repede și se rotesc mai ușor; fiecare se alege, se selectează, se ascunde, se colorează și se mută în continuare singur, iar planurile, secțiunile, extrasele și exporturile construiesc în continuare fiecare element unde stă. O textură pe o piesă, pe foaia unei uși sau pe un toc stă pe elementul însuși și se rotește cu el, ca pe o piesă plasată. O ușă sau o fereastră dintr-un perete înclinat sau curb se desenează singură.

![O casă în vederea realistă](shots/view-realistic.webp)

#### Afișarea ca diagramă

Alege **Diagramă** în Vedere → **Calitate afișare**, apoi cum se colorează:

- **Model alb**: fiecare element într-un alb-gri deschis, ca o machetă din carton.
- **Pastel pe categorii**: pereții, planșeele și pardoselile, acoperișurile, stâlpii și grinzile, ușile și ferestrele, terenul și amplasamentul, vegetația și mobilierul, și tot restul primesc fiecare un pastel estompat.

![O casă ca model alb](shots/view-diagram-white.webp)

![Aceeași casă în pastel pe categorii](shots/view-diagram-pastel.webp)

![Pastel pe categorii la prânz](shots/view-diagram-noon.webp)

Afișarea 3D schimbă doar ecranul: desenele, planșele, PDF-ul, exporturile și modelul își păstrează culorile, afară de o vedere desenată ea însăși ca diagramă (mai jos). O culoare pe care o stabilești pentru un element în **Vizibilitate / Grafică** rămâne cea care contează, așa că poți accentua câteva lucruri (terenul în verde, o clădire evidențiată); sticla rămâne transparentă, iar selecția se luminează ca de obicei. Pastelurile se modifică în **Preferințe → Aspect → Culorile diagramei** (o culoare pe categorie, **Culorile implicite** le pun la loc; fiecare schimbare e un pas de anulare). Pastelurile se păstrează în proiect, deci planurile, secțiunile și fațadele desenate ca diagramă (mai jos) tipăresc aceleași culori pe orice calculator; alegerea între Model alb și Pastel pentru 3D se păstrează pe acest calculator. Lumina e neutră și egală, așa că o față întoarsă de la soare rămâne luminoasă, iar umbrele rămân line; afișarea nu are texturi (fotografia unui teren, imaginea unui material), doar culorile plate, iar o siluetă decupată își păstrează conturul în culoarea ei. Nu are lămpi și nici noapte, și nu oferă Render.

#### Aspectul de diagramă în planuri, secțiuni și fațade

Un plan, o secțiune sau o fațadă se pot desena cu același aspect, pentru prezentări și documente pentru client care se potrivesc cu 3D-ul: în **Vedere → Setările vederii** (sau în proprietățile vederii), pune **Diagramă** pe **Model alb** sau **Pastel pe categorii**. Se alege vedere cu vedere, deci un plan poate rămâne desen tehnic, iar fațadele lui pot fi diagrame; un stil de vedere o poate spune pentru toate vederile lui (**Gestionare → Stiluri de vedere**, coloana **Diagramă**), iar butonul de lângă câmp întoarce vederea la stilul ei.

- Ce taie vederea se umple cu culoarea categoriei (alb-griul deschis al modelului alb, sau pastelul), fiecare element o singură arie moale: straturile unite, fără hașură, fără linia membranei.
- Ce vede se umple la fel: fețele de dincolo de tăietură ale unei fațade sau secțiuni, iar într-un plan planșeele, terenul și celelalte elemente văzute sub planul de secționare, unde nu le ascunde nimic mai apropiat.
- Contururile sunt subțiri și deschise: tăietura 0,25 mm în gri mediu, ce se vede 0,13 mm în gri deschis. **Stilurile obiectelor** ale proiectului (creioanele desenului tehnic) nu se aplică.
- Hașurile suprafețelor, ale planșeelor și ale finisajelor de pardoseală ale încăperilor sunt oprite: umplerile le iau locul. Bifează-le în setările proprii ale vederii ca să se deseneze peste umpleri.
- O culoare pe care o stabilești pentru vedere în **Vizibilitate / Grafică** câștigă în fața paletei: umplerea sau culoarea liniilor unei categorii, culoarea unui filtru, grafica proprie a unui element, culoarea unei faze. Încăperile, adnotările, cotele și etichetele se desenează ca înainte.

Planșele, PDF-ul, SVG-ul și DXF-ul tipăresc exact ce arată vederea. O vedere pe **oprit** (implicit) se desenează exact ca înainte.

Soarele e al vederii 3D: unde stă pentru locul proiectului (Gestionare → **Amplasament**) în ziua vederii, la ora ei. Vedere → **Soare și umbre** stabilește ziua (echinocțiul și solstițiile sunt la un clic) și ora vederii 3D din față, rulează ziua și aprinde soarele și în vederea de desen. Fiecare vedere 3D salvată își păstrează soarele cu ea în proiect, ca în Revit și Archicad: o vedere de dimineață și una de seară a aceluiași model. O vedere care nu și-a ales ziua sau ora arată valorile implicite ale proiectului, puse în Setările proiectului → **Proiect** → **Soarele implicit** (sau cu **Fă-le valorile implicite ale proiectului** din Soare și umbre); fără ele, azi la 14:00. Ziua rulată doar se arată: se păstrează ora la care se oprește. Fără sistem de coordonate și punct de reper, locul e Bucureștiul. Fusul orar urmează longitudinea locului, cu ora de vară europeană în Europa.

![Soare și umbre](shots/sun-dialog.webp)

#### Cer și peisaj

În vederea Realistă și în randările ei, cerul poate avea nori, iar orizontul un peisaj. Le alegi la **Cer și peisaj** în Vedere → **Soare și umbre** (sau în Vedere → **Calitate afișare**, cu Realist ales):

- **Cer**: **Cer senin** (ca până acum), **Nori răzleți**, **Înnorat**, **Acoperit** sau **Imagine proprie**. Norii urmează soarele: părțile lor însorite sunt luminoase, dedesubturile gri, iar discul soarelui pălește în spatele lor. Slăbesc și lumina soarelui, deci umbrele se înmoaie pe măsură ce cerul se închide; un cer acoperit nu lasă aproape deloc, iar expunerea se deschide puțin, cum ar face un aparat foto. Butonul de lângă listă desenează alți nori cu aceeași acoperire.
- **Orizont**: **Niciunul**, **Dealuri**, **Margine de pădure** sau **Munți**, desenate de Lapin (butonul de lângă listă desenează altul de același fel), sau **Imagine proprie**. **Ceața** pierde crestele îndepărtate în culoarea cerului; **Rotire** întoarce peisajul în jurul orizontului.

Peisajul e departe: rămâne pe loc când te plimbi în jurul modelului, ca dealurile adevărate. Nu face parte din model: nu se selectează, o secțiune nu-l taie, iar exporturile, desenele și cantitățile îl lasă deoparte. Imaginea ta poate fi o panoramă (2 : 1 pentru un cer întreg; 4 : 1 sau mai lată pentru un peisaj de jur împrejurul orizontului) sau o fotografie, PNG sau JPEG; o fotografie mai îngustă se repetă în jurul orizontului, în oglindă ca să se îmbine cu ea însăși, iar partea ei de sus se pierde în cer. Un peisaj cu cerul decupat (un PNG transparent) se potrivește cel mai bine. Imaginile se păstrează în proiect, la fel și alegerea, deci oricine deschide proiectul vede același cer; un proiect care n-a ales păstrează cerul senin și niciun peisaj. Reflexiile și randarea arată aceiași nori și dealuri. Desenul, Mediul și Diagrama nu le arată niciodată.

![Nori răzleți deasupra dealurilor în vederea realistă](shots/sky-scattered-hills.webp)

![Un cer acoperit deasupra unei margini de pădure: lumină moale, aproape fără umbre](shots/sky-overcast-forest.webp)

![Aceeași casă randată sub nori răzleți, cu munți la orizont](shots/sky-render.webp)

![Cer și peisaj în Soare și umbre](shots/sky-dialog.webp)

Un material cu un **set de texturi** sau cu hărți proprii (Gestionare → **Materiale** → Aspect 3D, vezi [Seturi de texturi](materials.md#seturi-de-texturi)) își arată relieful, părțile lucioase și mate și umbra din rosturi în vederile Mediu și Realist. Un soare jos de-a lungul unui zid le arată cel mai bine: rosturile intră în umbră, iar cărămizile prind lumina. Același zid, întâi cu textura de cărămidă pe care Lapin o desenează singur, apoi cu setul **Cărămidă roșie**:

![Un zid de cărămidă sub un soare jos de seară, cu textura de cărămidă desenată de Lapin](shots/texture-wall-before.webp)

![Același zid cu setul Cărămidă roșie: relief, rugozitate și umbră în rosturi](shots/texture-wall-after.webp)

Vederea realistă își ia câteva cifre (umbra din colțuri, calitatea umbrelor, culoarea soarelui) din [BimGo](https://github.com/aussieBIMguru/BimGo), de Aussie BIM Guru (MIT-0).

### Lumini și noaptea

În vederile Mediu și Realist corpurile de iluminat luminează modelul: o **lumină** MEP (vezi [MEP](mep.md#noduri)), o lampă din biblioteca de mobilier după ce îi dai date de lumină, și tot ce e făcut dintr-un material care **Luminează** (Gestionare → **Materiale** → Aspect 3D, lângă **Strălucește**). Selectează unul și secțiunea lui **Corp de iluminat** din proprietăți spune ce lumină dă:

- **Fel**: un **punct** care luminează în toate direcțiile (un bec gol), un **spot** cu **Unghiul fasciculului** (lumină plină înăuntru) și **Unghiul câmpului** (nicio lumină dincolo), sau un **panou** care luminează din fața lui, de mărimea lui sau a corpului.
- **Flux luminos** în lumeni, cum îl dă producătorul, și **Temp. de culoare** în kelvini (2700 K o lampă caldă, 4000 K neutru, 6500 K lumina zilei); cercul arată culoarea.
- **Distribuție**: a felului ales, una din cele cinci ale Lapin (spot încastrat îngust și mediu, proiector larg, iluminare de perete, pendul care luminează în sus și în jos), sau **fișierul IES** al unui producător (LM-63, tip C) adus cu butonul de lângă; fișierul rămâne în proiect.
- **De la** (sub corp, mijlocul lui, aproape de vârf ca într-un abajur), **Îndreptat** (jos sau sus) și **Pornit**.

Pe un corp cu tip, datele sunt ale tipului, deci toate corpurile tipului luminează la fel; **Pornit** e al fiecărui corp. O lumină pusă din fila MEP pornește cu 1000 lm și 3500 K; corpurile puse în proiecte mai vechi și orice element fără date nu luminează până nu le dai date (**Fă-l sursă de lumină**). Exportul IFC duce datele ca **Lapin_Light** și ca surse de lumină IFC.

![Secțiunea Corp de iluminat a unei lumini](shots/light-properties.webp)

#### Lumini puse pentru randare

O lumină nu are nevoie de un corp de iluminat. Grupul *Iluminat* al filei **Randează** are, lângă **Soare și umbre**, un buton de lumini al cărui meniu are o **Lumină punctuală** (un clic: luminează în toate direcțiile), un **Spot** (clic unde este, apoi punctul pe care îl luminează; în 3D al doilea clic ia înălțimea a ce apeși) și o **Lumină de suprafață** (un panou de 0,6 × 0,6 m cu fața în jos, un clic). Bara le dă **Înălțimea**, **Fluxul luminos** și **Temperatura de culoare** înainte de clic. **Îndreaptă lumina** îndreaptă una deja pusă: o alegi, apoi punctul pe care să-l lumineze. O astfel de lumină nu e un element MEP și nu se exportă în IFC: planurile o desenează ca simbol (un cerc cu un X, un cerc cu direcția lui, sau conturul panoului), în categoria **Lumini pentru randare** din Vizibilitate/Grafică, vederea 3D ca câteva linii, iar vederea în direct, randările și exporturile GLB o folosesc ca pe orice corp. Secțiunea ei **Corp de iluminat** are aceleași câmpuri, cu **Rotația** și **Înclinarea sub orizontală** (90°: drept în jos) în proprietăți; se mută, se rotește și se copiază ca orice element.

![Un spot pus pentru randare, îndreptat spre o masă](shots/light-placed.webp)

**O piesă care luminează.** Ca să lumineze doar becul unei lămpi importate, dă piesei un material care **Luminează**: pune **Nivel de selecție** pe **Piesă** (sau apasă pe lampă în 3D și apoi <kbd>Alt</kbd>+<kbd>↓</kbd>) și alege materialul în câmpul **Material** al piesei (**Proprie** îl readuce). Restul lămpii își păstrează materialul și se schimbă doar acea lampă, chiar dacă altele au același corp. În Gestionare → **Materiale**, **Cum luminează** spune cum dă lumina un material care luminează: **Jos** și **Sus** (implicit, dintr-un punct al piesei), **Lateral** (după rotația elementului), **De-a lungul feței** (încotro privesc fețele piesei, pentru un panou plat) sau **De pe toată suprafața**: lumenii se împart pe fețele piesei, așa că o randare arată chiar becul ca sursă, iar vederea în direct luminează din mijlocul lui. Un bec mic luminat de pe toată suprafața are nevoie de mai mult timp ca randarea să se curețe de grăunte decât un punct.

**EULUMDAT.** Butonul de lângă **Distribuție** citește și fișierul **EULUMDAT** al unui producător (`.ldt`, formatul european): intensitățile, toate cele patru simetrii, lumenii și temperatura de culoare, pe care o setează.

Pune o oră după apus în Vedere → **Soare și umbre** și vederea arată noaptea: cerul devine albastru închis, cu stele, soarele se stinge și expunerea se deschide, deci camerele sunt luminate de lămpile lor. Ziua, aceleași lămpi abia se văd lângă lumina zilei, cum e și în realitate.

![O sufragerie noaptea, luminată de două spoturi în tavan, un pendul și un spot pe colțul din fund](shots/lights-night.webp)

![Aceeași cameră la ora 13:00](shots/lights-day.webp)

Vedere → **Calitate afișare** are, pentru Mediu și Realist, **Expunerea** camerei (trepte mai luminos sau mai întunecat decât expunerea automată) și **Balansul de alb** (automat: lumina zilei ziua și 4000 K noaptea, ca lămpile calde să rămână calde; sau o temperatură aleasă de tine). Amândouă se păstrează pe acest calculator.

Vederea desenează întâi luminile cele mai apropiate de tine și de ce privești, câteva cu umbre, celelalte fără, și niciuna mai departe de 30 m (Mediu) sau 60 m (Realist); colțul din dreapta jos spune câte (*12 / 48 lumini, 4 cu umbre*). O lumină desenată fără umbre luminează doar încăperea în care stă (încăperile puse în model, vezi Încăperi): nu luminează prin perete încăperea vecină, nici pardoseala de deasupra. O lampă în afara oricărei încăperi, sau într-un model fără încăperi, luminează cât ajunge.

Vedere → **Calitate afișare** are și **Strălucire** (un halou moale în jurul lămpilor noaptea, al soarelui și al sclipirilor lui, ca prin obiectivul unui aparat foto; niciodată în jurul unui perete în soare sau al cerului) și **Lumina reflectată**: **De la lămpi** (implicit), **De la soare, cer și lămpi** sau **Oprit**. Cu ea pornită, lumina pe care o aruncă înapoi pardoselile, pereții și tavanele luminează și ea încăperea: tavanul de deasupra spoturilor nu mai e întunecat, iar corpurile de iluminat strălucesc. Lapin o măsoară în câteva puncte în fiecare încăpere din apropiere (cam unul la 1,5 m), câteva odată, când se schimbă lumina sau modelul, niciodată cât te miști, deci imaginea stă pe loc. **De la lămpi** adaugă doar lumina reflectată a lămpilor, deci un proiect fără lămpi arată ca înainte; **De la soare, cer și lămpi** ia și lumina zilei prin ferestre: o încăpere e luminată de ferestrele ei și mai întunecată departe de ele, în loc să fie luminată cât cerul de afară. Are nevoie de încăperi; o placă grafică slabă primește mai puține puncte, mai rare. Setările rămân pe acest calculator. O [randare](render.md) urmărește în continuare exact fiecare lumină, fiecare cu umbra ei, reflectată de câte ori se reflectă.

![O sufragerie noaptea: tavanul luminat de lumina aruncată înapoi de pardoseală, corpurile de iluminat strălucind](shots/live-light-night.webp)

![Aceeași încăpere cu Strălucirea și Lumina reflectată oprite](shots/live-light-before.webp)

În **Mediu** și **Realist** umbrele soarelui ajung peste tot amplasamentul: Vedere → **Calitate afișare** → **Umbre de soare** e **Automat** implicit și le desenează în două hărți, una clară în jurul a ce privești (ca înainte) și una mai grosieră peste restul modelului, așa că și clădirile depărtate ale unui amplasament mare își aruncă umbrele, în loc de niciuna. Cât rotești în jurul modelului amândouă rămân pe loc, deci nu se desenează din nou la fiecare rotire. **Cascade clare** le face pe amândouă mai clare, pentru o placă grafică bună; **Doar lângă cameră** păstrează harta unică în jurul a ce privești. O placă grafică slabă păstrează harta unică, dacă nu alegi cascadele. Setarea rămâne pe acest calculator.

![Un turn și vecinii lui în vederea realistă, fiecare clădire cu umbra ei](shots/view-sun-cascades.webp)

### Reflexii

În vederile Mediu și Realist o pardoseală lucioasă, un blat lustruit sau un metal reflectă camera în care se află: ferestrele ei acolo unde sunt ferestrele, mobilierul, petele de soare, lămpile noaptea. Lucios înseamnă un material cu **Rugozitate** sub 0,3 sau cu **Metalicitate** peste 0,3 (Gestionare → **Materiale** → Aspect 3D); cu un set de texturi rugozitatea înmulțește harta setului, deci un parchet de stejar lăcuit e setul de stejar cu rugozitatea în jur de 0,15. Sticla își păstrează aspectul. Un proiect cu toate materialele mate arată ca întotdeauna.

Reflexia vine din [camerele](rooms.md) proiectului: fiecare cameră în care e ceva lucios primește o *sondă*, camera văzută de la 1,70 m deasupra pardoselii, iar o cameră mai lungă de 12 m câte una la 8 m. Reflexiile sunt potrivite pe cutia camerei, deci o fereastră se reflectă în pardoseala din fața ei, nu undeva în cer, și trec peste un perete sau un gol de ușă în cele ale camerei vecine pe vreun metru. O față lucioasă din afara oricărei camere (o terasă, un model fără camere) reflectă un studio moale, ca înainte. Sondele se fac din modelul așa cum e, nu se salvează: la câteva cadre după ce deschizi vederea, schimbi modelul, muți soarele sau aprinzi o lumină, reflexiile se desenează din nou, întâi camera cea mai apropiată; până atunci rămân cele vechi.

![Sufrageria cu parchetul de stejar mat](shots/reflections-before.webp)

![Același parchet lăcuit (rugozitate 0,15): reflectă camera, petele de soare strălucesc](shots/reflections-after.webp)

![Aceeași cameră la amurg, sub lămpile ei, cu sonda refăcută pentru noapte](shots/reflections-dusk.webp)

Fiecare sondă e desenată cu luminile, soarele și cerul vederii, și vederea ține până la 10 camere apropiate de tine deodată (6 în Mediu; mai puține și mai mici pe o placă grafică slabă). Sunt aproximări live: o reflexie e exactă doar pe pereții camerei, iar o față lucioasă nu reflectă celelalte fețe lucioase. O [randare](render.md) urmărește exact fiecare reflexie, inclusiv oglinzile și sticla.

## Modelare în 3D

Vederea 3D e un loc în care modelezi, nu doar privești: elementele se mută și se copiază acolo ca în plan, prinse de colțurile, muchiile și fețele celorlalte elemente.

### Mutare și copiere în 3D

Selectează elementele, apoi **Move** (M) sau **Copy** (CO) cu vederea 3D în față. Dă clic pe punctul de bază: un colț, o muchie sau o față a ceea ce muți. Cursorul spune de ce se prinde: **Endpoint** (capăt), **Midpoint** (mijloc), **On edge** (pe muchie), **On face** (pe față), sau **On level** (pe nivel) în gol; ce stă în spatele feței de sub cursor nu e luat. Liniile unui DXF importat, arătate în 3D, prind și ele, la fel axele rețelei și liniile de ghidaj ale ruletei (**On guide**, pe ghidaj), cu intersecțiile lor între ele și cu muchiile elementelor (**Intersection**, intersecție). Apoi dă clic unde ajunge, de exemplu pe colțul unei plăci: selecția urmează cursorul în 3D, și în sus și în jos, și e pusă acolo. Din punctul de bază se deduc axele roșie, verde și albastră când cursorul merge de-a lungul uneia; → ← ↑ blochează axa roșie, verde sau albastră (aceeași tastă eliberează), iar Shift ține axa dedusă. Cu o axă blocată, un colț peste care treci e adus pe axă, ca mutarea să se alinieze cu el fără să ajungă acolo.

Scrie o valoare oricând, fără să dai clic într-o căsuță: o lungime merge pe direcția cursorului (1200), iar dx,dy sau dx,dy,dz e chiar deplasarea (0,0,450 ridică cu 450 mm). Enter o aplică, Esc anulează. Copy copiază mai departe din același punct de bază până la Enter sau Esc. <kbd>Ctrl</kbd>, apăsat și lăsat singur, trece o mutare în copiere și înapoi, ca în SketchUp. După o copie, scrie `*5` (sau `5x`) și apasă Enter pentru cinci copii în total, în șir, la acel pas, sau `/5` pentru cinci împărțite egal până la copie: un singur pas de anulare.

Ce are o cotă proprie urcă sau coboară cu mutarea: baza unui perete, a unui stâlp sau a unui obiect, baza și vârful unei scări (urcarea ei rămâne), vârful unei grinzi, decalajul de sus al unei plăci, cosoroaba unui acoperiș; un solid Studio primește un pas de mutare. O ușă sau o fereastră alunecă de-a lungul peretelui ei.

Ce stă pe nivelul lui (un perete, o scară, un stâlp, o placă, o grindă, o balustradă, un acoperiș, o piesă de mobilier, o ușă sau o fereastră) își păstrează nivelul când mutarea se prinde de la un punct la altul: ajunge acolo doar în plan, așa că o scară mutată de colțul ei de sus pe colțul unei plăci nu urcă cei câțiva centimetri dintre structura scării și finisajul plăcii (vârful scării ajunge deja la fața finisajului nivelului la care urcă). Ca s-o muți în sus sau în jos, urmează sau blochează axa albastră (↑), ori scrie dx,dy,dz; eticheta spune când nivelul e păstrat. Fără nimic selectat, Move și Copy cer elementele: dă clic pe ele în 3D, apoi Enter.

O tragere în 3D rotește întotdeauna vederea, chiar și când cursorul e pe un element. Ca să muți un element selectat trăgându-l, apasă pe el și ține-l pe loc o clipă (cursorul devine cursor de mutare), apoi trage: se mută la fel, din punctul apăsat, prins, și rămâne unde îl eliberezi. **View → Drag to move in 3D** oprește asta, ca o tragere pe selecție să rotească vederea chiar și după așteptare.

#### Manipulatorul

Un manipulator stă pe selecția din 3D, în mijlocul a ce e selectat. E un plus: grip-urile, Move și Rotate rămân cum sunt. **Unde apare** alegi tu, în **View → Gizmo** (prima intrare, **Gizmo: next mode**, le parcurge; și în **Preferences → Mouse**), sau cu butonul **Gizmo** de lângă **Display** pe bara vederii 3D, care spune modul și trece la următorul la fiecare clic:

- **În Studio** (implicit): pe fila Studio, când toate elementele selectate sunt solide Studio, și pe o muchie sau un colț ales.
- **Mereu**: pe orice selecție din 3D.
- **Oprit**: niciodată pe o selecție. **Move**, **Copy** și **Rotate** își arată totuși mânerele lor (mai jos).

Un manipulator pornit înainte de această alegere rămâne **Mereu**; unul oprit se citește **În Studio**. **Gizmo: next mode** (View → Gizmo) nu are tastă implicită: dă-i una în **Keyboard shortcuts**.

- **Săgețile roșie, verde și albastră** mută selecția pe X, Y sau Z; **pătratele** dintre două săgeți o mută în planul lor. Un colț, un mijloc sau o intersecție a modelului de lângă cursor dă punctul mutării, altfel pasul de prindere al grilei o rotunjește.
- **Inelele** o rotesc. Inelul albastru (în jurul verticalei) rotește orice element, ca Rotate; inelele roșu și verde și **cuburile mici albe** care o scalează (pe o axă sau în toate direcțiile, cu cubul dintre săgețile roșie și verde) apar când toate elementele selectate sunt solide Studio: fiecare rotire sau scalare devine un pas al solidului (**Rotate**, **Scale**), în lista pașilor lui, refăcut când se schimbă schița. Ține <kbd>Shift</kbd> ca rotirea să meargă din 15 în 15° și scalarea din zecime în zecime.
- **Trage o săgeată** (sau un pătrat) ca să muți de-a lungul ei, live, cu agățări; eliberezi și mutarea e făcută, un singur pas de undo, iar **Adjust last operation** se deschide cu distanța. **În timp ce tragi, tastează o valoare** (ca în Blender): `500`, `-1.2`, `50cm`, `1.5 m` pentru o săgeată, `a, b` pentru un pătrat. Apare lângă manipulator și fixează distanța exactă de-a lungul săgeții (una negativă merge invers), oricare ar fi partea în care e mouse-ul. <kbd>Enter</kbd> face mutarea, <kbd>Backspace</kbd> corectează valoarea, <kbd>Esc</kbd> sau un clic dreapta renunță și pune totul înapoi. Caseta arată unitatea pe care o înseamnă un număr simplu, cea a proiectului (`mm`, `m`, `ft`), `°` pentru un inel și `×` pentru o scalare, așa că `1.5` într-un proiect în milimetri se citește `1.5 mm`; scrie după număr propria unitate (`1.5m`, `150 cm`, `1500mm`, `2'6"`) și cea afișată dispare.
- **Dă clic pe o săgeată** fără să tragi și devine **axa activă**: e desenată aprins, axa ei lungă și punctată prin pivot, celelalte estompate, și rămâne așa. Acum tastează o distanță și <kbd>Enter</kbd> ca să muți de-a lungul ei, sau pornește **Move** (<kbd>M</kbd>, Move din ribbon): Move începe deja ținut pe acea axă, deci valoarea tastată merge pe ea. Clic din nou pe aceeași săgeată, sau <kbd>Esc</kbd>, o eliberează. Un pătrat merge la fel, cu două valori, `a, b`.
- Pentru un inel sau un cub de scalare, dă clic fără să tragi și scrie în căsuța care se deschide: grade pentru un inel (`90` culcă un solid Studio pe o parte), un factor sau un procent pentru scalare (`2`, `150%`). <kbd>Enter</kbd> aplică, <kbd>Esc</kbd> renunță.
- Săgețile se prind ușor: o bandă de vreo 18 pixeli de-a lungul fiecăreia și un vârf rotund iau clicul, peste model; cât timp indicatorul e pe manipulator, nimic de sub el nu se aprinde și nu se alege.
- Ține <kbd>Ctrl</kbd> când eliberezi ca originalul să rămână pe loc și să se facă o copie (mutări și rotiri în jurul verticalei).
- Trage **punctul alb** din mijloc ca să pui pivotul pe un punct al modelului (un colț în jurul căruia să rotești, de pildă) fără să miști nimic; un dublu clic îl pune înapoi în mijloc.
- **World**, **Local** și **Plane** de sub manipulator îl orientează pe axele modelului, pe direcția primului element (linia unui perete, rotirea unui obiect) sau pe planul de lucru Studio când e unul activ (Sketch on face, un plan de referință).

Fiecare tragere e un singur pas de undo.

**Move, Copy și Rotate îl folosesc și ele.** Pornește **Move** (M), **Copy** (CO) sau **Rotate** (RO) în vederea 3D cu ceva selectat, și manipulatorul stă pe selecție doar cu mânerele comenzii, indiferent de mod: săgețile și pătratele pentru Move și Copy, inelele pentru Rotate (cele roșu și verde unde elementul se poate roti așa, ca mai sus). Promptul spune *Alege o săgeată, un plan sau un inel, sau tastează X, Y ori Z; sau dă clic pe un punct de bază*.

- **Alege direcția:** dă clic pe o săgeată, un pătrat sau un inel; sau apasă <kbd>X</kbd>, <kbd>Y</kbd> ori <kbd>Z</kbd> ca să ții acea axă (<kbd>Shift</kbd>+<kbd>X</kbd>, <kbd>Y</kbd>, <kbd>Z</kbd> ține planul fără acea axă). Aceeași tastă încă o dată ține axa **Local** a manipulatorului, a treia oară dă drumul. Direcția ținută se desenează lungă și strălucitoare prin pivot, celelalte se estompează.
- **Dă valoarea:** mișcă mouse-ul și selecția urmează direcția ținută, cu agățările modelului, iar un clic o face; sau tastează o distanță (`a, b` într-un plan, un unghi pentru un inel) și apasă <kbd>Enter</kbd>. Ține <kbd>Ctrl</kbd> la clic ca să rămână o copie. La **Copy**, `*5` sau `/5` tastat după o copie face un șir, ca întotdeauna.
- Literele sunt ale manipulatorului doar cât căsuța și linia de comandă sunt goale, așa că un cuvânt pe care îl tastezi (precum **C** de la Copy în Move) sau o coordonată își păstrează literele.
- Un clic pe un punct al modelului e, în schimb, punctul de bază al comenzii, exact ca înainte. Planurile, secțiunile și planșele nu au manipulator; comenzile lor rămân neschimbate.

Fiecare e un singur pas de undo, iar **Adjust last operation** (Shift+F9) se deschide cu aceeași distanță sau același unghi.

![O săgeată apăsată: axa activă, o valoare tastată lângă manipulator](shots/gizmo-3d-active-axis.webp)

![Move ținut pe axa roșie: doar săgețile, axa ținută desenată lungă](shots/gizmo-3d-move-held.webp)

![Rotate ținut pe inelul vertical](shots/gizmo-3d-rotate-held.webp)

![O scară mutată în 3D de colțul treptei de sus pe colțul plăcii](shots/model-3d-move.webp)

### Elemente puse în 3D

Orice unealtă care ia puncte în plan merge și în vederea 3D: pereți, pereți cortină, plăci, acoperișuri, tavane, goluri în placă, camere, stâlpi, grinzi, fundații, balustrade, plinte, mobilier, lifturi, drumuri, plante și celelalte. Punctele merg pe nivelul activ: cursorul se prinde de model ca la mutare (colțul unei plăci, capătul unei grinzi, mijlocul unei muchii, liniile unui DXF), iar punctul e luat drept dedesubt, pe nivel; o linie punctată arată unde, când prinderea e mai sus sau mai jos. Punctele și conturul lor se desenează pe nivel pe măsură ce lucrezi: linia unui perete, conturul unei plăci care se închide înapoi pe primul punct, un arc prin al treilea punct. Din ultimul punct se deduc axele roșie și verde; → și ← le blochează.

Scrie o valoare oricând: o lungime pleacă din ultimul punct pe direcția cursorului (3000, sau 3000<30 cu un unghi), lățime,înălțime a unui dreptunghi din primul colț. Enter o aplică, închide o placă sau termină o balustradă; Backspace ia ultimul punct înapoi; Esc renunță la puncte, iar a doua oară oprește unealta. O tragere rotește în continuare vederea, deci poți să te învârți în jurul modelului între două clicuri. Cipul de jos spune pe ce nivel merg punctele.

Ușile și ferestrele se pun unde dai clic pe fața unui perete în 3D, în locul de-a lungul peretelui pe care l-ai ales.

![Un perete început pe colțul plăcii în 3D, cu axa verde dedusă din început](shots/model-3d-wall.webp)

### Mânere și componente în 3D

Mânerele unui element selectat (capetele unui perete, colțurile unei plăci) se trag în 3D ca în plan și se prind ca la Move: întâi un colț, apoi un mijloc, apoi o muchie la îndemână, apoi axele roșie și verde prin punctul de unde pleacă mânerul, apoi o față. Punctul e marcat și numit lângă cursor și luat la înălțimea mânerului. Scrie o lungime sau un unghi în timp ce tragi, ca în plan; Enter pune mânerul acolo.

Unele mânere există doar în 3D, fiecare cu o săgeată dublă mică ce arată încotro se mișcă:

- **vârful** unui perete selectat (la mijlocul muchiei de sus): trage-l în sus sau în jos. Un perete al cărui vârf merge la un nivel își schimbă **Decalajul vârfului**; un perete neconectat își schimbă înălțimea.
- cele două **fețe** ale unui perete selectat (la jumătatea înălțimii, pe fiecare parte): trage transversal ca să muți peretele lateral; pereții îmbinați cu el îl urmează. La un perete curb, mânerul feței schimbă raza și păstrează centrul.
- **fața de sus** a unei plăci selectate: trage în sus sau în jos ca să-i schimbi decalajul față de nivel (grosimea vine din tipul ei).
- **streașina** unui acoperiș selectat: trage în sus sau în jos ca să schimbi cosoroaba deasupra vârfului nivelului.

Mânerele acestea se prind de colțurile, mijloacele și muchiile altor elemente, iar cele ale fețelor și de fețele lor, așa că vârful unui perete poate fi dus la înălțimea altui element, iar fața lui aliniată cu altă față. În timp ce tragi, scrie o distanță și apasă <kbd>Enter</kbd>; când dai drumul, e un singur pas de anulare. Trage cu Shift de mijlocul unei laturi de contur ca să decalezi tot conturul (vezi [Plăci](floors-roofs.md)).

![Vârful unui perete tras în 3D, cu mânerele fețelor de o parte și de alta](shots/grips-3d-wall.webp)

Trage o carte din **Bibliotecă** sau o unealtă din ribbon pe vederea 3D: unealta pornește cu acel tip. O unealtă pusă printr-un clic (un stâlp, o fundație izolată, mobilier, un lift, o plantă) e pusă imediat unde o lași, prinsă de model. Lăsată, sau pusă cu un clic, pe placa altui nivel, elementul merge pe acel nivel: o masă pusă pe placa etajului ține de etaj, oricare ar fi nivelul activ.

## Rotirea unui plan

Un plan poate fi rotit astfel încât un perete pus oblic să stea de-a lungul ecranului, cum fac **PLAN** din AutoCAD, decuparea rotită din Revit și **Set Orientation** din ArchiCAD. Butonul **Rotește vederea** din bara planului (săgeata care se întoarce) oferă:

- **Nordul în sus (nerotită)**: planul cum e desenat, cu axa X spre dreapta.
- **Rotește vederea…**: direcția de arătat orizontal, în grade față de axa X (30 aduce orizontal un perete desenat la 30°).
- **Rotește vederea după o muchie**: dai clic pe două puncte, de exemplu cele două colțuri ale unui perete; direcția lor devine orizontală, iar planul se rotește cu cel mult 90°.
- **Urmează UCS-ul**: orizontala planului e axa X a UCS-ului și o urmează când UCS-ul se schimbă (vezi [Snap și ajutoare](drafting.md#snap-și-ajutoare)).
- **Nordul geografic în sus**, când proiectul e rotit față de nordul geografic. Și **săgeata de nord** a planului îl rotește: vezi mai jos.

În linia de comandă, **PLAN** cere **Current UCS** (Enter), **World** (din nou nordul în sus), **Angle**, **Edge** sau **True north**. Fiecare schimbare e un singur pas de anulare. Planul implicit al unui nivel devine vederea lui de plan când e rotit, cu ce era desenat pe el.

**După săgeata de nord.** Selectează o săgeată de nord de pe un plan (**Adnotări → Săgeata nordului**; un plan de situație o are pe a lui) și trage mânerul din vârful ei spre unde să arate nordul pe ecran: linia de la săgeată spune unghiul cu care va fi rotit planul, iar când dai drumul planul se rotește. Aproape de nordul în sus, sau de planul cum a fost desenat și de sferturile lui de tură, mânerul se oprește singur acolo; ține **Shift** pentru orice unghi. Dublu clic pe săgeată trece între nordul geografic în sus și planul cum a fost desenat. Se rotește doar vederea, pe ecran și pe planșele ei: modelul și coordonatele lui rămân cum sunt, iar săgeata arată mereu nordul geografic al proiectului.

**Cum spui unde e nordul și cum îl corectezi.** Un proiect legat de hartă (o ridicare georeferențiată, o latitudine și o longitudine) își știe nordul geografic, iar o săgeată pusă în el arată singură într-acolo. La fel un proiect al cărui nord geografic a fost dat în **Gestionare → Amplasament**. Unde nu l-a spus încă nimeni, îl spune prima săgeată pe care o pui: clic unde stă săgeata, apoi spre nord. Tot restul e în meniul de clic dreapta al săgeții: **Nordul geografic în sus** și **Vederea cum a fost desenată** rotesc planul; **Rotește vederea…** ia un unghi; **Corectează nordul geografic: arată-l cu două clicuri** ia drept nord direcția de la primul clic la al doilea, de exemplu de-a lungul unui perete care merge de la sud la nord sau după săgeata de nord a unei hărți așezate sub plan; **Corectează nordul geografic: scrie unghiul…** ia gradele, în sens antiorar de la partea de sus a desenului; **Mărimea săgeții…** mărimea ei pe hârtie. Ce are meniul oricărui element e la **Mai multe**. O corectare e un singur pas de anulare, întoarce toate săgețile de nord ale proiectului, iar planurile arătate cu nordul în sus rămân cu nordul în sus. Când nordul geografic vine dintr-o ridicare sau de pe hartă, Lapin întreabă înainte să îl schimbe, pentru că toate coordonatele de hartă se rotesc odată cu el.

![Rotește vederea în bara planului](shots/plan-orientation-menu.webp)

Orientarea ține de vedere: se păstrează cu proiectul, iar planșele vederii, PDF-ul și DXF-ul ei (în coordonatele planului) o tipăresc cum o arată ecranul. DXF-ul față de punctul de bază sau în coordonatele hărții rămâne în acele sisteme. Tot restul merge și rotit: panoramarea și zoomul, mânerele, snap-urile, fereastra și selecția prin traversare, cotele temporare, planul de reper (care arată ecranul rotit pe o hartă cu nordul în sus) și săgeata nordului. Ortho, urmărirea polară și grila urmează axele ecranului, sau ale UCS-ului când e setat unul; coordonatele tastate rămân în UCS. Textele, etichetele, cotele și numele încăperilor se rotesc cu planul și rămân lizibile: un text care s-ar citi cu susul în jos e întors pe loc, cum cere desenul tehnic (drept în limitele a ±90°). Hașurile se rotesc așa cum le desenează desenul.

**Ajustează adnotările**, spre capătul meniului Rotește vederea, ține orizontale pe ecran etichetele obișnuite ale unui plan rotit: textele scrise la 0°, etichetele care nici nu urmează elementul, nici nu au o rotire a lor, ștampilele încăperilor (și una desenată cu un simbol al tău) și etichetele suprafețelor. Lucrează pe etichetele existente și pe cele noi, urmează planul când îl rotești din nou și e un singur pas de anulare; o oprești și se rotesc din nou cu planul. Cotele, un text sau o etichetă rotite intenționat, o etichetă aliniată la element, marcajele de secțiune și fațadă și săgeata nordului își păstrează locul în desen. Nimic din model nu se mută: planșa, PDF-ul și DXF-ul în coordonatele planului tipăresc etichetele orizontal, DXF-ul față de punctul de bază sau în coordonatele hărții rămâne exact cum era. Se oferă pe o vedere de plan salvată: rotește întâi planul (planul implicit al unui nivel devine vederea lui de plan când e rotit).

**Depărtează etichetele suprapuse**, sub ea și pornită odată cu ea, nu lasă etichetele orizontale să stea una peste alta: o etichetă care ajunge peste alta e mutată puțin, cu pasul cel mai mic care o eliberează (cel mult cam o dată și jumătate înălțimea ei), și rămâne pe loc când nu există un loc liber atât de aproape. Se mută doar etichetele pe care nu le-a așezat nimeni de mână: un text sau o etichetă pe care ai tras-o, o ștampilă de încăpere sau o etichetă de suprafață pe care ai mutat-o rămân exact unde le-ai pus, iar celelalte se feresc de ele. Eticheta care cedează e mereu aceeași (prima după id rămâne), așa că desenul nu se schimbă de la o deschidere la alta. Mutarea se calculează când se face desenul și nu se scrie niciodată în model, așa că ecranul, planșa, PDF-ul și DXF-ul în coordonatele planului arată la fel; o oprești din același meniu ca să vezi fiecare etichetă din nou în punctul ei. Un text sau o etichetă pe care ai așezat-o de mână și vrei s-o readuci printre celelalte: selecteaz-o (sau mai multe) și alege **Las-o să se miște cu celelalte** din meniul de clic dreapta, sau butonul de lângă **Așezată de mână**, sub **Poziție**, în proprietăți. Punctul ei rămâne unde e, iar un plan cu adnotări ajustate o depărtează din nou de etichetele suprapuse, ca pe oricare; un pas de anulare.

![O casă la 30°, rotită ca peretele din față să stea de-a lungul ecranului](shots/plan-orientation.webp)

![Același plan cu Ajustează adnotările: numele încăperilor stau orizontal pe ecran](shots/plan-orientation-level.webp)

![O notă scrisă peste numele livingului, mutată puțin de Depărtează etichetele suprapuse](shots/plan-orientation-nudge.webp)

![O notă mutată de mână, selectată: Așezată de mână sub Poziția ei în Proprietăți, cu Las-o să se miște cu celelalte](shots/label-placed-by-hand.webp)

![Același plan pe planșa lui, tipărit cum se vede](shots/plan-orientation-sheet.webp)

Doar planurile se rotesc (planuri de nivel, de tavan, de fundații, de situație și de încadrare); o secțiune sau o fațadă privește unde spun linia sau latura ei. O limită a vederii rămâne paralelă cu axele planului: pe o planșă, un plan rotit cu alt unghi decât un sfert de tură arată chenarul din jurul ei, iar limita se decupează în vedere.

## Regiunea de decupare

Un plan, o secțiune, o fațadă sau un plan de referință pot fi tăiate la un dreptunghi, cum face **Crop view** din Revit. În **Setările vederii** (în proprietățile ei sau din **Vedere → Setările vederii**):

- **Decupează vederea** pornește sau oprește decuparea. Pornită prima dată, regiunea se trage în jurul a ce arată vederea, cu o jumătate de metru în plus. Se desenează doar ce se află înăuntru, liniile și hașurile pereților și planșeelor tăiate la marginea ei; oprită, vederea desenează iar tot și păstrează regiunea pentru data viitoare.
- **Regiune de decupare vizibilă** desenează cadrul regiunii, pe ecran și pe planșe. Dă clic pe cadru ca să selectezi vederea: colțurile și laturile lui au mânere de tras, iar mijlocul îl mută întreg. Ascuns, cadrul nu se desenează și nu se tipărește, iar vederea rămâne decupată.
- **Regiune de decupare** îi arată colțurile (stânga, jos, dreapta, sus), ca să le scrii exact, și mărimea.
- **Decupare adnotări** adaugă un al doilea dreptunghi în jurul regiunii, mai larg cu **Decalajele decupării adnotărilor** (milimetri pe hârtie: stânga, jos, dreapta, sus; câte 10 mm implicit). O adnotare (o cotă, o etichetă, un text, un simbol) aflată cu totul în afara lui nu se desenează; una care îi trece marginea se taie acolo. Fără ea, adnotările se desenează oriunde ar fi. Numele și aria unei încăperi merg cu încăperea: când încăperea e parțial în regiune și punctul ei obișnuit nu e, ele stau în partea dinăuntru; o încăpere aflată cu totul în afara regiunii nu le arată.

Fiecare schimbare e un singur pas de anulare. Planul implicit al unui nivel devine vederea lui de plan când e decupat, cu ce s-a desenat pe el. Motorul taie desenul, așa că planșele vederii, PDF-ul și DXF-ul ei tipăresc ce arată ecranul; pe o planșă, fereastra vederii este regiunea de decupare (decuparea adnotărilor, când e pornită), fără margine. Regiunea unui plan rotit rămâne dreaptă față de ecran. Un plan decupat se deschide încadrat pe regiunea lui, iar **Fit** (ZE) încadrează tot regiunea. Vederea 3D își păstrează în schimb cutia de secțiune.

![Un plan decupat la aripa de vest, cu cadrul arătat; cota din afara decupării adnotărilor lipsește](shots/view-crop.webp)

![Decupează vederea în Setările vederii](shots/view-crop-settings.webp)

## Domeniul vederii

**Domeniul vederii** al unui plan (butonul cu straturi din bara planului, **Vedere → Domeniul vederii** sau **Setările vederii → Intervalul vederii…**) stabilește ce desenează planul: **Planul de tăiere**, deasupra nivelului; deasupra lui, până la **Sus**, ce e deasupra se desenează întrerupt; de la tăietură în jos până la **Jos**, ce se vede; sub Jos, până la **Adâncimea vederii**, estompat (dincolo). Fiecare dintre Sus, Jos și Adâncimea vederii e un nivel și un decalaj deasupra lui. Nivelul e **acest nivel**, **nivelul de deasupra**, **nivelul de dedesubt** sau **nelimitat** (primele alegeri, și cele implicite: Sus pe nivelul de deasupra, Jos și Adâncimea vederii pe acest nivel), sau orice etaj al proiectului, listat sub **Etaje** cu cota lui, de la cel mai înalt, așa că planul unei clădiri înalte poate ajunge până la acoperiș sau până la subsol, oricâte etaje ar fi între ele. Coloana **La** arată unde ajunge fiecare margine. Un domeniu în ordine greșită (Sus sub tăietură, de exemplu) se desenează cum e setat și se spune sub tabel. Dacă etajul pe care e pusă o margine e șters, planul nu se strică: Sus revine la nivelul de deasupra, iar Jos și Adâncimea vederii la acest nivel, fiecare cu decalajul lui, iar dialogul spune asta; anularea ștergerii readuce etajul, iar domeniul ajunge din nou la el. Fiecare schimbare e un pas de anulare; **Înapoi la implicit** pune la loc domeniul implicit.

![Dialogul Domeniul vederii, cu Sus pus pe terasa acoperișului din lista etajelor](shots/view-range-storeys.webp)

![Terasa acoperișului ștearsă: dialogul spune că Sus revine la nivelul de deasupra](shots/view-range-storey-deleted.webp)

## Regiuni de plan

Un mezanin la 1,5 m, un nivel decalat, o parte a etajului îngropată într-un teren în pantă: o singură înălțime de secționare nu se potrivește întregului plan. O **regiune de plan** este o parte a unui plan desenată cu un interval de vizualizare propriu, ca Plan Region din Revit, pe planuri de nivel și pe planuri de tavan reflectat.

- **Desenează una.** **Vedere → Regiune de plan** (sau tastează **PR**), apoi desenează-i conturul cum spune bara: un **Poligon** (colțurile lui, laturile arce cu Space), un **Dreptunghi**, un **Dreptunghi rotit** sau un **Cerc**; sau ia-l dintr-un clic: **În interiorul pereților**, **Din forma desenată**, **Din încăpere**.
- **Dintr-o formă desenată.** **Regiune de plan din formă** (în lista aceluiași buton): dă clic în interiorul unei polilinii închise, al unui dreptunghi sau al unui cerc desenat pe plan; regiunea îi ia conturul, cu arcele păstrate. Bifează **Șterge forma** în bară ca forma să fie ștearsă în același pas.
- **Dintr-o încăpere.** **Regiune de plan din încăpere**: dă clic în interiorul unei încăperi. Implicit regiunea ajunge **până la fețele exterioare ale pereților**, așa că pereții din jurul încăperii se desenează și ei la înălțimea regiunii; bara oferă și **până la axele pereților** și **interiorul încăperii**. Pentru mai multe încăperi, dă **Shift-clic** pe fiecare (bara le numără, o cruce o marchează pe fiecare, **Golește** o ia de la capăt), apoi clic fără Shift pe ultima: o singură regiune în jurul tuturor, într-un singur pas.
- **Intervalul ei.** Selectează regiunea (clic pe conturul ei punctat): în proprietăți îi setezi **Înălțimea de secționare** și **Sus**, **Jos** și **Adâncimea de vizualizare**, fiecare pe acest nivel, pe nivelul de deasupra sau de dedesubt, nelimitat sau pe orice nivel al proiectului (în lista **Etaje**), cu un decalaj, ca în Intervalul de vizualizare al planului (un nivel șters mai târziu revine la cel implicit, iar regiunea spune asta); ce nu e în regulă (Sus sub secționare, de exemplu) apare sub ele. O regiune nouă pornește cu intervalul planului și cu înălțimea de secționare pe care i-o dai. Acestea sunt primele rânduri din proprietățile ei, în fila **Model (3D)** cu care se deschid Proprietățile; o regiune ține de planul ei, așa că nu are o listă care s-o mute pe alt plan.
- **Alt nivel într-o regiune.** Intervalul unei regiuni poate coborî: dă-i o **Înălțime de secționare** sub zero (−1,8 m pe un plan al cărui nivel e cu 3 m peste cel de dedesubt secționează la 1,2 m peste acel nivel) și pune-i **Jos** și **Adâncimea de vizualizare** pe **nivelul de dedesubt**; în conturul ei planul arată nivelul de dedesubt, văzut de sus, cum se desenează un nivel decalat sau un spațiu cu înălțime dublă; în afara ei planul arată nivelul lui.
- **Alt etaj într-o regiune.** Sau alege-l: **Arată nivelul** din proprietățile regiunii desenează alt etaj în conturul ei (etajul de dedesubt sau cel de deasupra: nivelul propriu al unui mezanin, consola unui etaj de sus), tăiat la planul de tăiere al planului acelui etaj, cum îl taie planul lui de etaj (schimbă tăietura acolo; regiunea o citește de fiecare dată). În contur, nivelul propriu al planului îi face loc. **Grafică** spune cum arată: **semiton** (implicit) îl desenează în gri, ca pe un etaj arătat sub plan; **al planului său** îl desenează cum îl desenează planul de etaj al acelui etaj, cu vizibilitatea, grafica și stilul lui. **Stil de vedere** desenează regiunea în alt stil de vedere (un șablon de vedere), oricare etaj ar arăta. Planșele, PDF-ul și DXF-ul o tipăresc cum o arată ecranul. **Arată nivelul** pus înapoi pe **nivelul acestui plan** îi redă regiunii intervalul ei.
- **Conturul ei.** Trage-i colțurile și mijloacele laturilor, sau mijlocul ca s-o muți; o latură curbă se îndoaie. Regiunile unui plan se pot atinge, dar nu se pot suprapune: Lapin refuză una desenată sau mutată peste alta (două niveluri de detaliu în același loc sunt treaba unei chemări de detaliu).

Planul se desenează ca înainte, cu regiunile decupate din el, iar fiecare regiune se desenează după intervalul ei în interiorul conturului, ca un singur desen: un perete care traversează conturul e secționat de fiecare parte după intervalul acelei părți, iar conturul în sine nu desenează nicio linie pe model. Ce stă sub model vine tot din intervalul fiecărei părți: hașurile de suprafață ale pardoselilor, umbrele soarelui și măștile de sub mobilier sunt, în interiorul unei regiuni, ale regiunii, iar în afara ei ale planului. Conturul e punctat pe ecran și nu se tipărește; bifează **Tipărește regiunile de plan** în Setările vederii ca să apară pe planșe, în PDF și DXF, sau bifează-l pentru un întreg stil de vizualizare în **Gestionare → Stiluri de vedere** (planurile lui își tipăresc regiunile, ca un șablon de vedere; bifa proprie a unui plan are întâietate, iar săgeata ei de resetare revine la cea a stilului). Vizibilitate / Grafică ascunde contururile cu **Regiuni de plan**. Fiecare regiune și fiecare schimbare a ei este un pas de anulare; o ștergi ca pe orice altceva. Un plan de situație nu are interval, deci nici regiuni.

![Un plan cu un mezanin desenat prin propria regiune de plan, secționat la 2 m](shots/plan-region.webp)

![O regiune de plan care arată etajul de deasupra în semiton în conturul ei](shots/plan-region-storey.webp)

**Adnotări și editare printr-o regiune.** Adnotările nu sunt niciodată tăiate de o regiune: ele citesc desenul pe care îl arată planul, cu regiuni cu tot. O cotă pusă pe un perete pe care regiunea îl secționează se ține de fețele acelui perete și îl urmează când se mută; o etichetă arată spre ce desenează regiunea din elementul ei (de exemplu, o fereastră a nivelului de dedesubt văzută printr-o regiune care coboară până la el); o cotă de nivel sau o etichetă de pantă dintr-o regiune citește ce vede regiunea la secționarea ei, iar o scară dintr-o regiune e întreruptă la secționarea regiunii. Ce arată o regiune se selectează, se prinde cu snap și se editează ca orice altceva din plan; ce nu arată, nu. Planșele, PDF-ul și DXF-ul tipăresc planul așa cum se vede. **Duplică cu adnotări** copiază regiunile unui plan împreună cu adnotările lui; o duplicare simplă pornește fără ele.

![Două încăperi luate cu Shift-clic într-o singură regiune de plan, o cotă pe peretele mezaninului pe care regiunea îl secționează](shots/plan-region-rooms.webp)

**Unelte ținute într-o regiune.** Încăperile, cotele încăperilor, cotele exterioare și Etichetarea pe categorii pot lucra doar în interiorul unei regiuni, pe ce desenează regiunea: propria ei secționare sau celălalt nivel pe care îl arată. Selectează regiunea: la **În interiorul regiunii** din proprietățile ei, **Încăperi** pune o încăpere în fiecare spațiu închis de pereți din contur care nu are încă una, **Cote camere** cotează încăperile din ea, **Cote exterioare** cotează fațadele pe care le desenează regiunea, tăiate unde ies din contur, iar **Etichetare pe categorii…** deschide dialogul pentru acea regiune. Aceeași alegere e și în unelte: **Arhitectură → Încăpere** arată **În regiune** în bara ei pe un plan cu regiuni (întâi regiunea selectată), iar butonul **Umple regiunea** face ce face **Încăperi**; **Adnotare → Cote camere** și **Cote exterioare** se țin de o regiune de plan când e selectată una; **Etichetare pe categorii…** are propria listă **În regiune**. O încăpere pusă cu clic într-o regiune care arată alt nivel ajunge pe acel nivel; într-o regiune secționată la o înălțime proprie peste un mezanin, încăperea se găsește între pereții pe care îi taie regiunea acolo, deci mezaninul are încăperea lui peste cea de dedesubt. O încăpere care ar ieși din contur e refuzată, nu tăiată: închide-o în interiorul regiunii sau desenează-o. Tot ce fac aceste unelte sunt adnotări obișnuite ale planului, iar fiecare rulare e un singur pas de anulare. Scripturile și puntea MCP dau același `region` (id-ul regiunii) lui `architecture.addRoom`, `architecture.addRooms`, `drafting.dimensionRooms`, `drafting.exteriorDimensions` și `view.tagByCategory`.

![Încăperi și cotele lor făcute doar în interiorul unei regiuni de plan, restul planului lăsat cum era](shots/plan-region-tools.webp)

## Vederi inserate

Un detaliu are adesea nevoie de altă vedere lângă el, la scara ei: secțiunea unui perete lângă plan, un nod la 1:5 într-o secțiune la 1:50, planul unei scări în secțiunea ei. **Vedere → Vedere inserată** (sau tastezi **IV**) desenează orice altă vedere în cea în care ești, vie: apeși unde vine, apoi alegi vederea din listă (orice plan, secțiune, fațadă și vedere a unui plan de referință, și planul propriu al fiecărui nivel). Se desenează acolo, în jurul punctului apăsat, la scara proprie a vederii arătate, deci la mărimea pe care o are pe planșa ei, într-un chenar subțire cu numele și scara ei dedesubt.

- **Urmărește modelul.** Inserarea este cealaltă vedere desenată așa cum e acum: schimbi un perete și se schimbă amândouă vederile. O inserare nu arată inserările vederii pe care o arată.
- **Desenezi peste ea, și intră în acea vedere.** O cotă, un text, o linie, un dreptunghi sau o bară desenate peste o inserare se pun pe vederea pe care o arată, în coordonatele ei, deci se potrivesc cu ce e desenat acolo și se văd și în acea vedere. Într-un plan fac asta uneltele de adnotare (Desen, Adnotare, Armare simplă); uneltele modelului (pereți, plăci) rămân pe plan.
- **Editezi prin ea.** Ce e desenat pe vederea arătată se selectează prin inserare; gripurile lui stau unde le arată inserarea, iar tras de unul, sau de forma însăși, se schimbă pe vederea lui, la mărimea lui.
- **O muți** de gripul ei (punctul ei) sau cu Mută.
- **Proprietățile ei** (selectezi chenarul): **Vederea arătată** schimbă vederea; **Scara 1:** îi dă o scară proprie (gol: a vederii arătate); **Cu chenar** desenează sau ascunde chenarul și titlul; **Grosimea peniței**, **Culoarea liniei** și **Tip de linie** desenează chenarul cum alegi (oricare dintre tipurile de linie ale proiectului, și unul linie-punct; **implicit** e cel al proiectului, vezi mai jos); **Decupaj** o taie la o parte din vederea arătată: tragi colțurile decupajului în vedere. Regiunea de decupare a vederii arătate se păstrează și ea.

Fiecare schimbare e un singur pas de anulare. Motorul desenează inserarea împreună cu vederea, așa că planșele, PDF-ul și DXF-ul o tipăresc cum o arată ecranul, cu liniile tăiate la decupajul ei, iar ce păstrează vederea arătată doar pentru ecran (planurile ei de referință) lipsește pe hârtie. Vizibilitate / Grafică arată sau ascunde inserările împreună cu chemările de detaliu.

![Un plan cu secțiunea peretelui inserată la 1:20, decupată, cu o cotă desenată peste ea](shots/inset-view.webp)

## Chemări de detaliu

O fundație, o streașină, buiandrugul unei ferestre: unele părți trebuie desenate din nou mai mare, cu toate cotele și notele lor. **Vedere → Chemare de detaliu** (sau tastezi **DC**) cheamă o zonă dintr-un plan, o secțiune sau o fațadă, cum fac chemările din Revit și ArchiCAD: desenezi un dreptunghi în jurul ei (două colțuri opuse). Bara uneltei desenează în loc un **Cerc** (centrul, apoi un punct pe el) sau un **Poligon** (colțurile, apoi Enter).

Lapin face din ea o **vedere de detaliu**: o vedere de același fel, cu setările vederii din care a fost chemată, decupată la zonă, la o scară mai mare (1:20 sau următoarea scară standard a proiectului sub a vederii; alegi alta în bară) și la cel mai fin nivel de dezvoltare. Apare în browserul proiectului la **Detalii**, cu numele Detail 1, Detail 2 și așa mai departe (o redenumești ca pe orice vedere).

- **E o vedere adevărată.** Cotele, textele, etichetele, liniile desenate și hașurile din ea rămân în ea, iar Vizibilitate / Grafică e a ei. Modelul din ea rămâne viu: schimbi un perete și detaliul îl arată. Când vederea din care a fost chemată își schimbă tăietura, domeniul sau linia (o secțiune mutată), detaliul o urmează; scara, decuparea și grafica rămân ale lui.
- **Marcajul chemării.** Vederea în care ai desenat arată conturul, o linie de indicație și un capăt cu numărul detaliului și planșa lui: „3 / A-501” după ce detaliul e pus pe o planșă, „–” înainte. Se schimbă singur când detaliul e pus, mutat pe altă planșă sau renumerotat. Îți alegi propriul capăt la **Simbolul marcajului** (locul Capăt de detaliu, și pentru tot proiectul în Standardele de desenare); Bula de detaliu a lui Lapin scrie numărul deasupra planșei.
- **Deschizi detaliul.** Dublu clic pe chemare, sau o selectezi și clic dreapta → **Deschide vederea**, sau **Deschide vederea** în proprietățile ei.
- **Îi schimbi forma.** Selectezi chemarea: îi tragi colțurile, laturile sau mijlocul (centrul și raza unui cerc, colțurile unui poligon), iar detaliul se decupează din nou; îi tragi capătul ca să-l muți de pe contur. Dacă schimbi decuparea detaliului în Setările vederii lui, o chemare dreptunghiulară se mută odată cu ea.
- **Trimiți la o vedere care există.** Alegi o vedere din lista **Trimite la** a barei (o vedere de desen, alt detaliu) înainte să desenezi, sau în proprietățile chemării: chemarea trimite la ea și nu face nicio vedere, ca chemările de referință din Revit. Capătul scrie numărul și planșa acelei vederi.
- **O ștergi.** Când ștergi o chemare, ești întrebat dacă vederea ei de detaliu se șterge și ea sau rămâne. Dacă ștergi vederea de detaliu din browserul proiectului, chemările ei pleacă odată cu ea.
- **Linia conturului.** În proprietățile chemării, **Grosimea peniței**, **Culoarea liniei** și **Tip de linie** desenează conturul cum alegi: o peniță de 0.5, roșu, linie-punct, sau unul dintre tipurile de linie ale proiectului (Standarde de desen → Tipuri de linie). **implicit** îl ia pe al proiectului.

Implicitul proiectului pentru amândouă e în **Gestionare → Standarde de desen → Proiect**: **Conturul chemării de detaliu** și **Chenarul vederii inserate**, fiecare cu grosimea peniței, culoarea și tipul de linie. Un câmp lăsat gol acolo e al lui Lapin: conturul unei chemări 0.35 negru (gri și întrerupt cât timp nu trimite la nicio vedere), chenarul unei vederi inserate 0.18 gri. Alegerea proprie a unei chemări sau a unei vederi inserate are întâietate față de a proiectului; capătul, linia lui de legătură și titlul vederii inserate își păstrează culoarea. Un fișier de standarde (.lapinstandards) poartă implicitele, aduse împreună cu opțiunile proiectului.

Fiecare schimbare e un singur pas de anulare: desenarea unei chemări face chemarea și vederea ei de detaliu într-unul singur. Motorul desenează marcajul împreună cu vederea, așa că planșele, PDF-ul și DXF-ul îl tipăresc cum îl arată ecranul; Vizibilitate / Grafică îl arată sau îl ascunde împreună cu **Detaliile**. Un cerc sau un poligon decupează detaliul la dreptunghiul din jurul lui.

![Un plan cu o chemare de detaliu pe colțul unui perete și detaliul la 1:20 lângă el](shots/callout.webp)

## Vederi de desen

Unele desene nu țin de niciun nivel: o secțiune tip prin perete, nasul unei trepte, șorțul unui atic, o notă standard. O **vedere de desen** e un spațiu de desen al ei pentru ele, separat de orice nivel și de model, ca vederile de desen (drafting views) din Revit: ce desenezi în ea e tot ce arată. Faci una cu **+** de lângă **Vederi de desen** în browserul proiectului (sub fiecare set) sau cu **Vedere → Vedere de desen**: se numește *Drafting view 1*, *Drafting view 2*… (o redenumești ca pe orice vedere, F2 sau clic dreapta → **Redenumește**), e desenată la 1:20 până alegi altă scară și se deschide imediat.

- **Desenezi în ea.** Toate uneltele Desen și Adnotare merg acolo ca într-un plan: linii, polilinii, arce, hașuri și umpluturi, texte, cote, simboluri și tabele. **Fișier → Importă** aduce în ea un DXF, un PDF sau o imagine, ca să desenezi peste ele sau să le păstrezi cum sunt.
- **Scara ei.** Alegătorul de scară din capul vederii o stabilește, ca la orice vedere; textele, cotele și tipurile de linie o urmează, la fel și planșa pe care e pusă.
- **Pe o planșă.** O tragi din browserul proiectului pe o planșă sau clic dreapta → **Pune pe planșă…**: primește un cadru, un titlu și un număr ca orice vedere (vezi [Planșe](sheets.md)). Motorul o desenează, așa că planșa, PDF-ul și DXF-ul ei o tipăresc cum o arată vederea.
- **O chemare trimite la ea.** Lista **Trimite la** a unei chemări de detaliu oferă vederile de desen: capătul chemării scrie atunci numărul și planșa vederii de desen (vezi [Chemări de detaliu](#chemari-de-detaliu)).
- **O copiezi sau o ștergi.** Clic dreapta → **Duplică cu adnotări** o copiază cu tot ce e desenat în ea; **Duplică vederea (setările ei)** face una goală cu setările ei. Când o ștergi, pleacă și ce ai desenat în ea, într-un singur pas de anulare; o vedere de desen pusă pe o planșă se scoate întâi de pe planșă, ca orice vedere.

Crearea uneia e un singur pas de anulare. Vederile de desen sunt separate de **Referințe** (desene arătate sub sau peste planuri): acelea rămân în grupul lor din browserul proiectului.

## Ce arată o vedere

Tabul **Vedere** setează ce arată vederea din față și cum arată.

**Grid** (<kbd>F7</kbd>) ascunde sau arată grila de fundal a planului, iar **THIN** din bara liniei de comandă (<kbd>TL</kbd>, *Linii subțiri*) desenează toate liniile de un pixel, ca să citești un desen încărcat. Amândouă sunt doar pentru ecran: planșele (pe ecran și tipărite), PDF-ul și DXF-ul își păstrează peniţele, iar prinderea pe grilă rămâne. Grila de la sol din vederea 3D urmează același comutator.

![Tabul Vedere](shots/ribbon-view.webp)

- **Setările vederii.** Disciplina și stilul vederii, intervalul ei (cota de secționare și adâncimea) și grafica.
  Un element înalt care trece prin secțiunea planului de la alt etaj (un stâlp de la parter până la acoperiș, un perete înalt cât două etaje, un perete de fundație care trece de secțiunea parterului, o grindă înclinată sau o bară a unui cadru, un perete al etajului de deasupra coborât sub nivelul lui) este secționat de plan ca unul al etajului lui, oricărui etaj i-ar aparține: nu mai trebuie tăiat la fiecare nivel. Se desenează o singură dată, cu creioanele planului, chiar dacă vederea listează și etajul lui în semiton; planșele și PDF-ul îl tipăresc la fel. Ce rămâne de la celelalte etaje sub sau peste secțiune apare doar când vederea listează etajul lor.
- **Stiluri de vedere.** (Fiecare setează și distanța minimă a hașurii, tăietura la scară mică și setul de grafică a materialelor: vezi [Grafica materialelor](material-graphics.md).) Arhitectural, Structural (doar miezurile), Instalații sau al tău. Fiecare stil alege straturile desenate (afișarea lor parțială a structurii, separat pentru planuri, secțiuni și vederi 3D) și cum se unesc materialele.
- **Vizibilitate** (<kbd>VV</kbd>) și **Grafică** (<kbd>VG</kbd>). Arată sau ascund categorii și le setează penițele, tipurile de linie și umpluturile; subcategoriile unei categorii și filtrele setează și hașura și umplutura tăieturii ([Grafica materialelor](material-graphics.md)).
- **Împarte** și **Fereastră.** Arată două vederi alăturate sau deschid o vedere într-o fereastră separată.
- **Calitate afișare.** Cum se desenează vederea 3D (**Desen**, **Mediu**, **Realist** sau **Diagramă**, păstrat pe acest calculator: vezi *Realist, cu soarele*) și rezoluția și efectele în mișcare, toate păstrate pe acest calculator. **Precizia afișării** (un buton în ea și în Setările proiectului → **Proiect**) e felul în care vederea 3D desenează piesele cu multe triunghiuri (o instalație importată, mobilier, țevi) când sunt departe. **Echilibrat** desenează mai grosier o piesă îndepărtată doar unde diferența e sub un pixel. **Rapid** o lasă să se abată până la 3 pixeli, pentru modele mari și calculatoare mai lente. **Precis** desenează fiecare piesă așa cum e. Precizia ține de proiect. Modelul, desenele, exporturile și cantitățile nu devin niciodată mai grosiere: o curbă e făcută din bucăți drepte care se abat de la ea cel mult un milimetru.
- **Soare și umbre.** Soarele vederii 3D într-o zi, la o oră, luminând-o cu umbrele lui, salvat cu vederea (vezi *Realist, cu soarele*).

![Calitate afișare](shots/display-quality.webp)

### Afișare parțială a structurii

Fiecare vedere spune ce straturi de pereți, planșee și acoperișuri desenează, ca afișarea parțială a structurii din ArchiCAD. **Afișare parțială a structurii** are patru preseturi:

- **Întregul model**: toate straturile, cum sunt construite;
- **Fără finisaje**: straturile de finisaj lăsate la o parte (tencuieli, glet, finisaje de pardoseală și șape a căror **Categorie** e **Finisaj**), și odată cu ele finisajele puse ca elemente de sine stătătoare: finisajele de pardoseală, de perete și de plafon ale unei încăperi, plintele, un placaj care e pardoseală, fațadă sau plafon și un element legat făcut în întregime dintr-un material de finisaj; izolația, membranele și structura se desenează;
- **Doar miezul**: doar miezurile, între limitele lor; izolația dispare și ea, la fel ca un element făcut în întregime din izolație sau dintr-o membrană;
- **Doar miezul elementelor portante**: doar miezurile elementelor portante. Un element care nu poartă sarcini (un perete despărțitor, un placaj, finisajele unei încăperi) nu se desenează deloc, iar ușile, ferestrele și golurile unui perete lăsat la o parte pleacă odată cu el. Un perete e portant dacă **LoadBearing** nu e debifat în proprietățile lui (Pset_WallCommon), pe el sau pe tipul lui, sau dacă tipul lui IFC nu e un perete despărțitor (PARTITIONING): așadar un perete care nu spune nimic se desenează, iar presetul e de folos înainte ca fiecare perete să fie marcat. Debifați **LoadBearing** pe tipurile voastre de pereți despărțitori. Stâlpii, grinzile, fundațiile, planșeele și acoperișurile sunt portante dacă nu spun că nu sunt. Analiza structurală își păstrează propria regulă: acolo un perete care nu spune nimic e portant doar dacă e din zidărie sau beton, cu miezul de 10 cm sau mai mult, iar ceilalți sunt pereți despărțitori a căror greutate trece pe planșee (vezi [Calculul structural](analysis.md)).

Un finisaj e un strat a cărui **Categorie** proprie în tipul lui e **Finisaj**, altfel al cărui material are această categorie (**Gestionare → Materiale**). Într-un proiect nou, planurile se desenează fără finisaje, iar secțiunile, fațadele și vederile 3D arată întregul model, setul clasic pentru planșele de arhitectură: tencuielile lipsesc din planuri, dar termoizolația se vede, iar secțiunile și detaliile arată totul. Un proiect făcut înainte se desenează ca până acum.

**Gestionare → Stiluri de vedere** o setează pentru fiecare stil în parte: **Structura în planuri**, **Structura în secțiuni** (secțiuni și fațade) și **Structura în 3D** (vederile 3D și restul), așa că toate vederile stilului o urmează. O vedere își setează propria alegere în **Setările vederii**, iar butonul de lângă ea o întoarce la stil. Se găsește și sus, într-un plan, o secțiune sau o fațadă, lângă scară: alegi acolo alt preset, cu un singur pas de anulare. Pe o planșă, alegi un desen pus și presetul lui apare tot acolo, așa că fiecare desen de pe planșă își spune propria alegere. Planul unui nivel fără vedere proprie devine, odată cu ea, vederea de plan a nivelului.

Un plan o aplică la ce taie planul lui de tăiere: un planșeu văzut sub tăietură se arată așa cum e, cu finisajul lui deasupra, la fel ca finisajul de pardoseală al unei încăperi și plintele ei, în timp ce finisajele de perete ale încăperilor pe care le taie planul sunt lăsate la o parte. Planșele, PDF-ul, DXF-ul și snap-urile urmează ce e desenat: un plan fără finisajele pereților face snap pe fețele miezurilor. Modelul nu se schimbă: cantitățile și IFC păstrează toate straturile și toate finisajele. Un proiect făcut înainte își desenează finisajele încăperilor și plintele ca până acum: bifați **Elemente de finisaj** în **Gestionare → Stiluri de vedere** ca să fie lăsate la o parte odată cu straturile de finisaj, ca într-un proiect nou.

![Gestionare → Stiluri de vedere: afișarea parțială a structurii pentru planuri, secțiuni și vederi 3D](shots/view-styles-structure.webp)

![Afișarea parțială a structurii sus într-un plan, lângă scară](shots/structure-picker.webp)

![Un plan doar cu miezul: pereții sunt zidăria lor](shots/structure-plan-core.webp)

![O secțiune cu întregul model: tencuiala pereților și pardoseala și șapa planșeului](shots/finishes-section.webp)

**După felul elementului.** Sub preset, **Setările vederii** unui plan, ale unei secțiuni sau ale unei fațade au **Finisaje pereți** și **Finisaje pardoseli**, iar **Gestionare → Stiluri de vedere** are **Finisaje pereți în planuri**, **Finisaje pardoseli în planuri**, **Finisaje pereți în secțiuni** și **Finisaje pardoseli în secțiuni**: debifate, vederea lasă la o parte și straturile de finisaj ale pereților sau ale planșeelor (și finisajele de perete sau de pardoseală ale încăperilor), oricare ar fi presetul. Toate sunt bifate implicit. Planșele poloneze, de exemplu, se tipăresc cu planuri fără niciun finisaj și cu secțiuni cu finisajele pardoselilor, dar fără ale pereților: planuri cu **Fără finisaje**, secțiuni cu **Întregul model** și **Finisaje pereți în secțiuni** debifat.

### Vizibilitate / Grafică

**Vizibilitate** (<kbd>VV</kbd>) sau **Grafică** (<kbd>VG</kbd>) deschide Vizibilitate / Grafică pentru vederea din față: un plan, o secțiune, o fațadă sau o vedere 3D. Ce ascunde se ascunde și pe planșele vederii, în PDF și DXF, și la exportul 3D.

- **Categorii de model.** Fiecare categorie se arată sau se ascunde, cu culoarea și grosimea liniei, umplutura și hașura de secțiune. Săgeata de lângă o categorie îi deschide subcategoriile: **Miez**, **Finisaje**, **Izolație**, **Membrane** și **Alte straturi** ale unui perete, planșeu sau acoperiș (după materialul fiecărui strat și categoria lui din Gestionare → Materiale), **Șarpanta acoperișului** (căpriori, pane, ferme, cosoroabe) și **Învelitoarea acoperișului** (învelitoarea și astereala) ale unui acoperiș, **Șpaleții** unei uși sau ferestre. Debifează **Finisaje** sub **Pereți** și tencuiala dispare, cărămida rămâne. Debifează **Învelitoarea acoperișului** într-un plan care privește acoperișul de sus și se desenează șarpanta: un plan al șarpantei, cu acoperișul păstrat întreg. Un plan de tavan reflectat desenează acoperișul de deasupra lui văzut de jos, cu șarpanta și fața de dedesubt a asterelei. Armăturile, finisajele de încăpere, cofrajele, schelele, instalațiile, îmbinările metalice, lifturile și parasolarele sunt categorii proprii.
- **Linii între straturi.** Liniile desenate între straturile unui element secționat (tencuiala și cărămida unui perete, șapa și placa unui planșeu) au **peniță** proprie (din tabelul de penițe), **tip de linie** și **culoare**, în coloana **Linii între straturi** a unei categorii; conturul păstrează liniile de secțiune. Lăsate goale, se desenează ca înainte: mai subțiri decât conturul, sau ca liniile de secțiune ale categoriei când acelea sunt setate (× le readuce așa). Pentru tot proiectul, **Gestionare → Stiluri de obiecte** are o coloană **Linii între straturi** lângă **Tăietură**; setarea vederii o întrece. Liniile proprii ale unui material (**Gestionare → Materiale → Grafică 2D**) și **Penițele după scară** ale stratului unui tip de perete ([Tipuri de pereți](walls.md#tipurile-de-pereti)) le întrec pe amândouă, la scara vederii.
- **Liniile de deasupra și toate categoriile deodată.** Ce se află deasupra tăieturii unui plan (o grindă, rampa unei scări de peste tăietură, marginea unui planșeu deasupra unui gol) se desenează cu liniile **Deasupra**: întrerupte și gri în mod implicit. Penița, culoarea și tipul lor de linie se aleg pe categorie în **Gestionare → Stiluri de obiecte**, iar primul rând, **Toate categoriile**, le dă tuturor categoriilor al căror rând le lasă goale. Unde structurile de deasupra se desenează linie-punct (ca în Finlanda), alege **dashdot** în coloana **Deasupra** a rândului **Toate categoriile**: scările, grinzile, planșeele și tot ce e deasupra tăieturii urmează, pe ecran, pe planșe, în PDF și DXF. Rândul propriu al unei categorii și Vizibilitate / Grafică ale unei vederi îl întrec în continuare.
- **Categorii de adnotări.** Cotele, textele, etichetele, etichetele de încăpere, axele, nivelurile, marcajele de secțiune și de fațadă, detaliile, planurile de referință, limitele vederii și legendele, fiecare arătată sau ascunsă în această vedere, plus **Săgeți ale nordului și scări grafice**. **Reazeme (analiză)** ascunde în această vedere simbolurile reazemelor din analiza structurală (reazemele puse și cele găsite sub fundații, de exemplu „PF 180×180” al unei tălpi, cu hașura de teren), chiar și când instrumentul **Reazem** sau rezultatele le-ar arăta; marcajele de snap ale instrumentului rămân, ca să poți pune totuși un reazem acolo. Simbolurile se desenează doar pe ecran: planșele și PDF-ul nu le tipăresc niciodată. **Doar adnotările proprii acestei vederi** omite ce vine din altă parte (axele, cotele nivelurilor, etichetele încăperilor, marcajele de secțiune, de fațadă și de explicație ale altor vederi) și păstrează textele, cotele, etichetele, simbolurile, săgeata nordului și scara grafică ale vederii. Eticheta unei încăperi și marcajul unei secțiuni sunt desenate de încăpere și de secțiune, nu de vedere, așa că pleacă și ele: un plan pe care nu s-a desenat nimic nu mai arată nicio adnotare. Pentru o singură adnotare: selecteaz-o și alege **Ascunde în vedere**.
- **Sortare A–Z.** Caseta de la capătul filelor arată categoriile de model și de adnotare în ordine alfabetică, în limba interfeței; subcategoriile rămân sub categoria lor. Debifată, sunt în ordinea proprie a Lapin. Lapin ține minte alegerea.
- **Categorii importate.** Fiecare DXF importat în vedere, după fișierul lui: vizibil, halftone, și straturile lui unul câte unul (săgeata de lângă el). Un PDF sau o imagine de calchiat peste vedere se arată sau se ascunde tot aici.
- **Filtre.** Pe reguli, ca în Revit: **Filtru nou**, apoi regulile lui, în editorul pe care îl folosește Selecția rapidă (vezi [Selecție rapidă](interface.md#selecția-rapidă)): clasa IFC a elementului, categoria, tipul, numele, materialul, nivelul, grupul, fișierul legat, faza creării sau a demolării, tipul predefinit, un parametru ca text, ca *Rezistență la foc* sau *Pset_WallCommon.IsExternal*, sau orice câmp al proiectului; este, conține, începe cu, este mai mare decât, este între, este unul din, are o valoare…; toate sau oricare. Vederea folosește filtrele din lista ei, în ordine; primul care ia un element decide dacă e arătat. **Gestionare → Filtre de vedere** deschide această filă.
- **Legături.** Fiecare fișier legat, cu **Vizibil** și **Halftone** doar pentru această vedere. **Afișare** e **Ca vederea gazdă** (legătura ia categoriile vederii) sau **Personalizat**: atunci **Categorii…** îi dă legăturii categoriile, subcategoriile și clasele IFC ale ei în această vedere. Planul arhitectului ascunde armăturile legăturii de structură; al inginerului, finisajele legăturii de arhitectură.
- **Clase IFC.** Clasele elementelor proiectului, arătate sau ascunse.
- **Suprascrieri grafice.** O categorie ia și un **Model** de linie pentru liniile ei secționate și văzute, **Halftone** și o **Transparență** (în 3D, de la 0 opac la 95); o categorie de adnotări o **Culoare** și **Halftone**; un filtru o **Culoare**, un **Model**, **Halftone** și o **Transparență** pentru ce ia, primul filtru din listă dând fiecare câmp. **Nivel de detaliu** (grosier, mediu, fin) spune cât desenează simbolurile unui plan, altfel după scară.
- **Nivelul de dezvoltare.** Un fel de a privi modelul, niciodată luat din scară: o vedere desenează la nivelul pe care i-l dă stilul ei (Gestionare → Stiluri de vedere: 350, un stil de structură 400) sau la al ei (Vedere → Setările vederii, ori capul dialogului Vizibilitate / Grafică, și pentru o vedere 3D). **LOD 100** (volume) desenează pereții, planșeele și acoperișurile ca un singur contur hașurat ca miezul, elementele metalice ca o singură linie pe axa lor, iar o ușă sau o fereastră ca golul și deschiderea ei; **LOD 200** (straturi) adaugă straturile, iar tocurile și cercevelele ușilor și ferestrelor simplificate (fără baghete, fără feronerie); **LOD 300** (detalii) profilele lor întregi și detaliile (glafuri, solbancuri, ancadramente, praguri, pervazuri, feronerie, obloane, grilaje) și căptușelile golurilor; **LOD 350** (îmbinări) plăcile, șuruburile și ancorele îmbinărilor metalice; **LOD 400** (fabricație) barele de armătură ale unui model de structură legat și secțiunea reală a barelor metalice: racordări, raze la vârfuri, tălpi înclinate. Un proiect făcut înainte își păstrează desenele: fiecare vedere primește nivelul pe care i-l dădea scara (1:50 LOD 400, 1:100 LOD 200, 1:200 LOD 100), o vedere 3D LOD 400. Pereții și planșeele unui IFC legat sau importat se împart după seturile de straturi pe care i le dă fișierul, așa că **Finisajele**, **Izolația** și **Miezul** lor se ascund ca la un perete nativ, iar desenul doar cu miezuri al stilului Structural ajunge și la ele; tencuiala unui perete adusă ca piesă separată sau un finisaj dintr-un singur material merge cu **Finisajele**. Orice vedere 3D lasă deoparte **Armăturile** până le arăți.

Setările sunt ale vederii sau ale unui set cu nume, comun mai multor vederi (**Salvează ca set…**). Un stil de vedere poate numi un set (Gestionare → Stiluri de vedere): o vedere fără setări proprii ia setul stilului ei, ca șabloanele de vedere din Revit; **Fă-le ale acestei vederi** pornește setările ei de la el. Dacă dai unei vederi alt stil, ea ia setul noului stil, chiar dacă luase singură un set; rămân ale ei doar setările schimbate cu adevărat în vedere. **Revino la stil** (arătat când stilul numește un set și vederea nu-l urmează) renunță la setările și la setul vederii, iar vederea urmează din nou setul stilului ei.

Cât timp o vedere urmează un set pe care îl folosesc și alte vederi, o notă în capul dialogului spune asta, cu numărul vederilor care îl folosesc: bifarea sau debifarea unei categorii, ori schimbarea unui rând, schimbă setul în toate. **Fă-le ale acestei vederi** păstrează schimbarea doar în această vedere; **Continuă să editezi setul comun** închide nota și lasă un memento îngust.

![Vizibilitate / Grafică: un set comun a două vederi](shots/vg-shared-set.webp)

![Vizibilitate / Grafică: finisajele unui perete ascunse](shots/vg-categories.webp)

![O structură legată, personalizată într-o vedere](shots/vg-links.webp)

![Un filtru care ascunde ce iau regulile lui](shots/vg-filters.webp)

![Categorii de adnotări](shots/vg-annotations.webp)

![Un import DXF pe straturi](shots/vg-imports.webp)

![Culoarea și modelul unui filtru în plan](shots/vg-overrides.webp)

![Planul cu filtrul lui](shots/vg-plan.webp)

![Un plan la LOD 350, al stilului: straturile pereților și detaliile ferestrei](shots/detail-fine.webp)

![Același plan la LOD 100: un singur contur hașurat ca miezul](shots/detail-coarse.webp)

### Grafică în această vedere

**Graphics in this view…** setează cum se desenează un singur element într-o singură vedere, ca *Override Graphics in View → By Element* din Revit. Selectează unul sau mai multe elemente (o fundație continuă, un stâlp, un perete, un planșeu, orice element) și dă clic dreapta într-un plan, o secțiune sau o fațadă, apoi **Graphics in this view…**; sau, în **Properties**, deschide grupul **Graphics in view** și apasă **Graphics in this view…**. Grupul spune și dacă elementul are grafică proprie în vederea din față, iar butonul lui de resetare i-o ia.

![Grupul Graphics in view din Properties](shots/element-graphics-properties.webp)

Dialogul setează, pentru elementele selectate, în vederea din față:

- **Cut** (planuri, secțiuni): **hașura** (ca materialul, fără, sau o hașură), **scara** ei (1 e mărimea proprie a hașurii), **unghiul** și **umplutura** (ca materialul, fără, sau o culoare).
- **Seen faces** (fațade): aceleași patru, pentru fețele pe care le vede o fațadă. Pune hașura pe **none** și o fațadă hașurată se desenează simplu.
- **Hatch**: **culoarea** și **halftone** ale hașurii.
- **Cut lines** și **Projection lines**: **culoare**, **grosime** în mm și **tip de linie**.
- **Halftone**: tot elementul desenat în gri.
- **Apply to**: **this view** sau **every plan, section and elevation**.

![Dialogul Graphics in this view: secțiunea peretelui fără hașură și umplută cu negru](shots/element-graphics-dialog.webp)

**Apply** e un singur pas de anulare. **Reset** readuce elementele selectate la grafica materialului lor și a vederii.

E cel mai puternic nivel: se impune peste grafica materialului (Manage → Materials → 2D graphics, vezi [Grafica materialelor](material-graphics.md)) și peste Visibility / Graphics al vederii, cu categoriile, subcategoriile și filtrele ei. Rămâne la vedere, nu la un set de grafică sau la un stil de vedere. Desenele, planșele, PDF-ul și DXF-ul tipăresc ce setează.

**Copiile o păstrează.** Un element copiat primește grafica originalului în fiecare vedere care o are, și în 3D: Copy (și repetarea lui, `*5`), Array, Copy to storeys, Offset, o ușă sau o fereastră copiată de-a lungul peretelui ei sau cu peretele ei, un grup sau o componentă copiate. Face parte din pasul de anulare al copierii. **Preia proprietățile** (<kbd>MA</kbd>) o preia și ea, la **Grafică în vederi**.

![Un plan cu secțiunea unui perete fără hașură și umplută cu negru](shots/element-graphics-plan.webp)

### Norii de puncte în vederi

Un nor de puncte legat (*Import și export*, Nori de puncte) se vede în toate vederile. Un **plan** desenează felia pe care o ia tăietura lui, 10 cm în jurul planului de tăiere, ca puncte sub pereți; o **secțiune** felia de imediat din spatele planului ei; o **fațadă** toate punctele spre care privește, cele mai apropiate în față. Punctele au culorile scanării, întunecate ca să se citească pe hârtie, și se tipăresc pe planșe și în PDF cum le arată ecranul. Punctele lor sunt puncte de snap: pereții desenați peste felia unei scanări ajung pe fețele ei. În **vederea 3D** uneltele de așezare și Move fac snap pe punctele norului ca pe colțuri. Un plan nou se deschide încadrat pe model, sau pe felia norului când nu are altceva; se desenează doar partea feliei aflată pe ecran, așa că scanarea unui cartier întreg rămâne rapidă cu zoom pe o singură clădire.

**Visibility / Graphics** (<kbd>VV</kbd>) are o filă **Point clouds**: pentru fiecare nor, doar în această vedere, **Shown**, **Halftone**, **Colours** (ca legătura, RGB, intensitate, cotă sau clasificare), **Slice**, felia pe care o desenează un plan sau o secțiune (cm, până la 100 m: fațadele dintr-o scanare aeriană cer o felie groasă), și **Classes…**: clasele ASPRS pe care le au punctele (teren, vegetație, clădire, zgomot…), fiecare vizibilă sau ascunsă. Fila unei vederi 3D hotărăște ce desenează 3D-ul. **Export 3D…** ia un eșantion din norii vizibili (cel mult 5 milioane de puncte) ca puncte în GLB și glTF când e bifat **Point clouds**; niciun alt export nu îi duce.

![Felia unei scanări în plan, un perete desenat peste ea](shots/point-cloud-plan.webp)

![Visibility / Graphics: vegetația unui nor ascunsă într-o vedere](shots/point-cloud-vg.webp)
