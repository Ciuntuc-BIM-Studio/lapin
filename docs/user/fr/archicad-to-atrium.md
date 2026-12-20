---
title: D’Archicad vers le CDE
order: 128
summary: Envoyez le modèle ouvert dans Archicad vers votre projet CDE comme document de référence en une seule commande, sans ouvrir Lapin, grâce à Tapir et à un jeton d’accès personnel.
---

Si votre agence dessine dans Archicad et conserve ses documents sur un serveur CDE (Atrium Server, tel que cde.lapinbim.com), un petit script permet d’enregistrer le modèle ouvert au format IFC et de l’ajouter à un projet comme **document de référence de type Modèle**, depuis le terminal, avec Lapin fermé. Le script est `scripts/archicad-to-atrium.mjs` dans le dépôt de Lapin. Il nécessite Node 22 et rien d’autre (aucun paquet supplémentaire).

Avec Lapin ouvert, l’autre méthode passe par **Fichier → Collaborer → Archicad : Recevoir…**, puis **Enregistrer sur le serveur** ; cette page traite du cas où vous souhaitez uniquement envoyer le fichier vers le CDE.

## Configuration initiale (une seule fois)

1. **Installez Tapir** dans Archicad : téléchargez l’extension correspondant à votre version d’Archicad depuis [la page des versions de Tapir](https://github.com/ENZYME-APD/tapir-archicad-automation/releases) (licence MIT), placez-la dans le dossier des extensions d’Archicad et redémarrez Archicad. Le script nécessite **Tapir 2.0 ou plus récent** ; il le signale si la version est plus ancienne.
2. **Créez un jeton d’accès** dans le CDE : connectez-vous au serveur, ouvrez **Jetons d'accès**, puis **New token**, donnez-lui un nom, la portée **read+write** et une date d’expiration, puis copiez-le lorsqu’il s’affiche (il n’est affiché qu’une seule fois).
3. **Placez le jeton dans votre environnement**, jamais en ligne de commande, dans un projet ou dans une conversation :

   ```sh
   export ATRIUM_TOKEN=atrium_pat_…
   ```

   Sous Windows PowerShell : `$env:ATRIUM_TOKEN = "atrium_pat_…"`. Un jeton cesse de fonctionner à son expiration, et vous pouvez le révoquer à tout moment depuis le même panneau.

## Exécution

Ouvrez le projet dans Archicad, puis, depuis le dossier de Lapin :

```sh
node scripts/archicad-to-atrium.mjs --project <the project's id>
```

Le script détecte l’instance Archicad en cours d’exécution (ports 19723–19744), enregistre l’IFC dans un fichier temporaire avec le traducteur d’export qu’utiliserait la boîte de dialogue Enregistrer d’Archicad, l’envoie au serveur et affiche ce qui a été ajouté : la taille du fichier et son SHA-256, l’identifiant du document et son dossier. Le fichier temporaire est ensuite supprimé. Sans `--project`, il utilise votre unique projet, ou en affiche la liste.

| Option | Rôle |
|---|---|
| `--server <url>` | Adresse du CDE ; `https://cde.lapinbim.com` par défaut. Pour un serveur sur votre propre ordinateur, `http://127.0.0.1:5280`. |
| `--project <id>` | Le projet ; s’il est omis et que vous en avez plusieurs, le script les liste. |
| `--title`, `--discipline`, `--phase`, `--folder` | Les champs du document. Le dossier est par défaut celui du type Modèle. |
| `--port <n>` | Quelle instance d’Archicad utiliser lorsque plusieurs sont ouvertes ; `--list-instances` les affiche avec le nom de leur projet. |
| `--translator <name>` | Un traducteur d’export IFC par son nom ; `--list-translators` les affiche. `--elements` choisit alors ce qui est exporté. |
| `--ifczip` | Enregistre un fichier compressé `.ifczip` (écrit par Archicad), beaucoup plus léger. |
| `--out <file>` | Conserve le fichier IFC à cet emplacement. |
| `--no-project-info` | Ne propose pas les informations du projet (Project Info) d’Archicad (voir ci-dessous). |
| `--dry-run` | Exporte le fichier et s’arrête ; rien n’est envoyé au serveur. |

Codes de sortie : 0 terminé, 1 échec, 2 mauvaise utilisation, 3 erreur Archicad ou Tapir, 4 erreur du serveur (jeton, droits, refus).

Après le modèle, le script lit les **Informations sur le projet** (Project Info) d’Archicad et les propose aux informations du projet sur le serveur (outil MCP `cde_project_info_propose`, source Archicad, en nommant le document qui vient d’être ajouté). Il affiche le numéro de la proposition et le nombre de modifications qu’elle contient, ou indique que rien ne diffère. Un propriétaire l’applique dans l’onglet **Publishing → Project information** du CDE ; rien ne change sur le serveur jusque-là. Si une boîte de dialogue est ouverte dans Archicad, ou si le serveur est antérieur à cette fonctionnalité, le script le signale et le modèle reste ajouté. `--no-project-info` ignore cette étape.

## Bon à savoir

- Le script ne fait que **lire** depuis Archicad et enregistrer un seul fichier dans le dossier temporaire. Il n’enregistre, ne modifie ni ne ferme votre projet.
- Archicad répond « ongoing user input » tant qu’une commande ou une boîte de dialogue est ouverte ; le script attend qu’il soit disponible.
- Le **mode démo** d’Archicad exporte le modèle normalement. Un traducteur nommé peut être refusé (l’export indique alors « Failed to save the project as IFC ») ; omettez `--translator` pour utiliser le traducteur par défaut d’Archicad.
- Un fichier jusqu’à 12 Mio passe directement dans l’appel ; un fichier plus volumineux utilise le téléversement reprenable du serveur, par blocs, et reprend là où il s’est arrêté lors d’une nouvelle exécution.
- Le jeton n’est envoyé qu’à l’adresse MCP du serveur ; il n’est jamais écrit sur le disque par le script.

## Depuis la palette Python d’Archicad

Le script est un programme en ligne de commande. Si votre palette Python exécute un Python standard, elle peut le lancer avec `subprocess.run(["node", "scripts/archicad-to-atrium.mjs", "--project", "<id>"], env={**os.environ, "ATRIUM_TOKEN": token})`, en prenant le jeton dans l’environnement. Nous n’avons pas testé cela depuis la palette : exécutez-le depuis un terminal si cela ne fonctionne pas là.
