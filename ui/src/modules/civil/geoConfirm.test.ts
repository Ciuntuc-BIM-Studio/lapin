import { afterEach, describe, expect, it } from 'vitest';
import { loadLanguage, useLang } from '../../i18n';
import { geoChoices, geoMessage, type GeoCheck } from './geoConfirm';

const offered = [{ id: 'EPSG:3844', name: 'Pulkovo 1942(58) / Stereo 70' }, { id: 'EPSG:25830', name: 'ETRS89 / UTM zone 30N' }, { id: 'EPSG:25829', name: 'ETRS89 / UTM zone 29N' }];

describe('the coordinate system of a georeferenced file (forum topic 645)', () => {
  it('asks nothing when the file names a system that fits, or holds local coordinates', () => {
    expect(geoMessage({ status: 'ok', tied: true, from: 'EPSG:25830' })).toBeNull();
    expect(geoMessage({ status: 'local', tied: false })).toBeNull();
  });

  it('asks when the system is unknown or the coordinates land far away, saying how far', () => {
    const far: GeoCheck = { status: 'inconsistent', tied: true, from: 'EPSG:25829', fromName: 'ETRS89 / UTM zone 29N', distanceKm: 512.34 };
    expect(geoMessage(far)).toContain('512.3 km');
    expect(geoMessage(far)).toContain('ETRS89 / UTM zone 29N');
    expect(geoMessage({ status: 'unknown', tied: false, from: 'EPSG:25830' })).toContain('not tied to the map yet');
    expect(geoMessage({ status: 'unknown', tied: true, from: 'EPSG:25830', fromName: 'ETRS89 / UTM zone 30N', distanceKm: 0.1 })).toContain('0.1 km');
  });

  afterEach(() => useLang.setState({ lang: 'en' }));

  it('says it in the interface\'s language, the name and distance put in', async () => {
    await loadLanguage('ro');
    useLang.setState({ lang: 'ro' });
    const m = geoMessage({ status: 'unknown', tied: true, from: 'EPSG:25830', fromName: 'ETRS89 / UTM zone 30N', distanceKm: 0.1 });
    expect(m).toContain('Fișierul nu numește');
    expect(m).toContain('ETRS89 / UTM zone 30N');
    expect(m).toContain('0.1 km');
  });

  it('offers the system the check reads first, then the project\'s, then Lapin\'s, each once', () => {
    const c: GeoCheck = { status: 'inconsistent', tied: true, from: 'EPSG:25829', fromName: 'ETRS89 / UTM zone 29N', project: 'EPSG:25830', projectName: 'ETRS89 / UTM zone 30N' };
    const list = geoChoices(c, offered);
    expect(list.map((x) => x.value)).toEqual(['EPSG:25829', 'EPSG:25830', 'EPSG:3844']);
    expect(list[0].label).toBe('EPSG:25829 · ETRS89 / UTM zone 29N');
  });
});
