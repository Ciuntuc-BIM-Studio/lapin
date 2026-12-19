---
title: Volumes de découpe
order: 88
summary: Un volume de découpe est un corps négatif qui perce, rainure ou entaille les autres pièces de son assemblage, comme une porte découpe son mur. Une tablette réglable insérée dans un caisson perce ses propres trous de taquets, qui suivent les dimensions du caisson.
---

## Ce qu’est un volume de découpe

Un **volume de découpe** (cutter) est un corps qui enlève de la matière. Il découpe les autres pièces de **son assemblage**, c’est-à-dire le groupe dans lequel il se trouve (une occurrence de composant est aussi un groupe). Il ne découpe que les pièces qu’il atteint et jamais rien en dehors de son groupe. Une porte découpe son ouverture dans son mur de la même manière.

- Une pièce paramétrique peut contenir des **volumes de découpe** : rangées de trous de taquets, rainure pour un panneau arrière, entaille, perçage pour un boîtier de charnière.
- Un solide Studio entier ou une pièce placée peut être transformé en volume de découpe depuis ses Propriétés.
- La découpe est recalculée dès que quelque chose change. Déplacez le meuble, modifiez sa hauteur ou l’épaisseur de ses panneaux, ou supprimez le volume de découpe, et les panneaux suivent. Les panneaux gardent leur identité (leurs GlobalIds).
- Un volume de découpe est dessiné comme un **fantôme** : ses arêtes orange, sans faces, visibles à travers les panneaux qu’il découpe dans toutes les qualités d’affichage. **Vue → Volumes de découpe** masque les fantômes en 3D et les réaffiche ; masqués, ils continuent de découper et rien n’est supprimé. Il n’est compté ni dans les quantités, ni dans les conflits, ni dans le poids du modèle, et il n’est pas exporté comme élément.

## Les pièces de menuiserie de Lapin

La Bibliothèque contient trois pièces et un kit prêts à l’emploi. Leurs dimensions sont indicatives (le système 32 mm : perçages de 5 mm de diamètre et 12 mm de profondeur, à 37 mm des chants avant et arrière, espacés de 32 mm). Adaptez-les aux vôtres.

| Pièce | Ce qu’elle est |
|---|---|
| **Cabinet carcass** | Deux joues, un fond et un dessus entre elles, un dos encastré entre les joues. Largeur, profondeur, hauteur, épaisseur de panneau et épaisseur de dos sont paramétriques. |
| **Shelf pin holes** | Un volume de découpe : deux rangées de trous montant sur la face interne de chaque joue du caisson dans lequel il est inséré, de la hauteur du premier trou jusqu’au dernier trou sous le dessus, selon l’entraxe des perçages. |
| **Adjustable shelf** | Une tablette sur quatre taquets entre les joues, avec ses trous de taquets : les rangées complètes au pas de 32 mm, ou seulement ses quatre propres trous. |
| **Cabinet with adjustable shelf** | Un kit : le caisson, posé avec une tablette réglable déjà insérée. |

Les trous de taquets et la tablette réglable **suivent le caisson** : leur largeur, profondeur, hauteur et épaisseur de panneau sont celles du caisson, si bien que les trous restent toujours dans les joues, quelle que soit la taille du meuble.

## Un caisson avec tablette réglable, étape par étape

1. Ouvrez l’onglet **Bibliothèque** du navigateur de projet, choisissez **Depuis les bibliothèques**, et tapez `shelf` dans le champ de recherche (ou choisissez la source **Lapin**).

   ![Les pièces de caisson de Lapin dans la Bibliothèque](shots/cutter-library.webp)

2. Appuyez sur le bouton punaise (**Placer**) sur **Cabinet with adjustable shelf**. Lapin ajoute le caisson et la tablette au projet et place le caisson au bout du curseur. **R** le fait pivoter d’un quart de tour et **M** le met en miroir.
3. Cliquez sur le plan (ou sur le sol en 3D) là où va le coin avant gauche du caisson. Le caisson est placé avec sa tablette insérée, en une seule étape. Appuyez une fois sur **Ctrl+Z** pour retirer les deux.
4. Observez-le en 3D. Les trous de taquets montent sur l’intérieur des deux joues, et la tablette repose sur le trou le plus proche de sa hauteur. Les trous sont percés uniquement dans les joues, jamais dans le fond, le dessus ni le dos.

   ![Le caisson avec sa tablette réglable : les trous de taquets percés dans les deux joues](shots/cutter-cabinet.webp)

   De près, chaque trou est découpé dans la joue, entouré du fantôme orange du volume de découpe :

   ![Les trous dans la joue droite, vus de près](shots/cutter-holes.webp)

   ![Les trous dans la joue gauche, vus de près](shots/cutter-holes-left.webp)

5. Sélectionnez le caisson et modifiez sa **Hauteur** (H) ou son **Épaisseur de panneau** (T) dans Propriétés. Les rangées de trous s’allongent ou se raccourcissent avec la hauteur et suivent les faces intérieures des joues. La tablette devient plus étroite lorsque les joues s’épaississent.

   ![Le même caisson plus haut, avec des panneaux plus épais : les trous ont suivi](shots/cutter-cabinet-taller.webp)

