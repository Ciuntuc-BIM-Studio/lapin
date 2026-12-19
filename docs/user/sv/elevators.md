---
title: Hissar
order: 43
summary: Hissar från en konfigurator med tolv typer dimensionerade efter EN 81-20 och EN 81-70, samt runda vakuumhissar för småhus, med schakt, schaktgrop, topphöjd, maskinrum, korg- och schaktdörrar, öppningar i de bjälklag de passerar, planritningar på varje våningsplan, en förteckning och IFC.
---

## Placera en hiss

**Arkitektur → Hiss** (<kbd>LF</kbd>) placerar ut en hiss med ett klick i planen. Klicket anger mitten av hisschaktet, och dörrarna vetter nedåt i planen (vrid den med 0°, 90°, 180° eller 270° i kommandoraden, eller senare med dess grepp). Hissen går från planens våningsplan till projektets översta våningsplan och stannar på varje våningsplan däremellan. Konfiguratorn öppnas direkt.

Medan verktyget är aktivt visar kommandoradens fält och egenskapspanelen **stilen** som placeras: en av de tolv typerna i katalogen eller en av projektets egna stilar.

## Konfiguratorn

![Hisskonfiguratorn med den rullstolsanpassade stilen](shots/elevator-configurator.webp)

Stilarna ligger till vänster. En stil fyller i alla fält, och du kan sedan ändra vilket fält som helst för hand. Katalogen innehåller följande typer:

| Stil | Personer | Märklast | Korg (mm) | Drivning |
|---|---|---|---|---|
| Liten bostadshiss | 4 | 320 kg | 900 × 1000 | maskinrumslös |
| Standard personhiss | 6 | 450 kg | 1000 × 1250 | maskinrumslös |
| Medelstor personhiss | 8 | 630 kg | 1100 × 1400 | lina, maskinrum upptill |
| Stor personhiss | 10 | 800 kg | 1350 × 1400 | lina |
| Tung personhiss | 13 | 1000 kg | 1600 × 1400 | lina, 1,6 m/s |
| Rullstolsanpassad | 8 | 630 kg | 1100 × 1400, dörr 900 | EN 81-70 typ 2 |
| Sänghiss för sjukhus | 17 | 1275 kg | 1200 × 2300 | lina, genomgående korg |
| Varuhiss | 26 | 2000 kg | 1500 × 2700 | lina, 0,5 m/s |
| Hydraulisk (låghus) | 8 | 630 kg | 1100 × 1400 | hydraulkolv, aggregatrum bredvid schaktet |
| Maskinrumslös (MRL) | 13 | 1000 kg | 1100 × 2100 | maskineri i schakttoppen |
| Panoramahiss i glas | 8 | 630 kg | 1100 × 1400 | glaskorg i glasschakt |
| Villahiss | 3 | 250 kg | 800 × 950 | 0,15 m/s, grund grop |

Till höger finns tre flikar:

- **Korg och last**: drivningen (lina, maskinrumslös, hydraulisk, villahiss), märklast och antal personer, hastighet, tillgänglighetstyp (EN 81-70 typ 1, 2 eller 3), korgens bredd, djup och höjd, glaskorgväggar, brandhiss, utrymningshiss. **Last och personer från korgen** ställer in den minsta märklast som EN 81-20 ger för korgens area, samt antalet personer den rymmer.
- **Dörrar och stannplan**: en entré eller två (genomgående korg), dörrens bredd och höjd, centralöppnande eller sidoöppnande samt antal dörrblad (två eller tre blad skjuts in bakom varandra), översta stannplanet och vilka våningsplan hissen stannar på. Ett våningsplan som hissen passerar utan att stanna behåller schaktväggen sluten och har ingen schaktdörr.
- **Schakt**: sida för motvikten (eller för en hydraulisk hisskolv), schaktgropen under det nedersta stannplanet och topphöjden över det översta (båda följer drivningen och hastigheten tills du anger egna mått), maskinrummet (upptill för linhiss, bredvid schaktet nertill för hydraulisk hiss, inget i övriga fall), schaktväggarna (en väggtyp i projektet eller betong med en tjocklek du anger), glasschakt, samt rotation.

![Sektionen genom korgen, från schaktgropen till maskinrummet](shots/elevator-section.webp)

Förhandsvisningen visar planen vid det nedersta stannplanet och, på de andra flikarna, en sektion genom korgen med varje stannplan (betjänade stannplan i rött, passerade streckade). Under den visas vad EN 81 säger: en korg som är större än dess märklast tillåter, fler personer än lasten eller arean medger, en tillgänglig korg eller dörr som är för liten, eller en hydraulisk hiss med en lyfthöjd över cirka 18 m. Nedanför står schaktets fria och yttre mått, korgens area jämfört med vad lasten tillåter, stannplanen, lyfthöjden och de bjälklag schaktet öppnar.

**Verkställ** ändrar hissen i ett ångringssteg. **Spara som stil…** sparar den som en stil i projektet; **Uppdatera stil** sparar om den så att alla hissar av den stilen följer med. En projektstil kan byta namn eller tas bort (dess hissar behåller sitt utseende).

## En rund vakuumhiss

![Konfiguratorn för en rund vakuumhiss: dess rör och våningsplanens dörrar som vetter åt varsitt håll](shots/vacuum-lift-configurator.webp)

För ett småhus är en **vakuumhiss** ett transparent rör med en kabin som lyfts av luft: inget schakt, ingen schaktgrop och inget maskinrum. Tre stilar i fältets grupp **Vakuum** placerar ut en sådan:

| Stil | Personer | Märklast | Rör (utvändigt) | Dörr |
|---|---|---|---|---|
| Vakuumhiss, en person | 1 | 160 kg | Ø 750 | böjd skjutdörr |
| Vakuumhiss, två personer | 2 | 205 kg | Ø 933 | böjd skjutdörr |
| Vakuumhiss, rullstol | 2 | 240 kg | Ø 1300 | slagdörr |

Värdena är riktvärden: tillverkarens data och EN 81-41 avgör. I konfiguratorn:

- **Korg och last**: rörets ytterdiameter (knapparna Ø 750, Ø 933 och Ø 1300, eller valfritt mått du anger), kabinens diameter (120 mm mindre än röret tills du anger ett eget mått), kabinens höjd, rör i polykarbonat eller glas, samt färger på röret och kabinen.
- **Dörrar och stannplan**: schaktdörrarna (böjd skjutdörr, slagdörr eller ingen vid öppet stannplan), deras bredd, höjd och karm, kabinens dörr (böjd skjutdörr eller ingen), samt vinkeln dörrarna vetter åt (0° framåt, 90° åt höger). Varje stannplan som betjänas har en egen lista bredvid sig: **Som dörrarna**, eller en egen vinkel, så att en dörr kan vetta mot ett annat rum på varje våningsplan.
- **Rör och stomme**: stommens pelare (antal och storlek; två står bredvid den nedersta dörren, de övriga runt röret, och en pelare som skulle hamna i en annan våningsskaktdörr utelämnas), stommens färg, ringbalken i varje bjälklag som passeras, toppenheten upptill och bottenringen den står på.

Röret står på sin bottenring på det nedersta våningsplanet och öppnar ett runt hål i varje bjälklag ovanför, där ringbalken fyller ut öppningen; när toppenheten når upp i nästa bjälklag öppnas även det bjälklaget. I plan skärs röret och pelarna, kabinen visas som en cirkel med kryss, en skjutdörr visar sitt dörrblad och streckat vart den skjuts, och en slagdörr visar sitt öppna dörrblad med slagbåge.

![En vakuumhiss i 3D, där röret stiger genom övervåningens bjälklag](shots/vacuum-lift-3d.webp)

## I ritningarna

![En hiss i plan: schaktet skuret, korgen med sitt kryss, motvikten och schaktdörrarna](shots/elevator-plan.webp)

Schaktet öppnar varje bjälklag som det passerar genom, med en egen öppning i varje bjälklag. När du flyttar, vrider eller kopierar hissen, eller ändrar dess våningsplan, följer öppningarna med. För ett bjälklag som ritas efter hissen: **Arkitektur → Schaktöppningar** öppnar det och anger hur många öppningar som skapades (eller att alla bjälklag redan är öppnade). Verktyget öppnar bjälklagen för hissar och rulltrappor som redan är placerade; det ritar inget schakt på egen hand.

Varje planvy för ett våningsplan som hissen når ritar ut den: schaktväggarna skurna, korgen med sitt diagonalkryss, motvikten med sin diagonal (en hydraulisk hisskolv som en cirkel), och på de våningsplan där den stannar schaktdörrens och korgdörrens blad, streckade där de skjuts in när de är öppna. Sektioner och fasader ritar hela schaktet, schaktgropen, schakttoppen, maskinrummet, korgen vid det nedersta stannplanet och schaktdörrarna. I 3D står korgen vid det nedersta stannplanet med stängda dörrar.

![En hiss i 3D, med maskinrummet över huset](shots/elevator-3d.webp)

## Egenskaper, förteckning och IFC

![En hisses egenskaper](shots/elevator-properties.webp)

Markera en hiss för att ändra dess nedersta och översta stannplan, bocka för de våningsplan den stannar på, välja schaktets väggtyp, läsa varningar från EN 81 och öppna **Konfigurator…**. Dess fält (drivning, last, korg, dörrar, schaktgrop, topphöjd…) finns nedanför; de som inte gäller döljs (inget maskinrum för en maskinrumslös hiss, ingen motviktsida för en hydraulisk). Dra i mittgreppet för att flytta den och i greppet framför dörrarna för att vrida den. **Flytta**, **Kopiera**, **Rotera** och **Spegla** fungerar som för alla element; en speglad hiss flyttar sin motvikt till den andra sidan.

**Arkitektur → Hissförteckning** listar varje hiss med dess typ, drivning, märklast, antal personer, korg, dörrar, de stannplan den betjänar, de våningsplan den löper mellan, lyfthöjd, hastighet och schakt.

Varje hiss har en typ skapad utifrån sin variant, last och korg (Medelstor personhiss 630 kg, 1100 × 1400): likadana hissar delar den, så en prisartikel som läggs på typen (**Byggkostnad → Koppla artiklar…**) prissätter dem alla, och planeringen hittar dem via deras klass (`IfcTransportElement`).

I IFC är en hiss ett **IfcTransportElement** med den fördefinierade typen **ELEVATOR**, av en **IfcTransportElementType**, med IFC:s egna **Pset_TransportElementCommon** (`CapacityPeople`, `CapacityWeight`, `FireExit`) och **Pset_TransportElementElevator** (`FireFightingLift`, `ClearWidth`, `ClearDepth`, `ClearHeight`). Lapin läser tillbaka sin egen fil som en inbyggd hiss, med dess stannplan och bjälklagens öppningar.
