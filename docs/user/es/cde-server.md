---
title: Trabajar en un servidor CDE
order: 126
summary: Inicie sesión en el servidor CDE de su estudio (Atrium Server, como cde.lapinbim.com), clone un proyecto, guarde su trabajo en el servidor y obtenga el de los demás, mantenga las incidencias sincronizadas, conecte un cliente de IA mediante la dirección del servidor o con un token de acceso y, como administrador, gestione las cuentas y los proyectos.
---

Un servidor CDE reúne en un solo lugar los proyectos de su estudio: cada guardado con su autor y nota, las versiones y etiquetas de emisión, los miembros de cada proyecto y sus roles, y las incidencias (temas BCF) a las que responde todo el equipo. Lapin trabaja con él tanto desde la aplicación de escritorio como desde el navegador. El servidor de la empresa está en **cde.lapinbim.com**; su estudio puede alojar el suyo propio, Atrium Server, que es gratuito.

No existe registro libre: el administrador del servidor crea su cuenta y le entrega una primera contraseña, que usted cambia tras iniciar sesión.

## Iniciar sesión

**En el navegador**, abra la dirección del servidor. La pantalla de inicio solicita su dirección de correo electrónico y su contraseña. Al cerrar la pestaña se cierra la sesión; al recargarla se mantiene iniciada.

**En el escritorio**, abra **Archivo → Colaborar → Colaborar…**, elija **Servidor**, escriba la dirección del servidor e inicie sesión. Cuando el servidor lo ofrece, **Iniciar sesión con el navegador** abre la página de inicio de sesión del propio servidor en su navegador: compruebe que la barra de direcciones muestra su servidor, inicie sesión allí y autorice a Lapin; la contraseña se escribe en la página del servidor y nunca pasa por Lapin, y Lapin continúa por sí solo cuando el navegador regresa (**Cancelar** detiene la espera). El formulario de correo y contraseña permanece junto a esa opción. La aplicación conserva el inicio de sesión para la próxima vez en este ordenador, nunca dentro del archivo del proyecto.

Una vez iniciada la sesión, **Cambiar contraseña…** establece su propia contraseña y cierra sus demás sesiones activas.

## Los proyectos y sus páginas

En el navegador, la pantalla de inicio lista los proyectos de los que es miembro, con su rol en cada uno:

- un **Lector** (*Viewer*) consulta, guarda copias y comenta incidencias;
- un **Editor** además guarda en el servidor y crea y modifica incidencias;
- un **Propietario** (*Owner*) puede hacer todo y gestiona los miembros y las reglas del proyecto.

La página de un proyecto muestra el historial de su línea principal (quién guardó, cuándo, con qué nota y las versiones y etiquetas de emisión creadas a partir de cada guardado), las ramas en curso, la **Actividad**, los **Miembros** y las **Reglas**.

En el escritorio, Archivo → Colaborar → Colaborar… muestra Publicación (*Publishing*), Actividad (*Activity*) y Reglas (*Rules*) del proyecto al que está conectado el archivo.

Una **etiqueta de emisión** (*issue tag*) es una emisión creada con **Gestionar → Emitir…** (su revisión, estado, contenedor y archivos) una vez subida al servidor; nunca cambia.

**Actividad** lista, de más reciente a más antigua, los guardados en el servidor, las versiones y etiquetas de emisión, los envíos a aprobación y sus decisiones, y cada cambio en una incidencia: quién la creó, comentó, cambió su estado o la asignó. **Más** carga entradas anteriores.

**Miembros**: los propietarios añaden a alguien que tenga cuenta en el servidor (por correo electrónico), cambian un rol o quitan a un miembro. Un proyecto conserva siempre al menos un propietario.

**Reglas** (las cambian los propietarios; los demás las consultan):

- quién guarda en la rama principal: editores y propietarios, o solo propietarios;
- quién crea etiquetas de emisión directamente: solo propietarios, o editores y propietarios;
- quién aprueba envíos: solo propietarios, o editores y propietarios;
- quién comenta en incidencias: todos, también observadores, o editores y propietarios;
- quién cierra una incidencia: su autor y los propietarios, o cualquiera que pueda modificarla;
- si **Resuelta** (*Resolved*) exige un comentario explicando cómo se resolvió.

## Clonar, guardar en el servidor y obtener lo último

**Clonar para trabajar** trae el proyecto junto con su historial. En el navegador la copia reside en el propio navegador hasta que guarda en el servidor; en el escritorio pasa a un archivo nuevo.

