---
title: Analizy światła dziennego
order: 58.5
summary: Godziny nasłonecznienia, współczynnik światła dziennego i natężenie oświetlenia w pomieszczeniach oraz na wybranych powierzchniach, wyliczane przez silnik Lapin, rysowane na rzutach i arkuszach, wyświetlane w 3D, zestawiane według pomieszczeń i eksportowane do CSV. Wartości orientacyjne do celów projektowych.
---

**Widok → Analizy światła dziennego** wylicza, ile słońca i światła dziennego dociera do Twoich pomieszczeń. Analiza nakłada siatkę komórek na płaszczyznę roboczą każdego pomieszczenia (domyślnie 0,70 m nad podłogą) oraz na wskazane przez Ciebie powierzchnie elementów (teren, elewację, dach), a następnie wysyła z każdej komórki promienie w kierunku modelu: ścian, stropów, dachów, ram okiennych, sąsiednich budynków i terenu. Szkło przepuszcza światło zgodnie ze swoją przepuszczalnością światła widzialnego.

Podane wartości są **orientacyjnymi wartościami projektowymi**, przydatnymi do wczesnego porównywania wariantów: uwzględniają geometryczne niebo i słońce, jedno odbicie na zewnątrz oraz średnie odbicie wewnątrz każdego pomieszczenia. Nie są to symulacje do celów certyfikacji lub sprawdzenia zgodności (szczegółowe modelowanie światła zapewniają narzędzia takie jak Radiance i podobne).

![Analiza współczynnika światła dziennego i jej pomieszczenia](shots/daylight-dialog.webp)

## Tworzenie analizy

Wybierz ustawienie wstępne w **Nowe badanie…**; każde z nich wypełnia to, co ma być liczone, dzień oraz wartość docelową — wszystko możesz później zmienić:

- **Rozporządzenie MS 119/2014, art. 3**: co najmniej 1½ godziny słońca w pomieszczeniach mieszkalnych w dniu przesilenia zimowego;
- **SR EN 17037, nasłonecznienie (minimum)**: 1,5 godziny w wybranym dniu między 1 lutego a 21 marca;
- **Współczynnik światła dziennego 2 %** na połowie powierzchni każdego pomieszczenia;
- **SR EN 17037, natężenie oświetlenia (minimum)**: 300 lx na połowie powierzchni pomieszczenia przez połowę godzin dziennych, w bezchmurny dzień.

Wartości te są punktami wyjścia ustawień wstępnych i mają charakter orientacyjny: sprawdzenie przepisów obowiązujących dla Twojego projektu oraz dokładnej metody pomiaru i ustawienie ich należy do Ciebie.

Następnie wybierz:

- **Oblicza**: **Godziny nasłonecznienia** (godziny bezpośredniego nasłonecznienia), **Współczynnik światła dziennego** (% światła zewnętrznego przy zachmurzonym niebie) lub **Natężenie oświetlenia** (luksy przy bezchmurnym niebie ze słońcem).
- **Pomieszczenia**: wszystkie pomieszczenia w projekcie, wszystkie pomieszczenia danej kondygnacji albo wybrane pomieszczenia. **Powierzchnie z → Użyj zaznaczenia** dodaje powierzchnie zaznaczonych elementów (skierowane w górę lub na boki; powierzchnie skierowane w dół są pomijane).
- **Dzień** oraz **Godziny** (dla godzin nasłonecznienia i natężenia oświetlenia), z krokiem co 5, 10 lub 15 minut; każda próbka przypada na środek swojego kroku. Godziny nasłonecznienia mogą także obejmować zakres dni (**do**, **co** n dni): każda komórka pokazuje wtedy średnią liczbę godzin dziennie.
- **Siatka**: 100, 250, 500 lub 1000 mm. Siatka zaczyna się w początku układu projektu, dzięki czemu siatki sąsiednich pomieszczeń pokrywają się ze sobą. Analiza mieści najwyżej 80 000 komórek.
- **Szkło zasłania słońce** (godziny nasłonecznienia): domyślnie wyłączone, aby słońce docierało do pomieszczenia przez okna.
- **Promienie** na komórkę (128, 256 lub 512) oraz **Współczynniki odbicia** pomieszczenia (domyślnie sufit 0,7, ściany 0,5, podłoga 0,2) dla współczynnika światła dziennego i natężenia oświetlenia.
- **Wartość docelowa**: komórka spełnia warunek, gdy osiąga zadaną wartość (komórka natężenia oświetlenia — przez wskazany przez Ciebie ułamek godzin dziennych); pomieszczenie spełnia warunek, gdy spełnia go wskazany przez Ciebie udział jego powierzchni (0: dowolne miejsce w pomieszczeniu).

Położenie słońca wynika z ustawień projektu: **Zarządzaj → Lokalizacja** określa miejscowość, a strefa czasowa i czas letni wynikają z niej (bez wybranej miejscowości: Bukareszt).

