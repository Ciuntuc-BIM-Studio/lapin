---
title: Dokumenty referencyjne
order: 127
summary: Przechowuj otrzymywane przez projekt dokumenty (decyzję o warunkach zabudowy, pozwolenia i uzgodnienia, wypisy z ksiąg wieczystych, opracowania, modele branżystów) w jednym rejestrze z ich folderem, numerem, datami i ważnością oraz listą kontrolną uzgodnień.
---

Projekt nie tylko wydaje dokumenty, ale również je **otrzymuje**: decyzję o warunkach zabudowy, pozwolenia i uzgodnienia, wypis z księgi wieczystej, mapę do celów projektowych, badania geotechniczne, plik IFC od branżysty. **Zarządzaj → Dokumenty referencyjne…** przechowuje je w rejestrze wewnątrz projektu, obok wydań. Nic tutaj nie jest kontenerem obiegu ISO 19650: dokument otrzymany nie przechodzi z WIP do Published. Ma własny status.

Rejestr działa w aplikacji desktopowej i w przeglądarce, z serwerem lub bez niego. Dokumenty i ich pliki są zapisywane w pliku projektu.

![Folder pozwoleń ze znacznikiem pozwolenia](shots/reference-documents.webp)

## Okno

Po lewej stronie znajduje się **drzewo folderów** z licznikiem przy każdym folderze. Dwa foldery na dole, *Wydane dokumenty tekstowe* oraz *Wydane rysunki*, są wyszarzone: pokazują to, co projekt wydał, i nie można na nie niczego upuszczać. Pośrodku jest **lista** (typ, tytuł, wystawca, numer, data, ważny do, status), którą filtrujesz według tekstu, typu, fazy, statusu lub *Wygasa w ciągu N dni*; kliknij nagłówek kolumny, aby posortować. Po prawej stronie znajduje się zaznaczony dokument.

## Dodawanie dokumentów

**Upuść pliki w dowolnym miejscu okna** albo użyj **Dodaj pliki…**. Każdy plik staje się dokumentem w folderze, który oglądasz (albo w folderze przypisanym do jego typu). Plik przechowywany już przez inny dokument jest mimo to dodawany, a okno o tym informuje. Plik przekraczający limit rozmiaru nie jest trzymany w pliku projektu (zapisywany jest tylko jego odcisk): okno wskazuje, który to plik.

**Nowe zapytanie** tworzy dokument, o który wystąpiłeś, ale jeszcze go nie otrzymałeś — bez pliku. Gdy plik nadejdzie, dołącz go, a dokument zmieni status na *Otrzymany*.

Przeciągnij dokument (albo kilka, przytrzymując Ctrl lub Cmd) na folder, aby go przenieść. Gdy projekt ma folder (Zarządzaj → Ustawienia projektu… → Folder projektu), plik każdego dokumentu jest też kopiowany tam do katalogu `Reference/`, w tych samych podfolderach, i przenosi się razem z dokumentem.

## Dokument

Formularz dokumentu przechowuje tytuł, typ, wystawcę, numer, datę, ważność, fazy, rolę i folder oraz dodatkowe pola jego typu. Pliki można przeglądać (PDF strona po stronie, obraz bezpośrednio w oknie), zapisać jako kopię, odłączyć od dokumentu lub dopisać kolejne. Plik IFC (lub .ifczip) udostępnia przycisk **Otwórz jako powiązanie**: otwiera się w projekcie jako łącze tylko do odczytu, tak jak Plik → Podłącz IFC…. Plik, którego projekt nie przechowuje lokalnie (przekraczający limit rozmiaru, na serwerze), jest najpierw pobierany z serwera.

**Zaproponuj** odczytuje tekst pliku i proponuje numer, datę, wystawcę, typ i ważność, każdą wartość wraz ze słowami, z których ją odczytano. Zaznaczasz to, co się zgadza, i zatwierdzasz; nic nie jest zapisywane bez Ciebie. Skan nie ma warstwy tekstowej, więc nie daje podpowiedzi. Na karcie **Dokumenty** serwera CDE **Zaproponuj** pyta serwer, który czyta tekst pliku według tych samych reguł (zbyt stary serwer poinformuje o tym). Ważność wynikająca wyłącznie ze standardowego okresu dla danego typu jest oznaczona jako *orientacyjna*: liczą się daty wpisane na dokumencie.

