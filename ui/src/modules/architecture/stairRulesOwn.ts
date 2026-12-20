/**
 * A stair's own calculation rules (in-app report #281, `architecture.updateStair {rules}`): the fields it gives over its
 * type's, each one empty (the type's value shows as the placeholder) or its own. `updateStair` takes the whole object each time,
 * and null (or an empty object) for the type's rules again.
 */

/** The rule fields a stair may override (the type's rules editor's, less the rule set and the inner tread's, which stay the type's). */
export type RuleKey =
  | 'riserMin' | 'riserTarget' | 'riserMax' | 'treadMin' | 'treadTarget' | 'treadMax' | 'stepMin' | 'stepMax'
  | 'minWidth' | 'minRisers' | 'maxRisers' | 'headroom' | 'maxSlope';

export type OwnRules = Partial<Record<RuleKey, number>>;
export type TypeRules = Partial<Record<RuleKey, number>> & Record<string, unknown>;

/** The keys a stair shows, by what it is: a ramp's slope, width and headroom, or a stair's proportions and limits. */
export const STAIR_RULE_KEYS: RuleKey[] = ['riserMin', 'riserTarget', 'riserMax', 'treadMin', 'treadTarget', 'treadMax', 'stepMin', 'stepMax', 'minWidth', 'minRisers', 'maxRisers', 'headroom'];
export const RAMP_RULE_KEYS: RuleKey[] = ['maxSlope', 'minWidth', 'headroom'];

/** What the stair gives: only numbers under the keys it may override. */
export function ownRulesOf(props: Record<string, unknown>): OwnRules {
  const raw = props.rules;
  if (raw == null || typeof raw !== 'object' || Array.isArray(raw)) return {};
  const out: OwnRules = {};
  for (const k of [...STAIR_RULE_KEYS, ...RAMP_RULE_KEYS]) {
    const v = (raw as Record<string, unknown>)[k];
    if (typeof v === 'number' && Number.isFinite(v)) out[k] = v;
  }
  return out;
}

/** One field changed (null: back to the type's), as the object `updateStair` takes: null when nothing is left. */
export function withRule(own: OwnRules, key: RuleKey, value: number | null): OwnRules | null {
  const next: OwnRules = { ...own };
  if (value == null) delete next[key]; else next[key] = value;
  return Object.keys(next).length ? next : null;
}

/** The fields given, as "riserMax, treadMin" (for a count in the interface). */
export const ownCount = (own: OwnRules): number => Object.keys(own).length;
