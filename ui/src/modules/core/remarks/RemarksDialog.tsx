/**
 * Manage → Remarks…: the remarks on the model as BCF topics (docs/plan-cde.md,
 * stage 2). The list with its filters (status, priority, assignee, open only,
 * a text); a remark's fields, its snapshot and its comments; a remark opened
 * at its viewpoint in the 3D view (camera, selection, section planes); a
 * comment, with or without the view as it is now; a new remark from the 3D
 * view with a snapshot taken from it; Import BCF… and Export BCF… (all, the
 * open ones, the one selected; 2.1 or 3.0) through the file pickers the IFC
 * import and export use. A project whose remote is a CDE server has its
 * remarks synced with the server's issues (W3): Sync issues, the server's
 * choices and members, and what the user's role may not do greyed out.
 * A remark is tied to documents (BCF reference links `lapin-document:<document>`): a new one made with a sheet in front (or a view
 * placed on sheets) takes theirs, and the user adds or takes away any of the project's; a CDE server's publish gate stops the
 * submission of a document while a remark tied to it is open.
 */

import { confirmAction } from '../../../shell/prompts';
import { backdropClose } from '../../../shell/Dialog';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Camera, Download, Eye, FileText, ListChecks, MessageSquare, Plus, RefreshCw, Trash2, Upload, X } from 'lucide-react';
import { notify, useUi } from '../../../app/store';
import { useSession } from '../../../engine/session';
import { useCamera } from '../../../viewport/camera';
import {
  ANY, assigneesOf, author, commentRemark, createRemark, deleteRemarks, documentLabel, exportBcf, filterRemarks, found, importBcf, listRemarks, nameOf, noFilter, openViewpoint, personId,
  placeInFront, remarkDocuments, retakeViewpoint, setAuthor, snapshotOf, updateRemark, viewpointNow, when, withDocument, type DocumentChoice, type Filter, type NewRemark, type RemarkList,
} from './remarks';
import { PendingDialog } from '../PendingDialog';
import { RemarkListsDialog } from './RemarkListsDialog';
import { choicesFor, issueInfo, personName, rightsOf, statusesFor, type IssueInfo } from './issues';
import { syncIssues } from '../../../engine/remote';

const blank: NewRemark = { title: '', description: '', type: 'Issue', status: 'Open', priority: 'Normal', assignedTo: '', dueDate: '', labels: [] };

/** A select over the engine's choices, keeping a value the list lacks (a file's own status) as a choice of its own. */
function Choice({ value, choices, onChange, label, any, disabled }: { value: string; choices: string[]; onChange: (v: string) => void; label: string; any?: string; disabled?: boolean }) {
  const all = value && !choices.includes(value) ? [value, ...choices] : choices;
  return (
    <select value={value} onChange={(e) => onChange(e.target.value)} aria-label={label} disabled={disabled}>
      {any != null && <option value={ANY}>{any}</option>}
      {all.map((c) => <option key={c} value={c}>{c}</option>)}
    </select>
  );
}

/** The documents a remark is tied to, each with a button taking it away, and a choice adding one of the project's. */
function DocumentsField({ documents, choices, onChange, disabled }: { documents: string[]; choices: DocumentChoice[]; onChange: (next: string[]) => void; disabled?: boolean }) {
  const left = choices.filter((c) => !documents.some((d) => d.toLowerCase() === c.document.toLowerCase()));
  return (
    <div className="remark-documents" data-remark-documents="">
      {documents.length === 0 && <span className="muted small">None: the remark stops no issue.</span>}
      {documents.map((d) => (
        <span key={d} className="chip remark-document" data-remark-document={d} title="An open remark tied to a document stops the submission of its new revision on a CDE server">
          <FileText size={10} /> <span data-no-i18n>{documentLabel(choices, d)}</span>
          {!disabled && <button type="button" className="icon" onClick={() => onChange(withDocument(documents, d, false))} title="Not tied to this document" aria-label="Not tied to this document"><X size={10} /></button>}
        </span>
      ))}
      {!disabled && left.length > 0 && (
        <select value="" onChange={(e) => e.target.value && onChange(withDocument(documents, e.target.value, true))} aria-label="Tie to a document" data-remark-add-document="">
          <option value="">Tie to a document…</option>
          {left.map((c) => <option key={`${c.kind}:${c.id}`} value={c.document} data-no-i18n>{`${c.label} · ${c.document}`}</option>)}
        </select>
      )}
    </div>
  );
}

