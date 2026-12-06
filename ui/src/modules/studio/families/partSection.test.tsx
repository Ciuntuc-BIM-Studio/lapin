import { describe, expect, it, vi } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import type { NodeDto } from '../../../engine/protocol';

vi.mock('./familyApi', async (orig) => ({
  ...(await orig<typeof import('./familyApi')>()),
  useFamilies: () => ({ families: [{ id: 't1', name: 'Cabinet carcass', def: { ifcClass: 'IfcFurnishingElement', params: [], bodies: [] }, uses: 1 }], loaded: true }),
}));

import { useSession } from '../../../engine/session';
import { PartSection } from './FamilyTools';
import { PublishedParamsSection } from '../PartParams';

const part = { id: 'p1', type: 'IfcBuildingElementProxy', name: 'Cabinet carcass', parentId: null, px: 0, py: 0, props: { operation: 'part' }, editable: true } as unknown as NodeDto;

/** The way into the Parts editor (the film findings of 06.12.2026): in the Part section at the head, not inside Parameters, which may be folded away. */
describe('a placed part\'s Properties', () => {
  it('has the Parts editor button in its Part section and not in Parameters', () => {
    useSession.setState({ relations: new Map([['r1', { id: 'r1', class: 'IfcRelDefinesByType', relating: 't1', related: ['p1'] }]]) });
    const head = renderToStaticMarkup(<PartSection node={part} />);
    expect(head).toContain('data-field="edit-part-link"');
    expect(renderToStaticMarkup(<PublishedParamsSection node={part} />)).not.toContain('edit-part-link');
  });
});
