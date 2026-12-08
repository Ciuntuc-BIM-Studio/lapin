import { describe, expect, it } from 'vitest';
import { BATCH, SCAN_COLOURS, batches, decodeFloat32, deviationColour, deviationOf, faceLabel, faceSummary, formatMm, formatShare, legendRows, verdictDisplay, type DeviationDto, type ElementDeviation, type FaceCoverage } from './scan';

const b64 = (values: number[]): string => {
  const f = new Float32Array(values);
  const bytes = new Uint8Array(f.buffer);
  let s = '';
  for (const b of bytes) s += String.fromCharCode(b);
  return btoa(s);
};

describe('the colour map\'s scale (Scan to BIM, S0)', () => {
  it('is green within the tolerance, either side', () => {
    expect(deviationColour(0, 0.02)).toEqual([...SCAN_COLOURS.within]);
    expect(deviationColour(0.02, 0.02)).toEqual([...SCAN_COLOURS.within]);
    expect(deviationColour(-0.019, 0.02)).toEqual([...SCAN_COLOURS.within]);
  });
  it('goes from orange to red outside and from light to dark blue inside, clamped at three tolerances', () => {
    expect(deviationColour(0.0200001, 0.02)).toEqual([...SCAN_COLOURS.outNear]);
    expect(deviationColour(0.06, 0.02)).toEqual([...SCAN_COLOURS.outFar]);
    expect(deviationColour(1, 0.02)).toEqual([...SCAN_COLOURS.outFar]);
    expect(deviationColour(-0.0200001, 0.02)).toEqual([...SCAN_COLOURS.inNear]);
    expect(deviationColour(-0.06, 0.02)).toEqual([...SCAN_COLOURS.inFar]);
    expect(deviationColour(-5, 0.02)).toEqual([...SCAN_COLOURS.inFar]);
    // Halfway (two tolerances): halfway between the two ends.
    const mid = deviationColour(0.04, 0.02);
    for (let k = 0; k < 3; k++) expect(mid[k]).toBe(Math.round((SCAN_COLOURS.outNear[k]! + SCAN_COLOURS.outFar[k]!) / 2));
    // Red is redder than orange, the dark blue darker than the light.
    expect(deviationColour(0.06, 0.02)[1]).toBeLessThan(deviationColour(0.03, 0.02)[1]);
    expect(deviationColour(-0.06, 0.02)[0]).toBeLessThan(deviationColour(-0.03, 0.02)[0]);
  });
  it('scales with the tolerance', () => {
    expect(deviationColour(0.004, 0.005)).toEqual([...SCAN_COLOURS.within]);
    expect(deviationColour(0.015, 0.005)).toEqual([...SCAN_COLOURS.outFar]);
    expect(deviationColour(0.015, 0.05)).toEqual([...SCAN_COLOURS.within]);
  });
  it('names its rows in millimetres from the tolerance', () => {
    const rows = legendRows(0.02);
    expect(rows.map((r) => r.label)).toEqual(['≥ +60 mm', '+40 mm', '+20 mm … +60 mm', '± 20 mm', '−20 mm … −60 mm', '−40 mm', '≤ −60 mm']);
    expect(rows[3]!.colour).toEqual([...SCAN_COLOURS.within]);
    expect(rows[0]!.colour).toEqual([...SCAN_COLOURS.outFar]);
    expect(rows[6]!.colour).toEqual([...SCAN_COLOURS.inFar]);
  });
});

describe('the engine\'s arrays', () => {
  it('are read back from base64 little-endian float32', () => {
    const values = [0, 1.5, -0.03125, 123.25, -7];
    expect(Array.from(decodeFloat32(b64(values)))).toEqual(values);
  });
  it('read empty as empty, line breaks ignored', () => {
    expect(decodeFloat32('').length).toBe(0);
    const s = b64([1, 2, 3, 4]);
    expect(Array.from(decodeFloat32(`${s.slice(0, 8)}\n${s.slice(8)}`))).toEqual([1, 2, 3, 4]);
  });
});

