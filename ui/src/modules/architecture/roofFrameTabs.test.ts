import { describe, expect, it } from 'vitest';
import { ROOF_GROUPS, roofGroups, roofSummary } from './roofFrameTabs';

describe('the roof configurator in the dialog frame', () => {
  it('puts the fields the roof shows in groups, and the ones no group names in More', () => {
    const g = roofGroups('shape', ['shape', 'pitch', 'overhang', 'gableOverhang', 'brandNew']);
    expect(g.map((x) => x.id)).toEqual(['form', 'overhangs', 'edges', 'more']);
    expect(g[0].keys).toEqual(['shape', 'pitch']);
    expect(g[3].keys).toEqual(['brandNew']);
  });
  it('drops a group with nothing to show, but keeps one that has a block of its own', () => {
    expect(roofGroups('framing', ['structure']).map((x) => x.id)).toEqual(['structure']);
    expect(roofGroups('layers', []).map((x) => x.id)).toEqual(['layers']);
    expect(roofGroups('openings', []).map((x) => x.id)).toEqual(['openings']);
  });
  it('names no key twice', () => {
    for (const tab of Object.keys(ROOF_GROUPS) as (keyof typeof ROOF_GROUPS)[]) {
      const keys = ROOF_GROUPS[tab].flatMap((x) => x.keys);
      expect(new Set(keys).size, tab).toBe(keys.length);
    }
  });
  it('says a collapsed group in numbers and names', () => {
    const kinds: Record<string, string> = { shape: 'choice', pitch: 'angle', overhang: 'length', fascia: 'bool' };
    const vals: Record<string, unknown> = { shape: 'gable', pitch: 35, overhang: 0.5, fascia: true };
    expect(roofSummary(['shape', 'pitch', 'overhang'], (k) => kinds[k], (k) => vals[k])).toEqual(['gable', '35°', '500']);
    expect(roofSummary(['fascia'], (k) => kinds[k], (k) => vals[k])).toEqual([]);
  });
});
