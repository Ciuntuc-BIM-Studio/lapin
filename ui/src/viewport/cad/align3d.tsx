/**
 * ALIGN in the 3D view (forum topic 421, item 4; decision 4041): AL (or Modify → Align) with the 3D view active starts this face
 * tool. A face of anything is the reference (lit as the pointer passes, named by core.faceAt: a wall's side, a slab's top, a
 * hardscape's edge), then a face of the element to move: element.align takes the two as planes (decision 4040) and the element
 * comes square onto the reference, in plan for two upright faces (turned first when they are not parallel), up or down for a top
 * or a soffit; one undo step. The reference stays drawn until the next one; with Multiple, one element after another takes it.
 * The plan's options: Multiple alignment (or Ctrl/Shift held on the pick) and Lock: to a grid axis or a reference plane, or to
 * the named face picked (stage A3, decision 4150: the element follows the wall's side, the slab's top, when it moves). A mesh's
 * face, which the engine does not name, is lit from the triangle's coplanar neighbours.
 */

import { create } from 'zustand';
import { AlignStartVertical } from 'lucide-react';
import type { Overlay3DProps, ToolDef, ToolInput } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { execute, query } from '../../engine/session';
import { useCameraWhile } from '../camera';
import { projector } from '../scene3d';
import { lockable, useAlign } from './align';
import { alignWallOffer, planeAtClick } from './align3dLines';
import { ALIGN3D_TOOL, alignFacesArgs, faceLockable, keepsReference, planeOfPick, type FacePick, type NamedFace } from './align3dModel';

export { ALIGN3D_TOOL };

/** The reference face picked, waiting for the face to move onto it. */
export const useAlign3d = create<{ reference: FacePick | null }>(() => ({ reference: null }));

// Another tool, or none: the reference is let go.
useUi.subscribe((s, was) => { if (s.tool !== was.tool && s.tool !== ALIGN3D_TOOL && useAlign3d.getState().reference) useAlign3d.setState({ reference: null }); });

/** The face a click picked, as a plane, or a notice and null. */
async function faceOf(input: ToolInput): Promise<FacePick | null> {
  const { entity, face } = input;
  if (!entity || !face?.normal) { notify('Pick a face in the 3D view.'); return null; }
  // Aimed at a wall's top: its centreline, reference line, core face or face nearest the pointer (report 390), as the plan's pick.
  const offer = await alignWallOffer(entity, face);
  if (offer?.pick) return { id: entity.id, ...planeAtClick(offer.pick, face.point), outline: offer.pick.outline };
  const named = await query<NamedFace>('core.faceAt', { id: entity.id, point: face.point, normal: face.normal }).catch(() => null);
  const plane = planeOfPick(face, named);
  if (plane === 'curved') { notify('Pick a flat face: Align takes its plane.'); return null; }
  if (!plane) { notify('Pick a face in the 3D view.'); return null; }
  const outline = named?.outline?.length ? named.outline : face.outline;
  return { id: entity.id, ...plane, ...(outline?.length ? { outline } : {}), ...(named?.role ? { role: named.role } : {}) };
}

export const align3dTool: ToolDef = {
  id: ALIGN3D_TOOL, label: 'Align', icon: AlignStartVertical,
  gesture: { kind: 'face', types: ['*'], hint: 'click the reference face, then a face of the element to move · Ctrl/Shift: several · Esc cancels' },
  options: Align3DOptions,
  complete: async (input) => {
    const ref = useAlign3d.getState().reference;
    const picked = await faceOf(input);
    if (!picked) return;
    if (!ref) {
      useAlign3d.setState({ reference: picked });
      notify('Now a face of the element to move: it comes square onto the reference face.');
      return;
    }
    const { multiple, lock: wantLock } = useAlign.getState();
    const lock = wantLock && faceLockable(ref, lockable);
    if (wantLock && !lock) notify('Lock keeps an alignment to a grid axis, a reference plane or a named face (a wall\'s side, a slab\'s top): aligned without it.');
    const r = alignFacesArgs(ref, picked.id, picked, { lock });
    if ('error' in r) { notify(r.error); return; }
    await execute('element.align', r.args);
    if (!keepsReference(multiple, input.mods)) useAlign3d.setState({ reference: null });
  },
};

/** The bar while Align runs in 3D: the plan's two options, set directly (no command line steps here). */
export function Align3DOptions() {
  const { multiple, lock } = useAlign();
  return (
    <span className="align-bar" data-testid="align-bar">
      <button type="button" className={`cad-toggle${multiple ? ' on' : ''}`} data-action="align-multiple" aria-pressed={multiple}
        title="Align one element after another to the same reference face, until Esc (or hold Ctrl or Shift on the pick)" onClick={() => useAlign.setState({ multiple: !multiple })}>Multiple alignment</button>
      <button type="button" className={`cad-toggle${lock ? ' on' : ''}`} data-action="align-lock" aria-pressed={lock}
        title="Keep what is aligned linked to the reference: to a grid axis, a reference plane or a named face (a wall's side, a slab's top), which it follows when it moves (and is pinned)" onClick={() => useAlign.setState({ lock: !lock })}>Lock</button>
    </span>
  );
}

/** The reference face, drawn while the face to move is picked. */
export function Align3DReference({ camera, canvas, scene }: Overlay3DProps) {
  const tool = useUi((s) => s.tool);
  const ref = useAlign3d((s) => s.reference);
  // Drawn again as the camera moves only while it shows something (forum topic 391, decision 4250: idle, each overlay was drawn
  // again on every moving frame, garbage the collector paused panning for).
  useCameraWhile(tool === ALIGN3D_TOOL && !!ref);
  if (tool !== ALIGN3D_TOOL || !ref) return null;
  const project = projector({ camera, canvas, scene: scene ?? { current: null } });
  const at = (p: number[]) => project({ x: p[0], y: p[1], z: p[2] });
  const outline = (ref.outline ?? []).map(at).filter((p): p is { x: number; y: number } => !!p);
  const mark = at(ref.point);
  return (
    <svg className="grip-overlay face-sketch" data-align3d="reference">
      {outline.length >= 3 && <polygon points={outline.map((p) => `${p.x},${p.y}`).join(' ')} className="face-sketch-line" fill="currentColor" fillOpacity={0.15} strokeDasharray="6 4" />}
      {mark && <circle cx={mark.x} cy={mark.y} r={4} className="face-sketch-line" />}
    </svg>
  );
}
