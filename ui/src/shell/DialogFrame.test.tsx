/** The dialog frame's markup: roles, expanded states, the fixed column and the dot (no DOM is available, so the static markup is read). */

import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { ActionBar, DialogFrame, FrameGroup, FrameRow, FrameTabs } from './DialogFrame';
import { Dialog } from './Dialog';
import { InPanel } from './PinButton';

describe('FrameTabs', () => {
  const tabs = [{ id: 'a', label: 'Geometry', content: <p>one</p> }, { id: 'b', label: 'Look', content: <p>two</p> }];
  it('is a tablist whose selected tab is the only one in the tab order, each tab naming its panel', () => {
    const html = renderToStaticMarkup(<FrameTabs id="t" label="Settings" tabs={tabs} active="b" onSelect={() => undefined} />);
    expect(html).toContain('role="tablist"');
    expect(html).toContain('aria-label="Settings"');
    expect(html).toMatch(/data-tab="b"[^>]*aria-selected="true"|aria-selected="true"[^>]*data-tab="b"/);
    expect(html.match(/tabindex="0"/g)).toHaveLength(1);
    expect(html).toContain('aria-controls="t-panel-a"');
    expect(html).toContain('id="t-panel-a"');
  });
  it('keeps every panel in the page, the others hidden, and shows the first tab when the remembered one is gone', () => {
    const html = renderToStaticMarkup(<FrameTabs id="t" label="Settings" tabs={tabs} active="gone" onSelect={() => undefined} />);
    expect(html.match(/role="tabpanel"/g)).toHaveLength(2);
    expect(html.match(/hidden=""/g)).toHaveLength(1);
    expect(html).toMatch(/data-tab="a"[^>]*aria-selected="true"|aria-selected="true"[^>]*data-tab="a"/);
  });
});

describe('FrameGroup', () => {
  it('collapsed says its summary in one line, its toggle not expanded, its content kept hidden in the page', () => {
    const html = renderToStaticMarkup(<FrameGroup id="frame" title="Frame" summary={['70 × 60', 'PVC']} defaultCollapsed><input data-field="x" /></FrameGroup>);
    expect(html).toContain('aria-expanded="false"');
    expect(html).toContain('data-testid="summary-frame"');
    expect(html).toContain('70 × 60');
    expect(html).toContain('PVC');
    expect(html).toContain('data-field="x"');
    expect(html).toMatch(/class="dframe-group-body"[^>]*hidden=""|hidden=""[^>]*class="dframe-group-body"/);
  });
  it('open shows no summary, and a dash when a collapsed group has nothing to say', () => {
    const open = renderToStaticMarkup(<FrameGroup id="frame" title="Frame" summary={['70']}><i /></FrameGroup>);
    expect(open).toContain('aria-expanded="true"');
    expect(open).not.toContain('dframe-summary');
    expect(renderToStaticMarkup(<FrameGroup id="g" title="G" summary={[]} defaultCollapsed><i /></FrameGroup>)).toContain('—');
  });
  it('carries the dot and a reset button only when it differs from its style and can be reset', () => {
    const on = renderToStaticMarkup(<FrameGroup id="g" title="G" differs onReset={() => undefined}><i /></FrameGroup>);
    expect(on).toContain('dframe-dot');
    expect(on).toContain('dframe-reset');
    const noReset = renderToStaticMarkup(<FrameGroup id="g" title="G" differs><i /></FrameGroup>);
    expect(noReset).toContain('dframe-dot');
    expect(noReset).not.toContain('dframe-reset');
    expect(renderToStaticMarkup(<FrameGroup id="g" title="G"><i /></FrameGroup>)).not.toContain('dframe-dot');
  });
});

