import { describe, expect, it } from 'vitest';
import { checkCounts, checkMark, checksSummary, layoutChecks, litSpaces, onStorey, type LayoutCheck, type LayoutReadChecked } from '../architecture/spaceLayout/checks';
import { layoutSummary } from './layout';
import { promptContext, parseNotebook } from './notebook';

/** A layout's checks (docs/plan-space-layout.md §1.7, stage 4): the list beside the plan, what it lights, what a prompt is told. */

const CHECKS: LayoutCheck[] = [
  { need: 'kitchen ~ living: open', kind: 'adjacent', ok: true, why: 'kitchen and living share 4.20 m (open) on P', spaces: ['kitchen', 'living'], storeys: ['P'], line: 9, level: 'need' },
  { need: 'bath over wc', kind: 'over', ok: false, why: 'bath on E is not over wc on P', spaces: ['bath', 'wc'], storeys: ['E', 'P'], line: 10, level: 'need' },
  { need: 'living ≈ 28 m²', kind: 'area', ok: false, why: '15.41 m² net, −45 % of its target (more than 10 %)', spaces: ['living'], storeys: ['P'], line: 4, level: 'target' },
  { need: 'stair in the same place on every storey', kind: 'over', ok: true, why: 'on P, E', spaces: ['stair'], storeys: ['P', 'E'], line: 6, level: 'stair' },
  { need: 'bed width 2.4', kind: 'width', ok: false, why: "1.70 m wide at its narrowest (net): Lapin's indicative minimum for bedroom is 2.40 m (not a norm)", spaces: ['bed'], storeys: ['E'], line: 7, level: 'indicative' },
  { need: 'hall facade S', kind: 'facade', ok: true, why: 'hall has 2.40 m on S', spaces: ['hall'], storeys: [], line: 11, level: 'need' },
];

const READ: LayoutReadChecked = { ok: true, errors: [], warnings: [], axes: { x: [], y: [] }, storeys: [], checks: CHECKS };

describe('a layout\'s checks', () => {
  it('counts the met and failed ones, the indicative ones apart', () => {
    expect(checkCounts(CHECKS)).toEqual({ met: 3, failed: 2, warnings: 1, total: 5 });
    expect(CHECKS.map(checkMark)).toEqual(['✓', '✗', '✗', '✓', '⚠', '✓']);
  });

  it('has none when the layout does not read', () => {
    expect(layoutChecks({ ...READ, ok: false })).toEqual([]);
    expect(layoutChecks(null)).toEqual([]);
    expect(layoutChecks({ ...READ, checks: undefined })).toEqual([]);
    expect(checksSummary({ ...READ, checks: [] })).toBe('');
  });

  it('lights a check\'s spaces on the storeys it is about', () => {
    expect(litSpaces(CHECKS[1], 'E')).toEqual(['bath', 'wc']);
    expect(litSpaces(CHECKS[0], 'E')).toEqual([]);
    expect(litSpaces(CHECKS[5], 'E')).toEqual(['hall']);   // no storey named: every storey
    expect(onStorey(CHECKS[0], 'P')).toBe(true);
    expect(onStorey(CHECKS[0], 'E')).toBe(false);
  });

  it('tells a prompt the count and every failing check with why', () => {
    const s = checksSummary(READ);
    expect(s.split('\n')[0]).toBe('Checks: 3 of 5 met, 1 indicative warning.');
    expect(s).toContain('- bath over wc: bath on E is not over wc on P');
    expect(s).toContain('- living ≈ 28 m²: 15.41 m² net');
    expect(s).toContain('- (indicative) bed width 2.4:');
    expect(s).not.toContain('kitchen ~ living');
  });

  it('goes into the layout cell\'s summary, so a prompt below sees the failing checks', () => {
    const cells = parseNotebook('# %% [layout] id="house"\n# need bath over wc\n# P: x@B [a, b]\n\n# %% [prompt] id="p1"\n# fix the failing checks\n');
    cells[0].layout = READ;
    expect(layoutSummary(cells[0])).toContain('Failing checks');
    const context = promptContext(cells, 'p1', 12_000);
    expect(context).toContain('Space layout (Python name `house`');
    expect(context).toContain('- bath over wc: bath on E is not over wc on P');
  });

  it('is told the same when a prompt above wrote the layout', () => {
    const cells = parseNotebook('# %% [prompt] id="p1" wrote="house"\n# a house\n\n# %% [layout] id="house"\n# P: x@B [a, b]\n\n# %% [prompt] id="p2"\n# fix the failing checks\n');
    cells[1].layout = READ;
    const context = promptContext(cells, 'p2', 12_000);
    expect(context).toContain('Request: a house');
    expect(context).toContain('Space layout (Python name `house`');
    expect(context).toContain('- bath over wc: bath on E is not over wc on P');
  });
});
