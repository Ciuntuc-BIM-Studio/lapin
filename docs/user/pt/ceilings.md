---
title: Forros falsos
order: 41
summary: Pendure um forro falso em um ambiente, escolha uma modulação de placas ou gesso acartonado contínuo, coloque luminárias e difusores de ar nas células e faça o quantitativo deles.
---

Um forro falso fica suspenso sob a laje acima, na altura que você definir. Ele é desenhado por um contorno ou dentro de um ambiente, e o seu **tipo** determina como é construído: placas apoiadas em uma grelha aparente ou gesso acartonado contínuo. Luminárias e difusores de ar encaixam-se nas células da grelha, e os quantitativos os contabilizam.

## Desenhando um forro

As ferramentas ficam em **Interiores → Forro**:

- **Forro** (<kbd>CG</kbd>) desenha um forro por um contorno: clique nos seus cantos e depois no primeiro novamente, ou pressione <kbd>Enter</kbd>.
- **Forro em um ambiente** preenche o ambiente em que você clicar, acompanhando o seu contorno entre as faces das paredes como está no momento: uma linha de separação de ambientes o delimita como uma parede faria, portanto um forro clicado em um de dois ambientes divididos por uma linha cobre apenas aquele ambiente. É necessário haver um ambiente ali ([Ambientes](rooms.md)); sem nenhum, o Lapin avisa.

Enquanto qualquer uma das ferramentas estiver ativa, o painel de propriedades mostra **Novo elemento** com o tipo de forro a colocar, para escolher antes do clique. O forro vai para o nível ativo e fica suspenso conforme o seu tipo o posiciona: por padrão logo abaixo da laje acima (a **Profundidade do plenum** do tipo abaixo dela), ou a 2700 mm sobre o nível quando não há laje acima. Selecione o forro e as propriedades dele mostram o **Tipo de forro** e a **Altura** sobre o nível; ambos podem ser alterados ali, e as alças nos cantos remodelam o contorno.

**Medido a partir de.** Um forro colocado em um ambiente pode ser medido a partir do piso acabado do ambiente em vez do nível: **o piso acabado do ambiente** nas suas propriedades. A sua altura passa então a ser medida a partir do piso do ambiente, assim como a **Altura** das paredes de um acabamento de ambiente; portanto, em um ambiente elevado pelo seu **Deslocamento da base**, ambos medem a partir do mesmo piso.

