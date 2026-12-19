---
title: Grafos visuais
order: 128
summary: Ligue nós em uma receita — números, listas, pontos e os próprios comandos das ferramentas — veja o que ela criaria como um fantasma e consolide tudo em um único passo de desfazer.
---

<!-- video twisted-tower -->

## O que é um grafo

Um **grafo** é uma receita desenhada com caixas e fios. Cada caixa é um **nó**: um número, uma sequência de números, um ponto, uma soma ou uma das próprias ferramentas (Parede, Laje, Pilar… qualquer comando da sua edição). Os fios levam o que um nó produz para outro. O Lapin calcula o grafo conforme você o altera e mostra o que ele criaria como um **fantasma** nas plantas e na vista 3D; nada é criado até você clicar em **Consolidar**, e então tudo entra em um único passo de desfazer.

Grafos não exigem programação nem Python: o motor do Lapin avalia-os, tanto no aplicativo de desktop quanto no Lapin no navegador. Eles ficam guardados no projeto.

## O painel Grafos

Abra **Vista → Grafos**, ou o botão **Grafos** na barra de ferramentas rápidas na borda esquerda da janela (depois das nove ferramentas numeradas; **Restaurar ferramentas rápidas** traz o botão de volta se você tiver configurado a sua própria barra). O painel abre ao lado da vista: arraste a linha entre eles para dividir a largura. No desktop, arraste a guia **Grafos** para fora da janela (ou clique no botão de janela ao lado das guias) para dar ao painel uma janela própria, flutuante ou em uma segunda tela; o fantasma continua aparecendo na janela principal.

![Um grafo criando uma fileira de paredes: o painel ao lado da planta, as paredes como um fantasma](shots/graphs-panel.webp)

- **Acima**: os grafos do projeto, **Novo grafo**, o nome do grafo (digite para renomeá-lo), **Excluir grafo**, o olho que mostra ou oculta o fantasma, e **Consolidar**.
- **A tela**: dê um clique duplo em um espaço vazio para adicionar um nó: digite algumas letras (`wall`, `range`, `point`) e pressione **Enter**. Arraste de uma saída (lado direito de um nó) até uma entrada (lado esquerdo) para ligá-las. Arraste um nó pelo título; Shift+clique para selecionar mais, ou arraste uma caixa em volta deles; **Delete** remove-os. A roda do mouse aplica zoom, o botão do meio (ou **Space** e arrastar) move a tela. O grafo enquadra-se na tela ao abrir e quando o painel é redimensionado, até você aplicar zoom ou mover a tela por conta própria; o botão **Enquadrar** no canto da tela (ou **F**, ou **Home**) enquadra-o novamente. Os números são escritos com ponto decimal, como os nós os mostram; uma vírgula decimal digitada também é lida.
- **O inspetor**, à direita: as entradas sem fio do nó selecionado (digite um valor), o que ele entrega e por que falhou, se falhar.

Cada alteração é um passo de desfazer: **Ctrl+Z** desfaz um nó adicionado, movido ou ligado assim como desfaz uma parede.

## Portas e listas

As portas são coloridas pelo que transportam: números em azul, textos em âmbar, pontos em verde, elementos em roxo, listas em cinza. Um fio entre tipos que não combinam é recusado, com o motivo.

Não há árvores de dados. Uma **lista** ligada a uma entrada que recebe um valor único executa o nó uma vez para cada item: uma **Série** de três números no X de um **Ponto** gera três pontos, e três pontos no Início de uma **Parede** geram três paredes. Várias listas correm lado a lado; uma lista menor repete o seu último item. Um fio que leva uma lista é desenhado mais espesso, com a contagem de itens sobre ele. Algumas entradas recebem a lista inteira em vez disso (**Contar**, **Soma**, **Item**, **Polilinha**). A entrada de lista de uma ferramenta (os elementos sobre os quais **Sapatas isoladas sob pilares** atua, os pontos de uma laje) recebe a lista inteira de uma vez; uma lista de listas executa-a uma vez por lista, assim como uma lista de polilinhas ligada aos pontos de uma laje: uma laje para cada contorno.

