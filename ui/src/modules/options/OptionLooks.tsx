/** Design options in the 3D and the interface: the sets read after every change, and the options the 3D does not show left out. */

import { useEffect } from 'react';
import { query, useSession } from '../../engine/session';
import { setLooks, type Look } from '../../platform/looks';
import { useOptionSets, type OptionSetsDto } from './model';

/** The 3D shows each set's primary, or the option being edited (the engine's `options.look`). */
export function OptionLooks() {
  const nodes = useSession((s) => s.nodes);
  useEffect(() => {
    let live = true;
    void query<OptionSetsDto>('options.sets').then((r) => { if (live && r) useOptionSets.setState({ sets: r.sets ?? [], active: r.active }, true); });
    void query<Record<string, { hidden?: boolean }>>('options.look').then((r) => {
      if (!live || !r) return;
      const looks: Record<string, Look> = {};
      for (const id of Object.keys(r)) looks[id] = { hidden: true };
      setLooks('options', looks);
    });
    return () => { live = false; };
  }, [nodes]);
  return null;
}
