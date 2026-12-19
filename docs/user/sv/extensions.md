---
title: Tillägg
order: 126
summary: Lägg till möbler, projektmallar, vägg-, dörr- och fönstertyper, symboler, linjetyper, ritningsstandarder, regelpaket, armeringsformer, delade parametrar, familjer (komponenter), profiler, skrafferingsmönster, ritningshuvuden och prislistor skapade av andra från katalogen Lapin Extensions, och ta bort dem igen.
---

## Katalogen

**Lapin Extensions** är en kostnadsfri katalog med sådant som skapats för Lapin av dess användare och av oss: möbelpaket, projektmallar, profilbibliotek, skrafferingsmönster, ritningshuvuden och prislistor. Varje del hamnar i det bibliotek Lapin redan har för den, så du använder den som om du hade gjort den själv.

Öppna **Arkiv → Tillägg…**. **Bläddra** listar katalogen: sök på namn, tagg eller vad ett tillägg innehåller, eller välj en kategori.

![Tillägg: Bläddra, detaljer för ett möbelpaket](shots/extensions-browse.webp)

Klicka på ett tillägg för att se dess detaljer innan du installerar det:

- **Upphovsperson** och **Licens**. Varje tillägg har en licens som valts av upphovspersonen. En *tillåtande* licens (MIT, CC-BY, CC0…) låter dig använda innehållet i vilket projekt som helst; för andra bör du *läsa villkoren* först.
- **Icke-kommersiell**: ett tillägg vars licens förbjuder kommersiell användning (CC-BY-NC, PolyForm Noncommercial…) är märkt som sådan i listan och i sina detaljer. Du får installera det och lära av det, men inte använda det i betalda uppdrag.
- **Fungerar med**: de versioner av Lapin det gjorts för. Ett tillägg som inte passar din Lapin-version anger det i stället för att erbjuda **Installera**.
- **Storlek**, filen och dess **SHA-256**: fingeravtrycket för den fil som katalogen granskade.
- **Innehåll**: dess delar, när upphovspersonen listar dem.
- **Hemsida** och **Forumtråd**: var du kan fråga upphovspersonen.

## Installera, uppdatera, avinstallera

Klicka på **Installera**. Lapin laddar ner filen, kontrollerar att dess storlek och SHA-256 exakt stämmer med dem katalogen anger (en fil som ändrats på vägen nekas, och inget installeras) och tar sedan in den i sitt bibliotek:

| Typ | Vart den hamnar |
|---|---|
| Möbler | **Inredning → Mina möbler…** |
| Projektmallar | **Arkiv → Nytt från mall…** |
| Profiler | profilbiblioteken på den här datorn |
| Skrafferingsmönster | Mina mönster, som erbjuds av **Hantera → Material** |
| Ritningshuvuden | ritningshuvudena på den här datorn |
| Prislistor | **Byggkostnad → Prislistor…**, märkta som riktvärden: priserna är upphovspersonens, kontrollera dem mot dina egna |
| Typer | det projekt som är öppet när du installerar det, i ett ångringssteg (**Hantera → Projektinställningar… → Typpaket…** exporterar dina egna) |
| Symboler | **Hantera → Projektinställningar… → Symboler…**, i den här datorns bibliotek; **Lägg till i det här projektet** under Installerade tar in dem i det öppna projektet |
| Linjetyper, Ritningsstandarder, Armeringsformer, Delade parametrar, Familjer (komponenter) | sparas på den här datorn; **Lägg till i det här projektet** under Installerade (och projektutforskarens **Bibliotek → Från biblioteken**) tar in dem i det öppna projektet via bibliotekets egen import: linjetyper till projektets linjetyper, standarder till **Ritningsstandarder**, armeringsformer till **Böjformer…** (utgåvan kräver armeringsmodulen), parametrar till **Delade parametrar**, familjer till Studios familjer (studiomodulen) |
| Regelpaket | sparas på den här datorn; **Lägg till i det här projektet** lägger till ett regelpaket i projektet. Märkt som riktvärden: värdena är upphovspersonens, kontrollera dem mot gällande norm |
| Tabell- och lagermappningar | koms ihåg av Lapin, så att **Importera tabell…** hittar kolumnmappningen via tabellens rubriker och **Konvertera ritning till…** hittar konverteraren för varje lager; avinstallation återställer dina tidigare val |

