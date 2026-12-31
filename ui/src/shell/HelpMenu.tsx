/**
 * Ask Me (the rabbit beside the ?) and the help menu (?): Ask Lapin (the FAQ, also on F1), the user guide
 * (lapinbim.com/docs, docs/user), report an issue (it
 * reaches Ciuntuc BIM Studio with the app's last errors attached; a reply
 * only when asked for, read in Messages: replies.ts), the
 * forum (and a new topic on it), the community on Skool, the site, updates (the desktop app), About Lapin
 * (open source, MIT, helpware), the version.
 */

import { useEffect, useRef, useState } from 'react';
import { useMenuOpen } from './openMenu';
import { Copy, HelpCircle, X } from 'lucide-react';
import { notify } from '../app/store';
import { useSession } from '../engine/session';
import { RECENT, openForumTopic, openLink, reportParams, sendReport, useReportRequest, type ReportStart } from './support';
import { contactFor, useReplies } from './replies';
import { MessagesDialog } from './MessagesDialog';
import { useDialogFocus, useEscapeClose } from './dialogFocus';
import { isGuest } from '../engine/share';
import { isDesktop } from '../engine/files';
import { checkForUpdates } from '../app/updates';
import { collectDiagnostics, diagnosticsText } from '../app/diagnostics';
import { exportPerfLog } from '../viewport/perfExport';
import { LANGUAGES, setLang, useLang } from '../i18n';
import { BunnyIcon } from '../icons';
import { modules, productInfo, replacements } from '../platform/modules';
import { lazyPart } from '../platform/lazyPart';
import { openOnboarding } from '../app/onboarding';
import { MenuSub } from './MenuSub';
import { resetPreferences, restartInSafeMode, restartNormally, useSafeMode } from '../app/safeMode';
import { RESET_QUESTION } from './SafeModeBand';
import { confirmAction } from './prompts';
import { ASK_LAPIN_EVENT, bindingText, runCommand } from '../app/commands';
import { ConnectAgentDialog } from './ConnectAgentDialog';
import { NATIVE_HELP_EVENT, type NativeHelpAction } from './nativeMenuState';

// Ask Lapin and its answers (help/faq.ts), fetched the first time it is opened.
const AskDialog = lazyPart(() => import('../help/AskDialog').then((m) => m.AskDialog), { title: 'Ask Lapin' });


/** An image shrunk to at most 1600 px on its longer side, as a JPEG data URL. */
async function shrink(file: File): Promise<string> {
  const bitmap = await createImageBitmap(file);
  const scale = Math.min(1, 1600 / Math.max(bitmap.width, bitmap.height));
  const canvas = document.createElement('canvas');
  canvas.width = Math.round(bitmap.width * scale);
  canvas.height = Math.round(bitmap.height * scale);
  canvas.getContext('2d')!.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
  return canvas.toDataURL('image/jpeg', 0.85);
}


