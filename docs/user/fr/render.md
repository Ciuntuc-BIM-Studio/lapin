---
title: Rendu
order: 72
summary: Rendez la vue 3D comme une photographie, avec la lumière tracée à mesure qu’elle rebondit, et enregistrez-la en image de n’importe quelle taille.
---

# Rendu

La vue 3D peut être **rendue** : la lumière est tracée telle qu’elle se propage réellement, depuis le soleil, le ciel et chaque luminaire, rebondissant sur les murs, planchers et plafonds et traversant le verre, jusqu’à ce que l’image ressemble à une photographie. Lapin rend exactement ce que la vue affiche (les mêmes éléments, matériaux et textures, la même découpe par une coupe ou la zone de coupe, les mêmes étages et éléments masqués), avec le ciel et le soleil propres à la vue au jour et à l’heure du projet, et avec son exposition et sa balance des blancs.

La vue en direct s’en approche grâce à sa lueur et sa lumière rebondie (voir [Lumières et la nuit](views.md#lights-and-the-night)) ; un rendu reste l’image exacte : chaque lumière avec son ombre, chaque rebond, les miroirs et le verre.

Le rendu nécessite l’affichage **Moyen** ou **Réaliste** (Vue → **Qualité d’affichage**, voir [Réaliste, avec le soleil](views.md#realistic-with-the-sun)).

## Rendre la vue

Appuyez sur **Rendu** dans le coin inférieur droit de la vue 3D (ou Vue → **Rendu**). L’image démarre granuleuse et s’éclaircit échantillon par échantillon tant que la caméra reste immobile ; tournez, zoomez ou déplacez-vous et elle recommence, la vue en direct s’affichant pendant que la caméra bouge. La puce en bas indique où il en est (*128 échantillons · 0:42*) ; il s’arrête lorsque l’image est terminée (par défaut après 256 échantillons). **×** ramène la vue en direct.

![Une maison en brique à midi, rendue : la lumière du ciel, les ombres douces du soleil, le relief de la brique](shots/render-exterior.webp)

Ce qu’une image rendue possède et que la vue en direct n’a pas :

- **La lumière qui rebondit.** Une pièce éclairée par ses lampes a son plafond éclairé par la lumière renvoyée par le sol et les murs ; un coin est plus sombre parce que moins de lumière l’atteint, non à cause d’une ombre de substitution.
- **Chaque luminaire.** La vue en direct ne dessine que les lumières les plus proches, et quelques-unes avec des ombres ; un rendu les prend toutes, chacune avec sa propre ombre douce (une ampoule fait quelques centimètres de large, un panneau a sa propre taille), et une distribution IES de fabricant façonne sa lumière.
- **Les ombres douces du soleil et la lumière du ciel** depuis tout le ciel à la fois.
- **Le verre** qui réfracte et réfléchit la lumière, et des matériaux aussi mats ou brillants que leurs textures l’indiquent (voir [Jeux de textures](materials.md#texture-sets)).

## Paramètres de rendu

**Paramètres…** sur la puce (ou Vue → **Paramètres de rendu**) ouvre la boîte de dialogue Rendu :

![La boîte de dialogue Rendu](shots/render-dialog.webp)

- **Taille** : celle de la fenêtre, **1080p** (1920 de large), **4K** (3840 de large), **8K** (7680 de large), **16K** (15360 de large) ou la vôtre, jusqu’à 16384 pixels de côté ; les formats conservent les proportions de la vue. L’image enregistrée est rendue à cette taille, quelle que soit celle de la fenêtre.
- **Terminé après** : un certain nombre d’**échantillons** (64 à 4096 : plus il y en a, plus l’image est propre et lente) ou un certain nombre de secondes.
- **Débruitage** élimine le dernier grain. Dans la vue, le débruiteur propre à Lapin s’en charge, guidé par les couleurs, les normales et la profondeur de l’image pour que les arêtes, les joints et les textures restent nets. Une image enregistrée sur l’application de bureau est débruitée par Intel Open Image Denoise, fourni avec Lapin ; dans le navigateur, par celui de Lapin.
- **Profondeur de champ** : le premier plan et l’arrière-plan deviennent flous, comme à travers l’objectif d’un appareil photo. **Choisir dans la vue** puis cliquez sur ce qui doit être net ; l’**ouverture** règle le degré de flou du reste (f/1.4 beaucoup, f/16 à peine).
- **Exposition** et **Balance des blancs** : celles de la vue (Vue → **Qualité d’affichage**), ou propres à l’image.

- **Fichier** : **PNG, 8 bits**, **PNG, 16 bits** (dégradés plus fins, pour l’étalonnage ultérieur) ou **JPEG** (plus léger).

**Enregistrer l’image…** rend l’image à sa taille et l’enregistre. Pendant le rendu, la vue montre l’image qui se forme et le dialogue indique l’avancement (**Arrêter** l’abandonne).

La taille, le fichier, la profondeur de champ, l’exposition et la balance des blancs constituent le **préréglage de rendu** de la vue : ils sont enregistrés avec la vue 3D active, dans le projet, afin que chaque vue 3D enregistrée conserve sa propre image et qu’un collègue qui ouvre le projet la rende à l’identique. **Terminé après** et **Débruitage** dépendent de la carte graphique : ils restent donc sur cet ordinateur pour toutes les vues. Une vue d’un projet enregistré par une version plus ancienne, sans préréglage, affiche ce qui était réglé sur cet ordinateur et l’enregistre à la première modification.

## Images fixes

**N’importe quelle taille.** Une image plus grande que ce que la carte graphique peut contenir (8K, 16K, un tirage à 300 dpi) est rendue par morceaux : la caméra vise une partie de l’image à la fois, chaque morceau reçoit ses propres échantillons et son propre débruitage, puis les morceaux sont assemblés. Chaque morceau est rendu un peu plus grand que la partie conservée, afin que le débruiteur dispose de vrais voisins sur ses bords et qu’aucune couture n’apparaisse ; seul le grain du traceur diffère d’un morceau à l’autre, ce qui constitue le grain de toute l’image. L’avancement compte les morceaux, et une limite de temps est partagée entre eux. Un JPEG est aussi grand que le canevas du navigateur le permet ; lorsqu’il est trop grand, enregistrez en PNG.

**Ce que contient le fichier.** Chaque image porte sa fiche d’identité : le projet, la vue, la date et l’heure, le soleil (son jour et son heure, son azimut et sa hauteur) ainsi que la taille et les échantillons. Un PNG les conserve en blocs texte, un JPEG en commentaire ; tout logiciel d’image qui affiche le texte d’un fichier les montre.

**La file d’attente de rendu.** Vue → **File d’attente de rendu** (ou **File d’attente de rendu…** dans la boîte de dialogue Rendu) liste les vues 3D du projet. Cochez celles à rendre et attribuez à chacune sa propre **taille** (1080p, 4K, 8K ou la vôtre), **qualité** (brouillon 64 échantillons, normal 256, élevé 1024) et **fichier**. **Rendu** place chaque vue devant, l’une après l’autre, et enregistre son image, nommée d’après le projet, la vue et la taille, dans le dossier de votre choix (le navigateur les télécharge). Le temps indiqué à côté de chaque vue est estimé d’après la dernière image rendue par cet ordinateur ; avant la première, d’après la vitesse d’un ordinateur portable récent.

![La File d’attente de rendu](shots/render-queue.webp)

Une vue qui échoue (la carte graphique a manqué de mémoire, par exemple) est marquée **Échec** avec la raison, et la file passe à la suivante ; relancez-la et elle reprend là où elle s’était arrêtée : les images terminées ne sont pas rendues à nouveau, celle qui a échoué est réessayée. **Arrêter** abandonne l’image en cours et laisse les autres en attente. La file fonctionne tant que l’application est ouverte et sa fenêtre visible (une fenêtre réduite ou masquée peut être mise en pause par le système).

La liste de la file (les vues cochées, leurs tailles, qualités et fichiers) est conservée sur cet ordinateur.

## Panoramas

Vue → **Panorama et vidéo**, onglet **Panorama**. Lapin rend la vue 3D six fois depuis l’endroit où se trouve la caméra 3D (les quatre côtés, le haut et le bas, chacun à 90°) et les assemble en une image à 360°, de 4096 × 2048 ou 8192 × 4096, avec le milieu de l’image dans la direction où regarde la caméra. Le fichier (un JPEG ou un PNG) porte les métadonnées photo-sphère (GPano) dont les visionneuses telles que Facebook, Google Photos, Windows et les casques VR ont besoin pour l’afficher comme une sphère dans laquelle regarder autour de soi.

**Réalisé par** choisit comment chaque face est rendue : **Path tracing** (le même moteur que la vue Rendu, avec les échantillons choisis et le débruitage des Paramètres de rendu ; les faces sont rendues par morceaux comme une grande image fixe, ce qui permet le 8K) ou **La vue en direct** (la vue telle que la fenêtre la dessine, beaucoup plus rapide ; ses faces ont la taille de la fenêtre).

## Vidéo

L’onglet **Vidéo** rend une image par vue et les écrit en **MP4 (H.264)**, encodé par l’encodeur propre du navigateur, ou, lorsque le navigateur n’en a pas, en images PNG numérotées (le dialogue l’indique). Ce qui bouge est choisi sous **Déplacements** :

- **Trajectoire de caméra.** Placez la vue 3D là où la vidéo commence et appuyez sur **Ajouter une clé depuis la vue** ; déplacez la vue, ajoutez la clé suivante, et ainsi de suite. Chaque clé a son temps en secondes. La caméra suit une trajectoire fluide (une courbe de Catmull-Rom) à travers les clés, en passant par chacune à son instant, et son champ de vision suit également. L’icône caméra à côté d’une clé place la vue dessus. Les clés sont conservées sur cet ordinateur pour chaque vue 3D.
- **Accéléré du soleil.** La caméra reste où elle est et le soleil court d’un jour et d’une heure à un autre (le même jour du matin au soir, ou les jours d’une saison à la même heure), sur le nombre de secondes que vous indiquez.

Choisissez la taille (720p, 1080p, 4K), le nombre d’images par seconde et, pour le path tracing, les échantillons par image ; le dialogue affiche le nombre d’images et une estimation du temps. **Arrêter** abandonne la vidéo et n’écrit rien. Chaque panorama et vidéo réalisé, ou échoué, figure dans la [File d’attente de rendu](#images-fixes).

Les images montrent ce que la vue 3D affiche (ses calques, phases et zone de coupe), et la maquette est uniquement lue : rien ne change dans le projet.

![La boîte de dialogue Panorama et vidéo](shots/render-movie.webp)

## Arbres et plantes

Dans la vue réaliste, les plantes sont dessinées en détail (voir [Arbres et arbustes](site.md#detailed-in-the-realistic-view)), et un rendu les prend telles quelles : les feuilles et aiguilles sont découpées dans leurs textures, de sorte que le soleil passe à travers une couronne par taches et que son ombre soit mouchetée. Un jardin de quelques centaines de plantes ajoute environ un million de triangles au rendu et quelques secondes avant son premier échantillon.

![Le jardin rendu](shots/render-vegetation-traced.webp)

## De nuit

Réglez une heure après le coucher du soleil dans Vue → **Soleil et ombres** : le ciel s’assombrit, l’exposition s’ouvre et les luminaires éclairent les pièces (voir [Lumières et la nuit](views.md#lights-and-the-night)). Un rendu montre alors les pièces telles que leurs lampes les éclairent, la lumière rebondissant sur les murs et le plafond ; au crépuscule, la fenêtre montre encore les dernières lueurs du ciel.

![Un salon au crépuscule, éclairé par deux spots encastrés, une suspension et un projecteur](shots/render-interior.webp)

## Rapidité

Une petite maison se rend en 1080p et 256 échantillons en une minute environ sur un ordinateur récent ; une pièce de nuit, où la lumière rebondit davantage, prend plus de temps. L’image dans la vue est rendue aux pixels propres à l’écran (sur un écran haute densité, la moitié de ses pixels physiques), de sorte qu’elle s’éclaircit plus vite ; une image enregistrée est rendue à sa pleine taille.

Le ciel est celui de la vue : le lieu, le jour et l’heure du projet. Un ciel photographié (un HDRI) est prévu pour une version ultérieure.
