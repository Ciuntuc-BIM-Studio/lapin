---
title: Muros de tierra (experimental)
order: 52.5
summary: Experimental. Muros de tapial, adobe, cob y bloques de tierra comprimida: su material, sus reglas prescriptivas (espesor, esbeltez, huecos, densidad de muros, zócalo, zuncho de coronación) y sus comprobaciones sobre el análisis estructural, mediante métodos públicos con sus propios valores.
---

> **Experimental.** Valores orientativos y métodos públicos; no sustituye al proyecto de un ingeniero cualificado; Ciuntuc BIM Studio no acepta responsabilidad alguna por los resultados.

**Muros de tierra…** en el grupo **Tierra (experimental)** de la pestaña **Estructura** abre los muros de tierra del proyecto: cada uno con sus reglas prescriptivas, medidas sobre el modelo, y sus comprobaciones de cálculo, obtenidas sobre el [análisis estructural](analysis.md).

![El cuadro de diálogo Muros de tierra](shots/earth-walls.webp)

Lapin **no incluye valores de ninguna norma** ni texto o tabla de norma alguna. Las comprobaciones son métodos públicos de ingeniería para fábrica no armada, aplicados a la tierra; cada coeficiente y cada límite es suyo, introducido desde la norma o la guía con la que proyecta. Donde Lapin tiene un valor por defecto, es un valor propio, redondo y orientativo, y así lo indica.

## El material de tierra

