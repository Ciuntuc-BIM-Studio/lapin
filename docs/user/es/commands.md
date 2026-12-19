---
title: Comandos y palabras de la línea de comandos
order: 81
summary: Un único conjunto de comandos de dibujo y modelado, escritos con los nombres de AutoCAD o de Rhino, iniciados desde Dibujo o desde Studio, iguales en cualquier vista.
---

## Un único conjunto de comandos

Dibujar en Lapin es un único conjunto de comandos, tanto si dibuja una planta como si boceta sobre una cara en 3D o define una pieza. **Dibujo** y **Studio** inician los mismos comandos: la **Línea** de la ficha Dibujo, la **Línea** de la ficha Studio, <kbd>L</kbd>, **LINE** y el **Line** de Rhino son la misma herramienta. Dibuje con los botones o escriba una palabra en la línea de comandos y pulse <kbd>Enter</kbd>.

Los nombres de Rhino son **alias** junto a los de AutoCAD: nunca sustituyen una palabra que usted ya escribe. <kbd>L</kbd> sigue siendo Línea y <kbd>A</kbd> sigue siendo Arco, y las palabras que haya asignado a sus propios comandos (**Archivo → Preferencias → Métodos abreviados**) se conservan. La tabla siguiente lista cada comando con sus palabras; escriba cualquiera de ellas, en mayúsculas o minúsculas.

<!-- commands -->

**Empujar/tirar** responde a la palabra **PushPull** (y es <kbd>PU</kbd> en la ficha Studio). **Booleanas** actúa sobre la selección: con sólidos de Studio seleccionados, **BooleanUnion**, **BooleanDifference** y **BooleanIntersection** (o **UNION**, **SUBTRACT**, **INTERSECT**) crean la booleana viva de Studio, con el primer sólido como objetivo; con formas dibujadas seleccionadas, en una vista, suman, restan e intersecan las formas.

## Ayuda en la línea de comandos

Escriba **HELP** y pulse <kbd>Enter</kbd>: le preguntará qué comando desea consultar; escriba su palabra (cualquiera de sus palabras, también las de Rhino, como `Sweep1`) y pulse <kbd>Enter</kbd>. A continuación escribe las palabras del comando, dónde funciona y qué solicita, paso a paso. <kbd>Enter</kbd> sin palabra lista todos los comandos con sus palabras. `?loft` lo hace de una sola vez. Las palabras coinciden con las que sugiere la línea de comandos mientras escribe: la sugerencia de un comando muestra sus otras palabras y la tecla de su botón.

![HELP Sweep1 en el historial de mensajes: las palabras del comando, dónde funciona y qué pide](shots/commands-help.webp)

## La ficha Studio y la ficha Dibujo

El grupo **Boceto** (*Draw*) de la ficha **Studio** inicia los comandos anteriores:

