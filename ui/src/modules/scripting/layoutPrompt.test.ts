import { describe, expect, it } from 'vitest';
import {
  BRIEF_COMMENT, BRIEF_SYSTEM, briefFailures, briefHints, briefTaskLines, briefVerdictLine, checkLayoutParts, formatBriefRepairPrompt, formatLayoutRepairPrompt,
  fixAnswerCuts, fixCutCounts, injectBrief, isFixPrompt, isLayoutPrompt, LAYOUT_EXAMPLE, LAYOUT_EXAMPLE_2, LAYOUT_GRAMMAR, layoutAbove, layoutGuideBlock, layoutParts, layoutTaskHint,
  layoutVerdictLine, parseBriefLines, reconcileBrief, withBrief,
} from './layoutPrompt';
import { buildContextPack } from './contextPack';
import { generateCellCode } from './ai';
import { applyAnswer, ownedAnswerIds, parseNotebook, splitAnswer } from './notebook';
import type { LayoutReadChecked } from '../architecture/spaceLayout/checks';
import type { OllamaTransport } from '../../assistant/ollama';

/** Prompts that write a space layout (docs/plan-space-layout.md §1.7, decision 3587, stage 4). */

const ANSWER = `# %% [layout] id="house"
x: A=0, B=+4.20
y: 1=0, 2=+4.20
need kitchen ~ living
P: x@B [kitchen, living]

# %%
built = build(house, {"slab": 0.20})`;

const okRead = (checks: { ok: boolean }[] = []): LayoutReadChecked => ({
  ok: true, errors: [], warnings: [], axes: { x: [], y: [] }, storeys: [],
  checks: checks.map((c, i) => ({ need: `n${i}`, kind: 'adjacent', ok: c.ok, why: '', spaces: [], storeys: [], line: i, level: 'need' })),
});

