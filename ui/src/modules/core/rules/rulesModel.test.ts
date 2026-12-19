import { describe, expect, it } from 'vitest';
import {
  addNdpProfile, ndpProblem, ndpProfiles, removeNdpProfile, setNdpProfile,
  STEEL_NDP_SPEC, TIMBER_CLASS_SPEC, TIMBER_NDP_SPEC, addPackItem, packItemProblem, packItems, removePackItem, setPackItem,
  addBestPractice, addStairSet, addStep, addSteel, bestPracticeItems, bestPracticeProblem, parseDiameters, removeBestPractice, removeStairSet, removeStep, removeSteel,
  setBestPractice, setPitch, setStairValue, setStep, stairProblem, stepsProblem, findingsByModule, packReadFor,
} from './rulesModel';
import {
  addLoadSet, addSnowZone, languageFrom, loadSetProblem, removeLoadSet, removeSafetyClass, removeSnowZone, setLoadSet, setPsi, setSafetyClass, setSnowZone, sourcesFrom,
  type LoadSet, type LoadsSection,
} from './rulesModel';

describe('rule tables', () => {
  it('sets a stair value in one set only', () => {
    const s = { residential: { riserMax: 0.18 }, public: { riserMax: 0.16 } };
    expect(setStairValue(s, 'residential', 'riserMax', 0.19)).toEqual({ residential: { riserMax: 0.19 }, public: { riserMax: 0.16 } });
  });
  it('starts a set from another, and keeps Lapin\'s sets', () => {
    const s = { residential: { a: 1 } };
    expect(addStairSet(s, 'loft', 'residential')).toEqual({ residential: { a: 1 }, loft: { a: 1 } });
    expect(addStairSet(s, 'residential', 'residential')).toBeNull();
    expect(removeStairSet({ residential: {}, loft: {} }, 'loft')).toEqual({ residential: {} });
    expect(removeStairSet({ residential: {} }, 'residential')).toEqual({ residential: {} });
  });
  it('finds a least above a most', () => {
    expect(stairProblem({ riserMin: 0.2, riserMax: 0.18, treadMin: 0.2, treadMax: 0.3, stepMin: 0.5, stepMax: 0.7 })).toMatch(/riser/);
    expect(stairProblem({ riserMin: 0.1, riserMax: 0.18, treadMin: 0.2, treadMax: 0.3, stepMin: 0.5, stepMax: 0.7 })).toBeNull();
  });
  it('edits steps, the last having no "up to"', () => {
    const m = [{ upTo: 16, factor: 4 }, { factor: 7 }];
    expect(addStep(m, 4)).toEqual([{ upTo: 16, factor: 4 }, { upTo: 20, factor: 7 }, { factor: 7 }]);
    expect(removeStep([{ upTo: 16, factor: 4 }, { factor: 7 }], 1)).toEqual([{ factor: 4 }]);
    expect(setStep(m, 0, { factor: 5 })[0].factor).toBe(5);
    expect(stepsProblem([{ upTo: 20, factor: 4 }, { upTo: 10, factor: 4 }, { factor: 7 }], 'mandrel')).toMatch(/go up/);
    expect(stepsProblem(m, 'mandrel')).toBeNull();
  });
  it('reads diameters and keeps one steel at least', () => {
    expect(parseDiameters('12, 8 10;8')).toEqual([8, 10, 12]);
    expect(parseDiameters('2')).toBeNull();
    expect(addSteel(['B500'], ' PC52 ')).toEqual(['B500', 'PC52']);
    expect(addSteel(['B500'], 'B500')).toEqual(['B500']);
    expect(removeSteel({ steels: ['B500', 'PC52'], defaultSteel: 'B500' }, 'B500')).toEqual({ steels: ['PC52'], defaultSteel: 'PC52' });
    expect(removeSteel({ steels: ['B500'], defaultSteel: 'B500' }, 'B500')).toEqual({ steels: ['B500'], defaultSteel: 'B500' });
  });
  it('keeps a pitch within 0 and 89 and sorts findings', () => {
    expect(setPitch({ minPitch: { tile: 22 } }, 'tile', 95)).toEqual({ minPitch: { tile: 89 } });
    const f = findingsByModule([{ module: 'a', element: null, severity: 'info', message: 'i' }, { module: 'a', element: null, severity: 'warning', message: 'w' }]);
    expect(f[0][1].map((x) => x.severity)).toEqual(['warning', 'info']);
  });
});

