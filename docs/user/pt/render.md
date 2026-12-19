---
title: Renderização
order: 72
summary: Renderize a vista 3D como uma fotografia, traçando a luz conforme ela reflete nas superfícies, e salve-a como uma imagem de qualquer tamanho.
---

# Renderização

A vista 3D pode ser **renderizada**: a luz é traçada tal como realmente viaja, do sol, do céu e de cada luminária, refletindo-se nas paredes, nos pisos e nos tetos e atravessando o vidro, até que a imagem pareça uma fotografia. O Lapin renderiza exatamente o que a vista mostra (os mesmos elementos, materiais e texturas, o mesmo recorte de um corte ou da caixa de corte, os mesmos pavimentos e elementos ocultos), com o próprio céu e o sol da vista no dia e na hora do projeto, e com a sua exposição e o seu balanço de branco.

A vista ao vivo chega perto com o seu brilho e luz rebatida (veja [Luzes e a noite](views.md#lights-and-the-night)); ainda assim, uma renderização é a imagem exata: cada luz com a sua sombra, cada reflexão, espelhos e vidros.

A renderização exige a vista **Média** ou **Realista** (Vista → **Qualidade de exibição**, veja [Realista, com o sol](views.md#realistic-with-the-sun)).

## Renderizar a vista

Pressione **Renderizar** no canto inferior direito da vista 3D (ou Vista → **Renderizar**). A imagem começa granulada e vai clareando amostra por amostra enquanto a câmera fica parada; gire, dê zoom ou mova e ela recomeça, com a vista ao vivo aparecendo enquanto a câmera se move. O indicador na parte inferior diz até onde chegou (*128 amostras · 0:42*); ela para quando a imagem está concluída (por padrão após 256 amostras). **×** traz de volta a vista ao vivo.

![Uma casa de tijolos ao meio-dia, renderizada: a luz do céu, as sombras suaves do sol, o relevo do tijolo](shots/render-exterior.webp)

O que uma imagem renderizada tem que a vista ao vivo não tem:

- **Luz que rebate.** Um ambiente iluminado pelas suas luminárias tem o teto iluminado pela luz refletida do piso e das paredes; um canto fica mais escuro porque chega menos luz até lá, e não por uma sombra simulada.
- **Todas as luzes.** A vista ao vivo desenha apenas as luzes mais próximas, algumas com sombras; uma renderização considera todas elas, cada uma com a sua própria sombra suave (uma lâmpada tem poucos centímetros de largura, um painel o seu próprio tamanho), e a distribuição IES do fabricante molda a sua luz.
- **As sombras suaves do sol e a luz do céu** vindas de todo o céu ao mesmo tempo.
- **Vidro** que refrata e reflete a luz, e materiais tão foscos ou brilhantes quanto os seus mapas indicam (veja [Conjuntos de texturas](materials.md#texture-sets)).

## Configurações de renderização

O botão **Configurações…** do indicador (ou Vista → **Configurações de renderização**) abre a caixa de diálogo Renderizar:

![A caixa de diálogo Renderizar](shots/render-dialog.webp)

- **Tamanho**: o da janela, **1080p** (1920 de largura), **4K** (3840 de largura), **8K** (7680 de largura), **16K** (15360 de largura) ou um próprio seu, até 16384 pixels de lado; os tamanhos mantêm a proporção da vista. A imagem salva é renderizada nesse tamanho, qualquer que seja o da janela.
- **Concluir após**: tantas **amostras** (64 a 4096: quanto mais, mais limpa e mais lenta) ou tantos segundos.
- **Redução de ruído** limpa a granulação restante. Na vista, o redutor de ruído próprio do Lapin faz isso, guiado pelas cores, normais e profundidade da imagem para que arestas, juntas e texturas permaneçam nítidas. Uma imagem salva no aplicativo desktop recebe redução de ruído pelo Intel Open Image Denoise, que acompanha o Lapin; no navegador, pelo próprio redutor do Lapin.
- **Profundidade de campo**: o que está perto e o que está longe ficam suaves, como através da lente de uma câmera. Clique em **Escolher na vista** e clique no que deve ficar nítido; a **abertura** define o quanto o restante fica desfocado (f/1.4 muito, f/16 quase nada).
- **Exposição** e **Balanço de branco**: os da vista (Vista → **Qualidade de exibição**), ou os próprios da imagem.

- **Arquivo**: **PNG, 8 bits**, **PNG, 16 bits** (degradês mais finos, para pós-produção) ou **JPEG** (menor).

**Salvar imagem…** renderiza a imagem no seu tamanho e a salva. Enquanto renderiza, a vista mostra o progresso e a caixa de diálogo informa em que ponto está (**Parar** desiste).

O tamanho, o arquivo, a profundidade de campo, a exposição e o balanço de branco formam a **predefinição de renderização** da vista: ficam salvos com a vista 3D aberta, no projeto, de modo que cada vista 3D salva mantém a sua própria imagem e um colega que abre o projeto a renderiza da mesma forma. **Concluir após** e **Redução de ruído** dependem da placa gráfica, por isso permanecem neste computador para todas as vistas. Uma vista de um projeto salvo por uma versão anterior, que não guarda predefinição, mostra o que este computador tinha configurado e passa a guardá-lo na primeira alteração.

## Imagens estáticas

**Qualquer tamanho.** Uma imagem maior do que a placa gráfica consegue comportar (8K, 16K, uma impressão a 300 dpi) é renderizada em partes: a câmera aponta para uma parte da imagem de cada vez, cada parte recebe as suas próprias amostras e a sua própria redução de ruído, e as partes são unidas. Cada parte é renderizada um pouco maior do que a porção mantida, para que o redutor de ruído tenha vizinhos reais nas bordas e nenhuma emenda apareça; apenas o grão do traçador difere de uma parte para a outra, e esse é o grão de toda a imagem. O progresso conta as partes, e um limite de tempo é dividido entre elas. Um JPEG vai até o limite permitido pelo canvas do navegador; onde for grande demais, salve um PNG.

**O que há no arquivo.** Cada imagem carrega os seus dados: o projeto, a vista, a data e a hora, o sol (o seu dia e hora, azimute e altitude) e o tamanho e amostras. Um PNG guarda-os como blocos de texto, um JPEG como comentário; qualquer programa de imagem que mostre o texto de um arquivo os exibe.

**A fila de renderização.** Vista → **Fila de renderização** (ou **Fila de renderização…** na caixa de diálogo Renderizar) lista as vistas 3D do projeto. Marque as que deseja renderizar e dê a cada uma o seu próprio **tamanho** (1080p, 4K, 8K ou o seu próprio), **qualidade** (rascunho 64 amostras, normal 256, alta 1024) e **arquivo**. **Renderizar** coloca cada vista à frente, uma após a outra, e salva a sua imagem, nomeada com o projeto, a vista e o tamanho, na pasta que você escolher (o navegador faz o download delas). O tempo mostrado ao lado de cada vista é estimado a partir da última imagem que este computador renderizou; antes da primeira, a partir da velocidade de um notebook recente.

![A Fila de renderização](shots/render-queue.webp)

Uma vista que falha (a placa gráfica ficou sem memória, por exemplo) é marcada como **Falhou** com o motivo, e a fila prossegue com a seguinte; execute-a novamente e ela retoma de onde parou: as imagens concluídas não são renderizadas de novo, e a que falhou é tentada novamente. **Parar** cancela a imagem em andamento e deixa o restante aguardando. A fila funciona enquanto o aplicativo está aberto e a sua janela está visível (uma janela minimizada ou oculta pode ser pausada pelo sistema).

A lista da fila (as vistas marcadas, os seus tamanhos, qualidades e arquivos) fica guardada neste computador.

## Panoramas

Vista → **Panorama e vídeo**, aba **Panorama**. O Lapin renderiza a vista 3D seis vezes a partir de onde a câmera 3D está (os quatro lados, o topo e a base, cada um com 90°) e une-os em uma única imagem 360°, 4096 × 2048 ou 8192 × 4096, com o centro da imagem voltado para onde a câmera olha. O arquivo (um JPEG ou um PNG) carrega os metadados de fotoesfera (GPano) de que visualizadores como Facebook, Google Fotos, Windows e óculos de RV precisam para mostrá-lo como uma esfera onde você olha ao redor.

**Feito por** escolhe como cada face é renderizada: **Traçado de raios (Path tracing)** (o mesmo renderizador da vista Renderizar, com as amostras que você escolher e a redução de ruído das Configurações de renderização; as faces são renderizadas em partes como uma imagem estática grande, tornando 8K possível) ou **A vista ao vivo** (a vista como a janela a desenha, muito mais rápida; as suas faces têm o tamanho da janela).

## Vídeo

A aba **Vídeo** renderiza uma imagem por quadro e grava-as como um **MP4 (H.264)**, codificado pelo próprio codificador do navegador, ou, onde o navegador não tiver nenhum, como imagens PNG numeradas (a caixa de diálogo avisa). O que se move é escolhido em **Movimentos**:

- **Caminho da câmera.** Coloque a vista 3D onde o vídeo começa e pressione **Adicionar um quadro-chave da vista**; mova a vista, adicione o quadro-chave seguinte e assim por diante. Cada quadro-chave tem o seu tempo em segundos. A câmera voa por um caminho suave (uma curva Catmull-Rom) passando pelos quadros-chave no seu tempo exato, e o campo de visão também acompanha. O ícone da câmera ao lado de um quadro-chave leva a vista até ele. Os quadros-chave ficam guardados neste computador para cada vista 3D.
- **Time-lapse do sol.** A câmera fica onde está e o sol percorre de um dia e hora até outro (o mesmo dia de manhã até a noite, ou os dias de uma estação na mesma hora), ao longo dos segundos que você informar.

Escolha o tamanho (720p, 1080p, 4K), os quadros por segundo e, para traçado de raios, as amostras por quadro; a caixa de diálogo mostra o número de quadros e um tempo aproximado. **Parar** desiste do vídeo e não grava nada. Todo panorama e vídeo feito, ou que falhou, aparece listado na [Fila de renderização](#imagens-estáticas).

As imagens mostram o que a vista 3D mostra (os seus layers, fases e caixa de corte), e o modelo é apenas lido: nada no projeto muda.

![A caixa de diálogo Panorama e vídeo](shots/render-movie.webp)

## Árvores e plantas

Na vista realista as plantas são desenhadas com detalhes (veja [Árvores e arbustos](site.md#detailed-in-the-realistic-view)), e uma renderização as utiliza como estão: as folhas e agulhas são recortadas das suas imagens, para que o sol atravesse a copa em frestas e a sua sombra seja salpicada. Um jardim com algumas centenas de plantas acrescenta cerca de um milhão de triângulos à renderização e alguns segundos antes da primeira amostra.

![O jardim renderizado](shots/render-vegetation-traced.webp)

## À noite

Defina um horário após o pôr do sol em Vista → **Sol e sombras**: o céu escurece, a exposição abre e as luminárias iluminam os ambientes (veja [Luzes e a noite](views.md#lights-and-the-night)). Uma renderização mostra então os ambientes tal como as suas lâmpadas os iluminam, com a luz rebatendo nas paredes e no teto; ao entardecer, a janela ainda mostra a última luz do céu.

![Uma sala de estar ao entardecer, iluminada por dois embutidos, um pendente e um spot](shots/render-interior.webp)

## Velocidade

Uma casa pequena renderiza em 1080p e 256 amostras em cerca de um minuto em um computador recente; um ambiente à noite, onde a luz rebate mais vezes, leva mais tempo. A imagem na vista é renderizada nos próprios pixels da tela (em uma tela de alta densidade, metade dos pixels do dispositivo), portanto clareia mais rápido; uma imagem salva é renderizada no seu tamanho completo.

O céu é o da vista: o local, o dia e a hora do projeto. Um céu fotografado (um HDRI) fica para uma versão futura.
