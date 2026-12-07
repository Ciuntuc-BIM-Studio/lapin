import { describe, expect, it } from 'vitest';
import { selectWhenStillFocused } from './cellKeys';

describe('a cell focused in the properties panel', () => {
  // select() focuses an input: a cell left before its frame came must not take the focus back (decision 1571).
  const setup = () => {
    const doc = { activeElement: null as unknown };
    const frames: (() => void)[] = [];
    const cell = (name: string) => {
      const c = { name, selected: 0, ownerDocument: doc, select() { this.selected++; doc.activeElement = this; } };
      return c;
    };
    return { doc, frames, frame: (f: () => void) => frames.push(f), cell };
  };

  it('selects its text a frame later while it still has the focus', () => {
    const { doc, frames, frame, cell } = setup();
    const turn = cell('turn');
    doc.activeElement = turn;
    selectWhenStillFocused(turn, frame);
    frames.forEach((f) => f());
    expect(turn.selected).toBe(1);
  });

  it('leaves a cell the focus has left, so the focus stays where it went', () => {
    const { doc, frames, frame, cell } = setup();
    const turn = cell('turn'), next = cell('height');
    doc.activeElement = turn;
    selectWhenStillFocused(turn, frame);
    // Enter moved down before the frame.
    doc.activeElement = next;
    selectWhenStillFocused(next, frame);
    frames.forEach((f) => f());
    expect(turn.selected).toBe(0);
    expect(next.selected).toBe(1);
    expect(doc.activeElement).toBe(next);
  });
});
