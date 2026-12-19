---
title: Règles
order: 53
summary: Les limites et choix à partir desquels les outils de Lapin proposent, conservés comme des données que vous pouvez lire et modifier — limites d’escalier, aciers d’armature, diamètres et crochets, pentes minimales de toiture, classes de boulons, coefficients de charge et charges d’exploitation ; un pack pour votre pays ; vérifié sur le projet, jamais imposé.
---

Les outils de Lapin travaillent à partir de nombres : la hauteur maximale d’une marche, les aciers dont une barre peut être faite, la pente minimale d’une couverture de toiture. **Gérer → Paramètres du projet… → Règles…** affiche ces nombres sous forme de tableaux, afin que vous puissiez les consulter, les adapter à la norme de votre pays ou aux usages de votre bureau, et les conserver avec le projet.

![Gérer → Paramètres du projet… → Règles](shots/rules-dialog.webp)

> Chaque valeur dans Règles est **indicative**. Celles livrées par Lapin sont rédigées par Lapin, non reprises d’un recueil normatif ; celles que vous réglez sont les vôtres. Vérifiez-les par rapport à la norme en vigueur avant de vous y fier.

## Rien n’est refusé

Une règle est une proposition. L’outil Escalier vise la hauteur de marche qu’indiquent les règles, une nouvelle barre prend l’acier qu’elles listent, une toiture sous la pente minimale de sa couverture fait l’objet d’un avertissement. Vous pouvez toujours dessiner ce que vous voulez : les outils proposent et avertissent, ils ne refusent jamais.

## Les packs

Un **pack** est un ensemble de règles, doté d’un nom : toutes les règles, ou seulement certaines (ce qu’il omet provient des packs en dessous, puis de ceux de Lapin).

- **Romania (indicative)** est le pack propre à Lapin, marqué *Lapin, indicatif*. Il contient les valeurs que les outils ont toujours utilisées (STAS 2965 et NP 063 pour les escaliers, SR EN 1992-1-1 pour les barres). Il est en lecture seule : **Dupliquer** en crée une copie dans le projet pour la modifier.
- **Ce projet** liste les packs que vous avez créés. Ils voyagent dans le fichier du projet.

Choisissez un pack dans la liste de gauche pour le voir. **Utiliser dans ce projet** en fait celui que lisent les outils (*En cours d’utilisation* le signale). **Dupliquer** copie le pack affiché, **Supprimer** retire l’un des vôtres (le projet revient à celui de Lapin s’il était utilisé), et le **Nom** et la **Description** de vos propres packs peuvent être modifiés, avec ce que le pack dit de lui-même : son **Pays**, l’**Édition des règles** d’où ont été tirées ses valeurs (les règles évoluent : un pack nomme celle qu’il suit), sa **Langue** (un code à deux lettres tel que sv) et ses **Sources, une par ligne**. Elles voyagent avec le pack dans son fichier.

**Exporter…** écrit le pack en fichier `.lapinrules` et **Importer…** en relit un comme pack du projet : c’est ainsi que les règles d’une agence, ou d’un collègue, voyagent entre projets.

## Plusieurs packs à la fois

Un projet peut lire plusieurs packs empilés l’un sur l’autre : le pack d’un pays en bas, celui d’une agence par-dessus, et les valeurs de Lapin en dessous de tous. Chaque valeur provient du pack le plus haut qui la définit, puis de ceux en dessous, puis de Lapin. Ainsi, un pack n’a pas besoin de tout contenir : un pack d’agence qui ne modifie que la hauteur de marche des escaliers résidentiels laisse toutes les autres valeurs aux packs situés en dessous.

**Packs lus par ce projet** liste la pile, le plus haut en premier. **Empiler au sommet** place le pack affiché au-dessus de ceux que lit le projet ; les flèches déplacent un pack vers le haut ou vers le bas, et × le retire de la pile (le pack reste dans le projet). **Utiliser dans ce projet** fait du pack affiché le seul que lit le projet. Chaque modification est une étape d’annulation.

**D’où vient chaque valeur** affiche, pour l’onglet ouvert, chaque valeur telle que le projet la lit et le pack dont elle provient (*Valeurs de Lapin* lorsqu’aucun pack ne la donne). Un de vos packs qui contient un onglet peut l’abandonner avec **Laisser aux packs du dessous** : ses valeurs proviennent alors des packs situés en dessous.

