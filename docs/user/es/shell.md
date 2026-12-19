---
title: Envolvente
order: 46.5
summary: Modele el volumen de un edificio una sola vez, por plantas, a partir de una parte paramétrica y en tres pasos (Forma, Habitaciones y Aspecto); divídalo en habitaciones con líneas que conservan sus referencias, nómbreselas con un clic, elija los muros entre ellas y véalo construirse en vivo en muros, forjados y habitaciones con los mismos identificadores cada vez.
---

La **envolvente** (*Anvelopă*) es el volumen del edificio antes de sus habitaciones: un contorno por planta, cortado de una parte paramétrica a la altura de corte de planta de cada nivel. Se guarda únicamente en el proyecto y nunca se escribe en IFC; los muros, forjados y habitaciones que construye son elementos ordinarios y se exportan como de costumbre.

El modo de edición tiene tres pasos: **Forma** (el volumen por plantas), **Habitaciones** (dividir, nombrar y unir habitaciones, y los muros entre ellas) y **Aspecto** (estilo y cubierta), con las comprobaciones mostradas siempre debajo; la casa se construye en vivo a medida que edita.

## Iniciar una envolvente

**Arquitectura → Habitación → Envolvente del edificio** (<kbd>AV</kbd>). La primera vez, Lapin crea una envolvente sobre la retícula del proyecto (desde su primer hasta su último eje en cada sentido; de 12 × 9 m cuando no hay retícula) y la abre en **modo de edición**.

El volumen es una parte paramétrica con un *Ancho* y una *Profundidad*, desde la planta baja hasta la coronación de la planta más alta. Su altura la da el proyecto: añada una planta, o haga una más alta o más baja, y la envolvente la sigue. No se copia nada.

## Modo de edición

El modo de edición funciona como el de Blender: edita el modelo abstracto (el esquema), y la casa lo sigue.

- La planta se atenúa y el contorno de la envolvente en la planta elegida se dibuja encima, con la planta inferior como un fantasma discontinuo. Aparece una pestaña propia en la cinta, **Envolvente**: los tres pasos, *Restablecer como abajo*, *Modelo construido*, **Listo** y **Cancelar**.
- **Tres pasos:** **Forma** (el volumen por plantas), **Habitaciones** (dividir las plantas en habitaciones, nombrarlas, elegir los muros entre ellas) y **Aspecto** (el estilo y la cubierta). Debajo, siempre visibles, las **comprobaciones**.
- **La casa sigue en vivo.** Un instante después de cada cambio, la casa se vuelve a construir a partir del esquema, con los mismos identificadores. **Lo que la envolvente construyó permanece oculto** mientras edita; **Modelo construido → Atenuar construido** lo muestra atenuado detrás del esquema, siguiendo cada cambio.
- **Listo** (en la cinta o en la barra sobre la planta, o <kbd>Tab</kbd>, <kbd>Esc</kbd>) sale del modo de edición y guarda todo lo que cambió como **un único paso de deshacer**. **Cancelar** deja la casa como estaba, con los mismos identificadores. Dentro del modo de edición, <kbd>Ctrl</kbd>+<kbd>Z</kbd> y <kbd>Ctrl</kbd>+<kbd>Y</kbd> retroceden y avanzan por sus cambios.

## Forma

**Mover un lado:** arrastre un lado del contorno. Se ajusta a los ejes de la retícula o, en su defecto, a pasos de 10 cm. O haga clic en el lado y escriba cuánto moverlo (positivo es hacia fuera). El movimiento se aplica solo a esa planta; mantenga pulsado <kbd>Shift</kbd> mientras arrastra, o pulse *Y superiores*, para aplicarlo también a todas las plantas de arriba.

**Mover parte de un lado:** haga clic con <kbd>Alt</kbd> en un lado donde deba dividirse (sobre un eje o, si no, a pasos de 10 cm), divídalo una vez más y arrastre el tramo entre los dos puntos: solo ese tramo se mueve, creando un retranqueo o saliente en la planta. *Lado completo* vuelve al lado entero.

