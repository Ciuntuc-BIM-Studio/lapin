---
title: Do Archicad para o CDE
order: 128
summary: Envie o modelo aberto no Archicad para o seu projeto no CDE como um documento de referência com um único comando, sem o Lapin aberto, usando o Tapir e um token de acesso pessoal.
---

Se o seu escritório projeta no Archicad e mantém os seus documentos em um servidor CDE (Atrium Server, como cde.lapinbim.com), um pequeno script pode salvar o modelo aberto como um arquivo IFC e adicioná-lo a um projeto como um **documento de referência do tipo Modelo**, direto do terminal, com o Lapin fechado. O script é `scripts/archicad-to-atrium.mjs` no repositório do Lapin. Ele precisa apenas do Node 22 e nada mais (nenhum pacote adicional).

Com o Lapin aberto, o outro caminho é **Arquivo → Archicad → Receber…**, depois **Guardar no servidor**; esta página trata do caso em que você quer apenas colocar o arquivo no CDE.

## Configuração inicial (uma vez)

1. **Instale o Tapir** no Archicad: baixe o complemento para a sua versão do Archicad em [Lançamentos do Tapir](https://github.com/ENZYME-APD/tapir-archicad-automation/releases) (licença MIT), coloque-o na pasta de complementos do Archicad e reinicie o Archicad. O script precisa do **Tapir 2.0 ou mais recente**; se for mais antigo, ele avisa.
2. **Crie um token de acesso** no CDE: entre no servidor, abra **Tokens de acesso**, **Novo token**, dê um nome a ele, selecione o escopo **leitura+escrita** e uma validade, e copie o token quando ele for exibido (ele só é mostrado uma vez).
3. **Coloque o token no seu ambiente**, nunca na linha de comando, em um projeto ou em um chat:

   ```sh
   export ATRIUM_TOKEN=atrium_pat_…
   ```

   No Windows PowerShell: `$env:ATRIUM_TOKEN = "atrium_pat_…"`. O token expira na data de validade, e você pode revogá-lo a qualquer momento no mesmo painel.

## Execução

Abra o projeto no Archicad e, na pasta do Lapin, execute:

```sh
node scripts/archicad-to-atrium.mjs --project <id do projeto>
```

Ele encontra o Archicad em execução (portas 19723–19744), salva o IFC em um arquivo temporário com o tradutor de exportação que a própria caixa de diálogo Salvar do Archicad usaria, envia-o para o servidor e imprime o que foi adicionado: o tamanho do arquivo e o SHA-256, o id do documento e a sua pasta. O arquivo temporário é removido em seguida. Sem `--project`, ele usa o seu único projeto ou lista os disponíveis.

| Opção | O que faz |
|---|---|
| `--server <url>` | O endereço do CDE; `https://cde.lapinbim.com` por padrão. Para um servidor no seu próprio computador, `http://127.0.0.1:5280`. |
| `--project <id>` | O projeto; quando omitido e você tiver vários, o script os lista. |
| `--title`, `--discipline`, `--phase`, `--folder` | Os campos do documento. Por padrão, a pasta é a pasta do tipo Modelo. |
| `--port <n>` | Qual instância do Archicad usar, quando várias estiverem abertas; `--list-instances` mostra todas com os nomes dos respectivos projetos. |
| `--translator <name>` | Um tradutor de exportação IFC pelo nome; `--list-translators` mostra os disponíveis. `--elements` escolhe então o que é exportado. |
| `--ifczip` | Salva um `.ifczip` compactado (gravado pelo Archicad), bem menor. |
| `--out <file>` | Mantém o IFC nesse caminho. |
| `--no-project-info` | Não propõe as Informações do Projeto do Archicad (veja abaixo). |
| `--dry-run` | Exporta o arquivo e para; nada é enviado ao servidor. |

Códigos de saída: 0 concluído, 1 falhou, 2 uso incorreto, 3 Archicad ou Tapir, 4 servidor (token, permissões, recusa).

Depois do modelo, o script lê as **Informações do Projeto** do Archicad e as propõe às informações do projeto no servidor (a ferramenta MCP `cde_project_info_propose`, origem Archicad, indicando o documento recém-adicionado). Ele imprime o número da proposta e quantas alterações ela contém, ou informa que nada difere. Um proprietário aplica a proposta na guia **Publicação → Informações do projeto** do CDE; nada muda no servidor até lá. Se o Archicad estiver com uma caixa de diálogo aberta, ou se o servidor for anterior a esse recurso, o script avisa e o modelo permanece adicionado. `--no-project-info` pula essa etapa.

## Bom saber

- O script apenas **lê** do Archicad e salva um arquivo na pasta temporária. Ele não salva, altera nem fecha o seu projeto.
- O Archicad responde `"ongoing user input"` enquanto um comando ou uma caixa de diálogo está aberta; o script aguarda até ficar livre.
- O **modo demo** do Archicad exporta o modelo normalmente. Um tradutor especificado pelo nome pode ser recusado (a exportação exibe então `"Failed to save the project as IFC"`); omita `--translator` para usar o padrão do Archicad.
- Um arquivo de até 12 MiB vai dentro da própria chamada; um arquivo maior passa pelo envio retomável do servidor, em partes, e continua de onde parou quando executado novamente.
- O token é enviado apenas para o endereço MCP do servidor; o script nunca o grava em disco.

## A partir da paleta Python do Archicad

O script é um programa de linha de comando. Se a sua paleta Python executa um Python comum, ela pode iniciá-lo com `subprocess.run(["node", "scripts/archicad-to-atrium.mjs", "--project", "<id>"], env={**os.environ, "ATRIUM_TOKEN": token})`, obtendo o token do ambiente. Não testamos isso a partir da paleta, portanto execute-o pelo terminal se não funcionar por lá.
