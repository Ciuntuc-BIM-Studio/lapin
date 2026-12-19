---
title: Comprobaciones IDS
order: 127
summary: Compruebe el modelo frente a un archivo IDS (buildingSMART IDS 1.0), los requisitos de información que entrega un cliente o un BIM manager; vea qué falla y dónde, convierta los fallos en observaciones, exporte un informe y haga que las comprobaciones se ejecuten antes de enviar una emisión al servidor CDE.
---

Un **IDS** (*Information Delivery Specification*, Especificación de Entrega de Información) es un pequeño archivo, `.ids`, que indica qué debe contener un modelo: qué clases y tipos, qué atributos, conjuntos de propiedades y valores, clasificaciones, materiales y qué forma parte de qué. Los clientes y los BIM managers los escriben con cualquier editor IDS; Lapin lee IDS 1.0, el estándar de buildingSMART, y comprueba el modelo frente a él.

Lapin comprueba el modelo **tal como lo escribe su exportación IFC**: lo que otra herramienta encontraría en el IFC que usted entrega. Se pueden solicitar los conjuntos de propiedades propios de Lapin (`Lapin_Intent`, `Lapin_Parameters`, sus propios conjuntos), los tipos, los conjuntos de capas y sus materiales, las clasificaciones que asignó y las plantas.

## Añadir un archivo IDS

Abra **Gestionar → IDS…** y haga clic en **Añadir archivo IDS…**. El archivo se guarda en el proyecto, de modo que viaja con el archivo `.lapin` y con los guardados en un servidor CDE. Añadirlo de nuevo (una versión más reciente con el mismo nombre de archivo) lo sustituye; el botón de la papelera lo elimina. Cada paso se puede deshacer.

Un archivo que no sea IDS 1.0 se rechaza, indicando cada problema y su línea: una versión de IFC desconocida, una propiedad con valor pero sin tipo de dato, un requisito opcional sin nada que comprobar, un valor que no es un número donde se pide un número o un patrón que no se puede leer.

## Ejecutar la comprobación

Haga clic en **Ejecutar la comprobación**. Cada especificación de cada archivo muestra:

- **Cumple**, **Falla** u **Omitida** (escrita para una versión de IFC distinta a la del modelo);
- a cuántos elementos se aplica y cuántos pasan la comprobación. Una especificación *obligatoria* (*required*) falla cuando no hay nada en el modelo a lo que se aplique; una *prohibida* (*prohibited*) falla cuando hay algún elemento.

![IDS: las especificaciones con su resultado, con una fallida abierta](shots/ids-results.webp)

Haga clic en una especificación para abrirla: su descripción, sus instrucciones, sus requisitos y cada fallo, con el elemento, lo que tiene y lo que necesita (por ejemplo *no Office_Data.Code — Office_Data.Code*). Haga clic en un fallo para seleccionar el elemento y verlo en 3D; **Seleccionar los elementos que fallan** los selecciona todos. En un modelo grande se listan los primeros fallos; **Más** muestra el resto.

La comprobación lee los valores tal como indica IDS: textos exactamente, números en metros, metros cuadrados y metros cúbicos sean cuales sean las unidades del modelo, con una tolerancia de una millonésima; **true** y **false** para sí y no. No modifica nada en el modelo.

## Observaciones y el informe

**Crear observaciones** crea una observación (una incidencia BCF) por cada especificación fallida, con sus elementos fallidos seleccionados y los fallos en su descripción, en un solo paso de deshacer. Volver a ejecutar la comprobación y crear las observaciones de nuevo actualiza las mismas observaciones en lugar de añadir otras nuevas. En un proyecto guardado en un servidor CDE, las observaciones pasan al servidor con **Sincronizar incidencias**, al instante cuando ha iniciado sesión.

**Informe (XLSX)** genera un libro de cálculo: un resumen, cada especificación y cada fallo con su GlobalId.

## Antes de que una emisión vaya al servidor CDE

Cuando el proyecto tiene archivos IDS, **Gestionar → Emitir… → En el servidor CDE** los ejecuta antes de **Enviar para aprobación** y lista lo que falla. Con el ajuste del proyecto activado (**Una especificación fallida detiene el envío**, en Gestionar → IDS…), el envío espera hasta que se corrijan los fallos o hasta que marque **Enviar a pesar de los fallos de IDS** y escriba el motivo: la nota acompaña al envío, para que el aprobador la lea. Lo mismo se aplica a **Crear ahora la etiqueta de emisión**. **Ejecutar antes de Enviar para aprobación** desactiva la comprobación para el proyecto.

En **Archivo → Colaborar → Colaborar… → Publicación**, la pestaña **IDS** es el mismo panel.

## Archivos IDS en el servidor CDE

Un servidor CDE puede guardar archivos IDS propios para un proyecto y comprobar frente a ellos el modelo de cada envío, teniendo en cuenta la aprobación lo que encuentre: consulte [IDS en el servidor](cde-server.md#ids-en-el-servidor). **Comprobar en el servidor**, en Gestionar → Emitir… → En el servidor CDE, los ejecuta sobre el guardado recién hecho antes de enviarlo. Los archivos guardados en el proyecto (este panel) y los del servidor son independientes, y solo se copian entre sí cuando usted lo solicita: **Traer los archivos IDS del servidor a este proyecto** (en este panel, para editores y propietarios, cuando el servidor del proyecto ofrece IDS) lista los archivos del servidor, cada uno como **Nuevo**, **Igual** o **Cambiado** (un archivo con ese nombre aquí pero con otro contenido); marque los que quiera y haga clic en **Copiar los archivos marcados**. Sustituir uno cambiado pide confirmación primero, y todos entran como un solo paso de deshacer. En sentido contrario, los propietarios usan **Poner los archivos IDS de este proyecto en el servidor** en Publicación → IDS en el servidor.

## Qué no comprueba IDS 1.0

IDS 1.0 no lee geometría, ni colisiones ni cálculos: para eso, use la [Detección de colisiones](clash.md) y las [comprobaciones antes de una emisión](cde.md). No se aplica la correspondencia de IFC2X3 entre clases de ocurrencia y tipos (Lapin escribe IFC4).
