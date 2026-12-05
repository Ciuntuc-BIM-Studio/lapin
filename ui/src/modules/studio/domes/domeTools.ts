/**
 * The dome's tools (docs/plan-studio-domes.md, decision 1138): Dome… opens the configurator; Place dome puts the configured dome's
 * base middle where clicked (plan or 3D); Pick cells gives the cell clicked on a dome the fill chosen (or the next one), one undo
 * step a click.
 */

import { Hexagon, MousePointerClick, CircleDot } from 'lucide-react';
import { notify, useUi } from '../../../app/store';
import { activeStorey, execute, useSession } from '../../../engine/session';
import type { ToolDef } from '../../../platform/module';
import { specOut, useDomeDialog } from './domeModel';

export const DOME_CLASS = 'LapinDome';

export const openDomeDialog = (id: string | null = null, spec: Record<string, unknown> = {}) => {
  useDomeDialog.setState({ id, spec });
  useUi.setState({ dialog: 'dome' });
};

/** The configurator for a new dome, keeping the settings last used. */
export const domeTool: ToolDef = { id: 'studio.dome', label: 'Dome…', icon: Hexagon, run: () => openDomeDialog(null, useDomeDialog.getState().id ? {} : useDomeDialog.getState().spec) };

export const placeDome: ToolDef = {
  id: 'studio.dome.place', label: 'Place dome', icon: CircleDot,
  gesture: { kind: 'point' },
  complete: async ({ points }, ctx) => {
    const at = points[0];
    if (!at) return;
    const r = await ctx.execute('studio.addDome', { spec: specOut(useDomeDialog.getState().spec), at: [at.x, at.y], storeyId: ctx.storeyId || activeStorey()?.id }) as { id?: string } | null;
    if (r?.id) { useUi.setState({ tool: null, selection: r.id, selected: [r.id] }); notify('Dome placed: Pick cells changes a cell\'s fill.'); }
    else if (useSession.getState().error) notify(useSession.getState().error!);
  },
};

export const pickDomeCells: ToolDef = {
  id: 'studio.dome.cells', label: 'Pick dome cells', icon: MousePointerClick,
  gesture: { kind: 'pick', types: [DOME_CLASS] },
  complete: async ({ points, entity, face }) => {
    if (!entity) return;
    const point = face?.point && face.point.length >= 3 ? face.point.slice(0, 3) : points[0] ? [points[0].x, points[0].y] : null;
    if (!point) return;
    await execute('studio.setDomeCells', { id: entity.id, point, kind: useDomeDialog.getState().pick });
  },
};
