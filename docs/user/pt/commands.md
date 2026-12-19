---
title: Comandos e as palavras da linha de comando
order: 81
summary: Um único conjunto de comandos de desenho e modelagem, digitados com os nomes do AutoCAD ou do Rhino, iniciados a partir de Desenho ou do Studio, iguais em toda vista.
---

## Um único conjunto de comandos

Desenhar no Lapin é um único conjunto de comandos, esteja você desenhando uma planta, esboçando em uma face em 3D ou definindo uma peça. **Desenho** e **Studio** iniciam os mesmos comandos: a **Linha** da guia Desenho, a **Linha** da guia Studio, <kbd>L</kbd>, **LINE** e **Line** do Rhino são a mesma coisa. Desenhe com os botões ou digite uma palavra na linha de comando e pressione <kbd>Enter</kbd>.

Os nomes do Rhino são **apelidos** ao lado dos do AutoCAD: eles nunca substituem uma palavra que você já digita. <kbd>L</kbd> continua sendo Linha e <kbd>A</kbd> continua sendo Arco, e as palavras que você atribuiu aos seus próprios comandos (**Arquivo → Preferências → Atalhos**) são mantidas. A tabela abaixo lista cada comando com as suas palavras; digite qualquer uma delas, em maiúsculas ou minúsculas.

<!-- commands -->

**Empurrar/Puxar** responde à palavra **PushPull** (e é o <kbd>PU</kbd> da guia Studio). As **Booleanas** agem sobre a seleção: com sólidos do Studio selecionados, **BooleanUnion**, **BooleanDifference** e **BooleanIntersection** (ou **UNION**, **SUBTRACT**, **INTERSECT**) criam a booleana ao vivo do Studio, com o primeiro sólido como alvo; com formas desenhadas selecionadas, em uma vista, elas somam, subtraem e interseccionam as formas.

## Ajuda na linha de comando

Digite **HELP** e pressione <kbd>Enter</kbd>: ele pergunta qual comando e você digita a palavra dele (qualquer uma das suas palavras, inclusive as do Rhino, como `Sweep1`) e pressiona <kbd>Enter</kbd>. Ele então escreve as palavras do comando, onde ele funciona e o que ele pede, uma solicitação após a outra. <kbd>Enter</kbd> sem nenhuma palavra lista todos os comandos com as suas palavras. `?loft` faz isso de uma vez. As palavras são as mesmas que a linha de comando sugere enquanto você digita: a sugestão de um comando mostra as suas outras palavras e a tecla do seu botão.

![HELP Sweep1 no histórico de comandos: as palavras do comando, onde funciona e o que solicita](shots/commands-help.webp)

## A guia Studio e a guia Desenho

O grupo **Esboço** (Draw) da guia **Studio** inicia os comandos acima:

