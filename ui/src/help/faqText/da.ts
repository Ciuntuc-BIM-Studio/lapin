/** Ask Lapin's FAQ in Danish (see ../faq.ts): an entry's questions, answer, button and keywords; the UI names are the ones of i18n/da.ts. */
import type { FaqTable } from '../faq';

const DA: FaqTable = {
  units: {
    q: ['Hvordan ændrer jeg enhederne til meter, centimeter eller fod?', 'Kan jeg arbejde i fod og tommer?', 'Hvor indstiller jeg måleenheden?'],
    keywords: ['enhed', 'enheder', 'enheden', 'meter', 'centimeter', 'millimeter', 'fod', 'tommer', 'tomme', 'imperial', 'metrisk', 'maal', 'maaleenhed', 'maleenhed', 'laengde', 'langde', 'skifte', 'aendre', 'andre'],
    a: 'Administrer → Tegningsstandarder → Projekt → Enheder (eller klik på Enheder nederst i vinduet): millimeter, centimeter, meter, fod og tommer, eller tommer. Alle længder i panelerne, i den direkte indtastning, i kommandolinjen og i målene følger den; projektet gemmer meter internt, så en ændring ændrer aldrig modellen. En målestil kan også have sin egen enhed.',
    label: 'Åbn Tegnestandarder',
  },
  'copy-move': {
    q: ['Hvordan kopierer jeg en væg?', 'Hvordan flytter jeg et element?', 'Jeg trækker i en væg, og der sker ikke noget'],
    keywords: ['kopier', 'kopiere', 'kopi', 'kopiér', 'kopierer', 'dupliker', 'duplikere', 'flyt', 'flytte', 'flytter', 'traek', 'trække', 'traekke', 'traekker', 'saet', 'indsaet', 'klon', 'forskyd'],
    a: 'Markér elementet og vælg derefter Kopiér (eller skriv CO og tryk Enter): klik på et basispunkt og på et andet punkt; den bliver ved med at kopiere, til du trykker Enter eller Esc. Flyt (M) virker på samme måde. Eller træk: træk i krydset midt på et markeret element for at flytte det, og hold Ctrl (⌘ på Mac) nede under trækket for at slippe en kopi. Et tryk og et slip giver også en kommando dens to punkter.',
    label: 'Start Kopiér',
  },
  'import-dwg-pdf': {
    q: ['Kan jeg importere en DWG eller en PDF?', 'Hvordan henter jeg en CAD-tegning ind?', 'Kan jeg tegne oven på en plan fra AutoCAD?'],
    keywords: ['importer', 'importere', 'importerer', 'import', 'dwg', 'dxf', 'pdf', 'autocad', 'cad', 'tegning', 'tegninger', 'traces', 'tracing', 'baggrund', 'plan', 'billede', 'link', 'tilknyt'],
    a: 'DXF, ja: Tegn → Importér DXF henter dens linjer ind i planen som tegning, du kan fange til og redigere, og hvis du markerer „Som link” i dialogen, forbliver DXF’en tilknyttet skrivebeskyttet (Filer → Tilknyt IFC gør det samme for en IFC). DWG også: Filer → Importér DXF eller DWG… læser i samme dialog en DWG gemt af AutoCAD 2004 til 2018 (og af de programmer, der skriver de versioner); dens skraveringer, mål, ellipser og splines læses endnu ikke fra en DWG, så til dem, eller til en ældre eller 2007-DWG, gem den som DXF fra dit CAD-program (Gem som → DXF) og importér den. PDF eller billede: Filer → Importér PDF eller billede… (eller Tegn → PDF eller billede) henter det ind, så du kan tegne ovenpå; et vektor-PDF’s linjer kommer ind som tegning i den målestok, det blev tegnet i (Tegnet i 1:), dets billeder og alle PNG- eller JPEG-filer som gennemsigtige billeder, og Tegn → Skalér billede giver et billede sin størrelse ud fra to punkter.',
    label: 'Importér DXF',
  },
  'roof-gables': {
    q: ['Hvordan laver jeg en gavl på et tag?', 'Hvordan laver jeg et mansardtag eller et knækket tag?', 'Hvorfor går en væg gennem taget?'],
    keywords: ['tag', 'tage', 'taget', 'gavl', 'gavle', 'gavlen', 'mansard', 'mansardtag', 'knaekket', 'knaekt', 'kvist', 'tagudhaeng', 'udhaeng', 'haeldning', 'tagrejsning', 'vaeg', 'vaeggen', 'gennem'],
    a: 'Markér taget: dets afsnit i inspektøren har formen (valmet, saddel, ensidigt, mansard, fladt), hældningen og hver kant med sin art (udhæng eller gavl), hældning og udhæng. Et mansardtag med gavlkanter er et knækket tag. Væggene på tagets niveau stopper under det og rejser sig af sig selv til dets gavle; en væg på et andet niveau følger det efter Arkitektur → Fastgør til tag (AR).',
    label: 'Gå til fanen Arkitektur',
  },
  levels: {
    q: ['Hvordan tilføjer jeg et niveau eller ændrer dets højde?', 'Hvordan opretter jeg en ny etage?', 'Hvor indstiller jeg niveauernes koter?'],
    keywords: ['niveau', 'niveauer', 'niveauet', 'etage', 'etager', 'etagen', 'hojde', 'højde', 'hoejde', 'kote', 'koter', 'kaelder', 'under', 'over', 'loft', 'gulv'],
    a: 'I projektbrowseren tilføjer Niveauer → + et niveau ovenover. Markér et niveau for at se dets basisniveau og topniveau i inspektøren, enten over eller under ±0,00; dets højde er det, der ligger imellem. Når du flytter basen, bliver toppen, hvor den er.',
  },
  'sheets-pdf': {
    q: ['Hvordan udskriver jeg eller eksporterer til PDF?', 'Hvordan laver jeg et tegningsark?', 'Hvordan eksporterer jeg tegningerne?'],
    keywords: ['udskriv', 'udskrive', 'udskrift', 'print', 'pdf', 'eksporter', 'eksportere', 'eksporterer', 'ark', 'tegningsark', 'tegningsarket', 'papir', 'dxf', 'tegninger', 'layout'],
    a: 'I projektbrowseren opretter Tegningsark → + et ark; træk visninger ind på det. I et arks bjælke eksporterer PDF og DXF det. Visningerne beholder deres målestok og forbliver knyttet til modellen.',
  },
  walls: {
    q: ['Hvordan tegner jeg vægge?', 'Hvordan ændrer jeg en vægs type?'],
    keywords: ['vaeg', 'vaegge', 'vaeggen', 'vaeggene', 'tegn', 'tegne', 'tegner', 'type', 'typer', 'lag', 'tykkelse', 'tyk', 'mur', 'skillevaeg'],
    a: 'Arkitektur → Væg (eller skriv WA): klik på starten og derefter på hvert hjørne; Enter eller Esc afslutter. Hjørnerne samles af sig selv. Typen (dens lag og tykkelse) vælges i bjælken under tegningen eller ændres for en markeret væg i inspektøren; Arkitektur → Vægtyper redigerer typerne.',
    label: 'Tegn en væg',
  },
  stairs: {
    q: ['Hvordan laver jeg en trappe?', 'Hvordan tegner jeg en trappe?', 'Hvordan ændrer jeg en trappes form eller trin?'],
    keywords: ['trappe', 'trapper', 'trappen', 'trin', 'trinene', 'trinnet', 'stigning', 'optrin', 'indtrin', 'loeb', 'trappeloeb', 'repos', 'podest', 'vindeltrappe', 'spiral', 'vindel', 'vangetrappe'],
    a: 'Arkitektur → Trappe (ST): klik på trappens fod (midten af dens første optrin) og derefter på et punkt i den retning, den stiger; ved en L- eller U-trappe fastlægger et tredje klik, til venstre eller højre, hvordan den drejer. Den stiger fra sin etage til den ovenover, og Lapin regner optrin og indtrin ud fra højden og typens regler. Dens form (ret, med repos, L, U, med svingtrin, vindeltrappe, buet…), bredde, regler og gelænder kommer fra typen: Arkitektur → Trappetyper, og Trappe ved skitse tegner enhver kontur.',
    label: 'Tegn en trappe',
  },
  'save-open': {
    q: ['Hvordan gemmer jeg mit projekt?', 'Hvor er min fil?', 'Hvordan åbner jeg et projekt?'],
    keywords: ['gem', 'gemme', 'gemmer', 'aabn', 'aabne', 'abne', 'fil', 'filer', 'filen', 'projekt', 'projektet', 'download', 'hente', 'mistet', 'vaek', 'gendan', 'gendanne'],
    a: 'Filer → Gem (Ctrl S) skriver en .lapin-fil. På skrivebordet gemmer den, hvor du valgte; i browseren gemmer Chrome og Edge i den samme fil, mens Safari og Firefox downloader den. Ugemt arbejde bevares undervejs: efter et nedbrud tilbyder startskærmen at gendanne det.',
  },
  sections: {
    q: ['Hvordan laver jeg et snit?', 'Hvordan laver jeg facaderne?'],
    keywords: ['snit', 'snittet', 'snitlinje', 'facade', 'facader', 'facaden', 'opstalt', 'opstalter', 'tvaersnit', 'laengdesnit', 'visning', 'visninger'],
    a: 'I projektbrowseren: Snit → + og tegn snitlinjen i en plan (to klik og derefter den side, den ser mod); Facader → + laver de fire facader. Hver åbnes som en fane og tegnes ud fra modellen, altid opdateret.',
  },
};

export default DA;
