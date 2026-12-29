import { describe, expect, it } from 'vitest';
import {
  barReinforcementText, checksOf, filterRows, footingReinforcementText, formatArea, formatLength, lengthAxisText, lengthSource, lengthsTitle, formatUtilisation, groupBySource, ownDesign, parseDesignValue, parseFireResistance, parseRibValue, practicesFor, practiceScopeLines, practiceText, practiceVerdict, PROJECT_FIELDS, projectText, projectValue, standardsFor, standardsLine, storeysOf, summary, parseJointWidth,
  surfaceRows, utilisationBySource, utilisationColour, valuesText, wallRows, wallSums,
  type CheckedDto, type ChecksDto, type SurfaceCheckedDto, type WallStoreyDto,
} from './checks';

const gov = (u: number, name = 'Bending', clause = 'EN 1993-1-1 6.2.5') => ({ key: 'b', name, clause, combination: 'c1', combinationName: 'ULS 1', utilisation: u });
const member = (id: string, sourceId: string, u: number | null, extra: Partial<CheckedDto> = {}): CheckedDto => ({
  id, sourceId, name: `M ${sourceId}`, material: 'steel', grade: 'S275', kind: 'beam', storeyId: 's1', utilisation: u, ok: u === null || u <= 1, done: u !== null, governing: u === null ? null : gov(u), ...extra,
});

describe('the utilisation as text and colour', () => {
  it('writes two decimals, a dash for nothing, and caps the absurd', () => {
    expect(formatUtilisation(0.847)).toBe('0.85');
    expect(formatUtilisation(1.2)).toBe('1.20');
    expect(formatUtilisation(null)).toBe('–');
    expect(formatUtilisation(Number.NaN)).toBe('–');
    expect(formatUtilisation(120)).toBe('>10');
  });
  it('goes from green at 0 toward orange at 1, red over 1, grey unchecked', () => {
    expect(utilisationColour(0)).toBe('hsl(120, 70%, 42%)');
    expect(utilisationColour(1)).toBe('hsl(35, 70%, 42%)');
    expect(utilisationColour(0.5)).toBe('hsl(78, 70%, 42%)');
    expect(utilisationColour(1.0001)).toBe('#d9202c');
    expect(utilisationColour(null)).toBe('#9aa0a6');
    expect(utilisationColour(-0.2)).toBe('hsl(120, 70%, 42%)');
  });
});

describe('the members by element', () => {
  it('takes the worst piece of an element and counts the pieces', () => {
    const rows = groupBySource([member('a#1', 'a', 0.4), member('a#2', 'a', 0.9, { governing: gov(0.9, 'Shear', '6.2.6') }), member('b#1', 'b', 1.2), member('c#1', 'c', null)]);
    expect(rows.map((r) => [r.sourceId, r.utilisation, r.pieces])).toEqual([['b', 1.2, 1], ['a', 0.9, 2], ['c', null, 1]]);
    expect(rows[1]!.governing?.name).toBe('Shear');
    expect(rows[2]!.governing).toBeNull();
  });
  it('is not ok when any piece is not', () => {
    const rows = groupBySource([member('a#1', 'a', 0.4), member('a#2', 'a', 1.3)]);
    expect(rows[0]!.ok).toBe(false);
  });
  it('filters by material and storey, and lists the storeys', () => {
    const rows = groupBySource([member('a#1', 'a', 0.4), member('b#1', 'b', 0.5, { material: 'timber', storeyId: 's2' })]);
    expect(filterRows(rows, 'timber', '').map((r) => r.sourceId)).toEqual(['b']);
    expect(filterRows(rows, '', 's1').map((r) => r.sourceId)).toEqual(['a']);
    expect(filterRows(rows, '', '')).toHaveLength(2);
    expect(storeysOf(rows, new Map([['s1', 'Ground']]))).toEqual([{ id: 's2', name: 's2' }, { id: 's1', name: 'Ground' }]);
  });
  it('counts the checked, the failing and the worst', () => {
    expect(summary([{ utilisation: 0.5 }, { utilisation: 1.1 }, { utilisation: null }])).toEqual({ checked: 2, over: 1, worst: 1.1 });
    expect(summary([])).toEqual({ checked: 0, over: 0, worst: null });
  });
  it('gives each element its worst utilisation for the colours, slabs and walls too', () => {
    const c: ChecksDto = { ok: true, indicative: true, members: [member('a#1', 'a', 0.3), member('a#2', 'a', 0.7)], surfaces: [{ ...member('s#1', 's', null) } as SurfaceCheckedDto], walls: [member('w#1', 'w', 1.4, { material: 'masonry' })], notes: [] };
    const by = utilisationBySource(c);
    expect(by.get('a')).toBe(0.7);
    expect(by.get('s')).toBeNull();
    expect(by.get('w')).toBe(1.4);
  });
});

