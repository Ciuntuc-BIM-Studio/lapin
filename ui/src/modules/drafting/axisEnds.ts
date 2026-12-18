/**
 * An axis end dragged with Shift (forum topic 421 §5a): the ends of every axis of its family lined up with it move together,
 * by the same amount along their direction (`drafting.moveAxisEnds`, one undo step). With two or more axes of the grid
 * selected, only those (the dragged one always); else all of the family. Without Shift, the end alone (`drafting.updateAxis`).
 */

import type { Grip, GripStep, Vec2 } from '../../platform/module';

export const AXIS_END_TITLE = 'Drag this end · Shift-drag: every axis end lined up with it';

/** The axes of a grid among the ids selected (grid#tag). */
export function selectedTags(gridId: string, selected: readonly string[]): string[] {
  const prefix = `${gridId}#`;
  return selected.filter((id) => id.startsWith(prefix)).map((id) => id.slice(prefix.length));
}

/** The command a Shift-drag of an axis's end to a point sends. */
export function moveAxisEndsStep(gridId: string, tag: string, end: 'start' | 'end', to: Vec2, selected: readonly string[]): GripStep {
  const tags = selectedTags(gridId, selected);
  const only = tags.length >= 2 ? { tags: tags.includes(tag) ? tags : [...tags, tag] } : {};
  return { command: 'drafting.moveAxisEnds', args: { gridId, tag, end, to: [to.x, to.y], ...only } };
}

/** An axis's grips (`axisGrips`), its end grips taking Shift to move every end lined up with them. */
export function withEndsTogether(grips: Grip[], gridId: string, tag: string, selected: () => readonly string[]): Grip[] {
  return grips.map((g) => {
    if ((g.key !== 'start' && g.key !== 'end') || !g.step) return g;
    const own = g.step, end = g.key;
    return {
      ...g,
      title: AXIS_END_TITLE,
      step: (to, mods) => (mods?.shift ? moveAxisEndsStep(gridId, tag, end, to, selected()) : own(to, mods)),
    };
  });
}
