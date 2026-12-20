import { describe, it, expect } from 'vitest';
import { addDepthProvider, depthProviders, addImageTo3DProvider, imageTo3DProviders } from './sculpturalProviders';

describe('sculpturalProviders SDK hooks', () => {
  it('registers and unregisters depth and image-to-3D providers', async () => {
    const offDepth = addDepthProvider({
      id: 'test-depth',
      name: 'Test Depth',
      estimateDepth: async () => ({ pngBase64: 'AAAA', width: 16, height: 16 }),
    });
    expect(depthProviders().some((p) => p.id === 'test-depth')).toBe(true);
    const res = await depthProviders().find((p) => p.id === 'test-depth')!.estimateDepth(new Uint8Array([1, 2, 3]));
    expect(res.width).toBe(16);
    offDepth();
    expect(depthProviders().some((p) => p.id === 'test-depth')).toBe(false);

    const off3d = addImageTo3DProvider({
      id: 'test-3d',
      name: 'Test 3D',
      generateMesh: async () => ({ stlBase64: 'BBBB' }),
    });
    expect(imageTo3DProviders().some((p) => p.id === 'test-3d')).toBe(true);
    off3d();
    expect(imageTo3DProviders().some((p) => p.id === 'test-3d')).toBe(false);
  });

  it('an unregister callback removes only its own registration', () => {
    const first = { id: 'dup', name: 'First', estimateDepth: async () => ({ pngBase64: '', width: 1, height: 1 }) };
    const second = { id: 'dup', name: 'Second', estimateDepth: async () => ({ pngBase64: '', width: 1, height: 1 }) };
    const offFirst = addDepthProvider(first);
    const offSecond = addDepthProvider(second);
    offFirst();
    expect(depthProviders().find((p) => p.id === 'dup')?.name).toBe('Second');
    offSecond();
    expect(depthProviders().some((p) => p.id === 'dup')).toBe(false);

    // The same provider object registered twice: the first callback leaves the second registration.
    const mesh = { id: 'twice', name: 'Twice', generateMesh: async () => ({ stlBase64: '' }) };
    const offA = addImageTo3DProvider(mesh);
    const offB = addImageTo3DProvider(mesh);
    offA();
    expect(imageTo3DProviders().some((p) => p.id === 'twice')).toBe(true);
    offB();
    expect(imageTo3DProviders().some((p) => p.id === 'twice')).toBe(false);
  });
});
