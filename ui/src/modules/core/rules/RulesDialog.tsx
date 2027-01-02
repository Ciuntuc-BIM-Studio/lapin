/**
 * Manage → Rules… (docs/plan-user-extensibility.md §5.4): the rule packs the configurators read — stair limits, reinforcement steels,
 * diameters, mandrels and hook tails, the roofs' least pitches. Lapin's own (marked indicative, read only: Duplicate makes a copy to
 * change), the project's own, the one in use; each section an editable table; .lapinrules files in and out; the project checked
 * against its rules; the rules copied into the stair types. Nothing is refused because of a rule: the tools propose and warn.
 * Every value is indicative and the user's to check against the norm in force.
 */

import { backdropClose } from '../../../shell/Dialog';
import { useCallback, useEffect, useState, type CSSProperties } from 'react';
import { ArrowDown, ArrowUp, Check, Copy, FileDown, FileUp, Layers, ListChecks, Plus, Stamp, Trash2, X } from 'lucide-react';
import { notify, useUi } from '../../../app/store';
import { pickFile, safeFileName, saveFile } from '../../../engine/files';
import { execute, query, useSession } from '../../../engine/session';
import type { NotationDomain } from '../../../shell/notation';
import { LengthField, NumberField } from '../../../shell/cells';
import { ask, runOk as run } from '../LibraryChoices';
import { FirmFolderFiles } from '../FirmFolderFiles';
import { PendingDialog } from '../PendingDialog';
import { importLibraryText } from '../../../platform/ImportPreview';
import {
  BUILTIN_LOAD_SETS, LOAD_SET_FIELDS, addLoadSet, addSnowZone, languageFrom, loadSetProblem, removeLoadSet, removeSafetyClass, removeSnowZone, setLoadSet, setPsi,
  setSafetyClass, setSnowZone, sourcesFrom, type LoadSet, type LoadsSection,
  formatCombinations, moveInStack, notationRows, setPackNotation, unreadTokens, type PackNotationChange, onTopOfStack, originRows, parseCombinations, type EffectiveRules, type RulesList as RulesListT,
} from './rulesModel';
import { AccessibilityEditor, ClimateEditor } from './ClimateAccessEditors';
import { EgressEditor } from './EgressEditor';
import type { EgressSection } from './egressModel';
import type { AccessibilitySection, ClimateSection } from './rulesModel';
import {
  BEST_PRACTICE_METRICS, BUILTIN_SETS, STAIR_FIELDS, addBestPractice, addGrade, addNdpProfile, ndpProblem, ndpProfiles, removeGrade, removeNdpProfile, renameGrade,
  setNdpProfile, addStairSet, addStep, bestPracticeItems, bestPracticeProblem,
  diametersText, findingsByModule, setSteelInfo, type SteelInfo, packReadFor, parseDiameters, removeBestPractice, removeStairSet, removeStep, removeSteel, addSteel, setBestPractice,
  setPitch, setStairValue, setStep, stairProblem, stepsProblem, type Finding, type RulePack, type RulesList, type Section, type Step,
  STEEL_NDP_SPEC, TIMBER_CLASS_SPEC, TIMBER_NDP_SPEC, addPackItem, packItemProblem, packItems, removePackItem, setPackItem, type PackListSpec,
} from './rulesModel';

const SECTION_LABELS: Record<string, string> = { stairs: 'Stairs', rebar: 'Reinforcement', roofs: 'Roofs', bolts: 'Bolts', loads: 'Loads', climate: 'Climate', accessibility: 'Accessibility', egress: 'Escape routes', bestPractices: 'Best practices', concreteNdps: 'Concrete NDPs', steelNdps: 'Steel NDPs', timberNdps: 'Timber NDPs', timberClasses: 'Timber classes', notation: 'Notation' };
const EDITED = ['stairs', 'rebar', 'roofs', 'bolts', 'loads', 'climate', 'accessibility', 'egress', 'bestPractices', 'concreteNdps', 'steelNdps', 'timberNdps', 'timberClasses', 'notation'];
// A pack with no such section reads as one with none; one object for every render, so a parent's re-render does not look like a
// refreshed pack and lift an editor's lock.
const NO_PRACTICES: Section = { items: [] };
const NO_NDPS: Section = { profiles: [] };
const NO_CLASSES: Section = { classes: [] };
/** What each list section of the steel and timber checks says above its table (decisions 1410, 1411). */
const PACK_LISTS: { spec: PackListSpec; empty: Section; intro: string; none: string; add: string }[] = [
  {
    spec: STEEL_NDP_SPEC, empty: NO_NDPS, add: 'Add a profile',
    intro: "A nation's annex, a client or an office can give the steel checks their own EN 1993-1-1 NDP values here, as data: a project names one in Analysis results → Checks → Design values of the project → Steel NDPs. A value left out is the recommended one's; every value is the pack writer's, indicative.",
    none: 'No profile of the project\'s: the checks take the recommended values.',
  },
  {
    spec: TIMBER_NDP_SPEC, empty: NO_NDPS, add: 'Add a profile',
    intro: "A nation's annex, a client or an office can give the timber checks their own EN 1995-1-1 NDP values here, as data: a project names one in Analysis results → Checks → Design values of the project → Timber NDPs. A value left out is the recommended one's; every value is the pack writer's, indicative.",
    none: 'No profile of the project\'s: the checks take the recommended values.',
  },
  {
    spec: TIMBER_CLASS_SPEC, empty: NO_CLASSES, add: 'Add a class',
    intro: "The timber checks' strength classes of the project: a class Lapin ships (EN 338's C, EN 14080's GL) with values of your own, or one it does not (a supplier's, from its declaration of performance), which a timber material names in its name. A class of Lapin's name takes Lapin's values for those left empty; every value is yours to check, indicative.",
    none: "No class of the project's: the checks take EN 338's and EN 14080's class values (indicative).",
  },
];

