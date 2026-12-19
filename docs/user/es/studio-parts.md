---
title: Partes
order: 87
summary: El Editor de partes crea una parte a partir de bocetos y cuerpos regidos por parámetros con nombre y fórmulas; cada objeto de la parte los sigue, y la Biblioteca guarda las partes para reutilizarlas.
---

<!-- video studio-parts -->

## Qué es una parte

Una **parte** es un objeto de Studio con una definición detrás: bocetos, los cuerpos dibujados a partir de ellos, los pasos aplicados a ellos (empalmes, vaciados…) y **parámetros** que lo dirigen todo. Una parte se coloca tantas veces como haga falta, y cada objeto conserva sus propios valores de parámetros. Revit lo llama familia e Inventor una pieza con iParts; aquí es una única entidad, editada en el **Editor de piezas**.

**Las familias son partes.** Un proyecto guardado con familias se abre con los mismos objetos como partes, con los mismos nombres, valores e identificadores. **Studio → Partes…** las gestiona (la página Familias lo describe).

## Crear una parte, paso a paso

Una placa con un rebaje ranurado y un taladro, cuya longitud de ranura es un parámetro.

1. **Empezar.** En el explorador del proyecto abra **Biblioteca**, elija **Partes** y pulse **Nueva pieza**. Se abre el Editor de partes sobre la parte nueva. La parte empieza como una caja con los parámetros **W** (ancho), **D** (profundidad) y **H** (altura); la caja es su cuerpo director, una referencia azul a partir de la cual crear paneles (véase [Paneles desde un cuerpo director](#paneles-desde-un-cuerpo-director)). No se coloca nada en su modelo: la parte se edita sobre un objeto temporal que desaparece al terminar.

   ![El Editor de partes sobre una parte nueva: el explorador a la izquierda, Parámetros a la derecha, las herramientas sobre la vista](shots/parts-editor-empty.webp)

2. **Bocetar.** Pulse **Boceto** en la barra, elija un plano (y, si quiere, a qué distancia queda el boceto de él) y pulse **+ Boceto**. La cámara gira perpendicular al plano. Dibuje con las herramientas de Dibujo de la barra: un **Rectángulo** y un **Círculo** dentro de él.

3. **Nombrar una cota.** Elija una herramienta de cota, seleccione el lado inferior del rectángulo, pulse Intro y escriba `Slot = 400`. Ahora la parte tiene un parámetro **Slot** de 400 mm y la cota queda ligada a él: cambie el parámetro y el boceto la sigue. El nombre es la clave usada en las fórmulas.

   ![Una cota escrita como Slot = 400 en el boceto de la parte](shots/studio-part-sketch-named.webp)

   ![El mismo boceto con la cota creada: la parte tiene un parámetro Slot](shots/studio-part-sketch-named-done.webp)

4. **Terminar el boceto** con **Esc** (o **Terminar boceto** en su barra). Vuelve al editor.

5. **Extruir.** Pulse **Extruir**, escriba una profundidad (`50 mm`, o una fórmula como `=Slot / 8`) y pulse **Añadir**. El círculo dentro del contorno se convierte en un **hueco**: deje activado **Huecos de los contornos interiores**. Ahora la placa es la parte, así que retire la caja inicial (el cuerpo director) con la **×** de su fila en el explorador (una parte conserva al menos un cuerpo).

   ![El formulario Extruir: el boceto, Nuevo, la profundidad](shots/parts-editor-extrude.webp)

6. **Cortar.** Haga un segundo boceto en otro plano, dibuje un rectángulo y después **Extrúyalo** con **Operación: Cortar**: resta su forma del primer cuerpo. **En ambos sentidos desde el boceto** corta hacia ambos lados del plano del boceto.

   ![El formulario Cortar, y el corte en la parte](shots/parts-editor-cut.webp)

   ![La parte con el corte hecho](shots/studio-part-cut.webp)

7. **Fórmulas.** En **Parámetros**, pulse **+ Parámetro** y, en la columna **Fórmula** de la nueva fila, escriba `Slot / 2`. El parámetro es derivado: su valor se calcula cada vez que se consulta.

   ![Parámetros: Slot, y un parámetro calculado a partir de él](shots/studio-part-params-formula.webp)

8. **Terminar.** Pulse **Terminar pieza** (o Tab, o Esc). La parte queda en la Biblioteca, lista para colocar.

## Formas especiales

Una parte no es solo cajas y extrusiones. Un boceto puede tener una curva libre, una extrusión puede estrecharse o retorcerse, un barrido puede ascender como un pasamanos de escalera y un cuerpo puede modelarse a mano como arcilla. Todo ello sigue obedeciendo a los parámetros de la parte.

### Un contorno libre con Spline

Un tablero de mesa arriñonado, de 40 mm de espesor, con una de sus dimensiones como parámetro.

1. En el Editor de partes pulse **Boceto**, elija el plano y pulse **+ Boceto**. En la barra del boceto elija **Spline** (o **Dibujo → Spline**, o escriba `SPL`).
2. Haga clic en los puntos por los que debe pasar la curva, uno tras otro. La curva pasa suavemente por cada punto. <kbd>U</kbd> deshace el último punto, <kbd>C</kbd> cierra la curva en un contorno (tres puntos o más) y <kbd>Enter</kbd> la deja abierta.
3. Elija la herramienta de cota, seleccione dos de sus puntos y escriba `Span = 730`: la parte tiene un parámetro **Span** y la cota se mantiene. Arrastre después un punto: la curva lo sigue y la cota permanece.

   ![Una spline cerrada en el boceto de una parte, con dos de sus puntos acotados como Span](shots/parts-shapes-spline.webp)

4. Termine el boceto y **Extrúyalo**. Una spline cerrada es un contorno como cualquier otro, así que puede tener huecos en su interior.

   ![La spline extruida 40 mm: un tablero de mesa](shots/parts-shapes-spline-body.webp)

Los puntos de una spline admiten restricciones y cotas; la curva entre ellos no. **Elipse** está en la misma barra: su centro y los extremos de sus dos semiejes admiten restricciones, y los semiejes admiten cotas.

### Conicidad y torsión

Un pilar cuadrado que gira 90 grados a lo largo de su altura y se estrecha ligeramente hacia arriba.

1. Dibuje el cuadrado en un boceto y pulse **Extruir**.
2. Escriba la profundidad, abra **Más** y rellene **Conicidad (°)** y **Torsión (°)**. Conicidad inclina las caras hacia dentro ese ángulo (un ángulo negativo las abre hacia fuera). Torsión gira la sección ese ángulo al llegar al extremo lejano, alrededor de su centro. Ambos aceptan un valor o una fórmula como `=A`.

   ![Extruir con Conicidad y Torsión bajo Más](shots/parts-shapes-twist-form.webp)

3. Pulse **Añadir**.

   ![El pilar retorcido](shots/parts-shapes-twist.webp)

### Un pasamanos helicoidal

Un círculo que asciende, con un pasamanos redondo a lo largo de él.

1. Bocete un círculo en el plano superior para el recorrido y otro boceto en el plano frontal con un círculo pequeño donde empieza el recorrido (la sección del pasamanos).
2. Pulse **Barrido**, elija el círculo pequeño como **Boceto** y el grande como **Boceto de trayectoria**.
3. En **Más**, escriba **Elevación** `=H` (cuánto sube la trayectoria) y **Vueltas** `3`. Un círculo que sube es una hélice. **Torsión** gira la sección a lo largo del recorrido y **Tamaño al final** la hace mayor o menor al llegar al extremo. **Trayectoria: Puntos en el espacio** admite una trayectoria dada por puntos en lugar de un boceto.

   ![Barrido con Elevación y Vueltas bajo Más](shots/parts-shapes-spiral-form.webp)

   ![La parte colocada en el modelo: un pasamanos en espiral](shots/parts-shapes-spiral.webp)

### Un cuerpo de forma libre

Un cojín que mantiene el ancho y la profundidad que indica la parte, elevado en el centro.

1. Pulse **Forma libre**. **Partir de** una **Caja** (también un **Cilindro**, un **Plano** con espesor o **Un sólido del modelo**). Los tamaños parten de `=W`, `=D` y `=H`: el cuerpo sigue el ancho, la profundidad y la altura de la parte. Aquí la altura es `=H / 6`.

   ![El formulario Forma libre](shots/parts-shapes-free-form.webp)

2. Pulse **Añadir y modelar**. Se abre la jaula sobre el cuerpo, como en un sólido SubD (la página Studio explica las herramientas de la jaula). Seleccione un punto.
3. En **X**, **Y** y **Z** de la barra escriba una longitud o una fórmula de los parámetros: `=H / 2` en **Z** eleva el centro de la cara superior hasta la mitad de la altura, sea cual sea el tamaño de la parte. El cuerpo suave sigue a su jaula con holgura: un punto movido solo desplaza la superficie bajo él menos de la mitad, así que muévalo bastante más allá de donde quiera la superficie (o mueva varios puntos a la vez) para lograr una forma apreciable. Una coordenada sujeta por una fórmula lo indica y no se mueve al arrastrar. **Simetría** modela una mitad y la otra la sigue; **Nivel** indica lo suave que es el cuerpo; **Espesor** da volumen a una superficie abierta.

   ![La jaula de un cojín, con su punto superior sujeto por =H / 2](shots/parts-shapes-free-cage.webp)

4. Pulse **Listo**. Cambie **Ancho** en Parámetros, o el ancho de un objeto colocado: toda la forma se estira y el punto sujeto mantiene su fórmula. **Editar forma** bajo el cuerpo en el explorador vuelve a la jaula.

   ![El mismo cojín colocado dos veces, uno de ellos de 1,6 m de ancho](shots/parts-shapes-free-wide.webp)

El botón **Crear parte** en la tarjeta de un sólido SubD (página Studio) hace lo mismo a partir de un cuerpo que ya haya modelado en el modelo.

## El Editor de partes

Seleccione un sólido de Studio o una parte colocada en 3D y haga una de estas cosas: pulse **Tab**, haga **doble clic** sobre él, o use **Editor de piezas** en **Studio → Partes** o en sus Propiedades. **Nueva pieza** y **Abrir en el editor de piezas** en la Biblioteca también lo abren, sin ningún objeto elegido.

![Una mesa en el modelo, seleccionada](shots/studio-part-model.webp)

![El Editor de partes: el explorador a la izquierda, las herramientas y la parte sobre la vista, Parámetros a la derecha](shots/studio-part-edit.webp)

- El **explorador** ocupa el lugar del explorador del proyecto a la izquierda (sección siguiente).
- **Parámetros** ocupa el lugar de las propiedades a la derecha: **Nombre | Valor | Fórmula**, como los Tipos de familia de Revit.
- La **barra** sobre la vista 3D tiene el nombre de la parte (cámbielo allí), **Mostrar modelo**, **Guardar en la biblioteca** y **Terminar pieza**, y debajo las herramientas.

El resto del modelo se atenúa y no se puede seleccionar, pero puede ajustarse a él con referencias; **Mostrar modelo** lo oculta del todo (empieza desactivado para una parte abierta desde la Biblioteca). Cada cambio es un único paso de deshacer. Para salir, pulse **Terminar pieza**, **Tab** o **Esc**. Tab no hace nada especial mientras un campo de texto tiene el foco, mientras hay un diálogo abierto o mientras hay una herramienta en curso.

### Las herramientas

| Herramienta | Qué hace |
|---|---|
| **Boceto** | Un boceto en un plano del origen de la parte, con un desfase opcional (una longitud o `=fórmula`). |
| **Extruir**, **Revolución**, **Barrido**, **Solevación** | Un cuerpo a partir de un boceto: a lo largo de una profundidad (o en ambos sentidos), alrededor de un eje un ángulo, a lo largo de un boceto de trayectoria o pasando por varios bocetos. Cada uno tiene **Operación**: **Nuevo**, **Unir** (unirlo con el cuerpo anterior, o con el que elija), **Cortar** (restarlo de ellos) o **Intersecar** (conservar solo lo que comparte con él). **Huecos de los contornos interiores** convierte en hueco cada contorno cerrado dentro del propio del cuerpo, incluso uno dibujado después. Un cuerpo puede tener su propio **Material**. |
| **Empalme**, **Chaflán**, **Empujar/Tirar**, **Vaciado**, **Simetría**, **Matriz** | Las herramientas 3D de Studio. En el Editor de partes lo que crean es un **paso de la parte**, de modo que todos los objetos de la parte lo tienen y sigue los parámetros. |
| **Panel desde una cara**, **Panel vertical**, **Panel horizontal**, **Panel frontal** | Paneles creados a partir de las caras del cuerpo director: véase [Paneles desde un cuerpo director](#paneles-desde-un-cuerpo-director). |

La profundidad, el ángulo y los desfases admiten un valor en la unidad del proyecto o una fórmula de los parámetros.

**Los mismos comandos que en el modelo.** EXTRUDE, REVOLVE, SWEEP y LOFT, escritos o desde la pestaña Studio, piden en el Editor de partes lo mismo que piden en el modelo y crean un cuerpo de la parte. Abra un boceto de la parte, dibuje el perfil cerrado y ejecute el comando: elija el perfil y luego escriba la profundidad (o elija el eje, la trayectoria o los demás bocetos). El boceto se cierra por usted y el cuerpo se añade en un solo paso de deshacer. Sin ningún boceto abierto, el comando pide uno de los bocetos de la parte por su nombre (**S1**, **S2**…). Escriba **NEW**, **J** (**Unir**), **CUT** o **INT** (**Intersecar**) en cualquier mensaje para elegir la operación; empieza como Nuevo. Una revolución puede girar alrededor del eje **U** o **V** del propio boceto, un barrido discurrir por otro boceto de la parte y una solevación pasar en orden por los demás bocetos de la parte. Las booleanas hacen lo mismo con los cuerpos de la parte: haga clic en un cuerpo en la vista 3D y luego **SUBTRACT**, **UNION** o **INTERSECT** (o **BooleanDifference**, **BooleanUnion**, **BooleanIntersection**) hace que corte, una o interseque el cuerpo anterior, igual que hace un sólido en el modelo. Un cuerpo tiene el mismo tamaño sea cual sea el modo en que se creó.

![El Editor de partes: un perfil dibujado en el boceto de la parte, EXTRUDE en la línea de comandos con sus palabras clave New/Join/Cut/Intersect](shots/parts-editor-commands.webp)

### El explorador

![El explorador: origen, cuerpos con sus bocetos y pasos](shots/studio-part-tree.webp)

- **Origen**: los tres planos de la parte, superior (xy), frontal (xz) y derecho (yz). Señale uno para verlo en 3D, o haga clic en él para dejarlo visible.
- **Cuerpos**, en orden, cada uno con su boceto debajo. Los botones de un cuerpo lo modifican (operación, profundidad, material, nombre), lo mueven antes o después, o lo eliminan. Un cuerpo que solo se crea cuando se cumple una condición lo indica (*se crea cuando HasShelf*) y aparece atenuado mientras está desactivado. Haga clic en un boceto para volver a dibujar en él; junto a él están su desfase, renombrar y eliminar. Haga clic en el nombre de un cuerpo, o en el propio cuerpo en la vista 3D, para seleccionarlo solo: se ilumina en la vista y su fila queda marcada; vuelva a hacer clic para regresar a toda la parte. (En una planta o una sección, la parte es un único dibujo: los cuerpos se eligen en 3D o en el explorador.)
- **Pasos**: lo que hicieron las herramientas 3D. Active o desactive uno, muévalo o elimínelo; sus valores se editan en su fila.
- **Elementos**: lo que contiene la parte (más abajo).

## Parámetros

![Parámetros: grupos, un valor, un parámetro derivado con su fórmula](shots/studio-part-params.webp)

Cada fila tiene un **Nombre** (la etiqueta y, al lado, la clave usada en las fórmulas), un **Valor** y una **Fórmula**.

- **Valor** es el valor propio de la parte, del que parte cada objeto. Escriba un número (una longitud en la unidad del proyecto, o con una unidad: `1600`, `1.6m`).
- **Fórmula** hace que el parámetro sea **derivado**: escriba una fórmula de los demás parámetros (`W / 2`) y el valor se calcula cada vez que se consulta, sin almacenarse nunca. Vacíe la fórmula para quitarla.
- Escribir `Slot = 400` en la cota de un boceto crea el parámetro y liga la cota a él, como en los pasos anteriores.
- El menú **⋯** de una fila abre el resto: **Ejemplar** (cada objeto puede tener su propio valor) o tipo (el valor de la parte para todos), **Publicadas** (visible en las Propiedades del objeto en el modelo), **Medido como** (más abajo), la clave, etiqueta, descripción, grupo, mínimo y máximo, clase y unidad, **Subir**, **Bajar** y **Eliminar**. El motor rechaza **Eliminar** mientras una fórmula o una cota siga usando el parámetro, e indica dónde.
- **+ Parámetro** añade uno del tipo de al lado: longitud, número, ángulo, sí/no, texto o número entero. La **Clase IFC** sobre las filas es lo que es la parte en IFC; cambiarla afecta a los objetos ya colocados.

**Los valores de un objeto concreto** no se editan aquí: seleccione el objeto en el modelo y ajústelos en Propiedades (sección siguiente). Cuando el objeto que está editando tiene un valor propio, su fila indica *aquí* y el valor, con una × para que vuelva a seguir a la parte.

### Tamaños

Un **tamaño** es un conjunto con nombre de valores (los tipos de familia de Revit, las filas de iPart de Inventor). Sobre las filas, **Tamaño** elige qué muestra y edita la columna Valor: **Predeterminados** (los valores propios de la parte) o un tamaño, cuyos valores edita entonces la columna. **+** añade un tamaño partiendo de los valores actuales, y el lápiz y la papelera lo renombran y lo eliminan. El botón de tabla muestra los valores de todos los tamaños lado a lado, para editarlos allí. Un objeto colocado elige su tamaño con el selector **Tamaño** de sus Propiedades (y en la barra al colocarlo); toma los valores del tamaño, y los valores propios del objeto prevalecen sobre los del tamaño.

## Probar

**Probar** (el conmutador en la parte superior de Parámetros) le permite ensayar valores sin cambiar la parte. Mientras está activado, cambiar un valor solo pide al motor una **vista previa**: la parte con esos valores se dibuja como un **fantasma** discontinuo sobre la parte en 3D, con su **volumen** bajo la tabla. Un valor que no da una parte válida (una profundidad no positiva, una fórmula que falla) muestra el motivo del motor en lugar de un fantasma.

**Conservar** convierte los valores probados en los nuevos valores predeterminados de la parte, en un solo paso de deshacer. **Deshacer** los descarta; desactivar Probar hace lo mismo.

![Probar: Ancho cambiado a 2 m, el fantasma dibujado en trazo discontinuo sobre la mesa y el volumen bajo la tabla](shots/studio-part-flex.webp)


## En el modelo: los parámetros publicados

De vuelta en el modelo, las Propiedades de una parte colocada muestran **solo sus parámetros publicados**. Un parámetro de ejemplar es un campo editable para este objeto (un campo vacío toma el valor de la parte); un parámetro de tipo es de solo lectura, con una insignia *tipo*; uno derivado es de solo lectura con una insignia *fórmula* y su fórmula al pasar el cursor. **Editor de piezas (Tab)**, en la sección **Parte** al principio de Propiedades, entra en el editor, donde se configura todo lo demás. Con varios objetos de una parte seleccionados, un valor se aplica a todos ellos. Si la parte tiene tamaños, un selector **Tamaño** allí elige uno para el objeto.

## Los valores de una parte en tablas, filtros y el presupuesto

Los **parámetros publicados** de una parte colocada, incluidos los derivados, son campos del elemento con el nombre de sus claves: la columna **L** de una tabla de campos lista la longitud de cada parte colocada, **N** su número derivado de postes, una columna de fórmula `= L * N` los calcula, una regla de filtro *L es mayor que 10* selecciona las más largas y una etiqueta o texto en vivo escribe `{L}` (en la unidad del proyecto). Se calculan cada vez que se consultan a partir de la parte y de los valores propios del objeto, de modo que una tabla sigue al instante cualquier valor que cambie; no se almacena nada en el elemento. En el selector de campos figuran entre **Sus parámetros**, en el conjunto `Lapin_PartParameters` (`Lapin_PartParameters.L` identifica uno cuando otro campo tiene el mismo nombre). Un parámetro no publicado no es un campo.

Un parámetro marcado como **Medido como** en el menú de su fila es también una **cantidad** de la parte colocada, en el conjunto propio de Lapin `Lapin_PartQuantities` (`Lapin_PartQuantities.L` en una tabla, el grupo de cantidades en el selector de campos). Los artículos del presupuesto sobre la parte (**Ejecución → Asignar artículos…**, la parte es un tipo como cualquier otro) lo leen primero: una parte de valla cuyo **L** está marcado como Longitud, valorada con un artículo en metros, cuesta 20 m para una valla de L = 20 m, no su volumen; un número entero **N** marcado como Recuento, valorado por unidad, da N unidades por parte colocada. Un artículo según una medida que la parte no haya marcado lee el cuerpo de la parte como antes (su volumen, su superficie). La exportación IFC escribe los parámetros marcados como el conjunto de cantidades `Lapin_PartQuantities` del elemento, junto a sus cantidades base.


## Las partes de la Biblioteca

La pestaña **Biblioteca** del explorador (antes se llamaba Catálogo) lista las partes bajo la pastilla **Partes**, cada una como una tarjeta con una pequeña imagen de la parte.

![Las partes de la Biblioteca: las partes del proyecto en tarjetas](shots/parts-library.webp)

- **Nueva pieza** crea una y la abre en el Editor de partes.
- En una tarjeta: **Colocar** (también un clic en la tarjeta) la pone en la mano para colocarla, **Abrir en el editor de piezas** la edita, **Duplicar** hace una copia para modificarla y **Guardar en la biblioteca** la guarda en este ordenador como archivo `.lapinpart`.
- En **De las bibliotecas**, las partes guardadas (y las de las carpetas de empresa y de extensiones) tienen la misma imagen y un botón **Colocar**: la parte se añade al proyecto y pasa a la mano de inmediato.

Una parte que nadie ha colocado se edita sobre un **objeto temporal**, que desaparece al cerrar el editor; la parte permanece.

## Veta, tipo de pieza y lista de despiece

Los cuerpos de una parte son sus **tableros** cuando fabrica mobiliario: los costados, el fondo, la tapa y la trasera de un casco. Cada tablero tiene una **veta** y un **tipo de pieza**, y la lista de despiece los cuenta.

- **Veta**: en qué dirección corre la veta de la madera sobre el tablero. **A lo largo del lado más largo** es lo que tiene cada tablero hasta que indique otra cosa. **Vertical** corre hacia arriba en un tablero vertical y de delante hacia atrás en uno horizontal (un estante, una tapa); **Horizontal** corre transversalmente en un tablero vertical y a lo ancho del mueble en uno horizontal; una **Dirección dibujada** son tres números en los ejes propios de la parte (x, y, z), proyectados sobre la cara de cada tablero.
- **Tipo de pieza**: un término para lo que es el tablero (Costado de casco, Estante, Trasera, Puerta, Frente de cajón…). Lapin sugiere algunos; cualquier palabra suya se conserva.

Configúrelos para un tablero en el Editor de partes: el formulario del cuerpo tiene **Veta** y **Tipo de pieza**, así que cada copia colocada de la parte los tiene. Configúrelos para una parte colocada (o cualquier sólido de Studio) en su sección **Tablero** de Propiedades: su veta allí vale para todos sus tableros y prevalece sobre la de su parte. La sección también lista sus tableros tal como los mide Lapin, largo según la veta × ancho × espesor. Un tablero con veta definida muestra la textura de su material orientada según ella en 3D; uno sin ella se dibuja como siempre.

![La sección Tablero de un casco de mueble: su veta vertical, su tipo de pieza y sus cinco tableros medidos](shots/woodworking-board.webp)

### Girar veta: gire la veta de un tablero con un clic

**Studio → Partes → Girar veta** (también **Interiores → Tableros → Girar veta**, o escriba **GRAIN** en la línea de comandos) gira 90° la veta de un tablero con un clic:

1. Inicie la herramienta y pase el cursor sobre un tablero en la vista 3D. Su cara se ilumina con una flecha en el sentido actual de la veta y, junto al cursor, lo que hará un clic (*Costado izquierdo: Lado más largo → Horizontal*).
2. Haga clic. La veta gira un cuarto de vuelta: **Vertical** pasa a **Horizontal** y viceversa; **A lo largo del lado más largo** pasa a la dirección transversal a él; una dirección dibujada gira perpendicular a sí misma en la cara del tablero. La textura en 3D la sigue al instante, y la lista de despiece mide el nuevo largo y ancho del tablero la próxima vez que se muestra.
3. Haga clic en más tableros, o de nuevo en el mismo. Cada clic es un único paso de deshacer. **Esc** sale de la herramienta.

En una parte colocada con varios tableros (un casco, un kit), solo gira el tablero sobre el que hace clic: los demás conservan su veta. Para girar muchos tableros a la vez, selecciónelos primero y haga clic en uno de ellos, o selecciónelos y escriba **GRAIN**: giran todos los tableros de todas las partes seleccionadas. Elegir una veta en la sección **Tablero** la fija de nuevo para toda la parte y sustituye los giros hechos tablero por tablero.

![Girar veta sobre el costado de un casco: su flecha de veta y lo que hará un clic](shots/rotate-grain-hover.webp)

![La sección Tablero tras un clic: el costado izquierdo de 560 de largo, con su veta transversal](shots/rotate-grain-board.webp)

**Studio → Partes → Lista de despiece** (e **Interiores → Lista de despiece**) crea una tabla con cada tablero de las partes colocadas y de los sólidos de Studio que son mobiliario o tienen una veta o tipo de pieza propios: su conjunto (el grupo en el que está), parte, tablero, tipo de pieza, material, largo según la veta, ancho y espesor en milímetros, veta y cuántas unidades. Los tableros iguales van en una sola fila con su recuento, tal como aparecen en la lista de corte de ebanistería. Las medidas se toman en cada tablero tal como se construye, de modo que un panel más grueso o un tablero recortado por un cortador muestra su tamaño real. Expórtela a CSV o XLSX como cualquier tabla.

![La lista de despiece: dos cascos, uno con paneles más gruesos, y sus tableros agrupados](shots/woodworking-part-list.webp)

Para enviar los tableros a un programa CNC, expórtelos como STEP por propiedad: véase [STEP por propiedad](import-export.md#step-by-property).

## Paneles desde un cuerpo director

Es más rápido construir mobiliario alrededor de un volumen que tablero a tablero. Un **cuerpo director** es ese volumen: una referencia alrededor de la cual se construye la parte, nunca un cuerpo de la propia parte. No tiene material, volumen, cantidades, IFC ni lugar en la lista de despiece; se dibuja como un contorno azul (azul también mientras su parte está seleccionada), con un **triángulo en su cara frontal apuntando hacia arriba** para que siempre vea qué lado es el frente (el −Y de la parte) y hacia dónde está arriba. La caja de una parte nueva es su cuerpo director; para convertir cualquier cuerpo en uno, o para volver a hacer sólida la caja, cambie su **Operación** a **Cuerpo director (referencia)** o de vuelta a **Nuevo**.

![Una nueva parte de casco en el Editor de partes: su caja directora en azul, con el triángulo en su frente](shots/studio-panels-driving.webp)

De sus caras salen los **paneles**. Las herramientas de paneles están al final de las herramientas del Editor de partes (y en **Studio → Partes → Paneles**):

| Herramienta | En qué hace clic, y qué define después |
|---|---|
| **Panel desde una cara** | Cualquier cara del cuerpo director. El panel se previsualiza como un contorno discontinuo sobre ella; arrastre o escriba su **espesor**: positivo entra hacia dentro, negativo sobresale fuera de la cara. **Centrado** en la pastilla lo centra sobre la cara. |
| **Panel vertical** | La cara izquierda o derecha del cuerpo director. El plano se desplaza hacia dentro desde ella al arrastrar; escriba el **desplazamiento** (`300`) y pulse Intro: allí queda un divisor. |
| **Panel horizontal** | Su cara inferior o superior: un estante, el desplazamiento hacia arriba o abajo desde ella. |
| **Panel frontal** | Su cara frontal o trasera: una trasera o un frente retranqueado. |

Haga clic a través del contorno azul: Lapin encuentra la cara del cuerpo director bajo el cursor, incluso detrás de paneles ya creados. Los paneles vertical, horizontal y frontal tienen 18 mm de espesor, o el espesor del parámetro **T** (o **Thickness**) de la parte cuando tiene uno.

Un panel **se detiene en los paneles creados antes que él** con los que se encuentra: cree primero los costados, luego el fondo y la tapa van entre ellos, y una trasera entre los cuatro. Esa es la unión de esquina, un encuentro a tope donde el panel anterior pasa de largo.

![Un casco vestido con costados, fondo, tapa, una trasera retranqueada 10 mm y un divisor](shots/studio-panels-carcass.webp)

Modifique un panel con el lápiz de su fila en el explorador:

- **Espesor**, y cómo se **Sitúa**: dentro de la cara, centrado en ella o fuera de ella (una puerta).
- **Desplazamiento**: cuánto entra desde su cara (`10 mm` para una trasera retranqueada; negativo sale hacia fuera).
- **Topa con**: los paneles contra los que hace tope. Para invertir una unión, desmarque aquí el costado y marque este panel en el formulario del costado. Con cualquier ángulo, el extremo apoya sobre la cara del otro panel en todo el espesor, y el panel que pasa de largo cierra la esquina, también en una esquina inclinada o interior (cóncava).
- **A inglete con**: los paneles con los que se encuentra a inglete: ambos se cortan por el plano intermedio entre ellos, con cualquier ángulo y distintos espesores. Al marcarlo se activa el inglete en ambos paneles a la vez (un solo paso de deshacer) y se desactiva su unión a tope.
- **Cantos retranqueados**: izquierdo, derecho, frontal, trasero, inferior, superior, cada uno una longitud o `=fórmula` (un estante `20 mm` retrasado desde el frente).
- **Activo**: desactivado, el panel queda fuera de la parte, sus listas e IFC; **Se crea cuando** admite una fórmula de los parámetros (`HasShelf`), de modo que una misma parte puede ser un armario o una caja de cajón.
- **Veta a lo largo de**: el borde del panel a lo largo del cual corre la veta (su borde izquierdo, derecho, frontal, trasero, inferior o superior). Permanece en ese borde cuando cambian las medidas de la parte, la textura de madera lo sigue y la lista de despiece mide el largo del panel según él. En la columna **Veta** de la lista de despiece, el panel indica *Según su borde inferior* (o el borde que haya elegido). Vacío: la veta tal como se ajusta en cualquier tablero (Girar veta, sección **Tablero**).
- **Material** y nombre. El tipo de pieza se configura como en cualquier tablero.

**Veta del panel** (con las herramientas de paneles) elige el borde de la veta en 3D: pase el cursor sobre un panel de una parte colocada, una flecha ámbar gruesa con borde oscuro recorre el borde más cercano al cursor, dibujada por encima de todo para que se vea sobre cualquier color de panel; haga clic para que la veta corra según él. Cada clic es un único paso de deshacer; **Esc** sale de la herramienta.

![El formulario de un panel: su espesor, desplazamiento, los paneles en los que se detiene y sus bordes retranqueados](shots/studio-panels-form.webp)

Cada número puede ser una fórmula y cada panel vuelve a calcularse desde el cuerpo director, de modo que cambiar **W**, **D** o **H** (o los valores de una copia colocada) mueve con ellos todos los paneles. Si desaparece la cara desde la que se creó un panel (el contorno director perdió un lado), el resto de la parte se sigue construyendo y el panel aparece nombrado bajo los problemas de la parte: elija otra cara para él o elimínelo. Un cuerpo director con paneles creados a partir de él no puede eliminarse; desactívelo o elimine primero sus paneles. Los paneles son tableros reales: tienen material, IFC, cantidades, veta y figuran en la lista de despiece.

## Restringir parte: los bocetos propios de una parte


Una parte cuyos cuerpos están escritos como esquinas (`[W, D]`, `[W - L, L]`…) puede convertirse en una con **bocetos propios**. En el explorador, pulse **Restringir pieza** bajo Cuerpos. El contorno de cada cuerpo pasa a ser un boceto en su plano, con cada esquina sujeta por cotas horizontales y verticales que llevan las mismas fórmulas, de modo que la parte conserva exactamente la forma y el volumen que tenía. El explorador pasa a listar esos bocetos, indicando cuánta libertad tiene cada uno, y el botón desaparece. Es un único paso de deshacer.

![El explorador tras Restringir parte: los bocetos de la parte, cada uno totalmente restringido](shots/studio-part-constrained.webp)


## Editar el boceto de una parte

El boceto de una parte se abre en el **mismo lienzo de boceto que cualquier otro boceto en Lapin**:

- la cámara 3D gira para mirar de frente al plano del boceto, y vuelve atrás al salir;
- el resto de la parte permanece atenuado y el boceto se dibuja sobre su plano: sus formas coloreadas según cuánta libertad conservan (azul libre, oscuro totalmente sujeto, rojo en conflicto), sus glifos de restricción y sus cotas;
- la barra inferior nombra el boceto, indica cuántos **grados de libertad** conserva y reúne las herramientas de Dibujo, las herramientas de restricción, **Terminar boceto** y **Cancelar**;
- el boceto pertenece a la **parte**, así que todos sus objetos lo siguen al terminar. Se muestra con los valores **predeterminados** de la parte: cuando este objeto tiene valores propios, una nota indica *Editando la parte: los valores mostrados son sus valores predeterminados*.

![El boceto de una parte en el lienzo de boceto: la cámara perpendicular a su plano, las formas, los glifos y la barra](shots/studio-part-sketch.webp)

- **Dibujar y editar** con los comandos de Dibujo: **Línea**, **Polilínea**, **Spline**, **Rectángulo**, **Círculo**, **Arco**, **Elipse**, **Desfase**, **Recortar**, **Alargar**, **Empalme**, **Chaflán**, **Borrar**, además de Mover, Copiar, Girar y Simetría. Un punto colocado sobre otro existente queda **coincidente** con él (mantenga pulsado Ctrl para colocarlo libre). El boceto de una parte acepta líneas, polilíneas, splines, círculos, arcos y elipses: un sombreado, un texto o una línea de construcción se rechazan al terminar.
- **Restricciones**: las mismas herramientas que en el boceto de una planta. Haga doble clic en una cota para cambiar su valor, o escriba `=` y una fórmula de los parámetros (`=W - 2*L`), o `Nombre = valor` para crear un parámetro. Véase [Restricciones de boceto](sketch-constraints.md).
- **Abrir en 2D** muestra el mismo boceto plano; **Volver a 3D** regresa.

![Una línea dibujada con Línea de Dibujo en el boceto de la parte](shots/studio-part-sketch-line.webp)

**Terminar boceto** (o **Esc** sin ningún comando activo) escribe el boceto en la parte en **un solo paso de deshacer**: todos los objetos de la parte lo siguen, y las formas que ya estaban allí conservan su identidad. Si el boceto no puede guardarse (no se resuelve, o un cuerpo pierde su contorno), Lapin explica por qué y el boceto sigue abierto. **Cancelar** descarta lo dibujado.

## Elementos que contiene una parte

Una parte puede contener **elementos nativos**: muros, losas, mobiliario, equipos MEP y cualquier otro elemento que se apoye en una planta. Cree un banco, meta dentro de la parte el muro que hay detrás y cada objeto de la parte tendrá su propio muro.

1. Coloque un objeto de la parte y dibuje o coloque los elementos junto a él, en la misma planta.
2. Seleccione la parte colocada junto con los elementos y elija **Studio → Añadir a parte**. Si no hay seleccionada una parte colocada y otros elementos, un aviso indica qué seleccionar.
3. Ahora los elementos pertenecen a la parte: cada otro objeto de la parte recibe su propia copia, colocada igual que la parte.

![Un banco con un muro detrás, el segundo objeto girado y más ancho](shots/part-members-3d.webp)

**Edición.** Abra el Editor de partes (**Tab**) y los elementos pueden seleccionarse y editarse allí, con cualquier comando: cambie el espesor del muro, muévalo, asígnele un tipo. El cambio se guarda de vuelta en la parte y llega a todas las partes colocadas. Fuera del editor, un clic en un elemento de una parte selecciona la parte; sus Propiedades indican qué parte lo contiene, con **Editor de piezas**.

**Elementos en el explorador.** El explorador tiene una sección **Elementos** que lista cada elemento con su clase. **Seleccionar** lo elige y **Soltar** lo libera: queda en este objeto como elemento normal y desaparece de los demás objetos.

**Conducciones.** Un atributo de un elemento puede seguir una fórmula de los parámetros de la parte: elija el atributo (`length` o `height` de un muro, por ejemplo), escriba la fórmula (`W`, `H / 2`) y pulse **Fijar**; el botón de papelera lo detiene. Con `length = W` el muro mide lo mismo que el ancho del banco, en cada objeto, sea cual sea su ancho. Un valor conducido sigue su fórmula.

![El explorador: el muro bajo Elementos, con su longitud conducida por W](shots/part-members-tree.webp)

**Qué se mueve con la parte.** Mover, girar, reflejar en simetría, copiar y eliminar un objeto de la parte lleva consigo sus elementos. Una parte formada solo por elementos no necesita ningún cuerpo propio.

**En IFC.** Los elementos se escriben con sus propias clases (un IfcWall sigue siendo un IfcWall). Cada uno forma parte de la parte colocada mediante una relación de agregación (`IfcRelAggregates`), y una parte compuesta solo por elementos se escribe como un `IfcElementAssembly`. Las cantidades se cuentan una sola vez, sobre los elementos, no de nuevo sobre la parte.

**Límites.** Las uniones con muros exteriores a la parte no se conservan cuando la parte se reconstruye. No se pueden añadir elementos procedentes de un archivo, un sólido de Studio, un hueco de un muro (elija su muro, que lo trae consigo) ni otra parte colocada.

## Guardar como pieza y Descomponer pieza

No tiene que empezar en el Editor de partes. Modele en su sitio, con sólidos, bocetos y elementos, y después **guarde lo que ha hecho como una parte**: una escuadra dibujada como una placa, un montante y un agujero se convierte en una sola parte colocada que puede volver a colocar, cambiar mediante sus parámetros e incluir en tablas.

1. Seleccione lo que forma la parte: sólidos de Studio (con las booleanas vivas que los cortan), trazados cerrados y elementos nativos.
2. Pulse **Studio → Partes → Guardar como pieza**, elija **Guardar como pieza…** en el menú de clic derecho, o escriba **SAVEPART** (el **Bloque** de Rhino).
3. Lapin pide el **origen** de la parte: haga clic en un punto, o pulse <kbd>Enter</kbd> para la esquina más baja de la selección, a la cota de su planta. Los ejes de la parte son los del modelo.
4. El cuadro de diálogo **Guardar como pieza** pide el **nombre** y la **clase IFC** (la del primer sólido), y enumera todo lo seleccionado con lo que será. **Conservar los originales** los deja donde están y coloca la parte encima. Pulse **Guardar como pieza**.

![El cuadro Guardar como pieza: el nombre Escuadra, su clase, y una placa, un montante, un corte y un agujero enumerados con lo que será cada uno](shots/save-as-part-dialog.webp)

Una parte colocada queda donde estaba la selección, y queda seleccionada. Todo el paso es **un único paso de deshacer**.

![La escuadra como parte colocada: un solo objeto en el modelo, seleccionado](shots/save-as-part-3d.webp)

**Qué se convierte en qué.**

- Un **sólido de Studio** se convierte en un **cuerpo** de la parte. Una extrusión o una revolución conserva su receta: su boceto se copia en la parte con sus restricciones, con su profundidad o ángulo y sus pasos (empalmes, vaciados); una caja y un cilindro pasan a ser el boceto extruido que son. Lapin conserva una receta solo cuando la parte resulta con el volumen del sólido, con una tolerancia de 1 mm³. Una **booleana viva** se convierte en el **Unir**, **Cortar** o **Intersecar** de la parte sobre el cuerpo en el que actuaba.
- Un **trazado cerrado** con el papel **Hueco** se convierte en un cuerpo que corta. Cualquier otro trazado cerrado se convierte en un cuerpo empujado 0,5 m.
- Un **elemento nativo** (un muro, un forjado, mobiliario) se convierte en un **miembro** de la parte, como con Añadir a parte; una puerta o ventana viene con su muro. Las cotas y los textos se dejan fuera.
- Cualquier otro sólido (una malla, un SubD, un barrido, una solevación, una esfera, un sólido dibujado en un plano inclinado) se conserva como un **cuerpo fijo** de sus triángulos: conserva su forma, pero ningún parámetro lo gobierna. Lapin los nombra al terminar.

**GlobalId.** La parte colocada toma **el GlobalId del primer sólido** (el sólido que los demás cortan o unen), de modo que sigue siendo el mismo objeto para las tablas e IFC. Los miembros conservan los suyos. Los demás sólidos desaparecen, como las formas fusionadas con Añadir. Con **Conservar los originales** la parte recibe uno nuevo.

**Rechazos, con el nombre del elemento.** Una parte colocada (ábrala mejor en el Editor de partes), un elemento en otra planta distinta de la del resto, una booleana con algo no seleccionado, un trazado abierto, una puerta sin su muro: Lapin dice cuál y no cambia nada.

**Crear parte desde boceto** y **Añadir a la pieza** se mantienen, por costumbre y para los scripts: en la cinta están bajo la flecha de **Guardar como pieza**, y **Crear parte desde boceto** sigue en la pestaña Dibujo.

### Descomponer pieza

**Studio → Partes → Descomponer pieza** (o **EXPLODEPART**, el **ExplodeBlock** de Rhino, o <kbd>EXPLODE</kbd> con solo partes colocadas seleccionadas) devuelve la parte como cosas simples: sus cuerpos pasan a ser **sólidos de Studio** con sus bocetos en planos de referencia donde la parte los tenía, y sus miembros pasan a ser elementos ordinarios. La parte en sí sigue en el proyecto (**Studio → Partes…**), lista para colocarla de nuevo. Es **un único paso de deshacer**.

![La parte descompuesta: la placa, el montante, el corte y el agujero vuelven a ser sólidos, cada uno seleccionado](shots/save-as-part-exploded.webp)

## Modelado escultórico y salida CNC

El **Editor de piezas** incluye un grupo de herramientas **Escultórico y CNC** para partes ornamentales y listas para CNC:

- **Trenzado**: genera cuerdas retorcidas de varios cabos, trenzas planas o tejidos tubulares de cesta a lo largo de cualquier curva 3D o boceto, con paso, amplitud, perfil y sentido (S/Z) regidos por fórmulas.
- **Tallado**: barre un perfil de fresa en V, de punta esférica, plana o de gubia con profundidad variable (rampa suave de entrada y salida) para tallar acanaladuras y ornamentos, además de alivios de esquina opcionales 2.5D tipo dogbone/T-bone CNC en bocetos extruidos.
- **Bajorrelieve**: convierte cualquier mapa de alturas PNG (de 8 o 16 bits) en un bajorrelieve plano o cilíndrico estanco, con desvanecimiento de borde y suavizado. Cuando hay instalada una extensión de mapa de profundidad (`@lapin/sdk` `addDepthProvider`), un botón **Generar mapa de profundidad** convierte una fotografía en un mapa de alturas de forma local.
- **Deformar** (`Bend`, `Twist`, `Taper`) y **Flujo** (`Flow along curve`): deforman o adaptan cualquier cuerpo escultórico a lo largo de una curva conservando la estanqueidad.
- **Calco**: traza contornos cerrados a partir de un PNG de referencia directamente en un boceto editable de la parte.
- **CNC**: comprueba los socavones verticales (`-Z`) de 3 ejes, las esquinas interiores cerradas, los muros delgados y el desperdicio de material; exporta **STL** binario, **3MF** (milímetros, Z hacia arriba, origen G54) y **mapas de alturas PNG de 16 bits**; divide las partes demasiado grandes en **teselas del tamaño de la mesa con agujeros de pasador de alineación**; o **corta** un sólido en capas de lámina 2.5D como un **DXF** anidado.

## Adónde ir después

La página Studio explica cómo modelar sólidos, y la página Familias cómo funcionan el gestor de Partes, la colocación y Crear parte desde boceto. Los bocetos de una parte se sujetan mediante **restricciones** y cotas: véase [Restricciones de boceto](sketch-constraints.md).
