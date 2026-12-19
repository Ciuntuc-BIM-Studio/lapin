---
title: Importar tablas
order: 111
summary: Traiga cargas, hipótesis de carga, valores de propiedades y códigos de clasificación desde una hoja de cálculo o desde celdas que pegue, con detección automática de columnas, lectura de unidades, vista previa fila por fila y un único paso para deshacer.
---

A menudo los datos ya están en una hoja de cálculo: las cargas del cálculo de un ingeniero estructural, las resistencias al fuego de una tabla de puertas o un sistema de clasificación. **Gestionar → Documentos → Importar tabla…** lee un archivo CSV o Excel (o celdas copiadas de una hoja de cálculo) en lo que gestiona Lapin: cargas, hipótesis de carga, parámetros de elementos, elementos de clasificación y códigos. Nada cambia hasta que pulsa **Importar**, y toda la importación es un único paso para deshacer.

![La pestaña Gestionar, con Importar tabla… e Importar valores de propiedades… en el grupo Documentos](shots/tables-ribbon.webp)

El mismo cuadro de diálogo se abre, ya en su tabla correspondiente, desde el lugar al que pertenecen los datos:

- **Importar valores de propiedades…**, junto a **Importar tabla…**, y en **Tablas…** al pie del cuadro de diálogo.
- **Importar datos de materiales…**, junto a ellos, e **Importar datos…** en **Gestionar → Materiales** ([Materiales](materials.md)).
- **Importar cargas…** e **Importar hipótesis de carga…** en el grupo **Cargas** de la pestaña **Estructura**, y en el cuadro de diálogo **Cargas** ([Cargas](loads.md)).
- **Importar elementos desde una tabla…** y **Clasificar elementos desde una tabla…** en **Gestionar → Configuración del proyecto… → Clasificaciones…**, para el sistema de clasificación que haya elegido allí.

## Los pasos

1. **Tabla** indica qué contiene el archivo. Elíjala, salvo que la herramienta desde la que entró ya la haya elegido. **Descargar plantilla** guarda un CSV con las columnas de esa tabla y unas pocas filas de ejemplo, para rellenar e importar.
2. **Elija un archivo CSV o Excel…**, o pegue celdas copiadas desde una hoja de cálculo, con los encabezados primero, en **O pegue** y pulse **Usar las celdas pegadas**. También se leen los puntos y comas y las comas decimales de Excel; un número puede llevar separadores de miles.
3. Se muestran las primeras filas del archivo. **Fila de encabezados** indica qué fila contiene los encabezados cuando el archivo empieza con un título o líneas en blanco.
4. Lapin **deduce qué es cada columna** a partir de su encabezado, en inglés, rumano, alemán, francés y otros idiomas (*Value*, *Valoare*, *Wert*, *Q*, *Load case*, *Caz*…). Debajo de cada encabezado hay una lista: corrija lo que esté mal o elija **(omitir)** para una columna que no necesite. Una columna solo puede asignarse a un único significado, de modo que elegirlo para otra columna se lo quita a la primera. Las columnas obligatorias van marcadas con un asterisco, y **Faltan por asignar** enumera las que aún no tienen columna.
5. Donde una columna contiene números, una segunda lista indica su **unidad**. Déjela en **(unidad del encabezado o de la fila)** y Lapin leerá la unidad allí donde el archivo la escriba: en la propia celda (*4.5 kN/m*, *250 mm*), en una columna **Unidad** en cada fila (*kN/m*, *kPa*) o en el encabezado (*Width (cm)*). Una unidad escrita en la celda prevalece sobre la columna **Unidad** de la fila y sobre la del encabezado. Las longitudes pueden ir en m, cm, mm, ft o in; las fuerzas en kN, N, daN, kgf, tf o kip, por metro o por metro cuadrado (kN/m², kPa, psf…).
6. Lo que falta en el archivo y la tabla necesita, el cuadro de diálogo lo pide: una **Planta para todas las filas** cuando las cargas no tienen columna de planta.
7. La **vista previa** cuenta las filas listas y las que tienen **errores**, y describe cada fila con palabras, *Carga lineal 4,5 kN/m … en Planta baja*, o por qué no se puede leer. Sigue cada cambio que haga en las columnas.
8. **Importar** lo aplica. Una fila con error detiene la importación para que nada quede a medias; marque **Omitir filas con errores** para dejar fuera esas filas e importar las demás. El mensaje indica cuántas filas entraron y cuántas quedaron fuera.

![Valores de propiedades pegados desde una hoja de cálculo: columnas deducidas, vista previa fila por fila y una fila con error](shots/tables-properties.webp)

Lapin recuerda, en este ordenador, cómo asignó las columnas de una tabla. La próxima tabla con los mismos encabezados, en cualquier orden, aparecerá con la misma asignación y unidades.

### Asignaciones en un archivo

