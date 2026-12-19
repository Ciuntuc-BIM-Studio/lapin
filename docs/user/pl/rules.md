---
title: Reguły
order: 53
summary: Wartości graniczne i wybory, z których korzystają narzędzia programu Lapin, zapisane jako dane do odczytu i zmiany — parametry schodów, stale zbrojeniowe, średnice i haki, minimalne spadki dachów, klasy śrub, współczynniki obciążeń i obciążenia użytkowe; pakiet dla Twojego kraju; sprawdzane względem projektu, nigdy nie narzucane.
---

Narzędzia programu Lapin pracują na liczbach: maksymalna wysokość stopnia, stale, z których można zrobić pręt, minimalny spadek pokrycia dachowego. **Zarządzaj → Ustawienia projektu… → Reguły…** pokazuje te liczby w tabelach, abyś mógł je przeczytać, zmienić na normę swojego kraju lub praktykę swojego biura i zachować razem z projektem.

![Zarządzaj → Ustawienia projektu… → Reguły](shots/rules-dialog.webp)

> Każda wartość w Regułach ma charakter **orientacyjny**. Wartości dostarczane z programem Lapin zostały zapisane przez Lapin, a nie skopiowane z księgi norm; wartości ustawione przez Ciebie należą do Ciebie. Zweryfikuj je z obowiązującą normą, zanim się na nich oprzesz.

## Niczego nie odrzuca

Reguła jest podpowiedzią. Narzędzie Schody dąży do wysokości stopnia podanej w regułach, nowy pręt przyjmuje wymienioną w nich stal, dach poniżej minimalnego spadku swojego pokrycia otrzymuje ostrzeżenie. Zawsze możesz narysować to, co chcesz: narzędzia proponują i ostrzegają, nigdy nie blokują.

## Pakiety

**Pakiet** to nazwany zestaw reguł: wszystkich albo tylko wybranych (to, co pominie, pochodzi z pakietów poniżej, a następnie z wartości programu Lapin).

- **Romania (indicative)** to własny pakiet Lapin, oznaczony jako *Lapin, orientacyjny*. Zawiera wartości, z których narzędzia korzystały od początku (STAS 2965 i NP 063 dla schodów, SR EN 1992-1-1 dla prętów). Jest tylko do odczytu: **Duplikuj** tworzy w projekcie kopię do edycji.
- **Ten projekt** zawiera pakiety utworzone przez Ciebie. Podróżują one wewnątrz pliku projektu.

Wybierz pakiet na liście po lewej, aby go zobaczyć. **Użyj w tym projekcie** czyni go pakietem odczytywanym przez narzędzia (oznaczony jest jako *W użyciu*). **Duplikuj** kopiuje pokazany pakiet, **Usuń** usuwa Twój pakiet (projekt wraca do pakietu Lapin, jeśli usunięty był w użyciu), a **Nazwę** i **Opis** własnych pakietów można edytować wraz z metadanymi pakietu: jego **Krajem**, **Wydaniem przepisów**, z którego odczytano wartości (przepisy się zmieniają: pakiet nazywa wydanie, za którym podąża), **Językiem** (kod dwuliterowy, np. sv) oraz **Źródłami, po jednym w wierszu**. Podróżują one z pakietem w jego pliku.

**Eksportuj…** zapisuje pakiet jako plik `.lapinrules`, a **Importuj…** wczytuje go z powrotem jako pakiet projektu: w ten sposób reguły biura lub kolegi wędrują między projektami.

## Kilka pakietów naraz

Projekt może odczytywać kilka pakietów ułożonych jeden na drugim: pakiet kraju na dole, pakiet biura na nim, a pod wszystkimi wartości programu Lapin. Każda wartość pochodzi z najwyżej położonego pakietu, który ją zawiera, potem z pakietów pod nim, a na końcu z wartości Lapin. Pakiet nie musi więc zawierać wszystkiego: pakiet biura zmieniający wyłącznie wysokość stopnia schodów mieszkalnych pozostawia wszystkie pozostałe wartości pakietom poniżej.

