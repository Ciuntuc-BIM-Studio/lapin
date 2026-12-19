---
title: Jardín y pequeña granja (experimental)
order: 52.2
summary: Experimental. Bancales de huerto, hileras de cultivo y parcelas agrícolas sembrados con cultivos habituales en Rumanía, invernaderos túnel e invernaderos sencillos sobre ellos, contabilizados y dibujados en planta y en 3D. Valores orientativos, gratuito y sin fines comerciales.
---

> **Experimental.** Primera etapa de un plan más amplio (calendario, sol y suelo, vecindad, riego, rendimiento): sus valores y comportamiento cambiarán. Todos los valores de cultivos e invernaderos son **orientativos**: compruébelos para su lugar, variedad y proveedor, y modifíquelos. Un invernadero aquí **no es un cálculo estructural**: compruebe su estructura, anclaje y cubierta frente al viento y la nieve de su emplazamiento. Ofrecido de forma gratuita y sin fines comerciales.

El grupo **Huerto** de la pestaña **Emplazamiento** dibuja un jardín, huerto o pequeña granja sobre el terreno: bancales, hileras y parcelas sembrados con cultivos, e invernaderos túnel e invernaderos sobre ellos. Lapin cuenta las plantas, las superficies y la primera cosecha, así como los arcos, láminas, paneles y estacas de los invernaderos, en cada consulta, a partir de lo dibujado.

![Un huerto: bancales en zonas, una hilera de tomates, una parcela de maíz y un invernadero túnel lleno de bancales](shots/garden-plan.webp)

## Bancales, hileras y parcelas

- **Bancal de huerto** (GD): su contorno, sembrado en hileras transversales con el cultivo elegido.
- **Hilera de cultivo** (GW): un trazado, un cultivo a lo largo de él, una o más hileras paralelas.
- **Parcela** (GF): un contorno sembrado con un cultivo extensivo (maíz, patatas, trigo).

Mientras una herramienta está activa, Propiedades muestra el cultivo que siembra. Un bancal se siembra en hileras paralelas a su lado más largo, o en la dirección que indique (**Dirección de las hileras**), a medio espaciado hacia dentro de sus bordes, con tantas plantas como quepan según el marco de plantación del cultivo en la hilera y entre hileras.

Un bancal puede dividirse en **zonas** paralelas: cada zona con un cultivo, su fracción del ancho del bancal y su propio espaciado o el del cultivo. **Elevado** levanta un bancal elevado, dibujando su tierra bajo las plantas. **Fecha de plantación** da la primera cosecha (la fecha más los días del cultivo). **Semilla** es la variante de colocación del bancal: la misma semilla hace crecer siempre el bancal igual, otra mueve un poco las plantas, nunca su número.

![Las zonas de un bancal, sus plantas y su primera cosecha](shots/garden-bed-properties.webp)

Las plantas se apoyan sobre el terreno (véase [El emplazamiento y sus datos](site.md)), o si no hay terreno sobre la planta. Arrastre los pinzamientos del contorno de un bancal para modificarlo; cada cambio es un paso de deshacer.

## Qué se contabiliza

No se almacena nada: las plantas y la superficie de cada cultivo, las hileras y su longitud, y la primera cosecha se calculan cada vez que se consultan. Aparecen en Propiedades, en las mediciones (`Lapin_GardenQuantities`) y en la **Calendario del huerto** (Ejecución → Tablas…): una fila por bancal y cultivo, con los totales.

## La biblioteca de cultivos

**Biblioteca de cultivos** enumera unos setenta y cuatro cultivos habituales en Rumanía: hortalizas (maíz, patatas, tomates, pimientos, pepinos, judías, cebollas, ajos, coles, zanahorias, perejil, eneldo, lechugas, calabacines, calabazas, girasoles…), cultivos de campo, hierbas aromáticas, flores (claveles chinos, caléndulas, zinnias, petunias, rosales, tulipanes, lavanda…) y fresas, cada uno con sus nombres en inglés, rumano y latín, su familia, altura, porte, marco de plantación, días hasta la cosecha, sol, heladas y pH del suelo.

![La biblioteca de cultivos](shots/garden-crop-library.webp)

