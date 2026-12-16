/** The name of an open view's tab (the pane tabs' and Window → Open views'): its view's name, else its kind's. */

import type { NodeDto } from '../engine/protocol';
import type { ViewTab } from '../app/store';
import { moduleView } from '../platform/modules';

export function viewTabLabel(t: ViewTab, nodes: ReadonlyMap<string, NodeDto>): string {
  switch (t.view) {
    case 'plan': return t.planViewId ? nodes.get(t.planViewId)?.name ?? 'Plan' : t.storeyId ? nodes.get(t.storeyId)?.name ?? 'Plan' : 'Plan';
    case '3d': return t.view3dId ? nodes.get(t.view3dId)?.name ?? '3D' : '3D';
    case 'drawing': return (t.drawingViewId && nodes.get(t.drawingViewId)?.name) || 'Drawing';
    case 'sheet': return (t.sheetId && nodes.get(t.sheetId)?.name) || 'Sheet';
    case 'gantt': return moduleView('gantt')?.label ?? 'Gantt';
    case 'estimate': return moduleView('estimate')?.label ?? 'Estimate';
    case 'costTime': return moduleView('costTime')?.label ?? 'Cost over time';
    default: return (t.view !== 'schedule' ? moduleView(t.view)?.label : null) ?? ((t.scheduleId && nodes.get(t.scheduleId)?.name) || 'Schedule');
  }
}