function ReportDialog({ onClose, start }: { onClose: () => void; start?: ReportStart }) {
  const [kind, setKind] = useState<'bug' | 'idea' | 'question'>(start?.kind ?? 'bug');
  const [title, setTitle] = useState(start?.title ?? '');
  const [description, setDescription] = useState(start?.description ?? '');
  const [expected, setExpected] = useState('');
  const [email, setEmail] = useState('');
  const [screenshot, setScreenshot] = useState<string | null>(null);
  // A reply is asked for, never assumed: off by default, the nickname remembered from the last time.
  const [reply, setReply] = useState(false);
  const [nickname, setNickname] = useState(() => useReplies.getState().settings?.nickname ?? '');
  const [busy, setBusy] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);
  const focus = useDialogFocus<HTMLDivElement>();
  const send = async () => {
    setBusy(true); setProblem(null);
    try {
      const contact = await contactFor(reply, nickname);
      const number = await sendReport(reportParams({ kind, title, description, expected, email, screenshot }, RECENT, `${window.innerWidth}×${window.innerHeight} @${window.devicePixelRatio}`, contact));
      notify(reply ? `Thank you: report #${number} is on its way. Replies will appear in Help → Messages.` : `Thank you: report #${number} is on its way.`);
      onClose();
    } catch (e) {
      setProblem(e instanceof Error ? e.message : String(e));
    } finally { setBusy(false); }
  };
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Report an issue" tabIndex={-1} ref={focus}>
      <div className="dialog">
        <header className="dialog-head">
          <span className="panel-title">Report an issue</span>
          <button type="button" className="icon" onClick={onClose} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body report">
          <div className="tabs-inline">
            {(['bug', 'idea', 'question'] as const).map((k) => <button key={k} type="button" className={`tab-chip${kind === k ? ' on' : ''}`} onClick={() => setKind(k)}>{k === 'bug' ? 'Something is wrong' : k === 'idea' ? 'An idea' : 'A question'}</button>)}
          </div>
          <label className="field-line"><span className="eyebrow">Title</span><input value={title} onChange={(e) => setTitle(e.target.value)} placeholder="In a few words" /></label>
          <label className="field-line"><span className="eyebrow">What happened</span><textarea rows={5} value={description} onChange={(e) => setDescription(e.target.value)} /></label>
          {kind === 'bug' && <label className="field-line"><span className="eyebrow">What you expected</span><textarea rows={2} value={expected} onChange={(e) => setExpected(e.target.value)} /></label>}
          <label className="field-line"><span className="eyebrow">E-mail (optional)</span><input type="email" value={email} onChange={(e) => setEmail(e.target.value)} /></label>
          <label className="field-line"><span className="eyebrow">Screenshot (optional)</span>
            <input type="file" accept="image/png,image/jpeg" onChange={(e) => {
              const f = e.target.files?.[0];
              setProblem(null);
              // A file the browser cannot decode (not really a PNG or JPEG) is said here, not left as an error.
              if (f) void shrink(f).then(setScreenshot, () => { setScreenshot(null); setProblem(`${f.name} could not be read as a picture: attach a PNG or JPEG screenshot (or send the report without one).`); });
              else setScreenshot(null);
            }} /></label>
          {!isGuest() && <label className="check-line"><input type="checkbox" checked={reply} onChange={(e) => setReply(e.target.checked)} /><span>I'd like a reply</span></label>}
          {reply && <>
            <label className="field-line"><span className="eyebrow">Nickname (optional)</span><input value={nickname} maxLength={40} onChange={(e) => setNickname(e.target.value)} placeholder="How we greet you" /></label>
            <p className="muted small reply-note">We keep your nickname and the report. Replies show only in Lapin (Help → Messages); delete them any time; kept 12 months after the last message.</p>
          </>}
          <p className="muted small">The app's version and its last {RECENT.length} error message(s) go with the report.</p>
          {problem && <p className="error-text" role="alert">{problem}</p>}
          <div className="row">
            <span className="grow" />
            <button type="button" className="btn" onClick={onClose}>Cancel</button>
            <button type="button" className="btn primary" disabled={busy || !title.trim() || !description.trim()} onClick={() => void send()}>{busy ? 'Sending…' : 'Send'}</button>
          </div>
        </div>
      </div>
    </div>
  );
}

/**
 * With `bar`, the Help menu of the Classic menus (shell/ClassicMenuBar.tsx): the same entries and dialogs, opened from that bar's own
 * title button (`button`), by its keys (`onKey`, `popRef`); no Ask Me, and F1 and the reports asked for stay with the top bar's own.
 */
export interface HelpInBar { button: React.ReactNode; onKey: (e: React.KeyboardEvent<HTMLDivElement>) => void; popRef: (el: HTMLDivElement | null) => void }

