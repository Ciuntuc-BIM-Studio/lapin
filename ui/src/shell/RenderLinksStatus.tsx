/**
 * The status bar's chips of Send to renderer (docs/plan-render-bridge.md R3): one per render link, "Twinmotion · house.render.glb ·
 * 12:03", spinning while the file is written, in the error colour when it could not be (the message as its tooltip), with a
 * warning when elements changed storey at the last write (the renderer resets what was changed on them). A click opens its
 * menu: Write now, Edit…, Rename materials in renderer…, Show in folder, Open in Twinmotion / D5 / Godot, Stop.
 * The links are asked of the engine when the project opens and whenever a link node changes (made, changed, removed, undone);
 * each write's state comes as a `render.linkState` event.
 */

import { AlertTriangle, Clapperboard, Loader2 } from 'lucide-react';
import { sendToBlender, stopSyncing, useBlenderSync } from '../modules/core/blenderSync';
import { useEffect } from 'react';
import { engine, execute, query, useSession } from '../engine/session';
import { isDesktop } from '../engine/files';
import { folderOf } from '../engine/ifcOptimize';
import { notify, notifyProblem, useUi } from '../app/store';
import { useLang } from '../i18n';
import { openContextMenu, type MenuItem } from './ContextMenu';
import { nodesOfType } from './nodeIndex';
import { confirmAction, phrase } from './prompts';
import { keepRealisticInStep, syncRealistic } from './renderRealistic';
import {
  chipLook, chipName, linkSignature, reduceLinkState, requestEdit, takeLinks, targetName, timeOf, useRenderLinks, type RenderLinkDto,
} from './renderLinks';

/** The links asked of the engine again. */
export async function loadRenderLinks(): Promise<void> {
  const answer = await query('render.links');
  if (answer) takeLinks(answer);
  else useRenderLinks.setState({ links: [], states: {} });
}

/** A file or folder handed to the system (Tauri's `open_path`: a folder in its file manager, a document with its program). */
async function openPath(path: string): Promise<void> {
  try {
    const { invoke } = await import('@tauri-apps/api/core');
    await invoke('open_path', { path });
  } catch (e) { notifyProblem(e instanceof Error ? e.message : String(e)); }
}

/** "Rename materials in renderer…": what it does said first, then done (one undo step), what was renamed said after. */
async function renameMaterials(link: RenderLinkDto): Promise<void> {
  if (!(await confirmAction('Give the file the materials\' current Lapin names? {renderer} will see each renamed material as a new one at the next reload: what was set on it there is not carried over. Undo takes it back.', { renderer: targetName(link.target) }))) return;
  const r = await execute('render.renameMaterials', { id: link.id }) as { renamed?: { from: string; to: string }[]; warning?: string | null } | null;
  if (!r) return;
  const renamed = r.renamed ?? [];
  if (!renamed.length) { notify(phrase('No material was renamed in Lapin since the file first had it.')); return; }
  notify(`${phrase('Renamed in the file (written at the next save):')} ${renamed.map((x) => `${x.from} → ${x.to}`).join(', ')}`);
}

function chipMenu(link: RenderLinkDto, x: number, y: number, available: boolean): void {
  const desktop = isDesktop();
  const items: MenuItem[] = [
    { label: 'Write now', disabled: !available, onSelect: () => void syncRealistic().then(() => execute('render.write', { id: link.id })) },
    { label: 'Edit…', disabled: !available, onSelect: () => { requestEdit(link.id); useUi.setState({ dialog: 'sendToRenderer' }); } },
    { label: 'Rename materials in renderer…', disabled: !available, onSelect: () => void renameMaterials(link) },
    { label: 'Show in folder', disabled: !desktop, onSelect: () => void openPath(folderOf(link.path)) },
  ];
  // Godot: Lapin's viewer project beside the file, opened with the program the system gives project.godot (Godot).
  if (link.target === 'godot')
    items.push({ label: 'Open in Godot', disabled: !desktop || !link.viewer || !useRenderLinks.getState().states[link.id]?.exists, onSelect: () => { if (link.viewer) void openPath(link.viewer); } });
  // The file opened with the program the system gives its kind: Twinmotion or D5 when they are that program.
  else if (link.target !== 'other')
    items.push({ label: link.target === 'd5' ? 'Open in D5 Render' : 'Open in Twinmotion', disabled: !desktop || !useRenderLinks.getState().states[link.id]?.exists, onSelect: () => void openPath(link.path) });
  items.push({ label: 'Stop', onSelect: () => void execute('render.unlink', { id: link.id }).then((r) => { if (r) notify(phrase('Stopped: the file stays where it is.')); }) });
  openContextMenu(x, y, items);
}

