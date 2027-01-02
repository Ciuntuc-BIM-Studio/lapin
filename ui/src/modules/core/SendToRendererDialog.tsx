/**
 * File → Export → Send to renderer… (docs/plan-render-bridge.md R3, decision 1009): the model as a live file a renderer reloads.
 * Twinmotion, Godot and "Other" get a GLB (Godot with Lapin's viewer project beside it), D5 Render an FBX (written by the free FBX extension: without it D5 is greyed, with a way to
 * the store). The file goes beside the project by default; the whole model or a saved 3D view, a phase, the origin, the lights,
 * the saved views' cameras, the sun (the Sun panel's day and hour), storeys or flat; "Keep up to date" rewrites it after each
 * save. A renderer already linked is edited here (render.update, then written), never linked twice; "New link…" makes another
 * at another path. The engine's protocol is R2's (render.link, render.update, render.write); the decisions are renderLinks.ts'.
 */

import { useMemo, useState } from 'react';
import { Store, X } from 'lucide-react';
import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { useUi } from '../../app/store';
import { engine, execute, useSession } from '../../engine/session';
import { isDesktop, pickPath } from '../../engine/files';
import { nodesOfType } from '../../shell/nodeIndex';
import { requestExtensionsEntry, requestExtensionsTab } from '../../platform/extensions/absent';
import {
  FBX_EXTENSION, carriesPlants, defaultRenderPath, existingLink, formatOf, optionsOfLink, planSend, takeEdit, targetChoices,
  useRenderLinks, type RenderOptions, type RenderTarget,
} from '../../shell/renderLinks';
import { loadRenderLinks } from '../../shell/RenderLinksStatus';
import { syncRealistic } from '../../shell/renderRealistic';
import { ORIGINS, usePhaseList } from './format';
import { honours, useMeshFormats } from './meshFormats';
import { useSun } from './sun';

const callEngine = (method: string) => engine.call<unknown>(method);

/** The saved 3D views a link may show, by name. */
function useViews3d(): { id: string; name: string }[] {
  const nodes = useSession((s) => s.nodes);
  return useMemo(() => nodesOfType(nodes, 'LapinView').filter((n) => n.props.kind === '3d').map((n) => ({ id: n.id, name: n.name })), [nodes]);
}

const DEFAULTS: RenderOptions = { viewId: null, phase: null, origin: 'base', lights: true, cameras: true, sun: false, sunDate: null, sunHour: null, flat: false, live: true, plants: 'realistic' };

