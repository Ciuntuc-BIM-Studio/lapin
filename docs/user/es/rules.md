---
title: Reglas
order: 53
summary: Los límites y opciones desde los que proponen las herramientas de Lapin, guardados como datos que puede leer y cambiar — límites de escaleras, aceros de armado, diámetros y patillas, pendientes mínimas de cubierta, calidades de tornillos, coeficientes de carga y sobrecargas de uso; un paquete para su país; comprobados frente al proyecto, nunca impuestos.
---

Las herramientas de Lapin trabajan a partir de cifras: cuánto puede medir como máximo una contrahuella, de qué aceros puede ser una barra, la pendiente mínima de una cubrición de tejado. **Gestionar → Ajustes del proyecto… → Reglas…** muestra esas cifras en forma de tablas, para que pueda consultarlas, adaptarlas a la normativa de su país o a los criterios de su estudio y guardarlas con el proyecto.

![Gestionar → Ajustes del proyecto… → Reglas](shots/rules-dialog.webp)

> Todos los valores en Reglas son **orientativos**. Los que incluye Lapin están redactados por Lapin, no copiados de ningún libro de normativa; los que usted defina son suyos. Compruébelos frente a la normativa vigente antes de confiar en ellos.

## Nada se rechaza

Una regla es una propuesta. La herramienta Escalera busca la contrahuella que indican las reglas, una barra nueva toma el acero que listan, y una cubierta por debajo de la pendiente mínima de su cubrición muestra un aviso. Siempre puede dibujar lo que desee: las herramientas proponen y avisan, nunca prohíben.

## Los paquetes

Un **paquete** es un conjunto de reglas, con un nombre: todas ellas, o solo algunas (lo que omite procede de los paquetes situados debajo y, por último, de los de Lapin).

- **Romania (indicative)** es el paquete propio de Lapin, marcado como *Lapin, orientativo*. Contiene los valores que las herramientas han usado siempre (STAS 2965 y NP 063 para escaleras, SR EN 1992-1-1 para barras). Es de solo lectura: **Duplicar** crea una copia en el proyecto para editarla.
- **Este proyecto** lista los paquetes que usted ha creado. Viajan dentro del archivo del proyecto.

Elija un paquete en la lista de la izquierda para verlo. **Usar en este proyecto** lo convierte en el que leen las herramientas (*En uso* lo marca). **Duplicar** copia el paquete mostrado, **Eliminar** quita uno de los suyos (el proyecto vuelve al de Lapin si estaba en uso), y el **Nombre** y la **Descripción** de sus propios paquetes pueden editarse, junto con lo que el paquete declara de sí mismo: su **País**, la **Edición de las reglas** de la que se leyeron sus valores (las reglas cambian: un paquete nombra la edición que sigue), su **Idioma** (un código de dos letras como sv) y sus **Fuentes, una por línea**. Viajan con el paquete en su archivo.

**Exportar…** escribe el paquete como archivo `.lapinrules` e **Importar…** vuelve a leer uno como paquete del proyecto: así es como las reglas de un estudio, o las de un compañero, pasan de un proyecto a otro.

## Varios paquetes a la vez

Un proyecto puede leer varios paquetes apilados uno sobre otro: el paquete de un país abajo, el de un estudio encima, y los valores de Lapin debajo de todos. Cada valor procede del paquete superior que lo contiene, luego de los inferiores y finalmente de los de Lapin. Así, un paquete no tiene por qué contenerlo todo: un paquete de estudio que solo cambia la contrahuella de las escaleras residenciales deja todo lo demás a los paquetes inferiores.

**Paquetes que lee este proyecto** lista la pila, con el superior primero. **Apilar encima** coloca el paquete mostrado sobre los que lee el proyecto; las flechas suben o bajan un paquete, y × lo saca de la pila (el paquete sigue en el proyecto). **Usar en este proyecto** convierte al paquete mostrado en el único que lee el proyecto. Cada cambio es un paso de deshacer.

**De dónde viene cada valor** muestra, para la pestaña abierta, cada valor tal como lo lee el proyecto y el paquete del que procede (*Valores de Lapin* para el que ningún paquete define). Un paquete suyo que contiene una pestaña puede cederla con **Dejar a los paquetes inferiores**: sus valores pasan a tomarse entonces de los paquetes situados debajo.

