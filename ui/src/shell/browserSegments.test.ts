import { describe, expect, it } from 'vitest';
import { readSegment, segmentAfterKey, segmentOfKind, segmentShowsKind, segmentShowsSection, writeSegment, SEGMENTS } from './browserSegments';

const store = (v: string | null) => ({ getItem: () => v });

describe('browser segments', () => {
  it('files each drawing kind in one segment, an unknown kind in Other', () => {
    for (const k of ['plan', 'section', 'elevation', 'plane', '3d', 'profile']) expect(segmentOfKind(k)).toBe('views');
    expect(segmentOfKind('sheet')).toBe('layouts');
    expect(segmentOfKind('schedule')).toBe('layouts');
    expect(segmentOfKind('site')).toBe('model');
    expect(segmentOfKind('something-new')).toBe('other');
  });
  it('All shows everything of the tree but the Publish panel', () => {
    expect(segmentShowsKind('all', 'whatever')).toBe(true);
    for (const s of ['levels', 'site', 'sets', 'documents'] as const) expect(segmentShowsSection('all', s)).toBe(true);
    expect(segmentShowsSection('all', 'publish')).toBe(false);
  });
  it('shows each section in its own segment only', () => {
    expect(segmentShowsSection('model', 'levels')).toBe(true);
    expect(segmentShowsSection('model', 'site')).toBe(true);
    expect(segmentShowsSection('model', 'sets')).toBe(false);
    expect(segmentShowsSection('views', 'sets')).toBe(true);
    expect(segmentShowsSection('layouts', 'sets')).toBe(true);
    expect(segmentShowsSection('views', 'levels')).toBe(false);
    expect(segmentShowsSection('other', 'documents')).toBe(true);
    // The references (forum topic 270) are the Views'.
    expect(segmentShowsSection('views', 'references')).toBe(true);
    expect(segmentShowsSection('model', 'references')).toBe(false);
    expect(segmentShowsSection('publish', 'publish')).toBe(true);
    expect(segmentShowsSection('publish', 'documents')).toBe(false);
  });
  it('shows a kind where it belongs', () => {
    expect(segmentShowsKind('views', 'plan')).toBe(true);
    expect(segmentShowsKind('views', 'sheet')).toBe(false);
    expect(segmentShowsKind('layouts', 'schedule')).toBe(true);
  });
  it('reads the saved segment; a missing or unknown value is All', () => {
    expect(readSegment(store('layouts'))).toBe('layouts');
    expect(readSegment(store(null))).toBe('all');
    expect(readSegment(store('nope'))).toBe('all');
    expect(readSegment(null)).toBe('all');
    expect(readSegment({ getItem: () => { throw new Error('blocked'); } })).toBe('all');
  });
  it('writes it under its own key and survives a blocked store', () => {
    const got: string[] = [];
    writeSegment({ setItem: (k, v) => { got.push(k, v); } }, 'views');
    expect(got).toEqual(['lapin.browser.segment', 'views']);
    expect(() => writeSegment({ setItem: () => { throw new Error('full'); } }, 'views')).not.toThrow();
  });
  it('moves with the arrows, wrapping, and with Home and End', () => {
    expect(segmentAfterKey('all', 'ArrowRight')).toBe('model');
    expect(segmentAfterKey('all', 'ArrowLeft')).toBe('other');
    expect(segmentAfterKey('other', 'ArrowDown')).toBe('all');
    expect(segmentAfterKey('layouts', 'Home')).toBe('all');
    expect(segmentAfterKey('layouts', 'End')).toBe(SEGMENTS[SEGMENTS.length - 1]);
    expect(segmentAfterKey('layouts', 'a')).toBeNull();
  });
});
