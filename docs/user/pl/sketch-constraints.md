---
title: Więzy szkicu
order: 88
summary: Spajaj kształty szkicu więzami (poziomość, styczność, równość, unieruchomienie…) i wymiarami, sprawdzaj, ile stopni swobody mu pozostało, i pozwól, aby zmieniony wymiar poruszył utworzoną z niego bryłę.
---

## Czym są więzy

Szkic to zestaw kształtów narysowanych na jednym widoku: rzucie, przekroju, elewacji lub płaszczyźnie odniesienia. **Więz** to reguła dotycząca tych kształtów, która pozostaje prawdziwa podczas edycji: *ten bok jest poziomy*, *te dwa są równe*, *ten punkt leży na tym okręgu*. **Wymiar** to więz z liczbą: *ten bok ma 4 m*. Silnik rozwiązuje szkic po każdej zmianie, więc to, co łączą reguły, porusza się razem, a utworzona ze szkicu bryła, przeciągnięcie lub część podąża za nim.

Więzy należą do szkicu i są zapisywane w projekcie. Nie są zapisywane do IFC; rozwiązane kształty już tak.

## Narzędzia Więzów

**Studio → Więzy** oraz ta sama grupa na karcie **Rysunek** ma po jednym narzędziu dla każdego rodzaju, na dwóch listach: **Geometryczne** ▾ i **Wymiary** ▾; ich litery (CNC, CNH…) uruchamiają je jak dawniej. Każde prosi na widoku o to, czego potrzebuje: kliknij punkt, krawędź, okrąg lub łuk. Część pod kursorem podświetla się i nazywa (*wierzchołek*, *początek*, *koniec*, *środek*, *krawędź*, *krzywa*), z takim samym przyciąganiem jak podczas rysowania. Gdy wskazania są kompletne, więz zostaje utworzony, a narzędzie pozostaje aktywne dla kolejnego; **Esc** je kończy.

![Narzędzie podświetla krawędź pod kursorem i ją nazywa](shots/sketch-constraints-pick.webp)

![Grupa Więzy na karcie Studio](shots/sketch-constraints-ribbon.webp)

| Narzędzie | Wskazujesz | Wynik |
|---|---|---|
| Wspólny punkt (Coincident) | dwa punkty | jeden punkt |
| Punkt na obiekcie | punkt, potem linię, okrąg lub łuk | punkt pozostaje na nim |
| Poziomy, Pionowy | linię albo dwa punkty | poziomo, pionowo |
| Równoległy, Prostopadły | dwie linie | |
| Styczny | linię i łuk, dwa łuki albo dwa końce (łukowy bok polilinii liczy się tu jako łuk, tak samo jak dla Równego, Punktu na obiekcie, Promienia i Średnicy) | stykające się, nieprzecinające |
| Równy | dwie linie albo dwa okręgi lub łuki | taka sama długość lub promień |
| Symetryczny | dwa punkty, potem linię lub punkt | odbite lustrzanie względem niego |
| Punkt środkowy | punkt, potem linię | w jej środku |
| Unieruchom (Fix) | punkt, linię, okrąg lub całą polilinię | utrzymany na miejscu |

Jeśli drugie wskazanie można zinterpretować na więcej niż jeden sposób (dwa kształty spotykają się w narożniku), kliknięcie oznacza pasującą część pierwszego kształtu; kliknij ponownie na drugi, aby wybrać jego część. Wskazanie, które nie może utworzyć więzu, jest odrzucane w wierszu poleceń z podaniem, czego wymaga.

Wpisywanie poleceń również działa: `CNHORIZONTAL`, `CNFIX`, `CDIM`… znajdują się w podpowiedzi każdego narzędzia.

Grupa ma także narzędzia **Ustaw jako sterujący**, **Ustaw jako sterowany**, **EQ** oraz **Zapisuj więzy** (poniżej). Działają tak samo na rysunkach rzutu, przekroju, elewacji lub płaszczyzny odniesienia, na szkicu na ścianie w 3D oraz w szkicu części:

