/**
 * Working together (docs/plan-multiplayer.md), in the interface: the host's
 * Share session dialog (the invitation's link and code, the guests and their
 * roles), Join session (a link or a code, and one's name), the screen a link
 * opens on, the participants in the top bar, and a guest's bar with Leave.
 */

import { backdropClose } from './Dialog';
import { useEffect, useState } from 'react';
import { Copy, LogOut, Users, X } from 'lucide-react';
import { useUi, notify } from '../app/store';
import { engine, useSession } from '../engine/session';
import { BLOCKED_HERE, blockedHere, invitation, isGuest, join, leave, parseJoin, reportPresence, savedName, saveName, useShare, type Participant, type ShareStatus } from '../engine/share';
import { activeStorey, engineInBrowser } from '../engine/session';
import { setPrefs, usePrefs } from '../app/prefs';
import { prefsStart } from '../modules/core/firmFolders';
import { Docked } from './OverlayDock';

const initials = (name: string) => name.split(/\s+/).filter(Boolean).slice(0, 2).map((w) => w[0]!.toUpperCase()).join('') || '?';

const copy = (text: string, what: string) => void navigator.clipboard.writeText(text).then(() => notify(`${what} copied.`), () => notify(text));

/** The engine's word for a relay out of reach (Sharing.UnreachableHint): the dialog shows its own buttons in its place. */
const UNREACHABLE_HINT = 'To work with people in the same office, share On this local network instead; to work between offices, set your own relay in Preferences → Sharing.';

/** Preferences → Sharing (your own relay, the local network's port). */
export const openSharingPrefs = () => { prefsStart.page = 'sharing'; useUi.setState({ dialog: 'preferences' }); };

/**
 * File → Share session…: the open project shared through a relay (Lapin's, or one's own: Preferences → Sharing), with a
 * link for the browser and a code for the desktop; or on this local network (decision 1115), this computer's own relay
 * on its addresses and a port, opened only while shared, with the address, the port and the code.
 */
