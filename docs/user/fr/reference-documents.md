---
title: Documents de référence
order: 127
summary: Conservez les documents que reçoit votre projet (certificat d’urbanisme, permis et accords, extraits cadastraux, études, maquettes d’un bureau d’études) dans un seul registre avec leur dossier, numéro, dates et validité, ainsi que la liste de contrôle des autorisations du certificat.
---

Un projet **reçoit** des documents tout autant qu’il en émet : le certificat d’urbanisme, les autorisations et accords qu’il demande, l’extrait cadastral, le levé topographique, l’étude géotechnique, l’IFC d’un bureau d’études. **Gérer → Documents de référence…** les conserve dans un registre à l’intérieur du projet, à côté des émissions. Rien ici n’est un conteneur du flux ISO 19650 : un document reçu ne passe pas de WIP à Published. Il a son propre statut.

Le registre fonctionne dans l’application de bureau et dans le navigateur, avec ou sans serveur. Les documents et leurs fichiers sont conservés dans le fichier du projet.

![Le dossier des autorisations, avec le badge du permis](shots/reference-documents.webp)

## La fenêtre

À gauche, l’**arborescence des dossiers** avec un compteur sur chaque dossier. Les deux dossiers tout en bas, *Documents écrits émis* et *Dessins émis*, sont grisés : ils montrent ce que le projet a émis, et rien n’y est déposé. Au milieu, la **liste** (type, titre, émetteur, numéro, date, valide jusqu’au, statut), que vous filtrez par texte, type, phase, statut ou *Expire dans N jours* ; cliquez sur l’en-tête d’une colonne pour trier. À droite, le document sélectionné.

## Ajouter des documents

**Déposez des fichiers n’importe où sur la fenêtre**, ou utilisez **Ajouter des fichiers…**. Chaque fichier devient un document, dans le dossier que vous regardez (ou dans le dossier de son type). Un fichier déjà détenu par un autre document est ajouté malgré tout, et la fenêtre le signale. Un fichier au-dessus de la taille limite n’est pas conservé dans le fichier du projet (seule son empreinte l’est) : la fenêtre indique lesquels.

**Nouvelle demande** crée un document que vous avez demandé et pas encore reçu, sans fichier. Lorsque le fichier arrive, joignez-le et le document passe à *Reçu*.

Glissez un document (ou plusieurs, en maintenant Ctrl ou Cmd) sur un dossier pour le déplacer. Lorsque le projet a un dossier (Gérer → Paramètres du projet… → Dossier du projet), le fichier de chaque document est aussi copié là dans `Reference/`, dans les mêmes dossiers, et se déplace avec le document.

## Le document

Sa fiche contient le titre, le type, l’émetteur, le numéro, la date, la validité, les phases, le rôle et le dossier, ainsi que les champs supplémentaires de son type. Ses fichiers peuvent être prévisualisés (un PDF page par page, une image directement), enregistrés comme copie, retirés du document ou complétés. Un IFC (ou un .ifczip) propose **Ouvrir comme lien** : il s’ouvre dans le projet en lien en lecture seule, comme Fichier → Lier un IFC…. Un fichier que le projet ne conserve pas (au-dessus de la taille limite, sur un serveur) est d’abord récupéré depuis le serveur.

**Suggérer** lit le texte du fichier et propose le numéro, la date, l’émetteur, le type et la validité, chacun avec les mots dont il a été tiré. Vous cochez ce qui est exact et vous l’appliquez ; rien n’est écrit sans vous. Un scan ne contient pas de texte et ne reçoit aucune suggestion. Dans l’onglet **Documents** d’un serveur CDE, **Suggérer** interroge le serveur, qui lit le texte du fichier selon les mêmes règles (un serveur trop ancien pour cela le signale). Une validité qui ne vient que de la durée habituelle du type est marquée *indicative* : ce sont les dates écrites sur le document qui comptent.

![Suggérer, avec les mots dont chaque valeur a été tirée](shots/reference-suggest.webp)

Rien n’est supprimé d’emblée. **Remplacé par…** relie un document à son document plus récent ; **Retirer…** demande pourquoi et garde la trace. **Supprimer…** sert pour un fichier ajouté par erreur.

## La liste de contrôle du certificat

Un document du type *Certificat d’urbanisme* comporte un onglet **Liste de contrôle** : les autorisations et études qu’il demande. Cochez-les dans la liste, ou saisissez les vôtres. Reliez chaque élément au document qui y répond, ou appuyez sur **Demander** pour créer un document demandé et le relier. Chaque élément est *manquant*, *demandé*, *reçu* ou *expiré*, et le résumé indique combien manquent encore.

![La liste de contrôle : une autorisation reçue, une demandée, une manquante](shots/reference-checklist.webp)

La liste fournie avec Lapin est indicative. Les normes et les durées de validité vous appartiennent : Lapin ne prétend jamais fixer un délai légal.

La liste proposée est celle du projet : **Dossiers et types → Liste de contrôle** la modifie. Renommez un élément, attribuez-lui le dossier dans lequel ira un document demandé pour lui, ordonnez la liste, retirez-en des éléments, ajoutez les vôtres (**Nouveau point**), puis **Enregistrer la liste de contrôle**. **Liste indicative** reprend la liste de Lapin. Un certificat conserve les éléments qu’il a cochés quoi que devienne la liste. Sur un serveur CDE, la liste est celle du serveur, modifiée de la même manière par ses propriétaires.

![La liste de contrôle proposée, dans Dossiers et types](shots/reference-checklist-offered.webp)

