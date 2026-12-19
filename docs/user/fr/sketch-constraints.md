---
title: Contraintes d’esquisse
order: 88
summary: Maintenez ensemble les formes d’une esquisse grâce aux contraintes (horizontale, tangente, égale, fixe…) et aux cotes, voyez combien de degrés de liberté il reste, et laissez une cote modifiée piloter le solide construit à partir d’elle.
---

## Ce que sont les contraintes

Une esquisse est l’ensemble des formes dessinées sur une vue : un plan, une coupe, une élévation ou un plan de référence. Une **contrainte** est une règle portant sur ces formes qui reste vraie pendant que vous éditez : *ce côté est horizontal*, *ces deux-là sont égaux*, *ce point repose sur ce cercle*. Une **cote** est une contrainte accompagnée d’un nombre : *ce côté mesure 4 m*. L’esquisse est résolue par le moteur à chaque modification, si bien que ce que les règles lient ensemble bouge ensemble, et qu’un solide, un balayage ou une pièce construite depuis l’esquisse suit.

Les contraintes appartiennent à l’esquisse et sont enregistrées avec le projet. Elles ne sont pas écrites en IFC ; les formes, telles que résolues, le sont.

## Les outils de contraintes

**Studio → Contraintes**, ainsi que le même groupe sur l’onglet **Dessin**, propose un outil par type, dans deux listes : **Géométriques** ▾ et **Dimensions** ▾ ; leurs lettres (`CNC`, `CNH`…) les lancent comme auparavant. Chacun demande dans la vue ce dont il a besoin : cliquez sur un point, une arête, un cercle ou un arc. La partie sous le curseur s’éclaire et s’affiche (*sommet*, *début*, *fin*, *centre*, *arête*, *courbe*), avec les mêmes accrochages qu’en dessin. Une fois les sélections faites, la contrainte est créée et l’outil reste actif pour la suivante ; **Esc** y met fin.

![Un outil éclaire l’arête sous le curseur et la nomme](shots/sketch-constraints-pick.webp)

![Le groupe Contraintes de l’onglet Studio](shots/sketch-constraints-ribbon.webp)

| Outil | Ce que vous sélectionnez | Résultat |
|---|---|---|
| Coïncident | deux points | un seul point |
| Point sur objet | un point, puis une ligne, un cercle ou un arc | le point reste dessus |
| Horizontale, Verticale | une ligne, ou deux points | horizontal, vertical |
| Parallèle, Perpendiculaire | deux lignes | |
| Tangente | une ligne et un arc, deux arcs, ou deux extrémités (un côté en arc d’une polyligne compte comme un arc ici, ainsi que pour Égale, Point sur objet, Rayon et Diamètre) | se touchent sans se croiser |
| Égale | deux lignes, ou deux cercles ou arcs | même longueur ou même rayon |
| Symétrique | deux points, puis une ligne ou un point | symétriques par rapport à cet élément |
| Point milieu | un point, puis une ligne | en son milieu |
| Fixe | un point, une ligne, un cercle ou toute une polyligne | maintenu à sa place |

Si le second clic peut être interprété de plusieurs façons (deux formes se rejoignent à un angle), le clic désigne la partie qui convient sur la première forme ; cliquez encore sur l’autre pour la choisir. Une sélection qui ne permet pas de créer la contrainte est refusée sur la ligne de commande, avec ce qui est attendu.

Taper une commande fonctionne aussi : `CNHORIZONTAL`, `CNFIX`, `CDIM`… figurent dans l’info-bulle de chaque outil.

Le groupe contient aussi **Rendre pilotante**, **Rendre pilotée**, **EQ** et **Enregistrer les contraintes** (ci-dessous). Ils fonctionnent de la même manière sur les dessins d’un plan, d’une coupe, d’une élévation ou d’un plan de référence, sur une esquisse sur face en 3D et dans l’esquisse d’une pièce :