![Dos paquetes apilados y de dónde viene cada valor](shots/rules-stack.webp)

## Qué contiene un paquete

Una pestaña por cada parte del paquete que leen los módulos del proyecto:

- **Escaleras.** Una columna para cada **Conjunto de escalera** (residencial, pública, entrada y rampa, y los conjuntos que añada con **Nombre del nuevo conjunto**): la contrahuella, la huella y el paso (2 contrahuellas + 1 huella), cada uno con su valor mínimo, objetivo y máximo, el ancho mínimo, la altura libre de paso, el número mínimo y máximo de peldaños en un tramo y la pendiente máxima. Un mínimo por encima de su máximo se rechaza, indicándolo. Un tipo de escalera elige su conjunto en su pestaña **Reglas** (consulte [Escaleras](stairs.md)).
- **Armado.** Los **Aceros ofrecidos** y el **Acero de una barra nueva**; para cada acero su propio **Símbolo**, **fyk** y **Ductilidad** (un acero con símbolo escribe sus barras con él, de modo que `4-RB9` y `4-DB16` conviven en un mismo proyecto, con el resto de la etiqueta según indique la notación; su fyk es el que toman las comprobaciones de hormigón cuando los valores de diseño indican *fyk del acero de las barras*; vacío: el símbolo de la notación, el fyk de Lapin para sus propios aceros), los **Diámetros ofrecidos**, el **Mandril** (el diámetro de doblado, un factor de Ø según el diámetro de la barra) y las **Patillas** (el tramo recto, un factor de Ø según el ángulo de la patilla), y la **Cola mínima de patilla**. Las listas Acero y Diámetro de las herramientas de barras y de Propiedades son estas; una barra nueva toma el acero, las colas de patilla y, cuando el mandril difiere del de Lapin, el radio de doblado de aquí (consulte [Armado simple](rebar.md)).

![Símbolo, fyk y ductilidad propios de un acero](shots/rules-steels.webp)

- **Cubiertas.** La **Pendiente mínima** de cada **Cubrición**: una cubierta por debajo de ella muestra un aviso, ya que podría no evacuar el agua.
- **Cargas.** Los **conjuntos de coeficientes** que leen las combinaciones de carga (consulte [Cargas](loads.md)): `en` (EN 1990 Anejo A1, valores recomendados) y `cr0` (CR 0-2012) de Lapin, y los conjuntos que añada con **Nombre del nuevo conjunto** (cada uno iniciado desde el mostrado). Para el conjunto elegido: su **Etiqueta**, γG,sup, γG,inf, γQ, ξ y la **Expresión** (6.10, o 6.10a y 6.10b) con la que empieza un proyecto; **γd por clase de seguridad**, para reglas que aplican la clase de seguridad en el lado de las cargas (γd multiplica las acciones desfavorables de las combinaciones últimas; sin clase, γd 1); **ψ de nieve según s0,k del emplazamiento**, para reglas que fijan ψ de nieve en función de la carga de nieve (sin zona: el ψ de la tabla; con zonas, el s0,k del emplazamiento toma la última zona que alcanza); **ψ por categoría**; y las **Sobrecargas de uso, qk** de cada categoría de uso. Un proyecto elige su conjunto y su clase de seguridad en Cargas → Combinaciones. Los dos conjuntos de Lapin contienen exactamente los valores que las combinaciones han usado siempre, por lo que un proyecto genera las mismas combinaciones con el paquete de Lapin que con una copia suya.

  Cuando sus reglas escriben las combinaciones como una lista en lugar de usar la expresión de EN 1990 (un coeficiente sobre cada grupo de acciones, como 1,5 (DL + LL) y 1,2 (DL + LL + WL)), escríbalas en **Combinaciones listadas**, una por línea: `name | G=1.5 Q=1.5`, o `name | sls-characteristic | G=1 Q=1` para una de servicio. G son las acciones permanentes, Q las variables de uso, S la nieve y W el viento; un grupo que una línea no nombra no interviene. Un conjunto con lista genera sus combinaciones últimas a partir de la lista (una por cada dirección de viento o disposición de nieve), no de la expresión y γ; si no hay líneas de servicio, estas se siguen generando a partir de ψ. Las combinaciones sísmicas siguen siendo propias del proyecto.

