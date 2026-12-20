---
title: Tablă de idei
order: 46.4
summary: Schițezi încăperile unei case ca poligoane pe o tablă a lor, cu note, decizii și conectori; vezi cine se învecinează cu cine, apoi construiești anvelopa din încăperi într-un singur pas.
---

O **tablă de idei** e o foaie pentru prima idee a unui plan: încăperi desenate aproximativ ca poligoane, note, cartonașe de decizie și pași, și săgeți între ele. Lapin citește încăperile ca pe un plan: conturul, laturile comune a două încăperi, cine se învecinează cu cine și ariile. Când ideea se leagă, **Construiește anvelopa** trimite încăperile în [Anvelopă](shell.md), care construiește pereții, planșeele și încăperile. Tabla e o schiță în fața anvelopei, nu o a doua anvelopă: tot ce urmează se editează în anvelopă.

Tabla rămâne doar în proiect. Nimic de pe ea nu se desenează în planuri sau în 3D și nimic nu ajunge în IFC. Ce construiește anvelopa din ea se exportă ca de obicei.

## Deschizi o tablă

**Arhitectură → Tablă de idei** deschide tabla lângă vederea în care lucrezi. Prima dată face o tablă nouă pe nivelul activ. Browserul de proiect arată tablele la **Table de idei** (în **Toate** și **Altele**). Un clic deschide o tablă, iar **+** face una nouă. În bara tablei, lista alege o tablă și **+** face încă una.

![O tablă de idei: patru încăperi care se ating, un cartonaș de decizie și doi conectori](shots/ideation-board.webp)

## Desenezi

Uneltele din bară:

- **Selectează și mută**: un clic selectează un element, iar o tragere îl mută. O tragere pe o parte goală a tablei o deplasează, iar rotița mărește sau micșorează. <kbd>Delete</kbd> șterge ce e selectat.
- **Panoramare**: tragi ca să muți tabla.
- **Încăpere**: dai clic în colțurile încăperii, apoi din nou în primul colț, dublu clic sau <kbd>Enter</kbd> ca s-o închizi. <kbd>Backspace</kbd> ia înapoi ultimul colț, iar <kbd>Esc</kbd> renunță la încăpere. Colțurile se prind de grila de 10 cm și de colțurile încăperilor deja desenate, așa că încăperile se întâlnesc exact.
- **Notă**, **Decizie** și **Pas**: un clic unde vrei cartonașul.
- **Conectează**: un clic pe două încăperi sau note. Lista de lângă unealtă spune ce înseamnă săgeata: **Alăturat de**, **Ușă între**, **Depinde de** sau **Decizie**. Un conector leagă doar două elemente de pe aceeași tablă.

Încăperile care se ating au o latură comună. Latura comună se desenează subțire, iar conturul gros. Încăperile ale căror colțuri sunt la cel mult un milimetru una de alta se socotesc lipite, chiar și când una se oprește de-a lungul laturii alteia, ca într-un T. Două încăperi care se suprapun sunt arătate sub câmpurile tablei, ca să le desenezi una lângă alta.

Fiecare gest e un pas pe care **Anulează** îl ia înapoi. Când ștergi o încăpere sau o notă, pleacă și conectorii ei. **Șterge tabla** o șterge cu tot ce e pe ea, iar anvelopa construită din ea rămâne.

## Câmpurile unei încăperi

Selectezi o încăpere ca să-i vezi câmpurile lângă tablă: **Nume**, **Funcțiune** (Living, Bucătărie, Dormitor, … și cele exterioare: Terasă, Balcon, Logie, Pridvor), **Stare** (Ciornă, Propusă, Aprobată, Blocată), **Aria țintă** și aria desenată. O notă are **Titlu** și **Text**.

![O încăpere selectată: numele, funcțiunea, starea și aria țintă](shots/ideation-room.webp)

## Construiești anvelopa

**Construiește anvelopa** (**Actualizează anvelopa** după ce e construită) face din încăperi o anvelopă, într-un singur pas de anulare:

- corpul anvelopei e conturul încăperilor, pe **Nivelul** tablei, cât e de înalt acel nivel;
- fiecare încăpere devine o încăpere a anvelopei, cu numele și funcțiunea ei. O terasă, un balcon, o logie sau un pridvor devin spațiu exterior, iar o scară devine scara;
- de-a lungul fiecărei laturi comune se trage o linie, așa că pereții stau între încăperi. Între două bucăți ale aceleiași încăperi nu e perete;
- dintre conectorii dintre încăperi, **Alăturat de** devine cerința ca cele două încăperi să se atingă, iar **Ușă între** cerința unei uși între ele. Amândouă se verifică la **Verificări** în anvelopă.

Apoi vine în față planul nivelului, cu casa. Dublu clic pe ea ca s-o editezi în anvelopă, ca pe orice anvelopă. Dacă construiești din nou după ce tabla s-a schimbat, se rescrie aceeași anvelopă. Pereții și încăperile își păstrează ID-urile, iar ce ai pus în anvelopă (stilul, regulile, cerințele adăugate) rămâne. Ce ai modificat în anvelopă la corp sau la linii e înlocuit cu ce e pe tablă la următorul **Actualizează anvelopa**.

Ce trece de la o încăpere: numele, funcțiunea, aria țintă și, când le-a pus un script, lățimea minimă și proporția cea mai mare. O încăpere blocată rămâne blocată în anvelopă. Ușile și ferestrele pe laturi și finisajele puse de un script pe o încăpere a tablei nu trec: ușile și ferestrele le pun regulile anvelopei, iar finisajele se pun pe încăperile pe care le construiește.

Încăperile trebuie să facă un singur contur: încăperile despărțite sau suprapuse sunt refuzate cu un mesaj. O curte lăsată în mijlocul încăperilor e umplută de corp și rămâne nealocată. Desenează-o ca încăpere exterioară.

![Anvelopa construită din tablă: pereții și încăperile ei în plan](shots/ideation-shell.webp)

## Jurnalul

**Păstrează un jurnal al autorilor și deciziilor** e oprit pe orice tablă nouă. Pornit, tabla ține minte cine a făcut ce și când: cine a adăugat, a schimbat, a mutat, a legat sau a șters un element, cu textul deciziei dat de un script. Autorul e cel care rulează Lapin: numele de utilizator al calculatorului tău sau, într-o [sesiune comună](sharing.md), invitatul care a făcut schimbarea. Nimeni nu-l poate scrie în locul altcuiva. **Numele și orele se păstrează în fișierul proiectului**, așa că pornește-l doar când cei care lucrează la proiect sunt de acord.

Jurnalul păstrează cele mai noi 500 de intrări. Cele vechi pleacă singure, iar **Golește jurnalul** îl golește. Intrările unei încăperi șterse rămân în jurnalul tablei.

## Pentru asistent și scripturi

**Copiază rezumatul** copiază tabla ca un text scurt (încăperi, arii, cine se învecinează cu cine, note, decizii, conectori și jurnalul când e pornit), ca să-l lipești unui asistent. Același rezumat și toate comenzile tablei (`ideation.create`, `ideation.addCell`, `ideation.connect`, `ideation.buildShell`…) sunt în catalogul de comenzi pe care îl folosesc asistentul, scripturile Python și [MCP](mcp.md).
