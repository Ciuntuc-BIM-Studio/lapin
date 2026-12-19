---
title: Polecenia i słowa wiersza poleceń
order: 81
summary: Jeden zestaw poleceń rysowania i modelowania, wpisywany nazwami z AutoCAD-a lub Rhino, uruchamiany z karty Rysunek lub Studio, taki sam w każdym widoku.
---

## Jeden zestaw poleceń

Rysowanie w Lapin to jeden zestaw poleceń — niezależnie od tego, czy rysujesz rzut, szkicujesz na ścianie w 3D, czy definiujesz część. **Rysunek** i **Studio** uruchamiają te same polecenia: **Linia** na karcie Rysunek, **Linia** na karcie Studio, <kbd>L</kbd>, **LINE** oraz **Line** z Rhino to jedno i to samo. Rysuj przyciskami albo wpisz słowo w wierszu poleceń i naciśnij <kbd>Enter</kbd>.

Nazwy z Rhino są **aliasami** obok nazw z AutoCAD-a: nigdy nie zastępują słowa, które już wpisujesz. <kbd>L</kbd> to nadal Linia, <kbd>A</kbd> to nadal Łuk, a słowa przypisane własnym poleceniom (**Plik → Preferencje → Skróty**) są zachowywane. Poniższa tabela wymienia każde polecenie wraz z jego słowami; wpisuj dowolne z nich, wielkimi lub małymi literami.

<!-- commands -->

**Wypchnij/Wciągnij** odpowiada na słowo **PushPull** (i na karcie Studio ma skrót <kbd>PU</kbd>). **Boolowskie** działają na zaznaczeniu: przy zaznaczonych bryłach Studio **BooleanUnion**, **BooleanDifference** i **BooleanIntersection** (lub **UNION**, **SUBTRACT**, **INTERSECT**) tworzą dynamiczną operację boolowską Studio z pierwszą bryłą jako docelową; przy zaznaczonych kształtach 2D w widoku sumują, odejmują i przecinają te kształty.

## Pomoc w wierszu poleceń

Wpisz **HELP** i naciśnij <kbd>Enter</kbd>: zapyta o polecenie, a ty wpisujesz jego słowo (dowolne z jego słów, także z Rhino, np. `Sweep1`) i naciskasz <kbd>Enter</kbd>. Następnie wypisuje słowa polecenia, gdzie działa i o co pyta, krok po kroku. <kbd>Enter</kbd> bez słowa wymienia wszystkie polecenia z ich słowami. `?loft` robi to od razu jednym wpisem. Te słowa są tymi samymi, które wiersz poleceń podpowiada w trakcie pisania: podpowiedź dla polecenia pokazuje inne jego słowa oraz klawisz jego przycisku.

![HELP Sweep1 w historii monitów: słowa polecenia, gdzie działa i o co pyta](shots/commands-help.webp)

## Karta Studio i karta Rysunek

Grupa **Szkic** na karcie **Studio** uruchamia powyższe polecenia:

