---
title: Profilbibliotek
order: 57
summary: "De profiler ditt arbete använder, oavsett standard — Lapins lilla EN-uppsättning, egna tabeller och IFC-filer, ett företags mappar; ritade med beräknade tvärsnittsdata, filens värden kontrollerade och kopierade in i projektet när de används."
---

Lapin kan inte skicka med varenda stålprofil som används i världen, så programmet levereras med en liten europeisk uppsättning och läser in resten från det du redan har: en katalog som kalkylblad (AISC Shapes Database, en tillverkares tabell, företagets egna), ett IFC-profilbibliotek (till exempel Bonsais) eller valfri IFC-modell, eller en sluten kontur ritad i Lapin eller i en DXF. **Hantera → Profilbibliotek** samlar dem alla.

![Profilbibliotek](shots/profile-libraries.webp)

## Profilhanteraren

**Hantera → Profilbibliotek** och **Hantera → Profiler** öppnar samma dialogruta, **profilhanteraren**, på varsin flik: **Tvärsnittsprofiler** (biblioteken nedan: stål, aluminium, trä, snickeri- och fasadprofiler, konturer med hål) och **2D-profiler** (projektets egna konturer för vägglister och spår, grundmurar, kantstenar, rännor och väggavslut).

- **Favoriter**: stjärnan bredvid en profils namn sparar den under **Favoriter**, överst i listan över bibliotek, för dig i alla projekt.
- **Materialfamilj** och **kategori** begränsar listan (stål, aluminium, trä, PVC…; varmvalsad, limträ, snickeri, enligt bibliotekets uppgifter).
- **Användningar**: vad en profil är avsedd för, valfritt antal (balk, vertikalpost, ledstång, bottenskena, golvsockel, lådskena…). En väljare för ett användningsområde listar profilerna som flaggats för det först, under **Markerade för denna användning**, därefter de utan flaggor vars sort passar; **Visa alla** lägger till resten. Flaggor är ett filter, inte en regel: valfri profil kan ändå väljas. Du flaggar en profil som kopierats till projektet (ett ångra-steg) eller en i ett bibliotek som finns på den här datorn; en 2D-profil tar dem under **Även för**, bredvid sitt eget användningsområde. Flaggor ändrar ingen geometri: en kopia du flaggat tillhör fortfarande sitt bibliotek.

## Biblioteken

- **Inbyggda**: *EN-stål (Lapin)*: IPE, HEA, HEB, HEM, UPN, UPE, liksidiga och oliksidiga vinkelstål, varmformade SHS, RHS och CHS i vanliga dimensioner samt generiska kallformade C-, Z- och Σ-profiler. Endast standardmått; alla egenskaper beräknas av Lapin.
- **På den här datorn**: de bibliotek du importerar, tillgängliga för alla projekt. Webbläsarversionen sparar dem också, i den webbläsaren.
- **Företagsmappar**: i skrivbordsappen, valfritt antal lokala, nätverks- eller synkroniserade mappar med `.lapinprofiles`-filer (**Lägg till en mapp…**; samma lista finns under **Inställningar → Bibliotek och delning**, där även alla andra bibliotek läser sina filer från företagets mappar). En mapp är skrivskyddad om du inte kryssar i **skrivbar**; då skriver sparknappen bredvid det valda biblioteket dit för dina kollegor.
- **I projektet**: bara de profiler som projektet använder kopieras in i det, med sitt biblioteks namn, så att filen öppnas likadant överallt.

Skriv i sökrutan för att söka igenom alla bibliotek samtidigt efter namn, familj, standard eller sort; välj en profil för att se den ritad med sina mått och egenskaper.

## Standarder

Varje profil visas under sin standard: **EN** för Lapins uppsättning och varje profil vars standard är en europeisk norm (EN 10365, DIN EN, SR EN…), **AISC / ASTM** för amerikanska tabeller (t.ex. en *Standard*-kolumn som anger ASTM A6), BS, DIN, JIS, AS/NZS och övriga under sina egna namn, och ett bibliotek vars profiler inte anger någon — ett företags egna — under sitt eget namn. Ett bibliotek på den här datorn kan ställas in på vilken standard det ska visas under (**Visas under**, bredvid dess lista).

Väljarna listar projektets egna profiler först, därefter varje standard under sin rubrik. Knapparna överst i listan döljer eller visar en standard; ditt val sparas på den här datorn för alla projekt (även i **Arkiv → Inställningar → Språk och nya projekt**).

