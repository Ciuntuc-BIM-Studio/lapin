/**
 * A roof in the inspector: its style (one click puts every rule back), and
 * its edges, each an eave or a gable with its own pitch and overhang (blank:
 * as the roof). The roof's other fields are in the class's own list below.
 */

import { useEffect, useState } from 'react';
import { projectOf } from '../../shell/nodeIndex';
import { Blocks, Plus, Save, Settings2 } from 'lucide-react';
import { ofClass, typeOf } from '../../engine/model';
import { ask, textField } from '../../shell/AskBox';
import { sameKind } from '../../shell/params';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { t, useLang } from '../../i18n';
import { LengthField, SlopeField } from '../../shell/cells';
import { slopeMark, slopeText } from '../../shell/slopeInput';
import { mergeEdge, type Edge } from './roofEdges';
import { lengthText, useStandards } from '../../engine/unitsStore';
import { depthOf, lengthOf, MIN_SIZE, openingName, widthOf, type RoofOpeningProps } from './roofOpeningGrips';
import { openCutout } from './roofCutout';
import {
  applyRoofTemplateArgs, isUserRoofTemplateId, libraryRoofTemplates, subscribeRoofTemplates,
  type UserRoofTemplate,
} from './roofTemplateLibrary';

type Style = { id: string; label: string; family: string; shape: string; pitch: number; covering: string };

