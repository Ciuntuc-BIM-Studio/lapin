---
title: Grafos visuales
order: 128
summary: Conecte nodos en una receta — números, listas, puntos y los propios comandos de las herramientas — vea lo que crearía como un fantasma y hornéelo en un solo paso de deshacer.
---

<!-- video twisted-tower -->

## Qué es un grafo

Un **grafo** es una receta dibujada con cajas y cables. Cada caja es un **nodo**: un número, un rango de números, un punto, una suma o una de las propias herramientas (Muro, Forjado, Pilar… cualquier comando de su edición). Los cables llevan lo que entrega un nodo hasta otro. Lapin calcula el grafo conforme lo modifica y muestra lo que crearía como un **fantasma** en las plantas y en la vista 3D; no se crea nada hasta que pulse **Generar**, y entonces es un solo paso de deshacer.

Los grafos no requieren programación ni Python: el motor de Lapin los evalúa, tanto en la aplicación de escritorio como en Lapin para el navegador. Se guardan con el proyecto.

## El panel Grafos

Abra **Vista → Grafos**, o el botón **Grafos** en el carril de herramientas rápidas en el borde izquierdo de la ventana (después de las nueve herramientas numeradas; **Restablecer herramientas rápidas** lo recupera si configuró su propio carril). El panel se abre junto a la vista: arrastre la línea entre ambos para repartir el ancho. En el escritorio, arrastre la pestaña **Grafos** fuera de la ventana (o pulse el botón de ventana junto a las pestañas) para dar al panel una ventana propia, flotante o en una segunda pantalla; el fantasma sigue viéndose en la ventana principal.

![Un grafo creando una fila de muros: el panel junto a la planta y los muros como un fantasma](shots/graphs-panel.webp)

- **Arriba**: los grafos del proyecto, **Nuevo grafo**, el nombre del grafo (escriba para renombrarlo), **Eliminar grafo**, el ojo que muestra u oculta el fantasma, y **Generar**.
- **El lienzo**: haga doble clic en un lugar vacío para añadir un nodo: escriba unas letras (`wall`, `range`, `point`) y pulse **Intro**. Arrastre desde una salida (lado derecho de un nodo) hasta una entrada (lado izquierdo) para conectarlos. Arrastre un nodo por su título; Mayús+clic selecciona más, o arrastre un recuadro alrededor; **Supr** los quita. La rueda hace zoom, el botón central (o **Espacio** y arrastrar) mueve el lienzo. El grafo se encaja al lienzo al abrirse y al cambiar el tamaño del panel, hasta que usted haga zoom o mueva el lienzo; el botón **Encajar** en la esquina del lienzo (o **F**, o **Inicio**) lo vuelve a encajar. Los números se escriben con punto decimal, como los muestran los nodos; una coma decimal tecleada también se lee.
- **El inspector**, a la derecha: las entradas del nodo seleccionado que no tienen cable (escriba un valor), lo que devuelve y por qué falló si ocurrió un fallo.

Cada cambio es un paso de deshacer: **Ctrl+Z** deshace un nodo añadido, movido o conectado igual que deshace un muro.

## Puertos y listas

Los puertos se colorean según lo que transportan: azul para números, ámbar para textos, verde para puntos, morado para elementos, gris para listas. Un cable entre tipos incompatibles se rechaza, indicando el motivo.

No hay árboles de datos. Una **lista** conectada a una entrada que admite un solo valor ejecuta el nodo una vez por cada elemento: una **Serie** de tres números en la X de un **Punto** da tres puntos, y tres puntos en el Inicio de un **Muro** dan tres muros. Varias listas se recorren en paralelo; una lista más corta repite su último elemento. Un cable que lleva una lista se dibuja más grueso, con el número de elementos encima. Algunas entradas toman la lista completa (**Contar**, **Suma**, **Elemento de la lista**, **Polilínea**). La entrada de lista de una herramienta (los elementos sobre los que actúa **Zapatas aisladas bajo pilares**, los puntos de un forjado) toma toda la lista de una vez; una lista de listas la ejecuta una vez por cada lista, y lo mismo hace una lista de polilíneas conectada a los puntos de un forjado: un forjado por cada contorno.

