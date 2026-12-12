import { describe, expect, it } from 'vitest';
import { buildCandidates, suggestionsFor } from './suggestSources';
import { exactMatch } from './suggest';
import { setToolsHidden } from '../../app/hiddenTools';
import { allTools } from '../../platform/modules';
import { COMMANDS, useCad } from './session';

describe('the candidates of the command line', () => {
  it('has each command once, with the words that type it', () => {
    const list = buildCandidates();
    const keys = list.map((x) => x.key);
    expect(new Set(keys).size).toBe(keys.length);
    const line = list.find((x) => x.key === 'cad:LINE');
    expect(line?.aliases).toEqual(expect.arrayContaining(['LINE', 'L']));
    // the ribbon's tool and the command-line command of the same name are one entry
    expect(list.filter((x) => x.label === 'Line' && x.key.startsWith('cad:'))).toHaveLength(1);
    // every command-line command is still reached by its word (a few are folded into the tool of their name)
    expect(COMMANDS.filter((c) => !c.names.some((n) => exactMatch(n, list)))).toEqual([]);
  });
  it('offers a pulldown and the tool of its own name as one row (Wall, Join walls), with the words of both and the tab it is on', () => {
    const list = buildCandidates();
    for (const label of ['Wall', 'Join walls']) {
      const rows = list.filter((x) => x.label === label && x.source.startsWith('Architecture'));
      expect(rows, label).toHaveLength(1);
    }
    const wall = list.find((x) => x.key === 'cmd:architecture.wall');
    expect(wall?.aliases).toContain('WA');
    expect(wall?.source).toBe('Architecture · Build');
    // no two rows of one name from the one tab
    const seen = new Set<string>();
    for (const x of list) { const k = `${x.label}|${x.source}`; if (x.source.includes('·')) { expect(seen.has(k), k).toBe(false); seen.add(k); } }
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

describe('Enter on a command\'s name in the interface\'s language (in-app report #255)', () => {
  it('runs the command the list shows for "testo" in Italian, as picking its row does; TX still runs the Text tool', async () => {
    const { setLang } = await import('../../i18n');
    const { submit, cancel } = await import('./session');
    const { useUi } = await import('../../app/store');
    await import('../../app/commands');
    await setLang('it');
    try {
      for (const word of ['testo', 'Testo', 'TX']) {
        cancel(true);
        useUi.setState({ tool: null });
        useCad.setState({ history: [] });
        await submit(word);
        const ran = useUi.getState().tool === 'drafting.text' || useCad.getState().command === 'TEXT';
        expect(ran, word).toBe(true);
        expect(useCad.getState().history.join('\n'), word).not.toMatch(/Unknown command/);
      }
      cancel(true);
      useCad.setState({ history: [] });
      await submit('nonsenseword');
      expect(useCad.getState().history.join('\n')).toMatch(/Unknown command/);
    } finally {
      await setLang('en');
      cancel(true);
      useUi.setState({ tool: null });
    }
  }, 30000);
});
