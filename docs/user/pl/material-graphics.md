---
title: Grafika materiałów
order: 91
summary: Ustal, jak każdy materiał jest kreskowany, wypełniany i obrysowywany na przekrojach, rzutach i elewacjach, w rozmiarze rzeczywistym i według skali; wybieraj, edytuj i udostępniaj standardy materiałów; zestawy grafiki dla stylów widoków; wzory kreskowania rysowane samodzielnie.
---

Rysunek jest tylko tak dobry, jak sposób, w jaki wyglądają na nim materiały. Każdy materiał określa, jak jest rysowany, a **standard materiałów** ustala to dla wszystkich materiałów, które nie mówią nic własnego: kreskowanie cegły, kropkowanie betonu, pętle izolacji. Możesz ustawić wszystko ręcznie, wybrać standard albo połączyć oba sposoby.

## Trzy rodzaje widoku

Każdy materiał ma swoją grafikę określoną trzykrotnie w **Zarządzaj → Materiały → Grafika 2D**:

- **Przekrój (cięcie)**: to, co pokazuje przekrój oraz przecięte warstwy ściany lub stropu w dowolnym widoku.
- **Rzut (cięcie)**: to samo na rzucie. Zaczyna od ustawień przekroju i zmienia tylko te pola, które ustawisz.
- **Elewacja**: powierzchnie widziane na elewacji lub na przekroju poza płaszczyzną cięcia.

![Grafika materiału: trzy rodzaje widoku, podgląd i kreskowanie](shots/material-graphics-hatch.webp)

To, czego nie ustawisz, pochodzi ze standardu materiału, a następnie z jego nazwy, jak dotychczas. Pole, które ustawisz, ma pogrubioną etykietę i strzałkę przywracającą wartość domyślną; wartość domyślna widnieje w polu jako szary tekst.

![Typ ściany przecięty w przekroju: cegła kreskowana linią 0,35 mm i drugi wzór pod spodem](shots/material-graphics-section.webp)

## Kreskowanie

