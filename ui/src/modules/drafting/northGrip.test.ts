import { afterEach, describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { useLocation } from '../../app/location';
import { northFrom, northGrip, northItems, northKnown, northToggle, planTurn, tipFor, turnOfDrag, turnStep } from './northGrip';

const at = { x: 5, y: 5 };
/** A point from the arrow's middle at a plan angle (degrees from X). */
const towards = (deg: number, r = 2) => ({ x: at.x + Math.cos((deg * Math.PI) / 180) * r, y: at.y + Math.sin((deg * Math.PI) / 180) * r });
const arrow = (viewId: string) => ({ id: 'n1', type: 'IfcAnnotation', name: 'x', props: { predefinedType: 'NORTHARROW', viewId }, editable: true } as unknown as NodeDto);
const mark = { mark: { id: 'n1', segments: [], data: { at: [5, 5], tip: [5, 7] } } };

describe('a plan turned by its north arrow', () => {
  afterEach(() => useLocation.setState({ loc: {} }));

  it('puts north on the screen where the arrow is dragged, whatever the plan shows now', () => {
    // True north 20° anticlockwise of the plan's Y. Dragged onto the plan's Y, seen straight up, north is up: the plan shows 20° level.
    expect(turnOfDrag(at, towards(90), 20, 0)).toBeCloseTo(20, 9);
    // In a plan north up already: left where it is nothing changes; dragged a quarter to the right, north points right.
    expect(turnOfDrag(at, towards(110), 20, 20)).toBeCloseTo(20, 9);
    expect(turnOfDrag(at, towards(20), 20, 20, true)).toBeCloseTo(110, 9);
  });
  it('takes north up and the plan\'s own axes when near, and any angle with Shift', () => {
    expect(turnOfDrag(at, towards(92), 20, 0)).toBe(20);
    expect(turnOfDrag(at, towards(92), 20, 0, true)).toBeCloseTo(18, 9);
    expect(turnOfDrag(at, towards(108.5), 20, 0)).toBe(0);
    expect(turnOfDrag(at, towards(70), 20, 0)).toBeCloseTo(40, 9);
    // The tip drawn for a turn asks for that turn again.
    for (const a of [20, 0, 41.5, -90, 180]) expect(Math.cos(((turnOfDrag(at, tipFor(at, towards(33), 20, 7, a), 20, 7, true) - a) * Math.PI) / 180)).toBeCloseTo(1, 12);
  });
  it('is one command, and none when nothing turns', () => {
    const drawn = { angle: 0, byNorth: false };
    expect(turnStep('v', drawn, 20)).toEqual({ command: 'view.setOrientation', args: { id: 'v', angle: 20 } });
    expect(turnStep('v', drawn, 0)).toBeNull();
    expect(turnStep('v', { angle: 20, byNorth: false }, 380)).toBeNull();
    expect(turnStep('v', { angle: 20, byNorth: false }, 0)).toEqual({ command: 'view.setOrientation', args: { id: 'v', angle: null } });
    expect(turnStep('v', { angle: 20, byNorth: true }, 0)).toEqual({ command: 'view.setTrueNorth', args: { id: 'v', on: false } });
  });
  it('reads how the plan is turned: its own orientation, the UCS\'s, else true north up', () => {
    expect(planTurn({ orientation: 30, trueNorth: true }, null, 20)).toEqual({ angle: 30, byNorth: false });
    expect(planTurn({ orientation: 'ucs' }, 12, 20)).toEqual({ angle: 12, byNorth: false });
    expect(planTurn({ trueNorth: true }, null, 20)).toEqual({ angle: 20, byNorth: true });
    expect(planTurn(undefined, null, 20, true)).toEqual({ angle: 20, byNorth: true });
    expect(planTurn(undefined, null, 20)).toEqual({ angle: 0, byNorth: false });
  });
  it('goes between north up and as drawn by a double click', () => {
    expect(northToggle({ angle: 0, byNorth: false }, 20)).toBe(20);
    expect(northToggle({ angle: 20, byNorth: true }, 20)).toBe(0);
    expect(northToggle({ angle: 75, byNorth: false }, 20)).toBe(0);
  });
  it('has its grip on a plan, not on a sheet\'s paper', () => {
    useLocation.setState({ loc: { base: { northAngle: 20 } } as never });
    const g = northGrip(arrow('v1'), mark as never)!;
    expect(g.at).toEqual({ x: 5, y: 7 });
    expect(g.step!(g.constrain!(towards(91), false))).toEqual({ command: 'view.setOrientation', args: { id: 'v1', angle: 20 } });
    expect(g.guide!(g.constrain!(towards(91), false))!.label).toBe('True north up');
    expect(g.guide!(towards(70))!.label).toBe('40.0°');
    expect(northGrip(arrow('v1'), {})).toBeNull();
    expect(northGrip(arrow('paper:s1'), mark as never)).toBeNull();
  });
  it('is asked of the first arrow only while nothing has said true north', () => {
    expect(northKnown({})).toBe(false);
    expect(northKnown({ base: { elevation: 100 } } as never)).toBe(false);
    expect(northKnown({ base: { northAngle: 0 } } as never)).toBe(true);
    expect(northKnown({ survey: { easting: 1 } } as never)).toBe(true);
    expect(northKnown({ tie: { easting: 1 } } as never)).toBe(true);
    // Shown by two points, from the first towards north: up is 0, anticlockwise as the project keeps it.
    expect(northFrom(at, towards(90))).toBeCloseTo(0, 6);
    expect(northFrom(at, towards(110))).toBeCloseTo(20, 6);
    expect(northFrom(at, towards(-90))).toBeCloseTo(180, 6);
    expect(northFrom(at, at)).toBeNull();
  });
  it('has everything in its right-click menu, the plan\'s turn only on a plan', () => {
    useLocation.setState({ loc: { base: { northAngle: 20 } } as never });
    const on = northItems(arrow('v1'));
    expect(on.map((i) => i.label)).toEqual(['True north up', 'View as drawn', 'Rotate view…', 'Correct true north: show it with two clicks', 'Correct true north: type the angle…', 'Arrow size…']);
    expect(on.map((i) => !!i.checked)).toEqual([false, true, false, false, false, false]);
    expect(northItems(arrow('paper:s1')).map((i) => i.label)).toEqual(['Correct true north: type the angle…', 'Arrow size…']);
  });
});
