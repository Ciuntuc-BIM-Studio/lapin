/**
 * The command bar's options while PLINE runs (forum topic 344, decision 998, stage 2): Line or Arc for the next side, as the
 * typed L and A do. A click answers the running step through its keyword, so the prompt says the new mode. In arc mode the
 * arc's other options follow (stage 4): Angle, Direction, Second point, Radius, Centre, as the typed A, D, S, R and CE.
 */

import { findCommand, submit, useCad } from './session';
import { t } from '../../i18n';

const ARC_OPTIONS = [
  { key: 'A', label: 'Angle', title: 'An included angle, then the end (A)' },
  { key: 'D', label: 'Direction', title: 'The direction the arc leaves in, then the end (D)' },
  { key: 'S', label: 'Second point', title: 'A point the arc goes through, then the end (S)' },
  { key: 'R', label: 'Radius', title: 'A radius, then the end (R)' },
  { key: 'CE', label: 'Centre', title: 'A centre, then the end (CE)' },
] as const;

export function PlineOptions() {
  const arc = useCad((s) => s.plineArc);
  const step = useCad((s) => s.step);
  const set = (k: string) => { if (step?.keywords?.[k]) void submit(k); };
  return (
    <span className="align-bar" data-testid="pline-bar">
      <button type="button" className={`cad-toggle${arc ? '' : ' on'}`} data-action="pline-line" aria-pressed={!arc}
        title="Straight sides: each point ends a line (L)" onClick={() => { if (arc) set('L'); }}>Line</button>
      <button type="button" className={`cad-toggle${arc ? ' on' : ''}`} data-action="pline-arc" aria-pressed={arc}
        title="Arc sides: each point ends an arc tangent to the side before (A)" onClick={() => { if (!arc) set('A'); }}>Arc</button>
      {arc && ARC_OPTIONS.map((o) => (
        <button key={o.key} type="button" className="cad-toggle" data-action={`pline-${o.label.toLowerCase().replace(' ', '-')}`}
          title={t(o.title)} disabled={!step?.keywords?.[o.key]} onClick={() => set(o.key)}>{t(o.label)}</button>
      ))}
    </span>
  );
}

const def = findCommand('PLINE');
if (def) def.options = PlineOptions;
