/** Phrases the interface showed in English in every language, found by scanning 191 dialogs in German (02.01.2027, docs/audit-2027-01-02-ui.md). */
import { describe, expect, it, vi } from 'vitest';
import { loadAllLanguages, translate, type Lang } from './index';

vi.setConfig({ testTimeout: 120_000 });
await loadAllLanguages();

const LANGS = ['da', 'de', 'el', 'es', 'fr', 'he', 'it', 'ja', 'lo', 'lt', 'pl', 'pt-PT', 'pt', 'ro', 'ru', 'sv', 'th', 'uk', 'vi', 'zh'] as Lang[];
const PHRASES = [
  'This plan is the level\'s default one; its own views are in the project browser.',
  'Moves the selection there, with the level (Modify › Move to storey keeps it in place)',
  'Import terrain & orthophoto from map',
  'Switch between Satellite and OpenStreetMap',
  '· this plan',
  'New column type',
];
const SAMPLES = ['Spline: more', 'Edit group: variants', 'Red brick: 2.4 × 1.2 m a tile, 219 KB in the project (ambientCG Bricks085, CC0)'];

describe('phrases once left in English', () => {
  it('are translated in every language', () => {
    for (const l of LANGS) {
      for (const p of PHRASES) expect(translate(p, l), `${l}: ${p}`).not.toBeNull();
      for (const p of SAMPLES) expect(translate(p, l), `${l}: ${p}`).not.toBeNull();
    }
  });
  it('keep the name a pattern wraps', () => {
    expect(translate('Spline: more', 'de')).toContain('Spline');
    expect(translate('Red brick: 2.4 × 1.2 m a tile, 219 KB in the project (ambientCG Bricks085, CC0)', 'de')).toContain('Bricks085');
  });
});

describe('the More menu of the bars that fit their row (audit P5, P11)', () => {
  it('is translated in every language', () => {
    for (const l of LANGS) expect(translate('More', l), l).not.toBeNull();
  });
});
