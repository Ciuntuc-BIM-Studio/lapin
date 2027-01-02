/** Ask Lapin's FAQ in Italian (see ../faq.ts): an entry's questions, answer, button and keywords; the UI names are the ones of i18n/it.ts. */
import type { FaqTable } from '../faq';

const IT: FaqTable = {
  units: {
    q: ['Come cambio le unità in metri, centimetri o piedi?', 'Posso lavorare in piedi e pollici?', 'Dove si imposta l’unità di misura?'],
    keywords: ['unita', 'unità', 'misura', 'misure', 'metro', 'metri', 'centimetro', 'centimetri', 'millimetro', 'millimetri', 'piede', 'piedi', 'pollice', 'pollici', 'imperiale', 'metrico', 'lunghezza', 'lunghezze', 'cambiare', 'impostare'],
    a: 'Gestisci → Standard di disegno → Progetto → Unità (o fai clic su Unità in basso nella finestra): millimetri, centimetri, metri, piedi e pollici, o pollici. Tutte le lunghezze nei pannelli, nell’input diretto, nella riga di comando e nelle quote la seguono; il progetto conserva i metri al suo interno, quindi cambiarla non modifica mai il modello. Anche uno stile di quota può avere una sua unità.',
    label: 'Apri Standard di disegno',
  },
  'copy-move': {
    q: ['Come copio un muro?', 'Come sposto un elemento?', 'Trascino un muro e non succede niente'],
    keywords: ['copiare', 'copia', 'copie', 'copio', 'duplicare', 'duplico', 'spostare', 'sposta', 'sposto', 'spostamento', 'trascinare', 'trascino', 'trascina', 'incollare', 'clonare', 'muovere'],
    a: 'Seleziona l’elemento, poi Copia (o digita CO e Invio): fai clic su un punto base e su un secondo punto; continua a copiare finché non premi Invio o Esc. Sposta (M) funziona allo stesso modo. Oppure trascina: trascina la croce al centro di un elemento selezionato per spostarlo, tieni premuto Ctrl (⌘ su Mac) mentre lo trascini per rilasciare una copia. Anche una pressione e un rilascio danno a un comando i suoi due punti.',
    label: 'Avvia Copia',
  },
  'import-dwg-pdf': {
    q: ['Posso importare un DWG o un PDF?', 'Come porto dentro un disegno CAD?', 'Posso ricalcare una pianta di AutoCAD?'],
    keywords: ['importare', 'importo', 'importa', 'importazione', 'dwg', 'dxf', 'pdf', 'autocad', 'cad', 'disegno', 'disegni', 'ricalcare', 'ricalco', 'sfondo', 'pianta', 'piante', 'immagine', 'collegare', 'collegamento'],
    a: 'DXF, sì: Disegno → Importa DXF porta le sue linee nella pianta come disegno a cui puoi agganciarti e che puoi modificare, e spuntare «Come collegamento» nella sua finestra mantiene il DXF collegato in sola lettura (File → Collega IFC fa lo stesso con un IFC). Anche DWG: File → Importa DXF o DWG… legge, nella stessa finestra, un DWG salvato da AutoCAD dal 2004 al 2018 (e dai programmi che scrivono quelle versioni); i suoi tratteggi, le quote, le ellissi e le spline non vengono ancora letti da un DWG, quindi per quelli, o per un DWG più vecchio o del 2007, salvalo come DXF dal tuo programma CAD (Salva con nome → DXF) e importa quello. PDF o immagine: File → Importa PDF o immagine… (o Disegno → PDF o immagine) lo porta dentro per ricalcarlo; le linee di un PDF vettoriale entrano come disegno nella scala in cui è stato disegnato (Disegnato in 1:), le sue immagini e qualsiasi PNG o JPEG come immagini trasparenti, e Disegno → Scala immagine dà a un’immagine la sua dimensione a partire da due punti.',
    label: 'Importa DXF',
  },
  'roof-gables': {
    q: ['Come faccio un timpano su un tetto?', 'Come faccio una mansarda o un tetto a falde spezzate?', 'Perché un muro attraversa il tetto?'],
    keywords: ['tetto', 'tetti', 'copertura', 'coperture', 'timpano', 'timpani', 'frontone', 'mansarda', 'mansarde', 'spezzato', 'spezzata', 'falda', 'falde', 'gronda', 'pendenza', 'sporto', 'muro', 'muri', 'attraversa'],
    a: 'Seleziona il tetto: la sua sezione nell’ispettore ha la forma (a padiglione, a due falde, a una falda, mansarda, piano), la pendenza e ogni bordo con il suo tipo (gronda o timpano), pendenza e sporto. Una mansarda con bordi a timpano è un tetto a falde spezzate. I muri del livello del tetto si fermano sotto di esso e salgono da soli fino ai suoi timpani; un muro di un altro livello lo segue dopo Architettura → Collega al tetto (AR).',
    label: 'Vai alla scheda Architettura',
  },
  levels: {
    q: ['Come aggiungo un livello o ne cambio l’altezza?', 'Come creo un nuovo piano?', 'Dove si impostano le quote dei livelli?'],
    keywords: ['livello', 'livelli', 'piano', 'piani', 'altezza', 'altezze', 'quota', 'quote', 'interrato', 'seminterrato', 'base', 'superiore', 'elevazione', 'aggiungere', 'aggiungo'],
    a: 'Nel browser del progetto, Livelli → + aggiunge un livello sopra. Seleziona un livello per vedere nell’ispettore il suo livello di base e il suo livello superiore, sopra o sotto ±0,00; la sua altezza è quella che c’è tra i due. Spostare la base lascia il livello superiore dov’è.',
  },
  'sheets-pdf': {
    q: ['Come stampo o esporto in PDF?', 'Come preparo una tavola?', 'Come esporto le tavole?'],
    keywords: ['stampare', 'stampo', 'stampa', 'stampe', 'pdf', 'esportare', 'esporto', 'esporta', 'esportazione', 'tavola', 'tavole', 'foglio', 'fogli', 'carta', 'dxf', 'impaginazione', 'cartiglio'],
    a: 'Nel browser del progetto, Tavole → + crea una tavola; trascina le viste su di essa. Nella barra di una tavola, PDF e DXF la esportano. Le viste mantengono la loro scala e restano collegate al modello.',
  },
  walls: {
    q: ['Come disegno i muri?', 'Come cambio il tipo di un muro?'],
    keywords: ['muro', 'muri', 'parete', 'pareti', 'disegnare', 'disegno', 'disegna', 'tipo', 'tipi', 'strati', 'strato', 'spessore', 'spessori', 'tramezzo'],
    a: 'Architettura → Muro (o digita WA): fai clic sull’inizio e poi su ogni angolo; Invio o Esc termina. Gli angoli si uniscono da soli. Il tipo (i suoi strati e il suo spessore) si sceglie nella barra mentre disegni, o si cambia per un muro selezionato nell’ispettore; Architettura → Tipi di muro modifica i tipi.',
    label: 'Disegna un muro',
  },
  stairs: {
    q: ['Come faccio una scala?', 'Come disegno una scalinata?', 'Come cambio la forma o i gradini di una scala?'],
    keywords: ['scala', 'scalinata', 'scalinate', 'gradino', 'gradini', 'scalino', 'scalini', 'alzata', 'alzate', 'pedata', 'pedate', 'rampa', 'rampe', 'pianerottolo', 'pianerottoli', 'chiocciola', 'elicoidale', 'ringhiera', 'parapetto'],
    a: 'Architettura → Scala (ST): fai clic sul piede della scala (il centro della sua prima alzata) e poi su un punto nella direzione in cui sale; per una scala a L o a U un terzo clic, a sinistra o a destra, fissa da che parte gira. Sale dal suo piano a quello sopra, e Lapin calcola alzate e pedate a partire dall’altezza e dalle regole del tipo. La sua forma (dritta, con pianerottolo, a L, a U, con gradini a ventaglio, a chiocciola, curva…), larghezza, regole e ringhiera vengono dal tipo: Architettura → Tipi di scala, e Scala da schizzo disegna qualsiasi contorno.',
    label: 'Disegna una scala',
  },
  'save-open': {
    q: ['Come salvo il mio progetto?', 'Dov’è il mio file?', 'Come apro un progetto?'],
    keywords: ['salvare', 'salvo', 'salva', 'salvataggio', 'aprire', 'apro', 'apri', 'file', 'progetto', 'progetti', 'scaricare', 'scarico', 'perso', 'persa', 'recuperare', 'recupero', 'ripristinare'],
    a: 'File → Salva (Ctrl S) scrive un file .lapin. Sul desktop lo salva dove hai scelto; nel browser Chrome ed Edge salvano nello stesso file, Safari e Firefox lo scaricano. Il lavoro non salvato viene conservato man mano: dopo un arresto anomalo la schermata iniziale offre di recuperarlo.',
  },
  sections: {
    q: ['Come faccio una sezione?', 'Come faccio i prospetti?'],
    keywords: ['sezione', 'sezioni', 'taglio', 'tagli', 'prospetto', 'prospetti', 'facciata', 'facciate', 'alzato', 'alzati', 'vista', 'viste', 'sezionare'],
    a: 'Nel browser del progetto, Sezioni → + e disegna la linea di taglio in una pianta (due clic e poi il lato verso cui guarda); Prospetti → + crea i quattro prospetti. Ognuno si apre come scheda e viene disegnato a partire dal modello, sempre aggiornato.',
  },
};

export default IT;
