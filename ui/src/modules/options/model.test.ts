import { describe, expect, it } from 'vitest';
import { ALL_OPTIONS, acceptQuestion, chipText, compareRows, deletable, scheduleChoice, versionBeforeAccepting, findOption, optionLabel, optionable, ownOptions, viewChoice, type OptionSetsDto } from './model';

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

describe('design options: schedules, compare and accept (O4–O6)', () => {
  const [set] = s.sets;
  it('reads a schedule\'s choice: an option of the set, every option, else Automatic', () => {
    expect(scheduleChoice({ props: {} }, set!)).toBe('');
    expect(scheduleChoice({ props: { designOptions: { k: 'b' } } }, set!)).toBe('b');
    expect(scheduleChoice({ props: { designOptions: { k: ALL_OPTIONS } } }, set!)).toBe(ALL_OPTIONS);
    expect(scheduleChoice({ props: { designOptions: { k: 'gone' } } }, set!)).toBe('');
  });

  it('asks before accepting, counting what the other options lose, and names the version saved first', () => {
    expect(acceptQuestion(set!, null).vars).toEqual({ option: 'A', set: 'Kitchen layout', count: 0 });
    expect(acceptQuestion(set!, 'b').vars).toEqual({ option: 'B', set: 'Kitchen layout', count: 3 });
    expect(versionBeforeAccepting(set!)).toBe('Before accepting Kitchen layout');
  });

  it('lines up every kind any option has, a gap where an option has none', () => {
    const wall = { class: 'IfcWall', label: 'Wall', count: 1, length: 4, area: 12, volume: 3 };
    const door = { class: 'IfcDoor', label: 'Door', count: 2, length: 0, area: 0, volume: 0 };
    const rows = compareRows([
      { id: 'a', name: 'A', primary: true, elements: 1, classes: [wall], rooms: [], roomArea: 0 },
      { id: 'b', name: 'B', primary: false, elements: 3, classes: [door, { ...wall, count: 2 }], rooms: [], roomArea: 0 },
    ]);
    expect(rows.map((r) => r.class)).toEqual(['IfcWall', 'IfcDoor']);
    expect(rows[0]!.cells.map((c) => c?.count)).toEqual([1, 2]);
    expect(rows[1]!.cells[0]).toBeNull();
  });
});
