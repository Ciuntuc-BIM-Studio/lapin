/** The Room tool's bar (forum topic 635, decision 4782): Within region, and Fill the region with a room in each closed space of it. */

import { notify } from '../../app/store';
import { execute } from '../../engine/session';
import { RegionScopeSelect, useRegionScope } from '../core/regionScope';

export function RoomBar() {
  const region = useRegionScope((s) => s.region);
  const fill = async () => {
    if (!region) return;
    const r = await execute('architecture.addRooms', { region }) as { count?: number } | null;
    if (r) notify(r.count ? 'Rooms placed in the region.' : 'Every closed space of the region has its room.');
  };
  return (
    <>
      <RegionScopeSelect />
      {region && (
        <button type="button" className="btn small" data-testid="room-fill-region" onClick={() => void fill()}
          title="A room in every space the walls close inside the region that has none yet, as the region draws it">Fill the region</button>
      )}
    </>
  );
}
