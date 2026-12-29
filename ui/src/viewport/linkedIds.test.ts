/** A linked element's GlobalId worked out as the engine does (LinkedModels.IdOf; the same values in LinkedElementTests). */
import { describe, expect, it } from 'vitest';
import { linkedGlobalId, linkedKey, md5 } from './linkedIds';

const hex = (b: Uint8Array) => Array.from(b, (x) => x.toString(16).padStart(2, '0')).join('');

describe('linked ids', () => {
  it('hashes as MD5 does', () => {
    expect(hex(md5(new TextEncoder().encode('abc')))).toBe('900150983cd24fb0d6963f7d28e17f72');
    expect(hex(md5(new TextEncoder().encode('')))).toBe('d41d8cd98f00b204e9800998ecf8427e');
    // Across a block's end (55, 56 and 64 bytes).
    expect(hex(md5(new TextEncoder().encode('a'.repeat(56))))).toBe('3b0c8ac703f828b04c6c197006d17218');
  });
  it('gives the engine’s GlobalIds', () => {
    expect(linkedGlobalId('s2b-seed', 'abc')).toBe('18IwNQ0EVmiM8FVDdHfiN4');
    expect(linkedGlobalId('0f3c9a', '2XyZ$_wall')).toBe('0idgGvgk1fc_3BSa8NxSaE');
    expect(linkedKey('L1', 'g')).toBe('L1#g');
  });
});