O nó de uma ferramenta recebe as mesmas entradas que o seu comando: uma **Parede** tem os pontos de **Início** e **Fim**, uma altura, um pavimento e um tipo. As suas saídas são **Elementos criados** e **Resultado** (o que o comando respondeu).

## Nós de lista

Além de **Intervalo**, **Série**, **Contar**, **Item**, **Inverter**, **Achatar**, **Soma**, **Menor e maior** e **Filtrar**, o grupo **Listas** tem:

- **Lista**: uma lista que você digita, com os itens separados por ponto e vírgula ou cada um em sua própria linha: `3; 4,5; 6`. Vírgula ou ponto decimal servem igualmente. **Tipo** **Auto** gera números quando todos os itens são números, senão textos; **Números** indica qual item não é número; **Textos** mantém tudo como texto.
- **Juntar listas**: as listas ligadas a A, B, C e D uma após a outra. Um valor único conta como uma lista de um item, portanto também reúne alguns valores em uma lista; uma entrada deixada vazia é ignorada.
- **Ordenar**: números por tamanho, textos em ordem alfabética, com os números dentro deles por tamanho (W2 antes de W10, com ou sem maiúsculas). Ligue outra lista em **Por** para ordenar pelos seus valores, posição a posição: as paredes de uma classe pela sua altura (**Propriedade** `height` em Por). **Decrescente** inverte a ordem. Valores iguais mantêm a ordem; um item vazio vai para o fim. **Ordem** informa onde estava cada item, a partir de 0.
- **Parte de uma lista**: **Contagem** itens a partir de **Início** (desde 0). Um início negativo conta a partir do fim; sem contagem pega tudo até o fim. Os três primeiros: início 0, contagem 3; os três últimos: início -3.
- **Únicos**: cada valor uma vez, na ordem em que apareceu primeiro, e **Quantos** havia de cada um. Números separados por um bilionésimo ou menos são iguais, pontos também; textos são comparados como escritos (maiúsculas contam), e o número 1 não é o texto „1”.
- **Todos com todos**: cada par de um item de A com um item de B. As suas saídas A e B têm o comprimento total dos pares (os itens de A cada um repetido, os de B repetidos em ciclo), de modo que o nó seguinte, alimentado com ambas, corre uma vez por par: uma **Lista** de valores X e uma de valores Y em Todos com todos, depois em um **Ponto**, geram um ponto em cada cruzamento. No máximo 10.000 pares.

## Nós de geometria

O grupo **Geometria** cria pontos e formas simples: **Ponto**, **Coordenadas do ponto**, **Mover ponto**, **Distância**, **Dividir linha**, **Grade de pontos**, **Pontos em um círculo**, **Linha**, **Polilinha**, **Retângulo** e **Cantos**, e estes, que transformam pontos e polilinhas:

- **Girar**: pontos ou polilinhas girados em torno da vertical pelo **Centro** pelo **Ângulo** em graus, no sentido anti-horário (sem centro: a origem). Uma lista de ângulos e um contorno dão um contorno girado para cada ângulo; uma lista de contornos e uma lista de ângulos giram cada contorno pelo seu próprio ângulo.
- **Escalar**: pontos ou polilinhas aumentados ou reduzidos em torno do **Centro** pelo **Fator** (2 duplica-os, 0,5 reduz à metade; sem centro: a origem). Um **Fator Z**, quando fornecido, escala as alturas separadamente da planta.
- **Centro**: o centro da caixa em volta dos pontos ou polilinhas fornecidos, todos juntos: o centro de um retângulo, o ponto em torno do qual girá-lo ou escalá-lo.
- **Pontos em um círculo** tem um **Ângulo inicial** em graus: onde fica o seu primeiro ponto, contado no sentido anti-horário a partir de X (0, o padrão, coloca-o ao longo de X).

## Uma torre torcida

O clássico: pavimentos a partir de uma série, cada um girado um pouco mais que o de baixo, afinando se quiser, com controles deslizantes para os pavimentos, a altura, a torção e o tamanho.

