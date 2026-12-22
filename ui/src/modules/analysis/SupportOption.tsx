/** The Support tool's bar: the preset its choice stands for (Fixed, Pinned, a Roller, Custom), and the Supports visibility toggle. */

import { SUPPORT_PRESETS, useSupportView, useSupportsShown, type SupportPreset } from './nodeSupports';

export function SupportOption({ preset }: { preset: SupportPreset }) {
  const show = useSupportsShown();
  const label = SUPPORT_PRESETS.find((p) => p.id === preset)?.label ?? preset;
  return (
    <span className="cad-layer on" data-testid="support-options" data-i18n-ctx="support">
      <span className="muted small">Preset</span>
      <b className="small" style={{ margin: '0 10px 0 5px' }} data-testid="support-preset" data-preset={preset}>{label}</b>
      <span className="muted small">Node</span>
      <label className="row small" title="Show the placed and derived supports on the views">
        <input type="checkbox" data-testid="support-show" checked={show} onChange={(e) => useSupportView.setState({ show: e.target.checked })} />
        <span>Supports</span>
      </label>
    </span>
  );
}
