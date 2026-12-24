/**
 * The first steps (audit P9): over an empty plan, one strip of the five things a new user does first, each button arming its
 * tool ("Draw a wall · Place a door · Add dimensions · Make a section · Put views on a sheet"). The reports kept asking the same
 * basics (how to make a ceiling, a grid, move a drawn rectangle); an empty canvas said nothing about where to begin. It stands in
 * the view's top dock (shell/OverlayDock.tsx), is dismissed with its ×, and is never shown again once a wall exists or it was
 * dismissed (Preferences' `firstStepsDone`; a profile kept from before it existed never sees it). Not shown while a tool runs.
 * The guide's scenes and the performance scripts start from fresh profiles in an automated browser: it stays away there unless
 * a scene asks for it (`showFirstSteps(true)`).
 */

import { useEffect, useSyncExternalStore } from 'react';
import { X } from 'lucide-react';
import { firstSteps } from '../app/onboarding';
import { setPrefs, usePrefs } from '../app/prefs';
import { useSession } from '../engine/session';
import { useUi } from '../app/store';
import { activate, findTool } from '../platform/modules';
import { Docked } from './OverlayDock';

let forced: boolean | null = null;
const subs = new Set<() => void>();
/** For the guide's scenes: true shows the strip in an automated browser too, false hides it, null is the default. */
export function showFirstSteps(on: boolean | null): void { forced = on; subs.forEach((f) => f()); }
const automated = (): boolean => typeof navigator !== 'undefined' && navigator.webdriver === true;
const allowed = (): boolean => forced ?? !automated();

export function FirstSteps() {
  const done = usePrefs((p) => p.firstStepsDone);
  const ok = useSyncExternalStore((f) => { subs.add(f); return () => { subs.delete(f); }; }, allowed, () => false);
  const walls = useSession((s) => { let n = 0; for (const x of s.nodes.values()) if (x.type === 'IfcWall') n++; return n; });
  const tool = useUi((s) => s.tool);
  const connected = useSession((s) => s.connected);
  // The first wall ends it for good, whatever view it was drawn in.
  useEffect(() => { if (walls > 0 && !done && connected) setPrefs({ firstStepsDone: true }); }, [walls, done, connected]);
  if (done || !ok || !connected || walls > 0 || tool) return null;
  const steps = firstSteps().filter((s) => findTool(s.toolId));
  if (steps.length === 0) return null;
  return (
    <Docked at="tc" order={9}>
      <div className="first-steps" data-overlay="first-steps" data-testid="first-steps" role="group" aria-label="First steps">
        <span className="first-steps-title">Start with</span>
        {steps.map((s) => (
          <button type="button" key={s.id} className="first-step" data-step={s.id} title={s.shortcut ? `${s.label} (${s.shortcut})` : s.label} onClick={() => { const def = findTool(s.toolId); if (def) activate(def); }}>
            <span>{s.label}</span>
          </button>
        ))}
        <button type="button" className="icon mini" data-testid="first-steps-close" title="Hide these suggestions" aria-label="Hide these suggestions" onClick={() => setPrefs({ firstStepsDone: true })}><X size={13} /></button>
      </div>
    </Docked>
  );
}
