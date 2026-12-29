/**
 * A wall or floor of no type in Properties (forum chat, Akani 18.12.2026, reminded 26.12): its type picker offers No type, which
 * makes it one keeping its build-up (architecture.setNoType); of no type, its core's material is picked here and its thickness
 * typed in its Thickness field, each changing it alone (architecture.setOwnLayers), and Make a type from this makes a type of
 * its build-up and gives it to it (architecture.makeTypeFrom). Picking a type again makes it a typed one.
 */

import { Plus } from 'lucide-react';
import { execute, useSession } from '../../engine/session';
import type { Layer } from '../../engine/model';
import type { NodeDto } from '../../engine/protocol';
import { NO_TYPE } from '../../app/noType';
import { sameKind } from '../../shell/params';

export const NO_TYPE_TIP = 'No type: this element keeps its build-up as its own, its thickness and material changed here on it alone; pick a type to give it one again.';
export const OWN_THICKNESS_TIP = 'Of no type, its thickness is its own: a new one resizes its core (its other layers kept), on the selected elements alone.';
export const OWN_MATERIAL_TIP = 'Of no type, its core\'s material is its own: changed on the selected elements alone.';
export const MAKE_TYPE_TIP = 'Make a type from this: a new type with its build-up, given to it';

/** What the type picker's value is for an element: its type's id, else No type. */
export const pickedType = (type: NodeDto | null | undefined): string => type?.id ?? NO_TYPE;

/** A type picked for the selected walls or floors: No type, or a type through the class's own command. */
export function pickType(node: NodeDto, value: string, setTypeCommand: string): void {
  if (value === NO_TYPE) void execute('architecture.setNoType', { ids: sameKind(node) });
  else if (value) void execute(setTypeCommand, { ids: sameKind(node), typeId: value });
}

/** The layer an untyped element's material is its core's: the core, else the thickest. */
export const coreOf = (layers: Layer[]): Layer | null =>
  layers.length ? layers.find((l) => l.core) ?? layers.reduce((a, b) => (b.thickness > a.thickness ? b : a)) : null;

/** Its core's material, picked from the project's materials. */
export function OwnMaterialSelect({ node, layers, className }: { node: NodeDto; layers: Layer[]; className?: string }) {
  const nodes = useSession((s) => s.nodes);
  const core = coreOf(layers);
  const materials = [...nodes.values()].filter((n) => n.type === 'IfcMaterial').sort((a, b) => a.name.localeCompare(b.name));
  return (
    <select className={className} value={core?.material ?? ''} disabled={!node.editable} title={OWN_MATERIAL_TIP} data-testid="own-material"
      onChange={(e) => void execute('architecture.setOwnLayers', { ids: sameKind(node), material: e.target.value })}>
      {!core && <option value="">—</option>}
      {materials.map((m) => <option key={m.id} value={m.id} data-no-i18n>{m.name}</option>)}
    </select>
  );
}

/** Make a type from this: a type of its build-up, given to it. */
export function MakeTypeButton({ node }: { node: NodeDto }) {
  return (
    <button type="button" className="icon" data-action="make-type-from" title={MAKE_TYPE_TIP} aria-label={MAKE_TYPE_TIP} disabled={!node.editable}
      onClick={() => void execute('architecture.makeTypeFrom', { id: node.id })}><Plus size={14} /></button>
  );
}
