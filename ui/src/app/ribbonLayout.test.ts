import { describe, expect, it } from 'vitest';
import { groupLayout, showsNames } from './ribbonLayout';
import { PRESETS } from './interface';
import type { ToolDef } from '../platform/module';

const t = (id: string) => ({ id, label: id, icon: (() => null) as never }) as ToolDef;

describe('the ribbon with names and the low band (decision 2780)', () => {
  const g = { tools: [], small: [t('a'), t('b'), t('c'), t('d')], named: 2 };
  it('brings the first small tools out as named buttons when names are shown', () => {
    const l = groupLayout(g, true);
    expect(l.tools.map((x) => x.id)).toEqual(['a', 'b']);
    expect(l.small.map((x) => x.id)).toEqual(['c', 'd']);
  });
  it('keeps the low band when names are not shown, and groups that are not all small', () => {
    expect(groupLayout(g, false).tools).toEqual([]);
    expect(groupLayout(g, false).small).toHaveLength(4);
    const mixed = { tools: [t('x')], small: [t('y')], named: 1 };
    expect(groupLayout(mixed, true)).toEqual({ tools: mixed.tools, small: mixed.small });
    expect(groupLayout({ tools: [], small: [t('a')] }, true).tools).toEqual([]);
    expect(groupLayout({ tools: [], small: [t('a')], named: 5 }, true).tools).toHaveLength(1);
  });
  it('shows names in Comfortable only, icons in Compact', () => {
    expect(showsNames(PRESETS.comfortable.ribbon)).toBe(true);
    expect(showsNames(PRESETS.compact.ribbon)).toBe(false);
    expect(showsNames(PRESETS.focus.ribbon)).toBe(false);
  });
});
