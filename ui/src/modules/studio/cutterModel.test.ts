import { describe, expect, it } from 'vitest';
import { cutterSectionShows, filterArgs, followsLine, isTicked, namesLine, onlyArgs, wholeArgs, type CutterInfo } from './cutterModel';
import { isInsert, normaliseFamily } from './families/familyModel';
import { BODY_MODES, modeTakesBody } from './partsEditorModel';

/** Cutter bodies in Properties and the Parts editor (decision 1233). */
const info = (over: Partial<CutterInfo> = {}): CutterInfo => ({ cutter: true, whole: false, bodies: true, assembly: { id: 'g', name: 'Carcass assembly', members: 3 }, ...over });

describe('the Cutter section', () => {
  it('shows for a cutter, a part cut, a part that follows, or a member of an assembly', () => {
    expect(cutterSectionShows(null)).toBe(false);
    expect(cutterSectionShows(info({ cutter: false, assembly: null }))).toBe(false);
    expect(cutterSectionShows(info())).toBe(true);
    expect(cutterSectionShows(info({ cutter: false, assembly: null, cutBy: [{ id: 'h', name: 'Shelf pin holes' }] }))).toBe(true);
    expect(cutterSectionShows(info({ cutter: false, assembly: null, follows: [{ key: 'H', value: 0.72 }] }))).toBe(true);
  });

  it('ticks every part while none is chosen, then only the chosen ones', () => {
    const none = info({ cutOnly: null });
    expect(isTicked(none, 'a')).toBe(true);
    expect(onlyArgs('c', none, 'a', true)).toEqual({ ids: ['c'], cutOnly: ['a'] });
    const one = info({ cutOnly: ['a'] });
    expect(isTicked(one, 'a')).toBe(true);
    expect(isTicked(one, 'b')).toBe(false);
    expect(onlyArgs('c', one, 'b', true)).toEqual({ ids: ['c'], cutOnly: ['a', 'b'] });
    // The last one unticked: it cuts every part it reaches again.
    expect(onlyArgs('c', one, 'a', false)).toEqual({ ids: ['c'], cutOnly: null });
  });

  it('leaves a native element (a wall) unticked until the cutter names it (decision 4190)', () => {
    const candidates = [{ id: 'a', name: 'Panel' }, { id: 'w', name: 'Wall', named: true }];
    const none = info({ cutOnly: null, candidates });
    expect(isTicked(none, 'a')).toBe(true);
    expect(isTicked(none, 'w')).toBe(false);
    expect(onlyArgs('c', none, 'w', true)).toEqual({ ids: ['c'], cutOnly: ['w'] });
    expect(isTicked(info({ cutOnly: ['w'], candidates }), 'w')).toBe(true);
  });

  it('sends the whole flag and the filter word, an empty word clearing it', () => {
    expect(wholeArgs('c', true)).toEqual({ ids: ['c'], cutter: true });
    expect(filterArgs('c', '  side ')).toEqual({ ids: ['c'], cutFilter: 'side' });
    expect(filterArgs('c', ' ')).toEqual({ ids: ['c'], cutFilter: null });
  });

  it('says what it cuts and what it follows', () => {
    expect(namesLine([{ id: 'a', name: 'Cabinet carcass' }, { id: 'b', name: 'Shelf' }])).toBe('Cabinet carcass, Shelf');
    expect(namesLine(undefined)).toBe('');
    expect(followsLine([{ key: 'W', value: 0.6 }, { key: 'H', value: 0.72 }], (m) => `${Math.round(m * 1000)}`)).toBe('W 600 · H 720');
  });
});

describe('inserts and cutter bodies', () => {
  it('knows an insert by a cutter body or a followed parameter, and keeps follows through the editor', () => {
    const carcass = normaliseFamily({ params: [{ key: 'W', label: 'Width', kind: 'length', default: 0.6 }], bodies: [{ name: 'Side', plane: 'yz', points: [[0, 0], [1, 0], [1, 1]], depth: 'T' }] });
    expect(isInsert(carcass)).toBe(false);
    const holes = normaliseFamily({ params: [], bodies: [{ name: 'Holes', plane: 'yz', points: [], depth: 0.012, mode: 'cutter' }] });
    expect(isInsert(holes)).toBe(true);
    const shelf = normaliseFamily({ params: [{ key: 'W', label: 'Width', kind: 'length', default: 0.6, follows: true }], bodies: [] });
    expect(shelf.params[0].follows).toBe(true);
    expect(isInsert(shelf)).toBe(true);
    expect(isInsert(null)).toBe(false);
  });

  it('offers Cutter among a body\'s operations, naming no body to work on', () => {
    expect(BODY_MODES.map((m) => m.mode)).toEqual(['new', 'join', 'cut', 'intersect', 'cutter', 'driving']);
    expect(modeTakesBody('intersect')).toBe(true);
    expect(modeTakesBody('cutter')).toBe(false);
    expect(modeTakesBody('cut')).toBe(true);
    expect(modeTakesBody('new')).toBe(false);
  });
});