| Où | Contraintes | Cotes pilotantes | Formules | EQ | Fixe |
|---|---|---|---|---|---|
| Dessins d’un plan, d’une coupe, d’une élévation ou d’un plan de référence | conservées | oui | nombres | conservé (Égale sur la chaîne) | oui |
| Esquisse sur une face en 3D | conservées | oui | nombres | conservé | oui |
| Esquisse d’une pièce | conservées dans la pièce | oui | les paramètres de la pièce (`=W/2`) | conservé | oui |
| Tableaux de contour, d’escalier et de profil de mur | aident pendant le dessin, abandonnées à Terminer | oui | non | oui | oui |

![Le groupe Contraintes sur l’onglet Dessin](shots/sketch-constraints-draft-ribbon.webp)

## Une cote de dessin qui pilote

Une cote tracée avec les outils de Dessin (`DIMLINEAR`, `DIMALIGNED`) dont les deux extrémités s’appuient sur des points dessinés (les extrémités d’une ligne, les sommets d’une polyligne) peut devenir une cote de l’esquisse : sélectionnez-la et cliquez sur **Rendre pilotante** (aussi au clic droit, ou tapez `DRIVING` et choisissez-la). Elle devient la cote pilotante de l’esquisse avec la valeur qu’elle mesure, dessinée là où elle se trouvait (les cotes horizontales et verticales le restent) ; double-cliquez sur sa valeur pour la modifier, et la forme suit. Une cote posée sur un mur ou un autre élément reste celle de l’élément.

Sélectionnez une cote d’esquisse et cliquez sur **Rendre pilotée** (ou **D**, ou le badge **D** à côté d’elle) : une cote issue d’une cote de dessin redevient cette cote de dessin, mesurant le même objet qu’avant ; toute autre devient une cote de référence, affichée entre parenthèses. **D** sur une cote pilotée la rend à nouveau pilotante à la valeur qu’elle mesure. Chaque opération forme une seule étape d’annulation.

![Une cote de dessin rendue pilotante, réglée sur 3 m](shots/sketch-constraints-driving.webp)

## EQ dans une esquisse

**EQ** sur une chaîne de cotes de dessin dont chaque point s’appuie sur des points dessinés (le clic droit **EQ : espacer également**, le bouton **EQ** ou `EQ` avec la chaîne sélectionnée) répartit également ses points, ses extrémités restant fixes, et les maintient ainsi : l’esquisse reçoit une contrainte Égale sur chaque triplet de points consécutifs, mesurée le long de la chaîne, et toute modification ultérieure conserve cet espacement. **EQ : afficher les valeurs** les retire. Sur une chaîne posée sur des murs ou d’autres éléments, EQ les espace une fois, comme avant. Sans chaîne sélectionnée, **EQ** est l’outil Égale : deux lignes, ou deux cercles ou arcs, maintenus de même longueur ou de même rayon.

## Cotes

**Dimension** est l’outil intelligent : ce que vous sélectionnez détermine ce qu’il mesure. Deux points, ou un point et une ligne : la distance. Une ligne : sa longueur (appuyez sur **Entrée**), ou une seconde ligne pour l’angle entre elles. Un cercle ou un arc : son rayon. Saisissez ensuite la valeur :

- un nombre, avec son unité si vous le souhaitez (`4 m`, `250 mm`, `45°`) ;
- `=formule`, dans les paramètres de la pièce dont la recette utilise l’esquisse (`=W / 2`) ;
- `Nom = valeur` (`Slot = 400`), dans l’esquisse d’une pièce de l’Éditeur de pièces : la pièce reçoit un paramètre de ce nom avec cette valeur, et la cote lui est liée, en une seule étape d’annulation. Si la pièce possède déjà un paramètre de ce nom, il prend la valeur ;
- **Entrée** pour conserver la taille actuelle de la forme ;
- `Driven`, pour une **référence** : elle mesure et ne pilote pas.

Des mots-clés après une sélection changent le type : `X` et `Y` pour la distance horizontale ou verticale, `D` pour le diamètre. **Distance horizontale**, **Distance verticale**, **Rayon**, **Diamètre** et **Angle** sont le même outil spécialisé chacun pour un type.

