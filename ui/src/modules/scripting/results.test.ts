import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { parseNotebook, promptContext, serializeNotebook, splitAnswer } from './notebook';
import {
  chartDrawing,
  codeCells,
  defaultResultId,
  formatNumber,
  insertResultCells,
  niceTicks,
  resultsFromNodes,
  summarize,
  tableTotals,
  valueText,
  withResultSummaries,
  type NotebookResult,
} from './results';

const node = (id: string, props: Record<string, unknown>): NodeDto =>
  ({ id, type: 'LapinNotebookResult', name: '', parentId: null, px: 0, py: 0, props, editable: true } as unknown as NodeDto);

const result = (items: NotebookResult['items'], id = 'loads'): NotebookResult => ({ id, entity: 'e1', source: 'project:calc.py', cell: 'calc', items });

describe('the result cell in the .py (decision 3503)', () => {
  it('is only its marker: read, written back the same, never with content', () => {
    const text = '# %% id="calc"\nlapin.out.value("q", 12, "kN/m")\n\n# %% [result] id="loads"\n\n# %% [markdown] id="m"\n# after\n';
    const cells = parseNotebook(text);
    expect(cells.map((c) => [c.kind, c.id, c.source])).toEqual([['code', 'calc', 'lapin.out.value("q", 12, "kN/m")'], ['result', 'loads', ''], ['markdown', 'm', 'after']]);
    expect(serializeNotebook(cells)).toBe(text);
    // A summary held for a prompt never reaches the file.
    expect(serializeNotebook(withResultSummaries(cells, new Map([['loads', result([{ kind: 'value', name: 'q', value: 12, unit: 'kN/m' }])]])))).toBe(text);
  });

  it('a model answer may end with a result cell', () => {
    expect(splitAnswer('# %%\nx = 1\n# %% [result]\n').map((p) => p.kind)).toEqual(['code', 'result']);
  });
});

describe('a result reaches the window as an entity', () => {
  it('is read from the session nodes of its notebook', () => {
    const nodes = new Map<string, NodeDto>([
      ['e1', node('e1', { source: 'project:calc.py', result: 'loads', cell: 'calc', at: '2026-12-15T10:00:00Z', items: [{ kind: 'md', text: 'ok' }] })],
      ['e2', node('e2', { source: 'mine:other.py', result: 'loads', cell: 'x', items: [] })],
    ]);
    const r = resultsFromNodes(nodes, 'project:calc.py');
    expect([...r.keys()]).toEqual(['loads']);
    expect(r.get('loads')).toMatchObject({ entity: 'e1', cell: 'calc', items: [{ kind: 'md', text: 'ok' }] });
  });
});

describe('what a prompt below a result sees', () => {
  const r = result([
    { kind: 'md', text: '\nAll 12 beams pass: utilisation ≤ 0.87\nmore text' },
    { kind: 'value', name: 'A_slab', value: 84.2, unit: 'm²', label: 'Floor area' },
    { kind: 'table', rows: Array.from({ length: 40 }, (_, i) => [`B${i}`, i]), columns: ['Mark', 'Length'] },
    { kind: 'chart', chartKind: 'line', x: [1, 2], y: [[1, 2]], title: 'M_max' },
    { kind: 'view', view: 'v1', name: 'Plan Ground floor', scale: 100, svg: '<svg/>', w: 1, h: 1 },
  ]);

  it('is its first line, its values with units and the tables size, never the rows', () => {
    const s = summarize(r);
    expect(s.split('\n')).toEqual([
      'All 12 beams pass: utilisation ≤ 0.87',
      'A_slab = 84.2 m² (Floor area)',
      'table: 40 rows × 2 columns (Mark, Length)',
      'chart (line): M_max 2 points',
      'picture of the view Plan Ground floor at 1:100',
    ]);
    expect(s).not.toContain('B39');
    expect(summarize(undefined)).toMatch(/empty/);
  });

  it('goes into the prompt context as the result cell, below the code that wrote it', () => {
    const cells = withResultSummaries(parseNotebook('# %% id="calc"\nx = 1\n# %% [result] id="loads"\n# %% [prompt] id="p"\n# use it\n'), new Map([['loads', r]]));
    const ctx = promptContext(cells, 'p');
    expect(ctx).toContain('Result loads:\nAll 12 beams pass');
    expect(ctx.indexOf('Code:')).toBeLessThan(ctx.indexOf('Result loads'));
    expect(ctx).not.toContain('B39');
  });
});

