---
title: Classificações e parâmetros
order: 91
summary: Códigos Uniclass, OmniClass, CCI ou do próprio escritório em elementos e tipos, notas-chave (keynotes), parâmetros definidos uma vez para todo o projeto e como eles chegam ao IFC e aos identificadores.
---

Uma classificação atribui a cada elemento um código de um sistema adotado pelo seu escritório ou país: Uniclass `Ss_25_10`, um número OmniClass, um código CCI ou uma nota-chave (keynote) própria. **Gerenciar → Configurações do projeto… → Classificações…** reúne os sistemas e os parâmetros compartilhados do projeto.

![Gerenciar → Configurações do projeto… → Classificações](shots/classifications-dialog.webp)

> O Lapin não traz **nenhum sistema de classificação** embutido: as licenças deles pertencem a você. Você importa um sistema a partir de uma tabela sua ou começa o seu próprio.

## Sistemas

A guia **Sistemas** lista as classificações do projeto, cada uma com o seu número de itens e quantos elementos e tipos a utilizam.

1. **Novo** cria um sistema vazio. Dê um nome a ele e preencha a **Fonte** (a quem pertence: o publicador, o escritório) e a **Edição**.
2. **Importar itens de tabela…** lê um arquivo CSV ou Excel, ou células coladas: um código, um título e o código do item pai. Veja *Importar tabela…* para saber como as colunas são correspondidas, pré-visualizadas e importadas.
3. A árvore mostra os itens; **Procure um código ou um título** faz a busca nela.
4. **Classificar elementos a partir de tabela…** atribui códigos a vários elementos de uma vez: uma tabela de elementos (por GlobalId, marca ou nome) e os seus códigos neste sistema.
5. **Exportar CSV…** grava o sistema de volta como um CSV que o Lapin lê novamente. **Excluir** remove um sistema com os seus códigos (ele pergunta antes, informando quantos elementos e tipos perderão os seus).

## Códigos em elementos e tipos

Selecione um elemento: **Propriedades → Classificação** traz **Classificar…**. Escolha um sistema, procure o código na árvore e clique nele. Cada sistema tem um código por elemento; o **×** ao lado remove o código. Vários elementos selecionados do mesmo tipo recebem o código juntos.

O código de um tipo pertence ao tipo: os elementos desse tipo o carregam, a menos que tenham um código próprio.

![O grupo Classificação em Propriedades](shots/classification-properties.webp)

### Notas-chave

Um sistema não precisa vir de um publicador. Quando você procura um código que ainda não existe no sistema, **Usar “…” como novo código** adiciona-o ao sistema como um item próprio, com o título que você digitar depois do código (`K12 Junta com vedação corta-fogo`). As notas-chave do escritório crescem conforme você as usa.

## Nos identificadores

Um identificador, uma tabela ou um texto lê o código: `{classification.code}` e `{classification.title}` escrevem o primeiro código que o elemento tem, e `{classification.Uniclass}` escreve o código do sistema com esse nome.

## IFC

As classificações saem no IFC exatamente como o próprio IFC as representa: cada sistema é um `IfcClassification` e cada código é um `IfcClassificationReference` associado aos elementos e tipos que o carregam (com as referências dos pais aninhadas). Quando o Lapin abre um arquivo IFC que as contém, cada classificação vira um sistema do projeto e cada referência vira um dos seus itens, aplicada aos elementos e tipos relacionados. Um modelo do Lapin mantém os seus códigos na ida ao IFC e na volta.

## Parâmetros compartilhados

A guia **Parâmetros compartilhados** guarda as definições de parâmetros do projeto, para que um parâmetro signifique a mesma coisa em todo lugar: identificadores, tabelas e tipos o encontram pelo nome.

Uma definição tem um **Nome**, um **Tipo** (texto, número, comprimento, área, ângulo, booleano ou escolha), o **Conjunto de propriedades** para o qual vai no IFC (vazio: `Lapin_Parameters`; um conjunto seu nunca começa com `Pset_`, que o IFC reserva para os seus próprios conjuntos), as suas **Opções** para um parâmetro de escolha (separadas por vírgulas) e uma **Descrição**. **Novo** abre o formulário, **Adicionar** ou **Salvar** o guarda, e um clique em um nome o edita. Remover uma definição deixa os parâmetros já presentes nos elementos como estão.

Um parâmetro que você adiciona em Propriedades com o nome de uma definição assume o tipo e o conjunto dela. **Exportar .lapinparams…** e **Importar .lapinparams…** levam as definições para outro projeto.

![Parâmetros compartilhados](shots/classifications-params.webp)
