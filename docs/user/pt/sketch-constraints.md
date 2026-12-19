---
title: Restrições de esboço
order: 88
summary: Mantenha as formas de um esboço presas umas às outras com restrições (horizontal, tangente, igual, fixa…) e cotas, veja o quanto ele ainda está livre e deixe que uma cota alterada mova o sólido construído a partir dele.
---

## O que são restrições

Um esboço é o conjunto de formas desenhadas em uma vista: uma planta, um corte, uma elevação ou um plano de referência. Uma **restrição** é uma regra sobre essas formas que continua verdadeira enquanto você edita: *este lado é horizontal*, *estes dois são iguais*, *este ponto fica sobre aquele círculo*. Uma **cota** é uma restrição com um número: *este lado tem 4 m*. O esboço é resolvido pelo motor toda vez que algo muda, então o que as regras prendem junto se move junto, e um sólido, uma varredura ou uma peça construída a partir do esboço acompanha.

As restrições pertencem ao esboço e são salvas com o projeto. Elas não são gravadas no IFC; as formas, como resolvidas, são.

## As ferramentas de Restrições

**Studio → Restrições**, e o mesmo grupo na guia **Desenho**, tem uma ferramenta para cada tipo, em duas listas: **Geométricas** ▾ e **Dimensões** ▾; as suas letras (CNC, CNH…) as iniciam como antes. Cada uma pede o que precisa na vista: clique em um ponto, uma aresta, um círculo ou um arco. A parte sob o cursor se ilumina e é nomeada (*vértice*, *início*, *fim*, *centro*, *aresta*, *curva*), e faz snap como ao desenhar. Quando as escolhas se completam, a restrição é criada e a ferramenta continua ativa para a próxima; **Esc** a encerra.

![Uma ferramenta ilumina a aresta sob o cursor e a nomeia](shots/sketch-constraints-pick.webp)

![O grupo Restrições da guia Studio](shots/sketch-constraints-ribbon.webp)

| Ferramenta | Você escolhe | Resultado |
|---|---|---|
| Coincidente | dois pontos | um só ponto |
| Ponto no objeto | um ponto, depois uma linha, círculo ou arco | o ponto permanece sobre ele |
| Horizontal, Vertical | uma linha ou dois pontos | nivelado, no prumo |
| Paralela, Perpendicular | duas linhas | |
| Tangente | uma linha e um arco, dois arcos ou duas extremidades (um lado em arco de uma polilinha conta como arco aqui e para Igual, Ponto no objeto, Raio e Diâmetro) | tocando-se, sem cruzar |
| Igual | duas linhas, ou dois círculos ou arcos | o mesmo comprimento ou raio |
| Simétrica | dois pontos, depois uma linha ou um ponto | espelhados em relação a ele |
| Ponto médio | um ponto, depois uma linha | no meio dela |
| Fixa | um ponto, uma linha, um círculo ou uma polilinha inteira | mantido onde está |

Se a segunda escolha puder ser interpretada de mais de uma forma (duas formas se encontram em um canto), o clique significa a parte da primeira forma que serve; clique novamente na outra para pegá-la. Uma escolha que não pode formar a restrição é recusada na linha de comando informando o que ela exige.

Digitar um comando também funciona: `CNHORIZONTAL`, `CNFIX`, `CDIM`… aparecem na dica de cada ferramenta.

O grupo também tem **Tornar condutora**, **Tornar conduzida**, **EQ** e **Registrar restrições** (abaixo). Elas funcionam da mesma maneira nos desenhos de uma planta, corte, elevação ou plano de referência, em um esboço sobre uma face em 3D e no esboço de uma peça:

| Onde | Restrições | Cotas condutoras | Fórmulas | EQ | Fixa |
|---|---|---|---|---|---|
| Desenhos de uma planta, corte, elevação ou plano de referência | mantidas | sim | números | mantida (Igual na cadeia) | sim |
| Um esboço sobre uma face em 3D | mantidas | sim | números | mantida | sim |
| O esboço de uma peça | mantidas na peça | sim | os parâmetros da peça (`=W/2`) | mantida | sim |
| Pranchetas de contorno, escada e perfil de parede | ajudam ao desenhar, descartadas em Concluir | sim | não | sim | sim |

![O grupo Restrições na guia Desenho](shots/sketch-constraints-draft-ribbon.webp)

## Uma cota de Desenho que conduz

Uma cota desenhada com as ferramentas de Desenho (`DIMLINEAR`, `DIMALIGNED`) cujas duas extremidades se prendem a pontos desenhados (extremidades de uma linha, cantos de uma polilinha) pode ser transformada em uma cota do esboço: selecione-a e pressione **Tornar condutora** (também no menu do botão direito, ou digite `DRIVING` e escolha-a). Ela se torna a cota condutora do esboço com o valor que mede, desenhada onde estava (as horizontais e verticais continuam horizontais e verticais); dê um clique duplo no seu valor para alterá-lo, e a forma acompanha. Uma cota em uma parede ou em outro elemento continua sendo do elemento.

