---
title: Planos de taller
order: 105
summary: Cree la lámina propia de un elemento en un único cuadro de diálogo: sus vistas dibujadas desde sus propios ejes, con sus dimensiones totales y sus datos, siempre en vivo.
---

<!-- video shop-drawings -->

## Qué es un plano de taller

Un plano de taller es el plano de **un único elemento**: una barra de acero, una parte de Studio, una placa. Tiene su propia lámina con el cajetín, las vistas que haya marcado, dibujadas desde los **ejes propios** del elemento (X a lo largo de la pieza, Y transversal a ella, Z hacia arriba) y no desde los del proyecto, las dimensiones totales del elemento y una tabla con sus datos (nombre, material, perfil, peso y similares) encima del cajetín.

Todas las vistas se toman en ese **mismo sistema de referencia**, de modo que el alzado frontal, la planta superior, la vista lateral y la isometría siempre coinciden entre sí, esté como esté girado el elemento en el edificio. Los ejes de un mueble son aquellos con los que se colocó: X a lo largo, su **frente** la cara que ve la vista frontal, Z hacia arriba. Un elemento sin ejes propios (uno importado) queda vertical salvo que esté realmente inclinado, como un par de cubierta. Para dibujarlo tal como lo ve la planta, elija **Ejes → El SCP del proyecto**.

El plano está siempre **en vivo**. Las vistas son vistas del modelo como cualquier otra, así que cuando modifica el elemento, la lámina cambia con él; nada es una copia.

## Crear un plano

Seleccione **un** elemento, haga clic derecho sobre él y elija **Hacer plano…**, o haga clic en **Plano de taller** en la pestaña **Anotar**. Si no hay nada seleccionado, o hay más de un elemento, Lapin le pide que seleccione uno solo.

![El cuadro de diálogo Crear plano: la pieza con una casilla en cada cara, las secciones, las opciones y la lámina en vivo](shots/shop-drawing-dialog.webp)

A la izquierda aparece el propio elemento, dibujado por el motor en isometría con sus ejes: **X** rojo, **Y** verde, **Z** azul. Cada una de sus seis caras tiene una casilla: **Frontal**, **Posterior**, **Superior**, **Inferior**, **Izquierda** y **Derecha**. Marque una cara para colocar la vista de esa cara en la lámina. La casilla **Isométrica** añade la vista isométrica.

Debajo, las **Secciones** son cortes paralelos a las caras. Cada eje tiene un botón **Añadir**, y cada sección que añada tiene un deslizador a lo largo de ese eje, de un extremo a otro de la pieza, con su posición en milímetros desde el origen de la pieza. Añada tantas como necesite; la cruz al final de una fila elimina una sección.

A la derecha elige cómo se compone la lámina:

- **Regla**: el conjunto de vistas, cotas y secciones del que parte el tipo de elemento. La regla correspondiente a su tipo aparece primero; otra regla vuelve a rellenar las casillas.
- **Escala**: **Auto**, o de 1:1 a 1:100.
- **Papel**: **Auto**, o de A4 a A0. Con **Auto**, Lapin toma el papel más pequeño en el que caben las vistas.
- **Proyección**: **ISO E (primer diedro)** es el sistema europeo: la vista superior se dibuja **debajo** de la frontal y la vista izquierda a su derecha. **Tercer diedro** coloca cada vista en el lado desde el que se mira. La proyección del proyecto es la opción inicial.
- **Cotas**: **Total** coloca la longitud, el ancho y la altura de la pieza en las vistas; **Ninguna** las omite.
- **Ejes**: **Los ejes propios del elemento** (lo habitual para una pieza) o **El SCP del proyecto**: X según el eje X del SCP en planta, Z hacia arriba, y la envolvente alrededor del elemento en esos ejes. Sin un SCP definido, son los propios ejes de la planta.
- **Preferir**: cuando no puedan mantenerse ambos, si prevalece el papel o la escala que eligió.

La **vista previa** bajo las opciones es la lámina real, compuesta por el motor cada vez que cambia algo. Debajo lee el papel y la escala que ha tomado. Si las vistas no caben, un aviso lo indica: elija un papel mayor o una escala menor.

Las opciones parten de la regla, así que la mayoría de las veces puede pulsar **Crear** directamente.

## La lámina

**Crear** genera el plano en un solo paso y abre su lámina.

![La lámina de la pieza: tres vistas, las dimensiones totales y la tabla de datos sobre el cajetín](shots/shop-drawing-sheet.webp)

Las vistas son vistas ordinarias en una lámina ordinaria: muévalas, cambie su escala o edite el cajetín. Las vistas **muestran únicamente su elemento**: el resto del modelo no se dibuja detrás de él.

### Girar una vista

