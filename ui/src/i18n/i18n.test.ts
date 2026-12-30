import { describe, expect, it } from 'vitest';
import { DA, DA_PATTERNS } from './da';
import { DE, DE_PATTERNS } from './de';
import { ES, ES_PATTERNS } from './es';
import { FR, FR_PATTERNS } from './fr';
import { IT, IT_PATTERNS } from './it';
import { PL, PL_PATTERNS } from './pl';
import { PT, PT_PATTERNS } from './pt';
import { LANGUAGES, translate, type Lang, type Language } from './index';
import { LO, LO_PATTERNS } from './lo';
import { LT, LT_PATTERNS } from './lt';
import { JA, JA_PATTERNS } from './ja';
import { HE, HE_PATTERNS } from './he';
import { VI, VI_PATTERNS } from './vi';
import { EL, EL_PATTERNS } from './el';
import { SV, SV_PATTERNS } from './sv';
import { TH, TH_PATTERNS } from './th';
import { RU, RU_PATTERNS } from './ru';
import { UK, UK_PATTERNS } from './uk';
import { RO, RO_PATTERNS } from './ro';
import { ZH, ZH_PATTERNS } from './zh';
import { loadAllLanguages } from './index';
import { PROJECT_FIELDS } from '../modules/analysis/checks';

// The languages are loaded on demand in the app; the tests compare them all.
await loadAllLanguages();

// The notes CoverDesign.Describe adds to a run, as the engine words them; engine/tests CoverDesignTests asserts the same text.
const COVER_NOTES = {
  derived: "Cover (EN 1992-1-1 4.4.1): cmin,dur 25 mm (Table 4.4N, XC2, structural class S4 of Table 4.3N: fck 25 MPa, 50 years); cmin,b 8 mm (the greater of the 16 mm bar less its 8 mm stirrup and the stirrup's own diameter); cmin 25 mm; Δcdev 10 mm; cnom 35 mm, taken as 35 mm to the stirrups (the project's cover setting is not used). Fire resistance is not read.",
  given: "Cover (EN 1992-1-1 4.4.1): cmin,dur 20 mm (the project's); cmin,b 8 mm (the greater of the 16 mm bar less its 8 mm stirrup and the stirrup's own diameter); cmin 20 mm; Δcdev 5 mm; cnom 25 mm, taken as 25 mm to the stirrups (the project's cover setting is not used). Fire resistance is not read.",
  // The same with an aggregate over 32 mm (4.4.1.2(3)): cmin,b 8 + 5 = 13 mm, which the note says.
  derivedAggregate: "Cover (EN 1992-1-1 4.4.1): cmin,dur 25 mm (Table 4.4N, XC2, structural class S4 of Table 4.3N: fck 25 MPa, 50 years); cmin,b 13 mm (the greater of the 16 mm bar less its 8 mm stirrup and the stirrup's own diameter, plus 5 mm for an aggregate over 32 mm); cmin 25 mm; Δcdev 10 mm; cnom 35 mm, taken as 35 mm to the stirrups (the project's cover setting is not used). Fire resistance is not read.",
  givenAggregate: "Cover (EN 1992-1-1 4.4.1): cmin,dur 20 mm (the project's); cmin,b 13 mm (the greater of the 16 mm bar less its 8 mm stirrup and the stirrup's own diameter, plus 5 mm for an aggregate over 32 mm); cmin 20 mm; Δcdev 5 mm; cnom 25 mm, taken as 25 mm to the stirrups (the project's cover setting is not used). Fire resistance is not read.",
  noOwnTable: "Cover (EN 1992-1-1 4.4.1) not derived: Código Estructural, Anejo 19 (Spain) reads cmin,dur from a table of its own that Lapin does not hold: give cmin,dur (coverDurability). The project's cover 30 mm is taken.",
  noColumn: "Cover (EN 1992-1-1 4.4.1) not derived: Table 4.4N has no column for XA1: give cmin,dur (coverDurability). The project's cover 30 mm is taken.",
};

describe('the Romanian interface', () => {
  it('puts known phrases into Romanian, keeping their spaces, and leaves the others', () => {
    expect(translate('Wall', 'ro')).toBe('Perete');
    expect(translate(' Floor plans ', 'ro')).toBe(' Planuri ');
    expect(translate('12 elements', 'ro')).toBe('12 elemente');
    expect(translate('My own wall name', 'ro')).toBeNull();
    expect(translate('', 'ro')).toBeNull();
  });
});

describe('the start screen\'s Back button', () => {
  it('says "Back to" in every language, the project name staying as it is', () => {
    expect(translate('Back to', 'ro')).toBe('Înapoi la');
    for (const l of ['da', 'de', 'el', 'es', 'fr', 'it', 'lo', 'lt', 'pl', 'pt', 'ro', 'ru', 'sv', 'th', 'uk', 'zh', 'ja', 'he', 'vi'] as const) expect(translate('Back to', l), l).not.toBeNull();
  });
});

describe('Spain\'s factor set, in the combinations tab and its notes (issue #120)', () => {
  const note = '„G3” is earth pressure: γ 1.35 unfavourable and 0.7 favourable (CTE DB SE (Spain)).';
  const plain = '„G3” is water pressure and EN 1990 Annex A1, recommended gives it no factors of its own: it takes γG.';
  const own = 'Indicative: CTE DB SE (Spain), with the project\'s own factors: γG,sup 1.4, γG,inf 0.8, γQ 1.5.';
  it('reads the set, the two kinds of permanent case and the notes the engine writes in Romanian and Spanish', () => {
    expect(translate('CTE DB SE (Spain)', 'ro')).toBe('CTE DB SE (Spania)');
    expect(translate('Earth pressure', 'ro')).toBe('Împingerea pământului');
    expect(translate(note, 'ro')).toBe('„G3” este împingerea pământului: γ 1.35 nefavorabil și 0.7 favorabil (CTE DB SE (Spania)).');
    expect(translate(plain, 'ro')).toBe('„G3” este presiunea apei, iar EN 1990 Anexa A1, valori recomandate nu îi dă coeficienți proprii: ia γG.');
    expect(translate('CTE DB SE (Spain)', 'es')).toBe('CTE DB SE (España)');
    expect(translate(note, 'es')).toBe('„G3” es empuje del terreno: γ 1.35 desfavorable y 0.7 favorable (CTE DB SE (España)).');
    // The note the engine writes when the project overrides the set's γ keeps the three values.
    expect(translate(own, 'ro')).toBe('Orientativ: CTE DB SE (Spania), cu coeficienții proprii ai proiectului: γG,sup 1.4, γG,inf 0.8, γQ 1.5.');
    expect(translate(own, 'es')).toMatch(/γG,sup 1\.4, γG,inf 0\.8, γQ 1\.5\.$/);
  });

  it('is in every language', () => {
    const sentence = 'Indicative: CTE DB SE (Spain), its Tables 4.1 and 4.2: γG 1.35 unfavourable and 0.80 favourable, γQ 1.5, ψ by its table (snow for sites up to 1000 m; wind 0.6, 0.5, 0); earth pressure 1.35 and 0.70 and water pressure 1.20 and 0.90 for the permanent cases of those kinds.';
    for (const l of ['da', 'de', 'el', 'es', 'fr', 'he', 'it', 'ja', 'lo', 'lt', 'pl', 'pt', 'pt-PT', 'ro', 'ru', 'sv', 'th', 'uk', 'vi', 'zh'] as const)
      for (const phrase of ['CTE DB SE (Spain)', 'Earth pressure', 'Water pressure', sentence, note, plain, own]) expect(translate(phrase, l), `${l}: ${phrase.slice(0, 40)}`).not.toBeNull();
  });

  it('names the set in each language inside its notes too, never „(Spain)” left in English', () => {
    for (const l of ['da', 'de', 'el', 'es', 'fr', 'he', 'it', 'ja', 'lo', 'lt', 'pl', 'pt', 'pt-PT', 'ro', 'ru', 'sv', 'th', 'uk', 'vi', 'zh'] as const) {
      const label = translate('CTE DB SE (Spain)', l)!;
      for (const phrase of [note, own]) {
        expect(translate(phrase, l), `${l}: ${phrase.slice(0, 40)}`).toContain(label);
        expect(translate(phrase, l), `${l}: ${phrase.slice(0, 40)}`).not.toContain('(Spain)');
      }
    }
  });
});

