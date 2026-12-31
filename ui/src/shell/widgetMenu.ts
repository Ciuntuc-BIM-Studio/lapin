/**
 * "What is this?" and "Hide this" on the floating widgets (audit P12, forum topic 606: a user could not tell what the strip over
 * the plan was, nor how to get rid of it; the answer was three levels deep in Preferences). A right-click on a widget named in
 * `WIDGETS` offers the guide's page for it and, when a Flow extra switches it, the switch.
 */

import { openContextMenu } from './ContextMenu';
import { openGuidePage } from './support';
import { setPrefs, type FlowExtra } from '../app/prefs';

export interface WidgetInfo { extra?: FlowExtra; page: string }

/** By the `data-overlay` / `data-widget` name. */
export const WIDGETS: Record<string, WidgetInfo> = {
  'sel-mini-bar': { extra: 'selectionToolbar', page: 'interface/#flow-and-its-extras' },
  'idle-hint': { extra: 'keycapHints', page: 'interface/#flow-and-its-extras' },
  'hud-card': { page: 'interface/#three-modes' },
  'mission-card': { page: 'interface/#flow-and-its-extras' },
  'perf-hud': { page: 'interface/#flow-and-its-extras' },
};

export interface WidgetMenuItem { label: string; run: () => void }

/** The menu of a widget: What is this? first, Hide this only where a switch exists. Null for a widget not listed. */
export function widgetMenu(name: string): WidgetMenuItem[] | null {
  const w = WIDGETS[name];
  if (!w) return null;
  const items: WidgetMenuItem[] = [{ label: 'What is this?', run: () => openGuidePage(w.page) }];
  if (w.extra) { const k = w.extra; items.push({ label: 'Hide this', run: () => setPrefs({ [k]: false }) }); }
  return items;
}

/** One listener for the page: a right-click on a listed widget opens its menu. Returns the way to remove it. */
export function installWidgetMenu(): () => void {
  const on = (e: MouseEvent) => {
    const el = (e.target as HTMLElement | null)?.closest?.('[data-overlay],[data-widget]');
    const name = el?.getAttribute('data-overlay') ?? el?.getAttribute('data-widget');
    const items = name ? widgetMenu(name) : null;
    if (!items) return;
    e.preventDefault();
    openContextMenu(e.clientX, e.clientY, items.map((i) => ({ label: i.label, onSelect: i.run })));
  };
  document.addEventListener('contextmenu', on);
  return () => document.removeEventListener('contextmenu', on);
}