![El lado sur dividido dos veces y su tramo central empujado hacia dentro 1,50 m: un escalón en la planta baja](shots/shell-step.webp)

**Como abajo:** una planta sin cambios propios toma los de la planta inferior (un icono de enlace en su pestaña). *Restablecer como abajo* devuelve el enlace a una planta. Donde una planta queda retranqueada, la cubierta que queda debajo se muestra en verde como **terraza**; donde sobresale por encima de la planta inferior, en rojo como **voladizo**.

**Añadir planta encima** (en el panel y en el grupo *Planta* de la pestaña Envolvente) crea una planta nueva sobre la más alta de la envolvente, con la misma altura que esta, y copia en ella la planta de debajo: su contorno como abajo (aún enlazado: si un lado se mueve abajo con *Y superiores*, también la mueve), sus líneas con sus referencias (a un eje, un desfase o un candado), sus habitaciones como habitaciones propias en las mismas áreas (la misma función, nombre y objetivo; sus identificadores terminan en `_2`, `_3`…, según el orden de la planta), los muros elegidos entre ellas y la **escalera**, que continúa hacia arriba: la casa se construye con una escalera desde la planta inferior que llega al vestíbulo copiado. Nombre las habitaciones nuevas como quiera; una línea movida en una sola planta se mueve únicamente en ella. Las dobles alturas y los requisitos no se copian. La planta recibe su nombre a partir de la inferior: *First floor* sobre *Ground floor*, *Second floor* sobre *First floor*, *Etaj 1* sobre *Parter*, *Etaj 3* sobre *Etaj 2*, *Level 4* sobre *Level 3*; un nombre sin ese patrón toma el nombre *New level above* del explorador del proyecto (*Level N*). El paso Habitaciones lista las habitaciones de la planta mostrada y las que aún no se han asignado, de modo que cada nombre aparece una sola vez. **Cancelar** la retira junto con el resto; **Listo** la conserva en el mismo paso de deshacer. *Quitar planta superior* retira la añadida en esta sesión.

![Añadir planta arriba: la planta baja copiada en una planta nueva, con su vestíbulo, sus habitaciones y la escalera que continúa hacia arriba](shots/shell-add-storey.webp)

**Distancias exactas:** un lado seleccionado muestra sus **cotas temporales** hasta el eje o la línea más cercanos a cada lado. Haga clic en un valor y escriba la distancia: el lado se mueve exactamente allí.

**Parámetros:** escriba un nuevo *Ancho* o *Profundidad*; sus cambios lo siguen. **Editar cuerpo…** abre el volumen en el **Editor de piezas** de Studio (su boceto, restricciones, pasos y parámetros). Un volumen guardado dentro de la envolvente pasa primero a ser una parte del proyecto (*Shell 1 body*), en un único paso de deshacer; *Finalizar parte* le devuelve a la envolvente, leída de nuevo desde la parte.

![El volumen de la envolvente en el Editor de partes: su boceto completamente restringido y sus parámetros](shots/shell-body-part.webp)

**En 3D** el volumen se dibuja por plantas, translúcido, con las líneas de las habitaciones como planos verticales y la planta que está editando más brillante. En *Forma* también ve el **propio volumen antes de cortarlo**, en gris azulado, con el corte de cada planta en rojo a su cota de corte en planta, que es donde se lee el contorno; una coronación inclinada se dibuja entera.

![El paso Forma en 3D: un volumen a dos aguas completo, con los cortes de las plantas en su interior a sus cotas de corte](shots/shell-source-3d.webp)

Arrastre una cara de fachada en 3D: se mueve según su normal únicamente en la banda de su planta, con el mismo ajuste que en planta (<kbd>Shift</kbd> al soltar: esta planta y todas las superiores). Haga clic con <kbd>Alt</kbd> en una cara para dividirla como en planta y arrastre solo una parte.

