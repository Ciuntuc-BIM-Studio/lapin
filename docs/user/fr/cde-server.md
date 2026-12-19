---
title: Travailler sur un serveur CDE
order: 126
summary: Connectez-vous au serveur CDE de votre agence (Atrium Server, tel que cde.lapinbim.com), clonez un projet, enregistrez votre travail sur le serveur et récupérez celui des autres, gardez les sujets synchronisés, connectez un client d’IA par l’adresse du serveur ou avec un jeton d’accès et, en tant qu’administrateur, gérez les comptes et les projets.
---

Un serveur CDE centralise les projets de votre agence : chaque enregistrement avec son auteur et sa note, les versions et étiquettes d’émission, les membres de chaque projet et leurs rôles, ainsi que les sujets (topics BCF) auxquels chacun répond. Lapin s’y connecte depuis l’application de bureau et depuis le navigateur. Le serveur de l’entreprise se trouve à **cde.lapinbim.com** ; votre agence peut héberger le sien, Atrium Server, qui est gratuit.

Il n’y a pas d’inscription libre : l’administrateur du serveur crée votre compte et vous remet un premier mot de passe, que vous modifiez après votre connexion.

## Se connecter

**Dans le navigateur**, ouvrez l’adresse du serveur. L’écran d’accueil demande votre adresse courriel et votre mot de passe. Fermer l’onglet vous déconnecte ; recharger la page vous laisse connecté.

**Sur le bureau**, ouvrez **Fichier → Collaborer → Collaborer…**, choisissez **Serveur**, saisissez l’adresse du serveur et connectez-vous. Lorsque le serveur le propose, **Se connecter avec le navigateur** ouvre la page de connexion du serveur dans votre navigateur : vérifiez que la barre d’adresse affiche bien votre serveur, connectez-vous et autorisez Lapin ; le mot de passe est saisi sur la page du serveur et ne passe jamais par Lapin, et Lapin poursuit automatiquement lorsque le navigateur revient (**Annuler** arrête l’attente). Le formulaire courriel et mot de passe reste juste à côté. L’application conserve la session pour la fois suivante sur cet ordinateur, jamais dans le fichier du projet.

Une fois connecté, **Changer le mot de passe…** définit votre propre mot de passe ; vos autres sessions prennent fin.

## Projets et leurs pages

Dans le navigateur, l’écran d’accueil liste les projets dont vous êtes membre, avec votre rôle dans chacun :

- un **Lecteur** (Viewer) consulte, garde des copies et commente les sujets ;
- un **Éditeur** (Editor) enregistre aussi sur le serveur, et crée et modifie les sujets ;
- un **Propriétaire** (Owner) fait tout cela, et gère les membres et les règles du projet.

La page d’un projet montre l’historique de sa branche principale (qui a enregistré, quand, avec quelle note, et les versions et étiquettes d’émission créées à partir de chaque enregistrement), les branches en cours, l’**Activité**, les **Membres** et les **Règles**.

Sur le bureau, Fichier → Collaborer → Collaborer… affiche Publication (Publishing), Activité et Règles du projet auquel le fichier est connecté.

Une **étiquette d’émission** est une émission créée avec **Gérer → Émettre…** (sa révision, son statut, son conteneur et ses fichiers) une fois sur le serveur ; elle ne change plus jamais.

**Activité** liste, du plus récent au plus ancien, les enregistrements sur le serveur, les versions et étiquettes d’émission, les soumissions et leurs décisions, ainsi que chaque modification d’un sujet : qui l’a créé, commenté, changé son statut ou assigné. **Plus** charge les entrées plus anciennes.

**Membres** : les propriétaires ajoutent une personne possédant un compte sur le serveur (par son adresse courriel), modifient un rôle ou retirent un membre. Un projet conserve toujours au moins un propriétaire.

**Règles** (les propriétaires les modifient ; les autres les lisent) :

- qui enregistre sur la branche principale : éditeurs et propriétaires, ou propriétaires uniquement ;
- qui crée des étiquettes d’émission directement : propriétaires uniquement, ou éditeurs et propriétaires ;
- qui approuve les soumissions : propriétaires uniquement, ou éditeurs et propriétaires ;
- qui commente les sujets : tout le monde, lecteurs inclus, ou éditeurs et propriétaires ;
- qui clôt un sujet : son auteur et les propriétaires, ou quiconque a le droit de le modifier ;
- si **Résolu** exige un commentaire expliquant comment il a été résolu.

## Cloner, enregistrer sur le serveur, récupérer les dernières modifications

**Cloner pour travailler** récupère le projet avec son historique. Dans le navigateur, la copie vit dans le navigateur jusqu’à ce que vous enregistriez sur le serveur ; sur le bureau, elle va dans un nouveau fichier.

