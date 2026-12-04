---
title: Wysyłanie do Twinmotion lub D5
order: 110.5
summary: Scena Twinmotion lub D5 Render nadąża za modelem: Lapin zapisuje jeden plik ponownie przy każdym zapisie, a renderer wczytuje go jednym kliknięciem, zachowując swoje materiały.
---

**Plik → Eksport → Wyślij do renderera…** zapisuje model w jednym pliku, który czyta renderer, i utrzymuje ten plik aktualny. Za każdym razem, gdy zapisujesz projekt, Lapin zapisuje plik ponownie w tym samym miejscu i pod tą samą nazwą. W rendererze naciskasz jeden przycisk, aby go wczytać ponownie, a to, co tam przygotowałeś (materiały, rośliny, ludzie, światła), zostaje.

- **Twinmotion** czyta plik GLB. Działa z Lapin bez niczego więcej.
- **D5 Render** czyta plik FBX, który Lapin zapisuje przez bezpłatne **rozszerzenie FBX**. Bez niego D5 jest wyszarzony w oknie; **Zainstaluj ze sklepu** otwiera rozszerzenie w Plik → Rozszerzenia…, a potem wysyłasz do D5 ponownie.
- **Inny (GLB)** zapisuje ten sam GLB dla każdego innego programu, który wczytuje plik ponownie (Blender, przeglądarka internetowa 3D).

Wyślij do renderera działa tylko w aplikacji desktopowej: przeglądarka nie ma pliku, który mogłaby utrzymywać aktualny. W przeglądarce użyj **Eksportuj 3D…** (zobacz [Import i eksport](import-export.md)).

![Wyślij do renderera, z wybranym Twinmotion](shots/send-to-renderer.webp)

## Wysyłanie modelu

