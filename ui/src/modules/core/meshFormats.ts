/**
 * The formats of File → Export 3D… (docs/plan-render-bridge.md R4): the engine's `mesh.formats`, Lapin's own and those an
 * extension registered (MeshExportHooks), with the options each honours. Lapin's own keep this dialog's order and labels;
 * the exchange formats (Fragments, BOS) stay in Export IFC, Fragments or BOS; a registered one comes after, under its name.
 * An engine without `mesh.formats` (an older one) gives Lapin's own list as it was.
 */

import { useEffect, useState } from 'react';

/** An option a format may honour: the protocol's names. */
export type MeshOption = 'lights' | 'cameras' | 'sun' | 'edges' | 'textures' | 'pointClouds';

/** A format as the engine lists it (`mesh.formats`). */
export interface MeshFormatDto {
  id: string;
  name: string;
  extensions: string[];
  binary: boolean;
  options: MeshOption[];
  builtIn: boolean;
  /** The module (an extension's) that registered it. */
  from?: string;
}

/** A format as the dialog offers it: its label and the file's extension. */
export interface MeshFormatChoice {
  id: string;
  label: string;
  ext: string;
  options: MeshOption[];
  builtIn: boolean;
}

const GLTF: MeshOption[] = ['lights', 'cameras', 'sun', 'edges', 'textures', 'pointClouds'];

/** Lapin's own, in the dialog's order with its labels: what an engine without `mesh.formats` offers. */
export const BUILT_IN_FORMATS: MeshFormatChoice[] = [
  { id: 'glb', label: 'GLB: glTF in one binary file (Blender, three.js, viewers)', ext: 'glb', options: GLTF, builtIn: true },
  { id: 'gltf', label: 'glTF: the same as text, its data inside', ext: 'gltf', options: GLTF, builtIn: true },
  { id: 'usdz', label: 'USDZ: OpenUSD packed (AR Quick Look, Omniverse, USD tools)', ext: 'usdz', options: ['edges', 'textures'], builtIn: true },
  { id: 'usda', label: 'USDA: OpenUSD as text', ext: 'usda', options: ['edges'], builtIn: true },
  { id: 'dae', label: 'DAE: COLLADA 1.4.1 (SketchUp, Rhino, 3ds Max, Blender)', ext: 'dae', options: ['edges'], builtIn: true },
  { id: 'obj', label: 'OBJ + MTL in a .zip (Twinmotion, Lumion, 3ds Max, any renderer)', ext: 'zip', options: ['textures'], builtIn: true },
];

/** The dialog's list from the engine's: Lapin's own as above (the options as the engine says), then the registered ones. */
export function meshFormatChoices(list: MeshFormatDto[] | null | undefined): MeshFormatChoice[] {
  if (!Array.isArray(list)) return BUILT_IN_FORMATS;
  const byId = new Map(list.map((f) => [f.id, f]));
  const own = BUILT_IN_FORMATS.map((b) => {
    const f = byId.get(b.id);
    return f && Array.isArray(f.options) ? { ...b, options: f.options } : b;
  });
  const added = list
    .filter((f) => !f.builtIn && typeof f.id === 'string' && !BUILT_IN_FORMATS.some((b) => b.id === f.id))
    .map((f): MeshFormatChoice => {
      const ext = f.extensions?.[0] ?? f.id;
      return { id: f.id, label: `${f.name || f.id} (.${ext})`, ext, options: Array.isArray(f.options) ? f.options : [], builtIn: false };
    });
  return [...own, ...added];
}

/** The engine's formats, asked once: Lapin's own until it answers, and if it cannot. */
export async function loadMeshFormats(call: (method: string) => Promise<unknown>): Promise<MeshFormatChoice[]> {
  try {
    return meshFormatChoices((await call('mesh.formats')) as MeshFormatDto[]);
  } catch {
    return BUILT_IN_FORMATS;
  }
}

/** The dialog's formats: Lapin's own at once, the engine's list when it comes. */
export function useMeshFormats(call: (method: string) => Promise<unknown>): MeshFormatChoice[] {
  const [formats, setFormats] = useState(BUILT_IN_FORMATS);
  useEffect(() => {
    let live = true;
    void loadMeshFormats(call).then((f) => { if (live) setFormats(f); });
    return () => { live = false; };
  }, [call]);
  return formats;
}

/** Whether a format honours an option. */
export const honours = (formats: MeshFormatChoice[], id: string, option: MeshOption): boolean =>
  formats.find((f) => f.id === id)?.options.includes(option) ?? false;
