/** What a floor is in IFC (issue #187, decision 1126): IfcSlabTypeEnum's values a floor type and a floor may say (the engine's Slabs.Kinds). */

export const SLAB_KINDS: { value: string; label: string }[] = [
  { value: 'FLOOR', label: 'Floor (FLOOR)' },
  { value: 'BASESLAB', label: 'Ground floor slab (BASESLAB)' },
  { value: 'ROOF', label: 'Roof slab (ROOF)' },
  { value: 'LANDING', label: 'Landing (LANDING)' },
];

export const SLAB_KIND_TIP = 'What the floors are in IFC: the PredefinedType of IfcSlab and IfcSlabType. A ground floor slab is written BASESLAB, which programs such as CYPECAD MEP take as a slab on the ground';

/** A type's or floor's kind as one of SLAB_KINDS (FLOOR when it says none of them). */
export function slabKindOf(predefined: unknown): string {
  return typeof predefined === 'string' && SLAB_KINDS.some((k) => k.value === predefined) ? predefined : 'FLOOR';
}

/** The label of a kind. */
export const slabKindLabel = (kind: string): string => SLAB_KINDS.find((k) => k.value === kind)?.label ?? kind;
