import { describe, expect, it } from 'vitest';
import { FAQ, ask, normalise, loadFaqText, view, type FaqTable } from './faq';
import { LANGUAGES, type Lang } from '../i18n';

const best = (q: string) => ask(q)[0]?.entry.id;

describe('Ask Lapin', () => {
  it('answers the testers\' reports in their own words', () => {
    expect(best('Needs unit change option (m/Ft)')).toBe('units');
    expect(best('import of dwg/pdf should be allowed')).toBe('import-dwg-pdf');
    expect(best("Can't modify walls: I select a wall and try to drag a copy and nothing happens")).toBe('copy-move');
    expect(best('Material Joints not working in aligned walls')).toBe('material-joints');
    // Forum topic #48.
    expect(best('Cannot find Garage Doors: I want to use a garage door (steel sectional panel lift door - Australia) in my project')).toBe('garage-doors');
    expect(best('roller door')).toBe('garage-doors');
    expect(best('cum pun o usa de garaj')).toBe('garage-doors');
    expect(best('convert dxf file into a locked layer for guidance! I imported my dxf file. I want to lock the entire dxf file into a group')).toBe('dxf-locked-guide');
    expect(best('how to create 2 pane, 3 pane , 4 pane windows? I want to edit a 2 pane window to 2,3,4,6 pane windows with openable shutters.')).toBe('window-panels');
    expect(best('Window Safety grilles: it would be very cool to add window safety grilles to my windows as it is common in india')).toBe('window-dressings');
    expect(best('Mansard roof looks odd, gable walls not cut')).toBe('roof-gables');
    expect(best("I can't seem to move the ground from one level to another, even though I changed it's placement in the properties menu. I also tried to move it manually, and didn't work")).toBe('terrain-height');
    expect(best('I expected to be able to edit the column type that I created. I typed a dimension wrong and wanted to corect the mistake.')).toBe('edit-structure-type');
    expect(best("is it possible to edit the text font and size and style of the tags ( matching the studio's styles). i have attached an online reference of what i expected.")).toBe('tag-text-style');
    expect(best('I want to make a custom title block. To look like the official Finnish title block. I cannot do it?')).toBe('title-block');
    expect(best("I can't figure out how to make Levels invisible in 3D view so that I can navigate around in 3D. At the moment I can only watch the whole building at once.")).toBe('storeys-3d');
    expect(best('hope in the next release we can easily copy elements to multiple levels at once')).toBe('copy-to-storeys');
    expect(best('copy elements to several storeys')).toBe('copy-to-storeys');
    // Report #96, in the tester's words.
    expect(best('Different types of balcony: Juliet balcony, loggia balcony, stacked balcony, mezzanine balcony')).toBe('balconies');
    expect(best('how do I make a loggia')).toBe('balconies');
    expect(best('Customizable elevator with a configurator: architects adjust the dimensions by building type, traffic and accessibility')).toBe('elevators');
    expect(best('elevator kinds: small residential, standard passenger, hospital, goods, hydraulic, MRL, panoramic glass, home lift')).toBe('elevators');
    expect(best('cum pun un lift pentru scaun rulant')).toBe('elevators');
    // Report #104, in the tester's words.
    expect(best('Moving 3D object and make it snap to the area desired: move the object smoothly on the desired area')).toBe('move-3d');
    expect(best('cum mut o scara in 3D pe coltul placii')).toBe('move-3d');
    // Report #105, in the tester's words.
    expect(best('Make the architecture components addable and editable in the 3D viewport. Sometimes the user may have to work fully in 3D, not just in plan.')).toBe('place-3d');
    expect(best('cum desenez pereti in 3D')).toBe('place-3d');
    expect(best('I was expecting the same dragging and dropping of components like in the plan viewport into the 3D viewport as well')).toBe('place-3d');
    // Report #123, in the tester's words (Spanish) and the other languages.
    expect(best('como cambiar a otro lado la interfaz')).toBe('panel-sides');
    expect(best('cum pun proprietățile în stânga și browserul în dreapta')).toBe('panel-sides');
    expect(best('put the project browser on the right and properties on the left')).toBe('panel-sides');
    expect(best('comment mettre les propriétés à gauche et le navigateur à droite')).toBe('panel-sides');
    expect(best('wie verschiebe ich die Eigenschaften auf die linke Seite')).toBe('panel-sides');
    expect(best('como mover o painel de propriedades para a esquerda')).toBe('panel-sides');
    expect(best('Include Bay, Bow and Box windows for better window design customization. Make every component customizable.')).toBe('bay-windows');
    expect(best('various sunshade design types, with customizable shapes, dimensions, materials and projection lengths, to improve façade aesthetics, control sunlight, and energy efficiency')).toBe('sunshades');
  });

  it('answers in Romanian, with or without diacritics', () => {
    expect(best('cum ascund taburile pe care nu le folosesc')).toBe('workspaces');
    expect(best('I only want to see the structure and rebar tabs')).toBe('workspaces');
    expect(best('cum schimb unitățile în picioare')).toBe('units');
    expect(best('cum schimb unitatile')).toBe('units');
    expect(best('copiere perete')).toBe('copy-move');
    expect(best('cum pun obloane la fereastra')).toBe('window-dressings');
    expect(best('fereastra cu trei canate')).toBe('window-panels');
    expect(best('cum blochez desenul dxf ca ghidaj')).toBe('dxf-locked-guide');
    expect(best('cum fac o secțiune')).toBe('sections');
    expect(best('vreau să export pdf')).toBe('sheets-pdf');
    expect(best('cum pun o textură proprie pe un material')).toBe('textures');
    expect(best('import my own .pat hatch patterns')).toBe('pat');
    expect(best('is there a user manual?')).toBe('guide');
    expect(best('unde gasesc documentatia')).toBe('guide');
    expect(best('how do I colour rooms by function')).toBe('rooms');
    expect(best('cum colorez încăperile pe plan')).toBe('rooms');
    expect(best('cum ascund etajele în 3D')).toBe('storeys-3d');
    expect(best('cum copiez elemente pe mai multe etaje')).toBe('copy-to-storeys');
    expect(best('copiere pe mai multe niveluri deodată')).toBe('copy-to-storeys');
    expect(best('cum fac un bovindou')).toBe('bay-windows');
    expect(best('how do I draw a line on a face in 3D like sketchup')).toBe('studio-sketch-3d');
    expect(best('cum desenez o linie pe fata in 3D')).toBe('studio-sketch-3d');
    expect(best('is there a tape measure with guides like sketchup')).toBe('studio-sketch-3d');
    expect(best('parasolar cu lamele peste fereastra')).toBe('sunshades');
    expect(best('how do I orbit the 3D view')).toBe('navigate');
    expect(best('cum cobor terenul')).toBe('terrain-height');
    expect(best('cum modific un tip de stalp')).toBe('edit-structure-type');
    // Report #44, in the tester's words, and the question as the user put it.
    expect(best('How to change the overlap 2D annotation objects')).toBe('draw-order');
    expect(best('how do I change which drawing is on top')).toBe('draw-order');
    expect(best('cum schimb ce desen e deasupra')).toBe('draw-order');
    expect(best('cum trimit hasura in spate')).toBe('draw-order');
    // Report #92.
    expect(best('usually the opening height is displayed below the dimension line')).toBe('opening-height');
    expect(best('cum arat inaltimea golului sub cota')).toBe('opening-height');
    expect(best('pot să-mi fac propriul cartuș?')).toBe('title-block');
    expect(best('can I make my own title block')).toBe('title-block');
    expect(best('cum fac un balcon in consola')).toBe('balconies');
    expect(best('cum pun o logie in perete')).toBe('balconies');
    // Report #108.
    expect(best('3D preview of the window in the configurator')).toBe('joinery-3d-preview');
    expect(best('previzualizare 3D a ferestrei in configurator')).toBe('joinery-3d-preview');
    // Report #114, in the tester's words.
    expect(best('Please add wall opening edit window')).toBe('wall-opening-edit');
    expect(best('I am not able to edit other elements once I select the type of wall opening, once that is chosen it is fixed')).toBe('wall-opening-edit');
    expect(best('If I want to change that opening to another type I must be able to edit it like how we edit doors and windows')).toBe('wall-opening-edit');
    expect(best('cum transform un gol in fereastra')).toBe('wall-opening-edit');
    // Point clouds (decision 395).
    expect(best('how do I import a point cloud')).toBe('point-clouds');
    expect(best('can I open a LAZ or E57 laser scan')).toBe('point-clouds');
    expect(best('cum import un nor de puncte')).toBe('point-clouds');
    expect(best('ReCap RCP scan')).toBe('point-clouds');
    expect(best('how do I trace walls over a point cloud in plan')).toBe('point-cloud-views');
    expect(best('hide the vegetation of the scan')).toBe('point-cloud-views');
    expect(best('cum ascund vegetatia scanarii')).toBe('point-cloud-views');
    // Report #113, in the tester's words.
    expect(best('Can we retain the imported DXF?')).toBe('dxf-kept');
    expect(best('instead of continuously reimporting the dxf whenever opening the program, is it possible to leave the dxf alone')).toBe('dxf-kept');
    expect(best('every time when I close and reopen Lapin I have to import and group the floor plans')).toBe('dxf-kept');
    expect(best('de ce dispare dxf-ul cand redeschid proiectul')).toBe('dxf-kept');
    // Report #107, in the tester's words.
    expect(best('not able to edit wall dimensions individually')).toBe('wall-thickness');
    expect(best('how do I change the thickness of one wall')).toBe('wall-thickness');
    expect(best('cum schimb grosimea unui singur perete')).toBe('wall-thickness');
    // Reports #55 and #57.
    expect(best('a provision for customizable bathroom ventilators and fan like in the reference')).toBe('exhaust-fans');
    expect(best('cum pun un ventilator in baie')).toBe('exhaust-fans');
    expect(best('basic building gate components customizable to the user')).toBe('gates');
    expect(best('how do I draw a sliding gate')).toBe('gates');
    expect(best('cum fac o poarta culisanta la gard')).toBe('gates');
    // Decision 371: a PDF or an image to trace over.
    expect(best('can I import a pdf to trace over')).toBe('import-dwg-pdf');
    expect(best('pot importa un pdf ca sa il calchiez')).toBe('import-dwg-pdf');
    // Decision 391: Visibility / Graphics as in Revit.
    expect(best('how do I hide rebar in a linked model')).toBe('visibility-graphics');
    expect(best('cum ascund finisajele peretilor in plan')).toBe('visibility-graphics');
    expect(best('visibility graphics like revit')).toBe('visibility-graphics');
    // Decisions 400–402, in the requester's words: links' rebar and finishes, the detail level.
    expect(best("architects don't want to see rebars")).toBe('link-rebar-finishes');
    expect(best("engineers don't want to see wall and floor finishings")).toBe('link-rebar-finishes');
    expect(best('arhitectii nu vor sa vada armaturile')).toBe('link-rebar-finishes');
    expect(best('what does the detail level change')).toBe('detail-level');
    expect(best('planul 1:50 arata la fel la detaliu fin')).toBe('detail-level');
    // Decision 404: the level of development, never by the scale; steel as lines.
    expect(best('what is LOD 300 in a view')).toBe('detail-level');
    expect(best('nivelul de dezvoltare al vederii')).toBe('detail-level');
    expect(best('draw steel members as single lines')).toBe('detail-level');
    // Decision 394: graphic overrides.
    expect(best('how do I make the walls halftone in one view')).toBe('visibility-graphics');
    // Decision 393: annotation and imported categories, view filters.
    expect(best('how do I hide the dimensions in one view')).toBe('view-filters');
    expect(best('filtru dupa parametru')).toBe('view-filters');
    expect(best('turn off a dxf layer in one view')).toBe('view-filters');
    // Report #106.
    expect(best('PUT THE IMPORTED DXF FILE INTO PLAN AND 3D VIEWPORTS')).toBe('dxf-in-3d');
    expect(best('nu vad dxf-ul importat in vederea 3D')).toBe('dxf-in-3d');
    expect(best('can I trace walls over a dxf in 3d')).toBe('dxf-in-3d');
    // Report #112, in the tester's words.
    expect(best('Is it possible to create an arched window with no bars in between?')).toBe('arched-casement');
    expect(best('fereastra in arc fara traversa, canatul sa urmeze arcul')).toBe('arched-casement');
    // Report #109, in the tester's words.
    expect(best('Winder step, then step and then winder')).toBe('winder-stair');
    expect(best('scara in U cu trepte balansate in ambele colturi')).toBe('winder-stair');
  });

  it('finds the most asked entries in the interface\'s other languages', () => {
    // Three testers' questions, in their own words.
    expect(best('como cambio las unidades')).toBe('units');
    expect(best('como cambio  a unidades en metros')).toBe('units');
    expect(best('¿cómo cambio las unidades?')).toBe('units');
    expect(best('puedo trabajar en pies y pulgadas')).toBe('units');
    expect(best('como mudar as unidades para metros')).toBe('units');
    expect(best('comment changer les unités')).toBe('units');
    expect(best('come cambiare le unità di misura')).toBe('units');
    expect(best('wie ändere ich die Einheiten')).toBe('units');
    expect(best('jak zmienić jednostki')).toBe('units');
    expect(best('hvordan ændrer jeg enheder')).toBe('units');
    expect(best('如何更改单位')).toBe('units');
    expect(best('¿dónde está el manual?')).toBe('guide');
    expect(best('como dibujo un muro')).toBe('walls');
    expect(best('como guardar el proyecto')).toBe('save-open');
    expect(best('cómo hago una sección')).toBe('sections');
    expect(best('如何打印图纸')).toBe('sheets-pdf');
  });

  it('answers the testers\' reports #110 and #111', () => {
    expect(best('the lines are invisible in the dark theme')).toBe('dark-theme');
    expect(best('cum trec la tema intunecata')).toBe('dark-theme');
    expect(best('Apply a style not changing when I select a style')).toBe('style-select');
    expect(best('ce stil are fereastra')).toBe('style-select');
    // Decision 399: a stair snapped onto a floor's corner in 3D, lifted by the finish; a point cloud's slice for facades.
    expect(best('why is my stair lifted a few centimetres when I move it onto the floor corner in 3D?')).toBe('move-3d');
    expect(best('de ce urcă scara când o mut pe colțul plăcii în 3D?')).toBe('move-3d');
    expect(best('how do I make the point cloud slice thicker for facades?')).toBe('point-cloud-views');
  });

  it('answers the testers\' reports #115 to #118', () => {
    expect(best('drawing an element not following elevation')).toBe('element-elevation');
    expect(best('to have element coordinates to change their elevation')).toBe('element-elevation');
    expect(best('unde setez decalajul fata de nivel')).toBe('element-elevation');
    expect(best('strip footing with wall. when modeling it is sometimes useful to only model the concrete element, not the wall')).toBe('strip-footing-alone');
    expect(best('cum desenez o fundatie continua fara perete')).toBe('strip-footing-alone');
    expect(best('Pad footing elements added show only in 3D, not in the plan')).toBe('footings-in-plan');
    expect(best('pad footings not showing in 2D')).toBe('footings-in-plan');
    expect(best('de ce nu apar fundatiile izolate in plan')).toBe('footings-in-plan');
    expect(best('Unknown command "civil.dxfPointLayers" importing terrain points from a DXF')).toBe('dxf-survey-points');
    expect(best('DXF exported from QGIS in EPSG:2154 Lambert-93')).toBe('dxf-survey-points');
  });

  it('says why the storeys changed after an import (decision 406)', () => {
    expect(best('why did my storeys change after importing an IFC?')).toBe('import-storeys');
    expect(best('unde a disparut parterul dupa import')).toBe('import-storeys');
    expect(best('the imported storey has the wrong level')).toBe('import-storeys');
  });

  it('answers the testers of reports #76 and #124 in their own words', () => {
    expect(best('Important are parameters: U-value, g-value, safety glass, fire rating, fittings, in separate dialogue boxes as free text')).toBe('joinery-data');
    expect(best('cum pun valoarea U si sticla de siguranta la o fereastra ca text liber')).toBe('joinery-data');
    expect(best('The position of window from exterior wall finish is not there, should be a value, for example 50 mm from ext. wall')).toBe('joinery-position');
    expect(best('cum setez pozitia ferestrei in perete fata de finisajul exterior')).toBe('joinery-position');
    expect(best('Normal metal 15 degree exterior sill does not work, it does not cut the wall')).toBe('sill-slope');
    expect(best('solbancul exterior inclinat nu taie peretele')).toBe('sill-slope');
    expect(best('Is it possible to create more kitchen types like: Galley, L shaped, U shaped, island and peninsula')).toBe('kitchen-layouts');
    expect(best('vreau o bucatarie cu insula si peninsula in forma de U')).toBe('kitchen-layouts');
  });

  it('says nothing to what it does not know', () => {
    expect(ask('weather tomorrow in Paris')).toEqual([]);
    expect(ask('can I render photorealistic images with ray tracing?')).toEqual([]);
    expect(ask('')).toEqual([]);
  });

  it('explains where a profile\'s real shape shows', () => {
    expect(best('why does my aluminium profile not show in the window frame')).toBe('profile-real-shape');
    expect(best('steel beams drawn with sharp corners no root fillets')).toBe('profile-real-shape');
    expect(best('de ce grinzile metalice au colturi drepte fara racordari')).toBe('profile-real-shape');
  });

  it('points to the profile libraries for profiles Lapin does not ship', () => {
    expect(best('how do I import AISC steel profiles')).toBe('profile-libraries');
    expect(best('I need W shapes from my supplier catalogue')).toBe('profile-libraries');
    expect(best('cum import o biblioteca de profile dintr-un tabel')).toBe('profile-libraries');
    expect(best('what does newer in library mean')).toBe('profile-update');
    expect(best('mi s-a schimbat biblioteca de profile cum actualizez proiectul')).toBe('profile-update');
  });

  it('points to Quick select for selecting by a parameter or property value (report #179)', () => {
    expect(best('how do I select all elements whose parameter equals a value')).toBe('select-by-parameter');
    expect(best('select by internal type or IFC type')).toBe('select-by-parameter');
    expect(best('cum selectez toate elementele dupa o proprietate')).toBe('select-by-parameter');
  });

  it('answers the testers\' reports #126 to #130', () => {
    expect(best('Dimension line rotates: I moved the end point of the grid lines and one of the dimension lines rotated')).toBe('dimension-grid-line');
    expect(best('de ce se roteste cota cand mut capatul axei')).toBe('dimension-grid-line');
    expect(best('Rotate the tags: more flexibility if I could rotate the tag, or align it to the element')).toBe('tag-rotate');
    expect(best('cum aliniez eticheta la element')).toBe('tag-rotate');
    expect(best('When placing a tag, the tagged element highlights')).toBe('tag-highlight');
    expect(best('cum vad ce element etichetează eticheta')).toBe('tag-highlight');
    expect(best('Edit Curtain Wall Profile, similar to Revit')).toBe('curtain-wall-boundary');
    expect(best('cum fac un perete cortina cu fronton')).toBe('curtain-wall-boundary');
    expect(best('Custom aluminium profiles for curtain wall mullions and transoms')).toBe('curtain-member-profiles');
    expect(best('how do I assign a profile to selected mullions only')).toBe('curtain-member-profiles');
    expect(best('cum folosesc un profil de aluminiu propriu la montanti')).toBe('curtain-member-profiles');
  });

  it('answers the testers\' reports #140 and #142', () => {
    expect(best('I could not move the dialogue window away from the modelling space')).toBe('dialog-move');
    expect(best('cum mut fereastra de dialog')).toBe('dialog-move');
    expect(best('cambiar la visualización a trasparente')).toBe('xray-view');
    expect(best('how do I make the 3D view transparent')).toBe('xray-view');
    expect(best('cum fac vederea transparenta')).toBe('xray-view');
  });

  it('keeps its entries whole: ids unique, both languages, keywords already plain', () => {
    expect(new Set(FAQ.map((e) => e.id)).size).toBe(FAQ.length);
    for (const e of FAQ) {
      expect(e.q.length && e.qRo.length && e.a && e.aRo).toBeTruthy();
      for (const k of e.keywords) expect(normalise(k)).toBe(k);
    }
  });

  it('answers the tape question and the explode question in every interface language (reports #119, #121)', () => {
    // Report #119 in the tester\'s own Polish, then the same question in the other languages.
    expect(best('czy masz narzędzie miarka do szybkiego sprawdzania miary?')).toBe('measure');
    expect(best('Is there a tape tool to quickly check a measure?')).toBe('measure');
    expect(best('exista o ruleta pentru masurare rapida?')).toBe('measure');
    expect(best('¿hay una herramienta de medición para comprobar una medida rápidamente?')).toBe('measure');
    expect(best('existe uma ferramenta de medição para verificar uma medida rapidamente?')).toBe('measure');
    expect(best('y a-t-il un outil mètre pour vérifier une mesure rapidement ?')).toBe('measure');
    expect(best('hai uno strumento metro per controllare rapidamente una misura?')).toBe('measure');
    expect(best('gibt es ein Maßband-Werkzeug, um schnell ein Maß zu prüfen?')).toBe('measure');
    expect(best('har du et målebånd til hurtigt at tjekke et mål?')).toBe('measure');
    expect(best('有没有快速检查尺寸的测量工具？')).toBe('measure');
    expect(best('cum masor o distanta')).toBe('measure');
    // Report #121 in the tester\'s own Italian, and the others.
    expect(best('esplodere polilinea')).toBe('explode');
    expect(best('how do I explode a polyline')).toBe('explode');
    expect(best('cum desfac o polilinie in linii')).toBe('explode');
    expect(best('como descomponer una polilínea en líneas')).toBe('explode');
    expect(best('como decompor uma polilinha em linhas')).toBe('explode');
    expect(best('comment décomposer une polyligne en lignes')).toBe('explode');
    expect(best('eine Polylinie in Linien auflösen')).toBe('explode');
    expect(best('jak rozbić polilinię na linie')).toBe('explode');
    expect(best('hvordan eksploderer jeg en polylinje')).toBe('explode');
    expect(best('如何分解多段线')).toBe('explode');
  });
});

