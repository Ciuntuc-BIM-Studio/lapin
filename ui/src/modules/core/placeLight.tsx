/**
 * Lights placed for rendering (forum topic 660, decisions 5063–5066), apart from MEP: a point at a click, a spot at a click
 * aimed at a second one (in 3D at the height clicked, in a plan at the floor), a panel at a click facing down; each at the
 * height above the storey in the bar, with its lumens and colour temperature (light.place, one undo step). Afterwards it is
 * an element of class LapinLight: moved and turned as any, its light in Properties' Light section, its aim by its rotation
 * and tilt there or Aim light. The live view, the path tracer and the exports' lights take it from light.sources.
 */

import { create } from 'zustand';
import { Lightbulb, LampCeiling, Crosshair, RectangleHorizontal } from 'lucide-react';
import type { ToolDef } from '../../platform/module';
import { useSession } from '../../engine/session';
import { num } from '../../engine/model';
import { useUi } from '../../app/store';

interface LightPrefs { height: number; lumens: number; kelvin: number }

/** What the next light is placed with: 2.4 m over the storey, 1000 lm at 3000 K. */
export const useLightPrefs = create<LightPrefs>(() => ({ height: 2.4, lumens: 1000, kelvin: 3000 }));

function LightOptions() {
  const { height, lumens, kelvin } = useLightPrefs();
  const field = (label: string, value: number, key: keyof LightPrefs, min: number, max: number, step: number, unit: string, title: string) => (
    <label title={title}>{label} <input type="number" min={min} max={max} step={step} style={{ width: '5em' }} data-testid={`place-light-${key}`} value={value}
      onChange={(e) => { const v = Number(e.target.value); if (Number.isFinite(v) && v >= min && v <= max) useLightPrefs.setState({ [key]: v } as Partial<LightPrefs>); }} /> {unit}</label>
  );
  return (
    <span className="cad-layer on">
      {field('Height', height, 'height', -100, 1000, 0.1, 'm', 'Height above the storey')}
      {field('Luminous flux', lumens, 'lumens', 0, 1_000_000, 50, 'lm', 'The light it gives, as its maker states it')}
      {field('Colour temperature', kelvin, 'kelvin', 1000, 12000, 100, 'K', '1000–12000 K: 2700 K a warm lamp, 4000 K neutral, 6500 K daylight')}
    </span>
  );
}

/** The arguments every light takes from the bar. */
const base = (storeyId: string) => {
  const p = useLightPrefs.getState();
  return { storeyId, z: p.height, lumens: p.lumens, kelvin: p.kelvin };
};

/** The storey's level, for a point clicked in 3D at its height. */
const levelOf = (storeyId: string) => num(useSession.getState().nodes.get(storeyId), 'elevation');

export const placePointLight: ToolDef = {
  id: 'render.lightPoint', label: 'Point light', icon: Lightbulb, options: () => <LightOptions />,
  tooltip: 'A light for rendering at a click, shining every way (not an MEP fixture)',
  gesture: { kind: 'point' },
  complete: async ({ points: [p] }, ctx) => { await ctx.execute('light.place', { ...base(ctx.storeyId), kind: 'point', at: [p.x, p.y] }); },
};

export const placeSpotLight: ToolDef = {
  id: 'render.lightSpot', label: 'Spot light', icon: LampCeiling, options: () => <LightOptions />,
  tooltip: 'A spot for rendering: click where it is, then the point it is aimed at',
  gesture: { kind: 'twoPoints', hint: 'Where the spot is, then the point it lights' },
  complete: async ({ points: [a, b], heights }, ctx) => {
    // In 3D the point aimed at is where it was clicked (a picture on a wall); in a plan, on the floor.
    const z = heights?.[1] != null && useUi.getState().view === '3d' ? heights[1] - levelOf(ctx.storeyId) : 0;
    await ctx.execute('light.place', { ...base(ctx.storeyId), kind: 'spot', beam: 30, field: 50, at: [a.x, a.y], aimAt: [b.x, b.y, z] });
  },
};

export const placeAreaLight: ToolDef = {
  id: 'render.lightArea', label: 'Area light', icon: RectangleHorizontal, options: () => <LightOptions />,
  tooltip: 'A panel for rendering at a click, 0.6 × 0.6 m, facing down',
  gesture: { kind: 'point' },
  complete: async ({ points: [p] }, ctx) => { await ctx.execute('light.place', { ...base(ctx.storeyId), kind: 'area', at: [p.x, p.y] }); },
};

/** A placed light, or a spot, aimed again: pick the light, then the point. */
export const aimLight: ToolDef = {
  id: 'render.lightAim', label: 'Aim light', icon: Crosshair,
  tooltip: 'Pick a light placed for rendering, then the point it is to light',
  gesture: { kind: 'pickThenPoint', types: ['LapinLight'], hint: 'Pick a light, then the point it lights' },
  complete: async ({ entity, points, heights }, ctx) => {
    const p = points[points.length - 1];
    if (!entity || !p) return;
    const z = heights?.[heights.length - 1] != null && useUi.getState().view === '3d' ? heights[heights.length - 1] - levelOf(ctx.storeyId) : 0;
    await ctx.execute('light.aim', { id: entity.id, aimAt: [p.x, p.y, z] });
  },
};

export const LIGHT_TOOLS: readonly ToolDef[] = [placePointLight, placeSpotLight, placeAreaLight, aimLight];
