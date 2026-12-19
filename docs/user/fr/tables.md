---
title: Importer des tableaux
order: 111
summary: Importez des charges, des cas de charge, des valeurs de propriétés et des codes de classification depuis un tableur ou depuis des cellules collées, avec détection des colonnes, lecture des unités, aperçu ligne par ligne et une seule étape d’annulation.
---

Un tableur est souvent l’endroit où se trouvent déjà les données : les charges issues du calcul d’un ingénieur structure, les degrés coupe-feu d’une nomenclature de portes, un système de classification. **Gérer → Documents → Importer un tableau…** lit un fichier CSV ou Excel (ou des cellules copiées depuis un tableur) dans ce que conserve Lapin : charges, cas de charge, paramètres sur des éléments, postes et codes de classification. Rien ne change tant que vous n’appuyez pas sur **Importer**, et tout l’import constitue une seule étape d’annulation.

![L’onglet Gérer, avec Importer un tableau… et Importer des valeurs de propriétés… dans le groupe Documents](shots/tables-ribbon.webp)

La même boîte de dialogue s’ouvre, déjà positionnée sur son tableau, depuis l’endroit où vont ces données :

- **Importer des valeurs de propriétés…**, à côté d’**Importer un tableau…**, et dans **Nomenclatures…** au pied de la boîte de dialogue.
- **Importer des données de matériaux…**, à côté d’eux, et **Importer des données…** dans **Gérer → Matériaux** ([Matériaux](materials.md)).
- **Importer des charges…** et **Importer des cas de charge…** dans le groupe **Charges** de l’onglet **Structure**, et dans la boîte de dialogue **Charges** ([Charges](loads.md)).
- **Importer des postes depuis un tableau…** et **Classifier des éléments depuis un tableau…** dans **Gérer → Paramètres du projet… → Classifications…**, pour le système de classification que vous y avez choisi.

## Les étapes

1. **Tableau** indique ce qu’est le fichier. Choisissez-le, à moins que l’outil d’où vous venez ne l’ait déjà choisi. **Télécharger le modèle** enregistre un CSV contenant les colonnes de ce tableau et quelques lignes d’exemple, à remplir puis importer.
2. **Choisir un fichier CSV ou Excel…**, ou collez des cellules copiées depuis un tableur, en-têtes en premier, dans **Ou coller** et cliquez sur **Utiliser les cellules collées**. Les points-virgules et les virgules décimales d’Excel sont lus aussi ; un nombre peut comporter des séparateurs de milliers.
3. Les premières lignes du fichier s’affichent. **Ligne d’en-tête** indique quelle ligne porte les en-têtes, lorsque le fichier commence par un titre ou des lignes vides.
4. Lapin **devine ce que représente chaque colonne** d’après son en-tête, en anglais, roumain, allemand, français et d’autres langues (*Value*, *Valoare*, *Wert*, *Q*, *Load case*, *Caz*…). Sous chaque en-tête se trouve une liste : corrigez ce qui est erroné, ou choisissez **(laisser de côté)** pour une colonne inutile. Une même signification ne peut être donnée qu’à une seule colonne, si bien que la choisir pour une autre colonne la retire de la première. Une colonne obligatoire porte un astérisque, et **Reste à associer** liste celles qui n’ont encore aucune colonne.
5. Lorsqu’une colonne porte un nombre, une seconde liste donne son **unité**. Laissez-la sur **(unité d’après l’en-tête ou la ligne)** et Lapin lit l’unité là où le fichier l’indique : dans la cellule même (*4.5 kN/m*, *250 mm*), dans une colonne **Unit** sur chaque ligne (*kN/m*, *kPa*) ou dans l’en-tête (*Width (cm)*). Une unité écrite dans la cellule prévaut sur la colonne **Unit** de la ligne et sur celle de l’en-tête. Les longueurs peuvent être en m, cm, mm, ft ou in ; les forces en kN, N, daN, kgf, tf ou kip, par mètre ou par mètre carré (kN/m², kPa, psf…).
6. Ce qui manque au fichier et dont le tableau a besoin, la boîte de dialogue le demande : un **Niveau pour chaque ligne** lorsque les charges n’ont pas de colonne de niveau.
7. L’**aperçu** compte les lignes prêtes et celles **avec erreurs**, et décrit chaque ligne en clair, *Charge linéique 4.5 kN/m … au rez-de-chaussée*, ou la raison pour laquelle elle ne peut être lue. Il suit chaque modification apportée aux colonnes.
8. **Importer** valide l’import. Une ligne en erreur arrête l’importation, afin que rien ne soit fait à moitié ; cochez **Ignorer les lignes avec erreurs** pour laisser ces lignes de côté et importer les autres. Le message indique combien de lignes sont entrées et combien ont été laissées de côté.

![Valeurs de propriétés collées depuis un tableur : les colonnes devinées, l’aperçu ligne par ligne, une ligne en erreur](shots/tables-properties.webp)

Lapin retient, sur cet ordinateur, la façon dont vous avez associé les colonnes d’un tableau. Le tableau suivant portant les mêmes en-têtes, dans n’importe quel ordre, arrive avec la même correspondance et les mêmes unités.

### Correspondances dans un fichier

