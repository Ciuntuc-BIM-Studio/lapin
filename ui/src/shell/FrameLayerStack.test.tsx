/** The layer-stack editor's markup (no DOM is available, so the static markup is read). */

import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { FrameLayerStack, stackColumnCount } from './FrameLayerStack';
import { PickButton } from './FramePicker';

const rows = [{ material: 'Render', thickness: 0.02, core: false }, { material: 'Brick', thickness: 0.25, core: true }];
const props = { id: 'wall', rows, material: (r: { material: string }) => <i>{r.material}</i>, thickness: (r: { thickness: number }) => <b>{r.thickness}</b>, onCore: () => undefined, onMove: () => undefined, onRemove: () => undefined, onAdd: () => undefined, total: '270' };

describe('FrameLayerStack', () => {
  it('draws one row per layer, the core marked and its radio checked, the total at the foot', () => {
    const html = renderToStaticMarkup(<FrameLayerStack {...props} faces={['R face', 'L face']} />);
    expect(html.match(/data-testid="frame-layer"/g)).toHaveLength(2);
    expect(html.match(/class="dframe-layer core"/g)).toHaveLength(1);
    expect(html.match(/type="radio"[^>]*checked=""|checked=""[^>]*type="radio"/g)).toHaveLength(1);
    expect(html).toContain('data-testid="frame-stack-total"');
    expect(html).toContain('270');
    expect(html).toContain('R face');
    expect(html).toContain('L face');
  });
  it('disables Up on the first layer and Down on the last, and Reverse for one layer', () => {
    const html = renderToStaticMarkup(<FrameLayerStack {...props} onReverse={() => undefined} />);
    const ups = html.match(/data-testid="layer-up"[^>]*>/g) ?? [];
    expect(ups[0]).toContain('disabled');
    expect(ups[1]).not.toContain('disabled');
    const downs = html.match(/data-testid="layer-down"[^>]*>/g) ?? [];
    expect(downs[1]).toContain('disabled');
    expect(renderToStaticMarkup(<FrameLayerStack {...props} rows={[rows[0]]} onReverse={() => undefined} />)).toMatch(/data-testid="reverse-layers"[^>]*disabled=""|disabled=""[^>]*data-testid="reverse-layers"/);
  });
  it('has a chevron per layer only when the dialog gives details, closed at first, and the details kept out until opened', () => {
    expect(renderToStaticMarkup(<FrameLayerStack {...props} />)).not.toContain('data-action="layer-more"');
    const html = renderToStaticMarkup(<FrameLayerStack {...props} details={() => <u>more</u>} />);
    expect(html.match(/data-action="layer-more"/g)).toHaveLength(2);
    expect(html).toContain('aria-expanded="false"');
    expect(html).not.toContain('<u>more</u>');
  });
  it('hands each row\'s tools a reveal that opens the row\'s details (a piece added to a layer shows at once)', () => {
    const seen: unknown[] = [];
    renderToStaticMarkup(<FrameLayerStack {...props} details={() => <u>more</u>} tools={(_r, _i, reveal) => { seen.push(reveal); return null; }} />);
    expect(seen).toHaveLength(2);
    expect(seen.every((f) => typeof f === 'function')).toBe(true);
  });
  it('lights the row the mouse is over in the preview', () => {
    expect(renderToStaticMarkup(<FrameLayerStack {...props} hover={1} />)).toContain('class="dframe-layer lit core"');
  });
});

describe('PickButton', () => {
  it('is a closed Pick button naming its popup, the popover not drawn until it is opened', () => {
    const html = renderToStaticMarkup(<PickButton items={[{ id: 'a', label: 'Brick' }]} label="Materials" onPick={() => undefined} />);
    expect(html).toContain('data-action="pick"');
    expect(html).toContain('aria-haspopup="dialog"');
    expect(html).toContain('aria-expanded="false"');
    expect(html).not.toContain('dframe-picker');
  });
});

describe('FrameLayerStack as a table (forum topic 571)', () => {
  const cellsOf = (row: string) => (row.match(/<td[ >]/g) ?? []).length;
  const rowsOf = (html: string) => html.match(/<tr class="dframe-layer[^"]*"[\s\S]*?<\/tr>/g) ?? [];
  it('gives every control a column of its own, the core\'s row the same cells as the others though a tool does not apply to it', () => {
    const html = renderToStaticMarkup(<FrameLayerStack {...props}
      hatch={() => <s>hatch</s>} priority={() => <input data-testid="layer-priority" />} details={() => <u>more</u>}
      toolColumns={[{ id: 'piece', cell: (r) => (r.core ? null : <button data-testid="layer-part-add" />) }, { id: 'pens', cell: () => <button data-testid="layer-pens-toggle" /> }]} />);
    const rows = rowsOf(html);
    expect(rows).toHaveLength(2);
    const expected = stackColumnCount({ hatch: true, priority: true, toolColumns: 2, details: true });
    expect(expected).toBe(12);
    expect(rows.map(cellsOf)).toEqual([expected, expected]);
    // The core (the second row) has no piece up its height: its cell is there, empty.
    expect(rows[0]).toContain('data-testid="layer-part-add"');
    expect(rows[1]).not.toContain('data-testid="layer-part-add"');
    expect(rows[1]).toContain('data-column="piece"></td>');
    // The header has as many columns as a row.
    expect((html.match(/<th[ >]/g) ?? []).length).toBe(expected);
    expect(html).toContain('>Hatch</th>');
    expect(html).toContain('>Priority</th>');
  });
  it('keeps the columns it was given only: no hatch, priority or tool columns without them', () => {
    const html = renderToStaticMarkup(<FrameLayerStack {...props} />);
    expect(rowsOf(html).map(cellsOf)).toEqual([7, 7]);
    expect(html).not.toContain('>Hatch</th>');
  });
});
