import { describe, expect, it } from 'vitest';
import { combineCodeCells, parseNotebook, promptContext, runCode, serializeNotebook, type NotebookCell } from './notebook';
import { calcInputsAbove, calcNames, calcPython, calcSummary, kernelNumbers, nameParts, partsText, supText, type CalcResult } from './calc';
import { noteCells, noteItems } from './note';

/** Calculation cells (docs/plan-python-notebook-2.md §5.1, stage 7, decision 3506). */

const FILE = `# %% [markdown] id="intro"
# ## Beam B1

# %% [calc] id="beam"
# # Loads
# L = 6.0 m
# q = 12 kN/m
#
# M = q·L²/8 | kNm

# %% id="use"
print(M / 1000)
`;

const RESULT: CalcResult = {
  lines: [
    { line: 1, kind: 'text', text: 'Loads' },
    { line: 2, kind: 'assign', name: 'L', text: 'L = 6.0 m', si: 6, value: 6, unit: 'm', display: '6.0 m', parts: [{ t: 'name', s: 'L' }, { t: 'op', s: ' = ' }, { t: 'num', s: '6.0' }, { t: 'unit', s: ' m' }] },
    { line: 3, kind: 'assign', name: 'q', text: 'q = 12 kN/m', si: 12000, value: 12, unit: 'kN/m', display: '12.0 kN/m' },
    { line: 4, kind: 'blank', text: '' },
    { line: 5, kind: 'assign', name: 'M', text: 'M = q·L²/8 = 12 kN/m · (6.0 m)² / 8 = 54.0 kNm', si: 54000, value: 54, unit: 'kNm', display: '54.0 kNm' },
  ],
  values: { L: { si: 6, unit: 'm', value: 6, display: '6.0 m' }, q: { si: 12000, unit: 'kN/m', value: 12, display: '12.0 kN/m' }, M: { si: 54000, unit: 'kNm', value: 54, display: '54.0 kNm' } },
  errors: 0,
};

describe('calc cells in the .py file', () => {
  it('read as a calc cell with its lines uncommented, and written back byte for byte', () => {
    const cells = parseNotebook(FILE);
    expect(cells.map((c) => c.kind)).toEqual(['markdown', 'calc', 'code']);
    expect(cells[1].id).toBe('beam');
    expect(cells[1].source).toBe('# Loads\nL = 6.0 m\nq = 12 kN/m\n\nM = q·L²/8 | kNm');
    expect(serializeNotebook(cells)).toBe(FILE);
  });

  it('never write what was computed into the file', () => {
    const cells = parseNotebook(FILE).map((c) => (c.kind === 'calc' ? { ...c, calc: RESULT, calcInputs: { n: 2 } } : c));
    expect(serializeNotebook(cells)).toBe(FILE);
  });

  it('run in the kernel as lapin.calc.run with their id and lines, in their place in a Run all', () => {
    const cells = parseNotebook(FILE);
    expect(calcPython(cells[1])).toBe('lapin.calc.run("beam", "# Loads\\nL = 6.0 m\\nq = 12 kN/m\\n\\nM = q·L²/8 | kNm")');
    expect(runCode(cells[0])).toBeNull();
    expect(runCode(cells[1])).toBe(calcPython(cells[1]));
    expect(combineCodeCells(cells)).toBe(`${calcPython(cells[1])}\n\nprint(M / 1000)`);
  });
});

describe('calc values', () => {
  it('pass from the cells above, with their units, when Python is not there', () => {
    expect(calcInputsAbove(cells(), 2)).toEqual({ L: { si: 6, unit: 'm' }, q: { si: 12000, unit: 'kN/m' }, M: { si: 54000, unit: 'kNm' } });
    expect(calcInputsAbove(cells(), 1)).toEqual({});
  });

  it('read Python\'s numbers from the kernel\'s names', () => {
    expect(kernelNumbers([
      { name: 'n', type: 'int', preview: '3' }, { name: 'x', type: 'float', preview: '0.25' }, { name: 's', type: 'str', preview: "'a'" },
      { name: 'bad', type: 'float', preview: 'nan' }, { name: 'walls', type: 'list', preview: '[1]' },
    ])).toEqual({ n: 3, x: 0.25 });
  });

  it('are named from the lines that define them', () => {
    expect(calcNames('# L = note\nL = 6 m\nq=12 kN/m\nσ_Ed = 3 MPa\nx == 2\n2 * q\nL = 7 m')).toEqual(['L', 'q', 'σ_Ed']);
  });
});

describe('a calc line shown', () => {
  it('raises its exponents and lowers its subscripts', () => {
    expect(supText('2')).toBe('²');
    expect(supText('-1')).toBe('⁻¹');
    expect(supText('n+1')).toBe('^(n+1)');
    expect(supText('n')).toBe('^n');
    expect(partsText([{ t: 'name', s: 'L' }, { t: 'sup', s: '2' }, { t: 'op', s: '/' }, { t: 'num', s: '8' }])).toBe('L²/8');
    expect(nameParts('M_Ed')).toEqual({ base: 'M', sub: 'Ed' });
    expect(nameParts('L')).toEqual({ base: 'L', sub: null });
    expect(nameParts('_x')).toEqual({ base: '_x', sub: null });
  });

  it('is what a prompt below sees: the lines with their values, and the names Python gets', () => {
    const c = cells();
    expect(calcSummary(c[1])).toBe('# Loads\nL = 6.0 m\nq = 12 kN/m\nM = q·L²/8 = 12 kN/m · (6.0 m)² / 8 = 54.0 kNm');
    // Not computed yet: its source.
    expect(calcSummary({ source: 'a = 1\n\nb = 2', calc: null })).toBe('a = 1\nb = 2');
    const ctx = promptContext(c, c[3].id);
    expect(ctx).toContain('Calculation (its names are Python floats in SI below it: L, q, M):');
    expect(ctx).toContain('M = q·L²/8 = 12 kN/m · (6.0 m)² / 8 = 54.0 kNm');
  });

  it('is in the Note view and goes to Make a document with the Python values it read', () => {
    const c = cells().map((x) => (x.id === 'beam' ? { ...x, calcInputs: { n: 2 } } : x));
    expect(noteItems(c).map((i) => i.kind)).toEqual(['markdown', 'calc', 'calc', 'code']);
    const sent = noteCells(c);
    expect(sent[1]).toEqual({ kind: 'calc', id: 'beam', source: c[1].source, inputs: { n: 2 } });
    expect(sent[2]).toEqual({ kind: 'calc', id: 'next', source: 'M2 = M * 2' });
  });
});

function cells(): NotebookCell[] {
  const c = parseNotebook(FILE);
  return [c[0], { ...c[1], calc: RESULT }, { ...c[1], id: 'next', source: 'M2 = M * 2', calc: null }, c[2]];
}
