import { beforeEach, describe, expect, it, vi } from 'vitest';
import { loadLanguage, translate } from '../../i18n';
import { useAsk } from '../../shell/AskBox';
import { doubtAnswers, doubtFields, doubtText, lettersOf, lettersOk, lineFields, lineUses, readLines, settleLines, type JobLines, type LineDoubt } from './lineCodes';

const query = vi.hoisted(() => vi.fn());
vi.mock('../../engine/session', async (original) => ({ ...(await original<object>()), query }));

const near: LineDoubt = { kind: 'near', line: 'wlal1 T', point: '7', code: 'wlal1 T', other: 'wall', top: true };
const single: LineDoubt = { kind: 'single', line: 'wlal1 T', point: '7', code: 'wlal1 T', top: true };
const job = (over: Partial<JobLines>): JobLines => ({ top: 'T', foot: 'F', known: true, names: [{ name: 'wall', lines: 2, points: 6, use: 'both' }], codes: [], held: [], doubts: [], ...over });
/** Answers the question open once it is asked. */
const answer = async (over: Record<string, string> | null) => {
  await vi.waitFor(() => { if (!useAsk.getState().asking) throw new Error('nothing asked'); });
  const a = useAsk.getState().asking!;
  useAsk.setState({ asking: null });
  a.resolve(over && { ...Object.fromEntries(a.fields.map((f) => [f.key, f.value])), ...over });
  return a;
};

describe('lines from survey codes (issue #293)', () => {
  beforeEach(() => { query.mockReset(); useAsk.setState({ asking: null }); });

  it('offers each name as the project has it, a new one with its foot alone in the surface', () => {
    const names = [{ name: 'wall', lines: 2, points: 6, use: 'both' as const }, { name: '__proto__', lines: 1, points: 2 }];
    expect(lineFields(names).map((f) => [f.label, f.value])).toEqual([['wall (Lines: 2)', 'both'], ['__proto__ (Lines: 1)', 'foot']]);
    expect(JSON.stringify(lineUses(names, { l0: 'foot', l1: 'both' }))).toBe('{"wall":"foot","__proto__":"both"}');
  });

  it('takes letters the engine takes, and starts from the language', () => {
    expect(lettersOf('it')).toEqual({ top: 'T', foot: 'P' });
    expect(lettersOf('en')).toEqual({ top: 'T', foot: 'F' });
    expect([{ top: 'T', foot: 't' }, { top: '', foot: 'F' }, { top: 'T', foot: '1' }].some(lettersOk)).toBe(false);
    expect(lettersOk({ top: 'Κ', foot: 'Π' })).toBe(true);
  });

  it('asks each point once and gives back only what was changed', () => {
    const fields = doubtFields([near, single], ['wlal1 T', 'wall9 F']);
    expect(fields.map((f) => f.key)).toEqual(['p:7', 't:wlal1 T']);
    expect(doubtAnswers([near, single], { 'p:7': 'wall1 T', 't:wlal1 T': '0' })).toEqual({ recode: { 7: 'wall1 T' }, trust: [] });
    expect(doubtAnswers([near], { 'p:7': 'wlal1 T', 't:wlal1 T': '1' })).toEqual({ recode: {}, trust: ['wlal1 T'] });
    expect(doubtText(near)).toBe('Line wlal1 T: is its name “wall”?');
  });

  it('says each doubt in the language chosen', async () => {
    await loadLanguage('it');
    const all = (['near', 'single', 'unpaired', 'upside', 'long', 'crosses', 'form'] as const).flatMap((kind) => [true, false].map((top) => doubtText({ ...near, kind, top })));
    for (const text of all) expect(translate(text, 'it'), text).toBeTruthy();
    expect(translate(doubtText({ ...near, kind: 'upside', line: 'wall1 F' }), 'it')).toBe('Il punto 7 della linea wall1 F è più alto della testa in quel tratto.');
  });

  it("reads a project with no letters by the language's, else by T and F", async () => {
    query.mockResolvedValueOnce(job({ known: false, names: [] })).mockResolvedValueOnce(job({ foot: 'P' }));
    expect((await readLines('x', 'it'))!.foot).toBe('P');
    query.mockReset();
    query.mockResolvedValueOnce(job({ known: false })).mockResolvedValueOnce(job({ foot: 'P', names: [] }));
    expect((await readLines('x', 'it'))!.foot).toBe('F');
  });

  it('reads the job again with a code corrected, and is done when nothing new is in doubt', async () => {
    query.mockResolvedValueOnce(job({ doubts: [near, single], held: ['wlal1 T'] })).mockResolvedValueOnce(job({}));
    const done = settleLines('x', 'title', { lineUses: { wall: 'both' }, letters: { top: 'T', foot: 'F' } });
    expect((await answer({ 'p:7': 'wall1 T' })).message).toContain('has one point only: 7.');
    expect((await done)!.recode).toEqual({ 7: 'wall1 T' });
    expect(query.mock.calls[1][1].recode).toEqual({ 7: 'wall1 T' });
  });

  it('does not ask again what was left as it is, asks the use of a name a correction brings in, and drops the import on cancel', async () => {
    query.mockResolvedValue(job({ doubts: [near], held: ['wlal1 T'] }));
    let done = settleLines('x', 'title', { lineUses: {}, letters: { top: 'T', foot: 'F' } });
    await answer({});
    expect(await done).toMatchObject({ recode: {}, trust: [] });
    query.mockReset();
    query.mockResolvedValueOnce(job({ names: [{ name: 'kerb', lines: 1, points: 2, use: null }] })).mockResolvedValueOnce(job({}));
    done = settleLines('x', 'title', { lineUses: { wall: 'both' }, letters: { top: 'T', foot: 'F' } });
    await answer({ l0: 'both' });
    expect((await done)!.lineUses).toEqual({ wall: 'both', kerb: 'both' });
    query.mockResolvedValue(job({ doubts: [near] }));
    done = settleLines('x', 'title', { lineUses: {}, letters: { top: 'T', foot: 'F' } });
    await answer(null);
    expect(await done).toBeNull();
  });
});
