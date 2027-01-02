/**
 * The IFC export's options, one object and one set of fields for File → Export IFC (ExchangeExportDialog) and Export selected
 * objects (ExportSelectionDialog, GitHub issue #197, decision 1611): the schema, the parts, the geometry, the type properties,
 * mirrored doors, lintels, roofs one slab per slope, floors of parts with their plain body, owner history and the rest. The engine
 * reads them alike for both (IfcExportOptions.From). The last choice is kept for the session, so a selection goes out with the same
 * options as the whole project did (and WBLOCK's command line takes them too); owner history always starts from the project's setting.
 * A selection's file leaves out what is the whole project's: Bonsai's styles and the structural analysis view.
 */

import { execute, useSession } from '../../engine/session';
import { isDesktop } from '../../engine/files';
import { parseDecimal } from '../../shell/parseDecimal';
import { ownerHistoryOf, ownerHistoryRequest } from './ifcOwnerHistory';

export interface IfcOptions {
  schema: string;
  detail: string;
  geometry: string;
  simplify: boolean;
  /** Millimetres, as typed. */
  tolerance: string;
  /** Bonsai's drawing styles beside the IFC (decision 495), on the desktop; the whole project's export only. */
  bonsai: boolean;
  /** The analytical model and the loads as an IFC Structural Analysis View (docs/plan-fem.md §8.7); the whole project's export only. */
  structural: boolean;
  /** A type's properties also on each of its elements (issue #30). */
  typeProps: boolean;
  spaceBrep: boolean;
  roofSlopes: boolean;
  floorBody: boolean;
  /** Issue #188: the plain body out to the outer faces of the floor's edge beams. */
  floorEdgeBeams: boolean;
  /** Pset_…Common.LoadBearing also where only the rule says it (docs/plan-structural-usage.md). */
  derivedLoadBearing: boolean;
  /** Studio solids known exactly as IfcAdvancedBrep (docs/plan-studio-freeform.md §9). */
  advancedBrep: boolean;
  /** A mirrored door or window an occurrence of its own type, its hand in its OperationType (issue #141). */
  mirroredSameType: boolean;
  /** Lintels IfcBeam LINTEL of their own with a type and their quantities (issue #150). */
  lintelBeams: boolean;
  /** Every design option written, each an IfcGroup of its elements (docs/plan-design-options.md, O5); off: the primary options only. */
  allOptions: boolean;
  /** An IfcOwnerHistory every rooted entity refers to (forum topic 387, issue 138): the project's setting, kept on it when the export runs. */
  ownerHistory: boolean;
}

export const DEFAULT_IFC_OPTIONS: Omit<IfcOptions, 'ownerHistory'> = {
  schema: 'IFC4', detail: 'group', geometry: 'brep', simplify: false, tolerance: '2', bonsai: false, structural: false, typeProps: false,
  spaceBrep: false, roofSlopes: false, floorBody: false, floorEdgeBeams: false, derivedLoadBearing: false, advancedBrep: false,
  mirroredSameType: false, lintelBeams: false, allOptions: false,
};

/** The options last used in this session (either dialog), owner history aside. */
let last: Omit<IfcOptions, 'ownerHistory'> = { ...DEFAULT_IFC_OPTIONS };

/** Where a dialog starts: the last options used, owner history the project's setting. */
export function startingIfcOptions(): IfcOptions {
  return { ...last, ownerHistory: ownerHistoryOf(useSession.getState().nodes) };
}

/** Whether the options can be sent: a tolerance above 0 when simplifying. */
export function ifcOptionsValid(o: IfcOptions): boolean {
  const mm = parseDecimal(o.tolerance, { min: 0, max: 100 }) ?? NaN;
  return !o.simplify || (Number.isFinite(mm) && mm > 0);
}

/** The engine's arguments for the options (project.exportIfc, project.exportSelection); what is off is not sent, as before. */
export function ifcOptionArgs(o: IfcOptions, selection = false): Record<string, unknown> {
  const mm = parseDecimal(o.tolerance, { min: 0, max: 100 }) ?? NaN;
  return {
    schema: o.schema, detail: o.detail, geometry: o.geometry, ownerHistory: o.ownerHistory,
    ...(o.simplify && Number.isFinite(mm) && mm > 0 ? { tolerance: mm / 1000 } : {}),
    ...(!selection && o.bonsai && isDesktop() ? { bonsaiStyles: true } : {}),
    ...(!selection && o.structural ? { structural: true } : {}),
    ...(o.typeProps ? { typePropertiesOnOccurrences: true } : {}),
    ...(o.spaceBrep ? { spaceBrep: true } : {}),
    ...(o.roofSlopes ? { roofSlopes: true } : {}),
    ...(o.floorBody && o.detail === 'group' ? { floorBody: true, ...(o.floorEdgeBeams ? { floorBodyEdgeBeams: true } : {}) } : {}),
    ...(o.mirroredSameType ? { mirroredSameType: true } : {}),
    ...(o.lintelBeams ? { lintelBeams: true } : {}),
    ...(o.derivedLoadBearing ? { derivedLoadBearing: true } : {}),
    ...(o.advancedBrep ? { advancedBrep: true } : {}),
    ...(o.allOptions && hasOptionSets() ? { allOptions: true } : {}),
  };
}

