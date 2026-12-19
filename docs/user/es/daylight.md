---
title: Estudios de iluminación natural
order: 58.5
summary: Horas de sol, factor de luz diurna e iluminancia en sus habitaciones y en las caras que elija, calculados por el motor de Lapin, dibujados en plantas y láminas, mostrados en 3D, listados por habitación y exportados como CSV. Cifras orientativas de diseño.
---

**Vista → Estudios de iluminación natural** calcula cuánto sol y cuánta luz natural reciben sus habitaciones. Un estudio extiende una rejilla de celdas sobre el plano de trabajo de cada habitación (por defecto a 0,70 m sobre el suelo) y sobre las caras de los elementos que elija (un terreno, una fachada, una cubierta), y luego lanza rayos desde cada celda hacia el modelo: muros, forjados, cubiertas, los marcos de las ventanas, los edificios vecinos y el terreno. El vidrio deja pasar la luz según su transmitancia visible.

Las cifras son **cifras orientativas de diseño**, útiles para comparar opciones en fases tempranas: un cielo y un sol geométricos, un rebote en el exterior y una reflexión media dentro de cada habitación. No son una simulación de cumplimiento normativo (Radiance y herramientas similares modelan la luz en detalle).

![Un estudio de factor de luz diurna y sus habitaciones](shots/daylight-dialog.webp)

## Crear un estudio

Elija un preajuste en **Nuevo estudio…**; cada uno rellena lo que calcula, el día y un objetivo, todo ello modificable:

- **Orden MS 119/2014, art. 3**: al menos 1 hora y media de sol en las habitaciones habitables en el solsticio de invierno;
- **SR EN 17037, exposición solar (mínima)**: 1,5 horas en un día entre el 1 de febrero y el 21 de marzo;
- **Factor de luz diurna del 2 %** en la mitad de cada habitación;
- **SR EN 17037, iluminancia (mínima)**: 300 lx en la mitad de la habitación durante la mitad de las horas de luz diurna, en un día despejado.

Estos valores son los puntos de partida de los preajustes, marcados como orientativos: las normas aplicables a su proyecto y su método exacto de medición corresponden a su verificación y ajuste.

Después elija:

- **Calcula**: **Horas de sol** (horas de sol directo), **Factor de luz diurna** (% de la luz exterior bajo un cielo cubierto) o **Iluminancia** (lux bajo un cielo despejado, con sol).
- **Habitaciones**: todas las habitaciones del proyecto, todas las de una planta o las habitaciones seleccionadas. **Caras de → Usar la selección** añade las caras de los elementos seleccionados (orientadas hacia arriba o hacia los lados; las caras orientadas hacia abajo se omiten).
- **Día** y **Horas** (horas de sol e iluminancia), con un paso de 5, 10 o 15 minutos; cada muestra se sitúa en el centro de su paso. Las horas de sol también admiten un intervalo de días (**a**, **cada** n días): cada celda muestra entonces la media de horas diarias.
- **Rejilla**: 100, 250, 500 o 1000 mm. La rejilla parte del origen del proyecto, de modo que las rejillas de habitaciones contiguas quedan alineadas. Un estudio admite como máximo 80 000 celdas.
- **El vidrio bloquea el sol** (horas de sol): desactivado por defecto, para que el sol llegue a la habitación a través de sus ventanas.
- **Rayos** por celda (128, 256 o 512) y las **Reflectancias** de la habitación (techo 0,7, paredes 0,5, suelo 0,2 por defecto) para el factor de luz diurna y la iluminancia.
- **Objetivo**: una celda cumple cuando alcanza el valor (en iluminancia, durante la fracción de las horas de luz diurna que indique); una habitación cumple cuando lo alcanza la fracción de su superficie que fije (0: en cualquier punto de la habitación).

El sol es el del proyecto: Gestionar → **Ubicación** establece el lugar, y su huso horario y horario de verano lo siguen (sin lugar definido, Bucarest).

