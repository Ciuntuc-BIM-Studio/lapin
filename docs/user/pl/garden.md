---
title: Ogród i małe gospodarstwo (eksperymentalne)
order: 52.2
summary: Funkcja eksperymentalna. Grządki ogrodowe, rzędy upraw i poletka polowe obsiane roślinami popularnymi w Rumunii, tunele foliowe i proste szklarnie nad nimi, liczone i rysowane na rzucie oraz w 3D. Wartości orientacyjne, bezpłatnie i niekomercyjnie.
---

> **Funkcja eksperymentalna.** Pierwszy etap większego planu (kalendarz, słońce i gleba, sąsiedztwo roślin, woda, plon): jej wartości i działanie będą się zmieniać. Każda wartość dotycząca uprawy i szklarni jest **orientacyjna**: sprawdź ją dla swojego miejsca, odmiany i dostawcy oraz dostosuj. Szklarnia w tym miejscu **nie stanowi projektu konstrukcyjnego**: sprawdź jej szkielet, zakotwienie i pokrycie pod kątem obciążeń wiatrem i śniegiem na Twojej działce. Funkcja udostępniana bezpłatnie i bez celu komercyjnego.

Grupa **Ogród** na karcie **Zagospodarowanie** pozwala narysować na działce ogród lub małe gospodarstwo: grządki, rzędy i pola obsiane uprawami oraz stojące nad nimi tunele foliowe i szklarnie. Lapin na bieżąco liczy z tego, co narysowano, liczbę roślin, powierzchnie i termin pierwszego zbioru, a dla szklarni także pałąki, folię, płyty oraz kotwy.

![Ogród: grządki w strefach, rząd pomidorów, pole kukurydzy i tunel foliowy wypełniony grządkami](shots/garden-plan.webp)

## Grządki, rzędy i pola

- **Grządka ogrodowa** (GD): jej obrys, obsiany rzędami w poprzek wybraną uprawą.
- **Rząd uprawy** (GW): ścieżka z jedną uprawą wzdłuż niej, w jednym lub kilku rzędach obok siebie.
- **Pole uprawne** (GF): obrys obsiany uprawą polową (kukurydzą, ziemniakami, pszenicą).

Gdy narzędzie jest włączone, panel Właściwości pokazuje uprawę, którą sieje. Grządka jest obsiewana rzędami wzdłuż jej najdłuższego boku albo w zadanym kierunku (**Kierunek rzędów**), z odsunięciem o pół rozstawy od krawędzi, mieszcząc tyle roślin, ile zmieści się przy rozstawie rośliny w rzędzie i między rzędami.

Grządkę można podzielić na **strefy** ułożone obok siebie: każda strefa ma swoją uprawę, swój udział w szerokości grządki oraz własną rozstawę albo rozstawę swojej uprawy. **Podniesienie** unosi grządkę podwyższoną i rysuje pod roślinami warstwę ziemi. **Data sadzenia** wyznacza termin pierwszego zbioru (data plus liczba dni do zbioru danej uprawy). **Ziarno losowania** to wariant rozmieszczenia na grządce: ta sama wartość zawsze rozkłada rośliny identycznie, a inna lekko przesuwa pojedyncze rośliny, nigdy nie zmieniając ich liczby.

![Strefy grządki, jej rośliny oraz termin pierwszego zbioru](shots/garden-bed-properties.webp)

Rośliny stoją na terenie (zob. [Teren i jego dane](site.md)), a jeśli go nie ma — na kondygnacji. Przeciągaj uchwyty na obrysie grządki, aby ją zmienić; każda zmiana to jeden krok cofania.

## Co jest liczone

Nic nie jest zapisywane na stałe: liczba roślin i powierzchnia każdej uprawy, rzędy i ich długość oraz termin pierwszego zbioru są obliczane za każdym razem, gdy są potrzebne. Pokazują się we Właściwościach, w ilościach (`Lapin_GardenQuantities`) oraz w **Zestawieniu ogrodu** (Realizacja → Zestawienia…): po jednym wierszu na grządkę i uprawę wraz z sumami.

## Biblioteka upraw

**Biblioteka upraw** zawiera około siedemdziesięciu czterech upraw popularnych w Rumunii: warzywa (kukurydza, ziemniaki, pomidory, papryka, ogórki, fasola, cebula, czosnek, kapusta, marchew, pietruszka, koper, sałata, cukinia, dynia, słonecznik…), uprawy polowe, zioła, kwiaty (aksamitki, nagietki, cynie, petunie, róże, tulipany, lawenda…) oraz truskawki — każda z nazwą angielską, rumuńską i łacińską, rodziną, wysokością, rozpiętością, rozstawą, liczbą dni do zbioru, wymaganiami co do słońca, odpornością na mróz i pH gleby.

![Biblioteka upraw](shots/garden-crop-library.webp)

