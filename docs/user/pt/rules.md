---
title: Regras
order: 53
summary: Os limites e opções a partir dos quais as ferramentas do Lapin propõem valores, guardados como dados que você pode ler e alterar — limites de escadas, aços de armadura, bitolas e ganchos, inclinações mínimas de telhados, classes de parafusos, coeficientes de ponderação e sobrecargas; um pacote para o seu país; verificados em relação ao projeto, nunca impostos a ele.
---

As ferramentas do Lapin trabalham a partir de números: o máximo que um espelho de degrau pode ter, os aços de que uma barra pode ser feita, a inclinação mínima de uma cobertura de telhado. **Gerenciar → Configurações do projeto… → Regras…** mostra esses números em tabelas, para que você possa vê-los, alterá-los para a norma do seu país ou o padrão do seu escritório e mantê-los no projeto.

![Gerenciar → Configurações do projeto… → Regras](shots/rules-dialog.webp)

> Todo valor em Regras é **indicativo**. Os que o Lapin traz são redigidos pelo Lapin, não copiados de uma norma; os que você define são seus. Confira-os com a norma em vigor antes de confiar neles.

## Nada é recusado

Uma regra é uma proposta. A ferramenta Escada mira no espelho que as regras indicam, uma barra nova adota o aço que elas listam, um telhado abaixo da inclinação mínima da cobertura gera um aviso. Você sempre pode desenhar o que quiser: as ferramentas propõem e avisam, nunca recusam.

## Os pacotes

Um **pacote** é um conjunto de regras, com um nome: todas elas, ou apenas algumas (o que ele omite vem dos pacotes abaixo dele e, depois, dos do Lapin).

- **Romênia (indicativo)** é o pacote próprio do Lapin, marcado *Lapin, indicativo*. Ele guarda os valores que as ferramentas sempre usaram (STAS 2965 e NP 063 para escadas, SR EN 1992-1-1 para barras). É somente leitura: **Duplicar** cria uma cópia no projeto para alterar.
- **Este projeto** lista os pacotes que você criou. Eles viajam no arquivo do projeto.

Escolha um pacote na lista à esquerda para vê-lo. **Usar neste projeto** torna-o aquele que as ferramentas leem (*Em uso* marca-o). **Duplicar** copia o pacote mostrado, **Excluir** remove um dos seus (o projeto volta para o do Lapin se ele estava em uso), e o **Nome** e a **Descrição** dos seus próprios pacotes podem ser editados, junto com o que o pacote diz de si mesmo: o seu **País**, a **Edição das normas** de onde os seus valores foram lidos (regras mudam: um pacote nomeia a que segue), o seu **Idioma** (um código de duas letras como sv) e as suas **Fontes, uma por linha**. Tudo viaja com o pacote no seu arquivo.

**Exportar…** grava o pacote como um arquivo `.lapinrules` e **Importar…** lê-o de volta como um pacote do projeto: é assim que as regras de um escritório, ou de um colega, viajam entre projetos.

## Vários pacotes ao mesmo tempo

Um projeto pode ler vários pacotes empilhados um sobre o outro: o pacote de um país embaixo, o do escritório por cima e os valores do Lapin por baixo de todos eles. Cada valor vem do pacote mais alto que o contém, depois dos que estão abaixo dele e, por fim, dos do Lapin. Portanto, um pacote não precisa conter tudo: um pacote de escritório que altera apenas o espelho de escadas residenciais deixa todos os demais valores para os pacotes abaixo dele.

**Pacotes que este projeto lê** lista a pilha, o do topo primeiro. **Empilhar por cima** coloca o pacote mostrado acima dos que o projeto lê; as setas movem um pacote para cima ou para baixo, e × retira-o da pilha (o pacote continua no projeto). **Usar neste projeto** torna o pacote mostrado o único que o projeto lê. Cada alteração é um passo de desfazer.

**De onde vem cada valor** mostra, para a aba aberta, cada valor tal como o projeto o lê e o pacote de onde vem (*Valores do Lapin* quando nenhum pacote o define). Um pacote seu que contém uma aba pode abri-la mão com **Deixar para os pacotes de baixo**: os seus valores passam então a vir dos pacotes abaixo dele.