describe('a layout\'s prompt', () => {
  it('is recognised from a brief in English or Romanian, never from columns on a storey', () => {
    expect(isLayoutPrompt('a P+1E house for 4, three bedrooms upstairs, living to the south')).toBe(true);
    expect(isLayoutPrompt('o casă P+1E pentru 4 persoane, trei dormitoare la etaj')).toBe(true);
    expect(isLayoutPrompt('Compartimentează parterul')).toBe(true);
    expect(isLayoutPrompt('Pune 6 stâlpi pe parter')).toBe(false);
    expect(isLayoutPrompt('walls on the first floor, 30 cm')).toBe(false);
    // "Fix the failing checks" is a layout's prompt only with a layout above it.
    expect(isLayoutPrompt('fix the failing checks')).toBe(false);
    expect(isLayoutPrompt('fix the failing checks', 'Space layout (Python name `house`; build it with build(house, rules)):')).toBe(true);
    expect(isLayoutPrompt('repară verificările', 'Space layout (Python name `house`; …')).toBe(true);
  });

  it('gives the model the grammar and two worked examples, each a layout cell with its brief lines then a build cell', () => {
    const block = layoutGuideBlock();
    expect(block).toContain('need a ~ b');
    expect(block).toContain('need a over b');
    expect(block).toContain('x@B,C [a, b, c]');
    expect(block).toContain('brief E: 2 bedroom 13');
    expect(block).toContain('their rooms are theirs, not the task\'s');
    const parts = splitAnswer(block.slice(block.indexOf('# %% [layout]')));
    expect(parts.map((p) => p.kind)).toEqual(['layout', 'code', 'layout', 'code']);
    expect(parts[0]).toMatchObject({ id: 'house', source: LAYOUT_EXAMPLE });
    expect(parts[2]).toMatchObject({ source: LAYOUT_EXAMPLE_2 });
    expect(parts[1].source).toContain('build(house');
    // Each example starts with its brief, so the form "brief lines, then the layout" is what is copied.
    expect(LAYOUT_EXAMPLE.startsWith('brief P:')).toBe(true);
    expect(LAYOUT_EXAMPLE_2.startsWith('brief P:')).toBe(true);
    expect(LAYOUT_GRAMMAR.length).toBeLessThan(3000);
  });

  it('puts the grammar first in the context pack, after the short API, and keeps the failing checks of the layout above', () => {
    const above = 'Space layout (Python name `house`; build it with build(house, rules)):\nP: x@B [a, b]\nChecks: 1 of 2 met.\nFailing checks (fix them …):\n- bath over wc: bath on E is not over wc on P';
    const pack = buildContextPack({ prompt: 'fix the failing checks', catalogue: null, contextAbove: above, layout: true });
    expect(pack.indexOf('Short API')).toBe(0);
    expect(pack.indexOf('Space layout grammar')).toBeGreaterThan(0);
    expect(pack.indexOf('Space layout grammar')).toBeLessThan(pack.indexOf('Verified lapinbim examples'));
    expect(pack).toContain(LAYOUT_EXAMPLE);
    expect(pack).toContain('- bath over wc: bath on E is not over wc on P');
    expect(buildContextPack({ prompt: 'perete de 5 m', catalogue: null })).not.toContain('Space layout grammar');
    // The catalogue's signatures stay out of a layout's pack ("checks" would bring analysis commands).
    const cat = { commands: [{ name: 'analysis.checks', label: 'Checks', module: 'analysis', args: [{ name: 'material', type: 'str' }] }], queries: [] };
    expect(buildContextPack({ prompt: 'fix the failing checks', catalogue: cat })).toContain('lapin.analysis.checks');
    expect(buildContextPack({ prompt: 'fix the failing checks', catalogue: cat, layout: true })).not.toContain('lapin.analysis.checks');
  });

  it('asks to rewrite the layout above whole, by its id, when the prompt is about its checks', () => {
    const above = 'Space layout (Python name `plan_a`; …)\n…\nSpace layout (Python name `house`; build it with build(house, rules)):';
    expect(layoutAbove(above)).toBe('house');
    expect(layoutAbove('no layout')).toBeNull();
    expect(layoutTaskHint('fix the failing checks', above)).toContain('# %% [layout] id="house" cell rewritten');
    expect(layoutTaskHint('a house for 3', above)).toBe('(Answer with a # %% [layout] cell in the grammar above, then the code cell that builds it.)');
  });

  it('reads the answer\'s layout cells with the engine and says how many checks are met', async () => {
    expect(layoutParts(ANSWER)).toEqual([{ index: 0, id: 'house', source: ANSWER.split('\n').slice(1, 5).join('\n') }]);
    const seen: string[] = [];
    const v = await checkLayoutParts(ANSWER, async (t) => { seen.push(t); return okRead([{ ok: true }, { ok: false }]); });
    expect(seen).toEqual([layoutParts(ANSWER)[0].source]);
    expect(v[0].errors).toEqual([]);
    expect(layoutVerdictLine(v)).toBe('Layout written: 1 of 2 checks met.');
    const bad = await checkLayoutParts(ANSWER, async () => ({ ...okRead(), ok: false, errors: [{ line: 4, col: 1, message: 'Not a requirement' }] }));
    expect(layoutVerdictLine(bad)).toBe('Layout written with 1 error(s): see the layout cell.');
    const thrown = await checkLayoutParts(ANSWER, async () => { throw new Error('no engine'); });
    expect(thrown[0].errors[0].message).toBe('no engine');
    const prompt = formatLayoutRepairPrompt(ANSWER, bad);
    expect(prompt).toContain('- layout house, line 4: Not a requirement\n  P: x@B [kitchen, living]');
    expect(prompt).toContain('exactly one position fewer than the parts');
    expect(prompt).toContain(ANSWER);
    expect(layoutVerdictLine([])).toBeNull();
  });

  it('repairs a layout that does not read once, with the engine\'s errors', async () => {
    const asked: string[] = [];
    const transport: OllamaTransport = {
      async json() { return {}; },
      async stream(_b, _p, body, onChunk) {
        const msgs = (body as { messages: { role: string; content: string }[] }).messages;
        // The brief's summary says nothing here: the layout's own repair is what is tried.
        if (msgs[0].content === BRIEF_SYSTEM) { onChunk({ message: { role: 'assistant', content: 'no lines' }, done: true }); return; }
        asked.push(msgs[0].content + '\n' + msgs[msgs.length - 1].content);
        const wrong = ANSWER.replace('need kitchen ~ living', 'need kitchen near living');
        onChunk({ message: { role: 'assistant', content: asked.length === 1 ? wrong : ANSWER }, done: true });
      },
    };
    const res = await generateCellCode({
      prompt: 'a small house: kitchen and living', catalogue: null, model: 'qwen2.5-coder:7b', supportsTools: false, transport, url: 'x',
      onCode: () => undefined,
      checkLayout: async (t) => (t.includes('near') ? { ...okRead(), ok: false, errors: [{ line: 3, col: 1, message: 'Not a requirement: „kitchen near living”.' }] } : okRead([{ ok: true }])),
    });
    expect(asked).toHaveLength(2);
    expect(asked[0]).toContain('answer with a layout cell first');
    expect(asked[0]).toContain('Space layout grammar');
    expect(asked[1]).toContain('line 3: Not a requirement');
    expect(res.layoutRepaired).toBe(true);
    expect(res.code).toBe(ANSWER);
    expect(res.layouts?.[0].errors).toEqual([]);
    expect(res.brief).toBeUndefined();
  });
});

