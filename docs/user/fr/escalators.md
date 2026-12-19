---
title: Escaliers mécaniques et trottoirs roulants
order: 44
summary: Des escaliers mécaniques et trottoirs roulants entre deux niveaux ou sur une longueur, à partir de six styles aux dimensions indicatives selon EN 115-1, avec leur charpente, fosse, marches ou palettes, balustrades et mains courantes, les trémies dans les planchers, les symboles en plan avec flèche de sens, une nomenclature et l’IFC.
---

## Poser un escalier mécanique

**Architecture → Escalier mécanique** (<kbd>EK</kbd>) prend deux clics dans un plan : l’extrémité basse de l’escalier mécanique, puis le sens dans lequel il monte. Il monte du niveau du plan au niveau au-dessus ; sa longueur découle de la hauteur à franchir et de son inclinaison, quelle que soit la distance entre les deux clics. Un trottoir roulant horizontal a pour longueur la distance entre les deux clics.

Tant que l’outil est actif, la barre de la ligne de commande et le panneau des propriétés affichent **le style** qu’il pose :

| Style | Largeur | Inclinaison | Usage |
|---|---|---|---|
| Escalier mécanique 1000, 30° | marches de 1000 mm | 30° | deux personnes par marche : magasins, gares, aéroports |
| Escalier mécanique 800, 30° | marches de 800 mm | 30° | bureaux, petits commerces |
| Escalier mécanique 600, 30° | marches de 600 mm | 30° | là où il reste peu de place |
| Escalier mécanique 1000, 35° | marches de 1000 mm | 35° | plus raide et plus court, jusqu’à 6 m de dénivelé |
| Trottoir roulant 1000, horizontal | palettes de 1000 mm | 0° | aéroports et longs couloirs |
| Trottoir roulant incliné 1000, 12° | palettes de 1000 mm | 12° | chariots entre deux niveaux |

Chaque dimension est **indicative** : les données du fabricant et la norme EN 115-1 font foi.

## Ses composants

Un escalier mécanique est construit depuis son extrémité basse : une plaque de palier (1 m), ses marches horizontales (0,4 m chacune, deux par défaut), le raccordement courbe vers la pente, la pente elle-même (le dénivelé divisé par la tangente de son inclinaison), puis la même chose en haut. Sous les marches court sa charpente en treillis, son extrémité basse dans une fosse sous le plancher ; de part et d’autre des marches se trouvent les plinthes et les bandes latérales, puis les balustrades (verre ou métal) avec leurs mains courantes. Un trottoir roulant comporte des palettes sans marches.

![Un escalier mécanique en 3D, montant au premier étage à travers sa trémie](shots/escalator-3d.webp)

Les planchers s’ouvrent automatiquement pour lui : le plancher inférieur pour sa fosse, le plancher supérieur là où il laisserait aux marches moins de 2,30 m de hauteur libre. Lorsque vous le déplacez, le faites pivoter, le copiez ou le modifiez, les trémies suivent ; un plancher dessiné après lui s’ouvre avec **Trémies de plancher** dans ses propriétés (ou **Architecture → Trémies de gaine**).

## Dans les dessins

![Un escalier mécanique dans le plan de son niveau inférieur : les marches jusqu’à la coupe, la ligne de brisure, le reste au-dessus, la flèche](shots/escalator-plan.webp)

Le plan de son niveau inférieur dessine les marches jusqu’à la coupe du plan, une ligne de brisure, le reste en élévation au-dessus, et la flèche dans le sens de marche (partant d’un petit cercle à sa queue). Le plan du niveau supérieur dessine la partie visible à travers la trémie du plancher, jusqu’au palier haut, avec sa flèche. Les coupes et les élévations dessinent son volume : la charpente, les marches, les balustrades et les mains courantes.

![Le même escalier mécanique dans le plan du niveau supérieur](shots/escalator-plan-upper.webp)

## Ses propriétés, sa nomenclature et l’IFC

![Les propriétés d’un escalier mécanique : son style, ses niveaux, son profil et ses dimensions](shots/escalator-properties.webp)

Sélectionnez-le pour changer son style, son niveau bas et le niveau vers lequel il monte (ou **Aucun : dénivelé propre**, avec le dénivelé saisi dans ses champs). Son profil en long est dessiné au-dessus de ses dimensions : le dénivelé, la longueur et la largeur hors tout, l’inclinaison, la largeur de marche ou de palette, la capacité en personnes par heure (tableau d’EN 115-1, indicatif) et le nombre de marches sur la pente. Les exigences d’EN 115-1 sont rappelées en dessous : 35° uniquement jusqu’à 6 m de dénivelé et 0,5 m/s, trois marches horizontales au-delà de 0,5 m/s ou de 6 m de dénivelé, 0,75 m/s au maximum, un trottoir roulant incliné au-delà de 6° à 0,5 m/s au maximum.

Ses champs suivent : inclinaison, largeur de marche ou de palette, marches horizontales à chaque palier, sens (montée ou descente), balustrade, hauteur de main courante, hauteur de charpente, profondeur de fosse, dénivelé propre, longueur d’un trottoir horizontal et vitesse. Faites glisser la poignée de son extrémité basse pour le déplacer et la poignée le long de son axe pour le faire pivoter.

**Architecture → Nomenclature des escaliers mécaniques** liste chaque escalier mécanique et trottoir roulant avec son type, sa largeur, son inclinaison, son dénivelé, sa longueur, sa vitesse, sa capacité et ses niveaux.

Chacun possède un type formé de sa nature, sa largeur et son inclinaison (Escalier mécanique 1000, 30°), partagé entre éléments identiques, de sorte qu’un article de prix posé sur le type les chiffre tous. En IFC, c’est un **IfcTransportElement** avec le type prédéfini **ESCALATOR** ou **MOVINGWALKWAY**, d’un **IfcTransportElementType**, avec **Pset_TransportElementCommon** ; les trémies des planchers sont des IfcOpeningElement des dalles. Lapin relit son propre fichier comme un escalier mécanique natif.
