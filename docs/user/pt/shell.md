---
title: Envoltória
order: 46.5
summary: Modele o corpo de um edifício uma única vez, por pavimentos, a partir de uma peça paramétrica, em três etapas (Forma, Ambientes, Visual); divida-o em ambientes com linhas que mantêm as suas referências, nomeie-os com um clique, escolha as paredes entre eles e veja-o construído ao vivo em paredes, lajes e ambientes com os mesmos IDs de sempre.
---

A **envoltória** (*Anvelopă*) é o corpo do edifício antes dos seus ambientes: um contorno por pavimento, cortado a partir de uma peça paramétrica na altura do plano de corte em planta de cada pavimento. Ela é mantida apenas no projeto, nunca gravada no IFC; as paredes, as lajes e os ambientes que ela constrói são elementos comuns e são exportados como de costume.

O modo de edição tem três etapas: **Forma** (o corpo por pavimentos), **Ambientes** (dividir, nomear e unir ambientes, e as paredes entre eles) e **Visual** (estilo e cobertura), com as verificações sempre exibidas abaixo delas; a casa é construída ao vivo enquanto você edita.

## Iniciar uma envoltória

**Arquitetura → Ambiente → Envoltória do edifício** (<kbd>AV</kbd>). Na primeira vez, o Lapin cria uma envoltória sobre a malha do projeto (do primeiro ao último eixo em cada direção; 12 × 9 m quando não há malha) e a abre no **modo de edição**.

O corpo é uma peça paramétrica com uma *Largura* e uma *Profundidade*, do térreo até o topo do pavimento mais alto. A sua altura é dada pelo projeto: adicione um pavimento, ou torne um mais alto ou mais baixo, e a envoltória acompanha. Nada é copiado.

## Modo de edição

O modo de edição funciona como o do Blender: você edita o modelo abstrato (o esquema), e a casa o acompanha.

- A planta fica esmaecida, e o contorno da envoltória no pavimento escolhido é desenhado sobre ela, com o pavimento abaixo como um fantasma tracejado. Uma guia própria, **Envoltória**, aparece na faixa de opções: as três etapas, *Redefinir como abaixo*, *Modelo construído*, **Concluir** e **Cancelar**.
- **Três etapas:** **Forma** (o corpo por pavimentos), **Ambientes** (dividir os pavimentos em ambientes, nomeá-los, escolher as paredes entre eles) e **Visual** (o estilo e a cobertura). Abaixo delas, sempre visíveis, as **verificações**.
- **A casa acompanha ao vivo.** Um instante após cada alteração, a casa é reconstruída a partir do esquema, com os mesmos IDs. **O que a envoltória construiu fica oculto** enquanto você edita; **Modelo construído → Esmaecer construído** mostra o modelo esmaecido atrás do esquema, acompanhando cada alteração.
- **Concluir** (na faixa de opções ou na barra sobre a planta, ou <kbd>Tab</kbd>, <kbd>Esc</kbd>) sai do modo de edição e mantém tudo o que você alterou como **um único passo de desfazer**. **Cancelar** devolve a casa como estava, com os mesmos IDs. Dentro do modo de edição, <kbd>Ctrl</kbd>+<kbd>Z</kbd> e <kbd>Ctrl</kbd>+<kbd>Y</kbd> avançam e recuam pelas suas alterações.

## Forma

**Mover um lado:** arraste um lado do contorno. Ele faz snap nos eixos da malha ou, caso contrário, a cada 10 cm. Ou clique no lado e digite quanto movê-lo (positivo é para fora). O movimento se aplica apenas àquele pavimento; segure <kbd>Shift</kbd> enquanto arrasta, ou pressione *E acima*, para aplicá-lo também a todos os pavimentos acima.

**Mover parte de um lado:** clique com <kbd>Alt</kbd> em um lado onde ele deve dividir (em um eixo ou a cada 10 cm), divida-o mais uma vez e arraste a parte entre os dois pontos: apenas essa parte se move, criando um degrau no contorno. *Lado inteiro* volta para o lado completo.

