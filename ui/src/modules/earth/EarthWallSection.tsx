/** A wall's earth checks in its properties (experimental, docs/plan-earth-buildings.md S1): its rules and its checks, asked again after every change; nothing for a wall that is not of earth. */

import { useAnalysis } from '../analysis/hooks';
import { useResults } from '../analysis/useResults';
import type { NodeDto } from '../../engine/protocol';
import { UtilisationBar } from '../analysis/ChecksSection';
import { EarthNotice, WallDetail } from './EarthDialog';
import type { EarthChecksDto } from './earth';

export function EarthWallSection({ node }: { node: NodeDto }) {
  const run = useResults((s) => s.run);
  const stale = useResults((s) => s.stale);
  // Before a run (or after a change), the rules alone: selecting a wall never starts the analysis.
  const data = useAnalysis<EarthChecksDto>('earth.check', true, { id: node.id, rulesOnly: !run?.ok || stale });
  const w = data?.walls[0];
  if (!w) return <p className="muted small" data-testid="earth-wall-none">Not a wall of an earth material.</p>;
  return (
    <div data-testid="earth-wall-checks">
      <p className="row between small"><b>{w.ok ? 'Pass' : 'Fail'}</b><UtilisationBar u={w.utilisation} /></p>
      <WallDetail checks={w.checks} rules={w.rules} notes={[]} />
      <EarthNotice />
    </div>
  );
}