![Deux packs empilés et l’origine de chaque valeur](shots/rules-stack.webp)

## Ce que contient un pack

Un onglet pour chaque partie du pack que lisent les modules du projet :

- **Escaliers.** Une colonne pour chaque **Jeu d’escalier** (résidentiel, public, entrée et rampe, et les jeux que vous ajoutez avec **Nom du nouveau jeu**) : la hauteur de marche, le giron et le pas (2 hauteurs + un giron), chacun avec sa valeur minimale, visée et maximale, la largeur minimale, l’échappée, le nombre minimal et maximal de marches dans une volée et la pente la plus raide. Une valeur minimale supérieure à son maximum est refusée, avec un message. Un type d’escalier choisit son jeu dans son onglet **Règles** (voir [Escaliers](stairs.md)).
- **Armatures.** Les **Aciers proposés** et l’**Acier d’une nouvelle barre** ; pour chaque acier son propre **Symbole**, **fyk** et **Ductilité** (un acier muni d’un symbole écrit ses barres avec celui-ci, de sorte que `4-RB9` et `4-DB16` cohabitent dans un même projet, le reste de l’étiquette suivant la notation ; son fyk est ce que prennent les vérifications béton lorsque les valeurs de calcul indiquent *fyk d’après l’acier des barres* ; vide : le symbole de la notation, le fyk de Lapin pour ses propres aciers), les **Diamètres proposés**, le **Mandrin** (le diamètre de cintrage, un multiple de Ø par diamètre de barre) et les **Crochets** (le retour droit, un multiple de Ø selon l’angle du crochet), ainsi que la **Longueur droite minimale du crochet**. Les listes Acier et Diamètre des outils d’armature et des Propriétés sont celles-ci ; une nouvelle barre prend d’ici l’acier, les retours de crochet et, lorsque le mandrin diffère de celui de Lapin, le rayon de cintrage (voir [Armatures simples](rebar.md)).

![Symbole, fyk et ductilité propres à un acier](shots/rules-steels.webp)

- **Toitures.** La **Pente minimale** de chaque **Couverture** : une toiture en dessous fait l’objet d’un avertissement, car elle risque de ne pas évacuer l’eau.
- **Charges.** Les **jeux de coefficients** que lisent les combinaisons de charges (voir [Charges](loads.md)) : `en` de Lapin (EN 1990 Annexe A1, valeurs recommandées) et `cr0` (CR 0-2012), ainsi que les jeux que vous ajoutez avec **Nom du nouveau jeu** (chacun démarré depuis celui affiché). Pour le jeu choisi : son **Libellé**, γG,sup, γG,inf, γQ, ξ et l’**Expression** (6.10, ou 6.10a et 6.10b) avec laquelle démarre un projet ; **γd par classe de sécurité**, pour les règlements qui placent la classe de sécurité du côté des charges (γd multiplie les actions défavorables des combinaisons ultimes ; sans classe, γd vaut 1) ; **ψ de la neige selon s0,k du site**, pour les règlements qui donnent le ψ de la neige selon la charge de neige (sans zone : le ψ du tableau ; avec zones, le s0,k du site prend la dernière zone qu’il atteint) ; **ψ par catégorie** ; et les **Charges d’exploitation, qk** de chaque catégorie d’usage. Un projet choisit son jeu et sa classe de sécurité dans Charges → Combinaisons. Les deux jeux de Lapin contiennent exactement les valeurs que les combinaisons ont toujours utilisées, si bien qu’un projet donne les mêmes combinaisons avec le pack de Lapin qu’avec sa copie.

  Lorsque vos règles écrivent leurs combinaisons sous forme de liste plutôt que selon l’expression de l’EN 1990 (un facteur sur chaque groupe d’actions, tel que 1.5 (DL + LL) et 1.2 (DL + LL + WL)), saisissez-les dans **Combinaisons listées**, une par ligne : `name | G=1.5 Q=1.5`, ou `name | sls-characteristic | G=1 Q=1` pour une combinaison de service. G représente les actions permanentes, Q les charges d’exploitation, S la neige, W le vent ; un groupe qu’une ligne ne nomme pas n’y participe pas. Un jeu comportant une liste fabrique ses combinaisons ultimes à partir de la liste (une pour chaque direction du vent ou cas de neige), et non à partir de l’expression et des γ ; sans lignes de service, celles-ci restent fabriquées à partir des ψ. Les combinaisons sismiques restent propres au projet.

