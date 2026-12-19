---
title: Rendering
order: 72
summary: Rendera 3D-vyn som ett fotografi med ljus som spåras när det studsar, och spara den som en bild i valfri storlek.
---

# Rendering

3D-vyn kan **renderas**: ljuset spåras så som det faktiskt färdas, från solen, himlen och varje lampa, studsande mot väggar, golv och tak samt genom glas, tills bilden ser ut som ett fotografi. Lapin renderar exakt det som vyn visar (samma element, material och texturer, samma snitt från en sektion eller snittboxen, samma våningar och dolda element), med vyns egen himmel och sol för projektets dag och klockslag, och med dess exponering och vitbalans.

Livevyn kommer nära med sitt sken och studsade ljus (se [Ljus och natten](views.md#lights-and-the-night)); en rendering är ändå den exakta bilden: varje ljus med sin skugga, varje studs, speglar och glas.

Rendering kräver visningsläget **Medel** eller **Realistisk** (Vy → **Visningskvalitet**, se [Realistisk, med solen](views.md#realistic-with-the-sun)).

## Rendera vyn

Tryck på **Rendering** i nedre högra hörnet av 3D-vyn (eller Vy → **Rendering**). Bilden börjar kornig och klarnar stickprov för stickprov medan kameran står stilla; vrid, zooma eller flytta så börjar den om, medan livevyn visas så länge kameran rör sig. Brickan längst ned visar hur långt den har kommit (*128 stickprov · 0:42*); den stannar när bilden är klar (som standard efter 256 stickprov). **×** tar tillbaka livevyn.

![Ett tegelhus vid middagstid, renderat: himlens ljus, solens mjuka skuggor, teglets relief](shots/render-exterior.webp)

Vad en renderad bild har som livevyn inte har:

- **Ljus som studsar.** Ett rum som lyses upp av sina lampor får sitt tak upplyst av ljuset som kastas tillbaka från golvet och väggarna; ett hörn är mörkare därför att mindre ljus når dit, inte på grund av en konstgjord skuggning.
- **Varje ljuskälla.** Livevyn ritar bara de närmaste ljuskällorna, och bara några med skuggor; en rendering tar med dem alla, var och en med sin egen mjuka skugga (en glödlampa är några centimeter tvärs över, en panel sin egen storlek), och en tillverkares IES-fördelning formar dess ljus.
- **Solens mjuka skuggor och himlens ljus** från hela himlen på en gång.
- **Glas** som bryter och reflekterar ljuset, och material så sträva eller blanka som deras kartor anger (se [Texturuppsättningar](materials.md#texture-sets)).

## Renderingsinställningar

Brickans **Inställningar…** (eller Vy → **Renderingsinställningar**) öppnar dialogrutan Rendering:

![Dialogrutan Rendering](shots/render-dialog.webp)

- **Storlek**: fönstrets, **1080p** (1920 bred), **4K** (3840 bred) **8K** (7680 bred), **16K** (15360 bred) eller din egen, upp till 16384 pixlar per sida; storlekarna behåller vyns proportioner. Den sparade bilden renderas i den storleken, oavsett fönstrets.
- **Klar efter**: så många **stickprov** (64 till 4096: fler ger renare bild men tar längre tid) eller så många sekunder.
- **Brusreducera** tar bort det sista kornet. I vyn gör Lapins egen brusreducerare det, vägledd av bildens färger, normaler och djup så att kanter, fogar och texturer förblir skarpa. En sparad bild i skrivbordsappen brusreduceras av Intel Open Image Denoise, som följer med Lapin; i webbläsaren av Lapins egen.
- **Skärpedjup**: det nära och det avlägsna blir mjukt, som genom ett kameraobjektiv. **Välj i vyn** och klicka på det som ska vara skarpt; **bländaren** avgör hur oskarpt resten blir (f/1.4 mycket, f/16 knappt alls).
- **Exponering** och **Vitbalans**: vyns (Vy → **Visningskvalitet**), eller bildens egna.

- **Fil**: **PNG, 8 bitar**, **PNG, 16 bitar** (finare tonövergångar, för efterbearbetning) eller **JPEG** (mindre fil).

**Spara bild…** renderar bilden i sin storlek och sparar den. Medan den renderar visar vyn hur den växer fram och dialogrutan anger hur långt den kommit (**Stoppa** avbryter den).

Storleken, filformatet, skärpedjupet, exponeringen och vitbalansen utgör vyns **renderingsförinställning**: de sparas med den aktuella 3D-vyn i projektet, så att varje sparad 3D-vy behåller sin egen bild och en kollega som öppnar projektet renderar den likadant. **Klar efter** och **Brusreducera** beror på grafikkortet, så de stannar på den här datorn för varje vy. En vy i ett projekt som sparats av en äldre version, som inte sparar någon förinställning, visar vad den här datorn hade inställt och sparar det vid den första ändringen.

## Stillbilder

**Valfri storlek.** En bild som är större än grafikkortet rymmer (8K, 16K, en utskrift i 300 dpi) renderas i bitar: kameran tittar på en del av bilden i taget, varje bit får sina egna stickprov och sin egen brusreducering, och bitarna fogas samman. Varje bit renderas något större än den del som behålls, så att brusreduceraren har verkliga grannar vid sina kanter och ingen skarv syns; bara ljusspårarens korn skiljer sig från en bit till nästa, och det utgör hela bildens korn. Förloppet räknar bitarna, och en tidsgräns delas mellan dem. En JPEG är så stor som webbläsarens canvas tillåter; där den är för stor sparar du en PNG.

**Vad som finns i filen.** Varje bild bär med sig vad den är: projektet, vyn, datum och klockslag, solen (dess dag och klockslag, azimut och altitud) samt storlek och stickprov. En PNG sparar dem som textblock, en JPEG som en kommentar; vilket bildprogram som helst som visar en fils text visar dem.

**Renderingskön.** Vy → **Renderingskö** (eller **Renderingskö…** i dialogrutan Rendering) listar projektets 3D-vyer. Kryssa i de som ska renderas och ge var och en sin **storlek** (1080p, 4K, 8K eller din egen), **kvalitet** (utkast 64 stickprov, normal 256, hög 1024) och **fil**. **Rendera** tar fram varje vy efter varandra och sparar dess bild, uppkallad efter projektet, vyn och storleken, i den mapp du väljer (webbläsaren laddar ned dem). Tiden som visas bredvid varje vy uppskattas utifrån den senaste bilden som den här datorn renderade; före den första utifrån en modern bärbar dators hastighet.

![Renderingskön](shots/render-queue.webp)

En vy som misslyckas (till exempel att grafikkortets minne tog slut) markeras **Misslyckades** med orsaken, och kön går vidare med nästa; kör den igen så tar den vid där den slutade: de färdiga bilderna renderas inte om, den som misslyckades prövas på nytt. **Stoppa** avbryter den pågående bilden och lämnar resten väntande. Kön arbetar medan appen är öppen och dess fönster är synligt (ett fönster som är minimerat eller dolt kan pausas av systemet).

Köns lista (ikryssade vyer, deras storlekar, kvaliteter och filer) sparas på den här datorn.

## Panoraman

Vy → **Panorama och video**, fliken **Panorama**. Lapin renderar 3D-vyn sex gånger från den plats där 3D-kameran står (de fyra sidorna, toppen och botten, vardera 90°) och fogar samman dem till en enda 360°-bild, 4096 × 2048 eller 8192 × 4096, med bildens mitt i den riktning kameran tittar. Filen (en JPEG eller en PNG) bär med sig photo-sphere-metadata (GPano) som visare som Facebook, Google Foto, Windows och VR-headset behöver för att visa den som en sfär att se sig omkring i.

**Skapad med** väljer hur varje sida renderas: **Vägspårning** (samma renderare som vyn Rendering, med de stickprov du väljer och brusreduceringen från Renderingsinställningar; sidorna renderas i bitar som en stor stillbild, så 8K är möjligt) eller **Livevyn** (vyn så som fönstret ritar den, mycket snabbare; dess sidor är lika stora som fönstret).

## Video

Fliken **Video** renderar en bild per bildruta och skriver dem som en **MP4 (H.264)**, kodad av webbläsarens egen kodare, eller, där webbläsaren saknar en sådan, som numrerade PNG-bilder (dialogrutan talar om detta). Det som rör sig väljs under **Rörelser**:

- **Kamerabana.** Sätt 3D-vyn där videon börjar och tryck på **Lägg till en nyckel från vyn**; flytta vyn, lägg till nästa nyckel och så vidare. Varje nyckel har sin tid i sekunder. Kameran flyger längs en jämn bana (en Catmull-Rom-kurva) genom nycklarna och passerar genom var och en vid dess tidpunkt, och dess synfält följer också med. Kameraikonen bredvid en nyckel flyttar vyn dit. Nycklarna sparas på den här datorn för varje 3D-vy.
- **Sol-timelapse.** Kameran står stilla medan solen löper från en dag och ett klockslag till ett annat (samma dag från morgon till kväll, eller dagarna under en årstid vid samma klockslag), över de sekunder du anger.

Välj storlek (720p, 1080p, 4K), bildrutor per sekund och, för vägspårning, stickprov per bildruta; dialogrutan visar antalet bildrutor och en ungefärlig tid. **Stoppa** avbryter videon och skriver ingenting. Varje panorama och video som skapats, eller misslyckats, listas i [Renderingskön](#still-images).

Bilderna visar det som 3D-vyn visar (dess lager, skeden och snittbox), och modellen läses bara: inget i projektet ändras.

![Dialogrutan Panorama och video](shots/render-movie.webp)

## Träd och växter

I den realistiska vyn ritas växterna detaljerat (se [Träd och buskar](site.md#detailed-in-the-realistic-view)), och en rendering tar dem som de är: bladen och barren skärs ut ur sina bilder, så att solen silas genom en trädkrona i fläckar och dess skugga blir spräcklig. En trädgård med några hundra växter lägger till omkring en miljon trianglar till renderingen och några sekunder före dess första stickprov.

![Trädgården renderad](shots/render-vegetation-traced.webp)

## På natten

Ställ in ett klockslag efter solnedgången i Vy → **Sol och skuggor**: himlen mörknar, exponeringen öppnas och armaturerna lyser upp rummen (se [Ljus och natten](views.md#lights-and-the-night)). En rendering visar då rummen så som deras lampor lyser upp dem, med ljuset som studsar mot väggarna och taket; i skymningen visar fönstret fortfarande himlens sista ljus.

![Ett vardagsrum i skymningen, upplyst av två downlights, en pendel och en spotlight](shots/render-interior.webp)

## Hur snabbt

Ett litet hus renderas i 1080p och 256 stickprov på ungefär en minut på en modern dator; ett rum på natten, där ljuset studsar mer, tar längre tid. Bilden i vyn renderas i skärmens egna pixlar (på en högupplöst skärm hälften av dess enhetspixlar), så den klarnar snabbare; en sparad bild renderas i sin fulla storlek.

Himlen är vyns egen: projektets plats, dag och klockslag. En fotograferad himmel (en HDRI) kommer i en senare version.
