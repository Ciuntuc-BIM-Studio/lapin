---
title: Bryły tnące
order: 88
summary: Bryła tnąca to bryła ujemna, która nawierca, frezuje lub nacina pozostałe części swojego zespołu, tak jak drzwi wycinają otwór w ścianie. Półka regulowana wstawiona do szafki nawierca własne otwory pod podpórki, które podążają za wymiarami szafki.
---

## Czym jest bryła tnąca

**Bryła tnąca** to bryła odbierająca materiał. Tnie pozostałe części **swojego zespołu**, czyli grupy, w której się znajduje (egzemplarz komponentu także jest grupą). Tnie wyłącznie części, do których sięga, i nigdy niczego poza swoją grupą. Drzwi wycinają otwór w swojej ścianie w ten sam sposób.

- Część może mieć **bryły tnące**: otwory pod podpórki półek, wpust pod plecy szafki, wycięcie, otwór pod puszkę zawiasu.
- Całą bryłę Studio lub wstawioną część można uczynić bryłą tnącą w jej Właściwościach.
- Wycięcie przeliczane jest na nowo przy każdej zmianie. Przesuń szafkę, zmień jej wysokość lub grubość płyt albo usuń bryłę tnącą, a płyty podążą za zmianą. Płyty zachowują swoją tożsamość (swoje GlobalId).
- Bryła tnąca rysowana jest jako **duch**: jej pomarańczowe krawędzie, bez ścianek, widoczne przez płyty, które tnie, przy każdej jakości wyświetlania. **Widok → Bryły tnące** ukrywa duchy w 3D i pokazuje je ponownie; ukryte nadal tną i nic nie zostaje usunięte. Nie są zliczane w ilościach, kolizjach ani masie modelu i nie są eksportowane jako elementy.

## Części szafek w Lapin

Biblioteka zawiera trzy części i jeden zestaw, gotowe do użycia. Ich wymiary są orientacyjne (system 32 mm: otwory o średnicy 5 mm i głębokości 12 mm, odsunięte o 37 mm od przedniej i tylnej krawędzi, w rozstawie co 32 mm). Zmień je na własne.

| Część | Czym jest |
|---|---|
| **Korpus szafki** | Dwa boki, dno i wieniec górny między nimi oraz plecy osadzone między bokami. Szerokość, głębokość, wysokość, grubość płyty i grubość pleców to parametry. |
| **Otwory pod podpórki półek** | Bryła tnąca: dwa rzędy otworów wzdłuż każdego boku korpusu, do którego została wstawiona, od wysokości pierwszego otworu do ostatniego otworu pod wieńcem górnym, co rozstaw otworów. |
| **Półka regulowana** | Półka na czterech podpórkach między bokami, wraz ze swoimi otworami pod podpórki: pełne rzędy w systemie 32 mm albo tylko jej własne cztery. |
| **Szafka z półką regulowaną** | Zestaw: korpus wstawiony od razu z włożoną półką regulowaną. |

Otwory pod podpórki oraz półka regulowana **podążają za korpusem**: ich szerokość, głębokość, wysokość i grubość płyty pochodzą z korpusu, więc otwory zawsze znajdują się w bokach, niezależnie od rozmiaru szafki.

## Szafka z półką regulowaną krok po kroku

1. Otwórz kartę **Biblioteka** w przeglądarce projektu, wybierz **Z bibliotek** i wpisz `shelf` w polu wyszukiwania (albo wybierz źródło **Lapin**).

   ![Części szafek Lapin w Bibliotece](shots/cutter-library.webp)

2. Naciśnij przycisk pinezki (**Umieść**) na pozycji **Szafka z półką regulowaną**. Lapin dodaje korpus i półkę do projektu i daje korpus do ręki. **R** obraca go o ćwierć obrotu, a **M** odbija lustrzanie.
3. Kliknij na rzucie (lub na podłożu w 3D) miejsce, w którym ma znaleźć się przedni lewy narożnik szafki. Korpus zostaje wstawiony z umieszczoną półką w jednym kroku. Naciśnij raz **Ctrl+Z**, aby usunąć oba naraz.
4. Spójrz na niego w 3D. Otwory pod podpórki biegną w górę po wewnętrznej stronie obu boków, a półka opiera się na otworze najbliższym jej wysokości. Otwory są nawiercone wyłącznie w bokach, nigdy w dnie, wieńcu górnym ani plecach.

   ![Szafka z półką regulowaną: otwory pod podpórki nawiercone w obu bokach](shots/cutter-cabinet.webp)

   Z bliska każdy otwór jest wycięty w boku, otoczony pomarańczowym duchem bryły tnącej:

   ![Otwory w prawym boku z bliska](shots/cutter-holes.webp)

   ![Otwory w lewym boku z bliska](shots/cutter-holes-left.webp)

