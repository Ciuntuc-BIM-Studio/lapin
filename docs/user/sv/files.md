---
title: Filer, versioner och återställning
order: 120
summary: Spara och öppna projekt, starta nya från egna mallar, kopiera och klistra in element mellan projekt, återfå osparat arbete efter en krasch och spara versioner i projektfilen.
---

<!-- video files -->

## Spara och öppna

**Arkiv → Spara** (<kbd>Ctrl</kbd> <kbd>S</kbd>) skriver en `.lapin`-fil, och **Arkiv → Öppna…** (<kbd>Ctrl</kbd> <kbd>O</kbd>) öppnar en.

Om ett annat Lapin-fönster på den här datorn redan har filen öppen meddelar Lapin detta innan den öppnas: att spara i båda fönstren skriver över det ena fönstrets arbete med det andra. **Avbryt** lämnar den stängd här; **OK** öppnar den ändå. En Lapin-instans som har avslutats (eller kraschat) räknas inte.

- **Skrivbordsapp.** Filen sparas där du väljer.
- **Webbläsare, Chrome och Edge.** Lapin sparar till samma fil varje gång.
- **Webbläsare, Safari och Firefox.** Varje sparning frågar efter filnamnet i en liten ruta, med projektnamnet ifyllt, och laddar ner filen.

Varje export och varje fil som Lapin sparar frågar först efter namnet, med projektnamnet som förslag: skrivbordets spardialog, i Chrome och Edge webbläsarens egen spardialog, och i andra webbläsare Lapins ruta.

En `.lapin`-fil innehåller hela projektet: modellen, vyerna, ritbladen, materialen med egna bilder och versionerna.

## Projektmallar

En mall är ett projekts upplägg utan dess modell, så att de typer och inställningar du gör en gång startar varje nytt projekt. **Arkiv → Spara som mall…** behåller projektet öppet under ett namn: dess vägg-, golv-, dörr-, fönster-, trapp-, innertaks- och konstruktionstyper, dess material och profiler, dess enheter och ritningsstandarder (text-, mått- och etikettstilar, lager), dess vystilar, våningar, vyer, ritblad och ritningshuvuden, samt det i projektinformationen som hör till kontoret (projektören, vem som signerar). Den sparar inga element (inga väggar, inga ritningar, inga rum), inga ärenden eller anmärkningar, inga kalkyler eller förteckningar, och inte jobbets egen information (nummer, beställare, tomt och bygglov).

