---
title: Modellassistenten
order: 127
summary: Fråga en lokal AI-modell om ditt projekt, få korta rapporter och låt den föreslå egenskapsvärden som du godkänner. Endast skrivbordsappen.
---

**Assistenten** svarar på frågor om det öppna projektet med dina egna ord: hur många väggar varje våning har och hur långa de är, vilka dörrar som är bredare än 1 m, vilka som fortfarande saknar brandklass. Den skapar korta rapporter som tabeller som du kan exportera, och den kan **föreslå** egenskapsvärden (en brandklass, en status, dina egna parametrar) som du granskar och tillämpar.

Den kör en språkmodell **på din egen dator**, via [Ollama](https://ollama.com). Inget om ditt projekt lämnar datorn, och inget skickas till oss eller någon annan.

> Assistenten finns bara i **skrivbordsappen**. Webbversionen av Lapin har ingen assistent.

## Vad den kan och inte kan göra

Den **kan**:

- läsa projektet: våningar, element, deras typer, material, egenskapsuppsättningar och mängder samt förteckningar;
- räkna, summera och beräkna medelvärden (längder, areor, volymer, valfri mängd), grupperat efter våning, typ eller valfri egenskap. Lapin beräknar siffrorna; modellen rapporterar dem bara;
- föreslå egenskapsvärden, i IFC:s standarduppsättningar (`Pset_DoorCommon.FireRating`, `Pset_WallCommon.IsExternal`…) eller i dina egna;
- med ett punktmoln länkat, hitta väggar, bjälklag, dörrar och fönster i skanningen och föreslå dem som element (se [Upptäck från en skanning](#detect-from-a-scan)).

Den **kan inte**:

- rita, flytta, omforma eller ta bort något, eller skapa något annat än det den föreslår från en skanning. Den ändrar inte geometrin;
- köra kommandon eller skriva kod;
- tillämpa något på egen hand. Varje värde den föreslår väntar på dig.

En lokal modell kan missförstå en fråga. Läs svaret och kontrollera de föreslagna värdena innan du tillämpar dem.

## Kom igång

1. Installera Ollama från [ollama.com](https://ollama.com) och starta det (Ollama-appen eller `ollama serve` i en terminal).
2. Installera en modell. Den vi har testat med bäst resultat är **qwen3-coder:30b** (snabb och tillförlitlig med Lapins verktyg, kräver cirka 20 GB minne):

   ```sh
   ollama pull qwen3-coder:30b
   ```

   På en dator med mindre minne fungerar även **gemma4:12b**, men långsammare.
3. Öppna **Assistenten** i Lapin: fliken **Assistent** bredvid **Egenskaper** till höger, **Visa → Assistent**, eller <kbd>Ctrl</kbd>+<kbd>K</kbd> och skriv *Assistent*.

Lapin hittar Ollama på `http://127.0.0.1:11434` och väljer den bästa modellen du har. Kugghjulsknappen längst upp i panelen visar **Ollama-adressen**, vilken **modell** som används, den valfria **Vision-modellen** för [bildledtrådar](#vision-hints) och om Ollama körs. Endast en Ollama-instans på den här datorn accepteras.

## Fråga

Skriv en fråga och tryck på <kbd>Enter</kbd> (<kbd>Shift</kbd>+<kbd>Enter</kbd> för ny rad). Fråga på svenska, engelska, rumänska eller ett annat språk: svaret kommer på samma språk.

![Assistenten: en rapport per våning och ett förslag på brandklass för en dörr, som väntar på godkännande](shots/assistant.webp)

Medan den arbetar visar panelen varje steg på en rad, till exempel *Listed 12 of 12 · IfcDoor* eller *Computed 2 group(s) over 40 element(s)*. Håll muspekaren över ett steg för att se exakt vad den frågade efter. **Stopp** avslutar svaret; **Ny chatt** börjar om.

Listor och summor visas även som **tabeller** under svaret. Nedladdningsknappen på en tabell sparar den som en CSV-fil, för ett kalkylprogram.

Några frågor att börja med:

- *Hur många väggar finns det per våning, och vad är deras totala längd?*
- *Lista fönstren på plan 1 med deras bredd och höjd.*
- *Vilka dörrar saknar brandklass?*

## Godkänn värdena den föreslår

Fråga till exempel: *Dörrar bredare än 1 m: ge dem FireRating EI30.* Assistenten hittar dörrarna och föreslår värdena. De visas under **Föreslagna ändringar**: varje element, egenskapsuppsättning och namn, nuvarande värde och det nya värdet, med en kryssruta.

- Avmarkera det du inte vill ha; rutan i rubriken markerar eller avmarkerar alla.
- Klicka på ett elements namn för att markera det i vyerna.
- **Tillämpa** skriver de markerade värdena, alla på en gång, som **ett** steg: <kbd>Ctrl</kbd>+<kbd>Z</kbd> ångrar alltihop.
- **Avvisa** tar bort förslagen.

Värdena hamnar i elementens parametrar, som visas i panelen **Egenskaper** med sin uppsättning, och i IFC-exporten: en standardegenskap läggs i sin uppsättning (`Pset_DoorCommon`), medan dina egna hamnar i en egen uppsättning.

Reglerna som assistenten följer (och Lapin kontrollerar): en IFC-standarduppsättning (som börjar med `Pset_`) tar bara sina egna egenskapsnamn, på de element den är avsedd för; en egen uppsättning börjar aldrig med `Pset_`.

## Upptäck från en skanning

Med ett punktmoln länkat (Hantera → Länkar) har assistenten även skanningsverktygen: samma identifiering som **Hantera → Skanning → Upptäck från skanning…** ([Upptäck väggar, bjälklag, dörrar och fönster från en skanning](import-export.md#detect-walls-slabs-doors-and-windows-from-a-scan)), fast i en konversation. Fråga till exempel:

- *Upptäck väggar, bjälklag, dörrar och fönster på denna våning från skanningen.*
- *Bara det här rummet* (markera rummet först), eller *bara inuti sektionsboxen*.

Den kör identifieringen, visar kandidaterna som spökobjekt i vyerna och listar dem i en tabell, och frågar sedan om det som skanningen inte kan avgöra: typen för varje grupp av väggar med samma tjocklek, tjockleken på väggar som bara syns från ena sidan (en gång; den återanvänder ditt svar), om en öppning utan karm är en dörr eller en ren öppning, och innan den skapar nya typer. Svara med egna ord (*ja; ytterväggarna är 30 cm; den öppningen är en dörr*); du kan också säga *det där är en pelare, inte en vägg*: då tar den bort väggen och letar efter en pelare på platsen. Den hittar även pelare, balkar och trappor, och frågar vilket system rör tillhör innan den föreslår dem.

Därefter föreslår den elementen. De visas under **Föreslagna ändringar** som **Element från skanningen**, en ikryssad rad per element med dess uppmätta mått; ett klick på en rad markerar dess spökobjekt. **Tillämpa** skapar de markerade elementen, tillsammans med eventuella föreslagna egenskapsvärden, som **ett** ångersteg. Varje mått kommer från Lapins mätning av skanningen, aldrig från modellen.

### Bildledtrådar

Om du väljer en **Vision-modell** i inställningarna (en modell med bildseende i Ollama, såsom `gemma3:12b` eller `qwen2.5vl:7b`; **Ingen** som standard) kan assistenten även **titta** på kandidater: Lapin ritar bilder av dem från skanningen och vision-modellen säger vad varje bild liknar (en dörr, ett fönster, ett skåp, en öppen spis, en pelare eller pilaster, möbler…), med sin säkerhetsgrad. Fråga *titta på dörren och fönstret* eller *vad är hålet i golvhöjd?*. Det den säger är en ledtråd, som även visas bredvid kandidaten i **Skanningskandidater**: assistenten berättar vad bilderna tyder på och frågar innan den avvisar eller ändrar något, och måtten kommer fortfarande enbart från skanningen. Bilderna skickas till Ollama på den här datorn och ingen annanstans; varje granskning tar några sekunder per kandidat. Se [Bildledtrådar](import-export.md#vision-hints-optional).

![Assistentens inställningar: chattmodellen och vision-modellen](shots/scan-vision-settings.webp)
