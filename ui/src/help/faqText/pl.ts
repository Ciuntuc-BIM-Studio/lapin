/** Ask Lapin's FAQ in Polish (see ../faq.ts): an entry's questions, answer, button and keywords; the UI names are the ones of i18n/pl.ts. */
import type { FaqTable } from '../faq';

const PL: FaqTable = {
  units: {
    q: ['Jak zmienić jednostki na metry, centymetry lub stopy?', 'Czy mogę pracować w stopach i calach?', 'Gdzie ustawia się jednostkę miary?'],
    keywords: ['jednostka', 'jednostki', 'jednostke', 'jednostek', 'metr', 'metry', 'metrow', 'centymetr', 'centymetry', 'milimetr', 'milimetry', 'stopa', 'stopy', 'cal', 'cale', 'calach', 'imperialne', 'metryczne', 'miara', 'miary', 'dlugosc', 'wymiar'],
    a: 'Zarządzaj → Standardy rysunkowe → Projekt → Jednostki (lub kliknij Jednostki na dole okna): milimetry, centymetry, metry, stopy i cale albo cale. Podążają za nią wszystkie długości w panelach, we wprowadzaniu bezpośrednim, w wierszu poleceń i na wymiarach; projekt trzyma w środku metry, więc jej zmiana nigdy nie zmienia modelu. Styl wymiarowania może też mieć własną jednostkę.',
    label: 'Otwórz Standardy rysunkowe',
  },
  'copy-move': {
    q: ['Jak skopiować ścianę?', 'Jak przesunąć element?', 'Przeciągam ścianę i nic się nie dzieje'],
    keywords: ['kopiuj', 'kopiowac', 'kopiowanie', 'kopia', 'kopie', 'skopiowac', 'duplikuj', 'duplikowac', 'przesun', 'przesunac', 'przesuwac', 'przesuniecie', 'przeciagnac', 'przeciagam', 'przeciaganie', 'wklej', 'klonuj'],
    a: 'Zaznacz element, potem Kopiuj (albo wpisz CO i Enter): kliknij punkt bazowy i drugi punkt; kopiuje dalej aż do Enter lub Esc. Przesuń (M) działa tak samo. Albo przeciągnij: krzyżyk pośrodku zaznaczonego elementu przesuwa go, a z przytrzymanym Ctrl (⌘ na Macu) podczas przeciągania zostawia kopię. Naciśnięcie i puszczenie przycisku też podaje poleceniu jego dwa punkty.',
    label: 'Uruchom Kopiuj',
  },
  'import-dwg-pdf': {
    q: ['Czy mogę zaimportować DWG lub PDF?', 'Jak wprowadzić rysunek z CAD?', 'Czy mogę kalkować plan z AutoCAD-a?'],
    keywords: ['import', 'importuj', 'importowac', 'importowanie', 'dwg', 'dxf', 'pdf', 'autocad', 'cad', 'rysunek', 'rysunku', 'kalkowac', 'kalka', 'podklad', 'tlo', 'plan', 'rzut', 'polaczyc', 'obraz'],
    a: 'DXF — tak: Rysunek → Importuj DXF wprowadza jego linie do rzutu jako rysunek, do którego można przyciągać i który można edytować, a zaznaczenie „Jako łącze” w jego oknie zostawia DXF połączony, tylko do odczytu (Plik → Połącz IFC robi to samo z IFC). DWG też: Plik → Importuj DXF lub DWG… czyta w tym samym oknie DWG zapisany przez AutoCAD-a 2004–2018 (i przez programy zapisujące te wersje); jego kreskowania, wymiary, elipsy i krzywe sklejane nie są jeszcze czytane z DWG, więc dla nich albo dla starszego lub 2007 DWG zapisz go jako DXF w swoim programie CAD (Zapisz jako → DXF) i zaimportuj ten plik. PDF lub obraz: Plik → Importuj PDF lub obraz… (albo Rysunek → PDF lub obraz) wprowadza go do kalkowania; linie wektorowego PDF-a wchodzą jako rysunek w skali, w której go narysowano (Narysowany w 1:), jego obrazy oraz każdy PNG lub JPEG jako półprzezroczyste obrazy, a Rysunek → Skaluj obraz ustawia rozmiar obrazu na podstawie dwóch punktów.',
    label: 'Importuj DXF',
  },
  'roof-gables': {
    q: ['Jak zrobić ścianę szczytową w dachu?', 'Jak zrobić mansardę lub dach łamany?', 'Dlaczego ściana wychodzi przez dach?'],
    keywords: ['dach', 'dachu', 'dachy', 'dachem', 'szczyt', 'szczytowa', 'szczytowy', 'mansarda', 'mansardowy', 'lamany', 'okap', 'okapu', 'spadek', 'nachylenie', 'kat', 'wysuniecie', 'sciana', 'sciany', 'przebija', 'wychodzi'],
    a: 'Zaznacz dach: jego sekcja w inspektorze ma kształt (kopertowy, dwuspadowy, jednospadowy, mansardowy, płaski), nachylenie oraz każdą krawędź z jej rodzajem (okap lub szczyt), nachyleniem i wysunięciem. Mansarda z krawędziami szczytowymi to dach łamany. Ściany poziomu dachu kończą się pod nim i same sięgają jego szczytów; ściana z innego poziomu idzie za nim po Architektura → Dołącz do dachu (AR).',
    label: 'Przejdź do karty Architektura',
  },
  levels: {
    q: ['Jak dodać poziom lub zmienić jego wysokość?', 'Jak utworzyć nową kondygnację?', 'Gdzie ustawia się rzędne poziomów?'],
    keywords: ['poziom', 'poziomy', 'poziomu', 'poziomow', 'kondygnacja', 'kondygnacje', 'kondygnacji', 'pietro', 'pietra', 'wysokosc', 'wysokosci', 'rzedna', 'rzedne', 'piwnica', 'baza', 'gorny', 'gora', 'parter'],
    a: 'W przeglądarce projektu Poziomy → + dodaje poziom powyżej. Zaznacz poziom, aby zobaczyć w inspektorze jego poziom bazowy i górny, powyżej lub poniżej ±0,00; jego wysokość to to, co leży pomiędzy. Przesunięcie bazy zostawia górę tam, gdzie jest.',
  },
  'sheets-pdf': {
    q: ['Jak wydrukować lub wyeksportować PDF?', 'Jak przygotować arkusz?', 'Jak wyeksportować rysunki?'],
    keywords: ['drukuj', 'drukowac', 'drukowanie', 'wydruk', 'pdf', 'eksport', 'eksportuj', 'eksportowac', 'arkusz', 'arkusze', 'arkuszu', 'papier', 'dxf', 'rysunki', 'uklad', 'kartka'],
    a: 'W przeglądarce projektu Arkusze → + tworzy arkusz; przeciągnij na niego widoki. Na pasku arkusza PDF i DXF eksportują go. Widoki zachowują swoją skalę i pozostają powiązane z modelem.',
  },
  walls: {
    q: ['Jak rysować ściany?', 'Jak zmienić typ ściany?'],
    keywords: ['sciana', 'sciany', 'scian', 'scianie', 'rysowac', 'rysuj', 'rysowanie', 'typ', 'typy', 'warstwy', 'warstw', 'grubosc', 'grubosci', 'mur', 'przegroda'],
    a: 'Architektura → Ściana (albo wpisz WA): kliknij początek, potem każdy narożnik; Enter lub Esc kończy. Narożniki łączą się same. Typ (jego warstwy i grubość) wybiera się na pasku podczas rysowania albo zmienia dla zaznaczonej ściany w inspektorze; Architektura → Typy ścian edytuje typy.',
    label: 'Narysuj ścianę',
  },
  stairs: {
    q: ['Jak zrobić schody?', 'Jak narysować schody?', 'Jak zmienić kształt lub stopnie schodów?'],
    keywords: ['schody', 'schodow', 'schodach', 'schodami', 'stopien', 'stopnie', 'stopni', 'podstopnica', 'podstopnice', 'stopnica', 'bieg', 'biegi', 'spocznik', 'spoczniki', 'kregowe', 'spiralne', 'zabiegowe', 'wejscie', 'pietro'],
    a: 'Architektura → Schody (ST): kliknij stopę schodów (środek ich pierwszej podstopnicy), potem punkt w kierunku, w którym idą w górę; przy schodach L lub U trzecie kliknięcie, w lewo lub w prawo, ustala, w którą stronę skręcają. Idą w górę od swojego poziomu do poziomu wyżej, a Lapin wylicza podstopnice i stopnice z wysokości i z reguł typu. Ich kształt (proste, ze spocznikiem, L, U, zabiegowe, kręte, łukowe…), szerokość, reguły i balustrada pochodzą z typu: Architektura → Typy schodów, a Schody ze szkicu rysują dowolny obrys.',
    label: 'Narysuj schody',
  },
  'save-open': {
    q: ['Jak zapisać projekt?', 'Gdzie jest mój plik?', 'Jak otworzyć projekt?'],
    keywords: ['zapisz', 'zapisac', 'zapisuje', 'zapis', 'otworz', 'otworzyc', 'otwieram', 'plik', 'pliki', 'pliku', 'projekt', 'projektu', 'pobierz', 'pobrac', 'zgubiony', 'zgubilem', 'odzyskac', 'odzyskanie'],
    a: 'Plik → Zapisz (Ctrl S) zapisuje plik .lapin. Na komputerze zapisuje go tam, gdzie wybrano; w przeglądarce Chrome i Edge zapisują do tego samego pliku, Safari i Firefox go pobierają. Niezapisana praca jest zachowywana na bieżąco: po awarii ekran startowy proponuje jej odzyskanie.',
  },
  sections: {
    q: ['Jak zrobić przekrój?', 'Jak zrobić elewacje?'],
    keywords: ['przekroj', 'przekroje', 'przekroju', 'przekrojow', 'elewacja', 'elewacje', 'elewacji', 'fasada', 'fasady', 'widok', 'widoki', 'ciecie', 'linia'],
    a: 'W przeglądarce projektu Przekroje → +, potem narysuj linię cięcia na rzucie (dwa kliknięcia, potem strona, w którą patrzy); Elewacje → + tworzy cztery elewacje. Każda otwiera się na karcie i jest rysowana z modelu, zawsze aktualna.',
  },
};

export default PL;
