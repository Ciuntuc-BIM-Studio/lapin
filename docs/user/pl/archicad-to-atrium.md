---
title: Z Archicada do CDE
order: 128
summary: Wyślij model otwarty w Archicadzie do swojego projektu CDE jako dokument referencyjny jednym poleceniem, bez otwierania Lapin, używając Tapir i osobistego tokenu dostępu.
---

Jeśli twoje biuro projektuje w Archicadzie i przechowuje dokumenty na serwerze CDE (Atrium Server, takim jak cde.lapinbim.com), mały skrypt może zapisać otwarty model jako plik IFC i dodać go do projektu jako **dokument referencyjny typu Model**, z terminala, przy zamkniętym Lapin. Skrypt to `scripts/archicad-to-atrium.mjs` w repozytorium Lapin. Wymaga tylko Node 22 i niczego więcej (żadnych pakietów).

Przy otwartym Lapin drugą drogą jest **Plik → Archicad → Pobierz…**, a następnie **Zapisz na serwerze**; ta strona dotyczy sytuacji, gdy chcesz umieścić plik tylko w CDE.

## Jednorazowa konfiguracja

1. **Zainstaluj Tapir** w Archicadzie: pobierz dodatek dla swojej wersji Archicada ze strony [wydań Tapir](https://github.com/ENZYME-APD/tapir-archicad-automation/releases) (licencja MIT), umieść go w folderze dodatków Archicada i uruchom ponownie Archicada. Skrypt wymaga wersji **Tapir 2.0 lub nowszej**; informuje o tym, jeśli wersja jest starsza.
2. **Utwórz token dostępu** w CDE: zaloguj się na serwer, otwórz **Tokeny dostępu**, **Nowy token**, nadaj mu nazwę, zakres **read+write** oraz datę wygaśnięcia, a następnie skopiuj go, gdy zostanie wyświetlony (pokazywany jest tylko raz).
3. **Umieść token w zmiennych środowiskowych**, nigdy w wierszu poleceń, w projekcie ani na czacie:

   ```sh
   export ATRIUM_TOKEN=atrium_pat_…
   ```

   W programie Windows PowerShell: `$env:ATRIUM_TOKEN = "atrium_pat_…"`. Token przestaje działać po upływie ważności, a w dowolnym momencie możesz go unieważnić w tym samym panelu.

## Uruchomienie

Otwórz projekt w Archicadzie, a następnie w folderze Lapin uruchom:

```sh
node scripts/archicad-to-atrium.mjs --project <the project's id>
```

Skrypt odnajduje uruchomionego Archicada (porty 19723–19744), zapisuje plik IFC do pliku tymczasowego przy użyciu translatora eksportu, którego użyłoby okno Zapisz w Archicadzie, wysyła go na serwer i wypisuje, co dodał: rozmiar pliku i sumę SHA-256, identyfikator dokumentu oraz jego folder. Plik tymczasowy jest następnie usuwany. Bez opcji `--project` skrypt używa twojego jedynego projektu lub wypisuje ich listę.

| Opcja | Działanie |
|---|---|
| `--server <url>` | Adres CDE; domyślnie `https://cde.lapinbim.com`. Dla serwera na własnym komputerze: `http://127.0.0.1:5280`. |
| `--project <id>` | Projekt; jeśli go pominiesz, a masz kilka projektów, skrypt wyświetli ich listę. |
| `--title`, `--discipline`, `--phase`, `--folder` | Pola dokumentu. Folder to domyślnie folder typu Model. |
| `--port <n>` | Który Archicad, gdy otwartych jest kilka; `--list-instances` pokazuje je wraz z nazwami projektów. |
| `--translator <name>` | Translator eksportu IFC według nazwy; `--list-translators` wyświetla listę. `--elements` wybiera następnie, co jest eksportowane. |
| `--ifczip` | Zapisuje skompresowany plik `.ifczip` (tworzony przez Archicada), znacznie mniejszy. |
| `--out <file>` | Zachowuje plik IFC pod tą ścieżką. |
| `--no-project-info` | Nie proponuje Informacji o projekcie z Archicada (zobacz niżej). |
| `--dry-run` | Eksportuje plik i zatrzymuje się; nic nie jest wysyłane na serwer. |

Kody wyjścia: 0 wykonano, 1 błąd, 2 błędne użycie, 3 Archicad lub Tapir, 4 serwer (token, uprawnienia, odmowa).

Po wysłaniu modelu skrypt odczytuje **Informacje o projekcie** z Archicada i proponuje je do informacji o projekcie na serwerze (narzędzie MCP `cde_project_info_propose`, źródło Archicad, wskazujące właśnie dodany dokument). Wypisuje numer propozycji i liczbę zawartych w niej zmian lub informację, że nic się nie różni. Właściciel stosuje ją na karcie **Publikowanie → Informacje o projekcie** w CDE; do tego czasu nic na serwerze się nie zmienia. Jeśli Archicad ma otwarte okno dialogowe albo serwer jest starszy niż ta funkcja, skrypt informuje o tym, a model pozostaje dodany. `--no-project-info` pomija ten krok.

## Warto wiedzieć

- Skrypt wyłącznie **odczytuje** dane z Archicada i zapisuje jeden plik w folderze tymczasowym. Nie zapisuje, nie zmienia ani nie zamyka twojego projektu.
- Archicad odpowiada „trwa wprowadzanie danych przez użytkownika” (*ongoing user input*), gdy otwarte jest polecenie lub okno dialogowe; skrypt czeka, aż będzie wolny.
- **Tryb demo** Archicada eksportuje model normalnie. Nazwany translator może zostać odrzucony (eksport zgłasza wtedy „Failed to save the project as IFC”); pomiń `--translator`, aby użyć domyślnego translatora Archicada.
- Plik do 12 MiB przesyłany jest bezpośrednio w wywołaniu; większy trafia przez wznawiane przesyłanie serwera w częściach i przy ponownym uruchomieniu kontynuuje od miejsca zatrzymania.
- Token trafia wyłącznie pod adres MCP serwera; skrypt nigdy nie zapisuje go na dysku.

## Z palety Pythona w Archicadzie

Skrypt jest programem wiersza poleceń. Jeśli twoja paleta Pythona uruchamia zwykłego Pythona, może go wywołać za pomocą `subprocess.run(["node", "scripts/archicad-to-atrium.mjs", "--project", "<id>"], env={**os.environ, "ATRIUM_TOKEN": token})`, pobierając token ze środowiska. Nie testowaliśmy tego z poziomu palety, więc uruchom skrypt z terminala, jeśli tam nie zadziała.
