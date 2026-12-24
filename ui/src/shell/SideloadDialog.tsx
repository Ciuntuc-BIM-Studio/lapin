/**
 * The read-before-install dialog of Install from file… (docs/plan-extension-sideload.md, stage E2; decision 3512): what the package
 * holds (Python tools, an interface part, an engine part), what it asks to do, its SHA-256 and the engine's refusals. Nothing is
 * installed until the user ticks that they have read it; the package is labelled Not verified, since Lapin Extensions
 * did not review or sign it, and its author is only what the package says of itself.
 */

import { useState } from 'react';
import { AlertTriangle, Download, ShieldAlert, X } from 'lucide-react';
import { t } from '../i18n';
import { notify, useUi } from '../app/store';
import { sizeText } from '../engine/bytes';
import { acceptPackage, consent, partsText, permissionText, useSideload } from '../platform/extensions/sideload';
import { refreshEngineModules } from '../platform/extensions/moduleKind';

const close = () => { useSideload.setState({ asking: null, busy: false, error: null }); useUi.setState({ dialog: null }); };

export function SideloadDialog() {
  const { asking, busy, error } = useSideload();
  const [ticked, setTicked] = useState(false);
  if (!asking) return null;
  const s = asking.summary;
  const { canInstall, runsCode } = consent(s);
  const parts = partsText(s.parts);
  const requires = Object.entries(s.requires ?? {});
  const install = async () => {
    useSideload.setState({ busy: true, error: null });
    try {
      const { done, tools } = await acceptPackage(asking.path);
      await refreshEngineModules();
      notify(`${done.name}: ${t(done.restart ? 'Installed. Its interface and engine parts load when Lapin restarts.' : tools > 0 ? 'Installed: its Python tools are in My tools.' : 'Installed.')}`);
      close();
    } catch (e) { useSideload.setState({ busy: false, error: e instanceof Error ? e.message : String(e) }); }
  };
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Install from file" onMouseDown={(e) => { if (e.target === e.currentTarget && !busy) close(); }}>
      <div className="dialog sideload-dialog" data-dialog="sideload" style={{ width: 560 }}>
        <header className="dialog-head">
          <span className="panel-title">{asking.again ? 'Update from file' : 'Install from file'}</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close" disabled={busy}><X size={15} /></button>
        </header>
        <div className="dialog-body">
          <div className="ext-title">
            <span className="ext-name" data-no-i18n>{s.name ?? s.id ?? asking.path.split(/[\\/]/).pop()}</span>
            {s.version && <span className="muted small" data-no-i18n>{s.version}</span>}
            <span className="chip warn" data-testid="sideload-not-verified" title="Lapin Extensions did not review or sign this package">Not verified</span>
          </div>
          <dl className="ext-facts">
            {s.id && <><dt>Id</dt><dd data-no-i18n>{s.id}</dd></>}
            {s.author && <><dt>Author</dt><dd><span data-no-i18n>{s.author}</span> <span className="muted small">(as the package says)</span></dd></>}
            {s.license && <><dt>Licence</dt><dd data-no-i18n>{s.license}</dd></>}
            <dt>{s.folder ? 'Folder' : 'File'}</dt><dd data-no-i18n title={asking.path}>{asking.path}{s.size ? ` · ${sizeText(s.size)}` : ''}</dd>
            {s.sha256 && <><dt>SHA-256</dt><dd className="ext-sha" data-no-i18n title={s.sha256}>{s.sha256}</dd></>}
            {requires.length > 0 && <><dt>Needs</dt><dd data-no-i18n>{requires.map(([id, range]) => `${id} ${range}`).join(', ')}</dd></>}
          </dl>
          <div className="ext-items" data-testid="sideload-parts"><span className="eyebrow">What it contains</span>
            {parts.length ? <ul className="small">{parts.map((p) => <li key={p}>{p}</li>)}</ul> : <p className="small muted">Nothing the engine could read.</p>}
            {!!s.parts?.python?.length && <ul className="small muted" data-no-i18n>{s.parts.python.map((t) => <li key={t.file}>{t.label} ({t.file})</li>)}</ul>}
          </div>
          {!!s.permissions?.length && (
            <div className="ext-code small"><span className="eyebrow">It asks to</span>
              <ul data-testid="sideload-permissions">{s.permissions.map((p) => <li key={p}>{permissionText(p)}</li>)}</ul>
            </div>
          )}
          {!!s.problems?.length && (
            <div className="ext-revoked small" role="alert" data-testid="sideload-problems"><AlertTriangle size={13} /> It cannot be installed:
              <ul data-no-i18n>{s.problems.map((p) => <li key={p}>{p}</li>)}</ul>
            </div>
          )}
          {canInstall && runsCode && (
            <>
              <p className="small ext-code"><ShieldAlert size={13} /> Nobody at Lapin has reviewed this package. Its code can do on this computer what you can: read and change your files, use the network, start programs. Install it only from someone you trust.</p>
              <label className="small"><input type="checkbox" checked={ticked} onChange={(e) => setTicked(e.target.checked)} data-field="sideload-accept" /> I have read what it contains and I trust where it came from</label>
            </>
          )}
          {s.restart && canInstall && <p className="small muted">Its interface and engine parts load when Lapin restarts; its Python tools are in My tools at once.</p>}
          {error && <p className="error-text small" role="alert" data-no-i18n>{error}</p>}
        </div>
        <footer className="dialog-foot">
          <span className="grow" />
          <button type="button" className="btn" onClick={close} disabled={busy}>Cancel</button>
          <button type="button" className="btn primary" data-action="sideload-install" disabled={busy || !canInstall || (runsCode && !ticked)} onClick={() => void install()}>
            <Download size={13} />{busy ? 'Installing…' : asking.again ? 'Update' : 'Install'}
          </button>
        </footer>
      </div>
    </div>
  );
}
