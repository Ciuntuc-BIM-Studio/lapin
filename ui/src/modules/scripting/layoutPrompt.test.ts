import { describe, expect, it } from 'vitest';
import {
  checkLayoutParts, formatLayoutRepairPrompt, isLayoutPrompt, LAYOUT_EXAMPLE, LAYOUT_GRAMMAR, layoutAbove, layoutGuideBlock, layoutParts, layoutTaskHint, layoutVerdictLine,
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

  it('gives the model the grammar and a worked example whose answer is a layout cell then a build cell', () => {
    const block = layoutGuideBlock();
    expect(block).toContain('need a ~ b');
    expect(block).toContain('need a over b');
    expect(block).toContain('x@B,C [a, b, c]');
    const parts = splitAnswer(block.slice(block.indexOf('# %% [layout]')));
    expect(parts.map((p) => p.kind)).toEqual(['layout', 'code']);
    expect(parts[0]).toMatchObject({ id: 'house', source: LAYOUT_EXAMPLE });
    expect(parts[1].source).toContain('build(house');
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
