/**
 * The top bar and the ribbon: the tabs come from the product's modules. The
 * ribbon is large tools with their names, one band of icons (Compact), or a
 * band that drops over the view from its tab and folds once a tool is
 * picked (Focus) — View → Interface. Tooltips show each tool's keys, read
 * from the shortcuts' registry.
 */

import { tabsForWindow } from './partWindowTabs';
import { thisPartWindow } from '../engine/partDocument';
import { quickToggleTheme, setPrefs, usePrefs } from '../app/prefs';
import { Fragment, useEffect, useLayoutEffect, useRef, useState } from 'react';
import { ChevronDown, FolderOpen, Moon, Pin, PinOff, Printer, Redo2, Save, Search, Settings, Sun, Undo2 } from 'lucide-react';
import { setRibbonOpen, useRibbonOpen } from '../app/ribbonOpen';
import { HelpMenu } from './HelpMenu';
import { TopMenu } from './TopMenus';
import { RichTooltip } from './RichTooltip';
import { BrandName } from './BrandMark';
import { useUi } from '../app/store';
import { ribbonTabs } from '../platform/modules';
import { useScope } from '../platform/scope';
import { useRibbonTick } from '../platform/ribbonTick';
import { redo, undo, useSession } from '../engine/session';
import { fileActions, GUEST_SECTIONS, hostSections, runFileAction, type FileSection } from './fileActions';
import { openProject, projectTitle, recentProjects } from '../engine/files';
import { isGuest } from '../engine/share';
import { Participants } from './Sharing';
import { MenuSub } from './MenuSub';
import { useMenuOpen } from './openMenu';
import { TabStrip, WorkspaceSwitch } from './TabStrip';
import { PartWindowChips } from './PartWindowChips';
import { useInterface, visibleTabIds } from '../app/interface';
import { hiddenCount, useHiddenTools, useToolsDialogTab, visibleGroups } from '../app/hiddenTools';
import { MY_TAB, isMyTab, tabInWorkspace, tabList, useMyTools } from '../app/myTools';
import { placeOf, useRibbonDock } from '../app/ribbonDock';
import { openContextMenu, type MenuItem } from './ContextMenu';
import { MyToolsBand, toolDragProps, toolMenu } from './MyToolsBand';
import { pressTool, shownPulldownTool, usePulldownActive } from './pulldown';
import { SplitArrow } from './SplitArrow';
import { UndoArrow } from './UndoHistoryMenu';
import { bindingText, hint, useBindings } from '../app/commands';
import { recordToolClick } from '../app/microTips';
import { IDLE, nextTips, type TipEvent, type TipState } from './altTap';
import type { FileAction, RibbonGroupDef, RibbonTabDef, ToolDef } from '../platform/module';
import { iconInGroup } from '../platform/discipline';
import { groupLayout } from '../app/ribbonLayout';
import { useMenusInsteadOfRibbon } from '../app/classicMenus';
import { ClassicMenuBar } from './ClassicMenuBar';
import { useNativeMenuActive } from './nativeMenuState';

export { wheelAcross } from './wheelAcross';
import { wheelAcross } from './wheelAcross';
import { MODIFY_TAB_ID, useModifyTab } from './modifyTab';

/** A command's first binding, as a menu shows it. */
function Keys({ id }: { id: string }) {
  useBindings();
  const k = bindingText(id).split(', ')[0];
  return k ? <kbd data-no-i18n>{k}</kbd> : null;
}

/** The undo button's tooltip: what it undoes, and its keys. */
function undoTitle(verb: 'Undo' | 'Redo', label: string | null | undefined, keys: string): string {
  return `${verb}${label ? ` ${label}` : ''}${keys ? ` (${keys})` : ''}`;
}

/**
 * The quick-access group beside the brand: Open, Save, Undo, Redo and Publish, icons only (forum topic 257). Their tooltips
 * carry the keys and, for Undo and Redo, the step; a guest of a shared session has no Open, Save or Publish.
 */
