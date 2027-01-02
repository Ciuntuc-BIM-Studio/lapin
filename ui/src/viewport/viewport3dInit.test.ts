import { describe, expect, it } from 'vitest';
import { readFileSync } from 'node:fs';

const src = readFileSync(new URL('./Viewport3D.tsx', import.meta.url), 'utf8');

describe('the 3D view\'s setup is safe when it throws part-way (decision 5393)', () => {
  it('declares what the light timer calls as a hoisted function, so a failed setup cannot leave it hitting an uninitialised binding', () => {
    expect(src).toMatch(/\n\s+function glowFixtures\(on: boolean\) \{/);
    expect(src).not.toMatch(/const glowFixtures = /);
  });

  it('stops the light timer and its late replies when the setup is cleaned up', () => {
    expect(src).toMatch(/let torn = false;/);
    expect(src).toMatch(/torn = true;\s+clearTimeout\(lightTimer\);/);
    expect(src).toMatch(/lightTimer = window\.setTimeout\(async \(\) => \{\s+if \(torn\) return;/);
  });
});
