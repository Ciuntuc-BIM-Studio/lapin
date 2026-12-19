---
title: Trabalhando em um servidor CDE
order: 126
summary: Entre no servidor CDE do seu escritório (Atrium Server, como cde.lapinbim.com), clone um projeto, salve o seu trabalho no servidor e baixe o dos colegas, mantenha as observações sincronizadas, conecte um cliente de IA pelo endereço do servidor ou com um token de acesso e, como administrador, gerencie as contas e os projetos.
---

Um servidor CDE reúne os projetos do seu escritório em um só lugar: cada salvamento com o seu autor e a sua nota, as versões e os marcos de emissão (issue tags), os membros de cada projeto e as suas funções, e as observações (tópicos BCF) às quais todos respondem. O Lapin trabalha com ele pelo aplicativo desktop e pelo navegador. O servidor da empresa fica em **cde.lapinbim.com**; o seu escritório pode rodar o próprio servidor, o Atrium Server, que é gratuito.

Não há cadastro aberto: o administrador do servidor cria a sua conta e entrega uma senha inicial, que você altera após entrar.

## Entrar

**No navegador**, abra o endereço do servidor. A tela inicial pede o seu endereço de e-mail e a sua senha. Fechar a aba encerra a sessão; recarregar a página mantém você conectado.

**No desktop**, abra **Arquivo → Colaborar → Colaborar…**, escolha **Servidor**, digite o endereço do servidor e entre. Quando o servidor oferecer essa opção, **Entrar pelo navegador** abre a própria página de login do servidor no seu navegador: confira se a barra de endereços mostra o seu servidor, entre por lá e autorize o Lapin; a senha é digitada na página do servidor e nunca passa pelo Lapin, e o Lapin continua sozinho quando o navegador retorna (**Cancelar** interrompe a espera). O formulário de e-mail e senha continua ao lado. O aplicativo guarda a sessão para a próxima vez neste computador, nunca dentro do projeto.

Depois de entrar, **Alterar palavra-passe…** define a sua própria senha; as suas outras sessões são encerradas.

## Projetos e suas páginas

No navegador, a tela inicial lista os projetos dos quais você é membro, com o seu papel em cada um:

- um **Leitor** (Viewer) visualiza, baixa cópias e comenta em observações;
- um **Editor** também salva no servidor, e cria e edita observações;
- um **Proprietário** (Owner) faz tudo e gerencia os membros e as regras do projeto.

A página de um projeto mostra o histórico da sua linha principal (quem salvou, quando, com qual nota, e as versões e marcos de emissão criados a partir de cada salvamento), as ramificações em andamento, a **Atividade**, os **Membros** e as **Regras**.

No desktop, Arquivo → Colaborar → Colaborar… mostra Publicação, Atividade e Regras do projeto ao qual o arquivo está conectado.

Um **marco de emissão** (issue tag) é uma emissão feita com **Gerenciar → Emitir…** (a sua revisão, status, contêiner e arquivos) depois de enviada ao servidor; ele nunca muda.

**Atividade** lista, da mais recente para a mais antiga, os salvamentos no servidor, as versões e marcos de emissão, as submissões e as suas decisões, e toda alteração em uma observação: quem a criou, comentou, mudou o status ou a atribuiu. **Mais** carrega entradas anteriores.

**Membros**: proprietários adicionam alguém que tenha conta no servidor (pelo endereço de e-mail), alteram um papel ou removem um membro. Um projeto mantém sempre ao menos um proprietário.

**Regras** (proprietários alteram; os demais leem):

- quem salva na linha principal: editores e proprietários, ou apenas proprietários;
- quem cria marcos de emissão diretamente: apenas proprietários, ou editores e proprietários;
- quem aprova submissões: apenas proprietários, ou editores e proprietários;
- quem comenta em observações: todos, inclusive leitores, ou editores e proprietários;
- quem fecha uma observação: o autor e proprietários, ou qualquer pessoa que possa alterá-la;
- se **Resolvida** exige um comentário explicando como foi resolvida.

## Clonar, salvar no servidor, obter últimas

**Clonar para trabalhar** traz o projeto com o seu histórico. No navegador, a cópia fica no navegador até você salvar no servidor; no desktop, ela vai para um novo arquivo.

