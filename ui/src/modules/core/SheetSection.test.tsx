import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import type { NodeDto } from '../../engine/protocol';
import { LANGUAGES, loadLanguage, translate } from '../../i18n';
import { SheetSection } from './SheetSection';
import { BLANK } from './titleBlocks/titleBlocks';
import { viewportColourItems } from './printColours';
import { pictureStyle } from '../../viewport/DrawingLayer';

/** The title block's own select, not the levels' one under it. */
const titleBlock = (html: string) => /<select[^>]*data-field="sheet-title-block".*?<\/select>/.exec(html)?.[0] ?? '';

const sheet = (props: Record<string, unknown>): NodeDto =>
  ({ id: 's1', type: 'LapinSheet', name: 'Plans', parentId: null, px: 0, py: 0, props, editable: true, module: 'core', storeyId: null }) as NodeDto;

/** A blank sheet (decision 993, forum topic 346): None beside the project's default, kept apart from inheriting it. */
describe('a sheet\'s title block choice', () => {
  it('offers None (blank sheet) beside the project default, and shows it chosen when the sheet keeps it', () => {
    const inherits = titleBlock(renderToStaticMarkup(<SheetSection node={sheet({})} />));
    expect(inherits).toMatch(/<option value=""[^>]*selected/);
    expect(inherits).toContain(`<option value="${BLANK}">None (blank sheet)</option>`);
    const blank = titleBlock(renderToStaticMarkup(<SheetSection node={sheet({ titleBlockId: BLANK })} />));
    expect(blank).toMatch(new RegExp(`<option value="${BLANK}"[^>]*selected`));
    expect(blank).not.toMatch(/<option value=""[^>]*selected/);
  });

  it('is translated in every language', async () => {
    for (const { id } of LANGUAGES.filter((l) => l.id !== 'en')) {
      await loadLanguage(id);
      expect(translate('None (blank sheet)', id), id).toBeTruthy();
      for (const phrase of PRINT_COLOUR_PHRASES) expect(translate(phrase, id), `${id}: ${phrase}`).toBeTruthy();
    }
  }, 120_000);
});

const colourMode = (html: string) => /<select[^>]*data-field="sheet-color-mode".*?<\/select>/.exec(html)?.[0] ?? '';
const PRINT_COLOUR_PHRASES = ['Print colours', 'Colour', 'Greyscale', 'Black lines', 'Make default', 'As each sheet', 'Colours',
  'Print colours: as the sheet', 'Print colours: Colour', 'Print colours: Greyscale', 'Print colours: Black lines'];

/** A sheet's print colours (forum topic 611): the project's default, or a mode of its own. */
describe('a sheet\'s print colours', () => {
  it('keeps the project default until it chooses Colour, Greyscale or Black lines', () => {
    const inherits = colourMode(renderToStaticMarkup(<SheetSection node={sheet({})} />));
    expect(inherits).toMatch(/<option value=""[^>]*selected[^>]*>Project default \(Colour\)<\/option>/);
    expect(inherits).toContain('<option value="greyscale">Greyscale</option>');
    expect(inherits).toContain('<option value="blackLines">Black lines</option>');
    const grey = colourMode(renderToStaticMarkup(<SheetSection node={sheet({ colorMode: 'greyscale' })} />));
    expect(grey).toMatch(/<option value="greyscale"[^>]*selected/);
    // Anything else reads as the default.
    expect(colourMode(renderToStaticMarkup(<SheetSection node={sheet({ colorMode: 'sepia' })} />))).toMatch(/<option value=""[^>]*selected/);
  });

  it('offers a placed view its own, the one it has ticked', () => {
    const items = viewportColourItems('s1', 'vp1', 'blackLines');
    expect(items.map((i) => i.label)).toEqual(['Print colours: as the sheet', 'Print colours: Colour', 'Print colours: Greyscale', 'Print colours: Black lines']);
    expect(items.filter((i) => i.checked).map((i) => i.label)).toEqual(['Print colours: Black lines']);
    expect(viewportColourItems('s1', 'vp1', null)[0].checked).toBe(true);
  });

  it('greys a JPEG as it is drawn, and draws a slice\'s own pixels pixel for pixel', () => {
    expect(pictureStyle({ id: 'img#print:greyscale', data: 'x', grey: true })).toEqual({ filter: 'grayscale(1)' });
    expect(pictureStyle({ id: 'img#print:greyscale', data: 'x' })).toBeUndefined();
    expect(pictureStyle({ id: 'slice', data: 'x' })).toEqual({ imageRendering: 'pixelated' });
    expect(pictureStyle({ id: 'img' })).toBeUndefined();
  });
});
