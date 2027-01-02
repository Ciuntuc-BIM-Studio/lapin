/** Ask Lapin's FAQ in Brazilian Portuguese (see ../faq.ts): an entry's questions, answer, button and keywords; the UI names are the ones of i18n/pt.ts. */
import type { FaqTable } from '../faq';

const PT: FaqTable = {
  units: {
    q: ['Como mudo as unidades para metros, centímetros ou pés?', 'Posso trabalhar em pés e polegadas?', 'Onde fica a configuração da unidade de medida?'],
    keywords: ['unidade', 'unidades', 'metro', 'metros', 'centimetro', 'centimetros', 'milimetro', 'milimetros', 'pe', 'pes', 'polegada', 'polegadas', 'imperial', 'metrico', 'medida', 'medidas', 'comprimento'],
    a: 'Gerenciar → Padrões de desenho → Projeto → Unidades (ou clique em Unidades na parte de baixo da janela): milímetros, centímetros, metros, pés e polegadas, ou polegadas. Todos os comprimentos dos painéis, da entrada direta, da linha de comando e das cotas a seguem; o projeto guarda metros internamente, então mudá-la nunca altera o modelo. Um estilo de cota também pode ter a sua própria unidade.',
    label: 'Abrir Padrões de desenho',
  },
  'copy-move': {
    q: ['Como copio uma parede?', 'Como movo um elemento?', 'Arrasto uma parede e nada acontece'],
    keywords: ['copiar', 'copia', 'copias', 'copio', 'duplicar', 'duplico', 'mover', 'movo', 'deslocar', 'arrastar', 'arrasto', 'colar', 'clonar'],
    a: 'Selecione o elemento e depois Copiar (ou digite CO e Enter): clique em um ponto base e em um segundo ponto; ele continua copiando até Enter ou Esc. Mover (M) funciona do mesmo jeito. Ou arraste: arraste a cruz no meio de um elemento selecionado para movê-lo, e segure Ctrl (⌘ no Mac) ao arrastar para soltar uma cópia. Pressionar e soltar também dá a um comando os seus dois pontos.',
    label: 'Iniciar Copiar',
  },
  'import-dwg-pdf': {
    q: ['Posso importar um DWG ou um PDF?', 'Como trago um desenho de CAD?', 'Posso decalcar sobre uma planta do AutoCAD?'],
    keywords: ['importar', 'importo', 'importacao', 'dwg', 'dxf', 'pdf', 'autocad', 'cad', 'desenho', 'decalcar', 'decalco', 'fundo', 'planta', 'vincular'],
    a: 'DXF, sim: Desenho → Importar DXF traz as suas linhas para a planta como desenho ao qual você pode se ajustar e que pode editar, e marcar „Como vínculo” na sua caixa de diálogo mantém o DXF vinculado, somente leitura (Arquivo → Vincular IFC faz o mesmo com um IFC). DWG também: Arquivo → Importar DXF ou DWG… lê, na mesma caixa de diálogo, um DWG salvo pelo AutoCAD 2004 a 2018 (e pelos programas que gravam essas versões); as suas hachuras, cotas, elipses e splines ainda não são lidas de um DWG, então, para elas, ou para um DWG mais antigo ou de 2007, salve-o como DXF no seu programa de CAD (Salvar como → DXF) e importe-o. PDF ou imagem: Arquivo → Importar PDF ou imagem… (ou Desenho → PDF ou imagem) traz o arquivo para decalcar; as linhas de um PDF vetorial entram como desenho na escala em que foi desenhado (Desenhado a 1:), as suas imagens e qualquer PNG ou JPEG como imagens translúcidas, e Desenho → Escalar imagem define o tamanho de uma imagem a partir de dois pontos.',
    label: 'Importar DXF',
  },
  'roof-gables': {
    q: ['Como faço uma empena em um telhado?', 'Como faço uma mansarda ou um telhado quebrado?', 'Por que uma parede atravessa o telhado?'],
    keywords: ['telhado', 'telhados', 'cobertura', 'empena', 'empenas', 'oitao', 'mansarda', 'agua', 'aguas', 'quebrado', 'beiral', 'beirais', 'inclinacao', 'declive', 'parede', 'atravessa'],
    a: 'Selecione o telhado: a sua seção no inspetor tem a forma (quatro águas, duas águas, uma água, mansarda, plano), a inclinação e cada borda com o seu tipo (beiral ou empena), inclinação e balanço. Uma mansarda com bordas de empena é um telhado quebrado. As paredes do nível do telhado param sob ele e sobem sozinhas até as suas empenas; uma parede de outro nível o segue depois de Arquitetura → Anexar ao telhado (AR).',
    label: 'Ir para a guia Arquitetura',
  },
  levels: {
    q: ['Como adiciono um nível ou mudo a sua altura?', 'Como crio um pavimento novo?', 'Onde se ajustam as cotas dos níveis?'],
    keywords: ['nivel', 'niveis', 'pavimento', 'pavimentos', 'andar', 'andares', 'piso', 'pisos', 'altura', 'alturas', 'cota', 'cotas', 'subsolo', 'base', 'superior', 'elevacao'],
    a: 'No navegador do projeto, Níveis → + adiciona um nível acima. Selecione um nível para ver no inspetor o seu nível de base e o seu nível superior, acima ou abaixo de ±0,00; a altura é o que há entre os dois. Mover a base mantém o nível superior onde está.',
  },
  'sheets-pdf': {
    q: ['Como imprimo ou exporto para PDF?', 'Como monto uma prancha?', 'Como exporto as plantas?'],
    keywords: ['imprimir', 'impressao', 'pdf', 'exportar', 'exporto', 'prancha', 'pranchas', 'folha', 'folhas', 'papel', 'dxf', 'plantas', 'diagramacao'],
    a: 'No navegador do projeto, Pranchas → + cria uma prancha; arraste vistas para ela. Na barra de uma prancha, PDF e DXF a exportam. As vistas mantêm a sua escala e continuam vinculadas ao modelo.',
  },
  walls: {
    q: ['Como desenho paredes?', 'Como mudo o tipo de uma parede?'],
    keywords: ['parede', 'paredes', 'muro', 'muros', 'desenhar', 'desenho', 'tipo', 'camadas', 'espessura', 'largura'],
    a: 'Arquitetura → Parede (ou digite WA): clique no início e depois em cada canto; Enter ou Esc termina. Os cantos se unem sozinhos. O tipo (as suas camadas e a sua espessura) é escolhido na barra enquanto você desenha, ou alterado para uma parede selecionada no inspetor; Arquitetura → Tipos de parede edita os tipos.',
    label: 'Desenhar uma parede',
  },
  stairs: {
    q: ['Como faço uma escada?', 'Como desenho uma escada?', 'Como mudo a forma ou os degraus de uma escada?'],
    keywords: ['escada', 'escadas', 'degrau', 'degraus', 'espelho', 'espelhos', 'lance', 'lances', 'patamar', 'patamares', 'caracol', 'helicoidal', 'leque'],
    a: 'Arquitetura → Escada (ST): clique no pé da escada (o meio do seu primeiro espelho) e depois em um ponto na direção em que ela sobe; em uma escada em L ou em U, um terceiro clique, à esquerda ou à direita, define para onde ela vira. Ela sobe do seu pavimento até o de cima, e o Lapin calcula os espelhos e os pisos a partir da altura e das regras do tipo. A sua forma (reta, com patamar, em L, em U, com degraus em leque, caracol, curva…), a largura, as regras e o guarda-corpo vêm do tipo: Arquitetura → Tipos de escada, e Escada por esboço desenha qualquer contorno.',
    label: 'Desenhar uma escada',
  },
  'save-open': {
    q: ['Como salvo o meu projeto?', 'Onde está o meu arquivo?', 'Como abro um projeto?'],
    keywords: ['salvar', 'salvo', 'abrir', 'abro', 'arquivo', 'arquivos', 'projeto', 'projetos', 'baixar', 'perdido', 'perdi', 'recuperar', 'recupero', 'gravar'],
    a: 'Arquivo → Salvar (Ctrl S) grava um arquivo .lapin. No desktop ele salva onde você escolheu; no navegador, o Chrome e o Edge salvam no mesmo arquivo, o Safari e o Firefox o baixam. O trabalho não salvo é guardado aos poucos: depois de um fechamento inesperado, a tela inicial oferece recuperá-lo.',
  },
  sections: {
    q: ['Como faço um corte?', 'Como faço as elevações?'],
    keywords: ['corte', 'cortes', 'secao', 'secoes', 'elevacao', 'elevacoes', 'fachada', 'fachadas', 'vista', 'vistas'],
    a: 'No navegador do projeto, Cortes → + e desenhe a linha de corte em uma planta (dois cliques e depois o lado para onde ele olha); Elevações → + cria as quatro elevações. Cada uma abre em uma guia e é desenhada a partir do modelo, sempre atualizada.',
  },
};

export default PT;