/** A remark asked for from elsewhere (a submission's gate on the CDE server: W4), by its BCF GUID; taken when the dialog has its list. */
let askedGuid: string | null = null;

/** Model remarks opened on one remark (by its topic GUID), from the publish queue's gate findings. */
export function openRemark(guid: string): void {
  if (!useSession.getState().doc) { notify('Open or clone the project first, then sync its issues: the issue is shown in Model remarks.'); return; }
  askedGuid = guid.toLowerCase();
  useUi.setState({ screen: 'workspace', dialog: 'remarks' });
}

export function RemarksDialog() {
  const nodes = useSession((s) => s.nodes);
  const view = useUi((s) => s.view);
  const hasCamera = useCamera((s) => s.api != null);
  const [data, setData] = useState<RemarkList | null>(null);
  const [filter, setFilter] = useState<Filter>(noFilter);
  const [current, setCurrent] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);
  const [draft, setDraft] = useState<NewRemark>(blank);
  const [withView, setWithView] = useState(true);
  const [preview, setPreview] = useState<string | null>(null);
  const [snapshot, setSnapshot] = useState<string | null>(null);
  const [comment, setComment] = useState('');
  const [commentWithView, setCommentWithView] = useState(false);
  const [version, setVersion] = useState<'2.1' | '3.0'>('2.1');
  const [me, setMe] = useState(author());
  const [busy, setBusy] = useState(false);
  const [info, setInfo] = useState<IssueInfo | null>(null);
  const [choices, setChoices] = useState<DocumentChoice[]>([]);
  const [draftDocs, setDraftDocs] = useState<string[]>([]);
  const [editingLists, setEditingLists] = useState(false);
  const close = () => useUi.setState({ dialog: null });

  // Only the latest list is kept (one asked before it, answering late, is dropped).
  const asked = useRef(0);
  const reload = useCallback(async () => {
    const n = ++asked.current;
    const [r, i] = await Promise.all([listRemarks(), issueInfo().catch(() => null)]);
    if (r && n === asked.current) { setData(r); setInfo(i); }
  }, []);
  useEffect(() => { void reload(); }, [reload, nodes]);
  // The project's documents to tie remarks to (the names an issue gives them), following the project.
  useEffect(() => {
    let live = true;
    void remarkDocuments().then((r) => { if (live) setChoices(r.documents); }).catch(() => undefined);
    return () => { live = false; };
  }, [nodes]);
  // A remark asked for (openRemark): selected once the list is there, the filters cleared so it shows.
  useEffect(() => {
    if (!data || !askedGuid) return;
    const want = askedGuid;
    askedGuid = null;
    const r = data.remarks.find((x) => x.guid.toLowerCase() === want);
    if (r) { setFilter(noFilter); setCurrent(r.id); }
    else notify('This issue is not in the project open here: sync its issues (File → Collaborate…) to bring it.');
  }, [data]);

  const shown = useMemo(() => (data ? filterRemarks(data.remarks, filter) : []), [data, filter]);
  const remark = useMemo(() => data?.remarks.find((r) => r.id === current) ?? null, [data, current]);
  const viewpoint = remark?.viewpoints[0];

  // The snapshot of the remark in front, asked for when shown (it stays out of the list).
  useEffect(() => {
    setSnapshot(null);
    if (!remark || !viewpoint?.hasSnapshot) return;
    let live = true;
    void snapshotOf(remark.id, viewpoint.guid).then((d) => { if (live) setSnapshot(d); });
    return () => { live = false; };
  }, [remark, viewpoint]);

  const startNew = () => {
    setCreating(true);
    setCurrent(null);
    // The project's first type and status, its Normal priority (else its first): its lists may not hold Lapin's.
    setDraft(data ? { ...blank, type: data.types.includes(blank.type) ? blank.type : data.types[0] ?? blank.type, status: data.statuses.includes(blank.status) ? blank.status : data.statuses[0] ?? blank.status,
      priority: data.priorities.includes(blank.priority) ? blank.priority : data.priorities[0] ?? blank.priority } : blank);
    const can = view === '3d' && hasCamera;
    setWithView(can);
    setPreview(can ? useCamera.getState().api?.snapshot(640) ?? null : null);
    // Made with a sheet in front (or a view placed on sheets): tied to their documents, which the user may change before creating it.
    setDraftDocs([]);
    void remarkDocuments(placeInFront(useUi.getState())).then((r) => { setChoices(r.documents); setDraftDocs(r.at); }).catch(() => undefined);
  };

  const run = async (f: () => Promise<unknown>, after?: () => void) => {
    setBusy(true);
    try { await f(); after?.(); await reload(); } catch (e) { notify(e instanceof Error ? e.message : String(e)); } finally { setBusy(false); }
  };

  const create = () => run(async () => {
    if (!draft.title.trim()) { notify('A remark has a title.'); return; }
    const r = await createRemark({ ...draft, title: draft.title.trim(), documents: draftDocs }, withView && view === '3d' && hasCamera ? viewpointNow() : null);
    setCreating(false);
    setCurrent(r.id);
  });

  const field = (key: keyof NewRemark, value: string) => remark && run(() => updateRemark(remark.id, { [key]: value }));
  const tie = (next: string[]) => remark && run(() => updateRemark(remark.id, { documents: next }));
  const labels = (s: string) => remark && run(() => updateRemark(remark.id, { labels: s.split(',').map((x) => x.trim()).filter(Boolean) }));

  const send = () => remark && comment.trim() && run(() => commentRemark(remark.id, comment.trim(), commentWithView && view === '3d' && hasCamera), () => { setComment(''); setCommentWithView(false); });

  const remove = async () => { if (remark && await confirmAction('Delete the remark “{title}”?', { title: remark.title })) await run(() => deleteRemarks([remark.id]), () => setCurrent(null)); };

  const show = () => { if (viewpoint) void openViewpoint(viewpoint).catch((e) => notify(e instanceof Error ? e.message : String(e))); };

  const nameMe = (v: string) => { setMe(v); setAuthor(v); };

  const sync = () => info?.server && run(() => syncIssues(info.server!));

  if (!data) return <PendingDialog title="Remarks" />;
  const inThreeD = view === '3d' && hasCamera;
  const linked = Boolean(info?.linked);
  const can = rightsOf(info, remark);
  const canNew = rightsOf(info, null);
  const types = choicesFor(info, info?.extensions?.types, data.types);
  const priorities = choicesFor(info, info?.extensions?.priorities, data.priorities);
  const people = Object.entries(info?.people ?? {}).sort((a, b) => a[1].localeCompare(b[1]));
  const who = (x: string | undefined) => (linked ? personName(info, x) : nameOf(data.people, x));
  const fieldsOff = busy || !can.edit || can.statusOnly;
  const assignee = (value: string, onChange: (v: string) => void, disabled: boolean) => linked && people.length > 0
    ? <select value={value} onChange={(e) => onChange(e.target.value)} aria-label="Assigned to" disabled={disabled}>
        <option value="">Nobody</option>
        {value && !people.some(([e]) => e === value.toLowerCase()) && <option value={value} data-no-i18n>{value}</option>}
        {people.map(([email, name]) => <option key={email} value={email} data-no-i18n>{name}</option>)}
      </select>
    // The project's people (forum topic 500): offered as the field is typed, any other name still allowed.
    : !linked && data.people.length > 0
      ? <input list="remark-people" defaultValue={value} key={`p${remark?.id ?? 'new'}${remark?.modifiedDate ?? ''}`} disabled={disabled} aria-label="Assigned to"
          onChange={(e) => !remark && onChange(e.target.value)} onBlur={(e) => remark && e.target.value !== value && onChange(e.target.value)} />
      : null;
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide remarks" role="dialog" aria-label="Remarks" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Remarks</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="remarks-bar">
          <button type="button" className="btn" onClick={startNew} disabled={busy || !canNew.create} title={canNew.create ? 'A new remark, with the 3D view as it is now when it is in front' : 'Your role in this project (Viewer) does not create issues'}><Plus size={13} /> New remark</button>
          {linked && <button type="button" className="btn" data-remarks="sync" onClick={() => void sync()} disabled={busy} title="The remarks synced with the server's issues: theirs brought here (one undo step), yours sent"><RefreshCw size={13} /> Sync issues</button>}
          <button type="button" className="btn" onClick={() => void run(() => importBcf())} disabled={busy} title="Read a BCF file (2.1 .bcfzip or 3.0 .bcf): its topics become remarks, known ones updated"><Upload size={13} /> Import BCF…</button>
          <span className="remarks-export">
            <Download size={13} />
            <button type="button" className="link" onClick={() => void exportBcf({}, version)} disabled={busy || data.remarks.length === 0} title="Every remark as a BCF file">Export all</button>
            <button type="button" className="link" onClick={() => void exportBcf({ open: true }, version)} disabled={busy || !data.remarks.some((r) => r.open)} title="The remarks not closed">Export open</button>
            <button type="button" className="link" onClick={() => remark && void exportBcf({ ids: [remark.id] }, version)} disabled={busy || !remark} title="The remark in front alone">Export selected</button>
            <select value={version} onChange={(e) => setVersion(e.target.value as '2.1' | '3.0')} aria-label="BCF version" title="BCF 2.1 (.bcfzip) is what most tools read; 3.0 (.bcf) is the newer one">
              <option value="2.1">BCF 2.1</option>
              <option value="3.0">BCF 3.0</option>
            </select>
          </span>
          {!linked && <button type="button" className="btn" data-remarks="lists" onClick={() => setEditingLists(true)} disabled={busy} title="The people remarks are assigned to and the types, statuses, priorities, labels and stages offered; they travel in the BCF files"><ListChecks size={13} /> Lists…</button>}
          <span className="grow" />
          {linked
            ? <span className="muted small" data-remarks="synced">{info?.syncedAt ? <><span>Synced</span> {when(info.syncedAt)}</> : <span>Not synced yet</span>}{(info?.pending ?? 0) > 0 && <> · <span className="badge">{info!.pending} not sent</span></>}</span>
            : <label className="row small"><span className="muted">Your name</span><input value={me} onChange={(e) => nameMe(e.target.value)} placeholder="On what you write" aria-label="Your name" style={{ width: 120 }} /></label>}
        </div>
        <datalist id="remark-people">{data.people.map((p) => <option key={personId(p)} value={personId(p)} data-no-i18n>{p.role ? `${p.name} · ${p.role}` : p.name}</option>)}</datalist>
        {editingLists && <RemarkListsDialog lists={data} version={version} onClose={() => setEditingLists(false)} onSaved={() => void reload()} />}
        <div className="remarks-filters">
          <input value={filter.text} onChange={(e) => setFilter({ ...filter, text: e.target.value })} placeholder="Search…" aria-label="Search remarks" />
          <Choice value={filter.status} choices={data.statuses} onChange={(v) => setFilter({ ...filter, status: v })} label="Status filter" any="Any status" />
          <Choice value={filter.priority} choices={data.priorities} onChange={(v) => setFilter({ ...filter, priority: v })} label="Priority filter" any="Any priority" />
          <select value={filter.assignee} onChange={(e) => setFilter({ ...filter, assignee: e.target.value })} aria-label="Assignee filter">
            <option value="">Anyone</option>
            {assigneesOf(data.remarks).map((a) => <option key={a} value={a} data-no-i18n>{who(a)}</option>)}
          </select>
          <label className="row small"><input type="checkbox" checked={filter.open} onChange={(e) => setFilter({ ...filter, open: e.target.checked })} /> Open only</label>
        </div>
        <div className="dialog-body split remarks-body">
          <ul className="remarks-list" data-testid="remarks-list">
            {data.remarks.length === 0 && <li className="muted small">No remark yet. New remark makes one from the 3D view; Import BCF… reads a reviewer's file.</li>}
            {data.remarks.length > 0 && shown.length === 0 && <li className="muted small">Nothing matches the filter.</li>}
            {shown.map((r) => (
              <li key={r.id} className={r.id === current ? 'current' : undefined}>
                <button type="button" onClick={() => { setCreating(false); setCurrent(r.id); }}>
                  <span className="remark-title">{r.title}</span>
                  <span className="muted small">
                    <span className={`remark-status${r.open ? '' : ' closed'}`}>{r.status ?? 'Open'}</span>
                    {r.priority && <> · {r.priority}</>}
                    {r.assignedTo && <> · <span data-no-i18n>{who(r.assignedTo)}</span></>}
                    {r.comments.length > 0 && <> · <MessageSquare size={10} /> {r.comments.length}</>}
                  </span>
                </button>
              </li>
            ))}
          </ul>
          <div className="remarks-detail" data-testid="remarks-detail">
            {creating && (
              <div className="remark-form">
                <h4>New remark</h4>
                <label className="row"><span className="muted small loc-label">Title</span><input value={draft.title} onChange={(e) => setDraft({ ...draft, title: e.target.value })} aria-label="Title" autoFocus /></label>
                <label className="row"><span className="muted small loc-label">Description</span><textarea value={draft.description} onChange={(e) => setDraft({ ...draft, description: e.target.value })} aria-label="Description" rows={3} /></label>
                <div className="remark-fields">
                  <label className="row"><span className="muted small loc-label">Type</span><Choice value={draft.type} choices={types} onChange={(v) => setDraft({ ...draft, type: v })} label="Type" /></label>
                  <label className="row"><span className="muted small loc-label">Status</span><Choice value={draft.status} choices={statusesFor(info, data.statuses, canNew)} onChange={(v) => setDraft({ ...draft, status: v })} label="Status" /></label>
                  <label className="row"><span className="muted small loc-label">Priority</span><Choice value={draft.priority} choices={priorities} onChange={(v) => setDraft({ ...draft, priority: v })} label="Priority" /></label>
                  <label className="row"><span className="muted small loc-label">Assigned to</span>{assignee(draft.assignedTo, (v) => setDraft({ ...draft, assignedTo: v }), false) ?? <input value={draft.assignedTo} onChange={(e) => setDraft({ ...draft, assignedTo: e.target.value })} aria-label="Assigned to" />}</label>
                  <label className="row"><span className="muted small loc-label">Due</span><input type="date" value={draft.dueDate.slice(0, 10)} onChange={(e) => setDraft({ ...draft, dueDate: e.target.value ? `${e.target.value}T00:00:00Z` : '' })} aria-label="Due date" /></label>
                  <label className="row"><span className="muted small loc-label">Labels</span><input value={draft.labels.join(', ')} onChange={(e) => setDraft({ ...draft, labels: e.target.value.split(',').map((x) => x.trim()).filter(Boolean) })} placeholder={data.labels.length ? data.labels.join(', ') : 'Comma-separated'} aria-label="Labels" /></label>
                </div>
                <div className="row"><span className="muted small loc-label">Documents</span><DocumentsField documents={draftDocs} choices={choices} onChange={setDraftDocs} /></div>
                <label className="row small"><input type="checkbox" checked={withView && inThreeD} disabled={!inThreeD} onChange={(e) => setWithView(e.target.checked)} /> With the 3D view: its camera, the selection, the section box, a snapshot</label>
                {!inThreeD && <p className="muted small">Open the 3D view first to keep a viewpoint with the remark.</p>}
                {preview && withView && inThreeD && <img className="remark-snapshot" src={preview} alt="Snapshot" />}
                <div className="row">
                  <button type="button" className="btn primary" onClick={() => void create()} disabled={busy || !draft.title.trim()}>Create</button>
                  <button type="button" className="btn" onClick={() => setCreating(false)}>Cancel</button>
                </div>
              </div>
            )}
            {!creating && !remark && <p className="muted">Pick a remark, or make a new one.</p>}
            {!creating && remark && (
              <div className="remark">
                <input className="remark-heading" disabled={fieldsOff} value={remark.title} onChange={(e) => setData({ ...data, remarks: data.remarks.map((r) => (r.id === remark.id ? { ...r, title: e.target.value } : r)) })} onBlur={(e) => e.target.value.trim() && e.target.value !== remark.title && void field('title', e.target.value.trim())} aria-label="Title" />
                <p className="muted small"><span data-no-i18n>{who(remark.creationAuthor)}</span> · {when(remark.creationDate)}{remark.modifiedDate && <> · <span>edited</span> <span data-no-i18n>{who(remark.modifiedAuthor)}</span> {when(remark.modifiedDate)}</>}</p>
                {linked && !can.edit && <p className="muted small">{can.comment ? 'Your role lets you read this issue and comment on it.' : 'Your role lets you read this issue.'}</p>}
                {can.statusOnly && <p className="muted small">As its assignee you may change its status.</p>}
                <div className="remark-fields">
                  <label className="row" title={linked && info?.rules?.resolveNeedsComment ? 'Resolved needs your comment first: say how it was resolved.' : undefined}><span className="muted small loc-label">Status</span><Choice value={remark.status ?? 'Open'} choices={statusesFor(info, data.statuses, can, remark.status)} onChange={(v) => void field('status', v)} label="Status" disabled={busy || !can.edit} /></label>
                  <label className="row"><span className="muted small loc-label">Priority</span><Choice value={remark.priority ?? ''} choices={priorities} onChange={(v) => void field('priority', v)} label="Priority" disabled={fieldsOff} /></label>
                  <label className="row"><span className="muted small loc-label">Type</span><Choice value={remark.type ?? ''} choices={types} onChange={(v) => void field('type', v)} label="Type" disabled={fieldsOff} /></label>
                  <label className="row"><span className="muted small loc-label">Assigned to</span>{assignee(remark.assignedTo ?? '', (v) => void field('assignedTo', v), fieldsOff) ?? <input defaultValue={remark.assignedTo ?? ''} disabled={fieldsOff} key={`a${remark.id}${remark.modifiedDate}`} onBlur={(e) => e.target.value !== (remark.assignedTo ?? '') && void field('assignedTo', e.target.value)} aria-label="Assigned to" />}</label>
                  <label className="row"><span className="muted small loc-label">Due</span><input type="date" disabled={fieldsOff} defaultValue={remark.dueDate?.slice(0, 10) ?? ''} key={`d${remark.id}${remark.modifiedDate}`} onChange={(e) => void field('dueDate', e.target.value ? `${e.target.value}T00:00:00Z` : '')} aria-label="Due date" /></label>
                  <label className="row"><span className="muted small loc-label">Labels</span><input disabled={fieldsOff} defaultValue={remark.labels.join(', ')} key={`l${remark.id}${remark.modifiedDate}`} onBlur={(e) => e.target.value !== remark.labels.join(', ') && void labels(e.target.value)} aria-label="Labels" placeholder={linked && info?.extensions?.labels?.length ? info.extensions.labels.join(', ') : data.labels.length ? data.labels.join(', ') : undefined} /></label>
                </div>
                <div className="row"><span className="muted small loc-label">Documents</span><DocumentsField documents={remark.documents ?? []} choices={choices} onChange={(next) => void tie(next)} disabled={fieldsOff} /></div>
                {(remark.referenceLinks ?? []).some((l) => !/^lapin-document:/i.test(l)) && (
                  <p className="muted small"><span>Links:</span> {(remark.referenceLinks ?? []).filter((l) => !/^lapin-document:/i.test(l)).map((l) => <code key={l} data-no-i18n>{l} </code>)}</p>
                )}
                <textarea className="remark-description" disabled={fieldsOff} defaultValue={remark.description ?? ''} key={`t${remark.id}${remark.modifiedDate}`} onBlur={(e) => e.target.value !== (remark.description ?? '') && void field('description', e.target.value)} placeholder="Description" aria-label="Description" rows={3} />
                <div className="remark-view">
                  {snapshot && <img className="remark-snapshot" src={`data:image/png;base64,${snapshot}`} alt="Snapshot" />}
                  <div className="row">
                    {viewpoint
                      ? <button type="button" className="btn" onClick={show} title="The 3D view at this remark's camera, with its elements selected and its section planes"><Eye size={13} /> Show in 3D</button>
                      : <span className="muted small">No viewpoint.</span>}
                    {viewpoint && <span className="muted small">{found(viewpoint).length} of {viewpoint.selection.length} elements found</span>}
                    <button type="button" className="btn" onClick={() => void run(() => retakeViewpoint(remark.id))} disabled={busy || !inThreeD || fieldsOff} title="The 3D view as it is now becomes this remark's viewpoint (the comments that pointed at the old one follow it)"><Camera size={13} /> Retake from the 3D view</button>
                  </div>
                </div>
                <h4>Comments</h4>
                <ul className="remark-comments">
                  {remark.comments.length === 0 && <li className="muted small">No comment yet.</li>}
                  {remark.comments.map((c) => {
                    const vp = c.viewpoint ? remark.viewpoints.find((v) => v.guid === c.viewpoint) : undefined;
                    return (
                      <li key={c.guid}>
                        <span className="muted small"><span data-no-i18n>{who(c.author)}</span> · {when(c.date)}</span>
                        <span>{c.text}</span>
                        {vp && <button type="button" className="link small" onClick={() => void openViewpoint(vp).catch((e) => notify(e instanceof Error ? e.message : String(e)))} title="The 3D view as this comment saw it"><Eye size={11} /> Show</button>}
                      </li>
                    );
                  })}
                </ul>
                <div className="remark-reply">
                  <textarea value={comment} onChange={(e) => setComment(e.target.value)} placeholder="Answer…" aria-label="Comment" rows={2} disabled={!can.comment} />
                  <div className="row small">
                    <label className="row small"><input type="checkbox" checked={commentWithView && inThreeD} disabled={!inThreeD} onChange={(e) => setCommentWithView(e.target.checked)} /> With the 3D view</label>
                    <span className="grow" />
                    <button type="button" className="btn primary" onClick={() => void send()} disabled={busy || !comment.trim() || !can.comment}>Comment</button>
                  </div>
                </div>
                <div className="row">
                  <span className="grow" />
                  <button type="button" className="btn" onClick={remove} disabled={busy || !can.del} title={can.del ? 'Delete this remark (one undo step)' : "Only the project's owners delete issues"}><Trash2 size={13} /> Delete</button>
                </div>
              </div>
            )}
          </div>
        </div>
      </div>
    </div>
  );
}
