---
title: Randare
order: 72
summary: Randezi vederea 3D ca pe o fotografie, cu lumina urmărită cum se reflectă, și o salvezi ca imagine de orice mărime.
---

# Randare

Vederea 3D se poate **randa**: lumina e urmărită cum călătorește de fapt, de la soare, de la cer și de la fiecare lampă, reflectată de pereți, pardoseli și tavane și trecând prin sticlă, până când imaginea arată ca o fotografie. Lapin randează exact ce arată vederea (aceleași elemente, materiale și texturi, aceeași tăietură a unei secțiuni sau a cutiei de secțiune, aceleași niveluri și elemente ascunse), cu cerul și soarele vederii la ziua și ora proiectului, și cu expunerea și balansul ei de alb.

Vederea live se apropie de ea cu strălucirea și lumina reflectată (vezi [Lumini și noaptea](views.md#lumini-și-noaptea)); randarea rămâne imaginea exactă: fiecare lumină cu umbra ei, fiecare reflexie, oglinzile și sticla.

Randarea cere vederea **Mediu** sau **Realist** (Vedere → **Calitate afișare**, vezi [Realist, cu soarele](views.md#realist-cu-soarele)).

## Fila Randează

Fila **Randează** adună ce îi trebuie unei imagini, ca scurtături: nimic nu s-a mutat de unde era. **Camera** și **Salvează vederea 3D**; **Soare și umbre** (ziua, ora și cerul) și butonul de lumini (lumini punctuale, spoturi și lumini de suprafață, vezi [Lumini puse pentru randare](views.md#lumini-puse-pentru-randare)) la *Iluminat*; **Materiale**; **Randează**, **Setări randare**, **Panoramă și video**, **Coada de randare** și **Calitate afișare**; iar în aplicația desktop, **Trimite la randare** și **Trimite la Blender** (vezi [Trimite la un program de randare](send-to-renderer.md)).

![Fila Randează](shots/render-tab.webp)

## Camerele

O cameră se pune într-un plan, ca în Revit sau Archicad: Randează → **Camera** (sau Vedere → **Camera**, scurtătura CM), clic unde stă, apoi unde privește. Lapin face o vedere 3D salvată numită *Camera 1*, *Camera 2*…, care privește orizontal de la 1,60 m deasupra nivelului spre punctul ales, și o deschide.

![Vederea 3D a camerei](shots/camera-view.webp)

În planurile nivelului ei, camera se desenează ca un corp mic în punctul de vedere, conul ei cât câmpul vizual și un cerc la țintă. Se desenează doar pe ecran: planșele și PDF-urile n-o tipăresc niciodată, iar Vizibilitate/Grafică o ascunde cu categoria de adnotări **Camere**. Selecteaz-o ca să tragi de punctul de vedere (privește în continuare ținta), de țintă (rămâne unde stă) sau de toată camera; Mută, Rotește și Copiază merg și ele. Fiecare schimbare e un singur pas de anulare.

![O cameră în plan, selectată: punctul de vedere, ținta și mânerul care le mută pe amândouă](shots/camera-plan.webp)

Camera și vederea ei 3D sunt una: simbolul din plan se desenează din camera vederii. Muți camera în plan și vederea 3D o urmează; schimbi camera vederii în Proprietăți, sau păstrezi camera așa cum e acum din browserul proiectului, și simbolul din plan se mută. Ștergerea vederii 3D șterge camera. Camerele sunt vederi, nu elemente de construcție: nu se scriu în IFC (exporturile 3D duc camerele vederilor salvate).

## Camera unei vederi 3D

Proprietăți → **Camera** arată camera vederii 3D din față, sau a unei vederi 3D salvate selectate în browserul proiectului:

- **Tipul proiecției**: perspectivă, perspectivă cu două puncte (verticalele rămân verticale) sau ortogonală.
- **Câmp vizual (°)**: unghiul vertical pe care îl cuprinde camera; mai mic înseamnă un obiectiv mai lung. Vederea 3D a Lapin are 45°.
- La o vedere 3D salvată, **Punct de vedere X / Y**, **Înălțimea punctului de vedere**, **Țintă X / Y** și **Înălțimea țintei**: la o cameră pusă pe un nivel, înălțimile sunt deasupra acelui nivel.
- **Afișată în plan**: desenează o vedere 3D salvată în planurile nivelului activ ca o cameră, sau o scoate din ele.

Vederea 3D a proiectului își ține proiecția și câmpul vizual în proiect; de unde privește rămâne al sesiunii.

![Secțiunea Camera din Proprietăți](shots/camera-properties.webp)

## Randarea vederii

Apasă **Randează** în colțul din dreapta jos al vederii 3D (sau Vedere → **Randează**). Imaginea pornește cu purici și se limpezește eșantion cu eșantion cât timp camera stă; rotește, apropie sau mută și o ia de la capăt, iar cât se mișcă camera se vede vederea live. Eticheta de jos spune cât a ajuns (*128 eșantioane · 0:42*); se oprește când imaginea e gata (implicit după 256 de eșantioane). **×** aduce înapoi vederea live.

![O casă de cărămidă la amiază, randată: lumina cerului, umbrele moi ale soarelui, relieful cărămizii](shots/render-exterior.webp)

Ce are o imagine randată și nu are vederea live:

- **Lumina care se reflectă.** O cameră luminată de lămpile ei are tavanul luminat de lumina întoarsă de pardoseală și de pereți; un colț e mai întunecat pentru că ajunge mai puțină lumină în el, nu printr-o umbrire pusă în locul ei.
- **Toate luminile.** Vederea live desenează doar luminile cele mai apropiate, câteva cu umbre; randarea le ia pe toate, fiecare cu umbra ei moale (un bec are câțiva centimetri, un panou mărimea lui), iar distribuția IES a producătorului dă forma luminii.
- **Umbrele moi ale soarelui și lumina cerului** venită din tot cerul deodată.
- **Sticla** care frânge și reflectă lumina și materialele atât de aspre sau lucioase cât spun hărțile lor (vezi [Seturi de texturi](materials.md#seturi-de-texturi)).

## Setările randării

**Setări…** din etichetă (sau Vedere → **Setări randare**) deschide dialogul Randează:

![Dialogul Randează](shots/render-dialog.webp)

- **Mărime**: a ferestrei, **1080p** (1920 lățime), **4K** (3840 lățime) **8K** (7680 lățime), **16K** (15360 lățime) sau una proprie, până la 16384 de pixeli pe latură; mărimile păstrează proporția vederii. Imaginea salvată e randată la mărimea aceea, oricare ar fi a ferestrei.
- **Gata după**: atâtea **eșantioane** (64 până la 4096: mai multe dau o imagine mai curată, mai încet) sau după atâtea secunde.
- **Elimină zgomotul** curăță ultimii purici. În vedere o face denoiserul Lapin, ghidat de culorile, normalele și adâncimea imaginii, ca muchiile, rosturile și texturile să rămână clare. O imagine salvată în aplicația desktop trece prin Intel Open Image Denoise, care vine cu Lapin; în browser, prin al Lapin.
- **Adâncimea câmpului**: ce e aproape și ce e departe se înmoaie, ca printr-un obiectiv. **Alege în vedere** și clic pe ce trebuie să fie clar; **diafragma** spune cât de moale devine restul (f/1.4 mult, f/16 abia).
- **Expunere** și **Balansul de alb**: ale vederii (Vedere → **Calitate afișare**) sau ale imaginii.

- **Fișier**: **PNG, 8 biți**, **PNG, 16 biți** (degradeuri mai fine, pentru corecția de culoare de după) sau **JPEG** (mai mic).

**Salvează imaginea…** randează imaginea la mărimea ei și o salvează. Cât se randează, vederea o arată venind, iar dialogul spune cât a ajuns (**Oprește** renunță).

Mărimea, fișierul, adâncimea câmpului, expunerea și balansul de alb sunt **presetarea de randare** a vederii: se salvează cu vederea 3D din față, în proiect, așa că fiecare vedere 3D salvată își păstrează imaginea, iar un coleg care deschide proiectul o randează la fel. **Gata după** și **Elimină zgomotul** depind de placa grafică, deci rămân pe acest calculator, pentru toate vederile. O vedere dintr-un proiect salvat de o versiune mai veche, care nu are presetare, arată ce era setat pe acest calculator și o păstrează la prima schimbare.

## Imagini statice

**Orice mărime.** O imagine mai mare decât încape în placa video (8K, 16K, un tipar la 300 dpi) se randează pe bucăți: camera privește câte o parte din imagine, fiecare bucată își are eșantioanele și denoise-ul ei, iar bucățile se îmbină. Fiecare bucată se randează puțin mai mare decât partea păstrată, ca denoiserul să aibă vecini adevărați la margini și să nu se vadă nicio cusătură; diferă de la o bucată la alta doar granulația urmăritorului de raze, iar aceea e granulația întregii imagini. Progresul numără bucățile, iar o limită de timp se împarte între ele. Un JPEG are cel mult mărimea pânzei browserului; unde e prea mare, salvează un PNG.

**Ce e în fișier.** Fiecare imagine spune ce este: proiectul, vederea, data și ora, soarele (ziua și ora lui, azimutul și altitudinea), mărimea și eșantioanele. Un PNG le păstrează ca texte, un JPEG ca un comentariu; orice program de imagini care arată textul unui fișier le arată.

**Coada de randare.** Vedere → **Coada de randare** (sau **Coada de randare…** în dialogul Randează) listează vederile 3D ale proiectului. Bifează-le pe cele de randat și dă fiecăreia **mărimea** (1080p, 4K, 8K sau una proprie), **calitatea** (schiță 64 de eșantioane, normală 256, înaltă 1024) și **fișierul** ei. **Randează** aduce în față câte o vedere, una după alta, și îi salvează imaginea, numită după proiect, vedere și mărime, în dosarul ales (browserul le descarcă). Timpul de lângă fiecare vedere e estimat după ultima imagine randată pe acest calculator; până la prima, după viteza unui laptop recent.

![Coada de randare](shots/render-queue.webp)

O vedere care eșuează (placa video a rămas fără memorie, de pildă) e marcată **Eșuat** cu motivul, iar coada merge mai departe cu următoarea; rulată din nou, o ia de unde era: imaginile făcute nu se mai randează, cea eșuată se încearcă iar. **Oprește** renunță la imaginea în lucru și lasă restul în așteptare. Coada lucrează cât aplicația e deschisă și fereastra ei se vede (o fereastră minimizată sau ascunsă poate fi pusă în pauză de sistem).

Lista cozii (vederile bifate, mărimile, calitățile și fișierele lor) se păstrează pe acest calculator.

## Panorame

View → **Panorama and video** (Panoramă și video), fila **Panoramă**. Lapin randează vederea 3D de șase ori din locul unde stă camera 3D (cele patru laturi, tavanul și podeaua, fiecare de 90°) și le îmbină într-o singură imagine de 360°, 4096 × 2048 sau 8192 × 4096, cu mijlocul imaginii pe direcția în care privește camera. Fișierul (JPEG sau PNG) poartă metadatele de sferă foto (GPano) de care au nevoie vizualizatoare ca Facebook, Google Photos, Windows și căștile VR ca să-l arate ca pe o sferă în care te uiți în jur.

**Făcut prin** alege cum se randează fiecare față: **Urmărirea razelor** (același randor ca vederea Randare, cu eșantioanele alese și denoise-ul din Setările randării; fețele se randează pe bucăți ca o imagine statică mare, deci 8K se poate) sau **Vederea live** (vederea cum o desenează fereastra, mult mai repede; fețele ei sunt cât fereastra).

## Video

Fila **Video** randează câte o imagine pe cadru și le scrie ca **MP4 (H.264)**, codificat de codificatorul propriu al browserului sau, unde browserul nu are unul, ca imagini PNG numerotate (dialogul spune asta). Ce se mișcă se alege la **Se mișcă**:

- **Traseu de cameră.** Pune vederea 3D unde începe video-ul și apasă **Adaugă o cheie din vedere**; mută vederea, adaugă următoarea cheie și tot așa. Fiecare cheie are timpul ei în secunde. Camera zboară lin (o curbă Catmull-Rom) prin chei, trecând prin fiecare la timpul ei, iar câmpul vizual o urmează. Pictograma camerei de lângă o cheie duce vederea la ea. Cheile se păstrează pe acest calculator, pentru fiecare vedere 3D.
- **Soarele în time-lapse.** Camera rămâne unde e, iar soarele merge de la o zi și o oră la alta (aceeași zi de dimineață până seara, sau zilele unui anotimp la aceeași oră), în secundele date.

Alege mărimea (720p, 1080p, 4K), cadrele pe secundă și, la urmărirea razelor, eșantioanele pe cadru; dialogul arată numărul de cadre și un timp aproximativ. **Oprește** renunță la video și nu scrie nimic. Fiecare panoramă și video făcut, sau eșuat, apare în [Coada de randare](#imagini-statice).

Imaginile sunt ale celor ce arată vederea 3D (straturile, fazele și caseta de secțiune ei), iar modelul doar se citește: nimic din proiect nu se schimbă.

![Dialogul Panoramă și video](shots/render-movie.webp)

## Copacii și plantele

În vederea realistă plantele se desenează detaliat (vezi [Arbori și arbuști](site.md#detaliate-în-vederea-realistă)), iar randarea le ia cum sunt: frunzele și acele sunt decupate din imaginile lor, așa că soarele trece printr-o coroană pe alocuri și umbra ei e pătată. O grădină de câteva sute de plante adaugă randării cam un milion de triunghiuri și câteva secunde înaintea primului eșantion.

![Grădina randată](shots/render-vegetation-traced.webp)

## Noaptea

Pune o oră după apus în Vedere → **Soare și umbre**: cerul se întunecă, expunerea se deschide și corpurile de iluminat luminează camerele (vezi [Lumini și noaptea](views.md#lumini-și-noaptea)). O randare arată atunci camerele cum le luminează lămpile, lumina reflectată de pereți și de tavan; la amurg fereastra mai arată ultima lumină a cerului.

![O sufragerie la amurg, luminată de două spoturi încastrate, o lustră și un spot](shots/render-interior.webp)

## Cât de repede

O casă mică se randează la 1080p și 256 de eșantioane în aproximativ un minut pe un calculator recent; o cameră noaptea, unde lumina se reflectă mai mult, durează mai mult. Imaginea din vedere e randată la pixelii ecranului (pe un ecran de densitate mare, jumătate din pixelii lui fizici), ca să se limpezească mai repede; o imagine salvată e randată la mărimea ei întreagă.

Cerul e al vederii: locul, ziua și ora proiectului. Un cer fotografiat (HDRI) vine într-o versiune următoare.
