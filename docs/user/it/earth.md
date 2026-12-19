---
title: Muri in terra cruda (sperimentale)
order: 52.5
summary: Sperimentale. Muri in terra battuta, adobe, cob e blocchi di terra compressa: il loro materiale, le regole prescrittive (spessore, snellezza, aperture, densità muraria, zoccolo, cordolo) e le verifiche sull'analisi strutturale, con metodi pubblici e i tuoi valori.
---

> **Sperimentale.** Valori indicativi e metodi pubblici; non sostituisce il progetto di un ingegnere abilitato; Ciuntuc BIM Studio declina ogni responsabilità per i risultati.

**Muri in terra…** nel gruppo **Terra (sperimentale)** della scheda **Struttura** apre i muri in terra del progetto: ciascuno con le proprie regole prescrittive, misurate sul modello, e le proprie verifiche di calcolo, svolte sull'[analisi strutturale](analysis.md).

![La finestra Muri in terra](shots/earth-walls.webp)

Lapin non include **alcun valore normativo** né il testo o le tabelle di alcuna norma. Le verifiche sono metodi pubblici di ingegneria per la muratura non armata, applicati alla terra; ogni coefficiente e ogni limite è tuo, inserito dalla norma o dalle linee guida secondo cui progetti. Dove Lapin propone un valore predefinito, si tratta di un proprio valore tondo indicativo ed è segnalato come tale.

## Il materiale terra

