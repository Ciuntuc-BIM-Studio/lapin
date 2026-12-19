---
title: Implantation des espaces
order: 46
summary: Esquissez les pièces d’une maison sur les axes de la structure avec des découpes, des blocs et un pinceau, vérifiez-les par rapport à vos exigences, ajustez-les vers leurs surfaces cibles, puis construisez les murs, planchers, pièces, portes, fenêtres, l’escalier et le toit en une seule étape.
---

Une implantation des espaces est le plan d’une maison avant qu’aucun mur n’existe : les axes de la structure, les pièces souhaitées avec leurs surfaces cibles et le contour de chaque niveau découpé en pièces. Vous la dessinez grossièrement, comme avec des blocs ; Lapin lit qui touche qui, vérifie le plan par rapport à vos exigences, le redresse sur demande et le construit. L’implantation est conservée sous la forme d’un court texte, le même dans l’outil de plan et dans une cellule d’implantation d’un notebook, de sorte qu’un modèle d’IA local puisse en rédiger une première version pour vous.

Elle fonctionne à deux endroits :

- **Architecture → Implantation des espaces** (<kbd>SY</kbd>) dans une vue en plan, pour dessiner à la souris ;
- une **cellule d’implantation** du notebook Python, où le même dessin apparaît sous son texte, à côté des calculs et du code (voir [Scripts Python](python.md#space-layout-cells)).

## Dessiner les pièces

**Architecture → Implantation des espaces** estompe le plan et place les commandes de l’implantation à la place des Propriétés ; **Terminer** (ou <kbd>Esc</kbd>) le quitte. **Nouvelle implantation** part de trois travées sur deux (axes A–D, 1–3), du programme d’une petite maison et du rez-de-chaussée comme une seule pièce à découper. Chaque geste constitue une étape qu’**Annuler** reprend.

![L’outil d’implantation des espaces : une maison à deux niveaux sur ses axes, le programme et les exigences à côté](shots/space-layout-tool.webp)

- **Couper** : tracez une ligne à travers une pièce. Elle s’accroche à l’axe le plus proche ou au module de 10 cm et divise la pièce ; la plus petite partie devient la pièce choisie dans le programme (choisissez *Cuisine*, puis découpez-la dans le séjour) ou une nouvelle pièce.
- **Disposer** : faites glisser une ligne entre deux pièces pour la déplacer (l’une s’agrandit, l’autre rétrécit, et elle s’arrête là où commence une troisième pièce) ; faites glisser une pièce sur une autre de taille voisine pour les échanger ; cliquez sur une pièce pour la sélectionner.
- **Peindre** et **Effacer** : brossez des carrés de 0,30 à 1,20 m dans la pièce sélectionnée ou hors de toute pièce, pour obtenir des formes en L ou en T.
- **Placer** : le bouton carré à côté d’une ligne du programme place son bloc, dimensionné à sa surface cible, sur les cellules libres où vous cliquez ; ses côtés s’accrochent à un axe ou à une ligne de pièce proche. Une terrasse à côté de la maison se place ainsi.
- **Verrouiller** : le cadenas garde une pièce là où elle est : aucun geste ne la déplace, ni Ajuster.
- **Niveaux** : un onglet par niveau ; **+ Niveau** en ajoute un au-dessus avec l’escalier à sa place et le reste sous forme d’une seule pièce à découper. Le niveau du dessous apparaît en fantôme en tirets, pour superposer salles de bains et murs. L’escalier forme un seul bloc sur tous les niveaux : déplacé sur l’un, il se déplace sur tous.

![L’étage dessiné sur le fantôme du rez-de-chaussée ; la terrasse est un espace extérieur](shots/space-layout-storeys.webp)

## Les lignes et leurs rôles

Les lignes entre les pièces sont les axes de référence des murs. Chaque tronçon de ligne possède un rôle, que la construction transforme en élément :

| Rôle | Tracé | Devient |
|---|---|---|
| Mur d’enveloppe | épais, noir | un mur extérieur, son isolation vers l’extérieur |
| Porteur | épais, gris | un mur porteur intérieur |
| Cloison | fin | une cloison |
| Ouvert | pointillé | aucun mur : une ligne de séparation de pièces (cuisine et séjour) |
| Vitré | double, bleu | un mur-rideau |
| Garde-corps | avec tirets perpendiculaires | un garde-corps |

Par défaut, le contour du bâtiment (sa **silhouette**) est un mur d’enveloppe, une ligne sur un axe est porteuse, les autres sont des cloisons. **Lignes** peint les exceptions : choisissez un rôle, cliquez sur une ligne (avec <kbd>Shift</kbd>, toute la limite entre ses deux pièces) ; *Depuis le code* lui rend son rôle par défaut.

## Exigences

Sous le programme, **Exigences** liste ce que le plan doit respecter, ✓ respecté ou ✗ non avec la raison, après chaque geste. Survolez une ligne pour éclairer ses pièces dans le dessin.

![Une exigence survolée : la salle de bains à l’étage au-dessus de la salle d’eau en dessous](shots/space-layout-checks.webp)

La liste contient les lignes `need` du texte de l’implantation (une cuisine ouverte sur le séjour, une chambre avec une porte sur le hall, le séjour orienté au sud, la salle de bains au-dessus de celle du dessous, une largeur minimale, une plage de surfaces : voir [Scripts Python](python.md#requirements-what-the-layout-must-meet)), la surface cible de chaque pièce (atteinte à 10 % près, comptée en **net**, à l’intérieur des murs), l’escalier au même endroit à chaque niveau et, marquées *indicatif*, les dimensions pour lesquelles une pièce est en dessous des minimums approximatifs propres à Lapin : ce ne sont que des avertissements, jamais une norme. Lorsque l’implantation comporte des lignes `brief` (une invite de notebook les écrit : voir [ci-dessous](#le-brief-vérifié)), la liste commence par les vérifications du cahier des charges, étiquetées *brief*.

## Ajuster

**Ajuster** redresse un dessin approximatif. Il déplace les lignes vers la surface nette cible de chaque pièce, en conservant qui touche qui : les murs sur axes restent sur leurs axes, les autres lignes vont sur des pas de 10 cm, les pièces conservent une largeur minimale et des proportions raisonnables ainsi qu’une largeur de porte sur leur mur donnant sur le hall, et les pièces verrouillées ne bougent pas. La proposition est dessinée en orange en tirets par-dessus votre implantation, les lignes qui bougent plus épaisses, avec ce qui n’a pas pu être satisfait et pourquoi. **Accepter** l’inscrit dans l’implantation ; **Rejeter** la laisse telle qu’elle était.

Ajuster vise aussi les **exigences** que le déplacement des lignes peut satisfaire : les 0,90 m d’une porte entre deux pièces (`need wc door hall`), une largeur minimale (lue sur chaque branche d’une pièce en L, afin qu’une branche étroite soit aussi élargie), une plage de surfaces, une proportion, un côté partagé gardé assez long pour être utilisable, un côté sur façade, une pièce maintenue au-dessus de celle du dessous ; ainsi que la cible de chaque pièce à 10 % près et les minimums indicatifs de Lapin. Sous la proposition s’affiche le nombre d’exigences en échec telles que dessinées et avec la proposition, celles qu’elle corrige et, pour chacune qu’elle ne peut satisfaire, la raison : **Nécessite une autre découpe** (deux pièces qui ne devraient pas se toucher, ou le devraient et ne le font pas, une pièce sans côté sur la façade demandée : déplacer des lignes conserve les contiguïtés, redécoupez donc ou déplacez un bloc), **Nécessite un autre rôle sur un côté** (une ligne `edge` le donne) ou **Retenu par les autres exigences**. Une exigence respectée telle que dessinée n’est jamais rompue par la proposition.

![La proposition d’Ajuster sur le rez-de-chaussée : la ligne entre la cuisine et le séjour déplacée vers leurs cibles](shots/space-layout-adjust.webp)

## Construire

**Construire** bâtit la maison en une seule étape d’annulation :

- les murs selon leur rôle, leur axe sur les lignes de l’implantation, les murs extérieurs tournés vers l’extérieur ;
- un plancher sur chaque niveau selon le contour d’enveloppe, avec la trémie de l’escalier ;
- les pièces entre leurs murs, avec leurs noms et leurs fonctions ;
- l’escalier dans son bloc, de son niveau au suivant : droit dans un bloc long et étroit, à deux volées balancées sinon ;
- les portes et fenêtres d’après la fonction de chaque pièce, comme les [portes et fenêtres propres de la pièce](rooms.md#doors-and-windows-from-the-room) : une chambre reçoit une porte sur le hall et des fenêtres sur ses murs extérieurs jusqu’à atteindre un huitième de sa surface de plancher, un séjour des fenêtres sur ses façades, une salle de bains une porte étroite et une petite fenêtre haute, le hall la porte d’entrée ;
- les espaces extérieurs (une terrasse, une loggia, un balcon, un porche) en tant qu’[espaces extérieurs](rooms.md#outdoor-spaces), avec leur propre plancher et un acrotère ou un garde-corps sur leurs côtés ouverts ;
- le toit, choisi à côté de Construire (*Sans toit*, à quatre pans, à deux versants, monopente ou plat), sur le contour du dernier niveau.

![La maison construite : murs, planchers, pièces, portes, fenêtres, l’escalier et la terrasse](shots/space-layout-built.webp)

Modifiez l’implantation et cliquez de nouveau sur **Construire** : la maison est reconstruite et ses éléments conservent leurs identifiants, si bien que les nomenclatures, les étiquettes et les liens vers eux restent intacts. Une porte que vous avez déplacée ou inversée à la main reste là où vous l’avez mise.

![La même maison en 3D, sous son toit à quatre pans](shots/space-layout-3d.webp)

Les proportions, hauteurs et compositions utilisées par la construction sont indicatives : vérifiez-les par rapport à votre propre réglementation. Depuis un notebook, la construction prend des règles (types et épaisseurs de murs, quelle pièce reçoit quelle porte ou fenêtre, côté de l’entrée, forme de l’escalier, acrotère et pente de la terrasse, pente et débord du toit) : voir [Scripts Python](python.md#space-layout-cells).

## Dans un notebook : du cahier des charges à une maison

Le notebook d’exemple `python/examples/house_p1e.py` parcourt tout le chemin pour un rez-de-chaussée, un étage et un toit (P+1E) :

1. une cellule de **calcul** avec les travées des axes, la hauteur d’étage et les épaisseurs de murs ;
2. une cellule d’**invite** avec le cahier des charges ; **Générer** demande à un modèle Ollama local une cellule d’implantation et une cellule qui la construit (`gemma4:12b` a produit les meilleures implantations lors de nos essais) ;
3. la cellule d’**implantation** : le programme, les exigences et l’arbre de découpe de chaque niveau, dessiné dessous avec les mêmes outils que l’outil de plan ;
4. **Ajuster**, dans la cellule ou dans le code ;
5. la **construction** avec ses règles ;
6. une cellule de **résultat** avec les surfaces nettes face à leurs cibles, l’éclairement vitré de chaque pièce et les exigences, conservée avec le projet.

### Le brief vérifié

Un petit modèle local peut écrire une implantation bien lisible qui ignore pourtant le cahier des charges : les chambres en bas, pas d’escalier, une pièce reprise de l’exemple propre de Lapin. Aussi, avant d’écrire l’implantation, le modèle résume le cahier des charges en quelques lignes `brief`, une par niveau, et Lapin vérifie l’implantation par rapport à elles :

```
brief P: living, kitchen, bath, hall, stair
brief E: 2 bedroom, bath, hall, stair, terrace
```

Un poste comporte un nombre (s’il y en a plus d’un), la fonction d’une pièce (living, kitchen, dining, bedroom, bath, wc, hall, storage, office, technical, stair, terrace…) et, lorsque le cahier des charges en donne une, une surface en m². Là où le cahier des charges énonce clairement un nombre (P+1E, maison de plain-pied, trois chambres, *trei dormitoare*), Lapin corrige le résumé avec ce nombre et ajoute l’escalier et un hall à chaque niveau d’une maison à plusieurs niveaux. Les lignes vont en haut de la cellule d’implantation, où vous les lisez et modifiez comme n’importe quelle autre ligne.

La liste des exigences commence alors par les vérifications du cahier des charges, étiquetées *brief* : les niveaux, chaque pièce demandée par le cahier des charges à son niveau (et sa surface nette à 15 % près s’il en donne une), rien à un niveau que le cahier des charges n’a pas demandé (hors halls) et l’escalier à chaque niveau. Survolez une ligne pour éclairer les pièces qu’elle concerne. Lorsque l’implantation du modèle en manque, Lapin l’interroge une nouvelle fois en lui indiquant ce que le cahier des charges demandait et ce que contient l’implantation (« the brief asks for 2 bedroom on E; the layout has none there; on P: bed1, bed2 »), et garde la réponse qui en manque le moins. Les petits modèles en manquent encore parfois : corrigez les arbres de découpe à la main, ou écrivez en dessous une invite demandant de corriger les vérifications en échec.

![La cellule d’implantation de l’exemple : le rez-de-chaussée dessiné sous son texte, les exigences respectées](shots/space-layout-cell.webp)

Modifiez un axe ou une épaisseur dans le calcul, lancez **Tout exécuter**, et la maison suit, en gardant ses identifiants.

![La cellule de résultat : surfaces nettes face à leurs cibles, vitrages, exigences](shots/space-layout-result.webp)