För ett projekt som redan påbörjats hämtar **Arkiv → Importera → Importera typer från ett projekt…** bara de typer du väljer från en annan `.lapin`-fil, med deras material, och lämnar den filen orörd: se [Typer från ett annat projekt](extensions.md#typer-fran-ett-annat-projekt).

**Arkiv → Ny från mall…** (även på startskärmen) listar mallarna, med **Lapin-standard** först. **Nytt projekt** på en rad startar ett projekt från den: det har ingen fil ännu och egna GlobalId:n. Välj en mall till vänster på dess rad, eller i **Arkiv → Inställningar… → Allmänt → Nya projekt**, så startar **Arkiv → Nytt projekt** från den varje gång; **Lapin-standard** återgår till Lapins egen start.

![Projektmallar: Lapins standard och dina egna](shots/project-templates.webp)

- **Skrivbordsapp.** Mallar är `.lapin`-filer i din Lapin-mapp, sparade tillsammans med dina inställningar.
- **Webbläsare.** Mallar sparas i webbläsaren: exportera dem för att spara en fil.

**Exportera** sparar en mall som en `.lapin`-fil för att kopieras till en annan dator eller delas med ett kontor, och **Importera…** läser in en. Vilket projekts `.lapin`-fil som helst fungerar också: dess modell utelämnas. **Ny från en fil…** startar ett projekt från en sådan fil utan att spara mallen.

## Återställa osparat arbete

Lapin sparar ditt osparade arbete löpande. Om appen eller datorn stannar innan du hinner spara erbjuder startskärmen att återställa det nästa gång.

## Automatisk sparning

**Arkiv → Inställningar → Språk och nya projekt → Spara → Automatisk sparning** sparar ett projekt med osparade ändringar till sin egen fil var 5:e, 10:e, 15:e eller 30:e minut. Funktionen är avstängd som standard. Den fungerar i skrivbordsappen när projektet har en fil: spara ett nytt projekt en gång med **Arkiv → Spara som…**, och därefter håller Automatisk sparning filen uppdaterad och visar *Automatiskt sparad* i förbigående. Inget sparas medan en import pågår. I webbläsaren är varje sparning en nedladdning, så Automatisk sparning körs inte där; återställningsjournalen ovan sparar ändå ditt arbete.

## Versioner

En version är projektet som det ser ut i det ögonblick du sparar det som en version: före ett kundmöte eller i slutet av ett projekteringsskede. Öppna **Arkiv → Spara version…** eller **Hantera → Versioner**.

![Versioner: spara projektet som det ser ut nu](shots/versions.webp)

Versioner ligger inuti projektfilen, och de delar som en version delar med projektet sparas bara en gång. Från listan kan du:

- byta namn på en version;
- uppdatera den till det aktuella läget, med en revision;
- jämföra den med projektet, element för element;
- återställa den, som ett steg du kan ångra;
- exportera den eller öppna den separat;
- ta bort den.

## Kopiera och klistra in, även mellan projekt

Markera element och tryck på <kbd>Ctrl</kbd> <kbd>C</kbd> (eller **Redigera → Kopiera markeringen**), öppna ett annat projekt, i detta fönster eller ett annat, och tryck på <kbd>Ctrl</kbd> <kbd>V</kbd> (**Redigera → Klistra in**). Konturen av det du kopierade följer markören från sin baspunkt, dess nedersta hörn i plan: klicka där det ska ligga, eller tryck på <kbd>Enter</kbd> för att sätta det där det var. <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>V</kbd> (**Redigera → Klistra in på plats**) placerar det direkt på dess egna koordinater. Inklistringen är ett steg du kan ångra.

![Klistra in: de kopierade väggarna vid markören i ett annat projekt](shots/clip-paste.webp)

- **Vad följer med.** Elementen du markerade med det de bär (öppningar, dörrar, fönster), deras delar, ett rums ytskikt samt de etiketter och mått som bara namnger kopierade element. Deras typer, skiktuppsättningar, material, profiler och text- och måttstilar för kopierade texter följer också med.
- **Vad projektet redan har.** Ett material med samma namn använder projektets eget. En typ som är identisk med en av projektets blir den typen; en typ med samma namn som skiljer sig kommer in som ”Namn (2)”. En text- eller måttstil med samma namn använder projektets.
- **Vilken våning.** Från ett annat projekt hamnar varje element på våningen med samma namn när projektet har en sådan, annars på den aktiva våningen, på samma höjd över den. Inom samma projekt hamnar det på den aktiva våningen, så att du kan kopiera ett rum och klistra in det på våningen ovanför. Ritade former hamnar på den våningens plan, eller på den aktiva vyn när de ritats på en sektion, en elevation eller ett ritblad.
- **Vad som inte följer med.** Själva våningarna, en koppling till ett element du inte kopierade (en väggs anslutning till en vägg som lämnades kvar), förteckningar, etappplaner och kostnadsregler. Varje kopia får ett nytt GlobalId. Ett element vars modul din utgåva av Lapin saknar utelämnas, och Lapin namnger vad som utelämnades.

Kopieringen läggs i systemets urklipp som text, så den fungerar mellan fönster i skrivbordsappen och webbläsarflikar. När inget är markerat, eller i ett textfält, kopierar och klistrar <kbd>Ctrl</kbd> <kbd>C</kbd> och <kbd>Ctrl</kbd> <kbd>V</kbd> in text som vanligt. Om webbläsaren inte låter Lapin läsa urklippet tar en inklistring i samma fönster ändå det du senast kopierade där.

## Ångra

<kbd>Ctrl</kbd> <kbd>Z</kbd> ångrar, och <kbd>Ctrl</kbd> <kbd>Y</kbd> eller <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>Z</kbd> gör om. Ikonerna **Ångra** och **Gör om** i den övre listen, bredvid namnet Lapin, gör samma sak i varje gränssnittsläge, och deras verktygstips visar vad de ångrar; även kommandopaletten (<kbd>Ctrl</kbd> <kbd>K</kbd>, skriv ”undo”) gör det.
