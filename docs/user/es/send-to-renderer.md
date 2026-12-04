---
title: Enviar a Twinmotion o D5
order: 110.5
summary: Una escena de Twinmotion o D5 Render sigue al modelo: Lapin reescribe un archivo en cada guardado y el renderizador lo recarga con un clic, conservando sus materiales.
---

**Archivo → Exportar → Enviar al renderizador…** escribe el modelo en un archivo que lee un renderizador y mantiene ese archivo al día. Cada vez que guardas el proyecto, Lapin vuelve a escribir el archivo en el mismo lugar con el mismo nombre. En el renderizador pulsas un botón para recargarlo, y lo que preparaste allí (materiales, plantas, personas, luces) se queda.

- **Twinmotion** lee un archivo GLB. Funciona con Lapin tal como está.
- **D5 Render** lee un archivo FBX, que Lapin escribe mediante la **extensión FBX** gratuita. Sin ella, D5 aparece en gris en el diálogo; **Instalar desde la tienda** abre la extensión en Archivo → Extensiones…, y luego vuelves a enviar a D5.
- **Otro (GLB)** escribe el mismo GLB para cualquier otro programa que recargue un archivo (Blender, un visor web).

Enviar al renderizador solo funciona en la aplicación de escritorio: el navegador no tiene un archivo que pueda mantener al día. En el navegador, usa **Exportar 3D…** (consulta [Importar y exportar](import-export.md)).

![Enviar al renderizador, con Twinmotion elegido](shots/send-to-renderer.webp)

## Enviar el modelo