![Podpowiedź wraz ze słowami, z których odczytano każdą wartość](shots/reference-suggest.webp)

Nic nie znika bez śladu. **Zastąpiony przez…** łączy dokument z jego nowszą wersją; **Wycofaj…** pyta o powód i zachowuje wpis w rejestrze. **Usuń…** służy do usuwania pliku dodanego przez pomyłkę.

## Lista kontrolna decyzji

Dokument typu *Decyzja o warunkach zabudowy* ma kartę **Lista kontrolna**: wymagane przez nią pozwolenia i opracowania. Zaznacz je z listy albo wpisz własne. Połącz każdą pozycję z dokumentem, który na nią odpowiada, albo naciśnij **Zamów**, aby utworzyć zamówiony dokument i od razu go połączyć. Każda pozycja ma stan *brakujący*, *zamówiony*, *otrzymany* lub *wygasły*, a podsumowanie mówi, ile nadal brakuje.

![Lista kontrolna: jedno pozwolenie otrzymane, jedno zamówione, jedno brakujące](shots/reference-checklist.webp)

Lista dostarczana z programem Lapin jest orientacyjna. Przepisy i okresy ważności należą do Ciebie: Lapin nigdy nie określa terminu ustawowego.

Proponowana lista należy do projektu: edytuje się ją w **Foldery i typy → Lista kontrolna**. Zmień nazwę pozycji, przypisz jej folder, do którego trafia zamówiony dokument, ustaw kolejność listy, usuń pozycje, dodaj własne (**Nowa pozycja**) i kliknij **Zapisz listę kontrolną**. **Lista orientacyjna** przywraca domyślną listę Lapin. Decyzja zachowuje zaznaczone przez siebie pozycje niezależnie od późniejszych zmian listy. Na serwerze CDE lista należy do serwera i w ten sam sposób edytują ją jego właściciele.

![Proponowana lista kontrolna w oknie Foldery i typy](shots/reference-checklist-offered.webp)

## Ważność

Otrzymany dokument po dacie *ważny do* jest **wygasły**; dokument, którego ważność kończy się w ciągu 30 dni, jest *wygasający*. Pasek stanu zlicza je; kliknięcie otwiera okno przefiltrowane według nich. Gdy ich nie ma, nic nie jest wyświetlane.

![Licznik na pasku stanu](shots/reference-expiring.webp)

## Foldery i typy

**Foldery i typy** edytuje własną kopię drzewa folderów projektu (zmiana nazwy, dodawanie, zmiana kolejności, usuwanie: folder z dokumentami zostaje, dopóki ich nie przeniesiesz), język nazw folderów na dysku, listę typów dokumentów z ich folderem, zwykłą ważnością i dodatkowymi polami oraz limit rozmiaru, powyżej którego plik nie jest zapisywany w pliku projektu. Projekt utworzony w rumuńskim interfejsie zaczyna z rumuńskimi nazwami folderów.

## Skanuj folder

W aplikacji desktopowej, gdy projekt ma folder, **Przeskanuj folder** wyświetla pliki z jego podfolderu `Reference/`, których nie ma w rejestrze, wraz z folderem i typem sugerowanym przez ich ścieżkę, aby można je było dodać. Wykazuje także kopie z rejestru, których tam brakuje albo które leżą w innym folderze. Źródłem prawdy jest rejestr: plik znikający z dysku to ostrzeżenie, nigdy automatyczne usunięcie.

## W dokumentach tekstowych