export function RulesDialog() {
  const version = useSession((s) => s.version);
  const [list, setList] = useState<RulesList | null>(null);
  const [selected, setSelected] = useState<string | null>(null);
  // The pack and the identity it was read for: a pack arrives a round trip after the pick, and an editor drawn from the previous
  // pack's values would write them into the one just selected (docs/plan-fem.md §12.13).
  const [loaded, setLoaded] = useState<{ id: string; pack: RulePack } | null>(null);
  const [readError, setReadError] = useState<string | null>(null);
  // A count, so an editor waiting for its refreshed pack can lift its lock when the read that would have brought it failed.
  const [readFailures, setReadFailures] = useState(0);
  const [section, setSection] = useState<string>('stairs');
  const [findings, setFindings] = useState<{ pack: string; findings: Finding[] } | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  // Where each value comes from (docs/plan-national-packs.md P3): read on demand, again after every change.
  const [showOrigins, setShowOrigins] = useState(false);
  const [effective, setEffective] = useState<EffectiveRules | null>(null);
  const close = () => useUi.setState({ dialog: null });
  useEffect(() => {
    if (!showOrigins) return;
    let live = true;
    void ask<EffectiveRules>('rules.effective', {}).then((r) => { if (live && r) setEffective(r); });
    return () => { live = false; };
  }, [showOrigins, version]);

  useEffect(() => {
    let live = true;
    void ask<RulesList>('rules.list', {}).then((r) => { if (live && r) { setList(r); setSelected((s) => (s && r.items.some((i) => i.id === s) ? s : r.active)); } });
    return () => { live = false; };
  }, [version]);
  useEffect(() => {
    if (!selected) return;
    let live = true;
    setReadError(null);
    void ask<RulePack>('rules.get', { id: selected }).then((r) => {
      if (!live) return;
      if (r) setLoaded({ id: selected, pack: r });
      else { setReadError(useSession.getState().error ?? 'The engine did not answer.'); setReadFailures((n) => n + 1); }
    });
    return () => { live = false; };
  }, [selected, version]);

  const item = list?.items.find((i) => i.id === selected) ?? null;
  const sections = list?.sections ?? [];
  useEffect(() => { if (sections.length && !sections.some((s) => s.key === section)) setSection(sections[0].key); }, [sections.map((s) => s.key).join(',')]);

  // Whether the engine took the edit, so an editor can lift its lock on a refusal rather than wait for a refresh that is not
  // coming.
  const update = useCallback(async (key: string, values: Section | null): Promise<boolean> => {
    if (!item || item.builtin) return false;
    setProblem(null);
    const r = await execute2('rules.update', { id: item.id, section: key, values });
    if (r === false) setProblem(useSession.getState().error);
    return r;
  }, [item?.id, item?.builtin]);

  const pack = packReadFor(loaded, selected);
  if (!list || !item) return <PendingDialog title="Rules" />;
  const readOnly = item.builtin;

  const duplicate = async () => {
    const r = await run<{ id: string }>('rules.create', { from: item.id, name: item.builtin ? `${item.name} copy` : `${item.name} copy` });
    if (r) setSelected(r.id);
  };
  const exportPack = async () => {
    const r = await ask<{ text: string; file: string }>('rules.export', { id: item.id });
    if (!r) return;
    const saved = await saveFile(new TextEncoder().encode(r.text), safeFileName(r.file, 'rules.lapinrules'), 'application/json');
    if (saved) notify(`Exported ${saved}.`);
  };
  const importPack = async (given?: { bytes: Uint8Array }) => {
    const f = given ?? await pickFile('Rule pack (.lapinrules)', 'lapinrules');
    if (!f) return;
    // Through the one import preview (audit D13): a pack of its name there kept both, replaced or skipped.
    const r = await importLibraryText(new TextDecoder().decode(f.bytes), 'name' in f && typeof f.name === 'string' ? f.name : 'rules.lapinrules') as { id?: string } | null;
    if (r?.id) setSelected(r.id);
  };
  const check = async () => { const r = await ask<{ pack: string; findings: Finding[] }>('rules.check', {}); if (r) setFindings(r); };
  const applyStairs = async () => {
    const r = await run<{ changed: number }>('architecture.applyStairRules', {});
    if (r) notify(r.changed === 0 ? 'Every stair type already follows the active rules.' : `${r.changed} stair types now follow the active rules.`);
  };
  const remove = async () => { if (item.builtin) return; if (await run('rules.delete', { id: item.id }) !== null) setSelected(null); };

  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide templates rules-dialog" role="dialog" aria-label="Rules" data-dialog="rules" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Rules</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body tpl-body">
          <aside className="tpl-list">
            <div className="row">
              <button type="button" className="btn" data-field="rules-import" onClick={() => void importPack()} title="A .lapinrules file: it comes in as a pack of the project's"><FileUp size={13} />Import…</button>
            </div>
            <ul className="doc-templates">
              {list.items.map((i) => (
                <li key={i.id} className={i.id === selected ? 'active' : undefined}>
                  <button type="button" data-rules-pack={i.id} onClick={() => { setSelected(i.id); setFindings(null); setProblem(null); }}>
                    <span className="sy-item-text"><strong data-no-i18n>{i.name}</strong>
                      <span className="muted small">{i.builtin ? 'Lapin, indicative' : 'This project'}{i.active ? ' · in use' : ''}</span></span>
                  </button>
                </li>
              ))}
            </ul>
            <FirmFolderFiles ext="lapinrules" onPick={(f) => importPack(f)}
              save={{ get: async () => { const r = await ask<{ text: string; file: string }>('rules.export', { id: item.id }); return r ? { text: r.text, name: r.file.replace(/\.[^.]+$/, '') } : null; } }} />
          </aside>
          {/* A refused read leaves no pack to edit: the list stays, so another pack can be picked, and the reason stays until one is. */}
          {!pack
            ? <main className="tpl-detail"><p className={readError ? 'error-text' : 'muted'} role={readError ? 'alert' : 'status'} data-testid="rules-read-error">{readError ?? 'Reading…'}</p></main>
            : <main className="tpl-detail">
            <p className="muted small rules-note" data-testid="rules-note">Every value here is indicative and yours to check against the norm in force: Lapin's tools propose and warn from these rules, they never refuse.</p>
            {readOnly
              ? <h3 className="tpl-title" data-no-i18n>{item.name}</h3>
              : <label className="field-line"><span className="eyebrow">Name</span>
                <input key={item.id + item.name} data-field="rules-name" defaultValue={item.name} onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== item.name) void execute2('rules.update', { id: item.id, name: v }); }} /></label>}
            {!readOnly && <label className="field-line"><span className="eyebrow">Description</span>
              <input key={item.id + (item.description ?? '')} data-field="rules-description" defaultValue={item.description ?? ''} onBlur={(e) => { const v = e.target.value.trim(); if (v !== (item.description ?? '')) void execute2('rules.update', { id: item.id, description: v }); }} /></label>}
            {!readOnly && <PackMetaFields item={item} setProblem={setProblem} />}
            <div className="row wrap">
              {!item.active && <button type="button" className="btn primary" data-field="rules-use" title="The project's configurators read this pack" onClick={() => void run('rules.setActive', { id: item.id })}><Check size={13} />Use in this project</button>}
              {item.active && <span className="chip">In use</span>}
              <button type="button" className="btn" data-field="rules-duplicate" title={readOnly ? "A copy in the project, to change" : 'A copy of this pack'} onClick={() => void duplicate()}><Copy size={13} />Duplicate</button>
              <button type="button" className="btn" data-field="rules-export" onClick={() => void exportPack()}><FileDown size={13} />Export…</button>
              {!readOnly && <button type="button" className="btn danger" data-field="rules-delete" onClick={() => void remove()}><Trash2 size={13} />Delete</button>}
              <span className="grow" />
              <button type="button" className="btn" data-field="rules-check" title="Lists what the project has that differs from the rules in use" onClick={() => void check()}><ListChecks size={13} />Check the project</button>
              <button type="button" className="btn" data-field="rules-apply-stairs" title="Copies the rules in use into the stair types (each keeps its set); one undo step" onClick={() => void applyStairs()}><Stamp size={13} />Apply to stair types</button>
            </div>
            {readOnly && <p className="muted small">Lapin's rules stay as they are: Duplicate them to change the values.</p>}
            <StackPanel list={list} item={item} />
            {findings && <FindingsList f={findings} />}
            <div className="tabs-inline">
              {sections.map((s) => <button key={s.key} type="button" className={`tab-chip${section === s.key ? ' on' : ''}`} data-rules-section={s.key} onClick={() => setSection(s.key)}>{SECTION_LABELS[s.key] ?? s.label}</button>)}
            </div>
            <div className="row wrap">
              <button type="button" className={`btn small${showOrigins ? ' on' : ''}`} data-field="rules-origins" title="The pack each value of this section comes from, as the project reads it" onClick={() => setShowOrigins((x) => !x)}><Layers size={12} />Where each value comes from</button>
              {!readOnly && pack.own?.includes(section) && <button type="button" className="btn small" data-field="rules-leave-section" title="This pack stops holding the section: its values come from the packs under it, then Lapin's" onClick={() => void update(section, null)}><X size={12} />Leave to the packs below</button>}
              {!readOnly && pack.own && !pack.own.includes(section) && <span className="muted small">This pack does not hold this section: the values shown are Lapin's.</span>}
            </div>
            {showOrigins && effective && <OriginsTable eff={effective} section={section} />}
            {problem && <p className="error-text" role="alert">{problem}</p>}
            {section === 'stairs' && pack.sections.stairs && <StairsEditor values={pack.sections.stairs} readOnly={readOnly} onChange={(v) => void update('stairs', v)} setProblem={setProblem} />}
            {section === 'rebar' && pack.sections.rebar && <RebarEditor values={pack.sections.rebar} readOnly={readOnly} onChange={(v) => void update('rebar', v)} setProblem={setProblem} />}
            {section === 'roofs' && pack.sections.roofs && <RoofsEditor values={pack.sections.roofs} readOnly={readOnly} onChange={(v) => void update('roofs', v)} />}
            {section === 'bolts' && pack.sections.bolts && <BoltsEditor values={pack.sections.bolts} readOnly={readOnly} onChange={(v) => void update('bolts', v)} setProblem={setProblem} />}
            {section === 'loads' && pack.sections.loads && <LoadsEditor values={pack.sections.loads as unknown as LoadsSection} readOnly={readOnly} onChange={(v) => void update('loads', v as unknown as Section)} setProblem={setProblem} />}
            {section === 'climate' && pack.sections.climate && <ClimateEditor values={pack.sections.climate as unknown as ClimateSection} readOnly={readOnly} onChange={(v) => void update('climate', v as unknown as Section)} setProblem={setProblem} />}
            {section === 'accessibility' && pack.sections.accessibility && <AccessibilityEditor values={pack.sections.accessibility as unknown as AccessibilitySection} readOnly={readOnly} onChange={(v) => void update('accessibility', v as unknown as Section)} setProblem={setProblem} />}
            {section === 'egress' && pack.sections.egress && <EgressEditor values={pack.sections.egress as unknown as EgressSection} readOnly={readOnly} onChange={(v) => void update('egress', v as unknown as Section)} setProblem={setProblem} />}
            {section === 'bestPractices' && <BestPracticesEditor values={pack.sections.bestPractices ?? NO_PRACTICES} readOnly={readOnly} onChange={(v) => update('bestPractices', v)} setProblem={setProblem} readFailures={readFailures} />}
            {section === 'concreteNdps' && <NdpsEditor values={pack.sections.concreteNdps ?? NO_NDPS} readOnly={readOnly} onChange={(v) => update('concreteNdps', v)} setProblem={setProblem} readFailures={readFailures} />}
            {section === 'notation' && <NotationPackEditor values={pack.sections.notation} readOnly={readOnly} packId={item.id} onChange={(v) => void update('notation', v)} />}
            {PACK_LISTS.filter((l) => l.spec.section === section).map((l) => (
              <PackListEditor key={l.spec.section} spec={l.spec} intro={l.intro} none={l.none} add={l.add} values={pack.sections[l.spec.section] ?? l.empty} readOnly={readOnly}
                onChange={(v) => update(l.spec.section, v)} setProblem={setProblem} readFailures={readFailures} />
            ))}
            {!EDITED.includes(section) && <p className="muted small">This section has no table here: it comes and goes with the pack's file.</p>}
          </main>}
        </div>
      </div>
    </div>
  );
}