## Ejecutarlo

**Ejecutar** calcula el estudio. Un estudio grande tarda un rato: se muestra el progreso, y **Cancelar** lo detiene sin cambiar nada. Los resultados quedan en el proyecto; nada se recalcula por sí solo. Cuando cambia el modelo o el estudio, el diálogo indica que los resultados están **desactualizados**: vuelva a ejecutarlo.

Para cada habitación, la tabla muestra la **media**, el **mínimo** y el **máximo**, la **uniformidad** (mínimo ÷ media), la fracción de su superficie que alcanza el objetivo y si cumple. En un estudio de factor de luz diurna o de iluminancia, cada habitación muestra también su superficie acristalada (W), la transmitancia del vidrio (τ), su reflectancia media (R) y su componente reflejada internamente (IRC).

**Mostrar en 3D** colorea las celdas en la vista 3D, con la leyenda en una esquina: los diez colores de Ladybug del azul al rojo (horas de sol 0–7 h, factor de luz diurna 0–5 %, iluminancia 0–2000 lx), o verde y rojo cuando el estudio tiene un objetivo.

![El factor de luz diurna en 3D, con la cubierta oculta](shots/daylight-3d.webp)

## En plantas, láminas y tablas

Un estudio se dibuja en las plantas del nivel de sus habitaciones, sobre el suelo de cada habitación, con su leyenda y la media de cada habitación al lado; como lo dibuja el motor, una planta colocada en una lámina también lo imprime, incluido el PDF. Desmarque **El mapa en las plantas de sus habitaciones** para dejar un estudio fuera de las plantas; las plantas muestran el último estudio ejecutado.

![Horas de sol en el solsticio de invierno, en planta](shots/daylight-plan.webp)

La tabla **Iluminación natural por habitación** enumera cada habitación del último estudio ejecutado (o del estudio indicado en la tabla): las mismas cifras que el diálogo. **CSV** exporta cada celda: su número, habitación o elemento, coordenadas, normal, valor y, si hay objetivo, si cumple.

## Cómo se calcula

- **Horas de sol**: para cada instante de muestreo, un rayo desde la celda hacia el sol (hasta 1500 m), contabilizado cuando el sol está sobre el horizonte, no incide rasante sobre la cara de la celda y no queda bloqueado.
- **Factor de luz diurna**: los rayos de la celda se reparten por su semiesfera celeste (ponderados por el coseno) bajo el cielo cubierto estándar CIE, cuya luminancia crece del horizonte al cenit según (1 + 2 sin α) / 3. Un rayo que alcanza el cielo suma la luminancia de su porción; uno que alcanza el suelo bajo el horizonte suma la luz del suelo (reflectancia 0,2); uno que encuentra una superficie exterior suma su luz (reflectancia 0,2). El vidrio en el camino multiplica por su transmitancia visible. Los rayos que terminan dentro de la propia habitación de la celda se asignan a la **componente reflejada internamente**, calculada para toda la habitación mediante la fórmula split-flux del BRE: IRC = τ W / (A (1 − R)) × (39 Rfw + 5 Rcw), siendo W el área acristalada, A todas las superficies de la habitación, R su reflectancia media, Rfw la del suelo y la mitad inferior de las paredes, Rcw la del techo y la mitad superior de las paredes, y τ la transmitancia del acristalamiento.
- **Iluminancia**: los mismos rayos bajo el cielo despejado CIE de cada instante de muestreo, escalados a la luz difusa de cielo despejado, más el sol directo a través del vidrio y el sol reflejado en el suelo de la habitación (por la misma regla split-flux). El valor de una celda es su media durante las horas de luz diurna.

La **transmitancia luminosa visible** de un material es la propia de su vidrio: en **Materiales**, introduzca **Transmitancia luminosa (VLT)** según los datos del fabricante. Si falta, Lapin la toma del aspecto del material (vidrio claro: 0,70).
