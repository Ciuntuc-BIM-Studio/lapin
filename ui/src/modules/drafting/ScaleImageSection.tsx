/** An image's or an imported PDF's properties: Scale to a known distance… (forum 143) and Align to points… (forum 676), the tool started on it. */

import type { NodeDto } from '../../engine/protocol';
import { useSession } from '../../engine/session';
import { scalableTrace, startScaleImage } from './scaleImage';
import { startAlignImage } from './alignImage';

export const scaleImageShows = (node: NodeDto): boolean => {
  const { nodes, relations } = useSession.getState();
  return scalableTrace(node.id, nodes, relations);
};

export function ScaleImageSection({ node }: { node: NodeDto }) {
  return (
    <div className="fields">
      <button type="button" className="btn" data-action="scale-image" disabled={!node.editable}
        title="Two points on it a known distance apart, then their true distance: it grows or shrinks about the first"
        onClick={() => startScaleImage(node.id)}>Scale to a known distance…</button>
      <button type="button" className="btn" data-action="align-image" disabled={!node.editable}
        title="A point on it, then where it goes; a second point, then where that goes: it is moved, turned and scaled to fit"
        onClick={() => startAlignImage(node.id)}>Align to points…</button>
    </div>
  );
}