Selecione uma cota do esboço e pressione **Tornar conduzida** (ou **D**, ou o selo **D** ao lado dela): uma que veio de uma cota de Desenho volta a ser aquela cota, medindo o mesmo objeto de antes; qualquer outra vira uma referência, mostrada entre parênteses. **D** em uma conduzida a torna condutora novamente no valor que mede. Cada ação é um passo de desfazer.

![Uma cota de Desenho tornada condutora, definida como 3 m](shots/sketch-constraints-driving.webp)

## EQ em um esboço

**EQ** em uma cadeia de cotas de Desenho em que cada ponto se prende a pontos desenhados (no menu de contexto **EQ: espaçar igualmente**, o botão **EQ** ou `EQ` com a cadeia selecionada) espaça os seus pontos igualmente, mantendo as extremidades, e os conserva assim: o esboço recebe uma restrição Igual a cada três pontos em sequência, medidos ao longo da cadeia, e qualquer edição posterior mantém o espaçamento. **EQ: mostrar os valores** as retira. Em uma cadeia presa a paredes ou outros elementos, EQ os espaça uma vez, como antes. Sem cadeia selecionada, **EQ** é a ferramenta Igual: duas linhas, ou dois círculos ou arcos, mantidos com o mesmo comprimento ou raio.

## Cotas

**Cota** é a ferramenta inteligente: o que você escolhe diz o que ela mede. Dois pontos, ou um ponto e uma linha: a distância. Uma linha: o seu comprimento (pressione **Enter**), ou uma segunda linha para o ângulo entre elas. Um círculo ou um arco: o seu raio. Em seguida, digite o valor:

- um número, com a sua unidade se quiser (`4 m`, `250 mm`, `45°`);
- `=formula`, nos parâmetros da peça cuja receita usa o esboço (`=W / 2`);
- `Name = value` (`Slot = 400`), no esboço de uma peça no Editor de peças: a peça ganha um parâmetro com esse nome e esse valor, e a cota fica vinculada a ele, em um único passo de desfazer. Se a peça já tiver um parâmetro com esse nome, ele assume o valor;
- **Enter** para manter a medida que a forma tem agora;
- `Driven`, para uma **referência**: ela mede e não conduz.

Palavras-chave após uma escolha mudam o tipo: `X` e `Y` para a distância horizontal ou vertical, `D` para o diâmetro. **Distância horizontal**, **Distância vertical**, **Raio**, **Diâmetro** e **Ângulo** são a mesma ferramenta para um tipo cada.

Uma cota é desenhada como uma cota de desenho técnico, com o seu valor. Uma **conduzida** aparece entre parênteses e tracejada. A cota de uma fórmula mostra o seu valor, e a sua fórmula ao passar o ponteiro sobre ela. Ângulos têm sinal, no sentido anti-horário, em graus.

## Glifos, seleção e edição

Cada outra restrição tem um pequeno glifo perto do que ela prende: **H**, **V**, **∥**, **⊥**, um cadeado para fixa e desenhos para coincidente, ponto no objeto, tangente e simétrica. Glifos próximos uns dos outros se espalham para que nenhum esconda o outro.

- Clique em um glifo ou em uma cota para selecioná-lo (Shift adiciona); **Delete** remove a seleção, em um único passo de desfazer.
- **Clique duplo** em uma cota para editar o seu valor no local, no campo que se abre: um número ou `=formula`. Uma cota conduzida torna-se condutora quando você lhe dá um valor, a menos que isso sobrecarregue as restrições do esboço.
- **Arraste** uma cota pelo seu valor ou pela sua linha para posicioná-la: ela acompanha o cursor e fica onde você soltar, em um único passo de desfazer. Uma cota que você não posicionou fica fora das suas formas, do lado oposto a elas. Uma cota posicionada mantém o seu lugar em relação ao que mede e se move, gira e espelha com as suas formas.
- Uma cota que você posicionou pode voltar: selecione-a e pressione **A**, ou clique no pequeno botão **A** ao lado do seu valor (*Posição automática*); ela volta a ficar fora das suas formas, em um único passo de desfazer.
- O olho no selo abaixo oculta as restrições nesta vista e as mostra de novo. Isso é lembrado para a vista.

![Uma cota editada no local](shots/sketch-constraints-edit.webp)

## O quanto o esboço está livre

Um selo na parte inferior da vista diz o que o solucionador encontrou, enquanto a vista tiver restrições ou uma ferramenta de restrição estiver ativa:

- **N graus de liberdade**: o esboço ainda pode se mover ou mudar de N maneiras. As suas formas que ainda podem se mover ficam azuis, e os seus pontos livres têm um ponto azul.
- **Totalmente restringido**: nada se move. As formas são desenhadas em tinta.
- **Restrições conflitantes**: duas regras não podem valer ao mesmo tempo. As formas e os glifos envolvidos ficam vermelhos, e a última restrição que você tentou foi recusada com uma mensagem nomeando-os.
- **Restrições redundantes**: uma regra que outra já torna verdadeira; o seu glifo fica âmbar. Ela não faz mal e pode ser excluída.

