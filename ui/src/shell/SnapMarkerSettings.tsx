/**
 * Preferences → Grid and snaps → Snap markers (forum topic 403): the callout's text size, colour, bold and outline (its
 * thickness, colour and opacity), and the marker's size, line thickness and colour, with a sample drawn as the views draw it.
 */

import { setPrefs, usePrefs } from '../app/prefs';
import { DEFAULT_SNAP_LOOK, SNAP_GREEN, SNAP_LIMITS, type SnapLook } from '../viewport/cad/snapLook';
import { ColourField } from './ColourField';
import { NumberField } from './cells';

export function SnapMarkerSettings() {
  const look = usePrefs((p) => p.snapLook);
  const set = (patch: Partial<SnapLook>) => setPrefs({ snapLook: { ...usePrefs.getState().snapLook, ...patch } });
  const k = look.markerSize;
  return (
    <div data-testid="prefs-snap-look">
      <dl className="fields">
        <dt title="The callout's letters on the screen; empty: as before (10 px in plans, 11 in 3D)">Text size px</dt>
        <dd><NumberField value={look.textSize} blank placeholder="as before" min={SNAP_LIMITS.textSize[0]} max={SNAP_LIMITS.textSize[1]} testId="prefs-snap-text-size" onCommit={(v) => set({ textSize: v })} /></dd>
        <dt>Text colour</dt>
        <dd className="row small"><ColourField value={look.textColor ?? look.markerColor ?? SNAP_GREEN} data-field="prefs-snap-text-colour" onChange={(c) => set({ textColor: c.slice(0, 7) })} />
          {look.textColor && <button type="button" className="link" onClick={() => set({ textColor: null })}>as the marker</button>}</dd>
        <dt>Bold</dt>
        <dd><input type="checkbox" data-field="prefs-snap-bold" checked={look.bold} onChange={(e) => set({ bold: e.target.checked })} /></dd>
        <dt title="A band round the letters that keeps them readable over a busy drawing; 0: none">Outline px</dt>
        <dd><NumberField value={look.outline} min={SNAP_LIMITS.outline[0]} max={SNAP_LIMITS.outline[1]} testId="prefs-snap-outline" onCommit={(v) => set({ outline: v ?? 0 })} /></dd>
        <dt>Outline colour</dt>
        <dd><ColourField value={look.outlineColor} disabled={look.outline <= 0} data-field="prefs-snap-outline-colour" onChange={(c) => set({ outlineColor: c.slice(0, 7) })} /></dd>
        <dt>Outline opacity %</dt>
        <dd><NumberField value={Math.round(look.outlineOpacity * 100)} min={0} max={100} readOnly={look.outline <= 0} testId="prefs-snap-outline-opacity" onCommit={(v) => set({ outlineOpacity: (v ?? 100) / 100 })} /></dd>
        <dt title="The marker (square, triangle, circle…) as a share of its usual 10 px">Marker size ×</dt>
        <dd><NumberField value={look.markerSize} min={SNAP_LIMITS.markerSize[0]} max={SNAP_LIMITS.markerSize[1]} testId="prefs-snap-marker-size" onCommit={(v) => set({ markerSize: v ?? 1 })} /></dd>
        <dt>Marker line px</dt>
        <dd><NumberField value={look.lineWidth} min={SNAP_LIMITS.lineWidth[0]} max={SNAP_LIMITS.lineWidth[1]} testId="prefs-snap-line-width" onCommit={(v) => set({ lineWidth: v ?? 2 })} /></dd>
        <dt>Marker colour</dt>
        <dd className="row small"><ColourField value={look.markerColor ?? SNAP_GREEN} data-field="prefs-snap-marker-colour" onChange={(c) => set({ markerColor: c.slice(0, 7) })} />
          {look.markerColor && <button type="button" className="link" onClick={() => set({ markerColor: null })}>green</button>}</dd>
      </dl>
      {/* A sample as a plan draws it: an endpoint's square and its callout. */}
      <svg className="cad-overlay snap-look-sample" width={200} height={Math.max(44, 30 + 14 * k)} aria-label="Sample" data-no-i18n>
        <g className="cad-snap">
          <g transform={`translate(20 ${24 + 6 * k}) scale(${k}) translate(-20 ${-(24 + 6 * k)})`}><rect x={15} y={19 + 6 * k} width={10} height={10} /></g>
          <text x={20 + 9 * k} y={24 + 6 * k - 9 * k}>endpoint</text>
        </g>
      </svg>
      <p className="row small"><button type="button" className="btn" data-testid="prefs-snap-look-reset" onClick={() => setPrefs({ snapLook: DEFAULT_SNAP_LOOK })}>As before</button></p>
    </div>
  );
}