Um ambiente pode adotar o seu forro falso como o seu teto (a altura do teto acabado, o seu volume, o acabamento das paredes até o forro): defina **Teto** do ambiente como **o forro falso** ([Ambientes](rooms.md#a-rooms-properties)).

**Movendo ou girando a grelha.** Por padrão, a grelha começa a meia célula do centro do contorno, de modo que as placas recortadas nas bordas fiquem iguais dos dois lados. Para posicioná-la em outro lugar sem mexer no contorno, selecione o forro: em planta, uma alça fica na origem da grelha (um canto das suas células) e outra uma célula ao longo da grelha. Arraste a primeira e a grelha se move com ela; arraste a segunda em torno da primeira e a grelha gira ao redor dela. As propriedades guardam os mesmos valores em números: **Origem da grelha X**, **Origem da grelha Y** e **Giro da grelha** (graus, somados à rotação do tipo); **Centralizar a grelha** devolve a origem para a posição padrão e **Grelha como o tipo a gira** remove o giro próprio. Cada alteração é um passo de desfazer, e as luminárias e os difusores de ar permanecem nas suas células.

![A grelha de um forro movida pela alça da sua origem, com o contorno inalterado](shots/ceiling-grid-origin.webp)

Depois de desenhado, um forro não acompanha nada: se você mover uma parede, mova também os cantos do forro.

## Tipos de forro

**Interiores → Tipos de forro** (ou **Tipos de forro…** nas propriedades de um forro) lista os tipos do projeto à esquerda, com quantos forros usam cada um. Escolha um para editá-lo, ou comece com **Novo forro em grelha** ou **Novo forro de gesso acartonado**. **Salvar tipo** altera todos os forros daquele tipo de uma vez; **Colocar com ele** faz as ferramentas passarem a aplicá-lo a partir de agora. O projeto recebe o seu primeiro tipo, um forro em grelha, quando você desenha o primeiro forro.

![A caixa de diálogo Tipos de forro: placa, grelha e tirantes de um forro em grelha](shots/ceilings-types.webp)

O **Sistema** escolhe o que é construído:

- **Placas sobre grelha aparente.** O padrão, **Forro em grelha 600×600**: placas de encaixe sobre uma grelha de perfis T.
  - **Largura da placa** e **Comprimento da placa** (600 × 600), **Espessura** (15 mm), **Material** e **Cor** da placa.
  - **Grelha**: a **Largura da face** (24 mm) e a **Altura** (38 mm) dos perfis T, uma **Rotação (°)** de toda a grelha, o **Material da grelha** e a **Cor da grelha**. Os perfis correm nos dois sentidos em cada linha de célula, com uma cantoneira ao longo de toda a borda do forro.
  - **Tirantes até a estrutura**, no **Espaçamento dos tirantes** (1200 mm): hastes dos perfis T até o topo do pavimento.
- **Gesso acartonado, contínuo.** O padrão, **Forro de gesso acartonado**, é uma placa única com o contorno do forro, de 12,5 mm de espessura, sem grelha nem tirantes. A largura e o comprimento do módulo ainda definem as células usadas pelas peças embutidas.
  - A **Espessura** chega até 1000 mm (antes parava em 100 mm), para que uma chapa espessa ou um isolamento grosso caibam em um único forro.
  - **Camadas** dá a ele uma composição em vez de uma chapa única: isolamento sobre a chapa, por exemplo. As camadas são listadas de cima para baixo, sendo a última a face inferior do forro, cada uma com o seu **Material**, **Espessura**, **Núcleo** (a camada que dá suporte ao forro, a chapa por padrão) e **Categoria**; **Camada** adiciona uma no topo, as setas movem e a lixeira remove. O **Total** é a espessura do forro, até 1000 mm. Cada camada é o seu próprio corpo em 3D, cortada e hachurada pelo seu material nos cortes e medida separadamente (área e volume) nas tabelas e quantitativos; o IFC leva o conjunto de camadas do tipo e o uso dele em cada forro. Desmarque **Camadas** para voltar a uma chapa única.

**Posicionado** define onde um novo forro desse tipo fica suspenso ao ser colocado: **Sob a laje acima**, com o topo a uma **Profundidade do plenum** abaixo da face inferior da laje (0: logo abaixo dela), senão a **Altura sem laje acima** (2700) sobre o nível; ou **Sobre o piso acabado**, à sua **Altura sobre o piso acabado**, medida a partir do piso do ambiente em que é colocado. Depois de colocado, o forro mantém a sua altura: altere-a nas suas propriedades.

**Nas células** escolhe as cores das luminárias e dos difusores de ar.

A grelha fica centralizada no forro, de modo que as placas recortadas nas bordas saiam iguais dos dois lados. Gire a grelha pela sua **Rotação (°)** e as células giram em torno do centro do forro.

## Luminárias e difusores de ar

**Luminária** e **Difusor de ar**, ao lado das ferramentas de forro, colocam uma peça na célula em que você clicar. Uma peça ocupa uma célula inteira: a placa ali dá lugar a ela, uma luminária a preenche e um difusor é uma placa com o seu colarinho quadrado. Uma célula cortada pela borda do forro não aceita nenhuma peça (o Lapin avisa). Clicar com a outra ferramenta em uma célula que já tem uma peça faz a troca.

Para preencher um forro de uma vez, selecione-o e, em **Dispor** nas propriedades dele, defina **A cada** *n* **células** e pressione **Luminárias** ou **Difusores de ar**. Cada botão coloca uma peça do seu tipo a cada *n* células inteiras, nos dois sentidos, e substitui as desse tipo colocadas antes. As luminárias começam uma célula para dentro a partir do canto e os difusores começam no canto, portanto com o mesmo *n* eles caem em células diferentes. **Limpar** remove todas as peças.

O painel de propriedades conta as luminárias e os difusores de ar.

![As propriedades de um forro: tipo, altura e peças](shots/ceiling-properties.webp)

![Forros em grelha com luminárias e difusores de ar, em 3D](shots/ceilings-3d.webp)

Vistos por baixo em 3D, um forro em grelha 600 × 1200 com uma luminária e um difusor a cada três células, e um forro de gesso acartonado com luminárias no ambiente ao lado:

![Um forro em grelha de placas visto por baixo, com luminárias e difusores](shots/ceilings-grid-3d.webp)

## Nas plantas

Em uma planta, um forro é desenhado como o contorno do que está acima do plano de corte, como os outros elementos elevados, se o estilo da vista mostrar elementos acima (**Vista → Configurações da vista**). Para ver os forros por baixo, defina **Visto de** da planta como **baixo (planta de forro)** em **Vista → Configurações da vista**: uma planta de forro refletida. Veja [Vistas](views.md).

**Selecionando um forro em planta.** Em uma planta de forro, um clique em qualquer ponto dentro do contorno do forro seleciona o forro, não apenas a borda dele: o que está cortado ou desenhado sobre ele (uma parede, um pilar, o símbolo de uma luminária) é pego primeiro, e a área de um ambiente ou a laje de piso abaixo dele vem depois do forro. Em uma planta baixa, a área do forro é a última coisa que um clique pega, então clicar em um ambiente seleciona o ambiente; para pegar o forro ali, pressione <kbd>Tab</kbd> com o ponteiro sobre ele (ele destaca o próximo elemento sob o ponteiro, <kbd>Shift</kbd> <kbd>Tab</kbd> o anterior, e um clique seleciona o elemento destacado: veja [Interface](interface.md)).

![Os forros em uma planta de forro refletida](shots/ceilings-plan.webp)

## Quantitativos e IFC

Selecione um forro e os **Quantitativos** dele listam:

- a **área bruta** e a **área líquida** (a do contorno) e a espessura, como os quantitativos de revestimento do IFC;
- o **perímetro**;
- as **placas inteiras** (as células inteiras de um forro em grelha, descontadas as ocupadas por peças; placas recortadas não são contadas);
- as **luminárias** e os **difusores de ar**.

**Construção → Levantamento de quantitativos** soma os forros por tipo, e o orçamento os organiza em acabamentos ([Tabelas](schedules.md), [Custos](cost.md)).

No IFC, um forro é um **IfcCovering** de tipo predefinido **CEILING**, de um **IfcCoveringType** (o seu tipo de forro), com as placas, grelha, tirantes, luminárias e difusores como a forma do revestimento. As peças embutidas não são elementos IFC separados.

O **acabamento de teto** de um ambiente ([Ambientes](rooms.md)) é outra coisa: camadas aplicadas diretamente sob a laje. Um forro falso serve para um sistema suspenso com peças embutidas; use o acabamento quando houver apenas uma camada de revestimento.
