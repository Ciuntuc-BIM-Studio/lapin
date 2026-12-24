/**
 * A curtain wall in the inspector: its type (and the configurator), its length along its axis, how many of its type there are;
 * its reference line and Flip (decision 1174); its grid's lock, the grid board and Reset grid (decision 1175).
 */

import { Boxes, FlipHorizontal2, Grid3x3, LayoutGrid, Lock, LockOpen, Mountain, RotateCcw, Settings2 } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { ofClass, relatedOf, typeOf } from '../../engine/model';
import type { NodeDto } from '../../engine/protocol';
import { arcLength, arcOf } from '../../viewport/arc';
import { lengthText } from '../../engine/unitsStore';
import { sameKind } from '../../shell/params';
import { openWallProfile } from './wallProfileBoard';
import { LengthField } from '../../shell/cells';
import { gridLock, keptCurtainLine, type CurtainLine } from './curtainGrid';

export function CurtainWallSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const model = { nodes, relations };
  const type = typeOf(model, node.id);
  const c = arcOf(node.props);
  const kept = keptCurtainLine(node.props);
  const lock = gridLock(node.props);
  const setLine = (line: CurtainLine, offset = kept.offset) => void execute('architecture.setCurtainWallReference', { ids: sameKind(node), kind: line, ...(line === 'offset' ? { offset } : {}) });
  return (
    <div className="layers">
      <label className="type-pick">
        <span className="eyebrow">Type</span>
        <span className="row">
          <select value={type?.id ?? ''} disabled={!node.editable} onChange={(e) => void execute('architecture.setCurtainWallType', { ids: sameKind(node), typeId: e.target.value })}>
            {ofClass(model, 'IfcCurtainWallType').map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
          </select>
          <button type="button" className="icon" title="Curtain walls…" aria-label="Curtain walls…" onClick={() => useUi.setState({ dialog: 'curtainWalls', curtainTypeId: type?.id ?? null })}><Settings2 size={14} /></button>
        </span>
      </label>
      {node.editable && (
        <span className="row" style={{ gap: 6 }}>
          <button type="button" className="btn" data-action="curtain-profile" title="Its boundary drawn in elevation: a gable, a slope, steps; the grid, panels and mullions follow" onClick={() => void openWallProfile(node.id)}>
            <Mountain size={14} />Profile…
          </button>
          <button type="button" className="btn" data-action="curtain-members" title="Chosen mullions and transoms with a profile of their own, turned, aligned or offset" onClick={() => useUi.setState({ dialog: 'curtainMembers', selection: node.id })}>
            <Boxes size={14} />Members…
          </button>
          <button type="button" className="btn" data-action="curtain-cells" title="Chosen cells with a panel type of their own, or a door or window in them" onClick={() => useUi.setState({ dialog: 'curtainCells', selection: node.id })}>
            <LayoutGrid size={14} />Panels, doors and windows…
          </button>
          {Array.isArray(node.props.topProfile) && <button type="button" className="btn" title="Flat on top again" onClick={() => void execute('architecture.setCurtainWallProfile', { ids: [node.id], top: null })}>Flat top</button>}
          <button type="button" className="btn" data-action="curtain-flip" title="Out of the building to the other side; one that keeps a face as its reference line turns round it" onClick={() => void execute('architecture.flipCurtainWall', { ids: sameKind(node) })}>
            <FlipHorizontal2 size={14} />Flip
          </button>
        </span>
      )}
      {node.editable && (
        <span className="row" style={{ gap: 6 }}>
          <button type="button" className={`btn${lock.unlocked ? ' on' : ''}`} data-action="curtain-grid-lock" aria-pressed={lock.unlocked}
            title={lock.unlocked ? 'Lock the grid again: its edits are kept, safe from a stray drag' : 'Unlock the grid: drag its lines in plans, elevations and 3D, merge cells, add divisions; the rest keeps following the type'}
            onClick={() => void execute('architecture.setCurtainGridLock', { ids: sameKind(node), unlocked: !lock.unlocked })}>
            {lock.unlocked ? <LockOpen size={14} /> : <Lock size={14} />}{lock.unlocked ? 'Grid unlocked' : 'Unlock grid'}
          </button>
          <button type="button" className="btn" data-action="curtain-grid" title="Its grid in elevation: drag lines, merge and split cells, add or remove divisions" onClick={() => useUi.setState({ dialog: 'curtainGrid', selection: node.id })}>
            <Grid3x3 size={14} />Grid…
          </button>
          {lock.edits && (
            <button type="button" className="btn" data-action="curtain-grid-reset" title="Every grid edit dropped: the grid as its type lays it" onClick={() => void execute('architecture.resetCurtainGrid', { ids: sameKind(node) })}>
              <RotateCcw size={14} />Reset grid
            </button>
          )}
        </span>
      )}
      <dl className="fields">
        <dt title="The line the curtain wall is snapped and dragged by, and grows round when its type changes. Changing it moves the line, not the wall.">Reference line</dt>
        <dd>
          <select value={kept.line} disabled={!node.editable} data-testid="curtain-reference" onChange={(e) => setLine(e.target.value as CurtainLine)}>
            <option value="centre">Centre (the axis)</option>
            <option value="exteriorFace">Exterior face</option>
            <option value="interiorFace">Interior face</option>
            <option value="offset">Offset from the centre</option>
          </select>
        </dd>
        {kept.line === 'offset' && (
          <>
            <dt title="Positive to the left of its direction, negative to the right (its exterior)">Offset</dt>
            <dd><LengthField metres={kept.offset} testId="curtain-reference-offset" readOnly={!node.editable} onCommit={(m) => { if (m != null) setLine('offset', m); }} /></dd>
          </>
        )}
        {/* Its top under a roof (forum topic 332): attached with Attach to roof, its panels, mullions and head following the slopes. */}
        <dt title="Attach to roof (Architecture → Joins) with the curtain wall selected, then the roof or the body over it">Top under a roof</dt>
        <dd>
          {node.props.roofTop === 'attach'
            ? <span className="row" style={{ gap: 6 }}>
                <span data-no-i18n>{(Array.isArray(node.props.roofIds) ? (node.props.roofIds as string[]) : []).map((id) => nodes.get(id)?.name ?? id).join(', ')}</span>
                {node.editable && <button type="button" className="btn small" data-action="curtain-detach-roof" onClick={() => void execute('architecture.detachFromRoof', { ids: sameKind(node) })}>Detach</button>}
              </span>
            : <span className="muted">none</span>}
        </dd>
        <dt>Length</dt><dd className="num">{c ? lengthText(arcLength(c)) : '—'}</dd>
        <dt>Of its type</dt><dd className="num">{type ? relatedOf(model, type.id, 'IfcRelDefinesByType').length : 0}</dd>
        <dt>Doors</dt><dd className="num">{relatedOf(model, node.id, 'IfcRelAggregates').filter((d) => d.type === 'IfcDoor').length}</dd>
        <dt>Windows</dt><dd className="num">{relatedOf(model, node.id, 'IfcRelAggregates').filter((d) => d.type === 'IfcWindow').length}</dd>
      </dl>
    </div>
  );
}