**Pakiety odczytywane przez ten projekt** pokazuje stos od góry. **Połóż na wierzchu** umieszcza wyświetlany pakiet ponad tymi, które czyta projekt; strzałki przesuwają pakiet w górę lub w dół, a × zdejmuje go ze stosu (pakiet pozostaje w projekcie). **Użyj w tym projekcie** sprawia, że pokazywany pakiet staje się jedynym odczytywanym przez projekt. Każda zmiana to jeden krok cofania.

**Skąd pochodzi każda wartość** pokazuje dla otwartej karty każdą wartość tak, jak ją odczytuje projekt, oraz pakiet, z którego pochodzi (*Wartości Lapin*, jeśli żaden pakiet jej nie podaje). Twój pakiet zawierający daną kartę może ją oddać przez **Pozostaw pakietom poniżej**: jego wartości pochodzą wtedy z pakietów pod nim.

![Dwa pakiety na stosie i źródło każdej wartości](shots/rules-stack.webp)

## Co zawiera pakiet

Każda część pakietu odczytywana przez moduły projektu ma swoją kartę:

- **Schody.** Jedna kolumna dla każdego **Zestawu schodów** (mieszkalne, użyteczności publicznej, wejściowe i pochylnia oraz zestawy dodane przez **Nazwa nowego zestawu**): wysokość stopnia, szerokość stopnia i krok (2 wysokości + szerokość), każde z wartością minimalną, docelową i maksymalną, minimalna szerokość biegu, wysokość prześwitu, minimalna i maksymalna liczba stopni w biegu oraz maksymalne nachylenie. Wartość minimalna większa niż maksymalna jest odrzucana z komunikatem. Typ schodów wybiera swój zestaw na karcie **Reguły** (zobacz [Schody](stairs.md)).
- **Zbrojenie.** **Dostępne stale** i **Stal nowego pręta**; dla każdej stali jej **Symbol**, **fyk** i **Ciągliwość** (stal mająca symbol wypisuje swoje pręty z jego użyciem, dzięki czemu `4-RB9` i `4-DB16` współistnieją w jednym projekcie, a reszta opisu stosuje się do notacji; jej fyk służy do sprawdzeń betonu, gdy wartości obliczeniowe wskazują *fyk ze stali prętów*; puste pole używa symbolu notacji i fyk programu Lapin dla jego stali), **Dostępne średnice**, **Trzpień** (średnica gięcia, krotność Ø według średnicy pręta) oraz **Haki** (prosty odcinek za łukiem, krotność Ø według kąta haka) i **Minimalna długość końca haka**. Listy Stali i Średnicy w narzędziach prętów i we Właściwościach biorą dane stąd; nowy pręt pobiera stąd stal, końce haków oraz — gdy trzpień różni się od wartości Lapin — promień gięcia (zobacz [Zbrojenie proste](rebar.md)).

![Własny symbol stali, fyk i ciągliwość](shots/rules-steels.webp)

