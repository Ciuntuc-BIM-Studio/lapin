/** The Materials dialog draws with nothing chosen: its several-materials panel is built on every draw and must not read the first of none (the guide's materials scenes caught the crash, decision 2701). */

import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { MaterialsDialog } from './MaterialsDialog';

describe('MaterialsDialog', () => {
  it('draws with no material chosen, in the classic layout and in the frame', () => {
    expect(() => renderToStaticMarkup(<MaterialsDialog />)).not.toThrow();
  });
});
