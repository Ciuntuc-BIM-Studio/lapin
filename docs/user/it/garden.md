---
title: Orto e piccola azienda agricola (sperimentale)
order: 52.2
summary: Sperimentale. Aiuole da orto, filari e appezzamenti coltivati con specie comuni in Romania, tunnel e semplici serre sopra di essi, conteggiati e disegnati in pianta e in 3D. Valori indicativi, gratuiti e non commerciali.
---

> **Sperimentale.** Prima fase di un piano più ampio (calendario, sole e suolo, consociazioni, acqua, resa): valori e comportamento cambieranno. Ogni valore di coltura e serra è **indicativo**: verificalo per luogo, varietà e fornitore, e modificalo. Una serra qui **non è un progetto strutturale**: verifica telaio, ancoraggio e copertura per il vento e la neve del tuo sito. Offerto gratuitamente e senza finalità commerciali.

Il gruppo **Orto** della scheda **Sito** disegna un orto o una piccola azienda agricola sul terreno: aiuole, filari e appezzamenti coltivati, con tunnel e serre sopra di essi. Lapin conteggia le piante, le superfici e il primo raccolto, nonché archi, film, pannelli e picchetti delle serre, a ogni richiesta, da quanto è disegnato.

![Un orto: aiuole a zone, una fila di pomodori, un campo di mais e un tunnel pieno di aiuole](shots/garden-plan.webp)

## Aiuole, filari e appezzamenti

- **Aiuola dell’orto** (GD): il suo contorno, seminato a file trasversali con la coltura scelta.
- **Fila di coltura** (GW): un percorso, una coltura lungo di esso, una o più file affiancate.
- **Appezzamento** (GF): un contorno seminato con una coltura da pieno campo (mais, patate, frumento).

Mentre uno strumento è attivo, Proprietà mostra la coltura che semina. Un'aiuola viene seminata a file lungo il lato più lungo, oppure nella direzione indicata (**Direzione delle file**), rientrando dai bordi di mezzo interfila, con tante piante quante ne entrano secondo la spaziatura sulla fila e tra le file della coltura.

Un'aiuola può essere divisa in **zone** affiancate: ogni zona ha una coltura, la propria quota di larghezza dell'aiuola e una spaziatura propria o della coltura. **Sollevato di** solleva un'aiuola rialzata, disegnandone il terriccio sotto le piante. **Data di impianto** determina il primo raccolto (la data più i giorni della coltura). **Seme** è la variante di disposizione dell'aiuola: lo stesso seme genera sempre l'aiuola nello stesso modo, un altro sposta leggermente le piante senza mai cambiarne il numero.