describe('a column in two pieces, one with no axial check', () => {
  // Intent: a passing piece must not stand for a column whose other piece was not verified (the review of pull request 351).
  // analysis.checks' readings for the column of EffectiveLengthTests.A_column_split_in_two_…: a stub beam splits it 1.5 m down,
  // its top is released and it is unbraced; the second set has 3000 kN on its head.
  const piece = (n: 1 | 2, utilisation: number, done: boolean, used: number | null, how: string, kL: number): CheckedDto => {
    const axis = { used, source: 'restraints', how: `unbraced, EN 1992-1-1 5.8.3.2(3) eq. 5.16: ${how}`, kL, alpha: null, alphaCr: null, mode: null };
    return {
      id: `column#${n}`, sourceId: 'column', name: 'C30x30', material: 'concrete', grade: 'C25/30', kind: 'column', storeyId: 'ground', utilisation, ok: utilisation <= 1, done,
      governing: { key: 'concrete.column', name: 'Axial force and biaxial bending', clause: 'SR EN 1992-1-1 5.8.3.2, 5.8.8, 6.1, 5.39, 9.5.2', combination: 'uls/permanent', combinationName: '1.35 G1', utilisation },
      lengths: { fromAlpha: false, informative: false, y: axis, z: axis }, standard: 'SR EN 1992-1-1',
    };
  };
  const lower = piece(1, 0.05, true, 2.727, 'k1 = 0.10, k2 = ∞', 1.062);
  const upper = piece(2, 0, false, null, 'k1 = ∞, k2 = ∞', 1.65);
  const checks = (members: CheckedDto[]): ChecksDto => ({ ok: true, indicative: true, members, surfaces: [], walls: [], footings: [], notes: [] });

  it('leaves the element with no utilisation in its row and its colour, showing the piece that was not verified', () => {
    for (const members of [[lower, upper], [upper, lower]]) {
      const rows = groupBySource(members);
      expect(rows.map((r) => [r.sourceId, r.pieces, r.utilisation])).toEqual([['column', 2, null]]);
      expect(rows[0]!.lengths?.y.used).toBeNull();
      expect(summary(rows)).toEqual({ checked: 0, over: 0, worst: null });
      expect(utilisationBySource(checks(members)).get('column')).toBeNull();
    }
  });
  it('tells a piece that fails before the one not verified', () => {
    const failing = piece(1, 99, true, 2.727, 'k1 = 0.10, k2 = ∞', 1.062);
    // analysis.checks rounds a utilisation to four decimals and takes ok from the unrounded one: 1.00003 arrives as 1, not ok.
    const barely: CheckedDto = { ...failing, utilisation: 1, ok: false };
    for (const [over, u] of [[failing, 99], [barely, 1]] as const)
      for (const members of [[over, upper], [upper, over]]) {
        expect(groupBySource(members)[0]!.utilisation).toBe(u);
        expect(utilisationBySource(checks(members)).get('column')).toBe(u);
      }
  });
});