export function RoofSection({ node }: { node: NodeDto }) {
  const info = useSession((s) => s.info);
  const slopeUnit = useStandards((s) => s.slopeInput);
  useLang((s) => s.lang); // a style's option names its shape in the language chosen
  const styles = (info?.catalogs['architecture.roofStyles'] as unknown as Style[] | undefined) ?? [];
  // The project's own styles (decision 233) first.
  const project = useSession((s) => projectOf(s.nodes));
  const own = (project?.props.roofStyles as { id: string; label: string; shape: string; pitch: number }[] | undefined) ?? [];
  const [userTemplates, setUserTemplates] = useState<UserRoofTemplate[]>(() => libraryRoofTemplates());
  useEffect(() => subscribeRoofTemplates(() => setUserTemplates(libraryRoofTemplates())), []);
  // Its type (issue #151): the type parameters and, made from a roof, the build-up its roofs share.
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const model = { nodes, relations };
  const type = typeOf(model, node.id);
  const roofTypes = ofClass(model, 'IfcRoofType');
  const newType = async () => {
    const r = await ask('New roof type', [textField('name', 'Type name', `${node.name} type`)]);
    const name = r ? String(r.name).trim() : '';
    if (name) void execute('architecture.createRoofType', { name, roofId: node.id });
  };
  const contour = (node.props.contour as number[][] | undefined) ?? [];
  const arcs = (node.props.arcs as number[] | undefined) ?? [];
  const edges = (node.props.edges as Edge[] | undefined) ?? [];
  const setEdge = (i: number, patch: Partial<NonNullable<Edge>> | null) => void execute('architecture.updateRoof', { id: node.id, edges: mergeEdge(edges, contour.length, i, patch) });
  const pickStyleOrTemplate = (val: string) => {
    if (isUserRoofTemplateId(val)) {
      const tpl = userTemplates.find((u) => u.id === val);
      if (tpl) void execute('architecture.updateRoof', applyRoofTemplateArgs(node.id, tpl, contour as [number, number][]));
      return;
    }
    void execute('architecture.roofStyle', { id: node.id, style: val });
  };
  return (
    <div className="layers">
      <label className="type-pick" title="The roof's type: its type parameters (Pset_RoofCommon and your own sets) and, when made from a roof, the build-up every roof of the type shares (covering, deck, layers, framing, gutters); the shape stays each roof's own">
        <span className="eyebrow">Type</span>
        <span className="row">
          <select data-testid="roof-type" value={type?.type === 'IfcRoofType' ? type.id : ''} disabled={!node.editable}
            onChange={(e) => void execute('architecture.setRoofType', { ids: sameKind(node), typeId: e.target.value || null })}>
            <option value="">No type</option>
            {roofTypes.map((rt) => <option key={rt.id} value={rt.id}>{rt.name}</option>)}
          </select>
          <button type="button" className="icon" data-testid="roof-type-new" title="New roof type from this roof…" aria-label="New roof type from this roof…" disabled={!node.editable} onClick={() => void newType()}><Plus size={14} /></button>
          {type?.type === 'IfcRoofType' && (
            <button type="button" className="icon" data-testid="roof-type-save" title="Save this roof's build-up to its type: every roof of the type takes it" aria-label="Save this roof's build-up to its type: every roof of the type takes it" disabled={!node.editable}
              onClick={() => void execute('architecture.updateRoofType', { id: type.id, roofId: node.id })}><Save size={14} /></button>
          )}
        </span>
      </label>
      <label className="type-pick">
        <span className="eyebrow">Style</span>
        <span className="row">
        <select value={(node.props.style as string | undefined) ?? ''} disabled={!node.editable}
          onChange={(e) => pickStyleOrTemplate(e.target.value)}>
          {!node.props.style && <option value="">Shaped by hand</option>}
          {own.length > 0 && <optgroup label={t('Project')}>{own.map((s) => <option key={s.id} value={s.id}>{`${s.label} · ${t(s.shape)}${s.shape === 'barrel' ? '' : ` ${s.pitch}°`}`}</option>)}</optgroup>}
          {userTemplates.length > 0 && <optgroup label={t('User templates')}>{userTemplates.map((tpl) => <option key={tpl.id} value={tpl.id}>{`${tpl.label} · ${t(tpl.shape)}${tpl.shape === 'barrel' ? '' : ` ${tpl.pitch}°`}`}</option>)}</optgroup>}
          {styles.map((s) => <option key={s.id} value={s.id}>{`${s.label} · ${t(s.shape)}${s.shape === 'barrel' ? '' : ` ${s.pitch}°`}`}</option>)}
        </select>
        <button type="button" className="icon" title="Roof configurator…" aria-label="Roof configurator…" disabled={!node.editable} onClick={() => useUi.setState({ dialog: 'roof', roofId: node.id })}><Settings2 size={14} /></button>
        </span>
      </label>
      <table className="roof-edges with-arcs">
        <thead><tr><th title="Edge">Edge</th><th title="Kind">Kind</th><th data-no-i18n>{slopeMark(slopeUnit)}</th><th title="Overhang">Overhang</th><th title="Arc">Arc</th></tr></thead>
        <tbody>
          {contour.map((p, i) => {
            const q = contour[(i + 1) % contour.length];
            const e = edges[i] ?? null;
            const len = Math.hypot(q[0] - p[0], q[1] - p[1]);
            return (
              <tr key={i}>
                <td className="num" title={lengthText(len)}>{i + 1}</td>
                <td>
                  <select value={e?.kind ?? ''} disabled={!node.editable} data-i18n-ctx="edge" onChange={(ev) => setEdge(i, { kind: (ev.target.value || undefined) as 'eave' | 'gable' | 'halfhip' | undefined })}>
                    <option value="">auto</option><option value="eave">eave</option><option value="gable">gable</option><option value="halfhip">halfhip</option>
                  </select>
                </td>
                <td><SlopeField degrees={e?.pitch} blank noUnit readOnly={!node.editable} placeholder={String(node.props.pitch ?? '')} onCommit={(v) => setEdge(i, { pitch: v ?? undefined })} /></td>
                <td><LengthField metres={e?.overhang} blank noUnit readOnly={!node.editable} onCommit={(v) => setEdge(i, { overhang: v ?? undefined })} /></td>
                <td><LengthField metres={arcs[i] || null} blank noUnit readOnly={!node.editable} title="Arc rise (m off the chord; empty or 0 straight)" onCommit={(v) => void execute('architecture.setEdgeArc', { id: node.id, index: i, rise: v ?? 0 })} /></td>
              </tr>
            );
          })}
        </tbody>
      </table>
      {/* The edges' own pitches over the roof's (in-app report #369, decision 4235): said, so Pitch (eaves) is not taken for the one used. */}
      {(() => {
        const own = contour.map((_, i) => edges[i]?.pitch).map((v, i) => (typeof v === 'number' ? i + 1 : 0)).filter((i) => i > 0);
        if (node.props.shape === 'flat' || node.props.shape === 'barrel' || own.length === 0) return null;
        // In the project's slope unit (forum topic 646): the phrase's ° becomes % when slopes are typed in percent.
        const pitch = typeof node.props.pitch === 'number' ? slopeText(node.props.pitch, slopeUnit) : String(node.props.pitch ?? '');
        const mark = slopeMark(slopeUnit) === '%' ? ' %' : '°';
        return (
          <p className="muted small" data-testid="roof-edge-pitches">
            {own.length === contour.length
              ? t('Every edge has its own pitch in the table: Pitch (eaves) {0}° is not used.').replace('{0}°', pitch + mark).replace('{0}', pitch)
              : t('Edges with their own pitch: {0}; the others take Pitch (eaves) {1}°.').replace('{0}', own.join(', ')).replace('{1}°', pitch + mark).replace('{1}', pitch)}
          </p>
        );
      })()}
      {/* The ridge's height (in-app report #368, decision 4234): shown as the shape gives it; a new one sets the roof's pitch. */}
      {typeof node.props.ridgeHeight === 'number' && (
        <label className="type-pick" title="The ridge's height over the storey's level, to the covering's top: give one and the roof's pitch is worked out from it">
          <span className="eyebrow">Ridge height</span>
          <LengthField metres={node.props.ridgeHeight} min={0.01} readOnly={!node.editable} testId="roof-ridge-height"
            onCommit={(v) => { if (v != null) void execute('architecture.setRoofRidgeHeight', { id: node.id, height: v }); }} />
        </label>
      )}
      {/* Where two roofs meet (decisions 847, 4230): on by default (nothing stored), this roof is trimmed to the main roof it meets; off, it is not. */}
      <label className="check" title="On: where this roof meets a main roof (higher cut priority, else higher, else larger) it is trimmed to that roof's top, with valleys; the main roof is never cut. Off: this roof is kept whole">
        <input type="checkbox" data-testid="roof-meets-roofs" checked={node.props.meetsRoofs !== false} disabled={!node.editable}
          onChange={(e) => void execute('architecture.updateRoof', { id: node.id, attrs: { meetsRoofs: e.target.checked ? null : false } })} />
        Meets other roofs
      </label>
      {/* Joined by hand to its main roof (Join roofs, decision 4314): which one, and the pick given back. */}
      {typeof node.props.joinTo === 'string' && (
        <p className="muted small" data-testid="roof-joined-to">
          {t('Joined by hand to')} {nodes.get(node.props.joinTo)?.name ?? node.props.joinTo}
          {' '}
          <button type="button" className="link" disabled={!node.editable} title="Give the main roof back to the automatic pick: the higher cut priority, else the higher roof, else the larger"
            onClick={() => void execute('architecture.joinRoofs', { roofId: node.id })}>Automatic</button>
        </p>
      )}
      {Array.isArray(node.props.layers) && node.props.layers.length > 0 && (
        <p className="muted small">
          Layers: {node.props.layers.length} · {lengthText((node.props.layers as { thickness?: number }[]).reduce((s, l) => s + (l.thickness ?? 0), 0))}
          {' '}
          <button type="button" className="link" disabled={!node.editable} onClick={() => useUi.setState({ dialog: 'roof', roofId: node.id })}>Edit…</button>
        </p>
      )}
      {Array.isArray(node.props.openings) && node.props.openings.length > 0 && (
        <table className="roof-openings">
          <caption className="muted small">Roof windows, dormers and cut-outs: drag one's middle grip in plan to move it, its edges' grips to resize it; ×, Delete over its grip or a right-click on it removes it.</caption>
          <tbody>
            {(node.props.openings as unknown as RoofOpeningProps[]).map((o) => (
              <tr key={o.id}>
                <td>{openingName(o)}</td>
                {/* Its size as the model keeps it (decision 280): the width along the eave, the length up the slope (a dormer's follows its heights). */}
                <td><LengthField metres={widthOf(o)} min={MIN_SIZE} noUnit readOnly={!node.editable} title="Width" onCommit={(v) => { if (v != null) void execute('architecture.updateRoofOpening', { roofId: node.id, id: o.id, width: v }); }} /></td>
                <td>{o.kind === 'dormer' ? <span className="muted small">dormer</span>
                  : o.kind === 'cutout' ? <LengthField metres={depthOf(o)} min={0.8} readOnly={!node.editable} title="Depth in plan, from the front line to the back wall" testId="roof-cutout-depth" onCommit={(v) => { if (v != null) void execute('architecture.updateRoofOpening', { roofId: node.id, id: o.id, depth: v }); }} />
                  : <LengthField metres={lengthOf(o)} min={MIN_SIZE} readOnly={!node.editable} title="Length up the slope" onCommit={(v) => { if (v != null) void execute('architecture.updateRoofOpening', { roofId: node.id, id: o.id, length: v }); }} />}</td>
                <td>{o.kind === 'cutout' && <button type="button" className="icon mini" title="Roof cut-out settings…" aria-label="Roof cut-out settings…" data-testid="roof-cutout-settings" disabled={!node.editable} onClick={() => openCutout(node.id, o.id)}><Settings2 size={12} /></button>}
                  <button type="button" className="icon mini" title="Remove" aria-label="Remove" onClick={() => void execute('architecture.removeRoofOpening', { roofId: node.id, id: o.id })}>×</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      <button type="button" className="btn compact" data-testid="roof-unfolded-covering" title="Unfolded 2D covering plan at 1:50 with dimensions and areas"
        onClick={() => void execute('architecture.unfoldRoofCovering', { id: node.id }).then((r) => { const id = (r as { id?: string } | null)?.id; if (id) useUi.setState({ view: 'drawing', drawingViewId: id }); })}>
        Unfolded covering
      </button>

      {node.editable && (
        <div className="row-wrap">
          <button type="button" className="btn" data-action="roof-explode"
            title="Convert the roof's parts into editable 3D solids"
            onClick={() => void execute('architecture.explodeRoof', { id: node.id }).then((r) => {
              const ids = (r as { ids?: string[] } | null)?.ids ?? [];
              if (ids.length) {
                useUi.setState({ selected: ids, selection: ids[0] ?? null });
                notify('Roof exploded into editable 3D solids.');
              }
            })}><Blocks size={14} />Explode</button>
        </div>
      )}
    </div>
  );
}
