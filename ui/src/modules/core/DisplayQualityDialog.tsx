/**
 * View → Display quality: how the 3D view renders (docs/plan-visualisation.md: as a drawing, medium or realistic; this computer's
 * choice), its resolution and effects while moving (this computer's). How far it lets a heavy part's coarser copy stray on screen
 * (docs/plan-display-precision.md) is the project's, so since T3 step 4b (decision 2633) it is a dialog of its own, Display
 * precision (Project settings → Project), linked from here. Both change what the screen draws, never the model.
 */

import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { displayQualityOf, type DisplayQuality } from '../../viewport/lod';
import { photoTexturesOn } from '../../viewport/photoTextures';
import { setDiagram, useDiagram } from '../../viewport/diagram';
import { SkyFields } from './SkyFields';
import { setCameraLook, setLiveLight, setRenderProfile, useCameraLook, useLiveLight, useRenderProfile, type Bounce, type RenderProfile } from '../../viewport/render3d';
import { exportPerfLog } from '../../viewport/perfExport';
import { setPerfStatus, usePerfStatus } from '../../viewport/perfStats';
import { setGraphicsMemoryMode, useGraphicsMemory, type GraphicsMemoryMode } from '../../viewport/graphicsMemory';
import { setDynResMode, setMovingFxMode, useDynRes, useMovingFx, type DynResMode, type MovingFxMode } from '../../viewport/dynamicResolution';
import type { SunShadows } from '../../viewport/sunCascades';

const RENDERING: { id: RenderProfile; label: string; note: string }[] = [
  { id: 'drawing', label: 'Drawing', note: 'The sheet’s palette and an even light: quick on any computer.' },
  { id: 'medium', label: 'Medium', note: 'The sun’s shadows, shade in corners, light from the sky.' },
  { id: 'realistic', label: 'Realistic', note: 'The sky and a ground round the model, glass the light comes through: for presenting, on a good graphics card.' },
  { id: 'diagram', label: 'Diagram', note: 'Soft volumes like a card model, with the sun’s soft shadows and thin light edges: for massing and volume studies.' },
];

const DIAGRAM_VARIANTS: { id: 'white' | 'pastel'; label: string; note: string }[] = [
  { id: 'white', label: 'White model', note: 'Every element a light white-grey.' },
  { id: 'pastel', label: 'Pastel by category', note: 'Walls, floors, roofs, structure, doors and windows, site, greenery each a muted pastel (Preferences → Display edits them).' },
];

const BOUNCES: { id: Bounce; label: string }[] = [
  { id: 'off', label: 'Off' },
  { id: 'lamps', label: 'From the lamps' },
  { id: 'all', label: 'From the sun, the sky and the lamps' },
];

const SHADOWS: { id: SunShadows; label: string }[] = [
  { id: 'auto', label: 'Automatic' },
  { id: 'single', label: 'Near the camera only' },
  { id: 'cascades', label: 'Cascades, the whole site' },
  { id: 'sharp', label: 'Sharp cascades' },
];

/** The note where Precision was (decision 2633): it is the project's, in a dialog of its own. */
export const PRECISION_MOVED = 'Precision is the project’s: Project settings → Project → Display precision.';

const CHOICES: { id: DisplayQuality; label: string; note: string }[] = [
  { id: 'fast', label: 'Fast', note: 'Far parts drawn coarser, up to 3 pixels off: for large models and slower computers.' },
  { id: 'balanced', label: 'Balanced', note: 'Far parts drawn coarser where the difference is under a pixel.' },
  { id: 'precise', label: 'Precise', note: 'Every part drawn as it is, near or far.' },
];

const MOVING: { id: DynResMode; label: string; note: string }[] = [
  { id: 'auto', label: 'Automatic', note: 'Fewer pixels while the camera moves and its frames come slowly (down to half the density), the full resolution again as soon as it stops: smoother turning in Medium and Realistic on a large or Retina screen.' },
  { id: 'off', label: 'Off', note: 'Always the full resolution, even while the camera moves.' },
];