describe('the footings (EN 1992-1-1 9.8.2)', () => {
  const footing = (id: string, u: number, extra: Partial<CheckedDto> = {}): CheckedDto => member(id, id, u, { material: 'concrete', kind: 'pad', ...extra });
  it('gives a footing its utilisation for the colours beside the bars and slabs', () => {
    const c: ChecksDto = { ok: true, indicative: true, members: [member('a#1', 'a', 0.3)], surfaces: [], walls: [], footings: [footing('f', 0.97)], notes: [] };
    expect(utilisationBySource(c).get('f')).toBe(0.97);
    // An older engine lists no footings.
    expect(utilisationBySource({ ...c, footings: undefined }).has('f')).toBe(false);
  });
  it('leaves a footing that was not verified with no utilisation in its row, beside the ones that were', () => {
    // Intent: a footing with a check left undone is not a checked footing (the review of the footing pull request).
    const rows = groupBySource([footing('a', 0.4), footing('b', 1.2, { done: false, ok: false }), footing('c', 0.9)]);
    expect(rows.map((r) => [r.sourceId, r.utilisation])).toEqual([['c', 0.9], ['a', 0.4], ['b', null]]);
    // The headline counts the ones read: two, none over 1, the worst 0.9.
    expect(summary(rows)).toEqual({ checked: 2, over: 0, worst: 0.9 });
  });
  it('gives no answer of another element while this one\'s is on its way', () => {
    const answer = { id: 'pad-A', indicative: true, members: [], surfaces: [], walls: [], footings: [] };
    const held = { id: 'pad-A', data: answer, asked: true };
    expect(checksOf(held, 'pad-A')).toEqual({ data: answer, asked: true });
    expect(checksOf(held, 'pad-B')).toEqual({ data: null, asked: false });
  });
  it('lists a pad\'s whole bars each way and a strip\'s across it, the strip having none along', () => {
    const r = { asL: 19.633, asB: 21.4, barsL: 10, barsB: 11 };
    expect(footingReinforcementText(r, 'pad')).toEqual([
      { label: 'Bottom bars (L)', title: 'Bottom bars along the length (L)', value: '10 bars · 19.6 cm² required' },
      { label: 'Bottom bars (B)', title: 'Bottom bars along the width (B)', value: '11 bars · 21.4 cm² required' },
    ]);
    expect(footingReinforcementText({ asL: 0, asB: 4.482, barsL: 0, barsB: 4 }, 'strip')).toEqual([
      { label: 'Bottom bars', title: 'Bottom bars across the strip (per metre)', value: '4 bars/m · 4.48 cm²/m required' },
    ]);
  });
  it('has its own cover among the project\'s design values, typed in mm and kept in m', () => {
    const f = PROJECT_FIELDS.find((x) => x.key === 'footingCover')!;
    expect(projectText(0.07, f.scale)).toBe('70');
    expect(projectValue('70', f.scale)).toBe(0.07);
  });
  it('has the cover design\'s values among the project\'s: the aggregate and cmin,dur in mm kept in m, the working life in years', () => {
    const f = (key: string) => PROJECT_FIELDS.find((x) => x.key === key)!;
    expect(projectValue('32', f('aggregate').scale)).toBe(0.032);
    expect(projectValue('25', f('coverDurability').scale)).toBe(0.025);
    expect(projectText(0.025, f('coverDurability').scale)).toBe('25');
    expect(projectValue('100', f('workingLife').scale)).toBe(100);
  });

  it('has the fire resistance R among the project\'s design values, typed in minutes as they are kept, and in a bar\'s own', () => {
    const f = PROJECT_FIELDS.find((x) => x.key === 'fireResistance')!;
    expect(projectText(90, f.scale)).toBe('90');
    expect(projectValue('90', f.scale)).toBe(90);
    expect(projectValue('', f.scale)).toBeNull();
    expect(ownDesign({ fireResistance: 120, fireJunk: 1 }).fireResistance).toBe(120);
    expect(ownDesign({ fireResistance: '120' }).fireResistance).toBeUndefined();
  });
});

describe('the slabs\' and walls\' reinforcement', () => {
  it('keeps the largest of each layer over an element\'s pieces', () => {
    const s = (id: string, r: number): SurfaceCheckedDto => ({ ...member(id, 'slab', 0.5, { kind: 'slab', material: 'concrete' }), reinforcement: { asxBottom: r, asyBottom: r / 2, asxTop: 0, asyTop: 1 } });
    const [row] = surfaceRows([s('a', 4), s('b', 6.5)]);
    expect(row!.layers).toEqual({ asxBottom: 6.5, asyBottom: 3.25, asxTop: 0, asyTop: 1 });
    expect(row!.surfaceKind).toBe('slab');
  });
  it('has no layers when the engine gave none', () => {
    expect(surfaceRows([member('a', 'w', 0.2, { kind: 'wall' }) as SurfaceCheckedDto])[0]!.layers).toBeNull();
  });
  it('writes areas with two decimals up to 10, then one', () => {
    expect(formatArea(3.456)).toBe('3.46');
    expect(formatArea(12.34)).toBe('12.3');
    expect(formatArea(undefined)).toBe('–');
  });
  it('lists a bar\'s required areas, the stirrups per metre', () => {
    expect(barReinforcementText({ bottom: 8.4, top: 2, stirrups: 3.1, unit: 'cm²' })).toEqual([
      { label: 'Bottom', value: '8.40 cm²' }, { label: 'Top', value: '2.00 cm²' }, { label: 'Stirrups', value: '3.10 cm²/m' },
    ]);
  });
});

