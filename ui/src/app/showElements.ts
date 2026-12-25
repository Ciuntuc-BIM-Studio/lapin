import { useUi } from './store';
import { runCommand } from './commands';

/**
 * Elements selected and framed in the view: an engine refusal's focus (its "Show", audit P16b) and a "Why is it like this?"
 * line's (P18). A selection that changes clears the error box.
 */
export function showElements(ids: string[]): void {
  if (!ids.length) return;
  useUi.setState({ selected: [...ids], selection: ids[ids.length - 1] });
  setTimeout(() => runCommand('app.zoomSelection'), 0);
}
