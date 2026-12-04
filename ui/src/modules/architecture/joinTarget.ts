/**
 * The join target shown while a wall's end is dragged (forum topic 366, point 2; decision 1076): the engine says what the end
 * would join dropped where it is now (`architecture.joinTarget`), drawn as a guide from the end to the joint with the kind of join;
 * with Alt held the end joins nothing (`autoJoin: false` on the drop) and the guide says so. One question at a time: while one is
 * out, the latest point waits and is asked next, so a fast drag never queues the engine.
 */

import { query } from '../../engine/session';
import type { Grip, GripStep, Vec2 } from '../../platform/module';

export interface JoinTarget { wallId: string; name: string; kind: 'L' | 'T' | 'Butt' | 'X'; x: number; y: number }

/** What the guide says for each kind of join. */
export const KIND_LABEL: Record<JoinTarget['kind'], string> = { L: 'Joins here: corner', T: 'Joins here: T', Butt: 'Joins here: in line', X: 'Joins here: crossing' };
export const NO_JOIN_LABEL = 'Alt: no join';

type Ask = (at: Vec2) => Promise<JoinTarget | null>;

/** A drag's guide: the target last answered for this end, asking again as the end moves (one question out at a time). */
export function joinGuide(ask: Ask): (at: Vec2, mods?: { alt?: boolean }) => { a: Vec2; b: Vec2; label?: string } | null {
  let answer: JoinTarget | null = null;
  let asked: Vec2 | null = null;
  let waiting: Vec2 | null = null;
  let out = false;
  const send = (at: Vec2): void => {
    out = true;
    asked = at;
    void ask(at).then((t) => { answer = t; }, () => { answer = null; }).finally(() => {
      out = false;
      const next = waiting;
      waiting = null;
      if (next) send(next);
    });
  };
  return (at, mods) => {
    if (mods?.alt) return { a: at, b: at, label: NO_JOIN_LABEL };
    if (!asked || Math.hypot(asked.x - at.x, asked.y - at.y) > 1e-4) {
      if (out) waiting = at;
      else send(at);
    }
    if (!answer) return null;
    return { a: at, b: { x: answer.x, y: answer.y }, label: KIND_LABEL[answer.kind] };
  };
}

/** The engine's answer for a wall's end put at an axis point. */
export const askJoinTarget = (id: string, end: 'start' | 'end'): Ask => (at) =>
  query<JoinTarget>('architecture.joinTarget', { id, end, x: at.x, y: at.y });

/**
 * A wall's end grips with the join target shown while dragged, and Alt on the drop to join nothing. `axisAt` turns the point the
 * grip is dragged to into the axis end the engine asks about (the grip is on a kept reference line, decision 685).
 */
export function withJoinTargets(id: string, grips: Grip[], axisAt: (end: 'start' | 'end', at: Vec2) => Vec2): Grip[] {
  return grips.map((g) => {
    if ((g.key !== 'start' && g.key !== 'end') || !g.step) return g;
    const end = g.key;
    const step = g.step;
    const guide = joinGuide((at) => askJoinTarget(id, end)(axisAt(end, at)));
    return {
      ...g,
      guide,
      step: (to: Vec2, mods?: { alt?: boolean }): GripStep | null => {
        const s = step(to, mods);
        return s && mods?.alt ? { ...s, args: { ...s.args, autoJoin: false } } : s;
      },
    };
  });
}
