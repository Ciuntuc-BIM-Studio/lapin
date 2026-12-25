import { beforeEach, describe, expect, it, vi } from 'vitest';

const sent: [string, unknown][] = [];
const yes = { v: true };
vi.mock('../../engine/session', async (orig) => ({ ...(await orig<typeof import('../../engine/session')>()), execute: async (c: string, a: unknown) => { sent.push([c, a]); return { numbered: 3 }; } }));
vi.mock('../../shell/prompts', async (orig) => ({ ...(await orig<typeof import('../../shell/prompts')>()), confirmAction: async () => yes.v }));

import type { NodeDto } from '../../engine/protocol';
import { heldOf, heldSize, isSeparateLink } from './LinksDialog';
import { renumberMaterialKeys } from './renumberKeys';

describe('Manage → Links: the models held apart (link.models)', () => {
  it('finds the held model a link shows, and says its size', () => {
    const held = [{ hash: 'h', file: 'a.lapin', links: ['l1', 'l2'], elements: 40, storeys: 2, bytes: 3 * 1024 * 1024 }];
    expect(heldOf(held, 'l2')?.elements).toBe(40);
    expect(heldOf(held, 'l3')).toBeNull();
    expect(heldSize(3 * 1024 * 1024)).toBe('3.0 MB');
    expect(heldSize(2048)).toBe('2 kB');
    expect(isSeparateLink({ props: { options: { separate: true } } } as unknown as NodeDto)).toBe(true);
    expect(isSeparateLink({ props: {} } as unknown as NodeDto)).toBe(false);
  });
});

describe('Drafting standards → Renumber keys (material.renumberKeys)', () => {
  beforeEach(() => { sent.length = 0; });
  it('renumbers once asked, and does nothing when the question is declined', async () => {
    yes.v = false;
    await renumberMaterialKeys();
    expect(sent).toEqual([]);
    yes.v = true;
    await renumberMaterialKeys();
    expect(sent).toEqual([['material.renumberKeys', {}]]);
  });
});
