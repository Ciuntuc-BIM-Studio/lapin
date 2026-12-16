import { describe, expect, it } from 'vitest';
import { lockedLayerNames, onLockedLayer } from './lockedLayers';
import type { NodeDto } from '../../engine/protocol';

const item = (props: Record<string, unknown>, module = 'drafting'): NodeDto => ({ id: 'a', type: 'IfcAnnotation', name: 'a', parentId: null, px: 0, py: 0, props: props as NodeDto['props'], editable: true, module, storeyId: 's' });

describe('selection on a locked layer (forum topic 540)', () => {
  const locked = lockedLayerNames([{ name: '0', locked: false }, { name: 'Walls', locked: true }, { name: 'Dims', locked: true }]);
  it('lists the locked layers', () => expect([...locked]).toEqual(['Walls', 'Dims']));
  it('knows a drafted item on one', () => {
    expect(onLockedLayer(item({ layer: 'Walls' }), locked)).toBe(true);
    expect(onLockedLayer(item({ layer: 'Free' }), locked)).toBe(false);
    expect(onLockedLayer(item({}), locked)).toBe(false);
    expect(onLockedLayer(item({}), lockedLayerNames([{ name: '0', locked: true }]))).toBe(true);
  });
  it('leaves the model\'s own elements alone', () => {
    expect(onLockedLayer(item({ layer: 'Walls' }, 'architecture'), locked)).toBe(false);
    expect(onLockedLayer(undefined, locked)).toBe(false);
  });
});
