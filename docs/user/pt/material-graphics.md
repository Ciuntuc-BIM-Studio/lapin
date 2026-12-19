---
title: Gráficos dos materiais
order: 91
summary: Defina como cada material é hachurado, preenchido e contornado em cortes, plantas e elevações, em tamanho real e por escala; escolha, edite e compartilhe padrões de materiais; conjuntos de gráficos por estilo de vista; padrões de hachura desenhados por você.
---

Um desenho é tão bom quanto a forma como os seus materiais aparecem. Cada material define como é desenhado, e um **padrão de materiais** define-o para todos os materiais que nada definem: a hachura do tijolo, o pontilhado do concreto, os laços do isolamento. Você pode configurar tudo manualmente, escolher um padrão ou fazer ambos.

## Os três tipos de vista

Cada material tem os seus gráficos três vezes, em **Gerenciar → Materiais → Gráficos 2D**:

- **Corte (seção)**: o que um corte, e as camadas cortadas de uma parede ou piso em qualquer vista, mostram.
- **Corte (planta)**: o mesmo em uma planta. Parte do corte em seção e altera apenas os campos que você definir.
- **Elevação**: as faces que uma elevação ou um corte veem além do plano de corte.

![Os gráficos de um material: os três tipos de vista, a pré-visualização e a hachura](shots/material-graphics-hatch.webp)

O que você deixar sem definir vem do padrão do material e, depois, do seu nome, como antes. Um campo que você definiu tem o rótulo em negrito e uma seta para retorná-lo ao padrão; o valor padrão aparece como texto cinza no campo.

![Um tipo de parede cortado em seção: tijolo hachurado a 0,35 mm, um segundo padrão por baixo](shots/material-graphics-section.webp)

## Hachura

