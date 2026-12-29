/**
 * The Assistant panel (docs/plan-assistant.md), the desktop's only: a chat
 * with a local model (Ollama) that reads the project through a few tools,
 * makes short reports, and proposes property values the user reviews and
 * applies here. What the model writes is shown as it is (not translated).
 */

import { Fragment, useEffect, useRef, useState } from 'react';
import { Bot, Check, ChevronRight, Download, MessageSquarePlus, RefreshCw, Send, Settings2, Square, TriangleAlert, Wrench } from 'lucide-react';
import { applyChanges, newChat, rejectChanges, send, stop, toggleActionRow, toggleAll, toggleChange, useAssistant, type ChatEntry } from './store';
import { checkStatus, DEFAULT_CODE_MODELS, defaultModel, fetchTransport, loopbackUrl, parseModelList, saveSettings, shellTransport, transportFor, useAssistantSettings, visionCapable, type OllamaStatus } from './ollama';
import { tableCsv, type Table } from './tools';
import { cleanText } from './loop';
import { Markdown } from './Markdown';
import type { ChangeRow, ProposedAction, Scalar } from './changeset';
import { assistantToolSets } from '../platform/modules';
import { isDesktop, safeFileName, saveFile } from '../engine/files';
import { useSession } from '../engine/session';
import { notify, select } from '../app/store';
import { t, useLang } from '../i18n';

const EXAMPLES = [
  'How many walls are there per storey, and their total length?',
  'Doors wider than 1 m: give them FireRating EI30.',
  'Which doors have no fire rating?',
];

function useStatus(): [OllamaStatus | null, () => void] {
  const { url, model } = useAssistantSettings();
  const [status, setStatus] = useState<OllamaStatus | null>(null);
  const check = () => {
    const t = transportFor(location.origin, isDesktop()) === 'shell' ? shellTransport() : fetchTransport();
    void checkStatus(t, url, model).then((s) => {
      setStatus(s);
      // No model chosen yet, or one no longer installed: the best one there is.
      if (s.running && (!model || !s.models.includes(model))) { const m = defaultModel(s.models); if (m && m !== model) saveSettings({ model: m }); }
    });
  };
  useEffect(check, [url, model]);
  return [status, check];
}

