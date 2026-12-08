/**
 * The properties panel's Scan section (docs/plan-scan-to-bim.md, S0): for an element checked against the scan in this session,
 * its mean, 95th percentile, coverage (over the faces a scan can reach, and face by face) and verdict, and Check again. The figures are the session's (scan.ts), never the model's.
 */

import { RefreshCw } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import { FaceCoverageLine } from './FaceCoverageLine';
import { checkElements, formatMm, formatShare, showMap, useScan, verdictDisplay } from './scan';

export function ScanSection({ node }: { node: NodeDto }) {
  const r = useScan((s) => s.results[node.id]);
  const running = useScan((s) => s.running);
  if (!r) return null;
  const v = verdictDisplay(r.verdict);
  const none = r.points === 0;
  return (
    <div className="scan-section" data-testid="scan-section" data-verdict={r.verdict}>
      <dl className="fields">
        <dt>Mean</dt><dd data-no-i18n>{formatMm(none ? null : r.mean)}</dd>
        <dt data-no-i18n>P95</dt><dd data-no-i18n>{formatMm(none ? null : r.p95)}</dd>
        <dt>Coverage</dt><dd data-no-i18n>{formatShare(none ? null : r.coverage)}</dd>
        {!none && r.faces && r.faces.length > 0 && <><dt>Coverage by face</dt><dd><FaceCoverageLine faces={r.faces} /></dd></>}
        <dt>Verdict</dt><dd className={v.className}><span>{v.label}</span></dd>
      </dl>
      <div className="row">
        <button type="button" className="btn mini" disabled={running} data-testid="scan-check-again" onClick={() => void checkElements([node.id], false)}><RefreshCw size={12} /> Check again</button>
        {r.verdict !== 'none' && <button type="button" className="btn mini" onClick={() => void showMap(node.id)}>Show</button>}
      </div>
    </div>
  );
}

/** Whether the section shows: the element was checked in this session. */
export const checked = (node: NodeDto): boolean => !!useScan.getState().results[node.id];
