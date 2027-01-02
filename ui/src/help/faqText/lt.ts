/** Ask Lapin's FAQ in Lithuanian (see ../faq.ts): an entry's questions, answer, button and keywords; the UI names are the ones of i18n/lt.ts. */
import type { FaqTable } from '../faq';

const LT: FaqTable = {
  units: {
    q: ['Kaip pakeisti vienetus į metrus, centimetrus ar pėdas?', 'Ar galiu dirbti pėdomis ir coliais?', 'Kur nustatomas matavimo vienetas?'],
    keywords: ['vienetas', 'vienetai', 'vienetus', 'vienetu', 'metras', 'metrai', 'metrus', 'metrais', 'centimetras', 'centimetrai', 'centimetrus', 'milimetras', 'milimetrai', 'milimetrus', 'pede', 'pedos', 'pedas', 'pedomis', 'colis', 'coliai', 'colius', 'coliais', 'imperiniai', 'metrine', 'matavimo', 'matas', 'ilgis'],
    a: 'Valdymas → Braižymo standartai → Projektas → Vienetai (arba spustelėkite Vienetai lango apačioje): milimetrai, centimetrai, metrai, pėdos ir coliai arba coliai. Jų laikosi visi ilgiai skydeliuose, tiesioginiame įvedime, komandų eilutėje ir matmenyse; projektas viduje saugo metrus, todėl vienetų keitimas modelio niekada nepakeičia. Matmens stilius taip pat gali turėti savo vienetą.',
    label: 'Atidaryti braižymo standartus',
  },
  'copy-move': {
    q: ['Kaip nukopijuoti sieną?', 'Kaip perkelti elementą?', 'Tempiu sieną ir nieko neįvyksta'],
    keywords: ['kopijuoti', 'kopijuoju', 'kopija', 'kopijos', 'kopijuok', 'dubliuoti', 'dubliuoju', 'perkelti', 'perkeliu', 'perkelk', 'pastumti', 'stumti', 'tempti', 'tempiu', 'temptis', 'klonuoti'],
    a: 'Pasirinkite elementą, tada Kopijuoti (arba įveskite CO ir paspauskite Enter): spustelėkite bazinį tašką ir antrą tašką; kopijuoja, kol paspausite Enter arba Esc. Perkelti (M) veikia taip pat. Arba tempkite: tempkite pasirinkto elemento viduryje esantį kryželį, kad jį perkeltumėte, ir laikykite Ctrl („Mac“ kompiuteryje ⌘), kol tempiate, kad paliktumėte kopiją. Paspaudimas ir atleidimas taip pat duoda komandai jos du taškus.',
    label: 'Pradėti kopijavimą',
  },
  'import-dwg-pdf': {
    q: ['Ar galiu importuoti DWG arba PDF?', 'Kaip įkelti CAD brėžinį?', 'Ar galiu braižyti ant „AutoCAD“ plano?'],
    keywords: ['importuoti', 'importuoju', 'importas', 'dwg', 'dxf', 'pdf', 'autocad', 'cad', 'brezinys', 'brezini', 'breziniai', 'perpiesti', 'pagrindas', 'planas', 'plana', 'saitas', 'susieti', 'ikelti'],
    a: 'DXF – taip: Braižymas → Importuoti DXF įkelia jo linijas į planą kaip braižinį, prie kurio galite prisitraukti ir kurį galite redaguoti, o pažymėjus „Kaip saitas“ jo dialogo lange DXF lieka susietas tik skaitymui (Failas → Susieti IFC daro tą patį su IFC). DWG taip pat: Failas → Importuoti DXF arba DWG… tame pačiame dialogo lange nuskaito DWG, išsaugotą „AutoCAD“ 2004–2018 versijomis (ir programomis, kurios rašo tas versijas); jo štrichuotės, matmenys, elipsės ir splainai iš DWG dar neskaitomi, todėl jiems arba senesniam ar 2007 m. DWG išsaugokite jį kaip DXF savo CAD programoje (Išsaugoti kaip → DXF) ir importuokite. PDF arba vaizdas: Failas → Importuoti PDF arba vaizdą… (arba Braižymas → PDF arba vaizdas) įkelia jį braižymui ant viršaus; vektorinio PDF linijos atkeliauja kaip braižinys tuo masteliu, kuriuo buvo nubraižytas (Nubraižyta masteliu 1:), jo paveikslai ir bet kuris PNG ar JPEG – kaip pusiau permatomi vaizdai, o Braižymas → Keisti vaizdo mastelį nustato vaizdo dydį pagal du taškus.',
    label: 'Importuoti DXF',
  },
  'roof-gables': {
    q: ['Kaip padaryti stogo skydą (trikampį frontoną)?', 'Kaip padaryti mansardinį ar lūžtantį stogą?', 'Kodėl siena prasikiša per stogą?'],
    keywords: ['stogas', 'stogo', 'stoga', 'stogai', 'stogu', 'frontonas', 'frontono', 'frontonai', 'skydas', 'mansarda', 'mansardinis', 'luztantis', 'karnizas', 'iskisa', 'nuolydis', 'nuolydzio', 'siena', 'sienos', 'prasikisa'],
    a: 'Pasirinkite stogą: jo skyrius inspektoriuje turi formą (keturšlaitis, dvišlaitis, vienšlaitis, mansardinis, plokščias), nuolydį ir kiekvieną kraštinę su jos rūšimi (karnizas arba frontonas), nuolydžiu ir išlindimu. Mansardinis stogas su frontono kraštinėmis yra lūžtantis stogas. Stogo lygio sienos sustoja po juo ir pačios pakyla iki jo frontonų; kito lygio siena paseka stogą po Architektūra → Prijungti prie stogo (AR).',
    label: 'Eiti į kortelę „Architektūra“',
  },
  levels: {
    q: ['Kaip pridėti lygį arba pakeisti jo aukštį?', 'Kaip sukurti naują aukštą?', 'Kur nustatomos lygių altitudės?'],
    keywords: ['lygis', 'lygiai', 'lygi', 'lygius', 'lygio', 'aukstas', 'aukstai', 'aukstus', 'aukstis', 'aukscio', 'altitude', 'altitudes', 'bazinis', 'virsutinis', 'lygmuo', 'virsus'],
    a: 'Projekto naršyklėje Lygiai → + prideda lygį viršuje. Pasirinkite lygį, kad inspektoriuje pamatytumėte jo bazinį ir viršutinį lygį, aukščiau arba žemiau ±0,00; jo aukštis yra tai, kas tarp jų. Perkėlus bazę, viršutinis lygis lieka ten, kur buvo.',
  },
  'sheets-pdf': {
    q: ['Kaip atspausdinti arba eksportuoti į PDF?', 'Kaip sukurti lapą?', 'Kaip eksportuoti brėžinius?'],
    keywords: ['spausdinti', 'spausdinu', 'spauda', 'pdf', 'eksportuoti', 'eksportuoju', 'eksportas', 'lapas', 'lapai', 'lapa', 'lapus', 'popierius', 'dxf', 'brezinius', 'breziniai', 'isdestymas'],
    a: 'Projekto naršyklėje Lapai → + sukuria lapą; vilkite į jį rodinius. Lapo juostoje PDF ir DXF jį eksportuoja. Rodiniai išlaiko savo mastelį ir lieka susieti su modeliu.',
  },
  walls: {
    q: ['Kaip nubraižyti sienas?', 'Kaip pakeisti sienos tipą?'],
    keywords: ['siena', 'sienos', 'sienu', 'sienas', 'braizyti', 'braizau', 'nubraizyti', 'tipas', 'tipai', 'tipa', 'sluoksnis', 'sluoksniai', 'storis', 'storio'],
    a: 'Architektūra → Siena (arba įveskite WA): spustelėkite pradžią, paskui kiekvieną kampą; Enter arba Esc baigia. Kampai susijungia patys. Tipas (jo sluoksniai ir storis) pasirenkamas juostoje braižant arba pasirinktai sienai keičiamas inspektoriuje; Architektūra → Sienų tipai redaguoja tipus.',
    label: 'Nubraižyti sieną',
  },
  stairs: {
    q: ['Kaip padaryti laiptus?', 'Kaip nubraižyti laiptus?', 'Kaip pakeisti laiptų formą ar pakopas?'],
    keywords: ['laiptai', 'laiptu', 'laiptus', 'laiptais', 'laiptas', 'pakopa', 'pakopos', 'pakopu', 'pakopas', 'aikstele', 'aiksteles', 'kelimas', 'kelimai', 'sraigtiniai', 'spiraliniai', 'marsas', 'marsai'],
    a: 'Architektūra → Laiptai (ST): spustelėkite laiptų apačią (pirmojo kėlimo vidurį), paskui tašką ta kryptimi, kuria jie kyla; L arba U formos laiptams trečias paspaudimas kairėje ar dešinėje nustato, kur jie sukasi. Jie kyla iš savo aukšto į viršutinį, o Lapin apskaičiuoja kėlimus ir pakopas pagal aukštį ir tipo taisykles. Jų forma (tiesūs, su aikštele, L, U, su sukamomis pakopomis, sraigtiniai, lenkti…), plotis, taisyklės ir turėklai priklauso nuo tipo: Architektūra → Laiptų tipai, o Laiptai pagal eskizą nubraižo bet kokį kontūrą.',
    label: 'Nubraižyti laiptus',
  },
  'save-open': {
    q: ['Kaip išsaugoti projektą?', 'Kur mano failas?', 'Kaip atidaryti projektą?'],
    keywords: ['issaugoti', 'saugoti', 'saugau', 'atidaryti', 'atidarau', 'failas', 'failai', 'faila', 'failus', 'projektas', 'projekta', 'projekto', 'projektus', 'atsisiusti', 'dingo', 'pamestas', 'atkurti', 'atkuriu'],
    a: 'Failas → Išsaugoti (Ctrl S) įrašo .lapin failą. Darbalaukio programoje jis išsaugomas ten, kur pasirinkote; naršyklėje „Chrome“ ir „Edge“ įrašo į tą patį failą, „Safari“ ir „Firefox“ jį atsisiunčia. Neišsaugotas darbas saugomas kaip einate: po netikėto uždarymo pradžios ekranas siūlo jį atkurti.',
  },
  sections: {
    q: ['Kaip padaryti pjūvį?', 'Kaip padaryti fasadus?'],
    keywords: ['pjuvis', 'pjuviai', 'pjuvi', 'pjuvius', 'pjuvio', 'fasadas', 'fasadai', 'fasada', 'fasadus', 'vaizdas', 'vaizdai', 'rodinys', 'rodiniai', 'pjauti'],
    a: 'Projekto naršyklėje Pjūviai → +, tada nubraižykite pjovimo liniją plane (du paspaudimai, paskui pusė, į kurią žiūrima); Fasadai → + sukuria keturis fasadus. Kiekvienas atsidaro kortelėje ir yra nubraižomas iš modelio, visada atnaujintas.',
  },
};

export default LT;
