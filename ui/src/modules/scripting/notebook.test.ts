import { describe, expect, it } from 'vitest';
import {
  codeContextAbove,
  combineCodeCells,
  createCell,
  hasCellMarkers,
  insertCellAt,
  applyAnswer,
  contextBudgetFor,
  moveCell,
  ownedAnswerIds,
  promptContext,
  renameCellId,
  splitAnswer,
  parseNotebook,
  removeCell,
  serializeNotebook,
  targetCodeCellIndex,
} from './notebook';

describe('notebook percent-format parser & serializer', () => {
  it('opens a plain .py script as a single code cell and serializes it back unchanged', () => {
    const plain = 'x = 5\nprint(x)\n';
    expect(hasCellMarkers(plain)).toBe(false);
    const cells = parseNotebook(plain);
    expect(cells).toHaveLength(1);
    expect(cells[0].kind).toBe('code');
    expect(cells[0].source).toBe(plain);
    expect(serializeNotebook(cells)).toBe(plain);
  });

  it('round-trips markdown, prompt, and code cells cleanly', () => {
    const src = [
      '# %% [markdown]',
      '# ## Walls',
      '# Draws a perimeter.',
      '',
      '# %% [prompt]',
      '# Create 4 walls of height 3m',
      '',
      '# %%',
      'h = 3.0',
      'print(h)',
      '',
    ].join('\n');

    const cells = parseNotebook(src);
    expect(cells.map((c) => c.kind)).toEqual(['markdown', 'prompt', 'code']);
    expect(cells[0].source).toBe('## Walls\nDraws a perimeter.');
    expect(cells[1].source).toBe('Create 4 walls of height 3m');
    expect(cells[2].source).toBe('h = 3.0\nprint(h)');

    const reparsed = parseNotebook(serializeNotebook(cells));
    expect(reparsed.map((c) => ({ kind: c.kind, source: c.source }))).toEqual(
      cells.map((c) => ({ kind: c.kind, source: c.source })),
    );
  });

  it('preserves a leading plugin header before the first # %% as a code cell', () => {
    const src = '# lapin: tool=Walls\n\n# %% [markdown]\n# Docs\n\n# %%\nprint(1)\n';
    const cells = parseNotebook(src);
    expect(cells.map((c) => c.kind)).toEqual(['code', 'markdown', 'code']);
    expect(cells[0].source).toBe('# lapin: tool=Walls');
  });

  it('combines only non-empty code cells for Run All', () => {
    const cells = [
      createCell('markdown', '# Title'),
      createCell('code', 'a = 1'),
      createCell('prompt', 'add b'),
      createCell('code', 'b = a + 2'),
    ];
    expect(combineCodeCells(cells)).toBe('a = 1\n\nb = a + 2');
  });

  it('finds target code cell right after a prompt cell and collects code context above', () => {
    const c1 = createCell('code', 'storey = "s1"');
    const p1 = createCell('prompt', 'make a wall');
    const c2 = createCell('code', 'w = 1');
    const cells = [c1, p1, c2];

    expect(targetCodeCellIndex(cells, 1)).toBe(2);
    expect(targetCodeCellIndex([c1, p1], 1)).toBeNull();
    expect(codeContextAbove(cells, p1.id)).toContain('storey = "s1"');
    expect(codeContextAbove(cells, p1.id)).not.toContain('w = 1');
  });

  it('supports inserting, moving, and removing cells while keeping at least one cell', () => {
    const a = createCell('code', 'a');
    const b = createCell('markdown', 'b');
    const c = createCell('prompt', 'c');
    let list = insertCellAt([a], 1, b);
    list = insertCellAt(list, 2, c);
    expect(list.map((x) => x.source)).toEqual(['a', 'b', 'c']);

    list = moveCell(list, 2, -1);
    expect(list.map((x) => x.source)).toEqual(['a', 'c', 'b']);

    list = removeCell([a], a.id);
    expect(list).toHaveLength(1);
    expect(list[0].kind).toBe('code');
  });
});