![La cara norte de la planta baja dividida dos veces en 3D y su tramo central tirado hacia fuera por separado](shots/shell-hand-3d.webp)

![La cara sur de la planta superior tirada hacia fuera 1,50 m en 3D: la planta resaltada y su voladizo indicado en el panel](shots/shell-3d.webp)

## Habitaciones

La planta se muestra como **habitaciones**: áreas coloreadas con su nombre, su superficie en esta planta y su objetivo con ✓ o ✗. Un área aún no asignada a una habitación aparece rayada en rojo y dice *sin nombre*.

- **Dividir una habitación:** dibuje una línea cruzándola. Cerca de un eje, la línea toma el eje; en cualquier otro lugar queda libre, en el módulo de 10 cm. Un extremo que termina sobre otra línea forma una **T**, así que una línea dibujada de muro a muro divide únicamente esa habitación. Un trazo a más de 15° respecto a ambos ejes dibuja una línea **diagonal**; una fachada inclinada produce áreas poligonales, que funcionan igual que las demás.
- **Nombrar un área:** haga clic en ella. Se abre allí un pequeño cuadro: su **función** (o *Escalera*, *Espacio exterior*), un **nombre** y una **superficie objetivo**; *Nombrar* crea la habitación. Sobre un área ya nombrada, el mismo cuadro cambia su habitación, *Quitar nombre* la libera y la lista de debajo asigna el área a otra habitación. En una planta superior, *Doble altura (hueco)* abre el área hacia la habitación de abajo (un hueco en el forjado, con una barandilla alrededor).
- **Unir áreas:** arrastre desde el interior de un área hacia otra: se convierten en una sola habitación, sin muro entre medias (dos áreas forman una L). Al unir dos áreas sin nombre se abre el cuadro de nombre para ambas. Mientras arrastra, Lapin muestra qué va a ocurrir: ambas áreas se iluminan con **Unir áreas** cuando el arrastre empezó dentro de un área y ahora está bien dentro de otra (incluso cerca de una línea), y se dibuja una línea cuando empezó sobre una línea o fuera del contorno. Mientras arrastra, Lapin muestra qué va a ocurrir: ambas áreas se iluminan con **Unir áreas** cuando el arrastre empezó dentro de un área y ahora está bien dentro de otra (incluso cerca de una línea), y una línea cuando empezó sobre una línea o fuera del contorno.
- **Mover una línea:** haga clic para seleccionarla y arrástrela: se ajusta a los ejes o, en su defecto, a 10 cm (sobre un eje conserva el eje y cambia su desfase). <kbd>Alt</kbd> mientras arrastra la desvincula; al soltarla sobre un eje queda ligada a él. *Eliminar línea* (en el panel o en el menú del límite) la retira.
- **Distancias exactas:** una línea seleccionada muestra sus **cotas temporales**, como hace Revit: hasta el eje, línea o fachada más cercanos a cada lado, elegidos automáticamente. Haga clic en un valor y escríbalo: la línea se mueve exactamente allí, sin redondear. El **candado** de una cota mantiene esa distancia de forma fija: la línea sigue ahora a ese eje, línea o fachada (*1,50 desde la línea del vestíbulo*, *0,90 desde la cara norte*), de modo que al moverlo se mueve también la línea. Una línea ligada a una fachada sigue a la propia fachada de cada planta, también donde una planta superior se retranquea. Haga clic en un candado cerrado para soltar la línea donde está. Un bucle (dos líneas que se siguen mutuamente) se rechaza y se indica por nombre. Si elimina una línea a la que siguen otras, estas permanecen donde están, medidas desde aquello a lo que aquella seguía.

![La línea del baño escrita a 1,37 de la línea del vestíbulo, con su candado cerrado: a partir de ahora sigue a la línea del vestíbulo](shots/shell-dims.webp)

![Una línea dibujada desde una línea hasta la fachada: se detiene allí, formando una T](shots/shell-split.webp)