**Archivo → Colaborar → Guardar en el servidor…** pide una breve nota y envía su trabajo. La barra de estado muestra **No guardado en el servidor** mientras tenga trabajo que el servidor aún no tiene; un clic abre Guardar en el servidor.

**Archivo → Colaborar → Obtener lo último del servidor** incorpora a su proyecto los guardados de los demás, en un único paso de deshacer.

**Abrir lo último, en solo lectura** (en el navegador) abre el último guardado para consultarlo: nada vuelve al servidor. Cada guardado también puede descargarse como archivo `.lapin` o como su copia IFC.

## Cuando dos personas guardaron

Si alguien guardó en el servidor después de que usted obtuviera lo último por última vez, su guardado se rechaza y se abre **Archivo → Colaborar → Colaborar…** con estas opciones:

- **Conservar mi trabajo como rama** envía su trabajo al servidor como una rama en curso (con su nombre y la fecha) y después lleva su proyecto al último estado del servidor;
- **Descartar mis commits** lleva su proyecto al último estado del servidor; sus commits permanecen en el archivo como rama local.

## Incidencias

En un proyecto cuyo remoto es un servidor CDE, **Gestionar → Observaciones en el modelo…** muestra las incidencias del servidor. Las observaciones del proyecto y las incidencias del servidor son los mismos temas, sincronizados por su GUID; el servidor es la referencia y el proyecto conserva una copia para trabajar sin conexión.

**Sincronizar incidencias** (en el diálogo de observaciones) trae lo que cambió en el servidor (en un único paso de deshacer) y envía lo que usted cambió. En Archivo → Colaborar → Colaborar… el botón es **Sincronizar incidencias y documentos**: sincroniza también los [documentos de referencia](reference-documents.md) del proyecto con los del servidor (el servidor es la fuente de verdad, campo por campo, ganando quien escribe último; los archivos que superan el límite de tamaño del proyecto permanecen en el servidor y se descargan al abrirlos). Guardar en el servidor y Obtener lo último sincronizan también las incidencias y los documentos. Un servidor que no almacene documentos de referencia lo indica y no ocurre nada más.

- Dos personas que modifican **campos distintos** de una misma incidencia (una la prioridad, la otra la descripción) conservan ambas su cambio.
- Cuando dos personas modifican **el mismo campo**, gana la última en sincronizar. La Actividad muestra quién cambió qué.
- Un comentario nuevo se envía al servidor antes que un cambio de estado, para que **Resuelta** encuentre el comentario que lo explica.
- Una incidencia que usted elimine se elimina en el servidor si su rol lo permite (propietarios); en caso contrario, vuelve en la siguiente sincronización.

Lo que su rol no permite aparece atenuado:

- los observadores no crean incidencias; un observador asignado a una incidencia solo cambia su estado;
- los editores modifican las incidencias que crearon o que tienen asignadas;
- solo el autor de la incidencia o un propietario la cierra (salvo que las reglas del proyecto permitan cerrarla a cualquiera que pueda modificarla);
- solo los propietarios eliminan incidencias.

Los tipos, estados, prioridades y etiquetas disponibles son los propios del proyecto en el servidor, y **Asignada a** lista a los miembros del proyecto. Cuando el servidor rechaza un cambio explica el motivo (por ejemplo *Say how it was resolved: add a comment, then set Resolved.*): un valor que su rol no puede fijar vuelve al que tiene el servidor; un estado a la espera de su comentario permanece en su proyecto hasta que añada el comentario y vuelva a sincronizar.

## Publicación

En un servidor CDE, una emisión pasa de Lapin al servidor por dos vías, ambas al final de **Gestionar → Emitir…**, bajo **En el servidor CDE**. En ambos casos el proyecto se guarda primero en el servidor, de modo que la emisión queda asociada a un guardado que el servidor conserva; los archivos que guarda el proyecto (los PDF, la transmisión, el IFC cuando se incluye) van con ella.

- **Enviar para aprobación** solicita a un aprobador que publique la emisión. Queda en espera en **Envíos** (*Submissions*) del proyecto hasta que un aprobador la aprueba (entonces el servidor crea su etiqueta de emisión) o la rechaza. Pueden enviar editores y propietarios.
- **Crear ahora la etiqueta de emisión** coloca la etiqueta de emisión en el servidor al instante, sin aprobación, cuando las reglas del proyecto lo permiten (por defecto, los propietarios). En un remoto de carpeta esta es la única vía.

