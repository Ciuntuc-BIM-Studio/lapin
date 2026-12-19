---
title: Części
order: 87
summary: Edytor części tworzy część ze szkiców i brył sterowanych nazwanymi parametrami i formułami; każdy egzemplarz części podąża za nimi, a Biblioteka przechowuje części do ponownego użycia.
---

<!-- video studio-parts -->

## Czym jest część

**Część** to obiekt Studio z definicją pod spodem: szkicami, utworzonymi z nich bryłami, wykonanymi na nich krokami (zaokrąglenia, skorupy…) oraz **parametrami**, które sterują tym wszystkim. Część wstawia się tyle razy, ile potrzebujesz, a każdy obiekt zachowuje własne wartości parametrów. Revit nazywa to rodziną, a Inventor częścią z iParts; tutaj jest to jedna rzecz, edytowana w **Edytor części**.

**Rodziny to części.** Projekt zapisany z rodzinami otwiera się z tymi samymi obiektami jako częściami, o tych samych nazwach, wartościach i identyfikatorach. **Studio → Części…** zarządza nimi (opisuje to strona Rodziny).

## Tworzenie części krok po kroku

Blacha ze szczeliną i otworem, której długość szczeliny jest parametrem.

1. **Start.** W przeglądarce projektu otwórz **Biblioteka**, wybierz **Części** i naciśnij **Nowa część**. Edytor części otwiera się na nowej części. Część zaczyna jako prostopadłościan z parametrami **W** (szerokość), **D** (głębokość) i **H** (wysokość); prostopadłościan jest jej bryłą prowadzącą, niebieskim odniesieniem do tworzenia paneli (zob. [Panele z bryły prowadzącej](#panele-z-bryły-prowadzącej)). Nic nie zostaje wstawione do modelu: część edytowana jest na tymczasowym obiekcie, który znika po zakończeniu.

   ![Edytor części na nowej części: przeglądarka po lewej, Parametry po prawej, narzędzia nad widokiem](shots/parts-editor-empty.webp)

2. **Szkic.** Naciśnij **Szkic** na pasku, wybierz płaszczyznę (i, jeśli chcesz, jak daleko szkic od niej stoi) i naciśnij **+ Szkic**. Kamera ustawia się prostopadle do płaszczyzny. Rysuj narzędziami karty Rysunek na pasku: **Prostokąt** oraz **Okrąg** w jego wnętrzu.

3. **Nazwanie wymiaru.** Wybierz narzędzie wymiaru, wskaż dolny bok prostokąta, naciśnij Enter i wpisz `Slot = 400`. Część ma teraz parametr **Slot** równy 400 mm, a wymiar jest z nim powiązany: zmień parametr, a szkic za nim podąży. Nazwa jest kluczem używanym w formułach.

   ![Wymiar wpisany jako Slot = 400 w szkicu części](shots/studio-part-sketch-named.webp)

   ![Ten sam szkic z utworzonym wymiarem: część ma parametr Slot](shots/studio-part-sketch-named-done.webp)

4. **Zakończ szkic** klawiszem **Esc** (albo **Zakończ szkic** na pasku). Wracasz do edytora.

5. **Wyciągnij.** Naciśnij **Wyciągnij**, wpisz głębokość (`50 mm` albo formułę taką jak `=Slot / 8`) i naciśnij **Dodaj**. Okrąg wewnątrz obrysu staje się **otworem**: pozostaw włączoną opcję **Otwory z konturów wewnętrznych**. Blacha jest teraz częścią, więc usuń początkowy prostopadłościan (bryłę prowadzącą) przyciskiem **×** w jego wierszu w przeglądarce (część zachowuje co najmniej jedną bryłę).

   ![Formularz Wyciągnij: szkic, Nowy, głębokość](shots/parts-editor-extrude.webp)

6. **Wytnij.** Utwórz drugi szkic na innej płaszczyźnie, narysuj prostokąt, a potem **Wyciągnij** go z opcją **Operacja: Wytnij**: odejmuje swój kształt od pierwszej bryły. **W obie strony od szkicu** tnie po obu stronach płaszczyzny szkicu.

   ![Formularz Wytnij oraz wycięcie w części](shots/parts-editor-cut.webp)

   ![Część z wykonanym wycięciem](shots/studio-part-cut.webp)

7. **Formuły.** W **Parametrach** naciśnij **+ Parametr** i w kolumnie **Formuła** nowego wiersza wpisz `Slot / 2`. Parametr jest pochodny: jego wartość wyliczana jest przy każdym zapytaniu.

   ![Parametry: Slot oraz parametr wyliczany z niego](shots/studio-part-params-formula.webp)

8. **Zakończ.** Naciśnij **Zakończ część** (albo Tab, albo Esc). Część jest w Bibliotece, gotowa do wstawienia.

## Kształty specjalne

Część to nie tylko prostopadłościany i wyciągnięcia. Szkic może mieć swobodną krzywą, wyciągnięcie może się zwężać lub skręcać, przeciągnięcie może wspinać się jak pochwyt schodów, a bryłę można kształtować ręcznie jak glinę. Wszystko to nadal podąża za parametrami części.

### Swobodny obrys ze Splajnem

Blat stołu w kształcie nerki, gruby na 40 mm, z jednym z wymiarów jako parametrem.

1. W Edytorze części naciśnij **Szkic**, wybierz płaszczyznę i naciśnij **+ Szkic**. Na pasku szkicu wybierz **Splajn** (albo **Rysunek → Splajn**, albo wpisz `SPL`).
2. Klikaj po kolei punkty, przez które krzywa ma przechodzić. Krzywa przechodzi gładko przez każdy punkt. <kbd>U</kbd> cofa ostatni punkt, <kbd>C</kbd> zamyka krzywą w obrys (trzy lub więcej punktów), <kbd>Enter</kbd> zostawia ją otwartą.
3. Wybierz narzędzie wymiaru, wskaż dwa jej punkty i wpisz `Span = 730`: część ma parametr **Span**, a wymiar trzyma. Przeciągnij potem punkt: krzywa podąża za nim, a wymiar pozostaje.

   ![Zamknięty splajn w szkicu części, dwa jego punkty zwymiarowane jako Span](shots/parts-shapes-spline.webp)

4. Zakończ szkic i **Wyciągnij** go. Zamknięty splajn jest obrysem jak każdy inny, więc może mieć otwory w środku.

   ![Splajn wyciągnięty na 40 mm: blat stołu](shots/parts-shapes-spline-body.webp)

Punkty splajnu przyjmują więzy i wymiary; krzywa między nimi nie. **Elipsa** jest na tym samym pasku: jej środek i końce obu półosi przyjmują więzy, a półosie przyjmują wymiary.

### Zbieżność i skręcenie

Kwadratowy słup obracający się o 90 stopni na swojej wysokości i lekko zwężający się ku górze.

1. Narysuj kwadrat w szkicu i naciśnij **Wyciągnij**.
2. Wpisz głębokość, otwórz **Więcej** i wypełnij **Zbieżność (°)** oraz **Skręcenie (°)**. Zbieżność pochyla boki do środka o ten kąt (kąt ujemny odchyla je na zewnątrz). Skręcenie obraca przekrój o ten kąt do dalekiego końca, wokół jego środka. Oba pola przyjmują wartość albo formułę, np. `=A`.

   ![Wyciągnij ze Zbieżnością i Skręceniem w Więcej](shots/parts-shapes-twist-form.webp)

3. Naciśnij **Dodaj**.

   ![Skręcony słup](shots/parts-shapes-twist.webp)

### Spiralna poręcz

Okrąg wspinający się w górę, z okrągłą poręczą wzdłuż niego.

1. Naszkicuj okrąg na płaszczyźnie górnej jako ścieżkę oraz drugi szkic na płaszczyźnie przedniej z małym okręgiem w miejscu startu ścieżki (przekrój poręczy).
2. Naciśnij **Przeciągnięcie**, wybierz mały okrąg jako **Szkic**, a duży jako **Szkic ścieżki**.
3. W **Więcej** wpisz **Wznios** `=H` (jak wysoko wspina się ścieżka) i **Obroty** `3`. Okrąg, który się wznosi, to spirala. **Skręcenie** obraca przekrój wzdłuż ścieżki, a **Rozmiar na końcu** powiększa go lub pomniejsza na końcu. **Ścieżka: Punkty w przestrzeni** przyjmuje ścieżkę podaną jako punkty zamiast szkicu.

   ![Przeciągnięcie ze Wzniosem i Obrotami w Więcej](shots/parts-shapes-spiral-form.webp)

   ![Część wstawiona w modelu: spiralna poręcz](shots/parts-shapes-spiral.webp)

### Bryła swobodna

Poduszka, która pozostaje tak szeroka i głęboka, jak mówi część, uniesiona na środku.

1. Naciśnij **Bryła swobodna**. **Zacznij od**: **Prostopadłościan** (również **Walec**, **Płaszczyzna** z grubością albo **Bryła z modelu**). Wymiary zaczynają się jako `=W`, `=D` i `=H`: bryła podąża za szerokością, głębokością i wysokością części. Tutaj wysokość to `=H / 6`.

   ![Formularz Bryła swobodna](shots/parts-shapes-free-form.webp)

2. Naciśnij **Dodaj i kształtuj**. Nad bryłą otwiera się klatka, jak dla bryły SubD (narzędzia klatki opisuje strona Studio). Wskaż punkt.
3. W polach **X**, **Y** i **Z** na pasku wpisz długość albo formułę z parametrów: `=H / 2` w **Z** podnosi środek góry do połowy wysokości, niezależnie od rozmiaru części. Gładka bryła podąża za swoją klatką miękko: pojedynczy przesunięty punkt porusza powierzchnię pod sobą o mniej niż połowę swojego ruchu, więc przesuń go znacznie dalej niż chcesz mieć powierzchnię (albo przesuń kilka punktów naraz), aby uzyskać wyraźny kształt. Współrzędna trzymana przez formułę informuje o tym i nie daje się przesunąć przeciągnięciem. **Symetria** kształtuje jedną połowę, a druga podąża za nią; **Poziom** określa gładkość bryły; **Grubość** nadaje bryłę otwartej powierzchni.

   ![Klatka poduszki, jej górny punkt utrzymywany przez =H / 2](shots/parts-shapes-free-cage.webp)

4. Naciśnij **Gotowe**. Zmień **Szerokość** w Parametrach albo szerokość jednego wstawionego obiektu: cały kształt się rozciąga, a utrzymywany punkt pozostaje na swojej formule. **Edytuj kształt** pod bryłą w przeglądarce wraca do klatki.

   ![Ta sama poduszka wstawiona dwukrotnie, jedna z nich szeroka na 1,6 m](shots/parts-shapes-free-wide.webp)

Przycisk **Utwórz część** na karcie bryły SubD (strona Studio) robi to samo z bryły, którą już ukształtowałeś w modelu.

## Edytor części

Zaznacz bryłę Studio albo wstawioną część w 3D i zrób jedną z tych rzeczy: naciśnij **Tab**, **kliknij ją dwukrotnie**, albo użyj **Edytor części** w **Studio → Części** czy w jej Właściwościach. **Nowa część** i **Otwórz w edytorze części** w Bibliotece także go otwierają, bez wybranego obiektu.

![Stół w modelu, zaznaczony](shots/studio-part-model.webp)

![Edytor części: przeglądarka po lewej, narzędzia i część nad widokiem, Parametry po prawej](shots/studio-part-edit.webp)

- **Przeglądarka** zajmuje miejsce przeglądarki projektu po lewej (następna sekcja).
- **Parametry** zajmują miejsce Właściwości po prawej: **Nazwa | Wartość | Formuła**, jak Typy rodziny w Revicie.
- **Pasek** nad widokiem 3D zawiera nazwę części (zmień ją tam), **Pokaż model**, **Zapisz w bibliotece** i **Zakończ część**, a pod nimi narzędzia.

Reszta modelu blednie i nie można jej zaznaczać, ale możesz do niej przyciągać; **Pokaż model** wyłącza ją całkowicie (dla części otwartej z Biblioteki jest domyślnie wyłączone). Każda zmiana jest jednym krokiem cofania. Aby wyjść, naciśnij **Zakończ część**, **Tab** albo **Esc**. Tab nie robi nic specjalnego, gdy fokus ma pole tekstowe, gdy otwarte jest okno dialogowe albo gdy działa narzędzie.

### Narzędzia

| Narzędzie | Co robi |
|---|---|
| **Szkic** | Szkic na płaszczyźnie początku układu części, z opcjonalnym odsunięciem (długość lub `=formula`). |
| **Wyciągnij**, **Obrót**, **Przeciągnięcie**, **Loft** | Bryła ze szkicu: na głębokość (albo w obie strony), wokół osi o kąt, wzdłuż szkicu ścieżki albo przez kilka szkiców. Każde ma opcję **Operacja**: **Nowy**, **Połącz** (połącz z bryłą przed nią albo wybraną przez ciebie), **Wytnij** (odejmij od nich) lub **Część wspólna** (zachowaj tylko to, co z nią wspólne). **Otwory z konturów wewnętrznych** zamienia każdy zamknięty obrys wewnątrz obrysu bryły w otwór, także narysowany później. Bryła może mieć własny **Materiał**. |
| **Zaokrąglij**, **Fazuj**, **Wypchnij/Wciągnij**, **Skorupa**, **Lustro**, **Szyk** | Narzędzia 3D Studio. W Edytorze części to, co tworzą, jest **krokiem części**, więc każdy obiekt części to ma i podąża to za parametrami. |
| **Płyta z powierzchni**, **Płyta pionowa**, **Płyta pozioma**, **Płyta czołowa** | Panele tworzone ze ścian bryły prowadzącej: zob. [Panele z bryły prowadzącej](#panele-z-bryły-prowadzącej). |

Głębokość, kąt i odsunięcia przyjmują wartość w jednostce projektu albo formułę parametrów.

**Te same polecenia co w modelu.** EXTRUDE, REVOLVE, SWEEP i LOFT, wpisane lub z karty Studio, pytają w Edytorze części o to samo co w modelu i tworzą bryłę części. Otwórz szkic części, narysuj zamknięty profil i uruchom polecenie: wskaż profil, a potem wpisz głębokość (albo wskaż oś, ścieżkę, pozostałe szkice). Szkic jest za ciebie kończony, a bryła dodawana w jednym kroku cofania. Gdy żaden szkic nie jest otwarty, polecenie pyta o jeden ze szkiców części po nazwie (**S1**, **S2**…). Wpisz **NEW**, **J** (**Join**), **CUT** albo **INT** (**Intersect**) przy dowolnym monicie, aby wybrać operację; domyślnie jest Nowy. Obrót może obracać wokół własnej osi **U** lub **V** szkicu, przeciągnięcie biec wzdłuż innego szkicu części, a loft przechodzić kolejno przez pozostałe szkice części. Operacje logiczne działają tak samo na bryłach części: kliknij bryłę w widoku 3D, a następnie **SUBTRACT**, **UNION** lub **INTERSECT** (albo **BooleanDifference**, **BooleanUnion**, **BooleanIntersection**) wycina, łączy albo bierze część wspólną z bryłą przed nią, tak jak bryła w modelu. Bryła ma ten sam rozmiar niezależnie od sposobu utworzenia.

![Edytor części: profil narysowany na szkicu części, EXTRUDE w wierszu poleceń ze słowami kluczowymi New/Join/Cut/Intersect](shots/parts-editor-commands.webp)

### Przeglądarka

![Przeglądarka: początek układu, bryły z ich szkicami, kroki](shots/studio-part-tree.webp)

- **Początek układu**: trzy płaszczyzny części — górna (xy), przednia (xz) i prawa (yz). Najedź na jedną, aby zobaczyć ją w 3D, albo kliknij, aby pozostała widoczna.
- **Bryły**, po kolei, każda ze swoim szkicem pod nią. Przyciski przy bryle ją zmieniają (operacja, głębokość, materiał, nazwa), przesuwają wcześniej lub później albo usuwają. Bryła tworzona tylko przy spełnionym warunku pokazuje go (*tworzona gdy HasShelf*) i jest wyszarzona, gdy warunek jest wyłączony. Kliknij szkic, aby znów w nim rysować; obok są jego odsunięcie, zmiana nazwy i usunięcie. Kliknij nazwę bryły albo samą bryłę w widoku 3D, aby zaznaczyć ją osobno: podświetla się w widoku, a jej wiersz zostaje zaznaczony; kliknij ponownie, aby wrócić do całej części. (Na rzucie lub przekroju część jest jednym rysunkiem: bryły wskazuje się w 3D albo w przeglądarce.)
- **Kroki**: to, co zrobiły narzędzia 3D. Wyłączaj lub włączaj dany krok, przesuwaj albo usuwaj; jego liczby edytujesz w jego wierszu.
- **Elementy**: to, co zawiera część (niżej).

## Parametry

![Parametry: grupy, wartość, parametr pochodny z formułą](shots/studio-part-params.webp)

Każdy wiersz ma **Nazwę** (etykieta oraz obok niej klucz używany w formułach), **Wartość** i **Formuła**.

- **Wartość** to własna wartość części, od której zaczyna każdy obiekt. Wpisz liczbę (długość w jednostce projektu albo z jednostką: `1600`, `1.6m`).
- **Formuła** czyni parametr **pochodnym**: wpisz formułę z innych parametrów (`W / 2`), a wartość wyliczana jest przy każdym zapytaniu i nigdy nie jest zapisywana na stałe. Wyczyść formułę, aby ją usunąć.
- `Slot = 400` wpisane w wymiarze szkicu tworzy parametr i wiąże z nim wymiar, jak w krokach wyżej.
- Menu **⋯** wiersza otwiera resztę ustawień: **Egzemplarz** (każdy obiekt może mieć własną wartość) lub typ (wartość części dla wszystkich), **Opublikowane** (pokazywany we Właściwościach obiektu w modelu), **Mierzony jako** (niżej), klucz, etykieta, opis, grupa, minimum i maksimum, rodzaj i jednostka, **Przesuń w górę**, **Przesuń w dół** i **Usuń**. Silnik odrzuca **Usuń**, dopóki jakaś formuła lub wymiar nadal używa parametru, i wskazuje gdzie.
- **+ Parametr** dodaje parametr wybranego obok rodzaju: długość, liczba, kąt, tak/nie, tekst lub liczba całkowita. **Klasa IFC** nad wierszami określa, czym część jest w IFC; jej zmiana obejmuje też obiekty już wstawione.

**Wartości jednego obiektu** nie edytuje się tutaj: zaznacz obiekt w modelu i ustaw je we Właściwościach (następna sekcja). Gdy edytowany obiekt ma własną wartość, jego wiersz mówi *tutaj* i podaje wartość, z przyciskiem ×, aby znów podążał za częścią.

### Rozmiary

**Rozmiar** to nazwany zestaw wartości (typy rodziny w Revicie, wiersze iPart w Inventorze). Nad wierszami pole **Rozmiar** wybiera, co pokazuje i edytuje kolumna Wartość: **Domyślne** (własne wartości części) albo rozmiar, którego wartości kolumna wtedy edytuje. **+** dodaje rozmiar, startując od bieżących wartości, a ołówek i kosz zmieniają jego nazwę i go usuwają. Przycisk tabeli pokazuje wartości wszystkich rozmiarów obok siebie, do edycji na miejscu. Wstawiony obiekt wybiera swój rozmiar listą **Rozmiar** we Właściwościach (oraz na pasku podczas wstawiania); przejmuje wartości rozmiaru, a własne wartości obiektu mają pierwszeństwo przed wartościami rozmiaru.

## Testuj (Flex)

**Flex** (przełącznik na górze Parametrów) pozwala wypróbować wartości bez zmieniania części. Gdy jest włączony, zmiana wartości prosi silnik wyłącznie o **podgląd**: część o tych wartościach rysowana jest jako przerywany **duch** nad częścią w 3D, z jej **objętością** pod tabelą. Wartość, która nie daje poprawnej części (niedodatnia głębokość, błędna formuła), pokazuje powód z silnika zamiast ducha.

**Zachowaj** zapisuje testowane wartości jako nowe wartości domyślne części, w jednym kroku cofania. **Cofnij** o nich zapomina; wyłączenie Flex robi to samo.

![Flex: Szerokość zmieniona na 2 m, duch narysowany przerywanie nad stołem, objętość pod tabelą](shots/studio-part-flex.webp)


## W modelu: opublikowane parametry

Po powrocie do modelu Właściwości wstawionej części pokazują **tylko jej opublikowane parametry**. Parametr egzemplarza jest polem do edycji dla tego obiektu (puste pole oznacza wartość części); parametr typu jest tylko do odczytu, ze znacznikiem *typ*; parametr pochodny jest tylko do odczytu, ze znacznikiem *formuła* i swoją formułą po najechaniu kursorem. **Edytor części (Tab)** w sekcji **Część** na początku Właściwości otwiera edytor, gdzie konfiguruje się resztę. Gdy zaznaczonych jest kilka obiektów jednej części, wartość ustawiana jest na wszystkich z nich. Jeśli część ma rozmiary, lista **Rozmiar** pozwala wybrać jeden dla obiektu.

## Wartości części w zestawieniach, filtrach i kosztorysie

**Opublikowane parametry** wstawionej części — także pochodne — są polami elementu nazwanymi ich kluczami: kolumna **L** w zestawieniu pól wymienia długość każdej wstawionej części, **N** jej wyliczaną liczbę słupków, kolumna formuły `= L * N` wylicza je razem, reguła filtra *L is greater than 10* wybiera dłuższe, a etykieta lub tekst na żywo wpisuje `{L}` (w jednostce projektu). Wyliczane są przy każdym zapytaniu z części i własnych wartości obiektu, więc zestawienie od razu podąża za zmienioną wartością; nic nie jest zapisywane na elemencie. W oknie wyboru pól znajdują się wśród **Jego parametry**, w zestawie `Lapin_PartParameters` (`Lapin_PartParameters.L` wskazuje konkretny, gdy inne pole ma tę samą nazwę). Nieopublikowany parametr nie jest polem.

Parametr oznaczony w menu swojego wiersza jako **Mierzony jako** jest także **ilością** wstawionej części, we własnym zestawie Lapin `Lapin_PartQuantities` (`Lapin_PartQuantities.L` w zestawieniu, grupa ilości w oknie wyboru pól). Pozycje kosztorysu przypisane do części (**Realizacja → Przypisz pozycje…**, część jest typem jak każdy inny) odczytują ją w pierwszej kolejności: część ogrodzenia, której **L** jest oznaczone jako Długość, wyceniona pozycją w metrach, kosztuje 20 m dla ogrodzenia o L = 20 m, a nie według jego objętości; liczba całkowita **N** oznaczona jako Liczba, wyceniona od sztuki, daje N sztuk na wstawioną część. Pozycja według miary, której część nie oznaczyła, odczytuje bryłę części jak dotąd (jej objętość, powierzchnię). Eksport IFC zapisuje oznaczone parametry jako zestaw ilości elementu `Lapin_PartQuantities`, obok jego ilości bazowych.


## Części w Bibliotece

Karta **Biblioteka** w przeglądarce (dawniej Katalog) wymienia części pod przyciskiem **Części**, każdą jako kartę z małym obrazkiem części.

![Części w Bibliotece: części projektu jako karty](shots/parts-library.webp)

- **Nowa część** tworzy część i otwiera ją w Edytorze części.
- Na karcie: **Wstaw** (także kliknięcie karty) bierze ją do ręki do wstawienia, **Otwórz w edytorze części** ją edytuje, **Duplikuj** tworzy kopię do zmian, a **Zapisz w bibliotece** zapisuje ją na tym komputerze jako plik `.lapinpart`.
- W sekcji **Z bibliotek** zapisane części (oraz te z folderów biura i z rozszerzeń) mają ten sam obrazek i przycisk **Wstaw**: część zostaje dodana do projektu i od razu wzięta do ręki.

Część, której nikt nie wstawił, edytowana jest na **tymczasowym obiekcie**, który znika po zamknięciu edytora; sama część zostaje.

## Usłojenie, rodzaj elementu i lista formatek

Gdy tworzysz meble, bryłami części są jej **płyty**: boki korpusu, dno, wierzch i plecy. Każda płyta ma swoje **usłojenie** i **rodzaj elementu**, a lista formatek je zlicza.

- **Usłojenie**: kierunek biegu słojów drewna na płycie. **Wzdłuż najdłuższego boku** ma domyślnie każda płyta, dopóki nie ustawisz inaczej. **Pionowo** biegnie w górę na płycie stojącej i od przodu do tyłu na leżącej (półka, wierzch); **Poziomo** biegnie w poprzek płyty stojącej i w poprzek szafki na leżącej; **Narysowany kierunek** to trzy liczby we własnych osiach części (x, y, z), rzutowane na lico każdej płyty.
- **Typ elementu**: określenie tego, czym jest płyta (Bok korpusu, Półka, Plecy, Front drzwi, Front szuflady…). Lapin podpowiada kilka; każde własne określenie zostaje zachowane.

Ustaw je dla jednej płyty w Edytorze części: formularz bryły ma pola **Usłojenie** i **Typ elementu**, więc każdy wstawiony egzemplarz części je dziedziczy. Ustaw je dla wstawionej części (albo dowolnej bryły Studio) w sekcji **Płyta** we Właściwościach: ustawione tam usłojenie obejmuje wszystkie jej płyty i ma pierwszeństwo przed ustawieniem części. Sekcja wymienia też jej płyty tak, jak mierzy je Lapin: długość wzdłuż usłojenia × szerokość × grubość. Płyta z ustawionym usłojeniem pokazuje w 3D teksturę materiału ułożoną wzdłuż niego; płyta bez niego rysowana jest tak jak zawsze.

![Sekcja Płyta korpusu szafki: usłojenie pionowe, rodzaj elementu, pięć zmierzonych płyt](shots/woodworking-board.webp)

### Obróć usłojenie: obracanie słojów jednym kliknięciem

**Studio → Części → Obróć usłojenie** (także **Wnętrza → Płyty → Obróć usłojenie** albo wpisz **GRAIN** w wierszu poleceń) obraca usłojenie płyty o 90° jednym kliknięciem:

1. Uruchom narzędzie i najedź na płytę w widoku 3D. Jej powierzchnia podświetla się ze strzałką wzdłuż obecnego usłojenia, a obok kursora widać, co zrobi kliknięcie (*Left side: Longest side → Horizontal*).
2. Kliknij. Usłojenie obraca się o ćwierć obrotu: **Pionowo** przechodzi w **Poziomo** i z powrotem; **Wzdłuż najdłuższego boku** staje się kierunkiem w poprzek niego; narysowany kierunek obraca się prostopadle do siebie na powierzchni płyty. Tekstura w 3D podąża od razu, a lista formatek zmierzy nową długość i szerokość płyty przy następnym otwarciu.
3. Klikaj kolejne płyty albo tę samą jeszcze raz. Każde kliknięcie to jeden krok cofania. **Esc** wyłącza narzędzie.

Na wstawionej części z kilkoma płytami (korpus, zestaw) obraca się tylko kliknięta płyta: pozostałe zachowują swoje usłojenie. Aby obrócić wiele płyt naraz, najpierw je zaznacz i kliknij jedną z nich, albo zaznacz je i wpisz **GRAIN**: obróci się każda płyta każdej zaznaczonej części. Wybranie usłojenia w sekcji **Płyta** ustawia je na nowo dla całej części i zastępuje obroty wykonane płyta po płycie.

![Obróć usłojenie nad bokiem korpusu: strzałka usłojenia i informacja, co zrobi kliknięcie](shots/rotate-grain-hover.webp)

![Sekcja Płyta po jednym kliknięciu: lewy bok długi na 560, usłojenie w poprzek](shots/rotate-grain-board.webp)

**Studio → Części → Lista formatek** (oraz **Wnętrza → Lista formatek**) tworzy zestawienie każdej płyty wstawionych części oraz brył Studio będących meblami lub mających własne usłojenie bądź rodzaj elementu: jej zespół (grupa, w której stoi), część, płyta, rodzaj elementu, materiał, długość wzdłuż usłojenia, szerokość i grubość w milimetrach, usłojenie oraz liczba sztuk. Jednakowe płyty trafiają do jednego wiersza z ich liczbą, jak w rozkroju meblowym. Wymiary mierzone są na każdej płycie tak, jak jest zbudowana, więc grubszy panel albo płyta przycięta bryłą tnącą podaje swój rzeczywisty rozmiar. Wyeksportuj ją do CSV lub XLSX jak każde zestawienie.

![Lista formatek: dwa korpusy, jeden z grubszymi panelami, ich płyty pogrupowane](shots/woodworking-part-list.webp)

Aby wysłać płyty do programu CNC, wyeksportuj je jako STEP według właściwości: zob. [STEP według właściwości](import-export.md#step-by-property).

## Panele z bryły prowadzącej

Meble buduje się szybciej wokół bryły objętościowej niż płyta po płycie. **Bryła prowadząca** to ta właśnie objętość: odniesienie, wokół którego budowana jest część, nigdy zaś bryła samej części. Nie ma materiału, objętości, ilości, IFC ani miejsca na liście formatek; rysowana jest jako niebieski obrys (niebieski także wtedy, gdy jej część jest zaznaczona), z **trójkątem na przedniej ścianie skierowanym w górę**, dzięki czemu zawsze widzisz, która strona jest przodem (oś −Y części) i gdzie jest góra. Prostopadłościan nowej części jest jej bryłą prowadzącą; aby uczynić nią dowolną bryłę albo znów zamienić prostopadłościan w pełną bryłę, zmień jej **Operację** na **Bryła prowadząca (odniesienie)** lub z powrotem na **Nowy**.

![Nowa część korpusu w Edytorze części: niebieska bryła prowadząca, trójkąt na jej przodzie](shots/studio-panels-driving.webp)

Z jej ścian powstają **panele**. Narzędzia paneli znajdują się na końcu paska Edytora części (oraz w **Studio → Części → Panele**):

| Narzędzie | Co klikasz, a potem co ustawiasz |
|---|---|
| **Płyta z powierzchni** | Dowolną ścianę bryły prowadzącej. Podgląd panelu pojawia się na niej jako przerywany obrys; przeciągnij lub wpisz **grubość**: dodatnia idzie do środka, ujemna wystaje na zewnątrz ściany. Przycisk **Wyśrodkowana** na pasku centruje go na ścianie. |
| **Płyta pionowa** | Lewą lub prawą ścianę bryły prowadzącej. Płaszczyzna przesuwa się od niej do środka podczas przeciągania; wpisz **przesunięcie** (`300`) i naciśnij Enter: w tym miejscu staje przegroda. |
| **Płyta pozioma** | Jej dolną lub górną ścianę: półka, przesunięcie w górę lub w dół od niej. |
| **Płyta czołowa** | Jej przednią lub tylną ścianę: cofnięte plecy albo front. |

Klikasz przez niebieski obrys: Lapin znajduje pod kursorem ścianę bryły prowadzącej, nawet za utworzonymi już panelami. Panele pionowe, poziome i przednie mają 18 mm grubości albo tyle, ile wynosi parametr **T** (lub **Thickness**) części, jeśli taki ma.

Panel **zatrzymuje się na utworzonych wcześniej panelach**, z którymi się styka: najpierw utwórz boki, wtedy dno i wierzch wejdą między nie, a plecy między całą czwórkę. Tak powstaje połączenie narożne — na styk, gdzie wcześniejszy panel przechodzi przez cały narożnik.

![Korpus zabudowany bokami, dnem, wierzchem, plecami cofniętymi o 10 mm i przegrodą](shots/studio-panels-carcass.webp)

Zmień panel ołówkiem w jego wierszu w przeglądarce:

- **Grubość** oraz to, jak **Stoi**: wewnątrz ściany, wyśrodkowany na niej czy na zewnątrz (drzwi).
- **Przesunięcie**: jak daleko od swojej ściany stoi (`10 mm` dla cofniętych pleców; ujemne wychodzi na zewnątrz).
- **Kończy się na**: panele, do których dochodzi na styk. Aby odwrócić połączenie, odznacz tutaj bok i zaznacz ten panel w formularzu boku. Pod dowolnym kątem koniec leży na ścianie drugiego panelu na całej grubości, a panel przechodzący dalej zamyka narożnik — także w narożniku ukośnym lub wewnętrznym (wklęsłym).
- **Na ucios z**: panele, z którymi schodzi się na ukos: oba są cięte płaszczyzną w połowie między nimi, pod dowolnym kątem i przy różnych grubościach. Zaznaczenie ustawia ucios na obu panelach naraz (jeden krok cofania) i zdejmuje ich połączenie na styk.
- **Cofnięte krawędzie**: lewa, prawa, przednia, tylna, dolna, górna — każda jako długość lub `=formula` (półka cofnięta o `20 mm` od przodu).
- **Aktywny**: wyłączony pomija panel w części, zestawieniach i IFC; **Tworzona, gdy** przyjmuje formułę z parametrów (`HasShelf`), więc jedna część może być szafką albo skrzynką szuflady.
- **Usłojenie wzdłuż**: krawędź panelu, wzdłuż której biegnie jego usłojenie (lewa, prawa, przednia, tylna, dolna lub górna krawędź). Pozostaje na tej krawędzi, gdy zmieniają się wymiary części, tekstura drewna podąża za nią, a lista formatek mierzy wzdłuż niej długość panelu. W kolumnie **Usłojenie** listy formatek panel ma opis *Wzdłuż dolnej krawędzi* (lub wybranej przez ciebie krawędzi). Puste: usłojenie ustawione jak na dowolnej płycie (Obróć usłojenie, sekcja **Płyta**).
- **Materiał** i nazwa. Rodzaj elementu ustawia się tak jak na każdej płycie.

**Usłojenie panelu** (wśród narzędzi paneli) wskazuje krawędź usłojenia w 3D: najedź na panel wstawionej części, a wzdłuż krawędzi najbliższej kursora pojawi się gruba bursztynowa strzałka z ciemną obwódką, rysowana ponad wszystkim, więc jest widoczna na każdym kolorze panelu; kliknij, aby usłojenie biegło wzdłuż niej. Każde kliknięcie to jeden krok cofania; **Esc** wyłącza narzędzie.

![Formularz panelu: jego grubość, przesunięcie, panele, na których się zatrzymuje, i cofnięte krawędzie](shots/studio-panels-form.webp)

Każda liczba może być formułą, a każdy panel jest wyliczany na nowo z bryły prowadzącej, więc zmiana **W**, **D** lub **H** (albo wartości wstawionego egzemplarza) przesuwa razem z nią każdy panel. Jeśli ściana, z której powstał panel, zniknęła (obrys prowadzący stracił bok), reszta części nadal jest budowana, a panel zostaje wymieniony w problemach części: wskaż mu inną ścianę albo go usuń. Bryły prowadzącej z utworzonymi z niej panelami nie można usunąć; najpierw ją wyłącz albo usuń jej panele. Panele są prawdziwymi płytami: mają materiał, IFC, ilości, usłojenie i trafiają na listę formatek.

## Powiąż część: własne szkice części


Część, której bryły zapisane są jako narożniki (`[W, D]`, `[W - L, L]`…), można zamienić w część z **jej własnymi szkicami**. W przeglądarce naciśnij **Zwiąż część więzami** pod Bryłami. Obrys każdej bryły staje się szkicem na swojej płaszczyźnie, a każdy narożnik jest utrzymywany poziomymi i pionowymi wymiarami przenoszącymi te same formuły, dzięki czemu część zachowuje dokładnie ten sam kształt i objętość co dotąd. Przeglądarka wymienia wtedy te szkice wraz z liczbą stopni swobody każdego z nich, a przycisk znika. Jest to jeden krok cofania.

![Przeglądarka po Powiąż część: szkice części, każdy w pełni powiązany](shots/studio-part-constrained.webp)


## Edycja szkicu części

Szkic części otwiera się na **tej samej planszy szkicu co każdy inny szkic w Lapin**:

- kamera 3D obraca się prostopadle do płaszczyzny szkicu i wraca po wyjściu;
- reszta części pozostaje wyblakła, a szkic rysowany jest na swojej płaszczyźnie: jego kształty pokolorowane według swobody (niebieskie swobodne, ciemne w pełni powiązane, czerwone w konflikcie), symbole więzów i wymiary;
- pasek na dole podaje nazwę szkicu, informuje, ile ma jeszcze **stopni swobody**, i zawiera narzędzia karty Rysunek, narzędzia więzów, **Zakończ szkic** i **Anuluj**;
- szkic należy do **części**, więc każdy jej obiekt podąża za nim po zakończeniu. Pokazywany jest z **domyślnymi** wartościami części: gdy ten obiekt ma własne wartości, komunikat mówi *Edycja części: wyświetlane wartości są domyślne*.

![Szkic części na planszy szkicu: kamera prostopadle do płaszczyzny, kształty, symbole i pasek](shots/studio-part-sketch.webp)

- **Rysuj i edytuj** poleceniami karty Rysunek: **Linia**, **Polilinia**, **Splajn**, **Prostokąt**, **Okrąg**, **Łuk**, **Elipsa**, **Odsuń**, **Utnij**, **Wydłuż**, **Zaokrąglij**, **Fazuj**, **Wymaż** oraz Przesuń, Kopiuj, Obróć, Lustro. Punkt umieszczony na istniejącym punkcie pozostaje z nim **wspólny** (przytrzymaj Ctrl, aby umieścić go swobodnie). Szkic części przyjmuje linie, polilinie, splajny, okręgi, łuki i elipsy: kreskowanie, tekst lub linia konstrukcyjna zostaną odrzucone przy zakańczaniu.
- **Więzy**: te same narzędzia co w szkicu na rzucie. Kliknij dwukrotnie wymiar, aby zmienić jego wartość, albo wpisz `=` i formułę z parametrów (`=W - 2*L`), albo `Nazwa = wartość`, aby utworzyć parametr. Zob. [Więzy szkicu](sketch-constraints.md).
- **Otwórz w 2D** pokazuje ten sam szkic na płasko; **Wróć do 3D** wraca.

![Linia narysowana narzędziem Linia z karty Rysunek na szkicu części](shots/studio-part-sketch-line.webp)

**Zakończ szkic** (albo **Esc**, gdy nie działa żadne polecenie) zapisuje szkic w części w **jednym kroku cofania**: każdy obiekt części podąża za nim, a istniejące już kształty zachowują swoją tożsamość. Jeśli szkicu nie da się zapisać (nie rozwiązuje się, bryła traci obrys), Lapin informuje dlaczego, a szkic pozostaje otwarty. **Anuluj** odrzuca to, co narysowano.

## Elementy należące do części

Część może zawierać **natywne elementy**: ściany, płyty, meble, urządzenia instalacyjne i wszystko inne, co stoi na kondygnacji. Zrób ławkę, włóż do części ścianę za nią, a każdy egzemplarz części będzie miał własną ścianę.

1. Wstaw obiekt części i narysuj lub wstaw elementy obok niego, na tej samej kondygnacji.
2. Zaznacz wstawioną część razem z elementami i wybierz **Studio → Dodaj do części**. Bez zaznaczonej wstawionej części i innych elementów powiadomienie powie, co trzeba zaznaczyć.
3. Elementy należą teraz do części: każdy inny egzemplarz części dostaje swoją własną kopię, ustawioną tak jak część.

![Ławka ze ścianą za nią, drugi obiekt obrócony i szerszy](shots/part-members-3d.webp)

**Edycja.** Otwórz Edytor części (**Tab**), a elementy można tam wskazywać i edytować dowolnym poleceniem: zmień grubość ściany, przesuń ją, nadaj jej typ. Zmiana zostaje zapisana z powrotem w części i dociera do każdej wstawionej części. Poza edytorem kliknięcie elementu części zaznacza część; jej Właściwości podają, która część go zawiera, wraz z przyciskiem **Edytor części**.

**Elementy w przeglądarce.** Przeglądarka ma sekcję **Elementy** wymieniającą każdy element z jego klasą. **Zaznacz** wybiera go, a **Puść** odłącza go: zostaje w tym obiekcie jako zwykły element i znika z pozostałych obiektów.

**Sterowanie.** Atrybut elementu może podążać za formułą z parametrów części: wybierz atrybut (na przykład `length` lub `height` ściany), wpisz formułę (`W`, `H / 2`) i naciśnij **Ustaw**; przycisk kosza je wyłącza. Przy `length = W` ściana jest tak długa, jak szeroka jest ławka, w każdym obiekcie, niezależnie od jego szerokości. Sterowana wartość podąża za swoją formułą.

![Przeglądarka: ściana w Elementach, jej długość sterowana przez W](shots/part-members-tree.webp)

**Co porusza się z częścią.** Przesuwanie, obracanie, odbijanie lustrzane, kopiowanie i usuwanie obiektu części zabiera jego elementy ze sobą. Część składająca się z samych elementów nie potrzebuje własnej bryły.

**W IFC.** Elementy są zapisywane jako ich własne klasy (IfcWall pozostaje IfcWall). Każdy jest częścią wstawionej części poprzez relację agregacji (`IfcRelAggregates`), a część z samych elementów zapisywana jest jako `IfcElementAssembly`. Ilości zliczane są raz, na elementach, nie powtórnie na części.

**Ograniczenia.** Połączenia ze ścianami spoza części nie są zachowywane przy przebudowie części. Nie można dodać elementu pochodzącego z pliku, bryły Studio, otworu ściany (wybierz jego ścianę, która go ze sobą zabierze) ani wstawionej części.

## Zapisz jako część i Rozbij część

Nie musisz zaczynać w Edytorze części. Modeluj na miejscu, bryłami, szkicami i elementami, a potem **zapisz to, co powstało, jako część**: wspornik narysowany jako płyta, słup i otwór staje się jedną wstawioną częścią, którą można wstawić ponownie, zmieniać jej parametrami i ująć w zestawieniu.

1. Zaznacz to, z czego składa się część: bryły Studio (razem z żywymi operacjami logicznymi, które je tną), zamknięte rysunki i natywne elementy.
2. Naciśnij **Studio → Części → Zapisz jako część**, wybierz **Zapisz jako część…** w menu prawego przycisku albo wpisz **SAVEPART** (z Rhino **Blok**).
3. Lapin pyta o **początek** części: kliknij punkt albo naciśnij <kbd>Enter</kbd>, aby wziąć najniższy narożnik zaznaczenia, na poziomie jego kondygnacji. Osie części są osiami modelu.
4. Okno **Zapisz jako część** pyta o **nazwę** i **klasę IFC** (pierwszej bryły) oraz wymienia wszystko, co zaznaczono, wraz z tym, czym się to staje. **Zachowaj oryginały** zostawia je tam, gdzie są, i umieszcza część nad nimi. Naciśnij **Zapisz jako część**.

![Okno Zapisz jako część: nazwa Wspornik, jego klasa oraz płyta, słup, wycięcie i otwór wymienione z tym, czym się stają](shots/save-as-part-dialog.webp)

Jedna wstawiona część stoi tam, gdzie było zaznaczenie, i jest zaznaczona. Cały krok to **jeden krok cofania**.

![Wspornik jako wstawiona część: jeden obiekt w modelu, zaznaczony](shots/save-as-part-3d.webp)

**Co czym się staje.**

- **Bryła Studio** staje się **bryłą** części. Wyciągnięcie lub obrót zachowuje swój przepis: jego szkic jest kopiowany do części razem z więzami, z głębokością lub kątem i jego krokami (zaokrąglenia, wydrążenia); prostopadłościan i walec stają się wyciągniętym szkicem, którym są. Lapin zachowuje przepis tylko wtedy, gdy część wychodzi z objętością bryły, z dokładnością do 1 mm³. **Żywa operacja logiczna** staje się operacją **Połącz**, **Wytnij** lub **Część wspólna** na bryle, na którą działała.
- **Zamknięty rysunek** z rolą **Otwór** staje się bryłą, która wycina. Każdy inny zamknięty rysunek staje się bryłą wyciągniętą o 0,5 m.
- **Natywny element** (ściana, płyta, mebel) staje się **członem** części, tak jak przy Dodaj do części; drzwi lub okno przychodzą ze swoją ścianą. Wymiary i teksty są pomijane.
- Każda inna bryła (siatka, SubD, przeciągnięcie, loft, kula, bryła naszkicowana na pochyłej płaszczyźnie) zostaje jako **bryła stała** ze swoich trójkątów: zachowuje kształt, ale żaden parametr jej nie steruje. Lapin wymienia je z nazwy po zakończeniu.

**GlobalId.** Wstawiona część przejmuje **GlobalId pierwszej bryły** (bryły, którą pozostałe tną lub z którą się łączą), więc pozostaje tym samym obiektem dla zestawień i IFC. Człony zachowują swoje. Pozostałe bryły znikają, tak jak kształty scalone przez Dodaj. Przy **Zachowaj oryginały** część dostaje nowy GlobalId.

**Odmowa z nazwą elementu.** Wstawiona część (otwórz ją zamiast tego w Edytorze części), element na innej kondygnacji niż pozostałe, operacja logiczna z czymś niezaznaczonym, otwarty rysunek, drzwi bez ściany: Lapin mówi, który, i niczego nie zmienia.

**Część ze szkicu** i **Dodaj do części** pozostają, z przyzwyczajenia i dla skryptów: na wstążce znajdują się pod strzałką przy **Zapisz jako część**, a **Część ze szkicu** nadal jest na karcie Rysunek.

### Rozbij część

**Studio → Części → Rozbij część** (albo **EXPLODEPART**, z Rhino **ExplodeBlock**, albo <kbd>EXPLODE</kbd> z zaznaczonymi wyłącznie wstawionymi częściami) zwraca część jako zwykłe rzeczy: jej bryły stają się **bryłami Studio** ze szkicami na płaszczyznach odniesienia tam, gdzie część je miała, a jej człony zwykłymi elementami. Sama część pozostaje w projekcie (**Studio → Części…**), gotowa do ponownego wstawienia. To **jeden krok cofania**.

![Rozbita część: płyta, słup, wycięcie i otwór znów są bryłami, każda zaznaczona](shots/save-as-part-exploded.webp)

## Modelowanie rzeźbiarskie i wyjście CNC

**Edytor części** zawiera grupę narzędzi **Rzeźba i CNC** do części ozdobnych i gotowych dla CNC:

- **Splot**: tworzy wielożyłowe skręcone liny, płaskie sploty lub rurowe plecionki koszykowe wzdłuż dowolnej krzywej 3D lub szkicu, ze skokiem, amplitudą, profilem i kierunkiem (S/Z) sterowanymi formułami.
- **Rzeźbienie**: przeciąga profil frezu V, kulistego, walcowego lub dłuta o zmiennej głębokości (płynne wejście i wyjście), aby rzeźbić żłobki i ornamenty, a także, opcjonalnie, narożne podcięcia 2.5D CNC typu dogbone/T-bone na wyciągniętych szkicach.
- **Płaskorzeźba**: zamienia dowolną mapę wysokości PNG (8- lub 16-bitową) w szczelną płaską lub walcową płaskorzeźbę z zanikiem przy brzegu i wygładzaniem. Gdy zainstalowane jest rozszerzenie map głębi (`@lapin/sdk` `addDepthProvider`), przycisk **Utwórz mapę głębi** zamienia fotografię w mapę wysokości lokalnie.
- **Deformuj** (`Bend`, `Twist`, `Taper`) i **Przepływ** (`Flow along curve`): deformują lub owijają dowolną bryłę rzeźbiarską wzdłuż krzywej z zachowaniem szczelności.
- **Kalka**: zamienia zamknięte kontury z referencyjnego PNG bezpośrednio w edytowalny szkic części.
- **CNC**: sprawdza podcięcia 3-osiowe pionowe (`-Z`), ciasne narożniki wewnętrzne, cienkie ścianki i odpad półfabrykatu; eksportuje binarne **STL**, **3MF** (milimetry, Z w górę, początek G54) i **16-bitowe mapy wysokości PNG**; dzieli zbyt duże części na **kafle wielkości stołu z otworami na kołki ustalające**; albo **tnie** bryłę na warstwy arkuszowe 2.5D jako zagnieżdżony **DXF**.

## Dokąd dalej

Strona Studio opisuje modelowanie brył, a strona Rodziny działanie menedżera części, wstawianie oraz Tworzenie części ze szkicu. Szkice w części są utrzymywane za pomocą **więzów** i wymiarów: zob. [Więzy szkicu](sketch-constraints.md).