Dokumenty tekstowe odczytują rejestr (zobacz [Dokumenty](documents.md#reference-documents-in-a-document)):

- **Pola** `{{ref.<type>.number}}`, `.date`, `.issuer`, `.validUntil` oraz `.title` zwracają najnowszy otrzymany dokument danego typu, który nadal jest ważny (według własnej daty): `{{ref.cu.number}}` to numer decyzji o warunkach zabudowy. Dokumenty wygasłe, zastąpione, wycofane i zamówione nigdy nie są odczytywane. `{{ref.<type>.count}}` podaje, ile jest ważnych dokumentów. Daty zapisywane są w języku dokumentu.
- **Powtarzanie po** *Dokumentach referencyjnych* (`{{reference.title}}`, `.number`, `.issuer`, `.date`, `.status`, `.folderPath`, `.pages`, dodatkowe pola typu…) oraz po *Liście kontrolnej decyzji* (`{{check.label}}`, `.stateText` oraz numer, data i wystawca dokumentu, który na nią odpowiada).
- **Tabele**: *Pozwolenia i uzgodnienia* (lista kontrolna decyzji wraz z odpowiadającymi jej dokumentami) oraz *Dokumenty referencyjne* (filtrowane według typu, folderu i statusu).

Odczytywana decyzja to najnowsza otrzymana i nadal ważna decyzja.

![Lista pozwoleń i uzgodnień wypełniona z rejestru](shots/documents-permits.webp)

## Wysyłanie wraz z wydaniem

**Zarządzaj → Wydaj…** ma opcję **Dołącz dokumenty referencyjne**. Zaznacz dokumenty pojedynczo albo zaznacz folder, aby objąć dokumenty w nim i w jego podfolderach (dokument zamówiony nie ma pliku i nie może zostać wysłany; folder pomija dokumenty zastąpione i wycofane). Ich pliki trafiają do wydania jako kopie pod własnymi nazwami (drugi plik o tej samej nazwie otrzymuje numer; okno pokazuje nazwy, jakie będą miały pliki, oznaczając te ponumerowane), są wymienione w protokole przekazania (rodzaj `REF`, z numerem i tytułem dokumentu) oraz w manifeście z ich skrótem SHA-256. Na serwerze CDE są to pliki wydania, a nie dokumenty rejestru.

![Wydanie: zaznaczona decyzja i folder pozwoleń](shots/issue-references.webp)

Plik przekraczający limit rozmiaru nie znajduje się w pliku projektu. Jest wtedy najpierw pobierany z serwera projektu. Bez serwera używana jest kopia z folderu projektu albo plik, z którego został dodany. Gdy nie uda się go nigdzie znaleźć, zostaje pominięty w wydaniu, a Lapin informuje, którego pliku zabrakło.

## Z serwerem

W projekcie przechowywanym na serwerze CDE dokumenty są trzymane także tam, a **źródłem prawdy jest serwer**. **Synchronizuj problemy i dokumenty** (Plik → Współpraca → Współpraca…) pobiera dokumenty z serwera do projektu i wysyła Twoje; **Zapisz na serwerze** oraz **Pobierz najnowsze** robią to samo razem z wydaniami. Dokumenty są dopasowywane po swoim identyfikatorze i scalane pole po polu: gdy dwie osoby zmieniły to samo pole, zostaje wartość ostatniego zapisującego, a Lapin podaje, ile zmian spotkało się ze zmianą kogoś innego. Zmiany innych osób są wymienione imiennie.

- Plik przekraczający limit rozmiaru zostaje na serwerze, a nie w Twoim pliku projektu. Jest pobierany, gdy go otwierasz, przeglądasz lub zapisujesz jako kopię.
- Usuwanie podlega rolom: przeglądający czytają, edytorzy dodają i zmieniają dokumenty dodane przez siebie, właściciele zmieniają dowolny dokument, usuwają dokumenty oraz edytują foldery i typy. Zmiana odrzucona przez serwer (Twoja rola na nią nie pozwala) wraca do poprzedniego stanu, a Lapin wyjaśnia dlaczego.
- Ten sam rejestr znajduje się na stronie projektu w przeglądarce, na karcie **Dokumenty**, w ogóle bez otwierania projektu: zobacz [Serwer CDE](cde-server.md). Plik IFC branżysty otwiera się tam w przeglądarce w 3D tylko do odczytu — samodzielnie lub podłączony do najnowszego commitu projektu — wraz z raportem IDS sporządzonym przez serwer.