El nodo de una herramienta toma las mismas entradas que su comando: un **Muro** tiene puntos de **Inicio** y **Fin**, una altura, una planta y un tipo. Sus salidas son **Elementos creados** y **Resultado** (lo que respondió el comando).

## Nodos de listas

Además de **Intervalo**, **Serie**, **Contar**, **Elemento de la lista**, **Invertir**, **Aplanar**, **Suma**, **Menor y mayor** y **Filtro**, el grupo **Listas** tiene:

- **Lista**: una lista que escribe usted, con sus elementos separados por punto y coma o cada uno en su propia línea: `3; 4,5; 6`. Sirve tanto la coma como el punto decimal. **Tipo** **Auto** da números cuando todos los elementos son números, si no textos; **Números** indica qué elemento no lo es; **Textos** mantiene todo como texto.
- **Unir listas**: las listas conectadas en A, B, C y D una detrás de otra. Un valor suelto cuenta como una lista de uno, así que también reúne varios valores en una lista; una entrada vacía se omite.
- **Ordenar**: números por magnitud, textos alfabéticamente, con los números que contienen por magnitud (W2 antes que W10, con mayúsculas o sin ellas). Conecte otra lista a **Por** para ordenar por sus valores, posición por posición: los muros de una clase por su altura (**Propiedad** `height` en Según). **Descendente** invierte el orden. Los valores iguales mantienen su orden; un elemento vacío va al final. **Orden** indica dónde estaba cada elemento, empezando por 0.
- **Parte de una lista**: **Cantidad** de elementos desde **Inicio** (desde 0). Un inicio negativo cuenta desde el final; sin cantidad toma todo hasta el final. Los tres primeros: inicio 0, cantidad 3; los tres últimos: inicio -3.
- **Únicos**: cada valor una vez, en el orden en que aparece por primera vez, y **Cuántas veces** había de cada uno. Números separados por una milmillonésima o menos son iguales, puntos también; los textos se comparan tal como están escritos (las mayúsculas cuentan), y el número 1 no es el texto «1».
- **Todos con todos**: cada par formado por un elemento de A y un elemento de B. Sus salidas A y B tienen tantos elementos como pares (cada elemento de A repetido, los de B una y otra vez), de modo que el siguiente nodo, alimentado con ambas, se ejecuta una vez por cada par: una **Lista** de valores X y otra de valores Y en Todos con todos, y luego en un **Punto**, crean un punto en cada cruce. Como máximo 10 000 pares.

## Nodos de geometría

El grupo **Geometría** crea puntos y formas sencillas: **Punto**, **Coordenadas del punto**, **Mover punto**, **Distancia**, **Dividir línea**, **Malla de puntos**, **Puntos en un círculo**, **Línea**, **Polilínea**, **Rectángulo** y **Esquinas**, y estos otros, que transforman puntos y polilíneas:

- **Girar**: puntos o polilíneas girados alrededor de la vertical por el **Centro** el **Ángulo** en grados, en sentido antihorario (sin centro: el origen). Una lista de ángulos y un contorno dan un contorno girado por cada ángulo; una lista de contornos y una lista de ángulos giran cada contorno su propio ángulo.
- **Escalar**: puntos o polilíneas ampliados o reducidos respecto al **Centro** por el **Factor** (2 los duplica, 0,5 los reduce a la mitad; sin centro: el origen). Un **Factor Z**, cuando se indica, escala las alturas aparte de la planta.
- **Centro**: el centro de la caja que envuelve los puntos o polilíneas dados, todos juntos: el centro de un rectángulo, el punto alrededor del cual girarlo o escalarlo.
- **Puntos en un círculo** tiene un **Ángulo inicial** en grados: dónde está su primer punto, contado en sentido antihorario desde X (0, por defecto, lo sitúa sobre X).

## Una torre retorcida

El clásico: forjados a partir de una serie, cada uno girado un poco más que el de abajo, afilándose si se desea, con deslizadores para las plantas, su altura, el giro y el tamaño.