Om ditt bibliotek redan har en prislista, ett profilbibliotek eller en skrafferingsfil med samma namn som skiljer sig åt erbjuder **Förhandsgranskning av import** att behålla båda (med (2) efter namnet), ersätta den eller hoppa över; för en projektmall med samma namn frågar Lapin innan den ersätts. Inget som ett tillägg för med sig körs någonsin: tillägg är innehåll.

Lapins katalog är dessutom **signerad** av Lapin Extensions: katalogen och var och en av dess filer bär en signatur som Lapin kontrollerar innan den läser listan eller installerar en fil, så en kopia som ändrats någonstans på vägen nekas. En rad ovanför listan säger **Signerad av Lapin Extensions** när så är fallet.

**Installerade** listar vad som finns på den här datorn. Varje rad öppnar platsen dit det hamnade (**Mina möbler…**, **Projektmallar…**), erbjuder **Uppdatera** när katalogen har en nyare version, samt **Avinstallera**.

![Installerade: möbelpaketet med knappen som öppnar Mina möbler](shots/extensions-installed.webp)

![Paketets möbeltyper i Mina möbler](shots/extensions-my-furniture.webp)

**Avinstallera** tar bort det som tillägget lade till i dina bibliotek, och enbart det. Det du redan har lagt in i dina projekt finns kvar i dem: en möbeltyp som infogats i ett projekt, ett projekt som startats från en mall.

## Typer

Ett tillägg med **typer** för med sig vägg-, bjälklags-, dörr-, fönster-, pelar-, balk- eller trapptyper med allt de består av: lager, material, profiler och parametrar. När det installeras går dess typer in i det projekt som är öppet just nu, i ett ångringssteg: ett material med samma namn som redan finns i projektet används, alla andra skapas; en typ som redan finns där exakt likadan återanvänds, och en med samma namn som skiljer sig åt läggs till bredvid den med (2) efter sitt namn. **Installerade → Lägg till dess typer i detta projekt** för in dem i ett annat projekt.

![Detaljer för ett typtillägg: licensen märkt icke-kommersiell](shots/extensions-types.webp)

Dina egna typer samlas i ett paket via **Hantera → Projektinställningar… → Typpaket…**: bocka för typerna, ge paketet ett namn och **Exportera typer…** sparar en `.lapintypes`-fil. **Importera typer…** i samma dialogruta läser in en sådan fil, låter dig välja typer och lägger till dem på samma sätt. Ett paket bär alla slags typer med allt de består av: lager, material med sina färger och skrafferingar, profiler och parametrar (IFC-egenskapsuppsättningar med namn, typer, värden och enheter, med instansstandardvärden markerade). Innan de läggs till listar dialogrutan de material och typer i paketet som projektet redan har under samma namn men definierade på annat sätt, med vad som skiljer dem åt, och du väljer för var och en, precis som vid import av väggtyper: ett material behålls, uppdateras från paketet på plats eller behålls bredvid som *Namn (2)*; en typ behålls bredvid (standard), uppdateras på plats (dess element följer med) eller hoppas över. Vad som skapades, återanvändes, uppdaterades och hoppades över listas efteråt. Ett misslyckande med att läsa ett paket visas alltid.

![Hantera → Projektinställningar… → Typpaket…: en väggtyp vald för export](shots/type-packs-export.webp)

### Typer från ett annat projekt

**Arkiv → Importera → Importera typer från ett projekt…** hämtar typer direkt från ett annat Lapin-projekt, utan att ett paket behöver exporteras först. Välj dess `.lapin`-fil: dialogrutan listar varje typ det har (väggar, bjälklag, tak, dörrar, fönster, pelare, balkar, trappor och resten), med dess variant, vilka material den behöver, hur många element som använder den där, och vad den är i förhållande till det öppna projektet (**Ny**, **Lika**, **Samma namn**, **Samma objekt, ändrat**). Bocka för de typer som ska tas in (**Alla** och **Ingen** hjälper till) och klicka på **Lägg till i projektet**: de valda typerna kommer in med sina lager, material, profiler och parametrar, i ett ångringssteg. Det andra projektet läses bara, ändras aldrig och sparas aldrig, inte ens när det skapats i en äldre version av Lapin (det uppdateras i minnet, precis som när det öppnas).

Reglerna är desamma som för ett typpaket. Ett material är projektets när det redan har ett med samma namn; en typ med samma namn som skiljer sig åt läggs till bredvid som *Namn (2)*. En typ behåller sitt GlobalId, så en typ som projektet redan har med samma GlobalId (båda projekten började från samma mall, eller typen kom över tidigare) är just den typen: lämnas som den är när inget ändrats, ersätts på plats när den gjort det (dess element följer med), om du inte väljer **Behåll båda** eller **Hoppa över**. Vad som skiljer sig åt listas under typerna, med samma val som ovan. I en delad session är det bara värden som kan importera från ett projekt; en gäst kan ta in en `.lapintypes`-fil i stället.

