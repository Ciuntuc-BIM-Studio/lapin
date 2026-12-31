/**
 * Follow Me (stage C, decision 376; forum topic 381, decision 1177) and the 3D polyline (decision 1178). Follow Me's bar
 * chooses the profile (a face picked in 3D, a closed sketch picked, or a ready-made profile: a project profile of Manage →
 * Profiles… or a steel section of the library by name) and the path (picked: a drafted line, polyline, arc, circle or spline,
 * a 3D path, or a face whose edges it follows round; edges of the model clicked one after another; or drawn in 3D), with
 * "Keep the profile upright" and "Hide the path". One Studio solid, following its path. While a Follow Me or sweep solid
 * that hides its path is selected, the 3D view shows the path.
 */
import { useEffect, useState } from 'react';
import { create } from 'zustand';
import type { Overlay3DProps, ToolDef, ToolInput } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { NumberField } from '../../shell/cells';
import { execute, query, useSession } from '../../engine/session';
import { useCameraWhile, type Vec3 } from '../../viewport/camera';
import { projector } from '../../viewport/scene3d';
import { beginPath3d } from '../../viewport/Path3D';
import { followMeArgs, type FollowPath, type FollowProfile } from './followMeModel';

export type { FollowPath, FollowProfile };

interface FollowState {
  profile: FollowProfile;
  path: FollowPath;
  /** A project profile's id (Manage → Profiles…), or a steel section's name. */
  library: string;
  section: string;
  rotation: number;
  upright: boolean;
  hidePath: boolean;
  /** The profile picked so far (a face or a sketch), waiting for the path. */
  picked: Record<string, unknown> | null;
}

export const useFollowMe = create<FollowState>(() => ({ profile: 'face', path: 'pick', library: '', section: '', rotation: 0, upright: false, hidePath: false, picked: null }));

/** The solid made along the path, selected. */
async function run(path: Record<string, unknown>): Promise<void> {
  const s = useFollowMe.getState();
  const args = followMeArgs(s, s.picked, path);
  useFollowMe.setState({ picked: null });
  if (!args) { notify('Choose the profile first: a project profile or a steel section.'); return; }
  const r = await execute('studio.followMe', args) as { id?: string } | null;
  if (r?.id) {
    useUi.setState({ selection: r.id, selected: [r.id] });
    notify('Swept along the path: change the profile or the path, and it follows.');
  }
}

/** The path given by drawing in 3D or by edges picked, once the profile is known. */
function pathByHand(): boolean {
  const s = useFollowMe.getState();
  if (s.path === 'pick') return false;
  beginPath3d(s.path === 'edges' ? 'edges' : 'points', {
    title: s.path === 'edges' ? 'Follow Me: the path\'s edges' : 'Follow Me: draw the path',
    done: async ({ args }) => { await run(args); },
  });
  notify(s.path === 'edges' ? 'Click the edges of the path one after another, then Enter.' : 'Click the path\'s points in 3D, then Enter.');
  return true;
}

/** The face pick for the engine, or null. */
function pickOf(input: ToolInput): { id: string; point: number[]; normal: number[] } | null {
  const { entity, face } = input;
  return entity && face?.normal ? { id: entity.id, point: face.point, normal: face.normal } : null;
}

export const followMeTool: ToolDef = {
  id: 'studio.followMe', label: 'Follow Me', icon: undefined as unknown as ToolDef['icon'], shortcut: 'FM',
  gesture: { kind: 'face', types: ['*'], query: 'studio.faceAt' },
  options: FollowMeBar,
  complete: async (input) => {
    const s = useFollowMe.getState();
    const { entity } = input;
    const needsProfile = s.profile !== 'library' && !s.picked;
    if (needsProfile) {
      if (s.profile === 'sketch') {
        if (entity?.type !== 'IfcAnnotation') { notify('Pick a closed sketch: a drafted outline (a closed polyline, a circle, a rectangle).'); return; }
        useFollowMe.setState({ picked: { sketchId: entity.id } });
      } else {
        const p = pickOf(input);
        if (!p) { notify('Pick the face to sweep in the 3D view.'); return; }
        useFollowMe.setState({ picked: p });
      }
      if (!pathByHand()) notify('Now the path: a drafted line, polyline, arc, circle or spline, a 3D path, or a face whose edges it follows round.');
      return;
    }
    if (s.profile === 'library' && pathByHand()) return;
    const path = entity && (entity.type === 'IfcAnnotation' || entity.type === 'LapinPath3D') ? { id: entity.id }
      : entity && input.face?.normal ? { face: { id: entity.id, point: input.face.point, normal: input.face.normal } } : null;
    if (!path) { notify('Pick the path in the 3D view: a drafted line, a 3D path or a face.'); return; }
    await run(path);
  },
};

