import { describe, expect, it } from 'vitest';
import { combineCodeCells, parseNotebook, promptContext, runCode, serializeNotebook } from './notebook';
import { adjustRows, ghostLines, layoutName, layoutPicture, layoutPython, layoutSummary, spaceColor, type LayoutAdjust, type LayoutRead } from './layout';

/** Space layout cells (docs/plan-space-layout.md, stage 1): kept as comments in the `.py`, run as `lapin.layout.cell`, drawn read-only. */

const FILE = `# %% [calc] id="axes"
# bay = 4.20 m

# %% [layout] id="house"
# x: A=0, B=+bay, C=+3.60
# y: 1=0, 2=+3.60, 3=+4.20
#
# P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]

# %% id="build"
built = build(house)
`;

const READ: LayoutRead = {
  ok: true,
  errors: [],
  warnings: [],
  axes: { x: [{ name: 'A', at: 0 }, { name: 'B', at: 4.2 }], y: [{ name: '1', at: 0 }, { name: '2', at: 3.6 }] },
  storeys: [{
    name: 'P', roomArea: 15.12, outdoorArea: 0,
    spaces: [
      { id: 'kitchen', kind: 'room', function: 'Kitchen', name: 'Kitchen', target: 12, area: 15.12, rects: [[0, 0, 4.2, 3.6]], outline: [[[0, 0], [4.2, 0], [4.2, 3.6], [0, 3.6]]], seed: [2.1, 1.8], connected: true },
    ],
    segments: [
      { a: [0, 0], b: [4.2, 0], low: 'outside', high: 'kitchen', role: 'shell', override: false },
      { a: [4.2, 0], b: [4.2, 3.6], low: 'kitchen', high: 'hall', role: 'structural', override: false },
      { a: [0, 3.6], b: [4.2, 3.6], low: 'kitchen', high: 'living', role: 'open', override: true },
    ],
    runs: [],
    silhouette: { loops: [{ points: [[0, 0], [4.2, 0], [4.2, 3.6], [0, 3.6]], hole: false, area: 15.12 }], area: 15.12, tees: [] },
  }],
};

describe('a layout cell', () => {
  it('reads and writes back byte for byte, its lines commented so the file stays Python', () => {
    const cells = parseNotebook(FILE);
    expect(cells.map((c) => c.kind)).toEqual(['calc', 'layout', 'code']);
    expect(cells[1].id).toBe('house');
    expect(cells[1].source).toBe('x: A=0, B=+bay, C=+3.60\ny: 1=0, 2=+3.60, 3=+4.20\n\nP: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]');
    expect(serializeNotebook(cells)).toBe(FILE);
  });

  it('runs as lapin.layout.cell, binding its id', () => {
    const cells = parseNotebook(FILE);
    expect(runCode(cells[1])).toBe(layoutPython(cells[1]));
    expect(layoutPython({ id: 'house', source: 'P: x@1 [a, b]' })).toBe('lapin.layout.cell("house", "P: x@1 [a, b]")');
    expect(combineCodeCells(cells)).toContain('lapin.layout.cell("house"');
    expect(layoutName('house')).toBe('house');
    expect(layoutName('k7-f2')).toBe('layout_k7_f2');
  });

  it('is described to a prompt below it: its text, its name, its spaces once read', () => {
    const cells = parseNotebook(FILE);
    const ctx = promptContext([...cells, { ...cells[2], id: 'p', kind: 'prompt', source: 'add doors' }], 'p');
    expect(ctx).toContain('Space layout (Python name `house`');
    expect(ctx).toContain('P: x@B [ y@2 [kitchen, living]');
    expect(layoutSummary({ ...cells[1], layout: READ })).toContain('P: kitchen 15.1 m²');
    expect(layoutSummary({ ...cells[1], layout: { ...READ, ok: false, errors: [{ line: 3, col: 1, message: 'x@1 cuts in 2 parts' }], storeys: [] } })).toContain('error line 3: x@1 cuts in 2 parts');
  });

  it('draws a storey: cells by space, inner boundaries by role, the silhouette, labels and axes', () => {
    const pic = layoutPicture(READ, 0)!;
    expect(pic.cells).toEqual([{ x: 0, y: -3.6, w: 4.2, h: 3.6, fill: spaceColor({ id: 'kitchen', kind: 'room' }), id: 'kitchen' }]);
    expect(pic.lines.map((l) => l.role)).toEqual(['structural', 'open']);
    expect(pic.silhouette).toEqual(['M0 0 L4.2 0 L4.2 -3.6 L0 -3.6 Z']);
    expect(pic.labels[0]).toEqual({ x: 2.1, y: -1.8, text: 'Kitchen', sub: '15.1 m² / 12' });
    expect(pic.axes.map((a) => a.name)).toEqual(['A', 'B', '1', '2']);
    expect(layoutPicture(READ, 3)).toBeNull();
    expect(spaceColor({ id: 'terrace', kind: 'outdoor' })).toBe('#cfe8c4');
  });
});

/** Adjust's proposal (stage 3, decision 3588) drawn over the drawing: its lines dashed, those that moved marked. */
describe('the Adjust ghost', () => {
  const proposal: LayoutRead = {
    ...READ,
    storeys: [{
      ...READ.storeys[0],
      segments: [
        { a: [0, 0], b: [4.2, 0], low: 'outside', high: 'kitchen', role: 'shell', override: false },
        { a: [4.2, 0], b: [4.2, 3.2], low: 'kitchen', high: 'hall', role: 'structural', override: false },
        { a: [0, 3.2], b: [4.2, 3.2], low: 'kitchen', high: 'living', role: 'open', override: true },
        { a: [0, 3.2], b: [0, 9], low: 'outside', high: 'living', role: 'none', override: false },
      ],
    }],
  };

  it('draws every line of the proposal with a role, y turned down, marking those not in the drawing', () => {
    const g = ghostLines(READ, proposal, 0);
    expect(g).toHaveLength(3);
    expect(g[0]).toEqual({ x1: 0, y1: -0, x2: 4.2, y2: -0, role: 'shell', moved: false });
    expect(g.filter((x) => x.moved).map((x) => x.role)).toEqual(['structural', 'open']);
    expect(g[2].y1).toBe(-3.2);
  });

  it('matches the storey by its name and draws nothing for a storey the proposal lacks', () => {
    expect(ghostLines(READ, { ...proposal, storeys: [{ ...proposal.storeys[0], name: 'E' }] }, 0)).toEqual([]);
    expect(ghostLines(READ, proposal, 3)).toEqual([]);
  });

  it('reports the spaces with a target or a change, per storey', () => {
    const space = (id: string, storey: string, target: number | null, before: number, after: number) => ({
      storey, id, name: id, kind: 'room', function: '', target, before, after, locked: false,
      width: { before: 3, after: 3, min: 2 }, ratio: { before: 1, after: 1, max: 2 },
    });
    const adjust: LayoutAdjust = {
      ok: true, errors: [], text: 'P: kitchen', unmet: [], moved: [], score: { before: 2, after: 1 }, sameTopology: true, ms: 3,
      spaces: [space('kitchen', 'P', 13, 15.1, 13.2), space('stair', 'P', null, 7, 7), space('hall', 'P', null, 6, 6.4), space('bed', 'E', 12, 10, 11.9)],
    };
    expect(adjustRows(adjust, 'P').map((r) => [r.id, r.target, r.after])).toEqual([['kitchen', 13, 13.2], ['hall', null, 6.4]]);
    expect(adjustRows(adjust, 'E').map((r) => r.id)).toEqual(['bed']);
  });
});
