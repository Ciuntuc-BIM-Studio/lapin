/**
 * A roof cut-out's configurator (decision 1155, docs/plan-roof-cutout.md): the balcony cut into the slope, its presets on the
 * left, its settings (size and front, floor, walls, guard), and the section through its middle as the engine builds the draft
 * (architecture.roofCutoutPreview). Apply is one step; Remove takes it (and its back wall) out.
 */
import { useEffect, useState } from 'react';
import { RotateCcw, Trash2, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { ofClass } from '../../engine/model';
import { t, useLang } from '../../i18n';
import { LengthField, NumberField } from '../../shell/cells';
import { confirmAction } from '../../shell/prompts';
import { PendingDialog } from '../core/PendingDialog';
import { CUTOUT_DEFAULTS, CUTOUT_PRESETS, RAIL_STYLES, useCutoutDialog, type CutoutFields } from './roofCutout';

type Poly = [number, number][];
interface Preview {
  problem?: string; note?: string;
  /** Across a ridge, a hip or a valley: the roof opened through, no balcony to draw. */
  through?: boolean;
  roof?: Poly[]; floor?: Poly; cheek?: Poly; parapet?: Poly; back?: Poly; railing?: Poly;
  summary?: [string, string][];
}

/** The section through the cut-out's middle: the roof cut, a cheek beyond, the floor, the parapet, the back wall, the railing. */
export function CutoutSection({ p }: { p: Preview }) {
  const all = [...(p.roof ?? []).flat(), ...(p.floor ?? []), ...(p.cheek ?? []), ...(p.parapet ?? []), ...(p.back ?? []), ...(p.railing ?? [])];
  if (all.length === 0) return null;
  const xs = all.map((q) => q[0]), zs = all.map((q) => q[1]);
  const [x0, x1, z0, z1] = [Math.min(...xs), Math.max(...xs), Math.min(...zs), Math.max(...zs)];
  const W = 320, H = 220, pad = 14;
  const k = Math.min((W - 2 * pad) / Math.max(x1 - x0, 0.1), (H - 2 * pad) / Math.max(z1 - z0, 0.1));
  const X = (x: number) => pad + (x - x0) * k, Z = (z: number) => H - pad - (z - z0) * k;
  const pts = (q: Poly) => q.map(([x, z]) => `${X(x)},${Z(z)}`).join(' ');
  return (
    <svg className="roof-plot" viewBox={`0 0 ${W} ${H}`} width={W} height={H} data-testid="cutout-section">
      {p.cheek && <polygon points={pts(p.cheek)} fill="#efece6" stroke="#8a8a8a" strokeWidth={0.6} strokeDasharray="3 2"><title>{t('Cheek wall, beyond')}</title></polygon>}
      {(p.roof ?? []).map((q, i) => <polygon key={i} points={pts(q)} fill="#b0563d" stroke="#2a2a2a" strokeWidth={0.8}><title>{t('Roof')}</title></polygon>)}
      {p.floor && <polygon points={pts(p.floor)} fill="#b8b4ac" stroke="#2a2a2a" strokeWidth={0.8}><title>{t('Floor')}</title></polygon>}
      {p.parapet && <polygon points={pts(p.parapet)} fill="#d9d4c9" stroke="#2a2a2a" strokeWidth={0.8}><title>{t('Parapet')}</title></polygon>}
      {p.back && <polygon points={pts(p.back)} fill="#d9d4c9" stroke="#2a2a2a" strokeWidth={0.8}><title>{t('Back wall')}</title></polygon>}
      {p.railing && <polyline points={pts(p.railing)} fill="none" stroke="#3a3d42" strokeWidth={2.5}><title>{t('Railing')}</title></polyline>}
      <line x1={pad / 2} x2={W - pad / 2} y1={Z(0)} y2={Z(0)} stroke="#b4502a" strokeWidth={0.6} strokeDasharray="5 3" />
    </svg>
  );
}

const field = (label: string, input: React.ReactNode, key: string, title?: string) => (
  <label key={key} className="field-line roof-field" data-field={key} title={title}><span className="eyebrow">{label}</span>{input}</label>
);

export function RoofCutoutDialog() {
  useLang((s) => s.lang);
  const { roofId, id } = useCutoutDialog();
  const node = useSession((s) => (roofId ? s.nodes.get(roofId) : undefined));
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const error = useSession((s) => s.error);
  const [draft, setDraft] = useState<CutoutFields>({});
  const [preview, setPreview] = useState<Preview | null>(null);
  const entry = (Array.isArray(node?.props.openings) ? (node!.props.openings as unknown as ({ id: string; name?: string; kind?: string } & CutoutFields)[]) : []).find((o) => o.id === id);

  useEffect(() => {
    if (!roofId || !id) return;
    let live = true;
    void query<Preview>('architecture.roofCutoutPreview', { roofId, id, ...draft }).then((p) => { if (live) setPreview(p); });
    return () => { live = false; };
  }, [roofId, id, draft, node]);
  useEffect(() => { if (!entry) useUi.setState({ dialog: null }); }, [entry]);

  if (!node || !entry || !id) return <PendingDialog title="Roof cut-out" />;
  const close = () => useUi.setState({ dialog: null });
  const dirty = Object.keys(draft).length > 0;
  const v = <K extends keyof CutoutFields>(k: K): CutoutFields[K] => (k in draft ? draft[k] : entry[k] ?? (CUTOUT_DEFAULTS as CutoutFields)[k]);
  const set = (patch: CutoutFields) => setDraft((d) => ({ ...d, ...patch }));
  const apply = async () => {
    await execute('architecture.updateRoofOpening', { roofId: node.id, id, ...draft });
    if (!useSession.getState().error) setDraft({});
  };
  const remove = async () => {
    if (!(await confirmAction(t('Remove this roof cut-out and its back wall?')))) return;
    await execute('architecture.removeRoofOpening', { roofId: node.id, id });
    close();
  };
  const model = { nodes, relations };
  const slabTypes = ofClass(model, 'IfcSlabType');
  const wallTypes = ofClass(model, 'IfcWallType');
  const choice = <K extends keyof CutoutFields>(k: K, options: [string, string][], title?: string) => (
    <select value={String(v(k) ?? '')} data-testid={`cutout-${String(k)}`} title={title} onChange={(e) => set({ [k]: e.target.value } as CutoutFields)}>
      {options.map(([val, label]) => <option key={val} value={val}>{t(label)}</option>)}
    </select>
  );
  const length = <K extends keyof CutoutFields>(k: K, min: number, max: number) => (
    <LengthField metres={v(k) as number | undefined} min={min} max={max} testId={`cutout-${String(k)}`} onCommit={(m) => { if (m != null) set({ [k]: m } as CutoutFields); }} />
  );
  const parapet = v('floorMode') === 'parapet';

  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Roof cut-out">
      <div className="dialog wide roof-dialog" data-testid="roof-cutout-dialog">
        <header className="dialog-head">
          <span className="panel-title">Roof cut-out <span className="muted small" data-no-i18n>· {entry.name ?? ''}</span></span>
          <button type="button" className="icon" onClick={async () => { if (!dirty || await confirmAction(t('Close without applying the changes?'))) close(); }} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body split">
          <div className="type-list roof-styles">
            <button type="button" className={`tree-item${!dirty ? ' on' : ''}`} onClick={() => setDraft({})} title="The cut-out as it is">As it is</button>
            <p className="eyebrow">Presets</p>
            {CUTOUT_PRESETS.map((p) => (
              <button key={p.id} type="button" className="tree-item" data-cutout-preset={p.id} onClick={() => setDraft({ ...p.fields })}><span className="grow">{t(p.label)}</span></button>
            ))}
          </div>
          <div className="roof-edit">
            <div className="joinery-edit">
              <div className="joinery-form">
                <p className="eyebrow">Size</p>
                {field(t('Width'), length('width', 0.8, 30), 'width')}
                {field(t('Depth'), length('depth', 0.8, 30), 'depth', t('In plan, from the front line to the back wall'))}
                {field(t('Front'), choice('front', [['setback', 'Set back up the slope'], ['eave', 'At the eave']]), 'front')}
                {field(t('Roof kept over the back'), length('covered', 0, 30), 'covered')}
                <p className="eyebrow">Floor</p>
                {field(t('Floor level'), choice('floorMode', [['parapet', 'Under the roof at the front'], ['level', 'Over the storey']]), 'floorMode')}
                {field(t(parapet ? 'Under the roof at the front' : 'Over the storey'), length('floorValue', -5, 5), 'floorValue')}
                {field(t('Floor type'), (
                  <select value={v('floorTypeId') ?? ''} data-testid="cutout-floorTypeId" onChange={(e) => set({ floorTypeId: e.target.value || null })}>
                    <option value="">{t('No type')}</option>
                    {slabTypes.map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}
                  </select>
                ), 'floorTypeId')}
                {!v('floorTypeId') && field(t('Floor thickness'), length('floorThickness', 0.05, 1), 'floorThickness')}
                {field(t('Fall to the front'), <NumberField value={v('fall') as number | undefined} min={0} max={10} suffix="%" onCommit={(n) => { if (n != null) set({ fall: n }); }} />, 'fall')}
                <p className="eyebrow">Walls</p>
                {field(t('Wall type'), (
                  <select value={v('wallTypeId') ?? ''} data-testid="cutout-wallTypeId" onChange={(e) => set({ wallTypeId: e.target.value || null })}>
                    <option value="">{t('No type')}</option>
                    {wallTypes.map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}
                  </select>
                ), 'wallTypeId', t('The cheeks and the back wall'))}
                {!v('wallTypeId') && field(t('Wall thickness'), length('wallThickness', 0.05, 1), 'wallThickness')}
                {field(t('Back wall'), choice('backWall', [['wall', 'A wall (takes a door)'], ['part', 'Part of the roof']]), 'backWall')}
                <p className="eyebrow">Guard</p>
                {field(t('Guard'), choice('guard', [['railing', 'Railing'], ['parapet', 'Parapet'], ['none', 'None']]), 'guard')}
                {v('guard') !== 'none' && field(t('Guard height'), length('guardHeight', 0.3, 2.5), 'guardHeight')}
                {v('guard') === 'railing' && field(t('Railing'), choice('railStyle', RAIL_STYLES.map((r) => [r, r])), 'railStyle')}
                <label className="field-line roof-field check" data-field="flashing">
                  <input type="checkbox" checked={v('flashing') !== false} onChange={(e) => set({ flashing: e.target.checked })} />
                  <span>{t('Covering returned over the walls')}</span>
                </label>
              </div>
              <div className="joinery-preview">
                {preview && !preview.problem && !preview.through && <CutoutSection p={preview} />}
                {!preview?.through && <p className="muted small">{t('Section through its middle; the dashed line is its floor at the back wall.')}</p>}
                {preview?.problem && <p className="error-text">{preview.problem}</p>}
                {preview?.note && <p className="muted small">{preview.note}</p>}
                {preview?.summary && (
                  <dl className="fields roof-summary">
                    {preview.summary.map(([k, val]) => <div key={k} className="contents"><dt>{k}</dt><dd className="num">{val}</dd></div>)}
                  </dl>
                )}
              </div>
              <div className="row joinery-actions">
                <span className="muted small grow">{dirty ? 'Changed, not applied yet' : ''}</span>
                <button type="button" className="btn" onClick={() => void remove()}><Trash2 size={14} />Remove</button>
                <button type="button" className="btn" disabled={!dirty} onClick={() => setDraft({})}><RotateCcw size={14} />Reset</button>
                <button type="button" className="btn primary" data-testid="cutout-apply" disabled={!dirty || Boolean(preview?.problem)} onClick={() => void apply()}>Apply</button>
              </div>
              {error && <p className="error-text" role="alert">{error}</p>}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