![Combinaisons listées dans un jeu](shots/rules-combinations.webp)

![L’onglet Charges d’un pack](shots/rules-loads.webp)

- **Climat.** Une liste de régions, pour la Suède le kommun, pour un autre pays son département ou sa localité : **Les régions sont** les nomme (Kommun, Département), et chaque ligne donne pour une région son **sk** (la charge caractéristique de neige au sol, kN/m²) et **vb,0** (la vitesse de référence du vent, m/s ; qb = ½ · 1,25 kg/m³ · vb,0² est affiché à côté) ou, lorsque vos règles donnent la pression, son **qb** (kN/m²). Ajoutez une région avec **Nom de la nouvelle région**, ou **Coller une liste…** de lignes copiées depuis un tableur (nom, sk, vb,0, les colonnes séparées par des tabulations ou des points-virgules ; une ligne d’en-tête est ignorée, une région déjà listée prend les valeurs collées). Un projet choisit sa région dans Charges → Neige et vent (voir [Charges](loads.md)). Le pack propre à Lapin ne liste aucune région.

![L’onglet Climat d’un pack](shots/rules-climate.webp)

- **Accessibilité.** La largeur libre minimale d’une porte (à l’intérieur de son dormant, telle que ses étiquettes écrivent `{clearWidth}`), la largeur minimale d’un couloir (une pièce des fonctions que nomme **Les couloirs sont des pièces des fonctions**, Circulation par défaut, à son point le plus étroit, aux finitions), le **Cercle de giration, diamètre** que doit pouvoir contenir une pièce des fonctions nommées (séjours, chambres, cuisines, salles de bains, WC et couloirs par défaut), et si les **Rampes** sont vérifiées par rapport au jeu rampe des escaliers (sa pente la plus raide et sa largeur minimale, afin que la limite ne soit écrite qu’une fois). Une valeur vide n’est pas vérifiée : le pack propre à Lapin ne vérifie rien de tout cela, si bien que le contrôle d’un projet reste tel quel tant que les valeurs d’un pack ne disent pas le contraire.

![L’onglet Accessibilité d’un pack](shots/rules-accessibility.webp)

- **Chemins d’évacuation.** Ce que votre règlement incendie impose sur les sorties et largeurs (étape 1 des chemins d’évacuation : capacités, aucun chemin encore tracé). **Occupants par fonction de pièce** : la surface de plancher occupée par une personne (m² par personne) ou un effectif fixe, selon les fonctions des pièces ; ajoutez une fonction, ou **Coller une liste…** (fonction, m² par personne, ou personnes dans une troisième colonne). **Largeurs** : la largeur libre dont les occupants ont besoin, par personne et par paliers (une largeur minimale jusqu’à un certain nombre de personnes, puis une largeur ajoutée par tranche entamée de personnes ; la plus grande des deux est retenue), la largeur libre minimale d’une porte d’évacuation, la largeur minimale d’un escalier protégé, le seuil de personnes à partir duquel les portes d’une pièce sont dimensionnées ensemble, et la hauteur libre minimale des portes d’une grande pièce. **Les sorties d’un étage** : la plus large considérée comme bloquée lorsqu’un étage en possède deux ou plus (l’option prudente par défaut tant que les chemins ne sont pas tracés), ou toutes comptées. **Distances** (mesurées à partir de l’étape 3) : le long de la ligne de marche, à une distance de garde des murs, ou en ligne droite × un facteur. **Les classes du bâtiment et leurs limites de parcours** : les classes de risque incendie et catégories de parcours que distingue votre règlement, et pour chaque classe (et catégorie) le parcours le plus long avec une seule issue, avec plusieurs, et le cul-de-sac le plus long. Le pack propre à Lapin n’en contient rien : rien n’est donc vérifié tant que votre pack ne l’indique pas. Un exemple de pack hongrois (OTSZ, indicatif, issu des valeurs d’un utilisateur : le tableau des largeurs, la porte de 900 mm, les portes de 1,95 m des pièces de plus de 50 personnes, les classes A–E) se trouve dans `docs/examples/escape-routes/` du dépôt de Lapin : importez-le et renseignez les ratios d’occupants et limites de parcours d’après le texte en vigueur.

