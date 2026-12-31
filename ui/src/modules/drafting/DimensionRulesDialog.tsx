/**
 * Annotate → Dimension rules… (forum #78): the user's settings for Exterior dimensions and Room dimensions: which strings
 * are made and in what order, how far from the wall and from each other (millimetres on paper), the dimension style, what
 * the corners are measured to, and the narrowest opening worth a point. Stored on the project (`drafting.setDimensionRules`,
 * one undo step) and carried in the drafting standards. Forum #415: the building side's whole length, every string of a side
 * on one line, and room strings chained across the walls, carried through the exterior walls and without duplicates. Forum #413:
 * the generated dimensions kept up to date (`liveGenerated`). Below the tabs, the project's automatic placement of dimension
 * values that do not fit (forum #78: `standards.options` dimAutoText, dimTextLeader), saved in the same undo step. Forum #620:
 * room strings measured to the walls' faces or, in a finished room, to the finish's faces (`rooms.measureTo`).
 */

import { NumberField } from '../../shell/cells';
import { useEffect, useState } from 'react';
import { ArrowDown, ArrowUp, X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { query } from '../../engine/session';
import { runSteps } from '../../viewport/grips';
import { DialogFooter } from '../../shell/Dialog';
import { FrameRow } from '../../shell/DialogFrame';

type ExteriorString = 'details' | 'openings' | 'axes' | 'rooms' | 'overall' | 'building';
type RoomString = 'details' | 'overall';
type Measure = 'faces' | 'core' | 'axes';
type RoomMeasure = 'faces' | 'finishes';
interface ExteriorRules { strings: { kind: ExteriorString; on: boolean }[]; offset: number; spacing: number; dimStyle: string | null; measureTo: Measure; minOpening: number; alignSides?: boolean }
interface RoomRules { strings: { kind: RoomString; on: boolean }[]; offset: number; spacing: number; dimStyle: string | null; measureTo?: RoomMeasure; minOpening: number; roomChains?: boolean; roomChainEnds?: boolean; roomDedupe?: boolean }
interface Rules { exterior: ExteriorRules; rooms: RoomRules; liveGenerated?: boolean; defaults: { exterior: ExteriorRules; rooms: RoomRules } }
type StyleEntry = { id: string; name: string };
/** The project's automatic text placement (forum #78): on or off, and past how many paper mm a moved value takes a leader. */
interface Placement { dimAutoText: boolean; dimTextLeader: number }
const PLACEMENT_DEFAULT: Placement = { dimAutoText: true, dimTextLeader: 5 };

const EXTERIOR_LABEL: Record<ExteriorString, [string, string]> = {
  details: ['Details', 'Every feature on the facade: corners and the openings\' jambs'],
  openings: ['Openings', 'From the facade\'s start to each door\'s and window\'s centre, and to its end'],
  axes: ['Axes', 'From the start to each grid axis crossing the facade, and to the end'],
  rooms: ['Rooms', 'The thicknesses of the walls meeting the facade from inside and the distances between them'],
  overall: ['Overall', 'The whole facade; on a stepped side, each step\'s (the steps)'],
  building: ['Building side', 'The whole side of the building, from its outermost corner at one end to the outermost at the other, outside every other string'],
};
const ROOM_LABEL: Record<RoomString, [string, string]> = {
  details: ['Details', 'The side with the openings\' jambs'],
  overall: ['Overall', 'The side\'s whole length'],
};

/** The strings of one kind of rules: a toggle each and the order, first being nearest the wall (exterior) or the side (rooms). */
function StringList<K extends string>({ items, labels, onChange }: { items: { kind: K; on: boolean }[]; labels: Record<K, [string, string]>; onChange: (v: { kind: K; on: boolean }[]) => void }) {
  const move = (i: number, d: number) => {
    const j = i + d;
    if (j < 0 || j >= items.length) return;
    const next = items.slice();
    [next[i], next[j]] = [next[j], next[i]];
    onChange(next);
  };
  return (
    <ol className="dim-rules-strings" data-dim-rules-strings style={{ listStyle: 'none', margin: 0, padding: 0 }}>
      {items.map((s, i) => (
        <li key={s.kind} style={{ display: 'flex', alignItems: 'center', gap: 6, padding: '2px 0' }}>
          <label title={labels[s.kind][1]} style={{ flex: 1 }}>
            <input type="checkbox" checked={s.on} onChange={(e) => onChange(items.map((x, k) => (k === i ? { ...x, on: e.target.checked } : x)))} /> {labels[s.kind][0]}
          </label>
          <button type="button" className="icon" title="Move up" aria-label="Move up" disabled={i === 0} onClick={() => move(i, -1)}><ArrowUp size={14} /></button>
          <button type="button" className="icon" title="Move down" aria-label="Move down" disabled={i === items.length - 1} onClick={() => move(i, 1)}><ArrowDown size={14} /></button>
        </li>
      ))}
    </ol>
  );
}


export function DimensionRulesDialog() {
  const [tab, setTab] = useState<'exterior' | 'rooms'>('exterior');
  const [rules, setRules] = useState<Rules | null>(null);
  const [ext, setExt] = useState<ExteriorRules | null>(null);
  const [room, setRoom] = useState<RoomRules | null>(null);
  // Forum topic 413: the generated groups made again by the commands that change what they measure (off by default).
  const [keepLive, setKeepLive] = useState(false);
  const [styles, setStyles] = useState<StyleEntry[]>([]);
  const [placement, setPlacement] = useState<Placement | null>(null);
  const [placementWas, setPlacementWas] = useState<Placement | null>(null);
  const close = () => useUi.setState({ dialog: null });
  useEffect(() => {
    let live = true;
    void query<Rules>('drafting.dimensionRules').then((r) => { if (live && r) { setRules(r); setExt(r.exterior); setRoom(r.rooms); setKeepLive(!!r.liveGenerated); } });
    void query<{ dimStyles?: StyleEntry[]; dimAutoText?: boolean; dimTextLeader?: number }>('standards.get').then((b) => {
      if (!live || !b) return;
      if (b.dimStyles) setStyles(b.dimStyles);
      const p = { dimAutoText: b.dimAutoText !== false, dimTextLeader: typeof b.dimTextLeader === 'number' ? b.dimTextLeader : PLACEMENT_DEFAULT.dimTextLeader };
      setPlacement(p);
      setPlacementWas(p);
    });
    return () => { live = false; };
  }, []);
  const save = async () => {
    if (!ext || !room) return;
    const changed = placement && placementWas && (placement.dimAutoText !== placementWas.dimAutoText || placement.dimTextLeader !== placementWas.dimTextLeader);
    const r = await runSteps([
      { command: 'drafting.setDimensionRules', args: { exterior: ext, rooms: room, liveGenerated: keepLive } },
      changed ? { command: 'standards.options', args: { ...placement } } : null,
    ]);
    if (r !== null) { notify('Dimension rules saved.'); close(); }
  };
  const reset = () => { if (rules) { setExt(rules.defaults.exterior); setRoom(rules.defaults.rooms); setPlacement(PLACEMENT_DEFAULT); setKeepLive(false); } };

  const common = <T extends ExteriorRules | RoomRules>(v: T, set: (v: T) => void) => (<>
    <FrameRow label="Offset (mm on paper)" title="Millimetres on paper, from the wall's face to the first string"><NumberField min={0} value={v.offset} testId="dim-offset" onCommit={(n) => { if (n != null) set({ ...v, offset: n }); }} /></FrameRow>
    <FrameRow label="Spacing (mm on paper)" title="Millimetres on paper between one string and the next"><NumberField min={0} value={v.spacing} testId="dim-spacing" onCommit={(n) => { if (n != null) set({ ...v, spacing: n }); }} /></FrameRow>
    <FrameRow label="Dimension style" title="A dimension style of the drafting standards"><select data-dim-style value={v.dimStyle ?? ''} onChange={(e) => set({ ...v, dimStyle: e.target.value || null })}>
      <option value="">Default style</option>
      {styles.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
    </select></FrameRow>
  </>);
  const minOpening = <T extends ExteriorRules | RoomRules>(v: T, set: (v: T) => void) => (<>
    <FrameRow label="Skip openings narrower than (m)" title="Openings narrower than this get no points; 0 keeps them all"><NumberField min={0} value={v.minOpening} testId="dim-min-opening" onCommit={(n) => { if (n != null) set({ ...v, minOpening: n }); }} /></FrameRow>
  </>);

  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Dimension rules">
      <div className="dialog" data-dimension-rules>
        <header className="dialog-head">
          <span className="panel-title">Dimension rules</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          {!ext || !room ? <p className="muted">Loading…</p> : (<>
            <div className="seg" style={{ display: 'flex', gap: 4, marginBottom: 8 }}>
              <button type="button" className={`btn${tab === 'exterior' ? ' primary' : ''}`} data-dim-tab="exterior" onClick={() => setTab('exterior')}>Exterior dimensions</button>
              <button type="button" className={`btn${tab === 'rooms' ? ' primary' : ''}`} data-dim-tab="rooms" onClick={() => setTab('rooms')}>Room dimensions</button>
            </div>
            {tab === 'exterior' ? (<>
              <p className="muted small">Strings, from the wall outward</p>
              <StringList items={ext.strings} labels={EXTERIOR_LABEL} onChange={(strings) => setExt({ ...ext, strings })} />
              <div className="dframe-group-body">
                {common(ext, setExt)}
                <FrameRow label="Measure to" title="What corners and partitions are measured to"><select data-dim-measure value={ext.measureTo} onChange={(e) => setExt({ ...ext, measureTo: e.target.value as Measure })}>
                  <option value="faces">Faces</option>
                  <option value="core">Core</option>
                  <option value="axes">Axes</option>
                </select></FrameRow>
                {minOpening(ext, setExt)}
                <FrameRow label="Strings on one line per side" title="Every string of a building side (its facades facing the same way) on one line, past the outermost facade; the recessed parts get longer extension lines"><input type="checkbox" data-dim-align-sides checked={!!ext.alignSides} onChange={(e) => setExt({ ...ext, alignSides: e.target.checked })} /></FrameRow>
              </div>
            </>) : (<>
              <p className="muted small">Strings, from the side inward</p>
              <StringList items={room.strings} labels={ROOM_LABEL} onChange={(strings) => setRoom({ ...room, strings })} />
              <div className="dframe-group-body">
                {common(room, setRoom)}
                <FrameRow label="Measure to" title="The walls' faces, or in a room with a room finish the finish's faces (its walls' finish at the floor taken in, as the room's area is); a room without a finish is measured to its walls"><select data-dim-room-measure value={room.measureTo ?? 'faces'} onChange={(e) => setRoom({ ...room, measureTo: e.target.value as RoomMeasure })}>
                  <option value="faces">The walls' faces</option>
                  <option value="finishes">The finished faces</option>
                </select></FrameRow>
                {minOpening(room, setRoom)}
                <FrameRow label="Chain rooms in a row" title="Room strings on one line become one chain across the walls between the rooms, the walls' thicknesses as its segments"><input type="checkbox" data-dim-room-chains checked={!!room.roomChains} onChange={(e) => setRoom({ ...room, roomChains: e.target.checked })} /></FrameRow>
                <FrameRow label="Wall thickness at the ends" title="Each string goes on through the exterior wall at its ends, to its outside face, core or axis as Measure to (Exterior dimensions) says"><input type="checkbox" data-dim-room-chain-ends checked={!!room.roomChainEnds} onChange={(e) => setRoom({ ...room, roomChainEnds: e.target.checked })} /></FrameRow>
                <FrameRow label="No duplicate strings" title="A string another already says (across a shared wall, or on the room's opposite side) is left out; the one to the left or below stays, unless the other has more points"><input type="checkbox" data-dim-room-dedupe checked={!!room.roomDedupe} onChange={(e) => setRoom({ ...room, roomDedupe: e.target.checked })} /></FrameRow>
              </div>
            </>)}
            <p className="muted small">Generated dimensions</p>
            <div className="dframe-group-body" data-dim-generated>
              <FrameRow label="Keep generated dimensions up to date" title="Exterior and room dimensions made again by every change of their walls, openings or rooms, in the same undo step: only the groups that change. What you did to them stays (a value moved, a point or a string taken out, the group moved). Off: they change only when you run them again"><input type="checkbox" data-dim-live checked={keepLive} onChange={(e) => setKeepLive(e.target.checked)} /></FrameRow>
            </div>
            {placement && (<>
              <p className="muted small">Text placement, for every dimension whose style says as the project</p>
              <div className="dframe-group-body" data-dim-placement>
                <FrameRow label="Automatic text placement" title="A value that does not fit between its witness lines moves just outside its segment, or above and below the line in turn, clear of the other values of the view; a value you dragged keeps its place"><input type="checkbox" data-dim-auto-text checked={placement.dimAutoText} onChange={(e) => setPlacement({ ...placement, dimAutoText: e.target.checked })} /></FrameRow>
                <FrameRow label="Leader when moved beyond (mm on paper)" title="A value moved further than this from its place gets a leader to its segment"><NumberField min={0} max={100} value={placement.dimTextLeader} testId="dim-text-leader" readOnly={!placement.dimAutoText}
                  onCommit={(n) => { if (n != null) setPlacement({ ...placement, dimTextLeader: n }); }} /></FrameRow>
              </div>
            </>)}
          </>)}
        </div>
        <DialogFooter mode="commit"
          onClose={close}
          primary={{ label: 'Save', 'data-dim-save': true, disabled: !ext || !room, onClick: () => void save() }}
          extra={<><button type="button" data-dim-reset disabled={!rules} onClick={reset}>Reset to defaults</button></>} />
      </div>
    </div>
  );
}
