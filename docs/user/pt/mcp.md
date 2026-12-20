---
title: Conectar um agente de IA
order: 129
summary: Deixe um agente de IA (Claude Code, Claude Desktop, Gemini CLI, OpenCode com um modelo local, ou qualquer cliente MCP) trabalhar no Lapin que você tem aberto: ? → Conectar um agente de IA fornece os comandos para copiar; as edições aparecem na hora e cada uma é um passo de desfazer.
---

Um agente de IA pode controlar o Lapin que você tem aberto, por meio dos mesmos comandos da interface. Ele lê o modelo, adiciona e altera elementos, solicita quantidades e desenhos, redige documentos e salva. O que ele faz aparece na janela imediatamente, e **cada uma das suas edições é um passo de desfazer**, de modo que Ctrl+Z a reverte como qualquer coisa que você mesmo tenha feito.

A conexão usa o Model Context Protocol (MCP), a forma padrão de clientes de IA conversarem com programas, através de um pequeno script que acompanha o Lapin. Funciona **apenas com o aplicativo desktop**: a versão de navegador do Lapin não tem um motor no seu computador que um agente possa alcançar.

## O que você precisa

- O aplicativo desktop do Lapin, **aberto** enquanto o agente trabalha. Com vários Lapins abertos, o agente informa quais estão abertos e você indica um (veja abaixo).
- **Node.js 22 ou mais recente** no computador (nodejs.org). O Lapin não o instala. Em um terminal, `node --version` mostra o que você tem.
- Um cliente de IA que execute servidores MCP no seu computador: Claude Code, Claude Desktop, Gemini CLI ou outro.

## Conectar a partir do aplicativo instalado

1. Abra **? → Conectar um agente de IA…**, ou **Arquivo → Conectar um agente de IA…** (a mesma janela).
2. A janela verifica se há Node.js no seu computador e informa: **Node 22.x encontrado**, **Node X encontrado, 22 ou mais recente necessário** ou **Node não encontrado** com o endereço para obtê-lo (nodejs.org, com um botão que copia o link). A verificação nunca bloqueia nada: os comandos abaixo permanecem disponíveis de qualquer maneira.
3. Ela mostra onde o script está no seu Lapin instalado e um comando para cada tipo de cliente, com um botão **Copiar**.
4. **Claude Code**: copie o comando e execute-o em um terminal. Ele se parece com

   ```sh
   claude mcp add lapin -- node "/Applications/Lapin.app/Contents/Resources/resources/lapin-mcp.mjs"
   ```

   com o seu próprio caminho (ele tem aspas porque um caminho pode conter espaços).
5. **Claude Desktop, Gemini CLI e outros clientes com uma configuração `mcpServers`**: copie o JSON para o arquivo de configurações do cliente e reinicie o cliente.

   ```json
   {
     "mcpServers": {
       "lapin": { "command": "node", "args": ["<o caminho mostrado na janela>"] }
     }
   }
   ```

   O Claude Desktop lê `claude_desktop_config.json` (Settings → Developer → Edit Config o abre); o Gemini CLI lê `settings.json` na pasta `.gemini`. Se o arquivo já tiver `mcpServers`, adicione `lapin` ao lado dos outros.
6. **OpenCode e um modelo local** (Ollama, LM Studio): copie o comando do OpenCode e execute-o em um terminal. Ele adiciona o mesmo script com o **perfil pequeno**, feito para modelos que rodam no seu próprio computador (veja *Um modelo local* abaixo):

   ```sh
   opencode mcp add lapin -- node "<o caminho mostrado na janela>" --profile small
   ```
7. Qualquer outro cliente que inicie um servidor MCP stdio recebe as mesmas duas partes: o comando `node` e o caminho do script como argumento.

Depois, pergunte ao agente sobre o seu modelo, por exemplo "liste as paredes do pavimento térreo". Um modelo grande começa com `lapin_info`, que lhe informa o produto, os seus módulos e cada comando com os seus argumentos; um pequeno pesquisa (`lapin_find`) e lê a visão geral do projeto (`lapin_overview`), que cabe em muito menos espaço.

## Um modelo local (Ollama, LM Studio, OpenCode)

