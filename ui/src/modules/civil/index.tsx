/**
 * Civil and site: the terrain from a survey file, from LandXML or flat; its
 * contours; platforms and ditches levelled or dug into it with their cut and
 * fill; the brush that works the ground; paths, retaining walls and
 * plantings that stand on it (docs/spec-site.md).
 */

import { PROFILE_VIEW, ProfileViewSection } from './ProfileViewSection';
import { create } from 'zustand';
import { activate } from '../../platform/modules';
import { pulldownTool, splitTool } from '../../shell/pulldown';
import { phrase, promptText } from '../../shell/prompts';
import { ask, choiceField } from '../../shell/AskBox';
import { BrickWall, Cloud, Combine, Globe, Landmark, TrainFrontTunnel as TunnelIcon, Crop, Hexagon, Layers, MousePointerClick, PenLine, Scissors, Building2, Crosshair, FileDown, FileUp, Fence, Image as ImageIcon, ImagePlus, Map as MapIcon, MapPin, Mountain, MoveVertical, Paintbrush, Route, Shovel, Spline, Sprout, TreeDeciduous, TrendingDown, Waves } from 'lucide-react';
import { PlatformIcon, TerrainIcon } from '../../icons';
import type { Grip, Grip3D, GripView, LapinModule, RefLine, ToolDef, Vec2 } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import { registerContinuable, withContinue } from '../../viewport/cad/continuePath';
import { curvedOutlineGrips, holeGrips, outlineGrips, outlineRef, toPairs } from '../../viewport/gripKit';
import { arcsOf, edgeMiddles, fromPairs, insertVertex, moveVertex, removeVertex } from '../../viewport/contour';
import { PlainShapeBar, toggleOutlineArcs, PLAIN_OUTLINE_METHODS } from '../../viewport/outlineShape';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { formatLength, levelUnit, parseLevel, unitName } from '../../engine/unitsStore';
import { downloadLandXml, pickBinary, pickText, pickFiles } from './survey';
import { datumOf } from './surveyPoints';
import { confirmGeo, confirmRw5 } from './geoConfirm';
import { codeFields, codeUses, sameCodes, type CodeUse, type JobCode } from './surveyCodes';
import { lineFields, lineUses, readLines, settleLines, type LineArgs } from './lineCodes';
import { bandOk, overArgs, overFields, terrainsBut } from './surveyOver';
import { undulationOf } from './surveyTable';
import { useLang } from '../../i18n';
import { TerrainSection } from './TerrainSection';
import { breakline } from './breakline';
import { FeatureLineSection } from './FeatureLineSection';
import { profileOnLine, sectionLine } from './profileTools';
import { GradingSection, gradeBetweenEdges, gradeRoad, gradedArea, slopeToGround } from './gradingTools';
import { ProfilePanel } from './ProfilePanel';
import { ProfilePlanOverlay } from './ProfilePlanOverlay';
import { contourAt, dragContour, featureLine, featureLineGrips, featureLineGrips3d } from './featureLineTools';
import { EarthworkSection, PathSection, PlantingSection, RetainingWallSection, TunnelLiningSection } from './SiteSections';
import { isDitch, setBrush, useBrush, useTerrainEdit, type BrushKind } from './prefs';
import { doubleClickHandlers } from '../../platform/scope';
import { doubleClickEditsOn } from '../../viewport/doubleClickEdit';
import { MAX_POINT_GRIPS, decorateCornerGrips, terrainPlanPointGrips, terrainPointGrips } from './pointGrips';
import { spotGrips } from './spotLevels';
import { useCamera } from '../../viewport/camera';
import { EntourageSection, entourage, entourageArea, entourageRow, useBillboardEntries, useEntouragePrefs } from './entourage';
import { lazyPart } from '../../platform/lazyPart';
import { HardscapeSection, hardscape, hardscapeGrips, hardscapeGrips3d, hardscapeRefs, hardscapeSlope, similarHardscape, useHardscapeTypeEdit } from './hardscapeTools';
import { ChannelSection, KerbOrStandaloneSection, activateTool, alongLine, channel, channelAlong, channelGrips, kerb, kerbAlong, kerbGrips, similarChannel, similarKerb } from './channelTools';
import { drawPortalPath, openPortal, placePortal, placePortalOnRoad } from './portalTools';
import { drawTunnelAxis, linkTunnelToAxis, openTunnel, placeTunnelOnAxis } from './tunnelTools';

// Fetched the first time each is opened (platform/lazyPart.tsx).
const BrushDialog = lazyPart(() => import('./BrushDialog').then((m) => m.BrushDialog), { title: 'Terrain brush' });
const CorridorDialog = lazyPart(() => import('./CorridorDialog').then((m) => m.CorridorDialog), { title: 'Corridor' });
const HardscapeTypesDialog = lazyPart(() => import('./HardscapeTypesDialog').then((m) => m.HardscapeTypesDialog), { title: 'Hardscape types' });
const EntourageKindsDialog = lazyPart(() => import('./EntourageKindsDialog').then((m) => m.EntourageKindsDialog), { title: 'Entourage kinds' });
const PortalDialog = lazyPart(() => import('./PortalDialog').then((m) => m.PortalDialog), { title: 'Portal or abutment' });
const TunnelDialog = lazyPart(() => import('./TunnelDialog').then((m) => m.TunnelDialog), { title: 'Tunnel lining' });
const MapImportDialog = lazyPart(() => import('./MapImportDialog').then((m) => m.MapImportDialog), { title: 'Import from map' });
const PlantCatalogueDialog = lazyPart(() => import('./PlantCatalogueDialog').then((m) => m.PlantCatalogueDialog), { title: 'More species' });
const SurveyCodesDialog = lazyPart(() => import('./SurveyCodesDialog').then((m) => m.SurveyCodesDialog), { title: 'Survey codes' });
const SurveyPointsDialog = lazyPart(() => import('./SurveyPointsDialog').then((m) => m.SurveyPointsDialog), { title: 'Survey points' });
const TerrainPointsDialog = lazyPart(() => import('./TerrainPointsDialog').then((m) => m.TerrainPointsDialog), { title: 'Terrain from points' });

const refuseDatum = () => notify('That elevation does not read: type a number in the project\'s unit (empty: the suggested one).');

/**
 * A terrain from known points (in-app report #378): typed, pasted or opened from a survey file in one box, and the surveyed
 * elevation of the project's ±0.00 (TerrainPointsDialog). It opened a file picker only before.
 */
const terrainFromFile: ToolDef = {
  id: 'civil.terrain', label: 'Terrain from points', icon: TerrainIcon, shortcut: 'TP',
  run: () => useUi.setState({ dialog: 'terrainPoints' }),
};

/** Terrains from a LandXML file: each surface of it. */
const terrainFromLandXml: ToolDef = {
  id: 'civil.landxml', label: 'Terrain from LandXML', icon: FileUp,
  run: () => void pickText('.xml,.landxml').then(async (file) => {
    if (!file) return;
    const answer = await promptText('The surveyed elevation of the project\'s ±0.00 ({unit}):', '0', { unit: unitName(levelUnit()) });
    if (answer == null) return;
    const datum = datumOf(answer, 0);
    if (datum === null) { refuseDatum(); return; }
    const storeyId = useUi.getState().storeyId;
    const r = await execute('civil.importLandXml', { text: file.text, datum, ...(storeyId ? { storeyId } : {}) }) as { ids: string[] } | null;
    if (r) notify(`${r.ids.length} terrain(s) from ${file.name}.`);
  }),
};

/**
 * A terrain from a GNSS controller's job in RW5 (issue #293: CHC LandStar, Carlson SurvCE/SurvPC): the codes chosen go into the
 * surface, shots less precise in height than the limit typed stay out; the job's own UTM zone places it.
 */
