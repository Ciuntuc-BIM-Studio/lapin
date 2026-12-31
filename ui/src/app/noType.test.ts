import { beforeEach, describe, expect, it } from 'vitest';
import { NO_TYPE, NO_TYPE_DEFAULTS, setNoTypeLayer, typeArgs, typeIdOf, useNoType } from './noType';

describe('No type in the Wall and Floor tools (forum chat, Akani 18.12.2026)', () => {
  beforeEach(() => useNoType.setState({ wall: { ...NO_TYPE_DEFAULTS.wall }, slab: { ...NO_TYPE_DEFAULTS.slab } }));

  it('asks for an element of no type with the layer chosen, a type by its id, or nothing', () => {
    expect(typeArgs(NO_TYPE, 'wall')).toEqual({ noType: true, thickness: 0.25 });
    setNoTypeLayer('slab', { thickness: 0.18, material: 'Timber' });
    expect(typeArgs(NO_TYPE, 'slab')).toEqual({ noType: true, thickness: 0.18, material: 'Timber' });
    expect(typeArgs('t1', 'wall')).toEqual({ typeId: 't1' });
    expect(typeArgs(null, 'wall')).toEqual({});
  });

  it('is never taken for a type id', () => {
    expect(typeIdOf(NO_TYPE)).toBeNull();
    expect(typeIdOf('t1')).toBe('t1');
    expect(typeIdOf(null)).toBeNull();
  });
});
