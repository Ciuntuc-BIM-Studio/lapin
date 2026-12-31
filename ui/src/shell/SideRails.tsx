/**
 * The two tool rails at the window's edges (decision 2430): the quick tools at the far left, left of the project browser (the
 * numbered slots; 1–9 have keys, the rest are as many as the user filled), and the general tools (Move, Copy, Rotate, Array…) at
 * the far right, right of the Properties panel. A rail lists as many tools as fit its height; the rest are behind its ⋯ button.
 * Both are set in View → Quick tools…, by dragging a ribbon tool onto a slot, and by dragging a slot onto another to swap them.
 */

import { useLayoutEffect, useRef, useState, type DragEvent, type MouseEvent } from 'react';
import { ChevronDown, ChevronLeft, ChevronRight, MoreHorizontal } from 'lucide-react';
import { useShallow } from 'zustand/react/shallow';
import { hint } from '../app/commands';
import { t } from '../i18n';
import { useUi } from '../app/store';
import { useSession } from '../engine/session';
import { choosePart, useInterface } from '../app/interface';
import { setPrefs, usePrefs } from '../app/prefs';
import { railCollapsed, scopeOf, setQuickToolsHidden, setRightRailCollapsed, useBars } from '../app/bars';
import { fitCount, foldKey, foldOpen, railFit, reach, setFold, SLOT_DRAG, SLOTS, TOOL_DRAG, useHotbars, useRailFold, type Slots } from '../app/hotbar';
import { activateSlot, hotbarIds, putInRail, putInSlot, quickSlot, railIds, resetRail, resetSlots, swapRail, swapSlots, typeSlot, typesOf, type QuickSlot } from '../platform/modules';
import { railPlaceOf, setRailPlace, useRibbonDock } from '../app/ribbonDock';
import { openContextMenu } from './ContextMenu';
import { usePulldownActive } from './pulldown';
import { activate } from '../platform/modules';
import type { ToolDef } from '../platform/module';

/** A rail button's side and the gap between two, in px (theme.css .tool-rail). */
const BUTTON = 30;
const GAP = 2;

export type RailSide = 'left' | 'right';

/** The slots a rail lists: up to the last holding a tool and one empty after it, to drop a tool on. */
export const listed = (ids: Slots): Slots => ids.slice(0, Math.min(ids.length, reach(ids) + 1));