function QuickAccess() {
  const doc = useSession((s) => s.doc);
  useBindings();
  const guest = isGuest();
  const keys = (id: string) => bindingText(id).split(', ')[0];
  const plain = (verb: string, id: string) => { const k = keys(id); return `${verb}${k ? ` (${k})` : ''}`; };
  // An edit mode with its own undo (a sketch, the shell's draft) has no list: the engine's steps are not what its Undo takes.
  const ownUndo = useScope((s) => !!s.scope?.undo);
  return (
    <span className="quick-access" role="group" aria-label="Quick access">
      {!guest && <button type="button" className="qa-btn" onClick={() => void runFileAction('file.open')} title={plain('Open…', 'app.open')} aria-label="Open…"><FolderOpen size={15} strokeWidth={1.8} /></button>}
      {!guest && <button type="button" className="qa-btn" onClick={() => void runFileAction('file.save')} title={plain('Save', 'app.save')} aria-label="Save"><Save size={15} strokeWidth={1.8} /></button>}
      <button type="button" className="qa-btn" disabled={!doc?.canUndo} onClick={() => { if (!useScope.getState().scope?.undo?.()) void undo(); }} title={undoTitle('Undo', doc?.undoLabel, keys('app.undo'))} aria-label="Undo"><Undo2 size={15} strokeWidth={1.8} /></button>
      {!ownUndo && <UndoArrow dir="undo" disabled={!doc?.canUndo} />}
      <button type="button" className="qa-btn" disabled={!doc?.canRedo} onClick={() => { if (!useScope.getState().scope?.redo?.()) void redo(); }} title={undoTitle('Redo', doc?.redoLabel, keys('app.redo'))} aria-label="Redo"><Redo2 size={15} strokeWidth={1.8} /></button>
      {!ownUndo && <UndoArrow dir="redo" disabled={!doc?.canRedo} />}
      {!guest && <button type="button" className="qa-btn" onClick={() => void runFileAction('file.publish')} title="Publish…" aria-label="Publish…"><Printer size={15} strokeWidth={1.8} /></button>}
    </span>
  );
}

/** One File action as a menu item. */
function FileItem({ a, run }: { a: FileAction; run: (f: () => unknown) => () => void }) {
  return <button type="button" role="menuitem" data-menu={a.menu} onClick={run(a.run)}>{a.label}{a.keys && <Keys id={a.keys} />}</button>;
}

/** The recent projects, as the File menu's Open recent lists them. */
function RecentItems({ run }: { run: (f: () => unknown) => () => void }) {
  const paths = recentProjects();
  if (paths.length === 0) return <div className="menu-empty muted small">No recent projects</div>;
  return <>{paths.map((p) => <button type="button" role="menuitem" key={p} title={p} onClick={run(() => openProject(p))}><span data-no-i18n>{projectTitle(p)}</span></button>)}</>;
}

/** One section of the File menu: its heading and its entries, as the product has them (shell/fileActions.ts). */
function FileItems({ section, first, run }: { section: FileSection; first: boolean; run: (f: () => unknown) => () => void }) {
  const actions = fileActions();
  const shown = (ids: string[]) => ids.map((id) => actions.get(id)).filter((a): a is FileAction => Boolean(a) && (a!.shown?.() ?? true));
  const entries = section.ids.map((e) => {
    if (typeof e === 'string') { const a = shown([e])[0]; return a ? { key: e, node: <FileItem a={a} run={run} /> } : null; }
    if (e.recent) return { key: e.sub, node: <MenuSub label={e.sub}><RecentItems run={run} /></MenuSub> };
    const items = shown(e.ids ?? []);
    // A submenu with nothing shown here (Collaborate for a guest, Speckle in the browser) is left out.
    return items.length ? { key: e.sub, node: <MenuSub label={e.sub}>{items.map((a) => <FileItem key={a.id} a={a} run={run} />)}</MenuSub> } : null;
  }).filter((x): x is { key: string; node: JSX.Element } => x !== null);
  if (entries.length === 0) return null;
  return (
    <>
      {!first && <div className="menu-sep" role="separator" />}
      {section.head && <div className="menu-head">{section.head}</div>}
      {entries.map((x) => <Fragment key={x.key}>{x.node}</Fragment>)}
    </>
  );
}