describe('stable cell ids on the markers (decision 3500)', () => {
  it('reads and writes ids, flags, wrote and keeps unknown metadata', () => {
    const src = [
      '# %% [markdown] id="intro"',
      '# Hello',
      '',
      '# %% [prompt] id="p1" wrote="a1,a2" nocontext keep="me" other',
      '# make beams',
      '',
      '# %% id="a1" append',
      'x = 1',
      '',
      '# %% id="a2"',
      'y = 2',
      '',
    ].join('\n');
    const cells = parseNotebook(src);
    expect(cells.map((c) => c.id)).toEqual(['intro', 'p1', 'a1', 'a2']);
    expect(cells[1].wrote).toEqual(['a1', 'a2']);
    expect(cells[1].noContext).toBe(true);
    expect(cells[1].extraMeta).toEqual(['keep="me"', 'other']);
    expect(cells[2].runMode).toBe('append');
    expect(serializeNotebook(cells)).toBe(src);
  });

  it('gives cells without an id a unique 4-character one and writes it on save', () => {
    const cells = parseNotebook('# %%\na = 1\n\n# %% id="zzzz"\nb = 2\n\n# %%\nc = 3\n');
    expect(cells[1].id).toBe('zzzz');
    for (const c of cells) expect(c.id).toMatch(/^[a-z0-9]{4}$/);
    expect(new Set(cells.map((c) => c.id)).size).toBe(3);
    const out = serializeNotebook(cells);
    expect(parseNotebook(out).map((c) => c.id)).toEqual(cells.map((c) => c.id));
  });

  it('a duplicated id in the file is made new for the second cell', () => {
    const cells = parseNotebook('# %% id="same"\na\n\n# %% id="same"\nb\n');
    expect(cells[0].id).toBe('same');
    expect(cells[1].id).not.toBe('same');
  });

  it('a lone cell with metadata keeps its marker; a plain file stays plain', () => {
    const cells = parseNotebook('# %% id="solo" nocontext\nprint(1)\n');
    expect(serializeNotebook(cells)).toBe('# %% id="solo" nocontext\nprint(1)\n');
    expect(serializeNotebook(parseNotebook('print(1)\n'))).toBe('print(1)\n');
  });

  it('renames an id, validated and unique, and a prompt follows it', () => {
    const cells = parseNotebook('# %% [prompt] id="p1" wrote="a1"\n# go\n\n# %% id="a1"\nx\n\n# %% id="b2"\ny\n');
    expect(renameCellId(cells, 'a1', 'b2').error).toBe('taken');
    expect(renameCellId(cells, 'a1', 'has space').error).toBe('invalid');
    const r = renameCellId(cells, 'a1', 'loads');
    expect(r.error).toBeUndefined();
    expect(r.cells.map((c) => c.id)).toEqual(['p1', 'loads', 'b2']);
    expect(r.cells[0].wrote).toEqual(['loads']);
  });
});