| Gdzie | Więzy | Wymiary sterujące | Formuły | EQ | Unieruchom |
|---|---|---|---|---|---|
| Rysunki rzutu, przekroju, elewacji lub płaszczyzny odniesienia | zachowane | tak | liczby | zachowane (Równy na łańcuchu) | tak |
| Szkic na ścianie w 3D | zachowane | tak | liczby | zachowane | tak |
| Szkic części | zachowane w części | tak | parametry części (`=W/2`) | zachowane | tak |
| Plansze obrysu, schodów i profilu ściany | pomagają przy rysowaniu, usuwane przy Zakończ | tak | nie | tak | tak |

![Grupa Więzy na karcie Rysunek](shots/sketch-constraints-draft-ribbon.webp)

## Wymiar rysunkowy, który steruje

Wymiar narysowany narzędziami karty Rysunek (`DIMLINEAR`, `DIMALIGNED`), którego oba końce trzymają się narysowanych punktów (końców linii, narożników polilinii), można zamienić w wymiar szkicu: zaznacz go i naciśnij **Ustaw jako sterujący** (także w menu prawego przycisku albo wpisz `DRIVING` i go wskaż). Staje się sterującym wymiarem szkicu o mierzonej wartości, narysowanym tam, gdzie stał (poziome i pionowe pozostają poziome i pionowe); kliknij dwukrotnie jego wartość, aby ją zmienić, a kształt podąży za nią. Wymiar na ścianie lub innym elemencie pozostaje wymiarem elementu.

Zaznacz wymiar szkicu i naciśnij **Ustaw jako sterowany** (albo **D**, albo znacznik **D** obok niego): ten, który powstał z wymiaru rysunkowego, znów staje się tym wymiarem, mierzącym ten sam obiekt co przedtem; każdy inny staje się odniesieniem, pokazywanym w nawiasach. **D** na wymiarze sterowanym przywraca mu rolę sterującą o mierzonej wartości. Każde przełączenie jest jednym krokiem cofania.

![Wymiar rysunkowy zamieniony na sterujący, ustawiony na 3 m](shots/sketch-constraints-driving.webp)

## EQ w szkicu

**EQ** na łańcuchu wymiarowym karty Rysunek, którego każdy punkt trzyma się narysowanych punktów (prawy przycisk **EQ: rozstaw równo**, przycisk **EQ** albo `EQ` przy zaznaczonym łańcuchu), rozmieszcza jego punkty w równych odstępach z zachowaniem końców i utrzymuje je tak na stałe: szkic dostaje więz Równy na każdych trzech kolejnych punktach mierzonych wzdłuż łańcucha, a każda późniejsza edycja zachowuje ten podział. **EQ: pokaż wartości** zdejmuje go. Na łańcuchu trzymającym się ścian lub innych elementów EQ rozmieszcza je jednorazowo, jak dawniej. Bez zaznaczonego łańcucha **EQ** jest narzędziem Równy: dwie linie albo dwa okręgi lub łuki o tej samej długości lub promieniu.

## Wymiary

**Wymiar** to inteligentne narzędzie: to, co wskażesz, decyduje o tym, co mierzy. Dwa punkty albo punkt i linia: odległość. Jedna linia: jej długość (naciśnij **Enter**) albo druga linia dla kąta między nimi. Okrąg lub łuk: jego promień. Następnie wpisz wartość:

- liczbę, opcjonalnie z jednostką (`4 m`, `250 mm`, `45°`);
- `=formula` w parametrach części, której przepis korzysta ze szkicu (`=W / 2`);
- `Nazwa = wartość` (`Slot = 400`), w szkicu części w Edytorze części: część otrzymuje parametr o tej nazwie i wartości, a wymiar zostaje z nim powiązany w jednym kroku cofania. Jeśli część ma już parametr o tej nazwie, przyjmuje tę wartość;
- **Enter**, aby zachować obecny rozmiar kształtu;
- `Driven` dla **odniesienia**: mierzy, ale nie steruje.

Słowa kluczowe po wskazaniu zmieniają rodzaj: `X` i `Y` dla odległości poziomej lub pionowej, `D` dla średnicy. **Odległość pozioma**, **Odległość pionowa**, **Promień**, **Średnica** i **Kąt** to to samo narzędzie dla jednego konkretnego rodzaju.