1. Cinco nós de entrada: **Número inteiro** „Pavimentos” (12), **Número** „Altura do piso” (3,2, metros), **Número** „Torção total” (90, graus), **Número** „Largura” (24, metros), **Número** „Afilamento” (0,7: o tamanho do último piso, sendo 1 o da base).
2. **Série** „Níveis”: Início ← Altura do piso, Passo ← Altura do piso, Contagem ← uma **Fórmula** `a - 1` de Pavimentos. Depois o nó da ferramenta **Novo pavimento**: Cota ← Níveis, Altura ← Altura do piso. Ele cria um pavimento em cada nível acima do térreo. Um projeto novo já tem o seu pavimento no nível 0, que suporta o primeiro piso: um nó **Pavimentos**, um **Comparar** (os níveis `=` 0) e um **Filtrar** separam-no, e **Juntar listas** coloca-o antes dos novos pavimentos.
3. **Retângulo**: Largura e Profundidade ← Largura. **Centro** ← Contorno do retângulo: o ponto em torno do qual os pisos giram.
4. Os giros: uma **Fórmula** `a / max(b - 1, 1)`, a ← Torção total, b ← Pavimentos (o último piso gira toda a torção); uma **Série** „Giros”: Início 0, Passo ← Fórmula, Contagem ← Pavimentos.
5. Os tamanhos: uma **Fórmula** `(a - 1) / max(b - 1, 1)`, a ← Afilamento, b ← Pavimentos; uma **Série** „Tamanhos”: Início 1, Passo ← Fórmula, Contagem ← Pavimentos.
6. **Escalar**: Pontos ou polilinha ← Contorno do retângulo, Centro ← Centro, Fator ← Tamanhos. Depois **Girar**: Pontos ou polilinha ← Escalar, Centro ← Centro, Ângulo ← Giros: um contorno por pavimento, cada um girado e escalado.
7. O nó da ferramenta **Laje**: Pontos ← Girar, Pavimento ← os pavimentos juntados. Uma laje em cada pavimento, a primeira no pavimento térreo.
8. Pilares, se quiser: um **Escalar** com Fator 0,85 dos contornos girados em torno do Centro, os Pontos dos seus **Cantos** no Ponto de um **Pilar**, Pavimento ← os pavimentos juntados, Rotação ← Giros.

Transforme-o em uma ferramenta (**Mostrar em Minhas ferramentas**), dê um mínimo e um máximo às cinco entradas, e os controles deslizantes da paleta giram e afilam a torre enquanto você os arrasta; **Consolidar** cria os pavimentos, lajes e pilares em um só passo de desfazer. Trinta pavimentos com os seus pilares pré-visualizam em cerca de um terço de segundo.

## Exemplos

**Novo a partir de exemplo…**, ao lado de **Novo grafo** (e no painel vazio), lista os grafos que vêm com o Lapin, cada um com uma linha sobre o que cria. Escolha um e uma cópia é salva no projeto, com um nome ainda não usado, e abre-se na tela, já enquadrada: altere-o, clique em **Consolidar** ou abra a sua paleta. A cópia é sua; o exemplo em si nunca muda, e o projeto pertence ao anfitrião como qualquer grafo.

- **Torre torcida**: o exemplo acima, pronto: pavimentos, altura, torção, largura e afilamento como controles deslizantes; cria os pavimentos, uma laje em cada um e quatro pilares por pavimento, ficando o primeiro piso no pavimento térreo do projeto.
- **Pilares em grade**: uma **Grade de pontos** ligada a um **Pilar**; quantos pilares em cada direção e o seu espaçamento como controles deslizantes.
- **Paredes em volta de um retângulo**: os **Cantos** de um **Retângulo** ligados ao Início e Fim de uma **Parede**; largura e profundidade como controles deslizantes.

## Ler o modelo

O grupo **Modelo** lê os elementos que você escolhe (**Elementos escolhidos** e **Usar a seleção**, ou **Elementos de uma classe**) como referências. Cada nó aceita um elemento ou uma lista deles; um elemento do tipo errado falha apenas no seu próprio item e explica o motivo, enquanto os demais são lidos. O modelo é lido tal como está no momento: mova uma parede e a pré-visualização do que o grafo cria a partir dela move-se também. Curvas vêm como pontos pela mesma regra de qualquer curva no Lapin (nenhuma corda se afasta mais de um milímetro).

