import { describe, expect, it } from 'vitest';
import { DEFAULT_FOR_SELECTION, NOTHING_LEARNED, learn, readLearned, suggest } from './toolSuggest';

describe('tool suggestions', () => {
  it('offers the general set for a selection before anything is learned, and nothing without one', () => {
    expect(suggest(NOTHING_LEARNED, { sel: 'IfcWall', last: null })).toEqual(DEFAULT_FOR_SELECTION);
    expect(suggest(NOTHING_LEARNED, { sel: null, last: null })).toEqual([]);
  });
  it('learns what is pressed with a kind of element selected, most used first', () => {
    let l = NOTHING_LEARNED;
    for (const t of ['wall.join', 'modify.move', 'wall.join', 'wall.join', 'modify.move']) l = learn(l, { sel: 'IfcWall', last: null }, t);
    expect(suggest(l, { sel: 'IfcWall', last: null }, { n: 2 })).toEqual(['wall.join', 'modify.move']);
    expect(suggest(l, { sel: 'IfcSlab', last: null }, { n: 1 })).toEqual(['modify.move']);
  });
  it('learns what follows a tool, and not a tool after itself', () => {
    let l = learn(NOTHING_LEARNED, { sel: null, last: 'architecture.wall' }, 'architecture.door');
    l = learn(l, { sel: null, last: 'architecture.wall' }, 'architecture.wall');
    expect(suggest(l, { sel: null, last: 'architecture.wall' })).toEqual(['architecture.door']);
  });
  it('leaves out the pinned and unknown tools, and fills with the general set', () => {
    const l = learn(NOTHING_LEARNED, { sel: 'IfcWall', last: null }, 'gone.tool');
    expect(suggest(l, { sel: 'IfcWall', last: null }, { exclude: ['modify.move'], known: (t) => t !== 'gone.tool' })).toEqual(['modify.copy', 'modify.rotate']);
  });
  it('keeps the busiest tools of a context only', () => {
    let l = NOTHING_LEARNED;
    for (let i = 0; i < 30; i++) l = learn(l, { sel: 'A', last: null }, `t${i}`);
    expect(Object.keys(l.sel.A).length).toBe(16);
  });
  it('reads what was kept and drops the unreadable', () => {
    expect(readLearned({ sel: { A: { x: 3, y: 'no', z: -1 }, B: 4 }, after: 7 })).toEqual({ sel: { A: { x: 3 } }, after: {} });
    expect(readLearned(null)).toEqual(NOTHING_LEARNED);
  });
});
