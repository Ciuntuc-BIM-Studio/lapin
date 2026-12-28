/**
 * The dialog frame (T2 of docs/plan-ui-consolidation.md, after the proposal of Leo9idas, forum topic 439): one shape for the
 * dialogs that configure a thing, built from three zones.
 *  - LEFT: a narrow icon rail that switches what the browser beside it shows, and the browser (things to choose from). The
 *    browser hides and the rail stays; the choice is remembered per dialog.
 *  - CENTRE: tabs, the aspects of the thing; in each tab the options in collapsible groups, a collapsed group saying in one
 *    line what is inside. A row is a label, the control and a fixed column for Pick and Edit; a value that differs from its
 *    style has a dot and a reset button.
 *  - RIGHT: the preview (the engine's, never one drawn here), in tabs of its own; picking a part in it brings its group up.
 * Below, the action bar. The dialog is resizable (its corner) and rolls up to its title bar. The markup keeps the dialog's
 * class names (`dialog-backdrop`, `dialog`, `dialog-head`, `dialog-foot`), so the focus and Escape rules of Dialog.tsx apply.
 */

import { createContext, useContext, useId, useState, type KeyboardEvent, type ReactNode } from 'react';
import { ChevronDown, ChevronRight, ChevronsLeft, ChevronsRight, ChevronsUp, ChevronsDown, Pencil, RotateCcw, Search, X } from 'lucide-react';
import { EMPTY_FRAME, isCollapsed, shownTab, tabKeyTarget, toggleGroup, useFrameState, withHidden, withTab, type FrameState } from './dialogFrameState';
import { InPanel, PinButton } from './PinButton';
import './dialogFrame.css';
import { backdropClose, DialogFooter, dialogRole } from './Dialog';

interface FrameCtx { state: FrameState; update: (f: (s: FrameState) => FrameState) => void }
const Ctx = createContext<FrameCtx | null>(null);

/** The frame's state for the groups and tabs inside it (the dialog's own, remembered). */
export const useFrame = (): FrameCtx | null => useContext(Ctx);

export interface RailItem { id: string; label: string; icon: ReactNode }
export interface FrameTab { id: string; label: string; content: ReactNode }

/** A list of buttons moved by arrows: the tabs and the rail's items. */
function roving(ids: readonly string[], current: string | null, orientation: 'horizontal' | 'vertical', pick: (id: string) => void) {
  return (e: KeyboardEvent<HTMLElement>) => {
    const keys = orientation === 'horizontal' ? ['ArrowLeft', 'ArrowRight', 'Home', 'End'] : ['ArrowUp', 'ArrowDown', 'Home', 'End'];
    if (!keys.includes(e.key)) return;
    const next = tabKeyTarget(ids, current, e.key);
    if (!next) return;
    e.preventDefault();
    pick(next);
    // The new tab takes the focus once it is drawn selected.
    const list = e.currentTarget.closest('[data-roving]');
    requestAnimationFrame(() => list?.querySelector<HTMLElement>(`[data-id="${CSS.escape(next)}"]`)?.focus());
  };
}

/** The tabs of the centre (or of the preview): a tablist, and every panel kept in the page, the one not shown hidden. */
export function FrameTabs({ id, tabs, active, onSelect, label }: { id: string; tabs: readonly FrameTab[]; active: string | null; onSelect: (tab: string) => void; label: string }) {
  const ids = tabs.map((t) => t.id);
  const shown = shownTab(ids, active);
  return (
    <div className="dframe-tabs">
      <div role="tablist" aria-label={label} className="dframe-tablist" data-roving onKeyDown={roving(ids, shown, 'horizontal', onSelect)}>
        {tabs.map((t) => (
          <button key={t.id} type="button" role="tab" id={`${id}-tab-${t.id}`} data-id={t.id} data-tab={t.id} aria-selected={t.id === shown} aria-controls={`${id}-panel-${t.id}`}
            tabIndex={t.id === shown ? 0 : -1} className={`dframe-tab${t.id === shown ? ' on' : ''}`} onClick={() => onSelect(t.id)}>{t.label}</button>
        ))}
      </div>
      {tabs.map((t) => (
        <div key={t.id} role="tabpanel" id={`${id}-panel-${t.id}`} aria-labelledby={`${id}-tab-${t.id}`} hidden={t.id !== shown} className="dframe-panel" tabIndex={-1}>{t.content}</div>
      ))}
    </div>
  );
}

/**
 * A group of options: its title, and when collapsed one line saying what is inside. `differs` puts the dot on the title (a
 * value of the group differs from its style) and `onReset` the button that brings the style's values back. Its content stays
 * in the page, hidden, when collapsed.
 */
