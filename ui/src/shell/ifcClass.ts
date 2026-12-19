/**
 * The IFC class an element or a type is written as, when its module lets the user choose it (forum topic 451, Mike's point 1: MEP
 * devices, boxes, runs, carriers and their types): what the engine's `element.ifcClass` says, and the arguments of
 * `element.setIfcClass` a choice in the Properties panel's IFC group sends. The element keeps its own class and GlobalId; only
 * the IFC export writes the class chosen.
 */

export interface IfcClassOffer { class: string; hasPredefined: boolean; predefined: string[] }

export interface IfcClassInfo {
  native: string;
  isType: boolean;
  classes: IfcClassOffer[];
  own: { class?: string | null; predefinedType?: string | null; objectType?: string | null } | null;
  effective: { class: string; predefinedType?: string | null; objectType?: string | null };
  type?: { id: string; name: string; class: string };
}

/** The predefined types offered for a class: IFC's own, then USERDEFINED and NOTDEFINED; none when the class has no predefined type. */
export function predefinedOptions(info: IfcClassInfo, cls: string): string[] {
  const offer = info.classes.find((c) => c.class === cls);
  if (offer && !offer.hasPredefined) return [];
  return [...(offer?.predefined ?? []), 'USERDEFINED', 'NOTDEFINED'];
}

/** Whether the class is the element's to choose (a typed element takes its type's, changed on the type). */
export function classIsOwn(info: IfcClassInfo): boolean {
  return info.isType || !info.type;
}

/**
 * The arguments of `element.setIfcClass` for a class picked: the class (back to its own: both empty), and its predefined type kept when the
 * new class has it, else NOTDEFINED (empty for a class without predefined types), so the element is never left with a type its class
 * lacks; the user then picks the one it is.
 */
export function classChange(info: IfcClassInfo, cls: string): { class: string; predefinedType: string } {
  // Back to its own class: its own predefined type too.
  if (cls === info.native) return { class: '', predefinedType: '' };
  const options = predefinedOptions(info, cls);
  const now = info.effective.predefinedType ?? '';
  const keep = now && now !== 'USERDEFINED' && options.includes(now) ? now : options.length ? 'NOTDEFINED' : '';
  return { class: cls, predefinedType: keep };
}

/** Whether the element differs from what it is by itself (a reset button then shows). */
export function isChosen(info: IfcClassInfo): boolean {
  return !!(info.own && (info.own.class || info.own.predefinedType || info.own.objectType));
}