describe('Ask Lapin follows the interface language (forum topic 648)', () => {
  const langs = LANGUAGES.map((l) => l.id).filter((l) => l !== 'en');
  const top = (q: string, lang: Lang) => ask(q, FAQ, lang)[0]?.entry.id;

  it('loads a text for every language, with only known ids and a button label only where the entry has a button', async () => {
    for (const lang of langs) {
      await loadFaqText(lang);
      if (lang === 'ro') continue;
      const table = ((await import(`./faqText/${lang}`)) as { default: FaqTable }).default;
      for (const [id, t] of Object.entries(table)) {
        const e = FAQ.find((x) => x.id === id);
        expect(e, `${lang}: ${id}`).toBeDefined();
        expect(t.q.length, `${lang}: ${id}`).toBe(e!.q.length);
        expect(t.keywords.length, `${lang}: ${id}`).toBeGreaterThan(3);
        expect(!!t.label, `${lang}: ${id} label`).toBe(!!e!.action);
        expect(t.a, `${lang}: ${id}`).not.toBe(e!.a);
      }
      expect(Object.keys(table).sort(), lang).toEqual(['copy-move', 'import-dwg-pdf', 'levels', 'roof-gables', 'save-open', 'sections', 'sheets-pdf', 'stairs', 'units', 'walls']);
    }
  });

  it('answers the stair question with the stair, in the asker\'s language', () => {
    const queries: [Lang, string][] = [
      ['es', '¿Cómo hago una escalera?'], ['pt', 'Como faço uma escada?'], ['pt-PT', 'Como faço uma escada?'], ['de', 'Wie mache ich eine Treppe?'],
      ['it', 'Come faccio una scala?'], ['fr', 'Comment faire un escalier ?'], ['ro', 'Cum fac o scară?'], ['pl', 'Jak zrobić schody?'],
      ['da', 'Hvordan laver jeg en trappe?'], ['sv', 'Hur gör jag en trappa?'], ['ru', 'Как сделать лестницу?'], ['uk', 'Як зробити сходи?'],
      ['el', 'Πώς κάνω μια σκάλα;'], ['zh', '怎么画楼梯？'], ['ja', '階段はどう作りますか'], ['vi', 'Làm thế nào để vẽ cầu thang?'],
      ['lt', 'Kaip nubraižyti laiptus?'], ['he', 'איך יוצרים מדרגות?'], ['th', 'วาดบันไดอย่างไร'], ['lo', 'ແຕ້ມຂັ້ນໄດແນວໃດ'], ['en', 'how do I make a staircase'],
    ];
    return Promise.all(queries.map(async ([lang, q]) => { await loadFaqText(lang); expect(top(q, lang), `${lang}: ${q}`).toBe('stairs'); }));
  });

  it('never answers a stair question with the image scale or the point cloud (0.1.4349)', async () => {
    await loadFaqText('es');
    const ids = ask('¿Cómo hago una escalera?', FAQ, 'es').map((h) => h.entry.id);
    expect(ids).not.toContain('scale-image');
    expect(ids).not.toContain('point-cloud-calibrate-crop');
  });

  it('answers "cambiar unidades" in Spanish, with the Spanish text', async () => {
    await loadFaqText('es');
    const hit = ask('¿Cómo cambio las unidades?', FAQ, 'es')[0].entry;
    expect(hit.id).toBe('units');
    const v = view(hit, 'es');
    expect(v.q[0]).toBe('¿Cómo cambio las unidades a metros, centímetros o pies?');
    expect(v.a).toMatch(/^Gestionar → Normas de dibujo/);
    expect(v.label).toBe('Abrir Normas de dibujo');
    expect(hit.action?.run).toEqual({ kind: 'standards' });
    expect(top('cambiar unidades', 'es')).toBe('units');
  });

  it('shows English for an entry a language has not got, and English and Romanian as before', async () => {
    await loadFaqText('es');
    const e = FAQ.find((x) => x.id === 'elevators')!;
    expect(view(e, 'es').a).toBe(e.a);
    expect(view(e, 'es').label).toBe(e.action?.label);
    expect(view(e, 'ro').a).toBe(e.aRo);
    expect(view(FAQ.find((x) => x.id === 'units')!, 'en').q[0]).toMatch(/^How do I change the units/);
  });

  it('says nothing to nonsense, in any language', async () => {
    for (const lang of ['es', 'de', 'ja', 'ru'] as Lang[]) {
      await loadFaqText(lang);
      expect(ask('qwxz blorp fnord', FAQ, lang)).toEqual([]);
    }
    expect(ask('¿Qué tiempo hace hoy en Madrid?', FAQ, 'es').map((h) => h.entry.id)).toEqual([]);
  });

  it('does not take a word for another that only starts like it', () => {
    expect(ask('escalar la imagen del plano', FAQ, 'es')[0]?.entry.id).not.toBe('stairs');
  });
});