6. Sélectionnez la tablette (double-cliquez sur le caisson pour ouvrir son groupe, puis cliquez sur la tablette). Ses Propriétés proposent **Hauteur de tablette**. Sur rangées complètes, la tablette saute au trou le plus proche, par pas de 32 mm. Désactivez **Rangées complètes (système 32 mm)** pour ne percer que les quatre trous situés sous la tablette.

   ![Les Propriétés de la tablette : sa section Volume de découpe, ce qu’elle découpe et ce qu’elle suit](shots/cutter-properties.webp)

## Insérer une tablette ou des trous de taquets dans un caisson

Un insert est une pièce dotée d’un volume de découpe, ou une pièce qui suit un caisson. Il entre dans un caisson de la même façon qu’une porte entre dans un mur :

1. Dans la Bibliothèque, appuyez sur **Placer** sur **Adjustable shelf** (ou **Shelf pin holes**).
2. Cliquez **à l’intérieur** du contour du caisson sur le plan. La tablette prend l’emplacement, l’orientation et les dimensions du caisson, rejoint son groupe et perce ses trous. Un clic en dehors de tout caisson la place isolément, et Lapin vous en informe.

Ajoutez autant de tablettes que vous voulez : chacune perce ses propres trous. Pour déplacer une tablette déjà posée vers un autre caisson, utilisez **Insérer dans** dans ses Propriétés.

## La section Volume de découpe dans Propriétés

Chaque solide Studio et chaque pièce placée possède une section **Volume de découpe** :

- **Transformer en volume de découpe** / **Découpe son assemblage** : l’objet entier devient un volume de découpe, ou cesse d’en être un. Une pièce dont les corps sont des volumes de découpe indique *Les volumes de découpe de sa pièce découpent son assemblage*.
- **Assemblage** : le groupe dans lequel il découpe, et le nombre de pièces que contient le groupe.
- **Découpe** : ce qu’il découpe actuellement. **Découpé par** : sur une pièce découpée, ses volumes de découpe, chacun avec un bouton pour le sélectionner.
- **Uniquement** : les pièces de l’assemblage qu’il est autorisé à découper. Si rien n’est coché, il découpe tout ce qu’il atteint.
- **Corps nommés** : un mot que les corps qu’il découpe doivent contenir dans leur nom, le nom de leur pièce, le nom de leur matériau ou leur classe. Les trous de taquets de Lapin ne découpent que les corps nommés *side*.
- **Suit** : les valeurs qu’un insert reprend de son caisson.
- **Insérer dans** : les caissons dans lesquels cet insert peut entrer.

## Vos propres volumes de découpe

Dans l’**éditeur de pièces**, n’importe quel corps peut être un volume de découpe. Choisissez **Opération : Volume de découpe (découpe l’assemblage)** lorsque vous l’extrudez, le faites tourner par révolution, le balayez ou le lissez. Le navigateur le marque *Volume de découpe*, et le volume propre de la pièce ne le compte pas. Les étapes fonctionnent dessus comme sur n’importe quel corps. Les trous de taquets de Lapin sont un simple cercle extrudé comme volume de découpe, puis répété en réseau le long de la joue, de l’autre côté et pour la rangée arrière.

Pour qu’un insert suive son caisson, ouvrez le menu **⋯** d’un paramètre et activez **Suit l’assemblage**. Donnez au paramètre la même clé que le paramètre du caisson (W, D, H, T). Lorsque la pièce placée se trouve dans un groupe, elle reprend cette valeur de la première pièce placée du groupe qui ne suit rien elle-même. Une valeur saisie directement sur la pièce placée garde toujours la priorité.

Les solides Studio ordinaires fonctionnent également. Dessinez un cylindre, groupez-le avec les panneaux qu’il doit percer, et cochez **Transformer en volume de découpe**.

## En IFC

Chaque pièce découpée par un volume de découpe est exportée entière. Chaque découpe devient un **IfcOpeningElement** qui évide la pièce (IfcRelVoidsElement), comme un mur est évidé par l’ouverture de sa porte. Son GlobalId reste identique à chaque export. Le volume de découpe lui-même n’est pas exporté. Une tablette avec trous de taquets n’est exportée que sous forme de sa planche.

## Limites

- Seuls les solides Studio et les pièces placées sont découpés : les murs, les dalles et les meubles d’Intérieur ne le sont pas.
- Les groupes ne s’imbriquent pas : un insert rejoint donc le groupe du caisson au lieu de conserver un groupe propre.
- Déplacer le caisson seul, à l’intérieur de son groupe, laisse les tablettes là où elles étaient. Déplacez tout le groupe.
- Le fantôme d’une pièce qui possède son propre corps (les trous de la tablette) ne peut pas encore être masqué isolément : Vue → Volumes de découpe masque les fantômes de tous les volumes de découpe à la fois.
