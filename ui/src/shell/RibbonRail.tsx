/**
 * The ribbon docked at a side (decision 1470) and the floating toolbar (forum topic 354).
 *
 * The rail: one icon per tab of the workspace in a vertical strip at the left or right of the view; its name shows on hover,
 * a click opens the tab's groups as a flyout beside the rail, which folds after a tool, on Escape or a click elsewhere.
 * The floating toolbar: the tools the user put there (right-click a ribbon tool → Add to the floating toolbar, or drag it on),
 * movable by its grip, collapsible, kept per workspace. Neither is there by default.
 */

import { useEffect, useRef, useState, type DragEvent, type PointerEvent as RPointerEvent } from 'react';
import { ChevronDown, ChevronUp, GripHorizontal, Sparkles, Star, X } from 'lucide-react';
import { useInterface } from '../app/interface';
import { isMyTab } from '../app/myTools';
import { useUi } from '../app/store';
import { hint } from '../app/commands';
import { findTool } from '../platform/modules';
import type { RibbonTabDef, ToolDef } from '../platform/module';
import { Band, useRibbonTabs } from './Ribbon';
import { MyToolsBand, carriesTool, toolOfDrag, toolDragProps } from './MyToolsBand';
import { pressTool } from './pulldown';
import { openContextMenu } from './ContextMenu';
import { usePrefs } from '../app/prefs';
import { currentContext, suggest, useLearned } from '../app/toolSuggest';
import {
  EMPTY_BAR, activeItems, activeTab, addToFloatingBar, allBarTools, barOf, changeBar, clampBar, clearFloatingBar, dividerLabel, isDivider, placeOf, removeFromFloatingBar, setFloatingBarClosed, setRibbonPlace, tabName, useRibbonDock,
  withActiveTab, withDivider, withDividerName, withNewTab, withTabName, withoutBarItemAt, withoutTab,
} from '../app/ribbonDock';
import { ask, textField } from './AskBox';
import { t } from '../i18n';

/** A tab's icon on the rail: the first tool's icon of its first group (a tab has none of its own). */
function tabIcon(t: RibbonTabDef): ToolDef['icon'] {
  if (isMyTab(t.id)) return Star;
  if (t.icon) return t.icon;
  return t.groups.flatMap((g) => g.tools)[0]?.icon ?? Star;
}

/** The rail, or nothing while the ribbon is at the top. */
export function RibbonRail() {
  const workspace = useInterface((s) => s.workspace);
  const place = useRibbonDock((d) => placeOf(d, workspace));
  const { tabs, tab } = useRibbonTabs();
  const [open, setOpen] = useState<string | null>(null);
  const [at, setAt] = useState<{ top: number; left: number; right: number } | null>(null);
  const host = useRef<HTMLElement>(null);
  const current = useUi((s) => s.tab);
  useEffect(() => {
    if (!open) return;
    const away = (e: MouseEvent) => { if (!host.current?.contains(e.target as Node) && !(e.target as HTMLElement).closest?.('.menu, .context-menu')) setOpen(null); };
    const esc = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(null); };
    window.addEventListener('mousedown', away);
    window.addEventListener('keydown', esc, true);
    return () => { window.removeEventListener('mousedown', away); window.removeEventListener('keydown', esc, true); };
  }, [open]);
  useEffect(() => { setOpen(null); }, [place, workspace]);
  if (place === 'top') return null;
  const shown = tabs.find((t) => t.id === open);
  const pick = (t: RibbonTabDef, el: HTMLElement) => {
    const r = el.getBoundingClientRect();
    setAt({ top: r.top, left: r.right + 4, right: window.innerWidth - r.left + 4 });
    useUi.setState({ tab: t.id });
    setOpen(open === t.id ? null : t.id);
  };
  const menu = (e: React.MouseEvent) => {
    // A tool's own menu (in the flyout) is its own.
    if ((e.target as HTMLElement).closest('.rail-flyout')) return;
    e.preventDefault();
    openContextMenu(e.clientX, e.clientY, [
      { label: 'Ribbon at the top', onSelect: () => setRibbonPlace(workspace, 'top') },
      { label: place === 'left' ? 'Ribbon on the right' : 'Ribbon on the left', onSelect: () => setRibbonPlace(workspace, place === 'left' ? 'right' : 'left') },
    ]);
  };
  return (
    <nav className={`ribbon-rail rail-${place}`} ref={host} aria-label="Ribbon tabs" data-testid="ribbon-rail" onContextMenu={menu}>
      {tabs.map((t) => {
        const Icon = tabIcon(t);
        return (
          <button type="button" key={t.id} className={`rail-tab${open === t.id ? ' on' : (current ?? tab?.id) === t.id ? ' current' : ''}`} title={t.label} aria-label={t.label} aria-expanded={open === t.id} data-rail-tab={t.id} data-i18n-ctx={t.i18nCtx} onClick={(e) => pick(t, e.currentTarget)}>
            <Icon size={20} strokeWidth={1.5} />
          </button>
        );
      })}
      {shown && at && (
        <div className="rail-flyout" style={{ top: Math.min(at.top, Math.max(0, window.innerHeight - 120)), ...(place === 'left' ? { left: at.left } : { right: at.right }) }}>
          <div className="rail-flyout-title" data-i18n-ctx={shown.i18nCtx}>{shown.label}</div>
          {isMyTab(shown.id) ? <MyToolsBand key={shown.id} tabId={shown.id} icons drop onPicked={() => setOpen(null)} /> : <Band tab={shown} icons flyout onPicked={() => setOpen(null)} />}
        </div>
      )}
    </nav>
  );
}

