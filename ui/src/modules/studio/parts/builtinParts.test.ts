import { describe, expect, it, vi } from 'vitest';
import { builtinPartEntries, KIT, type BuiltinActions, type BuiltinPart } from './builtinParts';

/** Lapin's parts in the Library (decision 1233): each added once and put in hand; the kit placed with its shelf inserted. */
const part = (key: string, name: string): BuiltinPart => ({ key, name, description: `${name}, indicative`, text: `{"name":"${name}"}` });
const parts = [part('cabinet-carcass', 'Cabinet carcass'), part('shelf-pin-holes', 'Shelf pin holes'), part('adjustable-shelf', 'Adjustable shelf')];

function actions(ids: Record<string, string>): BuiltinActions & { placed: [string, string[] | undefined][]; said: ReturnType<typeof vi.fn> } {
  const placed: [string, string[] | undefined][] = [];
  const said = vi.fn();
  return {
    placed, said,
    add: async (keys) => keys.map((k) => ids[k]),
    place: (id, withIds) => { placed.push([id, withIds]); },
    picture: async () => null,
  };
}

describe('Lapin\'s parts in the Library', () => {
  it('lists the three parts and the kit, from Lapin', () => {
    const entries = builtinPartEntries(parts, actions({}));
    expect(entries.map((e) => e.name)).toEqual(['Cabinet carcass', 'Shelf pin holes', 'Adjustable shelf', KIT.name]);
    expect(entries.every((e) => e.source === 'builtin' && e.kind === 'lapinpart')).toBe(true);
  });

  it('places a part once added, and the kit as the carcass with the shelf in hand to insert', async () => {
    const act = actions({ 'cabinet-carcass': 'c1', 'adjustable-shelf': 's1', 'shelf-pin-holes': 'h1' });
    const entries = builtinPartEntries(parts, act);
    await entries[1].place!();
    await entries[3].place!();
    expect(act.placed).toEqual([['h1', undefined], ['c1', ['s1']]]);
    await entries[0].add!();
    expect(act.said).toHaveBeenCalledWith('Part added to the project: Cabinet carcass.');
  });

  it('offers no kit when one of its parts is missing', () => {
    expect(builtinPartEntries(parts.slice(0, 2), actions({})).map((e) => e.name)).not.toContain(KIT.name);
  });
});
