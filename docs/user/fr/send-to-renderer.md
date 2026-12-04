---
title: Envoyer vers Twinmotion ou D5
order: 110.5
summary: Une scène Twinmotion ou D5 Render suit le modèle : Lapin réécrit un fichier à chaque enregistrement, et le moteur de rendu le recharge d’un clic, en gardant ses matériaux.
---

**Fichier → Exporter → Envoyer au moteur de rendu…** écrit le modèle dans un fichier que lit un moteur de rendu, et tient ce fichier à jour. À chaque enregistrement du projet, Lapin réécrit le fichier au même endroit, sous le même nom. Dans le moteur de rendu, vous appuyez sur un bouton pour le recharger, et ce que vous y avez préparé (matériaux, plantes, personnages, lumières) reste.

- **Twinmotion** lit un fichier GLB. Il fonctionne avec Lapin tel quel.
- **D5 Render** lit un fichier FBX, que Lapin écrit grâce à l’**extension FBX** gratuite. Sans elle, D5 est grisé dans la boîte de dialogue ; **Installer depuis la boutique** ouvre l’extension dans Fichier → Extensions…, puis envoyez de nouveau vers D5.
- **Autre (GLB)** écrit le même GLB pour tout autre programme qui recharge un fichier (Blender, une visionneuse web).

Envoyer au moteur de rendu ne fonctionne que dans l’application de bureau : le navigateur n’a pas de fichier qu’il pourrait tenir à jour. Dans le navigateur, utilisez **Exporter 3D…** (voir [Import et export](import-export.md)).

![Envoyer au moteur de rendu, avec Twinmotion choisi](shots/send-to-renderer.webp)

## Envoyer le modèle