export function ShareDialog() {
  const status = useShare((s) => s.status);
  const participants = useShare((s) => s.participants);
  const path = useSession((s) => s.doc?.path);
  const prefs = usePrefs();
  const [name, setName] = useState(savedName());
  const [role, setRole] = useState<'editor' | 'viewer'>('editor');
  const [mode, setMode] = useState<'relay' | 'lan'>('relay');
  const [port, setPort] = useState(String(prefs.shareLanPort));
  const [picked, setPicked] = useState(0);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const close = () => useUi.setState({ dialog: null });
  useEffect(() => { void engine.call<ShareStatus>('share.status').then((s) => useShare.setState({ status: s })).catch(() => undefined); }, []);
  const call = async (method: string, params: Record<string, unknown> = {}) => {
    setBusy(true); setError(null);
    try { useShare.setState({ status: await engine.call<ShareStatus>(method, params) }); }
    catch (e) { setError(e instanceof Error ? e.message : String(e)); }
    finally { setBusy(false); }
  };
  const start = () => {
    saveName(name);
    const asked = Number(port);
    const lanPort = Number.isInteger(asked) && asked >= 1024 && asked <= 65535 ? asked : prefs.shareLanPort;
    if (mode === 'lan' && lanPort !== prefs.shareLanPort) setPrefs({ shareLanPort: lanPort });
    void call('share.start', mode === 'lan' ? { name, role, mode, port: lanPort } : { name, role, ...(prefs.shareRelay ? { relay: prefs.shareRelay } : {}) });
  };
  const guests = participants.filter((p) => !p.host);
  const lan = status?.active && status.mode === 'lan' ? status.lan ?? null : null;
  const here = lan?.addresses[Math.min(picked, Math.max(0, lan.addresses.length - 1))] ?? null;
  const unreachable = error?.endsWith(UNREACHABLE_HINT) ? error.slice(0, -UNREACHABLE_HINT.length).trim() : null;
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div data-enter="own" className="dialog share-dialog" role="dialog" aria-label="Share session" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Share session</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          {!status?.active ? (
            <>
              <p className="muted small">Others join this project live: from Lapin on their computer (Join session…) or from a browser with the link. The project stays on this computer and this Lapin decides; each undoes only their own edits. Everything goes through Lapin's relay encrypted with the invitation's key, which the relay never sees.</p>
              {!engineInBrowser && (
                <div className="share-mode" role="radiogroup" aria-label="How others reach you">
                  <label className="row small"><input type="radio" name="share-mode" data-field="share-mode-relay" checked={mode === 'relay'} onChange={() => setMode('relay')} />
                    <span>{prefs.shareRelay ? 'Through your own relay' : "Through Lapin's relay"} <span className="muted">(over the internet)</span></span></label>
                  {prefs.shareRelay && <p className="muted small share-mode-note" data-no-i18n>{prefs.shareRelay}</p>}
                  <label className="row small"><input type="radio" name="share-mode" data-field="share-mode-lan" checked={mode === 'lan'} onChange={() => setMode('lan')} />
                    <span>On this local network <span className="muted">(the same office or home network, directly)</span></span></label>
                  {mode === 'lan' && <p className="muted small share-mode-note">This computer opens a port on its local network only while you share, and closes it when you stop. The frames are encrypted end to end as through a relay, so they travel safely over the network as they are. If macOS or Windows asks whether Lapin may accept incoming connections, allow it on private networks.</p>}
                </div>
              )}
              <dl className="fields">
                <dt>Your name</dt><dd><input value={name} data-field="share-name" placeholder="as the others see you" onChange={(e) => setName(e.target.value)} /></dd>
                <dt>Guests join as</dt>
                <dd><select value={role} onChange={(e) => setRole(e.target.value as 'editor' | 'viewer')}>
                  <option value="editor">editors (they model, as you do)</option>
                  <option value="viewer">viewers (they look, they do not edit)</option>
                </select></dd>
                {mode === 'lan' && <><dt>Port</dt><dd><input type="number" min={1024} max={65535} value={port} data-field="share-lan-port" onChange={(e) => setPort(e.target.value)} /> <span className="muted small">the next free one when taken</span></dd></>}
              </dl>
              {!path && <p className="muted small">The project has no file yet: save it, and while it is shared it is saved every 5 minutes.</p>}
            </>
          ) : lan ? (
            <>
              <p className="muted small">Shared on this local network. Whoever joins opens Lapin on a computer on the same network, File → Join session…, and types the address and the code, or pastes the invitation. Anyone with them can join until you stop sharing.</p>
              {lan.addresses.length === 0
                ? <p className="error-text" role="alert">This computer is on no local network now (no Wi-Fi or cable connection with a private address): connect it, stop sharing and share again.</p>
                : (
                  <dl className="fields">
                    <dt>Address</dt>
                    <dd className="share-secret">
                      {lan.addresses.length > 1
                        ? <select value={picked} data-field="share-lan-address" onChange={(e) => setPicked(Number(e.target.value))}>{lan.addresses.map((a, i) => <option key={a.address} value={i} data-no-i18n>{a.address}:{lan.port} ({a.interface})</option>)}</select>
                        : <input readOnly data-no-i18n value={`${here?.address}:${lan.port}`} onFocus={(e) => e.target.select()} />}
                      <button type="button" className="icon" title="Copy the address" aria-label="Copy the address" onClick={() => copy(`${here?.address}:${lan.port}`, 'The address')}><Copy size={14} /></button>
                    </dd>
                    <dt>Code</dt>
                    <dd className="share-secret"><input readOnly data-field="share-code" value={status!.code ?? ''} onFocus={(e) => e.target.select()} /><button type="button" className="icon" title="Copy the code" aria-label="Copy the code" onClick={() => copy(status!.code ?? '', 'The code')}><Copy size={14} /></button></dd>
                    <dt>Invitation</dt>
                    <dd className="share-secret"><input readOnly value={here?.invitation ?? ''} onFocus={(e) => e.target.select()} /><button type="button" className="icon" title="Copy the invitation: the address and the code in one" aria-label="Copy the invitation: the address and the code in one" onClick={() => copy(here?.invitation ?? '', 'The invitation')}><Copy size={14} /></button></dd>
                  </dl>
                )}
              {lan.addresses.length > 1 && <p className="muted small">This computer is on several networks: give the address of the one the others are on.</p>}
              <p className="muted small">A browser on Lapin's website cannot join on a local network: the others join from the Lapin desktop app. If they cannot reach you, allow Lapin in this computer's firewall for private networks.</p>
              <People participants={participants} guests={guests} call={call} />
            </>
          ) : (
            <>
              <p className="muted small">Send the link to whoever joins from a browser, or the code to whoever joins from Lapin (Join session…). Anyone with them can join until you stop sharing.</p>
              <dl className="fields">
                <dt>Link</dt>
                <dd className="share-secret"><input readOnly value={status.link ?? ''} onFocus={(e) => e.target.select()} /><button type="button" className="icon" title="Copy the link" aria-label="Copy the link" onClick={() => copy(status.link ?? '', 'The link')}><Copy size={14} /></button></dd>
                <dt>Code</dt>
                <dd className="share-secret"><input readOnly value={status.code ?? ''} onFocus={(e) => e.target.select()} /><button type="button" className="icon" title="Copy the code" aria-label="Copy the code" onClick={() => copy(status.code ?? '', 'The code')}><Copy size={14} /></button></dd>
              </dl>
              <People participants={participants} guests={guests} call={call} />
            </>
          )}
          {error && !unreachable && <p className="error-text" role="alert">{error}</p>}
          {unreachable && (
            <div role="alert" data-testid="share-unreachable">
              <p className="error-text" data-no-i18n>{unreachable}</p>
              <p className="small">To work with people in the same office, share on this local network instead. To work between offices, use a relay of your own.</p>
              <p className="row small">
                {!engineInBrowser && <button type="button" className="btn" onClick={() => { setMode('lan'); setError(null); }}>On this local network</button>}
                <button type="button" className="btn" onClick={openSharingPrefs}>Your own relay…</button>
              </p>
            </div>
          )}
        </div>
        <footer className="dialog-foot">
          {status?.active
            ? <button type="button" className="btn" disabled={busy} onClick={() => void call('share.stop')}>Stop sharing</button>
            : <button type="button" className="btn primary" disabled={busy || !name.trim()} onClick={start}>{busy ? 'Opening…' : 'Share'}</button>}
          <button type="button" className="btn" onClick={close}>Close</button>
        </footer>
      </div>
    </div>
  );
}

