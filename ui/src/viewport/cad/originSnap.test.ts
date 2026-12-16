/** GitHub #230: the Origin snap, the internal origin and the project's base and survey points, in the snaps' order and the preferences. */

import { describe, expect, it } from 'vitest';
import type { Vec2 } from '../../platform/module';
import { ALL_MODES, findSnap, modesFor, SNAP_CODES, type SnapMode } from './snaps';
import type { Shape } from './shapes';
import { projectPointName, projectPoints } from '../../app/location';
import { readPrefs, SNAP_MODES } from '../../app/prefs';

const P = (x: number, y: number): Vec2 => ({ x, y });

describe('the Origin snap (GitHub #230)', () => {
  const origins = [P(0, 0), P(12, 4)];

  it('takes the internal origin and the base point near the cursor, with nothing drawn there', () => {
    const s = findSnap(P(0.04, -0.03), [], null, { tolerance: 0.1, modes: ALL_MODES, origins });
    expect(s?.mode).toBe('origin');
    expect(s?.point).toEqual(P(0, 0));
    expect(findSnap(P(12.05, 4), [], null, { tolerance: 0.1, modes: ALL_MODES, origins })?.point).toEqual(P(12, 4));
    expect(findSnap(P(0.5, 0), [], null, { tolerance: 0.1, modes: ALL_MODES, origins })).toBeNull();
  });

  it('comes after a drawn line\'s end, before a line\'s middle, and only while it is on', () => {
    const line: Shape[] = [{ type: 'line', a: P(0.05, 0), b: P(4, 0) }];
    expect(findSnap(P(0.02, 0), line, null, { tolerance: 0.1, modes: ALL_MODES, origins })?.mode).toBe('endpoint');
    const across: Shape[] = [{ type: 'line', a: P(-0.06, -1), b: P(-0.06, 1) }];
    expect(findSnap(P(0.01, 0.01), across, null, { tolerance: 0.1, modes: ALL_MODES, origins })?.mode).toBe('origin');
    const off = new Set<SnapMode>([...ALL_MODES].filter((m) => m !== 'origin'));
    expect(findSnap(P(0.01, 0.01), [], null, { tolerance: 0.1, modes: off, origins })).toBeNull();
  });

  it('is typed ORI for one point, and is on for settings kept before it existed', () => {
    expect(SNAP_CODES.ORI).toBe('origin');
    expect([...modesFor('origin', [])]).toEqual(['origin']);
    expect(SNAP_MODES).toContain('origin');
    const kept = readPrefs({ snapModes: ['endpoint'], snapModesKnown: SNAP_MODES.filter((m) => m !== 'origin') });
    expect(kept.snapModes).toEqual(['endpoint', 'origin']);
  });

  it('offers the project\'s points: the internal origin always, the base and survey points where they are elsewhere', () => {
    expect(projectPoints({})).toEqual([P(0, 0)]);
    const loc = { base: { x: 12, y: 4, elevation: 0, northAngle: 0 }, survey: { x: 0, y: 0, easting: 1, northing: 2, elevation: 0 } };
    expect(projectPoints(loc)).toEqual([P(0, 0), P(12, 4)]);
    expect(projectPointName(P(0, 0), loc)).toBe('origin');
    expect(projectPointName(P(12, 4), loc)).toBe('base point');
    expect(projectPointName(P(5, 5), { survey: { x: 5, y: 5, easting: 1, northing: 2, elevation: 0 } })).toBe('survey point');
  });
});
