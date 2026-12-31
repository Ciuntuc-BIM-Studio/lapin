import { describe, expect, it } from 'vitest';
import { readDisplay, screenWidth, penWidth } from './display';

describe('the display for the eyes', () => {
  it('shows the grid and the pens\' widths until the user says otherwise; anything unreadable left at that', () => {
    expect(readDisplay(null)).toEqual({ grid: true, thinLines: false, drafts3d: true, dxf3d: true, zoomToCursor: true, orbitSelection: true, drillSelect: false, sketchupKeys: false, dragMove3d: true, gizmoMode: 'studio', directInput3d: true, directInput2d: false });
    expect(readDisplay({ grid: false, thinLines: true, drafts3d: false })).toEqual({ grid: false, thinLines: true, drafts3d: false, dxf3d: true, zoomToCursor: true, orbitSelection: true, drillSelect: false, sketchupKeys: false, dragMove3d: true, gizmoMode: 'studio', directInput3d: true, directInput2d: false });
    expect(readDisplay({ grid: 'no', thinLines: 1, drafts3d: 0 })).toEqual({ grid: true, thinLines: false, drafts3d: true, dxf3d: true, zoomToCursor: true, orbitSelection: true, drillSelect: false, sketchupKeys: false, dragMove3d: true, gizmoMode: 'studio', directInput3d: true, directInput2d: false });
    expect(readDisplay('garbage')).toEqual({ grid: true, thinLines: false, drafts3d: true, dxf3d: true, zoomToCursor: true, orbitSelection: true, drillSelect: false, sketchupKeys: false, dragMove3d: true, gizmoMode: 'studio', directInput3d: true, directInput2d: false });
    // The 3D navigation (report #89): on unless turned off.
    expect(readDisplay({ zoomToCursor: false, orbitSelection: false })).toMatchObject({ zoomToCursor: false, orbitSelection: false });
    expect(readDisplay({ zoomToCursor: 'no', orbitSelection: 0 })).toMatchObject({ zoomToCursor: true, orbitSelection: true, drillSelect: false, sketchupKeys: false, dragMove3d: true, gizmoMode: 'studio', directInput3d: true, directInput2d: false });
    // Drill-down picking: off unless turned on.
    expect(readDisplay({ drillSelect: true })).toMatchObject({ drillSelect: true });
    expect(readDisplay({ drillSelect: 'yes' })).toMatchObject({ drillSelect: false, sketchupKeys: false, dragMove3d: true, gizmoMode: 'studio', directInput3d: true, directInput2d: false });
    // The gizmo (in-app idea #322): only when turned on.
    expect(readDisplay({ gizmo3d: true }).gizmoMode).toBe('always');
    expect(readDisplay({ gizmo3d: 'yes' }).gizmoMode).toBe('studio');
    expect(readDisplay({ gizmo3d: false }).gizmoMode).toBe('studio');
    expect(readDisplay({ gizmoMode: 'off' }).gizmoMode).toBe('off');
    expect(readDisplay({ gizmoMode: 'always', gizmo3d: false }).gizmoMode).toBe('always');
    expect(readDisplay({ gizmoMode: 'nonsense', gizmo3d: true }).gizmoMode).toBe('always');
    // An imported DXF in 3D (decision 382): on unless turned off.
    expect(readDisplay({ dxf3d: false })).toMatchObject({ dxf3d: false, drafts3d: true });
    expect(readDisplay({ dxf3d: 0 })).toMatchObject({ dxf3d: true });
    // Kept from before drafts were drawn in 3D: shown.
    expect(readDisplay({ grid: false, thinLines: false })).toEqual({ grid: false, thinLines: false, drafts3d: true, dxf3d: true, zoomToCursor: true, orbitSelection: true, drillSelect: false, sketchupKeys: false, dragMove3d: true, gizmoMode: 'studio', directInput3d: true, directInput2d: false });
  });

  it('draws a pen at its paper width within what a screen shows well, every pen one pixel with thin lines', () => {
    expect(screenWidth(0.5, 2, false)).toBe(1);
    expect(screenWidth(0.1, 2, false)).toBe(0.5);
    expect(screenWidth(1, 10, false)).toBe(4);
    expect(screenWidth(1, 10, true)).toBe(1);
  });

  it('prints and shows a sheet at its pens\' paper widths, thin lines or not (issue #281)', () => {
    // Print: 10 units per paper mm, a 2 mm pen 20 units (2 mm), not capped at 4 (0.4 mm), and thin lines change nothing.
    expect(penWidth(2, 10, false, 'paper')).toBe(20);
    expect(penWidth(2, 10, true, 'paper')).toBe(20);
    expect(penWidth(0.05, 10, true, 'paper')).toBe(0.5);
    // A sheet on screen: a 2 mm pen stays thicker than a 0.5 mm one at any zoom, thin lines or not; a hairline never under half a pixel.
    expect(penWidth(2, 16, false, 'sheet')).toBe(32);
    expect(penWidth(0.5, 16, true, 'sheet')).toBe(8);
    expect(penWidth(0.1, 1, false, 'sheet')).toBe(0.5);
    // A plan or a section on screen keeps the screen's limits and thin lines.
    expect(penWidth(2, 16, false, 'screen')).toBe(screenWidth(2, 16, false));
    expect(penWidth(2, 16, true, 'screen')).toBe(1);
  });
});
