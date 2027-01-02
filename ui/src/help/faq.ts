/**
 * Ask Lapin: questions and answers about using Lapin, a classic FAQ (no AI).
 * Each entry has the questions people ask (English and Romanian), the words
 * that point to it, the answer in both languages, and, where the answer is a
 * place in the interface, a button that opens it.
 *
 * Adding an entry: write the questions the way a user would type them, the
 * keywords (and their Romanian, without diacritics; for an entry many ask, its
 * nouns in Spanish, Portuguese, French, Italian, German, Polish, Danish and
 * Chinese too), the answer, and `source`:
 * "faq", or the tester's report it answers ("report #23"). A report closed as
 * "hard to find in the interface" gets its entry here.
 *
 * Every other interface language has its own file, faqText/<lang>.ts: for an
 * entry's id its questions, answer, button label and keywords in that language,
 * the UI's names as that language's phrase list has them. An entry a language
 * has not got yet is shown in English (its keywords still point to it).
 */

import type { Lang } from '../i18n';

/** What an answer's button does: press a ribbon tool (by its id), show a tab, open a dialog, open Drafting standards on its Project tab, open the report form, or open the user guide. */
export type Action =
  | { kind: 'tool'; id: string }
  | { kind: 'tab'; id: string }
  | { kind: 'dialog'; id: string }
  | { kind: 'standards' }
  | { kind: 'report' }
  | { kind: 'guide' };

export interface Entry {
  id: string;
  /** The questions as people ask them; the first is shown as the title. */
  q: string[];
  qRo: string[];
  /** Words that point to this entry, in English and Romanian (without diacritics); the most asked entries also in the interface's other languages (Chinese as written). */
  keywords: string[];
  a: string;
  aRo: string;
  action?: { label: string; labelRo: string; run: Action };
  source: string;
}

