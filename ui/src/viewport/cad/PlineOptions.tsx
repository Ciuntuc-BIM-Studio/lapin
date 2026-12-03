/**
 * The command bar's options while PLINE runs (forum topic 344, decision 998, stage 2): Line or Arc for the next side, as the
 * typed L and A do. A click answers the running step through its keyword, so the prompt says the new mode.
 */

import { findCommand, submit, useCad } from './session';

export function PlineOptions() {
  const arc = useCad((s) => s.plineArc);
  const step = useCad((s) => s.step);
  const set = (k: 'A' | 'L') => { if (step?.keywords?.[k]) void submit(k); };
  return (
    <span className="align-bar" data-testid="pline-bar">
      <button type="button" className={`cad-toggle${arc ? '' : ' on'}`} data-action="pline-line" aria-pressed={!arc}
        title="Straight sides: each point ends a line (L)" onClick={() => set('L')}>Line</button>
      <button type="button" className={`cad-toggle${arc ? ' on' : ''}`} data-action="pline-arc" aria-pressed={arc}
        title="Arc sides: each point ends an arc tangent to the side before (A)" onClick={() => set('A')}>Arc</button>
    </span>
  );
}

const def = findCommand('PLINE');
if (def) def.options = PlineOptions;
