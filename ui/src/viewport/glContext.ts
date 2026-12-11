/**
 * The 3D view's graphics context, made safely. A webview (WKWebView in the desktop shell) limits the live WebGL contexts and
 * drops the oldest, and the GPU process can reset them: three.js then throws from its constructor ("null is not an object
 * (evaluating 'gl.getShaderPrecisionFormat(...).precision')") because a lost context answers null. The decisions live here,
 * pure, so they are tested with a mock context; Viewport3D.tsx wires them to the DOM.
 */

/** The part of a WebGL context this file asks about. */
export interface GlProbe {
  isContextLost(): boolean;
  getShaderPrecisionFormat(shaderType: number, precisionType: number): { precision: number } | null;
  readonly VERTEX_SHADER: number;
  readonly HIGH_FLOAT: number;
}

/** Whether a context can be drawn on: present, not lost, and answering what three.js asks first. Never throws. */
export function contextUsable(gl: GlProbe | null | undefined): boolean {
  if (!gl) return false;
  try {
    if (gl.isContextLost()) return false;
    return gl.getShaderPrecisionFormat(gl.VERTEX_SHADER, gl.HIGH_FLOAT) != null;
  } catch {
    return false;
  }
}

/** A renderer as far as the helper cares: its context, and how to release it. */
export interface MadeRenderer {
  getContext(): GlProbe;
  dispose(): void;
  forceContextLoss(): void;
}

export type GlResult<R> = { ok: true; renderer: R; attempts: number } | { ok: false; attempts: number; error: string };

/**
 * Makes a renderer with `make` (which must use a fresh canvas each call) and checks its context; a failure (a throw, a lost or
 * unanswering context) releases what was made and tries once more, then reports instead of throwing.
 */
export function createUsableRenderer<R extends MadeRenderer>(make: () => R, tries = 2): GlResult<R> {
  let error = 'no graphics context';
  for (let attempt = 1; attempt <= tries; attempt++) {
    let renderer: R | null = null;
    try {
      renderer = make();
      if (contextUsable(renderer.getContext())) return { ok: true, renderer, attempts: attempt };
      error = 'the graphics context is lost or unavailable';
    } catch (e) {
      error = e instanceof Error ? e.message : String(e);
    }
    if (renderer) release(renderer);
  }
  return { ok: false, attempts: tries, error };
}

/** Disposes a renderer and frees its context, whatever state it is in. Only for a canvas that will not be used again. */
export function release(renderer: MadeRenderer | null | undefined): void {
  if (!renderer) return;
  try { renderer.dispose(); } catch { /* already gone */ }
  try { renderer.forceContextLoss(); } catch { /* already gone */ }
}

/** The view's state: it runs, waits for a lost context to come back, or has none and says so. */
export type GlState = 'starting' | 'running' | 'restoring' | 'failed';

/** How often the context may be lost and rebuilt on its own before the view stops and asks the user (a loop of losses would never end). */
export const MAX_AUTO_REBUILDS = 3;
export const REBUILD_WINDOW_MS = 30_000;
/** How long a lost context is waited for before the view is rebuilt on a fresh one. */
export const RESTORE_WAIT_MS = 1500;

/** The rebuild policy: given the times of the rebuilds so far, whether another one is allowed now. */
export function mayRebuild(rebuilds: readonly number[], now: number): boolean {
  return rebuilds.filter((t) => now - t < REBUILD_WINDOW_MS).length < MAX_AUTO_REBUILDS;
}
