---
title: Gráficos de materiales
order: 91
summary: Defina cómo se sombrea, rellena y perfila cada material en cortes, plantas y alzados, a tamaño real y por escala; elija, edite y comparta normas de materiales; conjuntos de gráficos por estilo de vista; patrones de sombreado dibujados por usted.
---

Un plano es tan bueno como el aspecto de sus materiales. Cada material indica cómo se dibuja, y una **norma de materiales** lo indica para todos los materiales que no dicen nada: el rayado del ladrillo, el punteado del hormigón, los bucles del aislamiento. Puede configurarlo todo a mano, elegir una norma o hacer ambas cosas.

## Los tres tipos de vista

Cada material tiene sus gráficos tres veces, en **Gestionar → Materiales → Gráficos 2D**:

- **Corte (sección)**: lo que muestran una sección y las capas cortadas de un muro o una losa en cualquier sitio.
- **Corte (planta)**: lo mismo en una planta. Parte de los de sección y solo cambia los campos que usted defina.
- **Alzado**: las caras que un alzado o una sección ven más allá del corte.

![Los gráficos de un material: los tres tipos de vista, la vista previa y el sombreado](shots/material-graphics-hatch.webp)

Lo que deje sin definir proviene de la norma del material y, si no, de su nombre, como antes. Un campo que usted fija muestra su etiqueta en negrita y una flecha para devolverlo al valor predeterminado; el valor predeterminado aparece como texto gris en el campo.

![Un tipo de muro cortado en una sección: ladrillo sombreado a 0,35 mm, con un segundo patrón debajo](shots/material-graphics-section.webp)

## Sombreado

