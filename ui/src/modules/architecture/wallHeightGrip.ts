/**
 * "Edit layers" shows a wall's layers' edges as grips; the whole assembly's height needs a grip of its own (forum topic 460,
 * decision 2588): one on the middle of the wall's top in a section or an elevation that sees it square on, in another colour
 * (kind `height`) so a drag of one layer and a drag of the whole wall are told apart. It does what the 3D top grip does
 * (`wallTopStep`: the height, or the offset from the storey the top is joined to); one undo step.
 */
import type { Grip, GripView } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import { wallHeights, wallTopStep } from './grips3d';
import { profileFrame, viewOfProfile } from './wallProfileGrips';

export function wallHeightGrip(node: NodeDto, view: GripView | undefined): Grip[] {
  if (!view?.frame) return [];
  const h = wallHeights(node);
  const pf = profileFrame(node, h.base, h.height);
  // A wall with a top of its own is edited by that top's grips, not by one number.
  if (!pf || pf.own) return [];
  const map = viewOfProfile(pf, view.frame, view.developed);
  if (!map) return [];
  const at = map.at(pf.line.length / 2, h.height);
  return [{
    key: 'wallHeight', kind: 'height', at, ...(view.view ? { view: view.view } : {}),
    title: h.connected
      ? 'Whole wall: drag up or down, the top\'s offset from the storey it goes to'
      : 'Whole wall: drag up or down, the wall\'s height',
    constrain: (p) => ({ x: at.x, y: p.y }),
    step: (p) => wallTopStep(node, map.uv(p)[1] - h.height),
  }];
}