/** The tools suggested now (decision 1471): learned for what is selected and the last tool, never those given, none while Suggest tools is off. */
export function useSuggested(exclude: readonly string[], n = 4): ToolDef[] {
  const on = usePrefs((p) => p.suggestTools);
  const learned = useLearned();
  useUi((s) => s.selection);
  useUi((s) => s.tool);
  if (!on) return [];
  return suggest(learned, currentContext(), { exclude, n, known: (id) => !!findTool(id) }).map((id) => findTool(id)!);
}

/** A bar of suggested tools opening near the cursor when something is selected, if Suggest near the cursor is on (decision 1472). */
export function SuggestNearCursor() {
  const near = usePrefs((p) => p.suggestTools && p.suggestNearCursor);
  const selection = useUi((s) => s.selection);
  const toolId = useUi((s) => s.tool);
  const pointer = useRef({ x: 400, y: 300 });
  const [at, setAt] = useState<{ x: number; y: number } | null>(null);
  const bar = useRibbonDock((d) => barOf(d, useInterface.getState().workspace));
  const tools = useSuggested(bar ? allBarTools(bar) : [], 5);
  useEffect(() => {
    const move = (e: PointerEvent) => { pointer.current = { x: e.clientX, y: e.clientY }; };
    window.addEventListener('pointermove', move, true);
    return () => window.removeEventListener('pointermove', move, true);
  }, []);
  // Opens where the pointer is when a selection is made; folds after 7 s, on Escape, or when the selection goes or a tool starts.
  useEffect(() => {
    if (!near || !selection || toolId) { setAt(null); return; }
    setAt({ x: Math.min(pointer.current.x + 18, window.innerWidth - 220), y: Math.min(pointer.current.y + 18, window.innerHeight - 60) });
    const timer = window.setTimeout(() => setAt(null), 7000);
    const esc = (e: KeyboardEvent) => { if (e.key === 'Escape') setAt(null); };
    window.addEventListener('keydown', esc);
    return () => { clearTimeout(timer); window.removeEventListener('keydown', esc); };
  }, [near, selection, toolId]);
  if (!near || !at || tools.length === 0) return null;
  return (
    <div className="floating-toolbar suggest-near" role="toolbar" aria-label="Suggested tools" data-testid="suggest-near" style={{ left: at.x, top: at.y }}>
      <div className="fb-tools">
        {tools.map((tl) => (
          <button type="button" key={tl.id} className="tool icon-only" title={hint(tl.id, tl.label)} data-tip-tool={tl.id} aria-label={tl.label} onClick={(e) => { setAt(null); pressTool(tl, e.currentTarget); }}>
            <tl.icon size={18} strokeWidth={1.5} />
          </button>
        ))}
      </div>
    </div>
  );
}