## Validité

Un document reçu dont la date *valide jusqu’au* est dépassée est **expiré** ; un document qui se termine dans les 30 jours est *bientôt expiré*. La barre d’état les compte ; un clic ouvre la fenêtre filtrée sur eux. Rien n’est affiché lorsqu’il n’y en a aucun.

![Le compteur de la barre d’état](shots/reference-expiring.webp)

## Dossiers et types

**Dossiers et types** modifie la copie propre au projet de l’arborescence des dossiers (renommer, ajouter, ordonner, supprimer : un dossier qui contient des documents reste tant que vous ne les déplacez pas), la langue dans laquelle les dossiers sont nommés sur le disque, la liste des types de documents avec leur dossier, leur validité habituelle et leurs champs supplémentaires, ainsi que la taille au-dessus de laquelle un fichier n’est pas conservé dans le fichier du projet. Un projet créé dans une interface roumaine démarre avec des noms de dossiers en roumain.

## Analyser le dossier

Sur l’application de bureau, lorsque le projet a un dossier, **Analyser le dossier** liste les fichiers de son répertoire `Reference/` que le registre ne détient pas, avec le dossier et le type que leur chemin suggère, afin que vous puissiez les ajouter. Il liste aussi les copies du registre qui y manquent ou se trouvent dans un autre dossier. Le registre fait foi : un fichier disparu du disque produit un avertissement, jamais une suppression.

## Dans les documents écrits

Les documents lisent le registre (voir [Documents](documents.md#reference-documents-in-a-document)) :

- Les **champs** `{{ref.<type>.number}}`, `.date`, `.issuer`, `.validUntil` et `.title` donnent le dernier document reçu d’un type encore valide (selon sa propre date) : `{{ref.cu.number}}` est le numéro du certificat d’urbanisme. Les documents expirés, remplacés, retirés et demandés ne sont jamais lus. `{{ref.<type>.count}}` indique combien il y en a de valides. Les dates sont écrites dans la langue du document.
- **Répéter sur** *Documents de référence* (`{{reference.title}}`, `.number`, `.issuer`, `.date`, `.status`, `.folderPath`, `.pages`, les champs supplémentaires du type…) et sur la *Liste de contrôle du certificat d’urbanisme* (`{{check.label}}`, `.stateText`, et le numéro, la date et l’émetteur du document qui y répond).
- **Tableaux** : *Autorisations et accords* (la liste de contrôle du certificat avec les documents qui y répondent) et *Documents de référence* (filtrés par type, dossier et statut).

Le certificat que lisent ces éléments est le dernier certificat reçu encore valide.

![La liste des autorisations et accords, remplie depuis le registre](shots/documents-permits.webp)

## Les joindre à une émission

**Gérer → Émettre…** propose **Inclure les documents de référence**. Cochez des documents un par un, ou un dossier pour cocher les documents qu’il contient ainsi que ses sous-dossiers (un document demandé n’a pas de fichier et ne peut pas partir ; un dossier ne prend pas les documents remplacés ou retirés). Leurs fichiers partent avec l’émission en tant que copies sous leurs propres noms (un deuxième fichier portant le même nom reçoit un numéro ; la boîte de dialogue liste les noms qu’auront les fichiers, ceux numérotés étant signalés), listés dans le bordereau (type `REF`, avec le numéro et le titre du document) et dans le manifeste avec leur SHA-256. Sur un serveur CDE, ce sont des fichiers de l’émission, pas des documents du registre.

![Émission : le certificat et le dossier des autorisations cochés](shots/issue-references.webp)

Un fichier au-dessus de la taille limite ne se trouve pas dans le fichier du projet. Il est d’abord récupéré depuis le serveur du projet. Sans serveur, la copie dans le dossier du projet ou le fichier depuis lequel il a été ajouté est utilisé. S’il n’est trouvé nulle part, il est laissé hors de l’émission et Lapin indique lequel.

## Avec un serveur

Sur un projet conservé sur un serveur CDE, les documents y sont conservés aussi, et **le serveur fait foi**. **Synchroniser les problèmes et les documents** (Fichier → Collaborer → Collaborer…) importe les documents du serveur dans le projet et envoie les vôtres ; **Enregistrer sur le serveur** et **Récupérer la dernière version** font de même avec les émissions. Les documents sont appariés par leur identifiant et fusionnés champ par champ : lorsque deux personnes ont modifié le même champ, la valeur de la dernière écriture reste, et Lapin indique combien de modifications ont rencontré celle d’un autre utilisateur. Ce que les autres ont modifié est indiqué par nom.

- Un fichier au-dessus de la taille limite reste sur le serveur et pas dans votre fichier de projet. Il est récupéré lorsque vous l’ouvrez, le prévisualisez ou en enregistrez une copie.
- La suppression suit les rôles : les lecteurs consultent, les éditeurs ajoutent et modifient les documents qu’ils ont ajoutés, les propriétaires modifient n’importe quel document, en suppriment et modifient les dossiers et types. Une modification que le serveur refuse (votre rôle ne le permet pas) revient à son état précédent, et Lapin explique pourquoi.
- Le même registre se trouve sur la page du projet dans le navigateur, dans l’onglet **Documents**, sans même ouvrir le projet : voir [Serveur CDE](cde-server.md). L’IFC d’un bureau d’études s’y ouvre dans la vue 3D en lecture seule du navigateur, seul ou lié au dernier commit du projet, avec le rapport IDS que le serveur en a établi.
