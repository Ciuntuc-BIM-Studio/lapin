---
title: Arbeta på en CDE-server
order: 126
summary: Logga in på kontorets CDE-server (Atrium Server, till exempel cde.lapinbim.com), klona ett projekt, spara ditt arbete till servern och hämta andras, håll ärenden i synk, anslut en AI-klient via serverns adress eller med en åtkomsttoken, och hantera konton och projekt som administratör.
---

En CDE-server samlar kontorets projekt på ett ställe: varje sparning med författare och anteckning, versionerna och leveranstaggarna, medlemmarna i varje projekt och deras roller, samt ärendena (BCF-topics) som alla svarar på. Lapin arbetar mot den från både skrivbordsappen och webbläsaren. Företagets server finns på **cde.lapinbim.com**; ditt kontor kan köra sin egen, Atrium Server, som är kostnadsfri.

Det finns ingen självregistrering: serverns administratör skapar ditt konto och ger dig ett första lösenord, som du ändrar efter att du loggat in.

## Logga in

**I webbläsaren**, öppna serverns adress. Startskärmen ber om din e-postadress och ditt lösenord. Att stänga fliken loggar ut dig; en omladdning behåller dig inloggad.

**På skrivbordet**, öppna **Arkiv → Samarbeta → Samarbeta…**, välj **Server**, skriv in serverns adress och logga in. När servern erbjuder det öppnar **Logga in med webbläsaren** serverns egen inloggningssida i din webbläsare: kontrollera att adressfältet visar din server, logga in där och ge Lapin behörighet; lösenordet skrivs på serverns sida och når aldrig Lapin, och Lapin fortsätter av sig självt när webbläsaren kommer tillbaka (**Avbryt** slutar vänta). Formuläret för e-post och lösenord finns kvar bredvid. Appen sparar inloggningen till nästa gång på den här datorn, aldrig i projektet.

När du är inloggad sätter **Ändra lösenord…** ditt eget lösenord; dina övriga inloggningar avslutas.

## Projekt och deras sidor

I webbläsaren listar startskärmen de projekt du är medlem i, med din roll i varje:

- en **Läsare (Viewer)** tittar, behåller kopior och kommenterar ärenden;
- en **Redigerare (Editor)** sparar även till servern samt skapar och ändrar ärenden;
- en **Ägare (Owner)** gör allt och hanterar projektets medlemmar och regler.

En projektsida visar historiken för dess huvudlinje (vem som sparade, när, med vilken anteckning, samt de versioner och leveranstaggar som skapats från varje sparning), pågående grenar, **Aktivitet**, **Medlemmar** och **Regler**.

På skrivbordet visar Arkiv → Samarbeta → Samarbeta… Publicering, Aktivitet och Regler för det projekt som filen är ansluten till.

En **leveranstagg (issue tag)** är en leverans skapad med **Hantera → Leverera…** (dess revision, status, behållare och filer) när den väl ligger på servern; den ändras aldrig.

**Aktivitet** listar, med det senaste först, sparningarna till servern, versionerna och leveranstaggarna, inlämningarna och deras beslut, samt varje ändring i ett ärende: vem som skapade det, kommenterade, ändrade status eller tilldelade det. **Mer** läser in äldre poster.

**Medlemmar**: ägare lägger till någon som har ett konto på servern (via e-postadress), ändrar en roll eller tar bort en medlem. Ett projekt behåller alltid minst en ägare.

**Regler** (ägare ändrar dem; övriga läser dem):

- vem som sparar till huvudlinjen: redigerare och ägare, eller endast ägare;
- vem som skapar leveranstaggar direkt: endast ägare, eller redigerare och ägare;
- vem som godkänner inlämningar: endast ägare, eller redigerare och ägare;
- vem som kommenterar ärenden: alla, inklusive läsare, eller redigerare och ägare;
- vem som stänger ett ärende: dess författare och ägare, eller alla som får ändra det;
- om **Löst** kräver en kommentar som förklarar hur det löstes.

## Klona, spara till server, hämta senaste

**Klona för att arbeta vidare** hämtar projektet med dess historik. I webbläsaren bor kopian i webbläsaren tills du sparar till servern; på skrivbordet hamnar den i en ny fil.

