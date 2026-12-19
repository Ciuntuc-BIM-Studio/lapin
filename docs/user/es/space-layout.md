---
title: Distribución de espacios
order: 46
summary: Esboce las habitaciones de una casa sobre los ejes de la estructura con cortes, bloques y un pincel, compruébelas frente a sus requisitos, ajústelas hacia sus superficies objetivo y construya muros, forjados, habitaciones, puertas, ventanas, la escalera y la cubierta en un solo paso.
---

Una distribución de espacios es la planta de una casa antes de que exista ningún muro: los ejes de la estructura, las habitaciones que quiere con sus superficies objetivo y el contorno de cada planta cortado en habitaciones. La dibuja a grandes rasgos, como con bloques; Lapin lee qué toca con qué, la comprueba frente a sus requisitos, la ajusta cuando lo pide y la construye. La distribución se guarda como un texto breve, el mismo en la herramienta de planta y en una celda de distribución de un cuaderno, para que un modelo de IA local pueda escribirle una primera propuesta.

Funciona en dos lugares:

- **Arquitectura → Distribución de espacios** (<kbd>SY</kbd>) en una vista en planta, para dibujar con el ratón;
- una **celda de distribución** del cuaderno de Python, donde el mismo dibujo aparece bajo su texto, junto a cálculos y código (véase [Scripts de Python](python.md#space-layout-cells)).

## Dibujar las habitaciones

**Arquitectura → Distribución de espacios** atenúa la planta y coloca los controles de la distribución en lugar de Propiedades; **Listo** (o <kbd>Esc</kbd>) sale de ella. **Nueva distribución** parte de tres crujías por dos (ejes A–D, 1–3), el programa de una casa pequeña y la planta baja como una sola habitación por cortar. Cada gesto es un paso que **Deshacer** revierte.

![La herramienta de distribución de espacios: una casa de dos plantas sobre sus ejes, el programa y los requisitos al lado](shots/space-layout-tool.webp)

- **Cortar**: dibuje una línea que cruce una habitación. Se ajusta al eje más cercano o al módulo de 10 cm y divide la habitación; la parte menor pasa a ser la habitación elegida en el programa (elija *Cocina* y recórtela del salón) o una habitación nueva.
- **Organizar**: arrastre una línea entre dos habitaciones para moverla (una crece, la otra se encoge y se detiene donde empieza una tercera habitación); arrastre una habitación sobre otra de tamaño similar para intercambiarlas; haga clic en una habitación para seleccionarla.
- **Pintar** y **Borrar**: pincele cuadrados de 0,30 a 1,20 m dentro de la habitación seleccionada o fuera de toda habitación, para formas en L y en T.
- **Colocar**: el botón cuadrado junto a una entrada del programa coloca su bloque, dimensionado según su superficie objetivo, en las celdas libres donde haga clic; sus lados se ajustan a un eje o a la línea de una habitación cercana. Una terraza junto a la casa se coloca así.
- **Bloquear**: el candado mantiene una habitación donde está: ningún gesto la mueve, ni tampoco Ajustar.
- **Plantas**: una pestaña por planta; **+ Planta** añade una encima con la escalera donde está y el resto como una única habitación por cortar. La planta inferior se muestra como un fantasma discontinuo, para alinear baños y muros. La escalera es un único bloque a través de todas las plantas: movida en una, se mueve en todas.

![La planta superior dibujada sobre el fantasma de la planta baja; la terraza es un espacio exterior](shots/space-layout-storeys.webp)

## Líneas y sus funciones

Las líneas entre habitaciones son las líneas de referencia de los muros. Cada tramo de línea tiene una función, que la construcción convierte en un elemento:

| Función | Dibujada | Se convierte en |
|---|---|---|
| Muro de envolvente | gruesa, negra | un muro exterior, con su aislamiento hacia fuera |
| Estructural | gruesa, gris | un muro portante interior |
| Tabique | fina | un tabique |
| Abierto | punteada | sin muro: una línea de separación de habitaciones (cocina y salón) |
| Acristalado | doble, azul | un muro cortina |
| Barandilla | con trazos cortos | una barandilla |

Por defecto, el contorno del edificio (su **silueta**) es muro de envolvente, una línea sobre un eje es estructural y las demás son tabiques. **Líneas** pinta las excepciones: elija una función y haga clic en una línea (con <kbd>Shift</kbd>, todo el límite entre sus dos habitaciones); *Desde el código* le devuelve su valor predeterminado.

## Requisitos

Debajo del programa, **Requisitos** lista lo que la planta debe cumplir, ✓ cumplido o ✗ no, indicando por qué, después de cada gesto. Pase el cursor sobre uno para iluminar sus habitaciones en el dibujo.

![Un requisito señalado: el baño de arriba encima del aseo con ducha de abajo](shots/space-layout-checks.webp)

La lista recoge las líneas `need` del texto de la distribución (una cocina abierta al salón, un dormitorio con puerta al vestíbulo, el salón orientado al sur, el baño encima del de abajo, un ancho mínimo, un intervalo de superficie: véase [Scripts de Python](python.md#requirements-what-the-layout-must-meet)), la superficie objetivo de cada habitación (cumplida con un margen del 10 %, medida **neta**, por dentro de los muros), la escalera en el mismo sitio en todas las plantas y, marcados como *orientativo*, los tamaños en los que una habitación queda por debajo de los mínimos aproximados de Lapin: son solo avisos, nunca una normativa. Cuando la distribución tiene líneas `brief` (un prompt de cuaderno las escribe: véase [más abajo](#el-encargo-comprobado)), la lista empieza con las comprobaciones del encargo, etiquetadas *encargo*.

## Ajustar

**Ajustar** endereza un dibujo aproximado. Mueve las líneas hacia la superficie neta objetivo de cada habitación, conservando qué toca con qué: los muros sobre ejes siguen en sus ejes, las demás líneas pasan a pasos de 10 cm, las habitaciones conservan un ancho mínimo y una proporción razonables y el ancho de una puerta en su muro con el vestíbulo, y las habitaciones bloqueadas no se mueven. La propuesta se dibuja en naranja discontinuo sobre su distribución, con las líneas que se mueven más gruesas, indicando qué no pudo cumplirse y por qué. **Aceptar** la escribe en la distribución; **Descartar** la deja como estaba.

Ajustar también busca cumplir los **requisitos** que pueden resolverse moviendo líneas: los 0,90 m de una puerta entre dos habitaciones (`need wc door hall`), un ancho mínimo (leído en cada tramo de una habitación en L, de modo que un brazo estrecho también se ensancha), un intervalo de superficie, una proporción, un lado compartido lo bastante largo como para ser útil, un lado de fachada, una habitación mantenida sobre la de abajo; y el objetivo de cada habitación dentro del 10 % y los mínimos orientativos de Lapin. Bajo la propuesta indica cuántos requisitos fallan tal como está dibujada y con la propuesta, cuáles corrige y, para cada uno que no puede cumplir, por qué: **Necesita un corte distinto** (dos habitaciones que no deberían tocarse, o que deberían y no lo hacen, o una habitación sin ningún lado en la fachada pedida: mover líneas conserva qué toca con qué, así que vuelva a cortar o mueva un bloque), **Necesita otra función en un lado** (una línea `edge` lo da) o **Sujeto por los demás requisitos**. Un requisito que ya se cumple tal como está dibujado nunca se rompe con la propuesta.

![Propuesta de Ajustar sobre la planta baja: la línea entre la cocina y el salón movida hacia sus objetivos](shots/space-layout-adjust.webp)

## Construir

**Construir** crea la casa en un solo paso de deshacer:

- los muros según su función, con su eje sobre las líneas de la distribución y los muros exteriores mirando hacia fuera;
- un forjado en cada planta sobre el contorno de la envolvente, con el hueco de la escalera;
- las habitaciones dentro de sus muros, con sus nombres y funciones;
- la escalera en su bloque, desde su planta hasta la siguiente: recta en un bloque largo y estrecho, de dos tramos en caso contrario;
- las puertas y ventanas según la función de cada habitación, como las [puertas y ventanas propias de la habitación](rooms.md#doors-and-windows-from-the-room): un dormitorio una puerta al vestíbulo y ventanas en sus muros exteriores hasta alcanzar un octavo de su suelo, un salón ventanas en sus fachadas, un baño una puerta estrecha y una ventana pequeña alta, el vestíbulo la entrada;
- los espacios exteriores (una terraza, una logia, un balcón, un porche) como [espacios exteriores](rooms.md#outdoor-spaces), con su propio suelo y un peto o barandilla en sus lados abiertos;
- la cubierta, elegida junto a Construir (*Sin cubierta*, a cuatro aguas, a dos aguas, a un agua o plana), sobre el contorno de la planta superior.

![La casa construida: muros, forjados, habitaciones, puertas, ventanas, la escalera y la terraza](shots/space-layout-built.webp)

Cambie la distribución y pulse **Construir** de nuevo: la casa se reconstruye y sus elementos conservan sus identificadores, de modo que se mantienen las tablas, etiquetas y vínculos a ellos. Una puerta que haya movido o invertido a mano permanece donde la dejó.

![La misma casa en 3D, bajo su cubierta a cuatro aguas](shots/space-layout-3d.webp)

Las proporciones, alturas y composiciones constructivas que usa la construcción son orientativas: compruébelas frente a su propia normativa. Desde un cuaderno, la construcción toma reglas (tipos y espesores de muro, qué habitación recibe qué puerta o ventana, el lado de la entrada, la forma de la escalera, el peto y la pendiente de la terraza, la pendiente y el alero de la cubierta): véase [Scripts de Python](python.md#space-layout-cells).

## En un cuaderno: de un encargo a una casa

El cuaderno de ejemplo `python/examples/house_p1e.py` recorre todo el camino para planta baja, una planta y cubierta (P+1E):

1. una celda de **cálculo** con las luces de los ejes, la altura de planta y los espesores de los muros;
2. una celda de **prompt** con el encargo; **Generar** pide a un modelo local de Ollama una celda de distribución y una celda que la construye (`gemma4:12b` escribió las mejores distribuciones en nuestras pruebas);
3. la celda de **distribución**: el programa, los requisitos y el árbol de cortes de cada planta, dibujado debajo con las mismas herramientas que la herramienta de planta;
4. **Ajustar**, en la celda o en código;
5. la **construcción** con sus reglas;
6. una celda de **resultado** con las superficies netas frente a sus objetivos, el acristalamiento de cada habitación y los requisitos, guardada con el proyecto.

### El encargo, comprobado

Un modelo local pequeño puede escribir una distribución que se lee bien y aun así ignorar el encargo: los dormitorios abajo, sin escalera, o una habitación tomada del propio ejemplo de Lapin. Por eso, antes de escribir la distribución, el modelo resume el encargo en unas pocas líneas `brief`, una por planta, y Lapin comprueba la distribución frente a ellas:

```
brief P: living, kitchen, bath, hall, stair
brief E: 2 bedroom, bath, hall, stair, terrace
```

Cada elemento es un recuento (cuando hay más de uno), la función de una habitación (living, kitchen, dining, bedroom, bath, wc, hall, storage, office, technical, stair, terrace…) y, cuando el encargo da una, una superficie en m². Donde el encargo indica claramente un número (P+1E, una casa de una sola planta, tres dormitorios, *trei dormitoare*), Lapin corrige el resumen con él, y añade la escalera y un vestíbulo a todas las plantas de una casa de varias alturas. Las líneas van al principio de la celda de distribución, donde se leen y editan como cualquier otra línea.

La lista de requisitos empieza entonces con las comprobaciones del encargo, etiquetadas *encargo*: las plantas, cada habitación que pide el encargo en su planta (y su superficie neta dentro del 15 % cuando el encargo da una), nada en una planta que el encargo no haya pedido (salvo vestíbulos), y la escalera en todas las plantas. Pase el cursor sobre una para iluminar las habitaciones a las que se refiere. Cuando la distribución del modelo no las cumple, Lapin se lo vuelve a pedir una vez más, indicándole qué pedía el encargo y qué tiene la distribución ("the brief asks for 2 bedroom on E; the layout has none there; on P: bed1, bed2"), y conserva la respuesta que falla menos. Los modelos pequeños aún fallan algunas: corrija los árboles de cortes a mano, o escriba debajo un prompt que pida corregir las comprobaciones que fallan.

![La celda de distribución del ejemplo: la planta baja dibujada bajo su texto y los requisitos cumplidos](shots/space-layout-cell.webp)

Cambie un eje o un espesor en el cálculo, **Ejecutar todo**, y la casa lo sigue, conservando sus identificadores.

![La celda de resultado: superficies netas frente a sus objetivos, acristalamiento y requisitos](shots/space-layout-result.webp)
