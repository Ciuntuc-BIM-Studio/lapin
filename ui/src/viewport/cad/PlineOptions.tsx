/**
 * The command bar's options while PLINE runs (forum topic 344, decision 998, stage 2): Line or Arc for the next side, as the
 * typed L and A do. A click answers the running step through its keyword, so the prompt says the new mode. In arc mode the
 * arc's other options follow (stage 4): Angle, Direction, Second point, Radius, Centre, as the typed A, D, S, R and CE.
 * The same list is PLINE's in the methods palette (decision 1021).
 */

import { MoveUpRight } from 'lucide-react';
import { findCommand, submit, useCad } from './session';
import { t } from '../../i18n';
import type { DrawMethod, DrawMethods, MethodState } from '../../platform/drawMethods';
import { AngleIcon, MethodArc3ptIcon, MethodArcCentreIcon, MethodArcTangentIcon, MethodLineIcon, RadiusIcon } from '../../icons';

/** Line or Arc for the next side; the ids are the method ids (the keys are L and A). */
const SIDES: readonly DrawMethod[] = [
  { id: 'line', label: 'Line', hint: 'Straight sides: each point ends a line', icon: MethodLineIcon, key: 'L' },
  { id: 'arc', label: 'Arc', hint: 'Arc sides: each point ends an arc tangent to the side before', icon: MethodArcTangentIcon, key: 'A' },
];

/** The arc's other options while in arc mode; the ids are the keywords typed. */
const ARC_OPTIONS: readonly DrawMethod[] = [
  { id: 'A', label: 'Angle', hint: 'An included angle, then the end', icon: AngleIcon, key: 'A' },
  { id: 'D', label: 'Direction', hint: 'The direction the arc leaves in, then the end', icon: MoveUpRight, key: 'D' },
  { id: 'S', label: 'Second point', hint: 'A point the arc goes through, then the end', icon: MethodArc3ptIcon, key: 'S' },
  { id: 'R', label: 'Radius', hint: 'A radius, then the end', icon: RadiusIcon, key: 'R' },
  { id: 'CE', label: 'Centre', hint: 'A centre, then the end', icon: MethodArcCentreIcon, key: 'CE' },
];

const state = (arc: boolean): MethodState => ({ items: arc ? [...SIDES, ...ARC_OPTIONS] : SIDES, on: [arc ? 'arc' : 'line'] });

/** PLINE's methods: each answers the running step through its keyword, as typing it does. */
export const plineMethods: DrawMethods = {
  use: () => state(useCad((s) => s.plineArc)),
  get: () => state(useCad.getState().plineArc),
  choose: (id) => {
    const { plineArc: arc, step } = useCad.getState();
    // Line and Arc switch the sides (nothing when already so: in arc mode A is the arc's Angle).
    const k = id === 'line' ? (arc ? 'L' : null) : id === 'arc' ? (arc ? null : 'A') : arc ? id : null;
    if (k && step?.keywords?.[k]) void submit(k);
  },
};

export function PlineOptions() {
  const arc = useCad((s) => s.plineArc);
  const step = useCad((s) => s.step);
  return (
    <span className="align-bar" data-testid="pline-bar">
      {SIDES.map((m) => {
        const on = (m.id === 'arc') === arc;
        return (
          <button key={m.id} type="button" className={`cad-toggle${on ? ' on' : ''}`} data-action={`pline-${m.id}`} aria-pressed={on}
            title={`${m.hint} (${m.key})`} onClick={() => plineMethods.choose(m.id)}>{m.label}</button>
        );
      })}
      {arc && ARC_OPTIONS.map((o) => (
        <button key={o.id} type="button" className="cad-toggle" data-action={`pline-${o.label.toLowerCase().replace(' ', '-')}`}
          title={t(`${o.hint} (${o.key})`)} disabled={!step?.keywords?.[o.id]} onClick={() => plineMethods.choose(o.id)}>{t(o.label)}</button>
      ))}
    </span>
  );
}

const def = findCommand('PLINE');
if (def) { def.options = PlineOptions; def.methods = plineMethods; }