![Combinaciones listadas en un conjunto](shots/rules-combinations.webp)

![La pestaña Cargas de un paquete](shots/rules-loads.webp)

- **Clima.** Una lista de regiones, para Suecia el kommun, para otro país su provincia, condado o localidad: **Las regiones son** les da nombre (Kommun, Provincia), y cada fila indica el **sk** de una región (carga característica de nieve sobre el terreno, kN/m²) y **vb,0** (velocidad básica del viento, m/s; al lado se muestra qb = ½ · 1,25 kg/m³ · vb,0²) o, cuando sus reglas indican la presión, su **qb** (kN/m²). Añada una región con **Nombre de la nueva región**, o **Pegar una lista…** de líneas copiadas de una hoja de cálculo (nombre, sk, vb,0, con las columnas separadas por tabulaciones o punto y coma; una línea de encabezado se omite, una región ya listada toma los valores pegados). Un proyecto elige su región en Cargas → Nieve y viento (consulte [Cargas](loads.md)). El paquete propio de Lapin no lista ninguna región.

![La pestaña Clima de un paquete](shots/rules-climate.webp)

- **Accesibilidad.** El ancho libre mínimo de una puerta (por el interior de su marco, tal como escriben sus etiquetas `{clearWidth}`), el ancho mínimo de un pasillo (una habitación de las funciones que nombra **Pasillos son habitaciones de las funciones**, Circulación por defecto, en su punto más estrecho, hasta sus acabados), el **Círculo de giro, diámetro** que debe alojar una habitación de las funciones nombradas (salones, dormitorios, cocinas, baños, aseos y pasillos por defecto), y si las **Rampas** se comprueban frente al conjunto rampa de escaleras (su pendiente máxima y ancho mínimo, de modo que el límite se escribe una sola vez). Un valor vacío no se comprueba: el paquete propio de Lapin no comprueba ninguno de estos, de modo que la comprobación de un proyecto sigue como estaba hasta que los valores de un paquete indiquen lo contrario.

![La pestaña Accesibilidad de un paquete](shots/rules-accessibility.webp)

- **Vías de evacuación.** Lo que dice su normativa contra incendios sobre salidas y anchos (etapa 1 de las vías de evacuación: capacidades, aún sin recorridos trazados). **Ocupantes por función de habitación**: la superficie útil que ocupa una persona (m² por persona) o un recuento fijo, según las funciones de las habitaciones; añada una función o **Pegar una lista…** (función, m² por persona, o personas en una tercera columna). **Anchos**: el ancho libre que necesitan los ocupantes, por persona y por tramos (un ancho mínimo hasta tantas personas, y luego un ancho añadido por cada tantas personas iniciadas; se toma el mayor de los dos), el ancho libre mínimo de una puerta de evacuación, el ancho mínimo de una escalera protegida, el número de personas a partir del cual las puertas de una habitación se dimensionan conjuntamente, y la altura libre mínima de las puertas de una habitación grande. **Las salidas de una planta**: la más ancha considerada bloqueada cuando una planta tiene dos o más (la opción prudente por defecto mientras no se trazan los recorridos), o todas contadas. **Distancias** (medidas a partir de la etapa 3): a lo largo de la línea de recorrido, a una distancia libre de los muros, o en línea recta × un factor. **Las clases del edificio y sus límites de recorrido**: las clases de fuego y categorías de recorrido que distingue su normativa, y para cada clase (y categoría) el recorrido más largo con una sola salida, con más de una, y el fondo de saco más largo. El paquete propio de Lapin no contiene nada de esto, de modo que no se comprueba nada hasta que su paquete lo indique. Un ejemplo de paquete húngaro (OTSZ, orientativo, a partir de los valores de un usuario: la tabla de anchos, la puerta de 900 mm, las puertas de 1,95 m de salas de más de 50 personas, las clases A–E) está en `docs/examples/escape-routes/` del repositorio de Lapin: impórtelo y complete los factores de ocupación y los límites de recorrido según el texto vigente.

