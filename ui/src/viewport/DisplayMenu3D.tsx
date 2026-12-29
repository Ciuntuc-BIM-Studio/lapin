/**
 * The 3D view's one Display menu (forum topic 551), beside the state card: the visual style, X-ray and fog, and the way into
 * Display quality, the sky and landscape and the sun, which the ribbon splits over two groups. The ribbon's own buttons stay.
 */

import { Eye, Move3d } from 'lucide-react';
import { cycleGizmoMode, useDisplay } from '../app/display';
import { gizmoNotice } from './gizmoModel';
import { notify, useUi } from '../app/store';
import { xraySwitched, xrayNotice } from '../app/visualStyle';
import { openContextMenu } from '../shell/ContextMenu';
import { useRenderProfile } from './render3d';
import { displayMenuItems } from './viewMenus';
import { Docked } from '../shell/OverlayDock';

export function DisplayMenu3D() {
  const gizmo = useDisplay((d) => d.gizmoMode);
  return (
    <Docked at="tl" order={2}>
      <div className="view3d-bar">
        <button type="button" className="chip view-display" data-testid="view3d-display" aria-haspopup="menu"
          title="Display: visual style, X-ray, fog, display quality, sky and landscape, the sun"
          onClick={(e) => {
            const r = e.currentTarget.getBoundingClientRect();
            const ui = useUi.getState();
            openContextMenu(r.left, r.bottom + 4, displayMenuItems(
              { visualStyle: ui.visualStyle, fog: ui.fog, profile: useRenderProfile.getState().profile },
              {
                setStyle: (style) => useUi.setState({ visualStyle: style }),
                toggleXray: () => {
                  const next = xraySwitched(useUi.getState().visualStyle);
                  useUi.setState({ visualStyle: next });
                  notify(xrayNotice(next));
                },
                toggleFog: () => useUi.setState((s) => ({ fog: !s.fog })),
                open: (dialog) => useUi.setState({ dialog }),
              }));
          }}><Eye size={14} /><span>Display</span></button>
        {/* The gizmo's mode (docs/plan-gizmo-universal.md): off, in Studio, always; a click is the next one. */}
        <button type="button" className="chip view-gizmo" data-testid="view3d-gizmo" data-mode={gizmo} title={gizmoNotice(gizmo)} aria-label={gizmoNotice(gizmo)}
          onClick={cycleGizmoMode}><Move3d size={14} /><span>{gizmo === 'off' ? 'Gizmo: off' : gizmo === 'studio' ? 'Gizmo: in Studio' : 'Gizmo: always'}</span></button>
      </div>
    </Docked>
  );
}
