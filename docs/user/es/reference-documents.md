---
title: Documentos de referencia
order: 127
summary: Guarde los documentos que recibe su proyecto (el certificado de urbanismo, licencias y autorizaciones, notas simples registrales, estudios, modelos de consultores) en un solo registro con su carpeta, número, fechas y validez, y la lista de comprobación de licencias del certificado.
---

Un proyecto **recibe** documentos además de emitirlos: el certificado de urbanismo, las licencias y autorizaciones que solicita, la nota simple registral, el levantamiento topográfico, el estudio geotécnico, el IFC de un consultor. **Gestionar → Documentos de referencia…** los guarda en un registro dentro del proyecto, junto a las emisiones. Nada aquí forma parte del flujo ISO 19650 de contenedores: un documento recibido no pasa de WIP a Publicado. Tiene su propio estado.

El registro funciona en la aplicación de escritorio y en el navegador, con servidor o sin él. Los documentos y sus archivos se guardan en el archivo del proyecto.

![La carpeta de licencias, con el distintivo de la licencia](shots/reference-documents.webp)

## La ventana

A la izquierda, el **árbol de carpetas** con un contador en cada carpeta. Las dos carpetas inferiores, *Documentos escritos emitidos* y *Planos emitidos*, aparecen atenuadas: muestran lo que el proyecto ha emitido, y no se puede soltar nada allí. En el centro, la **lista** (tipo, título, emisor, número, fecha, válido hasta, estado), que se filtra por texto, tipo, fase, estado o *Caduca en N días*; haga clic en el encabezado de una columna para ordenar. A la derecha, el documento seleccionado.

## Añadir documentos

**Suelte archivos en cualquier lugar de la ventana**, o use **Añadir archivos…**. Cada archivo pasa a ser un documento, en la carpeta que está viendo (o en la carpeta de su tipo). Si un archivo ya lo tiene otro documento, se añade igualmente, y la ventana lo indica. Un archivo que supera el límite de tamaño no se guarda en el archivo del proyecto (solo su huella digital): la ventana indica cuál es.

**Nueva solicitud** crea un documento que ha pedido y aún no ha recibido, sin archivo. Cuando llegue el archivo, adjúntelo y el documento pasará a *Recibido*.

Arrastre un documento (o varios, manteniendo pulsada Ctrl o Cmd) sobre una carpeta para moverlo. Cuando el proyecto tiene una carpeta (Gestionar → Ajustes del proyecto… → Carpeta del proyecto), el archivo de cada documento también se copia en `Reference/` allí, en las mismas carpetas, y se mueve con el documento.

## El documento

Su formulario contiene el título, tipo, emisor, número, fecha, validez, fases, rol y carpeta, además de los campos adicionales de su tipo. Sus archivos pueden previsualizarse (un PDF página a página, una imagen integrada), guardarse como copia, quitarse del documento o ampliarse con otros archivos. Un IFC (o un .ifczip) ofrece **Abrir como vínculo**: se abre en el proyecto como vínculo de solo lectura, como Archivo → Vincular IFC…. Un archivo que el proyecto no guarda (uno por encima del límite de tamaño, en un servidor) se descarga primero del servidor.

**Sugerir** lee el texto del archivo y propone el número, la fecha, el emisor, el tipo y la validez, cada uno con las palabras de las que se leyó. Usted marca lo que es correcto y lo aplica; no se escribe nada sin su confirmación. Un escaneo no tiene texto y no recibe sugerencia. En la pestaña **Documentos** de un servidor CDE, **Sugerir** consulta al servidor, que lee el texto del archivo con las mismas reglas (un servidor demasiado antiguo para ello lo indica). Una validez que procede únicamente del periodo habitual del tipo aparece marcada como *orientativa*: lo que cuenta son las fechas escritas en el documento.

![Sugerir, con las palabras de las que se leyó cada valor](shots/reference-suggest.webp)

Nada se borra directamente. **Sustituido por…** vincula un documento con otro más reciente; **Retirar…** pregunta el motivo y conserva el registro. **Eliminar…** es para un archivo añadido por error.

## La lista de comprobación del certificado

Un documento del tipo *Certificado de urbanismo* tiene una pestaña **Lista de comprobación**: las licencias y estudios que exige. Márquelos en la lista o escriba los suyos propios. Vincule cada elemento al documento que responde a él, o pulse **Solicitar** para crear un documento solicitado y vincularlo. Cada elemento está como *faltante*, *solicitado*, *recibido* o *caducado*, y el resumen indica cuántos faltan todavía.

![La lista de comprobación: una licencia recibida, una solicitada, una faltante](shots/reference-checklist.webp)

La lista incluida con Lapin es orientativa. Las normas y los plazos de validez son responsabilidad suya: Lapin nunca afirma un plazo legal.

La lista ofrecida es la propia del proyecto: **Carpetas y tipos → Lista de comprobación** la edita. Renombre un elemento, asígnele la carpeta a la que irá un documento solicitado para él, ordene la lista, quite elementos, añada los suyos (**Nuevo elemento**) y haga clic en **Guardar lista de comprobación**. **Lista orientativa** vuelve a tomar la lista de Lapin. Un certificado conserva los elementos que marcó pase lo que pase con la lista. En un servidor CDE la lista es la del servidor, editada del mismo modo por sus propietarios.

