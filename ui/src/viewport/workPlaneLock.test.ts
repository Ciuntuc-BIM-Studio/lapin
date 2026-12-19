import { describe, expect, it } from 'vitest';
import { nextWorkPlaneLock, workPlaneNormalForLock } from './workPlaneLock';

describe('workPlaneLock (Forum #362 ← / → vertical plane lock)', () => {
  it('cycles free -> x -> y -> free with ArrowRight and reverses with ArrowLeft', () => {
    expect(nextWorkPlaneLock('free', 'ArrowRight')).toBe('x');
    expect(nextWorkPlaneLock('x', 'ArrowRight')).toBe('y');
    expect(nextWorkPlaneLock('y', 'ArrowRight')).toBe('free');
    expect(nextWorkPlaneLock('free', 'ArrowLeft')).toBe('y');
    expect(nextWorkPlaneLock('y', 'ArrowLeft')).toBe('x');
    expect(nextWorkPlaneLock('x', 'ArrowLeft')).toBe('free');
  });

  it('returns unit normal for locked axes and null for free', () => {
    expect(workPlaneNormalForLock('x')).toEqual([1, 0, 0]);
    expect(workPlaneNormalForLock('y')).toEqual([0, 1, 0]);
    expect(workPlaneNormalForLock('free')).toBeNull();
  });
});
