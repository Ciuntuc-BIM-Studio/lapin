---
title: Verificações IDS
order: 127
summary: Verifique o modelo em relação a um arquivo IDS (buildingSMART IDS 1.0), os requisitos de informação entregues por um cliente ou coordenador BIM; veja o que falha e onde, transforme as falhas em observações, exporte um relatório e execute as verificações antes de enviar uma emissão ao servidor CDE.
---

Um **IDS** (Information Delivery Specification) é um pequeno arquivo, `.ids`, que define o que um modelo deve conter: quais classes e tipos, quais atributos, conjuntos de propriedades e valores, classificações, materiais e o que faz parte de quê. Clientes e coordenadores BIM os elaboram com qualquer editor de IDS; o Lapin lê o IDS 1.0, o padrão da buildingSMART, e verifica o modelo em relação a ele.

O Lapin verifica o modelo **tal como a sua exportação IFC o grava**: o que outra ferramenta encontrará no IFC que você entrega. Os conjuntos de propriedades próprios do Lapin (`Lapin_Intent`, `Lapin_Parameters`, os seus próprios conjuntos), os tipos, os conjuntos de camadas e os seus materiais, as classificações que você atribuiu e os pavimentos podem ser todos solicitados.

## Adicionar um arquivo IDS

Abra **Gerenciar → IDS…** e clique em **Adicionar arquivo IDS…**. O arquivo é guardado no projeto, portanto viaja com o arquivo `.lapin` e com os salvamentos para um servidor CDE. Adicioná-lo novamente (uma versão mais recente com o mesmo nome de arquivo) o substitui; o botão da lixeira o remove. Cada etapa pode ser desfeita.

Um arquivo que não seja IDS 1.0 é recusado, indicando cada problema e a sua linha: uma versão IFC desconhecida, uma propriedade com valor mas sem tipo de dados, um requisito opcional sem nada a verificar, um valor que não é um número onde um número é pedido, ou um padrão que não pode ser lido.

## Executar a verificação

Clique em **Executar a verificação**. Cada especificação de cada arquivo mostra:

- **Aprovada**, **Reprovada** ou **Ignorada** (escrita para uma versão IFC diferente da do modelo);
- a quantos elementos ela se aplica e quantos passam. Uma especificação *obrigatória* falha quando nada no modelo corresponde ao que ela se aplica; uma *proibida* falha quando qualquer elemento corresponde.

![IDS: as especificações com o seu resultado, uma reprovada aberta](shots/ids-results.webp)

Clique em uma especificação para abri-la: a sua descrição, as suas instruções, os seus requisitos e cada falha, com o elemento, o que ele tem e o que é exigido (por exemplo *sem Office_Data.Code — Office_Data.Code*). Clique em uma falha para selecionar o elemento e vê-lo em 3D; **Selecionar os elementos reprovados** seleciona todos eles. Um modelo grande lista as primeiras falhas; **Mais** traz o restante.

A verificação lê os valores conforme o IDS determina: textos exatamente, números em metros, metros quadrados e metros cúbicos quaisquer que sejam as unidades usadas pelo modelo, dentro de um milionésimo; **true** e **false** para sim e não. Ela não altera nada no modelo.

## Observações e o relatório

**Criar observações** cria uma observação (um tópico BCF) para cada especificação reprovada, com os seus elementos reprovados selecionados e as falhas na sua descrição, em um único passo de desfazer. Executar a verificação novamente e criar as observações de novo atualiza as mesmas observações em vez de adicionar outras. Em um projeto mantido em um servidor CDE, as observações vão para o servidor com **Sincronizar observações**, imediatamente quando você está conectado.

**Relatório (XLSX)** grava uma pasta de trabalho: um resumo, cada especificação e cada falha com o seu GlobalId.

## Antes de enviar uma emissão ao servidor CDE

Quando o projeto possui arquivos IDS, **Gerenciar → Emitir… → No servidor CDE** os executa antes de **Enviar para aprovação** e lista o que falha. Com a configuração do projeto ativada (**Uma especificação reprovada impede o envio**, em Gerenciar → IDS…), o envio aguarda até que as falhas sejam corrigidas, ou até que você marque **Enviar mesmo com as falhas IDS** e escreva o motivo: a nota acompanha o envio para que o aprovador a leia. O mesmo se aplica a **Criar a etiqueta de emissão agora**. **Executar antes de Enviar para aprovação** desativa a verificação para o projeto.

Em **Arquivo → Colaborar → Colaborar… → Publicação**, a aba **IDS** é o mesmo painel.

## Arquivos IDS no servidor CDE

Um servidor CDE pode guardar arquivos IDS próprios para um projeto e verificar o modelo de cada envio em relação a eles, com a aprovação contabilizando o que ele encontra: veja [IDS no servidor](cde-server.md#ids-on-the-server). **Verificar no servidor**, em Gerenciar → Emitir… → No servidor CDE, executa-os no commit recém-salvo antes de você enviar. Os arquivos guardados no projeto (este painel) e os que estão no servidor são separados, e copiados entre si apenas quando você solicita: **Trazer arquivos IDS do servidor para este projeto** (neste painel, para editores e proprietários, quando o servidor do projeto oferece IDS) lista os arquivos do servidor, cada um como **Novo**, **Igual** ou **Alterado** (um arquivo com esse nome aqui com outro conteúdo); marque os que deseja e clique em **Copiar os arquivos marcados**. A substituição de um arquivo alterado é confirmada antes, e todos entram como um único passo de desfazer. No sentido inverso, proprietários usam **Enviar os arquivos IDS deste projeto para o servidor** em Publicação → IDS no servidor.

## O que o IDS 1.0 não verifica

O IDS 1.0 não lê geometria, não verifica interferências e não faz cálculos: para isso, use a [Detecção de interferências](clash.md) e as [verificações antes de uma emissão](cde.md). O mapeamento do IFC2X3 de classes de ocorrência para tipos não é aplicado (o Lapin grava IFC4).
