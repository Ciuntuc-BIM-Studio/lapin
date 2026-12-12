/**
 * The Marquee drawn over its view (decision 3131): its outline dashed, a grip at each corner to drag (the region selects
 * again when it is let go), and a small bar above it with what it is for: Inside or Crossing, select again, Move, Copy,
 * Erase, Clear (HTML in the view's SVG, so it stands at the marquee whatever is above the drawing).
 */

import { useState } from 'react';
import type { RegionTest } from './selectBox';
import type { Vec2 } from '../platform/module';
import { clearMarquee, movedCorner, setMarquee, useMarquee, type Marquee } from './marquee';
import { selectMarquee, startCommand } from './cad/session';
import { notify } from '../app/store';

interface Props {
  /** The view's id as its command line knows it: the marquee drawn there shows here. */
  viewId: string | null | undefined;
  toScreen: (p: Vec2) => Vec2;
  toWorld: (x: number, y: number) => Vec2;
  inRegion: (takes: RegionTest) => string[];
}

/** The outline and its corners' grips, in the view's SVG. */
export function MarqueeShape({ viewId, toScreen, toWorld, inRegion }: Props) {
  const m = useMarquee((s) => s.marquee);
  const crossing = useMarquee((s) => s.crossing);
  const [drag, setDrag] = useState<number | null>(null);
  if (!m || !viewId || m.viewId !== viewId) return null;
  const pts = m.poly.map(toScreen);
  const at = (e: React.PointerEvent<SVGElement>): Vec2 => {
    const r = (e.currentTarget.ownerSVGElement ?? (e.currentTarget as unknown as SVGSVGElement)).getBoundingClientRect();
    return toWorld(e.clientX - r.left, e.clientY - r.top);
  };
  return (
    <g className={`marquee${crossing ? ' crossing' : ''}`} data-testid="marquee">
      <polygon className="marquee-outline" points={pts.map((p) => `${p.x},${p.y}`).join(' ')} style={{ pointerEvents: 'none' }} />
      {pts.map((p, i) => (
        <rect key={i} className={`marquee-grip${drag === i ? ' on' : ''}`} data-corner={i} x={p.x - 4} y={p.y - 4} width={8} height={8} style={{ pointerEvents: 'all', cursor: 'move' }}
          onPointerDown={(e) => { if (e.button !== 0) return; e.stopPropagation(); e.preventDefault(); e.currentTarget.setPointerCapture(e.pointerId); setDrag(i); }}
          onPointerMove={(e) => { if (drag !== i) return; e.stopPropagation(); setMarquee(movedCorner(m, i, at(e))); }}
          onPointerUp={(e) => {
            if (drag !== i) return;
            e.stopPropagation();
            setDrag(null);
            const now = useMarquee.getState().marquee;
            if (now) selectMarquee(now, inRegion);
          }} />
      ))}
      <foreignObject x={Math.max(4, Math.min(...pts.map((p) => p.x)))} y={Math.max(4, Math.min(...pts.map((p) => p.y)) - 34)} width={460} height={30} style={{ overflow: 'visible' }}>
        <MarqueeBar m={m} crossing={crossing} inRegion={inRegion} />
      </foreignObject>
    </g>
  );
}

/** The bar above the marquee: its mode, select again, and the edits that take its selection. */
function MarqueeBar({ m, crossing, inRegion }: { m: Marquee; crossing: boolean; inRegion: (takes: RegionTest) => string[] }) {
  const again = () => { const n = selectMarquee(m, inRegion); if (n === 0) notify('Nothing in the marquee.'); };
  const run = (command: string) => { again(); void startCommand(command); };
  return (
    <div className="marquee-bar" data-testid="marquee-bar" onPointerDown={(e) => e.stopPropagation()} onPointerUp={(e) => e.stopPropagation()} onDoubleClick={(e) => e.stopPropagation()}>
      <button type="button" data-action="inside" className={`cad-toggle${crossing ? '' : ' on'}`} title="Takes what lies wholly inside the marquee" onClick={() => { useMarquee.setState({ crossing: false }); again(); }}>Inside</button>
      <button type="button" data-action="crossing" className={`cad-toggle${crossing ? ' on' : ''}`} title="Takes what touches the marquee" onClick={() => { useMarquee.setState({ crossing: true }); again(); }}>Crossing</button>
      <button type="button" data-action="select" className="cad-toggle" title="Select what is in the marquee again" onClick={again}>Select</button>
      <button type="button" data-action="move" className="cad-toggle" title="Move what is in the marquee" onClick={() => run('MOVE')}>Move</button>
      <button type="button" data-action="copy" className="cad-toggle" title="Copy what is in the marquee" onClick={() => run('COPY')}>Copy</button>
      <button type="button" data-action="erase" className="cad-toggle" title="Erase what is in the marquee" onClick={() => run('ERASE')}>Erase</button>
      <button type="button" data-action="clear" className="cad-toggle" title="Clear the marquee (the selection stays)" onClick={clearMarquee}>Clear</button>
    </div>
  );
}