/** The floating toolbar of the workspace, once it holds a tool (or suggests some). */
export function FloatingToolbar() {
  const workspace = useInterface((s) => s.workspace);
  const kept = useRibbonDock((d) => barOf(d, workspace));
  const toolId = useUi((s) => s.tool);
  const [drag, setDrag] = useState<{ dx: number; dy: number } | null>(null);
  const [over, setOver] = useState(false);
  const el = useRef<HTMLDivElement>(null);
  // Suggest tools sits on the selection toolbar now (U3); only the old arrangement keeps it on this bar.
  const classic = usePrefs((p) => p.classicBars);
  const suggestedAll = useSuggested(kept ? allBarTools(kept) : []);
  const suggested = classic ? suggestedAll : [];
  // Closed with its x: gone, tools kept (Interface settings → Floating toolbar shows it again).
  if (kept?.closed) return null;
  // Pinned tools make the bar; with Suggest tools on it is there for the suggestions too.
  if (!kept && suggested.length === 0) return null;
  const bar = kept ?? EMPTY_BAR;
  if (allBarTools(bar).length === 0 && suggested.length === 0) return null;
  const items = activeItems(bar);
  const front = activeTab(bar);
  const down = (e: RPointerEvent<HTMLElement>) => {
    if (e.button !== 0) return;
    const r = el.current!.getBoundingClientRect();
    const d = { dx: e.clientX - r.left, dy: e.clientY - r.top };
    setDrag(d);
    const move = (m: PointerEvent) => {
      const p = clampBar(m.clientX - d.dx, m.clientY - d.dy, { w: window.innerWidth, h: window.innerHeight });
      el.current!.style.left = `${p.x}px`; el.current!.style.top = `${p.y}px`;
    };
    const up = (m: PointerEvent) => {
      window.removeEventListener('pointermove', move); window.removeEventListener('pointerup', up);
      const p = clampBar(m.clientX - d.dx, m.clientY - d.dy, { w: window.innerWidth, h: window.innerHeight });
      changeBar(workspace, (b) => ({ ...b, ...p }));
      setDrag(null);
    };
    window.addEventListener('pointermove', move); window.addEventListener('pointerup', up);
  };
  const drop = (e: DragEvent) => {
    setOver(false);
    const tool = toolOfDrag(e);
    if (!tool) return;
    e.preventDefault();
    addToFloatingBar(workspace, tool);
  };
  // Names asked for in a small box (a divider's, a tab's); null: dropped, nothing changes.
  const named = async (title: string, label: string, initial = '') => {
    const r = await ask(title, [textField('v', label, initial)]);
    return r ? String(r.v).trim() : null;
  };
  const itemMenu = (e: React.MouseEvent, id: string, at: number) => {
    e.preventDefault();
    e.stopPropagation();
    openContextMenu(e.clientX, e.clientY, [
      { label: 'Add a divider after', onSelect: () => changeBar(workspace, (b) => withDivider(b, at + 1)) },
      { label: 'Add a named divider after…', onSelect: () => void named('Name the divider', 'Divider name').then((n) => { if (n !== null) changeBar(workspace, (b) => withDivider(b, at + 1, n)); }) },
      { label: 'Remove from the floating toolbar', onSelect: () => removeFromFloatingBar(workspace, id) },
    ]);
  };
  const dividerMenu = (e: React.MouseEvent, item: string, at: number) => {
    e.preventDefault();
    e.stopPropagation();
    openContextMenu(e.clientX, e.clientY, [
      { label: 'Rename the divider…', onSelect: () => void named('Name the divider', 'Divider name', dividerLabel(item)).then((n) => { if (n !== null) changeBar(workspace, (b) => withDividerName(b, at, n)); }) },
      { label: 'Remove the divider', onSelect: () => changeBar(workspace, (b) => withoutBarItemAt(b, at)) },
    ]);
  };
  // The first tab's own name, or Tools in the interface's language.
  const shownTab = (i: number) => (i === 0 && !bar.mainName ? t('Tools') : tabName(bar, i));
  const newTab = () => void named('New tab', 'Tab name').then((n) => { if (n !== null) changeBar(workspace, (b) => withNewTab(b, n)); });
  const tabMenu = (e: React.MouseEvent, i: number) => {
    e.preventDefault();
    e.stopPropagation();
    openContextMenu(e.clientX, e.clientY, [
      { label: 'Rename the tab…', onSelect: () => void named('Rename the tab', 'Tab name', tabName(bar, i)).then((n) => { if (n) changeBar(workspace, (b) => withTabName(b, i, n)); }) },
      { label: 'Remove the tab', disabled: !bar.tabs?.length, onSelect: () => changeBar(workspace, (b) => withoutTab(b, i)) },
      { label: 'New tab…', onSelect: newTab },
    ]);
  };
  const barMenu = (e: React.MouseEvent) => {
    e.preventDefault();
    openContextMenu(e.clientX, e.clientY, [
      { label: 'Add a divider', onSelect: () => changeBar(workspace, (b) => withDivider(b)) },
      { label: 'Add a named divider…', onSelect: () => void named('Name the divider', 'Divider name').then((n) => { if (n !== null) changeBar(workspace, (b) => withDivider(b, undefined, n)); }) },
      { label: 'New tab…', onSelect: newTab },
      ...(bar.tabs?.length ? [{ label: 'Rename the tab…', onSelect: () => void named('Rename the tab', 'Tab name', tabName(bar, front)).then((n) => { if (n) changeBar(workspace, (b) => withTabName(b, front, n)); }) }, { label: 'Remove the tab', onSelect: () => changeBar(workspace, (b) => withoutTab(b, front)) }] : []),
      { label: 'Remove the floating toolbar', onSelect: () => clearFloatingBar(workspace) },
    ]);
  };
  return (
    <div ref={el} className={`floating-toolbar${bar.collapsed ? ' collapsed' : ''}${over ? ' over' : ''}${drag ? ' moving' : ''}`} role="toolbar" aria-label="Floating toolbar" data-testid="floating-toolbar"
      style={{ left: bar.x, top: bar.y }} onDragOver={(e) => { if (carriesTool(e)) { e.preventDefault(); setOver(true); } }} onDragLeave={() => setOver(false)} onDrop={drop} onContextMenu={barMenu}>
      <div className="fb-head">
        <span className="fb-grip" title="Drag to move" onPointerDown={down}><GripHorizontal size={14} /></span>
        <button type="button" className="fb-btn" title={bar.collapsed ? 'Expand' : 'Collapse'} aria-label={bar.collapsed ? 'Expand' : 'Collapse'} onClick={() => changeBar(workspace, (b) => ({ ...b, collapsed: !b.collapsed }))}>
          {bar.collapsed ? <ChevronDown size={13} /> : <ChevronUp size={13} />}
        </button>
        <button type="button" className="fb-btn" title="Close the floating toolbar (Interface settings shows it again)" aria-label="Close the floating toolbar" onClick={() => setFloatingBarClosed(workspace, true)}><X size={13} /></button>
      </div>
      {!bar.collapsed && (
        <div className="fb-body">
          {bar.tabs?.length ? (
            <div className="fb-tabs" role="tablist" aria-label="Floating toolbar tabs" data-testid="floating-tabs">
              {[0, ...bar.tabs.map((_, i) => i + 1)].map((i) => (
                <button type="button" key={i} role="tab" aria-selected={front === i} className={`fb-tab${front === i ? ' on' : ''}`} title={shownTab(i)} data-no-i18n
                  onClick={() => changeBar(workspace, (b) => withActiveTab(b, i))} onContextMenu={(e) => tabMenu(e, i)}>{shownTab(i)}</button>
              ))}
            </div>
          ) : null}
          <div className="fb-tools">
            {items.map((id, at) => {
              if (isDivider(id)) {
                const label = dividerLabel(id);
                return (
                  <div key={`d${at}`} className={`fb-div${label ? ' named' : ''}`} role="separator" data-testid="floating-divider" onContextMenu={(e) => dividerMenu(e, id, at)}>
                    {label && <span className="fb-div-label" data-no-i18n>{label}</span>}
                  </div>
                );
              }
              const tl = findTool(id);
              return tl ? (
                <button type="button" key={tl.id} className={`tool icon-only${toolId === tl.id ? ' on' : ''}`} title={hint(tl.id, tl.label)} data-tip-tool={tl.id} aria-label={tl.label} {...toolDragProps(tl.id)} onContextMenu={(e) => itemMenu(e, tl.id, at)} onClick={(e) => pressTool(tl, e.currentTarget)}>
                  <tl.icon size={18} strokeWidth={1.5} />
                </button>
              ) : null;
            })}
          </div>
        </div>
      )}
      {!bar.collapsed && suggested.length > 0 && (
        <div className="fb-tools fb-suggested" data-testid="floating-suggested" title="Suggested from what you did before">
          <Sparkles size={12} className="fb-spark" aria-hidden />
          {suggested.map((tl) => (
            <button type="button" key={tl.id} className="tool icon-only" title={hint(tl.id, tl.label)} data-tip-tool={tl.id} aria-label={tl.label} onContextMenu={(e) => { e.preventDefault(); openContextMenu(e.clientX, e.clientY, [{ label: 'Add to the floating toolbar', onSelect: () => addToFloatingBar(workspace, tl.id) }]); }} onClick={(e) => pressTool(tl, e.currentTarget)}>
              <tl.icon size={18} strokeWidth={1.5} />
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
