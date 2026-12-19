---
title: Importuj tabele
order: 111
summary: Wczytuj obciążenia, przypadki obciążenia, wartości właściwości i kody klasyfikacji z arkusza kalkulacyjnego albo ze wklejonych komórek — z automatycznym rozpoznawaniem kolumn, odczytem jednostek, podglądem wiersz po wierszu i cofaniem jednym krokiem.
---

Arkusz kalkulacyjny to często miejsce, w którym dane już są: obciążenia z obliczeń konstruktora, klasy odporności ogniowej z zestawienia drzwi, system klasyfikacji. **Zarządzaj → Dokumenty → Importuj tabelę…** wczytuje plik CSV lub Excel (albo komórki skopiowane z arkusza kalkulacyjnego) do tego, co przechowuje Lapin: obciążeń, przypadków obciążenia, parametrów na elementach, pozycji i kodów klasyfikacji. Nic się nie zmienia, dopóki nie naciśniesz **Importuj**, a cały import jest jednym krokiem cofania.

![Karta Zarządzaj z narzędziami Importuj tabelę… i Importuj wartości właściwości… w grupie Dokumenty](shots/tables-ribbon.webp)

To samo okno dialogowe otwiera się od razu na właściwej tabeli z miejsca, do którego należą dane:

- **Importuj wartości właściwości…**, obok **Importuj tabelę…** oraz w **Zestawienia…** u dołu okna.
- **Importuj dane materiałów…**, obok nich oraz **Importuj dane…** w **Zarządzaj → Materiały** ([Materiały](materials.md)).
- **Importuj obciążenia…** i **Importuj przypadki obciążeń…** w grupie **Obciążenia** na karcie **Konstrukcja** oraz w oknie **Obciążenia** ([Obciążenia](loads.md)).
- **Importuj pozycje z tabeli…** i **Klasyfikuj elementy z tabeli…** w **Zarządzaj → Ustawienia projektu… → Klasyfikacje…**, dla wybranego tam systemu klasyfikacji.

## Kroki

1. **Tabela** określa, czym jest plik. Wybierz ją, chyba że narzędzie, z którego przyszedłeś, już ją wybrało. **Pobierz szablon** zapisuje plik CSV z kolumnami tej tabeli i kilkoma przykładowymi wierszami do wypełnienia i zaimportowania.
2. **Wybierz plik CSV lub Excel…**, albo wklej komórki skopiowane z arkusza kalkulacyjnego, najpierw z nagłówkami, w pole **Lub wklej** i naciśnij **Użyj wklejonych komórek**. Średniki i przecinki dziesiętne Excela również są odczytywane; liczba może mieć pogrupowane tysiące.
3. Pokazywane są pierwsze wiersze pliku. **Wiersz nagłówków** określa, który wiersz zawiera nagłówki, gdy plik zaczyna się od tytułu lub pustych wierszy.
4. Lapin **zgaduje znaczenie każdej kolumny** na podstawie jej nagłówka — po angielsku, rumuńsku, niemiecku, francusku i w innych językach (*Value*, *Valoare*, *Wert*, *Q*, *Load case*, *Caz*…). Pod każdym nagłówkiem jest lista: zmień to, co jest błędne, albo wybierz **(pomiń)** dla kolumny, której nie potrzebujesz. Kolumna może mieć przypisane tylko jedno znaczenie, więc wybranie go dla innej kolumny zabiera je pierwszej. Wymagana kolumna jest oznaczona gwiazdką, a **Pozostałe do przypisania** wymienia te, których jeszcze żadna kolumna nie ma.
5. Tam, gdzie kolumna niesie liczbę, druga lista określa jej **jednostkę**. Zostaw ją na **(jednostka z nagłówka lub wiersza)**, a Lapin odczyta jednostkę tam, gdzie plik ją zapisuje: w samej komórce (*4.5 kN/m*, *250 mm*), w kolumnie **Unit** w każdym wierszu (*kN/m*, *kPa*) albo w nagłówku (*Width (cm)*). Jednostka wpisana w komórce ma pierwszeństwo przed **Unit** w wierszu i w nagłówku. Długości mogą być w m, cm, mm, ft lub in; siły w kN, N, daN, kgf, tf lub kip, na metr albo na metr kwadratowy (kN/m², kPa, psf…).
6. O to, czego brakuje w pliku, a czego wymaga tabela, okno pyta osobno: o **Kondygnacja dla każdego wiersza**, gdy obciążenia nie mają kolumny kondygnacji.
7. **Podgląd** zlicza wiersze gotowe oraz te **z błędami** i opisuje słowami każdy wiersz — *Obciążenie liniowe 4.5 kN/m … na kondygnacji Parter* — albo dlaczego nie da się go odczytać. Aktualizuje się po każdej zmianie kolumn.
8. **Importuj** wykonuje import. Wiersz z błędem zatrzymuje import, aby nic nie zostało wykonane połowicznie; zaznacz **Pomiń wiersze z błędami**, aby opuścić te wiersze i zaimportować pozostałe. Komunikat informuje, ile wierszy weszło, a ile pominięto.

![Wartości właściwości wklejone z arkusza kalkulacyjnego: rozpoznane kolumny, podgląd wiersz po wierszu, jeden wiersz z błędem](shots/tables-properties.webp)

Lapin zapamiętuje na tym komputerze, jak przypisałeś kolumny tabeli. Następna tabela o tych samych nagłówkach, w dowolnej kolejności, wchodzi z tym samym mapowaniem i jednostkami.

### Mapowania w pliku