**Arkiv → Samarbeta → Spara till server…** ber om en kort anteckning och skickar ditt arbete. Statusfältet säger **Inte sparad till servern** medan du har arbete som servern inte har fått; ett klick öppnar Spara till server.

**Arkiv → Samarbeta → Hämta senaste från servern** tar in de andras sparningar i ditt projekt, i ett enda ångersteg.

**Öppna senaste, skrivskyddad** (i webbläsaren) öppnar den senaste sparningen för granskning: inget går tillbaka till servern. Varje sparning kan även laddas ned som en `.lapin`-fil eller som dess IFC-kopia.

## När två personer har sparat

Om någon sparade till servern efter att du senast hämtade det senaste nekas din sparning och **Arkiv → Samarbeta → Samarbeta…** öppnas med alternativen:

- **Behåll mitt arbete som en gren** skickar ditt arbete till servern som en pågående gren (namngiven efter dig och datumet) och tar sedan ditt projekt till serverns senaste läge;
- **Kassera mina commits** tar ditt projekt till serverns senaste läge; dina commits ligger kvar i filen som en lokal gren.

## Ärenden

I ett projekt vars fjärrplats är en CDE-server visar **Hantera → Modellanmärkningar…** serverns ärenden. Anmärkningarna i projektet och ärendena på servern är samma poster, synkroniserade via sitt GUID; servern är referensen, och projektet sparar en kopia för arbete offline.

**Synkronisera ärenden** (i anmärkningsdialogen) hämtar det som har ändrats på servern (i ett enda ångersteg) och skickar det du har ändrat. I Arkiv → Samarbeta → Samarbeta… heter knappen **Synkronisera ärenden och dokument**: den synkroniserar även projektets [referensdokument](reference-documents.md) med serverns (servern är facit, fält för fält, den som skriver sist vinner; filer över projektets storleksgräns stannar på servern och hämtas när de öppnas). Spara till server och Hämta senaste synkroniserar också ärendena och dokumenten. En server som inte lagrar referensdokument talar om det och inget annat händer.

- Två personer som ändrar **olika fält** i samma ärende (den ena prioriteten, den andra beskrivningen) behåller båda sin ändring.
- När två personer ändrar **samma fält** vinner den som synkroniserar sist. Aktivitet visar vem som ändrade vad.
- En ny kommentar går till servern före en statusändring, så **Löst** hittar kommentaren som förklarar den.
- Ett ärende du tar bort raderas på servern när din roll tillåter det (ägare); annars kommer det tillbaka vid nästa synkronisering.

Det din roll inte tillåter är utgråat:

- läsare skapar inte ärenden; en läsare som tilldelats ett ärende ändrar bara dess status;
- redigerare ändrar de ärenden de skapat eller är tilldelade;
- endast ärendets författare eller en ägare stänger det (om inte projektets regler låter vem som helst som får ändra det stänga det);
- endast ägare tar bort ärenden.

De typer, statusar, prioriteter och etiketter som erbjuds är projektets egna på servern, och **Tilldelad till** listar projektets medlemmar. När servern nekar en ändring talar den om varför (till exempel *Säg hur det löstes: lägg till en kommentar och sätt sedan Löst.*): ett värde din roll inte får sätta återställs till det servern har; en status som väntar på sin kommentar stannar i ditt projekt tills du lägger till kommentaren och synkroniserar igen.

## Publicering

På en CDE-server går en leverans från Lapin till servern på två sätt, båda från slutet av **Hantera → Leverera…**, under **På CDE-servern**. I båda fallen sparas projektet till servern först, så leveransen följer med en sparning som servern håller; de filer projektet sparar (PDF:erna, följesedeln, IFC-filen när den behålls) följer med.

- **Skicka in för godkännande** ber en godkännare att publicera leveransen. Den väntar i projektets **Inlämningar** tills en godkännare godkänner den (servern skapar då dess leveranstagg) eller avslår den. Redigerare och ägare skickar in.
- **Skapa leveranstaggen nu** lägger ut leveranstaggen på servern direkt, utan godkännande, där projektets regler tillåter det (ägare som standard). På en mapp-fjärrplats är detta det enda sättet.

