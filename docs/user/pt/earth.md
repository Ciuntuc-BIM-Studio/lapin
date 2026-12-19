---
title: Paredes de terra (experimental)
order: 52.5
summary: Experimental. Paredes de taipa de pilão, adobe, cob e blocos de terra comprimida: o seu material, as suas regras prescritivas (espessura, esbeltez, aberturas, densidade de paredes, embasamento, cinta de amarração) e as suas verificações sobre a análise estrutural, por métodos públicos com os seus próprios valores.
---

> **Experimental.** Valores indicativos e métodos públicos; não substitui o dimensionamento por um engenheiro qualificado; o Ciuntuc BIM Studio não assume qualquer responsabilidade pelos resultados.

**Paredes de terra…** no grupo **Terra (experimental)** da guia **Estrutura** abre as paredes de terra do projeto: cada uma com as suas regras prescritivas, medidas no modelo, e as suas verificações de dimensionamento, calculadas sobre a [análise estrutural](analysis.md).

![A caixa de diálogo Paredes de terra](shots/earth-walls.webp)

O Lapin **não inclui valores de nenhuma norma** nem texto ou tabela de código algum. As verificações são métodos públicos de engenharia para alvenaria não armada, aplicados à terra; cada coeficiente e cada limite é definido por você, a partir da norma ou orientação segundo a qual projeta. Onde o Lapin tem um padrão, trata-se de um valor próprio redondo e indicativo, e isso é informado.

## O material terra

