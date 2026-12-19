---
title: Plans de fabrication
order: 105
summary: Créez la feuille propre à un élément dans une seule boîte de dialogue : ses vues dessinées selon ses propres axes, avec ses cotes hors-tout et ses données, toujours en direct.
---

<!-- video shop-drawings -->

## Qu’est-ce qu’un plan de fabrication

Un plan de fabrication est le dessin d’**un seul élément** : une barre en acier, une pièce Studio, une platine. Il possède sa propre feuille avec le cartouche, les vues que vous avez cochées, dessinées selon les **axes propres** de l’élément (X le long de la pièce, Y en travers, Z vers le haut) et non ceux du projet, les cotes hors-tout de l’élément et un tableau de ses données (nom, matériau, profilé, poids, etc.) au-dessus du cartouche.

Chaque vue est prise dans ce **même repère**, de sorte que la vue de face, la vue de dessus, la vue de côté et l’isométrique concordent toujours, quelle que soit l’orientation de l’élément dans le bâtiment. Les axes d’un meuble sont ceux avec lesquels il a été posé : X le long du meuble, son **avant** sur la face que regarde la vue de face, Z vers le haut. Un élément sans axes propres (un élément importé) se tient droit, sauf s’il est réellement incliné, comme un chevron. Pour le dessiner plutôt tel que le plan le voit, choisissez **Axes → Le SCU du projet**.

Le dessin est toujours **en direct**. Les vues sont des vues du modèle comme les autres : lorsque vous modifiez l’élément, la feuille se met à jour avec lui ; rien n’est une copie.

## Créer un dessin

Sélectionnez **un** élément, puis faites un clic droit dessus et choisissez **Créer le plan…**, ou cliquez sur **Plan d'atelier** dans l’onglet **Annoter**. Si rien n’est sélectionné, ou si plusieurs éléments le sont, Lapin vous demande d’en sélectionner un seul.

![La boîte de dialogue Créer un dessin : la pièce avec une case à cocher sur chaque face, les coupes, les choix et la feuille en direct](shots/shop-drawing-dialog.webp)

À gauche se trouve l’élément lui-même, dessiné par le moteur en vue isométrique avec ses axes : **X** en rouge, **Y** en vert, **Z** en bleu. Chacune de ses six faces porte une case à cocher : **Face**, **Arrière**, **Dessus**, **Dessous**, **Gauche** et **Droite**. Cochez une face pour placer la vue de cette face sur la feuille. La case **Isométrique** ajoute la vue isométrique.

En dessous, les **Coupes** sont des coupes parallèles aux faces. Chaque axe dispose d’un bouton **Ajouter**, et chaque coupe ajoutée possède un curseur le long de cet axe, d’une extrémité à l’autre de la pièce, avec sa position en millimètres depuis l’origine de la pièce. Ajoutez-en autant que nécessaire ; la croix en bout de ligne en retire une.

À droite, vous choisissez comment la feuille est composée :

- **Règle** : l’ensemble de vues, de cotes et de coupes dont part le type de l’élément. La règle de sa catégorie vient en premier ; une autre règle remplit à nouveau les cases.
- **Échelle** : **Auto**, ou de 1:1 à 1:100.
- **Format** : **Auto**, ou de A4 à A0. Avec **Auto**, Lapin prend le plus petit format sur lequel les vues tiennent.
- **Projection** : **ISO E (premier dièdre)** est la méthode européenne : la vue de dessus est dessinée **sous** la vue de face, la vue de gauche à sa droite. **Troisième dièdre** place chaque vue du côté d’où on la regarde. La projection du projet est le choix de départ.
- **Cotes** : **Total** donne la longueur, la largeur et la hauteur de la pièce sur les vues ; **Aucune** les omet.
- **Axes** : **Les axes propres de l'élément** (l’usage habituel pour une pièce) ou **Le SCU du projet** : X le long de l’axe X du SCU en plan, Z vers le haut, la boîte autour de l’élément selon ces axes. Sans SCU défini, ce sont les axes propres du plan.
- **Privilégier** : lorsque les deux ne peuvent être tenus ensemble, si c’est le format de papier ou l’échelle choisie qui l’emporte.

L’**aperçu** sous les choix est la véritable feuille, composée par le moteur à chaque modification. Dessous s’affichent le format et l’échelle retenus. Si les vues ne tiennent pas, un avertissement l’indique : choisissez un format plus grand ou une échelle plus petite.

Les choix partent de la règle, vous pouvez donc le plus souvent cliquer aussitôt sur **Créer**.

## La feuille

**Créer** réalise le dessin en une seule étape et ouvre sa feuille.

![La feuille de la pièce : trois vues, les cotes hors-tout et le tableau de données au-dessus du cartouche](shots/shop-drawing-sheet.webp)

Les vues sont des vues ordinaires sur une feuille ordinaire : déplacez-les, changez leur échelle, modifiez le cartouche. Les vues **ne montrent que leur élément** : le reste du modèle n’est pas dessiné derrière lui.

### Tourner une vue

Une vue de la pièce (pas l’isométrique) peut être tournée sur le papier, par exemple pour dresser une longue barre à la verticale. Ouvrez la vue et cliquez sur la flèche de rotation dans sa barre, ou faites un clic droit sur la vue sur la feuille, puis choisissez **Tourner la vue de 90° dans le sens antihoraire**, **Tourner la vue de 90° dans le sens horaire**, **Tourner la vue de 180°** ou **Tourner la vue d'un angle…** ; **Vue non tournée** la remet droite. Lorsque la vue est ouverte, la commande **PLAN** demande aussi l’angle. La vue tourne à l’écran, sur la feuille, dans le PDF et dans le DXF, avec ses cotes, et la feuille est remise en page autour d’elle. La rotation est conservée lors de la mise à jour du dessin.