Une cote est dessinée comme une cote de dessin, avec sa valeur. Une cote **pilotée** est entre parenthèses et en tirets. La cote d’une formule affiche sa valeur, et sa formule au survol. Les angles sont signés, dans le sens antihoraire, en degrés.

## Glyphes, sélection et édition

Chaque autre contrainte porte un petit glyphe près de ce qu’elle maintient : **H**, **V**, **∥**, **⊥**, un cadenas pour fixe, et des pictogrammes pour coïncident, point sur objet, tangente et symétrique. Des glyphes regroupés s’écartent en éventail pour qu’aucun n’en cache un autre.

- Cliquez sur un glyphe ou une cote pour le sélectionner (Maj ajoute à la sélection) ; **Suppr** supprime la sélection, en une seule étape d’annulation.
- **Double-cliquez** sur une cote pour modifier sa valeur sur place, dans le champ qui s’ouvre : un nombre ou `=formule`. Une cote pilotée devient pilotante dès que vous lui donnez une valeur, à moins que cela ne surcontraigne l’esquisse.
- **Faites glisser** une cote par sa valeur ou sa ligne pour la placer : elle suit le curseur et reste là où vous la relâchez, en une seule étape d’annulation. Une cote que vous n’avez pas placée se tient à l’extérieur de ses formes, du côté opposé. Une cote placée garde sa position par rapport à ce qu’elle mesure, et se déplace, pivote et se reflète avec ses formes.
- Une cote que vous avez placée peut revenir : sélectionnez-la et appuyez sur **A**, ou cliquez sur le petit bouton **A** à côté de sa valeur (*Position automatique*) ; elle reprend sa place à l’extérieur de ses formes, en une seule étape d’annulation.
- L’œil sur la pastille en bas masque les contraintes dans cette vue, et les réaffiche. Ce réglage est mémorisé pour la vue.

![Une cote modifiée sur place](shots/sketch-constraints-edit.webp)

## Degré de liberté de l’esquisse

Une pastille en bas de la vue indique ce qu’a trouvé le solveur, tant que la vue contient des contraintes ou qu’un outil de contrainte est actif :

- **N degrés de liberté** : l’esquisse peut encore bouger ou changer de N façons. Les formes qui peuvent encore bouger sont bleues, et leurs points libres portent un point bleu.
- **Entièrement contrainte** : rien ne bouge. Les formes sont tracées à l’encre.
- **Contraintes en conflit** : deux règles ne peuvent être vraies en même temps. Les formes et glyphes concernés sont rouges, et la dernière contrainte tentée a été refusée avec un message qui les nomme.
- **Contraintes redondantes** : une règle qu’une autre rend déjà vraie ; son glyphe est ambre. Elle ne gêne pas et peut être supprimée.

![L’esquisse après Horizontale et Verticale : il reste quatre degrés de liberté, et ses formes libres sont bleues](shots/sketch-constraints-free.webp)

![La pastille](shots/sketch-constraints-chip.webp)

![Entièrement contrainte : les glyphes, les deux cotes et la pastille](shots/sketch-constraints-fixed.webp)

Dans le navigateur de l’Éditeur de pièces (**Studio → Pièces → Éditeur de pièces**), chaque esquisse affiche son nombre de contraintes et les mêmes mentions.

## Une cote pilote le solide

Modifiez une cote et l’esquisse suit, tout comme ce qui est construit à partir d’elle : ici la largeur passe de 4 m à 6 m, et le bloc extrudé avec elle.

![La même esquisse, large de 6 m](shots/sketch-constraints-wide.webp)

![Le solide construit à partir d’elle](shots/sketch-constraints-3d.webp)

## Glissement

Faites glisser un point d’une forme contrainte par sa poignée : le reste de l’esquisse suit les règles pendant que vous bougez, affiché en direct au glissement, et le résultat forme une seule étape d’annulation au relâchement. Si les règles ne permettent pas à ce point d’aller là (un point fixe, une cote qui serait rompue), le glissement s’affiche en rouge avec le motif et est refusé. Les autres éditions (déplacer, ajuster, prolonger, décaler, raccord) sont résolues de la même façon. Une règle qui ne peut pas suivre une modification (sa forme a été coupée) est retirée avec un avis précisant laquelle et pourquoi ; elle n’est jamais gardée fausse.

