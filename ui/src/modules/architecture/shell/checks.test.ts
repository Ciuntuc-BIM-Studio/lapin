import { describe, expect, it } from 'vitest';
import { checkRoomName, checkText, checksCount, NEED_RELATIONS, needLine, needRows, needSentence, otherChecks, shownCheck } from './checks';
import type { ShellCheck, ShellRoom } from './read';

const room = (id: string, name: string, fn: string | null = null): ShellRoom => ({ id, kind: 'room', function: fn, name, target: null, area: 0, storeys: {} });
const ROOMS = [room('living', 'Living room', 'Living'), room('kitchen', 'Kitchen', 'Kitchen'), room('bed1', 'Bedroom 1', 'Bedroom')];
const check = (need: string, kind: string, ok: boolean, level = 'need', why = ''): ShellCheck => ({ need, kind, ok, why, level, spaces: [], storeys: [] });

describe('the checks panel (decision 3845)', () => {
  it('says a need as a sentence, the rooms by their names', () => {
    expect(needSentence('kitchen ~ living', ROOMS)).toBe('Kitchen next to Living room');
    expect(needSentence('kitchen ~ living: open', ROOMS)).toBe('Kitchen open to Living room');
    expect(needSentence('kitchen !~ bed1', ROOMS)).toBe('Kitchen apart from Bedroom 1');
    expect(needSentence('bed1 door hall', ROOMS)).toBe('Bedroom 1 has a door to hall');
    expect(needSentence('bed1 over living', ROOMS)).toBe('Bedroom 1 above Living room');
    expect(needSentence('living facade S,SE', ROOMS)).toBe('Living room faces S, SE');
    expect(needSentence('kitchen width 1.8', ROOMS)).toBe('Kitchen at least 1.80 m wide');
    expect(needSentence('living area 20..30', ROOMS)).toBe('Living room 20–30 m²');
    // A function names every room of it; outside stays a word.
    expect(needSentence('bedroom ~ outside', ROOMS)).toBe('Bedroom next to outside');
    // A line it cannot read stays as it is written.
    expect(needSentence('something odd', ROOMS)).toBe('something odd');
  });

  it('pairs each need line with its check, by its text, else in order', () => {
    const checks = [check('kitchen ~ living', 'adjacent', true), check('bed1 facade S', 'facade', false, 'need', 'faces N'), check('living 48 m²', 'target', false, 'target')];
    const rows = needRows(['kitchen~living', 'bed1 facade S'], checks);
    expect(rows.map((r) => [r.line, r.check?.ok])).toEqual([['kitchen~living', true], ['bed1 facade S', false]]);
    // A line the engine did not check (it could not read it): no check.
    expect(needRows(['nonsense'], [])[0]!.check).toBeNull();
    // The other checks: targets, stair, the indicative minimums only when missed.
    const more = [...checks, check('stair', 'stair', true, 'stair'), check('bed1 width', 'width', true, 'indicative'), check('bath width', 'width', false, 'indicative')];
    expect(otherChecks(more).map((c) => c.need)).toEqual(['living 48 m²', 'stair', 'bath width']);
    expect(checksCount(more)).toEqual({ ok: 2, bad: 3 });
  });

  it('writes a need line from the Add a need form, as the space layout reads it', () => {
    expect(NEED_RELATIONS.map((r) => r.id)).toEqual(['next', 'open', 'apart', 'door', 'over', 'facade']);
    expect(needLine('kitchen', 'next', 'living')).toBe('kitchen ~ living');
    expect(needLine('kitchen', 'open', 'living')).toBe('kitchen ~ living: open');
    expect(needLine('kitchen', 'apart', 'bed1')).toBe('kitchen !~ bed1');
    expect(needLine('bed1', 'door', 'hall')).toBe('bed1 door hall');
    expect(needLine('bed1', 'over', 'living')).toBe('bed1 over living');
    expect(needLine('living', 'facade', 'S')).toBe('living facade S');
    expect(needLine('', 'next', 'living')).toBeNull();
    expect(needLine('living', 'next', 'living')).toBeNull();
  });

  it('says the unassigned cells\' check without their ids (decision 3847)', () => {
    const c = { need: 'cells on Ground floor', kind: 'assigned', ok: false, why: '54.0 m² unassigned on Ground floor (2.A, k1.A, k1.k2).', level: 'shell', spaces: [], storeys: ['Ground floor'] };
    const s = shownCheck(c);
    expect(s.unnamed).toBe(true);
    expect(s.why).toBe('54.0 m² unassigned on Ground floor.');
    expect(shownCheck({ ...c, kind: 'area' }).why).toBe(c.why);
  });
});

describe('checks name the rooms by their display names', () => {
  const programme: ShellRoom[] = [room('living', 'Living room', 'Living'), room('kitchen', 'Kitchen', 'Kitchen'), room('circulation', 'Hall', 'Circulation'), room('c2', 'Passage', 'Circulation')];
  it('maps an id, else a function, to the name; the line keeps the engine\'s numbers', () => {
    expect(checkText({ need: 'living ≈ 48 m²', spaces: ['living'] }, programme)).toBe('Living room ≈ 48 m²');
    expect(checkText({ need: 'circulation ≈ 9 m²', spaces: ['circulation'] }, programme)).toBe('Hall ≈ 9 m²');
    expect(checkText({ need: 'kitchen width 1.8', spaces: ['kitchen'] }, programme)).toBe('Kitchen width ≥ 1.80 m');
    // No spaces on the check: the first word, found by id or function.
    expect(checkText({ need: 'living ≈ 48 m²', spaces: [] }, programme)).toBe('Living room ≈ 48 m²');
    expect(checkRoomName('Circulation', [room('x', 'Hall', 'Circulation'), room('y', 'Passage', 'Circulation')])).toBe('Hall / Passage');
    expect(checkRoomName('study', programme)).toBe('Study');
    expect(checkText({ need: 'stair', spaces: [] }, programme)).toBe('stair');
    expect(shownCheck({ ...check('living ≈ 48 m²', 'area', true, 'target'), spaces: ['living'] }, programme).text).toBe('Living room ≈ 48 m²');
  });
});
