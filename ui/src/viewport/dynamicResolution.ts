/**
 * The 3D view's resolution while the camera moves (decision 1229, docs/plan-display-precision.md, "Resolution while moving").
 *
 * A view that fills many pixels with shadows, shade in corners, reflections and anti-aliasing (Medium and Realistic, on a
 * Retina or 4K screen) is held back by the pixels it fills, not by what it draws. While the camera moves (orbit, pan, zoom,
 * walk) and its frames come slowly, the view draws fewer pixels, in steps down to half the screen's density in each direction;
 * when the camera stops (IDLE_MS) it draws once more at the full density. A still view is always drawn at full resolution, and
 * where frames are already quick nothing changes at all.
 *
 * The controller here is the logic alone (no three, no DOM, no clock of its own), so it is tested on its own
 * (dynamicResolution.test.ts); Viewport3D applies the scale it chooses to the renderer and the post-processing.
 */

import { create } from 'zustand';

/** The scales of the screen's pixel density drawn while moving, finest first; the last is the floor. */
export const SCALES = [1, 0.8, 0.65, 0.5] as const;
/**
 * How long after the camera's last move the view counts as still and is drawn at full resolution (ms): IDLE_MS, longer when
 * the frames are slow (IDLE_FRAMES of the last one, up to IDLE_MAX_MS), so a slow drag is not drawn again at full resolution
 * between two of its moves.
 */
export const IDLE_MS = 150;
export const IDLE_FRAMES = 2.5;
export const IDLE_MAX_MS = 1000;

export interface DynResTuning {
  /** A step down when the moving frames take longer than this on average (ms). */
  dropMs: number;
  /** A step up when they take less than this (ms): at a 60 Hz screen's rate, the frames come every 16.7 ms when quick. */
  raiseMs: number;
  /** The moving frames averaged (the slowest of them left out: a merge or a shader compiled now and then does not decide alone). */
  window: number;
  /** Slow frames decide sooner: once this many (at least 3) took this long together (ms), they are enough. */
  quickMs: number;
  /** A step found slow is not tried again (stepping up) for this long (ms): no going back and forth. */
  slowHoldMs: number;
  /** A step down that made the frames less than this much quicker (a share) is undone and not tried for noGainHoldMs. */
  minGain: number;
  noGainHoldMs: number;
}

export const TUNING: DynResTuning = { dropMs: 25, raiseMs: 18, window: 8, quickMs: 600, slowHoldMs: 5000, minGain: 0.1, noGainHoldMs: 20_000 };

/**
 * Chooses the scale of the moving frames from how long they take. Fed with `moved` (the camera moved) and `frame` (a frame drawn
 * while moving and what it cost); asked with `scaleAt` (the scale to draw a frame at now). The scale chosen while moving is kept
 * for the next move (the model and the display are most often the same), and only ever used while moving.
 */
export class DynamicResolution {
  /** The step used while moving (an index into SCALES). */
  level = 0;
  private samples: number[] = [];
  private lastMove = Number.NEGATIVE_INFINITY;
  /** A move not drawn yet: a frame slower than IDLE_MS still counts as moving. */
  private pending = false;
  /** Steps found slow, until when (no stepping up to them before). */
  private readonly slowUntil = new Map<number, number>();
  /** Steps that did not help, until when (no stepping down to them before). */
  private readonly noGainUntil = new Map<number, number>();
  /** The average before the last step down, to see whether it helped; null when none is being checked. */
  private before: number | null = null;
  /** The last average measured (ms), for the readout. */
  lastAvg = 0;
  /** The last moving frame's time (ms). */
  private lastFrame = 0;

  /** `steps`: how many steps there are (the scales of SCALES by default; MOVING_STEPS for the effects' controller). */
  constructor(private readonly tuning: DynResTuning = TUNING, private readonly steps: number = SCALES.length) {}

  /** The camera moved at `now`. */
  moved(now: number): void { this.lastMove = now; this.pending = true; }

  /** Whether the camera counts as moving at `now`: a move not drawn yet, or one less than IDLE_MS ago. */
  moving(now: number): boolean { return this.pending || now - this.lastMove < this.idleMs(); }

