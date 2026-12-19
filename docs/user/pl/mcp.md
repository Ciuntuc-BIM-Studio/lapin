---
title: Połącz agenta AI
order: 129
summary: Pozwól agentowi AI (Claude Code, Claude Desktop, Gemini CLI, OpenCode z modelem lokalnym lub dowolnemu klientowi MCP) pracować w otwartym programie Lapin: ? → Połącz agenta AI podaje polecenia do skopiowania; jego zmiany widać od razu, a każda stanowi jeden krok cofania.
---

Agent AI może sterować otwartym programem Lapin za pomocą tych samych poleceń co interfejs. Odczytuje model, dodaje i zmienia elementy, pobiera przedmiary i rysunki, tworzy dokumenty i zapisuje projekt. To, co robi, pojawia się w oknie natychmiast, a **każda z jego zmian jest jednym krokiem cofania**, więc Ctrl+Z cofa ją tak samo jak wszystko, co zrobiłeś sam.

Połączenie korzysta z protokołu Model Context Protocol (MCP) — standardowego sposobu komunikacji klientów AI z programami — za pośrednictwem niewielkiego skryptu dostarczanego z programem Lapin. Działa wyłącznie z **aplikacją desktopową**: wersja przeglądarkowa programu Lapin nie ma na Twoim komputerze silnika, z którym agent mógłby się połączyć.

## Czego potrzebujesz

- Aplikacja desktopowa Lapin, **otwarta** podczas pracy agenta. Gdy otwartych jest kilka okien Lapin, agent wymienia, które są otwarte, a Ty wskazujesz jedno z nich (zobacz poniżej).
- **Node.js 22 lub nowszy** na komputerze (nodejs.org). Lapin go nie instaluje. W terminalu polecenie `node --version` pokazuje zainstalowaną wersję.
- Klient AI uruchamiający serwery MCP na Twoim komputerze: Claude Code, Claude Desktop, Gemini CLI lub inny.

## Połączenie z zainstalowanej aplikacji

1. Otwórz **? → Połącz agenta AI…** albo **Plik → Połącz agenta AI…** (to samo okno).
2. Okno sprawdza obecność Node.js na Twoim komputerze i informuje o wyniku: **Znaleziono Node 22.x**, **Znaleziono Node X, wymagany 22 lub nowszy** albo **Nie znaleziono Node** wraz z adresem do pobrania (nodejs.org i przycisk kopiujący link). Sprawdzenie niczego nie blokuje: polecenia poniżej pozostają dostępne w każdym przypadku.
3. Okno pokazuje położenie skryptu w zainstalowanym programie Lapin oraz polecenie dla każdego rodzaju klienta z przyciskiem **Kopiuj**.
4. **Claude Code**: skopiuj polecenie i uruchom je w terminalu. Wygląda ono tak:

   ```sh
   claude mcp add lapin -- node "/Applications/Lapin.app/Contents/Resources/resources/lapin-mcp.mjs"
   ```

   z Twoją własną ścieżką (jest w cudzysłowie, ponieważ ścieżka może zawierać spacje).
5. **Claude Desktop, Gemini CLI i inni klienci z ustawieniem `mcpServers`**: skopiuj JSON do pliku ustawień klienta, a następnie uruchom klienta ponownie.

   ```json
   {
     "mcpServers": {
       "lapin": { "command": "node", "args": ["<the path shown in the window>"] }
     }
   }
   ```

   Claude Desktop czyta plik `claude_desktop_config.json` (otwiera go Ustawienia → Developer → Edytuj konfigurację); Gemini CLI czyta `settings.json` w folderze `.gemini`. Jeśli plik ma już sekcję `mcpServers`, dopisz `lapin` obok pozostałych wpisów.
6. **OpenCode i model lokalny** (Ollama, LM Studio): skopiuj polecenie OpenCode i uruchom je w terminalu. Dodaje ono ten sam skrypt z **małym profilem**, przygotowanym dla modeli działających na Twoim własnym komputerze (zobacz *Model lokalny* poniżej):

   ```sh
   opencode mcp add lapin -- node "<the path shown in the window>" --profile small
   ```
7. Każdy inny klient uruchamiający serwer MCP przez stdio przyjmuje te same dwa elementy: polecenie `node` oraz ścieżkę do skryptu jako argument.

Następnie zapytaj agenta o model, na przykład: „wypisz ściany parteru”. Duży model zaczyna od `lapin_info`, które podaje mu produkt, jego moduły oraz każde polecenie z argumentami; mały model zamiast tego wyszukuje (`lapin_find`) i czyta podsumowanie projektu (`lapin_overview`), które zajmuje znacznie mniej miejsca.

