---
title: Commandes et mots de la ligne de commande
order: 81
summary: Un seul jeu de commandes de dessin et de modélisation, tapées avec les noms d’AutoCAD ou de Rhino, lancées depuis Dessin ou depuis Studio, identiques dans chaque vue.
---

## Un seul jeu de commandes

Dessiner dans Lapin repose sur un seul jeu de commandes, que vous dessiniez un plan, esquissiez sur une face en 3D ou définissiez une pièce. **Dessin** et **Studio** lancent les mêmes commandes : **Ligne** de l’onglet Dessin, **Ligne** de l’onglet Studio, <kbd>L</kbd>, **LINE** et **Line** de Rhino sont une seule et même commande. Dessinez avec les boutons, ou tapez un mot sur la ligne de commande puis appuyez sur <kbd>Enter</kbd>.

Les noms de Rhino sont des **alias** à côté de ceux d’AutoCAD : ils ne remplacent jamais un mot que vous tapez déjà. <kbd>L</kbd> reste Ligne et <kbd>A</kbd> reste Arc, et les mots que vous avez attribués à vos propres commandes (**Fichier → Préférences → Raccourcis**) sont conservés. Le tableau ci-dessous liste chaque commande avec ses mots ; tapez n’importe lequel d’entre eux, en majuscules ou non.

<!-- commands -->

**Pousser/Tirer** répond au mot **PushPull** (et correspond à <kbd>PU</kbd> dans l’onglet Studio). Les **Booléennes** prennent la sélection : avec des solides Studio sélectionnés, **BooleanUnion**, **BooleanDifference** et **BooleanIntersection** (ou **UNION**, **SUBTRACT**, **INTERSECT**) créent l’opération booléenne dynamique de Studio, avec le premier solide comme cible ; avec des formes dessinées en 2D sélectionnées dans une vue, elles additionnent, soustraient et intersectent ces formes.

## Aide sur la ligne de commande

Tapez **HELP** et appuyez sur <kbd>Enter</kbd> : la ligne de commande demande quelle commande, et vous tapez son mot (n’importe lequel de ses mots, ceux de Rhino aussi, comme `Sweep1`) puis appuyez sur <kbd>Enter</kbd>. Elle écrit alors les mots de la commande, où elle s’exécute et ce qu’elle demande, une invite après l’autre. <kbd>Enter</kbd> sans mot liste toutes les commandes avec leurs mots. `?loft` fait cela en une seule fois. Ces mots sont les mêmes que ceux suggérés par la ligne de commande pendant la frappe : la suggestion d’une commande affiche ses autres mots et les touches de son bouton.

![HELP Sweep1 dans l’historique des invites : les mots de la commande, où elle s’exécute, ce qu’elle demande](shots/commands-help.webp)

## L’onglet Studio et l’onglet Dessin

Le groupe **Esquisse** de l’onglet **Studio** lance les commandes ci-dessus :

