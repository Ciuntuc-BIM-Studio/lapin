import { describe, expect, it } from 'vitest';
import { keysFor, ofEdgeRole } from './CurtainMembersDialog';

const pieces = [
  { key: 'mullion:0', role: 'mullion' as const }, { key: 'mullion:1', role: 'mullion' as const }, { key: 'mullion:2', role: 'mullion' as const },
  { key: 'transom:0:1', role: 'transom' as const }, { key: 'transom:1:1', role: 'transom' as const },
];

describe('the members a curtain wall styles (report #128)', () => {
  it('sends a role when every member of it is chosen, so it keeps to what the grid becomes', () => {
    expect(keysFor(new Set(['mullion:0', 'mullion:1', 'mullion:2']), pieces)).toEqual(['mullion']);
    expect(keysFor(new Set(pieces.map((p) => p.key)), pieces)).toEqual(['mullion', 'transom']);
  });
  it('sends the pieces when only some are chosen', () => {
    expect(keysFor(new Set(['mullion:1', 'transom:0:1']), pieces)).toEqual(['mullion:1', 'transom:0:1']);
    expect(keysFor(new Set(), pieces)).toEqual([]);
  });
});

describe('the boundary members by role (forum topic 420)', () => {
  const edged = [
    { key: 'mullion:0', role: 'mullion' as const, side: 'start' as const }, { key: 'mullion:1', role: 'mullion' as const }, { key: 'mullion:2', role: 'mullion' as const, side: 'end' as const },
    { key: 'transom:0:0', role: 'transom' as const, side: 'bottom' as const }, { key: 'transom:0:1', role: 'transom' as const }, { key: 'transom:0:2', role: 'transom' as const, side: 'top' as const },
  ];
  it('names the end mullions, and the bottom and top ones only without edge rails', () => {
    expect(ofEdgeRole('boundary', edged, true)).toEqual(['mullion:0', 'mullion:2']);
    expect(ofEdgeRole('boundary', edged, false)).toEqual(['mullion:0', 'mullion:2', 'transom:0:0', 'transom:0:2']);
    expect(ofEdgeRole('sill', edged, true)).toEqual(['transom:0:0']);
    expect(ofEdgeRole('head', edged, false)).toEqual(['transom:0:2']);
  });
  it('sends the role picked while its members are chosen as it chose them, else the pieces', () => {
    expect(keysFor(new Set(['transom:0:0']), edged, { role: 'sill', edgeRails: true })).toEqual(['sill']);
    expect(keysFor(new Set(['mullion:0', 'mullion:2']), edged, { role: 'boundary', edgeRails: true })).toEqual(['boundary']);
    expect(keysFor(new Set(['mullion:0']), edged, { role: 'boundary', edgeRails: true })).toEqual(['mullion:0']);
  });
});
