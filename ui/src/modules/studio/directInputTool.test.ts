/** Studio → Sketch: Direct input is one button beside the four drawing buttons, which keep their ids and shortcuts (decision 3800, stage U3). */

import { describe, expect, it } from 'vitest';
import { allTools } from '../../platform/modules';
import { setDisplay } from '../../app/display';
import { useUi } from '../../app/store';

const tools = () => allTools();

describe('Studio → Sketch', () => {
  it('has the Direct input button, lit as the view in front has the switch', () => {
    const tool = tools().find((t) => t.id === 'studio.directInput');
    expect(tool?.label).toBe('Direct input');
    useUi.setState({ view: '3d' });
    setDisplay({ directInput3d: true, directInput2d: false });
    expect(tool?.lit?.()).toBe(true);
    useUi.setState({ view: 'plan' });
    expect(tool?.lit?.()).toBe(false);
    setDisplay({ directInput2d: true });
    expect(tool?.lit?.()).toBe(true);
  });

  it('keeps the ids and shortcuts of Line, Rectangle, Circle and Offset, each starting the command of its word', () => {
    const ids = Object.fromEntries(tools().filter((t) => t.id.startsWith('studio.sketch.')).map((t) => [t.id, t.shortcut]));
    expect(ids).toMatchObject({ 'studio.sketch.line': 'KL', 'studio.sketch.rect': 'KR', 'studio.sketch.circle': 'KC', 'studio.sketch.offset': 'KO' });
  });
});