**Eksportuj mapowanie…** zapisuje mapowanie jako plik `.lapinmapping`, a **Importuj mapowanie…** stosuje je do tabeli w oknie dialogowym. Dopasowuje po nagłówkach, a nie po numerze kolumny, więc plik kolegi o tych samych nagłówkach w innej kolejności mapuje się tak jak Twój, i mapowane są tylko odnalezione nagłówki. Plik `.lapinmapping` przechowuje też mapę warstw z **Konwertuj warstwy…** ([Rysowanie i wiersz poleceń](drafting.md)); mapowanie utworzone dla innej tabeli jest odrzucane z komunikatem mówiącym dlaczego.

## Tabele

### Obciążenia

Jeden wiersz to jedno obciążenie. **Value** to jedyna kolumna, która musi być obecna.

| Kolumna | Co zawiera |
| --- | --- |
| **Kind** | *area*, *line* lub *point*, w dowolnym języku. Pominięta — odczytywana jest ze współrzędnych: jeden punkt to obciążenie punktowe, dwa to obciążenie liniowe, obrys to obciążenie powierzchniowe. |
| **Przypadek obciążenia** | Przypadek po kodzie lub nazwie. Przypadek, którego projekt nie ma, tworzony jest raz dla całej tabeli jako stały, zmienny lub wyjątkowy według **Oddziaływanie przypadku** (zmienny, gdy brakuje kolumny). |
| **Storey** | Po nazwie. Bez tej kolumny podaje ją **Kondygnacja dla każdego wiersza**. |
| **x**, **y**, **x1**, **y1**, **x2**, **y2** | Położenie obciążenia punktowego albo dwa końce obciążenia liniowego, domyślnie w metrach. |
| **Punkty konturu** | Narożniki obciążenia powierzchniowego, zapisane jako *x y; x y; …* w jednej komórce. |
| **Value**, **Unit** | Wartość, z jednostką w komórce (*4.5 kN/m*), w nagłówku lub w kolumnie **Unit**. Wartość ujemna działa w przeciwną stronę. |
| **Kierunek** | Kierunek działania obciążenia: w dół (gdy puste), w górę, +x, −x, +y lub −y. |
| **Wysokość nad kondygnacją** | Wysokość obciążenia nad stropem. |

![Obciążenia z arkusza kalkulacyjnego: jednostka wpisana w każdym wierszu oraz obciążenie punktowe bez położenia pominięte](shots/tables-loads.webp)

### Przypadki obciążenia

Wymagany jest **Przypadek obciążenia** (jego kod lub nazwa). **Opis**, **Oddziaływanie** (permanent, variable lub extraordinary), **Source** (dead, completion, live, snow, wind, earthquake lub user) oraz **Kategoria użytkowania** są opcjonalne. Istniejący przypadek jest zmieniany; każdy inny zostaje utworzony.

### Wartości właściwości

Wypełnia lub zmienia parametry na elementach. Pierwsza kolumna, **Element**, znajduje je po ich **GlobalId**, **oznaczeniu** albo **nazwie** (każdy element o tej nazwie). Każda kolejna kolumna jest parametrem pobieranym według jej nagłówka: wybierz dla niej **Jako właściwość**. Nagłówek zapisany jako *Pset_WallCommon.FireRating* (zestaw, kropka, właściwość) umieszcza wartość w tym zestawie właściwości, a każdy inny nagłówek staje się Twoim własnym parametrem, którego rodzaj (tekst, liczba, tak lub nie) odczytywany jest z wartości. Kolumna przypisana do **Name** zmienia nazwy elementów. Wiersz, którego elementu nie ma w modelu, jest w podglądzie błędem.

Zaimportowane wartości są tymi, które pokazują [Właściwości](interface.md), a parametr z formułą jest z nich wyliczany ([Parametry wyliczane przez formuły](interface.md)).

### Dane materiałów

Wypełnia lub zmienia dane materiałów projektu, tak jak przechowuje je ich karta **Dane**. **Material** odnajduje każdy materiał po nazwie (z pominięciem wielkości liter i spacji), a **Id materiału** po jego identyfikatorze; **Opis** i **Category** należą do nich, a każda inna kolumna jest parametrem: *Set.Name* dla zestawu właściwości (*Pset_MaterialThermal.ThermalConductivity*), sam nagłówek dla własnego parametru materiału, z przeliczoną jednostką w nawiasach (*E (GPa)*). **Wiersze bez takiego materiału** decyduje, czy takie wiersze są pomijane, czy tworzą nowe materiały. Podgląd zlicza wiersze dopasowane, nowe i pominięte oraz informuje, dokąd trafia każda kolumna. **Eksportuj dane…** w **Zarządzaj → Materiały** zapisuje tę samą tabelę do wypełnienia ([Materiały](materials.md)).

### Pozycje i kody klasyfikacji

**Importuj pozycje z tabeli…** (w **Zarządzaj → Ustawienia projektu… → Klasyfikacje…**) wczytuje tabelę systemu: **Code** i **Title**, **Kod nadrzędny** do zbudowania drzewa oraz system **Classification**, gdy plik zawiera ich kilka. **Klasyfikuj elementy z tabeli…** przypisuje te kody do elementów: **Element** (GlobalId, oznaczenie lub nazwa; także nazwa typu), jego **Code** i **Classification**. Gdy brakuje tej kolumny, używany jest system wybrany w oknie dialogowym.

## Gdy czegoś nie da się odczytać

Podgląd mówi, dlaczego wiersz zawodzi (nieznana przez Lapin jednostka, liczba niebędąca liczbą, brakująca kondygnacja albo element). Popraw komórkę w pliku i wskaż go ponownie albo zmień jednostkę kolumny w oknie dialogowym; **Pomiń wiersze z błędami** importuje resztę. Jeśli nie udaje się odczytać całego pliku, okno dialogowe informuje o tym pod wyborem pliku.
