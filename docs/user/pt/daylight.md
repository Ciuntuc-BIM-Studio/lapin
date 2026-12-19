---
title: Estudos de iluminação natural
order: 58.5
summary: Horas de sol, fator de luz do dia e iluminância nos seus ambientes e nas faces que você escolher, calculados pelo motor do Lapin, desenhados em plantas e pranchas, mostrados em 3D, listados por ambiente e exportados em CSV. Valores indicativos de projeto.
---

**Vista → Estudos de iluminação natural** calcula quanto sol e luz natural os seus ambientes recebem. Um estudo distribui uma grade de células sobre o plano de trabalho de cada ambiente (a 0,70 m acima do piso por padrão) e sobre as faces dos elementos que você escolher (um terreno, uma fachada, uma cobertura) e, em seguida, lança raios de cada célula contra o modelo: paredes, lajes, coberturas, os caixilhos das janelas, os edifícios vizinhos e o terreno. O vidro deixa a luz passar conforme a sua transmitância luminosa visível.

Os valores são **valores indicativos de projeto**, úteis para comparar opções nas fases iniciais: um céu e um sol geométricos, uma reflexão externa e uma reflexão média dentro de cada ambiente. Não constituem uma simulação de conformidade regulamentar (o Radiance e ferramentas semelhantes modelam a luz em detalhe).

![Um estudo de fator de luz do dia e os seus ambientes](shots/daylight-dialog.webp)

## Criar um estudo

Escolha uma predefinição em **Novo estudo…**; cada uma preenche o que calcula, o dia e uma meta, todos editáveis por você:

- **Ordem MS 119/2014, art. 3**: pelo menos 1 hora e meia de sol nos compartimentos habitáveis no solstício de inverno;
- **SR EN 17037, exposição solar (mínimo)**: 1,5 hora em um dia entre 1 de fevereiro e 21 de março;
- **Fator de luz do dia de 2 %** sobre metade de cada ambiente;
- **SR EN 17037, iluminância (mínimo)**: 300 lx sobre metade do ambiente durante metade das horas de luz do dia, em um dia de céu claro.

Estes valores são os pontos de partida das predefinições, marcados como indicativos: cabe a você verificar e definir as normas aplicáveis ao seu projeto e o respetivo método exato de medição.

Em seguida, escolha:

- **Calcula**: **Horas de sol** (horas de sol direto), **Fator de luz do dia** (% da luz exterior sob um céu encoberto) ou **Iluminância** (lux sob um céu claro, com sol).
- **Ambientes**: todos os ambientes do projeto, todos os ambientes de um pavimento ou os ambientes selecionados. **Faces de → Usar a seleção** adiciona as faces dos elementos selecionados (voltadas para cima ou para os lados; as faces voltadas para baixo são excluídas).
- **Dia** e **Horas** (horas de sol e iluminância), com passo de 5, 10 ou 15 minutos; cada amostra fica no meio do seu intervalo. As horas de sol também aceitam um intervalo de dias (**a**, **a cada** n dias): cada célula mostra então a média de horas por dia.
- **Grade**: 100, 250, 500 ou 1000 mm. A grade começa na origem do projeto, para que as grades de ambientes vizinhos fiquem alinhadas. Um estudo aceita no máximo 80.000 células.
- **O vidro bloqueia o sol** (horas de sol): desativado por padrão, para que o sol chegue ao ambiente através das janelas.
- **Raios** por célula (128, 256 ou 512) e as **Refletâncias** do ambiente (teto 0,7, paredes 0,5, piso 0,2 por padrão) para o fator de luz do dia e a iluminância.
- **Meta**: uma célula é aprovada quando atinge o valor (uma célula de iluminância, pela fração das horas de luz do dia que você definir); um ambiente é aprovado quando a fração da sua área que você definir for aprovada (0: em qualquer ponto do ambiente).

