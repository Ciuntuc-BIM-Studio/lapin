import { describe, expect, it } from 'vitest';
import { parseNotebook } from './notebook';
import { noteCells, noteItems, remadeMessage } from './note';

const NB = `# %% [markdown] id="intro"
# Beam check

# %% id="calc"

q = 12
lapin.out.value("q", q, "kN/m")

# %% [result] id="loads"

# %% [prompt] id="ask"
# make a table

# %% [refs] id="refs"
beams = lapin.ref.elements("a", "b")
ridge = lapin.ref.edge("c", "ridge")

# %% [markdown] id="empty"

# %% id="blank"
`;

describe('the Note view (decision 3513)', () => {
  it('folds the code, keeps the text, the references and the results, and hides the prompts', () => {
    const items = noteItems(parseNotebook(NB));
    expect(items.map((i) => `${i.kind}:${i.id}`)).toEqual(['markdown:intro', 'code:calc', 'result:loads', 'refs:refs']);
    const code = items[1] as Extract<ReturnType<typeof noteItems>[number], { kind: 'code' }>;
    expect(code.first).toBe('q = 12');
    expect(code.lines).toBe(2);
    expect(items[3]).toEqual({ kind: 'refs', id: 'refs', refs: [{ name: 'beams', kind: 'elements', count: 2 }, { name: 'ridge', kind: 'edge', count: 1, part: 'ridge' }] });
  });

  it('sends the engine every cell but the prompts, and says what a note made again kept', () => {
    expect(noteCells(parseNotebook(NB)).map((c) => `${c.kind}:${c.id}`)).toEqual(['markdown:intro', 'code:calc', 'result:loads', 'refs:refs', 'markdown:empty', 'code:blank']);
    expect(remadeMessage({ created: true, added: 0, kept: [] })).toBeNull();
    expect(remadeMessage({ created: false, added: 2, kept: ['end'] })).toBe('The calculation note was made again from the notebook. Blocks you added, kept: 2. Cells whose text you edited in the document, kept as you wrote them: end.');
  });
});
