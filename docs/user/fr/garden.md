---
title: Jardin et petite ferme (expérimental)
order: 52.2
summary: Expérimental. Planches de culture, rangs de culture et parcelles semées avec des cultures courantes en Roumanie, serres tunnel et serres simples par-dessus, comptés et dessinés en plan et en 3D. Valeurs indicatives, gratuit et non commercial.
---

> **Expérimental.** Une première étape d’un ensemble plus large (calendrier, soleil et sol, compagnonnage, eau, rendement) : ses valeurs et son comportement évolueront. Chaque valeur de culture et de serre est **indicative** : vérifiez-la pour votre lieu, votre variété et votre fournisseur, et modifiez-la. Une serre ici n’est **pas un dimensionnement structurel** : vérifiez son ossature, son ancrage et sa couverture pour le vent et la neige de votre site. Proposé gratuitement et sans but commercial.

Le groupe **Jardin** de l’onglet **Site** dessine un jardin ou une petite ferme sur le site : planches, rangs et champs semés de cultures, ainsi que des tunnels et serres par-dessus. Lapin compte les plants, les surfaces et la première récolte, ainsi que les arceaux, le film, les panneaux et les piquets des serres, à chaque demande, à partir de ce qui est dessiné.

![Un jardin : planches par zones, un rang de tomates, un champ de maïs et une serre tunnel remplie de planches](shots/garden-plan.webp)

## Planches, rangs et champs

- **Planche de culture** (GD) : son contour, semé en rangs en travers avec la culture choisie.
- **Rang de culture** (GW) : un tracé, une culture le long de celui-ci, un ou plusieurs rangs côte à côte.
- **Parcelle cultivée** (GF) : un contour semé d’une grande culture (maïs, pommes de terre, blé).

Tant qu’un outil est actif, Propriétés affiche la culture qu’il sème. Une planche est semée en rangs le long de son côté le plus long, ou dans la direction que vous indiquez (**Direction des rangs**), à un demi-espacement de ses bords, avec autant de plants qu’il en tient selon l’espacement sur le rang et entre les rangs de la culture.

Une planche peut être divisée en **zones** côte à côte : chaque zone reçoit une culture, sa part de la largeur de la planche, et son propre espacement ou celui de sa culture. **Surélevée de** rehausse une planche surélevée, sa terre étant dessinée sous les plants. **Date de plantation** donne la première récolte (la date plus le nombre de jours de la culture). **Graine** est la variante de placement de la planche : la même graine fait toujours pousser la planche de la même façon, une autre déplace légèrement les plants, jamais leur nombre.

![Les zones d’une planche, ses plants et sa première récolte](shots/garden-bed-properties.webp)

Les plants reposent sur le terrain (voir [Le site et ses données](site.md)), ou sinon sur le niveau. Faites glisser les poignées sur le contour d’une planche pour la modifier ; chaque modification constitue une étape d’annulation.

## Ce qui est compté

Rien n’est stocké : les plants et la surface de chaque culture, les rangs et leur longueur, ainsi que la première récolte sont calculés à chaque demande. Ils s’affichent dans Propriétés, dans les quantités (`Lapin_GardenQuantities`), et dans la **Nomenclature du jardin** (Exécution → Nomenclatures…) : une ligne par planche et par culture, avec les totaux.

## La bibliothèque de cultures

**Bibliothèque de cultures** liste environ soixante-quatorze cultures courantes en Roumanie : légumes (maïs, pommes de terre, tomates, poivrons, concombres, haricots, oignons, ail, choux, carottes, persil, aneth, laitue, courgettes, potirons, tournesols…), grandes cultures, aromates, fleurs (œillets d’Inde, soucis, zinnias, pétunias, rosiers, tulipes, lavande…) et fraises, chacune avec ses noms anglais, roumain et latin, sa famille, sa hauteur, son étalement, son espacement, ses jours jusqu’à la récolte, son besoin en soleil, sa tolérance au gel et le pH du sol.

![La bibliothèque de cultures](shots/garden-crop-library.webp)

