import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { DEFAULT_PREFS, readPrefs } from './prefs';
import { DISCIPLINES } from '../platform/discipline';

const lum = (hex: string): number => {
  const c = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255).map((v) => (v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4));
  return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];
};
const ratio = (a: string, b: string): number => { const [x, y] = [lum(a), lum(b)].sort((p, q) => q - p); return (x + 0.05) / (y + 0.05); };

const css = readFileSync(new URL('../theme.css', import.meta.url), 'utf8');
const SURFACES: Record<string, string[]> = {
  paper: ['#fdfbf7', '#ffffff', '#efeae0'], classic: ['#f0f0f0', '#ffffff', '#e6e6e6'], graphite: ['#1c1b19', '#22201d', '#2c2a26'], contrast: ['#ffffff'],
};

/** The tints a theme and palette give (theme.css): the palette's base block, then the theme's over it. */
function tints(theme: string, palette: string): Record<string, string> {
  const out: Record<string, string> = {};
  const blocks = [...css.matchAll(/html\[data-icon-colours="discipline"\]((?:\[[^\]]+\])*) \{([^}]*)\}/g)];
  const wants = (sel: string, ...needs: string[]) => needs.every((n) => sel.includes(n));
  for (const rank of [0, 1, 2, 3]) {
    for (const [, sel, body] of blocks) {
      const isPalette = sel.includes('data-icon-palette'), isTheme = sel.includes('data-theme');
      const here = (isPalette ? 1 : 0) + (isTheme ? 2 : 0);
      if (here !== rank) continue;
      if (isPalette && !sel.includes(`"${palette}"`)) continue;
      if (isTheme && !wants(sel, `"${theme}"`)) continue;
      for (const m of body.matchAll(/--dc-([a-z]+):\s*(#[0-9a-f]{6})/gi)) out[m[1]] = m[2];
    }
  }
  return out;
}

describe('icon colours', () => {
  it('are off until the user chooses them, and what was kept comes back', () => {
    expect(DEFAULT_PREFS.iconColours).toBe('off');
    expect(DEFAULT_PREFS.iconPalette).toBe('default');
    expect(readPrefs({}).iconColours).toBe('off');
    expect(readPrefs({ iconColours: 'discipline', iconPalette: 'safe' })).toMatchObject({ iconColours: 'discipline', iconPalette: 'safe' });
    expect(readPrefs({ iconColours: 'rainbow', iconPalette: 7 })).toMatchObject({ iconColours: 'off', iconPalette: 'default' });
  });
  for (const palette of ['default', 'safe']) for (const theme of Object.keys(SURFACES)) {
    it(`${palette} palette on ${theme}: every discipline has a tint of at least 3:1 on the panel surfaces (7:1 on contrast)`, () => {
      const t = tints(theme, palette === 'default' ? 'default' : 'safe');
      for (const d of DISCIPLINES) {
        expect(t[d], `${d} has a tint`).toBeTruthy();
        for (const bg of SURFACES[theme]) expect(ratio(t[d], bg), `${d} ${t[d]} on ${bg}`).toBeGreaterThanOrEqual(theme === 'contrast' ? 7 : 3);
      }
      expect(new Set(DISCIPLINES.map((d) => t[d])).size).toBe(DISCIPLINES.length);
    });
  }
  it('no tint is taken for the general tools\' accent on the warm themes (civil was a brown that read as the accent: the Site tab looked untinted)', () => {
    const dist = (a: string, b: string) => Math.hypot(...[1, 3, 5].map((i) => parseInt(a.slice(i, i + 2), 16) - parseInt(b.slice(i, i + 2), 16)));
    const accents: Record<string, string> = { paper: '#b5532d', graphite: '#e07a4f' };
    for (const palette of ['default', 'safe']) for (const theme of ['paper', 'graphite']) {
      const t = tints(theme, palette);
      for (const d of DISCIPLINES) expect(dist(t[d], accents[theme]), `${palette} ${theme} ${d}`).toBeGreaterThan(60);
    }
  });
});
