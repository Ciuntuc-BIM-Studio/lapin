---
title: Projektmapp och leveranser
order: 125
summary: Leverera ritningar och modellen enligt ISO 19650, sparade i projektfilen och – när du har en – i en projektmapp, namngivna enligt konventionen, med en följesedel, efter de kontroller ett ritkontor gör.
---

## Projektmappen

**Hantera → Projektinställningar… → Projektmapp** anger den mapp som projektet också levereras till: en mapp på din dator, en nätverksdelning eller en SharePoint- eller OneDrive-mapp som synkroniseras till disk. Mappen är **valfri**: varje leverans och dess filer sparas i själva projektfilen, så ett projekt utan mapp kan ändå göra leveranser, både i skrivbordsappen och i webbläsaren. Lapin ber inte om något konto och pratar inte med någon server: det skriver filer, och det som synkroniserar mappen är kontorets eget system. Sökvägen sparas i projektet, så den följer med filen; en mapp som inte finns på den här datorn ger en varning, inte ett fel. Att ange en mapp kräver skrivbordsappen.

![Projektmapp: mappen, behållarna, namngivningen](shots/project-folder.webp)

Inuti mappen skapar Lapin de fyra ISO 19650-behållarna vid den första leveransen: **WIP**, **Delade**, **Publicerad** och **Archived**. En statuskod föreslår behållare: S0 går till WIP, S1–S7 till Shared, A, B och CR till Published.

## Namngivning

Filer namnges enligt ISO 19650-2: **Projekt-Upphovsman-Volym-Våning-Typ-Roll-Nummer**, följt av status och revision, till exempel `PRJ-ORG-ZZ-00-DR-A-0101_S2_P01.pdf`. I dialogrutan Projektmapp anger du projektkoden, upphovsmannen (ditt kontor), volymen samt standardvåning och standardroll. Resten kommer från projektet:

- en ritnings **våning** är den våning vars planer den ritar (`00` vid ±0,00, `01` ovanför, `B1` nedanför, `ZZ` när den ritar flera eller ingen);
- dess **roll** är dess fackområdes (arkitektur A, konstruktion S, installationer M, mark och anläggning C);
- dess **nummer** är siffrorna i ritningsnumret (`A-101` blir `0101`);
- modellen är `M3`, följesedeln `IE`.

## Kontroller

**Hantera → Kontrollera** kör de regler som ett ritkontor går igenom med blotta ögat före en leverans, över hela projektet. Ett **blockerande** fynd stoppar en leverans; en **varning** kan åsidosättas. Klicka på ett fynd för att gå till ritningen, vyn eller elementet.

![Kontrollera: fynden sorterade per regel](shots/cde-check.webp)

Blockerande: ett ritningshuvud utan nummer, titel eller uppgift om vem som ritade; en vy utan skala; en vy utanför ramen eller över ritningshuvudet; en ritning som har ändrats sedan sin senaste leverans men fortfarande har samma revision; ett ritningsnummer som inte ger något filnummer. Varningar: vem som granskade, datum och skede lämnade tomma; en plan färglagd efter rumsschema, eller med många skrafferingar, utan teckenförklaring; en plan, sektion eller fasad som inte ligger på någon ritning; en situationsplan utan norrpil; element utan våning, utan typ eller material; dörrar och fönster utan littera/tagg; rum utan nummer; obligatoriska IFC-egenskaper (IsExternal, LoadBearing, FireRating på dörrar) lämnade tomma; ett skikt vars tjocklek inte är en av dess materials katalogtjocklekar.

## Leverera

**Hantera → Leverera…** skapar en leverans, sparad i projektfilen och – när projektet har en mapp på den här datorn – även skriven till dess behållare:

![Leverera: ritningarna, revisionen, statusen, kontrollerna](shots/cde-issue.webp)