function FileMenu() {
  const { open, set: setOpen, hover } = useMenuOpen('file');
  const run = (f: () => unknown) => () => { setOpen(false); void f(); };
  const sections = isGuest() ? GUEST_SECTIONS : hostSections();
  return (
    <span className="menu-host">
      <button type="button" className={`tab${open ? ' on' : ''}`} onClick={() => setOpen(!open)} onMouseEnter={hover}>File</button>
      {open && (
        <div className="menu" role="menu" onMouseLeave={() => setOpen(false)} onKeyDown={(e) => { if (e.key === 'Escape') setOpen(false); }}>
          {sections.map((sec, i) => <FileItems key={i} section={sec} first={i === 0} run={run} />)}
        </div>
      )}
    </span>
  );
}

/** A ribbon tool dragged onto a quick slot goes in it (decision 259); dragged onto the My tools tab, in My tools (decision 479); right-clicked, its menu offers My tools. */
const dragTool = (tl: ToolDef) => ({ ...toolDragProps(tl.id), onContextMenu: (e: React.MouseEvent) => toolMenu(e, tl) });

/**
 * Whether a large band is too wide for its window, so its small tools show their icons only (a tester's wish, forum topic 257).
 * The width the labels need is remembered while they are hidden: the labels come back once the window holds them again.
 */
function useTight(): [React.RefObject<HTMLDivElement>, boolean] {
  const el = useRef<HTMLDivElement>(null);
  const need = useRef(0);
  const [tight, setTight] = useState(false);
  useLayoutEffect(() => {
    const band = el.current;
    if (!band) return;
    const measure = () => {
      if (!tight) { if (band.scrollWidth > band.clientWidth + 1) { need.current = band.scrollWidth; setTight(true); } }
      else if (band.clientWidth >= need.current) setTight(false);
    };
    measure();
    if (typeof ResizeObserver === 'undefined') return;
    const ro = new ResizeObserver(measure);
    ro.observe(band);
    return () => ro.disconnect();
  }, [tight]);
  return [el, tight];
}

/** The ⚙ at the end of a tab's band (decision 2440): opens the list of the tab's tools, each shown or hidden. It cannot be hidden itself. */
function ToolsGear({ tab, count, onOpen }: { tab: RibbonTabDef; count: number; onOpen?: () => void }) {
  const label = count > 0 ? 'Show or hide this tab’s tools (some are hidden)' : 'Show or hide this tab’s tools';
  return (
    <button type="button" className={`band-gear${count > 0 ? ' has-hidden' : ''}`} data-testid="ribbon-tools-gear" title={label} aria-label={label}
      onClick={() => { useToolsDialogTab.setState({ tab: tab.id }); useUi.setState({ dialog: 'ribbonTools' }); onOpen?.(); }}>
      <Settings size={15} strokeWidth={1.6} aria-hidden />{count > 0 && <span className="band-gear-dot" aria-hidden />}
    </button>
  );
}

/** A tool's icon as its group shows it (a general tool in a discipline's group takes the group's discipline for Icon colours). */
function GroupIcon({ tool, group, ...p }: { tool: ToolDef; group: RibbonGroupDef; size: number; strokeWidth: number }) {
  const I = iconInGroup(tool.icon, group.discipline);
  return <I {...p} />;
}

