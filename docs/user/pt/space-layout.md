---
title: Layout de espaços
order: 46
summary: Esboce os ambientes de uma casa sobre os eixos da estrutura com cortes, blocos e um pincel, verifique-os em relação aos seus requisitos, ajuste-os em direção às suas áreas-alvo e construa paredes, lajes, ambientes, portas, janelas, a escada e a cobertura em um único passo.
---

Um layout de espaços é a planta de uma casa antes de existir qualquer parede: os eixos da estrutura, os ambientes que você quer com as suas áreas-alvo e o contorno de cada pavimento dividido em ambientes. Você o desenha de forma aproximada, como com blocos; o Lapin lê quem toca em quem, verifica-o em relação aos seus requisitos, endireita-o quando solicitado e o constrói. O layout é mantido como um texto curto, o mesmo na ferramenta de planta e em uma célula de layout de um notebook, para que um modelo de IA local possa escrever o primeiro para você.

Ele funciona em dois lugares:

- **Arquitetura → Layout de espaços** (<kbd>SY</kbd>) em uma vista de planta, para desenhar com o mouse;
- uma **célula de layout** do notebook Python, onde o mesmo desenho fica abaixo do seu texto, ao lado de cálculos e código (veja [Scripts Python](python.md#space-layout-cells)).

## Desenhando os ambientes

**Arquitetura → Layout de espaços** esmaece a planta e coloca os controles do layout no lugar de Propriedades; **Concluir** (ou <kbd>Esc</kbd>) sai dela. **Novo layout** começa a partir de três vãos por dois (eixos A–D, 1–3), o programa de uma pequena casa e o térreo como um único ambiente a cortar. Cada gesto é um único passo que **Desfazer** reverte.

![A ferramenta Layout de espaços: uma casa de dois pavimentos sobre os seus eixos, o programa e os requisitos ao lado](shots/space-layout-tool.webp)

- **Cortar**: desenhe uma linha atravessando um ambiente. Ela faz snap no eixo mais próximo ou no módulo de 10 cm e divide o ambiente; a parte menor passa a ser o ambiente escolhido no programa (escolha *Cozinha* e depois corte-a da sala de estar) ou um novo ambiente.
- **Organizar**: arraste uma linha entre dois ambientes para movê-la (um cresce, o outro encolhe, e ela para onde começa um terceiro ambiente); arraste um ambiente sobre outro de tamanho semelhante para trocá-los de lugar; clique em um ambiente para selecioná-lo.
- **Pintar** e **Apagar**: pincele quadrados de 0,30 a 1,20 m para dentro do ambiente selecionado ou para fora de todos os ambientes, para formatos em L e T.
- **Posicionar**: o botão quadrado ao lado de uma entrada do programa posiciona o seu bloco, dimensionado para a sua área-alvo, nas células livres onde você clicar; os seus lados fazem snap em um eixo ou em uma linha de ambiente próxima. Um terraço ao lado da casa é posicionado dessa maneira.
- **Travar**: o cadeado mantém um ambiente onde ele está: nenhum gesto o move, nem o comando Ajustar.
- **Pavimentos**: uma guia por pavimento; **+ Pavimento** adiciona um acima com a escada onde ela está e o restante como um único ambiente a cortar. O pavimento abaixo aparece como um fantasma tracejado, para empilhar banheiros e paredes. A escada é um único bloco atravessando todos os pavimentos: movida em um, ela se move em todos.

![O pavimento superior desenhado sobre o fantasma do térreo; o terraço é um espaço externo](shots/space-layout-storeys.webp)

## Linhas e os seus papéis

As linhas entre ambientes são as linhas de referência das paredes. Cada trecho de linha tem um papel, que a construção transforma em um elemento:

| Papel | Desenhado | Torna-se |
|---|---|---|
| Parede de envoltória | grosso, preto | uma parede externa, com o isolamento para fora |
| Estrutural | grosso, cinza | uma parede interna portante |
| Divisória | fino | uma divisória |
| Aberto | pontilhado | nenhuma parede: uma linha de separação de ambiente (cozinha e sala) |
| Envidraçado | duplo, azul | uma parede-cortina |
| Guarda-corpo | com traços | um guarda-corpo |

Por padrão, o contorno do edifício (a sua **silhueta**) é de envoltória, uma linha sobre um eixo é estrutural e as demais são divisórias. **Linhas** pinta as exceções: escolha um papel, clique em uma linha (com <kbd>Shift</kbd>, todo o limite entre os seus dois ambientes); *Do código* devolve o seu padrão.

## Requisitos

Abaixo do programa, **Requisitos** lista o que o plano precisa atender, ✓ atendido ou ✗ não atendido com o motivo, após cada gesto. Passe o mouse sobre um deles para iluminar os seus ambientes no desenho.

![Um requisito sob o mouse: o banheiro do pavimento superior sobre o banheiro com chuveiro abaixo](shots/space-layout-checks.webp)

A lista contém as linhas `need` do texto do layout (uma cozinha aberta para a sala de estar, um quarto com porta para o hall, a sala de estar voltada para o sul, o banheiro sobre o de baixo, uma largura mínima, uma faixa de área: veja [Scripts Python](python.md#requirements-what-the-layout-must-meet)), a área-alvo de cada ambiente (atendida dentro de 10 %, contada como **líquida**, por dentro das paredes), a escada no mesmo lugar em todos os pavimentos e, marcadas como *indicativo*, as medidas em que um ambiente fica abaixo dos mínimos aproximados do próprio Lapin: essas são apenas avisos, nunca uma norma. Quando o layout tem linhas `brief` (um prompt de notebook as escreve: veja [abaixo](#o-briefing-verificado)), a lista começa pelas verificações do briefing, marcadas como *brief*.

## Ajustar

**Ajustar** endireita um desenho aproximado. Ele move as linhas em direção à área líquida-alvo de cada ambiente, mantendo quem toca em quem: paredes sobre eixos permanecem nos seus eixos, as demais linhas vão para passos de 10 cm, os ambientes mantêm uma largura mínima e proporção razoáveis e a largura de uma porta na sua parede com o hall, e os ambientes travados permanecem no lugar. A proposta é desenhada em laranja tracejado sobre o seu layout, com as linhas que se movem mais grossas, informando o que não pôde ser atendido e por quê. **Aceitar** a grava no layout; **Descartar** o deixa como estava.

Ajustar também busca atender aos **requisitos** que mover linhas consegue cumprir: os 0,90 m de uma porta entre dois ambientes (`need wc door hall`), uma largura mínima (lida em cada trecho de um ambiente em L, de modo que uma aba estreita também seja alargada), uma faixa de área, uma proporção, um lado compartilhado mantido comprido o suficiente para uso, um lado de fachada, um ambiente mantido sobre o de baixo; além da meta de cada ambiente dentro de 10 % e dos mínimos indicativos do Lapin. Abaixo da proposta ele informa quantos requisitos falham conforme desenhado e com a proposta, quais ele corrige e, para cada um que não consegue atender, o motivo: **Precisa de um corte diferente** (dois ambientes que não deveriam se tocar, ou deveriam e não se tocam, um ambiente sem lado na fachada pedida: mover linhas mantém quem toca em quem, portanto corte novamente ou mova um bloco), **Precisa de outro papel em um lado** (uma linha `edge` fornece isso) ou **Impedido pelos outros requisitos**. Um requisito já atendido conforme desenhado nunca é quebrado pela proposta.

![Proposta do Ajustar sobre o térreo: a linha entre a cozinha e a sala de estar movida em direção às suas metas](shots/space-layout-adjust.webp)

## Construir

**Construir** cria a casa em um único passo de desfazer:

- as paredes por papel, o seu eixo sobre as linhas do layout, com as paredes externas voltadas para fora;
- uma laje em cada pavimento no contorno da envoltória, com a abertura da escada;
- os ambientes entre as suas paredes, com os seus nomes e funções;
- a escada no seu bloco, do seu pavimento até o seguinte: reta em um bloco comprido e estreito, em dois lances paralelos (em U) nos demais casos;
- as portas e janelas a partir da função de cada ambiente, como em [portas e janelas a partir do ambiente](rooms.md#doors-and-windows-from-the-room): um quarto recebe uma porta para o hall e janelas nas suas paredes externas até atingir um oitavo do seu piso, uma sala de estar recebe janelas nas suas fachadas, um banheiro recebe uma porta estreita e uma janela pequena e alta, e o hall recebe a entrada;
- espaços externos (um terraço, uma loggia, uma varanda, um alpendre) como [espaços externos](rooms.md#outdoor-spaces), com o seu próprio piso e uma platibanda ou guarda-corpo nos seus lados abertos;
- a cobertura, escolhida ao lado de Construir (*Sem cobertura*, quatro águas, duas águas, uma água ou plana), sobre o contorno do pavimento superior.

![A casa construída: paredes, lajes, ambientes, portas, janelas, a escada e o terraço](shots/space-layout-built.webp)

Altere o layout e clique em **Construir** novamente: a casa é reconstruída e os seus elementos mantêm os seus IDs, portanto tabelas, identificadores e vínculos com eles permanecem. Uma porta que você moveu ou inverteu à mão fica onde você a colocou.

![A mesma casa em 3D, sob a sua cobertura de quatro águas](shots/space-layout-3d.webp)

As proporções, alturas e composições que a construção utiliza são indicativas: confira-as com a sua própria norma. A partir de um notebook, a construção aceita regras (tipos e espessuras de parede, qual ambiente recebe qual porta ou janela, o lado da entrada, o formato da escada, a platibanda e o caimento do terraço, a inclinação e o beiral da cobertura): veja [Scripts Python](python.md#space-layout-cells).

## Em um notebook: de um briefing a uma casa

O notebook de exemplo `python/examples/house_p1e.py` percorre o caminho completo para um térreo, um pavimento superior e uma cobertura (P+1E):

1. uma célula de **cálculo** com os vãos dos eixos, a altura dos pavimentos e as espessuras das paredes;
2. uma célula de **prompt** com o briefing; **Gerar** pede a um modelo local do Ollama uma célula de layout e uma célula que a constrói (`gemma4:12b` escreveu os melhores layouts nos nossos testes);
3. a célula de **layout**: o programa, os requisitos e a árvore de cortes de cada pavimento, desenhada abaixo dela com as mesmas ferramentas da ferramenta de planta;
4. **Ajustar**, na célula ou em código;
5. a **construção** com as suas regras;
6. uma célula de **resultado** com as áreas líquidas em relação às suas metas, o envidraçamento de cada ambiente e os requisitos, mantida com o projeto.

### O briefing, verificado

Um modelo local pequeno pode escrever um layout que parece bom na leitura e ainda assim ignorar o briefing: os quartos no térreo, sem escada, um ambiente tirado do próprio exemplo do Lapin. Por isso, antes de escrever o layout, o modelo resume o briefing em algumas linhas `brief`, uma por pavimento, e o Lapin verifica o layout em relação a elas:

```
brief P: living, kitchen, bath, hall, stair
brief E: 2 bedroom, bath, hall, stair, terrace
```

Um item é uma contagem (quando houver mais de um), a função de um ambiente (living, kitchen, dining, bedroom, bath, wc, hall, storage, office, technical, stair, terrace…) e, quando o briefing informar uma, uma área em m². Onde o briefing declara um número claramente (P+1E, uma casa térrea, três quartos, *trei dormitoare*), o Lapin corrige o resumo com ele e adiciona a escada e um hall a cada pavimento de uma casa com vários pavimentos. As linhas ficam no topo da célula de layout, onde você as lê e edita como qualquer outra linha.

A lista de requisitos então começa pelas verificações do briefing, marcadas como *brief*: os pavimentos, cada ambiente pedido pelo briefing no seu pavimento (e a sua área líquida dentro de 15 % quando o briefing informa uma), nada em um pavimento que o briefing não pediu (halls à parte) e a escada em cada pavimento. Passe o mouse sobre uma verificação para iluminar os ambientes a que ela se refere. Quando o layout do modelo não as cumpre, o Lapin pergunta novamente a ele uma vez, dizendo o que o briefing pediu e o que o layout tem ("the brief asks for 2 bedroom on E; the layout has none there; on P: bed1, bed2"), e mantém a resposta que falha em menos itens. Modelos pequenos ainda deixam passar alguns: corrija as árvores de cortes à mão, ou escreva um prompt abaixo pedindo para corrigir as verificações que falharam.

![A célula de layout do exemplo: o térreo desenhado abaixo do seu texto, os requisitos atendidos](shots/space-layout-cell.webp)

Altere um eixo ou uma espessura no cálculo, clique em **Executar tudo**, e a casa acompanha, mantendo os seus IDs.

![A célula de resultado: áreas líquidas em relação às suas metas, envidraçamento, requisitos](shots/space-layout-result.webp)
