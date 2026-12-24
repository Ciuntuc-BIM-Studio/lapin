/**
 * The sky and landscape round the realistic view (View → Sun and shadows, View → Display quality; docs/plan-render.md, the
 * sky and landscape after S7): clouds (clear, scattered, cloudy, overcast) or the user's own sky picture, a landscape on the
 * horizon (none, hills, a forest edge, mountains drawn by code, or the user's own picture) and its haze. The project's
 * (project.setSky, one undo step a change); a project that never chose keeps the clear sky and no landscape.
 */

import { useEffect, useState } from 'react';
import { ImagePlus, Shuffle } from 'lucide-react';
import { notify } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { skySettingsOf, type CloudChoice, type LandscapeChoice } from '../../viewport/skyScene';
import { prepareImage } from './OwnImage';

const CLOUDS: { id: CloudChoice; label: string }[] = [
  { id: 'clear', label: 'Clear sky' },
  { id: 'scattered', label: 'Scattered clouds' },
  { id: 'cloudy', label: 'Cloudy' },
  { id: 'overcast', label: 'Overcast' },
  { id: 'image', label: 'Own picture' },
];

const LANDSCAPES: { id: LandscapeChoice; label: string }[] = [
  { id: 'none', label: 'None' },
  { id: 'hills', label: 'Hills' },
  { id: 'forest', label: 'Forest edge' },
  { id: 'mountains', label: 'Mountains' },
  { id: 'image', label: 'Own picture' },
];

const setSky = (args: Record<string, unknown>) => execute('project.setSky', args);

/** Asks for a PNG or JPEG, brings it into the project (up to 4096 px on its longer side: a panorama's width) and gives its id. */
function choosePicture(then: (id: string) => void): void {
  const input = document.createElement('input');
  input.type = 'file';
  input.accept = 'image/png,image/jpeg';
  input.onchange = async () => {
    const file = input.files?.[0];
    if (!file) return;
    try {
      const { mime, data } = await prepareImage(file, 4096);
      const r = await execute('image.add', { name: file.name, mime, data }) as { id?: string } | null;
      if (r?.id) then(r.id);
    } catch (e) {
      notify(`The image could not be read: ${e instanceof Error ? e.message : String(e)}`);
    }
  };
  input.click();
}

/** A range whose value goes to the project when it is let go (one undo step, not one a pixel). */
function CommitRange({ value, min, max, step, label, onCommit, format }: { value: number; min: number; max: number; step: number; label: string; onCommit: (v: number) => void; format: (v: number) => string }) {
  const [v, setV] = useState(value);
  useEffect(() => setV(value), [value]);
  const commit = () => { if (Math.abs(v - value) > 1e-9) onCommit(v); };
  return (
    <>
      <input type="range" min={min} max={max} step={step} value={v} aria-label={label} style={{ flex: 1 }}
        onChange={(e) => setV(Number(e.target.value))} onPointerUp={commit} onKeyUp={commit} onBlur={commit} />
      <span className="num" style={{ width: 48 }}>{format(v)}</span>
    </>
  );
}

export function SkyFields() {
  const nodes = useSession((s) => s.nodes);
  const st = skySettingsOf(nodes);
  const thumb = (id: string | null) => {
    const n = id ? nodes.get(id) : undefined;
    return n && typeof n.props.data === 'string' ? <img className="own-image-thumb" alt={n.name} src={`data:${String(n.props.mime)};base64,${n.props.data}`} /> : null;
  };
  const pickClouds = (c: CloudChoice) => {
    if (c === 'image' && !st.skyImage) { choosePicture((id) => void setSky({ clouds: 'image', skyImage: id })); return; }
    void setSky({ clouds: c });
  };
  const pickLandscape = (l: LandscapeChoice) => {
    if (l === 'image' && !st.landscapeImage) { choosePicture((id) => void setSky({ landscape: 'image', landscapeImage: id })); return; }
    void setSky({ landscape: l });
  };
  const clouds = st.clouds === 'scattered' || st.clouds === 'cloudy' || st.clouds === 'overcast';
  const drawn = st.landscape === 'hills' || st.landscape === 'forest' || st.landscape === 'mountains';
  return (
    <div data-testid="sky-fields">
      <h4 className="eyebrow" style={{ marginTop: 12 }}>Sky and landscape</h4>
      <dl className="fields">
        <dt title="The clouds over the realistic view, in its reflections and its renders: they dim the sun and soften its shadows (overcast: nearly none)">Sky</dt>
        <dd className="row" style={{ gap: 6 }}>
          <select value={st.clouds} onChange={(e) => pickClouds(e.target.value as CloudChoice)} aria-label="Sky" data-testid="sky-clouds">
            {CLOUDS.map((c) => <option key={c.id} value={c.id}>{c.label}</option>)}
          </select>
          {clouds && <button type="button" className="icon" title="Other clouds: the same cover, other shapes" aria-label="Other clouds: the same cover, other shapes" data-action="sky-other-clouds" onClick={() => void setSky({ cloudSeed: (st.cloudSeed + 1) % 10000 })}><Shuffle size={14} /></button>}
          {st.clouds === 'image' && <>
            {thumb(st.skyImage)}
            <button type="button" className="btn compact" onClick={() => choosePicture((id) => void setSky({ clouds: 'image', skyImage: id }))}><ImagePlus size={13} />Replace…</button>
          </>}
        </dd>
        <dt title="A landscape on the horizon round the model, far away (it moves with the eye): never part of the model, never selected, cut or exported">Horizon</dt>
        <dd className="row" style={{ gap: 6 }}>
          <select value={st.landscape} onChange={(e) => pickLandscape(e.target.value as LandscapeChoice)} aria-label="Horizon" data-testid="sky-landscape">
            {LANDSCAPES.map((l) => <option key={l.id} value={l.id}>{l.label}</option>)}
          </select>
          {drawn && <button type="button" className="icon" title="Another landscape of the same kind" aria-label="Another landscape of the same kind" data-action="sky-other-landscape" onClick={() => void setSky({ landscapeSeed: (st.landscapeSeed + 1) % 10000 })}><Shuffle size={14} /></button>}
          {st.landscape === 'image' && <>
            {thumb(st.landscapeImage)}
            <button type="button" className="btn compact" onClick={() => choosePicture((id) => void setSky({ landscape: 'image', landscapeImage: id }))}><ImagePlus size={13} />Replace…</button>
          </>}
        </dd>
        {st.landscape !== 'none' && <>
          <dt title="The air between the eye and the far hills: clear, or the far ridges nearly lost in the sky's colour">Haze</dt>
          <dd className="row"><CommitRange value={st.haze} min={0} max={1} step={0.05} label="Haze" format={(v) => `${Math.round(v * 100)} %`} onCommit={(v) => void setSky({ haze: v })} /></dd>
          <dt title="The landscape turned round the horizon">Rotation</dt>
          <dd className="row"><CommitRange value={st.turn} min={0} max={360} step={5} label="Rotation" format={(v) => `${Math.round(v)}°`} onCommit={(v) => void setSky({ turn: v })} /></dd>
        </>}
      </dl>
      <p className="muted small">Shown in the Realistic view and its renders, kept in the project. A picture of your own: a panorama (2 : 1 for a whole sky; 4 : 1 or wider round the horizon) or a photo, PNG or JPEG; a landscape with its sky cut out (transparent PNG) fits best.</p>
    </div>
  );
}
