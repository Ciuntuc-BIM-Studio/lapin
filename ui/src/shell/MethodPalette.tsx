/**
 * The drawing methods palette (forum topic 352, decision 1021; Archicad's Pet Palette): while a tool with geometry methods is
 * on (a wall, beam, strip footing or room separation line: Line and the four Arc kinds; a floor, ceiling, opening, room, terrain or
 * hardscape: Polygon, Arcs, Rectangle, Circle, Inside walls…; PLINE: Line, Arc and the arc's options), their icons float over
 * the view. Each button chooses the method as the command line's bar does, through the same state (platform/drawMethods.ts).
 * It stands where it was dragged (kept), or beside the last point clicked (Follow the cursor); folds to one icon, the method
 * on; Close hides it, View → Drawing methods palette (or Preferences) shows it again. A tool with no methods shows nothing.
 *
 * A tool or command that draws straight segments (a wall, a beam, a line, a polyline, an outline) also gets Parallel and
 * Perpendicular (forum topic 358, decision 1085: viewport/refDirection.ts): click one, then an edge, and the next segment is
 * held to it.
 */

import { useEffect, useRef, useState, type PointerEvent as ReactPointerEvent } from 'react';
import { useShallow } from 'zustand/react/shallow';
import { ChevronsLeft, GripVertical, MousePointer2, X } from 'lucide-react';
import { notify, useUi } from '../app/store';
import { setPrefs, usePrefs } from '../app/prefs';
import { findTool, useToolTick } from '../platform/modules';
import { methodsOf, methodTitle, type DrawMethods } from '../platform/drawMethods';
import { findCommand, useCad } from '../viewport/cad/session';
import { armRefDirection, servesRefDirection, useRefDirection } from '../viewport/refDirection';
import { t } from '../i18n';

export interface Point { x: number; y: number }

/** How far from the point clicked the palette stands when it follows the cursor (px, right and down). */
export const FOLLOW_OFFSET = 28;

/** A position kept inside the window, with the palette's size (it never goes off screen). */
export function clampPalette(p: Point, size: { w: number; h: number }, win: { w: number; h: number }): Point {
  return { x: Math.round(Math.max(4, Math.min(p.x, win.w - size.w - 4))), y: Math.round(Math.max(4, Math.min(p.y, win.h - size.h - 4))) };
}

/** Where it stands beside a point clicked: right and below, else on the other side where the window ends. */
export function besidePoint(at: Point, size: { w: number; h: number }, win: { w: number; h: number }): Point {
  const x = at.x + FOLLOW_OFFSET + size.w > win.w ? at.x - FOLLOW_OFFSET - size.w : at.x + FOLLOW_OFFSET;
  const y = at.y + FOLLOW_OFFSET + size.h > win.h ? at.y - FOLLOW_OFFSET - size.h : at.y + FOLLOW_OFFSET;
  return clampPalette({ x, y }, size, win);
}

/** The methods of the tool on, else of the command running (as the command line's bar finds its options). */
export function activeMethods(tool: string | null, command: string | null): DrawMethods | null {
  return methodsOf(findTool(tool)) ?? (command ? methodsOf(findCommand(command)) : null);
}

/** The palette, when it is wanted and the tool or command on has methods. */
export function MethodPalette() {
  const tool = useUi((s) => s.tool);
  const command = useCad((s) => s.command);
  const shown = usePrefs((p) => p.methodPalette);
  useToolTick((s) => s.n);
  const methods = shown ? activeMethods(tool, command) : null;
  const refs = shown && servesRefDirection(tool, command);
  // Keyed by the tool: each tool's methods are read by their own hook.
  return methods || refs ? <Palette key={`${tool ?? ''}|${command ?? ''}`} methods={methods ?? NO_METHODS} refs={refs} /> : null;
}

const EMPTY = { items: [], on: [] };
const NO_METHODS: DrawMethods = { use: () => EMPTY, get: () => EMPTY, choose: () => undefined };

/** ∥ and ⊥ as the palette's icons. */
const ParallelIcon = ({ size = 18 }: { size?: number }) => (
  <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" aria-hidden="true"><path d="M5 19 15 5M10 19 20 5" /></svg>
);
const PerpendicularIcon = ({ size = 18 }: { size?: number }) => (
  <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" aria-hidden="true"><path d="M4 19h16M12 19V5M12 15h4v4" /></svg>
);

