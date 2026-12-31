/** The line at the foot of the screen, under an open settings dialog, saying where its values are kept (settingsScope.ts) and, for one Project settings lists, where else to find it. */

import { projectSettingsNote, scopeNote } from './settingsScope';

export function ScopeNote({ dialog }: { dialog: string | null }) {
  const text = scopeNote(dialog);
  const home = projectSettingsNote(dialog);
  if (!text && !home) return null;
  return <div data-overlay="scope-note" className="scope-note" role="note" data-testid="scope-note">{text && <span>{text}</span>}{text && home && ' '}{home && <span>{home}</span>}</div>;
}