- **Patrón**, **Escala** y **Ángulo**. **Alinear**: *Con el elemento* (en una planta el sombreado gira con cada muro: un muro a 30° tiene sus líneas de 45° a 75°, sus hiladas van a lo largo de él y los sombreados de las capas continúan de una capa a la siguiente), *Fijo a la vista* (el sombreado mantiene su ángulo en la lámina sea cual sea el del muro, y continúa de un elemento al siguiente) o *Cada capa* (empieza en cada banda, a lo largo de su borde más largo). Con *Cada capa*, **Empezar en** elige dónde empieza a lo ancho de la capa: el **Borde más largo** de la banda (como antes), la **Cara exterior** (el lado hacia la primera capa del elemento: el exterior de un muro, la cara superior de una losa o una cubierta) o la **Cara interior**. El patrón se extiende entonces desde esa cara hacia el interior de la capa, de modo que un patrón de bloques a tamaño real cuya hilada tenga la misma altura que el espesor de la capa la llena exactamente, una hilada por capa, tanto en plantas como en secciones. Una capa sin otra capa al lado en la vista (un muro de una sola capa) empieza en su borde más largo. El **Ángulo** lo gira adicionalmente. Un proyecto creado desde noviembre de 2026 alinea con el elemento salvo que un material diga lo contrario; un proyecto guardado antes conserva sus sombreados fijos a la vista, tal como los dibujaba, hasta que fije un material en *Con el elemento*. Las losas, los pilares y todo lo que aparece en una sección no tienen eje en la vista y dibujan *Con el elemento* como *Fijo a la vista*; el sombreado de un muro curvo sigue su cuerda.
- **Aislamiento** (el patrón BATT) es el símbolo de manta de lana mineral: una cadena de gotas, una con su cabeza redondeada contra una cara de la capa y la siguiente contra la otra cara. Las cabezas en cada cara se tocan entre sí, y los dos lados rectos de cada gota cruzan la capa hasta una punta aguda donde se juntan las dos cabezas de la otra cara, de modo que los lados forman un zigzag de pares paralelos. Las cabezas miden 0,4 del ancho de la capa, y el ancho del bucle se ajusta para que un número entero de bucles llene la capa de extremo a extremo, sin medio bucle en ninguno de los extremos. Solo se dibujan bucles enteros. Donde se encuentran en una esquina las capas del mismo aislamiento y espesor de dos muros (a inglete o a tope, desde un quiebro suave hasta una esquina aguda de 45°), la manta gira alrededor como una sola: la cadena de cada muro llega hasta la esquina interior, y los bucles giran en torno a ella, con sus puntas alrededor de la esquina interior y sus cabezas contra las caras exteriores, y los lados de cada bucle paralelos a los de sus vecinos. En ángulo recto, es un bucle en la diagonal cuya cabeza llena la esquina exterior. Donde una capa queda cortada por un hueco, termina libremente, se encuentra con otro muro en T o se encuentra con una capa de otro espesor o una esquina más aguda, su cadena termina en un bucle entero lo más cerca del extremo que quepa. En planta discurre a lo largo del propio eje de cada muro, a cualquier ángulo y alrededor de un muro curvo (las cabezas siguen el arco), entre las caras de la capa sean cuales sean los cortes de sus extremos. La primera cabeza se apoya contra la cara izquierda de la capa, vista desde el inicio del muro (en una banda aislada, su cara superior, o su cara izquierda cuando sube por la página); un **ángulo** de sombreado de 180 la pasa a la otra cara (en una esquina el giro decide contra qué cara apoyan las cabezas), y la **escala** del sombreado hace los bucles más anchos (hasta 1,15) o más estrechos (hasta 0,5). En IFC se escribe como el rayado lineal más próximo, llamado BATT, que Lapin vuelve a leer.
- **Otros patrones de aislamiento** pueden elegirse en la lista de sombreados (ninguno se asigna por el nombre del material; la lana mineral sigue siendo BATT, y EPS, XPS y PIR siguen siendo RIGID): FOAMBOARD (una retícula de círculos), REFLECTIVE (filas de zigzags), BLANKET (una celosía cerrada de rombos), FIBERGLASS (filas de escamas), BLOWNIN (un panal), RIGIDFOAM (cuadrados redondeados con pequeños rombos en sus esquinas), ACOUSTIC (filas entrelazadas de óvalos puntiagudos), RIGIDFIBER (bandas de líneas que se cruzan con ángulos tendidos) y COTTONFIBER (una celosía de lentes alargadas). Su escala define su tamaño, como en cualquier sombreado. Los círculos de FOAMBOARD y los cuadrados y rombos de RIGIDFOAM se dibujan enteros o no se dibujan donde termina una capa, nunca cortados por la mitad.
- **Color**: automático es el color de la categoría.
- **Grosor, mm**: el ancho de las líneas del sombreado sobre el papel, de la serie ISO (0,13, 0,18, 0,25, 0,35, 0,5, 0,7, 1,0) o cualquier valor de 0,05 a 5. Prevalece sobre **Pluma**.
- **Tipo de línea**: continua, discontinua, punteada o una propia; **predeterminado** vuelve a quitar el tipo de línea propio del material.
- **Opacidad** y **Tramado medio**: el sombreado en un tono más claro, como fondo.

![Cada capa, iniciada en la cara exterior](shots/material-graphics-layer-face.webp)

![Un muro de bloques en una sección: una hilada de bloques a lo ancho de la capa, desde su cara exterior](shots/material-graphics-layer-face-section.webp)

![El fondo: relleno y un segundo patrón](shots/material-graphics-background.webp)

## Fondo, contorno y separadores

- **Relleno**: *ninguno*, el *color del material* o un color propio, con su **opacidad**. Un relleno sin sombreado es un tono liso.
- **Segundo patrón**: un sombreado debajo del primero, con su propia escala, ángulo, color y grosor, como los patrones de fondo y primer plano de Revit.
- **Contorno de corte** y **Líneas separadoras**: el color, el grosor y el tipo de línea del contorno alrededor de un elemento cortado, y de la línea entre dos capas. Donde se encuentran dos materiales y ambos fijan un grosor, gana el más grueso.

![El contorno de corte y las líneas separadoras](shots/material-graphics-lines.webp)