![Dois pacotes empilhados e de onde vem cada valor](shots/rules-stack.webp)

## O que um pacote contém

Uma aba para cada parte do pacote que os módulos do projeto leem:

- **Escadas.** Uma coluna para cada **Conjunto de escada** (residencial, público, acesso e rampa, e os conjuntos que você adicionar com **Nome do novo conjunto**): o espelho, o piso e o passo (2 espelhos + um piso), cada um com o seu valor mínimo, alvo e máximo, a largura mínima, o pé-direito livre, o mínimo e o máximo de espelhos em um lance e a inclinação máxima. Um valor mínimo acima do máximo é recusado, com aviso. Um tipo de escada escolhe o seu conjunto na sua aba **Regras** (veja [Escadas](stairs.md)).
- **Armadura.** Os **Aços oferecidos** e o **Aço de uma nova barra**; para cada aço, o seu próprio **Símbolo**, **fyk** e **Ductilidade** (um aço com símbolo escreve as suas barras com ele, de modo que `4-RB9` e `4-DB16` convivem em um projeto, com o restante do rótulo conforme a notação indica; o seu fyk é o que as verificações de concreto adotam quando os Valores de cálculo indicam *fyk do aço das barras*; vazio: o símbolo da notação e o fyk do Lapin para os seus próprios aços), as **Bitolas oferecidas**, o **Pino de dobramento** (o diâmetro de dobra, um fator de Ø pela bitola da barra) e os **Ganchos** (a perna reta, um fator de Ø pelo ângulo do gancho), e a **Menor ponta do gancho**. As listas de Aço e Bitola das ferramentas de barras e de Propriedades vêm daqui; uma barra nova recebe o aço, as pernas de gancho e, quando o pino difere do padrão do Lapin, o raio de dobra daqui (veja [Armadura simples](rebar.md)).

![Símbolo próprio, fyk e ductilidade de um aço](shots/rules-steels.webp)

- **Telhados.** A **Menor inclinação** de cada **Cobertura**: um telhado abaixo dela gera aviso, pois pode não escoar a água.
- **Cargas.** Os **conjuntos de coeficientes** que as combinações de carga leem (veja [Cargas](loads.md)): os do Lapin, `en` (EN 1990 Anexo A1, valores recomendados) e `cr0` (CR 0-2012), e os conjuntos que você adicionar com **Nome do novo conjunto** (cada um iniciado a partir do que está sendo exibido). Para o conjunto escolhido: o seu **Rótulo**, γG,sup, γG,inf, γQ, ξ e a **Expressão** (6.10, ou 6.10a e 6.10b) com que um projeto começa; **γd por classe de segurança**, para normas que colocam a classe de segurança do lado das ações (γd multiplica as ações desfavoráveis das combinações últimas; sem classe, γd 1); **ψ da neve pelo s0,k do local**, para normas que dão o ψ da neve pela carga de neve (sem zona: o ψ da tabela; com zonas, o s0,k do local assume a última zona que atinge); **ψ por categoria**; e as **Sobrecargas de utilização, qk** de cada categoria de uso. Um projeto escolhe o seu conjunto e a sua classe de segurança em Cargas → Combinações. Os dois conjuntos do Lapin guardam exatamente os valores que as combinações sempre usaram, portanto um projeto gera as mesmas combinações com o pacote do Lapin ou com uma cópia dele.

  Onde as suas normas escrevem as combinações como uma lista em vez da expressão da EN 1990 (um coeficiente em cada grupo de ações, como 1,5 (DL + LL) e 1,2 (DL + LL + WL)), digite-as em **Combinações listadas**, uma por linha: `name | G=1.5 Q=1.5`, ou `name | sls-characteristic | G=1 Q=1` para uma de serviço. G são as ações permanentes, Q as sobrecargas, S a neve, W o vento; um grupo que a linha não cita não participa. Um conjunto com lista monta as suas combinações últimas a partir da lista (uma para cada direção de vento ou arranjo de neve), e não a partir da expressão e de γ; sem linhas de serviço, estas continuam sendo geradas por ψ. As combinações sísmicas permanecem próprias do projeto.

