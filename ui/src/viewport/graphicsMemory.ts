/**
 * How many pixels the 3D view may fill (decision PLACEHOLDER-GL3DMEM). A webview keeps the view's buffers in the page's own process:
 * the canvas with its samples, and in Medium, Realistic and Diagram the composer's targets (the scene with its samples, the occlusion's
 * normals and depth, the glow), all at the canvas's physical size. Measured in Safari's engine (the desktop app's), the Medium view
 * cost 259 bytes a pixel: a Retina window of 3,000 x 1,900 pixels held 1.7 GB, for a model of five elements.
 *
 * The cost does not grow with the model but with the pixels, so the composer's targets keep their samples only where the scene is drawn
 * (render3d.ts), the canvas has none where the composer runs (Viewport3D.tsx), and, on a very large window, the view's pixel ratio is
 * lowered to what a fixed memory budget buys (never under 1: a pixel of the screen stays a pixel). On a window up to about 2000 x 1200
 * points the view is still drawn at the full density, and a still picture, a render or an export never uses this (they size their own).
 * View → Display quality → Memory on large windows turns it off.
 */

import { create } from 'zustand';
import type { RenderProfile } from './render3d';

export type GraphicsMemoryMode = 'auto' | 'full';

/**
 * What a physical pixel of the view costs, in bytes, by profile: the canvas (with 4 samples in the Drawing view only) and, where
 * the composer runs, its two half-float targets (one with 4 samples), the occlusion's three and the glow's. Measured in Safari's
 * engine (the desktop app's) with the footprint tool on a 2108 x 1788 pixel view: the Drawing view took 118 MB, Medium 391 MB
 * (before the changes 977 MB, 259 bytes a pixel).
 */
export const BYTES_PER_PIXEL: Record<RenderProfile, number> = {
  drawing: 35,
  medium: 105,
  realistic: 105,
  diagram: 105,
};

/** What the view's buffers may take, in MiB, on an Automatic setting. */
export const BUDGET_MIB = 1024;

/**
 * The pixel ratio to draw at: the screen's `density`, lowered so that `cssWidth` x `cssHeight` points at `profile` stay in the
 * budget; never under 1 (nor over the screen's density), and the screen's own when the setting is Full.
 */
export function memoryRatio(density: number, cssWidth: number, cssHeight: number, profile: RenderProfile, mode: GraphicsMemoryMode): number {
  const dpr = Number.isFinite(density) && density > 0 ? density : 1;
  if (mode === 'full') return dpr;
  const points = Math.max(1, cssWidth) * Math.max(1, cssHeight);
  const pixels = (BUDGET_MIB * 1024 * 1024) / BYTES_PER_PIXEL[profile];
  const fit = Math.sqrt(pixels / points);
  if (!(fit < dpr)) return dpr;
  // A step of a hundredth keeps the ratio from changing for every pixel of a resize.
  return Math.min(dpr, Math.max(1, Math.floor(fit * 100) / 100));
}

const KEY = 'lapin.render3d.memory';

function stored(): GraphicsMemoryMode {
  try { return globalThis.localStorage?.getItem(KEY) === 'full' ? 'full' : 'auto'; } catch { return 'auto'; }
}

/** View → Display quality → Memory on large windows, kept on this computer (Automatic by default). */
export const useGraphicsMemory = create<{ mode: GraphicsMemoryMode }>(() => ({ mode: stored() }));

export function setGraphicsMemoryMode(mode: GraphicsMemoryMode): void {
  useGraphicsMemory.setState({ mode });
  try { globalThis.localStorage?.setItem(KEY, mode); } catch { /* kept for the session */ }
}