const EFFECTS: { id: MovingFxMode; label: string; note: string }[] = [
  { id: 'auto', label: 'Automatic', note: 'While the camera moves, the shade in corners and the glow are left out and, when a large model’s frames take long to make, far small elements are drawn as at Fast; all of it again as soon as the camera stops.' },
  { id: 'off', label: 'Off', note: 'Every effect drawn while the camera moves too.' },
];

const MEMORY: { id: GraphicsMemoryMode; label: string; note: string }[] = [
  { id: 'auto', label: 'Automatic', note: 'On a very large window the view is drawn at a little less than the screen’s density, so that its graphics memory stays about 1 GB; on a window of up to 2000 × 1200 it is drawn at the full density.' },
  { id: 'full', label: 'Full density', note: 'Always the screen’s full density, whatever the window’s size and the memory it takes.' },
];

export function DisplayQualityDialog() {
  const quality = useSession((s) => displayQualityOf(s.nodes));
  const photos = useSession((s) => photoTexturesOn(s.nodes));
  const profile = useRenderProfile((s) => s.profile);
  const look = useCameraLook();
  const live = useLiveLight();
  const variant = useDiagram((st) => st.variant);
  const moving = useDynRes((st) => st.mode);
  const effects = useMovingFx((st) => st.mode);
  const memory = useGraphicsMemory((st) => st.mode);
  const perfOn = usePerfStatus((st) => st.on);
  const version = useSession((st) => st.info?.engineVersion) ?? '';
  const close = () => useUi.setState({ dialog: null });
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog quality-dialog" role="dialog" aria-label="Display quality" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Display quality</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <h4 className="eyebrow">Rendering</h4>
          {RENDERING.map((c) => (
            <label key={c.id} className="quality-choice">
              <input type="radio" name="render-profile" checked={profile === c.id} onChange={() => setRenderProfile(c.id)} />
              <span><strong>{c.label}</strong><span className="muted small">{c.note}</span></span>
            </label>
          ))}
          {profile === 'diagram' && (
            <div className="quality-sub" data-testid="diagram-variant" role="radiogroup" aria-label="Diagram colours">
              {DIAGRAM_VARIANTS.map((c) => (
                <label key={c.id} className="quality-choice">
                  <input type="radio" name="diagram-variant" checked={variant === c.id} onChange={() => setDiagram({ variant: c.id })} />
                  <span><strong>{c.label}</strong><span className="muted small">{c.note}</span></span>
                </label>
              ))}
              <p className="muted small">Only on screen: drawings, sheets and exports keep their colours. A colour set in Visibility/Graphics still wins.</p>
            </div>
          )}
          <p className="muted small">Kept on this computer. The sun is the 3D view’s, on the day and hour of View → Sun and shadows.</p>
          <label className="quality-choice" title="The project's choice (one undo step), so everyone sharing it sees the same; on in a new project, off in one made before so it keeps the textures it showed">
            <input type="checkbox" checked={photos} onChange={(e) => void execute('project.setPhotoTextures', { on: e.target.checked })} data-testid="photo-textures" />
            <span><strong>Photographed textures</strong><span className="muted small">Materials without a texture of their own show photographed sets (brick, concrete, plaster, wood, tiles, stone, metal, earth, roof tiles, gravel), tinted to their colour. The render takes their full resolution from Lapin’s library when it can. The project’s choice.</span></span>
          </label>
          {profile !== 'drawing' && (
            <dl className="fields" data-testid="camera-look">
              <dt title="Stops over the automatic exposure, which opens up after sunset so the lamps light the rooms">Exposure</dt>
              <dd className="row">
                <input type="range" min={-4} max={4} step={0.5} value={look.ev} onChange={(e) => setCameraLook({ ev: Number(e.target.value) })} style={{ flex: 1 }} aria-label="Exposure" />
                <span className="num" style={{ width: 48 }}>{`${look.ev > 0 ? '+' : ''}${look.ev} EV`}</span>
              </dd>
              <dt title="The light that comes out white: automatic is daylight by day and 4000 K at night, so warm lamps stay warm">White balance</dt>
              <dd className="row">
                <select value={look.wb === 'auto' ? 'auto' : 'fixed'} onChange={(e) => setCameraLook({ wb: e.target.value === 'auto' ? 'auto' : 5000 })} aria-label="White balance">
                  <option value="auto">Automatic</option>
                  <option value="fixed">Colour temperature</option>
                </select>
                {look.wb !== 'auto' && <>
                  <input type="range" min={2000} max={10000} step={100} value={look.wb} onChange={(e) => setCameraLook({ wb: Number(e.target.value) })} style={{ flex: 1 }} aria-label="Colour temperature" />
                  <span className="num" style={{ width: 56 }}>{`${look.wb} K`}</span>
                </>}
              </dd>
              {profile !== 'diagram' && <>
                <dt title="A soft halo round what is far brighter than a sunlit wall: lamps at night, the sun, its glints on metal">Glow</dt>
                <dd className="row"><label><input type="checkbox" checked={live.glow} onChange={(e) => setLiveLight({ glow: e.target.checked })} aria-label="Glow" /> Lamps and the sun glow</label></dd>
                <dt title="Automatic draws the sun's shadows in two maps, a sharp one round what you look at and a coarser one over the rest of the site, so far buildings cast shadows too; a weak graphics card keeps one map near the camera">Sun shadows</dt>
                <dd className="row">
                  <select value={live.shadows} onChange={(e) => setLiveLight({ shadows: e.target.value as SunShadows })} aria-label="Sun shadows" data-testid="sun-shadows">
                    {SHADOWS.map((o) => <option key={o.id} value={o.id}>{o.label}</option>)}
                  </select>
                </dd>
                <dt title="The light that bounces off the floors, walls and ceilings of the rooms (rooms placed in the model), made again when the light or the model changes">Bounced light</dt>
                <dd className="row">
                  <select value={live.bounce} onChange={(e) => setLiveLight({ bounce: e.target.value as Bounce })} aria-label="Bounced light" data-testid="bounce-light">
                    {BOUNCES.map((b) => <option key={b.id} value={b.id}>{b.label}</option>)}
                  </select>
                </dd>
              </>}
              {profile === 'realistic' && <>
                <dt title="Trees, shrubs and grass drawn with trunks, branches, leaves and needles instead of their coloured bodies; turn it off on a weak graphics card">Vegetation</dt>
                <dd className="row"><label><input type="checkbox" checked={live.vegetation} onChange={(e) => setLiveLight({ vegetation: e.target.checked })} aria-label="Detailed vegetation" data-testid="detailed-vegetation" /> Detailed vegetation</label></dd>
              </>}
            </dl>
          )}
          {profile === 'realistic' && <SkyFields />}
          <h4 className="eyebrow" style={{ marginTop: 12 }}>Precision</h4>
          <p className="muted small row" data-testid="precision-moved" style={{ gap: 6, flexWrap: 'wrap' }}>
            <span>{PRECISION_MOVED}</span>
            <strong>{CHOICES.find((c) => c.id === quality)?.label}</strong>
            <button type="button" className="btn small" data-field="open-display-precision" onClick={() => useUi.setState({ dialog: 'displayPrecision' })}>Display precision…</button>
          </p>
          <h4 className="eyebrow" style={{ marginTop: 12 }}>Resolution while moving</h4>
          <div role="radiogroup" aria-label="Resolution while moving" data-testid="dynamic-resolution">
            {MOVING.map((c) => (
              <label key={c.id} className="quality-choice">
                <input type="radio" name="dynamic-resolution" checked={moving === c.id} onChange={() => setDynResMode(c.id)} />
                <span><strong>{c.label}</strong><span className="muted small">{c.note}</span></span>
              </label>
            ))}
          </div>
          <p className="muted small">Kept on this computer. A still view, pictures, renders and exports are always drawn at the full resolution.</p>
          <h4 className="eyebrow" style={{ marginTop: 12 }}>Effects while moving</h4>
          <div role="radiogroup" aria-label="Effects while moving" data-testid="moving-effects">
            {EFFECTS.map((c) => (
              <label key={c.id} className="quality-choice">
                <input type="radio" name="moving-effects" checked={effects === c.id} onChange={() => setMovingFxMode(c.id)} />
                <span><strong>{c.label}</strong><span className="muted small">{c.note}</span></span>
              </label>
            ))}
          </div>
          <p className="muted small">Kept on this computer. A still view is always drawn with every effect: the same picture either way.</p>
          <h4 className="eyebrow" style={{ marginTop: 12 }}>Memory on large windows</h4>
          <div role="radiogroup" aria-label="Memory on large windows" data-testid="graphics-memory">
            {MEMORY.map((c) => (
              <label key={c.id} className="quality-choice">
                <input type="radio" name="graphics-memory" checked={memory === c.id} onChange={() => setGraphicsMemoryMode(c.id)} />
                <span><strong>{c.label}</strong><span className="muted small">{c.note}</span></span>
              </label>
            ))}
          </div>
          <p className="muted small">Kept on this computer. Sheets, renders and exports are never drawn at a lower density.</p>
          <h4 className="eyebrow" style={{ marginTop: 12 }}>Performance status</h4>
          <label className="quality-choice">
            <input type="checkbox" checked={perfOn} onChange={(e) => setPerfStatus(e.target.checked)} data-testid="perf-status-toggle" />
            <span><strong>Show the performance status in the 3D view</strong></span>
          </label>
          <p className="muted small">Kept on this computer. Frames are measured only while it is on, so it costs nothing when it is off. The log holds the graphics, the display settings, counts and frame times: nothing of you or your project.</p>
          <button type="button" className="btn small" onClick={() => void exportPerfLog(version)}>Export performance log</button>
        </div>
        <DialogFooter mode="live" onClose={close} />
      </div>
    </div>
  );
}