describe('bolt grades', () => {
  it('adds, renames and removes grades, keeping one at least and no duplicates', async () => {
    const { addGrade, removeGrade, renameGrade } = await import('./rulesModel');
    expect(addGrade(['8.8'], ' A325 ')).toEqual(['8.8', 'A325']);
    expect(addGrade(['8.8'], '8.8')).toEqual(['8.8']);
    expect(renameGrade(['8.8', '10.9'], 1, 'A490')).toEqual(['8.8', 'A490']);
    expect(renameGrade(['8.8', '10.9'], 1, '8.8')).toEqual(['8.8', '10.9']);
    expect(removeGrade(['8.8'], 0)).toEqual(['8.8']);
    expect(removeGrade(['8.8', '10.9'], 0)).toEqual(['10.9']);
  });
});

describe('loads in a rule pack (N1)', () => {
  const en: LoadSet = {
    label: 'EN 1990 Annex A1, recommended values', gammaGSup: 1.35, gammaGInf: 1, gammaQ: 1.5, expression: '6.10', xi: 0.85,
    psi: { A: { '0': 0.7, '1': 0.5, '2': 0.3 }, snow: { '0': 0.5, '1': 0.2, '2': 0 } }, snowPsi: [], safetyClasses: {},
  };
  const loads: LoadsSection = { sets: { en, cr0: { ...en, label: 'CR 0-2012' } }, imposed: { A: 2 } };

  it('starts a set of one\'s own from another and keeps Lapin\'s', () => {
    const next = addLoadSet(loads, 'se', 'en')!;
    expect(next.sets.se).toEqual({ ...en, label: 'se' });
    expect(addLoadSet(loads, 'en', 'en')).toBeNull();
    expect(addLoadSet(loads, ' ', 'en')).toBeNull();
    expect(Object.keys(removeLoadSet(next, 'se').sets)).toEqual(['en', 'cr0']);
    expect(removeLoadSet(next, 'en')).toBe(next);
  });
  it('changes one value of one set', () => {
    const next = setLoadSet(loads, 'cr0', { gammaQ: 1.4 });
    expect(next.sets.cr0!.gammaQ).toBe(1.4);
    expect(next.sets.en!.gammaQ).toBe(1.5);
    expect(setPsi(en, 'A', 2, 0.6).psi.A).toEqual({ '0': 0.7, '1': 0.5, '2': 0.6 });
  });
  it('gives γd by safety class and refuses one out of range', () => {
    const s = setSafetyClass(en, '2', 0.91)!;
    expect(s.safetyClasses).toEqual({ '2': 0.91 });
    expect(setSafetyClass(en, '2', 3)).toBeNull();
    expect(setSafetyClass(en, '', 1)).toBeNull();
    expect(removeSafetyClass(s, '2').safetyClasses).toEqual({});
  });
  it('adds snow zones in order and finds two from the same s0,k', () => {
    const one = addSnowZone(en);
    expect(one.snowPsi).toEqual([{ from: 0, psi: { '0': 0.5, '1': 0.2, '2': 0 } }]);
    const two = addSnowZone(one);
    expect(two.snowPsi.map((z) => z.from)).toEqual([0, 1]);
    expect(loadSetProblem(two)).toBeNull();
    expect(loadSetProblem(setSnowZone(two, 1, { from: 0 }))).toMatch(/same s0,k/);
    expect(setSnowZone(two, 1, { psi: { '0': 0.7, '1': 0.4, '2': 0.2 } }).snowPsi[1]!.psi['0']).toBe(0.7);
    expect(removeSnowZone(two, 0).snowPsi).toHaveLength(1);
    expect(loadSetProblem({ ...en, gammaQ: 5 })).toMatch(/γQ/);
    expect(loadSetProblem(setPsi(en, 'A', 0, 1.2))).toMatch(/ψ0/);
  });
  it('reads the pack\'s sources one a line and its language as a code', () => {
    expect(sourcesFrom('Boverket\n\n  A link  \n')).toEqual(['Boverket', 'A link']);
    expect(languageFrom('sv')).toBe('sv');
    expect(languageFrom(' ')).toBe('');
    expect(languageFrom('Swedish')).toBeNull();
  });
});

import {
  ACCESS_LIMITS, addRegion, checksAccessibility, functionsFrom, mergeRegions, parseRegions, qbFromVb0, regionProblem, regionsProblem, removeRegion, setAccessLimit, setRegion,
  type AccessibilitySection, type ClimateSection,
} from './rulesModel';

