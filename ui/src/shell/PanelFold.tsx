/** The button on a side panel's header: fold it to its rail, or (shown over the view for a moment) keep it open. */

import { PanelLeftClose, PanelRightClose, Pin } from 'lucide-react';
import { togglePanel, usePanels } from '../app/panels';
import { bindingText, useBindings } from '../app/commands';

export function PanelFold({ side, at, overlay }: { side: 'browser' | 'props'; at?: 'left' | 'right'; overlay?: boolean }) {
  useBindings();
  const name = side === 'browser' ? 'project browser' : 'properties';
  const keys = bindingText(side === 'browser' ? 'app.toggleBrowser' : 'app.toggleProps').split(', ')[0];
  const panelSide = usePanels((p) => (side === 'browser' ? p.browserSide : p.propsSide));
  const where = at ?? panelSide;
  const k = keys ? ` (${keys})` : '';
  if (overlay) return (
    <button type="button" className="icon mini panel-fold" title={`Keep the ${name} open${k}`} aria-label={`Keep the ${name} open${k}`}
      onClick={() => { usePanels.setState({ overlay: null }); togglePanel(side); }}><Pin size={13} /></button>
  );
  return (
    <button type="button" className="icon mini panel-fold" title={`Fold the ${name}${k}`} aria-label={`Fold the ${name}${k}`} onClick={() => togglePanel(side)}>
      {where === 'left' ? <PanelLeftClose size={13} /> : <PanelRightClose size={13} />}
    </button>
  );
}
