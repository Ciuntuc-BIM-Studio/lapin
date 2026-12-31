/**
 * "★ Use for new" (audit 24.12.2026 P13): the small button beside a type or style list in Tool Properties, the Info bar and a
 * command's bar. Pressed, the choice shown becomes the project's default for new elements (saved with the project, one undo
 * step); lit, it already is, and pressed again it goes back to the built-in default.
 */

import { Star } from 'lucide-react';
import { setToolDefault, setToolDefaults, useToolDefault } from '../app/toolDefaults';

export interface UseForNewProps {
  /** The default's key (`type:IfcWallType`, `dimStyle`…). */
  field: string;
  /** The choice shown now; null: nothing to keep (the button is off). */
  value: string | null;
  /** More keys set with it, in the same step (a sheet's orientation with its paper). */
  with?: Record<string, string | null>;
  /** What new elements take when the project keeps none (the Wall tool's right, Standard): shown lit, as it is used for new. */
  builtin?: string | null;
  /** Only the star (a command's bar); else the star and its words. */
  compact?: boolean;
  testId?: string;
}

/** Whether the choice shown is the project's default already. */
export const usedForNew = (current: string | null, value: string | null, builtin: string | null = null): boolean => value != null && (current ?? builtin) === value;

/**
 * What a press does, given the project's default now: the choice shown kept (with the keys that go with it), or, when it is kept
 * already, taken off (the built-in default again); nothing when the choice shown is the built-in one and nothing is kept.
 */
export function pressUseForNew(p: Pick<UseForNewProps, 'field' | 'value' | 'with' | 'builtin'>, current: string | null): Promise<unknown> | null {
  const { field, value, with: more, builtin = null } = p;
  const on = usedForNew(current, value, builtin);
  if (on && current == null) return null;
  if (on) return more ? setToolDefaults({ [field]: null, ...Object.fromEntries(Object.keys(more).map((k) => [k, null])) }) : setToolDefault(field, null);
  if (value == null) return null;
  return more ? setToolDefaults({ [field]: value, ...more }) : setToolDefault(field, value);
}

export function UseForNew({ field, value, with: more, builtin = null, compact, testId }: UseForNewProps) {
  const current = useToolDefault(field);
  const on = usedForNew(current, value, builtin);
  // Lit on the built-in default with none kept: nothing to take off.
  const idle = on && current == null;
  const title = idle ? 'Used for new elements: the built-in default' : on ? 'Used for new elements. Click to go back to the built-in default' : 'Use for new: new elements take this, kept with the project';
  const press = () => { void pressUseForNew({ field, value, with: more, builtin }, current); };
  return (
    <button type="button" className={`${compact ? 'cad-toggle' : 'btn mini'} use-for-new${on ? ' on' : ''}`} data-action="use-for-new" data-field={field}
      data-testid={testId} aria-pressed={on} disabled={value == null} title={title} aria-label={compact ? title : undefined} onClick={press}>
      <Star size={12} fill={on ? 'currentColor' : 'none'} aria-hidden="true" />{!compact && <span>{on ? 'Used for new' : 'Use for new'}</span>}
    </button>
  );
}