- **Dachy.** **Minimalny spadek** każdego **Pokrycia**: dach poniżej tej wartości otrzymuje ostrzeżenie, że może nie odprowadzać wody.
- **Obciążenia.** **Zestawy współczynników**, z których korzystają kombinacje obciążeń (zobacz [Obciążenia](loads.md)): wbudowane w Lapin `en` (EN 1990 Załącznik A1, wartości zalecane) i `cr0` (CR 0-2012) oraz zestawy dodane przez **Nazwa nowego zestawu** (każdy zaczynający od obecnie wybranego). Dla wybranego zestawu: **Etykieta**, γG,sup, γG,inf, γQ, ξ oraz **Wyrażenie** (6.10 albo 6.10a i 6.10b), z którym startuje projekt; **γd według klasy bezpieczeństwa** dla przepisów umieszczających klasę bezpieczeństwa po stronie obciążeń (γd mnoży niekorzystne oddziaływania w kombinacjach stanu granicznego nośności; bez klasy γd = 1); **ψ śniegu według s0,k lokalizacji** dla przepisów uzależniających ψ śniegu od obciążenia śniegiem (bez stref: ψ z tabeli; ze strefami s0,k lokalizacji przyjmuje ostatnią strefę, do której dociera); **ψ według kategorii** oraz **Obciążenia użytkowe qk** każdej kategorii użytkowania. Projekt wybiera swój zestaw i klasę bezpieczeństwa w Obciążenia → Kombinacje. Dwa zestawy Lapin zawierają dokładnie te wartości, z których kombinacje korzystały dotąd, więc projekt daje takie same kombinacje z pakietem Lapin jak z jego kopią.

  Tam, gdzie przepisy zapisują kombinacje jako listę zamiast wyrażenia EN 1990 (współczynnik przy każdej grupie oddziaływań, np. 1,5 (DL + LL) oraz 1,2 (DL + LL + WL)), wpisz je w polu **Wymienione kombinacje**, po jednej w wierszu: `name | G=1.5 Q=1.5` albo `name | sls-characteristic | G=1 Q=1` dla kombinacji użytkowalności. G to oddziaływania stałe, Q zmienne użytkowe, S śnieg, W wiatr; grupa niewymieniona w wierszu nie bierze udziału. Zestaw z listą tworzy kombinacje nośności na podstawie listy (po jednej dla każdego kierunku wiatru lub układu śniegu), a nie z wyrażenia i γ; bez wierszy użytkowalności kombinacje użytkowalności nadal powstają z ψ. Kombinacje sejsmiczne pozostają własne dla projektu.

![Kombinacje wymienione w zestawie](shots/rules-combinations.webp)

![Karta Obciążenia w pakiecie](shots/rules-loads.webp)

- **Klimat.** Lista regionów — dla Szwecji kommun, dla innego kraju powiat lub miejscowość: **Regiony to** nadaje im nazwę (Kommun, Powiat), a każdy wiersz podaje **sk** regionu (charakterystyczne obciążenie gruntu śniegiem, kN/m²) oraz **vb,0** (bazowa prędkość wiatru, m/s; obok pokazywane jest qb = ½ · 1,25 kg/m³ · vb,0²) albo — tam, gdzie przepisy podają ciśnienie — jego **qb** (kN/m²). Dodaj region przez **Nazwa nowego regionu** albo **Wklej listę…** z wierszami skopiowanymi z arkusza kalkulacyjnego (nazwa, sk, vb,0, kolumny rozdzielone tabulatorami lub średnikami; wiersz nagłówka jest pomijany, a region już istniejący na liście przejmuje wklejone wartości). Projekt wybiera swój region w Obciążenia → Śnieg i wiatr (zobacz [Obciążenia](loads.md)). Własny pakiet Lapin nie zawiera regionów.

![Karta Klimat w pakiecie](shots/rules-climate.webp)

- **Dostępność.** Minimalna szerokość w świetle drzwi (wewnątrz ościeżnicy, tak jak etykiety piszą `{clearWidth}`), minimalna szerokość korytarza (pomieszczenia o funkcjach wymienionych w **Korytarze to pomieszczenia o funkcjach**, domyślnie Komunikacja, w najwęższym miejscu, do wykończenia), **Średnica okręgu manewrowego**, jaki musi mieścić pomieszczenie o wskazanych funkcjach (domyślnie pokoje dzienne, sypialnie, kuchnie, łazienki, WC i korytarze), oraz czy **Pochylnie** są sprawdzane względem zestawu schodów pochylnia (jego maksymalnego nachylenia i minimalnej szerokości, dzięki czemu granica jest zapisana raz). Puste pole nie jest sprawdzane: własny pakiet Lapin nie sprawdza żadnego z nich, więc sprawdzenie projektu działa tak jak dotychczas, dopóki wartości pakietu nie powiedzą inaczej.

![Karta Dostępność w pakiecie](shots/rules-accessibility.webp)

