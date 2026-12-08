import { describe, expect, it } from 'vitest';
import { bridgeJson, bridgeRow, bridgeShare, fmtPercent, frameStuds, parsePercent } from './studBridge';

describe('a layer bridged by studs (forum topic 412)', () => {
  it('derives the fraction from width and spacing, else takes the fraction typed', () => {
    expect(bridgeShare({ width: 0.045, spacing: 0.6 })).toBeCloseTo(0.075, 9);
    expect(bridgeShare({ width: 0.05, spacing: 0.625, fraction: 0.5 })).toBeCloseTo(0.08, 9);
    expect(bridgeShare({ fraction: 0.12 })).toBe(0.12);
    expect(bridgeShare({ width: 0.045 })).toBeNull();
    expect(bridgeShare(null)).toBeNull();
    expect(fmtPercent(0.075)).toBe('7.5 %');
    expect(fmtPercent(0.08)).toBe('8 %');
  });

  it('reads a percentage typed with a comma or a sign', () => {
    expect(parsePercent('7,5')).toBeCloseTo(0.075, 9);
    expect(parsePercent('12 %')).toBeCloseTo(0.12, 9);
    expect(parsePercent('0')).toBeNull();
    expect(parsePercent('150')).toBeNull();
    expect(parsePercent('lots')).toBeNull();
  });

  it('sends width and spacing without the fraction, the fraction alone as the fallback', () => {
    expect(bridgeJson({ material: ' Timber stud ', width: 0.045, spacing: 0.6, fraction: 0.3 })).toEqual({ material: 'Timber stud', width: 0.045, spacing: 0.6 });
    expect(bridgeJson({ material: 'Timber', width: null, spacing: null, fraction: 0.1 })).toEqual({ material: 'Timber', fraction: 0.1 });
    expect(bridgeJson(null)).toBeNull();
    expect(bridgeRow({ material: 'm1', width: 0.05, spacing: 0.625 }, (id) => (id === 'm1' ? 'Timber stud' : id)))
      .toEqual({ material: 'Timber stud', width: 0.05, spacing: 0.625, fraction: null });
  });

  it('takes a timber-frame type\'s studs from its frame', () => {
    expect(frameStuds({ construction: 'timberFrame', studSection: '45x145 mm', spacing: 0.6 })).toEqual({ width: 0.045, spacing: 0.6 });
    expect(frameStuds({ construction: 'timberFrame', studSection: '5x15 cm', spacing: 0.625 })).toEqual({ width: 0.05, spacing: 0.625 });
    expect(frameStuds({ construction: 'clt' })).toBeNull();
    expect(frameStuds(undefined)).toBeNull();
  });
});
