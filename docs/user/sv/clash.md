---
title: Kollisionskontroll
order: 58
summary: Hitta var modellens element korsar varandra eller kommer för nära: sökmängder efter regler, hårda tester och frigångstester mellan dem, kollisioner som följs från körning till körning, visade i 3D och skickade som BCF.
---

**Hantera → Kollisionskontroll** hittar var modellens element korsar varandra eller kommer närmare än de borde. Den fungerar lika bra på Lapins egna element som på länkade IFC- och Fragments-filer, så den samordnar även de modeller som andra discipliner skickar till dig.

![Kollisionskontroll, bredvid 3D-vyn](shots/clash-dialog.webp)

## Tester och mängder

Ett **kollisionstest** jämför två **sökmängder**: mängd A mot mängd B, eller en mängd mot sig själv. Ett projekt börjar med tre mängder (Bärverk, Installationer, Arkitektur) och tre hårda tester: Bärverk × Installationer, Installationer × Installationer och Arkitektur × Installationer.

- **Hårda** tester hittar element som korsar varandra. Deras **tolerans** (5 mm som standard) bortser från så grunda intrång, så att ett ytskikt som ligger 3 mm in i en vägg inte rapporteras.
- **Frigångstester** hittar element som ligger närmare varandra än ett angivet avstånd (50 mm som standard), liksom korsningar.

Vissa par testas aldrig, eftersom de är avsedda att mötas: en vägg och dörren eller fönstret som fyller dess öppning, delarna i samma sammanställning, väggar som möts i ett hörn samt element som är fästa vid varandra (en balk placerad på en pelare, en vägg ansluten till ett tak).

![Inställningarna för ett test](shots/clash-test.webp)

## Köra och följa upp kollisioner

**Kör test** kör det aktuella testet; **Kör alla** kör alla tester som är aktiverade. Ingenting körs av sig självt: resultaten ligger kvar i projektet tills du kör testet igen, och dialogrutan anger när modellen har ändrats sedan dess.

Varje kollision behåller sitt nummer från körning till körning. En kollision som hittas för första gången är **Ny**; hittas den igen är den **Aktiv**. Markera den manuellt som **Granskad** eller **Godkänd**, ge den till någon (**Tilldelad**) och skriv **Anteckningar**. En kollision som en körning inte längre hittar blir **Åtgärdad**; om den kommer tillbaka öppnas den igen, med samma nummer.

Klicka på en kollision för att se den i 3D. Lapin markerar de två elementen, lägger en snittbox runt platsen där de möts och betraktar dem från sidan, så att du ser röret genom väggen snarare än väggens yta. **ensam i 3D** döljer allt annat; pilarna stegar igenom kollisionerna en i taget. Dialogrutan stannar till höger, så att du kan flytta kameran medan den är öppen.

![Ett rör genom en vägg, inramat av kollisionen](shots/clash-3d.webp)

**BCF** gör varje öppen kollision (eller de du har markerat) till en anmärkning av typen Kollision, med sin vy, och sparar dem som en BCF-fil för andra BIM-verktyg; skickar du igen uppdateras samma anmärkningar. **CSV** sparar listan för ett kalkylblad.

## Sökmängder

