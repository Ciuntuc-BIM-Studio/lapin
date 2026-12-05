/**
 * A dome's card in the properties (decision 1138): its numbers, the configurator for it, and the Pick cells tool with the fill
 * it gives (or the next fill at each click; or the rule's again).
 */

import { useEffect, useState } from 'react';
import { MousePointerClick, Settings2 } from 'lucide-react';
import { query, useSession } from '../../../engine/session';
import { activate } from '../../../platform/modules';
import type { NodeDto } from '../../../engine/protocol';
import { DomeReportList } from './DomeDialog';
import { choiceText, PANEL_KINDS, useDomeDialog, type DomeReport, type DomeSpec } from './domeModel';
import { openDomeDialog, pickDomeCells } from './domeTools';

export function DomeSection({ node }: { node: NodeDto }) {
  // Asked again whenever the model changes (its type's settings too).
  const nodes = useSession((s) => s.nodes);
  const pick = useDomeDialog((s) => s.pick);
  const [report, setReport] = useState<DomeReport | null>(null);
  useEffect(() => {
    let live = true;
    void query<DomeReport>('studio.domeReport', { id: node.id }).then((r) => { if (live) setReport(r); });
    return () => { live = false; };
  }, [node.id, nodes]);
  const configure = async () => {
    const r = await query<{ spec: DomeSpec }>('studio.domeSpec', { id: node.id });
    openDomeDialog(node.id, r?.spec ?? {});
  };
  return (
    <div data-testid="dome-section">
      <DomeReportList r={report} />
      <div className="row" style={{ gap: 6, flexWrap: 'wrap', marginTop: 6 }}>
        <button type="button" className="btn small" data-action="dome-configure" onClick={() => void configure()}><Settings2 size={13} /> Configure…</button>
        <button type="button" className="btn small" data-action="dome-pick" onClick={() => activate(pickDomeCells)}><MousePointerClick size={13} /> Pick cells</button>
        <select value={pick} data-field="dome-pick-kind" title="What a picked cell becomes" onChange={(e) => useDomeDialog.setState({ pick: e.target.value as typeof pick })}>
          <option value="cycle">Next fill</option>
          {PANEL_KINDS.map((k) => <option key={k} value={k}>{choiceText('fillKind', k)}</option>)}
          <option value="rule">As the rule says</option>
        </select>
      </div>
    </div>
  );
}
