/**
 * Scan to BIM (docs/plan-scan-to-bim.md), stage S0's interface: Check against scan measures the selected elements against the
 * linked point clouds (the engine's `scan` module), the Scan deviation dialog lists them, Show colours one element's scanned
 * points by their distance in 3D, and the properties panel shows an element's last figures.
 */

import { ScanSearch } from 'lucide-react';
import type { LapinModule } from '../../platform/module';
import { lazyPart } from '../../platform/lazyPart';
import { checkSelection, hasCloud, selectedElements } from './scan';
import { ScanMap3D, ScanMapCard } from './ScanMap3D';
import { ScanSection, checked } from './ScanSection';

// Fetched the first time it is opened (platform/lazyPart.tsx).
const ScanDialog = lazyPart(() => import('./ScanDialog').then((m) => m.ScanDialog), { title: 'Scan deviation' });

const scan: LapinModule = {
  id: 'scan',
  name: 'Scan to BIM',
  summary: 'Checks elements against the linked point clouds: their distances to the scan, the share within the tolerance, the coverage, and a colour map in 3D.',
  tabs: [{
    // Beside Links on the Manage tab, where the point clouds are linked, placed and cropped.
    id: 'manage', label: 'Manage', order: 80,
    groups: [{
      label: 'Scan', after: 'Files',
      tools: [{
        id: 'scan.check', label: 'Check against scan', icon: ScanSearch,
        tooltip: 'How far the selected elements lie from the point clouds shown: distances, coverage and a colour map',
        enabled: () => selectedElements().length > 0 && hasCloud(),
        run: () => void checkSelection(),
      }],
    }],
  }],
  dialogs: { scanDeviation: ScanDialog },
  overlays: [ScanMapCard],
  overlays3d: [ScanMap3D],
  propertySections: [{ id: 'scanDeviation', label: 'Scan', classes: ['*'], shows: checked, component: ScanSection }],
};

export default scan;