La **vista previa** de la parte superior dibuja el material entre dos vecinos lisos (**Franja**) o como una banda entre capas (**Banda**), a la escala que elija, con el mismo código que una vista.

![La vista previa, a 1:50](shots/material-graphics-preview.webp)

## Varios materiales, y copiar

Marque las casillas junto a varios materiales y **Los cambios van a todos** ellos, en un solo paso de deshacer. **Copiar gráficos de…** aplica los gráficos propios de otro material (sección, planta y alzado) al material o a los marcados.

![Dos materiales marcados: un cambio se aplica a ambos](shots/material-multi.webp)

![Copiar gráficos de otro material](shots/material-copy-graphics.webp)

El mismo editor se abre junto a la muestra de sombreado de una capa en **Tipos de muro** y **Tipos de losa**, para que pueda cambiar un material allí mismo donde lo elige.

![El editor de gráficos junto a la muestra de una capa](shots/layer-swatch-graphics.webp)

## Patrones a tamaño real y de dibujo

Un patrón está en milímetros de **papel** (*Dibujo*: la misma separación a cualquier escala, como en el corte de una sección) o en milímetros **reales** (*Tamaño real*: una hilada de ladrillo mide 63 mm de alto a 1:20, 1:50 y 1:100, así que se vuelve más fina al reducirse la escala). **Unidades** en los gráficos del material lo elige; *las propias del patrón* sigue al patrón. En tamaño real, **Escala** 1 es el tamaño real del objeto, 2 el doble de grande.

Así, un sombreado que deba mantener su proporción con el dibujo al cambiar la escala de la vista (fijado a 1:50, el mismo patrón sobre el objeto a 1:100 y 1:10) es de **Tamaño real**; uno de **Dibujo** mantiene en cambio su aspecto sobre el papel, la misma separación en milímetros a cualquier escala. Un sombreado que dibuja usted mismo (**Dibujo → Sombreado**) tiene las mismas **Unidades** en sus propiedades: elegir otra mantiene su aspecto tal como se ve a la escala de su vista (escala 1 en unidades de dibujo a 1:50 pasa a ser 50 en tamaño real), y a partir de ese momento sigue la escala como haya elegido.

Lapin incluye patrones a tamaño real: ladrillo cara vista en tres formatos (240 × 63, 240 × 71 y 215 × 65), bloques, baldosas de 300 y 600 mm, tablas, piedra, tejas y cubierta metálica de junta alzada. Las fachadas y acabados de suelo de un proyecto nuevo los toman por el nombre de los materiales; un proyecto creado antes conserva los sombreados de dibujo que tenía.

**Separación mín. de sombreado** (**Ajustes de vista**, **Gestionar → Estilos de vista**) evita que un sombreado a tamaño real se convierta en una mancha de tinta: las líneas más juntas que esta medida en el papel (0,7 mm por defecto) no se dibujan, y el área se muestra como un contorno con un relleno liso. 0 dibuja todas las líneas.

### Origen del sombreado

Un patrón a tamaño real empieza sus hiladas en la base del elemento, de modo que los ladrillos de un muro continúan en el siguiente. Para empezarlos en otro lugar, seleccione el elemento: **Origen de la trama** en el panel de propiedades (su pestaña **2D / Vista**) admite dos longitudes, a lo largo del elemento y hacia arriba desde su base, y **automático** es la base.

![La fila Origen del sombreado en el panel de propiedades](shots/hatch-origin-panel.webp)

En una planta, un alzado o una sección, un elemento seleccionado muestra también un **pinzamiento de origen del sombreado**: arrástrelo hasta donde deba empezar una hilada.

El origen mueve también el sombreado de corte en una planta: a lo largo del eje de un muro cuando su sombreado va con el elemento, y, cuando el sombreado es *Fijo a la vista*, desde el punto que muestra el pinzamiento (a lo largo del eje y a su izquierda para un muro o una viga, a la derecha y arriba desde la esquina inferior izquierda para un pilar o una losa), de modo que un patrón personalizado se alinea con el elemento en lugar de hacerlo con el origen del dibujo. En una sección, y para una losa o un pilar en una planta, ocurre lo mismo para un sombreado *Con el elemento*, que allí se coloca según la vista: todas las capas del elemento se mueven con el origen, incluidos sus propios patrones. Un sombreado en *Cada capa* se mueve a lo largo de la capa desde el origen y permanece en su propio borde o cara a través de ella. Sin un origen, el sombreado se dibuja como antes.

