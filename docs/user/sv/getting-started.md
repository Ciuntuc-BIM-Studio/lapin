---
title: Kom igång
order: 10
summary: Startskärmen, ett nytt projekt, fönstrets delar, att röra sig i en ritning och att välja enheter.
---

## Medan Lapin startar

När Lapin startar visas logotypen, versionen och en rad som talar om vad programmet gör (läser in moduler, startar motorn, öppnar din arbetsyta) tills startskärmen är klar; på en långsam dator kan detta ta flera sekunder. Om motorn inte kan starta, eller starten tar mycket längre tid än vanligt, talar den raden om varför och var motorns logg finns (`lapin-host.log` i appens loggmapp), och **Stäng** tar bort startbilden.

## Startskärmen

När Lapin öppnas visar det startskärmen. **Nytt projekt** startar en tom byggnad. **Öppna projekt…** öppnar en `.lapin`-fil. De projekt du har öppnat tidigare listas under **Senaste**, vart och ett med en liten bild av sin 3D-vy som den såg ut när du sparade det (en ikon tills projektet har sparats en gång från den här datorn). Krysset bredvid ett projekt tar bort det från listan (till exempel en fil som inte längre finns; själva filen rörs inte), och **Rensa listan** tömmer listan.

Med ett projekt öppet trycker du på **Tillbaka till** *(dess namn)*, den första knappen, eller <kbd>Esc</kbd>, för att återgå till det; **Nytt projekt** är då en vanlig knapp. **Arbetsyta**, under knapparna, väljer vilka menyflikar fönstret visar (se [Gränssnittet och kortkommandona](interface.md)). Språket väljs i listan längst ner på skärmen, där varje språk namnges på sitt eget språk; hela gränssnittet ändras direkt.

**Första gången Lapin startar** frågar det vilken gränssnittsstil som passar dig: **Nybörjare** (få flikar, vyn först och tips längs vägen; det första valet), **Som Revit** (Arkitektur-flikarna, tvåbokstavskortkommandon som WA, DR och WN, Revits musbeteende), **Som AutoCAD** (alla flikar, kommandon inskrivna i kommandoraden som L, C eller TR och Enter, AutoCADs musbeteende) eller **Som SketchUp** (få flikar, enbokstavsverktyg som L, R, P, M och Q, SketchUps musbeteende). En stil ställer in gränssnittsläget, arbetsytans flikar, tangentbordsgenvägarna och om inskrivna bokstäver startar ett verktyg, samt musnavigeringen; varje del kan ändras för sig efteråt, och dina egna kortkommandon och alias sparas. **Hoppa över** lämnar allt som det är. Frågan ställs en gång; **Arkiv → Inställningar… → Allmänt → Gränssnittets stil…** tar fram valet igen. Arbetsytan **Nybörjare** (även i listan **Arbetsyta**) visar Arkitektur, Interiör, Studio, Annotera och Vy.

![Val av gränssnittets stil](shots/interface-style.webp)

**Börja från** ger ett nytt projekt förberett för sitt ändamål: **Enplanshus** (grundläggning och bottenvåning), **Tvåplanshus** (samt en övervåning), **Flerbostadshus** (bottenvåning och fyra våningsplan), **Hall eller stomme** (en våning 6 m hög, i arbetsytan Konstruktion och armering), **Endast ritning** (en våning, i arbetsytan 2D-ritning) och **Börja från en IFC** (ett nytt projekt och sedan IFC-filen som ska importeras). Varje val väljer även sin arbetsyta; våningarna kan döpas om, läggas till eller tas bort senare som i vilket projekt som helst.

