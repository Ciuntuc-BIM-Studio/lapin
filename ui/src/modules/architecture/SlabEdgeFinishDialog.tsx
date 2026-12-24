/**
 * Finish edges (forum topic 390, decision 1204): a floor's edges and its underside finished as the facade is, in one step.
 * The dialog lists the floor's edges (each its length and the way it faces, and what is painted on it now), ticks the one the
 * 3D view's right-click was on (else all), and paints those ticked with a finish from the painter's palette (a wall type's
 * exterior first); the soffit with one of its own. The floor's properties show its Edge finish and open it.
 */

import { useEffect, useState } from 'react';
import { PaintBucket, X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { menuPickOn } from '../../viewport/menuPick';
import { openPainter, paletteQuery, usePainter, type PaletteEntry } from './finishPainter';
import {
  EDGE_DIALOG, edgeChoices, facingWord, finishEdgesArgs, firstEdgeChoice, firstSoffitChoice, initialEdges, selectedSlab, soffitChoices, type SlabEdges,
} from './slabEdgeFinish';

const mm = (layers: { thickness: number }[]) => `${Math.round(layers.reduce((s, l) => s + l.thickness, 0) * 10000) / 10} mm`;

function Choice({ list, value, onChange, label, testId }: { list: PaletteEntry[]; value: PaletteEntry | null; onChange: (e: PaletteEntry | null) => void; label: string; testId: string }) {
  const groups: [string, PaletteEntry[]][] = [
    ['Wall finishes', list.filter((e) => e.kind === 'wall')],
    ['Surface finishes', list.filter((e) => e.kind === 'surface' && !e.library)],
    ['Room finishes', list.filter((e) => e.kind === 'room')],
    ['Library', list.filter((e) => e.library)],
  ];
  return (
    <select className="input small" aria-label={label} data-testid={testId} value={value?.key ?? ''} onChange={(ev) => onChange(list.find((e) => e.key === ev.target.value) ?? null)}>
      {groups.filter(([, l]) => l.length).map(([title, l]) => (
        <optgroup key={title} label={title}>
          {l.map((e) => <option key={e.key} value={e.key} data-no-i18n>{`${e.name} (${mm(e.layers)})`}</option>)}
        </optgroup>
      ))}
    </select>
  );
}

export function SlabEdgeFinishDialog() {
  const close = () => useUi.setState({ dialog: null });
  const [id] = useState(selectedSlab);
  const nodes = useSession((s) => s.nodes);
  const [edges, setEdges] = useState<SlabEdges | null>(null);
  const [palette, setPalette] = useState<PaletteEntry[] | null>(null);
  const [ticked, setTicked] = useState<string[] | null>(null);
  const [edgeFinish, setEdgeFinish] = useState<PaletteEntry | null>(null);
  const [soffitOn, setSoffitOn] = useState(false);
  const [soffitFinish, setSoffitFinish] = useState<PaletteEntry | null>(null);
  useEffect(() => {
    if (!id) return;
    let live = true;
    void query<SlabEdges | null>('architecture.slabEdgeFinishes', { id }).then((r) => { if (live) setEdges(r); });
    void paletteQuery().then((r) => { if (live) setPalette(r ?? []); });
    return () => { live = false; };
  }, [id, nodes]);
  // The edge under the 3D view's right-click, ticked alone (the soffit: the soffit ticked).
  useEffect(() => {
    if (!id || !edges || ticked) return;
    const pick = menuPickOn(id);
    if (!pick) { setTicked(initialEdges(edges.edges, null)); return; }
    void query<{ role?: string } | null>('architecture.finishFaceAt', { id, point: pick.point, ...(pick.normal ? { normal: pick.normal } : {}) }).then((r) => {
      const role = r?.role ?? null;
      setTicked(initialEdges(edges.edges, role));
      if (role === 'Soffit') setSoffitOn(true);
    });
  }, [id, edges, ticked]);
  const edgeList = edgeChoices(palette ?? []);
  const soffitList = soffitChoices(palette ?? []);
  useEffect(() => {
    if (!palette) return;
    setEdgeFinish((f) => f ?? firstEdgeChoice(edgeList));
    setSoffitFinish((f) => f ?? firstSoffitChoice(soffitList));
  }, [palette]); // eslint-disable-line react-hooks/exhaustive-deps
  if (!id) return null;
  const name = nodes.get(id)?.name ?? '';
  const chosen = ticked ?? [];
  const toggle = (role: string) => setTicked(chosen.includes(role) ? chosen.filter((r) => r !== role) : [...chosen, role]);
  const run = async (clear: boolean) => {
    const args = finishEdgesArgs(id, chosen, edgeFinish, soffitOn ? soffitFinish ?? false : false, clear);
    if (!args) { notify('Tick an edge or the soffit first.'); return; }
    const r = await execute('architecture.finishSlabEdges', args);
    if (r) { notify(clear ? 'The finishes are taken off.' : 'The edges are finished.'); close(); }
  };
  const painter = () => { close(); usePainter.setState({ whole: false }); openPainter(); };
  return (
    <div className="dialog-backdrop" onClick={close}>
      <div className="dialog" role="dialog" aria-label="Finish edges" data-testid="slab-edge-finish" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Finish edges</span><span className="muted small" data-no-i18n>{name}</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">Each edge ticked is finished whole, from the bottom of the floor to its top, replacing what was on it. The edge comes down over the soffit's finish, and two finished edges meet in a mitre.</p>
          {!edges && <p className="muted small">Reading the floor's edges…</p>}
          {edges && (
            <>
              <div className="row wrap" style={{ gap: 6 }}>
                <button type="button" className="btn small" onClick={() => setTicked(edges.edges.map((e) => e.role))}>All edges</button>
                <button type="button" className="btn small" onClick={() => setTicked([])}>None</button>
              </div>
              <ul className="part-list" data-testid="slab-edge-list">
                {edges.edges.map((e) => (
                  <li key={e.role} className="row between small">
                    <label className="row" style={{ gap: 6 }}>
                      <input type="checkbox" checked={chosen.includes(e.role)} onChange={() => toggle(e.role)} data-edge={e.role} />
                      <span>Edge</span><span data-no-i18n>{e.label.replace(/^Edge /, '')}</span>
                      <span className="muted" data-no-i18n>{`${e.length.toFixed(2)} m`}</span>
                      <span className="muted">{facingWord(e.facing)}</span>
                    </label>
                    <span className="muted" data-no-i18n>{e.finish ?? '—'}</span>
                  </li>
                ))}
              </ul>
              <label className="field">
                <span>Edge finish</span>
                <Choice list={edgeList} value={edgeFinish} onChange={setEdgeFinish} label="Edge finish" testId="slab-edge-finish-choice" />
              </label>
              <label className="row small" style={{ gap: 6 }}>
                <input type="checkbox" checked={soffitOn} onChange={(e) => setSoffitOn(e.target.checked)} data-testid="slab-edge-soffit" />
                <span>The underside (soffit) too</span>
                {edges.soffit?.finish && <span className="muted" data-no-i18n>{`(${edges.soffit.finish})`}</span>}
              </label>
              {soffitOn && (
                <label className="field">
                  <span>Soffit finish</span>
                  <Choice list={soffitList} value={soffitFinish} onChange={setSoffitFinish} label="Soffit finish" testId="slab-edge-soffit-choice" />
                </label>
              )}
              <p className="muted small">To finish only part of an edge (the concrete band, say), split it in the finish painter.</p>
            </>
          )}
        </div>
        <footer className="dialog-foot">
          <button type="button" className="btn" onClick={painter}><PaintBucket size={12} />Finish painter</button>
          <span className="grow" />
          <button type="button" className="btn" onClick={() => void run(true)} data-testid="slab-edge-clear">Clear finish</button>
          <button type="button" className="btn" onClick={close}>Cancel</button>
          <button type="button" className="btn primary" onClick={() => void run(false)} data-testid="slab-edge-apply">Finish edges</button>
        </footer>
      </div>
    </div>
  );
}

/** The floor's Edge finish in its properties: how many edges are finished, its soffit's finish, and Finish edges…. */
export function EdgeFinishSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const [edges, setEdges] = useState<SlabEdges | null>(null);
  useEffect(() => {
    let live = true;
    void query<SlabEdges | null>('architecture.slabEdgeFinishes', { id: node.id }).then((r) => { if (live) setEdges(r); });
    return () => { live = false; };
  }, [node.id, nodes]);
  const done = edges?.edges.filter((e) => e.finish).length ?? 0;
  const open = () => useUi.setState({ selected: [node.id], selection: node.id, dialog: EDGE_DIALOG });
  return (
    <div className="edge-finish" data-testid="edge-finish-section">
      {edges && (
        <ul className="part-list">
          <li className="row between small"><span>Edges finished</span><span className="muted" data-no-i18n>{`${done} / ${edges.edges.length}`}</span></li>
          <li className="row between small"><span>Soffit</span><span className="muted" data-no-i18n>{edges.soffit?.finish ?? '—'}</span></li>
        </ul>
      )}
      <div className="row wrap" style={{ marginTop: 6 }}>
        <button type="button" className="btn small" onClick={open} disabled={!node.editable} data-testid="edge-finish-open"><PaintBucket size={12} />Finish edges…</button>
      </div>
    </div>
  );
}
