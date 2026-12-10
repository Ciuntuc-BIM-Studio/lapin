import { describe, expect, it } from 'vitest';
import { emptySuggestions, exactMatch, foldTwins, mergeCandidates, rankSuggestions, tierOf, type Candidate } from './suggest';

const c = (key: string, label: string, aliases: string[], extra: Partial<Candidate> = {}): Candidate => ({ key, label, aliases, source: 'Test', run: () => undefined, ...extra });

const LIST: Candidate[] = [
  c('cad:LINE', 'Line', ['LINE', 'L'], { source: 'Draft · Draw' }),
  c('cad:PLINE', 'Polyline', ['PLINE', 'PL']),
  c('cad:CIRCLE', 'Circle', ['CIRCLE', 'C']),
  c('cmd:wall', 'Wall', ['WA'], { description: 'Draws a straight wall between two points', shortcut: 'WA' }),
  c('cmd:curtain', 'Curtain wall', ['CW'], { description: 'A grid of panels in a frame' }),
  c('cmd:slab', 'Floor', ['FL'], { description: 'A slab bounded by walls' }),
  c('cad:MOVE', 'Move', ['MOVE', 'M', 'MV'], { source: 'Architecture · Modify' }),
];

describe('ranking what is typed', () => {
  it('puts an exact alias first, ahead of names that merely start with it', () => {
    expect(rankSuggestions('l', LIST)[0].key).toBe('cad:LINE');
    expect(rankSuggestions('pl', LIST)[0].key).toBe('cad:PLINE');
    expect(rankSuggestions('WA', LIST)[0].key).toBe('cmd:wall');
  });
  it('ranks a name prefix over a name that only contains the word, and that over a description', () => {
    const r = rankSuggestions('wall', LIST).map((x) => x.key);
    expect(r).toEqual(['cmd:wall', 'cmd:curtain', 'cmd:slab']); // exact name; a word of the name; the description
    expect(tierOf(LIST[5], 'wall')).toBe(3);
    expect(tierOf(LIST[4], 'wall')).toBe(1);
    expect(tierOf(LIST[1], 'ine')).toBe(2);
  });
  it('finds a command by its description, its tab or its shortcut text', () => {
    expect(rankSuggestions('panels', LIST).map((x) => x.key)).toEqual(['cmd:curtain']);
    expect(rankSuggestions('modify', LIST).map((x) => x.key)).toEqual(['cad:MOVE']);
  });
  it('lets the recent commands win a tie, then the shorter name', () => {
    const tie = [c('a', 'Alpha move', ['AM']), c('b', 'Beta move', ['BM']), c('z', 'Zed move', ['ZM'])];
    expect(rankSuggestions('move', tie, ['z']).map((x) => x.key)).toEqual(['z', 'b', 'a']);
    expect(rankSuggestions('move', [c('long', 'Longer move', []), c('short', 'Mo move', [])]).map((x) => x.key)).toEqual(['short', 'long']);
  });
  it('lists nothing for an empty word and never the same command twice', () => {
    expect(rankSuggestions('', LIST)).toEqual([]);
    expect(rankSuggestions('   ', LIST)).toEqual([]);
    expect(rankSuggestions('l', [...LIST, LIST[0]]).filter((x) => x.key === 'cad:LINE')).toHaveLength(1);
  });
  it('is not case sensitive and keeps to the limit', () => {
    expect(rankSuggestions('LiNe', LIST)[0].key).toBe('cad:LINE');
    const many = Array.from({ length: 30 }, (_, i) => c(`k${i}`, `Thing ${i}`, []));
    expect(rankSuggestions('thing', many)).toHaveLength(8);
    expect(rankSuggestions('thing', many, [], 3)).toHaveLength(3);
  });
});

describe('merging the same command', () => {
  it('makes one candidate of a tool and its command-line twin, with every alias and the first description and shortcut', () => {
    const m = mergeCandidates([
      c('cad:MOVE', 'Move', ['MOVE', 'M'], { description: 'Moves things', shortcut: 'MV' }),
      c('cad:MOVE', 'Move', ['mv', 'M'], { shortcut: 'Ctrl+D' }),
    ]);
    expect(m).toHaveLength(1);
    expect(m[0].aliases).toEqual(['MOVE', 'M', 'MV']);
    expect(m[0].description).toBe('Moves things');
    expect(m[0].shortcut).toBe('MV');
  });
});

describe('an empty line', () => {
  it('lists the recent commands first (those still known), then the selection’s, with no repeats', () => {
    const sel = [c('sel:Group', 'Create group', []), LIST[6]];
    const r = emptySuggestions(LIST, ['cmd:wall', 'gone', 'cad:LINE'], sel).map((x) => x.key);
    expect(r).toEqual(['cmd:wall', 'cad:LINE', 'sel:Group', 'cad:MOVE']);
  });
  it('is empty with no history and no selection, and keeps to the limit', () => {
    expect(emptySuggestions(LIST, [])).toEqual([]);
    expect(emptySuggestions(LIST, LIST.map((x) => x.key), [], 3)).toHaveLength(3);
  });
});

describe('exactMatch', () => {
  it('finds the command a word is exactly an alias of, and nothing for a part of one', () => {
    expect(exactMatch('pl', LIST)?.key).toBe('cad:PLINE');
    expect(exactMatch('PLIN', LIST)).toBeNull();
    expect(exactMatch('', LIST)).toBeNull();
  });
});

describe('the same command under two names', () => {
  const t = (key: string, label: string, source: string, aliases: string[] = []) => c(key, label, aliases, { source });
  it('is one row: the command line\'s word goes into the tool of its name', () => {
    const out = foldTwins([t('cmd:studio.coincident', 'Coincident', 'Studio · Constraints', ['CNC']), t('cad:CNCOINCIDENT', 'Coincident', 'Command line', ['CNCOINCIDENT'])], ['Command line', 'Other']);
    expect(out).toHaveLength(1);
    expect(out[0].aliases).toEqual(['CNC', 'CNCOINCIDENT']);
    expect(out[0].source).toBe('Studio · Constraints');
  });
  it('keeps both when the name is ambiguous, and folds two of no tab into one', () => {
    const two = foldTwins([t('cmd:a.fillet', 'Fillet', 'Architecture · Joins'), t('cmd:s.fillet', 'Fillet', 'Studio · Sketch'), t('cad:FILLET2', 'Fillet', 'Command line')], ['Command line', 'Other']);
    expect(two).toHaveLength(3);
    const none = foldTwins([t('cmd:cad.dimArc', 'Arc length', 'Other'), t('cad:DIMARC', 'Arc length', 'Command line', ['DIMARC'])], ['Command line', 'Other']);
    expect(none.map((x) => x.key)).toEqual(['cmd:cad.dimArc']);
    expect(none[0].aliases).toContain('DIMARC');
  });
});
