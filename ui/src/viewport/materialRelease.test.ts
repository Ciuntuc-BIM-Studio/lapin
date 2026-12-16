/**
 * Materials let go a moment later (in-app report #330, decision 3701): an edit's old meshes disposed before the new ones were
 * drawn deleted the shader program only they used, and three compiled it again on the next frame (hundreds of milliseconds a
 * program on Windows). Here a material let go is disposed only after RELEASE_MS, so a new material with the same settings
 * drawn in the meantime finds its program still compiled.
 */
import { afterEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { flushMaterials, releaseMaterial, RELEASE_MS, waitingMaterials } from './materialRelease';

afterEach(() => {
  flushMaterials();
  vi.useRealTimers();
});

describe('materials let go a moment later', () => {
  it('disposes a material only once its wait is over', () => {
    vi.useFakeTimers();
    const m = new THREE.MeshStandardMaterial();
    const disposed = vi.fn();
    m.addEventListener('dispose', disposed);
    releaseMaterial(m);
    expect(disposed).not.toHaveBeenCalled();
    expect(waitingMaterials()).toBe(1);
    vi.advanceTimersByTime(RELEASE_MS - 1);
    expect(disposed).not.toHaveBeenCalled();
    vi.advanceTimersByTime(1);
    expect(disposed).toHaveBeenCalledTimes(1);
    expect(waitingMaterials()).toBe(0);
  });

  it('disposes a material let go twice once', () => {
    vi.useFakeTimers();
    const m = new THREE.MeshBasicMaterial();
    const disposed = vi.fn();
    m.addEventListener('dispose', disposed);
    releaseMaterial(m);
    vi.advanceTimersByTime(RELEASE_MS / 2);
    releaseMaterial(m);
    vi.advanceTimersByTime(RELEASE_MS);
    expect(disposed).toHaveBeenCalledTimes(1);
  });

  it('keeps the later ones waiting their own time', () => {
    vi.useFakeTimers();
    const a = new THREE.MeshBasicMaterial(), b = new THREE.MeshBasicMaterial();
    const gone: string[] = [];
    a.addEventListener('dispose', () => gone.push('a'));
    b.addEventListener('dispose', () => gone.push('b'));
    releaseMaterial(a);
    vi.advanceTimersByTime(RELEASE_MS / 2);
    releaseMaterial(b);
    vi.advanceTimersByTime(RELEASE_MS / 2);
    expect(gone).toEqual(['a']);
    vi.advanceTimersByTime(RELEASE_MS);
    expect(gone).toEqual(['a', 'b']);
  });

  it('flushes every waiting material at once when asked', () => {
    const a = new THREE.MeshBasicMaterial(), b = new THREE.LineBasicMaterial();
    releaseMaterial(a);
    releaseMaterial(b);
    expect(flushMaterials()).toBe(2);
    expect(waitingMaterials()).toBe(0);
  });
});
