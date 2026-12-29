/**
 * What a field schedule's editor asks of the engine (forum topic 121): every ask of a field's values or of the field model reads
 * every element, so each is made once for a model version and only when someone needs it.
 */

import { beforeEach, describe, expect, it, vi } from 'vitest';

const asked: string[] = [];
vi.mock('../engine/session', async (orig) => {
  const real = await orig<typeof import('../engine/session')>();
  return {
    ...real,
    query: vi.fn(async (name: string, args?: { field?: string }) => {
      asked.push(name === 'fields.values' ? `${name}:${args?.field}` : name);
      if (name === 'fields.values') return { values: [{ value: `v-${args?.field}`, count: 1 }, { value: '', count: 1 }] };
      if (name === 'fields.model') return { elements: 3, sample: 3, groups: [] };
      return null;
    }),
  };
});

import { fieldValuesAt } from './fieldSchedule';
import { useModel } from './FieldPicker';

describe('the engine asks of a schedule\'s editor', () => {
  beforeEach(() => { asked.length = 0; });

  it('asks a field\'s values once for a model version, however often they are wanted', async () => {
    const a = await Promise.all([fieldValuesAt('class', 1), fieldValuesAt('class', 1), fieldValuesAt('type', 1)]);
    await fieldValuesAt('class', 1);
    expect(a[0]).toEqual(['v-class']);
    expect(asked).toEqual(['fields.values:class', 'fields.values:type']);
  });

  it('asks again when the model changed', async () => {
    await fieldValuesAt('class', 2);
    await fieldValuesAt('class', 3);
    expect(asked).toEqual(['fields.values:class', 'fields.values:class']);
  });

  it('shares one field model for a version', async () => {
    useModel.setState({ version: -1, model: null });
    useModel.getState().load(5);
    useModel.getState().load(5);
    await vi.waitFor(() => expect(useModel.getState().model?.elements).toBe(3));
    expect(asked).toEqual(['fields.model']);
  });
});
