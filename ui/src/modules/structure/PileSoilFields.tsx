/**
 * A pile's soil (decision 1034), on its type in Structure types and on the pile itself in Properties: none (the body alone, E·A/L,
 * the soil taken as rigid), the geotechnical study's axial stiffness k (kN/m, in series with E·A/L), or a static load test's load Q
 * (kN) and its head's settlement s (mm), whose Q/s the analysis takes as it is.
 */

import { useEffect, useState } from 'react';
import type { NodeDto } from '../../engine/protocol';
import { execute, useSession } from '../../engine/session';
import { typeOf } from '../../engine/model';
import { NumberField } from '../../shell/cells';
import { describeSoil, soilDraftOf, soilFromDraft, soilOf, soilProblem, type SoilDraft } from './piles';

/** The soil's fields: which, and its values; `none` names the first choice (none on a type, the type's on a pile). */
export function SoilFields({ value, onChange, none, readOnly, quiet, testId = 'pile-soil' }: {
  value: SoilDraft; onChange: (d: SoilDraft) => void; none: 'none' | 'type'; readOnly?: boolean; testId?: string;
  /** What is missing is said by the caller (the type dialog's own problem line). */
  quiet?: boolean;
}) {
  const put = (patch: Partial<SoilDraft>) => onChange({ ...value, ...patch });
  const problem = quiet ? null : soilProblem(value);
  return (
    <div className="pile-soil" data-testid={testId}>
      <label className="field-line" title="What the geotechnical study says of the pile's give: the analysis takes the pile's axial spring from it">
        <span className="eyebrow">Soil</span>
        <select data-field={`${testId}-kind`} value={value.kind} disabled={readOnly} onChange={(e) => put({ kind: e.target.value as SoilDraft['kind'] })}>
          <option value="none">{none === 'type' ? 'As its type' : 'None: the pile body alone (E·A/L)'}</option>
          <option value="soil">Soil stiffness k (geotechnical study)</option>
          <option value="test">Static load test (Q, s)</option>
        </select></label>
      {value.kind === 'soil' && (
        <label className="field-line" title="The soil's axial stiffness under the pile (shaft friction and base together), from the geotechnical study; taken in series with the body's E·A/L">
          <span className="eyebrow">Soil stiffness k</span>
          <NumberField value={value.k} min={0} suffix="kN/m" readOnly={readOnly} testId={`${testId}-k`} onCommit={(n) => put({ k: n })} /></label>
      )}
      {value.kind === 'test' && <>
        <label className="field-line" title="The load the static test put on the pile's head">
          <span className="eyebrow">Test load Q</span>
          <NumberField value={value.load} min={0} suffix="kN" readOnly={readOnly} testId={`${testId}-load`} onCommit={(n) => put({ load: n })} /></label>
        <label className="field-line" title="How far the pile's head settled under that load">
          <span className="eyebrow">Settlement s</span>
          <NumberField value={value.settlement == null ? null : Math.round(value.settlement * 1e6) / 1e3} min={0} suffix="mm" readOnly={readOnly} testId={`${testId}-settlement`}
            onCommit={(n) => put({ settlement: n == null ? null : n / 1000 })} /></label>
      </>}
      {problem && <p className="error-text small" data-testid={`${testId}-problem`}>{problem}</p>}
      <p className="muted small">The study&apos;s soil stiffness is taken in series with the pile body (1/k = 1/(E·A/L) + 1/k soil); a load test&apos;s Q/s is the head&apos;s stiffness as it is. None: E·A/L alone, the soil taken as rigid (the stiffest bound). SR EN 1997-1 7.6.4, NP 123 ch. 7.</p>
    </div>
  );
}

/** A pile's own soil in Properties: as its type (the type's said), or its own study value or load test; saved once complete. */
export function PileSoilOverride({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const type = typeOf({ nodes, relations }, node.id);
  const stored = JSON.stringify(node.props.soil ?? null);
  const [draft, setDraft] = useState<SoilDraft>(() => soilDraftOf(node.props.soil));
  useEffect(() => { setDraft(soilDraftOf(node.props.soil)); }, [node.id, stored]); // eslint-disable-line react-hooks/exhaustive-deps
  const change = (d: SoilDraft) => {
    setDraft(d);
    const soil = soilFromDraft(d);
    if (soil === undefined) return;
    // As its type: the pile's own taken away (only when it had one).
    if (soil === null && !soilOf(node.props.soil)) return;
    void execute('structure.updatePile', { id: node.id, soil });
  };
  const typeSoil = soilOf(type?.props.soil);
  return (
    <div data-testid="pile-soil-own">
      <SoilFields value={draft} onChange={change} none="type" readOnly={node.editable === false} testId="pile-soil-own" />
      {draft.kind === 'none' && (
        <p className="muted small" data-testid="pile-soil-type"><span>Its type&apos;s:</span> <span data-no-i18n>{describeSoil(typeSoil)}</span>{!typeSoil && <> <span>(no soil stiffness given)</span></>}</p>
      )}
    </div>
  );
}
