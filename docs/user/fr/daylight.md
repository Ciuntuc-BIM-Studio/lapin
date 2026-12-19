---
title: Études d’éclairage naturel
order: 58.5
summary: Heures d’ensoleillement, facteur de lumière du jour et éclairement lumineux dans vos pièces et sur les faces que vous choisissez, calculés par le moteur de Lapin, dessinés sur les plans et les feuilles, affichés en 3D, listés par pièce et exportés en CSV. Valeurs de conception indicatives.
---

**Vue → Études d’éclairage naturel** calcule la quantité de soleil et de lumière du jour que reçoivent vos pièces. Une étude pose une grille de cellules sur le plan de travail de chaque pièce (0,70 m au-dessus du sol par défaut) et sur les faces des éléments que vous choisissez (un terrain, une façade, un toit), puis lance des rayons depuis chaque cellule vers le modèle : murs, planchers, toits, cadres de fenêtres, bâtiments voisins, terrain. Le verre laisse passer la lumière selon sa transmission lumineuse.

Les résultats sont des **valeurs de conception indicatives**, utiles pour comparer des options au stade de l’esquisse : un ciel et un soleil géométriques, un rebond à l’extérieur et une réflexion moyenne à l’intérieur de chaque pièce. Ils ne constituent pas une simulation réglementaire (Radiance et les outils équivalents modélisent la lumière en détail).

![Une étude de facteur de lumière du jour et ses pièces](shots/daylight-dialog.webp)

## Créer une étude

Choisissez un préréglage sous **Nouvelle étude…** ; chacun remplit ce qu’il calcule, le jour et un objectif, que vous pouvez tous modifier :

- **Arrêté MS 119/2014, art. 3** : au moins 1 h 30 de soleil dans les pièces habitables au solstice d’hiver ;
- **SR EN 17037, exposition au soleil (minimum)** : 1,5 heure sur une journée entre le 1er février et le 21 mars ;
- **Facteur de lumière du jour de 2 %** sur la moitié de chaque pièce ;
- **SR EN 17037, éclairement (minimum)** : 300 lx sur la moitié de la pièce pendant la moitié des heures de jour, par ciel clair.

Ces valeurs sont les points de départ des préréglages, indiqués à titre indicatif : les règles applicables à votre projet et leur méthode exacte de mesure vous reviennent à vérifier et à paramétrer.

Choisissez ensuite :

- **Calcule** : **Heures d’ensoleillement** (heures de soleil direct), **Facteur de lumière du jour** (% de la lumière extérieure sous un ciel couvert) ou **Éclairement** (lux sous un ciel clair, avec le soleil).
- **Pièces** : toutes les pièces du projet, toutes les pièces d’un niveau, ou les pièces sélectionnées. **Faces de → Utiliser la sélection** ajoute les faces des éléments sélectionnés (tournées vers le haut ou sur le côté ; les faces tournées vers le bas sont écartées).
- **Jour** et **Heures** (heures d’ensoleillement et éclairement), avec un pas de 5, 10 ou 15 minutes ; chaque échantillon se situe au milieu de son pas. Les heures d’ensoleillement acceptent aussi une plage de jours (**au**, **tous les** n jours) : chaque cellule affiche alors la moyenne d’heures par jour.
- **Grille** : 100, 250, 500 ou 1000 mm. La grille part de l’origine du projet, afin que les grilles de pièces voisines s’alignent. Une étude comporte au plus 80 000 cellules.
- **Le verre bloque le soleil** (heures d’ensoleillement) : désactivé par défaut, afin que le soleil atteigne une pièce à travers ses fenêtres.
- **Rayons** par cellule (128, 256 ou 512) et **Facteurs de réflexion** de la pièce (plafond 0,7, murs 0,5, sol 0,2 par défaut) pour le facteur de lumière du jour et l’éclairement.
- **Objectif** : une cellule réussit lorsqu’elle atteint la valeur (une cellule d’éclairement, pendant la part des heures de jour que vous fixez) ; une pièce réussit lorsque la part de sa surface que vous fixez réussit (0 : n’importe où dans la pièce).

Le soleil est celui du projet : Gérer → **Emplacement** définit le lieu, et son fuseau horaire ainsi que l’heure d’été suivent (sans lieu défini, Bucarest).