describe('the part list\'s grain led by a panel edge (decision 3188)', () => {
  it('names the edge in every language, as the engine writes it', () => {
    expect(translate('Along its left edge', 'ro')).toBe('În lungul laturii din stânga');
    for (const side of ['left', 'right', 'front', 'back', 'bottom', 'top'])
      for (const l of ['da', 'de', 'el', 'es', 'fr', 'it', 'lo', 'lt', 'pl', 'pt', 'pt-PT', 'ro', 'ru', 'sv', 'th', 'uk', 'zh'] as const) expect(translate(`Along its ${side} edge`, l), `${l} ${side}`).not.toBeNull();
  });
});

describe('the footing checks\' run notes and bar counts (EN 1992-1-1 9.8.2)', () => {
  const list = 'Pad F1 (on piles), Pad F2 (no fck: Gravel), Strip S1 (a profile footing: its base is not a rectangle) ×2';
  const notChecked = (names: string) => `Footings not checked: ${names}. A footing is checked when its concrete has a compressive strength (Manage → Materials → Data, or a class in its name) and it stands on the ground without piles or springs, whose pressure is theirs.`;
  const ACI = "Footings: ACI 318-25's (Chapter 13) are not in this stage: not verified.";
  const COVERAGE = "Footings: the bottom steel and its anchorage by EN 1992-1-1 9.8.2 (a stepped pad by its lowest step), from the reactions as the soil pressure, indicative; the soil's bearing capacity (EN 1997), the footing's shear and punching (6.2, 6.4) and its top steel are not checked.";

  it('puts them into Romanian, the footings\' names staying as they are and each reason in Romanian', () => {
    expect(translate('10 bars · 19.6 cm² required', 'ro')).toBe('10 bare · 19.6 cm² necesari');
    expect(translate('4 bars/m · 4.48 cm²/m required', 'ro')).toBe('4 bare/m · 4.48 cm²/m necesari');
    expect(translate(notChecked(list), 'ro')).toBe(
      'Fundații neverificate: Pad F1 (pe piloți), Pad F2 (fără fck: Gravel), Strip S1 (o fundație de profil: baza ei nu e dreptunghi) ×2. O fundație se verifică dacă betonul ei are o rezistență la compresiune (Gestionare → Materiale → Date, sau o clasă în nume) și stă pe teren, fără piloți sau arcuri, care iau ele presiunea.');
    expect(translate(ACI, 'ro')).toBe('Fundații: cele din ACI 318-25 (capitolul 13) nu sunt în această etapă: neverificate.');
  });

  it('leaves a footing\'s own name as it is when the name reads like a reason (review of the footing pull request)', () => {
    // The names are the model's: "F1 (on piles)" is a footing's name whose reason is "(not concrete)", and the note keeps it.
    const names = 'F1 (on piles) (not concrete), F2 (on springs) (on piles) ×2, F3 (not concrete) (on springs)';
    for (const l of ['da', 'de', 'el', 'es', 'fr', 'he', 'it', 'ja', 'lo', 'lt', 'pl', 'pt', 'pt-PT', 'ro', 'ru', 'sv', 'th', 'uk', 'vi', 'zh'] as const) {
      const note = translate(notChecked(names), l)!;
      expect(note, l).toContain('F1 (on piles) (');
      expect(note, l).toContain('F2 (on springs) (');
      expect(note, l).toContain('F3 (not concrete) (');
      expect(note, l).toContain('×2');
      // The three reasons are the ones left to translate: none of them stands in English after its name.
      expect(note.match(/\((?:not concrete|on piles|on springs)\)/g), l).toHaveLength(3);
    }
  });

  it('puts a footing\'s name into the note as it was typed when the name holds a dollar sign (fourth review of the footing pull request)', () => {
    // String.replace reads $&, $$, $` and $' in a replacement string: the translated note was put into the text as such, so a name
    // like "P$&1" came out as the whole English note in its place.
    const names = "P$&1 (on piles), P$$2 (on springs), P$'3 (not concrete), P$`4 (on piles)";
    for (const l of ['da', 'de', 'el', 'es', 'fr', 'he', 'it', 'ja', 'lo', 'lt', 'pl', 'pt', 'pt-PT', 'ro', 'ru', 'sv', 'th', 'uk', 'vi', 'zh'] as const) {
      const note = translate(notChecked(names), l)!;
      for (const name of ['P$&1 (', 'P$$2 (', "P$'3 (", 'P$`4 (']) expect(note, `${l} ${name}`).toContain(name);
      expect(note, l).not.toContain('Footings not checked');
    }
  });

  it('counts the bars in the plural of Russian, Ukrainian, Polish and Lithuanian (third review of the footing pull request)', () => {
    const bars = (count: number, l: 'ru' | 'uk' | 'pl' | 'lt') => translate(`${count} bars/m · 4.48 cm²/m required`, l)!;
    // Russian and Ukrainian: 1 and 21 take the singular, 2–4 and 22–24 the few form, 5, 11–14 and 20 the many form.
    expect(bars(21, 'ru')).toContain('21 стержень/m');
    expect(bars(4, 'ru')).toContain('4 стержня/m');
    expect(bars(12, 'ru')).toContain('12 стержней/m');
    expect(bars(21, 'uk')).toContain('21 стрижень/m');
    expect(bars(4, 'uk')).toContain('4 стрижні/m');
    expect(bars(11, 'uk')).toContain('11 стрижнів/m');
    // Polish: 1 pręt, 2–4 pręty, 5–21 prętów, 22–24 pręty.
    expect(bars(1, 'pl')).toContain('1 pręt/m');
    expect(bars(3, 'pl')).toContain('3 pręty/m');
    expect(bars(10, 'pl')).toContain('10 prętów/m');
    // Lithuanian: 1 strypas, 2–9 strypai, 10–20 strypų.
    expect(bars(1, 'lt')).toContain('1 strypas/m');
    expect(bars(3, 'lt')).toContain('3 strypai/m');
    expect(bars(10, 'lt')).toContain('10 strypų/m');
  });

  it('translates the reason whole when a material\'s name has a bracket or a footing\'s name has a dash (third review of the footing pull request)', () => {
    // The engine writes "(no fck: <material's name>)": a material named "Concrete (old)" closes its bracket before the reason's own,
    // and a footing named "A — West" reads like a title and its subtitle to the pattern that splits those.
    const names = 'A — West (no fck: Concrete (old)), B (no fck: Beton (Fundament)) ×2, C (on piles), D (a curved strip footing)';
    for (const l of ['da', 'de', 'el', 'es', 'fr', 'he', 'it', 'ja', 'lo', 'lt', 'pl', 'pt', 'pt-PT', 'ro', 'ru', 'sv', 'th', 'uk', 'vi', 'zh'] as const) {
      const note = translate(notChecked(names), l)!;
      expect(note, l).not.toBeNull();
      expect(note, l).toContain('A — West (');
      expect(note, l).toContain('Concrete (old))');
      expect(note, l).toContain('Beton (Fundament))');
      expect(note, l).not.toMatch(/no fck|on piles|curved strip|Footings not checked|A footing is checked/);
    }
  });

  it('puts them into every language', () => {
    for (const l of ['da', 'de', 'el', 'es', 'fr', 'he', 'it', 'ja', 'lo', 'lt', 'pl', 'pt', 'pt-PT', 'ro', 'ru', 'sv', 'th', 'uk', 'vi', 'zh'] as const) {
      const bars = translate('10 bars · 19.6 cm² required', l);
      expect(bars, `${l} bars`).not.toBeNull();
      expect(bars, `${l} bars`).not.toMatch(/bars|required/);
      expect(bars, `${l} bars`).toContain('19.6 cm²');
      const note = translate(notChecked('Pad F1 (on piles), Pad F2 (no fck: Gravel)'), l);
      expect(note, `${l} not checked`).not.toBeNull();
      expect(note, `${l} not checked`).toContain('Pad F1');
      expect(note, `${l} not checked`).toContain('Gravel');
      expect(note, `${l} not checked`).not.toMatch(/\(on piles\)|\(no fck/);
      expect(translate(ACI, l), `${l} ACI`).not.toBeNull();
      expect(translate(COVERAGE, l), `${l} coverage`).not.toBeNull();
    }
  });
});

describe('the Lao interface', () => {
  it('puts known phrases into Lao, keeping their spaces, and leaves the others', () => {
    expect(translate('Wall', 'lo')).toBe('ຝາ');
    expect(translate(' Floor plans ', 'lo')).toBe(' ແຜນຜັງພື້ນ ');
    expect(translate('12 elements', 'lo')).toBe('12 ອົງປະກອບ');
    expect(translate('My own wall name', 'lo')).toBeNull();
    expect(translate('', 'lo')).toBeNull();
  });
});

describe('the Lithuanian interface', () => {
  it('puts known phrases into Lithuanian, keeping their spaces, counts in their plural, and leaves the others', () => {
    expect(translate('Wall', 'lt')).toBe('Siena');
    expect(translate(' Floor plans ', 'lt')).toBe(' Aukštų planai ');
    expect(translate('1 element', 'lt')).toBe('1 elementas');
    expect(translate('22 elements', 'lt')).toBe('22 elementai');
    expect(translate('12 elements', 'lt')).toBe('12 elementų');
    expect(translate('Undo Move (Ctrl+Z)', 'lt')).toBe('Anuliuoti: Perkelti (Ctrl+Z)');
    expect(translate('My own wall name', 'lt')).toBeNull();
    expect(translate('', 'lt')).toBeNull();
  });

  it('reads a pattern with its numbers and the noun after them in its plural', () => {
    expect(translate('3 bars', 'lt')).toBe('3 strypai');
    expect(translate('11 bars', 'lt')).toBe('11 strypų');
    expect(translate('4 issues', 'lt')).toBe('4 problemos');
  });
});

describe('the Spanish interface', () => {
  it('puts known phrases into Spanish, keeping their spaces, and leaves the others', () => {
    expect(translate('Wall', 'es')).toBe('Muro');
    expect(translate(' Floor plans ', 'es')).toBe(' Plantas ');
    expect(translate('12 elements', 'es')).toBe('12 elementos');
    expect(translate('1 element', 'es')).toBe('1 elemento');
    expect(translate('Save as…', 'es')).toBe('Guardar como…');
    expect(translate('My own wall name', 'es')).toBeNull();
    expect(translate('', 'es')).toBeNull();
  });

  it('has every phrase Romanian has, and no other', () => {
    expect(Object.keys(RO).filter((k) => !(k in ES))).toEqual([]);
    expect(Object.keys(ES).filter((k) => !(k in RO))).toEqual([]);
    expect(Object.entries(ES).filter(([, v]) => !v.trim())).toEqual([]);
  });

  it('ends its phrases as the English does (an ellipsis, a colon, a full stop)', () => {
    const ends = (s: string) => s.trim().match(/[…:.?]$/)?.[0] ?? '';
    expect(Object.entries(ES).filter(([k, v]) => ends(k) && ends(k) !== ends(v)).map(([k]) => k)).toEqual([]);
  });
});

describe('the languages', () => {
  it('are offered each named in itself, English first', () => {
    expect(LANGUAGES.map((l) => l.name)).toEqual(['English', 'Română', 'Español', 'Deutsch', 'Français', 'Dansk', 'Italiano', 'Polski', 'Português (Brasil)', 'Português (Portugal)', 'ພາສາລາວ', '简体中文', 'Ελληνικά', 'Svenska', 'ไทย', 'Русский', 'Українська', 'Lietuvių', '日本語', 'עברית', 'Tiếng Việt']);
  });

  it('English is the interface as written', () => {
    expect(translate('Wall', 'en')).toBeNull();
  });

  // One phrase for each pattern, in order: Spanish matches the same ones as Romanian.
  const samples = [
    'Still working on: Import IFC…',
    'Move is still running: its result shows when it lands.',
    'Imported frame.sdnf: 12 new, 0 updated, 4 plates, 16 holes, 1 grids, 2 left out.',
    'Wall — Brick 250 · Floor',
    'Fold the project browser (B)',
    'Keep the properties open (P)',
    'Quick tool 3',
    'Object snap (F3)',
    'Ortho (F8; hold Shift)',
    'Polar tracking every 45° (F10)',
    'Reassign to Draft',
    'Also used by Wall',
    "In Ana's session, to look",
    "In Ana's session",
    'Wall 1 is in this plan.',
    'Wall 1 is in 3D.',
    'Undo „Move”: Someone changed it after you; it is left as it is.',
    'Redo „Move”: Ana changed it after you; it is left as it is.',
    'Segment 2 (ratio)',
    'aligned · 4 segments',
    '12 elements',
    '2 of 3 storeys',
    'cut at 1200 mm',
    'Underlay: Ground floor',
    "4 survey points imported, in the project's coordinates (Manage → Location shows its system and survey point).",
    '3 to check',
    'Plan · Ground floor',
    '2 line edit(s) lost their edge · clean',
    'view range: 1 problem(s)',
    'Walls · 5 selected',
    'Camera at 1.60 m: drag',
    'Key plan · Ground floor',
    'Terrain created from 120 points.',
    '3 element(s) moved to First floor.',
    '3 element(s) copied to 2 storey(s).',
    '3 element(s) copied to 2 storey(s); 1 skipped: already there.',
    'hidden in 3 views',
    '3 element(s) selected, now on First floor.',
    'Type parameters · Brick 250',
    '4 bays along × 2 up · IFC: IfcCurtainWall',
    '5 value(s) added.',
    '6 room(s) updated.',
    'IFC properties · 12',
    'shot.gif could not be read as a picture: attach a PNG or JPEG screenshot (or send the report without one).',
    '6 room(s) updated; 2 no longer enclosed (they keep their last outline).',
    'No room has a value for this field yet. Give rooms a Department in their properties.',
    'Listed 3 of 12 · IfcDoor',
    'Computed 2 group(s) over 5 element(s)',
    'Read element D1',
    'Read schedule Doors',
    'Proposed 3 change(s)',
    'Proposed 3 change(s), 1 refused',
    'Tool failed: aggregate',
    '12 row(s)',
    '3 value(s) applied: one step to undo.',
    'Grouped by storey, type',
    '2 of 3 ticked',
    "The app's version and its last 3 error message(s) go with the report.",
    'Thank you: report #12 is on its way.',
    'Thank you: report #12 is on its way. Replies will appear in Help → Messages.',
    'Push/pull 0.5 m',
    'Fillet r 0.2 m',
    'Polar array × 6',
    'Rotate 90°',
    'Side 3',
    'Select the Studio solids first, then Shell.',
    '2 Studio solid(s): push/pull, fillet, shell and the rest work on them now.',
    'Import chair.obj',
    'Imported chair.obj: 3 references, 1200 triangles. Select one and use Studio → Make Studio solid to edit it.',
    'Grouped 12 element(s).',
    'POINTS · GRID 50 mm',
    'Nothing new from house.frag: its 8 elements are already in this project (the file was exported from it). Import it into another project, or a new one.',
    'Door 3',
    'The playhouse door is lowered to 950 mm to fit under the slope.',
    'Remarks: 3 added, 1 updated (Manage → Model remarks…).',
    '13 tasks · 51 working days · finish 03.02.2027',
    'Imported casa.xml: 4 tasks, 2 links.',
    '12 selected',
    '9 (with the tasks under it)',
    '+2 added',
    '−1 taken out',
    '3 of 40 elements without a task',
    'all 40 elements have a task',
    '1 element(s) have no such part and stay out of „Plaster”.',
    '„Masonry” takes 12 element(s).',
    '2 element(s) without a task, 3 with layers without one: selected.',
    '3 element(s) marked done on 05.03.2027, in 2 task(s).',
    '3 element(s) not started, in 2 task(s).',
    'Baseline saved: 6 tasks.',
    'Progress from site.xlsx: 2 of 6 task(s) changed, 1 row(s) not found.',
    '41.7 % done',
    '2 tasks late · finish +2 d',
    'on the baseline · finish 0 d',
    '12 line(s)',
    '3 type(s) unpriced, 7 element(s)',
    'Price list imported: 15 article(s), 2 row(s) skipped.',
    '3 guide(s) erased.',
    'Guide line at 750 mm.',
    'Distance: 1250 mm.',
    'Apply to the selection (3)',
    '8 joists · 112 whole blocks · 0 cut',
    'Across edge 2 (4.00 m)',
    '38.2 % of 45 % · 3 cables',
    'Layer face: Insulation | Brick',
    'Global sway imperfections (EN 1993-1-1 5.3.2; the same form for concrete, EN 1992-1-1 5.2; timber by EN 1995-1-1 5.4.4): each ultimate combination solved four times, ±X and ±Y, with φ·NEd at the top and −φ·NEd at the foot of each compressed column, NEd of its first-order result; h = 6.5 m, αh = 0.785, φ up to 1/231 along X (m = 4), no column along Y. A combination\'s results are the envelope of its four.',
    'The seismic analysis does not run in Plane (2D) mode: the frame has no Y motion, so its Y drift would pass with nothing checked. Clear Plane (2D) to run it.',
    'Global sway imperfections (EN 1993-1-1 5.3.2; the same form for concrete, EN 1992-1-1 5.2; timber by EN 1995-1-1 5.4.4): each ultimate combination solved twice, ±X only (Plane (2D) runs no ±Y variant), with φ·NEd at the top and −φ·NEd at the foot of each compressed column, NEd of its first-order result; h = 6.5 m, αh = 0.785, φ up to 1/231 along X (m = 4). A combination\'s results are the envelope of its two.',
    'EN 1993-1-1 5.3.2(4): in 2 ultimate combinations the horizontal loads are at least 0.15 of the vertical ones along X and Y: the sway imperfections could be left out there; they are kept, on the safe side.',
    '3 members braced by their sheeting: held straight across in the sheeting\'s plane (along their section\'s width) between the members they rest on, at 5 nodes; the sheeting ties no member to another (no stressed skin). The members\' own buckling checks keep their lengths.',
    'Sheeting left without effect on Rafter 1: not straight, Rafter 2: not straight.',
    'P100-1/2013 §4.6.2.2 (EN 1998-1 4.4.2.2): θ = Ptot·dr/(Vtot·h) reaches 0.152 on „Ground floor” along X: the seismic effects × 1/(1 − θ) there (or second order).',
    // Views on sheets (forum topic 207): the engine's refused deletion, the browser's marker, Place on sheet….
    '„Section 1” is on sheet A-101 · Sections: remove it from the sheet first, then delete it.',
    '„Section 1” is on sheets A-101 · One, A-102 · Two: remove it from the sheets first, then delete it.',
    '2 views are on sheets (A-101, A-102): remove them from the sheets first, then delete them. Nothing was deleted.',
    'On sheet A-101 · Plans',
    'On sheets A-101 · Plans, A-102 · Sections',
    'Already on sheet A-101 · Plans.',
    'Already on sheets A-101 · Plans, A-102 · Sections.',
    'Placed on sheet A-103 · Details.',
    'Open sheet A-101 · Plans',
    '3 task(s) moved; the schedule finishes on 2026-11-10 (4 working days later).',
    '2 task(s) moved; the schedule finishes on 2026-11-10 (4 working days later). Asking for more than a resource has, not moved: Placă etaj 2.',
    'Formwork as a resource: 3 formwork(s) on 2 task(s).',
    '12 / 48 lights, 4 with shadows',
    // Game-like UX (docs/plan-ux-game-like.md).
    'Tip: press WA to start Wall instantly.',
    'The sandbox model could not be made: The project has no storey.',
    '3 model health issues: click to inspect',
    '4 issues',
    'Very short wall (20 mm)',
    'Walls on top of each other over 6.00 m',
    'Save camera bookmark 2',
    'Jump to camera bookmark 3',
    'Camera bookmark 1 saved: Alt+1 jumps back to it.',
    'Camera bookmark 1 saved.',
    'Camera bookmark 4 is empty: Alt+Shift+4 in 3D keeps the current view there.',
    'Camera bookmark 4 is empty.',
    // Cost articles priced by the time on site (R7).
    '2 element(s) in no task of the schedule: their quantity is not multiplied by the duration.',
    '× 3 months',
    '× 1.5–3 working days',
    // The project information (A1b).
    'Project information synced: 2 changed here, 3 sent.',
    'Project information: 2 open proposals on the server (File → Collaborate → Publishing → Project information).',
    // The Python notebook (decision 901).
    'Generating with qwen3-coder:30b…',
    'Refining with qwen3-coder:30b…',
    'Looking up search_catalogue…',
    'Repairing 2 call(s) to Lapin…',
    'Cell written by qwen3-coder:30b in 4.2 s (180 tokens): review it, then Shift+Enter runs it.',
    'Cell written by qwen3-coder:30b: review it, then Shift+Enter runs it.',
    '2 call(s) to Lapin repaired against the catalogue.',
    'Fix proposed by gemma4:12b: Shift+Enter runs the cell again.',
    'Ollama: Ollama is not running: start it with `ollama serve` or the Ollama app.',
    "The graph could not be made: Ollama's graph has no nodes or no wires.",
    'Graph „Walls cell 2” made from the Python cell.',
    '3 line(s) have no graph node, the first at line 5:',
    'Open the partial graph (4 nodes)',
    'Python cell 3',
    // Curtain walls from lines (forum topic 282).
    '4 curtain walls made from the lines.',
    '3 curtain walls made from the lines, 1 pieces under 100 mm left out.',
    // A flat roof's falls (decision 1153).
    '2.0 % to the edges · 6 cm',
    '1.5 % towards the middle · 4.5 cm',
    '2.0 % to edge 3 · 12 cm',
    // A free bar's schedule note (decision 1423).
    'developed 4.64 m',
    'developed 4.64 m; 3D, not in BF2D',
    // A wall scanned from one side only (decision 1695).
    'Scanned from one side only: the exterior face is 100 % covered, the interior face 0 %.',
    'Scanned from one side only: the -y face is 97 % covered, the +y face 3 %.',
    // The cover design's run notes (EN 1992-1-1 4.4.1, issue #120).
    COVER_NOTES.derived,
    COVER_NOTES.given,
    COVER_NOTES.derivedAggregate,
    COVER_NOTES.givenAggregate,
    COVER_NOTES.noOwnTable,
    COVER_NOTES.noColumn,
  ];
  const first =(patterns: [RegExp, unknown][], s: string) => patterns.findIndex(([re]) => re.test(s));

  it('have the same patterns, each matching the same phrases', () => {
    expect(ES_PATTERNS.map(([re]) => re.source)).toEqual(RO_PATTERNS.map(([re]) => re.source));
    for (const s of samples) {
      expect(first(ES_PATTERNS, s), s).toBe(first(RO_PATTERNS, s));
      expect(first(ES_PATTERNS, s), s).toBeGreaterThanOrEqual(0);
      expect(translate(s, 'es'), s).not.toBe(s);
    }
  });

  it('translates the shear note in every language, with its exact key kept', () => {
    // The engine's exact note (no pattern): it was English in 19 locales until this entry.
    const note = "Shear deformation neglected (Euler\u2013Bernoulli): the bars' shear areas are nought, as the analysis options say.";
    for (const { id } of LANGUAGES.filter((l) => l.id !== 'en')) {
      expect(translate(note, id), id).not.toBe(note);
      expect(translate(note, id), id).not.toBeNull();
    }
  });

  // German, French, Danish, Italian, Polish, Portuguese and Lao: the same phrases and patterns as Romanian and Spanish.
  const others: [Lang, string, Language['dict'], Language['patterns']][] = [['de', 'German', DE, DE_PATTERNS], ['fr', 'French', FR, FR_PATTERNS], ['da', 'Danish', DA, DA_PATTERNS], ['it', 'Italian', IT, IT_PATTERNS], ['pl', 'Polish', PL, PL_PATTERNS], ['pt', 'Portuguese', PT, PT_PATTERNS], ['lo', 'Lao', LO, LO_PATTERNS], ['el', 'Greek', EL, EL_PATTERNS], ['sv', 'Swedish', SV, SV_PATTERNS], ['th', 'Thai', TH, TH_PATTERNS], ['ru', 'Russian', RU, RU_PATTERNS], ['uk', 'Ukrainian', UK, UK_PATTERNS], ['lt', 'Lithuanian', LT, LT_PATTERNS], ['zh', 'Chinese', ZH, ZH_PATTERNS], ['ja', 'Japanese', JA, JA_PATTERNS], ['he', 'Hebrew', HE, HE_PATTERNS], ['vi', 'Vietnamese', VI, VI_PATTERNS]];
  const ends = (s: string) => s.trim().match(/[…:.?]$/)?.[0] ?? '';
  for (const [lang, name, dict, patterns] of others) {
    it(`${name} has every phrase Romanian has, and no other, each ending as the English does`, () => {
      expect(Object.keys(RO).filter((k) => !(k in dict))).toEqual([]);
      expect(Object.keys(dict).filter((k) => !(k in RO))).toEqual([]);
      expect(Object.entries(dict).filter(([, v]) => !v.trim())).toEqual([]);
      // Chinese and Japanese end a phrase with its own marks (。：？……) and drops an abbreviation's full stop: its phrases are compared, not their endings.
      if (lang !== 'zh' && lang !== 'ja') expect(Object.entries(dict).filter(([k, v]) => ends(k) && ends(k) !== ends(v)).map(([k]) => k)).toEqual([]);
    });

    it(`${name} has the same patterns, each matching the same phrases and keeping their numbers`, () => {
      expect(patterns.map(([re]) => re.source)).toEqual(RO_PATTERNS.map(([re]) => re.source));
      for (const s of samples) {
        expect(first(patterns, s), s).toBe(first(RO_PATTERNS, s));
        // A pattern's phrase may read the same (French „Plan · …”), but it is never left untranslated.
        const out = translate(s, lang);
        expect(out, s).not.toBeNull();
        for (const num of s.match(/\d+(?:\.\d+)?/g) ?? []) expect(out, `${s} → ${out}`).toContain(num);
      }
      expect(translate('My own wall name', lang)).toBeNull();
      expect(translate(' Floor plans ', lang)).toMatch(/^ \S.*\S $/);
    });
  }

  it('says the game-like UX notices in Romanian, a tool\'s name translated too', () => {
    expect(translate('Tip: press WA to start Wall instantly.', 'ro')).toBe('Sfat: apasă WA ca să pornești Perete instant.');
    expect(translate('Camera bookmark 2 saved: Alt+2 jumps back to it.', 'ro')).toBe('Poziția de cameră 2 salvată: Alt+2 revine la ea.');
    expect(translate('4 issues', 'ro')).toBe('4 probleme');
  });

  it('put a pattern into Spanish with its numbers and names', () => {
    expect(translate('Fold the project browser (B)', 'es')).toBe('Plegar el navegador de proyectos (B)');
    expect(translate('Wall — Brick 250 · Floor', 'es')).toBe('Muro — Brick 250 · Losa');
    expect(translate('2 of 3 storeys', 'es')).toBe('2 de 3 plantas');
  });

  it('says a report is on its way, and where its replies will appear when one was asked for', () => {
    expect(translate('Thank you: report #12 is on its way.', 'ro')).toBe('Mulțumim: raportul #12 e pe drum.');
    expect(translate('Thank you: report #12 is on its way. Replies will appear in Help → Messages.', 'de')).toBe('Danke: Meldung #12 ist unterwegs. Antworten erscheinen unter Hilfe → Nachrichten.');
    expect(translate("The app's version and its last 3 error message(s) go with the report.", 'es')).toBe('La versión de la aplicación y sus últimos 3 mensajes de error acompañan al informe.');
  });

  it('translates the undo buttons\' tooltips with what they undo and their keys', () => {
    expect(translate('Undo (Ctrl+Z)', 'ro')).toBe('Anulează (Ctrl+Z)');
    expect(translate('Undo Move (Ctrl+Z)', 'ro')).toBe('Anulează Mută (Ctrl+Z)');
    expect(translate('Redo My wall (Ctrl+Y, Ctrl+Shift+Z)', 'ro')).toBe('Refă My wall (Ctrl+Y, Ctrl+Shift+Z)');
    expect(translate('Redo', 'ro')).toBe('Refă');
    expect(translate('Undo Move (Ctrl+Z)', 'es')).toBe('Deshacer Desplazar (Ctrl+Z)');
    expect(translate('Redo (Ctrl+Y)', 'es')).toBe('Rehacer (Ctrl+Y)');
  });
});

describe('labels the guide found in English', () => {
  const langs: Lang[] = ['ro', 'es', 'de', 'fr', 'da', 'it', 'pl', 'pt', 'lo'];
  const labels = [
    'Import DXF', 'Import DXF…', 'Link IFC…', 'IFC properties', 'Placed', "by the map's coordinates", 'As a link', 'Units', 'Units:',
    'Roof window', 'Dormer', 'Side', 'Hand', 'Reassign', 'Underlay', 'Execution', 'detach', 'Planning', 'Engineering', 'Assist',
    'Buildable volume', 'Sun study', 'Send the question', 'Ask Lapin', 'Your question…', 'Ask', 'Custom', 'Ends', 'Top and bottom',
    'Radiator', 'Wash basin', 'Layer', 'Architectural', 'Structural', 'hip', 'gable', 'halfhip', 'shed', 'mansard', 'barrel', 'flat',
    'Width: how wide one copy of the picture lies on the model', 'Height: how high one copy of the picture lies on the model',
    'Gantt', 'Critical path', 'Work calendar', 'Import MS Project…',
    'Add to task…', 'Elements without a task', 'Rule', 'Whole elements', 'Core (structure)', 'Finishes (layers but the core)', 'Add the selection', 'Rule from the selection',
    'Generate schedule…', 'Sequence', 'Durations', 'Productivity norms', 'Import norms…', "Use Lapin's indicative values", 'Elements linked', 'Durations from norms',
    'Kept as edited', 'Concrete frame', 'Load-bearing masonry', 'Steel hall', 'Site set-up', 'Struck after (working days)',
    'Simulate', '4D simulation', 'Stages sheet…', 'Gantt on sheet', 'Export video…', 'State at date', 'Under way', 'Being demolished', 'Formwork and scaffolding',
    'Cost', 'Price lists…', 'Map articles…', 'Estimate…', 'Import…', 'Use the indicative values', 'Bill of quantities (F3)', 'Object estimate (F2)', 'Place on sheet', 'Total with VAT',
  ];
  for (const lang of langs) {
    it(`are translated into ${lang}`, () => {
      expect(labels.filter((k) => translate(k, lang) == null)).toEqual([]);
    });
  }

  it('keep a phrase split by a name, and an exact phrase before a pattern', () => {
    expect(translate('Import DXF ·', 'de')).toBe('DXF importieren ·');
    expect(translate("Underlay: another level's plan beneath this one, faded, to snap to", 'es')).toMatch(/^Calco: la planta/);
  });
});

describe('a class name from the engine', () => {
  it('takes the class context, while the plain word keeps its panel meaning', async () => {
    await loadAllLanguages();
    // IfcBuildingElementProxy is a Studio "Solid"; a bay's sides are "Solid" as opposed to glazed (Pline).
    expect(translate('Solid', 'ro', 'class')).toBe('Solid');
    expect(translate('Solid', 'ro')).toBe('Pline');
    expect(translate('Bar', 'ro', 'class')).toBe('Bară de armătură');
    expect(translate('Bar', 'ro')).toBe('Mâna curentă');
    expect(translate('Solid', 'de', 'class')).toBe('Volumenkörper');
    expect(translate('Wall', 'ro', 'class')).toBe('Perete');
  });
});

describe('a word with two meanings', () => {
  it('takes its context first (data-i18n-ctx), else its common meaning', () => {
    expect(translate('Join', 'es')).toBe('Unir');
    expect(translate('Join', 'es', 'session')).toBe('Unirse');
    expect(translate('Join', 'de', 'session')).toBe('Beitreten');
    expect(translate('Join', 'fr', 'session')).toBe('Rejoindre');
    expect(translate('Join', 'da', 'session')).toBe('Deltag');
    expect(translate('Join', 'ro', 'session')).toBe('Intră');
    expect(translate('Layers', 'de', 'element')).toBe('Schichten');
    expect(translate('Layers', 'fr', 'element')).toBe('Couches');
    expect(translate('Layers', 'ro', 'element')).toBe('Straturi');
    expect(translate('Layers', 'fr')).toBe('Calques');
    expect(translate('Layer', 'fr', 'cad')).toBe('Calque');
    expect(translate('gable', 'de', 'edge')).toBe('Giebel');
    expect(translate('gable', 'de')).toBe('Satteldach');
    // A task's Part is a part of its elements, its Kinds their classes (elsewhere a piece, and kinds of view).
    expect(translate('Part', 'ro', 'task')).toBe('Parte');
    expect(translate('Part', 'ro')).toBe('Piesă');
    expect(translate('Kinds', 'es', 'task')).toBe('Clases');
    expect(translate('Kinds', 'es')).toBe('Clases de vista');
    // A date range's To (until) is not a move's To (towards).
    expect(translate('To', 'ro', 'period')).toBe('Până la');
    expect(translate('To', 'ro')).toBe('Către');
    // The estimate's row number (No.) is not a count of pieces; its measure is not the Measure tool.
    expect(translate('No.', 'ro', 'row')).toBe('Nr.');
    expect(translate('Measure', 'ro', 'cost')).toBe('Măsura');
    expect(translate('Measure', 'ro')).toBe('Măsoară');
    // A context with no phrase of its own falls back to the common one.
    expect(translate('Wall', 'es', 'session')).toBe('Muro');
  });

  it('Spanish tells the stair\'s Built as from its Construction tab', () => {
    expect(translate('Built as', 'es')).not.toBe(translate('Construction', 'es'));
  });
});

describe('a view\'s level of development (decision 404)', () => {
  it('names each level and what it adds in every language, the style\'s level too', async () => {
    const { LOD_HELP, LODS } = await import('../modules/core/viewStyles');
    for (const lang of ['ro', 'es', 'de', 'fr', 'da', 'it', 'pl', 'pt', 'lo', 'zh', 'el', 'sv', 'th', 'ru', 'uk', 'lt', 'ja', 'he', 'vi'] as Lang[]) {
      expect(translate(LOD_HELP, lang)).not.toBeNull();
      for (const [, label] of LODS) expect(translate(label, lang)).not.toBeNull();
    }
    expect(translate('as its style: LOD 350 · connections', 'ro')).toBe('ca stilul: LOD 350 · îmbinări');
  });
});

describe('the Script panel’s messages (decision 489, stage 3)', () => {
  const samples = [
    'Done in 0.12 s: one undo step.',
    'Python was not found on this computer. Install Python 3.11 or newer from python.org, or choose it in Preferences → Python.',
    'A script is editing the model: wait for it to finish, or stop it.',
    '„walls.py” came with the project „house.lapin”.',
  ];
  it('are translated in Romanian, German and Chinese', () => {
    for (const lang of ['ro', 'de', 'zh', 'el', 'sv', 'th', 'ru', 'uk', 'lt', 'ja', 'he', 'vi'] as Lang[]) {
      for (const s of samples) expect(translate(s, lang), `${lang}: ${s}`).not.toBeNull();
    }
    expect(translate('Done in 0.12 s: one undo step.', 'ro')).toContain('0.12');
  });
});

describe('the analysis refusing a bar without E (report #189)', () => {
  it('says where to give E in every language, the old message still translated', () => {
    const msg = "its material „Mystery” has no E (Young's modulus): add Young's modulus E (MPa) to „Mystery” in Manage → Materials → Data, or name its class in the material's name (C25/30, S355, C24); E = \"30000 kg\": left out";
    expect(translate(msg, 'ro')).toBe("materialul lui „Mystery” nu are E: adaugă Modul de elasticitate E (MPa) în Gestionare → Materiale → Date, sau scrie clasa lui în numele materialului (C25/30, S355, C24); E = \"30000 kg\": left out");
    for (const { id } of LANGUAGES.filter((l) => l.id !== 'en')) {
      expect(translate(msg, id), id).toContain('Mystery');
      expect(translate(msg, id), id).toContain('(MPa)');
      expect(translate("its material „Mystery” has no E", id), id).not.toBeNull();
      expect(translate("No fy: add Yield strength fy (MPa) in Manage → Materials → Data, or name its grade in the material's name (S235, S355): not checked.", id), id).not.toBeNull();
      expect(translate("No fck: add Compressive strength (MPa) in Manage → Materials → Data, or name its class in the material's name (C25/30): not checked.", id), id).not.toBeNull();
      expect(translate('Yield strength fy', id), id).not.toBeNull();
    }
  });
});

describe('the helper tables beside a dictionary (issue #156)', () => {
  // translate() reads a language's exported dictionary and its patterns only: a phrase put into a helper table after it stays English.
  const files = import.meta.glob('./*.ts', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;
  const languages = Object.entries(files).filter(([path]) => /^\.\/[a-z]{2}(?:-[A-Z]{2})?\.ts$/.test(path));
  it('are read for every language', () => {
    expect(languages.map(([path]) => path.slice(2, -3)).sort()).toEqual(LANGUAGES.filter((l) => l.id !== 'en').map((l) => l.id).sort());
  });
  for (const [path, source] of languages) {
    it(`${path.slice(2, -3)}: S5D_TAILS (LT5D_TAILS in Lithuanian) holds only the θ note's three endings`, () => {
      const block = /\nconst (?:S|LT)5D_TAILS\w*: Record<string, string> = \{\n([\s\S]*?)\n\};/.exec(source)?.[1];
      expect(block, path).toBeDefined();
      const keys = block!.split('\n').filter((l) => /^\s*['"]/.test(l)).map((l) => /^\s*(['"])((?:\\.|(?!\1).)*)\1/.exec(l)?.[2]);
      expect(keys).toEqual(['the seismic effects × 1/(1 − θ) there (or second order).', 'a second-order analysis is needed there.', 'above 0.3, not allowed: stiffen the structure.']);
    });
  }
  it('lets the phrases once kept there translate in every language', () => {
    for (const { id } of LANGUAGES.filter((l) => l.id !== 'en')) {
      for (const s of ['Open recent', 'Quick access', 'Reference documents', 'Speckle: Send…', 'Material key']) expect(translate(s, id), `${id}: ${s}`).not.toBeNull();
    }
  });
});

describe('a timber-frame header fitted to its core (report #150, decision 2122)', () => {
  it('says the fitted plies and the wide header in every language', () => {
    const fit = 'Window 1: 2 plies of 45 mm (90 mm) do not fit in the 89 mm core; laid as 1. Pick a narrower header section or fewer plies.';
    const wide = 'Window 1: the 115 mm header is wider than the 89 mm core. Pick a narrower header section.';
    for (const lang of ['ro', 'es', 'de', 'fr', 'da', 'it', 'pl', 'pt', 'lo', 'zh', 'el', 'sv', 'th', 'ru', 'uk', 'lt', 'ja', 'he', 'vi'] as Lang[]) {
      expect(translate(fit, lang)).toContain('Window 1');
      expect(translate(fit, lang)).toContain('89');
      expect(translate(wide, lang)).toContain('115');
      expect(translate('Pick a preset or type any W×D mm section (e.g. 38x184 mm)', lang)).toContain('38x184');
    }
    expect(translate(fit, 'ro')).toBe('Window 1: 2 straturi de 45 mm (90 mm) nu încap în miezul de 89 mm; s-au pus 1. Alege o secțiune de buiandrug mai îngustă sau mai puține straturi.');
  });
});

describe('the macOS menu bar\'s words (decision 3945)', () => {
  it('are in every language, Cut, Copy and Paste with the menu meaning', () => {
    expect(translate('Hide others', 'ro')).toBe('Ascunde celelalte');
    for (const l of ['da', 'de', 'el', 'es', 'fr', 'he', 'it', 'ja', 'lo', 'lt', 'pl', 'pt', 'pt-PT', 'ro', 'ru', 'sv', 'th', 'uk', 'vi', 'zh'] as const)
      for (const phrase of ['Services', 'Hide Lapin', 'Hide others', 'Quit Lapin', 'Use the macOS menu bar for the menus', "The macOS menu bar could not be set up; Lapin's menus stay in the window. You can try again in Preferences.", 'Zoom'])
        expect(translate(phrase, l), `${l}: ${phrase}`).not.toBeNull();
    for (const l of ['da', 'de', 'el', 'es', 'fr', 'he', 'it', 'ja', 'lo', 'lt', 'pl', 'pt', 'pt-PT', 'ro', 'ru', 'sv', 'th', 'uk', 'vi', 'zh'] as const)
      for (const word of ['Cut', 'Copy', 'Paste']) expect(translate(word, l, 'menu'), `${l}: ${word}`).not.toBeNull();
    expect(translate('Cut', 'ro', 'menu')).toBe('Taie');
    expect(translate('Cut', 'ro')).toBe('Tăietură');
  });
});

describe('the cover design\'s settings (EN 1992-1-1 4.4.1, issue #120)', () => {
  // Cover from, Execution control and Concrete quality control are selects in the Design values of the project row (ChecksSection.tsx);
  // the working life, aggregate and cmin,dur fields come from PROJECT_FIELDS, so a new field is read here as it is added.
  const selects = [
    'Cover from',
    "Where the concrete checks take the cover to the stirrups from: the Cover field above, or EN 1992-1-1 4.4.1's cnom = cmin + Δcdev worked out from the exposure class, the strength, the bar and the working life (rounded up to 5 mm; fire resistance is not read). The run's notes give the working",
    'Default (the Cover field)', 'The Cover field', 'The design (EN 1992-1-1 4.4.1)',
    'Execution control',
    'The execution control that sets the allowance for deviation Δcdev when the cover comes from the design (4.4.1.3): the recommended 10 mm normally, 5 mm in situ under a quality system that measures the cover, 0 for precast with accurate measurement where members out of tolerance are rejected; the concrete NDP profile can give other values',
    'Default (normal control)', 'Normal control', 'In situ, cover measured', 'Precast, measured, out-of-tolerance rejected',
    'Concrete quality control',
    "The concrete's quality control (EN 1992-1-1 Table 4.3N): special quality control of the production takes the structural class one lower",
    'Special control',
  ];
  const fields = PROJECT_FIELDS.filter((f) => ['workingLife', 'aggregate', 'coverDurability'].includes(f.key));

  it('reads its fields from the project\'s own list: the working life, the aggregate and cmin,dur', () => {
    expect(fields.map((f) => f.key)).toEqual(['workingLife', 'aggregate', 'coverDurability']);
  });

  it('puts the selects, their options and the three fields into every language', () => {
    for (const { id } of LANGUAGES.filter((l) => l.id !== 'en')) {
      // cmin,dur (mm) is a symbol and a unit, so its label stays as it is; its title is text.
      const phrases = [...selects, ...fields.flatMap((f) => (f.key === 'coverDurability' ? [f.title] : [f.label, f.title]))];
      for (const phrase of phrases) expect(translate(phrase, id), `${id}: ${phrase}`).not.toBeNull();
    }
  });

  it('translates the run\'s notes in every language, keeping every number and the exposure and structural class', () => {
    for (const { id } of LANGUAGES.filter((l) => l.id !== 'en')) {
      const derived = translate(COVER_NOTES.derived, id);
      expect(derived, `${id}: derived`).not.toBeNull();
      // The symbols stay as they are; the exposure class, structural class, strength and every length and year are the note's own.
      for (const kept of ['cmin,dur 25', 'XC2', 'S4', 'fck 25', '50', 'cmin,b 8', '16', 'cmin 25', 'Δcdev 10', 'cnom 35', '35'])
        expect(derived, `${id}: ${kept}`).toContain(kept);
      const given = translate(COVER_NOTES.given, id);
      expect(given, `${id}: given`).not.toBeNull();
      for (const kept of ['cmin,dur 20', 'cmin 20', 'Δcdev 5', 'cnom 25']) expect(given, `${id}: ${kept}`).toContain(kept);
      // The aggregate's allowance is said in the language of the note, with the 5 mm it adds and the 32 mm it starts over.
      const derivedAggregate = translate(COVER_NOTES.derivedAggregate, id);
      expect(derivedAggregate, `${id}: derived with aggregate`).not.toBeNull();
      expect(derivedAggregate, `${id}: derived with aggregate`).not.toBe(derived);
      for (const kept of ['cmin,b 13', 'cmin 25', 'cnom 35']) expect(derivedAggregate, `${id}: ${kept}`).toContain(kept);
      // 5 and 32 stand alone only in the clause, so finding them as whole numbers finds the clause.
      for (const alone of [5, 32]) expect(derivedAggregate, `${id}: ${alone}`).toMatch(new RegExp(`(^|[^\\d.])${alone}([^\\d]|$)`));
      const givenAggregate = translate(COVER_NOTES.givenAggregate, id);
      expect(givenAggregate, `${id}: given with aggregate`).not.toBeNull();
      expect(givenAggregate, `${id}: given with aggregate`).not.toBe(given);
      for (const kept of ['cmin,b 13', 'cmin 20', 'cnom 25']) expect(givenAggregate, `${id}: ${kept}`).toContain(kept);
      for (const alone of [32]) expect(givenAggregate, `${id}: ${alone}`).toMatch(new RegExp(`(^|[^\\d.])${alone}([^\\d]|$)`));
      const own = translate(COVER_NOTES.noOwnTable, id);
      expect(own, `${id}: own table`).toContain('Código Estructural, Anejo 19 (Spain)');
      expect(own, `${id}: own table`).toContain('30');
      expect(own, `${id}: own table`).toContain('coverDurability');
      expect(own, `${id}: own table`).not.toBe(COVER_NOTES.noOwnTable);
      const column = translate(COVER_NOTES.noColumn, id);
      expect(column, `${id}: column`).toContain('XA1');
      expect(column, `${id}: column`).toContain('30');
      expect(column, `${id}: column`).not.toBe(COVER_NOTES.noColumn);
    }
  });

  it('says the derived note in Romanian and German as the engineers there name the parts', () => {
    expect(translate(COVER_NOTES.derived, 'ro')).toBe('Acoperire (EN 1992-1-1 4.4.1): cmin,dur 25 mm (Tabelul 4.4N, XC2, clasa structurală S4 din Tabelul 4.3N: fck 25 MPa, 50 ani); cmin,b 8 mm (cea mai mare dintre bara de 16 mm minus etrierul de 8 mm și diametrul propriu al etrierului); cmin 25 mm; Δcdev 10 mm; cnom 35 mm, luată ca 35 mm până la etrieri (setarea de acoperire a proiectului nu se folosește). Rezistența la foc nu se citește.');
    expect(translate(COVER_NOTES.noColumn, 'de')).toBe('Betondeckung (EN 1992-1-1 4.4.1) nicht ermittelt: Tabelle 4.4N hat keine Spalte für XA1: cmin,dur angeben (coverDurability). Die Betondeckung des Projekts von 30 mm wird verwendet.');
  });

  it('says what the aggregate adds to cmin,b in Romanian and German', () => {
    expect(translate(COVER_NOTES.derivedAggregate, 'ro')).toBe('Acoperire (EN 1992-1-1 4.4.1): cmin,dur 25 mm (Tabelul 4.4N, XC2, clasa structurală S4 din Tabelul 4.3N: fck 25 MPa, 50 ani); cmin,b 13 mm (cea mai mare dintre bara de 16 mm minus etrierul de 8 mm și diametrul propriu al etrierului, plus 5 mm pentru un agregat peste 32 mm); cmin 25 mm; Δcdev 10 mm; cnom 35 mm, luată ca 35 mm până la etrieri (setarea de acoperire a proiectului nu se folosește). Rezistența la foc nu se citește.');
    expect(translate(COVER_NOTES.givenAggregate, 'de')).toContain('cmin,b 13 mm (der größere Wert aus dem Stab von 16 mm abzüglich seines Bügels von 8 mm und dem eigenen Durchmesser des Bügels, zuzüglich 5 mm für ein Größtkorn über 32 mm); cmin 20 mm');
  });

  it('says them in Romanian and Spanish as the engineers there name them', () => {
    expect(translate('Cover from', 'ro')).toBe('Sursa acoperirii');
    expect(translate('Special control', 'ro')).toBe('Control special');
    expect(translate('Working life (years)', 'ro')).toBe('Durata de viață (ani)');
    expect(translate('Cover from', 'es')).toBe('Origen del recubrimiento');
    expect(translate('Execution control', 'es')).toBe('Control de ejecución');
  });
});

describe('what the translator leaves alone', () => {
  const at = (...inside: string[]) => ({ closest: (sel: string) => (sel.split(',').map((x) => x.trim()).some((x) => inside.includes(x)) ? {} : null) });
  it('translates an HTML control in an SVG\'s foreignObject, not the SVG\'s own marks (forum topic 648)', async () => {
    const { skipsTranslation } = await import('./index');
    expect(skipsTranslation(at('svg'))).toBe(true);
    expect(skipsTranslation(at('svg', 'foreignObject'))).toBe(false);
    expect(skipsTranslation(at())).toBe(false);
    expect(skipsTranslation(at('textarea'))).toBe(true);
    expect(skipsTranslation(null)).toBe(false);
  });
});
