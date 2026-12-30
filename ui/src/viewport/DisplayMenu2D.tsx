/**
 * The Display menu of a plan, a section or an elevation (docs/plan-ui-consistency.md, U5; forum topic 551): the 3D view's Display
 * button at the same place (top left, beside the state card), over the Graphics tools of the ribbon.
 */

import { Eye } from 'lucide-react';
import { useUi } from '../app/store';
import { openContextMenu } from '../shell/ContextMenu';
import { Docked } from '../shell/OverlayDock';
import { display2dItems } from './viewMenus';

export function DisplayMenu2D({ plan }: { plan: boolean }) {
  return (
    <Docked at="tl" order={2}>
      <div className="view3d-bar">
        <button type="button" className="chip view-display" data-testid="view2d-display" aria-haspopup="menu"
          title="Display: what the view draws, its range and settings, the object styles"
          onClick={(e) => {
            const r = e.currentTarget.getBoundingClientRect();
            openContextMenu(r.left, r.bottom + 4, display2dItems({ plan }, (dialog) => useUi.setState({ dialog })));
          }}><Eye size={14} /><span>Display</span></button>
      </div>
    </Docked>
  );
}
