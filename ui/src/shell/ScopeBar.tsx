/** The edit scope's bar over the view: what is being edited, and Done (Esc, with no tool or command running, does the same). The 3D is faded outside the scope. */

import { useEffect } from 'react';
import { useUi } from '../app/store';
import { useSession } from '../engine/session';
import { halftoneOf, scopeOpacity } from '../app/halftone';
import { setLooks, type Look } from '../platform/looks';
import { exitScope, useScope } from '../platform/scope';
import { useCad } from '../viewport/cad/session';
import { Docked } from './OverlayDock';

export function ScopeBar() {
  const scope = useScope((s) => s.scope);
  const nodes = useSession((s) => s.nodes);
  useEffect(() => {
    const looks: Record<string, Look> = {};
    // As faded as the project's halftone says (Manage → Object styles; 18 % by default: forum topic 392).
    const opacity = scopeOpacity(halftoneOf(nodes));
    if (scope) for (const n of nodes.values()) if (!scope.includes(n)) looks[n.id] = { opacity };
    setLooks('scope', looks);
  }, [scope, nodes]);
  useEffect(() => {
    if (!scope) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== 'Escape' || (e.target as HTMLElement)?.closest('input, select, textarea, [contenteditable="true"]')) return;
      if (useUi.getState().tool || useUi.getState().dialog || useCad.getState().step) return;
      if (scope.holdsEsc?.()) return;
      void exitScope();
    };
    // Read before the views' own Esc (capture), so an Esc that stops a tool does not also leave the scope.
    window.addEventListener('keydown', onKey, true);
    return () => window.removeEventListener('keydown', onKey, true);
  }, [scope]);
  if (!scope) return null;
  if (scope.head) return <Docked at="tc" order={1}><scope.head /></Docked>;
  return (
    <Docked at="tc" order={1}>
    <div className="scope-bar" data-overlay="scope-bar" role="status">
      {/* Each word its own text, so the interface's language takes it; capitals by the style. */}
      <span className="scope-what"><span>Editing</span>{scope.kind && <><span>{scope.kind}</span><span>·</span></>}<span data-no-i18n>{scope.label}</span></span>
      {scope.bar && <scope.bar />}
      <button type="button" onClick={() => void exitScope()} title="Leave the edit mode (Esc)">Done</button>
    </div>
    </Docked>
  );
}