**Arquivo → Colaborar → Salvar no servidor…** pede uma nota curta e envia o seu trabalho. A barra de status exibe **Não guardado no servidor** enquanto você tiver trabalho que o servidor ainda não recebeu; um clique abre Salvar no servidor.

**Arquivo → Colaborar → Obter últimas do servidor** traz os salvamentos dos outros para o seu projeto, em um único passo de desfazer.

**Abrir a mais recente, só de leitura** (no navegador) abre o último salvamento para visualização: nada volta para o servidor. Cada salvamento também pode ser baixado como arquivo `.lapin` ou como a sua cópia IFC.

## Quando duas pessoas salvaram

Se alguém salvou no servidor depois da última vez em que você obteve as últimas atualizações, o seu salvamento é recusado e **Arquivo → Colaborar → Colaborar…** abre nas opções:

- **Manter o meu trabalho como ramo** envia o seu trabalho para o servidor como uma ramificação em andamento (com o seu nome e a data), depois traz o seu projeto para a última versão do servidor;
- **Descartar os meus commits** traz o seu projeto para a última versão do servidor; os seus commits permanecem no arquivo como uma ramificação local.

## Observações

Em um projeto cujo remoto é um servidor CDE, **Gerenciar → Observações do modelo…** mostra as observações do servidor. As observações no projeto e as questões (issues) no servidor são os mesmos tópicos, sincronizados pelo seu GUID; o servidor é a referência, e o projeto mantém uma cópia para trabalhar offline.

**Sincronizar problemas** (na caixa de diálogo de observações) traz o que mudou no servidor (em um único passo de desfazer) e envia o que você alterou. Em Arquivo → Colaborar → Colaborar…, o botão é **Sincronizar problemas e documentos**: ele também sincroniza os [documentos de referência](reference-documents.md) do projeto com os do servidor (o servidor é a verdade, campo a campo, vencendo quem gravou por último; arquivos acima do limite de tamanho do projeto permanecem no servidor e são baixados ao abrir). Salvar no servidor e Obter últimas sincronizam as observações e os documentos também. Um servidor que não guarda documentos de referência informa isso e nada mais acontece.

- Duas pessoas que alteram **campos diferentes** de uma observação (uma altera a prioridade, a outra a descrição) mantêm ambas as alterações.
- Quando duas pessoas alteram **o mesmo campo**, vence quem sincronizar por último. A Atividade mostra quem alterou o quê.
- Um novo comentário vai para o servidor antes de uma mudança de status, para que **Resolvida** encontre o comentário que a explica.
- Uma observação que você exclui é excluída no servidor quando o seu papel permite (proprietários); caso contrário, ela retorna na próxima sincronização.

O que o seu papel não permite aparece esmaecido:

- leitores não criam observações; um leitor atribuído a uma observação altera apenas o seu status;
- editores alteram as observações que criaram ou às quais estão atribuídos;
- apenas o autor da observação ou um proprietário pode fechá-la (a menos que as regras do projeto permitam que qualquer pessoa que possa alterá-la a feche);
- apenas proprietários excluem observações.

Os tipos, status, prioridades e rótulos oferecidos são os próprios do projeto no servidor, e **Atribuída a** lista os membros do projeto. Quando o servidor recusa uma alteração, ele informa o motivo (por exemplo, *Diga como foi resolvida: adicione um comentário e então defina como Resolvida.*): um valor que o seu papel não pode definir volta a ser o que o servidor tem; um status aguardando o seu comentário permanece no seu projeto até você adicionar o comentário e sincronizar novamente.

## Publicação

Em um servidor CDE, uma emissão vai do Lapin para o servidor de duas maneiras, ambas ao final de **Gerenciar → Emitir…**, em **No servidor CDE**. Em qualquer uma delas, o projeto é salvo no servidor primeiro, de modo que a emissão acompanha um salvamento que o servidor guarda; os arquivos mantidos pelo projeto (os PDFs, a guia de remessa, o IFC quando guardado) vão junto.

- **Submeter para aprovação** solicita a um aprovador que publique a emissão. Ela aguarda em **Submissões** do projeto até que um aprovador a aprove (o servidor cria então o seu marco de emissão) ou a rejeite. Editores e proprietários submetem.
- **Criar já a etiqueta de emissão** coloca o marco de emissão no servidor imediatamente, sem aprovação, quando as regras do projeto permitem (proprietários por padrão). Em um remoto de pasta, esta é a única forma.

