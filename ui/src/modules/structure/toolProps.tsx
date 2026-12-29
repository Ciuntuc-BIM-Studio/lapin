/**
 * The Column and Beam tools' Tool Properties (docs/plan-3d-tab-362.md stage C, forum #122): while the tool is on, the tab shows and
 * edits what the next element gets: its type (the project's default or one of its types), the base offset of a column, the top
 * offset, end top and slope of a beam. The same values as the command line's bar keeps (beamOptions.tsx, typePick.tsx), so a change in
 * one is the other's; nothing here is a rule of its own.
 */

import { Settings2 } from 'lucide-react';
import { useUi } from '../../app/store';
import { BeamOffsetOption, BeamSlopeOption, ColumnLeanOption, ColumnOffsetOption, ColumnTopOffsetOption } from './beamOptions';
import { TypeOption, type PickKind } from './typePick';

function NewMember({ kind, children }: { kind: PickKind; children: React.ReactNode }) {
  return (
    <div className="pad new-element" data-field="new-element" data-testid={`tool-props-${kind}`}>
      <div className="row" style={{ gap: 4, alignItems: 'center' }}>
        <span className="eyebrow">Type</span>
        <TypeOption kind={kind} />
        <button type="button" className="icon" title="Edit types…" aria-label="Edit types…" onClick={() => useUi.setState({ dialog: 'structureTypes' })}><Settings2 size={14} /></button>
      </div>
      <div className="col" style={{ gap: 4, marginTop: 6 }}>{children}</div>
    </div>
  );
}

/** The Column tool's: its type, base and top offsets and lean. */
export function ColumnToolProperties() {
  return <NewMember kind="column"><ColumnOffsetOption /><ColumnTopOffsetOption /><ColumnLeanOption /></NewMember>;
}

/** The Beam tool's: its type, top offset, and the end top or slope of a sloped beam. */
export function BeamToolProperties() {
  return <NewMember kind="beam"><BeamOffsetOption /><BeamSlopeOption /></NewMember>;
}