Wymiar rysowany jest jak wymiar rysunkowy, wraz z wartością. Wymiar **sterowany** jest w nawiasach i przerywany. Wymiar z formułą pokazuje swoją wartość, a po najechaniu kursorem — swoją formułę. Kąty są ze znakiem, przeciwnie do ruchu wskazówek zegara, w stopniach.

## Symbole, zaznaczanie i edycja

Każdy inny więz ma mały symbol obok tego, co utrzymuje: **H**, **V**, **∥**, **⊥**, kłódkę dla unieruchomienia oraz rysunki dla wspólnego punktu, punktu na obiekcie, styczności i symetrii. Stojące razem symbole rozsuwają się wachlarzowo, aby żaden nie zasłaniał drugiego.

- Kliknij symbol lub wymiar, aby go zaznaczyć (Shift dodaje); **Delete** usuwa zaznaczenie jako jeden krok cofania.
- **Kliknij dwukrotnie** wymiar, aby zmienić jego wartość w miejscu, w polu, które się otwiera: liczbę lub `=formula`. Wymiar sterowany staje się sterujący, gdy podasz mu wartość, chyba że przewiązałoby to szkic.
- **Przeciągnij** wymiar za wartość lub linię, aby go ustawić: podąża za kursorem i zostaje tam, gdzie go puścisz, jako jeden krok cofania. Wymiar, którego nie ustawiałeś ręcznie, stoi poza swoimi kształtami, po stronie od nich odwróconej. Ustawiony ręcznie zachowuje swoje położenie względem tego, co mierzy, i przesuwa się, obraca oraz odbija razem ze swoimi kształtami.
- Ustawiony wymiar może wrócić: zaznacz go i naciśnij **A** albo kliknij mały przycisk **A** obok jego wartości (*Pozycja automatyczna*); znów staje poza swoimi kształtami, jako jeden krok cofania.
- Oko na znaczniku u dołu ukrywa więzy w tym widoku i pokazuje je ponownie. Jest zapamiętywane dla widoku.

![Wymiar edytowany w miejscu](shots/sketch-constraints-edit.webp)

## Ile swobody ma szkic

Znacznik u dołu widoku informuje, co znalazł solwer, gdy widok ma więzy lub włączone jest narzędzie więzów:

- **N stopni swobody**: szkic nadal może poruszać się lub zmieniać na N sposobów. Jego kształty, które mogą się jeszcze poruszać, są niebieskie, a ich swobodne punkty mają niebieską kropkę.
- **W pełni określony**: nic się nie rusza. Kształty rysowane są tuszem.
- **Sprzeczne więzy**: dwie reguły nie mogą być jednocześnie spełnione. Związane z nimi kształty i symbole są czerwone, a ostatni próbowany więz został odrzucony komunikatem wymieniającym je z nazwy.
- **Nadmiarowe więzy**: reguła, którą inna już wymusza; jej symbol jest bursztynowy. Nie szkodzi i można ją usunąć.

![Szkic po dodaniu Poziomego i Pionowego: pozostały cztery stopnie swobody, a jego swobodne kształty są niebieskie](shots/sketch-constraints-free.webp)

![Znacznik](shots/sketch-constraints-chip.webp)

![W pełni powiązany: symbole, dwa wymiary i znacznik](shots/sketch-constraints-fixed.webp)

W przeglądarce Edytora części (**Studio → Części → Edytor części**) każdy szkic pokazuje swoją liczbę więzów i te same komunikaty.

## Wymiar steruje bryłą

Zmień wymiar, a szkic podąży za nim, a wraz z nim wszystko, co zostało z niego zbudowane: tutaj szerokość rośnie z 4 m do 6 m, a razem z nią wyciągnięty blok.

![Ten sam szkic, szeroki na 6 m](shots/sketch-constraints-wide.webp)

![Bryła zbudowana z niego](shots/sketch-constraints-3d.webp)

## Przeciąganie

Przeciągnij punkt powiązanego kształtu za jego uchwyt: reszta szkicu podąża za regułami podczas ruchu, co widać na bieżąco przy przeciąganiu, a wynik po puszczeniu staje się jednym krokiem cofania. Jeśli reguły nie pozwalają temu punktowi tam przejść (unieruchomiony punkt, wymiar, który zostałby złamany), przeciągnięcie świeci na czerwono z podaniem powodu i zostaje odrzucone. Pozostałe edycje (przesuń, utnij, wydłuż, odsuń, zaokrąglij) rozwiązywane są w ten sam sposób. Reguła, która nie może podążyć za edycją (jej kształt został odcięty), zostaje usunięta z powiadomieniem mówiącym która i dlaczego; nigdy nie zostaje utrzymana błędnie.

