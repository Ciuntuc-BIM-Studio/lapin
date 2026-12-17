/**
 * Which layout parts are built (have a component in layoutParts.tsx), kept apart so the Classic menus can list them without
 * importing the file that draws them: layoutParts.tsx imports ClassicMenuBar.tsx, and a back import would be a cycle.
 * layoutParts.tsx checks at compile time that its components are exactly these.
 */

import { LAYOUT_PARTS, type LayoutPartDef } from '../app/layoutStyle';

export const BUILT_PART_IDS = ['infoBar', 'toolColumn', 'projectMap', 'classicMenus'] as const;

/** The parts built so far: those the Interface dialog offers. */
export const builtLayoutParts = (): LayoutPartDef[] => LAYOUT_PARTS.filter((p) => (BUILT_PART_IDS as readonly string[]).includes(p.id));
