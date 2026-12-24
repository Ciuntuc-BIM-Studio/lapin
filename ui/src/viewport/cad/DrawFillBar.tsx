/**
 * The command bar's Fill while PLINE, RECTANGLE, CIRCLE, ELLIPSE, POLYGON or SPLINE runs (in-app report #226, decision 1124): none,
 * solid (in a colour of its own, or the line's) or a hatch (its pattern, scale, angle and background), chosen before drawing
 * and kept for the session like the current layer. Every shape drawn takes it; an open polyline's fill closes from its end
 * back to its start.
 */

import { useEffect, useState } from 'react';
import { X } from 'lucide-react';
import { query } from '../../engine/session';
import { ColourField } from '../../shell/ColourField';
import { NumberField } from '../../shell/cells';
import { PatternOptions, UNITS_LABEL, effectiveUnits, scaleLabel, type HatchUnits, type PatternInfo } from '../../modules/core/hatchUnits';
import { viewScale } from '../../modules/drafting/dimStack';
import { useSession } from '../../engine/session';
import { useCad } from './session';
import { fillKind, withFillKind, withFillUnits, type DrawFill } from './drawFill';

export function DrawFillBar() {
  const fill = useCad((s) => s.fill);
  const [patterns, setPatterns] = useState<PatternInfo[]>([]);
  const kind = fillKind(fill);
  useEffect(() => { if (kind === 'hatch' && !patterns.length) void query<PatternInfo[]>('hatch.list').then((r) => r && setPatterns(r)); }, [kind, patterns.length]);
  const set = (next: DrawFill | null) => useCad.setState({ fill: next });
  const patch = (p: Partial<DrawFill>) => fill && set({ ...fill, ...p });
  return (
    <span className="align-bar" data-testid="draw-fill-bar" title="The fill every new shape takes (an open polyline's closes back to its start)">
      <span className="muted small">Fill</span>
      <select className="cell" data-field="draw-fill" value={kind} onChange={(e) => set(withFillKind(fill, e.target.value as 'none' | 'solid' | 'hatch'))}>
        <option value="none">none</option>
        <option value="solid">solid</option>
        <option value="hatch">hatch</option>
      </select>
      {kind === 'hatch' && fill && <>
        <select className="cell" data-field="draw-fill-pattern" value={fill.pattern} onChange={(e) => patch({ pattern: e.target.value })}>
          <PatternOptions patterns={patterns} skip={(p) => p.name.toUpperCase() === 'SOLID'} current={fill.pattern} />
        </select>
        <select className="cell" data-field="draw-fill-units" value={fill.units ?? ''} title="Drafting: the same on paper at every scale. Real size: the real object's millimetres, so it follows the view's scale"
          onChange={(e) => {
            const own = (e.target.value || null) as HatchUnits | null;
            const info = patterns.find((p) => p.name === fill.pattern);
            const vs = viewScale(useSession.getState().nodes, useCad.getState().host?.viewId ?? null);
            set(withFillUnits(fill, own, effectiveUnits(fill.units ?? undefined, info), effectiveUnits(own ?? undefined, info), vs));
          }}>
          <option value="">Pattern's own</option>
          <option value="paper">{UNITS_LABEL.paper}</option>
          <option value="model">{UNITS_LABEL.model}</option>
        </select>
        <span title={scaleLabel(effectiveUnits(fill.units ?? undefined, patterns.find((p) => p.name === fill.pattern)))} data-field="draw-fill-scale"><NumberField value={fill.scale ?? 1} min={0.001} onCommit={(n) => { if (n != null && n > 0) patch({ scale: n }); }} /></span>
        <span title="Angle" data-field="draw-fill-angle"><NumberField value={fill.angle ?? 0} suffix="°" onCommit={(n) => { if (n != null) patch({ angle: n }); }} /></span>
      </>}
      {kind !== 'none' && fill && (fill.background
        ? <>
          <ColourField value={fill.background} onChange={(v) => patch({ background: v })} />
          <button type="button" className="icon mini" title={kind === 'solid' ? 'In the line\'s colour' : 'Transparent background'} aria-label={kind === 'solid' ? 'In the line\'s colour' : 'Transparent background'} onClick={() => patch({ background: null })}><X size={10} /></button>
        </>
        : <button type="button" className="cad-toggle" data-action="draw-fill-colour" title={kind === 'solid' ? 'A colour of its own (else the line\'s)' : 'An opaque background behind the hatch'}
          onClick={() => patch({ background: '#ffffff' })}>{kind === 'solid' ? 'Colour' : 'Mask'}</button>)}
    </span>
  );
}
