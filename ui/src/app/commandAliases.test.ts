import { describe, expect, it } from 'vitest';
import { commands } from './commands';
import { COMMAND_ALIASES, aliasesOf, matchedAlias } from './commandAliases';

describe('command aliases (audit P10)', () => {
  it('every alias names a command of the palette, once', () => {
    const ids = new Set(commands().map((c) => c.id));
    const missing = COMMAND_ALIASES.filter((a) => !ids.has(a.id)).map((a) => `${a.program}: ${a.word} → ${a.id}`);
    expect(missing).toEqual([]);
    const seen = new Set<string>();
    for (const a of COMMAND_ALIASES) { const k = `${a.program}|${a.word}`; expect(seen.has(k), k).toBe(false); seen.add(k); }
    expect(COMMAND_ALIASES.length).toBeGreaterThanOrEqual(140);
  });
  it('finds the Lapin word for a Revit one and says which', () => {
    expect(aliasesOf('drafting.axis').some((a) => a.word === 'grid')).toBe(true);
    expect(matchedAlias('drafting.axis', ['grid'], false)).toMatchObject({ program: 'Revit', word: 'grid' });
    expect(matchedAlias('drafting.axis', ['grid'], true)).toBeNull();
    expect(matchedAlias('drafting.axis', ['zzz'], false)).toBeNull();
  });
});