describe('FrameRow', () => {
  it('names its control by the label and always has the three slots of its fixed column', () => {
    const html = renderToStaticMarkup(<FrameRow label="Glass"><input /></FrameRow>);
    expect(html).toContain('role="group"');
    expect(html).toContain('aria-labelledby=');
    expect(html.match(/dframe-slot/g)).toHaveLength(3);
    expect(html).not.toContain('data-action');
  });
  it('shows Pick and Edit as real buttons with a title, the dot and the reset when it differs', () => {
    const html = renderToStaticMarkup(<FrameRow label="Glass" differs onReset={() => undefined} pick={{ onClick: () => undefined }} edit={{ onClick: () => undefined, title: 'Styles…', action: 'open-styles' }}><input /></FrameRow>);
    expect(html).toContain('data-action="pick"');
    expect(html).toContain('data-action="open-styles"');
    expect(html).toContain('title="Styles…"');
    expect(html).toContain('data-differs="true"');
    expect(html).toContain('dframe-dot');
    expect(html.match(/<button/g)).toHaveLength(3);
    expect(html).not.toContain('dframe-slot');
  });
});

describe('the dot says what the value differs from', () => {
  it('a row and a group take the words of what they are compared with, the frame’s own when none is given', () => {
    const row = renderToStaticMarkup(<FrameRow label="Width" differs onReset={() => undefined} differsLabel="Differs from its type" resetLabel="Back to the type’s value"><input /></FrameRow>);
    expect(row).toContain('aria-label="Differs from its type"');
    expect(row).toContain('title="Back to the type’s value"');
    expect(row).not.toContain('Differs from its style');
    const plain = renderToStaticMarkup(<FrameRow label="Width" differs onReset={() => undefined}><input /></FrameRow>);
    expect(plain).toContain('aria-label="Differs from its style"');
    expect(plain).toContain('title="Back to the style’s value"');
    const group = renderToStaticMarkup(<FrameGroup id="g" title="G" differs differsLabel="Differs from its type"><i /></FrameGroup>);
    expect(group).toContain('aria-label="Differs from its type"');
  });
});

describe('ActionBar', () => {
  it('has a polite status and its buttons in the dialog footer', () => {
    const html = renderToStaticMarkup(<ActionBar status="Saved"><button type="button">Create type</button></ActionBar>);
    expect(html).toContain('dialog-foot');
    expect(html).toContain('role="status"');
    expect(html).toContain('Saved');
    expect(html).toContain('Create type');
  });
});

describe('the frame browser type list', () => {
  it('keeps each row delete icon at its right edge, so a click on the row middle picks the type and never deletes it (beam-type-lintels)', async () => {
    const { readFileSync } = await import('node:fs');
    const css = readFileSync(new URL('./dialogFrame.css', import.meta.url), 'utf8');
    expect(css).toMatch(/\.dframe-browser \.type-list \.tree-item > \.icon \{[^}]*margin-(?:left|inline-start): auto/);
  });
});

describe('a dialog pinned as a panel (audit P23; audit 28.12.2026)', () => {
  it('is a region of the dock, not a modal dialog: the keys stay the model\'s after a click on one of its buttons', () => {
    // The keyboard layer (app/keys.ts, viewport/overlayKeys.ts) leaves every key pressed inside role="dialog" to the dialog: in the
    // dock that took Undo, Delete and the tools' shortcuts away after a click on a tab or a button of the pinned panel.
    const frame = <DialogFrame id="visibility" pin="visibility" title="Visibility / Graphics" onClose={() => undefined} centre={<p>rows</p>} />;
    const modal = renderToStaticMarkup(frame);
    expect(modal).toContain('role="dialog"');
    expect(modal).toContain('aria-modal="true"');
    const pinned = renderToStaticMarkup(<InPanel.Provider value>{frame}</InPanel.Provider>);
    expect(pinned).not.toContain('role="dialog"');
    expect(pinned).not.toContain('aria-modal');
    expect(pinned).toContain('role="region"');
    const old = renderToStaticMarkup(<InPanel.Provider value><Dialog title="Materials" onClose={() => undefined} resizable pin="materials">rows</Dialog></InPanel.Provider>);
    expect(old).not.toContain('role="dialog"');
    expect(old).not.toContain('aria-modal');
  });
});
