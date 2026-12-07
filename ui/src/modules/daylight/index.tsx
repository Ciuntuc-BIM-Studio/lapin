/** Daylight studies (docs/plan-visualisation.md §5; GitHub #11 and #12): sun hours, the daylight factor and the illuminance on rooms and faces, computed by the engine, on plans, in 3D, in a schedule and as CSV. Indicative. */

import { SunMedium } from 'lucide-react';
import type { LapinModule } from '../../platform/module';
import { useUi } from '../../app/store';
import { lazyPart } from '../../platform/lazyPart';
import { Daylight3D } from './Daylight3D';

// Fetched the first time it is opened (platform/lazyPart.tsx).
const DaylightDialog = lazyPart(() => import('./DaylightDialog').then((m) => m.DaylightDialog), { title: 'Daylight studies' });

const daylight: LapinModule = {
  id: 'daylight',
  name: 'Daylight studies',
  summary: 'Sun hours, the daylight factor and the illuminance on rooms and faces, on plans and sheets, in 3D, in a schedule and as CSV; indicative design figures.',
  tabs: [{
    id: 'view', label: 'View', order: 90,
    groups: [{ label: 'Daylight', tools: [{ id: 'daylight.studies', label: 'Daylight studies', icon: SunMedium, run: () => useUi.setState({ dialog: 'daylight' }) }] }],
  }],
  dialogs: { daylight: DaylightDialog },
  overlays3d: [Daylight3D],
};

export default daylight;
