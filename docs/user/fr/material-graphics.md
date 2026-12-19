---
title: Graphisme des matériaux
order: 91
summary: Réglez comment chaque matériau est hachuré, rempli et détouré en coupe, en plan et en élévation, en taille réelle et selon l’échelle ; choisissez, modifiez et partagez des standards de matériaux ; jeux graphiques par style de vue ; motifs de hachures que vous dessinez vous-même.
---

Un dessin ne vaut que par la façon dont ses matériaux s’affichent. Chaque matériau indique comment il est dessiné, et un **standard de matériaux** le dit pour tous les matériaux qui n’indiquent rien : les hachures de la brique, le mouchetis du béton, les boucles de l’isolant. Vous pouvez tout régler à la main, choisir un standard, ou faire les deux.

## Les trois sortes de vues

Chaque matériau possède trois fois son graphisme, dans **Gérer → Matériaux → Graphisme 2D** :

- **Coupe (section)** : ce que montrent une coupe et les couches coupées d’un mur ou d’un plancher partout ailleurs.
- **Coupe (plan)** : la même chose en plan. Il part de celui de la coupe et ne modifie que les champs que vous réglez.
- **Élévation** : les faces qu’une élévation ou une coupe voit au-delà du plan de coupe.

![Le graphisme d’un matériau : les trois sortes de vues, l’aperçu et la hachure](shots/material-graphics-hatch.webp)

Ce que vous laissez non défini provient du standard du matériau, puis de son nom, comme auparavant. Un champ que vous réglez affiche un libellé en gras et une flèche pour le ramener à la valeur par défaut ; la valeur par défaut apparaît en texte gris dans le champ.

![Un type de mur coupé en section : brique hachurée à 0,35 mm, un second motif dessous](shots/material-graphics-section.webp)

## Hachure

