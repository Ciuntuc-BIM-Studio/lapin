---
title: Faux plafonds
order: 41
summary: Suspendez un faux plafond dans une pièce, choisissez une ossature à dalles ou un placo continu, placez des luminaires et des diffuseurs d’air dans ses alvéoles, et comptez-les.
---

Un faux plafond est suspendu sous la dalle supérieure, à une hauteur que vous définissez. Il est dessiné selon un contour ou dans une pièce, et son **type** définit sa constitution : des dalles posées sur une ossature apparente, ou une plaque de plâtre continue. Des panneaux lumineux et des diffuseurs d’air prennent place dans les alvéoles du quadrillage, et les quantités les dénombrent.

## Dessiner un plafond

Les outils se trouvent dans **Intérieur → Plafond** :

- **Plafond** (<kbd>CG</kbd>) dessine un plafond selon un contour : cliquez ses sommets, puis de nouveau le premier, ou appuyez sur <kbd>Enter</kbd>.
- **Plafond dans une pièce** remplit la pièce sur laquelle vous cliquez, en suivant son contour entre les faces des murs tel qu’il est actuellement : une ligne de séparation de pièces le délimite comme un mur, si bien qu’un plafond cliqué dans l’une des deux pièces séparées par une ligne ne couvre que cette pièce. Une pièce doit exister à cet endroit ([Pièces](rooms.md)) ; s’il n’y en a pas, Lapin le signale.

Tant que l’un ou l’autre outil est actif, le panneau des propriétés affiche **Nouvel élément** avec le type de plafond à poser, à choisir avant le clic. Le plafond est placé sur le niveau actif et suspendu selon les réglages de son type : par défaut juste sous la dalle supérieure (à la **Profondeur du plénum** de son type au-dessous d’elle), ou à 2700 mm au-dessus du niveau s’il n’y a pas de dalle au-dessus. Sélectionnez le plafond : ses propriétés affichent son **Type de plafond** et sa **Hauteur** par rapport au niveau ; tous deux se modifient ici, et les poignées aux sommets permettent de redessiner le contour.

**Mesuré depuis.** Un plafond placé dans une pièce peut être mesuré depuis le sol fini de la pièce plutôt que depuis le niveau : **le sol fini de la pièce** dans ses propriétés. Sa hauteur est alors comptée au-dessus du sol de la pièce, comme la **Hauteur** des murs de finition d’une pièce, si bien qu’avec une pièce relevée par son **Décalage de base**, les deux se réfèrent au même sol.

