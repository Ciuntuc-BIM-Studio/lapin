---
title: De Archicad al CDE
order: 128
summary: Envíe el modelo abierto en Archicad a su proyecto del CDE como documento de referencia con un solo comando, sin abrir Lapin, usando Tapir y un token de acceso personal.
---

Si su estudio dibuja en Archicad y guarda sus documentos en un servidor CDE (Atrium Server, como cde.lapinbim.com), un pequeño script puede guardar el modelo abierto como archivo IFC y añadirlo a un proyecto como **documento de referencia de tipo Model**, desde el terminal y con Lapin cerrado. El script es `scripts/archicad-to-atrium.mjs` en el repositorio de Lapin. Solo necesita Node 22 y nada más (ningún paquete adicional).

Con Lapin abierto, la otra vía es **Archivo → Archicad → Recibir…** y después **Guardar en el servidor**; esta página está pensada para el caso en que solo desee enviar el archivo al CDE.

## Configuración inicial

1. **Instale Tapir** en Archicad: descargue el complemento para su versión de Archicad desde la [página de versiones de Tapir](https://github.com/ENZYME-APD/tapir-archicad-automation/releases) (licencia MIT), colóquelo en la carpeta de complementos de Archicad y reinicie Archicad. El script necesita **Tapir 2.0 o posterior**; le avisará si es una versión anterior.
2. **Cree un token de acceso** en el CDE: inicie sesión en el servidor, abra **Tokens de acceso**, pulse **New token**, dele un nombre, el alcance **read+write** y una fecha de caducidad, y cópielo cuando se muestre (solo se muestra una vez).
3. **Guarde el token en su entorno**, nunca en la línea de comandos, en un proyecto ni en un chat:

   ```sh
   export ATRIUM_TOKEN=atrium_pat_…
   ```

   En PowerShell de Windows: `$env:ATRIUM_TOKEN = "atrium_pat_…"`. El token deja de ser válido al llegar su fecha de caducidad, y puede revocarlo en cualquier momento desde el mismo panel.

## Ejecución

Abra el proyecto en Archicad y, desde la carpeta de Lapin, ejecute:

```sh
node scripts/archicad-to-atrium.mjs --project <id del proyecto>
```

El script localiza el Archicad en ejecución (puertos 19723–19744), guarda el IFC en un archivo temporal con el traductor de exportación que usaría el propio cuadro de diálogo Guardar de Archicad, lo envía al servidor e imprime lo que ha añadido: el tamaño y el SHA-256 del archivo, el identificador del documento y su carpeta. Después elimina el archivo temporal. Sin `--project` utiliza su único proyecto, o muestra la lista de proyectos.

| Opción | Qué hace |
|---|---|
| `--server <url>` | Dirección del CDE; por defecto `https://cde.lapinbim.com`. Para un servidor en su propio ordenador, `http://127.0.0.1:5280`. |
| `--project <id>` | El proyecto; si se omite y tiene varios, el script los lista. |
| `--title`, `--discipline`, `--phase`, `--folder` | Los campos del documento. Por defecto, la carpeta es la correspondiente al tipo Model. |
| `--port <n>` | Qué instancia de Archicad usar cuando hay varias abiertas; `--list-instances` las muestra junto con los nombres de sus proyectos. |
| `--translator <name>` | Un traductor de exportación IFC por su nombre; `--list-translators` los muestra. `--elements` elige entonces qué se exporta. |
| `--ifczip` | Guarda un `.ifczip` comprimido (escrito por Archicad), mucho más pequeño. |
| `--out <file>` | Conserva el IFC en esta ruta. |
| `--no-project-info` | No propone la Información del proyecto de Archicad (véase más abajo). |
| `--dry-run` | Exporta el archivo y se detiene; no envía nada al servidor. |

Códigos de salida: 0 completado, 1 error, 2 uso incorrecto, 3 Archicad o Tapir, 4 el servidor (token, permisos, rechazo).

Después del modelo, el script lee la **Información del proyecto** (*Project Info*) de Archicad y la propone para la información del proyecto en el servidor (mediante la herramienta MCP `cde_project_info_propose`, con origen Archicad y nombrando el documento recién añadido). Imprime el número de la propuesta y cuántos cambios contiene, o indica que no hay diferencias. Un propietario la aplica en la pestaña **Publishing → Project information** del CDE; hasta entonces no cambia nada en el servidor. Si Archicad tiene algún cuadro de diálogo abierto, o si el servidor es anterior a esta función, el script lo indica y el modelo permanece añadido. `--no-project-info` omite este paso.

## Conviene saber

- El script únicamente **lee** desde Archicad y guarda un archivo en la carpeta temporal. No guarda, modifica ni cierra su proyecto.
- Archicad responde «ongoing user input» mientras hay un comando o un cuadro de diálogo abierto; el script espera a que quede libre.
- El **modo demo** de Archicad exporta el modelo con normalidad. Un traductor especificado por nombre puede ser rechazado (la exportación indica entonces «Failed to save the project as IFC»); omita `--translator` para usar el predeterminado de Archicad.
- Un archivo de hasta 12 MiB se envía dentro de la propia llamada; uno mayor pasa por la subida reanudable del servidor, por fragmentos, y continúa donde se detuvo si se vuelve a ejecutar.
- El token solo llega a la dirección MCP del servidor; el script nunca lo escribe en disco.

## Desde la paleta de Python de Archicad

El script es un programa de línea de comandos. Si su paleta de Python ejecuta un Python estándar, puede iniciarlo con `subprocess.run(["node", "scripts/archicad-to-atrium.mjs", "--project", "<id>"], env={**os.environ, "ATRIUM_TOKEN": token})`, tomando el token del entorno. No hemos probado esto desde la paleta, así que ejecútelo desde un terminal si allí no funciona.
