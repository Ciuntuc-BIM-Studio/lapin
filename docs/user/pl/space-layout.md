---
title: Układ przestrzenny
order: 46
summary: Naszkicuj pomieszczenia domu na osiach konstrukcji za pomocą cięć, bloków i pędzla, sprawdź je względem wymagań, wyrównaj do docelowych powierzchni, a potem w jednym kroku zbuduj ściany, stropy, pomieszczenia, drzwi, okna, schody i dach.
---

Układ przestrzenny to plan domu, zanim powstanie jakakolwiek ściana: osie konstrukcji, potrzebne pomieszczenia z ich docelowymi powierzchniami oraz obrys każdej kondygnacji pocięty na pomieszczenia. Rysujesz go zgrubnie, jak z klocków; Lapin odczytuje, co z czym sąsiaduje, sprawdza układ względem Twoich wymagań, na życzenie wyrównuje go i buduje. Układ jest zapisywany jako krótki tekst — ten sam w narzędziu rzutu i w komórce układu w notatniku — więc lokalny model AI może napisać dla Ciebie pierwszą wersję.

Działa w dwóch miejscach:

- **Architektura → Układ przestrzenny** (<kbd>SY</kbd>) na widoku rzutu, do rysowania myszą;
- **komórka układu** w notatniku Pythona, gdzie ten sam rysunek leży pod jej tekstem, obok obliczeń i kodu (zob. [Skrypty Pythona](python.md#space-layout-cells)).

## Rysowanie pomieszczeń

**Architektura → Układ przestrzenny** przygasza rzut i wstawia sterowanie układem w miejsce panelu Właściwości; **Gotowe** (lub <kbd>Esc</kbd>) zamyka tryb. **Nowy układ** startuje od trzech naw na dwie (osie A–D, 1–3), programu małego domu i parteru jako jednego pomieszczenia do pocięcia. Każdy gest jest jednym krokiem, który cofa **Cofnij**.

![Narzędzie układu przestrzennego: dwukondygnacyjny dom na osiach, program funkcjonalny i wymagania obok](shots/space-layout-tool.webp)

- **Cięcie**: narysuj linię przez pomieszczenie. Przyciąga się do najbliższej osi albo do modułu 10 cm i dzieli pomieszczenie; mniejsza część staje się pomieszczeniem wybranym w programie (wybierz *Kuchnia*, a potem odetnij ją od salonu) albo nowym pomieszczeniem.
- **Układaj**: przeciągnij linię między dwoma pomieszczeniami, aby ją przesunąć (jedno rośnie, drugie maleje i zatrzymuje się tam, gdzie zaczyna się trzecie); przeciągnij pomieszczenie na inne o zbliżonej wielkości, aby je zamienić miejscami; kliknij pomieszczenie, aby je zaznaczyć.
- **Maluj** i **Wymazywanie**: maluj kwadratami od 0,30 do 1,20 m, dodając je do zaznaczonego pomieszczenia lub usuwając ze wszystkich pomieszczeń — do kształtów L i T.
- **Wstaw**: kwadratowy przycisk przy pozycji programu wstawia jej blok, zwymiarowany do docelowej powierzchni, na wolne komórki w miejscu kliknięcia; jego boki przyciągają się do osi albo pobliskiej linii pomieszczenia. Tak wstawia się taras przy domu.
- **Zablokuj**: kłódka utrzymuje pomieszczenie tam, gdzie jest: żaden gest go nie przesunie, nie zrobi tego też Dopasuj.
- **Kondygnacje**: po karcie na kondygnację; **+ Kondygnacja** dodaje kolejną na górze ze schodami na swoim miejscu i resztą jako jednym pomieszczeniem do pocięcia. Kondygnacja poniżej widoczna jest jako przerywany duch, aby ustawiać łazienki i ściany jedna nad drugą. Schody są jednym blokiem przez wszystkie kondygnacje: przesunięte na jednej, przesuwają się na wszystkich.

![Piętro narysowane nad duchem parteru; taras jest przestrzenią zewnętrzną](shots/space-layout-storeys.webp)

## Linie i ich role

Linie między pomieszczeniami są liniami odniesienia ścian. Każdy odcinek linii ma rolę, którą budowanie zamienia w element:

| Rola | Rysowana | Staje się |
|---|---|---|
| Ściana powłoki | gruba, czarna | ścianą zewnętrzną, izolacją na zewnątrz |
| Konstrukcyjna | gruba, szara | wewnętrzną ścianą nośną |
| Działowa | cienka | ścianką działową |
| Otwarta | kropkowana | brakiem ściany: linią podziału pomieszczeń (kuchnia i salon) |
| Przeszklona | podwójna, niebieska | ścianą osłonową |
| Balustrada | z kreskami | balustradą |

Domyślnie obrys budynku (jego **sylwetka**) ma rolę ściany powłoki, linia na osi rolę konstrukcyjną, a pozostałe są działowe. **Linie** malują wyjątki: wybierz rolę, kliknij linię (z <kbd>Shift</kbd> całą granicę między dwoma pomieszczeniami); *Z kodu* przywraca jej wartość domyślną.

## Wymagania

Pod programem sekcja **Wymagania** wymienia warunki, jakie musi spełnić rzut — ✓ spełnione albo ✗ niespełnione wraz z powodem — po każdym geście. Najedź na któreś, aby podświetlić jego pomieszczenia na rysunku.

![Najechane wymaganie: łazienka na piętrze nad łazienką z prysznicem poniżej](shots/space-layout-checks.webp)

Lista zawiera wiersze `need` z tekstu układu (kuchnia otwarta na salon, sypialnia z drzwiami na hol, salon od południa, łazienka nad tą poniżej, minimalna szerokość, zakres powierzchni: zob. [Skrypty Pythona](python.md#requirements-what-the-layout-must-meet)), docelową powierzchnię każdego pomieszczenia (spełnioną z tolerancją 10 %, liczoną **netto**, wewnątrz ścian), schody w tym samym miejscu na każdej kondygnacji oraz — oznaczone jako *orientacyjne* — wymiary, których pomieszczenie nie osiąga według własnych zgrubnych minimów Lapin: są to wyłącznie ostrzeżenia, nigdy norma. Gdy układ ma wiersze `brief` (zapisuje je prompt notatnika: zob. [niżej](#sprawdzony-brief)), lista zaczyna się od sprawdzeń briefu, oznaczonych jako *brief*.

## Dopasuj

**Dopasuj** wyrównuje zgrubny rysunek. Przesuwa linie w stronę docelowej powierzchni netto każdego pomieszczenia, zachowując sąsiedztwa: ściany na osiach zostają na swoich osiach, pozostałe linie trafiają na kroki co 10 cm, pomieszczenia zachowują rozsądną minimalną szerokość i proporcje oraz szerokość drzwi na ścianie z holem, a zablokowane pomieszczenia nie ruszają się z miejsca. Propozycja rysowana jest przerywaną pomarańczową linią nad Twoim układem — z grubszymi liniami, które się przesuwają — wraz z informacją, czego nie dało się spełnić i dlaczego. **Przyjmij** zapisuje ją w układzie; **Odrzuć** zostawia układ bez zmian.

Dopasuj dąży też do spełnienia **wymagań**, które da się osiągnąć przesuwaniem linii: 0,90 m na drzwi między dwoma pomieszczeniami (`need wc door hall`), minimalna szerokość (odczytywana na każdej części pomieszczenia w kształcie litery L, więc wąskie ramię też jest poszerzane), zakres powierzchni, proporcje, wspólny bok utrzymany wystarczająco długi do wykorzystania, bok na fasadzie, pomieszczenie utrzymane nad tym poniżej; a także docelowa powierzchnia każdego pomieszczenia z tolerancją 10 % oraz orientacyjne minima Lapin. Pod propozycją podaje, ile wymagań nie jest spełnionych w rysunku i w propozycji, które naprawia, a dla każdego, którego nie może spełnić — dlaczego: **Wymaga innego podziału** (dwa pomieszczenia, które nie powinny się stykać albo powinny, a się nie stykają, pomieszczenie bez boku na żądanej fasadzie: przesuwanie linii zachowuje sąsiedztwa, więc przetnij ponownie albo przesuń blok), **Wymaga innej roli na boku** (nadaje ją wiersz `edge`) albo **Wstrzymane przez pozostałe wymagania**. Wymaganie spełnione na rysunku nigdy nie zostaje złamane przez propozycję.

![Propozycja Dopasuj nad parterem: linia między kuchnią a salonem przesunięta w stronę ich celów](shots/space-layout-adjust.webp)

## Buduj

**Buduj** tworzy dom w jednym kroku cofania:

- ściany według roli, z osią na liniach układu, a ścianami zewnętrznymi skierowanymi na zewnątrz;
- strop na każdej kondygnacji na obrysie powłoki, z otworem na schody;
- pomieszczenia w ich ścianach, z nazwami i funkcjami;
- schody w ich bloku, ze swojej kondygnacji na następną: proste w długim, wąskim bloku, w przeciwnym razie dwubiegowe łamane;
- drzwi i okna według funkcji każdego pomieszczenia, tak jak [własne drzwi i okna pomieszczenia](rooms.md#doors-and-windows-from-the-room): sypialnia dostaje drzwi na hol i okna na ścianach zewnętrznych aż do jednej ósmej swojej podłogi, salon okna na swoich fasadach, łazienka wąskie drzwi i małe wysokie okno, a hol drzwi wejściowe;
- przestrzenie zewnętrzne (taras, loggia, balkon, ganek) jako [przestrzenie zewnętrzne](rooms.md#outdoor-spaces), z własną posadzką oraz attyką lub balustradą na otwartych bokach;
- dach, wybrany obok przycisku Buduj (*Bez dachu*, kopertowy, dwuspadowy, jednospadowy lub płaski), na obrysie najwyższej kondygnacji.

![Zbudowany dom: ściany, stropy, pomieszczenia, drzwi, okna, schody i taras](shots/space-layout-built.webp)

Zmień układ i naciśnij **Buduj** ponownie: dom zostanie przebudowany, a jego elementy zachowają swoje identyfikatory, więc zestawienia, etykiety i łącza do nich pozostają nienaruszone. Drzwi przesunięte lub odwrócone ręcznie zostają tam, gdzie je postawiłeś.

![Ten sam dom w 3D, pod dachem kopertowym](shots/space-layout-3d.webp)

Udziały, wysokości i układy warstw używane przy budowaniu są orientacyjne: sprawdź je względem własnej normy. Z notatnika budowanie pobiera reguły (typy i grubości ścian, które pomieszczenie dostaje jakie drzwi lub okno, stronę wejścia, kształt schodów, attykę i spadek tarasu, nachylenie i okap dachu): zob. [Skrypty Pythona](python.md#space-layout-cells).

## W notatniku: od briefu do domu

Przykładowy notatnik `python/examples/house_p1e.py` przechodzi całą drogę dla parteru, piętra i dachu (P+1E):

1. komórka **obliczeniowa** z rozpiętościami osi, wysokością kondygnacji i grubościami ścian;
2. komórka **promptu** z briefem; **Generuj** prosi lokalny model Ollama o komórkę układu i komórkę, która go buduje (`gemma4:12b` dawał w naszych próbach najlepsze układy);
3. komórka **układu**: program, wymagania i drzewo cięć każdej kondygnacji, narysowane pod nią za pomocą tych samych narzędzi co w narzędziu rzutu;
4. **Dopasuj**, w komórce lub w kodzie;
5. **budowanie** wraz z jego regułami;
6. komórka **wyniku** z powierzchniami netto zestawionymi z docelowymi, przeszkleniem każdego pomieszczenia oraz wymaganiami, zachowana w projekcie.

### Sprawdzony brief

Mały lokalny model potrafi napisać układ, który brzmi dobrze, a mimo to ignoruje brief: sypialnie na dole, brak schodów, pomieszczenie wzięte z własnego przykładu Lapin. Dlatego zanim napisze układ, model streszcza brief w kilku wierszach `brief`, po jednym na kondygnację, a Lapin sprawdza względem nich układ:

```
brief P: living, kitchen, bath, hall, stair
brief E: 2 bedroom, bath, hall, stair, terrace
```

Pozycja to liczność (gdy jest większa niż jeden), funkcja pomieszczenia (living, kitchen, dining, bedroom, bath, wc, hall, storage, office, technical, stair, terrace…) oraz — gdy brief ją podaje — powierzchnia w m². Tam, gdzie brief wyraźnie podaje liczbę (P+1E, dom parterowy, trzy sypialnie, *trei dormitoare*), Lapin koryguje nią streszczenie i dodaje schody oraz hol do każdej kondygnacji domu wielokondygnacyjnego. Wiersze trafiają na górę komórki układu, gdzie czytasz je i edytujesz jak każdy inny wiersz.

Lista wymagań zaczyna się wtedy od sprawdzeń briefu, oznaczonych jako *brief*: kondygnacje, każde pomieszczenie wymagane przez brief na jego kondygnacji (oraz jego powierzchnia netto z tolerancją 15 %, gdy brief ją podaje), nic na kondygnacji, czego brief nie wymagał (poza holami), oraz schody na każdej kondygnacji. Najedź na któreś, aby podświetlić pomieszczenia, których dotyczy. Gdy układ modelu je pomija, Lapin pyta go jeszcze raz, mówiąc mu, o co prosił brief i co jest w układzie („the brief asks for 2 bedroom on E; the layout has none there; on P: bed1, bed2”), i zachowuje odpowiedź z mniejszą liczbą braków. Małe modele wciąż część pomijają: popraw drzewa cięć ręcznie albo dopisz poniżej prompt proszący o poprawienie niespełnionych sprawdzeń.

![Komórka układu z przykładu: parter narysowany pod jego tekstem, wymagania spełnione](shots/space-layout-cell.webp)

Zmień oś lub grubość w obliczeniach, kliknij **Uruchom wszystko**, a dom podąży za zmianą, zachowując swoje identyfikatory.

![Komórka wyniku: powierzchnie netto zestawione z celami, przeszklenia, wymagania](shots/space-layout-result.webp)
