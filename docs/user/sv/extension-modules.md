---
title: Tilläggsmoduler
order: 126.5
summary: Installera en tilläggsmodul från Lapin Extensions i datorappen: vad den får göra, dess licens och licensavtal, omstarten, att stänga av, uppdatera och ta bort den, samt varför Lapin kan vägra att läsa in en modul.
---

## Vad en tilläggsmodul är

En **tilläggsmodul** lägger till verktyg i själva Lapin, inte bara innehåll i dina bibliotek: flikar och knappar i menyfliksområdet, vyer, dialogrutor och kommandon, med kod bakom dem. En modul har en motordel (kompilerad .NET-kod), en gränssnittsdel (ett insticksprogram) eller båda. Innehållspaket (möbler, typer, skrafferingar…) läses bara av Lapin; en modul **körs**.

En modul kan därför göra **allt som du kan** på din dator: läsa och ändra dina filer, använda nätverket, starta program. Lapin anger detta överallt där en sådan visas: **Kör kod med full åtkomst**. Det är skälet till att moduler hanteras annorlunda än allt annat i katalogen:

- endast upphovspersoner som katalogens förvaltare listar får publicera en modul, och dess **fullständiga källkod** läses av en granskare och godkänns innan den listas;
- katalogen **bygger om paketet från den källkoden** och listar det bara om resultatet är identiskt, byte för byte, med det inskickade paketet;
- katalogen **signerar** det, och Lapin kontrollerar signaturen och **varje fil** i en installerad modul varje gång programmet startar.

Moduler körs **endast i datorappen**. Lapin i webbläsaren visar dem i katalogen men erbjuder inget **Installera**.

## Innan du installerar

Öppna **Arkiv → Tillägg…**, leta upp modulen under **Bläddra** och klicka på den. Dess uppgifter anger, förutom upphovsperson, licens och vilka Lapin-versioner den fungerar med:

- att *en tilläggsmodul kör kod med allt som du kan göra på den här datorn*, att Lapin Extensions har granskat dess källkod och signerat den, och att den endast fungerar i datorappen;
- **Det ber om att få**: vad den gör med den åtkomsten, så som upphovspersonen deklarerar det (ändra det öppna projektet, nå internet…);
- vad den innehåller, när upphovspersonen listar det.

Dess sida på webben, [store.lapinbim.com](https://store.lapinbim.com), beskriver samma sak utförligare, vilka moduler i Lapin den kräver (en utgåva utan dem kan inte läsa in den), källkodskommittet som paketet byggts från, licenstexten och dess **licensavtal**. Om du laddar ner filen där ombeds du godkänna det avtalet först; du behöver dock inte filen, Lapin laddar ner den åt dig.

## Installera

1. Klicka på **Installera**. Lapin laddar ner paketet och kontrollerar dess storlek, SHA-256 och katalogens signatur; en fil som ändrats på vägen nekas och inget installeras.
2. Lapin visar **Kör kod med full åtkomst** tillsammans med modulens licens: **OK** fortsätter, **Avbryt** avbryter.
3. När modulen har ett **licensavtal** visar Lapin det härnäst, med dess version: godkänn det för att installera. Om du avbryter något av stegen installeras modulen inte (*Inte installerad: villkoren godkändes inte.*).
4. **Installerade** listar den nu med *Läses in när Lapin startar om.*, och överst i listan står det *Ändringar i tilläggsmoduler träder i kraft när Lapin startar om.* Klicka på **Starta om nu**: Lapin sparar ditt arbete (eller frågar), avslutas och startar igen.

Efter omstarten finns modulens verktyg där upphovspersonen placerat dem (en egen grupp på en flik i menyfliksområdet, en panel, en dialogruta). Lapin sparar vilken version av avtalet du godkänt; en uppdatering vars avtal har en ny version frågar dig på nytt.

## Installerade: på, av, uppdatera, avinstallera

Varje modul under **Installerade** visar **Kör kod med full åtkomst**, reglaget **På** och vad denna start gjorde med den. Varje ändring träder i kraft vid nästa start, och **Starta om nu** visas så snart en ändring väntar:

- **På** avslagen: *Stängs av när Lapin startar om.*, sedan *Av.* Modulen förblir installerad men läses inte in. Slå på den igen på samma sätt.
- **Uppdatera**, när katalogen har en nyare version: den nya versionen laddas ner och kontrolleras bredvid den som körs (*Den nya versionen läses in när Lapin startar om:* med dess nummer); den gamla tas bort vid starten därefter.
- **Avinstallera**: *Tas bort när Lapin startar om.* Dess filer raderas vid nästa start, innan något läses in.

Ett projekt där du använt en modul går fortfarande att öppna utan den, i en utgåva utan den eller efter att du avinstallerat den: Lapin behåller det modulen skapat i projektet som det är och sparar tillbaka det oförändrat, så inget går förlorat när modulen installeras igen.

## När Lapin inte läser in en modul

Lapin kontrollerar varje installerad modul vid varje start, och en modul som inte klarar en kontroll läses inte in: Lapin startar utan den, och **Installerade** anger *Inte inläst:* med orsaken. De vanligaste orsakerna:

| Vad det står | Vad du ska göra |
|---|---|
| en fil i den *har ändrats*, eller *saknas* | installera den igen (avinstallera, starta om, installera) |
| den *kräver* en modul *som den här utgåvan inte har* | använd en Lapin-utgåva som har den modulen (Planering och kalkyl för en planeringsmodul) |
| den gjordes för en nyare version av Lapin | uppdatera Lapin (Hjälp → Sök efter uppdateringar) |
| *Den kunde inte läsas in* eller *Den kunde inte starta*, med ett felmeddelande | den byggdes mot en version av Lapins motor som har ändrats: vänta på en uppdatering, eller kontakta upphovspersonen |

När dess gränssnittsdel inte kan köras (den kräver en nyare Lapin, eller misslyckas vid inläsning) startar Lapin utan den delen, meddelar *Tillägg: deras gränssnitt lästes inte in:* med deras namn, och **Installerade** visar *Dess gränssnitt utelämnades:* med orsaken.

En version som Lapin Extensions återkallar efter publicering erbjuds inte längre i katalogen, och Lapin installerar den inte. Lapin läser listan över återkallade versioner tillsammans med katalogen, kontrollerar att Lapin Extensions har signerat den och sparar den på den här datorn, så den gäller även offline. En tilläggsmodul som återkallats anger *Återkallad av Lapin Extensions; den stängs av när Lapin startar om:* med orsaken, och från nästa start *Återkallad av Lapin Extensions:* (den läses inte längre in). Ett innehållspaket som återkallas förblir installerat och anger det med orsaken.

Om du öppnar ett projekt som innehåller data från ett tillägg som du inte har installerat (eller har stängt av) meddelar Lapin detta en gång: *Detta projekt använder … (tillägg), som inte är installerat. Dess data behålls orörda.* Dess data ligger kvar i projektet och sparas tillbaka som de var; **Öppna Tillägg** tar dig till katalogen (eller till **Installerade**, om du bara stängde av det) för att installera eller slå på det. Stäng meddelandet med ✕.

Se även [Tillägg](extensions.md) för katalogen, innehållspaket, skript och betaltillägg.
