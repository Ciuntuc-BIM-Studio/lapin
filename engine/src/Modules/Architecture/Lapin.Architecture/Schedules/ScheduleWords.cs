using System.Globalization;

namespace Lapin.Architecture.Schedules;

/// <summary>
/// The words a joinery or lintel schedule writes by itself (forum topic 369, decision 1093): its rows' labels, the header of its
/// CSV, the values it makes (a door's opening, a floor spring's hanging, precast or cast), the notes under its cards and the
/// default titles, in the project's drawing language (Manage → Drafting standards → Project → Drawing language, the drafting
/// standards' <c>drawingLang</c>), never the interface's: a schedule is printed. English is the key and the default, so a project
/// that never chose a language prints as before; a word or a language not here stays English. Numbers and units stay as they are;
/// a phrase with numbers is a pattern (<c>{0}</c>, <c>{1}</c>). A row the user renamed on a schedule (its <c>rowLabels</c>) wins.
/// </summary>
public static class ScheduleWords
{
    /// <summary>The order of each entry's translations.</summary>
    static readonly string[] Order = ["ro", "es", "de", "fr", "da", "it", "pl", "pt", "lo", "zh"];

    static readonly Dictionary<string, string[]> Words = new()
    {
        // ---- rows (ScheduleLayout.Rows) and the cards' first row
        ["Mark"] = ["Marcaj", "Marca", "Pos.", "Repère", "Mærke", "Sigla", "Oznaczenie", "Marca", "ເຄື່ອງໝາຍ", "编号"],
        ["Name"] = ["Denumire", "Nombre", "Bezeichnung", "Désignation", "Betegnelse", "Denominazione", "Nazwa", "Designação", "ຊື່", "名称"],
        ["Size W × H (mm)"] = ["Dimensiuni L × H (mm)", "Medidas An × Al (mm)", "Größe B × H (mm)", "Dimensions L × H (mm)", "Størrelse B × H (mm)", "Dimensioni L × H (mm)", "Wymiary S × W (mm)", "Dimensões L × A (mm)", "ຂະໜາດ ກ × ສ (mm)", "尺寸 宽 × 高 (mm)"],
        ["Projecting"] = ["Bovindou", "Mirador", "Erker", "Oriel", "Karnap", "Bovindo", "Wykusz", "Janela saliente", "ປ່ອງຢ້ຽມຍື່ນ", "凸窗"],
        ["Opening"] = ["Deschidere", "Apertura", "Öffnungsart", "Ouverture", "Åbning", "Apertura", "Otwieranie", "Abertura", "ການເປີດ", "开启方式"],
        ["Hanging"] = ["Prindere", "Herrajes", "Beschläge", "Ferrage", "Ophæng", "Ferramenta", "Mocowanie", "Ferragens", "ການແຂວນ", "安装方式"],
        ["Sill height (mm)"] = ["Înălțime parapet (mm)", "Altura de antepecho (mm)", "Brüstungshöhe (mm)", "Hauteur d'allège (mm)", "Brystningshøjde (mm)", "Altezza davanzale (mm)", "Wysokość parapetu (mm)", "Altura do peitoril (mm)", "ຄວາມສູງຂອບປ່ອງຢ້ຽມ (mm)", "窗台高度 (mm)"],
        ["Total"] = ["Total", "Total", "Gesamt", "Total", "I alt", "Totale", "Razem", "Total", "ລວມ", "合计"],
        ["Fire rating"] = ["Rezistență la foc", "Resistencia al fuego", "Feuerwiderstand", "Résistance au feu", "Brandklasse", "Resistenza al fuoco", "Odporność ogniowa", "Resistência ao fogo", "ລະດັບກັນໄຟ", "耐火等级"],
        ["Lintel"] = ["Buiandrug", "Dintel", "Sturz", "Linteau", "Overligger", "Architrave", "Nadproże", "Verga", "ຄານເທິງປະຕູ", "过梁"],
        ["Precast or cast"] = ["Prefabricat sau monolit", "Prefabricado o in situ", "Fertigteil oder Ortbeton", "Préfabriqué ou coulé en place", "Præfabrikeret eller pladsstøbt", "Prefabbricato o gettato in opera", "Prefabrykowane lub monolityczne", "Pré-fabricado ou moldado in loco", "ສຳເລັດຮູບ ຫຼື ຫຼໍ່ໃນບ່ອນ", "预制或现浇"],
        ["Precast"] = ["Prefabricat", "Prefabricado", "Fertigteil", "Préfabriqué", "Præfabrikeret", "Prefabbricato", "Prefabrykowane", "Pré-fabricado", "ສຳເລັດຮູບ", "预制"],
        ["Cast in place"] = ["Monolit", "In situ", "Ortbeton", "Coulé en place", "Pladsstøbt", "Gettato in opera", "Monolityczne", "Moldado in loco", "ຫຼໍ່ໃນບ່ອນ", "现浇"],
        ["Product"] = ["Produs", "Producto", "Produkt", "Produit", "Produkt", "Prodotto", "Produkt", "Produto", "ຜະລິດຕະພັນ", "产品"],
        ["Section W × H (mm)"] = ["Secțiune l × h (mm)", "Sección An × Al (mm)", "Querschnitt B × H (mm)", "Section l × h (mm)", "Tværsnit B × H (mm)", "Sezione b × h (mm)", "Przekrój S × W (mm)", "Secção L × A (mm)", "ໜ້າຕັດ ກ × ສ (mm)", "截面 宽 × 高 (mm)"],
        ["Length (mm; ! no stock length)"] = ["Lungime (mm; ! fără lungime standard)", "Longitud (mm; ! sin longitud de catálogo)", "Länge (mm; ! keine Lagerlänge)", "Longueur (mm ; ! hors longueur standard)", "Længde (mm; ! ingen lagerlængde)", "Lunghezza (mm; ! fuori misura standard)", "Długość (mm; ! brak długości katalogowej)", "Comprimento (mm; ! sem comprimento de catálogo)", "ຄວາມຍາວ (mm; ! ບໍ່ມີຄວາມຍາວມາດຕະຖານ)", "长度 (mm；! 无标准长度)"],
        ["Over"] = ["Deasupra", "Sobre", "Über", "Au-dessus de", "Over", "Sopra", "Nad", "Sobre", "ເທິງ", "所在洞口"],
        ["Concrete (m³)"] = ["Beton (m³)", "Hormigón (m³)", "Beton (m³)", "Béton (m³)", "Beton (m³)", "Calcestruzzo (m³)", "Beton (m³)", "Betão (m³)", "ຄອນກຣີດ (m³)", "混凝土 (m³)"],
        ["Steel (kg)"] = ["Oțel (kg)", "Acero (kg)", "Stahl (kg)", "Acier (kg)", "Stål (kg)", "Acciaio (kg)", "Stal (kg)", "Aço (kg)", "ເຫຼັກ (kg)", "钢筋 (kg)"],

        // ---- the CSV's and workbook's header (ScheduleEntity.Grid)
        ["Width (mm)"] = ["Lățime (mm)", "Ancho (mm)", "Breite (mm)", "Largeur (mm)", "Bredde (mm)", "Larghezza (mm)", "Szerokość (mm)", "Largura (mm)", "ຄວາມກວ້າງ (mm)", "宽度 (mm)"],
        ["Height (mm)"] = ["Înălțime (mm)", "Alto (mm)", "Höhe (mm)", "Hauteur (mm)", "Højde (mm)", "Altezza (mm)", "Wysokość (mm)", "Altura (mm)", "ຄວາມສູງ (mm)", "高度 (mm)"],
        ["Sill"] = ["Parapet", "Antepecho", "Brüstung", "Allège", "Brystning", "Davanzale", "Parapet", "Peitoril", "ຂອບປ່ອງຢ້ຽມ", "窗台"],
        ["Fire"] = ["Rez. foc", "Res. fuego", "Feuerwid.", "Rés. feu", "Brand", "Res. fuoco", "Odp. ogn.", "Res. fogo", "ກັນໄຟ", "耐火"],

        // ---- the Opening row (ScheduleLayout.OperationText)
        ["fixed"] = ["fix", "fija", "fest", "fixe", "fast", "fisso", "stałe", "fixa", "ຄົງທີ່", "固定"],
        ["side hung right"] = ["batantă dreapta", "practicable derecha", "Dreh rechts", "battant droit", "sidehængt højre", "a battente destra", "rozwierne prawe", "de batente direita", "ບານພັບຂ້າງ ຂວາ", "平开 右"],
        ["side hung left"] = ["batantă stânga", "practicable izquierda", "Dreh links", "battant gauche", "sidehængt venstre", "a battente sinistra", "rozwierne lewe", "de batente esquerda", "ບານພັບຂ້າງ ຊ້າຍ", "平开 左"],
        ["tilt & turn right"] = ["oscilobatantă dreapta", "oscilobatiente derecha", "Dreh-Kipp rechts", "oscillo-battant droit", "dreje-kip højre", "anta-ribalta destra", "rozwierno-uchylne prawe", "oscilo-batente direita", "ເປີດ-ງ້ຽງ ຂວາ", "内开内倒 右"],
        ["tilt & turn left"] = ["oscilobatantă stânga", "oscilobatiente izquierda", "Dreh-Kipp links", "oscillo-battant gauche", "dreje-kip venstre", "anta-ribalta sinistra", "rozwierno-uchylne lewe", "oscilo-batente esquerda", "ເປີດ-ງ້ຽງ ຊ້າຍ", "内开内倒 左"],
        ["bottom hung"] = ["rabatantă", "abatible", "Kipp", "à soufflet", "bundhængt", "a vasistas", "uchylne", "basculante", "ບານພັບລຸ່ມ", "下悬"],
        ["top hung"] = ["proiectantă", "proyectante", "Klapp", "à l'italienne", "tophængt", "a sporgere", "odchylne", "projetante", "ບານພັບເທິງ", "上悬"],
        ["horizontal pivot"] = ["pivotantă orizontal", "pivotante horizontal", "Schwing", "basculant", "vippe", "a bilico orizzontale", "obrotowe poziome", "pivotante horizontal", "ໝຸນແນວນອນ", "水平中悬"],
        ["vertical pivot"] = ["pivotantă vertical", "pivotante vertical", "Wende", "pivotant", "lodret drejeligt", "a bilico verticale", "obrotowe pionowe", "pivotante vertical", "ໝຸນແນວຕັ້ງ", "立转"],
        ["sliding left"] = ["glisantă stânga", "corredera izquierda", "Schiebe links", "coulissant gauche", "skyde venstre", "scorrevole sinistra", "przesuwne lewe", "de correr esquerda", "ເລື່ອນ ຊ້າຍ", "推拉 左"],
        ["sliding right"] = ["glisantă dreapta", "corredera derecha", "Schiebe rechts", "coulissant droit", "skyde højre", "scorrevole destra", "przesuwne prawe", "de correr direita", "ເລື່ອນ ຂວາ", "推拉 右"],
        ["vertical sliding"] = ["glisantă vertical", "guillotina", "Vertikalschiebe", "guillotine", "lodret skyde", "a ghigliottina", "przesuwne pionowe", "guilhotina", "ເລື່ອນແນວຕັ້ງ", "上下推拉"],
        ["swing right"] = ["batantă dreapta", "batiente derecha", "Drehflügel rechts", "battant droit", "slagdør højre", "a battente destra", "rozwierne prawe", "de abrir direita", "ເປີດ ຂວາ", "平开 右"],
        ["swing left"] = ["batantă stânga", "batiente izquierda", "Drehflügel links", "battant gauche", "slagdør venstre", "a battente sinistra", "rozwierne lewe", "de abrir esquerda", "ເປີດ ຊ້າຍ", "平开 左"],
        ["double acting right"] = ["pendulară dreapta", "vaivén derecha", "Pendel rechts", "va-et-vient droit", "pendul højre", "a vento destra", "wahadłowe prawe", "vaivém direita", "ເປີດສອງທາງ ຂວາ", "双向弹簧 右"],
        ["double acting left"] = ["pendulară stânga", "vaivén izquierda", "Pendel links", "va-et-vient gauche", "pendul venstre", "a vento sinistra", "wahadłowe lewe", "vaivém esquerda", "ເປີດສອງທາງ ຊ້າຍ", "双向弹簧 左"],
        ["folding right"] = ["pliantă dreapta", "plegable derecha", "Falt rechts", "pliant droit", "folde højre", "a libro destra", "składane prawe", "dobrável direita", "ພັບ ຂວາ", "折叠 右"],
        ["folding left"] = ["pliantă stânga", "plegable izquierda", "Falt links", "pliant gauche", "folde venstre", "a libro sinistra", "składane lewe", "dobrável esquerda", "ພັບ ຊ້າຍ", "折叠 左"],
        ["lift & slide left"] = ["ridicare-glisare stânga", "elevable corredera izquierda", "Hebe-Schiebe links", "levant-coulissant gauche", "løfte-skyde venstre", "alzante scorrevole sinistra", "podnoszono-przesuwne lewe", "elevação e correr esquerda", "ຍົກ-ເລື່ອນ ຊ້າຍ", "提升推拉 左"],
        ["lift & slide right"] = ["ridicare-glisare dreapta", "elevable corredera derecha", "Hebe-Schiebe rechts", "levant-coulissant droit", "løfte-skyde højre", "alzante scorrevole destra", "podnoszono-przesuwne prawe", "elevação e correr direita", "ຍົກ-ເລື່ອນ ຂວາ", "提升推拉 右"],
        ["tilt & slide left"] = ["oscilo-glisantă stânga", "oscilo-paralela izquierda", "Parallel-Schiebe-Kipp links", "oscillo-coulissant gauche", "kip-skyde venstre", "scorrevole a ribalta sinistra", "uchylno-przesuwne lewe", "oscilo-correr esquerda", "ງ້ຽງ-ເລື່ອນ ຊ້າຍ", "平移内倒 左"],
        ["tilt & slide right"] = ["oscilo-glisantă dreapta", "oscilo-paralela derecha", "Parallel-Schiebe-Kipp rechts", "oscillo-coulissant droit", "kip-skyde højre", "scorrevole a ribalta destra", "uchylno-przesuwne prawe", "oscilo-correr direita", "ງ້ຽງ-ເລື່ອນ ຂວາ", "平移内倒 右"],
        ["double swing"] = ["batantă dublă", "batiente doble", "zweiflügelig", "double battant", "dobbelt slagdør", "a due ante", "dwuskrzydłowe", "de abrir dupla", "ເປີດສອງບານ", "双扇平开"],
        ["double acting, double"] = ["pendulară, dublă", "vaivén, doble", "Pendel, zweiflügelig", "va-et-vient, double", "pendul, dobbelt", "a vento, a due ante", "wahadłowe, dwuskrzydłowe", "vaivém, dupla", "ເປີດສອງທາງ, ສອງບານ", "双扇双向弹簧"],
        // A garage door's operation (GarageDoors.Label).
        ["sectional overhead"] = ["secțională", "seccional", "Sektionaltor", "sectionnelle", "sektionsport", "sezionale", "segmentowa", "seccionada", "ປະຕູແບບຊິ້ນສ່ວນ", "分节式提升"],
        ["roller"] = ["rulantă", "enrollable", "Rolltor", "enroulable", "rulleport", "avvolgibile", "rolowana", "de enrolar", "ມ້ວນ", "卷帘"],
        ["up-and-over"] = ["basculantă", "basculante", "Schwingtor", "basculante", "vippeport", "basculante", "uchylna", "basculante", "ຍົກຂຶ້ນ", "翻板"],
        ["side-sliding sectional, to the left"] = ["secțională laterală, spre stânga", "seccional lateral, a la izquierda", "Seitensektionaltor, nach links", "sectionnelle latérale, vers la gauche", "sideskydeport, mod venstre", "sezionale laterale, a sinistra", "segmentowa boczna, w lewo", "seccionada lateral, para a esquerda", "ຊິ້ນສ່ວນເລື່ອນຂ້າງ, ໄປຊ້າຍ", "侧滑分节式，向左"],
        ["side-sliding sectional, to the right"] = ["secțională laterală, spre dreapta", "seccional lateral, a la derecha", "Seitensektionaltor, nach rechts", "sectionnelle latérale, vers la droite", "sideskydeport, mod højre", "sezionale laterale, a destra", "segmentowa boczna, w prawo", "seccionada lateral, para a direita", "ຊິ້ນສ່ວນເລື່ອນຂ້າງ, ໄປຂວາ", "侧滑分节式，向右"],

        // A louvre bank's operation (LouvreBanks.Label, forum topic 408).
        ["louvre"] = ["lamele mobile", "lamas", "Lamellen", "jalousie", "lameller", "gelosia", "żaluzjowe", "lâminas", "ບານເກັດ", "百叶"],
        ["fixed louvre"] = ["lamele fixe", "lamas fijas", "feste Lamellen", "lames fixes", "faste lameller", "lamelle fisse", "lamele stałe", "lâminas fixas", "ບານເກັດແບບຕາຍ", "固定百叶"],

        // ---- the Hanging row (ScheduleLayout.HangingText)
        ["glass hinges"] = ["balamale pentru sticlă", "bisagras para vidrio", "Glastürbänder", "paumelles pour verre", "glashængsler", "cerniere per vetro", "zawiasy do szkła", "dobradiças para vidro", "ບານພັບແກ້ວ", "玻璃合页"],
        ["pivots and patch fittings"] = ["pivoți și accesorii de prindere", "pivotes y herrajes de vidrio", "Zapfenbänder und Beschläge", "pivots et pinces", "tapbånd og beslag", "perni e pinze", "zawiasy czopowe i okucia", "pivôs e ferragens", "ແກນໝຸນ ແລະ ອຸປະກອນຍຶດ", "地轴与夹具"],
        ["floor spring"] = ["amortizor de pardoseală", "freno de suelo", "Bodentürschließer", "pivot de sol", "gulvdørlukker", "chiudiporta a pavimento", "samozamykacz podłogowy", "mola de piso", "ສະປິງພື້ນ", "地弹簧"],
        ["floor spring {0} kg ({1})"] = ["amortizor de pardoseală {0} kg ({1})", "freno de suelo {0} kg ({1})", "Bodentürschließer {0} kg ({1})", "pivot de sol {0} kg ({1})", "gulvdørlukker {0} kg ({1})", "chiudiporta a pavimento {0} kg ({1})", "samozamykacz podłogowy {0} kg ({1})", "mola de piso {0} kg ({1})", "ສະປິງພື້ນ {0} kg ({1})", "地弹簧 {0} kg ({1})"],
        ["double action"] = ["dublă acțiune", "doble acción", "doppelt wirkend", "double action", "dobbeltvirkende", "doppia azione", "dwustronne", "dupla ação", "ສອງທິດທາງ", "双向"],
        ["single action"] = ["simplă acțiune", "acción simple", "einfach wirkend", "simple action", "enkeltvirkende", "azione singola", "jednostronne", "ação simples", "ທິດທາງດຽວ", "单向"],
        ["single and double action"] = ["simplă și dublă acțiune", "acción simple y doble", "einfach und doppelt wirkend", "simple et double action", "enkelt- og dobbeltvirkende", "azione singola e doppia", "jedno- i dwustronne", "ação simples e dupla", "ທິດທາງດຽວ ແລະ ສອງທິດທາງ", "单向和双向"],
        ["pivot {0} mm"] = ["pivot {0} mm", "pivote {0} mm", "Drehpunkt {0} mm", "axe {0} mm", "drejepunkt {0} mm", "perno {0} mm", "oś obrotu {0} mm", "pivô {0} mm", "ແກນໝຸນ {0} mm", "转轴 {0} mm"],
        ["heel strap"] = ["papuc inferior", "zapata inferior", "Schuhbeschlag", "sabot bas", "bundbeslag", "scarpetta inferiore", "okucie dolne (stopka)", "sapata inferior", "ແຜ່ນຍຶດລຸ່ມ", "底夹（鞋式）"],
        ["bottom patch"] = ["prindere inferioară", "herraje inferior", "Eckbeschlag unten", "pince basse", "hjørnebeslag forneden", "pinza inferiore", "okucie narożne dolne", "ferragem inferior", "ຕົວຍຶດລຸ່ມ", "底角夹"],
        ["hold-open {0}°"] = ["blocare la {0}°", "retención a {0}°", "Feststellung {0}°", "arrêt à {0}°", "fastholdelse {0}°", "fermo a {0}°", "blokada {0}°", "retenção a {0}°", "ຄ້າງເປີດ {0}°", "定位 {0}°"],
        // A louvred window's (LouvreBanks.Describe, forum topic 408).
        ["{0} blades, {1}, {2} mm"] = ["{0} lamele, {1}, {2} mm", "{0} lamas, {1}, {2} mm", "{0} Lamellen, {1}, {2} mm", "{0} lames, {1}, {2} mm", "{0} lameller, {1}, {2} mm", "{0} lamelle, {1}, {2} mm", "lamele: {0}, {1}, {2} mm", "{0} lâminas, {1}, {2} mm", "{0} ແຜ່ນ, {1}, {2} mm", "{0} 片叶片，{1}，{2} mm"],
        ["glass"] = ["sticlă", "vidrio", "Glas", "verre", "glas", "vetro", "szkło", "vidro", "ແກ້ວ", "玻璃"],
        ["aluminium"] = ["aluminiu", "aluminio", "Aluminium", "aluminium", "aluminium", "alluminio", "aluminium", "alumínio", "ອາລູມິນຽມ", "铝"],
        ["timber"] = ["lemn", "madera", "Holz", "bois", "træ", "legno", "drewno", "madeira", "ໄມ້", "木"],
        ["up to {0}°"] = ["până la {0}°", "hasta {0}°", "bis {0}°", "jusqu'à {0}°", "op til {0}°", "fino a {0}°", "do {0}°", "até {0}°", "ສູງສຸດ {0}°", "最大 {0}°"],
        // A garage door's (GarageDoors.Describe).
        ["{0} panels"] = ["{0} panouri", "{0} paneles", "{0} Sektionen", "{0} panneaux", "{0} sektioner", "{0} pannelli", "segmenty: {0}", "{0} painéis", "{0} ແຜ່ນ", "{0} 块板"],
        ["ribbed"] = ["nervurat", "acanalado", "gesickt", "rainuré", "riflet", "nervato", "przetłoczenia", "nervurado", "ມີຮ່ອງ", "条纹"],
        ["flat"] = ["neted", "liso", "glatt", "lisse", "glat", "liscio", "gładki", "liso", "ລຽບ", "平板"],
        ["V-groove"] = ["canelură V", "ranura en V", "V-Sicke", "rainure en V", "V-rille", "scanalatura a V", "przetłoczenie V", "ranhura em V", "ຮ່ອງ V", "V 形槽"],
        ["glazed top"] = ["vitrat sus", "acristalado arriba", "oben verglast", "vitré en haut", "glas foroven", "vetrato in alto", "przeszklenie górą", "envidraçado em cima", "ມີແກ້ວດ້ານເທິງ", "顶部玻璃"],
        ["standard track"] = ["șină standard", "guía estándar", "Standardbeschlag", "rail standard", "standardskinne", "guida standard", "prowadnice standardowe", "calha padrão", "ລາງມາດຕະຖານ", "标准导轨"],
        ["low-headroom track"] = ["șină pentru spațiu redus", "guía para dintel reducido", "Beschlag für niedrigen Sturz", "rail linteau réduit", "skinne til lav overhøjde", "guida per architrave ribassato", "prowadnice niskie", "calha para espaço reduzido", "ລາງສຳລັບເພດານຕ່ຳ", "低净空导轨"],
        ["high-lift track (+{0} mm)"] = ["șină înălțată (+{0} mm)", "guía de elevación alta (+{0} mm)", "höhergeführter Beschlag (+{0} mm)", "rail rehaussé (+{0} mm)", "højløftskinne (+{0} mm)", "guida rialzata (+{0} mm)", "prowadnice podwyższone (+{0} mm)", "calha de elevação alta (+{0} mm)", "ລາງຍົກສູງ (+{0} mm)", "高提升导轨 (+{0} mm)"],
        ["box outside"] = ["casetă exterioară", "cajón exterior", "Kasten außen", "coffre extérieur", "kasse udvendig", "cassonetto esterno", "skrzynka zewnętrzna", "caixa exterior", "ກ່ອງດ້ານນອກ", "外置卷箱"],
        ["box inside"] = ["casetă interioară", "cajón interior", "Kasten innen", "coffre intérieur", "kasse indvendig", "cassonetto interno", "skrzynka wewnętrzna", "caixa interior", "ກ່ອງດ້ານໃນ", "内置卷箱"],
        ["canopy"] = ["cu copertină", "desbordante", "ausschwingend", "débordante", "udsvingende", "debordante", "wystająca", "com pala", "ຍື່ນອອກ", "外翻式"],
        ["retractable"] = ["retractabilă", "no desbordante", "nicht ausschwingend", "non débordante", "indtrækkelig", "non debordante", "chowana", "retrátil", "ຫົດເຂົ້າ", "内收式"],
        ["wicket door {0} mm"] = ["ușă pietonală {0} mm", "puerta peatonal {0} mm", "Schlupftür {0} mm", "portillon {0} mm", "gangdør {0} mm", "porta pedonale {0} mm", "drzwi przejściowe {0} mm", "porta pedonal {0} mm", "ປະຕູນ້ອຍ {0} mm", "小门 {0} mm"],
        ["headroom {0} mm"] = ["spațiu deasupra {0} mm", "dintel necesario {0} mm", "Sturzhöhe {0} mm", "retombée de linteau {0} mm", "overhøjde {0} mm", "spazio sopra {0} mm", "nadproże {0} mm", "espaço superior {0} mm", "ພື້ນທີ່ເທິງ {0} mm", "上部空间 {0} mm"],
        ["backroom {0} mm"] = ["adâncime necesară {0} mm", "fondo necesario {0} mm", "Einbautiefe {0} mm", "profondeur {0} mm", "indbygningsdybde {0} mm", "profondità {0} mm", "głębokość {0} mm", "profundidade {0} mm", "ພື້ນທີ່ດ້ານຫຼັງ {0} mm", "进深空间 {0} mm"],
        ["sideroom {0} mm"] = ["spațiu lateral {0} mm", "espacio lateral {0} mm", "seitlicher Anschlag {0} mm", "écoinçon {0} mm", "sideplads {0} mm", "spazio laterale {0} mm", "węgarek {0} mm", "espaço lateral {0} mm", "ພື້ນທີ່ດ້ານຂ້າງ {0} mm", "侧面空间 {0} mm"],
        // A bay, bow or box window (BayWindows.Describe).
        ["Bay {0}°, projection {1}, {2} faces"] = ["Bovindou {0}°, ieșire {1}, {2} fețe", "Mirador {0}°, vuelo {1}, {2} caras", "Erker {0}°, Auskragung {1}, {2} Seiten", "Oriel {0}°, saillie {1}, {2} faces", "Karnap {0}°, fremspring {1}, {2} sider", "Bovindo {0}°, sporgenza {1}, {2} facce", "Wykusz {0}°, wysięg {1}, ścian: {2}", "Janela saliente {0}°, projeção {1}, {2} faces", "ປ່ອງຢ້ຽມຍື່ນ {0}°, ຍື່ນອອກ {1}, {2} ດ້ານ", "凸窗 {0}°，外伸 {1}，{2} 面"],
        ["Bow, projection {0}, {1} faces"] = ["Bovindou curb, ieșire {0}, {1} fețe", "Mirador curvo, vuelo {0}, {1} caras", "Runderker, Auskragung {0}, {1} Seiten", "Oriel cintré, saillie {0}, {1} faces", "Buet karnap, fremspring {0}, {1} sider", "Bovindo curvo, sporgenza {0}, {1} facce", "Wykusz łukowy, wysięg {0}, ścian: {1}", "Janela saliente curva, projeção {0}, {1} faces", "ປ່ອງຢ້ຽມຍື່ນໂຄ້ງ, ຍື່ນອອກ {0}, {1} ດ້ານ", "弧形凸窗，外伸 {0}，{1} 面"],
        ["Box, projection {0}, solid sides"] = ["Bovindou rectangular, ieșire {0}, laturi pline", "Mirador rectangular, vuelo {0}, laterales ciegos", "Kastenerker, Auskragung {0}, geschlossene Seiten", "Oriel rectangulaire, saillie {0}, côtés pleins", "Kassekarnap, fremspring {0}, lukkede sider", "Bovindo rettangolare, sporgenza {0}, fianchi ciechi", "Wykusz prostokątny, wysięg {0}, boki pełne", "Janela saliente retangular, projeção {0}, laterais cegas", "ປ່ອງຢ້ຽມຍື່ນສີ່ຫຼ່ຽມ, ຍື່ນອອກ {0}, ຂ້າງທຶບ", "矩形凸窗，外伸 {0}，实心侧板"],
        ["Box, projection {0}, glazed sides"] = ["Bovindou rectangular, ieșire {0}, laturi vitrate", "Mirador rectangular, vuelo {0}, laterales acristalados", "Kastenerker, Auskragung {0}, verglaste Seiten", "Oriel rectangulaire, saillie {0}, côtés vitrés", "Kassekarnap, fremspring {0}, glassider", "Bovindo rettangolare, sporgenza {0}, fianchi vetrati", "Wykusz prostokątny, wysięg {0}, boki przeszklone", "Janela saliente retangular, projeção {0}, laterais envidraçadas", "ປ່ອງຢ້ຽມຍື່ນສີ່ຫຼ່ຽມ, ຍື່ນອອກ {0}, ຂ້າງແກ້ວ", "矩形凸窗，外伸 {0}，玻璃侧板"],

        // ---- the notes under the cards (ScheduleLayout.HandNote)
        ["Swing left or right: the leaf opens to the left or right of the line from its handle to its hinges."] = [
            "Batantă stânga sau dreapta: foaia se deschide la stânga sau la dreapta liniei de la mâner la balamale.",
            "Batiente izquierda o derecha: la hoja abre a la izquierda o a la derecha de la línea que va de la manilla a las bisagras.",
            "Drehflügel links oder rechts: der Flügel öffnet links oder rechts der Linie vom Drücker zu den Bändern.",
            "Battant gauche ou droit : le vantail s'ouvre à gauche ou à droite de la ligne allant de la poignée aux paumelles.",
            "Slagdør venstre eller højre: fløjen åbner til venstre eller højre for linjen fra håndtaget til hængslerne.",
            "Battente sinistra o destra: l'anta si apre a sinistra o a destra della linea dalla maniglia alle cerniere.",
            "Rozwierne lewe lub prawe: skrzydło otwiera się na lewo lub na prawo od linii od klamki do zawiasów.",
            "De abrir esquerda ou direita: a folha abre para a esquerda ou para a direita da linha do puxador às dobradiças.",
            "ເປີດຊ້າຍ ຫຼື ຂວາ: ບານປະຕູເປີດໄປທາງຊ້າຍ ຫຼື ຂວາ ຂອງເສັ້ນຈາກມືຈັບຫາບານພັບ.",
            "左开或右开：门扇开向从把手到合页连线的左侧或右侧。"],
        ["Windows' left and right: the hinges as seen from inside, the side the sashes open to."] = [
            "Stânga și dreapta la ferestre: balamalele văzute din interior, partea spre care se deschid cercevelele.",
            "Izquierda y derecha de las ventanas: las bisagras vistas desde el interior, el lado hacia el que abren las hojas.",
            "Links und rechts bei Fenstern: die Bänder von innen gesehen, der Seite, zu der die Flügel öffnen.",
            "Gauche et droite des fenêtres : les paumelles vues de l'intérieur, du côté où s'ouvrent les ouvrants.",
            "Vinduers venstre og højre: hængslerne set indefra, den side rammerne åbner til.",
            "Sinistra e destra delle finestre: le cerniere viste dall'interno, il lato verso cui si aprono le ante.",
            "Lewe i prawe okna: zawiasy widziane od wewnątrz, od strony, na którą otwierają się skrzydła.",
            "Esquerda e direita das janelas: as dobradiças vistas do interior, o lado para onde abrem as folhas.",
            "ຊ້າຍ ແລະ ຂວາ ຂອງປ່ອງຢ້ຽມ: ບານພັບເບິ່ງຈາກດ້ານໃນ, ດ້ານທີ່ບານເປີດໄປ.",
            "窗的左右：从室内看合页的位置，即窗扇开启的一侧。"],
        ["Elevations seen from the interior, the side it opens to."] = [
            "Vederi din interior, partea spre care se deschide.",
            "Alzados vistos desde el interior, el lado hacia el que abre.",
            "Ansichten von innen, der Seite, zu der es öffnet.",
            "Élévations vues de l'intérieur, du côté où il s'ouvre.",
            "Opstalter set indefra, den side det åbner til.",
            "Prospetti visti dall'interno, il lato verso cui si apre.",
            "Widoki od wewnątrz, od strony otwierania.",
            "Alçados vistos do interior, o lado para onde abre.",
            "ຮູບດ້ານເບິ່ງຈາກດ້ານໃນ, ດ້ານທີ່ເປີດໄປ.",
            "立面从室内看，即开启的一侧。"],
        ["Elevations seen from the interior, the side it opens to; exterior ones from outside."] = [
            "Vederi din interior, partea spre care se deschide; cele exterioare din afară.",
            "Alzados vistos desde el interior, el lado hacia el que abre; los exteriores desde fuera.",
            "Ansichten von innen, der Seite, zu der es öffnet; die äußeren von außen.",
            "Élévations vues de l'intérieur, du côté où il s'ouvre ; les extérieures depuis l'extérieur.",
            "Opstalter set indefra, den side det åbner til; de udvendige udefra.",
            "Prospetti visti dall'interno, il lato verso cui si apre; quelli esterni dall'esterno.",
            "Widoki od wewnątrz, od strony otwierania; zewnętrzne od zewnątrz.",
            "Alçados vistos do interior, o lado para onde abre; os exteriores de fora.",
            "ຮູບດ້ານເບິ່ງຈາກດ້ານໃນ, ດ້ານທີ່ເປີດໄປ; ດ້ານນອກເບິ່ງຈາກພາຍນອກ.",
            "立面从室内看，即开启的一侧；外立面从室外看。"],
        ["Elevations seen from outside, the side it is pushed from."] = [
            "Vederi din exterior, partea din care se împinge.",
            "Alzados vistos desde fuera, el lado desde el que se empuja.",
            "Ansichten von außen, der Seite, von der es aufgedrückt wird.",
            "Élévations vues de l'extérieur, du côté d'où on le pousse.",
            "Opstalter set udefra, den side det skubbes fra.",
            "Prospetti visti dall'esterno, il lato da cui si spinge.",
            "Widoki od zewnątrz, od strony pchania.",
            "Alçados vistos de fora, o lado de onde se empurra.",
            "ຮູບດ້ານເບິ່ງຈາກພາຍນອກ, ດ້ານທີ່ຍູ້ເປີດ.",
            "立面从室外看，即推开的一侧。"],
        ["{0}: the type's mirror image, flipped to the other hand."] = [
            "{0}: imaginea în oglindă a tipului, cu deschiderea inversată.",
            "{0}: la imagen simétrica del tipo, con la mano contraria.",
            "{0}: das Spiegelbild des Typs, auf die andere Hand gedreht.",
            "{0} : l'image miroir du type, au sens inverse.",
            "{0}: typens spejlbillede, vendt til den anden hånd.",
            "{0}: l'immagine speculare del tipo, con la mano opposta.",
            "{0}: lustrzane odbicie typu, na drugą stronę.",
            "{0}: a imagem espelhada do tipo, com a mão contrária.",
            "{0}: ຮູບສະທ້ອນຂອງປະເພດ, ກັບໄປອີກດ້ານ.",
            "{0}：该类型的镜像，开启方向相反。"],

        // ---- titles: a new schedule's default name, a document's table, a page's carried-over title
        ["Joinery schedule"] = ["Tabel tâmplărie", "Cuadro de carpinterías", "Türen- und Fensterliste", "Tableau des menuiseries", "Dør- og vinduesliste", "Abaco dei serramenti", "Zestawienie stolarki", "Mapa de caixilharia", "ຕາຕະລາງປະຕູ ແລະ ປ່ອງຢ້ຽມ", "门窗表"],
        ["Door schedule"] = ["Tabel uși", "Cuadro de puertas", "Türliste", "Tableau des portes", "Dørliste", "Abaco delle porte", "Zestawienie drzwi", "Mapa de portas", "ຕາຕະລາງປະຕູ", "门表"],
        ["Window schedule"] = ["Tabel ferestre", "Cuadro de ventanas", "Fensterliste", "Tableau des fenêtres", "Vinduesliste", "Abaco delle finestre", "Zestawienie okien", "Mapa de janelas", "ຕາຕະລາງປ່ອງຢ້ຽມ", "窗表"],
        ["Lintel schedule"] = ["Tabel buiandrugi", "Cuadro de dinteles", "Sturzliste", "Tableau des linteaux", "Overliggerliste", "Abaco degli architravi", "Zestawienie nadproży", "Mapa de vergas", "ຕາຕະລາງຄານເທິງປະຕູ", "过梁表"],
        ["{0} (continued)"] = ["{0} (continuare)", "{0} (continuación)", "{0} (Fortsetzung)", "{0} (suite)", "{0} (fortsat)", "{0} (continua)", "{0} (cd.)", "{0} (continuação)", "{0} (ຕໍ່)", "{0}（续）"],
    };

    /// <summary>The English words this table translates (for the tests: every one in every language).</summary>
    public static IEnumerable<string> Keys => Words.Keys;

    /// <summary>The languages after English, in the order the table keeps them.</summary>
    public static IReadOnlyList<string> Languages => Order;

    /// <summary>A word or phrase in a language: the English for "en", an unknown language or a word not here.</summary>
    public static string Of(string en, string? lang)
    {
        if (lang == null || lang == "en") return en;
        var i = Array.IndexOf(Order, lang);
        return i >= 0 && Words.TryGetValue(en, out var by) && i < by.Length ? by[i] : en;
    }

    /// <summary>A pattern (<c>"{0} panels"</c>) in a language, filled in with the values as they are written.</summary>
    public static string Format(string en, string? lang, params object[] values) =>
        string.Format(CultureInfo.InvariantCulture, Of(en, lang), values);
}