- **Notación.** Los textos que escriben los planos y las tablas, para un país o un estudio: el símbolo de barra y cómo escribe una etiqueta la cantidad (`4-DB16`), la separación (`@ 150 c/c`), los encabezados de una tabla o el signo de una cota de nivel. Los textos del paquete quedan por debajo de los propios del proyecto (el bloque **Notación** de Ajustes de armado y de Niveles: un preajuste o un texto elegido allí prevalece sobre el del paquete; un texto que aporta el paquete aparece allí marcado como *De las reglas*). Cada notación (Armado, Niveles…) muestra el **Preajuste** del paquete y un campo para cada texto, con los tokens que lee: escriba allí el texto propio del paquete, o déjelo vacío para usar el del preajuste o el de Lapin; **Limpiar esta notación** quita el preajuste y los textos del paquete. Un texto que nombre un token que su notación no lee se marca con un `{token} ?` rojo, y la comprobación de las reglas informa de ello. **Tomar la notación del proyecto** copia en el paquete lo que contiene la notación del proyecto, de modo que también puede configurar la notación una vez donde la ve dibujada y guardarla luego en el paquete. Una fórmula funciona en el texto de un paquete igual que en el del proyecto: `{= if(steel == 'SR24', 'RB', 'DB')}{d}` escribe RB delante del diámetro de una barra lisa y DB delante de las demás. El paquete propio de Lapin no contiene ninguna.

![La pestaña Notación de un paquete](shots/rules-notation.webp)

- **Tornillos.** Las calidades de tornillo que puede recibir una unión metálica (4.6, 5.6, 8.8 y 10.9 de Lapin; las suyas, como A325 o A490, añadidas al paquete). La pestaña lista las calidades como una columna de nombres: cambie un nombre directamente, **Quitar esta calidad de la lista** con la × (siempre queda al menos una calidad), o escriba una **Nueva calidad** y pulse Intro o **Añadir la calidad**. La lista de calidades de una unión metálica, en sus propiedades y en las uniones de la nave, es esta lista (una calidad que una unión ya tenga sigue ofreciéndose para ella). El paquete propio de Lapin es de solo lectura: duplíquelo para cambiar las calidades.

## Comprobar el proyecto

**Comprobar el proyecto** lista lo que tiene el proyecto que difiere de las reglas en uso, agrupado por módulo: un tipo de escalera cuya contrahuella no es la del paquete, una barra de un acero que el paquete no ofrece, una cubierta por debajo de su pendiente mínima, una unión metálica con una calidad de tornillo que falta en el paquete y, cuando lo indica Accesibilidad del paquete, una puerta más estrecha que su ancho libre mínimo, una rampa más empinada (o más estrecha) que el conjunto rampa, un pasillo más estrecho que su ancho mínimo, una habitación en la que no cabe el círculo de giro y, cuando lo indican las Vías de evacuación del paquete, una planta cuyas salidas son demasiado estrechas para sus ocupantes (o que no tiene ninguna), una puerta de evacuación más estrecha que su ancho mínimo, las puertas de una habitación grande demasiado estrechas en conjunto o demasiado bajas, una escalera protegida demasiado estrecha, una clase de fuego del proyecto que el paquete no lista y, para cada planta comprobada, una nota indicando que la alcanzabilidad y la independencia de las salidas aún no están verificadas. Haga clic en una línea para seleccionar el elemento al que se refiere. La comprobación no modifica nada.

## Capacidades de evacuación

**Arquitectura → Habitación → Capacidades de evacuación…** muestra la etapa 1 de las vías de evacuación para todo el proyecto, calculada a partir de las reglas en uso cada vez que se abre (no se almacena nada):

- **El edificio**: la **Clase de fuego**, **Categoría de recorrido** y **Rociadores** del proyecto, según los cuales se leen los límites de recorrido de las reglas; se muestran los límites para esa clase (se comprueban una vez trazados los recorridos). Una clase que el paquete no lista se conserva, y Comprobar el proyecto lo indica.
- **Plantas**: los ocupantes de cada planta (las habitaciones de una función no listada aparecen como `+n ?`), sus salidas con sus anchos libres, el ancho que necesitan sus ocupantes, el que ofrecen las salidas (menos la más ancha, cuando se considera bloqueada) y si es suficiente.
- **Tabla de capacidades de evacuación** y **Tabla de cargas de ocupación** crean las dos tablas en el proyecto (en el explorador del proyecto, bajo Tablas), para láminas y exportaciones.

