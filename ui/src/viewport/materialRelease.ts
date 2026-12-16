/**
 * Materials let go a moment later (in-app report #330, decision 3701).
 *
 * three.js keeps one compiled shader program per set of a material's settings, shared by every material with those settings,
 * and deletes it when the last material using it is disposed. An edit builds the changed elements again: their old meshes
 * were disposed before the new ones were drawn, so the program of a look only those elements used (an element drawn as
 * itself while it settles, out of the merged batches; a window's glass; a wall's material lit by the probes) was deleted
 * and compiled again on the next frame, two to four programs on every edit. Compiling is slow (hundreds of milliseconds a
 * program through ANGLE on Windows), and the view froze after each change. A material let go here is disposed only after
 * `RELEASE_MS`: by then the new elements have been drawn and hold the program, which stays compiled.
 */

import type * as THREE from 'three';

/** How long a material let go waits before it is disposed (ms): longer than an element's first frames after an edit. */
export const RELEASE_MS = 3000;

const waiting = new Map<THREE.Material, number>();
let timer: ReturnType<typeof setTimeout> | null = null;

/** The material disposed `RELEASE_MS` from now (once, however often it is let go). */
export function releaseMaterial(m: THREE.Material, now = Date.now()): void {
  if (!waiting.has(m)) waiting.set(m, now + RELEASE_MS);
  if (timer === null) timer = setTimeout(tick, RELEASE_MS);
}

function tick(): void {
  timer = null;
  flushMaterials(Date.now());
  if (waiting.size) timer = setTimeout(tick, RELEASE_MS);
}

/** The materials whose wait is over by `now` disposed (all of them without `now`); how many were. */
export function flushMaterials(now = Infinity): number {
  let n = 0;
  for (const [m, due] of waiting) {
    if (due > now) continue;
    waiting.delete(m);
    m.dispose();
    n++;
  }
  return n;
}

/** How many materials wait to be disposed (the tests'). */
export function waitingMaterials(): number {
  return waiting.size;
}
