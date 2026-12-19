---
title: Referensdokument
order: 127
summary: Samla de dokument ditt projekt tar emot (stadsplaneringsintyg, tillstånd och yttranden, lagfartsutdrag, utredningar, en konsults modeller) i ett register med mapp, nummer, datum och giltighet, samt intygets checklista över tillstånd.
---

Ett projekt **tar emot** dokument lika väl som det lämnar ut dem: stadsplaneringsintyget, de tillstånd och yttranden det kräver, lagfartsutdraget, den topografiska inmätningen, den geotekniska undersökningen, en konsults IFC. **Hantera → Referensdokument…** håller dem i ett register inuti projektet, bredvid leveranserna. Inget här är en behållare i ISO 19650-flödet: ett mottaget dokument flyttas inte från WIP till Published. Det har sin egen status.

Registret fungerar i skrivbordsappen och i webbläsaren, med eller utan server. Dokumenten och deras filer sparas i projektfilen.

![Tillståndsmappen, med tillståndets märke](shots/reference-documents.webp)

## Fönstret

Till vänster finns **mappträdet** med ett antal på varje mapp. De två mapparna längst ned, *Utlämnade skriftliga dokument* och *Utlämnade ritningar*, är gråmarkerade: de visar det som projektet har lämnat ut, och inget släpps där. I mitten finns **listan** (typ, titel, utfärdare, nummer, datum, giltig till, status), som du filtrerar på text, typ, skede, status eller *Löper ut inom N dagar*; klicka på en kolumnrubrik för att sortera. Till höger visas det markerade dokumentet.

## Lägga till dokument

**Släpp filer var som helst i fönstret**, eller använd **Lägg till filer…**. Varje fil blir ett dokument, i den mapp du tittar i (eller i dess typs mapp). En fil som redan finns i ett annat dokument läggs till ändå, och fönstret meddelar detta. En fil över storleksgränsen sparas inte i projektfilen (bara dess fingeravtryck gör det): fönstret talar om vilken.

**Ny begäran** skapar ett dokument som du har begärt men ännu inte fått, utan fil. När filen kommer bifogar du den och dokumentet blir *Mottaget*.

Dra ett dokument (eller flera, med Ctrl eller Cmd nedtryckt) till en mapp för att flytta det. När projektet har en mapp (Hantera → Projektinställningar… → Projektmapp) kopieras även varje dokuments fil till `Reference/` där, i samma mappar, och flyttas med dokumentet.

## Dokumentet

Dess formulär rymmer titel, typ, utfärdare, nummer, datum, giltighet, skeden, roll och mapp, samt de extra fälten för dess typ. Dess filer kan förhandsgranskas (en PDF sida för sida, en bild direkt i rutan), sparas som kopia, tas bort från dokumentet eller kompletteras. En IFC (eller en .ifczip) erbjuder **Öppna som länk**: den öppnas i projektet som en skrivskyddad länk, precis som Arkiv → Länka IFC…. En fil som projektet inte sparar (en över storleksgränsen, på en server) hämtas från servern först.

**Föreslå** läser filens text och föreslår nummer, datum, utfärdare, typ och giltighet, vart och ett med de ord som det lästes från. Du kryssar i det som stämmer och tillämpar det; inget skrivs utan din medverkan. En skanning saknar text och får inget förslag. På en CDE-servers flik **Dokument** frågar **Föreslå** servern, som läser filens text efter samma regler (en server som är för gammal för det talar om det). En giltighet som enbart kommer från typens vanliga period markeras *vägledande*: det är datumen som står på dokumentet som gäller.

![Föreslå, med de ord som varje värde lästes från](shots/reference-suggest.webp)

Inget tas bort rakt av. **Ersatt av…** länkar ett dokument till dess nyare version; **Återkalla…** frågar varför och behåller anteckningen. **Ta bort…** är till för en fil som lagts till av misstag.

## Intygets checklista

Ett dokument av typen *Stadsplaneringsintyg* har fliken **Checklista**: de tillstånd och utredningar som det kräver. Kryssa i dem från listan, eller skriv in egna. Länka varje punkt till det dokument som uppfyller den, eller tryck på **Begär** för att skapa ett begärt dokument och länka det. Varje punkt är *saknas*, *begärt*, *mottaget* eller *utgånget*, och sammanfattningen anger hur många som fortfarande saknas.

![Checklistan: ett tillstånd mottaget, ett begärt, ett saknas](shots/reference-checklist.webp)

Listan som följer med Lapin är vägledande. Normerna och giltighetstiderna är dina: Lapin hävdar aldrig någon lagstadgad tid.

Den lista som erbjuds är projektets egen: **Mappar och typer → Checklista** redigerar den. Byt namn på en punkt, ge den den mapp som ett dokument som begärs för den ska hamna i, sortera listan, ta bort punkter, lägg till egna (**Ny punkt**) och **Spara checklista**. **Vägledande lista** tar tillbaka Lapins lista igen. Ett intyg behåller de punkter det kryssat i oavsett vad listan blir. På en CDE-server är listan serverns, och redigeras på samma sätt av dess ägare.

