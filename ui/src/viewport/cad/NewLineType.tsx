/**
 * The line type new drafted shapes take, beside the layer in the command line's bar (audit 24.12.2026 P13): By layer (the layer's,
 * as before) or one of the project's line types, and its ★ Use for new, so every session of the project starts with it
 * (`lineType`). Create similar's own line type still goes first while its command runs.
 */

import { follow, onToolDefault } from '../../app/toolDefaults';
import { useLineTypes } from '../../modules/core/lineTypes/lineTypes';
import { lineTypeNames } from '../../modules/core/lineTypes/lineTypeModel';
import { UseForNew } from '../../shell/UseForNew';
import { useCad } from './session';

export function NewLineType() {
  const lineType = useCad((s) => s.lineType);
  const lt = useLineTypes();
  const names = lineTypeNames(lt, ['continuous', 'dashed', 'dotted', 'dashdot', 'dashdotdot']);
  if (lineType && !names.includes(lineType)) names.push(lineType);
  return (
    <>
      <select className={`cad-layer${lineType ? ' on' : ''}`} data-testid="new-line-type" value={lineType ?? ''} title="The line type new shapes take: their layer's, or one of their own"
        onChange={(e) => useCad.setState({ lineType: e.target.value || null })}>
        <option value="">By layer</option>
        {names.map((n) => <option key={n} value={n} data-no-i18n>{n}</option>)}
      </select>
      <UseForNew field="lineType" value={lineType ?? ''} builtin="" compact testId="line-type-use-for-new" />
    </>
  );
}

onToolDefault('lineType', follow<string | null>(() => useCad.getState().lineType, (lineType) => useCad.setState({ lineType: lineType || null }), null));