1. Guarda el proyecto una vez, para que el archivo tenga una carpeta. Por defecto va junto al proyecto, como *Casa.render.glb* para *Casa.lapin*; **Elegir…** lo pone en otro lugar.
2. Elige el **Renderizador**.
3. Elige la **Vista**: **todo el modelo**, o una vista 3D guardada, que envía lo que esa vista muestra. Con fases, elige la **Fase** para enviar el edificio como está al final de ella. El **Origen** es el punto base del proyecto salvo que elijas otro, así el modelo se queda en su sitio en el renderizador cuando se mueve el punto topográfico.
4. **Incluir**: las **luces del modelo** (las luces de panel pasan a focos, y el diálogo lo dice), las **cámaras de las vistas** (una por vista 3D guardada, con su nombre) y **el sol**, en el día y la hora de **Vista → Sol y sombras**.
5. **Plantas**: **Plantas realistas de Lapin** / **Cuerpos simples (para sustituir en el renderizador)** ([El modelo realista](#el-modelo-realista)).
6. Deja marcado **Mantener al día (reescribir al guardar)** y pulsa **Enviar**.

La primera vez, importa el archivo en el renderizador como cualquier modelo. Después, cada vez que guardes en Lapin, pulsa **Reimport** en Twinmotion o **Reload** en D5. Lapin nunca pide al renderizador que recargue por sí mismo: ninguno de los dos programas deja que otro lo haga sin su propio plugin.

Si envías a un renderizador que ya tiene un vínculo, el diálogo edita ese vínculo: el archivo se queda donde está, y **Actualizar y escribir** lo escribe enseguida con las nuevas opciones. Para una segunda copia en otro lugar, pulsa **Nuevo vínculo…** junto al archivo.

## El modelo realista

El archivo contiene el modelo tal como lo muestra la vista 3D en **Vista → Calidad de visualización → Realista**, no sus cuerpos simples de color. **Árboles, arbustos, setos, césped y cultivos** son las plantas propias de la vista realista, cada una como está en la vista (el mismo tronco, ramas y hojas, el mismo lugar, giro, tamaño y tono), también las que añade una extensión (los tomates, el maíz y las flores del huerto). El archivo guarda una copia de cada tipo de planta y la coloca muchas veces, así que un campo de mil plantas sigue siendo pequeño y Twinmotion lo toma como instancias. **Los materiales llevan sus texturas** (ladrillo, hormigón, madera, revoque, piedra, baldosas) en su color y tamaño; un material con su propia imagen conserva su imagen. Los materiales de las plantas son pocos y llevan el nombre de lo que son, *Leaves (…)*, *Grass (…)*, *Bark (…)*, para que puedas cambiarlos en el renderizador.

Cada planta es un objeto propio bajo su plantación (*Tilo 1*, *Tilo 2*…). Si prefieres los árboles del renderizador, elige **Cuerpos simples (para sustituir en el renderizador)**. Las plantas realistas van en los archivos GLB; el archivo FBX para D5 lleva por ahora los cuerpos simples (con las texturas). Una plantación cambiada justo antes de escribir el archivo (un guardado automático de una sesión compartida) va una vez como su cuerpo simple, y las notas del vínculo lo dicen; el siguiente guardado o **Escribir ahora** devuelve sus plantas. El cielo, el suelo alrededor del terreno y los efectos de luz son del renderizador.

## Lo que conserva el renderizador

Twinmotion y D5 reconocen lo que preparaste por el nombre del objeto, el nombre del material y el lugar del objeto en el árbol del archivo. Lapin mantiene los tres iguales de una escritura a la siguiente:

- **Los objetos conservan su nombre.** Cada elemento recibe su nombre y su GlobalId la primera vez que se escribe, y conserva ese nombre aunque lo renombres en Lapin.
- **Los materiales conservan su nombre.** Un material conserva el nombre que tenía la primera vez que se escribió el archivo, aunque lo renombres en Lapin, para que el renderizador no pierda lo que le pusiste. Un material nuevo entra con su propio nombre. Para dar al archivo los nombres nuevos de todos modos, elige **Renombrar materiales en el renderizador…** en el estado del vínculo (abajo): el renderizador ve entonces cada material renombrado como uno nuevo, sin lo que le pusiste allí. Deshacer revierte el cambio de nombre.
- **El árbol no cambia**: el proyecto, el edificio, un grupo por planta, los elementos. Un elemento movido a otra planta cambia de lugar en el árbol, y Twinmotion restablece lo que cambiaste en ese objeto. Tras una escritura así, el estado del vínculo muestra un aviso, con los elementos nombrados en su descripción emergente. Si mueves a menudo elementos entre plantas, marca **Plano (sin plantas)**: cada elemento queda directamente bajo el edificio, y un cambio de planta no cambia nada en el árbol.

Los materiales salen de Lapin completos (color, texturas, rugosidad, metalicidad, vidrio), así que incluso un material que el renderizador restablece se ve bien.

## El vínculo en la barra de estado

![El estado del vínculo en la barra inferior](shots/send-to-renderer-status.webp)

Cada vínculo aparece en la barra inferior como *Twinmotion · Casa.render.glb · 12:03*: el renderizador, el archivo y cuándo se escribió por última vez. Gira mientras se escribe el archivo y se pone rojo si no se pudo (un archivo bloqueado por otro programa, una carpeta sin permiso de escritura); su descripción emergente dice por qué. Guardar nunca falla por un vínculo.

Haz clic en él para ver su menú:

- **Escribir ahora** escribe el archivo enseguida, aunque nada haya cambiado.
- **Editar…** abre el diálogo en este vínculo.
- **Renombrar materiales en el renderizador…** da al archivo los nombres actuales de los materiales (ver arriba).
- **Mostrar en la carpeta** abre la carpeta del archivo.
- **Abrir en Twinmotion** o **Abrir en D5 Render** abre el archivo con el programa con el que tu ordenador abre ese tipo de archivo.
- **Detener** quita el vínculo. El archivo se queda donde está; el renderizador conserva su escena.

Un vínculo forma parte del proyecto: se guarda con él, vuelve cuando el proyecto se abre y se deshace como cualquier cambio.