describe('promptContext (decision 3501)', () => {
  const nb = [
    '# %% [markdown] id="m1"',
    '# ## Loads',
    '# Dead load 5 kN/m2',
    '',
    '# %% id="c1"',
    'g = 5',
    '',
    '# %% [prompt] id="p1" wrote="w1,w2"',
    '# columns every 4 m',
    '',
    '# %% [markdown] id="w1"',
    '# Columns on a grid.',
    '',
    '# %% id="w2"',
    'lapin.structure.add_column()',
    '',
    '# %% id="skip" nocontext',
    'secret = 1',
    '',
    '# %% [prompt] id="p2"',
    '# now beams',
    '',
    '# %% id="below"',
    'later = 1',
    '',
  ].join('\n');

  it('sends every cell above in order: notes, request with its answer, code; skips nocontext and cells below', () => {
    const cells = parseNotebook(nb);
    const ctx = promptContext(cells, 'p2');
    expect(ctx).toContain('Note:\n## Loads\nDead load 5 kN/m2');
    expect(ctx).toContain('Code:\n```python\ng = 5\n```');
    expect(ctx).toContain('Request: columns every 4 m\nAnswer:\nNote:\nColumns on a grid.\n```python\nlapin.structure.add_column()\n```');
    expect(ctx).not.toContain('secret');
    expect(ctx).not.toContain('later');
    expect(ctx).not.toContain('now beams');
    // the answer cells are not repeated as plain code
    expect(ctx.match(/add_column/g)).toHaveLength(1);
    expect(ctx.indexOf('Loads')).toBeLessThan(ctx.indexOf('g = 5'));
    expect(ctx.indexOf('g = 5')).toBeLessThan(ctx.indexOf('Request'));
  });

  it('falls back to the code cell right below a prompt that remembers nothing', () => {
    const cells = parseNotebook('# %% [prompt]\n# a wall\n\n# %%\nw = 1\n\n# %% [prompt] id="q"\n# next\n');
    const ctx = promptContext(cells, 'q');
    expect(ctx).toContain('Request: a wall\nAnswer:\n```python\nw = 1\n```');
  });

  it('shrinks older cells to a first line, then drops them, and says how many', () => {
    const big = (n: number) => `# %% id="k${n}"\nvalue_${n} = 1\n${'x = 1\n'.repeat(60)}`;
    const src = [1, 2, 3, 4, 5, 6].map(big).join('\n') + '\n# %% [prompt] id="pp"\n# go\n';
    const cells = parseNotebook(src);
    const ctx = promptContext(cells, 'pp', 600);
    expect(ctx.length).toBeLessThanOrEqual(600);
    expect(ctx).toContain('Code:\n```python\nvalue_6 = 1\nx = 1');
    expect(ctx).toContain('Code: value_5 = 1 …');
    expect(ctx).not.toContain('left out');
    const tiny = promptContext(cells, 'pp', 100);
    expect(tiny).toMatch(/earlier cells? left out/);
  });

  it('gives small models a smaller budget', () => {
    expect(contextBudgetFor('qwen2.5-coder:7b')).toBeLessThan(contextBudgetFor('qwen3-coder:30b'));
    expect(contextBudgetFor(null)).toBe(12_000);
  });
});

describe('multi-cell answers', () => {
  it('splits an answer at its markers', () => {
    expect(splitAnswer('x = 1')).toEqual([{ kind: 'code', source: 'x = 1' }]);
    expect(splitAnswer('# %% [markdown]\n# Why\n\n# %%\ny = 2\n')).toEqual([
      { kind: 'markdown', source: 'Why' },
      { kind: 'code', source: 'y = 2' },
    ]);
    expect(splitAnswer('')).toEqual([{ kind: 'code', source: '' }]);
  });

  it('replaces what the prompt wrote before, keeping ids by position, and remembers the new ones', () => {
    const cells = parseNotebook('# %% [prompt] id="p1"\n# go\n\n# %% id="a1"\nold\n\n# %% id="keep"\nother\n');
    expect(ownedAnswerIds(cells, 0)).toEqual(['a1']);
    const first = applyAnswer(cells, 'p1', ['a1'], splitAnswer('# %% [markdown]\n# note\n\n# %%\nnew = 1'));
    expect(first.cells.map((c) => c.kind)).toEqual(['prompt', 'markdown', 'code', 'code']);
    expect(first.cells[0].wrote).toEqual(first.ids);
    expect(first.cells[3].id).toBe('keep');
    expect(first.ids).toHaveLength(2);
    // regenerate with one cell: both old answer cells go
    expect(ownedAnswerIds(first.cells, 0)).toEqual(first.ids);
    const second = applyAnswer(first.cells, 'p1', first.ids, splitAnswer('only = 1'));
    expect(second.cells.map((c) => c.source)).toEqual(['go', 'only = 1', 'other']);
    expect(second.cells[0].wrote).toEqual(second.ids);
    // the file round-trips with the remembered ids
    const reread = parseNotebook(serializeNotebook(second.cells));
    expect(ownedAnswerIds(reread, 0)).toEqual(second.ids);
  });
});
