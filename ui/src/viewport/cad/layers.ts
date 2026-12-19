/**
 * The drafting layers, asked of the engine once per change of the model for
 * every component that shows them (the command lines, a shape's properties,
 * the Layers dialog), the latest answer kept.
 */

import { useEffect } from 'react';
import { create } from 'zustand';
import { query, useSession } from '../../engine/session';

export interface DraftLayer { name: string; color: string; weight: number; lineType: string; visible: boolean; locked: boolean; group?: string; /** Drawn in the view's halftone (LAYERVIS Greyed). */ greyed?: boolean }

/** A layer combination (forum topic 488, decision 3130): a named state of the layers' On and Lock. */
export interface LayerCombo { name: string; layers: Record<string, { visible: boolean; locked: boolean }> }
/** The project's combinations, and the one the layers match now (worked out by the engine on each ask). */
export interface LayerCombos { combos: LayerCombo[]; current: string | null }

const useDraftLayers = create<{ layers: DraftLayer[]; combos: LayerCombos }>(() => ({ layers: [], combos: { combos: [], current: null } }));

let users = 0;
let unsubscribe: (() => void) | null = null;
/** The model the last question was asked for: an answer for an older one is dropped. */
let askedFor: unknown = null;

function refresh(nodes: unknown): void {
  if (askedFor === nodes) return;
  askedFor = nodes;
  void query<DraftLayer[]>('drafting.layers').then((l) => { if (l && askedFor === nodes) useDraftLayers.setState({ layers: l }); });
  void query<LayerCombos>('drafting.layerCombos').then((c) => { if (c && askedFor === nodes) useDraftLayers.setState({ combos: { combos: c.combos ?? [], current: c.current ?? null } }); }).catch(() => undefined);
}

/** Asked again while any component uses the layers or their combinations. */
function useKeptFresh(): void {
  useEffect(() => {
    if (users++ === 0) {
      refresh(useSession.getState().nodes);
      unsubscribe = useSession.subscribe((s, prev) => { if (s.nodes !== prev.nodes) refresh(s.nodes); });
    }
    return () => {
      if (--users === 0) { unsubscribe?.(); unsubscribe = null; askedFor = null; }
    };
  }, []);
}

/** The project's drafting layers, kept up to date while any component uses them. */
export function useLayers(): DraftLayer[] {
  useKeptFresh();
  return useDraftLayers((s) => s.layers);
}

/** The project's layer combinations (decision 3130), kept up to date while any component uses them. */
export function useLayerCombos(): LayerCombos {
  useKeptFresh();
  return useDraftLayers((s) => s.combos);
}