- **Drogi ewakuacyjne.** Wymagania przepisów przeciwpożarowych dotyczące wyjść i szerokości (etap 1 dróg ewakuacyjnych: przepustowości, jeszcze bez trasowania ścieżek). **Użytkownicy według funkcji pomieszczenia**: powierzchnia na jedną osobę (m² na osobę) lub stała liczba osób według funkcji pomieszczeń; dodaj funkcję albo użyj **Wklej listę…** (funkcja, m² na osobę lub liczba osób w trzeciej kolumnie). **Szerokości**: szerokość w świetle potrzebna użytkownikom, na osobę oraz skokowo (minimalna szerokość do określonej liczby osób, następnie szerokość dodawana za każdą rozpoczętą grupę tylu a tylu osób; brana jest większa z tych dwóch), minimalna szerokość w świetle drzwi ewakuacyjnych, minimalna szerokość klatki chronionej, liczba osób, od której drzwi pomieszczenia dobiera się łącznie, oraz minimalna wysokość w świetle drzwi dużego pomieszczenia. **Wyjścia kondygnacji**: przyjmowanie najszerszego wyjścia za zablokowane, gdy kondygnacja ma co najmniej dwa (ostrożny wariant domyślny, dopóki ścieżki nie są wyznaczone), albo wliczanie wszystkich. **Odległości** (mierzone od etapu 3): po linii przejścia, w odstępie od ścian albo w linii prostej × współczynnik. **Klasy budynku i ich dopuszczalne długości dojścia**: klasy pożarowe i kategorie dróg rozróżniane przez przepisy, a dla każdej klasy (i kategorii) najdłuższe dojście przy jednym wyjściu, przy większej liczbie wyjść oraz najdłuższy ślepy korytarz. Własny pakiet Lapin nie zawiera tych danych, więc nic nie jest sprawdzane, dopóki Twój pakiet ich nie określi. Przykładowy pakiet węgierski (OTSZ, orientacyjny, na podstawie wartości użytkownika: tabela szerokości, drzwi 900 mm, drzwi 1,95 m dla pomieszczeń powyżej 50 osób, klasy A–E) znajduje się w `docs/examples/escape-routes/` repozytorium Lapin: zaimportuj go i uzupełnij wskaźniki liczby osób oraz dopuszczalne długości z obowiązujących przepisów.

- **Notacja.** Teksty zapisywane na rysunkach i w zestawieniach dla kraju lub biura: symbol pręta oraz sposób zapisu liczby prętów w etykiecie (`4-DB16`), rozstaw (`@ 150 c/c`), nagłówki zestawienia, znak rzędnej poziomu. Teksty pakietu leżą pod własnymi tekstami projektu (blok **Notacja** w Ustawieniach zbrojenia oraz w Poziomach: wybrany tam zestaw gotowy lub tekst ma pierwszeństwo przed pakietem; tekst pochodzący z pakietu jest tam oznaczony jako *Z reguł*). Każda notacja (Zbrojenie, Poziomy…) wyświetla **Zestaw gotowy** pakietu oraz pole dla każdego tekstu wraz z tokenami, które odczytuje: wpisz tam własny tekst pakietu albo zostaw pusty, aby użyć zestawu gotowego lub wartości Lapin; **Wyczyść tę notację** usuwa zestaw gotowy i teksty pakietu. Tekst używający tokenu, którego jego notacja nie odczytuje, zostaje oznaczony na czerwono jako `{token} ?`, a sprawdzenie reguł zgłasza błąd. **Pobierz notację projektu** kopiuje notację projektu do pakietu, dzięki czemu możesz ustawić ją raz tam, gdzie od razu widać rysunek, a potem zapisać w pakiecie. Formuły działają w tekście pakietu tak samo jak w projekcie: `{= if(steel == 'SR24', 'RB', 'DB')}{d}` pisze RB przed średnicą pręta gładkiego i DB przed pozostałymi. Własny pakiet Lapin nie zawiera notacji.

![Karta Notacja w pakiecie](shots/rules-notation.webp)

