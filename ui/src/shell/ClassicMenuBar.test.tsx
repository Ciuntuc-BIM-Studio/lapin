import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { ClassicMenuBar, ClassicMenusPart } from './ClassicMenuBar';
import { builtLayoutParts, LayoutStyleChoice, partsAt } from './layoutParts';
import { LAYOUT_STYLE_DEFAULT, readLayoutStyle } from '../app/layoutStyle';

// The File menu asks whether this is the desktop app (a Tauri flag on the window); the tests run without a window.
(globalThis as { window?: unknown }).window ??= {};

describe('the Classic menus bar', () => {
  it('is a menu bar of the eight menus, each with its Alt key underlined, and nothing open', () => {
    const html = renderToStaticMarkup(<ClassicMenuBar />);
    expect(html).toContain('role="menubar"');
    for (const id of ['file', 'edit', 'view', 'design', 'document', 'options', 'window', 'help']) expect(html, id).toContain(`data-classic-title="${id}"`);
    expect(html).toContain('aria-keyshortcuts="Alt+F"');
    expect(html).toContain('<u>F</u>');
    expect(html).not.toContain('role="menu"');
  }, 120_000);

  it('is a part of the layout, off unless chosen: no part at the ribbon while the layout is off', () => {
    expect(builtLayoutParts().map((p) => p.id)).toContain('classicMenus');
    const at = (s: unknown) => partsAt(readLayoutStyle(s), 'aboveRibbon').map((p) => p.id);
    expect(at(null)).toEqual([]);
    expect(at({ style: 'infoBar' })).toEqual([]);
    expect(at({ style: 'infoBar', parts: { classicMenus: true } })).toEqual(['classicMenus']);
  });

  it('draws its band over the ribbon, and offers "Menus instead of the ribbon" only while the part is on', () => {
    expect(renderToStaticMarkup(<ClassicMenusPart />)).toContain('classic-bar');
    const off = renderToStaticMarkup(<LayoutStyleChoice state={LAYOUT_STYLE_DEFAULT} />);
    expect(off).not.toContain('layout-menus-instead');
    expect(renderToStaticMarkup(<LayoutStyleChoice state={readLayoutStyle({ style: 'infoBar' })} />)).not.toContain('layout-menus-instead');
    expect(renderToStaticMarkup(<LayoutStyleChoice state={readLayoutStyle({ style: 'infoBar', parts: { classicMenus: true } })} />)).toContain('layout-menus-instead');
  });
});