export function FrameGroup({ id, title, summary, differs, onReset, resetLabel, differsLabel, defaultCollapsed = false, children }: {
  id: string; title: ReactNode; summary?: readonly string[]; differs?: boolean; onReset?: () => void; resetLabel?: string; /** What the dot says (default: from its style); a type's own instances say "from its type". */ differsLabel?: string; defaultCollapsed?: boolean; children: ReactNode;
}) {
  const frame = useFrame();
  const [local, setLocal] = useState(defaultCollapsed);
  const collapsed = frame ? isCollapsed(frame.state, id, defaultCollapsed) : local;
  const toggle = () => (frame ? frame.update((s) => toggleGroup(s, id, defaultCollapsed)) : setLocal(!local));
  const body = `${useId()}-body`;
  return (
    <section className="dframe-group" data-group={id} data-collapsed={collapsed ? 'true' : 'false'}>
      <header className="dframe-group-head">
        <button type="button" className="dframe-group-toggle" aria-expanded={!collapsed} aria-controls={body} onClick={toggle}>
          {collapsed ? <ChevronRight size={12} aria-hidden /> : <ChevronDown size={12} aria-hidden />}
          <span className="dframe-group-title">{title}</span>
          {differs && <span className="dframe-dot" role="img" aria-label={differsLabel ?? DIFFERS} title={differsLabel ?? DIFFERS} />}
          {collapsed && summary !== undefined && (
            <span className="dframe-summary" data-testid={`summary-${id}`}>
              {summary.length === 0 ? '—' : summary.map((part, i) => <span key={i}>{i > 0 && ' · '}<span>{part}</span></span>)}
            </span>
          )}
        </button>
        {differs && onReset && <button type="button" className="icon mini dframe-reset" title={resetLabel ?? RESET} aria-label={resetLabel ?? RESET} onClick={onReset}><RotateCcw size={11} /></button>}
      </header>
      <div id={body} className="dframe-group-body" hidden={collapsed}>{children}</div>
    </section>
  );
}

const DIFFERS = 'Differs from its style';
const RESET = 'Back to the style’s value';

/** A button of the fixed column: Pick opens the chooser for the part, Edit opens the part's own dialog. */
export interface RowAction { onClick: () => void; title?: string; disabled?: boolean; /** The button's `data-action`, where a guide scene or a test already finds it by one. */ action?: string }

/**
 * One option: its label, its control, and a fixed column of two buttons (Pick, Edit) that is there on every row so the
 * controls line up; a value that differs from its style carries the dot and the reset button.
 */
export function FrameRow({ label, children, pick, pickNode, edit, editNode, differs, onReset, differsLabel, resetLabel, title, testId }: {
  label: ReactNode; children: ReactNode; pick?: RowAction; /** A Pick of its own (a `PickButton` and its popover) in place of `pick`. */ pickNode?: ReactNode; edit?: RowAction; /** An Edit of its own (a swatch that opens its editor) in place of `edit`. */ editNode?: ReactNode; differs?: boolean; onReset?: () => void; /** What the dot says (default: “Differs from its style”): a property of an element says “Differs from its type”. */ differsLabel?: string; /** What the reset button says (default: “Back to the style’s value”). */ resetLabel?: string; title?: string; testId?: string;
}) {
  const id = useId();
  const dotText = differsLabel ?? DIFFERS;
  const resetText = resetLabel ?? RESET;
  return (
    <div className="dframe-row" role="group" aria-labelledby={id} data-testid={testId} data-differs={differs ? 'true' : undefined} title={title}>
      <span className="dframe-label" id={id}>
        {differs && <span className="dframe-dot" role="img" aria-label={dotText} title={dotText} />}
        <span className="dframe-label-text">{label}</span>
      </span>
      <span className="dframe-control">{children}</span>
      <span className="dframe-actions">
        {differs && onReset ? <button type="button" className="icon mini dframe-reset" title={resetText} aria-label={resetText} onClick={onReset}><RotateCcw size={11} /></button> : <span className="dframe-slot" />}
        {pickNode ?? (pick ? <button type="button" className="icon mini" data-action={pick.action ?? 'pick'} title={pick.title ?? 'Pick…'} aria-label={pick.title ?? 'Pick…'} disabled={pick.disabled} onClick={pick.onClick}><Search size={11} /></button> : <span className="dframe-slot" />)}
        {editNode ?? (edit ? <button type="button" className="icon mini" data-action={edit.action ?? 'edit'} title={edit.title ?? 'Edit…'} aria-label={edit.title ?? 'Edit…'} disabled={edit.disabled} onClick={edit.onClick}><Pencil size={11} /></button> : <span className="dframe-slot" />)}
      </span>
    </div>
  );
}

/** The footer's action bar: a status at the left, the buttons at the right. */
export function ActionBar({ status, children }: { status?: ReactNode; children: ReactNode }) {
  return (
    <DialogFooter className="dframe-actionbar">
      <span className="dframe-status muted small" role="status" aria-live="polite">{status}</span>
      <span className="grow" />
      {children}
    </DialogFooter>
  );
}

/** The preview's views as tabs (the content of each is the engine's drawing, built by the caller). */
export function PreviewPane({ id, views, active, onSelect, label, children }: { id: string; views: readonly FrameTab[]; active: string | null; onSelect: (view: string) => void; label: string; children?: ReactNode }) {
  return (
    <div className="dframe-preview">
      <FrameTabs id={`${id}-view`} tabs={views} active={active} onSelect={onSelect} label={label} />
      {children}
    </div>
  );
}

