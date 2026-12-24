/**
 * File → Export → Send to Blender… (forum topic 319, docs/plan-render-bridge.md): the model written into a folder that Blender's
 * Lapin LiveSync add-on watches (`project.blenderSync`): an instanced `lapin-live.glb` and its `manifest.json`. The folder is
 * remembered for each project on this computer. "Keep syncing" writes it again after each change, once the changes have stopped
 * for a moment; a chip in the status bar shows it going and stops it. Desktop only: the browser has no folder to write.
 * The add-on is `scripts/blender-livesync/lapin_livesync.py`; the guide (Import and export) says how to install it.
 */

import { useState } from 'react';
import { FolderOpen, X } from 'lucide-react';
import { backdropClose } from '../../shell/Dialog';
import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import { isDesktop } from '../../engine/files';
import { openLink } from '../../shell/support';
import { pickFolder } from './cde/cde';
import { cleanFolder, defaultFolder, keepSyncing, rememberFolder, rememberedFolder, sendToBlender, stopSyncing, useBlenderSync } from './blenderSync';

const clock = (d: Date | null): string => (d ? `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}` : '');

export function SendToBlenderDialog() {
  const projectPath = useSession((s) => s.doc?.path ?? null);
  const sync = useBlenderSync();
  const [folder, setFolder] = useState(() => sync.keeping && sync.folder ? sync.folder : rememberedFolder(projectPath) ?? defaultFolder(projectPath) ?? '');
  const [keep, setKeep] = useState(sync.keeping);
  const close = () => useUi.setState({ dialog: null });
  const target = cleanFolder(folder);
  const busy = sync.state === 'writing';

  const choose = async () => {
    const p = await pickFolder(target);
    if (p) setFolder(p);
  };
  const send = async () => {
    if (!target) return;
    rememberFolder(projectPath, target);
    if (keep) keepSyncing(target);
    else { stopSyncing(); await sendToBlender(target); }
  };

  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog render-dialog" role="dialog" aria-label="Send to Blender" data-testid="send-to-blender" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Send to Blender</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <dl className="fields">
            <dt>Folder</dt>
            <dd>
              <div className="render-path">
                <input value={folder} onChange={(e) => setFolder(e.target.value)} data-no-i18n data-field="blender-folder" placeholder="/…/blender-sync" />
                {isDesktop() && <button type="button" className="btn mini" data-action="blender-choose" onClick={() => void choose()}><FolderOpen size={12} />Choose…</button>}
              </div>
            </dd>
            <dt>Updates</dt>
            <dd><label><input type="checkbox" data-field="blender-keep" style={{ width: 'auto', marginRight: 6 }} checked={keep} onChange={(e) => { setKeep(e.target.checked); if (!e.target.checked) stopSyncing(); }} />Keep syncing (write again after each change)</label></dd>
          </dl>
          <p className="muted small">Lapin writes the model as lapin-live.glb with a manifest.json into this folder. In Blender, the Lapin LiveSync add-on reloads it: your own materials, cameras and lights stay.</p>
          <p className="small"><button type="button" className="link" data-action="blender-guide" onClick={() => openLink('guide')}>How to install the add-on in Blender</button></p>
          {sync.state === 'written' && <p className="small" data-blender-state="written" data-no-i18n>{clock(sync.at)}{sync.elements != null ? ` · ${sync.elements}` : ''}</p>}
          {sync.state === 'failed' && <p className="small render-failed" role="alert">{sync.message ?? 'The folder could not be written.'}</p>}
        </div>
        <footer className="dialog-foot">
          {sync.keeping && <button type="button" data-action="blender-stop" onClick={() => { stopSyncing(); setKeep(false); }}>Stop syncing</button>}
          <span className="grow" />
          <button type="button" onClick={close}>Close</button>
          <button type="button" className="btn primary" data-action="blender-send" disabled={busy || !target} onClick={() => void send()}>{busy ? 'Writing…' : 'Send'}</button>
        </footer>
      </div>
    </div>
  );
}
