---
title: Grafy wizualne
order: 128
summary: Łącz węzły w przepis — liczby, listy, punkty i własne polecenia narzędzi — oglądaj efekt jako zarys podglądu i wypiekaj go w jednym kroku cofania.
---

<!-- video twisted-tower -->

## Czym jest graf

**Graf** to przepis narysowany jako bloki i przewody. Każdy blok to **węzeł**: liczba, zakres liczb, punkt, suma albo jedno z narzędzi aplikacji (Ściana, Strop, Słup… każde polecenie Twojej edycji). Przewody przekazują to, co daje jeden węzeł, do drugiego. Lapin przelicza graf na bieżąco w trakcie zmian i pokazuje na rzutach oraz w widoku 3D **zarys podglądu** tego, co powstałoby z grafu; nic nie zostaje utworzone w modelu, dopóki nie naciśniesz **Utwórz**, a wtedy całość staje się jednym krokiem cofania.

Grafy nie wymagają programowania ani Pythona: oblicza je silnik Lapin, zarówno w aplikacji desktopowej, jak i w Lapin w przeglądarce. Są zapisywane razem z projektem.

## Panel Grafy

Otwórz **Widok → Grafy** albo przycisk **Grafy** na pasku szybkich narzędzi przy lewej krawędzi okna (za dziewięcioma ponumerowanymi narzędziami; **Przywróć szybkie narzędzia** przywraca go, jeśli ustawiłeś własny pasek). Panel otwiera się obok widoku: przeciągnij linię między nimi, aby podzielić szerokość. W aplikacji desktopowej przeciągnij kartę **Grafy** poza okno (albo naciśnij przycisk okna obok kart), aby panel stał się osobnym oknem — pływającym lub na drugim monitorze; zarys podglądu nadal wyświetla się w oknie głównym.

![Graf tworzący rząd ścian: panel obok rzutu, ściany jako zarys podglądu](shots/graphs-panel.webp)

- **U góry**: lista grafów projektu, **Nowy graf**, nazwa grafu (wpisz, aby zmienić nazwę), **Usuń graf**, oko pokazujące lub ukrywające zarys podglądu oraz **Utwórz**.
- **Obszar roboczy**: kliknij dwukrotnie puste miejsce, aby dodać węzeł: wpisz kilka liter (`wall`, `range`, `point`) i naciśnij **Enter**. Przeciągnij od wyjścia (prawa strona węzła) do wejścia (lewa strona), aby je połączyć przewodem. Przeciągaj węzeł za jego tytuł; klikaj z Shiftem, aby zaznaczyć ich więcej, albo obrysuj je prostokątem zaznaczenia; **Delete** je usuwa. Kółko myszy przybliża i oddala, środkowy przycisk (lub **Spacja** i przeciągnięcie) przesuwa płótno. Graf dopasowuje się do obszaru roboczego przy otwarciu i zmianie rozmiaru panelu, dopóki sam go nie przybliżysz ani nie przesuniesz; przycisk **Dopasuj** w rogu obszaru roboczego (albo **F** czy **Home**) dopasowuje go ponownie. Liczby zapisywane są z kropką dziesiętną, tak jak wyświetlają je węzły; wpisany przecinek dziesiętny również jest rozpoznawany.
- **Inspektor**, po prawej: wejścia zaznaczonego węzła bez podłączonego przewodu (wpisz wartość), jego wynik oraz powód błędu, jeśli wystąpił.

Każda zmiana to jeden krok cofania: **Ctrl+Z** cofa dodanie, przesunięcie lub połączenie węzła tak samo, jak cofa ścianę.

## Porty i listy

Porty są oznaczone kolorami według tego, co przenoszą: liczby na niebiesko, teksty na bursztynowo, punkty na zielono, elementy na fioletowo, listy na szaro. Przewód między niezgodnymi rodzajami jest odrzucany z podaniem powodu.

