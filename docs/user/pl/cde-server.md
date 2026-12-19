---
title: Praca na serwerze CDE
order: 126
summary: Zaloguj się na serwer CDE swojego biura (Atrium Server, taki jak cde.lapinbim.com), sklonuj projekt, zapisuj swoją pracę na serwerze i pobieraj pracę innych, utrzymuj spójność uwag, połącz klienta AI przez adres serwera lub token dostępu oraz — jako administrator — zarządzaj kontami i projektami.
---

Serwer CDE przechowuje projekty twojego biura w jednym miejscu: każdy zapis wraz z autorem i notatką, wersje i tagi wydań, członków każdego projektu i ich role oraz uwagi (tematy BCF), na które wszyscy odpowiadają. Lapin współpracuje z nim z poziomu aplikacji desktopowej i przeglądarki. Serwer firmy znajduje się pod adresem **cde.lapinbim.com**; twoje biuro może uruchomić własny, Atrium Server, który jest darmowy.

Nie ma samodzielnej rejestracji: administrator serwera tworzy twoje konto i przekazuje ci pierwsze hasło, które zmieniasz po zalogowaniu.

## Logowanie

**W przeglądarce** otwórz adres serwera. Ekran startowy pyta o twój adres e-mail i hasło. Zamknięcie karty wylogowuje cię; odświeżenie utrzymuje zalogowanie.

**W aplikacji desktopowej** otwórz **Plik → Współpraca → Współpraca…**, wybierz **Serwer**, wpisz adres serwera i zaloguj się. Gdy serwer to oferuje, **Zaloguj się przez przeglądarkę** otwiera własną stronę logowania serwera w twojej przeglądarce: sprawdź, czy pasek adresu pokazuje twój serwer, zaloguj się tam i zezwól Lapin; hasło wpisywane jest na stronie serwera i nigdy nie trafia do Lapin, a Lapin przechodzi dalej sam, gdy przeglądarka wróci (**Anuluj** kończy oczekiwanie). Obok pozostaje formularz e-maila i hasła. Aplikacja zapamiętuje logowanie na kolejny raz na tym komputerze, nigdy w projekcie.

Po zalogowaniu **Zmień hasło…** ustawia twoje własne hasło; pozostałe twoje sesje logowania zostają zakończone.

## Projekty i ich strony

W przeglądarce ekran startowy wypisuje projekty, których jesteś członkiem, wraz z twoją rolą w każdym z nich:

- **Czytelnik** przegląda, pobiera kopie i komentuje uwagi;
- **Edytor** także zapisuje na serwerze oraz tworzy i zmienia uwagi;
- **Właściciel** robi wszystko oraz zarządza członkami projektu i regułami.

Strona projektu pokazuje historię jego głównej linii (kto zapisał, kiedy, z jaką notatką oraz wersje i tagi wydań utworzone z każdego zapisu), gałęzie w toku, **Aktywność**, **Członków** i **Reguły**.

W aplikacji desktopowej Plik → Współpraca → Współpraca… pokazuje Publikowanie, Aktywność i Reguły projektu, z którym połączony jest plik.

**Tag wydania** to wydanie utworzone przez **Zarządzaj → Wydaj…** (jego rewizja, status, kontener i pliki), gdy znajduje się już na serwerze; nigdy się nie zmienia.

**Aktywność** wypisuje od najnowszych zapisy na serwer, wersje i tagi wydań, zgłoszenia do publikacji i decyzje o nich oraz każdą zmianę w uwadze: kto ją utworzył, skomentował, zmienił jej status, przypisał ją. **Więcej** wczytuje starsze wpisy.

**Członkowie**: właściciele dodają osobę mającą konto na serwerze (po adresie e-mail), zmieniają rolę lub usuwają członka. Projekt zawsze zachowuje co najmniej jednego właściciela.

**Reguły** (zmieniają je właściciele; pozostali je czytają):

- kto zapisuje na głównej linii: edytorzy i właściciele albo tylko właściciele;
- kto tworzy tagi wydań bezpośrednio: tylko właściciele albo edytorzy i właściciele;
- kto zatwierdza zgłoszenia: tylko właściciele albo edytorzy i właściciele;
- kto komentuje uwagi: wszyscy, także obserwatorzy, albo edytorzy i właściciele;
- kto zamyka uwagę: jej autor i właściciele albo każdy, kto może ją zmieniać;
- czy status **Rozwiązana** wymaga komentarza wyjaśniającego, jak została rozwiązana.

## Klonowanie, zapis na serwerze, pobieranie najnowszych

**Sklonuj do pracy** pobiera projekt wraz z jego historią. W przeglądarce kopia żyje w przeglądarce, dopóki nie zapiszesz na serwerze; w aplikacji desktopowej trafia do nowego pliku.

**Plik → Współpraca → Zapisz na serwerze…** prosi o krótką notatkę i wysyła twoją pracę. Pasek stanu wyświetla **Nie zapisano na serwerze**, gdy masz pracę, której serwer jeszcze nie otrzymał; kliknięcie otwiera Zapisz na serwerze.

