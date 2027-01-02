/** Ask Lapin's FAQ in Spanish (see ../faq.ts): an entry's questions, answer, button and keywords; the UI names are the ones of i18n/es.ts. */
import type { FaqTable } from '../faq';

const ES: FaqTable = {
  units: {
    q: ['¿Cómo cambio las unidades a metros, centímetros o pies?', '¿Puedo trabajar en pies y pulgadas?', '¿Dónde se ajusta la unidad de medida?'],
    keywords: ['unidad', 'unidades', 'metro', 'metros', 'centimetro', 'centimetros', 'milimetro', 'milimetros', 'pie', 'pies', 'pulgada', 'pulgadas', 'imperial', 'metrico', 'medida', 'medidas', 'longitud'],
    a: 'Gestionar → Normas de dibujo → Proyecto → Unidades (o haz clic en Unidades, abajo en la ventana): milímetros, centímetros, metros, pies y pulgadas, o pulgadas. Todas las longitudes de los paneles, de la entrada directa, de la línea de comandos y de las cotas la siguen; el proyecto guarda los metros por dentro, así que cambiarla nunca cambia el modelo. Un estilo de cota también puede tener su propia unidad.',
    label: 'Abrir Normas de dibujo',
  },
  'copy-move': {
    q: ['¿Cómo copio un muro?', '¿Cómo muevo un elemento?', 'Arrastro un muro y no pasa nada'],
    keywords: ['copiar', 'copia', 'copias', 'copio', 'duplicar', 'duplico', 'mover', 'muevo', 'desplazar', 'arrastrar', 'arrastro', 'pegar', 'clonar'],
    a: 'Selecciona el elemento y luego Copiar (o escribe CO y Intro): haz clic en un punto base y en un segundo punto; sigue copiando hasta Intro o Esc. Desplazar (M) funciona igual. O arrastra: arrastra la cruz del centro de un elemento seleccionado para moverlo; mantén Ctrl (⌘ en Mac) mientras lo arrastras para soltar una copia. Pulsar y soltar también da a una orden sus dos puntos.',
    label: 'Iniciar Copiar',
  },
  'import-dwg-pdf': {
    q: ['¿Puedo importar un DWG o un PDF?', '¿Cómo traigo un dibujo de CAD?', '¿Puedo calcar sobre un plano de AutoCAD?'],
    keywords: ['importar', 'importo', 'importacion', 'dwg', 'dxf', 'pdf', 'autocad', 'cad', 'dibujo', 'calcar', 'calco', 'fondo', 'plano', 'vincular'],
    a: 'DXF, sí: Dibujo → Importar DXF trae sus líneas al plano como dibujo al que puedes ajustarte y que puedes editar, y marcar «Como vínculo» en su diálogo mantiene el DXF vinculado, de solo lectura (Archivo → Vincular IFC hace lo mismo con un IFC). DWG también: Archivo → Importar DXF o DWG… lee, en el mismo diálogo, un DWG guardado por AutoCAD 2004 a 2018 (y por los programas que escriben esas versiones); sus tramas, cotas, elipses y splines aún no se leen de un DWG, así que para ellos, o para un DWG más antiguo o de 2007, guárdalo como DXF desde tu programa de CAD (Guardar como → DXF) e impórtalo. PDF o imagen: Archivo → Importar PDF o imagen… (o Dibujo → PDF o imagen) lo trae para calcar; las líneas de un PDF vectorial entran como dibujo a la escala en que se dibujó (Dibujado a 1:), sus imágenes y cualquier PNG o JPEG como imágenes translúcidas, y Dibujo → Escalar imagen da a una imagen su tamaño a partir de dos puntos.',
    label: 'Importar DXF',
  },
  'roof-gables': {
    q: ['¿Cómo hago un hastial en una cubierta?', '¿Cómo hago una mansarda o una cubierta quebrada?', '¿Por qué un muro atraviesa la cubierta?'],
    keywords: ['cubierta', 'cubiertas', 'tejado', 'techo', 'hastial', 'hastiales', 'mansarda', 'buhardilla', 'quebrada', 'alero', 'pendiente', 'muro', 'atraviesa'],
    a: 'Selecciona la cubierta: su sección en el inspector tiene la forma (a cuatro aguas, a dos aguas, a un agua, mansarda, plana), la pendiente y cada borde con su clase (alero o hastial), pendiente y vuelo. Una mansarda con bordes de hastial es una cubierta quebrada. Los muros del nivel de la cubierta se detienen bajo ella y suben solos hasta sus hastiales; un muro de otro nivel la sigue tras Arquitectura → Enlazar a cubierta (AR).',
    label: 'Ir a la pestaña Arquitectura',
  },
  levels: {
    q: ['¿Cómo añado un nivel o cambio su altura?', '¿Cómo creo una planta nueva?', '¿Dónde se ajustan las cotas de los niveles?'],
    keywords: ['nivel', 'niveles', 'planta', 'plantas', 'piso', 'pisos', 'altura', 'alturas', 'cota', 'cotas', 'sotano', 'base', 'superior', 'elevacion'],
    a: 'En el explorador del proyecto, Niveles → + añade un nivel encima. Selecciona un nivel para ver en el inspector su nivel de base y su nivel superior, por encima o por debajo de ±0,00; su altura es lo que hay entre ambos. Mover la base deja el nivel superior donde está.',
  },
  'sheets-pdf': {
    q: ['¿Cómo imprimo o exporto a PDF?', '¿Cómo preparo una lámina?', '¿Cómo exporto los planos?'],
    keywords: ['imprimir', 'impresion', 'pdf', 'exportar', 'exporto', 'lamina', 'laminas', 'hoja', 'hojas', 'papel', 'dxf', 'planos', 'maquetacion'],
    a: 'En el explorador del proyecto, Láminas → + crea una lámina; arrastra vistas sobre ella. En la barra de una lámina, PDF y DXF la exportan. Las vistas conservan su escala y siguen vinculadas al modelo.',
  },
  walls: {
    q: ['¿Cómo dibujo muros?', '¿Cómo cambio el tipo de un muro?'],
    keywords: ['muro', 'muros', 'pared', 'paredes', 'dibujar', 'dibujo', 'tipo', 'capas', 'espesor', 'grosor'],
    a: 'Arquitectura → Muro (o escribe WA): haz clic en el inicio y luego en cada esquina; Intro o Esc termina. Las esquinas se unen solas. El tipo (sus capas y su espesor) se elige en la barra mientras dibujas, o se cambia para un muro seleccionado en el inspector; Arquitectura → Tipos de muro edita los tipos.',
    label: 'Dibujar un muro',
  },
  stairs: {
    q: ['¿Cómo hago una escalera?', '¿Cómo dibujo una escalera?', '¿Cómo cambio la forma o los peldaños de una escalera?'],
    keywords: ['escalera', 'escaleras', 'peldano', 'peldanos', 'escalon', 'escalones', 'contrahuella', 'huella', 'tramo', 'meseta', 'descansillo', 'caracol', 'helicoidal'],
    a: 'Arquitectura → Escalera (ST): haz clic en el pie de la escalera (el centro de su primera contrahuella) y luego en un punto en la dirección en que sube; en una escalera en L o en U, un tercer clic, a izquierda o derecha, fija hacia dónde gira. Sube desde su nivel hasta el de arriba, y Lapin calcula las contrahuellas y las huellas a partir de la altura y de las reglas del tipo. Su forma (recta, con meseta, en L, en U, con peldaños compensados, de caracol, curva…), su ancho, sus reglas y su barandilla vienen del tipo: Arquitectura → Tipos de escalera, y Escalera por boceto dibuja cualquier contorno.',
    label: 'Dibujar una escalera',
  },
  'save-open': {
    q: ['¿Cómo guardo mi proyecto?', '¿Dónde está mi archivo?', '¿Cómo abro un proyecto?'],
    keywords: ['guardar', 'guardo', 'abrir', 'abro', 'archivo', 'archivos', 'fichero', 'proyecto', 'descargar', 'perdido', 'perdi', 'recuperar', 'recupero'],
    a: 'Archivo → Guardar (Ctrl S) escribe un archivo .lapin. En el escritorio lo guarda donde elegiste; en el navegador, Chrome y Edge guardan en el mismo archivo, Safari y Firefox lo descargan. El trabajo sin guardar se conserva sobre la marcha: tras un cierre inesperado, la pantalla de inicio ofrece recuperarlo.',
  },
  sections: {
    q: ['¿Cómo hago una sección?', '¿Cómo hago los alzados?'],
    keywords: ['seccion', 'secciones', 'corte', 'cortes', 'alzado', 'alzados', 'fachada', 'fachadas', 'vista', 'vistas'],
    a: 'En el explorador del proyecto, Secciones → + y dibuja la línea de corte en una planta (dos clics y luego el lado hacia el que mira); Alzados → + crea los cuatro alzados. Cada uno se abre en una pestaña y se dibuja a partir del modelo, siempre al día.',
  },
};

export default ES;
