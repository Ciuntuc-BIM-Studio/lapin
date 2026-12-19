---
title: Desenhos de fabricação
order: 105
summary: Crie a prancha própria de um elemento em uma única caixa de diálogo: as suas vistas desenhadas a partir dos seus próprios eixos, com as suas dimensões gerais e os seus dados, sempre ao vivo.
---

<!-- video shop-drawings -->

## O que é um desenho de fabricação

Um desenho de fabricação é o desenho de **um único elemento**: uma barra de aço, uma peça do Studio, uma chapa. Ele tem a sua própria prancha com o carimbo, as vistas que você marcou — desenhadas a partir dos **próprios eixos** do elemento (X ao longo da peça, Y transversal a ela, Z para cima) e não dos do projeto —, as dimensões gerais do elemento e uma tabela com os seus dados (nome, material, perfil, peso e semelhantes) acima do carimbo.

Todas as vistas são tomadas nesse **mesmo referencial**, portanto a frontal, a superior, a lateral e a isométrica sempre concordam entre si, seja qual for a orientação do elemento no edifício. Os eixos de um móvel são aqueles com os quais ele foi colocado: X ao longo dele, a sua **frente** na face que a vista frontal enxerga, Z para cima. Um elemento sem eixos próprios (um elemento importado) fica em pé, a menos que seja realmente inclinado, como um caibro. Para desenhá-lo como a planta o vê, escolha **Eixos → O UCS do projeto**.

O desenho está sempre **ao vivo**. As vistas são vistas do modelo como quaisquer outras, então quando você altera o elemento a prancha muda com ele; nada é uma cópia.

## Criar um desenho

Selecione **um** elemento, clique com o botão direito nele e escolha **Criar desenho…**, ou clique em **Desenho de fabricação** na guia **Anotar**. Se nada estiver selecionado, ou houver mais de um elemento, o Lapin pede que você selecione um único.

![A caixa de diálogo Criar desenho: a peça com uma caixa de seleção em cada face, os cortes, as opções e a prancha ao vivo](shots/shop-drawing-dialog.webp)

À esquerda está o próprio elemento, desenhado pelo motor em isométrica com os seus eixos: **X** vermelho, **Y** verde, **Z** azul. Cada uma das suas seis faces tem uma caixa de seleção: **Frontal**, **Posterior**, **Superior**, **Inferior**, **Esquerda** e **Direita**. Marque uma face para colocar a vista dessa face na prancha. A caixa **Isométrica** adiciona a vista isométrica.

Abaixo dela, **Cortes** são seções paralelas às faces. Cada eixo tem um botão **Adicionar**, e cada corte que você adiciona tem um controle deslizante ao longo desse eixo, de uma ponta à outra da peça, com a sua posição em milímetros a partir da origem da peça. Adicione quantos precisar; o × no fim de uma linha remove um corte.

À direita você escolhe como a prancha é montada:

- **Regra**: o conjunto de vistas, cotas e cortes de que parte o tipo do elemento. A regra do seu tipo vem primeiro; outra regra preenche novamente as caixas.
- **Escala**: **Auto**, ou de 1:1 a 1:100.
- **Papel**: **Auto**, ou de A4 a A0. Com **Auto**, o Lapin escolhe o menor papel em que as vistas cabem.
- **Projeção**: **ISO E (primeiro diedro)** é o método europeu: a vista superior é desenhada **abaixo** da vista frontal, e a vista esquerda à sua direita. **Terceiro diedro** coloca cada vista do lado de onde ela é vista. A projeção do projeto é a escolha inicial.
- **Cotas**: **Total** coloca o comprimento, a largura e a altura da peça nas vistas; **Nenhuma** as deixa de fora.
- **Eixos**: **Os eixos próprios do elemento** (o modo habitual para uma peça) ou **O SCU do projeto**: X ao longo do eixo X do UCS em planta, Z para cima, com a caixa em volta do elemento nesses eixos. Sem UCS definido, são os próprios eixos da planta.
- **Preferir**: quando ambos não puderem ser mantidos, se vence o papel ou a escala que você escolheu.

A **pré-visualização** abaixo das opções é a prancha real, composta pelo motor cada vez que você muda alguma coisa. Abaixo dela você lê o papel e a escala que ela adotou. Se as vistas não couberem, um aviso indica isso: escolha um papel maior ou uma escala menor.

As opções partem da regra, então na maioria das vezes você pode clicar em **Criar** de imediato.

## A prancha

**Criar** gera o desenho em uma única etapa e abre a sua prancha.

![A prancha da peça: três vistas, as cotas gerais e a tabela de dados sobre o carimbo](shots/shop-drawing-sheet.webp)

As vistas são vistas comuns em uma prancha comum: mova-as, mude a escala delas, edite o carimbo. As vistas **mostram apenas o seu elemento**: o restante do modelo não é desenhado atrás dele.

### Girar uma vista

