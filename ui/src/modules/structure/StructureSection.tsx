/** A column, beam, footing or pile in the inspector: its type (and the structure types dialog), what it is made of; a pad footing's or a pile's level. */

import { useEffect, useState } from 'react';
import { Settings2 } from 'lucide-react';
import { execute, query, useSession } from '../../engine/session';
import { ofClass, typeOf } from '../../engine/model';
import type { NodeDto } from '../../engine/protocol';
import { describeType } from './describe';
import { sameKind } from '../../shell/params';
import { Cell, LengthField } from '../../shell/cells';
import { formatSlope, parseSlope, slopeOfBeam } from './beamOptions';
import type { PadLevel } from './padLevel';
import { anchorageParts, embedSource, type PileLevel } from './piles';
import { openTypeDialog } from '../../shell/typeToEdit';
import { typeMaterialName } from './typeMaterial';
import { PileSoilOverride } from './PileSoilFields';

const TYPE_CLASS: Record<string, string> = { IfcColumn: 'IfcColumnType', IfcBeam: 'IfcBeamType', IfcFooting: 'IfcFootingType', IfcPile: 'IfcPileType' };
/** A footing at a point: a pad, or a pile cap (decision 1018), whose level is a pad's. */
const AT_POINT = ['PAD_FOOTING', 'PILE_CAP'];

export function StructureSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const model = { nodes, relations };
  const type = typeOf(model, node.id);
  const pad = AT_POINT.includes(String(node.props.predefinedType));
  const types = ofClass(model, TYPE_CLASS[node.type] ?? '').filter((t) => node.type !== 'IfcFooting' || (t.props.kind === 'pad') === pad);
  return (
    <div className="layers">
      <label className="type-pick">
        <span className="eyebrow">Type</span>
        <span className="row">
          <select value={type?.id ?? ''} disabled={!node.editable} onChange={(e) => void execute('structure.setType', { ids: sameKind(node), typeId: e.target.value })}>
            {types.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
          </select>
          <button type="button" className="icon" title="Structure types…" aria-label="Structure types…" onClick={() => openTypeDialog('structureTypes', type?.id)}><Settings2 size={14} /></button>
        </span>
      </label>
      <p className="muted small">{describeType(type)}</p>
      {/* Its type's material (forum topic 190), changed in the type: shown here so it is found. */}
      {type && typeMaterialName(type, nodes) && (
        <p className="small row" data-testid="structure-material">
          <span className="eyebrow">{type.props.kind === 'strip' && !type.props.profile ? 'Footing material' : 'Material'}</span>
          <span data-no-i18n>{typeMaterialName(type, nodes)}</span>
          <button type="button" className="btn small" title="The material is the type's: change it in Structure types, and every element of the type follows" onClick={() => openTypeDialog('structureTypes', type.id)}>Change in type…</button>
        </p>
      )}
      {pad && node.type === 'IfcFooting' && <PadLevelFields node={node} />}
      {node.type === 'IfcPile' && <PileLevelFields node={node} />}
      {node.type === 'IfcPile' && <PileSoilOverride node={node} />}
      {node.type === 'IfcBeam' && <BeamSlopeField node={node} />}
    </div>
  );
}

/**
 * A pad footing's level (decision 507): its top and bottom as absolute elevations, what decides them (the column it follows,
 * its own top, its level), its own top to type (which unlinks it) and the way back to the column's base.
 */
