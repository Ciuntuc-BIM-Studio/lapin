/**
 * A pile's cage (decision 1035): its type's bars in Structure types → Piles (on or off, how many, their diameter, cover and steel, the
 * anchorage into the footing, blank for the code's, the spiral or hoops), and the cage a pile has in Properties (rebar.pileBars).
 */

import { useEffect, useState } from 'react';
import { Settings2 } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import { execute, query, useSession } from '../../engine/session';
import { typeOf } from '../../engine/model';
import { formatLength, useStandards } from '../../engine/unitsStore';
import { LengthField, NumberField } from '../../shell/cells';
import { openTypeDialog } from '../../shell/typeToEdit';
import { useRebarCatalog } from './RebarSection';
import { diameterChoices, useRebarRules } from './rebarRules';
import { PartitionInput } from './partitions';
import { PILE_LIMITS, PILE_STEELS, cageRule, codeAnchorage, phi, pileBarsOf, type PileBars, type PileCage, type PileSpiral } from './pileBars';

/** The anchorage left to the code, said for the type's head connection. */
function CodeAnchorageNote({ connection, bars }: { connection: string | undefined; bars: PileBars }) {
  const u = useStandards((s) => s.units);
  const a = codeAnchorage(connection, bars);
  return (
    <p className="muted small" data-testid="pile-bars-code">
      {a.kind === 'pinned'
        ? <><span>By the code, a pinned head: at least</span> <span data-no-i18n>{formatLength(a.least, u)} ({a.clause})</span></>
        : <><span>By the code, a fixed head: by calculation, lbd with the footing&apos;s concrete (C25/30 if unknown), but at least</span> <span data-no-i18n>{a.times} Ø = {formatLength(a.least, u)} ({a.clause}, SR EN 1992-1-1 8.4.4)</span></>}
    </p>
  );
}

/** A pile type's cage in Structure types → Piles; nothing for another kind. */
export function PileBarsFields({ type, kind }: { type: NodeDto; kind: string }) {
  const catalog = useRebarCatalog();
  const rules = useRebarRules();
  if (kind !== 'pile' || !catalog) return null;
  const b = pileBarsOf(type.props.bars);
  const set = (patch: Partial<Omit<PileBars, 'spiral'>> & { spiral?: Partial<PileSpiral> }) => void execute('rebar.setPileBars', { id: type.id, ...patch });
  const round = (type.props.section as { kind?: string } | undefined)?.kind !== 'rectangle';
  const [dMin, dMax] = PILE_LIMITS.diameter;
  const [sMin, sMax] = PILE_LIMITS.spiralDiameter;
  return (
    <div className="layers" data-field="pile-bars" data-i18n-ctx="rebar">
      <p className="eyebrow">Bars</p>
      <label className="field-line check"><input type="checkbox" data-field="pile-bars-enabled" checked={b.enabled} onChange={(e) => set({ enabled: e.target.checked })} /><span>A cage on this type</span></label>
      {b.enabled && <>
        <div className="row small">
          <span className="eyebrow">Longitudinal bars</span>
          <NumberField style={{ width: 44 }} value={b.count} min={PILE_LIMITS.count[0]} max={PILE_LIMITS.count[1]} integer testId="pile-bars-count" onCommit={(n) => { if (n != null) set({ count: n }); }} />
          <span>×</span>
          <select value={b.diameter} data-field="pile-bars-diameter" onChange={(e) => set({ diameter: Number(e.target.value) })}>
            {diameterChoices(rules, catalog.diameters, b.diameter).filter((x) => (x >= dMin && x <= dMax) || x === b.diameter).map((x) => <option key={x} value={x}>{phi(x)}</option>)}
          </select>
          {b.mark ? <span className="muted small">mark {b.mark}</span> : null}
        </div>
        <label className="field-line"><span className="eyebrow">Cover</span><LengthField metres={b.cover} min={PILE_LIMITS.cover[0]} max={PILE_LIMITS.cover[1]} testId="pile-bars-cover" onCommit={(m) => { if (m != null) set({ cover: m }); }} /></label>
        <label className="field-line"><span className="eyebrow">Steel</span>
          <select value={b.steel} data-field="pile-bars-steel" onChange={(e) => set({ steel: e.target.value })}>
            {[...PILE_STEELS, ...((PILE_STEELS as readonly string[]).includes(b.steel) ? [] : [b.steel])].map((s) => <option key={s} value={s}>{s}</option>)}
          </select></label>
        <label className="field-line" title="How far the bars go on past the footing's underside; blank: by the code for the head's connection">
          <span className="eyebrow">Into the footing</span>
          <LengthField metres={b.anchorage} blank min={PILE_LIMITS.anchorage[0]} max={PILE_LIMITS.anchorage[1]} testId="pile-bars-anchorage" placeholder="by the code" onCommit={(m) => set({ anchorage: m ?? null })} /></label>
        {b.anchorage == null && <CodeAnchorageNote connection={typeof type.props.connection === 'string' ? type.props.connection : undefined} bars={b} />}
        <label className="field-line check"><input type="checkbox" data-field="pile-bars-spiral" checked={b.spiral.enabled} onChange={(e) => set({ spiral: { enabled: e.target.checked } })} />
          <span>{round ? 'A spiral round the bars' : 'Hoops round the bars'}</span></label>
        {b.spiral.enabled && (
          <div className="row small">
            <span className="eyebrow">{round ? 'Spiral' : 'Hoops'}</span>
            <select value={b.spiral.diameter} data-field="pile-bars-spiral-diameter" onChange={(e) => set({ spiral: { diameter: Number(e.target.value) } })}>
              {diameterChoices(rules, catalog.diameters, b.spiral.diameter).filter((x) => (x >= sMin && x <= sMax) || x === b.spiral.diameter).map((x) => <option key={x} value={x}>{phi(x)}</option>)}
            </select>
            <span className="muted small">{round ? 'pitch' : 'every'}</span>
            <LengthField style={{ width: 64 }} metres={b.spiral.pitch} min={PILE_LIMITS.pitch[0]} max={PILE_LIMITS.pitch[1]} testId="pile-bars-pitch" onCommit={(m) => { if (m != null) set({ spiral: { pitch: m } }); }} />
            {b.spiral.mark ? <span className="muted small">mark {b.spiral.mark}</span> : null}
          </div>
        )}
        <label className="field-line"><span className="eyebrow">Partition</span><PartitionInput value={String(type.props.columnBarsPartition ?? '')} testId="pile-bars-partition" onCommit={(partition) => void execute('rebar.setPileBars', { id: type.id, partition })} /></label>
        <p className="muted small">From the cover over the toe (above a bell) up to the footing&apos;s underside and on by the anchorage; drawn in plans and sections, in 3D and counted in the bar schedule.</p>
      </>}
    </div>
  );
}