export const FAQ: Entry[] = [
  {
    id: 'units',
    q: ['How do I change the units to metres, centimetres or feet?', 'Can I work in feet and inches?', 'Where is the unit setting?'],
    qRo: ['Cum schimb unitățile în metri, centimetri sau picioare?', 'Pot lucra în inch?', 'Unde se schimbă unitatea de măsură?'],
    keywords: ['unit', 'units', 'metre', 'meter', 'metres', 'meters', 'feet', 'foot', 'ft', 'inch', 'inches', 'imperial', 'metric', 'mm', 'cm', 'millimetres', 'unitate', 'unitati', 'masura', 'metri', 'centimetri', 'milimetri', 'picioare', 'toli',
      // Spanish, Portuguese, French, Italian, German, Polish, Danish, Chinese
      'unidad', 'unidades', 'metros', 'metro', 'centimetros', 'milimetros', 'pies', 'pulgada', 'pulgadas', 'polegada', 'polegadas', 'pes', 'unite', 'unites', 'metres', 'pieds', 'pouces', 'unita', 'piedi', 'pollici', 'einheit', 'einheiten', 'meter', 'zoll', 'fuss', 'jednostka', 'jednostki', 'metry', 'stopy', 'cale', 'enhed', 'enheder', 'tommer', 'fod', '单位', '米', '英尺', '英寸', '毫米', '厘米'],
    a: 'Manage → Drafting standards → Project → Units (or click Units at the bottom of the window): millimetres, centimetres, metres, feet and inches, or inches. Every length in the panels, the live input, the command line and the dimensions follows it; the project keeps metres inside, so changing it never changes the model. A dimension style can also have a unit of its own.',
    aRo: 'Manage → Drafting standards → Project → Units (sau clic pe Units în bara de jos a ferestrei): milimetri, centimetri, metri, picioare și inch sau inch. Toate lungimile din panouri, din introducerea directă, din linia de comandă și din cote o urmează; proiectul ține intern metri, deci schimbarea nu modifică modelul. Un stil de cotă poate avea și o unitate proprie.',
    action: { label: 'Open Drafting standards', labelRo: 'Deschide Drafting standards', run: { kind: 'standards' } },
    source: 'report #23',
  },
  {
    id: 'workspaces',
    q: ['How do I hide the tabs I do not use?', 'Can I see only the structure tabs?', 'How do I change the order of the ribbon tabs?', 'What is a workspace?'],
    qRo: ['Cum ascund taburile pe care nu le folosesc?', 'Pot vedea doar taburile de structură?', 'Cum schimb ordinea taburilor din panglică?', 'Ce este un spațiu de lucru?'],
    keywords: ['workspace', 'workspaces', 'tab', 'tabs', 'ribbon', 'hide', 'order', 'discipline', 'architecture', 'structure', 'mep', 'site', 'drafting', 'spatiu', 'lucru', 'taburi', 'panglica', 'ascund', 'ordinea', 'disciplina'],
    a: 'Choose a workspace on the start screen, at the top of View → Interface… (Ctrl+.) or from Commands… (Workspace: …): All, Architecture, Structure & rebar, MEP, Site & site works or Drafting 2D. Each shows only its tabs, in its order; the project stays one, and a hidden tab\'s tools are still in Commands… and the shortcuts. Show, hide or move a tab under Tabs in the same dialog and it becomes My workspace, kept for next time.',
    aRo: 'Alege un spațiu de lucru pe ecranul de start, sus în View → Interface… (Ctrl+.) sau din Commands… (Workspace: …): All, Architecture, Structure & rebar, MEP, Site & site works sau Drafting 2D. Fiecare arată doar taburile lui, în ordinea lui; proiectul rămâne unul singur, iar uneltele unui tab ascuns sunt tot în Commands… și în scurtături. Arată, ascunde sau mută un tab la Tabs, în același dialog, și devine My workspace, păstrat pentru data viitoare.',
    action: { label: 'Open Interface', labelRo: 'Deschide Interface', run: { kind: 'tool', id: 'app.interface' } },
    source: 'decision 243',
  },
  {
    id: 'ramps',
    q: ['How do I make a ramp?', 'Can a stair go up to a terrace, not to the next storey?', 'How do I set the slope of a ramp?', 'Can I make a wheelchair ramp?'],
    qRo: ['Cum fac o rampă?', 'Poate o scară să urce până la o terasă, nu la etajul următor?', 'Cum setez panta unei rampe?', 'Pot face o rampă pentru scaun cu rotile?'],
    keywords: ['ramp', 'ramps', 'slope', 'wheelchair', 'accessible', 'switchback', 'terrace', 'height', 'rise', 'rampa', 'rampe', 'panta', 'terasa', 'inaltime'],
    a: 'Architecture → Ramp (RU) places one: click the middle of its lower end, then the way it climbs. Its type (Architecture → Stair types, New ramp type) sets the shape (straight, with landings, L or switchback), the width, the slope in per cent, the longest flight before a landing and the landing\'s length; the checks show a slope steeper than the rules in red. Entrance ramp comes up from the ground to the storey\'s level. Any stair or ramp may climb a height of its own instead of the storey above: Climbs → A height of its own on the type\'s Shape tab, from below the level (an entrance) or up from it (a terrace), or Rise in its properties.',
    aRo: 'Architecture → Ramp (RU) pune una: dă clic pe mijlocul capătului de jos, apoi în direcția în care urcă. Tipul ei (Architecture → Stair types, New ramp type) dă forma (dreaptă, cu podeste, în L sau în zigzag), lățimea, panta în procente, cel mai lung tronson până la un podest și lungimea podestului; verificările arată cu roșu o pantă mai mare decât permit regulile. Entrance ramp urcă de la teren până la cota etajului. Orice scară sau rampă poate urca o înălțime proprie în loc de etajul de deasupra: Climbs → A height of its own în fila Shape a tipului, de sub cotă (o intrare) sau de la cotă în sus (o terasă), ori Rise în proprietățile ei.',
    action: { label: 'Place a ramp', labelRo: 'Pune o rampă', run: { kind: 'tool', id: 'architecture.ramp' } },
    source: 'decision 252',
  },
  {
    id: 'import-dwg-pdf',
    q: ['Can I import a DWG or a PDF?', 'How do I bring in a CAD drawing?', 'Can I trace over a plan from AutoCAD?'],
    qRo: ['Pot importa un DWG sau un PDF?', 'Cum aduc un desen din AutoCAD?', 'Cum pun un plan CAD ca fundal?'],
    keywords: ['import', 'dwg', 'dxf', 'pdf', 'autocad', 'cad', 'drawing', 'trace', 'underlay', 'background', 'link', 'importa', 'desen', 'fundal', 'plan', 'importar', 'importer', 'importare', 'importieren', 'importuj', '导入'],
    a: 'DXF, yes: Draft → Import DXF brings its lines into the plan as drafting you can snap to and edit, and ticking „As a link” in its dialog keeps the DXF linked read-only (File → Link IFC does the same for an IFC). DWG too: File → Import DXF or DWG… reads a DWG saved by AutoCAD 2004 to 2018 (and the programs that write those versions) in the same dialog; its hatches, dimensions, ellipses and splines are not read from a DWG yet, so for those, or for an older or 2007 DWG, save it as DXF from your CAD program (Save As → DXF) and import that. PDF or image: File → Import PDF or image… (or Draft → PDF or image) brings it in to trace over; a vector PDF\'s lines come in as drafting at the scale it was drawn to (Drawn at 1:), its pictures and any PNG or JPEG as see-through images, and Draft → Scale image sets an image\'s size from two points.',
    aRo: 'DXF, da: Draft → Import DXF aduce liniile în plan, ca desen pe care faci snap și pe care îl poți edita, iar bifa „As a link” din dialogul lui păstrează DXF-ul legat, needitabil (File → Link IFC face la fel pentru un IFC). Și DWG: File → Import DXF or DWG… citește în același dialog un DWG salvat de AutoCAD 2004–2018 (și de programele care scriu aceste versiuni); hașurile, cotele, elipsele și spline-urile nu se citesc încă dintr-un DWG, așa că pentru ele, sau pentru un DWG mai vechi ori 2007, salvează-l ca DXF din programul CAD (Save As → DXF) și importă-l pe acela. PDF sau imagine: File → Import PDF or image… (sau Draft → PDF or image) le aduce pentru calchiat; liniile unui PDF vectorial intră ca desen la scara la care a fost desenat (Drawn at 1:), pozele lui și orice PNG sau JPEG ca imagini translucide, iar Draft → Scale image îi dă imaginii mărimea din două puncte.',
    action: { label: 'Import DXF', labelRo: 'Importă DXF', run: { kind: 'tool', id: 'drafting.importDxf' } },
    source: 'report #23',
  },
  {
    id: 'scale-image',
    q: ['How do I scale an imported image or PDF to its true size?', 'How do I calibrate a scanned plan?', 'How do I align an image with a known measure or the graphic scale?'],
    qRo: ['Cum scalez o imagine sau un PDF importat la mărimea reală?', 'Cum calibrez un plan scanat?', 'Cum potrivesc o imagine după o cotă cunoscută sau scara grafică?'],
    keywords: ['scale', 'calibrate', 'pdf', 'scan', 'true', 'size', 'measure', 'distance', 'graphic', 'scalez', 'scalare', 'calibrez', 'imagine', 'poza', 'marime', 'reala', 'distanta', 'escala', 'escalar', 'echelle', 'scala', 'skalieren', 'skala', 'skaluj', '缩放'],
    a: 'Right after File → Import PDF or image…, with „Then scale it to a known distance” ticked, the tool starts by itself: click two points on the picture or the PDF a known distance apart (a dimension, the graphic scale), type their true distance at the cursor (2400, 50m) and press Enter. The whole PDF, lines and pictures, scales about the first point. Later: Draft → Scale image, or Scale to a known distance… on the right-click menu or in the properties of a selected image or PDF.',
    aRo: 'Imediat după File → Import PDF or image…, cu „Then scale it to a known distance” bifat, unealta pornește singură: fă clic pe două puncte de pe imagine sau de pe PDF aflate la o distanță cunoscută (o cotă, scara grafică), scrie distanța lor reală la cursor (2400, 50m) și apasă Enter. Tot PDF-ul, linii și imagini, se scalează în jurul primului punct. Mai târziu: Draft → Scale image, sau Scale to a known distance… în meniul de clic dreapta ori în proprietățile unei imagini sau ale unui PDF selectat.',
    action: { label: 'Scale image', labelRo: 'Scalează imaginea', run: { kind: 'tool', id: 'drafting.scaleImage' } },
    source: 'forum 143',
  },
  {
    id: 'dxf-locked-guide',
    q: ['How do I lock an imported DXF?', 'How do I turn a DXF into a locked group to use as a guide?', 'I cannot lock the DXF or make it a group'],
    qRo: ['Cum blochez un DXF importat?', 'Cum fac din DXF un grup blocat, ca ghidaj?', 'Nu pot bloca DXF-ul sau să-l fac grup'],
    keywords: ['lock', 'locked', 'locking', 'group', 'guide', 'guideline', 'guidance', 'reference', 'readonly', 'freeze', 'blochez', 'blocat', 'blocare', 'grup', 'ghidaj', 'referinta', 'needitabil', 'ingheti'],
    a: 'Two ways. As a link: File → Import DXF…, tick „As a link”; the drawing comes in read-only, you snap to it but cannot move or change it, and Manage → Links shows, greys (halftone), reloads or removes it as one. Already imported: Draft → Layers, tick Locked on the DXF\'s layers; their lines stay where they are and refuse edits, and you can still snap to them. To bring it in again as a link, undo the import (Ctrl+Z) first.',
    aRo: 'Două căi. Ca legătură: File → Import DXF…, bifează „As a link”; desenul intră needitabil, faci snap pe el dar nu-l poți muta sau schimba, iar Manage → Links îl arată, îl estompează (halftone), îl reîncarcă sau îl scoate dintr-o bucată. Deja importat: Draft → Layers, bifează Locked pe straturile DXF-ului; liniile lor rămân pe loc și refuză editarea, iar snap-ul pe ele merge în continuare. Ca să-l aduci din nou ca legătură, anulează întâi importul (Ctrl+Z).',
    action: { label: 'Open Layers', labelRo: 'Deschide Layers', run: { kind: 'tool', id: 'drafting.layers' } },
    source: 'report #35',
  },
  {
    id: 'dxf-kept',
    q: ['Can we retain the imported DXF?', 'Do I have to import the DXF again every time I open Lapin?', 'Why is my DXF gone when I reopen the project?'],
    qRo: ['Pot păstra DXF-ul importat?', 'Trebuie să import DXF-ul din nou de fiecare dată când deschid Lapin?', 'De ce dispare DXF-ul când redeschid proiectul?'],
    keywords: ['retain', 'keep', 'kept', 'reimport', 'reimporting', 'again', 'reopen', 'reopening', 'close', 'closing', 'save', 'saved', 'gone', 'lost', 'dxf', 'pastrez', 'pastrat', 'pastra', 'reimport', 'redeschid', 'inchid', 'salvez', 'dispare', 'pierdut', 'iar', 'nou'],
    a: 'An imported DXF is part of the project: File → Save keeps it in the .lapin file with its layers, hatches, texts and any group you made of it, and it is there when the project opens again, on the level\'s plan (the plan view it came into is the level\'s plan from then on, the one the project browser lists). Lapin asks to save before it closes on unsaved changes. To keep the drawing as its own file instead, tick „As a link” in File → Import DXF…: it stays linked, read-only, and Manage → Links reloads it when the file changes.',
    aRo: 'Un DXF importat face parte din proiect: File → Save îl păstrează în fișierul .lapin cu straturile, hașurile, textele și orice grup făcut din el, iar la redeschiderea proiectului e acolo, pe planul nivelului (vederea de plan în care a intrat e de atunci planul nivelului, cel listat în browserul proiectului). Lapin întreabă dacă salvezi înainte să se închidă cu modificări nesalvate. Ca desenul să rămână un fișier separat, bifează „As a link” în File → Import DXF…: rămâne legat, needitabil, iar Manage → Links îl reîncarcă atunci când fișierul se schimbă.',
    source: 'report #113',
  },
  {
    id: 'dxf-in-3d',
    q: ['Why is my imported DXF not in the 3D view?', 'How do I see the DXF in 3D?', 'Can I trace walls over a DXF in 3D?'],
    qRo: ['De ce nu se vede DXF-ul importat în vederea 3D?', 'Cum văd DXF-ul în 3D?', 'Pot desena pereți peste un DXF în 3D?'],
    keywords: ['dxf', 'cad', 'underlay', 'imported', '3d', 'viewport', 'trace', 'lines', 'plane', 'level', 'vedere', 'importat', 'linii', 'fundal', 'nivel', 'cota'],
    a: 'An imported DXF lies in the 3D view on its view\'s plane: one brought into a plan at its storey\'s level, one brought into a section or an elevation on that view\'s plane, in its layers\' colours, its hatches faint. View → DXF in 3D shows or hides them all; a layer turned off in Draft → Layers stays off in 3D; one import is switched in the properties of any of its shapes (In 3D), a linked DXF in Manage → Links (3D). Drawing in 3D on that level (Draft\'s tools, or Studio\'s Sketch) snaps to its lines.',
    aRo: 'Un DXF importat stă în vederea 3D pe planul vederii lui: cel adus într-un plan la cota nivelului, cel adus într-o secțiune sau fațadă pe planul acelei vederi, în culorile straturilor lui, cu hașurile estompate. View → DXF in 3D le arată sau le ascunde pe toate; un strat stins în Draft → Layers rămâne stins și în 3D; un import anume se comută din proprietățile oricărei forme a lui (In 3D), un DXF legat din Manage → Links (3D). Desenul în 3D pe acel nivel (uneltele din Draft sau Schița din Studio) face snap pe liniile lui.',
    source: 'report #106',
  },
  {
    id: 'point-clouds',
    q: ['How do I import a point cloud or a laser scan?', 'Can Lapin open LAS, LAZ or E57 files?', 'Can I link a ReCap (RCP) scan?', 'How do I place a scan by its coordinates?'],
    qRo: ['Cum import un nor de puncte sau o scanare laser?', 'Poate Lapin deschide fișiere LAS, LAZ sau E57?', 'Pot lega o scanare ReCap (RCP)?', 'Cum așez o scanare după coordonatele ei?'],
    keywords: ['point', 'cloud', 'pointcloud', 'scan', 'scanner', 'laser', 'lidar', 'las', 'laz', 'e57', 'ply', 'pts', 'xyz', 'recap', 'rcp', 'rcs', 'faro', 'leica', 'photogrammetry',
      'nor', 'puncte', 'scanare', 'nube', 'puntos', 'nuvem', 'pontos', 'nuage', 'nuvola', 'punti', 'punktwolke', 'chmura', 'punktsky', '点云'],
    a: 'File → Link point cloud… links a scan in an open format: LAS (1.0–1.4), LAZ, E57, PLY, or points as text (XYZ, PTS, CSV). Proprietary formats (ReCap RCP/RCS, FARO FLS, Leica LGS) are not read: export the scan from its program as E57 or LAS. Lapin asks where it stands (by the project\'s map coordinates through Manage → Location, origin to origin, or centred) and its unit, warns when the size looks wrong, then indexes it in the background into its own folder (never the project) and streams it into the 3D view; Manage → Links shows its progress, its colours (RGB, intensity, elevation, classification), its point size, and places it again.',
    aRo: 'File → Link point cloud… leagă o scanare într-un format deschis: LAS (1.0–1.4), LAZ, E57, PLY sau puncte ca text (XYZ, PTS, CSV). Formatele proprietare (ReCap RCP/RCS, FARO FLS, Leica LGS) nu se citesc: exportă scanarea din programul ei ca E57 sau LAS. Lapin întreabă unde stă (după coordonatele de hartă ale proiectului din Manage → Location, origine pe origine sau centrat) și în ce unitate, avertizează când mărimea pare greșită, apoi o indexează în fundal în folderul lui (niciodată în proiect) și o aduce în vederea 3D pe bucăți; Manage → Links arată cât a avansat, culorile (RGB, intensitate, cotă, clasificare), mărimea punctului și o poate reașeza.',
    action: { label: 'Open Links', labelRo: 'Deschide Links', run: { kind: 'dialog', id: 'links' } },
    source: 'faq',
  },
  {
    id: 'gaussian-splats',
    q: ['Can Lapin show Gaussian splats?', 'How do I link a 3DGS PLY, an SPZ or a SOG file?', 'Can I measure or snap on a Gaussian splat?', 'Why is my splat lying on its side?', 'Why does my splat look flat, without its reflections?'],
    qRo: ['Poate Lapin afișa Gaussian splats?', 'Cum leg un fișier PLY 3DGS, SPZ sau SOG?', 'Pot măsura sau face snap pe un Gaussian splat?', 'De ce stă splat-ul meu culcat?', 'De ce arată splat-ul meu plat, fără reflexii?'],
    keywords: ['gaussian', 'splat', 'splats', 'splatting', '3dgs', 'spz', 'sog', 'ply', 'compressed', 'supersplat', 'playcanvas', 'splattransform', 'postshot', 'polycam', 'luma', 'nerf', 'radiance',
      'harmonics', 'spherical', 'reflection', 'colour', 'color', 'armonice', 'reflexii', 'culoare',
      'gaussiene', 'nor', 'puncte', 'fotogrametrie', 'gaussianas', 'gaussiennes', 'gaussiane', 'gausssche', 'gaussowskie', '高斯泼溅'],
    a: 'File → Link point cloud… takes a Gaussian splat file as it takes a scan: a 3D Gaussian splatting PLY (as trainers write it), SuperSplat\'s compressed PLY, Niantic\'s SPZ (versions 1–4) or PlayCanvas\'s SOG (a .sog file, or on the desktop a SOG folder\'s meta.json). It is a point cloud link with more to it: its centres are indexed as points (coloured by the splats\' base colour, the nearly transparent ones left out), so plans and sections draw its slice, the snaps find its points, and Visibility / Graphics treats it as any cloud; a 3D view draws its Gaussians, sorted and blended, the largest first within the display quality\'s budget. Manage → Links sets its Display (Splats or Points) and Visibility / Graphics → Point clouds overrides it per view. Lying on its side? Splats come y-up (SPZ) or y-down (3DGS PLY), and Lapin stands them up by that; if a file was written otherwise, place it again (the pin in Manage → Links) and choose its up axis. Its colour changes with the side it is seen from (its spherical harmonics) in Full colour, the default; Base colour, on its row in Manage → Links or per view in Visibility / Graphics, draws only the base colour. Display quality Fast draws the first degree of that change, Balanced and Precise all three, as memory allows.',
    aRo: 'File → Link point cloud… ia un fișier de Gaussian splats cum ia o scanare: un PLY de 3D Gaussian splatting (cum îl scriu programele de antrenare), PLY-ul comprimat al SuperSplat, SPZ-ul Niantic (versiunile 1–4) sau SOG-ul PlayCanvas (un fișier .sog sau, pe desktop, meta.json al unui folder SOG). E o legătură de nor de puncte cu ceva în plus: centrele lui sunt indexate ca puncte (colorate cu culoarea de bază a splat-urilor, cele aproape transparente lăsate deoparte), așa că planurile și secțiunile îi desenează felia, snap-urile îi găsesc punctele, iar Visibility / Graphics îl tratează ca pe orice nor; o vedere 3D îi desenează gaussienele, sortate și amestecate, cele mai mari întâi, în bugetul calității afișării. Manage → Links îi stabilește Display (Splats sau Points), iar Visibility / Graphics → Point clouds îl schimbă pe vedere. Stă culcat? Splat-urile vin cu y în sus (SPZ) sau y în jos (PLY 3DGS), iar Lapin le ridică după asta; dacă un fișier e scris altfel, reașază-l (pinul din Manage → Links) și alege-i axa de sus. Culoarea lui se schimbă după partea din care îl privești (armonicele lui sferice) în Full colour, implicit; Base colour, pe rândul lui din Manage → Links sau pe vedere în Visibility / Graphics, desenează doar culoarea de bază. Calitatea afișării Fast desenează primul grad al schimbării, Balanced și Precise toate trei, cât permite memoria.',
    action: { label: 'Open Links', labelRo: 'Deschide Links', run: { kind: 'dialog', id: 'links' } },
    source: 'forum topic 237',
  },
  {
    id: 'point-cloud-calibrate-crop',
    q: ['How do I scale a point cloud or a splat capture to its true size?', 'How do I crop a point cloud or remove floaters?', 'How do I measure an area on a scan or a splat?', 'Can I import a MeshSplatting mesh?'],
    qRo: ['Cum aduc un nor de puncte sau o captură de splats la mărimea reală?', 'Cum decupez un nor de puncte sau scot fragmentele plutitoare?', 'Cum măsor o arie pe o scanare sau pe un splat?', 'Pot importa o rețea MeshSplatting?'],
    keywords: ['calibrate', 'calibration', 'scale', 'true', 'size', 'crop', 'box', 'floaters', 'clip', 'measure', 'area', 'perimeter', 'meshsplatting', 'mesh', 'ply', 'splat', 'cloud', 'scan',
      'calibrez', 'marime', 'decupez', 'decupare', 'cutie', 'arie', 'perimetru', 'retea', 'nor', 'escala', 'recortar', 'echelle', 'rogner', 'scala', 'ritaglia', 'massstab', 'zuschneiden', 'skala', 'przytnij', '裁剪', '校准'],
    a: 'Manage → Links has, on a point cloud\'s row (splats or not), a ruler button: Calibrate scale. Click two points on the cloud a known distance apart (they snap to its points or a splat\'s centre) and type their true distance; the cloud grows or shrinks about the first point, in one undo step, and the place dialog shows the factor (Scale factor) where it can be typed too. The crop button beside it opens the cloud\'s crop box: Fit to cloud, then shrink its middle, sizes and turn; what is outside is hidden in 3D, plans, sections, snaps and exports, and Reset takes it off. Both are on the 3D view\'s right-click near the cloud too. Measure (ME) has an Area mode: in 3D, a closed outline of snapped points gives its area and perimeter in the plane that fits them. A PLY with faces (MeshSplatting\'s output) is a mesh: File → Import mesh… takes it (choose −y up for a 3DGS capture), and Link point cloud… offers that when given one.',
    aRo: 'Manage → Links are, pe rândul unui nor de puncte (cu splats sau fără), un buton cu riglă: Calibrează scara. Dă clic pe două puncte ale norului aflate la o distanță cunoscută (se prind de punctele lui sau de centrul unui splat) și scrie distanța lor reală; norul crește sau se micșorează în jurul primului punct, într-un singur pas de anulare, iar dialogul de așezare arată factorul (Factor de scară), unde se poate și scrie. Butonul de decupare de lângă el deschide cutia de decupare a norului: Potrivește pe nor, apoi strânge mijlocul, mărimile și rotirea; ce e în afară se ascunde în 3D, planuri, secțiuni, snap-uri și exporturi, iar Resetează o scoate. Amândouă sunt și în meniul de clic dreapta al vederii 3D, lângă nor. Măsoară (ME) are modul Arie: în 3D, un contur închis de puncte prinse dă aria și perimetrul lui în planul care li se potrivește. Un PLY cu fețe (rezultatul MeshSplatting) e o rețea: Fișier → Importă rețea… îl ia (alege −y în sus pentru o captură 3DGS), iar Leagă nor de puncte… propune asta când primește unul.',
    action: { label: 'Open Links', labelRo: 'Deschide Links', run: { kind: 'dialog', id: 'links' } },
    source: 'forum topic 237',
  },
  {
    id: 'gaussian-splats-sheets',
    q: ['Can I put Gaussian splats on a sheet?', 'Why is my splat capture missing from the PDF?', 'How do I print a splat capture with dimensions and notes?'],
    qRo: ['Pot pune Gaussian splats pe o planșă?', 'De ce lipsește captura de splats din PDF?', 'Cum tipăresc o captură de splats cu cote și note?'],
    keywords: ['splat', 'splats', 'gaussian', 'sheet', 'pdf', 'print', 'raster', '3d', 'camera', 'perspective', 'dimension', 'note',
      'plansa', 'tiparesc', 'cota', 'nota', 'hoja', 'plano', 'feuille', 'tavola', 'blatt', 'arkusz', '图纸'],
    a: 'Save a 3D view or a camera view that shows the capture (the camera button in the project browser keeps the camera as it is) and place it on a sheet. Where that view draws the capture as splats (Visibility / Graphics → Point clouds, Drawn as, or the link\'s Display), the engine prints them as a picture at 300 dpi on the paper, drawn as the 3D view draws them, in the view\'s Full or Base colour and halftone, inside its section box and the link\'s crop box. It lies under the view\'s lines; the model\'s elements hide what is behind them; the sheet on the screen and the PDF show the same picture. Notes and dimensions go on the sheet\'s paper over it (Annotate on the sheet). A capture drawn as points in that view is not printed in 3D; plans and sections print its slice as dots.',
    aRo: 'Salvează o vedere 3D sau o vedere de cameră care arată captura (butonul cu cameră din navigatorul proiectului păstrează camera așa cum e) și pune-o pe o planșă. Acolo unde vederea desenează captura ca splat-uri (Visibility / Graphics → Point clouds, Drawn as, sau Display al legăturii), motorul le tipărește ca imagine de 300 dpi pe hârtie, desenate cum le desenează vederea 3D, în Full sau Base colour al vederii și în semiton, în cutia ei de secțiune și în cutia de decupare a legăturii. Imaginea stă sub liniile vederii; elementele modelului ascund ce e în spatele lor; planșa de pe ecran și PDF-ul arată aceeași imagine. Notele și cotele se pun pe hârtia planșei, peste ea (Annotate pe planșă). O captură desenată ca puncte în acea vedere nu se tipărește în 3D; planurile și secțiunile îi tipăresc felia ca puncte.',
    source: 'forum topic 237',
  },
  {
    id: 'point-cloud-views',
    q: ['How do I trace walls over a point cloud in a plan?', 'Why is my point cloud not in the plan?', 'How do I hide the vegetation or the noise of a scan?', 'Can I snap to the points of a scan?'],
    qRo: ['Cum desenez pereți peste un nor de puncte în plan?', 'De ce nu apare norul de puncte în plan?', 'Cum ascund vegetația sau zgomotul unei scanări?', 'Pot face snap pe punctele unei scanări?'],
    keywords: ['point', 'cloud', 'scan', 'slice', 'trace', 'classification', 'vegetation', 'noise',
      'nor', 'puncte', 'scanare', 'felie', 'calchiez', 'vegetatie', 'zgomot', 'clasa', 'nube', 'nuvem', 'nuage', 'nuvola', 'punktwolke', 'chmura', '点云'],
    a: 'A plan draws the slice of the cloud round its cut plane (10 cm by default), a section the slice just behind its plane, an elevation every point it faces, as dots under the walls; its points are snaps, so walls drawn over the slice land on the scan\'s faces, and in 3D the placing tools and Move snap to the points. Visibility / Graphics (VV) → Point clouds sets, for one view, whether a cloud is shown, halftone, its colours, the slice\'s thickness, and which ASPRS classes it shows (hide the vegetation, the noise…). Nothing in the plan? The cut may miss the scan: check its placement and unit in Manage → Links, or make the slice thicker (up to 100 m, for an airborne scan\'s facades).',
    aRo: 'Un plan desenează felia norului din jurul planului de tăiere (10 cm implicit), o secțiune felia de imediat din spatele planului ei, o fațadă toate punctele spre care privește, ca puncte sub pereți; punctele lui sunt puncte de snap, așa că pereții desenați peste felie ajung pe fețele scanării, iar în 3D uneltele de așezare și Move fac snap pe puncte. Visibility / Graphics (VV) → Point clouds stabilește, pentru o vedere, dacă norul se vede, halftone, culorile, grosimea feliei și ce clase ASPRS arată (ascunde vegetația, zgomotul…). Nu apare nimic în plan? Tăietura poate rata scanarea: verifică așezarea și unitatea în Manage → Links sau îngroașă felia (până la 100 m, pentru fațadele unei scanări aeriene).',
    action: { label: 'Open Visibility / Graphics', labelRo: 'Deschide Visibility / Graphics', run: { kind: 'tool', id: 'view.layers' } },
    source: 'faq',
  },
  {
    id: 'view-filters',
    q: ['How do I make a view filter by a parameter, like in Revit?', 'How do I hide the dimensions or the grids in one view?', 'How do I turn off a layer of an imported DXF in one view?'],
    qRo: ['Cum fac un filtru de vedere după un parametru, ca în Revit?', 'Cum ascund cotele sau axele într-o singură vedere?', 'Cum opresc un strat al unui DXF importat într-o singură vedere?'],
    keywords: ['filter', 'filters', 'rule', 'rules', 'parameter', 'annotation', 'dimensions', 'grids', 'tags', 'levels', 'imported', 'dxf', 'layer', 'layers',
      'filtru', 'filtre', 'regula', 'reguli', 'parametru', 'adnotari', 'cote', 'axe', 'etichete', 'niveluri', 'importat', 'strat', 'straturi'],
    a: 'View → Visibility (VV) on the view in front. Annotation categories shows or hides dimensions, texts, tags, room tags, grids, levels, section and elevation marks in this view alone. Imported categories lists each DXF imported into the view by its file: shown, halftone, and its layers one by one; a PDF or image traced over the view too. Filters (also Manage → View filters): New filter, then its rules (class, category, type, material, storey, a parameter such as Fire rating…), and untick it to hide what it takes; the first filter in the list that takes an element decides.',
    aRo: 'Vedere → Vizibilitate (VV) pe vederea din față. Categorii de adnotări arată sau ascunde cotele, textele, etichetele, etichetele de încăpere, axele, nivelurile, marcajele de secțiune și fațadă doar în această vedere. Categorii importate listează fiecare DXF importat în vedere după fișierul lui: vizibil, halftone și straturile lui unul câte unul; la fel un PDF sau o imagine de calchiat. Filtre (și Gestionare → Filtre de vedere): Filtru nou, apoi regulile lui (clasa, categoria, tipul, materialul, nivelul, un parametru ca Rezistență la foc…) și debifează-l ca să ascunzi ce ia; primul filtru din listă care ia un element decide.',
    action: { label: 'Open View filters', labelRo: 'Deschide Filtre de vedere', run: { kind: 'tool', id: 'manage.viewFilters' } },
    source: 'faq',
  },
  {
    id: 'visibility-graphics',
    q: ['How do I hide the rebar or the finishes of a linked model?', 'How do I hide a category in one view, like Visibility/Graphics in Revit?', 'How do I hide the plaster of the walls in a plan?'],
    qRo: ['Cum ascund armăturile sau finisajele unui model legat?', 'Cum ascund o categorie într-o singură vedere, ca Visibility/Graphics din Revit?', 'Cum ascund tencuiala pereților într-un plan?'],
    keywords: ['visibility', 'graphics', 'vv', 'vg', 'hide', 'category', 'categories', 'subcategory', 'link', 'linked', 'rebar', 'finishes', 'finish', 'plaster', 'layer', 'core', 'revit', 'template',
      'vizibilitate', 'grafica', 'ascund', 'categorie', 'categorii', 'subcategorie', 'legatura', 'legat', 'armaturi', 'armatura', 'finisaje', 'tencuiala', 'strat', 'miez', 'sablon',
      'halftone', 'transparency', 'transparent', 'override', 'colour', 'color', 'grey', 'gray', 'transparenta', 'culoare', 'gri', 'estompat'],
    a: 'View → Visibility (VV) or Graphics (VG) on the view in front. Model categories: untick a category, or open it with its arrow and untick a subcategory (a wall\'s Finishes, Insulation, Core…); rebar, room finishes (Coverings), formwork and MEP are categories of their own. Links: set a link\'s Display to Custom, then Categories… gives it its own categories in this view alone: an architect hides the structural link\'s rebar, an engineer the architectural link\'s finishes. Halftone, Transparency (3D) and Pattern override a category\'s graphics; a filter colours what it takes. Save the settings as a set and name it in a view style (Manage → View styles) to use it as a view template. Sheets, PDF and DXF print what the view shows.',
    aRo: 'Vedere → Vizibilitate (VV) sau Grafică (VG) pe vederea din față. Categorii de model: debifează o categorie, sau deschide-o cu săgeata ei și debifează o subcategorie (Finisajele, Izolația, Miezul unui perete…); armăturile, finisajele de încăpere, cofrajele și instalațiile sunt categorii proprii. Legături: pune Afișarea unei legături pe Personalizat, apoi Categorii… îi dă categoriile ei doar în această vedere: arhitectul ascunde armăturile legăturii de structură, inginerul finisajele legăturii de arhitectură. Halftone, Transparența (3D) și Modelul schimbă grafica unei categorii; un filtru colorează ce ia. Salvează setările ca set și numește-l într-un stil de vedere (Gestionare → Stiluri de vedere) ca să-l folosești ca șablon de vedere. Planșele, PDF-ul și DXF-ul tipăresc ce arată vederea.',
    action: { label: 'Open Visibility / Graphics', labelRo: 'Deschide Vizibilitate / Grafică', run: { kind: 'tool', id: 'view.layers' } },
    source: 'faq',
  },
  {
    id: 'link-rebar-finishes',
    q: ["Architects don't want to see rebars: how do I turn off a structural link's bars?", "Engineers don't want to see wall and floor finishings: how do I hide a linked model's finishes?", 'Why are the bars of a linked IFC not in the 3D view?', 'How do I see the rebar in 3D?'],
    qRo: ['Arhitecții nu vor să vadă armăturile: cum opresc barele unei legături de structură?', 'Inginerii nu vor să vadă finisajele pereților și planșeelor: cum ascund finisajele unui model legat?', 'De ce nu se văd barele unui IFC legat în 3D?', 'Cum văd armătura în 3D?'],
    keywords: ['architects', 'architect', 'engineers', 'engineer', 'rebar', 'rebars', 'bars', 'reinforcement', 'reinforcing', 'finishings', 'finishes', 'finishing', 'linked', 'link', 'structural',
      'arhitectii', 'arhitect', 'inginerii', 'inginer', 'armaturi', 'armatura', 'bare', 'finisaje', 'finisajele', 'planseelor', 'legat', 'legatura'],
    a: "Every 3D view leaves the Rebar category out until you show it, whatever its style. That covers a linked or imported structural IFC's IfcReinforcingBar (their swept bodies, shared where they repeat) and the bars of the Rebar 2D tab, swept along their bent shape: View → Bars in 3D (or the tab's Bars in 3D) switches the 3D view's Rebar category, VV → Model categories → Rebar does the same per view. Plans and sections draw a link's bars only at a fine detail level. The finishes of a linked model's walls and floors come from the layer sets its file gives them, even when they stay references: VV → Model categories → Walls (or Slabs) ▸ Finishes, or for one link alone Links → Display Custom → Categories…; insulation, membranes and the core are subcategories too, and a wall's plaster brought as a separate part or a plaster covering goes with Finishes.",
    aRo: 'Orice vedere 3D lasă deoparte categoria Rebar până o arăți, oricare i-ar fi stilul. Asta cuprinde IfcReinforcingBar-urile unui IFC de structură legat sau importat (corpurile lor măturate, comune unde se repetă) și barele din fila Rebar 2D, măturate pe forma lor îndoită: View → Bars in 3D (sau Bars in 3D din filă) comută categoria Rebar a vederii 3D, VV → Model categories → Rebar face același lucru pe vedere. Planurile și secțiunile desenează barele unei legături doar la nivelul de detaliu fin. Finisajele pereților și planșeelor unui model legat vin din seturile de straturi pe care i le dă fișierul, chiar dacă rămân referințe: VV → Model categories → Walls (sau Slabs) ▸ Finishes, sau pentru o singură legătură Links → Display Custom → Categories…; izolația, membranele și miezul sunt și ele subcategorii, iar tencuiala adusă ca piesă separată sau un finisaj de tencuială merge cu Finishes.',
    action: { label: 'Open Visibility / Graphics', labelRo: 'Deschide Vizibilitate / Grafică', run: { kind: 'tool', id: 'view.layers' } },
    source: 'decisions 400, 402',
  },
  {
    id: 'profile-libraries',
    q: ['How do I use a steel profile Lapin does not have?', 'How do I import AISC or other steel profiles?', 'Where do I get W shapes, UB, HSS or my supplier\'s catalogue?', 'Can I import a profile library from an IFC or a spreadsheet?'],
    qRo: ['Cum folosesc un profil metalic pe care Lapin nu-l are?', 'Cum import profile AISC sau alte profile metalice?', 'Cum import o bibliotecă de profile dintr-un IFC sau un tabel?', 'Unde găsesc catalogul de profile al furnizorului meu?'],
    keywords: ['profile', 'profiles', 'library', 'libraries', 'catalogue', 'catalog', 'import', 'aisc', 'shapes', 'steel', 'hss', 'ipe', 'hea', 'heb', 'upn', 'supplier', 'spreadsheet', 'csv', 'xlsx', 'bonsai', 'aluminium', 'glulam',
      'profil', 'profile', 'biblioteca', 'biblioteci', 'catalog', 'tabel', 'furnizor', 'otel', 'metalic', 'metalice', 'aluminiu'],
    a: "Lapin ships a small European set (IPE, HEA, HEB, HEM, UPN, UPE, angles, SHS, RHS, CHS) and reads the rest from your own files. Manage → Profile libraries: Table… takes a CSV or XLSX (the AISC Shapes Database, a producer's or your firm's table; its columns and units guessed and shown for you to correct), IFC… takes any IFC file (a profile library such as Bonsai's, or a model), DXF… and From the selection take a closed outline. Lapin draws each profile, works out its properties and checks the file's values against them. Then Steel → Steel types or Structure → Structure types, From a profile library…: search by name; the profile is copied into the project. Company folders share libraries with your colleagues on the desktop.",
    aRo: 'Lapin vine cu un mic set european (IPE, HEA, HEB, HEM, UPN, UPE, corniere, SHS, RHS, CHS) și citește restul din fișierele tale. Gestionare → Biblioteci de profile: Tabel… ia un CSV sau XLSX (AISC Shapes Database, tabelul unui producător sau al firmei; coloanele și unitățile sunt ghicite și arătate ca să le corectezi), IFC… ia orice fișier IFC (o bibliotecă de profile, ca a lui Bonsai, sau un model), DXF… și Din selecție iau un contur închis. Lapin desenează fiecare profil, îi calculează proprietățile și verifică valorile din fișier. Apoi Oțel → Tipuri metalice sau Structură → Tipuri structurale, Dintr-o bibliotecă de profile…: cauți după nume, iar profilul se copiază în proiect. Folderele firmei împart bibliotecile cu colegii, în desktop.',
    action: { label: 'Open Profile libraries', labelRo: 'Deschide Biblioteci de profile', run: { kind: 'tool', id: 'manage.profileLibraries' } },
    source: 'docs/plan-profile-libraries.md',
  },
  {
    id: 'profile-real-shape',
    q: ['Why does my aluminium profile not show in the window frame?', 'How do I use a real PVC or aluminium section for a curtain wall mullion?', 'Why are steel beams drawn with sharp corners, without root fillets?'],
    qRo: ['De ce nu se vede profilul meu de aluminiu în tocul ferestrei?', 'Cum folosesc o secțiune reală de PVC sau aluminiu la montantul unui perete cortină?', 'De ce grinzile metalice au colțuri drepte, fără racordări?'],
    keywords: ['mullion', 'transom', 'frame', 'sash', 'aluminium', 'pvc', 'real', 'shape', 'outline', 'fillet', 'fillets', 'root', 'sharp', 'corners', 'lod', '400',
      'montant', 'traversa', 'toc', 'cercevea', 'aluminiu', 'racordari', 'racordare', 'contur', 'colturi'],
    a: "Curtain wall mullions and transoms and door and window frames and sashes take a library profile's real outline, holes included: in their configurators choose it under … from a library (Plain goes back to a rectangle). Steel beams and columns keep light sharp bodies at every level but one: set the view to LOD 400 (View → View settings) and they draw their root fillets and sloping flanges, in drawings and in 3D.",
    aRo: 'Montanții și traversele pereților cortină, tocurile și cercevelele ușilor și ferestrelor iau conturul real al unui profil din bibliotecă, cu goluri cu tot: în configuratorul lor alege-l la … dintr-o bibliotecă (Simplu se întoarce la un dreptunghi). Grinzile și stâlpii metalici au corpuri ușoare, cu colțuri drepte, la toate nivelurile în afară de unul: pune vederea la LOD 400 (Vedere → Setările vederii) și își desenează racordările și tălpile înclinate, în desene și în 3D.',
    source: 'docs/plan-profile-libraries.md',
  },
  {
    id: 'profile-update',
    q: ['My profile library changed: how do I update the project?', 'What does newer in library mean?', 'Why does a value of my profile table show a difference?'],
    qRo: ['Mi s-a schimbat biblioteca de profile: cum actualizez proiectul?', 'Ce înseamnă mai nou în bibliotecă?', 'De ce arată o diferență o valoare din tabelul meu de profile?'],
    keywords: ['newer', 'update', 'library', 'profile', 'difference', 'check', 'values', 'unit', 'properties', 'inertia', 'mai', 'nou', 'actualizez', 'biblioteca', 'profil', 'diferenta', 'valoare', 'unitate', 'proprietati', 'inertie'],
    a: "A project keeps its own copy of each library profile it uses, so nothing changes by itself. When the library has another version of it, Manage → Profile libraries marks the copy 'newer in library'; Update from the library replaces it and every type made of it follows, as one undo step. A file's value that differs from what Lapin works out by more than 2 % (area, mass), 3 % (inertias, moduli) or 10 % (It, Iw) is marked: check it or its column's unit. The file's value is kept either way.",
    aRo: 'Un proiect își păstrează copia fiecărui profil de bibliotecă folosit, deci nimic nu se schimbă singur. Când biblioteca are altă versiune, Gestionare → Biblioteci de profile marchează copia „mai nou în bibliotecă”; Actualizează din bibliotecă o înlocuiește, iar toate tipurile făcute din ea urmează, ca un singur pas de anulare. O valoare din fișier care diferă de calculul lui Lapin cu peste 2 % (arie, masă), 3 % (inerții, module) sau 10 % (It, Iw) e marcată: verific-o, sau unitatea coloanei. Valoarea fișierului se păstrează oricum.',
    action: { label: 'Open Profile libraries', labelRo: 'Deschide Biblioteci de profile', run: { kind: 'tool', id: 'manage.profileLibraries' } },
    source: 'docs/plan-profile-libraries.md',
  },
  {
    id: 'detail-level',
    q: ['What does the detail level or LOD change in a view?', 'Why does a 1:50 plan look the same at fine detail?', 'How do I draw a wall as one outline without its layers?', 'How do I draw steel members as single lines?'],
    qRo: ['Ce schimbă nivelul de detaliu sau LOD-ul într-o vedere?', 'De ce arată la fel un plan 1:50 la detaliu fin?', 'Cum desenez un perete ca un singur contur, fără straturi?', 'Cum desenez profilele metalice ca o singură linie?'],
    keywords: ['detail', 'level', 'lod', 'development', 'coarse', 'medium', 'fine', 'massing', 'outline', 'layers', 'sills', 'reveals', 'steel', 'axis', 'stick',
      'detaliu', 'nivel', 'dezvoltare', 'grosier', 'mediu', 'fin', 'volume', 'contur', 'straturi', 'glafuri', 'solbanc', 'pervaz', 'axa'],
    a: "A view's level of development (LOD) is a way of viewing, never taken from its scale: it draws at its style's level (Manage → View styles: 350; a structural style 400) unless you set its own in View → View settings or at the head of Visibility / Graphics (VV). LOD 100: walls, floors and roofs one outline hatched as their core, steel members as one line on their axis, doors and windows as their opening and swing. LOD 200: the layers, and the frames and sashes of doors and windows simplified. LOD 300: their full profiles and their details (reveals, sills, surrounds, thresholds, window boards, hardware, shutters) and the openings' linings. LOD 350: steel connections. LOD 400: a linked model's reinforcing bars. A project made before keeps how its views drew (1:50 at LOD 400, 1:100 at LOD 200, 1:200 at LOD 100).",
    aRo: 'Nivelul de dezvoltare (LOD) al unei vederi e un fel de a privi modelul, niciodată luat din scară: vederea desenează la nivelul stilului ei (Gestionare → Stiluri de vedere: 350; un stil de structură 400), afară de cazul în care îi dai unul al ei în Vedere → Setările vederii sau în capul dialogului Vizibilitate / Grafică (VV). LOD 100: pereții, planșeele și acoperișurile un singur contur hașurat ca miezul, profilele metalice o linie pe axa lor, ușile și ferestrele golul și deschiderea. LOD 200: straturile, iar tocurile și cercevelele ușilor și ferestrelor simplificate. LOD 300: profilele lor întregi și detaliile (glafuri, solbancuri, ancadramente, praguri, pervazuri, feronerie, obloane) și căptușelile golurilor. LOD 350: îmbinările metalice. LOD 400: barele de armătură ale unui model legat. Un proiect făcut înainte își păstrează desenele (1:50 la LOD 400, 1:100 la LOD 200, 1:200 la LOD 100).',
    action: { label: 'Open Visibility / Graphics', labelRo: 'Deschide Vizibilitate / Grafică', run: { kind: 'tool', id: 'view.layers' } },
    source: 'decisions 401, 404',
  },
  {
    id: 'window-panels',
    q: ['How do I make a window with 2, 3, 4 or 6 panes?', 'How do I make a window with more sashes that open?', 'How do I edit a 2 pane window?'],
    qRo: ['Cum fac o fereastră cu 2, 3, 4 sau 6 canate?', 'Cum fac o fereastră cu mai multe canate care se deschid?', 'Cum modific o fereastră cu două canate?'],
    keywords: ['pane', 'panes', 'panel', 'panels', 'sash', 'sashes', 'leaf', 'leaves', 'casement', 'openable', 'columns', 'rows', 'mullion', 'transom', 'canat', 'canate', 'ochiuri', 'deschidere', 'coloane', 'randuri', 'montant', 'traversa'],
    a: 'Architecture → Doors & windows opens the configurator. Pick the window type (or + New window), then in Columns of panes type the panes\' relative widths, one number each: 1 1 1 is three equal panes, 1 2 1 a wide one in the middle; Rows of panes splits it in height the same way (1 1 for two rows, bottom first). In Panels, seen from inside, choose for each pane how it opens: fixed, side-hung left or right, tilt-and-turn, bottom-hung (tilt), top-hung, pivoting, sliding. Six panes are 1 1 1 in Columns of panes and 1 1 in Rows of panes. Save the type and every window of that type changes. Shutters, a grille, a window box or a canopy are under On the facade, in the same dialog.',
    aRo: 'Architecture → Doors & windows deschide configuratorul. Alege tipul ferestrei (sau + New window), apoi în Columns of panes (Coloane de canate) scrie lățimile relative ale canatelor, câte un număr pentru fiecare: 1 1 1 înseamnă trei canate egale, 1 2 1 unul lat la mijloc; Rows of panes (Rânduri de canate) o împarte la fel pe înălțime (1 1 pentru două rânduri, de jos în sus). În Panels, văzut din interior, alege pentru fiecare canat cum se deschide: fix, batant stânga sau dreapta, oscilobatant, rabatabil, pe sus, pivotant, culisant. Șase canate înseamnă 1 1 1 pe coloane și 1 1 pe rânduri. Salvează tipul și toate ferestrele de acel tip se schimbă. Obloanele, grilajul, jardiniera sau copertina sunt la On the facade, în același dialog.',
    action: { label: 'Open Doors & windows', labelRo: 'Deschide Doors & windows', run: { kind: 'tool', id: 'architecture.joineryTypes' } },
    source: 'report #38',
  },
  {
    id: 'window-dressings',
    q: ['How do I add shutters to a window?', 'Can I add a safety grille to my windows?', 'How do I add a window box or a canopy?'],
    qRo: ['Cum pun obloane la o fereastră?', 'Pot pune grilaj de siguranță la ferestre?', 'Cum pun o jardinieră sau o copertină?'],
    keywords: ['shutter', 'shutters', 'grille', 'grilles', 'grill', 'bars', 'security', 'safety', 'burglar', 'box', 'flower', 'planter', 'canopy', 'awning', 'decoration', 'obloane', 'oblon', 'grilaj', 'gratii', 'bare', 'jardiniera', 'copertina', 'decoratiuni', 'siguranta'],
    a: 'Architecture → Doors & windows, the window type, then On the facade: Shutters (louvred, panel or planks, one or two leaves, shown open or closed), Safety grille (in the reveal, on the facade or on the interior face; bars horizontal, vertical or both, their size and spacing), Window box and Canopy. Each sits by the wall\'s real faces where the window is (or the surround\'s, when there is one): From the wall face sets its gap, From the window\'s axis moves it along the wall, Up or down moves it in height. They show in 3D, plans, elevations and sections, and are measured in the schedules.',
    aRo: 'Architecture → Doors & windows, tipul ferestrei, apoi On the facade: Shutters (obloane cu lamele, pline sau din scânduri, unul sau două canate, deschise sau închise), Safety grille (grilaj în glaf, pe fațadă sau pe fața interioară; bare orizontale, verticale sau în ambele direcții, grosimea și distanța lor), Window box (jardinieră) și Canopy (copertină). Fiecare se așază după fețele reale ale peretelui unde e fereastra (sau ale ancadramentului, când există): From the wall face îi dă distanța de la perete, From the window\'s axis o mută de-a lungul peretelui, Up or down o mută pe înălțime. Apar în 3D, în planuri, fațade și secțiuni și sunt măsurate în extrase.',
    action: { label: 'Open Doors & windows', labelRo: 'Deschide Doors & windows', run: { kind: 'tool', id: 'architecture.joineryTypes' } },
    source: 'report #39',
  },
  {
    id: 'terrain-height',
    q: ['How do I move the ground to another level?', "I can't move the terrain vertically", 'How do I lower the terrain?'],
    qRo: ['Cum mut terenul pe alt nivel?', 'Nu pot muta terenul pe verticală', 'Cum cobor terenul?'],
    keywords: ['ground', 'terrain', 'vertically', 'vertical', 'lower', 'raise', 'level', 'datum', 'teren', 'terenul', 'verticala', 'cobor', 'ridic', 'nivel', 'cota'],
    a: 'Select the terrain and choose another storey under Placement → Storey (or Modify → Move to storey): it rises or falls by the difference between the two levels, as the other elements do; Keep in place in Move to storey leaves it where it is. To move it by any height, change Datum (±0.00 =) in its properties: the datum is the survey height that sits at ±0.00, so a datum 50 cm higher lowers the ground by 50 cm. Its points keep their real heights.',
    aRo: 'Selectează terenul și alege alt nivel la Placement → Storey (sau Modify → Move to storey): urcă sau coboară cu diferența dintre cele două niveluri, ca celelalte elemente; Keep in place din Move to storey îl lasă unde este. Ca să-l muți cu orice înălțime, schimbă Datum (±0.00 =) în proprietățile lui: datum-ul e cota din ridicare care stă la ±0.00, deci un datum cu 50 cm mai mare coboară terenul cu 50 cm. Punctele își păstrează cotele reale.',
    action: { label: 'Go to the Site tab', labelRo: 'Mergi la tabul Site', run: { kind: 'tab', id: 'site' } },
    source: 'report #43',
  },
  {
    id: 'edit-structure-type',
    q: ['How do I edit a column type?', 'I typed a dimension wrong in a beam type', 'How do I change a footing type?'],
    qRo: ['Cum modific un tip de stâlp?', 'Am greșit o dimensiune la un tip de grindă', 'Cum schimb un tip de fundație?'],
    keywords: ['column', 'columns', 'beam', 'beams', 'footing', 'foundation', 'type', 'types', 'edit', 'change', 'dimension', 'wrong', 'stalp', 'stalpi', 'grinda', 'fundatie', 'tip', 'modific', 'gresit'],
    a: 'Structure → Structure types: click the type in the list, change its size (or its name) and Save type. Every column, beam or footing of that type follows. New type goes back to making a new one.',
    aRo: 'Structure → Structure types: dă clic pe tip în listă, schimbă-i dimensiunea (sau numele) și apasă Save type. Toți stâlpii, grinzile sau fundațiile de acel tip se schimbă. New type te întoarce la crearea unui tip nou.',
    action: { label: 'Open Structure types', labelRo: 'Deschide Structure types', run: { kind: 'tool', id: 'structure.types' } },
    source: 'report #42',
  },
  {
    id: 'tag-text-style',
    q: ['Can I change the font, size and style of the tags?', 'How do I make the window tags bold or italic?', 'Can the tags match my office text style?'],
    qRo: ['Pot schimba fontul, mărimea și stilul etichetelor?', 'Cum fac etichetele ferestrelor bold sau italic?', 'Pot pune etichetelor stilul de text al biroului?'],
    keywords: ['tag', 'tags', 'font', 'size', 'style', 'styles', 'bold', 'italic', 'colour', 'color', 'text', 'marker', 'markers', 'studio', 'eticheta', 'etichete', 'etichetelor', 'marime', 'stil', 'stilul', 'culoare', 'fontul'],
    a: 'Yes. Manage → Drafting standards → Text: add a text style with its height (paper mm), font (sans, serif or mono), B (bold), I (italic) and colour. Then Tags: choose that style in the Text column of the window\'s or door\'s tag type (its template, the unit and how far the marker reaches are there too). Every tag of that type follows, on screen, on sheets, in the PDF and the DXF.',
    aRo: 'Da. Manage → Drafting standards → Text: adaugă un stil de text cu înălțimea (mm pe hârtie), fontul (sans, serif sau mono), B (bold), I (italic) și culoarea. Apoi Tags: alege acel stil în coloana Text a tipului de etichetă al ferestrei sau al ușii (tot acolo sunt șablonul, unitatea și cât iese marcajul). Toate etichetele de acel tip îl urmează, pe ecran, pe planșe, în PDF și în DXF.',
    action: { label: 'Open Drafting standards', labelRo: 'Deschide Drafting standards', run: { kind: 'standards' } },
    source: 'report #58',
  },
  {
    id: 'roof-window-move',
    q: ['How do I move or remove a roof window?', 'How do I delete a dormer?', 'Can I drag a roof window to another place?'],
    qRo: ['Cum mut sau șterg o fereastră de acoperiș?', 'Cum șterg o lucarnă?', 'Pot trage o fereastră de acoperiș în alt loc?'],
    keywords: ['roof window', 'roof', 'window', 'skylight', 'dormer', 'move', 'remove', 'delete', 'drag', 'fereastra', 'acoperis', 'lucarna', 'mansarda', 'velux', 'mut', 'sterg', 'trag'],
    a: 'A roof window or a dormer belongs to its roof. Select the roof: each one shows a grip in plan at its middle. Drag the grip to move it on the roof (refused where it would not fit); Ctrl/⌘-click the grip to remove it. The roof\'s properties list them too, each with × to remove it, and the roof configurator sets their size.',
    aRo: 'O fereastră de acoperiș sau o lucarnă ține de acoperișul ei. Selectează acoperișul: fiecare arată un mâner în plan, la mijlocul ei. Trage mânerul ca s-o muți pe acoperiș (refuzat unde nu încape); Ctrl/⌘-clic pe mâner o șterge. Proprietățile acoperișului le listează și ele, fiecare cu × ca s-o ștergi, iar configuratorul acoperișului le dă mărimea.',
    source: 'tester 0.1.561',
  },
  {
    id: 'schedule-fire-rating',
    q: ['How do I add a fire rating to a door?', 'Why does the fire rating not show in the joinery schedule?', 'How do I put a manufacturer or a website in the schedule?'],
    qRo: ['Cum pun rezistența la foc unei uși?', 'De ce nu apare rezistența la foc în tabelul de tâmplărie?', 'Cum pun producătorul sau site-ul în tabel?'],
    keywords: ['fire', 'rating', 'rated', 'fireproof', 'resistance', 'manufacturer', 'website', 'parameter', 'parameters', 'schedule', 'joinery', 'door', 'foc', 'rezistenta', 'producator', 'parametru', 'parametri', 'tabel', 'tamplarie', 'usa'],
    a: 'Architecture → Doors & windows: pick the type, then Parameters · in schedules → + Fire rating (kept in IFC as Pset_DoorCommon.FireRating) and type its value; + Manufacturer, + Product code, + Website or a parameter of your own work the same way. Every door of the type has it, and the joinery schedule shows it: the fire rating in its Fire rating row, any other parameter as a row of its own. A parameter named Fire rating or Fire Rated on one door shows too, and a value typed in the schedule\'s parameter row goes into the type.',
    aRo: 'Architecture → Doors & windows: alege tipul, apoi Parameters · in schedules → + Fire rating (păstrat în IFC ca Pset_DoorCommon.FireRating) și scrie valoarea; + Manufacturer, + Product code, + Website sau un parametru al tău merg la fel. Toate ușile tipului îl au, iar tabelul de tâmplărie îl arată: rezistența la foc în rândul Fire rating, orice alt parametru pe un rând al lui. Un parametru numit Fire rating sau Fire Rated pe o singură ușă apare și el, iar o valoare scrisă în rândul parametrului din tabel intră în tip.',
    action: { label: 'Open Doors & windows', labelRo: 'Deschide Doors & windows', run: { kind: 'dialog', id: 'joinery' } },
    source: 'tester 0.1.561',
  },
  {
    id: 'quantities',
    q: ['How do I get quantities from the model?', 'Where is the bill of quantities?', 'How do I put quantities on a sheet?', 'How do I export quantities to Excel?'],
    qRo: ['Cum scot cantitățile din model?', 'Unde e antemăsurătoarea?', 'Cum pun cantitățile pe o planșă?', 'Cum export cantitățile în Excel?'],
    keywords: ['quantity', 'quantities', 'takeoff', 'bill', 'boq', 'measure', 'measurements', 'area', 'volume', 'material', 'materials', 'excel', 'xlsx', 'sheet', 'cantitati', 'cantitate', 'antemasuratoare', 'masuratori', 'arie', 'volum', 'materiale', 'plansa', 'extras', 'extrase'],
    a: 'Quantities → Quantity takeoff lists every element the model measures, added up by kind and type (or by material, by storey…: the choice in its toolbar), with the count, length, gross and net area, volume and weight; Quantities → Schedules… makes any other schedule (rooms, finishes, joinery, timber, rebar…). Each follows the model. Place on sheet… in the schedule\'s toolbar, or dragging it from the project browser onto an open sheet, draws the table on the sheet, in Print and in the PDF; CSV and XLSX export it. One element\'s own quantities are in the Properties panel, under Quantities.',
    aRo: 'Quantities → Quantity takeoff listează toate elementele pe care le măsoară modelul, adunate pe tip de element și tip (sau pe material, pe nivel…: alegerea din bara lui), cu numărul, lungimea, aria brută și netă, volumul și masa; Quantities → Schedules… face orice alt extras (încăperi, finisaje, tâmplărie, lemn, armături…). Fiecare urmează modelul. Place on sheet… din bara extrasului, sau tras din navigatorul proiectului pe o planșă deschisă, desenează tabelul pe planșă, la tipărire și în PDF; CSV și XLSX îl exportă. Cantitățile unui singur element sunt în panoul Proprietăți, la Quantities.',
    action: { label: 'Make the quantity takeoff', labelRo: 'Fă antemăsurătoarea', run: { kind: 'tool', id: 'cost.takeoff' } },
    source: 'report #75',
  },
  {
    id: 'schedule-own-rows-charts',
    q: ['Why are types I do not use in the schedule?', 'Can I add my own rows and columns to a schedule?', 'Can I make a chart from a schedule?'],
    qRo: ['De ce apar în tabel tipuri pe care nu le folosesc?', 'Pot adăuga rânduri și coloane proprii într-un tabel?', 'Pot face un grafic dintr-un tabel?'],
    keywords: ['schedule', 'schedules', 'unused', 'row', 'rows', 'column', 'columns', 'chart', 'charts', 'graph', 'pie', 'bar', 'excel', 'table', 'tabel', 'tabele', 'nefolosite', 'rand', 'randuri', 'coloana', 'coloane', 'grafic', 'grafice', 'diagrama'],
    a: 'A schedule leaves out the types nothing in the model uses; Unused types in its toolbar shows them again. Row and Column add rows and columns of your own, typed cell by cell, and any cell of the table can be typed over the model\'s value (↺ gives it back); the arrows in a header sort by that column. Charts → New chart makes columns, bars, a pie or a line from the table (a column for the categories, a sum, average, least, most or a count), drawn after the tables, on sheets and in the PDF too.',
    aRo: 'Un tabel lasă deoparte tipurile pe care nu le folosește nimic din model; Unused types din bara lui le arată din nou. Row și Column adaugă rânduri și coloane proprii, completate celulă cu celulă, iar orice celulă se poate scrie peste valoarea modelului (↺ o readuce); săgețile din antet sortează după acea coloană. Charts → New chart face coloane, bare, o plăcintă sau o linie din tabel (o coloană pentru categorii, o sumă, medie, minim, maxim sau un număr), desenate după tabele, și pe planșe și în PDF.',
    source: 'tester 0.1.561',
  },
  {
    id: 'copy-move',
    q: ['How do I copy a wall?', 'How do I move an element?', 'I drag a wall and nothing happens'],
    qRo: ['Cum copiez un perete?', 'Cum mut un element?', 'Trag de un perete și nu se întâmplă nimic'],
    keywords: ['copy', 'copies', 'duplicate', 'move', 'drag', 'paste', 'clone', 'copiez', 'copiere', 'copie', 'mut', 'mutare', 'muta', 'trag', 'duplic', 'copiar', 'copio', 'kopieren', 'kopiere', 'copier', 'kopier', 'kopierer', 'copiare', 'copia', 'mover', 'deplacer', 'spostare', 'verschieben', 'kopiuj', 'przesun', 'flyt', 'copiar', '复制', '移动'],
    a: 'Select the element, then Copy (or type CO and Enter): click a base point and a second point; it keeps copying until Enter or Esc. Move (M) works the same. Or drag: drag the cross in the middle of a selected element to move it, hold Ctrl (⌘ on a Mac) while dragging it to drop a copy. A press and a release also give a command its two points.',
    aRo: 'Selectează elementul, apoi Copy (sau scrie CO și Enter): un clic pentru punctul de bază și unul pentru al doilea punct; copiază până la Enter sau Esc. Move (M) merge la fel. Sau trage: crucea din mijlocul unui element selectat îl mută, iar cu Ctrl (⌘ pe Mac) ținut lasă o copie. Apăsarea și eliberarea mouse-ului dau și ele cele două puncte ale unei comenzi.',
    action: { label: 'Start Copy', labelRo: 'Pornește Copy', run: { kind: 'tool', id: 'modify.copy' } },
    source: 'report #21',
  },
  {
    id: 'copy-to-storeys',
    q: ['How do I copy elements to several storeys at once?', 'Can I copy the selection to multiple levels?', 'Is there a copy to stories or paste aligned to levels?', 'How do I repeat a floor on the levels above?'],
    qRo: ['Cum copiez elemente pe mai multe etaje deodată?', 'Pot copia selecția pe mai multe niveluri?', 'Există copiere pe niveluri, ca în ArchiCAD?', 'Cum repet un etaj pe nivelurile de deasupra?'],
    keywords: ['storeys', 'storey', 'stories', 'story', 'levels', 'floors', 'multiple', 'several', 'many', 'aligned', 'copystorey', 'etaje', 'etajele', 'niveluri', 'nivelurile', 'multe', 'deodata', 'repet'],
    a: 'Select what to copy (walls with their doors and windows, floors, rooms, a group…), then Modify → Copy to storeys (or type COPYSTOREY, or right-click the selection in a plan or the 3D view). Tick the storeys, or All above / All below; Shift-click ticks a range. Relative keeps each copy at the same height over its new storey (the default), Absolute keeps it where the original is in space. Hosted elements go along (doors, windows, openings, their tags and dimensions, a room\'s finishes), the copies are joined and grouped as the originals, and a storey that already has the same element in the same place is skipped. It is one undo step, and the copies stay selected.',
    aRo: 'Selectează ce copiezi (pereți cu ușile și ferestrele lor, plăci, încăperi, un grup…), apoi Modify → Copy to storeys (sau scrie COPYSTOREY, sau clic dreapta pe selecție într-un plan sau în 3D). Bifează nivelurile, sau All above / All below; Shift-clic bifează un interval. Relative ține fiecare copie la aceeași înălțime peste nivelul ei nou (implicit), Absolute o lasă unde e originalul în spațiu. Elementele găzduite merg cu ele (uși, ferestre, goluri, etichetele și cotele lor, finisajele unei încăperi), copiile se îmbină și se grupează ca originalele, iar un nivel care are deja același element în același loc e sărit. E un singur pas de anulare, iar copiile rămân selectate.',
    action: { label: 'Copy to storeys', labelRo: 'Copiază pe niveluri', run: { kind: 'tool', id: 'modify.copyToStoreys' } },
    source: 'a tester\'s wish (decision 337)',
  },
  {
    id: 'elevators',
    q: ['How do I add an elevator?', 'Is there a customizable elevator or lift with a configurator?', 'How do I size a lift by load and persons (EN 81)?', 'Can I make a wheelchair-accessible, hospital bed or goods lift?'],
    qRo: ['Cum adaug un lift?', 'Există un ascensor configurabil?', 'Cum dimensionez liftul după sarcină și persoane (EN 81)?', 'Pot face un lift pentru scaun rulant, de spital sau de marfă?'],
    keywords: ['elevator', 'elevators', 'lift', 'lifts', 'shaft', 'cabin', 'car', 'en81', 'wheelchair', 'accessible', 'hospital', 'bed', 'goods', 'hydraulic', 'mrl', 'panoramic', 'passenger', 'persons', 'load', 'ascensor', 'lifturi', 'put', 'cabina', 'marfa', 'spital'],
    a: 'Architecture → Elevator (LF), then click in the plan where its shaft goes: it runs from that storey to the highest and its configurator opens. Pick one of twelve kinds (small residential, standard, medium and large passenger, heavy-duty, wheelchair-accessible EN 81-70, hospital bed, goods, hydraulic, machine-room-less, panoramic glass, home lift) and change anything by hand: the drive, rated load and persons, speed, the car, the doors, the stops it serves, the pit, the headroom, the machine room, the shaft walls. EN 81-20\'s table checks the car against its load (Load and persons from the car sets the least load). The shaft opens the floors it passes through; plans of every storey show it; Save as style keeps it for the project; Architecture → Elevator schedule lists them; IFC writes IfcTransportElement ELEVATOR.',
    aRo: 'Architecture → Elevator (LF), apoi clic în plan unde vine puțul: liftul merge de la acel nivel la cel mai înalt și i se deschide configuratorul. Alegi unul din douăsprezece feluri (rezidențial mic, pentru persoane standard, mediu, mare, trafic intens, accesibil pentru scaun rulant EN 81-70, de spital pentru paturi, de marfă, hidraulic, fără cameră a mașinii, panoramic din sticlă, lift de casă) și schimbi orice de mână: acționarea, sarcina nominală și persoanele, viteza, cabina, ușile, opririle deservite, groapa, înălțimea de siguranță, camera mașinii, pereții puțului. Tabelul din EN 81-20 verifică cabina după sarcină (Load and persons from the car pune sarcina minimă). Puțul deschide plăcile prin care trece; planurile fiecărui nivel îl arată; Save as style îl păstrează în proiect; Architecture → Elevator schedule le listează; IFC scrie IfcTransportElement ELEVATOR.',
    action: { label: 'Elevator', labelRo: 'Lift', run: { kind: 'tool', id: 'transport.elevator' } },
    source: 'testers\' reports #54 and #97',
  },
  {
    id: 'material-joints',
    q: ['How do I show the joints between walls of the same material?', 'Why is there no line between two walls?'],
    qRo: ['Cum arăt rosturile dintre pereți din același material?', 'De ce nu e linie între doi pereți?'],
    keywords: ['joint', 'joints', 'seam', 'line', 'between', 'same', 'material', 'aligned', 'coplanar', 'wood', 'clt', 'rost', 'rosturi', 'linie', 'intre', 'acelasi', 'lemn'],
    a: 'By default one material goes on from one element into the next without a line (two walls in line, a render over two storeys). To draw the joint: Manage → Materials, pick the material, tick Draw joints. The joint then shows in plans, elevations and the 3D view.',
    aRo: 'Implicit, un material trece de la un element la altul fără linie (doi pereți în prelungire, o tencuială peste două etaje). Ca să se vadă rostul: Gestionare → Materiale, alegi materialul și bifezi Desenează rosturile. Rostul apare apoi în planuri, fațade și în 3D.',
    action: { label: 'Open Materials', labelRo: 'Deschide Materials', run: { kind: 'tool', id: 'manage.materials' } },
    source: 'report #22',
  },
  {
    id: 'roof-gables',
    q: ['How do I make a gable end on a roof?', 'How do I make a mansard or a gambrel?', 'Why does a wall go through the roof?'],
    qRo: ['Cum fac un fronton la acoperiș?', 'Cum fac o mansardă?', 'De ce iese peretele prin acoperiș?'],
    keywords: ['roof', 'gable', 'gambrel', 'mansard', 'hip', 'eave', 'pitch', 'wall', 'through', 'acoperis', 'fronton', 'mansarda', 'streasina', 'panta', 'perete'],
    a: 'Select the roof: its section in the inspector has the shape (hip, gable, shed, mansard, flat), the pitch, and every edge with its kind (eave or gable), pitch and overhang. A mansard with gable edges is a gambrel. The walls of the roof\'s level stop under it and rise to its gables on their own; a wall of another level follows it after Architecture → Attach to roof (AR).',
    aRo: 'Selectează acoperișul: secțiunea lui din inspector are forma (în patru ape, două ape, o apă, mansardă, terasă), panta și fiecare margine cu felul ei (streașină sau fronton), panta și consola. O mansardă cu margini de fronton e o mansardă cu fronturi. Pereții de pe nivelul acoperișului se opresc singuri sub el și urcă până la fronton; un perete de pe alt nivel îl urmează după Architecture → Attach to roof (AR).',
    action: { label: 'Go to the Architecture tab', labelRo: 'Mergi la tabul Architecture', run: { kind: 'tab', id: 'architecture' } },
    source: 'report #24',
  },
  {
    id: 'draw-order',
    q: ['How to change the overlap of 2D annotation objects?', 'How do I change which drawing is on top?', 'How do I bring a hatch to the front or send it to the back?', 'How do I put a text over a hatch?'],
    qRo: ['Cum schimb suprapunerea obiectelor 2D?', 'Cum schimb ce desen e deasupra?', 'Cum aduc o hașură în față sau o trimit în spate?', 'Cum pun un text peste o hașură?'],
    keywords: ['overlap', 'overlapping', 'order', 'draworder', 'front', 'back', 'top', 'bottom', 'above', 'under', 'behind', 'forward', 'backward', 'hatch', 'fill', 'annotation', 'annotations', '2d', 'text', 'line', 'suprapunere', 'suprapun', 'ordine', 'fata', 'spate', 'deasupra', 'dedesubt', 'peste', 'hasura', 'umplere', 'adnotare', 'adnotari'],
    a: 'Select the drafted elements (lines, hatches and fills, texts, dimensions, tags), right-click and choose Bring to front, Bring forward, Send backward or Send to back; the Draft and Annotate tabs have them in Order, with Ctrl+Shift+], Ctrl+], Ctrl+[ and Ctrl+Shift+[. Forward and backward step past the next element they overlap. Drafting draws over the model; Send behind the model puts a hatch under the walls\' cut. On the command line DRAWORDER (DRO) asks Above objects, Under objects, Front, Back or behind Model. The order is the view\'s own, one undo step, and sheets, the PDF and the DXF print it the same.',
    aRo: 'Selectează elementele desenate (linii, hașuri și umpleri, texte, cote, etichete), clic dreapta și alege Adu în față, Adu mai în față, Trimite mai în spate sau Trimite în spate; tab-urile Desen și Adnotări le au în grupul Ordine, cu Ctrl+Shift+], Ctrl+], Ctrl+[ și Ctrl+Shift+[. Înainte și înapoi trec de următorul element peste care se suprapun. Desenul 2D stă peste model; Trimite în spatele modelului pune o hașură sub secțiunea pereților. În linia de comandă DRAWORDER (DRO) întreabă Above objects, Under objects, Front, Back sau behind Model. Ordinea e a vederii, se anulează dintr-un pas, iar planșele, PDF-ul și DXF-ul o tipăresc la fel.',
    action: { label: 'Go to the Draft tab', labelRo: 'Mergi la tabul Desen', run: { kind: 'tab', id: 'draft' } },
    source: 'report #44',
  },
  {
    id: 'wall-opening-edit',
    q: ['How do I edit a wall opening like a door or a window?', 'Can I change a wall opening into a door or a window?', 'How do I change an opening to another type?'],
    qRo: ['Cum editez un gol în perete ca pe o ușă sau o fereastră?', 'Pot transforma un gol în perete în ușă sau fereastră?', 'Cum schimb un gol în alt tip?'],
    keywords: ['opening', 'openings', 'edit', 'editing', 'window', 'type', 'fixed', 'chosen', 'change', 'convert', 'reveal', 'lining', 'plaster', 'lintel', 'head', 'arch', 'gol', 'golul', 'goluri', 'editez', 'schimb', 'transform', 'tip', 'glaf', 'glafuri', 'tencuiala', 'captuseala', 'buiandrug', 'abertura', 'hueco', 'ouverture', 'apertura', 'offnung', 'otwor', 'abning'],
    a: 'Select the opening (a click in its gap in the plan or its hole in 3D): in Properties its width, height, sill, place along the wall and head (rectangle, segmental or elliptical arch, semicircle, radiused corners) are its own, and so are its Reveal finish (none, plaster or a lining, with its thickness and material, round the jambs and the head) and its Lintel (the wall\'s rule, or none). Several openings selected change together. Edit the opening… opens its configurator with a picture. Change to door… or Change to window… fills it with a door or window of a type where it is, keeping its place, sill and GlobalId (Fit the type to the opening makes a type of its size); a door or window\'s Change to opening takes it out again, the hole left as it was. Each is one undo step; in IFC an opening stays an opening voiding the wall, with nothing filling it.',
    aRo: 'Selectează golul (un clic în spațiul lui din plan sau în gaura lui în 3D): în Properties lățimea, înălțimea, parapetul, locul de-a lungul peretelui și forma de sus (dreptunghi, arc segmentat sau eliptic, semicerc, colțuri rotunjite) sunt ale lui, la fel finisajul glafurilor (Reveal finish: niciunul, tencuială sau o căptușeală, cu grosimea și materialul ei, pe glafuri și pe partea de sus) și buiandrugul (Lintel: regula peretelui sau niciunul). Mai multe goluri selectate se schimbă împreună. Edit the opening… deschide configuratorul lui, cu un desen. Change to door… sau Change to window… îl umple cu o ușă sau o fereastră de un tip acolo unde e, păstrându-i locul, parapetul și GlobalId-ul (Fit the type to the opening face un tip de mărimea lui); Change to opening, la o ușă sau fereastră, o scoate din nou, golul rămânând cum era. Fiecare e un singur pas de anulare; în IFC un gol rămâne un gol care străpunge peretele, fără nimic în el.',
    source: 'report #114',
  },
  {
    id: 'opening-height',
    q: ['How do I show the opening height under the dimension line?', 'How do I write the window height below the dimension?', 'Can a dimension show a door\'s height and the sill?'],
    qRo: ['Cum arăt înălțimea golului sub linia de cotă?', 'Cum scriu înălțimea ferestrei sub cotă?', 'Poate o cotă să arate înălțimea ușii și parapetul?'],
    keywords: ['opening', 'height', 'below', 'under', 'dimension', 'line', 'window', 'door', 'sill', 'parapet', 'gol', 'golului', 'inaltime', 'inaltimea', 'sub', 'cota', 'cotei', 'fereastra', 'ferestrei', 'usa', 'usii'],
    a: 'A dimension segment from one jamb of a door, window or opening to the other writes the width over the line and the height under it, read from the model, so it follows the opening. Manage → Drafting standards → Dimensions → Opening height chooses how: off, 150, h=150, h=150 over p=90 (the sill), 150/90, h=150, p=90 on one line, or custom: the style\'s Opening text, a format of your own with your prefixes ({h} the height, {p} the sill, | a new line, [ ] only when there is a sill, e.g. H {h}[, S {p}]), in the style\'s unit. New projects have it on; an older project turns it on there.',
    aRo: 'Un segment de cotă de la un glaf la celălalt al unei uși, ferestre sau gol scrie lățimea deasupra liniei și înălțimea sub ea, citită din model, deci urmează golul. Gestionare → Standarde de desen → Dimensiuni → Înălțimea golului alege cum: oprit, 150, h=150, h=150 peste p=90 (parapetul), 150/90, h=150, p=90 pe un rând, sau personalizat: Textul golului din stil, un format al tău cu prefixele tale ({h} înălțimea, {p} parapetul, | un rând nou, [ ] doar când există parapet, de ex. H {h}[, S {p}]), în unitatea stilului. Proiectele noi îl au pornit; într-un proiect mai vechi îl pornești acolo.',
    action: { label: 'Open Drafting standards', labelRo: 'Deschide Drafting standards', run: { kind: 'tool', id: 'manage.standards' } },
    source: 'report #92',
  },
  {
    id: 'textures',
    q: ['How do I put my own texture on a material?', 'Can I use my own image for a material?', 'Do textures go into the 3D export?'],
    qRo: ['Cum pun o textură proprie pe un material?', 'Pot folosi o imagine a mea pentru un material?', 'Texturile ajung în exportul 3D?'],
    keywords: ['texture', 'textures', 'png', 'jpg', 'jpeg', 'glb', 'gltf', 'usdz', 'textura', 'texturi'],
    a: 'Manage → Materials, pick the material, Own image → Import image… (PNG or JPEG). Set how wide and high the picture lies on the model (W and H, metres); it shows in the 3D view, is kept in the project, and goes out with the GLB, glTF and USDZ exports (DAE and USDA are one file without images).',
    aRo: 'Gestionare → Materiale, alegi materialul, Imagine proprie → Importă o imagine… (PNG sau JPEG). Setezi cât de lată și de înaltă stă imaginea pe model (W și H, metri); apare în vederea 3D, se păstrează în proiect și pleacă odată cu exporturile GLB, glTF și USDZ (DAE și USDA sunt un singur fișier, fără imagini).',
    action: { label: 'Open Materials', labelRo: 'Deschide Materials', run: { kind: 'tool', id: 'manage.materials' } },
    source: 'faq',
  },
  {
    id: 'pat',
    q: ['How do I import my own hatch patterns (.pat)?', 'Can I use AutoCAD hatch patterns?'],
    qRo: ['Cum import hașurile mele (.pat)?', 'Pot folosi hașuri din AutoCAD?'],
    keywords: ['hatch', 'hatches', 'pattern', 'patterns', 'pat', 'autocad', 'fill', 'hasura', 'hasuri', 'model', 'modele'],
    a: 'Manage → Materials → Import .pat: every pattern in the file comes into the project and can be picked as a material\'s hatch. The file is also kept in My patterns on this computer: Add to this project brings them into any other project.',
    aRo: 'Gestionare → Materiale → Importă .pat: fiecare model din fișier intră în proiect și poate fi ales ca hașura unui material. Fișierul se păstrează și în Modelele mele pe acest calculator: Adaugă în acest proiect le aduce în orice alt proiect.',
    action: { label: 'Open Materials', labelRo: 'Deschide Materials', run: { kind: 'tool', id: 'manage.materials' } },
    source: 'faq',
  },
  {
    id: 'walls',
    q: ['How do I draw walls?', 'How do I change a wall type?'],
    qRo: ['Cum desenez pereți?', 'Cum schimb tipul unui perete?'],
    keywords: ['wall', 'walls', 'draw', 'type', 'layers', 'thickness', 'perete', 'pereti', 'desenez', 'tip', 'straturi', 'grosime', 'muro', 'muros', 'pared', 'paredes', 'espesor', 'mur', 'murs', 'paroi', 'epaisseur', 'parete', 'pareti', 'spessore', 'wand', 'waende', 'wande', 'mauer', 'dicke', 'sciana', 'sciany', 'grubosc', 'vaeg', 'vaegge', 'tykkelse', 'parede', 'espessura', '墙', '墙体', '厚度'],
    a: 'Architecture → Wall (or type WA): click the start, then each corner; Enter or Esc ends. Corners join on their own. The type (its layers and thickness) is chosen in the bar while drawing, or changed for a selected wall in the inspector; Architecture → Wall types edits the types.',
    aRo: 'Architecture → Wall (sau scrie WA): un clic la început, apoi la fiecare colț; Enter sau Esc termină. Colțurile se îmbină singure. Tipul (straturile, grosimea) se alege din bară în timp ce desenezi sau se schimbă în inspector pentru peretele selectat; Architecture → Wall types editează tipurile.',
    action: { label: 'Draw a wall', labelRo: 'Desenează un perete', run: { kind: 'tool', id: 'architecture.wall' } },
    source: 'faq',
  },
  {
    id: 'stairs',
    q: ['How do I make a stair?', 'How do I draw a staircase?', 'How do I change the shape or the steps of a stair?'],
    qRo: ['Cum fac o scară?', 'Cum desenez o scară interioară?', 'Cum schimb forma sau treptele unei scări?'],
    keywords: ['stair', 'stairs', 'staircase', 'stairway', 'tread', 'treads', 'riser', 'risers', 'flight', 'landing', 'spiral', 'scara', 'scari', 'scarii', 'trepte', 'treapta', 'podest',
      // Spanish, Portuguese, French, Italian, German, Polish, Danish, Chinese
      'escalera', 'escaleras', 'peldano', 'peldanos', 'escada', 'escadas', 'degrau', 'degraus', 'escalier', 'escaliers', 'gradino', 'gradini', 'treppe', 'treppen', 'schody', 'trappe', 'trapper', '楼梯', '台阶'],
    a: 'Architecture → Stair (ST): click the foot of the stair (the middle of its first riser), then a point in the direction it climbs; for an L or U stair a third click, left or right, sets the way it turns. It climbs from its storey to the one above, and Lapin works out the risers and treads from the height and the type\'s rules. Its shape (straight, with landing, L, U, winders, spiral, curved…), width, rules and railing come from the type: Architecture → Stair types, and Stair by sketch draws any outline.',
    aRo: 'Architecture → Stair (ST): dă clic pe piciorul scării (mijlocul primei contratrepte), apoi pe un punct în direcția în care urcă; la o scară în L sau în U un al treilea clic, la stânga sau la dreapta, alege sensul în care se întoarce. Urcă de la etajul ei la cel de deasupra, iar Lapin calculează contratreptele și treptele din înălțime și din regulile tipului. Forma (dreaptă, cu podest, în L, în U, cu trepte balansate, în spirală, curbă…), lățimea, regulile și balustrada vin din tip: Architecture → Stair types, iar Stair by sketch desenează orice contur.',
    action: { label: 'Draw a stair', labelRo: 'Desenează o scară', run: { kind: 'tool', id: 'architecture.stair' } },
    source: 'forum topic 648',
  },
  {
    id: 'levels',
    q: ['How do I add a level?', 'How do I set the height of a storey?', 'Can a level be below zero?'],
    qRo: ['Cum adaug un nivel?', 'Cum setez înălțimea unui etaj?', 'Poate fi un nivel sub cota zero?'],
    keywords: ['level', 'levels', 'storey', 'storeys', 'story', 'floor', 'height', 'elevation', 'basement', 'top', 'base', 'nivel', 'niveluri', 'etaj', 'etaje', 'inaltime', 'cota', 'subsol', 'baza', 'varf', 'nivel', 'niveles', 'planta', 'plantas', 'piso', 'pisos', 'niveau', 'niveaux', 'etage', 'etages', 'livello', 'livelli', 'piano', 'geschoss', 'ebene', 'stockwerk', 'poziom', 'kondygnacja', 'pietro', 'niveauer', 'pavimento', 'andar', 'andares', '楼层', '标高'],
    a: 'In the project browser, Levels → + adds a level above. Select a level to see its base level and top level in the inspector, either above or below ±0.00; its height is what lies between. Moving the base keeps the top where it is.',
    aRo: 'În arborele proiectului, Levels → + adaugă un nivel deasupra. Selectează un nivel ca să-i vezi în inspector cota de bază și cota de sus, oricare peste sau sub ±0,00; înălțimea e diferența. Mutarea bazei ține vârful pe loc.',
    source: 'faq',
  },
  {
    id: 'underlay',
    q: ['How do I see the floor below while drawing?', 'How do I show another level in a plan?'],
    qRo: ['Cum văd etajul de dedesubt când desenez?', 'Cum arăt alt nivel în plan?'],
    keywords: ['underlay', 'below', 'other', 'level', 'floor', 'reference', 'faded', 'snap', 'show', 'dedesubt', 'referinta', 'alt', 'nivel', 'etaj', 'estompat'],
    a: 'In a plan\'s bar, choose Underlay: <level>. That level\'s plan shows beneath, faded and grey: you can snap to it, not select it. To print other levels\' elements on the plan itself, set them in the plan view\'s properties (Storeys shown).',
    aRo: 'În bara planului alegi Underlay: <nivel>. Planul acelui nivel apare dedesubt, estompat și gri: faci snap pe el, dar nu îl selectezi. Ca elementele altor niveluri să apară tipărite în plan, le alegi în proprietățile vederii de plan (nivelurile afișate).',
    source: 'faq',
  },
  {
    id: 'sections',
    q: ['How do I make a section?', 'How do I make the elevations?'],
    qRo: ['Cum fac o secțiune?', 'Cum fac fațadele?'],
    keywords: ['section', 'sections', 'cut', 'elevation', 'elevations', 'facade', 'view', 'sectiune', 'sectiuni', 'fatada', 'fatade', 'vedere', 'seccion', 'secciones', 'corte', 'alzado', 'fachada', 'coupe', 'facade', 'sezione', 'prospetto', 'facciata', 'schnitt', 'ansicht', 'fassade', 'przekroj', 'elewacja', 'snit', 'facade', 'secao', '剖面', '立面'],
    a: 'In the project browser, Sections → + then draw the cut line in a plan (two clicks, then the side it looks to); Elevations → + makes the four elevations. Each opens as a tab and is drawn from the model, kept up to date.',
    aRo: 'În arborele proiectului, Sections → +, apoi desenezi linia de secțiune în plan (două clicuri, apoi partea în care privește); Elevations → + face cele patru fațade. Fiecare se deschide într-un tab și se desenează din model, mereu la zi.',
    source: 'faq',
  },
  {
    id: 'sheets-pdf',
    q: ['How do I print or export a PDF?', 'How do I make a sheet?', 'Can I export DXF?'],
    qRo: ['Cum tipăresc sau export un PDF?', 'Cum fac o planșă?', 'Pot exporta DXF?'],
    keywords: ['print', 'pdf', 'export', 'sheet', 'sheets', 'layout', 'paper', 'dxf', 'tipar', 'tiparesc', 'export', 'plansa', 'planse', 'hartie', 'imprimir', 'imprimer', 'stampare', 'stampa', 'drucken', 'drukuj', 'drukowanie', 'udskriv', 'plano', 'planos', 'lamina', 'feuille', 'tavola', 'arkusz', 'blatt', '打印', '图纸', '导出'],
    a: 'In the project browser, Sheets → + makes a sheet; drag views onto it. In a sheet\'s bar, PDF and DXF export it. Views keep their scale and stay linked to the model.',
    aRo: 'În arborele proiectului, Sheets → + face o planșă; tragi vederile pe ea. Din bara planșei, PDF și DXF o exportă. Vederile își păstrează scara și rămân legate de model.',
    source: 'faq',
  },
  {
    id: 'save-open',
    q: ['How do I save my project?', 'Where is my file?', 'How do I open a project?'],
    qRo: ['Cum salvez proiectul?', 'Unde e fișierul meu?', 'Cum deschid un proiect?'],
    keywords: ['save', 'open', 'file', 'project', 'lapin', 'download', 'lost', 'recover', 'salvez', 'deschid', 'fisier', 'proiect', 'pierdut', 'recuperez', 'guardar', 'abrir', 'archivo', 'proyecto', 'enregistrer', 'ouvrir', 'fichier', 'projet', 'salvare', 'aprire', 'progetto', 'speichern', 'offnen', 'oeffnen', 'datei', 'projekt', 'zapisz', 'otworz', 'plik', 'gem', 'aabn', 'fil', 'salvar', 'arquivo', 'projeto', '保存', '打开', '文件', '项目'],
    a: 'File → Save (Ctrl S) writes a .lapin file. On the desktop it saves next to where you chose; in the browser Chrome and Edge save to the same file, Safari and Firefox download it. Unsaved work is kept as you go: after a crash the start screen offers to recover it.',
    aRo: 'File → Save (Ctrl S) scrie un fișier .lapin. Pe desktop îl salvează unde ai ales; în browser, Chrome și Edge salvează în același fișier, Safari și Firefox îl descarcă. Lucrul nesalvat e păstrat pe parcurs: după o cădere, ecranul de start oferă recuperarea lui.',
    source: 'faq',
  },
  {
    id: 'language',
    q: ['How do I switch to Romanian or Spanish?', 'How do I switch to German, French or Danish?', 'How do I switch to Italian?', 'How do I switch to Polish or Portuguese?', 'Can I change the language?'],
    qRo: ['Cum trec interfața în engleză?', 'Pot schimba limba?'],
    keywords: ['language', 'romanian', 'english', 'spanish', 'translate', 'limba', 'romana', 'engleza', 'spaniola', 'traducere', 'espanol', 'idioma', 'german', 'deutsch', 'french', 'francais', 'danish', 'dansk', 'germana', 'franceza', 'daneza', 'sprache', 'langue', 'sprog', 'lao', 'laotian', 'laotiana', 'italian', 'italiano', 'italiana', 'lingua', 'polish', 'polski', 'polska', 'poloneza', 'jezyk', 'portuguese', 'portugues', 'portugheza', 'brasil', '中文', '语言', '汉语', 'chinese', 'chineza', 'lengua', 'idioma', 'sprak', 'vietnamese', 'vietnameza', 'tieng viet'],
    a: 'Help (?) → English · Română · Español · Deutsch · Français · Dansk · Italiano · Polski · Português · ພາສາລາວ · 简体中文 · Ελληνικά · Svenska · ไทย · Русский · Українська · Lietuvių · 日本語 · עברית · Tiếng Việt switches the interface; it is remembered on this computer. ? → User guide opens the user guide in the same language (in English for Lao, Chinese, Greek, Swedish, Thai, Russian, Ukrainian, Lithuanian, Japanese, Hebrew and Vietnamese).',
    aRo: 'Help (?) → English · Română · Español · Deutsch · Français · Dansk · Italiano · Polski · Português · ພາສາລາວ schimbă limba interfeței; alegerea se ține minte pe acest calculator. ? → User guide deschide ghidul utilizatorului în aceeași limbă (în engleză pentru laoțiană).',
    source: 'faq',
  },
  {
    id: 'command-line',
    q: ['What are the keyboard shortcuts?', 'How does the command line work?', 'How do I turn ortho or snap off?'],
    qRo: ['Care sunt scurtăturile?', 'Cum funcționează linia de comandă?', 'Cum opresc ortho sau snap?'],
    keywords: ['shortcut', 'shortcuts', 'keyboard', 'command', 'line', 'type', 'ortho', 'snap', 'polar', 'keys', 'scurtaturi', 'tastatura', 'comanda', 'linie'],
    a: 'Type a tool\'s letters anywhere (WA wall, CO copy, M move, L line…) and Enter; the command line at the bottom asks for each point and takes typed lengths and angles. F3 turns object snap on or off, F8 ortho, F10 polar tracking. Each tool shows its letters in its tooltip.',
    aRo: 'Scrie literele unei unelte oriunde (WA perete, CO copiere, M mutare, L linie…) și Enter; linia de comandă de jos cere fiecare punct și primește lungimi și unghiuri scrise. F3 pornește sau oprește snap-ul, F8 ortho, F10 urmărirea polară. Fiecare unealtă își arată literele în tooltip.',
    source: 'faq',
  },
  {
    id: 'navigate',
    q: ['How do I zoom and pan?', 'How do I orbit the 3D view?'],
    qRo: ['Cum fac zoom și pan?', 'Cum rotesc vederea 3D?'],
    keywords: ['zoom', 'pan', 'orbit', 'rotate', 'navigate', 'fit', '3d', 'view', 'mouse', 'trackpad', 'rotesc', 'navighez', 'vedere'],
    a: 'The wheel or a pinch zooms where the cursor is; two fingers on a trackpad, or the middle or right button dragged, pan. In 3D the left button orbits. Fit (or ZE) shows everything; double-clicking the middle button too.',
    aRo: 'Rotița sau ciupitul face zoom unde e cursorul; două degete pe trackpad sau butonul din mijloc ori cel drept, trase, fac pan. În 3D butonul stâng rotește. Fit (sau ZE) arată tot; la fel dublu clic cu butonul din mijloc.',
    source: 'faq',
  },
  {
    id: 'storeys-3d',
    q: ['How do I hide levels in the 3D view?', 'How do I see one storey alone in 3D?', 'How do I look inside the building in 3D, floor by floor?'],
    qRo: ['Cum ascund nivelurile în vederea 3D?', 'Cum văd un singur etaj în 3D?', 'Cum mă uit în interiorul clădirii în 3D, etaj cu etaj?'],
    keywords: ['level', 'levels', 'storey', 'storeys', 'story', 'stories', 'floor', 'floors', 'invisible', 'hide', 'hidden', 'isolate', 'alone', 'only', 'whole', 'building', 'inside', '3d', 'nivel', 'niveluri', 'etaj', 'etaje', 'ascund', 'ascunde', 'invizibil', 'izolez', 'singur', 'interior', 'cladire', 'cladirii'],
    a: 'Right-click a level in the project browser and choose Show only this level in 3D, or Show this level and below in 3D (the building cut at that level). The 3D view then follows the active level: click another level in the browser to move up or down. View → Storeys shown (or the 3D view\'s properties) also lets you tick the storeys, show or hide what stands on no storey (the site, the terrain), and cut the model 1.20 m above the level, as a plan does. The chip at the bottom of the 3D view says what is shown; its × shows every storey again. A saved 3D view keeps its own choice.',
    aRo: 'Clic dreapta pe un nivel în browserul proiectului și alege Show only this level in 3D sau Show this level and below in 3D (clădirea tăiată la acel nivel). Vederea 3D urmează apoi nivelul activ: dă clic pe alt nivel în browser ca să urci sau să cobori. View → Storeys shown (sau proprietățile vederii 3D) îți permite și să bifezi etajele, să arăți sau să ascunzi ce nu e pe niciun etaj (amplasamentul, terenul) și să secționezi modelul la 1,20 m deasupra nivelului, ca un plan. Eticheta din josul vederii 3D spune ce se vede; × de pe ea arată din nou toate etajele. O vedere 3D salvată își păstrează propria alegere.',
    action: { label: 'Show the active level only', labelRo: 'Arată doar nivelul activ', run: { kind: 'tool', id: 'view.3dActiveStorey' } },
    source: 'report #29',
  },
  {
    id: 'updates',
    q: ['How do I update Lapin?', 'Which version do I have?', 'Is the web version slower?'],
    qRo: ['Cum actualizez Lapin?', 'Ce versiune am?', 'Versiunea web e mai lentă?'],
    keywords: ['update', 'updates', 'version', 'new', 'download', 'desktop', 'web', 'browser', 'slow', 'actualizare', 'actualizez', 'versiune', 'lent'],
    a: 'The desktop app looks for a newer build when it starts, and on Help → Check for updates; it asks first. The web version is always the latest. The desktop app is the fastest; the web one runs the same engine in the browser, a little slower.',
    aRo: 'Aplicația desktop caută o versiune nouă la pornire și din Help → Check for updates; întreabă înainte. Versiunea web e mereu cea mai nouă. Aplicația desktop e cea mai rapidă; cea web rulează același motor în browser, ceva mai încet.',
    source: 'faq',
  },
  {
    id: 'guide',
    q: ['Is there a manual or a user guide?', 'Where is the documentation?', 'Are there tutorials?'],
    qRo: ['Există un manual sau un ghid?', 'Unde e documentația?', 'Sunt tutoriale?'],
    keywords: ['manual', 'guide', 'documentation', 'docs', 'tutorial', 'tutorials', 'help', 'learn', 'ghid', 'documentatie', 'tutoriale', 'invat', 'manual', 'guia', 'ayuda', 'tutorial', 'documentacion', 'aide', 'guida', 'aiuto', 'anleitung', 'handbuch', 'hilfe', 'podrecznik', 'pomoc', 'vejledning', 'hjaelp', 'ajuda', '手册', '帮助', '教程', '指南'],
    a: 'The user guide at lapinbim.com/docs shows, page by page with pictures from the app, how to model walls, doors and windows, floors and roofs, structure, views, sheets and exports, in English, Romanian, Spanish, German, French, Danish, Italian, Polish and Brazilian Portuguese. It is also on ? → User guide, in the language of the interface.',
    aRo: 'Ghidul utilizatorului, la lapinbim.com/docs, arată pagină cu pagină, cu imagini din aplicație, cum modelezi pereți, uși și ferestre, planșee și acoperișuri, structura, vederile, planșele și exporturile, în engleză, română, spaniolă, germană, franceză, daneză, italiană, poloneză și portugheză (Brazilia). Îl găsești și la ? → User guide, în limba interfeței.',
    action: { label: 'Open the user guide', labelRo: 'Deschide ghidul', run: { kind: 'guide' } },
    source: 'faq',
  },
  {
    id: 'report',
    q: ['How do I report a bug?', 'Where do I send an idea?'],
    qRo: ['Cum raportez o problemă?', 'Unde trimit o idee?'],
    keywords: ['bug', 'report', 'issue', 'problem', 'error', 'crash', 'idea', 'feedback', 'raportez', 'problema', 'eroare', 'idee', 'sugestie'],
    a: 'Help (?) → Report an issue: say what happened and what you expected, add a screenshot if it helps. It reaches us with the app\'s version and its last errors.',
    aRo: 'Help (?) → Report an issue: spune ce s-a întâmplat și ce așteptai, adaugă o captură dacă ajută. Ajunge la noi cu versiunea aplicației și ultimele ei erori.',
    action: { label: 'Report an issue', labelRo: 'Raportează o problemă', run: { kind: 'report' } },
    source: 'faq',
  },
  {
    id: 'rooms',
    q: ['How do I colour or hatch rooms on a plan?', 'How do I place a room?', 'How do I add a colour legend for rooms?'],
    qRo: ['Cum colorez sau hașurez încăperile pe un plan?', 'Cum pun o încăpere?', 'Cum adaug o legendă de culori pentru încăperi?'],
    keywords: ['room', 'rooms', 'space', 'spaces', 'colour', 'color', 'colours', 'colors', 'scheme', 'legend', 'function', 'department', 'area', 'incapere', 'incaperi', 'camera', 'camere', 'spatiu', 'culoare', 'culori', 'colorez', 'schema', 'legenda', 'functiune', 'suprafata', 'arie'],
    a: 'Architecture → Room (RM), then click inside the walls: Lapin finds the room\'s outline and keeps it up with the walls (Room by outline draws one). Give rooms a function or department in their properties, then View → Room colours: pick a scheme, a colour and/or a hatch for each value, and set "This plan shows". Annotate → Colour legend lists the colours the plan uses.',
    aRo: 'Architecture → Room (RM), apoi clic între pereți: Lapin găsește conturul încăperii și îl ține la zi cu pereții (Room by outline desenează unul). Dă încăperilor o funcțiune sau un departament în proprietăți, apoi View → Room colours: alegi o schemă, o culoare și/sau o hașură pentru fiecare valoare și setezi „This plan shows”. Annotate → Colour legend pune legenda culorilor folosite pe plan.',
    action: { label: 'Room colours', labelRo: 'Culorile încăperilor', run: { kind: 'tool', id: 'architecture.roomColors' } },
    source: 'faq',
  },
  {
    id: 'assistant',
    q: ['Can I ask an AI about my model?', 'Is there an AI assistant in Lapin?', 'How do I count the walls per storey or set a property on many elements at once?'],
    qRo: ['Pot întreba un AI despre model?', 'Are Lapin un asistent AI?', 'Cum număr pereții pe etaje sau pun o proprietate pe multe elemente odată?'],
    keywords: ['ai', 'assistant', 'chat', 'llm', 'ollama', 'gpt', 'model', 'report', 'firerating', 'asistent', 'raport', 'intreb', 'inteligenta'],
    a: 'In the desktop app: the Assistant tab beside Properties (View → Assistant). It runs a local model through Ollama on your computer (install Ollama and `ollama pull qwen3-coder:30b`); nothing leaves the machine. It reads the project, counts and sums (Lapin computes the numbers), makes tables you can export as CSV, and proposes property values you tick and apply as one undo step. It never changes geometry or deletes anything. The browser version has no assistant.',
    aRo: 'În aplicația desktop: fila Assistant de lângă Properties (View → Assistant). Folosește un model local prin Ollama, pe calculatorul tău (instalezi Ollama și `ollama pull qwen3-coder:30b`); nimic nu pleacă de pe calculator. Citește proiectul, numără și adună (numerele le calculează Lapin), face tabele pe care le exporți ca CSV și propune valori de proprietăți pe care le bifezi și le aplici ca un singur pas de anulare. Nu schimbă niciodată geometria și nu șterge nimic. Versiunea din browser nu are asistent.',
    action: { label: 'Open the user guide', labelRo: 'Deschide ghidul', run: { kind: 'guide' } },
    source: 'faq',
  },
  {
    id: 'lasso-select',
    q: ['Is there a lasso selection like in AutoCAD?', 'How do I select with a box or a lasso?', 'What is the difference between the blue and the green selection box?'],
    qRo: ['Există selecție lasso ca în AutoCAD?', 'Cum selectez cu o fereastră sau cu un lasou?', 'Care e diferența între chenarul albastru și cel verde?'],
    keywords: ['lasso', 'select', 'selection', 'box', 'window', 'crossing', 'polygon', 'drag', 'marquee', 'wp', 'cp', 'lasou', 'selectie', 'selectez', 'fereastra', 'chenar', 'poligon', 'trag'],
    a: 'In a plan, section, elevation or drafting view, drag with the left button and nothing selected under it. Dragged to the right the box is blue and takes what lies wholly inside it (a window); to the left it is green and dashed and takes everything it touches (crossing). Press Space while you drag and the box becomes a lasso that follows the mouse, keeping the mode it had; Space again goes back to the box. Shift adds to what is selected. On the command line, while a command asks you to select objects, type WP or CP and click the corners of a polygon, then Enter.',
    aRo: 'Într-un plan, o secțiune, o elevație sau un desen, trage cu butonul stâng, fără nimic selectat sub cursor. Tras spre dreapta, chenarul e albastru și ia ce e cuprins în întregime în el (fereastră); spre stânga e verde și punctat și ia tot ce atinge (crossing). Apasă Space în timp ce tragi și chenarul devine un lasou care urmează mouse-ul, cu modul pe care îl avea; Space din nou revine la chenar. Shift adaugă la ce e selectat. Pe linia de comandă, când o comandă cere să selectezi obiecte, scrie WP sau CP și dă clic pe colțurile unui poligon, apoi Enter.',
    source: 'faq',
  },
  {
    id: 'display-quality',
    q: ['The 3D view is slow with a big model: what can I do?', 'Why does a far object look coarser?', 'How precise are curves in Lapin?'],
    qRo: ['Vederea 3D merge greu cu un model mare: ce pot face?', 'De ce arată mai grosier un obiect îndepărtat?', 'Cât de precise sunt curbele în Lapin?'],
    keywords: ['slow', 'fast', 'speed', 'performance', 'lag', 'fps', 'quality', 'precision', 'precise', 'coarse', 'lod', 'detail', 'curve', 'facets', 'greu', 'incet', 'viteza', 'calitate', 'precizie', 'grosier', 'detaliu', 'curba', 'fatete'],
    a: 'Display precision (Project settings → Project, or the button in View → Display quality) chooses how the 3D view draws parts of many triangles (an imported plant, furniture, pipes) when they are far away: Balanced draws a far part coarser only where the difference is under a pixel, Fast lets it stray up to 3 pixels, Precise draws every part as it is. It is the project\'s setting and changes only the screen: the model, its drawings, exports and quantities keep their full precision, and every curve is made of straight pieces at most a millimetre off it. A model of many small elements gains less from it than one with heavy parts; hiding storeys or categories you do not need (View → Visibility) helps there.',
    aRo: 'Precizia afișării (Setările proiectului → Proiect, sau butonul din Vedere → Calitate afișare) alege cum desenează vederea 3D piesele cu multe triunghiuri (o instalație importată, mobilier, țevi) când sunt departe: Echilibrat desenează mai grosier o piesă îndepărtată doar unde diferența e sub un pixel, Rapid o lasă să se abată până la 3 pixeli, Precis desenează fiecare piesă așa cum e. E o setare a proiectului și schimbă doar ecranul: modelul, desenele, exporturile și cantitățile își păstrează toată precizia, iar fiecare curbă e făcută din bucăți drepte care se abat de la ea cel mult un milimetru. Un model cu multe elemente mici câștigă mai puțin decât unul cu piese grele; acolo ajută să ascunzi nivelurile sau categoriile de care nu ai nevoie (Vedere → Vizibilitate).',
    source: 'faq',
  },
  {
    id: 'studio-sketch-on-face',
    q: ['How do I sketch on a face or a wall?', 'Can I draw on an elevation or on any plane?', 'What is a reference plane?'],
    qRo: ['Cum schițez pe o față sau pe un perete?', 'Pot desena pe o elevație sau pe orice plan?', 'Ce e un plan de referință?'],
    keywords: ['work', 'plane', 'workplane', 'reference', 'face', 'sketch', 'elevation', 'facade', 'draw', 'plan', 'lucru', 'fata', 'schita', 'elevatie', 'fatada', 'desenez'],
    a: 'Studio → Plane on face, then click a face in 3D: a reference plane opens as a view on that face. Draft a closed outline on it and Extrude, Sweep or Revolve it: the solid stands on the face. Plane from view and Plane by 3 points make one elsewhere. Plans, sections and elevations take sketches too. Reference planes are listed under Reference planes in the project browser; their properties move and turn them.',
    aRo: 'Studio → Plan pe față, apoi clic pe o față în 3D: un plan de referință se deschide ca vedere pe fața aceea. Desenează un contur închis pe el și Extrudează, Mătură sau Rotește-l: solidul stă pe față. Plan din vedere și Plan prin 3 puncte fac unul în altă parte. Planurile, secțiunile și elevațiile primesc și ele schițe. Planurile de referință sunt sub Planuri de referință în navigatorul proiectului; proprietățile lor le mută și le rotesc.',
    source: 'faq',
  },
  {
    id: 'studio-push-pull',
    q: ['Is there push/pull like in SketchUp?', 'How do I fillet or chamfer an edge?', 'How do I hollow a solid?'],
    qRo: ['Există push/pull ca în SketchUp?', 'Cum racordez sau teșesc o muchie?', 'Cum golesc un solid?'],
    keywords: ['push', 'pull', 'pushpull', 'fillet', 'chamfer', 'round', 'bevel', 'edge', 'shell', 'hollow', 'split', 'array', 'sketchup', 'impinge', 'trage', 'racordare', 'tesire', 'muchie', 'coaja', 'golesc', 'imparte', 'matrice'],
    a: 'In 3D, on the Studio tab: Push/Pull (PU) moves the face you click out or in by the distance you type beside the cursor; Fillet edge (FE) and Chamfer edge (CE) round or bevel the edge nearest your click (or every edge round the face); Shell hollows the selected solids; Split, Slice, Array, Polar array, Rotate 3D, Mirror 3D and Move 3D do the rest. Each is a step listed in the solid\'s properties, where it can be switched off, moved, changed or removed, and redone when the sketch changes. On walls and other elements, Push/Pull adds a solid or cuts into them; Make Studio solid lets them take every step.',
    aRo: 'În 3D, în fila Studio: Împinge/Trage (PU) mută fața pe care dai clic în afară sau înăuntru cu distanța scrisă lângă cursor; Racordează muchia (FE) și Teșește muchia (CE) rotunjesc sau teșesc muchia cea mai apropiată de clic (sau toate muchiile feței); Coajă golește solidele selectate; Împarte, Retează, Matrice, Matrice polară, Rotește 3D, Oglindește 3D și Mută 3D fac restul. Fiecare e un pas din proprietățile solidului, unde poate fi oprit, mutat, schimbat sau scos, și se reface când se schimbă schița. Pe pereți și alte elemente, Împinge/Trage adaugă un solid sau taie în ele; Fă solid Studio le face să primească toți pașii.',
    source: 'faq',
  },
  {
    id: 'direct-new-solid',
    q: ['How do I make a new solid from a face without changing the original?', 'Is there DME (Direct Modeling Extrude) like in BricsCAD?', 'How do I extend an existing slab as a separate new element?'],
    qRo: ['Cum fac un solid nou dintr-o față fără să schimb originalul?', 'Există DME (Direct Modeling Extrude) ca în BricsCAD?', 'Cum prelungesc o placă existentă ca element nou separat?'],
    keywords: ['dme', 'extrude', 'new', 'solid', 'ctrl', 'bricscad', 'independent', 'separate', 'existing', 'phase', 'extension', 'extrudeaza', 'nou', 'separat', 'existent', 'faza', 'prelungire'],
    a: 'In 3D, on the Studio tab: hold Ctrl (⌘ on a Mac) while you click or press Enter to apply Push/Pull, or switch on New solid in its bar: the face becomes a new solid of its own, drawn blue while you drag, and the original stays as it is. Extrude new solid (DME, in Modify) does the same as a command of its own and lets you choose the phase the new solid is created in, such as New construction beside an Existing slab. Its distance, class and phase are then in its properties.',
    aRo: 'În 3D, în fila Studio: ține apăsat Ctrl (⌘ pe Mac) când dai clic sau apeși Enter ca să aplici Împinge/Trage, sau pornește Solid nou în bara lui: fața devine un solid nou de sine stătător, desenat cu albastru cât tragi, iar originalul rămâne cum e. Extrudează solid nou (DME, în Modifică) face același lucru ca o comandă separată și te lasă să alegi faza în care e creat solidul nou, de pildă Construcție nouă lângă o placă Existentă. Distanța, clasa și faza lui sunt apoi în proprietăți.',
    action: { label: 'Extrude new solid (DME)', labelRo: 'Extrudează solid nou (DME)', run: { kind: 'tool', id: 'studio.dme' } },
    source: 'report #297',
  },
  {
    id: 'panel-sides',
    q: ['How do I move the interface to the other side?', 'Can I put the project browser on the right and the properties on the left?', 'Can the browser and the properties be one under the other?'],
    qRo: ['Cum mut interfața pe cealaltă parte?', 'Pot pune browserul de proiect în dreapta și proprietățile în stânga?', 'Pot avea browserul și proprietățile unul sub altul?'],
    keywords: ['side', 'sides', 'left', 'right', 'swap', 'move', 'panel', 'panels', 'interface', 'layout', 'browser', 'properties', 'stack', 'stacked', 'other', 'under', 'revit', 'stanga', 'dreapta', 'parte', 'interfata', 'panou', 'panouri', 'proprietati', 'aspect', 'sub',
      // Spanish, Portuguese, French, Italian, German, Polish, Danish, Chinese
      'lado', 'otro', 'interfaz', 'izquierda', 'derecha', 'paneles', 'propiedades', 'navegador', 'esquerda', 'direita', 'painel', 'paineis', 'propriedades', 'gauche', 'droite', 'cote', 'interface', 'panneau', 'panneaux', 'proprietes', 'navigateur', 'sinistra', 'destra', 'lato', 'pannello', 'pannelli', 'proprieta', 'links', 'rechts', 'seite', 'oberflache', 'eigenschaften', 'lewo', 'prawo', 'strona', 'strone', 'wlasciwosci', 'panele', 'venstre', 'hojre', 'side', 'egenskaber', '左', '右', '面板', '侧', '属性'],
    a: 'View → Panels puts the project browser and the properties where you want them: Browser left, Properties right (the default), Browser right, Properties left, or both on the left or both on the right, one under the other as in Revit, with a divider between them you drag (double-click it to halve). Each panel still folds to a rail (Ctrl+B, Ctrl+Shift+B), and the assistant tab stays with the properties. The choice is kept on this computer.',
    aRo: 'View → Panels pune browserul de proiect și proprietățile unde vrei: Browser left, Properties right (implicit), Browser right, Properties left, sau ambele în stânga ori ambele în dreapta, unul sub altul ca în Revit, cu un separator între ele pe care îl tragi (dublu clic îl pune la jumătate). Fiecare panou se pliază în continuare într-o bară (Ctrl+B, Ctrl+Shift+B), iar fila asistentului rămâne cu proprietățile. Alegerea se păstrează pe acest calculator.',
    action: { label: 'Browser right, Properties left', labelRo: 'Browser right, Properties left', run: { kind: 'tool', id: 'view.panels.swapped' } },
    source: 'report #123',
  },
  {
    id: 'move-3d',
    q: ['How do I move an object in 3D and snap it to another one?', 'Can I move a stair onto the corner of a floor in the 3D view?', 'How do I move something up or down in 3D?'],
    qRo: ['Cum mut un obiect în 3D și îl prind de altul?', 'Pot muta o scară pe colțul unei plăci în vederea 3D?', 'Cum mut ceva în sus sau în jos în 3D?'],
    keywords: ['3d', 'snap', 'snaps', 'level', 'lifts', 'lifted', 'climbs', 'finish', 'nivel', 'ridica', 'urca', 'finisaj', 'corner', 'endpoint', 'edge', 'face', 'area', 'desired', 'smoothly', 'object', 'stair', 'slab', 'up', 'down', 'height', 'axis', 'sketchup', 'prind', 'colt', 'muchie', 'fata', 'obiect', 'scara', 'placa', 'sus', 'jos', 'inaltime', 'cota', 'axa'],
    a: 'Select it, then Move (M) or Copy (CO) with the 3D view in front: click the base point (a corner, an edge or a face of the element: the cursor names what it snaps to, Endpoint, Midpoint, On edge, On face), then where it goes, a corner or an edge of another element. The selection follows the cursor in 3D; a wall, a stair, a column, a floor or anything else standing on its level keeps its level (so a stair moved by its top corner onto a floor\'s corner does not climb the few centimetres of the floor\'s finish) unless you go up or down along the blue axis or type dx,dy,dz. From the base the red, green and blue axes are inferred, → ← ↑ lock one and Shift holds it. Nothing selected? Move asks for the elements: click them in 3D, then Enter. Type a length (along the way the cursor points) or dx,dy,dz and press Enter. You can also press on a selected element and drag it: it moves the same way (View → Drag to move in 3D turns that off).',
    aRo: 'Selectează-l, apoi Move (M) sau Copy (CO) cu vederea 3D în față: dă clic pe punctul de bază (un colț, o muchie sau o față a elementului; cursorul spune de ce se prinde: Endpoint, Midpoint, On edge, On face), apoi unde ajunge, un colț sau o muchie a altui element. Selecția urmează cursorul în 3D; un perete, o scară, un stâlp, o placă sau orice stă pe nivelul lui își păstrează nivelul (așa că o scară mutată de colțul de sus pe colțul unei plăci nu urcă cei câțiva centimetri ai finisajului plăcii), dacă nu mergi în sus sau în jos pe axa albastră sau nu scrii dx,dy,dz. Din punctul de bază se deduc axele roșie, verde și albastră, → ← ↑ blochează una, Shift o ține. Nimic selectat? Move cere elementele: dă clic pe ele în 3D, apoi Enter. Scrie o lungime (pe direcția cursorului) sau dx,dy,dz și apasă Enter. Poți și să apeși pe un element selectat și să-l tragi: se mută la fel (View → Drag to move in 3D oprește asta).',
    source: 'report #104',
  },
  {
    id: 'place-3d',
    q: ['Can I draw walls and floors in the 3D view?', 'How do I add architecture components in 3D, not only in plan?', 'Can I work fully in 3D?'],
    qRo: ['Pot desena pereți și plăci în vederea 3D?', 'Cum adaug elemente de arhitectură în 3D, nu doar în plan?', 'Pot lucra doar în 3D?'],
    keywords: ['3d', 'viewport', 'add', 'addable', 'editable', 'place', 'draw', 'wall', 'walls', 'floor', 'slab', 'column', 'beam', 'roof', 'component', 'components', 'fully', 'dropping', 'drop', 'dropped', 'catalog', 'grip', 'grips', 'adaug', 'desenez', 'catalog', 'mananer', 'manere', 'trag', 'perete', 'pereti', 'placa', 'stalp', 'grinda', 'acoperis', 'componente', 'complet'],
    a: 'Yes: with the 3D view in front, start the tool as in plan (Wall, Floor, Column, Railing, Roof…) and click its points. They go on the active level, snapped to the model (a floor\'s corner, a beam\'s end, an edge\'s middle, a DXF\'s lines), the outline drawn as you go; the red and green axes are inferred from the last point. Type a length (3000, 3000<30) or a rectangle\'s width,height and press Enter; Enter also closes a floor or ends a railing, Backspace takes a point back, Esc drops the points. A drag still turns the view. Doors and windows go where you click a wall\'s face. A catalog card or a ribbon tool dragged onto the 3D view starts its tool with that type, and one placed by a click (a column, furniture, a plant) goes where you drop it, on the storey of the floor you drop it on. Grips dragged in 3D snap as Move does (a corner, then a middle, then an edge, then the red and green axes from the grip\'s start, then a face), the snap named at the cursor; type a length or an angle while dragging. Move and Copy work in 3D too, snapped.',
    aRo: 'Da: cu vederea 3D în față, pornește unealta ca în plan (Wall, Floor, Column, Railing, Roof…) și dă clic pe punctele ei. Ele merg pe nivelul activ, prinse de model (colțul unei plăci, capătul unei grinzi, mijlocul unei muchii, liniile unui DXF), cu conturul desenat pe măsură ce lucrezi; din ultimul punct se deduc axele roșie și verde. Scrie o lungime (3000, 3000<30) sau lățime,înălțime pentru un dreptunghi și apasă Enter; Enter închide și o placă sau termină o balustradă, Backspace ia un punct înapoi, Esc renunță la puncte. O tragere rotește în continuare vederea. Ușile și ferestrele se pun unde dai clic pe fața unui perete. O carte din catalog sau o unealtă din ribbon trasă pe vederea 3D pornește unealta cu acel tip, iar una pusă printr-un clic (un stâlp, mobilier, o plantă) ajunge unde o lași, pe nivelul plăcii pe care o lași. Mânerele trase în 3D se prind ca la Move (un colț, apoi un mijloc, apoi o muchie, apoi axele roșie și verde din punctul mânerului, apoi o față), cu prinderea numită lângă cursor; scrie o lungime sau un unghi în timp ce tragi. Move și Copy merg și ele în 3D, cu prinderi.',
    source: 'report #105',
  },
  {
    id: 'studio-sketch-3d',
    q: ['How do I draw lines on a face in 3D like in SketchUp?', 'Can I use the Line and Rectangle tools in the 3D view?', 'How do I draw on a work plane in 3D with the command line?'],
    qRo: ['Cum desenez linii pe o față în 3D ca în SketchUp?', 'Pot folosi Linie și Dreptunghi în vederea 3D?', 'Cum desenez pe un plan de lucru în 3D cu linia de comandă?'],
    keywords: ['sketch', 'draw', 'line', 'rectangle', 'face', 'inference', 'axis', 'workplane', 'plane', 'sketchup', 'split', 'region', 'regiune', 'imparte', 'hole', 'island', 'gaura', 'arc', 'tape', 'measure', 'guide', 'follow', 'ruleta', 'ghidaj', 'schita', 'desenez', 'linie', 'dreptunghi', 'fata', 'plan', 'lucru', 'axa'],
    a: 'Studio → Sketch. Without a work plane, Line (KL), Rectangle (KR) and Circle (KC) draw right on the face under the cursor, SketchUp\'s way (on the storey\'s level in empty space): the cursor infers endpoints, midpoints, edges, the red, green and blue axes and edges\' ways (magenta); → ← ↑ lock an axis, ↓ the edge\'s way, Shift holds what is inferred; type a value at any time (1200, 1200,600, r300) and press Enter. A closed shape gets the push/pull arrow at once (Esc keeps it a sketch). The CAD way: Sketch on face (KF) makes the face the active work plane, lit; Line, Rectangle, Circle and the command line\'s commands then draw on it (2-point arc is always SketchUp\'s, 3-point arc always the command line\'s ARC), Finish sketch (Enter) pushes or pulls the closed shape, Look at plane (KP) turns the view square to it. A line across a face splits it: Push/Pull takes the region you click. Tape measure (KM) leaves guides, Follow Me (FM) sweeps a face along a path, and SketchUp shortcuts switches the one-letter keys on.',
    aRo: 'Studio → Schiță. Fără plan de lucru, Linie (KL), Dreptunghi (KR) și Cerc (KC) desenează direct pe fața de sub cursor, ca în SketchUp (pe cota nivelului în gol): cursorul deduce capete, mijloace, muchii, axele roșie, verde și albastră și direcțiile muchiilor (magenta); → ← ↑ blochează o axă, ↓ direcția muchiei, Shift ține ce e dedus; scrie o valoare oricând (1200, 1200,600, r300) și apasă Enter. O formă închisă primește imediat săgeata de împinge/trage (Esc o lasă schiță). Calea CAD: Schiță pe față (KF) face fața plan de lucru activ, luminată; Linie, Dreptunghi, Cerc și comenzile liniei de comandă desenează pe ea (Arc din 2 puncte e mereu cel din SketchUp, Arc din 3 puncte mereu ARC din linia de comandă), Termină schița (Enter) împinge sau trage forma închisă, Privește planul (KP) întoarce vederea drept spre ea. O linie peste o față o împarte: Împinge/Trage ia regiunea pe care dai clic. Ruleta (KM) lasă ghidaje, Urmează calea (FM) mătură o față de-a lungul unei căi, iar Scurtături SketchUp pornește tastele de o literă.',
    action: { label: 'Sketch on face', labelRo: 'Schiță pe față', run: { kind: 'tool', id: 'studio.sketchOnFace' } },
    source: 'faq',
  },
  {
    id: 'import-mesh',
    q: ['Can I import an OBJ, STL or glTF file?', 'How do I bring a SketchUp or Blender model in?', 'Can I import a COLLADA (.dae) file?'],
    qRo: ['Pot importa un fișier OBJ, STL sau glTF?', 'Cum aduc un model din SketchUp sau Blender?', 'Pot importa un fișier COLLADA (.dae)?'],
    keywords: ['obj', 'stl', 'gltf', 'glb', 'ply', 'dae', 'zae', 'collada', 'mesh', 'import', 'blender', 'sketchup', 'model', 'retea', 'importa', 'fisier'],
    a: 'File → Import mesh (OBJ, STL, glTF, PLY, DAE)… brings it in as references on the active level (export it from SketchUp or Blender as one of those; SketchUp writes COLLADA .dae). An OBJ, STL or PLY does not say its unit or which way is up, so Lapin asks; glTF and COLLADA (.dae, or zipped as .zae) say both. From COLLADA Lapin keeps the colours and transparency, not textures or animations. Select a reference and use Studio → Make Studio solid to edit it with push/pull, fillets and booleans.',
    aRo: 'Fișier → Importă rețea (OBJ, STL, glTF, PLY, DAE)… îl aduce ca referințe pe nivelul activ (din SketchUp sau Blender exportă-l într-unul din formatele acestea; SketchUp scrie COLLADA .dae). Un OBJ, STL sau PLY nu spune unitatea și ce axă e în sus, așa că Lapin întreabă; glTF și COLLADA (.dae sau arhivat ca .zae) le spun pe amândouă. Din COLLADA Lapin păstrează culorile și transparența, nu texturile și animațiile. Selectează o referință și folosește Studio → Fă solid Studio ca s-o editezi cu împinge/trage, racordări și booleene.',
    source: 'faq',
  },
  {
    id: 'import-storeys',
    q: ['Why did my storeys change after importing an IFC?', 'Where did the Ground floor go after the import?', 'Why does a storey of the imported file show the wrong level?', 'Can the imported storeys merge with mine?'],
    qRo: ['De ce s-au schimbat etajele după importul unui IFC?', 'Unde a dispărut Parterul după import?', 'De ce are un etaj importat cota greșită?', 'Se pot contopi etajele importate cu ale mele?'],
    keywords: ['import', 'imported', 'storey', 'storeys', 'level', 'levels', 'merge', 'replace', 'ifc', 'fragments', 'bos', 'elevation', 'wrong', 'gone', 'importat', 'etaj', 'etaje', 'etajele', 'nivel', 'niveluri', 'contopi', 'inlocuiesc', 'cota', 'gresita', 'disparut', 'parter'],
    a: 'An import\'s storeys are the file\'s (IFC, Fragments, BIM Open Schema): they replace your project\'s. Each comes with the file\'s name, GlobalId and level, read in the file\'s unit. A storey of yours at the level of one of the file\'s (within 5 cm) is merged into it, its elements kept where they are and its views and drafting moved to it; one at no level of the file\'s goes when it is empty, its views moving to the nearest; one that holds elements stays, and the import\'s message says which. It is one undo step with the import (Ctrl+Z brings yours back). A link keeps its storeys apart. When the import ends, the 3D view frames the model.',
    aRo: 'Etajele unui import sunt ale fișierului (IFC, Fragments, BIM Open Schema): ele le înlocuiesc pe ale proiectului tău. Fiecare vine cu numele, GlobalId-ul și cota din fișier, citită în unitatea fișierului. Un etaj al tău aflat la cota unui etaj al fișierului (cu cel mult 5 cm abatere) se contopește cu acesta: elementele lui rămân unde sunt, iar vederile și desenele lui trec pe el; unul care nu e la nicio cotă a fișierului dispare când e gol, iar vederile lui trec pe cel mai apropiat; unul care conține elemente rămâne, iar mesajul importului spune care. Totul e un singur pas de anulare, împreună cu importul (Ctrl+Z le aduce înapoi pe ale tale). Un fișier legat își ține etajele separat. La sfârșitul importului, vederea 3D încadrează modelul.',
    source: 'faq',
  },
  {
    id: 'title-block',
    q: ['Can I make my own title block?', 'I want a custom title block, like the official Finnish one', 'How do I put my logo and company in the title block?'],
    qRo: ['Pot să-mi fac propriul cartuș?', 'Cum fac un cartuș personalizat?', 'Cum pun sigla și firma în cartuș?'],
    keywords: ['titleblock', 'title', 'block', 'custom', 'logo', 'stamp', 'border', 'company', 'finnish', 'nimio', 'cartus', 'indicator', 'sigla', 'firma', 'personalizat', 'propriul'],
    a: 'Yes. Manage → Title blocks… lists Lapin\'s (Lapin standard, the Romanian cartuș, ISO 7200), the project\'s and this computer\'s. Duplicate one or start a New one and Edit it in the designer: draw lines, rectangles, fills, texts and your logo, and click fields (project name, client, sheet number, scale, date, revision…) to insert them as live text that fills itself on every sheet. Set it as the project\'s default, or choose it per sheet in its properties. Anything missing goes in Manage → Project information… as a parameter of your own. Export… saves it as a .json for another computer; PDF, Print and DXF (a block with attributes) draw it.',
    aRo: 'Da. Gestionare → Cartușe… arată cartușele lui Lapin (Lapin standard, cartușul românesc, ISO 7200), ale proiectului și ale acestui calculator. Duplică unul sau pornește unul Nou și editează-l în editor: desenezi linii, dreptunghiuri, umpluturi, texte și sigla, iar câmpurile (numele proiectului, beneficiarul, numărul planșei, scara, data, revizia…) le inserezi cu un clic ca text viu, completat singur pe fiecare planșă. Fă-l implicit pentru proiect sau alege-l pe fiecare planșă din proprietățile ei. Ce lipsește adaugi în Gestionare → Datele proiectului… ca parametru propriu. Exportă… îl salvează ca .json pentru alt calculator; PDF, Tipărire și DXF (un bloc cu atribute) îl desenează.',
    action: { label: 'Title blocks…', labelRo: 'Cartușe…', run: { kind: 'dialog', id: 'titleBlocks' } },
    source: 'report #76',
  },
  {
    id: 'balconies',
    q: ['How do I make a balcony?', 'Can I make a Juliet balcony, a loggia or a mezzanine gallery?', 'How do I stack the same balcony on every floor?', 'How do I put a railing on a balcony?'],
    qRo: ['Cum fac un balcon?', 'Pot face un balcon franțuzesc, o logie sau o galerie de mezanin?', 'Cum pun același balcon pe toate etajele?', 'Cum pun balustradă la balcon?'],
    keywords: ['balcony', 'balconies', 'juliet', 'loggia', 'loggias', 'mezzanine', 'gallery', 'cantilever', 'cantilevered', 'stacked', 'balcon', 'balcoane', 'logie', 'logia', 'mezanin', 'galerie', 'consola', 'frantuzesc'],
    a: 'Architecture → Balcony (BY): choose its style in the command line\'s bar — Juliet, cantilevered with glass, stacked on posts, on brackets, hung from tie rods, rounded, curved with a parapet, loggia, corner or mezzanine gallery — and click by a wall\'s face; a Juliet balcony centres on the door you click by, a loggia cuts its recess into the wall with its side walls, ceiling and back wall. Balcony by outline draws any shape (its first edge against the building), Gallery edge a mezzanine\'s edge over a double-height space. Balcony configurator (or the gear in its properties) changes everything — outline, slab, edge and drip, finish and fall, railing or parapet, posts, brackets or rods, the loggia\'s recess — over a plan and a section, and saves it as a project style; Stack on storeys above copies it onto every storey over its own in one step. Its schedule is Architecture → Balcony schedule.',
    aRo: 'Architecture → Balcony (BY): alege stilul în bara liniei de comandă — franțuzesc (Juliet), în consolă cu sticlă, suprapus pe stâlpi, pe console metalice, suspendat în tiranți, cu colțuri rotunjite, cu front curb și parapet, logie, de colț sau galerie de mezanin — și dă clic lângă fața unui perete; balconul franțuzesc se centrează pe ușa lângă care dai clic, logia își taie golul în perete, cu pereții laterali, tavanul și peretele din spate. Balcony by outline desenează orice formă (prima latură lipită de clădire), Gallery edge marginea unui mezanin peste un spațiu dublu. Balcony configurator (sau rotița din proprietăți) schimbă tot — conturul, placa, muchia și lăcrimarul, finisajul și panta, balustrada sau parapetul, stâlpii, consolele sau tiranții, golul logiei — peste un plan și o secțiune, și îl salvează ca stil al proiectului; Stack on storeys above îl copiază pe toate etajele de deasupra într-un singur pas. Tabelul lui este Architecture → Balcony schedule.',
    action: { label: 'Place a balcony', labelRo: 'Pune un balcon', run: { kind: 'tool', id: 'architecture.balcony' } },
    source: 'report #96',
  },
  {
    id: 'joinery-3d-preview',
    q: ['Can I see the window or door in 3D while I configure it?', 'Is there a 3D preview in the Doors and windows configurator?'],
    qRo: ['Pot vedea fereastra sau ușa în 3D cât o configurez?', 'Există o previzualizare 3D în configuratorul de uși și ferestre?'],
    keywords: ['preview', 'previews', 'configurator', 'configure', 'configuring', 'orbit', 'previzualizare', 'configuratorul', 'configurez', 'vista', 'previa', 'apercu', 'anteprima', 'vorschau', 'podglad'],
    a: 'Yes: in Architecture → Doors & windows, under the drawings on the right, a 3D preview shows the type as it is now, before you save it, standing in a piece of wall of the project\'s first wall type with its reveal, sills, lining and materials. Drag to turn it, use the wheel to zoom, right-drag to pan.',
    aRo: 'Da: în Architecture → Doors & windows, sub desenele din dreapta, o previzualizare 3D arată tipul așa cum e acum, înainte să-l salvezi, într-o bucată de perete de primul tip de perete al proiectului, cu glaful, solbancurile, căptușeala și materialele lui. Trage ca să-l rotești, rotița pentru zoom, butonul drept ca să-l muți.',
    action: { label: 'Open Doors & windows', labelRo: 'Deschide Doors & windows', run: { kind: 'tool', id: 'architecture.joineryTypes' } },
    source: 'report #108',
  },
  {
    id: 'wall-thickness',
    q: ['How do I change the thickness of one wall?', 'Can I edit a wall\'s dimensions on its own?', 'How do I change a wall\'s length?'],
    qRo: ['Cum schimb grosimea unui singur perete?', 'Pot modifica dimensiunile unui perete separat?', 'Cum schimb lungimea unui perete?'],
    keywords: ['wall', 'walls', 'perete', 'peretelui', 'thickness', 'thick', 'thicker', 'thinner', 'dimension', 'dimensions', 'individually', 'individual', 'length', 'grosime', 'grosimea', 'gros', 'dimensiuni', 'dimensiunile', 'separat', 'lungime', 'lungimea', 'espesor', 'epaisseur', 'spessore', 'dicke', 'grubosc', 'espessura', 'tykkelse'],
    a: 'Select the wall: in Properties, Length, Height and Base offset are the wall\'s own. Its thickness comes from its type\'s layers, so typing a new Thickness there gives the selected walls the type with the same build-up and that thickness (the core resized, the finishes kept): the project\'s if it has one, else a new type named after theirs, e.g. Partition wall 150mm. The other walls of the old type stay as they are. One undo step.',
    aRo: 'Selectează peretele: în Properties, Length, Height și Base offset sunt ale peretelui. Grosimea vine din straturile tipului său, așa că o Thickness nouă scrisă acolo dă pereților selectați tipul cu aceeași alcătuire și acea grosime (miezul redimensionat, finisajele păstrate): al proiectului, dacă există, altfel un tip nou numit după al lor, de ex. Partition wall 150mm. Ceilalți pereți ai tipului vechi rămân cum sunt. Un singur pas de anulare.',
    source: 'report #107',
  },
  {
    id: 'bay-windows',
    q: ['How do I make a bay window?', 'Can I make bow and box windows?', 'How do I make a window that projects from the wall, with a seat and a roof?'],
    qRo: ['Cum fac un bovindou?', 'Pot face ferestre în arc sau în cutie?', 'Cum fac o fereastră ieșită din perete, cu banchetă și acoperiș?'],
    keywords: ['bay', 'bow', 'box', 'oriel', 'projecting', 'protruding', 'seat', 'corbel', 'corbels', 'bovindou', 'erker', 'iesita', 'iesind', 'consola', 'console', 'bancheta'],
    a: 'Architecture → Bay window (BW) puts a bay in the wall you click. In Architecture → Doors & windows, New bay window, or Projects on any window type, makes it a Bay (sides at an angle), a Bow (panels on an arc) or a Box (square sides). The grid\'s columns are its faces (a bay\'s first and last columns its sides), each pane opening as Panels says; then the projection, the sides\' angle, the seat inside, the sill, the base (walls to the floor, a slab, a slab on corbels), the head (hipped, lean-to or flat roof, a slab) with its flashing, each with its material. Bay style sets them all at once (45° and 30° bays, a canted bay, bows of 5 or 4 panels, boxes, an oriel); Save as bay style… keeps your own. It stays one window in one opening: scheduled with its faces unfolded and a Projecting row, one IfcWindow in IFC.',
    aRo: 'Architecture → Bay window (BW) pune un bovindou în peretele pe care dai clic. În Architecture → Doors & windows, New bay window, sau Projects la orice tip de fereastră, o face Bay (laturi oblice), Bow (panouri pe un arc) sau Box (laturi în unghi drept). Coloanele grilei sunt fețele ei (prima și ultima coloană ale unui bovindou sunt laturile), fiecare ochi deschizându-se cum spune Panels; apoi ieșirea din perete, unghiul laturilor, bancheta din interior, glaful, baza (pereți până la pardoseală, o placă, o placă pe console), capul (acoperiș în patru ape, într-o apă sau plat, o placă) cu șorțul de tablă, fiecare cu materialul lui. Bay style le pune pe toate deodată (bovindouri la 45° și 30°, unul pe pardoseală, arce de 5 sau 4 panouri, cutii, un erker); Save as bay style… le păstrează pe ale tale. Rămâne o fereastră într-un gol: în extras cu fețele desfășurate și rândul Projecting, un IfcWindow în IFC.',
    action: { label: 'Open Doors & windows', labelRo: 'Deschide Doors & windows', run: { kind: 'tool', id: 'architecture.joineryTypes' } },
    source: 'report #60',
  },
  {
    id: 'sunshades',
    q: ['How do I add a sunshade over a window?', 'Can I model louvres, fins or a brise-soleil?', 'How deep must a canopy be to shade the window in summer?', 'How do I add a roller shutter with its box?'],
    qRo: ['Cum pun o copertină parasolar peste o fereastră?', 'Pot modela lamele, aripioare sau brise-soleil?', 'Cât de adâncă trebuie să fie copertina ca să umbrească fereastra vara?', 'Cum pun un rulou exterior cu caseta lui?'],
    keywords: ['roller', 'shutter', 'shutters', 'persiana', 'monoblock', 'rulou', 'rulouri', 'sunshade', 'sunshades', 'shade', 'shading', 'sunlight', 'louvre', 'louvres', 'louver', 'louvers', 'brise', 'soleil', 'fins', 'pergola', 'blind', 'blinds', 'jalousie', 'eggcrate', 'perforated', 'overhang', 'facade', 'parasolar', 'umbrire', 'umbra', 'lamele', 'jaluzele', 'jaluzea', 'marchiza', 'aripioare'],
    a: 'Architecture → Sunshade (SN) puts one on the door or window you click, sized to its opening and following it; Sunshade along a facade takes two points (along a wall, or a facade line). The bar picks the type or a style: canopies (a slab, louvred or glass, on brackets, tie rods or posts), vertical fins, louvres (brise-soleil), an egg-crate, a perforated screen, an awning, a pergola, an external venetian blind (its slats close fully at 90°; a negative distance off the wall sets it into the reveal), a roller shutter (its box monoblock over the window in the wall, the opening growing by the box and the lintel over it; on the facade; or in the reveal; lowered by its type or each one by itself, Up and Down in Properties). Sunshade types edits every parameter of a type with its drawing; Save as style… keeps one for the project. Selected over a window, Full shade at noon, 21 June sets the projection that keeps the whole window in shade when the sun is highest, at the project\'s place. They are drawn in plans (dashed over the cut), elevations, sections and 3D, cast shadows, have their schedule and quantities, and are IfcShadingDevice in IFC.',
    aRo: 'Architecture → Sunshade (SN) pune unul pe ușa sau fereastra pe care dai clic, cât golul ei, și o urmează; Sunshade along a facade ia două puncte (de-a lungul unui perete sau al unei linii de fațadă). Bara alege tipul sau un stil: copertine (placă, cu lamele sau din sticlă, pe console, tiranți sau stâlpi), aripioare verticale, lamele orizontale (brise-soleil), un egg-crate, un ecran perforat, o marchiză, o pergolă, o jaluzea exterioară (lamelele se închid complet la 90°; o distanță negativă de la perete o pune în glaf), un rulou exterior (caseta monobloc deasupra ferestrei în perete, golul crescând cu caseta și buiandrugul deasupra ei; pe fațadă; sau în glaf; coborât după tip sau fiecare în parte, Up și Down în Properties). Sunshade types editează fiecare parametru al unui tip, cu desenul lui; Save as style… îl păstrează în proiect. Selectat peste o fereastră, Full shade at noon, 21 June pune ieșirea care ține toată fereastra în umbră când soarele e cel mai sus, în locul proiectului. Se desenează în plan (punctat peste secțiune), fațade, secțiuni și 3D, aruncă umbră, au extrasul și cantitățile lor și sunt IfcShadingDevice în IFC.',
    action: { label: 'Sunshade types', labelRo: 'Sunshade types', run: { kind: 'tool', id: 'architecture.sunshadeTypes' } },
    source: 'report #56',
  },
  {
    id: 'exhaust-fans',
    q: ['How do I add a bathroom fan or ventilator?', 'Can I place a customizable exhaust fan in the wall or ceiling?', 'Where are the bathroom ventilators?'],
    qRo: ['Cum pun un ventilator de baie?', 'Pot pune un ventilator de evacuare în perete sau în tavan?', 'Unde găsesc ventilatoarele?'],
    keywords: ['fan', 'fans', 'ventilator', 'ventilators', 'exhaust', 'extract', 'bathroom', 'airflow', 'humidity', 'ventilator', 'ventilatoare', 'ventilatorul', 'evacuare', 'baie', 'aerisire'],
    a: 'MEP tab → Fans: Wall fan (VF), Ceiling fan, Inline duct fan, Window fan, Ceiling fan with light and Fan with louvre panel. Click near a wall\'s face (a wall or window fan sits on it, its round sleeve cut through the wall) or in the room (a ceiling fan under its ceiling). Fan types… configures the duct size, the grille\'s shape, size, pattern and finish, the airflow, power, mounting, control (switch, humidity, timer, motion) and the backdraft shutter, with a preview; Lapin\'s built-in types are added with a click. Duct to outlet takes a ceiling or inline fan\'s air out through a wall or the roof. The Fan schedule lists them; the Room extract check compares each bathroom\'s fans with the extract its volume needs. IFC: IfcFan of an IfcFanType with Pset_FanTypeCommon.',
    aRo: 'Fila Instalații → Ventilatoare: Ventilator de perete (VF), Ventilator de tavan, Ventilator de tubulatură, Ventilator de geam, Ventilator de tavan cu lumină și Ventilator cu panou cu lamele. Dă clic lângă fața unui perete (unul de perete sau de geam stă pe ea, iar manșonul lui rotund taie peretele) sau în încăpere (unul de tavan, sub tavan). Tipuri de ventilatoare… configurează diametrul tubului, forma, mărimea, modelul și finisajul grilei, debitul, puterea, montajul, comanda (întrerupător, umiditate, temporizator, mișcare) și clapeta antiretur, cu previzualizare; tipurile incluse în Lapin se adaugă cu un clic. Tub spre gura de evacuare scoate aerul unui ventilator de tavan sau de tubulatură prin perete sau prin acoperiș. Extrasul de ventilatoare le listează; Verificarea evacuării compară ventilatoarele fiecărei băi cu debitul cerut de volumul ei. IFC: IfcFan al unui IfcFanType cu Pset_FanTypeCommon.',
    action: { label: 'Fan types…', labelRo: 'Tipuri de ventilatoare…', run: { kind: 'tool', id: 'mep.fanTypes' } },
    source: 'report #55',
  },
  {
    id: 'gates',
    q: ['How do I add a gate?', 'Can I design a sliding or swing gate for the fence?', 'Basic building gate components customizable to the user'],
    qRo: ['Cum pun o poartă?', 'Pot face o poartă culisantă sau batantă la gard?', 'Unde găsesc porțile?'],
    keywords: ['gate', 'gates', 'sliding', 'swing', 'cantilever', 'pedestrian', 'wicket', 'driveway', 'fence', 'pier', 'piers', 'poarta', 'porti', 'portita', 'culisanta', 'batanta', 'autoportanta', 'gard', 'stalpi'],
    a: 'Site tab → Gates: Swing gate, Double swing gate (GT), Sliding gate, Cantilever sliding gate, Pedestrian gate, Gate with side pedestrian door and Folding gate. Click the gate\'s two ends: with On lines in the bar it goes onto the nearest wall\'s axis or the parcel\'s edge (a gate on a fence wall cuts it); off, between the two points. Gate types… is the configurator, with Lapin\'s built-in styles and the project\'s own: width, height, gap, leaves (frame, bars, slats, solid, mesh, perforated sheet; flat, arched or pointed top, spears), piers (masonry with caps, steel posts), motor, lock and materials, with the engine\'s preview. Plans show the swing, or a sliding gate\'s parking zone as long as its leaf. IFC: IfcDoor GATE of an IfcDoorType.',
    aRo: 'Fila Teren → Porți: Poartă batantă, Poartă batantă dublă (GT), Poartă culisantă, Poartă autoportantă, Portiță, Poartă cu portiță alăturată și Poartă pliantă. Dă clic pe cele două capete ale porții: cu Pe linii pornit în bară se pune pe axul celui mai apropiat perete sau pe latura parcelei (o poartă pe un zid de gard îl taie); oprit, între cele două puncte. Tipuri de porți… e configuratorul, cu stilurile incluse în Lapin și cele ale proiectului: lățime, înălțime, distanța față de teren, canate (ramă, bare, lamele, plin, plasă, tablă perforată; coronament drept, arcuit sau ascuțit, sulițe), stâlpi (zidărie cu căciuli, oțel), motor, broască și materiale, cu previzualizarea motorului. Planurile arată arcul de deschidere sau zona de parcare a unei porți culisante, cât canatul. IFC: IfcDoor GATE al unui IfcDoorType.',
    action: { label: 'Gate types…', labelRo: 'Tipuri de porți…', run: { kind: 'tool', id: 'architecture.gateTypes' } },
    source: 'report #57',
  },
  {
    id: 'jg-structures',
    q: ['How do I export the structure for analysis in JG Structures?', 'Can I send the model to a structural analysis program?', 'How do I get an analytical model for FEA?'],
    qRo: ['Cum export structura pentru calcul în JG Structures?', 'Pot trimite modelul la un program de calcul structural?', 'Cum obțin modelul analitic pentru calcul cu elemente finite?'],
    keywords: ['jg', 'structures', 'analysis', 'analytical', 'fea', 'etabs', 'frame', 'frames', 'shells', 'nodes', 'calcul', 'structural', 'analitic', 'bare', 'noduri', 'elemente', 'finite'],
    a: 'File → Export JG Structures (JSON)… writes the analytical model in JG Structures\' exchange file: columns, beams and steel members as frames on their axes, load-bearing walls and floors as shells on their cores, on shared nodes, with the footings\' supports, the materials (C25/30, S355… by EN, or your own values) and the sections\' properties worked out from their geometry. Choose the storeys, the kinds and the units (the contract\'s cm and kgf, or SI); the report checks the file against the contract and lists what analysis still needs (a material without a class, a column on nothing). A wall counts when it is Structural: the tick in its Properties (or Pset_WallCommon.LoadBearing) on it or its type.',
    aRo: 'Fișier → Exportă JG Structures (JSON)… scrie modelul analitic în fișierul de schimb al lui JG Structures: stâlpii, grinzile și barele de oțel ca bare pe axele lor, pereții portanți și planșeele ca plăci pe miezurile lor, pe noduri comune, cu reazemele fundațiilor, materialele (C25/30, S355… după EN, sau valorile tale) și caracteristicile secțiunilor calculate din geometrie. Alegi etajele, tipurile și unitățile (cm și kgf ale contractului, sau SI); raportul verifică fișierul după contract și arată ce mai lipsește calculului (un material fără clasă, un stâlp care nu stă pe nimic). Un perete intră când este Structural: bifa din Properties (sau Pset_WallCommon.LoadBearing), pe el sau pe tipul lui.',
    action: { label: 'Export JG Structures (JSON)…', labelRo: 'Exportă JG Structures (JSON)…', run: { kind: 'dialog', id: 'exportJg' } },
    source: 'faq',
  },
  {
    id: 'classic-contrast-theme',
    q: ['Is there a classic grey look, like other desktop BIM tools?', 'How do I get a high contrast theme?', 'The interface is hard to read, can I make it sharper?'],
    qRo: ['Există un aspect clasic, gri, ca în alte programe BIM de birou?', 'Cum activez tema cu contrast ridicat?', 'Interfața se citește greu, o pot face mai clară?'],
    keywords: ['classic', 'grey', 'gray', 'theme', 'high contrast', 'contrast', 'accessibility', 'readable', 'clasic', 'gri', 'tema', 'accesibilitate', 'clasico', 'classique', 'klassisch', 'contraste', '经典'],
    a: 'File → Preferences → Theme offers two more looks besides Light and Dark. Classic is a neutral grey desktop look: grey ribbon and dialogs, white panels and white plan and section canvas with black lines, a blue accent, the system font a little smaller, square corners; it suits users coming from other desktop BIM tools. High contrast is white and black with a deep blue accent: all text and borders at 7:1 or more, thick focus outlines, a heavier selection in plans and 3D, a quiet but visible grid. The sun/moon button at the right of the tab row switches between the dark theme and the light one you used last.',
    aRo: 'Fișier → Preferințe → Temă mai oferă două aspecte pe lângă Luminos și Întunecat. Clasic este un aspect de program desktop, gri neutru: panglică și dialoguri gri, panouri și pânză de plan și secțiune albe, cu linii negre, accent albastru, fontul sistemului puțin mai mic, colțuri drepte; se potrivește celor care vin din alte programe BIM de birou. Contrast ridicat este alb și negru cu un accent albastru închis: tot textul și toate chenarele la 7:1 sau mai mult, contururi groase de focus, selecție mai groasă în plan și 3D, grilă discretă dar vizibilă. Butonul soare/lună din dreapta rândului de file comută între tema întunecată și ultima temă luminoasă folosită.',
    source: 'themes',
  },
  {
    id: 'dark-theme',
    q: ['How do I switch to the dark theme?', 'The lines are invisible in the dark theme', 'Can I use a dark interface?'],
    qRo: ['Cum trec la tema întunecată?', 'Liniile nu se văd în tema întunecată', 'Pot folosi o interfață întunecată?'],
    keywords: ['dark', 'theme', 'night', 'graphite', 'invisible', 'contrast', 'tema', 'intunecata', 'intunecat', 'noapte', 'grafit', 'invizibile', 'oscuro', 'sombre', 'scuro', 'dunkel', 'ciemny', 'mork', 'escuro', '深色'],
    a: 'The moon at the right of the tab row turns the interface dark (graphite); the sun turns it back to the light theme you used last (paper, Classic or High contrast). In the dark theme plans, sections and elevations lie on the dark background, their black pens in light ink; sheets stay paper. The configurators\' small plans, sections and elevations and the previews of tags, title blocks and materials are drawn on a light paper card in both themes, so their lines, texts and dimensions always read.',
    aRo: 'Luna din dreapta rândului de file face interfața întunecată (grafit); soarele o aduce la tema luminoasă folosită ultima dată (hârtie, Clasică sau Contrast ridicat). În tema întunecată planurile, secțiunile și fațadele stau pe fundalul întunecat, cu penițele negre în cerneală deschisă; planșele rămân hârtie. Planurile, secțiunile și fațadele mici din configuratoare și previzualizările etichetelor, cartușelor și materialelor se desenează pe un card de hârtie deschis în ambele teme, deci liniile, textele și cotele lor se citesc mereu.',
    source: 'report #110',
  },
  {
    id: 'style-select',
    q: ['Apply a style does not change when I select a style', 'Which style does this door or window have?', 'The style I applied to a window is not shown'],
    qRo: ['Aplică un stil nu se schimbă când aleg un stil', 'Ce stil are această ușă sau fereastră?', 'Stilul aplicat ferestrei nu se vede'],
    keywords: ['style', 'styles', 'apply', 'modified', 'georgian', 'baroque', 'stil', 'stilul', 'aplica', 'aplicat', 'modificat'],
    a: 'In Doors and windows, Style shows the style the type was given (Apply a style… only while it has none). Once you change a field the style set, it reads "<Style> (modified)"; picking the style again applies it again. Bay style does the same for bay, bow and box windows.',
    aRo: 'În Uși și ferestre, Stil arată stilul pe care l-a primit tipul (Aplică un stil… doar cât nu are niciunul). După ce schimbi un câmp pus de stil, scrie „<Stil> (modificat)”; alegerea stilului din nou îl aplică din nou. Stilul de bovindou face la fel pentru bovindouri, ferestre în arc și ferestre-cutie.',
    action: { label: 'Doors and windows…', labelRo: 'Uși și ferestre…', run: { kind: 'tool', id: 'architecture.joineryTypes' } },
    source: 'report #111',
  },
  {
    id: 'arched-casement',
    q: ['Is it possible to create an arched window with no bars in between?', 'How do I make an arched casement that opens?', 'Can the sash follow the arch, with no transom under it?'],
    qRo: ['Pot face o fereastră în arc fără bare la mijloc?', 'Cum fac o fereastră în arc care se deschide cu totul?', 'Poate canatul să urmeze arcul, fără traversă sub el?'],
    keywords: ['arched', 'arch', 'arches', 'semicircular', 'segmental', 'casement', 'springing', 'transom', 'fanlight', 'curved', 'arc', 'arcada', 'boltita', 'semicerc', 'semicirculara', 'traversa', 'cercevea', 'nasterea', 'curba'],
    a: 'Architecture → Doors & windows, the window type, then Shape: Round, Segmental, Elliptical, Pointed, Radiused or Triangular. Untick Transom at the springing and the panes under the head reach into it: the frame, the sash, its glass and the opening symbol follow the arch all round, with no bar across under it, and Panels says how it opens (side-hung, tilt-and-turn, fixed). Style → Arched casement does it at once: a segmental head and one side-hung sash. Mullions and glazing bars stop at the arch. Ticked (the default, as before) the arch is a fixed fanlight over a transom.',
    aRo: 'Architecture → Doors & windows, tipul ferestrei, apoi Shape: arc în plin cintru, de segment, eliptic, frânt, cu colțuri rotunjite sau cap triunghiular. Debifează Transom at the springing (Traversă la nașterea arcului) și ochiurile de sub arc urcă în el: tocul, cerceveaua, sticla și simbolul de deschidere urmează arcul de jur împrejur, fără bară sub el, iar Panels spune cum se deschide (batant, oscilobatant, fix). Style → Arched casement (Cercevea în arc) le pune deodată: arc de segment și un singur canat batant. Montanții și baghetele se opresc în arc. Bifată (implicit, ca până acum), arcul e un ochi fix deasupra unei traverse.',
    action: { label: 'Open Doors & windows', labelRo: 'Deschide Doors & windows', run: { kind: 'tool', id: 'architecture.joineryTypes' } },
    source: 'report #112',
  },
  {
    id: 'winder-stair',
    q: ['Winder step, then step and then winder', 'How do I make a U stair with winders in both corners and straight steps between?', 'Can I set how many winders each corner of the stair has?'],
    qRo: ['Trepte balansate, apoi trepte drepte, apoi iar balansate', 'Cum fac o scară în U cu trepte balansate în ambele colțuri și trepte drepte între ele?', 'Pot alege câte trepte balansate are fiecare colț al scării?'],
    keywords: ['winder', 'winders', 'winding', 'kite', 'corner', 'corners', 'turn', 'u', 'l', 'dogleg', 'between', 'straight', 'steps', 'step', 'balansate', 'balansata', 'colt', 'colturi', 'intoarcere', 'trepte', 'treapta', 'drepte'],
    a: 'Architecture → Stair types, the type, Shape U shape (or L shape), Turn made as winders. For a U: Winders at the first corner, Winders at the second corner and Straight treads between the corners (one or two steps along the short side); with treads between, or a different count at each corner, each corner turns on its own and the well between the flights is as wide as those treads. The library\'s U stair with winders has two in each corner and one tread between. Selected, a winder stair changes the same counts in its properties (Winders, corner 1 and 2, Treads between), its own over the type\'s. The plan draws every riser, the winders and the walking line round both corners; the 3D, the quantities and IFC (an IfcStairFlight for each straight flight, the winders as a WINDER flight) follow.',
    aRo: 'Architecture → Stair types, tipul, Shape U shape (sau L shape), Turn made as winders. La un U: Winders at the first corner, Winders at the second corner și Straight treads between the corners (una sau două trepte pe latura scurtă); cu trepte între ele sau cu alt număr la fiecare colț, fiecare colț se întoarce singur, iar ochiul scării e cât acele trepte. Scara U stair with winders din bibliotecă are două trepte balansate în fiecare colț și o treaptă dreaptă între ele. Selectată, o scară cu trepte balansate își schimbă aceleași numere din proprietăți (Winders, corner 1 and 2, Treads between), ale ei peste ale tipului. Planul desenează fiecare contratreaptă, treptele balansate și linia de pas prin ambele colțuri; 3D-ul, cantitățile și IFC-ul (câte un IfcStairFlight pentru fiecare rampă dreaptă, treptele balansate ca o rampă WINDER) urmează.',
    action: { label: 'Open Stair types', labelRo: 'Deschide Stair types', run: { kind: 'tool', id: 'architecture.stairTypes' } },
    source: 'report #109',
  },
  {
    id: 'measure',
    q: ['Is there a tape tool to quickly check a measure?', 'How do I measure a distance?', 'How do I check the length between two points without drawing?'],
    qRo: ['Există o ruletă pentru a verifica repede o măsură?', 'Cum măsor o distanță?', 'Cum văd lungimea dintre două puncte fără să desenez?'],
    keywords: ['measure', 'measuring', 'measurement', 'tape', 'ruler', 'distance', 'length', 'check', 'quickly', 'masoara', 'masor', 'masurare', 'masuratoare', 'ruleta', 'distanta', 'lungimea', 'verifica',
      // Spanish, Portuguese, French, Italian, German, Polish, Danish, Chinese
      'medir', 'medicion', 'medida', 'medidas', 'distancia', 'cinta', 'regla', 'medicao', 'trena', 'regua', 'mesurer', 'mesure', 'distance', 'metre', 'regle', 'misura', 'misurare', 'distanza', 'metro', 'righello',
      'messen', 'messung', 'massband', 'abstand', 'entfernung', 'miarka', 'miary', 'miara', 'miare', 'mierzyc', 'zmierzyc', 'pomiar', 'odleglosc', 'maleband', 'malebaand', 'maling', 'afstand', 'maal', '测量', '量', '尺寸', '卷尺', '距离'],
    a: 'Measure (ME, the second quick tool, or MEASURE or DIST on the command line) measures without drawing anything. Click points in a plan, a section, an elevation or the 3D view (snapping to the model\'s corners, edges and faces; in 3D the cursor shows what it is on), then press Enter: the notice gives each leg and the total length (for one leg its Δx, Δy and angle, in 3D its Δz too: the true length in space), and from three points on, the area they enclose. A dimension (DI) is a measurement that stays in the drawing; Studio → Tape measure (KM) measures an edge or a point in 3D and leaves guides.',
    aRo: 'Measure (ME, a doua unealtă rapidă, sau MEASURE ori DIST în linia de comandă) măsoară fără să deseneze nimic. Dă clic pe puncte într-un plan, o secțiune, o fațadă sau în vederea 3D (se prinde de colțurile, muchiile și fețele modelului; în 3D cursorul arată pe ce stă) și apasă Enter: mesajul dă fiecare segment și lungimea totală (la un segment Δx, Δy și unghiul, în 3D și Δz: lungimea adevărată în spațiu), iar de la trei puncte în sus și aria cuprinsă. O cotă (DI) e o măsurătoare care rămâne în desen; Studio → Tape measure (KM) măsoară o muchie sau un punct în 3D și lasă ghidaje.',
    action: { label: 'Measure', labelRo: 'Măsoară', run: { kind: 'tool', id: 'measure' } },
    source: 'report #119',
  },
  {
    id: 'explode',
    q: ['How do I explode a polyline into lines?', 'Can I split a rectangle back into four lines?', 'JOIN made a polyline, how do I undo it?'],
    qRo: ['Cum desfac o polilinie în linii?', 'Pot împărți un dreptunghi la loc în patru linii?', 'JOIN a făcut o polilinie, cum o desfac?'],
    keywords: ['explode', 'exploding', 'polyline', 'polylines', 'split', 'break', 'rectangle', 'lines', 'join', 'desfac', 'desface', 'explodeaza', 'polilinie', 'poliliniile', 'imparte', 'dreptunghi', 'linii',
      // Spanish, Portuguese, French, Italian, German, Polish, Danish, Chinese
      'descomponer', 'polilinea', 'polilineas', 'rectangulo', 'lineas', 'unir', 'decompor', 'polilinha', 'retangulo', 'linhas', 'decomposer', 'polyligne', 'polylignes', 'rectangle', 'lignes', 'esplodere', 'esplodi', 'polilinee', 'rettangolo', 'linee', 'unisci',
      'auflosen', 'zerlegen', 'polylinie', 'linien', 'rechteck', 'rozbic', 'rozbij', 'polilinia', 'polilinie', 'prostokat', 'linie', 'eksploder', 'eksplodere', 'polylinje', 'polylinjer', 'rektangel', 'linjer', '分解', '多段线', '矩形'],
    a: 'Draft → Edit → Explode (or X, or EXPLODE on the command line), then select what to split: a polyline or a rectangle becomes its lines, one each side, on the same layer with the same pen, colour and group, in one undo step. It is the way back from JOIN. Circles and arcs, hatches and dimension strings are left as they are. In 3D it works on the lines drawn on a work plane the same way.',
    aRo: 'Draft → Edit → Explode (sau X, ori EXPLODE în linia de comandă), apoi selectează ce desfaci: o polilinie sau un dreptunghi devine liniile lui, câte una pe latură, pe același strat, cu aceeași peniță, culoare și grup, într-un singur pas de undo. E drumul înapoi de la JOIN. Cercurile și arcele, hașurile și șirurile de cote rămân cum sunt. În 3D merge la fel pe liniile desenate pe un plan de lucru.',
    action: { label: 'Explode', labelRo: 'Explodează', run: { kind: 'tool', id: 'cad.explode' } },
    source: 'report #121',
  },
  {
    id: 'joinery-data',
    q: ['Where do I put the U-value, g-value, safety glass, fire rating and fittings of a window?', 'Can I write the fire rating as free text, like EI 30 or laminated inside, tempered both sides?', 'How do I add my own data to a door, like sauna window or frosted glass?'],
    qRo: ['Unde pun valoarea U, valoarea g, sticla de siguranță, rezistența la foc și feroneria unei ferestre?', 'Pot scrie rezistența la foc ca text liber, de exemplu EI 30?', 'Cum adaug datele mele la o ușă, de exemplu fereastră de saună sau sticlă mată?'],
    keywords: ['uvalue', 'gvalue', 'value', 'safety', 'glass', 'fire', 'rating', 'fittings', 'hardware', 'data', 'free', 'text', 'parameters', 'window', 'door', 'laminated', 'tempered', 'thermal', 'transmittance', 'valoare', 'sticla', 'siguranta', 'foc', 'rezistenta', 'feronerie', 'date', 'liber', 'fereastra', 'usa', 'parametri', 'datos', 'ventana', 'puerta', 'vidrio', 'fuego', 'donnees', 'fenetre', 'porte', 'verre', 'feu', 'daten', 'fenster', 'tur', 'glas', 'feuerwiderstand', 'dati', 'finestra', 'porta', 'vetro', 'fuoco', 'dane', 'okno', 'drzwi', 'szklo', 'ogniowa', 'vindue', 'dor', '窗', '门', '防火', '玻璃'],
    a: 'In Architecture → Doors & windows, choose the type and press Data… (or select a door or window and press Data… in Properties for just those): U-value, g-value, safety glass, fire rating and fittings, each free text (EI 30, laminated inside / tempered both sides, Roto NX), and More data for any of your own (Sauna window, Frosted glass). A door or window\'s own value wins over its type\'s; empty falls back to the type\'s. They are the type\'s parameters, so the door and window schedules show each as a row, and tags read them ({U-value}, {Fire rating}, {Safety glass}…). In IFC the fire rating is Pset_WindowCommon / Pset_DoorCommon\'s FireRating, a U-value that reads as a number (0.9, or "0,9 W/m²K") is ThermalTransmittance there (with GlazingAreaFraction for a window), and the rest is in Lapin_Joinery.',
    aRo: 'În Architecture → Doors & windows alege tipul și apasă Data… (sau selectează o ușă ori o fereastră și apasă Data… în Properties, doar pentru ele): valoarea U, valoarea g, sticla de siguranță, rezistența la foc și feroneria, fiecare text liber (EI 30, laminată pe interior / securizată pe ambele fețe, Roto NX), iar More data pentru oricâte ale tale (Sauna window, Frosted glass). Valoarea proprie a unei uși sau ferestre are prioritate față de cea a tipului; goală, revine la a tipului. Sunt parametrii tipului, deci extrasele de uși și ferestre arată fiecare pe un rând, iar etichetele le citesc ({U-value}, {Fire rating}, {Safety glass}…). În IFC rezistența la foc e FireRating din Pset_WindowCommon / Pset_DoorCommon, o valoare U care se citește ca număr (0.9 sau „0,9 W/m²K”) devine acolo ThermalTransmittance (și GlazingAreaFraction la ferestre), iar restul e în Lapin_Joinery.',
    action: { label: 'Open Doors & windows', labelRo: 'Deschide Doors & windows', run: { kind: 'dialog', id: 'joinery' } },
    source: 'report #76',
  },
  {
    id: 'joinery-position',
    q: ['How do I set the position of the window in the wall, for example 50 mm from the exterior finish?', 'Where is the window\'s distance from the exterior wall finish?', 'How do I push the frame back into the wall?'],
    qRo: ['Cum setez poziția ferestrei în perete, de exemplu la 50 mm de finisajul exterior?', 'Unde setez retragerea ferestrei față de fața exterioară a peretelui?', 'Cum retrag tocul în perete?'],
    keywords: ['position', 'window', 'door', 'frame', 'wall', 'exterior', 'finish', 'core', 'centre', 'center', 'set', 'back', 'reveal', 'depth', 'recess', 'distance', 'pozitia', 'fereastra', 'toc', 'tocul', 'perete', 'peretele', 'finisaj', 'miez', 'retragere', 'adancime', 'distanta', 'posicion', 'ventana', 'marco', 'muro', 'fenetre', 'cadre', 'mur', 'lage', 'fenster', 'rahmen', 'wand', 'posizione', 'finestra', 'telaio', 'polozenie', 'okno', 'rama', 'sciana', 'placering', 'vindue', 'karm', 'vaeg', '位置', '窗', '墙'],
    a: 'In Architecture → Doors & windows, under the frame sizes, Position in the wall: From the exterior finish, From the core or From the wall\'s centre, and Set back, the distance of the frame\'s outer face behind that reference (from the centre, of the frame\'s centre), e.g. From the exterior finish and 50 mm. The frame, the reveals, the sills and the opening symbols move with it, in plans, sections, 3D and IFC. A window selected has Frame in the wall in Properties to set its own, or As the type to give it up; Centred in the wall is how types were made before.',
    aRo: 'În Architecture → Doors & windows, sub dimensiunile tocului, Position in the wall: From the exterior finish, From the core sau From the wall\'s centre, și Set back, distanța fețe exterioare a tocului în spatele acelei referințe (de la centru, a centrului tocului), de exemplu From the exterior finish și 50 mm. Tocul, șpaleții, solbancurile și simbolurile de deschidere se mută odată cu el, în planuri, secțiuni, 3D și IFC. O fereastră selectată are în Properties Frame in the wall ca să-și stabilească poziția proprie, sau As the type ca s-o lase pe a tipului; Centred in the wall e cum erau făcute tipurile înainte.',
    action: { label: 'Open Doors & windows', labelRo: 'Deschide Doors & windows', run: { kind: 'dialog', id: 'joinery' } },
    source: 'report #76',
  },
  {
    id: 'sill-slope',
    q: ['Why does my sloped exterior sill not cut the wall?', 'The normal metal 15 degree exterior sill does not work', 'How do I give the exterior window sill a slope?'],
    qRo: ['De ce solbancul exterior înclinat nu taie peretele?', 'Solbancul exterior metalic înclinat la 15 grade nu merge', 'Cum dau o pantă solbancului exterior?'],
    keywords: ['sill', 'sloped', 'slope', 'slant', 'metal', 'exterior', 'outside', 'cut', 'wall', 'degree', 'degrees', 'drip', 'window', 'panta', 'inclinat', 'solbanc', 'tabla', 'metalic', 'taie', 'peretele', 'grade', 'fereastra', 'alfeizar', 'vierteaguas', 'pendiente', 'appui', 'pente', 'fensterbank', 'neigung', 'davanzale', 'pendenza', 'parapet', 'spadek', 'parapetowka', 'vindueskarm', 'haeldning', '窗台', '坡度'],
    a: 'In Architecture → Doors & windows, Exterior sill has a Slope in degrees (5° to start; 15° for a metal flashing): the sill falls away from the frame and now takes the wedge over it out of the wall too, so the render, the core and the plaster are cut to its sloping top, not left standing over it, in 3D, in sections and elevations, and in the quantities. A project made before is cut so from its next change; nothing else needs doing.',
    aRo: 'În Architecture → Doors & windows, Exterior sill are o Slope în grade (5° la început; 15° pentru o tablă metalică): solbancul coboară dinspre toc și acum scoate din perete și pana de deasupra lui, deci tencuiala, miezul și glaful sunt tăiate după fața lui înclinată, nu rămân peste ea, în 3D, în secțiuni și fațade și în cantități. Un proiect făcut înainte se taie așa la prima lui schimbare; nu trebuie făcut nimic altceva.',
    action: { label: 'Open Doors & windows', labelRo: 'Deschide Doors & windows', run: { kind: 'dialog', id: 'joinery' } },
    source: 'report #76',
  },
  {
    id: 'kitchen-layouts',
    q: ['Can I make more kitchen types: galley, L-shaped, U-shaped, island and peninsula?', 'How do I draw an L-shaped or a U-shaped kitchen?', 'Is there a kitchen with an island?'],
    qRo: ['Pot face mai multe tipuri de bucătării: paralelă, în L, în U, cu insulă și cu peninsulă?', 'Cum desenez o bucătărie în L sau în U?', 'Există bucătărie cu insulă?'],
    keywords: ['kitchen', 'kitchens', 'galley', 'shaped', 'island', 'peninsula', 'layout', 'layouts', 'one', 'wall', 'sink', 'hob', 'fridge', 'tall', 'unit', 'corner', 'bucatarie', 'bucatarii', 'insula', 'paralela', 'dispunere', 'chiuveta', 'plita', 'frigider', 'colt', 'cocina', 'cocinas', 'isla', 'cuisine', 'cuisines', 'ilot', 'kuche', 'kuchen', 'kochinsel', 'halbinsel', 'cucina', 'cucine', 'isola', 'penisola', 'kuchnia', 'kuchnie', 'wyspa', 'polwysep', 'kokken', 'kokkener', 'halvo', '厨房', '岛台', '半岛'],
    a: 'Yes. In Furniture → Furniture types, New type, Kitchen, and pick a Layout: One wall (the straight run), Galley (two parallel runs), L-shaped, U-shaped, Island (a run and a separate island) or Peninsula (an L with a run reaching out from its leg). The layout starts the sizes (the leg lengths, the aisle between runs, the island\'s length and depth, the peninsula and its worktop overhang for stools), and each stays editable beside the preview; Sink on and Hob on put them on the main run or on the other part (the leg, the opposite run, the island, the peninsula), with the Tall unit (fridge) at a free end. Furniture → Kitchen draws it along a wall: its back on the wall\'s face, as long as the line, an L or a U tucked into the corner it is drawn near; Flip gives an L or a peninsula its corner on the other side. The schedule names the layout; in IFC it is a furniture type of its own.',
    aRo: 'Da. În Furniture → Furniture types, New type, Kitchen, alege o Layout: One wall (rândul drept), Galley (două rânduri paralele), L-shaped, U-shaped, Island (un rând și o insulă separată) sau Peninsula (un L cu un rând care iese din braț). Dispunerea pornește mărimile (lungimile brațelor, culoarul dintre rânduri, lungimea și adâncimea insulei, peninsula și consola blatului pentru scaune înalte), fiecare rămâne editabilă lângă previzualizare; Sink on și Hob on le pun pe rândul principal sau pe cealaltă parte (braț, rândul opus, insulă, peninsulă), iar coloana (frigiderul) stă la un capăt liber. Furniture → Kitchen o desenează de-a lungul unui perete: spatele pe fața peretelui, cât linia, un L sau un U strecurat în colțul lângă care e tras; Flip dă unui L sau unei peninsule colțul pe cealaltă parte. Extrasul numește dispunerea; în IFC e un tip de mobilier aparte.',
    action: { label: 'Open Furniture types', labelRo: 'Deschide Furniture types', run: { kind: 'dialog', id: 'furnitureTypes' } },
    source: 'report #124',
  },
  {
    id: 'dimension-grid-line',
    q: ['Why does a dimension line rotate when I move the end of a grid line?', 'How do I keep a dimension attached to a grid line when I change its length?', 'The dimension should snap to the grid line, not to one point on it'],
    qRo: ['De ce se rotește o cotă când mut capătul unei axe din grilă?', 'Cum țin o cotă atașată de o axă când îi schimb lungimea?', 'Cota trebuie să rămână pe axă, nu pe un punct al ei'],
    keywords: ['dimension', 'dimensions', 'grid', 'axis', 'axes', 'rotates', 'rotate', 'rotated', 'end', 'drag', 'attached', 'attach', 'snap', 'heads', 'cota', 'cote', 'axa', 'axe', 'grila', 'roteste', 'rotesc', 'capat', 'trag', 'atasata', 'capete'],
    a: "A dimension on a grid axis or on a wall's centre line holds on the line, not on a point of it. Drag the axis's end along itself to fit its head, or make a wall longer or shorter: the dimension keeps measuring where you put it and does not turn. Move the axis across and the dimension goes with it, at the same place along. Dimensions made before this keep working as they were; click the point again to attach it anew.",
    aRo: 'O cotă pusă pe o axă din grilă sau pe axa unui perete se ține de linie, nu de un punct al ei. Trage capătul axei de-a lungul ei ca să încapă bula, sau lungește ori scurtează un perete: cota măsoară mai departe unde ai pus-o și nu se rotește. Mută axa de-a curmezișul și cota merge cu ea, în același loc de-a lungul. Cotele făcute înainte merg ca până acum; apasă din nou pe punct ca să le atașezi din nou.',
    source: 'report #126',
  },
  {
    id: 'tag-rotate',
    q: ['Can I rotate a tag?', 'How do I align a tag to the element?', 'How do I turn the tag text to run along a wall?'],
    qRo: ['Pot roti o etichetă?', 'Cum aliniez eticheta la element?', 'Cum întorc textul etichetei să meargă de-a lungul peretelui?'],
    keywords: ['tag', 'tags', 'rotate', 'rotation', 'turn', 'angle', 'align', 'aligned', 'vertical', 'along', 'wall', 'upside', 'etichete', 'eticheta', 'rotesc', 'rotire', 'unghi', 'aliniez', 'aliniere', 'vertical', 'perete', 'invers'],
    a: "Select the tag. Its Rotation in Properties turns the text and the shoulder or box, in degrees from level, and Align to element makes it follow the direction of the element it tags (a wall, a beam, the longest edge of anything else), turning with it. A tag is always drawn upright: it is never upside down. The turning grip over the text turns it in steps of 15° (45° and 90° among them; hold Shift for any angle), and Ctrl/⌘-click puts it upright again. The leader still reaches the element, and sheets, the PDF and the DXF print the tag as you see it.",
    aRo: 'Selectează eticheta. Rotirea din Proprietăți întoarce textul și umărul sau chenarul, în grade față de orizontală, iar Aliniază la element o face să urmeze direcția elementului etichetat (un perete, o grindă, cea mai lungă muchie a altceva), întorcându-se odată cu el. O etichetă e mereu desenată în sens de citit: niciodată cu susul în jos. Mânerul de rotire de deasupra textului o întoarce din 15° în 15° (și 45°, 90°; ține Shift pentru orice unghi), iar Ctrl/⌘-clic o pune la loc. Linia de indicație ajunge tot la element, iar planșele, PDF-ul și DXF-ul tipăresc eticheta ca o vezi.',
    source: 'report #129',
  },
  {
    id: 'tag-highlight',
    q: ['How do I see which element a tag tags?', 'Does the tagged element highlight when I place a tag?', 'When placing a tag, the tagged element should be highlighted'],
    qRo: ['Cum văd ce element etichetează o etichetă?', 'Se evidențiază elementul etichetat când pun o etichetă?', 'Când pun o etichetă, elementul etichetat trebuie evidențiat'],
    keywords: ['tag', 'tags', 'tagged', 'highlight', 'highlighted', 'element', 'hover', 'which', 'place', 'placing', 'etichetat', 'eticheta', 'etichete', 'evidentiaza', 'evidentiat', 'evidentiere', 'care', 'pun'],
    a: "While the Tag tool waits for an element, the one under the cursor is highlighted in the accent colour: click it and the tag is made. A placed tag does the same the other way: hover it, or select it, and the element it tags is highlighted in plans, sections and elevations.",
    aRo: 'Cât timp unealta Etichetă așteaptă un element, cel de sub cursor e evidențiat cu culoarea de accent: dă clic pe el și eticheta se face. O etichetă pusă face la fel invers: ține cursorul pe ea sau selecteaz-o și elementul pe care îl etichetează e evidențiat în planuri, secțiuni și fațade.',
    source: 'report #130',
  },
  {
    id: 'curtain-wall-boundary',
    q: ['How do I make a curtain wall with a sloped top or a gable?', 'Edit curtain wall profile, like Revit', 'Can I change the outline of a curtain wall in elevation?'],
    qRo: ['Cum fac un perete cortină cu vârful înclinat sau cu fronton?', 'Editez profilul peretelui cortină, ca în Revit', 'Pot schimba conturul unui perete cortină în elevație?'],
    keywords: ['curtain', 'wall', 'profile', 'boundary', 'outline', 'edit', 'gable', 'sloped', 'slope', 'stepped', 'steps', 'revit', 'top', 'cortina', 'perete', 'contur', 'frontispiciu', 'fronton', 'panta', 'trepte', 'vedere'],
    a: "Select the curtain wall and press Profile… in its properties: its boundary is drawn in elevation, with a gable, a slope or steps to start from, points to drag, add or take out, and a table in millimetres. Applied, its grid gains a line where the boundary bends, the transoms stop under it, the panels fill up to it and a member follows it; the type's settings stay, and Profile… opens it again to change it, without rebuilding (Flat top gives the rectangle back). It shows in 3D, elevations, sections, schedules and IFC.",
    aRo: 'Selectează peretele cortină și apasă Profil… în proprietățile lui: conturul lui se desenează în elevație, cu fronton, pantă sau trepte ca model, puncte de tras, adăugat sau scos și un tabel în milimetri. Aplicat, grila primește o linie unde se frânge conturul, traversele se opresc sub el, panourile umplu până la el și un element îi urmează linia; setările tipului rămân, iar Profil… îl deschide din nou ca să-l schimbi, fără reconstruire (Vârf drept dă dreptunghiul înapoi). Se vede în 3D, fațade, secțiuni, extrase și IFC.',
    source: 'report #127',
  },
  {
    id: 'curtain-member-profiles',
    q: ['How do I use a custom aluminium profile for some mullions and transoms?', 'Can I draw my own mullion section and rotate or offset it?', 'How do I assign a profile to selected mullions only?'],
    qRo: ['Cum folosesc un profil de aluminiu propriu la unii montanți și traverse?', 'Pot desena propria secțiune de montant și o pot roti sau decala?', 'Cum dau un profil doar montanților selectați?'],
    keywords: ['custom', 'aluminium', 'profile', 'profiles', 'draw', 'section', 'mullion', 'mullions', 'transom', 'transoms', 'orientation', 'alignment', 'offset', 'rotate', 'selected', 'own', 'montant', 'montanti', 'traversa', 'traverse', 'profil', 'propriu', 'deseneaza', 'orientare', 'aliniere', 'decalaj'],
    a: "Manage → Profile libraries → Draw a profile… is a section editor: drag the points of the outside and of its chambers or type them in millimetres, or start from a box, T, angle or channel; Edit its outline… does the same to a profile you have. Make it, keep it, then select the curtain wall and press Members…: click the mullions and transoms to change (Shift adds, or take all of one kind), choose the profile and its turn, mirror, alignment and offset, and Apply. The rest keep their type's; a type has the same place fields for all its curtain walls. Update from the library changes every member made of the profile.",
    aRo: 'Gestionare → Biblioteci de profile → Desenează un profil… e un editor de secțiuni: trage punctele conturului și ale camerelor lui sau scrie-le în milimetri, ori pornește de la o cutie, un T, un corniere sau un U; Editează conturul… face la fel cu un profil pe care îl ai. Fă-l, păstrează-l, apoi selectează peretele cortină și apasă Bare…: dă clic pe montanții și traversele de schimbat (Shift adaugă, sau ia-le pe toate de un fel), alege profilul și rotirea, oglindirea, alinierea și decalajul lui și Aplică. Restul rămân ale tipului; un tip are aceleași câmpuri de poziție pentru toți pereții cortină ai lui. Actualizează din bibliotecă schimbă fiecare element făcut din profil.',
    action: { label: 'Open Profile libraries', labelRo: 'Deschide Biblioteci de profile', run: { kind: 'tool', id: 'manage.profileLibraries' } },
    source: 'report #128',
  },
  {
    id: 'terrain-flat-contours',
    q: ['How do I make a terrain from flat contour lines in a DWG or DXF?', 'My CAD contours have no heights (z = 0): how do I get a terrain?'],
    qRo: ['Cum fac un teren din curbe de nivel plate dintr-un DWG sau DXF?', 'Curbele de nivel din CAD nu au cote (z = 0): cum obțin un teren?'],
    keywords: ['contour', 'contours', 'flat', 'dwg', 'dxf', 'terrain', 'interval', 'isolines', 'curbe', 'nivel', 'teren', 'echidistanta', 'plate'],
    a: 'Import the DXF, draw a straight line across the contours starting at the one whose level you know, select the contours with that line (and a closed boundary if you want one), then Site → Import terrain → Terrain from contour lines. In Convert to… → Terrain type Start (the first contour\'s level) and the Interval (negative when the ground falls along the line); the heights can also come from numbers in the layers\' names. Simplify contours within makes the terrain lighter. With Keep the drafting ticked, converting again rebuilds the same terrain.',
    aRo: 'Importă DXF-ul, trasează o linie dreaptă peste curbe pornind de la cea a cărei cotă o știi, selectează curbele împreună cu linia (și un contur închis ca limită, dacă vrei), apoi Site → Import terrain → Teren din curbe de nivel. În Convertește în… → Teren scrie Start (cota primei curbe) și Echidistanța (negativă când terenul coboară de-a lungul liniei); cotele pot veni și din numerele din numele straturilor. Simplifică curbele de nivel face terenul mai ușor. Cu Păstrează desenul bifat, convertirea din nou refă același teren.',
    action: { label: 'Open Site', labelRo: 'Deschide Site', run: { kind: 'tab', id: 'site' } },
    source: 'GitHub #208',
  },
  {
    id: 'dxf-survey-points',
    q: ['Importing terrain points from a DXF: Unknown command civil.dxfPointLayers', 'Which coordinate systems does Lapin know? EPSG:2154 Lambert-93', 'How do I import survey points from QGIS?'],
    qRo: ['Import puncte de teren din DXF: Unknown command civil.dxfPointLayers', 'Ce sisteme de coordonate cunoaște Lapin? EPSG:2154 Lambert-93', 'Cum import puncte de teren din QGIS?'],
    keywords: ['dxf', 'qgis', 'terrain', 'survey', 'points', 'lambert', '2154', 'epsg', 'crs', 'coordinate', 'coordinates', 'projection', 'stereo', 'utm', '2100', 'greek', 'etrs89', '25830', '25829', '25831', 'spain', 'rdn2008', '7791', '7792', 'italy', 'asc', 'proj', 'custom', 'unknown', 'command', 'teren', 'puncte', 'topografice', 'coordonate', 'proiectie', 'sistem'],
    a: 'Site → Points from DXF reads the POINTs with a height (and blocks, heights written beside points, contour lines), asks which layers to take, and makes a terrain tied to the map. Lapin knows Stereo 70 (EPSG:3844), Lambert-93 (EPSG:2154), the Greek Grid (EPSG:2100), ETRS89 / UTM for Spain (EPSG:25829, 25830, 25831; zones 28–38 by their code), RDN2008 / UTM for Italy (EPSG:7791, 7792), WGS 84 UTM, Web Mercator and WGS 84, and any other system you define in Manage → Location by its PROJ string or its parameters (Coordinate system → Custom); a DXF names no system, so before it comes in Lapin says what it will read it in (the project\'s own system first) and asks you to confirm or choose, and it asks again when the coordinates would land more than 50 km from the project. When they are in a system Lapin does not know, the points keep the file\'s own numbers and Lapin says so: name the system in Manage → Location, or convert the drawing first. „Unknown command” means an older build: update Lapin.',
    aRo: 'Site → Points from DXF citește POINT-urile cu cotă (și blocurile, cotele scrise lângă puncte, curbele de nivel), întreabă ce straturi să ia și face un teren legat de hartă. Lapin cunoaște Stereo 70 (EPSG:3844), Lambert-93 (EPSG:2154), Greek Grid (EPSG:2100), ETRS89 / UTM pentru Spania (EPSG:25829, 25830, 25831; zonele 28–38 după cod), RDN2008 / UTM pentru Italia (EPSG:7791, 7792), UTM pe WGS 84, Web Mercator și WGS 84, plus orice alt sistem definit în Manage → Location prin șirul PROJ sau prin parametri (Coordinate system → Custom); un DXF nu numește niciun sistem, așa că înainte de import Lapin spune în ce sistem îl va citi (întâi sistemul proiectului) și îți cere să confirmi sau să alegi, și întreabă iar când coordonatele ar ajunge la peste 50 km de proiect. Când sunt într-un sistem pe care Lapin nu-l cunoaște, punctele păstrează numerele fișierului și Lapin spune asta: numește sistemul în Manage → Location sau convertește mai întâi desenul. „Unknown command” înseamnă o versiune mai veche: actualizează Lapin.',
    action: { label: 'Open Site', labelRo: 'Deschide Site', run: { kind: 'tab', id: 'site' } },
    source: 'report #118',
  },
  {
    id: 'footings-in-plan',
    q: ['Pad footing elements added show only in 3D, not in the plan', 'Why do I not see my footings in the floor plan?', 'Where are the foundations drawn in 2D?'],
    qRo: ['Fundațiile izolate apar doar în 3D, nu și în plan', 'De ce nu văd fundațiile în planul etajului?', 'Unde se desenează fundațiile în 2D?'],
    keywords: ['footing', 'footings', 'pad', 'foundation', 'foundations', 'plan', '2d', 'dashed', 'hidden', 'fundatie', 'fundatii', 'izolata', 'izolate', 'talpa', 'cuzinet', 'cuzineti'],
    a: 'A footing lies under the floor, so a plan draws it dashed (as the plan of a building shows what is under it) in the plan of the level it stands on: the Foundations level\'s, or the ground floor\'s. To see it cut and seen, draw a foundation plan: in the project browser, the + beside Floor plans makes one (cut 0.50 m under its level, seeing 2.50 m down); footings and strip stems show in it as in a foundations drawing. A floor or a wall drawn in a foundation plan goes on the level under it, at its own elevation.',
    aRo: 'O fundație stă sub planșeu, deci planul o desenează întrerupt (cum arată planul unei clădiri ce e dedesubt) în planul nivelului pe care stă: al nivelului Foundations sau al parterului. Ca s-o vezi tăiată și văzută, desenează un plan de fundații: în browserul proiectului, + de lângă Floor plans face unul (tăiat la 0,50 m sub nivel, privind 2,50 m în jos); fundațiile izolate și soclurile continue apar în el ca într-un plan de fundații. O placă sau un perete desenat într-un plan de fundații stă pe nivelul de dedesubt, la cota lui.',
    action: { label: 'Open Structure', labelRo: 'Deschide Structure', run: { kind: 'tab', id: 'structure' } },
    source: 'report #115',
  },
  {
    id: 'strip-footing-alone',
    q: ['Strip footing with wall: only model the concrete element, not the wall', 'How do I draw a strip footing without a wall on it?', 'Can I choose the wall before drawing the strip footing?'],
    qRo: ['Fundație continuă cu perete: vreau doar betonul, fără perete', 'Cum desenez o fundație continuă fără perete deasupra?', 'Pot alege peretele înainte să desenez fundația continuă?'],
    keywords: ['strip', 'footing', 'footings', 'wall', 'stem', 'concrete', 'alone', 'only', 'foundation', 'continuous', 'fundatie', 'continua', 'perete', 'beton', 'soclu', 'doar', 'banda', 'sf'],
    a: 'Structure → Strip footing (SF), and its option in the command line\'s bar: Footing alone (the default: the concrete footing, 600 × 400, as a profile type) or With wall (the stem of a strip type on it, with its layers); next to it, the type with a wall to use. The choice is kept. Curved strip footing has the same option. A footing already drawn changes with its type in Structure types.',
    aRo: 'Structure → Strip footing (SF) și opțiunea lui din bara liniei de comandă: Footing alone (implicit: talpa de beton, 600 × 400, ca tip cu profil) sau With wall (soclul unui tip de fundație continuă deasupra, cu straturile lui); alături, tipul cu perete de folosit. Alegerea se ține minte. Curved strip footing are aceeași opțiune. O fundație deja desenată se schimbă cu tipul ei în Structure types.',
    action: { label: 'Open Structure types', labelRo: 'Deschide Structure types', run: { kind: 'tool', id: 'structure.types' } },
    source: 'report #116',
  },
  {
    id: 'element-elevation',
    q: ['Drawing an element not following elevation: my floor shows at 0.00 not -1.50', 'How do I change the elevation of an element?', 'Where do I set the offset from the level?'],
    qRo: ['Elementul desenat nu urmează cota: placa apare la 0,00, nu la -1,50', 'Cum schimb cota unui element?', 'Unde setez decalajul față de nivel?'],
    keywords: ['elevation', 'elevations', 'level', 'levels', 'offset', 'height', 'absolute', 'coordinates', 'z', 'bonsai', 'foundation', 'cota', 'cote', 'nivel', 'decalaj', 'inaltime', 'coordonate'],
    a: 'Select the element: Properties → Placement shows its Storey, its Offset from level and its Elevation (the base of a wall or column, the top of a floor or beam, the bottom of a footing, above ±0.00). Type either: the other follows. A floor or a wall drawn in a foundation plan stands on the level under it. In a plan of the Foundations level (−1.50) what you draw is at −1.50 (a footing\'s bottom is its type\'s under that level); Modify → Move to storey moves it to another level.',
    aRo: 'Selectează elementul: Properties → Placement arată Storey, Offset from level și Elevation (baza unui perete sau stâlp, fața de sus a unei plăci sau grinzi, fața de jos a unei fundații, față de ±0,00). Scrie oricare: cealaltă o urmează. O placă sau un perete desenat într-un plan de fundații stă pe nivelul de dedesubt. Într-un plan al nivelului Foundations (−1,50) ce desenezi e la −1,50 (fața de jos a unei fundații e cea a tipului ei sub nivel); Modify → Move to storey îl mută pe alt nivel.',
    action: { label: 'Open Levels', labelRo: 'Deschide Levels', run: { kind: 'tool', id: 'core.levels' } },
    source: 'report #117',
  },
  {
    id: 'select-by-parameter',
    q: ['How do I select all elements whose parameter or property equals a value?', 'Can I select by internal type, IFC type or a property value?', 'Is there a filter to select elements by parameter?'],
    qRo: ['Cum selectez toate elementele al căror parametru sau proprietate are o anumită valoare?', 'Pot selecta după tipul intern, tipul IFC sau valoarea unei proprietăți?', 'Există un filtru pentru a selecta elemente după parametru?'],
    keywords: ['select', 'selection', 'quick', 'qselect', 'qs', 'filter', 'filters', 'parameter', 'parameters', 'property', 'properties', 'value', 'internal', 'ifc', 'class', 'all', 'equals', 'selecteaza', 'selectez', 'selectie', 'filtru', 'parametru', 'parametri', 'proprietate', 'proprietati', 'valoare', 'intern', 'toate',
      // Spanish, Portuguese, French, Italian, German, Polish, Danish, Chinese
      'seleccionar', 'seleccion', 'filtro', 'parametro', 'propiedad', 'valor', 'selecionar', 'selecao', 'propriedade', 'selectionner', 'selection', 'filtre', 'parametre', 'propriete', 'valeur', 'selezionare', 'selezione', 'proprieta', 'valore', 'auswahl', 'auswahlen', 'filter', 'parameter', 'eigenschaft', 'wert', 'zaznacz', 'filtr', 'parametr', 'wlasciwosc', 'wartosc', 'vaelg', 'egenskab', 'vaerdi', '选择', '筛选', '过滤', '参数', '属性', '值'],
    a: 'View → Select → Quick select (QS, or Quick select… in the right-click menu of a view) selects elements by rules. Pick a field (IFC class, Type, Storey, Material, Name, Category, Predefined type, or a Parameter (as text) by its name, such as a fire rating or any property), choose is, contains, is one of… and a value (the box suggests the values the model has), set Look in to the view or the whole project, and press Select. Several rules can all apply or any of them.',
    aRo: 'View → Select → Quick select (QS sau Quick select… în meniul clic dreapta al unei vederi) selectează elemente după reguli. Alege un câmp (IFC class, Type, Storey, Material, Name, Category, Predefined type sau un Parameter (as text) după numele lui, de exemplu o rezistență la foc sau orice proprietate), alege is, contains, is one of… și o valoare (caseta propune valorile din model), setează Look in pe vedere sau pe tot proiectul și apasă Select. Mai multe reguli pot fi cerute toate sau oricare.',
    action: { label: 'Open Quick select', labelRo: 'Deschide Quick select', run: { kind: 'tool', id: 'view.quickSelect' } },
    source: 'report #179',
  },
  {
    id: 'xray-view',
    q: ['How do I make the 3D view transparent?', 'Can I see through the walls in 3D?', 'Is there an X-ray view?'],
    qRo: ['Cum fac vederea 3D transparentă?', 'Pot vedea prin pereți în 3D?', 'Există o vedere cu raze X?'],
    keywords: ['transparent', 'transparency', 'xray', 'ghost', 'transparenta', 'transparente', 'razele', 'vedere', 'vederea', 'raze',
      // Spanish, Portuguese, French, Italian, German, Polish, Danish, Chinese
      'transparente', 'trasparente', 'trasparenza', 'visualizacion', 'visualizacao', 'rayos', 'raios', 'transparence', 'transparent', 'rayons', 'trasparente', 'raggi', 'durchsichtig', 'transparenz', 'roentgen', 'rontgen', 'przezroczysty', 'przezroczystosc', 'rentgen', 'gennemsigtig', 'gennemsigtigt', 'rontgen', '透明', 'x光'],
    a: 'View → Visual style goes round shaded, shaded with edges, X-ray and wireframe, and View → X-ray switches X-ray on and off directly: every surface of the 3D view is drawn see-through with its edges, the selection stays solid and a click still picks the element under the cursor. It is for looking only; nothing in the model or the drawings changes. To make only some categories transparent (the roof, the slabs), set their transparency per category in Visibility / Graphics (VV), which also reaches sheets and exports.',
    aRo: 'View → Visual style trece prin umbrit, umbrit cu muchii, X-ray și wireframe, iar View → X-ray pornește și oprește direct razele X: toate suprafețele vederii 3D sunt desenate transparent, cu muchii, selecția rămâne opacă și un clic alege tot elementul de sub cursor. E doar pentru privit; nimic nu se schimbă în model sau în desene. Ca să faci transparente doar anumite categorii (acoperișul, planșeele), setează transparența pe categorii în Visibility / Graphics (VV), care ajunge și în planșe și în exporturi.',
    action: { label: 'Switch X-ray on or off', labelRo: 'Pornește sau oprește X-ray', run: { kind: 'tool', id: 'view.xray' } },
    source: 'report #142',
  },
  {
    id: 'dialog-move',
    q: ['How do I move a dialog window out of the way?', 'Can I drag a dialog like a window?', 'The dialog covers the part of the model I am working on'],
    qRo: ['Cum mut o fereastră de dialog din loc?', 'Pot trage un dialog ca pe o fereastră?', 'Dialogul acoperă partea de model la care lucrez'],
    keywords: ['dialog', 'dialogue', 'dialogs', 'move', 'drag', 'titlebar', 'fereastra', 'dialogul', 'mut', 'trag', 'acopera', 'muta',
      'ventana', 'mover', 'arrastrar', 'janela', 'mover', 'fenetre', 'deplacer', 'finestra', 'spostare', 'fenster', 'verschieben', 'okno', 'przesunac', 'vindue', 'flytte', '窗口', '对话框', '移动'],
    a: 'Every dialog moves by its title bar, as a window does: press on the title and drag, with the mouse or a finger. It stays inside the window and opens again where you left it while the program is open; a double click on the title puts it back in the middle.',
    aRo: 'Orice dialog se mută de bara lui de titlu, ca o fereastră: apasă pe titlu și trage, cu mausul sau cu degetul. Rămâne în fereastră și se deschide din nou unde l-ai lăsat cât timp programul e deschis; dublu clic pe titlu îl aduce înapoi la mijloc.',
    source: 'report #140',
  },
  {
    id: 'structural-usage',
    q: ['How do I tell structural walls, columns and beams from architectural ones?', 'Is there a Structural or load-bearing tick in the properties?', 'How do I mark a wall as load-bearing?'],
    qRo: ['Cum deosebesc pereții, stâlpii și grinzile structurale de cele arhitecturale?', 'Există o bifă Structural sau portant în proprietăți?', 'Cum marchez un perete ca portant?'],
    keywords: ['structural', 'structure', 'load', 'bearing', 'loadbearing', 'partition', 'architectural', 'usage', 'portant', 'portanti', 'structurala', 'structurale', 'despartitor', 'arhitectural',
      'estructural', 'portante', 'tabique', 'tragend', 'tragwerk', 'trennwand', 'structurel', 'porteur', 'cloison', 'strutturale', 'tramezzo', 'konstrukcyjny', 'nosny', 'baerende', 'barande', 'skillevaeg', '承重', '结构'],
    a: 'Every wall, floor, roof, column, beam and footing has Structural (load-bearing) in its Properties: ticked or cleared it is said; unset, the rule decides and the box shows greyed with where its value came from (a wall is structural unless it is a partition; the analysis takes an unset wall of masonry or concrete with a core of 10 cm or more). The tick is the IFC Pset_…Common.LoadBearing: a value typed there or given by an imported file counts too, and the export writes the tick into it. The Structure tab\'s Structural wall and Structural floor draw ticked; Modify → Structural and Not structural set it on the selection. In a view, Visibility / Graphics → Filters → Structural usage draws what is not structural halftone; filters and schedules read the field Structural (yes or no).',
    aRo: 'Orice perete, planșeu, acoperiș, stâlp, grindă și fundație are Structural (load-bearing) în Properties: bifat sau debifat, este declarat; nesetat, decide regula și căsuța apare estompată, cu sursa valorii (un perete e structural dacă nu e despărțitor; analiza ia un perete nesetat din zidărie sau beton cu miezul de 10 cm sau mai mult). Bifa este Pset_…Common.LoadBearing din IFC: contează și o valoare scrisă acolo sau venită dintr-un fișier importat, iar exportul scrie bifa în el. Pe tabul Structure, Structural wall și Structural floor desenează bifat; Modify → Structural și Not structural o pun pe selecție. Într-o vedere, Visibility / Graphics → Filters → Structural usage desenează estompat ce nu e structural; filtrele și extrasele citesc câmpul Structural (yes sau no).',
    source: 'forum topic #256',
  },
  {
    id: 'garage-doors',
    q: ['How do I add a garage door?', 'Is there a sectional garage door (a steel sectional panel lift door)?', 'Can I make a roller door, an up-and-over door or a side-sliding garage door?', 'Cannot find garage doors'],
    qRo: ['Cum adaug o ușă de garaj?', 'Există ușă de garaj secțională (din panouri de oțel, care se ridică)?', 'Pot face o ușă rulou, una basculantă sau una culisantă lateral?', 'Nu găsesc ușile de garaj'],
    keywords: ['garage', 'garages', 'sectional', 'overhead', 'roller', 'rolling', 'shutter', 'tilt', 'tilting', 'lift', 'door', 'doors', 'panel', 'wicket', 'track', 'tracks', 'headroom', 'backroom', 'carport',
      'garaj', 'garajului', 'usa', 'usi', 'sectionala', 'rulou', 'basculanta', 'culisanta', 'sectionale', 'poarta',
      'garaje', 'seccional', 'enrollable', 'basculante', 'garagem', 'enrolar', 'sectionnelle', 'enroulable', 'garagentor', 'sektionaltor', 'rolltor', 'schwingtor', 'garagetor', 'porta', 'sezionale', 'avvolgibile', 'brama', 'garazowa', 'segmentowa', 'roletowa', 'garageport', 'ledhejseport', 'rulleport', '车库门', '车库', '卷帘门', '分节门'],
    a: 'Architecture → Doors & windows (or Types → Doors and windows), then + New garage door: a sectional overhead door, 2400 × 2100. Under Garage door choose its kind (sectional overhead, roller, up-and-over, side-sliding sectional to the left or right), a common size (Australia\'s 2400, 2700, 3000, 4800 and 5400 × 2100, Europe\'s 2500, 3000 and 5000 × 2125; indicative), its panels, finish (ribbed, flat, V-groove, a glazed top panel) and a wicket door; a sectional door\'s track (standard, low headroom, high lift), a roller\'s box inside or outside, an up-and-over door\'s canopy or retractable mechanism. Headroom over the opening, Backroom and Sideroom are worked out from the kind (type your own from the maker\'s sheet). It hangs behind the opening, from the wall\'s interior finish; plans draw its tracks dashed back to the backroom as CAD libraries do, and IFC writes an IfcDoor (ROLLINGUP, IFC4X3\'s LIFTING_HORIZONTAL, else USERDEFINED SECTIONAL_OVERHEAD or UP_AND_OVER). + New side-hinged garage doors makes a pair of leaves of a garage\'s size.',
    aRo: 'Architecture → Doors & windows (sau Types → Doors and windows), apoi + New garage door: o ușă secțională basculantă, 2400 × 2100. La Garage door alege felul ei (secțională basculantă, rulou, basculantă, secțională culisantă lateral spre stânga sau spre dreapta), o mărime uzuală (ale Australiei 2400, 2700, 3000, 4800 și 5400 × 2100, ale Europei 2500, 3000 și 5000 × 2125; orientative), panourile, finisajul (nervurat, plan, cu caneluri în V, panoul de sus vitrat) și o ușă de acces pietonal; șina unei uși secționale (standard, spațiu redus deasupra, ridicare înaltă), cutia unui rulou în interior sau în exterior, mecanismul unei uși basculante (cu copertină sau retractabilă). Spațiul deasupra golului, adâncimea necesară și spațiul lateral sunt calculate după fel (scrie-le pe ale tale din fișa producătorului). Se montează în spatele golului, de la finisajul interior al peretelui; planurile îi desenează șinele întrerupt până în adâncime, ca bibliotecile CAD, iar IFC scrie un IfcDoor (ROLLINGUP, LIFTING_HORIZONTAL în IFC4X3, altfel USERDEFINED SECTIONAL_OVERHEAD sau UP_AND_OVER). + New side-hinged garage doors face o pereche de canate de mărimea unui garaj.',
    action: { label: 'Open Doors & windows', labelRo: 'Deschide Doors & windows', run: { kind: 'dialog', id: 'joinery' } },
    source: 'forum topic #48',
  },
];

