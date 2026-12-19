---
title: Rysunki warsztatowe
order: 105
summary: Utwórz własny arkusz elementu w jednym oknie dialogowym: jego widoki rysowane z jego własnych osi, z wymiarami gabarytowymi i danymi, zawsze na żywo.
---

<!-- video shop-drawings -->

## Czym jest rysunek warsztatowy

Rysunek warsztatowy to rysunek **jednego elementu**: pręta stalowego, części Studio, blachy. Ma własny arkusz z tabliczką rysunkową, zaznaczonymi przez ciebie widokami rysowanymi z **własnych osi** elementu (X wzdłuż części, Y w poprzek, Z w górę), a nie z osi projektu, z wymiarami gabarytowymi elementu oraz tabelą jego danych (nazwa, materiał, profil, ciężar itp.) nad tabliczką rysunkową.

Każdy widok jest brany w tym **jednym układzie**, więc widok z przodu, z góry, z boku i izometryczny zawsze się ze sobą zgadzają, niezależnie od tego, jak element jest obrócony w budynku. Osie mebla to te, z którymi został wstawiony: X wzdłuż niego, **przód** to strona widziana w widoku z przodu, Z w górę. Element bez własnych osi (zaimportowany) stoi pionowo, chyba że naprawdę jest pochylony, jak krokiew. Aby zamiast tego narysować go tak, jak widzi go rzut, wybierz **Osie → LUW projektu**.

Rysunek jest zawsze **na żywo**. Widoki są widokami modelu jak każde inne, więc gdy zmieniasz element, arkusz zmienia się razem z nim; nic nie jest kopią.

## Tworzenie rysunku

Zaznacz **jeden** element, następnie kliknij go prawym przyciskiem i wybierz **Utwórz rysunek…**, albo kliknij **Rysunek warsztatowy** na karcie **Opisz**. Jeśli nic nie jest zaznaczone albo zaznaczono więcej niż jeden element, Lapin prosi o wybranie jednego.

![Okno dialogowe Utwórz rysunek: część z polem wyboru na każdej ścianie, przekroje, ustawienia i arkusz na żywo](shots/shop-drawing-dialog.webp)

Po lewej znajduje się sam element, narysowany przez silnik w izometrii z jego osiami: **X** czerwona, **Y** zielona, **Z** niebieska. Każda z sześciu ścian ma pole wyboru: **Przód**, **Tył**, **Góra**, **Dół**, **Lewo** i **Prawo**. Zaznacz ścianę, aby umieścić widok z tej strony na arkuszu. Pole **Izometria** dodaje widok izometryczny.

Pod nim **Przekroje** to cięcia równoległe do ścian. Każda oś ma przycisk **Dodaj**, a każdy dodany przekrój ma suwak wzdłuż tej osi, od jednego końca części do drugiego, z położeniem w milimetrach od początku części. Dodaj ich tyle, ile potrzebujesz; krzyżyk na końcu wiersza usuwa przekrój.

Po prawej wybierasz, jak powstaje arkusz:

- **Reguła**: zestaw widoków, wymiarów i przekrojów, od którego zaczyna dany rodzaj elementu. Reguła jego rodzaju jest pierwsza; inna reguła ponownie wypełnia pola wyboru.
- **Skala**: **Auto** albo od 1:1 do 1:100.
- **Papier**: **Auto** albo od A4 do A0. Przy **Auto** Lapin dobiera najmniejszy format, na którym mieszczą się widoki.
- **Rzutowanie**: **ISO E (pierwszy kwadrant)** to sposób europejski: widok z góry jest rysowany **pod** widokiem z przodu, widok z lewej po jego prawej stronie. **Trzeci kwadrant** umieszcza każdy widok po tej stronie, z której jest widziany. Wyjściowym wyborem jest rzutowanie projektu.
- **Wymiary**: **Całość** podaje długość, szerokość i wysokość części na widokach; **Brak** je pomija.
- **Osie**: **Własne osie elementu** (zwykły sposób dla części) albo **LUW projektu**: X wzdłuż osi X LUW na rzucie, Z w górę, ramka wokół elementu w tych osiach. Bez ustawionego LUW są to osie samego rzutu.
- **Preferuj**: gdy nie da się zachować obu naraz — czy wygrywa wybrany papier, czy skala.

**Podgląd** pod ustawieniami to prawdziwy arkusz, składany przez silnik za każdym razem, gdy coś zmienisz. Pod nim odczytujesz przyjęty format papieru i skalę. Jeśli widoki się nie mieszczą, pojawia się ostrzeżenie: wybierz większy papier lub mniejszą skalę.

Ustawienia startują od reguły, więc najczęściej możesz od razu kliknąć **Utwórz**.

## Arkusz

**Utwórz** tworzy rysunek jako jeden krok i otwiera jego arkusz.

![Arkusz części: trzy widoki, wymiary gabarytowe i tabela danych nad tabliczką rysunkową](shots/shop-drawing-sheet.webp)

Widoki są zwykłymi widokami na zwykłym arkuszu: przesuwaj je, zmieniaj ich skalę, edytuj tabliczkę rysunkową. Widoki **pokazują tylko swój element**: reszta modelu nie jest rysowana za nim.

### Obracanie widoku