![El cuadro de nombre sobre un área: su función, nombre y superficie objetivo, y las habitaciones a las que puede asignarse](shots/shell-name-box.webp)

![Habitaciones nombradas y unidas: el salón en dos áreas, cada habitación con su superficie y objetivo, un área aún sin nombrar rayada y los requisitos comprobados](shots/shell-rooms.webp)

**Los muros entre habitaciones.** Un clic en la línea entre dos habitaciones (o entre una habitación y el exterior) abre un pequeño menú: **Muro**, **Abierto (sin muro)**, **Vidrio** (un muro cortina) y **Barandilla**. Mantenga pulsado <kbd>Shift</kbd> para aplicar la elección a todo el límite entre las dos habitaciones. *Muro* es el muro que calcula Lapin: un muro de envolvente en el contorno exterior, estructural sobre un eje y tabique en el resto; *Tipo de muro* en el menú permite elegirlo manualmente. Un límite con una elección propia se dibuja con su estilo y un punto en el centro.

![El menú del límite en la planta primera: un tramo acristalado y, con Shift, todo el límite entre dos habitaciones](shots/shell-roles.webp)

![En una planta dividida por una línea diagonal, un tramo de ella acristalado](shots/shell-roles-cut.webp)

![Una fachada este inclinada, una línea a lo largo de x y una línea diagonal que se detiene en ella: tres áreas](shots/shell-cut.webp)

![El extremo de una línea diagonal soltado sobre el eje en x 6, y después su volumen desplazado medio metro](shots/shell-diagonal.webp)

![Construido: el muro inclinado, el tabique diagonal y una habitación por área](shots/shell-cut-built.webp)

Un **espacio exterior** (una terraza, una logia) queda fuera del contorno calefactado; los muros de envolvente lo rodean. El panel lista el programa: cada habitación con su color y su superficie en esta planta frente a su objetivo.

**Avanzado.** Por debajo, las líneas son **cuchillas** (cortes verticales a través del volumen) y las áreas están hechas de **celdas**. *Mostrar celdas y líneas* etiqueta cada celda con su ID (`2.A`: lo que limita su esquina suroeste, tal como la nombran las líneas `assign` de los cuadernos) y lista las cuchillas con sus referencias: un eje (`B`), un eje y un desfase (`B + 1.20`, sigue al eje), un valor de cuaderno (`B + hall_w`, Ejecutar todo la mueve) o libre (`5.40`). La referencia, el desfase o posición, las plantas y los extremos de una cuchilla seleccionada pueden escribirse allí; una cuchilla bloqueada con un candado muestra `k1 + 1.50` o `N face − 0.90`. Una posición fijada por un candado se mantiene exacta, fuera del módulo de 10 cm si hace falta, y las comprobaciones la listan como información. *Los ejes de la retícula cortan todas las plantas* (los ejes cortan cada planta por sí mismos), *Cuchillas nuevas en todas las plantas* y *Añadir una habitación al programa* (una habitación aún sin área) también están ahí.

![Una línea desfasada respecto al eje 2: la cota hasta su eje se muestra bajo la planta](shots/shell-knife-offset.webp)

![Mostrar celdas y líneas: los ID de las celdas y la lista de cuchillas con sus referencias](shots/shell-knives.webp)

Una vez que una habitación tiene celdas, la construcción coloca sus puertas y ventanas según su función, igual que hace la [distribución de espacios](space-layout.md). Una escalera en el programa se construye como escalera.

## Comprobaciones y Mejorar

Debajo de los pasos, siempre visibles, las **comprobaciones** indican ✓ o ✗ después de cada cambio: los requisitos, expresados en frases (*Cocina junto a Salón*), la superficie objetivo de cada habitación (neta, con un margen del 10 %), la escalera en el mismo lugar en todas las plantas, los mínimos orientativos de Lapin cuando una habitación no los alcanza, las áreas de la planta aún sin nombrar y, en un bajo cubierta, sus áreas por altura libre.