Wartości pochodzą z własnej orientacyjnej tabeli Lapin, zaokrąglonej na podstawie ogólnej praktyki ogrodniczej. Zmień dowolną uprawę i kliknij **Zapisz w tym projekcie**: projekt zachowuje własną kopię, z której korzystają jego grządki; **Przywróć wartości Lapin** wraca do domyślnych wartości Lapin. Dodawaj własne uprawy oraz używaj **Eksportuj…** lub **Importuj…**, aby przenosić uprawy projektu między projektami jako plik.

## Tunele foliowe i szklarnie

**Szklarnia** (GH) rysuje tunel foliowy lub szklarnię wybranego typu: dwa punkty wzdłuż jednego długiego boku, a następnie trzeci po stronie, na której obiekt stoi (jego szerokość). Tyłem szklarni przyściennej jest bok narysowany jako pierwszy. Gdy narzędzie jest włączone, panel Właściwości pokazuje rysowany typ oraz jego podgląd generowany przez silnik.

Dostępne są cztery rodzaje: tunel foliowy z łukiem okrągłym (półkole albo półelipsa, gdy wysokość nie jest równa połowie szerokości), tunel foliowy z łukiem gotyckim (ostrym), szklarnia dwuspadowa oraz szklarnia przyścienna. **Typy szklarni** otwierają konfigurator: sześć typów Lapin (tunel 6 × 20 m z rozstawem 1,5 m, tunel eliptyczny 4 × 10 m, tunel gotycki 8 × 30 m, szklarnia z poliwęglanu 3 × 4 m, szklarnia ze szkła i drewna 3,2 × 6 m, szklarnia przyścienna 2 × 4 m) oraz typy własne projektu, z podglądem silnika na rzucie, przekroju i w 3D.

![Konfigurator szklarni](shots/garden-greenhouse-types.webp)

Typ określa szerokość, długość i wysokość, nogi lub ściany boczne, rozstaw pałąków lub ram, profile (rura okrągła lub prostokątna, drewno), płatwie i pola stężone, pokrycie (folia polietylenowa w jednej lub dwóch warstwach, płyty poliwęglanowe lub szyby szklane), drzwi w obu szczytach, boki rolowane i okna uchylne oraz zakotwienie (szpilki gruntowe, rama dolna na kotwach, betonowa ława fundamentowa). Narysowana szklarnia zachowuje własną długość i szerokość; uchwyty przesuwają jej końce i boki, a **Obróć** lub pole **Obrót** ją obracają.

Grządka, której środek znajduje się pod szklarnią, jest **osłonięta**. **Wypełnij grządkami** układa w jednym kroku grządki wzdłuż szklarni ze ścieżkami pomiędzy nimi.

![Ilości dla tunelu foliowego](shots/garden-greenhouse-properties.webp)

Co szklarnia mierzy orientacyjnie: pałąki lub ramy, elementy według roli i profilu z ich długością i masą, folię (jej szerokość po łuku z zakopaniem w gruncie, rolkę do zamówienia, powierzchnię z zakładami i szczytami) albo płyty, na jakie dzielona jest każda połać i ściana oraz arkusze, z których pochodzą, drzwi, wywietrzniki i kotwy, powierzchnię zabudowaną, kubaturę powietrza oraz grządki pod nią. Dane te są we Właściwościach, w `Lapin_GreenhouseQuantities` oraz w zestawieniach **Zestawienie szklarni** i **Elementy szklarni**.

## W 3D

Rośliny są rysowane pojedynczo, przy większej liczbie jako pasy rzędów, a dla dużego pola jako bryła na każdą strefę. W widoku realistycznym rzędy warzyw, kukurydza i kwiaty rosną jako szczegółowe rośliny. Szklarnia pokazuje swój szkielet, drzwi, wywietrzniki oraz prześwitujące pokrycie.

![Ogród w 3D](shots/garden-3d.webp)

## W IFC

Grządka to `IfcGeographicElement` (VEGETATION), podobnie jak nasadzenia. Szklarnia to `IfcElementAssembly` (Polytunnel, Gothic polytunnel, Gable greenhouse, Lean-to greenhouse) złożony ze swoich elementów konstrukcyjnych, pokryć lub płyt, drzwi, okien (wywietrzników), kotew gruntowych i fundamentu; każda część zachowuje swój GlobalId przy zmianie parametrów szklarni.

## Rozszerzenie Ogród

Ogród był początkowo udostępniany jako rozszerzenie *Garden and small farm (experimental)*. Teraz Lapin ma je wbudowane: projekty utworzone z użyciem rozszerzenia otwierają się bez zmian, a samo rozszerzenie, jeśli jest zainstalowane, pozostaje wyłączone przy starcie (w **Rozszerzeniach** widać dlaczego). Odinstaluj je w tym oknie.