- **Wzór**, **Skala** i **Kąt**. **Wyrównanie**: *Z elementem* (na rzucie kreskowanie obraca się z każdą ścianą: ściana pod kątem 30° ma swoje linie 45° pod kątem 75°, spoiny biegną wzdłuż niej, a kreskowania warstw przechodzą płynnie z jednej warstwy w kolejną), *Stałe w widoku* (kreskowanie zachowuje swój kąt na arkuszu niezależnie od kąta ściany i biegnie dalej z jednego elementu w kolejny) albo *Każda warstwa* (zaczyna się na każdym pasie wzdłuż jego najdłuższej krawędzi). Przy opcji *Każda warstwa* pole **Rozpocznij od** wybiera, od której strony w poprzek warstwy zaczyna się wzór: **Najdłuższa krawędź** (jak dotąd), **Lico zewnętrzne** (strona zwrócona ku pierwszej warstwie elementu: zewnętrzna strona ściany, góra stropu lub dachu) albo **Lico wewnętrzne**. Wzór układa się wtedy od tego lica w głąb warstwy, dzięki czemu wzór bloczków w rozmiarze rzeczywistym, którego warstwa ma wysokość równą grubości warstwy ściany, wypełnia ją dokładnie jedną warstwą bloczków — zarówno na rzutach, jak i na przekrojach. Warstwa bez sąsiedniej warstwy w widoku (ściana jednowarstwowa) zaczyna od najdłuższej krawędzi. **Kąt** dodatkowo obraca wzór. Projekt utworzony od listopada 2026 roku wyrównuje się z elementem, o ile materiał nie mówi inaczej; projekt zapisany wcześniej zachowuje kreskowania stałe w widoku, tak jak je rysował, dopóki nie ustawisz materiału na *Z elementem*. Płyty, słupy oraz wszystko na przekroju nie mają osi w widoku i rysują *Z elementem* tak jak *Stałe w widoku*; kreskowanie zakrzywionej ściany biegnie wzdłuż jej cięciwy.
- **Izolacja** (wzór BATT) to symbol wełny mineralnej w matach: łańcuch łezek, z których jedna opiera swoją zaokrągloną głowę o jedno lico warstwy, a następna o przeciwległe lico. Głowy po każdej stronie stykają się ze sobą, a oba proste boki każdej łezki biegną w poprzek warstwy do ostrego wierzchołka w miejscu, gdzie spotykają się dwie głowy po drugiej stronie, tworząc zygzak równoległych par. Głowy mają szerokość równą 0,4 grubości warstwy, a szerokość pętli dopasowuje się tak, aby całkowita liczba pętli wypełniła warstwę od końca do końca, bez półpętli na żadnym końcu. Rysowane są wyłącznie pełne pętle. Tam, gdzie w narożniku spotykają się warstwy dwóch ścian o tej samej izolacji i grubości (ścięte pod kątem lub na styk, od łagodnego załamania po ostry narożnik 45°), izolacja przechodzi przez narożnik jako jedna ciągła ścieżka: łańcuch każdej ściany dochodzi do wewnętrznego narożnika, a pętle zawijają wokół niego z wierzchołkami od wewnętrznego narożnika i głowami opartymi o lica zewnętrzne, z bokami każdej pętli równoległymi do sąsiednich. Pod kątem prostym jest to jedna pętla po przekątnej, której głowa wypełnia zewnętrzny narożnik. Tam, gdzie warstwa jest przecięta otworem, kończy się swobodnie, dochodzi do innej ściany w połączeniu T albo spotyka warstwę o innej grubości czy ostrzejszy narożnik, łańcuch kończy się pełną pętlą tak blisko końca, jak tylko się mieści. Na rzucie biegnie wzdłuż osi każdej ściany, pod dowolnym kątem i wokół ściany łukowej (głowy podążają za łukiem), między licami warstwy niezależnie od tego, jak przycięte są jej końce. Pierwsza głowa leży przy lewym licu warstwy patrząc od początku ściany (na osobnym pasie: przy górnym licu albo przy lewym, gdy pas biegnie w górę arkusza); **kąt** kreskowania 180 przenosi ją na przeciwległe lico (w narożniku o tym, przy którym licu leżą głowy, decyduje zwrot łuku), a **skala** kreskowania poszerza pętle (do 1,15) lub je zwęża (do 0,5). W IFC zapisywane jest jako najbliższe kreskowanie liniowe o nazwie BATT, które Lapin odczytuje z powrotem.
- **Inne wzory izolacji** można wybrać z listy kreskowań (żaden nie wynika z samej nazwy materiału; wełna mineralna pozostaje BATT, a EPS, XPS i PIR — RIGID): FOAMBOARD (siatka kółek), REFLECTIVE (rzędy zygzaków), BLANKET (gęsta krata rombowa), FIBERGLASS (rzędy łusek), BLOWNIN (plaster miodu), RIGIDFOAM (zaokrąglone kwadraty z małymi rombami w narożnikach), ACOUSTIC (zazębiające się rzędy zaostrzonych owali), RIGIDFIBER (pasy linii krzyżujących się pod małymi kątami) i COTTONFIBER (siatka wydłużonych soczewek). Ich skala określa wielkość, jak przy każdym kreskowaniu. Kółka FOAMBOARD oraz kwadraty i romby RIGIDFOAM na końcu warstwy są rysowane w całości albo wcale — nigdy przecięte w połowie.
- **Kolor**: automatyczny to kolor kategorii.
- **Grubość, mm**: szerokość linii kreskowania na papierze z szeregu ISO (0,13; 0,18; 0,25; 0,35; 0,5; 0,7; 1,0) albo dowolna wartość od 0,05 do 5. Ma pierwszeństwo przed **Piórem**.
- **Rodzaj linii**: ciągła, kreskowana, kropkowana lub własna; **domyślna** zdejmuje własny rodzaj linii materiału.
- **Krycie** i **Półton**: kreskowanie w jaśniejszym odcieniu, jako tło.

