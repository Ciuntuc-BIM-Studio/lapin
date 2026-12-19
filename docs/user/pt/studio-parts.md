---
title: Peças
order: 87
summary: O Editor de peças cria uma peça a partir de esboços e corpos conduzidos por parâmetros nomeados e fórmulas; todo objeto da peça acompanha, e a Biblioteca guarda as peças para reutilizar.
---

<!-- video studio-parts -->

## O que é uma peça

Uma **peça** é um objeto do Studio com uma definição por trás dela: esboços, os corpos desenhados a partir deles, as operações aplicadas a eles (concordâncias, cascas…) e **parâmetros** que conduzem tudo isso. Uma peça é colocada quantas vezes você precisar, e cada objeto mantém os seus próprios valores de parâmetros. O Revit chama isso de família e o Inventor de peça com iParts; aqui é uma coisa só, editada no **Editor de peças**.

**Famílias são peças.** Um projeto salvo com famílias abre com os mesmos objetos como peças, com os mesmos nomes, valores e IDs. **Studio → Partes…** as gerencia (a página Famílias descreve isso).

## Criar uma peça, passo a passo

Uma chapa com um rasgo e um furo, cujo comprimento do rasgo é um parâmetro.

1. **Começar.** No navegador de projeto abra **Biblioteca**, escolha **Peças** e pressione **Nova peça**. O Editor de peças abre na nova peça. A peça começa como uma caixa com os parâmetros **W** (largura), **D** (profundidade) e **H** (altura); a caixa é o seu corpo guia, uma referência azul a partir da qual criar painéis (veja [Painéis a partir de um corpo guia](#painéis-a-partir-de-um-corpo-guia)). Nada é colocado no seu modelo: a peça é editada em um objeto temporário que desaparece quando você conclui.

   ![O Editor de peças em uma nova peça: o navegador à esquerda, Parâmetros à direita, as ferramentas acima da vista](shots/parts-editor-empty.webp)

2. **Esboçar.** Pressione **Esboço** na barra, escolha um plano (e, se quiser, a distância a que o esboço fica dele) e pressione **+ Esboço**. A câmera gira de frente para o plano. Desenhe com as ferramentas de Desenho na barra: um **Retângulo**, e um **Círculo** dentro dele.

3. **Nomear uma cota.** Escolha uma ferramenta de cota, pegue o lado inferior do retângulo, pressione Enter e digite `Slot = 400`. A peça passa a ter um parâmetro **Slot** de 400 mm, e a cota fica vinculada a ele: altere o parâmetro e o esboço acompanha. O nome é a chave usada nas fórmulas.

   ![Uma cota digitada como Slot = 400 no esboço da peça](shots/studio-part-sketch-named.webp)

   ![O mesmo esboço com a cota criada: a peça tem um parâmetro Slot](shots/studio-part-sketch-named-done.webp)

4. **Concluir o esboço** com **Esc** (ou **Concluir esboço** na sua barra). Você está de volta ao editor.

5. **Extrudar.** Pressione **Extrudar**, digite uma profundidade (`50 mm`, ou uma fórmula como `=Slot / 8`) e pressione **Adicionar**. O círculo dentro do contorno torna-se um **furo**: deixe **Furos dos contornos internos** ativado. A chapa é a peça agora, portanto remova a caixa inicial (o corpo guia) com o **×** na linha dela no navegador (uma peça mantém pelo menos um corpo).

   ![O formulário de Extrusão: o esboço, Novo, a profundidade](shots/parts-editor-extrude.webp)

6. **Cortar.** Crie um segundo esboço em outro plano, desenhe um retângulo e depois use **Extrudar** com **Operação: Cortar**: ele subtrai a sua forma do primeiro corpo. **Nos dois sentidos a partir do esboço** corta para os dois lados do plano do esboço.

   ![O formulário de Corte e o corte na peça](shots/parts-editor-cut.webp)

   ![A peça com o corte feito](shots/studio-part-cut.webp)

7. **Fórmulas.** Em **Parâmetros**, pressione **+ Parâmetro** e, na coluna **Fórmula** da nova linha, digite `Slot / 2`. O parâmetro é derivado: o seu valor é calculado toda vez que é solicitado.

   ![Parâmetros: Slot, e um parâmetro calculado a partir dele](shots/studio-part-params-formula.webp)

8. **Concluir.** Pressione **Terminar peça** (ou Tab, ou Esc). A peça está na Biblioteca, pronta para ser colocada.

## Formas especiais

Uma peça não é feita apenas de caixas e extrusões. Um esboço pode ter uma curva livre, uma extrusão pode inclinar para dentro ou torcer, uma varredura pode subir como um corrimão de escada, e um corpo pode ser modelado à mão como argila. Tudo isso continua acompanhando os parâmetros da peça.

### Um contorno livre com Spline

Um tampo de mesa em formato de rim, com 40 mm de espessura, sendo uma das suas dimensões um parâmetro.

1. No Editor de peças pressione **Esboço**, escolha o plano e pressione **+ Esboço**. Na barra do esboço escolha **Spline** (ou **Desenho → Spline**, ou digite `SPL`).
2. Clique nos pontos pelos quais a curva deve passar, um após o outro. A curva passa suave por cada ponto. <kbd>U</kbd> desfaz o último ponto, <kbd>C</kbd> fecha a curva em um contorno (três pontos ou mais), <kbd>Enter</kbd> a deixa aberta.
3. Escolha a ferramenta de cota, pegue dois dos seus pontos e digite `Span = 730`: a peça tem um parâmetro **Span**, e a cota permanece. Arraste um ponto depois: a curva acompanha e a cota fica.

   ![Uma spline fechada no esboço de uma peça, com dois dos seus pontos cotados como Span](shots/parts-shapes-spline.webp)

4. Conclua o esboço e faça **Extrudar**. Uma spline fechada é um contorno como qualquer outro, então pode ter furos dentro dela.

   ![A spline extrudada 40 mm: um tampo de mesa](shots/parts-shapes-spline-body.webp)

Os pontos de uma spline aceitam restrições e cotas; a curva entre eles não. **Elipse** fica na mesma barra: o seu centro e as extremidades dos seus dois semieixos aceitam restrições, e os semieixos aceitam cotas.

### Conicidade e torção

Um pilar quadrado que gira 90 graus ao longo da sua altura e afina ligeiramente em direção ao topo.

1. Desenhe o quadrado em um esboço e pressione **Extrudar**.
2. Digite a profundidade, abra **Mais** e preencha **Conicidade (°)** e **Torção (°)**. A conicidade inclina os lados para dentro por esse ângulo (um ângulo negativo inclina-os para fora). A torção gira a seção por esse ângulo até a extremidade oposta, em torno do seu centro. Ambos aceitam um valor ou uma fórmula como `=A`.

   ![Extrusão com Conicidade e Torção em Mais](shots/parts-shapes-twist-form.webp)

3. Pressione **Adicionar**.

   ![O pilar torcido](shots/parts-shapes-twist.webp)

### Um corrimão em espiral

Um círculo que sobe, com um perfil redondo ao longo dele.

1. Esboce um círculo no plano superior para o caminho e outro esboço no plano frontal com um círculo pequeno onde o caminho começa (a seção do corrimão).
2. Pressione **Varredura**, escolha o círculo pequeno como **Esboço** e o grande como **Esboço do caminho**.
3. Em **Mais**, digite **Elevação** `=H` (quanto o caminho sobe) e **Voltas** `3`. Um círculo que sobe é uma espiral. **Torção** gira a seção ao longo do caminho e **Tamanho no fim** a deixa maior ou menor no final. **Caminho: Pontos no espaço** usa um caminho dado por pontos em vez de um esboço.

   ![Varredura com Elevação e Voltas em Mais](shots/parts-shapes-spiral-form.webp)

   ![A peça colocada no modelo: um corrimão em espiral](shots/parts-shapes-spiral.webp)

### Um corpo de forma livre

Uma almofada que se mantém tão larga e profunda quanto a peça define, elevada no meio.

1. Pressione **Forma livre**. **Começar de** uma **Caixa** (também um **Cilindro**, um **Plano** com espessura ou **Um sólido do modelo**). As medidas começam como `=W`, `=D` e `=H`: o corpo acompanha a largura, a profundidade e a altura da peça. Aqui a altura é `=H / 6`.

   ![O formulário de Forma livre](shots/parts-shapes-free-form.webp)

2. Pressione **Adicionar e modelar**. A gaiola abre sobre o corpo, como em um sólido SubD (a página Studio explica as ferramentas da gaiola). Pegue um ponto.
3. Nos campos **X**, **Y** e **Z** da barra digite um comprimento ou uma fórmula dos parâmetros: `=H / 2` em **Z** levanta o meio do topo até metade da altura, qualquer que seja o tamanho da peça. O corpo suave acompanha a sua gaiola de forma frouxa: um ponto movido sozinho move a superfície sob ele menos da metade disso, portanto mova-o bem além de onde você quer a superfície (ou mova vários pontos juntos) para obter uma forma visível. Uma coordenada mantida por uma fórmula indica isso e não se move ao arrastar. **Simetria** modela uma metade e a outra acompanha; **Nível** define o quão suave é o corpo; **Espessura** dá corpo a uma superfície aberta.

   ![A gaiola de uma almofada, com o seu ponto superior mantido por =H / 2](shots/parts-shapes-free-cage.webp)

4. Pressione **Concluir**. Altere **Largura** em Parâmetros, ou a largura de um objeto colocado: toda a forma se estica, e o ponto mantido permanece na sua fórmula. **Editar forma** abaixo do corpo no navegador volta para a gaiola.

   ![A mesma almofada colocada duas vezes, uma delas com 1,6 m de largura](shots/parts-shapes-free-wide.webp)

O botão **Criar uma peça** no cartão de um sólido SubD (página Studio) faz o mesmo a partir de um corpo que você já modelou no projeto.

## O Editor de peças

Selecione um sólido do Studio ou uma peça colocada em 3D e faça uma destas ações: pressione **Tab**, dê um **clique duplo** nele, ou use **Editor de peças** em **Studio → Partes** ou nas suas Propriedades. **Nova peça** e **Abrir no editor de peças** na Biblioteca também o abrem, sem nenhum objeto escolhido.

![Uma mesa no modelo, selecionada](shots/studio-part-model.webp)

![O Editor de peças: o navegador à esquerda, as ferramentas e a peça sobre a vista, Parâmetros à direita](shots/studio-part-edit.webp)

- O **navegador** assume o lugar do navegador de projeto à esquerda (próxima seção).
- **Parâmetros** assumem o lugar das propriedades à direita: **Nome | Valor | Fórmula**, como os Tipos de Família do Revit.
- A **barra** sobre a vista 3D traz o nome da peça (renomeie-a ali), **Mostrar modelo**, **Salvar na biblioteca** e **Terminar peça** e, abaixo deles, as ferramentas.

O restante do modelo esmaece e não pode ser selecionado, mas você pode fazer snap nele; **Mostrar modelo** o desliga por completo (começa desligado para uma peça aberta a partir da Biblioteca). Cada alteração é um único passo de desfazer. Para sair, pressione **Terminar peça**, **Tab** ou **Esc**. Tab não faz nada de especial enquanto um campo de texto tem o foco, enquanto uma caixa de diálogo está aberta ou enquanto uma ferramenta está em execução.

### As ferramentas

| Ferramenta | O que faz |
|---|---|
| **Esboço** | Um esboço em um plano da origem da peça, com um deslocamento opcional (um comprimento ou `=formula`). |
| **Extrudar**, **Revolucionar**, **Varredura**, **Loft** | Um corpo a partir de um esboço: ao longo de uma profundidade (ou nos dois sentidos), em torno de um eixo por um ângulo, ao longo de um esboço de caminho ou através de vários esboços. Cada um tem **Operação**: **Novo**, **Unir** (juntá-lo ao corpo anterior, ou ao que você escolher), **Cortar** (subtraí-lo deles) ou **Interseccionar** (manter apenas o que compartilha com ele). **Furos dos contornos internos** transforma todo contorno fechado dentro do contorno do corpo em um furo, mesmo um desenhado depois. Um corpo pode ter o seu próprio **Material**. |
| **Concordância**, **Chanfro**, **Empurrar/Puxar**, **Casca**, **Espelhar**, **Matriz** | As ferramentas 3D do Studio. No Editor de peças o que elas fazem é uma **etapa da peça**, portanto cada objeto da peça a tem e ela acompanha os parâmetros. |
| **Painel a partir de uma face**, **Painel vertical**, **Painel horizontal**, **Painel frontal** | Painéis feitos a partir das faces do corpo guia: veja [Painéis a partir de um corpo guia](#painéis-a-partir-de-um-corpo-guia). |

Profundidade, ângulo e deslocamentos aceitam um valor na unidade do projeto ou uma fórmula dos parâmetros.

**Os mesmos comandos que no modelo.** EXTRUDE, REVOLVE, SWEEP e LOFT, digitados ou pela guia Studio, perguntam no Editor de peças o mesmo que perguntam no modelo e criam um corpo da peça. Abra um esboço da peça, desenhe o perfil fechado e execute o comando: escolha o perfil e depois digite a profundidade (ou escolha o eixo, o caminho, os outros esboços). O esboço é concluído para você e o corpo é adicionado, em um único passo de desfazer. Sem nenhum esboço aberto, o comando pede um dos esboços da peça pelo nome (**S1**, **S2**…). Digite **NEW**, **J** (**Join**), **CUT** ou **INT** (**Intersect**) em qualquer pedido para escolher a operação; começa como New. Uma revolução pode girar em torno do próprio eixo **U** ou **V** do esboço, uma varredura pode correr ao longo de outro esboço da peça e um loft pode passar pelos outros esboços da peça em ordem. As Booleanas fazem o mesmo com os corpos da peça: clique em um corpo na vista 3D e depois **SUBTRACT**, **UNION** ou **INTERSECT** (ou **BooleanDifference**, **BooleanUnion**, **BooleanIntersection**) faz com que ele corte, una ou intersecione o corpo anterior, como um sólido faz no modelo. Um corpo fica com o mesmo tamanho seja qual for a maneira como foi criado.

![O Editor de peças: um perfil desenhado no esboço da peça, EXTRUDE na linha de comando com as suas palavras-chave New/Join/Cut/Intersect](shots/parts-editor-commands.webp)

### O navegador

![O navegador: origem, corpos com os seus esboços, etapas](shots/studio-part-tree.webp)

- **Origem**: os três planos da peça, superior (xy), frontal (xz) e direito (yz). Aponte para um para vê-lo em 3D, ou clique nele para mantê-lo exibido.
- **Corpos**, em ordem, cada um com o seu esboço abaixo dele. Os botões de um corpo o alteram (operação, profundidade, material, nome), o movem para antes ou depois ou o removem. Um corpo criado apenas quando uma condição é verdadeira mostra isso (*criado quando HasShelf*) e fica esmaecido enquanto estiver desativado. Clique em um esboço para desenhar nele novamente; ao lado dele estão o seu deslocamento, renomear e remover. Clique no nome de um corpo, ou no próprio corpo na vista 3D, para selecioná-lo sozinho: ele se ilumina na vista e a sua linha fica marcada; clique nele novamente para voltar à peça inteira. (Em uma planta ou em um corte, a peça é um desenho único: os corpos são escolhidos em 3D ou no navegador.)
- **Etapas**: o que as ferramentas 3D fizeram. Desative ou ative uma, mova-a ou remova-a; os seus números são editados na sua linha.
- **Elementos**: o que a peça contém (abaixo).

## Parâmetros

![Parâmetros: grupos, um valor, um parâmetro derivado com a sua fórmula](shots/studio-part-params.webp)

Cada linha tem um **Nome** (o rótulo e, ao lado, a chave usada nas fórmulas), um **Valor** e uma **Fórmula**.

- **Valor** é o valor próprio da peça, do qual todo objeto parte. Digite um número (um comprimento na unidade do projeto, ou com uma unidade: `1600`, `1.6m`).
- **Fórmula** torna o parâmetro **derivado**: digite uma fórmula dos outros parâmetros (`W / 2`) e o valor é calculado toda vez que é pedido, nunca armazenado. Esvazie a fórmula para removê-la.
- `Slot = 400` digitado na cota de um esboço cria o parâmetro e vincula a cota a ele, como nos passos acima.
- O menu **⋯** de uma linha abre o restante: **Instância** (cada objeto pode ter o seu próprio valor) ou tipo (o valor da peça para todos), **Publicadas** (exibido nas Propriedades do objeto no modelo), **Medido como** (abaixo), a chave, o rótulo, a descrição, o grupo, mínimo e máximo, tipo e unidade, **Mover para cima**, **Mover para baixo** e **Excluir**. O motor recusa **Excluir** enquanto uma fórmula ou uma cota ainda usar o parâmetro, e indica onde.
- **+ Parâmetro** adiciona um do tipo ao lado: comprimento, número, ângulo, sim/não, texto ou número inteiro. A **classe IFC** acima das linhas é o que a peça é no IFC; alterá-la alcança os objetos já colocados.

**Os valores de um objeto** não são editados aqui: selecione o objeto no modelo e defina-os em Propriedades (próxima seção). Quando o objeto que está sendo editado tem um valor próprio, a linha dele diz *aqui* e o valor, com um × para deixá-lo acompanhar a peça novamente.

### Tamanhos

Um **tamanho** é um conjunto nomeado de valores (os tipos de família do Revit, as linhas de iPart do Inventor). Acima das linhas, **Tamanho** escolhe o que a coluna Valor mostra e edita: **Padrões** (os valores próprios da peça) ou um tamanho, cujos valores a coluna passa a editar. **+** adiciona um tamanho, partindo dos valores atuais, e o lápis e a lixeira o renomeiam e excluem. O botão de tabela mostra os valores de todos os tamanhos lado a lado, para editá-los ali. Um objeto colocado escolhe o seu tamanho com o seletor **Tamanho** nas suas Propriedades (e na barra ao colocar); ele assume os valores do tamanho, e valores próprios sobrepõem os do tamanho.

## Testar (Flex)

**Flex** (a chave no topo de Parâmetros) permite testar valores sem alterar a peça. Enquanto está ligada, alterar um valor apenas pede ao motor uma **pré-visualização**: a peça com aqueles valores é desenhada como um **fantasma** tracejado sobre a peça em 3D, com o seu **volume** abaixo da tabela. Um valor que não gera uma peça (uma profundidade não positiva, uma fórmula que falha) mostra o motivo do motor em vez de um fantasma.

**Manter** torna os valores testados os novos padrões da peça, em um único passo de desfazer. **Desfazer** os descarta; desligar Flex faz o mesmo.

![Flex: Largura alterada para 2 m, o fantasma desenhado tracejado sobre a mesa, o volume abaixo da tabela](shots/studio-part-flex.webp)


## No modelo: os parâmetros publicados

De volta ao modelo, as Propriedades de uma peça colocada mostram **apenas os seus parâmetros publicados**. Um parâmetro de instância é um campo editável para este objeto (um campo vazio usa o valor da peça); um parâmetro de tipo é somente leitura, com um selo *tipo*; um parâmetro derivado é somente leitura com um selo *fórmula* e a sua fórmula ao passar o mouse. **Editor de peças (Tab)**, na seção **Peça** no alto das Propriedades, entra no editor, onde o restante é configurado. Com vários objetos de uma peça selecionados, um valor é definido em todos eles. Se a peça tiver tamanhos, um seletor **Tamanho** ali escolhe um para o objeto.

## Valores de uma peça em tabelas, filtros e no orçamento

Os **parâmetros publicados** de uma peça colocada, inclusive os derivados, são campos do elemento, nomeados pelas suas chaves: uma coluna **L** de uma tabela de campos lista o comprimento de cada peça colocada, **N** a sua contagem derivada de montantes, uma coluna de fórmula `= L * N` os calcula, uma regra de filtro *L é maior que 10* pega os maiores, e um identificador ou texto ao vivo escreve `{L}` (na unidade do projeto). Eles são calculados toda vez que são pedidos a partir da peça e dos valores próprios do objeto, portanto uma tabela acompanha imediatamente qualquer valor que você alterar; nada é armazenado no elemento. No seletor de campos eles ficam em **Os seus parâmetros**, no conjunto `Lapin_PartParameters` (`Lapin_PartParameters.L` identifica um quando outro campo tem o mesmo nome). Um parâmetro não publicado não é um campo.

Um parâmetro marcado com **Medido como** no menu da sua linha também é um **quantitativo** da peça colocada, no conjunto próprio do Lapin `Lapin_PartQuantities` (`Lapin_PartQuantities.L` em uma tabela, o grupo de quantitativos no seletor de campos). Os artigos do orçamento na peça (**Execução → Mapear artigos…**, a peça é um tipo como qualquer outro) leem esse campo primeiro: uma peça de cerca cujo **L** esteja marcado como Comprimento, precificada por um artigo em metros, custa 20 m para uma cerca de L = 20 m, não pelo seu volume; um número inteiro **N** marcado como Contagem, precificado por unidade, dá N unidades por peça colocada. Um artigo por uma medida que a peça não marcou lê o corpo da peça como antes (o seu volume, a sua superfície). A exportação IFC grava os parâmetros marcados como o conjunto de quantidades `Lapin_PartQuantities` do elemento, ao lado das suas quantidades base.


## As peças da Biblioteca

A guia **Biblioteca** do navegador (antes chamada Catálogo) lista as peças sob o selo **Peças**, cada uma como um cartão com uma pequena imagem da peça.

![As peças da Biblioteca: as peças do projeto como cartões](shots/parts-library.webp)

- **Nova peça** cria uma e a abre no Editor de peças.
- Em um cartão: **Colocar** (também um clique no cartão) a coloca na mão para posicionar, **Abrir no editor de peças** a edita, **Duplicar** cria uma cópia para alterar, e **Salvar na biblioteca** a guarda neste computador como um arquivo `.lapinpart`.
- Em **Das bibliotecas**, as peças guardadas (e as das pastas do escritório e de extensões) têm a mesma imagem e um botão **Colocar**: a peça é adicionada ao projeto e colocada na mão imediatamente.

Uma peça que ninguém colocou é editada em um **objeto temporário**, que desaparece quando o editor fecha; a peça permanece.

## Veio, tipo de peça e a lista de peças

Os corpos de uma peça são as suas **chapas** (tábuas/painéis) quando você faz mobiliário: os lados, o fundo, o topo e o fundo traseiro de um módulo. Cada chapa tem um **veio** e um **tipo de peça**, e a lista de peças os conta.

- **Veio**: em que direção corre o veio da madeira na chapa. **Ao longo do lado mais longo** é o que toda chapa tem até você definir outra coisa. **Vertical** corre para cima em uma chapa em pé e de frente para trás em uma deitada (uma prateleira, um tampo); **Horizontal** corre através de uma chapa em pé e através do armário em uma deitada; uma **Direção desenhada** são três números nos próprios eixos da peça (x, y, z), aplicados sobre a face de cada chapa.
- **Tipo de peça**: uma palavra para o que a chapa é (Lateral do módulo, Prateleira, Fundo, Porta, Frente de gaveta…). O Lapin sugere algumas; qualquer palavra sua é mantida.

Defina-os para uma chapa no Editor de peças: o formulário do corpo tem **Veio** e **Tipo de peça**, de modo que toda cópia colocada da peça os recebe. Defina-os para uma peça colocada (ou qualquer sólido do Studio) na sua seção **Chapa** em Propriedades: o veio ali vale para todas as suas chapas e prevalece sobre o da peça. A seção também lista as suas chapas conforme o Lapin as mede, comprimento ao longo do veio × largura × espessura. Uma chapa com um veio definido mostra a textura do seu material aplicada ao longo dele em 3D; uma chapa sem veio é desenhada como sempre foi.

![A seção Chapa de um módulo de armário: o veio vertical, o tipo de peça, as cinco chapas medidas](shots/woodworking-board.webp)

### Girar veio: vire o veio de uma chapa com um clique

**Studio → Partes → Girar veio** (também **Interiores → Chapas → Girar veio**, ou digite **GRAIN** na linha de comando) gira o veio de uma chapa em 90° com um clique:

1. Inicie a ferramenta e passe sobre uma chapa na vista 3D. A face dela se ilumina com uma seta ao longo do veio atual e, ao lado do cursor, o que um clique faz com ela (*Lado esquerdo: Lado maior → Horizontal*).
2. Clique. O veio gira um quarto de volta: **Vertical** vira **Horizontal** e vice-versa; **Ao longo do lado mais longo** vira a direção perpendicular a ele; uma direção desenhada gira 90° sobre a face da chapa. A textura em 3D acompanha na hora, e a lista de peças mede o novo comprimento e a nova largura da chapa na próxima vez em que for exibida.
3. Clique em mais chapas, ou na mesma novamente. Cada clique é um único passo de desfazer. **Esc** sai da ferramenta.

Em uma peça colocada com várias chapas (um módulo, um conjunto), apenas a chapa em que você clicar gira: as outras mantêm o seu veio. Para girar muitas chapas de uma vez, selecione-as primeiro e clique em uma delas, ou selecione-as e digite **GRAIN**: toda chapa de toda peça selecionada gira. Escolher um veio na seção **Chapa** o define novamente para a peça inteira e substitui as rotações feitas chapa a chapa.

![Girar veio sobre a lateral de um módulo: a seta do veio e o que um clique faz com ela](shots/rotate-grain-hover.webp)

![A seção Chapa após um clique: o lado esquerdo com 560 de comprimento, o seu veio transversal](shots/rotate-grain-board.webp)

**Studio → Partes → Lista de peças** (e **Interiores → Lista de peças**) cria uma tabela de cada chapa das peças colocadas, e dos sólidos do Studio que são mobiliário ou têm um veio ou tipo de peça próprios: o seu conjunto (o grupo em que está), peça, chapa, tipo de peça, material, comprimento ao longo do veio, largura e espessura em milímetros, veio e quantidade. Chapas iguais formam uma única linha com a sua contagem, como as traz o plano de corte de marcenaria. As medidas são tiradas em cada chapa conforme construída, portanto um painel mais espesso ou uma chapa cortada por um cortador lista a sua medida real. Exporte para CSV ou XLSX como qualquer tabela.

![A lista de peças: dois módulos, um com painéis mais espessos, as suas chapas agrupadas](shots/woodworking-part-list.webp)

Para enviar as chapas para um programa CNC, exporte-as como STEP por propriedade: veja [STEP por propriedade](import-export.md#step-by-property).

## Painéis a partir de um corpo guia

Mobiliário é mais rápido de construir em torno de um volume do que chapa por chapa. Um **corpo guia** é esse volume: uma referência em torno da qual a peça é construída, nunca um corpo da própria peça. Ele não tem material, volume, quantitativos, IFC nem lugar na lista de peças; é desenhado como um contorno azul (azul também enquanto a peça estiver selecionada), com um **triângulo na sua face frontal apontando para cima** para que você sempre veja qual lado é a frente (o −Y da peça) e qual lado é para cima. A caixa de uma nova peça é o seu corpo guia; para tornar qualquer corpo um corpo guia, ou para tornar a caixa um sólido novamente, altere a sua **Operação** para **Corpo diretor (referência)** ou de volta para **Novo**.

![Uma nova peça de módulo no Editor de peças: a sua caixa guia em azul, o triângulo na sua frente](shots/studio-panels-driving.webp)

As suas faces são de onde vêm os **painéis**. As ferramentas de painel ficam no fim das ferramentas do Editor de peças (e em **Studio → Partes → Painéis**):

| Ferramenta | No que você clica e depois o que define |
|---|---|
| **Painel a partir de uma face** | Qualquer face do corpo guia. O painel é pré-visualizado como um contorno tracejado sobre ela; arraste ou digite a sua **espessura**: positivo vai para dentro, negativo fica fora da face. O seletor **Centrado** no selo o centraliza na face. |
| **Painel vertical** | A face esquerda ou direita do corpo guia. O plano se move para dentro a partir dela conforme você arrasta; digite o **deslocamento** (`300`) e pressione Enter: uma divisória fica ali. |
| **Painel horizontal** | A face inferior ou superior: uma prateleira, com o deslocamento para cima ou para baixo a partir dela. |
| **Painel frontal** | A face frontal ou traseira: um fundo ou uma frente recuada. |

Você clica através do contorno azul: o Lapin encontra a face do corpo guia sob o cursor, mesmo atrás de painéis já criados. Os painéis verticais, horizontais e frontais têm 18 mm de espessura, ou a espessura do parâmetro **T** (ou **Thickness**) da peça quando ela tem um.

Um painel **para nos painéis criados antes dele** que ele encontra: faça primeiro as laterais, depois a base e o topo vão entre elas, e um fundo entre os quatro. Essa é a junta de canto, uma junta de topo onde o painel anterior passa direto.

![Um módulo montado com laterais, base, topo, um fundo recuado 10 mm e uma divisória](shots/studio-panels-carcass.webp)

Altere um painel com o lápis na linha dele no navegador:

- **Espessura**, e como ele **Fica**: dentro da face, centrado nela ou fora dela (uma porta).
- **Deslocamento**: o quanto fica recuado a partir da sua face (`10 mm` para um fundo recuado; negativo vai para fora).
- **Encosta em**: os painéis nos quais ele encosta de topo. Para inverter uma junta, desmarque a lateral aqui e marque este painel no formulário da lateral. Em qualquer ângulo, a extremidade apoia-se na face do outro painel em toda a espessura, e o painel que passa direto fecha o canto, também em um canto inclinado ou interno (côncavo).
- **Em meia-esquadria com**: os painéis com que se encontra em meia-esquadria: ambos são cortados no plano a meio caminho entre eles, em qualquer ângulo e com espessuras diferentes. Marcar isso define a meia-esquadria em ambos os painéis de uma só vez (um único passo de desfazer) e remove a junta de topo deles.
- **Arestas recuadas**: esquerda, direita, frente, trás, baixo, cima, cada uma sendo um comprimento ou `=formula` (uma prateleira recuada `20 mm` da frente).
- **Ativo**: desligado, o painel fica fora da peça, das suas listas e do IFC; **Criado quando** aceita uma fórmula dos parâmetros (`HasShelf`), para que uma mesma peça possa ser um armário ou uma caixa de gaveta.
- **Veio ao longo do**: a borda do painel ao longo da qual o veio corre (a sua borda esquerda, direita, frontal, traseira, inferior ou superior). Ele permanece nessa borda quando os tamanhos da peça mudam, a textura da madeira o acompanha, e a lista de peças mede o comprimento do painel ao longo dela. Na coluna **Veio** da lista de peças, o painel lê-se *Ao longo da sua borda inferior* (ou a borda que você escolheu). Vazio: o veio conforme definido em qualquer chapa (Girar veio, a seção **Chapa**).
- **Material** e o nome. O tipo de peça é definido como em qualquer chapa.

**Veio do painel** (junto às ferramentas de painel) escolhe a borda do veio em 3D: passe sobre um painel de uma peça colocada, e uma seta âmbar grossa com contorno escuro corre ao longo da borda mais próxima do cursor, desenhada sobre tudo para aparecer em qualquer cor de painel; clique para fazer o veio correr ao longo dela. Cada clique é um único passo de desfazer; **Esc** sai da ferramenta.

![O formulário de um painel: a sua espessura, deslocamento, os painéis em que para e as suas bordas recuadas](shots/studio-panels-form.webp)

Todo número pode ser uma fórmula, e todo painel é recalculado a partir do corpo guia, de modo que alterar **W**, **D** ou **H** (ou os valores de uma cópia colocada) move todos os painéis junto. Se a face da qual um painel foi feito tiver desaparecido (o contorno guia perdeu um lado), o restante da peça continua sendo construído e o painel é listado nos problemas da peça: escolha outra face para ele ou remova-o. Um corpo guia com painéis feitos a partir dele não pode ser removido; desative-o ou remova os seus painéis antes. Painéis são chapas reais: têm material, IFC, quantitativos, veio e entram na lista de peças.

## Restringir peça: os esboços próprios de uma peça


Uma peça cujos corpos são escritos como cantos (`[W, D]`, `[W - L, L]`…) pode ser convertida em uma com **esboços próprios**. No navegador, pressione **Restringir a peça** abaixo de Corpos. O contorno de cada corpo vira um esboço no seu plano, com cada canto preso por cotas horizontais e verticais que carregam as mesmas fórmulas, de modo que a peça mantém exatamente a forma e o volume que tinha. O navegador passa então a listar esses esboços, indicando o quão livre está cada um, e o botão desaparece. É um único passo de desfazer.

![O navegador após Restringir peça: os esboços da peça, cada um totalmente restringido](shots/studio-part-constrained.webp)


## Editando o esboço de uma peça

O esboço de uma peça abre na **mesma tela de esboço que qualquer outro esboço no Lapin**:

- a câmera 3D gira para olhar de frente para o plano do esboço e volta quando você sai;
- o restante da peça fica esmaecido, e o esboço é desenhado no seu plano: as suas formas coloridas conforme o quão livres estão (azul livre, escuro totalmente preso, vermelho em conflito), os seus glifos de restrição e as suas cotas;
- a barra na parte inferior nomeia o esboço, informa quantos **graus de liberdade** ele ainda tem e reúne as ferramentas de Desenho, as ferramentas de restrição, **Concluir esboço** e **Cancelar**;
- o esboço é da **peça**, portanto todo objeto dela acompanha quando você conclui. Ele é mostrado com os valores **padrão** da peça: quando este objeto tem valores próprios, uma nota diz *Editando a peça: os valores mostrados são os padrões dela*.

![O esboço de uma peça na tela de esboço: a câmera perpendicular ao plano, as formas, os glifos e a barra](shots/studio-part-sketch.webp)

- **Desenhar e editar** com os comandos de Desenho: **Linha**, **Polilinha**, **Spline**, **Retângulo**, **Círculo**, **Arco**, **Elipse**, **Deslocar**, **Aparar**, **Estender**, **Concordância**, **Chanfro**, **Apagar**, além de Mover, Copiar, Girar e Espelhar. Um ponto colocado sobre um existente permanece **coincidente** com ele (segure Ctrl para colocá-lo livre). O esboço de uma peça aceita linhas, polilinhas, splines, círculos, arcos e elipses: uma hachura, um texto ou uma linha de construção é recusado ao concluir.
- **Restrições**: as mesmas ferramentas de um esboço em planta. Dê um clique duplo em uma cota para alterar o seu valor, ou digite `=` e uma fórmula dos parâmetros (`=W - 2*L`), ou `Name = value` para criar um parâmetro. Veja [Restrições de esboço](sketch-constraints.md).
- **Abrir em 2D** mostra o mesmo esboço em vista plana; **Voltar para 3D** retorna.

![Uma linha desenhada com Linha de Desenho no esboço da peça](shots/studio-part-sketch-line.webp)

**Concluir esboço** (ou **Esc** sem nenhum comando em execução) grava o esboço na peça em **um único passo de desfazer**: todo objeto da peça acompanha, e as formas que já estavam ali mantêm a sua identidade. Se o esboço não puder ser mantido (não resolve, um corpo perde o seu contorno), o Lapin explica o motivo e o esboço permanece aberto. **Cancelar** descarta o que foi desenhado.

## Elementos que uma peça contém

Uma peça pode conter **elementos nativos**: paredes, lajes, mobiliário, equipamentos de instalações e o que mais estiver em um pavimento. Crie um banco, coloque a parede atrás dele dentro da peça, e cada objeto da peça passa a ter a sua própria parede.

1. Coloque um objeto da peça e desenhe ou coloque os elementos ao lado dele, no mesmo pavimento.
2. Selecione a peça colocada junto com os elementos e escolha **Studio → Adicionar à peça**. Sem uma peça colocada e outros elementos selecionados, um aviso indica o que selecionar.
3. Os elementos agora pertencem à peça: todo outro objeto da peça recebe a sua própria cópia, posicionada do modo como a peça está.

![Um banco com uma parede atrás dele, com o segundo objeto girado e mais largo](shots/part-members-3d.webp)

**Editando.** Abra o Editor de peças (**Tab**) e os elementos podem ser selecionados e editados ali, com qualquer comando: altere a espessura da parede, mova-a, dê a ela um tipo. A alteração é gravada de volta na peça e alcança toda peça colocada. Fora do editor, um clique em um elemento de uma peça seleciona a peça; as suas Propriedades informam qual peça o contém, com **Editor de peças**.

**Elementos no navegador.** O navegador tem uma seção **Elementos** listando cada elemento com a sua classe. **Selecionar** o seleciona, e **Soltar** o libera: ele permanece neste objeto como um elemento comum e sai dos outros objetos.

**Conduções.** Um atributo de um elemento pode acompanhar uma fórmula dos parâmetros da peça: escolha o atributo (`length` ou `height` de uma parede, por exemplo), digite a fórmula (`W`, `H / 2`) e pressione **Conjunto**; o botão da lixeira interrompe isso. Com `length = W`, a parede fica tão comprida quanto o banco é largo, em cada objeto, qualquer que seja a sua largura. Um valor conduzido acompanha a sua fórmula.

![O navegador: a parede sob Elementos, o seu comprimento conduzido por W](shots/part-members-tree.webp)

**O que se move com a peça.** Mover, girar, espelhar, copiar e excluir um objeto da peça leva os seus elementos junto. Uma peça feita apenas de elementos não precisa de nenhum corpo próprio.

**No IFC.** Os elementos são gravados como as suas próprias classes (um IfcWall continua sendo um IfcWall). Cada um faz parte da peça colocada por meio de uma relação de agregação (`IfcRelAggregates`), e uma peça feita apenas de elementos é gravada como um `IfcElementAssembly`. Os quantitativos são contados uma única vez, nos elementos, e não novamente na peça.

**Limites.** Uniões com paredes fora da peça não são mantidas quando a peça é reconstruída. Um elemento vindo de um arquivo, um sólido do Studio, uma abertura de parede (escolha a parede dela, que a traz junto) ou uma peça colocada não pode ser adicionado.

## Salvar como peça e Decompor peça

Você não precisa começar no Editor de peças. Modele no lugar, com sólidos, esboços e elementos, e depois **salve o que fez como peça**: um suporte desenhado como uma chapa, uma haste e um furo vira uma única peça colocada que você pode colocar de novo, alterar pelos seus parâmetros e listar em tabelas.

1. Selecione o que compõe a peça: sólidos do Studio (com as booleanas ativas que os cortam), traçados fechados e elementos nativos.
2. Pressione **Studio → Peças → Salvar como peça**, escolha **Salvar como peça…** no menu de clique direito, ou digite **SAVEPART** (**Bloco** do Rhino).
3. O Lapin pede a **origem** da peça: clique em um ponto, ou pressione <kbd>Enter</kbd> para usar o canto mais baixo da seleção, no nível do seu pavimento. Os eixos da peça são os do modelo.
4. A caixa de diálogo **Salvar como peça** pergunta o **nome** e a **classe IFC** (a do primeiro sólido) e lista tudo o que foi selecionado com o que cada item se torna. **Manter os originais** os deixa onde estão e coloca a peça por cima. Pressione **Salvar como peça**.

![A caixa de diálogo Salvar como peça: o nome Bracket, a sua classe, e uma chapa, uma haste, um corte e um furo listados com o que cada um se torna](shots/save-as-part-dialog.webp)

Uma única peça colocada fica onde a seleção estava, e está selecionada. O passo inteiro é **um único passo de desfazer**.

![O suporte como uma peça colocada: um único objeto no modelo, selecionado](shots/save-as-part-3d.webp)

**O que vira o quê.**

- Um **sólido do Studio** vira um **corpo** da peça. Uma extrusão ou uma revolução mantém a sua receita: o seu esboço é copiado para a peça com as suas restrições, com a sua profundidade ou ângulo e os seus passos (arredondamentos, cascas); uma caixa e um cilindro viram o esboço extrudado que são. O Lapin só mantém uma receita quando a peça resulta com o volume do sólido, dentro de 1 mm³. Uma **booleana ativa** vira **Unir**, **Cortar** ou **Interseccionar** da peça, sobre o corpo em que atuava.
- Um **traçado fechado** com a função **Furo** vira um corpo que corta. Qualquer outro traçado fechado vira um corpo empurrado 0,5 m.
- Um **elemento nativo** (uma parede, uma laje, mobiliário) vira um **membro** da peça, como em Adicionar à peça; uma porta ou janela vem com a sua parede. Cotas e textos ficam de fora.
- Qualquer outro sólido (uma malha, um SubD, uma varredura, um loft, uma esfera, um sólido esboçado em um plano inclinado) é mantido como um **corpo fixo** dos seus triângulos: mantém a sua forma, mas nenhum parâmetro o comanda. O Lapin os nomeia quando termina.

**GlobalIds.** A peça colocada recebe **o GlobalId do primeiro sólido** (o sólido que os outros cortam ou unem), portanto continua sendo o mesmo objeto para tabelas e IFC. Os membros mantêm os seus. Os outros sólidos desaparecem, como as formas reunidas por Adicionar. Com **Manter os originais**, a peça recebe um novo.

**Recusado, com o nome do elemento.** Uma peça colocada (abra-a no Editor de peças), um elemento em outro pavimento que o restante, uma booleana com algo que não está selecionado, um traçado aberto, uma porta sem a sua parede: o Lapin diz qual e não altera nada.

**Peça a partir de esboço** e **Adicionar à peça** continuam, por hábito e para scripts: na faixa de opções ficam sob a seta de **Salvar como peça**, e **Peça a partir de esboço** continua na guia Desenho.

### Decompor peça

**Studio → Peças → Decompor peça** (ou **EXPLODEPART**, **ExplodeBlock** do Rhino, ou <kbd>EXPLODE</kbd> com apenas peças colocadas selecionadas) devolve a peça como coisas simples: os seus corpos viram **sólidos do Studio** com os seus esboços em planos de referência onde a peça os tinha, e os seus membros viram elementos comuns. A própria peça continua no projeto (**Studio → Peças…**), pronta para ser colocada de novo. É **um único passo de desfazer**.

![A peça decomposta: a chapa, a haste, o corte e o furo são sólidos de novo, cada um selecionado](shots/save-as-part-exploded.webp)

## Modelagem escultural e saída CNC

O **Editor de peças** inclui um grupo de ferramentas **Sculptural & CNC** para peças ornamentais e prontas para CNC:

- **Trança**: gera cordas torcidas de vários fios, tranças planas ou tecidos tubulares de cestaria ao longo de qualquer curva 3D ou esboço, com passo, amplitude, perfil e sentido (S/Z) comandados por fórmulas.
- **Entalhe**: percorre um perfil de fresa em V, ponta esférica, fresa reta ou goiva com profundidade variável (entrada e saída suaves em rampa) para entalhar caneluras e ornamentos, além de alívios de canto opcionais tipo dogbone/T-bone 2,5D em esboços extrudados.
- **Baixo-relevo**: transforma qualquer mapa de altura PNG (8 ou 16 bits) em um baixo-relevo plano ou cilíndrico estanque, com atenuação de borda e suavização. Quando uma extensão de mapa de profundidade está instalada (`@lapin/sdk` `addDepthProvider`), um botão **Generate depth map** transforma uma fotografia em um mapa de altura localmente.
- **Deformar** (`Bend`, `Twist`, `Taper`) e **Flow** (`Flow along curve`): deformam ou envolvem qualquer corpo escultural ao longo de uma curva, preservando a estanqueidade.
- **Decalque**: traça contornos fechados a partir de um PNG de referência diretamente em um esboço editável da peça.
- **CNC**: verifica rebaixos verticais de 3 eixos (`-Z`), cantos internos fechados, paredes finas e desperdício de material; exporta **STL** binário, **3MF** (milímetros, Z para cima, origem G54) e **mapas de altura PNG de 16 bits**; divide peças grandes demais em **ladrilhos do tamanho da mesa com furos de pino de alinhamento**; ou **fatia** um sólido em camadas de chapa 2,5D como um **DXF** aninhado.

## Para onde ir em seguida

A página Studio explica como modelar sólidos, e a página Famílias explica como funcionam o gerenciador de Peças, o posicionamento e Criar peça a partir de esboço. Os esboços em uma peça são mantidos com **restrições** e cotas: veja [Restrições de esboço](sketch-constraints.md).
