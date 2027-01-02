/**
 * The tab row's middle (decision 367): the workspace switcher, the discipline whose tabs show, chosen in one click; and the
 * tabs on one line, those that do not fit gathered under More ▾ at its end (the current one always kept in sight), so the
 * row keeps its height and no name breaks onto a second line.
 */

import { useLayoutEffect, useRef, useState, type DragEvent } from 'react';
import { ChevronDown } from 'lucide-react';
import { ALWAYS_SHOWN_TABS, chooseWorkspace, useInterface, visibleTabIds, workspaceIds, workspaceName, isBuiltinWorkspace } from '../app/interface';
import { ribbonTabs } from '../platform/modules';
import { useUi } from '../app/store';
import { useRecentTabs } from '../app/recentTabs';
import { openContextMenu, type MenuItem } from './ContextMenu';
import { MY_TAB, changeMyTabs, isMyTab, moveMyTab, tabList, useMyTools } from '../app/myTools';
import { addToMyTools, carriesTool, deleteCustomTab, newCustomTab, openMyToolsDialog, renameCustomTab, toolOfDrag } from './MyToolsBand';
import { NameEdit } from './NameEdit';
import type { RibbonTabDef } from '../platform/module';

/** The workspace as a button, its choices in a menu: each discipline with tabs in this edition, all, the user's own once made; then Customise…. */
export function WorkspaceSwitch() {
  const s = useInterface();
  const all = ribbonTabs();
  const offered = workspaceIds(s).filter((w) => !isBuiltinWorkspace(w) || w === 'all' || visibleTabIds({ ...s, workspace: w }, all).length > 1);
  const open = (e: React.MouseEvent<HTMLButtonElement>) => {
    const r = e.currentTarget.getBoundingClientRect();
    const items: MenuItem[] = offered.map((w) => ({ label: workspaceName(s, w), checked: s.workspace === w, onSelect: () => chooseWorkspace(w) }));
    items.push({ label: 'Workspaces…', onSelect: () => useUi.setState({ dialog: 'workspaces' }) });
    items.push({ label: 'Customise the tabs…', onSelect: () => useUi.setState({ dialog: 'interface' }) });
    openContextMenu(r.left, r.bottom + 2, items);
  };
  return (
    <button type="button" className="workspace-switch" data-testid="workspace-switch" title="Workspace: the tabs a discipline works with" onClick={open}>
      <span>{workspaceName(s, s.workspace)}</span><ChevronDown size={13} />
    </button>
  );
}

/** How many tabs fit in a width: as many as their widths allow, leaving room for More ▾ when some are left out. */
export function fitTabs(widths: number[], available: number, more: number): number {
  const total = widths.reduce((a, b) => a + b, 0);
  if (total <= available) return widths.length;
  let used = more, n = 0;
  while (n < widths.length && used + widths[n] <= available) used += widths[n++];
  return n;
}

/**
 * The tabs shown and those under More ▾: the first that fit, with the current one and those always kept (`keep`: View, where the
 * section box, the windows and Interface… are; filming, decision 1154: at the default width it went under More) put in the last
 * places, in the tabs' order, when they would be left out (`keep` is in the order of what matters: View, then the two tabs used last,
 * app/recentTabs.ts). In a strip too narrow for them all, the last of them go first, down to the current one.
 */
export function splitTabs<T extends { id: string }>(tabs: T[], fit: number, current: string | undefined, keep: readonly string[] = []): { shown: T[]; more: T[] } {
  if (fit >= tabs.length) return { shown: tabs, more: [] };
  const want = (ids: (string | undefined)[]) => new Set(ids.filter((id): id is string => !!id && tabs.some((t) => t.id === id)));
  // In the order of what matters most: the current tab, then those always kept (View), then the two used last (audit P27). A strip too
  // narrow for them all drops the last of these first, down to the current tab alone.
  const order = [...want([current, ...keep])];
  while (order.length > 1 && fit <= order.length) order.pop();
  const pinned = fit <= order.length ? want([current]) : new Set(order);
  // The first `room` tabs and the pinned ones after them fill the `fit` places (at least the current one when none fit).
  let room = fit;
  for (;;) {
    const next = Math.max(0, fit - tabs.filter((t, i) => i >= room && pinned.has(t.id)).length);
    if (next === room) break;
    room = next;
  }
  const shown = tabs.filter((t, i) => i < room || pinned.has(t.id));
  return { shown, more: tabs.filter((t) => !shown.includes(t)) };
}

