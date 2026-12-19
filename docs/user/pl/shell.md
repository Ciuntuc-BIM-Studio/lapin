---
title: Powłoka
order: 46.5
summary: Wymodeluj bryłę budynku raz, kondygnacjami, z części parametrycznej w trzech krokach (Kształt, Pomieszczenia, Wygląd); podziel ją na pomieszczenia liniami zachowującymi odniesienia, nazwij je jednym kliknięciem, wybierz ściany między nimi i oglądaj na żywo, jak powstają ściany, stropy i pomieszczenia z tymi samymi identyfikatorami za każdym razem.
---

**Powłoka** (*Anvelopă*) to bryła budynku przed podziałem na pomieszczenia: po jednym obrysie na kondygnację, przeciętym z części parametrycznej na wysokości cięcia rzutu każdej kondygnacji. Jest przechowywana wyłącznie w projekcie i nigdy nie trafia do IFC; ściany, stropy i pomieszczenia, które buduje, są zwykłymi elementami i są eksportowane jak dotąd.

Tryb edycji ma trzy kroki: **Kształt** (bryła według kondygnacji), **Pomieszczenia** (dzielenie, nazywanie i łączenie pomieszczeń oraz ściany między nimi) i **Wygląd** (styl i dach), ze sprawdzeniami pokazywanymi zawsze pod nimi; dom buduje się na żywo w trakcie edycji.

## Rozpoczęcie powłoki

**Architektura → Pomieszczenie → Powłoka budynku** (<kbd>AV</kbd>). Za pierwszym razem Lapin tworzy powłokę nad siatką projektu (od jej pierwszej do ostatniej osi w obu kierunkach; 12 × 9 m, gdy nie ma siatki) i otwiera ją w **trybie edycji**.

Bryła jest częścią parametryczną o parametrach *Szerokość* (*Width*) i *Głębokość* (*Depth*), od parteru do góry najwyższej kondygnacji. Jej wysokość wyznacza projekt: dodaj kondygnację albo uczyń którąś wyższą lub niższą, a powłoka podąży za nią. Nic nie jest kopiowane.

## Tryb edycji

Tryb edycji działa jak w Blenderze: edytujesz model abstrakcyjny (schemat), a dom podąża za nim.

- Rzut blednie, a obrys powłoki na wybranej kondygnacji rysuje się nad nim, z kondygnacją poniżej jako przerywanym duchem. Na wstążce pojawia się osobna karta **Powłoka**: trzy kroki, *Przywróć z dołu*, *Zbudowany model*, **Gotowe** i **Anuluj**.
- **Trzy kroki:** **Kształt** (bryła według kondygnacji), **Pomieszczenia** (podział kondygnacji na pomieszczenia, nazywanie ich i wybór ścian między nimi) oraz **Wygląd** (styl i dach). Pod nimi, zawsze widoczne, **sprawdzenia**.
- **Dom podąża na żywo.** Chwilę po każdej zmianie dom jest budowany na nowo ze schematu, z tymi samymi identyfikatorami. **To, co powłoka zbudowała, jest ukryte** podczas edycji; **Zbudowany model → Przygaś zbudowany** pokazuje go wyblakłego za schematem, na bieżąco po każdej zmianie.
- **Gotowe** (na wstążce, na pasku nad rzutem albo <kbd>Tab</kbd>, <kbd>Esc</kbd>) zamyka tryb edycji i zapisuje wszystko, co zmieniłeś, jako **jeden krok cofania**. **Anuluj** przywraca dom do stanu sprzed edycji, z tymi samymi identyfikatorami. W trybie edycji <kbd>Ctrl</kbd>+<kbd>Z</kbd> i <kbd>Ctrl</kbd>+<kbd>Y</kbd> cofają i ponawiają Twoje zmiany.

## Kształt