/** The band of the tab: large tools with their names and keys, or icons only. */
export function Band({ tab: all, icons, onPicked, drop, flyout }: { tab: RibbonTabDef; icons: boolean; onPicked?: () => void; drop?: boolean; flyout?: boolean }) {
  const tool = useUi((s) => s.tool);
  const pulldownLast = usePulldownActive();
  // A tool that works for some selections only (`enabled`) is asked again as the selection or the model changes.
  useUi((s) => s.selected);
  useSession((s) => s.version);
  // Or as a module's own state changes (the shell's Reset to below, after each edit of its draft).
  useRibbonTick((s) => s.tick);
  const off = (tl: ToolDef) => (tl.enabled ? !tl.enabled() : false);
  useBindings();
  const [bandRef, tight] = useTight();
  // A group shown only while something holds (`shown`): drawn again when the preferences change (Developer extras).
  usePrefs();
  // The tools the user hid with the ⚙ (decision 2440) are left out here only: Commands…, the keys and the rails still reach them.
  const hiddenIds = useHiddenTools((h) => h.ids);
  const hidden = new Set(hiddenIds);
  const tab = { ...all, groups: visibleGroups(all.groups.filter((g) => g.shown?.() ?? true), hidden) };
  const gear = <ToolsGear tab={all} count={hiddenCount(all, hidden)} onOpen={onPicked} />;
  const press = (tl: ToolDef, el?: HTMLElement) => {
    pressTool(tl, el);
    if (!tl.items?.length || tl.split) {
      // A shortcut tip after the third click (a Flow extra, Preferences → General; off by default).
      if (usePrefs.getState().microTips) recordToolClick(tl.id, tl.label, bindingText(tl.id).split(', ')[0] || tl.shortcut);
      onPicked?.();
    }
  };
  const [tip, setTip] = useState<{ tool: ToolDef; shortcut?: string; x: number; y: number } | null>(null);
  const tipTimer = useRef(0);
  useEffect(() => () => clearTimeout(tipTimer.current), []);
  const tipProps = (tl: ToolDef, shortcut?: string) => !usePrefs.getState().precisionTools ? {} : ({
    onMouseEnter: (e: React.MouseEvent<HTMLElement>) => {
      clearTimeout(tipTimer.current);
      const r = e.currentTarget.getBoundingClientRect();
      tipTimer.current = window.setTimeout(() => setTip({ tool: tl, shortcut, x: r.left, y: r.bottom + 6 }), 600);
    },
    onMouseLeave: () => { clearTimeout(tipTimer.current); setTip(null); },
    onMouseDown: () => { clearTimeout(tipTimer.current); setTip(null); },
  });
  // A pulldown is lit while one of its tools is on, and marked by its arrow.
  const on = (tl: ToolDef) => tool === tl.id || !!tl.lit?.() || !!tl.items?.some((x) => x.id === tool);
  // A pulldown shows the tool of its list that is on, else the one picked from it last (its click still opens the list).
  const shownOf = (tl: ToolDef): ToolDef => (tl.items?.length ? shownPulldownTool(tl, tool, pulldownLast) : tl);
  const mark = (tl: ToolDef, size: number) => (tl.items?.length && !tl.split ? <ChevronDown className="pulldown-mark" size={size} strokeWidth={2} aria-hidden /> : null);
  // A split button: its main button and its arrow, side by side (icons, small) or one over the other (large).
  const wrap = (tl: ToolDef, kind: 'large' | 'row', btn: React.ReactNode, key = tl.id) => tl.split
    ? <div className={`tool-split ${kind}`} key={key}>{btn}<SplitArrow tool={tl} /></div>
    : btn;
  // Essentials (audit P27): a group keeps its large tools and gathers its small ones, when it has two or more, under one More ▾.
  const essentials = usePrefs((p) => p.ribbonDensity) === 'essentials';
  const folded = (g: { tools: ToolDef[]; small?: ToolDef[] }): boolean => essentials && g.tools.length > 0 && (g.small?.length ?? 0) >= 2;
  const moreMenu = (g: RibbonGroupDef & { small?: ToolDef[] }, e: React.MouseEvent<HTMLButtonElement>) => {
    const btn = e.currentTarget;
    const r = btn.getBoundingClientRect();
    const items: MenuItem[] = (g.small ?? []).map((tl) => {
      const shown = shownOf(tl);
      return { label: shown.label, icon: <GroupIcon tool={shown} group={g} size={14} strokeWidth={1.6} />, checked: on(tl), disabled: off(tl), shortcut: bindingText(tl.id).split(', ')[0] || undefined, onSelect: () => press(tl, btn) };
    });
    openContextMenu(r.left, r.bottom + 2, items);
  };
  const moreButton = (g: RibbonGroupDef & { small?: ToolDef[] }, kind: 'row' | 'icon') => (
    <button type="button" key={`${g.label}-more`} className={`tool ${kind === 'icon' ? 'icon-only' : 'small'} group-more${(g.small ?? []).some(on) ? ' on' : ''}`} data-testid="group-more" data-group-more={g.label}
      title="More tools of this group" aria-label="More tools of this group" onClick={(e) => moreMenu(g, e)}>
      {kind === 'icon' ? null : <span>More</span>}<ChevronDown size={kind === 'icon' ? 14 : 10} strokeWidth={2} aria-hidden />
    </button>
  );
  // The ⚙ sits beside the scrolling band, not over its last button (a flyout or a dropped band has no room for it beside: it stays in the band).
  const beside = !drop && !flyout;
  const shell = (band: React.ReactNode) => beside ? <div className="band-shell">{band}{gear}</div> : band;
  if (icons) return shell(
    <div className={`band icons${drop ? ' drop' : ''}${flyout ? ' flyout' : ''}`} role="toolbar" aria-label={tab.label} data-i18n-ctx={tab.i18nCtx} onWheel={wheelAcross}>
      {tab.groups.map((g, gi) => (
        <div className="group-inline" key={g.label} role="group" aria-label={g.label}>
          {flyout ? <span className="group-flyout-label">{g.label}</span> : gi > 0 && <span className="group-rule" aria-hidden />}
          {[...g.tools, ...(folded(g) ? [] : g.small ?? [])].map((tl) => {
            const shown = shownOf(tl);
            return wrap(tl, 'row', (
              <button type="button" key={tl.id} className={`tool icon-only${on(tl) ? ' on' : ''}`} disabled={off(tl)} onClick={(e) => press(tl, e.currentTarget)} {...dragTool(tl)} title={hint(shown.id, shown.label, g.label)} data-tip-tool={shown.id} aria-label={shown.label} data-pulldown={tl.items?.length ? tl.id : undefined}>
                <GroupIcon tool={shown} group={g} size={18} strokeWidth={1.5} />{mark(tl, 9)}
              </button>
            ));
          })}
        </div>
      ))}
      {!beside && gear}
    </div>
  );
  return shell(
    <div className={`band${tight ? ' tight' : ''}`} ref={bandRef} role="toolbar" aria-label={tab.label} data-i18n-ctx={tab.i18nCtx} onWheel={wheelAcross}>
      {tab.groups.map((group) => {
        // A group of small buttons only brings its first ones out as named buttons here (decision 2780): this band is the one with names.
        const g = { ...group, ...groupLayout(group, true) };
        return (
        <div className="group" key={g.label}>
          <div className="group-tools">
            {g.tools.map((tl) => {
              const keys = bindingText(tl.id);
              const shown = shownOf(tl);
              return wrap(tl, 'large', (
                <button type="button" key={tl.id} className={`tool${on(tl) ? ' on' : ''}`} disabled={off(tl)} onClick={(e) => press(tl, e.currentTarget)} {...dragTool(tl)} {...tipProps(tl, keys ? keys.split(', ')[0] : undefined)} title={hint(shown.id, shown.label)} data-tip-tool={shown.id} data-pulldown={tl.items?.length ? tl.id : undefined}>
                  <GroupIcon tool={shown} group={g} size={22} strokeWidth={1.5} />
                  <span>{shown.label}{mark(tl, 10)}</span>
                  {keys && <kbd className="tool-key" data-no-i18n>{keys.split(', ')[0]}</kbd>}
                </button>
              ));
            })}
            {g.small && g.small.length > 0 && folded(g) && <div className="small-tools">{moreButton(g, 'row')}</div>}
            {g.small && g.small.length > 0 && !folded(g) && (
              <div className="small-tools">
                {g.small.map((tl) => {
                  const shown = shownOf(tl);
                  return wrap(tl, 'row', (
                    <button type="button" key={tl.id} className={`tool small${on(tl) ? ' on' : ''}`} disabled={off(tl)} onClick={(e) => press(tl, e.currentTarget)} {...dragTool(tl)} title={hint(shown.id, shown.label)} data-tip-tool={shown.id} aria-label={shown.label} data-pulldown={tl.items?.length ? tl.id : undefined}>
                      <GroupIcon tool={shown} group={g} size={14} strokeWidth={1.6} /><span>{shown.label}</span>{tl.items?.length && !tl.split ? <ChevronDown size={10} strokeWidth={2} aria-hidden /> : null}
                    </button>
                  ));
                })}
              </div>
            )}
          </div>
          <div className="group-label">{g.label}</div>
        </div>
        );
      })}
      {!beside && gear}
      {tip && <RichTooltip tool={tip.tool} shortcut={tip.shortcut} x={tip.x} y={tip.y} />}
    </div>
  );
}