**Ny från mall…** startar från en egen projektmall: de typer, material, enheter, stilar, våningar och ritblad som du ställt in en gång, utan några element. Dina mallar listas också under **Börja från**, och den som väljs i **Arkiv → Inställningar…** är den som **Nytt projekt** startar från. Se [Filer, versioner och återställning](files.md#project-templates).

![Startskärmen](shots/start-screen.webp)

Ett nytt projekt har redan tre våningar: **Grund** (−1,50), **Bottenvåning** (±0,00) och **Övervåning** (+3,00). Det öppnas på bottenvåningens plan, redo för den första väggen.

## Fönstret

![Delarna i Lapins fönster](shots/workspace.webp)

1. **Menyflikarna.** Rita, Arkitektur, Interiör, Konstruktion, Tomt, Studio, Annotera, Hantera, Kalkyl/Bygg och Vy grupperar sina respektive verktyg. **Arkiv** öppnar, sparar, importerar och exporterar. Bredvid namnet Lapin finns **Öppna**, **Spara**, **Ångra**, **Gör om** och **Publicera…** som ikoner (**Ångra** och **Gör om** med <kbd>Ctrl</kbd> <kbd>Z</kbd>, <kbd>Ctrl</kbd> <kbd>Y</kbd>).
2. **Menyfliksområdet.** Här ligger den aktuella flikens verktyg. Hovra över ett verktyg för att se dess namn och tangentbordsbokstäver; håll ner <kbd>Alt</kbd> för att se bokstäverna för alla stora verktyg samtidigt. När ett band är bredare än fönstret visar de små verktygen bara sina ikoner; gör fönstret bredare så kommer namnen tillbaka.
3. **Projektbläddraren.** Den listar våningar, planer, sektioner, elevationer, 3D-vyer, ritblad och förteckningar. Dubbelklicka på en för att öppna den i en flik. Ett projekt öppnas på bottenvåningens plan, med 3D-vyn i en flik bredvid.
4. **Vyn.** Här ritar du: en plan, en sektion, en 3D-vy eller ett ritblad. Du kan öppna flera vyer sida vid sida med de två knapparna uppe till höger i vyn.
5. **Snabbfältet.** Det ger de mest använda verktygen på siffertangenterna <kbd>1</kbd>–<kbd>9</kbd>.
6. **Kommandoraden.** Skriv ett verktygs bokstäver här och tryck på <kbd>Enter</kbd>. Medan ett verktyg körs talar raden om vad den behöver härnäst. Se [Ritning och kommandoraden](drafting.md).
7. **Egenskapspanelen.** Den visar vad som än är markerat. När inget är markerat visar den den aktiva vyn.
8. **Fråga mig.** Detta är Lapins hjälpassistent. Se [Hjälp och återkoppling](help.md).

Vill du ha mer plats för ritningen? **Vy → Gränssnitt…** väljer ett mer kompakt fönster, och sidopanelerna fälls undan. Se [Gränssnittet och kortkommandona](interface.md).

## Runt i ritningen

- **Zooma.** Vrid på mushjulet eller nyp på en styrplatta. Lapin zoomar där markören är.
- **Panorera.** Dra med mittknappen eller höger musknapp, eller med två fingrar på en styrplatta.
- **Rotera i 3D.** Dra med vänster musknapp. Med element markerade vrids vyn runt dem; annars runt punkten på modellen under markören. För att flytta ett markerat element genom att dra det, tryck och håll kvar kort på det och dra sedan; en vanlig dragning roterar alltid.
- **Visa modellen.** Tryck på knappen **Anpassa** eller dubbelklicka på mittknappen: vyn ramar in modellens huvudkropp, så att byggnaden fyller vyn även när något står långt borta (en inmätt punkt kilometer bort, en text som en importerad ritning lämnat vid sitt origo, en vilsen linje). Det som lämnas utanför räknas i ett meddelande. <kbd>ZE</kbd> ramar in allt, inklusive det som ligger långt borta. En plan öppnas inramad på samma sätt, och likaså 3D-vyn. **ZOOM** (<kbd>Z</kbd>) på kommandoraden tar ett fönster av två hörn, och i en plan, en sektion, en elevation eller en ritvy samma alternativ som i CAD: <kbd>All</kbd> (eller <kbd>E</kbd>) ramar in allt, <kbd>S</kbd> markeringen, <kbd>P</kbd> föregående vy, <kbd>A</kbd> pappersformatet, <kbd>SC</kbd> **Skala** med en faktor (<kbd>2</kbd> är dubbla hela ritningen, <kbd>0.5X</kbd> halva vyn som den är), <kbd>L</kbd> och <kbd>R</kbd> **Vänster** och **Höger** (den nya vyns nedre vänstra eller nedre högra hörn, sedan dess höjd, en punkt eller ett värde, Enter behåller nuvarande höjd), <kbd>D</kbd> **Dynamisk** (centrum för en ruta som visas i vyns storlek, sedan dess storlek med en punkt, Enter behåller den) och <kbd>EN</kbd> **Objekt** (klicka på en ritad form eller ett element: vyn ramar in det). Vänster, Höger och Dynamisk fungerar inte i en vriden plan eller på ett ritblad, vilket kommandot också anger.

## Enheter

Lapin arbetar i millimeter om du inte väljer annat. För att ändra enheterna, öppna **Hantera → Ritningsstandarder → Projekt → Enheter**, eller klicka på **Enheter** i statusraden längst ner i fönstret. Du kan välja millimeter, centimeter, meter, fot och tum eller tum. **Arearundning** på samma flik avrundar rumsareor till 0,1, 0,5 eller 1 m² ([Rum](rooms.md#area-rounding)).

![Ritningsstandarder, fliken Projekt: projektets enheter](shots/standards-project.webp)

Varje längd följer den här inställningen: panelerna, värdena du skriver in medan du ritar, kommandoraden och måttsättningen. Själva modellen sparas i meter, så att byta enhet ändrar aldrig din byggnad. Våningar och rutnätsaxlar följer den också.

I millimeter, centimeter och meter sparas och visas längder ner till en tiondels millimeter: en 12,5 mm skiva förblir 12,5 mm (1,25 cm), och heltal skrivs utan decimaler. Fot och tum går till närmaste 1/16". Mått på ritningar avrundas enligt sin måttstil.

**Skriva fot och tum.** I fot och tum eller tum skriver du en längd som den skrivs i verkligheten, med sina bråkdelar: `5'-6 1/2"`, `5' 6-1/2"`, `5'6.5"`, `6 1/2"`, `1/2"` eller `9/16"`, i panelerna, i rutan vid markören medan du ritar, på kommandoraden och i 3D-verktygen. Ett tal utan tecken är i projektets enhet: fot i fot och tum (`5 3/8` är 5 3/8 fot), tum i tum. Mellan heltalet och dess bråkdel fungerar både mellanslag och bindestreck; på kommandoraden, där mellanslag kör det som skrivits, används bindestrecket (`5-3/8`). En längd kan fortfarande ange sin egen enhet (`5 3/8in`, `240cm`), och summor som `10 1/2+1/2` räknas ihop.

### Skalor, areor och volymer i fot

I fot och tum eller tum följer resten av projektet också med:

- **Skalor** skrivs så som arkitekter och ingenjörer skriver dem i fot: **1/4" = 1'-0"** (vilket är 1:48), **1/8" = 1'-0"**, **3/16" = 1'-0"** och resten från 1/16" till 3", samt **1" = 10'-0"** till **1" = 100'-0"**. Vyns skalväljare erbjuder dessa, och det gör även nya vyer, utsnitt, ritningshuvuden (`{scale}`), vytexter på ritblad och skalstockar, som mäter i fot. En skala sparas som ett tal (1/4" = 1'-0" är 1:48), så ritbladet och PDF:en skriver ut exakt den skala du valde. En skala utanför dessa skrivs 1:n, och du kan alltid skriva in en i valfritt skrivsätt: `1/4"`, `1/4" = 1'-0"`, `1" = 20'` eller `1:50`. Dina egna **Standardskalor** kan blanda båda.
- **Areor** visas i kvadratfot (ft²) och **volymer** i kubikfot (ft³): rumsstämplar, rumsförteckningen, mängdavtagningen, Mängder i egenskapspanelen, mätverktyget och areorna för ritade former. **Arearundning** avrundar då till 0,1, 0,5 eller 1 ft².
- **Areaenhet** och **Volymenhet**, på samma flik **Enheter**, åsidosätter detta när ditt kontor arbetar annorlunda: kvadratmeter i ett projekt i fot, eller **kubikyard (yd³)** för betong. Lämnade på **som längdenheten** följer de enheterna ovan.

Modellen, mängderna och IFC-filen behåller meter, kvadratmeter och kubikmeter (IFC kräver SI), så inget konverteras två gånger. Ett metriskt projekt visar exakt det som det visade förut. Fält i förteckningar kan också visa en kolumn i ft, in, ft², yd², ac, ft³, yd³, gal eller lb.

![Ritningsstandarder, fliken Projekt, i fot och tum: area- och volymenheterna, de arkitektoniska skalorna](shots/standards-imperial.webp)

## Spara

**Arkiv → Spara** (<kbd>Ctrl</kbd> <kbd>S</kbd>) skriver en `.lapin`-fil. Se [Filer, versioner och återställning](files.md).