Un material es de tierra cuando su nombre o categoría lo indica (rammed earth, pisé, Stampflehm, pământ bătut, tapial, taipa, adobe, mud brick, Lehmstein, chirpici, vălătuci, cob, bauge, CSEB, CEB, BTC, light earth, Leichtlehm, wattle and daub, earth plaster), o cuando lleva el conjunto propio de Lapin **Lapin_Earth**. Un material IFC importado con un nombre así se lee como tierra solo para las comprobaciones; no se añade nada a los muros importados. Mientras no asigne a un material de tierra un color propio, se dibuja en un ocre cálido (#b3875c, el color de un muro de tapial) con aspecto rugoso y mate en 3D y en los renders; el color que fije en el material prevalece siempre.

La pestaña **Materiales** del cuadro de diálogo enumera los materiales de tierra y sus valores, cada uno con el origen desde donde se leyó:

![Los valores de un material de tierra](shots/earth-material.webp)

- **Técnica**: tapial, adobe, cob, bloques de tierra comprimida (CSEB), tierra aligerada, quincha o entramado vegetal embarrado, revoco de tierra. Las tres últimas no son portantes.
- **fc**: resistencia a compresión (MPa), característica o ensayada; **ft**: resistencia a tracción por flexión (0 o vacío: sin tracción); **c** y **μ**: cohesión y rozamiento en las juntas o tongadas; **E** (MPa); la **densidad** (kg/m³).
- **Estabilizante** (ninguno, cemento, cal, otro), **Ensayado**, y las clases de resistencia y aplicación tal como usted las denomine.
- **Valores orientativos** rellena fc y la densidad de la técnica a partir de publicaciones científicas: tapial fc 0,9 MPa (Bui & Morel 2014: 0,9–1,35 MPa), densidad 1900 kg/m³ (Gerard et al. 2015: 1732–2020 kg/m³); adobe 0,77 MPa (Varum et al.: muretes 0,77–1,57 MPa); cob 1,45 MPa y 1676 kg/m³ (tesis de Plymouth, sin verificar); CSEB 1,5 MPa (Auroville Earth Institute, húmedo, sin verificar). Sus propios valores prevalecen siempre.

Si no tiene un E propio, el E del material es **K_E · fc**, con K_E 150 por defecto (la relación E/fc de Bui & Morel 2014 para tapial, orientativa; **Valores de tierra → K_E**). ν es 0,22 (Bui & Morel 2014). Cada cambio es un paso de deshacer (`earth.setMaterial`).

## En el análisis

Los muros de tierra se analizan como láminas, igual que los muros de fábrica: elásticos lineales, isótropos, con el E del material. La tierra no resiste tracción; las láminas elásticas no modelan eso, y las comprobaciones siguientes lo tienen en cuenta. El bajo E de la tierra hace que los muros sean blandos, por lo que los forjados más rígidos apoyados sobre ellos atraen mayor carga: las notas de la ejecución lo advierten. Un muro que no indica nada sobre su función portante se considera portante cuando es de tierra, como en la fábrica.

Las **Comprobaciones** del análisis listan los muros de tierra en la tabla de muros, y **Colorear el modelo por aprovechamiento** los colorea, con el aviso bajo la leyenda:

![Muros de tierra coloreados por aprovechamiento](shots/earth-utilisation.webp)

## Las comprobaciones y de dónde procede cada una

Cada comprobación lee los esfuerzos de cada muro en su pie, a media altura y en su coronación en todas las combinaciones (las últimas; las características en el formato de tensiones admisibles), y conserva la más desfavorable.

- **Resistencia de cálculo** f_d según el **formato de seguridad** que elija: **Coeficientes parciales** f / γM (γM 2,0 por defecto: valor redondo orientativo de Lapin, no de una norma), **Reducción de capacidad** φ · f (φ en compresión, cortante y flexión: suyos, sin valor por defecto), **Tensiones admisibles** f / FS (FS suyo, sin valor por defecto; lee las combinaciones características). Sin su coeficiente, un formato no comprueba nada y lo indica.
- **Compresión en coronación y pie**: una sección que no resiste tracción soporta N con una excentricidad e únicamente sobre el ancho t − 2e, por lo que N_Rd = Φ · f_d · l · t con Φ = 1 − 2e/t, e = m/n + ea (ea = t/30 por defecto). Es el bloque de tensiones clásico de un material sin tracción (análisis de fábrica de Heyman).
- **Compresión con esbeltez a media altura**, según el **método Φ** que elija: **Pandeo elástico (como fábrica)**, la reducción que usan las comprobaciones de fábrica de Lapin, aplicada a la tierra por analogía; **Simplificado**: Φ = a − b (h_ef/t)², con sus a y b; **Su tabla k**: Φ = k(h_ef/t, e/t), su propia tabla, interpolada. h_ef = ρ h, ρ 1 por defecto (la altura libre).
- **Deslizamiento** en el plano del muro: ley de rozamiento de Coulomb en una junta o tongada, τ = c + μσ sobre la longitud comprimida (toda la longitud mientras e ≤ l/6, en caso contrario 3(l/2 − e)); V_Rd = factor · τ · t · l_c. **Lámina impermeable en el pie** toma ahí μ = 0; **Tope de cortante** limita τ.
- **Flexión en el plano del muro** con N: la zona comprimida como un bloque rectangular de α f_d (α 0,85 por defecto, de Lapin), x = N/(α f_d t), M_Rd = N (l − x)/2.
- **Flexión fuera del plano del muro**, por metro: el mismo bloque en el espesor, m_Rd = n (t − x)/2. **Permitir que cuente una ft ensayada** añade la fórmula elástica de Navier m_Rd = f_t,d t²/6 + n t/6, y se toma la mayor.
- **Aplastamiento bajo una barra** apoyada en el muro (una viga, un dintel, una vigueta): σ = F/(b a) ≤ f_d, con toda la fuerza del extremo, b el ancho de la barra y a la longitud de entrega (el espesor del muro por defecto).

## Las reglas prescriptivas

Medidas sobre el modelo en cada consulta, cada una frente al límite que indique en **Valores de tierra → Límites de las reglas prescriptivas** (no se incluye ninguno: si queda vacío, la regla se mide y no emite veredicto):

![Los valores de tierra](shots/earth-values.webp)

- **Espesor**: el del núcleo.
- **Esbeltez h/t**: h es la altura del muro menos su zona de zuncho de coronación.
- **Longitud sin arriostrar L/t**: el tramo más largo entre muros que lo arriostran (que acometen a 60° o más, con al menos la **Longitud de muro de arriostramiento**); la regla los nombra.
- **Plantas** con muros de tierra y **Altura de muro**.
- **Huecos**: el más ancho, su suma respecto a la longitud del muro, la distancia mínima a una esquina y el machón más estrecho entre dos huecos.
- **Densidad de muros por dirección**: el área en planta de los muros de tierra (L · t) según X y según Y (±30°) dividida por la superficie de los forjados de la planta.
- **Zuncho de coronación**: una zona de zuncho en la parte superior del tipo de muro, o una viga a lo largo de su coronación; **Se requiere zuncho de coronación** lo convierte en regla.
- **Altura de zócalo**: las zonas inferiores del tipo de un material que no sea tierra (una zona de zócalo de hormigón).

Un muro de tierra sobre un zócalo de hormigón bajo un zuncho de coronación es un tipo de muro por zonas corriente: **Añadir los tipos de muro orientativos** añade cuatro, orientativos: Tapial 450 sobre zócalo de hormigón, Adobe 400 + revoco de tierra 2 × 20, Cob 500, CSEB 300 + revoco de cal.

## Las propiedades del muro y la tabla

Un muro de tierra seleccionado muestra **Comprobaciones de tierra (experimental)** en sus propiedades: sus reglas, sus comprobaciones y el aviso. Una tabla del tipo **Muros de tierra (experimental)** lleva la tabla a una lámina y al PDF, con el aviso en su última fila.

Todo ello se deduce del modelo en cada consulta y nunca se almacena. Cada cambio de los valores de tierra es un paso de deshacer (`earth.setProject`); un invitado de una sesión compartida que tenga permiso de edición también puede cambiarlos.