**Przesunięcie boku:** przeciągnij bok obrysu. Przyciąga się do osi siatki, a poza nimi co 10 cm. Możesz też kliknąć bok i wpisać, o ile go przesunąć (wartość dodatnia idzie na zewnątrz). Przesunięcie dotyczy tylko tej kondygnacji; przytrzymaj <kbd>Shift</kbd> podczas przeciągania albo naciśnij *I powyżej*, aby objęło także każdą kondygnację wyżej.

**Przesunięcie fragmentu boku:** kliknij bok z klawiszem <kbd>Alt</kbd> w miejscu, gdzie ma się podzielić (na osi albo co 10 cm), podziel go jeszcze raz i przeciągnij odcinek między tymi dwoma punktami: przesunie się tylko ten odcinek, tworząc uskok w obrysie. *Cały bok* wraca do całego boku.

![Bok południowy podzielony dwukrotnie, a jego środkowy odcinek wsunięty o 1,50 m: uskok na parterze](shots/shell-step.webp)

**Jak poniżej:** kondygnacja bez własnych zmian przejmuje zmiany kondygnacji poniżej (ikona łącza na jej karcie). *Przywróć z dołu* przywraca kondygnacji to połączenie. Tam, gdzie kondygnacja jest cofnięta, pozostający pod nią dach rysuje się na zielono jako **taras**; tam, gdzie wystaje poza kondygnację poniżej, na czerwono jako **nadwieszenie**.

**Dodaj kondygnację powyżej** (w panelu oraz w grupie *Kondygnacja* na karcie Powłoka) tworzy nową kondygnację na górze najwyższej kondygnacji powłoki, tak wysoką jak ona, i kopiuje na nią jej rzut: obrys jak poniżej (nadal powiązany: bok przesunięty poniżej z *I powyżej* przesuwa także ją), linie z ich odniesieniami (do osi, odsunięcia, kłódki), pomieszczenia jako osobne pomieszczenia na tych samych obszarach (ta sama funkcja, nazwa i powierzchnia docelowa; ich identyfikatory kończą się na `_2`, `_3`… — numer porządkowy kondygnacji), wybrane ściany między nimi oraz **schody**, które biegną dalej w górę: dom jest budowany ze schodami z kondygnacji poniżej, dochodzącymi do skopiowanego holu. Nazwij nowe pomieszczenia według uznania; linia przesunięta na jednej kondygnacji przesuwa się tylko tam. Podwójne wysokości i wymagania nie są kopiowane. Kondygnacja dostaje nazwę po tej poniżej: *First floor* nad *Ground floor*, *Second floor* nad *First floor*, *Etaj 1* nad *Parter*, *Etaj 3* nad *Etaj 2*, *Level 4* nad *Level 3*; nazwa bez takiego wzorca otrzymuje nazwę, jaką nadaje *Nowy poziom powyżej* w przeglądarce projektu (*Level N*). Krok Pomieszczenia wymienia pomieszczenia pokazywanej kondygnacji oraz te jeszcze nienarysowane, więc każda nazwa pojawia się raz. **Anuluj** usuwa ją razem z resztą zmian; **Gotowe** zachowuje ją w tym samym kroku cofania. *Usuń najwyższą kondygnację* usuwa kondygnację dodaną w tej sesji.

![Dodaj kondygnację powyżej: parter skopiowany na nową kondygnację wraz z holem, pomieszczeniami i schodami biegnącymi w górę](shots/shell-add-storey.webp)

**Dokładne odległości:** zaznaczony bok pokazuje swoje **wymiary tymczasowe** do najbliższej osi lub linii z każdej strony. Kliknij wartość i wpisz odległość: bok przesunie się dokładnie tam.

**Parametry:** wpisz nową *Szerokość* lub *Głębokość*; Twoje zmiany podążą za nią. **Edytuj bryłę…** otwiera bryłę w **Edytorze części** Studio (jej szkic, więzy, kroki i parametry). Bryła przechowywana wewnątrz powłoki staje się najpierw częścią projektu (*Shell 1 body*), w jednym kroku cofania; *Zakończ część* wraca do powłoki, odczytanej ponownie z części.

