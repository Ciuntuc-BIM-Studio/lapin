---
title: Scripturi Python
order: 127
summary: Conduci Lapin cu Python din panoul Script, un extra pentru dezvoltatori: un notebook cu celule Python, Markdown și AI care rulează Python-ul tău, fiecare rulare un singur pas de anulare.
---

## Alege Python-ul tău

Lapin poate fi condus cu Python: fiecare unealtă e o comandă, iar un script trimite aceleași comenzi. Panoul **Script** e pornit de la început: butonul **Script** e la **Vedere → Developer** și în bara de unelte rapide de la marginea din stânga a ferestrei (după cele nouă unelte numerotate, lângă **Grafuri**), fără niciun comutator. **Extra pentru dezvoltatori**, la **General** în **Fișier → Preferințe…**, îl poate opri și porni la loc. Alege Python-ul pe pagina **Python** (**Python…**, sub comutator, o deschide).

![Preferințe → Avansat: Python-urile găsite pe acest calculator](shots/python-preferences.webp)

- **Python**: Python-ul pe care îl rulează panoul, al tău, **3.11 sau mai nou**; Lapin nu instalează nici Python, nici pachete. Pagina listează Python-urile găsite pe acest calculator, fiecare cu versiunea lui: `python3`, cel de la python.org și cel din Homebrew, mediile **conda**, **mamba** și **micromamba** (`miniconda3`, `anaconda3`, `miniforge3`, `micromamba`), versiunile pyenv, mediile virtuale și cele folosite înainte. Unul mai vechi de 3.11 apare în listă, dar nu poate fi ales. Alege unul, lasă **Găsit automat** sau scrie o cale ori o comandă la **Altele** (`python`-ul unui mediu virtual, de exemplu); **Caută din nou** caută încă o dată după ce instalezi unul. Ia Python de pe [python.org](https://www.python.org/downloads/) dacă nu ai.
- **Editor extern**: editorul pe care îl folosește **Deschide în editorul extern**, ca o comandă (`code` pentru Visual Studio Code). Gol, editorul de text al sistemului.

Python rulează doar în aplicația desktop: în Lapin pentru browser, panoul spune asta.

## Panoul Script: un notebook

Deschide **Vedere → Script**. Notebook-ul se deschide ca o vedere lângă plan sau 3D, cu fereastra împărțită în două; poate fi mutat într-o fereastră a lui, ca orice vedere. Antetul lui spune ce Python a găsit sau de ce n-a găsit niciunul.

![Panoul Script după o rulare: patru pereți, un singur pas de anulare](shots/python-panel.webp)

- **Ale mele** și **Ale proiectului**, în stânga (primul buton din antet le arată sau le ascunde): scripturile și notebook-urile tale, fișiere `.py` obișnuite, păstrate în folderul lui Lapin de pe acest calculator, și cele ale proiectului. Dă clic pe unul ca să-l deschizi; **Notebook nou** pornește de la un exemplu.
- **Celulele**, la mijloc. Un notebook e o listă de celule, fiecare cu butoanele ei:
  - **Python**: cod, cu culorile și indentarea lui. Scrii `lapin.` și îți propune ce are Lapin (comenzile tuturor modulelor ediției tale și apelurile lui proprii); `lapin.architecture.` propune comenzile de arhitectură cu argumentele lor. Se editează doar celula pe care dai clic; celelalte își arată codul. O celulă lungă crește până la cam două treimi din fereastră, apoi derulează înăuntru; trage de colțul ei din dreapta jos ca s-o faci mai înaltă sau mai scundă.
  - **Markdown**: notițe, titluri, liste, tabele și cod, arătate formatat; **Editează** (sau dublu clic) le scrie, **Previzualizare** sau **Shift+Enter** le arată din nou.
  - **Prompt AI → Python**: o cerere în cuvintele tale, pe care un model al Ollama-ului tău o transformă în Python în celula de sub ea (vezi *Celulele AI* mai jos).
  
  **+ Cod**, **+ Text** și **+ Prompt AI**, sub ultima celulă, adaugă una; săgețile mută o celulă în sus sau în jos, coșul o șterge.
- **Terminalul**, jos (trage de marginea lui de sus ca să-l faci mai înalt, **Arată sau ascunde terminalul** în antet): **Terminal**, ce afișează fiecare rulare, erorile cu rândul lor și un rând în care scrii Python (**Enter** îl rulează, **Shift+Enter** începe un rând nou, **Sus** și **Jos** aduc înapoi rândurile scrise înainte), și **Înregistrator**.

Un notebook se salvează ca un singur fișier `.py`, cu celulele marcate de rânduri `# %%` (`# %% [markdown]` pentru notițe, `# %% [prompt]` pentru o cerere), cum le scriu Jupytext și Visual Studio Code. Un script fără aceste rânduri se deschide ca o singură celulă Python și se salvează cum era, deci orice script scris înainte merge ca înainte; ce au afișat celulele nu se salvează în fișier. Dă-i notebook-ului un nume și **salvează-l** în Ale mele; **Deschide în editorul extern** îi deschide fișierul în editorul tău, iar ce salvezi acolo revine în panou.

În panou, `lapin` e pachetul `lapinbim`, deja încărcat, iar toate celulele, rândul terminalului și rularea următoare împart aceleași nume. Același script rulează dintr-un terminal cu `import lapinbim as lapin`, cât timp Lapin e deschis.

```python
# %%
storey = next(s.id for s in lapin.model.storeys if s.elevation == 0)
corners = [(0, 0), (8, 0), (8, 6), (0, 6)]
for (x1, y1), (x2, y2) in zip(corners, corners[1:] + corners[:1]):
    lapin.architecture.add_wall(storey_id=storey, x1=x1, y1=y1, x2=x2, y2=y2, height=2.8)
len(lapin.model.walls)
```

Ultimul rând al unei celule, când e o valoare, se arată sub celulă, ca în Jupyter. Lungimile sunt în metri și unghiurile în grade, oricare ar fi unitatea în care arată proiectul.

## Rulează, Oprește, Repornește, Anulează

- **Rulează** pe o celulă (**Shift+Enter** sau **Ctrl+Enter** în ea) rulează celula. Tot ce face e **un singur pas de anulare**: un singur **Anulează** le ia pe toate înapoi. Ce afișează apare sub ea, iar numărul ei (`[1]`, `[2]`…) spune în ce ordine au rulat celulele; o celulă schimbată de la rulare e marcată cu `•`.
- **Rulează tot** rulează toate celulele Python, de sus, ca **un singur pas de anulare** numit după notebook.

  ![Un singur Anulează a luat înapoi cei patru pereți ai rulării](shots/python-undo.webp)

- Cât rulează un script, modelul e al scriptului: o unealtă folosită în fereastră e refuzată cu *A script is editing the model*; vederile, selecția și extrasele merg mai departe.
- O rulare care eșuează nu păstrează **nimic** din ce a făcut: modelul e cum era înainte, iar celula arată eroarea, cu rândul ei marcat.
- **Oprește** oprește rularea; nu se păstrează nimic din ce a făcut. Unui script care nu se oprește în două secunde i se închide Python-ul.
- **Repornește** pornește Python din nou: numele păstrate de celule și de terminal se uită. **Repornește și rulează tot** le face pe amândouă: așa verifici că notebook-ul rulează singur, de sus.

### Rulată din nou, celula înlocuiește ce a făcut

O celulă rulată a doua oară nu adaugă o a doua copie: în singurul ei pas de anulare ia mai întâi ce a făcut rularea ei trecută, pune la loc valorile pe care le schimbase altor elemente, rulează și dă ce face acum **aceleași id-uri** ca înainte (primul perete nou ia id-ul primului perete vechi și tot așa), așa că etichetele, cotele, planșele și extrasele care arătau spre elementele vechi merg mai departe. **Anulează** aduce înapoi, întreg, rezultatul de dinainte. **Rulează tot** face la fel pentru fiecare celulă, tot ca un singur pas de anulare.

- O celulă care trebuie să adauge de fiecare dată (încă un stâlp la fiecare rulare) se marchează `# %% append`: rulările ei se adună.
- O celulă care construiește o casă prin [Anvelopă](shell.md) își păstrează casa când e rulată din nou: anvelopa și ce a construit ea sunt ale anvelopei, nu ale celulei, deci nu sunt luate; celula care ia anvelopa după nume (`lapin.shell.get`, altfel `create`) o găsește, iar `build()` reface casa pe loc, cu aceleași id-uri.
- Dacă ai schimbat de mână un element făcut de celulă (mutat, redenumit, editat), rularea întreabă întâi: **Înlocuiește-le** (rezultatul nou al celulei), **Le păstrez pe ale mele** (elementul tău rămâne și de acum e al tău) sau **Oprește rularea**.
- O valoare schimbată de celulă unuia dintre elementele tale și schimbată din nou de altcineva între timp rămâne cum e, iar terminalul spune asta.
- Pe o celulă de cod, **Selectează ce a făcut celula** îi selectează elementele în vederi, iar **Șterge ce a făcut celula** le șterge (un singur pas de anulare).
- Un element făcut de ultima rulare a unei celule o spune în **Proprietăți**, la **Notebook**: *Făcut de notebook-ul* și celula; **Deschide** arată acel notebook cu celula în față (un notebook cu modificări nesalvate nu e înlocuit niciodată). Rulată din nou, celula îl înlocuiește.
- Ce a făcut fiecare celulă se păstrează în proiect pentru scripturile proiectului (salvat cu fișierul, niciodată scris pe elemente sau într-un export IFC); pentru un notebook din dosarul tău sau unul nou, doar în sesiunea aceasta.

### Celule de rezultat

O celulă poate arăta ce a calculat într-o **celulă de rezultat** sub ea: valori cu unitățile lor, tabele, note, grafice mici și imagini ale vederilor, scrise cu `lapin.out`:

```python
lapin.out.value("A_slab", 84.2, "m²", label="Arie planșeu")
lapin.out.table(rows, columns=["Marcaj", "Lungime", "Volum"], total=True)
lapin.out.md("Toate cele 12 grinzi verifică")
lapin.out.chart(x=deschideri, y=momente, kind="bar", title="M_max pe deschidere")
lapin.out.view("Parter", scale=100)       # o imagine a vederii, desenată de Lapin cum se tipărește
```

- Prima rulare face celula de rezultat sub celula de cod; fiecare rulare de după o golește și o umple din nou, în singurul pas de anulare al celulei, așa că **Anulează** aduce înapoi rezultatul de dinainte. `lapin.out.to("incarcari")` scrie în altă celulă de rezultat.
- O lungime în metri (unitatea `m`) apare în unitățile proiectului; celelalte unități, cum le scrii.
- Ține mouse-ul pe bara rezultatului ca să vezi ce celulă l-a făcut, când, cu ce Lapin și cu ce cod. **Învechit** marchează un rezultat al cărui cod de celulă sau model s-a schimbat de când a fost făcut: rulează celula din nou.
- Notebook-ul unui proiect își păstrează rezultatele cu proiectul (salvate în fișier, citibile fără Python, niciodată într-un export IFC); un notebook din dosarul tău sau unul nou le păstrează doar în sesiunea aceasta.
- Un prompt AI de sub o celulă de rezultat vede rezumatul ei (primul rând, valorile cu unități, mărimea tabelelor), niciodată tot tabelul.
- **Golește rezultatul** îl ia (un singur pas de anulare); celula rămâne, goală, până la rularea următoare.
- Rezultatul unui notebook al proiectului poate fi arătat într-un document scris: **Inserează → Rezultat din notebook…** în editorul documentului ([Rezultatele unui notebook într-un document](documents.md#rezultatele-unui-notebook-intr-un-document)). Documentul îl arată cum a fost salvat, îl marchează când e învechit, iar **Actualizează** deschide acest notebook și rulează celula.

### Celule de calcul

**+ Calcul** adaugă o celulă cu rânduri de calcul cu unități, câte unul pe rând, ca pe hârtie:

```
# Grinda G1
L = 6.0 m
q = 12 kN/m        # din placă
M = q·L²/8 | kNm
```

Rulează-o (**Run** sau **Shift+Enter**) și fiecare rând apare cu valorile puse în el: `M = q·L²/8 = 12 kN/m · (6.0 m)² / 8 = 54.0 kNm`. Dublu clic pe rânduri ca să le editezi.

- **Unități**: lungimi (m, cm, mm, km), arii și volume (`m²`, `m³`), momente de inerție (`cm⁴`, `mm⁴`), mase (kg, t), forțe (N, kN, MN), eforturi (Pa, kPa, MPa, GPa, `N/mm²`), momente (kNm, `kN·m`), încărcări (`kN/m`, `kN/m²`, `kN/m³`), timpi (s, min, h), unghiuri (°, rad) și `%`. Scrie `²` sau `^2`, `·` sau `*`, `√x` sau `sqrt(x)`.
- **Verificate**: o lungime adunată cu o forță e o eroare care spune asta; rândul e marcat cu roșu, cu locul, iar rândurile de după merg mai departe.
- **Arătate într-o unitate potrivită**: un rezultat ia unitatea a ceea ce l-a făcut (`kN/m · m²` dă `kNm`); cere alta după o bară: `σ = F/A | MPa`, sau un număr de zecimale: `| kNm 0.00`.
- Un rând care începe cu `#` e o notă; `#` după o formulă e comentariul ei; un rând fără `=` e arătat cu valoarea lui.
- **Fără Python**: Lapin calculează singur rândurile, așa că o celulă de calcul merge și fără Python. O celulă de calcul citește numele celulelor de calcul de deasupra ei.
- **Cu Python**: la **Run all** (și la Run, odată ce Python e pornit) numele pe care le definește devin numere Python în SI pentru celulele de dedesubt (`M` e `54000.0`, în N·m); `lapin.calc.values["M"]` ține unitatea lui și cum e arătat. Citește numere din celulele Python de deasupra; un număr din Python nu are unitate, așa că dă-i una în rând: `L = deschidere · m`.
- Formulele sunt cele ale parametrilor și ale textului viu, cu unități adăugate; unitățile merg doar în celulele de calcul.
- **Vedere notă** arată rândurile cu valorile lor, iar **Fă un document** scrie fiecare rând în document cum e arătat. Un prompt AI de sub o celulă de calcul vede rândurile și valorile ei.

### Celule de compartimentare

**+ Compartimentare** adaugă o celulă care ține planul unei case ca un text scurt: axele structurii, încăperile pe care le vrei și, pentru fiecare etaj, cum îi este tăiat conturul în încăperi. Un model AI mic scrie bine un asemenea text, iar tu îl citești dintr-o privire:

```
x: A=0, B=+4.20, C=+3.60
y: 1=0, 2=+3.60, 3=+4.20

living  = room Living 16 "Living room"
kitchen = room Kitchen 13
hall    = room Circulation 7 "Hall"
stair   = stair
terrace = outdoor terrace

P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
P edge kitchen|living: open
E: x@B [ y@2 [bed1, terrace], y@2.40,4.80 [bath, hall, stair] ]
```

- **Axe**: `x:` axele verticale, `y:` cele orizontale; `+4.20` înseamnă 4,20 m după axa dinainte. Poți folosi un nume dintr-o celulă de calcul de deasupra: `B=+bay`.
- **Programul**: câte un rând pe spațiu, `id = room Funcțiune arie "Nume"`; `stair` pentru scară, `outdoor terrace` (sau `loggia`, `balcony`, `porch`) pentru un spațiu exterior. Un spațiu pe care doar îl numești într-un etaj e ghicit după id (`bed2`, `wc`, `hall`).
- **Tăieturile unui etaj**: `x@B [a, b]` taie pe axa B într-o parte de vest și una de est; `y@2.40,4.80 [a, b, c]` taie de două ori în trei părți, de la sud la nord. O poziție e o axă, metri (rotunjiți la 10 cm) sau `B+1.20`. `.` lasă o parte goală.
- **Blocuri**: `E + terrace: A..B, 1..2` dă un dreptunghi unui spațiu (un L e din două blocuri); `E - …` golește unul.
- **Laturi**: liniile dintre încăperi de pe o axă devin pereți structurali, celelalte pereți despărțitori, conturul pereții exteriori; `P edge kitchen|living: open` nu pune perete acolo (o linie de separare a încăperilor), `glazed` pune un perete cortină, `railing` o balustradă.

**Run** o desenează sub celulă: fiecare etaj (filele **P**, **E**) cu încăperile colorate, numele și ariile lor față de cele dorite, pereții după rol, conturul clădirii, ce lasă neacoperit etajul de deasupra (o terasă) punctat. Erorile apar cu rândul lor. Cu Python pornit, id-ul celulei (aici `house`) ține compartimentarea pentru celulele de dedesubt. Desenul e și un editor, cu aceleași unelte ca Arhitectură → Compartimentare (vezi Încăperi): tai, muți o linie, pictezi, plasezi un bloc, schimbi, blochezi, rolurile liniilor, etajele; fiecare gest rescrie textul celulei, **Anulare** de sub desen dă înapoi, **Text** deschide textul ca să-l editezi de mână.

**Ajustează** îndreaptă o compartimentare schițată: mută liniile dintre încăperi spre aria dorită a fiecărei încăperi (aria ei **utilă**, între pereți, cum o va face construirea), păstrând care încăperi se învecinează cu care. Pereții de pe axe rămân pe axele lor, celelalte linii merg pe pași de 10 cm; încăperile își păstrează o lățime minimă și o proporție potrivite funcțiunii (valorile implicite sunt orientative: scrie `width=2.70` sau `ratio=1.8` pe rândul încăperii din program ca să le dai pe ale tale) și lățimea unei uși pe peretele spre hol; o încăpere marcată `locked` pe rândul ei nu se mișcă, iar scara rămâne în același loc pe fiecare etaj. Propunerea e desenată punctat peste compartimentarea ta, cu aria fiecărei încăperi înainte, după și cea dorită, și cu ce nu s-a putut respecta și de ce. **Acceptă** o scrie în celulă; **Renunță** lasă compartimentarea cum era. În cod, `adjust(house, rules)` dă aceeași propunere (`["text"]`, `["layout"]`) fără să schimbe nimic. Țintește și cerințele (cei 0,90 m ai unei uși, o lățime, o arie: cele pe care mutarea liniilor le poate îndeplini) și nu încalcă niciodată una îndeplinită; `["checks"]` spune câte nu sunt îndeplinite înainte și după, pe care le rezolvă (`["fixed"]`) și care rămân, iar `["unmet"]` de ce: `"cut"` când e nevoie de altă tăietură (încăperi care se ating și n-ar trebui, sau invers), `"role"` când o latură are nevoie de alt rol.

O celulă de cod de dedesubt o construiește, într-un singur pas de anulare:

```python
for s in shell(house):          # conturul fiecărui etaj, terasele propuse, consolele semnalate
    print(s["storey"], s["area"], s["terraces"])
built = build(house, {
    "types": {"shell": 0.38, "structural": 0.25, "partition": 0.10},   # grosimi, sau nume de tipuri de pereți
    "slab": 0.20,
    "openings": {"living": [{"kind": "door", "toward": "hall"}, {"kind": "window", "facade": "S", "glazing": True}]},
    "entrance": "E",                                                   # ușa de intrare pe latura de est a holului
    "outdoor": {"terrace": {"edge": "parapet", "fall": 1.5}},
    "roof": {"kind": "hipped", "pitch": 30, "overhang": 0.6},
})
```

Face pereții (cu axa pe liniile compartimentării, pereții exteriori cu fața în afară), o placă pe fiecare etaj cu golul scării, încăperile găsite între pereții lor, cu nume și funcțiune, terasa ca **spațiu exterior** (un spațiu exterior în IFC, numărat separat de aria utilă) cu placa și parapetul ei, scara, acoperișul și ușile și ferestrele. Rulează din nou după ce schimbi o axă sau o tăietură: casa se reface, iar elementele își păstrează ID-urile. Exemplul `python/examples/house_p1e.py` construiește așa o casă cu etaj, pas cu pas: axele și grosimile într-un calcul, tema într-un prompt, compartimentarea cu cerințele ei, Ajustează, construirea cu regulile ei și o celulă de rezultat cu ariile utile, vitrarea și cerințele ([Compartimentare](space-layout.md#intr-un-notebook-de-la-tema-la-casa)). Exemplul `python/examples/shell_house.py` face același lucru cu [Anvelopa](shell.md) din cod: axele, etajul retras, cuțitele, încăperile, rolurile, stilul și construirea, fiecare pas arătat în fereastra Anvelopei, iar un parametru schimbat reface casa cu aceleași ID-uri.

**Ușile și ferestrele** vin din funcțiunea fiecărei încăperi, dacă regulile nu numesc încăperea (după id, sau `"E/bed1"` pentru un singur etaj) ori funcțiunea ei (`"bedroom"`): un dormitor primește o ușă spre hol și ferestre pe pereții exteriori până când aria lor e cel puțin o optime din pardoseală; o cameră de zi ferestre pe fațadele ei și o ușă spre hol (niciuna unde e deschisă spre bucătărie sau hol); o baie sau un WC o ușă și, doar pe un perete exterior, o ferestruică sus (o baie interioară nu are); holul de la parter ușa de intrare, pe latura numită de `entrance`. Un rând spune `toward` o încăpere (sau o listă, prima pe care o atinge, sau `outside`) ori o `facade` (N, S, E, W, any), tipul (`type`) după nume, `offset` față de mijlocul laturii sau `from` începutul ori sfârșitul ei, un număr (`count`), `glazing: True` pentru câte ferestre cere optimea. Proporția e orientativă: pune-o pe a ta cu `"glazing": 0.10`. `"openingDefaults": False` le lasă doar încăperilor pe care le numești. Sunt [ușile și ferestrele încăperii](rooms.md#uși-și-ferestre-din-încăpere): proprietățile încăperii le arată. O ușă mutată sau întoarsă de mână rămâne unde ai pus-o când casa se reface, o fereastră adăugată acolo rămâne, iar o ușă pusă într-un perete cu unealta obișnuită rămâne cât timp rămâne peretele (`warnings` din rezultat spune când una a trebuit scoasă).

**Blocul scării** devine o scară de la etajul lui la următorul, încadrată între pereții lui: dreaptă într-un bloc lung și îngust, altfel cu două rampe și podest; `"stair": {"shape": "straight", "width": 0.9}` sau numele unui tip de scară, `False` pentru niciuna. **Acoperișul** se pune pe conturul ultimului etaj, cu streașina peste pereți (`hipped` în patru ape, `gable` în două ape, `shed` într-o apă sau `flat` terasă, `pitch` panta în grade, `overhang` streașina în metri); un etaj în L primește dolia de la motorul de acoperișuri, iar timpanele urcă până la el. O parte a etajului de dedesubt rămasă neacoperită apare în `built["terraces"]`; `"terraces": "build"` o face terasă exterioară, cu placa și parapetul ei. Setările unui spațiu exterior sunt în [proprietățile lui](rooms.md#spații-exterioare) sau în `"outdoor"`, după id sau după fel.

#### Cerințe: ce trebuie să îndeplinească compartimentarea

Rândurile care încep cu `need` spun ce vrei de la plan; Lapin le verifică pe fiecare la fiecare rulare a celulei și le arată lângă desen, ✓ îndeplinită sau ✗ nu, cu motivul:

```
need kitchen ~ living: open     bucătăria și livingul au o latură comună, fără perete
need bed1 !~ kitchen            dormitorul nu are nicio latură comună cu bucătăria
need wc door hall               WC-ul are pe hol o latură în care încape o ușă (0,90 m)
need living facade S            livingul are o latură exterioară spre sud
need bath over bath             baia de la etaj e deasupra celei de jos
need hall width 1.20            cel puțin 1,20 m lățime în punctul cel mai îngust, între pereți
need living area 25..30         aria utilă (între pereți) între 25 și 30 m²
need bed1 ratio 1.5             latura lungă cel mult de 1,5 ori cea scurtă
```

În locul id-ului unei încăperi poți scrie funcțiunea, pentru toate încăperile de acel fel: `need bedroom door hall`, `need bedroom facade S,E` (oricare). Sudul e în jos pe plan, dacă nordul geografic al proiectului (Manage → Location) nu spune altfel. Dimensiunile sunt utile: fiecare perete ia din încăpere jumătate din grosimea lui (exterior 0,30, structural 0,25, despărțitor 0,10 m, dacă nu dai grosimile construcției). Lista mai ține aria dorită a fiecărei încăperi (îndeplinită la 10 %), scara în același loc pe fiecare etaj și, marcate **orientativ**, dimensiunile sub minimele aproximative ale Lapin (un dormitor 2,40 m lățime și 8 m², un living 3,00 m și 16 m², o baie 1,50 m și 3,5 m²…): sunt doar avertismente, niciodată o normă, iar un rând `need` al tău le înlocuiește. Treci cu mouse-ul peste un rând ca să-i aprinzi încăperile în desen.

În Python: `lapin.layout.checks(house)` dă aceeași listă (`failing=True` doar pe cele neîndeplinite; `walls={"shell": 0.38}` socotește cu grosimile tale).

#### Cere o compartimentare

O celulă prompt poate scrie compartimentarea pentru tine. Descrie casa: *o casă P+1E pentru 4, trei dormitoare la etaj, livingul spre sud*. Răspunsul e o celulă de compartimentare (axe, încăperile cu ariile lor, cerințe, o primă tăiere a fiecărui etaj) și o celulă de cod care o construiește; Lapin citește compartimentarea înainte s-o păstreze și, dacă un rând nu se citește, îi cere modelului o dată să-l corecteze. Întâi modelul rezumă tema în rânduri `brief` în capul celulei de compartimentare (`brief E: 3 bedroom, bath, hall, stair`: ce trebuie să conțină fiecare nivel), iar cerințele încep cu verificările temei; o compartimentare care le ratează mai e cerută o dată, cu ce a cerut tema și ce are compartimentarea ([tema, verificată](space-layout.md#tema-verificata)). Sub o compartimentare, un prompt ca *repară verificările care nu trec* rescrie pe loc acea celulă, păstrându-i cerințele. Verifică rezultatul: prima tăiere a unui model mic e un început, pe care îl muți apoi de mână.

### O notă de calcul

**Vedere notă**, sus în notebook, îl arată cum îl citește un verificator: celulele de text redate, fiecare celulă de cod pliată la primul ei rând (**Arată codul** o deschide), celulele de referințe ca o listă scurtă cu numele lor, celulele de calcul și de rezultat întregi, prompturile AI ascunse. **Vedere notă** apăsat din nou aduce celulele înapoi.

**Fă un document** transformă un notebook salvat în proiect într-un document scris, deschis în editorul de documente (Gestionare → Documente…): celulele de text devin titlurile, paragrafele și listele documentului, celulele de calcul câte un paragraf pe rând cu valorile puse, celulele de rezultat [blocuri de rezultat](documents.md#rezultatele-unui-notebook-intr-un-document), fiecare cu rândul care spune ce celulă l-a făcut și când. De acolo se tipărește și se exportă în PDF, DOCX și ODT ca orice document. Codul și prompturile rămân în notebook.

Apasă din nou **Fă un document** după ce ai schimbat notebook-ul și același document e refăcut: ce i-ai adăugat de mână (un cuprins, un paragraf, o imagine) rămâne după partea pe care o urma, iar o parte pe care ai rescris-o în document își păstrează textul tău (Lapin spune care). O copie a documentului (Duplică) e doar a ta și nu se reface.

## Celulele AI

O celulă **Prompt AI** cere unui model **Ollama** de pe acest calculator Python-ul celulei de sub ea: scrii ce trebuie să facă (*șase stâlpi la 4 m unul de altul, pe X, la parter*), apoi **Generează** (**Shift+Enter**). Codul se scrie în celula de dedesubt pe măsură ce vine; **nu rulează niciodată singur**: citește-l, apoi rulează-l. **Oprește** oprește modelul.

- Modelul primește ce îi trebuie ca să scrie corect apelurile lui Lapin: comenzile ediției tale potrivite cererii (din catalogul de comenzi), nivelurile, tipurile și selecția proiectului, celulele de deasupra și numele pe care le ține Python acum. Ce scrie se verifică după catalog, iar o comandă sau un argument care nu există se trimite înapoi o dată, spre corectare.
- O celulă Python care a eșuat are **Repară cu AI**: modelul primește codul și eroarea și scrie celula corectată.
- Modelul se alege în antetul notebook-ului, dintre cele pe care le are Ollama; prima dată se ia primul model de cod instalat. Ce modele contează ca modele de cod, cel mai bun primul, e câmpul **Modele pentru cod** din setările asistentului (**Vedere → Asistent**, butonul de setări); gol, e lista proprie a lui Lapin (`qwen3-coder:30b`, `qwen2.5-coder`, `deepseek-coder-v2`, `gemma4:12b`). Adresa Ollama e tot a asistentului ([Asistentul](assistant.md)).

- **Tot ce e deasupra promptului este contextul lui**, în ordine: notițele tale, fiecare cerere de mai devreme împreună cu celulele scrise de ea (cele mai bune exemple pe care le poate primi un model) și celulele de cod. Celulele de sub prompt nu se trimit niciodată. Cele mai apropiate merg întregi; când bugetul modelului se termină, cele mai vechi se reduc la primul rând și apoi cad, iar modelul află câte. Butonul cu ochi din bara unei celule este **Nu în context**: celula e lăsată deoparte de promptele de dedesubt (`# %% nocontext` în fișier).
- **O cerere poate primi mai multe celule** (o notiță, codul, un alt pas). Promptul își ține minte celulele scrise (`wrote="…"` pe marcajul lui), iar **Generează** din nou le înlocuiește exact pe acelea. Nimic nu rulează vreodată singur.
- **Id-urile celulelor.** Fiecare celulă are un id scurt (`k7f2`), arătat în bara ei și scris pe marcaj (`# %% id="k7f2"`), făcut o singură dată și păstrat când celula se mută sau se schimbă. Dă clic pe el ca să-i pui un nume al tău (`sarcini`: litere, cifre, `_` și `-`, nefolosit de altă celulă). Un notebook fără id-uri le primește la prima salvare; un script simplu fără rânduri `# %%` se salvează tot cum era.

Nimic nu pleacă de pe acest calculator: Ollama rulează pe el. Fără Ollama, celulele AI spun asta, iar restul notebook-ului merge ca înainte.

## O celulă ca graf

**În graf**, pe o celulă Python, face din ea un graf vizual ([Grafuri vizuale](graphs.md)) și îl deschide în panoul **Grafuri**, salvat în proiect. Numerele, textele și punctele ei devin noduri de parametri, `range(…)` un interval, aritmetica o formulă, iar fiecare `lapin.<modul>.<comandă>(…)` nodul acelei comenzi, legat de ce folosește. Un graf rulează în Lapin însuși, deci merge și în browser.

O celulă cu rânduri care n-au nod (un `if`, o bibliotecă proprie) spune care sunt: **Deschide graful parțial** deschide ce s-a putut face, iar **Transformă cu Ollama** îi cere modelului tot graful, verificat de Lapin înainte să fie salvat.

## Înregistrează ce faci ca script

Fila **Înregistrator** a terminalului, lângă **Terminal**, scrie ce faci în fereastră ca Python, o linie pe pas.

1. Dă clic pe **Înregistrează**. Un punct roșu pe filă arată că se înregistrează.
2. Lucrează ca de obicei: desenează pereți, schimbă o proprietate, șterge ceva. Fiecare pas apare pe loc ca o linie, de exemplu `wall1 = lapin.architecture.add_wall(storey_id=storey1, x1=0, y1=0, x2=5, y2=0)`.
3. Dă clic pe **Oprește**, apoi pe **Inserează ca celulă** (o celulă Python nouă sub cea pe care ești), **Copiază** (ca să lipești scriptul în altă parte) sau **Salvează ca script** (intră în Ale mele și se deschide în editor).

![Înregistratorul după desenarea a doi pereți](shots/python-recorder.webp)

Scriptul e scris așa încât să meargă și pe alt proiect:
- ce a făcut un pas se păstrează într-o variabilă (`wall1`), iar pașii următori o folosesc (`wall1.id`);
- nivelul pe care ai desenat se găsește după nume, altfel după cotă (`lapin.model.storey("Ground floor", 0)`), iar un tip după nume (`lapin.model.find("IfcWallType", "Brick 250")`);
- un alt element care era deja în proiect e numit după id (`lapin.model["…"]`), deci linia aceea merge doar în acest proiect;
- cu **Selecția ca lapin.selection()** bifată, o comandă pe ce ai selectat se scrie `lapin.selection()`: scriptul lucrează apoi pe ce e selectat când îl rulezi.

Un **Anulează** în timpul înregistrării scoate ultimul pas din script, iar **Refă** îl pune la loc, așa că scriptul cuprinde ce ai făcut în cele din urmă. Ce face un script nu se înregistrează niciodată, nici întrebările care nu schimbă nimic (un extras citit, o măsurătoare).

![Scriptul înregistrat, rulat într-un proiect nou: aceiași doi pereți](shots/python-recorder-new.webp)

## Scripturile proiectului

Un script poate fi păstrat **în proiect**, ca să meargă odată cu fișierul: deschide-l sau scrie-l în editor și dă clic pe **Salvează în proiect**. Apare la **Ale proiectului**, în stânga. Salvarea, redenumirea și ștergerea unui script al proiectului sunt fiecare un singur pas de anulare, iar versiunile proiectului păstrează scripturile lui. În fișierul `.lapin` fiecare e și un fișier text simplu, `scripts/<name>.py`, deci poate fi citit fără Lapin.

**Un script al proiectului nu rulează niciodată de la sine**, nici când se deschide proiectul, nici când se salvează. Prima dată când îl rulezi, și din nou ori de câte ori i s-a schimbat codul, Lapin întreabă:
- **Rulează o dată**: rulează de data aceasta, iar următoarea rulare întreabă din nou;
- **Am încredere**: rulează, iar acest cod e ținut minte ca de încredere pe acest calculator (o schimbare a lui întreabă din nou);
- **Renunță**: nu rulează nimic.

Un script pe care îl salvezi tu însuți în proiect e de încredere din clipa salvării. Scripturile tale (Ale mele) nu întreabă niciodată.

## Scrierea pe scurt

Notebook-ul știe o scriere mai scurtă pentru lucrurile obișnuite, așa că o celulă se citește aproape ca ce vrei să se facă:

```python
wall((0, 0), (5, 0), h=3)                        # un perete de 3 m înălțime, pe nivelul curent
slab([(0, 0), (5, 0), (5, 4), (0, 4)], t=20*cm)  # o placă de 20 cm
column((2, 3), h=2.8)
beam((0, 0), (5, 0))
w = walls()[0]                                   # primul perete
door(w, at=1.2)                                  # o ușă la 1,2 m pe el
window(w, at=3.5, sill=0.9, width=1.2, height=1.2)
room([(0, 0), (4, 0), (4, 3), (0, 3)], name="Bucătărie")

for c in columns(storey="Ground floor"):
    print(c.name)
selected(walls)                                  # ce e selectat, doar pereții
```

- **Nivelul** este cel pe care desenezi, dacă nu spui `storey="First floor"` (numele lui, sau cota ca număr). **Tipul** este cel implicit al felului respectiv, dacă nu spui `type="Brick 250"`.
- **Unitățile sunt numere**: `30*cm` este 0,3, `5*m` este 5, `12*kN/m` este 12000. Totul este în metri, newtoni și pascali. Disponibile: `m cm mm km m2 m3 deg rad N kN kg t Pa kPa MPa GPa`.
- `walls() slabs() columns() beams() doors() windows() rooms()` listează acele elemente (tot modelul, sau un nivel cu `storey=`); `elements("IfcWall", where=lambda e: e.height > 3)`, `storey("Ground floor")` și `storeys()` ajută să găsești mai multe.
- Celulele AI scriu și ele în această formă. Apelurile lungi (`lapin.architecture.add_wall(...)`) merg în continuare și sunt calea pentru ce nu are un nume scurt.
- În afara notebook-ului, pune `from lapinbim.easy import *` la începutul scriptului.

## Ce e selectat

`lapin.selection()` dă ce e selectat în fereastră, ca elemente:

```python
for e in lapin.selection():
    print(e.name, e.type)
```

Câmpurile unui element se citesc după nume și se schimbă prin atribuire: `wall.height = 3` schimbă peretele (un singur pas de anulare, sau parte din Rulare). `with lapin.step("Name"):` face din mai multe comenzi un singur pas de anulare, iar fiecare răspunde totuși pe loc, deci una de după poate folosi ce a făcut una de dinainte.

## Referințe alese în model

Un script poate numi ce alegi cu mouse-ul în loc de id-uri scrise de mână. Pe o celulă de cod, **Alege** (sau Ctrl+Shift+R în celulă) pornește alegerea în plan sau în vederea 3D; bara de deasupra notebook-ului spune ce alegi:

- **Elemente**: dă clic pe ele (Shift adaugă), apoi **Gata** sau Enter;
- **Punct**: dă clic pe un punct, cu agățările;
- **Piesă**: treci peste un element și partea lui numită de sub cursor se luminează (axul sau fața exterioară a unui perete, coama unui acoperiș); dă clic pe ea. Dialogul care urmează arată și celelalte părți ale elementului.

Esc renunță. Lapin propune apoi un nume după ce ai ales (`walls`, `beam_1`, `roof_ridge`, `p1`), pe care îl poți schimba, și scrie linia la cursor:

```python
north_walls = lapin.ref.elements("2O2Fr$t4X7Zf8NOew3FLOH", "1hOSvn6df7F8_7GcBWlRGQ")
ridge = lapin.ref.edge("3Bx…", "ridge")
roof_top = lapin.ref.face("0Kq…", "top")
p1 = lapin.ref.point(12.400, 3.050, 0.000, storey="Ground floor")
```

**+ Referință** de sub celule, sau **Alege** pe ea, pune linia în **celula de referințe** a notebook-ului (`# %% [refs]`, făcută sus prima dată): Python ca orice altă celulă, care rulează și dintr-un terminal, arătată cu câte o etichetă pentru fiecare referință. **Folosește selecția** face din ce e selectat acum o referință.

- `north_walls` e o listă de elemente, cum le dă `lapin.selection()`. `ridge.points`, `ridge.start`, `ridge.length` dau o muchie; `roof_top.outline`, `.normal`, `.plane`, `.area` o față; un punct e `(x, y, z)` în metri, z peste nivelul lui.
- O parte e numită după ce înseamnă: la un perete `axis`, `exterior`, `interior`, `top`, `bottom`, `start`, `end`; la un planșeu `top`, `bottom`, `outline`, `side[0]`…; la o grindă `axis`, `top`, `left`…; la un stâlp `axis`, `top`, `side[0]`…; la un acoperiș în pante `ridge`, `eave`, `top`. Așa rămâne aceeași parte după ce elementul se schimbă. Unde nu se potrivește niciun nume, alegerea ia o față brută (`face:3`), marcată fragilă: numărul ei se schimbă când elementul se reconstruiește.
- Treci peste o etichetă și ce ține referința se luminează în vederi. O referință al cărei element a fost șters apare roșie, cu **Alege din nou**; rulată, celula ei spune ce nume și câte lipsesc (`north_walls: 1 of 2 walls no longer exists`).
- O cerere AI de sub celula de referințe vede ce ține fiecare nume (clasa, numărul, câmpurile principale ale elementelor), așa că poate spune *un buiandrug peste fiecare gol din `north_walls`*.

## O unealtă dintr-un script

Un script poate fi o **unealtă**: un buton din **Uneltele mele** care îl rulează, pentru oricine, cu Extra pentru dezvoltatori pornit sau oprit. Spune asta în primele rânduri ale scriptului, *antetul* lui:

```python
# lapin: name="Perimeter walls", version="1.0.0", tool="Perimeter walls", icon="square", run="perimeter"
# lapin: tooltip="Four walls round a rectangle, one undo step"

def perimeter():
    v = lapin.ui.ask("Perimeter walls", {
        "width": lapin.ui.number(8.0, unit="m", min=0.5),
        "depth": lapin.ui.number(6.0, unit="m", min=0.5),
        "storey": lapin.ui.storey(),
    })
    if v is None:          # Renunță
        return
    w, d = v["width"], v["depth"]
    corners = [(0, 0), (w, 0), (w, d), (0, d)]
    for (x1, y1), (x2, y2) in zip(corners, corners[1:] + corners[:1]):
        lapin.architecture.add_wall(storey_id=v["storey"].id, x1=x1, y1=y1, x2=x2, y2=y2)
```

- **tool**: numele butonului; **run**: funcția pe care o cheamă (fără ea rulează tot scriptul); **icon**: una dintre iconițele Lapin (`wall`, `door`, `stair`…) sau una obișnuită (`square`, `ruler`, `layers`, `grid`, `star`…), altfel o literă (`icon="P"`, sau prima literă a numelui); **tooltip**: ce spune butonul când treci cu mausul peste el.
- Salvează scriptul la **Ale mele** (sau în proiect): unealta lui apare în **Uneltele mele**, într-un grup **Scripturi**, fără ca scriptul să fie rulat. Mut-o, fă-o mică sau scoate-o ca pe orice unealtă; o găsește și **Comenzi…** (Ctrl+K).

![Uneltele mele cu unealta unui script](shots/python-tools-tab.webp)

Un clic rulează scriptul ca o singură **Rulare**: tot ce face e **un singur pas de anulare**, numit după unealtă. `lapin.ui.ask` arată un dialog al lui Lapin, făcut din câmpurile pe care le numește scriptul: un număr cu unitatea lui, un text, o alegere, o casetă de bifat, un element (cel pe care îl selectezi între timp în model: **Folosește selecția**), un nivel, un tip. **OK** dă scriptului valorile; **Renunță** nu îi dă nimic.

![Întrebarea unealtei: dimensiunile și nivelul](shots/python-tools-ask.webp)

![Cei patru pereți ai uneltei; un singur Anulează îi ia înapoi](shots/python-tools-walls.webp)

Un script poate face unelte și în timp ce rulează: `@lapin.ui.tool("Name", icon="ruler")` deasupra unei funcții, rulat o dată din panou, pune acea unealtă în Uneltele mele.

De unde vin uneltele:
- **Ale mele**: mereu;
- **scripturile proiectului**: doar când ai dat încredere codului lor pe acest calculator, așa că un proiect de la altcineva nu pune niciodată un buton în ribbonul tău; **Retrage încrederea** din panou le scoate;
- **Lapin Extensions**: un script instalat își arată unealta; primul clic întreabă **Rulează o dată / Am încredere / Renunță**, iar **Rulează scriptul** din **Extensii → Instalate** îl rulează și el.

Un script șters, dezinstalat sau fără încredere nu mai are uneltele în Uneltele mele.

### Panouri, meniuri și palete

Un script își poate așeza singur partea lui din **Uneltele mele**, totul din cod, iar Lapin o desenează; rulează scriptul o dată din panoul Script și apare ce înregistrează:

```python
with lapin.ui.panel("Walls"):                      # un grup din Uneltele mele numit Walls
    @lapin.ui.tool("Perimeter", icon="square", size="small")
    def perimeter(): ...

    with lapin.ui.menu("Openings", icon="door"):   # un singur buton cu o listă de unelte
        lapin.ui.tool("Door here", run=door)
        lapin.ui.tool("Window here", run=window)

    p = lapin.ui.palette("Wall tools", icon="wall")
    p.heading("New wall")
    p.field("length", lapin.ui.number(5.0, unit="m", min=0.5))
    p.field("height", lapin.ui.number(2.8, unit="m"))
    p.field("storey", lapin.ui.storey())

    @p.button("Make wall", icon="hammer")
    def make(v):                                   # v are valorile din paletă
        lapin.architecture.add_wall(storey_id=v["storey"].id, x1=0, y1=0, x2=v["length"], y2=0, height=v["height"])
```

- **Un panou** e un grup din Uneltele mele, cu numele dat de script: uneltele lui ajung acolo în loc de **Scripturi**, prima dată când apar. În antet, `panel="Walls"` face același lucru pentru unealta din antet.
- **size="small"** pune unealta mică: un rând cu iconița ei, câte trei una sub alta.
- **Un meniu** e un singur buton care deschide lista uneltelor lui. Fiecare rămâne o unealtă de sine stătătoare: o găsește **Comenzi…** și o poate așeza singură **Personalizează Uneltele mele…**.
- **O paletă** e un mic panou plutitor pe care butonul ei din Uneltele mele îl deschide și îl închide: titluri, texte, separatoare, câmpuri (aceleași ca într-o întrebare) și butoane (`with p.row():` pune butoanele unul lângă altul). O muți trăgând de titlu; rămâne deschisă cât lucrezi și ține minte unde era și ce ai scris. Un buton e o singură **Rulare**, un singur pas de anulare numit după buton; funcția lui primește valorile din paletă dacă are un parametru. Cât rulează un script, butoanele așteaptă.

![Grupul propriu al unui script în Uneltele mele: un meniu și o paletă](shots/python-tools-panel.webp)

![Lista de unelte a meniului](shots/python-tools-menu.webp)

![Paleta: câmpurile și butonul ei](shots/python-tools-palette.webp)

Ca pe orice unealtă, le poți muta, face mici sau scoate; o unealtă scoasă rămâne scoasă.

### Arată o imagine sau o pagină

Un script poate arăta ce a făcut — o diagramă, un grafic, un mic raport — într-un dialog de același fel:

```python
lapin.ui.show("Beam 6 m, 10 kN/m", svg=svg, text="Shear force and bending moment.")
```

`svg=` primește textul unui SVG, `image=` octeții unui PNG (`open("chart.png", "rb").read()`), `html=` o pagină. Dialogul are un singur buton, **Închide**, iar scriptul așteaptă până îl închizi, cum așteaptă un răspuns. Într-o întrebare, `lapin.ui.image(svg)` pune o imagine printre câmpuri (`lapin.ui.image(png_bytes, "image/png")` pentru un PNG); ea nu dă scriptului nicio valoare.

![Diagramele grinzii arătate de un script în dialogul lui](shots/python-show.webp)

Ce arată un script nu poate face nimic în Lapin: o imagine e arătată ca imagine (scripturile unui SVG nu rulează și nu se încarcă nimic din ce leagă), o pagină într-un cadru închis, fără scripturi. Textul în orice limbă e desenat cum e scris. Ca să pună o imagine într-o vedere sau s-o salveze, scriptul o salvează ca fișier al lui.

## Mesaje

Jos în panoul Script, banda Mesaje păstrează un rând pe rulare: pornită, terminată cu cât a durat, oprită, sau eșuată cu ultima linie a erorii și, când traceback-ul Python le dă, numele scriptului și linia (`Pereti:12`). Un clic pe un rând eșuat deschide scriptul în editor la acea linie, dacă e cel deschis, unul dintre ale tale sau unul al proiectului. Înregistrează și rulările pornite din Uneltele mele și din butoanele paletelor, chiar cu panoul închis, deci o unealtă care a eșuat e raportată când deschizi panoul. O deschizi cu săgeata ei, filtrezi după Erori, Avertismente sau Toate, copiezi rândurile ca text simplu sau le golești. Terminalul e neschimbat: arată în continuare tot ce tipărește un script.

## Forme făcute de un script

Un script, sau un program de pe calculatorul tău (un script Python în VS Code, de exemplu), poate face elemente a căror formă o calculează el: o fermă peste o încăpere, un panou de fațadă, o formă proiectată de alt instrument. Sunt elemente obișnuite: apar în planuri, secțiuni și 3D, se măsoară în extrase, se exportă în IFC și le muți, rotești, copiezi, ascunzi sau ștergi ca pe oricare altul. Proprietățile spun **Făcut de un script:** și care. Forma lor e a scriptului: ce le-ar schimba forma aici e refuzat (*Forma aceasta e făcută de un script; schimbă-o în script, sau mut-o, rotește-o ori secționeaz-o aici.*).

Un script poate spune din ce e făcută forma lui și ce e ea în IFC. Fiecare parte își poate numi materialul (betonul unei pile, elastomerul reazemului ei); o parte care nu numește niciunul e din materialul elementului. Planurile, secțiunile și fațadele hașurează, umplu și unesc atunci tăietura după aceste materiale, ca la un perete, iar exportul IFC le scrie. **Se desenează ca** al unui material (Gestionare → Materiale) spune cum se desenează oricare ar fi limba numelui său, așa că un *Conglomerato bituminoso* italian e asfalt, nu membrană; un script îl poate da și el când face materialul. Scriptul poate da elementului și tipul predefinit și tipul de obiect IFC (o grindă care e un cap de pilă) și partea de pod IFC 4.3 în care stă (o pilă, tablierul, suprastructura); acestea, și nimic din forma lui, pot fi schimbate și după. Proprietățile arată materialul elementului și pe ale părților lui, doar pentru citire, și valorile proprii ale scriptului.

Un script poate urmări din ce e făcut. Rulat din afara lui Lapin, își actualizează singur elementele când schimbi încăperea sau peretele pe care îl urmărește. Un script al proiectului care urmărește elemente e rulat din nou de Lapin după schimbarea ta, doar dacă are încrederea ta pe acest calculator, ca pas de anulare propriu numit *„<script> regenerated”*: Ctrl+Z ia înapoi doar regenerarea. Un script fără încredere nu e rulat; panoul Script spune asta.

## Cu topologicpy

[topologicpy](https://github.com/wassimj/topologicpy) lucrează cu spațiul ca celule care au fețe comune: ce încăperi se ating, grafuri ale clădirii, analize energetice și spațiale. Lapin lucrează cu el, dar **îl instalezi tu**: Lapin nu îl aduce.

1. Instalează-l într-un Python al lui. Rulează pe PythonOCC, care vine din conda-forge, așa că un mediu conda e calea ușoară:

   ```sh
   conda create -n topology -c conda-forge python=3.11 pythonocc-core
   conda run -n topology python -m pip install topologicpy
   ```

2. În **Preferințe → Avansat**, alege mediul acela (*conda: topology*).
3. În panoul Script, `lapin` are trei ajutoare:
   - `lapin.from_topologic(forma, "IfcBuildingElementProxy", name="…")` pune în model, ca element, o formă făcută de topologicpy: o Cell ca un element, un CellComplex ca un element cu câte o parte pentru fiecare celulă, o listă sau un Cluster ca câte un element. Dicționarul ei merge cu ea ca valorile scriptului (Proprietăți le arată). Dă-i un `global_id` făcut cu `lapin.global_id("forma-mea", "scriptul-meu")` și, rulat din nou, scriptul actualizează același element, forma și valorile lui, în loc să adauge altul.
   - `lapin.to_topologic(elemente)` dă celule topologicpy din elementele Lapin (pereți, plăci, încăperi…), fiecare cu GlobalId-ul, clasa și numele în dicționarul ei; `kind="cellcomplex"` le unește într-un CellComplex în care fețele care se ating sunt comune.
   - `lapin.topologic_adjacency(cellcomplex)` spune ce celule au o față comună.

```python
from topologicpy.Cell import Cell
from topologicpy.Vertex import Vertex

prism = Cell.Prism(origin=Vertex.ByCoordinates(5, 5, 1.5), width=2, length=3, height=3)
lapin.from_topologic(prism, name="Prism", global_id=lapin.global_id("prism", "my-script"))

rooms = lapin.model.of("IfcSpace")
cc = lapin.to_topologic([*rooms, *lapin.model.walls], kind="cellcomplex")
lapin.topologic_adjacency(cc)
```

Încăperile se opresc la fețele pereților, așa că două încăperi cu un perete între ele nu se ating: pune și pereții în CellComplex.

### Ce încăperi sunt vecine

Ca să afli ce încăperi sunt vecine nu ai nevoie de topologicpy: `lapin.room_adjacency()` spune, pentru fiecare încăpere, încăperile de lângă ea și pereții dintre ele, apoi încăperile de deasupra și de dedesubt și planșeul dintre ele.

```python
names = {e.id: e.name for e in lapin.model}
for room, near in lapin.room_adjacency().items():
    for n in near:
        print(names[room], "→", names[n["room"]], [names[x] for x in n["through"]], n["direction"])
```

Fiecare vecin vine cu `through` (pereții, planșeele sau acoperișurile dintre cele două; gol când încăperile se ating, peste un separator de încăperi), `area` (câți m² din ele stau față în față) și `direction` (`horizontal`, `up` sau `down`). Dă-i încăperi sau un etaj ca să le privească doar pe acelea (`lapin.room_adjacency(lapin.model.storey())`). Un perete sau un planșeu mai gros de 1 m nu e privit prin el (`max_gap=1.5` ca să schimbi asta).

Exemplul `topologic_bridge.py` (în `python/examples` din depozitul Lapin) scrie vecinii fiecărei încăperi și pereții dintre ele, face din aceleași încăperi și pereți un CellComplex topologicpy și pune lângă ele o formă în L făcută de topologicpy.

Exemplul `bridge_rebar.py` (în `python/examples` din depozitul Lapin) construiește de la zero un pod rutier mic: două deschideri de 14 m, un tablier lat de 10 m cu o grindă de margine pe fiecare parte, două culei și o pilă cu căpătâiul ei, fiecare un corp calculat de script, în care se găzduiesc barele. Apoi îl umple cu bare libere, circa 4 700 de seturi (circa 14 000 de bare, numărând copiile fiecărui set de trei): barele de jos și de sus ale tablierului, etrieri de forfecare, etrieri, frete, bare în U cu cârlige de 135° și rețelele fundațiilor, toate cu oțelul, diametrele și raza de îndoire din regulile proiectului. Barele merg în câteva loturi (un pas de undo fiecare, cu progres), iar scriptul scrie timpul fiecăruia, lungimea desfășurată și masa. `--dry-run` numără barele fără motor, `--no-bars` face doar betonul, iar `--density 0.05` face un model mai rar (circa 1 200 de bare). Podul întreg se deschide în fereastră: copiile unui set circulă ca o singură formă și câte o poziționare, iar planul lui se desenează în câteva secunde. Barele continuă în elementul vecin cum le desenează un proiectant: barele stâlpului stau pe rețeaua fundației într-o bară în L și se termină în căpătâi cu un cârlig de 135°, barele peretelui culeei sunt bare în L pe rețeaua fundației lor și se termină sus cu un cârlig, iar barele de jos ale tablierului, în tronsoanele de capăt, se întorc în jos în peretele culeei, pe 40 de diametre. O astfel de bară aparține elementului pe care îl armează și e ancorată în celelalte (`anchorHosts`, vezi [Ancorată în](rebar.md#bare-libere-în-model)): fiecare punct al ei se verifică față de elementul în care se află, cu acoperirea acestuia, așa că verificarea de la sfârșitul rulării („none flagged”) este una reală și pentru aceste bare, iar rularea scrie lungimea pe care o are fiecare în elementele în care e ancorată. Fiecare bară își urmează elementul: muți un stâlp și barele lui vin cu el, iar ale fundației rămân pe loc. `--group 40` face seturi de până la 40 de copii, straturi întregi, în loc de seturi de trei (circa 430 de seturi pentru aceleași bare), ca un plan sau o secțiune să poată arăta un set prin câteva din barele lui (vezi [Barele arătate](rebar.md#barele-arătate-și-capetele-șirului)).

Când un script importă un pachet pe care Python-ul lui nu îl are, panoul spune asta: *topologicpy nu este instalat în Python-ul folosit de Lapin (…). Instalează-l acolo sau alege alt Python în Preferințe → Avansat.*, cu felul în care se instalează când Lapin îl știe, iar **Alege alt Python…** deschide pagina din Preferințe. La fel pentru orice pachet (numpy, ifcopenshell…).

## Siguranța

Un script poate face orice poți face tu pe acest calculator: rulează în Python-ul tău, cu drepturile tale. Rulează scripturi scrise de tine sau în care ai încredere; un script al proiectului și unul instalat întreabă mai întâi.

Un invitat al unei sesiuni partajate nu poate rula scripturi pe calculatorul tău, nu poate pune unul în proiectul tău și nici nu poate șterge, redenumi sau muta un script al proiectului; un script se conectează doar la Lapin-ul de pe propriul lui calculator, iar întrebările lui se pun doar în fereastra ta.

Doar tu, la fereastra Lapin, poți da acordul: să ai încredere într-un script al proiectului, să răspunzi la întrebarea unui script, să instalezi sau să pornești o extensie, să lași un site să se conecteze sau să pornești partajarea. Un script, un agent AI sau orice alt program de pe acest calculator este refuzat, chiar dacă lucrează cu Lapin (*Only the person at the Lapin window can trust scripts, install extensions or let others in.*); poate totuși să retragă încrederea, să oprească o extensie sau să oprească partajarea.

## Pentru dezvoltatori

Ce oferă `lapin` (comenzile, interogările, loturile, modelul, evenimentele) e descris în ghidul pentru dezvoltatori, *Lapin from Python* (`docs/python.md` în depozitul lui Lapin); pachetul e pe PyPI ca `lapinbim`.

Un program de pe calculatorul tău găsește Lapin pe portul **14912**; un al doilea Lapin deschis în același timp ia 14913, și tot așa. Cu mai multe deschise, programul întreabă care (`lapin.connect(project="Casa")`); ca să impui unul, setează `LAPIN_PORT`.

### Notebook-uri Jupyter

Un notebook din afara lui Lapin poate comanda Lapin-ul deschis, fără panoul Script: `pip install lapinbim` în Python-ul notebook-ului (3.11 sau mai nou), apoi

```python
import lapinbim as lapin
lapin.info().product.name
with lapin.batch("Din notebook"):
    lapin.execute("architecture.addWall", {"x1": 0, "y1": 0, "x2": 3, "y2": 0})
```

Pereții apar imediat în fereastră, iar lotul e un singur pas de undo. Merge într-un kernel Jupyter ca în orice program (testat cu ipykernel). Merge doar cu aplicația desktop, nu cu Lapin în browser, iar Python-ul notebook-ului are drepturile tale, ca în nota de siguranță de mai sus.

Un lot lung (mii de bare, de exemplu) se vede în fereastră cât rulează: un panou, „Un script modifică modelul”, cu pașii făcuți din total, care dispare la sfârșit. În script, `lapin.batch("Bare", progress=True)` scrie același număr, iar `idle=60` renunță doar dacă Lapin nu spune nimic un minut (un lot care rulează trimite un semn de viață la câteva secunde).