  /** How long after the last move the camera counts as still (ms). */
  idleMs(): number { return Math.min(IDLE_MAX_MS, Math.max(IDLE_MS, IDLE_FRAMES * this.lastFrame)); }

  /** A frame drawn: the moves before it are on screen. */
  drawn(): void { this.pending = false; }

  /** The scale to draw a frame at `now`: the moving step while moving, else the full resolution. */
  scaleAt(now: number): number { return this.moving(now) ? SCALES[this.level] : 1; }

  /** When the view is to be drawn again at full resolution (the camera's last move and IDLE_MS), or null when it already is. */
  restoreAt(): number | null { return this.level > 0 ? this.lastMove + this.idleMs() : null; }

  /**
   * A frame drawn while moving, `ms` from when it was asked for to when it was drawn. Returns true when the step changed (the
   * frames measured so far are then dropped: the next ones are at the new scale).
   */
  frame(ms: number, now: number): boolean {
    const t = this.tuning;
    this.lastFrame = Math.max(ms, 0);
    this.samples.push(this.lastFrame);
    if (this.samples.length > t.window) this.samples.shift();
    const sum = this.samples.reduce((a, b) => a + b, 0);
    if (this.samples.length < t.window && !(this.samples.length >= 3 && sum >= t.quickMs)) return false;
    // The mean without the slowest frame.
    const avg = (sum - Math.max(...this.samples)) / (this.samples.length - 1);
    this.lastAvg = avg;
    const last = this.steps - 1;
    // The step down just taken: undone when it did not make the frames quicker (the view is held back by something else).
    if (this.before !== null) {
      const before = this.before;
      this.before = null;
      if (avg > before * (1 - t.minGain)) {
        this.noGainUntil.set(this.level, now + t.noGainHoldMs);
        return this.step(this.level - 1);
      }
    }
    if (avg > t.dropMs && this.level < last && !((this.noGainUntil.get(this.level + 1) ?? 0) > now)) {
      this.slowUntil.set(this.level, now + t.slowHoldMs);
      this.before = avg;
      return this.step(this.level + 1);
    }
    if (avg < t.raiseMs && this.level > 0 && !((this.slowUntil.get(this.level - 1) ?? 0) > now)) return this.step(this.level - 1);
    return false;
  }

  /** Back to the full resolution and nothing learnt (the setting turned off, the view's size or display changed). */
  reset(): void {
    this.level = 0;
    this.samples = [];
    this.before = null;
    this.lastFrame = 0;
    this.slowUntil.clear();
    this.noGainUntil.clear();
  }

  private step(level: number): boolean {
    this.level = Math.max(0, Math.min(this.steps - 1, level));
    this.samples = [];
    return true;
  }
}

export type DynResMode = 'auto' | 'off';
const KEY = 'lapin.render3d.dynRes';

/** The test switch (localStorage `lapin.dynRes`: '0' off, '1' on, whatever the setting), read once; null: the setting decides. */
let forced: boolean | null | undefined;
function forcedSwitch(): boolean | null {
  if (forced === undefined) {
    try {
      const v = globalThis.localStorage?.getItem('lapin.dynRes');
      forced = v === '0' ? false : v === '1' ? true : null;
    } catch { forced = null; }
  }
  return forced;
}
/** The switch set from here (the render guard's and the perf script's; undefined reads localStorage again). */
export function setDynResForced(on: boolean | null | undefined): void { forced = on; }

function stored(): DynResMode {
  try { return globalThis.localStorage?.getItem(KEY) === 'off' ? 'off' : 'auto'; } catch { return 'auto'; }
}

/** View → Display quality → Resolution while moving, kept on this computer (Automatic by default). */
export const useDynRes = create<{ mode: DynResMode }>(() => ({ mode: stored() }));

export function setDynResMode(mode: DynResMode): void {
  useDynRes.setState({ mode });
  try { globalThis.localStorage?.setItem(KEY, mode); } catch { /* kept for the session */ }
}

