import { describe, expect, it } from 'vitest';
import { blankStepChoice, groupFields, severalFiles, stepArgs } from './stepByProperty';

describe('STEP by property (decision 1570)', () => {
  it('sends nothing new when nothing is chosen, so the export is as before', () => {
    expect(stepArgs(blankStepChoice())).toEqual({});
    expect(severalFiles(blankStepChoice())).toBe(false);
  });

  it('sends the conditions that are whole, the groups once each, boards and the flat layout', () => {
    const c = {
      ...blankStepChoice(), flat: true, groupBy: ['Material', 'Thickness'], otherGroup: 'thickness, Pset_Wood.Grade',
      where: [
        { field: 'Thickness', op: '=' as const, value: '18' },
        { field: 'Material', op: 'one of' as const, value: 'Oak, MDF' },
        { field: 'Length', op: 'between' as const, value: '300, 900' },
        { field: 'Part type', op: 'exists' as const, value: '' },
        { field: 'Width', op: '>' as const, value: ' ' },
      ],
    };
    expect(groupFields(c)).toEqual(['Material', 'Thickness', 'Pset_Wood.Grade']);
    expect(stepArgs(c)).toEqual({
      where: [
        { field: 'Thickness', op: '=', value: '18' },
        { field: 'Material', op: 'one of', values: ['Oak', 'MDF'] },
        { field: 'Length', op: 'between', values: ['300', '900'] },
        { field: 'Part type', op: 'exists' },
      ],
      groupBy: ['Material', 'Thickness', 'Pset_Wood.Grade'],
      boards: true,
      layout: 'flat',
    });
    expect(severalFiles(c)).toBe(true);
  });
});
