---
title: Archicad
order: 128
summary: Hämta modellen från en körande Archicad-instans in i Lapin via det kostnadsfria Tapir-tillägget – som nativa element där Lapin återskapar Archicads egna kroppar och som referenser för resten – och skicka Archicads IFC till projektets Atrium-server.
---

**Arkiv → Samarbeta → Archicad: Ta emot…** hämtar elementen från en Archicad-instans som körs på samma dator in i projektet, direkt, utan någon IFC-fil emellan. **Hämta senaste från Archicad** hämtar därefter bara det som har ändrats i Archicad sedan sist, och statusfältet talar om när den ändrades. **Archicad: Skicka till Atrium…** låter Archicad spara en IFC-fil och lägger upp den på projektets server som en referensmodell. Båda finns i skrivbordsappen, inte i Lapin för webbläsaren, och båda kräver att Archicad körs. **Arkiv → Importera → Archicad-biblioteksobjekt…** kräver inte Archicad: det läser biblioteksobjekt (`.gsm`) och gör deras dörrar, fönster, pelare och balkar till projektets typer ([Biblioteksobjekt](#library-parts)).

## Kom igång

Lapin kommunicerar med Archicad via **Tapir**, ett kostnadsfritt tillägg (MIT-licens) som lägger till kommandoanrop i Archicads eget JSON-API.

1. Ladda ned Tapir från dess [utgåvosida](https://github.com/ENZYME-APD/tapir-archicad-automation/releases): version 2.0 eller nyare, för din Archicad (25 till 30), på Mac eller Windows. Installera det enligt anvisningarna på sidan.
2. Öppna Archicad med det projekt du vill hämta.
3. I Lapin, välj **Arkiv → Samarbeta → Archicad: Ta emot…**. Lapin letar efter Archicad-instanser på portarna 19723 till 19744 (en andra Archicad tar nästa port) och listar var och en med dess projekt, version och port.

En Archicad utan Tapir, eller med en för gammal version, listas med uppgift om vad som är fel, och det går inte att ta emot från den förrän det är åtgärdat. Om ingen hittas säger dialogrutan det och länkar till den här sidan.

## Ta emot

Välj Archicad-instans så läser dialogrutan dess modell och anger vad en mottagning skulle göra: elementen per typ, våningarna, hur många som skulle läggas till, uppdateras eller tas bort, och vad som utelämnas. Välj sedan:

- **Våningar**: **Skapa de saknade våningarna** (standard) skapar en Lapin-våning för varje Archicad-våning som projektet saknar och placerar varje element på sin egen; **Bara projektets våningar** lägger allt på de våningar som projektet redan har.
- **Origo**: **Archicads projektorigo** (standard) eller **Archicads utsättningspunkt**, där koordinaterna börjar.
- **Känn igen element** (påslagen som standard): väggar (även bågformade och lutande), bjälklag, tak, pelare, balkar, öppningar och zoner blir nativa Lapin-element där de stämmer överens med Archicads egen 3D-kropp inom 1 mm eller 0,5 %; resten kommer in som referenser. Stäng av den för att ta emot allt som referenser.
- **Georeferera projektet efter Archicads plats** (påslagen som standard): se [Georeferering](#georeferencing).
- **Rita Archicads 2D på varje vånings plan** (påslagen som standard): se [2D-ritningen](#the-2d-drawing).
- **Ta emot som kopia**, visas bara när Archicad-modellen själv skickades från detta projekt: elementen kommer in med egna id:n, vid sidan av de element som redan finns här, som aldrig rörs.

**Ta emot** körs som ett enda ångersteg, med förloppsindikator och en Avbryt-knapp. Rapporten talar om hur många element som kom in som nativa och hur många som referenser, vad som lades till, uppdaterades, var oförändrat och togs bort, vilka våningar som skapades och varför element förblev referenser (till exempel en vägg som Lapin inte kunde bygga upp inom toleransen).

För att behålla den mottagna modellen på servern: ta emot den och välj sedan **Arkiv → Samarbeta → Spara till server**.

### Projektinformationen

En mottagning läser även Archicads **Projektinformation** (Arkiv → Info → Projektinformation…) och för in den i Lapins projektinformation (**Hantera → Projektinformation…**), i samma ångersteg:

- Ett **tomt** fält i projektet fylls i: projektets namn från *Project Name*, dess nummer från *Project Number* (annars *Project Code*, annars *Project ID*), skedet från *Project Status* när det är ett av Lapins skeden (DTAC, PT…; annars är det skedets namn), beställaren och dennes adress, fastighetens/platsens adress (den fullständiga adressen, annars dess rader, ort, län/region, postnummer och land sammanslagna), projektören (Archicads *Company*) med adress, organisationsnummer, telefon och e-post, projektledaren (företagets kontaktperson) och vem som ritade det (*CAD Technician*).
- Ett fält som projektet **redan har** med ett annat värde **skrivs aldrig över**. Rapporten listar det med båda värdena (I Lapin, I Archicad); kryssa i de värden du vill ta och klicka på **Ta de markerade värdena** (ett ytterligare ångersteg).
- Det Archicad anger som inget fält tar emot (projektets beskrivning, nyckelord, platsens namn, egna autotoxter…) sparas separat, skrivskyddat: Projektinformation visar det under **Från Archicad**. Det ersätts vid varje mottagning.

Innan du tar emot anger dialogrutan hur många fält Archicad skulle fylla i och hur många som skiljer sig. Om Archicad har en dialogruta öppen (till exempel dialogrutan Projektinformation) svarar Archicad inte förrän den stängs: Lapin meddelar att Archicad är upptaget, och vilken dialogruta som är öppen; stäng den och försök igen.

Lapin och Atrium Server mappar Archicads fält med samma tabell, så ett värde hamnar under samma fält på båda sidor.

### Georeferering

När projektet ännu inte har någon georeferering (**Hantera → Plats**) hämtar en mottagning Archicads plats (Alternativ → Projektinställningar → Platsinställningar i Archicad):

- Archicads **mätpunkt (Survey Point)**, när den är angiven (kartkoordinater eller ett namngivet koordinatsystem), binder projektet till kartan: öst- och nordkoordinater samt höjd, koordinatsystemet när Lapin känner igen det (Stereo 70, UTM, Lambert-93…; ett annat behåller koordinaterna utan system, och rapporten säger det), och vinkeln mellan projektets X-axel och kartan som vinkel mot geografisk norr. En mätpunkt som är vriden mot projektorigo tas med sin vridning.
- Annars placerar Archicads **latitud och longitud** projektets baspunkt.
- Archicads **orörda standardvärde** tas aldrig över: ett nytt Archicad-projekt ligger i Budapest (longitud 19,05477, latitud 47,5597) med mätpunkten i origo och inget koordinatsystem, vilket inte säger något om din modell.

Ett projekt som redan är georefererat behåller sin egen. Dialogrutan talar före mottagningen om vad den skulle göra med Archicads plats; avmarkera **Georeferera projektet efter Archicads plats** för att lämna projektets plats orörd. **Origo: Archicads mätpunkt (Survey Point)** flyttar modellen till mätpunkten endast när den inte är vriden; med en vriden mätpunkt bör du ta emot från projektorigo (projektets plats bär då vridningen).

### Vad som blir nativt

- **Väggar**: raka väggar, enkla och sammansatta; **bågformade** väggar (på sin båge, med Lapins axel som den koncentriska bågen genom kärnans mitt) och **lutande** väggar (som lutar som sin kropp), när de saknar dörrar eller fönster. En vägg som Archicad **beskär under ett tak** behåller sin ovankant så som Archicads kropp har den: dess egna övre plan, lutande längs med den (en gavel) eller tvärs över den (under en takfot), varje skikt i en sammansatt vägg under sitt eget, skuret tvärs över sin tjocklek så som Archicad skär det; den behåller sin höjd, och planen tar bort det som sticker ovanför dem. Väggar kommer in **ihopkopplade där de möts** så som Archicad lämnar dem: en vägg som stöter mot en annan väggs yta kopplas till den med varje skikt avslutat där skarven skär hela väggen (Archicads egna kroppar slutar så, vinkelrätt mot den andra väggens yta), och väggar ritade ände mot ände i ett hörn kopplas så som Archicad vrider hörnet (den ena löper vidare till hörnet, den andra stannar vid dess yta); en sammansatt vägg ritad ände mot ände, vars skikt Archicad låter svänga vart och ett på sitt sätt (teglet ut till hörnet, putsen strax innan), behåller varje skikts ändar så som Archicads kropp har dem, utan koppling. En bågformad vägg jämförs med Archicads kropp som två fasetteringar av en och samma båge: Archicad ritar bågen i plana fasetter, Lapin i sina egna finare fasetter, och kontrollen tar hänsyn till hur mycket fasetterna i Archicads kropp avviker från bågen (en kropp som inte följer bågen får inget spelrum). En vägg som lutar olika på sina två sidor (Archicads Trapez-profil), en polygonal vägg eller en vägg med komplex profil förblir en referens. En sammansatt vägg blir en väggtyp med sina skikt. Typen behåller den sammansatta väggens Archicad-GUID: en senare mottagning hittar den via detta, och när den sammansatta väggen har ändrats i Archicad (dess skikt, deras material, dess namn) uppdateras typen på plats och dess väggar byggs om på den och mäts på nytt, i stället för att en ny typ skapas. Ett byggmaterial som döpts om i Archicad döper om sitt Lapin-material på samma sätt.
- **Bjälklag**: med sina hål; ett sammansatt bjälklag blir en bjälklagstyp. Där väggar står i ett bjälklag skär den högre byggmaterialprioriteten bort den lägre, precis som i Archicad: ett bjälklag vars översta skikt rankas under väggarnas material (ett golvytskikt under tegel) skärs av de väggar som står i det.
- **Tak**: ett flersidigt tak på en nivå blir ett Lapin-tak: dess vridningspolygon är takets kontur, varje kants lutning och takutsprång sitt eget (en takfot eller en gavel), takfoten skuren lodrätt eller vinkelrätt mot lutningen så som Archicads kanter är (Vertical eller Perpendicular), dess skikt dess lager, utan takstolar, hängrännor eller snörasskydd (inget som Archicad inte ritade). Ett ensidigt tak blir ett pulpettak när dess låga kant löper längs dess vridningslinje. Ett tak i flera nivåer, med hål eller bågformade kanter, eller med en kant skuren i en annan vinkel förblir en referens.
- **Pelare och balkar** med rektangulärt eller cirkulärt tvärsnitt (en balk löper genom pelarna som Archicads gör). En av en profil eller av flera segment läses från sin kropp och blir nativ när Lapin har dess tvärsnitt.
- **Dörrar och fönster**: deras öppningar blir nativa, i sina värdväggar, på sin bröstningshöjd över väggens bas så som Archicad mäter den, oavsett vad bröstningen eller överstycket är länkat till (ett fönster i en vägg som står nedanför sin våning hamnar där Archicad visar det), och lika djupa som Archicads hål: en dörr på färdigt golv i en mellanvägg som står i bjälklaget får sitt hål ända ned till mellanväggens bas, så som Archicad skär det. Själva dörren eller fönstret läses från sin kropp: Lapin identifierar karm, båge eller dörrblad och glas, och skapar en dörr eller ett fönster med sin egen konfigurator, öppningsbar så som biblioteksobjektets parametrar anger (sidohängt, dreh-kipp, fast, överkantshängt…, med sin hängning och sitt trycke; Archicads GDL-parametrar behålls bland dess egenskaper), med samma karm (bredd, djup, hur långt in från väggens liv), bågen placerad där Archicads sitter (förskjuten från karmens mitt och över dess kant, om Archicads är det), samma glas och inget trycke som kroppen inte har. Den blir nativ när var och en av dessa delar hamnar inom 1 mm från Archicads; de finare profilerna får skilja sig, och mottagningsrapporten anger hur mycket volymen skiljer. En dörrs smygbeklädnad genom väggen, dess foder på någondera sidan och ett glasparti indraget mer nedtill än på sidorna följer också med, liksom ett fönsters fönsterbänkar in- och utvändigt (lika tjocka och lika lågt placerade som Archicads), foder på sidostycken och överstycke endast där Archicad inte har någon del under fönstret, en dörrs tröskel med dörrbladet stående på den, samt luckor skjutna eller vikta öppna bredvid ett fönster på fasaden (Lapins fönsterluckor, av brädor, lika breda och lika höga som Archicads). En tryckesrosett på bortre sidan är beslag, inte ett foder. Där en del inte är någon som Lapin skapar förblir dörren eller fönstret en referens i sin nativa öppning, och rapporten namnger delen.
- **Objekt** och **lampor** (möbler, fast inredning, utrustning, belysningsarmaturer): vart och ett blir en möbel i Lapin, skapad utifrån sin kropp: en projektets egen möbelmodell (listad bland dina modeller), en möbeltyp av den i sin storlek, och pjäsen placerad där Archicad har den, vriden som den är, på sin höjd. Objekt från samma biblioteksobjekt med samma form delar en modell och en typ. De flyttas, kopieras och byter typ som vilken möbel som helst, och en IFC-export skriver dem som Archicads IFC-klass (IfcFurnishingElement, eller vilken klass Archicad än ger den; en lampa IfcLightFixture). En produkt utan möbler behåller dem som referenser.
- **Morph-objekt** (slutna): vart och ett blir en egen Studio-solid: en enkel låda som står upprätt som Studios låda (dess bredd, längd, höjd och vridning, redigerbar som vilken låda som helst), en extrudering (ett L, en ram med hål, en lutande stav, ett liggande prisma eller ett med likformigt lutande sidor) som Studios extrudering, med sin kontur och sina hål ritade på ett eget horisontellt plan med namnet "Sketches – <storey>" (under Referensplan) när den står upprätt, annars på ett plan vinkelrätt mot den med namnet "Sketch – <name>" (redigera dem där, liksom dess djup och lutning, som för vilken extrudering som helst), en form roterad kring en axel, upprätt eller lutande, ett helt varv eller en del av ett (en vas, en kon, en svängd bänk), som Studios rotation med den vinkeln, med sin profil och axel ritade på ett plan genom axeln med namnet "Sketch – <name>" (Lapin roterar den mjukt, så en med få fasetter vars volym avviker med mer än 0,5 % förblir en referens), varje annan form som en solid av sin kropp, som Studios steg, booleska operationer samt tryck och dra sedan kan redigera. Den behåller Archicads byggmaterial och IFC-klass, och blir nativ när den ligger inom 1 mm från Archicads kropp. Kräver Studio-modulen.
- **Glasfasader** (raka och lodräta): Lapins utfackningsvägg/glasfasad med Archicads rutnät (de linjer dess profiler står på), ett tvärsnitt för dess kantprofiler, dess poster och dess spröjs (var och en lika bred och djup som Archicads och placerad lika långt utanför panelerna), samt dess paneler lika tjocka och lika långt instuckna i profilerna. Den blir nativ när dess paneler och profiler ligger inom 1 mm från Archicads; hur delarna möts i en korsning bestämmer respektive program.
- **Trappor** (raka, ett lopp, med betongplatta under): Lapins betongtrappa med Archicads sättsteg, plansteg, bredd, höjd och platta, beklädd som Archicads: stegskivor med trappnos, sättstegsbrädor, fästskikten mellan dem och betongen, samt ett sista plansteg i överkant bjälklag. Den blir nativ när dess platta, dess plansteg och dess sättsteg vart och ett ligger inom 1 mm från Archicads, i samma antal som Archicads.
- **Zoner** blir rum.
- **Räcken** (raka, ett segment, stående på golvet): Lapins räcke uppbyggt av Archicads delar: dess överliggare, ledstång (bredvid det, på konsoler) och underliggare med sina dimensioner och höjder, ledstängerna som löper förbi ändarna som Archicads gör, ståndare och spjälor lika tjocka och med samma avstånd. Det blir nativt när varje slag av del ligger inom 1 mm från Archicads, med lika många ståndare och spjälor som Archicads; konsolerna är Lapins egna.
- Allt annat kommer in som referenser, med Archicads ytor som material.

Där Lapins skärningsordning tar bort mer ur ett element än Archicad gör (ett tak rankat över väggar tar de skikt som Archicad drar upp i det), mäts elementet mot Archicads kropp skuren på samma sätt, så att modellen räknar det de två delar en gång, i det som rankas högst.

En vägg, ett bjälklag, en pelare, en balk eller ett tak som förblir en referens **skär de nativa element det överlappar så som dess Archicad-kropp står**. Archicad avgör var dess element möts, skikt för skikt enligt deras byggmaterialprioriteter, så dess kroppar överlappar aldrig: en grundsula som tar en väggs isolering ända ned till den, eller ett bjälklag som tar toppen av en väggs tegel, gör samma sak med den nativa väggen i Lapin, även medan sulan eller själva bjälklaget fortfarande är Archicads. Element som kan skära väggar (tak, bjälklag, balkar, pelare) mäts först, så en vägg mäts som den står bland dem; ett element som mätts innan något det är kopplat till eller överlappar återgick till en referens mäts på nytt, så det rapporten kallar nativt är nativt i den mottagna modellen. Objekt, trappor, dörrar och fönster skär ingenting. Mellan nativa element skär Lapin **skikt för skikt** med **Archicads byggmaterialprioriteter** (en mottagning kopierar dem till **Hantera → Projektinställningar… → Skärningsordning** och slår på **Skär efter skikt**): ett bjälklags betong tar en väggs fot och väggen tar bjälklagets avjämning och golvytskikt, varje skikt och lager så som Archicad skär det. En vägg som löper vidare in i en knutpunkt i Archicad (genom den andra väggen, eller in i dess hörn) löper vidare i Lapin också, med dess ändar avlästa från dess kropp på varje höjd, och de andra elementen tar från den vad Archicad tar; när en vägg den var kopplad till förblir Archicads går dess ände tillbaka till där dess egen kropp slutar.

Elementen behåller **Archicads egna IFC-id:n** som sina GlobalId:n, så de har samma id:n som i Archicads IFC-export. Att ta emot på nytt lämnar det som inte ändrades som det är, uppdaterar på plats det som ändrades (det behåller sitt GlobalId och mäts på nytt) och tar bort det som försvunnit ur Archicad. Varje element behåller sitt Archicad-guid, lager och ID i egenskapsuppsättningen **Archicad**, Archicads egna egenskaper i uppsättningar namngivna som sina grupper, de IFC-egenskapsuppsättningar som Archicad mappar till det under sina IFC-namn samt sin klassificering.

### 2D-ritningen

Med **Rita Archicads 2D på varje vånings plan** markerat blir Archicads 2D-element Lapins egen 2D-ritning på respektive vånings plan, redigerbara som allt annat som ritats i Lapin:

| Archicad | Lapin |
|---|---|
| Linje, polylinje, båge, cirkel, ellips | linje, polylinje (dess bågformade segment som bågar), båge, cirkel, ellips |
| Fyllning (skraffering) | en skraffering av projektets närmaste mönster enligt fyllningens namn (tegel, betong, isolering, jord…; en solid fyllning blir solid; annars 45°-linjer), med dess kontur när Archicad ritar en |
| Text | en text, med dess höjd på papper och justering bevarad |
| Etikett med text | dess text och dess hänvisningslinje |
| Linjärt mått | ett mått genom dess måttpunkter |

Varje objekt behåller sin **pennas färg och bredd** samt sin **linjetyp** (den närmaste av Lapins: heldragen, streckad, prickad, streckprickad). Archicads **lager** blir ritlager med samma namn, och varje element behåller sitt Archicad-lager i sina egenskaper. Splines (Tapir ger deras punkter, inte den kurva Archicad ritar genom dem), symboletiketter samt radie-, vinkel- och höjdmått utelämnas och räknas upp i rapporten. Hämta senaste från Archicad uppdaterar även 2D-ritningen på plats via dess Archicad-guid och tar bort det som har raderats.

## Hämta senaste från Archicad

Efter en mottagning sparar Lapin ett märke av Archicads tillstånd tillsammans med projektet (i dess historik, aldrig i modellen eller en commit). **Arkiv → Samarbeta → Hämta senaste från Archicad** frågar Archicad vad som ändrats sedan det märket, och läser bara in de element som skapats eller modifierats sedan dess (tillsammans med en väggs dörrar och fönster, och en dörrs eller ett fönsters vägg), tar bort dem som raderats i Archicad och uppdaterar resten på plats, med bibehållna GlobalId:n, mätta enligt samma noggrannhetskrav som vid en mottagning. Det är ett enda ångersteg. Element som inte har ändrats rörs inte. Att flytta en vägg i Archicad ändrar oftast också de väggar som är kopplade till den och fönstren i den; Lapin läser in även dessa igen och lämnar dem orörda om inget i dem har ändrats.

Hämta senaste läser hela modellen och jämför varje element i stället när det inte kan fråga vad som ändrats: om Archicad startades om eller projektet stängdes och öppnades igen (Archicad glömmer sina märken då), om modellen togs emot före den här versionen, eller om projektet ändrats här sedan dess (en ångring av en mottagning eller en uppdatering). Om det öppna Archicad-projektet inte är det som togs emot (inget av dess element finns där) vägrar det och talar om det: öppna det projektet i Archicad, eller ta emot det här som en kopia.

Medan projektet är länkat till en Archicad-modell och fönstret är synligt frågar statusfältet Archicad var 10:e sekund om modellen har ändrats, utan att läsa något element, och visar **Archicad-modellen ändrad (N)** när så är fallet (N skapade, ändrade eller raderade element). Ett klick på den kör Hämta senaste från Archicad. Inget visas medan Archicad är stängt eller upptaget med en dialogruta, och inte heller medan en mottagning eller uppdatering körs.

## Skicka till Atrium

**Archicad: Skicka till Atrium…** kräver att projektet är anslutet till en server och att du är inloggad på den (**Arkiv → Samarbeta…**). Välj Archicad-instansen och:

- **IFC-översättare**, en av Archicads egna (den som är gjord för förhandsgranskning erbjuds först);
- **titeln** på modellen (Archicad-projektets namn som standard);
- **mappen** på servern, som standard mappen för referensmodeller;
- **fackområde**, om du vill ange ett;
- **filnamnet**.

Lapin låter Archicad spara IFC-filen med översättaren, lägger filen i projektets lagring på servern, skapar dess referensdokument där (en modell, mottagen) och uppdaterar projektets register över referensdokument. Med **Föreslå även projektinformationen** (påslagen som standard) skickas Archicads Projektinformation sedan till servern som ett **förslag** till projektinformationen: en ägare tillämpar det, helt eller delvis, i **Publicering → Projektinformation** ([CDE-server](cde-server.md#projektinformation-project-information)); inget på servern ändras förrän dess. När Archicad inte innehåller något som servern saknar skickas inget förslag. Dialogrutan redovisar varje steg och, i slutet, var modellen ligger. En kopia av Archicad som inte kan spara (en demo- eller utbildningslicens kan neka; Archicad 29:s demo sparade dock IFC när detta testades) ger Archicads eget meddelande, och dialogrutan erbjuder den andra vägen: ta emot modellen och välj sedan **Arkiv → Samarbeta → Spara till server**.

## Biblioteksobjekt

**Arkiv → Importera → Archicad-biblioteksobjekt…** läser ett eller flera Archicad-biblioteksobjekt (`.gsm`, så som Archicad sparar dem eller en tillverkare ger ut dem) utan Archicad, och visar vad vart och ett skulle bli i Lapin:

- en **dörr** eller ett **fönster** blir en dörr- eller fönstertyp i Lapins konfigurator: dess bredd (A) och höjd (B), karmens bredd och djup, bågens, dörrbladets tjocklek och glaset, inläst från objektets parametrar via namnmappningen (nedan); det öppnas så som objektets öppningssätt anger (Graphisofts Side Hung, Top Hung, Tilt-Turn…, samt hängningssida), utan trycke när objektet saknar ett;
- en **pelare** eller **balk** blir en pelar- eller balktyp: av den katalogprofil som objektet namnger (IPE 300, HEA 200…), annars av dess mått (en pelare A × B, en balk B × ZZYZX). En profil som inte finns i Lapins katalog hoppas över och anges;
- ett **objekt** (möbel, utrustning), ett makro, en etikett eller en markör listas med orsaken till att det inte skapas: ett objekts kropp ritas av dess 3D-skript i GDL, som Lapin inte kör. Dess element kommer in med Archicads egna kroppar när du tar emot modellen från Archicad, eller via IFC.

![Dialogrutan för Archicad-biblioteksobjekt: ett fönster, en dörr, en pelare och en balk som blir Lapin-typer, en stol listad med orsak, och fönstrets formler på Lapins språk](shots/archicad-library-parts.webp)

Klicka på ett objekt för att se dess formler: de parametrar som dess master- och parameterskript räknar ut (`PARAMETERS clearWidth = A - 2 * gs_frame_width`), var och en på Lapins formelspråk när den kan översättas säkert (aritmetik, jämförelser, `AND`, `OR`, `NOT`, `IF … THEN … ELSE … ENDIF`, `SIN`, `COS`, `SQRT`, `MIN`, `MAX`, `INT`, `ROUND_INT`…), annars dess GDL med orsak (den läser en Archicad-global såsom `WALL_THICKNESS`, frågar Archicad med `REQUEST`, kör i en loop eller subrutin, eller sätter parametern enbart under ett villkor). **Lägg till biblioteksobjekt…** lägger till fler; **Läs in i projektets typer** skapar varje typ som Lapin klarar av, i ett enda ångersteg. Varje typ får objektets synliga parametrar (namngivna som i GDL; en text med en lista av värden blir ett urval) tillsammans med dess formler, så att en ändring av karmens bredd på en fönstertyp skapad från ett objekt flyttar dess fria bredd precis som i Archicad. Dolda parametrar, Archicads attributnummer (ytor, pennor, fyllningar, linjetyper) och matriser hålls utanför och räknas i dialogrutan.

**Namnmappningen.** Ett biblioteksobjekt tillhör sin tillverkare: Graphisofts karmdjup heter `gs_frame_thk`, en annan tillverkares kan heta `FrameDepth`. Lapin läser objekten genom en namnmappning, en JSON-fil med de namn varje fält kan ha, med Graphisofts standardbibliotek inbyggt. **Namnmappning…** väljer en egen mappning, som läses före Lapins:

```json
{ "format": "lapin-archicad-name-map", "version": 1,
  "joinery": { "frameDepth": ["FrameDepth"], "frameWidth": ["FrameWidth"] },
  "windowOperations": [{ "parameter": "OpenType", "equals": "Kipp", "operation": "bottom-hung" }] }
```

Dess fält: `joinery` (width, height, frameWidth, frameDepth, sashWidth, sashDepth, leafThickness, glassThickness, windowOperation, doorOperation, hand, windowHandle, doorHandle), `column` (width, depth, height, profile, diameter), `beam` (length, width, depth, profile) samt regler för öppningssättet (`windowOperations`, `doorOperations`: en parameter, `equals` eller `contains`, och konfiguratorns öppningssätt, såsom `side-left`, `tilt-turn-right`, `top-hung`, `swing-left`). Mottagning från Archicad frågar Tapir efter samma namn.

## Begränsningar

- Öppna morph-objekt (ytor) och skal förblir referenser, liksom räcken i flera segment, svängda, lutande eller stigande längs en trappa, liksom trappor i flera lopp, med vilplan, svängda steg, krökningar eller vangstycken, liksom bågformade, polygonala och lutande curtain walls, och liksom själva dörrarna och fönstren vars delar Lapins konfigurator inte skapar så som Archicads står (deras öppningar blir nativa). Se [Vad som blir nativt](#what-becomes-native).
- Bågformade och lutande väggar med dörrar eller fönster, väggar som lutar olika på sina två sidor (Trapez), polygonala väggar och väggar med komplex profil samt tak i flera nivåer, med hål eller bågformade kanter förblir referenser.
- Av 2D-elementen utelämnas splines, symboletiketter samt radie-, vinkel- och höjdmått (räknas i rapporten); markörer och ritningar tas inte emot.
- Hotlinkade moduler plattas ut: deras element kommer in som projektets egna.
- Ta emot, Hämta senaste och Skicka till Atrium kräver att Archicad körs, på samma dator, med Tapir installerat; biblioteksobjekt gör det inte.
- Biblioteksobjekt: objekt listas men skapas inte (Lapin kör inte GDL-skript); profiler som saknas i Lapins katalog hoppas över; standardvärden i ordböcker läses inte; objekt lagrade inuti ett `.pla`-arkiv eller en `.lcf`-behållare läses inte (spara dem som `.gsm` först).
- Finns endast i skrivbordsappen.