- **Padrão**, **Escala** e **Ângulo**. **Alinhar**: *Com o elemento* (em planta, a hachura gira com cada parede: uma parede a 30° tem as suas linhas de 45° a 75°, as suas fiadas ao longo dela, e as hachuras das camadas continuam de uma camada para a seguinte), *Fixo na vista* (a hachura mantém o seu ângulo na folha qualquer que seja o da parede, e continua de um elemento para o seguinte) ou *Cada camada* (começa em cada faixa, ao longo da sua aresta mais longa). Com *Cada camada*, **Começar em** escolhe onde ao longo da largura da camada ela começa: a **Aresta mais longa** da faixa (como antes), a **Face exterior** (o lado voltado para a primeira camada do elemento: o exterior de uma parede, o topo de um piso ou telhado) ou a **Face interior**. O padrão então se assenta a partir dessa face para dentro da camada, de modo que um padrão de blocos em tamanho real cuja fiada tenha a altura da espessura da camada a preenche exatamente, uma fiada por camada, tanto em plantas quanto em cortes. Uma camada sem outra camada ao lado na vista (uma parede de uma única camada) começa na sua aresta mais longa. O **Ângulo** gira-a ainda mais. Um projeto criado desde novembro de 2026 alinha com o elemento, a menos que um material indique o contrário; um projeto salvo antes mantém as suas hachuras fixas na vista, como as desenhava, até que você defina um material como *Com o elemento*. Lajes, pilares e tudo em um corte não têm eixo na vista e desenham *Com o elemento* como *Fixo na vista*; a hachura de uma parede curva segue a sua corda.
- **Isolamento** (o padrão BATT) é o símbolo de manta de lã mineral: uma cadeia de gotas, uma com a cabeça arredondada contra uma face da camada, a seguinte contra a outra face. As cabeças de cada face tocam-se entre si, e os dois lados retos de cada gota cruzam a camada até uma ponta aguda onde as duas cabeças da outra face se encontram, de modo que os lados formam um ziguezague de pares paralelos. As cabeças têm 0,4 da largura da camada, e a largura do laço é ajustada para que um número inteiro de laços preencha a camada de ponta a ponta, sem meio laço em nenhuma extremidade. Apenas laços inteiros são desenhados. Onde camadas do mesmo isolamento e espessura de duas paredes se encontram em um canto (em meia-esquadria ou de topo, desde uma curva suave até um canto agudo de 45°), a manta contorna-o como uma só: a cadeia de cada parede vai até o canto interno, e os laços giram ao redor dele, as pontas contornando o canto interno e as cabeças contra as faces externas, cada lado de cada laço paralelo aos vizinhos. Em um ângulo reto, isso forma um laço na diagonal, com a cabeça preenchendo o canto externo. Onde uma camada é cortada por uma abertura, termina livremente, encontra outra parede em T, ou encontra uma camada de outra espessura ou um canto mais agudo, a cadeia termina em um laço inteiro tão próximo da extremidade quanto couber. Em planta, segue ao longo do próprio eixo de cada parede, em qualquer ângulo e contornando uma parede curva (as cabeças acompanham o arco), entre as faces da camada quaisquer que sejam os cortes das extremidades. A primeira cabeça fica contra a face esquerda da camada, vista a partir do início da parede (em uma faixa isolada, a sua face superior, ou a sua face esquerda quando corre para cima na página); um **ângulo** de hachura de 180 coloca-a na outra face (em um canto, a curva decide contra qual face as cabeças se apoiam), e a **escala** da hachura torna os laços mais largos (até 1,15) ou mais estreitos (até 0,5). Em IFC é gravado como a hachura de linhas mais próxima, chamada BATT, que o Lapin lê de volta.
- **Outros padrões de isolamento** podem ser escolhidos na lista de hachuras (nenhum é atribuído pelo nome de um material; lã mineral continua BATT, EPS, XPS e PIR RIGID): FOAMBOARD (uma grade de círculos), REFLECTIVE (fileiras de ziguezagues), BLANKET (uma treliça fechada de losangos), FIBERGLASS (fileiras de escamas), BLOWNIN (um favo de mel), RIGIDFOAM (quadrados arredondados com pequenos losangos nos cantos), ACOUSTIC (fileiras entrelaçadas de ovais pontiagudos), RIGIDFIBER (faixas de linhas cruzando em ângulos rasos) e COTTONFIBER (uma treliça de lentes alongadas). A escala define o seu tamanho, como em qualquer hachura. Os círculos de FOAMBOARD e os quadrados e losangos de RIGIDFOAM são desenhados inteiros ou não são desenhados onde a camada termina, nunca cortados ao meio.
- **Cor**: automático é a cor da categoria.
- **Espessura, mm**: a largura das linhas da hachura no papel, da série ISO (0,13, 0,18, 0,25, 0,35, 0,5, 0,7, 1,0) ou qualquer valor de 0,05 a 5. Prevalece sobre **Pena**.
- **Tipo de linha**: contínua, tracejada, pontilhada ou uma sua; **padrão** retira novamente o tipo de linha próprio do material.
- **Opacidade** e **Meio-tom**: a hachura em tom mais claro, como fundo.

![Cada camada, iniciada na face exterior](shots/material-graphics-layer-face.webp)

![Uma parede de blocos em seção: uma fiada de blocos ao longo da camada, a partir da face exterior](shots/material-graphics-layer-face-section.webp)

![O fundo: preenchimento e um segundo padrão](shots/material-graphics-background.webp)

## Fundo, contorno e separadores

- **Preenchimento**: *nenhum*, a *cor do material* ou uma cor sua, com a sua **opacidade**. Um preenchimento sem hachura é um tom liso.
- **Segundo padrão**: uma hachura sob a primeira, com a sua própria escala, ângulo, cor e espessura, como os padrões de fundo e primeiro plano do Revit.
- **Contorno de corte** e **Linhas separadoras**: a cor, a espessura e o tipo de linha do contorno ao redor de um elemento cortado e da linha entre duas camadas. Onde dois materiais se encontram e ambos definem uma espessura, vence a mais pesada.

![O contorno de corte e as linhas separadoras](shots/material-graphics-lines.webp)

