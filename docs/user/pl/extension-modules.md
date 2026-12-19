---
title: Moduły rozszerzeń
order: 126.5
summary: Instaluj moduły rozszerzeń z katalogu Lapin Extensions w aplikacji desktopowej — co mogą robić, ich licencja i umowa licencyjna, ponowne uruchomienie, wyłączanie, aktualizowanie i usuwanie oraz dlaczego Lapin może odmówić wczytania modułu.
---

## Czym jest moduł rozszerzenia

**Moduł rozszerzenia** dodaje narzędzia bezpośrednio do samego programu Lapin, a nie tylko zawartość do Twoich bibliotek: karty i przyciski na wstążce, widoki, okna dialogowe i polecenia wraz z kodem stojącym za nimi. Moduł zawiera część silnikową (skompilowany kod .NET), część interfejsu (wtyczkę) albo obie. Pakiety zawartości (meble, typy, wzory kreskowania…) są przez Lapina jedynie odczytywane; moduł **jest uruchamiany**.

Moduł może więc robić na Twoim komputerze **wszystko to, co Ty**: czytać i zmieniać Twoje pliki, korzystać z sieci, uruchamiać programy. Lapin informuje o tym wszędzie, gdzie taki moduł pokazuje: **Uruchamia kod z pełnym dostępem**. Dlatego moduły traktowane są inaczej niż cała reszta katalogu:

- publikować je mogą wyłącznie autorzy wskazani przez opiekuna katalogu, a ich **pełny kod źródłowy** jest przed dodaniem do listy czytany i zatwierdzany przez recenzenta;
- katalog **buduje pakiet ponownie z tego kodu źródłowego** i publikuje go tylko wtedy, gdy wynik jest bajt po bajcie identyczny ze zgłoszonym pakietem;
- katalog **podpisuje** pakiet, a Lapin sprawdza podpis oraz **każdy plik** zainstalowanego modułu przy każdym uruchomieniu.

Moduły działają **tylko w aplikacji desktopowej**. Lapin w przeglądarce wyświetla je w katalogu, ale nie oferuje przycisku **Zainstaluj**.

## Przed instalacją

Otwórz **Plik → Rozszerzenia…**, znajdź moduł w zakładce **Przeglądaj** i kliknij go. Jego szczegóły podają, oprócz autora, licencji i wersji Lapin, z którymi działa:

- informację, że *moduł rozszerzenia uruchamia kod mający pełny dostęp do wszystkiego, co możesz robić na tym komputerze*, że Lapin Extensions sprawdziło jego kod źródłowy i go podpisało oraz że działa wyłącznie w aplikacji desktopowej;
- **Prosi o**: co robi z tym dostępem według deklaracji autora (zmiana otwartego projektu, dostęp do internetu…);
- co zawiera, gdy autor to wymienia.

