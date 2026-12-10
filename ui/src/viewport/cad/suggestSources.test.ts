import { describe, expect, it } from 'vitest';
import { buildCandidates, suggestionsFor } from './suggestSources';
import { setToolsHidden } from '../../app/hiddenTools';
import { allTools } from '../../platform/modules';
import { COMMANDS } from './session';

describe('the candidates of the command line', () => {
  it('has each command once, with the words that type it', () => {
    const list = buildCandidates();
    const keys = list.map((x) => x.key);
    expect(new Set(keys).size).toBe(keys.length);
    const line = list.find((x) => x.key === 'cad:LINE');
    expect(line?.aliases).toEqual(expect.arrayContaining(['LINE', 'L']));
    // the ribbon's tool and the command-line command of the same name are one entry
    expect(list.filter((x) => x.label === 'Line' && x.key.startsWith('cad:'))).toHaveLength(1);
    expect(COMMANDS.every((c) => keys.includes(`cad:${c.names[0]}`))).toBe(true);
  });
  it('still offers a tool hidden from the ribbon', () => {
    const tool = allTools().find((x) => x.shortcut && /^[A-Z]{2}$/.test(x.shortcut));
    expect(tool).toBeTruthy();
    setToolsHidden([tool!.id], true);
    const hit = suggestionsFor(tool!.shortcut!, false, null);
    expect(hit.some((x) => x.aliases.includes(tool!.shortcut!))).toBe(true);
    setToolsHidden([tool!.id], false);
  });
  it('suggests nothing while a command asks for an answer, nor for an empty line that has not the typing', () => {
    expect(suggestionsFor('L', false, { prompt: 'Next point' })).toEqual([]);
    expect(suggestionsFor('', false, null)).toEqual([]);
  });
});
