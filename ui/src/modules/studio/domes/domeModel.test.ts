import { describe, expect, it } from 'vitest';
import { choiceText, fullSpec, shownGroups, specOut, valenceText } from './domeModel';

describe('the dome configurator', () => {
  const defaults = { shell: 'hemisphere', span: 10, tessellation: 'geodesic', planarize: 'tangent', fill: 'all', node: 'sphere', choices: { shell: ['cap'] } };

  it('shows only the settings the net and the rule use', () => {
    const keys = (s: Record<string, unknown>) => shownGroups(fullSpec(defaults, s)).flatMap((g) => g.fields.map((f) => f.key));
    expect(keys({})).toContain('frequency');
    expect(keys({})).not.toContain('rise');
    expect(keys({})).not.toContain('cellCount');
    expect(keys({ tessellation: 'voronoi', shell: 'cap' })).toEqual(expect.arrayContaining(['rise', 'cellCount', 'seed', 'relax', 'offset']));
    expect(keys({ tessellation: 'lamella' })).toEqual(expect.arrayContaining(['meridians', 'rings', 'closeness']));
    expect(keys({ fill: 'orientation' })).toEqual(expect.arrayContaining(['fillAzimuth', 'fillSpread', 'fillOther']));
    expect(keys({ entranceWidth: 2 })).toEqual(expect.arrayContaining(['entranceHeight', 'entranceAzimuth']));
    expect(fullSpec(defaults, {}).choices).toBeUndefined();
  });

  it('sends what is set, a cleared field left to the engine', () => {
    expect(specOut({ span: 12, rise: null, memberProfile: '' })).toEqual({ span: 12 });
  });

  it('names choices in words, a word that means two things by its field', () => {
    expect(choiceText('planarize', 'tangent')).toBe('Tangent planes (exact)');
    expect(choiceText('offset', 'tangent')).toBe('Touching the shell');
    expect(choiceText('node', 'none')).toBe('None');
    expect(choiceText('fillKind', 'open')).toBe('Open (no panel)');
    expect(choiceText('tessellation', 'lamella')).toBe('Lamella (diamonds)');
    expect(valenceText({ 3: 118, 5: 6 })).toBe('3 × 118, 5 × 6');
  });
});