- **Eixo**: o eixo de uma parede (incluindo uma curva), uma viga, uma sapata corrida ou um guarda-corpo, ou cada eixo de uma grade, como uma polilinha, com o seu **Início** e **Fim**. O de uma parede fica na base, o de uma viga no topo.
- **Contorno**: o contorno fechado de uma laje, um ambiente, uma cobertura ou uma área do terreno (um plantio), no seu nível, e os seus **Cantos**.
- **Localização**: onde ficam um pilar, uma sapata isolada, uma peça de mobiliário, uma porta ou uma janela, e a sua **Rotação** em graus. Uma porta ou janela fica sobre o eixo da sua parede, no seu peitoril.
- **Caixa envolvente**: a caixa em volta do corpo de qualquer elemento tal como o Lapin o constrói: os cantos inferior e superior, o centro, o tamanho em X e Y e a altura.
- **Geometria de desenho**: uma linha, polilinha, retângulo, arco ou círculo desenhado com as ferramentas de desenho, ou o traçado de um DXF importado, no modelo: no nível da sua vista (o de uma planta no nível do seu pavimento), arcos e círculos como pontos. Entrega a **Linha**, os seus **Pontos**, **Início**, **Fim** e o **Centro** de um arco ou círculo. Selecione as formas na planta, pressione **Usar a seleção** em um nó Elementos escolhidos e ligue-o: uma polilinha desenhada em **Cantos**, depois os inícios e fins dos segmentos em uma **Parede**, cria uma parede ao longo de cada lado; uma linha desenhada em **Dividir linha**, depois em um **Pilar**, cria pilares nos pontos de divisão.

## Um grafo como ferramenta

Um grafo pode ser uma ferramenta própria: as suas entradas tornam-se os campos de uma pequena **paleta** que o calcula e consolida sem abrir a tela de nós, tanto no aplicativo de desktop quanto no Lapin no navegador.

![A fileira de paredes como ferramenta: a sua paleta, com a quantidade e altura das paredes, as paredes criadas e o fantasma na planta](shots/graphs-palette.webp)

- **Transformar em ferramenta**: clique em um espaço vazio da tela e, em **O grafo como ferramenta** no inspetor, marque **Mostrar em Minhas ferramentas**. O botão dela vai para **Minhas ferramentas**, no grupo **Grafos** salvo se indicar outro, com o nome que der (ou o do grafo), um ícone (`wall`, `grid`, `star`… ou uma letra) e uma dica. O botão da paleta acima da tela também abre a paleta.
- **Os campos** são os nós de entrada do grafo: **Número** (com a sua unidade, metros ou graus; com **Mínimo** e **Máximo** ganha um controle deslizante), **Número inteiro**, **Texto**, **Sim ou não**, **Escolha**, **Elementos escolhidos** (com **Usar seleção**), **Pavimento** (o da vista, a menos que escolha outro) e **Um tipo** (um tipo de parede, um tipo de laje… para o Tipo de uma ferramenta). Selecione um nó de entrada e defina, em **Na paleta**, se ele aparece ali, o seu rótulo, a sua **Ordem** (os que não tiverem seguem de cima para baixo como na tela) e o mínimo, máximo e passo de um número.
- **O que entrega**: todo nó **Observar** mostra o seu valor na paleta, abaixo dos campos; marque **Mostrar os seus valores na paleta** em qualquer outro nó (um **Contar** das paredes criadas, uma **Soma** de comprimentos) para mostrá-lo também. Uma lista mostra os seus primeiros itens e quantos há ao todo; uma lista de listas aparece como uma pequena tabela.
- **Como usar**: altere um campo e o fantasma acompanha na hora, sem tocar no modelo. Ao soltar (soltar o controle deslizante, pressionar **Enter**, marcar uma caixa, escolher uma opção), o valor é gravado no grafo: um passo de desfazer, e a tela mostra-o também. **Consolidar** cria o que o fantasma mostra, em um passo de desfazer.