**Sökmängder** innehåller reglerna som väljer ut en mängds element. De skrivs i den editor som Snabbval och vyfiltren använder (se [Snabbval](interface.md#quick-select)). En regel läser ett fält hos elementet (dess klass, fördefinierad typ, typ, våning, material, namn, länkad fil, kategori, grupp, faser, valfri parameter som text eller valfritt projektfält) med en operator: är, är inte, innehåller, innehåller inte, börjar med, är mindre än, är högst, är större än, är minst, ligger mellan (vilkendera änden kan lämnas tom), är en av, är ingen av, har ett värde, saknar värde. Tal läses som folk skriver dem: ”600 mm” är 600. **Lägg till en grupp** nästlar egna regler, alla eller någon av dem, som ytterligare en regel.

En mängd tar med de element som uppfyller någon regel, eller varje regel. En ”inte”-regel tar alltid bort element, och en mängd utan någon regel som lägger till element innehåller allt. Antalet bredvid mängden visar hur många element reglerna tar med medan du skriver.

![Reglerna i en sökmängd](shots/clash-sets.webp)

## Grupper, rapporter och moln

Listan grupperar sina kollisioner **efter våning**, **efter element** (det element som ingår i flest kollisioner tar dem, sedan nästa), **efter klass** eller **efter status**. En grupps kryssruta markerar alla dess kollisioner, så att du kan ge dem en status tillsammans.

![Kollisioner grupperade efter element](shots/clash-groups.webp)

De här grupperna beräknas när du ber om det, och en ny körning grupperar om dem. För att behålla dem med en egen status sparar **Spara grupper** de visade grupperna (efter våning, element eller klass) med testet; eller markera några kollisioner och använd **Gruppera** för att spara dem som en grupp. Visade som **Sparade grupper** har varje grupprad sin egen **status** (Ny, Aktiv, Granskad, Godkänd, Åtgärdad), vem som har den och anteckningar, och dess namn kan ändras. Sätter du en grupps status sätts varje kollision i den; ändras en enskild kollision behåller gruppen sin status och visar *blandad*. En körning behåller grupperna: en grupp vars alla kollisioner är åtgärdade blir åtgärdad, och en åtgärdad grupp öppnas igen (Aktiv) när en av dess kollisioner hittas på nytt. **Upplös grupp** tar ut de markerade kollisionerna ur sina grupper, och knappen på en grupprad löser upp gruppen; kollisionerna finns kvar. En kollision ligger i högst en sparad grupp.

![Sparade kollisionsgrupper, var och en med sin egen status](shots/clash-kept-groups.webp)

Visade som sparade grupper gör **BCF** en anmärkning per grupp (de som har en markerad kollision, annars alla): dess status följer gruppens (Ny och Aktiv öppen, Granskad pågående, Godkänd stängd, Åtgärdad åtgärdad), dess etiketter anger gruppens status och dess vy markerar alla element i dess kollisioner. **XML** och **PDF** skriver ut varje grupp med dess status och vem som har den.

- **XML** skriver kollisionerna så som Navisworks skriver sina kollisionsrapporter, i sina grupper, så att andra samordningsverktyg kan läsa dem.
- **PDF** skriver ut listan på A4, grupperad på samma sätt.
- **HTML** skapar en sida med en bild av varje öppen kollision, inramad i 3D-vyn i tur och ordning.
- **Markera i vyn** ritar de öppna kollisionerna i den aktuella planen, sektionen eller fasaden som röda moln märkta test.kollision (2.14: det andra testet, kollision 14), endast på skärmen. Ett klick på ett moln markerar elementet.

![Kollisioner som moln i en plan](shots/clash-marks.webp)

Ett projekt startar också med ett fjärde test, **Öppningar för MEP**: kontrollen från fliken **Öppningar för MEP** (samma fönster: Hantera → Kollisionskontroll) körd som ett test, så att dess problem numreras och följs upp som de andra. Dess djup är hur mycket en dragning saknar från sin öppning.

Ett hårt test hittar också ett element som ligger helt inuti ett annat, där inga ytor korsar varandra: ett rör som glömts kvar inne i ett bjälklag. Dess djup är det inre elementets minsta bredd.

> Lapins egna MEP-dragningar kan själva skära sina öppningar i väggar och bjälklag (Hantera → Projektinställningar… → Skärordning). Då är ett rör genom en vägg inte en kollision: väggen har sin öppning. Fliken **Öppningar för MEP** i det här fönstret (Hantera → Kollisionskontroll) kontrollerar de öppningarna.

Kollisionskontrollen följer utformningen, siffrorna och testerna i [BimGo](https://github.com/aussieBIMguru/BimGo), av Aussie BIM Guru (MIT-0), omskriven i Lapin.