![Bryła powłoki w Edytorze części: w pełni powiązany szkic i jej parametry](shots/shell-body-part.webp)

**W 3D** bryła rysowana jest kondygnacjami, półprzezroczysta, z liniami pomieszczeń jako pionowymi płaszczyznami i jaśniejszą kondygnacją, którą edytujesz. W *Kształcie* widzisz też **samą bryłę przed przecięciem**, na szaroniebiesko, z przekrojem każdej kondygnacji na czerwono na jej wysokości cięcia rzutu, skąd odczytywany jest obrys; pochyła góra rysowana jest w całości.

![Krok Kształt w 3D: bryła dwuspadowa w całości oraz przekroje kondygnacji wewnątrz niej na wysokościach cięcia rzutów](shots/shell-source-3d.webp)

Przeciągnij ścianę fasady w 3D: przesuwa się wzdłuż swojej normalnej tylko na pasie swojej kondygnacji, z przyciąganiem jak na rzucie (<kbd>Shift</kbd> przy puszczeniu: ta kondygnacja i wszystkie wyżej). Kliknij ścianę z klawiszem <kbd>Alt</kbd>, aby ją podzielić jak na rzucie, i przeciągnij sam jeden fragment.

![Północna ściana parteru podzielona dwukrotnie w 3D i jej środkowy fragment wysunięty osobno](shots/shell-hand-3d.webp)

![Południowa ściana górnej kondygnacji wysunięta o 1,50 m w 3D: podświetlona kondygnacja i jej nadwieszenie opisane w panelu](shots/shell-3d.webp)

## Pomieszczenia

Kondygnacja pokazywana jest jako **pomieszczenia**: kolorowe obszary z nazwą, powierzchnią na tej kondygnacji i powierzchnią docelową z ✓ lub ✗. Obszar nieprzypisany jeszcze do żadnego pomieszczenia jest zakreskowany na czerwono z napisem *nienazwane*.