const wall = (id: string, u: number, d = 'X') => ({
  id, sourceId: id, name: `Wall ${id}`, direction: d, length: 3, thickness: 0.25, height: 2.8, utilisation: u, governing: gov(u, 'Shear', 'CR 6 6.6'),
  N: { value: -250.46, combinationName: 'ULS 2' }, V: { value: 12.34, combination: 'c3' }, M: { value: 4.5, combinationName: 'ULS 1' }, NRd: 600, VRd: 80.25, MRd: 30, mOut: 1,
});
describe('the masonry walls\' table', () => {
  const storey: WallStoreyDto = {
    id: 's1', name: 'Ground', walls: [wall('a', 0.4), wall('b', 0.9, 'Y')],
    sums: { X: { walls: 1, V: 12.34, VRd: 80.25, area: 0.75 }, Y: { walls: 0, V: 0, VRd: 0, area: 0 } },
  };
  it('writes each wall in kN and m with the combinations for the hover, the worst first', () => {
    const rows = wallRows(storey);
    expect(rows.map((r) => r.id)).toEqual(['b', 'a']);
    expect(rows[1]).toMatchObject({ length: '3.00', thickness: '0.25', N: '-250.5', V: '12.3', M: '4.5', nTitle: 'ULS 2', vTitle: 'c3', mTitle: 'ULS 1', NRd: '600.0', VRd: '80.3', MRd: '30.0', governing: 'Shear (CR 6 6.6)' });
  });
  it('sums only the directions that have walls', () => {
    expect(wallSums(storey)).toEqual([{ direction: 'X', walls: 1, V: '12.3', VRd: '80.3', area: '0.75' }]);
  });
});