![Arkiv → Importera → Importera typer från ett projekt…: kontorets två väggtyper, en med samma namn att välja för](shots/project-types.webp)

## Skript

Katalogen listar även **Python-skript**. På datorn kan du installera ett sådant nu; det körs när Lapin har sin Python-konsol, och bara när du kör det. Innan du installerar det anger dess detaljer vad det begär (att läsa eller ändra det öppna projektet, att nå filer eller internet). Ett skript kan göra på din dator det du kan göra, så installera skript från upphovspersoner du litar på. Webbläsaren tar bara emot innehållspaket.

![Detaljer för ett skript: vad det begär, och att det ännu inte kan köras](shots/extensions-script.webp)

## Tilläggsmoduler

En **tilläggsmodul** lägger till verktyg i själva Lapin (flikar i menyfliksområdet, vyer, dialogrutor, med motorkod bakom dem) och körs **endast i datorappen**, med full åtkomst till din dator: dess källkod granskas och dess paket byggs om och signeras av Lapin Extensions, och Lapin kontrollerar varje fil vid varje start. Att installera en visar dess licens och dess licensavtal att godkänna; installation, uppdatering, avstängning och avinstallation träder i kraft när Lapin startar om (**Starta om nu**). Hur man installerar en, vad **Installerade** visar och varför Lapin kan vägra att läsa in en: [Tilläggsmoduler](extension-modules.md).

## Filformat

Vissa tillägg läser eller skriver **andra programs filer**: formatinsticksprogram. Deras detaljer listar varje **filformat** de hanterar, med dess filändelser, om det **importerar** filen (öppnar den eller tar in den i projektet), **exporterar** den eller länkar den som en **xref** (en extern referens som läses in på nytt när filen ändras), samt dess **kända begränsningar** (versioner, objekt som utelämnats), med upphovspersonens egna ord.

![Detaljer för ett formatinsticksprogram: dess format, Importera, Exportera, Xref och kända begränsningar](shots/extensions-formats-details.webp)

Fliken **Format** listar varje format som katalogens tillägg hanterar, en rad per format, med de tillägg som gör det och vad vart och ett gör; klicka på ett tilläggs namn för att öppna dess detaljer i Bläddra. Sökrutan hittar ett format via dess namn, dess filändelse (`skp`, `gsi`) eller tilläggets namn, och sökningen i Bläddra hittar även ett tillägg via de format det hanterar.

![Fliken Format: varje format och de tillägg som importerar, exporterar eller länkar det](shots/extensions-formats.webp)

Lapins egna format listas inte där: IFC, DXF, PDF och 3D-exporterna finns under **Arkiv → Importera** och **Arkiv → Exportera**. Ett formatinsticksprogram är kod (ett skript eller en tilläggsmodul), så det installeras i datorappen.

## Betaltillägg

Vissa tillägg **säljs av sina upphovspersoner** via deras egen butik (idag Gumroad). De är märkta **Betald** i listan, med sitt pris; priset är ett *riktvärde*: det som gäller är säljarens pris i kassan. Lapin Extensions tar ingen provision och är inte part i köpet: säljaren tar emot betalningen, utfärdar fakturan och hanterar återbetalningar, enligt de villkor som **Säljarens villkor** öppnar.

![Detaljer för ett betaltillägg: sålt av upphovspersonen, Köp, licensnyckeln](shots/extensions-paid.webp)

1. Klicka på **Köp**: säljarens kassa öppnas i din webbläsare. Efter betalning får du en **licensnyckel** (via e-post eller på kvittosidan).
2. Tillbaka i **Arkiv → Tillägg…**, klistra in nyckeln i **Licensnyckel** och klicka på **Installera**. Lapin skickar nyckeln till butiken, som kontrollerar den mot säljarens butik och sedan ger Lapin filen; Lapin kontrollerar dess storlek, SHA-256 och signatur som för alla andra tillägg.

Nyckeln sparas **på den här datorn** (i Lapins inställningar), så du skriver in den en gång: uppdateringar använder den. Lapin kontrollerar den igen när en uppdatering erbjuds, eller en gång i veckan; utan internetanslutning blockeras inget, och det som är installerat fortsätter att fungera.