Nie ma tu drzew danych. **Lista** podłączona do wejścia przyjmującego pojedynczą wartość uruchamia węzeł raz dla każdego elementu: **Ciąg** trzech liczb podana na X węzła **Punkt** daje trzy punkty, a trzy punkty na Początek węzła **Ściana** dają trzy ściany. Kilka list działa równolegle obok siebie; krótsza lista powtarza swój ostatni element. Przewód niosący listę jest rysowany grubszą linią z liczbą elementów na nim. Niektóre wejścia przyjmują zamiast tego całą listę naraz (**Liczba elementów**, **Suma**, **Element**, **Polilinia**). Wejście listowe narzędzia (elementy, na których pracuje **Stopy fundamentowe pod słupami**, punkty stropu) bierze całą listę w jednym uruchomieniu; lista list uruchamia je raz dla każdej listy, podobnie jak lista polilinii podłączona do punktów stropu: powstaje jeden strop dla każdego obrysu.

Węzeł narzędzia przyjmuje te same wejścia co jego polecenie: **Ściana** ma punkty **Początek** i **Koniec**, wysokość, kondygnację i typ. Jego wyjściami są **Utworzone elementy** oraz **Wynik** (odpowiedź polecenia).

## Węzły list

Oprócz węzłów **Zakres**, **Ciąg**, **Liczba elementów**, **Element**, **Odwróć**, **Spłaszcz**, **Suma**, **Najmniejszy i największy** oraz **Filtruj**, grupa **Listy** zawiera:

- **Lista**: lista, którą wpisujesz ręcznie, rozdzielając pozycje średnikami lub stawiając każdą w osobnym wierszu: `3; 4,5; 6`. Przecinek i kropka dziesiętna działają tak samo. **Rodzaj** **Auto** zwraca liczby, gdy każda pozycja jest liczbą, a w przeciwnym razie teksty; **Liczby** wskazuje, która pozycja nie jest liczbą; **Teksty** zachowuje wszystko jako tekst.
- **Połącz listy**: listy podłączone do A, B, C i D jedna po drugiej. Pojedyncza wartość liczy się jak lista jednoelementowa, więc węzeł zbiera też kilka pojedynczych wartości w listę; puste wejście jest pomijane.
- **Sortuj**: sortuje liczby według wielkości, a teksty alfabetycznie z naturalnym porządkiem liczb w nich zawartych (W2 przed W10, niezależnie od wielkości liter). Podłącz inną listę do **Według**, aby sortować według jej wartości, pozycja za pozycją: na przykład ściany danej klasy według ich wysokości (**Właściwość** `height` podłączona do Według). **Malejąco** odwraca kolejność. Równe wartości zachowują swoją kolejność; puste pozycje trafiają na koniec. **Kolejność** podaje poprzedni indeks każdej pozycji, licząc od 0.
- **Część listy**: **Liczba** elementów począwszy od **Początku** (od 0). Ujemny początek liczy od końca; brak podanej liczby bierze wszystko do końca. Pierwsze trzy: początek 0, liczba 3; ostatnie trzy: początek -3.
- **Unikalne**: każda wartość raz, w kolejności pierwszego wystąpienia, oraz **Ile razy** każda wystąpiła. Liczby różniące się najwyżej o jedną miliardową są traktowane jako równe, punkty również; teksty są porównywane dosłownie (wielkość liter ma znaczenie), a liczba 1 nie jest tekstem „1”.
- **Każdy z każdym**: każda para złożona z elementu z A i elementu z B. Wyjścia A i B mają długość równą liczbie par (każdy element A jest powtarzany, elementy B powtarzają się cyklicznie), więc kolejny węzeł zasilony obydwoma uruchamia się raz dla każdej pary: **Lista** wartości X i lista wartości Y podłączone do Każdy z każdym, a dalej do węzła **Punkt**, dają punkt na każdym przecięciu. Najwyżej 10 000 par.

## Węzły geometrii

Grupa **Geometria** tworzy punkty i proste kształty: **Punkt**, **Współrzędne punktu**, **Przesuń punkt**, **Odległość**, **Podziel linię**, **Siatka punktów**, **Punkty na okręgu**, **Linia**, **Polilinia**, **Prostokąt** oraz **Narożniki**, a także poniższe węzły przekształcające punkty i polilinie:

- **Obróć**: punkty lub polilinie obracane wokół pionowej osi przechodzącej przez **Środek** o **Kąt** w stopniach, przeciwnie do ruchu wskazówek zegara (brak środka: początek układu). Lista kątów i jeden obrys dają jeden obrócony obrys dla każdego kąta; lista obrysów i lista kątów obracają każdy obrys o własny kąt.
- **Skaluj**: punkty lub polilinie powiększane lub pomniejszane względem **Środka** przez **Współczynnik** (2 podwaja je, 0,5 zmniejsza o połowę; brak środka: początek układu). Podany **Współczynnik Z** skaluje wysokości niezależnie od rzutu.
- **Środek**: środek ramki otaczającej wszystkie podane punkty lub polilinie razem: środek prostokąta, punkt, wokół którego można go obracać lub skalować.
- **Punkty na okręgu** ma **Kąt początkowy** w stopniach: miejsce pierwszego punktu, liczone przeciwnie do ruchu wskazówek zegara od osi X (0, wartość domyślna, ustawia go na osi X).

## Skręcona wieża

Klasyczny przykład: stropy z serii, każdy obrócony nieco bardziej od poprzedniego i ewentualnie zwężający się ku górze, z suwakami dla liczby kondygnacji, ich wysokości, skręcenia i szerokości.


1. Pięć węzłów wejściowych: **Liczba całkowita** „Kondygnacje” (12), **Liczba** „Wysokość kondygnacji” (3,2 metra), **Liczba** „Całkowite skręcenie” (90 stopni), **Liczba** „Szerokość” (24 metry), **Liczba** „Zwężenie” (0,7: rozmiar najwyższego stropu przy rozmiarze dolnego równym 1).
2. **Ciąg** „Poziomy”: Początek ← Wysokość kondygnacji, Krok ← Wysokość kondygnacji, Liczba ← **Formuła** `a - 1` z Kondygnacji. Następnie węzeł narzędzia **Nowa kondygnacja**: Rzędna ← Poziomy, Wysokość ← Wysokość kondygnacji. Tworzy on kondygnację na każdym poziomie nad parterem. Nowy projekt ma już swoją kondygnację na poziomie 0, na której leży pierwszy strop: węzeł **Kondygnacje**, węzeł **Porównaj** (jego poziomy `=` 0) i **Filtruj** wybierają ją, a **Połącz listy** wstawia ją przed nowymi kondygnacjami.
3. **Prostokąt**: Szerokość i Głębokość ← Szerokość. **Środek** ← Obrys prostokąta: punkt, wokół którego obracają się stropy.
4. Obroty: **Formuła** `a / max(b - 1, 1)`, a ← Całkowite skręcenie, b ← Kondygnacje (najwyższy strop obraca się o pełne skręcenie); **Ciąg** „Obroty”: Początek 0, Krok ← Wzór, Liczba ← Kondygnacje.
5. Rozmiary: **Formuła** `(a - 1) / max(b - 1, 1)`, a ← Zwężenie, b ← Kondygnacje; **Ciąg** „Rozmiary”: Początek 1, Krok ← Wzór, Liczba ← Kondygnacje.
6. **Skaluj**: Punkty lub polilinia ← Obrys prostokąta, Środek ← Środek, Współczynnik ← Rozmiary. Następnie **Obróć**: Punkty lub polilinia ← Skaluj, Środek ← Środek, Kąt ← Obroty: po jednym obrysie na kondygnację, każdy obrócony i przeskalowany.
7. Węzeł narzędzia **Strop**: Punkty ← Obróć, Kondygnacja ← połączone kondygnacje. Jeden strop na każdej kondygnacji, pierwszy na parterze.
8. Słupy, jeśli chcesz: **Skaluj** ze Współczynnikiem 0,85 dla obróconych obrysów względem Środka, jego Punkty **Narożników** do Punktu węzła **Słup**, Kondygnacja ← połączone kondygnacje, Obrót ← Obroty.