function Chip({ link, available }: { link: RenderLinkDto; available: boolean }) {
  const state = useRenderLinks((s) => s.states[link.id]);
  useLang((s) => s.lang);
  const look = chipLook(link, state);
  const time = timeOf(state);
  return (
    <button type="button" className={`status-link render-chip render-${look.tone}`} data-testid="render-chip" data-render-target={link.target}
      data-no-i18n title={phrase(look.title.text, look.title.vars)}
      onClick={(e) => { const r = e.currentTarget.getBoundingClientRect(); chipMenu(link, r.left, r.top - 4, available); }}>
      {look.tone === 'busy' ? <Loader2 size={11} className="spin" /> : <Clapperboard size={11} />}
      {' '}{chipName(link.target)} · {link.file}{time ? ` · ${time}` : ''}
      {look.warning && <span className="render-chip-warn" title={phrase(look.warning.text, look.warning.vars)}><AlertTriangle size={11} /></span>}
    </button>
  );
}

/** The chip of Send to Blender's "Keep syncing": its last write's time; a click writes now, opens the dialog or stops. */
function BlenderChip() {
  const { keeping, folder, state, at, message } = useBlenderSync();
  if (!keeping || !folder) return null;
  const failed = state === 'failed';
  const time = at ? `${String(at.getHours()).padStart(2, '0')}:${String(at.getMinutes()).padStart(2, '0')}` : '';
  return (
    <button type="button" className={`status-link render-chip ${failed ? 'render-failed' : state === 'writing' ? 'render-busy' : 'render-idle'}`} data-testid="blender-chip" data-no-i18n
      title={failed ? message ?? '' : folder}
      onClick={(e) => {
        const r = e.currentTarget.getBoundingClientRect();
        openContextMenu(r.left, r.top - 4, [
          { label: 'Write now', onSelect: () => void sendToBlender(folder) },
          { label: 'Edit…', onSelect: () => useUi.setState({ dialog: 'sendToBlender' }) },
          { label: 'Show in folder', disabled: !isDesktop(), onSelect: () => void openPath(folder) },
          { label: 'Stop', onSelect: () => stopSyncing() },
        ]);
      }}>
      {state === 'writing' ? <Loader2 size={11} className="spin" /> : <Clapperboard size={11} />}
      {' '}Blender{time ? ` · ${time}` : ''}
    </button>
  );
}

export function RenderLinksStatus() {
  const connected = useSession((s) => s.connected);
  const signature = useSession((s) => linkSignature(nodesOfType(s.nodes, 'LapinRenderLink')));
  const links = useRenderLinks((s) => s.links);
  const available = useRenderLinks((s) => s.available);
  // Each write's state, as the engine sends it.
  useEffect(() => engine.onEvent('render.linkState', (d) => useRenderLinks.setState((s) => ({ states: reduceLinkState(s.states, d) }))), []);
  // The realistic look kept in step with the engine while there is a link (R5).
  useEffect(() => keepRealisticInStep(), []);
  // The links asked again when the project opens and when a link node changes (an undo of a link command too).
  useEffect(() => { if (connected) void loadRenderLinks(); }, [connected, signature]);
  return <>{links.map((l) => <Chip key={l.id} link={l} available={available} />)}<BlenderChip /></>;
}
