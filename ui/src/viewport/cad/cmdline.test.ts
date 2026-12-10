import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  HISTORY_MAX, ROW_PX, clampLogPx, defaultLogPx, maxLogPx, minLogPx, noteCommand, readHistory, readLogPx, resetLogPx, rowsOf, setLogPx, useCmdHeight, useCmdHistory, walkHistory, withEntry, clearCommandHistory,
  type HistoryEntry,
} from './cmdline';

// The tests run without a browser: a small storage stands in for localStorage.
const store = new Map<string, string>();
beforeEach(() => {
  store.clear();
  vi.stubGlobal('localStorage', { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => { store.set(k, v); }, removeItem: (k: string) => { store.delete(k); } });
});

const e = (key: string, text = key.toUpperCase()): HistoryEntry => ({ key, text, label: key });

describe('the history of commands', () => {
  it('puts the newest first and keeps each command once', () => {
    expect(withEntry([e('a'), e('b'), e('c')], e('b')).map((x) => x.key)).toEqual(['b', 'a', 'c']);
  });
  it('keeps at most fifty', () => {
    let list: HistoryEntry[] = [];
    for (let i = 0; i < 80; i++) list = withEntry(list, e(`k${i}`));
    expect(list).toHaveLength(HISTORY_MAX);
    expect(list[0].key).toBe('k79');
    expect(list[49].key).toBe('k30');
  });
  it('reads what was stored, leaving out what is broken or repeated', () => {
    expect(readHistory(null)).toEqual([]);
    expect(readHistory('x')).toEqual([]);
    expect(readHistory([e('a'), { key: 5 }, null, e('a'), { key: 'b', label: 'B' }, { label: 'x' }]).map((x) => x.key)).toEqual(['a', 'b']);
    expect(readHistory(Array.from({ length: 70 }, (_, i) => e(`k${i}`)))).toHaveLength(HISTORY_MAX);
  });
  it('is kept in the browser’s storage and read again', () => {
    clearCommandHistory();
    noteCommand(e('cad:LINE', 'LINE'));
    noteCommand(e('cad:MOVE', 'MOVE'));
    noteCommand(e('cad:LINE', 'LINE'));
    expect(useCmdHistory.getState().list.map((x) => x.key)).toEqual(['cad:LINE', 'cad:MOVE']);
    expect(readHistory(JSON.parse(localStorage.getItem('lapin.cmdline.history') ?? 'null')).map((x) => x.key)).toEqual(['cad:LINE', 'cad:MOVE']);
    clearCommandHistory();
  });
  it('walks older and newer among the commands that can be typed, and back to the empty line', () => {
    const list = [e('a', 'AA'), e('mute', ''), e('b', 'BB'), e('c', 'CC')];
    let r = walkHistory(list, null, 'older'); expect(r).toEqual({ at: 0, text: 'AA' });
    r = walkHistory(list, r.at, 'older'); expect(r).toEqual({ at: 1, text: 'BB' });
    r = walkHistory(list, r.at, 'older'); expect(r).toEqual({ at: 2, text: 'CC' });
    r = walkHistory(list, r.at, 'older'); expect(r).toEqual({ at: 2, text: 'CC' }); // the oldest stays
    r = walkHistory(list, r.at, 'newer'); expect(r).toEqual({ at: 1, text: 'BB' });
    r = walkHistory(list, 0, 'newer'); expect(r).toEqual({ at: null, text: '' });
    expect(walkHistory([], null, 'older')).toEqual({ at: null, text: '' });
  });
});

describe('the height of the log', () => {
  it('starts at two rows, as the line always was', () => {
    expect(defaultLogPx()).toBeCloseTo(2 * ROW_PX);
    expect(readLogPx(null, 900)).toBe(defaultLogPx());
    expect(readLogPx('tall', 900)).toBe(defaultLogPx());
  });
  it('is never under one row nor over about 40% of the window', () => {
    expect(clampLogPx(0, 900)).toBeCloseTo(minLogPx());
    expect(clampLogPx(-50, 900)).toBeCloseTo(ROW_PX);
    expect(clampLogPx(5000, 900)).toBe(maxLogPx(900));
    expect(maxLogPx(900)).toBeLessThanOrEqual(900 * 0.4);
    expect(maxLogPx(900)).toBeGreaterThan(200);
    expect(maxLogPx(100)).toBeCloseTo(ROW_PX); // a small window still lets the line have a row
    expect(clampLogPx(NaN, 900)).toBe(defaultLogPx());
    expect(readLogPx(120, 900)).toBe(120);
    expect(readLogPx(9999, 900)).toBe(maxLogPx(900));
  });
  it('is kept, and a reset gives the default back', () => {
    setLogPx(100);
    expect(useCmdHeight.getState().px).toBe(clampLogPx(100, 900));
    expect(JSON.parse(localStorage.getItem('lapin.cmdline.height') ?? 'null')).toBe(useCmdHeight.getState().px);
    setLogPx(60, false); // a drag under way is not stored yet
    expect(JSON.parse(localStorage.getItem('lapin.cmdline.height') ?? 'null')).not.toBe(useCmdHeight.getState().px);
    resetLogPx();
    expect(useCmdHeight.getState().px).toBeCloseTo(2 * ROW_PX);
  });
  it('says its rows for the separator', () => {
    expect(rowsOf(ROW_PX)).toBe(1);
    expect(rowsOf(2 * ROW_PX)).toBe(2);
    expect(rowsOf(0)).toBe(1);
  });
});
