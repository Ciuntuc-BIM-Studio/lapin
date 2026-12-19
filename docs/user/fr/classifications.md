---
title: Classifications et paramètres
order: 91
summary: Codes Uniclass, OmniClass, CCI ou propres à l’agence sur les éléments et les types, notes clés, paramètres définis une fois pour tout le projet, et leur transmission vers l’IFC et les étiquettes.
---

Une classification attribue à chaque élément un code issu d’un système utilisé par votre agence ou votre pays : Uniclass `Ss_25_10`, un numéro OmniClass, un code CCI, ou une note clé (keynote) qui vous est propre. **Gérer → Paramètres du projet… → Classifications…** regroupe les systèmes et les paramètres partagés du projet.

![Gérer → Paramètres du projet… → Classifications](shots/classifications-dialog.webp)

> Lapin ne fournit **aucun système de classification** : leurs licences vous appartiennent. Vous importez un système depuis un tableau que vous possédez, ou créez le vôtre.

## Systèmes

L’onglet **Systèmes** liste les classifications du projet, chacune avec son nombre d’éléments de nomenclature et le nombre d’éléments et de types qui l’utilisent.

1. **Nouveau** crée un système vide. Nommez-le et renseignez sa **Source** (à qui il appartient : l’éditeur, l’agence) ainsi que son **Édition**.
2. **Importer des éléments depuis un tableau…** lit un fichier CSV ou Excel, ou des cellules collées : un code, un intitulé et le code du parent. Voir *Importer un tableau…* pour la correspondance des colonnes, l’aperçu et l’import.
3. L’arborescence affiche les postes ; **Rechercher un code ou un intitulé** permet d’y filtrer.
4. **Classifier des éléments depuis un tableau…** attribue des codes à de nombreux éléments à la fois : un tableau d’éléments (par GlobalId, repère ou nom) et leurs codes dans ce système.
5. **Exporter CSV…** réécrit le système dans un fichier CSV que Lapin sait relire. **Supprimer** supprime un système avec ses codes (une confirmation s’affiche en indiquant combien d’éléments et de types perdent les leurs).

## Codes sur les éléments et les types

Sélectionnez un élément : **Propriétés → Classification** propose **Classifier…**. Choisissez un système, recherchez le code dans son arborescence et cliquez dessus. Chaque système n’attribue qu’un seul code à un élément ; le **×** à côté retire le code. Plusieurs éléments sélectionnés d’un même genre le reçoivent ensemble.

Le code d’un type appartient au type : les éléments de ce type le portent, sauf s’ils ont un code qui leur est propre.

![Le groupe Classification dans Propriétés](shots/classification-properties.webp)

### Notes clés

Un système n’a pas besoin de venir d’un éditeur. Lorsque vous recherchez un code absent du système, **Utiliser « … » comme nouveau code** l’ajoute au système comme poste qui vous est propre, avec l’intitulé que vous tapez après le code (`K12 Joint coupe-feu`). Les notes clés de l’agence s’enrichissent au fur et à mesure de leur utilisation.

## Dans les étiquettes

Une étiquette, une nomenclature ou un texte lit le code : `{classification.code}` et `{classification.title}` écrivent le premier code porté par l’élément, `{classification.Uniclass}` le code du système portant ce nom.

## IFC

Les classifications sont exportées en IFC telles qu’IFC lui-même les stocke : chaque système devient un `IfcClassification`, et chaque code un `IfcClassificationReference` relié aux éléments et types qui le portent (avec les références parentes imbriquées). Lorsque Lapin ouvre un fichier IFC qui en contient, chaque classification devient un système du projet et chaque référence devient l’un de ses postes, affecté aux éléments et types associés. Un modèle Lapin conserve ainsi ses codes à l’aller comme au retour en IFC.

## Paramètres partagés

L’onglet **Paramètres partagés** conserve les définitions des paramètres du projet, afin qu’un paramètre ait le même sens partout : étiquettes, nomenclatures et types le retrouvent par son nom.

Une définition comprend un **Nom**, un **Genre** (texte, nombre, longueur, surface, angle, booléen ou choix), le **Jeu de propriétés** dans lequel il part en IFC (vide : `Lapin_Parameters` ; un jeu à vous ne commence jamais par `Pset_`, qu’IFC réserve aux siens), ses **Choix** pour un paramètre à choix (séparés par des virgules) et une **Description**. **Nouveau** ouvre le formulaire, **Ajouter** ou **Enregistrer** le valide, et un clic sur un nom permet de le modifier. Supprimer une définition laisse intacts les paramètres déjà présents sur les éléments.

Un paramètre que vous ajoutez dans Propriétés avec le nom d’une définition en prend automatiquement le genre et le jeu. **Exporter .lapinparams…** et **Importer .lapinparams…** transfèrent les définitions vers un autre projet.

![Paramètres partagés](shots/classifications-params.webp)
