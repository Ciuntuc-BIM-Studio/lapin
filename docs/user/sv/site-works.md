---
title: Platsarbeten
order: 55
summary: Fasadställning och formsättning för bjälklag och balkar, utlagda utifrån modellen av sina konfiguratorer.
---

Platsarbetena, på fliken **Tomt** efter terrängen, modellerar byggarbetsplatsens temporära arbeten: fasadställning samt formsättning av bjälklag och balkar. Lapin lägger ut dem utifrån modellen och räknar vad de behöver. När modellen ändras följer de efter.

![Platsarbetena på fliken Tomt](shots/ribbon-site-works.webp)

Ställningar och formsättning är **temporära**: de byggs upp och rivs i fasen **Utförande**. Den första du placerar lägger till den fasen om projektet saknar en, och gör den till den aktiva fasen. Vyer av tidigare faser utelämnar dem. Se **Hantera → Faser**.

![En ställning runt huset, övervåningens bjälklagsform på sina stämp](shots/site-works-3d.webp)

## Byggnadsställning

- **Byggnadsställning på väggar** (<kbd>WS</kbd>): markera väggarna (Shift-klicka för flera), och tryck sedan på den. Ställningen går runt deras ytterytor, på sin typs avstånd från väggen, upp till väggarnas överkant. Den sluter sina hörn själv. Flytta en vägg eller gör den högre, så följer ställningen med.
- **Ställning** (<kbd>FS</kbd>): rita dess linje i plan längs fasaden, och tryck på Enter för att slutföra. Ställningen står till vänster om linjen. Välj den andra sidan i dess egenskaper.

Varje rak sträcka delas in i typens facklängder, med så få fack som når dess slut. Bomlagen klättrar tills det översta planet ligger inom räckhåll för arbetets överkant. Skyddsräcket står ovanför det översta planet. Fötterna står på terrängen, på bottenskruvar. Om marken faller mer än bottenskruvarna tar upp anger Lapin det.

![En ställnings egenskaper](shots/scaffold-properties.webp)

I dess egenskaper kan du ange **arbetets överkant**: lämna fältet tomt för väggarnas överkant. Du kan också välja om fötterna står **på terrängen** eller **på våningsplanet**, eller **koppla loss** den från väggarna.

Varje ställning och formsättning har en **typ**. Du väljer den överst i egenskaperna, eller ger ett elements typ till andra med Matcha typ (MA). Under **Typparametrar** finns de värden som konfiguratorn ställer in: systemet, facklängderna, bredden, bomlagshöjden, plywooden, avstånden, artikeln. Du kan ändra dem där också. En ändring tillhör typen, så varje element av den typen följer med. Skapa liknande (CS) ritar en ny av samma typ. En typ du skapar i konfiguratorn är den som nästa ställning eller formsättning tar.

**Ställningstyper…** öppnar konfiguratorn. Den ställer in systemet (modul eller ramar), facklängderna, bredden och bomlagshöjden, avståndet från väggen, planen, skyddsräckena och fotlisterna, förankringarna, bottenskruvarna, tillträdesfacken och skyddsnätet. Fasaden visar en sträcka med den längd och höjd du väljer, tillsammans med det som räknas. Med en ställning markerad öppnas konfiguratorn på dess typ; klicka på en annan i listan för att ändra den i stället. Listan anger hur många ställningar varje typ har. **Spara typ** tillämpar ändringen på varje ställning av typen.

![Ställningskonfiguratorn](shots/scaffold-configurator.webp)

## Formsättning

- **Formsättning** (<kbd>FW</kbd>): markera bjälklag och balkar, och tryck sedan på den. Vart och ett får formsättningen på alla sina formbara ytor.
- **Formsättning på yta** (<kbd>FF</kbd>): välj en yta. I 3D lyses ytan under markören upp med sitt namn: ett bjälklags undersida, en balks undersida eller en av dess sidor. I plan klickar du på ett bjälklags kant eller inuti dess kontur. En yta som väljs senare läggs på samma formsättning.