Los valores forman la tabla orientativa propia de Lapin, redondeada a partir de la práctica hortícola general. Modifique un cultivo y pulse **Guardar en este proyecto**: el proyecto conserva su propia copia, que usan sus bancales; **Volver a los valores de Lapin** recupera los de Lapin. Añada sus propios cultivos y **Exporte…** o **Importe…** los cultivos del proyecto como archivo para llevarlos a otro proyecto.

## Invernaderos túnel e invernaderos

**Invernadero** (GH) dibuja un invernadero túnel o un invernadero del tipo elegido: dos puntos a lo largo de un lado largo y un tercero del lado hacia el que se levanta (su ancho). La trasera de un adosado es el lado dibujado. Mientras la herramienta está activa, Propiedades muestra el tipo que dibuja y su vista previa generada por el motor.

Cuatro clases: un invernadero túnel de arco redondo (semicircular, o semielíptico cuando su altura no es la mitad de su ancho), un invernadero túnel de arco gótico (ojival), un invernadero a dos aguas y un invernadero adosado. **Tipos de invernadero** abre el configurador: los seis tipos de Lapin (un túnel de 6 × 20 m a 1,5 m, uno elíptico de 4 × 10 m, uno gótico de 8 × 30 m, un invernadero de policarbonato de 3 × 4 m, uno de vidrio y madera de 3,2 × 6 m, y un adosado de 2 × 4 m) y los propios del proyecto, con la vista previa del motor en planta, sección y 3D.

![El configurador de invernaderos](shots/garden-greenhouse-types.webp)

Un tipo define el ancho, la longitud y la altura, los pilares laterales o muretes, la separación de arcos o pórticos, los perfiles (tubo redondo o rectangular, madera), correas y cruces de arriostramiento, la cubierta (lámina de polietileno en una o dos capas, placas de policarbonato o paneles de vidrio), las puertas en cada hastial, laterales enrollables y ventilaciones, y el anclaje (piquetas al terreno, zócalo sobre piquetas, zapata corrida de hormigón). El invernadero dibujado conserva su propia longitud y anchura; sus pinzamientos mueven sus extremos y lados, y **Girar** o su **Giro** lo rotan.

Un bancal cuyo centro queda bajo un invernadero está **protegido**. **Llenar con bancales** dispone bancales a lo largo del invernadero con pasillos entre ellos, en un solo paso.

![Las mediciones de un invernadero túnel](shots/garden-greenhouse-properties.webp)

Qué mide un invernadero, de forma orientativa: sus arcos o pórticos, las barras por función y perfil con su longitud y peso, la lámina (su desarrollo sobre el arco con el enterrado, el rollo a pedir, su área con solapes y testeros) o los paneles en que se despieza cada cara y las placas de las que proceden, las puertas, ventilaciones y piquetas, la superficie cubierta, el volumen de aire y los bancales que hay debajo. En Propiedades, en `Lapin_GreenhouseQuantities`, y en la **Tabla de invernaderos** y **Elementos del invernadero**.

## En 3D

Las plantas se dibujan una a una, o como franjas de hilera, o como un bloque por zona en una parcela grande. En la vista realista, las hileras de hortalizas, el maíz y las flores crecen como plantas detalladas. Un invernadero muestra su estructura, sus puertas y ventilaciones, y su cubierta translúcida.

![El jardín en 3D](shots/garden-3d.webp)

## En IFC

Un bancal es un `IfcGeographicElement` (VEGETATION), igual que las plantaciones. Un invernadero es un `IfcElementAssembly` (Polytunnel, Gothic polytunnel, Gable greenhouse, Lean-to greenhouse) compuesto por sus barras, cubiertas o placas, puertas, ventanas (ventilaciones), anclajes al terreno y cimentación; cada parte conserva su GlobalId cuando cambian los valores del invernadero.

## La extensión Garden

El jardín se ofreció inicialmente como la extensión *Garden and small farm (experimental)*. Lapin ahora la lleva integrada: los proyectos hechos con la extensión se abren sin cambios y la extensión, si estaba instalada, se deja desactivada al inicio (**Extensiones** indica el motivo). Desinstálela allí.