![Każda warstwa zaczęta od lica zewnętrznego](shots/material-graphics-layer-face.webp)

![Ściana z bloczków w przekroju: jedna warstwa bloczków w poprzek warstwy, od lica zewnętrznego](shots/material-graphics-layer-face-section.webp)

![Tło: wypełnienie i drugi wzór](shots/material-graphics-background.webp)

## Tło, obrys i linie podziału

- **Wypełnienie**: *brak*, *kolor materiału* albo własny kolor wraz z **kryciem**. Wypełnienie bez kreskowania daje jednolitą aplę.
- **Drugi wzór**: kreskowanie pod pierwszym wzorem, z własną skalą, kątem, kolorem i grubością — podobnie jak wzory tła i pierwszego planu w programie Revit.
- **Obrys cięcia** i **Linie podziału**: kolor, grubość i rodzaj linii wokół przeciętego elementu oraz linii między dwiema warstwami. Gdy stykają się dwa materiały i oba mają ustawioną grubość, wygrywa grubsza linia.

![Obrys cięcia i linie podziału](shots/material-graphics-lines.webp)

**Podgląd** u góry rysuje materiał między dwoma gładkimi sąsiadami (**Pas**) albo jako pas między warstwami (**Warstwa**), w wybranej skali, dokładnie tym samym kodem co widok.

![Podgląd w skali 1:50](shots/material-graphics-preview.webp)

## Wiele materiałów i kopiowanie

Zaznacz pola obok kilku materiałów, a **Zmiany dotyczą wszystkich** z nich w jednym kroku cofania. **Kopiuj grafikę z…** przenosi własną grafikę innego materiału (przekrój, rzut i elewację) na ten materiał lub na wszystkie zaznaczone.

![Dwa zaznaczone materiały: zmiana trafia do obu](shots/material-multi.webp)

![Kopiowanie grafiki z innego materiału](shots/material-copy-graphics.webp)

Ten sam edytor otwiera się obok próbki kreskowania warstwy w **Typy ścian** i **Typy stropów**, więc możesz zmienić materiał od razu w miejscu, gdzie go wybierasz.

![Edytor grafiki obok próbki warstwy](shots/layer-swatch-graphics.webp)

## Wzory w rozmiarze rzeczywistym i kreślarskie

Wzór podaje się w milimetrach **na papierze** (*Kreślarski*: ten sam rozstaw w każdej skali, jak w cięciu na przekroju) albo w milimetrach **rzeczywistych** (*Rozmiar rzeczywisty*: warstwa cegły ma 63 mm wysokości w skali 1:20, 1:50 i 1:100, więc wraz ze zmniejszaniem skali staje się drobniejsza). Wybiera to pole **Jednostki** w grafice materiału; *własne wzoru* podąża za wzorem. W rozmiarze rzeczywistym **Skala** 1 oznacza rzeczywisty wymiar obiektu, a 2 — dwukrotnie większy.

Dzięki temu kreskowanie, które ma zachować proporcję do rysunku przy zmianie skali widoku (ustawione dla 1:50 ma ten sam układ na obiekcie w 1:100 i 1:10), jest wzorem w **Rzeczywisty rozmiar**; wzór **Kreślarski** zachowuje wygląd na papierze — ten sam rozstaw w milimetrach w każdej skali. Wzór, który sam narysujesz (**Rysuj → Kreskowanie**), ma takie samo pole **Jednostki** we właściwościach: zmiana jednostki zachowuje wygląd w skali bieżącego widoku (skala 1 w jednostkach kreślarskich przy 1:50 staje się skalą 50 w rozmiarze rzeczywistym), a od tego momentu podąża za skalą zgodnie z nowym wyborem.