const terrainFromRw5: ToolDef = {
  id: 'civil.rw5', label: 'Terrain from GNSS job (RW5)', icon: Crosshair,
  run: () => {
    // The project the import was started in (its IfcProject's GlobalId), taken before the file is read: if another is opened
    // meanwhile (while the file is read or the questions are open), the job is not put into it (review of #325).
    const projectId = () => { for (const n of useSession.getState().nodes.values()) if (n.type === 'IfcProject') return n.id; return null; };
    const startedIn = projectId();
    void pickText('.rw5').then(async (file) => {
      if (!file) return;
      const job = await query<{ points: number; codes: JobCode[]; mapCrs?: string; ellipsoidal?: boolean }>('civil.rw5Codes', { text: file.text });
      if (!job) { notify('The file is not an RW5 job with stored points.'); return; }
      // What each code is: in the surface, drawn beside it, or left out; as the project's table has it, and kept in it when asked.
      let codes: { uses: Record<string, CodeUse>; remember: boolean } | undefined;
      // Its lines (a number and a letter in the code) are asked by name with the codes; then what looks like a coding mistake.
      const found = await readLines(file.text, useLang.getState().lang);
      const names = found?.names ?? [];
      const ofLines = new Set(found?.codes ?? []);
      const inJob = sameCodes(job.codes.filter((c) => !ofLines.has(c.code)));
      let lines: LineArgs | undefined;
      const mistakes = (found?.doubts.length ?? 0) > 0;
      if (names.length > 0 || mistakes || inJob.length > 1 || inJob.some((c) => c.use && c.use !== 'ground')) {
        const fields = codeFields(inJob);
        const picked = await ask(phrase('Terrain from GNSS job (RW5)'), [...fields.slice(0, -1), ...lineFields(names), ...fields.slice(-1)], { message: phrase('What are the points of each code?') });
        if (!picked) return;
        codes = codeUses(inJob, picked);
        const uses = lineUses(names, picked);
        if (!Object.values(codes.uses).includes('ground') && !Object.values(uses).some((u) => u === 'both' || u === 'foot')) { notify('No code goes into the surface: nothing to import.'); return; }
        if (found && (names.length > 0 || mistakes)) lines = { lineUses: uses, letters: { top: found.top, foot: found.foot } };
      }
      const limit = await promptText('Leave out shots less precise in height than ({unit}; empty: keep all):', '', { unit: 'm' });
      if (limit == null) return;
      const maxSigmaZ = limit.trim() === '' ? undefined : Number(limit.replace(',', '.'));
      // A finite length above 0: 1e309 reads as Infinity, which JSON sends as null (no limit), so it is refused here.
      if (maxSigmaZ !== undefined && !(Number.isFinite(maxSigmaZ) && maxSigmaZ > 0)) { notify('The precision limit is a length above 0 m (empty: keep all).'); return; }
      // After the limit: a shot it leaves out is out of its line too, which may put the line in doubt.
      if (lines) {
        const settled = await settleLines(file.text, phrase('Terrain from GNSS job (RW5)'), { ...lines, ...(maxSigmaZ !== undefined ? { maxSigmaZ } : {}) });
        if (!settled) return;
        lines = settled;
      }
      // Ellipsoidal heights only: the geoid's height there is typed, never guessed; left empty, the heights stay as surveyed.
      let undulation: number | undefined;
      if (job.ellipsoidal) {
        const typed = await promptText("The job's heights are ellipsoidal (no geoid on the controller). Type how high the geoid is over the ellipsoid there, in metres, to take it off them (empty: keep them as surveyed):", '');
        if (typed == null) return;
        const n = undulationOf(typed);
        if (n === null) { notify('The undulation is a number between -120 and 120 m (empty: keep the heights as surveyed).'); return; }
        undulation = n;
      }
      // Asked only when the file allows both; a job with no reference system is in local coordinates without a question.
      let placement: string | undefined;
      if (job.mapCrs) {
        const where = [{ value: 'map', label: `${phrase('Georeferenced')} (${job.mapCrs})` }, { value: 'local', label: phrase('Local coordinates') }];
        const way = await ask(phrase('Terrain from GNSS job (RW5)'), [choiceField('placement', phrase('Coordinates'), 'map', where)],
          { message: phrase('Do you want the survey georeferenced or in local coordinates?') });
        if (!way) return;
        placement = String(way.placement);
      }
      // Over a terrain that is there already, or beside it.
      let over: { over?: string; band?: number } = {};
      const there = terrainsBut(useSession.getState().nodes.values());
      if (there.length > 0) {
        const how = await ask(phrase('Terrain from GNSS job (RW5)'), overFields(there), {
          message: phrase('The project has a terrain already. Where the survey lies on it, the survey can take its place: the older terrain stays whole under it.'),
          check: (v) => (bandOk(v) ? null : { key: 'band', message: phrase('The blend band is between 0.5 and 500 m wide.') }),
        });
        if (!how) return;
        over = overArgs(how);
      }
      const args = { text: file.text, ...over, ...(codes ?? {}), ...(lines ?? {}), ...(placement ? { placement } : {}), ...(maxSigmaZ !== undefined ? { maxSigmaZ } : {}), ...(undulation !== undefined ? { undulation } : {}) };
      const geo = await confirmRw5(args);
      if (!geo) return;
      if (projectId() !== startedIn) { notify('Another project was opened meanwhile: the job was not imported.'); return; }
      const storeyId = useUi.getState().storeyId;
      const r = await execute('civil.importRw5', { ...args, ...geo, ...(storeyId ? { storeyId } : {}) }) as
        { points: number; leftByCode: number; features?: string[]; lines?: string[]; breaklines?: number; heldLines?: string[]; leftBySigma: string[]; ellipsoidal?: boolean; undulation?: number; localized?: boolean;
          over?: string; apart?: string; placement: 'map' | 'local'; crs?: string; fromGps?: boolean; fileSystem?: string; asProject?: boolean; surveyPointSet?: boolean; unreduced?: number } | null;
      if (!r) return;
      const nameOf = (id: string) => useSession.getState().nodes.get(id)?.name ?? '';
      // One notice: notify replaces the one before, so the counts and every warning go together, each part in the language chosen.
      notify([
        phrase(`Terrain from the job: ${r.points} points; left out: ${r.leftByCode} by code, ${r.leftBySigma.length} by precision.`),
        r.over ? phrase(`It wins over „${nameOf(r.over)}” where it lies.`) : r.apart ? phrase(`It does not lie over „${nameOf(r.apart)}”: it is a terrain of its own.`) : '',
        r.features?.length ? phrase(`Points drawn beside the surface: ${r.features.length}.`) : '',
        r.lines?.length ? phrase(`Lines drawn: ${r.lines.length}, breaklines of the surface: ${r.breaklines ?? 0}.`) : '',
        r.heldLines?.length ? phrase(`Kept out of the surface, in doubt or crossing another: ${r.heldLines.join(', ')}.`) : '',
        r.ellipsoidal ? phrase('The job\'s heights are ellipsoidal (no geoid on the controller): the terrain keeps them as surveyed.') : '',
        r.undulation !== undefined ? phrase("The geoid's height typed ({n} m) was taken off every height.", { n: r.undulation }) : '',
        // Where it was put and why, from what the file says: never deduced from the instrument.
        r.placement === 'map' ? phrase(`Georeferenced in ${r.crs}.`)
          : r.asProject ? phrase("Its numbers were read as the project's map coordinates: check that the survey is in the same system.")
            : phrase("In local coordinates: the points keep the file's numbers, with no coordinate system."),
        r.surveyPointSet ? phrase("The project had no place on the map: its survey point was set at the first point.") : '',
        r.fromGps ? phrase("Placed from the file's GPS positions; the heights are the file's.") : '',
        r.localized ? phrase("The job's grid is a local one (a localization, a scale point or a base on local coordinates).")
          : r.fileSystem ? phrase(`The file names the system “${r.fileSystem}”, which Lapin does not know.`) : '',
        r.unreduced ? phrase(`Total-station shots with only angles and distances, not computed and left out: ${r.unreduced}.`) : '',
      ].filter(Boolean).join(' '));
    });
  },
};

/** What a point surveyed under each code is, for this project's imports (issue #293, step 2). */
const surveyCodes: ToolDef = {
  id: 'civil.surveyCodes', label: 'Survey codes', icon: MapPin,
  run: () => useUi.setState({ dialog: 'surveyCodes' }),
};

