---
title: Enveloppe
order: 46.5
summary: Modélisez le volume d’un bâtiment en une fois, par niveaux, à partir d’une pièce paramétrique et en trois étapes (Forme, Pièces, Aspect) ; divisez-le en pièces avec des lignes qui gardent leurs références, nommez-les d’un clic, choisissez les murs entre elles et voyez le bâtiment se construire en direct en murs, planchers et pièces avec toujours les mêmes identifiants.
---

L’**enveloppe** (*Anvelopă*) est le volume du bâtiment avant ses pièces : une emprise par niveau, découpée dans une pièce paramétrique à la hauteur de coupe en plan de chaque niveau. Elle n’est conservée que dans le projet et n’est jamais écrite en IFC ; les murs, les planchers et les pièces qu’elle construit sont des éléments ordinaires, exportés comme d’habitude.

Le mode d’édition comporte trois étapes : **Forme** (le volume par niveaux), **Pièces** (diviser, nommer et réunir les pièces, choisir les murs entre elles) et **Aspect** (le style et le toit), avec les vérifications toujours affichées en dessous ; la maison se construit en direct pendant que vous éditez.

## Démarrer une enveloppe

**Architecture → Pièce → Enveloppe du bâtiment** (<kbd>AV</kbd>). La première fois, Lapin crée une enveloppe sur le quadrillage du projet (du premier au dernier axe dans chaque direction ; 12 × 9 m s’il n’y a pas de quadrillage) et l’ouvre en **mode d’édition**.

Le volume est une pièce paramétrique avec une *Largeur* et une *Profondeur*, du rez-de-chaussée jusqu’au sommet du niveau le plus haut. Sa hauteur est donnée par le projet : ajoutez un niveau, ou rendez-en un plus haut ou plus bas, et l’enveloppe suit. Rien n’est copié.

## Mode d’édition

Le mode d’édition fonctionne comme celui de Blender : vous modifiez le modèle abstrait (le schéma), et la maison le suit.

- Le plan s’estompe et l’emprise de l’enveloppe au niveau choisi est dessinée par-dessus, avec le niveau inférieur en fantôme en tirets. Un onglet dédié, **Enveloppe**, apparaît dans le ruban : les trois étapes, *Réinitialiser sur le dessous*, *Modèle construit*, **Terminer** et **Annuler**.
- **Trois étapes :** **Forme** (le volume par niveaux), **Pièces** (diviser les niveaux en pièces, les nommer, choisir les murs entre elles) et **Aspect** (le style et le toit). En dessous, toujours affichées, les **vérifications**.
- **La maison suit en direct.** Un instant après chaque modification, la maison est reconstruite à partir du schéma, avec les mêmes identifiants. **Ce que l’enveloppe a construit est masqué** pendant l’édition ; **Modèle construit → Estomper le construit** l’affiche en transparence derrière le schéma, en suivant chaque modification.
- **Terminer** (dans le ruban ou sur la barre au-dessus du plan, ou <kbd>Tab</kbd>, <kbd>Esc</kbd>) quitte le mode d’édition et conserve tout ce que vous avez modifié en **une seule étape d’annulation**. **Annuler** remet la maison telle qu’elle était, avec les mêmes identifiants. En mode d’édition, <kbd>Ctrl</kbd>+<kbd>Z</kbd> et <kbd>Ctrl</kbd>+<kbd>Y</kbd> reviennent en arrière et rétablissent vos modifications.

## Forme

**Déplacer un côté :** faites glisser un côté de l’emprise. Il s’accroche aux axes du quadrillage, sinon au pas de 10 cm. Ou cliquez sur le côté et tapez de combien le déplacer (une valeur positive va vers l’extérieur). Le déplacement ne s’applique qu’à ce niveau ; maintenez <kbd>Shift</kbd> pendant le glissement, ou appuyez sur *Et au-dessus*, pour l’appliquer aussi à tous les niveaux supérieurs.

**Déplacer une partie d’un côté :** <kbd>Alt</kbd>-cliquez sur un côté là où il doit se scinder (sur un axe, sinon sur 10 cm), scindez-le une seconde fois, puis faites glisser la partie entre les deux points : seule cette partie se déplace, formant un décrochement dans l’emprise. *Côté entier* revient au côté complet.