![La lista de comprobación ofrecida, en Carpetas y tipos](shots/reference-checklist-offered.webp)

## Validez

Un documento recibido cuya fecha *válido hasta* haya pasado está **caducado**; uno que termina en los próximos 30 días está *próximo a caducar*. La barra de estado los cuenta; un clic abre la ventana filtrada por ellos. No se muestra nada cuando no hay ninguno.

![El contador de la barra de estado](shots/reference-expiring.webp)

## Carpetas y tipos

**Carpetas y tipos** edita la copia propia del proyecto del árbol de carpetas (renombrar, añadir, ordenar, eliminar: una carpeta que contiene documentos permanece hasta que los mueva), el idioma en que se nombran las carpetas en disco, la lista de tipos de documento con su carpeta, validez habitual y campos adicionales, y el tamaño a partir del cual un archivo no se guarda en el archivo del proyecto. Un proyecto creado en una interfaz en rumano empieza con nombres de carpetas en rumano.

## Escanear carpeta

En el escritorio, cuando el proyecto tiene una carpeta, **Escanear carpeta** lista los archivos en su `Reference/` que el registro no contiene, con la carpeta y el tipo que sugiere su ruta, para que los añada. También lista las copias del registro que faltan allí o que están en otra carpeta. El registro manda: un archivo desaparecido del disco es un aviso, nunca una eliminación.

## En documentos escritos

Los documentos leen el registro (consulte [Documentos](documents.md#reference-documents-in-a-document)):

- **Campos** `{{ref.<type>.number}}`, `.date`, `.issuer`, `.validUntil` y `.title` devuelven el último documento recibido de un tipo que sigue siendo válido (según su propia fecha): `{{ref.cu.number}}` es el número del certificado de urbanismo. Los documentos caducados, sustituidos, retirados y solicitados no se leen nunca. `{{ref.<type>.count}}` indica cuántos válidos hay. Las fechas se escriben en el idioma del documento.
- **Repetir sobre** *Documentos de referencia* (`{{reference.title}}`, `.number`, `.issuer`, `.date`, `.status`, `.folderPath`, `.pages`, los campos adicionales del tipo…) y sobre la *Lista de comprobación del certificado de urbanismo* (`{{check.label}}`, `.stateText`, y el número, la fecha y el emisor del documento que responde a él).
- **Tablas**: *Licencias y autorizaciones* (la lista de comprobación del certificado con los documentos que responden a ella) y *Documentos de referencia* (filtrada por tipo, carpeta y estado).

El certificado que leen es el último certificado recibido que sigue siendo válido.

![La lista de licencias y autorizaciones, rellenada desde el registro](shots/documents-permits.webp)

## Enviarlos con una emisión

**Gestionar → Emitir…** incluye **Incluir documentos de referencia**. Marque los documentos uno a uno, o una carpeta para marcar los documentos que contiene y los de sus subcarpetas (un documento solicitado no tiene archivo y no puede enviarse; una carpeta no incluye los sustituidos ni los retirados). Sus archivos acompañan a la emisión como copias con sus propios nombres (un segundo archivo con el mismo nombre recibe un número; el cuadro lista los nombres que tendrán los archivos, marcando el numerado), listados en la hoja de transmisión (tipo `REF`, con el número y el título del documento) y en el manifiesto con su SHA-256. En un servidor CDE son archivos de la emisión, no documentos del registro.

![Emitir: el certificado y la carpeta de licencias marcados](shots/issue-references.webp)

Un archivo por encima del límite de tamaño no está en el archivo del proyecto. Se descarga primero del servidor del proyecto. Sin servidor, se usa la copia de la carpeta del proyecto o el archivo desde el que se añadió. Si no se encuentra en ningún sitio, queda fuera de la emisión y Lapin indica cuál es.

## Con un servidor

En un proyecto guardado en un servidor CDE, los documentos se guardan también allí, y el **servidor manda**. **Sincronizar incidencias y documentos** (Archivo → Colaborar → Colaborar…) trae los documentos del servidor al proyecto y envía los suyos; **Guardar en el servidor** y **Obtener lo último** hacen lo mismo junto con las incidencias. Los documentos se emparejan por su id y se fusionan campo por campo: cuando dos personas cambiaron el mismo campo, se conserva el valor de quien escribió por último, y Lapin indica cuántas ediciones coincidieron con las de otra persona. Lo que otros cambiaron se indica por su nombre.

- Un archivo por encima del límite de tamaño permanece en el servidor y no en el archivo de su proyecto. Se descarga cuando lo abre, lo previsualiza o guarda una copia.
- La eliminación sigue los roles: los observadores leen, los editores añaden y modifican los documentos que añadieron, los propietarios modifican cualquier documento, eliminan uno y editan las carpetas y tipos. Un cambio que el servidor rechaza (su rol no lo permite) vuelve a quedar como estaba, y Lapin indica por qué.
- El mismo registro está en la página del proyecto en el navegador, en la pestaña **Documentos**, sin necesidad de abrir el proyecto: consulte [Servidor CDE](cde-server.md). Allí el IFC de un consultor se abre en el visor 3D de solo lectura del navegador, solo o vinculado al último guardado del proyecto, con el informe IDS que el servidor hizo de él.
