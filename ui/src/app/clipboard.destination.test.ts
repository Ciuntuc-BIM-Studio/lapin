import { describe, expect, it } from 'vitest';
import { destinationName } from './clipboard';

describe('the paste hint names its destination (audit P20)', () => {
  const nodes = new Map([['v1', { name: "Drafting 'Foundation details'" }], ['s1', { name: 'Ground floor' }]]);
  it('is the view in front when it has a node, else the storey', () => {
    expect(destinationName('v1', 's1', nodes)).toBe("Drafting 'Foundation details'");
    expect(destinationName(null, 's1', nodes)).toBe('Ground floor');
    expect(destinationName('gone', 's1', nodes)).toBe('Ground floor');
    expect(destinationName(null, null, nodes)).toBeNull();
  });
});
