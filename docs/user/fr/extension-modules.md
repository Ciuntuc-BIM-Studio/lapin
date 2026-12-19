---
title: Modules d’extension
order: 126.5
summary: Installer un module d’extension depuis Lapin Extensions dans l’application de bureau : ce qu’il peut faire, sa licence et son contrat de licence, le redémarrage, sa désactivation, sa mise à jour et sa suppression, et pourquoi Lapin peut refuser d’en charger un.
---

## Qu’est-ce qu’un module d’extension

Un **module d’extension** ajoute des outils à Lapin lui-même, et pas seulement du contenu à vos bibliothèques : des onglets et des boutons dans le ruban, des vues, des boîtes de dialogue et des commandes, avec le code derrière eux. Un module comporte une partie moteur (du code .NET compilé), une partie interface (un plug-in), ou les deux. Les packs de contenu (mobilier, types, hachures…) sont seulement lus par Lapin ; un module **s’exécute**.

Un module peut donc faire sur votre ordinateur **tout ce que vous pouvez faire** : lire et modifier vos fichiers, utiliser le réseau, lancer des programmes. Lapin le signale partout où il en affiche un : **Exécute du code avec un accès complet**. C’est pourquoi les modules sont traités différemment de tout le reste dans le catalogue :

- seuls des auteurs figurant sur la liste du responsable du catalogue peuvent en publier un, et son **code source complet** est lu par un relecteur et approuvé avant d’être listé ;
- le catalogue **reconstruit son paquet à partir de ce code source** et ne le liste que si le résultat est identique, octet pour octet, au paquet soumis ;
- le catalogue le **signe**, et Lapin vérifie la signature ainsi que **chaque fichier** d’un module installé à chaque démarrage.

Les modules fonctionnent **uniquement dans l’application de bureau**. Lapin dans le navigateur les affiche dans le catalogue mais ne propose pas **Installer**.

## Avant d’installer

Ouvrez **Fichier → Extensions…**, trouvez le module dans **Parcourir** et cliquez dessus. Ses détails indiquent, outre l’auteur, la licence et les versions de Lapin avec lesquelles il fonctionne :

- qu’*un module d’extension exécute du code avec tout ce que vous pouvez faire sur cet ordinateur*, que Lapin Extensions a examiné son code source et l’a signé, et qu’il est réservé à l’application de bureau ;
- **Il demande à** : ce qu’il fait de cet accès, tel que son auteur le déclare (modifier le projet ouvert, accéder à internet…) ;
- ce qu’il contient, lorsque son auteur le liste.

