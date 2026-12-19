---
title: Render
order: 72
summary: Renderice la vista 3D como una fotografía, trazando la luz según rebota, y guárdela como una imagen de cualquier tamaño.
---

# Render

La vista 3D puede **renderizarse**: la luz se traza tal como viaja en la realidad, desde el sol, el cielo y cada luminaria, rebotando en muros, suelos y techos y atravesando vidrios, hasta que la imagen parece una fotografía. Lapin renderiza exactamente lo que muestra la vista (los mismos elementos, materiales y texturas, el mismo corte mediante una sección o la caja de sección, las mismas plantas y elementos ocultos), con el propio cielo y el sol de la vista en el día y la hora del proyecto, y con su exposición y balance de blancos.

La vista en vivo se acerca bastante con su resplandor y luz rebotada (consulte [Luces y noche](views.md#lights-and-the-night)); un render sigue siendo la imagen exacta: cada luz con su sombra, cada rebote, espejos y vidrios.

El renderizado necesita la vista **Media** o **Realista** (Vista → **Calidad de visualización**, consulte [Realista, con el sol](views.md#realistic-with-the-sun)).

## Renderizar la vista

Pulse **Render** en la esquina inferior derecha de la vista 3D (o Vista → **Render**). La imagen empieza con grano y se aclara muestra a muestra mientras la cámara está quieta; gire, haga zoom o muévase y vuelve a empezar, mostrándose la vista en vivo mientras la cámara se mueve. La pastilla en la parte inferior indica hasta dónde ha llegado (*128 samples · 0:42*); se detiene cuando la imagen está lista (por defecto tras 256 muestras). **×** devuelve la vista en vivo.

![Una casa de ladrillo al mediodía, renderizada: la luz del cielo, las sombras suaves del sol, el relieve del ladrillo](shots/render-exterior.webp)

Lo que tiene una imagen renderizada que no tiene la vista en vivo:

- **Luz que rebota.** Una habitación iluminada por sus lámparas tiene el techo iluminado por la luz reflejada desde el suelo y los muros; un rincón es más oscuro porque le llega menos luz, no por una sombra aproximada.
- **Todas las luces.** La vista en vivo solo dibuja las luces más cercanas, unas pocas con sombras; un render las toma todas, cada una con su propia sombra suave (una bombilla mide unos centímetros de diámetro, un panel su propio tamaño), y la distribución IES de un fabricante da forma a su luz.
- **Las sombras suaves del sol y la luz del cielo** desde toda la bóveda celeste a la vez.
- **Vidrio** que refracta y refleja la luz, y materiales tan rugosos o brillantes como indiquen sus mapas (consulte [Conjuntos de texturas](materials.md#texture-sets)).

## Ajustes de render

**Ajustes…** en la pastilla (o Vista → **Ajustes de render**) abre el cuadro de diálogo Render:

![El cuadro de diálogo Render](shots/render-dialog.webp)

- **Tamaño**: el de la ventana, **1080p** (1920 de ancho), **4K** (3840 de ancho), **8K** (7680 de ancho), **16K** (15360 de ancho) o uno propio, hasta 16384 píxeles por lado; los tamaños mantienen la proporción de la vista. La imagen guardada se renderiza a ese tamaño, sea cual sea el de la ventana.
- **Terminar tras**: tantas **muestras** (de 64 a 4096: más es más limpio y más lento) o tantos segundos.
- **Eliminar ruido** (*Denoise*) limpia el último grano. En la vista lo hace el eliminador de ruido propio de Lapin, guiado por los colores, las normales y la profundidad de la imagen para que aristas, juntas y texturas permanezcan nítidas. Una imagen guardada en la aplicación de escritorio pasa por Intel Open Image Denoise, incluido con Lapin; en el navegador, por el propio de Lapin.
- **Profundidad de campo**: lo cercano y lo lejano se desenfocan, como a través del objetivo de una cámara. **Elegir en la vista** y haga clic en lo que debe quedar nítido; la **apertura** regula cuánto se desenfoca el resto (f/1.4 mucho, f/16 apenas).
- **Exposición** y **Balance de blancos**: los de la vista (Vista → **Calidad de visualización**), o los propios de la imagen.

- **Archivo**: **PNG, 8 bit**, **PNG, 16 bit** (degradados más finos, para etalonar después) o **JPEG** (más ligero).

**Guardar imagen…** renderiza la imagen a su tamaño y la guarda. Mientras renderiza, la vista muestra cómo va avanzando y el cuadro indica cuánto falta (**Detener** lo cancela).

El tamaño, el archivo, la profundidad de campo, la exposición y el balance de blancos son el **preajuste de render** de la vista: se guardan con la vista 3D activa, en el proyecto, de modo que cada vista 3D guardada conserva su propia imagen y un compañero que abra el proyecto la renderiza igual. **Terminar tras** y **Eliminar ruido** dependen de la tarjeta gráfica, por lo que permanecen en este ordenador para todas las vistas. Una vista de un proyecto guardado con una compilación anterior, que no guarda preajuste, muestra lo que tenía configurado este ordenador y lo guarda en el primer cambio.

## Imágenes fijas

**Cualquier tamaño.** Una imagen más grande de lo que cabe en la tarjeta gráfica (8K, 16K, una impresión a 300 dpi) se renderiza por partes: la cámara mira una parte de la imagen cada vez, cada parte recibe sus propias muestras y su propia eliminación de ruido, y las partes se unen. Cada parte se renderiza un poco más grande que el recorte que se conserva, para que el eliminador de ruido tenga vecinos reales en sus bordes y no se note ninguna unión; solo el grano del trazador difiere de una parte a la siguiente, y ese es el grano de toda la imagen. El progreso cuenta las partes, y un límite de tiempo se reparte entre ellas. Un JPEG es tan grande como permita el lienzo del navegador; cuando sea demasiado grande, guarde un PNG.

**Qué lleva el archivo.** Cada imagen lleva consigo qué es: el proyecto, la vista, la fecha y la hora, el sol (su día y hora, acimut y altura) y el tamaño y las muestras. Un PNG los guarda como bloques de texto y un JPEG como comentario; cualquier programa de imágenes que muestre el texto de un archivo los muestra.

**La cola de renderizado.** Vista → **Cola de renderizado** (o **Cola de renderizado…** en el cuadro Render) lista las vistas 3D del proyecto. Marque las que quiera renderizar y dé a cada una su propio **tamaño** (1080p, 4K, 8K o el suyo), **calidad** (borrador 64 muestras, normal 256, alta 1024) y **archivo**. **Renderizar** pone cada vista en primer plano, una tras otra, y guarda su imagen, nombrada según el proyecto, la vista y el tamaño, en la carpeta que elija (el navegador las descarga). El tiempo que se muestra junto a cada vista se estima a partir de la última imagen que renderizó este ordenador; antes de la primera, a partir de la velocidad de un portátil reciente.

![La cola de renderizado](shots/render-queue.webp)

Una vista que falla (por ejemplo, la tarjeta gráfica se quedó sin memoria) queda marcada como **Fallida** con el motivo, y la cola continúa con la siguiente; ejecútela de nuevo y retomará donde se quedó: las imágenes hechas no se vuelven a renderizar, y la que falló se reintenta. **Detener** cancela la imagen en curso y deja el resto en espera. La cola trabaja mientras la aplicación está abierta y su ventana visible (una ventana minimizada u oculta puede quedar pausada por el sistema).

La lista de la cola (las vistas marcadas, sus tamaños, calidades y archivos) se guarda en este ordenador.

## Panoramas

Vista → **Panorama y vídeo**, pestaña **Panorama**. Lapin renderiza la vista 3D seis veces desde donde está la cámara 3D (los cuatro lados, arriba y abajo, cada uno de 90°) y los une en una sola imagen de 360°, de 4096 × 2048 u 8192 × 4096, con el centro de la imagen hacia donde mira la cámara. El archivo (un JPEG o un PNG) lleva los metadatos de fotoesfera (GPano) que necesitan visores como Facebook, Google Photos, Windows y los cascos de realidad virtual para mostrarla como una esfera en la que mirar alrededor.

**Hecho mediante** elige cómo se renderiza cada cara: **Trazado de rayos** (el mismo renderizador que la vista Render, con las muestras que elija y la eliminación de ruido de los ajustes de render; las caras se renderizan por partes como una imagen fija grande, así que 8K es posible) o **La vista en vivo** (la vista tal como la dibuja la ventana, mucho más rápida; sus caras tienen el tamaño de la ventana).

## Vídeo

La pestaña **Vídeo** renderiza una imagen por fotograma y las escribe como un **MP4 (H.264)**, codificado por el propio codificador del navegador o, cuando el navegador no dispone de uno, como imágenes PNG numeradas (el cuadro lo indica). Qué se mueve se elige en **Movimientos**:

- **Recorrido de cámara.** Coloque la vista 3D donde empieza el vídeo y pulse **Añadir una clave desde la vista**; mueva la vista, añada la clave siguiente y así sucesivamente. Cada clave tiene su tiempo en segundos. La cámara vuela por una trayectoria suave (una curva Catmull-Rom) a través de las claves, pasando por cada una en su instante, y su campo de visión también la sigue. El icono de cámara junto a una clave lleva la vista a ella. Las claves se guardan en este ordenador para cada vista 3D.
- **Timelapse del sol.** La cámara permanece quieta y el sol avanza de un día y una hora a otros (el mismo día de la mañana a la tarde, o los días de una estación a la misma hora), durante los segundos que indique.

Elija el tamaño (720p, 1080p, 4K), los fotogramas por segundo y, para trazado de rayos, las muestras por fotograma; el cuadro muestra el número de fotogramas y un tiempo aproximado. **Detener** cancela el vídeo y no escribe nada. Cada panorama y vídeo hecho, o fallido, aparece en la [Cola de renderizado](#still-images).

Las imágenes muestran lo que enseña la vista 3D (sus capas, fases y caja de sección), y el modelo solo se lee: nada cambia en el proyecto.

![El cuadro de diálogo Panorama y vídeo](shots/render-movie.webp)

## Árboles y plantas

En la vista realista las plantas se dibujan con detalle (consulte [Árboles y arbustos](site.md#detailed-in-the-realistic-view)), y un render las toma tal como son: las hojas y agujas se recortan de sus imágenes, de modo que el sol pasa a través de la copa a manchas y su sombra es moteada. Un jardín de unos cientos de plantas añade alrededor de un millón de triángulos al render y unos pocos segundos antes de su primera muestra.

![El jardín renderizado](shots/render-vegetation-traced.webp)

## De noche

Fije una hora después de la puesta de sol en Vista → **Sol y sombras**: el cielo se oscurece, la exposición se abre y las luminarias iluminan las habitaciones (consulte [Luces y noche](views.md#lights-and-the-night)). Un render muestra entonces las estancias tal como las iluminan sus lámparas, con la luz rebotando en los muros y el techo; al anochecer la ventana sigue mostrando la última luz del cielo.

![Un salón al anochecer, iluminado por dos focos empotrados, una lámpara colgante y un foco](shots/render-interior.webp)

## Qué tan rápido es

Una casa pequeña se renderiza a 1080p y 256 muestras en alrededor de un minuto en un ordenador reciente; una habitación de noche, donde la luz rebota más, tarda más tiempo. La imagen en la vista se renderiza a los píxeles propios de la pantalla (en una pantalla de alta densidad, la mitad de sus píxeles de dispositivo), por lo que se aclara más rápido; una imagen guardada se renderiza a su tamaño completo.

El cielo es el de la vista: el lugar, el día y la hora del proyecto. Un cielo fotografiado (un HDRI) queda para una versión posterior.