A **pré-visualização** no topo desenha o material entre dois vizinhos lisos (**Tira**) ou como uma faixa entre camadas (**Faixa**), na escala que você escolher, pelo mesmo código que uma vista.

![A pré-visualização, em 1:50](shots/material-graphics-preview.webp)

## Vários materiais e cópia

Marque as caixas ao lado de vários materiais e **Alterações vão para todos** eles, em um único passo de desfazer. **Copiar gráficos de…** aplica os gráficos próprios de outro material (seção, planta e elevação) ao material atual ou aos marcados.

![Dois materiais marcados: uma alteração vai para ambos](shots/material-multi.webp)

![Copiar gráficos de outro material](shots/material-copy-graphics.webp)

O mesmo editor abre ao lado da amostra de hachura de uma camada em **Tipos de parede** e **Tipos de piso**, para que você possa alterar um material onde o escolhe.

![O editor de gráficos ao lado da amostra de uma camada](shots/layer-swatch-graphics.webp)

## Padrões em tamanho real e de desenho

Um padrão é em milímetros de **papel** (*Desenho*: o mesmo espaçamento em todas as escalas, como para um corte) ou em milímetros **reais** (*Tamanho real*: uma fiada de tijolos tem 63 mm de altura em 1:20, 1:50 e 1:100, portanto fica mais fina à medida que a escala diminui). **Unidades** nos gráficos do material faz essa escolha; *do próprio padrão* segue o padrão. Em tamanho real, **Escala** 1 é o tamanho real do objeto, 2 é duas vezes maior.

Portanto, uma hachura que deve manter a sua proporção com o desenho quando a escala da vista muda (definida em 1:50, o mesmo padrão sobre o objeto em 1:100 e 1:10) é de **Tamanho real**; uma de **Desenho** mantém em vez disso a sua aparência no papel, com o mesmo espaçamento em milímetros em todas as escalas. Uma hachura que você mesmo desenha (**Desenho → Hachura**) tem as mesmas **Unidades** nas suas propriedades: escolher outra mantém a sua aparência na escala da vista atual (escala 1 em unidades de desenho em 1:50 torna-se 50 em tamanho real) e, a partir daí, acompanha a escala conforme você escolheu.

O Lapin inclui padrões em tamanho real: tijolo aparente em três formatos (240 × 63, 240 × 71 e 215 × 65), blocos, ladrilhos de 300 e 600 mm, tábuas, pedra, telhas e cobertura metálica de junta agrafada. As fachadas e os acabamentos de piso de um projeto novo adotam-nos pelos nomes dos materiais; um projeto criado antes mantém as hachuras de desenho que tinha.

**Espaçamento mín. de hachura** (**Configurações da vista**, **Gerenciar → Estilos de vista**) impede que uma hachura em tamanho real vire uma mancha de tinta: linhas mais próximas do que isso no papel (padrão 0,7 mm) não são desenhadas, e a área aparece como um contorno com preenchimento liso. 0 desenha todas as linhas.

### Origem da hachura

Um padrão em tamanho real começa as suas fiadas na base do elemento, de modo que os tijolos de uma parede continuam na seguinte. Para começá-las em outro lugar, selecione o elemento: **Origem da hachura** no painel de propriedades (na aba **2D / Vista**) aceita dois comprimentos, ao longo do elemento e para cima a partir da sua base, e **automático** é a base.

![A linha Origem da hachura no painel de propriedades](shots/hatch-origin-panel.webp)

Em uma planta, uma elevação ou um corte, um elemento selecionado também mostra uma **alça de origem da hachura**: arraste-a para onde uma fiada deve começar.

A origem move a hachura de corte em planta também: ao longo do eixo de uma parede quando a hachura acompanha o elemento e, quando a hachura é *Fixa na vista*, a partir do ponto que a alça mostra (ao longo do eixo e à sua esquerda para uma parede ou viga, para a direita e para cima a partir do canto inferior esquerdo para um pilar ou laje), de modo que um padrão personalizado se alinhe com o elemento em vez da origem do desenho. Em um corte, e para uma laje ou pilar em planta, o mesmo vale para uma hachura *Com o elemento*, que ali é lançada a partir da vista: todas as camadas do elemento movem-se com a origem, inclusive os seus próprios padrões. Uma hachura em *Cada camada* move-se ao longo da camada a partir da origem e permanece na sua própria aresta ou face transversalmente. Sem uma origem definida, a hachura é desenhada como antes.

