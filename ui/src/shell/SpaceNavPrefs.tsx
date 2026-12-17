/**
 * Preferences → Mouse → 3D mouse (docs/plan-3d-mouse.md S1): connect a SpaceMouse through WebHID, its speed, each axis
 * turned round, one axis at a time, the axes as the device sends them now (to see which way each one counts), and what
 * each of its buttons does: press one to find it, then choose a view action or any command.
 */

import { useEffect, useMemo, useState } from 'react';
import { commands } from '../app/commands';
import {
  AXIS_NAMES, connectSpaceNav, DEFAULT_BUTTONS, disconnectSpaceNav, pressed, setSpaceNavSettings, SPEEDS, useSpaceNav,
} from '../viewport/spaceNav';
import { SPACE_ACTIONS } from '../viewport/spaceNavButtons';
import { t } from '../i18n';

function LiveAxes() {
  const axes = useSpaceNav((s) => s.axes);
  const buttons = useSpaceNav((s) => s.buttons);
  return (
    <p className="muted small" data-no-i18n data-field="prefs-space-live">
      {AXIS_NAMES.map((n, i) => `${n} ${axes[i] >= 0 ? '+' : ''}${axes[i].toFixed(2)}`).join('   ')}
      {`   ${buttons.map((b) => `●${b + 1}`).join(' ')}`}
    </p>
  );
}

/** The choices for a button: nothing, the view actions, then the commands by their category. */
function ActionOptions() {
  const groups = useMemo(() => {
    const by = new Map<string, { id: string; label: string }[]>();
    for (const c of commands()) {
      const list = by.get(c.category) ?? [];
      if (!list.some((x) => x.id === c.id)) list.push({ id: c.id, label: c.label });
      by.set(c.category, list);
    }
    return [...by.entries()];
  }, []);
  return (
    <>
      <option value="">(nothing)</option>
      <optgroup label={t('3D mouse: view')}>
        {SPACE_ACTIONS.map((a) => <option key={a.id} value={a.id}>{a.label}</option>)}
      </optgroup>
      {groups.map(([cat, list]) => (
        <optgroup key={cat} label={t(cat)}>
          {list.map((c) => <option key={c.id} value={c.id}>{c.label}</option>)}
        </optgroup>
      ))}
    </>
  );
}

function ButtonMap() {
  const settings = useSpaceNav((s) => s.settings);
  const seen = useSpaceNav((s) => s.seenButtons);
  const held = useSpaceNav((s) => s.buttons);
  const [learning, setLearning] = useState(false);
  const [found, setFound] = useState<number | null>(null);

  // Learning: the next button pressed is the one to give an action (it does nothing else meanwhile, spaceNavButtons.ts).
  useEffect(() => {
    if (!learning) return;
    let before = useSpaceNav.getState().buttons;
    return useSpaceNav.subscribe((st) => {
      const down = pressed(before, st.buttons);
      before = st.buttons;
      if (!down.length) return;
      const b = down[0];
      setFound(b);
      setLearning(false);
      if (settings.buttons[b] === undefined) setSpaceNavSettings({ buttons: { ...useSpaceNav.getState().settings.buttons, [b]: '' } });
    });
  }, [learning, settings.buttons]);

  const listed = [...new Set([...seen, ...Object.keys(settings.buttons).map(Number)])].sort((a, b) => a - b);
  const set = (b: number, id: string) => setSpaceNavSettings({ buttons: { ...settings.buttons, [b]: id } });

  return (
    <div {...(learning ? { 'data-space-learning': '' } : {})}>
      <h4 data-pref="space-mouse-buttons">3D mouse buttons</h4>
      <div className="row small">
        <button type="button" data-field="prefs-space-learn" onClick={() => { setFound(null); setLearning(!learning); }}>
          {learning ? 'Cancel' : 'Assign a button…'}
        </button>
        {learning && <span className="muted">Press a button on the 3D mouse.</span>}
        <button type="button" data-field="prefs-space-buttons-reset" onClick={() => setSpaceNavSettings({ buttons: { ...DEFAULT_BUTTONS } })}>Reset the buttons</button>
      </div>
      {listed.map((b) => (
        <label key={b} className="row small" data-field={`prefs-space-button-${b + 1}`}
          style={found === b || held.includes(b) ? { fontWeight: 600 } : undefined}>
          <span style={{ minWidth: '5.5em' }}>Button <span data-no-i18n>{b + 1}</span></span>
          <select value={settings.buttons[b] ?? ''} onChange={(e) => set(b, e.target.value)}>
            <ActionOptions />
          </select>
        </label>
      ))}
      <p className="muted small">A button shows here once it has been pressed. Some buttons may be kept by the 3Dconnexion driver (its menu, for one): give them nothing in the driver's settings for Chrome, or quit the driver, and Lapin sees them.</p>
    </div>
  );
}

export function SpaceNavPrefs() {
  const status = useSpaceNav((s) => s.status);
  const device = useSpaceNav((s) => s.device);
  const error = useSpaceNav((s) => s.error);
  const settings = useSpaceNav((s) => s.settings);
  return (
    <>
      <h4 data-pref="space-mouse">3D mouse</h4>
      {status === 'unsupported' ? (
        <p className="muted small">This browser cannot read a 3D mouse. Open Lapin in Chrome or Edge.</p>
      ) : (
        <>
          <div className="row small">
            {status === 'connected'
              ? <><span data-no-i18n>{device}</span><button type="button" data-field="prefs-space-disconnect" onClick={() => void disconnectSpaceNav()}>Disconnect</button></>
              : <button type="button" data-field="prefs-space-connect" onClick={() => void connectSpaceNav()}>Connect a 3D mouse…</button>}
          </div>
          {status === 'error' && <p className="muted small" data-no-i18n>{error}</p>}
          <label className="row small">Speed <select value={settings.speed} data-field="prefs-space-speed" aria-label="3D mouse speed" onChange={(e) => setSpaceNavSettings({ speed: Number(e.target.value) })}>
            {SPEEDS.map((s) => <option key={s} value={s} data-no-i18n>{`${s}×`}</option>)}
          </select></label>
          <div className="row small">
            Turn round:
            {AXIS_NAMES.map((n, i) => (
              <label key={n} className="row small"><input type="checkbox" data-field={`prefs-space-invert-${n}`} checked={settings.invert[i]}
                onChange={(e) => setSpaceNavSettings({ invert: settings.invert.map((v, j) => (j === i ? e.target.checked : v)) })} /> <span data-no-i18n>{n}</span></label>
            ))}
          </div>
          <label className="row small"><input type="checkbox" data-field="prefs-space-dominant" checked={settings.dominant} onChange={(e) => setSpaceNavSettings({ dominant: e.target.checked })} /> One axis at a time</label>
          {status === 'connected' && <LiveAxes />}
          <p className="muted small">In the 3D view: twist the cap to turn round the vertical, tilt it forward and back to look up and down, both about the point under the cursor; push and pull it to zoom, move it sideways and up and down to pan. Read through the browser (WebHID), with no 3Dconnexion software needed.</p>
          {status === 'connected' && <ButtonMap />}
        </>
      )}
    </>
  );
}
