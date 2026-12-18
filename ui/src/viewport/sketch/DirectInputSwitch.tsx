/** The Direct input switch where drawing in 3D is shown (the work-plane chip, the direct tools' chip): decision 3800, docs/plan-unified-modelling.md §4.1. */

import { useDisplay } from '../../app/display';
import { switchDirectInput } from './directInput';

/** The button: pressed while Direct input is on. */
export function DirectInputButton({ on, onClick }: { on: boolean; onClick?: () => void }) {
  return (
    <button type="button" className={`toggle${on ? ' active' : ''}`} aria-pressed={on} data-directinput="switch"
      title="Direct input: SketchUp's inference and typed values on Line, Rectangle, Circle and Offset. Off: the command line's snaps and values alone. Kept for this computer."
      onClick={onClick}>Direct input</button>
  );
}

export function DirectInputSwitch({ view3d }: { view3d: boolean }) {
  const on = useDisplay((d) => (view3d ? d.directInput3d : d.directInput2d));
  return <DirectInputButton on={on} onClick={() => switchDirectInput(view3d ? '3d' : 'plan')} />;
}
