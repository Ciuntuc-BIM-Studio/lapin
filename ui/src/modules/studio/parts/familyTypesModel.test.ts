import { describe, expect, it } from 'vitest';
import type { ParamDto } from '../partParamModel';
import { duplicateName, duplicateValues, familyRows, flexReport, rowMode, type FlexAnswer } from './familyTypesModel';

const P = (key: string, more: Partial<ParamDto> = {}): ParamDto => ({ key, label: key, kind: 'length', default: 1, value: 1, instance: true, published: false, ...more });

describe('Family Types', () => {
  const params = [P('W', { default: 1.2 }), P('T', { instance: false, default: 0.02 }), P('Half', { formula: 'W / 2', derived: true })];
  const sizes = [{ name: 'Small', values: { W: 0.6 } }, { name: 'Large', values: { W: 1.8 } }];
  const flex: FlexAnswer = {
    sizes: [
      { name: null, ok: true, values: [{ key: 'W', value: 1.2 }, { key: 'T', value: 0.02 }, { key: 'Half', value: 0.6 }] },
      { name: 'Small', ok: true, values: [{ key: 'W', value: 0.6 }, { key: 'T', value: 0.02 }, { key: 'Half', value: 0.3 }] },
      { name: 'Large', ok: false, reason: 'W is at most 1.5, not 1.8.', values: [{ key: 'W', value: 1.8, problem: 'W is at most 1.5, not 1.8.' }, { key: 'T', value: 0.02 }, { key: 'Half', value: 0.9 }] },
    ],
    test: { name: 'Small', ok: true, own: {}, values: [{ key: 'W', value: 0.6 }, { key: 'T', value: 0.02 }, { key: 'Half', value: 0.3 }] },
  };

  it('tells how each row is edited', () => {
    expect(params.map(rowMode)).toEqual(['size', 'type', 'derived']);
  });

  it('gives each parameter its value for the test, the defaults and every size, the engine\'s values shown', () => {
    const [w, t, half] = familyRows(params, sizes, flex);
    expect(w!.defaults).toEqual({ value: 1.2, set: true });
    expect(w!.sizes.map((c) => c.value)).toEqual([0.6, 1.8]);
    expect(w!.sizes.every((c) => c.set)).toBe(true);
    expect(w!.sizes[1]!.problem).toContain('at most');
    // The test takes Small, which sets W.
    expect(w!.test).toEqual({ value: 0.6, set: true });
    // A type parameter: the same everywhere, set by no size.
    expect(t!.sizes.map((c) => [c.value, c.set])).toEqual([[0.02, false], [0.02, false]]);
    // A formula's row: worked out per size, read-only, its formula kept.
    expect(half!.mode).toBe('derived');
    expect(half!.formula).toBe('W / 2');
    expect(half!.sizes.map((c) => c.value)).toEqual([0.3, 0.9]);
    expect(half!.defaults.set).toBe(false);
  });

  it('shows what it has before the engine answers, and no test column for a part with no placed part', () => {
    const [w] = familyRows(params, sizes, null);
    expect(w!.defaults.value).toBe(1.2);
    expect(w!.sizes.map((c) => c.value)).toEqual([0.6, 1.8]);
    expect(w!.test).toBeNull();
  });

  it('names a duplicate after its size, the first number free', () => {
    expect(duplicateName(sizes, 'Large')).toBe('Large 2');
    expect(duplicateName([...sizes, { name: 'Large 2', values: {} }], 'Large 2')).toBe('Large 3');
    expect(duplicateValues(sizes, 'Small')).toEqual({ W: 0.6 });
    expect(duplicateValues(sizes, 'None')).toEqual({});
  });

  it('reports Flex all sizes: how many build, and each that fails with its reason', () => {
    const r = flexReport(flex, 'Defaults');
    expect(r.ok).toBe(2);
    expect(r.failed).toEqual([{ name: 'Large', reason: 'W is at most 1.5, not 1.8.' }]);
    expect(flexReport({ sizes: [{ name: null, ok: true, problems: ['A step was passed over.'], values: [] }] }, 'Defaults').warned).toEqual([{ name: 'Defaults', problems: ['A step was passed over.'] }]);
  });
});
