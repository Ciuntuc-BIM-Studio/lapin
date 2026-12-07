/**
 * 3D to BIM (docs/plan-bimify.md, decision 1193; in-app idea #232): what the Classify and convert dialog shows and sends. The
 * engine reads each solid's shape (`studio.classify`); the user confirms or changes each class, ticks which become native, and
 * `studio.bimify` classes them all and makes native what fits, in one undo step.
 */

/** One row of the engine's survey (`studio.classify`). */
export interface ClassifyItem {
  id: string;
  name: string;
  /** A group or a component selected is one unit (decision 1203): classed as one element, never made native. */
  kind: 'solid' | 'reference' | 'group' | 'component';
  current: string;
  class: string;
  suggested: string;
  predefinedType?: string | null;
  confidence: number;
  shape: 'plate' | 'bar' | 'block';
  stands: '' | 'standing' | 'lying' | 'leaning' | 'upright' | 'level';
  classed: boolean;
  thickness?: number | null;
  lengths?: [number, number] | null;
  fill?: number | null;
  convertible: boolean;
  why?: string | null;
  /** A group's or a component's: how many elements it holds. */
  members?: number;
  /** A standing plate inside a wall (decision 1401): read as a door or a window. */
  inWall?: boolean;
}

export interface ClassifySurvey { items: ClassifyItem[]; skipped: Record<string, number>; native: string[] }

/** What the user chose for a row: in or out, its class, and whether to try it as a native element. */
export interface Choice { on: boolean; cls: string; native: boolean }

/** Below this confidence a row starts unticked: the user looks at it first. */
export const SURE = 0.6;

/** The shape as the dialog names it (an English phrase, translated by the interface); a group's as one, a block of several pieces. */
export function shapeLabel(item: Pick<ClassifyItem, 'shape' | 'stands' | 'classed'> & { kind?: ClassifyItem['kind']; inWall?: boolean }): string {
  if (item.inWall) return 'Plate in a wall';
  if ((item.kind === 'group' || item.kind === 'component') && item.shape === 'block') return item.kind === 'component' ? 'Component of several pieces' : 'Group of several pieces';
  if (item.shape === 'plate') return item.stands === 'standing' ? 'Standing plate' : item.stands === 'lying' ? 'Lying plate' : 'Leaning plate';
  if (item.shape === 'bar') return item.stands === 'upright' ? 'Upright bar' : item.stands === 'level' ? 'Level bar' : 'Leaning bar';
  return 'Block';
}

/** Whether a class can be made native from a free solid (the engine's list: walls, slabs, roofs, columns, beams, doors and windows in their walls). */
export function canBeNative(item: ClassifyItem, cls: string, native: string[]): boolean {
  return item.convertible && native.includes(cls);
}

/** The first choices: each row ticked when it is classed already or the shape is sure enough, native where it can be. */
export function initialChoices(survey: ClassifySurvey): Record<string, Choice> {
  const out: Record<string, Choice> = {};
  for (const item of survey.items) {
    const on = item.classed || (item.class !== 'IfcBuildingElementProxy' && item.confidence >= SURE);
    out[item.id] = { on, cls: item.class, native: canBeNative(item, item.class, survey.native) };
  }
  return out;
}

/** The command's arguments: the ticked rows with their classes, each tried as native when ticked so and its class can be. */
export function bimifyRequest(survey: ClassifySurvey, choices: Record<string, Choice>): { items: { id: string; class: string; native: boolean }[]; convert: boolean } | null {
  const rows = survey.items.filter((i) => choices[i.id]?.on);
  if (!rows.length) return null;
  const items = rows.map((i) => ({ id: i.id, class: choices[i.id].cls, native: choices[i.id].native && canBeNative(i, choices[i.id].cls, survey.native) }));
  return { items, convert: items.some((i) => i.native) };
}

/** A Studio solid's Furniture (IfcFurnishingElement) is IFC4's IfcFurniture for a group or a component, as the engine keeps it. */
export function classOptions<T extends { class: string; label: string }>(item: Pick<ClassifyItem, 'kind'>, classes: T[]): { class: string; label: string }[] {
  if (item.kind !== 'group' && item.kind !== 'component') return classes;
  return classes.map((c) => (c.class === 'IfcFurnishingElement' ? { class: 'IfcFurniture', label: c.label } : c));
}

/** The class without IFC's prefix, for a compact cell (IfcWall → Wall). */
export function shortClass(cls: string): string {
  return cls.startsWith('Ifc') ? cls.slice(3) : cls;
}
