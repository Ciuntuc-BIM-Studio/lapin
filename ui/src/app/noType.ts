/**
 * No type for walls and floors (forum chat, Akani 18.12.2026): the Wall and Floor tools' type pickers offer "No type" beside the
 * project's types, kept in the tool's own field (wallTypeId, slabTypeId) as NO_TYPE. A wall or floor drawn so has one layer of
 * its own, of the thickness and material chosen here (the engine's `noType` on architecture.addWall / addSlab); its thickness and
 * material are then changed in Properties on it alone (architecture.setOwnLayers).
 */

import { create } from 'zustand';

/** The tool field's value for "No type": never a node's id, so it stays while the model changes. */
export const NO_TYPE = '(no type)';

export type NoTypeKind = 'wall' | 'slab';

/** What a wall or floor drawn of no type is made of: its thickness (m) and its material's name ('' the engine's default). */
export interface NoTypeLayer { thickness: number; material: string }

export const NO_TYPE_DEFAULTS: Record<NoTypeKind, NoTypeLayer> = { wall: { thickness: 0.25, material: '' }, slab: { thickness: 0.2, material: '' } };

export const useNoType = create<Record<NoTypeKind, NoTypeLayer>>(() => ({ wall: { ...NO_TYPE_DEFAULTS.wall }, slab: { ...NO_TYPE_DEFAULTS.slab } }));

export const setNoTypeLayer = (kind: NoTypeKind, patch: Partial<NoTypeLayer>) => useNoType.setState((s) => ({ [kind]: { ...s[kind], ...patch } }));

/** A tool's type choice as a type's id: null for No type (and for none chosen). */
export const typeIdOf = (chosen: string | null | undefined): string | null => (chosen && chosen !== NO_TYPE ? chosen : null);

/**
 * The arguments a placing command takes for the tool's type choice: its type's id, `noType` with the layer chosen here for
 * No type, nothing when none is chosen (the project's type for new elements).
 */
export function typeArgs(chosen: string | null | undefined, kind: NoTypeKind): Record<string, unknown> {
  if (chosen === NO_TYPE) {
    const { thickness, material } = useNoType.getState()[kind];
    return { noType: true, thickness, ...(material ? { material } : {}) };
  }
  return chosen ? { typeId: chosen } : {};
}