Um agente não precisa estar na nuvem. O OpenCode roda no seu computador e encontra os modelos do **Ollama** e do **LM Studio** por conta própria; assim, com um deles em execução, um modelo de 14 a 32 bilhões de parâmetros pode trabalhar no seu Lapin sem que nada saia do computador. Modelos que chamam bem ferramentas, como o Qwen3-Coder, são os ideais para testar; abaixo de cerca de 7 bilhões as chamadas tornam-se pouco confiáveis.

Um modelo pequeno tem pouco espaço de leitura, portanto a ponte tem um **perfil pequeno** (`--profile small`, ou `LAPIN_MCP_PROFILE=small` no ambiente do script):

- 26 ferramentas, cada uma descrita em uma linha, em vez de toda a lista de comandos: o modelo *pesquisa* o que precisa (`lapin_find`, `lapin_describe`), lê o projeto em poucas linhas (`lapin_overview`, `lapin_elements`, `lapin_pick`) e obtém cada número do motor (`lapin_aggregate`), nunca das suas próprias somas.
- Uma ferramenta própria para as edições comuns: paredes, portas, janelas, lajes, pilares, vigas, ambientes, pavimentos, renomear, excluir, mover, copiar para pavimentos e tipo de parede. Todo o restante passa por `lapin_execute`, com o comando encontrado pela pesquisa.
- Uma chamada com falha informa o que estava errado e o que existe ("There is no storey G1. The storeys there are: Ground floor …"), para que o modelo possa tentar novamente da forma certa.

Dê ao Ollama um contexto de **pelo menos 16.000 tokens** (inicie-o com `OLLAMA_CONTEXT_LENGTH=16384`); com o seu padrão curto o modelo esquece o início da conversa. Um modelo pequeno ainda tenta adivinhar às vezes: observe o que ele fez e desfaça o que não quiser.

## Conectar a partir da pasta do código-fonte

Se você executa o Lapin a partir do código-fonte (`pnpm dev`), use o script do repositório em vez disso, o mesmo que o aplicativo carrega:

```sh
claude mcp add lapin -- node /path/to/lapin-pro/scripts/lapin-mcp.mjs
```

O script do aplicativo é uma cópia deste, feita quando o aplicativo é compilado, portanto ambos se comportam sempre da mesma forma.

## O que o agente recebe

| Ferramenta | O que faz |
|---|---|
| `lapin_find`, `lapin_describe`, `lapin_related` | Pesquisa os comandos pelo que você deseja fazer e depois lê um: os seus argumentos, um exemplo e quais comandos criam o que ele precisa. |
| `lapin_overview`, `lapin_elements`, `lapin_aggregate` | O projeto em poucas linhas (pavimentos com IDs, elementos por classe, tipos); uma página de elementos escolhidos por classe, pavimento, tipo ou condições; contagens, somas e médias calculadas pelo motor. |
| `lapin_neighbors`, `lapin_path`, `lapin_pick` | A que um elemento está ligado, como dois elementos estão ligados e elementos encontrados por palavras ("a porta no primeiro pavimento"). |
| `lapin_info` | O produto, os seus módulos, cada comando com os argumentos que lê, as consultas e as classes com os seus campos. O agente chama-o primeiro. |
| `lapin_model` | Os elementos (id, classe, nome, pavimento, atributos), opcionalmente apenas algumas classes. |
| `lapin_execute` | Um comando, por exemplo `architecture.addWall`. Comprimentos estão em metros. |
| `lapin_query` | Uma pergunta que nada altera: um desenho, uma tabela, a cota do terreno em um ponto, do que um elemento é construído. |
| `lapin_quantities` | As quantidades de um elemento. |
| `lapin_documents`, `lapin_document_export` | Os documentos escritos do projeto, e um gravado em DOCX, ODT ou PDF em um caminho do seu computador. |
| `lapin_export_jg` | O modelo analítico como JSON de intercâmbio do JG Structures, com o relatório das suas verificações. |
| `lapin_undo`, `lapin_redo` | Um passo para trás ou para frente. |
| `lapin_save` | Salvar o projeto. |

A lista completa, com os detalhes de cada uma, está em `docs/mcp.md` do código-fonte.