describe('an element\'s checks and design values', () => {
  it('writes a check\'s values on a line', () => {
    expect(valuesText([{ name: 'NEd', value: 120.456789, unit: 'kN' }, { name: 'λ', value: 0.82, unit: '' }])).toBe('NEd = 120.5 kN · λ = 0.82');
    expect(valuesText(undefined)).toBe('');
  });
  it('reads the own design values and drops what is not a number', () => {
    expect(ownDesign({ ky: 0.7, lcrZ: 'x', serviceClass: 2, system: 'end', junk: 1 })).toEqual({ ky: 0.7, kz: undefined, lcrY: undefined, lcrZ: undefined, llt: undefined, serviceClass: 2, system: 'end' });
    expect(ownDesign(null)).toEqual({});
    // A column's own bracing for its effective length (GitHub #273).
    expect(ownDesign({ bracing: 'unbraced' })).toEqual({ bracing: 'unbraced' });
    // A ribbed slab's own ribs, as analysis.setDesign keeps them (issue #120): numbers as numbers, the blocks as their word.
    expect(ownDesign({ ribSpacing: 0.5, ribWidth: 0.1, ribFlange: 0.05, ribAngle: 90, ribSpan: 4.3, ribTransverse: 1.5, ribBlocks: 'yes', ribJunk: 3 })).toEqual({
      ribSpacing: 0.5, ribWidth: 0.1, ribFlange: 0.05, ribAngle: 90, ribSpan: 4.3, ribTransverse: 1.5, ribBlocks: 'yes',
    });
    // The second way of a waffle floor (issue #120): the ribs' way choice as its word, the second way's numbers as numbers.
    expect(ownDesign({ ribWays: 'two', ribSpacing2: 0.6, ribWidth2: 0.12, ribSpan2: 4, ribWays2: 'x' })).toEqual({ ribWays: 'two', ribSpacing2: 0.6, ribWidth2: 0.12, ribSpan2: 4 });
    // Whether a beam carries partitions (EN 1992-1-1 7.4.2(2)'s long-span factor) is read as its word; a number there is dropped.
    expect(ownDesign({ partitions: 'yes' })).toEqual({ partitions: 'yes' });
    expect(ownDesign({ partitions: 1 })).toEqual({});
  });
  it('reads a beam\'s joint as analysis.setDesign keeps it, and applies a typed width only within what the engine takes (issue #120, 6.2.5)', () => {
    expect(ownDesign({ jointSurface: 'rough', jointWidth: 0.25, jointWidth2: 1 })).toEqual({ jointSurface: 'rough', jointWidth: 0.25 });
    expect(ownDesign({ jointSurface: 2, jointWidth: '0.25' })).toEqual({});
    expect(parseJointWidth('0,25')).toBe(0.25);
    expect(parseJointWidth('')).toBeNull();
    // analysis.setDesign refuses a width under 0.05 m or over 3 m: the field must not keep a text the model does not hold.
    expect(parseJointWidth('0.04')).toBeUndefined();
    expect(parseJointWidth('3.5')).toBeUndefined();
    expect(parseJointWidth('wide')).toBeUndefined();
  });
  it('reads a typed value: empty is the default, a comma is a point, words are refused', () => {
    expect(parseDesignValue('')).toBeNull();
    expect(parseDesignValue(' 0,7 ')).toBe(0.7);
    expect(parseDesignValue('abc')).toBeUndefined();
  });
  it('applies a typed fire resistance only within what the engine takes (0 to 240 minutes), so a refused one is put back (review of the fire resistance change)', () => {
    // analysis.setDesign refuses fireResistance 300 and -30; the field must not keep a text the model does not hold.
    expect(parseFireResistance('300')).toBeUndefined();
    expect(parseFireResistance('-30')).toBeUndefined();
    expect(parseFireResistance('240')).toBe(240);
    expect(parseFireResistance('0')).toBe(0);
    // The project's field shows 4 significant digits: a fraction of a minute would be stored and shown as another number.
    expect(parseFireResistance('60.001')).toBeUndefined();
    expect(parseFireResistance('90,5')).toBeUndefined();
    expect(parseFireResistance('90')).toBe(90);
    expect(parseFireResistance('')).toBeNull();
    expect(parseFireResistance('abc')).toBeUndefined();
  });
  it('applies a typed rib value only within what the engine takes, so a refused one is put back (issue #120 review)', () => {
    // analysis.setDesign refuses ribSpacing 5 (0.1 to 3 m): the field must not keep a text the model does not hold.
    expect(parseRibValue('ribSpacing', '5')).toBeUndefined();
    expect(parseRibValue('ribSpacing', '0,5')).toBe(0.5);
    expect(parseRibValue('ribSpacing', '')).toBeNull();
    expect(parseRibValue('ribWidth', '0.01')).toBeUndefined();
    expect(parseRibValue('ribFlange', '0.6')).toBeUndefined();
    expect(parseRibValue('ribAngle', '181')).toBeUndefined();
    expect(parseRibValue('ribAngle', '180')).toBe(180);
    expect(parseRibValue('ribSpan', '0.4')).toBeUndefined();
    expect(parseRibValue('ribSpan', '51')).toBeUndefined();
    expect(parseRibValue('ribTransverse', '0.05')).toBeUndefined();
    expect(parseRibValue('ribTransverse', 'abc')).toBeUndefined();
    // The waffle's second way takes the first way's ranges (DesignSettings.Numbers).
    expect(parseRibValue('ribSpacing2', '5')).toBeUndefined();
    expect(parseRibValue('ribSpacing2', '0,6')).toBe(0.6);
    expect(parseRibValue('ribSpacing2', '')).toBeNull();
    expect(parseRibValue('ribWidth2', '0.01')).toBeUndefined();
    expect(parseRibValue('ribWidth2', '1')).toBe(1);
    expect(parseRibValue('ribSpan2', '0.4')).toBeUndefined();
    expect(parseRibValue('ribSpan2', '50')).toBe(50);
  });
  it('turns the project\'s values into the fields\' units and back', () => {
    expect(projectText(0.03, 1000)).toBe('30');
    expect(projectText(500e6, 1e-6)).toBe('500');
    expect(projectValue('30', 1000)).toBe(0.03);
    expect(projectValue('500', 1e-6)).toBe(500e6);
    expect(projectValue('', 1000)).toBeNull();
    expect(projectValue('x', 1000)).toBeUndefined();
    expect(projectText(undefined, 1000)).toBe('');
  });
});

