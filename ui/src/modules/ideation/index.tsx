/**
 * The ideation board (the open module `ideation`, PR #278 rebuilt): rooms sketched as polygons, notes, decisions and steps
 * with connectors between them, on a board of its own opened beside the model (Architecture → Ideation board, or the project
 * browser), and Build shell, which sends the rooms to the one Shell. Its engine half (Lapin.Ideation) keeps the boards and
 * answers what is drawn; the view is fetched the first time it opens, so the first load does not carry it.
 */

import { Lightbulb } from 'lucide-react';
import type { LapinModule } from '../../platform/module';
import { lazyPart } from '../../platform/lazyPart';
import { openPanel, VIEW_KIND } from './store';
import { IdeationBrowser } from './IdeationBrowser';

const IdeationView = lazyPart(() => import('./IdeationView').then((m) => m.IdeationView), { title: 'Ideation board', inline: true });

const ideation: LapinModule = {
  id: 'ideation',
  name: 'Ideation board',
  summary: 'Rooms sketched as polygons with notes, decisions and connectors, read as who touches whom, and sent to the Shell to build.',
  tabs: [{
    id: 'architecture', label: 'Architecture', order: 20,
    groups: [{ label: 'Ideation', tools: [{ id: 'ideation.board', label: 'Ideation board', icon: Lightbulb, run: () => void openPanel(), tooltip: 'Sketch the rooms, notes and decisions of a house, then build its shell' }] }],
  }],
  views: { [VIEW_KIND]: { label: 'Ideation board', component: IdeationView } },
  browserSections: [IdeationBrowser],
};

export default ideation;
