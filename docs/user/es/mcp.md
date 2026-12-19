---
title: Conectar un agente de IA
order: 129
summary: Permita que un agente de IA (Claude Code, Claude Desktop, Gemini CLI, OpenCode con un modelo local o cualquier cliente MCP) trabaje en el Lapin que tiene abierto: ? → Conectar un agente de IA ofrece los comandos para copiar; sus ediciones se muestran al instante y cada una es un paso de deshacer.
---

Un agente de IA puede controlar el Lapin que tiene abierto mediante los mismos comandos que la interfaz. Lee el modelo, añade y modifica elementos, solicita mediciones y planos, redacta documentos y guarda. Lo que hace se muestra en la ventana al instante, y **cada una de sus ediciones es un paso de deshacer**, de modo que Ctrl+Z la revierte como cualquier acción que usted hubiera hecho.

La conexión utiliza el Protocolo de Contexto de Modelo (MCP, *Model Context Protocol*), la forma estándar en que los clientes de IA se comunican con los programas, a través de un pequeño script incluido con Lapin. Solo funciona con la **aplicación de escritorio**: la versión de navegador de Lapin no tiene ningún motor en su ordenador al que pueda acceder un agente.

## Qué necesita

- La aplicación de escritorio de Lapin, **abierta** mientras el agente trabaja. Con varios Lapin abiertos, el agente indica cuáles están abiertos y usted nombra uno (véase más abajo).
- **Node.js 22 o posterior** en el ordenador (nodejs.org). Lapin no lo instala. En una terminal, `node --version` muestra qué versión tiene.
- Un cliente de IA que ejecute servidores MCP en su ordenador: Claude Code, Claude Desktop, Gemini CLI u otro.

## Conectar desde la aplicación instalada

1. Abra **? → Conectar un agente de IA…**, o **Archivo → Conectar un agente de IA…** (es la misma ventana).
2. La ventana comprueba si existe Node.js en su ordenador e informa: **Node 22.x encontrado**, **Node X encontrado, se necesita 22 o posterior**, o **Node no encontrado** con la dirección para obtenerlo (nodejs.org, con un botón que copia el enlace). La comprobación nunca bloquea nada: los comandos de abajo siguen disponibles en cualquier caso.
3. Muestra dónde está el script en su Lapin instalado y un comando para cada tipo de cliente, con un botón **Copiar**.
4. **Claude Code**: copie el comando y ejecútelo en una terminal. Tiene este aspecto:

   ```sh
   claude mcp add lapin -- node "/Applications/Lapin.app/Contents/Resources/resources/lapin-mcp.mjs"
   ```

   con su propia ruta (lleva comillas porque una ruta puede contener espacios).
5. **Claude Desktop, Gemini CLI y otros clientes con un ajuste `mcpServers`**: copie el JSON en el archivo de configuración del cliente y luego reinicie el cliente.

   ```json
   {
     "mcpServers": {
       "lapin": { "command": "node", "args": ["<the path shown in the window>"] }
     }
   }
   ```

   Claude Desktop lee `claude_desktop_config.json` (su Settings → Developer → Edit Config lo abre); Gemini CLI lee `settings.json` en su carpeta `.gemini`. Si el archivo ya tiene `mcpServers`, añada `lapin` junto a los demás.
6. **OpenCode y un modelo local** (Ollama, LM Studio): copie el comando de OpenCode y ejecútelo en una terminal. Añade el mismo script con el **perfil pequeño** (*small profile*), pensado para modelos que se ejecutan en su propio ordenador (véase *Un modelo local* más abajo):

   ```sh
   opencode mcp add lapin -- node "<the path shown in the window>" --profile small
   ```
7. Cualquier otro cliente que inicie un servidor MCP por stdio admite las mismas dos partes: el comando `node` y la ruta del script como argumento.

Después pregunte al agente por su modelo, por ejemplo «lista los muros de la planta baja». Un modelo grande empieza con `lapin_info`, que le indica el producto, sus módulos y cada comando con sus argumentos; uno pequeño busca (`lapin_find`) y lee el resumen del proyecto (`lapin_overview`) en su lugar, lo que ocupa mucho menos espacio.