/**
 * The Modify tab's two habits: it is left when it goes (the selection empties) so the next selection does not land on it
 * unasked, and, when the user chose "Go to Modify when I select", a selection from nothing goes to it.
 */
function useModifyTabFollow(): void {
  const has = useUi((s) => s.selected.length > 0);
  const on = usePrefs((p) => p.modifyTab);
  const go = usePrefs((p) => p.modifyTabGo);
  const scoped = useScope((s) => !!s.scope?.tab);
  useEffect(() => {
    if (!has || !on) { if (useUi.getState().tab === MODIFY_TAB_ID) useUi.setState({ tab: null }); return; }
    if (go && !scoped && useUi.getState().tab !== MODIFY_TAB_ID) useUi.setState({ tab: MODIFY_TAB_ID });
  }, [has, on, go, scoped]);
}

/** A My tools tab as the tab strip knows it; its band is MyToolsBand's. */
const myTabDef = (id: string, label: string, order: number): RibbonTabDef => ({ id, label, groups: [], order });

/** The workspace's tabs in its order (View → Interface…, the start screen), My tools first; the current one gone, the first stands in. */
export function useRibbonTabs(): { tabs: RibbonTabDef[]; own: RibbonTabDef[]; tab: RibbonTabDef | undefined } {
  const workspace = useInterface((s) => s.workspace);
  const workspaces = useInterface((s) => s.workspaces);
  const mineTabs = useMyTools((s) => s.tabs);
  const all = ribbonTabs();
  // A Parts editor window shows the part's tabs only (§4.1), whatever the workspace: the project's are absent there.
  const own = thisPartWindow != null ? tabsForWindow(all, true) : visibleTabIds({ workspace, workspaces }, all).map((id) => all.find((t) => t.id === id)!);
  // My tools (decision 479) stands first in every workspace; the tab the app opens on stays the first of the workspace.
  // The user's other tabs (decision 2780) follow the workspace's, in every workspace they are shown in (forum topic 539: all, until chosen).
  const [first, ...more] = tabList(mineTabs).filter((t) => tabInWorkspace(t, workspace));
  // An edit scope's contextual tab (decision 3676) stands last, only while the scope is on.
  const contextual = useScope((st) => st.scope?.tab);
  const tabId = useUi((s) => s.tab) ?? own[0]?.id;
  // The Modify tab (U2): beside the others while something is selected; its groups are worked out only while it is the current tab.
  const modify = useModifyTab(tabId);
  const tabs = [myTabDef(MY_TAB, first.label, -1), ...own, ...more.map((t, i) => myTabDef(t.id, t.label, 1000 + i)), ...(modify ? [modify] : []), ...(contextual ? [contextual] : [])];
  return { tabs, own, tab: tabs.find((t) => t.id === tabId) ?? own[0] ?? tabs[0] };
}

