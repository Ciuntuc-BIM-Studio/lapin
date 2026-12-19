---
title: Restricciones de boceto
order: 88
summary: Mantenga unidas las formas de un boceto mediante restricciones (horizontal, tangente, igual, fija…) y cotas, vea cuánta libertad conserva aún y haga que una cota modificada mueva el sólido construido a partir de él.
---

## Qué son las restricciones

Un boceto es el conjunto de formas dibujadas en una vista: una planta, una sección, un alzado o un plano de referencia. Una **restricción** es una regla sobre esas formas que sigue cumpliéndose mientras edita: *este lado es horizontal*, *estos dos son iguales*, *este punto descansa sobre ese círculo*. Una **cota** es una restricción con un número: *este lado mide 4 m*. El motor resuelve el boceto cada vez que algo cambia, de modo que lo que las reglas enlazan se mueve unido, y un sólido, un barrido o una parte construida desde el boceto lo sigue.

Las restricciones pertenecen al boceto y se guardan con el proyecto. No se escriben en IFC; las formas, tal como quedan resueltas, sí.

## Las herramientas de Restricciones

**Studio → Restricciones**, y el mismo grupo en la pestaña **Dibujo**, dispone de una herramienta para cada tipo, en dos listas: **Geométricas** ▾ y **Dimensiones** ▾; sus letras (CNC, CNH…) las inician como antes. Cada una pide lo que necesita en la vista: haga clic en un punto, una arista, un círculo o un arco. La parte bajo el cursor se ilumina y recibe su nombre (*vértice*, *inicio*, *fin*, *centro*, *arista*, *curva*), y se ajusta como al dibujar. Cuando se completan las selecciones, se crea la restricción y la herramienta sigue activa para la siguiente; **Esc** la termina.

![Una herramienta ilumina la arista bajo el cursor y muestra su nombre](shots/sketch-constraints-pick.webp)

![El grupo Restricciones de la pestaña Studio](shots/sketch-constraints-ribbon.webp)

| Herramienta | Qué selecciona | Resultado |
|---|---|---|
| Coincidente | dos puntos | un único punto |
| Punto en objeto | un punto y luego una línea, círculo o arco | el punto permanece sobre él |
| Horizontal, Vertical | una línea o dos puntos | nivelada o a plomo |
| Paralela, Perpendicular | dos líneas | |
| Tangente | una línea y un arco, dos arcos o dos extremos (un tramo en arco de una polilínea cuenta como arco aquí y en Igual, Punto en objeto, Radio y Diámetro) | en contacto, sin cruzarse |
| Igual | dos líneas, o dos círculos o arcos | la misma longitud o radio |
| Simétrica | dos puntos y luego una línea o un punto | reflejados respecto a él |
| Punto medio | un punto y luego una línea | en su centro |
| Fija | un punto, una línea, un círculo o una polilínea entera | fijado donde está |

Si la segunda selección puede interpretarse de más de una manera (dos formas se encuentran en una esquina), el clic elige la parte de la primera forma que encaja; vuelva a hacer clic sobre la otra para tomarla. Una selección que no pueda formar la restricción se rechaza en la línea de comandos indicando qué requiere.

Escribir un comando también funciona: `CNHORIZONTAL`, `CNFIX`, `CDIM`… figuran en la información emergente de cada herramienta.

El grupo incluye también **Hacer conductora**, **Hacer conducida**, **EQ** y **Registrar restricciones** (más abajo). Funcionan igual en los dibujos de una planta, sección, alzado o plano de referencia, en un boceto sobre una cara en 3D y en el boceto de una parte:

| Dónde | Restricciones | Cotas conductoras | Fórmulas | EQ | Fija |
|---|---|---|---|---|---|
| Dibujos de una planta, sección, alzado o plano de referencia | se conservan | sí | números | se conserva (Igual en la cadena) | sí |
| Un boceto sobre una cara en 3D | se conservan | sí | números | se conserva | sí |
| El boceto de una parte | se conservan en la parte | sí | los parámetros de la parte (`=W/2`) | se conserva | sí |
| Tableros de contorno, escalera y perfil de muro | ayudan al dibujar, se descartan en Listo | sí | no | sí | sí |

![El grupo Restricciones en la pestaña Dibujo](shots/sketch-constraints-draft-ribbon.webp)

## Una cota de Dibujo que conduce

Una cota dibujada con las herramientas de Dibujo (`DIMLINEAR`, `DIMALIGNED`) cuyos dos extremos se apoyan en puntos dibujados (los extremos de una línea, las esquinas de una polilínea) puede convertirse en cota del boceto: selecciónela y pulse **Hacer conductora** (también en el menú contextual, o escriba `DRIVING` y selecciónela). Pasa a ser la cota conductora del boceto con el valor que mide, dibujada donde estaba (las horizontales y verticales siguen siendo horizontales y verticales); haga doble clic en su valor para cambiarlo y la forma la sigue. Una cota sobre un muro u otro elemento sigue perteneciendo al elemento.