1. Cinco nodos de entrada: **Número entero** «Plantas» (12), **Número** «Altura de planta» (3,2, metros), **Número** «Giro total» (90, grados), **Número** «Ancho» (24, metros), **Número** «Estrechamiento» (0,7: el tamaño de la planta superior, siendo 1 el de la inferior).
2. **Serie** «Niveles»: Inicio ← Altura de planta, Paso ← Altura de planta, Cantidad ← una **Fórmula** `a - 1` de Plantas. Luego el nodo de la herramienta **Nueva planta**: Cota ← Niveles, Altura ← Altura de planta. Crea un nivel en cada cota sobre el terreno. Un proyecto nuevo ya tiene su nivel en cota 0, que lleva el primer forjado: un nodo **Niveles**, un **Comparar** (sus cotas `=` 0) y un **Filtro** lo extraen, y **Unir listas** lo coloca delante de los niveles nuevos.
3. **Rectángulo**: Ancho y Fondo ← Ancho. **Centro** ← el Contorno del rectángulo: el punto alrededor del cual giran los forjados.
4. Los giros: una **Fórmula** `a / max(b - 1, 1)`, a ← Giro total, b ← Plantas (el último forjado gira todo el giro); una **Serie** «Giros»: Inicio 0, Paso ← Fórmula, Cantidad ← Plantas.
5. Los tamaños: una **Fórmula** `(a - 1) / max(b - 1, 1)`, a ← Estrechamiento, b ← Plantas; una **Serie** «Tamaños»: Inicio 1, Paso ← Fórmula, Cantidad ← Plantas.
6. **Escalar**: Puntos o polilínea ← Contorno del rectángulo, Centro ← Centro, Factor ← Tamaños. Después **Girar**: Puntos o polilínea ← Escalar, Centro ← Centro, Ángulo ← Giros: un contorno por planta, cada uno girado y escalado.
7. El nodo de la herramienta **Forjado**: Puntos ← Girar, Planta ← los niveles unidos. Un forjado en cada planta, el primero en la planta baja.
8. Pilares, si se desea: un **Escalar** con Factor 0,85 de los contornos girados respecto al Centro, los Puntos de sus **Esquinas** al Punto de un **Pilar**, Planta ← los niveles unidos, Giro ← Giros.

Conviértalo en herramienta (**Mostrar en Mis herramientas**), dé a las cinco entradas un mínimo y un máximo, y los deslizadores de la paleta giran y estrechan la torre al arrastrarlos; **Generar** crea los niveles, forjados y pilares en un solo paso de deshacer. Treinta plantas con sus pilares se previsualizan en aproximadamente un tercio de segundo.

## Ejemplos

**Nuevo desde un ejemplo…**, junto a **Nuevo grafo** (y en el panel vacío), lista los grafos que incluye Lapin, cada uno con una línea sobre lo que crea. Elija uno y se guarda una copia en el proyecto, con un nombre aún no usado, y se abre en el lienzo, encajada: modifíquela, pulse **Generar** o abra su paleta. La copia es suya; el ejemplo en sí nunca cambia, y el proyecto pertenece al anfitrión como cualquier grafo.

- **Torre retorcida**: el ejemplo anterior, listo: plantas, altura, giro, ancho y estrechamiento como deslizadores; crea los niveles, un forjado en cada uno y cuatro pilares en cada forjado, el primer forjado en la planta baja del proyecto.
- **Pilares en una retícula**: una **Malla de puntos** conectada a un **Pilar**; cuántos pilares en cada dirección y su separación como deslizadores.
- **Muros alrededor de un rectángulo**: las **Esquinas** de un **Rectángulo** conectadas a Inicio y Fin de un **Muro**; ancho y fondo como deslizadores.

## Leer el modelo

El grupo **Modelo** lee los elementos que elija (**Elementos elegidos** y **Usar la selección**, o **Elementos de una clase**) como referencias. Cada nodo admite un elemento o una lista de ellos; un elemento de clase incorrecta falla en su propio elemento e indica por qué, y los demás se leen. El modelo se lee tal como está ahora: mueva un muro y la vista previa de lo que el grafo crea a partir de él también se mueve. Las curvas llegan como puntos según la misma regla que toda curva en Lapin (ninguna cuerda se aparta más de un milímetro).

