---
title: Familles
order: 86
summary: Les familles sont désormais des pièces — vos propres objets avec des paramètres, une table, une armoire, un banc — gérées dans Studio → Pièces…, placées comme n’importe quel élément et exportées sous la classe IFC de votre choix.
---

## Les familles sont désormais des pièces

Ce qui était une **famille** est maintenant une **pièce**. Un projet enregistré avec des familles les ouvre en tant que pièces avec les mêmes noms, valeurs et identifiants, et les objets qui en ont été placés restent là où ils étaient. Chaque sommet qui dépendait d’une formule sur les paramètres devient une esquisse propre à la pièce, avec ses cotes en tant que contraintes, si bien qu’une pièce se modifie sur place dans l’**Éditeur de pièces** : sélectionnez un de ses objets et appuyez sur **Tab** (voir la page [Pièces](studio-parts.md)). Les anciens fichiers **`.lapinfamily`** sont toujours lus et importés comme pièces.

Une pièce est un objet que vous définissez une fois et placez autant de fois que nécessaire. Elle possède des **paramètres** (une largeur, une hauteur, un oui/non pour une étagère) et des **corps**, chacun étant une esquisse fermée extrudée sur une profondeur, et peut aussi contenir des **éléments** tels que des murs ou du mobilier (voir Pièces). Chaque objet placé garde ses propres valeurs et suit la pièce lorsque vous la modifiez. Une pièce appartient au projet ; pour l’utiliser dans d’autres projets, conservez-la dans une bibliothèque (ci-dessous).

## Studio → Pièces…