/** A read layout whose brief checks are as given (ok or not, with why). */
const briefRead = (brief: { need: string; ok: boolean; why?: string }[]): LayoutReadChecked => ({
  ok: true, errors: [], warnings: [], axes: { x: [], y: [] }, storeys: [],
  checks: brief.map((c, i) => ({ need: c.need, kind: 'brief', ok: c.ok, why: c.why ?? '', spaces: [], storeys: [], line: i + 1, level: 'brief' as const })),
});

describe('the brief, summarised and checked', () => {
  it('takes the brief lines of a model\'s answer, one per storey, items the engine reads, the roof last', () => {
    const answer = 'Here are the lines:\n```\nbrief P: living 30, kitchen, WC, hall, stair.\nbrief E: 3 bedrooms, bath, (big) closet, stair\nbrief P: garage\n# brief roof: Hip roof\n```';
    expect(parseBriefLines(answer)).toEqual(['brief P: living 30, kitchen, wc, hall, stair', 'brief E: 3 bedrooms, bath, stair', 'brief roof: hipped']);
    expect(parseBriefLines('nothing useful')).toEqual([]);
    // "bedroom 2" with no count is two bedrooms, not a 2 m² one.
    expect(parseBriefLines('brief P: living 25, bedroom 2, wc 3')).toEqual(['brief P: living 25, 2 bedroom, wc 3']);
  });

  it('reads the storeys and bedrooms a brief states, in English and Romanian', () => {
    expect(briefHints('A P+1E house for 3: upstairs two bedrooms that open on the hall')).toEqual({ storeys: 2, bedrooms: 2, stair: false, roof: false, wc: false });
    expect(briefHints('o casă P+2E cu trei dormitoare și un dormitor de oaspeți la parter')).toEqual({ storeys: 3, bedrooms: 4, stair: false, roof: false, wc: false });
    expect(briefHints('A single-storey house for a couple: a living room, 2 bedrooms')).toEqual({ storeys: 1, bedrooms: 2, stair: false, roof: false, wc: false });
    expect(briefHints('o casă parter cu 2 dormitoare')).toEqual({ storeys: 1, bedrooms: 2, stair: false, roof: false, wc: false });
    expect(briefHints('a two-storey house, a master bedroom and two bedrooms')).toEqual({ storeys: 2, bedrooms: 3, stair: false, roof: false, wc: false });
    expect(briefHints('a bathroom over the shower room')).toEqual({ stair: false, roof: false, wc: false });
    expect(briefHints('o casă cu acoperiș în patru ape').roof).toBe(true);
    expect(briefHints('the hall with the stair beside it').stair).toBe(true);
    expect(briefHints('holul cu scara').stair).toBe(true);
  });

  it('corrects the summary by what the text states: bedrooms, a missing storey, the stair and a hall on each storey', () => {
    const r = reconcileBrief(['brief P: living, kitchen, bedroom', 'brief E: bedroom, bath', 'brief roof: hipped'], { storeys: 2, bedrooms: 3, roof: true });
    // A roof the text never names is left out.
    expect(reconcileBrief(['brief P: living', 'brief roof: flat'], { roof: false }).lines).toEqual(['brief P: living']);
    expect(r.lines).toEqual(['brief P: living, kitchen, bedroom, stair, hall', 'brief E: 2 bedroom, bath, stair, hall', 'brief roof: hipped']);
    expect(r.notes).toEqual(['The brief says 3 bedrooms; its summary had 2: corrected on E.']);
    const added = reconcileBrief(['brief P: living, kitchen, 2 bedroom'], { storeys: 2 });
    expect(added.lines).toEqual(['brief P: living, kitchen, 2 bedroom, stair, hall', 'brief E: hall, stair']);
    expect(added.notes[0]).toContain('E added');
    // One storey: no stair is added; a summary that agrees is left as it is.
    expect(reconcileBrief(['brief P: living, 2 bedroom, bath'], { storeys: 1, bedrooms: 2 })).toEqual({ lines: ['brief P: living, 2 bedroom, bath'], notes: [] });
    // One storey and no stair in the text: the summary's stair goes.
    expect(reconcileBrief(['brief P: living, 2 bedroom, stair'], { storeys: 1, stair: false }).lines).toEqual(['brief P: living, 2 bedroom']);
    expect(reconcileBrief(['brief P: living, stair'], { stair: true }).lines).toEqual(['brief P: living, stair']);
    // A wc the text never names goes (a shower room summed up as "shower, wc").
    const wc = reconcileBrief(['brief P: living, shower, wc'], { wc: false });
    expect(wc.lines).toEqual(['brief P: living, shower']);
    expect(wc.notes).toEqual(['The brief names no WC: the wc taken out of its summary for P.']);
    expect(briefHints('a bathroom and a separate toilet').wc).toBe(true);
  });

  it('puts the brief lines at the top of a layout cell, in place of the model\'s, prefixed or plain', () => {
    const brief = ['brief P: kitchen, living'];
    expect(withBrief('brief P: study\nx: A=0\nP: x@B [a, b]', brief)).toBe(`${BRIEF_COMMENT}\nbrief P: kitchen, living\n\nx: A=0\nP: x@B [a, b]`);
    expect(withBrief(withBrief('x: A=0', brief), brief)).toBe(withBrief('x: A=0', brief));
    const answer = injectBrief(ANSWER, brief);
    const parts = splitAnswer(answer);
    expect(parts.map((p) => p.kind)).toEqual(['layout', 'code']);
    expect(parts[0].source.split('\n').slice(0, 2)).toEqual([BRIEF_COMMENT, 'brief P: kitchen, living']);
    expect(parts[1].source).toContain('build(house');
    const prefixed = injectBrief('# %% [layout] id="house"\n# x: A=0\n# P: x@B [a, b]\n', brief);
    expect(prefixed).toContain('# brief P: kitchen, living\n#\n# x: A=0');
    expect(splitAnswer(prefixed)[0].source).toBe(withBrief('x: A=0\nP: x@B [a, b]', brief));
    expect(injectBrief(ANSWER, [])).toBe(ANSWER);
  });

  it('tells the repair round what the brief asked, what the layout has and what to change; counts the brief\'s checks', async () => {
    const v = await checkLayoutParts(ANSWER, async () => briefRead([
      { need: 'brief storeys P, E', ok: true },
      { need: 'brief E: 2 bedroom', ok: false, why: 'the brief asks for 2 bedroom on E; the layout has none there; on P: bed1, bed2' },
      { need: 'brief P: nothing else', ok: false, why: 'not in the brief for P: study (Office)' },
      { need: 'brief stair on every storey', ok: false, why: 'the brief has 2 storeys, so a stair on each; the layout has no stair on E' },
      { need: 'brief P: living 25', ok: false, why: 'the brief asks for about 25 m²; living is 20.61 m² net (−18 %, more than 15 %)' },
    ]));
    expect(briefFailures(v).map((c) => c.need)).toEqual(['brief E: 2 bedroom', 'brief P: nothing else', 'brief stair on every storey', 'brief P: living 25']);
    const p = formatBriefRepairPrompt(ANSWER, v, ['brief P: living, kitchen, hall, stair', 'brief E: 2 bedroom, bath, hall, stair']);
    expect(p).toContain('brief E: 2 bedroom, bath, hall, stair');
    expect(p).toContain('- brief E: 2 bedroom: the brief asks for 2 bedroom on E; the layout has none there; on P: bed1, bed2. Fix: add or move rooms so that E\'s cut tree holds exactly that');
    expect(p).toContain('not in the brief for P: study (Office). Fix: take them out of the programme and of P\'s cut tree');
    expect(p).toContain('the same place in every storey\'s cut tree');
    expect(briefVerdictLine(v)).toBe('Brief checks: 1 of 5 met.');
    expect(p).toContain('more than 15 %). Fix: move a cut');
    expect(briefVerdictLine(await checkLayoutParts(ANSWER, async () => okRead([{ ok: true }])))).toBeNull();
    expect(briefTaskLines(['brief P: a', 'brief E: b', 'brief roof: flat'])).toContain('with the stair in the same place on every storey');
    expect(briefTaskLines(['brief P: a'])).not.toContain('same place on every storey');
    expect(briefTaskLines(['brief P: a'])).toContain('bath (a shower room too) Bath');
  });

  it('summarises the brief first, gives it to the layout, keeps it in the cell and repairs once against it', async () => {
    const asked: { system: string; user: string }[] = [];
    const wrong = ANSWER.replace('P: x@B [kitchen, living]', 'P: x@B [kitchen, study]');
    const transport: OllamaTransport = {
      async json() { return {}; },
      async stream(_b, _p, body, onChunk) {
        const msgs = (body as { messages: { role: string; content: string }[] }).messages;
        asked.push({ system: msgs[0].content, user: msgs[msgs.length - 1].content });
        const reply = msgs[0].content === BRIEF_SYSTEM ? 'brief P: kitchen, living' : asked.length === 2 ? `brief P: study\n${wrong}` : ANSWER;
        onChunk({ message: { role: 'assistant', content: reply }, done: true });
      },
    };
    const res = await generateCellCode({
      prompt: 'a small house: a kitchen and a living room', catalogue: null, model: 'qwen2.5-coder:7b', supportsTools: false, transport, url: 'x',
      onCode: () => undefined,
      checkLayout: async (t) => briefRead([{ need: 'brief P: living', ok: !t.includes('study'), why: 'the brief asks for 1 living on P; the layout has none there' }]),
    });
    expect(asked.map((a) => a.system === BRIEF_SYSTEM)).toEqual([true, false, false]);
    expect(asked[0].user).toContain('a small house: a kitchen and a living room');
    expect(asked[1].user).toContain('Put these lines unchanged at the top of the layout cell:\nbrief P: kitchen, living');
    expect(asked[2].user).toContain('Its layout does not match the brief');
    expect(res.brief).toEqual(['brief P: kitchen, living']);
    expect(res.briefRepaired).toBe(true);
    expect(res.code).toBe(injectBrief(ANSWER, ['brief P: kitchen, living']));
    expect(res.code).not.toContain('brief P: study');

    // A repair that is no better is not kept.
    asked.length = 0;
    const same = await generateCellCode({
      prompt: 'a small house: a kitchen and a living room', catalogue: null, model: 'qwen2.5-coder:7b', supportsTools: false, url: 'x', onCode: () => undefined,
      transport: { ...transport, async stream(_b, _p, body, onChunk) {
        const msgs = (body as { messages: { role: string; content: string }[] }).messages;
        asked.push({ system: msgs[0].content, user: '' });
        onChunk({ message: { role: 'assistant', content: msgs[0].content === BRIEF_SYSTEM ? 'brief P: kitchen, living' : wrong }, done: true });
      } },
      checkLayout: async (t) => briefRead([{ need: 'brief P: living', ok: !t.includes('study') }]),
    });
    expect(asked).toHaveLength(3);
    expect(same.briefRepaired).toBe(false);
    expect(same.code).toBe(injectBrief(wrong, ['brief P: kitchen, living']));
  });

  it('asks for no summary when the prompt fixes the checks of a layout above', () => {
    const above = 'Space layout (Python name `house`; build it with build(house, rules)):';
    expect(isFixPrompt('fix the failing checks', above)).toBe(true);
    expect(isFixPrompt('a P+1E house for 3', above)).toBe(false);
    expect(isFixPrompt('fix the failing checks', '')).toBe(false);
  });
});