![Väljaren grupperad efter standard, med sina knappar](shots/profile-picker-standards.webp)

Ett projekt sparar bara de profiler dess typer använder, aldrig ett helt bibliotek, så ett bibliotek du har tynger inte projektfilen. Vilka standarder ett projekt erbjuder väljer det självt: **Standarder i det här projektet** under biblioteken bockar av de standarder dess väljare visar; de profiler som redan finns i projektet ligger kvar. **Arkiv → Inställningar → Språk och nya projekt** väljer vilka standarder ett nytt projekt börjar med (alla standarder, om du inte väljer).

![De standarder ett projekt erbjuder](shots/profile-project-standards.webp)

![De standarder ett nytt projekt erbjuder](shots/prefs-profiles.webp)

Lapin skickar inte med AISC Shapes Database: AISC tillåter utvecklare att inkludera den endast under ett eget licensavtal som ett MIT-program inte kan föra vidare. Ladda ner den från AISC och importera den med **Tabell…**: dess kolumner känns igen automatiskt.

## Egenskaper

Utifrån en profils mått beräknar Lapin dess area, Iy, Iz, elastiska och plastiska böjmotstånd, tröghetsradier, huvudaxlar och deras vinkel (vinkelstål, Z-profiler, varje osymmetrisk kontur), vridstyvhet It samt välvningskonstant Iw där en formel finns, massa per meter från materialets densitet och målningsarea per meter. De stämmer överens med publicerade tabeller inom cirka 1 % (It och Iw för valsade I-balkar inom 3 %; Iw för en U-balk med lutande flänsar endast inom 20 %). En godtycklig kontur saknar It och Iw om inte filen anger dem.

De värden en fil anger behålls och visas bredvid Lapins. En skillnad över 2 % (area, massa), 3 % (tröghetsmoment, böjmotstånd) eller 10 % (It, Iw) markeras och hamnar på importens kontrollista; en hel kolumn som avviker med en tiopotens anges ha en annan enhet.

![Ett filvärde som skiljer sig från Lapins](shots/profile-check.webp)

## Importera en tabell

**Tabell…** läser en CSV eller XLSX med en rad per profil. Varje kolumns innebörd och enhet gissas utifrån dess rubrik på engelska, rumänska, tyska eller franska (h, d, Höhe, hauteur, înălțime; tw, s, Stegdicke; A, Iy, Wel, Wpl, It, Iw, G, kg/m…), inklusive enheter (mm, cm, in, cm², cm⁴, in⁴, ×10³ cm⁶, lb/ft). En tabell med Ix utan Iz läses på amerikanskt vis, med x som styv axel och i tum. Rätta det som blivit fel i dialogrutan; Lapin kommer ihåg ditt val för nästa fil med samma upplägg.

![En tabells kolumner matchade](shots/profile-table.webp)

En rads sort hämtas från dess typkolumn (W, HP, UPN, HSS, PIPE…) eller dess namn; för övriga väljer du sorten i dialogrutan.

## IFC

**IFC…** läser varje profildefinition ur valfri IFC-fil: ett bibliotek, eller en modell från Tekla, Revit eller ArchiCAD, där de profiler elementen använder är namngivna efter sina typer. I-, osymmetriska I-, U-, T-, L-, C-, Z-, hål-, rektangel-, cirkel- och ellipsprofiler behåller sin sort och sina mått; godtyckliga, sammansatta och härledda profiler blir konturer. De mekaniska egenskaperna i `Pset_ProfileMechanical` (och IFC2x3:s profilegenskaper) följer med; exportörer är oense om enheter och vilken axel som är Y, så Lapin avgör båda utifrån geometrin. Centrumlinje- och trapetsprofiler utelämnas med ett meddelande om detta.

![Profiler lästa från en IFC-fil](shots/profile-ifc.webp)

**IFC** och **CSV** under listan exporterar det valda biblioteket (eller projektets profiler) som ett IFC4-profilbibliotek eller en tabell som Lapin läser tillbaka.

Balkar, pelare och stålelement skrivs i modellens IFC med sin parametriska profil (`IfcIShapeProfileDef`, `IfcLShapeProfileDef`, …, rektanglar och cirklar), med profilens namn och `Pset_ProfileMechanical`, så att andra verktyg ser en IPE 300 och inte en polylinje. Konturer, Σ- och kantbockade Z-profiler förblir godtyckliga profiler; en del som skärs av en annan behåller den solid den är.

## En kontur som profil