- **Añadir una exigencia…** elige dos habitaciones y su relación: junto a, abierto a, separado de, con puerta a, encima de, o orientado a un punto cardinal. La × junto a un requisito lo elimina. En **Avanzado**, los requisitos son las líneas de texto de [distribución de espacios](space-layout.md#requisitos) (`kitchen ~ living`, `bed1 facade S`, `bath over bath`, un ancho, una superficie).
- **Mejorar** propone mejores posiciones para las líneas dibujadas libres y las definidas por desfase, acercándose a los objetivos, anchos y proporciones de las habitaciones (una línea sobre un eje, con un valor de cuaderno y los lados del contorno se mantienen). Las líneas que se moverían se listan y se dibujan discontinuas en verde; *Aceptar* las conserva y *Descartar* las desecha.

## Bajo cubiertas, cubiertas y dobles alturas

**Bajo cubierta.** Cuando la coronación del volumen se inclina sobre una planta, la **altura libre** de cada celda se lee del volumen y las comprobaciones cuentan la superficie de la planta en tres franjas: a 2,20 m o más, entre 1,80 y 2,20 m, y por debajo de 1,80 m. Son valores orientativos de Lapin, no una normativa: escriba sus propios límites junto a ellos (la flecha restaura los de Lapin). La **superficie neta** de una habitación deja fuera la franja baja y cuenta íntegra la franja intermedia (regla orientativa de Lapin; la proporción de cada franja queda a su elección, de 0 a 1). Su etiqueta, las tablas y las cantidades IFC (`NetFloorArea`, y las franjas en `Lapin_SpaceClearHeightQuantities`) leen ese número. En Python: `.attic_counts(low=0, reduced=0.5)`.

![Un bajo cubierta bajo un volumen a dos aguas: las áreas por altura libre y el área oeste abierta como doble altura](shots/shell-attic.webp)

## Aspecto

**Cubierta.** Aspecto muestra la cubierta que proponen las caras inclinadas del volumen (a un agua, a dos aguas o a cuatro aguas, con su pendiente media); *Usar la cubierta del volumen* la escribe en las reglas de la envolvente y la casa la recibe en su última planta.

![La cubierta que propone el volumen](shots/shell-roof.webp)

**Estilo.** Los estilos son **tarjetas**, cada una con una imagen dibujada a partir de sus reglas: **Moderno**, **Tradicional** (bloques cerámicos enfoscados, cubierta a dos aguas, carpintería blanca), **Ladrillo** (ladrillo cara vista, cubierta a cuatro aguas, carpintería marrón oscuro) y los propios del proyecto; *Valores predeterminados de Lapin* construye sin ninguno. Haga clic en una tarjeta y la casa se construye con él. Debajo de la tarjeta elegida hay tres campos: **Espesor de muro** (los muros exteriores; un muro con capas las conserva y su núcleo absorbe la diferencia), **Cubierta** (plana con peto, a dos aguas, a cuatro aguas, ninguna) y **Color de las carpinterías** (ventanas y puertas exteriores). Al cambiar uno se guarda una copia propia del estilo en el proyecto, que prevalece sobre la de Lapin. Los valores que incluye Lapin son orientativos.

![El paso Aspecto: los estilos como tarjetas, Tradicional elegido con sus tres campos](shots/shell-style-cards.webp)

**Avanzado → Editar estilos…** muestra y modifica por completo las reglas de un estilo: tipos de muro por función, el forjado, puertas y ventanas por función, la escalera, los espacios exteriores y la cubierta.

![El cuadro de diálogo Estilos de distribución: el nombre de un estilo y sus reglas](shots/shell-styles.webp)

Las reglas se escriben como en la construcción de un cuaderno (véase [Scripts de Python](python.md)), por ejemplo:

```json
{ "types": { "shell": 0.38, "partition": 0.10 }, "slab": 0.2, "roof": { "kind": "hipped", "pitch": 35 } }
```

Las reglas propias de la envolvente prevalecen sobre las de su estilo, clave por clave. Una habitación puede llevar un estilo propio en su línea de programa (`living = room Living 25 style=glazed-south`).

**Moderno**, el estilo propio de Lapin (marcado como *integrado*), construye las mismas habitaciones como una vivienda contemporánea: cubierta plana tras un peto de 0,60 m, bloques térmicos de 380 mm con revoco claro, el salón acristalado de suelo a techo con ventanas panorámicas correderas hacia el sur, ventanas altas y estrechas en dormitorios y despachos, los muros exteriores de una doble altura en vidrio, las terrazas con barandillas de vidrio, una puerta de entrada de roble bajo una marquesina plana y carpintería antracita. Para cambiarlo, guárdelo en *Editar estilos…* (prevalece la copia del proyecto) o con otro nombre; en un cuaderno, `casa.style("Modern")`. Los tamaños y proporciones son orientativos.

![Una casa construida desde la envolvente en el estilo Moderno: cubierta plana tras un peto, salón acristalado hacia el jardín, doble altura acristalada y barandillas de vidrio en la terraza](shots/shell-modern.webp)

## En un cuaderno

Una **celda de distribución** de un cuaderno puede obtenerse de la envolvente. Su primera línea le da nombre y la celda contiene solo lo que añade: habitaciones, qué celdas ocupan, requisitos y funciones. Las cuchillas siguen siendo las de la envolvente.

```
shell: Shell 1
living  = room Living 50 "Living room"
kitchen = room Kitchen 25
assign L1 living: 1.A, 1.B
assign L1 kitchen: 2.A
need kitchen ~ living
```

`assign` nombra una planta (su nombre, o `L1`, `L2`… desde la planta más baja de la envolvente), una habitación y sus celdas. La celda se muestra en solo lectura; *Editar envolvente* junto a ella abre el modo de edición de la envolvente. Una cuchilla en un valor de cuaderno (`hall_w`) toma el número del cuaderno al Ejecutar todo. Construir la celda escribe sus habitaciones y requisitos en la envolvente y construye la envolvente, con los mismos identificadores: la envolvente es el enlace entre el proyecto y el cuaderno.

![Una celda de distribución de un cuaderno obtenida de la envolvente, con sus habitaciones dadas por líneas assign](shots/shell-notebook.webp)

En código, `style("Brick house", roof={"pitch": 30})` crea un estilo de proyecto con un cambio local, y `lapin.styles.save(name, rules)` guarda uno.

Las referencias y cotas de las líneas también están en Python: `body.knife("x", ref="k1", offset=1.5)` (a 1,50 de otra línea), `body.knife("y", ref="face:N", offset=-0.9)` (0,90 por dentro de la cara norte de cada planta), `body.dims("k2", "Ground floor")` (las cotas temporales como datos), `body.set_dim("k2", to="k1", value=1.37)`, `body.lock("k2", to="k1")` y `body.unlock("k2")`.

**Ver al script construirla.** En un cuaderno de Python, `body.show("knives")` (o `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) abre la envolvente en la ventana tal como la muestra el modo de edición, en ese paso y esa planta, y sigue acompañándola: cada edición que hacen las celdas siguientes se dibuja sola en planta, en 3D y en el panel. Los nombres antiguos de los pasos abren los nuevos: `body` abre Forma, `knives` Habitaciones con sus celdas y líneas visibles, `rooms` y `roles` Habitaciones, `style` y `roof` Aspecto. El panel indica *Siguiendo el script*; <kbd>Esc</kbd> o **Listo** sale sin aplicar nada. Si modifica la envolvente manualmente mientras la sigue, sus cambios se conservan y deja de seguir hasta que pulse Listo o Cancelar.

![La envolvente seguida mientras un script la corta: la cuchilla creada por el script dibujada por sí sola](shots/shell-show.webp)

![El paso Forma en 3D: el corte de cada planta en el volumen a su cota de corte y las cuchillas en cada planta](shots/shell-show-3d.webp)

## La casa construida

La envolvente construye muros sobre sus contornos y cuchillas (sobre un eje un muro estructural, en el resto un tabique), un forjado en cada planta y una habitación por celda, mediante la misma construcción que la [distribución de espacios](space-layout.md). Al volver a construir, cada elemento conserva su identificador; cuando nada ha cambiado, no se reconstruye nada.

![Construida: muros sobre el contorno y las cuchillas, una habitación por celda](shots/shell-built.webp)

**Un solo grupo, modificado a través de la envolvente.** Todo lo que construye la envolvente (muros, forjados, habitaciones, puertas, ventanas, escaleras, cubiertas, y el suelo y barandillas de una terraza) forma un único grupo con el nombre de la envolvente, el mismo grupo en cada construcción. Un clic en cualquiera de ellos selecciona el grupo; haga **doble clic** sobre él (o selecciónelo y pulse <kbd>Tab</kbd>, o vuelva a usar la herramienta) para volver al modo de edición. Sus elementos solo se modifican a través de la envolvente: mover, renombrar, cambiar de tipo o eliminar cualquiera de ellos se rechaza con un mensaje que indica adónde ir (doble clic en la casa o Descomponer). Clic derecho → **Editar grupo** sigue permitiendo seleccionarlos uno a uno para consultar sus propiedades; cada uno sabe para qué se construyó: un muro su cuchilla o lado, una habitación sus celdas. Una copia de cualquiera de ellos es un elemento normal suyo.

**Descomponer.** Clic derecho → **Descomponer** (o *Descomponer* en las propiedades del grupo) convierte sus elementos en elementos normales de Lapin sin vínculo con la envolvente, en un único paso de deshacer, previa confirmación. La envolvente permanece en el proyecto, sin construir: volver a construirla crea elementos nuevos en un grupo nuevo, así que mueva o elimine primero los descompuestos (quedarían donde van los nuevos). Eliminar la envolvente deja sus elementos libres del mismo modo. La exportación IFC siempre escribe los elementos de la envolvente como elementos normales: sin grupo y sin nada de la envolvente.

![El grupo de la envolvente seleccionado: Editar envolvente, Editar grupo y Descomponer en sus propiedades](shots/shell-group.webp)

**Proyectos anteriores.** Una envolvente construida antes de esta regla puede contener muros que haya movido a mano. La primera vez que abra su modo de edición, se incorporan tal como están: una cuchilla va exactamente adonde está su muro, un lado se empuja hasta su muro y un muro movido fuera de un eje, o cualquier otra cosa cambiada a mano, se mantiene tal como está. No se pregunta nada y la casa se construye igual.

## Qué falta todavía

- Mejorar (Ajustar) en una celda de distribución obtenida de una envolvente se rechaza: use Mejorar en el modo de edición de la envolvente o `.adjust()`.
- El menú de límites está disponible solo en planta; en 3D los límites se dibujan pero no se pueden pulsar.
- En 3D una cara se mueve únicamente en la banda de su propia planta (o con <kbd>Shift</kbd>, en esta planta y las superiores); no se arrastran a la vez las caras de varias plantas.

En Python, `lapin.shell.get("Shell 1")` lee los contornos, cuchillas y celdas por planta; `.knife("x", axis="B", offset=1.2)` añade una cuchilla, `.inputs(hall_w=1.5)` proporciona los valores del cuaderno, `.room("living", "Living", 28)` y `.assign("Ground floor", ["1.A", "1.B"], "living")` asignan celdas a una habitación, `.needs("kitchen ~ living")` fija los requisitos, `.build()` la construye y `lapin.layout_from_shell("Shell 1")` devuelve el texto de distribución de espacios desde el que construye la envolvente; véase [Scripts de Python](python.md).