export function TabStrip({ tabs, current, open, onPick }: { tabs: RibbonTabDef[]; current: string | undefined; open: boolean; onPick: (id: string) => void }) {
  const strip = useRef<HTMLDivElement>(null);
  const measure = useRef<HTMLDivElement>(null);
  const [fit, setFit] = useState(tabs.length);
  const key = tabs.map((t) => t.id).join();
  useLayoutEffect(() => {
    const el = strip.current, m = measure.current;
    if (!el || !m) return;
    const update = () => {
      const widths = [...m.children].map((c) => (c as HTMLElement).offsetWidth);
      const more = (m.lastElementChild as HTMLElement | null)?.offsetWidth ?? 70;
      setFit(fitTabs(widths.slice(0, tabs.length), el.clientWidth - 2, more));
    };
    update();
    const ro = new ResizeObserver(update);
    ro.observe(el);
    return () => ro.disconnect();
  }, [key, tabs.length]);
  // The two tabs used last stay in sight with View (audit P27), not only the first ones that fit.
  const recent = useRecentTabs((r) => r.tabs);
  const { shown, more } = splitTabs(tabs, fit, current, ['modify.selection', ...ALWAYS_SHOWN_TABS, ...recent]);
  // A tool dragged from another tab onto the My tools tab goes in it (decision 479); held there a moment, the tab opens, so the tool can be dropped in its place.
  const [hot, setHot] = useState<string | null>(null);
  // A My tools tab's name typed in place (a double-click, or Rename in its menu).
  const [renaming, setRenaming] = useState<string | null>(null);
  const spring = useRef<number | undefined>(undefined);
  const mineProps = (id: string) => (!isMyTab(id) ? {} : {
    onDragOver: (e: DragEvent) => {
      if (!carriesTool(e)) return;
      e.preventDefault(); e.dataTransfer.dropEffect = 'copy';
      setHot(id);
      if (current !== id && spring.current === undefined) spring.current = window.setTimeout(() => { spring.current = undefined; onPick(id); }, 600);
    },
    onDragLeave: () => { setHot(null); window.clearTimeout(spring.current); spring.current = undefined; },
    onDrop: (e: DragEvent) => {
      e.preventDefault(); setHot(null);
      window.clearTimeout(spring.current); spring.current = undefined;
      const tool = toolOfDrag(e);
      if (tool) addToMyTools(tool, null, id);
    },
    onDoubleClick: () => setRenaming(id),
    onContextMenu: (e: React.MouseEvent) => {
      e.preventDefault();
      const list = tabList(useMyTools.getState().tabs);
      const at = list.findIndex((t) => t.id === id);
      const items: MenuItem[] = [
        { label: 'Rename this tab', onSelect: () => setRenaming(id) },
        { label: 'New custom tab…', onSelect: () => void newCustomTab() },
        { label: 'Customize My tools…', onSelect: () => openMyToolsDialog(id) },
      ];
      if (id !== MY_TAB) {
        items.push(
          { label: 'Move tab left', disabled: at <= 1, onSelect: () => changeMyTabs((tabs) => moveMyTab(tabs, id, -1)) },
          { label: 'Move tab right', disabled: at >= list.length - 1, onSelect: () => changeMyTabs((tabs) => moveMyTab(tabs, id, 1)) },
          { label: 'Delete this tab…', onSelect: () => void deleteCustomTab(id) },
        );
      }
      openContextMenu(e.clientX, e.clientY, items);
    },
  });
  const openMore = (e: React.MouseEvent<HTMLButtonElement>) => {
    const r = e.currentTarget.getBoundingClientRect();
    openContextMenu(r.left, r.bottom + 2, more.map((t) => ({ label: t.label, ctx: t.i18nCtx, onSelect: () => onPick(t.id) })));
  };
  return (
    <div className="tab-strip" ref={strip}>
      {shown.map((t) => renaming === t.id ? (
        <span key={t.id} className="tab on tab-renaming" data-tab={t.id}>
          <NameEdit value={t.label} label="Tab name" onDone={(v) => { setRenaming(null); const name = v?.trim(); if (name && name !== t.label) renameCustomTab(t.id, name); }} />
        </span>
      ) : (
        <button type="button" key={t.id} className={`tab${t.id === current ? ' on' : ''}${open && t.id === current ? ' open' : ''}${hot === t.id ? ' drop-hot' : ''}${t.contextual ? ' contextual' : ''}`} onClick={() => onPick(t.id)} data-i18n-ctx={t.i18nCtx} data-tab={t.id} {...mineProps(t.id)}>{t.label}</button>
      ))}
      {more.length > 0 && (
        <button type="button" className="tab more" data-testid="tabs-more" onClick={openMore} title={more.map((t) => t.label).join(' · ')}>More<ChevronDown size={13} /></button>
      )}
      {/* Every tab laid out out of sight, to know their widths (and More's, last). */}
      <div className="tab-measure" ref={measure} aria-hidden>
        {tabs.map((t) => <span key={t.id} className="tab-ghost" data-ghost={t.id} data-i18n-ctx={t.i18nCtx}>{t.label}</span>)}
        <span className="tab-ghost">More<ChevronDown size={13} /></span>
      </div>
    </div>
  );
}