- **Podziel pomieszczenie:** narysuj przez nie linię. W pobliżu osi linia przejmuje tę oś; poza nią jest swobodna, na module 10 cm. Koniec zatrzymany na innej linii tworzy **T**, więc linia narysowana od ściany do ściany dzieli tylko to jedno pomieszczenie. Pociągnięcie odchylone o więcej niż 15° od obu osi rysuje linię **ukośną**; pochylona fasada daje obszary wielokątne, które działają tak samo jak pozostałe.
- **Nazwij obszar:** kliknij go. Otwiera się tam małe okienko: **funkcja** (albo *Schody*, *Przestrzeń zewnętrzna*), **nazwa** i **powierzchnia docelowa**; *Nazwij* tworzy pomieszczenie. Na nazwanym obszarze to samo okienko zmienia jego pomieszczenie, *Usuń nazwę* je uwalnia, a lista pod nim przypisuje obszar do innego pomieszczenia. Na wyższej kondygnacji *Podwójna wysokość (pustka)* otwiera obszar na pomieszczenie poniżej (otwór w stropie i balustrada wokół niego).
- **Połącz obszary:** przeciągnij z wnętrza jednego obszaru do drugiego: stają się jednym pomieszczeniem bez ściany pomiędzy (dwa obszary tworzą L). Dwa nienazwane obszary połączone ze sobą otwierają okienko nazwy dla obu. Podczas przeciągania Lapin pokazuje, co się stanie: oba obszary podświetlają się z napisem **Połącz obszary**, gdy przeciąganie zaczęło się wewnątrz obszaru i jest już wyraźnie wewnątrz drugiego (nawet blisko linii), a linia rysuje się, gdy zaczęło się na linii lub poza obrysem. Podczas przeciągania Lapin pokazuje, co się stanie: oba obszary podświetlają się z napisem **Połącz obszary**, gdy przeciąganie zaczęło się wewnątrz obszaru i jest już wyraźnie wewnątrz drugiego (nawet blisko linii), a linia wtedy, gdy zaczęło się na linii lub poza obrysem.
- **Przesuń linię:** kliknij ją, aby ją zaznaczyć, a następnie przeciągnij: przyciąga się do osi, a poza nimi do 10 cm (na osi zachowuje oś i zmienia swoje odsunięcie). <kbd>Alt</kbd> podczas przeciągania odłącza ją; upuszczona na osi zostaje z nią powiązana. *Usuń linię* (w panelu lub w menu granicy) ją usuwa.
- **Dokładne odległości:** zaznaczona linia pokazuje swoje **wymiary tymczasowe**, tak jak w Revit: do najbliższej osi, linii lub fasady z każdej strony, wybranych automatycznie. Kliknij wartość i ją wpisz: linia przesuwa się dokładnie tam, nigdy nie jest zaokrąglana. **Kłódka** na wymiarze utrzymuje tę odległość na stałe: linia podąża teraz za tą osią, linią lub fasadą (*1,50 od linii holu*, *0,90 od ściany północnej*), więc ich przesunięcie przesuwa też linię. Linia trzymana od fasady podąża za własną fasadą każdej kondygnacji, także tam, gdzie wyższa kondygnacja jest cofnięta. Kliknij zamkniętą kłódkę, aby uwolnić linię tam, gdzie stoi. Pętla (dwie linie podążające za sobą nawzajem) jest odrzucana i wskazywana z nazwy. Usuń linię, za którą podążają inne, a zostaną tam, gdzie są, mierzone od tego, za czym podążała tamta linia.

![Linia łazienki wpisana jako 1,37 od linii holu z zamkniętą kłódką: od teraz podąża za linią holu](shots/shell-dims.webp)

![Linia narysowana od linii do fasady: zatrzymuje się na niej, tworząc T](shots/shell-split.webp)

![Okienko nazwy nad obszarem: jego funkcja, nazwa i powierzchnia docelowa oraz pomieszczenia, do których można go przypisać](shots/shell-name-box.webp)

![Pomieszczenia nazwane i połączone: salon na dwóch obszarach, każde pomieszczenie z powierzchnią i celem, obszar jeszcze nienazwany zakreskowany, sprawdzone wymagania](shots/shell-rooms.webp)

**Ściany między pomieszczeniami.** Kliknięcie linii między dwoma pomieszczeniami (albo pomieszczeniem i zewnętrzem) otwiera małe menu: **Ściana**, **Otwarte (brak ściany)**, **Przeszklona** (ściana osłonowa) i **Balustrada**. Przytrzymaj <kbd>Shift</kbd>, aby nadać wybór całej granicy między dwoma pomieszczeniami. *Ściana* to ściana, którą wylicza Lapin: ściana zewnętrzna na obrysie, konstrukcyjna na osi, działowa gdzie indziej; *Rodzaj ściany* w menu pozwala wybrać ją samodzielnie. Granica z własnym wyborem jest rysowana w swoim stylu z kropką pośrodku.

![Menu granicy na pierwszym piętrze: fragment przeszklony, a z Shift cała granica między dwoma pomieszczeniami](shots/shell-roles.webp)

![Na kondygnacji podzielonej ukośną linią — jej fragment przeszklony](shots/shell-roles-cut.webp)

![Pochylona fasada wschodnia, linia wzdłuż x i ukośna linia zatrzymująca się na niej: trzy obszary](shots/shell-cut.webp)

![Koniec ukośnej linii upuszczony na osi przy x 6, a potem jej środek przesunięty o pół metra](shots/shell-diagonal.webp)

![Zbudowane: pochylona ściana, ukośna ścianka działowa i po jednym pomieszczeniu na obszar](shots/shell-cut-built.webp)