function Settings({ status, recheck }: { status: OllamaStatus | null; recheck: () => void }) {
  const { url, model } = useAssistantSettings();
  const [address, setAddress] = useState(url);
  const bad = loopbackUrl(address) === null;
  return (
    <div className="assistant-settings pad">
      <label className="assistant-field">
        <span>Ollama address</span>
        <input value={address} onChange={(e) => setAddress(e.target.value)} spellCheck={false}
          onBlur={() => { const u = loopbackUrl(address); if (u) { setAddress(u); saveSettings({ url: u }); } }}
          onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />
      </label>
      {bad && <p className="assistant-warn">Only Ollama on this computer: http://127.0.0.1 and its port.</p>}
      <label className="assistant-field">
        <span>Model</span>
        <select value={model ?? ''} onChange={(e) => saveSettings({ model: e.target.value || null })} disabled={!status?.models.length}>
          {!status?.models.length && <option value="">—</option>}
          {status?.models.map((m) => <option key={m} value={m}>{m}</option>)}
        </select>
      </label>
      <p className="muted small">qwen3-coder:30b is the best tested (fast, reliable with tools); gemma4:12b runs on less memory. Install one with: ollama pull qwen3-coder:30b</p>
      <CodeModels />
      <VisionModel status={status} />
      <div className="assistant-status-row"><Status status={status} /><button type="button" className="icon mini" title="Check again" aria-label="Check again" onClick={recheck}><RefreshCw size={12} /></button></div>
    </div>
  );
}

/** The Python notebook's coding models, best first (decision 901): the user's list, or the built-in one when left empty. */
function CodeModels() {
  const codeModels = useAssistantSettings((s) => s.codeModels);
  const [text, setText] = useState((codeModels ?? []).join(', '));
  return (
    <label className="assistant-field" title="The models the Python notebook's AI cells look for, best first: the first one installed is used. Empty: Lapin's own list">
      <span>Coding models</span>
      <input value={text} placeholder={DEFAULT_CODE_MODELS.join(', ')} spellCheck={false} data-field="assistant-code-models"
        onChange={(e) => setText(e.target.value)}
        onBlur={() => { const list = parseModelList(text); setText(list.join(', ')); saveSettings({ codeModels: list.length ? list : null }); }}
        onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />
    </label>
  );
}

/**
 * The model that looks at pictures of scan candidates (Scan to BIM's vision hints, S5): none by default (hints off, nothing sent);
 * one Ollama lists with the vision capability, else a warning and no hints.
 */
function VisionModel({ status }: { status: OllamaStatus | null }) {
  const { url, visionModel } = useAssistantSettings();
  const [sees, setSees] = useState<boolean | null>(null);
  useEffect(() => {
    setSees(null);
    if (!visionModel || !status?.running) return;
    const t = transportFor(location.origin, isDesktop()) === 'shell' ? shellTransport() : fetchTransport();
    let live = true;
    void visionCapable(t, url, visionModel).then((v) => { if (live) setSees(v); });
    return () => { live = false; };
  }, [url, visionModel, status?.running]);
  return (
    <>
      <label className="assistant-field" title="A model that sees pictures, for hints on what scan candidates are (a door, a cupboard, a fireplace…): optional, on this computer only">
        <span>Vision model</span>
        <select value={visionModel ?? ''} data-field="assistant-vision-model" onChange={(e) => saveSettings({ visionModel: e.target.value || null })}>
          <option value="">None</option>
          {status?.models.map((m) => <option key={m} value={m}>{m}</option>)}
        </select>
      </label>
      {visionModel && sees === false && <p className="assistant-warn">This model cannot see pictures: choose another, or None.</p>}
    </>
  );
}

function Status({ status }: { status: OllamaStatus | null }) {
  if (!status) return <span className="muted small">Looking for Ollama…</span>;
  if (!status.running) return <span className="assistant-warn">Ollama is not running: start it with `ollama serve` or the Ollama app.</span>;
  if (!status.models.length) return <span className="assistant-warn">Ollama has no model: install one with `ollama pull qwen3-coder:30b`.</span>;
  if (status.tools === false) return <span className="assistant-warn">This model cannot use tools: choose another.</span>;
  return <span className="assistant-ok small">Ollama is running</span>;
}

const saveCsv = (t: Table): void => { void saveFile(new TextEncoder().encode(tableCsv(t)), `${safeFileName(t.title, 'report')}.csv`, 'text/csv'); };

const PREVIEW_ROWS = 12;

function TableCard({ table }: { table: Table }) {
  const [all, setAll] = useState(false);
  const rows = all ? table.rows : table.rows.slice(0, PREVIEW_ROWS);
  // The id column is for the model; the user reads names.
  const cols = table.columns.map((c, i) => [c, i] as const).filter(([c]) => c !== 'id');
  return (
    <div className="assistant-table">
      <div className="assistant-table-head">
        <span className="small">{table.title}</span>
        <span className="muted small">{table.rows.length} row(s)</span>
        <button type="button" className="icon mini" title="Export CSV" aria-label="Export CSV" onClick={() => saveCsv(table)}><Download size={12} /></button>
      </div>
      <div className="assistant-table-scroll" data-no-i18n>
        <table>
          <thead><tr>{cols.map(([c]) => <th key={c}>{c}</th>)}</tr></thead>
          <tbody>{rows.map((r, i) => <tr key={i}>{cols.map(([c, j]) => <td key={c}>{r[j] === null ? '' : String(r[j])}</td>)}</tr>)}</tbody>
        </table>
      </div>
      {table.rows.length > PREVIEW_ROWS && <button type="button" className="link small" onClick={() => setAll(!all)}>{all ? 'Fewer rows' : 'All rows'}</button>}
    </div>
  );
}

function Entry({ e }: { e: ChatEntry }) {
  if (e.role === 'user') return <div className="assistant-msg user" data-no-i18n>{e.text}</div>;
  return (
    <div className="assistant-msg">
      {e.tools.length > 0 && (
        <ul className="assistant-tools">
          {e.tools.map((t, i) => <li key={i} className={t.error ? 'err' : undefined} title={`${t.name} ${t.args ?? ''}`}><Wrench size={11} /> {t.summary}</li>)}
        </ul>
      )}
      {e.text && <div className="assistant-text" data-no-i18n><Markdown text={cleanText(e.text)} /></div>}
      {e.tables.map((t, i) => <TableCard key={i} table={t} />)}
      {e.error && <p className="assistant-warn"><TriangleAlert size={12} /> {e.error}</p>}
      {e.seconds != null && <p className="muted small assistant-meta">{e.speed ? `${Math.round(e.speed)} tok/s · ` : ''}{e.seconds.toFixed(1)} s</p>}
    </div>
  );
}

const show = (v: Scalar | null) => (v === null ? '—' : typeof v === 'boolean' ? (v ? 'yes' : 'no') : String(v));

function Changeset({ rows, actions }: { rows: ChangeRow[]; actions: ProposedAction[] }) {
  const actionRows = actions.flatMap((a) => a.rows);
  const accepted = rows.filter((r) => r.accepted).length + actionRows.filter((r) => r.accepted).length;
  const total = rows.length + actionRows.length;
  return (
    <div className="assistant-changes" data-testid="assistant-changes">
      <div className="assistant-table-head">
        <span className="small strong">Proposed changes</span>
        <span className="muted small">{`${accepted} of ${total} ticked`}</span>
      </div>
      {rows.length > 0 && <div className="assistant-table-scroll">
        <table>
          <thead><tr>
            <th><input type="checkbox" aria-label="Select all" checked={accepted === total} onChange={(e) => toggleAll(e.target.checked)} /></th>
            <th>Element</th><th>Property</th>
          </tr></thead>
          <tbody>
            {rows.map((r) => (
              <tr key={r.key}>
                <td><input type="checkbox" checked={r.accepted} onChange={() => toggleChange(r.key)} /></td>
                <td data-no-i18n><button type="button" className="link" title="Select it" onClick={() => select(r.id)}>{r.element}</button></td>
                <td data-no-i18n className="assistant-change">
                  <span className="muted small">{r.pset ?? 'Lapin_Parameters'}</span>
                  <span>{r.name}: <span className="muted">{show(r.old)}</span> <ChevronRight size={10} /> <strong>{show(r.value)}</strong></span>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>}
      {actions.map((a) => <ActionTable key={a.key} action={a} all={rows.length === 0 && actions.length === 1 ? { checked: accepted === total } : null} />)}
      <div className="assistant-actions">
        <button type="button" className="btn primary" disabled={!accepted} onClick={() => void applyChanges().then((ok) => { if (ok) notify(actionRows.length ? t('Applied: one step to undo.') : `${accepted} value(s) applied: one step to undo.`); })}><Check size={13} />Apply</button>
        <button type="button" className="btn" onClick={rejectChanges}>Reject</button>
      </div>
    </div>
  );
}

/** What a module's tool proposed (elements from a scan): its rows to tick, a row clicked shown in the views. */
function ActionTable({ action, all }: { action: ProposedAction; all: { checked: boolean } | null }) {
  return (
    <div className="assistant-table-scroll" data-testid="assistant-action" data-action={action.key}>
      <table>
        <thead><tr>
          <th>{all ? <input type="checkbox" aria-label="Select all" checked={all.checked} onChange={(e) => toggleAll(e.target.checked)} /> : null}</th>
          <th colSpan={2}>{action.title}</th>
        </tr></thead>
        <tbody>
          {action.rows.map((r) => (
            <tr key={r.key} data-action-row={r.key}>
              <td><input type="checkbox" checked={r.accepted} onChange={() => toggleActionRow(action.key, r.key)} /></td>
              <td>{action.focus ? <button type="button" className="link" title="Show it in the views" onClick={() => action.focus!(r.key)}>{r.label}</button> : r.label}</td>
              <td data-no-i18n className="muted small">{r.detail}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export function AssistantPanel() {
  const { entries, busy, changes, actions } = useAssistant();
  useLang((s) => s.lang); // the placeholder (a textarea's, which the translator leaves) follows the language
  const model = useAssistantSettings((s) => s.model);
  const [status, recheck] = useStatus();
  const [settings, setSettings] = useState(false);
  const [text, setText] = useState('');
  // The modules' tools there are now (a point cloud linked: the scan's), for the intro's examples; asked again as the model changes.
  useSession((s) => s.nodes);
  const sets = entries.length === 0 ? assistantToolSets() : [];
  const list = useRef<HTMLDivElement>(null);
  useEffect(() => { list.current?.scrollTo({ top: list.current.scrollHeight }); }, [entries, changes.length, actions.length]);
  const ready = !!status?.running && !!model && status.models.includes(model);
  const ask = (q: string) => { if (!ready || busy) return; setText(''); void send(q); };
  // An example goes in the language the interface shows it in, so the answer comes in it too.
  const example = (q: string) => ask(t(q));
  return (
    <aside className="panel assistant" aria-label="Assistant" data-testid="assistant-panel">
      <div className="panel-head assistant-head">
        <span className="eyebrow">Assistant</span>
        <span className="panel-title" data-no-i18n>{model ?? '—'}</span>
        <span className="assistant-head-tools">
          <button type="button" className="icon mini" title="New chat" aria-label="New chat" onClick={newChat} disabled={!entries.length}><MessageSquarePlus size={13} /></button>
          <button type="button" className={`icon mini${settings ? ' on' : ''}`} title="Assistant settings" aria-label="Assistant settings" onClick={() => setSettings(!settings)}><Settings2 size={13} /></button>
        </span>
      </div>
      {(settings || !ready) && <Settings status={status} recheck={recheck} />}
      <div className="assistant-list" ref={list}>
        {entries.length === 0 && (
          <div className="assistant-intro pad">
            <p className="muted small"><Bot size={13} /> A local model on this computer reads the project, answers and makes short reports. It proposes property values for you to apply; it never changes the geometry and never deletes anything.</p>
            {sets.some((x) => x.id === 'scan') && <p className="muted small">With a point cloud linked, it also finds walls, floors, doors and windows in the scan and proposes them for you to tick and apply.</p>}
            {[...EXAMPLES, ...sets.flatMap((x) => x.examples ?? [])].map((q) => <button type="button" key={q} className="assistant-example" disabled={!ready} onClick={() => example(q)}>{q}</button>)}
          </div>
        )}
        {entries.map((e, i) => <Fragment key={i}><Entry e={e} /></Fragment>)}
        {busy && entries[entries.length - 1]?.text === '' && <p className="muted small pad assistant-thinking">Thinking…</p>}
        {(changes.length > 0 || actions.length > 0) && <Changeset rows={changes} actions={actions} />}
      </div>
      <form className="assistant-input" onSubmit={(e) => { e.preventDefault(); ask(text); }}>
        <textarea value={text} rows={2} placeholder={t(ready ? 'Ask about the project' : 'Ollama is needed: see the settings above')} disabled={!ready}
          onChange={(e) => setText(e.target.value)}
          onKeyDown={(e) => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); ask(text); } e.stopPropagation(); }} />
        {busy
          ? <button type="button" className="icon" title="Stop" aria-label="Stop" onClick={stop}><Square size={14} /></button>
          : <button type="submit" className="icon" title="Send" aria-label="Send" disabled={!ready || !text.trim()}><Send size={14} /></button>}
      </form>
    </aside>
  );
}

export default AssistantPanel;
