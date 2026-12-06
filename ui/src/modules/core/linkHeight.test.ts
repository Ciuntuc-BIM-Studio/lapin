import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { LINK_HEIGHTS, linkHeight } from '../../engine/files';
import { linkHeightText, linkPlacing } from './LinksDialog';
import { loadLanguage, translate } from '../../i18n';

const link = (options?: Record<string, unknown>): NodeDto => ({ id: 'l1', type: 'LapinLink', name: 'b', props: { kind: 'lapin', ...(options ? { options } : {}) } } as unknown as NodeDto);

/** A linked project's height (forum topic 394, decision 1221): its altitude kept by default, or a raise of the user's own. */
describe('linked project height', () => {
  it('keeps the altitude by default and sends a raise only when it is the user\'s own', () => {
    expect(LINK_HEIGHTS[0].value).toBe('absolute');
    expect(linkHeight({ elevation: 'absolute', z: '7' })).toEqual({ elevation: 'absolute' });
    expect(linkHeight({ elevation: 'fixed', z: '2.5' })).toEqual({ elevation: 'fixed', z: 2.5 });
    expect(linkHeight({ elevation: 'fixed', z: '' })).toEqual({ elevation: 'fixed', z: 0 });
  });

  it('says in its row how high it stands; a link made before stands origin to origin', () => {
    expect(linkHeightText(link({ x: 0, y: 0, z: 4, elevation: 'absolute' }))).toBe('z +4.00 m, its altitude kept');
    expect(linkHeightText(link({ z: -1.5, elevation: 'fixed' }))).toBe('z −1.50 m');
    expect(linkHeightText(link({ x: 3, y: 0, rotation: 0, mirror: false }))).toBe('z 0.00 m');
    expect(linkPlacing(link()).elevation).toBeUndefined();
  });

  it('is said in Romanian', async () => {
    await loadLanguage('ro');
    expect(translate('z +4.00 m, its altitude kept', 'ro')).toBe('z +4.00 m, altitudinea păstrată');
    expect(translate('Raised by +4.00 m to keep its altitude: its ±0.00 is at +5.00 m, the project\'s at +1.00 m.', 'ro'))
      .toBe('Ridicat cu +4.00 m ca să își păstreze altitudinea: ±0.00 al lui e la +5.00 m, al proiectului la +1.00 m.');
    expect(translate('Placed origin to origin: this project has no altitude (Manage → Location, the base point\'s elevation).', 'ro')).toContain('acest proiect');
  });
});
