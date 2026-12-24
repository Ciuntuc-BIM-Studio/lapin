/**
 * Door and window styles (forum topic 313, decision 943): the type manager. The project's door and window types on the
 * left, filtered by category and family; for the picked one its classification (category, family, code, operation mode;
 * what does not apply to the family is not shown), kept apart from its geometry, and its plan symbols by level of
 * development (Lapin's own, or a symbol of the user's, drawn at the opening), with the plans the engine draws at LOD 100,
 * 200 and 300. The geometry stays in Doors and windows (Edit geometry…). Apply is one undo step.
 *
 * The classification and the geometry are linked by explicit actions only (forum topic 325): a classification the panels do
 * not make is noted (what the panels make beside what was chosen), nothing changed; Apply its geometry rebuilds the panels to
 * a code that has one plain geometry; Work it out from the panels goes the other way. The dialog has a fixed size
 * (`.dialog.fixed`): the list, the form and the preview each scroll in their own pane, so nothing in it resizes it.
 */

import { useEffect, useMemo, useState } from 'react';
import { AlertTriangle, Pencil, Plus, Trash2, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { SymbolPicker, useSymbolList } from '../core/symbols/SlotPicker';
import { PendingDialog } from '../core/PendingDialog';
import { openTypeDialog, typeToEdit } from '../../shell/typeToEdit';
import { Strokes, type Drawing } from './JoineryDialog';
import {
  CATEGORY_LABELS, MODE_LABELS, classLabel, familiesIn, familyOf, geometryOffer, lodLabel, reclassified, shows, useJoineryTaxonomy, withLod,
  type JoineryClass, type Mismatch, type PlanSymbol, type Representations,
} from './joineryTaxonomy';

interface Listed { id: string; name: string; kind: 'door' | 'window'; mark: string; classification: JoineryClass; own: boolean; mismatch: Mismatch | null }
interface StyleView { kind: 'door' | 'window'; classification: JoineryClass; own: boolean; mismatch: Mismatch | null; representations: Representations | null; plans: (Drawing & { lod: number; name: string | null; symbol: string | null })[] }

/** A plan in the type's frame (Y to the exterior) as the model draws it on a wall drawn left to right: the side it opens to up. */
const asInModel = (d: Drawing): Drawing => ({ strokes: d.strokes.map((s) => ({ ...s, pts: s.pts.map(([x, y]) => [x, -y] as [number, number]) })) });

export function JoineryStylesDialog() {
  const nodes = useSession((s) => s.nodes);
  const tax = useJoineryTaxonomy();
  const symbols = useSymbolList();
  const [list, setList] = useState<Listed[] | null>(null);
  const [category, setCategory] = useState<string>('');
  const [family, setFamily] = useState<string>('');
  const [picked, setPicked] = useState<string | null>(typeToEdit('joineryStyles'));
  const [style, setStyle] = useState<StyleView | null>(null);
  // What is being edited: the classification (null: worked out from the panels) and the plan symbols.
  const [cls, setCls] = useState<JoineryClass | null>(null);
  const [own, setOwn] = useState(false);
  const [plan, setPlan] = useState<PlanSymbol[]>([]);
  const [busy, setBusy] = useState(false);

  // The list follows the model (a type added, renamed or classified elsewhere).
  useEffect(() => {
    let live = true;
    void query<{ types: Listed[] }>('architecture.joineryStyleList', {}).then((r) => { if (live && r) setList(r.types); });
    return () => { live = false; };
  }, [nodes]);

  const shown = useMemo(() => (list ?? []).filter((t) => (!category || t.classification.category === category) && (!family || t.classification.family === family)), [list, category, family]);
  useEffect(() => { if (!picked && shown[0]) setPicked(shown[0].id); }, [picked, shown]);

  // The picked type's style, as saved, and its plans at the three levels; keepEdits: the classification and plan symbols being
  // edited stay (after Apply its geometry, which changes the panels only).
  const load = (id: string, keepEdits = false) => query<StyleView>('architecture.joineryStyle', { id }).then((s) => {
    if (!s) return;
    setStyle(s);
    if (keepEdits) return;
    setCls(s.classification);
    setOwn(s.own);
    setPlan(s.representations?.plan ?? []);
  });
  useEffect(() => { if (picked) void load(picked); }, [picked]);

  // Whether the classification being edited is one the panels make (forum topic 325), asked of the engine as it changes:
  // a note only, nothing is changed until the user applies the geometry or works the classification out from the panels.
  const [mismatch, setMismatch] = useState<Mismatch | null>(null);
  useEffect(() => {
    if (!picked || !style) { setMismatch(null); return; }
    let live = true;
    void query<{ mismatch: Mismatch | null }>('architecture.joineryMismatch', { id: picked, classification: own ? cls : null })
      .then((r) => { if (live) setMismatch(r?.mismatch ?? null); }, () => { if (live) setMismatch(null); });
    return () => { live = false; };
  }, [picked, style, own, cls]);

  if (!tax || !list) return <PendingDialog title="Door and window styles" />;
  const close = () => useUi.setState({ dialog: null });
  const kind = style?.kind ?? 'door';
  const fam = cls ? familyOf(tax, kind, cls.family) : undefined;
  const allFamilies = [...new Set([...tax.door.families, ...tax.window.families].map((f) => f.key))];
  const labelOf = (key: string) => tax.door.families.find((f) => f.key === key)?.label ?? tax.window.families.find((f) => f.key === key)?.label ?? key;
  const change = (patch: Partial<JoineryClass>) => { if (cls) { setCls(reclassified(tax, kind, cls, patch)); setOwn(true); } };

  const apply = async () => {
    if (!picked) return;
    setBusy(true);
    try {
      const representations = plan.length ? { plan: plan.map((p) => ({ name: p.name.trim(), symbol: p.symbol ?? null, lods: p.lods ?? [], fit: Boolean(p.fit) })), models: style?.representations?.models ?? null } : (style?.representations?.models ? { models: style.representations.models } : null);
      await execute('architecture.setJoineryStyle', { id: picked, classification: own ? cls : null, representations });
      await load(picked);
    } finally { setBusy(false); }
  };

  // Apply its geometry (forum topic 325): the type's panels rebuilt to the chosen code, the code stored with them, one undo step.
  const offer = geometryOffer(fam, cls, own);
  const applyGeometry = async () => {
    if (!picked || !cls) return;
    setBusy(true);
    try {
      await execute('architecture.applyJoineryGeometry', { id: picked, classification: cls });
      await load(picked, true);
    } finally { setBusy(false); }
  };

  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Door and window styles">
      <div className="dialog wide fixed joinery-styles">
        <header className="dialog-head">
          <span className="panel-title">Door and window styles</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body split">
          <div className="type-list">
            <label className="field-line"><span className="eyebrow">Category</span>
              <select data-field="style-filter-category" value={category} onChange={(e) => { setCategory(e.target.value); setFamily(''); }}>
                <option value="">All</option>
                {tax.categories.map((c) => <option key={c} value={c}>{CATEGORY_LABELS[c] ?? c}</option>)}
              </select></label>
            <label className="field-line"><span className="eyebrow">Type</span>
              <select data-field="style-filter-family" value={family} onChange={(e) => setFamily(e.target.value)}>
                <option value="">All</option>
                {allFamilies.map((f) => <option key={f} value={f}>{labelOf(f)}</option>)}
              </select></label>
            <ul className="style-list">
              {shown.map((t) => (
                <li key={t.id}>
                  <button type="button" className={`tree-item${picked === t.id ? ' on' : ''}`} data-style-type={t.name} title={t.name} onClick={() => setPicked(t.id)}>
                    <span className="style-name">{t.name}</span><span className="muted small"> · {t.classification.subtype ?? labelOf(t.classification.family)}</span>
                    {t.mismatch && <span className="warn-text" title="The panels do not make this type" data-mismatch="true"><AlertTriangle size={12} /></span>}
                  </button>
                </li>
              ))}
              {shown.length === 0 && <li className="muted small">No door or window type in this category.</li>}
            </ul>
          </div>
          {style && cls ? (
            <div className="joinery-edit">
              <div className="joinery-form">
                <h4 className="eyebrow">Classification</h4>
                <p className="muted small">{own ? 'Kept apart from the geometry: changing the panels does not change it.' : 'Worked out from the panels; choose any field to make it the type\'s own.'}</p>
                <label className="field-line"><span className="eyebrow">Category</span>
                  <select data-field="style-category" value={cls.category} onChange={(e) => change({ category: e.target.value })}>
                    {tax[kind].categories.map((c) => <option key={c.key} value={c.key}>{CATEGORY_LABELS[c.key] ?? c.key}</option>)}
                  </select></label>
                <label className="field-line"><span className="eyebrow">Type</span>
                  <select data-field="style-family" value={cls.family} onChange={(e) => change({ family: e.target.value })}>
                    {familiesIn(tax, kind, cls.category).map((f) => <option key={f.key} value={f.key}>{f.label}</option>)}
                  </select></label>
                <label className="field-line"><span className="eyebrow">Subtype</span>
                  <select data-field="style-subtype" value={cls.subtype ?? ''} onChange={(e) => change({ subtype: e.target.value || null })}>
                    <option value="">—</option>
                    {(fam?.subtypes ?? []).map((s) => <option key={s.code} value={s.code}>{s.code} {s.label}</option>)}
                  </select></label>
                {shows(fam, 'operationMode') && (
                  <label className="field-line"><span className="eyebrow">Operation</span>
                    <select data-field="style-operation-mode" value={cls.operationMode ?? ''} onChange={(e) => change({ operationMode: e.target.value || null })}>
                      <option value="">—</option>
                      {tax.operationModes.map((m) => <option key={m} value={m}>{MODE_LABELS[m] ?? m}</option>)}
                    </select></label>
                )}
                {mismatch && (
                  <div className="style-mismatch" role="status" data-note="style-mismatch">
                    <p className="warn-text small"><AlertTriangle size={12} /> The panels do not make this type: the plan and the 3D draw what the panels make.</p>
                    <p className="small"><span className="muted">Panels make</span> <b data-derived={mismatch.derived.subtype ?? mismatch.derived.family}>{classLabel(tax, kind, mismatch.derived)}</b></p>
                    <p className="small"><span className="muted">Chosen</span> <b>{classLabel(tax, kind, mismatch.chosen)}</b></p>
                  </div>
                )}
                <div className="row wrap">
                  {offer === 'apply' && (
                    <button type="button" className="btn small" data-action="style-apply-geometry" disabled={busy}
                      title="Rebuilds the type's panels to this code, as one undo step; its size, frame, details and plan symbols stay."
                      onClick={() => void applyGeometry()}>Apply its geometry</button>
                  )}
                  {own && <button type="button" className="btn small" data-action="style-derive" onClick={() => setOwn(false)}>Work it out from the panels</button>}
                </div>
                {offer === 'none' && <p className="muted small" data-note="style-no-geometry">This code has no one geometry to apply: draw it with Edit geometry…</p>}

                <h4 className="eyebrow">Plan symbols</h4>
                <p className="muted small">Lapin's symbol draws at every level no symbol is given. A symbol of yours is drawn at the opening's middle, its top towards the side the door opens to.</p>
                {plan.map((p, i) => (
                  <div key={i} className="field-line" data-plan-symbol={i}>
                    <input aria-label="Name" value={p.name} onChange={(e) => setPlan(plan.map((x, j) => j === i ? { ...x, name: e.target.value } : x))} />
                    <SymbolPicker field="joinery-plan-symbol" value={p.symbol ?? null} list={symbols} category="other" noneLabel="Lapin's symbol"
                      onChange={(id) => setPlan(plan.map((x, j) => j === i ? { ...x, symbol: id } : x))} />
                    <span style={{ display: 'flex', gap: 12, flexWrap: 'nowrap' }} data-lods>{tax.lods.map((l) => (
                      <label key={l} className="check"><input type="checkbox" data-lod={l} checked={(p.lods ?? []).includes(l)} onChange={(e) => setPlan(withLod(plan, i, l, e.target.checked))} />{lodLabel(l)}</label>
                    ))}</span>
                    <label className="check" title="Stretched along the wall to the opening's width"><input type="checkbox" checked={Boolean(p.fit)} onChange={(e) => setPlan(plan.map((x, j) => j === i ? { ...x, fit: e.target.checked } : x))} />Fit to width</label>
                    <button type="button" className="icon" title="Remove" aria-label="Remove" onClick={() => setPlan(plan.filter((_, j) => j !== i))}><Trash2 size={13} /></button>
                  </div>
                ))}
                <button type="button" className="btn small" data-action="style-add-plan-symbol" onClick={() => setPlan([...plan, { name: `Symbol ${plan.length + 1}`, symbol: null, lods: [], fit: false }])}><Plus size={12} /> Add plan symbol</button>
              </div>
              <div className="joinery-preview">
                <span className="eyebrow">Plan by level of development</span>
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8 }}>
                  {style.plans.map((d) => (
                    <figure key={d.lod} data-preview-lod={d.lod}>
                      <Strokes drawing={asInModel(d)} w={120} h={100} label={`Plan at LOD ${d.lod}`} />
                      <figcaption className="muted small">{lodLabel(d.lod)} · {d.symbol ? d.name : 'Lapin\'s symbol'}</figcaption>
                    </figure>
                  ))}
                </div>
                <p className="muted small">The preview shows the type as saved: Apply to see a change.</p>
              </div>
            </div>
          ) : <div className="joinery-edit muted">Pick a door or window type.</div>}
        </div>
        <footer className="dialog-foot">
          <button type="button" className="btn" data-action="style-edit-geometry" disabled={!picked} onClick={() => openTypeDialog('joinery', picked)}><Pencil size={13} /> Edit geometry…</button>
          <span className="spacer" />
          <button type="button" className="btn" onClick={close}>Close</button>
          <button type="button" className="btn primary" data-action="style-apply" disabled={!picked || busy} onClick={() => void apply()}>Apply</button>
        </footer>
      </div>
    </div>
  );
}