/** A command whose refusal the caller reads: false when the engine refused. */
async function execute2(command: string, args: Record<string, unknown>): Promise<boolean> {
  const r = await execute(command, args);
  return !(r == null && useSession.getState().error);
}

function FindingsList({ f }: { f: { pack: string; findings: Finding[] } }) {
  const nodes = useSession((s) => s.nodes);
  return (
    <div className="rules-findings" data-testid="rules-findings">
      <h4 className="eyebrow">The project against <span data-no-i18n>{f.pack}</span></h4>
      {f.findings.length === 0 ? <p className="small">Nothing differs from the rules in use.</p> : findingsByModule(f.findings).map(([module, list]) => (
        <div key={module}>
          <h5 className="muted small" data-no-i18n>{module}</h5>
          <ul className="rules-finding-list">
            {list.map((x, i) => (
              <li key={i} className={`finding ${x.severity}`}>
                {x.element && nodes.has(x.element)
                  ? <button type="button" className="link-button" data-finding={x.element} title="Select it" onClick={() => useUi.setState({ selected: [x.element!] })} data-no-i18n>{x.message}</button>
                  : <span data-no-i18n>{x.message}</span>}
              </li>
            ))}
          </ul>
        </div>
      ))}
    </div>
  );
}

/**
 * A field that keeps what is typed and sends it on blur or Enter (docs/plan-fem.md §12.13). A rules edit reaches the pack a round
 * trip later, so sending each keystroke would show "0" for the "0.95" on its way in and be refused, and an edit sent from the
 * props as they then stood would carry the other fields' older values.
 */
function Draft({ value, onCommit, disabled, numeric, className, style, placeholder, testid }: {
  value: string; onCommit: (text: string) => void; disabled?: boolean; numeric?: boolean;
  className?: string; style?: CSSProperties; placeholder?: string; testid: string;
}) {
  const [text, setText] = useState<string | null>(null);
  const shown = text ?? value;
  const commit = () => { const t = text; setText(null); if (t !== null && t !== value) onCommit(t); };
  return (
    <input
      {...(numeric ? { type: 'number', step: 0.01 } : {})}
      className={className} style={style} placeholder={placeholder} disabled={disabled}
      data-testid={testid} value={shown}
      onFocus={() => setText(value)}
      onChange={(e) => setText(e.target.value)}
      onBlur={commit}
      onKeyDown={(e) => {
        // An IME's own Enter confirms the composition; committing there would send a half-typed name or label.
        if (e.nativeEvent.isComposing || e.keyCode === 229) return;
        if (e.key === 'Enter') e.currentTarget.blur(); else if (e.key === 'Escape') setText(null);
      }}
    />
  );
}

// ─── Concrete NDP profiles ──────────────────────────────────────────────────

/**
 * A project's own EN 1992-1-1 NDP profiles (docs/plan-fem.md §12.13), as data the way the loads and the climate are: a name the
 * project's `concreteNdp` takes, a label and the lever arm cap (the rest of the values, such as CRd,c or γc, go in the
 * `.lapinrules` file or through `rules.update`). A profile with no cap uses the block's own arm.
 */