**Przeciągnij swobodnie**: przytrzymaj **Alt** podczas przeciągania punktu, a przesunięcie zostanie wykonane nawet tam, gdzie reguły by go odmówiły. Stojące mu na drodze reguły zostają odrzucone (podgląd wymienia je: *Drag free drops: distance, fix*), a powiadomienie informuje które; pozostałe nadal działają, więc reszta szkicu zachowuje swój kształt. Jedno **Cofnij** przywraca punkt i reguły.

## Więzy podczas rysowania

W szkicu (widoku, którego kształty budują bryłę Studio, widoku mającego już więzy, szkicu części albo gdy rysujesz z rolą taką jak *profile*) to, co wywnioskuje podpowiedź przy kliknięciu, zapisywane jest domyślnie jako więzy. Przy zwykłym rysowaniu (rzut, przekrój lub elewacja, która nie jest jeszcze szkicem) jest to domyślnie wyłączone, aby rysunek CAD nie zapełniał się więzami: włącz **Zapisuj więzy** (w grupie Więzy albo przełącznik **CNSTR** w wierszu poleceń), aby zapisywać je także tam. Przełącznik odczytywany jest dla widoku, na którym rysujesz: ustawienie dla szkicu i dla zwykłego rysowania jest osobne. Co zostaje zachowane:

- przyciągnięcie **punkt końcowy** lub **środek** czyni punkt wspólnym z nim; przyciągnięcie **punkt środkowy** czyni go środkiem tej krawędzi; **na krawędzi**, **kwadrant** i **przecięcie** umieszczają punkt na obiekcie; **prostopadle** umieszcza go na krawędzi i czyni bok prostopadłym do niej;
- bok narysowany wzdłuż linii **orto** lub **biegunowej** jest poziomy lub pionowy;
- linia narysowana blisko innej narysowanej linii, w kierunku w granicach kilku stopni od niej, blokuje się do niej i pokazuje podpowiedź **Równolegle**: oba boki stają się równoległe. Linia zaczęta na łuku lub okręgu i poprowadzona wzdłuż jego stycznej albo kończąca się tam, gdzie właśnie by go dotknęła, pokazuje podpowiedź **Styczność** i staje się do niego styczna (koniec do końca, gdy zaczyna się na końcu łuku). Żadna z nich nie jest proponowana przy włączonym orto;
- wpisana długość lub kąt stają się wymiarem sterującym; wpisany promień — promieniem; prostokąt wpisany jako `@width,height` zachowuje oba wymiary jako odległości sterujące;
- **Łuk → Styczny** (albo Enter przy pierwszym monicie) prowadzi dalej od końca ostatniej narysowanej przez ciebie linii lub łuku: wskazujesz tylko punkt końcowy, kierunek styczny wyjścia jest pokazywany, a połączenie staje się wspólne i styczne koniec do końca;
- reguła, którą solwer odrzuca podczas rysowania, zostaje pominięta zamiast samego rysunku, a powiadomienie podaje która i dlaczego (*2 constraints left out: horizontal — …*);
- prostokąt składa się z dwóch boków poziomych i dwóch pionowych, a linia zaczęta tam, gdzie skończyła się poprzednia, zostaje z nią połączona.

Przytrzymaj **Ctrl** (⌘ na Macu) podczas kliknięcia, aby umieścić ten punkt bez więzów. Przełącznik **CNSTR** w wierszu poleceń (Zapisuj więzy) wyłącza i włącza zapisywanie dla miejsca, w którym rysujesz. Kształt i jego więzy to jeden krok: jedno **Cofnij** usuwa jedno i drugie. Więz, który wszedłby w konflikt ze szkicem, jest pomijany; kształt i tak zostaje narysowany.

![Linia narysowana od narożnika wzdłuż linii orto](shots/sketch-constraints-drawing.webp)

## Dokąd dalej

Strona Części wyjaśnia, jak szkic staje się częścią z parametrami, z których korzystają formuły w wymiarach.