**Przestrzeń zewnętrzna** (taras, loggia) pozostaje poza ogrzewanym obrysem; ściany powłoki omijają ją dookoła. Panel wymienia program funkcjonalny: każde pomieszczenie z jego kolorem i powierzchnią na tej kondygnacji zestawioną z powierzchnią docelową.

**Zaawansowane.** Pod spodem linie są **nożami** (pionowymi cięciami przez bryłę), a obszary składają się z **komórek**. *Pokaż komórki i linie* opisuje każdą komórkę jej identyfikatorem (`2.A`: to, co ogranicza jej południowo-zachodni narożnik, tak jak nazywają ją wiersze `assign` w notatnikach) i wymienia noże wraz z ich odniesieniami: oś (`B`), oś i odsunięcie (`B + 1.20`, podąża za osią), wartość z notatnika (`B + hall_w`, Uruchom wszystko ją przesuwa) albo swobodny (`5.40`). Odniesienie, odsunięcie lub położenie, kondygnacje i końce zaznaczonego noża można tam wpisać ręcznie; nóż trzymany kłódką ma postać `k1 + 1.50` lub `N face − 0.90`. Położenie nadane kłódką jest utrzymywane dokładnie, w razie potrzeby poza modułem 10 cm, a sprawdzenia wymieniają je informacyjnie. Dostępne są tam też opcje *Osie siatki tną każdą kondygnację* (osie same tną każdą kondygnację), *Nowe noże na każdej kondygnacji* oraz *Dodaj pomieszczenie do programu* (pomieszczenie jeszcze bez obszaru).

![Linia odsunięta od osi 2: wymiar do jej osi pokazany pod rzutem](shots/shell-knife-offset.webp)

![Pokaż komórki i linie: identyfikatory komórek oraz lista noży z ich odniesieniami](shots/shell-knives.webp)

Gdy pomieszczenie ma komórki, budowanie rozmieszcza jego drzwi i okna według funkcji, tak jak robi to [układ przestrzenny](space-layout.md). Schody w programie są budowane jako schody.

## Sprawdzenia i Ulepsz

Pod krokami, zawsze widoczne, **sprawdzenia** pokazują ✓ lub ✗ po każdej zmianie: wymagania wyrażone zdaniami (*Kuchnia obok Salonu*), docelową powierzchnię każdego pomieszczenia (netto, z tolerancją 10 %), schody w jednym miejscu na każdej kondygnacji, orientacyjne minima Lapin, gdy pomieszczenie ich nie osiąga, nienazwane jeszcze obszary kondygnacji oraz — na poddaszu — powierzchnie według wysokości w świetle.

