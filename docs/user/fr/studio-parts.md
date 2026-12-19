---
title: Pièces
order: 87
summary: L’Éditeur de pièces fabrique une pièce à partir d’esquisses et de corps pilotés par des paramètres nommés et des formules ; chaque exemplaire de la pièce suit, et la Bibliothèque conserve les pièces pour les réutiliser.
---

<!-- video studio-parts -->

## Qu’est-ce qu’une pièce

Une **pièce** est un objet Studio qui repose sur une définition : des esquisses, les corps qui en sont issus, les étapes appliquées (congés, coques…) et des **paramètres** qui pilotent le tout. Une pièce se place autant de fois que nécessaire, et chaque exemplaire conserve ses propres valeurs de paramètres. Revit l’appelle une famille et Inventor une pièce avec iPièces ; ici c’est un seul objet, modifié dans l’**Éditeur de pièces**.

**Les familles sont des pièces.** Un projet enregistré avec des familles s’ouvre avec les mêmes objets en tant que pièces, avec les mêmes noms, valeurs et identifiants. **Studio → Pièces…** les gère (la page Familles le décrit).

## Créer une pièce, étape par étape

Une plaque avec une rainure et un trou, dont la longueur de rainure est un paramètre.

1. **Démarrer.** Dans le navigateur du projet, ouvrez **Bibliothèque**, choisissez **Pièces** et cliquez sur **Nouvelle pièce**. L’Éditeur de pièces s’ouvre sur la nouvelle pièce. La pièce commence sous la forme d’une boîte avec les paramètres **W** (largeur), **D** (profondeur) et **H** (hauteur) ; cette boîte est son corps directeur, une référence bleue à partir de laquelle créer des panneaux (voir [Panneaux depuis un corps directeur](#panneaux-depuis-un-corps-directeur)). Rien n’est placé dans votre modèle : la pièce s’édite sur un objet temporaire qui disparaît quand vous terminez.

   ![L’Éditeur de pièces sur une nouvelle pièce : le navigateur à gauche, Paramètres à droite, les outils au-dessus de la vue](shots/parts-editor-empty.webp)

2. **Esquisser.** Cliquez sur **Esquisse** dans la barre, choisissez un plan (et, si vous voulez, la distance de l’esquisse à ce plan) et cliquez sur **+ Esquisse**. La caméra se tourne face au plan. Dessinez avec les outils de Dessin de la barre : un **Rectangle**, et un **Cercle** à l’intérieur.

3. **Nommer une cote.** Choisissez un outil de cotation, sélectionnez le côté inférieur du rectangle, appuyez sur Entrée et tapez `Slot = 400`. La pièce possède désormais un paramètre **Slot** de 400 mm, et la cote y est liée : modifiez le paramètre et l’esquisse suit. Ce nom est la clé utilisée dans les formules.

   ![Une cote saisie comme Slot = 400 dans l’esquisse de la pièce](shots/studio-part-sketch-named.webp)

   ![La même esquisse une fois la cote créée : la pièce a un paramètre Slot](shots/studio-part-sketch-named-done.webp)

4. **Terminer l’esquisse** avec **Esc** (ou **Terminer l’esquisse** sur sa barre). Vous revenez dans l’éditeur.

5. **Extruder.** Cliquez sur **Extrusion**, tapez une profondeur (`50 mm`, ou une formule telle que `=Slot / 8`) et cliquez sur **Ajouter**. Le cercle à l’intérieur du contour devient un **trou** : laissez **Trous issus des contours intérieurs** activé. La plaque constitue maintenant la pièce, supprimez donc la boîte de départ (le corps directeur) avec le **×** sur sa ligne dans le navigateur (une pièce garde au moins un corps).

   ![Le formulaire Extrusion : l’esquisse, Nouveau, la profondeur](shots/parts-editor-extrude.webp)

6. **Couper.** Créez une seconde esquisse sur un autre plan, dessinez un rectangle, puis utilisez **Extrusion** avec **Opération : Couper** : il enlève sa forme au premier corps. **Des deux côtés depuis l’esquisse** coupe des deux côtés du plan de l’esquisse.

   ![Le formulaire Couper, et la découpe dans la pièce](shots/parts-editor-cut.webp)

   ![La pièce avec la découpe réalisée](shots/studio-part-cut.webp)

7. **Formules.** Dans **Paramètres**, cliquez sur **+ Paramètre** et, dans la colonne **Formule** de la nouvelle ligne, tapez `Slot / 2`. Le paramètre est dérivé : sa valeur est recalculée à chaque demande.

   ![Paramètres : Slot, et un paramètre calculé à partir de lui](shots/studio-part-params-formula.webp)

8. **Terminer.** Cliquez sur **Terminer la pièce** (ou Tab, ou Esc). La pièce se trouve dans la Bibliothèque, prête à être placée.

## Formes spéciales

Une pièce ne se limite pas à des boîtes et des extrusions. Une esquisse peut contenir une courbe libre, une extrusion peut s’incliner ou vriller, un balayage peut monter comme une main courante d’escalier, et un corps peut être modelé à la main comme de l’argile. Tout cela continue de suivre les paramètres de la pièce.

### Un contour libre avec Spline

Un plateau de table en haricot, épais de 40 mm, dont l’une des dimensions est un paramètre.

1. Dans l’Éditeur de pièces, cliquez sur **Esquisse**, choisissez le plan et cliquez sur **+ Esquisse**. Dans la barre de l’esquisse, choisissez **Spline** (ou **Dessin → Spline**, ou tapez `SPL`).
2. Cliquez les uns après les autres les points par lesquels la courbe doit passer. La courbe passe en douceur par chaque point. <kbd>U</kbd> reprend le dernier point, <kbd>C</kbd> ferme la courbe en contour (trois points ou plus), <kbd>Enter</kbd> la laisse ouverte.
3. Choisissez l’outil de cotation, sélectionnez deux de ses points et tapez `Span = 730` : la pièce a un paramètre **Span**, et la cote tient. Faites ensuite glisser un point : la courbe suit et la cote reste.

   ![Une spline fermée dans l’esquisse d’une pièce, deux de ses points cotés en Span](shots/parts-shapes-spline.webp)

4. Terminez l’esquisse et appliquez **Extrusion**. Une spline fermée est un contour comme un autre, elle peut donc contenir des trous.

   ![La spline extrudée de 40 mm : un plateau de table](shots/parts-shapes-spline-body.webp)

Les points d’une spline acceptent contraintes et cotes ; la courbe entre eux non. **Ellipse** se trouve dans la même barre : son centre et les extrémités de ses deux demi-axes acceptent les contraintes, et les demi-axes acceptent les cotes.

### Dépouille et torsion

Un poteau carré qui tourne de 90 degrés sur sa hauteur et s’affine légèrement vers le haut.

1. Dessinez le carré dans une esquisse et cliquez sur **Extrusion**.
2. Tapez la profondeur, ouvrez **Plus** et remplissez **Dépouille (°)** et **Torsion (°)**. La dépouille incline les côtés vers l’intérieur de cet angle (un angle négatif les incline vers l’extérieur). La torsion fait tourner la section de cet angle d’ici l’autre extrémité, autour de son milieu. Les deux acceptent une valeur ou une formule telle que `=A`.

   ![Extrusion avec Dépouille et Torsion sous Plus](shots/parts-shapes-twist-form.webp)

3. Cliquez sur **Ajouter**.

   ![Le poteau vrillé](shots/parts-shapes-twist.webp)

### Une main courante hélicoïdale

Un cercle qui monte, avec une main courante ronde le long de lui.

1. Esquissez un cercle sur le plan de dessus pour la trajectoire, et une autre esquisse sur le plan de face avec un petit cercle là où commence la trajectoire (la section de la main courante).
2. Cliquez sur **Balayage**, choisissez le petit cercle comme **Esquisse** et le grand comme **Esquisse de trajectoire**.
3. Sous **Plus**, tapez **Élévation** `=H` (de combien monte la trajectoire) et **Tours** `3`. Un cercle qui monte est une hélice. **Torsion** fait tourner la section le long de la trajectoire et **Taille à la fin** l’agrandit ou la rétrécit vers la fin. **Trajectoire : Points dans l’espace** accepte un chemin donné par des points plutôt que par une esquisse.

   ![Balayage avec Élévation et Tours sous Plus](shots/parts-shapes-spiral-form.webp)

   ![La pièce placée dans le modèle : une main courante hélicoïdale](shots/parts-shapes-spiral.webp)

### Un corps de forme libre

Un coussin qui garde la largeur et la profondeur indiquées par la pièce, bombé au milieu.

1. Cliquez sur **Forme libre**. **Partir de** une **Boîte** (aussi un **Cylindre**, un **Plan** avec une épaisseur, ou **Un solide du modèle**). Les dimensions commencent à `=W`, `=D` et `=H` : le corps suit la largeur, la profondeur et la hauteur de la pièce. Ici la hauteur vaut `=H / 6`.

   ![Le formulaire Forme libre](shots/parts-shapes-free-form.webp)

2. Cliquez sur **Ajouter et modeler**. La cage s’ouvre autour du corps, comme pour un solide SubD (la page Studio présente les outils de la cage). Sélectionnez un point.
3. Dans les champs **X**, **Y** et **Z** de la barre, tapez une longueur ou une formule des paramètres : `=H / 2` dans **Z** soulève le milieu du dessus à la moitié de la hauteur, quelle que soit la taille de la pièce. Le corps lisse suit lâchement sa cage : un point déplacé seul déplace la surface dessous de moins de la moitié, déplacez-le donc bien au-delà de l’endroit voulu pour la surface (ou déplacez plusieurs points ensemble) pour obtenir une forme marquée. Une coordonnée tenue par une formule l’indique et ne bouge pas au glissement. **Symétrie** modèle une moitié et l’autre suit ; **Niveau** indique le degré de lissage du corps ; **Épaisseur** donne un volume à une surface ouverte.

   ![La cage d’un coussin, son point supérieur tenu par =H / 2](shots/parts-shapes-free-cage.webp)

4. Cliquez sur **Terminer**. Changez **Largeur** dans Paramètres, ou la largeur d’un exemplaire placé : toute la forme s’étire, le point tenu reste à sa formule. **Modifier la forme** sous le corps dans le navigateur rouvre la cage.

   ![Le même coussin placé deux fois, l’un d’eux large de 1,6 m](shots/parts-shapes-free-wide.webp)

Le bouton **Faire une pièce** sur la carte d’un solide SubD (page Studio) fait la même chose à partir d’un corps déjà modelé dans le modèle.

## L’Éditeur de pièces

Sélectionnez un solide Studio ou une pièce placée en 3D et faites l’une de ces actions : appuyez sur **Tab**, **double-cliquez** dessus, ou utilisez **Éditeur de pièces** dans **Studio → Pièces** ou dans ses Propriétés. **Nouvelle pièce** et **Ouvrir dans l’éditeur de pièces** dans la Bibliothèque l’ouvrent aussi, sans objet sélectionné.

![Une table dans le modèle, sélectionnée](shots/studio-part-model.webp)

![L’Éditeur de pièces : le navigateur à gauche, les outils et la pièce au-dessus de la vue, Paramètres à droite](shots/studio-part-edit.webp)

- Le **navigateur** prend la place du navigateur du projet à gauche (section suivante).
- **Paramètres** prend la place des propriétés à droite : **Nom | Valeur | Formule**, comme les Types de famille de Revit.
- La **barre** au-dessus de la vue 3D porte le nom de la pièce (renommez-la là), **Afficher le modèle**, **Enregistrer dans la bibliothèque** et **Terminer la pièce**, et en dessous les outils.

Le reste du modèle s’estompe et ne peut être sélectionné, mais vous pouvez vous y accrocher ; **Afficher le modèle** le masque complètement (il est désactivé au départ pour une pièce ouverte depuis la Bibliothèque). Chaque modification constitue une seule étape d’annulation. Pour quitter, cliquez sur **Terminer la pièce**, ou appuyez sur **Tab** ou **Esc**. Tab n’a rien de particulier lorsqu’un champ texte a le focus, qu’une boîte de dialogue est ouverte ou qu’un outil est actif.

### Les outils

| Outil | Ce qu’il fait |
|---|---|
| **Esquisse** | Une esquisse sur un plan de l’origine de la pièce, avec un décalage facultatif (une longueur ou `=formule`). |
| **Extrusion**, **Révolution**, **Balayage**, **Lissage** | Un corps à partir d’une esquisse : sur une profondeur (ou des deux côtés), autour d’un axe selon un angle, le long d’une esquisse de trajectoire, ou à travers plusieurs esquisses. Chacun dispose de **Opération** : **Nouveau**, **Unir** (l’unir au corps précédent ou à celui que vous choisissez), **Couper** (le soustraire) ou **Intersecter** (ne garder que ce qu’il partage avec lui). **Trous issus des contours intérieurs** transforme tout contour fermé à l’intérieur du contour du corps en trou, y compris s’il est tracé plus tard. Un corps peut avoir son propre **Matériau**. |
| **Congé**, **Chanfrein**, **Pousser/Tirer**, **Coque**, **Symétrie**, **Réseau** | Les outils 3D de Studio. Dans l’Éditeur de pièces, ce qu’ils créent est une **étape de la pièce**, si bien que chaque exemplaire de la pièce le possède et suit les paramètres. |
| **Panneau depuis une face**, **Panneau vertical**, **Panneau horizontal**, **Panneau frontal** | Des panneaux créés depuis les faces du corps directeur : voir [Panneaux depuis un corps directeur](#panneaux-depuis-un-corps-directeur). |

Profondeur, angle et décalages acceptent une valeur dans l’unité du projet ou une formule des paramètres.

**Les mêmes commandes que dans le modèle.** EXTRUDE, REVOLVE, SWEEP et LOFT, tapés ou depuis l’onglet Studio, demandent dans l’Éditeur de pièces ce qu’ils demandent dans le modèle, et créent un corps de la pièce. Ouvrez une esquisse de la pièce, dessinez le profil fermé et lancez la commande : choisissez le profil, puis tapez la profondeur (ou choisissez l’axe, la trajectoire, les autres esquisses). L’esquisse est terminée pour vous et le corps ajouté, en une seule étape d’annulation. Sans esquisse ouverte, la commande demande l’une des esquisses de la pièce par son nom (**S1**, **S2**…). Tapez **NEW**, **J** (**Join**), **CUT** ou **INT** (**Intersect**) à n’importe quelle invite pour choisir l’opération ; elle commence sur New. Une révolution peut tourner autour de l’axe **U** ou **V** propre à l’esquisse, un balayage suivre une autre esquisse de la pièce, et un lissage passer par les autres esquisses de la pièce dans l’ordre. Les booléennes font de même sur les corps de la pièce : cliquez sur un corps dans la vue 3D, puis **SUBTRACT**, **UNION** ou **INTERSECT** (ou **BooleanDifference**, **BooleanUnion**, **BooleanIntersection**) le fait couper, unir ou intersecter le corps précédent, comme un solide dans le modèle. Un corps a exactement la même taille quelle que soit la façon dont il a été créé.

![L’Éditeur de pièces : un profil dessiné sur l’esquisse de la pièce, EXTRUDE sur la ligne de commande avec ses mots-clés New/Join/Cut/Intersect](shots/parts-editor-commands.webp)

### Le navigateur

![Le navigateur : origine, corps avec leurs esquisses, étapes](shots/studio-part-tree.webp)

- **Origine** : les trois plans de la pièce, dessus (xy), face (xz) et droite (yz). Survolez l’un d’eux pour le voir en 3D, ou cliquez dessus pour le garder affiché.
- **Corps**, dans l’ordre, chacun avec son esquisse dessous. Les boutons d’un corps le modifient (opération, profondeur, matériau, nom), l’avancent ou le reculent ou le suppriment. Un corps créé uniquement lorsqu’une condition est vraie l’affiche (*créé si HasShelf*) et reste grisé tant qu’elle est fausse. Cliquez sur une esquisse pour y dessiner de nouveau ; à côté figurent son décalage, le renommage et la suppression. Cliquez sur le nom d’un corps, ou sur le corps lui-même dans la vue 3D, pour le sélectionner seul : il s’allume dans la vue et sa ligne est marquée ; cliquez encore dessus pour revenir à toute la pièce. (En plan ou en coupe, la pièce forme un seul dessin : les corps se choisissent en 3D ou dans le navigateur.)
- **Étapes** : ce qu’ont fait les outils 3D. Activez ou désactivez-en une, déplacez-la ou supprimez-la ; ses valeurs s’éditent sur sa ligne.
- **Éléments** : ce que contient la pièce (ci-dessous).

## Paramètres

![Paramètres : groupes, une valeur, un paramètre dérivé avec sa formule](shots/studio-part-params.webp)

Chaque ligne comporte un **Nom** (le libellé et, à côté, la clé utilisée dans les formules), une **Valeur** et une **Formule**.

- **Valeur** est la valeur propre à la pièce, dont part chaque exemplaire. Tapez un nombre (une longueur dans l’unité du projet, ou avec unité : `1600`, `1.6m`).
- **Formule** rend le paramètre **dérivé** : tapez une formule des autres paramètres (`W / 2`) et la valeur est recalculée à chaque demande, jamais stockée. Videz la formule pour la retirer.
- `Slot = 400` tapé dans une cote d’esquisse crée le paramètre et y lie la cote, comme dans les étapes ci-dessus.
- Le menu **⋯** d’une ligne ouvre le reste : **Exemplaire** (chaque objet peut avoir sa propre valeur) ou type (la valeur de la pièce pour tous), **Publiées** (affiché dans les Propriétés de l’objet dans le modèle), **Mesuré comme** (ci-dessous), la clé, le libellé, la description, le groupe, le minimum et le maximum, le genre et l’unité, **Monter**, **Descendre** et **Supprimer**. Le moteur refuse de **Supprimer** tant qu’une formule ou une cote utilise encore le paramètre, et indique où.
- **+ Paramètre** en ajoute un du type à côté : longueur, nombre, angle, oui/non, texte ou nombre entier. La **classe IFC** au-dessus des lignes indique ce qu’est la pièce en IFC ; la modifier s’applique aussi aux objets déjà placés.

**Les valeurs d’un seul objet** ne s’éditent pas ici : sélectionnez l’objet dans le modèle et réglez-les dans Propriétés (section suivante). Lorsque l’objet en cours d’édition possède une valeur propre, sa ligne affiche *ici* et la valeur, avec un × pour qu’il suive de nouveau la pièce.

### Tailles

Une **taille** est un jeu nommé de valeurs (les types de famille de Revit, les lignes d’iPièce d’Inventor). Au-dessus des lignes, **Taille** choisit ce que la colonne Valeur affiche et édite : **Par défaut** (les valeurs propres de la pièce) ou une taille, dont la colonne édite alors les valeurs. **+** ajoute une taille, à partir des valeurs actuelles, et le crayon et la corbeille la renomment et la suppriment. Le bouton tableau affiche les valeurs de toutes les tailles côte à côte, pour les éditer là. Un objet placé choisit sa taille avec le sélecteur **Taille** dans ses Propriétés (et dans la barre pendant la pose) ; il prend les valeurs de la taille, et ses propres valeurs prévalent sur celles de la taille.

## Tester (Flex)

**Flex** (le commutateur en haut de Paramètres) permet d’essayer des valeurs sans modifier la pièce. Tant qu’il est actif, modifier une valeur demande seulement un **aperçu** au moteur : la pièce avec ces valeurs est dessinée en **fantôme** en tirets par-dessus la pièce en 3D, avec son **volume** sous le tableau. Une valeur qui ne donne pas une pièce (une profondeur non positive, une formule en échec) affiche la raison du moteur au lieu d’un fantôme.

**Conserver** fait des valeurs testées les nouvelles valeurs par défaut de la pièce, en une seule étape d’annulation. **Remettre** les oublie ; désactiver Flex fait de même.

![Flex : Largeur passée à 2 m, le fantôme dessiné en tirets par-dessus la table, le volume sous le tableau](shots/studio-part-flex.webp)


## Dans le modèle : les paramètres publiés

De retour dans le modèle, les Propriétés d’une pièce placée n’affichent **que ses paramètres publiés**. Un paramètre d’exemplaire est un champ modifiable pour cet objet (un champ vide prend la valeur de la pièce) ; un paramètre de type est en lecture seule, avec un badge *type* ; un paramètre dérivé est en lecture seule avec un badge *formule* et sa formule au survol. **Éditeur de pièces (Tab)**, dans la section **Pièce** en haut des Propriétés, ouvre l’éditeur où le reste se règle. Avec plusieurs objets d’une pièce sélectionnés, une valeur est appliquée à tous. Si la pièce a des tailles, un sélecteur **Taille** permet d’en choisir une pour l’objet.

## Les valeurs d’une pièce dans les nomenclatures, filtres et le devis

Les **paramètres publiés** d’une pièce placée, y compris les dérivés, sont des champs de l’élément, nommés par leurs clés : une colonne **L** d’une nomenclature liste la longueur de chaque pièce placée, **N** son nombre dérivé de poteaux, une colonne de formule `= L * N` les calcule, une règle de filtre *L est supérieur à 10* retient les plus longues, et une étiquette ou un texte dynamique écrit `{L}` (dans l’unité du projet). Ils sont calculés à chaque demande depuis la pièce et les valeurs propres de l’objet, de sorte qu’une nomenclature suit aussitôt une valeur modifiée ; rien n’est stocké sur l’élément. Dans le sélecteur de champs, ils figurent parmi **Ses paramètres**, dans le jeu `Lapin_PartParameters` (`Lapin_PartParameters.L` désigne l’un d’eux lorsqu’un autre champ porte le même nom). Un paramètre non publié n’est pas un champ.

Un paramètre marqué **Mesuré comme** dans le menu de sa ligne est aussi une **quantité** de la pièce placée, dans le jeu propre à Lapin `Lapin_PartQuantities` (`Lapin_PartQuantities.L` dans une nomenclature, le groupe des quantités dans le sélecteur de champs). Les articles du devis sur la pièce (**Chantier → Associer des articles…**, la pièce est un type comme un autre) le lisent en premier : une pièce de clôture dont le paramètre **L** est marqué Longueur, chiffrée par un article au mètre, coûte 20 m pour une clôture de L = 20 m, et non son volume ; un nombre entier **N** marqué Nombre, chiffré à la pièce, donne N pièces par exemplaire placé. Un article selon une mesure que la pièce n’a pas marquée lit le corps de la pièce comme avant (son volume, sa surface). L’export IFC écrit les paramètres marqués dans le jeu de quantités `Lapin_PartQuantities` de l’élément, à côté de ses quantités de base.


## Les pièces de la Bibliothèque

L’onglet **Bibliothèque** du navigateur (anciennement Catalogue) liste les pièces sous la pastille **Pièces**, chacune sous forme de carte avec une petite image de la pièce.

![Les pièces de la Bibliothèque : les pièces du projet sous forme de cartes](shots/parts-library.webp)

- **Nouvelle pièce** en crée une et l’ouvre dans l’Éditeur de pièces.
- Sur une carte : **Placer** (ou un clic sur la carte) la met en main pour la poser, **Ouvrir dans l’éditeur de pièces** l’édite, **Dupliquer** en fait une copie à modifier, et **Enregistrer dans la bibliothèque** la conserve sur cet ordinateur sous forme de fichier `.lapinpart`.
- Sous **Depuis les bibliothèques**, les pièces conservées (et celles des dossiers d’agence et des extensions) ont la même image et un bouton **Placer** : la pièce est ajoutée au projet et mise en main aussitôt.

Une pièce que personne n’a placée s’édite sur un **objet temporaire**, qui disparaît à la fermeture de l’éditeur ; la pièce reste.

## Fil, type de pièce et fiche de débit

Les corps d’une pièce sont ses **panneaux** lorsque vous fabriquez du mobilier : les côtés, le fond, le dessus et le dos d’un caisson. Chaque panneau possède un **fil** et un **type de pièce**, et la fiche de débit les compte.

- **Fil du bois** : le sens dans lequel court le fil du bois sur le panneau. **Le long du côté le plus long** est ce que porte chaque panneau tant que vous ne réglez rien d’autre. **Vertical** monte sur un panneau dressé et va d’avant en arrière sur un panneau couché (une tablette, un dessus) ; **Horizontal** court en travers sur un panneau dressé et en travers du meuble sur un panneau couché ; une **Direction dessinée** est un triplet de nombres dans les axes propres de la pièce (x, y, z), projeté sur la face de chaque panneau.
- **Type de pièce** : un mot désignant ce qu’est le panneau (Côté de caisson, Tablette, Dos, Porte, Façade de tiroir…). Lapin en suggère quelques-uns ; tout mot de votre choix est conservé.

Réglez-les pour un panneau dans l’Éditeur de pièces : le formulaire du corps comporte **Fil du bois** et **Type de pièce**, si bien que chaque exemplaire placé de la pièce les possède. Réglez-les pour une pièce placée (ou tout solide Studio) dans sa section **Panneau** des Propriétés : son fil s’applique alors à tous ses panneaux et prévaut sur celui de la pièce. La section liste aussi ses panneaux tels que Lapin les mesure, longueur dans le sens du fil × largeur × épaisseur. Un panneau dont le fil est défini affiche en 3D la texture de son matériau orientée selon ce fil ; un panneau sans fil défini est dessiné comme avant.

![La section Panneau d’un caisson de meuble : son fil vertical, son type de pièce, ses cinq panneaux mesurés](shots/woodworking-board.webp)

### Tourner le fil : orienter le fil d’un panneau d’un clic

**Studio → Pièces → Tourner le fil** (aussi **Intérieur → Panneaux → Tourner le fil**, ou tapez **GRAIN** sur la ligne de commande) tourne le fil d’un panneau de 90° en un clic :

1. Lancez l’outil et passez sur un panneau dans la vue 3D. Sa face s’allume avec une flèche le long de son fil actuel, et près du curseur ce qu’en fera un clic (*Côté gauche : Côté le plus long → Horizontal*).
2. Cliquez. Le fil tourne d’un quart de tour : **Vertical** devient **Horizontal** et inversement ; **Le long du côté le plus long** devient la direction perpendiculaire ; une direction tracée tourne à angle droit sur la face du panneau. La texture en 3D suit aussitôt, et la fiche de débit mesure la nouvelle longueur et la nouvelle largeur du panneau à son prochain affichage.
3. Cliquez sur d’autres panneaux, ou de nouveau sur le même. Chaque clic est une seule étape d’annulation. **Esc** quitte l’outil.

Sur une pièce placée comportant plusieurs panneaux (un caisson, un ensemble), seul le panneau cliqué tourne : les autres gardent leur fil. Pour tourner de nombreux panneaux d’un coup, sélectionnez-les d’abord et cliquez sur l’un d’eux, ou sélectionnez-les et tapez **GRAIN** : chaque panneau de chaque pièce sélectionnée tourne. Choisir un fil dans la section **Panneau** le règle de nouveau pour toute la pièce et remplace les rotations faites panneau par panneau.

![Tourner le fil au-dessus du côté d’un caisson : sa flèche de fil et ce qu’un clic en fait](shots/rotate-grain-hover.webp)

![La section Panneau après un clic : le côté gauche long de 560, son fil en travers](shots/rotate-grain-board.webp)

**Studio → Pièces → Fiche de débit** (et **Intérieur → Fiche de débit**) crée une nomenclature de chaque panneau des pièces placées, et des solides Studio qui sont du mobilier ou portent un fil ou un type de pièce propres : son assemblage (le groupe dans lequel il se trouve), pièce, panneau, type de pièce, matériau, longueur dans le sens du fil, largeur et épaisseur en millimètres, fil et quantité. Des panneaux identiques forment une seule ligne avec leur nombre, comme dans une fiche de débit de menuiserie. Les cotes sont mesurées sur chaque panneau tel qu’il est construit, si bien qu’un panneau plus épais ou entaillé par une découpe affiche sa taille réelle. Exportez-la en CSV ou XLSX comme toute nomenclature.

![La fiche de débit : deux caissons, l’un avec des panneaux plus épais, leurs panneaux regroupés](shots/woodworking-part-list.webp)

Pour envoyer les panneaux à une machine CNC, exportez-les en STEP par propriété : voir [STEP par propriété](import-export.md#step-by-property).

## Panneaux depuis un corps directeur

Il est plus rapide de construire du mobilier autour d’un volume que panneau par panneau. Un **corps directeur** est ce volume : une référence autour de laquelle la pièce est bâtie, jamais un corps de la pièce elle-même. Il n’a ni matériau, ni volume, ni quantités, ni IFC, ni place dans la fiche de débit ; il est dessiné en contour bleu (bleu aussi quand sa pièce est sélectionnée), avec un **triangle sur sa face avant pointant vers le haut** afin que vous voyiez toujours quel côté est l’avant (le −Y de la pièce) et où est le haut. La boîte d’une nouvelle pièce est son corps directeur ; pour transformer n’importe quel corps en corps directeur, ou pour refaire de la boîte un solide, changez son **Opération** en **Corps directeur (référence)** ou remettez-la sur **Nouveau**.

![Un nouveau caisson dans l’Éditeur de pièces : sa boîte directrice en bleu, le triangle sur sa face avant](shots/studio-panels-driving.webp)

Ses faces donnent naissance aux **panneaux**. Les outils de panneaux se trouvent à la fin des outils de l’Éditeur de pièces (et dans **Studio → Pièces → Panneaux**) :

| Outil | Ce que vous cliquez, puis ce que vous réglez |
|---|---|
| **Panneau depuis une face** | N’importe quelle face du corps directeur. Le panneau est prévisualisé en contour en tirets dessus ; faites glisser ou tapez son **épaisseur** : positif rentre à l’intérieur, négatif dépasse à l’extérieur de la face. **Centré** sur la pastille le centre sur la face. |
| **Panneau vertical** | La face gauche ou droite du corps directeur. Le plan s’en éloigne vers l’intérieur pendant que vous glissez ; tapez le **décalage** (`300`) et appuyez sur Entrée : une séparation s’y place. |
| **Panneau horizontal** | Sa face inférieure ou supérieure : une tablette, le décalage vers le haut ou vers le bas depuis celle-ci. |
| **Panneau frontal** | Sa face avant ou arrière : un dos ou une façade en retrait. |

Vous cliquez à travers le contour bleu : Lapin trouve la face du corps directeur sous le curseur, même derrière des panneaux déjà créés. Les panneaux verticaux, horizontaux et frontaux font 18 mm d’épaisseur, ou l’épaisseur du paramètre **T** (ou **Thickness**) de la pièce lorsqu’elle en a un.

Un panneau **s’arrête aux panneaux créés avant lui** qu’il rencontre : créez d’abord les côtés, puis le fond et le dessus s’insèrent entre eux, et le dos entre les quatre. C’est l’assemblage d’angle, un assemblage à plat où le panneau antérieur reste filant.

![Un caisson habillé avec côtés, fond, dessus, dos en retrait de 10 mm et une séparation](shots/studio-panels-carcass.webp)

Modifiez un panneau avec le crayon sur sa ligne dans le navigateur :

- **Épaisseur**, et comment il se **Place** : à l’intérieur de la face, centré dessus ou à l’extérieur (une porte).
- **Décalage** : de combien il se tient en retrait depuis sa face (`10 mm` pour un dos rentré ; négatif sort vers l’extérieur).
- **S'arrête contre** : les panneaux sur lesquels il vient buter. Pour inverser un assemblage, décochez le côté ici et cochez ce panneau dans le formulaire du côté. Quel que soit l’angle, l’extrémité s’appuie sur la face de l’autre panneau sur toute l’épaisseur, et le panneau filant ferme l’angle, même sur un angle incliné ou rentrant (concave).
- **D’onglet avec** : les panneaux qu’il rencontre en onglet : les deux sont coupés sur le plan bissecteur entre eux, à n’importe quel angle et avec des épaisseurs différentes. Cocher cette option règle l’onglet sur les deux panneaux à la fois (en une seule étape d’annulation) et supprime leur assemblage à plat.
- **Chants en retrait** : gauche, droit, avant, arrière, bas, haut, chacun une longueur ou `=formule` (une tablette en retrait de `20 mm` par rapport à l’avant).
- **Actif** : désactivé, le panneau est omis de la pièce, de ses listes et de l’IFC ; **Créé quand** accepte une formule des paramètres (`HasShelf`), de sorte qu’une même pièce peut faire un caisson ou un bloc-tiroirs.
- **Fil le long du** : le bord du panneau le long duquel court son fil (son bord gauche, droit, avant, arrière, bas ou haut). Il reste sur ce bord quand les dimensions de la pièce changent, la texture bois le suit, et la fiche de débit mesure la longueur du panneau le long de ce bord. Dans la colonne **Fil du bois** de la fiche de débit, le panneau indique *Selon son bord bas* (ou le bord choisi). Vide : le fil tel que réglé sur n’importe quel panneau (Tourner le fil, la section **Panneau**).
- **Matériau** et le nom. Le type de pièce se règle comme sur n’importe quel panneau.

**Fil du panneau** (avec les outils de panneaux) choisit le bord du fil en 3D : passez sur un panneau d’une pièce placée, une épaisse flèche ambre sur un contour sombre longe le bord le plus proche du curseur, dessinée par-dessus tout pour rester lisible sur n’importe quelle couleur de panneau ; cliquez pour orienter le fil le long de ce bord. Chaque clic est une seule étape d’annulation ; **Esc** quitte l’outil.

![Le formulaire d’un panneau : son épaisseur, son décalage, les panneaux où il s’arrête et ses bords en retrait](shots/studio-panels-form.webp)

Chaque nombre peut être une formule, et chaque panneau est recalculé depuis le corps directeur, de sorte que modifier **W**, **D** ou **H** (ou les valeurs d’un exemplaire placé) déplace chaque panneau avec lui. Si la face dont provenait un panneau a disparu (le contour directeur a perdu un côté), le reste de la pièce est tout de même construit et le panneau est signalé dans les problèmes de la pièce : choisissez une autre face pour lui ou supprimez-le. Un corps directeur dont dépendent des panneaux ne peut pas être supprimé ; désactivez ou supprimez d’abord ses panneaux. Les panneaux sont de vrais panneaux : ils ont un matériau, un export IFC, des quantités, un fil, et figurent dans la fiche de débit.

## Contraindre la pièce : les esquisses propres d’une pièce


Une pièce dont les corps sont écrits par sommets (`[W, D]`, `[W - L, L]`…) peut être convertie en une pièce dotée d’**esquisses propres**. Dans le navigateur, cliquez sur **Contraindre la pièce** sous Corps. Le contour de chaque corps devient une esquisse sur son plan, chaque sommet étant tenu par des cotes horizontales et verticales qui portent les mêmes formules, afin que la pièce garde exactement la forme et le volume qu’elle avait. Le navigateur liste alors ces esquisses, avec le degré de liberté de chacune, et le bouton disparaît. C’est une seule étape d’annulation.

![Le navigateur après Contraindre la pièce : les esquisses de la pièce, chacune entièrement contrainte](shots/studio-part-constrained.webp)


## Modifier l’esquisse d’une pièce

L’esquisse d’une pièce s’ouvre sur le **même canevas d’esquisse que toute autre esquisse de Lapin** :

- la caméra 3D se place bien en face du plan de l’esquisse, et revient quand vous quittez ;
- le reste de la pièce reste estompé, et l’esquisse est dessinée sur son plan : ses formes colorées selon leur degré de liberté (bleues si libres, sombres si entièrement tenues, rouges en cas de conflit), ses glyphes de contraintes et ses cotes ;
- la barre en bas nomme l’esquisse, indique combien de **degrés de liberté** il lui reste, et contient les outils de Dessin, les outils de contraintes, **Terminer l’esquisse** et **Annuler** ;
- l’esquisse appartient à la **pièce**, si bien que chaque exemplaire suit lorsque vous terminez. Elle est affichée avec les valeurs **par défaut** de la pièce : lorsque cet objet a ses propres valeurs, une note indique *Édition de la pièce : les valeurs affichées sont celles par défaut*.

![L’esquisse d’une pièce sur le canevas d’esquisse : la caméra face à son plan, les formes, les glyphes et la barre](shots/studio-part-sketch.webp)

- **Dessiner et modifier** avec les commandes de Dessin : **Ligne**, **Polyligne**, **Spline**, **Rectangle**, **Cercle**, **Arc**, **Ellipse**, **Décaler**, **Ajuster**, **Prolonger**, **Raccord**, **Chanfrein**, **Effacer**, ainsi que Déplacer, Copier, Pivoter, Symétrie. Un point posé sur un point existant reste **coïncident** avec lui (maintenez Ctrl pour le poser libre). L’esquisse d’une pièce accepte lignes, polylignes, splines, cercles, arcs et ellipses : une hachure, un texte ou une ligne de construction est refusé au moment de terminer.
- **Contraintes** : les mêmes outils que dans l’esquisse d’un plan. Double-cliquez sur une cote pour changer sa valeur, ou tapez `=` suivi d’une formule des paramètres (`=W - 2*L`), ou `Nom = valeur` pour créer un paramètre. Voir [Contraintes d’esquisse](sketch-constraints.md).
- **Ouvrir en 2D** affiche la même esquisse à plat ; **Revenir en 3D** y retourne.

![Une ligne tracée avec Ligne de Dessin sur l’esquisse de la pièce](shots/studio-part-sketch-line.webp)

**Terminer l’esquisse** (ou **Esc** sans commande active) écrit l’esquisse dans la pièce en **une seule étape d’annulation** : chaque exemplaire de la pièce suit, et les formes déjà présentes conservent leur identité. Si l’esquisse ne peut pas être conservée (elle ne se résout pas, un corps perd son contour), Lapin indique pourquoi et l’esquisse reste ouverte. **Annuler** abandonne ce qui a été dessiné.

## Éléments contenus dans une pièce

Une pièce peut contenir des **éléments natifs** : murs, dalles, mobilier, équipements fluides et tout autre élément posé sur un niveau. Fabriquez un banc, mettez le mur derrière lui dans la pièce, et chaque exemplaire de la pièce possède son propre mur.

1. Placez un exemplaire de la pièce et dessinez ou posez les éléments à côté, sur le même niveau.
2. Sélectionnez la pièce placée avec les éléments et choisissez **Studio → Ajouter à la pièce**. Sans pièce placée et d’autres éléments sélectionnés, un avis précise quoi sélectionner.
3. Les éléments appartiennent maintenant à la pièce : chaque autre exemplaire de la pièce reçoit sa propre copie, orientée comme la pièce.

![Un banc avec un mur derrière lui, le second exemplaire tourné et plus large](shots/part-members-3d.webp)

**Édition.** Ouvrez l’Éditeur de pièces (**Tab**) et les éléments peuvent y être sélectionnés et modifiés, avec n’importe quelle commande : changez l’épaisseur du mur, déplacez-le, donnez-lui un type. La modification est réécrite dans la pièce et atteint chaque pièce placée. Hors de l’éditeur, un clic sur un élément d’une pièce sélectionne la pièce ; ses Propriétés indiquent quelle pièce le contient, avec **Éditeur de pièces**.

**Éléments dans le navigateur.** Le navigateur comporte une section **Éléments** listant chaque élément avec sa classe. **Sélectionner** le sélectionne, et **Libérer** le détache : il reste dans cet exemplaire comme élément ordinaire et disparaît des autres exemplaires.

**Pilotages.** Un attribut d’un élément peut suivre une formule des paramètres de la pièce : choisissez l’attribut (`length` ou `height` d’un mur, par exemple), tapez la formule (`W`, `H / 2`) et cliquez sur **Jeu** ; la corbeille l’arrête. Avec `length = W`, le mur est aussi long que le banc est large, dans chaque exemplaire, quelle que soit sa largeur. Une valeur pilotée suit sa formule.

![Le navigateur : le mur sous Éléments, sa longueur pilotée par W](shots/part-members-tree.webp)

**Ce qui suit la pièce.** Déplacer, tourner, refléter, copier et supprimer un exemplaire de la pièce entraîne ses éléments. Une pièce composée uniquement d’éléments n’a besoin d’aucun corps propre.

**En IFC.** Les éléments sont écrits dans leur propre classe (un IfcWall reste un IfcWall). Chacun fait partie de la pièce placée par une relation d’agrégation (`IfcRelAggregates`), et une pièce composée uniquement d’éléments est écrite comme un `IfcElementAssembly`. Les quantités sont comptées une seule fois, sur les éléments, et non une deuxième fois sur la pièce.

**Limites.** Les jonctions avec des murs extérieurs à la pièce ne sont pas conservées lors de la reconstruction de la pièce. Un élément issu d’un fichier, un solide Studio, une ouverture d’un mur (choisissez son mur, qui l’amène avec lui) ou une pièce placée ne peuvent pas être ajoutés.

## Enregistrer comme pièce et Décomposer la pièce

Vous n’avez pas besoin de commencer dans l’Éditeur de pièces. Modélisez sur place, avec des solides, des esquisses et des éléments, puis **enregistrez ce que vous avez fait comme pièce** : un support dessiné comme une plaque, un montant et un trou devient une seule pièce placée que vous pouvez poser de nouveau, modifier par ses paramètres et inscrire dans les nomenclatures.

1. Sélectionnez ce qui compose la pièce : des solides Studio (avec les booléennes dynamiques qui les découpent), des tracés fermés et des éléments natifs.
2. Appuyez sur **Studio → Pièces → Enregistrer comme pièce**, choisissez **Enregistrer comme pièce…** dans le menu contextuel, ou tapez **SAVEPART** (**Bloc** de Rhino).
3. Lapin demande l’**origine** de la pièce : cliquez sur un point, ou appuyez sur <kbd>Entrée</kbd> pour le coin le plus bas de la sélection, au niveau de son étage. Les axes de la pièce sont ceux du modèle.
4. La boîte de dialogue **Enregistrer comme pièce** demande le **nom** et la **classe IFC** (celle du premier solide), et liste tout ce qui est sélectionné avec ce que cela devient. **Garder les originaux** les laisse où ils sont et place la pièce par-dessus. Appuyez sur **Enregistrer comme pièce**.

![La boîte de dialogue Enregistrer comme pièce : le nom Support, sa classe, et une plaque, un montant, une découpe et un trou listés avec ce que chacun devient](shots/save-as-part-dialog.webp)

Une pièce placée se tient là où se trouvait la sélection, et elle est sélectionnée. L’ensemble est **une seule étape d’annulation**.

![Le support comme pièce placée : un seul objet dans le modèle, sélectionné](shots/save-as-part-3d.webp)

**Ce qui devient quoi.**

- Un **solide Studio** devient un **corps** de la pièce. Une extrusion ou une révolution garde sa recette : son esquisse est copiée dans la pièce avec ses contraintes, avec sa profondeur ou son angle et ses étapes (congés, coques) ; un parallélépipède et un cylindre deviennent l’esquisse extrudée qu’ils sont. Lapin ne garde une recette que si la pièce obtient le volume du solide, à 1 mm³ près. Une **booléenne dynamique** devient l’**union**, la **découpe** ou l’**intersection** du corps sur lequel elle agissait.
- Un **tracé fermé** avec le rôle **Trou** devient un corps qui découpe. Tout autre tracé fermé devient un corps poussé de 0,5 m.
- Un **élément natif** (un mur, une dalle, un meuble) devient un **membre** de la pièce, comme avec Ajouter à la pièce ; une porte ou une fenêtre vient avec son mur. Les cotes et les textes sont laissés de côté.
- Tout autre solide (un maillage, un SubD, un balayage, un lissage, une sphère, un solide esquissé sur un plan incliné) est conservé comme **corps fixe** de ses triangles : il garde sa forme, mais aucun paramètre ne le pilote. Lapin les nomme une fois l’opération terminée.

**GlobalIds.** La pièce placée prend **le GlobalId du premier solide** (celui que les autres découpent ou unissent), de sorte qu’elle reste le même objet pour les nomenclatures et l’IFC. Les membres gardent le leur. Les autres solides disparaissent, comme les formes fusionnées par Ajouter. Avec **Garder les originaux**, la pièce en reçoit un nouveau.

**Refusé, avec le nom de l’élément.** Une pièce placée (ouvrez-la plutôt dans l’Éditeur de pièces), un élément sur un autre étage que les autres, une booléenne avec quelque chose de non sélectionné, un tracé ouvert, une porte sans son mur : Lapin dit lequel et ne change rien.

**Pièce depuis une esquisse** et **Ajouter à la pièce** restent, par habitude et pour les scripts : dans le ruban, ils se trouvent sous la flèche de **Enregistrer comme pièce**, et **Pièce depuis une esquisse** est toujours dans l’onglet Dessin.

### Décomposer la pièce

**Studio → Pièces → Décomposer la pièce** (ou **EXPLODEPART**, **ExplodeBlock** de Rhino, ou <kbd>EXPLODE</kbd> avec uniquement des pièces placées sélectionnées) rend la pièce sous forme d’éléments simples : ses corps deviennent des **solides Studio** avec leurs esquisses sur des plans de référence là où la pièce en avait, et ses membres deviennent des éléments ordinaires. La pièce elle-même reste dans le projet (**Studio → Pièces…**), prête à être placée de nouveau. C’est **une seule étape d’annulation**.

![La pièce décomposée : la plaque, le montant, la découpe et le trou sont de nouveau des solides, chacun sélectionné](shots/save-as-part-exploded.webp)

## Modélisation sculpturale et sortie CNC

L’**Éditeur de pièces** comprend un groupe d’outils **Sculptural et CNC** pour les pièces ornementales et prêtes pour la CNC :

- **Tresse** : génère des cordes torsadées à plusieurs brins, des tresses plates ou des tissages tubulaires de panier le long de toute courbe 3D ou esquisse, avec pas, amplitude, profil et sens (S/Z) pilotés par formule.
- **Sculpter** : balaie un profil de fraise en V, à bout sphérique, de fraise droite ou de gouge avec une profondeur variable (entrée et sortie progressives) pour sculpter des cannelures et des ornements, avec en option des dégagements d’angle 2,5D de type dogbone/T-bone CNC sur les esquisses extrudées.
- **Bas-relief** : transforme toute carte de hauteur PNG (8 ou 16 bits) en bas-relief plan ou cylindrique étanche, avec fondu des bords et lissage. Lorsqu’une extension de carte de profondeur est installée (`@lapin/sdk` `addDepthProvider`), un bouton **Generate depth map** transforme localement une photographie en carte de hauteur.
- **Déformer** (`Bend`, `Twist`, `Taper`) et **Flow** (`Flow along curve`) : déforment ou enroulent tout corps sculptural le long d’une courbe tout en préservant l’étanchéité.
- **Calque** : trace des contours fermés à partir d’un PNG de référence directement en une esquisse de pièce modifiable.
- **CNC** : vérifie les contre-dépouilles verticales (`-Z`) à 3 axes, les angles intérieurs serrés, les parois minces et les chutes de matière ; exporte du **STL** binaire, du **3MF** (millimètres, Z vers le haut, origine G54) et des **cartes de hauteur PNG 16 bits** ; découpe les pièces trop grandes en **dalles à la taille du plateau avec trous de goujons d’alignement** ; ou **tranche** un solide en couches de feuilles 2,5D sous forme de **DXF** imbriqué.

## Aller plus loin

La page Studio explique comment modeler des solides, et la page Familles comment fonctionnent le gestionnaire de pièces, la pose et Créer une pièce depuis une esquisse. Les esquisses d’une pièce sont maintenues par des **contraintes** et des cotes : voir [Contraintes d’esquisse](sketch-constraints.md).
