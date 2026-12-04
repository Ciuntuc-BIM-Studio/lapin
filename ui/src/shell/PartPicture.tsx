/** A small drawing of a part (an isometric wireframe from the engine's preview) for the Library's cards: lines in a box, drawn in the ink. */

import { Boxes } from 'lucide-react';
import type { LibraryPicture } from '../platform/libraries';

/** The picture, or the part icon while it has none (not drawn yet, or the part builds to nothing). */
export function PartPicture({ picture, size = 56 }: { picture: LibraryPicture | null | undefined; size?: number }) {
  if (!picture || !picture.lines.length) return <span className="part-picture empty" aria-hidden><Boxes size={Math.round(size / 2)} strokeWidth={1.3} /></span>;
  const height = Math.round((size * picture.height) / picture.width);
  return (
    <svg className="part-picture" width={size} height={height} viewBox={`0 0 ${picture.width} ${picture.height}`} role="img" aria-hidden data-testid="part-picture">
      {picture.lines.map((l, i) => <line key={i} x1={l[0]} y1={l[1]} x2={l[2]} y2={l[3]} />)}
    </svg>
  );
}