**Studio → Pièces…** ouvre le [Catalogue de placement](interface.md#the-place-catalogue) sur les pièces, pour en placer une ; son bouton **Pièces…** ouvre le gestionnaire : les pièces du projet, chacune avec le nombre d’objets qui l’utilisent.

![La boîte de dialogue Pièces : les pièces du projet et, pour celle choisie, son nom, sa classe et ses boutons](shots/parts-dialog.webp)

- **Nouvelle** crée un pavé avec les paramètres W, H et D, prêt à être modifié.
- **Nom** : tapez un nouveau nom et appuyez sur Entrée. **Classe IFC** définit sous quelle classe l’objet est exporté : Élément de construction générique (Building element proxy, par défaut), Élément de mobilier (Furnishing element), Poteau (Column), Poutre (Beam), Élément linéaire (Member), Plaque (Plate), Dalle (Slab), Mur (Wall), Terminal de fluide (Flow terminal) et d’autres. Le reste de la définition est conservé.
- **Ouvrir dans l’éditeur de pièces** ferme la boîte de dialogue, passe en 3D et ouvre la pièce dans l’Éditeur de pièces, où l’on modifie ses esquisses, corps, étapes, paramètres et éléments. Lorsque la pièce n’a pas encore d’objet, elle est modifiée sur un objet temporaire qui disparaît à la fermeture de l’éditeur ; rien ne reste dans le modèle.
- **Placer sur le plan**, **Exporter…**, **Conserver sur cet ordinateur** et **Supprimer** sont en dessous ; la suppression est refusée tant que des objets de la pièce se trouvent dans le projet.
- **Importer…** lit un fichier `.lapinpart` ou un ancien fichier `.lapinfamily` à travers l’aperçu d’importation.

Les paramètres, les corps et leurs formules ne se modifient plus ici dans un tableau : ils constituent le navigateur et les Paramètres de l’Éditeur de pièces (voir Pièces). Une cellule reste un nombre ou une formule des paramètres, telle que `W - 0.04`, `H / 2` ou `2 * T`, et la condition **Créé quand** d’un corps permet toujours de le désactiver (`HasShelf`, ou une comparaison comme `W > 1.2`).

## Placer des objets

**Studio → Pièce** place un objet : choisissez la pièce dans la barre, cliquez sur le plan. **R** la tourne d’un quart de tour, **M** l’inverse en miroir, et les boutons de la barre font de même. Un fantôme de l’objet, dessiné au trait, suit le curseur sur le plan, tourné et inversé comme l’indique la barre et aussi large que les valeurs saisies dans la barre le définissent. La barre comporte aussi un champ par paramètre : saisissez une valeur pour le prochain objet, ou laissez vide pour garder celle de la pièce. **Modifier…** ouvre la pièce dans le gestionnaire. **Placer sur le plan** dans le gestionnaire lance le même outil.

![Le fantôme de la table au curseur, tourné d’un quart de tour](shots/part-place-ghost.webp)

![La barre de l’outil Pièce : la pièce, sa rotation, sa symétrie et ses valeurs](shots/part-place-bar.webp)

Un objet se déplace, pivote, s’inverse en miroir, se copie et se supprime comme n’importe quel élément. Il est rangé sur le niveau où vous l’avez placé. Les anciens noms d’outils (**Famille**, **Familles…**) fonctionnent toujours dans les raccourcis, les outils rapides et les interfaces enregistrées.

## Propriétés d’un objet

Sélectionnez un objet pour voir sa section **Pièce** dans les propriétés. Elle indique la pièce et sa classe IFC, et **Pièces…** ouvre le gestionnaire dessus ; le bouton **Éditeur de pièces** en dessous (ou **Tab**) ouvre l’éditeur. Sous elle, la section **Paramètres** liste uniquement les paramètres que la pièce **publie** : un paramètre d’occurrence est un champ propre à cet objet (un champ vide reprend la valeur de la pièce ; saisissez une valeur pour donner la sienne à cet objet, effacez-le pour y revenir), un paramètre de type est en lecture seule, et un paramètre dérivé affiche sa formule. Lorsque plusieurs objets d’une pièce sont sélectionnés, une valeur est appliquée à tous. Une pièce comportant des tailles propose un sélecteur **Taille** à cet endroit, ainsi que dans la barre lors du placement. Voir [Pièces](studio-parts.md) pour configurer les paramètres. En dessous, **Rotation**, **Hauteur au-dessus de l’étage** et **Symétrie** sont les champs propres de l’objet.

![Les propriétés d’un objet : sa propre largeur, l’étagère désactivée, les valeurs de la pièce en gris](shots/part-properties.webp)

![Les tables en 3D, placées dans la maison](shots/part-3d.webp)

Une pièce ne peut pas être supprimée tant que des objets de cette pièce existent dans le projet : supprimez d’abord les objets.

## Créer une pièce à partir d’une esquisse

Dessinez des contours fermés sur un plan, une coupe ou une élévation avec les outils de Dessin (polylignes fermées, rectangles et cercles), sélectionnez-les et choisissez **Créer une pièce depuis une esquisse…**, dans le groupe **Pièce** de l’onglet Dessin ou par clic droit. La boîte de dialogue demande le **nom**, la **profondeur** et la **classe IFC**. Les contours d’un plan sont posés à plat et ceux d’une coupe ou d’une élévation sont dressés. Avec **Largeur, hauteur et profondeur en paramètres** activé, la pièce dispose des paramètres `W`, `H` et `D`, et les bords droit et supérieur du contour suivent `W` et `H`, afin qu’elle s’étire. Le dessin 2D reste là où il était. La nouvelle pièce est sélectionnée dans le gestionnaire ; **Ouvrir dans l’éditeur de pièces** ouvre son esquisse, tracée d’après votre contour et contrainte.

![Créer une pièce à partir de l’esquisse : son nom, sa profondeur et sa classe IFC](shots/part-from-sketch.webp)

![La nouvelle pièce dans son mode d’édition : son esquisse lui appartient en propre](shots/part-from-sketch-tree.webp)

## Fichiers et bibliothèques

Une pièce s’exporte en fichier **`.lapinpart`** (**Exporter…**) et se relit avec **Importer…** ; un fichier `.lapinfamily` produit par une version antérieure est également lu. **Conserver sur cet ordinateur** en garde une copie que la **Bibliothèque** propose dans chaque projet (**Enregistrer dans la bibliothèque** dans l’Éditeur de pièces fait de même). Dans l’application de bureau, **Dossiers de l’entreprise** dans la boîte de dialogue liste les pièces des dossiers de votre agence ; un clic en ajoute une au projet, et **Enregistrer dans le dossier de l’entreprise…** écrit la pièce choisie dans un dossier accessible en écriture. Voir *Dossiers de l’agence dans les boîtes de dialogue de bibliothèque* dans la page Interface.