Um material é de terra quando o seu nome ou categoria o indica (rammed earth, pisé, Stampflehm, pământ bătut, tapial, taipa, adobe, mud brick, Lehmstein, chirpici, vălătuci, cob, bauge, CSEB, CEB, BTC, light earth, Leichtlehm, wattle and daub, earth plaster), ou quando traz o conjunto próprio do Lapin **Lapin_Earth**. Um material IFC importado com um desses nomes é lido como terra apenas para as verificações; nada é adicionado às paredes importadas. Enquanto você não der uma cor própria a um material de terra, ele é desenhado em ocre quente (#b3875c, a cor de uma parede de taipa) com acabamento rugoso e fosco em 3D e nas renderizações; a cor definida no material prevalece sempre.

A aba **Materiais** da caixa de diálogo lista os materiais de terra e os seus valores, cada um indicando onde foi lido:

![Os valores de um material de terra](shots/earth-material.webp)

- **Técnica**: taipa de pilão, adobe, cob, blocos de terra comprimida (CSEB), terra leve, pau a pique, reboco de terra. Os três últimos não são portantes.
- **fc**: a resistência à compressão (MPa), característica ou ensaiada; **ft**: a resistência à tração na flexão (0 ou vazio: sem tração); **c** e **μ**: a coesão e o atrito nas juntas ou camadas; **E** (MPa); a **densidade** (kg/m³).
- **Estabilizante** (nenhum, cimento, cal, outro), **Ensaiado**, e as classes de resistência e aplicação conforme você as nomear.
- **Valores indicativos** preenche o fc e a densidade da técnica a partir de estudos públicos: taipa de pilão fc 0,9 MPa (Bui & Morel 2014: 0,9–1,35 MPa), densidade 1900 kg/m³ (Gerard et al. 2015: 1732–2020 kg/m³); adobe 0,77 MPa (Varum et al.: muretes 0,77–1,57 MPa); cob 1,45 MPa e 1676 kg/m³ (teses de Plymouth, não verificado); CSEB 1,5 MPa (Auroville Earth Institute, húmido, não verificado). Os seus próprios valores prevalecem sempre.

Sem um E próprio, o E do material é **K_E · fc**, com K_E igual a 150 por padrão (a razão E/fc da taipa segundo Bui & Morel 2014, indicativa; **Valores de terra → K_E**). ν é 0,22 (Bui & Morel 2014). Cada alteração é um passo de desfazer (`earth.setMaterial`).

## Na análise

As paredes de terra são analisadas como cascas, tal como as paredes de alvenaria: linear-elásticas, isotrópicas, com o E do material. A terra não resiste à tração; as cascas elásticas não modelam isso, e as verificações abaixo consideram esse comportamento. O baixo E da terra torna as paredes mais deformáveis, de modo que lajes mais rígidas sobre elas atraem mais carga: as notas da execução indicam isso. Uma parede que nada diz sobre a sua função é tomada como portante quando é de terra, como na alvenaria.

As **Verificações** da análise listam as paredes de terra na tabela das paredes, e **Colorir o modelo por utilização** colore-as, com o aviso sob a legenda:

![Paredes de terra coloridas por utilização](shots/earth-utilisation.webp)

## As verificações e de onde vem cada uma

Cada verificação lê os esforços de cada parede no seu pé, a meia altura e no topo em cada combinação (as últimas; as características no formato de tensões admissíveis), e guarda o caso mais desfavorável.

- **Resistência de cálculo** f_d pelo **formato de segurança** que escolher: **Coeficientes parciais** f / γM (γM 2,0 por padrão: valor redondo indicativo do Lapin, não de uma norma), **Redução da capacidade** φ · f (φ à compressão, corte e flexão: os seus valores, sem padrão), **Tensão admissível** f / FS (FS definido por você, sem padrão; lê as combinações características). Sem o seu coeficiente, um formato não verifica nada e avisa disso.
- **Compressão no topo e no pé**: uma seção que não resiste à tração suporta N com excentricidade e apenas na largura t − 2e, logo N_Rd = Φ · f_d · l · t com Φ = 1 − 2e/t, e = m/n + ea (ea = t/30 por padrão). Este é o bloco de tensões clássico de um material sem tração (a análise de alvenaria de Heyman).
- **Compressão com esbeltez a meia altura**, pelo **método de Φ** que escolher: **Flambagem elástica (como alvenaria)**, a redução que as verificações de alvenaria do Lapin usam, aplicada à terra por analogia; **Simplificado**: Φ = a − b (h_ef/t)², com os seus valores de a e b; **A sua tabela k**: Φ = k(h_ef/t, e/t), a sua tabela, interpolada. h_ef = ρ h, com ρ igual a 1 por padrão (a altura livre).
- **Deslizamento** no plano da parede: lei de atrito de Coulomb em uma junta ou camada, τ = c + μσ sobre o comprimento comprimido (todo o comprimento enquanto e ≤ l/6, caso contrário 3(l/2 − e)); V_Rd = factor · τ · t · l_c. **Barreira capilar no pé** toma μ = 0 nesse ponto; **Limite de corte** limita τ.
- **Flexão no plano da parede** com N: a zona comprimida é um bloco retangular de α f_d (α 0,85 por padrão, do Lapin), x = N/(α f_d t), M_Rd = N (l − x)/2.
- **Flexão fora do plano da parede**, por metro: o mesmo bloco ao longo da espessura, m_Rd = n (t − x)/2. **Permitir que um ft ensaiado conte** soma o valor elástico de Navier m_Rd = f_t,d t²/6 + n t/6, adotando-se o maior.
- **Apoio sob uma barra** apoiada na parede (uma viga, uma verga, um barrote): σ = F/(b a) ≤ f_d, com toda a força da extremidade, b a largura da barra e a o comprimento de apoio (a espessura da parede por padrão).

## As regras prescritivas

Medidas no modelo a cada consulta, cada uma face ao limite que definir em **Valores de terra → Limites das regras prescritivas** (nenhum vem incluído: vazio, a regra é medida e não recebe veredicto):

![Os valores de terra](shots/earth-values.webp)

- **Espessura**: a do núcleo.
- **Esbeltez h/t**: h a altura da parede menos a sua zona de cinta de amarração.
- **Comprimento livre L/t**: o trecho mais longo entre paredes que a contraventam (encontrando-a a 60° ou mais, com pelo menos o **Comprimento da parede de contraventamento**); a regra nomeia-as.
- **Pavimentos** com paredes de terra, e a **Altura da parede**.
- **Aberturas**: a mais larga, a soma delas ao longo do comprimento da parede, a menor distância a um canto, o pano mais estreito entre duas.
- **Densidade de paredes por direção**: a área em planta das paredes de terra (L · t) segundo X e segundo Y (±30°) sobre a área dos pisos do pavimento.
- **Cinta de amarração**: uma zona de cinta no topo do tipo da parede, ou uma viga ao longo do seu topo; **É obrigatória uma cinta de amarração** transforma-a em regra.
- **Altura do embasamento**: as zonas inferiores do tipo feitas de um material que não é terra (uma zona de embasamento em concreto).

Uma parede de terra sobre um embasamento em concreto sob uma cinta de amarração é um tipo de parede comum por zonas: **Adicionar os tipos de parede indicativos** adiciona quatro, indicativos: Taipa de pilão 450 sobre embasamento de concreto, Adobe 400 + reboco de terra 2 × 20, Cob 500, CSEB 300 + reboco de cal.

## As propriedades da parede e a tabela

Uma parede de terra selecionada mostra **Verificações de terra (experimental)** nas suas propriedades: as suas regras, as suas verificações e o aviso. Uma tabela do tipo **Paredes de terra (experimental)** coloca o quadro em uma prancha e no PDF, com o aviso na última linha.

Tudo isto é derivado do modelo a cada consulta, nunca armazenado. Cada alteração dos valores de terra é um passo de desfazer (`earth.setProject`); um convidado de uma sessão partilhada com permissão de edição também os pode alterar.
