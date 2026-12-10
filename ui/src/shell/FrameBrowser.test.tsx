import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { FrameBrowser } from './FrameBrowser';

const items = [{ id: 'a', label: 'Brick', group: 'Masonry', swatch: '#b55', note: 'unused' }, { id: 'b', label: 'Oak', group: 'Timber' }];
const base = { id: 'm', label: 'Materials', items, selected: 'b', onSelect: () => undefined, search: '', onSearch: () => undefined, searchLabel: 'Search materials', empty: 'No material matches.' };

describe('FrameBrowser', () => {
  it('is a listbox of options, the chosen one selected and the only stop in the tab order, under a group title each', () => {
    const html = renderToStaticMarkup(<FrameBrowser {...base} />);
    expect(html).toContain('role="listbox"');
    expect(html.match(/role="option"/g)).toHaveLength(2);
    expect(html).toMatch(/aria-selected="true"[^>]*data-item="b"|data-item="b"[^>]*aria-selected="true"/);
    expect(html.match(/tabindex="0"/g)).toHaveLength(1);
    expect(html).toContain('Masonry');
    expect(html).toContain('aria-label="Search materials"');
    expect(html).toContain('unused');
  });
  it('draws the caller’s live preview for the chosen item, and the empty text when the search keeps nothing', () => {
    const html = renderToStaticMarkup(<FrameBrowser {...base} preview={(id) => <b data-for={id} />} />);
    expect(html).toContain('data-for="b"');
    const none = renderToStaticMarkup(<FrameBrowser {...base} search="zzz" preview={(id) => <b data-for={id} />} />);
    expect(none).toContain('No material matches.');
    expect(none).not.toContain('data-for');
  });
  it('shows a tick per item only when the caller takes ticks', () => {
    expect(renderToStaticMarkup(<FrameBrowser {...base} />)).not.toContain('type="checkbox"');
    const ticked = renderToStaticMarkup(<FrameBrowser {...base} ticked={['a']} onTick={() => undefined} tickLabel="Tick" />);
    expect(ticked.match(/type="checkbox"/g)).toHaveLength(2);
    expect(ticked).toContain('checked=""');
  });
});
