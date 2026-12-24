---
title: Skicka till Twinmotion eller D5
order: 110.5
summary: Håll en Twinmotion- eller D5 Render-scen i takt med modellen: Lapin skriver om en fil vid varje sparning, och renderingsprogrammet läser in den igen med ett klick och behåller sina material.
---

**Arkiv → Exportera → Skicka till renderare…** skriver modellen till en enda fil som ett renderingsprogram läser, och håller den filen uppdaterad. Varje gång du sparar projektet skriver Lapin filen igen på samma plats under samma namn. I renderingsprogrammet trycker du på en knapp för att läsa in den på nytt, så stannar det du har ställt in där (material, växter, människor, belysning) kvar.

- **Twinmotion** läser en GLB-fil. Det fungerar med Lapin som det är.
- **D5 Render** läser en FBX-fil, som Lapin skriver genom det kostnadsfria **FBX-tillägget**. Utan det är D5 gråmarkerat i dialogrutan; **Installera från butiken** öppnar tillägget i Arkiv → Tillägg…, och sedan skickar du till D5 igen.
- **Godot** skriver samma GLB och, bredvid den, Lapins egen visare för den gratis Godot-motorn, som läser in modellen på nytt av sig själv efter varje sparning (se [Skicka till Godot](#skicka-till-godot) nedan).
- **Annan (GLB)** skriver samma GLB för alla andra program som läser in en fil på nytt (Blender, en webbvisare).

Skicka till renderare fungerar endast i skrivbordsappen: webbläsaren har ingen fil den kan hålla uppdaterad. I webbläsaren använder du **Exportera 3D…** i stället (se [Import och export](import-export.md#3d-modeller)).

![Skicka till renderare, med Twinmotion valt](shots/send-to-renderer.webp)

## Skicka modellen

1. Spara projektet en gång, så att filen har en mapp att läggas i. Som standard hamnar den bredvid projektet, som *House.render.glb* för *House.lapin*; **Välj…** lägger den någon annanstans.
2. Välj **Renderare**.
3. Välj **Vy**: **hela modellen**, eller en sparad 3D-vy, vilket skickar det som den vyn visar. Med faser väljer du **Fas** för att skicka byggnaden så som den står vid fasens slut. **Origo** är projektets baspunkt om du inte väljer annat, så att modellen stannar på plats i renderingsprogrammet när mätpunkten (survey point) flyttas.
4. **Ta med**: **modellens ljus** (panelljus blir spotlights, och dialogrutan anger det), **vykamerorna** (en per sparad 3D-vy, namngiven efter den) samt **solen**, vid den dag och det klockslag som den främsta 3D-vyn har (**Vy → Sol och skuggor**).
5. **Växter**: **Lapins realistiska växter** (standard) eller **Enkla kroppar (att ersätta i renderaren)**; se [Den realistiska modellen](#the-realistic-model) nedan.
6. Lämna **Håll uppdaterad (skriv om vid sparning)** ikryssad och klicka på **Skicka**.

Första gången importerar du filen i renderingsprogrammet så som du importerar vilken modell som helst. Därefter, varje gång du sparar i Lapin, trycker du på **Reimport** i Twinmotion eller **Läs in igen** i D5. Lapin ber aldrig renderingsprogrammet att läsa in filen av sig självt: ingetdera programmet låter ett annat program göra det utan ett eget insticksprogram.

Att skicka till en renderare som redan har en länk redigerar den länken: filen stannar där den är, och **Uppdatera och skriv** skriver den genast igen med de nya alternativen. För att skicka en andra kopia någon annanstans klickar du på **Ny länk…** bredvid filen.

## Den realistiska modellen

Filen rymmer modellen så som 3D-vyn visar den i **Vy → Visningskvalitet → Realistisk**, inte dess enkla färgade kroppar:

- **Träd, buskar, häckar, gräs och grödor** är den realistiska vyns egna växter, var och en så som den står i vyn: samma stam, grenar och löv, samma plats, vridning, storlek och nyans. De växter ett tillägg lägger till följer med också (trädgårdens tomater, majs och blommor). Filen sparar en kopia av varje växtsort och placerar ut den många gånger, så ett fält med tusen växter förblir litet, och Twinmotion tar in det som instanser.
- **Materialen bär sina texturer**: det tegel, den betong, det trä, den puts, sten eller de plattor som den realistiska vyn ritar på dem, i sin färg och i sin storlek. Ett material med en egen bild behåller sin bild.
- Växternas material är få och namngivna efter vad de är, *Leaves (Lime)*, *Grass (Lawn)*, *Bark (broadleaf)*, så att du kan byta ut dem i renderingsprogrammet precis som alla andra.

Varje växt är ett eget objekt under sin plantering (*Lime 1*, *Lime 2*…), så du kan också dölja eller ersätta dem där. Om du hellre vill använda renderingsprogrammets egna träd väljer du **Enkla kroppar (att ersätta i renderaren)**: varje plantering går då ut som den enkla kropp som de övriga vyerna ritar, en platshållare att sätta renderingsprogrammets växter på.

De realistiska växterna följer med i GLB-filer. FBX-filen för D5 bär tills vidare de enkla kropparna (med texturerna).

Om du ändrar en plantering och filen skrivs innan Lapin har låtit dess nya växter växa ut (en automatisk sparning i en delad session, ett ögonblick efter ändringen), går den planteringen ut som sin enkla kropp en gång, och länkens anteckningar anger det; nästa sparning eller **Skriv nu** lägger tillbaka dess växter. Himlen, marken runt tomten och ljuseffekterna i den realistiska vyn är renderingsprogrammets egna, och följer inte med i filen.

## Vad renderingsprogrammet behåller

Twinmotion och D5 känner igen det du ställt in genom objektets namn, materialets namn och objektets plats i filens träd. Lapin håller alla tre likadana från en skrivning till nästa:

- **Objekten behåller sina namn.** Varje element namnges efter sitt namn och GlobalId första gången det skrivs, och behåller det namnet även om du byter namn på det i Lapin.
- **Materialen behåller sina namn.** Ett material behåller det namn det hade första gången filen skrevs, även när du byter namn på det i Lapin, så att renderingsprogrammet inte förlorar det du ställt in på det. Ett nytt material kommer in under sitt eget namn. För att ändå ge filen de nya namnen väljer du **Byt namn på material i renderaren…** på länkens status (nedan): renderingsprogrammet ser då varje omdöpt material som ett nytt, utan det du ställt in på det där. Ångra tar tillbaka namnbytet.
- **Trädet förblir likadant**: projektet, byggnaden, en grupp per våningsplan, elementen. Ett element som flyttas till ett annat våningsplan byter plats i trädet, och Twinmotion återställer det du ändrat på det objektet. Efter en sådan skrivning visar länkens status en varning, med elementen namngivna i verktygstipset. Om du ofta flyttar element mellan våningsplan bockar du för **Platt (utan våningar)**: varje element ligger då rakt under byggnaden, och en flytt mellan våningsplan ändrar ingenting i trädet.

Materialen lämnar Lapin kompletta (färg, texturer, strävhet, metalliskhet, glas), så ett material som renderingsprogrammet återställer ser ändå rätt ut.

## Länken i statusraden

![Länkens status i den undre listen](shots/send-to-renderer-status.webp)

Varje länk visas i den undre listen som *Twinmotion · House.render.glb · 12:03*: renderingsprogrammet, filen och när den senast skrevs. Den snurrar medan filen skrivs, och blir röd om den inte kunde skrivas (en fil låst av ett annat program, en mapp utan skrivrättighet); dess verktygstips säger varför. Sparning misslyckas aldrig på grund av en länk.

Klicka på den för dess meny:

- **Skriv nu** skriver filen genast, även när ingenting ändrats.
- **Redigera…** öppnar dialogrutan på den här länken.
- **Byt namn på material i renderaren…** ger filen materialens nuvarande namn (se ovan).
- **Visa i mapp** öppnar filens mapp.
- **Öppna i Twinmotion** eller **Öppna i D5 Render** öppnar filen med det program som din dator öppnar den typen av fil med. För en länk till Godot öppnar **Öppna i Godot** Lapins visarprojekt i Godot.
- **Stoppa** tar bort länken. Filen stannar där den är; renderingsprogrammet behåller sin scen.

En länk är en del av projektet: den sparas med det, kommer tillbaka när projektet öppnas och ångras som vilken ändring som helst.

## Skicka till Godot

[Godot](https://godotengine.org) är en gratis spelmotor med öppen källkod (MIT). Med **Godot** valt som renderingsprogram skriver Lapin GLB-filen och, bredvid den, ett litet eget Godot-projekt: för *House.render.glb* mappen *House.render-godot*. Du behöver Godot 4.4 eller nyare, från godotengine.org (Lapin installerar det inte).

1. Skicka modellen till **Godot** som ovan, med **Håll uppdaterad** ikryssad.
2. Öppna mappens *project.godot* i Godot (eller **Öppna i Godot** på länkens status) och tryck på **Run** (<kbd>F5</kbd>).
3. Arbeta i Lapin som vanligt. Så länge Lapin har projektet öppet följer visaren varje ändring medan du gör den (en vägg flyttad, ett material ändrat, en dörr borttagen), utan att du sparar: den hittar Lapin själv och visar *Live with Lapin* under filen i sin panel. Utan Lapin visar den filen och läser in den på nytt efter varje sparning. Kameran stannar där den var i båda fallen.

Visarens panel sitter till vänster (<kbd>H</kbd> döljer den) och är på engelska:

- **File**: filen, när den senast lästes in, hur många objekt och trianglar den har; **Reload**, **Open…** (en annan GLB), **Screenshot** (en PNG bredvid filen) och **Reload when Lapin saves**.
- **View**: hörnvyerna, ögonhöjd, uppifrån och **Frame**; kamerorna från de sparade 3D-vyerna, när filen har dem; synfältet och hastigheten för <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> (gå) och <kbd>Q</kbd> <kbd>E</kbd> (ner, upp).
- **Walk**: **Walk in first person** (eller <kbd>V</kbd>) sätter dig på fötter: utifrån på marken framför det som mitten av vyn visar; inomhus på golvet du tittar på. Musen tittar runt, <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> går, <kbd>Shift</kbd> springer, <kbd>Space</kbd> hoppar, ett klick namnger elementet under hårkorset, och <kbd>V</kbd> eller <kbd>Esc</kbd> lämnar läget. Golv bär dig och väggar stoppar dig; trappsteg upp till 40 cm tar du. Du ställer in ögonhöjd och gånghastighet; **Pass through doors and plants** låter dig gå genom dörrar (på som standard); med **Floors and walls** avstängt flyger du genom allt (<kbd>E</kbd> <kbd>Q</kbd> upp och ner). **Carry a lantern** lyser upp rummen omkring dig medan du går, för en modell utan egna ljus; modellens egna ljus (skickade med **modellens ljus**) lyser upp den som de är.
- **Sun**: **Lapin's sun** tar solen som filen innehåller (kryssa i **solen** när du skickar); eller ställ själv in dess riktning, höjd, styrka och färgtemperatur, samt skuggorna.
- **Sky and light**: exponering, himmelsljus, dis, global belysning, ambient ocklusion, indirekt ljus och sken.
- **Ground**: ett markplan under modellen (överst på modellens terräng, när den har en) och dess färg.
- **Storeys**: dölj eller visa varje våning (inte med **Platt (utan våningar)**).
- **Element**: klicka på ett element för att se dess namn, GlobalId, klass, typ och våning; **Hide**, **Isolate** och **Show all**.
- **Quality**: Fast, Balanced eller Best, för långsammare eller snabbare datorer.

I vyn drar du med vänster knapp för att orbitera, med höger eller mittknappen för att panorera, och vrider hjulet för att zooma. Det du ställer in i panelen sparas till nästa gång. Lapin skriver om visarens skript när ett nyare Lapin för med sig en nyare visare, om du inte har ändrat dem själv; projektfilen och scenen kan du ändra i Godot som du vill.

## Skicka till Blender

**Arkiv → Exportera → Skicka till Blender…** håller en Blender-scen i takt med modellen. Lapin skriver modellen i en mapp du väljer som `lapin-live.glb` (de upprepade formerna skrivs en gång) med en `manifest.json` bredvid, och tillägget **Lapin LiveSync** i Blender läser in den igen och behåller det du gjort i Blender: dina egna material med samma namn, kameror, ljus och världen. Det finns i skrivbordsappen; webbläsaren har ingen mapp att skriva i.

![Skicka till Blender: mappen och Håll synkroniserad](shots/send-to-blender.webp)

- **Mapp.** Dit de två filerna går; **Välj…** väljer den. Lapin minns mappen för varje projekt på den här datorn och föreslår första gången en mapp `blender-sync` bredvid ett sparat projekt.
- **Håll synkroniserad.** Skriver modellen igen efter varje ändring, en stund efter att du slutat redigera. Utan den skriver **Skicka** en gång. Medan den går finns en **Blender**-markör med tidpunkten för den senaste skrivningen i statusfältet: klicka på den för **Skriv nu**, **Redigera…**, **Visa i mapp** och **Stoppa**. Att öppna ett annat projekt avslutar den.
- **Så installerar du tillägget i Blender** öppnar den här guiden. Tillägget är filen `scripts/blender-livesync/lapin_livesync.py` i Lapins källkod (github.com/Ciuntuc-BIM-Studio/lapin-pro): välj i Blender **Edit → Preferences → Add-ons → Install…**, peka ut filen och kryssa i det. Dess panel finns i 3D-vyns sidopanel (<kbd>N</kbd>) under fliken **Lapin**: välj samma mapp och sedan **Sync Now**, eller **Auto Sync** för att läsa in på nytt varje gång Lapin skriver.

![Blender-markören och dess meny](shots/send-to-blender-status.webp)

Inget av Blender-scenen går tillbaka till Lapin: länken går åt ett håll, från modellen till Blender.
