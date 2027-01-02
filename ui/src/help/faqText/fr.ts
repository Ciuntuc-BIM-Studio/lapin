/** Ask Lapin's FAQ in French (see ../faq.ts): an entry's questions, answer, button and keywords; the UI names are the ones of i18n/fr.ts. */
import type { FaqTable } from '../faq';

const FR: FaqTable = {
  units: {
    q: ['Comment passer les unités en mètres, centimètres ou pieds ?', 'Puis-je travailler en pieds et en pouces ?', 'Où règle-t-on l’unité de mesure ?'],
    keywords: ['unite', 'unites', 'metre', 'metres', 'centimetre', 'centimetres', 'millimetre', 'millimetres', 'pied', 'pieds', 'pouce', 'pouces', 'imperial', 'metrique', 'mesure', 'mesures', 'longueur', 'longueurs'],
    a: 'Gérer → Normes de dessin → Projet → Unités (ou cliquez sur Unités en bas de la fenêtre) : millimètres, centimètres, mètres, pieds et pouces, ou pouces. Toutes les longueurs des panneaux, de la saisie directe, de la ligne de commande et des cotes la suivent ; le projet garde les mètres en interne, donc la changer ne modifie jamais le modèle. Un style de cote peut aussi avoir sa propre unité.',
    label: 'Ouvrir les Normes de dessin',
  },
  'copy-move': {
    q: ['Comment copier un mur ?', 'Comment déplacer un élément ?', 'Je fais glisser un mur et rien ne se passe'],
    keywords: ['copier', 'copie', 'copies', 'copiez', 'dupliquer', 'duplique', 'duplication', 'deplacer', 'deplace', 'deplacement', 'deplacez', 'glisser', 'glisse', 'coller', 'cloner', 'decaler'],
    a: 'Sélectionnez l’élément, puis Copier (ou tapez CO et Entrée) : cliquez sur un point de base puis sur un second point ; la copie continue jusqu’à Entrée ou Échap. Déplacer (M) fonctionne de la même façon. Ou faites glisser : la croix au milieu d’un élément sélectionné le déplace ; maintenez Ctrl (⌘ sur Mac) en la faisant glisser pour déposer une copie. Appuyer puis relâcher donne aussi à une commande ses deux points.',
    label: 'Lancer Copier',
  },
  'import-dwg-pdf': {
    q: ['Puis-je importer un DWG ou un PDF ?', 'Comment importer un dessin de CAO ?', 'Puis-je décalquer un plan AutoCAD ?'],
    keywords: ['importer', 'importe', 'import', 'importation', 'dwg', 'dxf', 'pdf', 'autocad', 'cao', 'dao', 'dessin', 'calquer', 'decalquer', 'calque', 'fond', 'plan', 'lier', 'image'],
    a: 'DXF, oui : Dessin → Importer DXF amène ses lignes dans le plan comme un dessin sur lequel vous pouvez vous accrocher et que vous pouvez modifier, et cocher « Comme lien » dans sa boîte de dialogue garde le DXF lié, en lecture seule (Fichier → Lier IFC fait de même pour un IFC). DWG aussi : Fichier → Importer DXF ou DWG… lit, dans la même boîte de dialogue, un DWG enregistré par AutoCAD 2004 à 2018 (et par les programmes qui écrivent ces versions) ; ses hachures, cotes, ellipses et splines ne sont pas encore lues depuis un DWG, donc pour elles, ou pour un DWG plus ancien ou de 2007, enregistrez-le en DXF depuis votre logiciel de CAO (Enregistrer sous → DXF) et importez celui-ci. PDF ou image : Fichier → Importer un PDF ou une image… (ou Dessin → PDF ou image) l’amène pour le décalquer ; les lignes d’un PDF vectoriel arrivent comme un dessin à l’échelle à laquelle il a été tracé (Dessiné au 1:), ses images et tout PNG ou JPEG comme des images translucides, et Dessin → Mettre l’image à l’échelle règle la taille d’une image à partir de deux points.',
    label: 'Importer DXF',
  },
  'roof-gables': {
    q: ['Comment faire un pignon sur un toit ?', 'Comment faire une mansarde ou un toit brisé ?', 'Pourquoi un mur traverse-t-il le toit ?'],
    keywords: ['toit', 'toits', 'toiture', 'toitures', 'pignon', 'pignons', 'mansarde', 'mansardes', 'mansarde', 'brise', 'egout', 'egouts', 'pente', 'pentes', 'debord', 'combles', 'mur', 'murs', 'traverse', 'depasse'],
    a: 'Sélectionnez le toit : sa section dans l’inspecteur contient la forme (à quatre pans, à deux pans, monopente, mansardé, plat), la pente, et chaque bord avec son genre (égout ou pignon), sa pente et son débord. Un toit mansardé avec des bords de pignon est un toit brisé. Les murs du niveau du toit s’arrêtent sous lui et montent d’eux-mêmes jusqu’à ses pignons ; un mur d’un autre niveau le suit après Architecture → Attacher au toit (AR).',
    label: 'Aller à l’onglet Architecture',
  },
  levels: {
    q: ['Comment ajouter un niveau ou changer sa hauteur ?', 'Comment créer un nouvel étage ?', 'Où règle-t-on les cotes des niveaux ?'],
    keywords: ['niveau', 'niveaux', 'etage', 'etages', 'hauteur', 'hauteurs', 'cote', 'cotes', 'altitude', 'sous-sol', 'sol', 'base', 'sommet', 'superieur', 'rez', 'chaussee', 'plancher'],
    a: 'Dans le navigateur du projet, Niveaux → + ajoute un niveau au-dessus. Sélectionnez un niveau pour voir dans l’inspecteur son niveau de base et son niveau supérieur, au-dessus ou au-dessous de ±0,00 ; sa hauteur est ce qui se trouve entre les deux. Déplacer la base laisse le niveau supérieur où il est.',
  },
  'sheets-pdf': {
    q: ['Comment imprimer ou exporter en PDF ?', 'Comment créer une feuille ?', 'Comment exporter les plans ?'],
    keywords: ['imprimer', 'impression', 'imprime', 'pdf', 'exporter', 'exporte', 'export', 'feuille', 'feuilles', 'planche', 'planches', 'papier', 'dxf', 'plans', 'mise', 'page'],
    a: 'Dans le navigateur du projet, Feuilles → + crée une feuille ; faites glisser des vues dessus. Dans la barre d’une feuille, PDF et DXF l’exportent. Les vues gardent leur échelle et restent liées au modèle.',
  },
  walls: {
    q: ['Comment dessiner des murs ?', 'Comment changer le type d’un mur ?'],
    keywords: ['mur', 'murs', 'paroi', 'parois', 'cloison', 'cloisons', 'dessiner', 'dessine', 'tracer', 'trace', 'type', 'types', 'couches', 'epaisseur', 'epaisseurs'],
    a: 'Architecture → Mur (ou tapez WA) : cliquez sur le début, puis sur chaque angle ; Entrée ou Échap termine. Les angles se raccordent d’eux-mêmes. Le type (ses couches et son épaisseur) se choisit dans la barre pendant le dessin, ou se change pour un mur sélectionné dans l’inspecteur ; Architecture → Types de murs modifie les types.',
    label: 'Dessiner un mur',
  },
  stairs: {
    q: ['Comment faire un escalier ?', 'Comment dessiner un escalier ?', 'Comment changer la forme ou les marches d’un escalier ?'],
    keywords: ['escalier', 'escaliers', 'marche', 'marches', 'contremarche', 'contremarches', 'giron', 'volee', 'volees', 'palier', 'paliers', 'limon', 'helicoidal', 'colimacon', 'balance', 'balancees', 'monter', 'etage'],
    a: 'Architecture → Escalier (ST) : cliquez sur le pied de l’escalier (le milieu de sa première contremarche), puis sur un point dans la direction où il monte ; pour un escalier en L ou en U, un troisième clic, à gauche ou à droite, fixe le sens du virage. Il monte de son niveau à celui du dessus, et Lapin calcule les contremarches et les girons à partir de la hauteur et des règles du type. Sa forme (droit, avec palier, en L, en U, à marches balancées, hélicoïdal, courbe…), sa largeur, ses règles et son garde-corps viennent du type : Architecture → Types d’escaliers, et Escalier par esquisse dessine n’importe quel contour.',
    label: 'Dessiner un escalier',
  },
  'save-open': {
    q: ['Comment enregistrer mon projet ?', 'Où est mon fichier ?', 'Comment ouvrir un projet ?'],
    keywords: ['enregistrer', 'enregistre', 'sauvegarder', 'sauvegarde', 'sauver', 'ouvrir', 'ouvre', 'fichier', 'fichiers', 'projet', 'projets', 'telecharger', 'perdu', 'perdre', 'recuperer', 'recuperation', 'retrouver'],
    a: 'Fichier → Enregistrer (Ctrl S) écrit un fichier .lapin. Sur le poste de travail, il l’enregistre là où vous l’avez choisi ; dans le navigateur, Chrome et Edge enregistrent dans le même fichier, Safari et Firefox le téléchargent. Le travail non enregistré est conservé au fil de l’eau : après un plantage, l’écran de démarrage propose de le récupérer.',
  },
  sections: {
    q: ['Comment faire une coupe ?', 'Comment faire les façades ?'],
    keywords: ['coupe', 'coupes', 'section', 'sections', 'elevation', 'elevations', 'facade', 'facades', 'vue', 'vues', 'couper', 'trait'],
    a: 'Dans le navigateur du projet, Coupes → + puis tracez la ligne de coupe dans un plan (deux clics, puis le côté vers lequel elle regarde) ; Élévations → + crée les quatre élévations. Chacune s’ouvre dans un onglet et est dessinée à partir du modèle, toujours à jour.',
  },
};

export default FR;