Zrób z tego narzędzie (**Pokaż w Moich narzędziach**), nadaj pięciu wejściom wartość minimalną i maksymalną, a suwaki palety będą skręcać i zwężać wieżę na bieżąco podczas przeciągania; **Utwórz** tworzy kondygnacje, stropy i słupy w jednym kroku cofania. Trzydzieści kondygnacji wraz ze słupami przelicza podgląd w około jedną trzecią sekundy.

## Przykłady

**Nowy z przykładu…**, obok **Nowy graf** (oraz na pustym panelu), wymienia grafy dostarczane z Lapin, każdy z krótkim opisem tego, co tworzy. Wybierz jeden, a jego kopia zostanie zapisana w projekcie pod wolną nazwą i otworzy się dopasowana do obszaru roboczego: zmieniaj ją, naciśnij **Utwórz** albo otwórz jej paletę. Kopia należy do Ciebie; sam przykład nigdy się nie zmienia, a właścicielem w projekcie jest gospodarz, tak jak w przypadku każdego grafu.

- **Skręcona wieża**: opisana wyżej, gotowa do użycia: kondygnacje, wysokość, skręcenie, szerokość i zwężenie jako suwaki; tworzy kondygnacje, po jednym stropie na każdej i po cztery słupy na każdym stropie, z pierwszym stropem na parterze projektu.
- **Słupy na siatce**: **Siatka punktów** podłączona do węzła **Słup**; liczba słupów w obu kierunkach i ich rozstaw jako suwaki.
- **Ściany wokół prostokąta**: **Narożniki** **Prostokąta** podłączone do Początku i Końca węzła **Ściana**; szerokość i głębokość jako suwaki.

## Odczyt modelu

Grupa **Model** wczytuje wskazane przez Ciebie elementy (**Wybrane elementy** i **Użyj zaznaczenia** albo **Elementy klasy**) jako odniesienia. Każdy węzeł przyjmuje jeden element lub ich listę; element niewłaściwego rodzaju zgłasza błąd na własnej pozycji z podaniem powodu, podczas gdy pozostałe są odczytywane. Model odczytywany jest w jego aktualnym stanie: przesuń ścianę, a podgląd tego, co graf z niej tworzy, również się przesunie. Krzywe przekazywane są jako punkty według tej samej zasady, co każda krzywa w Lapin (żadna cięciwa nie odbiega o więcej niż milimetr).

- **Oś**: oś ściany (także łukowej), belki, ławy fundamentowej lub balustrady albo wszystkie osie siatki jako polilinia wraz z jej **Początkiem** i **Końcem**. Oś ściany leży u jej stopy, oś belki u jej góry.
- **Obrys**: zamknięty obrys stropu, pomieszczenia, dachu lub strefy terenu (nasadzenia) na jego poziomie oraz jego **Narożniki**.
- **Położenie**: miejsce, w którym stoi słup, stopa fundamentowa, mebel, drzwi lub okno, oraz jego **Obrót** w stopniach. Drzwi lub okno leżą na osi swojej ściany, na wysokości parapetu lub progu.
- **Prostopadłościan otaczający**: prostopadłościan wokół bryły dowolnego elementu tak, jak buduje go Lapin: jego najniższy i najwyższy narożnik, środek, wymiary wzdłuż X i Y oraz wysokość.
- **Geometria rysunku**: linia, polilinia, prostokąt, łuk lub okrąg narysowane narzędziami rysowania 2D albo geometria liniowa zaimportowanego pliku DXF w modelu: na poziomie swojego widoku (na rzucie — na poziomie jego kondygnacji), przy czym łuki i okręgi są zamieniane na punkty. Daje **Linię**, jej **Punkty**, **Początek**, **Koniec** oraz **Środek** łuku lub okręgu. Zaznacz kształty na rzucie, kliknij **Użyj zaznaczenia** w węźle Wybrane elementy i podłącz go: polilinia rysunkowa podłączona do **Narożników**, a następnie początki i końce jej odcinków do węzła **Ściana** tworzą ścianę wzdłuż każdego boku; linia rysunkowa podłączona do **Podziel linię**, a następnie do węzła **Słup** tworzy słupy w punktach podziału.

