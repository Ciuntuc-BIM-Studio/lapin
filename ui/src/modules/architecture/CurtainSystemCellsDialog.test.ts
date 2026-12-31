import { describe, expect, it } from 'vitest';
import { chosenKeys, type SystemPiece } from './CurtainSystemCellsDialog';

const piece = (role: string, key: string, cell?: string): SystemPiece => ({ role, key, cell, own: false, points: [] });

describe("a curtain system's panels and members chosen in plan", () => {
  const pieces = [piece('panel', 'panel:1:1', 'panel:1:1'), piece('panel', 'panel:1:2/0', 'panel:1:2'), piece('panel', 'panel:1:2/1', 'panel:1:2'), piece('mullion', 'mullion:1'), piece('edge', 'edge:0'), piece('post', 'post:0')];

  it('sends a panel by its cell, its stretches once, and members by their own keys', () => {
    const sel = new Set(['panel:1:2/0', 'panel:1:2/1', 'mullion:1', 'edge:0']);
    expect(chosenKeys(pieces, sel, 'panel')).toEqual(['panel:1:2']);
    expect(chosenKeys(pieces, sel, 'member')).toEqual(['mullion:1', 'edge:0']);
    expect(chosenKeys(pieces, new Set(['panel:1:1']), 'member')).toEqual([]);
  });
});
