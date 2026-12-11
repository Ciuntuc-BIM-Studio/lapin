import { describe, expect, it } from 'vitest';
import { openMaterialsFrom, takeStash } from './dialogReturn';

describe('takeStash', () => {
  it('gives the state once, and again within the same tick (StrictMode renders a mounting dialog twice)', async () => {
    openMaterialsFrom('joinery', 'Oak', { spec: 1 });
    expect(takeStash('joinery')).toEqual({ spec: 1 });
    expect(takeStash('joinery')).toEqual({ spec: 1 });
    await new Promise((r) => setTimeout(r, 5));
    expect(takeStash('joinery')).toBeNull();
  });
});