Seleccione una cota del boceto y pulse **Hacer conducida** (o **D**, o la insignia **D** junto a ella): una que procediera de una cota de Dibujo vuelve a ser esa cota, midiendo el mismo objeto de antes; cualquier otra pasa a ser una referencia, mostrada entre paréntesis. **D** sobre una conducida vuelve a hacerla conductora con lo que mide. Cada operación es un único paso de deshacer.

![Una cota de Dibujo hecha conductora y fijada en 3 m](shots/sketch-constraints-driving.webp)

## EQ en un boceto

**EQ** sobre una cadena de cotas de Dibujo cuyos puntos se apoyan todos en puntos dibujados (el clic derecho **EQ: espaciar por igual**, el botón **EQ** o `EQ` con la cadena seleccionada) espacia sus puntos por igual, manteniendo sus extremos en su sitio, y los conserva así: el boceto recibe una restricción Igual por cada tres puntos seguidos, medida a lo largo de la cadena, y cualquier edición posterior mantiene el espaciado. **EQ: mostrar los valores** los retira. En una cadena apoyada en muros u otros elementos, EQ los espacia una sola vez, como antes. Sin ninguna cadena seleccionada, **EQ** es la herramienta Igual: dos líneas, o dos círculos o arcos, mantenidos con la misma longitud o radio.

## Cotas

**Cota** es la herramienta inteligente: lo que selecciona decide qué mide. Dos puntos, o un punto y una línea: la distancia. Una línea: su longitud (pulse **Enter**), o una segunda línea para el ángulo entre ellas. Un círculo o un arco: su radio. Después escriba el valor:

- un número, con su unidad si lo desea (`4 m`, `250 mm`, `45°`);
- `=fórmula`, en los parámetros de la parte cuya receta usa el boceto (`=W / 2`);
- `Nombre = valor` (`Slot = 400`), en el boceto de una parte en el Editor de partes: la parte recibe un parámetro con ese nombre y ese valor, y la cota queda ligada a él, en un solo paso de deshacer. Si la parte ya tiene un parámetro con ese nombre, toma el valor;
- **Enter** para mantener la medida que la forma tiene ahora;
- `Driven`, para una **referencia**: mide y no conduce.

Las palabras clave tras una selección cambian el tipo: `X` e `Y` para la distancia horizontal o vertical, `D` para el diámetro. **Distancia horizontal**, **Distancia vertical**, **Radio**, **Diámetro** y **Ángulo** son la misma herramienta fijada a un solo tipo.

Una cota se dibuja como una cota de dibujo, con su valor. Una **conducida** aparece entre paréntesis y con trazo discontinuo. Una cota con fórmula muestra su valor, y su fórmula al señalarla. Los ángulos tienen signo, en sentido antihorario y en grados.

## Glifos, selección y edición

Cada otra restricción tiene un pequeño glifo junto a lo que sujeta: **H**, **V**, **∥**, **⊥**, un candado para fija y dibujos para coincidente, punto en objeto, tangente y simétrica. Los glifos que coinciden juntos se abren en abanico para que ninguno oculte a otro.

- Haga clic en un glifo o una cota para seleccionarlo (Shift añade); **Supr** elimina la selección, en un solo paso de deshacer.
- Haga **doble clic** en una cota para editar su valor in situ, en el campo que se abre: un número o `=fórmula`. Una cota conducida se vuelve conductora al darle un valor, salvo que sobrerrestrinja el boceto.
- **Arrastre** una cota por su valor o su línea para colocarla: sigue al cursor y queda donde la suelta, en un solo paso de deshacer. Una cota que no haya colocado manualmente queda fuera de sus formas, en el lado contrario a ellas. Una colocada conserva su posición respecto a lo que mide, y se mueve, gira y refleja con sus formas.
- Una cota que haya colocado puede volver: selecciónela y pulse **A**, o haga clic en el pequeño botón **A** junto a su valor (*Posición automática*); vuelve a colocarse fuera de sus formas, en un solo paso de deshacer.
- El ojo de la pastilla inferior oculta las restricciones en esta vista y vuelve a mostrarlas. Se recuerda para cada vista.

![Una cota editada in situ](shots/sketch-constraints-edit.webp)

## Cuánta libertad tiene el boceto

Una pastilla en la parte inferior de la vista indica lo que encontró el solucionador mientras la vista tiene restricciones o hay una herramienta de restricción activa:

- **N grados de libertad**: el boceto aún puede moverse o cambiar de N formas. Sus formas que aún pueden moverse son azules y sus puntos libres tienen un punto azul.
- **Totalmente restringido**: nada se mueve. Las formas se dibujan en tinta.
- **Restricciones en conflicto**: dos reglas no pueden cumplirse a la vez. Las formas y glifos implicados son rojos, y la última restricción que intentó se rechazó con un mensaje que los nombra.
- **Restricciones redundantes**: una regla que otra ya hace cumplir; su glifo es ámbar. No causa ningún problema y puede eliminarse.