Jego strona w sklepie, [store.lapinbim.com](https://store.lapinbim.com), podaje to samo szerzej: wymagane moduły Lapina (edycja bez nich nie może go wczytać), commit kodu źródłowego, z którego zbudowano pakiet, tekst licencji oraz **umowę licencyjną**. Pobranie pliku stamtąd prosi najpierw o zaakceptowanie tej umowy; nie musisz pobierać pliku ręcznie, Lapin pobierze go za Ciebie.

## Instalacja

1. Kliknij **Zainstaluj**. Lapin pobiera pakiet i sprawdza jego rozmiar, sumę SHA-256 oraz podpis katalogu; plik zmieniony po drodze zostaje odrzucony i nic się nie instaluje.
2. Lapin wyświetla komunikat **Uruchamia kod z pełnym dostępem** z licencją modułu: **OK** kontynuuje, **Anuluj** przerywa.
3. Gdy moduł ma **umowę licencyjną**, Lapin pokazuje ją w następnym kroku wraz z jej wersją: zaakceptuj ją, aby zainstalować. Jeśli anulujesz którykolwiek z tych kroków, moduł nie zostanie zainstalowany (*Nie zainstalowano: warunki nie zostały zaakceptowane.*).
4. Karta **Zainstalowane** wymienia go teraz z opisem *Wczyta się po ponownym uruchomieniu Lapin.*, a góra listy informuje: *Zmiany w modułach rozszerzeń wchodzą w życie po ponownym uruchomieniu Lapin.* Kliknij **Uruchom ponownie teraz**: Lapin zapisuje Twoją pracę (lub o to pyta), zamyka się i uruchamia ponownie.

Po ponownym uruchomieniu narzędzia modułu znajdują się tam, gdzie umieścił je autor (własna grupa na karcie wstążki, panel lub okno dialogowe). Lapin zapamiętuje zaakceptowaną wersję umowy; aktualizacja z nową wersją umowy zapyta Cię ponownie.

## Zainstalowane: włączanie, wyłączanie, aktualizacja, odinstalowanie

Każdy moduł w **Zainstalowanych** pokazuje oznaczenie **Uruchamia kod z pełnym dostępem**, przełącznik **Włączone** oraz wynik bieżącego uruchomienia. Każda zmiana wchodzi w życie przy następnym uruchomieniu, a przycisk **Uruchom ponownie teraz** pojawia się od razu, gdy jakaś zmiana oczekuje:

- wyłączony przełącznik **Włączone**: *Wyłączy się po ponownym uruchomieniu Lapin.*, a potem *Wyłączone.* Moduł pozostaje zainstalowany, ale nie jest wczytywany. Włącz go z powrotem w ten sam sposób.
- **Aktualizuj**, gdy katalog ma nowszą wersję: nowa wersja jest pobierana i sprawdzana obok działającej (*Nowa wersja wczyta się po ponownym uruchomieniu Lapin:* z jej numerem); stara jest usuwana przy kolejnym uruchomieniu.
- **Odinstaluj**: *Zostanie usunięty po ponownym uruchomieniu Lapin.* Jego pliki są usuwane przy następnym uruchomieniu, zanim cokolwiek zostanie wczytane.

Projekt, w którym użyto modułu, nadal otwiera się bez niego, w edycji bez niego lub po jego odinstalowaniu: Lapin zachowuje to, co moduł utworzył w projekcie, w niezmienionej postaci i zapisuje to z powrotem bez zmian, więc nic nie ginie po ponownej instalacji modułu.

## Kiedy Lapin nie wczytuje modułu

Lapin sprawdza każdy zainstalowany moduł przy każdym uruchomieniu, a moduł, który nie przejdzie kontroli, nie jest wczytywany: Lapin uruchamia się bez niego, a **Zainstalowane** pokazuje *Nie wczytano:* z podaniem powodu. Najczęstsze powody:

| Komunikat | Co zrobić |
|---|---|
| jego plik *został zmieniony* albo *brakuje go* | zainstaluj go ponownie (odinstaluj, uruchom ponownie, zainstaluj) |
| *wymaga* modułu, *którego ta edycja nie posiada* | użyj edycji Lapin posiadającej ten moduł (np. Planowanie i Koszty dla modułu planowania) |
| został utworzony dla nowszego Lapina | zaktualizuj Lapin (Pomoc → Sprawdź aktualizacje) |
| *Nie udało się go wczytać* albo *Nie udało się go uruchomić*, z błędem | został zbudowany dla wersji silnika Lapin, która się zmieniła: poczekaj na aktualizację modułu lub poinformuj jego autora |

Gdy część interfejsu modułu nie może działać (wymaga nowszego Lapina lub zawodzi podczas wczytywania), Lapin uruchamia się bez tej części, wyświetla *Rozszerzenia: ich interfejsy nie zostały wczytane:* z ich nazwami, a **Zainstalowane** pokazuje *Pominięto jego interfejs:* wraz z powodem.

Wersja wycofana przez Lapin Extensions po publikacji nie jest już oferowana w katalogu i Lapin jej nie zainstaluje. Lapin pobiera listę wycofanych wersji razem z katalogiem, sprawdza podpis Lapin Extensions i przechowuje ją na tym komputerze, więc działa także w trybie offline. Wycofany moduł rozszerzenia pokazuje *Wycofane przez Lapin Extensions; zostanie wyłączony po ponownym uruchomieniu Lapin:* z powodem, a od kolejnego uruchomienia *Wycofane przez Lapin Extensions:* (nie jest już wczytywany). Wycofany pakiet zawartości pozostaje zainstalowany i informuje o tym wraz z powodem.

Jeśli otworzysz projekt zawierający dane rozszerzenia, którego nie masz zainstalowanego (lub masz je wyłączone), Lapin informuje o tym jednorazowo: *Ten projekt korzysta z … (rozszerzenie), które nie jest zainstalowane. Jego dane są zachowane i nienaruszone.* Dane te pozostają w projekcie i są zapisywane w niezmienionej postaci; **Otwórz Rozszerzenia** przenosi do katalogu (lub do **Zainstalowanych**, gdy rozszerzenie zostało tylko wyłączone), aby je zainstalować lub włączyć. Zamknij powiadomienie przyciskiem ✕.

Zobacz także [Rozszerzenia](extensions.md) — opis katalogu, pakietów zawartości, skryptów oraz płatnych rozszerzeń.
