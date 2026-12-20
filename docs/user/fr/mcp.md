---
title: Connecter un agent IA
order: 129
summary: Laissez un agent IA (Claude Code, Claude Desktop, Gemini CLI, OpenCode avec un modèle local, ou tout client MCP) travailler dans le Lapin que vous avez ouvert : ? → Connecter un agent IA donne les commandes à copier ; ses modifications apparaissent aussitôt et comptent chacune pour une étape d’annulation.
---

Un agent IA peut piloter le Lapin que vous avez ouvert, au moyen des mêmes commandes que l’interface. Il lit la maquette, ajoute et modifie des éléments, demande des quantités et des dessins, rédige des documents et enregistre. Ce qu’il fait s’affiche aussitôt dans la fenêtre, et **chacune de ses modifications compte pour une étape d’annulation**, si bien que Ctrl+Z l’annule comme tout ce que vous avez fait vous-même.

La connexion utilise le Model Context Protocol (MCP), le moyen standard dont les clients IA dialoguent avec les logiciels, via un petit script fourni avec Lapin. Elle fonctionne **uniquement avec l’application de bureau** : la version navigateur de Lapin ne dispose pas de moteur sur votre ordinateur qu’un agent puisse joindre.

## Ce dont vous avez besoin

- L’application de bureau Lapin, **ouverte** pendant que l’agent travaille. Si plusieurs Lapin sont ouverts, l’agent indique lesquels le sont et vous en désignez un (voir ci-dessous).
- **Node.js 22 ou plus récent** sur l’ordinateur (nodejs.org). Lapin ne l’installe pas. Dans un terminal, `node --version` indique la version installée.
- Un client IA qui exécute des serveurs MCP sur votre ordinateur : Claude Code, Claude Desktop, Gemini CLI ou un autre.

## Se connecter depuis l’application installée

1. Ouvrez **? → Connecter un agent IA…**, ou **Fichier → Connecter un agent IA…** (la même fenêtre).
2. La fenêtre recherche Node.js sur votre ordinateur et indique l’état : **Node 22.x trouvé**, **Node X trouvé, version 22 ou plus récente requise**, ou **Node introuvable** avec l’adresse pour l’obtenir (nodejs.org, accompagnée d’un bouton qui copie le lien). Cette vérification ne bloque rien : les commandes ci-dessous restent disponibles dans tous les cas.
3. Elle indique l’emplacement du script dans votre Lapin installé, ainsi qu’une commande pour chaque type de client, avec un bouton **Copier**.
4. **Claude Code** : copiez la commande et exécutez-la dans un terminal. Elle ressemble à

   ```sh
   claude mcp add lapin -- node "/Applications/Lapin.app/Contents/Resources/resources/lapin-mcp.mjs"
   ```

   avec votre propre chemin (il comporte des guillemets car un chemin peut contenir des espaces).
5. **Claude Desktop, Gemini CLI et autres clients dotés d’un paramètre `mcpServers`** : copiez le JSON dans le fichier de configuration du client, puis redémarrez le client.

   ```json
   {
     "mcpServers": {
       "lapin": { "command": "node", "args": ["<the path shown in the window>"] }
     }
   }
   ```

   Claude Desktop lit `claude_desktop_config.json` (son menu Settings → Developer → Edit Config l’ouvre) ; Gemini CLI lit `settings.json` dans son dossier `.gemini`. Si le fichier contient déjà `mcpServers`, ajoutez `lapin` à côté des autres entrées.
6. **OpenCode, et un modèle local** (Ollama, LM Studio) : copiez la commande OpenCode et exécutez-la dans un terminal. Elle ajoute le même script avec le **profil léger** (`--profile small`), conçu pour les modèles qui tournent sur votre propre ordinateur (voir *Un modèle local* ci-dessous) :

   ```sh
   opencode mcp add lapin -- node "<the path shown in the window>" --profile small
   ```
7. Tout autre client qui démarre un serveur MCP stdio prend les deux mêmes éléments : la commande `node` et le chemin du script comme argument.

Interrogez ensuite l’agent sur votre maquette, par exemple « liste les murs du rez-de-chaussée ». Un grand modèle commence par `lapin_info`, qui lui donne le produit, ses modules et chaque commande avec ses arguments ; un petit modèle cherche (`lapin_find`) et lit plutôt l’aperçu du projet (`lapin_overview`), qui tient en beaucoup moins d’espace.

