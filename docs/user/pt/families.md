---
title: Famílias
order: 86
summary: Famílias agora são peças — objetos seus com parâmetros, uma mesa, um armário, um banco — gerenciados em Studio → Peças…, posicionados como qualquer elemento e exportados com a classe IFC que você escolher.
---

## Famílias agora são peças

O que antes era uma **família** agora é uma **peça**. Um projeto salvo com famílias abre-as como peças com os mesmos nomes, valores e ids, e os objetos posicionados a partir delas permanecem onde estavam. Cada canto que era uma fórmula dos parâmetros passa a ser um esboço próprio da peça, com as suas dimensões como restrições, de modo que uma peça é editada no local no **Editor de peças**: selecione um objeto dela e pressione **Tab** (veja a página [Peças](studio-parts.md)). Arquivos **`.lapinfamily`** mais antigos continuam sendo lidos e entram como peças.

Uma peça é um objeto que você define uma vez e posiciona quantas vezes precisar. Ela tem **parâmetros** (uma largura, uma altura, um sim/não para uma prateleira) e **corpos**, cada um um esboço fechado extrudado até uma profundidade, e também pode conter **elementos** como paredes ou mobiliário (veja Peças). Cada objeto posicionado guarda os seus próprios valores e acompanha a peça quando você a altera. Uma peça pertence ao projeto; para usá-la em outros projetos, guarde-a em uma biblioteca (abaixo).

## Studio → Peças…

**Studio → Peças…** abre o [Catálogo de colocação](interface.md#the-place-catalogue) nas peças, para posicionar uma; o botão **Peças…** abre o gerenciador: as peças do projeto, cada uma com o número de objetos que a usam.

![A caixa de diálogo Peças: as peças do projeto e, para a escolhida, o seu nome, classe e botões](shots/parts-dialog.webp)

- **Nova** inicia uma caixa com os parâmetros W, H e D, pronta para editar.
- **Nome**: digite um novo nome e pressione Enter. **Classe IFC** define como o objeto é exportado: Building element proxy (padrão), Furnishing element, Column, Beam, Member, Plate, Slab, Wall, Flow terminal e outras. O restante da definição é mantido.
- **Abrir no Editor de peças** fecha a caixa de diálogo, muda para 3D e abre a peça no Editor de peças, onde os seus esboços, corpos, passos, parâmetros e elementos são editados. Quando a peça ainda não tem objeto algum, ela é editada em um objeto temporário que desaparece quando o editor fecha; nada fica no modelo.
- **Posicionar em planta**, **Exportar…**, **Guardar neste computador** e **Excluir** ficam abaixo; a exclusão é recusada enquanto existirem objetos da peça no projeto.
- **Importar…** lê um arquivo `.lapinpart` ou um arquivo `.lapinfamily` antigo através da pré-visualização de importação.

Os parâmetros, os corpos e as suas fórmulas já não são editados em uma tabela aqui: eles ficam no navegador e em Parâmetros do Editor de peças (veja Peças). Uma célula continua a ser um número ou uma fórmula dos parâmetros, como `W - 0.04`, `H / 2` ou `2 * T`, e a condição **Criado quando** de um corpo continua a desativá-lo (`HasShelf`, ou uma comparação como `W > 1.2`).

## Posicionar objetos

**Studio → Peça** posiciona um objeto: escolha a peça na barra e clique na planta. **R** gira-a um quarto de volta, **M** espelha-a, e os botões da barra fazem o mesmo. Um fantasma do objeto, desenhado em linhas, segue o cursor na planta, girado e espelhado conforme a barra indica e com a largura definida pelos valores na barra. A barra também tem um campo por parâmetro: digite um valor para o próximo objeto ou deixe-o vazio para usar o da própria peça. **Editar…** abre a peça no gerenciador. **Posicionar em planta** no gerenciador inicia a mesma ferramenta.

![O fantasma da mesa no cursor, girado um quarto de volta](shots/part-place-ghost.webp)

![A barra da ferramenta Peça: a peça, a sua rotação, espelhamento e valores](shots/part-place-bar.webp)

Um objeto é movido, girado, espelhado, copiado e excluído como qualquer elemento. Ele fica armazenado no pavimento em que foi posicionado. Os nomes antigos das ferramentas (**Família**, **Famílias…**) continuam funcionando em atalhos, ferramentas rápidas e interfaces salvas.

## Propriedades de um objeto

Selecione um objeto para ver a secção **Peça** nas propriedades. Ela mostra a peça e a sua classe IFC, e **Peças…** abre o gerenciador nela; o botão **Editor de peças** abaixo (ou **Tab**) abre o editor. Abaixo disso, a secção **Parâmetros** lista apenas os parâmetros que a peça **publica**: um parâmetro de instância é um campo para este objeto (um campo vazio usa o valor da peça; digite um valor para dar a este objeto o seu próprio, limpe-o para voltar ao da peça), um parâmetro de tipo é somente leitura e um derivado mostra a sua fórmula. Com vários objetos de uma peça selecionados, um valor é definido em todos eles. Uma peça com tamanhos tem um seletor **Tamanho** ali e na barra ao posicionar. Veja [Peças](studio-parts.md) para configurar os parâmetros. Abaixo disso, **Rotação**, **Altura acima do pavimento** e **Espelhado** são campos próprios do objeto.

![As propriedades de um objeto: a sua própria largura, a prateleira desativada, os valores da peça em cinza](shots/part-properties.webp)

![Os objetos de mesa em 3D, dispostos na casa](shots/part-3d.webp)

Uma peça não pode ser excluída enquanto existirem objetos dela no projeto: exclua os objetos primeiro.

## Criar peça a partir de esboço

Desenhe contornos fechados em uma planta, um corte ou uma elevação com as ferramentas de Desenho (polilinhas fechadas, retângulos e círculos), selecione-os e escolha **Criar peça a partir de esboço…**, no grupo **Peça** da guia Desenho ou com o botão direito. A caixa de diálogo pede o **nome**, a **profundidade** e a **classe IFC**. Os contornos de uma planta ficam deitados e os de um corte ou elevação ficam em pé. Com **Largura, altura e profundidade como parâmetros** ativado, a peça recebe os parâmetros `W`, `H` e `D`, e os cantos direito e superior do contorno acompanham `W` e `H`, para que ela estique. O desenho 2D permanece onde estava. A nova peça fica selecionada no gerenciador; **Abrir no Editor de peças** abre o seu esboço, desenhado a partir do seu contorno e já restringido.

![Criar peça a partir de esboço: o seu nome, profundidade e classe IFC](shots/part-from-sketch.webp)

![A nova peça no seu modo de edição: o seu esboço é próprio da peça](shots/part-from-sketch-tree.webp)

## Arquivos e bibliotecas

Uma peça é exportada como um arquivo **`.lapinpart`** (**Exportar…**) e lida de volta com **Importar…**; um arquivo `.lapinfamily` feito por uma versão mais antiga também é lido. **Guardar neste computador** guarda uma cópia que a **Biblioteca** oferece em todos os projetos (**Salvar na biblioteca** no Editor de peças faz o mesmo). No aplicativo de desktop, **Pastas da empresa** na caixa de diálogo lista as peças nas pastas da sua empresa; um clique adiciona uma ao projeto, e **Salvar na pasta da empresa…** grava a peça escolhida em uma pasta com permissão de gravação. Veja *Pastas da empresa nas caixas de diálogo da biblioteca* na página Interface.