1. Ge leveransen ett namn, dess **revision** (`P01`, `P02`… under projektering/preliminärt skede, `C01`… när den är avtalsbunden; nästa revision föreslås utifrån den senaste leveransen), dess **status** (`S0`–`S7`, `A1`–`A9`, `B1`–`B9`, `CR`) och **behållare**.
   - **Utfärda som**: när de ritningar, dokument och den modell du markerar är samma som skickades i en tidigare leverans, föreslås leveransen som en **Ny revision av leverans #n** — samma nummer, dess namn och revisionen efter den senaste (`P01` → `P02`; den första avtalsbundna är `C01`), så som ISO 19650 reviderar ett dokument. **Ny utgåva** finns kvar som val, och vilken tidigare leverans som helst kan väljas. En ny revision måste komma efter leveransens senaste revision. På en CDE-server följer revisionen leveransens nummer och identitet, så servern behåller den tidigare Published-revisionen under **Archived** (se [Arbeta på en CDE-server](cde-server.md)).

   ![Leverera som: samma ritning igen, en ny revision av leverans 1](shots/cde-reissue.webp)
2. Markera de ritningar som ska med, modellen som IFC, varje ritning även som DXF (med den **DXF-profil** som valts därunder, se [DXF-exportprofiler](import-export.md#dxf-exportprofiler)), eller alla ritningar i en samlad PDF också. Varje fils namn visas så som det kommer att skrivas. **Ritningsbladen i en publiceringsuppsättning** markerar alla ritningar i ett set på en gång (dess vyer hålls utanför; se [Publiceringsset](sheets.md#publiceringsset)). IFC-filen sparas bara i projektfilen om du markerar **Behåll IFC-filen i projektfilen** (en stor modell tar tiotals MB per leverans); om rutan lämnas omarkerad skrivs den till projektmappen och projektfilen sparar dess namn och hashvärde. **Även till projektmappen** skriver filerna till behållaren också (påslagen som standard när projektet har en mapp). Projektets skriftliga dokument följer med också, vart och ett som PDF och på begäran som DOCX (se [Dokument](documents.md)). **Ta med referensdokument** skickar de dokument som projektet har tagit emot (bygglovsunderlag, tillstånd…) som kopior av sina filer (se [Referensdokument](reference-documents.md#skicka-med-dem-vid-en-leverans)).
3. Kontrollerna körs enligt ditt val. Vid ett blockerande fynd kan leveransen inte genomföras; vid enbart varningar kan du markera **Leverera ändå**.
4. **Utgåva** skapar varje ritning som PDF, IFC-filen och resten, namngivna enligt konventionen, beräknar hashvärde för varje fil (SHA-256), skapar **följesedeln** (en PDF och en CSV: projekt, leverans, datum, revision, status, filerna) samt ett **manifest** (JSON, med varje hashvärde), sparar allt i projektfilen och registrerar leveransen i projektet. Varje utskriven ritning får leveransens revision och status i sitt ritningshuvud och leveransens rad i sin revisionstabell, så som den levererades.
5. I samma steg sparas projektet som en **version** namngiven efter leveransen (se [Filer, versioner och återställning](files.md)), så att en leverans kan öppnas igen, återställas eller jämföras med projektet så som det ser ut nu, och projektet sparas så att inga osparade ändringar lämnas kvar. Dialogrutan visar därefter leveransen så som den gick iväg — dess namn, revision och filer, som var och en kan öppnas — tills du stänger den eller påbörjar en **Ny utgåva**.

![Dialogrutan Leverera efter en leverans: leveransen som den skickades, dess filer](shots/cde-issued.webp)

## Leveranserna i projektfilen

Leveranserna listas längst ned i dialogrutan Projektmapp, med uppgift om hur mycket plats de tar i projektfilen (identiska filer sparas bara en gång, oavsett hur många leveranser som delar dem). Klicka på en leverans för att se dess filer:

![Leveranserna i projektfilen: hur mycket plats de tar, en leverans öppnad med sina filer](shots/cde-issues.webp)

- klicka på en fil för att **öppna** den från projektfilen (skrivbordsappen öppnar den med dess program; webbläsaren laddar ned den), eller **Spara en kopia…**;
- **Ladda ner som zip** ger alla en leverans sparade filer i en enda zip-fil, namngiven efter följesedeln: det du skickar när det inte finns någon delad mapp;
- **Publicera till mapp…** (skrivbordsappen) skriver en tidigare leverans till projektmappens behållare, eller till valfri mapp du väljer: leverera först, välj mapp senare;
- **Ta bort lagrade filer** låter en gammal leverans filer rensas ur projektfilen vid nästa sparning, för att hålla filstorleken nere; leveransens post, filnamn och hashvärden finns kvar;
- **Öppna mapp** visar den behållare dit leveransen skrevs.

## I webbläsaren

CDE-funktionerna fungerar även i webbläsaren: Kontrollera, Leverera, leveransernas filer (öppna, Ladda ned som zip) och båda typerna av anmärkningar. Projektfilen rymmer allt och följer med tillbaka till dig som den fil du sparar. Projektmapp, publicering till den och skanning av den kräver skrivbordsappen.

## Anmärkningar (BCF)

**Hantera → Modellanmärkningar…** lagrar de anmärkningar som gjorts på modellen — dina och en granskares — som BCF-ärenden (BIM Collaboration Format, utbytet för BIMcollab, Solibri, Navisworks och Revit), i projektet, aldrig i IFC-filen. En anmärkning har en titel, en beskrivning, en typ, en status (Öppen, Pågår, Löst, Stängd), en prioritet, en ansvarig person, ett förfallodatum och etiketter; sina kommentarer; samt sina vyer (viewpoints) — 3D-kameran, de markerade elementen, sektionsboxen som snittplan och en ögonblicksbild.

![Anmärkningar: listan med sina filter, en anmärkning med sin ögonblicksbild och kommentarer](shots/remarks.webp)

- **Nytt ärende** skapar en från den aktuella 3D-vyn: kameran som den står, markerade element, sektionsboxen och en bild tagen från vyn. Fyll i fälten och välj **Skapa**.
- **Dokument**: en anmärkning knyts till de dokument den handlar om. Skapas den med en ritning framme (eller en plan eller ritning placerad på ritningar), knyts en ny anmärkning automatiskt till den ritningens dokument — dess namn så som en leverans ger det, till exempel `PRJ-ORG-ZZ-00-DR-A-0101`. Ta bort ett dokument med dess ×, eller lägg till någon av projektets ritningar, skriftliga dokument eller modellen med **Koppla till ett dokument…**. På en CDE-server stoppar en öppen anmärkning knuten till ett dokument inlämningen av det dokumentets nästa revision (publiceringsspärren). Kopplingen sparas som en BCF-referenslänk (`lapin-document:<name>`), så den följer med ut och kommer tillbaka i BCF-filer och serverns ärenden.
- Listan filtreras på text, status, prioritet, ansvarig och **Bara öppna**. Välj en anmärkning för att se och ändra dess fält, läsa kommentarerna och svara i rutan (**Kommentar**; markera **Med 3D-vyn** för att bifoga vyn så som den är till svaret).
- **Visa i 3D** öppnar anmärkningens vy: 3D-vyn flyttas till dess kamera, dess element markeras (de som finns i projektet, via deras IFC GlobalId), och dess snittplan blir sektionsboxen. En kommentar med egen vy har **Visa** bredvid sig.
- **Ta om från 3D-vyn** ersätter anmärkningens vy med vyn som den ser ut nu.
- **Importera BCF…** läser en `.bcfzip`- (BCF 2.1) eller `.bcf`-fil (BCF 3.0): ett ärende som projektet redan har (samma GUID) uppdateras — filens fält vinner, och kommentarer gjorda här som saknas i filen behålls — övriga läggs till. **Exportera alla**, **Exportera öppna** eller **Exportera markerade** skriver en BCF-fil, 2.1 om du inte väljer 3.0, att lämna till granskaren eller lägga i projektmappens Shared-behållare. Ärendena behåller sina GUID:er, så en tur och retur genom ett annat verktyg kommer tillbaka till samma anmärkningar.
- **Listor…** innehåller projektets egna listor: de **Personer** anmärkningar tilldelas (namn, e-postadress, roll) samt de **Typer**, **Statusar**, **Prioriteter**, **Etiketter** och **Skeden** som erbjuds, en per rad (en tom lista för typer, statusar eller prioriteter ger tillbaka Lapins standardlista). **Tilldelad** föreslår då personerna medan du skriver, samtidigt som andra namn fortfarande tillåts, och visar dem med namn. Varje BCF-fil projektet exporterar tar med listorna (BCF 2.1: `extensions.xsd`, namngiven av `project.bcfp`; BCF 3.0: `extensions.xml`), tillsammans med det som dess anmärkningar använder, och **Importera BCF…** lägger till filens nya värden och personer i projektets listor, i samma ångersteg, så att BIMcollab, Solibri och andra erbjuder samma val. **Spara som BCF…** skriver enbart listorna, en BCF-fil utan anmärkningar: importera den i ett annat projekt för att få med samma team.

![En anmärkning öppnad vid sin vy i 3D-vyn](shots/remark-viewpoint.webp)

Ditt namn på det du skriver anges i dialogrutans ruta **Ditt namn** (det sparas på den här datorn).
## Anmärkningar på ritningar

En granskare öppnar en levererad PDF i Acrobat, Bluebeam, Förhandsvisning eller Drawboard och markerar den: klisterlappar, text, överstrykningar och genomstrykningar, pennstreck, rektanglar, cirklar, pilar, moln, stämplar, mått och svar. **Hantera → Ritningsanmärkningar…** läser tillbaka dessa markeringar in i projektet som anmärkningar på ritningen:

![Anmärkningar: listan per ritning, en inläst PDF](shots/cde-remarks.webp)

- **Läs PDF-anmärkningar…** väljer filen. Vilken ritning den hör till hämtas från leveransen (manifestet bredvid filen eller projektets eget register över sina leveranser), annars från filnamnets konvention; när inget passar väljer du ritningen själv. Sidorna i en samlad PDF går till dess ritningar i ordning. Det som hittades visas — sidor, kommentarer, hur ritningen matchades, eventuella varningar — och **Importera** tar in anmärkningarna. Om du läser samma fil igen uppdateras dess anmärkningar i stället för att dubbleras; en anmärkning som du har löst förblir löst. En fil som har bytt namn på vägen matchas ändå: de levererade byten ligger där granskarens fil börjar.
- **Sök igenom projektmappen** (skrivbordsappen) listar de levererade PDF-filerna i Shared och Published, vilka av dem som har ändrats efter sin leverans och om deras anmärkningar har lästs in sedan dess.
- Listan grupperas per ritning och filtreras efter status: **öppen**, **löst**, **stängd**. Ett klick öppnar ritningen med anmärkningen i fokus. Varje anmärkning kan lösas, stängas, återöppnas eller tas bort; en granskares status "Completed" eller "Accepted" kommer in som löst.

![En ritning med sina anmärkningar ovanpå](shots/cde-remarks-sheet.webp)

På ritningen ritas anmärkningarna över papperet på sin plats: konturen i granskningsfärgen, en markör med författarens initialer, texten i ett verktygstips; den som är i fokus har sitt kort med texten, vem och när, svaren och statusen. Knappen i ritningens verktygsfält döljer eller visar dem, och projektbläddraren räknar de öppna bredvid ritningen. De är ett överlägg enbart för skärmen: en ritning skrivs ut och levereras utan sina anmärkningar.

Lapin läser PDF-filen självt, utan något annat program: klassiska filer och sådana som sparats med korsreferensströmmar, inkrementella sparningar (det granskarens program lägger till sist) och text i valfri teckenkodning. En fil som inte kan läsas i sin helhet ger det som går, med en varning. Lapin skriver aldrig in i PDF-filen.