const winSize = () => ({ w: window.innerWidth, h: window.innerHeight });

/** Where it starts when it was never dragged: the top left of the view in front, under what already sits there. */
function defaultPos(width = 0): Point {
  const r = document.querySelector('.pane.on .view-area')?.getBoundingClientRect();
  if (!r) return { x: 16, y: 140 };
  const x = r.left + 12;
  // Under the bars an edit mode has over the view (the Parts editor's, its sketch's); and under the tool's banner, the HUD card and the
  // key plan, whichever of them it would cover (it covered the tool's prompt and the card's level and snap lines).
  const covers = (b: DOMRect) => b.right > x && b.left < x + width;
  const below = [...document.querySelectorAll('.pane.on :is(.parts-editor-bar, .sketch-bar.in3d[data-sketch-bar=part], .hud-hint, .hud-card, .hud-map)')]
    .map((b) => b.getBoundingClientRect())
    .filter((b) => b.height > 0 && covers(b))
    .map((b) => b.bottom);
  return { x, y: Math.max(r.top + 44, ...below.map((b) => b + 8)) };
}

/** `look`: folded and following as given, not as the preferences say (a picture of it drawn apart, as the tests draw it). */
export function Palette({ methods, look, refs = false }: { methods: DrawMethods; look?: { folded: boolean; follow: boolean }; refs?: boolean }) {
  const { items, on } = methods.use();
  const ref3 = useRefDirection((st) => st.arming ?? st.lock?.kind ?? null);
  const prefs = usePrefs(useShallow((p) => ({ follow: p.methodPaletteFollow, folded: p.methodPaletteFolded, kept: p.methodPalettePos })));
  const { follow, folded } = look ?? prefs;
  const kept = prefs.kept;
  const ref = useRef<HTMLDivElement>(null);
  const [pos, setPos] = useState<Point | null>(null);
  const drag = useRef<{ dx: number; dy: number } | null>(null);
  const size = () => { const r = ref.current?.getBoundingClientRect(); return { w: r?.width ?? 200, h: r?.height ?? 40 }; };

  // Fixed: where it was dragged, else the view's top left.
  useEffect(() => {
    if (follow || typeof window === 'undefined') return;
    setPos(clampPalette(kept ?? defaultPos(size().w), size(), winSize()));
  }, [follow, kept]);

  // Following: beside each point clicked in a view (and first where the cursor comes into one).
  useEffect(() => {
    if (!follow || typeof window === 'undefined') return;
    let placed = false;
    const inView = (e: PointerEvent) => e.target instanceof Element && !!e.target.closest('.view-area') && !ref.current?.contains(e.target);
    const onDown = (e: PointerEvent) => { if (inView(e)) { placed = true; setPos(besidePoint({ x: e.clientX, y: e.clientY }, size(), winSize())); } };
    const onMove = (e: PointerEvent) => { if (!placed && inView(e)) { placed = true; setPos(besidePoint({ x: e.clientX, y: e.clientY }, size(), winSize())); } };
    window.addEventListener('pointerdown', onDown, true);
    window.addEventListener('pointermove', onMove, true);
    return () => { window.removeEventListener('pointerdown', onDown, true); window.removeEventListener('pointermove', onMove, true); };
  }, [follow]);

  if (!items.length && !refs) return null;
  const current = items.find((m) => on.includes(m.id)) ?? items[0];
  const CurrentIcon = current?.icon ?? ParallelIcon;

  const startDrag = (e: ReactPointerEvent) => {
    if (follow || !pos) return;
    e.preventDefault();
    (e.currentTarget as Element).setPointerCapture?.(e.pointerId);
    drag.current = { dx: e.clientX - pos.x, dy: e.clientY - pos.y };
  };
  const moveDrag = (e: ReactPointerEvent) => {
    if (drag.current) setPos(clampPalette({ x: e.clientX - drag.current.dx, y: e.clientY - drag.current.dy }, size(), winSize()));
  };
  const endDrag = () => { if (drag.current && pos) setPrefs({ methodPalettePos: pos }); drag.current = null; };
  // A press on the palette never takes the keyboard from the view (Space, Enter and typed lengths stay the tool's).
  const keepFocus = (e: ReactPointerEvent) => e.preventDefault();

  return (
    <div ref={ref} className={`method-palette${folded ? ' folded' : ''}${follow ? ' follow' : ''}`} data-testid="method-palette" data-no-i18n
      role="toolbar" aria-label={t('Drawing methods')} style={pos ? { left: pos.x, top: pos.y } : { visibility: 'hidden' }}>
      {!follow && <span className="method-grip" title={t('Drag to move the palette')} onPointerDown={startDrag} onPointerMove={moveDrag} onPointerUp={endDrag} onPointerCancel={endDrag}><GripVertical size={14} /></span>}
      {folded ? (
        <button type="button" className="method-btn on" data-action="method-unfold" title={`${current ? `${methodTitle(current, t)} · ` : ''}${t('Click to show all the methods')}`} aria-label={`${current ? `${methodTitle(current, t)} · ` : ''}${t('Click to show all the methods')}`}
          onPointerDown={keepFocus} onClick={() => setPrefs({ methodPaletteFolded: false })}><CurrentIcon size={18} /></button>
      ) : (
        <>
          {items.map((m) => {
            const Icon = m.icon;
            const active = on.includes(m.id);
            return (
              <button key={m.id} type="button" className={`method-btn${active ? ' on' : ''}`} data-method={m.id} aria-pressed={active}
                aria-label={t(m.label)} title={methodTitle(m, t)} onPointerDown={keepFocus} onClick={() => methods.choose(m.id)}><Icon size={18} /></button>
            );
          })}
          {refs && (
            <>
              {items.length > 0 && <span className="method-sep" />}
              <button type="button" className={`method-btn${ref3 === 'parallel' ? ' on' : ''}`} data-method="ref-parallel" aria-pressed={ref3 === 'parallel'}
                aria-label={t('Parallel')} title={t('Parallel: click an edge, and the next segment is drawn parallel to it (Alt+P)')}
                onPointerDown={keepFocus} onClick={() => armRefDirection('parallel')}><ParallelIcon /></button>
              <button type="button" className={`method-btn${ref3 === 'perpendicular' ? ' on' : ''}`} data-method="ref-perpendicular" aria-pressed={ref3 === 'perpendicular'}
                aria-label={t('Perpendicular')} title={t('Perpendicular: click an edge, and the next segment is drawn square to it (Alt+Shift+P)')}
                onPointerDown={keepFocus} onClick={() => armRefDirection('perpendicular')}><PerpendicularIcon /></button>
            </>
          )}
          <span className="method-sep" />
          <button type="button" className={`method-tiny${follow ? ' on' : ''}`} data-action="method-follow" aria-pressed={follow}
            title={t(follow ? 'Follows the cursor: it stands beside the last point clicked. Click to keep it in one place' : 'Stays in one place. Click to have it follow the cursor, beside the last point clicked')} aria-label={t(follow ? 'Follows the cursor: it stands beside the last point clicked. Click to keep it in one place' : 'Stays in one place. Click to have it follow the cursor, beside the last point clicked')}
            onPointerDown={keepFocus} onClick={() => setPrefs({ methodPaletteFollow: !follow })}><MousePointer2 size={13} /></button>
          <button type="button" className="method-tiny" data-action="method-fold" title={t('Fold the palette to the method on')} aria-label={t('Fold the palette to the method on')}
            onPointerDown={keepFocus} onClick={() => setPrefs({ methodPaletteFolded: true })}><ChevronsLeft size={13} /></button>
          <button type="button" className="method-tiny" data-action="method-close" title={t('Hide the palette (View → Drawing methods palette shows it again)')} aria-label={t('Hide the palette (View → Drawing methods palette shows it again)')}
            onPointerDown={keepFocus} onClick={() => { setPrefs({ methodPalette: false }); notify('The drawing methods palette is hidden: View → Drawing methods palette shows it again.'); }}><X size={13} /></button>
        </>
      )}
    </div>
  );
}

/** View → Drawing methods palette: shows or hides it. */
export function toggleMethodPalette(): void {
  const on = !usePrefs.getState().methodPalette;
  setPrefs({ methodPalette: on });
  notify(on ? 'The drawing methods palette shows the methods of a drawing tool while it is on.' : 'The drawing methods palette is hidden: View → Drawing methods palette shows it again.');
}