**Plik → Współpraca → Pobierz najnowsze z serwera** przenosi do twojego projektu zapisy innych osób, w jednym kroku cofania.

**Otwórz najnowszą wersję, tylko do odczytu** (w przeglądarce) otwiera ostatni zapis do podglądu: nic nie wraca na serwer. Każdy zapis można też pobrać jako plik `.lapin` lub jako jego kopię IFC.

## Gdy zapisały dwie osoby

Jeśli ktoś zapisał na serwerze po twoim ostatnim pobraniu najnowszych, twój zapis jest odrzucany i otwiera się **Plik → Współpraca → Współpraca…** z wyborami:

- **Zachowaj moją pracę jako gałąź** wysyła twoją pracę na serwer jako gałąź w toku (nazwaną od ciebie i daty), a następnie doprowadza twój projekt do najnowszej wersji na serwerze;
- **Odrzuć moje commity** doprowadza twój projekt do najnowszej wersji na serwerze; twoje zatwierdzenia pozostają w pliku jako lokalna gałąź.

## Uwagi

W projekcie, którego zdalnym repozytorium jest serwer CDE, **Zarządzaj → Uwagi do modelu…** pokazuje uwagi z serwera. Uwagi w projekcie i uwagi na serwerze to te same tematy, synchronizowane przez ich GUID; serwer jest wzorcem, a projekt przechowuje kopię do pracy offline.

**Synchronizuj problemy** (w oknie uwag) pobiera to, co zmieniło się na serwerze (w jednym kroku cofania), i wysyła to, co zmieniłeś ty. W oknie Plik → Współpraca → Współpraca… przycisk nazywa się **Synchronizuj problemy i dokumenty**: synchronizuje on również [dokumenty referencyjne](reference-documents.md) projektu z serwerowymi (serwer jest źródłem prawdy, pole po polu wygrywa ostatni zapisujący; pliki przekraczające limit rozmiaru projektu pozostają na serwerze i są pobierane przy otwarciu). Zapisz na serwerze i Pobierz najnowsze także synchronizują uwagi i dokumenty. Serwer nieprzechowujący dokumentów referencyjnych informuje o tym i nic innego się nie dzieje.

- Dwie osoby zmieniające **różne pola** jednej uwagi (jedna priorytet, druga opis) zachowują obie swoje zmiany.
- Gdy dwie osoby zmienią **to samo pole**, wygrywa ta, która zsynchronizuje się jako ostatnia. Aktywność pokazuje, kto co zmienił.
- Nowy komentarz trafia na serwer przed zmianą statusu, więc status **Rozwiązana** znajduje wyjaśniający go komentarz.
- Usunięta przez ciebie uwaga jest usuwana na serwerze, gdy pozwala na to twoja rola (właściciele); w przeciwnym razie wraca przy następnej synchronizacji.

To, na co nie pozwala twoja rola, jest wyszarzone:

- obserwatorzy nie tworzą uwag; obserwator przypisany do uwagi zmienia tylko jej status;
- edytorzy zmieniają uwagi, które utworzyli lub do których są przypisani;
- tylko autor uwagi lub właściciel ją zamyka (chyba że reguły projektu pozwalają zamknąć ją każdemu, kto może ją zmieniać);
- tylko właściciele usuwają uwagi.

Oferowane typy, statusy, priorytety i etykiety pochodzą z projektu na serwerze, a pole **Przypisano do** wymienia członków projektu. Gdy serwer odrzuca zmianę, mówi dlaczego (na przykład *Say how it was resolved: add a comment, then set Resolved.*): wartość, której twoja rola nie może ustawić, wraca do stanu z serwera; status czekający na komentarz pozostaje w twoim projekcie, dopóki nie dodasz komentarza i nie zsynchronizujesz ponownie.

## Publikowanie

Na serwerze CDE wydanie trafia z Lapin na serwer na dwa sposoby, oba na końcu **Zarządzaj → Wydaj…**, w sekcji **Na serwerze CDE**. W obu przypadkach projekt jest najpierw zapisywany na serwerze, więc wydanie idzie wraz z zapisem przechowywanym przez serwer; trafiają z nim pliki przechowywane przez projekt (PDF-y, protokół przekazania, a gdy jest zachowywany — IFC).

- **Zgłoś do zatwierdzenia** prosi osobę zatwierdzającą o opublikowanie wydania. Czeka ono w **Zgłoszenia** projektu, aż osoba zatwierdzająca je zatwierdzi (serwer tworzy wtedy jego tag wydania) lub odrzuci. Zgłaszać mogą edytorzy i właściciele.
- **Utwórz teraz znacznik wydania** umieszcza tag wydania na serwerze od razu, bez zatwierdzania, tam gdzie pozwalają na to reguły projektu (domyślnie właściciele). W przypadku zdalnego folderu jest to jedyna droga.

Wydanie WIP pozostaje w projekcie: wydaj do Shared lub Published, aby umieścić je na serwerze.

