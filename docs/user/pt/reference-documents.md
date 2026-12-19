---
title: Documentos de referência
order: 127
summary: Mantenha os documentos que o seu projeto recebe (a certidão de urbanismo, licenças e aprovações, certidões prediais, estudos, os modelos de um consultor) em um único registro com a sua pasta, número, datas e validade, e a lista de licenças da certidão.
---

Um projeto **recebe** documentos além de emiti-los: a certidão de urbanismo, as licenças e aprovações que ela solicita, a certidão de matrícula do imóvel, o levantamento topográfico, o estudo geotécnico, o IFC de um consultor. **Gerenciar → Documentos de referência…** mantém-nos em um registro dentro do projeto, ao lado das emissões. Nada aqui é um contêiner do fluxo da ISO 19650: um documento recebido não passa de WIP para Published. Ele tem o seu próprio estado.

O registro funciona no aplicativo desktop e no navegador, com servidor ou sem servidor. Os documentos e os seus arquivos são guardados no arquivo do projeto.

![A pasta de licenças, com o selo da licença](shots/reference-documents.webp)

## A janela

À esquerda, a **árvore de pastas** com uma contagem em cada pasta. As duas pastas na parte inferior, *Peças escritas emitidas* e *Desenhos emitidos*, ficam esmaecidas: mostram o que o projeto emitiu, e nada é solto ali. No meio, a **lista** (tipo, título, emissor, número, data, válido até, status), que você filtra por texto, tipo, fase, status ou *Vencendo em N dias*; clique no cabeçalho de uma coluna para ordenar. À direita, o documento selecionado.

## Adicionar documentos

**Solte arquivos em qualquer lugar da janela**, ou use **Adicionar arquivos…**. Cada arquivo vira um documento, na pasta que você está vendo (ou na pasta do seu tipo). Um arquivo já pertencente a outro documento é adicionado mesmo assim, e a janela avisa. Um arquivo acima do limite de tamanho não é guardado no arquivo do projeto (apenas a sua impressão digital é): a janela indica qual.

**Nova solicitação** cria um documento que você pediu e ainda não recebeu, sem arquivo. Quando o arquivo chegar, anexe-o e o documento torna-se *Recebido*.

Arraste um documento (ou vários, segurando Ctrl ou Cmd) para uma pasta para movê-lo. Quando o projeto tem uma pasta (Gerenciar → Configurações do projeto… → Pasta do projeto), o arquivo de cada documento também é copiado para `Reference/` lá dentro, nas mesmas pastas, e move-se com o documento.

## O documento

O seu formulário guarda título, tipo, emissor, número, data, validade, fases, função e pasta, além dos campos extras do seu tipo. Os seus arquivos podem ser pré-visualizados (um PDF página por página, uma imagem na própria janela), salvos como cópia, retirados do documento ou acrescentados. Um IFC (ou um .ifczip) oferece **Abrir como vínculo**: abre no projeto como vínculo somente leitura, como Arquivo → Vincular IFC…. Um arquivo que o projeto não guarda (acima do limite de tamanho, em um servidor) é buscado do servidor primeiro.

**Sugerir** lê o texto do arquivo e propõe o número, a data, o emissor, o tipo e a validade, cada um com as palavras de onde foi lido. Você marca o que está certo e aplica; nada é gravado sem você. Uma digitalização não tem texto e não recebe sugestão. Na aba **Documentos** de um servidor CDE, **Sugerir** consulta o servidor, que lê o texto do arquivo pelas mesmas regras (um servidor antigo demais para isso avisa). Uma validade que vem apenas do prazo habitual do tipo é marcada como *indicativa*: as datas escritas no documento são o que vale.

![Sugerir, com as palavras de onde cada valor foi lido](shots/reference-suggest.webp)

Nada é excluído de imediato. **Substituído por…** vincula um documento ao seu mais novo; **Retirar…** pergunta o motivo e mantém o registro. **Excluir…** serve para um arquivo adicionado por engano.

## A lista de verificação da certidão

Um documento do tipo *Certidão de urbanismo* tem uma aba **Lista de verificação**: as licenças e os estudos que ela exige. Marque-os da lista, ou digite os seus. Vincule cada item ao documento que o atende, ou pressione **Solicitar** para criar um documento solicitado e vinculá-lo. Cada item fica *em falta*, *solicitado*, *recebido* ou *vencido*, e o resumo informa quantos ainda faltam.

![A lista de verificação: uma licença recebida, uma solicitada, uma em falta](shots/reference-checklist.webp)

A lista que acompanha o Lapin é indicativa. As normas e os prazos de validade são seus: o Lapin nunca afirma um prazo legal.

A lista oferecida é a do próprio projeto: **Pastas e tipos → Lista de verificação** edita-a. Renomeie um item, dê-lhe a pasta para onde vai um documento solicitado para ele, ordene a lista, retire itens dela, adicione os seus (**Novo item**) e clique em **Salvar lista de verificação**. **Lista indicativa** retoma a lista do Lapin. Uma certidão mantém os itens que marcou, qualquer que seja o estado futuro da lista. Em um servidor CDE, a lista é a do servidor, editada da mesma forma pelos seus proprietários.

