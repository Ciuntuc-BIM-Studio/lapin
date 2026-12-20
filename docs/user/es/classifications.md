---
title: Clasificaciones y parámetros
order: 91
summary: Uniclass, OmniClass, CCI o los códigos propios del estudio en elementos y tipos, notas clave, parámetros definidos una sola vez para todo el proyecto y cómo llegan a IFC y a las etiquetas.
---

Una clasificación asigna a cada elemento un código de un sistema utilizado en su estudio o país: Uniclass `Ss_25_10`, un número OmniClass, un código CCI o una nota clave propia. **Gestionar → Configuración del proyecto… → Clasificaciones…** reúne los sistemas y los parámetros compartidos del proyecto.

![Gestionar → Configuración del proyecto… → Clasificaciones](shots/classifications-dialog.webp)

> Lapin **no incluye ningún sistema de clasificación**: sus licencias son responsabilidad suya. Puede importar un sistema desde una tabla que tenga o empezar el suyo propio.

## Sistemas

La pestaña **Sistemas** lista las clasificaciones del proyecto, cada una con su número de elementos y cuántos elementos y tipos la utilizan.

1. **Nuevo** crea un sistema vacío. Dele un nombre y rellene su **Origen** (de quién es: la entidad editora, el estudio) y su **Edición**.
2. **Importar elementos desde una tabla…** lee un archivo CSV o Excel, o celdas pegadas: un código, un título y el código del elemento padre. Consulte *Importar tabla…* para ver cómo se emparejan las columnas, se previsualizan y se importan.
3. El árbol muestra los elementos; **Buscar un código o un título** busca en él.
4. **Clasificar elementos desde una tabla…** asigna códigos a muchos elementos a la vez: una tabla de elementos (por GlobalId, marca o nombre) y sus códigos en este sistema.
5. **Exportar CSV…** vuelve a escribir el sistema como un CSV que Lapin lee de nuevo. **Eliminar** borra un sistema junto con sus códigos (pide confirmación indicando cuántos elementos y tipos perderán los suyos).

## Códigos en elementos y tipos

Seleccione un elemento: **Propiedades → Clasificación** dispone de **Clasificar…**. Elija un sistema, busque el código en su árbol y haga clic en él. Cada sistema admite un código por elemento; la **×** de al lado retira el código. Varios elementos seleccionados de la misma clase lo reciben a la vez.

El código de un tipo pertenece al tipo: los elementos de ese tipo lo heredan salvo que tengan un código propio.

![El grupo Clasificación en Propiedades](shots/classification-properties.webp)

### Notas clave

Un sistema no tiene por qué proceder de un organismo externo. Cuando busca un código que no existe en el sistema, **Usar «…» como nuevo código** lo añade al sistema como un elemento propio, con el título que escriba después del código (`K12 Junta cortafuegos`). Las notas clave del estudio crecen a medida que las usa.

## En etiquetas

Una etiqueta, una tabla de planificación o un texto leen el código: `{classification.code}` y `{classification.title}` escriben el primer código que tiene el elemento, y `{classification.Uniclass}` el código del sistema con ese nombre.

## IFC

Las clasificaciones salen en IFC tal como las almacena el propio estándar IFC: cada sistema como un `IfcClassification` y cada código como un `IfcClassificationReference` relacionado con los elementos y tipos que lo llevan (con las referencias de los elementos padre anidadas). Cuando Lapin abre un archivo IFC que las incluye, cada clasificación se convierte en un sistema del proyecto y cada referencia en uno de sus elementos, asignado a los elementos y tipos relacionados. Un modelo de Lapin conserva sus códigos en el viaje de ida y vuelta por IFC.

## Parámetros compartidos

La pestaña **Parámetros compartidos** guarda las definiciones de parámetros del proyecto, de modo que un parámetro significa lo mismo en todas partes: etiquetas, tablas de planificación y tipos lo localizan por su nombre.

Una definición tiene un **Nombre**, un **Tipo** (texto, número, longitud, área, ángulo, booleano o lista de opciones), el **Conjunto de propiedades** al que va en IFC (vacío: `Lapin_Parameters`; un conjunto propio nunca empieza por `Pset_`, reservado por IFC para los suyos), sus **Opciones** para un parámetro de elección (separadas por comas) y una **Descripción**. **Nuevo** abre el formulario, **Añadir** o **Guardar** lo conserva, y un clic en un nombre lo edita. Eliminar una definición deja intactos los parámetros que ya están en los elementos.

Un parámetro que añada en Propiedades con el nombre de una definición toma automáticamente su tipo y su conjunto. **Exportar .lapinparams…** e **Importar .lapinparams…** llevan las definiciones a otro proyecto.

![Parámetros compartidos](shots/classifications-params.webp)
