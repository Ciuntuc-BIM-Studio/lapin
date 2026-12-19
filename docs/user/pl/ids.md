---
title: Sprawdzenia IDS
order: 127
summary: Sprawdzaj model względem pliku IDS (buildingSMART IDS 1.0) — wymagań informacyjnych przekazywanych przez klienta lub BIM managera; zobacz, co nie przechodzi i gdzie, zamieniaj błędy na uwagi, eksportuj raport i uruchamiaj sprawdzenia przed wysłaniem wydania na serwer CDE.
---

**IDS** (Information Delivery Specification) to niewielki plik `.ids`, który określa, co musi zawierać model: jakie klasy i typy, jakie atrybuty, zestawy właściwości i ich wartości, klasyfikacje, materiały oraz co jest częścią czego. Klienci i BIM managerowie tworzą je w dowolnym edytorze IDS; Lapin odczytuje standard buildingSMART IDS 1.0 i sprawdza względem niego model.

Lapin sprawdza model **tak, jak zapisuje go eksport IFC** — czyli to, co inny program znajdzie w dostarczonym przez Ciebie pliku IFC. Zapytania mogą dotyczyć własnych zestawów właściwości programu Lapin (`Lapin_Intent`, `Lapin_Parameters`, Twoich własnych zestawów), typów, układów warstw i ich materiałów, przypisanych klasyfikacji oraz kondygnacji.

## Dodawanie pliku IDS

Otwórz **Zarządzaj → IDS…** i kliknij **Dodaj plik IDS…**. Plik jest przechowywany w projekcie, dzięki czemu podróżuje razem z plikiem `.lapin` oraz z zapisami na serwerze CDE. Ponowne dodanie pliku o tej samej nazwie (nowszej wersji) zastępuje go; przycisk kosza go usuwa. Każdy z tych kroków można cofnąć.

Plik niezgodny z IDS 1.0 zostaje odrzucony z podaniem każdego problemu i numeru wiersza: nieznanej wersji IFC, właściwości z wartością bez typu danych, opcjonalnego wymagania bez niczego do sprawdzenia, wartości niebędącej liczbą tam, gdzie wymagana jest liczba, albo niepoprawnego wzorca.

## Uruchamianie sprawdzenia

Kliknij **Uruchom sprawdzenie**. Każda specyfikacja z każdego pliku pokazuje:

- **Zaliczone**, **Niezaliczone** lub **Pominięte** (napisane dla innej wersji IFC niż wersja modelu);
- do ilu elementów ma zastosowanie i ile z nich spełnia wymagania. Specyfikacja *wymagana* nie przechodzi, gdy w modelu nie ma ani jednego elementu, do którego się stosuje; specyfikacja *zabroniona* nie przechodzi, gdy istnieje choć jeden taki element.

![IDS: specyfikacje z wynikami oraz jedna otwarta, która nie przeszła](shots/ids-results.webp)

Kliknij specyfikację, aby ją otworzyć: jej opis, instrukcje, wymagania oraz każde naruszenie wraz z elementem, tym, co ma, i tym, co jest wymagane (na przykład *brak Office_Data.Code — Office_Data.Code*). Kliknij naruszenie, aby zaznaczyć element i zobaczyć go w 3D; **Zaznacz niespełniające elementy** zaznacza je wszystkie. Duży model wyświetla pierwsze naruszenia; **Więcej** wczytuje pozostałe.

Sprawdzenie odczytuje wartości zgodnie z zasadami IDS: teksty dokładnie, liczby w metrach, metrach kwadratowych i metrach sześciennych niezależnie od jednostek modelu (z dokładnością do jednej milionowej), a **true** i **false** dla wartości tak i nie. Sprawdzenie niczego w modelu nie zmienia.

## Uwagi i raport

**Utwórz uwagi** tworzy po jednej uwadze (temat BCF) dla każdej specyfikacji, która nie przeszła, z zaznaczonymi niespełniającymi elementami i listą naruszeń w opisie, w jednym kroku cofania. Ponowne uruchomienie sprawdzenia i ponowne utworzenie uwag aktualizuje te same uwagi zamiast dodawać nowe. W projekcie przechowywanym na serwerze CDE uwagi trafiają na serwer przez **Synchronizuj uwagi** — od razu, gdy jesteś zalogowany.

**Raport (XLSX)** zapisuje skoroszyt: podsumowanie, każdą specyfikację oraz każde naruszenie wraz z jego GlobalId.

## Przed wysłaniem wydania na serwer CDE

Gdy projekt zawiera pliki IDS, **Zarządzaj → Wydaj… → Na serwerze CDE** uruchamia je przed **Prześlij do zatwierdzenia** i wyświetla to, co nie przechodzi. Gdy włączone jest ustawienie projektu (**Niezaliczona specyfikacja zatrzymuje przesłanie** w Zarządzaj → IDS…), przesłanie czeka, aż błędy zostaną poprawione albo aż zaznaczysz **Prześlij mimo błędów IDS** i wpiszesz uzasadnienie: notatka trafia razem ze zgłoszeniem, dzięki czemu osoba zatwierdzająca może ją przeczytać. To samo dotyczy **Utwórz znacznik wydania teraz**. **Uruchom przed Prześlij do zatwierdzenia** wyłącza to sprawdzenie dla projektu.

W **Plik → Współpraca → Współpraca… → Publikowanie** karta **IDS** jest tym samym panelem.

## Pliki IDS na serwerze CDE

Serwer CDE może przechowywać własne pliki IDS dla projektu i sprawdzać względem nich model każdego zgłoszenia, a zatwierdzenie uwzględnia te wyniki: zobacz [IDS na serwerze](cde-server.md#ids-on-the-server). **Sprawdź na serwerze** w Zarządzaj → Wydaj… → Na serwerze CDE uruchamia je na właśnie zapisanym commicie przed wysłaniem zgłoszenia. Pliki przechowywane w projekcie (w tym panelu) i te na serwerze są oddzielne i kopiowane między nimi tylko na Twoje żądanie: **Pobierz pliki IDS z serwera do tego projektu** (w tym panelu, dla edytorów i właścicieli, gdy serwer projektu udostępnia IDS) wyświetla pliki z serwera oznaczone jako **Nowy**, **Taki sam** lub **Zmieniony** (plik o tej samej nazwie tutaj, ale z inną zawartością); zaznacz wybrane i kliknij **Kopiuj zaznaczone pliki**. Zastąpienie zmienionego pliku wymaga potwierdzenia, a wszystkie trafiają do projektu w jednym kroku cofania. W drugą stronę właściciele używają **Wyślij pliki IDS tego projektu na serwer** w Publikowanie → IDS na serwerze.

## Czego nie sprawdza IDS 1.0

IDS 1.0 nie odczytuje geometrii, kolizji ani obliczeń: do tego służą [Wykrywanie kolizji](clash.md) oraz [sprawdzenia przed wydaniem](cde.md). Mapowanie klas wystąpień na typy z IFC2X3 nie jest stosowane (Lapin zapisuje IFC4).
