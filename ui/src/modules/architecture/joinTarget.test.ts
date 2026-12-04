import { describe, expect, it } from 'vitest';
import { joinGuide, KIND_LABEL, NO_JOIN_LABEL, withJoinTargets, type JoinTarget } from './joinTarget';
import type { Grip } from '../../platform/module';

const flush = () => new Promise((r) => setTimeout(r, 0));

describe('the join target shown while a wall end is dragged (decision 1076)', () => {
  it('asks once at a time, shows the last answer, and says "no join" with Alt', async () => {
    const asked: { x: number; y: number }[] = [];
    const answers: ((t: JoinTarget | null) => void)[] = [];
    const guide = joinGuide((at) => { asked.push(at); return new Promise((r) => answers.push(r)); });
    expect(guide({ x: 1, y: 0 })).toBeNull();
    // While the first question is out, a new point waits; the one after it replaces it.
    guide({ x: 2, y: 0 });
    guide({ x: 3, y: 0 });
    expect(asked).toEqual([{ x: 1, y: 0 }]);
    answers[0]({ wallId: 'b', name: 'B', kind: 'T', x: 0, y: 0 });
    await flush();
    expect(asked).toEqual([{ x: 1, y: 0 }, { x: 3, y: 0 }]);
    expect(guide({ x: 3, y: 0 })).toEqual({ a: { x: 3, y: 0 }, b: { x: 0, y: 0 }, label: KIND_LABEL.T });
    expect(guide({ x: 3, y: 0 }, { alt: true })).toEqual({ a: { x: 3, y: 0 }, b: { x: 3, y: 0 }, label: NO_JOIN_LABEL });
    answers[1](null);
    await flush();
    expect(guide({ x: 3, y: 0 })).toBeNull();
  });

  it('adds autoJoin: false to an end grip\'s drop with Alt, and leaves the other grips alone', () => {
    const grips: Grip[] = [
      { key: 'start', kind: 'end', at: { x: 0, y: 0 }, step: (to) => ({ command: 'architecture.updateWall', args: { x1: to.x } }) },
      { key: 'arc', kind: 'radius', at: { x: 1, y: 0 }, step: () => ({ command: 'architecture.updateWall', args: {} }) },
    ];
    const [start, arc] = withJoinTargets('w', grips, (_end, at) => at);
    expect(start.guide).toBeTypeOf('function');
    expect(start.step!({ x: 2, y: 0 })).toEqual({ command: 'architecture.updateWall', args: { x1: 2 } });
    expect(start.step!({ x: 2, y: 0 }, { alt: true })).toEqual({ command: 'architecture.updateWall', args: { x1: 2, autoJoin: false } });
    expect(arc).toBe(grips[1]);
  });
});
