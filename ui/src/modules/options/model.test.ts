import { describe, expect, it } from 'vitest';
import { chipText, deletable, findOption, optionLabel, optionable, ownOptions, viewChoice, type OptionSetsDto } from './model';

const s: OptionSetsDto = {
  sets: [{ id: 'k', name: 'Kitchen layout', primary: 'a', options: [{ id: 'a', name: 'A', count: 3 }, { id: 'b', name: 'B', count: 0 }] }],
};

describe('design options: the dialog\'s model and the chip', () => {
  it('says nothing without sets, the main model while none is edited, else the option with its set', () => {
    expect(chipText({ sets: [] })).toBeNull();
    expect(chipText(s)).toEqual({ label: 'Main model', raw: false, editing: false });
    expect(chipText({ ...s, active: 'b' })).toEqual({ label: 'Kitchen layout: B', raw: true, editing: true });
    // An active option whose set is gone: the main model.
    expect(chipText({ ...s, active: 'gone' })?.editing).toBe(false);
    expect(findOption(s, 'a')?.set.id).toBe('k');
    expect(optionLabel(s, null)).toBeNull();
  });

  it('refuses to delete the primary or a set\'s last option, and asks before deleting elements', () => {
    const [set] = s.sets;
    expect(deletable(set, set.options[0]).ok).toBe(false);
    expect(deletable(set, set.options[1])).toEqual({ ok: true });
    const withElements = { ...set, primary: 'b' };
    const d = deletable(withElements, set.options[0]);
    expect(d.ok).toBe(true);
    expect(d.vars).toEqual({ name: 'A', count: 3 });
    expect(deletable({ ...set, primary: null, options: [set.options[1]] }, set.options[1]).ok).toBe(false);
  });

  it('reads a view\'s choice per set, Automatic for a gone option, and what a selection can move', () => {
    const [set] = s.sets;
    expect(viewChoice({ props: {} }, set)).toBe('');
    expect(viewChoice({ props: { designOptions: { k: 'b' } } }, set)).toBe('b');
    expect(viewChoice({ props: { designOptions: { k: 'gone' } } }, set)).toBe('');
    const nodes = new Map([
      ['w', { storeyId: 's', type: 'IfcWall', props: { optionId: 'a' } as Record<string, unknown> }],
      ['v', { storeyId: null, type: 'LapinView', props: {} }],
      ['d', { storeyId: 's', type: 'IfcDoor', props: {} }],
    ]);
    expect(optionable(nodes, ['w', 'v', 'd', 'x'])).toEqual(['w', 'd']);
    expect(ownOptions(nodes, ['w', 'd'])).toEqual(['a']);
  });
});