## Model lokalny (Ollama, LM Studio, OpenCode)

Agent nie musi działać w chmurze. OpenCode działa na Twoim komputerze i sam wykrywa modele z **Ollama** i **LM Studio**, więc gdy jedno z nich jest uruchomione, model mający od 14 do 32 miliardów parametrów może pracować w Twoim programie Lapin i nic nie opuszcza komputera. Warto wypróbować modele dobrze obsługujące wywołania narzędzi, takie jak Qwen3-Coder; poniżej około 7 miliardów wywołania stają się zawodne.

Mały model ma mało miejsca do czytania, dlatego mostek ma **mały profil** (`--profile small` lub `LAPIN_MCP_PROFILE=small` w środowisku skryptu):

- 26 narzędzi, każde opisane w jednym wierszu, zamiast pełnej listy poleceń: model *wyszukuje* to, czego potrzebuje (`lapin_find`, `lapin_describe`), czyta projekt w kilku wierszach (`lapin_overview`, `lapin_elements`, `lapin_pick`) i każdą liczbę pobiera z silnika (`lapin_aggregate`), nigdy z własnego sumowania.
- Własne narzędzia do najczęstszych zmian: ścian, drzwi, okien, stropów, słupów, belek, pomieszczeń, kondygnacji, zmiany nazwy, usuwania, przesuwania, kopiowania na kondygnacje i zmiany typu ściany. Wszystko inne przechodzi przez `lapin_execute` z poleceniem znalezionym w wyszukiwaniu.
- Nieudane wywołanie podaje, co było źle i co istnieje w modelu („There is no storey G1. The storeys there are: Ground floor …”), dzięki czemu model może poprawnie spróbować ponownie.

Daj Ollamie kontekst o rozmiarze **co najmniej 16 000 tokenów** (uruchom ją z `OLLAMA_CONTEXT_LENGTH=16384`); przy krótkim domyślnym kontekście model zapomina początek rozmowy. Mały model nadal czasem zgaduje: sprawdzaj, co zrobił, i cofaj to, czego nie chcesz.

## Połączenie z folderu źródeł

Jeśli uruchamiasz Lapin ze źródeł (`pnpm dev`), użyj skryptu z repozytorium — dokładnie tego samego, który zawiera aplikacja:

```sh
claude mcp add lapin -- node /path/to/lapin-pro/scripts/lapin-mcp.mjs
```

Skrypt w aplikacji jest kopią tego pliku tworzoną podczas budowania, więc oba zawsze zachowują się identycznie.

## Co otrzymuje agent

| Narzędzie | Do czego służy |
|---|---|
| `lapin_find`, `lapin_describe`, `lapin_related` | Wyszukiwanie poleceń według tego, co chcesz zrobić, a następnie odczytanie jednego z nich: jego argumentów, przykładu i poleceń tworzących to, czego potrzebuje. |
| `lapin_overview`, `lapin_elements`, `lapin_aggregate` | Projekt w kilku wierszach (kondygnacje z identyfikatorami, elementy według klasy, typy); strona elementów wybranych według klasy, kondygnacji, typu lub warunków; liczby, sumy i średnie wyliczone przez silnik. |
| `lapin_neighbors`, `lapin_path`, `lapin_pick` | Z czym dany element jest powiązany, jak dwa elementy są ze sobą powiązane oraz elementy znalezione ze słów („drzwi na pierwszym piętrze”). |
| `lapin_info` | Produkt, jego moduły, każde polecenie z przyjmowanymi argumentami, zapytania oraz klasy z polami. Agent wywołuje je jako pierwsze. |
| `lapin_model` | Elementy (id, klasa, nazwa, kondygnacja, atrybuty), opcjonalnie tylko dla wybranych klas. |
| `lapin_execute` | Jedno polecenie, na przykład `architecture.addWall`. Długości podawane są w metrach. |
| `lapin_query` | Zapytanie, które niczego nie zmienia: rysunek, zestawienie, rzędna terenu w punkcie, z czego element jest zbudowany. |
| `lapin_quantities` | Ilości elementu. |
| `lapin_documents`, `lapin_document_export` | Dokumenty tekstowe projektu oraz zapis jednego z nich jako DOCX, ODT lub PDF w podanej ścieżce na komputerze. |
| `lapin_export_jg` | Model obliczeniowy jako plik JSON wymiany JG Structures wraz z raportem jego sprawdzeń. |
| `lapin_undo`, `lapin_redo` | Jeden krok wstecz lub naprzód. |
| `lapin_save` | Zapisanie projektu. |

Pełna lista ze szczegółami każdego narzędzia znajduje się w `docs/mcp.md` w kodzie źródłowym.

## Dom z rysunku (umiejętność Claude Code)