![Le côté sud scindé deux fois et sa partie centrale rentrée de 1,50 m : un décrochement au rez-de-chaussée](shots/shell-step.webp)

**Comme dessous :** un niveau sans modification propre reprend celles du niveau inférieur (une icône de lien sur son onglet). *Réinitialiser sur le dessous* rend son lien à un niveau. Là où un niveau est en retrait, le toit laissé au-dessous apparaît en vert comme une **terrasse** ; là où il dépasse le niveau inférieur, il apparaît en rouge comme un **porte-à-faux**.

**Ajouter un niveau au-dessus** (dans le panneau et dans le groupe *Niveau* de l’onglet Enveloppe) crée un nouveau niveau au-dessus du plus haut niveau de l’enveloppe, de la même hauteur que lui, et y copie son plan : son emprise comme dessous (toujours liée : un côté déplacé dessous avec *Et au-dessus* le déplace aussi), ses lignes avec leurs références (à un axe, un décalage, un cadenas), ses pièces en tant que pièces propres sur les mêmes zones (mêmes fonction, nom et cible ; leurs identifiants finissent par `_2`, `_3`…, selon la position du niveau), les murs choisis entre elles et l’**escalier**, qui continue à monter : la maison est construite avec un escalier depuis le niveau inférieur, arrivant sur le hall copié. Nommez les nouvelles pièces comme vous voulez ; une ligne déplacée sur un niveau ne bouge que là. Les doubles hauteurs et les exigences ne sont pas copiées. Le niveau est nommé d’après celui du dessous : *First floor* au-dessus de *Ground floor*, *Second floor* au-dessus de *First floor*, *Etaj 1* au-dessus de *Parter*, *Etaj 3* au-dessus de *Etaj 2*, *Level 4* au-dessus de *Level 3* ; un nom sans un tel motif prend le nom que donne *Nouveau niveau au-dessus* dans le navigateur du projet (*Level N*). L’étape Pièces liste les pièces du niveau affiché et celles qui ne sont pas encore peintes, afin que chaque nom n’apparaisse qu’une fois. **Annuler** le supprime avec le reste ; **Terminer** le conserve dans la même étape d’annulation. *Supprimer le niveau supérieur* retire celui ajouté pendant cette session.

![Ajouter un niveau au-dessus : le rez-de-chaussée copié sur un nouveau niveau, son hall, ses pièces et l’escalier qui continue de monter](shots/shell-add-storey.webp)

**Distances exactes :** un côté sélectionné affiche ses **cotes temporaires** jusqu’à l’axe ou la ligne la plus proche de chaque côté. Cliquez sur une valeur et tapez la distance : le côté se déplace exactement à cette cote.

**Paramètres :** tapez une nouvelle *Largeur* ou *Profondeur* ; vos modifications suivent. **Modifier le volume…** ouvre le volume dans l’**Éditeur de pièces** de Studio (son esquisse, ses contraintes, ses étapes et ses paramètres). Un volume conservé dans l’enveloppe devient d’abord une pièce du projet (*Shell 1 body*), en une seule étape d’annulation ; *Terminer la pièce* vous ramène à l’enveloppe, relue depuis la pièce.

![Le volume de l’enveloppe dans l’Éditeur de pièces : son esquisse entièrement contrainte, ses paramètres](shots/shell-body-part.webp)

**En 3D**, le volume est dessiné par niveaux, translucide, les lignes des pièces sous forme de plans verticaux et le niveau en cours d’édition plus lumineux. Dans *Forme*, vous voyez aussi le **volume lui-même avant découpe**, en gris-bleu, avec la tranche de chaque niveau en rouge à sa hauteur de coupe en plan, là où l’emprise est lue ; un dessus en pente est dessiné en entier.

![L’étape Forme en 3D : un volume à deux versants entier, les tranches des niveaux à l’intérieur à leurs coupes en plan](shots/shell-source-3d.webp)

