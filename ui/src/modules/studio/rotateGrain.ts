/**
 * Rotate grain (decision 2880, a cabinetmaker's request of 12.12.2026): click a board and its grain turns a quarter on its face
 * (vertical ↔ horizontal, along the longest side → across it). On a placed part with several boards only the board clicked turns;
 * a click on one of several selected boards turns them all. The 3D texture follows at once and the part list measures the new length
 * and width on its next ask. Each click is one undo step (`studio.rotateGrain`); Esc leaves the tool. Over a board in 3D, its face
 * lights up with its grain as an arrow and, beside the cursor, what a click makes of it (`studio.grainAt`).
 */

import { RectangleEllipsis } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import type { ToolDef, ToolInput } from '../../platform/module';
import { activate } from '../../platform/modules';
import { cadLog, registerCommand } from '../../viewport/cad/session';
import { t as tr } from '../../i18n';

/** Whether an element can carry a grain: a Studio solid or a placed part (an `operation` of its own), not a drafted shape. */
export const isBoardNode = (n?: NodeDto): boolean => !!n && typeof n.props.operation === 'string' && n.props.predefinedType !== 'DRAFT';

/** What `studio.rotateGrain` is asked for a click: the board clicked, or every selected board when the click is on one of several selected. */
export function grainRequest(picked: { id: string; point?: number[]; normal?: number[] }, selected: readonly string[], isBoard: (id: string) => boolean): { ids: string[]; point?: number[]; normal?: number[] } {
  const many = selected.filter(isBoard);
  if (many.length > 1 && many.includes(picked.id)) return { ids: many };
  return { ids: [picked.id], ...(picked.point ? { point: picked.point } : {}), ...(picked.normal ? { normal: picked.normal } : {}) };
}

/** What a turn says: one board's new grain, or how many boards turned. */
export function turnedText(turned: readonly { board: string; grain: string }[]): string {
  if (turned.length === 1) return `${turned[0].board}: ${tr('grain')} ${tr(turned[0].grain).toLowerCase()}.`;
  return tr('Grain turned on {n} boards.').replace('{n}', String(turned.length));
}

async function turn(req: { ids: string[]; point?: number[]; normal?: number[] }): Promise<void> {
  const r = await execute('studio.rotateGrain', req) as { turned?: { board: string; grain: string }[] } | null;
  const err = useSession.getState().error;
  if (err) { notify(err); return; }
  if (r?.turned?.length) cadLog(turnedText(r.turned));
}

const boardOf = (id: string) => isBoardNode(useSession.getState().nodes.get(id));

export const rotateGrainTool: ToolDef = {
  id: 'studio.rotateGrain', label: 'Rotate grain', icon: RectangleEllipsis,
  tooltip: 'Click a board: its grain turns 90°. Click one of several selected boards to turn them all. Esc to leave',
  gesture: { kind: 'face', types: ['*'], query: 'studio.grainAt' },
  complete: async ({ entity, face }: ToolInput) => {
    if (!entity || !isBoardNode(entity)) { notify(tr('Pick a board: a Studio solid or a placed part.')); return; }
    await turn(grainRequest({ id: entity.id, point: face?.point, normal: face?.normal }, useUi.getState().selected, boardOf));
  },
};

/** ROTATEGRAIN / GRAIN on the command line: the selected boards turned at once; nothing selected, the tool to click them. */
registerCommand({
  names: ['ROTATEGRAIN', 'GRAIN'], label: 'Rotate grain',
  start: () => {
    const ids = useUi.getState().selected.filter(boardOf);
    if (ids.length) void turn({ ids });
    else activate(rotateGrainTool);
    return null;
  },
});
