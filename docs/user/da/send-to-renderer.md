---
title: Send til Twinmotion eller D5
order: 110.5
summary: En Twinmotion- eller D5 Render-scene følger modellen: Lapin skriver én fil igen ved hvert gem, og rendereren genindlæser den med ét klik og beholder sine materialer.
---

**Filer → Eksportér → Send til renderer…** skriver modellen i én fil, som en renderer læser, og holder filen opdateret. Hver gang du gemmer projektet, skriver Lapin filen igen samme sted under samme navn. I rendereren trykker du på én knap for at genindlæse den, og det, du har sat op der (materialer, planter, personer, lys), bliver.

- **Twinmotion** læser en GLB-fil. Det virker med Lapin, som det er.
- **D5 Render** læser en FBX-fil, som Lapin skriver gennem den gratis **FBX-udvidelse**. Uden den er D5 gråtonet i dialogen; **Installér fra butikken** åbner udvidelsen under Filer → Udvidelser…, og derefter sender du til D5 igen.
- **Godot** skriver den samme GLB med Lapins egen fremviser til den gratis Godot-motor ved siden af, som genindlæser modellen af sig selv efter hvert gem (se [Send til Godot](#send-til-godot) nedenfor).
- **Anden (GLB)** skriver den samme GLB til ethvert andet program, der genindlæser en fil (Blender, en webfremviser).

Send til renderer virker kun i desktop-appen: browseren har ingen fil, den kan holde opdateret. I browseren bruger du **Eksportér 3D…** (se [Import og eksport](import-export.md)).

![Send til renderer, med Twinmotion valgt](shots/send-to-renderer.webp)

## Send modellen

1. Gem projektet én gang, så filen har en mappe. Som standard kommer den ved siden af projektet, som *Hus.render.glb* for *Hus.lapin*; **Vælg…** lægger den et andet sted.
2. Vælg **Renderer**.
3. Vælg **Visning**: **hele modellen** eller en gemt 3D-visning, som sender det, visningen viser. Med faser vælger du **Fase** for at sende bygningen, som den står ved fasens slutning. **Origo** er projektets basispunkt, medmindre du vælger andet, så modellen bliver på sin plads i rendereren, når opmålingspunktet flytter sig.
4. **Medtag**: **modellens lys** (panellys bliver til spots, og dialogen siger det), **visningernes kameraer** (et pr. gemt 3D-visning, opkaldt efter den) og **solen** på dagen og timen fra **Vis → Sol og skygger**.
5. **Planter**: **Lapins realistiske planter** / **Enkle legemer (erstattes i rendereren)** ([Den realistiske model](#den-realistiske-model)).
6. Lad **Hold opdateret (skriv igen ved gem)** være markeret, og klik på **Send**.

Første gang importerer du filen i rendereren som enhver anden model. Derefter trykker du **Reimport** i Twinmotion eller **Reload** i D5, hver gang du har gemt i Lapin. Lapin beder aldrig selv rendereren om at genindlæse: ingen af programmerne lader et andet program gøre det uden deres eget plugin.

Sender du til en renderer, der allerede har et link, redigerer dialogen det link: filen bliver, hvor den er, og **Opdatér og skriv** skriver den straks med de nye indstillinger. For en kopi nummer to et andet sted klikker du på **Nyt link…** ved siden af filen.

## Den realistiske model

Filen indeholder modellen, som 3D-visningen viser den i **Vis → Visningskvalitet → Realistisk**, ikke dens enkle farvede legemer. **Træer, buske, hække, græs og afgrøder** er den realistiske visnings egne planter, hver som den står i visningen (samme stamme, grene og blade, samme sted, drejning, størrelse og nuance), også dem en udvidelse tilføjer (havens tomater, majs og blomster). Filen gemmer én kopi af hver slags plante og placerer den mange gange, så en mark med tusind planter forbliver lille, og Twinmotion læser den som instanser. **Materialerne bærer deres teksturer** (mursten, beton, træ, puds, sten, fliser) i deres farve og størrelse; et materiale med sit eget billede beholder billedet. Plantematerialerne er få og navngivet efter hvad de er, *Leaves (…)*, *Grass (…)*, *Bark (…)*, så du kan udskifte dem i rendereren.

Hver plante er sit eget objekt under sin beplantning (*Lind 1*, *Lind 2*…). Vil du hellere bruge rendererens egne træer, så vælg **Enkle legemer (erstattes i rendereren)**. De realistiske planter går i GLB-filer; FBX-filen til D5 har indtil videre de enkle legemer (med teksturerne). En beplantning, der ændres lige før filen skrives (en automatisk gemning af en delt session), går én gang som sit enkle legeme, og linkets noter siger det; næste gemning eller **Skriv nu** sætter planterne tilbage. Himlen, jorden omkring grunden og lyseffekterne er rendererens egne.

## Hvad rendereren beholder

Twinmotion og D5 genkender det, du har sat op, på objektets navn, materialets navn og objektets plads i filens træ. Lapin holder alle tre ens fra den ene skrivning til den næste:

- **Objekter beholder deres navne.** Hvert element får sit navn og sit GlobalId første gang, det skrives, og beholder det navn, selv hvis du omdøber det i Lapin.
- **Materialer beholder deres navne.** Et materiale beholder det navn, det havde første gang filen blev skrevet, selv hvis du omdøber det i Lapin, så rendereren ikke mister det, du har sat på det. Et nyt materiale kommer ind med sit eget navn. For alligevel at give filen de nye navne vælger du **Omdøb materialer i rendereren…** fra linkets status (nedenfor): rendereren ser så hvert omdøbt materiale som et nyt, uden det, du satte på det der. Fortryd tager omdøbningen tilbage.
- **Træet forbliver det samme**: projektet, bygningen, en gruppe pr. etage, elementerne. Et element, der flyttes til en anden etage, skifter plads i træet, og Twinmotion nulstiller det, du ændrede på objektet. Efter sådan en skrivning viser linkets status en advarsel med elementerne nævnt i dens værktøjstip. Flytter du ofte elementer mellem etager, så markér **Flad (uden etager)**: hvert element ligger så direkte under bygningen, og en flytning mellem etager ændrer intet i træet.

Materialerne forlader Lapin komplette (farve, teksturer, ruhed, metalliskhed, glas), så selv et materiale, som rendereren nulstiller, ser rigtigt ud.

## Linket i statuslinjen

![Linkets status i den nederste linje](shots/send-to-renderer-status.webp)

Hvert link vises i den nederste linje som *Twinmotion · Hus.render.glb · 12:03*: rendereren, filen og hvornår den sidst blev skrevet. Det drejer rundt, mens filen skrives, og bliver rødt, hvis den ikke kunne skrives (en fil låst af et andet program, en mappe uden skriveret); værktøjstippet siger hvorfor. Gem fejler aldrig på grund af et link.

Klik på det for dets menu:

- **Skriv nu** skriver filen straks, selv om intet er ændret.
- **Rediger…** åbner dialogen på dette link.
- **Omdøb materialer i rendereren…** giver filen materialernes nuværende navne (se ovenfor).
- **Vis i mappe** åbner filens mappe.
- **Åbn i Twinmotion** eller **Åbn i D5 Render** åbner filen med det program, din computer åbner den slags fil med. For et link til Godot åbner **Åbn i Godot** Lapins fremviserprojekt i Godot.
- **Stop** fjerner linket. Filen bliver, hvor den er; rendereren beholder sin scene.

Et link er en del af projektet: det gemmes med det, kommer tilbage, når projektet åbnes, og fortrydes som enhver ændring.

## Send til Godot

[Godot](https://godotengine.org) er en gratis spilmotor med åben kildekode (MIT). Når **Godot** er valgt som renderer, skriver Lapin GLB-filen og ved siden af et lille Godot-projekt af sin egen: for *Hus.render.glb* mappen *Hus.render-godot*. Du skal bruge Godot 4.4 eller nyere, fra godotengine.org (Lapin installerer det ikke).

1. Send modellen til **Godot** som ovenfor, med **Hold opdateret** afkrydset.
2. Åbn mappens *project.godot* i Godot (eller **Åbn i Godot** på linkets status) og tryk på **Run** (<kbd>F5</kbd>).
3. Arbejd i Lapin som sædvanligt. Så længe Lapin har projektet åbent, følger fremviseren hver ændring, mens du laver den (en væg flyttet, et materiale ændret, en dør slettet), uden at du gemmer: den finder selv Lapin og skriver *Live with Lapin* under filen i sit panel. Uden Lapin viser den filen og genindlæser den efter hvert gem. Kameraet bliver, hvor det var, i begge tilfælde.

Fremviserens panel sidder til venstre (<kbd>H</kbd> skjuler det) og er på engelsk:

- **File**: filen, hvornår den sidst blev indlæst, hvor mange objekter og trekanter den har; **Reload**, **Open…** (en anden GLB), **Screenshot** (en PNG ved siden af filen) og **Reload when Lapin saves**.
- **View**: hjørnevisningerne, øjenhøjde, oppefra og **Frame**; kameraerne fra de gemte 3D-visninger, når filen har dem; synsfeltet og hastigheden for <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> (gå) og <kbd>Q</kbd> <kbd>E</kbd> (ned, op).
- **Walk**: **Walk in first person** (eller <kbd>V</kbd>) sætter dig på benene: udefra på jorden foran det, midten af visningen viser; indenfor på gulvet, du ser på. Musen styrer blikket, <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> går, <kbd>Shift</kbd> løber, <kbd>Space</kbd> hopper, et klik navngiver elementet under krydset, og <kbd>V</kbd> eller <kbd>Esc</kbd> forlader tilstanden. Gulve bærer dig, og vægge stopper dig; trin op til 40 cm bestiger du. Du indstiller øjenhøjde og gangfart; **Pass through doors and plants** lader dig gå gennem døre (slået til som standard); med **Floors and walls** slået fra flyver du gennem alt (<kbd>E</kbd> <kbd>Q</kbd> op og ned). **Carry a lantern** lyser rummene omkring dig op, mens du går, til en model uden egne lys; modellens egne lys (sendt med **modellens lys**) lyser den op, som de er.
- **Sun**: **Lapin's sun** tager den sol, filen har med (sæt kryds ved **solen**, når du sender); eller indstil selv dens retning, højde, styrke og farvetemperatur samt skyggerne.
- **Sky and light**: eksponering, himmellys, dis, global belysning, ambient okklusion, indirekte lys og glød.
- **Ground**: en jordflade under modellen (øverst på modellens terræn, når den har et) og dens farve.
- **Storeys**: skjul eller vis hver etage (ikke med **Flad (uden etager)**).
- **Element**: klik på et element for at se dets navn, GlobalId, klasse, type og etage; **Hide**, **Isolate** og **Show all**.
- **Quality**: Fast, Balanced eller Best, til langsommere eller hurtigere computere.

I visningen trækker du med venstre knap for at dreje, med højre eller midterste for at panorere, og drejer hjulet for at zoome. Det, du indstiller i panelet, huskes til næste gang. Lapin skriver fremviserens scripts igen, når en nyere Lapin bringer en nyere fremviser, medmindre du selv har ændret dem; projektfilen og scenen kan du ændre i Godot, som du vil.