- **Línea**, **Rectángulo**, **Círculo**, **Desfase** y **Polilínea**, el **Arco por 3 puntos**, y **Recortar**, **Alargar** y **Empalme** bajo **Ediciones de boceto**, en la vista que tiene delante: en una planta, una sección o un alzado son los comandos de la ficha Dibujo, dibujando en esa vista; sobre un plano de trabajo en 3D dibujan en él.
- **Entrada directa**, un botón junto a ellos, conmuta entre dibujarlos al modo de SketchUp y como comandos CAD ([más abajo](#entrada-directa)). Activada en la vista 3D, los botones Línea, Rectángulo, Círculo y Desfase dibujan directamente sobre la cara bajo el cursor, como en SketchUp ([Bocetar en 3D](studio.md#sketching-in-3d)).
- Sus teclas, <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KA</kbd> y <kbd>KO</kbd>, siguen como estaban.

## Entrada directa

**Entrada directa** es un conmutador sobre los mismos comandos, no otras herramientas: **Studio → Boceto → Entrada directa**, y un botón en la etiqueta del plano de trabajo y en la etiqueta de cualquier herramienta que dibuja en 3D. Se guarda en este ordenador: activada para la vista 3D y desactivada para las vistas 2D hasta que la cambie (el conmutador que ve delante corresponde a la vista en la que está).

- **Activada, en la vista 3D**, Línea, Rectángulo, Círculo y Desfase (desde cualquiera de las dos fichas, escritos como `L`, `REC`, `C`, `O` o `LINE`, o mediante <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KO</kbd>) dibujan al modo de SketchUp: el cursor infiere extremos, puntos medios, aristas y los ejes rojo, verde y azul que yacen en el plano (las flechas bloquean uno), y los valores se escriben sin hacer clic en ninguna casilla. Una forma cerrada muestra al instante la flecha de empujar/tirar. Sobre una cara plana, la cara es el plano; con un plano nombrado como plano de trabajo (**CPLANE**, **Elegir una cara**, un plano de referencia seleccionado), dibujan en él. Desfase actúa sobre una cara, así que en un plano nombrado funciona como el comando propio OFFSET. Mientras haya un boceto abierto (Boceto en cara, el boceto de una pieza o de un contorno), siguen siendo los comandos CAD, que conservan sus restricciones.
- **Desactivada**, son únicamente los comandos CAD: los forzados, orto y rastreo de una planta sobre el plano de trabajo, y los valores escritos propios de la línea de comandos. Solo funciona uno de los dos modos de referencia a la vez.
- **Los valores escritos** admiten dos formatos, y Entrada directa decide cuál interpreta lo que escribe en una esquina o longitud:

| Usted escribe | Entrada directa desactivada (línea de comandos) | Entrada directa activada |
|---|---|---|
| `1200,600` tras la primera esquina de un rectángulo | la esquina opuesta en x 1200, y 600 | un rectángulo de 1200 de ancho por 600 de alto, hacia el cursor |
| `@1200,600` | la medida desde la primera esquina | lo mismo |
| `1200<30` tras el primer punto de una línea | un punto a 1200 y 30° desde el origen | el punto siguiente, a 1200 según 30° desde el último |
| `r300` para un círculo | no se interpreta | un radio de 300 |
| `1200` | una distancia hacia el cursor | lo mismo |

`@` y `#` significan siempre lo mismo que en la línea de comandos, diga lo que diga el conmutador.

![Entrada directa activada: RECTANGLE con su primera esquina colocada y su medida escrita como 3 m, 2 m; la etiqueta muestra el conmutador pulsado](shots/commands-direct-input.webp)

## Planos de trabajo en 3D

En la vista 3D un comando dibuja sobre un **plano de trabajo**, y una etiqueta arriba indica cuál es: *Work plane: Ground floor · Auto*.

- **Auto**, como el plano de construcción automático de Rhino y las caras de SketchUp: sin ningún plano nombrado, el primer punto de un comando elige el plano. Sobre una cara plana del modelo la etiqueta ya nombra el plano de esa cara (*Wall 1, south face*); haga clic y la línea, el rectángulo o el círculo se dibujan sobre esa cara. En el espacio vacío es el nivel de la planta activa. El plano elegido se mantiene para ese comando y los siguientes; <kbd>Esc</kbd> sin ningún comando activo vuelve a automático. Mantenga pulsado <kbd>Shift</kbd> en el primer clic para conservar el plano usado antes.
- El plano de una cara se crea una sola vez. Volver a elegir la misma cara (con el plano automático, **Elegir una cara** en la etiqueta, **Plano en cara** o **Boceto en cara** de Studio) encuentra el plano que ya está allí en lugar de crear otro.
- **CPLANE** (la palabra de Rhino, o **WP**) nombra el plano mediante sus palabras clave: **Face** (haga clic en una cara plana), **3Point** (el origen, un punto en el eje x, un punto en el plano), **View** (perpendicular a la cámara en 3D; en una planta, una sección o un alzado, el plano propio de la vista), **Elevation** (el plano en que se dibuja un alzado: Norte, Sur, Este u Oeste), **Offset** (paralelo al plano en el que dibuja ahora, a una distancia), **Mundo** (**Top**: el nivel de la planta; **Front** y **Right**: pasando por el origen), **Con nombre** (un plano de referencia del proyecto, por su nombre o por su número en la lista), **Previous** y **Auto** (<kbd>Enter</kbd>). Un plano nombrado permanece activo hasta pulsar **×** en la etiqueta. **Mirar al plano** orienta la vista perpendicular a él, **Abrir en 2D** lo abre como vista. En una planta o una sección, CPLANE abre el plano que crea. **UCS** conserva su significado en plantas.
- Studio → **Planos de trabajo** incluye **Plano de trabajo (CPLANE)** junto a las demás formas de crear un plano.

![El plano de trabajo automático: el primer punto sobre la cara del muro tomó su plano, y la etiqueta lo nombra](shots/commands-work-plane.webp)

### Purgar planos no usados

Antes de esta versión, elegir una cara creaba un plano nuevo en cada clic. **Gestionar → Purgar planos no usados** (también en Studio → **Planos de trabajo**) lista los planos de referencia en los que no hay nada dibujado, hospedado ni bloqueado, y que no aparecen en ninguna lámina. Marque los que desea quitar y pulse **Quitar los marcados**: un paso de deshacer los recupera. Lapin nunca lo hace por su cuenta.

![Purgar planos no usados: los planos que nada utiliza, marcados](shots/commands-purge-planes.webp)

## Hospedado o libre

Lo dibujado sobre un plano de referencia se mueve con él: mueva o gire el plano (sus Propiedades, el gizmo) y sus líneas y los sólidos de Studio bocetados en él lo acompañan. Un plano creado sobre la cara de un elemento (mediante el plano de trabajo automático, **CPLANE Face**, **Elegir una cara** o **Boceto en cara**) queda **hospedado** en esa cara: mueva o gire el muro, o hágale más grueso, y el plano sigue a su cara, junto con todo lo que contiene, en el mismo paso de deshacer. Si la cara desaparece (por borrarse el muro), el plano se queda donde estaba y los sólidos sobre él lo indican.

Propiedades lo muestra en una fila, para una forma dibujada, un sólido, un plano y un elemento vinculado a un eje o un plano: **Alojado en** *Brick wall 285, south face* (el plano sobre el que está dibujado), con dos botones.

- **Soltar** (el comando **DISSOCIATE**, o **LetGo**): permanece exactamente donde está y deja de seguirlo. Las formas y sólidos pasan a un plano libre propio (no listado entre los planos de referencia); un sólido se lleva todo su boceto consigo, incluidos sus huecos. Un plano soltado deja de seguir a su cara; un elemento queda desvinculado.
- **Alojar en…** (el comando **REHOST**, o **HostOn**): haga clic en una cara plana en la vista 3D, o escriba el nombre o número de un plano de referencia. Lo que yace sobre ese plano (dentro de 1 mm y con menos de 0,1° de giro) queda hospedado en él y lo sigue a partir de entonces. Si está más lejos, Lapin indica a qué distancia queda y lo deja tal cual; escriba primero **P** (**Project**) en el aviso y se proyectará sobre el plano según su normal.

Cada operación es un único paso de deshacer, y las formas y sólidos conservan su identidad (sus GlobalId). Los proyectos guardados antes de esta versión conservan sus planos tal como estaban: un plano de cara creado entonces permanece libre hasta que usted lo hospede.

![Hospedado o libre: el boceto sobre la cara del muro, con Propiedades mostrando Hospedado en junto a Soltar y Hospedar en…](shots/commands-hosted.webp)

## Comandos 3D en cualquier lugar

**EXTRUDE**, **REVOLVE**, **SWEEP** y **LOFT** (y las palabras de Rhino **ExtrudeCrv**, **Revolve**, **Sweep1**, **Loft**) piden lo mismo dondequiera que los ejecute. El lugar donde se encuentre decide qué crean: en el modelo un sólido de Studio, y en el editor de piezas un cuerpo de la pieza, con **NEW**, **J** (Unir), **CUT** e **INT** (Intersecar) como palabras clave ([El editor de piezas](studio-parts.md#el-editor-de-partes)). Las booleanas actúan igual: sólidos de Studio en el modelo, cuerpos de la pieza en el editor de piezas. **SWEEP** también recorre las aristas de otro elemento en las que haga clic en 3D, siguiéndolo cuando cambia ([Crear un sólido](studio.md#making-a-solid)).

## Guardar como pieza y volver atrás

**SAVEPART** (el **Bloque** de Rhino) convierte la selección, hecha en su sitio, en una única parte colocada; **EXPLODEPART** (**ExplodeBlock**) la devuelve como sólidos y elementos simples. **EXPLODE** con solo partes colocadas seleccionadas hace lo mismo. Ambos se describen en [Guardar como pieza y Descomponer pieza](studio-parts.md#guardar-como-pieza-y-descomponer-pieza).
