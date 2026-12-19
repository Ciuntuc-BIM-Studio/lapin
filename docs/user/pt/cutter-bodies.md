---
title: Corpos de corte
order: 88
summary: Um corpo de corte é um volume negativo que fura, rasga ou entalha as outras peças do seu conjunto, assim como uma porta recorta a sua parede. Uma prateleira regulável inserida em um armário fura os próprios furos de pino, e eles acompanham as dimensões do armário.
---

## O que é um corpo de corte

Um **corpo de corte** (cutter) é um corpo que remove material. Ele corta as outras peças do **seu conjunto**, que é o grupo em que está (a instância de um componente também é um grupo). Ele corta apenas as peças que alcança e nunca nada fora do seu grupo. Uma porta recorta o vão na sua parede do mesmo jeito.

- Uma peça pode ter **corpos de corte**: furos para pinos de prateleira, um rebaixo para painel traseiro, um entalhe, um furo para caneco de dobradiça.
- Um sólido do Studio inteiro ou uma peça colocada pode virar um corpo de corte, pelas suas Propriedades.
- O corte é recalculado sempre que algo muda. Mova o armário, altere a altura ou a espessura dos painéis, ou exclua o corpo de corte, e os painéis acompanham. Os painéis mantêm a sua identidade (os seus GlobalIds).
- Um corpo de corte é desenhado como um **fantasma**: as suas arestas em laranja, sem faces, visíveis através dos painéis que ele corta em qualquer qualidade de exibição. **Vista → Corpos de corte** oculta os fantasmas em 3D e os mostra novamente; ocultos, eles continuam cortando e nada é excluído. Ele não entra em quantitativos, interferências nem no peso do modelo, e não é exportado como um elemento.

## As peças de marcenaria do Lapin

A Biblioteca tem três peças e um kit, prontos para usar. As dimensões são indicativas (o sistema 32 mm: furos de 5 mm de diâmetro e 12 mm de profundidade, a 37 mm das bordas frontal e traseira, espaçados de 32 mm). Altere-as para as suas.

| Peça | O que é |
|---|---|
| **Caixa de armário** | Duas laterais, uma base e um tampo entre elas, e um fundo encaixado entre as laterais. Largura, profundidade, altura, espessura dos painéis e espessura do fundo são parâmetros. |
| **Furos para pinos de prateleira** | Um corpo de corte: duas fileiras de furos subindo por cada lateral da caixa em que é inserido, da altura do primeiro furo até o último furo sob o tampo, a cada espaçamento de furo. |
| **Prateleira regulável** | Uma prateleira apoiada em quatro pinos entre as laterais, com os seus furos de pino: as fileiras completas de 32 mm, ou apenas os seus próprios quatro furos. |
| **Armário com prateleira regulável** | Um kit: a caixa, colocada com uma prateleira regulável já inserida. |

Os furos para pinos de prateleira e a prateleira regulável **acompanham a caixa**: a largura, a profundidade, a altura e a espessura do painel são as da caixa, portanto os furos estão sempre nas laterais, seja qual for o tamanho do armário.

## Um armário com prateleira regulável, passo a passo

1. Abra a guia **Biblioteca** do navegador do projeto, escolha **Das bibliotecas** e digite `shelf` na caixa de busca (ou escolha a fonte **Lapin**).

   ![As peças de armário do Lapin na Biblioteca](shots/cutter-library.webp)

2. Pressione o botão de alfinete (**Colocar**) em **Armário com prateleira regulável**. O Lapin adiciona a caixa e a prateleira ao projeto e coloca a caixa na sua mão. **R** gira um quarto de volta e **M** espelha.
3. Clique na planta (ou no chão em 3D) onde vai o canto frontal esquerdo do armário. A caixa é colocada com a sua prateleira inserida, em um único passo. Pressione **Ctrl+Z** uma vez para retirar os dois.
4. Veja em 3D. Os furos dos pinos sobem pela face interna de ambas as laterais, e a prateleira apoia-se no furo mais próximo da sua altura. Os furos são perfurados apenas nas laterais, nunca na base, no tampo ou no fundo.

   ![O armário com a sua prateleira regulável: os furos dos pinos perfurados nas duas laterais](shots/cutter-cabinet.webp)

   De perto, cada furo é recortado na lateral, com o fantasma laranja do corpo de corte ao redor dele:

   ![Os furos na lateral direita, de perto](shots/cutter-holes.webp)

   ![Os furos na lateral esquerda, de perto](shots/cutter-holes-left.webp)