- **Motif**, **Échelle** et **Angle**. **Aligner** : *Avec l’élément* (en plan, la hachure tourne avec chaque mur : un mur à 30° a ses lignes à 45° orientées à 75°, ses assises le long du mur, et les hachures des couches se prolongent d’une couche à l’autre), *Fixé à la vue* (la hachure garde son angle sur la feuille quel que soit celui du mur, et se prolonge d’un élément à l’autre) ou *Chaque couche* (elle part de chaque bande, le long de son bord le plus long). Avec *Chaque couche*, **Commencer sur** choisit d’où elle part en travers de la couche : le **Bord le plus long** de la bande (comme avant), la **Face extérieure** (le côté vers la première couche de l’élément : l’extérieur d’un mur, le dessus d’un plancher ou d’une toiture) ou la **Face intérieure**. Le motif s’étend alors depuis cette face dans la couche, de sorte qu’un motif de bloc en taille réelle dont l’assise a la hauteur de l’épaisseur de la couche la remplit exactement, une assise par couche, en plan comme en coupe. Une couche sans autre couche à côté d’elle dans la vue (un mur à une seule couche) commence sur son bord le plus long. L’**Angle** la fait tourner davantage. Un projet créé depuis novembre 2026 s’aligne avec l’élément sauf indication contraire d’un matériau ; un projet enregistré avant garde ses hachures fixées à la vue, telles qu’il les dessinait, jusqu’à ce que vous régliez un matériau sur *Avec l’élément*. Les dalles, poteaux et tout ce qui figure en coupe n’ont pas d’axe dans la vue et dessinent *Avec l’élément* comme *Fixé à la vue* ; la hachure d’un mur courbe suit sa corde.
- **Isolant** (le motif BATT) est le symbole de la laine minérale en matelas : une chaîne de gouttes, l’une avec sa tête arrondie contre une face de la couche, la suivante contre l’autre face. Les têtes sur chaque face se touchent, et les deux côtés droits de chaque goutte traversent la couche jusqu’à une pointe vive là où se rencontrent deux têtes de l’autre face, formant un zigzag de paires parallèles. Les têtes font 0,4 de la largeur de la couche, et la largeur de boucle est ajustée pour qu’un nombre entier de boucles remplisse la couche d’un bout à l’autre, sans demi-boucle aux extrémités. Seules des boucles entières sont dessinées. Là où les couches de même isolant et de même épaisseur de deux murs se rejoignent à un angle (à onglet ou bout à bout, d’un léger coude jusqu’à un angle aigu de 45°), le matelas tourne autour en continu : la chaîne de chaque mur court jusqu’à l’angle rentrant, et les boucles pivotent autour, leurs pointes autour de l’angle rentrant et leurs têtes contre les faces extérieures, les côtés de chaque boucle parallèles à ceux de ses voisines. À angle droit, cela donne une boucle en diagonale dont la tête remplit l’angle extérieur. Là où une couche est coupée par une ouverture, se termine librement, rencontre un autre mur en T, ou rencontre une couche d’une autre épaisseur ou un angle plus aigu, sa chaîne s’arrête sur une boucle entière aussi près de l’extrémité qu’il en tient une. En plan, il suit l’axe propre de chaque mur, sous n’importe quel angle et le long d’un mur courbe (les têtes suivent l’arc), entre les faces de la couche quelle que soit la coupe de ses extrémités. La première tête repose contre la face gauche de la couche, vue depuis le départ du mur (sur une bande isolée, sa face supérieure, ou sa face gauche lorsqu’elle monte sur la page) ; un **angle** de hachure de 180 la place sur l’autre face (à un angle, le virage détermine contre quelle face reposent les têtes), et l’**échelle** de hachure élargit les boucles (jusqu’à 1,15) ou les resserre (jusqu’à 0,5). En IFC, il est écrit comme la hachure de lignes la plus proche, nommée BATT, que Lapin relit ensuite.
- **Autres isolants** : d’autres motifs peuvent être choisis dans la liste des hachures (aucun n’est attribué par le nom d’un matériau ; la laine minérale reste BATT, le PSE, l’XPS et le PIR restent RIGID) : FOAMBOARD (une grille de cercles), REFLECTIVE (des rangées de zigzags), BLANKET (un treillis serré de losanges), FIBERGLASS (des rangées d’écailles), BLOWNIN (un nid d’abeilles), RIGIDFOAM (des carrés arrondis avec de petits losanges aux coins), ACOUSTIC (des rangées imbriquées d’ovales pointus), RIGIDFIBER (des bandes de lignes se croisant à faible angle) et COTTONFIBER (un treillis de lentilles allongées). Leur échelle règle leur taille, comme pour toute hachure. Les cercles de FOAMBOARD et les carrés et losanges de RIGIDFOAM sont dessinés entiers ou pas du tout là où une couche se termine, jamais coupés en deux.
- **Couleur** : automatique reprend la couleur de la catégorie.
- **Épaisseur, mm** : la largeur des traits de hachure sur papier, issue de la série ISO (0,13, 0,18, 0,25, 0,35, 0,5, 0,7, 1,0) ou toute valeur de 0,05 à 5. Elle l’emporte sur **Plume**.
- **Type de ligne** : continu, tireté, pointillé ou l’un des vôtres ; **par défaut** retire le type de ligne propre au matériau.
- **Opacité** et **Demi-teinte** : la hachure en ton plus léger, en arrière-plan.

![Chaque couche, commencée sur la face extérieure](shots/material-graphics-layer-face.webp)

![Un mur en blocs en coupe : une assise de blocs en travers de la couche, depuis sa face extérieure](shots/material-graphics-layer-face-section.webp)

![L’arrière-plan : remplissage et second motif](shots/material-graphics-background.webp)

## Arrière-plan, contour et séparateurs

- **Remplissage** : *aucun*, la *couleur du matériau* ou une couleur à vous, avec son **opacité**. Un remplissage sans hachure donne un aplat uni.
- **Second motif** : une hachure sous la première, avec son propre réglage d’échelle, d’angle, de couleur et d’épaisseur, comme les motifs d’arrière-plan et de premier plan de Revit.
- **Contour de coupe** et **Lignes de séparation** : la couleur, l’épaisseur et le type de ligne du trait autour d’un élément coupé, et du trait entre deux couches. Là où deux matériaux se touchent et fixent tous deux une épaisseur, la plus forte l’emporte.

![Le contour de coupe et les lignes de séparation](shots/material-graphics-lines.webp)