Um ambiente também tem uma, para a hachura do acabamento do piso em planta: para a direita e para cima a partir do canto inferior esquerdo do seu contorno, com **No canto** para começar os ladrilhos no seu canto (veja [Ambientes](rooms.md#room-finishes)).

![A alça de origem da hachura em uma parede selecionada](shots/hatch-origin-grip.webp)

## Por escala

Um desenho em 1:200 não deve ter o mesmo aspecto de um em 1:20. **Por escala** na parte inferior dos gráficos guarda etapas; cada uma tem um intervalo (*de 1:*, *até 1:*) e os campos que altera. A primeira etapa que cobre a escala da vista vence e altera apenas os campos que define. **Simplificar em escalas pequenas** adiciona duas etapas (preenchimento cinza liso a partir de 1:100, sólido a partir de 1:200) para editar. O olho em uma etapa mostra a pré-visualização na sua escala. Para separar as linhas do núcleo e do revestimento de um mesmo tipo de parede, quaisquer que sejam os seus materiais, uma camada do tipo tem as suas próprias **Penas por escala** em [Tipos de parede](walls.md#wall-types).

![Etapas por escala](shots/material-graphics-steps.webp)

### Corte em escala pequena

Para uma vista inteira, **Corte em escala pequena** em **Configurações da vista** (e cada estilo em **Estilos de vista**) escolhe o que os elementos cortados desenham a partir de uma escala (**a partir de 1:**, padrão 1:200):

- **Como o material**: nada muda.
- **Sólido**: cada elemento como uma única área em uma cor.
- **Apenas contorno**: sem hachura, sem preenchimento, apenas o contorno do elemento.
- **Apenas núcleo**: a camada do núcleo preenchida, as demais camadas vazias, todas as linhas mantidas.

![As configurações da vista: espaçamento mínimo de hachura, corte em escala pequena e conjunto de gráficos de materiais](shots/view-material-graphics.webp)

![O mesmo em Estilos de vista](shots/view-styles-material-graphics.webp)

## Padrões de materiais

Um padrão é uma lista de regras, cada uma associando nomes de materiais (em vários idiomas, ou uma categoria) e atribuindo gráficos. **Gerenciar → Padrões de materiais…** (também **Materiais → Padrões de materiais…**) lista-os. A descrição de um padrão mostra a sua primeira linha; **Mais informações** desdobra o restante. Aberta a partir de **Materiais** ou de **Padrões de desenho → Materiais**, a caixa de diálogo tem **Voltar a Materiais** (no material em que você estava) ou **Voltar a Padrões de desenho** ao lado do título e, tal como Materiais, pode ser redimensionada pelo canto inferior direito.

![Os padrões: o do próprio Lapin e quatro normas](shots/material-standards.webp)

- **Integrados:** *Lapin* (1.2, o aspecto padrão, que também lê nomes em italiano e evita que asfalto e aparelhos de apoio elastoméricos nomeados em italiano, espanhol, francês, alemão, português ou polonês sejam desenhados como membrana ou como concreto; 1.0 é o que projetos criados antes de 18.11.2026 mantêm), *ISO 128-50*, *DIN 1356*, *România (SR ISO 128-50)* e *BS 8888 / BS 1192*. As normas são desenhadas pelo Lapin a partir dos seus princípios gerais e marcadas como **Indicativo**: confira-as com a norma que os seus desenhos devem seguir. Um padrão nunca é escolhido automaticamente pelo seu idioma ou país.
- **Escolher em um novo projeto:** **Padrão de materiais** na tela inicial, e em **Preferências → Idioma e novos projetos → Novos projetos** para todo projeto novo. Um projeto criado antes desenha como antes.

![Escolhendo o padrão na tela inicial](shots/material-standard-start.webp)

![Em Preferências](shots/preferences-material-standard.webp)

- **Aplicar…** mostra uma pré-visualização: para cada material, a aparência em seção, planta e elevação antes e depois. Sem **Sobrescrever gráficos definidos manualmente**, um material com gráficos próprios mantém-nos e o padrão atribui apenas aos materiais que não têm nenhum. **Mostrar apenas o que muda** oculta o restante. Um passo de desfazer desfaz tudo.

![Aplicando um padrão, com a sua pré-visualização](shots/material-standard-apply.webp)

- **Duplicar** um padrão integrado permite editá-lo (os integrados são somente leitura). O editor lista as regras (a primeira que corresponder vence; arraste, mova para cima ou para baixo, duplique, remova), cada uma com os seus nomes por idioma, um filtro de categoria e os gráficos que atribui, com os mesmos campos de um material. Um padrão também carrega os seus próprios padrões **.pat**.

![As regras de um padrão](shots/material-standard-editor.webp)

- **Salvar gráficos do projeto como padrão…** cria um padrão a partir do que você definiu manualmente nos materiais do projeto.

![Salvando os gráficos do projeto como um padrão](shots/material-standard-from-project.webp)

- **Exportar** e **Importar…** transferem um padrão como arquivo; o arquivo **.lapinstandards** leva-o junto com os outros padrões do escritório.
- **Da loja**: pesquise o catálogo por país e norma; **Pré-visualizar** desenha a sua folha de referência, **Instalar** guarda-o neste computador, **Atualizar** obtém uma versão mais recente (o projeto não muda até você usá-lo), **Usar** traz o padrão para o projeto e abre a pré-visualização. **Publicar na loja…** no editor de um padrão salva os arquivos e abre a página de autor.

![A aba da loja](shots/material-standard-store.webp)

## Conjuntos de gráficos por estilo de vista

Um **conjunto de gráficos de materiais** define como os materiais são desenhados nas vistas que o adotam, sobrepondo-se ao que os próprios materiais dizem: concreto em cinza sólido numa vista estrutural, acabamentos sem hachura, isolamento em meio-tom. **Gerenciar → Conjuntos de gráficos de materiais** lista-os. *Estrutura* e *MEP* são integrados; crie o seu próprio com **Novo conjunto**, **Importar…**, **Renomear**, duplicar, exportar ou excluir.

![Os conjuntos de gráficos de materiais](shots/material-graphics-sets.webp)

Cada entrada corresponde a um material, a uma expressão de nome ou a uma categoria e fornece gráficos para os três tipos de vista; a entrada mais específica vence. Um estilo de vista indica o seu conjunto (**Gráficos de materiais** em **Estilos de vista**), e uma vista pode indicar outro ou *nenhum* (**Configurações da vista**). Os estilos Estrutural e MEP de projetos novos usam *Estrutura* e *MEP*.

## Subcategorias e filtros em Visibilidade / Gráficos

Em **Visibilidade / Gráficos**, desdobre uma categoria (uma parede) para ver as suas **subcategorias**: núcleo, acabamentos, isolamento, membranas e outras camadas. Cada uma tem **Cor da linha**, **Espessura da linha**, **Preenchimento**, **Hachura de corte** e **Meio-tom**, para que uma vista possa desenhar os acabamentos sem hachura ou o isolamento mais claro.

![As subcategorias de uma parede com os seus gráficos](shots/vg-subcategory-graphics.webp)

Na aba **Filtros**, um filtro também define **Hachura de corte**, **Preenchimento de corte**, **Cor da hachura**, **Meio-tom da hachura**, **Linha de corte** e, para elevações, **Hachura de superfície** e **Preenchimento de superfície**. O primeiro filtro da lista que captura um elemento fornece cada campo.

![Um filtro que altera hachura e preenchimento](shots/vg-filter-hatch.webp)

Vence o mais forte: os próprios do elemento, os filtros da vista, a subcategoria, o conjunto de gráficos da vista, o corte em escala pequena, a camada do tipo de parede ou piso (as suas [penas por escala](walls.md#wall-types)), a etapa do material, o material e, por fim, o padrão.

Para alterar a hachura de um único elemento em apenas uma vista (a escala da hachura de uma sapata corrida, a remoção da hachura de uma elevação), selecione-o e use **Gráficos nesta vista…** (botão direito, ou Propriedades → **Gráficos na vista**): é o nível mais forte de todos. Veja [Gráficos nesta vista](views.md#graphics-in-this-view).

## Padrões de hachura

**Gerenciar → Padrões de hachura** lista os padrões integrados, os **Deste projeto** e **Meus padrões**. Além de **Importar .pat** e **Exportar .pat**, **Novo padrão** cria um a partir dos seus números: uma família de linhas tem um **Ângulo**, uma **Origem** (x, y), um **Delta** (x, y: o deslocamento da linha seguinte) e **Traços** (**+ Traço**, **+ Espaço**, **+ Ponto**); **Adicionar uma família** cruza outra. A pré-visualização e o espaçamento real são mostrados enquanto você digita, e **Unidades** e **Escala** definem como é lançado. **Criar padrão** salva-o; renomear um padrão propaga-se para cada material, padrão de materiais, conjunto e filtro que o cita. Um padrão em uso não é excluído sem perguntar.

![Um padrão criado a partir dos seus números](shots/hatch-patterns-family.webp)

Clique no nome de um padrão para abri-lo. Os padrões próprios **Deste projeto** são editados no local: altere o ângulo, a origem, os deltas e traços, o nome, a descrição ou as unidades e clique em **Salvar**. Os integrados são fixos (os seus campos ficam esmaecidos); para alterar um, use-o como ponto de partida do seu próprio:

- **Duplicar** (qualquer padrão com linhas ou ladrilho, integrado ou seu) abre um novo padrão que começa como uma cópia dele, chamado *NOME-COPY*; altere-o e clique em **Criar padrão**. Nada é salvo antes disso.
- **Novo padrão → Começar de** faz o mesmo a partir da lista: escolha o padrão de partida, ou *Em branco* para uma linha a 45°.

![Um novo padrão iniciado a partir de um integrado](shots/hatch-patterns-start-from.webp)

**Excluir** (no editor, ou a lixeira ao lado de um padrão do projeto na lista) remove um padrão do projeto, após confirmação. Um padrão em uso informa em quantos lugares é citado: se excluído mesmo assim, materiais, padrões de materiais e conjuntos perdem essa hachura, e as hachuras desenhadas adotam as linhas a 45° (*LINES45*); os elementos em si permanecem como estão, e **Desfazer** traz tudo de volta em um único passo. Os padrões integrados não podem ser excluídos.

### Salvar como padrão de hachura

Desenhe o padrão com linhas, polilinhas, arcos e círculos em qualquer vista (uma amarração de tijolos, uma junta de ladrilhos), selecione-os e escolha **Desenho → Preenchimento → Salvar como padrão de hachura** (ou digite **SAVEHATCH**). Clique em dois cantos para a célula (ou <kbd>Enter</kbd> para os limites do desenho), dê-lhe um nome e escolha unidades de **Desenho** ou **Tamanho real**.

![Salvando linhas desenhadas como padrão](shots/save-hatch.webp)

Linhas retas e pontos que se repetem ao longo da célula tornam-se famílias de linhas exatas, que um arquivo **.pat** para outro programa carrega. Arcos e círculos formam um padrão de ladrilho, que o Lapin desenha, o DXF exporta como linhas e o IFC como a hachura mais próxima.

![O padrão está no projeto](shots/save-hatch-result.webp)

**Abrir no editor** mostra-o, com as suas famílias.

![O padrão salvo na lista](shots/hatch-patterns-saved.webp)

Veja também [Materiais, texturas e hachuras](materials.md), [Cortes, elevações e 3D](views.md) e [Desenho](drafting.md).
