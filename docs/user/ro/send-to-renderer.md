---
title: Trimite în Twinmotion sau D5
order: 110.5
summary: O scenă Twinmotion sau D5 Render ține pasul cu modelul: Lapin rescrie un fișier la fiecare salvare, iar programul de randare îl reîncarcă dintr-un clic, cu materialele lui.
---

**Fișier → Export → Trimite la randare…** scrie modelul într-un fișier pe care îl citește un program de randare și îl ține la zi. De fiecare dată când salvezi proiectul, Lapin scrie din nou fișierul în același loc, cu același nume. În programul de randare apeși un singur buton ca să-l reîncarci, iar ce ai pus acolo (materiale, plante, oameni, lumini) rămâne.

- **Twinmotion** citește un fișier GLB. Merge cu Lapin așa cum e.
- **D5 Render** citește un fișier FBX, pe care Lapin îl scrie prin **extensia FBX**, gratuită. Fără ea, D5 e gri în dialog; **Instalează din store** deschide extensia în Fișier → Extensii…, apoi trimiți din nou la D5.
- **Godot** scrie același GLB și, lângă el, viewer-ul propriu al Lapin pentru motorul gratuit Godot, care reîncarcă modelul singur după fiecare salvare (vezi [Trimite în Godot](#trimite-în-godot) mai jos).
- **Altul (GLB)** scrie același GLB pentru orice alt program care reîncarcă un fișier (Blender, un vizualizator web).

Trimite la randare merge doar în aplicația desktop: browserul nu are un fișier pe care să-l țină la zi. În browser folosește **Exportă 3D…** (vezi [Import și export](import-export.md)).

![Trimite la randare, cu Twinmotion ales](shots/send-to-renderer.webp)

## Trimiterea modelului

1. Salvează proiectul o dată, ca fișierul să aibă un dosar în care să meargă. Implicit merge lângă proiect, ca *Casa.render.glb* pentru *Casa.lapin*; **Alege…** îl pune în altă parte.
2. Alege **Programul de randare**.
3. Alege **Vederea**: **tot modelul**, sau o vedere 3D salvată, care trimite ce arată vederea. Cu faze, alege **Faza** ca să trimiți clădirea cum e la sfârșitul ei. **Originea** e punctul de bază al proiectului dacă nu alegi altfel, ca modelul să rămână pe loc în randare când se mută punctul de topografie.
4. **Include**: **luminile modelului** (luminile de panou devin spoturi, iar dialogul o spune), **camerele vederilor** (câte una pe vedere 3D salvată, cu numele ei) și **soarele**, la ziua și ora vederii 3D din față (**Vedere → Soare și umbre**).
5. **Plante**: **Plantele realiste ale lui Lapin** (implicit) sau **Corpuri simple (de înlocuit în programul de randare)**; vezi [Modelul realist](#modelul-realist) mai jos.
6. Lasă bifat **Ține la zi (rescrie la salvare)** și apasă **Trimite**.

Prima dată, importă fișierul în programul de randare cum imporți orice model. După aceea, de fiecare dată când salvezi în Lapin, apasă **Reimport** în Twinmotion sau **Reload** în D5. Lapin nu cere niciodată singur reîncărcarea: niciunul dintre programe nu lasă alt program să facă asta fără pluginul lui.

Dacă trimiți la un program care are deja o legătură, dialogul editează legătura: fișierul rămâne unde e, iar **Actualizează și scrie** îl scrie imediat cu noile opțiuni. Pentru o a doua copie în altă parte, apasă **Legătură nouă…** lângă fișier.

## Modelul realist

Fișierul are modelul cum îl arată vederea 3D în **Vedere → Calitate afișare → Realist**, nu corpurile lui simple, colorate:

- **Copacii, arbuștii, gardurile vii, iarba și culturile** sunt chiar plantele vederii realiste, fiecare cum stă în vedere: același trunchi, aceleași ramuri și frunze, același loc, aceeași rotire, mărime și nuanță. Merg și plantele adăugate de o extensie (roșiile, porumbul și florile grădinii). Fișierul ține o singură copie din fiecare fel de plantă și o așază de mai multe ori, așa că un lan de o mie de plante rămâne mic, iar Twinmotion îl ia ca instanțe.
- **Materialele își poartă texturile**: cărămida, betonul, lemnul, tencuiala, piatra sau plăcile pe care le desenează vederea realistă, în culoarea și la mărimea lor. Un material cu imaginea lui proprie își păstrează imaginea.
- Materialele plantelor sunt puține și numite după ce sunt, *Leaves (Tei)*, *Grass (Gazon)*, *Bark (broadleaf)*, ca să le poți înlocui în programul de randare ca pe oricare altele.

Fiecare plantă e un obiect al ei, sub plantația ei (*Tei 1*, *Tei 2*…), deci le poți ascunde sau înlocui și acolo. Dacă vrei copacii programului de randare, alege **Corpuri simple (de înlocuit în programul de randare)**: fiecare plantație pleacă atunci ca un corp simplu, cel din celelalte vederi, un loc în care să pui plantele programului de randare.

Plantele realiste merg în fișierele GLB. Fișierul FBX pentru D5 duce deocamdată corpurile simple (cu texturile).

Dacă schimbi o plantație și fișierul se scrie înainte ca Lapin să-i fi crescut plantele noi (salvarea automată a unei sesiuni partajate, imediat după schimbare), plantația pleacă o dată ca un corp simplu, iar notele legăturii o spun; următoarea salvare sau **Rescrie acum** îi pune plantele la loc. Cerul, solul din jurul terenului și efectele de lumină ale vederii realiste sunt ale programului de randare și nu intră în fișier.

## Ce păstrează programul de randare

Twinmotion și D5 recunosc ce ai pus după numele obiectului, numele materialului și locul obiectului în arborele fișierului. Lapin le ține pe toate trei la fel de la o scriere la alta:

- **Obiectele își păstrează numele.** Fiecare element primește la prima scriere numele lui și GlobalId-ul, și păstrează numele chiar dacă îl redenumești în Lapin.
- **Materialele își păstrează numele.** Un material păstrează numele pe care l-a avut la prima scriere a fișierului, chiar dacă îl redenumești în Lapin, ca programul de randare să nu piardă ce i-ai pus. Un material nou intră cu numele lui. Ca fișierul să primească totuși numele noi, alege **Redenumește materialele în randare…** din starea legăturii (mai jos): programul de randare vede atunci fiecare material redenumit ca pe unul nou, fără ce i-ai pus acolo. Undo anulează redenumirea.
- **Arborele rămâne același**: proiectul, clădirea, un grup pe etaj, elementele. Un element mutat pe alt etaj își schimbă locul în arbore, iar Twinmotion resetează ce ai schimbat pe acel obiect. După o asemenea scriere, starea legăturii arată un avertisment, cu elementele numite în descrierea lui. Dacă muți des elemente între etaje, bifează **Plat (fără etaje)**: fiecare element stă atunci direct sub clădire, iar o mutare între etaje nu schimbă nimic în arbore.

Materialele pleacă din Lapin complete (culoare, texturi, rugozitate, metalicitate, sticlă), așa că și un material resetat de programul de randare arată bine.

## Legătura în bara de stare

![Starea legăturii în bara de jos](shots/send-to-renderer-status.webp)

Fiecare legătură apare în bara de jos ca *Twinmotion · Casa.render.glb · 12:03*: programul, fișierul și ora ultimei scrieri. Se învârte cât se scrie fișierul și se face roșie dacă nu a putut fi scris (un fișier blocat de alt program, un dosar fără drept de scriere); descrierea ei spune de ce. Salvarea nu eșuează niciodată din cauza unei legături.

Clic pe ea pentru meniul ei:

- **Rescrie acum** scrie fișierul imediat, chiar dacă nu s-a schimbat nimic.
- **Editează…** deschide dialogul pe această legătură.
- **Redenumește materialele în randare…** dă fișierului numele de acum ale materialelor (vezi mai sus).
- **Arată în dosar** deschide dosarul fișierului.
- **Deschide în Twinmotion** sau **Deschide în D5 Render** deschide fișierul cu programul cu care calculatorul tău deschide acel fel de fișier. Pentru o legătură la Godot, **Deschide în Godot** deschide în Godot proiectul viewer-ului Lapin.
- **Oprește** scoate legătura. Fișierul rămâne unde e; programul de randare își păstrează scena.

O legătură face parte din proiect: se salvează cu el, revine când proiectul se deschide și se anulează ca orice schimbare.

## Trimite în Godot

[Godot](https://godotengine.org) e un motor de jocuri gratuit și open-source (MIT). Cu **Godot** ales ca program de randare, Lapin scrie GLB-ul și, lângă el, un mic proiect Godot al său: pentru *Casa.render.glb*, dosarul *Casa.render-godot*. Îți trebuie Godot 4.4 sau mai nou, de pe godotengine.org (Lapin nu îl instalează).

1. Trimite modelul la **Godot** ca mai sus, cu **Ține la zi** bifat.
2. Deschide *project.godot* din dosar în Godot (sau **Deschide în Godot** din starea legăturii) și apasă **Run** (<kbd>F5</kbd>).
3. Lucrează în Lapin ca de obicei. Cât timp proiectul e deschis în Lapin, viewer-ul urmează fiecare schimbare pe măsură ce o faci (un zid mutat, un material schimbat, o ușă ștearsă), fără salvare: găsește singur Lapin și scrie *Live with Lapin* sub fișier, în panou. Fără Lapin arată fișierul și îl reîncarcă după fiecare salvare. În ambele cazuri camera rămâne unde era.

Panoul viewer-ului, în stânga (<kbd>H</kbd> îl ascunde; e în engleză):

- **File**: fișierul, când a fost încărcat ultima dată, câte obiecte și triunghiuri are; **Reload**, **Open…** (alt GLB), **Screenshot** (un PNG lângă fișier) și **Reload when Lapin saves**.
- **View**: vederile din colțuri, nivelul ochilor, de sus și **Frame**; camerele vederilor 3D salvate, când fișierul le are; unghiul de vedere și viteza pentru <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> (mers) și <kbd>Q</kbd> <kbd>E</kbd> (jos, sus).
- **Walk**: **Walk in first person** (sau <kbd>V</kbd>) te pune pe picioare: din afară, pe sol, în fața a ce arată mijlocul vederii; înăuntru, pe podeaua la care te uiți. Mouse-ul rotește privirea, <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> pentru mers, <kbd>Shift</kbd> pentru alergat, <kbd>Space</kbd> pentru săritură, un clic numește elementul de sub cruce, iar <kbd>V</kbd> sau <kbd>Esc</kbd> te scoate. Podelele te țin și zidurile te opresc; treptele de până la 40 cm le urci. Reglezi înălțimea ochilor și viteza de mers; **Pass through doors and plants** te lasă să treci prin uși (bifat implicit); cu **Floors and walls** debifat zbori prin orice (<kbd>E</kbd> <kbd>Q</kbd> sus și jos). **Carry a lantern** luminează încăperile din jurul tău cât mergi, pentru un model fără lumini; luminile modelului (trimise cu **luminile modelului**) îl luminează așa cum sunt.
- **Sun**: **Lapin's sun** ia soarele din fișier (bifează **soarele** când trimiți); sau îi dai tu direcția, înălțimea, puterea și temperatura de culoare, plus umbrele.
- **Sky and light**: expunerea, lumina cerului, ceața, iluminarea globală, ocluzia ambientală, lumina indirectă și strălucirea.
- **Ground**: un sol sub model (la nivelul terenului modelului, când are unul) și culoarea lui.
- **Storeys**: ascunde sau arată fiecare etaj (nu și cu **Plat (fără etaje)**).
- **Element**: clic pe un element ca să-i vezi numele, GlobalId-ul, clasa, tipul și etajul; **Hide**, **Isolate** și **Show all**.
- **Quality**: Fast, Balanced sau Best, pentru calculatoare mai lente sau mai rapide.

În vedere tragi cu butonul stâng ca să rotești, cu cel drept sau din mijloc ca să muți, și dai din rotiță pentru zoom. Ce pui în panou rămâne și data viitoare. Lapin rescrie scripturile viewer-ului când un Lapin mai nou aduce un viewer mai nou, doar dacă nu le-ai schimbat tu; fișierul proiectului și scena le poți schimba în Godot cum vrei.

## Trimite la Blender

**Fișier → Export → Trimite la Blender…** ține o scenă Blender în pas cu modelul. Lapin scrie modelul într-un dosar ales de tine ca `lapin-live.glb` (formele repetate scrise o singură dată), cu un `manifest.json` alături, iar extensia **Lapin LiveSync** din Blender îl reîncarcă, păstrând ce ai făcut în Blender: materialele tale cu același nume, camerele, luminile și lumea. E în aplicația desktop; browserul n-are un dosar în care să scrie.

![Trimite la Blender: dosarul și sincronizarea continuă](shots/send-to-blender.webp)

- **Dosar.** Unde merg cele două fișiere; **Alege…** îl alege. Lapin ține minte dosarul pentru fiecare proiect pe acest calculator și, prima oară, propune un dosar `blender-sync` lângă un proiect salvat.
- **Sincronizează continuu.** Scrie din nou modelul după fiecare modificare, la puțin timp după ce te oprești din editat. Fără el, **Trimite** scrie o singură dată. Cât rulează, în bara de stare stă un chip **Blender** cu ora ultimei scrieri: un clic pe el dă **Rescrie acum**, **Editează…**, **Arată în dosar** și **Oprește**. Deschiderea altui proiect îl oprește.
- **Cum instalezi extensia în Blender** deschide acest ghid. Extensia e fișierul `scripts/blender-livesync/lapin_livesync.py` din sursa Lapin (github.com/Ciuntuc-BIM-Studio/lapin-pro): în Blender alege **Edit → Preferences → Add-ons → Install…**, indică fișierul, apoi bifeaz-o. Panoul ei e în bara laterală a vederii 3D (<kbd>N</kbd>), la fila **Lapin**: alege același dosar, apoi **Sync Now**, sau **Auto Sync** ca să se reîncarce ori de câte ori scrie Lapin.

![Chipul Blender și meniul lui](shots/send-to-blender-status.webp)

Nimic din scena Blender nu se întoarce în Lapin: legătura merge într-o singură direcție, de la model la Blender.