![O lado sul dividido duas vezes e a sua parte do meio empurrada 1,50 m para dentro: um degrau no térreo](shots/shell-step.webp)

**Como abaixo:** um pavimento sem alterações próprias assume as do pavimento abaixo (um ícone de vínculo na sua guia). *Redefinir como abaixo* devolve ao pavimento o seu vínculo. Onde um pavimento recua, a cobertura deixada abaixo é mostrada em verde como um **terraço**; onde ele avança além do pavimento abaixo, em vermelho como um **balanço**.

**Adicionar pavimento acima** (no painel e no grupo *Pavimento* da guia Envoltória) cria um novo pavimento sobre o mais alto da envoltória, com a mesma altura dele, e copia a planta desse pavimento para ele: o seu contorno como o de baixo (ainda vinculado: um lado movido abaixo com *E acima* também o move), as suas linhas com as suas referências (a um eixo, um deslocamento, um cadeado), os seus ambientes como ambientes próprios nas mesmas áreas (a mesma função, nome e meta; os seus IDs terminam em `_2`, `_3`…, a posição do pavimento), as paredes escolhidas entre eles e a **escada**, que continua subindo: a casa é construída com uma escada vinda do pavimento abaixo, chegando ao hall copiado. Nomeie os novos ambientes como quiser; uma linha movida em um pavimento se move apenas nele. Pés-direitos duplos e requisitos não são copiados. O pavimento é nomeado a partir do pavimento abaixo: *First floor* sobre *Ground floor*, *Second floor* sobre *First floor*, *Etaj 1* sobre *Parter*, *Etaj 3* sobre *Etaj 2*, *Level 4* sobre *Level 3*; um nome sem esse padrão recebe o nome *New level above* no navegador de projeto (*Level N*). A etapa Ambientes lista os ambientes do pavimento exibido e aqueles ainda não pintados, para que cada nome apareça uma vez. **Cancelar** o remove com o restante; **Concluir** o mantém no mesmo passo de desfazer. *Remover pavimento superior* remove o que foi adicionado nesta sessão.

![Adicionar pavimento acima: o térreo copiado para um novo pavimento, o seu hall, ambientes e a escada continuando para cima](shots/shell-add-storey.webp)

**Distâncias exatas:** um lado selecionado mostra as suas **cotas temporárias** até o eixo ou linha mais próximo de cada lado. Clique em um valor e digite a distância: o lado se move exatamente para lá.

**Parâmetros:** digite uma nova *Largura* ou *Profundidade*; as suas alterações acompanham. **Editar corpo…** abre o corpo no **Editor de peças** do Studio (o seu esboço, restrições, etapas e parâmetros). Um corpo mantido dentro da envoltória primeiro se torna uma peça do projeto (*Shell 1 body*), em um único passo de desfazer; *Concluir peça* traz você de volta à envoltória, relida a partir da peça.

![O corpo da envoltória no Editor de peças: o seu esboço totalmente restringido e os seus parâmetros](shots/shell-body-part.webp)

**Em 3D**, o corpo é desenhado por pavimentos, translúcido, com as linhas dos ambientes como planos verticais e o pavimento que você está editando mais brilhante. Em *Forma*, você também vê o **corpo em si antes de ser cortado**, em cinza-azulado, com a fatia de cada pavimento em vermelho no seu plano de corte em planta, onde o contorno é lido; um topo inclinado é desenhado por inteiro.

![A etapa Forma em 3D: um corpo de duas águas inteiro, com as fatias dos pavimentos dentro dele nos seus planos de corte](shots/shell-source-3d.webp)

Arraste uma face de fachada em 3D: ela se move ao longo da sua normal apenas na faixa do seu pavimento, com snap como em planta (<kbd>Shift</kbd> ao soltar: este pavimento e todos os acima). Clique com <kbd>Alt</kbd> em uma face para dividi-la como em planta e arraste apenas uma parte.