![Le zone di un'aiuola, le sue piante e il suo primo raccolto](shots/garden-bed-properties.webp)

Le piante poggiano sul terreno (vedi [Il sito e i suoi dati](site.md)), altrimenti sul piano. Trascina le maniglie sul contorno di un'aiuola per modificarla; ogni modifica è un solo passo di annullamento.

## Che cosa viene conteggiato

Nulla viene salvato: piante e superficie di ogni coltura, file e loro lunghezza, e il primo raccolto vengono calcolati ogni volta che vengono richiesti. Compaiono in Proprietà, nelle quantità (`Lapin_GardenQuantities`) e nell'**Calendario dell’orto** (Esecuzione → Abachi…): una riga per aiuola e coltura, con i totali.

## La libreria delle colture

**Libreria delle colture** elenca circa settantaquattro colture comuni in Romania: ortaggi (mais, patate, pomodori, peperoni, cetrioli, fagioli, cipolle, aglio, cavoli, carote, prezzemolo, aneto, lattuga, zucchine, zucche, girasoli…), colture da pieno campo, erbe aromatiche, fiori (tagete, calendule, zinnie, petunie, rose, tulipani, lavanda…) e fragole, ciascuna con nome inglese, rumeno e latino, famiglia, altezza, ampiezza, spaziatura, giorni al raccolto, esposizione al sole, resistenza al gelo e pH del suolo.

![La libreria delle colture](shots/garden-crop-library.webp)

I valori sono una tabella indicativa propria di Lapin, arrotondata dalla comune pratica orticola. Modifica una coltura e fai clic su **Salva in questo progetto**: il progetto conserva una propria copia, che le sue aiuole poi utilizzano; **Torna ai valori di Lapin** ripristina quelli di Lapin. Aggiungi colture tue ed **Esporta…** o **Importa…** le colture del progetto come file per portarle in un altro progetto.

## Tunnel e serre

**Serra** (GH) disegna un tunnel o una serra del tipo scelto: due punti lungo un lato lungo, poi un terzo dal lato su cui si estende (la sua larghezza). Il retro di una serra addossata è il lato disegnato per primo. Mentre lo strumento è attivo, Proprietà mostra il tipo che disegna e l'anteprima del motore.

Quattro tipologie: tunnel ad arco tondo (semicerchio, o semiellisse quando l'altezza non è metà della larghezza), tunnel ad arco gotico (a sesto acuto), serra a doppia falda e serra addossata. **Tipi di serra** apre il configuratore: i sei tipi di Lapin (un tunnel 6 × 20 m ogni 1,5 m, uno ellittico 4 × 10 m, uno gotico 8 × 30 m, una serra in policarbonato 3 × 4 m, una in vetro e legno 3,2 × 6 m, una addossata 2 × 4 m) e quelli del progetto, con l'anteprima del motore in pianta, sezione e 3D.

![Il configuratore di serra](shots/garden-greenhouse-types.webp)

Un tipo definisce larghezza, lunghezza e altezza, piedritti o pareti laterali, passo degli archi o dei telai, profili (tubo tondo o rettangolare, legno), arcarecci e campate controventate, copertura (film in polietilene a uno o due strati, lastre di policarbonato o vetri), porte su ciascuna testata, aperture laterali arrotolabili e sportelli di aerazione, e ancoraggio (picchetti infissi nel terreno, profilo di base su picchetti, cordolo continuo in calcestruzzo). La serra disegnata conserva la propria lunghezza e larghezza; le maniglie ne spostano le estremità e i lati, e **Ruota** o **Rotazione** la ruotano.

Un'aiuola il cui centro cade sotto una serra è **protetta**. **Riempi di aiuole** dispone le aiuole lungo la serra con i camminamenti tra di esse, in un solo passaggio.

![Le quantità di un tunnel](shots/garden-greenhouse-properties.webp)

Che cosa misura una serra, in modo indicativo: archi o telai, aste per ruolo e profilo con lunghezza e peso, film (sviluppo sull'arco compreso l'interramento, rotolo da ordinare, superficie con sormonti e testate) oppure i pannelli in cui ogni falda è tagliata e le lastre da cui provengono, porte, sportelli e picchetti, area coperta, volume d'aria e aiuole sottostanti. In Proprietà, in `Lapin_GreenhouseQuantities`, nell'**Abaco delle serre** e in **Aste della serra**.

## In 3D

Le piante sono disegnate una per una, altrimenti come strisce di fila, oppure come un blocco per zona in un campo esteso. Nella vista realistica, le file di ortaggi, il mais e i fiori crescono come piante dettagliate. Una serra mostra i suoi telai, porte e sportelli, e la copertura trasparente.

![L'orto in 3D](shots/garden-3d.webp)

## In IFC

Un'aiuola è un `IfcGeographicElement` (VEGETATION), come le piantumazioni. Una serra è un `IfcElementAssembly` (Polytunnel, Gothic polytunnel, Gable greenhouse, Lean-to greenhouse) composto da aste, coperture o lastre, porte, finestre (sportelli), ancoraggi al suolo e fondazione; ogni parte mantiene il proprio GlobalId quando cambiano i valori della serra.

## L'estensione Orto

L'orto era stato inizialmente offerto come estensione *Garden and small farm (experimental)*. Ora Lapin lo integra nativamente: i progetti creati con l'estensione si aprono invariati, e l'estensione, se installata, viene lasciata disattivata all'avvio (**Estensioni** ne spiega il motivo). Disinstallala da lì.
