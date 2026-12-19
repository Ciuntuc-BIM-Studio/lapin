---
title: Classificazioni e parametri
order: 91
summary: Uniclass, OmniClass, CCI o i codici propri dello studio su elementi e tipi, note chiave, parametri definiti una volta per tutto il progetto e come arrivano in IFC e nelle etichette.
---

Una classificazione assegna a ogni elemento un codice preso da un sistema usato dal tuo studio o dal tuo paese: Uniclass `Ss_25_10`, un numero OmniClass, un codice CCI, una nota chiave tua. **Gestisci → Impostazioni del progetto… → Classificazioni…** raccoglie i sistemi e i parametri condivisi del progetto.

![Gestisci → Impostazioni del progetto… → Classificazioni](shots/classifications-dialog.webp)

> Lapin non include **alcun sistema di classificazione**: le relative licenze spettano a te. Importi un sistema da una tabella che possiedi oppure ne crei uno tuo.

## Sistemi

La scheda **Sistemi** elenca le classificazioni del progetto, ciascuna con il numero di voci e con quanti elementi e tipi la usano.

1. **Nuovo** crea un sistema vuoto. Dagli un nome e compila la sua **Fonte** (a chi appartiene: l’editore, lo studio) e la sua **Edizione**.
2. **Importa voci da tabella…** legge un file CSV o Excel, oppure celle incollate: un codice, un titolo e il codice del padre. Vedi *Importa tabella…* per come le colonne vengono abbinate, viste in anteprima e importate.
3. L’albero mostra le voci; **Trova un codice o un titolo** esegue una ricerca al suo interno.
4. **Classifica elementi da tabella…** assegna i codici a molti elementi in una volta: una tabella di elementi (per GlobalId, sigla o nome) e dei relativi codici in questo sistema.
5. **Esporta CSV…** scrive il sistema indietro come CSV che Lapin rilegge. **Elimina** rimuove un sistema con i suoi codici (chiede conferma, indicando quanti elementi e tipi perdono i propri).

## Codici su elementi e tipi

Seleziona un elemento: **Proprietà → Classificazione** ha **Classifica…**. Scegli un sistema, cerca il codice nel suo albero, fai clic su di esso. Ciascun sistema ha un codice su un elemento; la **×** accanto toglie il codice. Più elementi selezionati dello stesso tipo lo ricevono insieme.

Il codice di un tipo appartiene al tipo: gli elementi del tipo lo portano con sé a meno che non abbiano un codice proprio.

![Il gruppo Classificazione nelle Proprietà](shots/classification-properties.webp)

### Note chiave

Un sistema non deve per forza provenire da un editore. Quando cerchi un codice che il sistema non ha, **Usa “…” come nuovo codice** lo aggiunge al sistema come voce tua, con il titolo che digiti dopo il codice (`K12 Giunto tagliafuoco`). Le note chiave dello studio crescono man mano che le usi.

## Nelle etichette

Un’etichetta, un abaco o un testo legge il codice: `{classification.code}` e `{classification.title}` scrivono il primo codice che possiede l’elemento, `{classification.Uniclass}` il codice del sistema con quel nome.

## IFC

Le classificazioni escono in IFC così come le conserva IFC stesso: ciascun sistema come `IfcClassification`, ciascun codice come `IfcClassificationReference` associato agli elementi e ai tipi che lo portano (con i riferimenti dei padri annidati). Quando Lapin apre un file IFC che le contiene, ogni classificazione diventa un sistema del progetto e ogni riferimento una delle sue voci, applicata agli elementi e ai tipi a cui è collegato. Un modello Lapin conserva i suoi codici attraverso IFC e ritorno.

## Parametri condivisi

La scheda **Parametri condivisi** conserva le definizioni dei parametri del progetto, così che un parametro significhi la stessa cosa ovunque: etichette, abachi e tipi lo riconoscono dal nome.

Una definizione ha un **Nome**, un **Tipo** (testo, numero, lunghezza, area, angolo, booleano o scelta), l’**Insieme di proprietà** in cui va in IFC (vuoto: `Lapin_Parameters`; un tuo insieme non inizia mai con `Pset_`, che IFC riserva ai propri), le **Scelte** per un parametro di scelta (separate da virgole) e una **Descrizione**. **Nuovo** apre il modulo, **Aggiungi** o **Salva** lo conserva, e un clic su un nome lo modifica. Rimuovere una definizione lascia invariati i parametri già presenti sugli elementi.

Un parametro che aggiungi nelle Proprietà con il nome di una definizione ne prende il tipo e l’insieme. **Esporta .lapinparams…** e **Importa .lapinparams…** portano le definizioni in un altro progetto.

![Parametri condivisi](shots/classifications-params.webp)
