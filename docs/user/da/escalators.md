---
title: Rulletrapper og rullefortove
order: 44
summary: Rulletrapper og rullefortove mellem to etager eller langs en længde, ud fra seks stile med vejledende mål efter EN 115-1, med gitterdrager, grube, trin eller lameller, balustre og håndlister, åbninger i dækkene, plansymboler med retningspil, en liste og IFC.
---

## Placér en

**Arkitektur → Rulletrappe** (<kbd>EK</kbd>) tager to klik i en plan: rulletrappens nederste ende og derefter den vej, den stiger. Den stiger fra planens etage til etagen ovenover; dens længde følger af stigningen og hældningen, uanset afstanden mellem klikkene. Et vandret rullefortov er lige så langt som afstanden mellem de to klik.

Mens værktøjet er aktivt, viser kommandolinjens bjælke og egenskabspanelet **den stil**, det sætter:

| Stil | Bredde | Hældning | Anvendelse |
|---|---|---|---|
| Rulletrappe 1000, 30° | 1000 mm trin | 30° | to personer pr. trin: butikker, stationer, lufthavne |
| Rulletrappe 800, 30° | 800 mm trin | 30° | kontorer, mindre butikker |
| Rulletrappe 600, 30° | 600 mm trin | 30° | hvor der er lidt plads tilbage |
| Rulletrappe 1000, 35° | 1000 mm trin | 35° | stejlere og kortere, op til en stigning på 6 m |
| Rullefortov 1000, vandret | 1000 mm lameller | 0° | lufthavne og lange gange |
| Hældende rullefortov 1000, 12° | 1000 mm lameller | 12° | indkøbsvogne mellem to etager |

Hvert mål er **vejledende**: producentens data og EN 115-1 bestemmer.

## Dens dele

En rulletrappe bygges op fra sin nederste ende: en reposplade (1 m), dens flade trin (0,4 m hver, to som standard), buen over i hældningen, selve hældningen (stigningen divideret med tangens til hældningen) og det samme øverst. Under trinnene løber dens gitterdrager, med den nederste ende i en grube under gulvet; langs trinnene sidder sokkelplader og dækplader, derefter balustrene (glas eller metal) med deres håndlister. Et rullefortov har lameller uden trin.

![En rulletrappe i 3D, der stiger til første sal gennem sin åbning](shots/escalator-3d.webp)

Dækkene åbner sig for den af sig selv: det nederste dæk for dens grube, det øverste dæk der, hvor den ville give trinnene mindre end 2,30 m fri højde. Når du flytter, drejer, kopierer eller ændrer den, følger åbningerne med; et dæk tegnet efter den åbnes med **Dækåbninger** i dens egenskaber (eller **Arkitektur → Skaktåbninger**).

## På tegningerne

![En rulletrappe i planen for sin nederste etage: trinnene op til snittet, brudlinjen, resten ovenover, pilen](shots/escalator-plan.webp)

Planen for dens nederste etage tegner trinnene op til planens snit, en brudlinje, resten af den ovenover og pilen i kørselsretningen (fra en lille cirkel ved dens hale). Planen for etagen ovenover tegner den del, der ses gennem dækkets åbning, ned til det øverste repos, med sin pil. Snit og facader tegner dens krop: gitterdrageren, trinnene, balustrene og håndlisterne.

![Samme rulletrappe i planen for etagen ovenover](shots/escalator-plan-upper.webp)

## Egenskaber, liste og IFC

![En rulletrappes egenskaber: stil, etager, profil og mål](shots/escalator-properties.webp)

Markér den for at ændre dens stil, dens nederste etage og den etage, den stiger til (eller **Ingen: egen stigning**, med stigningen skrevet i dens felter). Dens profil langs længden tegnes over dens mål: stigningen, den samlede længde og bredde, hældningen, trin- eller lamelbredden, kapaciteten i personer pr. time (EN 115-1's tabel, vejledende) og trinnene på hældningen. Det, EN 115-1 kræver, står under den: 35° kun op til en stigning på 6 m og 0,5 m/s, tre flade trin over 0,5 m/s eller en stigning på 6 m, højst 0,75 m/s, et hældende rullefortov over 6° højst 0,5 m/s.

Dens felter følger: hældning, trin- eller lamelbredde, flade trin ved hvert repos, retning (op eller ned), balustrade, håndlistehøjde, dragerhøjde, grubedybde, egen stigning, længden på et vandret rullefortov og dens hastighed. Træk grebet i den nederste ende for at flytte den og grebet langs den for at dreje den.

**Arkitektur → Rulletrappeliste** oplister hver rulletrappe og hvert rullefortov med art, bredde, hældning, stigning, længde, hastighed, kapacitet og etager.

Hver har en type dannet af dens art, bredde og hældning (Rulletrappe 1000, 30°), som deles af ensartede enheder, så en prisvare lagt på typen prissætter dem alle. I IFC er den et **IfcTransportElement** med den foruddefinerede type **ESCALATOR** eller **MOVINGWALKWAY**, af en **IfcTransportElementType**, med **Pset_TransportElementCommon**; dækkenes åbninger er IfcOpeningElements i pladerne. Lapin læser sin egen fil tilbage som en nativ rulletrappe.