/** Who is in the host's session, with their roles and Ask to leave. */
function People({ participants, guests, call }: { participants: Participant[]; guests: Participant[]; call: (method: string, params?: Record<string, unknown>) => Promise<void> }) {
  return (
    <>
      <p className="eyebrow">In the session</p>
      <ul className="share-people">
        {participants.filter((p) => p.host).map((p) => <li key={p.id}><Avatar p={p} /> {p.name} <span className="muted small">host</span></li>)}
        {guests.map((p) => (
          <li key={p.id}>
            <Avatar p={p} /> {p.name}
            <select value={p.role} onChange={(e) => void call('share.setRole', { id: p.id, role: e.target.value })}>
              <option value="editor">editor</option><option value="viewer">viewer</option>
            </select>
            <button type="button" className="link small" onClick={() => void call('share.kick', { id: p.id })}>ask to leave</button>
          </li>
        ))}
        {guests.length === 0 && <li className="muted small">No one has joined yet.</li>}
      </ul>
    </>
  );
}

/**
 * Join session…: someone's invitation (the link or the code) and one's name; the window becomes their guest. A host on
 * the local network: its address (and port) beside the code, or the invitation that holds both.
 */
export function JoinDialog() {
  const [text, setText] = useState('');
  const [address, setAddress] = useState('');
  const [name, setName] = useState(savedName());
  const inv = parseJoin(text, address);
  const blocked = inv ? blockedHere(inv) : false;
  const close = () => useUi.setState({ dialog: null });
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div data-enter="own" className="dialog" role="dialog" aria-label="Join session" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Join session</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">Paste the link or the code the host sent you. You work in their project, on their computer: what you draw is theirs, and you undo only your own edits.</p>
          <dl className="fields">
            <dt>Link or code</dt><dd><input value={text} autoFocus data-field="join-code" placeholder="https://…#join=… or the code" onChange={(e) => setText(e.target.value)} /></dd>
            <dt>Host's address</dt><dd><input value={address} data-field="join-address" placeholder="192.168.0.31:47830" onChange={(e) => setAddress(e.target.value)} /></dd>
            <dt>Your name</dt><dd><input value={name} data-field="join-name" placeholder="as the others see you" onChange={(e) => setName(e.target.value)} /></dd>
          </dl>
          <p className="muted small">Host's address: only for a session shared on a local network (the address and port the host's Share session shows). Leave it empty for a link or a code through a relay.</p>
          {text && !inv && <p className="error-text">{address.trim() ? 'That is not an address and a code: check them with the host.' : 'That is not an invitation: ask the host for the link again.'}</p>}
          {blocked && <p className="error-text" role="alert">{BLOCKED_HERE}</p>}
        </div>
        <footer className="dialog-foot">
          <button type="button" className="btn primary" disabled={!inv || blocked || !name.trim()} onClick={() => inv && join(inv, name)} data-i18n-ctx="session">Join</button>
          <button type="button" className="btn" onClick={close}>Cancel</button>
        </footer>
      </div>
    </div>
  );
}

