/**
 * Scan candidates (docs/plan-scan-to-bim.md, S1, S2 and S4): the zone, the kinds and Manhattan, Detect; the walls, slabs, doors,
 * windows, openings, columns, beams, stairs, ramps, pipes and ducts found, each with its measured values, confidence, fit verdict
 * and notes, a tick, for a wall, column, beam, stair or ramp the type it is to be made in, for an opening what it is (door,
 * window, bare opening) and its door or window type; for the pipes and ducts the system they go in (one of the project's, or a
 * new one of the service chosen: never guessed); one prompt per batch
 * for the walls seen from one side, one warning for openings whose walls are not in the model yet; Accept (one undo step) and
 * Reject. A row clicked is highlighted in the views. Docked at the right, as the Scan deviation dialog, so the plan and 3D stay
 * in sight.
 */

import { useEffect, useMemo, useState } from 'react';
import { Check, Eye, ScanSearch, Square, Trash2, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { activeStorey, useSession } from '../../engine/session';
import { formatMm } from './scan';
import { useAssistantSettings } from '../../assistant/ollama';
import { applySuggestion, hintFigure, hintVerdict, LABEL_TEXT, MAX_LOOK, type Suggestion } from './vision';
import { lookFromPanel, visionBuild } from './visionEnv';
import { DialogFooter } from '../../shell/Dialog';
import {
  acceptTicked, confidencePercent, detect, focusCandidate, groupCandidates, isAccepted, isOpening, isRiser, isRun, kindOf, needsExteriorAnswer, needsSystem, oneSided, parseThicknessMm,
  rejectTicked, setExteriorThickness, setOpeningKind, setTicked, stopDetect, tickAll, tickTheirWalls, tickedOf, useDetect, wallsMissing, zones, cropBoxOf,
  type Candidate, type GroupKey, type OpeningKind, type ZoneChoice,
} from './detect';

type TypeList = { id: string; name: string }[];
interface TypeLists { wall: TypeList; door: TypeList; window: TypeList; column: TypeList; beam: TypeList; stair: TypeList; ramp: TypeList }

/** The services a new system for scanned pipes or ducts may carry (the mep module's), with their labels. */
const SERVICES: [string, string][] = [
  ['coldWater', 'Cold water'], ['hotWater', 'Hot water'], ['heating', 'Heating'], ['drainage', 'Drainage'], ['gas', 'Gas'],
  ['fireWater', 'Fire hydrants'], ['supplyAir', 'Supply air'], ['extractAir', 'Extract air'],
];

/** A column's, beam's, duct's, pipe's, stair's or ramp's measured size. */
function MemberSize({ c }: { c: Candidate }) {
  if (c.kind === 'column') {
    return c.shape === 'round'
      ? <span data-no-i18n>Ø {formatMm(c.diameter ?? c.width)} · {metres(c.height)}</span>
      : <span data-no-i18n>{formatMm(c.width)} × {formatMm(c.depth)} · {metres(c.height)}</span>;
  }
  if (c.kind === 'beam' || c.kind === 'duct') {
    return <span data-no-i18n>{metres(c.length)} · {formatMm(c.width)} × {formatMm(c.kind === 'beam' ? c.depth : c.height)}</span>;
  }
  if (c.kind === 'pipe') {
    return (
      <span>
        <span data-no-i18n>Ø {formatMm(c.diameter)} · {metres(c.length)}</span>
        {c.slope != null && Math.abs(c.slope) >= 0.005 && <span data-no-i18n> · {(c.slope * 100).toFixed(1)} %</span>}
      </span>
    );
  }
  if (c.kind === 'ramp') return <span data-no-i18n>{metres(c.run)} × {metres(c.width)} · {((c.slope ?? 0) * 100).toFixed(1)} %</span>;
  return (
    <span>
      <span data-no-i18n>{c.risers} × {formatMm(c.riserHeight)} · </span><span className="muted">Tread</span> <span data-no-i18n>{formatMm(c.going)} · {metres(c.width)}</span>
    </span>
  );
}

/** Vision hints are on: the desktop's build and a vision model chosen in the assistant's settings. */
function useVisionOn(): boolean {
  const model = useAssistantSettings((s) => s.visionModel);
  return visionBuild() && !!model;
}

const metres = (m: number | null | undefined, d = 2) => (m == null || !Number.isFinite(m) ? '–' : `${m.toFixed(d)} m`);

/** A wall's size: its length, thickness (or, seen from one side, the answer given or a note it is to be given) and height. */
function WallSize({ c }: { c: Candidate }) {
  const exterior = useDetect((s) => s.exteriorThickness);
  if (c.thickness != null) return <span data-no-i18n>{metres(c.length)} × {formatMm(c.thickness)} × {metres(c.height)}</span>;
  return (
    <span>
      <span data-no-i18n>{metres(c.length)} × </span>
      {exterior != null ? <i data-no-i18n>{formatMm(exterior)}</i> : <span className="muted" title="Seen from one side only: its thickness is asked when the batch is accepted">thickness to give</span>}
      <span data-no-i18n> × {metres(c.height)}</span>
    </span>
  );
}

/** An opening's size: width × height, and a window's sill. */
function OpeningSize({ c, kind }: { c: Candidate; kind: OpeningKind }) {
  return (
    <span>
      <span data-no-i18n>{metres(c.width)} × {metres(c.height)}</span>
      {kind === 'window' || (c.sill ?? 0) > 0.01 ? <> <span className="muted">Sill</span> <span data-no-i18n>{metres(c.sill)}</span></> : null}
    </span>
  );
}

function Row({ c, types: lists }: { c: Candidate; types: TypeLists }) {
  const ticked = useDetect((s) => !!s.ticked[c.id]);
  const focus = useDetect((s) => s.focus === c.id);
  const accepted = useDetect((s) => isAccepted(s, c.id));
  const type = useDetect((s) => s.types[c.id] ?? '');
  const kind = useDetect((s) => kindOf(c, s.kindOver));
  const fit = c.deviation;
  const check = fit?.verdict === 'check';
  const opening = isOpening(kind) ? kind : null;
  const typeList = kind === 'wall' ? lists.wall : kind === 'door' ? lists.door : kind === 'window' ? lists.window
    : kind === 'column' ? lists.column : kind === 'beam' ? lists.beam : kind === 'stair' ? lists.stair : kind === 'ramp' ? lists.ramp : null;
  const member = kind === 'column' || kind === 'beam' || kind === 'stair' || kind === 'ramp' || isRun(kind);
  const hint = useDetect((s) => s.hints[c.id]);
  const kindOver = useDetect((s) => s.kindOver);
  const looking = useDetect((s) => s.looking.includes(c.id));
  const seeing = useVisionOn();
  const verdict = hint ? hintVerdict(c, kindOver, hint) : null;
  // A suggestion is shown only while it would still change something, and only a click applies it.
  const suggestion: Suggestion | null = verdict?.suggestion && !accepted
    && (verdict.suggestion.action === 'untick' ? ticked : kind !== verdict.suggestion.kind) ? verdict.suggestion : null;
  return (
    <li className={`scan-cand${focus ? ' selected' : ''}${accepted ? ' scan-cand-done' : ''}`} data-scan-candidate={c.id} data-kind={c.kind} data-verdict={fit?.verdict ?? 'none'}
      onClick={() => focusCandidate(c.id)}>
      <div className="row small scan-cand-head">
        <input type="checkbox" checked={ticked && !accepted} disabled={accepted} aria-label={c.id} data-testid="scan-cand-tick"
          onClick={(e) => e.stopPropagation()} onChange={(e) => setTicked(c.id, e.target.checked)} />
        {c.kind === 'wall' ? <WallSize c={c} />
          : opening ? <OpeningSize c={c} kind={opening} />
          : member ? <MemberSize c={c} />
          : <span data-no-i18n>{c.area?.toFixed(1)} m² · {metres(c.top ?? c.bottom ?? null)}</span>}
        {c.kind === 'wall' && c.single && <span className="scan-tag" title="Seen from one side only: its thickness is asked when the batch is accepted">one side</span>}
        {kind === 'ramp' && <span className="scan-tag">Ramp</span>}
        {kind === 'duct' && <span className="scan-tag">Duct</span>}
        {isRiser(c) && <span className="scan-tag" title="A vertical pipe is not made from the scan yet: draw it by hand">vertical</span>}
        <span className="grow" />
        <span className="muted" title="How sure the engine is" data-no-i18n>{confidencePercent(c.confidence)}</span>
        {accepted
          ? <span className="scan-verdict-ok" title="Made as an element"><Check size={12} /> <span>Accepted</span></span>
          : <span className={check ? 'scan-verdict-check' : 'scan-verdict-ok'} title={check ? 'The scanned points lie farther from its faces than the tolerance' : 'The scanned points lie within the tolerance of its faces'}>
              <span aria-hidden data-no-i18n>{check ? '!' : '✓'} </span><span>{check ? 'Check' : 'Fits'}</span>
            </span>}
      </div>
      {!accepted && (c.kind === 'wall' || opening || (typeList && member)) && (
        <div className="row small scan-cand-type" onClick={(e) => e.stopPropagation()}>
          {opening && (
            <select value={opening} title="What it is: a door, a window or a bare opening" data-testid="scan-cand-kind"
              onChange={(e) => setOpeningKind(c.id, e.target.value as OpeningKind)}>
              <option value="door">Door</option>
              <option value="window">Window</option>
              <option value="opening">Opening</option>
            </select>
          )}
          {typeList && (
            <select value={type} data-testid="scan-cand-type"
              title={kind === 'wall' ? "The wall type it is made in; by default the project's nearest in thickness"
                : kind === 'column' || kind === 'beam' ? "The type it is made in; by default the project's nearest in section"
                : kind === 'stair' || kind === 'ramp' ? "The type it is made in; by default the project's straight one"
                : "The door or window type it is made in; by default the project's nearest in size"}
              onChange={(e) => useDetect.setState((s) => ({ types: { ...s.types, [c.id]: e.target.value } }))}>
              <option value="">Nearest type</option>
              {typeList.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
            </select>
          )}
        </div>
      )}
      {(hint || looking || (focus && seeing && !accepted)) && (
        <div className="row small scan-hint-row" onClick={(e) => e.stopPropagation()}>
          {hint && (
            <span className={`scan-hint${verdict?.agrees ? ' agrees' : ''}`} data-testid="scan-hint" data-label={hint.label}
              title={`${hint.reason}${hint.reason ? ' · ' : ''}${hint.model}`}>
              <span>Looks like:</span> <span>{LABEL_TEXT[hint.label]}</span> <span data-no-i18n>{hintFigure(hint)}</span> <span>(hint)</span>
            </span>
          )}
          {suggestion && (
            <button type="button" className="btn mini" data-testid="scan-hint-apply" title="A suggestion from the vision model: nothing changes until you click"
              onClick={() => applySuggestion(c.id, suggestion, true)}>
              {suggestion.action === 'untick' ? 'Untick it' : suggestion.kind === 'door' ? 'Make it a door' : suggestion.kind === 'window' ? 'Make it a window' : 'Make it an opening'}
            </button>
          )}
          {looking && <span className="muted">Looking…</span>}
          {focus && seeing && !accepted && !looking && (
            <button type="button" className="btn mini" data-testid="scan-look" title="Show pictures of it from the scan to the vision model chosen in the assistant's settings: a hint, on this computer only"
              onClick={() => void lookFromPanel([c.id])}><Eye size={11} /> Look at it</button>
          )}
        </div>
      )}
      {(focus || check) && c.notes.length > 0 && <ul className="small muted scan-cand-notes">{c.notes.map((n) => <li key={n}>{n}</li>)}</ul>}
      {fit && focus && (
        <p className="small muted" data-no-i18n>{fit.points.toLocaleString()} pts · mean {formatMm(fit.mean)} · P95 {formatMm(fit.p95)}</p>
      )}
      {focus && opening && (c.frame || c.reveal != null) && (
        <p className="small muted">
          {c.frame && <><span>Frame from the interior face:</span> <span data-no-i18n>{formatMm(c.frame.fromInterior)}{c.reveal != null ? ' · ' : ''}</span></>}
          {c.reveal != null && <><span>Reveal depth:</span> <span data-no-i18n>{formatMm(c.reveal)}</span></>}
        </p>
      )}
    </li>
  );
}

export function DetectPanel() {
  const s = useDetect();
  const nodes = useSession((x) => x.nodes);
  const storey = useMemo(() => activeStorey(), [nodes]);
  const [hasCrop, setHasCrop] = useState(false);
  const [thick, setThick] = useState('');
  useEffect(() => { void zones().then((z) => setHasCrop(!!cropBoxOf(z))); }, [nodes]);
  const typesOf = (cls: string) => [...nodes.values()].filter((n) => n.type === cls).map((n) => ({ id: n.id, name: n.name }));
  const lists = useMemo<TypeLists>(() => ({
    wall: typesOf('IfcWallType'), door: typesOf('IfcDoorType'), window: typesOf('IfcWindowType'),
    column: typesOf('IfcColumnType'), beam: typesOf('IfcBeamType'), stair: typesOf('IfcStairType'), ramp: typesOf('IfcRampType'),
  }), [nodes]);
  const systems = useMemo(() => typesOf('IfcDistributionSystem'), [nodes]);
  const slabTypes = useMemo(() => typesOf('IfcSlabType'), [nodes]);
  const groups = useMemo(() => groupCandidates(s.candidates, s.kindOver), [s.candidates, s.kindOver]);
  const { walls, slabs } = groups;
  const batch = tickedOf(s.candidates, s.ticked).filter((c) => !isAccepted(s, c.id));
  const lone = oneSided(batch, s.types);
  const ask = needsExteriorAnswer(batch, s.types, s.exteriorThickness);
  const orphans = wallsMissing(batch, s.previews);
  const noSystem = needsSystem(batch, s);
  const runs = batch.filter((c) => isRun(c.kind));
  const close = () => useUi.setState({ dialog: null });
  const commitThickness = () => { const m = parseThicknessMm(thick); if (m != null) setExteriorThickness(m); };
  const busy = s.running || s.accepting;
  const seeing = useVisionOn();
  const zoneOf = (z: ZoneChoice) => useDetect.setState({ zone: z });
  return (
    <div className="dialog-backdrop scan-backdrop">
      <div className="dialog scan-dialog scan-detect" role="dialog" aria-label="Scan candidates" data-testid="scan-detect" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Scan candidates</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body scan-body">
          <div className="scan-zone">
            <div className="row small">
              <label><span>Zone</span>{' '}
                <select value={s.zone} data-testid="scan-zone" onChange={(e) => zoneOf(e.target.value as ZoneChoice)} title="Which part of the point cloud is read">
                  <option value="all">Whole cloud</option>
                  <option value="storey">Current storey band</option>
                  <option value="crop" disabled={!hasCrop}>Crop box</option>
                </select>
              </label>
            </div>
            <div className="row small">
              <label><input type="checkbox" checked={s.walls} data-testid="scan-kind-walls" onChange={(e) => useDetect.setState({ walls: e.target.checked })} /> <span>Walls</span></label>
              <label><input type="checkbox" checked={s.slabs} data-testid="scan-kind-slabs" onChange={(e) => useDetect.setState({ slabs: e.target.checked })} /> <span>Slabs</span></label>
              <label title="Walls within 5° of the building's two main directions are turned onto them"><input type="checkbox" checked={s.manhattan} data-testid="scan-manhattan" onChange={(e) => useDetect.setState({ manhattan: e.target.checked })} /> <span>Manhattan</span></label>
            </div>
            <div className="row small">
              <label><input type="checkbox" checked={s.doors} data-testid="scan-kind-doors" onChange={(e) => useDetect.setState({ doors: e.target.checked })} /> <span>Doors</span></label>
              <label><input type="checkbox" checked={s.windows} data-testid="scan-kind-windows" onChange={(e) => useDetect.setState({ windows: e.target.checked })} /> <span>Windows</span></label>
              <label><input type="checkbox" checked={s.openings} data-testid="scan-kind-openings" onChange={(e) => useDetect.setState({ openings: e.target.checked })} /> <span>Openings</span></label>
            </div>
            <div className="row small">
              <label><input type="checkbox" checked={s.columns} data-testid="scan-kind-columns" onChange={(e) => useDetect.setState({ columns: e.target.checked })} /> <span>Columns</span></label>
              <label><input type="checkbox" checked={s.beams} data-testid="scan-kind-beams" onChange={(e) => useDetect.setState({ beams: e.target.checked })} /> <span>Beams</span></label>
              <label title="Stairs and ramps"><input type="checkbox" checked={s.stairs} data-testid="scan-kind-stairs" onChange={(e) => useDetect.setState({ stairs: e.target.checked })} /> <span>Stairs</span></label>
              <label title="Pipes and rectangular ducts: off by default; their system is asked before they are made"><input type="checkbox" checked={s.pipes} data-testid="scan-kind-pipes" onChange={(e) => useDetect.setState({ pipes: e.target.checked })} /> <span>Pipes and ducts</span></label>
              <span className="grow" />
              {s.running
                ? <button type="button" className="btn" data-testid="scan-detect-stop" onClick={stopDetect}><Square size={12} /> Stop</button>
                : <button type="button" className="btn primary" data-testid="scan-detect-go" disabled={busy} onClick={() => void detect(storey?.id ?? null)}><ScanSearch size={13} /> Detect</button>}
            </div>
            {s.running && <p className="muted small">Reading the scan and fitting planes…</p>}
            {!s.running && s.seconds != null && <p className="muted small" data-no-i18n>{s.candidates.length} · {s.points?.toLocaleString()} pts · {s.seconds.toFixed(1)} s{s.mainDirection != null ? ` · ${s.mainDirection.toFixed(1)}°` : ''}</p>}
            {s.error && <p className="warn-text small">{s.error}</p>}
            {s.notes.map((n) => <p key={n} className="muted small">{n}</p>)}
            {s.proposed.length > 0 && <p className="muted small"><span>Floors found where the project has no storey:</span> <span data-no-i18n>{s.proposed.map((z) => z.toFixed(2)).join(', ')} m</span></p>}
          </div>
          {!s.running && s.candidates.length === 0 && <p className="muted" data-testid="scan-detect-empty">Press Detect: the walls, slabs, doors, windows, openings, columns, beams, stairs and pipes found in the point clouds shown are listed here and drawn as ghosts over the plan and in 3D.</p>}
          {s.candidates.length > 0 && (
            <>
              <div className="row small scan-bulk">
                <button type="button" className="btn mini" onClick={() => tickAll(true)}>Select all</button>
                <button type="button" className="btn mini" onClick={() => tickAll(false)}>None</button>
                {seeing && (
                  <button type="button" className="btn mini" data-testid="scan-look-ticked" disabled={s.looking.length > 0 || batch.length === 0}
                    title="Show pictures of the first ticked candidates (four at most) to the vision model: hints only, on this computer"
                    onClick={() => void lookFromPanel(batch.slice(0, MAX_LOOK).map((c) => c.id))}><Eye size={11} /> Look at the ticked</button>
                )}
                <span className="grow" />
                <span className="muted" data-no-i18n>{batch.length} / {s.candidates.length}</span>
              </div>
              {walls.length > 0 && (
                <section data-testid="scan-walls">
                  <h4 className="scan-group"><span>Walls</span> <span className="muted" data-no-i18n>{walls.length}</span></h4>
                  <ul className="scan-cands">{walls.map((c) => <Row key={c.id} c={c} types={lists} />)}</ul>
                </section>
              )}
              {slabs.length > 0 && (
                <section data-testid="scan-slabs">
                  <h4 className="scan-group"><span>Slabs</span> <span className="muted" data-no-i18n>{slabs.length}</span></h4>
                  <ul className="scan-cands">{slabs.map((c) => <Row key={c.id} c={c} types={lists} />)}</ul>
                  {slabTypes.length > 0 && (
                    <div className="row small">
                      <label><span>Floor type</span>{' '}
                        <select value={s.slabType} data-testid="scan-slab-type" onChange={(e) => useDetect.setState({ slabType: e.target.value })}>
                          <option value="">Nearest type</option>
                          {slabTypes.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
                        </select>
                      </label>
                    </div>
                  )}
                </section>
              )}
              {([['doors', 'Doors'], ['windows', 'Windows'], ['openings', 'Openings'], ['columns', 'Columns'], ['beams', 'Beams'], ['stairs', 'Stairs'], ['pipes', 'Pipes and ducts']] as [GroupKey, string][]).map(([key, label]) => groups[key].length > 0 && (
                <section key={key} data-testid={`scan-${key}`}>
                  <h4 className="scan-group"><span>{label}</span> <span className="muted" data-no-i18n>{groups[key].length}</span></h4>
                  <ul className="scan-cands">{groups[key].map((c) => <Row key={c.id} c={c} types={lists} />)}</ul>
                </section>
              ))}
              {groups.pipes.length > 0 && (
                <div className="scan-exterior" data-testid="scan-system">
                  <p className="small"><span>Which system do the pipes and ducts go in? Lapin never guesses the service.</span></p>
                  <div className="row small">
                    <select value={s.system} data-testid="scan-system-pick" title="One of the project's systems" onChange={(e) => useDetect.setState({ system: e.target.value })}>
                      <option value="">New system…</option>
                      {systems.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
                    </select>
                    {!s.system && (
                      <select value={s.service} data-testid="scan-service-pick" title="The service of the new system made for them" onChange={(e) => useDetect.setState({ service: e.target.value })}>
                        <option value="">Service…</option>
                        {SERVICES.map(([id, label]) => <option key={id} value={id}>{label}</option>)}
                      </select>
                    )}
                  </div>
                  {runs.some((c) => c.kind === 'duct') && <p className="muted small">A rectangular duct goes in an air system (supply or extract air).</p>}
                </div>
              )}
              <label className="row small" title="When no type of the project matches a wall's thickness, an opening's size or a column's or beam's section, a type of that size is made">
                <input type="checkbox" checked={s.createTypes} data-testid="scan-create-types" onChange={(e) => useDetect.setState({ createTypes: e.target.checked })} /> <span>Create a type when none matches</span>
              </label>
              {lone.length > 0 && (
                <div className="scan-exterior" data-testid="scan-exterior">
                  <p className="small"><b data-no-i18n>{lone.length}</b> <span>{lone.length === 1 ? 'exterior wall seen from one side only. Its thickness?' : 'exterior walls seen from one side only. Their thickness?'}</span></p>
                  <div className="row small">
                    <input className="num" type="number" min={30} max={1500} step={10} value={thick} placeholder="mm" data-testid="scan-exterior-input"
                      onChange={(e) => setThick(e.target.value)} onBlur={commitThickness} onKeyDown={(e) => { if (e.key === 'Enter') commitThickness(); }} />
                    <span>mm</span>
                    {s.exteriorThickness != null && <span className="scan-verdict-ok" data-no-i18n>✓ {formatMm(s.exteriorThickness)}</span>}
                    <span className="muted small">Asked once for this batch; used for all of them.</span>
                  </div>
                </div>
              )}
              {orphans.length > 0 && (
                <div className="scan-exterior" data-testid="scan-orphans">
                  <p className="small"><b data-no-i18n>{orphans.length}</b> <span>Some openings need their walls, which are not in the model yet: tick the walls too, or accept them first.</span></p>
                  <div className="row small"><button type="button" className="btn mini" data-testid="scan-tick-walls" onClick={tickTheirWalls}>Tick their walls</button></div>
                </div>
              )}
            </>
          )}
          <p className="muted small">The ghosts are on screen only, never printed. Accepting makes the elements in one undo step, each measured against the scan.</p>
        </div>
        <DialogFooter>
          <button type="button" className="btn primary" data-testid="scan-accept" disabled={busy || batch.length === 0 || ask || orphans.length > 0 || noSystem} onClick={() => { commitThickness(); void acceptTicked(); }}
            title={ask ? 'Give the thickness of the walls seen from one side first' : orphans.length > 0 ? 'Some openings need their walls, which are not in the model yet: tick the walls too, or accept them first.'
              : noSystem ? 'Choose the system the pipes and ducts go in, or the service of a new one.' : undefined}><Check size={13} /> Accept selected</button>
          <button type="button" className="btn" data-testid="scan-reject" disabled={busy || batch.length === 0} onClick={() => void rejectTicked()}><Trash2 size={13} /> Reject</button>
          <span className="grow" />
          <button type="button" className="btn" onClick={close}>Done</button>
        </DialogFooter>
      </div>
    </div>
  );
}