## Lancer le calcul

**Lancer** calcule l’étude. Une grande étude prend un certain temps : la progression s’affiche et **Annuler** l’arrête sans rien modifier. Les résultats restent dans le projet ; rien ne se recalcule tout seul. Lorsque le modèle ou l’étude change, la boîte de dialogue indique que les résultats sont **obsolètes** : relancez le calcul.

Pour chaque pièce, le tableau donne la **moyenne**, le **minimum** et le **maximum**, l’**uniformité** (minimum ÷ moyenne), la part de sa surface qui atteint l’objectif et si elle réussit. Pour une étude de facteur de lumière du jour ou d’éclairement, chaque pièce affiche également sa surface vitrée (W), la transmission du verre (τ), son facteur de réflexion moyen (R) et sa composante réfléchie interne (IRC).

**Afficher en 3D** colore les cellules dans la vue 3D, avec la légende dans son coin : les dix couleurs de Ladybug du bleu au rouge (heures d’ensoleillement 0–7 h, facteur de lumière du jour 0–5 %, éclairement 0–2000 lx), ou vert et rouge lorsque l’étude a un objectif.

![Le facteur de lumière du jour en 3D, toiture masquée](shots/daylight-3d.webp)

## Sur les plans, les feuilles et les nomenclatures

Une étude est dessinée sur les plans du niveau de ses pièces, sur le sol de chaque pièce, avec sa légende et la moyenne de chaque pièce à côté ; comme le moteur la dessine, un plan placé sur une feuille l’imprime aussi, y compris dans le PDF. Décochez **La carte sur les plans de ses pièces** pour ne pas afficher l’étude sur les plans ; les plans montrent la dernière étude calculée.

![Heures d’ensoleillement au solstice d’hiver, sur le plan](shots/daylight-plan.webp)

La nomenclature **Éclairage naturel par pièce** liste chaque pièce de la dernière étude calculée (ou de l’étude nommée dans la nomenclature) : les mêmes valeurs que dans la boîte de dialogue. **CSV** écrit chaque cellule : son numéro, sa pièce ou son élément, ses coordonnées, sa normale, sa valeur et, avec un objectif, si elle réussit.

## Comment c’est calculé

- **Heures d’ensoleillement** : pour chaque pas de temps, un rayon de la cellule vers le soleil (jusqu’à 1500 m), compté lorsque le soleil est au-dessus de l’horizon, ne rase pas la face de la cellule et n’est pas obstrué.
- **Facteur de lumière du jour** : les rayons de la cellule se répartissent sur son hémisphère de ciel (pondérés par le cosinus) sous le ciel couvert normalisé CIE, dont la luminance croît de l’horizon au zénith selon (1 + 2 sin α) / 3. Un rayon qui atteint le ciel ajoute la luminance de sa zone ; un rayon qui atteint le sol sous l’horizon ajoute la lumière du sol (réflexion 0,2) ; un rayon qui rencontre une surface extérieure ajoute sa lumière (réflexion 0,2). Le verre sur le trajet multiplie par sa transmission lumineuse. Les rayons qui s’arrêtent à l’intérieur de la pièce même de la cellule sont pris en compte par la **composante réfléchie interne**, calculée pour toute la pièce selon la formule split-flux du BRE : IRC = τ W / (A (1 − R)) × (39 Rfw + 5 Rcw), avec W la surface vitrée, A l’ensemble des surfaces de la pièce, R leur facteur de réflexion moyen, Rfw celui du sol et de la moitié inférieure des murs, Rcw celui du plafond et de la moitié supérieure des murs, et τ la transmission lumineuse du vitrage.
- **Éclairement** : les mêmes rayons sous le ciel clair CIE de chaque pas de temps, mis à l’échelle de la lumière diffuse du ciel clair, plus le soleil direct à travers le verre et le soleil réfléchi sur le sol de la pièce (selon la même règle split-flux). La valeur d’une cellule est sa moyenne sur les heures de jour.

La **transmission lumineuse** d’un matériau est la valeur propre de son verre : dans **Matériaux**, réglez **Transmission lumineuse (VLT)** d’après les données du fabricant. Sans valeur saisie, Lapin la déduit de l’aspect du matériau (verre clair : 0,70).