/** Where an import landed, said once: the system and how many elements. */
const landed = (what: string, n: number) => notify(`${n} ${what} imported, in the project's coordinates (Manage → Location shows its system and survey point).`);

/** Survey points from a DXF drawing (POINTs with heights, blocks, heights written beside points, contour lines): a terrain. */
const terrainFromDxf: ToolDef = {
  id: 'civil.dxfPoints', label: 'Points from DXF', icon: MapPin,
  run: () => void pickBinary('.dxf').then(async (file) => {
    if (!file) return;
    // A question, not an edit: asked with query (run as a command it answered "Unknown command", desktop and browser alike).
    const layers = await query<{ layer: string; points: number }[]>('civil.dxfPointLayers', { data: file.data });
    if (!layers) { notify('The drawing could not be read as DXF.'); return; }
    let chosen: string[] | undefined;
    if (layers && layers.length > 1) {
      const answer = await promptText('Layers with surveyed points: {layers}.\nWhich to take (comma separated; empty: all)?', '', { layers: layers.map((l) => `${l.layer} (${l.points})`).join(', ') });
      if (answer == null) return;
      chosen = answer.split(',').map((x) => x.trim()).filter(Boolean);
    }
    const storeyId = useUi.getState().storeyId;
    // The file's coordinate system said or chosen first (forum topic 645): a DXF names none.
    const geo = await confirmGeo('dxfPoints', { data: file.data, ...(chosen?.length ? { layers: chosen } : {}) });
    if (!geo) return;
    const r = await execute('civil.importDxfPoints', { data: file.data, name: file.name, ...(chosen?.length ? { layers: chosen } : {}), ...geo, ...(storeyId ? { storeyId } : {}) }) as { points: number; crs?: string; unknownSystem?: boolean } | null;
    if (r?.unknownSystem) notify("Survey points imported with the file's own numbers: they look like map coordinates, but their system is not one Lapin knows (Stereo 70, Lambert-93, UTM, Web Mercator, WGS 84). Name it in Manage → Location, or convert the drawing first.");
    else if (r) landed('survey points', r.points);
  }),
};

/** GeoJSON: parcels (one polygon alone becomes the parcel), lines and points, converted to the project's coordinates. */
const geoJson: ToolDef = {
  id: 'civil.geojson', label: 'GeoJSON', icon: MapIcon,
  run: () => void pickText('.geojson,.json').then(async (file) => {
    if (!file) return;
    const storeyId = useUi.getState().storeyId;
    const geo = await confirmGeo('geoJson', { text: file.text });
    if (!geo) return;
    const r = await execute('civil.importGeoJson', { text: file.text, ...geo, ...(storeyId ? { storeyId } : {}) }) as { ids: string[] } | null;
    if (r) landed('feature(s)', r.ids.length);
  }),
};

/** CityJSON: the neighbouring buildings with their surfaces, at their place and height. */
const cityJson: ToolDef = {
  id: 'civil.cityjson', label: 'CityJSON', icon: Building2,
  run: () => void pickText('.json,.city.json').then(async (file) => {
    if (!file) return;
    const storeyId = useUi.getState().storeyId;
    const geo = await confirmGeo('cityJson', { text: file.text });
    if (!geo) return;
    const r = await execute('civil.importCityJson', { text: file.text, ...geo, ...(storeyId ? { storeyId } : {}) }) as { ids: string[] } | null;
    if (r) landed('building(s)', r.ids.length);
  }),
};

/** An orthophoto: a GeoTIFF, or a JPEG/PNG with its world file (.jgw, .pgw, .wld). */
const orthophoto: ToolDef = {
  id: 'civil.orthophoto', label: 'Orthophoto', icon: ImageIcon,
  run: () => void pickFiles('.tif,.tiff,.jpg,.jpeg,.png,.tfw,.jgw,.pgw,.wld,.jpgw,.pngw').then(async (files) => {
    if (!files.length) return;
    const tiff = files.find((f) => /\.tiff?$/i.test(f.file.name));
    const image = tiff ?? files.find((f) => /\.(jpe?g|png)$/i.test(f.file.name));
    const world = files.find((f) => /\.(tfw|jgw|pgw|wld|jpgw|pngw)$/i.test(f.file.name));
    if (!image) { notify('Pick a GeoTIFF, or a JPEG/PNG together with its world file.'); return; }
    if (!tiff && !world) { notify('Pick the image together with its world file (.jgw, .pgw or .wld): it says where the image lies.'); return; }
    const data = await toBase64(image.file);
    const mime = tiff ? 'image/tiff' : /png$/i.test(image.file.name) ? 'image/png' : 'image/jpeg';
    const storeyId = useUi.getState().storeyId;
    const worldFile = world ? await world.file.text() : undefined;
    const geo = await confirmGeo('orthophoto', { data, ...(worldFile ? { worldFile } : {}) });
    if (!geo) return;
    const r = await execute('civil.addOrthophoto', {
      data, mime, name: image.file.name.replace(/\.[^.]+$/, ''),
      ...(worldFile ? { worldFile } : {}),
      ...geo,
      ...(storeyId ? { storeyId } : {}),
    });
    if (r) notify('Orthophoto laid under the site.');
  }),
};

/** Interactive online map picker: terrain from elevation tiles + draped orthophoto. */
const fromMap: ToolDef = {
  id: 'civil.fromMap', label: 'From map…', icon: Globe,
  run: () => useUi.setState({ dialog: 'mapImport' }),
};

/**
 * A terrain from an elevation raster: a GeoTIFF DEM (.tif / .tiff, optionally with a .tfw world file) or an Esri ASCII grid
 * (.asc, optionally with the .prj beside it naming its system: forum topic 645). The file's coordinate system is said or
 * chosen first.
 */
const terrainFromDem: ToolDef = {
  id: 'civil.dem', label: 'DEM / GeoTIFF / ASC', icon: Mountain,
  run: () => void pickFiles('.tif,.tiff,.tfw,.wld,.asc,.prj').then(async (files) => {
    if (!files.length) return;
    const tiff = files.find((f) => /\.tiff?$/i.test(f.file.name));
    const asc = files.find((f) => /\.asc$/i.test(f.file.name));
    const world = files.find((f) => /\.(tfw|wld)$/i.test(f.file.name));
    const prj = files.find((f) => /\.prj$/i.test(f.file.name));
    if (!tiff && !asc) { notify('Pick a GeoTIFF DEM (.tif, .tiff) or an Esri ASCII grid (.asc).'); return; }
    const tolStr = await promptText('Vertical tolerance for TIN simplification ({unit}):', formatLength(0.25, levelUnit()), { unit: unitName(levelUnit()) });
    if (tolStr == null) return;
    const maxError = Math.max(0.01, parseLevel(tolStr) ?? 0.25);
    const source: Record<string, unknown> = tiff
      ? { data: await toBase64(tiff.file), ...(world ? { worldFile: await world.file.text() } : {}) }
      : { asc: await asc!.file.text(), ...(prj ? { prj: await prj.file.text() } : {}) };
    const geo = await confirmGeo('dem', source);
    if (!geo) return;
    const storeyId = useUi.getState().storeyId;
    const r = await execute('civil.importDem', {
      ...source, name: (tiff ?? asc)!.file.name.replace(/\.[^.]+$/, ''), maxError, ...geo,
      ...(storeyId ? { storeyId } : {}),
    }) as { points: number; gridWidth: number; gridHeight: number } | null;
    if (r) notify(`Terrain created from ${r.gridWidth}×${r.gridHeight} DEM (${r.points} TIN points).`);
  }),
};

