/**
 * Family Types (docs/plan-parts-editor-window.md §4.3, stage P3): the logic of the dialog of the Parts editor window that shows the
 * part's sizes as columns and its parameters as rows, with the test values of the window's placed part (Flex) beside them. The
 * engine works each size out (`studio.flexSizes`); this file only arranges what it says.
 */

import type { ParamDto, ParamKind } from '../partParamModel';
import type { SizeDto } from '../partsEditorModel';

/** One parameter's value as `studio.flexSizes` gives it for a size (its `values`). */
export interface FlexValue { key: string; value: number | string | null; source?: string; problem?: string }

/** A size (or the defaults, name null, or the test) as `studio.flexSizes` says it builds. */
export interface FlexSize { name: string | null; ok: boolean; reason?: string; problems?: string[]; values: FlexValue[]; volume?: number; own?: Record<string, number | string> }

export interface FlexAnswer { sizes: FlexSize[]; test?: FlexSize }

/**
 * How a row is edited: `size` an instance parameter each size may set (its cells editable, empty follows the defaults), `type` the
 * part's one value for every size (set in the Defaults column only), `derived` a formula's (read-only everywhere, its formula shown).
 */
export type RowMode = 'size' | 'type' | 'derived';

export interface FamilyCell {
  /** The value this column gives the parameter (worked out by the engine), or null when it does not read. */
  value: number | string | null;
  /** Whether the column sets the value itself (a size's own value, the test's own), rather than taking it from the defaults. */
  set: boolean;
  problem?: string;
}

export interface FamilyRow {
  key: string; label: string; kind: ParamKind; unit?: string; group: string; mode: RowMode; formula?: string;
  /** The test column (the window's placed part), the defaults, then one cell per size in the part's order. */
  test: FamilyCell | null; defaults: FamilyCell; sizes: FamilyCell[];
}

const valueOf = (s: FlexSize | undefined, key: string): FlexValue | undefined => s?.values.find((v) => v.key === key);

export const rowMode = (p: Pick<ParamDto, 'instance' | 'derived' | 'formula'>): RowMode => (p.derived || p.formula ? 'derived' : p.instance ? 'size' : 'type');

/**
 * The table's rows, in the parameters' order: each parameter with its value for the test, the defaults and every size. A size's
 * cell is `set` when the size gives the parameter a value of its own; the test's when the placed part has one of its own or its size
 * sets it.
 */
export function familyRows(params: readonly ParamDto[], sizes: readonly SizeDto[], flex: FlexAnswer | null): FamilyRow[] {
  const bySize = new Map((flex?.sizes ?? []).map((s) => [s.name ?? '', s]));
  const testSize = flex?.test?.name ? sizes.find((z) => z.name === flex.test!.name) : undefined;
  return params.map((p) => {
    const mode = rowMode(p);
    const cell = (s: FlexSize | undefined, set: boolean, fallback: number | string | null): FamilyCell => {
      const v = valueOf(s, p.key);
      return { value: v ? v.value : fallback, set, ...(v?.problem ? { problem: v.problem } : {}) };
    };
    const defaults = cell(bySize.get(''), mode !== 'derived', mode === 'derived' ? null : p.default);
    const test = flex?.test
      ? cell(flex.test, mode === 'size' && (!!flex.test.own && p.key in flex.test.own || !!testSize && p.key in testSize.values), null)
      : null;
    return {
      key: p.key, label: p.label, kind: p.kind, unit: p.unit, group: p.group ?? '', mode, formula: p.formula,
      test, defaults,
      sizes: sizes.map((z) => cell(bySize.get(z.name), mode === 'size' && p.key in z.values, mode === 'size' && p.key in z.values ? z.values[p.key]! : null)),
    };
  });
}

/** The name a duplicated size takes: "Large 2", "Large 3"… the first free one (Revit's Duplicate). */
export function duplicateName(sizes: readonly SizeDto[], name: string): string {
  const taken = new Set(sizes.map((s) => s.name.toLowerCase()));
  const base = name.replace(/\s+\d+$/, '') || name;
  for (let i = 2; ; i++) if (!taken.has(`${base} ${i}`.toLowerCase())) return `${base} ${i}`;
}

/** Flex all sizes, told: how many build, and each that does not with its reason (the defaults named "Defaults"). */
export function flexReport(answer: FlexAnswer, defaultsName: string): { ok: number; failed: { name: string; reason: string }[]; warned: { name: string; problems: string[] }[] } {
  const failed: { name: string; reason: string }[] = [];
  const warned: { name: string; problems: string[] }[] = [];
  let ok = 0;
  for (const s of answer.sizes) {
    const name = s.name ?? defaultsName;
    if (!s.ok) failed.push({ name, reason: s.reason ?? '' });
    else { ok++; if (s.problems?.length) warned.push({ name, problems: s.problems }); }
  }
  return { ok, failed, warned };
}

/** The `values` of `studio.updatePartSize` when a size is duplicated: what the size sets, as it is. */
export const duplicateValues = (sizes: readonly SizeDto[], name: string): Record<string, number | string> => ({ ...(sizes.find((s) => s.name === name)?.values ?? {}) });