Une pièce peut prendre son faux plafond comme plafond (sa hauteur sous plafond fini, son volume, la finition de ses murs jusqu’au plafond) : réglez le paramètre **Plafond** de la pièce sur **le faux plafond** ([Pièces](rooms.md#a-rooms-properties)).


**Déplacer ou pivoter le quadrillage.** Par défaut, le quadrillage démarre à une demi-alvéole du centre du contour, afin que les dalles recoupées sur les bords soient symétriques. Pour le caler ailleurs sans toucher au contour, sélectionnez le plafond : en plan, une poignée se trouve à l’origine du quadrillage (un angle de ses alvéoles) et une autre à une alvéole le long du quadrillage. Faites glisser la première pour déplacer le quadrillage avec elle ; faites glisser la seconde autour de la première pour le faire pivoter autour d’elle. Ses propriétés contiennent les mêmes réglages en valeurs numériques : **Origine X du quadrillage**, **Origine Y du quadrillage** et **Rotation du quadrillage** (en degrés, en plus de la rotation du type) ; **Centrer le quadrillage** remet l’origine à sa position par défaut et **Quadrillage orienté comme le type** supprime sa rotation propre. Chaque modification forme une seule étape d’annulation, et les panneaux lumineux et diffuseurs d’air restent dans leurs alvéoles.

![Le quadrillage d’un plafond déplacé par la poignée de son origine, son contour restant inchangé](shots/ceiling-grid-origin.webp)

Une fois dessiné, un plafond ne suit plus rien : si vous déplacez un mur, déplacez aussi les sommets du plafond.

## Types de plafonds

**Intérieur → Types de plafonds** (ou **Types de plafonds…** dans les propriétés d’un plafond) liste à gauche les types du projet, avec le nombre de plafonds qui utilisent chacun d’eux. Choisissez-en un pour le modifier, ou partez de **Nouveau plafond à dalles** ou **Nouveau plafond en plaque de plâtre**. **Enregistrer le type** met à jour tous les plafonds de ce type à la fois ; **Placer avec celui-ci** en fait le type actif pour les outils de pose. Un projet reçoit son premier type, un plafond à dalles, lorsque vous dessinez le premier plafond.

![La boîte de dialogue Types de plafonds : dalle, ossature et suspentes d’un plafond à dalles](shots/ceilings-types.webp)

Le **Système** détermine le mode de construction :

- **Dalles sur ossature apparente.** Le type par défaut, **Grid ceiling 600×600** : des dalles posées dans une ossature de profilés en T.
  - **Largeur de dalle** et **Longueur de dalle** (600 × 600), **Épaisseur** (15 mm), **Matériau** et **Couleur** de la dalle.
  - **Ossature** : la **Largeur de face** (24 mm) et la **Hauteur** (38 mm) des profilés en T, une **Rotation (°)** de l’ensemble du quadrillage, le **Matériau de l’ossature** et la **Couleur de l’ossature**. Les profilés en T courent dans les deux sens sur chaque ligne d’alvéole, avec une cornière de rive sur tout le pourtour du plafond.
  - **Suspentes jusqu’à la structure**, selon l’**Entraxe des suspentes** (1200 mm) : des tiges reliant les profilés jusqu’au haut de l’étage.
- **Plaque de plâtre continue.** Le type par défaut, **Plasterboard ceiling**, est une plaque unique suivant le contour du plafond, de 12,5 mm d’épaisseur, sans ossature ni suspentes. Sa largeur et sa longueur modulaires continuent néanmoins à définir les alvéoles utilisées par les équipements.
  - Son **Épaisseur** monte jusqu’à 1000 mm (elle s’arrêtait auparavant à 100 mm), de sorte qu’une plaque épaisse ou un isolant épais tienne dans un seul plafond.
  - **Couches** lui donne une composition multicouche au lieu d’une plaque unique : par exemple un isolant au-dessus de la plaque. Les couches sont listées de haut en bas, la dernière étant la sous-face du plafond, chacune avec son **Matériau**, son **Épaisseur**, **Noyau** (la couche porteuse du plafond, la plaque par défaut) et sa **Catégorie** ; **Couche** en ajoute une au-dessus, les flèches déplacent une couche et la corbeille la supprime. Le **Total** correspond à l’épaisseur du plafond, jusqu’à 1000 mm. Chaque couche forme son propre volume en 3D, est coupée et hachurée selon son matériau en coupe, et mesurée séparément (surface et volume) dans les nomenclatures et les quantités ; l’IFC exporte le jeu de couches du type et son usage par chaque plafond. Décochez **Couches** pour revenir à une plaque unique.

**Placé** définit la hauteur à laquelle un nouveau plafond de ce type se suspend lors de sa pose : **Sous la dalle supérieure**, sa face supérieure à une **Profondeur du plénum** sous la sous-face de la dalle (0 : juste au-dessous), sinon à **Hauteur sans dalle au-dessus** (2700) au-dessus du niveau ; ou **Au-dessus du sol fini**, à sa **Hauteur au-dessus du sol fini**, mesurée depuis le sol de la pièce dans laquelle il est posé. Une fois posé, un plafond conserve sa hauteur : modifiez-la dans ses propriétés.

**Dans les alvéoles** choisit les couleurs des panneaux lumineux et des diffuseurs d’air.

Le quadrillage est centré sur le plafond afin que les dalles coupées aux bords soient égales des deux côtés. Faites pivoter le quadrillage via sa **Rotation (°)** et les alvéoles tournent autour du centre du plafond.

## Panneaux lumineux et diffuseurs d’air

**Panneau lumineux** et **Diffuseur d’air**, à côté des outils de plafond, en placent un dans l’alvéole sur laquelle vous cliquez. Un équipement occupe une alvéole entière : la dalle à cet endroit disparaît, un panneau lumineux la remplit et un diffuseur est composé d’une plaque avec son col carré. Une alvéole recoupée par le bord du plafond n’en accepte aucun (Lapin le signale). Cliquer avec l’autre outil sur une alvéole contenant déjà un équipement le remplace.

Pour remplir un plafond d’un seul coup, sélectionnez-le et, sous **Répartir** dans ses propriétés, réglez **Toutes les** *n* **alvéoles** puis cliquez sur **Panneaux lumineux** ou **Diffuseurs d’air**. Chaque bouton place un équipement de son genre toutes les *n* alvéoles entières, dans les deux sens, et remplace ceux de ce genre posés précédemment. Les panneaux lumineux démarrent à une alvéole du coin et les diffuseurs au coin même, de sorte qu’avec le même *n*, ils tombent dans des alvéoles différentes. **Effacer** retire tous les équipements.

Le panneau des propriétés compte les panneaux lumineux et les diffuseurs d’air.

![Les propriétés d’un plafond : son type, sa hauteur et ses équipements](shots/ceiling-properties.webp)

![Plafonds à dalles avec panneaux lumineux et diffuseurs d’air, en 3D](shots/ceilings-3d.webp)

Vus de dessous en 3D, un plafond à dalles 600 × 1200 avec un panneau lumineux et un diffuseur toutes les trois alvéoles, et un plafond en plaque de plâtre avec des panneaux lumineux dans la pièce voisine :

![Un plafond à dalles sur ossature vu de dessous, avec panneaux lumineux et diffuseurs](shots/ceilings-grid-3d.webp)

## Sur les plans

Sur un plan, un plafond est dessiné par le contour de ce qui se trouve au-dessus du plan de coupe, comme les autres éléments en surplomb, si le style de la vue affiche les éléments en surplomb (**Vue → Paramètres de vue**). Pour voir les plafonds de dessous, réglez **Vu depuis** du plan sur **dessous (plan de plafond)** dans **Vue → Paramètres de vue** : un plan de faux plafond réfléchi. Voir [Vues](views.md).

**Sélectionner un plafond sur un plan.** Sur un plan de plafond, un clic n’importe où à l’intérieur du contour d’un plafond le sélectionne, pas seulement sur son bord : ce qui est coupé ou dessiné au-dessus (un mur, un poteau, le symbole d’un panneau lumineux) est pris en premier, et la zone d’une pièce ou la dalle de sol en dessous vient après le plafond. Sur un plan d’étage, la zone du plafond est la dernière chose qu’un clic retient, si bien qu’un clic dans une pièce sélectionne la pièce ; pour prendre le plafond à cet endroit, appuyez sur <kbd>Tab</kbd> avec le pointeur dessus (la touche met en surbrillance l’élément suivant sous le pointeur, <kbd>Shift</kbd> <kbd>Tab</kbd> le précédent, et un clic sélectionne l’élément allumé : voir [Interface](interface.md)).

![Les plafonds sur un plan de plafond réfléchi](shots/ceilings-plan.webp)

## Quantités et IFC

Sélectionnez un plafond ; ses **Quantités** affichent :

- la **surface brute** et la **surface nette** (celle du contour) ainsi que l’épaisseur, comme quantités de revêtement IFC ;
- le **périmètre** ;
- les **dalles entières** (les alvéoles entières d’un plafond à dalles, moins celles occupées par un équipement ; les dalles coupées ne sont pas comptées) ;
- les **panneaux lumineux** et les **diffuseurs d’air**.

**Construction → Métré** additionne les plafonds par type, et le devis les classe sous les finitions ([Nomenclatures](schedules.md), [Coût](cost.md)).

En IFC, un plafond est un **IfcCovering** de type prédéfini **CEILING**, associé à un **IfcCoveringType** (son type de plafond), avec ses dalles, son ossature, ses suspentes, ses panneaux lumineux et ses diffuseurs comme géométrie du revêtement. Les équipements ne sont pas des éléments IFC séparés.

Le **revêtement de plafond** d’une pièce ([Pièces](rooms.md)) est autre chose : des couches appliquées sous la dalle. Un faux plafond est destiné à un système suspendu avec équipements ; utilisez le revêtement de plafond lorsqu’un simple enduit ou revêtement suffit.
