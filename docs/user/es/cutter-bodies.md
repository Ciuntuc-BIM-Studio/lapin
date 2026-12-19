---
title: Cuerpos cortadores
order: 88
summary: Un cortador es un cuerpo negativo que taladra, ranura o entalla las demás piezas de su conjunto, igual que una puerta corta su muro. Una balda regulable insertada en un mueble taladra sus propios orificios de soporte, y estos siguen las medidas del mueble.
---

## Qué es un cortador

Un **cortador** es un cuerpo que sustrae material. Corta las demás piezas de **su conjunto**, que es el grupo en el que está (una instancia de componente es también un grupo). Solo corta las piezas a las que alcanza y nunca nada fuera de su grupo. Una puerta corta del mismo modo su hueco en su muro.

- Una pieza puede tener **cuerpos cortadores**: taladros para soportes de balda, una ranura para una trasera, una entalla, un cajeado para una cazoleta de bisagra.
- Un sólido de Studio completo o una pieza colocada puede convertirse en cortador desde sus Propiedades.
- El corte se recalcula cada vez que algo cambia. Mueva el mueble, cambie su altura o el espesor de sus tableros, o elimine el cortador, y los tableros lo siguen. Los tableros conservan su identidad (sus GlobalId).
- Un cortador se dibuja como un **fantasma**: sus aristas naranjas, sin caras, visibles a través de los tableros que corta en cualquier calidad de visualización. **Vista → Cortadores** oculta los fantasmas en 3D y vuelve a mostrarlos; ocultos siguen cortando, y no se elimina nada. No se cuenta en mediciones, colisiones ni peso del modelo, y no se exporta como elemento.

## Las piezas de mueble de Lapin

La Biblioteca incluye tres piezas y un kit listos para usar. Sus medidas son orientativas (el sistema de 32 mm: taladros de 5 mm de diámetro y 12 mm de profundidad, a 37 mm de los cantos delantero y trasero, separados 32 mm entre sí). Cámbielas a las suyas.

| Pieza | Qué es |
|---|---|
| **Casco de armario** (*Cabinet carcass*) | Dos costados, una base y una tapa entre ambos, y una trasera encajada entre los costados. Ancho, fondo, altura, espesor de tablero y espesor de trasera son parámetros. |
| **Taladros para soportes de balda** (*Shelf pin holes*) | Un cortador: dos filas de taladros en cada costado del casco en que se inserta, desde la altura del primer taladro hasta el último bajo la tapa, a cada paso de taladro. |
| **Balda regulable** (*Adjustable shelf*) | Una balda sobre cuatro soportes entre los costados, con sus taladros: las filas completas de 32 mm o solo sus cuatro propios. |
| **Armario con balda regulable** (*Cabinet with adjustable shelf*) | Un kit: el casco colocado ya con una balda regulable insertada. |

Los taladros y la balda regulable **siguen al casco**: su ancho, fondo, altura y espesor de tablero son los del casco, así que los taladros quedan siempre en los costados, sea cual sea el tamaño del mueble.

## Un armario con balda regulable, paso a paso

1. Abra la pestaña **Biblioteca** del explorador del proyecto, elija **De las bibliotecas** y escriba `shelf` en el cuadro de búsqueda (o elija el origen **Lapin**).

   ![Las piezas de mueble de Lapin en la Biblioteca](shots/cutter-library.webp)

2. Pulse el botón de chincheta (**Colocar**) en **Cabinet with adjustable shelf**. Lapin añade el casco y la balda al proyecto y pone el casco en su cursor. **R** lo gira un cuarto de vuelta y **M** lo refleja.
3. Haga clic en la planta (o en el suelo en 3D) donde va la esquina delantera izquierda del mueble. El casco se coloca con su balda insertada, en un solo paso. Pulse **Ctrl+Z** una vez para retirar ambos.
4. Obsérvelo en 3D. Los taladros suben por la cara interior de ambos costados y la balda apoya en el taladro más cercano a su altura. Los taladros se perforan solo en los costados, nunca en la base, la tapa ni la trasera.

   ![El armario con su balda regulable: los taladros perforados en ambos costados](shots/cutter-cabinet.webp)

   De cerca, cada taladro está recortado en el costado, con el fantasma naranja del cortador alrededor:

   ![Los taladros en el costado derecho, de cerca](shots/cutter-holes.webp)

   ![Los taladros en el costado izquierdo, de cerca](shots/cutter-holes-left.webp)