![O esboço após Horizontal e Vertical: restam quatro graus de liberdade, e as suas formas livres estão azuis](shots/sketch-constraints-free.webp)

![O selo](shots/sketch-constraints-chip.webp)

![Totalmente restringido: os glifos, as duas cotas e o selo](shots/sketch-constraints-fixed.webp)

No navegador do Editor de peças (**Studio → Partes → Editor de peças**), cada esboço mostra o seu número de restrições e as mesmas palavras.

## Uma cota conduz o sólido

Altere uma cota e o esboço acompanha, e tudo o que foi construído a partir dele também: aqui a largura passa de 4 m para 6 m, e o bloco extrudado vai junto.

![O mesmo esboço, com 6 m de largura](shots/sketch-constraints-wide.webp)

![O sólido construído a partir dele](shots/sketch-constraints-3d.webp)

## Arrastando

Arraste um ponto de uma forma restringida pela sua alça: o restante do esboço acompanha as regras enquanto você move, mostrado durante o arraste, e o resultado é um único passo de desfazer ao soltar. Se as regras não permitirem que esse ponto vá para lá (um ponto fixo, uma cota que seria quebrada), o arraste aparece em vermelho com o motivo e é recusado. Outras edições (mover, aparar, estender, deslocar, concordância) são resolvidas da mesma maneira. Uma regra que não consegue acompanhar uma edição (a sua forma foi cortada) é removida com um aviso dizendo qual e por quê; ela nunca é mantida errada.

**Arrastar livre**: segure **Alt** enquanto arrasta um ponto e o arraste é feito mesmo onde as regras o recusariam. As regras no caminho são descartadas (a pré-visualização as nomeia: *Arrastar livre descarta: distância, fixa*), e um aviso diz quais; as outras continuam valendo, de modo que o restante do esboço mantém a sua forma. Um único **Desfazer** traz de volta o ponto e as regras.

## Restrições ao desenhar

Em um esboço (uma vista cujas formas constroem um sólido do Studio, uma vista que já tem restrições, o esboço de uma peça ou quando você desenha com uma função como *perfil*), o que a inferência encontra enquanto você clica é guardado como restrições, ativado por padrão. No desenho comum (uma planta, um corte ou uma elevação que ainda não é um esboço), isso fica desativado por padrão, para que um desenho CAD não se encha de restrições: ligue **Registrar restrições** (no grupo Restrições, ou a chave **CNSTR** da linha de comando) para guardá-las ali também. A chave é lida para a vista em que você desenha: a de um esboço e a do desenho comum são separadas. O que é guardado:

- um snap de **extremidade** ou **centro** torna o ponto coincidente com ele; um snap de **ponto médio** o torna o ponto médio daquela aresta; **na aresta**, **quadrante** e **interseção** colocam o ponto sobre o objeto; **perpendicular** coloca-o sobre a aresta e torna o lado perpendicular a ela;
- um lado desenhado ao longo da linha **orto** ou **polar** fica horizontal ou vertical;
- uma linha desenhada perto de outra linha desenhada, em uma direção a poucos graus dela, trava-se a ela e mostra uma dica **Paralela**: os dois lados tornam-se paralelos. Uma linha iniciada em um arco ou círculo e desenhada ao longo da sua tangente, ou terminando onde apenas tocaria um, mostra uma dica **Tangente** e torna-se tangente a ele (ponta a ponta quando começa em uma extremidade do arco). Nenhuma delas é oferecida com o modo orto ligado;
- um comprimento ou ângulo que você digita vira uma cota condutora; um raio digitado vira um raio; um retângulo digitado como `@width,height` mantém ambas as medidas como distâncias condutoras;
- **Arco → Tangente** (ou Enter no primeiro pedido) continua a partir da extremidade da última linha ou arco que você desenhou: apenas o ponto final é escolhido, a tangente ao longo da qual ele sai é exibida, e a junção torna-se coincidente e tangente ponta a ponta;
- uma regra que o solucionador recusa enquanto você desenha fica de fora do desenho, não o desenho em si, e um aviso diz qual e por quê (*2 restrições deixadas de fora: horizontal — …*);
- um retângulo é feito de dois lados horizontais e dois verticais, e uma linha iniciada onde a última terminou é unida a ela.

Segure **Ctrl** (⌘ no Mac) ao clicar para colocar aquele ponto sem restrições. A chave **CNSTR** na linha de comando (Registrar restrições) desativa e ativa isso para o lugar em que você desenha. A forma e as suas restrições são um único passo: um único **Desfazer** remove ambos. Uma restrição que entraria em conflito com o esboço é deixada de fora; a forma é desenhada mesmo assim.

![Uma linha desenhada a partir do canto ao longo da linha orto](shots/sketch-constraints-drawing.webp)

## Para onde ir em seguida

A página Partes explica como um esboço se torna uma peça com parâmetros, usados pelas fórmulas nas cotas.
