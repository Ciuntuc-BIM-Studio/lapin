import { describe, expect, it } from 'vitest';
import { cableText, checkText, coordinationText, deviceText, diversityText, fmt, laidText, parseCapacity, parseDiversity, parseMethods, parseRatings, type DeviceInfo } from './electrical';

describe('the electrical calculation in Properties (decisions 3258–3260)', () => {
  it('says a circuit\'s check in one line', () => {
    expect(checkText({ dropPercent: 0.785978, limit: 5, ok: true })).toBe('ΔU 0.79 % ≤ 5 %');
    expect(checkText({ dropPercent: 3.411436, limit: 3, ok: false })).toBe('ΔU 3.41 % > 3 %');
    expect(fmt(11.111, 1)).toBe('11.1');
  });

  it('reads and writes a board diversity table as circuits:factor', () => {
    const rows: [number, number][] = [[1, 1], [2, 0.9], [4, 0.8]];
    expect(diversityText(rows)).toBe('1:1, 2:0.9, 4:0.8');
    expect(parseDiversity('1:1, 2:0.9, 4:0.8')).toEqual(rows);
    expect(parseDiversity('1:1, 2:1.2')).toBeNull();
    expect(parseDiversity('two:0.9')).toBeNull();
    expect(parseDiversity('')).toBeNull();
  });
});

describe('the cables against their current (decision 3270)', () => {
  it('says a cable\'s check and what would do in one line', () => {
    expect(cableText({ current: 10, capacity: 20, suggested: 1.5, cableOk: true })).toBe('10 A ≤ 20 A · 1.5 mm² would do');
    expect(cableText({ current: 30.434783, capacity: 20, suggested: 6, cableOk: false })).toBe('30.4 A > 20 A · 6 mm² needed');
    expect(cableText({ current: 39.1, capacity: 32, suggested: null, cableOk: false })).toBe('39.1 A > 32 A · over the table');
    expect(cableText({ current: 0, capacity: null, suggested: null, cableOk: true })).toBe('');
  });

  it('reads a cable table as section:current', () => {
    expect(parseCapacity('1.5:16, 2.5:20')).toEqual([[1.5, 16], [2.5, 20]]);
    expect(parseCapacity('0.2:5')).toBeNull();
    expect(parseCapacity('1.5:x')).toBeNull();
  });
});

describe('protection and installation (E3, decisions 3369–3370)', () => {
  const device: DeviceInfo = { kind: 'mcb', rated: 16, curve: 'B', breaking: null, residual: null, ib: 10, iz: 20, i2: 23.2, i2Limit: 1.45, faultCurrent: null, ibOk: true, izOk: true, i2Ok: true, breakingOk: null, ok: true };

  it('names a device as the engine does', () => {
    expect(deviceText(device)).toBe('B16');
    expect(deviceText({ kind: 'rcbo', rated: 16, curve: 'C', residual: 30 })).toBe('C16 30 mA');
    expect(deviceText({ kind: 'fuse', rated: 20, curve: 'gG', residual: null })).toBe('gG 20 A');
    expect(deviceText({ kind: 'mcb', rated: null, curve: null, residual: null })).toBe('MCB');
  });

  it('says the coordination in one line, with what fails', () => {
    expect(coordinationText(device)).toBe('Ib 10 A ≤ In 16 A ≤ Iz 20 A');
    expect(coordinationText({ ...device, kind: 'fuse', rated: 20, i2: 32, i2Ok: false, ok: false })).toBe('Ib 10 A ≤ In 20 A ≤ Iz 20 A · I2 32 A > 1.45 Iz 29 A');
    expect(coordinationText({ ...device, breaking: 6, faultCurrent: 10, breakingOk: false })).toBe('Ib 10 A ≤ In 16 A ≤ Iz 20 A · 6 kA < 10 kA');
    expect(coordinationText({ ...device, rated: null })).toBe('Ib 10 A · In not set');
  });

  it('says how a cable is laid', () => {
    expect(laidText({ method: 'clipped', methodFactor: 1, grouped: 1, groupingFactor: 1, ambient: 30, ambientFactor: 1, factor: 1 })).toBe('clipped · 1 circuit · 30 °C → × 1');
    expect(laidText({ method: 'insulated', methodFactor: 0.7, grouped: 3, groupingFactor: 0.65, ambient: 40, ambientFactor: 0.866, factor: 0.394042 })).toBe('insulated · 3 circuits · 40 °C → × 0.394');
  });

  it('reads the methods as name:factor and the ratings as a list', () => {
    expect(parseMethods('clipped:1, in conduit:0.85')).toEqual([['clipped', 1], ['in conduit', 0.85]]);
    expect(parseMethods('a:1, a:0.5')).toBeNull();
    expect(parseMethods('a:3')).toBeNull();
    expect(diversityText([['clipped', 1], ['conduit', 0.85]])).toBe('clipped:1, conduit:0.85');
    expect(diversityText([6, 10, 16])).toBe('6, 10, 16');
    expect(parseRatings('6, 10, 16')).toEqual([6, 10, 16]);
    expect(parseRatings('6, x')).toBeNull();
  });
});

describe('the calculation lines in the interface\'s language (forum topic 451, decision 3409)', () => {
  it('say their words in Romanian, their numbers kept, and in English again after', async () => {
    const { loadLanguage, useLang } = await import('../../i18n');
    const { sizeText } = await import('./plumbing');
    await loadLanguage('ro');
    useLang.setState({ lang: 'ro' });
    try {
      expect(cableText({ current: 0.2, capacity: 20, suggested: 1.5, cableOk: true })).toBe('0.2 A ≤ 20 A · 1.5 mm² ar ajunge');
      expect(laidText({ method: 'Clipped direct', methodFactor: 1, grouped: 1, groupingFactor: 1, ambient: 30, ambientFactor: 1, factor: 1 })).toBe('Fixat direct · 1 circuit · 30 °C → × 1');
      expect(coordinationText({ kind: 'mcb', rated: null, curve: null, residual: null, ib: 0.2 } as unknown as DeviceInfo)).toBe('Ib 0.2 A · In nestabilit');
      expect(sizeText(0.016, true, 0.3)).toBe('16 mm ar ajunge');
    } finally {
      useLang.setState({ lang: 'en' });
    }
    expect(sizeText(0.016, false, 0.3)).toBe('16 mm needed');
  });

  it('name a run\'s class in Properties\' heading in every language (Pipe run, Cable run, Duct run)', async () => {
    const { loadLanguage, translate, LANGUAGES } = await import('../../i18n');
    for (const { id } of LANGUAGES.filter((l) => l.id !== 'en')) {
      await loadLanguage(id);
      for (const k of ['Pipe run', 'Cable run', 'Duct run']) expect(translate(k, id, 'class'), `${k} (${id})`).not.toBeNull();
    }
    expect(translate('Pipe run', 'pl', 'class')).toBe('Odcinek rury');
  }, 60_000);
});
