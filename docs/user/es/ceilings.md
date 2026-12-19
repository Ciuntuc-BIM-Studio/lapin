---
title: Falsos techos
order: 41
summary: Cuelgue un falso techo en una habitación, elija entre retícula de placas o placa continua de yeso laminado, coloque luminarias y difusores de aire en sus celdas y cuéntelos.
---

Un falso techo cuelga bajo el forjado superior, a la altura que usted indique. Se dibuja mediante un contorno o sobre una habitación, y su **tipo** define cómo se construye: placas apoyadas en perfilería vista o placa continua de yeso laminado. Las luminarias y los difusores de aire se sitúan en las celdas de la retícula, y las mediciones los contabilizan.

## Dibujar un falso techo

Las herramientas están en **Interiores → Falso techo**:

- **Falso techo** (<kbd>CG</kbd>) dibuja un falso techo sobre un contorno: haga clic en sus esquinas y luego de nuevo en la primera, o pulse <kbd>Enter</kbd>.
- **Falso techo en habitación** rellena la habitación en la que haga clic, siguiendo su contorno entre las caras de los muros tal como está ahora: una línea de separación de habitaciones lo delimita igual que un muro, de modo que un falso techo colocado en una de dos habitaciones divididas por una línea cubre solo esa habitación. Tiene que haber una habitación allí ([Habitaciones](rooms.md)); si no hay ninguna, Lapin lo indica.

Mientras cualquiera de las dos herramientas está activa, el panel de propiedades muestra **Nuevo elemento** con el tipo de falso techo que se va a colocar, para elegirlo antes del clic. El falso techo va al nivel activo y cuelga según lo sitúa su tipo: por defecto justo debajo del forjado superior (a la **Profundidad de la cámara** de su tipo por debajo de él), o a 2700 mm sobre el nivel cuando no hay forjado encima. Seleccione el falso techo y sus propiedades muestran su **Tipo de falso techo** y su **Altura** sobre el nivel; ambos se cambian allí, y los pinzamientos de sus esquinas permiten modificar el contorno.

**Medido desde.** Un falso techo colocado en una habitación puede medirse desde el suelo terminado de la habitación en lugar de desde el nivel: **el suelo terminado de la habitación** en sus propiedades. Su altura queda entonces referida al suelo de la habitación, igual que la **Altura** de las paredes de un acabado de habitación, de modo que en una habitación elevada por su **Desfase de base** ambos leen desde el mismo suelo.