![El boceto tras Horizontal y Vertical: quedan cuatro grados de libertad y sus formas libres son azules](shots/sketch-constraints-free.webp)

![La pastilla](shots/sketch-constraints-chip.webp)

![Totalmente restringido: los glifos, las dos cotas y la pastilla](shots/sketch-constraints-fixed.webp)

En el navegador del Editor de partes (**Studio → Partes → Editor de partes**), cada boceto muestra su número de restricciones y las mismas indicaciones.

## Una cota conduce el sólido

Cambie una cota y el boceto la sigue, y con él todo lo construido a partir de él: aquí el ancho pasa de 4 m a 6 m, y el bloque extruido con él.

![El mismo boceto, con 6 m de ancho](shots/sketch-constraints-wide.webp)

![El sólido construido a partir de él](shots/sketch-constraints-3d.webp)

## Arrastrar

Arrastre un punto de una forma restringida con su pinzamiento: el resto del boceto sigue las reglas mientras lo mueve, mostrándose al arrastrar, y el resultado es un solo paso de deshacer al soltar. Si las reglas no dejan que ese punto vaya allí (un punto fijo, una cota que se rompería), el arrastre se muestra en rojo con el motivo y se rechaza. Otras ediciones (mover, recortar, alargar, desfasar, empalmar) se resuelven igual. Una regla que no pueda seguir una edición (su forma quedó recortada) se elimina con un aviso que dice cuál y por qué; nunca se conserva incorrecta.

**Arrastrar libre**: mantenga pulsado **Alt** mientras arrastra un punto y el arrastre se realiza incluso donde las reglas lo impedirían. Las reglas que estorban se descartan (la vista previa las nombra: *Arrastrar libre descarta: distancia, fija*), y un aviso indica cuáles; las demás siguen cumpliéndose, así que el resto del boceto conserva su forma. Un solo **Deshacer** devuelve el punto y las reglas.

## Restricciones al dibujar

En un boceto (una vista cuyas formas construyen un sólido de Studio, una vista que ya tiene restricciones, el boceto de una parte o cuando dibuja con un papel como *perfil*), lo que la inferencia detecta al hacer clic se guarda como restricciones, activado por defecto. En el dibujo simple (una planta, una sección o un alzado que aún no es un boceto) está desactivado por defecto, para que un plano CAD no se llene de restricciones: active **Registrar restricciones** (en el grupo Restricciones, o el conmutador **CNSTR** de la línea de comandos) para guardarlas allí también. El conmutador se lee según la vista en la que dibuja: el de un boceto y el del dibujo simple son independientes. Lo que se guarda:

- una referencia a **punto final** o **centro** hace el punto coincidente con él; una referencia a **punto medio** lo convierte en el punto medio de esa arista; **en arista**, **cuadrante** e **intersección** ponen el punto sobre el objeto; **perpendicular** lo pone sobre la arista y hace el lado perpendicular a ella;
- un lado dibujado siguiendo **ortogonal** o una línea **polar** es horizontal o vertical;
- una línea dibujada cerca de otra línea dibujada, con una dirección a pocos grados de ella, se bloquea a ella y muestra una sugerencia **Paralela**: ambos lados pasan a ser paralelos. Una línea iniciada en un arco o círculo y dibujada siguiendo su tangente, o terminada donde apenas tocaría uno, muestra una sugerencia **Tangente** y se hace tangente a él (extremo con extremo cuando empieza en un extremo del arco). Ninguna se ofrece con ortogonal activo;
- una longitud o ángulo que escriba se convierte en una cota conductora; un radio escrito, en un radio; un rectángulo escrito como `@ancho,alto` conserva ambas medidas como distancias conductoras;
- **Arco → Tangente** (o Enter en el primer mensaje) continúa desde el extremo de la última línea o arco que dibujó: solo se elige el punto final, se muestra la tangente por la que sale y la unión queda coincidente y tangente extremo con extremo;
- una regla que el solucionador rechace mientras dibuja queda fuera del dibujo, no el dibujo mismo, y un aviso dice cuál y por qué (*2 restricciones omitidas: horizontal — …*);
- un rectángulo se forma con dos lados horizontales y dos verticales, y una línea iniciada donde terminó la última se une a ella.

Mantenga pulsado **Ctrl** (⌘ en Mac) al hacer clic para colocar ese punto sin restricciones. El conmutador **CNSTR** de la línea de comandos (Registrar restricciones) lo desactiva y activa para el lugar en el que dibuja. La forma y sus restricciones son un solo paso: un único **Deshacer** retira ambas. Una restricción que entraría en conflicto con el boceto se omite; la forma se dibuja de todos modos.

![Una línea dibujada desde la esquina siguiendo la línea ortogonal](shots/sketch-constraints-drawing.webp)

## Adónde ir después

La página Partes explica cómo un boceto se convierte en una parte con parámetros, que es lo que usan las fórmulas de las cotas.