/** Lower case, without diacritics (Latin, Greek and Cyrillic accents), punctuation as spaces; every script's letters and digits stay. */
export function normalise(text: string): string {
  return text.toLowerCase().normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/ł/g, 'l').replace(/ø/g, 'o').replace(/æ/g, 'ae').replace(/å/g, 'a').replace(/ß/g, 'ss')
    .replace(/[^\p{L}\p{N}#+]+/gu, ' ').trim();
}

/** Chinese, Japanese, Thai and Lao are written without spaces: such a keyword counts when the question contains it. */
const NO_SPACES = /[\p{Script=Han}\p{Script=Hiragana}\p{Script=Katakana}\p{Script=Thai}\p{Script=Lao}]/u;

const STOP = new Set([
  'a', 'an', 'the', 'i', 'my', 'me', 'do', 'does', 'how', 'can', 'is', 'are', 'to', 'of', 'in', 'on', 'it', 'and', 'or', 'what', 'where', 'why', 'there', 'be', 'for', 'with', 'from', 'this', 'that', 'not', 'no',
  'cum', 'se', 'sa', 'si', 'in', 'la', 'de', 'un', 'o', 'pe', 'cu', 'ce', 'unde', 'de ce', 'este', 'e', 'pot', 'am', 'mi', 'imi', 'nu', 'din', 'care', 'fac',
  // The other interface languages' small words, so a question in Spanish, French… is read by its nouns.
  'como', 'las', 'los', 'el', 'en', 'una', 'uno', 'que', 'por', 'para', 'mis', 'del', 'al', 'es', 'puedo', 'donde', 'cambio', 'cambiar', 'hago', 'hacer', 'hacerlo', 'quiero', 'tengo',
  'le', 'les', 'des', 'du', 'et', 'est', 'ou', 'comment', 'je', 'il', 'une', 'mon', 'ma', 'mes', 'peux', 'changer', 'faire', 'fais',
  'di', 'per', 'che', 'posso', 'dove', 'cambiare', 'nel', 'della', 'il', 'come', 'fare', 'faccio', 'una',
  'die', 'der', 'das', 'und', 'wie', 'ich', 'ein', 'eine', 'kann', 'wo', 'mit', 'auf', 'zu', 'den', 'andern', 'mache', 'machen',
  'jak', 'ja', 'nie', 'czy', 'na', 'sie', 'gdzie', 'zmienic', 'moge', 'zrobic',
  'hvordan', 'jeg', 'og', 'er', 'det', 'kan', 'hvor', 'til', 'af', 'en', 'et', 'aendre', 'laver', 'lave',
  'mudar', 'alterar', 'onde', 'os', 'as', 'um', 'uma', 'meu', 'minha', 'no', 'na', 'faco', 'fazer', 'posso',
]);

/** The words of a text that carry meaning. */
export function words(text: string): string[] {
  return normalise(text).split(' ').filter((w) => w.length > 1 && !STOP.has(w));
}

/**
 * A word and another match when they share their start (five letters at least, or all but the last two) and
 * differ in length by one letter, or by two when the shorter has seven (unit / units, copiez / copiere,
 * unitati / unitatile; not trace / tracing, and not escala, a scale, / escalera, a stair).
 */
const near = (a: string, b: string) => a === b || (a.length >= 4 && b.length >= 4
  && (a.startsWith(b.slice(0, Math.max(5, b.length - 2))) || b.startsWith(a.slice(0, Math.max(5, a.length - 2))))
  && (Math.abs(a.length - b.length) <= 1 || Math.min(a.length, b.length) >= 7));

/** What an interface language says for one entry: its questions (the first is the title), its answer, its button's label, and the words that point to it. */
export interface FaqText { q: string[]; a: string; label?: string; keywords: string[] }
export type FaqTable = Record<string, FaqText>;

/** Each language's FAQ text (ui/src/help/faqText/<lang>.ts), fetched when the language is asked for. Romanian is in the entries themselves, English too. */
const LOADERS: Partial<Record<Lang, () => Promise<FaqTable>>> = {
  es: () => import('./faqText/es').then((m) => m.default),
  de: () => import('./faqText/de').then((m) => m.default),
  fr: () => import('./faqText/fr').then((m) => m.default),
  da: () => import('./faqText/da').then((m) => m.default),
  it: () => import('./faqText/it').then((m) => m.default),
  pl: () => import('./faqText/pl').then((m) => m.default),
  pt: () => import('./faqText/pt').then((m) => m.default),
  'pt-PT': () => import('./faqText/pt-PT').then((m) => m.default),
  lo: () => import('./faqText/lo').then((m) => m.default),
  zh: () => import('./faqText/zh').then((m) => m.default),
  el: () => import('./faqText/el').then((m) => m.default),
  sv: () => import('./faqText/sv').then((m) => m.default),
  th: () => import('./faqText/th').then((m) => m.default),
  ru: () => import('./faqText/ru').then((m) => m.default),
  uk: () => import('./faqText/uk').then((m) => m.default),
  lt: () => import('./faqText/lt').then((m) => m.default),
  ja: () => import('./faqText/ja').then((m) => m.default),
  he: () => import('./faqText/he').then((m) => m.default),
  vi: () => import('./faqText/vi').then((m) => m.default),
};
const TABLES: Partial<Record<Lang, FaqTable>> = {};

/** Loads a language's FAQ text (nothing to load for English and Romanian). */
export async function loadFaqText(lang: Lang): Promise<void> {
  const load = LOADERS[lang];
  if (!load || TABLES[lang]) return;
  TABLES[lang] = await load();
}

/** Whether a language's FAQ text is loaded (or needs none). */
export const faqTextReady = (lang: Lang) => !LOADERS[lang] || !!TABLES[lang];

/** An entry as shown in a language: Romanian from the entry, the others from their table, English for whatever a language has not got yet. */
export function view(e: Entry, lang: Lang): { q: string[]; a: string; label?: string } {
  if (lang === 'ro') return { q: e.qRo, a: e.aRo, label: e.action?.labelRo };
  const t = TABLES[lang]?.[e.id];
  return t ? { q: t.q, a: t.a, label: t.label ?? e.action?.label } : { q: e.q, a: e.a, label: e.action?.label };
}

/** Whether an entry has its own text in a language (else English shows). */
export const hasText = (e: Entry, lang: Lang) => lang === 'ro' || !!TABLES[lang]?.[e.id];

export interface Hit { entry: Entry; score: number }

/**
 * The entries that answer a question, best first. A word of the question that is a keyword of the interface
 * language's own text for the entry counts 3, one of the entry's other keywords (English, Romanian, and the words
 * of the first versions in other languages) 2, a word shared with one of its questions 1; words are whole words or
 * stems (`near`), accents and case ignored. An entry answers only with a keyword hit and 2 points: words shared
 * with its questions alone never give an answer, and a word the language's own text owns never stands for a look-alike.
 */
export function ask(question: string, faq: Entry[] = FAQ, lang: Lang = 'en'): Hit[] {
  const ws = words(question);
  if (ws.length === 0) return [];
  const plain = normalise(question);
  // A word that is exactly a keyword of the language's own text for some entry names that entry's thing; it never stands for another entry's look-alike word (escalera, a stair, is not escalar).
  const ownWords = new Set(faq.flatMap((e) => (TABLES[lang]?.[e.id]?.keywords ?? []).map(normalise)));
  return faq
    .map((entry) => {
      const own = TABLES[lang]?.[entry.id];
      const keys = entry.keywords.map(normalise);
      const local = (own?.keywords ?? []).map(normalise);
      const asked = new Set([...entry.q, ...entry.qRo, ...(own?.q ?? [])].flatMap(words));
      let score = 0;
      if (NO_SPACES.test(plain)) {
        for (const k of local) if (NO_SPACES.test(k) && plain.includes(k)) score += 3;
        for (const k of keys) if (NO_SPACES.test(k) && plain.includes(k)) score += 2;
      }
      let keyed = NO_SPACES.test(plain) && score > 0;
      for (const w of ws) {
        const sure = ownWords.has(w) && !local.includes(w);
        const like = (k: string) => (sure ? k === w : near(w, k));
        const inQuestions = [...asked].some(like);
        const hit = local.some((k) => near(w, k)) ? 3 : keys.some(like) ? 2 : 0;
        if (hit) keyed = true;
        score += hit || (inQuestions ? 1 : 0);
      }
      return { entry, score, keyed };
    })
    .filter((h) => h.keyed && h.score >= 2)
    .sort((a, b) => b.score - a.score);
}