- **Śruby.** Klasy śrub dostępne dla połączenia stalowego (wbudowane w Lapin 4.6, 5.6, 8.8 i 10.9; własne, takie jak A325 lub A490, dodane do pakietu). Karta wyświetla klasy jako kolumnę nazw: zmień nazwę bezpośrednio na liście, **Usuń tę klasę z listy** przez × (jedna klasa zawsze zostaje) albo wpisz **Nowa klasa** i naciśnij Enter lub **Dodaj klasę**. Lista klas połączenia stalowego we właściwościach oraz w połączeniach hali pochodzi z tej listy (klasa już przypisana do połączenia nadal pozostaje dla niego dostępna). Własny pakiet Lapin jest tylko do odczytu: zduplikuj go, aby zmienić klasy.

## Sprawdź projekt

**Sprawdź projekt** wymienia wszystko w projekcie, co odbiega od używanych reguł, zgrupowane według modułów: typ schodów o wysokości stopnia niezgodnej z pakietem, pręt ze stali nieoferowanej przez pakiet, dach poniżej minimalnego spadku, połączenie stalowe z klasą śrub spoza pakietu oraz — gdy określa to Dostępność pakietu — drzwi węższe niż minimalna szerokość w świetle, pochylnię bardziej stromą (lub węższą) niż zestaw pochylni, korytarz węższy niż minimalna szerokość, pomieszczenie niemieszczące okręgu manewrowego, a także — gdy określają to Drogi ewakuacyjne pakietu — kondygnację o wyjściach zbyt wąskich dla jej użytkowników (lub bez wyjść), drzwi ewakuacyjne węższe niż minimalna szerokość, drzwi dużego pomieszczenia zbyt wąskie łącznie lub zbyt niskie, chronioną klatkę schodową zbyt wąską, klasę pożarową projektu niewymienioną w pakiecie oraz dla każdej sprawdzonej kondygnacji notatkę, że osiągalność i niezależność wyjść nie zostały jeszcze zweryfikowane. Kliknij wiersz, aby zaznaczyć element, którego dotyczy. Sprawdzenie niczego nie zmienia.

## Przepustowość ewakuacji

**Architektura → Pomieszczenie → Przepustowość ewakuacji…** pokazuje etap 1 dróg ewakuacyjnych dla całego projektu, wyliczany z używanych reguł przy każdym otwarciu (nic nie jest przechowywane):

- **Budynek**: **Klasa pożarowa**, **Kategoria dróg** i **Tryskacze** projektu, według których odczytywane są limity długości z reguł; widoczne są limity dla tej klasy (sprawdzane po wytrasowaniu ścieżek). Klasa niewymieniona w pakiecie jest zachowywana, a Sprawdź projekt o tym informuje.
- **Kondygnacje**: użytkownicy każdej kondygnacji (pomieszczenia o funkcji spoza listy wyświetlane jako `+n ?`), wyjścia z szerokościami w świetle, szerokość wymagana dla użytkowników, szerokość zapewniana przez wyjścia (pomniejszona o najszersze, gdy jest uznawane za zablokowane) oraz informacja, czy jest wystarczająca.
- **Zestawienie przepustowości ewakuacji** oraz **Zestawienie obciążenia użytkownikami** tworzą te dwie tabele jako zestawienia (w przeglądarce projektu, pod Zestawienia) do umieszczenia na arkuszach i eksportu.

Dane pochodzą z właściwości elementów w sekcji **Ewakuacja**, gdzie każda zmiana stanowi jeden krok cofania: drzwi mogą być **Wyjściem z kondygnacji**, **Wyjściem końcowym**, oznaczone jako **Nie są drzwiami ewakuacyjnymi** (dźwigu, szafy — pomijane w sprawdzeniach) lub zwykłymi drzwiami na drodze, z podaną szerokością w świetle; pomieszczenie pokazuje liczbę użytkowników i jej źródło, przyjmuje własną liczbę (**Osoby, wpisane**) i może być **Strefą bezpieczną** (przedsionek chroniony, zewnątrz — nie dolicza żadnych osób); schody mogą być **Chronioną klatką schodową**. W IFC drzwi ewakuacyjne zapisują `Pset_DoorCommon.FireExit`, chronione schody `Pset_StairCommon.FireExit`, pomieszczenie swoje `Pset_SpaceOccupancyRequirements.OccupancyNumber`, a zestaw `Lapin_Egress` programu Lapin zapisuje rodzaj wyjścia oraz strefę bezpieczną.

