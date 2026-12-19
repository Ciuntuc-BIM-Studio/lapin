---
title: IDS-kontroller
order: 127
summary: Kontrollera modellen mot en IDS-fil (buildingSMART IDS 1.0), de informationskrav en beställare eller BIM-samordnare lämnar över; se vad som faller igenom och var, gör om bristerna till anmärkningar, exportera en rapport och låt kontrollerna köras innan ett ärende går till CDE-servern.
---

En **IDS** (Information Delivery Specification) är en liten fil, `.ids`, som anger vad en modell måste innehålla: vilka klasser och typer, vilka attribut, egenskapsuppsättningar och värden, klassifikationer, material samt vad som ingår i vad. Beställare och BIM-samordnare skriver dem med valfri IDS-redigerare; Lapin läser IDS 1.0, standarden från buildingSMART, och kontrollerar modellen mot den.

Lapin kontrollerar modellen **så som dess IFC-export skriver den**: det som ett annat verktyg skulle hitta i den IFC du levererar. Lapins egna egenskapsuppsättningar (`Lapin_Intent`, `Lapin_Parameters`, dina egna uppsättningar), typerna, skiktuppsättningarna och deras material, de klassifikationer du tilldelat och våningarna kan alla efterfrågas.

## Lägga till en IDS-fil

Öppna **Hantera → IDS…** och klicka på **Lägg till IDS-fil…**. Filen sparas i projektet, så den följer med `.lapin`-filen och vid sparningar till en CDE-server. Att lägga till den igen (en nyare version med samma filnamn) ersätter den; papperskorgsknappen tar bort den. Varje steg kan ångras.

En fil som inte är IDS 1.0 avvisas, med varje fel och dess radnummer: en okänd IFC-version, en egenskap med värde men utan datatyp, ett valfritt krav utan något att kontrollera, ett värde som inte är ett tal där ett tal begärs, ett mönster som inte går att läsa.

## Köra kontrollen

Klicka på **Kör kontrollen**. Varje specifikation i varje fil visar:

- **Godkänd**, **Underkänd** eller **Hoppades över** (skriven för en annan IFC-version än modellens);
- hur många element den gäller och hur många som klarar den. En *krävd* specifikation blir underkänd när ingenting i modellen motsvarar det den gäller; en *förbjuden* blir underkänd när någonting gör det.

![IDS: specifikationerna med sina resultat, en underkänd öppnad](shots/ids-results.webp)

Klicka på en specifikation för att öppna den: dess beskrivning, dess instruktioner, dess krav och varje brist, med elementet, vad det har och vad som krävs (till exempel *no Office_Data.Code — Office_Data.Code*). Klicka på en brist för att markera elementet och se det i 3D; **Markera de underkända elementen** markerar dem alla. En stor modell listar de första bristerna; **Mer** tar fram resten.

Kontrollen läser värden så som IDS anger: texter exakt, tal i meter, kvadratmeter och kubikmeter oavsett vilka enheter modellen använder, inom en miljondel; **true** och **false** för ja och nej. Den ändrar ingenting i modellen.

## Anmärkningar och rapporten

**Skapa anmärkningar** skapar en anmärkning (ett BCF-ärende) för varje underkänd specifikation, med dess underkända element markerade och bristerna i beskrivningen, i ett enda ångra-steg. Om kontrollen körs igen och anmärkningarna skapas på nytt uppdateras samma anmärkningar i stället för att nya läggs till. I ett projekt som ligger på en CDE-server skickas anmärkningarna till servern med **Synka ärenden**, direkt när du är inloggad.

**Rapport (XLSX)** skriver en arbetsbok: en sammanfattning, varje specifikation, varje brist med sitt GlobalId.

## Innan ett ärende går till CDE-servern

När projektet har IDS-filer kör **Hantera → Ärende… → På CDE-servern** dem före **Skicka för godkännande** och listar det som faller igenom. Med projektinställningen påslagen (**En underkänd specifikation stoppar inlämningen**, i Hantera → IDS…) väntar inlämningen tills bristerna är åtgärdade, eller tills du bockar i **Skicka in trots IDS-felen** och skriver varför: anteckningen följer med inlämningen så att granskaren läser den. Detsamma gäller för **Skapa utgåvetaggen nu**. **Kör före Skicka för godkännande** stänger av kontrollen för projektet.

I **Arkiv → Samarbeta → Samarbeta… → Publicering** är fliken **IDS** samma panel.

## IDS-filer på CDE-servern

En CDE-server kan hålla egna IDS-filer för ett projekt och kontrollera modellen vid varje inlämning mot dem, varvid godkännandet räknar in det som hittas: se [IDS på servern](cde-server.md#ids-pa-servern). **Kontrollera på servern**, i Hantera → Ärende… → På CDE-servern, kör dem på den commit som just sparats innan du skickar in. Filerna som sparas i projektet (denna panel) och de på servern är åtskilda och kopieras mellan dem bara när du ber om det: **Hämta serverns IDS-filer till det här projektet** (i denna panel, för redigerare och ägare, när projektets server erbjuder IDS) listar serverns filer, var och en som **Ny**, **Lika** eller **Ändrade** (en fil med samma namn här men annat innehåll); bocka i de du vill ha och klicka på **Kopiera de ikryssade filerna**. Att ersätta en ändrad fil bekräftas först, och alla kommer in som ett enda ångra-steg. Åt andra hållet använder ägare **Lägg det här projektets IDS-filer på servern** i Publicering → IDS på servern.

## Vad IDS 1.0 inte kontrollerar

IDS 1.0 läser ingen geometri, inga kollisioner och inga beräkningar: för det använder du [Kollisionskontroll](clash.md) och [kontrollerna före ett ärende](cde.md). IFC2X3:s mappning av förekomstklasser till typer tillämpas inte (Lapin skriver IFC4).
