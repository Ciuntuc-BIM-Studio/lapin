/**
 * The properties panel's hatch origin row: u and v of where the element's hatches start, and the way back (docs/plan-material-graphics.md,
 * stage 1). A room's (report #183) is where its floor finish hatch starts in plan, x and y from the lowest left corner of its bounds,
 * with a button that puts it on the room's lowest left corner as the plan in front shows it. Any other element's textures start at its
 * hatch origin in 3D, the exports and the render while linked (forum topic 660, decision 5080): a checkbox keeps them apart, and
 * Align texture to hatch links again the ones kept apart.
 */

import { RotateCcw } from 'lucide-react';
import { execute, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { useUi } from '../../app/store';
import { LengthCell } from '../../shell/cells';
import { cornerArgs, hatchOriginOf, setOriginArgs, textureApart, textureFollowsHatch, withCoordinate } from './hatchOrigin';

export function HatchOriginSection({ node }: { node: NodeDto }) {
  const origin = hatchOriginOf(node);
  const selected = useUi((s) => s.selected);
  const view = useUi((s) => s.view);
  const planViewId = useUi((s) => s.planViewId);
  const storeyId = useUi((s) => s.storeyId);
  const nodes = useSession((s) => s.nodes);
  const ids = selected.includes(node.id) ? selected : [node.id];
  const send = (o: [number, number] | null) => void execute('element.setHatchOrigin', setOriginArgs(ids, o));
  const room = node.type === 'IfcSpace';
  return (
    <dl className="fields" data-testid="hatch-origin">
      {room ? (
        <dt title="Where the room's floor finish hatch starts in plan: right (x) and up (y) from the lowest left corner of the room's bounds, in the model's directions. Tiles start whole here">Hatch origin, right (x)</dt>
      ) : (
        <dt title="Where the element's hatches start, in its own frame: along its axis from the start, and up from its base in elevations and sections (to the left of the axis in a plan). Real-size patterns (bricks, tiles) start their courses here">Hatch origin, along (u)</dt>
      )}
      <dd><span data-field="hatch-origin-u"><LengthCell metres={origin?.[0]} placeholder="automatic" onCommit={(v) => send(withCoordinate(origin, 0, v))} /></span></dd>
      {room ? (
        <dt title="Up (y) from the lowest left corner of the room's bounds, in the model's directions">Hatch origin, up (y)</dt>
      ) : (
        <dt title="Up from the element's base in elevations and sections; to the left of the axis in a plan">Hatch origin, up (v)</dt>
      )}
      <dd>
        <span data-field="hatch-origin-v"><LengthCell metres={origin?.[1]} placeholder="automatic" onCommit={(v) => send(withCoordinate(origin, 1, v))} /></span>
        {origin ? (
          <button type="button" className="icon mini" data-action="hatch-origin-reset"
            title={room ? 'Back to automatic: the hatch lies from the project\'s origin, as before' : 'Back to automatic: the view\'s origin, or the element\'s base for a real-size pattern'}
            aria-label="Reset the hatch origin" onClick={() => send(null)}><RotateCcw size={11} /></button>
        ) : <span className="muted small"> automatic</span>}
      </dd>
      {!room && (
        <>
          <dt title="While ticked, the element's textures start at its hatch origin in the 3D view, the exports and the render, so bricks and tiles start at the same point as in the elevation. Setting the texture's origin then moves the hatch origin too">Texture follows the hatch</dt>
          <dd>
            <input type="checkbox" data-field="texture-follows-hatch" checked={textureFollowsHatch(node)}
              onChange={(e) => void execute('element.setTextureMap', { ...(ids.length === 1 ? { id: ids[0] } : { ids }), followHatch: e.target.checked ? null : false })} />
            {textureApart(node) && (
              <button type="button" className="mini" data-action="align-texture-to-hatch" title="Start this element's textures where its hatch starts: every layer follows the hatch origin again, its own texture origins dropped (projection and rotation kept)"
                onClick={() => void execute('element.alignTextureToHatch', ids.length === 1 ? { id: ids[0] } : { ids })}>Align texture to hatch</button>
            )}
          </dd>
        </>
      )}
      {room && (
        <dd>
          <button type="button" className="mini" data-action="hatch-origin-corner" title="Start the floor finish hatch at the room's lowest left corner, as this view shows it"
            onClick={() => void execute('architecture.roomHatchOriginAtCorner', cornerArgs(ids.filter((id) => nodes.get(id)?.type === 'IfcSpace'), { view, planViewId, storeyId }))}>At the corner</button>
        </dd>
      )}
    </dl>
  );
}
