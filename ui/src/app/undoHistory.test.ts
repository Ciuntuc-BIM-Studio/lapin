import { describe, expect, it } from 'vitest';
import { readFileSync } from 'node:fs';
import { readHistory, stepsText, undoBudgetOf, undoLimitOf } from './undoHistory';
import { DEFAULT_PREFS, readPrefs, UNDO_MEMORY_DEFAULT, UNDO_STEPS, undoMemoryOf } from './prefs';
import { MENUS } from '../shell/menus';

/** The Undo and Redo lists and the undo steps kept (forum topic 555, decision 3872). */
describe('the undo history', () => {
  it('reads the engine\'s list, most recent first, anything missing empty', () => {
    const h = readHistory({ undo: [{ label: 'Rename', at: '2026-12-18T10:00:00Z' }, { label: 'Wall' }, { nope: 1 }], redo: [], undoCount: 120, redoCount: 0, limit: 0 });
    expect(h.undo.map((s) => s.label)).toEqual(['Rename', 'Wall']);
    expect(h.undo[0].at).toBe('2026-12-18T10:00:00Z');
    expect(h.undoCount).toBe(120);
    expect(readHistory(null)).toEqual({ undo: [], redo: [], undoCount: 0, redoCount: 0, limit: 0 });
    expect(readHistory({ undo: [{ label: 'A' }] }).undoCount).toBe(1);
  });

  it('says how many steps a click takes in each direction', () => {
    expect(stepsText('undo')).toBe('Steps to undo');
    expect(stepsText('redo')).toBe('Steps to redo');
  });

  it('keeps every step by default, as before, and only the limits offered', () => {
    expect(DEFAULT_PREFS.undoSteps).toBe(0);
    expect(UNDO_STEPS[0]).toBe(0);
    expect(readPrefs({}).undoSteps).toBe(0);
    expect(readPrefs({ undoSteps: 100 }).undoSteps).toBe(100);
    expect(readPrefs({ undoSteps: 37 }).undoSteps).toBe(0);
    expect(undoLimitOf(200)).toBe(200);
    expect(undoLimitOf(-1)).toBe(0);
    expect(undoLimitOf('x')).toBe(0);
  });

  it('keeps 64 MB of memory for undo by default, empty or 0 for no limit (decision 4347)', () => {
    expect(DEFAULT_PREFS.undoMemoryMb).toBe(64);
    expect(UNDO_MEMORY_DEFAULT).toBe(64);
    expect(readPrefs({}).undoMemoryMb).toBe(64);
    expect(readPrefs({ undoMemoryMb: 256 }).undoMemoryMb).toBe(256);
    expect(readPrefs({ undoMemoryMb: 0 }).undoMemoryMb).toBe(0);
    expect(readPrefs({ undoMemoryMb: -5 }).undoMemoryMb).toBe(64);
    expect(readPrefs({ undoMemoryMb: 'lots' }).undoMemoryMb).toBe(64);
    expect(undoMemoryOf('')).toBe(0);
    expect(undoMemoryOf('128,4')).toBe(128);
    expect(undoMemoryOf(2_000_000)).toBe(64);
    expect(undoBudgetOf(undefined)).toBe(64);
    expect(undoBudgetOf(0)).toBe(0);
  });

  it('has the memory beside the steps in Preferences, sent to the engine with them', () => {
    const dialog = readFileSync(new URL('../shell/PreferencesDialog.tsx', import.meta.url), 'utf8');
    expect(dialog.indexOf('prefs-undo-memory')).toBeGreaterThan(dialog.indexOf('prefs-undo-steps'));
    const sender = readFileSync(new URL('./undoHistory.ts', import.meta.url), 'utf8');
    expect(sender).toContain("engine.call('doc.undoLimit', { limit, budgetMb })");
  });

  it('is in Edit beside Undo and Redo, for a guest who edits too', () => {
    const first = MENUS.edit.groups[0];
    // Adjust last operation beside them (docs/plan-adjust-last.md).
    expect(first.map((e) => e.id)).toEqual(['app.undo', 'app.redo', 'app.undoHistory', 'app.redoHistory', 'app.adjustLast']);
    expect(first.every((e) => e.guest === 'editor')).toBe(true);
  });

  it('has its arrows beside the quick-access Undo and Redo', () => {
    const src = readFileSync(new URL('../shell/Ribbon.tsx', import.meta.url), 'utf8');
    expect(src).toContain('<UndoArrow dir="undo"');
    expect(src).toContain('<UndoArrow dir="redo"');
  });
});