Sa page sur la boutique, [store.lapinbim.com](https://store.lapinbim.com), donne les mêmes informations plus en détail, les modules de Lapin dont il a besoin (une édition qui ne les possède pas ne peut pas le charger), le commit source à partir duquel son paquet est compilé, le texte de sa licence et son **contrat de licence**. Y télécharger le fichier demande d’accepter d’abord ce contrat ; vous n’avez pas besoin du fichier, Lapin le télécharge pour vous.

## Installer

1. Cliquez sur **Installer**. Lapin télécharge le paquet et vérifie sa taille, son SHA-256 et la signature du catalogue ; un fichier modifié en chemin est refusé et rien n’est installé.
2. Lapin affiche **Exécute du code avec un accès complet** avec la licence du module : **OK** poursuit, **Annuler** arrête.
3. Lorsque le module comporte un **contrat de licence**, Lapin l’affiche ensuite, avec sa version : acceptez-le pour installer. Si vous annulez l’un ou l’autre, le module n’est pas installé (*Non installé : les conditions n’ont pas été acceptées.*).
4. **Installées** le liste maintenant avec *Se charge au redémarrage de Lapin.*, et le haut de la liste indique *Les modifications aux modules d’extension prennent effet au redémarrage de Lapin.* Cliquez sur **Redémarrer maintenant** : Lapin enregistre votre travail (ou vous le demande), s’arrête et redémarre.

Après le redémarrage, les outils du module se trouvent là où son auteur les a placés (son propre groupe dans un onglet du ruban, un panneau, une boîte de dialogue). Lapin conserve la version du contrat que vous avez acceptée ; une mise à jour dont le contrat porte une nouvelle version vous le redemande.

## Installées : activer, désactiver, mettre à jour, désinstaller

Chaque module dans **Installées** affiche **Exécute du code avec un accès complet**, un interrupteur **Activé** et ce que ce démarrage en a fait. Chaque modification prend effet au démarrage suivant, et **Redémarrer maintenant** apparaît dès qu’une modification est en attente :

- **Activé** désactivé : *Se désactive au redémarrage de Lapin.*, puis *Désactivé.* Le module reste installé et n’est pas chargé. Réactivez-le de la même façon.
- **Mettre à jour**, lorsque le catalogue dispose d’une version plus récente : la nouvelle version est téléchargée et vérifiée à côté de celle en cours d’exécution (*La nouvelle version se charge au redémarrage de Lapin :* avec son numéro) ; l’ancienne est supprimée au démarrage suivant.
- **Désinstaller** : *Supprimé au redémarrage de Lapin.* Ses fichiers sont supprimés au démarrage suivant, avant que quoi que ce soit soit chargé.

Un projet dans lequel vous avez utilisé un module s’ouvre toujours sans lui, dans une édition qui ne l’a pas ou après l’avoir désinstallé : Lapin conserve tel quel ce que le module a créé dans le projet, et le réenregistre inchangé, afin que rien ne soit perdu lorsque le module est réinstallé.

## Quand Lapin ne charge pas un module

Lapin vérifie chaque module installé à chaque démarrage, et un module qui échoue à une vérification n’est pas chargé : Lapin démarre sans lui, et **Installées** affiche *Non chargé :* avec la raison. Les raisons habituelles :

| Ce qu’il affiche | Que faire |
|---|---|
| un de ses fichiers *a été modifié*, ou *est manquant* | réinstallez-le (désinstaller, redémarrer, installer) |
| il *nécessite* un module *dont cette édition ne dispose pas* | utilisez une édition de Lapin disposant de ce module (Planning et Coût, pour un module de planning) |
| il a été conçu pour une version plus récente de Lapin | mettez à jour Lapin (Aide → Rechercher des mises à jour) |
| *Il n’a pas pu être chargé* ou *Il n’a pas pu démarrer*, avec une erreur | il a été compilé pour une version du moteur de Lapin qui a changé : attendez sa mise à jour, ou prévenez son auteur |

Lorsque sa partie interface ne peut pas s’exécuter (elle nécessite un Lapin plus récent, ou échoue au chargement), Lapin démarre sans cette partie, affiche *Extensions : leurs interfaces n’ont pas été chargées :* avec leurs noms, et **Installées** affiche *Son interface a été laissée de côté :* avec la raison.

Une version que Lapin Extensions retire après sa publication n’est plus proposée dans le catalogue, et Lapin ne l’installe pas. Lapin lit la liste des versions retirées avec le catalogue, vérifie que Lapin Extensions l’a signée, et la conserve sur cet ordinateur, afin qu’elle s’applique aussi hors ligne. Un module d’extension retiré affiche *Retiré par Lapin Extensions ; il sera désactivé au redémarrage de Lapin :* avec la raison, et dès le démarrage suivant *Retiré par Lapin Extensions :* (il n’est plus chargé). Un pack de contenu retiré reste installé et l’indique avec la raison.

Si vous ouvrez un projet qui contient les données d’une extension que vous n’avez pas installée (ou que vous avez désactivée), Lapin le signale une fois : *Ce projet utilise … (extension), qui n’est pas installée. Ses données sont conservées et intactes.* Ses données restent dans le projet et sont réenregistrées telles quelles ; **Ouvrir Extensions** vous amène au catalogue (ou dans **Installées**, lorsque vous l’avez seulement désactivée) pour l’installer ou l’activer. Fermez l’avis avec ✕.

Voir aussi [Extensions](extensions.md) pour le catalogue, les packs de contenu, les scripts et les extensions payantes.
