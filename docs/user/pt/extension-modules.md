---
title: Módulos de extensão
order: 126.5
summary: Instale um módulo de extensão a partir do Lapin Extensions no aplicativo de desktop: o que ele pode fazer, a sua licença e o acordo de licença, o reinício, desativar, atualizar e desinstalar, e por que o Lapin pode recusar carregar um módulo.
---

## O que é um módulo de extensão

Um **módulo de extensão** adiciona ferramentas ao próprio Lapin, não apenas conteúdo às suas bibliotecas: guias e botões na faixa de opções, vistas, caixas de diálogo e comandos, com o código por trás deles. Um módulo tem uma parte de motor (código .NET compilado), uma parte de interface (um plug-in) ou ambas. Pacotes de conteúdo (mobiliário, tipos, hachuras…) são apenas lidos pelo Lapin; um módulo **executa código**.

Um módulo pode, portanto, fazer no seu computador **tudo o que você pode fazer**: ler e alterar os seus arquivos, usar a rede, iniciar programas. O Lapin informa isso sempre que mostra um módulo: **Executa código com acesso total**. É por isso que os módulos são tratados de forma diferente de todo o resto no catálogo:

- apenas autores listados pelo mantenedor do catálogo podem publicar um módulo, e o seu **código-fonte completo** é lido por um revisor e aprovado antes de ser listado;
- o catálogo **recompila o pacote a partir desse código-fonte** e só o lista se o resultado for idêntico, byte a byte, ao pacote submetido;
- o catálogo **assina-o**, e o Lapin verifica a assinatura e **todos os arquivos** de um módulo instalado sempre que inicia.

Os módulos funcionam **apenas no aplicativo de desktop**. O Lapin no navegador mostra-os no catálogo, mas não oferece **Instalar**.

## Antes de instalar

Abra **Arquivo → Extensões…**, encontre o módulo em **Explorar** e clique nele. Os seus detalhes indicam, além do autor, da licença e das versões do Lapin com que funciona:

- que *um módulo de extensão executa código com tudo o que você pode fazer neste computador*, que o Lapin Extensions reviu o seu código-fonte e o assinou, e que é exclusivo para desktop;
- **Pede permissão para**: o que faz com esse acesso, conforme declarado pelo autor (alterar o projeto aberto, aceder à internet…);
- o que contém, quando o autor o lista.

A sua página na loja, [store.lapinbim.com](https://store.lapinbim.com), explica o mesmo com mais detalhe, os módulos do Lapin de que necessita (uma edição sem eles não consegue carregá-lo), o commit do código-fonte a partir do qual o pacote foi compilado, o texto da licença e o seu **acordo de licença**. Baixar o arquivo por lá pede primeiro que aceite esse acordo; você não precisa do arquivo, o Lapin baixa-o por você.

## Instalar

1. Clique em **Instalar**. O Lapin baixa o pacote e verifica o seu tamanho, o seu SHA-256 e a assinatura do catálogo; um arquivo alterado pelo caminho é recusado e nada é instalado.
2. O Lapin exibe **Executa código com acesso total** com a licença do módulo: **OK** prossegue, **Cancelar** interrompe.
3. Quando o módulo tem um **acordo de licença**, o Lapin mostra-o em seguida, com a sua versão: aceite-o para instalar. Se cancelar qualquer um deles, o módulo não é instalado (*Não instalado: os termos não foram aceitos.*).
4. **Instaladas** passa então a listá-lo com *Carrega quando o Lapin reiniciar.*, e o topo da lista informa *As alterações aos módulos de extensão entram em vigor quando o Lapin reiniciar.* Clique em **Reiniciar agora**: o Lapin salva o seu trabalho (ou pergunta), fecha e abre novamente.

Após reiniciar, as ferramentas do módulo ficam onde o autor as colocou (um grupo próprio em uma guia da faixa de opções, um painel, uma caixa de diálogo). O Lapin guarda a versão do acordo que você aceitou; uma atualização cujo acordo tenha uma nova versão pergunta novamente.

## Instaladas: ativar, desativar, atualizar, desinstalar

Cada módulo em **Instaladas** mostra **Executa código com acesso total**, um interruptor **Ativado** e o que esta inicialização fez com ele. Cada alteração entra em vigor na próxima inicialização, e **Reiniciar agora** aparece assim que há alguma pendente:

- **Ativado** desligado: *Desativa quando o Lapin reiniciar.*, depois *Desativado.* O módulo permanece instalado e não é carregado. Ligue-o novamente da mesma forma.
- **Atualizar**, quando o catálogo tem uma versão mais recente: a nova versão é baixada e verificada ao lado da que está em execução (*A nova versão carrega quando o Lapin reiniciar:* com o número dela); a antiga é removida na inicialização seguinte.
- **Desinstalar**: *Removido quando o Lapin reiniciar.* Os seus arquivos são apagados na próxima inicialização, antes de qualquer coisa ser carregada.

Um projeto em que usou um módulo continua a abrir sem ele, em uma edição que não o tenha ou depois de o desinstalar: o Lapin mantém tal como está o que o módulo criou no projeto e grava-o de volta sem alterações, para que nada se perca quando o módulo voltar a ser instalado.

## Quando o Lapin não carrega um módulo

O Lapin verifica cada módulo instalado a cada inicialização, e qualquer um que falhe uma verificação não é carregado: o Lapin inicia sem ele e **Instaladas** indica *Não carregado:* com o motivo. Os motivos habituais:

| O que indica | O que fazer |
|---|---|
| um arquivo dele *foi alterado*, ou *está em falta* | instale-o novamente (desinstalar, reiniciar, instalar) |
| ele *precisa* de um módulo *que esta edição não tem* | use uma edição do Lapin com esse módulo (Planejamento e Orçamento, para um módulo de planejamento) |
| foi feito para um Lapin mais recente | atualize o Lapin (Ajuda → Verificar atualizações) |
| *Não pôde ser carregado* ou *Não pôde iniciar*, com um erro | foi compilado para uma versão do motor do Lapin que mudou: aguarde a sua atualização ou avise o autor |

Quando a parte de interface não pode correr (precisa de um Lapin mais recente ou falha ao carregar), o Lapin inicia sem essa parte, informa *Extensões: as suas interfaces não foram carregadas:* com os nomes delas, e **Instaladas** mostra *A sua interface foi deixada de fora:* com o motivo.

Uma versão retirada pelo Lapin Extensions após a publicação deixa de ser oferecida no catálogo, e o Lapin não a instala. O Lapin lê a lista de versões retiradas junto com o catálogo, verifica se o Lapin Extensions a assinou e guarda-a neste computador, pelo que também se aplica offline. Um módulo de extensão retirado indica *Retirado pelo Lapin Extensions; será desativado quando o Lapin reiniciar:* com o motivo e, a partir da inicialização seguinte, *Retirado pelo Lapin Extensions:* (deixa de ser carregado). Um pacote de conteúdo retirado permanece instalado e informa isso com o motivo.

Se abrir um projeto que contenha dados de uma extensão que não tem instalada (ou que desativou), o Lapin avisa uma vez: *Este projeto usa … (extensão), que não está instalada. Os seus dados são mantidos intactos.* Os seus dados permanecem no projeto e são salvos novamente como estavam; **Abrir Extensões** leva você ao catálogo (ou a **Instaladas**, quando apenas a desativou) para instalá-la ou ativá-la. Feche o aviso com ✕.

Veja também [Extensões](extensions.md) para o catálogo, pacotes de conteúdo, scripts e extensões pagas.
