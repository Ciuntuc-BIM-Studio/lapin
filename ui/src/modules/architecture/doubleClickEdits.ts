/**
 * A double click on an architecture element opens what it is edited in (forum topic 383, decision 1167; the rule in
 * viewport/doubleClickEdit.ts): a roof's or a balcony's configurator, a stair's sketch (when it is drawn by one) or else its type,
 * a curtain wall's panels and doors, a door's or a window's type, a straight wall's profile (forum topic 487, decision 3101). A floor's, a ceiling's, an opening's or a drawn room's outline
 * is Studio's (its sketch). Preferences → Mouse turns them off.
 */

import { useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { doubleClickHandlers } from '../../platform/scope';
import { doubleClickEditsOn } from '../../viewport/doubleClickEdit';
import { editTypeItems } from '../../shell/selectionMenu';
import { editStairSketch, sketchStairs } from './stairSketchBoard';
import { doubleClickAction } from './doubleClickAction';
import { openWallProfile } from './wallProfileBoard';

export function registerDoubleClickEdits(): void {
  doubleClickHandlers.add((id) => {
    if (!id || useUi.getState().tool || !doubleClickEditsOn()) return false;
    const n = useSession.getState().nodes.get(id);
    const act = doubleClickAction(n, sketchStairs());
    if (!act || !n) return false;
    switch (act) {
      case 'roof': useUi.setState({ dialog: 'roof', roofId: n.id, selected: [n.id], selection: n.id }); return true;
      case 'balcony': useUi.setState({ dialog: 'balcony', balconyId: n.id, selected: [n.id], selection: n.id }); return true;
      case 'curtainCells': useUi.setState({ dialog: 'curtainCells', selected: [n.id], selection: n.id }); return true;
      case 'stairSketch': void editStairSketch(n.id); return true;
      case 'wallProfile': void openWallProfile(n.id); return true;
      case 'type': {
        // Its type's dialog, on its type (Edit type… of the right-click menu).
        useUi.setState({ selected: [n.id], selection: n.id });
        const item = editTypeItems()[0];
        if (!item) return false;
        item.onSelect();
        return true;
      }
    }
    return false;
  });
}