/** Whether the resolution may be lowered while moving: the test switch, else the setting. */
export function dynResWanted(): boolean {
  const f = forcedSwitch();
  return f ?? useDynRes.getState().mode === 'auto';
}

// ─── The effects while moving (forum topic 391, decision 2347; decision 3552) ───
// The resolution's steps help a view held back by the pixels it fills; a large model's view is held back by what the page
// sends the graphics chip each frame (a tower's 2,000 batches drawn twice in Medium: once for the picture, once more for the
// occlusion's normals), which fewer pixels do not change. So while the camera moves (the setting on Automatic) a frame leaves out
// the shade in corners (the occlusion pass redraws the whole scene for its normals) and the glow: measured on the stress tower,
// Diagram's moving frame went from 18 to 9 ms, and the controller's steps never took it (its main thread stayed under 20 ms
// while the GPU process drew the second pass). A second controller, fed with the main thread's time for each moving frame (not
// the time between frames), then decides whether far small elements are drawn as at the Fast display quality too. A still view
// always has them all: the frame drawn once the camera stops is the same picture as with the setting off.

/** What a frame leaves out: nothing when still; while moving, by the controller's step (MOVING_EFFECTS[1 + step]). */
export interface MovingEffects {
  /** The shade in corners (GTAO). */
  ao: boolean;
  /** The glow round what is very bright. */
  glow: boolean;
  /** Small far elements left out as at the Fast display quality (mergedLod.ts), whatever the project's. */
  fastLod: boolean;
}
export const MOVING_EFFECTS: readonly MovingEffects[] = [
  // Still, or the setting off: everything.
  { ao: true, glow: true, fastLod: false },
  // Moving: the controller's first step.
  { ao: false, glow: false, fastLod: false },
  { ao: false, glow: false, fastLod: true },
];
/** The controller's steps while moving (MOVING_EFFECTS without the still frame's). */
export const MOVING_STEPS = MOVING_EFFECTS.length - 1;
/** The effects of a frame: everything when not `moving` (still, or the setting off), else the controller's step `level`. */
export function effectsIndex(moving: boolean, level: number): number {
  return moving ? 1 + Math.max(0, Math.min(MOVING_STEPS - 1, level)) : 0;
}
/** The effects' steps follow the main thread's time a moving frame took (ms): a step down over 20 ms (under 50 frames a second), up under 10. */
export const EFFECTS_TUNING: DynResTuning = { dropMs: 20, raiseMs: 10, window: 8, quickMs: 300, slowHoldMs: 5000, minGain: 0.1, noGainHoldMs: 20_000 };

export type MovingFxMode = 'auto' | 'off';
const FX_KEY = 'lapin.render3d.movingFx';

/** The test switch (localStorage `lapin.movingFx`: '0' off, '1' on), read once; null: the setting decides. */
let fxForced: boolean | null | undefined;
function fxForcedSwitch(): boolean | null {
  if (fxForced === undefined) {
    try {
      const v = globalThis.localStorage?.getItem('lapin.movingFx');
      fxForced = v === '0' ? false : v === '1' ? true : null;
    } catch { fxForced = null; }
  }
  return fxForced;
}
/** The switch set from here (the render guard's and the perf scripts'; undefined reads localStorage again). */
export function setMovingFxForced(on: boolean | null | undefined): void { fxForced = on; }

function fxStored(): MovingFxMode {
  try { return globalThis.localStorage?.getItem(FX_KEY) === 'off' ? 'off' : 'auto'; } catch { return 'auto'; }
}

/** View → Display quality → Effects while moving, kept on this computer (Automatic by default). */
export const useMovingFx = create<{ mode: MovingFxMode }>(() => ({ mode: fxStored() }));

export function setMovingFxMode(mode: MovingFxMode): void {
  useMovingFx.setState({ mode });
  try { globalThis.localStorage?.setItem(FX_KEY, mode); } catch { /* kept for the session */ }
}

/** Whether effects may be left out while moving: the test switch, else the setting. */
export function movingFxWanted(): boolean {
  const f = fxForcedSwitch();
  return f ?? useMovingFx.getState().mode === 'auto';
}
