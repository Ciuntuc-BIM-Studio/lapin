import { describe, expect, it } from 'vitest';
import { DEFAULT_SETTINGS, heldAfter, deadZone, fallbackLayout, layoutOf, motionOf, pressed, readReport, still, type HidCollection } from './spaceNav';

const U = (page: number, id: number) => ((page << 16) | id) >>> 0;

/** A descriptor as WebHID gives it: one report with six 16-bit axes (−350..350), and a report of 2 buttons + 6 bits of padding. */
const DESCRIPTOR: HidCollection[] = [{
  usagePage: 1, usage: 8,
  inputReports: [
    { reportId: 1, items: [{ usages: [U(1, 0x30), U(1, 0x31), U(1, 0x32), U(1, 0x33), U(1, 0x34), U(1, 0x35)], reportSize: 16, reportCount: 6, logicalMinimum: -350, logicalMaximum: 350 }] },
    { reportId: 3, items: [
      { isRange: true, usageMinimum: U(9, 1), usageMaximum: U(9, 2), reportSize: 1, reportCount: 2, logicalMinimum: 0, logicalMaximum: 1 },
      { isConstant: true, reportSize: 6, reportCount: 1 },
    ] },
  ],
}];

const bytes = (...v: number[]) => { const b = new DataView(new ArrayBuffer(v.length * 2)); v.forEach((x, i) => b.setInt16(i * 2, x, true)); return b; };

describe('spaceNav', () => {
  it('reads the layout from the descriptor', () => {
    const l = layoutOf(DESCRIPTOR);
    expect(l.get(1)?.map((f) => [f.bit, f.size])).toEqual([[0, 16], [16, 16], [32, 16], [48, 16], [64, 16], [80, 16]]);
    expect(l.get(3)?.length).toBe(2);
  });

  it('reads signed axes scaled to −1..1', () => {
    const r = readReport(layoutOf(DESCRIPTOR), 1, bytes(350, -175, 0, 35, -350, 700));
    expect(r?.axes).toEqual([1, -0.5, 0, 0.1, -1, 1]);
  });

  it('reads the buttons as bits', () => {
    const d = new DataView(new Uint8Array([0b10]).buffer);
    expect(readReport(layoutOf(DESCRIPTOR), 3, d)?.buttons).toEqual({ reported: [0, 1], down: [1] });
    expect(pressed([0], [0, 1])).toEqual([1]);
  });

  it('follows many buttons over several reports (an Enterprise model has over 30)', () => {
    const many: HidCollection[] = [{ usagePage: 1, usage: 8, inputReports: [
      { reportId: 3, items: [{ isRange: true, usageMinimum: U(9, 1), usageMaximum: U(9, 32), reportSize: 1, reportCount: 32, logicalMinimum: 0, logicalMaximum: 1 }] },
      { reportId: 28, items: [{ isRange: true, usageMinimum: U(9, 33), usageMaximum: U(9, 48), reportSize: 1, reportCount: 16, logicalMinimum: 0, logicalMaximum: 1 }] },
    ] }];
    const l = layoutOf(many);
    const a = readReport(l, 3, new DataView(new Uint8Array([1, 0, 0, 0]).buffer))?.buttons;
    const b = readReport(l, 28, new DataView(new Uint8Array([0x80, 0]).buffer))?.buttons;
    expect(b?.down).toEqual([39]);
    const held = heldAfter(heldAfter([], a), b);
    expect(held).toEqual([0, 39]);
    // The first report again with nothing down: button 40, from the other report, stays held.
    expect(heldAfter(held, readReport(l, 3, new DataView(new Uint8Array([0, 0, 0, 0]).buffer))?.buttons)).toEqual([39]);
  });

  it('reads the older devices\' split reports with the fallback layout', () => {
    const l = fallbackLayout();
    const t = readReport(l, 1, bytes(70, 0, -70));
    expect(t?.axes.slice(0, 3)).toEqual([0.2, 0, -0.2]);
    expect(t?.axes[3]).toBeUndefined();
    const r = readReport(l, 2, bytes(0, 0, 350));
    expect(r?.axes.slice(3)).toEqual([0, 0, 1]);
  });

  it('ignores small deflections and spreads the rest', () => {
    expect(deadZone(0.05)).toBe(0);
    expect(deadZone(1)).toBe(1);
    expect(deadZone(-1)).toBe(-1);
  });

  it('turns the cap\'s axes into orbit, zoom and pan', () => {
    expect(still(motionOf([0.01, 0, 0, 0, 0, 0], 0.1))).toBe(true);
    const twist = motionOf([0, 0, 0, 0, 0, 1], 0.1);
    expect(twist.dAzimuth).toBeGreaterThan(0);
    expect(twist.zoom).toBe(1);
    expect(motionOf([0, -1, 0, 0, 0, 0], 0.1).zoom).toBeGreaterThan(1);
    const inv = motionOf([0, 0, 0, 0, 0, 1], 0.1, { ...DEFAULT_SETTINGS, invert: [false, false, false, false, false, true] });
    expect(inv.dAzimuth).toBeCloseTo(-twist.dAzimuth, 12);
    const dom = motionOf([0.5, 0, 0, 0, 0, 0.9], 0.1, { ...DEFAULT_SETTINGS, dominant: true });
    expect(Math.abs(dom.panX)).toBe(0);
    expect(dom.dAzimuth).toBeGreaterThan(0);
  });
});