describe('the buckling lengths', () => {
  const axis = { used: 7.71, source: 'alpha', how: 'From αcr', kL: 4, alpha: 7.71, alphaCr: 1.23, mode: 2 };
  it('writes a length in metres and marks where it came from', () => {
    expect(formatLength(4.1)).toBe('4.10');
    expect(formatLength(null)).toBe('–');
    expect(lengthSource({ source: 'alpha' })).toBe('αcr');
    expect(lengthSource({ source: 'k' })).toBe('k');
    expect(lengthSource({ source: 'given' })).toBe('given');
    // A concrete column's length from its end restraints names the clause (GitHub #273).
    expect(lengthSource({ source: 'restraints' })).toBe('5.8.3.2');
  });
  it('tells both candidates in the tooltip', () => {
    const t = lengthAxisText('y-y', axis);
    expect(t).toContain('k·L = 4.00 m');
    expect(t).toContain('7.71 m (αcr = 1.23, mode 2)');
    expect(t).toContain('From αcr');
    expect(lengthAxisText('z-z', { ...axis, alpha: null })).toContain('αcr –');
    expect(lengthsTitle({ fromAlpha: true, informative: false, y: axis, z: axis }).split('y-y').length).toBe(2);
  });
  it('keeps the lengths of the worst piece in an element row', () => {
    const l = { fromAlpha: true, informative: false, y: axis, z: axis };
    const rows = groupBySource([
      { id: 'a', sourceId: 's', name: 'N', material: 'steel', kind: 'column', utilisation: 0.2, ok: true },
      { id: 'b', sourceId: 's', name: 'N', material: 'steel', kind: 'column', utilisation: 0.3, ok: true, lengths: l },
    ]);
    expect(rows[0].lengths).toBe(l);
  });
});

describe('the project best practices (docs/plan-fem.md §12.12)', () => {
  it('words a practice\'s value against its limit and its verdict', () => {
    expect(practiceText({ value: 0.9724, limit: 0.95 })).toBe('0.972 ≤ 0.950');
    expect(practiceVerdict(true)).toBe('Pass');
    expect(practiceVerdict(false)).toBe('Fail');
  });
  it('says why a row has no value and gives it no verdict, never a Fail (decision 1129)', () => {
    expect(practiceText({ value: null, limit: 0.95, notMeasured: 'As,min governs' })).toBe('As,min governs');
    expect(practiceText({ value: null, limit: 0.95 })).toBe('Not measured');
    expect(practiceVerdict(null)).toBe('Not measured');
  });
  it('follows the material and storey filters: a practice of a bar they hide is hidden with it', () => {
    const rows = [
      { key: 'concrete.leverArm', name: 'Lever arm z/d', elementId: 'beam-1', elementName: 'B30x50', value: 0.997, limit: 0.95, ok: false },
      { key: 'concrete.leverArm', name: 'Lever arm z/d', elementId: 'beam-2', elementName: 'B30x50', value: 0.95, limit: 0.95, ok: true },
    ];
    expect(practicesFor(rows, new Set(['beam-1', 'beam-2']))).toEqual(rows);
    expect(practicesFor(rows, new Set(['beam-1']))).toEqual([rows[0]]);
    expect(practicesFor(rows, new Set())).toEqual([]);
  });
});

describe('the line under the practice table on what it does not measure (issue #185)', () => {
  it('names what each listed practice reads and what it leaves out, whatever its rows say', () => {
    expect(practiceScopeLines(undefined)).toEqual([]);
    expect(practiceScopeLines([
      { key: 'concrete.leverArm', name: 'Lever arm z/d', measured: 'concrete beams in bending', notMeasured: 'slabs and columns' },
    ])).toEqual(['Lever arm z/d is read on concrete beams in bending only. Not measured yet: slabs and columns.']);
  });
});

describe('design standards (issue #190, docs/plan-aci-aisc.md)', () => {
  const std = (key: string, material: string, label: string) => ({ key, material, label, edition: label, checks: '', notChecked: '' });
  const options = { standards: [std('EC2', 'concrete', 'SR EN 1992-1-1'), std('ACI318-25', 'concrete', 'ACI CODE-318-25'), std('EC3', 'steel', 'SR EN 1993-1-1'), std('AISC360-22', 'steel', 'ANSI/AISC 360-22')] };
  it('lists each material\'s standards, the Eurocode first, and none from an older engine', () => {
    expect(standardsFor(options, 'concrete').map((s) => s.key)).toEqual(['EC2', 'ACI318-25']);
    expect(standardsFor(options, 'steel').map((s) => s.key)).toEqual(['EC3', 'AISC360-22']);
    expect(standardsFor(null, 'steel')).toEqual([]);
  });
  it('names the standards the run took, and carries each bar\'s into its row', () => {
    expect(standardsLine({ concrete: options.standards[1], steel: options.standards[2] })).toEqual({ concrete: 'ACI CODE-318-25', steel: 'SR EN 1993-1-1' });
    expect(standardsLine(undefined)).toBeNull();
    expect(groupBySource([member('a', 'A', 0.5, { standard: 'ANSI/AISC 360-22' })])[0].standard).toBe('ANSI/AISC 360-22');
  });
});