Lapin zawiera wbudowane wzory w rozmiarze rzeczywistym: cegłę licową w trzech formatach (240 × 63, 240 × 71 i 215 × 65), bloczki, płytki 300 i 600 mm, deski, kamień, dachówki oraz dach na rąbek stojący. Elewacje i posadzki w nowym projekcie przyjmują je na podstawie nazw materiałów; starszy projekt zachowuje dotychczasowe kreskowania kreślarskie.

**Min. odstęp kreskowania** (**Ustawienia widoku**, **Zarządzaj → Style widoków**) zapobiega zamianie kreskowania o rozmiarze rzeczywistym w czarną plamę: linie położone bliżej siebie na papierze niż podana wartość (domyślnie 0,7 mm) nie są rysowane, a obszar pokazuje się jako obrys z jednolitym wypełnieniem. Wartość 0 rysuje każdą linię.

### Początek kreskowania

Wzór w rozmiarze rzeczywistym zaczyna swoje warstwy od podstawy elementu, dzięki czemu cegły jednej ściany przechodzą płynnie w następną. Aby zacząć je w innym miejscu, zaznacz element: **Początek kreskowania** w panelu właściwości (karta **2D / Widok**) przyjmuje dwie długości — wzdłuż elementu i w górę od jego podstawy — a **automatyczny** oznacza podstawę.

![Wiersz Początek kreskowania w panelu właściwości](shots/hatch-origin-panel.webp)

Na rzucie, elewacji lub przekroju zaznaczony element pokazuje też **uchwyt początku kreskowania**: przeciągnij go tam, gdzie ma się zaczynać warstwa.

Początek przesuwa również kreskowanie cięcia na rzucie: wzdłuż osi ściany, gdy kreskowanie biegnie z elementem, oraz od punktu wskazywanego przez uchwyt (wzdłuż osi i w jej lewą stronę dla ściany lub belki, w prawo i w górę od lewego dolnego narożnika dla słupa lub płyty), gdy kreskowanie jest *Stałe w widoku*, dzięki czemu własny wzór wyrównuje się z elementem zamiast z początkiem układu rysunku. Na przekroju oraz dla płyty lub słupa na rzucie to samo dotyczy kreskowania *Z elementem*, które układa się tam względem widoku: każda warstwa elementu przesuwa się z początkiem, również z Twoich własnych wzorów. Kreskowanie ustawione na *Każda warstwa* przesuwa się wzdłuż warstwy od początku i pozostaje przy własnej krawędzi lub licu w poprzek warstwy. Bez zadanego początku kreskowanie rysuje się tak jak wcześniej.

