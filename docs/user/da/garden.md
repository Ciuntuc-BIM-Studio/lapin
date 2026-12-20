---
title: Have og lille brug (eksperimentel)
order: 52.2
summary: Eksperimentel. Havebede, afgrøderækker og marklodder sået med afgrøder almindelige i Rumænien, folietunneler og enkle drivhuse over dem, talt op og tegnet i plan og 3D. Vejledende værdier, gratis og ikke-kommerciel.
---

> **Eksperimentel.** Første trin i en større plan (kalender, sol og jord, naboer, vand, udbytte): værdier og opførsel vil ændre sig. Enhver værdi for afgrøder og drivhuse er **vejledende**: tjek den for dit sted, din sort og din leverandør, og ændr den. Et drivhus her er **ikke en konstruktionsberegning**: tjek dets ramme, forankring og overdækning for dit steds vind og sne. Tilbydes gratis og uden kommercielt formål.

Gruppen **Have** på fanen **Grund** tegner en have eller et lille brug på grunden: bede, rækker og marker sået med afgrøder samt folietunneler og drivhuse over dem. Lapin tæller planterne, arealerne og den første høst samt drivhusenes bøjler, folie, plader og pæle ved hver forespørgsel ud fra det, der er tegnet.

![En have: bede i zoner, en række tomater, en mark med majs og en folietunnel fyldt med bede](shots/garden-plan.webp)

## Bede, rækker og marker

- **Havebed** (GD): dets omrids, sået i rækker på tværs med den valgte afgrøde.
- **Afgrøderække** (GW): en sti, én afgrøde langs den, én eller flere rækker side om side.
- **Markparcel** (GF): et omrids sået med en markafgrøde (majs, kartofler, hvede).

Mens et værktøj er aktivt, viser Egenskaber den afgrøde, det sår. Et bed sås i rækker langs sin længste kant eller i den retning, du angiver (**Rækkernes retning**), en halv afstand inde fra kanterne, med så mange planter, der er plads til med afgrødens afstand i rækken og mellem rækkerne.

Et bed kan deles op i **zoner** side om side: hver zone én afgrøde, dens andel af bedets bredde og dens egen afstand eller afgrødens. **Hævet med** løfter et højbed, så jorden tegnes under planterne. **Plantedato** giver den første høst (datoen plus afgrødens antal dage). **Frø** er bedets placeringsvariant: samme frø lader altid bedet vokse på samme måde, et andet flytter planterne lidt, aldrig deres antal.

![Et beds zoner, planter og første høst](shots/garden-bed-properties.webp)

Planterne står på terrænet (se [Grunden og dens data](site.md)), ellers på etagen. Træk i grebene på et beds omrids for at ændre det; hver ændring er ét fortryd-trin.

## Hvad der tælles

Intet gemmes: hver afgrødes planter og areal, rækkerne og deres længde samt den første høst beregnes, hver gang de efterspørges. De vises i Egenskaber, i mængderne (`Lapin_GardenQuantities`) og i **Havekalender** (Udførelse → Skemaer…): én række pr. bed og afgrøde, med totalerne.

## Afgrødebiblioteket

**Afgrødebibliotek** oplister omkring fireoghalvfjerds afgrøder almindelige i Rumænien: grøntsager (majs, kartofler, tomater, peberfrugter, agurker, bønner, løg, hvidløg, kål, gulerødder, persille, dild, salat, squash, græskar, solsikker…), markafgrøder, krydderurter, blomster (fløjlsblomst, morgenfrue, zinnia, petunia, roser, tulipaner, lavendel…) og jordbær, hver med sine engelske, rumænske og latinske navne, sin familie, højde, udbredelse, planteafstand, dage til høst, sol, frost og jordens pH.

![Afgrødebiblioteket](shots/garden-crop-library.webp)