Faites glisser une face de façade en 3D : elle se déplace selon sa normale uniquement sur la bande de son niveau, accrochée comme en plan (<kbd>Shift</kbd> quand vous relâchez : ce niveau et tous ceux au-dessus). <kbd>Alt</kbd>-cliquez sur une face pour la scinder comme en plan, et faites glisser une seule partie.

![La face nord du rez-de-chaussée scindée deux fois en 3D et sa partie centrale tirée seule vers l’extérieur](shots/shell-hand-3d.webp)

![La face sud de l’étage tirée de 1,50 m en 3D : le niveau mis en évidence, son porte-à-faux indiqué dans le panneau](shots/shell-3d.webp)

## Pièces

Le niveau est affiché en **pièces** : des zones colorées avec leur nom, leur surface sur ce niveau et leur cible avec ✓ ou ✗. Une zone qui n’est pas encore attribuée à une pièce est hachurée en rouge et indique *sans nom*.

- **Diviser une pièce :** tracez une ligne en travers. Près d’un axe, la ligne prend l’axe ; ailleurs, elle est libre, sur le module de 10 cm. Une extrémité qui s’arrête sur une autre ligne forme un **T**, de sorte qu’une ligne tracée de mur à mur ne divise que cette pièce. Un tracé incliné à plus de 15° des deux axes dessine une ligne **diagonale** ; une façade inclinée donne des zones polygonales, qui fonctionnent comme les autres.
- **Nommer une zone :** cliquez dessus. Une petite boîte s’y ouvre : sa **fonction** (ou *Escalier*, *Espace extérieur*), un **nom** et une **surface cible** ; *Nommer* crée la pièce. Sur une zone nommée, la même boîte modifie sa pièce, *Retirer le nom* la libère, et la liste en dessous attribue la zone à une autre pièce. Sur un niveau supérieur, *Double hauteur (vide)* ouvre la zone sur la pièce du dessous (une trémie dans le plancher, un garde-corps autour).
- **Réunir des zones :** faites glisser depuis l’intérieur d’une zone jusque dans une autre : elles deviennent une seule pièce, sans mur entre elles (deux zones forment un L). Réunir deux zones sans nom ouvre la boîte de nom pour les deux. Pendant le glissement, Lapin montre ce qui va se produire : les deux zones s’éclairent avec **Réunir les zones** lorsque le glissement a commencé dans une zone et se trouve maintenant bien à l’intérieur d’une autre (même près d’une ligne), et une ligne est dessinée lorsqu’il a commencé sur une ligne ou hors de l’emprise.
- **Déplacer une ligne :** cliquez dessus pour la sélectionner, puis faites-la glisser : elle s’accroche aux axes, sinon au pas de 10 cm (sur un axe, elle garde l’axe et change son décalage). <kbd>Alt</kbd> pendant le glissement la détache ; déposée sur un axe, elle s’y lie. *Supprimer la ligne* (dans le panneau ou dans le menu de limite) la retire.
- **Distances exactes :** une ligne sélectionnée affiche ses **cotes temporaires**, comme dans Revit : jusqu’à l’axe, la ligne ou la façade la plus proche de chaque côté, choisie pour vous. Cliquez sur une valeur et tapez-la : la ligne se déplace exactement à cette distance, sans jamais être arrondie. Le **cadenas** sur une cote maintient définitivement cette distance : la ligne suit désormais cet axe, cette ligne ou cette façade (*1,50 de la ligne du hall*, *0,90 de la face nord*), de sorte que déplacer la référence déplace aussi la ligne. Une ligne maintenue depuis une façade suit la façade propre à chaque niveau, même lorsqu’un étage supérieur est en retrait. Cliquez sur un cadenas fermé pour libérer la ligne là où elle se trouve. Une boucle (deux lignes qui se suivent l’une l’autre) est refusée et nommée. Supprimez une ligne que d’autres suivent et elles restent où elles sont, mesurées à partir de ce qu’elle suivait.

![La ligne de la salle de bains saisie à 1,37 de la ligne du hall, son cadenas fermé : elle suit désormais la ligne du hall](shots/shell-dims.webp)

