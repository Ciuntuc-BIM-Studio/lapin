/** The line at the foot of the screen, under an open settings dialog, saying where its values are kept (settingsScope.ts). */

import { scopeNote } from './settingsScope';

export function ScopeNote({ dialog }: { dialog: string | null }) {
  const text = scopeNote(dialog);
  if (!text) return null;
  return <div className="scope-note" role="note" data-testid="scope-note">{text}</div>;
}