Kod źródłowy programu Lapin zawiera **umiejętność Claude Code** *plan-to-shell*, która zamienia rysunek rzutu domu (PNG lub JPG, PDF, zdjęcie szkicu) w model w otwartym programie Lapin poprzez [Bryłę główną](shell.md). Claude odczytuje rzut i jego skalę (z zapisanego wymiaru, nigdy na oko), pokazuje w tabeli to, co odczytał (osie, kondygnacje, każde pomieszczenie z powierzchnią, hol, schody, granice otwarte i przeszklone) i **czeka na Twoje potwierdzenie lub poprawki**. Następnie pisze notatnik i go uruchamia: obserwujesz bryłę główną w oknie krok po kroku (bryłę, linie, pomieszczenia, ściany między nimi, piętro, styl), dom powstaje jako jedna grupa, a Claude porównuje go z rysunkiem pomieszczenie po pomieszczeniu, wypisuje różnice i proponuje poprawki, które wprowadza dopiero wtedy, gdy je wybierzesz.

Aby używać jej z dowolnego folderu:

1. Skopiuj folder `.claude/skills/plan-to-shell` ze źródeł programu Lapin ([na GitHubie](https://github.com/Ciuntuc-BIM-Studio/lapin/tree/main/.claude/skills/plan-to-shell)) do `~/.claude/skills/` (w Windowsie `%USERPROFILE%\.claude\skills\`), tak abyś miał `~/.claude/skills/plan-to-shell/SKILL.md`.
2. Miej na komputerze Pythona 3.11 lub nowszego (`python3 --version`). Umiejętność korzysta z pakietu `lapinbim` dostarczanego wewnątrz zainstalowanej aplikacji; na macOS znajduje go sama, a na innych systemach Claude pyta o folder: katalog `python` obok ścieżki skryptu pokazywanej przez **? → Połącz agenta AI**.
3. Otwórz Lapin z nowym projektem (**Plik → Nowy**) i opcjonalnie połącz go jak wyżej, aby Claude mógł również odczytywać model przez MCP.
4. W Claude Code podaj rysunek i poproś na przykład: *„wymodeluj ten dom w programie Lapin na podstawie tego rzutu”*, *"model this house in Lapin from this plan"*, *"fă casa din planul ăsta"*. Umiejętność uruchamia się sama na słowa takie jak plan, rysunek, szkic, bryła; możesz też wywołać ją po nazwie: `/plan-to-shell`.

Napisany przez nią notatnik zapisuje się w Twoich skryptach (panel Skrypty → **Moje**): zmień liczbę w pierwszej komórce i kliknij **Uruchom wszystko**, a dom dostosuje się z zachowaniem tych samych identyfikatorów. Kliknij dom dwukrotnie, aby zmienić go w trybie edycji bryły głównej; **Rozbij** zamienia go w zwykłe elementy. Umiejętność wymaga na tyle nowej wersji programu Lapin, aby miała w bryle głównej polecenie **Dodaj kondygnację powyżej**; przy starszej wersji poinformuje o tym.

## Kilka otwartych okien programu Lapin

Gdy otwarty jest jeden program Lapin, skrypt odnajduje go sam. Gdy jest ich kilka, odpowiedź agenta wymienia je; aby wybrać konkretny, ustaw zmienną środowiskową dla skryptu: `LAPIN_PROJECT` (fragment nazwy lub ścieżki projektu) albo `LAPIN_PORT`. W Claude Code:

```sh
claude mcp add lapin -e LAPIN_PROJECT=House -- node "<path>"
```

W konfiguracji `mcpServers` dopisz `"env": { "LAPIN_PROJECT": "House" }` obok `command` i `args`.

## Warto wiedzieć

- Agent łączy się z programem Lapin wyłącznie na **Twoim własnym komputerze**: silnik nasłuchuje na adresie 127.0.0.1 i skrypt niczego nigdzie nie wysyła. To, co sam klient AI wysyła do swojego dostawcy, zależy od tego klienta — przeczytaj jego regulamin, zanim udostępnisz mu poufny projekt.
- Agent może popełniać błędy. Sprawdzaj to, co zrobił, i cofaj każdy krok, którego nie chcesz.
- To połączenie jest odrębne od **adresu MCP serwera CDE**, który pozwala klientowi AI sięgać do dokumentów i wydań projektu na Atrium Server bez otwartego programu Lapin. Konfiguruje się je w [Praca na serwerze CDE](cde-server.md).

Aby sterować z notatnika Pythona zamiast przez agenta, zobacz [Notatniki Jupyter](python.md#jupyter-notebooks): tym samym oknem Lapin można sterować z obu miejsc naraz.
