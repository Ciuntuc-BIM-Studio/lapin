---
title: Importar tabelas
order: 111
summary: Traga cargas, casos de carga, valores de propriedades e códigos de classificação de uma planilha ou de células que você colar, com as colunas adivinhadas, as unidades lidas, pré-visualização linha por linha e um único passo para desfazer.
---

Uma planilha é muitas vezes onde os dados já estão: as cargas do cálculo de um engenheiro estrutural, as resistências ao fogo de uma tabela de portas, um sistema de classificação. **Gerenciar → Documentos → Importar tabela…** lê um arquivo CSV ou Excel (ou células copiadas de uma planilha) para dentro do que o Lapin guarda: cargas, casos de carga, parâmetros em elementos, itens de classificação e códigos. Nada muda até você pressionar **Importar**, e toda a importação é um único passo de desfazer.

![A guia Gerenciar, com Importar tabela… e Importar valores de propriedades… no grupo Documentos](shots/tables-ribbon.webp)

A mesma caixa de diálogo abre, já na sua tabela, a partir de onde os dados pertencem:

- **Importar valores de propriedades…**, ao lado de **Importar tabela…**, e em **Tabelas…** no rodapé da caixa de diálogo.
- **Importar dados de material…**, ao lado deles, e **Importar dados…** em **Gerenciar → Materiais** ([Materiais](materials.md)).
- **Importar cargas…** e **Importar casos de carga…** no grupo **Cargas** da guia **Estrutura**, e na caixa de diálogo **Cargas** ([Cargas](loads.md)).
- **Importar itens de tabela…** e **Classificar elementos a partir de tabela…** em **Gerenciar → Configurações do projeto… → Classificações…**, para o sistema de classificação que você escolheu ali.

## Os passos

1. **Tabela** informa o que é o arquivo. Escolha-a, a menos que a ferramenta de onde você veio já a tenha escolhido. **Baixar modelo** salva um CSV com as colunas dessa tabela e algumas linhas de exemplo, para preencher e importar.
2. **Escolher um arquivo CSV ou Excel…**, ou cole células copiadas de uma planilha, com os cabeçalhos primeiro, em **Ou colar** e pressione **Usar as células coladas**. Ponto e vírgula e vírgulas decimais do Excel também são lidos; um número pode ter separadores de milhares.
3. As primeiras linhas do arquivo são mostradas. **Linha de cabeçalho** informa qual linha contém os cabeçalhos, quando o arquivo começa com um título ou linhas em branco.
4. O Lapin **adivinha o que cada coluna é** pelo seu cabeçalho, em inglês, romeno, alemão, francês e outros idiomas (*Value*, *Valoare*, *Wert*, *Q*, *Load case*, *Caz*…). Abaixo de cada cabeçalho há uma lista: mude o que estiver errado ou escolha **(deixar de fora)** para uma coluna de que você não precisa. Uma coluna pode ser atribuída a apenas um significado, então escolhê-la para outra coluna a retira da primeira. Uma coluna obrigatória é marcada com um asterisco, e **Ainda por mapear** lista aquelas que ainda não têm coluna.
5. Onde uma coluna carrega um número, uma segunda lista informa a sua **unidade**. Deixe-a em **(unidade do cabeçalho ou da linha)** e o Lapin lê a unidade onde o arquivo a escreve: na própria célula (*4.5 kN/m*, *250 mm*), em uma coluna **Unit** em cada linha (*kN/m*, *kPa*) ou no cabeçalho (*Width (cm)*). Uma unidade escrita na célula prevalece sobre a **Unit** da linha e a do cabeçalho. Comprimentos podem estar em m, cm, mm, ft ou in; forças em kN, N, daN, kgf, tf ou kip, por metro ou por metro quadrado (kN/m², kPa, psf…).
6. O que falta ao arquivo e a tabela exige, a caixa de diálogo pede: um **Pavimento para todas as linhas** quando as cargas não têm coluna de pavimento.
7. A **pré-visualização** conta as linhas prontas e aquelas **com erros**, e lista cada linha por extenso, *Carga linear 4,5 kN/m … no Térreo*, ou o motivo pelo qual não pode ser lida. Ela acompanha cada alteração que você faz nas colunas.
8. **Importar** efetiva tudo. Uma linha com erro interrompe a importação, para que nada fique pela metade; marque **Ignorar linhas com erros** para deixar essas linhas de fora e importar as demais. A mensagem informa quantas linhas entraram e quantas foram deixadas de fora.

![Valores de propriedades colados de uma planilha: as colunas adivinhadas, a pré-visualização linha por linha, uma linha com erro](shots/tables-properties.webp)

O Lapin lembra, neste computador, como você mapeou as colunas de uma tabela. A próxima tabela com os mesmos cabeçalhos, em qualquer ordem, já vem com o mesmo mapeamento e as mesmas unidades.

### Mapeamentos em um arquivo

