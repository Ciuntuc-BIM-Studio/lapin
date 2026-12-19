---
title: Rodziny
order: 86
summary: Rodziny są teraz częściami — Twoimi własnymi obiektami z parametrami, takimi jak stół, szafka czy ławka — zarządzanymi w Studio → Części…, wstawianymi jak każdy element i eksportowanymi jako wybrana przez Ciebie klasa IFC.
---

## Rodziny to teraz części

To, co dawniej było **rodziną**, jest teraz **częścią**. Projekt zapisany z rodzinami otwiera je jako części o tych samych nazwach, wartościach i identyfikatorach, a wstawione z nich obiekty pozostają na swoich miejscach. Każdy narożnik będący wzorem zależnym od parametrów staje się własnym szkicem części z jej wymiarami jako więzami, dzięki czemu część edytuje się bezpośrednio w **Edytor części**: zaznacz jej obiekt i naciśnij **Tab** (zobacz stronę [Części](studio-parts.md)). Starsze pliki **`.lapinfamily`** nadal są odczytywane i trafiają do projektu jako części.

Część to obiekt, który definiujesz raz i wstawiasz tyle razy, ile potrzebujesz. Ma **parametry** (szerokość, wysokość, parametr tak/nie dla półki) oraz **bryły**, z których każda jest zamkniętym szkicem wyciągniętym na zadaną głębokość, a ponadto może zawierać **elementy**, takie jak ściany czy meble (zobacz Części). Każdy wstawiony obiekt zachowuje własne wartości i podąża za częścią, gdy ją zmieniasz. Część należy do projektu; aby używać jej w innych projektach, zapisz ją w bibliotece (poniżej).

## Studio → Części…