**Glissement libre** : maintenez **Alt** pendant le glissement d’un point et le déplacement se fait même là où les règles le refuseraient. Les règles sur son chemin sont supprimées (l’aperçu les nomme : *Glissement libre supprime : distance, fixe*), et un avis indique lesquelles ; les autres tiennent toujours, si bien que le reste de l’esquisse garde sa forme. Un seul **Annuler** rétablit le point et les règles.

## Contraintes en dessinant

Dans une esquisse (une vue dont les formes construisent un solide Studio, une vue qui comporte déjà des contraintes, l’esquisse d’une pièce, ou lorsque vous dessinez avec un rôle tel que *profil*), ce que l’inférence détecte au clic est conservé en tant que contraintes, activé par défaut. En dessin courant (un plan, une coupe ou une élévation qui n’est pas encore une esquisse), c’est désactivé par défaut afin qu’un dessin CAO ne se remplisse pas de contraintes : activez **Enregistrer les contraintes** (dans le groupe Contraintes, ou le commutateur **CNSTR** de la ligne de commande) pour les conserver là aussi. Le commutateur est lu pour la vue sur laquelle vous dessinez : celui d’une esquisse et celui du dessin courant sont distincts. Ce qui est conservé :

- un accrochage **extrémité** ou **centre** rend le point coïncident avec lui ; un accrochage **milieu** en fait le point milieu de cette arête ; **sur l’arête**, **quadrant** et **intersection** posent le point sur l’objet ; **perpendiculaire** le pose sur l’arête et rend le côté perpendiculaire à celle-ci ;
- un côté tracé le long de la ligne **ortho** ou **polaire** est horizontal ou vertical ;
- une ligne tracée près d’une autre ligne dessinée, dans une direction à quelques degrés près de celle-ci, s’y verrouille et affiche une indication **Parallèle** : les deux côtés sont rendus parallèles. Une ligne commencée sur un arc ou un cercle et tracée le long de sa tangente, ou se terminant là où elle en effleurerait un, affiche une indication **Tangente** et lui est rendue tangente (bout à bout lorsqu’elle part d’une extrémité de l’arc). Ni l’un ni l’autre n’est proposé lorsque l’ortho est actif ;
- une longueur ou un angle saisi devient une cote pilotante ; un rayon saisi un rayon ; un rectangle saisi sous la forme `@largeur,hauteur` conserve les deux dimensions comme distances pilotantes ;
- **Arc → Tangent** (ou Entrée à la première invite) repart de l’extrémité de la dernière ligne ou du dernier arc dessiné : seul le point final est demandé, la tangente de départ est affichée, et le raccord est rendu coïncident et tangent bout à bout ;
- une règle refusée par le solveur pendant que vous dessinez est écartée du dessin, sans empêcher la forme, et un avis précise laquelle et pourquoi (*2 contraintes écartées : horizontale — …*) ;
- un rectangle est formé de deux côtés horizontaux et deux verticaux, et une ligne commencée là où la précédente s’est terminée lui est jointe.

Maintenez **Ctrl** (⌘ sur Mac) lors d’un clic pour poser ce point sans contraintes. Le commutateur **CNSTR** dans la ligne de commande (Enregistrer les contraintes) l’active et le désactive pour l’endroit où vous dessinez. La forme et ses contraintes forment une seule étape : un seul **Annuler** retire les deux. Une contrainte qui entrerait en conflit avec l’esquisse est laissée de côté ; la forme est dessinée tout de même.

![Une ligne tracée depuis le coin le long de la ligne ortho](shots/sketch-constraints-drawing.webp)

## Aller plus loin

La page Pièces explique comment une esquisse devient une pièce avec des paramètres, qu’utilisent les formules des cotes.