![A face norte do térreo dividida duas vezes em 3D e a sua parte do meio puxada para fora sozinha](shots/shell-hand-3d.webp)

![A face sul do pavimento superior puxada 1,50 m para fora em 3D: o pavimento destacado, com o seu balanço indicado no painel](shots/shell-3d.webp)

## Ambientes

O pavimento é exibido como **ambientes**: áreas coloridas com o seu nome, a sua área neste pavimento e a sua meta com ✓ ou ✗. Uma área ainda não atribuída a um ambiente fica hachurada em vermelho e diz *sem nome*.

- **Dividir um ambiente:** desenhe uma linha atravessando-o. Perto de um eixo, a linha assume o eixo; nos demais lugares fica livre, no módulo de 10 cm. Uma extremidade que para em outra linha forma um **T**, de modo que uma linha desenhada de parede a parede divide apenas aquele ambiente. Um traço com mais de 15° em relação a ambos os eixos desenha uma linha **diagonal**; uma fachada inclinada gera áreas poligonais, que funcionam como as demais.
- **Nomear uma área:** clique nela. Uma pequena caixa se abre ali: a sua **função** (ou *Escada*, *Espaço externo*), um **nome** e uma **área-alvo**; *Nomear* cria o ambiente. Em uma área nomeada, a mesma caixa altera o seu ambiente, *Remover nome* a libera, e a lista abaixo dela atribui a área a outro ambiente. Em um pavimento superior, *Pé-direito duplo (vazio)* abre a área para o ambiente abaixo (um vazio no piso, com um guarda-corpo em volta).
- **Unir áreas:** arraste de dentro de uma área para outra: elas passam a ser um único ambiente, sem parede entre elas (duas áreas formam um L). Duas áreas sem nome unidas abrem a caixa de nomeação para ambas. Enquanto você arrasta, o Lapin mostra o que vai acontecer: ambas as áreas se iluminam com **Unir áreas** quando o arraste começou dentro de uma área e já está bem dentro de outra (mesmo perto de uma linha), e uma linha é desenhada quando começou em uma linha ou fora do contorno. Enquanto você arrasta, o Lapin mostra o que vai acontecer: ambas as áreas se iluminam com **Unir áreas** quando o arraste começou dentro de uma área e já está bem dentro de outra (mesmo perto de uma linha), e uma linha quando começou em uma linha ou fora do contorno.
- **Mover uma linha:** clique nela para selecioná-la e depois arraste-a: ela faz snap nos eixos ou, caso contrário, a cada 10 cm (sobre um eixo, ela mantém o eixo e altera o seu deslocamento). <kbd>Alt</kbd> durante o arraste a desvincula; solta sobre um eixo, ela se vincula a ele. *Excluir linha* (no painel ou no menu do limite) a remove.
- **Distâncias exatas:** uma linha selecionada mostra as suas **cotas temporárias**, como no Revit: até o eixo, linha ou fachada mais próximo de cada lado, escolhidos para você. Clique em um valor e digite-o: a linha se move exatamente para lá, sem arredondamento. O **cadeado** em uma cota mantém essa distância em definitivo: a linha passa a acompanhar aquele eixo, linha ou fachada (*1,50 da linha do hall*, *0,90 da face norte*), então movê-lo move a linha também. Uma linha mantida a partir de uma fachada acompanha a própria fachada de cada pavimento, mesmo onde um pavimento superior recua. Clique em um cadeado fechado para liberar a linha onde ela está. Um laço (duas linhas seguindo uma à outra) é recusado e nomeado. Exclua uma linha que outras seguem e elas ficam onde estão, medidas a partir do que ela seguia.

![A linha do banheiro digitada a 1,37 da linha do hall, com o seu cadeado fechado: ela acompanha a linha do hall a partir de agora](shots/shell-dims.webp)

