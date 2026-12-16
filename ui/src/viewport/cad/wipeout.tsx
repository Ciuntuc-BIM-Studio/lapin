/**
 * WIPEOUT and WIPEOUTFRAME (in-app report #310), as AutoCAD and BricsCAD have them. A wipeout is a closed drafted shape whose fill
 * is the paper's colour (`infill.wipeout`): it covers what is drawn under it in the view's draw order, on the screen (a dark plan's
 * paper there), on sheets, in the PDF, and DXF writes the standard WIPEOUT entity. WIPEOUT draws one by its points (Enter closes
 * it), or makes one of a closed polyline, rectangle, circle or ellipse (P, Polyline); F (Frames) sets WIPEOUTFRAME, the project's
 * frames: 0 off (not printed), 1 on (printed, the default), 2 on the screen only. A wipeout may keep its own frame Always on.
 */

import { Eraser } from 'lucide-react';
import { execute, query } from '../../engine/session';
import type { ToolDef, Vec2 } from '../../platform/module';
import { cadHost, cadLog, registerCommand, startCommand, useCad, type Step } from './session';
import { toJson, type Shape } from './shapes';
import { closesShape } from '../../modules/drafting/draftHatch';

/** WIPEOUTFRAME's values: 0 frames hidden and not printed, 1 shown and printed, 2 shown on the screen only. */
export type WipeoutFrame = 0 | 1 | 2;

export const FRAME_WORDS: Record<WipeoutFrame, string> = { 0: 'Off', 1: 'On', 2: 'Display only' };

/** A typed answer to WIPEOUTFRAME (0, 1, 2, ON, OFF, D/DISPLAY), or null when it is none of them. */
export function frameValue(typed: string | number): WipeoutFrame | null {
  const t = String(typed).trim().toUpperCase();
  if (t === '0' || t === 'OFF') return 0;
  if (t === '1' || t === 'ON') return 1;
  if (t === '2' || t === 'D' || t === 'DISPLAY' || t === 'DISPLAYONLY') return 2;
  return null;
}

/** The fill a wipeout carries (`drafting.draw` / `drafting.updateDraft`'s infill). */
export const WIPEOUT_INFILL = { wipeout: true } as const;

/** drafting.draw's arguments for a wipeout through these points (three or more), or null when they make no area. */
export function wipeoutDrawArgs(viewId: string, layer: string, pts: readonly Vec2[]): Record<string, unknown> | null {
  if (pts.length < 3) return null;
  let a = 0;
  for (let i = 0; i < pts.length; i++) { const p = pts[i], q = pts[(i + 1) % pts.length]; a += p.x * q.y - q.x * p.y; }
  if (Math.abs(a) < 1e-12) return null;
  return { viewId, layer, shapes: [{ type: 'polyline', pts: pts.map((p) => [p.x, p.y]), closed: true }], infill: { ...WIPEOUT_INFILL } };
}

/** Whether a drafted node's shape may become a wipeout: a closed polyline (a rectangle), a circle, a whole ellipse, a closed spline. */
export const makesWipeout = (shape: Record<string, unknown> | null | undefined): boolean => closesShape(shape);

async function setFrame(v: WipeoutFrame): Promise<void> {
  if (await execute('drafting.setWipeoutFrame', { value: v }) !== null) cadLog(`WIPEOUTFRAME = ${v} (${FRAME_WORDS[v]}).`);
}

/** The step that asks WIPEOUTFRAME's new value, showing the current one. */
function frames(current: WipeoutFrame | null, then: () => Step | null): Step {
  const take = (v: WipeoutFrame | null) => async () => { if (v != null) await setFrame(v); return then(); };
  return {
    prompt: `Wipeout frames [ON/OFF/Display only] (0, 1 or 2)${current != null ? ` <${current}>` : ''}`, want: 'none',
    keywords: { ON: take(1), OFF: take(0), D: take(2), DISPLAY: take(2), 0: take(0), 1: take(1), 2: take(2) },
    scalar: (n) => { const v = frameValue(n); if (v == null) { cadLog('WIPEOUTFRAME is 0, 1 or 2.'); return frames(current, then); } return take(v)(); },
    enter: () => then(),
  };
}

async function currentFrame(): Promise<WipeoutFrame | null> {
  const r = await query<{ value?: number }>('drafting.wipeoutFrame').catch(() => null);
  return r && (r.value === 0 || r.value === 1 || r.value === 2) ? r.value : null;
}

/** WIPEOUT: points of a polygon (Enter closes it), or P for a closed shape made a wipeout, or F for the frames. */
export function wipeout(): Step {
  const polygon = (pts: Vec2[]): Step => ({
    prompt: pts.length ? 'Next point (Enter closes the wipeout)' : 'First point [Frames/Polyline]', want: 'point', base: pts[pts.length - 1] ?? null,
    preview: (c): Shape[] => (pts.length ? [{ type: 'polyline', pts: [...pts, c], closed: pts.length >= 2 }] : []),
    point: (p) => polygon([...pts, p]),
    ...(pts.length ? {} : { keywords: { F: () => framesFirst(), FRAMES: () => framesFirst(), P: () => fromShape(), POLYLINE: () => fromShape() } }),
    enter: async () => {
      const h = cadHost();
      const args = h ? wipeoutDrawArgs(h.viewId, useCad.getState().layer, pts) : null;
      if (!args) { if (pts.length) cadLog('A wipeout needs three points or more around an area.'); return null; }
      const r = await execute('drafting.draw', args) as { ids?: string[] } | null;
      if (r?.ids?.length) cadLog('Wipeout drawn.');
      return null;
    },
  });
  const fromShape = (): Step => ({
    prompt: 'Select a closed polyline, rectangle, circle or ellipse', want: 'pick',
    pick: async (hit) => {
      const s = toJson(hit.shape) as unknown as Record<string, unknown>;
      if (!makesWipeout(s)) { cadLog('A wipeout is made of a closed shape: a closed polyline, a rectangle, a circle or an ellipse.'); return fromShape(); }
      if (await execute('drafting.updateDraft', { ids: [hit.id], infill: { ...WIPEOUT_INFILL } }) !== null) cadLog('The shape is a wipeout now.');
      return fromShape();
    },
    enter: () => null,
  });
  const framesFirst = async (): Promise<Step | null> => frames(await currentFrame(), () => null);
  return polygon([]);
}

/** WIPEOUTFRAME: the project's frames, 0, 1 or 2. */
export async function wipeoutFrame(): Promise<Step | null> {
  return frames(await currentFrame(), () => null);
}

registerCommand({ names: ['WIPEOUT', 'WIPE'], label: 'Wipeout', start: wipeout });
registerCommand({ names: ['WIPEOUTFRAME'], label: 'Wipeout frames', start: wipeoutFrame });

export const wipeoutTool: ToolDef = {
  id: 'cad.wipeout', label: 'Wipeout', icon: Eraser,
  tooltip: 'Mask what lies under an area with the paper colour: pick its points, or P for a closed shape; its frame shows or hides (WIPEOUTFRAME)',
  run: () => void startCommand('WIPEOUT'),
};