**Fichier → Collaborer → Enregistrer sur le serveur…** demande une courte note et envoie votre travail. La barre d’état indique **Non enregistré sur le serveur** tant que vous avez des modifications que le serveur n’a pas reçues ; un clic dessus ouvre Enregistrer sur le serveur.

**Fichier → Collaborer → Récupérer les dernières modifications du serveur** intègre les enregistrements des autres dans votre projet, en une seule étape d’annulation.

**Ouvrir la dernière version, en lecture seule** (dans le navigateur) ouvre le dernier enregistrement pour le consulter : rien ne repart vers le serveur. Chaque enregistrement peut aussi être téléchargé comme fichier `.lapin` ou comme sa copie IFC.

## Quand deux personnes ont enregistré

Si quelqu’un a enregistré sur le serveur après votre dernière récupération, votre enregistrement est refusé et **Fichier → Collaborer → Collaborer…** s’ouvre sur les choix suivants :

- **Garder mon travail comme branche** envoie votre travail au serveur sous forme de branche en cours (nommée d’après vous et la date), puis aligne votre projet sur la dernière version du serveur ;
- **Abandonner mes commits** aligne votre projet sur la dernière version du serveur ; vos commits restent dans le fichier comme branche locale.

## Sujets

Sur un projet dont le dépôt distant est un serveur CDE, **Gérer → Remarques sur le modèle…** affiche les sujets du serveur. Les remarques dans le projet et les sujets sur le serveur sont les mêmes topics, maintenus alignés par leur GUID ; le serveur fait foi, et le projet en garde une copie pour travailler hors ligne.

**Synchroniser les problèmes** (dans la boîte de dialogue des remarques) récupère ce qui a changé sur le serveur (en une seule étape d’annulation) et envoie ce que vous avez modifié. Dans Fichier → Collaborer → Collaborer…, le bouton s’appelle **Synchroniser les problèmes et les documents** : il synchronise aussi les [documents de référence](reference-documents.md) du projet avec ceux du serveur (le serveur fait foi, champ par champ, le dernier à écrire l’emporte ; les fichiers dépassant la limite de taille du projet restent sur le serveur et sont téléchargés à l’ouverture). Enregistrer sur le serveur et Récupérer les dernières modifications synchronisent également les sujets et les documents. Un serveur qui ne stocke pas de documents de référence l’indique et rien d’autre ne se passe.

- Deux personnes qui modifient **des champs différents** d’un même sujet (l’une sa priorité, l’autre sa description) conservent toutes deux leur modification.
- Lorsque deux personnes modifient **le même champ**, la dernière à synchroniser l’emporte. L’Activité montre qui a modifié quoi.
- Un nouveau commentaire part sur le serveur avant un changement de statut, de sorte que **Résolu** trouve bien le commentaire qui l’explique.
- Un sujet que vous supprimez est supprimé sur le serveur si votre rôle le permet (propriétaires) ; sinon, il revient à la synchronisation suivante.

Ce que votre rôle n’autorise pas est grisé :

- les lecteurs ne créent pas de sujets ; un lecteur assigné à un sujet n’en modifie que le statut ;
- les éditeurs modifient les sujets qu’ils ont créés ou qui leur sont assignés ;
- seul l’auteur d’un sujet ou un propriétaire le clôt (sauf si les règles du projet autorisent toute personne habilitée à le modifier à le clore) ;
- seuls les propriétaires suppriment les sujets.

Les types, statuts, priorités et étiquettes proposés sont ceux du projet sur le serveur, et **Assignée à** liste les membres du projet. Lorsque le serveur refuse une modification, il indique pourquoi (par exemple *Dites comment cela a été résolu : ajoutez un commentaire, puis passez à Résolu.*) : une valeur que votre rôle ne peut pas définir revient à celle du serveur ; un statut en attente de son commentaire reste dans votre projet jusqu’à ce que vous ajoutiez le commentaire et synchronisiez de nouveau.

## Publication

Sur un serveur CDE, une émission passe de Lapin au serveur de deux façons, toutes deux depuis le bas de **Gérer → Émettre…**, sous **Sur le serveur CDE**. Dans les deux cas, le projet est d’abord enregistré sur le serveur, afin que l’émission soit liée à un enregistrement présent sur le serveur ; les fichiers conservés par le projet (les PDF, le bordereau, l’IFC s’il est gardé) partent avec elle.