**Exporter la correspondance…** enregistre la correspondance dans un fichier `.lapinmapping`, et **Importer la correspondance…** en applique une au tableau de la boîte de dialogue. Elle associe par en-tête, et non par numéro de colonne, si bien que le fichier d’un collègue ayant les mêmes en-têtes dans un autre ordre s’associe comme le vôtre, et seuls les en-têtes trouvés sont associés. Un fichier `.lapinmapping` conserve aussi la correspondance de calques de **Convertir les calques…** ([Dessin](drafting.md)) ; une correspondance créée pour un autre tableau est refusée, avec une phrase qui l’explique.

## Les tableaux

### Charges

Une ligne par charge. **Valeur** est la seule colonne obligatoire.

| Colonne | Ce qu’elle contient |
| --- | --- |
| **Type** | *area*, *line* ou *point*, dans n’importe quelle langue. Omis, il est déduit des coordonnées : un point est une charge ponctuelle, deux une charge linéique, un contour une charge surfacique. |
| **Cas de charge** | Le cas par code ou par nom. Un cas absent du projet est créé une seule fois pour tout le tableau, comme permanent, variable ou accidentel selon **Action du cas** (variable si la colonne manque). |
| **Niveau** | Par nom. Sans cette colonne, **Niveau pour chaque ligne** le fournit. |
| **x**, **y**, **x1**, **y1**, **x2**, **y2** | La position d’une charge ponctuelle, ou les deux extrémités d’une charge linéique, en mètres par défaut. |
| **Points du contour** | Les sommets d’une charge surfacique, écrits *x y; x y; …* dans une seule cellule. |
| **Valeur**, **Unité** | L’intensité, avec son unité dans la cellule (*4.5 kN/m*), dans l’en-tête ou dans la colonne **Unité**. Une valeur négative agit en sens inverse. |
| **Direction** | La direction dans laquelle agit la charge : vers le bas (si vide), vers le haut, +x, −x, +y ou −y. |
| **Hauteur au-dessus du niveau** | La hauteur de la charge au-dessus du plancher. |

![Charges depuis un tableur : l’unité écrite sur chaque ligne, et une charge ponctuelle sans position laissée de côté](shots/tables-loads.webp)

### Cas de charge

**Cas de charge** (son code ou son nom) est obligatoire. **Description**, **Action** (permanent, variable ou accidentel), **Source** (poids propre, revêtements, exploitation, neige, vent, séisme ou utilisateur) et **Catégorie d’usage** sont facultatifs. Un cas existant est modifié ; tout autre est créé.

### Valeurs de propriétés

Renseigne ou modifie des paramètres sur des éléments. La première colonne, **Élément**, les retrouve par leur **GlobalId**, leur **repère** ou leur **nom** (chaque élément portant ce nom). Chaque autre colonne est un paramètre, pris d’après son en-tête : choisissez **Comme propriété** pour lui. Un en-tête écrit *Pset_WallCommon.FireRating* (un jeu, un point, une propriété) place la valeur dans ce jeu de propriétés, et tout autre en-tête crée un paramètre à vous, son type (texte, nombre, oui ou non) lu d’après les valeurs. Une colonne associée à **Nom** renomme les éléments. Une ligne dont l’élément n’est pas dans le modèle apparaît en erreur dans l’aperçu.

Les valeurs importées sont celles qu’affichent les [Propriétés](interface.md), et un paramètre à formule est calculé à partir d’elles ([Paramètres calculés par formules](interface.md)).

### Données de matériaux

Renseigne ou modifie les données des matériaux du projet, telles que les contient leur onglet **Données**. **Matériau** retrouve chacun par son nom (sans tenir compte de la casse ni des espaces), ou **Id du matériau** par son identifiant ; **Description** et **Catégorie** lui reviennent, et toute autre colonne est un paramètre : *Jeu.Nom* pour un jeu de propriétés (*Pset_MaterialThermal.ThermalConductivity*), un en-tête nu pour les données propres du matériau, une unité entre parenthèses convertie (*E (GPa)*). **Lignes sans matériau correspondant** indique si ces lignes sont ignorées ou créent de nouveaux matériaux. L’aperçu compte les lignes associées, créées et ignorées et précise où va chaque colonne. **Exporter les données…** dans **Gérer → Matériaux** écrit le même tableau prêt à remplir ([Matériaux](materials.md)).

### Postes et codes de classification

**Importer des postes depuis un tableau…** (dans **Gérer → Paramètres du projet… → Classifications…**) importe le tableau d’un système : un **Code** et un **Intitulé**, un **Code parent** pour bâtir l’arborescence, et la **Classification** lorsque le fichier en contient plusieurs. **Classifier des éléments depuis un tableau…** pose ces codes sur les éléments : un **Élément** (GlobalId, repère ou nom ; le nom d’un type aussi), son **Code** et la **Classification**. Lorsque la colonne manque, le système choisi dans la boîte de dialogue est utilisé.

## Lorsqu’un élément ne se lit pas

L’aperçu explique pourquoi une ligne échoue (une unité que Lapin ne connaît pas, un nombre qui n’en est pas un, un niveau ou un élément absent). Corrigez la cellule dans le fichier et sélectionnez-le de nouveau, ou changez l’unité de la colonne dans la boîte de dialogue ; **Ignorer les lignes avec erreurs** importe le reste. Si tout le fichier ne parvient pas à être lu, la boîte de dialogue l’indique sous le choix du fichier.