Uma vista da peça (não a isométrica) pode ser girada no papel, por exemplo para deixar uma barra comprida na vertical. Abra a vista e clique na seta de rotação na sua barra, ou clique com o botão direito na vista na prancha, e escolha **Rodar a vista 90° no sentido anti-horário**, **Rodar a vista 90° no sentido horário**, **Rodar a vista 180°** ou **Rodar a vista por um ângulo…**; **Vista não rodada** a devolve ao normal. Com a vista aberta, o comando **PLAN** também pede o ângulo. A vista gira na tela, na prancha, no PDF e no DXF, levando as suas cotas junto, e a prancha é reorganizada em volta dela. A rotação é mantida quando você atualiza o desenho.

### Marcadores de corte

Os cortes que um desenho cria são marcados apenas nas vistas do próprio desenho, nunca nas plantas do projeto. Para mostrar um em outro lugar, selecione-o e defina **Marca mostrada em** como **todas** nas suas propriedades.

## Barras de aço: furos, recortes e extremidades cortadas

Uma barra de aço (uma barra, ou uma viga ou pilar de aço) é desenhada pela regra **Barra de aço**: as suas vistas frontal e superior, uma isométrica e as suas **características** cotadas. Uma chapa de aço é desenhada pela regra **Chapa de aço**: a sua face e a sua borda.

- **Furos** vistos de frente são cotados em sequências: uma cadeia da extremidade da barra até o primeiro e o último furo de cada sequência e até a outra extremidade, com uma sequência de passo igual escrita **4×80 = 320**; acima dela as **ordenadas** de cada furo a partir do início da barra; à esquerda onde estão as linhas de furos através da barra; junto a cada sequência a sua quantidade e diâmetro (**5× Ø22**).
- Um **recorte** (uma extremidade entalhada) recebe o seu comprimento e a sua profundidade, e **Cortes nos entalhes** adiciona uma seção passando pelo meio de cada um.
- Uma extremidade **cortada fora de esquadro** mostra o seu ângulo na vista que o enxerga: em torno do lado na vista frontal, em torno da vertical na vista superior.

Escolha **Cotas → Características (furos, entalhes)** para qualquer elemento; a opção simples **Total** dá apenas o comprimento e a altura. Os furos de uma chapa e os de uma peça do Studio são encontrados a partir do seu corpo.

Os furos são feitos em sequência com o comando `steel.addHoles` (posição, quantidade, passo, diâmetro, através da alma ou de uma aba), a partir do Python ou do assistente; os furos de um arquivo SDNF entram junto com as suas barras.

As cotas são calculadas toda vez que a vista é desenhada, então acompanham a barra: faça um furo em outro lugar, alongue-a, e a prancha mostra isso. Uma linha de cota que você move fica onde a colocou conforme a barra muda (`drawing.moveDimension`).

## Marcas: peças idênticas

Peças idênticas compartilham uma **marca** (P12, C3, PL4…) e um desenho informa quantas existem. Duas peças são idênticas quando têm a mesma forma nos seus próprios eixos, dentro de meio milímetro, o mesmo material e o mesmo acabamento, seja qual for a maneira como estejam posicionadas no edifício: uma cópia girada ou movida, ou uma barra desenhada a partir da outra extremidade, é a mesma peça. Uma **imagem espelhada** não é: ela recebe uma marca própria.

**Anotar → Numerar peças** numera as peças de aço do projeto e toda peça que tenha um desenho de fabricação; **Criar desenho…** numera a sua peça por conta própria. O número da prancha é a marca, o seu nome é o tipo e a marca da peça, e a tabela de dados mostra a marca e a **quantidade**. Identificadores, tabelas e filtros os leem como os campos `{mark}` e `{qty}`.

As marcas não mudam depois de atribuídas, assim como os IDs das peças:

- um novo tipo de peça pega o próximo número do seu prefixo (as peças maiores primeiro);
- uma peça que você edita mantém a sua marca quando era a única dela; quando a marca tem outras peças, a editada pega uma nova marca e as outras mantêm as delas;
- depois que a prancha de uma peça sai em uma emissão, a sua marca fica **congelada**: uma peça editada pega uma nova marca;
- uma marca cujas peças foram todas excluídas permanece livre até você renumerar (o comando `marks.renumber`, que apenas o anfitrião de uma sessão compartilhada pode executar).

Um projeto de aço numerado pela primeira vez mantém as marcas que a sua tabela de barras de aço mostrava (C1, R1, P1…), exceto quando uma marca ali reunia imagens espelhadas: a segunda pega um novo número.

Qual lado de uma peça é a sua frente é determinado a partir da peça; para girá-lo para todas as peças da sua marca use `marks.setFrame` (um quarto de volta em torno da sua altura, ou de cabeça para baixo). Isso é guardado na marca, nunca na peça, de modo que uma peça vinda de um arquivo IFC nunca é alterada.

## Fazendo novamente

Abra **Criar desenho…** no mesmo elemento e o botão passa a ler-se **Atualizar**. Atualizar mantém a prancha e as suas vistas, bem como as suas próprias edições nelas (uma vista renomeada, uma linha ou uma nota desenhada em uma vista, elementos ocultos nela); as vistas são dispostas novamente na prancha. Um único **Desfazer** remove todo o desenho: a prancha, as suas vistas e o próprio desenho.

> Desenhos de conjuntos com a sua lista de peças, e todas as peças do projeto de uma só vez, virão em uma versão posterior.
