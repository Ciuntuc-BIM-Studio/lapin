/**
 * The rules' Escape routes section (docs/plan-escape-routes.md, stage E1; decisions 1870–1876), as the engine's
 * EgressRuleSection checks it: occupant densities by room function, the clear width the occupants need (per person and in
 * steps), the least widths, a large room's doors, how the exits are counted, how distances will be measured, the building's
 * classes and the travel limits they read. Lapin's own pack holds none of it: nothing is checked until a pack says so.
 */

export interface EgressUse { function: string; areaPerPerson?: number; persons?: number; note?: string }
export interface TravelRow { fireClass?: string; routeCategory?: string; oneWay?: number; moreWays?: number; deadEnd?: number; note?: string }

export interface EgressSection {
  uses: EgressUse[];
  defaultAreaPerPerson: number | null;
  widthPerPerson: number | null; widthBase: number | null; widthBaseUpTo: number | null; widthStep: number | null; widthStepPersons: number | null;
  doorClearWidth: number | null; stairClearWidth: number | null; roomDoorsFrom: number | null; largeRoomPersons: number | null; largeRoomDoorHeight: number | null;
  discount: 'largest' | 'none';
  distanceMethod: 'walking' | 'straight'; distanceFactor: number | null; clearance: number;
  fireClasses: string[]; routeCategories: string[]; travel: TravelRow[];
}

export type EgressValueKey = 'defaultAreaPerPerson' | 'widthPerPerson' | 'widthBase' | 'widthBaseUpTo' | 'widthStep' | 'widthStepPersons'
  | 'doorClearWidth' | 'stairClearWidth' | 'roomDoorsFrom' | 'largeRoomPersons' | 'largeRoomDoorHeight' | 'distanceFactor' | 'clearance';

/** Each value: its label, its kind (a length in metres, a count of persons, a plain number) and its range, as the engine checks it. */
export const EGRESS_VALUES: { key: EgressValueKey; label: string; kind: 'length' | 'persons' | 'number'; min: number; max: number; title?: string }[] = [
  { key: 'widthPerPerson', label: 'Width per person', kind: 'length', min: 0.0001, max: 0.1, title: 'Clear width per person (m): 0.005 is 5 mm' },
  { key: 'widthBase', label: 'Least width of the exits together', kind: 'length', min: 0.3, max: 20 },
  { key: 'widthBaseUpTo', label: '…up to persons', kind: 'persons', min: 1, max: 100000 },
  { key: 'widthStep', label: 'Then a width added', kind: 'length', min: 0.01, max: 10 },
  { key: 'widthStepPersons', label: '…for each persons begun', kind: 'persons', min: 1, max: 100000 },
  { key: 'doorClearWidth', label: "An escape door's least clear width", kind: 'length', min: 0.5, max: 3 },
  { key: 'stairClearWidth', label: "A protected stair's least width", kind: 'length', min: 0.5, max: 5 },
  { key: 'roomDoorsFrom', label: "A room's doors sized from persons", kind: 'persons', min: 1, max: 100000 },
  { key: 'largeRoomPersons', label: 'A large room has more persons than', kind: 'persons', min: 1, max: 100000 },
  { key: 'largeRoomDoorHeight', label: "A large room's doors' least clear height", kind: 'length', min: 1.5, max: 4 },
  { key: 'defaultAreaPerPerson', label: 'm² per person of a function not listed', kind: 'number', min: 0.1, max: 1000, title: "Empty: such a room's occupants are unknown" },
  { key: 'distanceFactor', label: 'Straight distance × factor', kind: 'number', min: 1, max: 3, title: 'Shown beside the walking distance; the measure itself when the method is straight' },
  { key: 'clearance', label: "The walk line's clearance from the walls", kind: 'length', min: 0, max: 1 },
];

/** A value set (null: not checked); null when it is out of its range (a count must be whole). */
export function setEgressValue(s: EgressSection, key: EgressValueKey, v: number | null): EgressSection | null {
  const f = EGRESS_VALUES.find((x) => x.key === key)!;
  if (v == null) return key === 'clearance' ? { ...s, clearance: 0.3 } : { ...s, [key]: null };
  if (!(v >= f.min && v <= f.max) || (f.kind === 'persons' && !Number.isInteger(v))) return null;
  return { ...s, [key]: v };
}

/**
 * The clear width (m) `persons` need, as the engine works it out: the larger of the width per person and the steps (the base
 * up to its persons, then a step more for each step's persons begun); 0 for no one; null when the pack gives neither.
 */
export function requiredWidth(s: EgressSection, persons: number): number | null {
  if (s.widthPerPerson == null && s.widthBase == null) return null;
  if (persons <= 0) return 0;
  let need = s.widthPerPerson != null ? s.widthPerPerson * persons : 0;
  if (s.widthBase != null) {
    let w = s.widthBase;
    if (s.widthBaseUpTo != null && persons > s.widthBaseUpTo && s.widthStep != null && s.widthStepPersons != null)
      w += s.widthStep * Math.ceil((persons - s.widthBaseUpTo) / s.widthStepPersons - 1e-9);
    need = Math.max(need, w);
  }
  return Math.round(need * 1e6) / 1e6;
}