Om säljaren återbetalar köpet eller inaktiverar nyckeln får tillägget **inga fler uppdateringar** och Installerade anger det; det som är installerat **ligger kvar**. **Glöm licensnyckel** under Installerade tar bort nyckeln som sparats för ett tillägg (nästa uppdatering frågar efter den igen). Ett betaltillägg installeras även i webbläsaren, från butiken, med samma nyckel.

## Installera från en fil

**Installera från fil…** längst ner i dialogrutan (eller **Arkiv → Installera tillägg från fil…**) tar ett `.lapinext`- eller `.zip`-paket, eller **Från en mapp…** en mapp, från den här datorn; att släppa en `.lapinext` eller `.zip` i fönstret gör samma sak. Lapin **läser** först in det och visar vad det innehåller (Python-verktyg, en gränssnittsdel, en motordel), vad det begär att få göra, dess SHA-256 och eventuella skäl till att det inte kan installeras; inget installeras förrän du bockar för att du har läst det och litar på varifrån det kommer.

Ett paket som installeras på detta sätt märks **Inte verifierad**: Lapin Extensions har inte granskat eller signerat det, och dess upphovsperson är bara vad paketet anger. Dess Python-verktyg hamnar direkt i **Mina verktyg**; dess gränssnitts- och motordelar läses in när Lapin startar om. Under **Installerade** ersätter **Uppdatera från fil…** det med ett nyare paket med samma id, och mappikonen visar var det sparas. Dess Python-verktyg läses från den installerade kopian endast så länge det är det paket du godkänt: om en fil i det ändras efteråt nekar Lapin dem och anger varför. Att installera från en fil fungerar endast i datorappen, och en företagsutgåva av Lapin kan utelämna det helt (knapparna visas då inte).

## En annan katalog

**Katalog…** längst ner i dialogrutan ställer in katalogens adress: en https-adress, eller sökvägen till en `index.json` på den här datorn eller en delad mapp (ett företags egen katalog). Lämna det tomt för Lapins egen. Pilen bredvid läser in katalogen på nytt. En egen katalog behöver inte vara signerad: Lapin anger då ovanför listan att den **inte är signerad av Lapin Extensions**, så installera bara från den om du litar på den som sköter den. En katalog vars signatur inte håller läses aldrig in.

## Publicera ditt eget

Katalogen har en egen webbplats, **[store.lapinbim.com](https://store.lapinbim.com)**: en sida för varje tillägg, med dess bilder, versioner, licens och nedladdningar, och en sida för varje upphovsperson.

Vem som helst kan publicera ett tillägg. Exportera det från Lapin (Mina möbler → Exportera, Spara som mall…, ett profilbibliotek, ett ritningshuvud) och sedan:

- **I butiken**: logga in på store.lapinbim.com med ditt [forumkonto](https://forum.lapinbim.com), öppna **Dina tillägg**, fyll i formuläret och ladda upp filen samt några skärmbilder. Butiken kontrollerar filen på samma sätt som Lapin gör och skickar den till granskning; din sida visar granskningen och, när det har publicerats, hur många gånger det har laddats ner. En ny version går samma väg.
- **På GitHub**: bifoga filen till en release i ett eget repository och lägg till dess manifest via en pull request på [Ciuntuc-BIM-Studio/lapin-extensions](https://github.com/Ciuntuc-BIM-Studio/lapin-extensions). Dess README förklarar hur man gör och vad de automatiska kontrollerna tittar på.

**För att sälja ett tillägg**, sätt upp produkten med licensnycklar i din egen Gumroad-butik och fyll sedan i **Säljs via din egen butik** i butikens formulär (leverantören, produktens id, kassasidan, dina försäljnings- och återbetalningsvillkor samt ett pris att visa). Du är säljaren: butiken listar den, håller dess fil privat och ger den endast till en giltig nyckel; den tar ingen provision ([villkor för upphovspersoner](https://store.lapinbim.com/legal/author-terms.html), avsnitt 5).

Ett typpaket skapas via **Hantera → Projektinställningar… → Typpaket… → Exportera typer…** (eller **Spara i bibliotek** i en typkonfigurator); en fil för symboler, linjetyper, standarder, regelpaket, armeringsformer eller parametrar från **Exportera** i sin egen dialogruta (**Hantera → Projektinställningar… → Symboler…**, **Ritningsstandarder**, **Regler…**, **Böjformer…**, **Delade parametrar**; linjetyper som `.lin`); en prislista från **Prislistor…**, med exportknappen för en lista på den här datorn (en `.lapinprices`-fil, med priserna märkta som riktvärden).
