import { describe, expect, it } from 'vitest';
import { readFileSync } from 'node:fs';
import { parsePlanView, planToScreen, planViewAttr, screenToPlan } from './planMapping';

/** The plan's transform on its svg (the film findings of 06.12.2026: a remembered copy lagged after a tight fit, and clicks missed). */
describe('the plan\'s transform on its svg', () => {
  it('reads back as written and maps both ways as the view does, turned or not', () => {
    for (const t of [{ cx: 1.25, cy: 0.75, scale: 1530.5, turn: 0 }, { cx: -3, cy: 8, scale: 60, turn: 0.4 }]) {
      const back = parsePlanView(planViewAttr(t))!;
      expect(back).toEqual(t);
      const s = planToScreen(back, 1200, 700, { x: 2, y: -1 });
      const p = screenToPlan(back, 1200, 700, s.x, s.y);
      expect(p.x).toBeCloseTo(2, 9);
      expect(p.y).toBeCloseTo(-1, 9);
    }
    // The centre is the middle of the svg; a metre right is `scale` pixels right, a metre up `scale` pixels up.
    const t = { cx: 1, cy: 1, scale: 200, turn: 0 };
    expect(planToScreen(t, 800, 600, { x: 1, y: 1 })).toEqual({ x: 400, y: 300 });
    expect(planToScreen(t, 800, 600, { x: 2, y: 2 })).toEqual({ x: 600, y: 100 });
    expect(parsePlanView(null)).toBeNull();
    expect(parsePlanView('1 2 0 0')).toBeNull();
  });

  it('is written by the plan view on every render, and the guide\'s scenes read it', () => {
    expect(readFileSync(new URL('./PlanView.tsx', import.meta.url), 'utf8')).toContain('data-view={planViewAttr({ cx: view.cx, cy: view.cy, scale: view.scale, turn: rot })}');
    expect(readFileSync(new URL('../../../scripts/user-docs/run.mjs', import.meta.url), 'utf8')).toContain("m.parsePlanView(svg?.getAttribute('data-view'))");
  });
});