**Exportar correspondencia…** guarda la asignación como un archivo `.lapinmapping`, e **Importar correspondencia…** aplica una a la tabla del cuadro de diálogo. Empareja por encabezado, no por número de columna, de modo que un archivo de un compañero con los mismos encabezados en otro orden se asigna igual que el suyo, y solo se asignan los encabezados que encuentra. Un archivo `.lapinmapping` también guarda el mapa de capas de **Convertir capas…** ([Dibujo](drafting.md)); una asignación creada para otra tabla se rechaza con una frase que lo indica.

## Las tablas

### Cargas

Una fila por carga. **Valor** es la única columna obligatoria.

| Columna | Qué contiene |
| --- | --- |
| **Tipo** | *area*, *line* o *point*, en cualquier idioma. Si se omite, se lee de las coordenadas: un punto es una carga puntual, dos una carga lineal y un contorno una carga superficial. |
| **Hipótesis de carga** | La hipótesis por código o nombre. Si la hipótesis no existe en el proyecto, se crea una sola vez para toda la tabla, como permanente, variable o accidental según **Acción del caso** (variable cuando falta la columna). |
| **Planta** | Por nombre. Sin esta columna, la indica **Planta para todas las filas**. |
| **x**, **y**, **x1**, **y1**, **x2**, **y2** | La posición de una carga puntual, o los dos extremos de una carga lineal, en metros por defecto. |
| **Puntos del contorno** | Las esquinas de una carga superficial, escritas como *x y; x y; …* en una sola celda. |
| **Valor**, **Unidad** | La magnitud, con su unidad en la celda (*4.5 kN/m*), en el encabezado o en la columna **Unidad**. Un valor negativo actúa en sentido contrario. |
| **Dirección** | La dirección en la que actúa la carga: abajo (si está vacía), arriba, +x, −x, +y o −y. |
| **Altura sobre la planta** | La altura de la carga por encima del nivel del suelo. |

![Cargas desde una hoja de cálculo: la unidad escrita en cada fila y una carga puntual sin su posición omitida](shots/tables-loads.webp)

### Hipótesis de carga

**Hipótesis de carga** (su código o nombre) es obligatoria. **Descripción**, **Acción** (permanente, variable o accidental), **Origen** (peso propio / carga permanente, acabados, sobrecarga de uso, nieve, viento, sismo o usuario) y **Categoría de uso** son opcionales. Una hipótesis que ya existe se modifica; cualquier otra se crea.

### Valores de propiedades

Rellena o modifica parámetros en elementos. La primera columna, **Elemento**, los localiza por su **GlobalId**, su **marca** o su **nombre** (todos los elementos con ese nombre). Cada otra columna es un parámetro, identificado por su encabezado: elija **Como propiedad** para ella. Un encabezado escrito como *Pset_WallCommon.FireRating* (un conjunto, un punto, una propiedad) guarda el valor en ese conjunto de propiedades, y cualquier otro encabezado es un parámetro propio suyo, cuyo tipo (texto, número, sí o no) se deduce de los valores. Una columna asignada a **Nombre** renombra los elementos. Una fila cuyo elemento no está en el modelo aparece como error en la vista previa.

Los valores que importa son los que muestra [Propiedades](interface.md), y cualquier parámetro de fórmula se calcula a partir de ellos ([Parámetros calculados por fórmulas](interface.md)).

### Datos de materiales

Rellena o modifica los datos de los materiales del proyecto, tal como los guarda su pestaña **Datos**. **Material** localiza cada uno por su nombre (sin distinguir mayúsculas ni espacios), o **Id del material** por su identificador; **Descripción** y **Categoría** son suyos, y cualquier otra columna es un parámetro: *Conjunto.Nombre* para un conjunto de propiedades (*Pset_MaterialThermal.ThermalConductivity*), un encabezado simple para un parámetro propio del material y una unidad entre paréntesis convertida (*E (GPa)*). **Filas sin ese material** indica si esas filas se omiten o crean materiales nuevos. La vista previa cuenta las filas coincidentes, nuevas y omitidas, e indica adónde va cada columna. **Exportar datos…** en **Gestionar → Materiales** escribe la misma tabla para rellenarla ([Materiales](materials.md)).

### Elementos y códigos de clasificación

**Importar elementos desde una tabla…** (en **Gestionar → Configuración del proyecto… → Clasificaciones…**) trae la tabla de un sistema: un **Código** y un **Título**, un **Código superior** para construir el árbol y el sistema de **Clasificación** cuando el archivo contiene varios. **Clasificar elementos desde una tabla…** aplica esos códigos a los elementos: un **Elemento** (GlobalId, marca o nombre; también el nombre de un tipo), su **Código** y la **Clasificación**. Cuando falta la columna, se usa el sistema elegido en el cuadro de diálogo.

## Cuando algo no se lee

La vista previa indica por qué falla una fila (una unidad que Lapin no conoce, un número que no es tal, o una planta o elemento que no existe). Corrija la celda en el archivo y vuelva a seleccionarlo, o cambie la unidad de la columna en el cuadro de diálogo; **Omitir filas con errores** importa el resto. Si el archivo entero no puede leerse, el cuadro de diálogo lo indica debajo de la selección de archivo.
