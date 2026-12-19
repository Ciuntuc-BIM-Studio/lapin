---
title: Rendering
order: 72
summary: Rendér 3D-visningen som et fotografi, hvor lyset spores, mens det kastes tilbage, og gem den som et billede i enhver størrelse.
---

# Rendering

3D-visningen kan **renderes**: lyset spores, som det virkelig bevæger sig, fra solen, himlen og hver lampe, mens det kastes tilbage fra vægge, gulve og lofter og gennem glas, indtil billedet ser ud som et fotografi. Lapin render nøjagtigt det, visningen viser (de samme elementer, materialer og teksturer, samme skæring fra et snit eller snitkassen, samme etager og skjulte elementer), med visningens egen himmel og sol på projektets dag og klokkeslæt samt med dens eksponering og hvidbalance.

Livevisningen kommer tæt på med sit skær og reflekterede lys (se [Lys og nat](views.md#lights-and-the-night)); en rendering er stadig det eksakte billede: hvert lys med sin skygge, hver refleksion, spejle og glas.

Rendering kræver visningen **Mellem** eller **Realistisk** (Vis → **Visningskvalitet**, se [Realistisk, med solen](views.md#realistic-with-the-sun)).

## Rendering af visningen

Tryk på **Rendér** i nederste højre hjørne af 3D-visningen (eller Vis → **Rendér**). Billedet starter kornet og klarer op prøve for prøve, mens kameraet står stille; drej, zoom eller flyt, så starter det forfra, mens livevisningen vises, mens kameraet bevæger sig. Feltet nederst viser, hvor langt det er nået (*128 prøver · 0:42*); det stopper, når billedet er færdigt (som standard efter 256 prøver). **×** bringer livevisningen tilbage.

![Et murstenshus ved middagstid, renderet: himlens lys, solens bløde skygger, murstenens relief](shots/render-exterior.webp)

Det, et renderet billede har, som livevisningen ikke har:

- **Lys, der kastes tilbage.** Et rum oplyst af sine lamper får loftet oplyst af det lys, der kastes tilbage fra gulvet og væggene; et hjørne er mørkere, fordi der når mindre lys derind, ikke på grund af en erstatningsskygge.
- **Hvert eneste lys.** Livevisningen tegner kun de nærmeste lys og kun nogle få med skygger; en rendering tager dem alle, hvert med sin egen bløde skygge (en pære er få centimeter bred, et panel sin egen størrelse), og en producents IES-fordeling former dets lys.
- **Solens bløde skygger og himlens lys** fra hele himlen på én gang.
- **Glas**, der bryder og spejler lyset, og materialer så ru eller blanke, som deres teksturer angiver (se [Tekstursæt](materials.md#texture-sets)).

## Renderindstillinger

Feltets **Indstillinger…** (eller Vis → **Renderindstillinger**) åbner dialogen Rendér:

![Dialogen Rendér](shots/render-dialog.webp)

- **Størrelse**: vinduets, **1080p** (1920 bred), **4K** (3840 bred), **8K** (7680 bred), **16K** (15360 bred) eller din egen, op til 16384 pixels på en side; størrelserne beholder visningens proportioner. Det gemte billede renderes i den størrelse, uanset vinduets.
- **Færdig efter**: så mange **prøver** (64 til 4096: flere er renere og langsommere) eller så mange sekunder.
- **Støjreduktion** fjerner det sidste korn. I visningen gør Lapins egen støjreduktion det, styret af billedets farver, normaler og dybde, så kanter, fuger og teksturer forbliver skarpe. Et gemt billede i desktop-appen støjreduceres af Intel Open Image Denoise, som følger med Lapin; i browseren af Lapins egen.
- **Dybdeskarphed**: forgrund og baggrund bliver bløde som gennem et kameraobjektiv. **Vælg i visningen** og klik på det, der skal være skarpt; **blænden** afgør, hvor blødt resten bliver (f/1.4 meget, f/16 næsten ikke).
- **Eksponering** og **Hvidbalance**: visningens (Vis → **Visningskvalitet**) eller billedets egne.

- **Fil**: **PNG, 8 bit**, **PNG, 16 bit** (finere overgange til efterbehandling) eller **JPEG** (mindre fil).

**Gem billede…** renderer billedet i sin størrelse og gemmer det. Mens det renderer, viser visningen det vokse frem, og dialogen fortæller, hvor langt det er (**Stop** afbryder det).

Størrelsen, filformatet, dybdeskarpheden, eksponeringen og hvidbalancen udgør visningens **renderforudindstilling**: de gemmes sammen med den forreste 3D-visning i projektet, så hver gemt 3D-visning beholder sit eget billede, og en kollega, der åbner projektet, renderer det på samme måde. **Færdig efter** og **Støjreduktion** afhænger af grafikkortet, så de bliver på denne computer for alle visninger. En visning i et projekt gemt af en ældre udgave, som ikke rummer nogen forudindstilling, viser det, denne computer havde indstillet, og gemmer det ved første ændring.

## Stillbilleder

**Enhver størrelse.** Et billede større end grafikkortet kan rumme (8K, 16K, et tryk i 300 dpi) renderes i stykker: kameraet ser på én del af billedet ad gangen, hvert stykke får sine egne prøver og sin egen støjreduktion, og stykkerne sættes sammen. Hvert stykke renderes lidt større end den del, der beholdes, så støjreduktionen har rigtige naboer ved kanterne, og ingen samling ses; kun lysets korn adskiller sig fra det ene stykke til det næste, og det er hele billedets korn. Statussen tæller stykkerne, og en tidsgrænse deles mellem dem. En JPEG er så stor, som browserens lærred tillader; hvor det er for stort, gemmes en PNG.

**Hvad filen indeholder.** Hvert billede bærer oplysninger om sig selv: projektet, visningen, dato og klokkeslæt, solen (dag og time, azimut og højde) samt størrelse og prøver. En PNG gemmer dem som tekstblokke, en JPEG som en kommentar; ethvert billedprogram, der viser en fils tekst, viser dem.

**Renderkøen.** Vis → **Renderkø** (eller **Renderkø…** i dialogen Rendér) viser projektets 3D-visninger. Sæt flueben ved dem, der skal renderes, og giv hver sin **størrelse** (1080p, 4K, 8K eller egen), **kvalitet** (kladde 64 prøver, normal 256, høj 1024) og **fil**. **Rendér** sætter hver visning forrest én efter én og gemmer dens billede, opkaldt efter projektet, visningen og størrelsen, i den mappe du vælger (browseren downloader dem). Tiden vist ud for hver visning anslås ud fra det seneste billede, denne computer har renderet; før det første ud fra en nyere bærbars hastighed.

![Renderkøen](shots/render-queue.webp)

En visning, der fejler (for eksempel hvis grafikkortet løb tør for hukommelse), markeres **Fejlet** med årsagen, og køen fortsætter med den næste; kører du den igen, tager den op, hvor den slap: færdige billeder renderes ikke igen, den fejlede prøves igen. **Stop** afbryder det igangværende billede og lader resten vente. Køen arbejder, mens appen er åben, og dens vindue er synligt (et minimeret eller skjult vindue kan blive sat på pause af systemet).

Køens liste (de afkrydsede visninger, deres størrelser, kvaliteter og filer) gemmes på denne computer.

## Panoramaer

Vis → **Panorama og video**, fanen **Panorama**. Lapin renderer 3D-visningen seks gange fra der, hvor 3D-kameraet står (de fire sider, toppen og bunden, hver 90°), og sætter dem sammen til ét 360°-billede, 4096 × 2048 eller 8192 × 4096, med midten af billedet i den retning kameraet ser. Filen (en JPEG eller en PNG) bærer de foto-sfære-metadata (GPano), som fremvisere som Facebook, Google Fotos, Windows og VR-briller skal bruge for at vise det som en sfære, man kan se sig omkring i.

**Udført ved** vælger, hvordan hver side renderes: **Stisporing** (samme renderer som Render-visningen med de prøver du vælger og støjreduktionen fra Renderindstillinger; siderne renderes i stykker ligesom et stort stillbillede, så 8K er muligt) eller **Livevisningen** (visningen som vinduet tegner den, langt hurtigere; dens sider bliver lige så store som vinduet).

## Video

Fanen **Video** renderer ét billede pr. frame og skriver dem som en **MP4 (H.264)** kodet af browserens egen koder, eller, hvor browseren ingen har, som nummererede PNG-billeder (dialogen oplyser det). Hvad der bevæger sig, vælges under **Det der bevæger sig**:

- **Kamerabane.** Sæt 3D-visningen der, hvor videoen begynder, og tryk på **Tilføj en nøgle fra visningen**; flyt visningen, tilføj næste nøglepunkt, og så videre. Hvert nøglepunkt har sin tid i sekunder. Kameraet flyver en blød bane (en Catmull-Rom-kurve) gennem nøglepunkterne, passerer gennem hvert til dets tid, og synsfeltet følger også med. Kameraikonet ud for et nøglepunkt fører visningen hen til det. Nøglepunkterne gemmes på denne computer for hver 3D-visning.
- **Solforløb (time-lapse).** Kameraet bliver stående, hvor det er, og solen løber fra én dag og time til en anden (den samme dag fra morgen til aften, eller dagene på en årstid på samme klokkeslæt) over de sekunder, du angiver.

Vælg størrelsen (720p, 1080p, 4K), billeder pr. sekund og, for path tracing, prøver pr. billede; dialogen viser antallet af billeder og en omtrentlig tid. **Stop** afbryder videoen og skriver intet. Hvert panorama og hver video, der er lavet eller fejlet, står opført i [Renderkøen](#still-images).

Billederne viser det, 3D-visningen viser (dens lag, faser og snitkasse), og modellen bliver kun læst: intet i projektet ændres.

![Dialogen Panorama og video](shots/render-movie.webp)

## Træer og planter

I den realistiske visning tegnes planterne detaljeret (se [Træer og buske](site.md#detailed-in-the-realistic-view)), og en rendering tager dem, som de er: blade og nåle er skåret ud af deres billeder, så solen slipper gennem kronen i pletter, og dens skygge bliver plettet. En have med nogle få hundrede planter tilføjer omkring en million trekanter til renderingen og nogle få sekunder før første prøve.

![Haven renderet](shots/render-vegetation-traced.webp)

## Om natten

Sæt et klokkeslæt efter solnedgang i Vis → **Sol og skygger**: himlen mørkner, eksponeringen åbner op, og lysarmaturerne oplyser rummene (se [Lys og nat](views.md#lights-and-the-night)). En rendering viser derefter rummene, som deres lamper oplyser dem, med lyset kastet tilbage fra vægge og loft; i skumringen viser vinduet stadig himlens sidste lys.

![En stue i skumringen, oplyst af to downlights, en pendel og en spot](shots/render-interior.webp)

## Hvor hurtigt

Et lille hus renderes i 1080p og 256 prøver på omkring et minut på en nyere computer; et rum om natten, hvor lyset kastes mere tilbage, tager længere tid. Billedet i visningen renderes i skærmens egne pixels (på en skærm med høj pixeltæthed halvdelen af dens enhedspixels), så det klarer hurtigere op; et gemt billede renderes i sin fulde størrelse.

Himlen er visningens: projektets sted, dag og klokkeslæt. En fotograferet himmel (en HDRI) er til en senere version.