- **Eje**: el eje de un muro (también uno curvo), una viga, una zapata corrida o una barandilla, o cada eje de una rejilla, como polilínea, con su **Inicio** y **Fin**. El de un muro en su base, el de una viga en su parte superior.
- **Contorno**: el contorno cerrado de un forjado, una habitación, una cubierta o una zona de emplazamiento (una plantación), a su nivel, y sus **Esquinas**.
- **Ubicación**: dónde se encuentra un pilar, una zapata aislada, un mueble, una puerta o una ventana, y su **Giro** en grados. Una puerta o una ventana está sobre el eje de su muro, a la altura de su antepecho.
- **Caja envolvente**: la caja alrededor del cuerpo de cualquier elemento tal como lo construye Lapin: sus esquinas inferior y superior, su centro, su tamaño en X e Y y su altura.
- **Geometría del dibujo**: una línea, polilínea, rectángulo, arco o círculo dibujado con las herramientas de dibujo, o el trazado de un DXF importado, en el modelo: al nivel de su vista (el de una planta al nivel de su planta), arcos y círculos como puntos. Devuelve la **Línea**, sus **Puntos**, **Inicio**, **Fin** y el **Centro** de un arco o círculo. Seleccione las formas en la planta, pulse **Usar la selección** en un nodo Elementos elegidos y conéctelo: una polilínea dibujada en **Esquinas**, y luego los inicios y finales de sus tramos en un **Muro**, crea un muro a lo largo de cada lado; una línea dibujada en **Dividir línea**, y luego en un **Pilar**, crea pilares en sus puntos de división.

## Un grafo como herramienta

Un grafo puede ser una herramienta propia: sus entradas pasan a ser los campos de una pequeña **paleta** que lo calcula y lo hornea sin el lienzo, tanto en la aplicación de escritorio como en Lapin para el navegador.

![La fila de muros como herramienta: su paleta, con el número y altura de los muros, los muros creados y el fantasma en la planta](shots/graphs-palette.webp)

- **Convertirlo en herramienta**: haga clic en un espacio vacío del lienzo y, bajo **El grafo como herramienta** en el inspector, marque **Mostrar en Mis herramientas**. Su botón va a **Mis herramientas**, en el grupo **Grafos** salvo que indique otro, con el nombre que le dé (si no, el del grafo), un icono (`wall`, `grid`, `star`… o una letra) y una descripción emergente. El botón de paleta encima del lienzo también abre la paleta.
- **Los campos** son los nodos de entrada del grafo: **Número** (con su unidad, metros o grados; con **Mínimo** y **Máximo** recibe un deslizador), **Número entero**, **Texto**, **Sí o no**, **Opción**, **Elementos elegidos** (con **Usar selección**), **Planta** (la de la vista, salvo que se elija una) y **Un tipo** (un tipo de muro, un tipo de forjado… para el Tipo de una herramienta). Seleccione un nodo de entrada y defina, en **En la paleta**, si se muestra allí, su etiqueta, su **Orden** (los que no tienen orden siguen de arriba abajo tal como están en el lienzo), y el mínimo, máximo y paso de un número.
- **Lo que devuelve**: cada nodo **Ver valor** muestra su valor en la paleta, debajo de los campos; marque **Mostrar sus valores en la paleta** en cualquier otro nodo (un **Contar** de los muros creados, una **Suma** de longitudes) para mostrarlo también. Una lista muestra sus primeros elementos y cuántos hay en total; una lista de listas, como una pequeña tabla.
- **Usarla**: cambie un campo y el fantasma lo sigue al instante, sin tocar el modelo. Suelte el control (suelte el deslizador, pulse **Intro**, marque una casilla, elija) y el valor se escribe en el grafo: un paso de deshacer, y el lienzo también lo muestra. **Generar** crea lo que muestra el fantasma, en un solo paso de deshacer.