![Combinações listadas em um conjunto](shots/rules-combinations.webp)

![A aba Cargas de um pacote](shots/rules-loads.webp)

- **Clima.** Uma lista de regiões, para a Suécia a kommun, para outro país o seu condado, distrito ou município: **As regiões são** dá o nome delas (Kommun, Condado), e cada linha traz o **sk** da região (carga característica de neve no solo, kN/m²) e **vb,0** (velocidade básica do vento, m/s; qb = ½ · 1,25 kg/m³ · vb,0² aparece ao lado) ou, onde as suas normas dão a pressão, o seu **qb** (kN/m²). Adicione uma região com **Nome da nova região**, ou **Colar uma lista…** de linhas copiadas de uma planilha (nome, sk, vb,0, com as colunas separadas por tabulações ou ponto e vírgula; uma linha de cabeçalho é ignorada, uma região já listada recebe os valores colados). Um projeto escolhe a sua região em Cargas → Neve e vento (veja [Cargas](loads.md)). O pacote próprio do Lapin não lista regiões.

![A aba Clima de um pacote](shots/rules-climate.webp)

- **Acessibilidade.** A menor largura livre de uma porta (por dentro do batente, como as suas etiquetas escrevem `{clearWidth}`), a menor largura de um corredor (um ambiente das funções que **Os corredores são os compartimentos das funções** nomeia, Circulação por padrão, no seu ponto mais estreito, até os acabamentos), o **Círculo de manobra, diâmetro** que um ambiente das funções indicadas deve comportar (salas de estar, dormitórios, cozinhas, banheiros, lavabos e corredores por padrão), e se **Rampas** são verificadas em relação ao conjunto rampa de escadas (a sua inclinação máxima e largura mínima, de modo que o limite fica escrito uma única vez). Um valor vazio não é verificado: o pacote próprio do Lapin não verifica nenhum destes, então a verificação de um projeto permanece como estava até que os valores de um pacote digam o contrário.

![A aba Acessibilidade de um pacote](shots/rules-accessibility.webp)

- **Rotas de fuga.** O que o seu código de incêndio diz sobre saídas e larguras (etapa 1 das rotas de fuga: capacidades, ainda sem rotas traçadas). **Ocupantes por função do compartimento**: a área de piso que uma pessoa ocupa (m² por pessoa) ou uma contagem fixa, pelas funções dos ambientes; adicione uma função, ou **Colar uma lista…** (função, m² por pessoa, ou pessoas em uma terceira coluna). **Larguras**: a largura livre de que os ocupantes precisam, por pessoa e em degraus (uma largura mínima até tantas pessoas, depois uma largura somada para cada tantas pessoas iniciadas; toma-se o maior dos dois), a menor largura livre de uma porta de saída de emergência, a menor largura de uma escada protegida, o número de pessoas a partir do qual as portas de um ambiente são somadas em conjunto e a menor altura livre das portas de um ambiente grande. **As saídas de um piso**: a mais larga considerada bloqueada quando um pavimento tem duas ou mais (o padrão cauteloso enquanto as rotas não são traçadas), ou todas contadas. **Distâncias** (medidas a partir da etapa 3): pela linha de caminhada, com um afastamento das paredes, ou em linha reta × um fator. **As classes do edifício e os seus limites de percurso**: as classes de incêndio e categorias de rota que a sua norma distingue e, para cada classe (e categoria), o maior percurso com uma saída, com mais de uma, e o maior trecho sem saída. O pacote próprio do Lapin não contém nada disso, portanto nada é verificado até que o seu pacote o defina. Um exemplo de pacote húngaro (OTSZ, indicativo, a partir de valores de um usuário: a tabela de larguras, a porta de 900 mm, as portas de 1,95 m para ambientes com mais de 50 pessoas, as classes A–E) está em `docs/examples/escape-routes/` do repositório do Lapin: importe-o e preencha os fatores de ocupação e limites de percurso a partir do texto em vigor.

