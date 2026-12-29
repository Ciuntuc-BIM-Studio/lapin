/**
 * The building summary as the interface reads it (architecture.buildingSummary; docs/plan-building-summary.md, decision 5011):
 * its figures with how each was measured, its storeys and its settings, read again whenever the model changes.
 */

import { useEffect, useState } from 'react';
import { query, useSession } from '../../engine/session';

export type FigureUnit = 'm2' | 'm3' | 'm' | 'count' | 'ratio' | 'deg';
export interface BuildingFigure {
  key: string; label: string; unit: FigureUnit; mark: string; text: string;
  value: number | null; measured: number | null; typed: boolean; canType: boolean;
  how: string; out?: string[] | null; in?: string[] | null;
}
export interface BuildingSummarySettings {
  switches: Record<string, boolean>;
  footprintFrom: 'projection' | 'scheme';
  reference: number; referenceDoor: string | null;
  heightTo: 'ridge' | 'cornice' | 'parapet';
  notUsable: string[];
  site: { area?: number | null; parcel?: string | null } | null;
}
export interface BuildingSummary {
  settings: BuildingSummarySettings;
  switches: { key: string; label: string; default: boolean }[];
  figures: BuildingFigure[];
  storeys: { id: string; name: string; elevation: number; height: number; below: boolean; attic: boolean; garage: boolean; gross: number; counted: boolean; usable: number }[];
  doors: { id: string; name: string }[];
  parcels: { id: string; name: string; area: number }[];
}

/** The summary, read again whenever the model changes. */
export function useBuildingSummary(): BuildingSummary | null {
  const nodes = useSession((s) => s.nodes);
  const [s, setS] = useState<BuildingSummary | null>(null);
  useEffect(() => {
    let live = true;
    void query<BuildingSummary>('architecture.buildingSummary', {}).then((r) => { if (live && r) setS(r); });
    return () => { live = false; };
  }, [nodes]);
  return s;
}

/** A figure's value as a number field shows it: a count whole, a ratio to three decimals, an angle to one, the rest to two. */
export function figureInput(f: Pick<BuildingFigure, 'unit'>, v: number | null): number | null {
  if (v == null || !Number.isFinite(v)) return null;
  const places = f.unit === 'count' ? 0 : f.unit === 'ratio' ? 3 : f.unit === 'deg' ? 1 : 2;
  const k = 10 ** places;
  return Math.round(v * k) / k;
}

/** What typing <v> in a figure's field sends: the value (a count rounded to a whole), or null to measure it again. */
export function typedValue(f: Pick<BuildingFigure, 'unit'>, v: number | null): number | null {
  if (v == null || !Number.isFinite(v)) return null;
  return f.unit === 'count' ? Math.round(v) : v;
}
