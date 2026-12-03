import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { NEW_PILE, anchorageParts, bellFor, connectionOf, defaultEmbed, defaultEmbedHint, describePile, embedOf, embedSource, pileCapArgs, pileDraftOf, pileProblem, pileTypeArgs, underFootingsArgs, underFootingsIds } from './piles';

const node = (id: string, type: string, props: Record<string, unknown> = {}): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);
const mm = (m: number) => String(Math.round(m * 1000));

describe('a pile type in the structure types dialog', () => {
  it('reads a type back: its section, length, kind, construction and bell', () => {
    const t = node('pt', 'IfcPileType', { section: { kind: 'circle', width: 0.8, depth: 0.8 }, length: 15, predefinedType: 'DRIVEN', construction: 'PRECAST_CONCRETE', bell: { diameter: 1.6, height: 0.8, foot: 0.2 }, connection: 'fixed', embed: 0.2 });
    expect(pileDraftOf(t)).toEqual({ shape: 'circle', width: 0.8, depth: 0.8, length: 15, kind: 'DRIVEN', construction: 'PRECAST_CONCRETE', bell: { diameter: 1.6, height: 0.8, foot: 0.2 }, connection: 'fixed', embed: 0.2 });
    expect(pileDraftOf(node('r', 'IfcPileType', { section: { kind: 'rectangle', width: 0.3, depth: 0.4 } }))).toMatchObject({ shape: 'rectangle', width: 0.3, depth: 0.4, length: 12, kind: 'BORED', bell: null, connection: 'pinned', embed: null });
  });

  it('sends a round section with its bell, a rectangle without one', () => {
    const d = { ...NEW_PILE, bell: bellFor(0.6) };
    expect(pileTypeArgs(d, { material: ' Concrete C25/30 ' })).toEqual({
      section: { kind: 'circle', width: 0.6, depth: 0.6 }, length: 12, predefinedType: 'BORED', construction: 'CAST_IN_PLACE',
      bell: { diameter: 1.2, height: 0.6, foot: 0.3 }, connection: 'pinned', material: 'Concrete C25/30',
    });
    expect(pileTypeArgs({ ...d, shape: 'rectangle', depth: 0.4 })).toEqual({ section: { kind: 'rectangle', width: 0.6, depth: 0.4 }, length: 12, predefinedType: 'BORED', construction: 'CAST_IN_PLACE', connection: 'pinned' });
  });

  it('takes the bell away on a save, and leaves the section to a library profile', () => {
    expect(pileTypeArgs(NEW_PILE, { save: true }).bell).toBeNull();
    expect(pileTypeArgs({ ...NEW_PILE, bell: bellFor(0.6) }, { library: true, save: true })).toEqual({ length: 12, predefinedType: 'BORED', construction: 'CAST_IN_PLACE', bell: null, connection: 'pinned', embed: null });
  });

  it('sends the head\'s connection, and its embedment only when typed (a save without one goes back to NP 123\'s)', () => {
    expect(pileTypeArgs({ ...NEW_PILE, connection: 'fixed', embed: 0.2 })).toMatchObject({ connection: 'fixed', embed: 0.2 });
    expect('embed' in pileTypeArgs({ ...NEW_PILE, connection: 'fixed' })).toBe(false);
    expect(pileTypeArgs({ ...NEW_PILE, connection: 'fixed' }, { save: true }).embed).toBeNull();
    expect(pileTypeArgs({ ...NEW_PILE, embed: 0 }, { save: true }).embed).toBe(0);
    expect(pileProblem({ ...NEW_PILE, embed: -0.1 })).toMatch(/not out of it/);
  });

  it('a head left to the code goes 5 cm in pinned, 15 cm fixed (NP 123 9.4.4)', () => {
    expect(connectionOf(undefined)).toBe('pinned');
    expect(connectionOf('fixed')).toBe('fixed');
    expect(connectionOf('rigid')).toBe('pinned');
    expect(defaultEmbed('pinned')).toBe(0.05);
    expect(defaultEmbed('fixed')).toBe(0.15);
    expect(defaultEmbedHint('pinned')).toBe('5 cm (NP 123)');
    expect(defaultEmbedHint('fixed')).toBe('15 cm (NP 123)');
  });

  it('says what the engine would refuse', () => {
    expect(pileProblem(NEW_PILE)).toBeNull();
    expect(pileProblem({ ...NEW_PILE, length: 0 })).toMatch(/length/);
    expect(pileProblem({ ...NEW_PILE, bell: { diameter: 0.5, height: 0.5, foot: 0 } })).toMatch(/wider/);
    expect(pileProblem({ ...NEW_PILE, length: 1, bell: { diameter: 1.2, height: 0.8, foot: 0.3 } })).toMatch(/shorter/);
    // A rectangle's bell is not sent, so it is no problem.
    expect(pileProblem({ ...NEW_PILE, shape: 'rectangle', bell: { diameter: 0.1, height: 0, foot: 0 } })).toBeNull();
  });

  it('describes a type in a few words', () => {
    expect(describePile(node('pt', 'IfcPileType', { section: { kind: 'circle', width: 0.6 }, length: 12, predefinedType: 'BORED' }), mm)).toBe('Ø600 · 12 m · BORED');
    expect(describePile(node('pt', 'IfcPileType', { section: { kind: 'rectangle', width: 0.3, depth: 0.3 }, length: 9.5, predefinedType: 'DRIVEN' }), mm)).toBe('300 × 300 · 9.5 m · DRIVEN');
    expect(describePile(node('pt', 'IfcPileType', { section: { kind: 'circle', width: 0.6 }, length: 12, predefinedType: 'BORED', bell: { diameter: 1.2 } }), mm)).toBe('Ø600 · 12 m · BORED · bell Ø1200');
  });
});

