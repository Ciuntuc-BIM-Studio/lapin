import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { InfoBar, infoSubject, promptOf } from './InfoBar';
import { builtLayoutParts, LayoutStyleChoice, partsAt } from './layoutParts';
import { LAYOUT_STYLE_DEFAULT, readLayoutStyle } from '../app/layoutStyle';
import { mainFields, MAIN_FIELDS } from './mainFields';
import type { FieldDescriptor } from '../engine/protocol';

describe('the Info bar (docs/plan-archicad-interface.md, A2)', () => {
  const look = { folded: false, tool: null, selection: null, command: null, step: null };

  it('is about the tool first, then the command line\'s command, then the selection', () => {
    expect(infoSubject({ tool: 'architecture.wall', command: 'LINE', selection: 'x' })).toEqual({ kind: 'tool', id: 'architecture.wall' });
    expect(infoSubject({ tool: null, command: 'LINE', selection: 'x' })).toEqual({ kind: 'command', name: 'LINE' });
    expect(infoSubject({ tool: null, command: null, selection: 'x' })).toEqual({ kind: 'selection', id: 'x' });
    expect(infoSubject({ tool: null, command: null, selection: null })).toEqual({ kind: 'none' });
  });

  it('repeats the command line\'s prompt, never another one', () => {
    expect(promptOf({ command: 'LINE', step: { prompt: 'Next point or [Undo]' }, hint: 'Wall: click its start' })).toBe('LINE: Next point or [Undo]');
    expect(promptOf({ command: null, step: null, hint: 'Wall: click its start' })).toBe('Wall: click its start');
    expect(promptOf({ command: null, step: null, hint: null })).toBeNull();
  });

  it('is drawn only with the layout on and its part shown: off, nothing changes', () => {
    expect(builtLayoutParts().map((p) => p.id)).toContain('infoBar');
    const ids = (s: unknown, at: 'underRibbon' | 'leftEdge') => partsAt(readLayoutStyle(s), at).map((p) => p.id);
    expect(ids(null, 'underRibbon')).toEqual([]);
    expect(ids({ style: 'infoBar' }, 'underRibbon')).toEqual(['infoBar']);
    expect(ids({ style: 'infoBar' }, 'leftEdge')).toEqual(['toolColumn']);
    expect(ids({ style: 'infoBar', parts: { toolColumn: false } }, 'leftEdge')).toEqual([]);
    expect(ids({ style: 'infoBar', parts: { infoBar: false } }, 'underRibbon')).toEqual([]);
    expect(ids({ style: null, parts: { infoBar: true } }, 'underRibbon')).toEqual([]);
  });

  it('offers the layout in View → Interface…, its parts only while it is on', () => {
    const off = renderToStaticMarkup(<LayoutStyleChoice state={LAYOUT_STYLE_DEFAULT} />);
    expect(off).toContain('data-testid="layout-style-row"');
    expect(off).not.toContain('layout-part-infoBar');
    expect(renderToStaticMarkup(<LayoutStyleChoice state={readLayoutStyle({ style: 'infoBar' })} />)).toContain('layout-part-infoBar');
  });

  it('says what it shows with nothing on, and the command line\'s prompt while a command asks', () => {
    expect(renderToStaticMarkup(<InfoBar look={look} />)).toContain('Pick a tool or select an element');
    const html = renderToStaticMarkup(<InfoBar look={{ ...look, command: 'LINE', step: { prompt: 'Specify first point' } }} />);
    expect(html).toContain('LINE');
    expect(html).toContain('data-testid="info-bar-prompt"');
  });

  it('shows a tool\'s type picker and its own bar, the same ones Tool Properties and the command line show', () => {
    const html = renderToStaticMarkup(<InfoBar look={{ ...look, tool: 'architecture.wall' }} />);
    expect(html).toContain('<b>Wall</b>');
    expect(html).toContain('data-testid="info-bar-type"');
    expect(html).toContain('info-bar-options');
    expect(renderToStaticMarkup(<InfoBar look={{ ...look, tool: 'architecture.wall', folded: true }} />)).not.toContain('info-bar-type');
  });

  it('folds to one line, kept', () => {
    expect(renderToStaticMarkup(<InfoBar look={{ ...look, folded: true }} />)).toContain('info-bar folded');
  });

  it('shows the same main fields as the selection card, more of the same list', () => {
    const f = (key: string, extra: Partial<FieldDescriptor> = {}) => ({ key, label: key, kind: 'length', ...extra }) as FieldDescriptor;
    const fields = [f('a'), f('b', { readOnly: true }), f('c'), f('d', { showIf: [{ kind: ['x'] }] } as never), f('e'), f('g'), f('h')];
    expect(mainFields(fields, { kind: 'y' }).map((x) => x.key)).toEqual(['a', 'c', 'e'].slice(0, MAIN_FIELDS));
    expect(mainFields(fields, { kind: 'x' }, 5).map((x) => x.key)).toEqual(['a', 'c', 'd', 'e', 'g']);
  });
});