- **Linha**, **Retângulo**, **Círculo**, **Deslocar** e **Polilinha**, o **Arco por 3 pontos**, e **Aparar**, **Estender** e **Concordância** em **Edições do esboço**, na vista à sua frente: em uma planta, um corte ou uma elevação eles são os comandos da guia Desenho, desenhando naquela vista; em um plano de trabalho em 3D eles desenham nele.
- **Entrada direta**, um botão ao lado deles, é a chave entre desenhá-los ao modo do SketchUp e como comandos CAD ([abaixo](#entrada-direta)). Ligada na vista 3D, os botões Linha, Retângulo, Círculo e Deslocar desenham direto sobre a face sob o cursor, como no SketchUp ([Esboçando em 3D](studio.md#sketching-in-3d)).
- As suas teclas, <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KA</kbd> e <kbd>KO</kbd>, continuam como estavam.

## Entrada direta

**Entrada direta** é uma chave sobre os mesmos comandos, não outras ferramentas: **Studio → Esboço → Entrada direta**, e um botão no chip do plano de trabalho e no chip de uma ferramenta desenhando em 3D. Ela fica salva para este computador: ligada para a vista 3D e desligada para as vistas 2D até você mudar (a chave à sua frente é a da vista em que você está).

- **Ligada, na vista 3D**, Linha, Retângulo, Círculo e Deslocar (de qualquer guia, digitados como `L`, `REC`, `C`, `O` ou `LINE`, ou por <kbd>KL</kbd>, <kbd>KR</kbd>, <kbd>KC</kbd>, <kbd>KO</kbd>) desenham ao modo do SketchUp: o cursor infere extremidades, pontos médios, arestas e os eixos vermelho, verde e azul que estão no plano (as setas travam um deles), e um valor é digitado sem clicar em nenhuma caixa. Uma forma fechada ganha na hora a seta de empurrar/puxar. Sobre uma face plana, a face é o plano; com um plano escolhido como plano de trabalho (**CPLANE**, **Escolher uma face**, um plano de referência selecionado), eles desenham nele. Deslocar funciona sobre uma face, então em um plano nomeado ele atua como o próprio OFFSET do comando. Enquanto um esboço está aberto (Esboço na face, esboço de uma peça ou de um contorno), eles continuam como os comandos CAD, que preservam as restrições dele.
- **Desligada**, eles são apenas os comandos CAD: os snaps, o orto e o rastreamento de uma planta sobre o plano de trabalho, e os próprios valores digitados da linha de comando. Apenas um dos dois modos de snap funciona por vez.
- **Valores digitados** têm duas formas, e Entrada direta escolhe qual delas lê o que você digita em um canto ou comprimento:

| Você digita | Entrada direta desligada (linha de comando) | Entrada direta ligada |
|---|---|---|
| `1200,600` após o primeiro canto de um retângulo | o canto oposto em x 1200, y 600 | um retângulo de 1200 de largura e 600 de altura, na direção do cursor |
| `@1200,600` | a dimensão a partir do primeiro canto | o mesmo |
| `1200<30` após o primeiro ponto de uma linha | um ponto a 1200 e 30° a partir da origem | o próximo ponto, a 1200 ao longo de 30° a partir do último |
| `r300` para um círculo | não interpretado | um raio de 300 |
| `1200` | uma distância na direção do cursor | o mesmo |

`@` e `#` sempre significam o padrão da linha de comando, seja qual for o estado da chave.

![Entrada direta ligada: RECTANGLE com o primeiro canto posicionado e o tamanho digitado como 3 m, 2 m; o chip mostra o botão pressionado](shots/commands-direct-input.webp)

## Planos de trabalho em 3D

Na vista 3D um comando desenha sobre um **plano de trabalho**, e um chip no topo diz qual é: *Plano de trabalho: Térreo · Auto*.

- **Auto**, como o plano de construção automático do Rhino e as faces do SketchUp: sem nenhum plano nomeado, o primeiro ponto de um comando escolhe o plano. Sobre uma face plana do modelo o chip já indica o plano da face (*Parede 1, face sul*); clique, e a linha, o retângulo ou o círculo é desenhado naquela face. No espaço vazio, é o nível do pavimento ativo. O plano escolhido permanece para aquele comando e os seguintes; <kbd>Esc</kbd> sem comando em execução volta para auto. Segure <kbd>Shift</kbd> no primeiro clique para manter o plano usado antes.
- O plano de uma face é criado uma única vez. Escolher a mesma face novamente (pelo plano automático, **Escolher uma face** no chip, **Plano na face** do Studio ou **Esboço na face**) encontra o plano já ali em vez de criar outro.
- **CPLANE** (palavra do Rhino, ou **WP**) nomeia o plano pelas suas palavras-chave: **Face** (clique em uma face plana), **3Point** (a origem, um ponto no eixo x, um ponto no plano), **View** (perpendicular à câmera em 3D; em uma planta, corte ou elevação, o plano da própria vista), **Elevation** (o plano em que uma elevação é desenhada: North, South, East ou West), **Offset** (paralelo ao plano em que se desenha agora, a uma distância), **Mundo** (**Top**: o nível do pavimento; **Front** e **Right**: passando pela origem), **Nomeado** (um plano de referência do projeto, pelo nome ou número na lista), **Previous** e **Auto** (<kbd>Enter</kbd>). Um plano nomeado permanece até você clicar em **×** no chip. **Olhar para o plano** gira a vista perpendicularmente a ele, **Abrir em 2D** o abre como vista. Em uma planta ou corte, CPLANE abre o plano que cria. **UCS** mantém o seu significado nas plantas.
- Studio → **Planos de trabalho** traz **Plano de trabalho (CPLANE)** ao lado das outras formas de criar um plano.

![O plano de trabalho automático: o primeiro ponto na face da parede assumiu o plano dela, e o chip o nomeia](shots/commands-work-plane.webp)

### Limpar planos não utilizados

Antes desta versão, escolher uma face criava um novo plano a cada clique. **Gerenciar → Limpar planos não utilizados** (também em Studio → **Planos de trabalho**) lista os planos de referência nos quais nada está desenhado, hospedado ou travado, e que nenhuma prancha exibe. Marque os que deseja remover e pressione **Remover marcados**: um desfazer os traz de volta. O Lapin nunca faz isso sozinho.

![Limpar planos não utilizados: os planos sem uso, marcados](shots/commands-purge-planes.webp)

## Hospedado ou livre

O que é desenhado em um plano de referência acompanha-o: mova ou gire o plano (pelas Propriedades dele ou pelo gizmo) e as suas linhas e os sólidos do Studio esboçados nele vão junto. Um plano criado sobre a face de um elemento (pelo plano de trabalho automático, **CPLANE Face**, **Escolher uma face** ou **Esboço na face**) fica **hospedado** nessa face: mova ou gire a parede, ou altere a espessura dela, e o plano acompanha a face, com tudo sobre ele, no mesmo passo de desfazer. Se a face desaparecer (a parede for excluída), o plano permanece onde estava e os sólidos nele avisam.

Propriedades mostra isso em uma linha, para uma forma desenhada, um sólido, um plano e um elemento vinculado a um eixo ou plano: **Hospedado em** *Parede de tijolo 285, face sul* (o plano em que está desenhado), com dois botões.

- **Soltar** (o comando **DISSOCIATE**, ou **LetGo**): ele fica exatamente onde está e para de acompanhar. Formas e sólidos vão para um plano livre próprio (não listado entre os planos de referência); um sólido leva o esboço inteiro com ele, inclusive os furos. Um plano solto para de acompanhar a face; um elemento é desvinculado.
- **Hospedar em…** (o comando **REHOST**, ou **HostOn**): clique em uma face plana na vista 3D ou digite o nome ou número de um plano de referência. O que estiver sobre aquele plano (dentro de 1 mm, com inclinação menor que 0,1°) passa a ficar hospedado nele e a acompanhá-lo a partir de então. Mais distante, o Lapin informa a distância e deixa como está; digite **P** (**Project**) primeiro na solicitação e ele é projetado para o plano ao longo da normal.

Cada operação é um passo de desfazer, e as formas e os sólidos mantêm a sua identidade (os seus GlobalIds). Projetos salvos antes desta versão mantêm os planos como estavam: o plano de uma face criado então permanece livre até que você o hospede.

![Hospedado ou livre: o esboço na face da parede, Propriedades mostrando Hospedado em com Soltar e Hospedar em…](shots/commands-hosted.webp)

## Comandos 3D em todo lugar

**EXTRUDE**, **REVOLVE**, **SWEEP** e **LOFT** (e **ExtrudeCrv**, **Revolve**, **Sweep1**, **Loft** do Rhino) pedem as mesmas coisas onde quer que você os execute. O lugar onde você está decide o que eles criam: no modelo um sólido do Studio, no Editor de peças um corpo da peça, com **NEW**, **J** (Unir), **CUT** e **INT** (Interseccionar) como palavras-chave ([O Editor de peças](studio-parts.md#o-editor-de-pecas)). As booleanas fazem o mesmo: sólidos do Studio no modelo, os corpos da peça no Editor de peças. **SWEEP** também percorre arestas de outro elemento clicadas em 3D, acompanhando-o quando ele muda ([Criando um sólido](studio.md#making-a-solid)).

## Salvar como peça e voltar

**SAVEPART** (**Bloco** do Rhino) transforma a seleção, feita no lugar, em uma única peça colocada; **EXPLODEPART** (**ExplodeBlock**) a devolve como sólidos e elementos simples. **EXPLODE** com apenas peças colocadas selecionadas faz o mesmo. Ambos são descritos em [Salvar como peça e Decompor peça](studio-parts.md#salvar-como-peca-e-decompor-peca).
