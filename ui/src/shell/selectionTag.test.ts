import { describe, expect, it } from 'vitest';
import { selectionTag } from './selectionTag';

describe('the selection toolbar\'s tag (forum topic 661)', () => {
  it('names the class of one element, and of several alike with their count', () => {
    expect(selectionTag(['Wall'])).toEqual({ kind: 'one', count: 1, labels: ['Wall'] });
    expect(selectionTag(['Door', 'Door'])).toEqual({ kind: 'same', count: 2, labels: ['Door'] });
  });
  it('counts a mixed selection instead of naming the first one\'s class: a wall and a door are 2 elements', () => {
    expect(selectionTag(['Wall', 'Door'])).toEqual({ kind: 'mixed', count: 2, labels: ['Wall', 'Door'] });
    expect(selectionTag(['Wall', 'Door', 'Wall']).labels).toEqual(['Wall', 'Door']);
  });
});