describe('climate regions (N2)', () => {
  const c: ClimateSection = { regionLabel: 'Kommun', regions: [{ name: 'Kiruna', sk: 5.5, vb0: 22 }] };
  it('works out qb from vb,0 as the engine does', () => {
    expect(qbFromVb0(22)).toBe(0.3025);
    expect(qbFromVb0(0)).toBe(0);
  });
  it('adds, changes and removes regions, each name once', () => {
    const a = addRegion(c, ' Malmö ')!;
    expect(a.regions.map((r) => r.name)).toEqual(['Kiruna', 'Malmö']);
    expect(addRegion(c, 'kiruna')).toBeNull();
    expect(addRegion(c, '')).toBeNull();
    expect(setRegion(a, 1, { sk: 1, vb0: 26 }).regions[1]).toEqual({ name: 'Malmö', sk: 1, vb0: 26 });
    expect(setRegion(c, 0, { vb0: null }).regions[0]).toEqual({ name: 'Kiruna', sk: 5.5 });
    expect(removeRegion(a, 0).regions.map((r) => r.name)).toEqual(['Malmö']);
  });
  it('finds what the engine would refuse', () => {
    expect(regionProblem({ name: 'A', sk: 25 })).toMatch(/sk/);
    expect(regionProblem({ name: 'A', vb0: 22, qb: 0.4 })).toMatch(/not both/);
    expect(regionProblem({ name: 'A' })).toMatch(/gives/);
    expect(regionProblem({ name: 'A', qb: 0.4 })).toBeNull();
    expect(regionsProblem({ regionLabel: 'R', regions: [{ name: 'A', sk: 1 }, { name: 'a', sk: 2 }] })).toMatch(/twice/);
    expect(regionsProblem(c)).toBeNull();
  });
  it('reads regions pasted from a table, a header left out, a decimal comma read', () => {
    const r = parseRegions('Kommun\tsk\tvb0\nKiruna\t5,5\t22\nMalmö;1.0;26;coast\nGotland;2\n');
    expect(r.problem).toBeNull();
    expect(r.regions).toEqual([{ name: 'Kiruna', sk: 5.5, vb0: 22 }, { name: 'Malmö', sk: 1, vb0: 26, note: 'coast' }, { name: 'Gotland', sk: 2 }]);
    expect(parseRegions('Kiruna\t5.5\t22\nUmeå\tlots\t24').problem).toMatch(/line 2/);
    expect(parseRegions('Kiruna\t25\t22').problem).toMatch(/sk/);
    const merged = mergeRegions(c, r.regions);
    expect(merged.regions.map((x) => x.name)).toEqual(['Kiruna', 'Malmö', 'Gotland']);
    expect(merged.regions[0]!.sk).toBe(5.5);
  });
});

describe('accessibility (N3)', () => {
  const none: AccessibilitySection = { doorClearWidth: null, corridorWidth: null, turningDiameter: null, checkRamps: false, corridorFunctions: ['Circulation'], turningFunctions: ['Bath'] };
  it('checks nothing by default, and a limit within its range', () => {
    expect(checksAccessibility(none)).toBe(false);
    const a = setAccessLimit(none, 'doorClearWidth', 0.8)!;
    expect(a.doorClearWidth).toBe(0.8);
    expect(checksAccessibility(a)).toBe(true);
    expect(setAccessLimit(none, 'turningDiameter', 5)).toBeNull();
    expect(setAccessLimit(a, 'doorClearWidth', null)!.doorClearWidth).toBeNull();
    expect(checksAccessibility({ ...none, checkRamps: true })).toBe(true);
    expect(ACCESS_LIMITS.map((l) => l.key)).toEqual(['doorClearWidth', 'corridorWidth', 'turningDiameter']);
  });
  it('reads room functions typed as a list', () => {
    expect(functionsFrom('Bath, WC; bath\nBedroom ,')).toEqual(['Bath', 'WC', 'Bedroom']);
    expect(functionsFrom('')).toEqual([]);
  });
});