![Den erbjudna checklistan, i Mappar och typer](shots/reference-checklist-offered.webp)

## Giltighet

Ett mottaget dokument som passerat sitt *giltig till*-datum är **utgånget**; ett som löper ut inom 30 dagar är *löper ut*. Statusfältet räknar dem; ett klick öppnar fönstret filtrerat på dem. Inget visas när det inte finns några.

![Statusfältets räknare](shots/reference-expiring.webp)

## Mappar och typer

**Mappar och typer** redigerar projektets egen kopia av mappträdet (byt namn, lägg till, sortera, ta bort: en mapp som innehåller dokument blir kvar tills du flyttar dem), det språk mapparna namnges på på disken, listan över dokumenttyper med deras mapp, vanliga giltighet och extra fält, samt den storlek över vilken en fil inte sparas i projektfilen. Ett projekt som skapats i ett rumänskt gränssnitt börjar med rumänska mappnamn.

## Skanna mappen

På skrivbordet, när projektet har en mapp, listar **Skanna mappen** de filer i dess `Reference/` som registret inte innehåller, med den mapp och typ som deras sökväg antyder, så att du kan lägga till dem. Den listar också registrets kopior som saknas där eller ligger i en annan mapp. Registret är sanningen: en fil som försvunnit från disken är en varning, aldrig en radering.

## I skriftliga dokument

Dokumenten läser registret (se [Dokument](documents.md#reference-documents-in-a-document)):

- **Fält** `{{ref.<type>.number}}`, `.date`, `.issuer`, `.validUntil` och `.title` ger det senaste mottagna dokumentet av en typ som fortfarande är giltigt (enligt sitt eget datum): `{{ref.cu.number}}` är stadsplaneringsintygets nummer. Utgångna, ersatta, återkallade och begärda dokument läses aldrig. `{{ref.<type>.count}}` talar om hur många giltiga det finns. Datum skrivs på dokumentets språk.
- **Upprepa över** *Referensdokument* (`{{reference.title}}`, `.number`, `.issuer`, `.date`, `.status`, `.folderPath`, `.pages`, typens extra fält…) och över *Stadsplaneringsintygets checklista* (`{{check.label}}`, `.stateText`, samt nummer, datum och utfärdare för det dokument som uppfyller den).
- **Tabeller**: *Tillstånd och yttranden* (intygets checklista med de dokument som uppfyller den) och *Referensdokument* (filtrerade efter typ, mapp och status).

Det intyg som dessa läser är det senaste mottagna intyget som fortfarande är giltigt.

![Listan över tillstånd och yttranden, ifylld från registret](shots/documents-permits.webp)

## Skicka med dem vid en leverans

**Hantera → Leverans…** har **Inkludera referensdokument**. Kryssa i dokument ett och ett, eller en mapp för att kryssa i dokumenten i den och i dess undermappar (ett begärt dokument har ingen fil och kan inte följa med; en mapp tar inte med ersatta eller återkallade). Deras filer följer med leveransen som kopior under sina egna namn (en andra fil med samma namn får ett nummer; dialogrutan listar de namn filerna kommer att få, med numrerade markerade), listade i följesedeln (slag `REF`, med dokumentets nummer och titel) och i manifestet med sin SHA-256. På en CDE-server är de filer i leveransen, inte dokument i registret.

![Leverans: intyget och tillståndsmappen ikryssade](shots/issue-references.webp)

En fil över storleksgränsen finns inte i projektfilen. Den hämtas från projektets server först. Utan server används kopian i projektmappen eller den fil den lades till från. När den inte hittas någonstans lämnas den utanför leveransen och Lapin talar om vilken.

## Med en server

I ett projekt som hålls på en CDE-server sparas dokumenten där också, och **servern är sanningen**. **Synkronisera ärenden och dokument** (Arkiv → Samarbeta → Samarbeta…) hämtar serverns dokument till projektet och skickar dina; **Spara till server** och **Hämta senaste** gör samma sak tillsammans med ärendena. Dokument matchas på sitt id och slås samman fält för fält: när två personer ändrat samma fält behålls den som skrev sist, och Lapin talar om hur många ändringar som mötte någon annans. Det som andra ändrade anges med namn.

- En fil över storleksgränsen stannar på servern och inte i din projektfil. Den hämtas när du öppnar den, förhandsgranskar den eller sparar en kopia.
- Borttagning följer rollerna: läsare läser, redigerare lägger till och ändrar dokument de själva lagt till, ägare ändrar alla dokument, tar bort dokument och redigerar mappar och typer. En ändring som servern nekar (din roll tillåter den inte) går tillbaka som den var, och Lapin talar om varför.
- Samma register finns på projektets sida i webbläsaren, på fliken **Dokument**, utan att du alls behöver öppna projektet: se [CDE-server](cde-server.md). Där öppnas en konsults IFC i webbläsarens 3D som skrivskyddad, ensam eller länkad in i projektets senaste commit, med den IDS-rapport som servern skapat av den.
