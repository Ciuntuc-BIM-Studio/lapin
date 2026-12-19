---
title: Escadas rolantes e esteiras rolantes
order: 44
summary: Escadas rolantes e esteiras rolantes entre dois pavimentos ou ao longo de um comprimento, a partir de seis estilos com dimensões indicativas segundo a EN 115-1, com a sua treliça, fosso, degraus ou paletes, balaustradas e corrimãos, as aberturas nas lajes, símbolos em planta com a seta de direção, tabela e IFC.
---

## Posicionar uma escada ou esteira rolante

**Arquitetura → Escada rolante** (<kbd>EK</kbd>) pede dois cliques em uma planta: a extremidade inferior da escada rolante e, em seguida, o sentido em que sobe. Ela sobe do pavimento da planta até o pavimento acima; o seu comprimento resulta do desnível e da sua inclinação, qualquer que seja a distância entre os cliques. Uma esteira rolante horizontal tem o comprimento exato da distância entre os dois cliques.

Enquanto a ferramenta está ativa, a barra da linha de comando e o painel de propriedades mostram **o estilo** que ela coloca:

| Estilo | Largura | Inclinação | Uso |
|---|---|---|---|
| Escada rolante 1000, 30° | degraus de 1000 mm | 30° | duas pessoas por degrau: lojas, estações, aeroportos |
| Escada rolante 800, 30° | degraus de 800 mm | 30° | escritórios, lojas menores |
| Escada rolante 600, 30° | degraus de 600 mm | 30° | onde há pouco espaço |
| Escada rolante 1000, 35° | degraus de 1000 mm | 35° | mais íngreme e mais curta, até um desnível de 6 m |
| Esteira rolante 1000, horizontal | paletes de 1000 mm | 0° | aeroportos e corredores longos |
| Esteira rolante inclinada 1000, 12° | paletes de 1000 mm | 12° | carrinhos entre dois pisos |

Todas as dimensões são **indicativas**: os dados do fabricante e a norma EN 115-1 prevalecem.

## As suas partes

Uma escada rolante é construída a partir da sua extremidade inferior: uma chapa de patamar (1 m), os seus degraus planos (0,4 m cada, dois por padrão), a curva de transição para a rampa, a rampa propriamente dita (o desnível dividido pela tangente da inclinação) e o mesmo no topo. Por baixo dos degraus corre a sua treliça, com a extremidade inferior em um fosso sob a laje; ao lado dos degraus ficam os rodapés e painéis laterais e, acima deles, as balaustradas (vidro ou metal) com os seus corrimãos. Uma esteira rolante tem paletes sem degraus.

![Uma escada rolante em 3D, subindo para o primeiro andar através da sua abertura](shots/escalator-3d.webp)

Os pisos abrem-se para ela por conta própria: a laje inferior para o seu fosso, a laje superior onde deixaria menos de 2,30 m de pé-direito livre acima dos degraus. Quando você a move, gira, copia ou altera, as aberturas acompanham; uma laje desenhada depois dela é aberta com **Aberturas na laje** nas suas propriedades (ou **Arquitetura → Aberturas da caixa**).

## Nos desenhos

![Uma escada rolante na planta do seu pavimento inferior: os degraus até o corte, a linha de interrupção, o restante em projeção, a seta](shots/escalator-plan.webp)

A planta do pavimento inferior desenha os degraus até o plano de corte da planta, uma linha de interrupção, o restante em projeção acima e a seta indicando o sentido de circulação (a partir de um pequeno círculo na cauda). A planta do pavimento acima desenha a parte vista através da abertura da laje, descendo até o patamar superior, com a sua seta. Cortes e fachadas desenham o seu corpo: a treliça, os degraus, as balaustradas e os corrimãos.

![A mesma escada rolante na planta do pavimento acima](shots/escalator-plan-upper.webp)

## Propriedades, tabela e IFC

![As propriedades de uma escada rolante: estilo, pavimentos, perfil e dimensões](shots/escalator-properties.webp)

Selecione-a para alterar o seu estilo, o seu pavimento inferior e o pavimento até onde sobe (ou **Nenhum: desnível próprio**, digitando o desnível nos seus campos). O seu perfil longitudinal é desenhado acima das suas dimensões: o desnível, o comprimento e a largura totais, a inclinação, a largura de degrau ou palete, a capacidade em pessoas por hora (tabela da EN 115-1, indicativa) e o número de degraus na rampa. O que a EN 115-1 exige aparece abaixo: 35° apenas até um desnível de 6 m e 0,5 m/s, três degraus planos acima de 0,5 m/s ou de um desnível de 6 m, 0,75 m/s no máximo, e uma esteira inclinada acima de 6° a no máximo 0,5 m/s.

Os seus campos vêm em seguida: inclinação, largura do degrau ou palete, degraus planos em cada patamar, sentido (subir ou descer), balaustrada, altura do corrimão, altura da treliça, profundidade do fosso, desnível próprio, comprimento de uma esteira horizontal e velocidade. Arraste a alça da extremidade inferior para movê-la e a alça ao longo dela para girá-la.

**Arquitetura → Tabela de escadas rolantes** lista cada escada rolante e esteira rolante com o seu tipo, largura, inclinação, desnível, comprimento, velocidade, capacidade e pavimentos.

Cada uma tem um tipo formado pelo seu gênero, largura e inclinação (Escalator 1000, 30°), partilhado por unidades semelhantes, de modo que um artigo de preço atribuído ao tipo orça todas elas. Em IFC é um **IfcTransportElement** com o tipo predefinido **ESCALATOR** ou **MOVINGWALKWAY**, de um **IfcTransportElementType**, com **Pset_TransportElementCommon**; as aberturas das lajes são IfcOpeningElements das lajes. O Lapin lê o seu próprio arquivo de volta como uma escada rolante nativa.
