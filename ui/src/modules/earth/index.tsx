/** Earth buildings, experimental (docs/plan-earth-buildings.md, stage S1): earth materials, their walls' prescriptive rules and checks over the analysis, a wall's earth checks in its properties. Indicative; Lapin ships no code's values. */

import { Mountain } from 'lucide-react';
import type { LapinModule, ToolDef } from '../../platform/module';
import { useUi } from '../../app/store';
import { lazyPart } from '../../platform/lazyPart';
import { EarthWallSection } from './EarthWallSection';

// Fetched the first time it is opened (platform/lazyPart.tsx).
const EarthDialog = lazyPart(() => import('./EarthDialog').then((m) => m.EarthDialog), { title: 'Earth walls' });

const walls: ToolDef = { id: 'earth.walls', label: 'Earth walls…', icon: Mountain, run: () => useUi.setState({ dialog: 'earthWalls' }) };

const earth: LapinModule = {
  id: 'earth',
  name: 'Earth buildings (experimental)',
  summary: 'Experimental: rammed earth, adobe, cob and CSEB walls, their prescriptive rules and checks over the structural analysis, by public methods with your own values.',
  tabs: [{ id: 'structure', label: 'Structure', order: 30, groups: [{ label: 'Earth (experimental)', tools: [walls] }] }],
  dialogs: { earthWalls: EarthDialog },
  propertySections: [{ id: 'earthChecks', label: 'Earth checks (experimental)', classes: ['IfcWall', 'IfcWallStandardCase'], component: EarthWallSection }],
};

export default earth;