function NdpsEditor({ values, readOnly, onChange, setProblem, readFailures }: { values: Section; readOnly: boolean; onChange: (s: Section) => boolean | Promise<boolean>; setProblem: (p: string | null) => void; readFailures: number }) {
  const profiles = ndpProfiles(values);
  // One edit at a time: a rules update replaces the section whole, so a second edit built from the list as it stood before the first
  // came back would put the first one's field back to what it was. The lock lifts when the refreshed pack is in hand (a new
  // `values`), when the read that would have brought it fails (`readFailures`), or at once when the engine refuses; not when the
  // command returns, which is a round trip before the refresh.
  const [busy, setBusy] = useState(false);
  useEffect(() => { setBusy(false); }, [values, readFailures]);
  const send = (next: Section) => {
    setBusy(true);
    void Promise.resolve(onChange(next)).then((ok) => { if (ok === false) setBusy(false); });
  };
  const put = (at: number, patch: { name?: string; label?: string; values?: { leverArmMax?: number | null } }) => {
    const next = setNdpProfile(values, at, patch);
    setProblem(ndpProblem(next));
    send(next);
  };
  const cap = (p: { values?: { leverArmMax?: number | null } }) => p.values?.leverArmMax;
  const held = readOnly || busy;
  return (
    <div data-testid="rules-ndps">
      <p className="muted small">{"A nation's annex, a client or an office can give the concrete checks their own EN 1992-1-1 NDP values here, as data: a project names one in Analysis results → Checks → Design values of the project → Concrete NDPs. A value left out is the recommended one's; every value is the pack writer's, indicative."}</p>
      {profiles.length === 0 && <p className="muted small">No profile of the project&apos;s: the checks take the recommended values.</p>}
      {profiles.length > 0 && (
        <table className="standards-table">
          <thead><tr><th>Name</th><th>Label</th><th title="An upper bound on the bending lever arm z, as a fraction of d; empty: none, the block's own arm">Lever arm cap z/d</th><th /></tr></thead>
          <tbody>
            {profiles.map((p, i) => (
              <tr key={i} data-ndp={p.name}>
                <td><Draft value={p.name} disabled={held} style={{ width: 110 }} testid={`rule-ndp-name-${i}`} onCommit={(t) => put(i, { name: t })} /></td>
                <td><Draft value={p.label ?? ''} disabled={held} style={{ width: 220 }} placeholder="Office practice" testid={`rule-ndp-label-${i}`} onCommit={(t) => put(i, { label: t })} /></td>
                <td><Draft numeric className="num" disabled={held} style={{ width: 84 }} placeholder="none" testid={`rule-ndp-cap-${i}`}
                  value={cap(p) == null ? '' : String(cap(p))}
                  onCommit={(t) => put(i, { values: { ...p.values, leverArmMax: t.trim() === '' ? null : Number(t) } })} /></td>
                <td>{!readOnly && <button type="button" className="btn" title="Remove it" aria-label="Remove it" disabled={busy} data-field={`rule-ndp-remove-${i}`} onClick={() => { const next = removeNdpProfile(values, i); setProblem(ndpProblem(next)); send(next); }}><Trash2 size={13} /></button>}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {!readOnly && profiles.length < 20 && <button type="button" className="btn" disabled={busy} data-field="rule-ndp-add" onClick={() => { const next = addNdpProfile(values); setProblem(ndpProblem(next)); send(next); }}><Plus size={13} />Add a profile</button>}
      <p className="muted small">{"The other values (CRd,c, vmin, cot θ, ν1, ρw,min, As,min, xu/d, the span table's K, γc, γs, αcc) go in the pack's file or through rules.update."}</p>
    </div>
  );
}

// ─── Steel and timber NDP profiles, timber classes ───────────────────────────

/**
 * A list section of the steel and timber checks (decisions 1410, 1411): each row a name (what the project's design values or a
 * material's name take), a label and its values; an empty value is the default's. One edit at a time, as the concrete NDPs' editor.
 */
function PackListEditor({ spec, intro, none, add, values, readOnly, onChange, setProblem, readFailures }: {
  spec: PackListSpec; intro: string; none: string; add: string; values: Section; readOnly: boolean;
  onChange: (s: Section) => boolean | Promise<boolean>; setProblem: (p: string | null) => void; readFailures: number;
}) {
  const items = packItems(values, spec);
  const [busy, setBusy] = useState(false);
  useEffect(() => { setBusy(false); }, [values, readFailures]);
  const send = (next: Section) => {
    const problem = packItemProblem(next, spec);
    setProblem(problem);
    if (problem) return;
    setBusy(true);
    void Promise.resolve(onChange(next)).then((ok) => { if (ok === false) setBusy(false); });
  };
  const held = readOnly || busy;
  return (
    <div data-testid={`rules-${spec.section}`}>
      <p className="muted small">{intro}</p>
      {items.length === 0 && <p className="muted small">{none}</p>}
      {items.length > 0 && (
        <div style={{ overflowX: 'auto' }}>
        <table className="standards-table">
          <thead><tr><th>Name</th><th>Label</th>{spec.fields.map((f) => <th key={f.key} title={f.title}>{f.label}</th>)}<th /></tr></thead>
          <tbody>
            {items.map((p, i) => (
              <tr key={i} data-pack-item={p.name}>
                <td><Draft value={p.name} disabled={held} style={{ width: 80 }} testid={`rule-${spec.section}-name-${i}`} onCommit={(t) => send(setPackItem(values, spec, i, { name: t }))} /></td>
                <td><Draft value={p.label ?? ''} disabled={held} style={{ width: 120 }} testid={`rule-${spec.section}-label-${i}`} onCommit={(t) => send(setPackItem(values, spec, i, { label: t }))} /></td>
                {spec.fields.map((f) => {
                  const v = p.values?.[f.key];
                  return (
                    <td key={f.key}>
                      {f.flag
                        ? <input type="checkbox" disabled={held} data-testid={`rule-${spec.section}-${f.key}-${i}`} checked={v == null ? f.key === 'ltbModification' : v === true}
                          onChange={(e) => send(setPackItem(values, spec, i, { value: [f.key, e.target.checked] }))} />
                        : <Draft numeric className="num" disabled={held} style={{ width: (f.max ?? 0) >= 1000 ? 78 : 56 }} placeholder={f.def != null ? String(f.def) : ''} testid={`rule-${spec.section}-${f.key}-${i}`}
                          value={typeof v === 'number' ? String(v) : ''} onCommit={(t) => send(setPackItem(values, spec, i, { value: [f.key, t.trim() === '' ? null : Number(t)] }))} />}
                    </td>
                  );
                })}
                <td>{!readOnly && <button type="button" className="btn" title="Remove it" aria-label="Remove it" disabled={busy} data-field={`rule-${spec.section}-remove-${i}`} onClick={() => send(removePackItem(values, spec, i))}><Trash2 size={13} /></button>}</td>
              </tr>
            ))}
          </tbody>
        </table>
        </div>
      )}
      {!readOnly && items.length < spec.max && <button type="button" className="btn" disabled={busy} data-field={`rule-${spec.section}-add`} onClick={() => send(addPackItem(values, spec))}><Plus size={13} />{add}</button>}
    </div>
  );
}

// ─── Best practices ─────────────────────────────────────────────────────────

/**
 * The project's best practices (docs/plan-fem.md §12.12): the measures the checks report, each with the limit the practice keeps
 * and who asks for it. Advisory data: the checks report pass or fail and change nothing. Lapin's pack lists none, so this table
 * starts empty. Asked by is the user's own text and starts empty too: no office, client or practice is named for them (issue #185).
 */
export function BestPracticesEditor({ values, readOnly, onChange, setProblem, readFailures = 0 }: { values: Section; readOnly: boolean; onChange: (s: Section) => boolean | Promise<boolean>; setProblem: (p: string | null) => void; readFailures?: number }) {
  const items = bestPracticeItems(values);
  // As the NDP editor: one edit at a time, since a rules update replaces the section whole, the lock lifting on the refreshed pack,
  // on a read that failed, or on a refusal.
  const [busy, setBusy] = useState(false);
  useEffect(() => { setBusy(false); }, [values, readFailures]);
  const send = (next: Section) => {
    setBusy(true);
    void Promise.resolve(onChange(next)).then((ok) => { if (ok === false) setBusy(false); });
  };
  const put = (key: string, patch: { limit?: number; source?: string }) => {
    const next = setBestPractice(values, key, patch);
    setProblem(bestPracticeProblem(next));
    send(next);
  };
  const add = () => { const next = addBestPractice(values); setProblem(bestPracticeProblem(next)); send(next); };
  const remove = (key: string) => { const next = removeBestPractice(values, key); setProblem(null); send(next); };
  return (
    <div data-testid="rules-best-practices">
      <p className="muted small">A best practice is the project&apos;s own, not a norm&apos;s: the checks report it as pass or fail beside the design checks and it changes neither the design nor the reinforcement. Lapin&apos;s pack lists none.</p>
      {items.length === 0 && <p className="muted small">No best practice: the checks report none.</p>}
      {items.length > 0 && (
        <table className="standards-table">
          <thead><tr><th>Practice</th><th title="The value the design must keep to">Limit</th><th title="The office, client or practice that asks for it">Asked by</th><th /></tr></thead>
          <tbody>
            {items.map((i) => {
              const m = BEST_PRACTICE_METRICS.find((x) => x.key === i.key);
              return (
                <tr key={i.key} data-best-practice={i.key}>
                  <td data-no-i18n>{m?.label ?? i.key}</td>
                  <td><Draft numeric className="num" value={String(i.limit)} disabled={readOnly || busy} style={{ width: 84 }}
                    testid={`rule-best-practice-limit-${i.key}`} onCommit={(t) => put(i.key, { limit: Number(t) })} /></td>
                  <td><Draft value={i.source ?? ''} disabled={readOnly || busy} style={{ width: 180 }}
                    testid={`rule-best-practice-source-${i.key}`} onCommit={(t) => put(i.key, { source: t })} /></td>
                  <td>{!readOnly && <button type="button" className="btn" title="Remove it" aria-label="Remove it" disabled={busy} data-field={`rule-best-practice-remove-${i.key}`} onClick={() => remove(i.key)}><Trash2 size={13} /></button>}</td>
                </tr>
              );
            })}
          </tbody>
        </table>
      )}
      {!readOnly && items.length < BEST_PRACTICE_METRICS.length && <button type="button" className="btn" disabled={busy} data-field="rule-best-practice-add" onClick={add}><Plus size={13} />Add a best practice</button>}
      <p className="muted small">Every value is the pack writer&apos;s, indicative: check it against the practice in force.</p>
    </div>
  );
}

// ─── Stairs ──────────────────────────────────────────────────────────────────

function StairsEditor({ values, readOnly, onChange, setProblem }: { values: Section; readOnly: boolean; onChange: (s: Section) => void; setProblem: (p: string | null) => void }) {
  const sets = Object.keys(values);
  const [name, setName] = useState('');
  const put = (set: string, key: string, v: number) => {
    const next = setStairValue(values, set, key, v);
    const p = stairProblem(next[set] as Record<string, unknown>);
    if (p) { setProblem(`${set}: ${p}.`); return; }
    onChange(next);
  };
  return (
    <div data-testid="rules-stairs">
      <table className="layer-table rules-table">
        <thead><tr><th>Stair set</th>{sets.map((s) => <th key={s}><span data-no-i18n>{s}</span>{!readOnly && !BUILTIN_SETS.includes(s) && <button type="button" className="icon mini" title="Remove this set" aria-label="Remove this set" onClick={() => onChange(removeStairSet(values, s))}><X size={10} /></button>}</th>)}</tr></thead>
        <tbody>
          {STAIR_FIELDS.map((f) => (
            <tr key={f.key}>
              <td>{f.label}</td>
              {sets.map((s) => {
                const v = Number((values[s] as Record<string, unknown>)[f.key]);
                return (
                  <td key={s} data-rule={`${s}.${f.key}`}>
                    {f.kind === 'length' ? <LengthField metres={v} readOnly={readOnly} onCommit={(m) => { if (m != null) put(s, f.key, m); }} />
                      : f.kind === 'slope' ? <NumberField value={Math.round(v * 1000) / 10} suffix="%" readOnly={readOnly} min={0} max={50} onCommit={(n) => { if (n != null) put(s, f.key, n / 100); }} />
                      : <NumberField value={v} integer readOnly={readOnly} min={1} max={60} onCommit={(n) => { if (n != null) put(s, f.key, n); }} />}
                  </td>
                );
              })}
            </tr>
          ))}
        </tbody>
      </table>
      {!readOnly && (
        <div className="row">
          <input placeholder="New set's name" value={name} data-field="rules-new-set" onChange={(e) => setName(e.target.value)} />
          <button type="button" className="btn small" disabled={!name.trim()} data-field="rules-add-set" title="A set of your own, started from the residential one" onClick={() => { const n = addStairSet(values, name, 'residential'); if (n) { onChange(n); setName(''); } else setProblem('That set exists already, or its name is too long.'); }}><Plus size={12} />Set</button>
        </div>
      )}
      <p className="muted small">The set a stair type takes is chosen in its Rules tab; a new type starts from these values. A stair that differs is warned of, never refused.</p>
    </div>
  );
}

// ─── Reinforcement ───────────────────────────────────────────────────────────

function StepsTable({ steps, what, upLabel, unit, by, readOnly, onChange }: { steps: Step[]; what: string; upLabel: string; unit: string; by: number; readOnly: boolean; onChange: (s: Step[]) => void }) {
  return (
    <table className="layer-table rules-table" data-testid={`rules-${what}`}>
      <thead><tr><th>{upLabel}</th><th>Factor of Ø</th><th /></tr></thead>
      <tbody>
        {steps.map((s, i) => (
          <tr key={i}>
            <td>{i < steps.length - 1 ? <NumberField value={s.upTo} suffix={unit} readOnly={readOnly} min={1} onCommit={(n) => { if (n != null) onChange(setStep(steps, i, { upTo: n })); }} /> : <span className="muted small">beyond</span>}</td>
            <td><NumberField value={s.factor} readOnly={readOnly} min={0.5} max={50} onCommit={(n) => { if (n != null) onChange(setStep(steps, i, { factor: n })); }} /></td>
            <td>{!readOnly && steps.length > 1 && <button type="button" className="icon mini" title="Remove this step" aria-label="Remove this step" onClick={() => onChange(removeStep(steps, i))}><X size={11} /></button>}</td>
          </tr>
        ))}
      </tbody>
      {!readOnly && <tfoot><tr><td colSpan={3}><button type="button" className="btn small" onClick={() => onChange(addStep(steps, by))}><Plus size={12} />Step</button></td></tr></tfoot>}
    </table>
  );
}

function RebarEditor({ values, readOnly, onChange, setProblem }: { values: Section; readOnly: boolean; onChange: (s: Section) => void; setProblem: (p: string | null) => void }) {
  const steels = (values.steels as string[]) ?? [];
  const mandrel = (values.mandrel as Step[]) ?? [];
  const hooks = (values.hooks as Step[]) ?? [];
  const [steel, setSteel] = useState('');
  const steps = (key: 'mandrel' | 'hooks', next: Step[]) => {
    const p = stepsProblem(next, key === 'mandrel' ? 'mandrel' : "hooks' tails");
    if (p) { setProblem(`${p}.`); return; }
    onChange({ ...values, [key]: next });
  };
  return (
    <div data-testid="rules-rebar">
      <h4 className="eyebrow">Steels offered</h4>
      <div className="row wrap">
        {steels.map((s) => <span key={s} className="chip"><span data-no-i18n>{s}</span>{!readOnly && steels.length > 1 && <button type="button" className="icon mini" title="Take this steel off the list" aria-label="Take this steel off the list" onClick={() => onChange(removeSteel(values, s))}><X size={10} /></button>}</span>)}
        {!readOnly && <>
          <input placeholder="New steel" value={steel} data-field="rules-new-steel" onChange={(e) => setSteel(e.target.value)} onKeyDown={(e) => { if (e.key === 'Enter' && steel.trim()) { onChange({ ...values, steels: addSteel(steels, steel) }); setSteel(''); } }} />
          <button type="button" className="icon" title="Add the steel" aria-label="Add the steel" disabled={!steel.trim()} onClick={() => { onChange({ ...values, steels: addSteel(steels, steel) }); setSteel(''); }}><Plus size={13} /></button>
        </>}
      </div>
      <table className="layer-table rules-table" data-testid="rules-steel-info">
        <thead><tr><th>Steel</th><th>Symbol</th><th>fyk</th><th>Ductility</th></tr></thead>
        <tbody>
          {steels.map((s) => {
            const info = ((values.steelInfo ?? {}) as Record<string, SteelInfo>)[s] ?? {};
            return (
              <tr key={s} data-steel={s}>
                <td data-no-i18n>{s}</td>
                <td><input key={s + (info.symbol ?? '')} defaultValue={info.symbol ?? ''} readOnly={readOnly} placeholder="—" style={{ width: 70 }} data-field={`rules-steel-symbol-${s}`} title="The symbol this steel's bars are written with (RB, DB, H…); empty: the project's notation's" data-no-i18n
                  onBlur={(e) => { const v = e.target.value.trim(); if (v !== (info.symbol ?? '')) { if (v.length > 8 || v.includes('{')) { setProblem('A steel\'s symbol is 8 characters at most, without tokens.'); return; } onChange(setSteelInfo(values, s, { symbol: v || null })); } }} /></td>
                <td><NumberField value={info.fyk ?? null} suffix="MPa" testId={`rules-steel-fyk-${s}`} readOnly={readOnly} min={100} max={1000} onCommit={(n) => onChange(setSteelInfo(values, s, { fyk: n ?? null }))} /></td>
                <td><input key={s + (info.ductility ?? '')} defaultValue={info.ductility ?? ''} readOnly={readOnly} placeholder="—" style={{ width: 70 }} title="The ductility class (A, B, C…), for the record" data-no-i18n
                  onBlur={(e) => { const v = e.target.value.trim(); if (v !== (info.ductility ?? '')) onChange(setSteelInfo(values, s, { ductility: v || null })); }} /></td>
              </tr>
            );
          })}
        </tbody>
      </table>
      <p className="muted small">A steel with a symbol of its own writes its bars with it (4-RB9 and 4-DB16 in one project); its fyk is what the concrete checks take when Design values say fyk from the bars' steel. Lapin's own steels keep the fyk Lapin always took. Indicative: yours to check.</p>
      <label className="field-line"><span className="eyebrow">Steel of a new bar</span>
        <select value={String(values.defaultSteel ?? '')} disabled={readOnly} data-field="rules-default-steel" onChange={(e) => onChange({ ...values, defaultSteel: e.target.value })}>{steels.map((s) => <option key={s} value={s}>{s}</option>)}</select>
      </label>
      <label className="field-line"><span className="eyebrow">Diameters offered, mm</span>
        <input key={diametersText((values.diameters as number[]) ?? [])} defaultValue={diametersText((values.diameters as number[]) ?? [])} readOnly={readOnly} data-field="rules-diameters"
          onBlur={(e) => { const d = parseDiameters(e.target.value); if (!d) { setProblem('Each diameter offered is 4 to 50 mm, separated by commas.'); return; } if (d.join() !== ((values.diameters as number[]) ?? []).join()) onChange({ ...values, diameters: d }); }} />
      </label>
      <h4 className="eyebrow">Mandrel (bend diameter, a factor of Ø, by the bar's diameter)</h4>
      <StepsTable steps={mandrel} what="mandrel" upLabel="Up to Ø, mm" unit="mm" by={4} readOnly={readOnly} onChange={(s) => steps('mandrel', s)} />
      <h4 className="eyebrow">Hooks (the straight tail, a factor of Ø, by the hook's angle)</h4>
      <StepsTable steps={hooks} what="hooks" upLabel="Up to angle" unit="°" by={45} readOnly={readOnly} onChange={(s) => steps('hooks', s)} />
      <label className="field-line"><span className="eyebrow">Least hook tail</span>
        <NumberField value={Number(values.minHook ?? 0)} suffix="mm" readOnly={readOnly} min={0} max={500} onCommit={(n) => { if (n != null) onChange({ ...values, minHook: n }); }} />
      </label>
      <p className="muted small">New bars take the steel and the hooks' tails from here, and the bend radius when the mandrel differs from Lapin's. Bars of a steel or a diameter not offered are listed by the check, not refused.</p>
    </div>
  );
}

// ─── Roofs ───────────────────────────────────────────────────────────────────

function RoofsEditor({ values, readOnly, onChange }: { values: Section; readOnly: boolean; onChange: (s: Section) => void }) {
  const pitches = (values.minPitch ?? {}) as Record<string, number>;
  return (
    <div data-testid="rules-roofs">
      <table className="layer-table rules-table">
        <thead><tr><th>Covering</th><th>Least pitch</th></tr></thead>
        <tbody>
          {Object.entries(pitches).map(([c, v]) => (
            <tr key={c}><td data-no-i18n>{c}</td><td data-rule={`roofs.${c}`}><NumberField value={v} suffix="°" readOnly={readOnly} min={0} max={89} onCommit={(n) => { if (n != null) onChange(setPitch(values, c, n)); }} /></td></tr>
          ))}
        </tbody>
      </table>
      <p className="muted small">A roof pitched under its covering's least pitch is warned of, as it may not shed water.</p>
    </div>
  );
}

function BoltsEditor({ values, readOnly, onChange, setProblem }: { values: Section; readOnly: boolean; onChange: (s: Section) => void; setProblem: (p: string | null) => void }) {
  const grades = (values.grades as string[]) ?? [];
  const [grade, setGrade] = useState('');
  const add = () => {
    const next = addGrade(grades, grade);
    if (next === grades) { setProblem('A grade is 1 to 20 characters and not already in the list.'); return; }
    onChange({ ...values, grades: next });
    setGrade('');
  };
  return (
    <div data-testid="rules-bolts">
      <h4 className="eyebrow">Bolt grades offered</h4>
      <ul className="plain-list">
        {grades.map((g, i) => (
          <li key={g + i} className="row">
            <input defaultValue={g} readOnly={readOnly} data-field={`rules-grade-${i}`} data-no-i18n
              onBlur={(e) => {
                const v = e.target.value.trim();
                if (v === g) return;
                const next = renameGrade(grades, i, v);
                if (next === grades) { e.target.value = g; setProblem('A grade is 1 to 20 characters and not already in the list.'); return; }
                onChange({ ...values, grades: next });
              }} />
            {!readOnly && grades.length > 1 && <button type="button" className="icon mini" title="Take this grade off the list" aria-label="Take this grade off the list" onClick={() => onChange({ ...values, grades: removeGrade(grades, i) })}><X size={10} /></button>}
          </li>
        ))}
      </ul>
      {!readOnly && <div className="row">
        <input placeholder="New grade" value={grade} data-field="rules-new-grade" onChange={(e) => setGrade(e.target.value)} onKeyDown={(e) => { if (e.key === 'Enter' && grade.trim()) add(); }} />
        <button type="button" className="icon" title="Add the grade" aria-label="Add the grade" disabled={!grade.trim()} onClick={add}><Plus size={13} /></button>
      </div>}
      <p className="muted small">These are the grades a steel connection can be given, in its properties and in the hall's connections.</p>
    </div>
  );
}

// ─── What the pack says of itself ────────────────────────────────────────────

/** The country, the edition of the rules, the language and the sources of a pack of the project's (docs/plan-national-packs.md). */
function PackMetaFields({ item, setProblem }: { item: { id: string; meta?: { country?: string; edition?: string; language?: string; sources?: string[] } }; setProblem: (p: string | null) => void }) {
  const meta = item.meta ?? {};
  const put = (key: 'country' | 'edition' | 'language', had: string | undefined) => (e: React.FocusEvent<HTMLInputElement>) => {
    const v = e.target.value.trim();
    if (v === (had ?? '')) return;
    if (key === 'language' && languageFrom(v) === null) { setProblem('The language is a two-letter code (sv, ro, en).'); return; }
    void execute2('rules.update', { id: item.id, [key]: v });
  };
  const sources = (meta.sources ?? []).join('\n');
  return (
    <div className="row wrap" data-testid="rules-meta">
      <label className="field-line"><span className="eyebrow">Country</span>
        <input key={item.id + (meta.country ?? '')} data-field="rules-country" defaultValue={meta.country ?? ''} placeholder="SE" onBlur={put('country', meta.country)} /></label>
      <label className="field-line"><span className="eyebrow">Edition of the rules</span>
        <input key={item.id + (meta.edition ?? '')} data-field="rules-edition" defaultValue={meta.edition ?? ''} title="The edition the values were read from: rules change, so a pack names the one it follows" onBlur={put('edition', meta.edition)} /></label>
      <label className="field-line"><span className="eyebrow">Language</span>
        <input key={item.id + (meta.language ?? '')} data-field="rules-language" defaultValue={meta.language ?? ''} placeholder="sv" style={{ width: 60 }} onBlur={put('language', meta.language)} /></label>
      <label className="field-line grow"><span className="eyebrow">Sources, one a line</span>
        <textarea key={item.id + sources} data-field="rules-sources" rows={2} defaultValue={sources}
          onBlur={(e) => { const next = sourcesFrom(e.target.value); if (next.join('\n') !== sources) void execute2('rules.update', { id: item.id, sources: next }); }} /></label>
    </div>
  );
}

// ─── Loads ───────────────────────────────────────────────────────────────────

/** A ψ0, ψ1, ψ2 triple as three fields. */
function PsiFields({ psi, readOnly, onChange, test }: { psi: Record<'0' | '1' | '2', number>; readOnly: boolean; onChange: (i: 0 | 1 | 2, v: number) => void; test: string }) {
  return (
    <span className="row">
      {([0, 1, 2] as const).map((i) => (
        <span key={i} data-rule={`${test}.${i}`}><NumberField value={psi[String(i) as '0']} readOnly={readOnly} min={0} max={1} onCommit={(n) => { if (n != null) onChange(i, n); }} /></span>
      ))}
    </span>
  );
}

/**
 * The loads of a pack (docs/plan-national-packs.md N1): its factor sets (γ, the expression and ξ, γd by safety class, ψ of snow by
 * the site's s0,k, ψ by category) and the imposed loads. A project chooses its set and safety class in Loads → Combinations.
 */
function LoadsEditor({ values, readOnly, onChange, setProblem }: { values: LoadsSection; readOnly: boolean; onChange: (s: LoadsSection) => void; setProblem: (p: string | null) => void }) {
  const names = Object.keys(values.sets ?? {});
  const [chosen, setChosen] = useState(names[0] ?? 'en');
  const [newSet, setNewSet] = useState('');
  const [newClass, setNewClass] = useState('');
  const name = names.includes(chosen) ? chosen : names[0]!;
  const set = values.sets[name];
  if (!set) return null;
  const put = (next: LoadSet | null) => {
    if (!next) { setProblem('A safety class needs a name, and its γd is between 0.5 and 1.5.'); return; }
    const p = loadSetProblem(next);
    if (p) { setProblem(`${name}: ${p}.`); return; }
    onChange(setLoadSet(values, name, next));
  };
  const categories = Object.keys(set.psi);
  return (
    <div data-testid="rules-loads">
      <div className="row wrap">
        {names.map((n) => (
          <span key={n} className={`chip${n === name ? ' on' : ''}`}>
            <button type="button" className="link-button" data-load-set={n} onClick={() => setChosen(n)} data-no-i18n>{n}</button>
            {!readOnly && !BUILTIN_LOAD_SETS.includes(n) && <button type="button" className="icon mini" title="Remove this set" aria-label="Remove this set" onClick={() => onChange(removeLoadSet(values, n))}><X size={10} /></button>}
          </span>
        ))}
        {!readOnly && <>
          <input placeholder="New set's name" value={newSet} data-field="rules-new-load-set" onChange={(e) => setNewSet(e.target.value)} />
          <button type="button" className="btn small" disabled={!newSet.trim()} data-field="rules-add-load-set" title="A set of your own, started from the one shown"
            onClick={() => { const n = addLoadSet(values, newSet, name); if (n) { onChange(n); setChosen(newSet.trim()); setNewSet(''); } else setProblem('That set exists already, or its name is too long.'); }}><Plus size={12} />Set</button>
        </>}
      </div>
      <label className="field-line"><span className="eyebrow">Label</span>
        <input key={name + set.label} data-field="rules-load-label" defaultValue={set.label} readOnly={readOnly} data-no-i18n
          onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== set.label) put({ ...set, label: v }); }} /></label>
      <table className="layer-table rules-table" data-testid="rules-load-factors">
        <tbody>
          {LOAD_SET_FIELDS.map((f) => (
            <tr key={f.key}><td data-no-i18n>{f.label}</td>
              <td data-rule={`loads.${name}.${f.key}`}><NumberField value={set[f.key]} readOnly={readOnly} min={f.min} max={f.max} onCommit={(n) => { if (n != null) put({ ...set, [f.key]: n }); }} /></td></tr>
          ))}
          <tr><td>Expression</td>
            <td><select value={set.expression} disabled={readOnly} data-field="rules-load-expression" onChange={(e) => put({ ...set, expression: e.target.value as LoadSet['expression'] })}>
              <option value="6.10" data-no-i18n>6.10</option><option value="6.10ab">6.10a and 6.10b</option>
            </select></td></tr>
        </tbody>
      </table>

      <h4 className="eyebrow" style={{ textTransform: 'none' }}>Combinations listed</h4>
      <textarea key={name + formatCombinations(set.combinations)} className="rules-combinations" rows={Math.max(3, (set.combinations?.length ?? 0) + 1)} style={{ width: '100%' }} data-field="rules-load-combinations" readOnly={readOnly} data-no-i18n
        defaultValue={formatCombinations(set.combinations)} placeholder="1.5(DL+LL) | G=1.5 Q=1.5"
        onBlur={(e) => {
          if (e.target.value === formatCombinations(set.combinations)) return;
          const r = parseCombinations(e.target.value);
          if ('error' in r) { setProblem(r.error); return; }
          put({ ...set, combinations: r.list });
        }} />
      <p className="muted small">One a line: name | G=1.5 Q=1.5, or name | sls-characteristic | G=1 Q=1. G permanent, Q imposed, S snow, W wind. With a list, the ultimate combinations are the list's (not the expression's); without serviceability lines, those come from ψ.</p>

      <h4 className="eyebrow" style={{ textTransform: 'none' }}>γd by safety class</h4>
      <table className="layer-table rules-table" data-testid="rules-safety-classes">
        <thead><tr><th>Safety class</th><th data-no-i18n>γd</th><th /></tr></thead>
        <tbody>
          {Object.entries(set.safetyClasses).map(([c, g]) => (
            <tr key={c}><td data-no-i18n>{c}</td>
              <td data-rule={`loads.${name}.class.${c}`}><NumberField value={g} readOnly={readOnly} min={0.5} max={1.5} onCommit={(n) => { if (n != null) put(setSafetyClass(set, c, n)); }} /></td>
              <td>{!readOnly && <button type="button" className="icon mini" title="Remove this class" aria-label="Remove this class" onClick={() => put(removeSafetyClass(set, c))}><X size={11} /></button>}</td></tr>
          ))}
        </tbody>
        {!readOnly && <tfoot><tr><td colSpan={3}><span className="row">
          <input placeholder="Class" value={newClass} style={{ width: 80 }} data-field="rules-new-class" onChange={(e) => setNewClass(e.target.value)} />
          <button type="button" className="btn small" disabled={!newClass.trim()} data-field="rules-add-class" onClick={() => { put(setSafetyClass(set, newClass, 1)); setNewClass(''); }}><Plus size={12} />Class</button>
        </span></td></tr></tfoot>}
      </table>
      <p className="muted small">γd multiplies the unfavourable actions of the ultimate combinations of a project of this safety class; none: γd 1.</p>

      <h4 className="eyebrow" style={{ textTransform: 'none' }}>ψ of snow by the site's s0,k</h4>
      <table className="layer-table rules-table" data-testid="rules-snow-zones">
        <thead><tr><th>From s0,k</th><th data-no-i18n>ψ0 ψ1 ψ2</th><th /></tr></thead>
        <tbody>
          {set.snowPsi.map((z, i) => (
            <tr key={i}>
              <td><NumberField value={z.from} suffix="kN/m²" readOnly={readOnly} min={0} max={20} onCommit={(n) => { if (n != null) put(setSnowZone(set, i, { from: n })); }} /></td>
              <td><PsiFields psi={z.psi} readOnly={readOnly} test={`loads.${name}.snow.${i}`} onChange={(k, v) => put(setSnowZone(set, i, { psi: { ...z.psi, [String(k)]: v } }))} /></td>
              <td>{!readOnly && <button type="button" className="icon mini" title="Remove this zone" aria-label="Remove this zone" onClick={() => put(removeSnowZone(set, i))}><X size={11} /></button>}</td>
            </tr>
          ))}
        </tbody>
        {!readOnly && <tfoot><tr><td colSpan={3}><button type="button" className="btn small" data-field="rules-add-snow-zone" onClick={() => put(addSnowZone(set))}><Plus size={12} />Zone</button></td></tr></tfoot>}
      </table>
      <p className="muted small">No zone: ψ of snow is the table's. With zones, a site's s0,k (Loads → Snow and wind) takes the last zone it reaches.</p>

      <details className="small" data-testid="rules-load-psi">
        <summary>ψ by category</summary>
        <table className="layer-table rules-table">
          <thead><tr><th>Category</th><th data-no-i18n>ψ0 ψ1 ψ2</th></tr></thead>
          <tbody>{categories.map((c) => (
            <tr key={c}><td data-no-i18n>{c}</td><td><PsiFields psi={set.psi[c]!} readOnly={readOnly} test={`loads.${name}.psi.${c}`} onChange={(i, v) => put(setPsi(set, c, i, v))} /></td></tr>
          ))}</tbody>
        </table>
      </details>

      <details className="small" data-testid="rules-imposed">
        <summary>Imposed loads, qk</summary>
        <table className="layer-table rules-table">
          <thead><tr><th>Category</th><th data-no-i18n>qk</th></tr></thead>
          <tbody>{Object.entries(values.imposed ?? {}).map(([c, q]) => (
            <tr key={c}><td data-no-i18n>{c}</td><td data-rule={`loads.imposed.${c}`}><NumberField value={q} suffix="kN/m²" readOnly={readOnly} min={0} max={1000} onCommit={(n) => { if (n != null) onChange({ ...values, imposed: { ...values.imposed, [c]: n } }); }} /></td></tr>
          ))}</tbody>
        </table>
      </details>
      <p className="muted small">A project picks its set and safety class in Loads → Combinations. The values are yours, typed from the edition in force; Lapin's are indicative.</p>
    </div>
  );
}

/** The packs the project reads, top first, Lapin's values under them all; a pack moved, taken out, or the one shown put on top. */
function StackPanel({ list, item }: { list: RulesListT; item: RulesListT['items'][number] }) {
  const stack = list.stack ?? [];
  const name = (id: string) => list.items.find((i) => i.id === id)?.name ?? id;
  const set = (ids: string[]) => void run('rules.setStack', { ids });
  const top = [...stack].reverse();
  return (
    <div className="rules-stack" data-testid="rules-stack">
      <h4 className="eyebrow" style={{ textTransform: 'none' }}>Packs this project reads</h4>
      <ul className="rules-stack-list" style={{ listStyle: 'none', paddingInlineStart: 0, margin: '4px 0' }}>
        {top.map((id, i) => (
          <li key={id} data-stack-pack={id} className="row">
            <span data-no-i18n>{name(id)}</span>{i === 0 && <span className="chip">On top</span>}
            <span className="grow" />
            <button type="button" className="icon mini" title="Up: its values over the ones above it now" aria-label="Up: its values over the ones above it now" disabled={i === 0} onClick={() => set(moveInStack(stack, id, 1))}><ArrowUp size={11} /></button>
            <button type="button" className="icon mini" title="Down" aria-label="Down" disabled={i === top.length - 1} onClick={() => set(moveInStack(stack, id, -1))}><ArrowDown size={11} /></button>
            <button type="button" className="icon mini" title="Take it out of the stack (the pack stays in the project)" aria-label="Take it out of the stack (the pack stays in the project)" onClick={() => set(stack.filter((x) => x !== id))}><X size={11} /></button>
          </li>
        ))}
        <li className="muted small">Lapin's values, under every pack</li>
      </ul>
      {!item.builtin && !stack.includes(item.id) && <button type="button" className="btn small" data-field="rules-stack-add" title="The project reads this pack over the ones it reads now" onClick={() => set(onTopOfStack(stack, item.id))}><Layers size={12} />Stack on top</button>}
      <p className="muted small">Each value comes from the topmost pack that has it, then the ones under it, then Lapin's: a country's pack at the bottom, an office's over it.</p>
    </div>
  );
}

function OriginsTable({ eff, section }: { eff: EffectiveRules; section: string }) {
  // The values a pack gives first, then Lapin's.
  const rows = originRows(eff, section).sort((a, b) => Number(a.builtin) - Number(b.builtin));
  return (
    <table className="layer-table rules-table" data-testid="rules-origins">
      <thead><tr><th>Value</th><th /><th>From</th></tr></thead>
      <tbody>
        {rows.map((r) => (
          <tr key={r.path} data-origin={r.path}><td data-no-i18n>{r.path}</td><td data-no-i18n>{r.value}</td><td>{r.builtin ? "Lapin's values" : <span data-no-i18n>{r.pack}</span>}</td></tr>
        ))}
      </tbody>
    </table>
  );
}

/** The steel token's use, as the Notation section shows it under its texts. */
const STEEL_FORMULA_HINT = "A formula works in a text: {= if(steel == 'SR24', 'RB', 'DB')}{d} writes RB before a plain bar's diameter and DB before the others.";

/**
 * A pack's notation (P1, N6): for each domain the edition has (Reinforcement, Levels…), the preset the pack names and its own texts,
 * typed here as in the project's Notation blocks (empty: the preset's or Lapin's); the project's own notation copied in with one
 * button. A domain of another edition is listed as the file holds it.
 */
function NotationPackEditor({ values, readOnly, packId, onChange }: { values: Section | undefined; readOnly: boolean; packId: string; onChange: (v: Section) => void }) {
  const nodes = useSession((s) => s.nodes);
  const [domains, setDomains] = useState<NotationDomain[]>([]);
  useEffect(() => {
    let live = true;
    void query<NotationDomain[]>('notation.describe', {}).then((r) => { if (live && r) setDomains(r); });
    return () => { live = false; };
  }, [nodes]);
  const section = values ?? {};
  const others = notationRows(section).filter((r) => !domains.some((d) => d.id === r.domain));
  const change = (domain: string, c: PackNotationChange) => onChange(setPackNotation(section, domain, c));
  const take = async () => {
    const r = await run<{ domains: string[] }>('rules.notationFromProject', { id: packId });
    if (r) notify(r.domains.length ? 'The project\'s notation is now the pack\'s.' : 'The project has no notation of its own: the pack now holds none.');
  };
  return (
    <div data-testid="rules-notation">
      <p className="muted small">A country's or an office's symbols, prefixes and headings, carried by the pack: a preset, and texts of its own over it. Empty, a text is the preset's or Lapin's. The project's own Notation settings go over the pack.</p>
      {domains.map((d) => {
        const own = (section[d.id] ?? {}) as { preset?: string; values?: Record<string, string> };
        const symbols = d.keys.filter((k) => k.kind === 'symbol').map((k) => k.key);
        return (
          <fieldset key={d.id} className="rules-notation-domain" data-notation-domain={d.id}>
            <legend className="eyebrow">{d.label}</legend>
            <label className="field-line"><span className="eyebrow">Preset</span>
              <select value={own.preset ?? ''} disabled={readOnly} data-field={`rules-notation-${d.id}-preset`} onChange={(e) => change(d.id, { preset: e.target.value || null })}>
                <option value="">None</option>
                {d.presets.map((p) => <option key={p.id} value={p.id} title={p.source}>{p.label}</option>)}
              </select>
            </label>
            <table className="layer-table rules-table"><thead><tr><th>Text</th><th>Pack's text</th><th>Tokens</th></tr></thead>
              <tbody>{d.keys.map((k) => {
                const text = own.values?.[k.key] ?? '';
                const unread = unreadTokens(text, k.tokens, symbols);
                return (
                  <tr key={k.key}>
                    <td>{k.label}</td>
                    <td>
                      <Draft value={text} placeholder={k.default} disabled={readOnly} testid={`rules-notation-${d.id}-${k.key}`} style={{ width: 220 }} onCommit={(t) => change(d.id, { key: k.key, text: t })} />
                      {unread.length > 0 && <span className="error-text small" data-no-i18n> {unread.map((t) => `{${t}}`).join(' ')} ?</span>}
                    </td>
                    <td className="muted small" data-no-i18n>{k.tokens.map((t) => `{${t}}`).join(' ')}</td>
                  </tr>
                );
              })}</tbody></table>
            {!readOnly && (own.preset || own.values) && <button type="button" className="btn small" data-field={`rules-notation-${d.id}-clear`} onClick={() => change(d.id, { reset: true })}><X size={12} />Clear this notation</button>}
          </fieldset>
        );
      })}
      {others.length > 0 && <>
        <p className="muted small">Notation for modules this edition does not have, kept as the file holds it:</p>
        <table className="layer-table rules-table"><thead><tr><th>Notation</th><th>Text</th><th /></tr></thead>
          <tbody>{others.map((r) => <tr key={r.domain + r.key}><td data-no-i18n>{r.domain}</td><td data-no-i18n>{r.key}</td><td data-no-i18n>{r.value}</td></tr>)}</tbody></table>
      </>}
      {domains.length === 0 && notationRows(section).length === 0 && <p className="muted small">This pack gives no notation: the project writes Lapin's, or its own.</p>}
      {!readOnly && <button type="button" className="btn small" data-field="rules-notation-take" title="Copies the project's notation (the Notation blocks of Rebar settings and Levels) into this pack" onClick={() => void take()}><Copy size={12} />Take the project's notation</button>}
      <p className="muted small">{STEEL_FORMULA_HINT}</p>
    </div>
  );
}