Widok części (nie izometryczny) można obrócić na papierze, na przykład aby ustawić długi pręt pionowo. Otwórz widok i kliknij strzałkę obrotu na jego pasku, albo kliknij widok prawym przyciskiem na arkuszu i wybierz **Obróć widok o 90° przeciwnie do ruchu wskazówek zegara**, **Obróć widok o 90° zgodnie z ruchem wskazówek zegara**, **Obróć widok o 180°** lub **Obróć widok o kąt…**; **Widok nieobrócony** przywraca go. Przy otwartym widoku polecenie **PLAN** również pyta o kąt. Widok obraca się na ekranie, na arkuszu, w PDF i w DXF, razem ze swoimi wymiarami, a arkusz układa się wokół niego na nowo. Obrót jest zachowywany przy aktualizacji rysunku.

### Znaczniki przekrojów

Przekroje tworzone przez rysunek są oznaczane tylko na widokach samego rysunku, nigdy na rzutach projektu. Aby pokazać któryś gdzie indziej, zaznacz go i ustaw **Znacznik pokazany w** na **wszystkie** w jego właściwościach.

## Pręty stalowe: otwory, podcięcia i cięte końce

Pręt stalowy (pręt albo belka lub słup stalowy) rysowany jest według reguły **Pręt stalowy**: jego widok z przodu i z góry, izometria oraz zwymiarowane **cechy**. Blacha stalowa rysowana jest według reguły **Blacha stalowa**: jej lico i krawędź.

- **Otwory** widziane na wprost wymiarowane są w rzędach: łańcuch od końca pręta przez pierwszy i ostatni otwór każdego rzędu do drugiego końca, rząd o równym rozstawie zapisany jako **4×80 = 320**; nad nim **rzędne** każdego otworu od początku pręta; po lewej położenie rzędów otworów w poprzek pręta; przy każdym rzędzie liczba i średnica (**5× Ø22**).
- **Podcięcie** (koniec wycięty na półce) dostaje swoją długość i głębokość, a **Przekroje przez podcięcia** dodaje przekrój przez środek każdego z nich.
- Koniec **ucięty ukośnie** pokazuje swój kąt na widoku, który go widzi: wokół boku z przodu, wokół pionu z góry.

Wybierz **Wymiary → Cechy (otwory, podcięcia)** dla dowolnego elementu; zwykłe **Całość** podaje tylko długość i wysokość. Otwory blachy i części Studio odnajdywane są z jej bryły.

Otwory wierci się w rzędzie poleceniem `steel.addHoles` (położenie wzdłuż, liczba, rozstaw, średnica, przez środnik lub półkę), z Pythona lub przez asystenta; otwory z pliku SDNF wchodzą razem ze swoimi prętami.

Wymiary wyliczane są przy każdym rysowaniu widoku, więc podążają za prętem: wywierć otwór gdzie indziej, wydłuż pręt, a arkusz to odzwierciedli. Przesunięty łańcuch wymiarowy pozostaje tam, gdzie go postawiłeś, gdy pręt się zmienia (`drawing.moveDimension`).

## Pozycje: jednakowe części

Jednakowe części mają wspólną **pozycję** (P12, C3, PL4…), a rysunek podaje, ile ich jest. Dwie części są jednakowe, gdy mają ten sam kształt w swoich własnych osiach z dokładnością do pół milimetra, ten sam materiał i to samo wykończenie, niezależnie od tego, jak leżą w budynku: kopia obrócona lub przesunięta albo pręt narysowany od drugiego końca to ta sama część. **Odbicie lustrzane** nią nie jest: dostaje własną pozycję.

**Opisz → Numeruj części** numeruje części stalowe projektu oraz każdą część, która ma rysunek warsztatowy; **Utwórz rysunek…** numeruje swoją część samodzielnie. Numer arkusza to pozycja, jego nazwa to rodzaj i pozycja części, a tabela danych pokazuje pozycję oraz **ilość**. Etykiety, zestawienia i filtry odczytują je jako pola `{mark}` i `{qty}`.

Pozycje po nadaniu nie przesuwają się, tak jak identyfikatory części:

- nowy rodzaj części przyjmuje kolejny numer swojego prefiksu (największe części najpierw);
- edytowana przez ciebie część zachowuje swoją pozycję, gdy była jedyną z tym numerem; gdy pozycję ma więcej części, edytowana dostaje nową pozycję, a pozostałe zachowują swoją;
- gdy arkusz części wyjdzie już w wydaniu, jej pozycja zostaje **zamrożona**: edytowana część dostaje nową pozycję;
- pozycja, której wszystkie części usunięto, pozostaje wolna aż do ponownego przenumerowania (polecenie `marks.renumber`, które może uruchomić tylko gospodarz sesji współdzielonej).

Projekt stalowy numerowany po raz pierwszy zachowuje pozycje, jakie pokazywało jego zestawienie prętów stalowych (C1, R1, P1…), z wyjątkiem sytuacji, gdy jedna pozycja obejmowała tam odbicia lustrzane: druga dostaje nowy numer.

To, która strona części jest jej przodem, wyznaczane jest z samej części; aby obrócić ją dla wszystkich części tej pozycji, użyj `marks.setFrame` (ćwierć obrotu wokół wysokości albo do góry nogami). Jest to zapisane przy pozycji, nigdy na elemencie, więc część z pliku IFC nigdy nie jest modyfikowana.

## Ponowne tworzenie

Otwórz **Utwórz rysunek…** na tym samym elemencie, a przycisk będzie miał nazwę **Aktualizuj**. Aktualizacja zachowuje arkusz i jego widoki oraz Twoje własne poprawki na nich (zmieniona nazwa widoku, linia lub opis narysowany na widoku, ukryte na nim elementy); widoki są układane na arkuszu od nowa. Jedno **Cofnij** usuwa cały rysunek: arkusz, jego widoki i sam rysunek.

> Rysunki zespołów wraz z ich listą części oraz rysunki wszystkich części projektu naraz pojawią się w późniejszej wersji.