export function ToolRail({ side, at = side }: { side: RailSide; /** The window edge it stands at: the general tools' rail can stand at the left, beside the quick tools' (forum chat, Akani). */ at?: RailSide }) {
  const left = side === 'left';
  // Which way the rail folds: toward the edge it stands at.
  const toward = at;
  const workspaceId = useInterface((s) => s.workspace);
  const moveRail = !left ? [{ label: at === 'left' ? 'Move the general tools to the right edge' : 'Move the general tools beside the quick tools', onSelect: () => setRailPlace(workspaceId, at === 'left' ? 'right' : 'left') }] : [];
  const moveQuick = left ? [{ label: at === 'left' ? 'Move the quick tools to the right edge' : 'Move the quick tools to the left edge', onSelect: () => setPrefs({ quickToolsEdge: at === 'left' ? 'right' : 'left' }) }] : [];
  const hotbars = useHotbars();
  const workspace = useInterface((s) => s.workspace);
  const byRole = usePrefs((p) => p.roleHotbars);
  const tool = useUi((s) => s.tool);
  // The tools' current types and the project's types: a typed slot is lit only while its type is the tool's.
  useUi((s) => [s.wallTypeId, s.doorTypeId, s.windowTypeId, s.slabTypeId, s.stairTypeId, s.rampTypeId, s.ceilingTypeId, s.skirtingTypeId, s.curtainTypeId, s.memberTypeId, s.joistTypeId].join());
  useSession((s) => s.nodes);
  const scope = scopeOf(useUi((s) => s.view));
  const hidden = useBars((s) => railCollapsed(s, side, scope));
  const setCollapsed = (v: boolean) => (left ? setQuickToolsHidden(scope, v) : setRightRailCollapsed(v));
  const ids = left ? hotbarIds(hotbars, workspace, byRole) : railIds(hotbars);
  const all = listed(ids);
  const put = left ? putInSlot : putInRail;
  const swap = left ? swapSlots : swapRail;
  const dragKind = left ? SLOT_DRAG : `${SLOT_DRAG}-right`;
  const [over, setOver] = useState<number | null>(null);

  // The list's height: how many buttons fit.
  const box = useRef<HTMLDivElement>(null);
  const [height, setHeight] = useState<number | null>(null);
  useLayoutEffect(() => {
    const el = box.current;
    if (!el) return;
    const measure = () => setHeight(el.clientHeight);
    measure();
    if (typeof ResizeObserver === 'undefined') return;
    const ro = new ResizeObserver(measure);
    ro.observe(el);
    return () => ro.disconnect();
  }, [hidden]);
  const fold = useRailFold();
  /** A group in a rail folds in place; a split button or a plain tool is one button. */
  const groupOf = (id: string | null): ToolDef | null => { const tl = quickSlot(id)?.tool; return tl?.items?.length && !tl.split ? tl : null; };
  const isOpen = (tl: ToolDef) => foldOpen(fold, side, tl.id);
  const sizes = all.map((id) => { const g = groupOf(id); return g && isOpen(g) ? 1 + g.items!.length : 1; });
  const room = height === null ? sizes.reduce((a, b) => a + b, 0) : fitCount(height, BUTTON, GAP, 0);
  const { shown, more, folded: lastFolded } = railFit(sizes, room);

  const label = left ? 'Quick tools' : 'General tools';
  const slotMenu = (i: number, e: MouseEvent) => {
    e.preventDefault();
    const q = quickSlot(ids[i]);
    const types = left ? typesOf(q?.tool ?? null).slice(0, 14) : [];
    openContextMenu(e.clientX, e.clientY, [
      { label: 'Choose a tool…', onSelect: () => useUi.setState({ dialog: 'quickTools' }) },
      ...(q?.tool.typed && left ? [
        { label: 'The tool\'s current type', checked: !q.typeName, onSelect: () => typeSlot(i, null) },
        ...types.map((x) => ({ label: x.name, checked: q.typeName === x.name, onSelect: () => typeSlot(i, x.name) })),
      ] : []),
      { label: 'Empty this slot', disabled: !ids[i], onSelect: () => put(i, null) },
      { label: left ? 'Reset quick tools' : 'Reset the general tools', onSelect: left ? resetSlots : resetRail },
      ...moveRail,
      ...moveQuick,
      ...(left ? [] : [{ label: 'Hide this rail', onSelect: () => choosePart('rightRail', 'off') }]),
    ]);
  };
  const drop = (i: number, e: DragEvent) => {
    e.preventDefault();
    setOver(null);
    const dragged = e.dataTransfer.getData(TOOL_DRAG);
    const from = e.dataTransfer.getData(dragKind);
    if (dragged) put(i, dragged);
    else if (from !== '') swap(Number(from), i);
  };
  const press = (q: QuickSlot) => activateSlot(q);
  const pressChild = (g: ToolDef, c: ToolDef) => { usePulldownActive.setState({ [g.id]: c.id }); activate(c); };
  const groupIds = all.map(groupOf).filter((g): g is ToolDef => !!g);
  const setAll = (open: boolean) => setFold(Object.fromEntries(groupIds.map((g) => [foldKey(side, g.id), open])));
  const more_ = (e: MouseEvent) => {
    const r = e.currentTarget.getBoundingClientRect();
    // What the list does not show: the slots after it, and the tools of a group shown folded for want of room.
    const rest = all.slice(lastFolded ? shown - 1 : shown);
    openContextMenu(left ? r.right : r.left, r.top, rest.flatMap((id) => {
      const g = groupOf(id);
      // A group's tools under its name, each with its icon; the rail's plain tools as they are.
      if (g) return [{ label: g.label, heading: true, onSelect: () => undefined }, ...g.items!.map((c) => ({ label: c.label, icon: <c.icon size={14} strokeWidth={1.5} />, onSelect: () => pressChild(g, c) }))];
      const q = quickSlot(id);
      return q ? [{ label: q.typeName ? `${q.tool.label} · ${q.typeName}` : q.tool.label, icon: <q.tool.icon size={14} strokeWidth={1.5} />, onSelect: () => press(q) }] : [];
    }));
  };

  /** A right-click on the rail's own surface (its gaps, handle and folded strip; a slot has its own menu): where it stands. */
  const railMenu = (e: MouseEvent) => {
    if (e.defaultPrevented) return;
    e.preventDefault();
    openContextMenu(e.clientX, e.clientY, left ? moveQuick : moveRail);
  };

  if (hidden) {
    const show = t(left ? 'Show the quick tools' : 'Expand the general tools');
    return (
      <div className={`tool-rail ${side}${at !== side ? ' at-' + at : ''} folded`} onContextMenu={railMenu} data-testid={left ? 'quick-rail-folded' : 'general-rail-folded'}>
        <button type="button" className="tool-rail-handle" data-testid={left ? 'quick-tools-show' : 'general-tools-show'} title={show} aria-label={show} aria-expanded={false} onClick={() => setCollapsed(false)}>
          {toward === 'left' ? <ChevronRight size={16} strokeWidth={2.25} /> : <ChevronLeft size={16} strokeWidth={2.25} />}
        </button>
      </div>
    );
  }

  return (
    <div className={`tool-rail ${side}${at !== side ? ' at-' + at : ''}`} onContextMenu={railMenu} role="toolbar" aria-label={t(label)} aria-orientation="vertical" data-testid={left ? 'quick-rail' : 'general-rail'}>
      <div className="tool-rail-list" ref={box}>
        {all.slice(0, shown).map((id, i) => {
          const q = quickSlot(id);
          const tl = q?.tool ?? null;
          const group = groupOf(id);
          const key = left && i < SLOTS ? i + 1 : null;
          const target = { onDragOver: (e: DragEvent) => { e.preventDefault(); setOver(i); }, onDragLeave: () => setOver(null), onDrop: (e: DragEvent) => drop(i, e), onContextMenu: (e: MouseEvent) => slotMenu(i, e) };
          if (!tl) {
            const add = t('Drag a tool here from the ribbon, or click to choose one');
            return (
              <button type="button" key={i} className={`slot empty${over === i ? ' over' : ''}`} title={add} aria-label={add} onClick={() => useUi.setState({ dialog: 'quickTools' })} {...target}>
                {key && <span className="slot-n">{key}</span>}
                <span className="slot-plus" aria-hidden>+</span>
              </button>
            );
          }
          if (group) {
            const open = isOpen(group) && !(lastFolded && i === shown - 1);
            const within = group.items!.some((c) => c.id === tool);
            const name = t(group.label);
            const body = `rail-fold-${side}-${group.id}`;
            return (
              <div key={i} className={`rail-fold${open ? ' open' : ''}`} data-group={group.id}>
                <button type="button" data-tool={group.id} aria-label={name} aria-expanded={open} aria-controls={body}
                  className={`slot fold-head${within ? ' within' : ''}${over === i ? ' over' : ''}`} title={`${name} · ${t(open ? 'Fold' : 'Unfold')}`}
                  onClick={() => setFold({ [foldKey(side, group.id)]: !isOpen(group) })}
                  draggable onDragStart={(e) => { e.dataTransfer.setData(dragKind, String(i)); e.dataTransfer.effectAllowed = 'move'; }}
                  {...target} onContextMenu={(e) => { e.preventDefault(); openContextMenu(e.clientX, e.clientY, [
                    { label: 'Unfold all', onSelect: () => setAll(true) }, { label: 'Fold all', onSelect: () => setAll(false) }, { label: 'Choose a tool…', onSelect: () => useUi.setState({ dialog: 'quickTools' }) }, ...moveRail,
                  ]); }}>
                  {key && <span className="slot-n">{key}</span>}
                  <group.icon size={16} strokeWidth={1.5} />
                  <ChevronDown size={9} className="fold-chevron" aria-hidden />
                </button>
                {open && (
                  <div className="rail-fold-body" id={body} role="group" aria-label={name}>
                    {group.items!.map((c) => {
                      const cOn = tool === c.id;
                      return (
                        <button type="button" key={c.id} data-tool={c.id} aria-label={t(c.label)} aria-pressed={cOn} className={`slot${cOn ? ' on' : ''}`}
                          title={hint(c.id, c.label)} data-tip-tool={c.id} onClick={() => pressChild(group, c)}>
                          <c.icon size={16} strokeWidth={1.5} />
                        </button>
                      );
                    })}
                  </div>
                )}
              </div>
            );
          }
          const on = tool === tl.id && (!q!.typeId || tl.typed?.get() === q!.typeId);
          const base = hint(tl.id, tl.label);
          const title = (q!.typeName ? `${base} · ${q!.typeName}${q!.typeId ? '' : ' (not in this project)'}` : base) + (key ? ` · [${key}]` : '');
          return (
            <button type="button" key={i} data-tool={tl.id} data-type={q!.typeName ?? undefined} aria-label={q!.typeName ? `${t(tl.label)} · ${q!.typeName}` : t(tl.label)} aria-pressed={on}
              className={`slot${on ? ' on' : ''}${over === i ? ' over' : ''}${q!.typeName ? ' typed' : ''}`} onClick={() => press(q!)} title={title} data-tip-tool={tl.id} data-tip-extra={q!.typeName ?? undefined}
              draggable onDragStart={(e) => { e.dataTransfer.setData(dragKind, String(i)); e.dataTransfer.effectAllowed = 'move'; }} {...target}>
              {key && <span className="slot-n">{key}</span>}
              <tl.icon size={16} strokeWidth={1.5} />
            </button>
          );
        })}
        {more && (
          <button type="button" className="slot more" data-testid={`${left ? 'quick' : 'general'}-rail-more`} title={t('More tools')} aria-label={t('More tools')} aria-haspopup="menu" onClick={more_}>
            <MoreHorizontal size={16} />
          </button>
        )}
      </div>
      <button type="button" className="tool-rail-handle" data-testid={left ? 'quick-tools-hide' : 'general-tools-hide'} aria-expanded
        title={t(left ? (scope === 'docs' ? 'Hide the quick tools in sheets and schedules' : 'Hide the quick tools') : 'Collapse the general tools')}
        aria-label={t(left ? 'Hide the quick tools' : 'Collapse the general tools')} onClick={() => setCollapsed(true)}>
        {toward === 'left' ? <ChevronLeft size={13} /> : <ChevronRight size={13} />}
      </button>
    </div>
  );
}

/** The rail at the window's left edge when the quick tools are docked. */
export function LeftRail({ at = 'left' }: { at?: RailSide }) {
  const on = useInterface((s) => s.parts.quickTools === 'docked');
  const edge = usePrefs((p) => p.quickToolsEdge);
  return on && edge === at ? <ToolRail side="left" at={at} /> : null;
}

/**
 * The general tools' rail when it is on, at the edge `at` asks: the right (default, right of the Properties panel) or the left,
 * beside the quick tools' rail. Which of the two a workspace has is View → Interface… → General tools position.
 */
export function RightRail({ at = 'right' }: { at?: RailSide }) {
  const on = useInterface(useShallow((s) => s.parts.rightRail === 'shown'));
  const workspace = useInterface((s) => s.workspace);
  const place = useRibbonDock((d) => railPlaceOf(d, workspace));
  return on && place === at ? <ToolRail side="right" at={at} /> : null;
}
