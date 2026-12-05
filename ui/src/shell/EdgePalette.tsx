/**
 * The edge palette (forum topic 375, decision 1135; Archicad's pet palette): what a click on a selected element's side or corner
 * offers (viewport/edgePalette.ts), as icons floating beside the point clicked, drawn as the drawing methods palette is
 * (shell/MethodPalette.tsx). A choice runs and the palette goes; so does Esc, a click anywhere else, or another selection.
 */

import { useEffect, useLayoutEffect, useRef, useState, type ReactNode } from 'react';
import { create } from 'zustand';
import type { PaletteItem } from '../viewport/edgePalette';
import { besidePoint, type Point } from './MethodPalette';
import { t } from '../i18n';

export interface EdgePaletteOpen {
  /** Where it was clicked (window pixels): it stands beside it. */
  x: number;
  y: number;
  kind: 'edge' | 'vertex';
  items: Pick<PaletteItem, 'id' | 'label' | 'title' | 'disabled' | 'pressed'>[];
  /** What it writes before its icons (forum topic 230): a corner's number, a point's elevation. */
  caption?: string;
  choose: (id: PaletteItem['id']) => void;
}

export const useEdgePalette = create<{ open: EdgePaletteOpen | null }>(() => ({ open: null }));
export const openEdgePalette = (open: EdgePaletteOpen): void => useEdgePalette.setState({ open });
export const closeEdgePalette = (): void => { if (useEdgePalette.getState().open) useEdgePalette.setState({ open: null }); };

const Svg = ({ children }: { children: ReactNode }) => (
  <svg width={18} height={18} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{children}</svg>
);

/** Each choice's icon: the side (or corner) drawn, what changes in the accent's weight. */
export const ICONS: Record<PaletteItem['id'], ReactNode> = {
  insert: <Svg><path d="M3 17h18" /><rect x="9.5" y="14.5" width="5" height="5" fill="currentColor" /><path d="M12 4v6M9 7h6" /></Svg>,
  curve: <Svg><path d="M3 19C6 6 18 6 21 19" /><circle cx="12" cy="9.3" r="1.6" fill="currentColor" /><path d="M3 19h18" strokeDasharray="2 3" /></Svg>,
  tangent: <Svg><path d="M2 19h8" /><path d="M10 19c6 0 10-5 10-13" /><circle cx="10" cy="19" r="1.6" fill="currentColor" /></Svg>,
  straight: <Svg><path d="M3 17h18" /><path d="M3 17C7 7 17 7 21 17" strokeDasharray="2 3" /></Svg>,
  offset: <Svg><path d="M3 19h18" strokeDasharray="2 3" /><path d="M3 9h18" /><path d="M12 17v-6M9.5 13.5 12 11l2.5 2.5" /></Svg>,
  offsetAll: <Svg><rect x="7" y="7" width="10" height="10" strokeDasharray="2 2.5" /><rect x="3" y="3" width="18" height="18" /></Svg>,
  move: <Svg><path d="M12 3v18M3 12h18M12 3l-3 3M12 3l3 3M12 21l-3-3M12 21l3-3M3 12l3-3M3 12l3 3M21 12l-3-3M21 12l-3 3" /></Svg>,
  fillet: <Svg><path d="M4 20V12a8 8 0 0 1 8-8h8" /><path d="M4 4v4M4 4h4" strokeDasharray="1.5 2.5" /></Svg>,
  chamfer: <Svg><path d="M4 20v-9l7-7h9" /><path d="M4 4v4M4 4h4" strokeDasharray="1.5 2.5" /></Svg>,
  remove: <Svg><path d="M3 18 12 8l9 10" strokeDasharray="2 3" /><path d="M3 18h18" /><path d="M9 4l6 6M15 4l-6 6" /></Svg>,
  elevation: <Svg><path d="M3 20h18" /><path d="M12 17V4M8.5 7.5 12 4l3.5 3.5" /><path d="M8 13h8" strokeDasharray="2 2" /></Svg>,
  switch: <Svg><path d="M3 17h18" /><rect x="5" y="9" width="14" height="5" rx="1" fill="currentColor" /></Svg>,
};

const winSize = () => ({ w: window.innerWidth, h: window.innerHeight });

/** The palette, while a click on a side or a corner has it open. */
export function EdgePalette() {
  const open = useEdgePalette((s) => s.open);
  return open ? <EdgePaletteView open={open} /> : null;
}

/** The palette as it stands open (drawn apart in the tests). */
export function EdgePaletteView({ open }: { open: EdgePaletteOpen }) {
  const ref = useRef<HTMLDivElement>(null);
  const [pos, setPos] = useState<Point | null>(null);

  // Beside the point clicked, inside the window.
  useLayoutEffect(() => {
    const r = ref.current?.getBoundingClientRect();
    setPos(besidePoint({ x: open.x, y: open.y }, { w: r?.width ?? 200, h: r?.height ?? 40 }, winSize()));
  }, [open]);

  // Esc closes it (before anything else takes the key); a press anywhere else does too.
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') { e.preventDefault(); e.stopImmediatePropagation(); closeEdgePalette(); } };
    const onDown = (e: PointerEvent) => { if (!(e.target instanceof Node && ref.current?.contains(e.target))) closeEdgePalette(); };
    window.addEventListener('keydown', onKey, true);
    window.addEventListener('pointerdown', onDown, true);
    return () => { window.removeEventListener('keydown', onKey, true); window.removeEventListener('pointerdown', onDown, true); };
  }, [open]);

  return (
    <div ref={ref} className="method-palette edge-palette" data-testid="edge-palette" data-kind={open.kind} data-no-i18n role="toolbar"
      aria-label={t(open.kind === 'edge' ? 'Edge options' : 'Point options')} style={pos ? { left: pos.x, top: pos.y } : { visibility: 'hidden', left: 0, top: 0 }}>
      {open.caption && <span className="edge-palette-caption" data-testid="edge-palette-caption">{open.caption}</span>}
      {open.items.map((it) => (
        <button key={it.id} type="button" className={`method-btn${it.pressed ? ' on' : ''}`} data-edge-action={it.id} disabled={it.disabled} aria-label={t(it.label)} title={t(it.title)}
          aria-pressed={it.pressed === undefined ? undefined : it.pressed}
          onPointerDown={(e) => e.preventDefault()} onClick={() => { const choose = open.choose; closeEdgePalette(); choose(it.id); }}>{ICONS[it.id]}</button>
      ))}
    </div>
  );
}
