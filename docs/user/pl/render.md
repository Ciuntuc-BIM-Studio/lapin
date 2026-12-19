---
title: Rendering
order: 72
summary: Renderuj widok 3D jak fotografię, ze śledzeniem odbijającego się światła, i zapisuj go jako obraz dowolnego rozmiaru.
---

# Rendering

Widok 3D można **wyrenderować**: światło jest śledzone tak, jak biegnie w rzeczywistości — od słońca, nieba i każdej lampy, odbijając się od ścian, podłóg i sufitów oraz przechodząc przez szkło — aż obraz wygląda jak fotografia. Lapin renderuje dokładnie to, co pokazuje widok (te same elementy, materiały i tekstury, to samo cięcie przekrojem lub przekrojem prostopadłościennym, te same kondygnacje i ukryte elementy), z własnym niebem i słońcem widoku w dniu i o godzinie projektu oraz z jego ekspozycją i balansem bieli.

Podgląd na żywo jest już bliski temu efektowi dzięki poświacie i światłu odbitemu (zobacz [Światła i noc](views.md#lights-and-the-night)); rendering pozostaje jednak dokładnym obrazem: każde światło z własnym cieniem, każde odbicie, lustra i szkło.

Rendering wymaga widoku **Średniego** lub **Realistycznego** (Widok → **Jakość wyświetlania**, zobacz [Realistyczny ze słońcem](views.md#realistic-with-the-sun)).

## Renderowanie widoku

Naciśnij **Renderuj** w prawym dolnym rogu widoku 3D (albo Widok → **Renderuj**). Obraz zaczyna się jako ziarnisty i wyostrza się próbka po próbce, gdy kamera pozostaje w bezruchu; obróć, przybliż lub przesuń widok, a rendering zacznie się od nowa, pokazując podgląd na żywo podczas ruchu kamery. Etykieta na dole pokazuje postęp (*128 próbek · 0:42*); zatrzymuje się, gdy obraz jest gotowy (domyślnie po 256 próbkach). **×** przywraca podgląd na żywo.

![Dom z cegły w południe, wyrenderowany: światło nieba, miękkie cienie słońca, faktura cegły](shots/render-exterior.webp)

Co ma wyrenderowany obraz, czego nie ma podgląd na żywo:

- **Odbijające się światło.** Pokój oświetlony swoimi lampami ma sufit rozjaśniony światłem odbitym od podłogi i ścian; narożnik jest ciemniejszy dlatego, że dociera do niego mniej światła, a nie z powodu sztucznego cieniowania.
- **Każde światło.** Podgląd na żywo rysuje tylko najbliższe światła i tylko kilka z cieniami; rendering uwzględnia je wszystkie, każde z własnym miękkim cieniem (żarówka ma kilka centymetrów średnicy, panel świetlny swój własny rozmiar), a rozkład IES producenta kształtuje światło oprawy.
- **Miękkie cienie słońca i światło nieba** z całego sklepienia nieba naraz.
- **Szkło**, które załamuje i odbija światło, oraz materiały tak chropowate lub błyszczące, jak wskazują ich mapy (zobacz [Zestawy tekstur](materials.md#texture-sets)).

## Ustawienia renderingu

Przycisk **Ustawienia…** na etykiecie (lub Widok → **Ustawienia renderingu**) otwiera okno dialogowe Rendering:

![Okno dialogowe Rendering](shots/render-dialog.webp)

- **Rozmiar**: bieżącego okna, **1080p** (1920 szerokości), **4K** (3840 szerokości), **8K** (7680 szerokości), **16K** (15360 szerokości) albo własny, do 16384 pikseli na bok; gotowe rozmiary zachowują proporcje widoku. Zapisany obraz jest renderowany w tym rozmiarze niezależnie od wielkości okna.
- **Gotowe po**: określonej liczbie **próbek** (od 64 do 4096: więcej oznacza czystszy, lecz wolniejszy obraz) albo określonej liczbie sekund.
- **Odszumianie** usuwa pozostałe ziarno. W widoku robi to własny odszumiacz programu Lapin, kierowany kolorami, normalnymi i głębią obrazu, dzięki czemu krawędzie, spoiny i tekstury pozostają ostre. Zapisany obraz w aplikacji desktopowej jest odszumiany przez Intel Open Image Denoise dostarczany z programem Lapin; w przeglądarce — przez własny odszumiacz Lapin.
- **Głębia ostrości**: bliższe i dalsze plany rozmywają się jak przez obiektyw aparatu. Kliknij **Wskaż w widoku** i kliknij miejsce, które ma być ostre; **przysłona** określa, jak mocno rozmywa się reszta (f/1.4 mocno, f/16 prawie wcale).
- **Ekspozycja** i **Balans bieli**: ustawienia widoku (Widok → **Jakość wyświetlania**) albo własne dla tego obrazu.

- **Plik**: **PNG, 8 bitów**, **PNG, 16 bitów** (subtelniejsze przejścia tonalne do późniejszej korekcji) lub **JPEG** (mniejszy rozmiar).

**Zapisz obraz…** renderuje obraz w wybranym rozmiarze i go zapisuje. Podczas renderowania widok pokazuje postęp powstawania obrazu, a okno informuje o zaawansowaniu (**Zatrzymaj** przerywa proces).

Rozmiar, format pliku, głębia ostrości, ekspozycja i balans bieli tworzą **zestaw ustawień renderingu** widoku: są zapisywane w projekcie razem z otwartym widokiem 3D, więc każdy zapisany widok 3D zachowuje własne ustawienia obrazu, a współpracownik otwierający projekt wyrenderuje go tak samo. **Gotowe po** i **Odszumianie** zależą od karty graficznej, dlatego pozostają zapisane na tym komputerze dla wszystkich widoków. Widok z projektu zapisanego starszą wersją programu, nieprzechowującą zestawu ustawień, wyświetla ustawienia zapisane na tym komputerze i zapisuje je w projekcie przy pierwszej zmianie.

## Obrazy statyczne

**Dowolny rozmiar.** Obraz większy, niż karta graficzna potrafi zmieścić (8K, 16K, wydruk 300 dpi), jest renderowany w częściach: kamera patrzy po kolei na jeden fragment obrazu, każdy fragment otrzymuje własne próbki i własne odszumianie, a następnie fragmenty są łączone. Każdy fragment jest renderowany nieco szerzej niż zachowywana część, aby odszumiacz miał prawdziwych sąsiadów na krawędziach i nie było widać żadnych szwów; między kolejnymi fragmentami różni się jedynie ziarno śledzenia promieni, czyli naturalne ziarno całego obrazu. Postęp zlicza kolejne fragmenty, a limit czasu dzieli się pomiędzy nie. Rozmiar pliku JPEG jest ograniczony przez płótno przeglądarki; gdy obraz jest zbyt duży, zapisz go jako PNG.

**Co znajduje się w pliku.** Każdy obraz niesie informację o tym, czym jest: projekt, widok, data i godzina, słońce (dzień i godzina, azymut i wysokość) oraz rozmiar i liczba próbek. PNG przechowuje te dane jako bloki tekstowe, a JPEG jako komentarz; wyświetli je każdy program graficzny pokazujący informacje tekstowe pliku.

**Kolejka renderingu.** Widok → **Kolejka renderowania** (albo **Kolejka renderowania…** w oknie Rendering) zawiera listę widoków 3D projektu. Zaznacz widoki do wyrenderowania i nadaj każdemu własny **rozmiar** (1080p, 4K, 8K lub własny), **jakość** (robocza 64 próbki, normalna 256, wysoka 1024) i **plik**. **Renderuj** otwiera kolejno każdy widok i zapisuje jego obraz o nazwie złożonej z projektu, widoku i rozmiaru we wskazanym folderze (przeglądarka pobiera pliki). Czas pokazany przy każdym widoku jest szacowany na podstawie ostatniego obrazu wyrenderowanego na tym komputerze; przed pierwszym renderingiem — na podstawie szybkości współczesnego laptopa.

![Kolejka renderingu](shots/render-queue.webp)

Widok, który się nie powiedzie (na przykład zabraknie pamięci karty graficznej), zostaje oznaczony jako **Niepowodzenie** wraz z przyczyną, a kolejka przechodzi do następnego; uruchom ją ponownie, a podejmie pracę od miejsca przerwania: gotowe obrazy nie są renderowane ponownie, a nieudany jest próbowany raz jeszcze. **Zatrzymaj** przerywa trwający obraz i zostawia pozostałe oczekujące. Kolejka działa, dopóki aplikacja jest otwarta, a jej okno widoczne (zminimalizowane lub zasłonięte okno może zostać wstrzymane przez system).

Lista kolejki (zaznaczone widoki, ich rozmiary, jakości i pliki) jest przechowywana na tym komputerze.

## Panoramy

Widok → **Panorama i wideo**, karta **Panorama**. Lapin renderuje widok 3D sześciokrotnie z miejsca, w którym stoi kamera 3D (cztery boki, góra i dół, po 90° każdy) i łączy je w jeden obraz 360° o wymiarach 4096 × 2048 lub 8192 × 4096, ze środkiem obrazu skierowanym tam, gdzie patrzy kamera. Plik (JPEG lub PNG) zawiera metadane sfery fotograficznej (GPano), których wymagają przeglądarki takie jak Facebook, Zdjęcia Google, Windows i gogle VR, aby pokazać go jako sferę do rozglądania się.

Pole **Wykonana przez** określa sposób renderowania każdej ściany sześcianu: **Śledzenie ścieżek** (ten sam silnik co w widoku Rendering, z wybraną liczbą próbek i odszumianiem z Ustawień renderingu; ściany są renderowane w częściach jak duży obraz statyczny, więc możliwe jest 8K) albo **Widok na żywo** (widok tak, jak rysuje go okno — znacznie szybszy; jego ściany mają rozmiar okna).

## Wideo

Karta **Wideo** renderuje po jednym obrazie na klatkę i zapisuje je jako **MP4 (H.264)** kodowane własnym koderem przeglądarki albo — gdy przeglądarka go nie ma — jako ponumerowane obrazy PNG (okno o tym informuje). To, co się porusza, wybiera się w sekcji **Co się porusza**:

- **Ścieżka kamery.** Ustaw widok 3D tam, gdzie zaczyna się film, i naciśnij **Dodaj klucz z widoku**; przesuń widok, dodaj kolejną klatkę kluczową i tak dalej. Każda klatka kluczowa ma swój czas w sekundach. Kamera przelatuje gładką ścieżką (krzywą Catmull-Rom) przez klatki kluczowe, mijając każdą w jej czasie, a jej pole widzenia podąża razem z nią. Ikona kamery obok klatki kluczowej przenosi do niej widok. Klatki kluczowe są przechowywane na tym komputerze dla każdego widoku 3D.
- **Poklatkowy ruch słońca.** Kamera pozostaje nieruchoma, a słońce przesuwa się od jednego dnia i godziny do drugich (tego samego dnia od rana do wieczora albo w kolejnych dniach pory roku o tej samej godzinie) w zadanym czasie w sekundach.

Wybierz rozmiar (720p, 1080p, 4K), liczbę klatek na sekundę oraz — dla śledzenia ścieżek — liczbę próbek na klatkę; okno pokazuje liczbę klatek i szacowany czas. **Zatrzymaj** przerywa nagrywanie wideo i niczego nie zapisuje. Każda wykonana lub nieudana panorama i wideo trafia na listę w [Kolejce renderingu](#still-images).

Obrazy pokazują to, co widać w widoku 3D (jego warstwy, fazy i przekrój prostopadłościenny), a model jest wyłącznie odczytywany: nic w projekcie nie ulega zmianie.

![Okno Panorama i wideo](shots/render-movie.webp)

## Drzewa i rośliny

W widoku realistycznym rośliny są rysowane szczegółowo (zobacz [Drzewa i krzewy](site.md#detailed-in-the-realistic-view)), a rendering uwzględnia je takimi, jakie są: liście i igły są wycinane z ich obrazów, dzięki czemu słońce prześwituje przez korony plamami, a cień jest nakrapiany. Ogród z kilkuset roślin dodaje do renderingu około miliona trójkątów i kilka sekund przed pierwszą próbką.

![Wyrenderowany ogród](shots/render-vegetation-traced.webp)

## Nocą

Ustaw godzinę po zachodzie słońca w Widok → **Słońce i cienie**: niebo ciemnieje, ekspozycja się otwiera, a oprawy oświetleniowe rozświetlają pomieszczenia (zobacz [Światła i noc](views.md#lights-and-the-night)). Rendering pokazuje wtedy pomieszczenia tak, jak oświetlają je ich lampy, ze światłem odbitym od ścian i sufitu; o zmierzchu w oknie nadal widać ostatni blask nieba.

![Salon o zmierzchu, oświetlony dwiema oprawami wpuszczanymi, lampą wiszącą i reflektorem](shots/render-interior.webp)

## Jak szybko

Niewielki dom renderuje się w 1080p przy 256 próbkach w około minutę na współczesnym komputerze; pokój nocą, w którym światło odbija się wielokrotnie, trwa dłużej. Obraz w oknie widoku jest renderowany w pikselach ekranu (na ekranie o wysokiej gęstości pikseli w połowie pikseli urządzenia), więc oczyszcza się szybciej; zapisany obraz jest renderowany w pełnym rozmiarze.

Niebo pochodzi z widoku: z lokalizacji projektu, dnia i godziny. Niebo sfotografowane (HDRI) przewidziane jest do późniejszej wersji.