- **Valores de la paleta**, bajo **El grafo como herramienta**, indica de quién son los valores:
  - **Compartidos** (por defecto): lo que suelta en la paleta se escribe en el grafo, como arriba. Los valores pertenecen al grafo y se guardan con el proyecto: un compañero que lo abra obtiene la misma herramienta, los mismos campos y los últimos valores usados.
  - **Propios de cada usuario**: los valores del grafo son solo los valores por defecto. Lo que cambia en la paleta se guarda en su ordenador, para este proyecto y este grafo, y nunca se escribe en el grafo; un compañero ve los valores del grafo o los suyos propios. Un pequeño punto junto a un campo marca un valor suyo distinto del del grafo. El fantasma y **Generar** usan sus valores, y Hornear crea únicamente los elementos: el grafo queda como estaba, y el paso de deshacer sigue siendo «Hornear grafo». **Restablecer los valores del grafo** olvida los suyos; **Guardar como valores del grafo** los escribe en el grafo para todos, en un paso de deshacer. Un valor suyo que ya no encaja (su nodo de entrada eliminado o cambiado, una opción que ya no existe, un número fuera de su mínimo y máximo, una planta o un tipo desaparecido) cede paso al del grafo.

En una sesión compartida, los invitados no tienen paleta, igual que no tienen grafo.

## Grupos

Seleccione varios nodos y pulse **G** (o el botón de agrupar en la esquina del lienzo) para contraerlos en un solo nodo: un **grupo**. Sus entradas son los cables que entraban a los nodos desde fuera, sus salidas los que salían de ellos; el grafo se calcula igual. Seleccione el grupo y pulse **Desagrupar** en el inspector para recuperar sus nodos donde estaba el grupo. Los nodos de entrada dentro de un grupo siguen siendo campos de la paleta.

## Errores

Un nodo que falla se pone rojo e indica el motivo en el inspector (y al pasar el ratón): un muro sin longitud, una división por cero. Los nodos posteriores indican qué entrada no tiene nada; el resto del grafo se sigue calculando. Cuando solo fallan algunos elementos de una lista, el nodo se pone ámbar e indica cuántos.

## Mensajes

Bajo el lienzo, una franja llamada Mensajes enumera lo que encontró la última evaluación: cada nodo que falló o dio un aviso, con su nombre y el motivo; los nodos que quedaron sin nada con qué trabajar porque falló una entrada anterior; los límites que alcanzó el grafo; y una línea con cuántos comandos ejecutó y cuánto tardó. Ábrala con su flecha, filtre por Errores, Avisos o Todos, copie las filas como texto plano o límpielas. Haga clic en una fila para seleccionar su nodo y centrarlo en el lienzo. Cada evaluación sustituye las filas de la anterior, de modo que editar nunca inunda la lista; Hornear añade su propia fila, cuántos elementos creó en un paso de deshacer o por qué se rechazó. Plegada, la franja ocupa una línea con el último mensaje y el número de errores. Su altura y si está abierta se recuerdan. Los invitados no tienen panel Grafos, así que nada cambia para ellos.

## Hornear

**Generar** crea lo que muestra el fantasma, en un solo paso de deshacer llamado **Generar grafo**. Si cualquiera de los nodos de herramientas falla, no se crea nada y Lapin indica qué nodo falló. Una vez horneado, el fantasma se oculta (el ojo lo muestra de nuevo).

![La fila de muros horneada: tres muros, un paso de deshacer](shots/graphs-baked.webp)
 Hornee de nuevo tras un cambio y el grafo crea elementos nuevos; los creados antes permanecen como están (está previsto un grafo que mantenga sus elementos actualizados).

## Conviene saber

- Un grafo no ejecuta código y no puede leer ni escribir archivos: las herramientas que importan, exportan o abren proyectos no se ofrecen como nodos.
- Un grafo se evalúa durante 5 segundos como máximo y ejecuta como máximo 2000 comandos a la vez; una lista admite como máximo 10 000 elementos.
- En una sesión compartida, los grafos pertenecen al anfitrión, como los scripts: un invitado no puede abrirlos, previsualizarlos, hornearlos, renombrarlos ni eliminarlos; su panel Grafos así lo indica.