/** A terrain from a grayscale heightmap image (PNG/JPEG) + min/max elevation + world file or size. */
const terrainFromHeightmap: ToolDef = {
  id: 'civil.heightmap', label: 'Heightmap', icon: ImageIcon,
  run: () => void pickFiles('.png,.jpg,.jpeg,.pgw,.jgw,.wld').then(async (files) => {
    if (!files.length) return;
    const image = files.find((f) => /\.(png|jpe?g)$/i.test(f.file.name));
    const world = files.find((f) => /\.(pgw|jgw|wld)$/i.test(f.file.name));
    if (!image) { notify('Pick a grayscale heightmap image (PNG or JPEG).'); return; }
    const rangeStr = await promptText('Min and max elevation (m, e.g. 0, 50):', '0, 50');
    if (rangeStr == null) return;
    const [minZ, maxZ] = rangeStr.split(/[\s,;]+/).map(Number);
    if (!Number.isFinite(minZ) || !Number.isFinite(maxZ) || maxZ <= minZ) { notify('Enter two numbers: min, max elevation (max > min).'); return; }
    let corners: [[number, number], [number, number], [number, number], [number, number]] | undefined;
    let worldFile: string | undefined;
    if (world) worldFile = await world.file.text();
    else {
      const sizeStr = await promptText('Ground width and height (m, e.g. 200, 200):', '200, 200');
      if (sizeStr == null) return;
      const [wM, hM] = sizeStr.split(/[\s,;]+/).map(Number);
      if (!(wM > 0 && hM > 0)) { notify('Enter positive width and height in metres.'); return; }
      corners = [[0, hM], [wM, hM], [wM, 0], [0, 0]];
    }
    const { decodeHeightmapImage } = await import('./mapTiles');
    const decoded = await decodeHeightmapImage(image.file, minZ, maxZ, 512);
    const storeyId = useUi.getState().storeyId;
    const r = await execute('civil.importDem', {
      width: decoded.width, height: decoded.height, heightsF32: decoded.heightsF32,
      name: image.file.name.replace(/\.[^.]+$/, ''),
      ...(worldFile ? { worldFile } : { corners }),
      ...(storeyId ? { storeyId } : {}),
    }) as { points: number } | null;
    if (r) notify(`Terrain created from heightmap (${r.points} TIN points).`);
  }),
};

/** A terrain from a linked LiDAR / point cloud (LAS, LAZ, E57, PLY, XYZ), filtering ASPRS Ground class 2 when present. */
const terrainFromPointCloud: ToolDef = {
  id: 'civil.pointCloudTerrain', label: 'From point cloud', icon: Cloud,
  run: async () => {
    const nodes = useSession.getState().nodes;
    const clouds = [...nodes.values()].filter((n) => n.type === 'LapinLink' && n.props.kind === 'pointcloud');
    if (clouds.length === 0) { notify('Link a point cloud first (Insert → Link point cloud, LAS/LAZ/E57/PLY/XYZ).'); return; }
    const selected = useUi.getState().selected;
    const link = clouds.find((c) => selected.includes(c.id)) ?? clouds[0];
    const info = await query<{ name: string; points: number; groundPoints: number; hasClassification: boolean }>('civil.pointCloudTerrainInfo', { linkId: link.id });
    if (!info) return;
    const groundNote = info.groundPoints >= 3 ? `${info.groundPoints.toLocaleString()} ground points` : `${info.points.toLocaleString()} points (no ground class)`;
    const stepStr = await promptText(`Point cloud „${info.name}” (${groundNote}).\nGrid step (m) for ground binning:`, '1');
    if (stepStr == null) return;
    const gridStep = Math.max(0.1, Number(stepStr.replace(',', '.')) || 1);
    const storeyId = useUi.getState().storeyId;
    const r = await execute('civil.terrainFromPointCloud', {
      linkId: link.id, gridStep, groundOnly: true,
      ...(storeyId ? { storeyId } : {}),
    }) as { points: number; sourcePoints: number; usedGroundClass: boolean } | null;
    if (r) notify(`Terrain created from ${r.sourcePoints.toLocaleString()} ${r.usedGroundClass ? 'ground ' : ''}point cloud points (${r.points} TIN points).`);
  },
};

/** Context building masses extracted from a linked classified LiDAR point cloud (ASPRS class 6). */
const buildingsFromPointCloud: ToolDef = {
  id: 'civil.pointCloudBuildings', label: 'Buildings from point cloud', icon: Building2,
  run: async () => {
    const nodes = useSession.getState().nodes;
    const clouds = [...nodes.values()].filter((n) => n.type === 'LapinLink' && n.props.kind === 'pointcloud');
    if (clouds.length === 0) { notify('Link a classified point cloud first (Insert → Link point cloud, LAS/LAZ).'); return; }
    const selected = useUi.getState().selected;
    const link = clouds.find((c) => selected.includes(c.id)) ?? clouds[0];
    const info = await query<{ name: string; buildingPoints?: number }>('civil.pointCloudTerrainInfo', { linkId: link.id });
    if (!info) return;
    if (!info.buildingPoints || info.buildingPoints < 3) { notify(`Point cloud „${info.name}” has no building-classified points (ASPRS class 6).`); return; }
    const stepStr = await promptText(`Point cloud „${info.name}” (${info.buildingPoints.toLocaleString()} building points).\nGrid resolution (m) for footprint extraction:`, '1');
    if (stepStr == null) return;
    const gridStep = Math.max(0.25, Number(stepStr.replace(',', '.')) || 1);
    const storeyId = useUi.getState().storeyId;
    const r = await execute('civil.buildingsFromPointCloud', {
      linkId: link.id, gridStep,
      ...(storeyId ? { storeyId } : {}),
    }) as { count: number } | null;
    if (r) notify(`Extracted ${r.count} context building(s) from point cloud.`);
  },
};

async function toBase64(f: File): Promise<string> {
  const bytes = new Uint8Array(await f.arrayBuffer());
  let s = '';
  for (let i = 0; i < bytes.length; i += 0x8000) s += String.fromCharCode(...bytes.subarray(i, i + 0x8000));
  return btoa(s);
}

/** Level ground where there is no survey: a rectangle in plan at an elevation. */
const flatTerrain: ToolDef = {
  id: 'civil.flatTerrain', label: 'Flat terrain', icon: Mountain, shortcut: 'TF',
  gesture: { kind: 'rectangle' },
  complete: async ({ points: [a, b] }, ctx) => {
    const answer = await promptText('The ground\'s elevation ({unit}, ±0.00 = 0):', '0', { unit: unitName(levelUnit()) });
    if (answer == null) return;
    await ctx.execute('civil.addFlatTerrain', { storeyId: ctx.storeyId, x1: a.x, y1: a.y, x2: b.x, y2: b.y, elevation: parseLevel(answer) ?? 0 });
  },
};

/** How a terrain drawn on an outline takes its heights: level at a height asked, or on the ground under it (T1). */
const useOutlineHeights = create<{ ground: boolean }>(() => ({ ground: false }));
function OutlineTerrainBar() {
  const ground = useOutlineHeights((s) => s.ground);
  return (
    <>
      <PlainShapeBar />
      <select className={`cad-layer${ground ? ' on' : ''}`} value={ground ? 'ground' : 'level'} data-testid="terrain-outline-heights" title="Level at a height you type, or on the ground of the terrain under it"
        onChange={(e) => useOutlineHeights.setState({ ground: e.target.value === 'ground' })}>
        <option value="level">At a height</option>
        <option value="ground">On the ground</option>
      </select>
    </>
  );
}

/** The ground's elevation asked: a number in the level unit, or empty (`empty` says what that means); undefined when cancelled or unread. */
async function askElevation(text: string, initial: string): Promise<number | null | undefined> {
  const answer = await promptText(text, initial, { unit: unitName(levelUnit()) });
  if (answer == null) return undefined;
  if (answer.trim() === '') return null;
  const v = parseLevel(answer);
  if (v == null || !Number.isFinite(v)) { refuseDatum(); return undefined; }
  return v;
}

/**
 * A terrain straight from an outline (T1, docs/plan-site-grading.md; forum topic 230): a polygon whose edges may be arcs
 * (Space), a rectangle or a circle; every vertex of it a point with a grip, level at the height typed or on the ground under it.
 */