![Une ligne tracée d’une ligne à la façade : elle s’arrête là, en T](shots/shell-split.webp)

![La boîte de nom au-dessus d’une zone : sa fonction, son nom, sa surface cible et les pièces auxquelles elle peut être attribuée](shots/shell-name-box.webp)

![Pièces nommées et réunies : le séjour sur deux zones, chaque pièce avec sa surface et sa cible, une zone pas encore nommée hachurée, les exigences vérifiées](shots/shell-rooms.webp)

**Les murs entre pièces.** Un clic sur la ligne entre deux pièces (ou entre une pièce et l’extérieur) ouvre un petit menu : **Mur**, **Ouvert (sans mur)**, **Vitré** (un mur-rideau) et **Garde-corps**. Maintenez <kbd>Shift</kbd> pour appliquer ce choix à toute la limite entre les deux pièces. *Mur* est le mur que Lapin détermine : un mur d’enveloppe sur le contour extérieur, porteur sur un axe, une cloison ailleurs ; *Type de mur* dans le menu permet de le choisir vous-même. Une limite ayant son propre choix est dessinée dans son style avec un point en son milieu.

![Le menu de limite au premier étage : un tronçon vitré, et avec Shift toute la limite entre deux pièces](shots/shell-roles.webp)

![Sur un niveau divisé par une ligne diagonale, un tronçon vitré](shots/shell-roles-cut.webp)

![Une façade est inclinée, une ligne en travers de x et une ligne diagonale s’y arrêtant : trois zones](shots/shell-cut.webp)

![L’extrémité d’une ligne diagonale déposée sur l’axe à x 6, puis son corps déplacé d’un demi-mètre](shots/shell-diagonal.webp)

![Construit : le mur incliné, la cloison diagonale et une pièce par zone](shots/shell-cut-built.webp)

Un **espace extérieur** (une terrasse, une loggia) reste hors de l’enveloppe chauffée ; les murs d’enveloppe en font le tour. Le panneau liste le programme : chaque pièce avec sa couleur et sa surface sur ce niveau face à sa cible.

**Avancé.** En dessous, les lignes sont des **couteaux** (des coupes verticales à travers le volume) et les zones sont faites de **cellules**. *Afficher les cellules et les lignes* étiquette chaque cellule par son identifiant (`2.A` : ce qui borde son coin sud-ouest, comme la nomment les lignes `assign` des notebooks) et liste les couteaux avec leurs références : un axe (`B`), un axe et un décalage (`B + 1.20`, qui suit l’axe), une valeur de notebook (`B + hall_w`, Tout exécuter la déplace) ou libre (`5.40`). La référence, le décalage ou la position, les niveaux et les extrémités d’un couteau sélectionné peuvent être saisis ici ; un couteau maintenu par un cadenas affiche `k1 + 1.50` ou `N face − 0.90`. Une position imposée par un cadenas est conservée exacte, hors du module de 10 cm si nécessaire, et les vérifications la signalent à titre d’information. *Les axes du quadrillage coupent chaque niveau* (les axes découpent chaque niveau d’eux-mêmes), *Nouveaux couteaux sur chaque niveau* et *Ajouter une pièce au programme* (une pièce sans zone pour l’instant) s’y trouvent également.

![Une ligne décalée par rapport à l’axe 2 : la cote jusqu’à son axe est affichée sous le plan](shots/shell-knife-offset.webp)

![Afficher les cellules et les lignes : les identifiants des cellules et la liste des couteaux avec leurs références](shots/shell-knives.webp)

Dès qu’une pièce a des cellules, la construction place ses portes et fenêtres selon sa fonction, comme le fait l’[implantation des espaces](space-layout.md). Un escalier du programme est construit en tant qu’escalier.

## Vérifications et Améliorer

Sous les étapes, toujours affichées, les **vérifications** indiquent ✓ ou ✗ après chaque modification : les exigences exprimées en phrases (*Cuisine à côté du Séjour*), la surface cible de chaque pièce (nette, à 10 % près), l’escalier au même endroit sur tous les niveaux, les minimums indicatifs de Lapin lorsqu’une pièce est en dessous, les zones du niveau pas encore nommées et, sous combles, ses surfaces par hauteur libre.