![Uma linha desenhada de uma linha até a fachada: ela para ali, formando um T](shots/shell-split.webp)

![A caixa de nome sobre uma área: a sua função, nome e área-alvo, e os ambientes aos quais ela pode ser atribuída](shots/shell-name-box.webp)

![Ambientes nomeados e unidos: a sala de estar em duas áreas, cada ambiente com a sua área e meta, uma área ainda não nomeada hachurada, os requisitos verificados](shots/shell-rooms.webp)

**As paredes entre ambientes.** Um clique na linha entre dois ambientes (ou entre um ambiente e o exterior) abre um pequeno menu: **Parede**, **Aberto (sem parede)**, **Vidro** (uma parede-cortina) e **Guarda-corpo**. Segure <kbd>Shift</kbd> para aplicar a escolha a todo o limite entre os dois ambientes. *Parede* é a parede que o Lapin determina: uma parede de envoltória no contorno, estrutural sobre um eixo, divisória nos demais casos; *Tipo de parede* no menu permite defini-la você mesmo. Um limite com uma escolha própria é desenhado no seu estilo com um ponto no meio.

![O menu do limite no primeiro pavimento: um trecho envidraçado e, com Shift, todo o limite entre dois ambientes](shots/shell-roles.webp)

![Em um pavimento dividido por uma linha diagonal, um trecho dela envidraçado](shots/shell-roles-cut.webp)

![Uma fachada leste inclinada, uma linha através de x e uma linha diagonal parando nela: três áreas](shots/shell-cut.webp)

![A extremidade de uma linha diagonal solta sobre o eixo em x 6, e depois o seu corpo movido meio metro](shots/shell-diagonal.webp)

![Construído: a parede inclinada, a divisória diagonal e um ambiente por área](shots/shell-cut-built.webp)

Um **espaço externo** (um terraço, uma loggia) fica fora do contorno aquecido; as paredes de envoltória passam em volta dele. O painel lista o programa: cada ambiente com a sua cor e a sua área neste pavimento comparada à sua meta.

**Avançado.** Por baixo, as linhas são **facas** (cortes verticais através do corpo) e as áreas são feitas de **células**. *Mostrar células e linhas* identifica cada célula com o seu ID (`2.A`: o que limita o seu canto sudoeste, como as linhas `assign` dos notebooks a nomeiam) e lista as facas com as suas referências: um eixo (`B`), um eixo e um deslocamento (`B + 1.20`, que acompanha o eixo), um valor de notebook (`B + hall_w`, que Executar tudo move) ou livre (`5.40`). A referência, o deslocamento ou a posição, os pavimentos e as extremidades de uma faca selecionada podem ser digitados ali; uma faca mantida por um cadeado lê-se `k1 + 1.50` ou `N face − 0.90`. Uma posição dada por um cadeado é mantida exata, fora do módulo de 10 cm se necessário, e as verificações a listam como informação. *Os eixos da malha cortam todos os pavimentos* (os eixos cortam cada pavimento por si sós), *Novas facas em todos os pavimentos* e *Adicionar um ambiente ao programa* (um ambiente ainda sem área) também estão lá.

![Uma linha com deslocamento a partir do eixo 2: a cota até o seu eixo é mostrada sob a planta](shots/shell-knife-offset.webp)

![Mostrar células e linhas: os IDs das células e a lista das facas com as suas referências](shots/shell-knives.webp)

Depois que um ambiente tem células, a construção coloca as suas portas e janelas por função, como faz o [layout de espaços](space-layout.md). Uma escada no programa é construída como uma escada.

## Verificações e Melhorar

Abaixo das etapas, sempre exibidas, as **verificações** dizem ✓ ou ✗ após cada alteração: os requisitos, descritos em frases (*Cozinha ao lado de Sala de estar*), a área-alvo de cada ambiente (líquida, dentro de 10 %), a escada no mesmo lugar em todos os pavimentos, os mínimos indicativos do Lapin quando um ambiente fica abaixo deles, as áreas do pavimento ainda não nomeadas e, em um sótão, as suas áreas por altura livre.