Los datos proceden de las propiedades de los elementos, en su sección **Evacuación**, siendo cada cambio un paso de deshacer: una puerta es **Salida de planta**, **Salida final**, **No es puerta de evacuación** (la de un ascensor, un armario: queda fuera de las comprobaciones) o una puerta ordinaria de paso, mostrándose su hueco libre; una habitación muestra sus ocupantes y de dónde proceden, admite un recuento propio (**Personas, tecleado**) y puede ser una **Zona segura** (un vestíbulo protegido, el exterior: no cuenta a nadie); una escalera puede ser una **Escalera protegida**. En IFC, una puerta de salida escribe `Pset_DoorCommon.FireExit`, una escalera protegida `Pset_StairCommon.FireExit`, una habitación su `Pset_SpaceOccupancyRequirements.OccupancyNumber`, y el conjunto `Lapin_Egress` de Lapin el tipo de salida y la zona segura.

Si cada habitación alcanza una salida, las distancias de recorrido y los fondos de saco llegan con las etapas siguientes (docs/plan-escape-routes.md); hasta entonces la comprobación indica que la alcanzabilidad y la independencia de las salidas no están verificadas.

## Aplicar a los tipos de escalera

Un tipo de escalera conserva las reglas con las que se creó, de modo que un cambio en el paquete no mueve una escalera que ya está dibujada. **Aplicar a los tipos de escalera** copia las reglas en uso en cada tipo de escalera, conservando cada uno su conjunto, en un solo paso de deshacer. Lapin indica cuántos tipos han cambiado, o que todos siguen ya las reglas.

![Comprobar el proyecto](shots/rules-check.webp)

## Un paquete para su país

Lapin incluye un paquete, el de Rumanía, y sus valores son orientativos. Para trabajar con las reglas de otro país, cree un paquete con ellas. Las reglas de un país pueden venir como un solo paquete o como partes pequeñas (cargas, escaleras, armado, notación…), cada una conteniendo solo sus pestañas, de modo que el usuario apila las partes que necesita:

1. **Duplicar** *Romania (indicative)* y nombrar la copia según el país, la parte y la edición, como *India, loads (IS 875-2)*. Rellene su **País**, **Edición de las reglas**, **Idioma** y **Fuentes, una por línea** (la normativa, su año, un enlace).
2. Cambie las pestañas a sus reglas: los conjuntos de escalera, rampa y entrada, los aceros, diámetros y patillas, las pendientes mínimas de cubiertas, las calidades de tornillos, las cargas (un conjunto de coeficientes propio con su γd por clase de seguridad y su ψ de nieve por s0,k, o sus combinaciones listadas; las sobrecargas de uso), el clima (sk y vb,0 por región), la accesibilidad (anchos de puerta y pasillo, el círculo de giro, rampas comprobadas) y la notación (escríbala en la pestaña Notación, o configúrela en los bloques Notación del proyecto y luego **Tomar la notación del proyecto**). Para una parte, **Dejar a los paquetes inferiores** en cada pestaña que no cambia.
3. **Usar en este proyecto** (o **Apilar encima** sobre otra parte), luego elija el nuevo conjunto de coeficientes en Cargas → Combinaciones y la región del emplazamiento en Cargas → Nieve y viento, y ejecute **Comprobar el proyecto**.

Teclee usted mismo los valores, uno por uno, desde la edición vigente. No copie el texto de una norma ni tablas enteras dentro de un paquete: las disposiciones de algunas autoridades pueden citarse libremente, pero las normas (EN y sus ediciones nacionales) tienen derechos de autor, y un paquete debe mantenerse ligero, con sus fuentes nombradas. Un paquete siempre se marca como orientativo: sus valores son responsabilidad suya.

Para compartir el paquete, **Exportar…** como archivo `.lapinrules` para sus compañeros, o compártalo con todos los usuarios de Lapin a través de la [tienda de extensiones](extensions.md): su manifiesto es de tipo `rules`, indica `"indicative": true`, proporciona una licencia como `CC0-1.0` o `CC-BY-4.0` y los idiomas de sus textos (`"languages": ["sv"]`), y llega mediante un pull request al catálogo. Se revisa antes de publicarse.
