import { describe, expect, it } from 'vitest';
import { figureInput, typedValue, type BuildingFigure } from './buildingSummary';
import { LANGUAGES, loadLanguage, translate } from '../../i18n';

const fig = (unit: BuildingFigure['unit']) => ({ unit });

describe('building summary', () => {
  it('shows a figure in the field with the decimals of its unit', () => {
    expect(figureInput(fig('m2'), 336.004)).toBe(336);
    expect(figureInput(fig('count'), 2.6)).toBe(3);
    expect(figureInput(fig('ratio'), 0.1604)).toBe(0.16);
    expect(figureInput(fig('deg'), 45.04)).toBe(45);
    expect(figureInput(fig('m'), null)).toBeNull();
    expect(figureInput(fig('m'), Number.NaN)).toBeNull();
  });

  it('types a count as a whole number and lets an empty field measure again', () => {
    expect(typedValue(fig('count'), 2.6)).toBe(3);
    expect(typedValue(fig('m3'), 1000.5)).toBe(1000.5);
    expect(typedValue(fig('m3'), null)).toBeNull();
  });

  it('is translated in every language', async () => {
    const phrases = ['Building summary', 'Coverage reads', 'Not usable by function', 'The height goes to', 'Usable', 'by its function',
      'Building summary schedule', 'Reference ground level', 'Coverage ratio', 'Usable floor area'];
    // Every language loaded at once, then each checked: loading them one after the other took about 20 s on a loaded machine,
    // past the usual 5 s (the same phrases checked in every language as before; decision 5325).
    const langs = LANGUAGES.map((l) => l.id).filter((id) => id !== 'en');
    await Promise.all(langs.map((id) => loadLanguage(id)));
    for (const id of langs) for (const p of phrases) expect(translate(p, id), `${id}: ${p}`).toBeTruthy();
    expect(translate('Building summary', 'ro')).toBe('Sinteza clădirii');
  }, 120_000);
});
