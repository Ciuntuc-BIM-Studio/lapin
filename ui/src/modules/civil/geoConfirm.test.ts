import { afterEach, describe, expect, it, vi } from 'vitest';
import { loadLanguage, useLang } from '../../i18n';
import { confirmRw5, geoChoices, geoMessage, type GeoCheck } from './geoConfirm';
import { useAsk } from '../../shell/AskBox';
import * as session from '../../engine/session';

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

describe('a GNSS job (RW5) against the project (issue #293)', () => {
  afterEach(() => { vi.restoreAllMocks(); useAsk.setState({ asking: null }); });
  const check = (c: GeoCheck) => vi.spyOn(session, 'query').mockResolvedValue(c as never);
  /** Answers the question once it is open: its message, after OK (true) or Cancel. */
  const answer = async (ok: boolean) => {
    await vi.waitFor(() => expect(useAsk.getState().asking).not.toBeNull());
    const q = useAsk.getState().asking!;
    q.resolve(ok ? {} : null);
    return q;
  };

  it('far from the project: only the place is confirmed, no other system is offered', async () => {
    check({ status: 'inconsistent', tied: true, fileCrs: 'EPSG:32632', project: 'EPSG:32632', from: 'EPSG:32632', distanceKm: 199.7 });
    const yes = confirmRw5({ text: 'x' });
    const q = await answer(true);
    expect(q.message).toContain('200 km');
    expect(q.fields).toHaveLength(0);
    expect(await yes).toEqual({ confirm: true });
    useAsk.setState({ asking: null });
    const no = confirmRw5({ text: 'x' });
    await answer(false);
    expect(await no).toBeNull();
  });

  it('asks nothing near the project, or when the project is on a grid of its own (the import says why it cannot)', async () => {
    check({ status: 'ok', tied: true });
    expect(await confirmRw5({ text: 'x' })).toEqual({});
    check({ status: 'inconsistent', tied: true, fileCrs: 'EPSG:32632', project: null, distanceKm: 4000 });
    expect(await confirmRw5({ text: 'x' })).toEqual({});
    expect(useAsk.getState().asking).toBeNull();
  });
});