Un materiale è riconosciuto come terra quando il suo nome o la sua categoria lo indica (rammed earth, pisé, Stampflehm, pământ bătut, tapial, taipa, adobe, mud brick, Lehmstein, chirpici, vălătuci, cob, bauge, CSEB, CEB, BTC, light earth, Leichtlehm, wattle and daub, earth plaster), oppure quando porta il set di proprietà proprio di Lapin **Lapin_Earth**. Un materiale IFC importato con tale nome viene letto come terra solo ai fini delle verifiche; nulla viene aggiunto ai muri importati. Finché non assegni un tuo colore a un materiale in terra, viene disegnato in un ocra caldo (#b3875c, il colore di un muro in terra battuta) con un aspetto ruvido e opaco in 3D e nei render; il colore impostato nel materiale prevale sempre.

La scheda **Materiali** della finestra elenca i materiali in terra e i loro valori, ciascuno con la fonte da cui è stato letto:

![I valori di un materiale in terra](shots/earth-material.webp)

- **Tecnica**: terra battuta, adobe, cob, blocchi di terra compressa (CSEB), terra alleggerita, graticcio e terra, intonaco in terra. Le ultime tre non sono portanti.
- **fc**: resistenza a compressione (MPa), caratteristica o da prova; **ft**: resistenza a trazione per flessione (0 o vuoto: nessuna trazione); **c** e **μ**: coesione e attrito sui letti di posa o sugli strati di costipamento; **E** (MPa); **densità** (kg/m³).
- **Stabilizzante** (nessuno, cemento, calce, altro), **Testato**, e le classi di resistenza e di applicazione come da te denominate.
- **Valori indicativi** compila fc e densità della tecnica dalla ricerca pubblica: terra battuta fc 0,9 MPa (Bui & Morel 2014: 0,9–1,35 MPa), densità 1900 kg/m³ (Gerard et al. 2015: 1732–2020 kg/m³); adobe 0,77 MPa (Varum et al.: muretti 0,77–1,57 MPa); cob 1,45 MPa e 1676 kg/m³ (tesi di Plymouth, non verificati); CSEB 1,5 MPa (Auroville Earth Institute, umido, non verificato). I tuoi valori prevalgono sempre.

Se non ha un proprio modulo E, il modulo del materiale è **K_E · fc**, con K_E pari a 150 per impostazione predefinita (il rapporto E/fc della terra battuta di Bui & Morel 2014, indicativo; **Valori della terra → K_E**). ν vale 0,22 (Bui & Morel 2014). Ogni modifica è un solo passo di annullamento (`earth.setMaterial`).

## Nell'analisi

I muri in terra sono analizzati come gusci, al pari dei muri in muratura: elastici lineari, isotropi, con il modulo E del materiale. La terra non porta trazione; i gusci elastici non la modellano, e ne tengono conto le verifiche qui sotto. Il basso modulo E della terra rende i muri deformabili, così i solai più rigidi che vi poggiano attirano una quota maggiore del carico: le note dell'esecuzione lo segnalano. Un muro che non dichiara la propria funzione portante viene assunto come portante quando è in terra, come per la muratura.

Le **Verifiche** dell'analisi elencano i muri in terra nella tabella dei muri, e **Colora il modello per utilizzo** li colora, con l'avviso sotto la legenda:

![Muri in terra colorati per utilizzo](shots/earth-utilisation.webp)

## Le verifiche, e da dove proviene ciascuna

Ogni verifica legge le sollecitazioni di ciascun muro al piede, a metà altezza e in testa in ogni combinazione (quelle allo stato limite ultimo; quelle caratteristiche nel formato alle tensioni ammissibili) e conserva la più sfavorevole.

- **Resistenza di progetto** f_d secondo il **formato di sicurezza** scelto: **Fattori parziali** f / γM (γM pari a 2,0 per impostazione predefinita: valore tondo indicativo di Lapin, non normativo), **Riduzione di capacità** φ · f (φ a compressione, taglio e flessione: tuoi, nessun predefinito), **Tensioni ammissibili** f / FS (FS tuo, nessun predefinito; legge le combinazioni caratteristiche). Senza il proprio fattore, un formato non verifica nulla e lo dichiara.
- **Compressione in testa e al piede**: una sezione non reagente a trazione porta N con eccentricità e solo sulla larghezza t − 2e, quindi N_Rd = Φ · f_d · l · t con Φ = 1 − 2e/t, e = m/n + ea (ea = t/30 per impostazione predefinita). È il blocco di tensioni classico di un materiale non resistente a trazione (analisi di Heyman per la muratura).
- **Compressione con snellezza a metà altezza**, secondo il **metodo Φ** scelto: **Instabilità elastica (come muratura)**, la riduzione usata dalle verifiche di muratura di Lapin, applicata alla terra per analogia; **Semplificato**: Φ = a − b (h_ef/t)², con i tuoi a e b; **La tua tabella k**: Φ = k(h_ef/t, e/t), la tua tabella, interpolata. h_ef = ρ h, con ρ pari a 1 per impostazione predefinita (l'altezza libera).
- **Scorrimento** nel piano del muro: legge di attrito di Coulomb su un letto o uno strato di battitura, τ = c + μσ sulla lunghezza compressa (l'intera lunghezza finché e ≤ l/6, altrimenti 3(l/2 − e)); V_Rd = fattore · τ · t · l_c. **Guaina impermeabile al piede** assume lì μ = 0; **Limite di taglio** limita τ.
- **Flessione nel piano del muro** con N: la zona compressa è un blocco rettangolare di α f_d (α pari a 0,85 per impostazione predefinita, di Lapin), x = N/(α f_d t), M_Rd = N (l − x)/2.
- **Flessione fuori dal piano del muro**, per metro: lo stesso blocco lungo lo spessore, m_Rd = n (t − x)/2. **Consenti il contributo di ft testata** aggiunge il momento elastico di Navier m_Rd = f_t,d t²/6 + n t/6, e si prende il maggiore.
- **Schiacciamento sotto un'asta** che poggia sul muro (una trave, un architrave, un travetto): σ = F/(b a) ≤ f_d, con l'intera reazione d'estremità, b la larghezza dell'asta e a la lunghezza di appoggio (lo spessore del muro per impostazione predefinita).

## Le regole prescrittive

Misurate sul modello a ogni richiesta, ciascuna rispetto al limite impostato in **Valori della terra → Limiti delle regole prescrittive** (nessuno è precaricato: se vuoto, una regola viene misurata ma non riceve un giudizio):

![I valori della terra](shots/earth-values.webp)

- **Spessore**: quello del nucleo.
- **Snellezza h/t**: h è l'altezza del muro meno la fascia di cordolo.
- **Lunghezza libera L/t**: il tratto più lungo tra muri di controvento (che lo incontrano a 60° o più, almeno pari alla **Lunghezza del muro di controvento**); la regola li nomina.
- **Piani** con muri in terra, e **Altezza del muro**.
- **Aperture**: la più larga, la loro somma sulla lunghezza del muro, la distanza minima da un angolo, il maschio murario più stretto tra due aperture.
- **Densità muraria per direzione**: l'area in pianta dei muri in terra (L · t) lungo X e lungo Y (±30°) rispetto ai solai del piano.
- **Cordolo**: una fascia di cordolo in sommità al tipo di muro, oppure una trave lungo la sua sommità; **È richiesto un cordolo** lo rende una regola.
- **Altezza dello zoccolo**: le fasce inferiori del tipo di muro di un materiale diverso dalla terra (una fascia di zoccolo in calcestruzzo).

Un muro in terra su zoccolo in calcestruzzo sotto un cordolo è un normale tipo di muro a fasce: **Aggiungi i tipi di muro indicativi** ne aggiunge quattro, indicativi: Terra battuta 450 su zoccolo in calcestruzzo, Adobe 400 + intonaco in terra 2 × 20, Cob 500, CSEB 300 + intonaco a calce.

## Proprietà del muro e abaco

Un muro in terra selezionato mostra **Verifiche terra (sperimentale)** nelle sue proprietà: regole, verifiche e avviso. Un abaco di tipo **Muri in terra (sperimentale)** inserisce la tabella su una tavola e nel PDF, con l'avviso nell'ultima riga.

Tutto viene ricavato dal modello a ogni richiesta e mai salvato. Ogni modifica dei valori della terra è un solo passo di annullamento (`earth.setProject`); anche un ospite di una sessione condivisa autorizzato a modificare può cambiarli.