export function HelpMenu({ bar }: { bar?: HelpInBar } = {}) {
  const [openHere, setOpenHere] = useState(false);
  const shared = useMenuOpen('classic:help');
  const inBar = !!bar;
  const open = inBar ? shared.open : openHere;
  const setOpen = bar ? shared.set : setOpenHere;
  const [report, setReport] = useState<ReportStart | true | false>(false);
  const [asking, setAsking] = useState(false);
  const [about, setAbout] = useState(false);
  const [messages, setMessages] = useState(false);
  const [agent, setAgent] = useState(false);
  // Messages: offered once this device has a key (a reply was asked for once), never to a guest of a shared session.
  const hasKey = useReplies((s) => s.settings !== null) && !isGuest();
  const unread = useReplies((s) => s.unread);
  const safeOn = useSafeMode((s) => s.on);
  const info = useSession((s) => s.info);
  const lang = useLang((s) => s.lang);
  // A report asked for elsewhere (a part of the window that stopped): its form, filled in.
  const asked = useReportRequest((s) => s.start);
  useEffect(() => { if (asked && !inBar) { setReport(asked); useReportRequest.setState({ start: null }); } }, [asked, inBar]);
  // F1 (the command Help: Ask Lapin, rebindable): Ask Lapin, from anywhere.
  useEffect(() => {
    if (inBar) return;
    const onAsk = () => setAsking(true);
    window.addEventListener(ASK_LAPIN_EVENT, onAsk);
    return () => window.removeEventListener(ASK_LAPIN_EVENT, onAsk);
  }, [inBar]);
  // The macOS menu bar's Help menu and application menu open these dialogs (shell/nativeMenuSync.ts).
  useEffect(() => {
    if (inBar) return;
    const onNative = (e: Event) => {
      const a = (e as CustomEvent<NativeHelpAction>).detail;
      if (a === 'ask') setAsking(true); else if (a === 'report') setReport(true); else if (a === 'about') setAbout(true); else if (a === 'messages') setMessages(true); else if (a === 'agent') setAgent(true);
    };
    window.addEventListener(NATIVE_HELP_EVENT, onNative);
    return () => window.removeEventListener(NATIVE_HELP_EVENT, onNative);
  }, [inBar]);
  const ref = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (!open) return;
    const away = (e: MouseEvent) => { if (!ref.current?.contains(e.target as Node)) setOpen(false); };
    window.addEventListener('mousedown', away);
    return () => window.removeEventListener('mousedown', away);
  }, [open]); // eslint-disable-line react-hooks/exhaustive-deps
  return (
    <>
    {!bar && <button type="button" className="ask-me" title="Ask Lapin how to do something (F1)" onClick={() => setAsking(true)}><BunnyIcon size={17} /><span data-no-i18n>Ask Me</span></button>}
    <div className={bar ? 'help-menu menu-host classic-menu' : 'help-menu'} ref={ref}>
       {bar ? bar.button : <button type="button" className="icon" title="Help: ask Lapin (F1), report an issue, community" onClick={() => setOpen(!open)}><HelpCircle size={15} />{hasKey && unread > 0 && <span className="badge" data-no-i18n>{unread}</span>}</button>}
      {open && (
        <div className={bar ? 'menu-pop from-left' : 'menu-pop'} role="menu" ref={bar?.popRef} onKeyDown={bar?.onKey}>
          <button type="button" role="menuitem" onClick={() => { setOpen(false); setAsking(true); }}>Ask Lapin…<kbd>{bindingText('app.askLapin')}</kbd></button>
          <button type="button" role="menuitem" onClick={() => { setOpen(false); openOnboarding('role'); }}>Interactive missions…</button>
          <button type="button" role="menuitem" onClick={() => { setOpen(false); openLink('guide'); }}>User guide</button>
          <button type="button" role="menuitem" onClick={() => { setOpen(false); runCommand('app.shortcuts'); }}>Keyboard shortcuts…</button>
          <button type="button" role="menuitem" onClick={() => { setOpen(false); setReport(true); }}>Report an issue…</button>
          {hasKey && <button type="button" role="menuitem" onClick={() => { setOpen(false); setMessages(true); }}><span>Messages…</span>{unread > 0 && <span className="badge" data-no-i18n>{unread}</span>}</button>}
          <button type="button" role="menuitem" onClick={() => { setOpen(false); openLink('forum'); }}>Forum</button>
          <button type="button" role="menuitem" onClick={() => { setOpen(false); openForumTopic(); }}>Ask on the forum…</button>
          <button type="button" role="menuitem" onClick={() => { setOpen(false); openLink('community'); }}>Community (Skool)</button>
          <button type="button" role="menuitem" onClick={() => { setOpen(false); openLink('site'); }}>lapinbim.com</button>
          {isDesktop() && <button type="button" role="menuitem" onClick={() => { setOpen(false); setAgent(true); }}>Connect an AI agent…</button>}
          {isDesktop() && <button type="button" role="menuitem" onClick={() => { setOpen(false); void checkForUpdates(true); }}>Check for updates…</button>}
          <MenuSub label="Language" toLeft>
            <div className="menu-langs" role="group" aria-label="Language" data-no-i18n>
              {LANGUAGES.map((l) => (
                <button key={l.id} type="button" role="menuitemradio" aria-checked={lang === l.id} className={lang === l.id ? 'on' : ''}
                  onClick={() => { setOpen(false); setLang(l.id); }}>{l.name}</button>
              ))}
            </div>
          </MenuSub>
          {/* Break the glass (report 172, decision 1273): a start with no extensions and the default workspace, or the preferences reset. */}
          <MenuSub label="Troubleshoot" toLeft>
            {safeOn
              ? <button type="button" role="menuitem" data-action="help-restart-normal" onClick={() => { setOpen(false); void restartNormally(); }}>Restart normally</button>
              : <button type="button" role="menuitem" data-action="help-safe-mode" title="Lapin starts again with no extensions and its default workspace and preferences; yours are kept for the next normal start" onClick={() => { setOpen(false); void restartInSafeMode(); }}>Restart in safe mode</button>}
            <button type="button" role="menuitem" data-action="help-reset-prefs" onClick={async () => { setOpen(false); if (await confirmAction(RESET_QUESTION)) void resetPreferences(); }}>Reset preferences…</button>
          </MenuSub>
          <button type="button" role="menuitem" onClick={() => { setOpen(false); setAbout(true); }}>About Lapin…</button>
          <span className="muted small menu-note">Lapin {info?.engineVersion ?? ''}</span>
        </div>
      )}
      {asking && <AskDialog onClose={() => setAsking(false)}
        onReport={(q) => { setAsking(false); setReport(q ? { kind: 'question', title: q.length > 80 ? `${q.slice(0, 77)}…` : q, description: q } : true); }} />}
      {agent && <ConnectAgentDialog onClose={() => setAgent(false)} />}
      {messages && <MessagesDialog onClose={() => setMessages(false)} />}
      {about && <AboutDialog version={info?.engineVersion} overrides={info?.overrides} onClose={() => setAbout(false)} />}
      {report && <ReportDialog onClose={() => setReport(false)} start={report === true ? undefined : report} />}
    </div>
    </>
  );
}

