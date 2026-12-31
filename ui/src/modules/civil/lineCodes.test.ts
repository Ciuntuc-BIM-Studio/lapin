import { beforeEach, describe, expect, it, vi } from 'vitest';
import { loadLanguage, translate } from '../../i18n';
import { useAsk } from '../../shell/AskBox';
import { doubtAnswers, doubtFields, doubtText, lettersOf, lettersOk, lineFields, lineUses, readLines, settleLines, vouchable, type JobLines, type LineDoubt } from './lineCodes';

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
    const fields = doubtFields([near, single], vouchable([near, single], [near, single], ['wlal1 T', 'wall9 F']));
    expect(fields.map((f) => f.key)).toEqual(['p:7', 't:wlal1 T']);
    expect(doubtAnswers([near, single], { 'p:7': 'wall1 T', 't:wlal1 T': '0' })).toEqual({ recode: { 7: 'wall1 T' }, trust: [] });
    expect(doubtAnswers([near], { 'p:7': 'wlal1 T', 't:wlal1 T': '1' })).toEqual({ recode: {}, trust: ['wlal1 T'] });
    expect(doubtText(near)).toBe('Line wlal1 T: is its name “wall”?');
  });

  it('says each doubt in the language chosen', async () => {
    await loadLanguage('it');
    const all = (['near', 'single', 'unpaired', 'upside', 'long', 'crosses', 'clash', 'form'] as const).flatMap((kind) => [true, false].map((top) => doubtText({ ...near, kind, top })));
    all.push(doubtText({ ...near, kind: 'clash', other: near.line }));
    for (const text of all) expect(translate(text, 'it'), text).toBeTruthy();
    expect(translate(doubtText({ ...near, kind: 'upside', line: 'wall1 F' }), 'it')).toBe('Il punto 7 della linea wall1 F è più alto della testa in quel tratto.');
  });

  it("reads a project with no letters by the language's, else by T and F", async () => {
    query.mockResolvedValueOnce(job({ known: false, names: [] })).mockResolvedValueOnce(job({ foot: 'P' }));
    expect((await readLines('x', 'it'))!.foot).toBe('P');
    query.mockReset();
    query.mockResolvedValueOnce(job({ known: false })).mockResolvedValueOnce(job({ foot: 'P', names: [] }));
    expect((await readLines('x', 'it'))!.foot).toBe('F');
    // T for the top in both: the reading that knows the feet too is the job's.
    query.mockReset();
    query.mockResolvedValueOnce(job({ known: false })).mockResolvedValueOnce(job({ foot: 'P', names: [{ name: 'wall', lines: 1, points: 3 }] }));
    expect((await readLines('x', 'it'))!.foot).toBe('F');
  });

  it('reads the job again with a code corrected, and is done when nothing new is in doubt', async () => {
    query.mockResolvedValueOnce(job({ doubts: [near, single], held: ['wlal1 T'] })).mockResolvedValueOnce(job({}));
    const done = settleLines('x', 'title', { lineUses: { wall: 'both' }, letters: { top: 'T', foot: 'F' } });
    expect((await answer({ 'p:7': 'wall1 T' })).message).toContain('has one point only: 7.');
    expect((await done)!.recode).toEqual({ 7: 'wall1 T' });
    expect(query.mock.calls[1][1].recode).toEqual({ 7: 'wall1 T' });
  });

  it('lets a wall whose foot is above its top be vouched for whole, and keeps the precision limit in every reading', async () => {
    const upside: LineDoubt = { kind: 'upside', line: 'wall1 F', point: '2', code: 'wall1 F', other: 'wall1 T', top: false };
    query.mockResolvedValue(job({ doubts: [upside], held: ['wall1 F', 'wall1 T'] }));
    const done = settleLines('x', 'title', { lineUses: { wall: 'both' }, letters: { top: 'T', foot: 'F' }, maxSigmaZ: 0.05 });
    await answer({ 't:wall1 F': '1', 't:wall1 T': '1' });
    expect(await done).toMatchObject({ trust: ['wall1 F', 'wall1 T'], maxSigmaZ: 0.05 });
    expect(query.mock.calls.every((c) => c[1].maxSigmaZ === 0.05)).toBe(true);
  });

  it('takes back a line vouched for when a doubt not seen yet names it, and asks it with all of them', async () => {
    const long = (point: string): LineDoubt => ({ kind: 'long', line: 'wall1 F', point, code: 'wall1 F', top: false });
    // Vouched for with the first doubt; a code corrected in the same answer brings a second one.
    query.mockResolvedValueOnce(job({ doubts: [long('3')], held: ['wall1 F'] }))
      .mockResolvedValueOnce(job({ doubts: [long('3'), long('5')], held: [] }))
      .mockResolvedValueOnce(job({ doubts: [long('3'), long('5')], held: ['wall1 F'] }))
      .mockResolvedValueOnce(job({ doubts: [long('3'), long('5')], held: ['wall1 F'] }));
    const done = settleLines('x', 'title', { lineUses: { wall: 'foot' }, letters: { top: 'T', foot: 'F' } });
    await answer({ 't:wall1 F': '1' });
    const again = await answer({});
    expect(again.message).toContain('point 3');
    expect(again.message).toContain('point 5');
    expect((await done)!.trust).toEqual([]);
    expect(query.mock.calls[2][1].trust).toEqual([]);
  });

  it('offers no vouching for a line the surface cannot hold, until its clash is gone', async () => {
    const long: LineDoubt = { kind: 'long', line: 'wall1 F', point: '3', code: 'wall1 F', top: false };
    const clash: LineDoubt = { kind: 'clash', line: 'wall1 F', point: '4', code: 'wall1 F', other: 'wall2 F', top: false };
    query.mockResolvedValueOnce(job({ doubts: [long, clash], held: ['wall1 F', 'wall2 F'] })).mockResolvedValue(job({ doubts: [long], held: ['wall1 F'] }));
    const done = settleLines('x', 'title', { lineUses: { wall: 'foot' }, letters: { top: 'T', foot: 'F' } });
    expect((await answer({ 'p:4': 'wall3 F' })).fields.map((f) => f.key)).toEqual(['p:3', 'p:4']);
    expect((await answer({ 't:wall1 F': '1' })).fields.map((f) => f.key)).toEqual(['p:3', 't:wall1 F']);
    expect((await done)!).toMatchObject({ recode: { 4: 'wall3 F' }, trust: ['wall1 F'] });
  });

  it("lets a foot be vouched for when only its own top clashes with it, and the top once that clash is gone", async () => {
    const upside: LineDoubt = { kind: 'upside', line: 'wall1 F', point: '2', code: 'wall1 F', other: 'wall1 T', top: false };
    const own: LineDoubt = { kind: 'clash', line: 'wall1 T', point: '5', code: 'wall1 T', other: 'wall1 F', top: true };
    expect(vouchable([upside, own], [upside, own], ['wall1 F', 'wall1 T'])).toEqual(['wall1 F']);
    query.mockResolvedValueOnce(job({ doubts: [upside, { ...own, other: 'wall2 F' }], held: ['wall1 F', 'wall1 T'] })).mockResolvedValue(job({ doubts: [upside], held: ['wall1 F', 'wall1 T'] }));
    const done = settleLines('x', 'title', { lineUses: { wall: 'both' }, letters: { top: 'T', foot: 'F' } });
    expect((await answer({ 'p:5': 'wall3 T' })).fields.map((f) => f.key)).toEqual(['p:2', 'p:5', 't:wall1 F']);
    expect((await answer({ 't:wall1 F': '1', 't:wall1 T': '1' })).fields.map((f) => f.key)).toEqual(['p:2', 't:wall1 F', 't:wall1 T']);
    expect((await done)!.trust).toEqual(['wall1 F', 'wall1 T']);
  });

  it('shows the doubts of lines that hang together at once, so that each can be vouched for', async () => {
    const long = (line: string, n: number): LineDoubt[] => Array.from({ length: n }, (_, i) => ({ kind: 'long', line, point: `${line}${i}`, code: line, top: false }));
    const cross = (line: string, other: string): LineDoubt => ({ kind: 'crosses', line, point: `${line}x`, code: line, other, top: false });
    const doubts = [...long('A1 F', 5), ...long('B1 F', 1), ...long('D1 F', 5), ...long('E1 F', 1), cross('B1 F', 'A1 F'), cross('C1 F', 'B1 F'), cross('D1 F', 'C1 F'), cross('E1 F', 'D1 F')];
    query.mockResolvedValue(job({ doubts, held: ['A1 F', 'B1 F', 'C1 F', 'D1 F', 'E1 F'] }));
    const done = settleLines('x', 'title', { lineUses: {}, letters: { top: 'T', foot: 'F' } });
    expect((await answer({})).fields.filter((f) => f.key.startsWith('t:')).length).toBe(5);
    expect(await done).toMatchObject({ trust: [] });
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
