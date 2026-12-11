/**
 * The tooltip of a tool's button (forum topic 478): its name and keys, then a short description of what it is for. One place
 * builds it for the ribbon, My tools, the ribbon rail and both tool rails (`data-tip-tool` on the button, shell/ToolTipHost.tsx).
 * A tool with no description (`ToolDef.tooltip`) shows its name and keys only.
 */

import type { ToolDef } from '../platform/module';

/** How long the pointer rests on a button before its tooltip shows. */
export const TIP_DELAY_MS = 600;

export interface TipContent { name: string; keys?: string; description?: string; extra?: string }

/** What the tooltip of a tool says: the name, its first key (when it has one), its description (when it has one), a note (a quick slot's type). */
export function tipContent(tool: Pick<ToolDef, 'label' | 'tooltip'>, keys?: string, extra?: string): TipContent {
  const first = keys?.split(', ')[0]?.trim();
  const description = tool.tooltip?.trim();
  return { name: tool.label, ...(first ? { keys: first } : {}), ...(description ? { description } : {}), ...(extra ? { extra } : {}) };
}

/** Where the tooltip stands: under the button, kept inside the window (a button near the bottom puts it above). */
export function tipPosition(rect: { left: number; right: number; top: number; bottom: number }, size: { w: number; h: number }, win: { w: number; h: number }): { left: number; top: number } {
  const left = Math.max(4, Math.min(rect.left, win.w - size.w - 4));
  const below = rect.bottom + 6;
  const top = below + size.h > win.h - 4 ? Math.max(4, rect.top - size.h - 6) : below;
  return { left, top };
}
