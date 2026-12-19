---
title: Tomten och dess data
order: 52
summary: Ta in inmätningen, fastigheten, grannarna och ett ortofoto i verkliga koordinater från DXF, CSV, GeoJSON, CityJSON och en georefererad bild.
---

<!-- video garden -->

Fliken **Tomt** rymmer marken som byggnaden står på: terrängen, fastigheten, grannbyggnaderna och ett flygfoto, vart och ett där det verkligen ligger. Gruppen **Importera** hämtar dem från de filer som mätare och fastighetsregister lämnar över.

![Fliken Tomt](shots/ribbon-site.webp)

## Verkliga koordinater

En inmätning kommer i kartkoordinater: öst- och nordkoordinater, hundratals kilometer från noll. Lapin håller modellen nära sitt origo och knyter den till kartan genom **mätpunkten** (survey point). Den första importen till ett projekt gör detta åt dig: mätpunkten går till planens origo, på filens första koordinater avrundade till hel meter, och varje senare import landar på samma plats.

**Hantera → Plats** visar det **koordinatsystem** som öst- och nordkoordinaterna ligger i, samt bas- och mätpunkten. Lapin känner till Stereo 70 (EPSG:3844, Rumäniens nationella nät), UTM-zon 34 och 35 (EPSG:32634, 32635), Web Mercator (EPSG:3857) samt longitud och latitud (WGS 84, EPSG:4326). En fil i ett annat av dessa system konverteras när den tas in: en GeoJSON i longitud och latitud landar på Stereo 70-planen där den hör hemma. Lambert-93 (EPSG:2154, Frankrikes nationella nät) är också känt.

**Andra nationella nät.** Det grekiska nätet (EPSG:2100, GGRS87, som används för det grekiska fastighetsregistret och bygglov) finns också i listan, med sin vanliga skiftning till WGS 84 (EPSG:1272, noggrann på en eller två meter). Lapin bär inte på någon EPSG-databas, så ett nät som inte finns i listan definieras för hand: välj **Anpassat (PROJ-sträng eller parametrar)…** längst ner under **Koordinatsystem**. Klistra in dess **PROJ-sträng** (epsg.io och spatialreference.org ger en för varje kod, till exempel `+proj=tmerc +lat_0=0 +lon_0=24 +k=0.9996 +x_0=500000 +y_0=0 +ellps=GRS80 +towgs84=-199.87,74.79,246.62,0,0,0,0 +units=m`), eller växla till **Parametrar** och fyll i projektionen (Transverse Mercator, UTM, Oblique Stereographic, Lambert Conic Conformal eller Mercator), ellipsoiden, origot, skalfaktorn, falsk öst- och nordkoordinat samt **Skiftning till WGS 84** (3 eller 7 värden, som PROJ:s `+towgs84`). Ge det ett **Namn**: planerna, koordinattabellerna och IFC-exporten kallar det vid det namnet. Under **Kontrollera en känd punkt** skriver du in en latitud och longitud som din mätare gav dig: Lapin skriver ut de öst- och nordkoordinater det beräknar, så att du kan jämföra dem innan du använder systemet. Lapin nekar det som det inte kan beräkna och anger varför: nätskiftfiler (`+nadgrids`), andra projektioner, andra enheter än meter eller en ren EPSG-kod. **Använd för projektet** gör det till projektets (ett ångringssteg); **Spara i mitt bibliotek** sparar det på den här datorn, och det visas under **Mitt bibliotek** i listan för varje projekt. Ett anpassat system skrivs till IFC som en IfcProjectedCRS med ditt namn och dess PROJ-sträng som beskrivning, och Lapin läser tillbaka det när det öppnar filen.

![Hantera → Plats → Koordinatsystem → Anpassat: ett nät via sin PROJ-sträng](shots/site-location-custom.webp)

**Latitud och longitud.** Baspunkten kan också ta sin **Latitud** och **Longitud** (WGS 84, i grader). Med ett projicerat koordinatsystem och ingen mätpunkt knyter de projektet till kartan på egen hand: Lapin räknar ut baspunktens öst- och nordkoordinater i det systemet, och planerna, punktkoordinaterna, DXF i kartkoordinater och exporterna använder dem som de skulle göra med en mätpunkts. En mätpunkt som du själv ställer in går före.

**På kartan i andra program.** IFC-exporten skriver projektets koppling till kartan så som buildingSMART:s guide till georeferering begär: en **IfcProjectedCRS** namngiven efter sin EPSG-kod (EPSG:3844…) med sitt datum, sin projektion, zon och metern, samt en **IfcMapConversion** med det interna origots öst-, nord- och höjdkoordinater, vridningen mot verklig norr och skalan 1, så att ett GIS-program, Bonsai eller en visare placerar modellen där den ligger. IfcSite bär baspunktens latitud, longitud och höjd. Ett projekt med latitud och longitud men inget projicerat system skrivs i platsens UTM-zon, och exporten talar om det; ett projekt utan något av detta skriver ingenting om kartan. En IFC med en kartkonvertering (IFC4 och IFC4X3, eller IFC2X3:s ePSet_MapConversion och ePSet_ProjectedCRS) knyter ett projekt som ännu inte är knutet när den kommer in, och enbart en tomts latitud och longitud blir baspunktens.

![Hantera → Plats: koordinatsystemet och mätpunkten](shots/site-location.webp)

**Projektets punkter**, som i Revit. **Vy → Koordinatpunkter** (eller **Visa interna origo, baspunkten och mätpunkten i planer och 3D** i Hantera → Plats) ritar tre punkter i planer och i 3D-vyn:

- **interna origo**, planens 0,0, som aldrig flyttas: dess X-axel i rött och dess Y-axel i grönt (och Z i blått i 3D);
- **projektets baspunkt**, en cirkel med ett kors: dess höjd (där ±0.00 ligger), dess kartkoordinater när projektet är knutet till kartan, och en pil mot **verklig norr** med sin vinkel när projektet är vridet från den (**Verklig norr** i Hantera → Plats);
- **mätpunkten (survey point)**, en triangel, med dess öst-, nord- och höjdkoordinater.