/** A link opened before one's name is known: asked once, then the session. */
export function JoinGate({ onJoin }: { onJoin: () => void }) {
  const [name, setName] = useState(savedName());
  const go = () => { saveName(name); useUi.setState({ screen: 'workspace' }); onJoin(); };
  return (
    <div className="start join-gate">
      <section className="start-left">
        <h1 className="start-brand">Lapin</h1>
        <p className="muted">You are invited to work in a project together.</p>
        <label className="field-line"><span className="eyebrow">Your name</span><input value={name} autoFocus placeholder="as the others see you" onChange={(e) => setName(e.target.value)} onKeyDown={(e) => { if (e.key === 'Enter' && name.trim()) go(); }} /></label>
        <button type="button" className="btn primary big" disabled={!name.trim()} onClick={go} data-i18n-ctx="session"><Users size={18} />Join</button>
        <p className="muted small">The project stays on the host's computer; what you see comes from it, encrypted on the way.</p>
        <button type="button" className="link small" onClick={leave}>Open Lapin on its own instead</button>
      </section>
    </div>
  );
}

export function Avatar({ p, size = 22 }: { p: Participant; size?: number }) {
  return <span className="avatar" style={{ background: p.color, width: size, height: size, fontSize: size * 0.45 }} title={`${p.name}${p.host ? ' · host' : p.role === 'viewer' ? ' · viewer' : ''}`}>{initials(p.name)}</span>;
}

/** The top bar's participants: while shared or joined, each with their colour; a click goes to the view they look at. */
export function Participants() {
  const participants = useShare((s) => s.participants);
  const welcome = useShare((s) => s.welcome);
  const sharing = useShare((s) => s.status?.active);
  if (participants.length < 2 && !isGuest() && !sharing) return null;
  const me = welcome?.id ?? 'me';
  const follow = (p: Participant) => {
    const at = p.presence;
    if (at.view === 'plan' && at.storeyId) useUi.setState({ view: 'plan', storeyId: at.storeyId, planViewId: at.planViewId ?? null });
    else if (at.view === '3d') useUi.setState({ view: '3d' });
    notify(`${p.name} is ${at.view === 'plan' ? 'in this plan' : at.view === '3d' ? 'in 3D' : 'here'}.`);
  };
  return (
    <span className="participants" aria-label="In the session">
      {participants.map((p) => (
        <button type="button" key={p.id} className={`participant${p.id === me ? ' me' : ''}`} onClick={() => p.id !== me && follow(p)} title={`${p.name}${p.id === me ? ' (you)' : ''}${p.host ? ' · host' : ` · ${p.role}`}`} aria-label={`${p.name}${p.id === me ? ' (you)' : ''}${p.host ? ' · host' : ` · ${p.role}`}`}>
          <Avatar p={p} />
        </button>
      ))}
      {!isGuest() && <button type="button" className="icon mini" title="Share session" aria-label="Share session" onClick={() => useUi.setState({ dialog: 'share' })}><Users size={14} /></button>}
    </span>
  );
}

/** A guest's bar: whose session this is, their role, Leave; and why it ended, when it has. */
export function GuestBar() {
  const welcome = useShare((s) => s.welcome);
  const ended = useShare((s) => s.ended);
  const connected = useSession((s) => s.connected);
  if (!isGuest()) return null;
  if (ended) {
    return (
      <div className="dialog-backdrop">
        <div data-enter="own" className="dialog" role="alertdialog" aria-label="Session ended">
          <header className="dialog-head"><span className="panel-title">The session ended</span></header>
          <div className="dialog-body"><p>{ended}</p></div>
          <footer className="dialog-foot"><button type="button" className="btn primary" onClick={leave}>Back to Lapin</button></footer>
        </div>
      </div>
    );
  }
  return (
    <Docked at="bc" order={6}>
    <div data-overlay="guest-bar" className="guest-bar" role="status">
      <Users size={13} />
      {welcome ? <span>In {welcome.host}'s session{welcome.role === 'viewer' ? ', to look' : ''}</span> : <span>Joining {invitation() ? 'the session' : ''}…</span>}
      {!connected && welcome && <span className="muted">· reconnecting…</span>}
      <button type="button" className="link small" onClick={leave}><LogOut size={12} /> Leave</button>
    </div>
    </Docked>
  );
}

/** What this window shows the others as it changes: the view it is in, the storey and plan, the selection (the cursor comes from the plan itself). */
export function PresenceReporter() {
  useEffect(() => {
    const send = () => {
      const s = useUi.getState();
      reportPresence({ view: s.view, storeyId: activeStorey()?.id ?? null, planViewId: s.planViewId ?? null, selection: s.selected.slice(0, 500), ...(s.view === 'plan' ? {} : { cursor: null }) });
    };
    send();
    const off = [useUi.subscribe(send), useShare.subscribe((s, prev) => { if (s.participants.length !== prev.participants.length) send(); })];
    return () => off.forEach((f) => f());
  }, []);
  return null;
}