## Graf jako narzędzie

Graf może być własnym narzędziem: jego wejścia stają się polami małej **palety**, która przelicza go i wypieka bez otwierania obszaru roboczego, zarówno w aplikacji desktopowej, jak i w Lapin w przeglądarce.

![Rząd ścian jako narzędzie: jego paleta z liczbą i wysokością ścian, utworzonymi ścianami oraz zarysem podglądu na rzucie](shots/graphs-palette.webp)

- **Zrób z tego narzędzie**: kliknij puste miejsce obszaru roboczego, a w inspektorze pod **Graf jako narzędzie** zaznacz **Pokaż w Moich narzędziach**. Jego przycisk trafi do **Moich narzędzi**, do grupy **Grafy** (chyba że podasz inną nazwę), z podaną przez Ciebie nazwą (inaczej nazwą grafu), ikoną (`wall`, `grid`, `star`… lub literą) i podpowiedzią. Przycisk palety nad obszarem roboczym również otwiera paletę.
- **Pola** to węzły wejściowe grafu: **Liczba** (z jej jednostką, metrami lub stopniami; z wartością **Minimum** i **Maksimum** dostaje suwak), **Liczba całkowita**, **Tekst**, **Tak lub nie**, **Wybór**, **Wybrane elementy** (z przyciskiem **Użyj zaznaczenia**), **Kondygnacja** (kondygnacja widoku, chyba że wybrano inną) oraz **Typ** (typ ściany, typ stropu… dla pola Typ narzędzia). Zaznacz węzeł wejściowy i ustaw w sekcji **W palecie**, czy ma się tam wyświetlać, jego etykietę, **Kolejność** (te bez niej idą dalej, od góry do dołu tak jak na obszarze roboczym) oraz minimum, maksimum i krok dla liczby.
- **Co zwraca**: każdy węzeł **Pokaż wartość** pokazuje swoją wartość w palecie pod polami; zaznacz **Pokaż jego wartości w palecie** na dowolnym innym węźle (**Liczba elementów** utworzonych ścian, **Suma** długości), aby również go wyświetlić. Lista pokazuje pierwsze pozycje i łączną liczbę, a lista list małą tabelę.
- **Korzystanie**: zmień pole, a zarys podglądu natychmiast za nim podąży, pozostawiając model nietknięty. Puść kontrolkę (zwolnij suwak, naciśnij **Enter**, zaznacz pole, wybierz z listy), a wartość zostanie zapisana w grafie: jeden krok cofania, widoczny też na obszarze roboczym. **Utwórz** tworzy to, co pokazuje zarys podglądu, w jednym kroku cofania.

- **Wartości palety**, w sekcji **Graf jako narzędzie**, określają, do kogo należą wartości:
  - **Wspólne** (domyślnie): to, co zatwierdzisz w palecie, zapisywane jest w grafie jak wyżej. Wartości należą do grafu i są przechowywane w projekcie: współpracownik otwierający projekt dostaje to samo narzędzie, te same pola i ostatnio użyte wartości.
  - **Własne każdego użytkownika**: wartości grafu są wyłącznie wartościami domyślnymi. To, co zmienisz w palecie, jest zapisywane na Twoim komputerze dla tego projektu i tego grafu i nigdy nie jest zapisywane do samego grafu; współpracownik widzi wartości grafu albo swoje własne. Mała kropka obok pola oznacza Twoją wartość różniącą się od wartości grafu. Zarys podglądu i **Utwórz** korzystają z Twoich wartości, a Wypiecz tworzy tylko elementy: graf pozostaje bez zmian, a krok cofania nadal nazywa się „Wypiecz graf”. **Przywróć wartości grafu** zapomina Twoje wartości; **Zapisz jako wartości grafu** zapisuje je w grafie dla wszystkich w jednym kroku cofania. Twoja wartość, która przestała pasować (jej węzeł wejściowy został usunięty lub zmieniony, opcja wyboru nie jest już dostępna, liczba wyszła poza minimum i maksimum, kondygnacja lub typ zniknęły), ustępuje wartości z grafu.