En WIP-leverans stannar i projektet: leverera till Shared eller Published för att lägga den på servern.

När projektet har IDS-filer kontrolleras de före **Skicka in för godkännande**, och en underkänd specifikation stoppar inlämningen om du inte anger varför: se [IDS-kontroller](ids.md).

Att leverera samma ritningar igen skapar en **ny revision av samma leverans** (Leverera… föreslår det: **Leverera som** → *Ny revision av leverans #n*, revisionen efter dess senaste): inlämningen och leveranstaggen bär den leveransens nummer och identitet, `#1 P01`, sedan `#1 P02`. När den senare revisionen har publicerats flyttas den tidigare Published-revisionen till **Archived**. **Ny leverans** ger dokumenten ett nytt nummer i stället.

Projektets sida (i webbläsaren) och **Arkiv → Samarbeta → Samarbeta… → Publicering** (på skrivbordet) har följande flikar:

- **Behållare**: ISO 19650-behållarna. **WIP** listar pågående grenar; **Shared** och **Published** listar leveranstaggarna med revision, status, datum och vem som levererade dem (**godkänd** när den gick via kön); en Published-revision går till **Archived** när samma leverans publiceras igen i en senare revision. **Öppna** öppnar en revision skrivskyddad; **.lapin** och **IFC** laddar ned den; **filer** listar de levererade filerna, var och en för nedladdning. En leverans av filer inlämnade från disk är märkt **Filer från disk**: den har ingen egen modell, så dess **IFC** är den IFC-fil den levererade (ingen alls om den inte levererade någon IFC), aldrig projektets modell. **Gruppera efter mapp** (när servern lagrar referensdokument) grupperar varje behållares poster efter mappen för deras roll: rollen läses från ISO 19650-namnet (det sjätte fältet, som i `PRJ-ORG-ZZ-XX-DR-A-0001`) och mappas genom projektets mapp- och typinställningar (Dokument → Mappar och typer); en roll som ingen mapp tar hamnar under *Övrigt*.
- **Dokument**: projektets referensdokument, direkt på servern, utan att öppna projektet (endast i webbläsaren, och endast när servern lagrar dem). Samma mappar, lista och formulär som Hantera → Referensdokument…: släpp filer för att ladda upp dem, redigera ett dokuments fält, bifoga eller ta bort filer, ersätt eller dra tillbaka ett, bocka av intygets checklista. En fil läses in i bakgrunden (dess text, en IFC-fils huvud): dokumentet säger *Läser filerna…* tills det är klart. Läsare läser; redigerare lägger till och ändrar de dokument de lagt till; ägare ändrar vilket dokument som helst, tar bort dokument och redigerar mappar och typer. Om någon ändrade dokumentet samtidigt läses det in igen och du gör din ändring på nytt.
  - **En referensmodell** (en IFC- eller .ifczip-fil från en konsult, vanligen av typen *Model*) visar vad servern läste av den (dess schema, programmet som skrev den, dess IFC-projekt) och, när projektets IDS-regel är på, dess **IDS**-antal; **Visa rapporten** listar varje specifikation som inte klarar kontrollen med dess element. **Öppna i visare** öppnar den i webbläsarens 3D, skrivskyddad, som ett eget projekt: varje element som filen har det. **Öppna med projektet** öppnar projektets senaste commit skrivskyddad och länkar in modellen i det (en skrivskyddad länk, ritad i vyerna och i 3D: se [Länkar](import-export.md#links)). Inget går tillbaka till servern; Spara behåller en kopia på den här datorn. En list längst ned till vänster namnger modellen och öppnar dess IDS-rapport bredvid 3D-vyn; × stänger listen.
- **Inlämningar**: kön, väntande först (**Visa** väljer övriga: godkända, avslagna, tillbakadragna, alla). **Skicka in filer…** (redigerare och ägare) lägger in ett annat programs ritningar och modeller i kön, precis som Lapins egna leveranser: **Välj filer…** väljer PDF:er, DXF:er och IFC:er från den här datorn, därefter **Revision** (`P01`, `C01`…), **Behållare** (Shared eller Published) och dess **Status** (S1–S7, eller A1–A9, B1–B9, CR), **Leveransnummer** (tomt för nästa nummer) och en **Anteckning**; **Skicka in för godkännande** skickar dem. Filerna behåller sina namn. Leveransen de blir namnger projektets senaste commit på servern, så ett projekt behöver först en sparning till servern. De går igenom samma kontroller (en PDF:s eller DXF:s ritningar, varje fils namn mot namnregeln, IFC-filerna mot projektets IDS-filer, inte projektets egen modell) och samma spärr och godkännande; kön märker dem **Filer från disk**. Klicka på en för dess commit, dokument, filer och **spärr**: de öppna ärenden som stoppar den. Ett ärende knyts till ett dokument med en referenslänk `lapin-document:<document name>`, som Lapin sätter självt: en anmärkning gjord med en ritning framme knyts till den ritningens dokument, och anmärkningsdialogen visar, lägger till och tar bort en anmärknings dokument (se [Anmärkningar](cde.md)); Synkronisera ärenden skickar kopplingarna till servern. Utan dokument stoppar varje öppet ärende med prioriteten Kritisk den. Klicka på ett ärende i spärren för att öppna det i Modellanmärkningar (i det här öppna projektet, efter Synkronisera ärenden).
  - **Godkänn** (med en valfri anteckning) skapar leveranstaggen; de lösta ärenden som är knutna till inlämningen stängs. Medan spärren är röd är det bara en ägare som godkänner, genom att markera **Godkänn trots öppna ärenden** och skriva en anteckning: åsidosättandet och dess anteckning sparas.
  - **Avslå** kräver en orsak.
  - **Dra tillbaka** hör till författaren.
  - Det din roll och projektets regler inte tillåter är utgråat; författaren godkänner inte sin egen inlämning (om de inte är projektets enda ägare).
- **Överlämningsdiff**: välj två levererade revisioner och klicka på **Jämför**: de dokument som lagts till, tagits bort, ändrats (annan fil) och är oförändrade mellan dem, samt hur många modelldelar som ändrats. **Exportera till XLSX** skriver överlämningsrapporten med denna diff.
- **Projektinformation** (när servern lagrar den; se [Projektinformation](#project-information) nedan).
- **Register** (när servern kontrollerar dokument): projektets dokumentförteckning/register. Ägare **Importerar ett register (CSV eller XLSX)…**: dess första rad namnger kolumnerna, koden (obligatorisk: `code`, `document`, `cod`…), titeln, förväntad revision och eventuella värden som ritningshuvudet måste visa (`client`, `beneficiar`…). Fliken visar dokumenten, vilka kolumner som lästes och **importvarningarna** (en rad utan kod, en kod som förekommer två gånger). Att importera igen ersätter det; **Ta bort** tar bort det. Medlemmar läser det.

**Överlämningsrapport (XLSX)** skriver en Excel-arbetsbok för det här öppna projektet: ett blad **Report** (projekt, server, när, av vem, antalen), **Issues** (nummer, titel, typ, status, prioritet, tilldelad till, förfallodatum, etiketter, datum och författare, kommentarer), **Comments**, **Journal** (varje ändring av ärendena på servern: vem, när, det gamla och det nya värdet) och, från Överlämningsdiff, bladet **Handover diff**. Lapin skriver den självt; den öppnas i Excel, LibreOffice och Numbers.

## Projektinformation {#project-information}

Servern lagrar en post för **projektinformation** per projekt, med samma fält som Lapins **Hantera → Projektinformation…**: projektets namn, nummer och skede, beställaren, tomten/platsen och dess lov, projektören, de personer som skriver under och projektets egna parametrar. **Spara till server**, **Hämta senaste** och **Synkronisera ärenden och dokument** synkroniserar den med projektet som är öppet i Lapin, fält för fält: ett fält ändrat i Lapin går till servern, ett fält ändrat på servern kommer till Lapin (ett ångersteg), och när två personer ändrade samma fält vinner den som sparade sist. En synkronisering som hämtar fält från servern är inte en ändring att spara på nytt. Vid en första synkronisering behålls serverns värden och Lapin skickar bara de fält som servern saknar.

Fliken **Projektinformation** under Publicering (i webbläsaren, och i **Arkiv → Samarbeta → Samarbeta… → Publicering** på skrivbordet) visar posten:

- **Fälten**: läsare läser dem; redigerare och ägare ändrar dem och klickar på **Spara**. Bara de fält du ändrade skickas. Om någon ändrade posten samtidigt läses den in på nytt, dina ändringar ligger kvar i formuläret och du sparar igen. På skrivbordet tar det öppna projektet emot ändringen direkt.
- **Öppna förslag**: värden som Archicad ([Skicka till Atrium](archicad.md#send-to-atrium), eller [skriptet Archicad till Atrium](archicad-to-atrium.md)) eller en uppladdad IFC-modell föreslår till projektet. Varje ändring visar det aktuella värdet och det föreslagna. Ägare kryssar i de värden som ska tas över och klickar på **Tillämpa markerade värden**; ägare och den som skapade förslaget kan **Avfärda** det. Ett nyare förslag från samma källa ersätter det öppna.
- **Från modellerna**: det Archicad eller IFC-modellerna angav som inget fält tar emot (en beskrivning, nyckelord, platsens namn…), skrivskyddat.

Projektets egna parametrar listas; du ändrar dem i Lapin.


En CDE-server såsom cde.lapinbim.com kontrollerar varje PDF- och DXF-ritning som en inlämning levererar, vilka ofta kommer från andra verktyg, så snart den lämnas in. Endast **fel** stoppar godkännandet; varningar och anmärkningar visas.

- **V1**, namn och revisioner: filens kod matchar projektets namnregel och finns i registret; dess revision är inlämningens och registrets, och går inte bakåt; ritningshuvudets ritningsnummer och revision stämmer med filnamnets.
- **V2**, ritningshuvudet: hittat, dess obligatoriska fält finns där, revision, skala och datum skrivna som sådana, datumet inte i framtiden, och de värden registret eller inställningarna förväntar sig. En sida utan text (en skanning) kan inte läsas.
- **V3**, en tom ritning, eller ritningen förskjuten utanför sidan vid utskrift.
- **V4**, en platshållare: en ritning som innehåller föga mer än ett kryss.
- **V5**, ett annat projekts ritning: dess ritningshuvud namnger ett annat projekt, projektkod eller projektnummer, eller ett nyckelord från ett annat projekt finns på sidan.

Efter **Skicka in för godkännande** väntar Hantera → Leverera… på kontrollerna och visar vad de hittade. I **Inlämningar** visar en inlämning **Kontroller:** och antalen i kön och, när den öppnas, kontrollerna bredvid spärrens ärenden och rapporten: varje fil, vad som är fel med hela filen, sedan dess fel, varningar och anmärkningar, var och en med sin sida. **sida n** visar sidan med varje fynd ritat över den som en ruta märkt med sin kod; peka på en ruta för vad den säger; **−** och **+** zoomar. En DXF visas som sin sida med det ritningshuvud servern läste, inte sin ritning.

När kontrollerna hittar fel, rätta filen och skicka in på nytt; eller, när registret eller kontrollinställningarna var fel, korrigera dem och klicka på **Kör kontroller igen** (författaren eller en godkännare, medan inlämningen väntar): inlämningen kontrolleras på nytt med dem. En ägare kan fortfarande godkänna med **Godkänn trots felen** och en anteckning, precis som för öppna ärenden.

**Regler → Dokumentkontroller** (ägare ändrar dem; övriga läser dem):

- **Namnregel**: ett reguljärt uttryck som hela koden måste matcha, såsom `(?<project>EL24)-[A-Z]{3}-L2-[A-Z0-9]{2}-[A-Z]{2}-[A-Z]-\d{4}` (gruppen `project` är kodens projektfält). **Testa en kod** säger direkt om en kod matchar.
- **Projektkod**, **Projektnummer**, **Projektnamn**: vad V5 jämför med; **Nyckelord för annat projekt**, ett per rad (ett tidigare projekts kod eller ort).
- **Förväntade värden**: rader med `field = value` som varje ritnings ritningshuvud måste visa (registrets kolumner har företräde framför dem).
- **Ett datum i framtiden efter** så många dagar; **Körda kontroller**: V1 till V5, var och en på eller av.
- **Ritningshuvud**: *Hittas via sina etiketter* (standard: DRAWING NO, TITLE, REVISION, DATE, SCALE, PROJECT samt deras rumänska former), eller *Beskrivet här*: ett fast område i ett hörn av sidan (dess storlek och marginaler i mm) och fälten, vart och ett med sin typ, de etiketter det skrivs ut efter, om det är obligatoriskt, dess zon i området och de DXF-attribut som ger det.

**Spara kontrollinställningar** skickar dem; ett värde som servern inte godtar anges bredvid sitt fält. Aktivitet visar varje körning av kontrollerna med vad de hittade.

## IDS på servern

En server som erbjuder det (Atrium Server från W6b, såsom cde.lapinbim.com) kontrollerar också varje inlämnings modell mot projektets **IDS-filer** (buildingSMART IDS 1.0, se [IDS-kontroller](ids.md)): den IFC-kopia Lapin sparar vid varje commit, och varje `.ifc`- eller `.ifczip`-fil som inlämningen levererar.

**Publicering → IDS på servern** listar projektets IDS-filer med titel, version, IFC-versioner, hur många specifikationer de innehåller, vem som laddade upp dem och när. Ägare klickar på **Lägg till en IDS-fil…** (en fil med samma namn ersätter den som finns där) och papperskorgsknappen för att ta bort en; övriga läser dem. Nedladdningsknappen sparar en kopia; listknappen öppnar filens specifikationer: vad var och en gäller och vad den kräver. En fil som inte är IDS 1.0 avvisas, med varje problem servern hittade och dess radnummer.

Med ett projekt öppet (Arkiv → Samarbeta → Samarbeta…) har ägare också **Lägg detta projekts IDS-filer på servern**: det listar de IDS-filer som lagras i projektet (Hantera → IDS…), var och en som **Ny** på servern, **Samma** som en där, eller **Ändrad** (en fil med det namnet på servern med annat innehåll). Kryssa i de som ska skickas och klicka på **Kopiera markerade filer**; att ersätta en ändrad fil bekräftas först. Varje fil går för sig: en som servern avvisar visar sina problem bredvid sig, och de andra skickas ändå. Det omvända, **Hämta serverns IDS-filer till detta projekt**, finns i Hantera → IDS… (redigerare och ägare).

**Regler** har två brytare (ägare ändrar dem): **IDS-filer körs vid varje inlämning**, och **En underkänd IDS-specifikation stoppar godkännandet** (avstängd är en underkänd specifikation en varning, inte ett fel).

En inlämnings kontroller visar en **IDS**-grupp efter dokumenten: hur många specifikationer som blir godkända och underkända, sedan varje IDS-fil över varje modell, specifikation för specifikation, **Godkänd**, **Underkänd** eller **Hoppades över** (skriven för en annan IFC-version). En underkänd visar vad den kräver, de underkända elementen (GlobalId, klass och namn, kravet, vad elementet har och vad som förväntas; de första 50, och hur många fler), samt **Underkända GlobalId:n**, med en knapp som kopierar dem. Anmärkningar och varningar säger när committen saknar IFC-kopia på servern, eller om en modell inte kunde läsas, var för stor eller tog för lång tid.

Före inlämning sparar **Hantera → Leverera… → På CDE-servern → Kontrollera på servern** (redigerare och ägare) projektet till servern och kör dess IDS-filer där på den committen, och visar samma rapport; inget lämnas in. Det är serverns egen kontroll, den som godkännandet räknar; projektets egna IDS-filer (Hantera → IDS…) körs fortfarande här före Skicka in för godkännande precis som tidigare.

## Kollisionstester på servern

En server med Lapins motor (Atrium Server där driftsättningen har en) kör även projektets **kollisionstester** vid varje inlämning: de tester du har ställt in i Lapin (Hantera → Kollisionskontroll: sökmängderna, hårda tester, fritt-utrymme-tester och håltagningstester med deras toleranser, samt de statusar du gav kollisionerna), körda av samma motor som på skrivbordet, på den commit som lämnas in. Inget ställs in på servern: ändra testerna i Lapin och spara till servern.

En inlämnings kontroller visar gruppen **Kollisionstester på servern**: hur många kollisioner som är öppna, hur många som är **nya sedan föregående körning** (föregående inlämnings körning på en annan commit) och hur många som lösts, följt av varje test med dess antal (ett test som är avstängt visar **kördes inte**). **Visa kollisionerna** listar dem, de nya först: testet och kollisionens nummer, dess status, båda elementen (namn, klass, våning och GlobalId) och hur djupt de skär in i varandra. Knappen bredvid antalen kör testerna igen på servern på den committen (redigerare och ägare); att testa en commit på det sättet ändrar aldrig vad nästa inlämning jämförs med. Vid projektets första körning på servern är varje kollision ny.

**Regler** har ytterligare två rader där servern erbjuder det (ägare ändrar dem): **Kollisionstester körs vid varje inlämning**, och **Nya hårda kollisioner stoppar godkännandet** med **Tillåtna nya hårda kollisioner** (0 som standard). Påslagen gör den att en inlämning med fler nya hårda kollisioner (från hårda tester och håltagningstester, nya eller aktiva: inte de du granskat eller godkänt i Lapin) än tillåtet underkänns i publiceringsspärren, precis som en underkänd IDS-specifikation; en ägare kan ändå godkänna den med en anteckning. Om serverns motor inte kan köra säger kontrollerna det som en varning: den håller aldrig kvar en inlämning.

## Solstudie på servern

Där servern erbjuder det (dess driftsättning har Lapins stadsbyggnadsmodul och en licens för den) kör **Publicering → Solstudie** en solstudie på projektets senaste commit: välj **Dag** (nästa vintersolstånd som standard) och **Klockslag** (lokal tid, `9, 12, 15` eller `9:30, 14`), och klicka på **Kör solstudien** (redigerare och ägare). Servern beräknar skuggorna på marken vid varje klockslag på projektets plats (dess georeferering, Hantera → Plats; Lapins standardplats när den saknar sådan, vilket studien anger), och visar dem som en bild, varje timmes skuggor fyllda från ljust till mörkt, med en tabell för varje klockslag: solens höjd och riktning (azimut från norr) samt skuggornas area. De skapade studierna förblir listade, nyast först; samma dag och klockslag begärda igen på samma commit ersätter sin studie. Licensen är serverns: varje medlem i projektet ser dem.

## Åtkomsttoken och AI-klienter

En AI-klient (Claude Code, Claude Desktop eller en annan klient för Model Context Protocol) kan arbeta med serverns projekt åt dig: läsa referensdokumenten och texten i deras filer, registret, behållarna, inlämningarna och ärendena, och, när du låter den skriva, lägga till och fylla i referensdokument samt kommentera ärenden. Den loggar in antingen **via serverns adress**, genom en inloggningssida på servern i din webbläsare (claude.ai:s kopplingar och andra klienter som loggar in själva), eller med en **åtkomsttoken** som du skapar (Claude Code, skript); den får då ditt kontos roll i varje projekt, varken mer eller mindre. Att godkänna och avslå inlämningar, ersätta, dra tillbaka eller ta bort dokument samt ändra regler eller medlemmar stannar hos människor.

**Åtkomsttoken…** (bredvid **Ändra lösenord…**, på startskärmen i webbläsaren, och i **Arkiv → Samarbeta → Samarbeta…** på skrivbordet, inloggad på servern) listar dina token: namn, omfång, när de går ut och när de senast användes. Den visas när servern erbjuder åtkomsttoken.

För att ansluta en klient:

1. Skriv ett namn för klienten (*Claude Code på kontorsdatorn*: det visas i projektets aktivitet bredvid det klienten ändrade), välj **Endast läsning** eller **Läsning och skrivning**, välj hur länge token ska gälla (30 dagar till ett år; 90 dagar som standard) och klicka på **Skapa token**.
2. Token visas **en gång**. Kopiera den med knappen bredvid; den kan inte visas igen (om du tappar bort den, återkalla den och skapa en ny).
3. Klistra in den **endast i AI-klientens konfiguration**: aldrig i en chatt, ett dokument, ett e-postmeddelande eller ett projekt. Den som har den arbetar på servern som du tills den löper ut eller du återkallar den. För Claude Code visar panelen kommandot att köra, med token inlagd:

   ```sh
   claude mcp add --transport http atrium https://cde.lapinbim.com/mcp --header "Authorization: Bearer <token>"
   ```

Papperskorgsknappen **återkallar** en token: de klienter som använder den stoppas omedelbart. Att ändra ditt lösenord, eller att en administratör inaktiverar ditt konto, återkallar också alla dina token.

### Ansluta en app via serverns adress

Klienter som loggar in själva (claude.ai:s anpassade kopplingar, andra MCP-klienter som följer dess inloggning) behöver ingen token: ge dem serverns MCP-adress, `https://cde.lapinbim.com/mcp` (listan **Anslutna appar** visar den med en kopieringsknapp). I claude.ai: Settings → Connectors → **Add custom connector**, klistra in adressen och anslut.

1. Klienten öppnar **serverns inloggningssida** i din webbläsare. Kontrollera att adressfältet visar din server (`cde.lapinbim.com`) och logga sedan in med din e-post och ditt lösenord. Lösenordet går enbart till servern, aldrig till appen.
2. **Samtyckessidan** visar appens namn, den webbplats din webbläsare återvänder till efteråt (`claude.ai` för claude.ai), ditt konto och vad appen får göra: **läsa** projektens referensdokument, register, behållare, inlämningar och ärenden, och, om den begär det, **ändra** dem (lägga till och fylla i referensdokument, kommentera ärenden). En app som registrerat sig själv är markerad: dess namn är vad den påstår att det är, så gå bara vidare om du startade detta från en app du litar på. En app som körs på den här datorn får också en varning.
3. Klicka på **Tillåt**, **Tillåt endast läsning** (den kan då inte ändra något) eller **Neka**. Din webbläsare går tillbaka till appen, som nu är ansluten.

**Anslutna appar** (i **Åtkomsttoken…**, när servern erbjuder det) listar de appar du anslutit: namn, webbplatsen den återvänder till, dess åtkomst, när du anslöt den och när den senast användes. Papperskorgsknappen **återkallar** en app: den stoppas omedelbart och fungerar igen först om du ansluter den på nytt. Att ändra ditt lösenord, eller att en administratör inaktiverar ditt konto, återkallar också alla dina appar. En app som inte använts på 30 dagar måste logga in igen.

Det klienten ändrar syns i projektets **Aktivitet** precis som vilken annan ändring som helst, märkt som gjord via MCP med tokenets eller appens namn.

Allt som en klient läser skickas till dess modellleverantör: dokumentens text, och de personer som intyg, lagfartsutdrag och avtal namnger. Använd en klient som ditt kontor får skicka sådant till, ge en token **Endast läsning** (en app **Tillåt endast läsning**) om den inte måste skriva, och återkalla den när arbetet är klart. För utvecklare finns verktygen och ett exempel i docs/mcp.md.

## Administration

En serveradministratör ser **Administration** (på startskärmen i webbläsaren; **Arkiv → Samarbeta → Samarbeta… → Administration…** på skrivbordet):

- **Konton**: varje konto med dess projekt. **Skapa konto** skapar ett från en e-postadress och ett namn; servern skapar dess första lösenord och visar det **en gång**: kopiera det och ge det till personen. **Inaktivera** avslutar någons inloggningar och nekar nya (deras projekt, sparningar och ärenden finns kvar); **Aktivera** släpper in dem igen. Nyckelknappen sätter ett nytt lösenord, som visas en gång. **Administratör** ger eller tar bort administratörsbehörigheten (du kan inte ta bort din egen, och inte heller inaktivera dig själv).
- **Nytt projekt**: ett projekt som skapas på servern, med dig som ägare. Öppna dess sida för att lägga till medlemmarna.
- **E-postutkorg**: de e-postmeddelanden servern skriver (en inlämning till dess godkännare, godkännande eller avslag till dess författare, ett ärende till dess nya ansvarige), med deras status. Utskick är avstängt tills serverns administratör anger sina SMTP-inställningar; tills dess väntar breven i utkorgen, och inget går förlorat.

Webbläsaren sparar inget av lösenorden: de visas en gång och försvinner.