5. Seleccione el casco y cambie su **Altura** (H) o su **Espesor de tablero** (T) en Propiedades. Las filas de taladros crecen o se acortan con la altura y se desplazan con las caras interiores de los costados. La balda se estrecha a medida que los costados se hacen más gruesos.

   ![El mismo armario más alto, con tableros más gruesos: los taladros lo siguieron](shots/cutter-cabinet-taller.webp)

6. Seleccione la balda (haga doble clic en el armario para abrir su grupo y luego clic en la balda). Sus Propiedades muestran **Altura de balda**. Con filas completas, la balda salta al taladro más cercano, de 32 en 32 mm. Desactive **Filas completas (sistema 32 mm)** para taladrar únicamente los cuatro orificios bajo la balda.

   ![Las Propiedades de la balda: su sección Cortador, qué corta y qué sigue](shots/cutter-properties.webp)

## Insertar una balda o taladros en un armario

Un inserto es una pieza con un cuerpo cortador o una pieza que sigue a un casco. Entra en un armario igual que una puerta entra en un muro:

1. En la Biblioteca, pulse **Colocar** en **Adjustable shelf** (o **Shelf pin holes**).
2. Haga clic **dentro** del contorno del armario en planta. La balda toma la posición, giro y medidas del armario, se une a su grupo y perfora sus taladros. Un clic fuera de todo armario la coloca suelta, y Lapin le avisa de ello.

Añada tantas baldas como quiera: cada una taladra sus propios orificios. Para pasar una balda ya colocada a otro armario, use **Insertar en** en sus Propiedades.

## La sección Cortador en Propiedades

Todo sólido de Studio y toda pieza colocada tiene una sección **Cuerpo de corte**:

- **Convertir en cuerpo de corte** / **Corta su conjunto**: el objeto entero pasa a ser cortador o deja de serlo. Una pieza cuyos cuerpos son cortadores indica *Los cuerpos cortadores de su pieza cortan su conjunto*.
- **Conjunto**: el grupo en el que corta y cuántas piezas tiene el grupo.
- **Corta**: lo que corta ahora. **Cortado por**: en una pieza cortada, sus cortadores, cada uno con un botón para seleccionarlo.
- **Solo**: las piezas del conjunto que puede cortar. Sin nada marcado, corta todo lo que alcanza.
- **Cuerpos llamados**: una palabra que deben contener en su nombre, en el de su pieza, en el de su material o en su clase los cuerpos que corte. Los taladros de Lapin cortan solo los cuerpos llamados *side*.
- **Sigue**: los valores que un inserto toma de su casco.
- **Insertar en**: los cascos en los que puede entrar este inserto.

## Sus propios cortadores

En el **Editor de piezas**, cualquier cuerpo puede ser un cortador. Elija **Operación: Cortador (corta el conjunto)** al extruirlo, revolucionarlo, barrerlo o solevarlo. El explorador lo marca como *Cortador*, y el volumen propio de la pieza no lo contabiliza. Los pasos operan sobre él como sobre cualquier otro cuerpo. Los taladros de Lapin son un único círculo extruido como cortador y luego repetido en matriz hacia arriba por el costado, hacia el otro costado y hacia la fila trasera.

Para hacer que un inserto siga a su casco, abra el menú **⋯** de un parámetro y active **Sigue al conjunto**. Dele al parámetro la misma clave que la del parámetro del casco (W, D, H, T). Cuando la pieza colocada está dentro de un grupo, toma ese valor de la primera pieza colocada del grupo que no sigue a nada. Un valor que usted escriba directamente en la pieza colocada prevalece.

Los sólidos ordinarios de Studio también sirven. Dibuje un cilindro, agrúpelo con los tableros que debe taladrar y marque **Convertir en cuerpo de corte**.

## En IFC

Cada pieza cortada por un cortador se escribe entera. Cada corte se convierte en un **IfcOpeningElement** que vacía la pieza (IfcRelVoidsElement), igual que un muro queda vaciado por el hueco de su puerta. Su GlobalId es el mismo en cada exportación. El propio cortador no se escribe. Una balda con taladros de soporte se escribe únicamente como su tablero.

## Límites

- Solo se cortan sólidos de Studio y piezas colocadas: los muros, los forjados y el mobiliario de cocina de Interiores no se cortan.
- Los grupos no se anidan, así que un inserto se une al grupo del casco en lugar de conservar un grupo propio.
- Mover solo el casco, dentro de su grupo, deja las baldas donde estaban. Mueva el grupo completo.
- El fantasma de una pieza que tiene un cuerpo propio (los taladros de la balda) aún no puede ocultarse por separado: Vista → Cortadores oculta todos los fantasmas de cortadores a la vez.
