---
title: Graphes visuels
order: 128
summary: Reliez des nœuds en une recette — nombres, listes, points et les commandes mêmes des outils — voyez ce qu’elle produirait sous forme d’aperçu fantôme, et générez-le en une seule étape d’annulation.
---

<!-- video twisted-tower -->

## Qu’est-ce qu’un graphe

Un **graphe** est une recette dessinée sous forme de boîtes et de fils. Chaque boîte est un **nœud** : un nombre, une plage de nombres, un point, une somme, ou l’un des outils eux-mêmes (Mur, Plancher, Poteau… chaque commande de votre édition). Les fils transmettent ce qu’un nœud produit vers un autre. Lapin évalue le graphe à mesure que vous le modifiez et affiche ce qu’il produirait sous forme d’**aperçu fantôme** dans les plans et la vue 3D ; rien n’est créé tant que vous n’appuyez pas sur **Générer** (Bake), et cela forme alors une seule étape d’annulation.

Les graphes ne demandent ni programmation ni Python : le moteur de Lapin les évalue, aussi bien dans l’application de bureau que dans Lapin pour le navigateur. Ils sont enregistrés avec le projet.

## Le panneau Graphes

Ouvrez **Vue → Graphes**, ou le bouton **Graphes** dans la barre des outils rapides sur le bord gauche de la fenêtre (après les neuf outils numérotés ; **Réinitialiser les outils rapides** le rétablit si vous avez personnalisé votre barre). Le panneau s’ouvre à côté de la vue : faites glisser la ligne entre eux pour répartir la largeur. Sur l’application de bureau, faites glisser l’onglet **Graphes** hors de la fenêtre (ou appuyez sur le bouton de fenêtre à côté des onglets) pour donner au panneau sa propre fenêtre, flottante ou placée sur un second écran ; l’aperçu fantôme s’affiche toujours dans la fenêtre principale.

![Un graphe créant une rangée de murs : le panneau à côté du plan, les murs en aperçu fantôme](shots/graphs-panel.webp)

- **Au-dessus** : les graphes du projet, **Nouveau graphe**, le nom du graphe (tapez pour le renommer), **Supprimer le graphe**, l’œil qui affiche ou masque l’aperçu fantôme, et **Générer**.
- **Le canevas** : double-cliquez sur un espace vide pour ajouter un nœud : tapez quelques lettres (`wall`, `range`, `point`) et appuyez sur **Enter**. Faites glisser d’une sortie (côté droit d’un nœud) vers une entrée (côté gauche) pour les relier. Faites glisser un nœud par son titre ; Maj+clic pour en sélectionner plusieurs, ou tracez une boîte de sélection autour d’eux ; **Delete** les supprime. La molette zoome, le bouton du milieu (ou **Space** et glisser) déplace le canevas. Le graphe s’ajuste au canevas à l’ouverture et au redimensionnement du panneau, jusqu’à ce que vous zoomiez ou déplaciez le canevas vous-même ; le bouton **Ajuster** dans le coin du canevas (ou **F**, ou **Home**) l’ajuste de nouveau. Les nombres s’écrivent avec un point décimal, comme les affichent les nœuds ; une virgule décimale saisie est également lue.
- **L’inspecteur**, à droite : les entrées du nœud sélectionné qui n’ont pas de fil (saisissez une valeur), ce qu’il produit, et pourquoi il a échoué le cas échéant.

Chaque modification est une étape d’annulation : **Ctrl+Z** annule un nœud ajouté, déplacé ou relié comme il annule un mur.

## Ports et listes

Les ports sont colorés selon ce qu’ils transportent : nombres en bleu, textes en ambre, points en vert, éléments en violet, listes en gris. Un fil entre des types incompatibles est refusé, avec l’explication.

Il n’y a pas d’arbres de données. Une **liste** reliée à une entrée qui attend une valeur unique exécute le nœud une fois par élément : une **Série** de trois nombres dans le X d’un **Point** donne trois points, et trois points dans le Départ d’un **Mur** donnent trois murs. Plusieurs listes s’exécutent en parallèle ; une liste plus courte répète son dernier élément. Un fil transportant une liste est dessiné plus épais, avec le nombre d’éléments indiqué dessus. Certaines entrées prennent la liste entière à la place (**Compter**, **Somme**, **Élément de liste**, **Polyligne**). L’entrée de liste d’un outil (les éléments sur lesquels travaille **Semelles isolées sous poteaux**, les points d’un plancher) prend toute la liste en une exécution ; une liste de listes l’exécute une fois par liste, tout comme une liste de polylignes reliée aux points d’un plancher : un plancher par contour.

