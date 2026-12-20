/**
 * Design options (docs/plan-design-options.md, decision 1800; O1–O3): sets of mutually exclusive alternatives of a part of the
 * design (a kitchen layout, a massing), each element in one option at most, what each view shows of each set, the option being
 * edited (new elements go into it). Manage → Design options…, the status bar's chip, the view's and the element's sections in
 * Properties, and Move to option… on the right-click menu (shell/selectionMenu.ts); O4–O6: a schedule's choice per set (every option
 * too), Compare options, accepting a set (a version saved first).
 */

import { Layers } from 'lucide-react';
import type { LapinModule } from '../../platform/module';
import { useUi } from '../../app/store';
import { lazyPart } from '../../platform/lazyPart';
import { OptionLooks } from './OptionLooks';
import { OptionsChip } from './OptionsChip';
import { ElementOptionSection, ScheduleOptionsSection, ViewOptionsSection } from './OptionSections';
import { useOptionSets } from './model';

// Fetched the first time each is opened (platform/lazyPart.tsx).
const OptionsDialog = lazyPart(() => import('./OptionsDialog').then((m) => m.OptionsDialog), { title: 'Design options' });
const CompareOptionsDialog = lazyPart(() => import('./CompareOptionsDialog').then((m) => m.CompareOptionsDialog), { title: 'Compare options' });
const MoveToOptionDialog = lazyPart(() => import('./MoveToOptionDialog').then((m) => m.MoveToOptionDialog), { title: 'Move to option' });

const options: LapinModule = {
  id: 'options',
  name: 'Design options',
  summary: 'Design options: alternatives of a part of the design side by side, one primary, chosen per view.',
  tabs: [{
    // No tab of its own: its group goes into Manage, beside the phases.
    id: 'manage', label: 'Manage', order: 80,
    groups: [
      { label: 'Design options', tools: [{ id: 'options.manage', label: 'Design options', icon: Layers, run: () => useUi.setState({ dialog: 'designOptions' }) }] },
    ],
  }],
  dialogs: { designOptions: OptionsDialog, moveToOption: MoveToOptionDialog, compareOptions: CompareOptionsDialog },
  background: OptionLooks,
  statusItems: [OptionsChip],
  propertySections: [
    { id: 'viewDesignOptions', label: 'Design options', classes: ['LapinView'], component: ViewOptionsSection, shows: () => useOptionSets.getState().sets.length > 0 },
    { id: 'scheduleDesignOptions', label: 'Design options', classes: ['LapinSchedule'], component: ScheduleOptionsSection, shows: () => useOptionSets.getState().sets.length > 0 },
    { id: 'designOption', label: 'Design option', classes: ['*'], component: ElementOptionSection, shows: (n) => !!n.storeyId && n.type !== 'LapinView' && useOptionSets.getState().sets.length > 0 },
  ],
};

export default options;