Pomieszczenie też ma własny początek dla kreskowania wykończenia podłogi na rzucie: w prawo i w górę od lewego dolnego narożnika jego obrysu, z opcją **W narożniku**, aby rozpocząć układ płytek od narożnika (zobacz [Pomieszczenia](rooms.md#room-finishes)).

![Uchwyt początku kreskowania na zaznaczonej ścianie](shots/hatch-origin-grip.webp)

## Według skali

Rysunek w skali 1:200 nie powinien wyglądać tak jak rysunek w 1:20. Sekcja **Według skali** na dole grafiki przechowuje progi; każdy to zakres (*od 1:*, *do 1:*) oraz pola, które zmienia. Pierwszy próg obejmujący skalę widoku wygrywa i zmienia tylko te pola, które ma ustawione. **Uprość w małych skalach** dodaje dwa progi do edycji (jednolite szare wypełnienie od 1:100, pełne od 1:200). Ikona oka przy progu wyświetla podgląd w jego skali. Aby rozdzielić grubości linii rdzenia i okładziny jednego typu ściany niezależnie od ich materiałów, warstwa typu ma własne ustawienie **Pióra według skali** w [Typy ścian](walls.md#wall-types).

![Progi według skali](shots/material-graphics-steps.webp)

### Cięcie w małej skali

Dla całego widoku ustawienie **Przekrój w małej skali** w **Ustawienia widoku** (i w każdym stylu w **Style widoków**) określa, jak rysowane są przecięte elementy począwszy od danej skali (**od 1:**, domyślnie 1:200):

- **Jak materiał**: nic się nie zmienia.
- **Jednolite**: każdy element jako jeden obszar w jednym kolorze.
- **Tylko kontur**: bez kreskowania, bez wypełnienia — sam obrys elementu.
- **Tylko rdzeń**: warstwa rdzenia wypełniona, pozostałe warstwy puste, wszystkie linie zachowane.

![Ustawienia widoku: minimalny odstęp kreskowania, cięcie w małej skali i zestaw grafiki materiałów](shots/view-material-graphics.webp)

![Te same opcje w Stylach widoków](shots/view-styles-material-graphics.webp)

## Standardy materiałów

Standard to lista reguł, z których każda dopasowuje nazwy materiałów (w kilku językach lub według kategorii) i nadaje im grafikę. Lista znajduje się w **Zarządzaj → Standardy materiałów…** (także **Materiały → Standardy materiałów…**). Opis standardu pokazuje pierwszy wiersz; **Więcej informacji** rozwija resztę. Okno otwarte z **Materiałów** albo z **Standardy rysunkowe → Materiały** ma obok tytułu przycisk **Wróć do Materiałów** (na materiale, na którym byłeś) lub **Wróć do Standardów rysunkowych**, i podobnie jak okno Materiały można je powiększać za prawy dolny narożnik.

![Standardy: własny standard Lapin oraz cztery normy](shots/material-standards.webp)

- **Wbudowane:** *Lapin* (1.2 — domyślny wygląd, który rozpoznaje też nazwy włoskie oraz zapobiega rysowaniu asfaltu i łożysk elastomerowych nazwanych po włosku, hiszpańsku, francusku, niemiecku, portugalsku lub polsku jako membrany lub betonu; wersję 1.0 zachowują projekty utworzone przed 18.11.2026), *ISO 128-50*, *DIN 1356*, *România (SR ISO 128-50)* i *BS 8888 / BS 1192*. Normy zostały opracowane przez Lapin na podstawie ich ogólnych zasad i oznaczone jako **Orientacyjny**: sprawdź je z normą, którą muszą spełniać Twoje rysunki. Standard nigdy nie jest wybierany automatycznie na podstawie Twojego języka ani kraju.
- **Wybór w nowym projekcie:** **Standard materiałów** na ekranie startowym oraz w **Preferencje → Język i nowe projekty → Nowe projekty** dla każdego nowego projektu. Projekt utworzony wcześniej zachowuje dotychczasowy sposób rysowania.

![Wybór standardu na ekranie startowym](shots/material-standard-start.webp)

![W Preferencjach](shots/preferences-material-standard.webp)

- **Zastosuj…** wyświetla podgląd: dla każdego materiału wygląd przekroju, rzutu i elewacji przed i po. Bez opcji **Zastąp grafikę ustawioną ręcznie** materiał z własną grafiką ją zachowuje, a standard uzupełnia tylko materiały bez własnej grafiki. **Pokaż tylko to, co się zmienia** ukrywa pozostałe. Jeden krok cofania cofa wszystko.

![Zastosowanie standardu wraz z podglądem](shots/material-standard-apply.webp)

- **Duplikuj** wbudowany standard, aby go edytować (wbudowane są tylko do odczytu). Edytor zawiera listę reguł (wygrywa pierwsza dopasowana; przeciągaj, przesuwaj w górę lub w dół, duplikuj, usuwaj), z których każda ma nazwy w poszczególnych językach, filtr kategorii oraz nadawaną grafikę z tymi samymi polami co materiał. Standard przenosi także własne wzory **.pat**.

![Reguły standardu](shots/material-standard-editor.webp)

- **Zapisz grafikę projektu jako standard…** tworzy standard z tego, co ustawiłeś ręcznie na materiałach projektu.

![Zapisywanie grafiki projektu jako standardu](shots/material-standard-from-project.webp)

- **Eksportuj** i **Importuj…** przenoszą standard jako plik; plik **.lapinstandards** przechowuje go wraz z innymi standardami biura.
- **Ze sklepu**: przeszukuj katalog według kraju i normy; **Podgląd** rysuje arkusz wzorcowy, **Zainstaluj** zapisuje na tym komputerze, **Aktualizuj** pobiera nowszą wersję (projekt nie zmienia się, dopóki jej nie użyjesz), **Użyj** wstawia standard do projektu i otwiera podgląd. **Opublikuj w sklepie…** w edytorze standardu zapisuje pliki i otwiera stronę autora.

![Karta sklepu](shots/material-standard-store.webp)

## Zestawy grafiki dla stylów widoków

**Zestaw grafiki materiałów** określa, jak materiały są rysowane w widokach, które z niego korzystają — nadrzędnie wobec ustawień samych materiałów: jednolity szary beton w widoku konstrukcyjnym, wykończenia bez kreskowania, izolacja w półtonie. Lista znajduje się w **Zarządzaj → Zestawy grafiki materiałów**. *Konstrukcja* i *MEP* są wbudowane; utwórz własne przez **Nowy zestaw**, **Importuj…**, **Zmień nazwę**, duplikowanie, eksport lub usunięcie.

![Zestawy grafiki materiałów](shots/material-graphics-sets.webp)

Każdy wpis dopasowuje materiał, wyrażenie nazwy lub kategorię i nadaje grafikę dla trzech rodzajów widoku; wygrywa wpis najbardziej szczegółowy. Styl widoku wskazuje swój zestaw (**Grafika materiałów** w **Style widoków**), a pojedynczy widok może wskazać inny albo *brak* (**Ustawienia widoku**). W nowych projektach style Konstrukcyjny i MEP używają zestawów *Konstrukcja* i *MEP*.

## Podkategorie i filtry w Widoczności / Grafice

W oknie **Widoczność / Grafika** rozwiń kategorię (na przykład ścianę), aby zobaczyć jej **podkategorie**: rdzeń, wykończenia, izolacja, membrany i inne warstwy. Każda ma **Kolor linii**, **Grubość linii**, **Wypełnienie**, **Kreskowanie cięcia** i **Półton**, dzięki czemu dany widok może rysować wykończenia bez kreskowania lub izolację jaśniej.

![Podkategorie ściany z ich grafiką](shots/vg-subcategory-graphics.webp)

Na karcie **Filtry** filtr ustawia także **Kreskowanie cięcia**, **Wypełnienie cięcia**, **Kolor kreskowania**, **Kreskowanie wyszarzone**, **Linia cięcia**, a dla elewacji — **Kreskowanie powierzchni** i **Wypełnienie powierzchni**. Pierwszy filtr na liście obejmujący element nadaje każde z tych pól.

![Filtr zmieniający kreskowanie i wypełnienie](shots/vg-filter-hatch.webp)

Wygrywa najsilniejszy poziom: własne ustawienia elementu, filtry widoku, podkategoria, zestaw grafiki widoku, cięcie w małej skali, warstwa typu ściany lub stropu (jej [pióra według skali](walls.md#wall-types)), próg skali materiału, materiał, a na końcu standard.

Aby zmienić kreskowanie jednego elementu tylko w jednym widoku (skalę kreskowania ławy fundamentowej, usunięcie kreskowania z elewacji), zaznacz go i użyj **Grafika w tym widoku…** (prawy przycisk myszy albo Właściwości → **Grafika w widoku**): to najsilniejszy poziom ze wszystkich. Zobacz [Grafika w tym widoku](views.md#graphics-in-this-view).

## Wzory kreskowania

**Zarządzaj → Wzory kreskowania** zawiera wbudowane wzory, wzory **Tego projektu** oraz **Moje wzory**. Oprócz **Importuj .pat** i **Eksportuj .pat**, polecenie **Nowy wzór** tworzy wzór z liczb: rodzina linii ma **Kąt**, **Początek** (x, y), **Przesunięcie (Delta)** (x, y: przesunięcie kolejnej linii) oraz **Kreski** (**+ Kreska**, **+ Przerwa**, **+ Kropka**); **Dodaj rodzinę** krzyżuje kolejny zestaw linii. Podgląd i rzeczywisty rozstaw aktualizują się podczas wpisywania, a **Jednostki** i **Skala** określają sposób układania. **Utwórz wzór** zapisuje go; zmiana nazwy wzoru aktualizuje każdy materiał, standard, zestaw i filtr, który z niego korzysta. Wzoru w użyciu nie da się usunąć bez potwierdzenia.

![Wzór utworzony z liczb](shots/hatch-patterns-family.webp)

Kliknij nazwę wzoru, aby go otworzyć. Własne wzory **Tego projektu** edytuje się bezpośrednio na miejscu: zmień kąt, początek, przesunięcia i kreski, nazwę, opis lub jednostki, a potem kliknij **Zapisz**. Wzory wbudowane są stałe (ich pola są wyszarzone); aby zmienić jeden z nich, użyj go jako podstawy własnego wzoru:

- **Duplikuj** (dowolny wzór z liniami lub kafelkowy, wbudowany lub własny) otwiera nowy wzór zaczynający się jako jego kopia o nazwie *NAZWA-COPY*; zmień go, a potem kliknij **Utwórz wzór**. Przedtem nic nie jest zapisywane.
- **Nowy wzór → Zacznij od** robi to samo z poziomu listy: wybierz wzór startowy albo *Pusty*, aby zacząć od jednej linii pod kątem 45°.

![Nowy wzór rozpoczęty od wbudowanego](shots/hatch-patterns-start-from.webp)

**Usuń** (w edytorze albo ikona kosza obok wzoru projektu na liście) usuwa wzór projektu po potwierdzeniu. Przy wzorze w użyciu pokazuje się, w ilu miejscach jest wskazany: po usunięciu materiały, standardy i zestawy tracą to kreskowanie, a narysowane kreskowania przejmują linie 45° (*LINES45*); same elementy pozostają bez zmian, a **Cofnij** przywraca wszystko w jednym kroku. Wzorów wbudowanych nie można usunąć.

### Zapisz jako wzór kreskowania

Narysuj wzór za pomocą linii, polilinii, łuków i okręgów w dowolnym widoku (wiązanie cegieł, spoiny płytek), zaznacz je i wybierz **Rysuj → Wypełnienie → Zapisz jako wzór kreskowania** (albo wpisz **SAVEHATCH**). Kliknij dwa narożniki komórki (lub naciśnij <kbd>Enter</kbd>, aby użyć obwiedni rysunku), a następnie nadaj nazwę i wybierz jednostki **Kreślarskie** lub **Rozmiar rzeczywisty**.

![Zapisywanie narysowanych linii jako wzoru](shots/save-hatch.webp)

Proste linie i kropki powtarzające się wzdłuż komórki stają się dokładnymi rodzinami linii, które przenosi plik **.pat** dla innych programów. Łuki i okręgi tworzą wzór kafelkowy, który Lapin rysuje bezpośrednio, DXF przenosi jako linie, a IFC jako najbliższe kreskowanie.

![Wzór jest w projekcie](shots/save-hatch-result.webp)

**Otwórz w edytorze** wyświetla go wraz z jego rodzinami.

![Zapisany wzór na liście](shots/hatch-patterns-saved.webp)

Zobacz także [Materiały, tekstury i kreskowania](materials.md), [Przekroje, elewacje i 3D](views.md) oraz [Rysowanie i wiersz poleceń](drafting.md).
