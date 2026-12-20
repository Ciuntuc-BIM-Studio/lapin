---
title: Familias
order: 86
summary: Las familias ahora son partes — objetos propios con parámetros, una mesa, un armario, un banco — gestionados en Studio → Partes…, colocados como cualquier elemento y exportados con la clase IFC que elija.
---

## Las familias ahora son partes

Lo que antes era una **familia** es ahora una **parte**. Un proyecto guardado con familias las abre como partes con los mismos nombres, valores e identificadores, y los objetos colocados a partir de ellas permanecen donde estaban. Cada esquina que era una fórmula de los parámetros es ahora un boceto propio de la parte, con sus cotas como restricciones, de modo que una parte se edita in situ en el **Editor de piezas**: seleccione un objeto de ella y pulse **Tab** (consulte la página [Partes](studio-parts.md)). Los archivos antiguos **`.lapinfamily`** se siguen leyendo y entran como partes.

Una parte es un objeto que define una vez y coloca tantas veces como necesite. Tiene **parámetros** (un ancho, una altura, un sí/no para un estante) y **cuerpos**, cada uno un boceto cerrado extruido una profundidad, y también puede contener **elementos** como muros o mobiliario (véase Partes). Cada objeto colocado conserva sus propios valores y sigue a la parte cuando usted la modifica. Una parte pertenece al proyecto; para usarla en otros proyectos, guárdela en una biblioteca (más abajo).

## Studio → Partes…

**Studio → Partes…** abre el [Catálogo de colocación](interface.md#the-place-catalogue) en las partes, para colocar una; su botón **Piezas…** abre el gestor: las partes del proyecto, cada una con el número de objetos que la usan.

![El diálogo Partes: las partes del proyecto y, para la elegida, su nombre, clase y botones](shots/parts-dialog.webp)

- **Nuevo** inicia una caja con los parámetros W, H y D, lista para editar.
- **Nombre**: escriba uno nuevo y pulse Intro. **Clase IFC** es la clase con la que se exporta el objeto: Building element proxy (por defecto), Furnishing element, Column, Beam, Member, Plate, Slab, Wall, Flow terminal y otras. El resto de la definición se conserva.
- **Abrir en el editor de piezas** cierra el diálogo, cambia a 3D y abre la parte en el Editor de partes, donde se editan sus bocetos, cuerpos, pasos, parámetros y elementos. Cuando la parte aún no tiene ningún objeto, se edita sobre un objeto temporal que desaparece al cerrar el editor; no queda nada en el modelo.
- **Colocar en la planta**, **Exportar…**, **Guardar en este ordenador** y **Eliminar** están debajo; no se permite eliminar mientras haya objetos de la parte en el proyecto.
- **Importar…** lee un archivo `.lapinpart` o un archivo `.lapinfamily` antiguo mediante la vista previa de importación.

Los parámetros, los cuerpos y sus fórmulas ya no se editan aquí en una tabla: son el navegador y Parámetros del Editor de partes (véase Partes). Una celda sigue siendo un número o una fórmula de los parámetros, como `W - 0.04`, `H / 2` o `2 * T`, y la condición **Se crea cuando** de un cuerpo sigue desactivándolo (`HasShelf`, o una comparación como `W > 1.2`).

## Colocar objetos

**Studio → Parte** coloca un objeto: elija la parte en la barra y haga clic en la planta. **R** la gira un cuarto de vuelta, **M** la refleja en simetría, y los botones de la barra hacen lo mismo. Un fantasma del objeto, dibujado con líneas, sigue al cursor en la planta, girado y reflejado según indica la barra y tan ancho como indiquen los valores de la barra. La barra tiene también un campo por parámetro: escriba un valor para el siguiente objeto o déjelo vacío para usar el de la parte. **Editar…** abre la parte en el gestor. **Colocar en la planta** en el gestor inicia la misma herramienta.

![El fantasma de la mesa en el cursor, girado un cuarto de vuelta](shots/part-place-ghost.webp)

![La barra de la herramienta Parte: la parte, su giro, su simetría y sus valores](shots/part-place-bar.webp)

Un objeto se desplaza, se gira, se refleja, se copia y se elimina como cualquier elemento. Se guarda en la planta en la que lo colocó. Los nombres antiguos de la herramienta (**Familia**, **Familias…**) siguen funcionando en atajos, herramientas rápidas e interfaces guardadas.

## Propiedades de un objeto

Seleccione un objeto para ver su sección **Parte** en las propiedades. Muestra la parte y su clase IFC, y **Piezas…** abre el gestor en ella; el botón **Editor de piezas** debajo (o **Tab**) abre el editor. Debajo, la sección **Parámetros** enumera únicamente los parámetros que la parte **publica**: un parámetro de ejemplar es un campo para este objeto (un campo vacío toma el valor de la parte; escriba un valor para darle el suyo propio, bórrelo para volver), un parámetro de tipo es de solo lectura, y uno derivado muestra su fórmula. Con varios objetos de una parte seleccionados, un valor se aplica a todos ellos. Una parte con tamaños tiene allí un selector **Tamaño**, y también en la barra al colocar. Consulte [Partes](studio-parts.md) para configurar los parámetros. Debajo, **Giro**, **Altura sobre la planta** y **Simetría** son los campos propios del objeto.

![Propiedades de un objeto: su propio ancho, el estante desactivado, los valores de la parte en gris](shots/part-properties.webp)

![Los objetos mesa en 3D, colocados en la casa](shots/part-3d.webp)

Una parte no puede eliminarse mientras haya objetos de ella en el proyecto: elimine primero los objetos.

## Crear parte desde boceto

Dibuje contornos cerrados en una planta, una sección o un alzado con las herramientas de Dibujo (polilíneas cerradas, rectángulos y círculos), selecciónelos y elija **Crear pieza desde boceto…**, en el grupo **Parte** de la pestaña Dibujo o con clic derecho. El cuadro de diálogo pide el **nombre**, la **profundidad** y la **clase IFC**. Los contornos de una planta quedan tumbados y los de una sección o un alzado quedan verticales. Con **Ancho, alto y profundidad como parámetros** activado, la parte tiene los parámetros `W`, `H` y `D`, y las esquinas derecha y superior del contorno siguen a `W` y `H`, por lo que se estira. El dibujo 2D permanece donde estaba. La nueva parte queda seleccionada en el gestor; **Abrir en el editor de piezas** abre su boceto, dibujado desde su contorno y restringido.

![Crear parte desde boceto: su nombre, profundidad y clase IFC](shots/part-from-sketch.webp)

![La nueva parte en su modo de edición: su boceto es propio de la parte](shots/part-from-sketch-tree.webp)

## Archivos y bibliotecas

Una parte se exporta como archivo **`.lapinpart`** (**Exportar…**) y se vuelve a leer con **Importar…**; un archivo `.lapinfamily` creado por una versión anterior también se lee. **Guardar en este ordenador** guarda una copia que la **Biblioteca** ofrece en todos los proyectos (**Guardar en la biblioteca** en el Editor de partes hace lo mismo). En la aplicación de escritorio, **Carpetas de la empresa** en el diálogo lista las partes en las carpetas de su empresa; un clic añade una al proyecto, y **Guardar en la carpeta de la empresa…** escribe la parte elegida en una carpeta con permiso de escritura. Consulte *Carpetas de empresa en los diálogos de biblioteca* en la página Interfaz.