Le nœud d’un outil prend les mêmes entrées que sa commande : un **Mur** a des points **Départ** et **Fin**, une hauteur, un niveau, un type. Ses sorties sont **Éléments créés** et **Résultat** (ce qu’a répondu la commande).

## Nœuds de listes

Outre **Intervalle**, **Série**, **Compter**, **Élément de liste**, **Inverser**, **Aplatir**, **Somme**, **Plus petit et plus grand** et **Filtrer**, le groupe **Listes** comprend :

- **Liste** : une liste que vous saisissez, ses éléments séparés par des points-virgules ou chacun sur sa propre ligne : `3; 4,5; 6`. Une virgule ou un point décimal convient. **Type** **Auto** produit des nombres lorsque chaque élément est un nombre, sinon des textes ; **Nombres** indique quel élément n’en est pas un ; **Textes** garde tout sous forme de texte.
- **Joindre des listes** : les listes reliées à A, B, C et D mises bout à bout. Une valeur unique compte comme une liste d’un élément, ce qui permet aussi de rassembler quelques valeurs en une liste ; une entrée laissée vide est ignorée.
- **Trier** : les nombres par taille, les textes par ordre alphabétique, avec les nombres qu’ils contiennent par taille (W2 avant W10, majuscules ou non). Reliez une autre liste dans **Selon** pour trier selon ses valeurs, poste pour poste : les murs d’une classe selon leur hauteur (**Propriété** `height` dans Par). **Décroissant** inverse l’ordre. Les valeurs égales conservent leur ordre ; un élément vide passe en dernier. **Ordre** indique où se trouvait chaque élément, à partir de 0.
- **Partie d'une liste** : **Nombre** d’éléments à partir de **Départ** (à partir de 0). Un départ négatif compte depuis la fin ; sans nombre, tout est pris jusqu’à la fin. Les trois premiers : départ 0, nombre 3 ; les trois derniers : départ -3.
- **Uniques** : chaque valeur une seule fois, dans l’ordre de première apparition, et **Combien de fois** de fois chacune s’y trouvait. Les nombres distants d’un milliardième ou moins sont identiques, les points aussi ; les textes sont comparés tels qu’écrits (la casse compte), et le nombre 1 n’est pas le texte « 1 ».
- **Chacun avec chacun** : chaque paire formée d’un élément de A et d’un élément de B. Ses sorties A et B ont la longueur du nombre de paires (les éléments de A répétés chacun, ceux de B répétés en boucle), de sorte que le nœud suivant, alimenté par les deux, s’exécute une fois par paire : une **Liste** de valeurs X et une de valeurs Y dans Tous avec tous, puis dans un **Point**, donnent un point à chaque croisement. Au plus 10 000 paires.

## Nœuds de géométrie

Le groupe **Géométrie** crée des points et des formes simples : **Point**, **Coordonnées du point**, **Déplacer le point**, **Distance**, **Diviser la ligne**, **Grille de points**, **Points sur un cercle**, **Ligne**, **Polyligne**, **Rectangle** et **Sommets**, ainsi que ceux-ci, qui transforment points et polylignes :

- **Pivoter** : points ou polylignes tournés autour de la verticale passant par le **Centre** selon l’**Angle** en degrés, dans le sens antihoraire (sans centre : l’origine). Une liste d’angles et un contour donnent un contour tourné pour chaque angle ; une liste de contours et une liste d’angles tournent chaque contour de son propre angle.
- **Mettre à l’échelle** : points ou polylignes agrandis ou réduits par rapport au **Centre** selon le **Facteur** (2 les double, 0,5 les réduit de moitié ; sans centre : l’origine). Un **Facteur Z**, lorsqu’il est fourni, met les hauteurs à l’échelle indépendamment du plan.
- **Centre** : le milieu de la boîte englobante des points ou polylignes fournis, tous ensemble : le centre d’un rectangle, le point autour duquel le faire pivoter ou le mettre à l’échelle.
- **Points sur un cercle** possède un **Angle de départ** en degrés : là où se trouve son premier point, compté dans le sens antihoraire depuis X (0, par défaut, le place le long de X).

## Une tour torsadée

Le grand classique : des planchers issus d’une série, chacun tourné un peu plus que celui du dessous, avec un effilement si vous le souhaitez, et des curseurs pour les étages, leur hauteur, la torsion et la largeur.


