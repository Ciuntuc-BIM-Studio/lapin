import { describe, expect, it } from 'vitest';
import { contextUsable, createUsableRenderer, mayRebuild, MAX_AUTO_REBUILDS, REBUILD_WINDOW_MS, type GlProbe, type MadeRenderer } from './glContext';

const gl = (over: Partial<GlProbe> = {}): GlProbe => ({
  VERTEX_SHADER: 1, HIGH_FLOAT: 2,
  isContextLost: () => false,
  getShaderPrecisionFormat: () => ({ precision: 23 }),
  ...over,
});
/** A lost context as in the report: it answers null, which three.js then reads `.precision` from. */
const lost = (): GlProbe => gl({ getShaderPrecisionFormat: () => null });

function renderer(ctx: GlProbe, log: string[] = []): MadeRenderer {
  return { getContext: () => ctx, dispose: () => { log.push('dispose'); }, forceContextLoss: () => { log.push('lose'); } };
}

describe('contextUsable', () => {
  it('accepts a live context and refuses missing, lost and unanswering ones', () => {
    expect(contextUsable(gl())).toBe(true);
    expect(contextUsable(null)).toBe(false);
    expect(contextUsable(gl({ isContextLost: () => true }))).toBe(false);
    expect(contextUsable(lost())).toBe(false);
    expect(contextUsable(gl({ getShaderPrecisionFormat: () => { throw new Error('x'); } }))).toBe(false);
  });
});

describe('createUsableRenderer', () => {
  it('returns the first renderer that works', () => {
    const r = createUsableRenderer(() => renderer(gl()));
    expect(r.ok && r.attempts).toBe(1);
  });
  it('releases a dead one and retries once, then succeeds', () => {
    const log: string[] = [];
    let n = 0;
    const r = createUsableRenderer(() => renderer(n++ === 0 ? lost() : gl(), log));
    expect(r.ok && r.attempts).toBe(2);
    expect(log).toEqual(['dispose', 'lose']);
  });
  it('reports a failure after the retry instead of throwing, also when the constructor throws', () => {
    const dead = createUsableRenderer(() => renderer(lost()));
    expect(dead.ok).toBe(false);
    const thrown = createUsableRenderer<MadeRenderer>(() => { throw new TypeError("null is not an object (evaluating 'gl.getShaderPrecisionFormat(gl.VERTEX_SHADER, gl.HIGH_FLOAT).precision')"); });
    expect(thrown.ok).toBe(false);
    if (!thrown.ok) { expect(thrown.attempts).toBe(2); expect(thrown.error).toContain('getShaderPrecisionFormat'); }
  });
});

describe('mayRebuild', () => {
  it('allows a few rebuilds in a window, then stops; old ones are forgotten', () => {
    const t0 = 1_000_000;
    const many = Array.from({ length: MAX_AUTO_REBUILDS }, (_, i) => t0 + i);
    expect(mayRebuild([], t0)).toBe(true);
    expect(mayRebuild(many.slice(0, MAX_AUTO_REBUILDS - 1), t0 + 10)).toBe(true);
    expect(mayRebuild(many, t0 + 10)).toBe(false);
    expect(mayRebuild(many, t0 + REBUILD_WINDOW_MS + 10)).toBe(true);
  });
});

describe('who makes the renderer', () => {
  it('each setup of the view makes and releases its own (StrictMode runs a setup twice: a shared renderer kept the first setup\'s state and the live-light guide scene came out white)', async () => {
    const { readFileSync } = await import('node:fs');
    const { join } = await import('node:path');
    const src = readFileSync(join(__dirname, 'Viewport3D.tsx'), 'utf8');
    const view = src.slice(src.indexOf('function Viewport3DView('), src.indexOf('export function Viewport3D()'));
    expect(view).toContain('createUsableRenderer(');
    expect(view).toContain('release(renderer);');
    expect(src.slice(src.indexOf('export function Viewport3D()'))).not.toContain('createUsableRenderer(');
  });
});