const terrainOnOutline: ToolDef = {
  id: 'civil.terrainOutline', label: 'Terrain on outline', icon: Hexagon, shortcut: 'TO',
  gesture: { kind: 'polygon', shapes: true },
  options: OutlineTerrainBar,
  methods: PLAIN_OUTLINE_METHODS,
  space: toggleOutlineArcs,
  complete: async ({ points, arcs }, ctx) => {
    if (points.length < 3) return;
    const ground = useOutlineHeights.getState().ground;
    const z = ground ? null : await askElevation('The ground\'s elevation ({unit}, ±0.00 = 0):', '0');
    if (z === undefined) return;
    await ctx.execute('civil.addTerrainOnOutline', { storeyId: ctx.storeyId, points: points.map((p) => [p.x, p.y]), ...(arcs ? { arcs } : {}), ...(ground ? { ground: true } : { elevation: z ?? 0 }) });
  },
};

/** A terrain on the outline of what is picked: a room, a parcel, a terrain's parcel, a platform (at its level), or a closed drafted shape (Convert to…). */
const terrainOnPicked: ToolDef = {
  id: 'civil.terrainPicked', label: 'Terrain on picked outline', icon: MousePointerClick,
  gesture: { kind: 'pick', types: ['IfcSpace', 'LapinSiteFeature', 'IfcGeographicElement', 'IfcEarthworksCut', 'IfcAnnotation'] },
  complete: async ({ entity }, ctx) => {
    if (!entity) return;
    if (entity.type === 'IfcAnnotation') {
      const { convertPicked } = await import('../drafting/convert/convert');
      convertPicked(entity.id, 'terrainOutline');
      return;
    }
    // A platform gives its level; the others ask, empty taking the ground under it.
    const z = entity.type === 'IfcEarthworksCut' ? null : await askElevation('The ground\'s elevation ({unit}, ±0.00 = 0; empty: the ground under it):', '');
    if (z === undefined) return;
    const r = await ctx.execute('civil.addTerrainOnOutline', { fromId: entity.id, ...(z == null ? (entity.type === 'IfcEarthworksCut' ? {} : { ground: true }) : { elevation: z }) });
    if (r) notify('A terrain on the outline picked: each of its vertices is a point with a grip.');
  },
};

/** A point's elevation asked (model height, ±0.00 = 0), its present one offered; null when cancelled or unread. */
const askPointElevation = async (now: number): Promise<number | null> => (await askElevation('The point\'s elevation ({unit}, ±0.00 = 0):', formatLength(now, levelUnit()))) ?? null;

/** A spot level at a click: the designed ground's height, written on the plan beside a cross. */
const spot: ToolDef = {
  id: 'civil.spot', label: 'Spot level', icon: Crosshair, shortcut: 'SP',
  gesture: { kind: 'point' },
  complete: async ({ points: [p] }, ctx) => { await ctx.execute('civil.addSpot', { x: p.x, y: p.y }); },
};

/** The parcel: the property's boundary on the terrain, drawn dash-dotted with its area; its edges may be arcs (audit S4). */
const parcel: ToolDef = {
  id: 'civil.parcel', label: 'Parcel', icon: Fence, shortcut: 'PC',
  gesture: { kind: 'polygon', shapes: true },
  options: PlainShapeBar,
  space: toggleOutlineArcs,
  complete: async ({ points, arcs }, ctx) => {
    if (points.length < 3) return;
    await ctx.execute('civil.setParcel', { points: points.map((p) => [p.x, p.y]), ...(arcs ? { arcs } : {}) });
  },
};

/** An irregular boundary clipping the terrain's TIN (T1). */
const terrainBoundary: ToolDef = {
  id: 'civil.boundary', label: 'Terrain boundary', icon: Crop,
  gesture: { kind: 'polygon', shapes: true },
  options: PlainShapeBar,
  space: toggleOutlineArcs,
  complete: async ({ points, arcs }, ctx) => {
    if (points.length < 3) return;
    await ctx.execute('civil.setBoundary', { points: points.map((p) => [p.x, p.y]), ...(arcs ? { arcs } : {}) });
  },
};

/** A slope tag between two points on the terrain (T2). */
const slopeTag: ToolDef = {
  id: 'civil.slopeTag', label: 'Slope tag', icon: TrendingDown,
  gesture: { kind: 'twoPoints' },
  complete: async ({ points }, ctx) => {
    if (points.length < 2) return;
    await ctx.execute('civil.addSlope', { x1: points[0].x, y1: points[0].y, x2: points[1].x, y2: points[1].y });
  },
};

/** A material sub-region on the terrain without modifying elevation (T4). */
const subregion: ToolDef = {
  id: 'civil.subregion', label: 'Subregion', icon: Layers,
  gesture: { kind: 'polygon', shapes: true },
  options: PlainShapeBar,
  space: toggleOutlineArcs,
  complete: async ({ points, arcs }, ctx) => {
    if (points.length < 3) return;
    await ctx.execute('civil.addSubregion', { points: points.map((p) => [p.x, p.y]), ...(arcs ? { arcs } : {}) });
  },
};

/** A terrain split in two along a line drawn across it: the larger half stays the terrain, what lies in the other moves with it (T1). */
const splitTerrain: ToolDef = {
  id: 'civil.splitTerrain', label: 'Split terrain', icon: Scissors,
  gesture: { kind: 'twoPoints' },
  complete: async ({ points }, ctx) => {
    if (points.length < 2) return;
    await ctx.execute('civil.splitTerrain', { x1: points[0].x, y1: points[0].y, x2: points[1].x, y2: points[1].y });
  },
};

/** The selected terrains as one: the first selected keeps its identity and takes the others' points and platforms (T1). */
const mergeTerrains: ToolDef = {
  id: 'civil.mergeTerrains', label: 'Merge terrains', icon: Combine,
  run: () => {
    const nodes = useSession.getState().nodes;
    const ids = useUi.getState().selected.filter((id) => { const n = nodes.get(id); return n?.type === 'IfcGeographicElement' && n.props.predefinedType === 'TERRAIN'; });
    if (ids.length < 2) { notify('Select two terrains or more to merge them.'); return; }
    // Their boundaries are joined into one; when they cannot be (apart, or a gap between them), the engine says so.
    void execute('civil.mergeTerrains', { ids }).then((r) => {
      const problems = (r as { problems?: string[] } | null)?.problems;
      if (problems?.length) notify(problems.join(' '));
    });
  },
};

/** Every terrain of the project as one LandXML file. */
const landXmlOut: ToolDef = { id: 'civil.landxmlExport', label: 'Export LandXML', icon: FileDown, run: () => void downloadLandXml().catch((e) => notify(e instanceof Error ? e.message : String(e))) };

/** A platform: its outline in plan (Enter or the first corner closes it); it is levelled at the ground's height in its middle, changed in the inspector. */
const platform: ToolDef = {
  id: 'civil.platform', label: 'Platform', icon: PlatformIcon, shortcut: 'PD',
  gesture: { kind: 'polygon', shapes: true },
  options: PlainShapeBar,
  space: toggleOutlineArcs,
  complete: async ({ points, arcs }, ctx) => {
    if (points.length < 3) return;
    await ctx.execute('civil.addPlatform', { points: points.map((p) => [p.x, p.y]), ...(arcs ? { arcs } : {}) });
  },
};

/** A hole in a platform (audit S4): its outline drawn inside it; the ground inside the hole keeps its own levels. */
const platformHole: ToolDef = {
  id: 'civil.platformHole', label: 'Hole in platform', icon: PlatformIcon,
  gesture: { kind: 'polygon', shapes: true },
  options: PlainShapeBar,
  space: toggleOutlineArcs,
  complete: async ({ points, arcs }, ctx) => {
    if (points.length < 3) return;
    await ctx.execute('civil.addOutlineHole', { points: points.map((p) => [p.x, p.y]), ...(arcs ? { arcs } : {}) });
  },
};

/** A ditch along a polyline (Enter finishes), half a metre under the ground; its section is set in the inspector. */
const ditch: ToolDef = {
  id: 'civil.ditch', label: 'Ditch', icon: Waves, shortcut: 'DH',
  gesture: { kind: 'polyline' },
  complete: async ({ points }, ctx) => { await ctx.execute('civil.addDitch', { points: points.map((p) => [p.x, p.y]) }); },
};

