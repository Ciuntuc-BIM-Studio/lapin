---
title: Schody i chodniki ruchome
order: 44
summary: Schody i chodniki ruchome między dwiema kondygnacjami albo o zadanej długości, w sześciu stylach o wymiarach orientacyjnych według EN 115-1, z kratownicą, podszybiem, stopniami lub paletami, balustradami i poręczami, otworami w stropach, symbolami na rzucie ze strzałką kierunku, zestawieniem i IFC.
---

## Wstawianie

**Architektura → Schody ruchome** (<kbd>EK</kbd>) wymaga dwóch kliknięć na rzucie: dolnego końca schodów ruchomych, a następnie kierunku wznoszenia. Wznoszą się one z kondygnacji rzutu na kondygnację powyżej; ich długość wynika z wysokości podnoszenia i kąta nachylenia, niezależnie od odległości między kliknięciami. Poziomy chodnik ruchomy ma długość równą odległości między dwoma kliknięciami.

Gdy narzędzie jest włączone, pasek wiersza poleceń i panel właściwości pokazują **styl**, który wstawia:

| Styl | Szerokość | Nachylenie | Zastosowanie |
|---|---|---|---|
| Schody ruchome 1000, 30° | stopnie 1000 mm | 30° | dwie osoby na stopniu: sklepy, dworce, lotniska |
| Schody ruchome 800, 30° | stopnie 800 mm | 30° | biura, mniejsze sklepy |
| Schody ruchome 600, 30° | stopnie 600 mm | 30° | miejsca o małej ilości przestrzeni |
| Schody ruchome 1000, 35° | stopnie 1000 mm | 35° | bardziej strome i krótsze, do wysokości podnoszenia 6 m |
| Chodnik ruchomy 1000, poziomy | palety 1000 mm | 0° | lotniska i długie korytarze |
| Chodnik pochylony 1000, 12° | palety 1000 mm | 12° | wózki między dwoma poziomami |

Wszystkie wymiary są **orientacyjne**: decydują dane producenta oraz norma EN 115-1.

## Części składowe

Schody ruchome budowane są od dolnego końca: płyta przejściowa (1 m), płaskie stopnie (po 0,4 m każdy, domyślnie dwa), łuk przejścia w pochylnię, sama pochylnia (wysokość podnoszenia podzielona przez tangens kąta nachylenia) i analogiczny układ na górze. Pod stopniami biegnie kratownica, której dolny koniec spoczywa w zagłębieniu pod stropem; obok stopni znajdują się cokoły i osłony, a nad nimi balustrady (szklane lub metalowe) z poręczami. Chodnik ruchomy ma palety zamiast stopni.

![Schody ruchome w 3D, wznoszące się na piętro przez swój otwór](shots/escalator-3d.webp)

Stropy otwierają się dla nich same: dolny strop dla zagłębienia, górny strop tam, gdzie nad stopniami pozostałoby mniej niż 2,30 m prześwitu. Gdy przesuwasz, obracasz, kopiujesz lub zmieniasz schody ruchome, otwory podążają za nimi; strop narysowany po nich otwierają **Otwory w stropie** we właściwościach (albo **Architektura → Otwory szybu**).

## Na rysunkach

![Schody ruchome na rzucie dolnej kondygnacji: stopnie do linii cięcia, linia przerwania, dalsza część powyżej i strzałka](shots/escalator-plan.webp)

Rzut dolnej kondygnacji rysuje stopnie aż do wysokości cięcia rzutu, linię przerwania, resztę biegu powyżej oraz strzałkę kierunku ruchu (z małym kółkiem na początku). Rzut kondygnacji powyżej rysuje część widoczną przez otwór w stropie, w dół aż do górnego spocznika, wraz ze strzałką. Przekroje i elewacje rysują całą bryłę: kratownicę, stopnie, balustrady i poręcze.

![Te same schody ruchome na rzucie kondygnacji powyżej](shots/escalator-plan-upper.webp)

## Właściwości, zestawienie i IFC

![Właściwości schodów ruchomych: styl, kondygnacje, profil i wymiary](shots/escalator-properties.webp)

Zaznacz je, aby zmienić styl, dolną kondygnację i kondygnację docelową (lub **Brak: własna wysokość podnoszenia**, z wysokością wpisaną w polach). Nad wymiarami rysowany jest ich profil podłużny: wysokość podnoszenia, całkowita długość i szerokość, nachylenie, szerokość stopnia lub palety, wydajność w osobach na godzinę (tabela EN 115-1, orientacyjnie) oraz liczba stopni na pochylni. Poniżej podane są wymagania EN 115-1: 35° tylko do wysokości podnoszenia 6 m i prędkości 0,5 m/s, trzy płaskie stopnie powyżej 0,5 m/s lub wysokości 6 m, prędkość co najwyżej 0,75 m/s, pochylony chodnik powyżej 6° z prędkością co najwyżej 0,5 m/s.

Poniżej znajdują się pola: nachylenie, szerokość stopnia lub palety, płaskie stopnie na każdym podeście, kierunek (w górę lub w dół), balustrada, wysokość poręczy, wysokość kratownicy, głębokość zagłębienia, własna wysokość podnoszenia, długość chodnika poziomego oraz prędkość. Przeciągnij uchwyt na dolnym końcu, aby je przesunąć, a uchwyt wzdłuż biegu, aby je obrócić.

**Architektura → Zestawienie schodów ruchomych** wymienia każde schody i chodnik ruchomy z rodzajem, szerokością, nachyleniem, wysokością podnoszenia, długością, prędkością, wydajnością i kondygnacjami.

Każdy obiekt ma typ utworzony z rodzaju, szerokości i nachylenia (Schody ruchome 1000, 30°), wspólny dla jednakowych egzemplarzy, więc pozycja cenowa przypisana do typu wycenia je wszystkie. W IFC jest to **IfcTransportElement** o predefiniowanym typie **ESCALATOR** lub **MOVINGWALKWAY**, typu **IfcTransportElementType**, z zestawem **Pset_TransportElementCommon**; otwory w stropach to elementy IfcOpeningElements tych stropów. Lapin wczytuje własny plik z powrotem jako natywne schody ruchome.
