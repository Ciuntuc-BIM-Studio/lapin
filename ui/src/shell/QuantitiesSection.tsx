/**
 * What the selected element measures, as the engine works it out from its
 * geometry: the element's own set, then each part's (a zone, a finish layer),
 * with blocks, mortar, concrete and steel where they apply.
 */

import { useEffect, useState } from 'react';
import { engine, useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
import { areaText, areaUnit, lengthText, plainAreaText, useStandards, volumeText, volumeUnit } from '../engine/unitsStore';

export interface Quantity { name: string; value: number; kind: string; label?: string | null; unit: string }
interface QuantitySet { name: string; quantities: Quantity[]; part?: string | null; partName?: string | null; material?: string | null }

const SHOWN = new Set(['Length', 'Height', 'Width', 'NetSideArea', 'NetVolume', 'BlockCount', 'MortarVolume', 'ReinforcementWeight', 'CrossSectionArea', 'NetFloorArea', 'GrossPerimeter',
  // A terrain's earthworks: its cut and its fill beside the net, and each platform's (filming the terrain tutorial, 19.11.2026).
  'CutVolume', 'FillVolume']);

/** The kinds of element whose every quantity is shown, not only the usual few: an excavation's cut loose, what the foundations take, the backfill, the spoil, its depth and areas (decision 5308). */
const ALL_SHOWN = new Set(['LapinExcavation']);

/** Earthwork rows, whose Cut and Fill are the ground's (dug, brought in), not a section's cut or a hatch's fill. */
const EARTHWORK = new Set(['CutVolume', 'FillVolume']);

/**
 * A space's measures shown beside the one they pair with, when they differ (forum topic 82): the gross floor area (to the
 * walls) beside the net (to the finishes, columns out), the net perimeter beside the perimeter, the finished ceiling's height
 * beside the room's.
 */
const WHEN_DIFFERENT: Record<string, string> = { GrossFloorArea: 'NetFloorArea', NetPerimeter: 'GrossPerimeter', FinishCeilingHeight: 'Height' };

export const shown = (q: Quantity, all: Quantity[], type?: string) => {
  if (SHOWN.has(q.name) || (type != null && ALL_SHOWN.has(type))) return true;
  const other = WHEN_DIFFERENT[q.name] && all.find((x) => x.name === WHEN_DIFFERENT[q.name]);
  return !!other && Math.abs(other.value - q.value) > 1e-6;
};

/** A space's floor areas, shown to the project's area rounding (decision 471); other areas are material quantities, kept to the millimetre. */
const SPACE_AREAS = new Set(['NetFloorArea', 'GrossFloorArea']);

/** Other areas and volumes in the project's units (in-app report #229, decision 1131): a metric project's as before (m², m³ to the millimetre), ft², ft³ or yd³ otherwise. */
const format = (q: Quantity) => q.kind === 'COUNT' ? `${Math.round(q.value)} ${q.unit}` : q.kind === 'LENGTH' ? lengthText(q.value)
  : q.kind === 'AREA' && SPACE_AREAS.has(q.name) ? areaText(q.value)
  : q.kind === 'AREA' && areaUnit() !== 'm2' ? plainAreaText(q.value, areaUnit(), 3)
  : q.kind === 'VOLUME' && volumeUnit() !== 'm3' ? volumeText(q.value)
  : `${q.value.toFixed(q.kind === 'WEIGHT' ? 1 : 3)} ${q.unit}`;

export function QuantitiesSection({ node }: { node: NodeDto }) {
  const version = useSession((s) => s.version);
  useStandards((s) => s.units);
  useStandards((s) => s.areaRounding);
  useStandards((s) => s.areaUnit);
  useStandards((s) => s.volumeUnit);
  const [sets, setSets] = useState<QuantitySet[]>([]);
  useEffect(() => {
    let live = true;
    engine.call<QuantitySet[]>('quantities.of', { id: node.id }).then((r) => { if (live) setSets(r ?? []); }).catch(() => live && setSets([]));
    return () => { live = false; };
  }, [node.id, version]);
  // A set with nothing shown (a subregion's plan area alone) is left out, heading and all.
  const visible = sets.map((s, i) => ({ s, i, rows: s.quantities.filter((q) => shown(q, s.quantities, node.type)) })).filter(({ rows }) => rows.length > 0);
  if (visible.length === 0) return null;
  return (
    <section className="sect">
      <h3 className="eyebrow">Quantities</h3>
      {visible.map(({ s, i, rows }) => (
        <div key={`${s.name}:${s.part ?? i}`} className="qset">
          <div className="qset-head">{s.partName ?? 'Element'}<span className="muted small"> · {s.name}</span></div>
          <dl className="fields">
            {rows.map((q) => (
              <span key={q.name} className="qrow"><dt data-i18n-ctx={EARTHWORK.has(q.name) ? 'earthwork' : undefined}>{q.label ?? q.name}</dt><dd className="num">{format(q)}</dd></span>
            ))}
          </dl>
        </div>
      ))}
    </section>
  );
}