/** A brush tool: every click one stroke on the terrain under it, with the brush's settings. */
const sculpt = (kind: BrushKind, label: string, icon: ToolDef['icon'], shortcut: string): ToolDef => ({
  id: `civil.sculpt.${kind}`, label, icon, shortcut,
  gesture: { kind: 'point' },
  complete: async ({ points: [p] }, ctx) => {
    setBrush({ kind });
    const b = useBrush.getState();
    await ctx.execute('civil.sculpt', { kind, x: p.x, y: p.y, radius: b.radius, amount: b.amount, strength: b.strength, ...(b.level != null ? { level: b.level } : {}) });
  },
});
const brush: ToolDef = { id: 'civil.brush', label: 'Brush…', icon: Paintbrush, run: () => useUi.setState({ dialog: 'brush' }) };

/** Which of the two the Path tool lays: a path (1,5 m wide) or a road (S3: Path and Road were one tool with two templates). */
const usePathKind = create<{ kind: 'path' | 'road' }>(() => ({ kind: 'path' }));
function PathKindOption() {
  const kind = usePathKind((s) => s.kind);
  return (
    <select className={`cad-layer${kind === 'road' ? ' on' : ''}`} value={kind} data-testid="path-kind" title="A path, 1,5 m wide, or a road: two 3 m lanes on a 2,5 % crown, kerbs and 1,5 m sidewalks"
      onChange={(e) => usePathKind.setState({ kind: e.target.value as 'path' | 'road' })}>
      <option value="path">Path</option>
      <option value="road">Road</option>
    </select>
  );
}
/** A path or a road along a polyline (the choice in the bar): a path is 1,5 m wide in the ground, its courses and kerbs set in the inspector; a road has two 3 m lanes on a 2,5 % crown, kerbs and 1,5 m sidewalks, the configurator sets the rest. */
const path: ToolDef = {
  id: 'civil.path', label: 'Path', icon: Route, shortcut: 'PA',
  gesture: { kind: 'polyline' },
  options: PathKindOption,
  complete: async ({ points }, ctx) => {
    const pts = points.map((p) => [p.x, p.y]);
    if (usePathKind.getState().kind === 'path') { await ctx.execute('civil.addPath', { storeyId: ctx.storeyId, points: pts }); return; }
    const side = { kerb: true, sidewalk: true, kerbWidth: 0.15, kerbHeight: 0.12, sidewalkWidth: 1.5 };
    await ctx.execute('civil.addPath', { storeyId: ctx.storeyId, points: pts, name: 'Road', template: 'road', laneWidth: 3, crossfall: 2.5, fall: 'crown', surfaceThickness: 0.08, baseThickness: 0.3, left: side, right: side });
  },
};
/**
 * A terrain from contour lines drawn flat (GitHub #208, a CAD survey whose contours lie at z = 0): Draft → Convert to… → Terrain on
 * the drafting selected, its heights taken along a straight line drawn across the contours (the first it crosses at Start, each
 * next an Interval further); there the heights can come from the layers' names instead, the largest closed shape be the boundary
 * and the contours be simplified.
 */
const terrainFromContours: ToolDef = {
  id: 'civil.contourTerrain', label: 'Terrain from contour lines', icon: PenLine,
  run: () => void (async () => {
    const { selectedDrafting, openConvert } = await import('../drafting/convert/convert');
    const chosen = await selectedDrafting('Select the contour lines and a straight line drawn across them (and the closed boundary, if you want one), then Terrain from contour lines.');
    if (chosen) openConvert(chosen.viewId, chosen.ids, 'terrain', { heights: 'line' });
  })(),
};
/** The old Road tool: the Path tool, set to Road. */
const road: ToolDef = { id: 'civil.road', label: 'Road', icon: Route, shortcut: 'RD', run: () => { usePathKind.setState({ kind: 'road' }); if (useUi.getState().tool !== path.id) activate(path); } };

/** The corridor configurator of the path, road, retaining wall or ditch selected. */
/**
 * CAD linework (a line drafted, or a DXF's, with the heights it brought) made a civil element: the line picked is followed
 * through what meets it end to end on its layer; its heights give the profile or the breakline's levels. A dense line
 * (a surveyed axis) is read as a design alignment, a drawn one gives its vertices as PIs. A shortcut to Draft → Convert to…
 * (audit S12), opened on the line picked and the target, where the chain it joins shows before converting; a kind a module
 * adds of its own (a track) still goes straight to civil.fromLinework.
 */
export function fromLinework(id: string, label: string, as: string, shortcut: string): ToolDef {
  return {
    id, label, icon: PenLine, shortcut,
    gesture: { kind: 'pick', types: ['IfcAnnotation'] },
    complete: async ({ entity }, ctx) => {
      if (!entity) return;
      if (as === 'road' || as === 'breakline' || as === 'path') {
        const { convertPicked } = await import('../drafting/convert/convert');
        convertPicked(entity.id, as === 'path' ? 'civilPath' : as);
        return;
      }
      const r = await ctx.execute('civil.fromLinework', { id: entity.id, as, storeyId: ctx.storeyId }) as { kind: string; points: number; pieces: number; heights: boolean; curves?: number; deviation?: number; breaklines?: number } | null;
      if (!r) return;
      const what = as === 'track' ? 'A track' : 'A breakline';
      const design = r.curves != null ? `, read as a design: ${r.curves} curve${r.curves === 1 ? '' : 's'}, within ${Math.round((r.deviation ?? 0) * 1000)} mm` : '';
      notify(`${what} from ${r.pieces} line${r.pieces === 1 ? '' : 's'} joined (${r.points} points${r.heights ? ', with heights' : ''})${design}.`);
    },
  };
}
const roadFromLinework = fromLinework('civil.roadFromLinework', 'Road from linework', 'road', 'LR');
const breaklineFromLinework = fromLinework('civil.breaklineFromLinework', 'Breakline from linework', 'breakline', 'BL');

const corridor: ToolDef = { id: 'civil.corridor', label: 'Corridor…', icon: Spline, shortcut: 'CR', run: () => useUi.setState({ dialog: 'corridor' }) };
const entourageKinds: ToolDef = { id: 'civil.entourageKinds', label: 'Entourage kinds…', icon: ImagePlus, run: () => useUi.setState({ dialog: 'entourageKinds' }) };

/** A retaining wall along a polyline, the high ground on its left; its section is set in the inspector. */
const retainingWall: ToolDef = {
  id: 'civil.retainingWall', label: 'Retaining wall', icon: BrickWall, shortcut: 'RW',
  gesture: { kind: 'polyline' },
  complete: async ({ points }, ctx) => { await ctx.execute('civil.addRetainingWall', { storeyId: ctx.storeyId, points: points.map((p) => [p.x, p.y]) }); },
};

/** The tunnel-portal and bridge-abutment configurator (docs/plan-wing-walls.md, S3): a face wall and its wings from a preset. */
const portal: ToolDef = { id: 'civil.portal', label: 'Portal or abutment…', icon: Landmark, shortcut: 'PO', run: () => openPortal() };

/** The tunnel lining configurator (docs/plan-wing-walls.md, S4): a section swept along an axis, in casting blocks or rings. */
const tunnel: ToolDef = { id: 'civil.tunnel', label: 'Tunnel lining…', icon: TunnelIcon, shortcut: 'TU', run: () => openTunnel() };

/** One plant at a click (the catalogue's first species; changed in the inspector). */
const plant: ToolDef = {
  id: 'civil.plant', label: 'Plant', icon: TreeDeciduous, shortcut: 'PN',
  gesture: { kind: 'point' },
  complete: async ({ points: [p] }, ctx) => { await ctx.execute('civil.addPlanting', { storeyId: ctx.storeyId, x: p.x, y: p.y }); },
};

/** A planting zone: its outline, sown with the default mix at 3 plants per 100 m². */
const plantingZone: ToolDef = {
  id: 'civil.plantingZone', label: 'Planting zone', icon: Sprout, shortcut: 'PZ',
  gesture: { kind: 'polygon' },
  complete: async ({ points }, ctx) => { await ctx.execute('civil.addPlanting', { storeyId: ctx.storeyId, points: points.map((p) => [p.x, p.y]) }); },
};

