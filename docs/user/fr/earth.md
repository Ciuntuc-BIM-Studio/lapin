---
title: Murs en terre (expérimental)
order: 52.5
summary: Expérimental. Murs en pisé, adobe, bauge et blocs de terre comprimée : leur matériau, leurs règles constructives (épaisseur, élancement, ouvertures, densité de murs, soubassement, chaînage) et leurs vérifications sur l’analyse structurelle, selon des méthodes publiques avec vos propres valeurs.
---

> **Expérimental.** Valeurs indicatives et méthodes publiques ; ne remplace pas une étude par un ingénieur qualifié ; Ciuntuc BIM Studio décline toute responsabilité quant aux résultats.

**Murs en terre…** dans le groupe **Terre (expérimental)** de l’onglet **Structure** ouvre les murs en terre du projet : chacun avec ses règles constructives, mesurées sur le modèle, et ses vérifications de dimensionnement, calculées sur l’[analyse structurelle](analysis.md).

![La boîte de dialogue Murs en terre](shots/earth-walls.webp)

Lapin n’embarque **aucune valeur réglementaire** ni aucun texte ou tableau d’une norme. Les vérifications sont des méthodes publiques d’ingénierie pour la maçonnerie non armée, appliquées à la terre ; chaque coefficient et chaque limite sont les vôtres, saisis d’après la norme ou le guide selon lequel vous dimensionnez. Là où Lapin propose une valeur par défaut, il s’agit d’une valeur indicative arrondie propre à Lapin, et il l’indique.

## Le matériau terre

