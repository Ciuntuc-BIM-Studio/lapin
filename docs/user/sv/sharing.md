---
title: Arbeta tillsammans
order: 125
summary: Dela det öppna projektet och arbeta i det i realtid med andra, från Lapin eller från en webbläsare.
---

<!-- video sharing -->

Flera personer kan arbeta i samma projekt samtidigt, precis som spelare ansluter till en spelserver. En av er delar projektet från Lapin på sin dator: den personen är **värd**. De andra ansluter som **gäster**, från Lapin på sin egen dator eller från en webbläsare, med den länk som värden skickar till dem.

Projektet stannar på värdens dator, och värdens Lapin avgör varje redigering. Gäster ser modellen allteftersom den ändras, ritar med samma verktyg och ser var de andra befinner sig.

## Dela projektet

**Arkiv → Samarbeta → Dela session…**, ange ditt namn, välj hur gäster ansluter och tryck sedan på **Dela**:

- **redigerare** modellerar precis som du;
- **betraktare** tittar och rör sig runt och ändrar ingenting.

Lapin visar en **länk** och en **kod**. Skicka länken till den som ansluter från en webbläsare, och koden till den som ansluter från Lapin. Alla som har dem kan ansluta tills du trycker på **Sluta dela**. Varje gång du delar är länken och koden nya.

![Dela: länken, koden och vilka som är med i sessionen](shots/share-dialog.webp)

I samma dialogruta kan du göra en gäst till redigerare eller betraktare, eller **be dem lämna**. Stäng den så fortsätter sessionen. Personikonen bredvid deltagarna i den övre listen öppnar den igen.

Medan projektet är delat och har en fil sparar Lapin det var femte minut. Bara värden sparar; gäster kan exportera IFC- och 3D-filer åt sig själva.

## Anslut till en session

- **Från en webbläsare**: öppna länken, ange ditt namn och tryck på **Anslut**. Inget behöver installeras.
- **Från Lapin**: på startskärmen, eller i **Arkiv → Samarbeta**, väljer du **Anslut till session…**, klistrar in länken eller koden och anger ditt namn.

![Ansluta från Lapin](shots/join-dialog.webp)

En list längst ner visar vems session du är inne i. **Lämna** tar dig tillbaka till ditt eget Lapin. Om värden slutar dela eller stänger Lapin berättar Lapin det för dig, och du går tillbaka med **Tillbaka till Lapin**.

## På ett lokalt nätverk

Personer på samma kontor, eller på samma hemnätverk, kan arbeta tillsammans utan internet: värdens Lapin tar emot gästerna självt.

**Arkiv → Samarbeta → Dela session…**, välj **På det här lokala nätverket**, ange ditt namn och tryck på **Dela**. Porten är 47830 om du inte ändrar den; när ett annat program använder den tar Lapin nästa lediga.

![Dela på det här lokala nätverket](shots/share-lan-choice.webp)

Lapin visar den här datorns **adress** och **port** (till exempel `192.168.0.31:47830`), **koden** och en **inbjudan** som rymmer adressen och koden i ett. Om datorn är ansluten till flera nätverk (Wi-Fi och kabel) väljer du adressen för det nätverk som de andra är på.

![Adressen, porten och koden](shots/share-lan-dialog.webp)

De andra öppnar Lapin på en dator i samma nätverk: **Arkiv → Samarbeta → Anslut till session…** (eller Anslut till session… på startskärmen), skriver in koden under **Länk eller kod** och adressen under **Värdens adress**, eller klistrar in enbart inbjudan, anger sitt namn och trycker på **Anslut**.

![Ansluta med värdens adress och koden](shots/join-lan-dialog.webp)

- Allt annat är som via reläet: redigerare och betraktare, var och en ångrar sina egna redigeringar, en gäst kan inte nå värdens filer, och paketen är **totalsträckskrypterade** med inbjudans nyckel. Det är därför de färdas som de är över det lokala nätverket: den som lyssnar på nätverket kan inte läsa någonting.
- Lapin öppnar porten bara medan du delar, och stänger den när du trycker på **Sluta dela**.
- **macOS** frågar första gången om Lapin (dess motor, *Lapin.Host*) får ta emot inkommande anslutningar: tryck på **Tillåt**. Det kan också fråga om Lapin får hitta enheter i ditt lokala nätverk: tillåt det också (även på gästernas datorer). Ångrat dig: Systeminställningar → Nätverk → Brandvägg → Alternativ, samt Systeminställningar → Integritet och säkerhet → Lokalt nätverk.
- **Fönster** frågar samma sak via Windows Defender-brandväggen: bocka för **Privata nätverk** och tryck på **Tillåt åtkomst**. Om ingen kan ansluta, kontrollera att nätverket är inställt som privat, inte offentligt.
- Gäster ansluter från Lapins skrivbordsapp. En webbläsare på Lapins webbplats kan inte nå en adress på ett lokalt nätverk (en säker sida får inte öppna en okrypterad anslutning), så en webbläsargäst behöver ett relä.

## Mellan kontor

Över internet möts värden och gästerna vid ett relä.

- **Lapins relä** är standard: inget att ställa in.
- **Ditt eget relä**: ett kontor kan köra Lapins reläprogram (*Lapin.Relay*, i Lapins källkod) på en egen server som båda kontoren når, bakom HTTPS, och ange dess adress i **Arkiv → Inställningar… → Delning → Eget relä** (till exempel `wss://relay.firm.ro/relay`). Varje Dela session… via ett relä går då genom det; gästerna behöver inte ställa in något, inbjudan anger det. Lämna fältet tomt för att återgå till Lapins. (Miljövariabeln `LAPIN_RELAY` används, om den är satt, bara när fältet är tomt.)
- När reläet inte kan nås anger Dela session… det och erbjuder **På det här lokala nätverket** och **Ditt eget relä…**.

![Inställningar → Bibliotek och delning](shots/prefs-sharing.webp)

En projektfil i en delad mapp (en NAS, en nätverksenhet) som öppnas av två personer samtidigt är **inte** att arbeta tillsammans: varje Lapin håller sin egen kopia i minnet, och den som sparar sist skriver över den andras arbete. Dela sessionen i stället: en öppnar filen och delar den, de andra ansluter.

## Vem som är var

Deltagarna visas i den övre listen, var och en med sin färg. Klicka på någon för att gå till den vy de tittar på.

![Deltagarna](shots/participants.webp)

I plan ser du de andras markörer med deras namn, samt vad de har markerat, inramat i deras färg.

![En gästs markör och markering i värdens plan](shots/sharing-plan.webp)

## Ångra är ditt eget

<kbd>Ctrl Z</kbd> ångrar din senaste redigering, inte någon annans. Om någon ändrade den efter dig lämnar Lapin den som den är och talar om vem som gjorde det. Sedan går ditt ångra inte längre tillbaka än till den redigeringen.

## Säkert från grunden

- Allt mellan värden och gästerna går genom reläet (Lapins, ditt eget eller värdens eget på ett lokalt nätverk), **totalsträckskrypterat** med inbjudans nyckel. Reläet skickar det vidare och kan inte läsa det.
- En gäst kan inte öppna, spara eller läsa filer på värdens dator, och inte heller öppna ett annat projekt där.
- Lapin öppnar ingenting mot nätverket förrän du delar, och slutar när du slutar.