- **Ajouter une exigence…** choisit deux pièces et leur relation : à côté de, ouverte sur, séparée de, avec une porte vers, au-dessus de, ou orientée vers un point cardinal. Le × à côté d’une exigence la supprime. Sous **Avancé**, les exigences reprennent les lignes texte de l’[implantation des espaces](space-layout.md#requirements) (`kitchen ~ living`, `bed1 facade S`, `bath over bath`, une largeur, une surface).
- **Améliorer** propose de meilleurs emplacements pour les lignes tracées librement et celles avec un décalage, afin d’approcher les cibles, largeurs et proportions des pièces (les lignes sur un axe, sur une valeur de notebook et les côtés de l’emprise restent fixes). Les lignes qui bougeraient sont listées et dessinées en vert en tirets ; *Accepter* les conserve, *Rejeter* les abandonne.

## Combles, toits et doubles hauteurs

**Combles.** Lorsque le dessus du volume est en pente au-dessus d’un niveau, la **hauteur libre** de chaque cellule est lue depuis le volume et les vérifications comptent la surface du niveau selon trois tranches : 2,20 m ou plus, entre 1,80 et 2,20 m, moins de 1,80 m. Ce sont des valeurs indicatives de Lapin, pas une norme : saisissez vos propres limites à côté (la flèche remet celles de Lapin). La **surface nette** d’une pièce exclut la tranche basse et compte entièrement la tranche intermédiaire (règle indicative de Lapin ; la part de chaque tranche est librement réglable de 0 à 1). Son étiquette, les nomenclatures et les quantités IFC (`NetFloorArea`, les tranches dans `Lapin_SpaceClearHeightQuantities`) lisent ce nombre. En Python : `.attic_counts(low=0, reduced=0.5)`.

![Un comble sous un volume à deux versants : les surfaces par hauteur libre, et la zone ouest ouverte en double hauteur](shots/shell-attic.webp)

## Aspect

**Toit.** Aspect affiche le toit que proposent les faces inclinées du volume (monopente, à deux versants ou à quatre pans, avec leur pente moyenne) ; *Utiliser le toit du volume* l’inscrit dans les règles de l’enveloppe, et la maison le reçoit sur son dernier niveau.

![Le toit que propose le volume](shots/shell-roof.webp)

**Style.** Les styles sont des **cartes**, chacune illustrée par un dessin issu de ses règles : **Moderne**, **Traditionnel** (blocs de terre cuite enduits, toit à deux versants, menuiseries blanches), **Brique** (brique de parement, toit à quatre pans, menuiseries brun foncé) et ceux du projet ; *Valeurs par défaut de Lapin* construit sans style. Cliquez sur une carte et la maison est construite avec ce style. Sous la carte choisie, trois champs : **Épaisseur du mur** (les murs extérieurs ; un mur à couches conserve ses couches, son âme absorbe la différence), **Toit** (plat avec acrotère, à deux versants, à quatre pans, aucun) et **Couleur des menuiseries** (fenêtres et portes extérieures). Modifier l’un d’eux enregistre la copie propre du projet de ce style, qui prévaut sur celle de Lapin. Les valeurs livrées par Lapin sont indicatives.

![L’étape Aspect : les styles en cartes, Traditionnel choisi avec ses trois champs](shots/shell-style-cards.webp)

**Avancé → Modifier les styles…** affiche et modifie l’ensemble des règles d’un style : types de mur par rôle, dalle, portes et fenêtres par fonction, escalier, espaces extérieurs, toit.

![La boîte de dialogue Styles d’implantation : le nom d’un style et ses règles](shots/shell-styles.webp)

Les règles s’écrivent comme dans la construction d’un notebook (voir [Scripts Python](python.md)), par exemple :

```json
{ "types": { "shell": 0.38, "partition": 0.10 }, "slab": 0.2, "roof": { "kind": "hipped", "pitch": 35 } }
```

Les règles propres à l’enveloppe prévalent sur son style, clé par clé. Une pièce peut porter son propre style sur sa ligne de programme (`living = room Living 25 style=glazed-south`).

**Moderne**, le style propre à Lapin (marqué *intégré*), construit les mêmes pièces comme une maison contemporaine : un toit plat derrière un acrotère de 0,60 m, des blocs isolants de 380 mm avec un enduit clair, le séjour vitré du sol au plafond avec de larges baies coulissantes panoramiques au sud, de hautes fenêtres étroites dans les chambres et bureaux, les murs extérieurs d’une double hauteur vitrés, des garde-corps en verre sur les terrasses, une porte d’entrée en chêne sous un auvent plat, des menuiseries anthracite. Pour le modifier, enregistrez-le dans *Modifier les styles…* (la copie du projet prévaut) ou sous un autre nom ; dans un notebook, `casa.style("Modern")`. Les dimensions et proportions sont indicatives.

![Une maison construite depuis l’enveloppe dans le style Moderne : toit plat derrière un acrotère, séjour vitré vers le jardin, double hauteur vitrée, garde-corps en verre sur la terrasse](shots/shell-modern.webp)

## Dans un notebook

Une **cellule d’implantation** d’un notebook peut être tirée de l’enveloppe. Sa première ligne la nomme, et la cellule ne contient que ce qu’elle ajoute : pièces, cellules qu’elles occupent, exigences et rôles. Les couteaux restent ceux de l’enveloppe.

```
shell: Shell 1
living  = room Living 50 "Living room"
kitchen = room Kitchen 25
assign L1 living: 1.A, 1.B
assign L1 kitchen: 2.A
need kitchen ~ living
```

`assign` nomme un niveau (son nom, ou `L1`, `L2`… depuis le niveau le plus bas de l’enveloppe), une pièce et ses cellules. La cellule est affichée en lecture seule ; *Modifier l’enveloppe* à côté ouvre le mode d’édition de l’enveloppe. Un couteau sur une valeur de notebook (`hall_w`) prend le nombre du notebook lors de Tout exécuter. La construction de la cellule écrit ses pièces et ses exigences dans l’enveloppe et construit l’enveloppe, avec les mêmes identifiants : l’enveloppe fait le lien entre le projet et le notebook.

![Une cellule d’implantation d’un notebook tirée de l’enveloppe, ses pièces données par des lignes assign](shots/shell-notebook.webp)

En code, `style("Brick house", roof={"pitch": 30})` crée un style du projet avec une modification locale, et `lapin.styles.save(name, rules)` en enregistre un.

Les références et cotes des lignes existent aussi en Python : `body.knife("x", ref="k1", offset=1.5)` (1,50 d’une autre ligne), `body.knife("y", ref="face:N", offset=-0.9)` (0,90 vers l’intérieur depuis la face nord de chaque niveau), `body.dims("k2", "Ground floor")` (les cotes temporaires sous forme de données), `body.set_dim("k2", to="k1", value=1.37)`, `body.lock("k2", to="k1")` et `body.unlock("k2")`.

**Suivre la construction par le script.** Dans un notebook Python, `body.show("knives")` (ou `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) ouvre l’enveloppe dans la fenêtre telle que la montre le mode d’édition, à cette étape et sur ce niveau, et continue de la suivre : chaque modification apportée par les cellules suivantes se dessine d’elle-même en plan, en 3D et dans le panneau. Les anciens noms d’étapes ouvrent les nouvelles : `body` ouvre Forme, `knives` ouvre Pièces avec ses cellules et lignes affichées, `rooms` et `roles` ouvrent Pièces, `style` et `roof` ouvrent Aspect. Le panneau affiche *Suit le script* ; <kbd>Esc</kbd> ou **Terminer** le quitte sans rien appliquer. Si vous modifiez l’enveloppe vous-même pendant le suivi, vos modifications sont conservées et le suivi s’arrête jusqu’à ce que vous appuyiez sur Terminer ou Annuler.

![L’enveloppe suivie pendant qu’un script la découpe : le couteau créé par le script dessiné de lui-même](shots/shell-show.webp)

![L’étape Forme en 3D : la tranche de chaque niveau du volume à sa coupe en plan, les couteaux sur chaque étage](shots/shell-show-3d.webp)

## La maison construite

L’enveloppe construit les murs sur ses emprises et ses couteaux (un mur porteur sur un axe, une cloison ailleurs), un plancher sur chaque niveau et une pièce par cellule, via la même construction que l’[implantation des espaces](space-layout.md). Reconstruite, chaque élément garde son identifiant ; lorsque rien n’a changé, rien n’est reconstruit.

![Construit : des murs sur l’emprise et les couteaux, une pièce par cellule](shots/shell-built.webp)

**Un seul groupe, modifié par l’enveloppe.** Tout ce que construit l’enveloppe (murs, planchers, pièces, portes, fenêtres, escaliers, toits, sol et garde-corps d’une terrasse) forme un seul groupe, nommé d’après l’enveloppe, le même groupe à chaque construction. Un clic sur n’importe quel élément sélectionne le groupe ; **double-cliquez** dessus (ou sélectionnez-le et appuyez sur <kbd>Tab</kbd>, ou relancez l’outil) pour revenir en mode d’édition. Ses éléments ne se modifient qu’à travers l’enveloppe : déplacer, renommer, changer le type ou supprimer l’un d’eux est refusé avec un message indiquant où aller (double-cliquer sur la maison, ou Décomposer). Clic droit → **Modifier le groupe** permet tout de même de les sélectionner un par un pour lire leurs propriétés ; chacun sait ce pour quoi il a été construit : un mur son couteau ou côté, une pièce ses cellules. Une copie de l’un d’eux devient un élément ordinaire à vous.

**Décomposer.** Clic droit → **Décomposer** (ou *Décomposer* dans les propriétés du groupe) transforme ses éléments en éléments Lapin ordinaires sans lien avec l’enveloppe, en une seule étape d’annulation, après confirmation. L’enveloppe reste dans le projet, non construite : la reconstruire crée de nouveaux éléments dans un nouveau groupe ; déplacez ou supprimez donc d’abord les éléments décomposés (ils se trouveraient là où vont les nouveaux). Supprimer l’enveloppe laisse ses éléments ordinaires de la même façon. L’export IFC écrit toujours les éléments de l’enveloppe comme des éléments ordinaires : aucun groupe et rien de l’enveloppe.

![Le groupe de l’enveloppe sélectionné : Modifier l’enveloppe, Modifier le groupe et Décomposer dans ses propriétés](shots/shell-group.webp)

**Projets plus anciens.** Une enveloppe construite avant cette règle peut contenir des murs que vous avez déplacés à la main. La première fois que vous ouvrez son mode d’édition, ils sont repris tels quels : un couteau va exactement là où se trouve son mur, un côté est poussé jusqu’à son mur, et un mur déplacé hors d’un axe, ou tout autre changement manuel, est conservé tel quel. Rien n’est demandé, et la maison se construit à l’identique.

## Ce qui n’est pas encore là

- Améliorer (Ajuster) sur une cellule d’implantation tirée d’une enveloppe est refusé : utilisez Améliorer dans le mode d’édition de l’enveloppe ou `.adjust()`.
- Le menu de limite n’existe qu’en plan ; en 3D, les limites sont dessinées mais ne sont pas cliquables.
- En 3D, une face se déplace sur la bande de son propre niveau (ou avec <kbd>Shift</kbd>, ce niveau et ceux au-dessus) ; plusieurs faces de niveaux différents ne se glissent pas ensemble.

En Python, `lapin.shell.get("Shell 1")` lit les emprises, les couteaux et les cellules par niveau ; `.knife("x", axis="B", offset=1.2)` ajoute un couteau, `.inputs(hall_w=1.5)` fournit les valeurs du notebook, `.room("living", "Living", 28)` et `.assign("Ground floor", ["1.A", "1.B"], "living")` attribuent des cellules à une pièce, `.needs("kitchen ~ living")` définit les exigences, `.build()` construit l’enveloppe et `lapin.layout_from_shell("Shell 1")` renvoie le texte d’implantation des espaces à partir duquel l’enveloppe se construit ; voir [Scripts Python](python.md).
