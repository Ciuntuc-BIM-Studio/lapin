/**
 * The part's class in the Parts editor (docs/plan-parts-editor-window.md §4.4, stage P5: one editor, no templates): with nothing
 * selected, Properties chooses the part's IFC class and predefined type (`studio.setPartClass`, one undo step each) and shows its
 * category, which follows the class (`studio.partClass`). A class whose elements stand in a host (a door, a window, a wall-hung
 * fixture) only says that hosted placing comes later (P5b, after docs/plan-hosting.md): the editor itself is the same for every class.
 */

import { IFC_CLASSES } from './families/familyModel';

/** What `studio.partClass` answers. */
export interface PartClassInfo { id: string; ifcClass: string; predefinedType: string | null; predefinedTypes: string[]; category: string }

/** The classes a door or a window is: placed in a wall. */
export const HOSTED_CLASSES: readonly string[] = ['IfcDoor', 'IfcWindow'];
/** Classes often hung on a wall or a ceiling (a basin, a lamp, an outlet, a grille, a sunshade). */
export const MAY_HANG_CLASSES: readonly string[] = ['IfcSanitaryTerminal', 'IfcLightFixture', 'IfcOutlet', 'IfcSwitchingDevice', 'IfcAirTerminal', 'IfcShadingDevice'];

/** Whether the class needs a host (`needs`), often has one (`may`), or stands free (null): what the Properties note says. */
export function hostNote(ifcClass: string): 'needs' | 'may' | null {
  if (HOSTED_CLASSES.includes(ifcClass)) return 'needs';
  if (MAY_HANG_CLASSES.includes(ifcClass)) return 'may';
  return null;
}

/** The note's sentence. */
export const HOST_NOTE: Record<'needs' | 'may', string> = {
  needs: 'A door or a window sits in a wall: placing it in a host comes in a later stage. For now it is placed free.',
  may: 'Hung on a wall or a ceiling? Placing it on a host comes in a later stage. For now it is placed free.',
};

/** The classes offered: the part's own first when the list lacks it. */
export const classChoices = (now: string): string[] => [...new Set([now, ...IFC_CLASSES])];

/** The predefined types offered: none when the class has none; the part's own kept in the list when the class's list lacks it. */
export const predefinedChoices = (info: Pick<PartClassInfo, 'predefinedType' | 'predefinedTypes'>): string[] =>
  info.predefinedType && !info.predefinedTypes.includes(info.predefinedType) ? [info.predefinedType, ...info.predefinedTypes] : info.predefinedTypes;

/** `studio.setPartClass`'s arguments: the class, or the predefined type (empty: none). */
export function setClassArgs(id: string, change: { ifcClass: string } | { predefinedType: string }): Record<string, unknown> {
  if ('ifcClass' in change) return { id, ifcClass: change.ifcClass };
  return { id, predefinedType: change.predefinedType || null };
}