Una emisión WIP permanece en el proyecto: emita a Shared o Published para subirla al servidor.

Cuando el proyecto tiene archivos IDS, se comprueban antes de **Enviar para aprobación**, y una especificación fallida detiene el envío salvo que explique el motivo: véase [Comprobaciones IDS](ids.md).

Volver a emitir las mismas láminas crea una **nueva revisión de la misma emisión** (Emitir… lo propone: **Emitir como** → *Nueva revisión de la emisión #n*, la revisión siguiente a la última): el envío y la etiqueta de emisión conservan el número y la identidad de esa emisión, `#1 P01` y luego `#1 P02`. En cuanto se publica la revisión posterior, la revisión anterior en Published pasa a **Archived**. **Nueva emisión** asigna en cambio un número nuevo a los documentos.

La página del proyecto (en el navegador) y **Archivo → Colaborar → Colaborar… → Publicación** (en el escritorio) contienen estas pestañas:

- **Contenedores** (*Containers*): los contenedores ISO 19650. **WIP** lista las ramas en curso; **Compartidos** y **Publicadas** listan las etiquetas de emisión con su revisión, estado, fecha y quién las emitió (**approved** cuando pasó por la cola de aprobación); una revisión en Published pasa a **Archived** cuando se vuelve a publicar la misma emisión con una revisión posterior. **Open** abre una revisión en solo lectura; **.lapin** e **IFC** la descargan; **files** lista los archivos emitidos, cada uno para descargar. Una emisión de archivos enviados desde disco se marca **Archivos del disco**: no tiene modelo propio, por lo que su **IFC** es el archivo IFC que emitió (ninguno si no emitió ningún IFC), nunca el modelo del proyecto. **Agrupar por carpeta** (cuando el servidor guarda documentos de referencia) agrupa los elementos de cada contenedor por la carpeta de su rol: el rol se lee del nombre ISO 19650 (el sexto campo, como en `PRJ-ORG-ZZ-XX-DR-A-0001`) y se asigna mediante la configuración de carpetas y tipos del proyecto (Documents → Folders and types); un rol que ninguna carpeta recoge va a *Other*.
- **Documentos** (*Documents*): los documentos de referencia del proyecto, directamente en el servidor, sin abrir el proyecto (solo en el navegador, y solo cuando el servidor los almacena). Las mismas carpetas, lista y formulario que en Gestionar → Documentos de referencia…: arrastre archivos para subirlos, edite los campos de un documento, adjunte o retire archivos, sustituya o retire uno, marque la lista de verificación del certificado. Cada archivo se lee en segundo plano (su texto, la cabecera de un IFC): el documento indica *Reading the files…* hasta terminar. Los observadores leen; los editores añaden y modifican los documentos que añadieron; los propietarios modifican cualquier documento, eliminan uno y editan las carpetas y tipos. Si alguien modificó el documento al mismo tiempo, se vuelve a leer y usted rehace su cambio.
  - **Un modelo de referencia** (un IFC o un .ifczip de un consultor, normalmente de tipo *Model*) muestra lo que el servidor leyó de él (su esquema, el programa que lo escribió, su proyecto IFC) y, cuando está activada la regla IDS del proyecto, sus recuentos **IDS**; **Mostrar el informe** lista cada especificación fallida con sus elementos. **Abrir en el visor** lo abre en el 3D del navegador, en solo lectura, como un proyecto propio: cada elemento tal como lo trae el archivo. **Abrir con el proyecto** abre el último commit del proyecto en solo lectura y vincula en él el modelo (un vínculo de solo lectura, dibujado en las vistas y en 3D: véase [Vínculos](import-export.md#links)). Nada vuelve al servidor; Guardar conserva una copia en este ordenador. Una banda abajo a la izquierda nombra el modelo y abre su informe IDS junto al 3D; × cierra la banda.
- **Envíos** (*Submissions*): la cola, primero los pendientes (**Show** elige los demás: approved, rejected, withdrawn, all). **Enviar archivos…** (editores y propietarios) introduce en la cola los planos y modelos de otro programa, igual que las emisiones propias de Lapin: **Elegir archivos…** selecciona archivos PDF, DXF e IFC desde este ordenador, luego la **Revisión** (P01, C01…), el **Contenedor** (Shared o Published) y su **Estado** (S1–S7, o A1–A9, B1–B9, CR), el **Número de emisión** (vacío para el siguiente) y una **Nota**; **Enviar para aprobación** los envía. Los archivos conservan sus nombres. La emisión en que se convierten referencia el último commit del proyecto en el servidor, de modo que un proyecto requiere primero al menos un guardado en el servidor. Pasan por las mismas comprobaciones (las láminas de un PDF o DXF, el nombre de cada archivo frente a la regla de nomenclatura, los IFC frente a los archivos IDS del proyecto, no el propio modelo del proyecto) y la misma puerta de control y aprobación; la cola los marca **Archivos del disco**. Haga clic en uno para ver su commit, documentos, archivos y **gate**: las incidencias abiertas que lo bloquean. Una incidencia se vincula a un documento mediante un enlace de referencia `lapin-document:<document name>`, que Lapin establece por sí mismo: una observación creada con una lámina delante queda vinculada al documento de esa lámina, y el diálogo de observaciones muestra, añade y quita los documentos de una observación (véase [Observaciones](cde.md)); Sincronizar incidencias envía esos vínculos al servidor. Si no hay documentos, toda incidencia abierta de prioridad Critical lo detiene. Haga clic en una incidencia del gate para abrirla en Observaciones en el modelo (en el proyecto abierto aquí, tras Sincronizar incidencias).
  - **Aprobar** (con una nota opcional) crea la etiqueta de emisión; las incidencias resueltas vinculadas al envío quedan cerradas. Mientras el gate falla, solo un propietario puede aprobar, marcando **Aprobar a pesar de las incidencias abiertas** y escribiendo una nota: la anulación y su nota quedan registradas.
  - **Reject** exige el motivo.
  - **Retirar** corresponde al autor.
  - Lo que su rol y las reglas del proyecto no permiten aparece atenuado; el autor no aprueba su propio envío (salvo que sea el único propietario del proyecto).
- **Diferencias de entrega** (*Handover diff*): elija dos revisiones emitidas y pulse **Compare**: muestra los documentos añadidos, eliminados, modificados (otro archivo) y sin cambios entre ambas, y cuántas partes del modelo cambiaron. **Exportar a XLSX** genera el informe de entrega con esta comparativa.
- **Información del proyecto** (*Project information*, cuando el servidor la guarda; véase [Información del proyecto](#información-del-proyecto) más abajo).
- **Registro** (*Register*, cuando el servidor comprueba documentos): el registro de documentos del proyecto. Los propietarios usan **Importar un registro (CSV o XLSX)…**: su primera fila nombra las columnas, el código (obligatorio: `code`, `document`, `cod`…), el título, la revisión esperada y cualquier valor que deba mostrar el cajetín (`client`, `beneficiar`…). La pestaña muestra los documentos, qué columnas se leyeron y las **advertencias de importación** (una fila sin código, un código repetido). Volver a importar lo sustituye; **Delete** lo elimina. Los miembros lo consultan.

**Informe de entrega (XLSX)** genera un libro de Excel del proyecto abierto aquí: una hoja **Informe** (proyecto, servidor, fecha, autor, recuentos), **Issues** (número, título, tipo, estado, prioridad, responsable, fecha límite, etiquetas, fechas y autores, comentarios), **Comentarios**, el **Journal** (cada cambio en las incidencias en el servidor: quién, cuándo, valor anterior y nuevo) y, desde Handover diff, la hoja **Diferencias de entrega**. Lapin lo escribe directamente; se abre en Excel, LibreOffice y Numbers.

## Información del proyecto

El servidor conserva un registro de **información del proyecto** por cada proyecto, con los mismos campos que **Gestionar → Información del proyecto…** de Lapin: el nombre, número y fase del proyecto, el cliente, el emplazamiento y su licencia, el proyectista, las personas que firman y los parámetros propios del proyecto. **Guardar en el servidor**, **Obtener lo último** y **Sincronizar incidencias y documentos** la sincronizan con el proyecto abierto en Lapin, campo por campo: un campo cambiado en Lapin sube al servidor, un campo cambiado en el servidor baja a Lapin (un único paso de deshacer), y cuando dos personas cambiaron el mismo campo gana la última en guardar. Una sincronización que trae campos del servidor no cuenta como cambio pendiente de volver a guardar. En la primera sincronización se conservan los valores del servidor y Lapin envía únicamente los campos que faltan en el servidor.

La pestaña **Project information** de Publicación (en el navegador y en **Archivo → Colaborar → Colaborar… → Publicación** en el escritorio) muestra el registro:

- **Los campos**: los observadores los leen; los editores y propietarios los modifican y hacen clic en **Save**. Solo se envían los campos que usted modificó. Si alguien modificó el registro al mismo tiempo, se vuelve a leer, sus cambios permanecen en el formulario y usted guarda de nuevo. En el escritorio, el proyecto abierto adopta el cambio de inmediato.
- **Propuestas abiertas** (*Open proposals*): valores propuestos por Archicad ([Enviar a Atrium](archicad.md#enviar-a-atrium) o el [script Archicad a Atrium](archicad-to-atrium.md)) o por un modelo IFC subido al proyecto. Cada cambio muestra el valor actual y el propuesto. Los propietarios marcan los valores que quieren tomar y pulsan **Aplicar los valores marcados**; los propietarios y el autor de la propuesta pueden pulsar **Descartar**. Una propuesta más reciente del mismo origen sustituye a la abierta.
- **De los modelos** (*From the models*): lo que aportaron Archicad o los modelos IFC sin campo equivalente (una descripción, palabras clave, el nombre del solar…), en solo lectura.

Los parámetros propios del proyecto aparecen listados; se modifican en Lapin.

Un servidor CDE como cde.lapinbim.com comprueba cada lámina PDF y DXF que emite un envío —que a menudo proceden de otras herramientas— en cuanto se envía. Solo los **errores** impiden la aprobación; las advertencias y notas se muestran igualmente.

- **V1**, nombres y revisiones: el código del archivo cumple la regla de nomenclatura del proyecto y figura en el registro; su revisión coincide con la del envío y la del registro y no retrocede; el número de plano y la revisión del cajetín coinciden con los del nombre del archivo.
- **V2**, el cajetín: localizado, con sus campos obligatorios presentes, la revisión, escala y fecha escritas como tales, la fecha no situada en el futuro, y los valores esperados por el registro o la configuración. Una página sin texto (un escaneo) no se puede leer.
- **V3**, una lámina vacía o con el dibujo desplazado fuera de la página al imprimirse.
- **V4**, un marcador de posición: una lámina que contiene poco más que una cruz.
- **V5**, una lámina de otro proyecto: su cajetín nombra otro proyecto, código o número de proyecto, o aparece en la página una palabra clave de otro proyecto.

Tras **Enviar para aprobación**, Gestionar → Emitir… espera a las comprobaciones y muestra lo encontrado. En **Envíos** (*Submissions*), un envío muestra **Comprobaciones:** con los recuentos en la cola y, al abrirlo, las comprobaciones junto a las incidencias del gate y el informe: cada archivo, lo que falla en el archivo completo y después sus errores, advertencias y notas, cada uno con su página. **page n** muestra la página con cada hallazgo dibujado encima como un recuadro etiquetado con su código; señale un recuadro para ver qué indica; **−** y **+** hacen zoom. Un DXF se muestra como su página con el cajetín que leyó el servidor, no con su dibujo.

Cuando las comprobaciones detectan errores, corrija el archivo y vuelva a enviarlo; o bien, si estaban equivocados el registro o la configuración de comprobación, corríjalos y pulse **Ejecutar las comprobaciones de nuevo** (el autor o un aprobador, mientras el envío espera): el envío vuelve a comprobarse con ellos. Un propietario aún puede aprobarlo con **Aprobar a pesar de los errores** y una nota, igual que con las incidencias abiertas.

**Reglas → Comprobaciones en documentos** (las cambian los propietarios; los demás las consultan):

- **Regla de nomenclatura** (*Naming rule*): expresión regular que debe cumplir el código completo, como `(?<project>EL24)-[A-Z]{3}-L2-[A-Z0-9]{2}-[A-Z]{2}-[A-Z]-\d{4}` (el grupo `project` es el campo de proyecto del código). **Probar un código** indica al instante si un código cumple la regla.
- **Código de proyecto**, **Número de proyecto**, **Nombre del proyecto**: aquello con lo que compara V5; **Palabras clave de otro proyecto**, una por línea (el código o lugar de un proyecto anterior).
- **Valores esperados**: líneas `campo = valor` que debe mostrar el cajetín de cada lámina (las columnas del registro prevalecen sobre ellas).
- **Una fecha futura posterior a** tantos días; **Comprobaciones ejecutadas**: V1 a V5, cada una activada o desactivada.
- **Cajetín**: *Found by its labels* (predeterminado: DRAWING NO, TITLE, REVISION, DATE, SCALE, PROJECT y sus formas en rumano), o *Described here*: una región fija en una esquina de la página (su tamaño y márgenes en mm) y los campos, cada uno con su tipo, las etiquetas tras las que aparece impreso, si es obligatorio, su zona dentro de la región y los atributos DXF que lo proporcionan.

**Guardar los ajustes de comprobación** las envía; un valor que el servidor no acepte se indica junto a su campo. Actividad registra cada ejecución de las comprobaciones con su resultado.

## IDS en el servidor

Un servidor que disponga de esta función (Atrium Server desde W6b, como cde.lapinbim.com) comprueba también el modelo de cada envío frente a los **archivos IDS** del proyecto (buildingSMART IDS 1.0, véase [Comprobaciones IDS](ids.md)): la copia IFC que Lapin guarda con cada commit y cada archivo `.ifc` o `.ifczip` que emite el envío.

**Publicación → IDS en el servidor** lista los archivos IDS del proyecto con su título, versión, versiones IFC, cuántas especificaciones contienen, quién los subió y cuándo. Los propietarios pulsan **Añadir un archivo IDS…** (un archivo con el mismo nombre sustituye al existente) y el botón de papelera para eliminar uno; los demás los consultan. El botón de descarga guarda una copia; el botón de lista abre las especificaciones del archivo: a qué se aplica cada una y qué exige. Un archivo que no sea IDS 1.0 es rechazado, mostrando todos los problemas detectados por el servidor y su línea.

Con un proyecto abierto (Archivo → Colaborar → Colaborar…), los propietarios disponen también de **Poner los archivos IDS de este proyecto en el servidor**: lista los archivos IDS guardados en el proyecto (Gestionar → IDS…), cada uno marcado como **Nuevo** en el servidor, **Igual** que uno allí o **Modificado** (un archivo con ese nombre en el servidor pero distinto contenido). Marque los que desee enviar y haga clic en **Copiar los archivos marcados**; la sustitución de uno modificado pide confirmación primero. Cada archivo se envía por separado: si el servidor rechaza uno muestra sus problemas al lado, y los demás siguen enviándose. La operación inversa, **Traer los archivos IDS del servidor a este proyecto**, está en Gestionar → IDS… (editores y propietarios).

**Reglas** incluye dos interruptores (los cambian los propietarios): **Los archivos IDS se ejecutan en cada envío** y **Una especificación IDS que falla detiene la aprobación** (desactivado, una especificación fallida es una advertencia, no un error).

Las comprobaciones de un envío muestran un grupo **IDS** tras los documentos: cuántas especificaciones pasan y cuántas fallan, y después cada archivo IDS sobre cada modelo, especificación por especificación, **Cumple**, **Falla** o **Omitida** (escrito para otra versión IFC). Una especificación fallida muestra qué exige, los elementos que fallan (GlobalId, clase y nombre, el requisito, qué tiene el elemento y qué se espera; los 50 primeros y cuántos más hay) y **GlobalIds que fallan**, con un botón para copiarlos. Notas y advertencias avisan si el commit no tiene copia IFC en el servidor, o si un modelo no pudo leerse, era demasiado grande o tardó demasiado.

Antes de enviar, **Gestionar → Emitir… → En el servidor CDE → Comprobar en el servidor** (editores y propietarios) guarda el proyecto en el servidor y ejecuta allí sus archivos IDS sobre ese commit, mostrando el mismo informe; no se envía nada. Es la propia comprobación del servidor, la que cuenta para la aprobación; los archivos IDS propios del proyecto (Gestionar → IDS…) siguen ejecutándose aquí antes de Enviar a aprobación como antes.

## Pruebas de colisiones en el servidor

Un servidor equipado con el motor de Lapin (Atrium Server donde su despliegue disponga de uno) también ejecuta las **pruebas de colisiones** del proyecto en cada envío: las pruebas que usted configuró en Lapin (Gestionar → Detección de colisiones: los conjuntos de búsqueda, las pruebas duras, de holgura y de huecos con sus tolerancias y los estados que asignó a las colisiones), ejecutadas por el mismo motor que el escritorio sobre el commit enviado. No se configura nada en el servidor: modifique las pruebas en Lapin y guarde en el servidor.

Las comprobaciones de un envío muestran un grupo **Pruebas de colisión en el servidor**: cuántas colisiones están abiertas, cuántas son **nuevas desde la ejecución anterior** (la ejecución del envío previo sobre otro commit) y cuántas quedaron resueltas, y luego cada prueba con sus recuentos (una prueba desactivada muestra **did not run**). **Mostrar las colisiones** las lista, primero las nuevas: la prueba y el número de la colisión, su estado, ambos elementos (nombre, clase, planta y GlobalId) y cuánto se cruzan. El botón junto a los recuentos vuelve a ejecutar las pruebas en el servidor sobre ese commit (editores y propietarios); probar así un commit nunca altera la referencia con la que se compara el envío siguiente. En la primera ejecución del proyecto en el servidor todas las colisiones son nuevas.

**Reglas** incluye dos líneas más cuando el servidor ofrece esta función (las cambian los propietarios): **Las pruebas de colisión se ejecutan en cada envío** y **Las colisiones duras nuevas detienen la aprobación** junto con **Colisiones duras nuevas permitidas** (0 por defecto). Activada, un envío con más colisiones duras nuevas (de pruebas duras y de huecos, nuevas o activas: no las que revisó o aprobó en Lapin) que las permitidas no supera la puerta de publicación, igual que una especificación IDS fallida; un propietario aún puede aprobarlo con una nota. Si el motor del servidor no puede ejecutarse, las comprobaciones lo indican como advertencia: nunca bloquea un envío.

## Estudio solar en el servidor

Donde el servidor lo ofrece (su despliegue incluye el módulo urbano de Lapin y una licencia para él), **Publishing → Sun study** ejecuta un estudio solar sobre el último commit del proyecto: elija el **Día** (por defecto, el próximo solsticio de invierno) y las **Horas** (hora local, `9, 12, 15` o `9:30, 14`) y pulse **Ejecutar el estudio de soleamiento** (editores y propietarios). El servidor calcula las sombras sobre el suelo a cada hora en la ubicación del proyecto (su georreferencia, Gestionar → Ubicación; si no tiene, el lugar predeterminado de Lapin, lo cual indica el estudio) y las muestra como una imagen, con las sombras de cada hora rellenas de claro a oscuro, junto a una tabla por hora: altura y dirección del sol (acimut desde el norte) y área de las sombras. Los estudios realizados permanecen listados, primero el más reciente; pedir el mismo día y horas sobre el mismo commit sustituye su estudio. La licencia es del servidor: todos los miembros del proyecto los ven.

## Tokens de acceso y clientes de IA

Un cliente de IA (Claude Code, Claude Desktop u otro cliente del Model Context Protocol) puede trabajar por usted en los proyectos del servidor: leer los documentos de referencia y el texto de sus archivos, el registro, los contenedores, los envíos y las incidencias y, cuando le permita escribir, añadir y rellenar documentos de referencia y comentar en incidencias. Inicia sesión bien **mediante la dirección del servidor**, a través de una página de inicio de sesión del servidor en su navegador (los conectores de claude.ai y otros clientes que inician sesión por sí mismos), o bien con un **token de acceso** creado por usted (Claude Code, scripts); el cliente pasa a tener el rol de su cuenta en cada proyecto, nada más. Aprobar y rechazar envíos, sustituir, retirar o eliminar documentos y cambiar reglas o miembros sigue reservado a personas.

**Tokens de acceso…** (junto a **Cambiar contraseña…**, en la pantalla de inicio del navegador y en **Archivo → Colaborar → Colaborar…** en el escritorio, con sesión iniciada en el servidor) lista sus tokens: su nombre, su alcance, cuándo caducan y cuándo se usaron por última vez. Aparece cuando el servidor ofrece tokens de acceso.

Para conectar un cliente:

1. Escriba un nombre para el cliente (*Claude Code en el portátil del estudio*: aparecerá en la actividad del proyecto junto a lo que modifique), elija **Solo lectura** o **Lectura y escritura**, elija cuánto dura el token (de 30 días a un año; 90 días por defecto) y pulse **Crear un token**.
2. El token se muestra **una sola vez**. Cópielo con el botón de al lado; no puede volver a mostrarse (si lo pierde, revóquelo y cree otro).
3. Péguelo **únicamente en la configuración del cliente de IA**: nunca en un chat, un documento, un correo electrónico ni un proyecto. Quien lo posea actúa en el servidor como usted hasta que caduque o lo revoque. Para Claude Code, el panel muestra el comando que debe ejecutar con el token incluido:

   ```sh
   claude mcp add --transport http atrium https://cde.lapinbim.com/mcp --header "Authorization: Bearer <token>"
   ```

El botón de papelera **revoca** un token: los clientes que lo usan se detienen al instante. Cambiar su contraseña, o que un administrador desactive su cuenta, también revoca todos sus tokens.

### Conectar una aplicación mediante la dirección del servidor

Los clientes que inician sesión por sí mismos (los conectores personalizados de claude.ai y otros clientes MCP que siguen su flujo de inicio de sesión) no necesitan token: deles la dirección MCP del servidor, `https://cde.lapinbim.com/mcp` (la lista **Aplicaciones conectadas** la muestra con un botón para copiarla). En claude.ai: Ajustes → Conectores → **Añadir conector personalizado**, pegue la dirección y conéctelo.

1. El cliente abre la **página de inicio de sesión del servidor** en su navegador. Compruebe que la barra de direcciones muestra su servidor (`cde.lapinbim.com`) e inicie sesión con su correo electrónico y contraseña. La contraseña va únicamente al servidor, nunca a la aplicación.
2. La **página de consentimiento** muestra el nombre de la aplicación, el sitio al que volverá después su navegador (`claude.ai` en el caso de claude.ai), su cuenta y qué puede hacer la aplicación: **leer** los documentos de referencia, registro, contenedores, envíos e incidencias de los proyectos y, si lo solicita, **modificarlos** (añadir y rellenar documentos de referencia, comentar incidencias). Una aplicación que se registró por sí sola aparece marcada: su nombre es el que ella misma declara, así que continúe solo si inició esto desde una aplicación de confianza. Una aplicación que se ejecuta en este ordenador también muestra un aviso.
3. Pulse **Permitir**, **Permitir solo lectura** (así no podrá modificar nada) o **Denegar**. Su navegador regresa a la aplicación, que queda conectada.

**Aplicaciones conectadas** (en **Tokens de acceso…**, cuando el servidor lo ofrece) lista las aplicaciones que ha conectado: el nombre, el sitio al que regresa, su acceso, cuándo la conectó y cuándo se usó por última vez. El botón de papelera **revoca** una aplicación: se detiene al instante y solo vuelve a funcionar si la conecta de nuevo. Cambiar su contraseña, o que un administrador desactive su cuenta, también revoca todas sus aplicaciones. Una aplicación sin uso durante 30 días tiene que volver a iniciar sesión.

Lo que el cliente modifica figura en la **Actividad** del proyecto como cualquier otro cambio, marcado como realizado a través de MCP con el nombre del token o de la aplicación.

Todo lo que lee un cliente se envía a su proveedor del modelo: el texto de los documentos y las personas nombradas en certificados, notas simples y contratos. Utilice un cliente al que su estudio esté autorizado a enviar esos datos, dé al token acceso de **Solo lectura** (o **Permitir solo lectura** a la aplicación) salvo que necesite escribir, y revóquelo cuando termine el trabajo. Para desarrolladores, las herramientas y un ejemplo están en docs/mcp.md.

## Administración

Un administrador del servidor ve **Administración** (en la pantalla de inicio del navegador; **Archivo → Colaborar → Colaborar… → Administración…** en el escritorio):

- **Cuentas**: todas las cuentas con sus proyectos. **Crear cuenta** crea una a partir de un correo electrónico y un nombre; el servidor genera su primera contraseña y la muestra **una sola vez**: cópiela y entréguesela a la persona. **Desactivar** cierra las sesiones de alguien y rechaza nuevos inicios (sus proyectos, guardados e incidencias permanecen); **Activar** le devuelve el acceso. El botón de llave fija una nueva contraseña, mostrada una sola vez. **Administrador** concede o retira la administración (no puede quitársela a sí mismo ni desactivarse a sí mismo).
- **Nuevo proyecto**: crea un proyecto en el servidor con usted como propietario. Abra su página para añadir a los miembros.
- **Bandeja de salida de correo**: los correos que redacta el servidor (un envío a sus aprobadores, su aprobación o rechazo a su autor, una incidencia a su nuevo responsable), con su estado. El envío está desactivado hasta que el administrador del servidor configure los ajustes SMTP; hasta entonces los correos esperan en la bandeja de salida y no se pierde nada.

El navegador no guarda nada de las contraseñas: se muestran una sola vez y desaparecen.
