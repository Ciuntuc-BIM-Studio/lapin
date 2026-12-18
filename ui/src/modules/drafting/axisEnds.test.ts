import { describe, expect, it } from 'vitest';
import { axisGrips } from '../../viewport/gripKit';
import { moveAxisEndsStep, selectedTags, withEndsTogether } from './axisEnds';

describe('an axis end Shift-dragged (forum topic 421 §5a)', () => {
  const grips = (selected: string[]) => withEndsTogether(
    axisGrips({ x: 0, y: 0 }, { x: 0, y: 10 }, (s, e) => ({ command: 'drafting.updateAxis', args: { gridId: 'g', tag: '2', x1: s.x, y1: s.y, x2: e.x, y2: e.y } })),
    'g', '2', () => selected,
  );

  it('moves the end alone without Shift, every end lined up with it with Shift', () => {
    const end = grips(['g#2']).find((g) => g.key === 'end')!;
    expect(end.step!({ x: 0, y: 12 })!.command).toBe('drafting.updateAxis');
    expect(end.step!({ x: 0, y: 12 }, { shift: true })).toEqual({ command: 'drafting.moveAxisEnds', args: { gridId: 'g', tag: '2', end: 'end', to: [0, 12] } });
    const start = grips([]).find((g) => g.key === 'start')!;
    expect(start.step!({ x: 0, y: -2 }, { shift: true })!.args.end).toBe('start');
    // The middle grip still moves the axis whole.
    expect(grips([]).find((g) => g.key === 'move')!.step!({ x: 1, y: 5 }, { shift: true })!.command).toBe('drafting.updateAxis');
  });

  it('keeps to the axes selected when two or more of the grid are', () => {
    expect(selectedTags('g', ['g#1', 'w1', 'h#3', 'g#4'])).toEqual(['1', '4']);
    expect(moveAxisEndsStep('g', '2', 'end', { x: 0, y: 12 }, ['g#1', 'g#4']).args.tags).toEqual(['1', '4', '2']);
    expect(moveAxisEndsStep('g', '2', 'end', { x: 0, y: 12 }, ['g#2']).args.tags).toBeUndefined();
  });
});