describe('where a cell writes and where its result cell goes', () => {
  const cells = parseNotebook('# %% id="a"\nx = 1\n# %% [result] id="ra"\n# %% id="b"\ny = 2\n# %% [markdown] id="b-out"\n# taken\n');

  it('defaults to the result cell right below, else <cell>-out, a free id when that one is not a result', () => {
    expect(defaultResultId(cells, 0)).toBe('ra');
    expect(defaultResultId(cells, 2)).toBe('b-out2');
    expect(defaultResultId(parseNotebook('# %% id="c"\nz = 3\n'), 0)).toBe('c-out');
  });

  it('a result written with no cell of its own gets one under its cell, after the results already there', () => {
    const next = insertResultCells(cells, { ra: 'a', more: 'a', 'b-out2': 'b' });
    expect(next.map((c) => `${c.kind}:${c.id}`)).toEqual(['code:a', 'result:ra', 'result:more', 'code:b', 'result:b-out2', 'markdown:b-out']);
    expect(insertResultCells(cells, { ra: 'a' })).toEqual(cells);
    expect(serializeNotebook(next)).toContain('# %% [result] id="more"\n\n# %% id="b"');
  });

  it('the code cells sent to the engine to judge staleness', () => {
    expect(codeCells(cells)).toEqual({ a: 'x = 1', b: 'y = 2' });
  });
});

describe('numbers, tables and charts', () => {
  it('formats numbers without trailing zeros and a length in the project units', () => {
    expect(formatNumber(84.2)).toBe('84.2');
    expect(formatNumber(54)).toBe('54');
    expect(formatNumber(-0.0001)).toBe('0');
    expect(formatNumber(1 / 3)).toBe('0.333');
    expect(valueText({ kind: 'value', name: 'L', value: 2.4, unit: 'm' }, (m) => ({ text: String(m * 1000), unit: 'mm' }))).toEqual({ text: '2400', unit: 'mm' });
    expect(valueText({ kind: 'value', name: 'q', value: 12, unit: 'kN/m' }, () => ({ text: 'x', unit: 'y' }))).toEqual({ text: '12', unit: 'kN/m' });
  });

  it('a total row sums the numeric columns only', () => {
    expect(tableTotals({ kind: 'table', rows: [['B1', 6, 1], ['B2', 4.5, 'x'], ['B3', null, 2]] })).toEqual([null, 10.5, null]);
  });

  it('nice ticks and a chart in its box', () => {
    expect(niceTicks(0, 87)).toEqual([0, 20, 40, 60, 80]);
    const line = chartDrawing({ kind: 'chart', chartKind: 'line', x: [0, 5, 10], y: [[0, 50, 100]] }, 360, 180);
    expect(line.lines[0].startsWith(`M${line.box.x0},${line.box.y1}`)).toBe(true);
    expect(line.lines[0].endsWith(`L${line.box.x1},${line.box.y0}`)).toBe(true);
    const bars = chartDrawing({ kind: 'chart', chartKind: 'bar', x: ['a', 'b'], y: [[1, -1], [2, 2]] });
    expect(bars.bars).toHaveLength(4);
    // Bars stand on zero: a negative one hangs below it.
    const [up, down] = bars.bars.filter((b) => b.series === 0);
    expect(up.y + up.h).toBeCloseTo(down.y, 0);
  });

  it('lays a chart out as the engine draws it in a document (DocumentResultsTests, the same numbers)', () => {
    const line = chartDrawing({ kind: 'chart', chartKind: 'line', x: [0, 2, 4], y: [[0, 10, 5]] });
    expect(line.box).toEqual({ x0: 44, y0: 10, x1: 350, y1: 156 });
    expect(line.lines[0]).toBe('M44,156L197,10L350,83');
    expect(line.yTicks.map((t) => t.y)).toEqual([156, 126.8, 97.6, 68.4, 39.2, 10]);
    expect(line.xTicks.map((t) => t.label)).toEqual(['0', '2', '4']);
    const bars = chartDrawing({ kind: 'chart', chartKind: 'bar', x: ['a', 'b'], y: [[3, -1]] });
    expect(bars.bars).toEqual([{ x: 59.3, y: 10, w: 121.4, h: 109.5, series: 0 }, { x: 212.3, y: 119.5, w: 121.4, h: 36.5, series: 0 }]);
    expect(bars.yTicks.map((t) => t.label)).toEqual(['-1', '0', '1', '2', '3']);
    expect(niceTicks(0, 1)).toEqual([0, 0.2, 0.4, 0.6, 0.8, 1]);
  });
});
