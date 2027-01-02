import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

/** Forum topic 678: a level could not be deleted from the project browser, where views, sheets and schedules have their trash. */
describe('deleting a level in the project browser', () => {
  const src = readFileSync(new URL('./ProjectBrowser.tsx', import.meta.url), 'utf8');

  it('has a trash button on the level row and a Delete the level entry in its right-click menu', () => {
    expect(src).toMatch(/data-level-delete=\{s\.id\}/);
    expect(src).toMatch(/label: 'Delete the level'/);
  });

  it('asks first and deletes through deleteElements (one undo step, the engine refuses a level with elements)', () => {
    expect(src).toMatch(/confirmAction\('Delete the level „\{name\}”/);
    expect(src).toMatch(/deleteElements\(\[id\]\)/);
  });
});
