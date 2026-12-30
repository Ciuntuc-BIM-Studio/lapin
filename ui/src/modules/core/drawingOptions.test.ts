import { describe, expect, it } from 'vitest';
import { DEFAULT_FLOOR_SLOPE_MARKS, dateFormatArg, dateFormatChoice, dateFormatOf, dateUpperArg, DRAWING_LANGUAGES, SLOPE_NOTATIONS, clearHeightLessThreshold, clearHeightLessThresholdArg, drawingLangArg, floorSlopeMarkChoices, floorSlopeMarksArg, slopeNotationArg } from './drawingOptions';

describe('drawing options in the drafting standards', () => {
  it('offers the usual scales for floors\' slope marks, 1:50 the default kept as none', () => {
    expect(DEFAULT_FLOOR_SLOPE_MARKS).toBe(50);
    expect(floorSlopeMarkChoices().map((c) => c.value)).toEqual([20, 50, 100, 200, 100000]);
    expect(floorSlopeMarkChoices()[1].label).toBe('at 1:50 and larger');
    expect(floorSlopeMarksArg(50)).toBeNull();
    expect(floorSlopeMarksArg(100)).toBe(100);
  });
  it('shows a project\'s own threshold among them', () => {
    expect(floorSlopeMarkChoices(75).map((c) => c.value)).toEqual([20, 50, 75, 100, 200, 100000]);
    expect(floorSlopeMarkChoices(100).length).toBe(5);
  });
  it('takes a door\'s threshold off its clear height unless the project says not (forum topic 204), the default kept as none', () => {
    expect(clearHeightLessThreshold(undefined)).toBe(true);
    expect(clearHeightLessThreshold(null)).toBe(true);
    expect(clearHeightLessThreshold(false)).toBe(false);
    expect(clearHeightLessThresholdArg(true)).toBeNull();
    expect(clearHeightLessThresholdArg(false)).toBe(false);
  });
  it('keeps English drawings as none', () => {
    expect(drawingLangArg('en')).toBeNull();
    expect(drawingLangArg('ro')).toBe('ro');
  });
  it('offers the languages the engine writes drawings in', () => {
    expect(DRAWING_LANGUAGES).toEqual(['en', 'ro', 'es', 'de', 'fr', 'da', 'it', 'pl', 'pt', 'lo', 'zh']);
  });
});

describe('the follow-ups\' words', async () => {
  const { loadAllLanguages, translate, LANGUAGES } = await import('../../i18n');
  await loadAllLanguages();
  it('call a channel a drainage channel, never the steel U', () => {
    expect(translate('Drainage channel', 'ro')).toBe('Rigolă de drenaj');
    expect(translate('Drainage channel schedule', 'ro')).toBe('Extrasul rigolelor de drenaj');
    expect(translate('Channel', 'ro')).toBe('U');
  });
  it('give a channel\'s grade its fall\'s meaning, a timber\'s grade its class', () => {
    expect(translate('Grade', 'ro', 'slope')).toBe('Panta');
    expect(translate('Grade', 'ro')).toBe('Clasa');
    for (const { id } of LANGUAGES) if (id !== 'en') expect(translate('Grade', id, 'slope'), id).not.toBeNull();
  });
  it('translate the clear height option and the threshold in plan in every language (forum topic 204)', () => {
    for (const { id } of LANGUAGES) if (id !== 'en') for (const w of ['Door clear height less the threshold', 'Threshold drawn in plan']) expect(translate(w, id), `${id} ${w}`).not.toBeNull();
  });
  it('translate the two drafting options in every language', () => {
    for (const { id } of LANGUAGES) if (id !== 'en') for (const w of ['Floor slope marks', 'Project language (drawings)', 'at 1:50 and larger', 'at every scale']) expect(translate(w, id), `${id} ${w}`).not.toBeNull();
  });
  it('offers the engine\'s roof pitch notations, degrees first and kept as none (decision 3867)', () => {
    expect(SLOPE_NOTATIONS.map((c) => c.value)).toEqual(['deg', 'percent', 'ratio', 'in12', 'deg-percent']);
    expect(slopeNotationArg('deg')).toBeNull();
    expect(slopeNotationArg('ratio')).toBe('ratio');
  });
});

describe('date format helpers', () => {
  it('detects presets and custom patterns', () => {
    expect(dateFormatChoice(null)).toBe('dd.MM.yyyy');
    expect(dateFormatChoice('yyyy-MM-dd')).toBe('yyyy-MM-dd');
    expect(dateFormatChoice('dd-MMM-yyyy')).toBe('custom');
    expect(dateFormatOf('  ')).toBe('dd.MM.yyyy');
  });
  it('maps to the command arguments', () => {
    expect(dateFormatArg('dd.MM.yyyy')).toBeNull();
    expect(dateFormatArg('')).toBeNull();
    expect(dateFormatArg(' dd-MMM-yyyy ')).toBe('dd-MMM-yyyy');
    expect(dateUpperArg(true)).toBe(true);
    expect(dateUpperArg(false)).toBeNull();
  });
});