## Uruchamianie analizy

**Uruchom** oblicza analizę. Duża analiza chwilę trwa: wyświetlany jest postęp, a **Anuluj** zatrzymuje obliczenia bez wprowadzania zmian. Wyniki pozostają w projekcie; nic nie przelicza się ponownie samoistnie. Gdy zmieni się model lub parametry analizy, okno dialogowe informuje, że wyniki są **nieaktualne**: uruchom analizę ponownie.

Dla każdego pomieszczenia tabela podaje **średnią**, **minimum** i **maksimum**, **równomierność** (minimum ÷ średnia), udział powierzchni osiągającej wartość docelową oraz informację, czy pomieszczenie spełnia warunek. W analizie współczynnika światła dziennego lub natężenia oświetlenia każde pomieszczenie pokazuje także powierzchnię przeszkleń (W), przepuszczalność szkła (τ), średni współczynnik odbicia (R) oraz składową odbitą wewnętrznie (IRC).

**Pokaż w 3D** koloruje komórki w widoku 3D i wyświetla legendę w rogu widoku: dziesięć kolorów skali Ladybug od niebieskiego do czerwonego (godziny nasłonecznienia 0–7 h, współczynnik światła dziennego 0–5 %, natężenie oświetlenia 0–2000 lx) albo zielony i czerwony, gdy analiza ma zadaną wartość docelową.

![Współczynnik światła dziennego w 3D, z ukrytym dachem](shots/daylight-3d.webp)

## Na rzutach, arkuszach i w zestawieniach

Analiza jest rysowana na rzutach kondygnacji swoich pomieszczeń, na podłodze każdego pomieszczenia, wraz z legendą i średnią wartością obok pomieszczenia; ponieważ rysuje ją silnik, rzut umieszczony na arkuszu również ją drukuje, w tym do pliku PDF. Odznacz **Mapa na rzutach pomieszczeń**, aby nie wyświetlać analizy na rzutach; rzuty pokazują ostatnio uruchomioną analizę.

![Godziny nasłonecznienia w dniu przesilenia zimowego, na rzucie](shots/daylight-plan.webp)

Zestawienie **Światło dzienne według pomieszczeń** wymienia każde pomieszczenie z ostatnio uruchomionej analizy (lub z analizy wskazanej w zestawieniu): te same dane co w oknie dialogowym. **CSV** zapisuje każdą komórkę: jej numer, pomieszczenie lub element, współrzędne, normalną, wartość oraz, przy zadanej wartości docelowej, czy spełnia warunek.

## Jak to jest obliczane

- **Godziny nasłonecznienia**: dla każdej próbki czasu jeden promień z komórki w stronę słońca (do 1500 m), zliczany wtedy, gdy słońce znajduje się nad horyzontem, nie ślizga się po płaszczyźnie komórki i nie jest zasłonięte.
- **Współczynnik światła dziennego**: promienie komórki rozchodzą się po jej półkuli nieba (ważone cosinusem) przy standardowym zachmurzonym niebie CIE, którego luminancja rośnie od horyzontu ku zenitowi zgodnie ze wzorem (1 + 2 sin α) / 3. Promień docierający do nieba dodaje jasność swojego fragmentu; promień trafiający w grunt poniżej horyzontu dodaje światło odbite od gruntu (współczynnik odbicia 0,2); promień napotykający powierzchnię zewnętrzną dodaje jej światło (współczynnik odbicia 0,2). Szkło na drodze mnoży wartość przez swoją przepuszczalność światła widzialnego. Promienie kończące się wewnątrz własnego pomieszczenia komórki są ujęte w **składowej odbitej wewnętrznie** obliczanej dla całego pomieszczenia według wzoru split-flux BRE: IRC = τ W / (A (1 − R)) × (39 Rfw + 5 Rcw), gdzie W to powierzchnia przeszkleń, A to wszystkie powierzchnie pomieszczenia, R ich średni współczynnik odbicia, Rfw współczynnik odbicia podłogi i dolnej połowy ścian, Rcw sufitu i górnej połowy ścian, a τ przepuszczalność przeszklenia.
- **Natężenie oświetlenia**: te same promienie przy bezchmurnym niebie CIE dla każdej próbki czasu, przeskalowane do światła rozproszonego bezchmurnego nieba, powiększone o bezpośrednie światło słoneczne przez szkło oraz światło słoneczne odbite od podłogi pomieszczenia (według tej samej reguły split-flux). Wartość komórki jest jej średnią z godzin dziennych.

**Przepuszczalność światła widzialnego** materiału to parametr własny jego szkła: w **Materiałach** wpisz **Współczynnik przepuszczania światła (VLT)** na podstawie danych producenta. Bez niej Lapin przyjmuje wartość z wyglądu materiału (szkło bezbarwne: 0,70).
