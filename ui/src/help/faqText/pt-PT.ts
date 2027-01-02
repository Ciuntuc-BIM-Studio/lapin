/** Ask Lapin's FAQ in European Portuguese (see ../faq.ts): an entry's questions, answer, button and keywords; the UI names are the ones of i18n/pt-PT.ts. */
import type { FaqTable } from '../faq';

const PT_PT: FaqTable = {
  units: {
    q: ['Como mudo as unidades para metros, centímetros ou pés?', 'Posso trabalhar em pés e polegadas?', 'Onde fica a definição da unidade de medida?'],
    keywords: ['unidade', 'unidades', 'metro', 'metros', 'centimetro', 'centimetros', 'milimetro', 'milimetros', 'pe', 'pes', 'polegada', 'polegadas', 'imperial', 'metrico', 'medida', 'medidas', 'comprimento'],
    a: 'Gerir → Normas de desenho → Projecto → Unidades (ou clique em Unidades na parte de baixo da janela): milímetros, centímetros, metros, pés e polegadas, ou polegadas. Todos os comprimentos dos painéis, da introdução directa, da linha de comandos e das cotas seguem-na; o projecto guarda metros internamente, por isso mudá-la nunca altera o modelo. Um estilo de cota também pode ter a sua própria unidade.',
    label: 'Abrir Padrões de desenho',
  },
  'copy-move': {
    q: ['Como copio uma parede?', 'Como movo um elemento?', 'Arrasto uma parede e nada acontece'],
    keywords: ['copiar', 'copia', 'copias', 'copio', 'duplicar', 'duplico', 'mover', 'movo', 'deslocar', 'arrastar', 'arrasto', 'colar', 'clonar'],
    a: 'Seleccione o elemento e depois Copiar (ou escreva CO e Enter): clique num ponto base e num segundo ponto; continua a copiar até Enter ou Esc. Mover (M) funciona da mesma maneira. Ou arraste: arraste a cruz no meio de um elemento seleccionado para o mover e mantenha Ctrl (⌘ no Mac) ao arrastar para largar uma cópia. Premir e soltar também dá a um comando os seus dois pontos.',
    label: 'Iniciar Copiar',
  },
  'import-dwg-pdf': {
    q: ['Posso importar um DWG ou um PDF?', 'Como trago um desenho de CAD?', 'Posso decalcar sobre uma planta do AutoCAD?'],
    keywords: ['importar', 'importo', 'importacao', 'dwg', 'dxf', 'pdf', 'autocad', 'cad', 'desenho', 'decalcar', 'decalco', 'fundo', 'planta', 'ligar', 'ligacao'],
    a: 'DXF, sim: Desenho → Importar DXF traz as suas linhas para a planta como desenho ao qual se pode ajustar e que pode editar, e marcar „Como ligação” na sua caixa de diálogo mantém o DXF ligado, só de leitura (Ficheiro → Ligar IFC faz o mesmo com um IFC). DWG também: Ficheiro → Importar DXF ou DWG… lê, na mesma caixa de diálogo, um DWG guardado pelo AutoCAD 2004 a 2018 (e pelos programas que escrevem essas versões); as suas tramas, cotas, elipses e splines ainda não são lidas de um DWG, por isso, para elas, ou para um DWG mais antigo ou de 2007, guarde-o como DXF no seu programa de CAD (Guardar como → DXF) e importe-o. PDF ou imagem: Ficheiro → Importar PDF ou imagem… (ou Desenho → PDF ou imagem) traz o ficheiro para decalcar; as linhas de um PDF vectorial entram como desenho à escala a que foi desenhado (Escala do desenho 1:), as suas imagens e qualquer PNG ou JPEG como imagens translúcidas, e Desenho → Escalar imagem define o tamanho de uma imagem a partir de dois pontos.',
    label: 'Importar DXF',
  },
  'roof-gables': {
    q: ['Como faço uma empena numa cobertura?', 'Como faço uma mansarda ou uma cobertura quebrada?', 'Porque é que uma parede atravessa a cobertura?'],
    keywords: ['cobertura', 'coberturas', 'telhado', 'telhados', 'empena', 'empenas', 'oitao', 'mansarda', 'aguas', 'quebrada', 'beirado', 'beirados', 'inclinacao', 'pendente', 'parede', 'atravessa'],
    a: 'Seleccione a cobertura: a sua secção no inspector tem a forma (quatro águas, duas águas, uma água, mansarda, plana), a inclinação e cada aresta com o seu tipo (beirado ou empena), inclinação e beiral. Uma mansarda com arestas de empena é uma cobertura quebrada. As paredes do nível da cobertura param por baixo dela e sobem sozinhas até às suas empenas; uma parede de outro nível segue-a depois de Arquitectura → Anexar à cobertura (AR).',
    label: 'Ir para o separador Arquitectura',
  },
  levels: {
    q: ['Como adiciono um nível ou mudo a sua altura?', 'Como crio um piso novo?', 'Onde se ajustam as cotas dos níveis?'],
    keywords: ['nivel', 'niveis', 'piso', 'pisos', 'pavimento', 'pavimentos', 'andar', 'andares', 'altura', 'alturas', 'cota', 'cotas', 'cave', 'base', 'superior', 'elevacao'],
    a: 'No explorador do projecto, Níveis → + adiciona um nível acima. Seleccione um nível para ver no inspector o seu nível de base e o seu nível superior, acima ou abaixo de ±0,00; a altura é o que há entre os dois. Mover a base mantém o nível superior onde está.',
  },
  'sheets-pdf': {
    q: ['Como imprimo ou exporto para PDF?', 'Como preparo uma folha?', 'Como exporto as plantas?'],
    keywords: ['imprimir', 'impressao', 'pdf', 'exportar', 'exporto', 'folha', 'folhas', 'prancha', 'pranchas', 'papel', 'dxf', 'plantas', 'paginacao'],
    a: 'No explorador do projecto, Folhas → + cria uma folha; arraste vistas para cima dela. Na barra de uma folha, PDF e DXF exportam-na. As vistas mantêm a sua escala e continuam ligadas ao modelo.',
  },
  walls: {
    q: ['Como desenho paredes?', 'Como mudo o tipo de uma parede?'],
    keywords: ['parede', 'paredes', 'muro', 'muros', 'desenhar', 'desenho', 'tipo', 'camadas', 'espessura', 'largura'],
    a: 'Arquitectura → Parede (ou escreva WA): clique no início e depois em cada canto; Enter ou Esc termina. Os cantos unem-se sozinhos. O tipo (as suas camadas e a sua espessura) escolhe-se na barra enquanto desenha, ou altera-se para uma parede seleccionada no inspector; Arquitectura → Tipos de parede edita os tipos.',
    label: 'Desenhar uma parede',
  },
  stairs: {
    q: ['Como faço uma escada?', 'Como desenho uma escada?', 'Como mudo a forma ou os degraus de uma escada?'],
    keywords: ['escada', 'escadas', 'degrau', 'degraus', 'espelho', 'espelhos', 'lanco', 'lancos', 'patamar', 'patamares', 'caracol', 'helicoidal', 'leque'],
    a: 'Arquitectura → Escada (ST): clique no pé da escada (o meio do seu primeiro espelho) e depois num ponto na direcção em que ela sobe; numa escada em L ou em U, um terceiro clique, à esquerda ou à direita, define para onde ela vira. Sobe do seu piso até ao de cima, e o Lapin calcula os espelhos e os cobertores a partir da altura e das regras do tipo. A sua forma (recta, com patamar, em L, em U, com degraus de leque, caracol, curva…), a largura, as regras e o guarda-corpos vêm do tipo: Arquitectura → Tipos de escada, e Escada por esboço desenha qualquer contorno.',
    label: 'Desenhar uma escada',
  },
  'save-open': {
    q: ['Como guardo o meu projecto?', 'Onde está o meu ficheiro?', 'Como abro um projecto?'],
    keywords: ['guardar', 'guardo', 'gravar', 'abrir', 'abro', 'ficheiro', 'ficheiros', 'projecto', 'projectos', 'projeto', 'descarregar', 'perdido', 'perdi', 'recuperar', 'recupero'],
    a: 'Ficheiro → Guardar (Ctrl S) escreve um ficheiro .lapin. No computador guarda onde escolheu; no navegador, o Chrome e o Edge guardam no mesmo ficheiro, o Safari e o Firefox descarregam-no. O trabalho não guardado é conservado à medida que avança: depois de um encerramento inesperado, o ecrã inicial oferece recuperá-lo.',
  },
  sections: {
    q: ['Como faço um corte?', 'Como faço os alçados?'],
    keywords: ['corte', 'cortes', 'seccao', 'seccoes', 'secao', 'alcado', 'alcados', 'fachada', 'fachadas', 'vista', 'vistas'],
    a: 'No explorador do projecto, Cortes → + e desenhe a linha de corte numa planta (dois cliques e depois o lado para onde olha); Alçados → + cria os quatro alçados. Cada um abre-se num separador e é desenhado a partir do modelo, sempre actualizado.',
  },
};

export default PT_PT;
