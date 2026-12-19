---
title: Sufity podwieszane
order: 41
summary: Podwieś sufit podwieszany w pomieszczeniu, wybierz ruszt z płytkami lub ciągłą płytę gipsowo-kartonową, umieść w jego polach panele świetlne i nawiewniki oraz policz je.
---

Sufit podwieszany wisi pod stropem powyżej, na ustawionej przez ciebie wysokości. Rysuje się go nad obrysem lub nad pomieszczeniem, a jego **typ** określa, jak jest zbudowany: płytki ułożone na widocznym ruszcie albo ciągła płyta gipsowo-kartonowa. Panele świetlne i nawiewniki siedzą w polach rusztu, a zestawienia ilości je zliczają.

## Rysowanie sufitu

Narzędzia znajdują się w **Wnętrza → Sufit podwieszany**:

- **Sufit podwieszany** (<kbd>CG</kbd>) rysuje sufit po obrysie: kliknij jego narożniki, a następnie ponownie pierwszy z nich lub naciśnij <kbd>Enter</kbd>.
- **Sufit podwieszany w pomieszczeniu** wypełnia kliknięte pomieszczenie, podążając za jego obecnym obrysem między licami ścian: linia podziału pomieszczeń ogranicza go tak jak ściana, więc sufit kliknięty w jednym z dwóch pomieszczeń rozdzielonych linią pokrywa tylko to pomieszczenie. W tym miejscu musi znajdować się pomieszczenie ([Pomieszczenia](rooms.md)); jeśli go nie ma, Lapin o tym informuje.

Gdy którekolwiek z tych narzędzi jest włączone, panel właściwości pokazuje **Nowy element** z typem sufitu do ułożenia, który wybierasz przed kliknięciem. Sufit trafia na aktywną kondygnację i wisi tak, jak umieszcza go jego typ: domyślnie tuż pod stropem powyżej (o wartość **Głębokość przestrzeni międzysufitowej** swojego typu poniżej niego) albo 2700 mm nad poziomem, gdy powyżej nie ma stropu. Zaznacz sufit, a jego właściwości pokażą jego **Typ sufitu** oraz **Wysokość** nad kondygnacją; oba zmieniasz w tym miejscu, a uchwyty w narożnikach zmieniają kształt obrysu.

**Mierzone od.** Sufit umieszczony w pomieszczeniu można mierzyć od wykończonej podłogi pomieszczenia zamiast od kondygnacji: **wykończona podłoga pomieszczenia** w jego właściwościach. Jego wysokość jest wtedy liczona nad podłogą pomieszczenia, tak jak **Wysokość** ścian wykończenia pomieszczenia, więc przy pomieszczeniu podniesionym przez **Odsunięcie dolne** oba odczytują tę samą podłogę.