/** An open polyline's grips: its vertices (dragged, or taken out with Ctrl-click) and the middles of its segments (Ctrl-click inserts a vertex). */
function polylineGrips(pts: Vec2[], save: (next: Vec2[]) => { command: string; args: Record<string, unknown> }): Grip[] {
  const o = { pts };
  const grips: Grip[] = pts.map((p, i) => ({
    key: `v${i}`, kind: 'vertex' as const, at: p,
    step: (to: Vec2) => save(moveVertex(o, i, to).pts),
    remove: () => (pts.length > 2 ? save((removeVertex(o, i) ?? o).pts) : null),
  }));
  edgeMiddles(pts).slice(0, pts.length - 1).forEach((m, i) => grips.push({ key: `e${i}`, kind: 'edgeMid', at: m, insert: () => save(insertVertex(o, i).pts) }));
  return grips;
}
const pathOf = (n: NodeDto) => fromPairs(n.props.path);
// Paths, roads and retaining walls continue from their ends (forum topic 421, item 7; corridors in the engine's CorridorPieces).
registerContinuable((n) => (n.type === 'IfcPavement' || n.type === 'LapinRetainingWall' ? pathOf(n) : null));
const pathRefs = (n: NodeDto): RefLine[] => { const pts = pathOf(n); return pts.length >= 2 ? [{ points: pts, closed: false, kind: 'axis' }] : []; };

/**
 * Variants of one element under one button (forum topic 439, docs/plan-ui-consolidation.md T1): the large tools stay one click
 * away; a split button's click presses the tool shown, its arrow lists the others; a pulldown takes its first tool's name.
 * Every tool keeps its id, letters and place in Commands… and My tools.
 */
const terrainOutlineTools = splitTool('civil.terrainOutlineTools', [terrainOnOutline, terrainOnPicked]);
const splitMergeTerrain = pulldownTool('civil.splitMergeTerrain', 'Split terrain', splitTerrain.icon, [splitTerrain, mergeTerrains]);
const landXmlTools = pulldownTool('civil.landXmlTools', 'Terrain from LandXML', terrainFromLandXml.icon, [terrainFromLandXml, landXmlOut]);
const profileTools = pulldownTool('civil.profileTools', 'Section line', sectionLine.icon, [sectionLine, profileOnLine]);
const terrainImportTools = pulldownTool('civil.terrainImportTools', 'Import terrain', terrainFromDem.icon, [terrainFromDem, terrainFromHeightmap, terrainFromPointCloud, terrainFromDxf, terrainFromRw5, surveyCodes, terrainFromContours]);
const mapDataTools = pulldownTool('civil.mapDataTools', 'Import map data', orthophoto.icon, [orthophoto, geoJson, cityJson, buildingsFromPointCloud]);
const platformTools = splitTool('civil.platformTools', [platform, platformHole]);
const sculptTools = splitTool('civil.sculptTools', [sculpt('raise', 'Raise', MoveVertical, 'SU'), sculpt('lower', 'Lower', Shovel, 'SL'), sculpt('flatten', 'Flatten', Mountain, 'FN'), sculpt('smooth', 'Smooth', Paintbrush, 'SS'), brush]);
const breaklineTools = pulldownTool('civil.breaklineTools', 'Breakline', breakline.icon, [breakline, breaklineFromLinework]);
const pathTools = splitTool('civil.pathTools', [path, roadFromLinework, corridor]);
const hardscapeTools = splitTool('civil.hardscapeTools', [hardscape, hardscapeSlope]);
const plantTools = splitTool('civil.plantTools', [plant, plantingZone]);
const portalTools = pulldownTool('civil.portalTools', 'Portal or abutment…', portal.icon, [portal, tunnel]);
const channelTools2 = splitTool('civil.channelTools', [channel, channelAlong]);
const kerbTools = splitTool('civil.kerbTools', [kerb, kerbAlong]);
// entourage.ts and this file import each other through the module list: while it is still loading its tools read as undefined, so a button is made only once they are there.
const entourageTools = entourage && entourageRow && entourageArea ? splitTool('civil.entourageTools', [entourage, entourageRow, entourageArea]) : entourage;