- **Notação.** Os textos que desenhos e tabelas escrevem, para um país ou um escritório: o símbolo da barra e como uma etiqueta escreve a quantidade (`4-DB16`), o espaçamento (`@ 150 c/c`), os cabeçalhos de uma tabela, o sinal de um nível. Os textos do pacote ficam abaixo dos do próprio projeto (o bloco **Notação** das configurações de Armadura e de Níveis: uma predefinição ou um texto escolhido lá prevalece sobre o do pacote; um texto dado pelo pacote aparece marcado lá como *Das regras*). Cada notação (Armadura, Níveis…) mostra a **Predefinição** do pacote e um campo para cada texto, com os tokens que lê: digite ali o texto próprio do pacote, ou deixe vazio para usar o da predefinição ou o do Lapin; **Limpar esta notação** remove a predefinição e os textos do pacote. Um texto que cita um token que a sua notação não lê é marcado com um `{token} ?` vermelho, e a verificação das regras informa-o. **Usar a notação do projeto** copia o que a notação do projeto contém para dentro do pacote, de modo que você também pode configurar a notação uma vez onde a vê desenhada e depois guardá-la no pacote. Uma fórmula funciona no texto de um pacote como no do projeto: `{= if(steel == 'SR24', 'RB', 'DB')}{d}` escreve RB antes da bitola de uma barra lisa e DB antes das demais. O pacote próprio do Lapin não contém nenhuma.

![A aba Notação de um pacote](shots/rules-notation.webp)

- **Parafusos.** As classes de parafusos que uma ligação metálica pode receber (4.6, 5.6, 8.8 e 10.9 do Lapin; as suas, como A325 ou A490, adicionadas ao pacote). A aba lista as classes como uma coluna de nomes: altere um nome no local, **Tirar esta classe da lista** com o × (uma classe sempre permanece), ou digite uma **Nova classe** e pressione Enter ou **Adicionar a classe**. A lista de classes de uma ligação metálica, nas suas propriedades e nas ligações do galpão, é esta lista (uma classe que uma ligação já possua continua sendo oferecida para ela). O pacote próprio do Lapin é somente leitura: duplique-o para alterar as classes.

## Verificar o projeto

**Verificar o projeto** lista o que há no projeto que difere das regras em uso, agrupado por módulo: um tipo de escada cujo espelho não é o do pacote, uma barra de um aço que o pacote não oferece, um telhado abaixo da sua inclinação mínima, uma ligação metálica com uma classe de parafuso que falta no pacote e, quando a Acessibilidade do pacote assim determinar, uma porta mais estreita que a sua largura livre mínima, uma rampa mais íngreme (ou mais estreita) que o conjunto rampa, um corredor mais estreito que a sua largura mínima, um ambiente que não comporta o círculo de giro e, quando as Rotas de fuga do pacote assim determinarem, um pavimento cujas saídas são estreitas demais para os seus ocupantes (ou que não tem nenhuma), uma porta de saída mais estreita que a sua largura mínima, as portas de um ambiente grande estreitas demais em conjunto ou baixas demais, uma escada protegida estreita demais, uma classe de incêndio do projeto que o pacote não lista e, para cada pavimento verificado, uma nota de que a alcançabilidade e a independência das saídas ainda não foram verificadas. Clique em uma linha para selecionar o elemento a que ela se refere. A verificação não altera nada.

## Capacidades de fuga

**Arquitetura → Ambiente → Capacidades de fuga…** mostra a etapa 1 das rotas de fuga para todo o projeto, calculada a partir das regras em uso sempre que abre (nada é armazenado):

- **O edifício**: a **Classe de incêndio**, **Categoria de via** e **Sprinklers** do projeto, pelos quais os limites de percurso das regras são lidos; os limites para essa classe são mostrados (serão verificados assim que as rotas forem traçadas). Uma classe que o pacote não lista é mantida, e Verificar o projeto avisa.
- **Pavimentos**: os ocupantes de cada pavimento (os ambientes de uma função não listada aparecem como `+n ?`), as suas saídas com as suas larguras livres, a largura de que os ocupantes precisam, o que as saídas oferecem (menos a mais larga, quando considerada bloqueada) e se é suficiente.
- **Tabela de capacidades de fuga** e **Tabela de lotação** criam as duas tabelas como tabelas do projeto (no navegador do projeto, em Tabelas), para pranchas e exportações.