function PadLevelFields({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const [level, setLevel] = useState<PadLevel | null>(null);
  useEffect(() => { let live = true; void query<PadLevel>('structure.padLevel', { id: node.id }).then((r) => { if (live) setLevel(r); }); return () => { live = false; }; }, [node.id, nodes]);
  if (!level) return null;
  const pads = () => sameKind(node).filter((id) => AT_POINT.includes(String(nodes.get(id)?.props.predefinedType)));
  const editable = node.editable !== false;
  return (
    <div className="pad-level" data-testid="pad-level">
      <span className="eyebrow">Level</span>
      <p className="muted small" data-testid="pad-level-rule">
        {level.rule === 'column' && level.column
          ? <><span>At the base of the column</span> <span data-no-i18n>„{level.column.name}”{level.column.storey ? ` · ${level.column.storey}` : ''}</span></>
          : level.rule === 'own' ? <span>Its own top: it does not follow a column.</span>
            : level.follows ? <span>No column over it: its type's bottom under its level.</span>
              : <span>Where its IFC file puts it.</span>}
      </p>
      <dl className="fields">
        <dt title="An elevation of its own for its top: it no longer follows the column">Top</dt>
        <dd><LengthField metres={level.top} readOnly={!editable} testId="pad-top"
          onCommit={(m) => { if (m != null) void execute('structure.setPadLevel', { ids: pads(), top: m }); }} /></dd>
        <dt>Bottom</dt>
        <dd><LengthField metres={level.bottom} readOnly testId="pad-bottom" onCommit={() => undefined} /></dd>
      </dl>
      {editable && (level.rule === 'own' || !level.follows) && (
        <button type="button" className="btn" data-testid="pad-follow" onClick={() => void execute('structure.setPadLevel', { ids: pads(), follow: true })}>At the column's base</button>
      )}
    </div>
  );
}

/**
 * A pile's level (decision 1018): its top and toe as absolute elevations, and what decides them: the footing it carries (its
 * head that far into it, following it), or its level plus its Top offset; and a way to free it from its footing. How its head is
 * held in the footing, how far it goes in (its own Into the footing, else its type's, else NP 123 9.4.4's) and its bars' least
 * anchorage there (decision 1026): information; the rebar module's pile cage (decision 1035) lays the bars by it.
 */
function PileLevelFields({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const [level, setLevel] = useState<PileLevel | null>(null);
  useEffect(() => { let live = true; void query<PileLevel>('structure.pileLevel', { id: node.id }).then((r) => { if (live) setLevel(r); }); return () => { live = false; }; }, [node.id, nodes]);
  if (!level) return null;
  const editable = node.editable !== false;
  const bars = anchorageParts(level.barAnchorage);
  const source = embedSource(node, typeOf({ nodes, relations }, node.id));
  return (
    <div className="pad-level" data-testid="pile-level">
      <span className="eyebrow">Level</span>
      <p className="muted small" data-testid="pile-level-rule">
        {level.rule === 'cap' && level.cap
          ? <><span>Carries the footing</span> <span data-no-i18n>„{level.cap.name}”</span>. <span>Its head goes into the footing and follows it.</span></>
          : <span>Under no footing: its level plus its Top offset.</span>}
      </p>
      <dl className="fields">
        <dt>Top elevation</dt>
        <dd><LengthField metres={level.top} readOnly testId="pile-top" onCommit={() => undefined} /></dd>
        <dt>Toe elevation</dt>
        <dd><LengthField metres={level.bottom} readOnly testId="pile-toe" onCommit={() => undefined} /></dd>
        {level.connection && <>
          <dt title="How the head is held in the footing: the pile type's">Head in the footing</dt>
          <dd data-testid="pile-connection" data-i18n-ctx="pile">{level.connection === 'fixed' ? <span>Fixed</span> : <span>Pinned</span>}</dd>
        </>}
        {typeof level.embed === 'number' && <>
          <dt title="How far the intact concrete head goes into the footing: the pile's own Into the footing, else its type's, else NP 123 9.4.4's (indicative: 5 cm pinned, 15 cm fixed)">Head embedded</dt>
          <dd><LengthField metres={level.embed} readOnly testId="pile-embed-effective" onCommit={() => undefined} />{' '}
            <span className="muted small" data-testid="pile-embed-source">{source === 'own' ? <span>the pile&apos;s own</span> : source === 'type' ? <span>the type&apos;s</span> : <span data-no-i18n>NP 123 9.4.4</span>}</span></dd>
        </>}
      </dl>
      {bars && (
        <p className="muted small" data-testid="pile-bar-anchorage" title="The least anchorage of the pile's longitudinal bars into the footing, for information; the rebar module lays a pile cage by it (Structure types → Piles → Bars)">
          <span>Bars into the footing:</span> <span>at least</span> <span data-no-i18n>{bars.amount}</span>{' '}
          {bars.calculated ? <><span>by calculation</span> <span data-no-i18n>({bars.clause})</span></> : <span data-no-i18n>({bars.clause})</span>}
        </p>
      )}
      {editable && level.rule === 'cap' && (
        <button type="button" className="btn" data-testid="pile-detach" title="The pile no longer follows the footing: its top stands from its level by its Top offset"
          onClick={() => void execute('structure.updatePile', { id: node.id, capId: null })}>Free from the footing</button>
      )}
    </div>
  );
}

/**
 * A beam's slope (decision 3783): worked out from its two top offsets and its run in plan, typed in % or ° to set its end's top
 * (each selected beam from its own run, one step); blank or 0 makes it level again. A curved beam stays level.
 */
function BeamSlopeField({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  if (typeof node.props.arc === 'number' && Math.abs(node.props.arc) > 1e-9) return null;
  const beams = () => sameKind(node).filter((id) => nodes.get(id)?.type === 'IfcBeam');
  const slope = slopeOfBeam(node.props);
  const varies = beams().some((id) => Math.abs(slopeOfBeam(nodes.get(id)?.props ?? {}) - slope) > 1e-9);
  return (
    <dl className="fields" data-testid="beam-slope-field">
      <dt title="The beam's slope from its start to its end, worked out from its two top offsets: type it in % or ° to set the end's top">Slope</dt>
      <dd><Cell value={varies ? '' : slope ? formatSlope(slope) : ''} placeholder={varies ? 'varies' : 'level beam'} readOnly={node.editable === false} testId="beam-slope-prop"
        onCommit={(t) => {
          const v = t.trim() ? parseSlope(t) : 0;
          if (v == null) return false;
          void execute('structure.setBeamSlope', { ids: beams(), slope: v });
        }} /></dd>
    </dl>
  );
}
