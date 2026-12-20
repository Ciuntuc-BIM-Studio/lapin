---
title: Escaleras mecánicas y pasillos rodantes
order: 44
summary: Escaleras mecánicas y pasillos rodantes entre dos plantas o a lo largo de una longitud, a partir de seis estilos con medidas orientativas según EN 115-1, con su celosía, foso, peldaños o paletas, balaustradas y pasamanos, las aberturas en los forjados, símbolos en planta con la flecha de dirección, una tabla e IFC.
---

## Colocar una unidad

**Arquitectura → Escalera mecánica** (<kbd>EK</kbd>) requiere dos clics en una planta: el extremo inferior de la escalera mecánica y después el sentido en que sube. Sube desde la planta del plano hasta la planta superior; su longitud resulta del desnivel y su inclinación, sea cual sea la distancia entre ambos clics. Un pasillo rodante horizontal tiene la longitud que separa los dos clics.

Mientras la herramienta está activa, la barra de la línea de comandos y el panel de propiedades muestran **el estilo** que coloca:

| Estilo | Ancho | Inclinación | Uso |
|---|---|---|---|
| Escalera mecánica 1000, 30° | peldaños de 1000 mm | 30° | dos personas por peldaño: tiendas, estaciones, aeropuertos |
| Escalera mecánica 800, 30° | peldaños de 800 mm | 30° | oficinas, comercios más pequeños |
| Escalera mecánica 600, 30° | peldaños de 600 mm | 30° | donde queda poco espacio |
| Escalera mecánica 1000, 35° | peldaños de 1000 mm | 35° | más empinada y corta, hasta 6 m de desnivel |
| Pasillo rodante 1000, horizontal | paletas de 1000 mm | 0° | aeropuertos y pasillos largos |
| Pasillo rodante inclinado 1000, 12° | paletas de 1000 mm | 12° | carritos entre dos plantas |

Todas las medidas son **orientativas**: prevalecen los datos del fabricante y la norma EN 115-1.

## Sus partes

Una escalera mecánica se construye desde su extremo inferior: una placa de embarque (1 m), sus peldaños horizontales (0,4 m cada uno, dos por defecto), la curva de transición hacia la inclinación, el tramo inclinado (el desnivel dividido por la tangente de su inclinación) y lo mismo en la parte superior. Bajo los peldaños discurre la celosía portante, con su extremo inferior en un foso bajo el suelo; a los lados de los peldaños van los faldones y zócalos, y sobre ellos las balaustradas (de vidrio o metal) con sus pasamanos. Un pasillo rodante tiene paletas sin escalones.

![Una escalera mecánica en 3D, subiendo a la planta primera a través de su abertura](shots/escalator-3d.webp)

Los forjados se abren automáticamente para ella: el forjado inferior para su foso y el superior allí donde dejaría menos de 2,30 m de altura libre sobre los peldaños. Al moverla, girarla, copiarla o modificarla, las aberturas la siguen; un forjado dibujado después se abre con **Aberturas en forjados** en sus propiedades (o **Arquitectura → Huecos de conducto**).

## En los planos

![Una escalera mecánica en la planta de su nivel inferior: los peldaños hasta el corte, la línea de rotura, el resto en proyección y la flecha](shots/escalator-plan.webp)

La planta de su nivel inferior dibuja los peldaños hasta el plano de corte de la planta, una línea de rotura, el resto en proyección superior y la flecha en el sentido de marcha (con un pequeño círculo en la cola). La planta del nivel superior dibuja la parte visible a través de la abertura del forjado hasta el desembarco superior, con su flecha. Las secciones y los alzados dibujan su cuerpo completo: la celosía, los peldaños, las balaustradas y los pasamanos.

![La misma escalera mecánica en la planta del nivel superior](shots/escalator-plan-upper.webp)

## Sus propiedades, tabla e IFC

![Las propiedades de una escalera mecánica: su estilo, plantas, perfil y medidas](shots/escalator-properties.webp)

Selecciónela para cambiar su estilo, su planta inferior y la planta a la que sube (o **Ninguna: su propio desnivel**, escribiendo el desnivel en sus campos). Encima de sus medidas se dibuja su perfil longitudinal: el desnivel, la longitud y anchura totales, la inclinación, el ancho de peldaño o paleta, la capacidad en personas por hora (tabla de EN 115-1, orientativa) y los peldaños en el tramo inclinado. Debajo se indican las exigencias de EN 115-1: 35° solo hasta 6 m de desnivel y 0,5 m/s, tres peldaños horizontales por encima de 0,5 m/s o de 6 m de desnivel, 0,75 m/s como máximo, y un pasillo inclinado de más de 6° a 0,5 m/s como máximo.

Sus campos siguen debajo: inclinación, ancho de peldaño o paleta, peldaños horizontales en cada desembarco, sentido (subida o bajada), balaustrada, altura de pasamanos, canto de celosía, profundidad de foso, desnivel propio, longitud de un pasillo horizontal y velocidad. Arrastre el pinzamiento del extremo inferior para moverla y el pinzamiento a lo largo de ella para girarla.

**Arquitectura → Tabla de escaleras mecánicas** lista cada escalera mecánica y pasillo rodante con su clase, ancho, inclinación, desnivel, longitud, velocidad, capacidad y plantas.

Cada una tiene un tipo creado a partir de su clase, ancho e inclinación (Escalera mecánica 1000, 30°), compartido por todas las iguales, de modo que una partida de precio puesta en el tipo da precio a todas. En IFC es un **IfcTransportElement** con el tipo predefinido **ESCALATOR** o **MOVINGWALKWAY**, de un **IfcTransportElementType**, con **Pset_TransportElementCommon**; las aberturas de los forjados son IfcOpeningElements de las losas. Lapin vuelve a leer su propio archivo como una escalera mecánica nativa.