W sesji współdzielonej goście nie otrzymują palety, tak jak nie mają dostępu do grafów.

## Grupy

Zaznacz kilka węzłów i naciśnij **G** (albo przycisk grupowania w rogu obszaru roboczego), aby zwinąć je w jeden węzeł: **grupę**. Jej wejściami są przewody wchodzące do tych węzłów z zewnątrz, a wyjściami te, które z nich wychodzą; graf przelicza się tak samo. Zaznacz grupę i kliknij **Rozwiń grupę** w inspektorze, aby odzyskać jej węzły w miejscu, gdzie stała grupa. Węzły wejściowe wewnątrz grupy nadal pozostają polami palety.

## Błędy

Węzeł, który zawodzi, zmienia kolor na czerwony i podaje powód w inspektorze (oraz po najechaniu kursorem): ściana o zerowej długości, dzielenie przez zero. Kolejne węzły informują, na którym wejściu brakuje danych; reszta grafu nadal jest przeliczana. Gdy zawodzi tylko część pozycji listy, węzeł staje się bursztynowy i podaje, ile z nich zawiodło.

## Komunikaty

Pod obszarem roboczym pasek o nazwie Komunikaty wymienia wyniki ostatniego przeliczenia: każdy węzeł, który zawiódł lub zgłosił ostrzeżenie, wraz z nazwą i powodem; węzły pozbawione danych wejściowych, ponieważ wcześniejszy węzeł zawiódł; osiągnięte przez graf limity; oraz jeden wiersz z liczbą uruchomionych poleceń i czasem wykonania. Rozwiń pasek jego strzałką, filtruj według Błędów, Ostrzeżeń lub Wszystkich, kopiuj wiersze jako zwykły tekst albo wyczyść listę. Kliknij wiersz, aby zaznaczyć odpowiedni węzeł i wyśrodkować go na obszarze roboczym. Każde przeliczenie zastępuje wiersze z poprzedniego, więc edycja nigdy nie zaśmieca listy; Wypiecz dopisuje własny wiersz z informacją, ile elementów utworzyło w jednym kroku cofania albo dlaczego odmówiło. Zwinięty pasek zajmuje jeden wiersz z najnowszym komunikatem i liczbą błędów. Jego wysokość oraz stan rozwinięcia są zapamiętywane. Goście nie mają panelu Grafy, więc u nich nic się nie zmienia.

## Wypiecz

**Utwórz** tworzy to, co pokazuje zarys podglądu, w jednym kroku cofania o nazwie **Utwórz z grafu**. Jeśli którykolwiek z węzłów narzędzi zawiedzie, nic nie zostaje utworzone, a Lapin informuje, który węzeł zawiódł. Po wypieczeniu zarys podglądu zostaje ukryty (oko przywraca jego widoczność).

![Wypieczony rząd ścian: trzy ściany, jeden krok cofania](shots/graphs-baked.webp)
 Wypiecz ponownie po wprowadzeniu zmiany, a graf utworzy nowe elementy; te utworzone wcześniej pozostają tak, jak są (w planach jest graf utrzymujący swoje elementy w synchronizacji ze zmianami).

## Warto wiedzieć

- Graf nie wykonuje kodu i nie może czytać ani zapisywać plików: narzędzia importujące, eksportujące ani otwierające projekty nie są dostępne jako węzły.
- Graf przelicza się maksymalnie przez 5 sekund i uruchamia naraz najwyżej 2000 poleceń; lista mieści najwyżej 10 000 pozycji.
- W sesji współdzielonej grafy należą do gospodarza, podobnie jak skrypty: gość nie może ich otwierać, podglądać, wypiekać, zmieniać im nazw ani ich usuwać; informuje go o tym jego panel Grafy.