Rita tvärsnittet med Ritverktyg som slutna polylinjer och cirklar (de som ligger inuti en annan blir dess hål), markera dem och klicka på **Från markeringen**, eller läs in en tillverkares ritning med **DXF…**. Namnge den, välj dess material och bibliotek och spara den. Det är så strängpressade aluminium- och PVC-profiler, prefabricerade betongelement och träprofiler kommer in: samma samling, med eget material och egen densitet.

![En ritad kontur gjord till profil](shots/profile-outline.webp)

**Rita dess kontur** gör det omvända: den valda profilens kontur ritas som slutna polylinjer i den aktuella vyn, så att Studio kan extrudera eller svepa den.

**Rita en profil…** öppnar tvärsnittet på skissytan: ett eget blad i millimeter där tvärsnittets axlar är ritade som hjälplinjer. Rita utsidan och dess kammare som slutna former med Ritverktygen i fältet (Rektangel, Polylinje, Cirkel, Linje och Båge ände mot ände, Förskjut, Avrunda, Trimma…), flytta punkter med deras handtag och måttsätt och begränsa skissen som vilken skiss som helst; kurvor läggs som korta raka segment. Formuläret bredvid innehåller profilens namn, material och bibliotek, startformerna (en rektangel, ett hålrum, en T-, vinkel- eller U-profil) med de mått du anger, en kammare tillagd i mitten, dess storlek och area, samt punkterna för utsidan eller en kammare i millimeter som du kan skriva över. **Slutför skiss** skapar profilen (en kontur som korsar sig själv eller en annan, eller som lämnats öppen, nekas med orsak och skissen hålls öppen) och går tillbaka till biblioteken för att namnge och spara den som vilken kontur som helst; **Avbryt** går tillbaka utan att spara. En produkt utan Studio behåller tvärsnittsredigeraren i dialogrutan. **Redigera dess kontur…** öppnar en befintlig profil i samma skiss (avslutad oförändrad förblir den exakt som den var): sparad igen under sitt namn markeras projektets kopia som nyare, och **Uppdatera från biblioteket** för över den till varje typ och varje utfackningsväggsdel som använder den. Utvalda vertikal- och horisontalposter kan få en egen profil, vriden, justerad och förskjuten: se [Väggar](walls.md).

![Ett tvärsnitt på skissytan: en rektangel med en kammare, och formuläret bredvid](shots/profile-editor.webp)

## Använda en profil

I **Stål → Ståltyper**, **Konstruktion → Konstruktionstyper** (pelare och balkar) och ramhallens profiler väljer du **Från ett profilbibliotek…** och skriver för att söka.

![Väljaren söker i alla bibliotek](shots/profile-picker.webp)

Profilen kopieras in i projektet och typen behåller den. Kropparna är lätta med skarpa hörn på varje detaljnivå utom en: en vy i **LOD 400** (en plan, sektion, elevation, ett ritningsblad eller en 3D-vy) ritar det verkliga tvärsnittet med hålkälar, tåradier och lutande flänsar. Exporter och markering behåller den skarpa kroppen, men mängder, vikter, mängdavtagningar, listan över Ståldelar och kalkyler använder tvärsnittets verkliga area (en IPE 300 är 53,81 cm², inte den skarpa konturens 51,88); ett tvärsnitt utan radier ändrar inget.

![En stålbalk och pelare i en 3D-vy vid LOD 400: hålkälar ritade](shots/profile-real-section.webp)

På andra ställen ger profilen det som det verktyget kan använda: vägglister, spår och grundmurar tar dess utsida som en 2D-profil (**Från ett profilbibliotek…** i deras lista), och utfackningsväggars vertikal- och horisontalposter samt dörr- och fönsterkarmar och bågar tar dess verkliga kontur, inklusive hål, längs varje del, med dess bredd och djup; profilens x pekar tvärs över delen (mot glaset på en karm eller båge) och dess y ut ur byggnaden. **Enkel** tar bort konturen och behåller storleken.

![Utfackningsväggars vertikal- och horisontalposter från en aluminiumprofil](shots/profile-real-mullions.webp)

![Ett fönsters karm och båge från samma profil](shots/profile-real-frame.webp)

Ett bibliotek kan ändras efter att du använt det. En projektprofil som skiljer sig från den med samma namn i sitt bibliotek markeras med **nyare i biblioteket**; **Uppdatera från biblioteket** ersätter den och varje typ som använder den följer efter, i ett enda ångra-steg. Inget ändras förrän du ber om det. Projekt skapade tidigare behåller sina typer som de är.