L’**aperçu** en haut dessine le matériau entre deux voisins unis (**Bande**) ou en bande entre couches (**Couche**), à l’échelle que vous choisissez, avec le même moteur de dessin qu’une vue.

![L’aperçu, au 1:50](shots/material-graphics-preview.webp)

## Plusieurs matériaux, et copie

Cochez les cases à côté de plusieurs matériaux et **Les modifications s’appliquent à tous**, en une seule étape d’annulation. **Copier le graphisme depuis…** applique le graphisme propre d’un autre matériau (section, plan et élévation) au matériau ou à ceux cochés.

![Deux matériaux cochés : une modification s’applique aux deux](shots/material-multi.webp)

![Copier le graphisme depuis un autre matériau](shots/material-copy-graphics.webp)

Le même éditeur s’ouvre à côté de l’échantillon de hachure d’une couche dans **Types de murs** et **Types de dalles**, afin que vous puissiez modifier un matériau là où vous le choisissez.

![L’éditeur de graphisme à côté de l’échantillon d’une couche](shots/layer-swatch-graphics.webp)

## Motifs en taille réelle et motifs de dessin

Un motif est en millimètres **papier** (*Dessin* : le même espacement à toutes les échelles, comme pour une hachure de coupe) ou en millimètres **réels** (*Taille réelle* : une assise de brique mesure 63 mm de haut au 1:20, au 1:50 et au 1:100, donc elle devient plus fine quand l’échelle rapetisse). **Unités** dans le graphisme du matériau choisit ; *propre au motif* suit le motif. En taille réelle, **Échelle** 1 est la taille réelle de l’objet, 2 est deux fois plus grand.

Ainsi, une hachure qui doit garder sa proportion par rapport au dessin quand l’échelle de la vue change (réglée au 1:50, le même motif sur l’objet au 1:100 et au 1:10) est un motif en **Taille réelle** ; un motif de **Dessin** conserve plutôt son aspect sur papier, avec le même espacement en millimètres à toute échelle. Une hachure que vous dessinez vous-même (**Dessin → Hachure**) comporte les mêmes **Unités** dans ses propriétés : en choisir une autre la garde telle qu’elle apparaît à l’échelle de sa vue (l’échelle 1 en unités de dessin au 1:50 devient 50 en taille réelle), et à partir de là elle suit l’échelle selon votre choix.

Lapin inclut des motifs en taille réelle : brique de parement en trois formats (240 × 63, 240 × 71 et 215 × 65), blocs, carreaux de 300 et 600 mm, lames, pierre, tuiles de couverture et couverture métallique à joint debout. Les façades et revêtements de sol d’un nouveau projet les prennent d’après le nom des matériaux ; un projet créé auparavant garde les hachures de dessin qu’il avait.

**Espacement min. des hachures** (**Paramètres de la vue**, **Gérer → Styles de vue**) empêche une hachure en taille réelle de noircir le dessin : les lignes plus rapprochées que cette valeur sur papier (0,7 mm par défaut) ne sont pas dessinées, et la zone s’affiche avec un contour et un remplissage uni. 0 dessine toutes les lignes.

### Origine des hachures

Un motif en taille réelle commence ses assises à la base de l’élément, de sorte que les briques d’un mur se poursuivent dans le mur voisin. Pour les faire démarrer ailleurs, sélectionnez l’élément : **Origine des hachures** dans le panneau des propriétés (son onglet **2D / Vue**) prend deux longueurs, le long de l’élément et vers le haut depuis sa base, et **automatique** correspond à la base.

![La ligne Origine des hachures dans le panneau des propriétés](shots/hatch-origin-panel.webp)

En plan, en élévation ou en coupe, un élément sélectionné affiche également une **poignée d’origine des hachures** : faites-la glisser là où une assise doit commencer.

L’origine déplace aussi la hachure de coupe en plan : le long de l’axe d’un mur lorsque sa hachure suit l’élément, et, lorsque la hachure est *Fixée à la vue*, à partir du point que montre la poignée (le long de l’axe et à sa gauche pour un mur ou une poutre, vers la droite et vers le haut depuis le coin le plus bas à gauche pour un poteau ou une dalle), afin qu’un motif personnalisé s’aligne sur l’élément plutôt que sur l’origine du dessin. En coupe, et pour une dalle ou un poteau en plan, il en va de même pour une hachure *Avec l’élément*, qui est posée depuis la vue à cet endroit : chaque couche de l’élément bouge avec l’origine, vos propres motifs aussi. Une hachure sur *Chaque couche* se déplace le long de la couche depuis l’origine et reste sur son propre bord ou sa propre face en travers. Sans origine, la hachure est dessinée comme auparavant.