describe('the pile tools', () => {
  it('a pile cap takes 1 to 20 piles each way and a depth', () => {
    expect(pileCapArgs({ columns: 2, rows: 2, depth: 0.8 })).toEqual({ columns: 2, rows: 2, depth: 0.8 });
    expect(pileCapArgs({ columns: 0, rows: 30.4, depth: 0 })).toEqual({ columns: 1, rows: 20, depth: 0.8 });
  });

  it('piles go under the selected footings at a point (pads and pile caps), not strips', () => {
    const nodes = new Map<string, NodeDto>([
      ['pad', node('pad', 'IfcFooting', { at: [0, 0], predefinedType: 'PAD_FOOTING' })],
      ['cap', node('cap', 'IfcFooting', { at: [5, 0], predefinedType: 'PILE_CAP' })],
      ['strip', node('strip', 'IfcFooting', { start: [0, 0], end: [5, 0] })],
      ['col', node('col', 'IfcColumn', { at: [0, 0] })],
    ]);
    expect(underFootingsIds({ nodes }, ['pad', 'strip', 'cap', 'col'])).toEqual(['pad', 'cap']);
    expect(underFootingsIds({ nodes }, ['strip'])).toBeNull();
    expect(underFootingsArgs(['pad'], 2, 1)).toEqual({ ids: ['pad'], columns: 2, rows: 1 });
  });

  it('a pile\'s head goes into its footing by its own, else its type\'s, else NP 123 9.4.4\'s by the connection', () => {
    const pinned = node('t', 'IfcPileType', {});
    const fixed = node('t', 'IfcPileType', { connection: 'fixed' });
    const typed = node('t', 'IfcPileType', { connection: 'fixed', embed: 0.3 });
    expect(embedOf(node('p', 'IfcPile', {}))).toBe(0.05);
    expect(embedOf(node('p', 'IfcPile', {}), pinned)).toBe(0.05);
    expect(embedOf(node('p', 'IfcPile', {}), fixed)).toBe(0.15);
    expect(embedOf(node('p', 'IfcPile', {}), typed)).toBe(0.3);
    expect(embedOf(node('p', 'IfcPile', { embed: 0.08 }), typed)).toBe(0.08);
    expect(embedSource(node('p', 'IfcPile', { embed: 0.08 }), typed)).toBe('own');
    expect(embedSource(node('p', 'IfcPile', {}), typed)).toBe('type');
    expect(embedSource(node('p', 'IfcPile', {}), fixed)).toBe('code');
  });

  it('shows the bars\' least anchorage: 25 cm pinned, at least 20 Ø by calculation fixed', () => {
    expect(anchorageParts({ metres: 0.25, rule: 'at least 25 cm, NP 123 9.4.4.1' })).toEqual({ amount: '25 cm', calculated: false, clause: 'NP 123 9.4.4.1' });
    expect(anchorageParts({ metres: null, diameters: 20, rule: '…' })).toEqual({ amount: '20 Ø', calculated: true, clause: 'EN 1992-1-1 8.4.4' });
    expect(anchorageParts(undefined)).toBeNull();
    expect(anchorageParts({ rule: '' })).toBeNull();
  });
});