/**
 * Project settings → Project → Display precision (docs/plan-display-precision.md; T3 step 4b, decision 2633): how the 3D view draws
 * parts of many triangles far away, the project's (`project.setDisplayQuality`, one undo step), so everyone sharing it sees the
 * same. It was a section of View → Display quality, the rest of which is this computer's.
 */
export function DisplayPrecisionDialog() {
  const quality = useSession((s) => displayQualityOf(s.nodes));
  const close = () => useUi.setState({ dialog: null });
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog quality-dialog" role="dialog" aria-label="Display precision" data-testid="display-precision" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Display precision</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">How the 3D view draws parts of many triangles (an imported plant, furniture, pipes) when they are far away. The model, its drawings, exports and quantities keep their full precision.</p>
          {CHOICES.map((c) => (
            <label key={c.id} className="quality-choice">
              <input type="radio" name="display-quality" checked={quality === c.id} onChange={() => void execute('project.setDisplayQuality', { quality: c.id })} />
              <span><strong>{c.label}</strong><span className="muted small">{c.note}</span></span>
            </label>
          ))}
          <p className="muted small" data-testid="merged-lod-note">Fast and Balanced also leave out, far away, the edges of small elements (windows, doors, furniture) and what is only a few pixels big; Precise draws everything.</p>
        </div>
        <DialogFooter>
          <button type="button" className="btn" onClick={() => useUi.setState({ dialog: 'displayQuality' })}>Display quality…</button>
          <span className="grow" />
          <button type="button" className="btn primary" onClick={close}>Close</button>
        </DialogFooter>
      </div>
    </div>
  );
}
