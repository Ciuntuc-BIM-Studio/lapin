/** The Support tool's bar: the preset a placed support starts with, and the Supports visibility toggle. */

import { SUPPORT_PRESETS, useSupportView, type SupportPreset } from './nodeSupports';

export function SupportOption() {
  const preset = useSupportView((s) => s.preset);
  const show = useSupportView((s) => s.show);
  return (
    <span className="cad-layer on" data-testid="support-options" data-i18n-ctx="support">
      <span className="muted small">Preset</span>
      <select aria-label="Preset" data-testid="support-preset" value={preset} onChange={(e) => useSupportView.setState({ preset: e.target.value as SupportPreset })}>
        {SUPPORT_PRESETS.map((p) => <option key={p.id} value={p.id}>{p.label}</option>)}
      </select>
      <span className="muted small">Node</span>
      <label className="row small" title="Show the placed and derived supports on the views">
        <input type="checkbox" data-testid="support-show" checked={show} onChange={(e) => useSupportView.setState({ show: e.target.checked })} />
        <span>Supports</span>
      </label>
    </span>
  );
}
