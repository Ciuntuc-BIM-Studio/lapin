---
title: Ajutor și feedback
order: 130
summary: Ask Me, întrebările la care răspunde, cum raportezi o problemă, limba și actualizările.
---

## Ask Me

Apasă **Ask Me**, iepurașul din dreapta sus, sau tasta <kbd>F1</kbd> oriunde. Scrie întrebarea cu cuvintele tale, în limba interfeței; întrebările sugerate, răspunsurile și butoanele sunt tot în acea limbă. Zece dintre cele mai frecvente subiecte (unitățile, copierea și mutarea, importul unui DWG sau PDF, frontoanele acoperișului, nivelurile, tipărirea în PDF, pereții, scările, salvarea, secțiunile) sunt scrise în toate cele 20 de limbi; pentru celelalte răspunsul e deocamdată în engleză (și în română), iar întrebarea o poți pune în orice limbă. O întrebare care nu se potrivește bine cu nimic nu primește niciun răspuns, în loc de unul greșit, și oferă să ne fie trimisă sau să fie pusă pe forum. Ask Me răspunde din întrebările puse înainte de utilizatori, iar un buton te duce direct în locul potrivit din aplicație.

![Ask Me răspunde cum copiezi un perete](shots/ask-me.webp)

Dacă Ask Me nu are răspuns, **Trimite întrebarea** ne-o trimite nouă. Îi răspundem, iar răspunsul se adaugă în Ask Me pentru toți. **Întreabă pe forum** întreabă în schimb utilizatorii și fanii Lapin: deschide un subiect nou pe forum, cu întrebarea ta ca titlu.

## Meniurile din bara de sus

