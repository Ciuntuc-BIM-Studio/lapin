---
title: Ściany z ziemi (eksperymentalne)
order: 52.5
summary: Funkcja eksperymentalna. Ściany z ziemi ubijanej, adobe, cobu i bloczków z ziemi sprasowanej — ich materiał, reguły preskrypcyjne (grubość, smukłość, otwory, gęstość ścian, cokół, wieniec) oraz sprawdzenia w oparciu o analizę konstrukcji, według publicznych metod i z własnymi parametrami.
---

> **Funkcja eksperymentalna.** Wartości orientacyjne i publiczne metody; nie zastępują projektu opracowanego przez uprawnionego inżyniera; Ciuntuc BIM Studio nie ponosi odpowiedzialności za wyniki.

**Ściany z ziemi…** w grupie **Ziemia (eksperymentalne)** na karcie **Konstrukcja** otwiera listę ścian z ziemi w projekcie: każdą z jej regułami preskrypcyjnymi, pomierzonymi na modelu, oraz sprawdzeniami obliczeniowymi wykonanymi na podstawie [analizy konstrukcji](analysis.md).

![Okno Ściany z ziemi](shots/earth-walls.webp)

Lapin **nie dostarcza wartości normowych** ani tekstów czy tablic żadnej normy. Sprawdzenia to publiczne metody inżynierskie dla murów niezbrojonych zastosowane do ziemi; każdy współczynnik i każde ograniczenie są Twoje — wpisane z normy lub wytycznych, według których projektujesz. Tam, gdzie Lapin ma wartość domyślną, jest to jego własna, zaokrąglona wartość orientacyjna i wyraźnie o tym informuje.

## Materiał z ziemi