- **Notation.** Les textes qu’écrivent les dessins et nomenclatures, pour un pays ou un bureau : le symbole des barres et comment une étiquette écrit la quantité (`4-DB16`), l’espacement (`@ 150 c/c`), les en-têtes d’une nomenclature, le signe d’un niveau. Les textes du pack se placent sous ceux du projet (le bloc **Notation** des paramètres d’armatures et de Niveaux : un préréglage ou un texte choisi là passe avant celui du pack ; un texte donné par le pack y est marqué *Issu des règles*). Chaque notation (Armatures, Niveaux…) affiche le **Préréglage** du pack et un champ pour chaque texte, avec les jetons qu’il lit : saisissez-y le texte propre au pack, ou laissez vide pour celui du préréglage ou de Lapin ; **Effacer cette notation** retire le préréglage et les textes du pack. Un texte nommant un jeton que sa notation ne lit pas est marqué d’un `{token} ?` rouge, et la vérification des règles le signale. **Reprendre la notation du projet** copie dans le pack ce que contient la notation du projet, ce qui vous permet aussi de régler la notation une fois là où vous la voyez dessinée, puis de la conserver dans le pack. Une formule fonctionne dans le texte d’un pack comme dans celui du projet : `{= if(steel == 'SR24', 'RB', 'DB')}{d}` écrit RB devant le diamètre d’une barre lisse et DB devant les autres. Le pack propre à Lapin n’en contient aucun.

![L’onglet Notation d’un pack](shots/rules-notation.webp)

- **Boulons.** Les classes de boulons qui peuvent être données à un assemblage métallique (4.6, 5.6, 8.8 et 10.9 de Lapin ; les vôtres, telles que A325 ou A490, ajoutées au pack). L’onglet liste les classes sous forme d’une colonne de noms : modifiez un nom sur place, **Retirer cette classe de la liste** avec le × (une classe reste toujours), ou saisissez une **Nouvelle classe** et appuyez sur Entrée ou **Ajouter la classe**. La liste des classes d’un assemblage métallique, dans ses propriétés et dans les assemblages de la halle, est cette liste (une classe qu’un assemblage possède déjà reste proposée pour celui-ci). Le pack propre à Lapin est en lecture seule : dupliquez-le pour modifier les classes.

## Vérifier le projet

**Vérifier le projet** liste ce que le projet contient qui diffère des règles en cours d’utilisation, groupé par module : un type d’escalier dont la hauteur de marche n’est pas celle du pack, une barre d’un acier que le pack ne propose pas, une toiture sous sa pente minimale, un assemblage métallique avec une classe de boulons qui manque au pack, et, lorsque l’onglet Accessibilité du pack l’indique, une porte plus étroite que sa largeur libre minimale, une rampe plus raide (ou plus étroite) que le jeu rampe, un couloir plus étroit que sa largeur minimale, une pièce qui ne peut pas contenir le cercle de giration, et, lorsque l’onglet Chemins d’évacuation du pack l’indique, un étage dont les sorties sont trop étroites pour ses occupants (ou qui n’en a aucune), une porte d’évacuation plus étroite que sa largeur minimale, les portes d’une grande pièce trop étroites ensemble ou trop basses, un escalier protégé trop étroit, une classe incendie de projet que le pack ne liste pas, et pour chaque étage vérifié une note précisant que l’accessibilité aux sorties et leur indépendance ne sont pas encore vérifiées. Cliquez sur une ligne pour sélectionner l’élément dont elle parle. La vérification ne modifie rien.

## Capacités d’évacuation

**Architecture → Pièce → Capacités d’évacuation…** affiche l’étape 1 des chemins d’évacuation pour tout le projet, calculée à partir des règles en cours d’utilisation à chaque ouverture (rien n’est stocké) :

- **Le bâtiment** : la **Classe incendie**, la **Catégorie de parcours** et les **Sprinklers** du projet, selon lesquels sont lues les limites de parcours des règles ; les limites pour cette classe s’affichent (elles sont vérifiées une fois les chemins tracés). Une classe que le pack ne liste pas est conservée, et Vérifier le projet le signale.
- **Étages** : les occupants de chaque étage (les pièces d’une fonction non listée affichées comme `+n ?`), ses sorties avec leurs largeurs libres, la largeur dont ses occupants ont besoin, ce que donnent les sorties (moins la plus large, lorsqu’elle est considérée comme bloquée) et si cela suffit.
- **Nomenclature des capacités d’évacuation** et **Nomenclature des effectifs** créent les deux tableaux en tant que nomenclatures (navigateur du projet, sous Nomenclatures), pour les feuilles et les exports.