Une pièce en possède une aussi, pour la hachure en plan de son revêtement de sol : vers la droite et vers le haut depuis le coin le plus bas à gauche de son contour, avec **Au coin** pour démarrer le carrelage à son angle (voir [Pièces](rooms.md#room-finishes)).

![La poignée d’origine des hachures sur un mur sélectionné](shots/hatch-origin-grip.webp)

## Par échelle

Un dessin au 1:200 ne doit pas ressembler à un dessin au 1:20. **Par échelle** en bas du graphisme contient des paliers ; chacun est une plage (*de 1:*, *à 1:*) et les champs qu’il modifie. Le premier palier qui couvre l’échelle de la vue l’emporte et ne modifie que les champs qu’il définit. **Simplifier aux petites échelles** ajoute deux paliers (remplissage gris uni à partir du 1:100, plein à partir du 1:200) à modifier. L’œil sur un palier affiche l’aperçu à son échelle. Pour distinguer les traits du noyau et ceux du parement d’un même type de mur, quels que soient leurs matériaux, chaque couche d’un type possède ses propres **Plumes par échelle** dans [Types de murs](walls.md#wall-types).

![Paliers par échelle](shots/material-graphics-steps.webp)

### Coupe à petite échelle

Pour toute une vue, **Coupe aux petites échelles** dans **Paramètres de la vue** (et pour chaque style dans **Styles de vue**) choisit comment se dessinent les éléments coupés à partir d’une échelle (**à partir de 1:**, 1:200 par défaut) :

- **Comme le matériau** : rien ne change.
- **Plein** : chaque élément est une zone unique d’une seule couleur.
- **Contour seul** : ni hachure, ni remplissage, seulement le contour de l’élément.
- **Noyau seul** : la couche porteuse remplie, les autres couches vides, tous les traits conservés.

![Les paramètres de la vue : espacement min. des hachures, coupe à petite échelle et jeu graphique des matériaux](shots/view-material-graphics.webp)

![La même chose dans Styles de vue](shots/view-styles-material-graphics.webp)

## Standards de matériaux

Un standard est une liste de règles, chacune associant des noms de matériaux (dans plusieurs langues, ou une catégorie) et leur attribuant un graphisme. **Gérer → Standards de matériaux…** (également **Matériaux → Standards de matériaux…**) les liste. La description d’un standard affiche sa première ligne ; **Plus d’infos** déplie le reste. Ouvert depuis **Matériaux** ou depuis **Standards de dessin → Matériaux**, le dialogue comporte **Retour à Matériaux** (sur le matériau où vous étiez) ou **Retour à Standards de dessin** à côté de son titre, et comme Matériaux il peut être redimensionné par son coin inférieur droit.

![Les standards : celui propre à Lapin et quatre normes](shots/material-standards.webp)

- **Intégrés :** *Lapin* (1.2, l’aspect par défaut, qui lit aussi les noms italiens et évite que l’asphalte et les appuis en élastomère nommés en italien, espagnol, français, allemand, portugais ou polonais ne soient dessinés comme une membrane ou comme du béton ; 1.0 est ce que gardent les projets créés avant le 18.11.2026), *ISO 128-50*, *DIN 1356*, *România (SR ISO 128-50)* et *BS 8888 / BS 1192*. Les normes sont établies par Lapin d’après leurs principes généraux et marquées **Indicatif** : vérifiez-les par rapport à la norme que vos plans doivent suivre. Aucun standard n’est jamais choisi pour vous selon votre langue ou votre pays.
- **Choisir à la création d’un projet :** **Norme de matériaux** sur l’écran d’accueil, et dans **Préférences → Langue et nouveaux projets → Nouveaux projets** pour tout nouveau projet. Un projet créé auparavant continue de dessiner comme avant.

![Choisir le standard sur l’écran d’accueil](shots/material-standard-start.webp)

![Dans Préférences](shots/preferences-material-standard.webp)

- **Appliquer…** montre un aperçu : pour chaque matériau, l’aspect en coupe, en plan et en élévation avant et après. Sans **Écraser les graphismes réglés à la main**, un matériau doté de son propre graphisme le conserve et le standard ne renseigne que les matériaux qui n’en ont pas. **Afficher seulement ce qui change** masque le reste. Une seule étape d’annulation annule le tout.

![Appliquer un standard, avec son aperçu](shots/material-standard-apply.webp)

- **Dupliquer** un standard intégré pour le modifier (les standards intégrés sont en lecture seule). L’éditeur liste les règles (la première qui correspond l’emporte ; glisser, monter ou descendre, dupliquer, supprimer), chacune avec ses noms par langue, un filtre de catégorie et le graphisme qu’elle attribue, avec les mêmes champs qu’un matériau. Un standard emporte aussi ses propres motifs **.pat**.

![Les règles d’un standard](shots/material-standard-editor.webp)

- **Enregistrer le graphisme du projet comme standard…** fabrique un standard à partir de ce que vous avez réglé à la main sur les matériaux du projet.

![Enregistrer le graphisme du projet comme standard](shots/material-standard-from-project.webp)

- **Exporter** et **Importer…** transfèrent un standard sous forme de fichier ; le fichier **.lapinstandards** l’emporte avec les autres standards de l’agence.
- **Depuis la boutique** : recherchez dans le catalogue par pays et par norme ; **Aperçu** dessine sa planche de référence, **Installer** le conserve sur cet ordinateur, **Mettre à jour** prend une version plus récente (le projet ne change pas tant que vous ne l’utilisez pas), **L’utiliser** l’importe dans le projet et ouvre l’aperçu. **Publier sur la boutique…** dans l’éditeur d’un standard enregistre les fichiers et ouvre la page d’auteur.

![L’onglet Boutique](shots/material-standard-store.webp)

## Jeux graphiques par style de vue

Un **jeu graphique de matériaux** définit comment les matériaux se dessinent dans les vues qui l’utilisent, par-dessus ce que les matériaux disent eux-mêmes : béton gris plein dans une vue de structure, finitions sans hachure, isolant en demi-teinte. **Gérer → Jeux graphiques des matériaux** les liste. *Structure* et *MEP* sont intégrés ; créez les vôtres avec **Nouveau jeu**, **Importer…**, **Renommer**, dupliquer, exporter ou supprimer.

![Les jeux graphiques des matériaux](shots/material-graphics-sets.webp)

Chaque entrée cible un matériau, une expression de nom ou une catégorie et attribue un graphisme pour les trois sortes de vues ; l’entrée la plus particulière l’emporte. Un style de vue désigne son jeu (**Graphismes des matériaux** dans **Styles de vue**), et une vue peut en désigner un autre ou *aucun* (**Paramètres de la vue**). Les styles Structure et MEP des nouveaux projets utilisent *Structure* et *MEP*.

## Sous-catégories et filtres dans Visibilité / Graphismes

Dans **Visibilité / Graphismes**, dépliez une catégorie (un mur) pour voir ses **sous-catégories** : noyau, finitions, isolants, membranes et autres couches. Chacune dispose de **Couleur de ligne**, **Épaisseur de ligne**, **Remplissage**, **Hachure de coupe** et **Demi-teinte**, afin qu’une vue puisse dessiner les finitions sans hachure ou l’isolant plus léger.

![Les sous-catégories d’un mur avec leur graphisme](shots/vg-subcategory-graphics.webp)

Dans l’onglet **Filtres**, un filtre définit aussi **Hachure de coupe**, **Remplissage de coupe**, **Couleur de hachure**, **Demi-teinte de hachure**, **Ligne de coupe** et, pour les élévations, **Hachure de surface** et **Remplissage de surface**. Le premier filtre de la liste qui prend un élément fixe chaque champ.

![Un filtre qui modifie hachure et remplissage](shots/vg-filter-hatch.webp)

Le plus fort l’emporte : celui propre à l’élément, les filtres de la vue, la sous-catégorie, le jeu graphique de la vue, la coupe à petite échelle, la couche du type de mur ou de dalle (ses [plumes par échelle](walls.md#wall-types)), le palier du matériau, le matériau, puis le standard.

Pour modifier la hachure d’un seul élément dans une seule vue (l’échelle de hachure d’une semelle filante, les hachures d’une élévation supprimées), sélectionnez-le et utilisez **Graphismes dans cette vue…** (clic droit, ou Propriétés → **Graphismes dans la vue**) : c’est le niveau le plus prioritaire de tous. Voir [Graphisme dans cette vue](views.md#graphics-in-this-view).

## Motifs de hachures

**Gérer → Motifs de hachures** liste les motifs intégrés, ceux de **Ce projet** et **Mes motifs**. En plus d’**Importer .pat** et **Exporter .pat**, **Nouveau motif** en crée un à partir de ses nombres : une famille de lignes est un **Angle**, une **Origine** (x, y), un **Delta** (x, y : le décalage de la ligne suivante) et des **Tirets** (**+ Tiret**, **+ Espace**, **+ Point**) ; **Ajouter une famille** en croise une autre. L’aperçu et l’espacement réel s’affichent à mesure que vous tapez, et **Unités** et **Échelle** indiquent comment il est posé. **Créer le motif** l’enregistre ; renommer un motif le met à jour dans chaque matériau, standard, jeu et filtre qui le nomme. Un motif utilisé n’est pas supprimé sans confirmation.

![Un motif créé à partir de ses nombres](shots/hatch-patterns-family.webp)

Cliquez sur le nom d’un motif pour l’ouvrir. Les motifs propres à **Ce projet** sont modifiés sur place : changez l’angle, l’origine, les deltas et tirets, le nom, la description ou les unités, puis **Enregistrer**. Ceux intégrés sont fixes (leurs champs sont grisés) ; pour en modifier un, servez-vous-en comme point de départ du vôtre :

- **Dupliquer** (n’importe quel motif avec des lignes ou une tuile, intégré ou à vous) ouvre un nouveau motif qui démarre comme copie du premier, nommé *NAME-COPY* ; modifiez-le, puis **Créer le motif**. Rien n’est enregistré avant cela.
- **Nouveau motif → Partir de** fait la même chose depuis la liste : choisissez le motif de départ, ou *Vide* pour une ligne à 45°.

![Un nouveau motif créé à partir d’un motif intégré](shots/hatch-patterns-start-from.webp)

**Supprimer** (dans l’éditeur, ou la corbeille à côté d’un motif du projet dans la liste) retire un motif du projet, après confirmation. Un motif utilisé indique dans combien d’endroits il est cité : supprimé malgré tout, matériaux, standards et jeux perdent cette hachure, et les hachures dessinées prennent les lignes à 45° (*LINES45*) ; les éléments eux-mêmes restent tels quels, et **Annuler** rétablit le tout en une seule étape. Les motifs intégrés ne peuvent pas être supprimés.

### Enregistrer comme motif de hachure

Dessinez le motif avec des lignes, polylignes, arcs et cercles dans n’importe quelle vue (un appareillage de briques, un joint de carrelage), sélectionnez-les et choisissez **Dessin → Remplissage → Enregistrer comme motif de hachure** (ou tapez **SAVEHATCH**). Cliquez sur deux coins pour la cellule (ou <kbd>Enter</kbd> pour l’emprise du dessin), puis nommez-le et choisissez les unités **Dessin** ou **Taille réelle**.

![Enregistrer des lignes dessinées comme motif](shots/save-hatch.webp)

Les droites et points qui se répètent le long de la cellule deviennent des familles de lignes exactes, qu’un fichier **.pat** destiné à un autre logiciel emporte. Les arcs et cercles créent un motif à tuile, que Lapin dessine, que DXF exporte en lignes et IFC comme la hachure la plus proche.

![Le motif est dans le projet](shots/save-hatch-result.webp)

**Ouvrir dans l’éditeur** l’affiche, avec ses familles.

![Le motif enregistré dans la liste](shots/hatch-patterns-saved.webp)

Voir aussi [Matériaux, textures et hachures](materials.md), [Vues et coupes](views.md) et [Dessin](drafting.md).