const num = (t: string): number | null => {
  const v = Number(t.trim().replace(',', '.'));
  return t.trim() !== '' && Number.isFinite(v) ? v : null;
};

/**
 * Uses pasted from a table, a line each: the function, its m² per person, or (a third column) its persons; the columns split by
 * tabs or semicolons. The problem of the first line that cannot be read, with its number.
 */
export function parseUses(text: string): { uses: EgressUse[]; problem: string | null } {
  const uses: EgressUse[] = [];
  const lines = text.split(/\r?\n/);
  for (let i = 0; i < lines.length; i++) {
    const line = lines[i]!.trim();
    if (!line) continue;
    const cells = line.split(/\t|;/).map((c) => c.trim());
    const fn = cells[0] ?? '';
    if (!fn || fn.length > 60) return { uses, problem: `Line ${i + 1}: a function's name is 1 to 60 characters` };
    const area = cells[1] ? num(cells[1]) : null;
    const persons = cells[2] ? num(cells[2]) : null;
    if (area == null && persons == null) return { uses, problem: `Line ${i + 1}: give the m² per person or the persons of „${fn}”` };
    if (area != null && !(area >= 0.1 && area <= 1000)) return { uses, problem: `Line ${i + 1}: the m² per person is between 0.1 and 1000` };
    if (persons != null && !(Number.isInteger(persons) && persons >= 0 && persons <= 100000)) return { uses, problem: `Line ${i + 1}: the persons are a whole number` };
    uses.push({ function: fn, ...(area != null ? { areaPerPerson: area } : {}), ...(persons != null ? { persons } : {}) });
  }
  return { uses, problem: null };
}

/** Uses merged: a function already listed (whatever its case) takes the new values, the others are added after. */
export function mergeUses(s: EgressSection, add: EgressUse[]): EgressSection {
  const uses = [...s.uses];
  for (const u of add) {
    const i = uses.findIndex((x) => x.function.toLowerCase() === u.function.toLowerCase());
    if (i >= 0) uses[i] = u; else uses.push(u);
  }
  return { ...s, uses };
}

/** What the engine would refuse in the uses: a function listed twice, one with neither a density nor persons. */
export function usesProblem(uses: EgressUse[]): string | null {
  const seen = new Set<string>();
  for (const u of uses) {
    const k = u.function.trim().toLowerCase();
    if (!k) return "A use's function is empty";
    if (seen.has(k)) return `The function „${u.function}” is listed twice`;
    seen.add(k);
    if (u.areaPerPerson == null && u.persons == null) return `„${u.function}”: give its m² per person or its persons`;
  }
  return null;
}

export function setUse(s: EgressSection, at: number, patch: Partial<EgressUse>): EgressSection {
  return { ...s, uses: s.uses.map((u, i) => {
    if (i !== at) return u;
    const n: EgressUse = { ...u, ...patch };
    if (n.areaPerPerson == null) delete n.areaPerPerson;
    if (n.persons == null) delete n.persons;
    return n;
  }) };
}

export const removeUse = (s: EgressSection, at: number): EgressSection => ({ ...s, uses: s.uses.filter((_, i) => i !== at) });

/** Names typed as a list (A, B, C): trimmed, each once whatever its case, at most 30 of up to 40 characters. */
export function namesFrom(text: string): string[] {
  const out: string[] = [];
  for (const t of text.split(/[,;\n]+/).map((x) => x.trim()).filter((x) => x.length > 0 && x.length <= 40))
    if (!out.some((o) => o.toLowerCase() === t.toLowerCase())) out.push(t);
  return out.slice(0, 30);
}

export const addTravel = (s: EgressSection, fireClass?: string): EgressSection =>
  ({ ...s, travel: [...s.travel, { ...(fireClass ? { fireClass } : {}), oneWay: 25 }] });

export function setTravel(s: EgressSection, at: number, patch: Partial<TravelRow>): EgressSection {
  return { ...s, travel: s.travel.map((r, i) => {
    if (i !== at) return r;
    const n: TravelRow = { ...r, ...patch };
    for (const k of Object.keys(n) as (keyof TravelRow)[]) if (n[k] == null || n[k] === '') delete n[k];
    return n;
  }) };
}

export const removeTravel = (s: EgressSection, at: number): EgressSection => ({ ...s, travel: s.travel.filter((_, i) => i !== at) });

/** What the engine would refuse in the travel limits: a row with no limit, one out of 1 to 500 m. */
export function travelProblem(rows: TravelRow[]): string | null {
  for (const r of rows) {
    const who = r.fireClass ? `„${r.fireClass}”` : 'A travel limit';
    const limits = [r.oneWay, r.moreWays, r.deadEnd].filter((x): x is number => x != null);
    if (limits.length === 0) return `${who}: give at least one limit`;
    if (limits.some((x) => !(x >= 1 && x <= 500))) return `${who}: a limit is between 1 and 500 m`;
  }
  return null;
}

/** Whether a pack checks anything of escape routes. */
export const checksEgress = (s: EgressSection): boolean =>
  s.uses.length > 0 || s.defaultAreaPerPerson != null || s.widthPerPerson != null || s.widthBase != null || s.doorClearWidth != null || s.stairClearWidth != null;