const civil: LapinModule = {
  id: 'civil',
  name: 'Civil',
  summary: 'The terrain from survey points or flat, its contours, the brush that works it, platforms and ditches with their cut and fill, paths, retaining walls, plantings, people and cars.',
  // The old Road tool: the Path tool, set to Road.
  legacyTools: [road, placePortal, placePortalOnRoad, drawPortalPath, placeTunnelOnAxis, drawTunnelAxis, linkTunnelToAxis],
  // Create similar: the tool that made the element, set as it was (a road's template, a zone or a single plant, the entourage's kind).
  similar: {
    IfcEarthworksCut: (n) => activate(n.props.contour ? platform : ditch),
    IfcPavement: (n) => { usePathKind.setState({ kind: n.props.template === 'road' ? 'road' : 'path' }); if (useUi.getState().tool !== path.id) activate(path); },
    LapinRetainingWall: () => activate(retainingWall),
    LapinHardscape: (n) => { similarHardscape(n); if (useUi.getState().tool !== hardscape.id) activate(hardscape); },
    LapinFeatureLine: (n) => { if (useUi.getState().tool !== (n.props.elevation != null ? contourAt : featureLine).id) activate(n.props.elevation != null ? contourAt : featureLine); },
    LapinGrading: (n) => activate(n.props.kind === 'slope' ? slopeToGround : n.props.plane ? gradedArea : gradeBetweenEdges),
    LapinChannel: (n) => activateTool(similarChannel(n)),
    LapinKerb: (n) => activateTool(similarKerb(n)),
    LapinPlanting: (n) => activate(n.props.contour ? plantingZone : plant),
    LapinEntourage: (n) => { if (typeof n.props.kind === 'string') useEntouragePrefs.setState({ kind: n.props.kind as never }); if (useUi.getState().tool !== entourage.id) activate(entourage); },
  },
  tabs: [{
    id: 'site', label: 'Site', order: 40, include: ['groups'],
    groups: [
      { label: 'Terrain', tools: [terrainFromFile, flatTerrain, terrainOutlineTools, parcel], small: [terrainBoundary, splitMergeTerrain, slopeTag, landXmlTools, spot, breaklineTools] },
      { label: 'Grading', tools: [featureLine, contourAt, dragContour, gradeBetweenEdges, slopeToGround], small: [profileTools, gradedArea, gradeRoad] },
      { label: 'Import', tools: [fromMap], small: [terrainImportTools, mapDataTools] },
      { label: 'Earthworks', tools: [platformTools, ditch, sculptTools], small: [subregion] },
      { label: 'Landscape', tools: [pathTools, hardscapeTools, retainingWall, plantTools], small: [portalTools] },
      { label: 'Drainage', tools: [channelTools2, kerbTools, alongLine] },
      { label: 'Entourage', tools: [entourageTools], small: [entourageKinds] },
    ],
  }],
  grips: {
    IfcEarthworksCut: (n: NodeDto) => {
      if (isDitch(n)) return polylineGrips(pathOf(n), (pts) => ({ command: 'civil.updateDitch', args: { id: n.id, points: toPairs(pts) } }));
      return [
        ...curvedOutlineGrips(n.id, fromPairs(n.props.contour), n.props.arcs, (pts, arcs) => ({ command: 'civil.updatePlatform', args: { id: n.id, points: toPairs(pts), arcs } }), 'civil'),
        // Its own holes (audit S4), their ground kept.
        ...holeGrips(n.id, n.props.holes, n.props.holeArcs, (holes, holeArcs) => ({ command: 'civil.updatePlatform', args: { id: n.id, holes, holeArcs } }), 'civil'),
      ];
    },
    // A terrain's parcel and irregular boundary, by their corners; edges may be arcs. While editing its points (T1), its survey
    // points too, each one's right-click setting its elevation or picking it; a boundary corner standing on a point offers the same.
    IfcGeographicElement: (n: NodeDto, view?: GripView) => {
      const edit = useTerrainEdit.getState().editPoints && n.props.predefinedType === 'TERRAIN';
      // Its own outline's corners filleted or cut on that outline, not on a parcel (forum topic 230, decision 1169).
      const boundary = curvedOutlineGrips(n.id, fromPairs(n.props.boundary), n.props.boundaryArcs, (pts, arcs) => ({ command: 'civil.setBoundary', args: { terrainId: n.id, points: toPairs(pts), arcs } }), 'civil', undefined, { outline: 'boundary' });
      return [
        ...curvedOutlineGrips(n.id, fromPairs(n.props.parcel), n.props.parcelArcs, (pts, arcs) => ({ command: 'civil.setParcel', args: { terrainId: n.id, points: toPairs(pts), arcs } }), 'civil', undefined, { outline: 'parcel' }),
        // A corner on one of its points: its elevation in the edge palette always (forum topic 230), the point's menu while editing.
        ...(n.props.outlinePoints === true || edit ? decorateCornerGrips(n, boundary, askPointElevation, edit) : boundary),
        // In a plan only (it names its view): the 3D view has the points' own height grips.
        ...(edit && view?.view ? terrainPlanPointGrips(n, useCamera.getState().target, askPointElevation) : []),
        // Its spot levels (SP), in a plan: dragged, their elevation clicked or typed (report 388).
        ...(view?.view && n.props.predefinedType === 'TERRAIN' ? spotGrips(n, askPointElevation) : []),
      ];
    },
    // In a plan only (it names its view): in 3D a corner's plan grips would stand on the storey's level, under the ground; there it has its height grips.
    LapinFeatureLine: (n: NodeDto, view?: GripView) => (view?.view ? featureLineGrips(n) : []),
    // In a plan only: in 3D their plan grips would stand on the storey's level, under the ground they follow.
    IfcPavement: (n: NodeDto, view?: GripView) => (view?.view ? withContinue(polylineGrips(pathOf(n), (pts) => ({ command: 'civil.updatePath', args: { id: n.id, points: toPairs(pts) } })), n.id, pathOf(n), view) : []),
    LapinRetainingWall: (n: NodeDto, view?: GripView) => (view?.view ? withContinue(polylineGrips(pathOf(n), (pts) => ({ command: 'civil.updateRetainingWall', args: { id: n.id, points: toPairs(pts) } })), n.id, pathOf(n), view) : []),
    LapinHardscape: hardscapeGrips,
    LapinChannel: channelGrips,
    LapinKerb: kerbGrips,
    LapinTunnelLining: (n: NodeDto, view?: GripView) => (view?.view ? polylineGrips(pathOf(n), (pts) => ({ command: 'civil.updateTunnelLining', args: { id: n.id, points: toPairs(pts) } })) : []),
    LapinPlanting: (n: NodeDto) => { const pts = fromPairs(n.props.contour); return pts.length >= 3 ? outlineGrips({ pts }, (o) => ({ command: 'civil.updatePlanting', args: { id: n.id, points: toPairs(o.pts) } })) : []; },
  },
  grips3d: {
    // A terrain's survey points, while "edit in 3D" is on: the MAX_POINT_GRIPS nearest the view's centre (pointGrips.ts).
    IfcGeographicElement: (n: NodeDto): Grip3D[] =>
      useTerrainEdit.getState().editPoints ? terrainPointGrips(n, useCamera.getState().target, 0, MAX_POINT_GRIPS, useTerrainEdit.getState().gripMode) : [],
    // A feature line's corners: a height grip on each.
    LapinFeatureLine: featureLineGrips3d,
    // A hardscape's top: its elevation, or each corner's height.
    LapinHardscape: hardscapeGrips3d,
  },
  references: {
    IfcEarthworksCut: (n: NodeDto) => { if (isDitch(n)) return pathRefs(n); const pts = fromPairs(n.props.contour); return pts.length >= 3 ? [outlineRef(pts, arcsOf(n.props.arcs, pts.length))] : []; },
    // None for a feature line: a reference stands on the storey's level, and in 3D it would run under the ground (the line is drawn itself in plan and in 3D).
    // In a plan only, as their grips (in 3D the axis would run on the storey's level, under the ground).
    IfcPavement: (n: NodeDto, view?: GripView) => (view?.view ? pathRefs(n) : []),
    LapinRetainingWall: (n: NodeDto, view?: GripView) => (view?.view ? pathRefs(n) : []),
    LapinHardscape: hardscapeRefs,
    LapinTunnelLining: (n: NodeDto, view?: GripView) => (view?.view ? pathRefs(n) : []),
    LapinPlanting: (n: NodeDto) => { const pts = fromPairs(n.props.contour); return pts.length >= 3 ? [outlineRef(pts)] : []; },
  },
  propertySections: [
    { id: 'terrain', label: 'Terrain', classes: ['IfcGeographicElement'], component: TerrainSection },
    // A profile drawing changed after it is made (its scale, exaggeration, cross sections' width and stations).
    { id: 'profileView', label: 'Profile drawing', classes: [PROFILE_VIEW], component: ProfileViewSection, replacesFields: () => true },
    { id: 'featureLine', label: 'Feature line', classes: ['LapinFeatureLine'], component: FeatureLineSection, replacesFields: () => true },
    { id: 'earthwork', label: 'Earthwork', classes: ['IfcEarthworksCut'], component: EarthworkSection, replacesFields: () => true },
    { id: 'path', label: 'Path', classes: ['IfcPavement'], component: PathSection, replacesFields: () => true },
    { id: 'hardscape', label: 'Hardscape', classes: ['LapinHardscape'], component: HardscapeSection, replacesFields: () => true },
    { id: 'kerb', label: 'Kerb', classes: ['LapinKerb'], component: KerbOrStandaloneSection, replacesFields: () => true },
    { id: 'channel', label: 'Drainage channel', classes: ['LapinChannel'], component: ChannelSection, replacesFields: () => true },
    { id: 'grading', label: 'Grading', classes: ['LapinGrading'], component: GradingSection, replacesFields: () => true },
    { id: 'retainingWall', label: 'Retaining wall', classes: ['LapinRetainingWall'], component: RetainingWallSection, replacesFields: () => true },
    { id: 'tunnelLining', label: 'Tunnel lining', classes: ['LapinTunnelLining'], component: TunnelLiningSection },
    { id: 'planting', label: 'Planting', classes: ['LapinPlanting'], component: PlantingSection, replacesFields: () => true },
    { id: 'entourage', label: 'Entourage', classes: ['LapinEntourage'], component: EntourageSection, replacesFields: () => true },
  ],
  overlays: [ProfilePanel],
  planOverlays: [ProfilePlanOverlay],
  // Billboards in the Place catalogue (in-app idea #312, decision 3727): the project's picture kinds.
  placeSources: [{ id: 'billboards', label: 'Billboards', order: 55, useEntries: useBillboardEntries, manage: { label: 'Entourage kinds…', run: () => useUi.setState({ dialog: 'entourageKinds' }) } }],
  dialogs: { brush: BrushDialog, corridor: CorridorDialog, entourageKinds: EntourageKindsDialog, portal: PortalDialog, tunnel: TunnelDialog, hardscapeTypes: HardscapeTypesDialog, mapImport: MapImportDialog, plantCatalogue: PlantCatalogueDialog, surveyCodes: SurveyCodesDialog, surveyPoints: SurveyPointsDialog, terrainPoints: TerrainPointsDialog },
  editType: { LapinHardscapeType: (id: string) => { useHardscapeTypeEdit.setState({ id }); useUi.setState({ dialog: 'hardscapeTypes' }); } },
};

// A double click on a terrain edits its points (forum topic 383, decision 1167), as its panel's "edit in 3D" does; in a plan their
// plan grips, in 3D their height grips; its panel's "done editing 3D" leaves them.
doubleClickHandlers.add((id) => {
  if (!id || useUi.getState().tool || !doubleClickEditsOn()) return false;
  const n = useSession.getState().nodes.get(id);
  if (n?.type !== 'IfcGeographicElement' || n.props.predefinedType !== 'TERRAIN' || !n.editable) return false;
  useTerrainEdit.getState().setEditPoints(true);
  useUi.setState({ selected: [n.id], selection: n.id });
  return true;
});

export default civil;