/** Whether the project has design option sets (the `options` module's entities): only then is the choice of which options offered. */
export function hasOptionSets(): boolean {
  for (const n of useSession.getState().nodes.values()) if (n.type === 'LapinOptionSet') return true;
  return false;
}

/** Before an export runs: the options kept for the session, and owner history kept on the project when it changed (one undo step). */
export async function commitIfcOptions(o: IfcOptions): Promise<void> {
  const { ownerHistory, ...rest } = o;
  last = rest;
  const owner = ownerHistoryRequest(ownerHistory, ownerHistoryOf(useSession.getState().nodes));
  if (owner.save) await execute('project.setIfcOwnerHistory', { on: ownerHistory });
}

/** The options' fields (a `dl.fields`' rows); `selection` leaves out what only the whole project's file has. */
export function IfcOptionFields({ value: o, onChange, selection = false }: { value: IfcOptions; onChange: (o: IfcOptions) => void; selection?: boolean }) {
  const set = (patch: Partial<IfcOptions>) => onChange({ ...o, ...patch });
  const check = { width: 'auto', marginInlineEnd: 6 } as const;
  return (
    <>
      <dt>Schema</dt>
      <dd><select value={o.schema} onChange={(e) => set({ schema: e.target.value })}>
        <option value="IFC4">IFC4: read everywhere</option>
        <option value="IFC4X3">IFC4X3: terrain and infrastructure as IFC 4.3 names them</option>
      </select></dd>
      <dt title="A layered wall's layers, a window's frame and glass: parts under their element, or one body each">Parts</dt>
      <dd><select value={o.detail} onChange={(e) => set({ detail: e.target.value })}><option value="group">grouped under their element</option><option value="simple">one body each</option></select></dd>
      <dt>Geometry</dt>
      <dd><select className="export-geometry" value={o.geometry} onChange={(e) => set({ geometry: e.target.value })}>
        <option value="brep">faceted B-rep: exact, a face entity per face</option>
        <option value="faceset">face sets: the same faces, a much smaller file</option>
      </select></dd>
      {!selection && isDesktop() && (
        <>
          <dt title="Bonsai (BlenderBIM) draws its drawings with a CSS stylesheet: the project's materials (cut hatches, fills), pens and text written beside the IFC as name.css and name-patterns.svg, and named in the file so Bonsai's new drawings take them">Bonsai drawing styles</dt>
          <dd><label><input type="checkbox" data-testid="export-bonsai" style={check} checked={o.bonsai} onChange={(e) => set({ bonsai: e.target.checked })} /> a stylesheet and its hatches beside the file</label></dd>
        </>
      )}
      <dt title="A type's property sets (Pset_WallCommon.IsExternal on the wall type) also written on each element of the type, for programs that read only the element; an element's own value wins">Type properties</dt>
      <dd><label><input type="checkbox" data-testid="export-type-properties" style={check} checked={o.typeProps} onChange={(e) => set({ typeProps: e.target.checked })} /> Also write type properties on each occurrence</label></dd>
      <dt title="A door or window flipped on one axis written as an occurrence of its own type, its hand said by its own OperationType and panels; unticked, it is of the type's mirror image, a type of its own named '… (mirrored)'">Mirrored doors and windows</dt>
      <dd><label><input type="checkbox" data-testid="export-mirrored-same-type" style={check} checked={o.mirroredSameType} onChange={(e) => set({ mirroredSameType: e.target.checked })} /> Mirrored doors keep the same type (the hand only in OperationType)</label></dd>
      <dt title="Each lintel an IfcBeam LINTEL of its own under its wall, also with one body each, with its Qto_BeamBaseQuantities, and typed: by its beam type, else by a generic IfcBeamType LINTEL by its name and material">Lintels</dt>
      <dd><label><input type="checkbox" data-testid="export-lintel-beams" style={check} checked={o.lintelBeams} onChange={(e) => set({ lintelBeams: e.target.checked })} /> Lintels as their own beams</label></dd>
      <dt title="LoadBearing in each element's Pset_…Common also where nothing says it, from the rule: a wall unless it is a partition, floors, roofs, columns, beams and footings; the elements whose Structural tick or LoadBearing property says it are written so either way">Load-bearing</dt>
      <dd><label><input type="checkbox" data-testid="export-derived-load-bearing" style={check} checked={o.derivedLoadBearing} onChange={(e) => set({ derivedLoadBearing: e.target.checked })} /> Write derived LoadBearing</label></dd>
      {!selection && (
        <>
          <dt title="The analytical model (bearing walls, floors, columns and beams as structural members) with the load cases, the loads and the combinations, as an IFC Structural Analysis View">Structural analysis</dt>
          <dd><label><input type="checkbox" data-testid="export-structural" style={check} checked={o.structural} onChange={(e) => set({ structural: e.target.checked })} /> Structural analysis view (analytical model and loads)</label></dd>
        </>
      )}
      <dt title="Export IfcSpace geometry as faceted B-rep (or face set) instead of SweptSolid extrusions, for IFC readers such as CYPECAD MEP that fail on extruded space profiles">Spaces</dt>
      <dd><label><input type="checkbox" data-testid="export-space-brep" style={check} checked={o.spaceBrep} onChange={(e) => set({ spaceBrep: e.target.checked })} /> export as faceted B-rep (instead of SweptSolid)</label></dd>
      <dt title="A sloped roof's covering (its deck, its layers) written as one IfcSlab ROOF per slope under the IfcRoof, for IFC readers such as CYPECAD MEP that fit one plane to each slab; timber, gutters and downpipes as before">Roofs</dt>
      <dd><label><input type="checkbox" data-testid="export-roof-slopes" style={check} checked={o.roofSlopes} onChange={(e) => set({ roofSlopes: e.target.checked })} /> one slab per slope</label></dd>
      {o.detail === 'group' && (
        <>
          <dt title="A floor made of parts (beam and block, timber, CLT) also gets a plain body of its own, its outline extruded by its depth, beside its parts, for IFC readers such as CYPECAD MEP that skip a floor with no body of its own">Floors of parts</dt>
          <dd><label><input type="checkbox" data-testid="export-floor-body" style={check} checked={o.floorBody} onChange={(e) => set({ floorBody: e.target.checked })} /> also a plain body: the outline extruded by the floor's depth</label></dd>
          {o.floorBody && (
            <>
              <dt title="The plain body reaches the outer faces of the beams along the floor's edges (edge beams round a beam-and-block floor), for IFC readers such as CYPECAD MEP that take the floor by its plain body only. The body then overlaps those beams in the file; the floor's parts, the beams and all quantities stay as they are">Edge beams</dt>
              <dd><label><input type="checkbox" data-testid="export-floor-edge-beams" style={check} checked={o.floorEdgeBeams} onChange={(e) => set({ floorEdgeBeams: e.target.checked })} /> the plain body covers the floor's edge beams (it overlaps them)</label></dd>
            </>
          )}
        </>
      )}
      <dt title="One IfcOwnerHistory that every object, type, relationship and property set refers to: the owning user from the project information (author, designer), the application Lapin and its version, the export's time. IFC4 leaves it optional; some programs (CYPECAD MEP) stop on a file without it. Kept with the project">Owner history</dt>
      <dd><label><input type="checkbox" data-testid="export-owner-history" style={check} checked={o.ownerHistory} onChange={(e) => set({ ownerHistory: e.target.checked })} /> write IfcOwnerHistory (Lapin and its version)</label></dd>
      {hasOptionSets() && (
        <>
          <dt title="Each design option set's options: only the primary ones, the design as it stands (the default), or every option, each an IfcGroup named after its set and option holding its elements. Viewers draw every option over one another; Lapin reads the sets back">Design options</dt>
          <dd><select data-testid="export-design-options" value={o.allOptions ? 'all' : 'primary'} onChange={(e) => set({ allOptions: e.target.value === 'all' })}>
            <option value="primary">primary options only</option>
            <option value="all">every option, each an IfcGroup</option>
          </select></dd>
        </>
      )}
      <dt title="Studio solids Lapin knows exactly (primitives, extrusions of lines and arcs, revolutions, smooth lofts, closed SubDs) written as IfcAdvancedBrep on planes, cylinders, cones, spheres, tori and B-spline surfaces instead of facets; the rest as before">Exact surfaces</dt>
      <dd><label><input type="checkbox" data-testid="export-advanced-brep" style={check} checked={o.advancedBrep} onChange={(e) => set({ advancedBrep: e.target.checked })} /> Studio solids as advanced B-rep on their exact surfaces</label></dd>
      <dt>Simplify</dt>
      <dd><label><input type="checkbox" className="export-simplify" style={check} checked={o.simplify} onChange={(e) => set({ simplify: e.target.checked })} /> fewer triangles where a body is meshed, never further from it than the tolerance</label></dd>
      {o.simplify && (
        <>
          <dt>Tolerance (mm)</dt>
          <dd><input className="export-tolerance" inputMode="decimal" value={o.tolerance} onChange={(e) => set({ tolerance: e.target.value })} /></dd>
        </>
      )}
    </>
  );
}