describe('a check of many elements', () => {
  it('asks in batches of at most 500', () => {
    expect(BATCH).toBe(500);
    const ids = Array.from({ length: 1203 }, (_, i) => `e${i}`);
    const parts = batches(ids);
    expect(parts.map((p) => p.length)).toEqual([500, 500, 203]);
    expect(parts.flat()).toEqual(ids);
    expect(batches([])).toEqual([]);
  });
  it('puts the batches\' rows together in order, their times added', async () => {
    const ids = Array.from({ length: 1001 }, (_, i) => `e${i}`);
    const asked: number[] = [];
    const row = (id: string): ElementDeviation => ({ id, name: id, points: 10, mean: 0.001, median: 0.001, p95: 0.002, max: 0.003, within: 1, coverage: 0.9, area: 1, verdict: 'ok', notes: [] });
    const r = await deviationOf(ids, async (name, args) => {
      expect(name).toBe('scan.deviation');
      const part = args.ids as string[];
      asked.push(part.length);
      return { tolerance: 0.02, radius: 0.1, links: ['L'], seconds: 0.5, elements: part.map(row) } satisfies DeviationDto;
    });
    expect(asked).toEqual([500, 500, 1]);
    expect(r?.elements.map((e) => e.id)).toEqual(ids);
    expect(r?.seconds).toBeCloseTo(1.5);
    expect(r?.tolerance).toBe(0.02);
  });
  it('fails whole when a batch cannot be answered', async () => {
    const ids = Array.from({ length: 600 }, (_, i) => `e${i}`);
    let k = 0;
    const r = await deviationOf(ids, async () => (k++ === 0 ? { tolerance: 0.02, radius: 0.1, links: [], seconds: 0, elements: [] } : null));
    expect(r).toBeNull();
  });
});

describe('the verdict and the figures shown', () => {
  it('says ok, check or none with their marks', () => {
    expect(verdictDisplay('ok')).toEqual({ label: 'Within tolerance', className: 'scan-verdict-ok', mark: '✓' });
    expect(verdictDisplay('check')).toEqual({ label: 'Check against scan', className: 'scan-verdict-check', mark: '!' });
    expect(verdictDisplay('none')).toEqual({ label: 'No scan points', className: 'scan-verdict-none', mark: '–' });
  });
  it('writes lengths in millimetres and shares in percent, a dash for none', () => {
    expect(formatMm(0.0024)).toBe('2.4 mm');
    expect(formatMm(0.0304)).toBe('30 mm');
    expect(formatMm(-0.0052)).toBe('-5.2 mm');
    expect(formatMm(null)).toBe('–');
    expect(formatShare(0.987)).toBe('99 %');
    expect(formatShare(null)).toBe('–');
  });
});

describe('the coverage face by face (decision 1695)', () => {
  // A wall between two others on a floor, scanned from its exterior only: its ends and bottom touch other elements.
  const faces: FaceCoverage[] = [
    { name: 'exterior', area: 9.55, hiddenArea: 0.263, coverage: 0.9995, hidden: false },
    { name: 'interior', area: 9.419, hiddenArea: 0.131, coverage: 0, hidden: false },
    { name: 'top', area: 1.068, hiddenArea: 0, coverage: 0.07, hidden: false },
    { name: 'bottom', area: 1.068, hiddenArea: 1.068, coverage: 0, hidden: true },
    { name: 'ends', area: 1.46, hiddenArea: 1.46, coverage: 0, hidden: true },
  ];
  it('lists the faces a scan can reach and names those other elements touch, in the engine\'s order', () => {
    const { open, hidden } = faceSummary(faces);
    expect(open.map((f) => f.name)).toEqual(['exterior', 'interior', 'top']);
    expect(open.map((f) => formatShare(f.coverage))).toEqual(['100 %', '0 %', '7 %']);
    expect(hidden).toEqual(['bottom', 'ends']);
    expect(faceSummary(undefined)).toEqual({ open: [], hidden: [] });
  });
  it('labels a wall\'s faces and any other element\'s by their sides', () => {
    expect(['exterior', 'interior', 'top', 'bottom', 'ends'].map(faceLabel)).toEqual(['exterior side', 'interior side', 'top face', 'bottom face', 'end faces']);
    expect(['+x', '-x', '+y', '-y'].map(faceLabel)).toEqual(['+X side', '−X side', '+Y side', '−Y side']);
    expect(faceLabel('other')).toBe('other');
  });
});