5. Selecione a caixa e altere a **Altura** (H) ou a **Espessura do painel** (T) em Propriedades. As fileiras de furos crescem ou encolhem com a altura e se movem com as faces internas das laterais. A prateleira fica mais estreita conforme as laterais ficam mais espessas.

   ![O mesmo armário mais alto, com painéis mais espessos: os furos acompanharam](shots/cutter-cabinet-taller.webp)

6. Selecione a prateleira (dê um clique duplo no armário para abrir o grupo dele e clique na prateleira). As Propriedades dela têm **Altura da prateleira**. Com fileiras completas, a prateleira salta para o furo mais próximo, de 32 mm em 32 mm. Desative **Fileiras completas (sistema 32 mm)** para furar apenas os quatro furos sob a prateleira.

   ![As Propriedades da prateleira: a seção Corpo de corte, o que ela corta e o que acompanha](shots/cutter-properties.webp)

## Inserir uma prateleira ou furos de pino em um armário

Uma peça de inserção é uma peça com um corpo de corte ou uma peça que acompanha uma caixa. Ela entra em um armário como uma porta entra em uma parede:

1. Na Biblioteca, pressione **Colocar** em **Prateleira regulável** (ou **Furos para pinos de prateleira**).
2. Clique **dentro** do contorno do armário na planta. A prateleira assume o lugar, o giro e as dimensões do armário, entra no grupo dele e perfura os seus furos. Um clique fora de qualquer armário a coloca sozinha, e o Lapin avisa.

Adicione quantas prateleiras quiser: cada uma perfura os próprios furos. Para mover uma prateleira já colocada para outro armário, use **Inserir em** nas suas Propriedades.

## A seção Corpo de corte em Propriedades

Todo sólido do Studio e toda peça colocada têm uma seção **Corpo de corte**:

- **Tornar um corpo de corte** / **Corta o seu conjunto**: o objeto inteiro passa a ser um corpo de corte, ou deixa de ser. Uma peça cujos corpos são de corte diz *Os corpos de corte desta peça cortam o seu conjunto*.
- **Conjunto**: o grupo em que ela corta e quantas peças o grupo tem.
- **Corta**: o que ela corta agora. **Cortado por**: em uma peça cortada, os seus corpos de corte, cada um com um botão para selecioná-lo.
- **Somente**: as peças do conjunto que ele pode cortar. Sem nada marcado, corta tudo o que alcançar.
- **Corpos chamados**: uma palavra que os corpos cortados precisam ter no nome, no nome da peça, no nome do material ou na classe. Os furos de pino do Lapin cortam apenas os corpos chamados *side*.
- **Acompanha**: os valores que uma peça de inserção recebe da sua caixa.
- **Inserir em**: as caixas em que esta peça de inserção pode entrar.

## Seus próprios corpos de corte

No **Editor de peças**, qualquer corpo pode ser um corpo de corte. Escolha **Operação: Corpo de corte (corta o conjunto)** ao fazer extrusão, revolução, varredura ou loft. O navegador o marca como *Cutter*, e o volume próprio da peça não o contabiliza. Os passos funcionam nele como em qualquer corpo. Os furos de pino do Lapin são um único círculo extrudado como corpo de corte e depois repetido em matriz para cima na lateral, para o outro lado e para a fileira de trás.

Para fazer uma peça de inserção acompanhar a sua caixa, abra o menu **⋯** de um parâmetro e ative **Acompanha o conjunto**. Dê ao parâmetro a mesma chave do parâmetro da caixa (W, D, H, T). Quando a peça colocada está em um grupo, ela pega esse valor da primeira peça colocada do grupo que não acompanha nada. Um valor que você digitar na peça colocada continua prevalecendo.

Sólidos comuns do Studio também funcionam. Desenhe um cilindro, agrupe-o com os painéis que ele deve furar e marque **Tornar um corpo de corte**.

## No IFC

Cada peça que um corpo de corte recorta é gravada inteira. Cada corte vira um **IfcOpeningElement** que abre o vão na peça (IfcRelVoidsElement), assim como uma parede é vazada pela abertura da porta. O seu GlobalId é o mesmo em todas as exportações. O corpo de corte em si não é gravado. Uma prateleira com furos de pino é gravada apenas como a sua prancha.

## Limites

- Apenas sólidos do Studio e peças colocadas são cortados: paredes, lajes e a marcenaria de Interiores não são.
- Grupos não se aninham, portanto uma peça de inserção entra no grupo da caixa em vez de manter um grupo próprio.
- Mover a caixa sozinha, dentro do seu grupo, deixa as prateleiras onde estavam. Mova o grupo inteiro.
- O fantasma de uma peça que tem um corpo próprio (os furos da prateleira) ainda não pode ser ocultado isoladamente: Vista → Corpos de corte oculta os fantasmas de todos os corpos de corte de uma vez.
