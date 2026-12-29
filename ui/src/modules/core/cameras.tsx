/**
 * Cameras (forum topic 660, docs/plan-render.md S8, decision 5040): a camera is a saved 3D view put on a level. Its tool (a click
 * at the eye, one at the target), its grips in plan (the eye, the target, the whole camera) and the Camera section of the
 * Properties panel for any 3D view ({3D} keeps its lens alone). Everything reads and writes the view's one `camera`
 * through view.setCamera, the eye derived from it (positionOf), so the plan's symbol and the 3D view follow each other.
 */

import { Save, Video } from 'lucide-react';
import { execute, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import type { Grip, GripView, ToolDef, Vec2 } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { cameraNow, positionOf } from '../../viewport/camera';
import { DEFAULT_FOV, poseOfStored, projectionLens, projectionOf, type Projection, type StoredCamera } from '../../viewport/storedCamera';
import { surfacesForStyle } from '../../viewport/view3dSurfaces';
import { useSectionBox } from '../../viewport/sectionBox';
import { LengthField, NumberField } from '../../shell/cells';

export { DEFAULT_FOV, lensKey, poseKey, poseOfStored, projectionLens, projectionOf, type Projection, type StoredCamera } from '../../viewport/storedCamera';

const r3 = (v: number) => Math.round(v * 1000) / 1000;

/** View → Camera, and Render → Camera: a click where it stands, one where it looks; the new camera's 3D view opens. */
export const cameraTool: ToolDef = {
  id: 'view.camera', label: 'Camera', icon: Video, shortcut: 'CM',
  gesture: { kind: 'twoPoints', hint: 'click where it stands, then where it looks · Esc cancels' },
  complete: async ({ points: [a, b] }, ctx) => {
    if (!a || !b) return;
    const r = await ctx.execute('view.placeCamera', { eye: [r3(a.x), r3(a.y)], target: [r3(b.x), r3(b.y)], storeyId: ctx.storeyId }) as { id?: string } | null;
    if (r?.id) useUi.setState({ view: '3d', view3dId: r.id, selection: r.id, selected: [r.id], tool: null });
  },
};

/** What a camera's symbol in plan tells of itself (Cameras.Marks). */
type CameraMark = { camera?: boolean; eye?: number[]; target?: number[]; eyeHeight?: number; targetHeight?: number; level?: number };

/** A camera's grips in plan: its eye (the target stays), its target (the eye stays), and the whole camera moved. One undo step each. */
export function cameraGrips(node: NodeDto, view?: GripView): Grip[] {
  if (node.type !== 'LapinView' || node.props.kind !== '3d') return [];
  const m = view?.mark?.data as CameraMark | undefined;
  if (!m?.camera || !m.eye || !m.target) return [];
  const level = m.level ?? 0;
  const eyeZ = level + (m.eyeHeight ?? 1.6), targetZ = level + (m.targetHeight ?? 1.6);
  const eye = { x: m.eye[0], y: m.eye[1] }, target = { x: m.target[0], y: m.target[1] };
  const mid = { x: (eye.x + target.x) / 2, y: (eye.y + target.y) / 2 };
  const set = (camera: Record<string, unknown>) => ({ command: 'view.setCamera', args: { id: node.id, camera } });
  return [
    { key: 'eye', kind: 'end', at: eye, title: 'Drag: where the camera stands (it keeps looking at its target)', step: (to: Vec2) => set({ eye: [r3(to.x), r3(to.y), eyeZ] }) },
    { key: 'target', kind: 'end', at: target, title: 'Drag: where the camera looks (it stays where it stands)', step: (to: Vec2) => set({ target: [r3(to.x), r3(to.y), targetZ] }) },
    { key: 'move', kind: 'move', at: mid, title: 'Drag: move the camera, its eye and target together',
      step: (to: Vec2) => ({ command: 'element.transform', args: { ids: [node.id], op: 'move', by: [r3(to.x - mid.x), r3(to.y - mid.y)] } }) },
  ];
}

/**
 * Properties → Camera, for any 3D view (forum topic 660, item 3): its projection and field of view; a saved view's eye and target
 * too, a camera put on a level with its heights above it. {3D} keeps its lens alone, so its pose stays the session's.
 */
export function CameraSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const cam = (node.props.camera ?? null) as StoredCamera | null;
  const pose = poseOfStored(cam);
  const id = node.id;
  const editable = node.editable !== false;
  const set = (camera: Record<string, unknown>) => void execute('view.setCamera', { id, camera });
  const projection = projectionOf(cam);
  const storeyId = typeof node.props.cameraStorey === 'string' ? node.props.cameraStorey : null;
  const storey = storeyId ? nodes.get(storeyId) : undefined;
  const level = storey ? Number(storey.props.elevation ?? 0) : 0;
  const eye = pose ? positionOf(pose) : null;
  const target = pose?.target ?? null;
  const activeStoreyId = useUi((s) => s.storeyId);
  return (
    <dl className="fields" data-testid="camera-section">
      <dt title="How the view projects the model: in perspective, in two-point perspective (verticals kept vertical) or orthographic">Projection type</dt>
      <dd>
        <select data-field="camera-projection" value={projection} disabled={!editable} onChange={(e) => set(projectionLens(e.target.value as Projection))}>
          <option value="perspective">Perspective</option>
          <option value="twoPoint">Two-point perspective</option>
          <option value="ortho">Orthographic</option>
        </select>
      </dd>
      <dt title="The vertical angle the camera takes in, in degrees: smaller is a longer lens, larger a wider one">Field of view (°)</dt>
      <dd><NumberField testId="camera-fov" value={Math.round((cam?.fov ?? DEFAULT_FOV) * 10) / 10} min={5} max={120} readOnly={!editable} onCommit={(v) => { if (v != null) set({ fov: v }); }} /></dd>
      {eye && target && <>
        <dt title="Where the camera stands in plan">Eye X / Y</dt>
        <dd className="pair">
          <LengthField testId="camera-eye-x" metres={eye.x} noUnit readOnly={!editable} onCommit={(v) => { if (v != null) set({ eye: [v, eye.y, eye.z] }); }} />
          <LengthField testId="camera-eye-y" metres={eye.y} readOnly={!editable} onCommit={(v) => { if (v != null) set({ eye: [eye.x, v, eye.z] }); }} />
        </dd>
        <dt title={storey ? 'The eye\'s height above the camera\'s level' : 'The eye\'s height above the project\'s zero'}>Eye height</dt>
        <dd><LengthField testId="camera-eye-h" metres={eye.z - level} readOnly={!editable} onCommit={(v) => { if (v != null) set({ eye: [eye.x, eye.y, level + v] }); }} /></dd>
        <dt title="Where the camera looks in plan">Target X / Y</dt>
        <dd className="pair">
          <LengthField testId="camera-target-x" metres={target.x} noUnit readOnly={!editable} onCommit={(v) => { if (v != null) set({ target: [v, target.y, target.z] }); }} />
          <LengthField testId="camera-target-y" metres={target.y} readOnly={!editable} onCommit={(v) => { if (v != null) set({ target: [target.x, v, target.z] }); }} />
        </dd>
        <dt title={storey ? 'The target\'s height above the camera\'s level' : 'The target\'s height above the project\'s zero'}>Target height</dt>
        <dd><LengthField testId="camera-target-h" metres={target.z - level} readOnly={!editable} onCommit={(v) => { if (v != null) set({ target: [target.x, target.y, level + v] }); }} /></dd>
        <dt title="Drawn in the plans of a level as a camera, its eye and target dragged there">Shown in plan</dt>
        <dd>
          <label className="check">
            <input type="checkbox" data-field="camera-in-plan" checked={!!storeyId} disabled={!editable || (!storeyId && !activeStoreyId)}
              onChange={(e) => void execute('view.placeCamera', { id, storeyId: e.target.checked ? activeStoreyId : null })} />
            {storey ? <span data-no-i18n>{storey.name}</span> : <span>On the active level</span>}
          </label>
        </dd>
      </>}
    </dl>
  );
}

/** Whether a node is a 3D view (a saved one or {3D}), whose camera the Camera section shows. */
export const is3dView = (n: NodeDto): boolean => n.type === 'LapinView' && n.props.kind === '3d';

/**
 * Render → Save 3D view: the 3D view in front saved as a view of its own with the camera as it is now (its drawing's faces as the
 * 3D shows them, its section box), then opened, as the project browser's Save the camera as a 3D view does.
 */
export const saveView3dTool: ToolDef = {
  id: 'view.saveView3d', label: 'Save 3D view', icon: Save,
  run: () => {
    const ui = useUi.getState();
    if (ui.view !== '3d') { notify('Save 3D view keeps the camera of a 3D view: open one first.'); return; }
    void execute('view.duplicate', { id: ui.view3dId ?? '3d' }).then(async (r) => {
      const id = (r as { id?: string } | null)?.id;
      if (!id) return;
      await execute('view.setCamera', { id, camera: cameraNow(), surfaces: surfacesForStyle(useUi.getState().visualStyle) });
      const box = useSectionBox.getState().box;
      if (box) await execute('view.setSectionBox', { id, box });
      useUi.setState({ view: '3d', view3dId: id, selection: id, selected: [id] });
    });
  },
};