- **Linia**, **Prostokąt**, **Okrąg**, **Odsunięcie** i **Polilinia**, **Łuk przez 3 punkty** oraz **Utnij**, **Wydłuż** i **Zaokrąglij** pod **Edycja szkicu**, w widoku przed tobą: na rzucie, przekroju lub elewacji są to polecenia z karty Rysunek rysujące w tym widoku; na płaszczyźnie roboczej w 3D rysują na niej.
- **Wprowadzanie bezpośrednie**, przycisk obok nich, przełącza między rysowaniem na sposób SketchUpa a rysowaniem jako polecenia CAD ([poniżej](#direct-input)). Gdy jest włączone w widoku 3D, przyciski Linia, Prostokąt, Okrąg i Odsunięcie rysują bezpośrednio na licu pod kursorem, jak w SketchUpie ([Szkicowanie w 3D](studio.md#sketching-in-3d)).
- Ich skróty klawiszowe, <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KA</kbd> i <kbd>KO</kbd>, pozostają bez zmian.

## Wprowadzanie bezpośrednie

**Wprowadzanie bezpośrednie** to przełącznik nad tymi samymi poleceniami, nie osobne narzędzia: **Studio → Szkic → Wprowadzanie bezpośrednie** oraz przycisk na etykiecie płaszczyzny roboczej i na etykiecie narzędzia rysującego w 3D. Zapamiętywane jest dla tego komputera: włączone dla widoku 3D i wyłączone dla widoków 2D, dopóki go nie zmienisz (widoczny przed tobą przełącznik dotyczy widoku, w którym jesteś).

- **Włączone w widoku 3D**: Linia, Prostokąt, Okrąg i Odsunięcie (z dowolnej karty, wpisane jako `L`, `REC`, `C`, `O` lub `LINE`, albo przez <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KO</kbd>) rysują w stylu SketchUpa: kursor wyczuwa punkty końcowe, środki, krawędzie oraz czerwoną, zieloną i niebieską oś leżące w płaszczyźnie (strzałki blokują wybraną oś), a wartość wpisuje się bez klikania żadnego pola. Zamknięty kształt od razu dostaje strzałkę wypychania/wciągania. Nad płaskim licem płaszczyzną jest to lico; przy wskazanej płaszczyźnie jako płaszczyźnie roboczej (**CPLANE**, **Wybierz lico**, zaznaczona płaszczyzna odniesienia) rysują na niej. Odsunięcie działa na licu, więc na nazwanej płaszczyźnie jest zwykłym poleceniem OFFSET. Gdy otwarty jest szkic (Szkicuj na licu, szkic części lub obrysu), pozostają one poleceniami CAD, które zachowują jego więzy.
- **Wyłączone**: są wyłącznie poleceniami CAD: przyciągania, tryb orto i śledzenie z rzutu działają na płaszczyźnie roboczej wraz z wartościami wpisywanymi z wiersza poleceń. W danym momencie działa tylko jeden z dwóch sposobów przyciągania.
- **Wpisywane wartości** działają na dwa sposoby, a Wprowadzanie bezpośrednie decyduje, który z nich odczytuje to, co wpisujesz przy narożniku lub długości:

| Wpisujesz | Wprowadzanie bezpośrednie wyłączone (wiersz poleceń) | Wprowadzanie bezpośrednie włączone |
|---|---|---|
| `1200,600` po pierwszym narożniku prostokąta | przeciwległy narożnik w x 1200, y 600 | prostokąt szeroki na 1200 i wysoki na 600, w stronę kursora |
| `@1200,600` | rozmiar od pierwszego narożnika | tak samo |
| `1200<30` po pierwszym punkcie linii | punkt w odległości 1200 i pod kątem 30° od początku układu | następny punkt, 1200 wzdłuż kierunku 30° od poprzedniego |
| `r300` dla okręgu | nieodczytywane | promień 300 |
| `1200` | odległość w stronę kursora | tak samo |

`@` i `#` zawsze oznaczają tryb wiersza poleceń, niezależnie od ustawienia przełącznika.

![Wprowadzanie bezpośrednie włączone: RECTANGLE z ustawionym pierwszym narożnikiem i rozmiarem wpisanym jako 3 m, 2 m; etykieta pokazuje wciśnięty przełącznik](shots/commands-direct-input.webp)

## Płaszczyzny robocze w 3D

W widoku 3D polecenie rysuje na **płaszczyźnie roboczej**, a jedna etykieta u góry wskazuje, na której: *Płaszczyzna robocza: Parter · Auto*.

- **Auto**, jak automatyczna płaszczyzna konstrukcyjna Rhino i lica SketchUpa: bez nazwanej płaszczyzny pierwszy punkt polecenia wybiera płaszczyznę. Nad płaskim licem modelu etykieta już nazywa płaszczyznę lica (*Ściana 1, lico południowe*); kliknij, a linia, prostokąt lub okrąg zostanie narysowany na tym licu. W pustej przestrzeni jest to poziom aktywnej kondygnacji. Wybrana płaszczyzna zostaje dla tego polecenia i kolejnych; <kbd>Esc</kbd> bez uruchomionego polecenia wraca do trybu auto. Przytrzymaj <kbd>Shift</kbd> przy pierwszym kliknięciu, aby zachować poprzednio używaną płaszczyznę.
- Płaszczyzna lica tworzona jest raz. Ponowne wskazanie tego samego lica (przez automatyczną płaszczyznę, **Wybierz lico** na etykiecie, **Płaszczyzna na licu** lub **Szkicuj na licu** z karty Studio) odnajduje już leżącą tam płaszczyznę zamiast tworzyć kolejną.
- **CPLANE** (słowo z Rhino lub **WP**) wybiera płaszczyznę za pomocą słów kluczowych: **Face** (kliknij płaskie lico), **3Point** (początek układu, punkt na osi x, punkt na płaszczyźnie), **View** (prostopadle do kamery w 3D; na rzucie, przekroju lub elewacji własna płaszczyzna widoku), **Elevation** (płaszczyzna, na której rysowana jest elewacja: Północ, Południe, Wschód lub Zachód), **Offset** (równoległa do bieżącej płaszczyzny rysowania, w podanej odległości), **World** (**Top**: poziom kondygnacji; **Front** i **Right**: przez początek układu), **Named** (płaszczyzna odniesienia projektu, po nazwie lub numerze na liście), **Previous** oraz **Auto** (<kbd>Enter</kbd>). Nazwana płaszczyzna pozostaje aktywna aż do kliknięcia **×** na etykiecie. **Spójrz na płaszczyznę** obraca widok prostopadle do niej, **Otwórz w 2D** otwiera ją jako widok. Na rzucie lub przekroju CPLANE otwiera utworzoną płaszczyznę. **UCS** zachowuje swoje znaczenie na rzutach.
- Studio → **Płaszczyzny robocze** ma narzędzie **Płaszczyzna robocza (CPLANE)** obok pozostałych sposobów tworzenia płaszczyzny.

![Automatyczna płaszczyzna robocza: pierwszy punkt na licu ściany przejął jej płaszczyznę, a etykieta ją nazywa](shots/commands-work-plane.webp)

### Oczyść nieużywane płaszczyzny

Przed tą wersją każde kliknięcie lica tworzyło nową płaszczyznę. **Zarządzaj → Oczyść nieużywane płaszczyzny** (także pod Studio → **Płaszczyzny robocze**) wymienia płaszczyzny odniesienia, na których nic nie jest narysowane, osadzone ani do nich przypięte i których nie pokazuje żaden arkusz. Zaznacz te do usunięcia i naciśnij **Usuń zaznaczone**: jedno cofnięcie przywraca je z powrotem. Lapin nigdy nie robi tego sam.

![Oczyść nieużywane płaszczyzny: zaznaczone płaszczyzny, których nic nie używa](shots/commands-purge-planes.webp)

## Osadzone lub swobodne

To, co narysowano na płaszczyźnie odniesienia, przesuwa się razem z nią: przesuń lub obróć płaszczyznę (jej Właściwości, gizmo), a jej linie i bryły Studio naszkicowane na niej pójdą za nią. Płaszczyzna utworzona na licu elementu (przez automatyczną płaszczyznę roboczą, **CPLANE Face**, **Wybierz lico** lub **Szkicuj na licu**) jest **osadzona** na tym licu: przesuń lub obróć ścianę albo zmień jej grubość, a płaszczyzna podąży za swoim licem wraz ze wszystkim na niej, w tym samym kroku cofania. Jeśli lico zniknie (ściana zostanie usunięta), płaszczyzna zostaje tam, gdzie była, a bryły na niej o tym informują.

Właściwości pokazują to w jednym wierszu — dla kształtu 2D, bryły, płaszczyzny oraz elementu powiązanego z osią lub płaszczyzną: **Osadzony na** *Ściana z cegły 285, lico południowe* (płaszczyzna, na której jest narysowany), z dwoma przyciskami.

- **Uwolnij** (polecenie **DISSOCIATE** lub **LetGo**): zostaje dokładnie tam, gdzie jest, i przestaje podążać. Kształty i bryły przechodzą na własną swobodną płaszczyznę (niewymienioną wśród płaszczyzn odniesienia); bryła zabiera ze sobą cały swój szkic, także otwory. Uwolniona płaszczyzna przestaje podążać za swoim licem; powiązanie elementu zostaje odpięte.
- **Osadź na…** (polecenie **REHOST** lub **HostOn**): kliknij płaskie lico w widoku 3D albo wpisz nazwę lub numer płaszczyzny odniesienia. To, co leży na tej płaszczyźnie (w granicach 1 mm, obrócone o mniej niż 0,1°), zostaje na niej osadzone i odtąd za nią podąża. Jeśli znajduje się dalej, Lapin podaje odległość i zostawia je na miejscu; wpisz najpierw **P** (**Project**) w monicie, aby przenieść je na płaszczyznę wzdłuż jej normalnej.

Każde z tych działań jest jednym krokiem cofania, a kształty i bryły zachowują swoją tożsamość (swoje GlobalId). Projekty zapisane przed tą wersją zachowują swoje płaszczyzny tak jak były: utworzona wtedy płaszczyzna lica pozostaje swobodna, dopóki jej nie osadzisz.

![Osadzone lub swobodne: szkic na licu ściany, Właściwości pokazujące Osadzony na z przyciskami Uwolnij i Osadź na…](shots/commands-hosted.webp)

## Polecenia 3D w każdym miejscu

**EXTRUDE**, **REVOLVE**, **SWEEP** i **LOFT** (oraz z Rhino **ExtrudeCrv**, **Revolve**, **Sweep1**, **Loft**) pytają o to samo niezależnie od tego, gdzie je uruchomisz. Miejsce uruchomienia decyduje o tym, co tworzą: w modelu bryłę Studio, a w Edytorze części bryłę części, ze słowami kluczowymi **NEW**, **J** (Join), **CUT** i **INT** (Intersect) ([Edytor części](studio-parts.md#the-parts-editor)). Operacje boolowskie działają tak samo: w modelu na bryłach Studio, w Edytorze części na bryłach części. **SWEEP** biegnie również wzdłuż krawędzi innego elementu klikniętych w 3D, podążając za nim przy jego zmianie ([Tworzenie bryły](studio.md#making-a-solid)).

## Zapisz jako część i z powrotem

**SAVEPART** (z Rhino **Block**) zamienia zaznaczenie, wykonane na miejscu, w jedną wstawioną część; **EXPLODEPART** (**ExplodeBlock**) zwraca je jako zwykłe bryły i elementy. **EXPLODE** z zaznaczonymi wyłącznie wstawionymi częściami robi to samo. Oba opisano w [Zapisz jako część i Rozbij część](studio-parts.md#zapisz-jako-czesc-i-rozbij-czesc).