Uma emissão em WIP permanece no projeto: emita para Shared ou Published para colocá-la no servidor.

Quando o projeto tem arquivos IDS, eles são verificados antes de **Submeter para aprovação**, e uma especificação reprovada impede a submissão a menos que você justifique: veja [Verificações IDS](ids.md).

Emitir as mesmas pranchas novamente cria uma **nova revisão da mesma emissão** (Emitir… propõe isso: **Emitir como** → *Nova revisão da emissão #n*, a revisão seguinte à última): a submissão e o marco de emissão carregam o número e a identidade daquela emissão, `#1 P01`, depois `#1 P02`. Assim que a revisão posterior é publicada, a revisão Published anterior passa para **Archived**. **Nova emissão** dá aos documentos um novo número.

A página do projeto (no navegador) e **Arquivo → Colaborar → Colaborar… → Publicação** (no desktop) têm estas guias:

- **Contentores**: os contêineres da ISO 19650. **WIP** lista as ramificações em andamento; **Partilhados** e **Publicadas** listam os marcos de emissão com a sua revisão, status, data e quem os emitiu (**aprovado** quando veio pela fila); uma revisão Published vai para **Archived** quando a mesma emissão é publicada novamente em uma revisão posterior. **Abrir** abre uma revisão como somente leitura; **.lapin** e **IFC** fazem o download; **arquivos** lista os arquivos emitidos, cada um para download. Uma emissão de arquivos submetidos do disco é marcada como **Arquivos do disco**: ela não tem modelo próprio, então o seu **IFC** é o arquivo IFC que emitiu (nenhum quando não emitiu IFC), nunca o modelo do projeto. **Agrupar por pasta** (quando o servidor guarda documentos de referência) agrupa os itens de cada contêiner pela pasta da sua função: a função é lida do nome ISO 19650 (o sexto campo, como em `PRJ-ORG-ZZ-XX-DR-A-0001`) e mapeada pelas configurações de pastas e tipos do projeto (Documentos → Pastas e tipos); uma função que nenhuma pasta recebe vai para *Outros*.
- **Documentos**: os documentos de referência do projeto, diretamente no servidor, sem abrir o projeto (apenas no navegador, e apenas quando o servidor os guarda). As mesmas pastas, lista e formulário de Gerenciar → Documentos de referência…: solte arquivos para enviá-los, edite os campos de um documento, anexe ou remova arquivos, substitua ou retire um documento, marque a lista de verificação do certificado. Um arquivo é lido em segundo plano (o seu texto, o cabeçalho de um IFC): o documento exibe *Lendo os arquivos…* até terminar. Leitores visualizam; editores adicionam e alteram os documentos que adicionaram; proprietários alteram qualquer documento, excluem e editam as pastas e tipos. Se alguém alterou o documento ao mesmo tempo, ele é lido novamente e você refaz a sua alteração.
  - **Um modelo de referência** (um IFC ou `.ifczip` de um consultor, geralmente do tipo *Modelo*) mostra o que o servidor leu dele (o seu esquema, o programa que o gravou, o seu projeto IFC) e, quando a regra IDS do projeto está ativada, as suas contagens **IDS**; **Mostrar o relatório** lista cada especificação reprovada com os seus elementos. **Abrir no visualizador** abre-o no 3D do navegador, somente leitura, como um projeto próprio: cada elemento como o arquivo o traz. **Abrir com o projeto** abre o último commit do projeto como somente leitura e vincula o modelo a ele (um vínculo somente leitura, desenhado nas vistas e em 3D: veja [Vínculos](import-export.md#links)). Nada volta ao servidor; Salvar mantém uma cópia neste computador. Uma faixa no canto inferior esquerdo nomeia o modelo e abre o seu relatório IDS ao lado do 3D; × fecha a faixa.
- **Submissões**: a fila, com as pendentes primeiro (**Mostrar** escolhe as demais: aprovadas, rejeitadas, retiradas, todas). **Enviar arquivos…** (editores e proprietários) coloca desenhos e modelos de outro programa na fila, como são as próprias emissões do Lapin: **Escolher arquivos…** seleciona PDFs, DXFs e IFCs deste computador, depois a **Revisão** (P01, C01…), o **Contêiner** (Shared ou Published) e o seu **Status** (S1–S7, ou A1–A9, B1–B9, CR), o **Número da emissão** (vazio para o próximo) e uma **Nota**; **Submeter para aprovação** os envia. Os arquivos mantêm os seus nomes. A emissão em que se transformam aponta para o último commit do projeto no servidor, portanto um projeto precisa ter ao menos um salvamento no servidor antes. Eles passam pelas mesmas verificações (as pranchas de um PDF ou DXF, o nome de cada arquivo contra a regra de nomenclatura, os IFCs contra os arquivos IDS do projeto, não o próprio modelo do projeto) e pelo mesmo portão (gate) e aprovação; a fila os marca como **Arquivos do disco**. Clique em uma submissão para ver o seu commit, documentos, arquivos e **portão**: as observações abertas que a bloqueiam. Uma observação vinculada a um documento usa um link de referência `lapin-document:<nome do documento>`, que o próprio Lapin define: uma observação criada com uma prancha à frente fica vinculada ao documento dessa prancha, e a caixa de diálogo de observações mostra, adiciona e remove os documentos de uma observação (veja [Observações](cde.md)); Sincronizar observações envia os vínculos para o servidor. Sem documentos, toda observação aberta de prioridade Crítica a bloqueia. Clique em uma observação do portão para abri-la em Observações do modelo (no projeto aberto aqui, após Sincronizar observações).
  - **Aprovar** (com uma nota opcional) cria o marco de emissão; as observações resolvidas vinculadas à submissão são fechadas. Enquanto o portão falhar, apenas um proprietário aprova, marcando **Aprovar apesar dos problemas abertos** e escrevendo uma nota: a exceção e a sua nota ficam registradas.
  - **Rejeitar** exige o motivo.
  - **Retirar** pertence ao autor.
  - O que o seu papel e as regras do projeto não permitem aparece esmaecido; o autor não aprova a própria submissão (a menos que seja o único proprietário do projeto).
- **Diferenças de entrega** (Handover diff): escolha duas revisões emitidas e clique em **Comparar**: os documentos adicionados, removidos, alterados (outro arquivo) e inalterados entre elas, e quantas partes do modelo mudaram. **Exportar para XLSX** grava o relatório de entrega com essa diferença.
- **Informações do projeto** (quando o servidor as guarda; veja [Informações do projeto](#informações-do-projeto) abaixo).
- **Registro** (quando o servidor verifica documentos): o registro de documentos do projeto. Proprietários clicam em **Importar um registro (CSV ou XLSX)…**: a primeira linha nomeia as colunas, o código (obrigatório: `code`, `document`, `cod`…), o título, a revisão esperada e qualquer valor que o carimbo deva exibir (`client`, `beneficiar`…). A guia mostra os documentos, quais colunas foram lidas e os **avisos de importação** (uma linha sem código, um código encontrado duas vezes). Importar novamente o substitui; **Excluir** o remove. Membros apenas leem.

**Relatório de entrega (XLSX)** grava uma pasta de trabalho do Excel do projeto aberto aqui: uma planilha **Relatório** (projeto, servidor, quando, por quem, as contagens), **Observações** (número, título, tipo, status, prioridade, atribuído a, prazo, rótulos, datas e autores, comentários), **Comentários**, o **Diário** (toda alteração nas observações no servidor: quem, quando, o valor antigo e o novo) e, a partir da Diferença de entrega, a planilha **Diferenças de entrega**. O próprio Lapin o grava; ele abre no Excel, LibreOffice e Numbers.

## Informações do projeto

O servidor guarda um registro de **informações do projeto** por projeto, com os mesmos campos de **Gerenciar → Informações do projeto…** do Lapin: nome do projeto, número e fase, cliente, terreno e alvará, projetista, responsáveis técnicos que assinam e os parâmetros próprios do projeto. **Guardar no servidor**, **Obter últimas** e **Sincronizar problemas e documentos** sincronizam o registro com o projeto aberto no Lapin, campo a campo: um campo alterado no Lapin vai para o servidor, um campo alterado no servidor vem para o Lapin (um passo de desfazer) e, quando duas pessoas alteram o mesmo campo, vence quem salvou por último. Uma sincronização que traz campos do servidor não cria uma alteração para salvar de novo. Na primeira sincronização, os valores do servidor são mantidos e o Lapin envia apenas os campos que faltam no servidor.

A guia **Informações do projeto** de Publicação (no navegador, e em **Arquivo → Colaborar → Colaborar… → Publicação** no desktop) mostra o registro:

- **Os campos**: leitores visualizam; editores e proprietários alteram e clicam em **Salvar**. Apenas os campos que você alterou são enviados. Se alguém alterou o registro ao mesmo tempo, ele é lido novamente, as suas edições continuam no formulário e você salva novamente. No desktop, o projeto aberto recebe a alteração na hora.
- **Propostas abertas**: valores que o Archicad ([Enviar ao Atrium](archicad.md#enviar-ao-atrium) ou o [script Archicad para Atrium](archicad-to-atrium.md)) ou um modelo IFC enviado ao projeto propõem. Cada alteração mostra o valor atual e o proposto. Proprietários marcam os valores a adotar e clicam em **Aplicar os valores marcados**; proprietários, e quem fez a proposta, podem **Rejeitar**. Uma proposta mais recente da mesma origem substitui a que está aberta.
- **Dos modelos**: o que o Archicad ou os modelos IFC informaram que nenhum campo recebe (uma descrição, palavras-chave, o nome do terreno…), somente leitura.

Os parâmetros próprios do projeto ficam listados; você os altera no Lapin.


Um servidor CDE como cde.lapinbim.com verifica toda prancha em PDF e DXF emitida por uma submissão — que muitas vezes vem de outras ferramentas — assim que é submetida. Apenas **erros** impedem a aprovação; avisos e notas são exibidos.

- **V1**, nomes e revisões: o código do arquivo corresponde à regra de nomenclatura do projeto e está no registro; a sua revisão é a da submissão e a do registro, e não retrocede; o número do desenho e a revisão no carimbo correspondem ao nome do arquivo.
- **V2**, o carimbo: encontrado, com os campos obrigatórios presentes, a revisão, escala e data escritas como tais, a data não está no futuro, e os valores conferem com o que o registro ou as configurações esperam. Uma página sem texto (uma digitalização) não pode ser lida.
- **V3**, uma folha em branco, ou o desenho deslocado para fora da página quando foi impresso.
- **V4**, um marcador provisório (placeholder): uma folha que contém pouco mais do que um X.
- **V5**, a folha de outro projeto: o carimbo nomeia outro projeto, código ou número de projeto, ou há uma palavra-chave de outro projeto na página.

Depois de **Submeter para aprovação**, Gerenciar → Emitir… aguarda as verificações e mostra o que encontraram. Em **Submissões**, uma submissão exibe **Verificações:** e as contagens na fila e, ao abrir, as verificações ao lado das observações do portão e do relatório: cada arquivo, o que está errado com o arquivo inteiro, depois os seus erros, avisos e notas, cada um com a sua página. **página n** mostra a página com cada achado desenhado sobre ela como uma caixa identificada pelo código; aponte para uma caixa para ver o que diz; **−** e **+** aplicam zoom. Um DXF é exibido como a sua página com o carimbo lido pelo servidor, não o desenho em si.

Quando as verificações encontrarem erros, corrija o arquivo e submeta novamente; ou, quando o registro ou as configurações de verificação estiverem errados, corrija-os e clique em **Executar as verificações de novo** (o autor ou um aprovador, enquanto a submissão aguarda): a submissão é verificada novamente com eles. Um proprietário ainda pode aprovar com **Aprovar apesar dos erros** e uma nota, como ocorre com observações abertas.

**Regras → Verificações nos documentos** (proprietários alteram; os demais leem):

- **Regra de nomenclatura**: uma expressão regular à qual o código inteiro deve corresponder, como `(?<project>EL24)-[A-Z]{3}-L2-[A-Z0-9]{2}-[A-Z]{2}-[A-Z]-\d{4}` (o grupo `project` é o campo de projeto do código). **Testar um código** informa na hora se um código corresponde.
- **Código do projeto**, **Número do projeto**, **Nome do projeto**: com o que V5 compara; **Palavras-chave de outro projeto**, uma por linha (o código ou local de um projeto anterior).
- **Valores esperados**: linhas `campo = valor` que o carimbo de toda folha deve mostrar (as colunas do registro prevalecem sobre elas).
- **Uma data no futuro após** tantos dias; **Verificações executadas**: V1 a V5, cada uma ligada ou desligada.
- **Carimbo**: *Encontrado pelos seus rótulos* (padrão: DRAWING NO, TITLE, REVISION, DATE, SCALE, PROJECT e as suas formas em romeno), ou *Descrito aqui*: uma região fixa em um canto da página (o seu tamanho e margens em mm) e os campos, cada um com o seu tipo, os rótulos após os quais é impresso, se é obrigatório, a sua zona na região e os atributos DXF que o fornecem.

**Salvar as configurações das verificações** envia as configurações; um valor que o servidor não aceita é indicado ao lado do campo. Atividade mostra cada execução das verificações com o que foi encontrado.

## IDS no servidor

Um servidor que oferece esse recurso (Atrium Server a partir da W6b, como cde.lapinbim.com) também verifica o modelo de cada submissão contra os **arquivos IDS** do projeto (buildingSMART IDS 1.0, veja [Verificações IDS](ids.md)): a cópia IFC que o Lapin salva com cada commit, e cada arquivo `.ifc` ou `.ifczip` que a submissão emite.

**Publicação → IDS no servidor** lista os arquivos IDS do projeto com o seu título, versão, versões IFC, quantas especificações contêm, quem os enviou e quando. Proprietários clicam em **Adicionar um arquivo IDS…** (um arquivo com o mesmo nome substitui o existente) e no botão de lixeira para excluir; os demais leem. O botão de download baixa uma cópia; o botão de lista abre as especificações do arquivo: a que cada uma se aplica e o que ela exige. Um arquivo que não seja IDS 1.0 é recusado, com todos os problemas encontrados pelo servidor e as respectivas linhas.

Com um projeto aberto (Arquivo → Colaborar → Colaborar…), proprietários também têm **Colocar os ficheiros IDS deste projeto no servidor**: ele lista os arquivos IDS mantidos no projeto (Gerenciar → IDS…), cada um como **Novo** no servidor, **Igual** a um lá existente ou **Alterado** (um arquivo com esse nome no servidor com outro conteúdo). Marque os que deseja enviar e clique em **Copiar os ficheiros marcados**; substituir um arquivo alterado pede confirmação primeiro. Cada arquivo vai por conta própria: um arquivo recusado pelo servidor mostra os seus problemas ao lado, e os demais ainda são enviados. O caminho inverso, **Trazer os ficheiros IDS do servidor para este projeto**, fica em Gerenciar → IDS… (editores e proprietários).

**Regras** tem duas chaves (proprietários alteram): **Os arquivos IDS são executados em cada submissão** e **Uma especificação IDS que falha impede a aprovação** (desligada, uma especificação reprovada gera um aviso, não um erro).

As verificações de uma submissão mostram um grupo **IDS** após os documentos: quantas especificações passam e falham, depois cada arquivo IDS sobre cada modelo, especificação por especificação, **Passa**, **Falha** ou **Ignorada** (escrita para outra versão IFC). Uma especificação reprovada mostra o que exige, os elementos reprovados (GlobalId, classe e nome, o requisito, o que o elemento tem e o que é esperado; os primeiros 50 e quantos mais existem) e **GlobalIds que falham**, com um botão para copiá-los. Notas e avisos informam quando o commit não tem cópia IFC no servidor, ou quando um modelo não pôde ser lido, era grande demais ou levou tempo demais.

Antes de submeter, **Gerenciar → Emitir… → No servidor CDE → Verificar no servidor** (editores e proprietários) salva o projeto no servidor e executa ali os seus arquivos IDS sobre aquele commit, exibindo o mesmo relatório; nada é submetido. É a verificação do próprio servidor, a que conta para a aprovação; os arquivos IDS do próprio projeto (Gerenciar → IDS…) continuam rodando aqui antes de Submeter para aprovação como antes.

## Testes de interferência no servidor

Um servidor com o motor do Lapin (Atrium Server quando a implantação conta com ele) também executa os **testes de interferência** do projeto em cada submissão: os testes configurados no Lapin (Gerenciar → Detecção de interferências: os conjuntos de pesquisa, testes rígidos, de folga e de aberturas com as suas tolerâncias, e os status atribuídos às interferências), executados pelo mesmo motor do desktop, sobre o commit submetido. Nada é configurado no servidor: altere os testes no Lapin e salve no servidor.

As verificações de uma submissão mostram um grupo **Testes de colisão no servidor**: quantas interferências estão abertas, quantas são **novas desde a execução anterior** (a execução da submissão anterior em outro commit) e quantas foram resolvidas, depois cada teste com as suas contagens (um teste desligado exibe **não executado**). **Mostrar as colisões** lista todas, com as novas primeiro: o teste e o número da interferência, o status, ambos os elementos (nome, classe, pavimento e GlobalId) e o quanto se cruzam. O botão ao lado das contagens executa os testes novamente no servidor sobre aquele commit (editores e proprietários); testar um commit dessa forma nunca altera o que a próxima submissão usa como comparação. Na primeira execução do projeto no servidor, toda interferência é nova.

**Regras** tem mais duas linhas quando o servidor oferece esse recurso (proprietários alteram): **Os testes de colisão são executados em cada submissão** e **As novas colisões rígidas param a aprovação** com **Novas colisões rígidas permitidas** (0 por padrão). Ligada, uma submissão com mais novas interferências rígidas (de testes rígidos e de aberturas, novas ou ativas: não aquelas já revisadas ou aprovadas no Lapin) do que o permitido falha no portão de publicação, assim como uma especificação IDS reprovada; um proprietário ainda pode aprovar com uma nota. Se o motor do servidor não puder executar, as verificações informam como um aviso: isso nunca bloqueia uma submissão.

## Estudo solar no servidor

Quando o servidor oferece esse recurso (a implantação inclui o módulo urbano do Lapin e uma licença para ele), **Publicação → Estudo solar** executa um estudo solar no último commit do projeto: escolha o **Dia** (o próximo solstício de inverno por padrão) e as **Horas** (locais, `9, 12, 15` ou `9:30, 14`), e clique em **Executar o estudo de insolação** (editores e proprietários). O servidor calcula as sombras no solo a cada hora no local do projeto (o seu georreferenciamento, Gerenciar → Localização; o local padrão do Lapin quando não há nenhum, o que o estudo informa) e as mostra como uma imagem, com as sombras de cada hora preenchidas do claro ao escuro, acompanhadas de uma tabela para cada hora: altura e direção do sol (azimute a partir do norte) e área das sombras. Os estudos gerados ficam listados, dos mais recentes para os mais antigos; pedir novamente o mesmo dia e horas no mesmo commit substitui o estudo anterior. A licença é do servidor: todos os membros do projeto os veem.

## Tokens de acesso e clientes de IA

Um cliente de IA (Claude Code, Claude Desktop ou outro cliente do Model Context Protocol) pode trabalhar nos projetos do servidor por você: ler os documentos de referência e o texto dos seus arquivos, o registro, os contêineres, as submissões e as observações e, quando você permitir escrita, adicionar e preencher documentos de referência e comentar em observações. Ele entra **pelo endereço do servidor**, por meio de uma página de login do servidor no seu navegador (conectores do claude.ai e outros clientes que fazem login por conta própria), ou com um **token de acesso** que você cria (Claude Code, scripts); ele passa então a ter o papel da sua conta em cada projeto, nada mais. Aprovar e rejeitar submissões, substituir, retirar ou excluir documentos e alterar regras ou membros permanecem restritos às pessoas.

**Tokens de acesso…** (ao lado de **Alterar palavra-passe…**, na tela inicial no navegador, e em **Arquivo → Colaborar → Colaborar…** no desktop, conectado ao servidor) lista os seus tokens: nome, escopo, data de expiração e quando foram usados pela última vez. Aparece quando o servidor oferece tokens de acesso.

Para conectar um cliente:

1. Digite um nome para o cliente (*Claude Code no notebook do escritório*: ele aparece na atividade do projeto ao lado do que o cliente alterou), escolha **Somente leitura** ou **Leitura e escrita**, escolha a validade do token (30 dias a um ano; 90 dias por padrão) e clique em **Criar um token**.
2. O token é exibido **uma única vez**. Copie-o com o botão ao lado; ele não poderá ser mostrado novamente (se perdê-lo, revogue-o e crie outro).
3. Cole-o **apenas na configuração do cliente de IA**: nunca em um chat, um documento, um e-mail ou um projeto. Quem estiver com ele atua no servidor como você até que expire ou você o revogue. Para o Claude Code, o painel mostra o comando a executar, já com o token:

   ```sh
   claude mcp add --transport http atrium https://cde.lapinbim.com/mcp --header "Authorization: Bearer <token>"
   ```

O botão de lixeira **revoga** um token: os clientes que o usam param imediatamente. Alterar a sua senha, ou um administrador desativar a sua conta, também revoga todos os seus tokens.

### Conectando um aplicativo pelo endereço do servidor

Clientes que fazem login por conta própria (conectores personalizados do claude.ai, outros clientes MCP que seguem o mesmo fluxo de login) não precisam de token: informe a eles o endereço MCP do servidor, `https://cde.lapinbim.com/mcp` (a lista **Aplicativos conectados** o mostra com um botão de copiar). No claude.ai: Settings → Connectors → **Add custom connector**, cole o endereço e conecte.

1. O cliente abre a **página de login do servidor** no seu navegador. Confira se a barra de endereços mostra o seu servidor (`cde.lapinbim.com`) e entre com o seu e-mail e senha. A senha vai apenas para o servidor, nunca para o aplicativo.
2. A **página de consentimento** mostra o nome do aplicativo, o site para onde o navegador retorna em seguida (`claude.ai` para o claude.ai), a sua conta e o que o aplicativo pode fazer: **ler** os documentos de referência dos projetos, registro, contêineres, submissões e observações e, se solicitar, **alterar** (adicionar e preencher documentos de referência, comentar em observações). Um aplicativo que se registrou sozinho vem identificado: o nome dele é o que ele próprio declara, portanto prossiga apenas se tiver iniciado isso a partir de um aplicativo em que confia. Um aplicativo rodando neste computador também exibe um aviso.
3. Clique em **Permitir**, **Permitir apenas leitura** (ele não poderá alterar nada) ou **Negar**. O seu navegador volta para o aplicativo, que agora está conectado.

**Aplicativos conectados** (em **Tokens de acesso…**, quando o servidor oferece esse recurso) lista os aplicativos que você conectou: o nome, o site de retorno, o acesso concedido, quando conectou e quando foi usado pela última vez. O botão de lixeira **revoga** um aplicativo: ele para imediatamente e só volta a funcionar se você conectá-lo de novo. Alterar a sua senha, ou um administrador desativar a sua conta, também revoga todos os seus aplicativos. Um aplicativo sem uso por 30 dias precisa fazer login novamente.

O que o cliente altera aparece na **Atividade** do projeto como qualquer outra alteração, marcado como feito via MCP com o nome do token ou do aplicativo.

Tudo o que um cliente lê é enviado ao provedor do modelo dele: o texto dos documentos e as pessoas nomeadas em certidões, matrículas de imóveis e contratos. Use um cliente para o qual o seu escritório possa enviar esses dados, dê ao token permissão **Somente leitura** (ao aplicativo **Permitir apenas leitura**) a menos que ele precise escrever, e revogue-o quando o trabalho terminar. Para desenvolvedores, as ferramentas e um exemplo estão em docs/mcp.md.

## Administração

Um administrador do servidor vê **Administração** (na tela inicial no navegador; **Arquivo → Colaborar → Colaborar… → Administração…** no desktop):

- **Contas**: todas as contas com os respectivos projetos. **Criar conta** cria uma a partir de um endereço de e-mail e um nome; o servidor gera a senha inicial e a exibe **uma vez**: copie-a e entregue-a à pessoa. **Desativar** encerra as sessões da pessoa e recusa novos logins (os seus projetos, salvamentos e observações permanecem); **Ativar** libera novamente. O botão de chave define uma nova senha, mostrada uma única vez. **Administrador** concede ou retira a administração (você não pode retirar a sua própria, nem desativar a si mesmo).
- **Novo projeto**: um projeto criado no servidor, com você como proprietário. Abra a página dele para adicionar os membros.
- **Caixa de saída de e-mail**: os e-mails que o servidor gera (uma submissão aos aprovadores, a aprovação ou rejeição ao autor, uma observação ao novo responsável), com o seu status. O envio fica desligado até o administrador do servidor configurar o SMTP; até lá os e-mails aguardam na caixa de saída, e nada é perdido.

O navegador não guarda nada das senhas: elas são exibidas uma vez e desaparecem.