Sprawdzanie, czy każde pomieszczenie dociera do wyjścia, długości dojścia i ślepych korytarzy pojawi się w kolejnych etapach (docs/plan-escape-routes.md); do tego czasu sprawdzenie informuje, że osiągalność i niezależność wyjść nie są weryfikowane.

## Zastosuj do typów schodów

Typ schodów zachowuje reguły, z którymi został utworzony, więc zmiana pakietu nie przesuwa już narysowanych schodów. **Zastosuj do typów schodów** kopiuje używane reguły do każdego typu schodów, z zachowaniem wybranego dla niego zestawu, w jednym kroku cofania. Lapin informuje, ile typów uległo zmianie albo że wszystkie już spełniają reguły.

![Sprawdź projekt](shots/rules-check.webp)

## Pakiet dla Twojego kraju

Lapin dostarcza jeden pakiet — dla Rumunii — a jego wartości są orientacyjne. Aby pracować według przepisów innego kraju, utwórz z nich pakiet. Przepisy kraju mogą tworzyć jeden pakiet albo mniejsze części (obciążenia, schody, zbrojenie, notacja…), z których każda przechowuje tylko swoje karty, dzięki czemu użytkownik układa na stosie te części, których potrzebuje:

1. **Duplikuj** *Romania (indicative)* i nazwij kopię od kraju, części oraz wydania, na przykład *Polska, obciążenia (PN-EN 1991)*. Wypełnij **Kraj**, **Wydanie przepisów**, **Język** oraz **Źródła, po jednym w wierszu** (rozporządzenie, rok, link).
2. Zmień karty na swoje przepisy: zestawy schodów, pochylni i wejściowych, stale, średnice i haki, minimalne spadki dachów, klasy śrub, obciążenia (własny zestaw współczynników z γd według klasy bezpieczeństwa oraz ψ śniegu według s0,k albo z listą kombinacji; obciążenia użytkowe), klimat (sk i vb,0 według regionu), dostępność (szerokości drzwi i korytarzy, okrąg manewrowy, sprawdzanie pochylni) oraz notację (wpisz ją na karcie Notacja albo ustaw w blokach Notacja w projekcie, a następnie kliknij **Pobierz notację projektu**). W przypadku pakietu częściowego kliknij **Pozostaw pakietom poniżej** na każdej karcie, której ten pakiet nie zmienia.
3. Kliknij **Użyj w tym projekcie** (lub **Połóż na wierzchu** nad inną częścią), a potem wybierz nowy zestaw współczynników w Obciążenia → Kombinacje oraz region lokalizacji w Obciążenia → Śnieg i wiatr i uruchom **Sprawdź projekt**.

Wpisuj wartości samodzielnie, po kolei, z obowiązującego wydania. Nie kopiuj do pakietu tekstu normy ani całych tabel: niektóre akty prawne można przytaczać swobodnie, ale normy (EN i ich wydania krajowe) są objęte prawem autorskim, a pakiet pozostaje zwięzły, z wymienionymi źródłami. Pakiet jest zawsze oznaczony jako orientacyjny: za weryfikację jego wartości odpowiadasz Ty.

Aby udostępnić pakiet, użyj **Eksportuj…**, zapisując go jako plik `.lapinrules` dla współpracowników, albo udostępnij go wszystkim użytkownikom programu Lapin przez [sklep rozszerzeń](extensions.md): jego manifest ma rodzaj `rules`, zawiera `"indicative": true`, podaje licencję, taką jak `CC0-1.0` lub `CC-BY-4.0`, oraz języki tekstów (`"languages": ["sv"]`), i trafia poprzez pull request w katalogu. Przed opublikowaniem jest weryfikowany.