export function Ribbon() {
  const workspace = useInterface((s) => s.workspace);
  const { tabs, tab } = useRibbonTabs();
  useModifyTabFollow();
  // The ribbon docked at a side of the view (decision 1470): its tabs are the rail's (RibbonRail), the top keeps the brand and the commands.
  const side = useRibbonDock((d) => placeOf(d, workspace)) !== 'top';
  // The Classic menus instead of the ribbon (the Info bar layout's choice, app/classicMenus.ts): no tabs, no bands, the menus in their place.
  const menus = useMenusInsteadOfRibbon();
  // The menus are in the macOS menu bar (decision 3945): no menu strip in the window.
  const native = useNativeMenuActive();
  const theme = useUi((s) => s.theme);
  const mode = useInterface((s) => s.parts.ribbon);
  // Forum topic 523: how the band looks when it opens, and the pin that keeps it open.
  const { opened, pinned: pin } = useRibbonOpen();
  const pinned = mode === 'dropdown' && pin;
  // Focus: the band drops from its tab, over the view, and folds after a tool, on Escape or a click elsewhere (unless it is pinned).
  const [dropped, setDropped] = useState(false);
  const host = useRef<HTMLElement>(null);
  useEffect(() => {
    if (!dropped || pin) return;
    const away = (e: MouseEvent) => { if (!host.current?.contains(e.target as Node)) setDropped(false); };
    const esc = (e: KeyboardEvent) => { if (e.key === 'Escape') setDropped(false); };
    window.addEventListener('mousedown', away);
    window.addEventListener('keydown', esc, true);
    return () => { window.removeEventListener('mousedown', away); window.removeEventListener('keydown', esc, true); };
  }, [dropped, pin]);
  useEffect(() => { if (mode !== 'dropdown') setDropped(false); }, [mode]);
  const pickTab = (id: string) => {
    if (mode === 'dropdown') setDropped(pinned ? true : !(dropped && id === tab?.id));
    useUi.setState({ tab: id });
  };
  // Office's key tips: the large tools' shortcuts show only while Alt is held down alone (their tooltips always have them).
  // 'Toggle with Alt' makes a tap of Alt show and hide them instead (altTap.ts).
  const keyTipsMode = useInterface((i) => i.parts.keyTips);
  const keysAlways = keyTipsMode === 'always';
  const [keytips, setKeytips] = useState(false);
  useEffect(() => {
    let state: TipState = IDLE;
    const feed = (e: TipEvent, ev?: KeyboardEvent) => {
      const r = nextTips(state, e, keyTipsMode);
      state = r.state;
      if (r.prevent) ev?.preventDefault();
      setKeytips(state.shown);
    };
    const editable = (e: KeyboardEvent) => !!(e.target as HTMLElement | null)?.closest?.('input, select, textarea, [contenteditable=true]');
    const key = (type: 'keydown' | 'keyup') => (e: KeyboardEvent) => feed({ type, key: e.key, ctrlKey: e.ctrlKey, metaKey: e.metaKey, shiftKey: e.shiftKey, editable: editable(e) }, e);
    const down = key('keydown');
    const up = key('keyup');
    const off = () => feed({ type: 'blur' });
    const click = () => feed({ type: 'pointer' });
    // Only in the toggle mode is anything prevented (the browser's menu bar on a short Alt tap): elsewhere Alt keeps meaning what views and grips make of it.
    window.addEventListener('keydown', down);
    window.addEventListener('keyup', up);
    window.addEventListener('blur', off);
    window.addEventListener('mousedown', click, true);
    return () => { window.removeEventListener('keydown', down); window.removeEventListener('keyup', up); window.removeEventListener('blur', off); window.removeEventListener('mousedown', click, true); setKeytips(false); };
  }, [keyTipsMode]);
  const paletteKeys = bindingText('app.palette');
  return (
    <header className={`topbar ribbon-${mode}${side ? ' ribbon-side' : ''}${menus ? ' ribbon-menus' : ''}${keytips ? ' keytips' : ''}${keysAlways ? ' keys-always' : ''}`} ref={host}>
      <div className="tabs-row">
        <button type="button" className="brand" onClick={() => !isGuest() && useUi.setState({ screen: 'start' })} title="Start screen" aria-label="Start screen"><BrandName /></button>
        <QuickAccess />
        {native ? (menus ? null : <WorkspaceSwitch />) : menus ? <ClassicMenuBar /> : <>
        {/* The menus File, Edit, Project and Tools stand in the tabs' row, before the tabs (the Help menu stays at its end with Ask Me). */}
        <FileMenu />
        <TopMenu menu="edit" />
        <TopMenu menu="project" />
        <TopMenu menu="tools" />
        <WorkspaceSwitch />
        </>}
        {menus || side ? <span className="tabs-fill" /> : <TabStrip tabs={tabs} current={tab?.id} open={mode === 'dropdown' && (dropped || pinned)} onPick={pickTab} />}
        {!side && !menus && mode === 'dropdown' && (
          <button type="button" className={`icon ribbon-pin${pinned ? ' on' : ''}`} data-testid="ribbon-pin" aria-pressed={pinned}
            title={pinned ? 'Unpin the ribbon: it hides after a tool or a click outside, and opens from its tab' : 'Pin the ribbon: it stays open under the tabs'} aria-label={pinned ? 'Unpin the ribbon: it hides after a tool or a click outside, and opens from its tab' : 'Pin the ribbon: it stays open under the tabs'}
            onClick={() => setRibbonOpen({ pinned: !pin })}>{pinned ? <PinOff size={14} /> : <Pin size={14} />}</button>
        )}
        <PartWindowChips />
        <Participants />
        <button type="button" className="search" onClick={() => useUi.setState({ dialog: 'palette' })}><Search size={14} />Commands… {paletteKeys && <kbd data-no-i18n>{paletteKeys.split(', ')[0]}</kbd>}</button>
        <button type="button" className="icon" title="Theme" aria-label="Theme" onClick={() => { const next = quickToggleTheme(theme, usePrefs.getState().lastLight); setPrefs({ theme: next }); useUi.setState({ theme: next }); }}>{theme !== 'graphite' ? <Moon size={15} /> : <Sun size={15} />}</button>
        <HelpMenu />
      </div>
      {tab && !side && !menus && mode === 'large' && (isMyTab(tab.id) ? <MyToolsBand key={tab.id} tabId={tab.id} icons={false} /> : <Band tab={tab} icons={false} />)}
      {tab && !side && !menus && mode === 'icons' && (isMyTab(tab.id) ? <MyToolsBand key={tab.id} tabId={tab.id} icons /> : <Band tab={tab} icons />)}
      {tab && !side && !menus && pinned && (isMyTab(tab.id) ? <MyToolsBand key={tab.id} tabId={tab.id} icons={opened === 'icons'} /> : <Band tab={tab} icons={opened === 'icons'} />)}
      {tab && !side && !menus && mode === 'dropdown' && !pinned && dropped && (opened === 'icons'
        ? (isMyTab(tab.id) ? <MyToolsBand key={tab.id} tabId={tab.id} icons drop onPicked={() => setDropped(false)} /> : <Band tab={tab} icons drop onPicked={() => setDropped(false)} />)
        : <div className="band-drop-large">{isMyTab(tab.id) ? <MyToolsBand key={tab.id} tabId={tab.id} icons={false} drop onPicked={() => setDropped(false)} /> : <Band tab={tab} icons={false} drop onPicked={() => setDropped(false)} />}</div>)}
    </header>
  );
}