1. Enregistrez le projet une fois, pour que le fichier ait un dossier. Par défaut, il va à côté du projet, comme *Maison.render.glb* pour *Maison.lapin* ; **Choisir…** le place ailleurs.
2. Choisissez le **Moteur de rendu**.
3. Choisissez la **Vue** : **tout le modèle**, ou une vue 3D enregistrée, qui envoie ce que cette vue montre. Avec des phases, choisissez la **Phase** pour envoyer le bâtiment tel qu’il est à sa fin. L’**Origine** est le point de base du projet sauf choix contraire, pour que le modèle reste en place dans le moteur de rendu quand le point de topographie bouge.
4. **Inclure** : les **lumières du modèle** (les luminaires surfaciques deviennent des spots, et la boîte de dialogue le dit), les **caméras des vues** (une par vue 3D enregistrée, nommée d’après elle) et **le soleil**, au jour et à l’heure de **Vue → Soleil et ombres**.
5. **Plantes**: **Plantes réalistes de Lapin** / **Volumes simples (à remplacer dans le moteur de rendu)** ([Le modèle réaliste](#le-modèle-réaliste)).
6. Laissez coché **Tenir à jour (réécrire à l’enregistrement)** et cliquez sur **Envoyer**.

La première fois, importez le fichier dans le moteur de rendu comme n’importe quel modèle. Ensuite, après chaque enregistrement dans Lapin, appuyez sur **Reimport** dans Twinmotion ou sur **Reload** dans D5. Lapin ne demande jamais lui-même au moteur de rendu de recharger : aucun des deux programmes ne le permet à un autre sans son propre plugin.

Envoyer vers un moteur de rendu qui a déjà un lien modifie ce lien : le fichier reste où il est, et **Mettre à jour et écrire** le réécrit aussitôt avec les nouvelles options. Pour une deuxième copie ailleurs, cliquez sur **Nouveau lien…** à côté du fichier.

## Le modèle réaliste

Le fichier contient le modèle tel que la vue 3D le montre dans **Vue → Qualité d’affichage → Réaliste**, et non ses volumes simples colorés. **Arbres, arbustes, haies, gazon et cultures** sont les plantes de la vue réaliste elle-même, chacune telle qu’elle s’y trouve (le même tronc, les mêmes branches et feuilles, la même place, la même rotation, taille et teinte), y compris celles qu’ajoute une extension (les tomates, le maïs et les fleurs du potager). Le fichier garde une copie de chaque sorte de plante et la place de nombreuses fois : un champ de mille plantes reste léger, et Twinmotion le reprend en instances. **Les matériaux portent leurs textures** (brique, béton, bois, enduit, pierre, carrelage) dans leur couleur et à leur taille ; un matériau avec sa propre image garde son image. Les matériaux des plantes sont peu nombreux et nommés d’après ce qu’ils sont, *Leaves (…)*, *Grass (…)*, *Bark (…)*, pour que vous puissiez les remplacer dans le moteur de rendu.

Chaque plante est un objet à part sous sa plantation (*Tilleul 1*, *Tilleul 2*…). Si vous préférez les arbres du moteur de rendu, choisissez **Volumes simples (à remplacer dans le moteur de rendu)**. Les plantes réalistes vont dans les fichiers GLB ; le fichier FBX pour D5 porte pour l’instant les volumes simples (avec les textures). Une plantation modifiée juste avant l’écriture du fichier (un enregistrement automatique d’une session partagée) part une fois comme son volume simple, et les notes du lien le disent ; l’enregistrement suivant ou **Écrire maintenant** remet ses plantes. Le ciel, le sol autour du terrain et les effets de lumière appartiennent au moteur de rendu.

## Ce que le moteur de rendu garde

Twinmotion et D5 reconnaissent ce que vous avez préparé au nom de l’objet, au nom du matériau et à la place de l’objet dans l’arborescence du fichier. Lapin garde les trois identiques d’une écriture à l’autre :

- **Les objets gardent leur nom.** Chaque élément est nommé d’après son nom et son GlobalId à la première écriture, et garde ce nom même si vous le renommez dans Lapin.
- **Les matériaux gardent leur nom.** Un matériau garde le nom qu’il avait à la première écriture du fichier, même si vous le renommez dans Lapin, pour que le moteur de rendu ne perde pas ce que vous lui avez donné. Un nouveau matériau arrive sous son propre nom. Pour donner quand même les nouveaux noms au fichier, choisissez **Renommer les matériaux dans le moteur de rendu…** dans l’état du lien (plus bas) : le moteur de rendu voit alors chaque matériau renommé comme un nouveau, sans ce que vous y aviez réglé. Annuler rétablit les anciens noms.
- **L’arborescence ne change pas** : le projet, le bâtiment, un groupe par niveau, les éléments. Un élément déplacé vers un autre niveau change de place dans l’arborescence, et Twinmotion réinitialise ce que vous avez modifié sur cet objet. Après une telle écriture, l’état du lien montre un avertissement, avec les éléments nommés dans son info-bulle. Si vous déplacez souvent des éléments entre niveaux, cochez **À plat (sans niveaux)** : chaque élément est alors directement sous le bâtiment, et un changement de niveau ne change rien à l’arborescence.

Les matériaux quittent Lapin complets (couleur, textures, rugosité, aspect métallique, verre), si bien qu’un matériau réinitialisé par le moteur de rendu reste correct.

## Le lien dans la barre d’état

![L’état du lien dans la barre du bas](shots/send-to-renderer-status.webp)

Chaque lien apparaît dans la barre du bas comme *Twinmotion · Maison.render.glb · 12:03* : le moteur de rendu, le fichier et l’heure de la dernière écriture. Il tourne pendant l’écriture du fichier et devient rouge si elle a échoué (un fichier verrouillé par un autre programme, un dossier sans droit d’écriture) ; son info-bulle dit pourquoi. L’enregistrement n’échoue jamais à cause d’un lien.

Cliquez dessus pour son menu :

- **Écrire maintenant** écrit le fichier aussitôt, même si rien n’a changé.
- **Modifier…** ouvre la boîte de dialogue sur ce lien.
- **Renommer les matériaux dans le moteur de rendu…** donne au fichier les noms actuels des matériaux (voir plus haut).
- **Afficher dans le dossier** ouvre le dossier du fichier.
- **Ouvrir dans Twinmotion** ou **Ouvrir dans D5 Render** ouvre le fichier avec le programme que votre ordinateur utilise pour ce type de fichier.
- **Arrêter** supprime le lien. Le fichier reste où il est ; le moteur de rendu garde sa scène.

Un lien fait partie du projet : il est enregistré avec lui, revient à l’ouverture du projet et s’annule comme toute modification.