**Exportar mapeamento…** salva o mapeamento como um arquivo `.lapinmapping`, e **Importar mapeamento…** aplica um à tabela na caixa de diálogo. Ele faz a correspondência pelo cabeçalho, não pelo número da coluna, de modo que o arquivo de um colega com os mesmos cabeçalhos em outra ordem é mapeado como o seu foi, e apenas os cabeçalhos encontrados são mapeados. Um arquivo `.lapinmapping` também guarda o mapa de camadas de **Converter camadas…** ([Desenho](drafting.md)); um mapeamento feito para outra tabela é recusado, com uma frase que informa isso.

## As tabelas

### Cargas

Uma linha por carga. **Valor** é a única coluna que precisa estar presente.

| Coluna | O que contém |
| --- | --- |
| **Tipo** | *area*, *line* ou *point*, em qualquer idioma. Deixada de fora, é lida a partir das coordenadas: um ponto é uma carga pontual, dois pontos uma carga linear, um contorno uma carga de superfície. |
| **Caso de carga** | O caso pelo código ou nome. Um caso que o projeto não tem é criado uma única vez para toda a tabela, como permanente, variável ou acidental segundo **Ação do caso** (variável quando a coluna estiver ausente). |
| **Pavimento** | Pelo nome. Sem a coluna, **Pavimento para todas as linhas** o define. |
| **x**, **y**, **x1**, **y1**, **x2**, **y2** | A posição de uma carga pontual ou as duas extremidades de uma carga linear, em metros por padrão. |
| **Pontos do contorno** | Os cantos de uma carga de superfície, escritos *x y; x y; …* em uma única célula. |
| **Valor**, **Unidade** | A grandeza, com a sua unidade na célula (*4.5 kN/m*), no cabeçalho ou na coluna **Unit**. Um valor negativo atua no sentido contrário. |
| **Direção** | A direção em que a carga atua: para baixo (quando vazio), para cima, +x, −x, +y ou −y. |
| **Altura acima do pavimento** | A altura da carga acima do piso. |

![Cargas de uma planilha: a unidade escrita em cada linha, e uma carga pontual sem a sua posição deixada de fora](shots/tables-loads.webp)

### Casos de carga

**Caso de carga** (o seu código ou nome) é obrigatório. **Descrição**, **Ação** (permanente, variável ou acidental), **Origem** (peso próprio, acabamentos, sobrecarga, neve, vento, sismo ou usuário) e **Categoria de uso** são opcionais. Um caso que já existe é alterado; qualquer outro é criado.

### Valores de propriedades

Preenche ou altera parâmetros nos elementos. A primeira coluna, **Elemento**, os encontra pelo seu **GlobalId**, pela sua **marca** ou pelo seu **nome** (todos os elementos com esse nome). Cada outra coluna é um parâmetro, identificado pelo seu cabeçalho: escolha **Como uma propriedade** para ela. Um cabeçalho escrito *Pset_WallCommon.FireRating* (um conjunto, um ponto, uma propriedade) coloca o valor nesse conjunto de propriedades, e qualquer outro cabeçalho é um parâmetro próprio seu, com o seu tipo (texto, número, sim ou não) lido a partir dos valores. Uma coluna mapeada para **Nome** renomeia os elementos. Uma linha cujo elemento não está no modelo aparece como erro na pré-visualização.

Os valores que você importa são os que [Propriedades](interface.md) mostra, e um parâmetro de fórmula é calculado a partir deles ([Parâmetros calculados por fórmulas](interface.md)).

### Dados de material

Preenche ou altera os dados dos materiais do projeto, conforme a guia **Dados** deles os armazena. **Material** encontra cada um pelo nome (desconsiderando maiúsculas/minúsculas e espaços), ou **Id do material** pelo seu ID; **Descrição** e **Categoria** são deles, e toda outra coluna é um parâmetro: *Set.Name* para um conjunto de propriedades (*Pset_MaterialThermal.ThermalConductivity*), um cabeçalho simples para um parâmetro próprio do material, uma unidade entre parênteses convertida (*E (GPa)*). **Linhas sem esse material** define se essas linhas são ignoradas ou criam novos materiais. A pré-visualização conta as linhas correspondidas, novas e ignoradas e informa para onde vai cada coluna. **Exportar dados…** em **Gerenciar → Materiais** grava a mesma tabela para preencher ([Materiais](materials.md)).

### Itens e códigos de classificação

**Importar itens de tabela…** (em **Gerenciar → Configurações do projeto… → Classificações…**) traz a tabela de um sistema: um **Código** e um **Título**, um **Código pai** para montar a árvore, e o sistema de **Classificação** quando o arquivo contém vários. **Classificar elementos a partir de tabela…** coloca esses códigos nos elementos: um **Elemento** (GlobalId, marca ou nome; também o nome de um tipo), o seu **Código** e a **Classificação**. Quando a coluna estiver ausente, usa-se o sistema escolhido na caixa de diálogo.

## Quando algo não é lido

A pré-visualização informa por que uma linha falha (uma unidade que o Lapin não conhece, um número que não é um número, um pavimento ou um elemento que não existe). Corrija a célula no arquivo e escolha-o novamente, ou altere a unidade da coluna na caixa de diálogo; **Ignorar linhas com erros** importa o restante. Se o arquivo inteiro falhar na leitura, a caixa de diálogo informa isso abaixo da escolha do arquivo.
