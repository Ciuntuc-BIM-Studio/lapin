/**
 * The command bar's options while RECTANGLE runs (forum topic 353, decision 1055): Corners (two opposite corners) or Rotated
 * (three clicks: the start, the direction and the first side's length, then the width), as the typed C and R do. The way chosen
 * is kept for the next rectangle. The same list is RECTANGLE's in the methods palette (decision 1021).
 */

import { RectangleHorizontal } from 'lucide-react';
import { findCommand, submit, useCad } from './session';
import { t } from '../../i18n';
import type { DrawMethod, DrawMethods, MethodState } from '../../platform/drawMethods';
import { MethodRotatedRectangleIcon } from '../../icons';

const WAYS: readonly DrawMethod[] = [
  { id: 'corners', label: 'Rectangle', hint: 'Two opposite corners', icon: RectangleHorizontal, key: 'C' },
  { id: 'rotated', label: 'Rotated rectangle', hint: 'The start, a point giving the direction and the first side, then the width', icon: MethodRotatedRectangleIcon, key: 'R' },
];

const state = (rotated: boolean): MethodState => ({ items: WAYS, on: [rotated ? 'rotated' : 'corners'] });

/** RECTANGLE's methods: before the first point, each answers the running step through its keyword; later it is kept for the next one. */
export const rectangleMethods: DrawMethods = {
  use: () => state(useCad((s) => s.rectRotated)),
  get: () => state(useCad.getState().rectRotated),
  choose: (id) => {
    const rotated = id === 'rotated';
    const { rectRotated, step } = useCad.getState();
    if (rotated === rectRotated) return;
    const k = rotated ? 'R' : 'C';
    if (step?.keywords?.[k]) void submit(k);
    else useCad.setState({ rectRotated: rotated });
  },
};

export function RectangleOptions() {
  const rotated = useCad((s) => s.rectRotated);
  return (
    <span className="align-bar" data-testid="rectangle-bar">
      {WAYS.map((m) => {
        const on = (m.id === 'rotated') === rotated;
        return (
          <button key={m.id} type="button" className={`cad-toggle${on ? ' on' : ''}`} data-action={`rect-${m.id}`} aria-pressed={on}
            title={`${t(m.hint)} (${m.key})`} onClick={() => rectangleMethods.choose(m.id)}>{t(m.label)}</button>
        );
      })}
    </span>
  );
}

const def = findCommand('RECTANGLE');
if (def) { def.options = RectangleOptions; def.methods = rectangleMethods; }