## Un modelo local (Ollama, LM Studio, OpenCode)

Un agente no tiene por qué estar en la nube. OpenCode se ejecuta en su ordenador y detecta los modelos de **Ollama** y **LM Studio** por sí solo, de modo que con uno de ellos en marcha, un modelo de 14 a 32 mil millones de parámetros puede trabajar en su Lapin sin que nada salga del ordenador. Los modelos que llaman bien a herramientas, como Qwen3-Coder, son los indicados para probar; por debajo de unos 7 mil millones las llamadas dejan de ser fiables.

Un modelo pequeño tiene poco espacio de lectura, por lo que el puente incluye un **perfil pequeño** (`--profile small`, o `LAPIN_MCP_PROFILE=small` en el entorno del script):

- 26 herramientas, cada una descrita en una línea, en lugar de toda la lista de comandos: el modelo *busca* lo que necesita (`lapin_find`, `lapin_describe`), lee el proyecto en unas pocas líneas (`lapin_overview`, `lapin_elements`, `lapin_pick`) y obtiene cada cifra del motor (`lapin_aggregate`), nunca de sus propias sumas.
- Una herramienta propia para las ediciones habituales: muros, puertas, ventanas, losas, pilares, vigas, habitaciones, plantas, renombrar, eliminar, desplazar, copiar a plantas y el tipo de muro. Todo lo demás pasa por `lapin_execute`, con el comando encontrado mediante búsqueda.
- Una llamada fallida indica qué estaba mal y qué existe («There is no storey G1. The storeys there are: Ground floor …»), para que el modelo pueda intentarlo de nuevo correctamente.

Dé a Ollama un contexto de **al menos 16 000 tokens** (inícielo con `OLLAMA_CONTEXT_LENGTH=16384`); con su valor predeterminado corto el modelo olvida el principio de la conversación. Un modelo pequeño sigue adivinando a veces: revise lo que hizo y deshaga lo que no quiera.

## Conectar desde la carpeta del código fuente

Si ejecuta Lapin desde su código fuente (`pnpm dev`), use en su lugar el script del repositorio, el mismo que incluye la aplicación:

```sh
claude mcp add lapin -- node /path/to/lapin-pro/scripts/lapin-mcp.mjs
```

El script de la aplicación es una copia de este, hecha al compilar la aplicación, de modo que ambos se comportan siempre igual.

## Qué recibe el agente

| Herramienta | Qué hace |
|---|---|
| `lapin_find`, `lapin_describe`, `lapin_related` | Busca los comandos según lo que quiera hacer y luego lee uno: sus argumentos, un ejemplo y qué comandos crean lo que necesita. |
| `lapin_overview`, `lapin_elements`, `lapin_aggregate` | El proyecto en unas pocas líneas (plantas con sus id, elementos por clase, tipos); una página de elementos elegidos por clase, planta, tipo o condiciones; recuentos, sumas y promedios calculados por el motor. |
| `lapin_neighbors`, `lapin_path`, `lapin_pick` | A qué está conectado un elemento, cómo están conectados dos elementos y elementos encontrados a partir de palabras («la puerta de la planta primera»). |
| `lapin_info` | El producto, sus módulos, cada comando con los argumentos que lee, las consultas y las clases con sus campos. El agente la llama primero. |
| `lapin_model` | Los elementos (id, clase, nombre, planta, atributos), opcionalmente solo algunas clases. |
| `lapin_execute` | Un comando, por ejemplo `architecture.addWall`. Las longitudes están en metros. |
| `lapin_query` | Una consulta que no modifica nada: un plano, una tabla, la cota del terreno en un punto, de qué está construido un elemento. |
| `lapin_quantities` | Las mediciones de un elemento. |
| `lapin_documents`, `lapin_document_export` | Los documentos redactados del proyecto, y uno exportado como DOCX, ODT o PDF a una ruta en su ordenador. |
| `lapin_export_jg` | El modelo analítico como JSON de intercambio de JG Structures, con el informe de sus comprobaciones. |
| `lapin_undo`, `lapin_redo` | Un paso atrás o adelante. |
| `lapin_save` | Guarda el proyecto. |

La lista completa, con los detalles de cada herramienta, está en `docs/mcp.md` del código fuente.

