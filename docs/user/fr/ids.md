---
title: Vérifications IDS
order: 127
summary: Vérifiez la maquette par rapport à un fichier IDS (buildingSMART IDS 1.0), les exigences d’information remises par un maître d’ouvrage ou un BIM manager ; repérez ce qui échoue et où, transformez les échecs en remarques, exportez un rapport et lancez les vérifications avant qu’une émission parte sur le serveur CDE.
---

Un **IDS** (Information Delivery Specification) est un petit fichier, `.ids`, qui indique ce que doit contenir une maquette : quelles classes et quels types, quels attributs, jeux de propriétés et valeurs, classifications, matériaux, et ce qui fait partie de quoi. Les maîtres d’ouvrage et les BIM managers les rédigent avec n’importe quel éditeur IDS ; Lapin lit l’IDS 1.0, la norme buildingSMART, et vérifie la maquette par rapport à celui-ci.

Lapin vérifie la maquette **telle que son export IFC l’écrit** : ce qu’un autre outil trouverait dans l’IFC que vous livrez. Les jeux de propriétés propres à Lapin (`Lapin_Intent`, `Lapin_Parameters`, vos propres jeux), les types, les jeux de couches et leurs matériaux, les classifications que vous avez attribuées ainsi que les étages peuvent tous être demandés.

## Ajouter un fichier IDS

Ouvrez **Gérer → IDS…** et cliquez sur **Ajouter un fichier IDS…**. Le fichier est conservé dans le projet : il voyage donc avec le fichier `.lapin` et avec les enregistrements sur un serveur CDE. L’ajouter à nouveau (une version plus récente portant le même nom de fichier) le remplace ; le bouton corbeille le supprime. Chaque étape peut être annulée.

Un fichier qui n’est pas au format IDS 1.0 est refusé, avec chaque problème et sa ligne : une version IFC inconnue, une propriété avec une valeur mais sans type de données, une exigence facultative sans rien à vérifier, une valeur qui n’est pas un nombre là où un nombre est demandé, un motif illisible.

## Lancer la vérification

Cliquez sur **Lancer la vérification**. Chaque spécification de chaque fichier affiche :

- **Conforme**, **Non conforme** ou **Ignorée** (écrite pour une autre version IFC que celle de la maquette) ;
- le nombre d’éléments auxquels elle s’applique et combien sont conformes. Une spécification *requise* échoue lorsque rien dans la maquette ne correspond à ce à quoi elle s’applique ; une spécification *interdite* échoue dès qu’un élément y correspond.

![IDS : les spécifications avec leur résultat, une spécification en échec ouverte](shots/ids-results.webp)

Cliquez sur une spécification pour l’ouvrir : sa description, ses instructions, ses exigences et chaque échec, avec l’élément, ce qu’il possède et ce qui est attendu (par exemple *pas de Office_Data.Code — Office_Data.Code*). Cliquez sur un échec pour sélectionner l’élément et le voir en 3D ; **Sélectionner les éléments en échec** les sélectionne tous. Une grande maquette liste les premiers échecs ; **Plus** affiche les suivants.

La vérification lit les valeurs comme le demande l’IDS : les textes à l’identique, les nombres en mètres, mètres carrés et mètres cubes quelles que soient les unités de la maquette, au millionième près ; **true** et **false** pour oui et non. Elle ne modifie rien dans la maquette.

## Remarques et rapport

**Créer des remarques** crée une remarque (un sujet BCF) pour chaque spécification en échec, avec ses éléments en échec sélectionnés et les échecs dans sa description, en une seule étape d’annulation. Relancer la vérification puis recréer les remarques met à jour les mêmes remarques au lieu d’en ajouter de nouvelles. Sur un projet conservé sur un serveur CDE, les remarques partent sur le serveur avec **Synchroniser les remarques**, aussitôt lorsque vous êtes connecté.

**Rapport (XLSX)** génère un classeur : un résumé, chaque spécification, chaque échec avec son GlobalId.

## Avant qu’une émission parte sur le serveur CDE

Lorsque le projet contient des fichiers IDS, **Gérer → Émettre… → Sur le serveur CDE** les exécute avant **Soumettre pour approbation** et liste ce qui échoue. Lorsque le réglage du projet est activé (**Une spécification en échec bloque la soumission**, dans Gérer → IDS…), la soumission attend que les échecs soient corrigés, ou que vous cochiez **Soumettre malgré les échecs IDS** et écriviez pourquoi : la note accompagne la soumission, afin que l’approbateur la lise. Il en va de même pour **Créer la version d’émission maintenant**. **Exécuter avant Soumettre pour approbation** désactive la vérification pour le projet.

Dans **Fichier → Collaborer → Collaborer… → Publication**, l’onglet **IDS** est le même panneau.

## Fichiers IDS sur le serveur CDE

Un serveur CDE peut contenir ses propres fichiers IDS pour un projet et vérifier la maquette de chaque soumission par rapport à ceux-ci, l’approbation tenant compte de ce qu’elle trouve : voir [IDS sur le serveur](cde-server.md#ids-on-the-server). **Vérifier sur le serveur**, dans Gérer → Émettre… → Sur le serveur CDE, les exécute sur le commit qui vient d’être enregistré avant que vous ne soumettiez. Les fichiers conservés dans le projet (ce panneau) et ceux du serveur sont distincts, et ne sont copiés de l’un à l’autre que lorsque vous le demandez : **Importer les fichiers IDS du serveur dans ce projet** (dans ce panneau, pour les éditeurs et les propriétaires, lorsque le serveur du projet propose l’IDS) liste les fichiers du serveur, chacun **Nouveau**, **Identique** ou **Modifié** (un fichier de ce nom présent ici avec un autre contenu) ; cochez ceux que vous voulez et cliquez sur **Copier les fichiers cochés**. Le remplacement d’un fichier modifié demande d’abord confirmation, et tous arrivent en une seule étape d’annulation. Dans l’autre sens, les propriétaires utilisent **Placer les fichiers IDS de ce projet sur le serveur** dans Publication → IDS sur le serveur.

## Ce que l’IDS 1.0 ne vérifie pas

L’IDS 1.0 ne lit aucune géométrie, aucune collision et aucun calcul : pour cela, utilisez la [détection des collisions](clash.md) et les [vérifications avant une émission](cde.md). Le mappage d’IFC2X3 des classes d’occurrence vers les types n’est pas appliqué (Lapin écrit en IFC4).