En plan snäpper till alla tre, visade eller ej (snäppet **Origo**, se [Snäpp och hjälpmedel](drafting.md#snaps-and-helpers)). 3D-vyn ritar dem på sina platser vid varje zoomnivå, över modellen.

![Interna origo, baspunkten vriden 12,5° från verklig norr och mätpunkten i 3D](shots/location-3d.webp)

**Koordinater vid markören.** Medan markören är i en plan visar statusraden var den befinner sig. Ett klick på koordinaterna väljer vad de läses från: **interna origo**, **projektets baspunkt**, **mätpunkten (karta)** (öst- och nordkoordinater, vridna till verklig norr, så som IFC-exporten skriver dem) eller **UCS** (se [Snäpp och hjälpmedel](drafting.md#snaps-and-helpers)). Valet sparas i **Arkiv → Inställningar… → Koordinater**.

**Planer av ett georefererat projekt.** Modellen ritas i sina egna koordinater, nära det interna origot; kartans koordinater räknas ut från mätpunkten, så en plan förblir lika exakt och snabb som vilken annan som helst. Tre saker sätter den på kartan:

- **Punktkoordinater.** **Annotera → Mått**, inställt på **Punktkoordinat** i dess fält (DIMCOORD): klicka på en punkt och sedan där dess hänvisningslinje slutar. Den skriver punktens **E** och **N** i meter, via mätpunkten och vriden till verklig norr; utan mätpunkt dess **X** och **Y** från projektets baspunkt. Skriv **M**, **P** eller **I** först för att välja kartan, baspunkten eller planens origo. Värdena räknas ut på varje ritning: flytta mätpunkten så skrivs varje punktkoordinat om.
- **En plan i kartkoordinater.** Planens **DXF**-knapp exporterar den **i planens koordinater** (millimeter från interna origo), **från projektets baspunkt** (millimeter) eller **i kartkoordinater** (E och N i meter, vridna till verklig norr), så att ritningen landar på fastighetskartan eller mätarens DXF.
- **Verklig norr uppåt.** När projektet är vridet från verklig norr vrider kompassknappen i planens fält planen på skärmen så att verklig norr pekar uppåt, och tillbaka. Ritning, snäpp, rutnätet och UCS vrids med den; valet hör till planvyn och sparas med projektet (ett ångringssteg; en nivåplan utan egen vy blir sin planvy), och ett val som den här datorn kom ihåg från en tidigare version visas fortfarande tills du ändrar det. Ritningsblad och PDF behåller projektnorr uppåt. För att skriva ut en vriden plan använder du **Rotera vy → Verklig norr uppåt** i stället (se [Rotera en plan](views.md#rotating-a-plan)): orienteringen hör till vyn, sparas med projektet, och dess ritningsblad skriver ut den som den visas.

![En punktkoordinat på en plan av ett georefererat projekt, verklig norr uppåt](shots/spot-coordinate.webp)

## Importera

- **Terräng från punkter** läser en CSV- eller textfil från en inmätning: x y z, eller nummer nord öst höjd, en punkt per rad.
- **Terräng från LandXML** tar in varje yta i filen som en terräng uppbyggd av filens egna trianglar (dess ytor), så dess hål och dess konkava kant förblir som filen har dem; ytor markerade som osynliga utelämnas. En yta utan deltrianglar trianguleras från sina punkter.
- **Punkter från DXF** läser en inmätningsritning: POINT-entiteter med sina höjder, block insatta på en höjd eller som bär den som ett attribut, höjder skrivna bredvid punkter (”245.37” bredvid sitt kryss), samt höjdkurvor på sin nivå. När ritningen har punkter på flera lager listar Lapin dem med hur många punkter vart och ett rymmer, och du väljer vilka som ska tas med. Punkterna skapar en terräng. En DXF namnger inget system, så Lapin tolkar tal i kartstorlek efter deras intervall (Stereo 70, Lambert-93, UTM). Tal från ett system som det inte känner igen behålls som de är, och Lapin talar om det: namnge systemet i **Hantera → Plats**, eller konvertera ritningen först.
- **Terräng från höjdkurvor** (under **Importera terräng**) gör en terräng av kurvor som ritats platt, så som en CAD-inmätning ofta har dem: linjer utan höjd, med nivåerna bara skrivna bredvid sig. Ta in ritningen med **Importera DXF**, rita en rät linje tvärs över kurvorna med start vid den vars nivå du känner till, markera kurvorna tillsammans med den linjen och klicka på verktyget. **Konvertera till… → Terräng** öppnas med **Höjder** satt till **Längs en linje dragen tvärs över dem**: skriv **Start**, nivån för den första kurvan linjen korsar, och **Intervall** till varje nästa (negativt när marken faller längs linjen). Höjderna kan också komma **Från numret i varje lagers namn** (CONTOUR_125.5, CURVA-1050), när varje nivå har sitt eget lager. Markera en sluten kontur tillsammans med dem och välj **Gräns: Den största valda slutna formen** för att beskära terrängen till den; kurvorna får löpa förbi den. **Förenkla kurvor inom** utelämnar de punkter som avviker mindre än så från linjen mellan sina grannar, för en lättare terräng (tomt: varje punkt som ritad). Marken passerar exakt genom varje kurva. En kurva som linjen inte korsar lämnas som ritad, och listan i dialogen anger varför. Med **Behåll ritningen** ibockad bygger en ny konvertering av samma kurvor (en annan start, ett annat intervall) om samma terräng i stället för att lägga till en andra. Ett ångringssteg.
- **Importera DXF** kan göra en terräng av en ritnings 3D-ytor och nät: välj **Terräng** bredvid dess 3D-ytor (se [Import och export](import-export.md)). Ytor som utgör en markyta behålls som terrängens trianglar, som hos en LandXML-yta.
- **GeoJSON** hämtar fastigheter, linjer och punkter. En fil med en polygon ger **fastigheten**; en med flera ger områden. Fastigheten ritar också upp terrängens fastighetsgräns, med dess area. Filer från fastighetsregistret i Stereo 70 anger det i filen, och Lapin läser det; en fil som inget säger är longitud och latitud, så som GeoJSON-standarden kräver.
- **CityJSON** hämtar grannbyggnaderna med sina ytor, på deras plats och höjd. De är skrivskyddade referenser; de kastar skuggor i solstudien.
- **Ortofoto** lägger ett flygfoto under tomten. Välj bilden (JPEG eller PNG, upp till 8 MB) tillsammans med dess världskarta (world file: `.jgw`, `.pgw` eller `.wld`): världskartan anger var bilden ligger. Fotot ritas under planen och klär terrängen i 3D.

![Tomtplanen: ortofotot, inmätningsterrängens höjdkurvor, fastigheten och grannens fotavtryck](shots/site-plan.webp)

![Samma tomt i 3D: fotot på marken, grannen på sin höjd](shots/site-3d.webp)

Allt som importerats sparas i projektfilen. Ett objekt tar sitt namn från filen (en fastighets registerbeteckning, när filen har en) och behåller filens övriga egenskaper med sig; markera det för att se dess area eller längd.

## Vägar, kurvor och linjeverk

En **väg** eller en **gångväg** följer sin axel. I **Korridor…** (CR) ger fliken **Kurvor** varje brytpunkt på axeln en radie med en klotoid in och ut, så som en vägprojektör lägger ut en kurva; en brytpunkt som lämnas på 0 förblir ett hörn, och kurvor som inte får plats mellan sina grannar nekas med anledning. Sektionerna (längdmätningen), längdprofilen och tvärsektionerna följer den krökta axeln, och IFC 4.3 skriver den som en alignment.

En gångväg eller en väg, en stödmur eller ett dike delas, trimmas, förlängs och förskjuts med väggarnas verktyg (**Ändra → Dela element**, **Ändra → Trimma/Förläng element**, **Förskjut**). Dess längdmätning fortsätter: den andra delen börjar vid den sektion där snittet gjordes, så den projekterade profilen, tvärsektionerna och de fogar som begärts vid sektioner stannar där de var. Ett snitt måste hamna på en rak sträcka av axeln, inte i en kurva, och varje brytpunkt behåller sin kurva. En axel importerad som IFC 4.3-alignmentsegment kapas inte här.

**Fortsätt bana.** Högerklicka på greppet vid en ände av ett räcke, en installationssträcka, en gångväg, en väg eller en stödmur → **Fortsätt bana** (eller skriv **CONTINUE** med den markerad och klicka nära en ände): nästa klick lägger till punkter bortom den änden, med inskrivna längder och vinklar som vilken punkt som helst tar, och **A** ritar nästa som bågar som fortsätter i tangent med linjen (**L** tillbaka till raka linjer, **U** tar tillbaka senaste punkten). **Enter** lägger till alla på en gång, ett ångringssteg; **Esc** släpper dem. Elementet behåller sin identitet: ett räckes stolpar placeras längs hela linjen, en sträckas avgreningar stannar där de var längs den (dess ände släpper den port den satt på), en gångvägs längdmätning fortsätter (fortsatt från sin start börjar den tidigare). Väggar, balkar och andra element av ett segment ritas vidare från en ände med sitt eget verktyg, som tidigare.

**Korsningar.** Där gångvägar eller vägar möts (ett kors, ett T, ett L) ritas de i plan som en enda belagd yta: deras konturer förenas, varje hörn där den ena möter den andra rundas av med en radie, och varje vägs egna linjer (dess kontur, körbanekanter och fogar) stannar där den andra börjar. En mittlinje stannar bara där dess väg slutar inuti den andra (grenen i ett T); en väg som passerar rakt igenom behåller sin mittlinje hel, så vid ett T löper huvudvägens mittlinje vidare och vid ett kors gör båda det. En vägs egenskaper håller det: **Förena vid korsningar** (på för en väg du ritar nu), **Korsningshörn** (**avrundade** eller **rätvinkliga (ingen radie)**) och **Avrundningsradie** (tom: 3 m för en väg, 1 m för en gångväg; där två möts används den större radien). Båda vägarna måste ha det på och ligga på samma våning. Korsningen räknas ut varje gång från vägarna själva, så flytta eller ändra den ena så följer den med; ritningsblad, PDF och DXF ritar den så som planen gör. Vägar från ett tidigare sparat projekt har den av och ritas exakt som förr: bocka i för att förena dem. Stödmurar och diken förenas aldrig. För närvarande gäller detta enbart planen: i 3D överlappar de två vägarnas kroppar fortfarande där de möts, och kantstenar, ränndalar och trottoarer följer ännu inte avrundningarna (steg J2 och J3 i planen).

CAD-linjeverk blir tomtelement: **Väg från linjer** (LR) och **Brytlinje från linjer** (BL) tar en linje eller polylinje som ritats eller tagits in via en DXF, följer varje linje på dess lager som möter den ände mot ände, och gör en väg längs den eller en brytlinje på terrängen. Vart och ett öppnar **Rita → Konvertera till…** på sitt mål med linjen vald ([Konvertera ritning till element](drafting.md#converting-drafting-to-elements)), där du ser kedjan innan konverteringen; där finns också tomtens övriga mål: en **Terräng** genom höjdkurvor, en **Plattform** på en sluten kontur, en **Gångväg**. När linjerna bär på höjder (en DXF:s 3D-linjer) ger de vägens profil eller brytlinjens nivåer. Sådana linjer behålls med sina höjder och kan visas i 3D (kategorin *linjeverk*).

I 3D döljer **Synlighet / Grafik** en vys gångvägar, vägar, kantstenar och beläggningar med kategorin **Topografi**, och axelnäten döljs med sin post i Synlighet / Grafik också; i planer, objektstilar och sparade grafikuppsättningar följer de tomtelementen numera kategorin Topografi också.

Plattformar och markbeläggningar har egna kategorier. **Plattformar och diken** är en del av **Topografi**: att dölja Topografi döljer dem fortfarande, och tills du ger den egna linjer, färger eller halvton ritas den som Topografi gör; dold ensam döljer den plattformarna (och dikena) med sina etiketter och lämnar terrängen kvar. **Markbeläggningar** står bredvid Topografi, som förr: att dölja Topografi lämnar dem kvar. Var och en visas eller döljs, görs halvton eller färgad i varje vy, eller för varje vy av en vystil genom dess grafikuppsättning, och tar sina pennor i **Objektstilar**. Etiketterna är **Markhöjder**, under **Annoteringar**: en plattforms namn och nivå, en markbeläggnings nivå, dess lutning (pilen och procenttalet) och dess hörns nivåer. Dölj Markhöjder så försvinner etiketterna medan plattformarna och markbeläggningarna stannar kvar; dölj en plattform eller en markbeläggning (genom dess kategori, dess klass eller **Dölj i vy**) så försvinner dess etikett med den. Terrängens kurvetiketter och höjdpunkter tillhör terrängen, som förr.

## Plattformar och fastigheten

**Tomt → Plattform** (<kbd>PD</kbd>) jämnar ut marken innanför en kontur på en höjd, genom att schakta och fylla terrängen; **Tomt → Fastighet** (<kbd>PC</kbd>) ritar tomtgränsen, punktstreckad med sin area. Båda ritar sin kontur med samma fält som ett bjälklag: en **Polygon** vars kanter kan vara bågar (<kbd>Space</kbd>), en **Rektangel** eller en **Cirkel**. När de är markerade har deras hörn och kanter grepp (en fastighets på sin terräng), och högerklick erbjuder **Gör till båge**, **Gör till rak**, **Avrunda hörn…** och **Fasa hörn…**, vart och ett ett ångringssteg. Plattformen jämnar ut marken längs sina verkliga bågar; fastighetens area och omkrets mäts på dem, och koordinatförteckningen listar dess hörn.

**Ändra → Dela element** skär en plattform i två delar längs en linje av två punkter (varje del utjämnad på samma höjd, dess hål i den del de ligger i, ett hål som linjen korsar nekas), och **Ändra → Trimma/Förläng element** trimmar en plattform eller fastigheten mot en rak gräns, och behåller den sida du klickar på. En terräng behåller en fastighet: den trimmas, inte delas.

**Markera en plattform.** En plattform ligger över sin terräng: ett klick innanför dess kontur, i en plan, en tomtplan eller 3D-vyn, markerar plattformen, och ett klick på marken någon annanstans markerar terrängen. För att ta terrängen under en plattform trycker du på <kbd>Tab</kbd> med pekaren över den (statusraden säger *2 av 2: Inmätning*) och klickar, eller väljer terrängen i projektutforskaren. Markerad ritas plattformens kontur i markeringens färg, i 3D också. Ett verktyg som arbetar på terrängen tar fortfarande terrängen under en plattform, och det som placeras på marken står på marken där.

**En plattforms etikett.** Varje plattform skriver sitt namn och sin nivå i sin mitt i planer och tomtplaner (*Plattform 1 +0.75*). **Dölj dess etikett i planer** i dess egenskaper tar bort den för den plattformen; **Synlighet / Grafik → Annoteringar → Markhöjder** döljer varenda en i en vy.

**En plattforms schakt och fyllning.** En plattforms egenskaper visar dess egen **Schakt**, **Fyllning** och **Netto schakt − fyllning**: den mark den tar bort ovanför sin nivå och den fyllning den tillför under den, innanför sin kontur och över sina slänter, mellan sin nivå och terrängen som den var före den. De räknas om vid varje ändring (en ny höjd, lutning eller kontur) och är samma tal som terrängens som angetts för den; de är dess mängder också (*Lapin_EarthworkQuantities*: *CutVolume*, *FillVolume*, *NetVolume*), så en förteckning över plattformar listar dem och IFC-filen skriver dem på plattformen.

![En plattform markerad över sin terräng i 3D, med dess kontur upplyst](shots/site-platform-3d.webp)

![Plattformens egenskaper: dess höjd, dess slänter och dess egen schakt, fyllning och netto](shots/site-platform-earthwork.webp)

### Fastighetsgränser och byggnadsgränser (indrag)

Fastigheten är **fastighetsgränsen**, och den ritas i **varje plan**: planerna för varje våning, inte bara terrängens, samt tomtplanerna. Dess **indragsgränser** (setbacks) ritas utifrån den: markera terrängen, och under **Fastighet** i dess egenskaper skriver du in ett avstånd för **Fram**, **Sida** och **Bak**, och ger sedan varje kant av fastigheten dess roll (eller väljer framkanten och **tilldelar roller**: kanten mitt emot blir bak, de övriga sidorna). En kant kan ha ett **eget** avstånd över sin rolls (0: inget, och dess grannars indragsgränser löper ut till fastighetens kant) och en egen **etikett** i stället för rollens namn. Varje indragsgräns är fastighetens kant flyttad inåt med sitt avstånd, där linjerna möts där de korsas (en bågkants löper längs en koncentrisk båge); den räknas om så snart fastigheten eller ett avstånd ändras, så den följer alltid med. **Avståndsetiketter** skriver varje linjes namn och avstånd längs den (”Främre indrag 5.00 m”); egenskaperna anger också den area som lämnas innanför indragsgränserna. Varje ändring är ett ångringssteg.

Båda är egna kategorier i **Synlighet / Grafik**: **Fastighetsgränser** och **Indragsgränser**, visade eller dolda, halvton eller färgade i varje vy, eller för varje vy av en vystil genom dess grafikuppsättning; deras penna, färg och linjetyp ställs in i **Objektstilar** (projektion). Att dölja **Topografi** lämnar dem kvar. Deras linjer tar snäpp (ändpunkt, mittpunkt, närmaste, skärningspunkter) som vilken ritad linje som helst, så ett mått mäter från en vägg till en indragsgräns eller till fastighetsgränsen. Ett klick på en markerar terrängen.

![Första våningens plan: fastigheten punktstreckad, indragsgränserna streckade med sina avstånd, huset innanför dem](shots/site-setbacks-plan.webp)

![Terrängens indrag: främre, sido- och bakre avstånd, varje kants roll, dess eget avstånd och etikett](shots/site-setbacks-inspector.webp)

**Slänter runt en plattform.** En plattforms egenskaper tar en **Schaktslänt** och en **Fyllningsslänt** som 1 : N (horisontell över vertikal; 0, standardvärdet, håller dess sidor lodräta). Med en slänt breddas schakten uppåt och fyllningen breder ut sig nedåt i den lutningen tills de möter marken, så plattformen löper ut i terrängen i stället för att stå i en lodrät grop eller på en lodrät bank; dess schakt och fyllning mäts på de sluttande volymerna. Slänterna når så högt och så lågt som marken runt plattformen gör, inte hela terrängens. En slänt som skulle löpa så långt ut att den korsar sig själv (en lång slänt runt en smal inbuktning i konturen) nekas: plattformen jämnas inte ut, ingenting mäts för den, och terrängen anger varför; ge den en brantare slänt (ett mindre N) eller en enklare kontur. En plattform med hål behåller lodräta sidor. En kontur som korsar sig själv, en plattforms, en fastighets, en terränggräns, ett delområdes eller en planteringszons, nekas. **Konvertera slänter till markmodellering** i en plattforms egenskaper (när den har en schakt- eller fyllningsslänt) förvandlar dess slänter till en **Slänta mot mark**-markmodellering från dess kontur, utåt, i samma 1 : N, utskuren exakt mot marken och hållen levande när plattformen ändras (se *Markmodellering mellan kanter och slänter*); själva plattformen skärs då lodrätt, och den nya markmodelleringen markeras. Ett ångringssteg ångrar det. En plattform som inte konverterats behåller sina slänter som de var.

## Tunnelportaler och brostöd

![Konfiguratorn på sin förinställning med skeva vingar, motorns förhandsvisning bredvid dess tal](shots/portal-configurator.webp)

**Portal eller brostöd…** (<kbd>PO</kbd>, i gruppen **Landskap**) lägger ut en frontmur tvärs över en väg med en vinge i varje ände, som en enda stödmur vars hörn, lutningar och mängder är stödmurens egna. Välj en förinställning: **Raka vingar** (en tunnelportal, med vingarna i linje med frontmuren), **U-vingar** (längs vägen), **Utskjutande vingar** (i vinkel mot vägen), **Skeva vingar** (där fronten vrider sig från frontmurens lutning till bankens slänt) eller **Brostöd med vingar** (ett brostöd, med banken hållen mellan dess vingar). Ställ sedan in dess tal per grupp: frontmurens längd, krön och grundläggningsnivå; vingarnas längd, deras vinkel mot vägen och krönet vid deras fria ände; sektionen (kröntjocklek, fram- och baklutning n:1, grundsula, tå, häl); skevheten; den fria änden; resultatet. Förhandsvisningen bredvid dem är motorns (plan, en sektion tvärs över vänstra vingen, 3D), byggd av samma kod som elementet.

En stödmurs grundsula ställs in tvärs över murens egen axel: **Tå** sträcker sig framför murlivet (lågmarkens sida) och **Häl** bakom det (högmarkens sida), båda från murlivets fot, med **Grundsulans tjocklek** och **Nedgrävning** (eller **Grundläggningsnivå**) för dess djup. I murens **Segment** kan varje segment (varje vinge, frontmuren) ha sin egen **Grundläggningsnivå**, **Grundsulans tjocklek**, **Tå** och **Häl**; tomt tar det murens, och det följer sin egen axel när segmentet vrids eller förlängs. Ett segments **Framlutning** och **Baklutning** får vara negativa (luta åt andra hållet), och **Parallell baksida** sätter dess baksida parallell med framsidan, för en jämn tjocklek.

**Formler.** Varje tal får vara en formel: skriv `= embankment + 0.5` (eller `{= embankment + 0.5}`) så visas värdet det ger bredvid det. En formel läser konfiguratorns övriga tal via deras nyckel (`crown`, `footingLevel`, `faceLength`, `wingLength`, `wingAngle`, `endCrown`, `embankment`, `slope`, `thickness`, `frontBatter`…, samt `height`, frontmurens krön över grundsulans undersida) och projektets egna parametrar via deras nyckel. Som standard är krönet vid den fria änden `{= embankment + 0.5}` och vingen så lång som bankens slänt når: `{= (crown - embankment) * slope}`, med slänten angiven som 1:m (1.5 för en 2:3-slänt). En formel som läser sig själv, eller ett namn som inte finns där, listas under talen och dess standardvärde står kvar.

**Vingarna.** Höger vinge speglar vänster om inte **Höger vinge speglar vänster** avmarkeras; då tar den högra sin egen längd, vinkel och krön. Vänster och höger ses från frontmuren tittande längs vingarna. Över varje hörn förblir krönet vågrätt, och vingens lutning börjar strax efter det. Med **Skeva vingar** vrider sig fronten från frontmurens lutning vid hörnet till **Lutning vid den fria änden** (som standard bankens, `1 / slope`), längs vingens sluttande sträcka eller, med **Vridning längs** *segment*, längs hela vingen. Den skeva ytan är exakt: en enda B-spline-yta i IFC (IfcAdvancedBrep) och STEP, med dess area och volym mätt på den sanna ytan.

**Vingarnas lutningar.** **Vingens framlutning n:1** och **Vingens baklutning n:1** är vingarnas egna, `{= frontBatter}` och `{= backBatter}` som standard, så en vinge kan luta medan frontmuren står lodrätt. **Parallell baksida på vinge** håller vingarnas baksida parallell med deras framsida: samma tjocklek från krönet till grundsulan, så hela vingen lutar med sin framsida. En lutning får vara negativ: framsidan (eller baksidan) lutar då åt andra hållet, så att en vinge lutar inåt eller utåt; en baksida som lutar inåt behåller minst 5 cm av murlivet vid foten.

**Den fria änden** är **rak** (lodrät, vinkelrät mot vingen), **lutande** (lutande med banken, med **Ändlutning n:1**, där grundsulan når förbi dess fot) eller **parallell** (vriden kring lodlinjen så den löper längs vägen; **Ände vriden med** ger en annan vinkel, upp till 60°). En U-vinge är redan parallell med vägen, så dess ände förblir rak.

**Placera den.** **Placera…** ber om två punkter: frontmurens mitt på vägens axel, sedan en punkt i den riktning vingarna går. **På en väg…** ber om en väg eller en gångväg: portalen står tvärs över den där du klickar, med vingarna längs dess sträckning. **Rita banan** tar en polylinje du ritar i stället för talens upplägg: dess första och sista segment är vingarna, resten frontmuren. Under **Sektion** kan en profil du ritat och sparat ([Profiler](profiles.md)) vara murlivets sektion i stället för den kodade: den sträcks vid varje sektion mellan grundsulans ovankant och krönet, med bibehållen bredd.

![En tunnelportal med raka vingar, där deras krön faller mot de fria ändarna](shots/portal-3d.webp)

**Redigera.** Markerad visar muren **Portalkonfigurator…** i sina egenskaper: den öppnas på murens förinställning och tal (formler så som du skrev dem), och **Verkställ** bygger om samma element på plats, ett ångringssteg, med dess GlobalId:n bevarade.

**IFC och mängder.** **IFC** *sammansättning* (standardvärdet) skriver portalen som en IfcElementAssembly (en tunnelportal user-defined; ett brostöd ABUTMENT, i IFC 4.3 placerat i en IfcBridgePart ABUTMENT under projektets IfcBridge) över en IfcWall RETAININGWALL per vinge och frontmuren, så att varje del måttsätts, formsätts och armeras för sig. En vinge möter frontmuren i en fog vinkelrät mot den, strax efter där dess lutning börjar. *vägg* skriver den som en enda IfcWall RETAININGWALL. Varje del har sina egna mängder (betong, formsättning på framsida, baksida, ändar och grundsula, dess krön), där två delar möts finns ingen formsättning, och murens egna lägger till **Betong, frontmur**, **Betong, vingar**, **Formsättning, frontmur** och **Formsättning, vingar** för förteckningarna.

![Ett brostöd med skeva vingar](shots/abutment-3d.webp)

![En sektion tvärs över en skev vinge: dess framsida lutande på sin grundsula](shots/portal-section.webp)

## Tunnelinklädnad

![Konfiguratorn på sin hästskoförinställning, motorns förhandsvisning bredvid dess tal](shots/tunnel-configurator.webp)

**Tunnelinklädnad…** (<kbd>TU</kbd>, i gruppen **Landskap**) sveper en tunnels tvärsektion längs en axel. Välj en förinställning: **Hästsko (NATM)** (en sprängd/utgrävd tunnel: hjäss-, sido-, hörn- och bottenbågar, alla i tangent, med ett yttre skal av sprutbetong), **Cirkulär (TBM-ring)** (en borrad tunnels ring med en tjocklek), **Betongtunnel (box)** (vouter under sitt tak) eller **Valv på väggar** (ett valv på lodräta väggar över ett plant golv). Ställ sedan in dess tal per grupp: sektionen (fri bredd, fri höjd över vägen, radierna, bottenvalvet under vägen), inklädnaden (dess tjocklek i hjässan, vid väggarna och i botten, samt det yttre skalet; 0 utelämnar det), blocken (ett gjutblocks längd, eller en rings bredd) och resultatet. Varje tal får vara en formel, som i portalkonfiguratorn: vägg- och bottentjocklekarna är `{= thickness}` som standard. Under **Sektion** kan en profil du ritat och sparat ([Profiler](profiles.md)) vara sektionen i stället: dess utsida och den fria öppningen inuti den, med öppningens golv under vägen enligt **Botten under vägen**. Förhandsvisningen är motorns (plan, sektion, 3D), byggd av samma kod som inklädnaden.

**Placera den.** **På en axel…** ber om en väg, en gångväg, en stödmur, ett spår eller en ritad linje: klicka där inklädnaden börjar och sedan där den slutar. Inklädnaden tar den axeln mellan de två sektionerna, med dess kurvor och klotoider, och dess röda linje (en projekterad som den är; en som följer marken anpassad till punkter), och behåller dess längdmätning. **Rita axeln…** tar en polylinje du ritar i stället; runda av dess hörn i korridorkonfiguratorn (**Konfigurator…** i dess egenskaper: radier och klotoider i varje brytpunkt, den röda linjens PVI:er, sektionerna, tvärsektionerna vid sektioner), som för en väg. Den röda linjen är vägens nivå på axeln; sektionen förblir lodrät och vinkelrät mot axeln i plan (ingen skevning/överhöjning: vägens tvärfall inuti den är dess eget).

**Länkad till sin axel.** En inklädnad placerad **På en axel…** följer det elementet: flytta vägens punkter, runda av dess hörn eller ändra dess röda linje, så byggs inklädnaden om längs den i samma ångringssteg, där varje block och ring behåller sitt GlobalId. Dess egenskaper anger det på raden **Axel** (**följer den**). När vägen blir kortare än inklädnadens sektioner stannar inklädnaden vid dess ände och en anteckning under raden talar om det; den löper ut till sina sektioner igen när vägen växer tillbaka. **Ta bort länk** behåller axeln som den är nu, en kopia som inte längre följer: vägen kan ändras utan den. **Länka igen** följer samma element mellan samma sektioner; **Länka till en axel…** väljer en annan (klicka där inklädnaden börjar och sedan där den slutar). En inklädnad vars väg tas bort stannar där den var, olänkad, med en anteckning; det gör även en vars egen axel du redigerar (dess röda linje i korridorkonfiguratorn, dess punkter dragna). Att ändra dess sektion, block eller ändar behåller länken. Inklädnader gjorda innan inklädnader kunde följa förblir de kopior de var.

![Vägen böjd på nytt, inklädnaden följer den mellan samma sektioner](shots/tunnel-linked-plan.webp)

![Inklädnadens egenskaper: dess axel följer vägen, med Ta bort länk och Länka till en axel…](shots/tunnel-linked-properties.webp)

![En hästskoinlädnad runt en kurva, i sina gjutblock, med en portal vid mynningen](shots/tunnel-3d.webp)

**Block och ringar.** Inklädnaden kapas i gjutblock (12,5 m som standard) från sin start, eller i ringar för en TBM, där den sista är det som blir över. Vart och ett är en egen del, med sitt eget GlobalId, som behålls när du ändrar inklädnadens tal (fler block lägger till nya efteråt). I plan ritas inklädnadens utsida och dess fria öppning dolda, dess axel som en centrumlinje, dess ändar och fogar tvärs över den, dess längdmätning längs den.

**Portaler.** I inklädnadens egenskaper ställer **Portal** **Vid starten** eller **Vid änden** en portal (portalkonfiguratorns utskjutande förinställning) tvärs över axeln vid den änden: dess frontmur bredare än inklädnaden och dess krön en meter över den, med vingarna ut från tunneln. Inklädnaden passerar genom frontmuren: muren skärs av inklädnadens utsida bakom änden och av dess fria öppning framför, och följer inklädnaden när den ändras. **Ände snedställd med** och **Start snedställd med** vrider en ändes plan kring lodlinjen (portalen som görs vrids då med den); en snedställd ände kräver en rak axel med konstant lutning vid den änden.

![En sektion tvärs över inklädnaden vid en sektion: inklädnaden och dess sprutbetongskal](shots/tunnel-section.webp)

**Sektioner.** En sektion tvärs över inklädnaden (från korridorkonfiguratorn, eller ritad) visar dess skikt med sina material; en sektion som följer inklädnadens axel är dess längdsektion, med hjässan och botten längs den.

![Längdsektionen längs inklädnadens axel](shots/tunnel-long-section.webp)

**Exakt geometri, IFC och mängder.** Längs en rak linje med konstant lutning är varje yta ett plan, en cylinder eller en regelyta; över en vertikalkurva en translations-B-splineyta (parabeln exakt); runt en cirkelbåge i plan nivå en rotationsyta (torusar, koner). En klotoid, eller en båge i lutning, skinnas genom sektioner så tätt att den håller sig inom kordaregeln (1 mm). Med **Exakta ytor** ibockad ([Import och export](import-export.md)) skriver IFC-exporten varje block, och STEP-exporten gör det alltid, som en IfcAdvancedBrep på dessa ytor. **IFC** *sammansättning* (standardvärdet) skriver inklädnaden som en IfcElementAssembly (user-defined, ”Tunnel lining”) över en IfcBuildingElementProxy per block eller ring (”Lining block”, ”Lining ring”) och per del av det yttre skalet; IFC 4.3 har inget element för tunnelinklädnad, och en vägg eller ett bjälklag skulle påstå att valvet och botten är vad de inte är. *kropp* skriver en enda proxy. Varje block har sina mängder: betong, innersidans formsättning, utsidan, ändarnas formsättning och **Formsättning** (med utsidan när **Utsidan formsatt**, standard för boxen och valvet); inklädnaden lägger till sektionens area, den fria öppningen och det yttre skalets volym.

## Terrängen: gräns, slänter och markmodellering

![En inmätning beskuren till en L-formad gräns, en lutningstagg, ett grusdelområde och schakt-/fyllningsrutnätet över ett upphöjt penseldrag](shots/terrain-tools-plan.webp)

**Gräns.** En terräng från en inmätning täcker sina punkters yttre kontur (deras konvexa hölje). **Terränggräns** (i gruppen **Terräng**) ritar den kontur marken verkligen har, en polygon vars kanter kan vara bågar (<kbd>Space</kbd>), en rektangel eller en cirkel, som en plattform: marken utanför den försvinner, inklusive konkava hörn, och dess höjdkurvor, solid, sektioner och mängder följer med. Dess hörn har grepp. Dess hörn rundas av eller fasas på själva konturen, utan att någon fastighet behövs: klicka på ett hörn och välj **Avrunda** eller **Fasa** i kantpaletten (eller högerklicka på det), och skriv in radien eller avståndet; en terräng som även har en fastighet håller de två åtskilda, så att varje hörn rundar sin egen kontur (den som redigeras ritas över i sin egen färg). På en terräng vars kontur är dess punkter blir de nya hörnen punkter på markens höjd där, och det bortskurna hörnet försvinner, i ett ångringssteg. I terrängens egenskaper säger **Gräns** **beskuren** eller **konvext hölje**; **från fastighet** tar fastighetens kontur som gräns, och **ta bort** går tillbaka till höljet.

**En terräng på en kontur.** **Terräng på kontur** (<kbd>TO</kbd>, i gruppen **Terräng**) skapar terrängen direkt utifrån den kontur den har, utan någon rektangel att beskära efteråt: en polygon vars kanter kan vara bågar (<kbd>Space</kbd>), en rektangel, en cirkel eller, från samma fält, insidan av väggar, en sluten ritad form eller ett rum. Fältets sista val anger hur högt: **På en höjd** frågar efter markens höjd (±0.00 = 0), **På marken** lägger varje brytpunkt på terrängen under den. **Terräng på vald kontur** tar konturen av det du klickar på: ett rum, en fastighet eller ett område från en GIS-fil (med de höjder den tog med sig), en terrängs fastighet, en plattform (på dess nivå) eller en sluten ritad form (genom **Konvertera till… → Terräng inuti**, som konverterar många på en gång). Varje brytpunkt på konturen, även punkterna längs en båge, är en punkt i terrängen, och marken slutar exakt på konturen; insidan får punkter i ett rutnät så att penseln och greppen har något att arbeta på. Konturens hörn (en cirkels fyra kvadrantpunkter) har grepp; punkterna längs en båge har inga och följer sina hörn: ändra ett hörns höjd så löper bågen mellan det och nästa hörn jämnt från den ena till den andra, i samma ångringssteg. En punkt på en båge som fått en egen höjd (med **alla konturpunkter** på) behåller den, och bågen löper genom den. Dess hörns grepp i plan flyttar konturen, och dess punkter följer med: ett draget hörn behåller sin höjd, ett tillagt hörn tar markens höjd där.

![En terräng ritad på en kontur med en båge, grepp på dess hörn i 3D](shots/terrain-outline-3d.webp)

En terräng beskuren av en **Terränggräns** behåller sin konturs höjder så som marken ger dem; **kontur som punkter** bredvid dess **Gräns** gör varje brytpunkt på konturen till en egen punkt, på markens höjd där, så att den får ett grepp och en höjd att skriva in. Marken flyttar sig inte (endast på en terräng som bearbetats med penseln, vars drag nu verkar på dessa punkter också, kan den flytta sig lite längs konturen, och ett meddelande talar om det). Gamla projekt förblir som de är tills du ber om det.

**Dela och slå samman.** **Dela terräng** skär en terräng i två delar längs en linje av två punkter dragen tvärs över den. Den större halvan förblir terrängen (den behåller sin identitet, sitt GlobalId i IFC); den andra blir en ny terräng bredvid den. Plattformar, diken och gångvägar följer med den halva de ligger i (efter sin konturs mitt, en gångväg efter sin mittpunkt), liksom höjdpunkter, lutningstaggar och delområden, så att inget på marken går förlorat. **Slå samman terränger** förenar de markerade terrängerna i den först markerade: deras punkter, brytlinjer, penseldrag, höjdpunkter, taggar, delområden, plattformar, diken och gångvägar kommer alla över, och deras höjder stannar där de är även när terrängerna lästs in från olika höjdsystem (datum). Varje halva av en delning behåller gränsen på sin sida, och en sammanslagning förenar terrängernas gränser till en (en terräng utan någon räknas som sina punkters kontur): två halvor som slås samman igen får den kontur de skars utifrån, terränger som överlappar får konturen runt båda. När deras gränser inte bildar en enda kontur (de ligger åtskilda, eller lämnar ett gap mellan sig) täcker den sammanslagna terrängen alla sina punkter och ett meddelande talar om det; rita dess gräns igen för att beskära den. En terräng behåller en fastighet: den sammanslagna terrängen tar den fastighet som finns, och när flera av dem har en behåller den den förstas och ett meddelande talar om det. Vart och ett är ett ångringssteg.

**Lutningstaggar och kurvetiketter.** **Lutningstagg** skriver fallet mellan två punkter du klickar på terrängen, i procent och som 1 : N (5.0 %, 1:20.0), med en pil nedför backen. Varje huvudkurva bär sin nivå i sin mitt, längs linjen, på en ren bakgrund så att linjen stannar under texten. I terrängens egenskaper räknar **Lutningstaggar** dem och **rensa** tar bort alla.

**Höjdkurvor vid jämna höjder över havet.** En vy som skriver höjder över havet (**Nivåer**: absolut, i vyns egenskaper eller för hela projektet i **Hantera → Plats → Nivåer**, se [Nivåer och planer](levels.md)) ritar höjdkurvorna där höjden över havet är jämn (650.50, 651.00…), inte vid jämna modellhöjder, så att en tomt inmätt på 650.37 inte märks 650.37, 650.87… Deras etiketter, plattformarnas, höjdpunkternas och vattengångarnas (inverts) läser höjder över havet. En inmätning tagen in i ett projekt vars höjd över havet fortfarande är 0 (en terräng från punkter, en DXF eller en LandXML-fil) gör terrängens nollplan till projektets höjd över havet, i samma ångringssteg, och talar om det. När en terrängs nollplan skiljer sig från projektets höjd över havet listar **Hantera → Plats → Nivåer** det, med **Använd terrängens nollplan som projektets höjd över havet**. Höjdpunkter kan ange sina egna utöver vyns: **Skriven som** bredvid **Höjdpunkter** i terrängens egenskaper (som vyns, relativ, absolut eller båda). Teckenförklaringen för **Analys → höjder** skriver sina bands nivåer så som vyn framför skriver nivåer.

![En absolut tomtplan: höjdkurvor vid jämna höjder över havet](shots/level-datum-site.webp)

**Schakt och fyllning.** Penseln (**Höj**, **Sänk**, **Plana ut**, **Jämna ut**) formar marken, och dess schakt och fyllning mäts mot marken så som den mättes in: terrängens mängder **Schakt** och **Fyllning** (*CutVolume*, *FillVolume*) räknar penselns markmodellering tillsammans med dess plattformar, diken och gångvägar, och **Markmodellering schakt** och **Markmodellering fyllning** (*SculptCut*, *SculptFill*) ger penselns del ensam. Terrängens **Mängder** i dess egenskaper visar dess **Schakt** och **Fyllning** bredvid **Netto schakt − fyllning**, sedan varje plattforms egen schakt och fyllning under dess namn (*Lapin_EarthworkQuantities*), så som IFC-filen har dem. **Schakt-/fyllningsrutnät** i dess egenskaper (2, 5 eller 10 m; **av** som standard) skriver skillnaden i varje rutnätspunkt i plan, blått där marken höjts (+0.45), rött där den schaktats (−0.30), grått där den är som den var. Ett rutnät som är för fint för terrängen (fler än 2500 värden) skrivs med ett grövre steg, en hel multipel av det begärda, och höjdkurvor som skulle bli fler än 2000 linjer över terrängens höjd ritas med ett grövre intervall; terrängen talar om det i båda fallen. Analyskartorna, höjdpunkterna, lutningstaggarna och schakt-/fyllningsrutnätet läser marken så som den projekterats, så som 3D-terrängen har den: en plattform plan på sin nivå med sina slänter runt sig, ett dikes ränna med sin botten på sin projekterade profil. **Justerad region → ögonblicksbild befintlig** tar marken så som den är nu som befintlig mark, så att nästa drag mäts därifrån; **återställ till inmätning** går tillbaka till inmätningen.

![Terrängens egenskaper: dess punkter, gräns, lutningstaggar, delområden, schakt-/fyllningsrutnät och justerad region](shots/terrain-properties.webp)

**Redigera punkter i 3D.** **redigera i 3D** bredvid terrängens **Punkter** sätter ett grepp på varje inmätningspunkt i 3D-vyn: dra det uppåt eller nedåt, eller skriv in avståndet, så flyttas punkten så mycket, ett ångringssteg vardera. En punkt som gränsen skar bort får inget grepp. En stor inmätning (en LandXML-yta med tusentals punkter) visar grepp på de 400 punkter som ligger närmast 3D-vyns mitt; flytta vyn för att nå de övriga. **klar med 3D-redigering** tar bort greppen.

**En inskriven höjd.** Under redigering väljer ett klick på en punkts grepp (utan att dra det) punkten, som ritas fylld; klicka på fler för att välja flera, igen för att släppa en. Under **Punkter** visar terrängens egenskaper hur många som är **valda** och ett fält för deras höjd (absolut, ±0.00 = 0; den nuvarande när de delar den): skriv in den så sätter **ange höjd** (eller <kbd>Enter</kbd>) varje vald punkt på den höjden, ett ångringssteg. **välj konturens** väljer konturens hörn på en gång, för att ställa in en hel ytterkant (varje punkt på den med **alla konturpunkter** på, vilket också sätter grepp på varje punkt längs bågarna); **släpp** väljer ingen. I plan har samma punkter grepp också under redigering: ett högerklick på en erbjuder **Ange höjd…** (för de punkter som valts tillsammans med den, om den är en av dem) och **Välj punkt**; ett hörn på konturen som står på en punkt erbjuder dem bredvid sina egna hörnkommandon.

**Höjder på skärmen.** En vald punkt skriver sin höjd bredvid sitt grepp, i plan och i 3D. I plan öppnar ett klick på en punkts grepp (eller på ett hörn av en terräng vars kontur är dess punkter, oavsett om redigering pågår eller ej) kantpaletten med punktens höjd skriven i början, och **Höjd** skriver in en ny i rutan bredvid markören, mätt **relativt ±0.00** eller **som höjd över havet**, vilket du nu väljer där. Vad utläsningen skriver är ditt val, i **Inställningar → Ritning → Höjder vid punkter**: **Relativt ±0.00**, **Höjd över havet (absolut)** (±0.00 knutet till havet i **Hantera → Plats → Nivåer**, se [Nivåer och planer](levels.md)), eller **Båda**, `+1.25 (+651.25)`.

![En terrängpunkt klickad i plan: kantpaletten skriver dess höjd, relativt och absolut, och erbjuder Höjd](shots/terrain-point-elevation.webp)

![Terrängens egenskaper med två valda punkter och deras höjd inskriven](shots/terrain-picked-properties.webp)

![Bågens två hörn på sin nya höjd, med bågen som följer dem](shots/terrain-outline-raised.webp)

**En kontrollbur.** På en tät inmätning går det långsamt att flytta punkter en i taget. Några punkter kan göras till **kontroller** som formar resten, som en lågpoly-bur: under **Kontrollbur** tar **var** *10* **m** den punkt som ligger närmast varje nod i ett 10 m-rutnät (dess hörn också), **längs gränsen** tar punkterna på terrängens kontur, och **rensa** tar bort alla. Under redigering i 3D väljer **Grepp på** vad som får grepp: **alla punkter** (som förr), **endast kontroller**, eller **välj kontroller**, där varje punkt visas och kontrollerna är fyllda; klicka på en punkts grepp för att göra den till en kontroll, eller till en fri punkt igen. Med **endast kontroller** drar du en kontroll uppåt eller nedåt (eller skriver in avståndet): den hamnar exakt där, och de fria punkterna runt den följer med mjukt, med en andel av dess förflyttning som avtar med avståndet och går ner till noll vid övriga kontroller, som stannar där de är. De fria punkterna behåller sin egen form (knölar, slänter) och flyttas med den, och att dra kontrollen tillbaka lägger tillbaka varje punkt; hela förflyttningen är ett ångringssteg. En punkt som flyttas för sig (med **alla punkter**) behåller sin egen förflyttning. En terräng utan kontroller fungerar som förr. Att dela en terräng lämnar varje halva de kontroller som ligger inuti den; sammanslagning samlar ihop dem.

**Delområden.** **Delområde** (i gruppen **Markarbeten**) ritar ett område på terrängen med ett eget material (grus som standard): en innergård, en gräsmatta, en grusbädd. Marken behåller sina nivåer; området bär sitt material i 3D, som ett tunt skinn som följer terrängens egna trianglar, inklusive brytlinjer, och ritas upp med kontur i plan. Vart och ett ger sin planarea till förteckningar (*Lapin_SubregionQuantities*). **Delområden** i terrängens egenskaper räknar och listar dem, **rensa** tar bort dem, och **till markbeläggning** bredvid ett gör det till en markbeläggning (nedan).

![Ett grusdelområde på terrängen i 3D](shots/terrain-subregion-3d.webp)

## Terränglinjer och höjdkurvor

En **terränglinje** (feature line) är en polylinje i rymden som hör till en terräng: en kantsten, ett dike, en ås, ett svackdike, foten av en slänt. Den har hörn (raka eller bågar), och varje hörn har en höjd. Terrängen byggs så att den passerar **exakt** genom den: ytan trianguleras längs linjen, så en schakt, en bank eller ett veck syns exakt där du ritade den, och de inmätningspunkter som ligger inom dess **tolerans** från linjen (5 cm som standard) utelämnas ur ytan, så att en inmätningspunkt aldrig förstör den. Terränglinjer finns i gruppen **Markmodellering** på fliken **Tomt**.

**Rita en terränglinje.** **Terränglinje** (<kbd>FL</kbd>) tar klick längs linjen, som konturverktygen gör: **Bågar** (eller <kbd>Space</kbd>) gör nästa kanter till bågar som fortsätter i tangent med föregående kant, **Sluten linje** sluter den tillbaka till sitt första hörn, <kbd>Enter</kbd> (eller ett andra klick på sista hörnet) avslutar. Fältet väljer hur dess hörn tar sina höjder:

- **På höjder**: efter sista klicket frågar en dialog efter hörnens höjder i ordning, skilda åt av `;` (`0.30; ; ; 1.80`), i projektets nivåenhet med ±0.00 = 0. Ett hörn som lämnas tomt tar markens höjd där.
- **På marken**: varje hörn läggs på marken hos terrängen under det, och linjen fortsätter att följa den.

Linjen läggs på terrängen under sina hörn. Ett hörn utan egen höjd och utan terräng under sig nekas, med ett meddelande som namnger det: ingenting läggs på noll i tysthet.

![En terränglinje ritad med en båge, dess hörns höjder inskrivna, med terrängen som passerar genom den](shots/feature-line-3d.webp)

I plan har en terränglinje sin egen linjestil (streck-punkt-punkt, i en rostbrun färg), så att den framträder mot terrängens höjdkurvor, som böjer sig runt den.

![Planen med en terränglinje och höjdkurvorna böjda runt den](shots/feature-line-plan.webp)

**Redigera den i plan.** Markera den för dess grepp: dra ett hörn för att flytta det (<kbd>Ctrl</kbd>/<kbd>⌘</kbd>-klick tar bort det); dra romben i mitten av ett segment, eller <kbd>Ctrl</kbd>/<kbd>⌘</kbd>-klicka på den, för att lägga ett hörn där (linjen behåller sin form: det nya hörnet tar linjens höjd på den platsen); dra det runda greppet i mitten av en båge för att böja den. Ett högerklick erbjuder **Gör till båge** och **Gör till rak** på ett segment, samt **Ange höjd…** och **På marken** på ett hörn. Varje redigering är ett ångringssteg.

**Redigera den i 3D.** Varje hörn har ett höjdgrepp: dra det uppåt eller nedåt (eller skriv in avståndet), eller klicka på det utan att dra och skriv in hörnets höjd (absolut, ±0.00 = 0).

**Höjder och lutningar.** En terränglinjes egenskaper listar dess hörn med deras höjder. En höjd som hörnet har för sig självt visas som vanligt; en som hämtats från marken eller från en lutning är grå. Skriv in en höjd i ett fält för att ge hörnet en egen; **till marken** lägger hörnet tillbaka på marken. Mellan två hörn visas **lutningen**, och den tar en inskriven lutning: `2 %`, `1:50` eller `-1,5 %`; segmentets andra ände följer med. **En inskriven lutning behåller** anger vilken ände som stannar där den är: **dess start** (änden följer) eller **dess ände**. En lutning kan inte skrivas in på en höjdkurva (alla dess hörn ligger vågrätt) och inte heller på det slutande segmentet av en sluten linje. Egenskaperna rymmer också **Tolerans**, **På marken**, **Sluten linje** och **Kurvhöjd**.

![En terränglinjes egenskaper: dess terräng, tolerans och hörn med deras höjder och lutningar](shots/feature-line-properties.webp)

En terränglinje flyttas, roteras och speglas som vilket element som helst (en förflyttning i rymden höjer också dess egna höjder); *Lapin_FeatureLineQuantities* ger dess längd i plan, dess längd längs lutningen och dess lägsta och högsta höjd till förteckningar. Om två terränglinjer på en terräng korsar varandra på olika höjder håller den som ritades först där och den andra böjer sig efter den: planen markerar varje sådan korsning med ett rött kryss och båda höjderna (den som håller / den andras), egenskaperna för båda linjerna listar den under **Korsningar**, och terrängens geometridiagnostik namnger den också, samtidigt som den räknar de inmätningspunkter som utelämnats. **Dela en terräng** skickar varje terränglinje till den halva den ligger i; en linje tvärs över snittet skärs där, och varje del går till sin halva med sina hörns höjder (snittet vid linjens höjd där; dess bågar som lagda, i kordor). **Slå samman terränger** ger den sammanslagna terrängen alla deras linjer.

**En höjdkurva ritad på en höjd.** **Höjdkurva på höjd** (<kbd>CV</kbd>) ritar en terränglinje helt på en och samma höjd: skriv in höjden i dess fält (tomt: den efterfrågas när du avslutar), klicka på punkterna, <kbd>Enter</kbd>. Terrängen trianguleras längs den, så att höjdkurvan passerar exakt där du ritade den, och marken mellan denna kurva och dess grannar interpoleras på nytt. Den namnges *Kurva 1.50*; samma alternativ, **Bågar** och **Sluten linje**, finns i fältet. Att skriva in en höjd i egenskaperna för vilken terränglinje som helst gör den till en höjdkurva; att tömma den ger hörnen sina egna höjder tillbaka.

![Kurvan 1.50 ritad på nytt en meter västerut på norrsidan](shots/feature-line-contour.webp)

**Dra en höjdkurva.** **Dra höjdkurva** (<kbd>DG</kbd>) flyttar en höjdkurva på terrängen med musen: när markören kommer nära en (inom 2 m) tänds den; tryck på den, dra och släpp. Den del av kurvan som ligger inom **Räckvidden** från den punkt du tryckte på blir en kurv-terränglinje, flyttad av dragningen; förflyttningen avtar med avståndet från greppet (allt vid greppunkten, hälften vid halva räckvidden, inget vid räckvidden; en kurva du själv ritat får hörn längs sig så att den böjs mjukt), och de inmätningspunkter som ligger inom räckvidden följer den, så att grannkurvorna böjs mjukt och inget bortom räckvidden flyttas. Skriv in räckvidden i fältet med dess enhet (`9 m`); rena tal är i projektets längdenhet; tomt är det det större av 2 m och tre gånger dragningen. Den måste vara minst dubbla dragningen: en kortare räckvidd skulle vika marken över sig själv, och dragningen nekas. Medan knappen hålls nere förhandsvisas den dragna kurvan; <kbd>Esc</kbd> släpper dragningen. En höjdkurva du själv ritat med **Höjdkurva på höjd** flyttas som den är, som en enda linje. Ett ångringssteg.

![En höjdkurva upplyst under markören före dragningen](shots/feature-line-drag-before.webp)

![Höjdkurvan dragen: grannkurvorna följer med den och avtar med avståndet](shots/feature-line-drag-after.webp)

Två saker följer av hur en terräng behåller sina punkter. **Att ersätta en terrängs inmätningspunkter helt och hållet** (**Ersätt punkterna…**, eller *Ändra terräng* med nya punkter) släpper regeln att konturen är dess punkter, och de höjder som dess bågars brytpunkter hade för sig själva: de nya punkterna är terrängens punkter så som de kommer. Och **en bågbrytpunkt flyttad i plan genom API:et** (inte via konturens grepp) blir en vanlig punkt på terrängen med en egen höjd. Terränglinjer rörs inte av någondera: de stannar på terrängen och fortsätter att forma den.

**Höjdkurvor från ritade linjer.** Linjer, polylinjer, bågar och cirklar som du ritat, eller en DXF:s höjdkurvor, blir höjdkurvor på terrängen under dem genom **Rita → Konvertera till… → Höjdkurva**: var och en på den **Höjd** du skriver där, eller, lämnad tom, på den höjd som DXF-linjen tog med sig. En cirkel förblir rund (dess bågar, inte kordor). En linje vars höjder varierar längs den (en DXF:s 3D-polylinje) blir en terränglinje genom sina höjder. Hur som helst passerar marken exakt genom den, som genom en höjdkurva ritad med **Höjdkurva på höjd**.

## Markbeläggning

En **markbeläggning** (hardscape) är en hårdgjord yta med egen uppbyggnad: ett torg, en trottoar, en terrass, en parkeringsplats, en grusyta. Rita den med **Markbeläggning** (<kbd>HS</kbd>, i gruppen **Landskap** på fliken **Tomt**) på en kontur, som en plattform: klick (**Bågar** eller <kbd>Space</kbd> för krökta kanter), en rektangel eller en cirkel. Fältet väljer dess **typ**, om den är **Nedsänkt i terrängen** eller **Fristående**, och om den får en **Kantsten** runt om. Den börjar vågrät på markens höjd i sin mitt (på 0 utan terräng under sig); allt ändras efteråt i dess egenskaper, utan att rita om den.

![Ett torg med kantsten, nedsänkt i en sluttande inmätning, i 3D](shots/hardscape-plaza-3d.webp)

**Dess typ.** En markbeläggningstyp är en uppbyggnad av skikt uppifrån och ner, vart och ett ett material och en tjocklek, så som en bjälklagstyp är. Lapin kommer med några färdiga, märkta vägledande: **Betongplattor** (6 cm plattor, 4 cm sättsand, 20 cm krossat berg), **Asfalt**, **Grus**, **Gräsarmering** och **Naturstenshällar**; kontrollera dem mot din egen uppbyggnad. **Redigera typer…** i egenskaperna (eller typväljaren) öppnar **Markbeläggningstyper**: ändra en typs skikt, deras ordning och material, dess beläggningsslag (**Styv** eller **Flexibel**, vad IFC 4.3 kallar det), skapa en ny eller ta in en färdig. Varje markbeläggning av typen följer med när den sparas, och en redigerad typ är din egen, inte längre märkt vägledande.

![Dialogen Markbeläggningstyper med betongplattornas skikt](shots/hardscape-types.webp)

**Dess ovansida.** **Ovansida** i egenskaperna är ett av tre:

- **Plan och vågrät**: hela ovansidan på sin **Höjd** (±0.00 = 0).
- **Lutande plan**: ett plan som faller med en **Lutning** (`2 %`, `1:50`, `0.02`) mot en riktning (**Faller mot**, i grader från +x, moturs), där dess höjd håller sig vid dess origo. **Fallpil** (i gruppen **Landskap**) ställer in det genom att rita: klicka på den höga änden och sedan på den låga änden över markbeläggningen, och skriv in lutningen.
- **Efter sina hörn**: en höjd för varje hörn, inskriven i hörntabellen eller inställd med hörnens höjdgrepp i 3D. När hörnen ligger i samma plan är ovansidan det planet; när de inte gör det trianguleras ovansidan mellan dem, och egenskaperna talar om det.

En kant som är en båge tar sina två hörns höjder längs sin längd. Planen skriver dess nivå i dess mitt, eller en pil åt det håll den faller med sin lutning, eller dess hörns nivåer. Detta är annoteringarna **Markhöjder**: **Synlighet / Grafik** döljer dem i en vy (Annoteringar → Markhöjder) och lämnar markbeläggningen kvar, eller döljer markbeläggningen tillsammans med dem (kategorin **Markbeläggningar**).

![En markbeläggnings egenskaper: dess typ, uppbyggnad, ovansida, terräng och kantsten med dess kanter](shots/hardscape-properties.webp)

![En trottoar med 2 % fall i sektion: dess plattor, sättlager och bärlager, dess kantsten, marken som möter dess kant](shots/hardscape-sidewalk-section.webp)

**På terrängen eller fristående.** Nedsänkt i en terräng är en markbeläggnings ovankanter terrängens brytlinjer, så som terränglinjer är: marken möter dess kanter exakt, inmätningspunkterna under den utelämnas ur terrängen (terrängen talar om hur många), terrängen skärs av dess skikt och dess kantsten, och dess schakt mäts för den i *Lapin_EarthworkQuantities*. Ändra dess ovansida eller dess kontur så följer marken med. Terrängens höjdkurvor stannar vid dess kontur, och det gör även övriga terränglinjer, höjdkurvor ritade på en höjd och sektionslinjer över den: inuti den är marken dess ovansida, vad som än ritades där före den. **Fristående** i egenskaperna tar ut den ur terrängen (marken är inmätningen igen); **nedsänkt i terrängen** sätter tillbaka den. En fristående markbeläggning behöver ingen terräng alls: en trottoar runt en byggnad, en terrass på ett bjälklag. En kopia av en markbeläggning som var nedsänkt i en terräng skär samma terräng.

**Dess kantsten.** Bocka i **Kantsten** i dess egenskaper (eller i verktygets fält) för en kantsten längs dess kanter, utanför dess kontur. Den har en form (**Rak**, **Fasad**, **Rundad**, eller en egen profil ritad i **Hantera → Profiler** med användningen **Kantsten**: dess insida läggs på beläggningens kant, dess ovansida blir kantstenens höjd över beläggningen), dess höjd **Över beläggningen**, en **Bredd**, dess djup **Under beläggningen** och ett material. Tabellen **Kantstenskanter** slår på eller av den kant för kant och sänker den: skriv in en visning i **Sänkt till** (`0` vid en övergång) så går kantstenen ner till den höjden över beläggningen längs den kanten. Kantstenar möts gerade där två kanter har en och stannar tvärt där en kant inte har någon; på en lutande markbeläggning följer kantstenen ovansidan. Kantstenen är ett eget element (markera den för att nå dess markbeläggning); den följer med sin markbeläggning när denna tas bort.

![Torget i plan: dess beläggning skrafferad, dess nivå och dess kantsten](shots/hardscape-plaza-plan.webp)

**Ett delområde gjort till markbeläggning.** I en terrängs egenskaper gör **till markbeläggning** bredvid ett delområde det till en markbeläggning med samma kontur och area: en typ av delområdets material över plattornas sättlager och bärlager, dess hörn på marken där delområdet låg, nedsänkt i terrängen. Delområdet försvinner, i samma ångringssteg. Delområden du inte konverterar förblir vad de var.

![Ett grusdelområde konverterat till en markbeläggning](shots/hardscape-converted.webp)

**En gångväg av en markbeläggningstyp.** En gångväg eller en väg behåller sina egna slit- och bärlager, om du inte bockar i **Använd en markbeläggningstyp** i dess egenskaper: då byggs dess körbana av typens skikt, uppifrån och ner, i deras material (vart och ett skuret ur terrängen, dess area och volym i *Lapin_PavementLayerQuantities*), och dess IFC-beläggningsslag blir typens. Välj typen bredvid den, eller **Redigera typer…**: en redigerad typ ändrar varje gångväg och markbeläggning av den på en gång. Dess kantstenar, ränndalar och trottoarer förblir gångvägens egna. I plan skrafferas då dess körbana så som en markbeläggning av typen görs (dess översta skikts ytgrafik). Bocka ur den så byggs gångvägen av sina egna lager igen, exakt som förr, utan skraffering; en gångväg du aldrig bockat i förblir som den alltid har varit.

![En gångvägs egenskaper med Använd en markbeläggningstyp: plattornas uppbyggnad i stället för dess egna lager](shots/path-hardscape-type.webp)

**Hål.** En markbeläggning kan ha egna hål, som ett bjälklag kan: en trädgrop, en planteringsbädd, infattningen av en brunn. Högerklicka på den, välj **Redigera skiss**, rita en sluten slinga innanför dess kontur (en cirkel, en rektangel eller linjer ände mot ände) och **Slutför skiss**: slingan blir ett hål (den största slingan är konturen). Varje skikt byggs runt hålen, och den belagda arean, ovansidans area, volymen och varje skikts area och volym utelämnar dem; omkretsen räknar med deras kanter också. I plan ritas ett hål upp med kontur och beläggningens skraffering stannar vid dess kant. Ett hål måste ligga innanför konturen och åtskilt från de andra, och en kontur som ändras så att den inte längre rymmer ett hål nekas. För närvarande skär en markbeläggning som är nedsänkt i en terräng fortfarande marken under hela sin kontur, inklusive hålen; att marken syns i ett hål och en kantsten runt ett hål kommer senare.

**Redigering, mängder och IFC.** I plan har dess kontur konturgreppen (hörn, kanter, bågar, avrunda och fasa); i 3D har dess ovansida höjdgrepp. Den flyttas, roteras och speglas som vilket element som helst; varje ändring är ett ångringssteg. *Lapin_HardscapeQuantities* ger dess belagda area, ovansidans area, omkrets, uppbyggnadstjocklek och volym, och varje skikt dess area och volym (minus vad en dräneringsränna eller en fristående kantsten som löper genom den tar bort, så som dess ritade skikt visar); *Lapin_KerbQuantities* kantstenens längd, dess sänkta längd och dess volym; **Markbeläggningsförteckning** listar dem alla. I plan skrafferas dess beläggning så som dess översta skikts material ser ut (dess ytgrafik, Hantera → Material), utom där planen ser något som står över den inom dess vyområde (ett bjälklag, ett trappsteg, en vägg): skrafferingen stannar under det, så som en närmare yta döljer det som ligger bakom den. Sektioner skär dess skikt. Till IFC går den som en *IfcPavement* (IFC 4.3) eller en *IfcSlab* namngiven *Pavement* (IFC4) med sina skikt som en *IfcMaterialLayerSetUsage*, och dess kantsten som en *IfcKerb* (IFC 4.3) eller en proxy namngiven *Kerb* (IFC4); en fil som Lapin skrivit kommer tillbaka som samma markbeläggning och kantsten.

**Hörn och kantstenar på skärmen.** Medan en markbeläggning är markerad skriver varje hörn sitt nummer bredvid sig i plan och i 3D, numren i tabellerna **Hörn** och **Kantstenskanter** (kant 1 löper från hörn 1 till hörn 2). Klicka på ett hörn: kantpaletten skriver dess nummer och dess höjd, och **Höjd** skriver in en ny (relativt ±0.00 eller som höjd över havet; ovansidan blir **Efter sina hörn**, och de andra stannar där de är). Klicka på en kant, eller var som helst längs den: **Kantsten på denna kant** lägger till en kantsten längs den eller tar bort den, ritad intryckt medan kanten har en, och varje kant med en kantsten säger **kantsten** bredvid sin mitt. En markbeläggning utan kantsten får en längs enbart den kanten; den sista kanten som tas bort tar bort kantstenen. Vart och ett är ett ångringssteg.

![En markbeläggning markerad i plan: dess hörn numrerade, en kantsten på två kanter, kantpaletten på en tredje som erbjuder Kantsten på denna kant](shots/hardscape-kerb-toggle.webp)

## Profiler

En **profil** är en linjes höjder längs sig, ritad som ett diagram du kan redigera: längdmätning längs botten, höjd upp längs sidan. Den fungerar på varje linje som har höjder: en terränglinje, kanten av en markbeläggning, axeln för en gångväg, väg, stödmur eller ett dike, samt en **sektionslinje** dragen över terrängen. Öppna den från **Profil…** i linjens egenskaper, eller från gruppen **Markmodellering** på fliken **Tomt**: **Profil på en linje** (<kbd>LP</kbd>, klicka sedan på linjen i plan) och **Sektionslinje** (<kbd>SQ</kbd>, en polylinje ritad som en terränglinje; dess profil öppnas när du avslutar). Profilen är en panel under planen, så att planen förblir synlig.

![En sektionslinje över en kulle, dess profil under planen, sektionen under pekaren i diagrammet markerad i planen](shots/profile-plan-graph-linked.webp)

**Diagrammet.** Den **befintliga marken** (inmätningen, avläst exakt på terrängens trianglar) är streckad grå, den **projekterade marken** (med terränglinjer och markbeläggningar) tunn grön, och linjens egen **profil** kraftig röd, med sina punkter: en fylld punkt har en egen höjd (den är projekterad), en ihålig ligger på marken, ett litet hänglås markerar en låst punkt, och en båge under en punkt markerar en vertikalkurva. **Höjder** överdriver den vertikala skalan: 1× är sann, 2×, 5× och 10× gör lutningar lättare att läsa. Mellan projekterade punkter skrivs lutningen i %.

**Plan och diagram är länkade.** För markören längs diagrammet så markerar planen den sektionen på linjen; för markören längs linjen i plan så markerar diagrammet den; klicka i någondera för att välja sektionen (en heldragen lodrät linje i diagrammet, en punkt i planen).

**En sektionslinje över terrängen.** En sektionslinje läser bara av marken, tills du redigerar en av dess punkter: då följer marken på vardera sidan med, inom dess **påverkansbredd**, och avtar till noll vid kanten av den (samma mjuka uttoning som när du drar en höjdkurva). Skriv in bredden i panelen; den måste vara minst **dubbla den största ändringen**, annars nekas redigeringen med ett meddelande som talar om det, och inget ändras. En redigering är ett ångringssteg.

![Punkten på kullen neddragen: höjdkurvorna i planen följer sektionslinjen](shots/profile-section-line.webp)

**Redigera profilen.**

- **Dra en punkt** uppåt eller nedåt; en punkt på en rak sträcka får också glida längs linjen, mellan sina grannar (ändarna och de punkter där linjen böjer sig i plan stannar vid sin sektion). Den röda linjen följer musen medan du drar, och ett kommando skickas när du släpper.
- **Klicka på en punkt** för att skriva in dess **höjd**, dess **vertikalkurva** (en parabolisk kurva med den längden vid punkten; nekas vid ändarna, eller när den inte får plats mellan grannarna), för att **låsa** den (en låst punkt behåller sin höjd och sektion, och en redigering som skulle flytta den nekas) eller för att **ta bort** den. **Till marken** tar dess höjd från marken igen.
- **Dubbelklicka på linjen**, eller tryck på **Punkt** vid den valda sektionen, för att lägga till en punkt.
- **Klicka på ett segment** för att skriva in dess **lutning**: `2 %`, `1:50`, `-0,5 %` (ett decimalkomma går bra). **En inskriven lutning behåller** sin start eller sin ände; den andra änden tar den höjd som lutningen ger.

![En lutning på 2 % inskriven på ett segment: punkten vid dess ände följer med](shots/profile-grade-typed.webp)

En markbeläggnings profil är dess ovankant: dess hörns höjder kan ändras (ovansidan blir ”efter hörn”) men inte läggas till, tas bort, krökas eller låsas, eftersom planen behåller sin form. En gångväg, mur eller ett dike använder korridorens röda linje: när dess profil följer marken gör **Projektera profilen** den till en projekterad först.

**Tvärsektioner.** Fliken **Tvärsektioner** visar marken **tvärs över** linjen vid sektioner: skriv in ett **intervall** (var 10 m), eller välj en sektion och tryck på **Sektion här**; **Bredd åt vardera hållet** anger hur långt varje sida sträcker sig. Varje sektion är ett litet diagram med befintlig mark, projekterad mark och linjens punkt markerad, och den ritas tvärs över linjen i plan. Dra en punkt i en sektion, eller dra markkurvan där du vill ha en ny: den första redigeringen vid en sektion skapar en kort sektionslinje vinkelrät mot linjen där, och marken bredvid den följer med inom dess påverkansbredd; senare redigeringar flyttar dess punkter som längdprofilens. Sektionernas höjder använder samma överdrift.

![Tvärsektioner var 10 m under planen](shots/profile-cross-sections.webp)

**På ett ritningsblad.** **Placera på ritningsblad…** gör **längdprofilen** (och tvärsektionerna, när de visas) till en egen ritning, i den skala du väljer (dess horisontella 1:500 och höjderna överdrivna som i panelen) och lägger den på ett nytt ritningsblad, eller på ett du väljer. Ritningen har höjdrutnätet med sitt nollplan, båda markerna, punkterna och kurvorna namngivna, och under den en tabell över sektionerna, båda markerna samt schakt eller fyllning; ritningsbladets PDF och DXF skriver ut det ritningsbladet visar. Ritningarna listas under **Profilritningar** i projektutforskaren, och de håller sig i takt med linjen: ändra linjen så ändras ritningsbladet.

![Längdprofilen på ett ritningsblad](shots/profile-sheet.webp)

## Markmodellering mellan kanter och slänter

Två verktyg i gruppen **Markmodellering** på fliken **Tomt** formar marken utifrån kanter du redan har, och fortsätter att följa dem.

**Markmodellering mellan kanter** (<kbd>GB</kbd>) gör en grön yta mellan två torg, terrasser eller linjer på olika höjd: ett nedre torg på −2.00 och ett övre på −1.00, säg, med krökta kanter, och en grässlänt som överbryggar dem. Klicka på den första kanten (en markbeläggning, en terränglinje, en plattform eller en gångväg, mur eller dike), sedan den andra: ytan skapas direkt. Av en markbeläggning eller en plattform tas bara den sträcka av dess kant som vetter mot den andra, så att ytan löper längs de två motstående kanterna och sluts av raka kopplingar vid deras ändar. Bocka i **Fler kanter** i fältet för att välja tre eller fler, tryck sedan på **Skapa markmodellering**; att klicka på en kant igen släpper den.

![Två torg på −2.00 och −1.00 med krökta kanter, överbryggade av en grön slänt](shots/grading-plazas-3d.webp)

Dess yta skapas enbart utifrån dessa kanter, så deras höjder håller exakt: ytans kant är torgets kant, på torgets höjd, utan glapp. Mellan två kanter är den en **regelyta** (räta linjer från varje punkt på ena kanten till punkten lika långt längs den andra); från tre eller fler kanter, eller med **Triangulerad (TIN)** vald, trianguleras den från kanterna. Ytan **följer** det den skapades från: höj ett torg, flytta det, ändra en terränglinje, så ändras ytan och marken med den, i samma ångringssteg.

![Markmodelleringens egenskaper: vad den är, dess yta, dess material och dess kanter](shots/grading-properties.webp)

**Skriva in höjder.** En kant som följer ett torg tar torgets höjder. För att ge ytans kant egna höjder trycker du på **koppla loss** bredvid den i egenskaperna: dess punkter blir markmodelleringens egna, så som de är nu, och varenda ens höjd kan skrivas in i tabellen (tom: markens). En kant kan också vara en egen linje från början (genom API:et: `civil.addGrading` med `{points}`), med dess höjder inskrivna och resten från marken.

**Slänta mot mark** (<kbd>SG</kbd>) låter en slänt löpa från en kant tills den möter marken: från en terrass eller en plattform utåt runt om, från en öppen linje (en terränglinje, en gångväg) på den sida du klickar på. Skriv in dess **Schakt**- och **Fyllning**-lutningar i fältet som `1:2`, `2` eller `50 %` (1:2 betyder 2 m utåt för 1 m uppåt): där marken ligger ovanför kanten klättrar slänten i schaktlutningen, där den ligger under faller den i fyllningslutningen. Där den möter marken är **skärningslinjen mot mark** (daylight line), exakt uträknad på terrängens trianglar. Vid ett ytterhörn svänger slänten runt det som en kon, vid ett innerhörn möts de två slänterna på hörnets bisektris. Där den inte når marken inom **Högst** (20 m om du inte ändrar det), eller löper utanför terrängen, stannar den där och talar om det. I sina egenskaper kan en slänt i stället gå **Ner till** en bredd (den möter marken så långt ut, i vilken lutning det än kräver) eller en nivå.

![En terrass med sina slänter mot marken i plan: skärningslinjen streckad, släntstrecken från toppen av varje slänt](shots/grading-plan.webp)

![Terrassens slänter i 3D](shots/grading-slope-3d.webp)

**På terrängen.** En markmodellering är en del av sin terräng: dess kanter, dess generatriser och dess skärningslinje mot mark är terrängens brytlinjer, och inmätningspunkterna inuti den utelämnas (terrängen talar om hur många), så att marken där är markmodelleringens yta; höjdkurvorna löper vidare över den. Sektioner skär marken med den; terrängens schakt-/fyllningsanalys och rutnät räknar med den. Utan en terräng är en yta mellan kanter en egen yta (en slänt behöver en mark att möta).

![En sektion tvärs över de två torgen och den gröna slänten mellan dem](shots/grading-section.webp)

**Plan, mängder och IFC.** I plan skrafferas en markmodellering med sitt materials ytgrafik (**Gräs** om du inte väljer annat), och en slänt har sin skärningslinje streckad och sina **släntstreck** (hachures): linjer tvärs över slänten uppifrån och ner, långa och korta om vartannat, så att planen visar åt vilket håll den faller. *Lapin_GradingQuantities* ger dess plan- och ytarea, dess lägsta och högsta punkt samt, för en slänt, skärningslinjens längd och dess bredaste ställe; *Lapin_EarthworkQuantities* dess schakt och fyllning mot den befintliga marken. Till IFC 4.3 går den som en *IfcEarthworksFill* (en slänt *SLOPEFILL*) eller, när den mest schaktar, en *IfcEarthworksCut*; till IFC4 som en proxy. Terrängens geometri inkluderar den, och en fil som Lapin skrivit kommer tillbaka som samma markmodellering. Varje ändring är ett ångringssteg; en borttagen markmodellering lämnar marken som den var.

### Lutningsytor och vägar markmodellerade på egen hand

**Lutningsyta** (<kbd>GA</kbd>, i gruppen **Markmodellering**) formar marken innanför en kontur som du ritar till ett plan med en numerisk lutning: skriv in **Lutning** i fältet (`2 %`, `1:50` eller `0.02`) och, om du vill, **Höjd** (tom: markens), och rita sedan konturen. Dess första sida hålls vågrät på den höjden och ytan faller bort från den i lutningen, ett plan ända ut till dess andra sidor; marken inuti är det planet, och höjdkurvorna löper rakt och jämnt fördelade över den. I dess egenskaper ändrar du **Lutning**, vilken sida den **Faller från** och dess **Höjd** när som helst; dess hörns höjder följer dess lutning, så de skrivs inte in. Flyttad, roterad eller höjd fortsätter den att falla från samma sida. Genom API:et (`civil.addGrading` med `plane: {grade, at, direction}`) kan den i stället falla från en punkt i en riktning. Dess schakt och fyllning räknas som för vilken markmodellering som helst.

![En lutningsytas egenskaper: dess lutning, sidan den faller från och dess höjd](shots/graded-area-properties.webp)

**Markmodellera väg** (<kbd>RDG</kbd>) arbetar in en gångväg eller väg i sin terräng på egen hand: klicka på den så läggs marken på dess ovansida (körbanans tvärfall och bombering, dess kantstenar och trottoarer), och en slänt löper från var och en av dess kanter mot marken, i fältets **Schakt**- och **Fyllning**-lutningar, så som **Slänta mot mark** gör dem. Alla tre är markmodelleringar som följer vägen: ändra dess profil, dess sträckning eller dess tvärsektioner, så följer marken med, i samma ångringssteg. En väg som följer marken läser av den så som den var före dess egen markmodellering, så att den aldrig sjunker ner i den. Dess slänters schakt, fyllning och skärningslinjer räknas och ritas som andra slänters; ta bort dem för att ge vägen tillbaka till terrängen som den var.

![En väg inarbetad i en sluttande terräng: dess ovansida i marken, dess slänter från dess kanter, i plan](shots/graded-road-plan.webp)

![Den inarbetade vägen i 3D](shots/graded-road-3d.webp)

## Rännor

En **dräneringsränna** (rumänska *rigolă*) löper längs en linje, tar hand om regnvattnet från ett torg eller en väg och leder det till en brunn. Gruppen **Dränering** på fliken **Tomt** har två verktyg för den: **Dräneringsränna** (<kbd>RG</kbd>) ritar en på en polylinje (klick; **Bågar** eller <kbd>Space</kbd> för krökta sträckor; Enter avslutar), och **Dräneringsränna längs en linje** (<kbd>RJ</kbd>) tar en linje du väljer: klicka nära kanten på en markbeläggning du vill att den ska löpa längs, en gångväg (den sida du klickar på är kanten av dess körbana), en terränglinje, en plattforms kontur, en kantsten eller en annan ränna. En ränna ritad på det här sättet följer sin linje: ändra linjen så ändras rännan med den. Fältet väljer dess **sektion**, hur dess botten löper samt dess bredd och djup.

![Ett torg med en gallerränna tvärs över sig i 0,5 %, med en brunn i dess låga ände, i 3D](shots/drainage-plaza-3d.webp)

**Dess sektion.** En **U-ränna** och en **V-ränna** är öppna; en **Spaltränna** (slot drain) är en kropp med en smal spalt upp till ovansidan; en **Gallerränna** är en U-kropp med ett gjutjärnsgaller i nivå med ytan; en **Gatstensränna** (cobble swale) är en grund skål belagd med smågatsten. En sektion ritad i **Hantera → Profiler** med användningen **Dräneringsränna** erbjuds under **Profiler**: dess kontur läggs tvärs över rännan, till vänster och höger om axeln, uppåt från botten. Varje sektion har sina mått i egenskaperna (bredd, djup, vägg, botten, och för en brunn/ränna gallrets tjocklek, spaltens bredd och dess hals) samt sitt material.

![En rännas egenskaper: dess sektion, vattengång, ovansida, brunnar och tal](shots/drainage-channel-properties.webp)

**Dess botten.** **Med lutning** ger vattengången (dess botten) ett konstant fall från starten: skriv in `0.5 %`, `1:200` eller `0.005`, positivt för fall från starten, negativt för stigning; **Startnivå** är bottens nivå vid starten, eller tomt för att ta rännans ovansida där minus dess djup. **På ett djup under ovansidan** håller botten på samma djup under ovansidan hela vägen, så att den följer marken. En ränna vars botten skulle komma upp till sin ovansida talar om var, och kapas ner till 2 cm djup där; sänk dess start eller dess lutning. **Ovansida** anger vad dess ovansida ligger i liv med: marken, eller en markbeläggnings ovansida där den löper genom en sådan (hittas där den ligger, så att torgets beläggning skärs ut för den), eller höjderna på den linje den följer.

**Brunnar.** En ränna med fall har en **rännstensbrunn** (en brunn) i sin lägsta punkt. I egenskaperna listar **Brunnar** dem efter deras avstånd längs rännan: skriv in ett annat, **Lägg till en brunn** för en vid änden, **ta bort** tar bort en (en ränna kan vara utan någon: den sägs då sakna brunn i sina lågpunkter), **Vid dess lägsta punkt** går tillbaka till den som den skapades med. Där vattengången har en egen lågpunkt (en ränna som stiger och faller) markerar egenskaperna och planen den.

![Rännans längdsektion i profilpanelen: dess ovansida på torget, dess botten fallande mot brunnen](shots/drainage-channel-profile.webp)

**Profil…** i dess egenskaper öppnar längdsektionen under planen: ovansidan och vattengången längs den, skrivskyddade (ändra lutningen eller startnivån i egenskaperna). I plan ritas rännan med sina väggar, sitt galler skrafferat, brunnarna som en kvadrat med sitt kryss, och dess fall samt vattengångshöjderna skrivna bredvid den (*IL*, invert level, och *Low point* skrivs på ritningsspråket i **Hantera → Ritstandarder**: engelska om du inte väljer ett annat).

![Brunnen i den låga änden av rännan](shots/drainage-gully-3d.webp)

**På terrängen.** En ränna skär terrängen under sig (dess schakt mäts för den), om du inte väljer **fristående** i dess egenskaper; **skär in i terrängen** väljer en terräng igen, och en kopia av den skär samma terräng. Den har plangrepp (flytta ett hörn, lägg till ett mitt på en kant, böj en kant) och flyttas, roteras och speglas som vilket element som helst, varje ändring ett ångringssteg. *Lapin_ChannelQuantities* ger dess längd, volym, schakt, gallerlängd, vattengångarna vid båda ändar, dess fall, dess minsta och största djup samt antalet brunnar; **Dräneringsrännsförteckning** listar dem. Den kallas **dräneringsränna** varhelst Lapin visar den (dess egenskaper, projektutforskaren, förteckningar, en nys namn). Till IFC går den som en *IfcEarthworksCut* (*TRENCH*), en spalt- eller gallerränna som en *IfcDistributionChamberElement* (*TRENCH*), med sin kropp; en fil som Lapin skrivit kommer tillbaka som samma ränna.

## Fristående kantstenar

En kantsten behöver inte höra till en markbeläggning. **Kantsten** (<kbd>BK</kbd>, i gruppen **Dränering**) ritar en längs en polylinje på marken; **Kantsten längs en linje** (<kbd>BJ</kbd>) tar en markbeläggnings kant, en gångvägs sida, en terränglinje eller en plattforms kontur som du väljer, och följer den. Fältet väljer dess **form** (**Rak**, **Fasad**, **Rundad**, eller en av projektets profiler), vilken sida av sin linje den **står på**, sett längs den (höger som standard: runt en kontur ritad moturs är det utanför den, bort från beläggningen), dess **höjd** och dess **höjder**: dess linjes, eller markens (en markbeläggnings ovansida där en sådan ligger under den). En ritad kantsten tar marken, en kantsten längs en linje tar linjens höjder, om du inte säger annat.

![Kantstenen längs torgets södra kant, sänkt där en gångväg korsar den](shots/drainage-kerb-3d.webp)

![En fristående kantstens egenskaper: dess form, sida, höjder, material och dess sänkningar](shots/drainage-kerb-properties.webp)

**Sänkningar.** **Lägg till en sänkning** i dess egenskaper lägger in en sträcka (från, till, som avstånd längs kantstenen, samt dess **Visning**: dess höjd över beläggningen där, `0` vid en övergång); ändra talen i tabellen, eller **ta bort** den. Varje sänkt sträcka är en egen kantstenslöpning, gerad där linjen svänger och rak där den stannar. En kantsten skär den terräng den fått, som en ränna gör, och skikten hos varje markbeläggning den löper igenom (hittas där den ligger; deras volymer i mängderna tappar den också), och har samma plangrepp för sina egna punkter. *Lapin_KerbQuantities* ger dess längd, dess sänkta längd och dess volym; till IFC går den som en *IfcKerb* (IFC 4.3) eller en proxy namngiven *Kerb* (IFC4). En markbeläggnings egen kantsten ändras med sin markbeläggning (**Kantstenskanter**, ovan): endast en utan markbeläggning har dessa egenskaper.

## Tillbehör längs en linje

Stolpar, lyktor, pollare, brunnar, bänkar eller träd med några meters mellanrum längs en linje är ett **mönster längs en bana**, som förr, och nu kan de stå på marken. **Längs en linje** (<kbd>AX</kbd>, i gruppen **Dränering**) är Mönster-dialogen redan inställd på **Längs en bana** med **Höjd: På marken**: markera det som ska läggas ut (den första i raden), tryck på det, ställ in **Avstånd** (eller antalet kopior), klicka sedan på linjen i en plan och den punkt på markeringen som ska placeras på den. Linjen kan vara en gångväg eller en väg, en terränglinje, en markbeläggning (hela dess omkrets), en kantsten, en ränna, en plattform eller vilken linje du ritar som helst.

![Lyktstolpar var 6 m längs en gångväg, var och en på den sluttande marken](shots/drainage-posts-3d.webp)

**Höjden** i ett mönster längs en bana är **Som originalet** (varje kopia på originalets höjd, som alltid), **På marken** (varje kopias undersida på terrängens projekterade mark, eller en markbeläggnings ovansida, där den står) eller **På linjen** (på linjens egen höjd: en terränglinjes, en markbeläggnings ovankants, en vägs röda linje; marken där linjen inte har någon), med en **Höjning över den** i meter för en lampa monterad på en mur. Båda finns också i mönstrets egenskaper. Kopiorna placerar sig på nytt när marken eller linjen ändras under dem.

![Ett mönsters egenskaper: längs en bana, med dess höjd på marken](shots/drainage-array-properties.webp)

![Torget i plan: dess ränna med brunnen, kantstenen, gångvägen och stolparna](shots/drainage-plan.webp)

## Tomtplaner och översiktsplaner

Projektutforskaren har **Tomt** under nivåerna: tomtens egna ritningar, som inte hör till någon våning. Ett nytt projekt börjar med två:

- **Tomtplanen** (situationsplanen, rumänska *plan de situație*), i skala 1:500: hela modellen sedd uppifrån, alla våningar på en gång, tak och allt, med terrängen, gångvägarna, växterna, fastigheten och grannarna. Det som ligger helt under ±0.00 (grunderna) utelämnas, inget skärs och inget dolt ritas. Fastighetens hörn är numrerade;
- **Översiktsplanen** (*plan de încadrare în zonă*), i skala 1:2000: samma ritning för tomten i sitt område, över ortofotot, utan hörnens nummer; projektets byggnader är fyllda med rött och fastigheten har röd kontur, så att tomten sticker ut bland sina grannar.

**+** bredvid Tomt skapar en till av någondera; kopieringsknapparna duplicerar en. Båda bär på en **norrpil** som pekar mot verklig norr (Hantera → Plats: vinkeln mot verklig norr), en **skalstock** och, när projektet är knutet till kartan, **koordinatrutnätet**: kors där jämna öst- och nordkoordinater möts, var tionde del av skalan (50 m vid 1:500, 200 m vid 1:2000), med sina värden. Pilen och skalstocken är vyns annoteringar: markera en för att flytta den i dess grepp, ändra dess storlek (**Storlek**, i mm), ändra dess **Markörsymbol** eller ta bort den. Tills den flyttats säger **Position** *av sig själv*: pilen står till höger om ritningens ovankant och skalstocken under dess nedre vänstra hörn, och följer ritningen när den växer; **Lägg tillbaka av sig själv** återför den dit. Skalstockens **Utseende** är *Lapins* eller *tomtplanens*, med dess **Längd** och **Indelningar**; den ritas i vyns skala. Välj vyn i utforskaren och ställ in dem i dess egenskaper, under **Vyinställningar**: vad den är (tomtplan eller översiktsplan), rutnätets steg (0: inget), pilen och skalstocken (att bocka i eller avmarkerar lägger till eller tar bort annoteringarna), samt **Markera projektet** (den röda fyllningen och konturen, på som standard i en översiktsplan, för en tomtplan också när du vill).

**Kartan under dem.** Ortofotot ritas under varje tomtplan och översiktsplan, oavsett vilken våning det importerades på, och skrivs ut med dem på ritningsblad och i PDF:en. För fastighetskartan eller mätarens ritning öppnar du tomtplanen och använder **Importera DXF…** med **Placerad: efter kartans koordinater**. Lapin föreslår detta självt när filens koordinater ser ut som kartkoordinater, till exempel Stereo 70: ritningens nedre vänstra hörn tiotals kilometer från noll, i filens egen enhet eller i meter. En egen plan i millimeter placeras efter sitt origo även på en tomtplan, i den enhet filen anger. Ritningen landar då där dess öst- och nordkoordinater säger, genom projektets mätpunkt och dess vinkel mot verklig norr. Om projektet ännu inte är knutet till kartan knyter ritningen det. Bocka i **Som en länk** för att behålla den skrivskyddad och ladda om den när mätaren skickar en ny. Importera den en gång till varje ritning som behöver den.

![En översiktsplan: huset fyllt med rött, fastigheten med röd kontur, bland sina grannar](shots/site-location-plan.webp)

![En tomtplan: huset uppifrån på sin fastighet, hörnen numrerade, kartans rutnät, norrpilen och skalstocken](shots/site-drawings.webp)

![En norrpil markerad på en tomtplan: dess egenskaper](shots/view-north-arrow.webp)

![Norrpilen flyttad i sitt grepp och förstorad](shots/view-north-arrow-moved.webp)

![Tomt i projektutforskaren](shots/site-browser.webp)

Förteckningen **Fastighetskoordinater** (Förteckningar → + → Fastighetskoordinater) är fastighetens koordinatförteckning: varje hörn så som tomtplanen numrerar det, dess nord- och östkoordinat i projektets system, sidan till nästa hörn och arean. Som vilken förteckning som helst hamnar den på ett ritningsblad bredvid tomtplanen, och exporteras som CSV eller XLSX.

## Träd och buskar

**Växt** (PN) sätter en växt med ett klick, **Planteringszon** (PZ) sår en kontur med en blandning av arter i en viss täthet; markera någondera och välj dess art i egenskaperna. Artlistan är ett bibliotek med växter som är inhemska eller traditionella i Rumänien, i grupper: **fruktträd** (äpple, päron, plommon, sötkörsbär och surkörsbär, aprikos, kvitten), **barrträd** (silvergran, gran, tall och svarttall), **lövträd** (valnöt, lind, björk, lönn), **buskar** (hassel, körsbärskornell, fläder, nyponros, syren, havtorn, röda vinbär, tuja, buxbom) och **marktäckare**. Var och en kommer med sitt latinska namn, sin vanliga höjd och krona, och visas med sitt rumänska namn när gränssnittet är på rumänska. Planteringsförteckningen listar de latinska och rumänska namnen bredvid varje art.

I plan ritas varje växt uppifrån med en tunn linje, så bred som dess krona, med bara sin kontur: en valnöt eller en lind som en mjukt flikig krona, ett fruktträd som en cirkel, en gran som en stjärna, en tall som en ojämn ring, en buske som ett litet moln, en klippt häckväxt som en cirkel, med ett litet kryss vid ett träds stam. Fasader och sektioner ritar varje växt som en kontur: ett träds krona på sin stam, ett barrträds kon i våningar, en buskes kupol. Bara några få linjer per växt, så att en tomtplan med hundratals träd förblir lätt. I 3D är barrträd koner, de andra träden har en rundad krona på sin stam och buskar en låg kupol.

![En liten fruktträdgård i plan: fruktträd, en valnöt, barrträd och buskar](shots/planting-symbols.webp)

Sätt vystilens **Staffage i 2D** till **detaljerad** för landskapsritningens symboler, i svart: ett fruktträd som en flikig krona med förgrenade grenar, en valnöt eller en lind som en vågig krona runt en mörk kärna, en gran som en stjärna av barruskor, en tall som en rund tofs av barr, en buske som ett litet moln. Lapin ritar varje symbol själv, så att grann träd skiljer sig lite åt och en zon aldrig ser stämplad ut; i skala 1:1000 och mindre (en översiktsplan) ritas enbart kronornas konturer.

![Samma fruktträdgård ritad detaljerad](shots/planting-symbols-detailed.webp)

### Färgad eller maquette

Hur växter ser ut i 3D är en inställning i vyn, **Vegetation** (i vyns egenskaper eller **Vy → Vyinställningar**; för en hel stil, **Hantera → Vystilar**): **färgad**, standardvärdet, ritar varje art i sin färg som ovan; **maquette** ritar dem som en arkitektmodells träd, i en mjuk grön ton och fasetterade, så att en tomt läses som en volymmodell. I maquetten är ett lövträd en rundad samling av fyra till sju fasetterade klumpar på sin stam, ett fruktträd likadant men bredare och lägre, en gran tre eller fyra staplade koner, en tall en platt klunga högt upp på en lång bar stam, en buske ett lågt kluster utan stam, en häckväxt ett fasat åttasidigt block och gräs en tunn matta. Kronorna är mjukt salviagröna (Diagram-visningens vegetationspastell, så att de läses som gröna i varje visningskvalitet) och stammarna varmgrå, flat-skuggade, så att de syns lika bra i både ljust och mörkt tema. Lapin skapar varje kropp själv utifrån växtens frö: grannar skiljer sig åt, och en zon växer likadant varje gång.

![En trädgård i 3D, färgad](shots/planting-coloured-3d.webp)

![Samma trädgård som maquette](shots/planting-maquette-3d.webp)

Markera en växt så erbjuder dess egenskaper **Vegetation i 3D**, en snabbväxling av 3D-vyns inställning; varje annan vy (en sparad 3D-vy, en sektion) behåller sin egen. glTF-, USD- och COLLADA-exporterna av en 3D-vy tar med dess växter så som den visar dem; en sektion eller en fasad vars **Staffage i 2D** är **detaljerad** ritar linjerna för de kroppar som dess vys vegetation ger. Mängderna, planteringsförteckningen och IFC-exporten ändras aldrig: de räknar och skriver alltid växterna som de är. Projekt som skapats tidigare ritar sina växter färgade.

![Vegetation i 3D i en växts egenskaper](shots/planting-vegetation-toggle.webp)

### Detaljerad i realistisk vy

I visningen **Realistisk** (Vy → **Visningskvalitet**) ritas växterna detaljerat, så som en visualisering visar dem: ett lövträd har en avsmalnande stam, grenar och en fyllig, oregelbunden krona av löv; ett fruktträd en kort stam och utbredda huvudgrenar; en gran våningar av hängande grenar klädda med barruskor; en tall en hög bar stam, orange högt upp, med platta barrkuddar; buskar en tät kupol på spretande stammar; en tuja en tät pelare, en buxbom en liten boll; en gräsmatta grässtrån. Lapin odlar varje växt utifrån dess frö: samma växt ser alltid likadan ut och dess grannar skiljer sig åt. Långt bort ritas en växt lättare, och allra längst bort med några få stora kluster, så att en tomt med hundratals träd ändå roterar mjukt. **Rendera** tar samma växter, med löven utskurna ur sina bilder.

![Trädgården i den realistiska vyn, dess växter detaljerade](shots/render-vegetation.webp)

Bilderna på löven och barren ritas av Lapin självt. Bocka ur **Detaljerad vegetation** i Visningskvalitet för att rita de färgade kropparna i stället på ett svagt grafikkort. Det ändrar bara skärmen och de renderade bilderna: modellen, dess ritningar, exporter, mängder och IFC behåller växterna som de är, och maquette-stilen behåller sina egna kroppar.

**Realistiska träd från ett tillägg.** Ett tillägg från butiken kan rita den realistiska vyns växter med ett eget bibliotek: **TreeGen plants** ritar verkliga arter (en lind, en tall, en vårtbjörk) med sin egen bark och sina egna löv; träden odlas av [TreeGen Studio](https://github.com/SamG-Coder/ProcThreeTree), av SamG-Coder och bidragsgivare (MIT-licens). Lapin ritar sina egna växter först och byter in varje art när tillägget har odlat den, i bakgrunden, så att vyn aldrig väntar; tillägget behåller det som det odlat på den här datorn, så ett projekt som öppnas igen ritas direkt. Långt bort förblir växterna Lapins lätta kort. Ett sådant tillägg kan också lägga till sina arter i planteringsbiblioteket: markera en växt eller en planteringszon och, under dess art, söker **Fler arter…** bland dem på namn eller latinskt namn, region och slag; **Lägg till** kopierar in arten i projektet med dess namn, latinska namn, höjd, krona och färg. Planer, sektioner, förteckningar och mängder använder sedan den kopian, och de förblir desamma utan tillägget. Ett projekt med sådana arter som öppnas där tillägget inte är installerat ritar dem med Lapins egna växter och talar om det en gång, med **Hämta från butiken**.

## Människor och bilar

**Staffage** (EN) sätter ut en person eller en bil med ett klick; välj vilken i kommandoradens fält medan verktyget är på: en **stående man**, en **gående kvinna**, ett **barn**, en **person i telefon**, en **bil** eller en **SUV / skåpbil**. **Staffagerad** (ER) sätter ut en rad av dem längs en linje du ritar: bilar var 2,5 m, parkerade sida vid sida tvärs över den med fronten åt vänster, människor var 1,2 m, gående längs den. Var och en står på terrängen under sig, eller på sin vånings bjälklag där det inte finns någon terräng.

**Fler slag.** Förutom människor och bilar erbjuder fältet en **skåpbil med bakdörrarna öppna**, en **skåplastbil**, en **buss**, en **cykel** och en **cyklist**. I en rad står bussar och lastbilar lika långt isär som de är breda och lite till, cyklar var 0,9 m.

**En folkmassa på en yta.** **Staffageyta** (EA) sprider ut figurer innanför en kontur du ritar (ett torg, en terrass, en plattform): skriv in **Täthet** i fältet, i figurer per 100 m². Var och en står minst 0,9 m från de andra (fordon längre isär) och är vriden på sitt eget sätt; där färre får plats än begärt talar Lapin om hur många det placerade.

**Variation.** För en rad eller en yta väljer **Blanda** varje figur bland slagen i det valdas grupp (människor bland människorna; bilen, SUV:en och skåpbilen bland sig själva, där bussen och lastbilen bara ansluter när en av dem är vald; en bild bland projektets bilder i dess grupp), och **Variera** speglar ungefär hälften av dem, gör varje något längre eller kortare (±5 %) och vrider den lite (±12°), så att en folkmassa eller en parkering inte upprepar sig. Samma placering blir alltid likadan; nästa blir annorlunda. **Speglad** i en figurs egenskaper slår dess spegling på eller av: en persons armar byter sida, ett fordon pekar åt andra hållet, en bild visas spegelvänd.

![En folkmassa på ett torg, blandad och varierad, cyklar, en cyklist och en buss](shots/entourage-crowd-3d.webp)

**Staffageförteckning.** Bland förteckningarna räknar **Staffageförteckning** figurerna av varje slag, per grupp (människor, fordon, cyklar, bilder), med summan.

![Människor vid dörren och bilar parkerade bredvid huset](shots/entourage-3d.webp)

Markera en för att ändra den i egenskaperna: dess slag, dess **rotation**, dess **höjd** (dess slags vanliga storlek som standard), hur högt **över marken** den står (på ett trädäck eller en balkong) och **färgen** på dess kläder eller kaross. Flytta, rotera, spegla och kopiera den som vilket element som helst.

I 3D är de enkla figurer: människor med sina lemmar, kläder, hår och skor, bilar med sitt glas, sina hjul och lysen. Ritningar håller dem enkla, så som en arkitekt ritar staffage, med en tunn linje: planer och tomtplaner uppifrån, en persons axlar och huvud, en bils kontur med rundade hörn och vindruta; fasader och sektioner som silhuetter, en kontur var, en persons figur, en bils sida eller dess front så som vyn ser den, aldrig deras kroppars egna linjer.

![I plan](shots/entourage-plan.webp)

![I södra fasaden](shots/entourage-elevation.webp)

![En bils egenskaper](shots/entourage-properties.webp)

Hur människor, bilar och växter ritas i 2D är en inställning i vystilen, **Staffage i 2D** (i vyns egenskaper eller **Vy → Vyinställningar**; för en hel stil, **Hantera → Vystilar**): **konturer** (standardvärdet), **abstrakt** (en person en cirkel i plan och ett huvud över en kropp i en fasad, en bil en rundad låda, ett träd en cirkel med sin stam), **detaljerad** (växternas landskapssymboler och varje linje i kropparna, med vyns solskuggor, så som Lapin ritade dem förr) eller **ritas inte**. **Silhuettfyllning** fyller fasaders och sektioners silhuetter ljust grått eller blekgrönt. De ritas med penna 2 (0,13 mm vid 1:100) om inte **Hantera → Objektstilar** ger kategorin **Staffage** en annan, och **Synlighet / Grafik** döljer den kategorin i en vy. Ritningsblad, PDF:en och DXF skriver ut dem så som vyn ritar dem; den här inställningen ändrar aldrig deras 3D-kroppar (växternas är vyns **Vegetation**, ovan). Projekt skapade tidigare ritar dem som konturer också.

De ger ritningar och bilder sin skala men är ingen del av byggnaden. En IFC- eller Fragments-export (Arkiv → Exportera → Exportera IFC, Fragments eller BOS…) utelämnar dem om du inte bockar i **Staffage** i dess lista över slag; IFC skriver dem som IfcBuildingElementProxy ”Entourage”. 3D-exporterna (glTF, USD, COLLADA) tar med dem. Kollisionstester utelämnar dem.

### Dina egna bilder

**Staffageslag…** (i gruppen **Staffage**) skapar projektets egna slag utifrån bilder: **Lägg till bild…** tar en PNG eller en JPEG (högst 8 MB; en som är större än 2048 pixlar skalas ner) och gör ett slag av den, döpt efter filen, 1,75 m hög och så bred som bildens proportioner anger. Ändra dess namn, **höjd**, **bredd** och **grupp** i listan (i projektets enheter): ett slag i gruppen **Bilar** står i en staffagerad var 2,5 m, som bilar gör. Slagen visas sedan under **Bilder** i kommandoradens fält och i en figurs egenskaper.

**Billboards.** Ett bildslag kan vrida sig mot kameran i 3D, så som SketchUps face-me-komponenter gör: i **Staffageslag…** säger dess kolumn **I 3D** **Vrider sig mot kameran** (kring lodlinjen: människor, träd), **Vänder sig mot kameran åt alla håll**, eller **Som placerad** (ett kort, som förr). **Lägg till bild…**, eller en bild inklistrad med <kbd>Ctrl</kbd>+<kbd>V</kbd> medan dialogen är öppen (en skärmbild, en bild kopierad från ett annat program), öppnar en förhandsvisning först: dess namn (filens), dess grupp (**Människor**, **Bilar**, **Växter**, **Djur**, **Annat**, var och en med start på sin vanliga höjd: 1,75 m, 1,5 m, 6 m, 0,8 m), dess höjd, hur den vänder sig mot kameran, och **Genomskinlig**: **Välj en färg**, klicka på bakgrunden i förhandsvisningen och flytta **Tolerans** tills dess nära nyanser försvinner också. **Lägg till i projektet** behåller bilden i projektet, så att den reser med det. Billboards listas i **Placera** under **Billboards**. I plan är en billboard en cirkel så bred som sin bild; fasader och sektioner ser dess bild rakt framifrån från varje håll; en IFC-export (när **Staffage** är ibockad) skriver kortet så som det placerades.

![Projektets egna slag, vart och ett med sin höjd, bredd och grupp](shots/entourage-kinds.webp)

En figur av ett bildslag står som ett tunt kort med bilden på båda sidor i 3D; en PNG:s genomskinliga pixlar skärs ut, även dess skugga, så att en frilagd person eller ett träd står för sig själv. Ritningar visar den som de inbyggda slagen: kortets kontur i plan, en platt rektangel så bred och så hög som bilden i fasader och sektioner, ingenting när **Staffage i 2D** är **ritas inte**. En figur av ett bildslag tar sitt slags höjd om du inte ger den en egen; färgen gäller inte för den.

Bilderna och slagen sparas i projektet (sparas, ångras, versionshanteras) och skrivs aldrig in i en IFC; figurerna exporteras som övrigt staffage. Ett slag som några figurer använder tas inte bort: Lapin talar om hur många som använder det, så ge dem ett annat slag först. Ett borttaget slag tar sin bild med sig, om inte ett material eller ett annat slag använder den också.

Figurerna följer människorna och bilarna från [BimGo](https://github.com/aussieBIMguru/BimGo) av Aussie BIM Guru (MIT-0): deras proportioner, hållningar och profiler.

## Grindar

Gruppen **Grindar** på fliken Tomt placerar grindar med deras stolpar: en **Slaggrind**, en **Dubbel slaggrind** (<kbd>GT</kbd>), en **Skjutgrind**, en **Fribärande skjutgrind**, en **Gånggrind**, en **Grind med sidogångdörr** och en **Vikgrind**. Lapin har inget eget staket: rita staketet som en vägg (en låg sådan, av den typ du vill ha), eller låt grindens stolpar stå på fastighetsgränsen.

Klicka på grindens två ändar. Med **På linjer** på i fältet (standardvärdet) går grindens mitt till närmaste väggs axel eller ritade linje inom 1,5 m (en vägg, fastighetens kant, en ritad linje), längs den; av står den mellan de två punkterna. Fältet väljer också vilken typ den lägger ut, från projektets stilar eller Lapins inbyggda.

En grind som sätts på en vägg skär den från stolparnas ytterytor, hela vägen upp, så att staketmuren stannar vid stolparna.

![En skjutgrind och en gånggrind i en staketmur, en dubbelgrind på fastighetens kant](shots/gates-plan.webp)

Planer ritar stolparna som skurna, grindbladen öppna enligt sin öppningsvinkel med sin svängbåge, en vikgrinds paneler vikta; en skjutgrind stängd, med en pil åt det håll den öppnas, dess spår och den zon den parkerar i streckad, lika lång som dess blad (en fribärande grinds blad är längre än öppningen med sin motviktssvans, cirka 45 %). Fasader, sektioner och 3D ritar kropparna.

![Grindarna i 3D](shots/gates-3d.webp)

### Konfiguratorn

**Grindtyper** öppnar konfiguratorn: projektets stilar, och Lapins inbyggda som kan läggas till med ett klick (en smidesjärnsdubbelgrind, en skjutgrind med liggande spjälor, en dubbelvikt stålgrind, en bågformad gånggrind, en infartsgrind i trä, en säkerhetsnätgrind, en automatisk fribärande grind, en dubbelgrind med gångdörr, en gårdsgrind, en skjutgrind i perforerad plåt, en trädgårdsgrind i trä). En typ ställer, per grupp, bara in det dess slag använder:

- **Grind:** fri bredd och höjd, frigång till marken, en gångdörrs bredd, en vikgrinds paneler på varje sida, öppningsvinkeln;
- **Blad:** ramens dimension, fyllningen (lodräta stänger, liggande spjälor, en tät skiva, nät eller perforerad plåt), stängernas eller spjälornas delning, spjutspetsar på stängerna, överkanten (rak, bågformad eller spetsig) och dess pilhöjd;
- **Stolpar:** murade, stålstolpar eller inga, deras dimension och höjd, en murad stolpes krön (platt eller pyramid);
- **Beslag:** en motor (en arm på en slaggrinds blad, en låda bredvid en skjutgrinds spår) samt handtag och lås;
- **Material** per roll: ram, fyllning, stolpar, krön, beslag och motor. Ett material som namnges här och som projektet inte har skapas.

Förhandsvisningen är motorns: planen med sin svängbåge eller sin parkeringszon upptill, fasaden nedtill. Varje grind av en typ följer en ändring.

![Grindkonfiguratorn med en dubbelgrind i smidesjärn](shots/gates-types.webp)

Markera en grind för att ändra dess typ, dess vridning, hur högt över marken den står, åt vilket håll dess blad **öppnas**, på vilken sida dess gångjärn sitter (eller en skjutgrind parkerar) och hur långt den ritas öppen (0: stängd). **Andra sidan** och **Andra hållet** i dess egenskaper, eller pilarna vid den i plan, vänder dem. **Ändra → Spegla** ger den dess andra hängning.

![En grinds egenskaper](shots/gates-properties.webp)

### Förteckning, kalkyl och IFC

**Grindförteckning** listar grindarna efter typ: slag, fritt mått, blad, fyllning, överkant, stolpar, motor och antal. En ny typ har kalkylartiklarna `LAP-GATE` och, med en motor, `LAP-GATEMOT`, räknade per grind.

IFC skriver en grind som en **IfcDoor** med PredefinedType **GATE**, av en **IfcDoorType** med dess operation (DOUBLE_DOOR_SINGLE_SWING, SLIDING_TO_LEFT, DOUBLE_DOOR_FOLDING…; en grind med gångdörr USERDEFINED), dess fria bredd och höjd som OverallWidth och OverallHeight samt Pset_DoorCommon. Stolparna är en del av grindens kropp, så ett enda element bär grinden så som den konfigurerades, och Lapin läser tillbaka den som sin egen grind.

## Planbestämmelser och solen (Lapin Urban)

Utgåvan **Lapin Urban** lägger till gruppen **Planering** på denna flik: fastighetens planbestämmelser (exploateringstal POT och CUT, högsta höjder, indrag från gatan, sidorna, baksidan och vägens axel), den **byggbara volym** de lämnar kvar, de nyckeltal som modellen når upp till mot dem, samt **solstudien**: solen och dess skuggor i 3D för vilken dag och timme som helst på projektets plats, samt skuggplaner för dagjämningen och solstånden.
