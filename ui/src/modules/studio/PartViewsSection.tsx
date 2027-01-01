/**
 * The part's views in the Parts editor window's browser (docs/plan-parts-editor-window.md §4.2, stage P2): the views of Revit's family
 * templates made by the part document when it opens, Ref. Level (the plan of its level), Front, Right, Back and Left (elevations on
 * the part's own origin) and {3D}, each opened with a click. The part's reference planes are drawn in each, dashed and named, with the
 * dimensions labelled by parameters. Shown only in a part's window: a project's views are its browser's.
 */

import { Box, Eye, Square } from 'lucide-react';
import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import { isPartWindow } from './parts/partWindow';

/** The elevations a part document makes, in the order the browser lists them (PartDocuments.Elevations). */
export const PART_ELEVATIONS = ['Front', 'Right', 'Back', 'Left'];

export function PartViewsSection() {
  const nodes = useSession((s) => s.nodes);
  const view = useUi((s) => s.view);
  const drawingViewId = useUi((s) => s.drawingViewId);
  if (!isPartWindow()) return null;
  const storey = [...nodes.values()].find((n) => n.type === 'IfcBuildingStorey');
  const elevations = PART_ELEVATIONS.map((name) => [...nodes.values()].find((n) => n.type === 'LapinView' && n.props.kind === 'elevation' && n.name === name)).filter((n) => n != null);
  return (
    <div className="part-section" data-testid="part-views">
      <div className="part-title">Views</div>
      <ul className="part-list">
        {storey && (
          <li className={view === 'plan' ? 'on' : ''}>
            <button type="button" className="link" data-part-view="plan" onClick={() => useUi.setState({ view: 'plan', storeyId: storey.id, planViewId: null })}><Square size={12} /><span data-no-i18n>{storey.name}</span></button>
          </li>
        )}
        {elevations.map((v) => (
          <li key={v!.id} className={view === 'drawing' && drawingViewId === v!.id ? 'on' : ''}>
            <button type="button" className="link" data-part-view={v!.name} onClick={() => useUi.setState({ view: 'drawing', drawingViewId: v!.id })}><Eye size={12} /><span data-no-i18n>{v!.name}</span></button>
          </li>
        ))}
        <li className={view === '3d' ? 'on' : ''}>
          <button type="button" className="link" data-part-view="3d" onClick={() => useUi.setState({ view: '3d' })}><Box size={12} /><span data-no-i18n>{'{3D}'}</span></button>
        </li>
      </ul>
    </div>
  );
}