Værdierne er Lapins egen vejledende tabel, afrundet ud fra almindelig gartneripraksis. Ændr en afgrøde, og vælg **Gem i dette projekt**: projektet beholder sin egen kopi, som dets bede derefter bruger; **Tilbage til Lapins værdier** bringer Lapins tilbage. Tilføj dine egne afgrøder, og **Eksportér…** eller **Importér…** projektets afgrøder som en fil for at tage dem med til et andet projekt.

## Folietunneler og drivhuse

**Drivhus** (GH) tegner en folietunnel eller et drivhus af den valgte type: to punkter langs den ene langside og derefter et tredje på den side, det står på (dets bredde). Et vægdrivhus' bagside er den tegnede side. Mens værktøjet er aktivt, viser Egenskaber den type, det tegner, og beregningskernens forhåndsvisning af det.

Fire arter: en folietunnel med rund bue (en halvcirkel eller en halvellipse, når dens pilhøjde ikke er halvdelen af bredden), en folietunnel med gotisk (spids) bue, et drivhus med sadeltag og et vægdrivhus. **Drivhustyper** åbner konfiguratoren: Lapins seks typer (en 6 × 20 m tunnel ved 1,5 m, en 4 × 10 m elliptisk, en 8 × 30 m gotisk, et 3 × 4 m drivhus i polycarbonat, et 3,2 × 6 m i glas og træ, et 2 × 4 m vægdrivhus) og projektets egne, med beregningskernens forhåndsvisning i plan, snit og 3D.

![Drivhuskonfiguratoren](shots/garden-greenhouse-types.webp)

En type angiver bredde, længde og højde, ben eller sidevægge, bue- eller rammeafstand, profiler (rundt eller rektangulært rør, tømmer), åse og afstivede fag, overdækningen (polyethylenfolie i ét eller to lag, polycarbonatplader eller glasruder), døre i hver gavl, oprullelige sider og luftvinduer samt forankringen (jordspyd, bundskinne på spyd, støbt stribefundament). Det tegnede drivhus beholder sin egen længde og bredde; dets greb flytter ender og sider, og **Rotér** eller dets **Drejning** drejer det.

Et bed, hvis midte ligger under et drivhus, er **beskyttet**. **Fyld med bede** lægger bede langs drivhuset med stier imellem i ét trin.

![En folietunnels mængder](shots/garden-greenhouse-properties.webp)

Hvad et drivhus måler, vejledende: dets bøjler eller rammer, stængerne efter rolle og profil med deres længde og vægt, folien (dens bredde hen over buen med nedgravning, den rulle, der skal bestilles, dens areal med overlæg og gavle) eller de plader, hver flade skæres i, og de ark, de kommer fra, døre, luftvinduer og spyd, det overdækkede areal, luftvolumenet og bedene under det. I Egenskaber, i `Lapin_GreenhouseQuantities` og i **Drivhusliste** og **Drivhusets profiler**.

## I 3D

Planterne tegnes én for én, ellers som rækkestriber, ellers som en blok pr. zone for en stor mark. I den realistiske visning vokser grøntsagsrækker, majs og blomster som detaljerede planter. Et drivhus viser sine rammer, sine døre og luftvinduer og sin gennemsigtige overdækning.

![Haven i 3D](shots/garden-3d.webp)

## I IFC

Et bed er et `IfcGeographicElement` (VEGETATION), ligesom beplantninger er det. Et drivhus er et `IfcElementAssembly` (Polytunnel, Gothic polytunnel, Gable greenhouse, Lean-to greenhouse) af sine stænger, overdækninger eller plader, døre, vinduer (luftvinduer), jordankre og fundament; hver del beholder sit GlobalId, når drivhusets værdier ændres.

## Have-udvidelsen

Haven blev først tilbudt som udvidelsen *Garden and small farm (experimental)*. Lapin har den nu indbygget: projekter lavet med udvidelsen åbner uændret, og udvidelsen, hvis den er installeret, holdes slået fra ved opstart (**Udvidelser** siger hvorfor). Afinstallér den der.
