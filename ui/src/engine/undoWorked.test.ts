import { describe, expect, it } from 'vitest';
import { undoWorked, useSession } from './session';

/** A typed distance after a move is redone only when the undo took (audit 24.12.2026, finding 2). */
describe('undoWorked', () => {
  it('is false when the engine refused (undefined) or the version did not move', async () => {
    expect(await undoWorked(async () => undefined)).toBe(false);
    expect(await undoWorked(async () => null)).toBe(false);
  });
  it('is true when the undo answered and the model moved on', async () => {
    const v = useSession.getState().version;
    expect(await undoWorked(async () => { useSession.setState({ version: v + 1 }); return null; })).toBe(true);
  });
});