Os dados vêm das propriedades dos elementos, na seção **Fuga**, cada alteração um passo de desfazer: uma porta é uma **Saída de piso**, uma **Saída final**, **Não é porta de fuga** (a de um elevador, a de um armário: deixada fora das verificações) ou uma porta comum no trajeto, com a sua abertura livre exibida; um ambiente mostra os seus ocupantes e de onde vêm, aceita uma contagem própria (**Pessoas, escritas**) e pode ser uma **Zona segura** (um hall protegido, o exterior: não contabiliza ninguém); uma escada pode ser uma **Escada protegida**. No IFC, uma porta de saída grava `Pset_DoorCommon.FireExit`, uma escada protegida `Pset_StairCommon.FireExit`, um ambiente o seu `Pset_SpaceOccupancyRequirements.OccupancyNumber`, e o conjunto `Lapin_Egress` do Lapin grava o tipo de saída e a área segura.

Se todo ambiente alcança uma saída, as distâncias de percurso e os trechos sem saída virão nas próximas etapas (docs/plan-escape-routes.md); até lá, a verificação informa que a alcançabilidade e a independência das saídas não foram verificadas.

## Aplicar aos tipos de escada

Um tipo de escada mantém as regras com as quais foi criado, portanto uma alteração no pacote não move uma escada já desenhada. **Aplicar aos tipos de escada** copia as regras em uso para cada tipo de escada, mantendo cada um o seu conjunto, em um passo de desfazer. O Lapin informa quantos tipos mudaram, ou que todos já seguem as regras.

![Verificar o projeto](shots/rules-check.webp)

## Um pacote para o seu país

O Lapin traz um pacote, o da Romênia, e os seus valores são indicativos. Para trabalhar com as regras de outro país, crie um pacote delas. As regras de um país podem vir como um único pacote ou como pequenas partes (cargas, escadas, armadura, notação…), cada uma guardando apenas as suas abas, para que o usuário empilhe as partes de que precisa:

1. **Duplique** *Romênia (indicativo)* e dê à cópia o nome do país, da parte e da edição, como *Índia, cargas (IS 875-2)*. Preencha o seu **País**, a **Edição das normas**, o **Idioma** e as **Fontes, uma por linha** (o regulamento, o seu ano, um link).
2. Altere as abas conforme as suas regras: os conjuntos de escada, rampa e acesso, os aços, bitolas e ganchos, as inclinações mínimas dos telhados, as classes de parafusos, as cargas (um conjunto próprio de coeficientes com o seu γd por classe de segurança e o seu ψ da neve por s0,k, ou as suas combinações listadas; as sobrecargas), o clima (sk e vb,0 por região), a acessibilidade (larguras de porta e corredor, o círculo de giro, rampas verificadas) e a notação (digite-a na aba Notação, ou defina-a nos blocos Notação do projeto e clique em **Usar a notação do projeto**). Para uma parte, use **Deixar para os pacotes de baixo** em toda aba que ela não altera.
3. Clique em **Usar neste projeto** (ou **Empilhar por cima** sobre outra parte), escolha então o novo conjunto de coeficientes em Cargas → Combinações e a região do local em Cargas → Neve e vento, e clique em **Verificar o projeto**.

Digite os valores você mesmo, um a um, a partir da edição em vigor. Não copie o texto de uma norma nem tabelas inteiras para dentro de um pacote: alguns regulamentos de autoridades são livres para citar, mas normas (EN e as suas edições nacionais) têm direitos autorais, e um pacote deve permanecer pequeno, com as suas fontes citadas. Um pacote é sempre marcado como indicativo: os seus valores cabem a você conferir.

Para compartilhar o pacote, **Exporte-o…** como um arquivo `.lapinrules` para os seus colegas, ou ofereça-o a todos os usuários do Lapin pela [loja de extensões](extensions.md): o seu manifesto é do tipo `rules`, traz `"indicative": true`, informa uma licença como `CC0-1.0` ou `CC-BY-4.0` e os idiomas dos seus textos (`"languages": ["sv"]`), e chega por meio de um pull request no catálogo. Ele é revisado antes de ser listado.