describe('best practices (docs/plan-fem.md §12.12)', () => {
  it('starts none and adds the lever arm at the user\'s 0.95 d, once per measure', () => {
    expect(bestPracticeItems({})).toEqual([]);
    const one = addBestPractice({});
    expect(one).toEqual({ items: [{ key: 'concrete.leverArm', limit: 0.95 }] });
    expect(addBestPractice(one)).toEqual(one);
    expect(removeBestPractice(one, 'concrete.leverArm')).toEqual({ items: [] });
  });
  it('says which limit the engine would refuse before sending it', () => {
    const one = addBestPractice({});
    expect(bestPracticeProblem(one)).toBeNull();
    expect(bestPracticeProblem(setBestPractice(one, 'concrete.leverArm', { limit: 1.2 }))).toContain('between 0.5 and 1');
    expect(bestPracticeProblem({ items: [{ key: 'concrete.span', limit: 0.95 }] })).toContain('cannot measure');
  });
});

describe('concrete NDP profiles (docs/plan-fem.md §12.13)', () => {
  it('adds a profile with a free name, and reads its place, name and cap', () => {
    const one = addNdpProfile({});
    expect(ndpProfiles(one)).toEqual([{ name: 'office', label: '', values: {} }]);
    expect(ndpProfiles(addNdpProfile(one)).map((p) => p.name)).toEqual(['office', 'office 2']);
    const named = setNdpProfile(one, 0, { name: 'es', values: { leverArmMax: 0.95 } });
    expect(ndpProfiles(named)).toEqual([{ name: 'es', label: '', values: { leverArmMax: 0.95 } }]);
    expect(removeNdpProfile(named, 0)).toEqual({ profiles: [] });
  });
  it('says which profile the engine would refuse before sending it', () => {
    const one = setNdpProfile(addNdpProfile({}), 0, { name: 'es' });
    expect(ndpProblem(one)).toBeNull();
    expect(ndpProblem(setNdpProfile(one, 0, { name: '' }))).toContain('needs a name');
    expect(ndpProblem(setNdpProfile(one, 0, { name: 'recommended' }))).toContain("Lapin's own");
    expect(ndpProblem(setNdpProfile(one, 0, { name: 'x'.repeat(41) }))).toContain('at most 40');
    // A name with spaces round it is the same name: the next free one is office 2, not a duplicate office.
    expect(ndpProfiles(addNdpProfile({ profiles: [{ name: 'office ', values: {} }] })).map((p) => p.name)).toEqual(['office ', 'office 2']);
    expect(ndpProblem(setNdpProfile(one, 0, { values: { leverArmMax: 1.2 } }))).toContain('between 0.5 and 1');
    expect(ndpProblem({ profiles: [{ name: 'es' }, { name: 'ES' }] })).toContain('used twice');
  });
});

/**
 * Issue #185: a project's NDP profiles depend on the pack in use, so the Rules dialog must never draw one pack's values beside
 * another pack's identity while the picked pack is still on its way from the engine.
 */
describe('the pack the editors read', () => {
  it('is the one read for the pack on show, and none while another arrives', () => {
    const a = { sections: { concreteNdps: { profiles: [{ name: 'es' }] } } };
    const b = { sections: { concreteNdps: { profiles: [{ name: 'de' }] } } };
    expect(packReadFor(null, 'a')).toBeNull();
    expect(packReadFor({ id: 'a', pack: a }, 'a')).toBe(a);
    expect(packReadFor({ id: 'a', pack: a }, 'b')).toBeNull();
    expect(packReadFor({ id: 'a', pack: a }, null)).toBeNull();
    expect(packReadFor({ id: 'b', pack: b }, 'b')).toBe(b);
  });
});