Ces valeurs constituent le tableau indicatif propre à Lapin, arrondi d’après les usages horticoles généraux. Modifiez une culture et cliquez sur **Enregistrer dans ce projet** : le projet conserve sa propre copie, qu’utilisent ensuite ses planches ; **Revenir aux valeurs de Lapin** rétablit celles de Lapin. Ajoutez vos propres cultures, et utilisez **Exporter…** ou **Importer…** pour transférer les cultures du projet vers un autre projet sous forme de fichier.

## Serres tunnel et serres

**Serre** (GH) dessine une serre tunnel ou une serre du type choisi : deux points le long d’un grand côté, puis un troisième sur le côté où elle s’étend (sa largeur). Le dos d’une serre adossée est le côté tracé en premier. Tant que l’outil est actif, Propriétés affiche le type qu’il dessine et l’aperçu du moteur.

Quatre formes : une serre tunnel à arceau circulaire (un demi-cercle, ou une demi-ellipse lorsque sa hauteur sous faîtage ne vaut pas la moitié de sa largeur), une serre tunnel à arceau gothique (ogival), une serre à deux pans et une serre adossée. **Types de serres** ouvre le configurateur : les six types de Lapin (un tunnel de 6 × 20 m à 1,5 m, un elliptique de 4 × 10 m, un gothique de 8 × 30 m, une serre en polycarbonate de 3 × 4 m, une serre en verre et bois de 3,2 × 6 m, une serre adossée de 2 × 4 m) et ceux du projet, avec l’aperçu du moteur en plan, en coupe et en 3D.

![Le configurateur de serres](shots/garden-greenhouse-types.webp)

Un type définit la largeur, la longueur et la hauteur, les pieds droits ou murets latéraux, l’entraxe des arceaux ou portiques, les profilés (tube rond ou rectangulaire, bois), les pannes et travées contreventées, la couverture (film polyéthylène simple ou double paroi, plaques de polycarbonate ou vitrages), les portes à chaque pignon, les ouvrants latéraux enroulables et les lucarnes d’aération, ainsi que l’ancrage (piquets battus, lisse basse sur piquets, semelle filante en béton). La serre dessinée conserve sa propre longueur et sa largeur ; ses poignées déplacent ses pignons et ses côtés, et **Faire pivoter** ou sa **Rotation** la tournent.

Une planche dont le centre se trouve sous une serre est **protégée**. **Remplir de planches** dispose des planches le long de la serre avec des allées entre elles, en une seule étape.

![Les quantités d’une serre tunnel](shots/garden-greenhouse-properties.webp)

Ce qu’une serre mesure, à titre indicatif : ses arceaux ou portiques, les barres par rôle et par profilé avec leur longueur et leur masse, le film (sa largeur développée sur l’arceau avec l’enfouissement, le rouleau à commander, sa surface avec les recouvrements et les pignons) ou les panneaux dans lesquels chaque face est découpée et les plaques dont ils proviennent, les portes, ouvrants et piquets, la surface couverte, le volume d’air et les planches dessous. Dans Propriétés, dans `Lapin_GreenhouseQuantities`, et dans la **Nomenclature des serres** et **Barres de serres**.

## En 3D

Les plants sont dessinés un par un, sinon en bandes de rangs, sinon en un bloc par zone pour un grand champ. En vue réaliste, les rangs de légumes, le maïs et les fleurs poussent sous forme de plantes détaillées. Une serre montre son ossature, ses portes et ouvrants, et sa couverture par transparence.

![Le jardin en 3D](shots/garden-3d.webp)

## En IFC

Une planche est un `IfcGeographicElement` (VEGETATION), comme le sont les plantations. Une serre est un `IfcElementAssembly` (Polytunnel, Gothic polytunnel, Gable greenhouse, Lean-to greenhouse) composé de ses barres, couvertures ou plaques, portes, fenêtres (ouvrants), ancrages au sol et semelle ; chaque élément conserve son GlobalId lorsque les valeurs de la serre changent.

## L’extension Jardin

Le jardin a d’abord été proposé sous forme de l’extension *Garden and small farm (experimental)*. Lapin l’intègre désormais directement : les projets créés avec l’extension s’ouvrent sans changement, et l’extension, si elle est installée, est laissée désactivée au démarrage (**Extensions** en indique la raison). Désinstallez-la à cet endroit.
