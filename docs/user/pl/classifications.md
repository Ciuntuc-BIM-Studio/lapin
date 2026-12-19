---
title: Klasyfikacje i parametry
order: 91
summary: Kody Uniclass, OmniClass, CCI lub własne kody biura na elementach i typach, uwagi kluczowe (keynotes), parametry definiowane raz dla całego projektu oraz sposób, w jaki trafiają do IFC i na etykiety.
---

Klasyfikacja nadaje każdemu elementowi kod z systemu używanego przez twoje biuro lub kraj: Uniclass `Ss_25_10`, numer OmniClass, kod CCI albo własny kod opisowy. **Zarządzaj → Ustawienia projektu… → Klasyfikacje…** przechowuje systemy klasyfikacji oraz parametry współdzielone projektu.

![Zarządzaj → Ustawienia projektu… → Klasyfikacje](shots/classifications-dialog.webp)

> Lapin nie dostarcza **żadnego systemu klasyfikacji**: ich licencje należą do ciebie. Wczytujesz system z posiadanej tabeli albo tworzysz własny.

## Systemy

Karta **Systemy** wymienia klasyfikacje projektu, każdą wraz z liczbą jej pozycji oraz tym, ile elementów i typów z niej korzysta.

1. **Nowy** tworzy pusty system. Nazwij go i uzupełnij jego **Źródło** (czyje jest: wydawca, biuro) oraz **Wydanie**.
2. **Importuj pozycje z tabeli…** wczytuje plik CSV lub Excel albo wklejone komórki: kod, tytuł i kod pozycji nadrzędnej. Zobacz *Importuj tabelę…*, jak dopasowywać kolumny, oglądać podgląd i importować.
3. Drzewo pokazuje pozycje; **Znajdź kod lub tytuł** je przeszukuje.
4. **Klasyfikuj elementy z tabeli…** nadaje kody wielu elementom naraz: tabela elementów (według GlobalId, oznaczenia lub nazwy) oraz ich kodów w tym systemie.
5. **Eksportuj CSV…** zapisuje system z powrotem jako plik CSV, który Lapin ponownie odczyta. **Usuń** usuwa system wraz z jego kodami (pyta o potwierdzenie, podając, ile elementów i typów straci swoje kody).

## Kody na elementach i typach

Zaznacz element: **Właściwości → Klasyfikacja** zawiera przycisk **Klasyfikuj…**. Wybierz system, wyszukaj kod w jego drzewie i kliknij go. Każdy system ma jeden kod na elemencie; przycisk **×** obok niego zdejmuje kod. Kilka zaznaczonych elementów tego samego rodzaju przyjmuje go jednocześnie.

Kod typu należy do typu: elementy tego typu przenoszą go, chyba że mają własny kod.

![Grupa Klasyfikacja we Właściwościach](shots/classification-properties.webp)

### Kody opisowe (keynotes)

System nie musi pochodzić od wydawcy. Gdy wyszukujesz kod, którego w systemie brakuje, **Użyj „…” jako nowego kodu** dodaje go do systemu jako własną pozycję, z tytułem wpisanym po kodzie (`K12 Spoina ogniochronna`). Kody opisowe biura rosną w miarę ich używania.

## Na etykietach

Etykieta, zestawienie lub tekst odczytuje kod: `{classification.code}` i `{classification.title}` wypisują pierwszy kod, jaki ma element, a `{classification.Uniclass}` kod z systemu o tej nazwie.

## IFC

Klasyfikacje wychodzą do IFC tak, jak przechowuje je sam standard IFC: każdy system jako `IfcClassification`, każdy kod jako `IfcClassificationReference` powiązany z elementami i typami, które go noszą (z zagnieżdżonymi odniesieniami nadrzędnymi). Gdy Lapin otwiera plik IFC z nimi, każda klasyfikacja staje się systemem w projekcie, a każde odniesienie jedną z jego pozycji, przypisaną do powiązanych elementów i typów. Model Lapin zachowuje swoje kody przez IFC i z powrotem.

## Parametry współdzielone

Karta **Parametry współdzielone** przechowuje definicje parametrów projektu, dzięki czemu parametr oznacza wszędzie to samo: etykiety, zestawienia i typy odnajdują go po nazwie.

Definicja ma **Nazwę**, **Rodzaj** (tekst, liczba, długość, powierzchnia, kąt, wartość logiczna lub wybór), **Zestaw właściwości**, do którego trafia w IFC (puste: `Lapin_Parameters`; własny zestaw nigdy nie zaczyna się od `Pset_`, który IFC rezerwuje dla siebie), **Wybory** dla parametru wyboru (rozdzielone przecinkami) oraz **Opis**. **Nowy** otwiera formularz, **Dodaj** lub **Zapisz** go zachowuje, a kliknięcie nazwy go edytuje. Usunięcie definicji pozostawia parametry już istniejące na elementach bez zmian.

Parametr dodany we Właściwościach o nazwie definicji przyjmuje jej rodzaj i jej zestaw. **Eksportuj .lapinparams…** i **Importuj .lapinparams…** przenoszą definicje do innego projektu.

![Parametry współdzielone](shots/classifications-params.webp)