export function SendToRendererDialog() {
  const projectPath = useSession((s) => s.doc?.path ?? null);
  const links = useRenderLinks((s) => s.links);
  const available = useRenderLinks((s) => s.available);
  const formats = useMeshFormats(callEngine);
  const choices = targetChoices(formats);
  const views = useViews3d();
  const phases = usePhaseList();
  // Opened from a chip's Edit…: on that link's renderer.
  const [editId] = useState(takeEdit);
  const [target, setTarget] = useState<RenderTarget>(() => links.find((l) => l.id === editId)?.target ?? 'twinmotion');
  const [newLink, setNewLink] = useState(false);
  const existing = newLink ? null : existingLink(links, target);
  const [options, setOptions] = useState<RenderOptions>(() => { const l = links.find((x) => x.id === editId) ?? existingLink(links, target); return l ? optionsOfLink(l) : DEFAULTS; });
  const [path, setPath] = useState(() => defaultRenderPath(projectPath, target) ?? '');
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState<{ notes: string[]; failed: string | null } | null>(null);
  const format = formatOf(target);
  const can = (o: 'lights' | 'cameras' | 'sun') => honours(formats, format, o);
  const set = (patch: Partial<RenderOptions>) => setOptions((o) => ({ ...o, ...patch }));
  const close = () => useUi.setState({ dialog: null });

  const pickTarget = (t: RenderTarget) => {
    setTarget(t);
    setNewLink(false);
    setResult(null);
    const l = existingLink(links, t);
    setOptions(l ? optionsOfLink(l) : DEFAULTS);
    setPath(defaultRenderPath(projectPath, t) ?? '');
  };
  const choose = async () => {
    const ext = formatOf(target);
    const p = await pickPath('save', path || `project.render.${ext}`, [{ name: ext.toUpperCase(), extensions: [ext] }]);
    if (p) setPath(p);
  };
  const openStore = () => {
    requestExtensionsTab('browse');
    requestExtensionsEntry({ id: FBX_EXTENSION, search: 'FBX' });
    useUi.setState({ dialog: 'extensions' });
  };
  const sun = useSun.getState();
  const plan = planSend({ available, links, formats, target, path, newLink, options: { ...options, sunDate: sun.date, sunHour: sun.hour } });

  const run = async () => {
    if (plan.kind === 'unavailable') return;
    setBusy(true);
    setResult(null);
    type State = { notes?: string[]; state?: string; message?: string | null } | null;
    let state: State = null;
    // The realistic plants and textures the file is to carry, given to the engine first (R5).
    await syncRealistic(true);
    if (plan.kind === 'create') {
      const r = await execute('render.link', plan.args) as { write?: State } | null;
      state = r?.write ?? null;
      if (r) setNewLink(false);
    } else if (await execute('render.update', plan.args)) {
      state = await execute('render.write', { id: plan.id }) as State;
    }
    await loadRenderLinks();
    setBusy(false);
    if (!state) return;
    if (state.state === 'failed') { setResult({ notes: state.notes ?? [], failed: state.message ?? 'The file could not be written.' }); return; }
    if (state.notes?.length) setResult({ notes: state.notes, failed: null });
    else close();
  };

  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog render-dialog" role="dialog" aria-label="Send to renderer" data-testid="send-to-renderer" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Send to renderer</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          {!available && <p className="small warn" role="note">Send to renderer needs the desktop app: the browser cannot keep a file up to date. Export the model with File → Export 3D… instead.</p>}
          <dl className="fields">
            <dt>Renderer</dt>
            <dd className="render-targets">
              {choices.map((c) => (
                <div key={c.id}>
                  <label className={c.enabled ? undefined : 'muted'} title={c.reason ?? undefined}>
                    <input type="radio" name="render-target" data-render-target={c.id} style={{ width: 'auto', marginInlineEnd: 6 }} checked={target === c.id} disabled={!c.enabled} onChange={() => pickTarget(c.id)} />
                    {c.label}
                  </label>
                  {!c.enabled && <div className="render-needs"><span className="small muted">{c.reason}</span> <button type="button" className="btn mini" data-action="install-fbx" onClick={openStore}><Store size={12} /> Install from store</button></div>}
                </div>
              ))}
            </dd>
            <dt>File</dt>
            <dd>
              {existing
                ? <div className="render-path"><input readOnly value={existing.path} data-no-i18n data-field="render-path" title="A link keeps its file: Twinmotion and D5 reload it from there" />
                  <button type="button" className="btn mini" data-action="render-new-link" onClick={() => { setNewLink(true); setOptions(DEFAULTS); setPath(defaultRenderPath(projectPath, target) ?? ''); }}>New link…</button></div>
                : <div className="render-path"><input value={path} onChange={(e) => setPath(e.target.value)} data-no-i18n data-field="render-path" placeholder={`/…/project.render.${format}`} />
                  {isDesktop() && <button type="button" className="btn mini" onClick={() => void choose()}>Choose…</button>}</div>}
            </dd>
            <dt>View</dt>
            <dd><select data-field="render-view" value={options.viewId ?? ''} onChange={(e) => set({ viewId: e.target.value || null })}>
              <option value="">the whole model</option>
              {views.map((v) => <option key={v.id} value={v.id} data-no-i18n>{v.name}</option>)}
            </select></dd>
            {phases.length > 0 && (
              <>
                <dt title="The elements that stand at the end of this phase">Phase</dt>
                <dd><select value={options.phase ?? ''} onChange={(e) => set({ phase: e.target.value || null })}><option value="">every phase</option>{phases.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}</select></dd>
              </>
            )}
            <dt>Origin</dt>
            <dd><select value={options.origin} onChange={(e) => set({ origin: e.target.value })}>{ORIGINS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}</select></dd>
            <dt>Include</dt>
            <dd className="render-carry">
              <label title={can('lights') ? 'The model\'s lights; panel lights as spots' : 'This format does not carry lights'}><input type="checkbox" data-field="render-lights" style={{ width: 'auto', marginInlineEnd: 6 }} checked={options.lights && can('lights')} disabled={!can('lights')} onChange={(e) => set({ lights: e.target.checked })} />model lights</label>
              <label title={can('cameras') ? 'A camera for each saved 3D view, named after it' : 'This format does not carry cameras'}><input type="checkbox" data-field="render-cameras" style={{ width: 'auto', marginInlineEnd: 6 }} checked={options.cameras && can('cameras')} disabled={!can('cameras')} onChange={(e) => set({ cameras: e.target.checked })} />view cameras</label>
              <label title={can('sun') ? 'The sun at the Sun panel\'s day and hour (View → Sun and shadows)' : 'This format does not carry the sun'}><input type="checkbox" data-field="render-sun" style={{ width: 'auto', marginInlineEnd: 6 }} checked={options.sun && can('sun')} disabled={!can('sun')} onChange={(e) => set({ sun: e.target.checked })} />the sun</label>
              {options.sun && can('sun') && <span className="small muted" data-no-i18n> {sun.date} {String(Math.floor(sun.hour)).padStart(2, '0')}:{String(Math.round((sun.hour % 1) * 60)).padStart(2, '0')}</span>}
            </dd>
            <dt>Plants</dt>
            <dd className="render-plants">
              <div><label title={carriesPlants(format) ? 'Trees, shrubs and crops as the realistic 3D view draws them' : 'This format carries the plantings as their simple bodies'}><input type="radio" name="render-plants" data-field="render-plants-realistic" style={{ width: 'auto', marginInlineEnd: 6 }} checked={options.plants === 'realistic' && carriesPlants(format)} disabled={!carriesPlants(format)} onChange={() => set({ plants: 'realistic' })} />Lapin's realistic plants</label></div>
              <div><label><input type="radio" name="render-plants" data-field="render-plants-simple" style={{ width: 'auto', marginInlineEnd: 6 }} checked={options.plants === 'simple' || !carriesPlants(format)} disabled={!carriesPlants(format)} onChange={() => set({ plants: 'simple' })} />Simple bodies (to replace in the renderer)</label></div>
            </dd>
            <dt>Hierarchy</dt>
            <dd><label><input type="checkbox" data-field="render-flat" style={{ width: 'auto', marginInlineEnd: 6 }} checked={options.flat} onChange={(e) => set({ flat: e.target.checked })} />Flat (no storeys)</label>
              <div className="small muted">Every element straight under the building: moving one to another storey keeps what the renderer set on it.</div></dd>
            <dt>Updates</dt>
            <dd><label><input type="checkbox" data-field="render-live" style={{ width: 'auto', marginInlineEnd: 6 }} checked={options.live} onChange={(e) => set({ live: e.target.checked })} />Keep up to date (rewrite on save)</label></dd>
          </dl>
          {target === 'godot'
            ? <p className="muted small">Lapin writes its viewer for Godot beside the file: open its project.godot in Godot 4.4 or newer and press Run. The model reloads by itself after each save.</p>
            : <p className="muted small">After saving in Lapin, press Reimport in Twinmotion or Reload in D5: the materials you set there are kept.</p>}
          {result?.failed && <p className="small render-failed" role="alert">{result.failed}</p>}
          {result && result.notes.length > 0 && <ul className="small muted render-notes">{result.notes.map((n, i) => <li key={i}>{n}</li>)}</ul>}
          {plan.kind === 'unavailable' && available && <p className="small muted">{plan.reason}</p>}
        </div>
        <DialogFooter>
          <span className="grow" />
          <button type="button" onClick={close}>{result ? 'Close' : 'Cancel'}</button>
          <button type="button" className="btn primary" data-action="render-send" disabled={busy || plan.kind === 'unavailable'} onClick={() => void run()}>
            {busy ? 'Writing…' : plan.kind === 'update' ? 'Update and write' : 'Send'}
          </button>
        </DialogFooter>
      </div>
    </div>
  );
}
