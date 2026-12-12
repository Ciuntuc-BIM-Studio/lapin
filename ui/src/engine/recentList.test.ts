import { beforeEach, describe, expect, it, vi } from 'vitest';
import { clearRecent, forgetRecent, recentProjects } from './files';
import { keepThumb, thumbOf } from './recentThumbs';

class Store {
  map = new Map<string, string>();
  getItem(k: string) { return this.map.get(k) ?? null; }
  setItem(k: string, v: string) { this.map.set(k, v); }
  removeItem(k: string) { this.map.delete(k); }
}
beforeEach(() => { const s = new Store(); s.setItem('lapin.recent', JSON.stringify(['/a.lapin', '/gone.lapin', '/b.lapin'])); vi.stubGlobal('localStorage', s); });

/** Forum topic 257: the start screen's Recent list can lose one project, or all. */
describe('the recent projects list', () => {
  it('takes one project off, with its picture, and keeps the others in order', () => {
    keepThumb('/gone.lapin', 'data:g');
    keepThumb('/a.lapin', 'data:a');
    forgetRecent('/gone.lapin');
    expect(recentProjects()).toEqual(['/a.lapin', '/b.lapin']);
    expect(thumbOf('/gone.lapin')).toBeNull();
    expect(thumbOf('/a.lapin')).toBe('data:a');
  });
  it('clears the list and the pictures', () => {
    keepThumb('/a.lapin', 'data:a');
    clearRecent();
    expect(recentProjects()).toEqual([]);
    expect(thumbOf('/a.lapin')).toBeNull();
  });
});