Una vista de la pieza (no la isométrica) puede girarse en el papel, por ejemplo para poner vertical una barra larga. Abra la vista y haga clic en la flecha de giro de su barra, o haga clic derecho en la vista sobre la lámina y elija **Girar la vista 90° en sentido antihorario**, **Girar la vista 90° en sentido horario**, **Girar la vista 180°** o **Girar la vista un ángulo…**; **Vista sin girar** la devuelve a su posición. Con la vista abierta, el comando **PLAN** también pide el ángulo. La vista gira en pantalla, en la lámina, en el PDF y en el DXF, con sus cotas, y la lámina se recompone alrededor de ella. El giro se conserva al actualizar el plano.

### Marcas de sección

Las secciones que crea un plano se marcan únicamente en las vistas del propio plano, nunca en las plantas del proyecto. Para mostrar una en otro lugar, selecciónela y ajuste **Marca mostrada en** a **todas** en sus propiedades.

## Barras de acero: taladros, entalladuras y extremos cortados

Una barra de acero (una barra, o una viga o pilar de acero) se dibuja con la regla **Barra de acero**: sus vistas frontal y superior, una isometría y sus **detalles constructivos** acotados. Una placa de acero se dibuja con la regla **Placa de acero**: su cara y su canto.

- Los **taladros** vistos de frente se acotan por series: una cadena desde el extremo de la barra pasando por el primer y el último taladro de cada serie hasta el otro extremo, con una serie de paso igual escrita como **4×80 = 320**; encima, las **ordenadas** de cada taladro desde el inicio de la barra; a la izquierda, dónde quedan las filas de taladros transversalmente en la barra; junto a cada serie, su número y diámetro (**5× Ø22**).
- Una **entalladura** (un extremo rebajado) recibe su longitud y su profundidad, y **Secciones por los despuntes** añade una sección por el centro de cada una.
- Un extremo **cortado a inglete o fuera de escuadra** muestra su ángulo en la vista que lo aprecia: respecto al lado en la frontal, y respecto a la vertical desde arriba.

Elija **Cotas → Detalles (taladros, entalladuras)** para cualquier elemento; **Total** simple da únicamente la longitud y la altura. Los taladros de una placa y los de una parte de Studio se detectan a partir de su volumen.

Los taladros se perforan en serie con el comando `steel.addHoles` (posición, número, paso, diámetro, a través del alma o de un ala), desde Python o el asistente; los taladros de un archivo SDNF entran con sus barras.

Las cotas se calculan cada vez que se dibuja la vista, así que siguen a la barra: perfore un taladro en otro sitio o alárguela y la lámina lo refleja. Una línea de cota que mueva permanece donde la colocó cuando la barra cambia (`drawing.moveDimension`).

## Marcas: piezas idénticas

Las piezas idénticas comparten una **marca** (P12, C3, PL4…) y un plano indica cuántas hay. Dos piezas son idénticas cuando tienen la misma forma en sus propios ejes, dentro de medio milímetro, el mismo material y el mismo acabado, estén orientadas como estén en el edificio: una copia girada o desplazada, o una barra dibujada desde el otro extremo, es la misma pieza. Una **imagen especular** no lo es: recibe una marca propia.

**Anotar → Numerar piezas** numera las piezas de acero del proyecto y toda parte que tenga un plano de taller; **Hacer plano…** numera su propia pieza por sí sola. El número de la lámina es la marca, su nombre el tipo de pieza y la marca, y la tabla de datos muestra la marca y la **cantidad**. Las etiquetas, tablas y filtros los leen como los campos `{mark}` y `{qty}`.

Las marcas no cambian una vez asignadas, igual que los identificadores de las piezas:

- un nuevo tipo de pieza toma el siguiente número de su prefijo (primero las piezas más grandes);
- una pieza que edita conserva su marca cuando era la única con ella; cuando la marca tiene otras piezas, la editada toma una marca nueva y las demás conservan la suya;
- una vez que la lámina de una pieza ha salido en una emisión, su marca queda **congelada**: una pieza editada toma una marca nueva;
- una marca cuyas piezas se eliminaron todas queda libre hasta que renumere (el comando `marks.renumber`, que solo puede ejecutar el anfitrión de una sesión compartida).

Un proyecto de acero numerado por primera vez conserva las marcas que mostraba su tabla de barras de acero (C1, R1, P1…), salvo donde una misma marca reunía imágenes especulares: la segunda toma un número nuevo.

Qué lado de una pieza es su frente se calcula a partir de la pieza; para girarlo en todas las piezas de su marca use `marks.setFrame` (un cuarto de vuelta alrededor de su altura, o boca abajo). Se guarda con la marca, nunca en la pieza, de modo que nunca se modifica una pieza procedente de un archivo IFC.

## Volver a generarlo

Abra **Hacer plano…** en el mismo elemento y el botón mostrará **Actualizar**. Actualizar conserva la lámina y sus vistas, así como sus propias ediciones en ellas (una vista renombrada, una línea o nota dibujada en una vista, elementos ocultados en ella); las vistas vuelven a componerse en la lámina. Un solo **Deshacer** elimina todo el plano: la lámina, sus vistas y el propio plano.

> Los planos de conjuntos con su lista de piezas, y la generación de todas las piezas del proyecto a la vez, llegarán en una versión posterior.
