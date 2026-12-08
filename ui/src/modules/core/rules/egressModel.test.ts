import { describe, expect, it } from 'vitest';
import {
  addTravel, checksEgress, mergeUses, namesFrom, parseUses, removeTravel, removeUse, requiredWidth, setEgressValue, setTravel, setUse, travelProblem, usesProblem,
  type EgressSection,
} from './egressModel';

const empty: EgressSection = {
  uses: [], defaultAreaPerPerson: null,
  widthPerPerson: null, widthBase: null, widthBaseUpTo: null, widthStep: null, widthStepPersons: null,
  doorClearWidth: null, stairClearWidth: null, roomDoorsFrom: null, largeRoomPersons: null, largeRoomDoorHeight: null,
  discount: 'largest', distanceMethod: 'walking', distanceFactor: null, clearance: 0.3,
  fireClasses: [], routeCategories: [], travel: [],
};

describe('escape routes in the rules (decisions 1870–1876)', () => {
  it('works out the width the occupants need as the engine does: per person and in steps, the larger', () => {
    expect(requiredWidth(empty, 50)).toBeNull();
    const steps = { ...empty, widthBase: 1.2, widthBaseUpTo: 100, widthStep: 0.6, widthStepPersons: 100 };
    expect(requiredWidth(steps, 0)).toBe(0);
    expect(requiredWidth(steps, 100)).toBe(1.2);
    expect(requiredWidth(steps, 101)).toBe(1.8);
    expect(requiredWidth(steps, 201)).toBe(2.4);
    expect(requiredWidth({ ...steps, widthPerPerson: 0.015 }, 201)).toBe(3.015);
    expect(requiredWidth({ ...empty, widthPerPerson: 0.005 }, 200)).toBe(1);
  });

  it('keeps each value within the range the engine takes, counts whole, and clears one', () => {
    expect(setEgressValue(empty, 'doorClearWidth', 0.9)?.doorClearWidth).toBe(0.9);
    expect(setEgressValue(empty, 'doorClearWidth', 0.2)).toBeNull();
    expect(setEgressValue(empty, 'widthBaseUpTo', 50.5)).toBeNull();
    expect(setEgressValue(empty, 'widthBaseUpTo', 50)?.widthBaseUpTo).toBe(50);
    expect(setEgressValue({ ...empty, doorClearWidth: 0.9 }, 'doorClearWidth', null)?.doorClearWidth).toBeNull();
    // The clearance goes back to its 0.3 m.
    expect(setEgressValue({ ...empty, clearance: 0.5 }, 'clearance', null)?.clearance).toBe(0.3);
    expect(checksEgress(empty)).toBe(false);
    expect(checksEgress({ ...empty, doorClearWidth: 0.9 })).toBe(true);
  });

  it('reads uses pasted from a table and merges them by function', () => {
    const r = parseUses('Office\t10\nAssembly; 0,5\nPlant;;2\n');
    expect(r.problem).toBeNull();
    expect(r.uses).toEqual([{ function: 'Office', areaPerPerson: 10 }, { function: 'Assembly', areaPerPerson: 0.5 }, { function: 'Plant', persons: 2 }]);
    expect(parseUses('Office\n').problem).toContain('Line 1');
    expect(parseUses('Office\t0\n').problem).toContain('between 0.1 and 1000');
    expect(parseUses('Plant;;2.5').problem).toContain('whole');
    const merged = mergeUses({ ...empty, uses: [{ function: 'office', areaPerPerson: 8 }] }, r.uses);
    expect(merged.uses.map((u) => [u.function, u.areaPerPerson])).toEqual([['Office', 10], ['Assembly', 0.5], ['Plant', undefined]]);
    expect(usesProblem([{ function: 'A', persons: 1 }, { function: 'a', persons: 2 }])).toContain('twice');
    expect(usesProblem([{ function: 'A' }])).toContain('m² per person');
    const edited = setUse(merged, 0, { areaPerPerson: undefined, persons: 4 });
    expect(edited.uses[0]).toEqual({ function: 'Office', persons: 4 });
    expect(removeUse(edited, 0).uses.length).toBe(2);
  });

  it('lists the classes and edits the travel limits', () => {
    expect(namesFrom('A, B; c, a, ' + 'x'.repeat(41))).toEqual(['A', 'B', 'c']);
    let s = addTravel(empty, 'C');
    expect(s.travel).toEqual([{ fireClass: 'C', oneWay: 25 }]);
    s = setTravel(s, 0, { moreWays: 50, routeCategory: '' });
    expect(s.travel[0]).toEqual({ fireClass: 'C', oneWay: 25, moreWays: 50 });
    expect(travelProblem(s.travel)).toBeNull();
    expect(travelProblem([{ fireClass: 'C' }])).toContain('at least one limit');
    expect(travelProblem([{ oneWay: 900 }])).toContain('between 1 and 500');
    expect(removeTravel(s, 0).travel).toEqual([]);
  });
});
