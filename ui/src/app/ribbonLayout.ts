/**
 * The ribbon with names (Comfortable, "Large with names") draws a group as its `tools` large and its `small` ones in columns of
 * three. The Draft tab was made one low band of small buttons (decision 2570): its groups hold `small` only, and those narrowed
 * by the window lose their labels, so Comfortable showed a row of bare icons (forum topic 478). A group with `named: n` brings its
 * first n small tools out as large buttons with names when the ribbon shows names; the icon band keeps the low band as it is.
 */

import type { RibbonGroupDef, ToolDef } from '../platform/module';

/** What a group shows as large and as small buttons: with names, the first `named` small tools of a group with no large ones are large. */
export function groupLayout(g: Pick<RibbonGroupDef, 'tools' | 'small' | 'named'>, names: boolean): { tools: ToolDef[]; small: ToolDef[] } {
  const small = g.small ?? [];
  if (!names || !g.named || g.tools.length > 0) return { tools: g.tools, small };
  const n = Math.min(g.named, small.length);
  return { tools: small.slice(0, n), small: small.slice(n) };
}

/** Whether a ribbon mode shows names under its buttons (the "Large with names" mode: Comfortable); the others draw the dense band. */
export const showsNames = (ribbon: 'large' | 'icons' | 'dropdown'): boolean => ribbon === 'large';