Pomieszczenie może przyjąć swój sufit podwieszany jako swój sufit (wysokość sufitu wykończonego, kubatura, wykończenie ścian aż do sufitu): ustaw **Sufit** pomieszczenia na **sufit podwieszany** ([Pomieszczenia](rooms.md#a-rooms-properties)).


**Przesuwanie lub obracanie rusztu.** Ruszt zaczyna się domyślnie o pół pola od środka obrysu, dzięki czemu przycięte płytki przy krawędziach wychodzą równo. Aby ułożyć go inaczej bez ruszania obrysu, zaznacz sufit: na rzucie jeden uchwyt stoi w początku rusztu (narożnik jego pól), a drugi o jedno pole wzdłuż rusztu. Przeciągnij pierwszy, a ruszt przesunie się razem z nim; przeciągnij drugi wokół pierwszego, a ruszt obróci się wokół niego. Właściwości przechowują to samo jako liczby: **Początek rusztu X**, **Początek rusztu Y** i **Obrót rusztu** (stopnie, dodatkowo ponad obrót typu); **Wyśrodkuj ruszt** przywraca początek w domyślne miejsce, a **Ruszt według obrotu typu** wyłącza własny obrót. Każda zmiana to jeden krok cofania, a panele świetlne i nawiewniki zostają w swoich polach.

![Ruszt sufitu przesunięty uchwytem początku, przy niezmienionym obrysie](shots/ceiling-grid-origin.webp)

Po narysowaniu sufit za niczym nie podąża: jeśli przesuniesz ścianę, przesuń też narożniki sufitu.

## Typy sufitów

**Wnętrza → Typy sufitów** (lub **Typy sufitów…** we właściwościach sufitu) wymienia po lewej stronie typy projektu wraz z liczbą sufitów używających każdego z nich. Wybierz jeden, aby go edytować, albo zacznij od **Nowy sufit rastrowy** lub **Nowy sufit z płyty g-k**. **Zapisz typ** zmienia od razu każdy sufit tego typu; **Umieszczaj tym typem** sprawia, że narzędzia układają go od tej pory. Projekt otrzymuje swój pierwszy typ, sufit rastrowy, gdy rysujesz pierwszy sufit.

![Okno dialogowe Typy sufitów: płytka, ruszt i wieszaki sufitu rastrowego](shots/ceilings-types.webp)

**System** wybiera sposób budowy:

- **Płytki na widocznym ruszcie.** Domyślnie **Sufit rastrowy 600×600**: płytki kładzione na ruszcie z teowników.
  - **Szerokość płytki** i **Długość płytki** (600 × 600), **Grubość** (15 mm), **Materiał** i **Kolor** płytki.
  - **Ruszt**: **Szerokość stopki** (24 mm) i **Wysokość** (38 mm) teowników, **Obrót (°)** całego rusztu, **Materiał rusztu** i **Kolor rusztu**. Teowniki biegną w obu kierunkach wzdłuż każdej linii pola, z kątownikiem przyściennym wokół krawędzi sufitu.
  - **Wieszaki do konstrukcji**, w **Rozstawie wieszaków** (1200 mm): pręty od teowników aż do góry kondygnacji.
- **Płyta gipsowo-kartonowa, ciągła.** Domyślnie **Sufit z płyty g-k** to jedna płyta o obrysie sufitu, grubości 12,5 mm, bez rusztu i bez wieszaków. Jej szerokość i długość modułu nadal wyznaczają pola, których używają oprawy i nawiewniki.
  - Jej **Grubość** sięga do 1000 mm (wcześniej zatrzymywała się na 100 mm), więc w jednym suficie mieści się gruba płyta lub gruba warstwa izolacji.
  - **Warstwy** nadają mu układ warstwowy zamiast pojedynczej płyty: na przykład izolację nad płytą. Warstwy są wymienione od góry do dołu, przy czym ostatnia to spód sufitu, każda ze swoim **Materiałem**, **Grubością**, oznaczeniem **Rdzeń** (warstwa nośna sufitu, domyślnie płyta) i **Kategorią**; **Warstwa** dodaje jedną na górze, strzałki przesuwają warstwę, a kosz ją usuwa. **Suma** to grubość sufitu, do 1000 mm. Każda warstwa jest własną bryłą w 3D, jest cięta i kreskowana według swojego materiału w przekrojach oraz mierzona osobno (powierzchnia i objętość) w zestawieniach i przedmiarach; IFC przenosi zestaw warstw typu i przypisanie go do każdego sufitu. Odznacz **Warstwy**, aby wrócić do pojedynczej płyty.

**Umieszczany** ustawia, gdzie wisi nowy sufit tego typu po wstawieniu: **Pod stropem powyżej**, z wierzchem o **Głębokość przestrzeni międzysufitowej** poniżej spodu stropu (0: tuż pod nim), inaczej na **Wysokość bez stropu powyżej** (2700) nad kondygnacją; albo **Nad wykończoną podłogą**, na swojej **Wysokość nad wykończoną podłogą**, mierzonej od podłogi pomieszczenia, w którym został umieszczony. Raz umieszczony sufit zachowuje swoją wysokość: zmień ją w jego właściwościach.

**W polach** wybiera kolory paneli świetlnych i nawiewników.

Ruszt jest wyśrodkowany na suficie, więc płytki przycięte przy krawędziach wychodzą równe po obu stronach. Obróć ruszt jego parametrem **Obrót (°)**, a pola obrócą się wokół środka sufitu.

## Panele świetlne i nawiewniki

**Panel świetlny** i **Nawiewnik**, obok narzędzi sufitu, wstawiają element w kliknięte pole. Element zajmuje całe pole: płytka w tym miejscu ustępuje, panel świetlny je wypełnia, a nawiewnik jest płytą z kwadratową skrzynką/króćcem. Pole przecięte krawędzią sufitu nie przyjmuje żadnego elementu (Lapin o tym informuje). Kliknięcie pola z elementem za pomocą drugiego narzędzia zamienia go.

Aby wypełnić sufit jednym ruchem, zaznacz go i w sekcji **Rozmieść** jego właściwości ustaw **Co** *n* **pól**, a następnie naciśnij **Panele świetlne** lub **Nawiewniki**. Każde z tych poleceń wstawia jeden element swojego rodzaju co *n*-te pełne pole, w obu kierunkach, i zastępuje elementy tego rodzaju ułożone wcześniej. Panele świetlne zaczynają się jedno pole od narożnika, a nawiewniki w samym narożniku, więc przy tym samym *n* trafiają do różnych pól. **Wyczyść** usuwa wszystkie oprawy i nawiewniki.

Panel właściwości zlicza panele świetlne i nawiewniki.

![Właściwości sufitu: jego typ, wysokość i elementy w polach](shots/ceiling-properties.webp)

![Sufity rastrowe z panelami świetlnymi i nawiewnikami, w 3D](shots/ceilings-3d.webp)

Widziane od dołu w 3D: sufit rastrowy 600 × 1200 z panelem świetlnym i nawiewnikiem co trzecie pole oraz sufit z płyty g-k z panelami świetlnymi w sąsiednim pomieszczeniu:

![Sufit rastrowy widziany od dołu, z panelami świetlnymi i nawiewnikami](shots/ceilings-grid-3d.webp)

## Na rzutach

Na rzucie sufit rysowany jest jako obrys tego, co leży nad cięciem, podobnie jak inne elementy nad głową, jeśli styl widoku pokazuje elementy nad cięciem (**Widok → Ustawienia widoku**). Aby zobaczyć sufity od dołu, ustaw w **Widok → Ustawienia widoku** parametr rzutu **Widziany od** na **dołu (rzut sufitu)**: jest to rzut sufitów podwieszanych. Zobacz [Widoki](views.md).

**Zaznaczanie sufitu na rzucie.** Na rzucie sufitu kliknięcie dowolnego miejsca wewnątrz obrysu sufitu zaznacza sufit, nie tylko jego krawędź: to, co jest przecięte lub narysowane na nim (ściana, słup, symbol panelu świetlnego), brane jest jako pierwsze, a obszar pomieszczenia lub płyta stropowa pod nim idzie po suficie. Na rzucie podłogi obszar sufitu jest ostatnią rzeczą, jaką bierze kliknięcie, więc kliknięcie w pomieszczeniu zaznacza pomieszczenie; aby wziąć tam sufit, naciśnij <kbd>Tab</kbd> ze wskaźnikiem nad nim (podświetla kolejny element pod wskaźnikiem, <kbd>Shift</kbd> <kbd>Tab</kbd> poprzedni, a kliknięcie zaznacza podświetlony element: zobacz [Interfejs](interface.md)).

![Sufity na rzucie sufitów](shots/ceilings-plan.webp)

## Ilości i IFC

Zaznacz sufit, a jego **Ilości** wymieniają:

- **powierzchnię brutto** i **netto** (obrysu) oraz grubość, jako ilości okładziny IFC;
- **obwód**;
- **pełne płytki** (pełne pola sufitu rastrowego minus te zajęte przez oprawy i nawiewniki; płytki docinane nie są zliczane);
- **panele świetlne** i **nawiewniki**.

**Realizacja → Przedmiar** sumuje sufity według typu, a kosztorys porządkuje je pod wykończeniami ([Zestawienia](schedules.md), [Kosztorys](cost.md)).

W IFC sufit jest elementem **IfcCovering** o predefiniowanym typie **CEILING**, należącym do typu **IfcCoveringType** (jego typ sufitu), z jego płytkami, rusztem, wieszakami, panelami świetlnymi i nawiewnikami jako geometrią okładziny. Panele i nawiewniki nie są osobnymi elementami IFC.

**Wykończenie sufitu** pomieszczenia ([Pomieszczenia](rooms.md)) to coś innego: warstwy ułożone pod stropem. Sufit podwieszany służy do systemu podwieszanego z oprawami i nawiewnikami; użyj wykończenia, gdy potrzebna jest tylko powłoka na stropie.