5. Zaznacz korpus i zmień jego **Wysokość** (H) lub **Grubość płyty** (T) we Właściwościach. Rzędy otworów wydłużają się lub skracają wraz z wysokością i przesuwają się z wewnętrznymi powierzchniami boków. Półka zwęża się, gdy boki stają się grubsze.

   ![Ta sama szafka wyższa, z grubszymi płytami: otwory podążyły za zmianą](shots/cutter-cabinet-taller.webp)

6. Zaznacz półkę (kliknij dwukrotnie szafkę, aby otworzyć jej grupę, a następnie kliknij półkę). Jej Właściwości zawierają **Wysokość półki**. Przy pełnych rzędach półka przeskakuje do najbliższego otworu, co 32 mm. Wyłącz **Pełne rzędy (system 32 mm)**, aby nawiercić tylko cztery otwory pod półką.

   ![Właściwości półki: sekcja Bryła tnąca, co tnie i za czym podąża](shots/cutter-properties.webp)

## Wstawianie półki lub otworów pod podpórki do szafki

Wstawka to część z bryłą tnącą albo część podążająca za korpusem. Wchodzi do szafki tak, jak drzwi wchodzą w ścianę:

1. W Bibliotece naciśnij **Umieść** na **Półka regulowana** (lub **Otwory pod podpórki półek**).
2. Kliknij **wewnątrz** obrysu szafki na rzucie. Półka przejmuje położenie, obrót i wymiary szafki, dołącza do jej grupy i nawierca swoje otwory. Kliknięcie poza każdą szafką umieszcza ją samodzielnie, o czym Lapin informuje.

Dodaj tyle półek, ile chcesz: każda nawierca własne otwory. Aby przenieść umieszczoną już półkę do innej szafki, użyj **Wstaw do** w jej Właściwościach.

## Sekcja Bryła tnąca we Właściwościach

Każda bryła Studio i wstawiona część ma sekcję **Korpus tnący**:

- **Zrób z niego korpus tnący** / **Tnie swój zespół**: cały obiekt staje się bryłą tnącą lub przestaje nią być. Część, której bryły są bryłami tnącymi, wyświetla *Bryły tnące tej części tną jej zespół*.
- **Zespół**: grupa, w której tnie, oraz ile części ma ta grupa.
- **Tnie**: co tnie teraz. **Cięty przez**: na przeciętej części jej bryły tnące, każda z przyciskiem do jej zaznaczenia.
- **Tylko**: części zespołu, które może ciąć. Gdy nic nie jest zaznaczone, tnie wszystko, do czego sięga.
- **Korpusy o nazwie**: słowo, które muszą mieć w swojej nazwie, nazwie swojej części, nazwie materiału lub klasie bryły cięte przez nią. Otwory pod podpórki z Lapin tną wyłącznie bryły o nazwie *side*.
- **Podąża za**: wartości, które wstawka przejmuje ze swojego korpusu.
- **Wstaw do**: korpusy, do których ta wstawka może trafić.

## Własne bryły tnące

W **Edytor części** dowolna bryła może być bryłą tnącą. Wybierz **Operacja: Bryła tnąca (tnie zespół)** podczas wyciągania, obrotu, przeciągania lub loftu. Przeglądarka oznacza ją jako *Bryła tnąca*, a własna objętość części jej nie zlicza. Kroki działają na niej jak na każdej bryle. Otwory pod podpórki z Lapin to pojedynczy okrąg wyciągnięty jako bryła tnąca, a następnie powielony w szyku w górę boku, na drugi bok i do tylnego rzędu.

Aby wstawka podążała za swoim korpusem, otwórz menu **⋯** parametru i włącz **Podąża za zespołem**. Nadaj parametrowi ten sam klucz co parametrowi korpusu (W, D, H, T). Gdy wstawiona część stoi w grupie, pobiera tę wartość z pierwszej wstawionej części grupy, która sama za niczym nie podąża. Wartość wpisana bezpośrednio na wstawionej części nadal ma pierwszeństwo.

Zwykłe bryły Studio też działają. Narysuj walec, zgrupuj go z płytami, które ma nawiercać, i zaznacz **Zrób z niego korpus tnący**.

## W IFC

Każda część przecięta przez bryłę tnącą zapisywana jest w całości. Każde wycięcie staje się elementem **IfcOpeningElement**, który wycina otwór w części (IfcRelVoidsElement), tak jak w ścianie wycina go otwór drzwi. Jego GlobalId jest taki sam przy każdym eksporcie. Sama bryła tnąca nie jest zapisywana. Półka z otworami pod podpórki zapisywana jest wyłącznie jako jej płyta.

## Ograniczenia

- Cięte są wyłącznie bryły Studio i wstawione części: ściany, stropy i zabudowa z karty Wnętrza nie są cięte.
- Grupy się nie zagnieżdżają, więc wstawka dołącza do grupy korpusu zamiast zachowywać własną grupę.
- Przesunięcie samego korpusu wewnątrz jego grupy zostawia półki tam, gdzie były. Przesuwaj całą grupę.
- Ducha części mającej własną bryłę (otworów półki) nie można jeszcze ukryć osobno: Widok → Bryły tnące ukrywa naraz duchy wszystkich brył tnących.
