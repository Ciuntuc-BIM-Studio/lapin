/**
 * The Roof cut-out tool's Properties (decision 1149): what the next cut-out is put with — a preset, its width and depth, where
 * its front goes, its guard. Everything else is set on it afterwards, in its own configurator.
 */
import { LengthField } from '../../shell/cells';
import { CUTOUT_PRESETS, useCutoutTool } from './roofCutout';

export function CutoutToolProperties() {
  const s = useCutoutTool();
  return (
    <div className="pad new-element" data-testid="cutout-tool">
      <label className="field-line"><span className="eyebrow">Preset</span>
        <select value="" data-testid="cutout-tool-preset" onChange={(e) => { const p = CUTOUT_PRESETS.find((x) => x.id === e.target.value); if (p) useCutoutTool.setState({ ...p.fields }); }}>
          <option value="">Choose…</option>
          {CUTOUT_PRESETS.map((p) => <option key={p.id} value={p.id}>{p.label}</option>)}
        </select>
      </label>
      <label className="field-line"><span className="eyebrow">Width</span>
        <LengthField metres={s.width} min={0.8} max={30} testId="cutout-tool-width" onCommit={(m) => { if (m != null) useCutoutTool.setState({ width: m }); }} />
      </label>
      <label className="field-line" title="In plan, from the front line to the back wall"><span className="eyebrow">Depth</span>
        <LengthField metres={s.depth} min={0.8} max={30} testId="cutout-tool-depth" onCommit={(m) => { if (m != null) useCutoutTool.setState({ depth: m }); }} />
      </label>
      <label className="field-line"><span className="eyebrow">Front</span>
        <select value={s.front ?? 'setback'} data-testid="cutout-tool-front" onChange={(e) => useCutoutTool.setState(e.target.value === 'eave'
          ? { front: 'eave', floorMode: 'level', floorValue: 0 } : { front: 'setback', floorMode: 'parapet', floorValue: 1.0 })}>
          <option value="setback">Set back up the slope</option>
          <option value="eave">At the eave</option>
        </select>
      </label>
      <label className="field-line"><span className="eyebrow">Guard</span>
        <select value={s.guard ?? 'railing'} data-testid="cutout-tool-guard" onChange={(e) => useCutoutTool.setState({ guard: e.target.value as 'railing' | 'parapet' | 'none' })}>
          <option value="railing">Railing</option>
          <option value="parapet">Parapet</option>
          <option value="none">None</option>
        </select>
      </label>
      <p className="muted small">Click on a slope: the middle of its front line. Then its settings, its floor and walls, are in the roof's Properties.</p>
    </div>
  );
}