describe('national packs: the stack, notation and listed combinations (docs/plan-national-packs.md P1, P3, P4)', () => {
  it('moves a pack in the stack, bottom to top, and puts one on top', async () => {
    const { moveInStack, onTopOfStack } = await import('./rulesModel');
    expect(moveInStack(['a', 'b', 'c'], 'a', 1)).toEqual(['b', 'a', 'c']);
    expect(moveInStack(['a', 'b', 'c'], 'c', 1)).toEqual(['a', 'b', 'c']);
    expect(moveInStack(['a', 'b', 'c'], 'b', -1)).toEqual(['b', 'a', 'c']);
    expect(onTopOfStack(['a', 'b'], 'a')).toEqual(['b', 'a']);
    expect(onTopOfStack(['a'], 'x')).toEqual(['a', 'x']);
  });

  it('says where each value comes from', async () => {
    const { originRows } = await import('./rulesModel');
    const rows = originRows({
      stack: [{ id: 'builtin:rules:ro', name: 'Lapin', builtin: true }, { id: 'c', name: 'Country', builtin: false }, { id: 'o', name: 'Office', builtin: false }],
      sections: { stairs: { residential: { riserMax: 0.18, treadMin: 0.25, treadMax: 0.32 } } },
      from: { stairs: { 'residential.riserMax': 'o', 'residential.treadMin': 'c', 'residential.treadMax': 'builtin:rules:ro' } },
    }, 'stairs');
    expect(rows).toEqual([
      { path: 'residential.riserMax', value: '0.18', pack: 'Office', builtin: false },
      { path: 'residential.treadMin', value: '0.25', pack: 'Country', builtin: false },
      { path: 'residential.treadMax', value: '0.32', pack: 'Lapin', builtin: true },
    ]);
  });

  it('lists a pack\'s notation', async () => {
    const { notationRows } = await import('./rulesModel');
    expect(notationRows({ rebar: { preset: 'uk', values: { symbol: 'DB', count: '{count}-' } } })).toEqual([
      { domain: 'rebar', key: 'preset', value: 'uk' }, { domain: 'rebar', key: 'symbol', value: 'DB' }, { domain: 'rebar', key: 'count', value: '{count}-' },
    ]);
    expect(notationRows(undefined)).toEqual([]);
  });

  it('edits a pack\'s notation: a preset, a text, a text taken back, a domain left out when empty', async () => {
    const { setPackNotation } = await import('./rulesModel');
    const a = setPackNotation(undefined, 'rebar', { preset: 'uk' });
    expect(a).toEqual({ rebar: { preset: 'uk' } });
    const b = setPackNotation(a, 'rebar', { key: 'diameter', text: "{= if(steel == 'SR24', 'RB', 'DB')}{d}" });
    expect(b).toEqual({ rebar: { preset: 'uk', values: { diameter: "{= if(steel == 'SR24', 'RB', 'DB')}{d}" } } });
    // The section it came from is not changed.
    expect(a).toEqual({ rebar: { preset: 'uk' } });
    const c = setPackNotation(b, 'levels', { key: 'symbol', text: '+' });
    expect(Object.keys(c)).toEqual(['rebar', 'levels']);
    expect(setPackNotation(c, 'rebar', { preset: null })).toEqual({ rebar: { values: { diameter: "{= if(steel == 'SR24', 'RB', 'DB')}{d}" } }, levels: { values: { symbol: '+' } } });
    // An empty text takes it back; a domain with nothing left goes.
    expect(setPackNotation(setPackNotation(c, 'rebar', { key: 'diameter', text: '' }), 'rebar', { preset: null })).toEqual({ levels: { values: { symbol: '+' } } });
    expect(setPackNotation(c, 'rebar', { reset: true })).toEqual({ levels: { values: { symbol: '+' } } });
  });

  it('names the tokens a pack\'s text gives that its key does not read', async () => {
    const { unreadTokens } = await import('./rulesModel');
    expect(unreadTokens('{symbol}{d} ({steel})', ['symbol', 'd', 'steel'], ['symbol'])).toEqual([]);
    expect(unreadTokens('{count}-{d}', ['count'], ['symbol'])).toEqual(['d']);
    expect(unreadTokens("{= if(steel == 'SR24', 'RB', 'DB')}{d}{x}{x}", ['d'], [])).toEqual(['x']);
  });

  it('writes listed combinations as lines and reads them back', async () => {
    const { formatCombinations, parseCombinations } = await import('./rulesModel');
    const list = [{ name: '1.5(DL+LL)', factors: { G: 1.5, Q: 1.5 } }, { name: 'DL+LL', kind: 'sls-characteristic', factors: { G: 1, Q: 1 } }, { name: '1.2(DL+LL+WL)', factors: { G: 1.2, Q: 1.2, W: 1.2 } }];
    const text = formatCombinations(list);
    expect(text).toBe('1.5(DL+LL) | G=1.5 Q=1.5\nDL+LL | sls-characteristic | G=1 Q=1\n1.2(DL+LL+WL) | G=1.2 Q=1.2 W=1.2');
    expect(parseCombinations(text)).toEqual({ list });
    expect(parseCombinations('\n  \n')).toEqual({ list: [] });
    expect(parseCombinations('x | G=1.5, Q = 1.5')).toEqual({ list: [{ name: 'x', factors: { G: 1.5, Q: 1.5 } }] });
    expect('error' in parseCombinations('x | wsd | G=1')).toBe(true);
    expect('error' in parseCombinations('x | E=1.5')).toBe(true);
    expect('error' in parseCombinations('x')).toBe(true);
    expect('error' in parseCombinations('x | G=1.5 and more')).toBe(true);
  });
});

