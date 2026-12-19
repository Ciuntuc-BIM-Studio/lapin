---
title: Familier
order: 86
summary: Familier er dele nu — dine egne objekter med parametre, et bord, et skab, en bænk — administreret i Studio → Dele…, placeret som ethvert element og eksporteret som den IFC-klasse, du vælger.
---

## Familier er dele nu

Det, der før var en **familie**, er nu en **del**. Et projekt gemt med familier åbner dem som dele med samme navne, værdier og id'er, og de objekter, der er placeret fra dem, bliver, hvor de var. Hvert hjørne, der var en formel af parametrene, er delens egen skitse med dens mål som bånd, så en del redigeres på stedet i **Deleditoren**: markér et objekt af den og tryk på **Tab** (se siden [Dele](studio-parts.md)). Ældre **`.lapinfamily`**-filer læses stadig og kommer ind som dele.

En del er et objekt, du definerer én gang og placerer så mange gange, du har brug for. Den har **parametre** (en bredde, en højde, et ja/nej til en hylde) og **legemer**, hver en lukket skitse ekstruderet til en dybde, og den kan også indeholde **elementer** som vægge eller møbler (se Dele). Hvert placeret objekt beholder sine egne værdier og følger delen, når du ændrer den. En del hører til projektet; vil du bruge den i andre projekter, gemmes den i et bibliotek (nedenfor).

## Studio → Dele…

**Studio → Dele…** åbner [Placeringskataloget](interface.md#the-place-catalogue) på delene, så du kan placere en; dens knap **Dele…** åbner styringen: projektets dele, hver med antallet af objekter, der bruger den.

![Dialogen Dele: projektets dele og for den valgte dens navn, klasse og knapper](shots/parts-dialog.webp)

- **Ny** starter en kasse med parametrene W, H og D, klar til redigering.
- **Navn**: skriv et nyt, og tryk på Enter. **IFC-klasse** er, hvad objektet eksporteres som: Building element proxy (standard), Furnishing element, Column, Beam, Member, Plate, Slab, Wall, Flow terminal og andre. Resten af definitionen bevares.
- **Åbn i Deleditoren** lukker dialogen, skifter til 3D og åbner delen i Deleditoren, hvor dens skitser, legemer, trin, parametre og elementer redigeres. Når delen endnu ikke har noget objekt, redigeres den på et midlertidigt objekt, der forsvinder, når editoren lukkes; intet bliver tilbage i modellen.
- **Placér på en plan**, **Eksportér…**, **Behold på denne computer** og **Slet** står nedenunder; sletning afvises, så længe der står objekter af delen i projektet.
- **Importér…** læser en `.lapinpart`- eller en ældre `.lapinfamily`-fil gennem forhåndsvisningen af import.

Parametrene, legemerne og deres formler redigeres ikke længere i en tabel her: de er browseren og Parametre i Deleditoren (se Dele). En celle er stadig et tal eller en formel af parametrene, såsom `W - 0.04`, `H / 2` eller `2 * T`, og et legemes betingelse **Laves når** slår det stadig fra (`HasShelf`, eller en sammenligning såsom `W > 1.2`).

## Placering af objekter

**Studio → Del** placerer et objekt: vælg delen i bjælken, og klik på planen. **R** drejer det en kvart omgang, **M** spejler det, og bjælkens knapper gør det samme. Et spøgelsesbillede af objektet, tegnet som linjer, følger markøren på planen, drejet og spejlet som bjælken siger og så bredt, som værdierne i bjælken gør det. Bjælken har også ét felt pr. parameter: skriv en værdi til det næste objekt, eller lad det stå tomt for delens egen værdi. **Redigér…** åbner delen i styringen. **Placér på en plan** i styringen starter samme værktøj.

![Bordets spøgelsesbillede ved markøren, drejet en kvart omgang](shots/part-place-ghost.webp)

![Bjælken for værktøjet Del: delen, drejning, spejling og værdier](shots/part-place-bar.webp)

Et objekt flyttes, drejes, spejles, kopieres og slettes som ethvert andet element. Det gemmes på den etage, hvor du placerede det. De gamle værktøjsnavne (**Familie**, **Familier…**) virker stadig i genveje, hurtigværktøjer og gemte brugerflader.

## Et objekts egenskaber

Markér et objekt for at se afsnittet **Del** i egenskaberne. Det viser delen og dens IFC-klasse, og **Dele…** åbner styringen på den; knappen **Deleditoren** nedenunder (eller **Tab**) åbner editoren. Under den oplister afsnittet **Parametre** kun de parametre, delen **offentliggør**: en instansparameter er et felt for dette objekt (et tomt felt er delens værdi; skriv en værdi for at give dette objekt sin egen, ryd det for at gå tilbage), en typeparameter er skrivebeskyttet, en afledt parameter viser sin formel. Med flere objekter af en del markeret sættes en værdi på dem alle. En del med størrelser har en **Størrelse**-liste der, og i bjælken under placering. Se [Dele](studio-parts.md) om opsætning af parametrene. Under den er **Drejning**, **Højde over etagen** og **Spejlet** objektets egne felter.

![Et objekts egenskaber: dets egen bredde, hylden slået fra, delens værdier i gråt](shots/part-properties.webp)

![Bordobjekterne i 3D, stående i huset](shots/part-3d.webp)

En del kan ikke slettes, så længe der står objekter af den i projektet: slet objekterne først.

## Lav del ud fra skitse

Tegn lukkede omrids på en plan, et snit eller en facade med tegneværktøjerne (lukkede polylinjer, rektangler og cirkler), markér dem, og vælg **Lav del ud fra skitse…** i gruppen **Del** på fanen Tegn eller ved højreklik. Dialogen spørger om **navn**, **dybde** og **IFC-klasse**. En plans omrids ligger ned, og et snits eller en facades står op. Med **Bredde, højde og dybde som parametre** slået til får delen parametrene `W`, `H` og `D`, og omridsets højre og øverste hjørner følger `W` og `H`, så det strækker sig. Tegningslinjerne bliver, hvor de var. Den nye del vælges i styringen; **Åbn i Deleditoren** åbner dens skitse, tegnet ud fra dit omrids og med bånd.

![Lav del ud fra skitse: navn, dybde og IFC-klasse](shots/part-from-sketch.webp)

![Den nye del i sin redigeringstilstand: skitsen er delens egen](shots/part-from-sketch-tree.webp)

## Filer og biblioteker

En del eksporteres som en **`.lapinpart`**-fil (**Eksportér…**) og læses ind igen med **Importér…**; en `.lapinfamily`-fil lavet af en ældre version læses også. **Behold på denne computer** gemmer en kopi, som **Biblioteket** tilbyder i hvert projekt (**Gem i bibliotek** i Deleditoren gør det samme). I skrivebordsprogrammet oplister **Firmamapper** i dialogen delene i dit firmas mapper; et klik føjer en til projektet, og **Gem i firmamappe…** skriver den valgte del ind i en skrivbar mappe. Se *Firmamapper i biblioteksdialogerne* på siden Brugerfladen.
