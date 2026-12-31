/**
 * HATCH's bar (audit 24.12.2026 P13): the pattern new hatches take, chosen before the click (the typed P still sets it), and its
 * ★ Use for new, so every session of the project starts with it (`hatch`; none: LINES45, as before). The current pattern follows
 * the project's when it opens, and a new default while the bar still shows the one before.
 */

import { useEffect, useState } from 'react';
import { query } from '../../engine/session';
import { follow, onToolDefault } from '../../app/toolDefaults';
import { PatternOptions, type PatternInfo } from '../../modules/core/hatchUnits';
import { UseForNew } from '../../shell/UseForNew';
import { findCommand, useCad } from './session';

/** The pattern a hatch takes when nothing else is chosen. */
export const BUILTIN_HATCH = 'LINES45';

export function HatchOptions() {
  const pattern = useCad((s) => s.pattern);
  const [patterns, setPatterns] = useState<PatternInfo[]>([]);
  useEffect(() => { void query<PatternInfo[]>('hatch.list').then((r) => r && setPatterns(r)); }, []);
  return (
    <>
      <select className="cad-layer" data-testid="hatch-pattern" value={pattern} title="The pattern new hatches take" onChange={(e) => useCad.setState({ pattern: e.target.value })}>
        <PatternOptions patterns={patterns} current={pattern} />
      </select>
      <UseForNew field="hatch" value={pattern} builtin={BUILTIN_HATCH} compact testId="hatch-use-for-new" />
    </>
  );
}

for (const name of ['HATCH', 'HATCHDRAW']) {
  const def = findCommand(name);
  if (def && !def.options) def.options = HatchOptions;
}

onToolDefault('hatch', follow<string>(() => useCad.getState().pattern, (pattern) => useCad.setState({ pattern }), BUILTIN_HATCH));