describe('a steel\'s own symbol, fyk and ductility (docs/plan-national-packs.md P2, P6)', () => {
  it('sets, clears and removes a steel\'s info, leaving no entry for a steel that says nothing', async () => {
    const { setSteelInfo, removeSteel } = await import('./rulesModel');
    const rebar = { steels: ['SR24', 'SD40'], defaultSteel: 'SD40' };
    const a = setSteelInfo(rebar, 'SR24', { symbol: ' RB ', fyk: 240 });
    expect(a.steelInfo).toEqual({ SR24: { symbol: 'RB', fyk: 240 } });
    const b = setSteelInfo(a, 'SD40', { symbol: 'DB' });
    expect(b.steelInfo).toEqual({ SR24: { symbol: 'RB', fyk: 240 }, SD40: { symbol: 'DB' } });
    const c = setSteelInfo(b, 'SD40', { symbol: '' });
    expect(c.steelInfo).toEqual({ SR24: { symbol: 'RB', fyk: 240 } });
    const d = removeSteel(c, 'SR24');
    expect(d.steelInfo).toBeUndefined();
    expect(d.steels).toEqual(['SD40']);
    expect(setSteelInfo(rebar, 'SD40', { fyk: null }).steelInfo).toBeUndefined();
  });
});

describe('steel and timber NDP profiles, timber classes (decisions 1410, 1411)', () => {
  it('adds a profile with a free name, sets and clears a value, and removes it', () => {
    const one = addPackItem({}, STEEL_NDP_SPEC);
    expect(packItems(one, STEEL_NDP_SPEC)).toEqual([{ name: 'office', label: '', values: {} }]);
    expect(packItems(addPackItem(one, STEEL_NDP_SPEC), STEEL_NDP_SPEC).map((p) => p.name)).toEqual(['office', 'office 2']);
    const set = setPackItem(one, STEEL_NDP_SPEC, 0, { value: ['gammaM1', 1.1] });
    expect(packItems(set, STEEL_NDP_SPEC)[0].values).toEqual({ gammaM1: 1.1 });
    expect(packItems(setPackItem(set, STEEL_NDP_SPEC, 0, { value: ['gammaM1', null] }), STEEL_NDP_SPEC)[0].values).toEqual({});
    expect(removePackItem(set, STEEL_NDP_SPEC, 0)).toEqual({ profiles: [] });
  });
  it('says what the engine would refuse before sending it', () => {
    const one = addPackItem({}, TIMBER_NDP_SPEC);
    expect(packItemProblem(one, TIMBER_NDP_SPEC)).toBeNull();
    expect(packItemProblem(setPackItem(one, TIMBER_NDP_SPEC, 0, { name: 'recommended' }), TIMBER_NDP_SPEC)).toContain("Lapin's own");
    expect(packItemProblem(setPackItem(one, TIMBER_NDP_SPEC, 0, { value: ['kcr', 0.1] }), TIMBER_NDP_SPEC)).toContain('between 0.3 and 1');
    expect(packItemProblem(setPackItem(one, STEEL_NDP_SPEC, 0, { value: ['lambdaLt0', 0.5] }), STEEL_NDP_SPEC)).toContain('between 0.2 and 0.4');
    expect(packItemProblem({ profiles: [{ name: 'a' }, { name: 'A' }] }, TIMBER_NDP_SPEC)).toContain('used twice');
  });
  it('starts a timber class as C24 and wants every value of a class Lapin does not ship', () => {
    const one = addPackItem({}, TIMBER_CLASS_SPEC);
    expect(packItems(one, TIMBER_CLASS_SPEC)[0]).toMatchObject({ name: 'class', values: { fmk: 24, e005: 7400, glulam: false } });
    expect(packItemProblem(one, TIMBER_CLASS_SPEC)).toBeNull();
    const cleared = setPackItem(one, TIMBER_CLASS_SPEC, 0, { value: ['fvk', null] });
    expect(packItemProblem(cleared, TIMBER_CLASS_SPEC)).toContain('fv,k missing');
    // A class of Lapin's name takes Lapin's values for those left out.
    expect(packItemProblem({ classes: [{ name: 'C24', values: { fmk: 22 } }] }, TIMBER_CLASS_SPEC)).toBeNull();
    expect(packItemProblem({ classes: [{ name: 'C24', values: { fmk: 500 } }] }, TIMBER_CLASS_SPEC)).toContain('between 5 and 80');
  });
});