![A lista de verificação oferecida, em Pastas e tipos](shots/reference-checklist-offered.webp)

## Validade

Um documento recebido que passou da data *válido até* está **vencido**; um que termina dentro de 30 dias está *a vencer*. A barra de status conta-os; um clique abre a janela filtrada por eles. Nada é mostrado quando não há nenhum.

![O contador da barra de status](shots/reference-expiring.webp)

## Pastas e tipos

**Pastas e tipos** edita a cópia própria do projeto da árvore de pastas (renomear, adicionar, ordenar, remover: uma pasta que contém documentos permanece até você movê-los), o idioma em que as pastas são nomeadas no disco, a lista de tipos de documento com a sua pasta, validade habitual e campos extras, e o tamanho acima do qual um arquivo não é guardado no arquivo do projeto. Um projeto criado em uma interface romena começa com nomes de pastas em romeno.

## Examinar pasta

No desktop, quando o projeto tem uma pasta, **Examinar pasta** lista os arquivos em `Reference/` que o registro não possui, com a pasta e o tipo que o seu caminho sugere, para que você os adicione. Lista também as cópias do registro que estão faltando lá ou que se encontram em outra pasta. O registro é a verdade: um arquivo desaparecido do disco é um aviso, nunca uma exclusão.

## Nos documentos escritos

Os documentos leem o registro (veja [Documentos](documents.md#reference-documents-in-a-document)):

- **Campos** `{{ref.<type>.number}}`, `.date`, `.issuer`, `.validUntil` e `.title` fornecem o documento recebido mais recente de um tipo que ainda esteja válido (pela sua própria data): `{{ref.cu.number}}` é o número da certidão de urbanismo. Documentos vencidos, substituídos, retirados e solicitados nunca são lidos. `{{ref.<type>.count}}` informa quantos válidos existem. As datas são escritas no idioma do documento.
- **Repetir sobre** *Documentos de referência* (`{{reference.title}}`, `.number`, `.issuer`, `.date`, `.status`, `.folderPath`, `.pages`, os campos extras do tipo…) e sobre a *Lista de verificação da certidão de urbanismo* (`{{check.label}}`, `.stateText`, e o número, data e emissor do documento que o atende).
- **Tabelas**: *Licenças e aprovações* (a lista de verificação da certidão com os documentos que a atendem) e *Documentos de referência* (filtrados por tipo, pasta e status).

A certidão que estes leem é a certidão recebida mais recente ainda válida.

![A lista de licenças e aprovações, preenchida a partir do registro](shots/documents-permits.webp)

## Enviá-los com uma emissão

**Gerenciar → Emitir…** possui **Incluir documentos de referência**. Marque documentos um a um, ou uma pasta para marcar os documentos nela e nas suas subpastas (um documento solicitado não tem arquivo e não pode ir; uma pasta não inclui os substituídos nem os retirados). Os seus arquivos vão com a emissão como cópias com os seus próprios nomes (um segundo arquivo com o mesmo nome recebe um número; a caixa de diálogo lista os nomes que os arquivos terão, com o numerado marcado), listados na guia de remessa (tipo `REF`, com o número e o título do documento) e no manifesto com o seu SHA-256. Em um servidor CDE, são arquivos da emissão, não documentos do registro.

![Emissão: a certidão e a pasta de licenças marcadas](shots/issue-references.webp)

Um arquivo acima do limite de tamanho não está no arquivo do projeto. Ele é buscado primeiro do servidor do projeto. Sem servidor, usa-se a cópia na pasta do projeto ou o arquivo de onde foi adicionado. Quando não é encontrado em lugar nenhum, fica de fora da emissão e o Lapin informa qual.

## Com um servidor

Em um projeto mantido em um servidor CDE, os documentos também ficam guardados lá, e o **servidor é a verdade**. **Sincronizar observações e documentos** (Arquivo → Colaborar → Colaborar…) traz os documentos do servidor para o projeto e envia os seus; **Salvar no servidor** e **Obter mais recente** fazem o mesmo junto com as emissões. Os documentos são associados pelo seu id e mesclados campo a campo: quando duas pessoas alteraram o mesmo campo, o valor de quem gravou por último permanece, e o Lapin informa quantas edições coincidiram com as de outra pessoa. O que outros alteraram é informado pelo nome.

- Um arquivo acima do limite de tamanho permanece no servidor e não no arquivo do projeto. Ele é buscado quando você o abre, pré-visualiza ou salva uma cópia.
- A exclusão segue os papéis: leitores leem, editores adicionam e alteram os documentos que adicionaram, proprietários alteram qualquer documento, excluem e editam as pastas e os tipos. Uma alteração recusada pelo servidor (o seu papel não a permite) volta a ser como estava, e o Lapin informa o motivo.
- O mesmo registro está na página do projeto no navegador, na aba **Documentos**, sem precisar abrir o projeto: veja [Servidor CDE](cde-server.md). Ali, o IFC de um consultor abre em 3D somente leitura no navegador, sozinho ou vinculado ao último commit do projeto, com o relatório IDS que o servidor gerou para ele.
