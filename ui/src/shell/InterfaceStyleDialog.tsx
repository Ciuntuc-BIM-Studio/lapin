/**
 * The interface style (issue #112, app/interfaceStyle.ts): Beginner, Revit-like, AutoCAD-like or SketchUp-like, offered
 * once on the start screen of a new profile and again from File → Preferences → Interface style…. Shown once: it counts
 * as asked the moment it opens, so Skip, Escape or a click beside it all leave the interface as it is.
 */

import { useEffect, useState } from 'react';
import { Building2, GraduationCap, PenTool, Box } from 'lucide-react';
import { useUi } from '../app/store';
import { applyInterfaceStyle, INTERFACE_STYLES, smallWindow, styleOf } from '../app/interfaceStyle';
import { setPrefs, usePrefs, type InterfaceStyleId } from '../app/prefs';
import { Dialog } from './Dialog';

const ICONS: Record<InterfaceStyleId, typeof Building2> = { beginner: GraduationCap, revit: Building2, autocad: PenTool, sketchup: Box };

export function InterfaceStyleDialog() {
  const current = usePrefs((p) => p.interfaceStyle);
  const [pick, setPick] = useState<InterfaceStyleId>(current ?? 'beginner');
  useEffect(() => { if (!usePrefs.getState().styleAsked) setPrefs({ styleAsked: true }); }, []);
  const small = typeof window !== 'undefined' && smallWindow(window.innerWidth, window.innerHeight);
  // A small window starts with the Compact layout ticked (audit P28); it matters only where the style would be Comfortable.
  const [compact, setCompact] = useState(small);
  const offerCompact = small && styleOf(pick).preset === 'comfortable';
  const close = () => useUi.setState({ dialog: null });
  const use = () => { applyInterfaceStyle(pick, { compact: offerCompact && compact }); close(); };
  return (
    <Dialog title="Choose your interface style" onClose={close} className="interface-style-dialog" dataDialog="interface-style" testId="interface-style"
      footer={<>
        <button type="button" className="btn" data-action="style-skip" onClick={close}>Skip</button>
        <button type="button" className="btn primary" data-action="style-use" onClick={use}>Use this style</button>
      </>}>
      <p className="muted small">Pick the way of working closest to the programs you know. It sets the interface mode, the ribbon tabs, the letter shortcuts and the mouse; each stays changeable on its own, and File → Preferences → Interface style… brings this choice back. Skip keeps the interface as it is.</p>
      <div className="role-cards interface-styles" role="radiogroup" aria-label="Interface style">
        {INTERFACE_STYLES.map(({ id, title, note }) => {
          const Icon = ICONS[id];
          const on = pick === id;
          return (
            <button type="button" key={id} role="radio" aria-checked={on} data-style={id} className={`role-card${on ? ' on' : ''}`}
              onClick={() => setPick(id)} onDoubleClick={() => { applyInterfaceStyle(id, { compact: small && styleOf(id).preset === 'comfortable' && compact }); close(); }}>
              <span className="role-icon"><Icon size={17} strokeWidth={1.6} /></span>
              <span className="role-body">
                <span className="role-title">{title}</span>
                <span className="muted small">{note}</span>
              </span>
            </button>
          );
        })}
      </div>
      {offerCompact && (
        <label className="check-row interface-style-compact" data-testid="interface-style-compact">
          <input type="checkbox" checked={compact} onChange={(e) => setCompact(e.target.checked)} />
          <span>Use the Compact layout. Your window is small: Compact leaves more room for the drawing.</span>
        </label>
      )}
    </Dialog>
  );
}