O sol é o do projeto: Gerenciar → **Localização** define o local, e o seu fuso horário e horário de verão seguem-no (sem local definido, Bucareste).

## Executar o estudo

**Executar** calcula o estudo. Um estudo grande demora algum tempo: o progresso é exibido e **Cancelar** interrompe-o sem alterar nada. Os resultados ficam guardados no projeto; nada volta a correr por conta própria. Quando o modelo ou o estudo muda, a caixa de diálogo indica que os resultados estão **desatualizados**: execute-o novamente.

Para cada ambiente, a tabela mostra a **média**, o **mínimo** e o **máximo**, a **uniformidade** (mínimo ÷ média), a fração da sua área que atinge a meta e se é aprovado. Em um estudo de fator de luz do dia ou iluminância, cada ambiente mostra também a sua área envidraçada (W), a transmitância do vidro (τ), a refletância média (R) e a componente refletida internamente (IRC).

**Mostrar em 3D** colore as células na vista 3D, com a legenda no canto: as dez cores do Ladybug do azul ao vermelho (horas de sol 0–7 h, fator de luz do dia 0–5 %, iluminância 0–2000 lx), ou verde e vermelho quando o estudo tem uma meta.

![O fator de luz do dia em 3D, com a cobertura oculta](shots/daylight-3d.webp)

## Em plantas, pranchas e tabelas

Um estudo é desenhado nas plantas do pavimento dos seus ambientes, no piso de cada ambiente, com a sua legenda e a média de cada ambiente ao lado; como o motor o desenha, uma planta colocada em uma prancha também o imprime, inclusive no PDF. Desmarque **O mapa nas plantas dos ambientes** para não mostrar o estudo nas plantas; as plantas mostram o último estudo executado.

![Horas de sol no solstício de inverno, na planta](shots/daylight-plan.webp)

A tabela **Iluminação natural por ambiente** lista cada ambiente do último estudo executado (ou do estudo indicado na tabela): os mesmos valores da caixa de diálogo. **CSV** grava cada célula: o seu número, ambiente ou elemento, coordenadas, normal, valor e, com uma meta, se é aprovada.

## Como é calculado

- **Horas de sol**: para cada instante amostrado, um raio da célula em direção ao sol (até 1500 m), contabilizado quando o sol está acima do horizonte, não incide rasante à face da célula e não é bloqueado.
- **Fator de luz do dia**: os raios da célula distribuem-se pela sua metade do céu (ponderação pelo cosseno) sob o céu encoberto padrão CIE, cuja luminância cresce do horizonte ao zênite segundo (1 + 2 sin α) / 3. Um raio que atinge o céu soma a luminância desse setor; um que atinge o solo abaixo do horizonte soma a luz do solo (refletância 0,2); um que encontra uma superfície exterior soma a luz dela (refletância 0,2). O vidro no caminho multiplica pela sua transmitância luminosa visível. Os raios que terminam dentro do próprio ambiente da célula ficam a cargo da **componente refletida internamente**, calculada para todo o ambiente pela fórmula de fluxo dividido do BRE: IRC = τ W / (A (1 − R)) × (39 Rfw + 5 Rcw), sendo W a área envidraçada, A todas as superfícies do ambiente, R a sua refletância média, Rfw a do piso e da metade inferior das paredes, Rcw a do teto e da metade superior das paredes, e τ a transmitância dos vidros.
- **Iluminância**: os mesmos raios sob o céu claro CIE de cada instante amostrado, escalados para a luz difusa de céu claro, somados ao sol direto através do vidro e ao sol refletido no piso do ambiente (pela mesma regra de fluxo dividido). O valor de uma célula é a sua média ao longo das horas de luz do dia.

A **transmitância luminosa visível** de um material é o valor próprio do seu vidro: em **Materiais**, defina **Transmitância luminosa (VLT)** a partir dos dados do fabricante. Sem esse valor, o Lapin assume-o pela aparência do material (vidro incolor: 0,70).