- **Ligne**, **Rectangle**, **Cercle**, **Décaler** et **Polyligne**, l’**Arc par 3 points**, ainsi que **Ajuster**, **Prolonger** et **Raccord** sous **Modifications d’esquisse**, dans la vue devant vous : dans un plan, une coupe ou une élévation, ce sont les commandes de l’onglet Dessin, qui dessinent dans cette vue ; sur un plan de travail en 3D, elles dessinent dessus.
- **Saisie directe**, un bouton à côté d’elles, bascule entre les dessiner à la manière de SketchUp et comme des commandes CAO ([ci-dessous](#direct-input)). Activé en vue 3D, les boutons Ligne, Rectangle, Cercle et Décaler dessinent directement sur la face sous le curseur, comme dans SketchUp ([Esquisser en 3D](studio.md#sketching-in-3d)).
- Leurs raccourcis clavier, <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KA</kbd> et <kbd>KO</kbd>, restent inchangés.

## Saisie directe

**Saisie directe** est un mode sur les mêmes commandes, et non d’autres outils : **Studio → Esquisse → Saisie directe**, ainsi qu’un bouton sur la puce du plan de travail et sur celle d’un outil dessinant en 3D. Ce réglage est conservé pour cet ordinateur : activé pour la vue 3D et désactivé pour les vues 2D jusqu’à ce que vous le changiez (l’interrupteur devant vous est celui de la vue dans laquelle vous vous trouvez).

- **Activé, en vue 3D**, Ligne, Rectangle, Cercle et Décaler (depuis l’un ou l’autre onglet, tapés comme `L`, `REC`, `C`, `O` ou `LINE`, ou par <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KO</kbd>) dessinent à la manière de SketchUp : le curseur déduit extrémités, milieux, arêtes ainsi que les axes rouge, vert et bleu situés dans le plan (les flèches en verrouillent un), et une valeur se tape sans cliquer dans aucune case. Une forme fermée reçoit aussitôt la flèche pousser/tirer. Au-dessus d’une face plane, la face sert de plan ; lorsqu’un plan est désigné comme plan de travail (**CPLANE**, **Choisir une face**, un plan de référence sélectionné), ils dessinent dessus. Décaler agit sur une face, donc sur un plan nommé c’est la commande OFFSET elle-même qui s’applique. Pendant qu’une esquisse est ouverte (Esquisser sur une face, l’esquisse d’une pièce ou d’un contour), elles restent les commandes CAO, qui conservent ses contraintes.
- **Désactivé**, ce sont uniquement les commandes CAO : les accrochages, l’ortho et le repérage d’un plan sur le plan de travail, et les valeurs tapées propres à la ligne de commande. Une seule des deux façons d’accrocher fonctionne à la fois.
- **Les valeurs tapées** ont deux interprétations, et Saisie directe choisit celle qui lit ce que vous tapez pour un coin ou une longueur :

| Vous tapez | Saisie directe désactivée (ligne de commande) | Saisie directe activée |
|---|---|---|
| `1200,600` après le premier coin d’un rectangle | le coin opposé en x 1200, y 600 | un rectangle de 1200 de large et 600 de haut, vers le curseur |
| `@1200,600` | les dimensions depuis le premier coin | idem |
| `1200<30` après le premier point d’une ligne | un point à 1200 et 30° depuis l’origine | le point suivant, à 1200 selon 30° depuis le dernier |
| `r300` pour un cercle | non reconnu | un rayon de 300 |
| `1200` | une distance vers le curseur | idem |

`@` et `#` gardent toujours le sens de la ligne de commande, quel que soit l’état de l’interrupteur.

![Saisie directe activée : RECTANGLE avec son premier coin posé et sa taille tapée comme 3 m, 2 m ; la puce montre le bouton enfoncé](shots/commands-direct-input.webp)

## Plans de travail en 3D

Dans la vue 3D, une commande dessine sur un **plan de travail**, et une puce en haut indique lequel : *Plan de travail : Rez-de-chaussée · Auto*.

- **Auto**, comme le plan de construction automatique de Rhino et les faces de SketchUp : sans plan désigné, le premier point d’une commande choisit le plan. Au-dessus d’une face plane du modèle, la puce nomme déjà le plan de la face (*Mur 1, face sud*) ; cliquez, et la ligne, le rectangle ou le cercle est dessiné sur cette face. Dans le vide, c’est le niveau de l’étage actif. Le plan choisi reste actif pour cette commande et les suivantes ; <kbd>Esc</kbd> sans commande en cours revient en mode auto. Maintenez <kbd>Shift</kbd> au premier clic pour conserver le plan utilisé précédemment.
- Le plan d’une face n’est créé qu’une seule fois. Reprendre la même face (par le plan auto, **Choisir une face** dans la puce, **Plan sur face** ou **Esquisser sur une face** de Studio) retrouve le plan déjà posé là au lieu d’en créer un autre.
- **CPLANE** (le mot de Rhino, ou **WP**) désigne le plan, par ses mots-clés : **Face** (cliquez sur une face plane), **3Point** (l’origine, un point sur l’axe x, un point sur le plan), **View** (perpendiculaire à la caméra en 3D ; dans un plan, une coupe ou une élévation, le propre plan de la vue), **Elevation** (le plan sur lequel une élévation est dessinée : Nord, Sud, Est ou Ouest), **Offset** (parallèle au plan sur lequel on dessine actuellement, à une distance donnée), **Monde** (**Top** : le niveau de l’étage ; **Front** et **Right** : passant par l’origine), **Nommé** (un plan de référence du projet, par son nom ou son numéro dans la liste), **Previous**, et **Auto** (<kbd>Enter</kbd>). Un plan nommé reste actif jusqu’au **×** dans la puce. **Regarder le plan** oriente la vue face à lui, **Ouvrir en 2D** l’ouvre comme une vue. Dans un plan ou une coupe, CPLANE ouvre le plan qu’il crée. **UCS** conserve son sens dans les plans.
- Studio → **Plans de travail** propose **Plan de travail (CPLANE)** à côté des autres façons de créer un plan.

![Le plan de travail automatique : le premier point sur la face du mur a pris son plan, et la puce le nomme](shots/commands-work-plane.webp)

### Purger les plans inutilisés

Avant cette version, cliquer sur une face créait un nouveau plan à chaque clic. **Gérer → Purger les plans inutilisés** (également sous Studio → **Plans de travail**) liste les plans de référence sur lesquels rien n’est dessiné, hébergé ou verrouillé, et qu’aucune feuille n’affiche. Cochez ceux à supprimer et cliquez sur **Supprimer les cochés** : une annulation les ramène. Lapin ne le fait jamais automatiquement.

![Purger les plans inutilisés : les plans que rien n’utilise, cochés](shots/commands-purge-planes.webp)

## Hébergé ou libre

Ce qui est dessiné sur un plan de référence se déplace avec lui : déplacez ou faites pivoter le plan (ses Propriétés, le gizmo), et ses lignes ainsi que les solides Studio esquissés dessus suivent. Un plan créé sur la face d’un élément (par le plan de travail automatique, **CPLANE Face**, **Choisir une face** ou **Esquisser sur une face**) est **hébergé** par cette face : déplacez ou pivotez le mur, ou modifiez son épaisseur, et le plan suit sa face, avec tout ce qui s’y trouve, dans la même étape d’annulation. Si la face disparaît (le mur supprimé), le plan reste là où il était et les solides qui y sont posés le signalent.

Propriétés l’affiche sur une ligne, pour une forme dessinée, un solide, un plan et un élément lié à un axe ou un plan : **Hébergé sur** *Brick wall 285, south face* (le plan sur lequel il est dessiné), avec deux boutons.

- **Libérer** (la commande **DISSOCIATE**, ou **LetGo**) : l’élément reste exactement où il est et cesse de suivre. Les formes et solides passent sur un plan libre qui leur est propre (non listé parmi les plans de référence) ; un solide emporte toute son esquisse avec lui, y compris ses trous. Un plan libéré cesse de suivre sa face ; un élément est délié.
- **Héberger sur…** (la commande **REHOST**, ou **HostOn**) : cliquez sur une face plane dans la vue 3D, ou tapez le nom ou le numéro d’un plan de référence. Ce qui repose sur ce plan (à 1 mm près, incliné de moins de 0,1°) est hébergé dessus et le suit désormais. Plus loin, Lapin indique la distance et le laisse tel quel ; tapez d’abord **P** (**Project**) à l’invite pour le projeter sur le plan le long de sa normale.

Chacune de ces opérations forme une seule étape d’annulation, et les formes et solides gardent leur identité (leurs GlobalIds). Les projets enregistrés avant cette version conservent leurs plans tels qu’ils étaient : un plan de face créé alors reste libre jusqu’à ce que vous l’hébergiez.

![Hébergé ou libre : l’esquisse sur la face du mur, Propriétés affichant Hébergé sur avec Libérer et Héberger sur…](shots/commands-hosted.webp)

## Commandes 3D partout

**EXTRUDE**, **REVOLVE**, **SWEEP** et **LOFT** (ainsi que **ExtrudeCrv**, **Revolve**, **Sweep1**, **Loft** de Rhino) posent les mêmes questions quel que soit l’endroit d’où vous les lancez. L’endroit où vous êtes décide de ce qu’elles créent : dans le modèle un solide Studio, dans l’éditeur de pièces un corps de la pièce, avec **NEW**, **J** (Join), **CUT** et **INT** (Intersect) comme mots-clés ([L’éditeur de pièces](studio-parts.md#l-editeur-de-pieces)). Les booléennes font de même : des solides Studio dans le modèle, les corps de la pièce dans l’éditeur de pièces. **SWEEP** suit aussi les arêtes d’un autre élément cliquées en 3D, en le suivant lorsqu’il change ([Créer un solide](studio.md#making-a-solid)).

## Enregistrer comme pièce, et retour

**SAVEPART** (**Bloc** de Rhino) fait de la sélection, modélisée sur place, une seule pièce placée ; **EXPLODEPART** (**ExplodeBlock**) la rend sous forme de solides et d’éléments simples. **EXPLODE** avec uniquement des pièces placées sélectionnées fait de même. Les deux sont décrits dans [Enregistrer comme pièce et Décomposer la pièce](studio-parts.md#enregistrer-comme-piece-et-decomposer-la-piece).
