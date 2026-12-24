/**
 * The studs through a layer in the wall types dialog (forum topic 412, decisions 1880–1882): their material, their width and
 * centre-to-centre spacing with the fraction they take derived and shown, or the fraction typed as a fallback when width and spacing
 * are not known. On a timber-frame type's core, width and spacing are the frame's (Wood → Timber frame), shown, not typed.
 */

import { X } from 'lucide-react';
import { t } from '../../i18n';
import { formatLength } from '../../engine/unitsStore';
import { Cell, LengthField } from '../../shell/cells';
import { MaterialPicker } from '../core/MaterialPicker';
import { bridgeDerived, bridgeShare, fmtPercent, parsePercent, type BridgeRow } from './studBridge';

export const BRIDGE_TIP = 'Studs through the layer (a timber frame\'s insulation): the U-value takes them by EN ISO 6946\'s upper and lower limits';
const FRACTION_TIP = 'The share of the layer the studs take, typed when their width and spacing are not known';

export function LayerBridgeRow({ value, framing, onChange }: {
  value: BridgeRow | null;
  /** The timber frame's studs, when the type is one and this is its core. */
  framing: { width: number; spacing: number } | null;
  onChange: (b: BridgeRow | null) => void;
}) {
  const b = value ?? { material: 'Timber', width: null, spacing: null, fraction: null };
  // On a frame's core the studs' material alone is the user's; width and spacing go with it as the frame's (the engine takes the frame's, live).
  const set = (patch: Partial<BridgeRow>) => onChange({ ...b, ...(framing ? { width: framing.width, spacing: framing.spacing, fraction: null } : {}), ...patch });
  const share = framing ? framing.width / framing.spacing : bridgeShare(b);
  return (
    <span className="layer-bridge" data-testid="layer-bridge">
      <span className="eyebrow" title={BRIDGE_TIP}>{t('Studs through the layer')}</span>
      <MaterialPicker value={b.material} onChange={(material) => set({ material })} />
      {framing ? (
        <span className="muted small" data-testid="layer-bridge-framing">
          <span>{t('From the timber frame:')}</span> {formatLength(framing.width)} / {formatLength(framing.spacing)}
        </span>
      ) : (
        <>
          <label className="small"><span>{t('Stud width')}</span>
            <LengthField className="layer-height" testId="layer-bridge-width" metres={b.width} blank min={0} onCommit={(m) => set({ width: m })} /></label>
          <label className="small"><span>{t('Spacing (centre to centre)')}</span>
            <LengthField className="layer-height" testId="layer-bridge-spacing" metres={b.spacing} blank min={0} onCommit={(m) => set({ spacing: m })} /></label>
          <label className="small" title={FRACTION_TIP}><span>{t('Or the fraction')}</span>
            <Cell className="layer-priority" testId="layer-bridge-fraction" value={!bridgeDerived(b) && b.fraction != null ? String(Number((b.fraction * 100).toFixed(2))) : ''}
              suffix="%" placeholder={share != null ? String(Number((share * 100).toFixed(1))) : '—'} readOnly={bridgeDerived(b)} title={FRACTION_TIP}
              onCommit={(text) => { if (!text.trim()) { set({ fraction: null }); return; } const f = parsePercent(text); if (f == null) return false; set({ fraction: f }); }} /></label>
        </>
      )}
      <span className="small" data-testid="layer-bridge-share">
        {share != null ? <><span>{t('Studs take')}</span> <strong>{fmtPercent(share)}</strong></> : <span className="muted">{t('Give the width and spacing, or the fraction')}</span>}
      </span>
      {value && !framing && <button type="button" className="icon mini" title="No studs" aria-label="No studs" onClick={() => onChange(null)}><X size={11} /></button>}
    </span>
  );
}