- **Valores da paleta**, em **O grafo como ferramenta**, define de quem são os valores:
  - **Partilhados** (o padrão): o que soltar na paleta é gravado no grafo, como acima. Os valores pertencem ao grafo e ficam guardados no projeto: um colega que o abra recebe a mesma ferramenta, os mesmos campos e os últimos valores usados.
  - **Próprios de cada usuário**: os valores do grafo são apenas os padrões. O que você altera na paleta fica guardado no seu computador, para este projeto e este grafo, e nunca é gravado no grafo; um colega vê os valores do grafo, ou os seus próprios. Um pequeno ponto ao lado de um campo marca um valor seu que difere do valor do grafo. O fantasma e **Consolidar** usam os seus valores, e Consolidar cria apenas os elementos: o grafo permanece como estava, e o passo de desfazer continua sendo "Consolidar grafo". **Repor os valores do grafo** descarta os seus; **Salvar como valores do grafo** grava-os no grafo para todos, em um passo de desfazer. Um valor seu que deixe de ser válido (nó de entrada excluído ou alterado, escolha não mais oferecida, número fora do mínimo e máximo, pavimento ou tipo removido) cede lugar ao do grafo.

Em uma sessão partilhada, os convidados não têm paleta, assim como não têm acesso ao grafo.

## Grupos

Selecione alguns nós e pressione **G** (ou o botão de grupo no canto da tela) para recolhê-los em um único nó: um **grupo**. As suas entradas são os fios que chegavam aos nós vindos de fora, e as suas saídas os que saíam deles; o grafo funciona exatamente igual. Selecione o grupo e pressione **Expandir o grupo** no inspetor para ter os seus nós de volta no lugar onde o grupo está. Os nós de entrada dentro de um grupo continuam sendo campos da paleta.

## Erros

Um nó que falha fica vermelho e informa o motivo no inspetor (e ao passar o mouse): uma parede sem comprimento, uma divisão por zero. Os nós seguintes informam qual entrada ficou sem nada; o restante do grafo continua sendo calculado. Quando apenas alguns itens de uma lista falham, o nó fica âmbar e informa quantos.

## Mensagens

Sob a tela, uma faixa chamada Mensagens lista o que a última avaliação encontrou: cada nó que falhou ou emitiu aviso, com o seu nome e o motivo; nós que ficaram sem nada para processar porque uma entrada anterior falhou; os limites que o grafo atingiu; e uma linha com quantos comandos executou e quanto tempo demorou. Abra-a pela sua seta, filtre por Erros, Avisos ou Todos, copie as linhas como texto simples ou limpe-as. Clique em uma linha para selecionar o nó e trazê-lo ao centro da tela. Cada avaliação substitui as linhas da anterior, de modo que editar nunca inunda a lista; Consolidar adiciona a sua própria linha, quantos elementos criou em um passo de desfazer ou por que recusou. Recolhida, a faixa mostra uma linha com a última mensagem e o número de erros. A sua altura e se está aberta ficam guardadas. Os convidados não têm o painel Grafos, portanto nada muda para eles.

## Consolidar

**Consolidar** cria o que o fantasma mostra, em um passo de desfazer chamado **Consolidar grafo**. Se algum dos nós de ferramenta falhar, nada é criado e o Lapin informa qual nó falhou. Depois de consolidar, o fantasma fica oculto (o olho mostra-o novamente).

![A fileira de paredes consolidada: três paredes, um passo de desfazer](shots/graphs-baked.webp)

Consolide novamente após uma alteração e o grafo cria novos elementos; os criados antes permanecem como estão (está planejado um grafo que mantenha os seus elementos atualizados).

## Bom saber

- Um grafo não executa código nem pode ler ou gravar arquivos: ferramentas que importam, exportam ou abrem projetos não são oferecidas como nós.
- Um grafo é avaliado por no máximo 5 segundos e executa no máximo 2.000 comandos de cada vez; uma lista guarda no máximo 10.000 itens.
- Em uma sessão partilhada, os grafos pertencem ao anfitrião, como os scripts: um convidado não pode abri-los, pré-visualizá-los, consolidá-los, renomeá-los nem excluí-los; o painel Grafos informa isso.