/** A pile's cage in Properties: its bars and their length, the anchorage into the footing and its rule, the spiral's length or the hoops. */
export function PileCageSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const u = useStandards((s) => s.units);
  const [cage, setCage] = useState<PileCage | null | undefined>(undefined);
  useEffect(() => { let live = true; void query<PileCage | null>('rebar.pileBars', { id: node.id }).then((r) => { if (live) setCage(r ?? null); }); return () => { live = false; }; }, [node.id, nodes]);
  if (cage === undefined) return null;
  const type = typeOf({ nodes, relations }, node.id);
  if (!cage) return (
    <div className="layers" data-testid="pile-cage" data-i18n-ctx="rebar">
      <p className="muted small" data-testid="pile-cage-none">No cage: its type has no bars.</p>
      {type && <button type="button" className="btn small" onClick={() => openTypeDialog('structureTypes', type.id)}><Settings2 size={12} />Bars on the type…</button>}
    </div>
  );
  const rule = cageRule(cage.rule);
  const len = (m: number) => formatLength(m, u);
  return (
    <div className="layers" data-testid="pile-cage" data-i18n-ctx="rebar">
      <p className="small" data-testid="pile-cage-bars"><span className="eyebrow">Bars</span> <span data-no-i18n>{cage.bars} × {phi(cage.diameter)}, {len(cage.barLength)}</span> <span>each</span></p>
      <p className="small" data-testid="pile-cage-anchorage"><span className="eyebrow">Into the footing</span> <span data-no-i18n>{len(cage.anchorage)}</span>{' '}
        <span className="muted">
          {rule.kind === 'own' ? <span>the type&apos;s own</span>
            : rule.kind === 'pinned' ? <><span>a pinned head: at least 25 cm</span> <span data-no-i18n>({rule.clause})</span></>
              : rule.kind === 'fixed' ? <><span>a fixed head: by calculation</span> <span data-no-i18n>(lbd = {rule.lbd} mm, SR EN 1992-1-1 8.4.4, fck {rule.fck} MPa)</span>, <span>at least</span> <span data-no-i18n>{rule.times} Ø = {rule.least} mm ({rule.clause})</span></>
                : <span data-no-i18n>{rule.text}</span>}
        </span></p>
      {cage.spiral && (
        <p className="small" data-testid="pile-cage-spiral">
          {cage.spiral.hoops > 0
            ? <><span className="eyebrow">Hoops</span> <span data-no-i18n>{cage.spiral.hoops} × {phi(cage.spiral.diameter)}, {len(cage.spiral.length)}</span> <span>each, at</span> <span data-no-i18n>{len(cage.spiral.pitch)}</span></>
            : <><span className="eyebrow">Spiral</span> <span data-no-i18n>{phi(cage.spiral.diameter)}, {len(cage.spiral.length)}</span> <span>long, pitch</span> <span data-no-i18n>{len(cage.spiral.pitch)}</span></>}
        </p>
      )}
    </div>
  );
}