## Uma casa a partir de um desenho (skill do Claude Code)

O código-fonte do Lapin traz uma **skill do Claude Code**, *plan-to-shell*, que transforma o desenho da planta de uma casa (um PNG ou JPG, um PDF, a foto de um esboço) em um modelo no Lapin que você tem aberto, por meio do [Shell](shell.md). O Claude lê a planta e a sua escala (uma cota escrita, nunca uma adivinhada), mostra o que entendeu em uma tabela (eixos, pavimentos, cada ambiente com a sua área, o hall, a escada, os limites abertos e envidraçados) e **aguarda você confirmar ou corrigir**. Em seguida, escreve um notebook e o executa: você acompanha o shell na janela passo a passo (o corpo, as linhas, os ambientes, as paredes entre eles, o pavimento superior, o estilo), a casa é construída como um único grupo, e o Claude compara-a com o desenho ambiente por ambiente, lista as diferenças e propõe correções, que só aplica quando você as escolhe.

Para usá-la de qualquer pasta:

1. Copie a pasta `.claude/skills/plan-to-shell` do código-fonte do Lapin ([no GitHub](https://github.com/Ciuntuc-BIM-Studio/lapin/tree/main/.claude/skills/plan-to-shell)) para `~/.claude/skills/` (no Windows `%USERPROFILE%\.claude\skills\`), de modo que você tenha `~/.claude/skills/plan-to-shell/SKILL.md`.
2. Tenha Python 3.11 ou mais recente no computador (`python3 --version`). A skill usa o pacote `lapinbim` que vem dentro do aplicativo instalado; no macOS ela o encontra por conta própria, em outros sistemas o Claude pergunta pela pasta: a pasta `python` ao lado do caminho do script que **? → Conectar um agente de IA** mostra.
3. Abra o Lapin com um projeto novo (**Arquivo → Novo**) e, opcionalmente, conecte-o como acima para que o Claude também possa ler o modelo via MCP.
4. No Claude Code, forneça o desenho e peça: *"modele esta casa no Lapin a partir desta planta"*, *"model this house in Lapin from this plan"*, *"fă casa din planul ăsta"*. A skill inicia-se sozinha com palavras como planta, desenho, esboço, shell; você também pode chamá-la pelo nome, `/plan-to-shell`.

O notebook que ela escreve fica salvo nos seus scripts (painel Script → **Meus**): altere um número na primeira célula e clique em **Executar tudo**, e a casa acompanha com os mesmos IDs. Clique duas vezes na casa para alterá-la no modo de edição do shell; **Explodir** transforma-a em elementos comuns. A skill exige um Lapin recente o bastante para ter **Adicionar pavimento acima** no shell; com um mais antigo ela avisa.

## Vários Lapins abertos

Com um Lapin aberto, o script encontra-o sozinho. Com vários, a resposta do agente lista-os; para escolher um, defina uma variável de ambiente para o script: `LAPIN_PROJECT` (parte do nome ou caminho do projeto) ou `LAPIN_PORT`. No Claude Code:

```sh
claude mcp add lapin -e LAPIN_PROJECT=House -- node "<caminho>"
```

Em uma configuração `mcpServers`, adicione `"env": { "LAPIN_PROJECT": "House" }` ao lado de `command` e `args`.

## Bom saber

- O agente só alcança o Lapin **no seu próprio computador**: o motor escuta em 127.0.0.1 e nada é enviado para lugar algum pelo script. O que o próprio cliente de IA envia ao seu provedor é questão desse cliente, portanto leia os seus termos antes de deixá-lo ver um projeto confidencial.
- Um agente pode cometer erros. Observe o que ele fez e desfaça qualquer passo que não desejar.
- Isso é separado do **endereço MCP do servidor CDE**, que permite que um cliente de IA acesse os documentos e emissões de um projeto no Atrium Server, sem nenhum Lapin aberto. Esse é configurado em [Trabalhar em um servidor CDE](cde-server.md).

Para usar um notebook Python em vez de um agente, veja [Notebooks Jupyter](python.md#jupyter-notebooks): o mesmo Lapin pode ser controlado por ambos ao mesmo tempo.
