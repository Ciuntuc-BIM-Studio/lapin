import { describe, expect, it } from 'vitest';
import { LEADER_ENDS, LEADER_END_LABELS, TEXT_ANCHORS, TEXT_FORMATS, alignAttr, hasLeader, leaderEndAttr, alignOf, anchorAttrs, anchorOf, formatToggle, styleOptions } from './textProps';

const styles = [{ id: 'standard', name: 'Standard', height: 2.5 }, { id: 'text-1a2b3c4d', name: 'Title', height: 5 }];

describe("a drafted text's properties (forum topic 148)", () => {
  it('lists the text styles by name and chooses the text\'s by its id', () => {
    const o = styleOptions(styles, 'text-1a2b3c4d');
    expect(o.value).toBe('text-1a2b3c4d');
    expect(o.options.map((x) => x.label)).toEqual(['Standard (2.5 mm)', 'Title (5 mm)']);
  });

  it('finds a style typed by its name before, and keeps one the standards no longer have', () => {
    expect(styleOptions(styles, ' title ').value).toBe('text-1a2b3c4d');
    const gone = styleOptions(styles, 'Old');
    expect(gone.value).toBe('Old');
    expect(gone.options.at(-1)).toEqual({ id: 'Old', label: 'Old' });
    expect(styleOptions(styles, undefined).value).toBe('');
  });

  it('keeps left as no alignment, centre and right as themselves', () => {
    expect([alignAttr('left'), alignAttr('center'), alignAttr('right'), alignAttr('')]).toEqual([null, 'center', 'right', null]);
    expect([alignOf(undefined), alignOf('center'), alignOf('justify')]).toEqual(['left', 'center', 'left']);
  });
});

describe("a drafted text's box and formatting (GitHub issue 95)", () => {
  it('picks an anchor, the lines then following its column; picked again, it comes off', () => {
    expect(anchorAttrs(undefined, 'top-right')).toEqual({ anchor: 'top-right', align: null });
    expect(anchorAttrs('top-right', 'top-right')).toEqual({ anchor: null, align: null });
    expect(anchorAttrs('top-right', 'middle-center')).toEqual({ anchor: 'middle-center', align: null });
    expect([anchorOf('bottom-left'), anchorOf('nowhere'), anchorOf(undefined)]).toEqual(['bottom-left', null, null]);
    expect(TEXT_ANCHORS).toHaveLength(9);
  });

  it('toggles a format on, then back to its style', () => {
    expect(formatToggle({}, 'bold')).toEqual({ bold: true });
    expect(formatToggle({ underline: true }, 'underline')).toEqual({ underline: null });
    expect(TEXT_FORMATS.map((f) => f.key)).toEqual(['bold', 'italic', 'underline', 'overline', 'strike']);
  });
});

describe("a leader note's end (forum topic 560)", () => {
  it('offers the engine\'s five ends, the filled arrow first, each with a label', () => {
    expect([...LEADER_ENDS]).toEqual(['arrow', 'open', 'dot', 'tick', 'none']);
    for (const e of LEADER_ENDS) expect(LEADER_END_LABELS[e]).toBeTruthy();
  });

  it('keeps a note\'s own end, and empty (as its style) as none', () => {
    expect(leaderEndAttr('dot')).toBe('dot');
    expect(leaderEndAttr('none')).toBe('none');
    expect(leaderEndAttr('')).toBeNull();
    expect(leaderEndAttr('star')).toBeNull();
  });

  it('shows the choice on a text with a leader only', () => {
    expect(hasLeader({ leader: [[1, 1]] })).toBe(true);
    expect(hasLeader({ leader: [] })).toBe(false);
    expect(hasLeader({})).toBe(false);
  });
});