- **Dodaj wymaganie…** wybiera dwa pomieszczenia i ich relację: obok, otwarte na, oddzielone od, z drzwiami do, nad albo zwrócone w stronę świata. Znak × przy wymaganiu usuwa je. W sekcji **Zaawansowane** wymagania mają postać wierszy tekstowych [układu przestrzennego](space-layout.md#requirements) (`kitchen ~ living`, `bed1 facade S`, `bath over bath`, szerokość, powierzchnia).
- **Ulepsz** proponuje lepsze położenie dla linii narysowanych swobodnie i tych z odsunięciem, zbliżając je do powierzchni docelowych, szerokości i proporcji pomieszczeń (linie na osi, o wartości z notatnika oraz boki obrysu pozostają na miejscu). Linie, które by się przesunęły, są wymienione i narysowane przerywaną zieloną linią; *Akceptuj* je zatwierdza, *Odrzuć* je porzuca.

## Poddasza, dachy i podwójne wysokości

**Poddasze.** Gdy góra bryły pochyla się nad kondygnacją, z bryły odczytywana jest **wysokość w świetle** każdej komórki, a sprawdzenia zliczają powierzchnię kondygnacji w trzech pasmach: 2,20 m lub więcej, między 1,80 a 2,20 m oraz poniżej 1,80 m. Są to wartości orientacyjne Lapin, nie norma: wpisz obok własne progi (strzałka przywraca wartości Lapin). **Powierzchnia netto** pomieszczenia pomija pasmo niskie i wlicza pasmo środkowe w całości (orientacyjna reguła Lapin; udział każdego pasma od 0 do 1 ustawiasz sam). Jej pieczątka, zestawienia i ilości IFC (`NetFloorArea`, pasma w `Lapin_SpaceClearHeightQuantities`) odczytują tę liczbę. W Pythonie: `.attic_counts(low=0, reduced=0.5)`.

![Poddasze pod bryłą dwuspadową: powierzchnie według wysokości w świetle oraz zachodni obszar otwarty jako podwójna wysokość](shots/shell-attic.webp)

## Wygląd

**Dach.** Wygląd pokazuje dach proponowany przez pochylone ściany bryły (jednospadowy, dwuspadowy lub kopertowy, z ich średnim spadkiem); *Użyj dachu bryły* zapisuje go w regułach powłoki, a dom dostaje go na najwyższej kondygnacji.

![Dach proponowany przez bryłę](shots/shell-roof.webp)

**Styl.** Style to **karty**, każda z obrazkiem wyrysowanym z jej reguł: **Modern**, **Traditional** (tynkowane pustaki ceramiczne, dach dwuspadowy, białe ramy), **Brick** (cegła licowa, dach kopertowy, ciemnobrązowe ramy) oraz własne style projektu; *Domyślne Lapin* buduje bez stylu. Kliknij kartę, a dom zostanie w nim zbudowany. Pod wybraną kartą znajdują się trzy pola: **Grubość ściany** (ściany zewnętrzne; ściana z warstwami zachowuje je, a różnicę przejmuje jej rdzeń), **Dach** (płaski z attyką, dwuspadowy, kopertowy, brak) i **Kolor ram** (okna i drzwi zewnętrzne). Zmiana któregoś z nich zapisuje własną kopię stylu w projekcie, która ma pierwszeństwo przed kopią Lapin. Wartości dostarczane przez Lapin są orientacyjne.

![Krok Wygląd: style jako karty, wybrany Traditional z trzema polami](shots/shell-style-cards.webp)

**Zaawansowane → Edytuj style…** pokazuje i zmienia pełne reguły stylu: typy ścian według roli, strop, drzwi i okna według funkcji, schody, przestrzenie zewnętrzne, dach.

![Okno Style układu: nazwa stylu i jego reguły](shots/shell-styles.webp)

Reguły zapisuje się jak przy budowaniu w notatniku (zob. [Skrypty Pythona](python.md)), na przykład:

```json
{ "types": { "shell": 0.38, "partition": 0.10 }, "slab": 0.2, "roof": { "kind": "hipped", "pitch": 35 } }
```

Własne reguły powłoki mają pierwszeństwo przed jej stylem, klucz po kluczu. Pomieszczenie może mieć własny styl w swoim wierszu programu (`living = room Living 25 style=glazed-south`).

**Modern**, własny styl Lapin (oznaczony jako *built-in*), buduje te same pomieszczenia jako dom współczesny: dach płaski za attyką 0,60 m, pustaki termiczne 380 mm w jasnym tynku, salon przeszklony od podłogi do sufitu przesuwnymi oknami panoramicznymi na południe, wysokie wąskie okna w sypialniach i gabinetach, zewnętrzne ściany podwójnej wysokości ze szkła, tarasy z balustradami szklanymi, dębowe drzwi wejściowe pod płaskim zadaszeniem, antracytowe ramy. Aby go zmienić, zapisz go w *Edytuj style…* (kopia projektu ma pierwszeństwo) lub pod inną nazwą; w notatniku `casa.style("Modern")`. Wymiary i udziały są orientacyjne.

![Dom zbudowany z powłoki w stylu Modern: płaski dach za attyką, salon przeszklony na ogród, przeszklona podwójna wysokość, szklane balustrady na tarasie](shots/shell-modern.webp)

## W notatniku

**Komórkę układu** notatnika można pobierać z powłoki. Jej pierwszy wiersz nadaje jej nazwę, a komórka zawiera tylko to, co sama dodaje: pomieszczenia, zajmowane przez nie komórki, wymagania i role. Noże pozostają w powłoce.

```
shell: Shell 1
living  = room Living 50 "Living room"
kitchen = room Kitchen 25
assign L1 living: 1.A, 1.B
assign L1 kitchen: 2.A
need kitchen ~ living
```

`assign` wskazuje kondygnację (jej nazwę albo `L1`, `L2`… od najniższej kondygnacji powłoki), pomieszczenie i jego komórki. Komórka rysowana jest jako tylko do odczytu; *Edytuj powłokę* obok niej otwiera tryb edycji powłoki. Nóż o wartości z notatnika (`hall_w`) pobiera liczbę z notatnika przy Uruchom wszystko. Zbudowanie komórki zapisuje jej pomieszczenia i wymagania do powłoki i buduje powłokę z tymi samymi identyfikatorami: powłoka jest łącznikiem między projektem a notatnikiem.

![Komórka układu notatnika pobierana z powłoki, jej pomieszczenia przypisane wierszami assign](shots/shell-notebook.webp)

W kodzie `style("Brick house", roof={"pitch": 30})` tworzy styl projektu z lokalną zmianą, a `lapin.styles.save(name, rules)` go zapisuje.

Odniesienia i wymiary linii działają także w Pythonie: `body.knife("x", ref="k1", offset=1.5)` (1,50 od innej linii), `body.knife("y", ref="face:N", offset=-0.9)` (0,90 do wewnątrz od północnej ściany każdej kondygnacji), `body.dims("k2", "Ground floor")` (wymiary tymczasowe jako dane), `body.set_dim("k2", to="k1", value=1.37)`, `body.lock("k2", to="k1")` i `body.unlock("k2")`.

**Śledź, jak skrypt go buduje.** W notatniku Pythona `body.show("knives")` (albo `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) otwiera powłokę w oknie tak, jak pokazuje ją tryb edycji, na tym kroku i kondygnacji, i podąża za nim dalej: każda zmiana wykonywana przez kolejne komórki rysuje się sama na rzucie, w 3D i w panelu. Dawne nazwy kroków otwierają nowe kroki: `body` otwiera Kształt, `knives` Pomieszczenia z pokazanymi komórkami i liniami, `rooms` i `roles` Pomieszczenia, a `style` i `roof` Wygląd. Panel mówi *Śledzenie skryptu*; <kbd>Esc</kbd> albo **Gotowe** wychodzi z niego i niczego nie zatwierdza. Jeśli sam zmienisz powłokę podczas śledzenia, Twoje zmiany zostaną zachowane, a śledzenie zatrzyma się, dopóki nie naciśniesz Gotowe lub Anuluj.

![Powłoka śledzona podczas cięcia przez skrypt: nóż utworzony przez skrypt rysuje się sam](shots/shell-show.webp)

![Krok Kształt w 3D: przekrój bryły każdej kondygnacji na wysokości cięcia rzutu oraz noże na każdej kondygnacji](shots/shell-show-3d.webp)

## Zbudowany dom

Powłoka buduje ściany na swoich obrysach i nożach (na osi ścianę konstrukcyjną, gdzie indziej ściankę działową), strop na każdej kondygnacji oraz po jednym pomieszczeniu na komórkę — przez ten sam mechanizm budowania co [układ przestrzenny](space-layout.md). Zbudowany ponownie, każdy element zachowuje swój identyfikator; gdy nic się nie zmieniło, nic nie jest przebudowywane.

![Zbudowane: ściany na obrysie i nożach, po jednym pomieszczeniu na komórkę](shots/shell-built.webp)

**Jedna grupa, zmieniana przez powłokę.** Wszystko, co buduje powłoka (ściany, stropy, pomieszczenia, drzwi, okna, schody, dachy, posadzka i balustrady tarasu), stanowi jedną grupę o nazwie powłoki — tę samą grupę przy każdym budowaniu. Kliknięcie dowolnego z tych elementów zaznacza grupę; **kliknij ją dwukrotnie** (albo zaznacz i naciśnij <kbd>Tab</kbd>, albo użyj narzędzia ponownie), aby wrócić do trybu edycji. Jej elementy zmienia się wyłącznie przez powłokę: przesunięcie, zmiana nazwy, zmiana typu lub usunięcie któregoś z nich jest odrzucane z komunikatem mówiącym, dokąd przejść (kliknij dom dwukrotnie albo użyj Rozbij). Prawy przycisk → **Edytuj grupę** nadal pozwala wybierać je pojedynczo, aby odczytać ich właściwości; każdy wie, dla czego został zbudowany: ściana swój nóż lub bok, pomieszczenie swoje komórki. Kopia któregoś z nich jest Twoim zwykłym elementem.

**Rozbij.** Prawy przycisk → **Rozbij** (albo *Rozbij* we właściwościach grupy) zamienia jej elementy w zwykłe elementy Lapin bez powiązania z powłoką, w jednym kroku cofania, po potwierdzeniu. Powłoka pozostaje w projekcie niezbudowana: ponowne jej zbudowanie tworzy nowe elementy w nowej grupie, więc najpierw przesuń lub usuń rozbite elementy (stałyby tam, gdzie trafią nowe). Usunięcie powłoki w ten sam sposób zostawia jej elementy jako zwykłe. Eksport IFC zawsze zapisuje elementy powłoki jako zwykłe elementy: bez grupy i bez śladu powłoki.

![Zaznaczona grupa powłoki: Edytuj powłokę, Edytuj grupę i Rozbij w jej właściwościach](shots/shell-group.webp)

**Starsze projekty.** Powłoka zbudowana przed tą zasadą może zawierać ściany przesunięte ręcznie. Gdy po raz pierwszy otworzysz jej tryb edycji, są przejmowane takie, jakie są: nóż trafia dokładnie tam, gdzie stoi jego ściana, bok jest dociągany do swojej ściany, a ściana przesunięta z osi lub wszystko inne zmienione ręcznie pozostaje tak, jak jest. O nic nie pyta, a dom buduje się tak samo.

## Czego jeszcze nie ma

- Ulepsz (Adjust) w komórce układu pobieranej z powłoki jest odrzucane: użyj Ulepsz w trybie edycji powłoki albo `.adjust()`.
- Menu granicy działa tylko na rzucie; w 3D granice są rysowane, ale nie można ich klikać.
- W 3D ściana przesuwa się na pasie swojej kondygnacji (albo z <kbd>Shift</kbd> na tej kondygnacji i wyższych); nie da się przeciągać naraz ścian kilku kondygnacji.

W Pythonie `lapin.shell.get("Shell 1")` odczytuje obrysy, noże i komórki dla każdej kondygnacji; `.knife("x", axis="B", offset=1.2)` dodaje nóż, `.inputs(hall_w=1.5)` przekazuje wartości z notatnika, `.room("living", "Living", 28)` i `.assign("Ground floor", ["1.A", "1.B"], "living")` przypisują komórki do pomieszczenia, `.needs("kitchen ~ living")` ustawia wymagania, `.build()` ją buduje, a `lapin.layout_from_shell("Shell 1")` zwraca tekst układu przestrzennego, z którego buduje powłoka; zob. [Skrypty Pythona](python.md).
