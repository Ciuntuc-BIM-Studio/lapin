/**
 * What the garden module keeps while the app is open: the crop each tool sows next (a bed's, a row's, a plot's), the greenhouse
 * type the Greenhouse tool draws and the one the configurator opens on, and the project's crop and greenhouse type libraries as
 * the engine last sent them, asked again whenever the model changes.
 */

import { useEffect, useState } from 'react';
import { create } from 'zustand';
import { engine, query, useSession } from '../../engine/session';
import type { Crop } from './garden';
import type { GreenhouseType } from './greenhouse';

export interface GardenTools { bed: string; row: string; plot: string; planted: string }

export const useGarden = create<GardenTools>(() => ({ bed: 'lettuce', row: 'tomato', plot: 'maize', planted: '' }));

/** The greenhouse type the tool draws, and the one the configurator shows first (null: the tool's). */
export const useGreenhouseTool = create<{ type: string; open: string | null }>(() => ({ type: 'tunnel-6', open: null }));

/** The project's crop library (garden.crops), and where Lapin's values come from; asked again as the model changes. */
export function useCrops(): { crops: Crop[]; source: string } {
  const version = useSession((s) => s.version);
  const [lib, setLib] = useState<{ crops: Crop[]; source: string }>({ crops: [], source: '' });
  useEffect(() => {
    let live = true;
    void query<{ crops: Crop[]; source: string }>('garden.crops').then((r) => { if (live && r) setLib({ crops: r.crops ?? [], source: r.source ?? '' }); });
    return () => { live = false; };
  }, [version]);
  return lib;
}

/** The project's greenhouse type library (garden.greenhouseTypes), and where Lapin's values come from; asked again as the model changes. */
export function useGreenhouseTypes(): { types: GreenhouseType[]; source: string } {
  const version = useSession((s) => s.version);
  const [lib, setLib] = useState<{ types: GreenhouseType[]; source: string }>({ types: [], source: '' });
  useEffect(() => {
    let live = true;
    void query<{ types: GreenhouseType[]; source: string }>('garden.greenhouseTypes').then((r) => { if (live && r) setLib({ types: r.types ?? [], source: r.source ?? '' }); });
    return () => { live = false; };
  }, [version]);
  return lib;
}

/** One call to the engine as the app makes it, its failure thrown with the engine's reason (a library file refused). */
export function call<T = unknown>(method: string, params: Record<string, unknown> = {}): Promise<T> {
  return engine.call<T>(method, params);
}