/**
 * The dialog: header (title, roll up, close), the three zones, the footer. `rail` and `browser` are the left zone (omitted: no
 * left zone); `centre` and `preview` the others; `footer` is an `ActionBar`. `id` names the dialog for what it remembers.
 */
export function DialogFrame({ id, pin, title, onClose, rail, browser, centre, preview, footer, className, labels, dataDialog, testId, backdropCloses, rawTitle, titleNode }: {
  id: string; title: string; onClose: () => void;
  /** The dialog's id in `useUi.dialog` when it may be pinned as a panel of the Properties dock (audit P23). */ pin?: string;
  /** The title as markup, where part of it is translated and part is a name (`Visibility / Graphics · {view}`); `title` stays its plain text for the label. */ titleNode?: ReactNode;
  /** A click on the backdrop closes the dialog, as the old dialogs did that had it. */ backdropCloses?: boolean;
  /** The title is a name of the user's own (a schedule's): never translated. */ rawTitle?: boolean;
  /** The `data-testid` the old dialog had, when scenes or tests find it by one (else `dframe-<id>`). */ testId?: string;
  /** The `data-dialog` the old dialog had, when it had one (scenes, tests and tools find the dialog by it); else the id. */ dataDialog?: string;
  rail?: readonly RailItem[]; browser?: (railId: string) => ReactNode;
  centre: ReactNode; preview?: ReactNode; footer?: ReactNode; className?: string;
  /** The words the frame itself needs, translated by the caller's language (English here). */
  labels?: Partial<FrameLabels>;
}) {
  const [state, update] = useFrameState(id);
  const [rolled, setRolled] = useState(false);
  const inPanel = useContext(InPanel);
  const words = { ...WORDS, ...labels };
  const railIds = (rail ?? []).map((r) => r.id);
  const railOn = shownTab(railIds, state.rail);
  const hidden = state.hidden;
  return (
    <div className="dialog-backdrop" onMouseDown={backdropCloses ? backdropClose(onClose) : undefined} {...dialogRole(inPanel)} aria-label={title} tabIndex={-1} data-dialog={dataDialog ?? id}>
      <div className={`dialog dframe resizable${rolled ? ' rolled' : ''}${hidden ? ' browser-hidden' : ''}${preview ? '' : ' no-preview'}${className ? ` ${className}` : ''}`} data-testid={testId ?? `dframe-${id}`}>
        <header className="dialog-head">
          <span className="panel-title" data-no-i18n={rawTitle ? true : undefined}>{titleNode ?? title}</span>
          <button type="button" className="icon" title={rolled ? words.unroll : words.roll} aria-label={rolled ? words.unroll : words.roll} aria-expanded={!rolled} data-action="dframe-roll" onClick={() => setRolled(!rolled)}>
            {rolled ? <ChevronsDown size={14} /> : <ChevronsUp size={14} />}</button>
          {pin && <PinButton id={pin} />}
          <button type="button" className="icon" onClick={onClose} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        {!rolled && (
          <Ctx.Provider value={{ state, update }}>
            <div className="dialog-body dframe-body">
              {rail && rail.length > 0 && (
                <aside className="dframe-left" aria-label={words.left}>
                  <div className="dframe-rail" role="toolbar" aria-orientation="vertical" aria-label={words.left} data-roving onKeyDown={roving(railIds, railOn, 'vertical', (r) => update((s) => ({ ...s, rail: r, hidden: false })))}>
                    {rail.map((r) => (
                      <button key={r.id} type="button" data-id={r.id} data-rail={r.id} className={`icon dframe-rail-btn${r.id === railOn && !hidden ? ' on' : ''}`} aria-pressed={r.id === railOn && !hidden}
                        tabIndex={r.id === railOn ? 0 : -1} title={r.label} aria-label={r.label}
                        onClick={() => update((s) => (s.rail === r.id && !s.hidden ? withHidden(s, true) : { ...s, rail: r.id, hidden: false }))}>{r.icon}</button>
                    ))}
                    <span className="grow" />
                    <button type="button" className="icon dframe-rail-btn" data-action="dframe-hide" aria-pressed={hidden} title={hidden ? words.show : words.hide} aria-label={hidden ? words.show : words.hide}
                      onClick={() => update((s) => withHidden(s, !s.hidden))}>{hidden ? <ChevronsRight size={13} /> : <ChevronsLeft size={13} />}</button>
                  </div>
                  {!hidden && railOn && browser && <div className="dframe-browser" role="region" aria-label={rail.find((r) => r.id === railOn)?.label}>{browser(railOn)}</div>}
                </aside>
              )}
              <div className="dframe-centre">{centre}</div>
              {preview && <aside className="dframe-right">{preview}</aside>}
            </div>
            {footer}
          </Ctx.Provider>
        )}
      </div>
    </div>
  );
}

export interface FrameLabels { left: string; hide: string; show: string; roll: string; unroll: string }
const WORDS: FrameLabels = { left: 'Choose from', hide: 'Hide the list', show: 'Show the list', roll: 'Roll up', unroll: 'Unroll' };

/** The state a test or a caller wants to start from. */
export { EMPTY_FRAME, withTab };