Gdy projekt ma pliki IDS, są one sprawdzane przed **Zgłoś do zatwierdzenia**, a niespełniona specyfikacja zatrzymuje zgłoszenie, chyba że podasz powód: zobacz [Sprawdzenia IDS](ids.md).

Ponowne wydanie tych samych arkuszy tworzy **nową rewizję tego samego wydania** (Wydaj… proponuje to: **Wydaj jako** → *Nowa rewizja wydania #n*, z kolejną rewizją po ostatniej): zgłoszenie i tag wydania niosą numer i tożsamość tamtego wydania, `#1 P01`, a potem `#1 P02`. Gdy późniejsza rewizja zostanie opublikowana, wcześniejsza w Published przechodzi do **Archived**. **Nowe wydanie** nadaje dokumentom zamiast tego nowy numer.

Strona projektu (w przeglądarce) oraz **Plik → Współpraca → Współpraca… → Publikowanie** (w aplikacji desktopowej) mają następujące karty:

- **Kontenery**: kontenery ISO 19650. **WIP** wymienia gałęzie w toku; **Wspólne** i **Opublikowane** wymieniają tagi wydań z ich rewizją, statusem, datą i tym, kto je wydał (**zatwierdzone**, gdy przeszło przez kolejkę); rewizja Published trafia do **Archived**, gdy to samo wydanie zostanie opublikowane ponownie w późniejszej rewizji. **Otwórz** otwiera rewizję tylko do odczytu; **.lapin** i **IFC** ją pobierają; **pliki** wymienia wydane pliki, każdy do pobrania. Wydanie z plików zgłoszonych z dysku jest oznaczone jako **Pliki z dysku**: nie ma własnego modelu, więc jego **IFC** to wydany przez nie plik IFC (brak, gdy nie wydało żadnego IFC), nigdy model projektu. **Grupuj według folderów** (gdy serwer przechowuje dokumenty referencyjne) grupuje pozycje każdego kontenera według folderu ich roli: rola odczytywana jest z nazwy ISO 19650 (szóste pole, jak w `PRJ-ORG-ZZ-XX-DR-A-0001`) i mapowana przez ustawienia folderów i typów projektu (Dokumenty → Foldery i typy); rola, której nie przyjmuje żaden folder, trafia pod *Inne*.
- **Dokumenty**: dokumenty referencyjne projektu, bezpośrednio na serwerze, bez otwierania projektu (tylko w przeglądarce i tylko wtedy, gdy serwer je przechowuje). Te same foldery, lista i formularz co w Zarządzaj → Dokumenty referencyjne…: upuszczaj pliki, aby je przesłać, edytuj pola dokumentu, dołączaj lub odłączaj pliki, zastąp nowszą wersją lub wycofaj dokument, odhacz listę kontrolną zaświadczenia. Plik odczytywany jest w tle (jego tekst, nagłówek IFC): dokument wyświetla *Odczytywanie plików…*, dopóki nie skończy. Obserwatorzy czytają; edytorzy dodają i zmieniają dokumenty, które dodali; właściciele zmieniają dowolny dokument, usuwają go oraz edytują foldery i typy. Jeśli ktoś zmienił dokument w tym samym czasie, jest on odczytywany ponownie i wprowadzasz swoją zmianę jeszcze raz.
  - **Model referencyjny** (plik IFC lub .ifczip od konsultanta, zwykle typu *Model*) pokazuje, co serwer z niego odczytał (jego schemat, program, który go zapisał, jego projekt IFC) oraz, gdy włączona jest reguła IDS projektu, jego zliczenia **IDS**; **Pokaż raport** wypisuje każdą niespełnioną specyfikację wraz z jej elementami. **Otwórz w przeglądarce** otwiera go w 3D przeglądarki, tylko do odczytu, jako osobny projekt: każdy element tak, jak ma go plik. **Otwórz z projektem** otwiera ostatni zapis projektu tylko do odczytu i podłącza do niego model (łącze tylko do odczytu, rysowane w widokach i w 3D: zobacz [Łącza](import-export.md#links)). Nic nie wraca na serwer; Zapisz zachowuje kopię na tym komputerze. Pasek w lewym dolnym rogu nazywa model i otwiera jego raport IDS obok widoku 3D; × zamyka pasek.
- **Zgłoszenia**: kolejka, najpierw oczekujące (**Pokaż** wybiera pozostałe: zatwierdzone, odrzucone, wycofane, wszystkie). **Prześlij pliki…** (edytorzy i właściciele) umieszcza w kolejce rysunki i modele z innego programu tak jak własne wydania Lapin: **Wybierz pliki…** wskazuje pliki PDF, DXF i IFC z tego komputera, następnie **Rewizję** (P01, C01…), **Kontener** (Shared lub Published) i jego **Status** (S1–S7 albo A1–A9, B1–B9, CR), **Numer wydania** (pusty dla kolejnego) oraz **Notatkę**; **Zgłoś do zatwierdzenia** je wysyła. Pliki zachowują swoje nazwy. Wydanie, którym się stają, wskazuje ostatni zapis projektu na serwerze, więc projekt wymaga najpierw jednego zapisu na serwerze. Przechodzą przez te same sprawdzenia (arkusze pliku PDF lub DXF, nazwę każdego pliku względem reguły nazewnictwa, pliki IFC przez pliki IDS projektu, nie przez własny model projektu) oraz tę samą bramkę i zatwierdzenie; kolejka oznacza je jako **Pliki z dysku**. Kliknij jedno z nich, aby zobaczyć jego zapis, dokumenty, pliki i **bramkę**: otwarte uwagi, które je blokują. Uwaga jest powiązana z dokumentem łączem referencyjnym `lapin-document:<document name>`, które Lapin ustawia sam: uwaga utworzona przy otwartym arkuszu jest wiązana z dokumentem tego arkusza, a okno uwag pokazuje, dodaje i usuwa dokumenty uwagi (zobacz [Uwagi](cde.md)); Synchronizuj uwagi wysyła powiązania na serwer. Bez przypisanych dokumentów blokuje je każda otwarta uwaga o priorytecie Krytyczny. Kliknij uwagę na bramce, aby otworzyć ją w Uwagach do modelu (w otwartym tu projekcie, po Synchronizuj uwagi).
  - **Zatwierdź** (z opcjonalną notatką) tworzy tag wydania; rozwiązane uwagi powiązane ze zgłoszeniem są zamykane. Gdy bramka nie przechodzi, zatwierdzić może tylko właściciel, zaznaczając **Zatwierdź mimo otwartych problemów** i wpisując notatkę: obejście i jego notatka są zachowywane.
  - **Odrzuć** wymaga podania powodu.
  - **Wycofaj** należy do autora.
  - To, na co nie pozwala twoja rola i reguły projektu, jest wyszarzone; autor nie zatwierdza własnego zgłoszenia (chyba że jest jedynym właścicielem projektu).
- **Różnice przekazania**: wybierz dwie wydane rewizje, **Porównaj**: dokumenty dodane, usunięte, zmienione (inny plik) i niezmienione między nimi oraz ile części modelu się zmieniło. **Eksportuj do XLSX** zapisuje raport przekazania z tym porównaniem.
- **Informacje o projekcie** (gdy serwer je przechowuje; zobacz [Informacje o projekcie](#project-information) poniżej).
- **Rejestr** (gdy serwer sprawdza dokumenty): rejestr dokumentów projektu. Właściciele klikają **Importuj rejestr (CSV lub XLSX)…**: jego pierwszy wiersz nazywa kolumny, kod (wymagane: `code`, `document`, `cod`…), tytuł, oczekiwaną rewizję i dowolną wartość, którą musi pokazywać tabliczka rysunkowa (`client`, `beneficiar`…). Karta pokazuje dokumenty, które kolumny odczytano, oraz **ostrzeżenia importu** (wiersz bez kodu, kod napotkany dwukrotnie). Ponowny import go zastępuje; **Usuń** go usuwa. Członkowie go czytają.

**Raport przekazania (XLSX)** zapisuje skoroszyt Excela otwartego tu projektu: arkusz **Raport** (projekt, serwer, kiedy, przez kogo, zliczenia), **Issues** (numer, tytuł, typ, status, priorytet, osoba przypisana, termin, etykiety, daty i autorzy, komentarze), **Komentarze**, **Journal** (każda zmiana uwag na serwerze: kto, kiedy, stara i nowa wartość) oraz, z Porównania przekazania, arkusz **Różnice przekazania**. Lapin zapisuje go sam; otwiera się w Excelu, LibreOffice i Numbers.

## Informacje o projekcie

Serwer przechowuje jeden rekord **informacji o projekcie** na projekt, z tymi samymi polami co **Zarządzaj → Informacje o projekcie…** w Lapin: nazwa, numer i faza projektu, inwestor, działka i pozwolenie, projektant, osoby podpisujące oraz własne parametry projektu. **Zapisz na serwerze**, **Pobierz najnowsze** i **Synchronizuj problemy i dokumenty** synchronizują go z projektem otwartym w Lapin, pole po polu: pole zmienione w Lapin trafia na serwer, pole zmienione na serwerze trafia do Lapin (jeden krok cofania), a gdy dwie osoby zmieniły to samo pole, wygrywa ta, która zapisała jako ostatnia. Synchronizacja sprowadzająca pola z serwera nie jest zmianą do ponownego zapisania. Przy pierwszej synchronizacji wartości serwera są zachowywane, a Lapin wysyła tylko pola, których serwerowi brakuje.

Karta **Informacje o projekcie** w Publikowaniu (w przeglądarce oraz w **Plik → Współpraca → Współpraca… → Publikowanie** w aplikacji desktopowej) pokazuje ten rekord:

- **Pola**: obserwatorzy je czytają; edytorzy i właściciele je zmieniają i klikają **Zapisz**. Wysyłane są wyłącznie pola, które zmieniłeś. Jeśli ktoś zmienił rekord w tym samym czasie, jest on odczytywany ponownie, twoje zmiany pozostają w formularzu i zapisujesz ponownie. W aplikacji desktopowej otwarty projekt przejmuje zmianę od razu.
- **Otwarte propozycje**: wartości proponowane przez Archicada ([Wyślij do Atrium](archicad.md#wyslij-do-atrium) lub [skrypt Archicad to Atrium](archicad-to-atrium.md)) albo przez przesłany do projektu model IFC. Każda zmiana pokazuje bieżącą wartość i wartość proponowaną. Właściciele zaznaczają wartości do przyjęcia i klikają **Zastosuj zaznaczone wartości**; właściciele oraz ten, kto złożył propozycję, mogą ją **Odrzuć**. Nowsza propozycja z tego samego źródła zastępuje otwartą.
- **Z modeli**: to, co podały Archicad lub modele IFC, czego nie przejmuje żadne pole (opis, słowa kluczowe, nazwa działki…), tylko do odczytu.

Własne parametry projektu są wymienione na liście; zmieniasz je w Lapin.


Serwer CDE taki jak cde.lapinbim.com sprawdza każdy arkusz PDF i DXF wydawany w zgłoszeniu — które często pochodzą z innych narzędzi — od razu po jego zgłoszeniu. Tylko **błędy** zatrzymują zatwierdzenie; ostrzeżenia i uwagi są wyświetlane.

- **V1**, nazwy i rewizje: kod pliku pasuje do reguły nazewnictwa projektu i znajduje się w rejestrze; jego rewizja jest zgodna ze zgłoszeniem i rejestrem oraz nie cofa się; numer rysunku i rewizja w tabliczce rysunkowej są zgodne z nazwą pliku.
- **V2**, tabliczka rysunkowa: znaleziona, ma wymagane pola, rewizja, skala i data zapisane są jako takie, data nie leży w przyszłości, ma wartości oczekiwane przez rejestr lub ustawienia. Strona bez tekstu (skan) nie może zostać odczytana.
- **V3**, pusty arkusz albo rysunek przesunięty poza stronę podczas drukowania.
- **V4**, zaślepka: arkusz zawierający niewiele więcej niż krzyż.
- **V5**, arkusz innego projektu: jego tabliczka rysunkowa wymienia inny projekt, kod lub numer projektu albo na stronie znajduje się słowo kluczowe innego projektu.

Po kliknięciu **Zgłoś do zatwierdzenia** Zarządzaj → Wydaj… czeka na sprawdzenia i pokazuje, co wykryły. W **Zgłoszenia** zgłoszenie pokazuje w kolejce **Kontrole:** oraz liczby wyników, a po otwarciu sprawdzenia obok uwag bramki i raportu: każdy plik, co jest nie tak z całym plikiem, a następnie jego błędy, ostrzeżenia i uwagi, każde wraz ze swoją stroną. **strona n** pokazuje stronę z każdym ustaleniem narysowanym na niej jako ramka oznaczona jego kodem; wskaż ramkę kursorem, aby zobaczyć, co mówi; **−** i **+** przybliżają i oddalają. DXF wyświetlany jest jako jego strona z tabliczką rysunkową odczytaną przez serwer, a nie jako jego rysunek.

Gdy sprawdzenia wykryją błędy, popraw plik i zgłoś ponownie; albo, gdy błędny był rejestr lub ustawienia sprawdzeń, popraw je i kliknij **Uruchom kontrole ponownie** (autor lub osoba zatwierdzająca, gdy zgłoszenie oczekuje): zgłoszenie zostanie sprawdzone z nimi ponownie. Właściciel może mimo to zatwierdzić przez **Zatwierdź mimo błędów** z notatką, tak jak w przypadku otwartych uwag.

**Reguły → Sprawdzenia dokumentów** (zmieniają je właściciele; pozostali je czytają):

- **Reguła nazewnictwa**: wyrażenie regularne, do którego musi pasować cały kod, takie jak `(?<project>EL24)-[A-Z]{3}-L2-[A-Z0-9]{2}-[A-Z]{2}-[A-Z]-\d{4}` (grupa `project` jest polem projektu w kodzie). **Wypróbuj kod** od razu mówi, czy kod pasuje.
- **Kod projektu**, **Numer projektu**, **Nazwa projektu**: z czym porównuje V5; **Słowa kluczowe innego projektu**, po jednym w wierszu (kod lub miejsce wcześniejszego projektu).
- **Oczekiwane wartości**: wiersze `pole = wartość`, które musi pokazywać tabliczka rysunkowa każdego arkusza (kolumny rejestru mają nad nimi pierwszeństwo).
- **Data w przyszłości po** tylu dniach; **Uruchamiane kontrole**: V1 do V5, każde włączone lub wyłączone.
- **Tabliczka rysunkowa**: *Rozpoznawana po etykietach* (domyślnie: DRAWING NO, TITLE, REVISION, DATE, SCALE, PROJECT oraz ich rumuńskie odpowiedniki) albo *Opisana tutaj*: stały obszar w rogu strony (jego rozmiar i marginesy w mm) oraz pola, każde ze swoim rodzajem, etykietami, po których jest drukowane, tym, czy jest wymagane, swoją strefą w obszarze i atrybutami DXF, które je podają.

**Zapisz ustawienia kontroli** je wysyła; wartość, której serwer nie akceptuje, zgłaszana jest obok swojego pola. Aktywność pokazuje każde uruchomienie sprawdzeń wraz z tym, co wykryło.

## IDS na serwerze

Serwer, który to oferuje (Atrium Server od wersji W6b, taki jak cde.lapinbim.com), sprawdza również model każdego zgłoszenia względem **plików IDS** projektu (buildingSMART IDS 1.0, zobacz [Sprawdzenia IDS](ids.md)): kopię IFC zapisywaną przez Lapin przy każdym zatwierdzeniu oraz każdy plik `.ifc` lub `.ifczip` wydawany w zgłoszeniu.

**Publikowanie → IDS na serwerze** wymienia pliki IDS projektu z ich tytułem, wersją, wersjami IFC, liczbą zawartych w nich specyfikacji oraz informacją, kto i kiedy je przesłał. Właściciele klikają **Dodaj plik IDS…** (plik o tej samej nazwie zastępuje istniejący) i przycisk kosza, aby usunąć plik; pozostali je czytają. Przycisk pobierania zapisuje kopię; przycisk listy otwiera specyfikacje pliku: czego każda dotyczy i czego wymaga. Plik niebędący w standardzie IDS 1.0 zostaje odrzucony ze wszystkimi problemami znalezionymi przez serwer i numerem wiersza.

Przy otwartym projekcie (Plik → Współpraca → Współpraca…) właściciele mają także **Umieść pliki IDS tego projektu na serwerze**: pokazuje pliki IDS przechowywane w projekcie (Zarządzaj → IDS…), każdy jako **Nowy** na serwerze, **Taki sam** jak tamten albo **Zmieniony** (plik o tej nazwie na serwerze z inną zawartością). Zaznacz pliki do wysłania i kliknij **Skopiuj zaznaczone pliki**; zastąpienie zmienionego wymaga najpierw potwierdzenia. Każdy plik wysyłany jest osobno: odrzucony przez serwer pokazuje swoje problemy obok siebie, a pozostałe i tak zostają wysłane. Działanie odwrotne, **Przenieś pliki IDS z serwera do tego projektu**, znajduje się w Zarządzaj → IDS… (edytorzy i właściciele).

**Reguły** mają dwa przełączniki (zmieniają je właściciele): **Pliki IDS uruchamiane przy każdym zgłoszeniu** oraz **Niespełniona specyfikacja IDS wstrzymuje zatwierdzenie** (wyłączony oznacza, że niespełniona specyfikacja jest ostrzeżeniem, nie błędem).

Sprawdzenia zgłoszenia pokazują po dokumentach grupę **IDS**: ile specyfikacji przechodzi i nie przechodzi, następnie każdy plik IDS dla każdego modelu, specyfikacja po specyfikacji, **Zaliczona**, **Niezaliczona** lub **Pominięte** (napisane dla innej wersji IFC). Niezaliczona pokazuje swoje wymaganie, elementy niespełniające warunku (GlobalId, klasa i nazwa, wymaganie, co element ma i czego się oczekuje; pierwsze 50 i ile jest kolejnych) oraz **GlobalId niespełniające** z przyciskiem do ich skopiowania. Uwagi i ostrzeżenia informują, gdy zapis nie ma na serwerze kopii IFC albo model nie mógł zostać odczytany, był zbyt duży lub trwał zbyt długo.

Przed zgłoszeniem **Zarządzaj → Wydaj… → Na serwerze CDE → Sprawdź na serwerze** (edytorzy i właściciele) zapisuje projekt na serwerze i uruchamia tam jego pliki IDS na tym zapisie, pokazując ten sam raport; nic nie jest zgłaszane. To własne sprawdzenie serwera, które liczy się przy zatwierdzeniu; własne pliki IDS projektu (Zarządzaj → IDS…) nadal działają tutaj przed Zgłoś do zatwierdzenia tak jak dotychczas.

## Testy kolizji na serwerze

Serwer z silnikiem Lapin (Atrium Server, jeśli jego wdrożenie go posiada) uruchamia również **testy kolizji** projektu przy każdym zgłoszeniu: testy skonfigurowane w Lapin (Zarządzaj → Wykrywanie kolizji: zbiory wyszukiwania, testy twarde, prześwitu i otworów z ich tolerancjami oraz statusy nadane kolizjom), wykonywane przez ten sam silnik co aplikacja desktopowa na zgłoszonym zapisie. Na serwerze niczego się nie konfiguruje: zmień testy w Lapin i zapisz na serwerze.

Sprawdzenia zgłoszenia pokazują grupę **Testy kolizji na serwerze**: ile kolizji jest otwartych, ile jest **nowych od poprzedniego uruchomienia** (uruchomienia poprzedniego zgłoszenia na innym zapisie) i ile zostało rozwiązanych, a następnie każdy test z jego zliczeniami (wyłączony test pokazuje **nie uruchomiono**). **Pokaż kolizje** wymienia je, najpierw nowe: test i numer kolizji, jej status, oba elementy (nazwa, klasa, kondygnacja i GlobalId) oraz jak głęboko się przecinają. Przycisk obok zliczeń uruchamia testy ponownie na serwerze na tym zapisie (edytorzy i właściciele); wypróbowanie zapisu w ten sposób nigdy nie zmienia tego, z czym porównywane jest kolejne zgłoszenie. Przy pierwszym uruchomieniu projektu na serwerze każda kolizja jest nowa.

**Reguły** mają dwa dodatkowe wiersze tam, gdzie serwer to oferuje (zmieniają je właściciele): **Testy kolizji uruchamiają się przy każdym zgłoszeniu** oraz **Nowe twarde kolizje wstrzymują zatwierdzenie** z polem **Dozwolone nowe twarde kolizje** (domyślnie 0). Gdy opcja jest włączona, zgłoszenie z większą niż dozwolona liczbą nowych twardych kolizji (z testów twardych i otworów, nowych lub aktywnych: nie tych przejrzanych ani zatwierdzonych w Lapin) nie przechodzi bramki publikacji, podobnie jak niespełniona specyfikacja IDS; właściciel może je mimo to zatwierdzić z notatką. Jeśli silnik serwera nie może się uruchomić, sprawdzenia zgłaszają to jako ostrzeżenie: nigdy nie blokuje to zgłoszenia.

## Studium nasłonecznienia na serwerze

Tam, gdzie serwer to oferuje (jego wdrożenie ma moduł urbanistyczny Lapin i licencję na niego), **Publikowanie → Studium nasłonecznienia** uruchamia studium nasłonecznienia na ostatnim zapisie projektu: wybierz **Dzień** (domyślnie najbliższe przesilenie zimowe) oraz **Godziny** (lokalne, `9, 12, 15` lub `9:30, 14`) i kliknij **Uruchom analizę nasłonecznienia** (edytorzy i właściciele). Serwer oblicza cienie na gruncie o każdej godzinie w miejscu projektu (jego georeferencja, Zarządzaj → Lokalizacja; domyślne miejsce Lapin, gdy nie ma żadnej, o czym informuje studium) i pokazuje je jako obrazek, z cieniami każdej godziny wypełnionymi od jasnego do ciemnego, wraz z tabelą dla każdej godziny: wysokością i kierunkiem słońca (azymut od północy) oraz powierzchnią cieni. Wykonane studia pozostają na liście, od najnowszych; ten sam dzień i godziny zlecone ponownie na tym samym zapisie zastępują swoje studium. Licencja należy do serwera: widzi je każdy członek projektu.

## Tokeny dostępu i klienci AI

Klient AI (Claude Code, Claude Desktop lub inny klient protokołu Model Context Protocol) może pracować za ciebie na projektach serwera: czytać dokumenty referencyjne i tekst ich plików, rejestr, kontenery, zgłoszenia oraz uwagi, a gdy pozwolisz mu zapisywać — dodawać i wypełniać dokumenty referencyjne oraz komentować uwagi. Loguje się albo **przez adres serwera**, przez stronę logowania serwera w twojej przeglądarce (konektory claude.ai i inni klienci logujący się samodzielnie), albo za pomocą utworzonego przez ciebie **tokenu dostępu** (Claude Code, skrypty); ma wtedy w każdym projekcie rolę twojego konta, nie większą. Zatwierdzanie i odrzucanie zgłoszeń, zastępowanie, wycofywanie lub usuwanie dokumentów oraz zmiana reguł czy członków pozostają po stronie ludzi.

**Tokeny dostępu…** (obok **Zmień hasło…**, na ekranie startowym w przeglądarce oraz w **Plik → Współpraca → Współpraca…** w aplikacji desktopowej, po zalogowaniu na serwer) wymienia twoje tokeny: ich nazwę, zakres, datę wygaśnięcia i czas ostatniego użycia. Jest widoczne, gdy serwer oferuje tokeny dostępu.

Aby podłączyć klienta:

1. Wpisz nazwę klienta (*Claude Code na laptopie biurowym*: pojawia się w aktywności projektu obok tego, co zmienił klient), wybierz **Tylko do odczytu** lub **Odczyt i zapis**, wybierz ważność tokenu (od 30 dni do roku; domyślnie 90 dni) i kliknij **Utwórz token**.
2. Token pokazywany jest **tylko raz**. Skopiuj go przyciskiem obok; nie można go wyświetlić ponownie (jeśli go zgubisz, unieważnij go i utwórz kolejny).
3. Wklej go **wyłącznie w konfiguracji klienta AI**: nigdy na czacie, w dokumencie, w e-mailu ani w projekcie. Każdy, kto go ma, działa na serwerze jako ty, dopóki token nie wygaśnie lub go nie unieważnisz. Dla Claude Code panel pokazuje polecenie do uruchomienia wraz z tokenem:

   ```sh
   claude mcp add --transport http atrium https://cde.lapinbim.com/mcp --header "Authorization: Bearer <token>"
   ```

Przycisk kosza **unieważnia** token: używający go klienci zatrzymują się od razu. Zmiana hasła lub wyłączenie twojego konta przez administratora również unieważnia wszystkie twoje tokeny.

### Podłączanie aplikacji przez adres serwera

Klienci logujący się samodzielnie (własne konektory claude.ai, inni klienci MCP korzystający z takiego logowania) nie potrzebują tokenu: podaj im adres MCP serwera, `https://cde.lapinbim.com/mcp` (lista **Połączone aplikacje** pokazuje go wraz z przyciskiem kopiowania). W claude.ai: Settings → Connectors → **Add custom connector**, wklej adres i połącz.

1. Klient otwiera **stronę logowania serwera** w twojej przeglądarce. Sprawdź, czy pasek adresu pokazuje twój serwer (`cde.lapinbim.com`), a następnie zaloguj się e-mailem i hasłem. Hasło trafia wyłącznie do serwera, nigdy do aplikacji.
2. **Strona zgody** pokazuje nazwę aplikacji, witrynę, do której przeglądarka wraca później (`claude.ai` dla claude.ai), twoje konto oraz to, co aplikacja może robić: **czytać** dokumenty referencyjne, rejestr, kontenery, zgłoszenia i uwagi projektów oraz, jeśli o to prosi, **zmieniać** je (dodawać i wypełniać dokumenty referencyjne, komentować uwagi). Aplikacja, która zarejestrowała się sama, jest oznaczona: jej nazwa jest tym, za co się podaje, więc przejdź dalej tylko wtedy, gdy rozpocząłeś to z aplikacji, której ufasz. Aplikacja działająca na tym komputerze również wyświetla ostrzeżenie.
3. Kliknij **Zezwól**, **Zezwól tylko na odczyt** (nie może wtedy niczego zmienić) albo **Odmów**. Przeglądarka wraca do aplikacji, która jest teraz połączona.

**Połączone aplikacje** (w **Tokeny dostępu…**, gdy serwer to oferuje) wymienia podłączone przez ciebie aplikacje: nazwę, witrynę powrotną, zakres dostępu, czas połączenia i czas ostatniego użycia. Przycisk kosza **unieważnia** aplikację: zatrzymuje się od razu i działa ponownie dopiero po ponownym połączeniu. Zmiana hasła lub wyłączenie konta przez administratora również unieważnia wszystkie twoje aplikacje. Aplikacja nieużywana przez 30 dni musi zalogować się ponownie.

To, co zmienia klient, trafia do **Aktywność** projektu jak każda inna zmiana, oznaczone jako wykonane przez MCP z nazwą tokenu lub aplikacji.

Wszystko, co czyta klient, wysyłane jest do dostawcy jego modelu: tekst dokumentów oraz osoby wymienione w zaświadczeniach, wypisach z ksiąg wieczystych i umowach. Używaj klienta, któremu twoje biuro może przesyłać takie dane, dawaj tokenowi uprawnienie **Tylko do odczytu** (aplikacji **Zezwól tylko na odczyt**), chyba że musi zapisywać, i unieważnij go po zakończeniu pracy. Dla programistów narzędzia i przykład znajdują się w docs/mcp.md.

## Administracja

Administrator serwera widzi **Administracja** (na ekranie startowym w przeglądarce; **Plik → Współpraca → Współpraca… → Administracja…** w aplikacji desktopowej):

- **Konta**: każde konto wraz z jego projektami. **Utwórz konto** tworzy konto na podstawie adresu e-mail i imienia/nazwy; serwer tworzy pierwsze hasło i wyświetla je **tylko raz**: skopiuj je i przekaż tej osobie. **Wyłącz** kończy sesje logowania tej osoby i odrzuca nowe (jej projekty, zapisy i uwagi pozostają); **Włącz** wpuszcza ją z powrotem. Przycisk klucza ustawia nowe hasło, pokazywane raz. **Administrator** nadaje lub odbiera uprawnienia administratora (nie możesz odebrać ich sobie ani wyłączyć samego siebie).
- **Nowy projekt**: projekt utworzony na serwerze, z tobą jako jego właścicielem. Otwórz jego stronę, aby dodać członków.
- **Skrzynka nadawcza e-mail**: wiadomości pisane przez serwer (zgłoszenie do zatwierdzających, jego zatwierdzenie lub odrzucenie do autora, uwaga do nowej osoby przypisanej), wraz z ich statusem. Wysyłanie jest wyłączone, dopóki administrator serwera nie skonfiguruje ustawień SMTP; do tego czasu wiadomości czekają w skrzynce wychodzącej i nic nie ginie.

Przeglądarka niczego nie zachowuje z haseł: są pokazywane raz i znikają.