Les données proviennent des propriétés des éléments, dans leur section **Évacuation**, chaque modification comptant pour une étape d’annulation : une porte est une **Sortie d’étage**, une **Sortie finale**, **Pas une porte d’évacuation** (celle d’un ascenseur, d’un placard : écartée des vérifications) ou une porte ordinaire sur le parcours, avec son passage libre affiché ; une pièce affiche ses occupants et d’où ils viennent, accepte un effectif propre (**Personnes, saisies**) et peut être une **Zone refuge** (un sas protégé, l’extérieur : elle ne compte personne) ; un escalier peut être un **Escalier protégé**. En IFC, une porte de sortie écrit `Pset_DoorCommon.FireExit`, un escalier protégé `Pset_StairCommon.FireExit`, une pièce son `Pset_SpaceOccupancyRequirements.OccupancyNumber`, et le jeu `Lapin_Egress` de Lapin la nature de la sortie et la zone refuge.

Savoir si chaque pièce atteint une sortie, les distances de parcours et les culs-de-sac viendront avec les étapes suivantes (docs/plan-escape-routes.md) ; d’ici là, la vérification indique que l’accessibilité aux sorties et leur indépendance ne sont pas vérifiées.

## Appliquer aux types d’escalier

Un type d’escalier conserve les règles avec lesquelles il a été créé, afin qu’une modification du pack ne déplace pas un escalier déjà dessiné. **Appliquer aux types d’escalier** copie les règles en cours d’utilisation dans chaque type d’escalier, chacun conservant son jeu, en une seule étape d’annulation. Lapin indique combien de types ont changé, ou que chacun suit déjà les règles.

![Vérifier le projet](shots/rules-check.webp)

## Un pack pour votre pays

Lapin livre un pack, celui de la Roumanie, et ses valeurs sont indicatives. Pour travailler selon les règles d’un autre pays, créez-en un pack. Les règles d’un pays peuvent venir en un seul pack ou en petites parties (charges, escaliers, armatures, notation…), chacune ne contenant que ses propres onglets, afin qu’un utilisateur empile les parties dont il a besoin :

1. **Dupliquez** *Romania (indicative)* et nommez la copie d’après le pays, la partie et l’édition, par exemple *India, loads (IS 875-2)*. Renseignez son **Pays**, l’**Édition des règles**, la **Langue** et les **Sources, une par ligne** (le règlement, son année, un lien).
2. Modifiez les onglets selon vos règles : les jeux d’escalier, de rampe et d’entrée, les aciers, diamètres et crochets, les pentes minimales de toiture, les classes de boulons, les charges (un jeu de coefficients à vous avec son γd par classe de sécurité et son ψ de neige selon s0,k, ou ses combinaisons listées ; les charges d’exploitation), le climat (sk et vb,0 par région), l’accessibilité (largeurs de portes et de couloirs, cercle de giration, rampes vérifiées) et la notation (saisissez-la dans l’onglet Notation, ou réglez-la dans les blocs Notation du projet, puis **Reprendre la notation du projet**). Pour une partie, **Laissez aux packs du dessous** chaque onglet qu’elle ne modifie pas.
3. **Utiliser dans ce projet** (ou **Empiler au sommet** par-dessus une autre partie), puis choisissez le nouveau jeu de coefficients dans Charges → Combinaisons et la région du site dans Charges → Neige et vent, et lancez **Vérifier le projet**.

Saisissez les valeurs vous-même, une par une, d’après l’édition en vigueur. Ne copiez pas le texte d’une norme ni des tableaux entiers dans un pack : certains règlements d’autorités publiques sont librement citables, mais les normes (EN et leurs éditions nationales) sont protégées par le droit d’auteur, et un pack reste concis, avec ses sources nommées. Un pack est toujours marqué indicatif : il vous appartient d’en vérifier les valeurs.

Pour partager le pack, **Exportez…**-le en fichier `.lapinrules` pour vos collègues, ou proposez-le à tous les utilisateurs de Lapin via la [boutique d’extensions](extensions.md) : son manifeste est de type `rules`, indique `"indicative": true`, précise une licence telle que `CC0-1.0` ou `CC-BY-4.0` ainsi que les langues de ses textes (`"languages": ["sv"]`), et arrive par une pull request sur le catalogue. Il est relu avant d’être répertorié.