## Una casa a partir de un plano (skill de Claude Code)

El código fuente de Lapin incluye una **skill de Claude Code**, *plan-to-shell*, que convierte el dibujo de la planta de una casa (un PNG o JPG, un PDF, la foto de un boceto) en un modelo en el Lapin que tiene abierto, mediante el [Shell](shell.md). Claude lee el plano y su escala (una cota escrita, nunca adivinada), le muestra en una tabla lo que ha entendido (ejes, plantas, cada habitación con su superficie, el vestíbulo, la escalera, los contornos abiertos y acristalados) y **espera a que usted lo confirme o lo corrija**. Después escribe un cuaderno y lo ejecuta: usted ve el shell en la ventana paso a paso (el volumen, las líneas, las habitaciones, los muros entre ellas, la planta superior, el estilo), la casa se construye como un solo grupo, y Claude la compara con el dibujo habitación por habitación, enumera las diferencias y propone correcciones, que solo aplica cuando usted las elige.

Para usarla desde cualquier carpeta:

1. Copie la carpeta `.claude/skills/plan-to-shell` del código fuente de Lapin ([en GitHub](https://github.com/Ciuntuc-BIM-Studio/lapin/tree/main/.claude/skills/plan-to-shell)) dentro de `~/.claude/skills/` (en Windows `%USERPROFILE%\.claude\skills\`), de modo que tenga `~/.claude/skills/plan-to-shell/SKILL.md`.
2. Tenga Python 3.11 o posterior en el ordenador (`python3 --version`). La skill utiliza el paquete `lapinbim` que viene dentro de la aplicación instalada; en macOS lo encuentra por sí sola, y en otros sistemas Claude pregunta por la carpeta: la carpeta `python` junto a la ruta del script que muestra **? → Conectar un agente de IA**.
3. Abra Lapin con un proyecto nuevo (**Archivo → Nuevo**) y, opcionalmente, conéctelo como se ha indicado antes para que Claude también pueda leer el modelo mediante MCP.
4. En Claude Code, entréguele el dibujo y pídale: *"model this house in Lapin from this plan"*, *"fă casa din planul ăsta"*. La skill se inicia por sí sola con palabras como plan, drawing, sketch, shell; también puede llamarla por su nombre, `/plan-to-shell`.

El cuaderno que escribe se guarda en sus scripts (panel de Scripts → **Míos**): cambie un número en su primera celda y **Ejecutar todo**, y la casa lo sigue con los mismos ID. Haga doble clic en la casa para editarla en el modo de edición del shell; **Descomponer** la convierte en elementos normales. La skill necesita un Lapin lo bastante reciente como para tener **Añadir planta arriba** en el shell; con uno más antiguo lo indica.

## Varios Lapin abiertos

Con un solo Lapin abierto, el script lo encuentra por sí solo. Con varios, la respuesta del agente los lista; para elegir uno, defina una variable de entorno para el script: `LAPIN_PROJECT` (una parte del nombre o la ruta del proyecto) o `LAPIN_PORT`. En Claude Code:

```sh
claude mcp add lapin -e LAPIN_PROJECT=House -- node "<path>"
```

En un ajuste `mcpServers`, añada `"env": { "LAPIN_PROJECT": "House" }` junto a `command` y `args`.

## Conviene saber

- El agente solo accede a Lapin en **su propio ordenador**: el motor escucha en 127.0.0.1 y el script no envía nada fuera. Lo que el propio cliente de IA envíe a su proveedor depende de ese cliente, así que lea sus condiciones antes de dejarle ver un proyecto confidencial.
- Un agente puede cometer errores. Revise lo que ha hecho y deshaga cualquier paso que no quiera.
- Esto es independiente de la **dirección MCP del servidor CDE**, que permite a un cliente de IA acceder a los documentos y las incidencias de un proyecto en Atrium Server, sin tener Lapin abierto. Esa se configura en [Trabajar en un servidor CDE](cde-server.md).

Desde un cuaderno de Python en lugar de un agente, consulte [Cuadernos de Jupyter](python.md#jupyter-notebooks): un mismo Lapin puede controlarse desde ambos a la vez.