1. Cinq nœuds d’entrée : **Nombre entier** « Étages » (12), **Nombre** « Hauteur d’étage » (3,2 mètres), **Nombre** « Torsion totale » (90 degrés), **Nombre** « Largeur » (24 mètres), **Nombre** « Effilement » (0,7 : la taille du dernier étage, celle du bas valant 1).
2. **Série** « Niveaux » : Départ ← Hauteur d’étage, Pas ← Hauteur d’étage, Nombre ← une **Formule** `a - 1` d’Étages. Puis le nœud de l’outil **Nouveau niveau** : Altitude ← Niveaux, Hauteur ← Hauteur d’étage. Il crée un niveau à chaque altitude au-dessus du sol. Un nouveau projet possède déjà son niveau à l’altitude 0, qui porte le premier plancher : un nœud **Niveaux**, un nœud **Comparer** (ses altitudes `=` 0) et un **Filtrer** le sélectionnent, et **Joindre des listes** le place avant les nouveaux niveaux.
3. **Rectangle** : Largeur et Profondeur ← Largeur. **Centre** ← le Contour du rectangle : le point autour duquel tournent les planchers.
4. Les rotations : une **Formule** `a / max(b - 1, 1)`, a ← Torsion totale, b ← Étages (le dernier étage effectue toute la torsion) ; une **Série** « Rotations » : Départ 0, Pas ← Formule, Nombre ← Étages.
5. Les tailles : une **Formule** `(a - 1) / max(b - 1, 1)`, a ← Effilement, b ← Étages ; une **Série** « Tailles » : Départ 1, Pas ← Formule, Nombre ← Étages.
6. **Mettre à l’échelle** : Points ou polyligne ← le Contour du rectangle, Centre ← Centre, Facteur ← Tailles. Puis **Pivoter** : Points ou polyligne ← Mettre à l’échelle, Centre ← Centre, Angle ← Rotations : un contour par étage, chacun tourné et mis à l’échelle.
7. Le nœud de l’outil **Plancher** : Points ← Pivoter, Niveau ← les niveaux joints. Un plancher sur chaque niveau, le premier au rez-de-chaussée.
8. Des poteaux, si vous voulez : un **Mettre à l’échelle** de Facteur 0,85 des contours tournés autour du Centre, les Points de ses **Sommets** dans le Point d’un **Poteau**, Niveau ← les niveaux joints, Rotation ← Rotations.

Faites-en un outil (**Afficher dans Mes outils**), donnez aux cinq entrées un minimum et un maximum, et les curseurs de la palette font tourner et effilent la tour à mesure que vous les faites glisser ; **Générer** crée les niveaux, planchers et poteaux en une étape d’annulation. Trente étages avec leurs poteaux s’affichent en aperçu en environ un tiers de seconde.

## Exemples

**Nouveau depuis un exemple…**, à côté de **Nouveau graphe** (et sur le panneau vide), liste les graphes fournis avec Lapin, chacun accompagné d’une ligne décrivant ce qu’il crée. Choisissez-en un : une copie est enregistrée dans le projet, sous un nom encore libre, et s’ouvre sur le canevas, ajustée : modifiez-la, appuyez sur **Générer**, ou ouvrez sa palette. La copie est à vous ; l’exemple lui-même ne change jamais, et le projet appartient à l’hôte comme tout graphe.

- **Tour vrillée** : celui ci-dessus, prêt à l’emploi : étages, hauteur, torsion, largeur et effilement en curseurs ; il crée les niveaux, un plancher sur chacun et quatre poteaux par plancher, le premier plancher sur le rez-de-chaussée du projet.
- **Poteaux sur une grille** : une **Grille de points** vers un **Poteau** ; le nombre de poteaux dans chaque sens et leur entraxe en curseurs.
- **Murs autour d’un rectangle** : les **Sommets** d’un **Rectangle** vers le Départ et la Fin d’un **Mur** ; largeur et profondeur en curseurs.

## Lire le modèle