describe('an answer\'s layout cell', () => {
  it('takes the id it names when free, so the build cell finds it by name', () => {
    const cells = parseNotebook('# %% [prompt] id="p1"\n# a house\n');
    const r = applyAnswer(cells, 'p1', [], splitAnswer(ANSWER));
    expect(r.cells.map((c) => [c.kind, c.id === 'house'])).toEqual([['prompt', false], ['layout', true], ['code', false]]);
    expect(r.ids[0]).toBe('house');
  });

  it('rewrites a layout cell above with the same id in place: "fix the failing checks"', () => {
    const cells = parseNotebook('# %% [layout] id="house"\n# P: x@B [a, b]\n\n# %% [prompt] id="p1"\n# fix the failing checks\n');
    const r = applyAnswer(cells, 'p1', [], splitAnswer(ANSWER));
    expect(r.cells.map((c) => c.kind)).toEqual(['layout', 'prompt', 'code']);
    expect(r.cells[0].id).toBe('house');
    expect(r.cells[0].source).toContain('need kitchen ~ living');
    expect(r.ids).toEqual([r.cells[2].id]);
    // A code cell called so is never overwritten: the layout comes below with an id of its own.
    const code = parseNotebook('# %% id="house"\nx = 1\n\n# %% [prompt] id="p1"\n# a house\n');
    const r2 = applyAnswer(code, 'p1', [], splitAnswer(ANSWER));
    expect(r2.cells[0].source).toBe('x = 1');
    expect(r2.cells.map((c) => c.kind)).toEqual(['code', 'prompt', 'layout', 'code']);
    expect(r2.cells[2].id).not.toBe('house');
  });

  it('rewrites a layout cell right below the prompt in place and puts the build cell after it; asked again, the same cells', () => {
    const cells = parseNotebook('# %% [prompt] id="p1"\n# a house\n\n# %% [layout] id="house"\n# P: x@B [a, b]\n\n# %% id="later"\nx = 1\n');
    const r = applyAnswer(cells, 'p1', [], splitAnswer(ANSWER));
    expect(r.cells.map((c) => [c.kind, c.id === 'house'])).toEqual([['prompt', false], ['layout', true], ['code', false], ['code', false]]);
    expect(r.cells[1].source).toContain('need kitchen ~ living');
    expect(r.ids).toEqual([r.cells[2].id]);
    const owned = ownedAnswerIds(r.cells, 0);
    expect(owned).toEqual(r.ids);
    const again = applyAnswer(r.cells, 'p1', owned, splitAnswer(ANSWER));
    expect(again.cells.map((c) => c.id)).toEqual(r.cells.map((c) => c.id));
  });
});

