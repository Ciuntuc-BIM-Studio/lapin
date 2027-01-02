/** The bars that fit their row (audit P5, P11): every item is drawn before anything is measured; the Parts editor's bar stands at the foot. */
import { describe, expect, it } from 'vitest';
import { readFileSync } from 'node:fs';
import { renderToStaticMarkup } from 'react-dom/server';
import { OverflowRow, Rank } from './OverflowRow';

describe('OverflowRow', () => {
  it('draws every child (Rank and fragments are transparent) and no More menu before it is measured', () => {
    const html = renderToStaticMarkup(
      <OverflowRow className="view-toolbar">
        <Rank n={1}><button id="a" /></Rank>
        {false}
        <><button id="b" /><button id="c" /></>
        <Rank n={9}><select id="d" /></Rank>
      </OverflowRow>,
    );
    for (const id of ['a', 'b', 'c', 'd']) expect(html).toContain(`id="${id}"`);
    expect(html).not.toContain('overflow-more');
    expect(html).toContain('class="view-toolbar overflow-row"');
  });
});

describe('the Parts editor sketch bar', () => {
  const src = readFileSync(new URL('../modules/studio/SketchBar.tsx', import.meta.url), 'utf8');
  const css = readFileSync(new URL('../theme.css', import.meta.url), 'utf8');
  it('is docked at the foot of the view, never in the top stack', () => {
    expect(src).toMatch(/<Docked at=\{foot \? 'bc' : 'tc'\}/);
    expect(src).toContain("const foot = board.kind === 'part'");
  });
  it('is one row, whose width is its slot\'s, with no full-width strip rule for it', () => {
    expect(css).toMatch(/\.sketch-bar\.overflow-row \{ flex-wrap: nowrap/);
    expect(css).toMatch(/\.odock-slot > \.sketch-bar\.foot[^{]*\{ max-width: 100%/);
    expect(css).not.toContain('.sketch-bar.in3d[data-sketch-bar=part]');
  });
});