- **Adicionar um requisito…** escolhe dois ambientes e como eles se relacionam: ao lado de, aberto para, afastado de, tem porta para, acima de ou voltado para um ponto cardeal. O × ao lado de um requisito o remove. Em **Avançado**, os requisitos são as linhas de texto do [layout de espaços](space-layout.md#requirements) (`kitchen ~ living`, `bed1 facade S`, `bath over bath`, uma largura, uma área).
- **Melhorar** propõe posições melhores para as linhas desenhadas livres e para aquelas com deslocamento, aproximando-se das metas, larguras e proporções dos ambientes (uma linha em um eixo, em um valor de notebook e os lados do contorno permanecem). As linhas que se moveriam são listadas e desenhadas tracejadas em verde; *Aceitar* as mantém, *Descartar* as abandona.

## Sótãos, coberturas e pés-direitos duplos

**Sótão.** Quando o topo do corpo se inclina sobre um pavimento, a **altura livre** de cada célula é lida a partir do corpo e as verificações contam a área do pavimento em três faixas: 2,20 m ou mais, entre 1,80 e 2,20 m, e abaixo de 1,80 m. Esses são valores indicativos do Lapin, não uma norma: digite os seus próprios limites ao lado deles (a seta restaura os do Lapin). A **área líquida** de um ambiente deixa a faixa baixa de fora e conta a faixa média por inteiro (regra indicativa do Lapin; a fração de cada faixa pode ser definida por você, de 0 a 1). O seu carimbo, as tabelas e os quantitativos IFC (`NetFloorArea`, as faixas em `Lapin_SpaceClearHeightQuantities`) leem esse número. Em Python: `.attic_counts(low=0, reduced=0.5)`.

![Um sótão sob um corpo de duas águas: as áreas por altura livre e a área oeste aberta como pé-direito duplo](shots/shell-attic.webp)

## Visual

**Cobertura.** A etapa Visual mostra a cobertura que as faces inclinadas do corpo propõem (uma água, duas águas ou quatro águas, com a sua inclinação média); *Usar a cobertura do corpo* grava-a nas regras da envoltória, e a casa a recebe no seu pavimento superior.

![A cobertura que o corpo propõe](shots/shell-roof.webp)

**Estilo.** Os estilos são **cartões**, cada um com uma imagem desenhada a partir das suas regras: **Modern**, **Traditional** (blocos cerâmicos rebocados, cobertura de duas águas, caixilhos brancos), **Brick** (tijolo aparente, cobertura de quatro águas, caixilhos marrom-escuros) e os do próprio projeto; *Padrões do Lapin* constrói sem um estilo. Clique em um cartão e a casa é construída nele. Abaixo do cartão escolhido, há três campos: **Espessura da parede** (as paredes externas; uma parede com camadas as mantém, e o seu núcleo absorve a diferença), **Cobertura** (plana com platibanda, duas águas, quatro águas, nenhuma) e **Cor dos caixilhos** (janelas e portas externas). Alterar um deles salva a cópia própria do estilo no projeto, que prevalece sobre a do Lapin. Os valores que o Lapin traz são indicativos.

![A etapa Visual: os estilos como cartões, Traditional escolhido com os seus três campos](shots/shell-style-cards.webp)

**Avançado → Editar estilos…** mostra e altera por completo as regras de um estilo: tipos de parede por função, a laje, portas e janelas por função, a escada, espaços externos, a cobertura.

![A caixa de diálogo Estilos de layout: o nome de um estilo e as suas regras](shots/shell-styles.webp)

As regras são escritas como na construção de um notebook (veja [Scripts Python](python.md)), por exemplo:

```json
{ "types": { "shell": 0.38, "partition": 0.10 }, "slab": 0.2, "roof": { "kind": "hipped", "pitch": 35 } }
```

As regras próprias da envoltória prevalecem sobre as do seu estilo, chave por chave. Um ambiente pode levar um estilo próprio na sua linha do programa (`living = room Living 25 style=glazed-south`).

**Modern**, o estilo próprio do Lapin (marcado como *integrado*), constrói os mesmos ambientes como uma casa contemporânea: cobertura plana atrás de uma platibanda de 0,60 m, blocos térmicos de 380 mm em reboco claro, a sala de estar envidraçada do piso ao teto com janelas panorâmicas de correr para o sul, janelas altas e estreitas em quartos e escritórios, as paredes externas de um pé-direito duplo em vidro, os terraços com guarda-corpos de vidro, uma porta de entrada de carvalho sob uma marquise plana, caixilhos antracite. Para alterá-lo, salve-o em *Editar estilos…* (a cópia do projeto prevalece) ou com outro nome; em um notebook, `casa.style("Modern")`. As dimensões e proporções são indicativas.

![Uma casa construída a partir da envoltória no estilo Modern: cobertura plana atrás de uma platibanda, a sala de estar envidraçada para o jardim, um pé-direito duplo envidraçado e guarda-corpos de vidro no terraço](shots/shell-modern.webp)

## Em um notebook

Uma **célula de layout** de um notebook pode ser desenhada a partir da envoltória. A sua primeira linha a nomeia, e a célula guarda apenas o que acrescenta: ambientes, quais células eles ocupam, requisitos e funções. As facas continuam sendo da envoltória.

```
shell: Shell 1
living  = room Living 50 "Living room"
kitchen = room Kitchen 25
assign L1 living: 1.A, 1.B
assign L1 kitchen: 2.A
need kitchen ~ living
```

`assign` nomeia um pavimento (o seu nome, ou `L1`, `L2`… a partir do pavimento mais baixo da envoltória), um ambiente e as suas células. A célula é desenhada como somente leitura; *Editar envoltória* ao lado dela abre o modo de edição da envoltória. Uma faca em um valor de notebook (`hall_w`) assume o número do notebook ao Executar tudo. Construir a célula grava os seus ambientes e requisitos na envoltória e constrói a envoltória, com os mesmos IDs: a envoltória é o vínculo entre o projeto e o notebook.

![Uma célula de layout de um notebook desenhada a partir da envoltória, os seus ambientes dados por linhas assign](shots/shell-notebook.webp)

Em código, `style("Brick house", roof={"pitch": 30})` cria um estilo do projeto com uma alteração local, e `lapin.styles.save(name, rules)` grava um.

As referências e cotas das linhas também existem em Python: `body.knife("x", ref="k1", offset=1.5)` (1,50 de outra linha), `body.knife("y", ref="face:N", offset=-0.9)` (0,90 para dentro da face norte de cada pavimento), `body.dims("k2", "Ground floor")` (as cotas temporárias como dados), `body.set_dim("k2", to="k1", value=1.37)`, `body.lock("k2", to="k1")` e `body.unlock("k2")`.

**Acompanhe o script construindo.** Em um notebook Python, `body.show("knives")` (ou `lapin.shell.show("Shell 1", "body", storey="Ground floor")`) abre a envoltória na janela como o modo de edição a mostra, naquela etapa e pavimento, e continua acompanhando: cada edição feita pelas células seguintes é desenhada automaticamente em planta, em 3D e no painel. Os nomes antigos das etapas abrem as novas etapas: `body` abre Forma, `knives` abre Ambientes com as suas células e linhas visíveis, `rooms` e `roles` abrem Ambientes, `style` e `roof` abrem Visual. O painel diz *Acompanhando o script*; <kbd>Esc</kbd> ou **Concluir** sai dele e não aplica nada. Se você mesmo alterar a envoltória enquanto ela acompanha, as suas alterações são mantidas e ela para de acompanhar até você pressionar Concluir ou Cancelar.

![A envoltória acompanhada enquanto um script a corta: a faca feita pelo script desenhada automaticamente](shots/shell-show.webp)

![A etapa Forma em 3D: a fatia do corpo de cada pavimento no seu plano de corte em planta, as facas em cada pavimento](shots/shell-show-3d.webp)

## A casa construída

A envoltória constrói paredes nos seus contornos e nas suas facas (em um eixo uma parede estrutural, nos demais lugares uma divisória), uma laje em cada pavimento e um ambiente por célula, por meio da mesma construção que o [layout de espaços](space-layout.md). Reconstruída de novo, cada elemento mantém o seu ID; quando nada mudou, nada é reconstruído.

![Construído: paredes no contorno e nas facas, um ambiente por célula](shots/shell-built.webp)

**Um único grupo, alterado pela envoltória.** Tudo o que a envoltória constrói (paredes, lajes, ambientes, portas, janelas, escadas, coberturas, o piso e os guarda-corpos de um terraço) forma um único grupo, com o nome da envoltória, o mesmo grupo em cada construção. Um clique em qualquer parte dele seleciona o grupo; dê um **clique duplo** nele (ou selecione-o e pressione <kbd>Tab</kbd>, ou use a ferramenta de novo) para voltar ao modo de edição. Os seus elementos são alterados apenas pela envoltória: mover, renomear, mudar o tipo ou excluir um deles é recusado com uma mensagem que diz onde ir (clique duplo na casa, ou Explodir). Botão direito → **Editar grupo** ainda permite pegá-los um a um para ler as suas propriedades; cada um sabe para o que foi construído: uma parede a sua faca ou lado, um ambiente as suas células. Uma cópia de um deles passa a ser um elemento comum seu.

**Explodir.** Botão direito → **Explodir** (ou *Explodir* nas propriedades do grupo) torna os seus elementos elementos comuns do Lapin sem vínculo com a envoltória, em um único passo de desfazer, depois de perguntar. A envoltória permanece no projeto, sem estar construída: construí-la de novo cria novos elementos em um novo grupo, portanto mova ou exclua os explodidos antes (eles ficariam onde os novos vão). Excluir a envoltória deixa os seus elementos comuns da mesma forma. A exportação IFC sempre grava os elementos da envoltória como elementos comuns: sem grupo e sem nada da envoltória.

![O grupo da envoltória selecionado: Editar envoltória, Editar grupo e Explodir nas suas propriedades](shots/shell-group.webp)

**Projetos mais antigos.** Uma envoltória construída antes desta regra pode conter paredes que você moveu à mão. Na primeira vez em que você abrir o modo de edição dela, elas são incorporadas como estão: uma faca vai exatamente para onde está a sua parede, um lado é empurrado até a sua parede, e uma parede movida para fora de um eixo, ou qualquer outra coisa alterada à mão, é mantida como está. Nada é perguntado, e a casa é construída igual.

## O que ainda não existe

- Melhorar (Ajustar) em uma célula de layout desenhada a partir de uma envoltória é recusado: use Melhorar no modo de edição da envoltória ou `.adjust()`.
- O menu do limite existe apenas em planta; em 3D os limites são desenhados, mas não clicados.
- Em 3D uma face se move apenas na faixa do seu próprio pavimento (ou com <kbd>Shift</kbd>, neste pavimento e nos acima); as faces de vários pavimentos não são arrastadas de uma vez.

Em Python, `lapin.shell.get("Shell 1")` lê os contornos, facas e células por pavimento; `.knife("x", axis="B", offset=1.2)` adiciona uma faca, `.inputs(hall_w=1.5)` informa os valores do notebook, `.room("living", "Living", 28)` e `.assign("Ground floor", ["1.A", "1.B"], "living")` atribuem células a um ambiente, `.needs("kitchen ~ living")` define os requisitos, `.build()` constrói, e `lapin.layout_from_shell("Shell 1")` devolve o texto do layout de espaços a partir do qual a envoltória constrói; veja [Scripts Python](python.md).