/**
 * About Lapin: its version, that it is open source (MIT) with a link to the
 * code, and helpware: if Lapin helps, we encourage (never require) helping
 * anyone who needs it, in any way; Lapin asks nothing and takes no donations.
 */
/** What a replacement is, as About names it. */
const REPLACED: Record<string, string> = { tool: 'Tool', dialog: 'Dialog', view: 'View', fileAction: 'File action', command: 'Command', query: 'Query' };

/**
 * What this edition's modules replace (docs/overrides.md): the interface's tools, dialogs, views and File actions, the
 * engine's commands and queries, each with the module that replaces it. Nothing in Lapin's own editions: then not shown.
 */
function Replaced({ overrides }: { overrides?: { kind: string; name: string; module: string }[] }) {
  const rows = [...replacements.map((r) => ({ kind: r.kind, id: r.id, module: r.module })), ...(overrides ?? []).map((o) => ({ kind: o.kind, id: o.name, module: o.module }))];
  if (rows.length === 0) return null;
  return (
    <>
      <h4>Replaced by modules</h4>
      <p className="muted small">This edition's modules change what these do.</p>
      <ul className="about-replaced">
        {rows.map((r, i) => <li key={i}><span>{REPLACED[r.kind] ?? r.kind}</span> <code data-no-i18n>{r.id}</code> <span className="muted">by</span> <code data-no-i18n>{r.module}</code></li>)}
      </ul>
    </>
  );
}

/**
 * What renders Lapin here (issue #183): the graphics chip, software rendering, the webview and, on Linux, the session,
 * with Copy to paste it into a report or an issue (diagnostics.ts; reports carry it too).
 */
function GraphicsInfo({ version }: { version?: string }) {
  const [text, setText] = useState<string | null>(null);
  useEffect(() => {
    let live = true;
    void collectDiagnostics().then((d) => { if (live) setText(`Lapin ${version ?? ''}\n${diagnosticsText(d)}`); }, () => { if (live) setText(''); });
    return () => { live = false; };
  }, [version]);
  const copy = () => { if (text) void navigator.clipboard?.writeText(text).then(() => notify('Copied.'), () => notify('Select it and copy it by hand.')); };
  return (
    <>
      <h4>Graphics and system</h4>
      <p className="muted small">What draws Lapin on this computer. Copy it into a report or an issue about slowness or display problems.</p>
      <pre className="about-diag" data-no-i18n>{text ?? '…'}</pre>
      <button type="button" className="btn" disabled={!text} onClick={copy}><Copy size={13} /> Copy</button>
      {' '}<button type="button" className="btn" onClick={() => void exportPerfLog(version ?? '')}>Export performance log</button>
    </>
  );
}

function AboutDialog({ version, overrides, onClose }: { version?: string; overrides?: { kind: string; name: string; module: string }[]; onClose: () => void }) {
  const focus = useDialogFocus<HTMLDivElement>();
  useEscapeClose(onClose);
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="About Lapin" tabIndex={-1} ref={focus}>
      <div className="dialog about">
        <header className="dialog-head">
          <span className="panel-title">About Lapin</span>
          <button type="button" className="icon" onClick={onClose} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          <p className="about-name"><BunnyIcon size={22} /><b>Lapin</b> <span className="muted" data-no-i18n>{version ?? ''}</span></p>
          <p>A classic BIM modeller built natively on IFC, by Ciuntuc BIM Studio.</p>
          <p>Lapin is free and open source, under the MIT licence. <button type="button" className="link" onClick={() => openLink('source')}>Source code on GitHub</button></p>
          <h4>This edition</h4>
          <p className="muted small">{productInfo.name}: {modules.map((m) => m.name).join(' · ')}</p>
          <h4>Helpware</h4>
          <p>If Lapin helps you in any way, we encourage you, without obliging you, to help anyone who needs help, in any way you can: your time, your skills, a hand to someone nearby, a gift to people or a cause you trust.</p>
          <p className="muted small">Lapin asks nothing for itself and takes no donations. This is a request, not a condition of the licence.</p>
          <Replaced overrides={overrides} />
          <GraphicsInfo version={version} />
        </div>
      </div>
    </div>
  );
}