describe('a cut\'s positions counted again', () => {
  it('extends positions in metres by their own step and drops extra ones; axis names are left alone', () => {
    expect(fixCutCounts('P: y@2 [ x@B [living, kitchen], x@3.60,4.80 [bed1, hall, y@+1.80 [bath, wc, bed2]] ]'))
      .toEqual({ text: 'P: y@2 [ x@B [living, kitchen], x@3.60,4.80 [bed1, hall, y@+1.80,+3.6 [bath, wc, bed2]] ]', fixed: 1 });
    expect(fixCutCounts('P: x@B [a, y@2.40,5.40 [wc, toilet, bed1, bed2]]').text).toBe('P: x@B [a, y@2.40,5.40,8.4 [wc, toilet, bed1, bed2]]');
    expect(fixCutCounts('P: x@B,C [a, b]').text).toBe('P: x@B [a, b]');
    expect(fixCutCounts('P: x@B [a, b, c]')).toEqual({ text: 'P: x@B [a, b, c]', fixed: 0 });
    expect(fixCutCounts('P: y@2 [a, b]').fixed).toBe(0);
  });

  it('counts only the layout cells of an answer, and the flow keeps the count when it then reads', async () => {
    const bad = ANSWER.replace('P: x@B [kitchen, living]', 'P: x@+2.10 [kitchen, living, wc]');
    const fixed = fixAnswerCuts(bad);
    expect(fixed.fixed).toBe(1);
    expect(fixed.answer).toContain('P: x@+2.10,+4.2 [kitchen, living, wc]');
    expect(fixAnswerCuts('# %%\nx = "y@+1 [a, b, c]"').fixed).toBe(0);
    const asked: string[] = [];
    const res = await generateCellCode({
      prompt: 'fix the failing checks', catalogue: null, model: 'qwen2.5-coder:7b', supportsTools: false, url: 'x', onCode: () => undefined,
      transport: { async json() { return {}; }, async stream(_b, _p, body, onChunk) {
        asked.push((body as { messages: { content: string }[] }).messages[0].content);
        onChunk({ message: { role: 'assistant', content: bad }, done: true });
      } },
      contextAbove: 'Space layout (Python name `house`; build it with build(house, rules)):',
      checkLayout: async (t) => (/x@\+2.10 \[/.test(t) ? { ...okRead(), ok: false, errors: [{ line: 4, col: 1, message: 'x@+2.10 cuts in 2 parts, but 3 are given: write one position less than parts.' }] } : okRead([{ ok: true }])),
    });
    // No repair round: the count was mended without the model.
    expect(asked).toHaveLength(1);
    expect(res.cutsFixed).toBe(1);
    expect(res.code).toContain('x@+2.10,+4.2 [kitchen, living, wc]');
    expect(res.layouts?.[0].errors).toEqual([]);
  });
});
