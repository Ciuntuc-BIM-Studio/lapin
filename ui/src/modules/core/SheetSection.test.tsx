import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import type { NodeDto } from '../../engine/protocol';
import { LANGUAGES, loadLanguage, translate } from '../../i18n';
import { SheetSection } from './SheetSection';
import { BLANK } from './titleBlocks/titleBlocks';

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
    }
  }, 120_000);
});
