---
title: Módulos de extensión
order: 126.5
summary: Instale un módulo de extensión desde Lapin Extensions en la aplicación de escritorio: qué puede hacer, su licencia y acuerdo de licencia, el reinicio, cómo desactivarlo, actualizarlo y quitarlo, y por qué Lapin puede rechazar cargarlo.
---

## Qué es un módulo de extensión

Un **módulo de extensión** añade herramientas al propio Lapin, no solo contenido a sus bibliotecas: pestañas y botones en la cinta, vistas, cuadros de diálogo y comandos, con el código detrás de ellos. Un módulo tiene una parte de motor (código .NET compilado), una parte de interfaz (un complemento), o ambas. Los paquetes de contenido (mobiliario, tipos, sombreados…) Lapin solo los lee; un módulo **se ejecuta**.

Por ello, un módulo puede hacer en su ordenador **todo lo que usted puede hacer**: leer y modificar sus archivos, usar la red o iniciar programas. Lapin lo advierte siempre que muestra uno: **Ejecuta código con acceso total**. Por eso los módulos se tratan de forma distinta a todo lo demás en el catálogo:

- solo los autores autorizados por el responsable del catálogo pueden publicar uno, y un revisor lee y aprueba su **código fuente completo** antes de listarlo;
- el catálogo **vuelve a compilar el paquete a partir de ese código fuente** y solo lo publica si el resultado es idéntico, byte por byte, al paquete enviado;
- el catálogo lo **firma**, y Lapin comprueba la firma y **cada archivo** de un módulo instalado cada vez que arranca.

Los módulos funcionan **únicamente en la aplicación de escritorio**. Lapin en el navegador los muestra en el catálogo, pero no ofrece **Instalar**.

## Antes de instalar

Abra **Archivo → Extensiones…**, busque el módulo en **Explorar** y haga clic en él. Sus detalles indican, además del autor, la licencia y las versiones de Lapin con las que funciona:

- que *un módulo de extensión ejecuta código con todo lo que usted puede hacer en este ordenador*, que Lapin Extensions ha revisado su código fuente y lo ha firmado, y que es solo para escritorio;
- **Pide permiso para**: qué hace con ese acceso, según declara su autor (modificar el proyecto abierto, acceder a internet…);
- qué contiene, cuando el autor lo enumera.

Su página en la tienda, [store.lapinbim.com](https://store.lapinbim.com), dice lo mismo con más detalle: los módulos de Lapin que necesita (una edición sin ellos no puede cargarlo), el commit del código fuente desde el que se compila su paquete, el texto de su licencia y su **acuerdo de licencia**. Descargar el archivo allí pide aceptar primero ese acuerdo; no necesita descargar el archivo manualmente, Lapin lo descarga por usted.

## Instalar

1. Pulse **Instalar**. Lapin descarga el paquete y comprueba su tamaño, su SHA-256 y la firma del catálogo; un archivo modificado por el camino se rechaza y no se instala nada.
2. Lapin muestra **Ejecuta código con acceso total** con la licencia del módulo: **Aceptar** continúa, **Cancelar** detiene.
3. Cuando el módulo tiene un **acuerdo de licencia**, Lapin lo muestra a continuación, con su versión: acéptelo para instalarlo. Si cancela cualquiera de los dos pasos, el módulo no se instala (*No instalado: no se aceptaron los términos.*).
4. **Instaladas** ahora lo lista con *Se carga al reiniciar Lapin.*, y la parte superior de la lista dice *Los cambios en los módulos de extensión surten efecto al reiniciar Lapin.* Pulse **Reiniciar ahora**: Lapin guarda su trabajo (o pregunta), se cierra y vuelve a abrirse.

Tras el reinicio, las herramientas del módulo aparecen donde las situó su autor (su propio grupo en una pestaña de la cinta, un panel, un cuadro de diálogo). Lapin guarda la versión del acuerdo que aceptó; una actualización cuyo acuerdo tenga una versión nueva vuelve a preguntarle.

## Instaladas: activar, desactivar, actualizar, desinstalar

Cada módulo en **Instaladas** muestra **Ejecuta código con acceso total**, un interruptor **Activado** y lo que este arranque hizo con él. Todo cambio surte efecto en el siguiente arranque, y **Reiniciar ahora** aparece en cuanto hay uno pendiente:

- **Activado** apagado: *Se desactiva al reiniciar Lapin.*, y después *Desactivado.* El módulo sigue instalado pero no se carga. Vuelva a activarlo del mismo modo.
- **Actualizar**, cuando el catálogo tiene una versión más nueva: la nueva versión se descarga y se comprueba junto a la que está en ejecución (*La nueva versión se carga al reiniciar Lapin:* con su número); la anterior se elimina en el arranque siguiente.
- **Desinstalar**: *Se quita al reiniciar Lapin.* Sus archivos se borran en el siguiente arranque, antes de cargar nada.

Un proyecto en el que usó un módulo sigue abriéndose sin él, en una edición que no lo tenga o después de desinstalarlo: Lapin conserva tal cual lo que el módulo creó en el proyecto y lo vuelve a guardar sin cambios, de modo que no se pierde nada al volver a instalar el módulo.

## Cuando Lapin no carga un módulo

Lapin comprueba cada módulo instalado en cada arranque, y el que falla una comprobación no se carga: Lapin arranca sin él, e **Instaladas** muestra *No cargado:* con el motivo. Los motivos habituales son:

| Qué dice | Qué hacer |
|---|---|
| un archivo suyo *fue modificado* o *falta* | instálelo de nuevo (desinstalar, reiniciar, instalar) |
| *necesita* un módulo *que esta edición no tiene* | use una edición de Lapin con ese módulo (Planificación y costes, para un módulo de planificación) |
| fue hecho para una versión más nueva de Lapin | actualice Lapin (Ayuda → Buscar actualizaciones) |
| *No se pudo cargar* o *No se pudo iniciar*, con un error | fue compilado contra una versión del motor de Lapin que ha cambiado: espere su actualización o avise a su autor |

Cuando su parte de interfaz no puede ejecutarse (necesita un Lapin más nuevo o falla al cargarse), Lapin arranca sin esa parte, muestra *Extensiones: sus interfaces no se cargaron:* con sus nombres, e **Instaladas** muestra *Su interfaz se omitió:* con el motivo.

Una versión que Lapin Extensions retira después de publicarla deja de ofrecerse en el catálogo y Lapin no la instalará. Lapin lee la lista de versiones retiradas junto con el catálogo, comprueba que Lapin Extensions la firmó y la guarda en este ordenador, por lo que también se aplica sin conexión. Un módulo de extensión retirado muestra *Retirado por Lapin Extensions; se desactiva al reiniciar Lapin:* con el motivo y, a partir del siguiente arranque, *Retirado por Lapin Extensions:* (ya no se carga). Un paquete de contenido retirado permanece instalado y lo indica con el motivo.

Si abre un proyecto que contiene datos de una extensión que no tiene instalada (o que ha desactivado), Lapin lo avisa una vez: *Este proyecto usa … (extensión), que no está instalada. Sus datos se conservan intactos.* Sus datos permanecen en el proyecto y se vuelven a guardar tal como estaban; **Abrir Extensiones** le lleva al catálogo (o a **Instaladas**, si solo la desactivó) para instalarla o activarla. Cierre el aviso con ✕.

Consulte también [Extensiones](extensions.md) para el catálogo, los paquetes de contenido, los scripts y las extensiones de pago.