- **Soumettre à l’approbation** demande à un approbateur de publier l’émission. Elle attend dans les **Soumissions** du projet jusqu’à ce qu’un approbateur l’approuve (le serveur crée alors son étiquette d’émission) ou la rejette. Les éditeurs et propriétaires soumettent.
- **Créer l’étiquette d’émission maintenant** place aussitôt l’étiquette d’émission sur le serveur, sans approbation, lorsque les règles du projet vous y autorisent (propriétaires par défaut). Sur un dépôt distant en dossier, c’est la seule façon.

Une émission WIP reste dans le projet : émettez vers Shared ou Published pour l’envoyer sur le serveur.

Lorsque le projet contient des fichiers IDS, ceux-ci sont vérifiés avant **Soumettre à l’approbation**, et une spécification en échec bloque la soumission sauf si vous en expliquez la raison : voir [Vérifications IDS](ids.md).

Réémettre les mêmes feuilles crée une **nouvelle révision de la même émission** (Émettre… le propose : **Émettre comme** → *Nouvelle révision de l’émission #n*, la révision suivant la dernière) : la soumission et l’étiquette d’émission portent le numéro et l’identité de cette émission, `#1 P01`, puis `#1 P02`. Une fois la révision ultérieure publiée, l’ancienne version Published passe dans **Archived**. **Nouvelle émission** attribue au contraire un nouveau numéro aux documents.

La page du projet (dans le navigateur) et **Fichier → Collaborer → Collaborer… → Publication** (sur le bureau) comportent les onglets suivants :

- **Conteneurs** : les conteneurs ISO 19650. **WIP** liste les branches en cours ; **Partagées** et **Publiées** listent les étiquettes d’émission avec leur révision, statut, date et auteur (**approuvé** lorsqu’elle est passée par la file d’attente) ; une révision Published passe dans **Archived** lorsque la même émission est publiée de nouveau à une révision ultérieure. **Ouvrir** ouvre une révision en lecture seule ; **.lapin** et **IFC** la téléchargent ; **fichiers** liste les fichiers émis, chacun téléchargeable. Une émission de fichiers soumis depuis le disque est marquée **Fichiers du disque** : elle n’a pas de modèle propre, donc son **IFC** est le fichier IFC qu’elle a émis (aucun si elle n’a émis aucun IFC), jamais le modèle du projet. **Grouper par dossier** (lorsque le serveur conserve les documents de référence) regroupe les éléments de chaque conteneur selon le dossier de leur rôle : le rôle est lu dans le nom ISO 19650 (le sixième champ, comme dans `PRJ-ORG-ZZ-XX-DR-A-0001`) et associé via les réglages de dossiers et types du projet (Documents → Dossiers et types) ; un rôle qu’aucun dossier ne prend va sous *Autre*.
- **Documents** : les documents de référence du projet, directement sur le serveur, sans ouvrir le projet (dans le navigateur uniquement, et uniquement lorsque le serveur les conserve). Les mêmes dossiers, liste et formulaire que Gérer → Documents de référence… : déposez des fichiers pour les téléverser, modifiez les champs d’un document, joignez ou retirez des fichiers, remplacez ou retirez un document, cochez la liste de contrôle du certificat. Un fichier est analysé en arrière-plan (son texte, l’en-tête d’un IFC) : le document indique *Lecture des fichiers…* jusqu’à la fin. Les lecteurs lisent ; les éditeurs ajoutent et modifient les documents qu’ils ont ajoutés ; les propriétaires modifient n’importe quel document, en suppriment un et éditent les dossiers et types. Si quelqu’un a modifié le document en même temps, il est relu et vous refaites votre modification.
  - **Un modèle de référence** (un IFC ou un `.ifczip` d’un bureau d’études, généralement de type *Modèle*) affiche ce que le serveur en a lu (son schéma, le logiciel qui l’a écrit, son projet IFC) et, lorsque la règle IDS du projet est activée, ses compteurs **IDS** ; **Afficher le rapport** liste chaque spécification en échec avec ses éléments. **Ouvrir dans la visionneuse** l’ouvre dans la 3D du navigateur, en lecture seule, comme un projet à part : chaque élément tel que le fichier le contient. **Ouvrir avec le projet** ouvre le dernier commit du projet en lecture seule et y lie le modèle (un lien en lecture seule, dessiné dans les vues et en 3D : voir [Liens](import-export.md#links)). Rien ne repart vers le serveur ; Enregistrer conserve une copie sur cet ordinateur. Un bandeau en bas à gauche nomme le modèle et ouvre son rapport IDS à côté de la 3D ; × ferme le bandeau.
- **Soumissions** : la file d’attente, les soumissions en attente en premier (**Afficher** choisit les autres : approuvées, rejetées, retirées, toutes). **Soumettre des fichiers…** (éditeurs et propriétaires) place les plans et modèles d’un autre logiciel dans la file, comme les émissions de Lapin : **Choisir des fichiers…** sélectionne des PDF, DXF et IFC sur cet ordinateur, puis la **Révision** (P01, C01…), le **Conteneur** (Shared ou Published) et son **Statut** (S1–S7, ou A1–A9, B1–B9, CR), le **Numéro d’émission** (vide pour le suivant) et une **Note** ; **Soumettre à l’approbation** les envoie. Les fichiers gardent leurs noms. L’émission qu’ils deviennent désigne le dernier commit du projet sur le serveur : un projet doit donc d’abord avoir au moins un enregistrement sur le serveur. Ils passent par les mêmes vérifications (les feuilles d’un PDF ou d’un DXF, le nom de chaque fichier face à la règle de nommage, les IFC à travers les fichiers IDS du projet, et non le modèle du projet) et le même seuil de publication et la même approbation ; la file les marque **Fichiers du disque**. Cliquez sur une soumission pour voir son commit, ses documents, ses fichiers et son **seuil de blocage** : les sujets ouverts qui l’arrêtent. Un sujet est lié à un document par un lien de référence `lapin-document:<document name>`, que Lapin pose lui-même : une remarque faite devant une feuille est liée au document de cette feuille, et la boîte de dialogue des remarques affiche, ajoute et retire les documents d’une remarque (voir [Remarques](cde.md)) ; Synchroniser les sujets envoie ces liens au serveur. Sans documents, tout sujet ouvert de priorité Critique la bloque. Cliquez sur un sujet du seuil de blocage pour l’ouvrir dans Remarques sur le modèle (dans le projet ouvert ici, après Synchroniser les sujets).
  - **Approuver** (avec une note facultative) crée l’étiquette d’émission ; les sujets résolus liés à la soumission sont clos. Tant que le seuil bloque, seul un propriétaire peut approuver, en cochant **Approuver malgré les problèmes ouverts** et en écrivant une note : la dérogation et sa note sont conservées.
  - **Rejeter** demande le motif.
  - **Retirer** revient à l’auteur.
  - Ce que votre rôle et les règles du projet n’autorisent pas est grisé ; l’auteur n’approuve pas sa propre soumission (sauf s’il est l’unique propriétaire du projet).
- **Écarts de remise** (Handover diff) : choisissez deux révisions émises, **Comparer** : les documents ajoutés, supprimés, modifiés (autre fichier) et inchangés entre elles, ainsi que le nombre de parties de modèle modifiées. **Exporter en XLSX** écrit le rapport de remise avec cette comparaison.
- **Informations sur le projet** (lorsque le serveur les conserve ; voir [Informations sur le projet](#project-information) ci-dessous).
- **Registre** (lorsque le serveur vérifie les documents) : le registre des documents du projet. Les propriétaires **Importer un registre (CSV ou XLSX)…** : sa première ligne nomme les colonnes, le code (obligatoire : `code`, `document`, `cod`…), le titre, la révision attendue, et toute valeur devant figurer dans le cartouche (`client`, `beneficiar`…). L’onglet affiche les documents, les colonnes lues et les **avertissements d’import** (une ligne sans code, un code rencontré deux fois). Réimporter le remplace ; **Supprimer** le retire. Les membres le lisent.

**Rapport de remise (XLSX)** écrit un classeur Excel du projet ouvert ici : une feuille **Rapport** (projet, serveur, date, auteur, compteurs), **Sujets** (numéro, titre, type, statut, priorité, assigné à, échéance, étiquettes, dates et auteurs, commentaires), **Commentaires**, le **Journal** (chaque modification des sujets sur le serveur : qui, quand, ancienne et nouvelle valeur) et, depuis la comparaison de remise, la feuille **Écarts de remise**. Lapin l’écrit lui-même ; il s’ouvre dans Excel, LibreOffice et Numbers.

## Informations sur le projet

Le serveur conserve un enregistrement **informations sur le projet** par projet, avec les mêmes champs que **Gérer → Informations sur le projet…** de Lapin : le nom, le numéro et la phase du projet, le maître d’ouvrage, le site et son permis, le concepteur, les signataires, et les paramètres propres au projet. **Enregistrer sur le serveur**, **Récupérer les dernières modifications** et **Synchroniser les problèmes et les documents** le synchronisent avec le projet ouvert dans Lapin, champ par champ : un champ modifié dans Lapin va sur le serveur, un champ modifié sur le serveur arrive dans Lapin (une étape d’annulation), et lorsque deux personnes ont modifié le même champ, la dernière à enregistrer l’emporte. Une synchronisation qui ramène des champs depuis le serveur ne constitue pas une modification à réenregistrer. Lors d’une première synchronisation, les valeurs du serveur sont conservées et Lapin n’envoie que les champs qui manquent au serveur.

L’onglet **Informations sur le projet** de Publication (dans le navigateur, et dans **Fichier → Collaborer → Collaborer… → Publication** sur le bureau) affiche cet enregistrement :

- **Les champs** : les lecteurs les lisent ; éditeurs et propriétaires les modifient et cliquent sur **Enregistrer**. Seuls les champs que vous avez modifiés sont envoyés. Si quelqu’un a modifié l’enregistrement en même temps, il est relu, vos modifications restent dans le formulaire et vous enregistrez de nouveau. Sur le bureau, le projet ouvert prend aussitôt la modification.
- **Propositions ouvertes** : les valeurs proposées par Archicad ([Envoyer vers Atrium](archicad.md#envoyer-vers-atrium), ou le [script Archicad vers Atrium](archicad-to-atrium.md)) ou un modèle IFC téléversé dans le projet. Chaque modification montre la valeur actuelle et la valeur proposée. Les propriétaires cochent les valeurs à retenir et cliquent sur **Appliquer les valeurs cochées** ; les propriétaires, ainsi que l’auteur d’une proposition, peuvent l’**Ignorer** (Dismiss). Une proposition plus récente provenant de la même source remplace celle qui est ouverte.
- **Des modèles** : ce qu’Archicad ou les modèles IFC indiquaient qu’aucun champ ne reprend (description, mots-clés, nom du site…), en lecture seule.

Les paramètres propres au projet sont listés ; vous les modifiez dans Lapin.


Un serveur CDE tel que cde.lapinbim.com vérifie chaque feuille PDF et DXF émise par une soumission, qui proviennent souvent d’autres outils, dès sa soumission. Seules les **erreurs** bloquent l’approbation ; les avertissements et notes sont affichés.

- **V1**, noms et révisions : le code du fichier correspond à la règle de nommage du projet et figure au registre ; sa révision est celle de la soumission et du registre, sans retour en arrière ; le numéro de plan et la révision du cartouche sont ceux du nom de fichier.
- **V2**, le cartouche : trouvé, ses champs requis présents, la révision, l’échelle et la date écrites comme telles, la date non située dans le futur, les valeurs attendues par le registre ou les paramètres. Une page sans texte (un scan) ne peut pas être lue.
- **V3**, une feuille vide, ou le dessin décalé hors de la page lors de l’impression.
- **V4**, un emplacement réservé : une feuille ne contenant guère plus qu’une croix.
- **V5**, la feuille d’un autre projet : son cartouche mentionne un autre projet, code ou numéro de projet, ou un mot-clé d’un autre projet figure sur la page.

Après **Soumettre à l’approbation**, Gérer → Émettre… attend les vérifications et affiche leurs constats. Dans **Soumissions**, une soumission affiche **Vérifications :** et les compteurs dans la file d’attente et, ouverte, les vérifications à côté des sujets du seuil et du rapport : chaque fichier, ce qui ne va pas dans le fichier entier, puis ses erreurs, avertissements et notes, chacun avec sa page. **page n** affiche la page avec chaque constat dessiné dessus sous forme d’un cadre étiqueté par son code ; pointez sur un cadre pour lire ce qu’il dit ; **−** et **+** zooment. Un DXF est affiché comme sa page avec le cartouche lu par le serveur, pas son dessin.

Lorsque les vérifications trouvent des erreurs, corrigez le fichier et soumettez-le de nouveau ; ou, lorsque le registre ou les réglages de vérification étaient erronés, corrigez-les et cliquez sur **Relancer les vérifications** (l’auteur ou un approbateur, tant que la soumission attend) : la soumission est revérifiée avec eux. Un propriétaire peut toujours approuver avec **Approuver malgré les erreurs** et une note, comme pour les sujets ouverts.

**Règles → Vérifications sur les documents** (les propriétaires les modifient ; les autres les lisent) :

- **Règle de nommage** : une expression régulière à laquelle tout le code doit correspondre, telle que `(?<project>EL24)-[A-Z]{3}-L2-[A-Z0-9]{2}-[A-Z]{2}-[A-Z]-\d{4}` (le groupe `project` est le champ projet du code). **Essayer un code** indique aussitôt si un code correspond.
- **Code du projet**, **Numéro du projet**, **Nom du projet** : ce avec quoi V5 compare ; **Mots-clés d’un autre projet**, un par ligne (code ou lieu d’un projet précédent).
- **Valeurs attendues** : lignes `field = value` que le cartouche de chaque feuille doit afficher (les colonnes du registre priment sur elles).
- **Une date dans le futur après** tant de jours ; **Vérifications exécutées** : V1 à V5, chacune activée ou désactivée.
- **Cartouche** : *Trouvé par ses libellés* (par défaut : DRAWING NO, TITLE, REVISION, DATE, SCALE, PROJECT et leurs formes roumaines), ou *Décrit ici* : une zone fixe dans un coin de la page (ses dimensions et marges en mm) et les champs, chacun avec son genre, les libellés après lesquels il est imprimé, s’il est obligatoire, sa zone dans la région, et les attributs DXF qui le fournissent.

**Enregistrer les paramètres de vérification** les envoie ; une valeur refusée par le serveur est indiquée à côté de son champ. Activité consigne chaque exécution des vérifications avec ses résultats.

## IDS sur le serveur

Un serveur qui le propose (Atrium Server à partir de W6b, tel que cde.lapinbim.com) vérifie aussi le modèle de chaque soumission par rapport aux **fichiers IDS** du projet (buildingSMART IDS 1.0, voir [Vérifications IDS](ids.md)) : la copie IFC enregistrée par Lapin avec chaque commit, et chaque fichier `.ifc` ou `.ifczip` émis par la soumission.

**Publication → IDS sur le serveur** liste les fichiers IDS du projet avec leur titre, version, versions IFC, nombre de spécifications, auteur et date de téléversement. Les propriétaires cliquent sur **Ajouter un fichier IDS…** (un fichier de même nom remplace celui en place) et sur le bouton corbeille pour en supprimer un ; les autres les lisent. Le bouton de téléchargement garde une copie ; le bouton liste ouvre les spécifications du fichier : à quoi chacune s’applique et ce qu’elle exige. Un fichier qui n’est pas en IDS 1.0 est refusé, avec chaque problème détecté par le serveur et sa ligne.

Avec un projet ouvert (Fichier → Collaborer → Collaborer…), les propriétaires disposent aussi de **Mettre les fichiers IDS de ce projet sur le serveur** : cela liste les fichiers IDS conservés dans le projet (Gérer → IDS…), chacun marqué **Nouveau** sur le serveur, **Identique** à un fichier présent, ou **Modifié** (un fichier de ce nom sur le serveur avec un autre contenu). Cochez ceux à envoyer et cliquez sur **Copier les fichiers cochés** ; le remplacement d’un fichier modifié demande d’abord confirmation. Chaque fichier part séparément : un fichier refusé par le serveur affiche ses problèmes à côté de lui, et les autres sont tout de même envoyés. L’opération inverse, **Apporter les fichiers IDS du serveur dans ce projet**, se trouve dans Gérer → IDS… (éditeurs et propriétaires).

**Règles** comporte deux interrupteurs (les propriétaires les modifient) : **Les fichiers IDS s’exécutent à chaque soumission**, et **Une spécification IDS en échec arrête l’approbation** (désactivé, une spécification en échec est un avertissement, pas une erreur).

Les vérifications d’une soumission affichent un groupe **IDS** après les documents : combien de spécifications réussissent et échouent, puis chaque fichier IDS sur chaque modèle, spécification par spécification, **Réussie**, **Échec** ou **Ignoré** (écrit pour une autre version IFC). Une spécification en échec montre ce qu’elle exige, les éléments en échec (GlobalId, classe et nom, l’exigence, ce que possède l’élément et ce qui est attendu ; les 50 premiers, et combien d’autres), ainsi que **GlobalIds en échec**, avec un bouton qui les copie. Des notes et avertissements indiquent si le commit n’a pas de copie IFC sur le serveur, ou si un modèle n’a pas pu être lu, était trop volumineux ou a pris trop de temps.

Avant de soumettre, **Gérer → Émettre… → Sur le serveur CDE → Vérifier sur le serveur** (éditeurs et propriétaires) enregistre le projet sur le serveur et y exécute ses fichiers IDS sur ce commit, en affichant le même rapport ; rien n’est soumis. C’est la vérification propre du serveur, celle que compte l’approbation ; les fichiers IDS propres du projet (Gérer → IDS…) continuent de s’exécuter ici avant Soumettre pour approbation comme auparavant.

## Tests de conflits sur le serveur

Un serveur doté du moteur de Lapin (Atrium Server lorsque son déploiement en dispose) exécute également les **tests de conflits** du projet à chaque soumission : les tests que vous avez configurés dans Lapin (Gérer → Détection de conflits : les jeux de recherche, tests stricts, de dégagement et d’ouvertures avec leurs tolérances, et les statuts attribués aux conflits), exécutés par le même moteur que sur le bureau, sur le commit soumis. Rien ne se configure sur le serveur : modifiez les tests dans Lapin et enregistrez sur le serveur.

Les vérifications d’une soumission affichent un groupe **Tests de collision sur le serveur** : combien de conflits sont ouverts, combien sont **nouveaux depuis l’exécution précédente** (l’exécution de la soumission précédente sur un autre commit) et combien ont été résolus, puis chaque test avec ses compteurs (un test désactivé indique **n’a pas été exécuté**). **Afficher les collisions** les liste, les nouveaux en premier : le test et le numéro du conflit, son statut, les deux éléments (nom, classe, étage et GlobalId) et la profondeur de leur interpénétration. Le bouton à côté des compteurs relance les tests sur le serveur sur ce commit (éditeurs et propriétaires) ; tester ainsi un commit ne modifie jamais ce à quoi la soumission suivante est comparée. Lors de la première exécution du projet sur le serveur, chaque conflit est nouveau.

**Règles** comporte deux lignes supplémentaires lorsque le serveur le propose (les propriétaires les modifient) : **Les tests de collision s'exécutent à chaque soumission**, et **Les nouvelles collisions dures arrêtent l'approbation** avec **Nouvelles collisions dures permises** (0 par défaut). Activé, une soumission comptant plus de nouveaux conflits stricts (issus des tests stricts et d’ouvertures, nouveaux ou actifs : pas ceux examinés ou approuvés dans Lapin) qu’autorisé échoue au seuil de publication, comme une spécification IDS en échec ; un propriétaire peut toujours l’approuver avec une note. Si le moteur du serveur ne peut pas tourner, les vérifications le signalent en avertissement : cela ne bloque jamais une soumission.

## Étude d’ensoleillement sur le serveur

Lorsque le serveur le propose (son déploiement dispose du module urbain de Lapin et d’une licence pour celui-ci), **Publication → Étude d’ensoleillement** lance une étude d’ensoleillement sur le dernier commit du projet : choisissez le **Jour** (le prochain solstice d’hiver par défaut) et les **Heures** (locales, `9, 12, 15` ou `9:30, 14`), puis cliquez sur **Lancer l'étude d'ensoleillement** (éditeurs et propriétaires). Le serveur calcule les ombres au sol à chaque heure au lieu du projet (son géoréférencement, Gérer → Emplacement ; le lieu par défaut de Lapin s’il n’en a aucun, ce que l’étude indique), et les montre sous forme d’image, les ombres de chaque heure remplies du clair au foncé, accompagnée d’un tableau pour chaque heure : hauteur et direction du soleil (azimut depuis le nord) et surface des ombres. Les études réalisées restent listées, les plus récentes en premier ; demander de nouveau le même jour et les mêmes heures sur le même commit remplace son étude. La licence est celle du serveur : chaque membre du projet les voit.

## Jetons d’accès et clients d’IA

Un client d’IA (Claude Code, Claude Desktop ou un autre client du protocole Model Context Protocol) peut travailler sur les projets du serveur pour vous : lire les documents de référence et le texte de leurs fichiers, le registre, les conteneurs, les soumissions et les sujets, et, lorsque vous l’autorisez à écrire, ajouter et remplir des documents de référence et commenter des sujets. Il se connecte soit **par l’adresse du serveur**, via une page de connexion du serveur dans votre navigateur (les connecteurs de claude.ai et d’autres clients qui se connectent d’eux-mêmes), soit avec un **jeton d’accès** que vous créez (Claude Code, scripts) ; il dispose alors du rôle de votre compte dans chaque projet, pas plus. Approuver et rejeter des soumissions, remplacer, retirer ou supprimer des documents, et modifier les règles ou les membres restent réservés aux personnes.

**Jetons d'accès…** (à côté de **Changer le mot de passe…**, sur l’écran d’accueil dans le navigateur, et dans **Fichier → Collaborer → Collaborer…** sur le bureau, connecté au serveur) liste vos jetons : leur nom, leur portée, leur date d’expiration et leur dernière utilisation. Il s’affiche lorsque le serveur propose des jetons d’accès.

Pour connecter un client :

1. Saisissez un nom pour le client (*Claude Code sur le portable du bureau* : il apparaît dans l’activité du projet à côté de ce que le client a modifié), choisissez **Lecture seule** ou **Lecture et écriture**, choisissez la durée de validité du jeton (de 30 jours à un an ; 90 jours par défaut), et cliquez sur **Créer un jeton**.
2. Le jeton n’est affiché qu’**une seule fois**. Copiez-le avec le bouton à côté ; il ne peut plus être affiché ensuite (si vous le perdez, révoquez-le et créez-en un autre).
3. Collez-le **uniquement dans la configuration du client d’IA** : jamais dans une conversation, un document, un courriel ou un projet. Quiconque le détient agit sur le serveur en votre nom jusqu’à son expiration ou sa révocation. Pour Claude Code, le panneau indique la commande à exécuter, avec le jeton inclus :

   ```sh
   claude mcp add --transport http atrium https://cde.lapinbim.com/mcp --header "Authorization: Bearer <token>"
   ```

Le bouton corbeille **révoque** un jeton : les clients qui l’utilisent s’arrêtent aussitôt. Changer votre mot de passe, ou la désactivation de votre compte par un administrateur, révoque aussi tous vos jetons.

### Connecter une application par l’adresse du serveur

Les clients qui se connectent d’eux-mêmes (connecteurs personnalisés de claude.ai, autres clients MCP suivant sa connexion) n’ont besoin d’aucun jeton : donnez-leur l’adresse MCP du serveur, `https://cde.lapinbim.com/mcp` (la liste **Applications connectées** l’affiche avec un bouton de copie). Dans claude.ai : Settings → Connectors → **Add custom connector**, collez l’adresse et connectez.

1. Le client ouvre la **page de connexion du serveur** dans votre navigateur. Vérifiez que la barre d’adresse affiche votre serveur (`cde.lapinbim.com`), puis connectez-vous avec votre courriel et votre mot de passe. Le mot de passe va uniquement au serveur, jamais à l’application.
2. La **page de consentement** affiche le nom de l’application, le site vers lequel votre navigateur revient ensuite (`claude.ai` pour claude.ai), votre compte, et ce que l’application peut faire : **lire** les documents de référence, le registre, les conteneurs, les soumissions et les sujets des projets, et, si elle le demande, les **modifier** (ajouter et remplir des documents de référence, commenter des sujets). Une application qui s’est enregistrée elle-même est signalée : son nom est celui qu’elle déclare, donc ne poursuivez que si vous avez lancé cette connexion depuis une application de confiance. Une application exécutée sur cet ordinateur affiche aussi un avertissement.
3. Cliquez sur **Autoriser**, **Autoriser la lecture seule** (elle ne peut alors rien modifier) ou **Refuser**. Votre navigateur revient à l’application, qui est désormais connectée.

**Applications connectées** (dans **Jetons d'accès…**, lorsque le serveur le propose) liste les applications que vous avez connectées : leur nom, le site de retour, leur accès, la date de connexion et la date de dernière utilisation. Le bouton corbeille **révoque** une application : elle s’arrête aussitôt et ne fonctionne de nouveau que si vous la reconnectez. Changer votre mot de passe, ou la désactivation de votre compte par un administrateur, révoque aussi toutes vos applications. Une application inutilisée pendant 30 jours doit se reconnecter.

Ce que le client modifie apparaît dans l’**Activité** du projet comme toute autre modification, marqué comme effectué via MCP avec le nom du jeton ou de l’application.

Tout ce qu’un client lit est envoyé au fournisseur de son modèle : le texte des documents, et les personnes que nomment les certificats, extraits cadastraux et contrats. Utilisez un client auquel votre agence a le droit d’envoyer ces données, donnez à un jeton **Lecture seule** (à une application **Autoriser la lecture seule**) à moins qu’il ne doive écrire, et révoquez-le une fois le travail terminé. Pour les développeurs, les outils et un exemple se trouvent dans docs/mcp.md.

## Administration

Un administrateur du serveur voit **Administration** (sur l’écran d’accueil dans le navigateur ; **Fichier → Collaborer → Collaborer… → Administration…** sur le bureau) :

- **Comptes** : chaque compte avec ses projets. **Créer un compte** en crée un à partir d’une adresse courriel et d’un nom ; le serveur génère son premier mot de passe et l’affiche **une seule fois** : copiez-le et transmettez-le à la personne. **Désactiver** met fin aux connexions de la personne et refuse les nouvelles (ses projets, enregistrements et sujets restent) ; **Activer** lui rend l’accès. Le bouton clé définit un nouveau mot de passe, affiché une seule fois. **Administrateur** donne ou retire le rôle d’administration (vous ne pouvez pas vous le retirer vous-même, ni vous désactiver).
- **Nouveau projet** : crée un projet sur le serveur, avec vous comme propriétaire. Ouvrez sa page pour ajouter les membres.
- **Boîte d’envoi des e-mails** : les courriels rédigés par le serveur (une soumission à ses approbateurs, son approbation ou son rejet à son auteur, un sujet à son nouveau destinataire), avec leur statut. L’envoi est désactivé tant que l’administrateur du serveur n’a pas configuré ses paramètres SMTP ; jusque-là, les courriels attendent dans la boîte d’envoi et rien n’est perdu.

Le navigateur ne garde rien des mots de passe : ils sont affichés une seule fois puis effacés.