### Repères de coupe

Les coupes créées par un dessin ne sont repérées que dans les vues propres de ce dessin, jamais sur les plans du projet. Pour en afficher une ailleurs, sélectionnez-la et réglez **Repère affiché dans** sur **toutes** dans ses propriétés.

## Barres en acier : perçages, grugeages et extrémités coupées

Une barre en acier (une barre, ou une poutre ou un poteau en acier) est dessinée selon la règle **Barre acier** : ses vues de face et de dessus, une vue isométrique et ses **usinages** cotés. Une platine en acier est dessinée selon la règle **Platine acier** : sa face et son chant.

- Les **perçages** vus de face sont cotés en files : une chaîne depuis l’extrémité de la barre passant par le premier et le dernier trou de chaque file jusqu’à l’autre extrémité, une file à pas égal écrite **4×80 = 320** ; au-dessus, les **cotes cumulées** de chaque trou depuis le début de la barre ; à gauche, la position en travers des rangées de trous ; près de chaque file, le nombre et le diamètre (**5× Ø22**).
- Un **grugeage** (une extrémité entaillée) reçoit sa longueur et sa profondeur, et **Coupes aux grugeages** ajoute une coupe au milieu de chacun d’eux.
- Une extrémité **coupée de biais** affiche son angle dans la vue qui la voit : autour du côté depuis la vue de face, autour de la verticale depuis le dessus.

Choisissez **Cotes → Usinages (perçages, entailles)** pour n’importe quel élément ; l’option simple **Total** ne donne que la longueur et la hauteur. Les perçages d’une platine et ceux d’une pièce Studio sont lus directement depuis son corps.

Les perçages se font en file avec la commande `steel.addHoles` (abscisse, nombre, pas, diamètre, à travers l’âme ou une aile), depuis Python ou l’assistant ; les perçages d’un fichier SDNF arrivent avec leurs barres.

Les cotes sont recalculées à chaque tracé de la vue, elles suivent donc la barre : percez un trou ailleurs, allongez-la, et la feuille se met à jour. Une ligne de cotes que vous déplacez reste là où vous l’avez mise lorsque la barre change (`drawing.moveDimension`).

## Repères : pièces identiques

Des pièces identiques partagent un **repère** (P12, C3, PL4…) et le dessin indique combien il y en a. Deux pièces sont identiques lorsqu’elles ont la même géométrie dans leurs propres axes, au demi-millimètre près, le même matériau et la même finition, quelle que soit leur orientation dans le bâtiment : une copie tournée ou déplacée, ou une barre tracée depuis son autre extrémité, reste la même pièce. Une **image miroir** ne l’est pas : elle reçoit son propre repère.

**Annoter → Numéroter les pièces** numérote les pièces métalliques du projet et toute pièce ayant un plan de fabrication ; **Créer le plan…** numérote sa pièce d’elle-même. Le numéro de la feuille est le repère, son nom est le type et le repère de la pièce, et le tableau de données indique le repère et la **quantité**. Les étiquettes, les nomenclatures et les filtres les lisent via les champs `{mark}` et `{qty}`.

Une fois attribués, les repères ne bougent plus, comme les identifiants des pièces :

- une nouvelle sorte de pièce prend le numéro suivant de son préfixe (les plus grandes pièces en premier) ;
- une pièce que vous modifiez garde son repère lorsqu’elle en était le seul exemplaire ; lorsque le repère porte d’autres pièces, la pièce modifiée prend un nouveau repère et les autres gardent le leur ;
- dès que la feuille d’une pièce est sortie dans une diffusion, son repère est **gelé** : une pièce modifiée prend un nouveau repère ;
- un repère dont toutes les pièces ont été supprimées reste libre jusqu’à ce que vous renumérotiez (la commande `marks.renumber`, que seul l’hôte d’une session partagée peut exécuter).

Un projet acier numéroté pour la première fois conserve les repères qu’affichait sa nomenclature de barres acier (C1, R1, P1…), sauf lorsqu’un même repère y regroupait des pièces en miroir : la seconde prend un nouveau numéro.

La face avant d’une pièce est déterminée à partir de la pièce ; pour la tourner pour toutes les pièces de son repère, utilisez `marks.setFrame` (un quart de tour autour de sa hauteur, ou retournée haut-bas). Ce réglage est gardé avec le repère, jamais sur la pièce, si bien qu’une pièce issue d’un fichier IFC n’est jamais modifiée.

## Le refaire

Ouvrez **Créer le plan…** sur le même élément et le bouton affiche **Mettre à jour**. La mise à jour conserve la feuille et ses vues, ainsi que vos propres modifications dessus (une vue renommée, une ligne ou une note dessinée sur une vue, des éléments masqués dedans) ; les vues sont de nouveau mises en page sur la feuille. Un seul **Annuler** supprime tout le dessin : la feuille, ses vues et le dessin lui-même.

> Les plans d’assemblages avec leur liste de pièces, ainsi que la génération de toutes les pièces du projet en une fois, arriveront dans une version ultérieure.