Ett **bjälklags formsättning** täcker dess undersida med plywood på sekundärbalkar, på primärbalkar, på stämp. Balkarna under bjälklaget formas inte igen, och inte heller de väggar och pelare det vilar på eller dess öppningar. Avstånden hämtas från typens tabell, efter bjälklagets tjocklek. Stämpen når ner till bjälklaget nedanför, marken eller våningsplanet under det. De fria kanterna formas också, lika högt som bjälklaget plus ett övermått. I egenskaperna väljer du vilka ytor som formas samt primärbalkarnas riktning.

En **balks formsättning** är dess undersida, på bärbalkar och stämp, samt dess sidor. Varje sida är lika hög som balken under det bjälklag som gjuts tillsammans med den. Pelare och djupare balkar avbryter den. Du kan lägga till trekantslister längs de undre kanterna.

**Formsättningstyper…** öppnar konfiguratorn, för bjälklag och för balkar. För bjälklag ställer den in systemet (träbalkar och stämp, eller luckor), plywooden, balkarna och deras kataloglängder, avståndstabellen, kanterna, stämpen och antalet användningar. För balkar ställer den in bärbalkarna, stämpen, oken efter balkens höjd, trekantslisten och antalet användningar. Sektionen visar skikten och det stämp som motorn väljer för den höjd du anger. Med en formsättning markerad öppnas den på den formsättningens typ och sort.

![Formsättningskonfiguratorn](shots/formwork-configurator.webp)

## Väggar, pelare, ringbalkar och grundsulor

**Formsättning** och **Formsättning på yta** fungerar även på väggar, pelare och grundsulor:

- **En vägg** får båda sidorna och sina fria ändar, minus sina dörrar och fönster. En skiktad vägg med en ringbalk eller ett betongband får bara dem. I dess egenskaper kan du välja båda sidorna, ringbalkarna eller de fria ändarna.
- **En pelare** får sina sidor, upp till det bjälklag eller den balk som gjuts på den.
- **En grundsula** får sidorna på varje steg av en plintgrund, eller sidorna på en sträckgrunds fot och liv.

Det som står mot en yta utelämnas: en annan vägg, en pelare. Ett bjälklag gjutet ovanpå stoppar ytan vid dess undersida. Typen ställer in luckorna (deras bredder och höjder), formstagen genom väggar, pelarklamrarna och snedsträvorna.

![Konfiguratorn för väggar och pelare](shots/wall-formwork-configurator.webp)

## Formplan

**Formplan** skapar en plan av det aktiva våningsplanet i fasen Utförande, skuren en meter ovanför bjälklaget, **sedd underifrån**: en undertaksplan. Stämpen skärs. Formsättningen ovanför dem ritas så som du skulle se den när du tittar uppåt: primär- och sekundärbalkarna, plywooden och kanterna. Den ligger på samma sätt som planen ligger, så att de två stämmer överens.

**Formplan uppifrån** skapar samma plan sedd ovanifrån, med formsättningen ritad streckad över snittet. Vilken plan som helst kan växlas mellan de två i sina egenskaper (**Sedd från**) eller i **Vyintervall**.

![Bottenvåningens formplan](shots/formwork-plan.webp)

## Vad de räknar

Varje ställning och formsättning listar sina mängder i sina egenskaper:

- ställningens area, fack, bomlag, spiror, plan och förankringar;
- formsättningens kontaktyta per sida, stämp per storlek och balkar per kataloglängd.

**Formsättningsförteckning** och **Ställningsförteckning** lägger till sina tabeller i projektutforskaren, under Förteckningar, att lägga på ett ritningsblad eller exportera.

Formförteckningen avslutas med en rad per typ:

- **uppsättningen**: den största formsättning som gjuts på en gång. Det är per utförandefas när arbetet är uppdelat på flera, annars per våning.
- **att köpa**: uppsättningen, eller totalen delad med typens antal användningar, vilketdera som är störst.

Varje typ har sin **artikel** för mängdförteckningen: koden i de normer som din kalkyl använder, och dess text. Du anger dem i konfiguratorn, och förteckningen visar dem på varje rad.

I IFC skrivs de som sammansättningar (`IfcElementAssembly` FORMWORK och SCAFFOLD) med statusen TEMPORARY. Delarna är stänger, plåtar och tillbehör. Var och en kommer med sin byggproduktresurs, och formsättningen är kopplad till det element den formar.