Materiał jest uznawany za ziemię, gdy wskazuje na to jego nazwa lub kategoria (rammed earth, pisé, Stampflehm, pământ bătut, tapial, taipa, adobe, mud brick, Lehmstein, chirpici, vălătuci, cob, bauge, CSEB, CEB, BTC, light earth, Leichtlehm, wattle and daub, earth plaster) albo gdy ma przypisany własny zestaw **Lapin_Earth**. Zaimportowany materiał IFC o takiej nazwie jest odczytywany jako ziemia wyłącznie na potrzeby sprawdzeń; nic nie jest dopisywane do zaimportowanych ścian. Dopóki nie nadasz materiałowi ziemnemu własnego koloru, jest on rysowany w ciepłej ochrze (#b3875c, kolor ściany z ziemi ubijanej) o szorstkim, matowym wyglądzie w 3D i na renderach; kolor ustawiony przez Ciebie w materiale zawsze ma pierwszeństwo.

Karta **Materiały** w oknie dialogowym wymienia materiały ziemne i ich wartości, wskazując przy każdej, skąd została odczytana:

![Wartości materiału ziemnego](shots/earth-material.webp)

- **Technika**: ziemia ubijana, adobe, cob, bloczki z ziemi sprasowanej (CSEB), ziemia lekka, plecionka z gliną, tynk gliniany. Trzy ostatnie nie są nośne.
- **fc**: wytrzymałość na ściskanie (MPa), charakterystyczna lub z badań; **ft**: wytrzymałość na rozciąganie przy zginaniu (0 lub puste: brak przenoszenia rozciągania); **c** i **μ**: spójność oraz współczynnik tarcia w spoinach lub warstwach ubijania; **E** (MPa); **gęstość** (kg/m³).
- **Stabilizator** (brak, cement, wapno, inny), **Badany**, oraz klasy wytrzymałości i zastosowania tak, jak je nazwiesz.
- **Wartości orientacyjne** wypełnia fc i gęstość dla danej techniki na podstawie publicznych badań: ziemia ubijana fc 0,9 MPa (Bui & Morel 2014: 0,9–1,35 MPa), gęstość 1900 kg/m³ (Gerard i in. 2015: 1732–2020 kg/m³); adobe 0,77 MPa (Varum i in.: murki 0,77–1,57 MPa); cob 1,45 MPa i 1676 kg/m³ (prace z Plymouth, niezweryfikowane); CSEB 1,5 MPa (Auroville Earth Institute, na mokro, niezweryfikowane). Twoje własne wartości zawsze mają pierwszeństwo.

Jeśli materiał nie ma własnego modułu E, przyjmuje się **E = K_E · fc**, gdzie K_E wynosi domyślnie 150 (stosunek E/fc dla ziemi ubijanej według Bui & Morel 2014, orientacyjny; **Wartości dla ziemi → K_E**). Współczynnik ν wynosi 0,22 (Bui & Morel 2014). Każda zmiana to jeden krok cofania (`earth.setMaterial`).

## W analizie

Ściany z ziemi są analizowane jako powłoki, podobnie jak ściany murowane: liniowo sprężyste, izotropowe, z modułem E materiału. Ziemia nie przenosi rozciągania; sprężyste powłoki tego nie modelują, natomiast uwzględniają to poniższe sprawdzenia. Niski moduł E ziemi sprawia, że ściany są podatne, więc sztywniejsze stropy opierające się na nich przejmują większą część obciążenia: informują o tym uwagi do obliczeń. Ściana bez określonej roli nośnej jest traktowana jako nośna, gdy jest z ziemi, tak samo jak w przypadku muru.

**Sprawdzenia** analizy wymieniają ściany z ziemi w tabeli ścian, a **Koloruj model według wytężenia** koloruje je, z uwagą pod legendą:

![Ściany z ziemi pokolorowane według wykorzystania](shots/earth-utilisation.webp)

## Sprawdzenia i skąd każde pochodzi

Każde sprawdzenie odczytuje siły w każdej ścianie u jej podstawy, w połowie wysokości i u góry w każdej kombinacji (w stanach granicznych nośności; w formacie naprężeń dopuszczalnych — w kombinacjach charakterystycznych) i zachowuje wynik najbardziej niekorzystny.

- **Wytrzymałość obliczeniowa** f_d według wybranego **formatu bezpieczeństwa**: **Częściowe współczynniki** f / γM (γM domyślnie 2,0: własna zaokrąglona wartość orientacyjna Lapin, nie z normy), **Redukcja nośności** φ · f (φ przy ściskaniu, ścinaniu i zginaniu: Twoje wartości, bez domyślnych), **Naprężenia dopuszczalne** f / FS (FS Twoje, bez domyślnych; odczytuje kombinacje charakterystyczne). Bez podanego współczynnika format niczego nie sprawdza i informuje o tym.
- **Ściskanie u góry i u podstawy**: przekrój nieprzenoszący rozciągania przenosi siłę N na mimośrodzie e wyłącznie na szerokości t − 2e, więc N_Rd = Φ · f_d · l · t przy Φ = 1 − 2e/t, e = m/n + ea (domyślnie ea = t/30). Jest to podręcznikowy blok naprężeń materiału bez wytrzymałości na rozciąganie (analiza murów Heymana).
- **Ściskanie ze smukłością w połowie wysokości**, według wybranej **Metoda Φ**: **Wyboczenie sprężyste (jak mur)** — redukcja stosowana w sprawdzeniach murów Lapin, przeniesiona przez analogię na ziemię; **Uproszczona**: Φ = a − b (h_ef/t)², z Twoimi wartościami a i b; **Twoja tabela k**: Φ = k(h_ef/t, e/t), z Twojej tabeli, interpolowana. h_ef = ρ h, przy czym ρ domyślnie wynosi 1 (wysokość w świetle).
- **Przesuwne** w płaszczyźnie ściany: prawo tarcia Coulomba w spoinie lub warstwie ubijania, τ = c + μσ na długości strefy ściskanej (cała długość, gdy e ≤ l/6, w przeciwnym razie 3(l/2 − e)); V_Rd = współczynnik · τ · t · l_c. **Izolacja przeciwwilgociowa u podstawy** przyjmuje tam μ = 0; **Ograniczenie naprężeń stycznych** limituje τ.
- **Zginanie w płaszczyźnie ściany** z siłą N: strefa ściskana jako prostokątny blok o naprężeniu α f_d (α domyślnie 0,85, wartość Lapin), x = N/(α f_d t), M_Rd = N (l − x)/2.
- **Zginanie z płaszczyzny ściany**, na metr szerokości: ten sam blok na grubości ściany, m_Rd = n (t − x)/2. **Uwzględnij badane ft** dodaje sprężyste m_Rd Naviera = f_t,d t²/6 + n t/6, a przyjmuje się wartość większą.
- **Docisk pod prętem** opartym na ścianie (belką, nadprożem, belką stropową): σ = F/(b a) ≤ f_d, dla całej siły na końcu pręta, gdzie b to szerokość pręta, a a to długość oparcia (domyślnie grubość ściany).

## Reguły preskrypcyjne

Mierzone na modelu przy każdym otwarciu, każda wobec ograniczenia podanego w **Wartości dla ziemi → Limity reguł preskrypcyjnych** (żaden nie jest dostarczany z góry: puste pole oznacza, że reguła jest mierzona, ale nie dostaje oceny):

![Wartości dla ziemi](shots/earth-values.webp)

- **Grubość**: grubość rdzenia.
- **Smukłość h/t**: h jako wysokość ściany pomniejszona o strefę wieńca.
- **Długość nieusztywniona L/t**: najdłuższy odcinek między ścianami usztywniającymi (spotykającymi ją pod kątem co najmniej 60°, o długości co najmniej równej **Długości ściany usztywniającej**); reguła wymienia je z nazwy.
- **Kondygnacje** ze ścianami z ziemi oraz **Wysokość ściany**.
- **Otwory**: najszerszy otwór, ich suma wzdłuż długości ściany, najmniejsza odległość do narożnika, najwęższy filarek między dwoma otworami.
- **Gęstość ścian w kierunku**: powierzchnia rzutu ścian z ziemi (L · t) wzdłuż osi X i osi Y (±30°) podzielona przez powierzchnię stropów kondygnacji.
- **Wieniec**: strefa wieńca u góry typu ściany lub belka biegnąca wzdłuż jej górnej krawędzi; **Wymagany jest wieniec** czyni z tego regułę.
- **Wysokość cokołu**: dolne strefy typu ściany z materiału innego niż ziemia (strefa betonowego cokołu).

Ściana z ziemi na betonowym cokole pod wieńcem jest zwykłym strefowym typem ściany: **Dodaj orientacyjne typy ścian** dodaje cztery typy orientacyjne: Ziemia ubijana 450 na cokole betonowym, Adobe 400 + tynk gliniany 2 × 20, Cob 500, CSEB 300 + tynk wapienny.

## Właściwości ściany i zestawienie

Zaznaczona ściana z ziemi pokazuje we właściwościach sekcję **Sprawdzenia ziemi (eksperymentalne)**: jej reguły, jej sprawdzenia oraz uwagę. Zestawienie rodzaju **Ściany z ziemi (eksperymentalne)** umieszcza tabelę na arkuszu i w pliku PDF, z uwagą w ostatnim wierszu.

Wszystko to jest wyliczane z modelu przy każdym otwarciu i nigdy nie jest zapisywane. Każda zmiana wartości dla ziemi to jeden krok cofania (`earth.setProject`); gość sesji współdzielonej mający uprawnienia do edycji również może je zmieniać.