Meniurile de la începutul rândului cu taburi au **File**, **Edit** (anulare și refacere, selectare și căutare, ștergere, Preferences), **Project** (informațiile și setările proiectului, niveluri, locație, standarde, materiale, profile, legături, versiuni, faze, verificare, Save as template…) și **Tools** (Commands…, panourile Script și Graphs, My tools, Quick tools, Extensions…, Interface…, Keyboard shortcuts…). Sunt făcute din comenzi care există deja și își arată tastele: [Meniurile Editare, Proiect și Unelte](interface.md#meniurile-editare-proiect-și-unelte) le listează.

## Meniul de ajutor

Butonul **?** de lângă Ask Me deschide meniul de ajutor:

![Meniul de ajutor](shots/help-menu.webp)

- **Întreabă Lapin…** deschide Ask Me.
- **Ghidul utilizatorului** deschide acest ghid, în limba interfeței.
- **Keyboard shortcuts…** deschide lista tuturor comenzilor la care ajunge tastatura, cu tastele pe care le-ai setat (vezi [Interfața și scurtăturile](interface.md)). E și sub **Tools**, în bara de sus.
- **Raportează o problemă…** ne spune ce n-a mers, sau ne trimite o idee ori o întrebare. Spune ce s-a întâmplat și ce te așteptai, și adaugă o captură de ecran dacă ajută. Versiunea aplicației, ultimele ei mesaje de eroare și ce desenează Lapin pe calculatorul tău (placa grafică și driverul ei, scara ecranului, iar în aplicația desktop sistemul și vizualizatorul web) pleacă împreună cu raportul.
- **Mesaje…** arată răspunsurile la rapoartele tale. Apare după ce ai cerut prima dată un răspuns.
- **Forum** deschide forumul Lapin (forum.lapinbim.com), unde utilizatorii și fanii vorbesc, își arată lucrările și se ajută între ei. Forumul e în engleză, dar poți scrie în limba ta.
- **Întreabă pe forum…** deschide un subiect nou pe forum, în categoria Lapin, cu versiunea aplicației trecută sub textul tău. Nimic altceva despre calculatorul sau proiectul tău nu pleacă odată cu el. Te autentifici pe forum și publici subiectul acolo.
- **Comunitatea (Skool)** e locul cursurilor și al celorlalte materiale ale echipei.
- **Conectează un agent AI…** (doar în aplicația desktop) dă comenzile care leagă Claude Code, Claude Desktop, Gemini CLI sau alt client MCP de Lapin-ul deschis: vezi [Conectează un agent AI](mcp.md).
- **Caută actualizări…** există doar în aplicația desktop.
- **Depanare** e drumul înapoi când Lapin se poartă ciudat după o setare sau o extensie:
  - **Repornește în mod sigur** pornește Lapin din nou fără extensii (în aplicația desktop nici motorul nu încarcă vreuna) și cu spațiul de lucru și preferințele implicite ale Lapin. Setările tale nu sunt atinse: revin la următoarea pornire normală. O bandă în partea de jos a ferestrei spune că modul sigur e pornit, cu **Repornește normal** și **Resetează preferințele…**.
  - **Resetează preferințele…** pune preferințele și spațiul de lucru (panourile, panglica și barele, scurtăturile, afișarea, opțiunile ținute minte de unelte) înapoi la cele implicite ale Lapin și pornește Lapin din nou. Bibliotecile tale (cartușe, simboluri, hașuri, documente, liste de prețuri, Uneltele mele), proiectele recente, limba, extensiile și conturile rămân.

  Când Lapin nu ajunge nici până la meniu: după două porniri la rând care nu s-au încheiat, următoarea e singură în mod sigur. În versiunea web adaugă `?safe=1` la adresă; aplicația desktop pornește în mod sigur și cu `--safe` în linia de comandă sau cu `LAPIN_SAFE=1` în mediu.

  Dacă vizualizarea 3D spune că contextul grafic nu este disponibil, calculatorul sau fereastra web a rămas fără contexte grafice (prea multe ferestre 3D și previzualizări deschise) sau driverul grafic s-a resetat. Lapin încearcă de două ori, iar dacă pierde contextul în timpul lucrului reface singur vizualizarea, cu camera unde ai lăsat-o. Închide celelalte ferestre 3D și previzualizări și apasă **Încearcă din nou**; dacă se repetă, repornește Lapin.
- **Despre Lapin…** arată versiunea, licența, un link spre codul sursă și ce înseamnă helpware. La **Grafică și sistem** arată ce desenează Lapin pe acest calculator: placa grafică și driverul ei, dacă desenul se face în software (de procesor, fără placa grafică: mult mai încet), scara ecranului și, în aplicația desktop, sistemul și vizualizatorul web în care se desenează fereastra. Pe Linux adaugă sesiunea (Wayland sau X11), mediul desktop, comutatoarele WebKitGTK setate și plăcile grafice așa cum le listează sistemul (producătorul, modelul, driverul și care a pornit ecranul). WebKitGTK nu spune paginilor web numele plăcii grafice: răspunde *Apple GPU* pe orice calculator, așa că Lapin marchează acel nume ca înlocuitorul vizualizatorului web, iar rândul cu plăcile grafice e cel de crezut. Arată și ce ține motorul în memorie (heap-ul lui și cât i-a dat sistemul, elementele construite) și, cu o vedere 3D deschisă, câte elemente desenează comasat (și câte dintre ele ca copii ale aceleiași forme, cum sunt piesele unui tip de mobilier sau ușile și ferestrele unui tip, și câte copii sunt prea puține ca să fie desenate împreună), câte singure și de ce, și cât durează un cadru: ce îi trebuie unui raport despre un proiect lent sau greu. **Copiază** copiază totul ca text. Lipește-l în raport sau în postarea de pe forum când Lapin merge greu sau desenează greșit, mai ales pe Linux: de multe ori arată cauza imediat.

  ![Despre Lapin](shots/about.webp)
- **English · Română · Español · Deutsch · Français · Dansk · Italiano · Polski · Português (Brasil) · Português (Portugal) · ພາສາລາວ · 简体中文 · Ελληνικά · Svenska · ไทย · Русский · Українська · Lietuvių · 日本語 · עברית · Tiếng Việt** alege limba interfeței. Alegerea ta se ține minte pe acest calculator. Ghidul e în primele nouă (în laoțiană, chineză, greacă, suedeză, thailandeză, rusă, ucraineană, lituaniană, japoneză, ebraică și vietnameză se deschide în engleză), iar **Ghidul utilizatorului** îl deschide în limba aleasă; meniul din capul fiecărei pagini a ghidului îl trece în altă limbă.

## Răspunsuri la rapoartele tale

Un raport e anonim dacă nu ceri un răspuns. Ca să primești unul, bifează **Aș vrea un răspuns** în formularul de raport. Poți adăuga un **Pseudonim (opțional)**, ca să știm cum să ne adresăm.

![Formularul de raport cu răspuns cerut](shots/report-reply.webp)

- **Ce se păstrează.** Păstrăm pseudonimul tău și raportul. Nu avem nevoie de numele tău, de adresa de e-mail sau de un cont. Ca orice raport, are cu el versiunea aplicației și ultimele ei erori. Serverul mai păstrează o formă amestecată (hash) a adresei tale de rețea, doar ca să limiteze câte rapoarte vin din același loc. Răspunsurile apar doar în Lapin, niciodată pe e-mail. O conversație se păstrează 12 luni după ultimul mesaj, apoi pseudonimul e șters din ea.
- **Fără cont.** Prima dată când ceri un răspuns, aplicația face o cheie privată și o ține pe acest calculator. Cu raportul pleacă doar amprenta cheii, niciodată cheia. Aplicația desktop și browserul au fiecare cheia lor.
- **Citirea răspunsurilor.** Când sosește un răspuns, pe butonul **?** apare un număr și o notificare te anunță. **? → Mesaje…** îți arată rapoartele, fiecare cu conversația ei. Scrie răspunsul sub conversație și apasă **Trimite**. Dacă răspunzi la un raport închis, el se redeschide. Cât timp răspunsurile sunt pornite, aplicația verifică dacă ai mesaje noi la pornire și la fiecare 15 minute.
- **Setări**, în josul ferestrei Mesaje:
  - **Pseudonim**: schimbi numele care apare pe rapoartele tale.
  - **Oprește răspunsurile**: aplicația nu mai verifică. Cheia rămâne, deci **Repornește răspunsurile** le aduce înapoi.
  - **Uită-mă…**: șterge pseudonimul și cheia ta din toate rapoartele tale de pe serverul nostru și șterge cheia de pe acest calculator. Rapoartele și mesajele lor rămân, fără niciun nume, iar tu nu le mai poți citi și nu mai poți răspunde la ele.
  - **Folosește pe alt dispozitiv**: **Arată codul meu** îți arată cheia ca pe un cod de copiat. Pe celălalt calculator, lipește-l la **Un cod de pe alt dispozitiv** și apasă **Folosește acest cod**. Cine are codul îți poate citi mesajele și le poate răspunde, deci păstrează-l ca pe o parolă.

## Actualizări

Aplicația desktop caută o versiune mai nouă când pornește și te întreabă înainte s-o instaleze. Poți verifica și din **? → Caută actualizări…**. Versiunea web e mereu cea mai nouă.
