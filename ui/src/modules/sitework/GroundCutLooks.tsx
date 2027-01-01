/** Mounted while the workspace is open: the ground over each excavation filled back where the 3D does not draw it (groundCuts.ts). */

import { useEffect } from 'react';
import { useSession } from '../../engine/session';
import { setLooks, useLooks } from '../../platform/looks';
import { SOURCE, backfillLooks, backfillParts, signature } from './groundCuts';

export function GroundCutLooks() {
  useEffect(() => {
    let last = '';
    let parts = backfillParts(useSession.getState().render);
    const update = () => {
      if (parts.length === 0 && last === '') return;
      const looks = backfillLooks(parts, useSession.getState().render, useLooks.getState().bySource);
      const sig = signature(looks);
      if (sig === last) return;
      last = sig;
      setLooks(SOURCE, looks);
    };
    update();
    const offRender = useSession.subscribe((s, prev) => { if (s.render !== prev.render) { parts = backfillParts(s.render); update(); } });
    const offLooks = useLooks.subscribe((s, prev) => { if (s.bySource !== prev.bySource) update(); });
    return () => { offRender(); offLooks(); setLooks(SOURCE, {}); };
  }, []);
  return null;
}
