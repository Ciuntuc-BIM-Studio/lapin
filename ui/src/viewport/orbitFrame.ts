/**
 * What a 3D frame drawn while the camera moves leaves for the still one (decision 3552; docs/plan-instancing.md, "Orbiting:
 * what waits for the still frame"). An orbit's frames come one after another; work that does not change what the moving picture
 * needs (the reflection probes' and the bounced light's bakes, the glass's back-to-front order) waits for the camera to stop,
 * and the camera's pose reaches the interface once a frame, not once per pointer event. The still frame is the same picture as
 * before: what waited is done then.
 *
 * The logic alone (no three, no DOM, no clock of its own), so it is tested on its own (orbitFrame.test.ts).
 */

/**
 * Work held while the camera moves: asked each frame whether it may run. A frame that held some is remembered, so the view
 * draws a still frame once the camera stops (the work runs then).
 */
export class StillWork {
  private held = false;

  /** This frame: whether the work `wanted` runs now (never while `moving`; a held one owed to the still frame). */
  frame(moving: boolean, wanted: boolean): boolean {
    if (moving) {
      if (wanted) this.held = true;
      return false;
    }
    this.held = false;
    return wanted;
  }

  /** Whether a moving frame held work that a still frame must do. */
  get owed(): boolean { return this.held; }
}

/**
 * One call per animation frame however often it is asked for: the camera's pose published once a frame (`ask` from each
 * pointer move), `flush` from the frame itself so the interface follows the picture drawn, `now` for the calls that must be seen
 * at once (a fly-to's step, a jump), which drop an ask still waiting.
 */
export function perFrame(fn: () => void, raf: (cb: () => void) => number = (cb) => requestAnimationFrame(cb), caf: (id: number) => void = (id) => cancelAnimationFrame(id)) {
  let id = 0;
  return {
    ask(): void { if (!id) id = raf(() => { id = 0; fn(); }); },
    flush(): void { if (!id) return; caf(id); id = 0; fn(); },
    now(): void { if (id) { caf(id); id = 0; } fn(); },
    cancel(): void { if (id) caf(id); id = 0; },
    get waiting(): boolean { return id !== 0; },
  };
}

/** A sorting of see-through things written for an eye: where it looked from and the way it looked. */
export interface SortedFor {
  eye: readonly [number, number, number];
  dir: readonly [number, number, number];
}

/** The turn that has the glass sorted again while moving (degrees), and the move as a share of the eye's distance to the glass. */
export const RESORT_TURN_DEG = 12;
export const RESORT_MOVE_SHARE = 0.1;

/**
 * While the camera moves, whether the glass must be sorted again for the eye `now` though it was sorted for `last`: a large
 * turn (over RESORT_TURN_DEG) or a move over RESORT_MOVE_SHARE of the distance from the eye to the glass's middle `centre`.
 * Smaller ones keep the last order until the camera stops (the still frame sorts it exactly).
 */
export function resortWhileMoving(last: SortedFor, now: SortedFor, centre: readonly [number, number, number]): boolean {
  const [a, b] = [last.dir, now.dir];
  const la = Math.hypot(a[0], a[1], a[2]), lb = Math.hypot(b[0], b[1], b[2]);
  if (la < 1e-12 || lb < 1e-12) return true;
  const cos = (a[0] * b[0] + a[1] * b[1] + a[2] * b[2]) / (la * lb);
  if (cos < Math.cos((RESORT_TURN_DEG * Math.PI) / 180)) return true;
  const moved = Math.hypot(now.eye[0] - last.eye[0], now.eye[1] - last.eye[1], now.eye[2] - last.eye[2]);
  const far = Math.hypot(centre[0] - last.eye[0], centre[1] - last.eye[1], centre[2] - last.eye[2]);
  return moved > RESORT_MOVE_SHARE * far;
}