## Un modèle local (Ollama, LM Studio, OpenCode)

Un agent n’a pas besoin d’être dans le cloud. OpenCode tourne sur votre ordinateur et trouve de lui-même les modèles d’**Ollama** et de **LM Studio** : avec l’un d’eux en cours d’exécution, un modèle de 14 à 32 milliards de paramètres peut travailler dans votre Lapin sans que rien ne quitte l’ordinateur. Les modèles qui appellent bien les outils, tels que Qwen3-Coder, sont ceux à essayer ; en dessous d’environ 7 milliards, les appels deviennent peu fiables.

Un petit modèle dispose de peu d’espace de lecture ; la passerelle propose donc un **profil léger** (`--profile small`, ou `LAPIN_MCP_PROFILE=small` dans l’environnement du script) :

- 26 outils, chacun décrit en une ligne, à la place de toute la liste des commandes : le modèle *cherche* ce dont il a besoin (`lapin_find`, `lapin_describe`), lit le projet en quelques lignes (`lapin_overview`, `lapin_elements`, `lapin_pick`) et obtient chaque nombre directement du moteur (`lapin_aggregate`), jamais de ses propres additions.
- Un outil dédié aux modifications courantes : murs, portes, fenêtres, dalles, poteaux, poutres, pièces, étages, renommer, supprimer, déplacer, copier vers des étages et le type de mur. Tout le reste passe par `lapin_execute`, avec la commande trouvée par la recherche.
- Un appel qui échoue indique ce qui n’allait pas et ce qui existe (« There is no storey G1. The storeys there are: Ground floor … »), afin que le modèle puisse réessayer correctement.

Donnez à Ollama un contexte d’**au moins 16 000 jetons** (lancez-le avec `OLLAMA_CONTEXT_LENGTH=16384`) ; avec sa valeur par défaut courte, le modèle oublie le début de la conversation. Un petit modèle devine encore parfois : regardez ce qu’il a fait et annulez ce dont vous ne voulez pas.

## Se connecter depuis le dossier des sources

Si vous lancez Lapin depuis ses sources (`pnpm dev`), utilisez plutôt le script du dépôt, le même que celui embarqué dans l’application :

```sh
claude mcp add lapin -- node /path/to/lapin-pro/scripts/lapin-mcp.mjs
```

Le script de l’application en est une copie, créée lors de la compilation de l’application, si bien que les deux se comportent toujours à l’identique.

## Ce dont dispose l’agent

| Outil | Ce qu’il fait |
|---|---|
| `lapin_find`, `lapin_describe`, `lapin_related` | Chercher les commandes selon ce que vous voulez faire, puis en lire une : ses arguments, un exemple et quelles commandes créent ce dont elle a besoin. |
| `lapin_overview`, `lapin_elements`, `lapin_aggregate` | Le projet en quelques lignes (étages avec identifiants, éléments par classe, types) ; une page d’éléments filtrés par classe, étage, type ou conditions ; comptages, sommes et moyennes calculés par le moteur. |
| `lapin_neighbors`, `lapin_path`, `lapin_pick` | Ce à quoi un élément est relié, comment deux éléments sont reliés, et des éléments trouvés à partir de mots (« la porte du premier étage »). |
| `lapin_info` | Le produit, ses modules, chaque commande avec les arguments qu’elle lit, les requêtes, et les classes avec leurs champs. L’agent l’appelle en premier. |
| `lapin_model` | Les éléments (identifiant, classe, nom, étage, attributs), éventuellement limités à certaines classes. |
| `lapin_execute` | Une commande, par exemple `architecture.addWall`. Les longueurs sont en mètres. |
| `lapin_query` | Une interrogation qui ne modifie rien : un dessin, une nomenclature, l’altitude du terrain en un point, ce à partir de quoi un élément est construit. |
| `lapin_quantities` | Les quantités d’un élément. |
| `lapin_documents`, `lapin_document_export` | Les documents rédigés du projet, et l’export de l’un d’eux en DOCX, ODT ou PDF vers un chemin sur votre ordinateur. |
| `lapin_export_jg` | Le modèle analytique au format JSON d’échange de JG Structures, avec le rapport de ses vérifications. |
| `lapin_undo`, `lapin_redo` | Reculer ou avancer d’une étape. |
| `lapin_save` | Enregistrer le projet. |

La liste complète, avec le détail de chaque outil, se trouve dans `docs/mcp.md` des sources.