Le groupe **Modèle** lit les éléments que vous choisissez (**Éléments choisis** et **Utiliser la sélection**, ou **Éléments d'une classe**) comme références. Chaque nœud prend un élément ou une liste d’éléments ; un élément du mauvais type échoue sur son propre poste et indique pourquoi, les autres sont lus. Le modèle est lu dans son état actuel : déplacez un mur et l’aperçu de ce que le graphe en déduit se déplace aussi. Les courbes arrivent sous forme de points selon la même règle que toute courbe dans Lapin (aucune corde à plus d’un millimètre de la courbe).

- **Axe** : l’axe d’un mur (y compris courbe), d’une poutre, d’une semelle filante ou d’un garde-corps, ou chaque axe d’un quadrillage, sous forme de polyligne, avec son **Départ** et sa **Fin**. Celui d’un mur est à sa base, celui d’une poutre à son sommet.
- **Contour** : le contour fermé d’un plancher, d’une pièce, d’une toiture ou d’une zone de site (une plantation), à son niveau, et ses **Sommets**.
- **Emplacement** : l’endroit où se trouvent un poteau, une semelle isolée, un meuble, une porte ou une fenêtre, et sa **Rotation** en degrés. Une porte ou une fenêtre se trouve sur l’axe de son mur, à son appui.
- **Boîte englobante** : la boîte entourant le corps de tout élément tel que Lapin le construit : ses coins inférieur et supérieur, son centre, sa taille selon X et Y et sa hauteur.
- **Géométrie du dessin** : une ligne, polyligne, rectangle, arc ou cercle tracé avec les outils de dessin, ou les traits d’un DXF importé, dans le modèle : à l’altitude de sa vue (celle d’un plan à la cote de son niveau), arcs et cercles sous forme de points. Il fournit la **Ligne**, ses **Points**, **Départ**, **Fin** et le **Centre** d’un arc ou d’un cercle. Sélectionnez les formes dans le plan, appuyez sur **Utiliser la sélection** sur un nœud Éléments choisis et reliez-le : une polyligne dessinée dans **Sommets**, puis les départs et fins de ses segments dans un **Mur**, crée un mur le long de chaque côté ; une ligne dessinée dans **Diviser la ligne**, puis dans un **Poteau**, place des poteaux à ses points de division.

## Un graphe comme outil

Un graphe peut devenir un outil à part entière : ses entrées deviennent les champs d’une petite **palette** qui le calcule et le génère sans le canevas, aussi bien dans l’application de bureau que dans Lapin pour le navigateur.

![La rangée de murs en tant qu’outil : sa palette, avec le nombre et la hauteur des murs, les murs créés et l’aperçu fantôme dans le plan](shots/graphs-palette.webp)

- **En faire un outil** : cliquez sur un espace vide du canevas, et sous **Le graphe comme outil** dans l’inspecteur cochez **Afficher dans Mes outils**. Son bouton va dans **Mes outils**, dans le groupe **Graphes** sauf si vous en nommez un autre, avec le nom que vous lui donnez (celui du graphe sinon), une icône (`wall`, `grid`, `star`… ou une lettre) et une info-bulle. Le bouton de palette au-dessus du canevas ouvre également la palette.
- **Les champs** sont les nœuds d’entrée du graphe : **Nombre** (avec son unité, mètres ou degrés ; avec un **Minimum** et un **Maximum**, il reçoit un curseur), **Nombre entier**, **Texte**, **Oui ou non**, **Choix**, **Éléments choisis** (avec **Utiliser la sélection**), **Niveau** (celui de la vue, sauf si un autre est choisi) et **Un type** (un type de mur, un type de plancher… pour le Type d’un outil). Sélectionnez un nœud d’entrée et réglez, sous **Dans la palette**, s’il s’y affiche, son libellé, son **Ordre** (ceux qui n’en ont pas suivent, de haut en bas comme sur le canevas), ainsi que le minimum, le maximum et le pas d’un nombre.
- **Ce qu’il produit** : chaque nœud **Voir la valeur** affiche sa valeur dans la palette, sous les champs ; cochez **Afficher ses valeurs dans la palette** sur tout autre nœud (un **Compter** des murs créés, une **Somme** de longueurs) pour l’afficher aussi. Une liste affiche ses premiers éléments et le total, une liste de listes un petit tableau.
- **L’utiliser** : modifiez un champ et l’aperçu fantôme suit aussitôt, sans toucher au modèle. Relâchez-le (lâchez le curseur, appuyez sur **Enter**, cochez une case, choisissez) et la valeur est écrite dans le graphe : une étape d’annulation, et le canevas la reflète aussi. **Générer** crée ce que montre l’aperçu fantôme, en une étape d’annulation.

- **Valeurs de la palette**, sous **Le graphe comme outil**, indique à qui appartiennent les valeurs :
  - **Partagées** (par défaut) : ce que vous validez dans la palette est écrit dans le graphe, comme ci-dessus. Les valeurs appartiennent au graphe, enregistrées avec le projet : un collègue qui l’ouvre obtient le même outil, les mêmes champs et les dernières valeurs utilisées.
  - **Propres à chaque utilisateur** : les valeurs du graphe ne sont que les valeurs par défaut. Ce que vous modifiez dans la palette est conservé sur votre ordinateur, pour ce projet et ce graphe, et n’est jamais écrit dans le graphe ; un collègue voit les valeurs du graphe, ou les siennes. Un petit point à côté d’un champ signale une de vos valeurs qui diffère de celle du graphe. L’aperçu fantôme et **Générer** utilisent vos valeurs, et Générer ne crée que les éléments : le graphe reste tel quel, et l’étape d’annulation reste « Générer le graphe ». **Revenir aux valeurs du graphe** oublie les vôtres ; **Enregistrer comme valeurs du graphe** les écrit dans le graphe pour tout le monde, en une étape d’annulation. Une de vos valeurs qui ne convient plus (son nœud d’entrée supprimé ou modifié, un choix qui n’est plus proposé, un nombre hors de son minimum et maximum, un niveau ou un type disparu) cède la place à celle du graphe.

Dans une session partagée, les invités n’ont pas de palette, pas plus qu’ils n’ont de graphe.

## Groupes

Sélectionnez des nœuds et appuyez sur **G** (ou sur le bouton de groupe dans le coin du canevas) pour les regrouper en un seul nœud : un **groupe**. Ses entrées sont les fils qui arrivaient de l’extérieur vers ces nœuds, ses sorties ceux qui en partaient ; le graphe donne exactement le même résultat. Sélectionnez le groupe et appuyez sur **Dégrouper** dans l’inspecteur pour retrouver ses nœuds, là où se trouve le groupe. Les nœuds d’entrée à l’intérieur d’un groupe restent des champs de la palette.

## Erreurs

Un nœud qui échoue devient rouge et explique pourquoi dans l’inspecteur (et au survol) : un mur de longueur nulle, une division par zéro. Les nœuds suivants indiquent quelle entrée n’a rien reçu ; le reste du graphe continue d’être évalué. Lorsque seuls certains éléments d’une liste échouent, le nœud devient ambre et indique combien.

## Messages

Sous le canevas, une bande appelée Messages liste ce que la dernière évaluation a trouvé : chaque nœud qui a échoué ou émis un avertissement, avec son nom et la raison ; les nœuds restés sans données à traiter parce qu’une entrée en amont a échoué ; les limites atteintes par le graphe ; et une ligne indiquant combien de commandes ont été exécutées et en combien de temps. Ouvrez-la avec sa flèche, filtrez par Erreurs, Avertissements ou Tout, copiez les lignes en texte brut, ou effacez-les. Cliquez sur une ligne pour sélectionner son nœud et le centrer dans le canevas. Chaque évaluation remplace les lignes de la précédente, de sorte que l’édition ne sature jamais la liste ; Générer ajoute sa propre ligne, le nombre d’éléments créés en une étape d’annulation, ou pourquoi il a refusé. Repliée, la bande tient sur une ligne avec le dernier message et le nombre d’erreurs. Sa hauteur et son état ouvert ou fermé sont mémorisés. Les invités n’ont pas de panneau Graphes, rien ne change donc pour eux.

## Générer

**Générer** crée ce que montre l’aperçu fantôme, en une étape d’annulation nommée **Générer le graphe**. Si l’un des nœuds d’outils échoue, rien n’est créé et Lapin indique quel nœud a échoué. Une fois généré, l’aperçu fantôme est masqué (l’œil le réaffiche).

![La rangée de murs générée : trois murs, une étape d’annulation](shots/graphs-baked.webp)

Générez de nouveau après une modification et le graphe crée de nouveaux éléments ; ceux créés auparavant restent tels quels (un graphe qui tient ses éléments à jour est prévu).

## Bon à savoir

- Un graphe n’exécute pas de code et ne peut ni lire ni écrire de fichiers : les outils qui importent, exportent ou ouvrent des projets ne sont pas proposés comme nœuds.
- Un graphe s’évalue pendant au plus 5 secondes et exécute au plus 2 000 commandes à la fois ; une liste contient au plus 10 000 éléments.
- Dans une session partagée, les graphes appartiennent à l’hôte, comme les scripts : un invité ne peut ni les ouvrir, ni les prévisualiser, ni les générer, ni les renommer ou les supprimer ; son panneau Graphes le lui indique.