Un matériau est considéré comme de la terre lorsque son nom ou sa catégorie l’indique (rammed earth, pisé, Stampflehm, pământ bătut, tapial, taipa, adobe, mud brick, Lehmstein, chirpici, vălătuci, cob, bauge, CSEB, CEB, BTC, light earth, Leichtlehm, wattle and daub, earth plaster), ou lorsqu’il porte le jeu de propriétés propre à Lapin **Lapin_Earth**. Un matériau IFC importé portant un tel nom est lu comme de la terre pour les vérifications uniquement ; rien n’est ajouté aux murs importés. Tant que vous ne donnez pas votre propre couleur à un matériau terre, il est dessiné dans un ocre chaud (#b3875c, la couleur d’un mur en pisé) avec un aspect rugueux et mat en 3D et dans les rendus ; la couleur que vous réglez dans le matériau l’emporte toujours.

L’onglet **Matériaux** de la boîte de dialogue liste les matériaux terre et leurs valeurs, chacun avec l’endroit où elles ont été lues :

![Les valeurs d’un matériau terre](shots/earth-material.webp)

- **Technique** : pisé, adobe, bauge, blocs de terre comprimée (CSEB/BTC), terre allégée, torchis, enduit terre. Les trois derniers ne sont pas porteurs.
- **fc** : la résistance en compression (MPa), caractéristique ou testée ; **ft** : la résistance en traction par flexion (0 ou vide : pas de traction) ; **c** et **μ** : la cohésion et le frottement sur les lits ou levées ; **E** (MPa) ; la **masse volumique** (kg/m³).
- **Stabilisant** (aucun, ciment, chaux, autre), **Testé**, et les classes de résistance et d’application telles que vous les nommez.
- **Valeurs indicatives** remplit fc et la masse volumique de la technique d’après la recherche publique : pisé fc 0,9 MPa (Bui & Morel 2014 : 0,9–1,35 MPa), masse volumique 1900 kg/m³ (Gerard et al. 2015 : 1732–2020 kg/m³) ; adobe 0,77 MPa (Varum et al. : murets 0,77–1,57 MPa) ; bauge 1,45 MPa et 1676 kg/m³ (thèses de Plymouth, non vérifié) ; BTC/CSEB 1,5 MPa (Auroville Earth Institute, humide, non vérifié). Vos propres valeurs l’emportent toujours.

Sans E propre, le E du matériau vaut **K_E · fc**, avec K_E égal à 150 par défaut (rapport E/fc de Bui & Morel 2014 pour le pisé, indicatif ; **Valeurs terre → K_E**). ν vaut 0,22 (Bui & Morel 2014). Chaque modification constitue une étape d’annulation (`earth.setMaterial`).

## Dans l’analyse

Les murs en terre sont analysés comme des coques, comme les murs en maçonnerie : élastiques linéaires, isotropes, avec le E du matériau. La terre ne reprend pas la traction ; les coques élastiques ne le modélisent pas, et les vérifications ci-dessous en tiennent compte. Le faible E de la terre rend les murs souples, si bien que des planchers plus rigides au-dessus attirent davantage la charge : les notes du calcul le signalent. Un mur qui ne précise pas sa fonction porteuse est considéré comme porteur lorsqu’il est en terre, comme pour la maçonnerie.

Les **Vérifications** de l’analyse listent les murs en terre dans le tableau des murs, et **Colorer le modèle selon le taux de travail** les colore, avec la mention sous la légende :

![Murs en terre colorés selon l’utilisation](shots/earth-utilisation.webp)

## Les vérifications et leur origine

Chaque vérification lit les efforts de chaque mur à son pied, à mi-hauteur et en tête dans chaque combinaison (les combinaisons ultimes ; les combinaisons caractéristiques en format contraintes admissibles), et conserve le cas le plus défavorable.

- **Résistance de calcul** f_d selon le **format de sécurité** que vous choisissez : **Coefficients partiels** f / γM (γM = 2,0 par défaut : valeur arrondie indicative de Lapin, non issue d’une norme), **Réduction de capacité** φ · f (φ en compression, cisaillement et flexion : les vôtres, sans valeur par défaut), **Contraintes admissibles** f / FS (FS : le vôtre, sans valeur par défaut ; il lit les combinaisons caractéristiques). Sans son coefficient, un format ne vérifie rien et le signale.
- **Compression en tête et en pied** : une section qui ne reprend pas la traction reprend N à une excentricité e sur la largeur t − 2e uniquement, donc N_Rd = Φ · f_d · l · t avec Φ = 1 − 2e/t, e = m/n + ea (ea = t/30 par défaut). C’est le bloc de contrainte classique d’un matériau sans traction (analyse de la maçonnerie de Heyman).
- **Compression avec élancement à mi-hauteur**, selon la **Méthode Φ** que vous choisissez : **Flambement élastique (comme la maçonnerie)**, la réduction utilisée par les vérifications de maçonnerie de Lapin, appliquée à la terre par analogie ; **Simplifiée** : Φ = a − b (h_ef/t)², avec vos a et b ; **Votre table k** : Φ = k(h_ef/t, e/t), votre tableau, interpolé. h_ef = ρ h, ρ = 1 par défaut (la hauteur libre).
- **Coulissante** dans le plan du mur : loi de frottement de Coulomb sur un lit ou une levée, τ = c + μσ sur la longueur comprimée (toute la longueur tant que e ≤ l/6, sinon 3(l/2 − e)) ; V_Rd = coefficient · τ · t · l_c. **Coupure de capillarité en pied** prend μ = 0 à cet endroit ; **Plafond de cisaillement** limite τ.
- **Flexion dans le plan du mur** avec N : la zone comprimée est un bloc rectangulaire de α f_d (α = 0,85 par défaut, valeur de Lapin), x = N/(α f_d t), M_Rd = N (l − x)/2.
- **Flexion hors du plan du mur**, par mètre : le même bloc sur l’épaisseur, m_Rd = n (t − x)/2. **Compter un ft testé** ajoute la formule élastique de Navier m_Rd = f_t,d t²/6 + n t/6, et le plus grand des deux est retenu.
- **Appui sous une barre** reposant sur le mur (une poutre, un linteau, une solive) : σ = F/(b a) ≤ f_d, avec l’effort total d’extrémité, b la largeur de la barre et a la longueur d’appui (l’épaisseur du mur par défaut).

## Les règles constructives

Mesurées sur le modèle à chaque demande, chacune face à la limite que vous donnez dans **Valeurs terre → Limites des règles constructives** (aucune n’est embarquée : laissée vide, une règle est mesurée sans recevoir de verdict) :

![Les valeurs terre](shots/earth-values.webp)

- **Épaisseur** : celle du noyau.
- **Élancement h/t** : h étant la hauteur du mur moins sa zone de chaînage.
- **Longueur non contreventée L/t** : le plus long tronçon entre des murs qui le contreventent (le rencontrant à 60° ou plus, d’au moins la **Longueur de mur de contreventement**) ; la règle les nomme.
- **Niveaux** avec des murs en terre, et **Hauteur du mur**.
- **Ouvertures** : la plus large, leur somme sur la longueur du mur, la plus petite distance à un angle, le trumeau le plus étroit entre deux ouvertures.
- **Densité de murs par direction** : l’aire en plan des murs en terre (L · t) selon X et selon Y (±30°) rapportée aux planchers du niveau.
- **Chaînage** : une zone de chaînage en haut du type de mur, ou une poutre le long de son sommet ; **Un chaînage est requis** en fait une règle.
- **Hauteur du socle** : les zones inférieures du type dans un matériau qui n’est pas de la terre (une zone de soubassement en béton).

Un mur en terre sur un soubassement en béton sous un chaînage est un type de mur à zones ordinaire : **Ajouter les types de murs indicatifs** en ajoute quatre, indicatifs : Pisé 450 sur soubassement béton, Adobe 400 + enduit terre 2 × 20, Bauge 500, BTC 300 + enduit chaux.

## Propriétés du mur et nomenclature

Un mur en terre sélectionné affiche **Vérifications terre (expérimental)** dans ses propriétés : ses règles, ses vérifications et la mention. Une nomenclature du type **Murs en terre (expérimental)** place le tableau sur une feuille et dans le PDF, avec la mention sur sa dernière ligne.

Tout est déduit du modèle à chaque demande, jamais stocké. Chaque modification des valeurs terre constitue une étape d’annulation (`earth.setProject`) ; un invité d’une session partagée autorisé à modifier peut également les changer.
