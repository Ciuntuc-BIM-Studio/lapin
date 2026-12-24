---
title: Enviar para o Twinmotion ou o D5
order: 110.5
summary: Uma cena do Twinmotion ou do D5 Render acompanha o modelo: o Lapin regrava um arquivo a cada salvamento, e o renderizador o recarrega com um clique, mantendo seus materiais.
---

**Arquivo → Exportar → Enviar para o renderizador…** grava o modelo em um arquivo que um renderizador lê, e mantém esse arquivo atualizado. Cada vez que você salva o projeto, o Lapin grava o arquivo de novo no mesmo lugar, com o mesmo nome. No renderizador você aperta um botão para recarregá-lo, e o que você preparou lá (materiais, plantas, pessoas, luzes) fica.

- O **Twinmotion** lê um arquivo GLB. Funciona com o Lapin como está.
- O **D5 Render** lê um arquivo FBX, que o Lapin grava pela **extensão FBX** gratuita. Sem ela, o D5 fica cinza na caixa de diálogo; **Instalar da loja** abre a extensão em Arquivo → Extensões…, e depois você envia para o D5 de novo.
- O **Godot** grava o mesmo GLB e, ao lado, o visualizador próprio do Lapin para o motor gratuito Godot, que recarrega o modelo sozinho a cada salvamento (veja [Enviar para o Godot](#enviar-para-o-godot) abaixo).
- **Outro (GLB)** grava o mesmo GLB para qualquer outro programa que recarregue um arquivo (Blender, um visualizador web).

Enviar para o renderizador funciona só no aplicativo de desktop: o navegador não tem um arquivo que possa manter atualizado. No navegador, use **Exportar 3D…** (veja [Importação e exportação](import-export.md)).

![Enviar para o renderizador, com o Twinmotion escolhido](shots/send-to-renderer.webp)

## Enviar o modelo

1. Salve o projeto uma vez, para que o arquivo tenha uma pasta. Por padrão ele vai ao lado do projeto, como *Casa.render.glb* para *Casa.lapin*; **Escolher…** o coloca em outro lugar.
2. Escolha o **Renderizador**.
3. Escolha a **Vista**: **todo o modelo**, ou uma vista 3D salva, que envia o que essa vista mostra. Com fases, escolha a **Fase** para enviar o edifício como está ao fim dela. A **Origem** é o ponto base do projeto, a menos que você escolha outra, para que o modelo fique no lugar no renderizador quando o ponto de levantamento se move.
4. **Incluir**: as **luzes do modelo** (as luminárias de painel viram spots, e a caixa de diálogo diz isso), as **câmeras das vistas** (uma por vista 3D salva, com o nome dela) e **o sol**, no dia e na hora de **Vista → Sol e sombras**.
5. **Plantas**: **Plantas realistas do Lapin** / **Corpos simples (para substituir no renderizador)** ([O modelo realista](#o-modelo-realista)).
6. Deixe marcado **Manter atualizado (reescrever ao salvar)** e clique em **Enviar**.

Na primeira vez, importe o arquivo no renderizador como qualquer modelo. Depois, a cada salvamento no Lapin, clique em **Reimport** no Twinmotion ou em **Reload** no D5. O Lapin nunca pede sozinho ao renderizador que recarregue: nenhum dos dois programas deixa outro fazer isso sem o seu próprio plugin.

Enviar para um renderizador que já tem um vínculo edita esse vínculo: o arquivo fica onde está, e **Atualizar e gravar** o grava na hora com as novas opções. Para uma segunda cópia em outro lugar, clique em **Novo vínculo…** ao lado do arquivo.

## O modelo realista

O arquivo contém o modelo como a vista 3D o mostra em **Vista → Qualidade de exibição → Realista**, e não os seus corpos simples coloridos. **Árvores, arbustos, sebes, grama e culturas** são as plantas da própria vista realista, cada uma como está na vista (o mesmo tronco, os mesmos galhos e folhas, o mesmo lugar, giro, tamanho e tom), também as que uma extensão adiciona (os tomates, o milho e as flores da horta). O arquivo guarda uma cópia de cada tipo de planta e a coloca muitas vezes, assim um campo de mil plantas continua pequeno e o Twinmotion o recebe como instâncias. **Os materiais levam as suas texturas** (tijolo, concreto, madeira, reboco, pedra, revestimento) na sua cor e no seu tamanho; um material com imagem própria mantém a sua imagem. Os materiais das plantas são poucos e têm o nome do que são, *Leaves (…)*, *Grass (…)*, *Bark (…)*, para que você os troque no renderizador.

Cada planta é um objeto próprio sob a sua plantação (*Tília 1*, *Tília 2*…). Se preferir as árvores do renderizador, escolha **Corpos simples (para substituir no renderizador)**. As plantas realistas vão nos arquivos GLB; o arquivo FBX para o D5 leva por enquanto os corpos simples (com as texturas). Uma plantação alterada logo antes de o arquivo ser escrito (um salvamento automático de uma sessão compartilhada) vai uma vez como o seu corpo simples, e as notas do vínculo dizem isso; o próximo salvamento ou **Gravar agora** devolve as suas plantas. O céu, o chão ao redor do terreno e os efeitos de luz são do renderizador.

## O que o renderizador mantém

O Twinmotion e o D5 reconhecem o que você preparou pelo nome do objeto, pelo nome do material e pelo lugar do objeto na árvore do arquivo. O Lapin mantém os três iguais de uma gravação para a outra:

- **Os objetos mantêm o nome.** Cada elemento recebe o seu nome e o seu GlobalId na primeira gravação, e mantém esse nome mesmo que você o renomeie no Lapin.
- **Os materiais mantêm o nome.** Um material mantém o nome que tinha na primeira gravação do arquivo, mesmo que você o renomeie no Lapin, para que o renderizador não perca o que você definiu nele. Um material novo entra com o seu próprio nome. Para dar ao arquivo os nomes novos mesmo assim, escolha **Renomear materiais no renderizador…** no estado do vínculo (abaixo): o renderizador passa a ver cada material renomeado como um novo, sem o que você definiu nele lá. Desfazer reverte a renomeação.
- **A árvore continua a mesma**: o projeto, o edifício, um grupo por pavimento, os elementos. Um elemento movido para outro pavimento muda de lugar na árvore, e o Twinmotion redefine o que você mudou nesse objeto. Depois de uma gravação assim, o estado do vínculo mostra um aviso, com os elementos nomeados na sua dica. Se você move elementos entre pavimentos com frequência, marque **Plano (sem pavimentos)**: cada elemento fica então diretamente sob o edifício, e uma mudança de pavimento não muda nada na árvore.

Os materiais saem do Lapin completos (cor, texturas, rugosidade, metalicidade, vidro), então até um material que o renderizador redefine fica bem.

## O vínculo na barra de status

![O estado do vínculo na barra inferior](shots/send-to-renderer-status.webp)

Cada vínculo aparece na barra inferior como *Twinmotion · Casa.render.glb · 12:03*: o renderizador, o arquivo e quando ele foi gravado pela última vez. Ele gira enquanto o arquivo é gravado e fica vermelho se não foi possível (um arquivo bloqueado por outro programa, uma pasta sem permissão de gravação); a sua dica diz por quê. Salvar nunca falha por causa de um vínculo.

Clique nele para o seu menu:

- **Gravar agora** grava o arquivo na hora, mesmo que nada tenha mudado.
- **Editar…** abre a caixa de diálogo neste vínculo.
- **Renomear materiais no renderizador…** dá ao arquivo os nomes atuais dos materiais (veja acima).
- **Mostrar na pasta** abre a pasta do arquivo.
- **Abrir no Twinmotion** ou **Abrir no D5 Render** abre o arquivo com o programa com que o seu computador abre esse tipo de arquivo. Para um vínculo com o Godot, **Abrir no Godot** abre no Godot o projeto do visualizador do Lapin.
- **Parar** remove o vínculo. O arquivo fica onde está; o renderizador mantém a sua cena.

Um vínculo faz parte do projeto: é salvo com ele, volta quando o projeto abre e é desfeito como qualquer mudança.

## Enviar para o Godot

O [Godot](https://godotengine.org) é um motor de jogos gratuito e de código aberto (MIT). Com o **Godot** escolhido como renderizador, o Lapin grava o GLB e, ao lado, um pequeno projeto Godot próprio: para *Casa.render.glb*, a pasta *Casa.render-godot*. Você precisa do Godot 4.4 ou mais novo, de godotengine.org (o Lapin não o instala).

1. Envie o modelo ao **Godot** como acima, com **Manter atualizado** marcado.
2. Abra o *project.godot* da pasta no Godot (ou **Abrir no Godot** no status do vínculo) e pressione **Run** (<kbd>F5</kbd>).
3. Trabalhe no Lapin como de costume. Enquanto o Lapin estiver com o projeto aberto, o visualizador acompanha cada mudança conforme você a faz (uma parede movida, um material trocado, uma porta excluída), sem salvar: ele encontra o Lapin sozinho e mostra *Live with Lapin* sob o arquivo em seu painel. Sem o Lapin, ele mostra o arquivo e o recarrega a cada salvamento. Nos dois casos, a câmera fica onde estava.

O painel do visualizador fica à esquerda (<kbd>H</kbd> o oculta) e está em inglês:

- **File**: o arquivo, quando foi carregado pela última vez, quantos objetos e triângulos tem; **Reload**, **Open…** (outro GLB), **Screenshot** (um PNG ao lado do arquivo) e **Reload when Lapin saves**.
- **View**: as vistas de canto, à altura dos olhos, de cima e **Frame**; as câmeras das vistas 3D salvas, quando o arquivo as traz; o campo de visão e a velocidade de <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> (mover) e <kbd>Q</kbd> <kbd>E</kbd> (descer, subir).
- **Walk**: **Walk in first person** (ou <kbd>V</kbd>) coloca você de pé: de fora, no chão diante do que o meio da vista mostra; de dentro, no piso para onde você olha. O mouse controla o olhar, <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> andam, <kbd>Shift</kbd> corre, <kbd>Space</kbd> pula, um clique mostra o nome do elemento sob a cruz, e <kbd>V</kbd> ou <kbd>Esc</kbd> sai. Os pisos sustentam você e as paredes o detêm; degraus de até 40 cm são subidos. Ajuste a altura dos olhos e a velocidade de caminhada; **Pass through doors and plants** deixa você atravessar portas (ativado por padrão); com **Floors and walls** desativado, você voa através de tudo (<kbd>E</kbd> <kbd>Q</kbd> para cima e para baixo). **Carry a lantern** ilumina os ambientes ao seu redor enquanto você anda, para um modelo sem luzes próprias; as luzes do modelo (enviadas com **luzes do modelo**) o iluminam como são.
- **Sun**: **Lapin's sun** usa o sol que o arquivo traz (marque **o sol** ao enviar); ou ajuste você mesmo a direção, a altura, a intensidade e a temperatura de cor, além das sombras.
- **Sky and light**: exposição, luz do céu, névoa, iluminação global, oclusão ambiente, luz indireta e brilho.
- **Ground**: um plano de chão sob o modelo (no topo do terreno do modelo, quando o tem) e a sua cor.
- **Storeys**: oculte ou mostre cada pavimento (não com **Plano (sem pavimentos)**).
- **Element**: clique em um elemento para ver o nome, o GlobalId, a classe, o tipo e o pavimento; **Hide**, **Isolate** e **Show all**.
- **Quality**: Fast, Balanced ou Best, para computadores mais lentos ou mais rápidos.

Na vista, arraste com o botão esquerdo para orbitar, com o direito ou o do meio para deslocar, e gire a roda para dar zoom. O que você ajusta no painel é guardado para a próxima vez. O Lapin reescreve os scripts do visualizador quando um Lapin mais novo traz um visualizador mais novo, a menos que você mesmo os tenha alterado; o arquivo do projeto e a cena você pode alterar no Godot como quiser.
