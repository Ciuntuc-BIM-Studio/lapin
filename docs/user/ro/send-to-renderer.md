---
title: Trimite în Twinmotion sau D5
order: 110.5
summary: O scenă Twinmotion sau D5 Render ține pasul cu modelul: Lapin rescrie un fișier la fiecare salvare, iar programul de randare îl reîncarcă dintr-un clic, cu materialele lui.
---

**Fișier → Export → Trimite la randare…** scrie modelul într-un fișier pe care îl citește un program de randare și îl ține la zi. De fiecare dată când salvezi proiectul, Lapin scrie din nou fișierul în același loc, cu același nume. În programul de randare apeși un singur buton ca să-l reîncarci, iar ce ai pus acolo (materiale, plante, oameni, lumini) rămâne.

- **Twinmotion** citește un fișier GLB. Merge cu Lapin așa cum e.
- **D5 Render** citește un fișier FBX, pe care Lapin îl scrie prin **extensia FBX**, gratuită. Fără ea, D5 e gri în dialog; **Instalează din store** deschide extensia în Fișier → Extensii…, apoi trimiți din nou la D5.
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
- **Deschide în Twinmotion** sau **Deschide în D5 Render** deschide fișierul cu programul cu care calculatorul tău deschide acel fel de fișier.
- **Oprește** scoate legătura. Fișierul rămâne unde e; programul de randare își păstrează scena.

O legătură face parte din proiect: se salvează cu el, revine când proiectul se deschide și se anulează ca orice schimbare.

## Trimite la Blender

**Fișier → Export → Trimite la Blender…** ține o scenă Blender în pas cu modelul. Lapin scrie modelul într-un dosar ales de tine ca `lapin-live.glb` (formele repetate scrise o singură dată), cu un `manifest.json` alături, iar extensia **Lapin LiveSync** din Blender îl reîncarcă, păstrând ce ai făcut în Blender: materialele tale cu același nume, camerele, luminile și lumea. E în aplicația desktop; browserul n-are un dosar în care să scrie.

![Trimite la Blender: dosarul și sincronizarea continuă](shots/send-to-blender.webp)

- **Dosar.** Unde merg cele două fișiere; **Alege…** îl alege. Lapin ține minte dosarul pentru fiecare proiect pe acest calculator și, prima oară, propune un dosar `blender-sync` lângă un proiect salvat.
- **Sincronizează continuu.** Scrie din nou modelul după fiecare modificare, la puțin timp după ce te oprești din editat. Fără el, **Trimite** scrie o singură dată. Cât rulează, în bara de stare stă un chip **Blender** cu ora ultimei scrieri: un clic pe el dă **Rescrie acum**, **Editează…**, **Arată în dosar** și **Oprește**. Deschiderea altui proiect îl oprește.
- **Cum instalezi extensia în Blender** deschide acest ghid. Extensia e fișierul `scripts/blender-livesync/lapin_livesync.py` din sursa Lapin (github.com/Ciuntuc-BIM-Studio/lapin-pro): în Blender alege **Edit → Preferences → Add-ons → Install…**, indică fișierul, apoi bifeaz-o. Panoul ei e în bara laterală a vederii 3D (<kbd>N</kbd>), la fila **Lapin**: alege același dosar, apoi **Sync Now**, sau **Auto Sync** ca să se reîncarce ori de câte ori scrie Lapin.

![Chipul Blender și meniul lui](shots/send-to-blender-status.webp)

Nimic din scena Blender nu se întoarce în Lapin: legătura merge într-o singură direcție, de la model la Blender.