/** The bar of the Follow Me tool: where the profile and the path come from, and the two options. */
function FollowMeBar() {
  const s = useFollowMe();
  const nodes = useSession((x) => x.nodes);
  const profiles = [...nodes.values()].filter((n) => n.type === 'LapinProfile');
  const set = (o: Partial<FollowState>) => useFollowMe.setState({ ...o, picked: null });
  return (
    <span className="tool-options" data-studio="follow-me-bar">
      <label>Profile <select value={s.profile} onChange={(e) => set({ profile: e.target.value as FollowProfile })}>
        <option value="face">A face picked</option><option value="sketch">A closed sketch picked</option><option value="library">From the profile library</option>
      </select></label>
      {s.profile === 'library' && <>
        <select value={s.library} onChange={(e) => set({ library: e.target.value, section: '' })} aria-label="Project profile">
          <option value="">Steel section…</option>
          {profiles.map((p) => <option key={p.id} value={p.id} data-no-i18n>{p.name}</option>)}
        </select>
        {!s.library && <input className="cell" value={s.section} placeholder="IPE 200" aria-label="Steel section" onChange={(e) => set({ section: e.target.value })} />}
        <label>Turn (°) <NumberField value={s.rotation} onCommit={(n) => set({ rotation: n ?? 0 })} style={{ width: 56 }} testId="follow-me-turn" /></label>
      </>}
      <label>Path <select value={s.path} onChange={(e) => set({ path: e.target.value as FollowPath })}>
        <option value="pick">A line, spline, 3D path or face picked</option><option value="edges">Edges of the model</option><option value="draw">Drawn in 3D</option>
      </select></label>
      <label><input type="checkbox" checked={s.upright} onChange={(e) => useFollowMe.setState({ upright: e.target.checked })} />Keep the profile upright</label>
      <label><input type="checkbox" checked={s.hidePath} onChange={(e) => useFollowMe.setState({ hidePath: e.target.checked })} />Hide the path</label>
      {s.profile === 'library' && s.path !== 'pick' && <button type="button" className="btn" onClick={() => pathByHand()}>Start the path</button>}
    </span>
  );
}

/** The 3D polyline (decision 1178): one click a point in space; X, Y, Z or the arrows lock an axis. */
export const path3dTool: ToolDef = {
  id: 'studio.path3d', label: '3D polyline', icon: undefined as unknown as ToolDef['icon'], shortcut: 'K3',
  run: () => { useUi.setState({ view: '3d', tool: null }); beginPath3d('points'); },
};

/**
 * The path of the selected Follow Me or sweep solid that hides it (decision 1177): drawn in 3D while it is selected, so it is
 * seen where it goes while the solid is edited.
 */
export function SweepPath3D({ camera, canvas, scene }: Overlay3DProps) {
  const selection = useUi((u) => u.selection);
  const nodes = useSession((x) => x.nodes);
  const node = selection ? nodes.get(selection) : undefined;
  const hides = node?.props.hidePath === true;
  const [pts, setPts] = useState<Vec3[] | null>(null);
  // Drawn again as the camera moves only while it shows something (forum topic 391, decision 4250: idle, each overlay was drawn
  // again on every moving frame, garbage the collector paused panning for).
  useCameraWhile(!!pts && pts.length >= 2);
  useEffect(() => {
    let live = true;
    setPts(null);
    if (!hides || !selection) return;
    void query<{ points: number[][] }>('studio.sweepPath', { id: selection }).then((r) => {
      if (live && r) setPts(r.points.map((p) => ({ x: p[0], y: p[1], z: p[2] })));
    });
    return () => { live = false; };
  }, [selection, hides, nodes]);
  if (!pts || pts.length < 2) return null;
  const project = projector({ camera, canvas, scene: scene ?? { current: null } });
  const sp = pts.map(project).filter((p): p is { x: number; y: number } => !!p);
  return (
    <svg className="grip-overlay face-sketch" data-studio="sweep-path">
      <path d={sp.map((p, i) => `${i ? 'L' : 'M'}${p.x},${p.y}`).join(' ')} className="face-sketch-line" strokeDasharray="6 4" />
    </svg>
  );
}