1. Zapisz projekt raz, aby plik miał folder. Domyślnie trafia obok projektu, jako *Dom.render.glb* dla *Dom.lapin*; **Wybierz…** umieszcza go gdzie indziej.
2. Wybierz **Renderer**.
3. Wybierz **Widok**: **cały model** albo zapisany widok 3D, który wysyła to, co ten widok pokazuje. Przy fazach wybierz **Fazę**, aby wysłać budynek taki, jaki jest na jej końcu. **Początek układu** to punkt bazowy projektu, chyba że wybierzesz inaczej, aby model został na miejscu w rendererze, gdy przesunie się punkt pomiarowy.
4. **Uwzględnij**: **światła modelu** (oprawy panelowe stają się reflektorami, co okno mówi), **kamery widoków** (po jednej na zapisany widok 3D, nazwane jak on) i **słońce** w dniu i godzinie z **Widok → Słońce i cienie**.
5. **Rośliny**: **Realistyczne rośliny Lapina** / **Proste bryły (do zastąpienia w programie renderującym)** ([Model realistyczny](#model-realistyczny)).
6. Zostaw zaznaczone **Utrzymuj aktualny (zapisuj przy zapisie projektu)** i kliknij **Wyślij**.

Za pierwszym razem zaimportuj plik w rendererze jak każdy model. Potem po każdym zapisie w Lapin naciśnij **Reimport** w Twinmotion lub **Reload** w D5. Lapin nigdy sam nie prosi renderera o ponowne wczytanie: żaden z tych programów nie pozwala na to innemu bez własnej wtyczki.

Wysyłając do renderera, który ma już połączenie, okno edytuje to połączenie: plik zostaje tam, gdzie jest, a **Zaktualizuj i zapisz** od razu zapisuje go z nowymi opcjami. Aby zrobić drugą kopię gdzie indziej, kliknij **Nowe połączenie…** obok pliku.

## Model realistyczny

Plik zawiera model taki, jak pokazuje go widok 3D w **Widok → Jakość wyświetlania → Realistyczny**, a nie jego proste kolorowe bryły. **Drzewa, krzewy, żywopłoty, trawa i uprawy** to rośliny samego widoku realistycznego, każda tak, jak stoi w widoku (ten sam pień, gałęzie i liście, to samo miejsce, obrót, wielkość i odcień), także te, które dodaje rozszerzenie (pomidory, kukurydza i kwiaty ogrodu). Plik trzyma jedną kopię każdego rodzaju rośliny i umieszcza ją wiele razy, więc pole tysiąca roślin pozostaje małe, a Twinmotion bierze je jako instancje. **Materiały mają swoje tekstury** (cegła, beton, drewno, tynk, kamień, płytki) w swoim kolorze i rozmiarze; materiał z własnym obrazem zachowuje swój obraz. Materiałów roślin jest niewiele i są nazwane od tego, czym są, *Leaves (…)*, *Grass (…)*, *Bark (…)*, więc możesz je podmienić w programie renderującym.

Każda roślina jest osobnym obiektem pod swoim nasadzeniem (*Lipa 1*, *Lipa 2*…). Jeśli wolisz drzewa programu renderującego, wybierz **Proste bryły (do zastąpienia w programie renderującym)**. Realistyczne rośliny trafiają do plików GLB; plik FBX dla D5 zawiera na razie proste bryły (z teksturami). Nasadzenie zmienione tuż przed zapisaniem pliku (automatyczny zapis wspólnej sesji) trafia raz jako prosta bryła, a uwagi połączenia to mówią; następny zapis lub **Zapisz teraz** przywraca jego rośliny. Niebo, grunt wokół działki i efekty świetlne należą do programu renderującego.

## Co zachowuje renderer

Twinmotion i D5 rozpoznają to, co przygotowałeś, po nazwie obiektu, nazwie materiału i miejscu obiektu w drzewie pliku. Lapin utrzymuje wszystkie trzy bez zmian od jednego zapisu do następnego:

- **Obiekty zachowują nazwy.** Każdy element dostaje przy pierwszym zapisie swoją nazwę i GlobalId i zachowuje tę nazwę, nawet jeśli zmienisz ją w Lapin.
- **Materiały zachowują nazwy.** Materiał zachowuje nazwę, którą miał przy pierwszym zapisie pliku, nawet jeśli zmienisz ją w Lapin, aby renderer nie stracił tego, co mu nadałeś. Nowy materiał wchodzi pod własną nazwą. Aby mimo to nadać plikowi nowe nazwy, wybierz **Zmień nazwy materiałów w rendererze…** ze stanu połączenia (poniżej): renderer widzi wtedy każdy przemianowany materiał jako nowy, bez tego, co tam na nim ustawiłeś. Cofnij odwraca zmianę nazw.
- **Drzewo pozostaje takie samo**: projekt, budynek, grupa na kondygnację, elementy. Element przeniesiony na inną kondygnację zmienia miejsce w drzewie, a Twinmotion resetuje to, co na nim zmieniłeś. Po takim zapisie stan połączenia pokazuje ostrzeżenie, z elementami wymienionymi w jego podpowiedzi. Jeśli często przenosisz elementy między kondygnacjami, zaznacz **Płasko (bez kondygnacji)**: każdy element jest wtedy bezpośrednio pod budynkiem, a przeniesienie między kondygnacjami niczego w drzewie nie zmienia.

Materiały wychodzą z Lapin kompletne (kolor, tekstury, chropowatość, metaliczność, szkło), więc nawet materiał zresetowany przez renderer wygląda dobrze.

## Połączenie na pasku stanu

![Stan połączenia na dolnym pasku](shots/send-to-renderer-status.webp)

Każde połączenie pojawia się na dolnym pasku jako *Twinmotion · Dom.render.glb · 12:03*: renderer, plik i godzina ostatniego zapisu. Kręci się, gdy plik jest zapisywany, i robi się czerwone, jeśli zapis się nie udał (plik zablokowany przez inny program, folder bez prawa zapisu); jego podpowiedź mówi dlaczego. Zapis projektu nigdy nie zawodzi z powodu połączenia.

Kliknij je, aby otworzyć jego menu:

- **Zapisz teraz** zapisuje plik od razu, nawet jeśli nic się nie zmieniło.
- **Edytuj…** otwiera okno na tym połączeniu.
- **Zmień nazwy materiałów w rendererze…** nadaje plikowi obecne nazwy materiałów (zobacz wyżej).
- **Pokaż w folderze** otwiera folder pliku.
- **Otwórz w Twinmotion** lub **Otwórz w D5 Render** otwiera plik programem, którym twój komputer otwiera ten rodzaj pliku.
- **Zatrzymaj** usuwa połączenie. Plik zostaje tam, gdzie jest; renderer zachowuje swoją scenę.

Połączenie jest częścią projektu: zapisuje się z nim, wraca przy otwarciu projektu i cofa się jak każda zmiana.