Una habitación puede tomar su falso techo como techo propio (su altura libre bajo falso techo, su volumen y el acabado de sus paredes hasta el falso techo): ajuste **Techo** de la habitación a **el falso techo** ([Habitaciones](rooms.md#a-rooms-properties)).

**Mover o girar la retícula.** Por defecto, la retícula comienza a media celda del centro del contorno, para que los recortes de placa en los bordes salgan iguales. Para replantearla en otro punto sin tocar el contorno, seleccione el falso techo: en planta aparece un pinzamiento en el origen de la retícula (una esquina de sus celdas) y otro a una celda a lo largo de la retícula. Arrastre el primero y la retícula se desplaza con él; arrastre el segundo alrededor del primero y la retícula gira en torno a él. Sus propiedades guardan lo mismo en cifras: **Origen de la retícula X**, **Origen de la retícula Y** y **Giro de la retícula** (en grados, sumado a la rotación del tipo); **Centrar la retícula** devuelve el origen a su posición por defecto y **Retícula como la gira el tipo** elimina su giro propio. Cada cambio es un paso de deshacer, y las luminarias y difusores de aire permanecen en sus celdas.

![La retícula de un falso techo movida desde el pinzamiento de su origen, sin cambiar el contorno](shots/ceiling-grid-origin.webp)

Una vez dibujado, el falso techo no sigue a nada: si mueve un muro, mueva también las esquinas del falso techo.

## Tipos de falso techo

**Interiores → Tipos de falso techo** (o **Tipos de falso techo…** en las propiedades de un falso techo) lista los tipos del proyecto a la izquierda, indicando cuántos falsos techos usan cada uno. Elija uno para editarlo o empiece con **Nuevo techo de retícula** o **Nuevo techo de placa continua**. **Guardar tipo** actualiza a la vez todos los falsos techos de ese tipo; **Colocar con este** hace que las herramientas utilicen ese tipo a partir de ahora. Un proyecto recibe su primer tipo, un techo de retícula, al dibujar el primer falso techo.

![El cuadro de diálogo Tipos de falso techo: placas, perfilería y tirantes de un techo de retícula](shots/ceilings-types.webp)

El **Sistema** elige cómo se construye:

- **Placas sobre perfilería vista.** El predeterminado, **Techo de retícula 600×600**: placas registrables sobre una retícula de perfiles en T.
  - **Ancho de placa** y **Largo de placa** (600 × 600), **Espesor** (15 mm), **Material** y **Color** de la placa.
  - **Retícula**: el **Ancho visto** (24 mm) y el **Canto** (38 mm) de los perfiles en T, una **Rotación (°)** de toda la retícula, **Material de retícula** y **Color de retícula**. Los perfiles en T discurren en ambas direcciones por cada línea de celda, con un perfil angular alrededor del perímetro del falso techo.
  - **Tirantes hasta la estructura**, cada **Separación de tirantes** (1200 mm): varillas desde los perfiles en T hasta la parte superior de la planta.
- **Placa continua de yeso laminado.** El predeterminado, **Techo de placa continua**, es una sola placa con el contorno del falso techo, de 12,5 mm de espesor, sin retícula ni tirantes. Su ancho y largo de módulo siguen definiendo las celdas que usan los equipos.
  - Su **Espesor** llega hasta 1000 mm (antes se detenía en 100 mm), de modo que una placa gruesa o un aislamiento espeso caben en un solo falso techo.
  - **Capas** le da una composición multicapa en lugar de una sola placa: por ejemplo, aislamiento sobre la placa. Las capas se listan de arriba abajo, siendo la última la cara inferior del falso techo, cada una con su **Material**, **Espesor**, **Núcleo** (la capa portante del falso techo, la placa por defecto) y **Categoría**; **Capa** añade una arriba, las flechas desplazan una y la papelera elimina una. El **Total** es el espesor del falso techo, hasta 1000 mm. Cada capa es su propio cuerpo en 3D, se corta y raya según su material en las secciones y se mide por separado (superficie y volumen) en tablas de planificación y mediciones; el IFC recoge el conjunto de capas del tipo y el uso de cada falso techo. Desmarque **Capas** para volver a una sola placa.

**Colocación** (*Placed*) define a qué cota cuelga un falso techo nuevo del tipo al colocarlo: **Bajo la losa superior**, con su cara superior a una **Profundidad de la cámara** por debajo de la cara inferior del forjado (0: justo debajo), o a **Altura sin losa superior** (2700) sobre el nivel; o bien **Sobre el suelo acabado**, a su **Altura sobre el suelo acabado**, medida desde el suelo de la habitación en que se coloca. Una vez colocado, el falso techo conserva su altura: cámbiela en sus propiedades.

**En las celdas** elige los colores de las luminarias y los difusores de aire.

La retícula queda centrada en el falso techo, de modo que las placas recortadas en los bordes salen iguales en ambos lados. Gire la retícula con su **Rotación (°)** y las celdas girarán alrededor del centro del falso techo.

## Luminarias y difusores de aire

**Luminaria** y **Difusor de aire**, junto a las herramientas de falso techo, colocan uno en la celda en la que haga clic. Un equipo ocupa una celda completa: la placa desaparece allí, una luminaria llena la celda y un difusor es una placa con su cuello cuadrado. Una celda cortada por el borde del falso techo no admite equipos (Lapin lo avisa). Hacer clic con la otra herramienta sobre una celda que ya tiene un equipo lo sustituye.

Para rellenar un falso techo de una vez, selecciónelo y, bajo **Distribución** en sus propiedades, indique **Cada** *n* **celdas** y pulse **Luminarias** o **Difusores de aire**. Cada botón coloca un equipo de su clase cada *n* celdas enteras, en ambas direcciones, y sustituye a los de esa clase colocados antes. Las luminarias comienzan una celda hacia dentro desde la esquina y los difusores en la esquina, de modo que con el mismo *n* caen en celdas distintas. **Vaciar** retira todos los equipos.

El panel de propiedades cuenta las luminarias y los difusores de aire.

![Las propiedades de un falso techo: su tipo, altura y equipos](shots/ceiling-properties.webp)

![Falsos techos de retícula con luminarias y difusores de aire, en 3D](shots/ceilings-3d.webp)

Visto desde abajo en 3D, un falso techo de retícula de 600 × 1200 con una luminaria y un difusor cada tres celdas, y un falso techo de placa continua con luminarias en la habitación contigua:

![Un falso techo de retícula visto desde abajo, con luminarias y difusores](shots/ceilings-grid-3d.webp)

## En plantas

En una planta, un falso techo se dibuja como el contorno de lo que queda por encima del plano de corte, igual que otros elementos elevados, si el estilo de la vista muestra proyección superior (**Vista → Configuración de vista**). Para ver los falsos techos desde abajo, cambie **Visto desde** de la planta a **abajo (plano de techos)** en **Vista → Configuración de vista**: un plano de techos reflejado. Véase [Vistas](views.md).

**Seleccionar un falso techo en una planta.** En un plano de techos, un clic en cualquier punto dentro del contorno de un falso techo lo selecciona, no solo en su borde: lo que está cortado o dibujado encima (un muro, un pilar, el símbolo de una luminaria) tiene prioridad, y el área de una habitación o el forjado inferior va después del falso techo. En una planta de suelos el área del falso techo es lo último que toma un clic, de modo que hacer clic en una habitación selecciona la habitación; para elegir allí el falso techo, pulse <kbd>Tab</kbd> con el puntero encima (ilumina el siguiente elemento bajo el puntero, <kbd>Shift</kbd> <kbd>Tab</kbd> el anterior, y un clic selecciona el iluminado: véase [La interfaz](interface.md)).

![Los falsos techos en un plano de techos reflejado](shots/ceilings-plan.webp)

## Mediciones e IFC

Seleccione un falso techo y sus **Cantidades** listan:

- el **área bruta** y **neta** (la del contorno) y el espesor, como cantidades de revestimiento de IFC;
- el **perímetro**;
- las **placas enteras** (las celdas enteras de un techo de retícula, descontando las que ocupa un equipo; las placas cortadas no se cuentan);
- las **luminarias** y los **difusores de aire**.

**Construcción → Medición** suma los falsos techos por tipo, y el presupuesto los clasifica bajo acabados ([Tablas de planificación](schedules.md), [Costes](cost.md)).

En IFC un falso techo es un **IfcCovering** de tipo predefinido **CEILING**, de un **IfcCoveringType** (su tipo de falso techo), con sus placas, retícula, tirantes, luminarias y difusores como forma del revestimiento. Los equipos no son elementos IFC independientes.

El **acabado de techo** de una habitación ([Habitaciones](rooms.md)) es otra cosa: capas aplicadas bajo el forjado. Un falso techo es para un sistema colgado con equipos; utilice el acabado cuando solo haya un revestimiento continuo adherido.
