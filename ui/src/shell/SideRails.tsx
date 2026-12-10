/**
 * The two tool rails at the window's edges (decision 2430): the quick tools at the far left, left of the project browser (the
 * numbered slots; 1–9 have keys, the rest are as many as the user filled), and the general tools (Move, Copy, Rotate, Array…) at
 * the far right, right of the Properties panel. A rail lists as many tools as fit its height; the rest are behind its ⋯ button.
 * Both are set in View → Quick tools…, by dragging a ribbon tool onto a slot, and by dragging a slot onto another to swap them.
 */

import { useLayoutEffect, useRef, useState, type DragEvent, type MouseEvent } from 'react';
import { ChevronLeft, ChevronRight, MoreHorizontal } from 'lucide-react';
import { useShallow } from 'zustand/react/shallow';
import { hint } from '../app/commands';
import { t } from '../i18n';
import { useUi } from '../app/store';
import { useSession } from '../engine/session';
import { choosePart, useInterface } from '../app/interface';
import { usePrefs } from '../app/prefs';
import { scopeOf, setQuickToolsHidden, useBars } from '../app/bars';
import { fitCount, railShown, reach, SLOT_DRAG, SLOTS, TOOL_DRAG, useHotbars, type Slots } from '../app/hotbar';
import { activateSlot, hotbarIds, putInRail, putInSlot, quickSlot, railIds, resetRail, resetSlots, swapRail, swapSlots, typeSlot, typesOf, type QuickSlot } from '../platform/modules';
import { openContextMenu } from './ContextMenu';

/** A rail button's side and the gap between two, in px (theme.css .tool-rail). */
const BUTTON = 30;
const GAP = 2;

export type RailSide = 'left' | 'right';

/** The slots a rail lists: up to the last holding a tool and one empty after it, to drop a tool on. */
export const listed = (ids: Slots): Slots => ids.slice(0, Math.min(ids.length, reach(ids) + 1));

export function ToolRail({ side }: { side: RailSide }) {
  const left = side === 'left';
  const hotbars = useHotbars();
  const workspace = useInterface((s) => s.workspace);
  const byRole = usePrefs((p) => p.roleHotbars);
  const tool = useUi((s) => s.tool);
  // The tools' current types and the project's types: a typed slot is lit only while its type is the tool's.
  useUi((s) => [s.wallTypeId, s.doorTypeId, s.windowTypeId, s.slabTypeId, s.stairTypeId, s.rampTypeId, s.ceilingTypeId, s.skirtingTypeId, s.curtainTypeId, s.memberTypeId, s.joistTypeId].join());
  useSession((s) => s.nodes);
  const scope = scopeOf(useUi((s) => s.view));
  const hidden = useBars((s) => s.quickToolsHidden[scope]) && left;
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
  const room = height === null ? all.length : fitCount(height, BUTTON, GAP, 0);
  const { shown, more } = railShown(all.length, room);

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
  const more_ = (e: MouseEvent) => {
    const r = e.currentTarget.getBoundingClientRect();
    openContextMenu(left ? r.right : r.left, r.top, all.slice(shown).flatMap((id) => {
      const q = quickSlot(id);
      return q ? [{ label: q.typeName ? `${q.tool.label} · ${q.typeName}` : q.tool.label, onSelect: () => press(q) }] : [];
    }));
  };

  if (hidden) {
    return (
      <div className="tool-rail left folded" data-testid="quick-rail-folded">
        <button type="button" className="tool-rail-handle" data-testid="quick-tools-show" title={t('Show the quick tools')} aria-label={t('Show the quick tools')} onClick={() => setQuickToolsHidden(scope, false)}>
          <ChevronRight size={14} />
        </button>
      </div>
    );
  }

  return (
    <div className={`tool-rail ${side}`} role="toolbar" aria-label={t(label)} aria-orientation="vertical" data-testid={left ? 'quick-rail' : 'general-rail'}>
      <div className="tool-rail-list" ref={box}>
        {all.slice(0, shown).map((id, i) => {
          const q = quickSlot(id);
          const tl = q?.tool ?? null;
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
          const on = tool === tl.id && (!q!.typeId || tl.typed?.get() === q!.typeId);
          const base = hint(tl.id, tl.label);
          const title = (q!.typeName ? `${base} · ${q!.typeName}${q!.typeId ? '' : ' (not in this project)'}` : base) + (key ? ` · [${key}]` : '');
          return (
            <button type="button" key={i} data-tool={tl.id} data-type={q!.typeName ?? undefined} aria-label={q!.typeName ? `${t(tl.label)} · ${q!.typeName}` : t(tl.label)} aria-pressed={on}
              className={`slot${on ? ' on' : ''}${over === i ? ' over' : ''}${q!.typeName ? ' typed' : ''}`} onClick={() => press(q!)} title={title}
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
      {left && (
        <button type="button" className="tool-rail-handle" data-testid="quick-tools-hide" title={t(scope === 'docs' ? 'Hide the quick tools in sheets and schedules' : 'Hide the quick tools')} aria-label={t('Hide the quick tools')} onClick={() => setQuickToolsHidden(scope, true)}>
          <ChevronLeft size={13} />
        </button>
      )}
    </div>
  );
}

/** The rail at the window's left edge when the quick tools are docked. */
export function LeftRail() {
  const on = useInterface((s) => s.parts.quickTools === 'docked');
  return on ? <ToolRail side="left" /> : null;
}

/** The rail at the window's right edge when it is on. */
export function RightRail() {
  const on = useInterface(useShallow((s) => s.parts.rightRail === 'shown'));
  return on ? <ToolRail side="right" /> : null;
}