Una habitación también tiene uno, para el sombreado de su acabado de suelo en planta: a la derecha y arriba desde la esquina inferior izquierda de su contorno, con **En la esquina** para empezar las baldosas en su esquina (consulte [Habitaciones](rooms.md#room-finishes)).

![El pinzamiento de origen del sombreado en un muro seleccionado](shots/hatch-origin-grip.webp)

## Por escala

Un plano a 1:200 no debe verse como uno a 1:20. **Por escala**, en la parte inferior de los gráficos, contiene escalones; cada uno es un rango (*desde 1:*, *hasta 1:*) y los campos que cambia. El primer escalón que cubre la escala de la vista prevalece y cambia solo los campos que fija. **Simplificar a escalas pequeñas** añade dos escalones (relleno gris liso desde 1:100, sólido desde 1:200) para editarlos. El ojo en un escalón muestra la vista previa a su escala. Para diferenciar las líneas del núcleo y del revestimiento de un mismo tipo de muro, sean cuales sean sus materiales, una capa del tipo tiene sus propias **Plumas por escala** en [Tipos de muro](walls.md#wall-types).

![Escalones por escala](shots/material-graphics-steps.webp)

### Corte a escala pequeña

Para toda una vista, **Corte a escala pequeña** en **Ajustes de vista** (y cada estilo en **Estilos de vista**) elige cómo se dibujan los elementos cortados a partir de una escala (**desde 1:**, 1:200 por defecto):

- **Como el material**: no cambia nada.
- **Sólido**: cada elemento es una única área de un solo color.
- **Solo contorno**: sin sombreado, sin relleno, el contorno del elemento.
- **Solo el núcleo**: la capa del núcleo rellena, las demás capas vacías, todas las líneas conservadas.

![Los ajustes de vista: separación mínima de sombreado, corte a escala pequeña y conjunto de gráficos de materiales](shots/view-material-graphics.webp)

![Lo mismo en Estilos de vista](shots/view-styles-material-graphics.webp)

## Normas de materiales

Una norma es una lista de reglas, cada una de las cuales busca coincidencias en los nombres de materiales (en varios idiomas, o una categoría) y asigna gráficos. **Gestionar → Normas de materiales…** (también **Materiales → Normas de materiales…**) las lista. La descripción de una norma muestra su primera línea; **Más información** despliega el resto. Al abrirse desde **Materiales** o desde **Normas de dibujo → Materiales**, el cuadro tiene **Volver a Materiales** (en el material en el que estaba) o **Volver a Normas de dibujo** junto al título, y al igual que Materiales puede redimensionarse por su esquina inferior derecha.

![Las normas: la propia de Lapin y cuatro normativas](shots/material-standards.webp)

- **Integradas:** *Lapin* (1.2, el aspecto predeterminado, que también lee nombres en italiano y evita que los apoyos de asfalto y elastómero nombrados en italiano, español, francés, alemán, portugués o polaco se dibujen como membrana o como hormigón; 1.0 es la que conservan los proyectos creados antes del 18.11.2026), *ISO 128-50*, *DIN 1356*, *România (SR ISO 128-50)* y *BS 8888 / BS 1192*. Las normativas están dibujadas por Lapin a partir de sus principios generales y marcadas como **Orientativo**: compruébelas frente a la norma que deban seguir sus planos. Nunca se elige una norma por usted según su idioma o país.
- **Elegir en un proyecto nuevo:** **Norma de materiales** en la pantalla de inicio, y en **Preferencias → Idioma y proyectos nuevos → Proyectos nuevos** para cada proyecto nuevo. Un proyecto creado antes se dibuja como lo hacía.

![Elegir la norma en la pantalla de inicio](shots/material-standard-start.webp)

![En Preferencias](shots/preferences-material-standard.webp)

- **Aplicar…** muestra una vista previa: para cada material, el aspecto en corte, planta y alzado antes y después. Sin **Sobrescribir los gráficos fijados a mano**, un material con gráficos propios los conserva y la norma solo los da a los materiales que no tienen ninguno. **Mostrar solo lo que cambia** oculta el resto. Un solo paso de deshacer lo deshace todo.

![Aplicar una norma, con su vista previa](shots/material-standard-apply.webp)

- **Duplicar** una norma integrada para editarla (las integradas son de solo lectura). El editor lista las reglas (la primera que coincide gana; arrastre, suba o baje, duplique o quite), cada una con sus nombres por idioma, un filtro de categoría y los gráficos que aplica, con los mismos campos que un material. Una norma también lleva sus propios patrones **.pat**.

![Las reglas de una norma](shots/material-standard-editor.webp)

- **Guardar los gráficos del proyecto como norma…** crea una norma a partir de lo que definió a mano en los materiales del proyecto.

![Guardar los gráficos del proyecto como norma](shots/material-standard-from-project.webp)

- **Exportar** e **Importar…** mueven una norma como archivo; el archivo **.lapinstandards** la lleva junto con las demás normas de la oficina.
- **De la tienda**: busque en el catálogo por país y normativa; **Vista previa** dibuja su hoja de referencia, **Instalar** la guarda en este ordenador, **Actualizar** toma una versión más reciente (el proyecto no cambia hasta que la use), **Usarla** la trae al proyecto y abre la vista previa. **Publicar en la tienda…** en el editor de una norma guarda los archivos y abre la página de autor.

![La pestaña de la tienda](shots/material-standard-store.webp)

## Conjuntos de gráficos por estilo de vista

Un **conjunto de gráficos de materiales** define cómo se dibujan los materiales en las vistas que lo adoptan, por encima de lo que indican los propios materiales: hormigón gris sólido en una vista estructural, acabados sin sombreado, aislamiento en tramado medio. **Gestionar → Conjuntos de gráficos de materiales** los lista. *Estructura* y *MEP* vienen integrados; cree los suyos con **Nuevo conjunto**, **Importar…**, **Renombrar**, duplicar, exportar o eliminar.

![Los conjuntos de gráficos de materiales](shots/material-graphics-sets.webp)

Cada entrada busca coincidencias por material, expresión de nombre o categoría y asigna gráficos para los tres tipos de vista; prevalece la entrada más específica. Un estilo de vista indica su conjunto (**Gráficos de materiales** en **Estilos de vista**), y una vista puede indicar otro o *ninguno* (**Ajustes de vista**). Los estilos Estructural y MEP de los proyectos nuevos usan *Estructura* y *MEP*.

## Subcategorías y filtros en Visibilidad / Gráficos

En **Visibilidad / Gráficos**, despliegue una categoría (un muro) para ver sus **subcategorías**: núcleo, acabados, aislamiento, membranas y otras capas. Cada una tiene **Color de línea**, **Grosor de línea**, **Relleno**, **Sombreado de corte** y **Tramado medio**, de modo que una vista puede dibujar los acabados sin sombreado o el aislamiento más claro.

![Las subcategorías de un muro con sus gráficos](shots/vg-subcategory-graphics.webp)

En la pestaña **Filtros**, un filtro también fija **Sombreado de corte**, **Relleno de corte**, **Color de sombreado**, **Semitono del sombreado**, **Línea de corte** y, para alzados, **Sombreado de superficie** y **Relleno de superficie**. El primer filtro de la lista que afecta a un elemento aplica cada campo.

![Un filtro que cambia sombreado y relleno](shots/vg-filter-hatch.webp)

Gana el más fuerte: el propio del elemento, los filtros de la vista, la subcategoría, el conjunto de gráficos de la vista, el corte a escala pequeña, la capa del tipo de muro o de losa (sus [plumas por escala](walls.md#wall-types)), el escalón del material, el material y, por último, la norma.

Para cambiar el sombreado de un solo elemento en una sola vista (la escala del sombreado de una zapata corrida, el sombreado quitado de un alzado), selecciónelo y use **Gráficos en esta vista…** (clic derecho, o Propiedades → **Gráficos en la vista**): es el nivel más fuerte de todos. Consulte [Gráficos en esta vista](views.md#graphics-in-this-view).

## Patrones de sombreado

**Gestionar → Patrones de sombreado** lista los patrones integrados, los de **Este proyecto** y **Mis patrones**. Además de **Importar .pat** y **Exportar .pat**, **Nuevo patrón** crea uno a partir de sus números: una familia de líneas es un **Ángulo**, un **Origen** (x, y), un **Delta** (x, y: el desplazamiento de la línea siguiente) y **Trazos** (**+ Trazo**, **+ Hueco**, **+ Punto**); **Añadir una familia** cruza otra. La vista previa y la separación real se muestran mientras escribe, y **Unidades** y **Escala** indican cómo se coloca. **Crear patrón** lo guarda; renombrar un patrón se propaga a cada material, norma, conjunto y filtro que lo nombra. Un patrón en uso no se elimina sin preguntar.

![Un patrón creado a partir de sus números](shots/hatch-patterns-family.webp)

Haga clic en el nombre de un patrón para abrirlo. Los patrones propios de **Este proyecto** se editan directamente: cambie el ángulo, el origen, los deltas y los trazos, el nombre, la descripción o las unidades, y después **Guardar**. Los integrados son fijos (sus campos están atenuados); para cambiar uno, úselo como punto de partida del suyo:

- **Duplicar** (cualquier patrón con líneas o una tesela, integrado o propio) abre un patrón nuevo que parte como copia suya, llamado *NAME-COPY*; cámbielo y luego **Crear patrón**. Nada se guarda antes de eso.
- **Nuevo patrón → Empezar desde** hace lo mismo desde la lista: elija el patrón desde el que empezar, o *En blanco* para una línea a 45°.

![Un nuevo patrón iniciado desde uno integrado](shots/hatch-patterns-start-from.webp)

**Eliminar** (en el editor, o la papelera junto a un patrón del proyecto en la lista) quita un patrón del proyecto, tras confirmar. Un patrón en uso indica en cuántos lugares se nombra: si se elimina de todos modos, los materiales, las normas y los conjuntos pierden ese sombreado, y los sombreados dibujados toman las líneas a 45° (*LINES45*); los propios elementos permanecen como están, y **Deshacer** lo devuelve todo en un paso. Los patrones integrados no se pueden eliminar.

### Guardar como patrón de sombreado

Dibuje el patrón con líneas, polilíneas, arcos y círculos en cualquier vista (un aparejo de ladrillo, una junta de baldosas), selecciónelos y elija **Dibujo → Relleno → Guardar como patrón de sombreado** (o escriba **SAVEHATCH**). Haga clic en dos esquinas para la celda (o pulse <kbd>Enter</kbd> para los límites del dibujo), luego póngale nombre y elija unidades de **Dibujo** o de **Tamaño real**.

![Guardar líneas dibujadas como patrón](shots/save-hatch.webp)

Las líneas rectas y los puntos que se repiten a lo largo de la celda se convierten en familias de líneas exactas, que un archivo **.pat** para otro programa transporta. Los arcos y círculos forman un patrón de tesela, que Lapin dibuja, DXF transporta como líneas e IFC como el rayado más próximo.

![El patrón está en el proyecto](shots/save-hatch-result.webp)

**Abrir en el editor** lo muestra, con sus familias.

![El patrón guardado en la lista](shots/hatch-patterns-saved.webp)

Consulte también [Materiales, texturas y sombreados](materials.md), [Vistas y secciones](views.md) y [Dibujo](drafting.md).