## Une maison à partir d’un plan (skill Claude Code)

Les sources de Lapin contiennent un **skill Claude Code**, *plan-to-shell*, qui transforme le dessin d’un plan de maison (un PNG ou JPG, un PDF, la photo d’un croquis) en une maquette dans le Lapin que vous avez ouvert, via le [Shell](shell.md). Claude lit le plan et son échelle (une cote écrite, jamais devinée), vous montre ce qu’il a compris dans un tableau (axes, étages, chaque pièce avec sa surface, le hall, l’escalier, les limites ouvertes et vitrées) et **attend que vous le confirmiez ou le corrigiez**. Ensuite il écrit un notebook et l’exécute : vous suivez le shell dans la fenêtre étape par étape (le volume, les lignes, les pièces, les murs entre elles, l’étage supérieur, le style), la maison est construite en un seul groupe, et Claude la compare au dessin pièce par pièce, liste les différences et propose des corrections, qu’il n’applique que si vous les choisissez.

Pour l’utiliser depuis n’importe quel dossier :

1. Copiez le dossier `.claude/skills/plan-to-shell` des sources de Lapin ([sur GitHub](https://github.com/Ciuntuc-BIM-Studio/lapin/tree/main/.claude/skills/plan-to-shell)) dans `~/.claude/skills/` (sous Windows `%USERPROFILE%\.claude\skills\`), de sorte à avoir `~/.claude/skills/plan-to-shell/SKILL.md`.
2. Disposez de Python 3.11 ou plus récent sur l’ordinateur (`python3 --version`). Le skill utilise le paquet `lapinbim` fourni à l’intérieur de l’application installée ; sur macOS il le trouve tout seul, ailleurs Claude demande le dossier : le dossier `python` situé à côté du chemin du script qu’affiche **? → Connecter un agent IA**.
3. Ouvrez Lapin avec un nouveau projet (**Fichier → Nouveau**) et, facultativement, connectez-le comme ci-dessus pour que Claude puisse aussi lire la maquette via MCP.
4. Dans Claude Code, donnez-lui le dessin et demandez : *« modélise cette maison dans Lapin à partir de ce plan »*, *« fă casa din planul ăsta »*. Le skill démarre de lui-même sur des mots tels que plan, dessin, croquis, shell ; vous pouvez aussi l’appeler par son nom, `/plan-to-shell`.

Le notebook qu’il écrit est enregistré dans vos scripts (panneau Script → **Les miens**) : changez une valeur dans sa première cellule puis **Tout exécuter**, et la maison suit avec les mêmes identifiants. Double-cliquez sur la maison pour la modifier dans le mode d’édition du shell ; **Décomposer** en fait des éléments ordinaires. Le skill nécessite un Lapin assez récent pour disposer d’**Ajouter un niveau au-dessus** dans le shell ; avec une version plus ancienne, il l’indique.

## Plusieurs Lapin ouverts

Avec un seul Lapin ouvert, le script le trouve de lui-même. Avec plusieurs, la réponse de l’agent en donne la liste ; pour en choisir un, définissez une variable d’environnement pour le script : `LAPIN_PROJECT` (une partie du nom ou du chemin du projet) ou `LAPIN_PORT`. Dans Claude Code :

```sh
claude mcp add lapin -e LAPIN_PROJECT=House -- node "<path>"
```

Dans un paramètre `mcpServers`, ajoutez `"env": { "LAPIN_PROJECT": "House" }` à côté de `command` et `args`.

## Bon à savoir

- L’agent ne joint Lapin que sur **votre propre ordinateur** : le moteur écoute sur 127.0.0.1 et le script n’envoie rien ailleurs. Ce que le client IA envoie lui-même à son fournisseur relève de ce client : lisez donc ses conditions avant de lui montrer un projet confidentiel.
- Un agent peut faire des erreurs. Vérifiez ce qu’il a fait et annulez toute étape dont vous ne voulez pas.
- Ceci est distinct de l’**adresse MCP du serveur CDE**, qui permet à un client IA d’accéder aux documents et aux émissions d’un projet sur Atrium Server, sans aucun Lapin ouvert. Celle-ci se configure dans [Travailler sur un serveur CDE](cde-server.md).

Pour piloter depuis un notebook Python au lieu d’un agent, voir [Notebooks Jupyter](python.md#jupyter-notebooks) : un même Lapin peut être piloté par les deux à la fois.