**Studio → Części…** otwiera [Katalog wstawiania](interface.md#the-place-catalogue) na częściach, aby wstawić jedną z nich; jego przycisk **Części…** otwiera menedżer: listę części w projekcie wraz z liczbą obiektów, które z każdej z nich korzystają.

![Okno Części: części projektu, a dla wybranej z nich jej nazwa, klasa i przyciski](shots/parts-dialog.webp)

- **Nowa** tworzy prostopadłościan z parametrami W, H i D, gotowy do edycji.
- **Nazwa**: wpisz nową nazwę i naciśnij Enter. **Klasa IFC** określa, jako co obiekt jest eksportowany: Zastępczy element budowlany (domyślnie), Element wyposażenia, Słup, Belka, Element prętowy, Płyta, Strop, Ściana, Element końcowy instalacji i inne. Reszta definicji pozostaje bez zmian.
- **Otwórz w edytorze części** zamyka okno dialogowe, przełącza na widok 3D i otwiera część w Edytorze części, gdzie edytuje się jej szkice, bryły, kroki, parametry i elementy. Gdy część nie ma jeszcze żadnego obiektu w modelu, jest edytowana na obiekcie tymczasowym, który znika po zamknięciu edytora; w modelu nic po nim nie zostaje.
- **Umieść na rzucie**, **Eksportuj…**, **Zachowaj na tym komputerze** i **Usuń** znajdują się poniżej; usunięcie jest blokowane, dopóki w projekcie stoją obiekty danej części.
- **Importuj…** wczytuje plik `.lapinpart` lub starszy `.lapinfamily` poprzez podgląd importu.

Parametry, bryły i ich wzory nie są już tutaj edytowane w tabeli: znajdują się w przeglądarce oraz w Parametrach Edytora części (zobacz Części). Komórka nadal przyjmuje liczbę albo wzór oparty na parametrach, na przykład `W - 0.04`, `H / 2` czy `2 * T`, a warunek **Tworzona, gdy** przy bryle nadal wyłącza ją warunkowo (`HasShelf` albo porównanie takie jak `W > 1.2`).

## Wstawianie obiektów

**Studio → Część** wstawia obiekt: wybierz część na pasku i kliknij na rzucie. **R** obraca ją o ćwierć obrotu, **M** odbija ją lustrzanie, a przyciski na pasku robią to samo. Zarys obiektu narysowany liniami podąża za kursorem na rzucie, obrócony i odbity zgodnie z ustawieniem na pasku oraz tak szeroki, jak określają wartości na pasku. Pasek zawiera również po jednym polu dla każdego parametru: wpisz wartość dla kolejnego obiektu albo zostaw puste, aby użyć wartości samej części. **Edytuj…** otwiera część w menedżerze. **Umieść na rzucie** w menedżerze uruchamia to samo narzędzie.

![Zarys stołu przy kursorze, obrócony o ćwierć obrotu](shots/part-place-ghost.webp)

![Pasek narzędzia Część: wybór części, obrót, odbicie i wartości](shots/part-place-bar.webp)

Obiekt można przesuwać, obracać, odbijać lustrzanie, kopiować i usuwać jak każdy inny element. Jest zapisywany na kondygnacji, na której został wstawiony. Stare nazwy narzędzi (**Rodzina**, **Rodziny…**) nadal działają w skrótach klawiaturowych, szybkich narzędziach i zapisanych układach interfejsu.

## Właściwości obiektu

Zaznacz obiekt, aby zobaczyć sekcję **Część** w jego właściwościach. Pokazuje ona część i jej klasę IFC, a **Części…** otwiera na niej menedżer; przycisk **Edytor części** poniżej (lub klawisz **Tab**) otwiera edytor. Pod spodem sekcja **Parametry** wymienia wyłącznie te parametry, które część **udostępnia**: parametr egzemplarza to pole dla tego konkretnego obiektu (puste pole oznacza wartość części; wpisz wartość, aby nadać obiektowi własną, wyczyść je, aby wrócić do wartości części), parametr typu jest tylko do odczytu, a parametr pochodny pokazuje swój wzór. Gdy zaznaczonych jest kilka obiektów tej samej części, wartość ustawia się na wszystkich naraz. Część posiadająca zdefiniowane rozmiary ma tam listę wyboru **Rozmiar**, dostępną także na pasku podczas wstawiania. Zobacz [Części](studio-parts.md), aby dowiedzieć się, jak skonfigurować parametry. Poniżej znajdują się własne pola obiektu: **Obrót**, **Wysokość nad kondygnacją** oraz **Odbicie lustrzane**.

![Właściwości obiektu: własna szerokość, wyłączona półka, wartości części na szaro](shots/part-properties.webp)

![Obiekty stołów w 3D, stojące w domu](shots/part-3d.webp)

Części nie można usunąć, dopóki w projekcie stoją jej obiekty: najpierw usuń obiekty.

## Utwórz część ze szkicu

Narysuj zamknięte obrysy na rzucie, przekroju lub elewacji narzędziami Rysunek (zamknięte polilinie, prostokąty i okręgi), zaznacz je i wybierz **Utwórz część ze szkicu…** w grupie **Część** na karcie Rysunek albo z menu prawego przycisku myszy. Okno dialogowe pyta o **nazwę**, **głębokość** oraz **klasę IFC**. Obrysy z rzutu leżą płasko, a z przekroju lub elewacji stoją pionowo. Przy włączonej opcji **Szerokość, wysokość i głębokość jako parametry** część otrzymuje parametry `W`, `H` i `D`, a prawe i górne narożniki obrysu podążają za `W` i `H`, dzięki czemu całość się rozciąga. Rysunek roboczy pozostaje na swoim miejscu. Nowa część zostaje wybrana w menedżerze; **Otwórz w edytorze części** otwiera jej szkic, utworzony z Twojego obrysu i powiązany więzami.

![Utwórz część ze szkicu: nazwa, głębokość i klasa IFC](shots/part-from-sketch.webp)

![Nowa część w trybie edycji: jej szkic należy bezpośrednio do części](shots/part-from-sketch-tree.webp)

## Pliki i biblioteki

Część eksportuje się jako plik **`.lapinpart`** (**Eksportuj…**) i wczytuje z powrotem przez **Importuj…**; pliki `.lapinfamily` utworzone w starszej wersji również są odczytywane. **Zachowaj na tym komputerze** zachowuje kopię, którą **Biblioteka** udostępnia w każdym projekcie (**Zapisz w bibliotece** w Edytorze części robi to samo). W aplikacji desktopowej lista **Foldery firmy** w oknie dialogowym pokazuje części z folderów Twojej firmy; kliknięcie dodaje jedną do projektu, a **Zapisz w folderze firmy…** zapisuje wybraną część w folderze z prawem zapisu. Zobacz *Foldery firmowe w oknach bibliotek* na stronie Interfejs.
