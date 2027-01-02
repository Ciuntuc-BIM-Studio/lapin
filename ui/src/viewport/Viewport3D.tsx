/**
 * The 3D view: the engine's meshes in three.js (metres, Z up), on the
 * architect's-sheet palette. A click selects; with a drawing tool on, clicks
 * on the active storey's plane give its points.
 */

import { wheelNavigates } from './wheelNavigates';
import { axesLevel, drawBubble, useGridAxes3d } from './gridAxes3d';
import { setMenuPick } from './menuPick';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useShallow } from 'zustand/react/shallow';
import { useStore } from 'zustand';
import { partLook, useLooks, type Look } from '../platform/looks';
import { setSunlight, useSunlight } from '../platform/sunlight';
import { pickable, pickHandlers } from '../platform/scope';
import { doubleClickEdit } from './doubleClickEdit';
import * as THREE from 'three';
import { releaseMaterial } from './materialRelease';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { LineSegments2 } from 'three/examples/jsm/lines/LineSegments2.js';
import { LineSegmentsGeometry } from 'three/examples/jsm/lines/LineSegmentsGeometry.js';
import { LineMaterial } from 'three/examples/jsm/lines/LineMaterial.js';
import { Aperture, Lightbulb, X } from 'lucide-react';
import { openContextOrQuad } from '../shell/quad';
import { selectionItems, temporaryItems } from '../shell/selectionMenu';
import { viewSheetItems } from '../shell/browserFind';
import type { CapItem, NodeDto, RenderItem, SharedMesh } from '../engine/protocol';
import { activeStorey, engine, engineInBrowser, execute, query, useSession } from '../engine/session';
import { num, storeys as storeysOf } from '../engine/model';
import { chipText, cutZ, settingOf, view3dProps } from './storeys3d';
import { ALIGN3D_TOOL } from './cad/align3dModel';
import { ALIGN_PLANE_LOOK, alignWallOffer, type WallPlane } from './cad/align3dLines';
import { showAllStoreys3d } from './storeys3dActions';
import { everyLayerPatch, layers3dOf, layersChip, shownIn } from './layers3d';
import { JointLayer, revealedJoints, withJoints, type JointSource } from './joints3d';
import { setTool, useUi } from '../app/store';
import { isCover, throughCovers } from './coverPick';
import { clearCycle, cycledId, cycleOpen, setCycleSource, usePickCycle, type CycleSource } from './pickCycle';
import { isPlatformItem, platformFace, PLATFORM_LINE_LIFT } from './platformPick';
import { holdRefresh } from './tabHold';
import { isDragOwner } from '../app/autohold';
import { useLive } from './liveInput';
import { doubleClickStep, useCad } from './cad/session';
import { currentViewTheme, useViewTheme } from '../app/viewTheme';
import { useDisplay } from '../app/display';
import { usePaneField } from '../app/pane';
import { findTool, overlays3d, subSelectionTag } from '../platform/modules';
import { pickGhostGesture, setPickHover } from './pickGhost';
import type { FaceHit, Vec2 } from '../platform/module';
import { completeTool } from './tools';
import { boxUv, boxUvSized, hasRelief, imageGrainUp, imageOf, imageTexture, imageTextures, orthophotos, orthoTexture, orthoUv, pictureOf, pictureUv, reliefOf, sizeOf, splitByFace, surfaceMaps, textureFor, textureOf, tileOf, whenImagesLoad, withRelief, type Face, type TextureKind } from './textures';
import { photoOf, photoTexturesOn } from './photoTextures';
import { disableHd, enableHd, useTextureFetch } from './textureHd';
import { edgesShown, lookOf } from './look';
import { xrayLooks } from './xray';
import { glassThrough, reflections, setRoomShare, standardMaterial, viewReflections } from './materialLook';
import { DIAGRAM_BACKGROUND, DIAGRAM_EDGES, diagramLooks, flatTextures, hiddenLineLooks } from './diagram';
import { setSilhouetteColour, silhouetteGeometry, SILHOUETTES } from './silhouettes';
import { useDiagramSettings } from './diagramProject';
import { memoryRatio, useGraphicsMemory } from './graphicsMemory';
import { detailedVegetation, nightOf, Realism, skyLightShare, sunColour, useCameraLook, useLiveLight, useRenderProfile, whiteBalanceKelvin } from './render3d';
import { skySettingsOf } from './skyScene';
import { buildTraceScene, exposureFactor, resolutionOf, surfaceGlow, TraceMaterials, type TraceInput } from './pathTrace';
import { encodePng, extensionOf, jpegComment, mimeOf, withJpegComment, type StillMeta } from './stillImage';
import type { Shot } from './cameraPath';
import { fitSize, planTiles, stitch, TILE_MARGIN, TILE_SIDE, to16, viewOffsetOf } from './stillTiles';
import { stillFileName } from './renderQueue';
import type { PathTraceView, TraceLook, TraceSky } from './pathTraceView';
import { finished, progressOf, readout, setRenderSettings, setRendering, toggleRendering, useRenderApi, useRenderMode, useRenderSettings, type StillJob, type StillResult } from './renderMode';
import { projectTitle, saveFile } from '../engine/files';
import { fixtureGlow, kelvinRgb, LightRig, liveSources, useLightBudget, whiteBalanceGains, type LightProfileDto, type LightSourceDto } from './lights3d';
import { onVoxels, placeProbes, probeBudget, weakGpu, type Vec3 as ProbeVec3 } from './probes';
import { cacheUniformArrays } from './uniformArrays';
import { cameraOnlyRefit, cascadedSun, fitKey, cascadeMode, sunCascadeFit, type CascadeMode, type NestedSunShadow } from './sunCascades';
import { setViewport3dStats, setViewportGl } from '../app/diagnostics';
import { FrameSampler, jsHeapMb, setPerfSource, snapshotOf, usePerfStatus } from './perfStats';
import { GpuTimer } from './perfProbe';
import { PerformanceHud } from './PerformanceHud';
import { glossySamples, ReflectionProbes, roomOfObject } from './probes3d';
import { giActive, giBudget, nightJump } from './roomLight';
import { RoomLight } from './roomLight3d';
import { KeyPlan } from './KeyPlan';
import { ViewCube3D } from './ViewCube3D';
import { ViewZoom } from './ViewZoom';
import { DisplayMenu3D } from './DisplayMenu3D';
import { ndcRect, startZoomArea, stopZoomArea, useZoomArea, zoomToArea, ZOOM_AREA_CLICK } from './zoomArea';
import { createCameraStore, PaneCameraContext, poseOf, positionOf, useCamera, type CameraApi, type CameraPose, type Vec3 } from './camera';
import { applyTwoPoint, clearTwoPoint } from './twoPoint';
import { Grips3D } from './Grips3D';
import { AxisDrag3D } from './AxisDrag3D';
import { FaceSketch3D } from './FaceSketch3D';
import { Draft3D } from './Draft3D';
import { Move3D } from './Move3D';
import { Gizmo3D } from './Gizmo3D';
import { faceOf, makeBillboard } from './billboard';
import { Place3D } from './Place3D';
import { Drop3D } from './Drop3D';
import { isPointGesture } from './gesture3d';
import { Sketch3D } from './Sketch3D';
import { SketchGrips3D } from './SketchGrips3D';
import { Guides3D } from './Guides3D';
import { useDirect } from './sketch/direct';
import { useFaceSketch } from './faceSketch';
import { useAxisDrag } from './axisDrag';
import { SectionBox3D } from './SectionBox3D';
import { changed3d, key3d, recall3d, remember3d } from './viewState3d';
import { DEFAULT_FOV, lensKey, poseKey, poseOfStored, type StoredCamera } from './storedCamera';
import { RefPlanes3D, useRefPlaneDrag } from './RefPlanes3D';
import { Location3D } from './Location3D';
import { coreBounds, type Bounds } from './zoom';
import { usePrefs } from '../app/prefs';
import { ucsOf, useLocation } from '../app/location';
import { planePoint, refPlanesGroup, refPlanesKey, refPlanesOf } from './refPlanes';
import { GHOST_RENDER_ORDER, ghostLineMaterial, litLineColour } from './ghostLines';
import { faceArrow } from './faceArrow';
import { REBAR_GROUP, useRebar3d } from './rebar3d';
import { useVoids3d, VOIDS_GROUP } from './voids3d';
import { boxPlanes, modelBounds, planesKey, toggleSectionBoxHidden, useSectionBox, type SectionBox } from './sectionBox';
import { alignSectionBox, commitBox, cutAtPlan, fitSectionBox, fitSectionBoxToSelection, toggleSectionBox } from './sectionBoxTools';
import { useDrawing, type DrawingDto } from './drawing';
import { CAP_HEIGHT } from './drawingText';
import { CUT_LAYERS, cssColor, dashSegments, drawingPoint, penPixels, evenOddShapes, onCut, sectionPieces, sectionPlanes, sectionPose, textFont, textQuad, useClip3d, useSection3d, type ClipPlane, type DrawingText, type ViewFrameDto } from './section3d';
import { clampPitch, easeEye, exitWalk, lookVector, toggleFly, useWalk, walkStep, walkWish, EYE_HEIGHT, WALK_KEYS, type WalkStart } from './walk';
import { TICK, Walker, worldOf } from './walkPhysics';
import { MergedLayer, mergeWanted } from './merged3d';
import { holdMatrices, holdScene } from './heldMatrices';
import { DynamicResolution, dynResWanted, EFFECTS_TUNING, effectsIndex, MOVING_EFFECTS, MOVING_STEPS, movingFxWanted, SCALES, useDynRes, useMovingFx } from './dynamicResolution';
import { perFrame, StillWork } from './orbitFrame';
import { lodWanted, type CameraPose as LodPose } from './mergedLod';
import { InstanceLayer } from './instancing';
import { shownSelection, useExpansion } from '../platform/groups';
import { useTagHover } from './tagTarget';
import { preselectionColour, selectionColour, useHighlight } from '../app/highlight';
import { noteHitPart, pickByMods, pickRegion } from '../platform/assemblies';
import { takesPick, useSelectFilter } from '../app/selectFilter';
import { meshFaceOutline } from './meshFaceOutline';
import { dragAction, modsOf, regionMode, regionSelection, wheelFactor, zoomsToCursor, type Mods } from '../app/navStyle';
import { clickAddsNow, currentNavStyle } from '../app/navStyleStore';
import { boxEdges, boxOf, partSelected, projectSegments, takes, toggleRegion3d, useRegion3d, type Project } from './select3d';
import { clippedAway, seenHit } from './seen3d';
import { clearShown, publishShown } from './cad/shown';
import { usePaneActive } from '../app/pane';
import { dragTo, isWindow, regionTestOf, SelectRegion, toggleLasso, type SelectDrag } from './selectDrag';
import type { Seg } from './selectBox';
import { resetTemporary, temporaryOn, useTemporary } from './temporary';
import { place, placedBox } from '../engine/instances';
import { fineShown, useFineBodies } from './fineBodies';
import { disposeUnderlays, sameSources, underlayGroup, underlaySources, type UnderlayBatch } from './underlays3d';
import { LinkedModelsLayer, linksKey, separateLinks, type LinkMeshes } from './linkedModels3d';
import { PointCloudLayer, type Hierarchy, type Tile } from './pointClouds3d';
import { SplatLayer, underlayLines, type SplatPage } from './splats3d';
import { openCrop, startCalibrate } from '../modules/core/cloudCalibrate';
import { cloudAt } from './scene3d';
import { cloudSpecs, isCloudLink, setCloudStatus, setSplatsDrawn, type ViewCloud } from './pointClouds';
import { copyArrays, displayQualityOf, levelFor, pixelsPerMetre, type DisplayQuality, type LodCamera } from './lod';
import { drawnAsCopy, inWorld, placedPoints, pooled } from '../engine/instances';
import { refBox, refSource } from '../engine/partRefs';
import { copyBox, copyOf, copyShown, isCopy, placeCopy, releaseMesh, sharedGeometry } from './copies3d';
import { hideBody, isPlanting, VegetationLayer } from './vegetation3d';
import { attachPlantRenderer } from './plantProviders';
import { plantSourceOf } from './plantSources';
import { createUsableRenderer, mayRebuild, release, RESTORE_WAIT_MS, type GlState } from './glContext';
import { plantsOf, type PlantingPlants } from './vegetation';
import { clampWheel, middleDouble, useZoomHost, wheelZoom } from './zoom';
import { orbitAbout, orbitAngles, orbitPivot, orbitSpeedAt, orthoZoomShift, zoomAbout, type Rig } from './navigate3d';
import { motionOf, spaceNavBusy, still, useSpaceNav } from './spaceNav';
import { navigationClaimed, type Box6, type Vec3 as NavVec3, type ViewNavigator } from './navProviders';
import { useNavigator3d } from './useViewNavigator';
import { Docked } from '../shell/OverlayDock';

const CLEAR = { paper: 0xf3efe7, graphite: 0x1c1b19, classic: 0xffffff, contrast: 0xffffff } as const;
/** How often the instances' copies are chosen again while the camera moves (ms). */
const LOD_EVERY = 150;
/** The ground grid per theme: its axes in the accent, its lines a shade off the paper. */
const GRID = { paper: [0xb5532d, 0xd6cebf], graphite: [0xe07a4f, 0x34312c], classic: [0x0067c0, 0xd0d0d0], contrast: [0x003f9e, 0x9a9a9a] } as const;
/** The edges' one material, shared by every element (highlights and looks change only the faces'). */
const EDGES_COLOUR = 0x1e2a3a;
/** Hidden line: a white page, black edges, and an even light on white faces that leaves them white (intensity: π, the light a white surface returns whole). */
const HIDDEN_LINE_BACKGROUND = 0xffffff;
const HIDDEN_LINE_EDGES = 0x000000;
const HIDDEN_LINE_LIGHT = Math.PI;
const EDGES = new THREE.LineBasicMaterial({ color: EDGES_COLOUR });
EDGES.userData.shared = true;
/** CAD linework's materials, one a colour (a DXF's lines keep their layer's), shared like the edges'. */
const LINEWORK = new Map<string, THREE.LineBasicMaterial>();
function lineworkMaterial(color: string): THREE.LineBasicMaterial {
  let m = LINEWORK.get(color);
  if (!m) { m = new THREE.LineBasicMaterial({ color: new THREE.Color(color) }); m.userData.shared = true; LINEWORK.set(color, m); }
  return m;
}



function groundGrid(theme: keyof typeof GRID, z: number, step = 1, ucs: { x: number; y: number; angle: number } | null = null): THREE.GridHelper {
  // 60 lines each way at the step (1 m: the adaptive grid's), at most 600; a fixed step's grid turns with the UCS (decision 445).
  const n = Math.max(2, Math.min(600, Math.round(60 / Math.max(step, 1e-3))));
  const grid = new THREE.GridHelper(n * step, n, GRID[theme][0], GRID[theme][1]);
  underlayLines(grid);
  grid.rotation.order = 'ZXY';
  grid.rotation.x = Math.PI / 2;
  grid.rotation.z = ucs ? (ucs.angle * Math.PI) / 180 : 0;
  grid.position.set(ucs?.x ?? 0, ucs?.y ?? 0, z);
  grid.name = 'ground-grid';
  return grid;
}

/** A surface's meshes in its material (its own image, or its texture tinted by its colour, per face when they differ) added to `group`. */
/**
 * A part's faces in its material (addSurfaceIn), each mesh told the material's id (`userData.materialId`), so the path tracer finds
 * the faces of a material that shines from its whole surface (pathTrace.ts surfaceGlow, forum topic 660). Only a glowing material's
 * THREE material is told too: a material's userData is part of the merge key (merged3d.ts materialKey), and would split the batches.
 */
function addSurface(group: THREE.Group, nodeId: string, positions: Float32Array, normals: Float32Array, indices: Int32Array, color: string, material?: string | null, grain?: ArrayLike<number> | null, shared = false, uv?: Float32Array | null) {
  const before = group.children.length;
  addSurfaceIn(group, nodeId, positions, normals, indices, color, material, grain, shared, uv);
  if (!material) return;
  // Every mesh knows its material (not part of the merge key); a glowing material's own material too, for the instanced copies,
  // whose meshes the tracer draws from the batch.
  const light = useSession.getState().nodes.get(material)?.props.light as { emit?: string } | undefined;
  for (let i = before; i < group.children.length; i++) {
    const mesh = group.children[i] as THREE.Mesh;
    mesh.userData.materialId = material;
    if (light?.emit === 'surface' && mesh.material && !Array.isArray(mesh.material)) mesh.material.userData.materialId = material;
  }
}

function addSurfaceIn(group: THREE.Group, nodeId: string, positions: Float32Array, normals: Float32Array, indices: Int32Array, color: string, material?: string | null, grain?: ArrayLike<number> | null, shared = false, uv?: Float32Array | null) {
  // A copy's geometries (decision 2407) are its mesh's, made once and shared by every copy (copies3d.ts); an element's own, its own.
  const geometryFor = (key: string, make: () => THREE.BufferGeometry) => (shared ? sharedGeometry(positions, `${key}|${indices.length}|${grain ? Array.from(grain).join(',') : ''}${uv ? '|uv' : ''}`, make) : make());
  const nodes = useSession.getState().nodes;
  {
    if (positions.length) {
      const mat = material ? nodes.get(material) : undefined;
      // A terrain under an orthophoto wears it, laid by the photo's corners in plan.
      const owner = nodes.get(nodeId);
      const ortho = owner?.type === 'IfcGeographicElement' && owner.props.predefinedType === 'TERRAIN' ? orthophotos(nodes)[0] : undefined;
      if (ortho) {
        // The photo on the ground's top only; its sides and bottom keep the terrain's colour.
        const top: number[] = [], rest: number[] = [];
        for (let k = 0; k + 2 < indices.length; k += 3) {
          const [a, b, c] = [indices[k], indices[k + 1], indices[k + 2]];
          const ux = positions[3 * b] - positions[3 * a], uy = positions[3 * b + 1] - positions[3 * a + 1], uz = positions[3 * b + 2] - positions[3 * a + 2];
          const vx = positions[3 * c] - positions[3 * a], vy = positions[3 * c + 1] - positions[3 * a + 1], vz = positions[3 * c + 2] - positions[3 * a + 2];
          const nz = ux * vy - uy * vx, len = Math.hypot(uy * vz - uz * vy, uz * vx - ux * vz, nz);
          (len > 0 && nz / len > 0.3 ? top : rest).push(a, b, c);
        }
        indices = Int32Array.from(rest);
        const g = new THREE.BufferGeometry();
        g.setAttribute('position', new THREE.BufferAttribute(positions, 3));
        if (normals.length === positions.length) g.setAttribute('normal', new THREE.BufferAttribute(normals, 3));
        else g.computeVertexNormals();
        g.setIndex(new THREE.BufferAttribute(Uint32Array.from(top), 1));
        const uv = new Float32Array((positions.length / 3) * 2);
        for (let i = 0; i < positions.length / 3; i++) { const [u, v] = orthoUv(ortho, positions[3 * i], positions[3 * i + 1]); uv[2 * i] = u; uv[2 * i + 1] = v; }
        g.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
        const mesh = new THREE.Mesh(g, new THREE.MeshStandardMaterial({ color: 0xffffff, map: orthoTexture(ortho), roughness: 0.95, metalness: 0, polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 }));
        mesh.userData.nodeId = nodeId;
        mesh.castShadow = mesh.receiveShadow = true;
        group.add(mesh);
      }
      // An entourage figure of a picture kind: its picture on the card, nothing else.
      const picture = pictureOf(nodeId, nodes);
      if (picture) {
        const pg = new THREE.BufferGeometry();
        pg.setAttribute('position', new THREE.BufferAttribute(positions, 3));
        if (normals.length === positions.length) pg.setAttribute('normal', new THREE.BufferAttribute(normals, 3));
        else pg.computeVertexNormals();
        pg.setIndex(new THREE.BufferAttribute(new Uint32Array(indices.buffer, indices.byteOffset, indices.length), 1));
        pictureUv(pg, typeof owner?.props.rotation === 'number' ? owner.props.rotation : 0, owner?.props.mirror === true);
        // A cut-out: the PNG's see-through pixels discarded (alphaTest, no blending, so it sorts with glass as a solid does),
        // its shadow cut out the same way.
        const pm = new THREE.MeshStandardMaterial({ color: 0xffffff, map: imageTexture(picture, THREE.ClampToEdgeWrapping), roughness: 0.85, metalness: 0, alphaTest: 0.5, side: THREE.DoubleSide });
        const pmMesh = new THREE.Mesh(pg, pm);
        pmMesh.userData.nodeId = nodeId;
        pmMesh.castShadow = pmMesh.receiveShadow = true;
        // A billboard (in-app idea #312, decision 3727): turned to the camera as it is drawn, about its foot.
        const face = faceOf(owner, nodes);
        if (face !== 'none') {
          pg.computeBoundingBox();
          const b = pg.boundingBox!, at = owner?.props.at;
          const foot = Array.isArray(at) && at.length >= 2 ? { x: Number(at[0]), y: Number(at[1]), z: b.min.z } : { x: (b.min.x + b.max.x) / 2, y: (b.min.y + b.max.y) / 2, z: b.min.z };
          makeBillboard(pmMesh, face, foot, b.max.z - b.min.z, typeof owner?.props.rotation === 'number' ? owner.props.rotation : 0);
        }
        group.add(pmMesh);
        return;
      }
      // How it renders (report #76): rough or glossy, metal, see-through, glowing; its texture's size and turn.
      const lk = lookOf(mat);
      // The material's own image: on every face, untinted, at its size in metres. Without one, a photographed texture set (forum
      // topic 660, decision 5083: the project's default for its kind, or a set it names), laid on as an own image, tinted to its colour.
      const photo = photoOf(mat, nodes);
      const own = imageOf(mat, nodes) ?? photo?.own ?? null;
      // Its relief (a normal map, a bump map), on the faces' coordinates as its own image lies.
      const relief = photo ? photo.relief : reliefOf(mat, nodes);
      const relieved = hasRelief(relief);
      if (own) {
        const up = imageGrainUp(mat);
        const g = geometryFor(`own|${own.width}|${own.height}|${lk.textureRotation}|${up ? 'up' : ''}`, () => {
          const g = new THREE.BufferGeometry();
          g.setAttribute('position', new THREE.BufferAttribute(positions, 3));
          if (normals.length === positions.length) g.setAttribute('normal', new THREE.BufferAttribute(normals, 3));
          else g.computeVertexNormals();
          g.setIndex(new THREE.BufferAttribute(new Uint32Array(indices.buffer, indices.byteOffset, indices.length), 1));
          boxUvSized(g, own.width, own.height, lk.textureRotation, grain, up, uv);
          return g;
        });
        const mesh = new THREE.Mesh(g, withRelief(standardMaterial(photo?.tint ?? 0xffffff, imageTexture(own), lk), relief, lk.normalStrength, lk.bumpStrength, undefined, lk.aoStrength));
        mesh.userData.nodeId = nodeId;
        mesh.castShadow = mesh.receiveShadow = true;
        group.add(mesh);
      }
      const kinds: Record<Face, TextureKind | null> = { side: textureOf(mat, 'side'), end: textureOf(mat, 'end'), top: textureOf(mat, 'top') };
      const all = new Uint32Array(indices.buffer, indices.byteOffset, indices.length);
      // One mesh, or one per face when the ends or the top look different (a brick wall's cut ends).
      const faces = own ? {} : kinds.end !== kinds.side || kinds.top !== kinds.side ? splitByFace(positions, all) : { side: all };
      for (const [face, idx] of Object.entries(faces) as [Face, Uint32Array][]) {
        if (!idx.length) continue;
        // The material's texture, tinted by its colour, laid on in metres.
        const kind = kinds[face];
        const tile = kind ? tileOf(mat) : relieved ? sizeOf(mat) : null;
        const up = !kind && relieved && imageGrainUp(mat);
        const g = geometryFor(`${face}|${kind ?? ''}|${relieved ? 1 : 0}|${tile ? tile.join('x') : ''}|${lk.textureRotation}|${up ? 'up' : ''}`, () => {
          const g = new THREE.BufferGeometry();
          g.setAttribute('position', new THREE.BufferAttribute(positions, 3));
          if (normals.length === positions.length) g.setAttribute('normal', new THREE.BufferAttribute(normals, 3));
          else g.computeVertexNormals();
          g.setIndex(new THREE.BufferAttribute(idx, 1));
          // A board's grain, when set (decision 1573): the texture along it.
          if (kind) boxUv(g, kind, tileOf(mat), lk.textureRotation, grain, uv);
          else if (relieved) { const [w, h] = sizeOf(mat); boxUvSized(g, w, h, lk.textureRotation, grain, up, uv); }
          return g;
        });
        const base = standardMaterial(kind ? 0xffffff : new THREE.Color(color), kind ? textureFor(kind, color) : null, lk);
        const mesh = new THREE.Mesh(g, relieved ? withRelief(base, relief, lk.normalStrength, lk.bumpStrength, undefined, lk.aoStrength) : base);
        mesh.userData.nodeId = nodeId;
        // What is seen through casts no shadow (glass lets the sun in).
        mesh.castShadow = lk.transparency <= 0;
        mesh.receiveShadow = true;
        group.add(mesh);
      }
    }
  }
}

/**
 * A heavy part's copies (lod.ts): the part's own meshes and each coarser copy's, a group each, one shown at a
 * time by the camera's distance; the copies are never picked (a click and a face tool meet the part itself).
 */
interface LodSet { levels: THREE.Group[]; errors: number[]; centre: [number, number, number]; radius: number }

/** The sphere round a part's points: its box's middle and half its diagonal. */
function sphereOf(positions: Float32Array): { centre: [number, number, number]; radius: number } {
  const lo = [Infinity, Infinity, Infinity], hi = [-Infinity, -Infinity, -Infinity];
  for (let i = 0; i + 2 < positions.length; i += 3) for (let a = 0; a < 3; a++) { lo[a] = Math.min(lo[a], positions[i + a]); hi[a] = Math.max(hi[a], positions[i + a]); }
  return { centre: [(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2], radius: Math.hypot(hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2]) / 2 };
}

const NO_RAYCAST = () => undefined;
/** What is picked but not drawn (a bare opening's face in its hole, its outline until selected). */
const UNSEEN_FACE = new THREE.MeshBasicMaterial({ visible: false, side: THREE.DoubleSide });
UNSEEN_FACE.userData.shared = true;
const UNSEEN_LINE = new THREE.LineBasicMaterial({ visible: false });
UNSEEN_LINE.userData.shared = true;

/** How near a line a ray passes to meet it: about six pixels where the ray meets the ground, never less than a centimetre. */
function lineThreshold(cam: THREE.Camera, ray: THREE.Raycaster): number {
  const ortho = (cam as THREE.OrthographicCamera).isOrthographicCamera ? cam as THREE.OrthographicCamera : null;
  if (ortho) return Math.max(0.01, ((ortho.top - ortho.bottom) / ortho.zoom) * 0.008);
  const g = ray.ray.intersectPlane(new THREE.Plane(new THREE.Vector3(0, 0, 1), 0), new THREE.Vector3());
  const d = g ? g.distanceTo(ray.ray.origin) : cam.position.length();
  return Math.max(0.01, d * 0.008);
}

function meshOf(item: RenderItem): THREE.Group {
  const group = new THREE.Group();
  group.userData.nodeId = item.nodeId;
  // A copy of a shared mesh (decision 2407): the mesh's parts, its geometries shared with every other copy, the group placed.
  const copy = isCopy(item) ? copyOf(item) : null;
  // A part's edges drawn by each of its copies (a model solid's: copyArrays) go to the GPU once.
  const edgeGeometries = new Map<Float32Array, THREE.BufferGeometry>();
  const edgesOf = (edges: Float32Array) => { const e = new THREE.BufferGeometry(); e.setAttribute('position', new THREE.BufferAttribute(edges, 3)); return e; };
  const add = (into: THREE.Group, positions: Float32Array, normals: Float32Array, indices: Int32Array, edges: Float32Array, color: string, material?: string | null, grain?: number[] | null, sg?: THREE.BufferGeometry | null, shared = !!copy, uv?: Float32Array | null) => {
    addSurface(into, item.nodeId, positions, normals, indices, color, material, grain, shared, uv);
    // A wholly transparent material's faces are not seen, nor their edges (GitHub issue #238).
    if (edges.length && edgesShown(material ? useSession.getState().nodes.get(material) : undefined)) {
      // A copy's edges are its mesh's, shared; those the seams trimmed (decision 2431) its own, freed with it.
      let e = shared && !copy?.ownEdges.has(edges) ? sharedGeometry(edges, 'edges', () => edgesOf(edges)) : edgeGeometries.get(edges);
      if (!e) { e = edgesOf(edges); edgeGeometries.set(edges, e); }
      const lines = new THREE.LineSegments(e, EDGES);
      // An element's edges pick nothing (no element of their own: pickAt drops what they meet), yet every click and hover tested
      // each segment within a few pixels (docs/plan-performance.md, S1.7). Its linework (below) is picked as before.
      lines.raycast = NO_RAYCAST;
      into.add(lines);
    }
    // A curved surface's outline where it turns from the camera (silhouettes.ts, decision 1773): picked by nothing, as the edges.
    if (sg) {
      const lines = new THREE.LineSegments(sg, SILHOUETTES);
      lines.raycast = NO_RAYCAST;
      lines.frustumCulled = true;
      lines.userData.silhouette = true;
      into.add(lines);
    }
  };
  add(group, item.positions, item.normals, item.indices, item.edges, item.color);
  const lods: LodSet[] = [];
  const meshes = useSession.getState().meshes;
  for (const p of copy?.parts ?? item.parts ?? []) {
    // A part with a key (a layer) in a group of its own, so a look can show it apart (the 4D simulation's layers).
    let into = group;
    if (p.key) { into = new THREE.Group(); into.userData.part = p.key; group.add(into); }
    // A part sent as another's render placed (decision 3472: a bar set's copies): that render's geometries, shared by every copy, in a
    // group placed by its matrix (the merged drawing instances them, as a copy's: mergedInstances.ts); its arrays are never read.
    const src = !copy && p.of ? refSource(p.of, meshes) : null;
    if (src) { const at = new THREE.Group(); placeCopy(at, p.of!.matrix); into.add(at); into = at; }
    const d = src ?? p;
    // A copy's part laid with its own texture coordinates (a reveal, GitHub #340) keeps its faces' geometry its own.
    const shared = (!!copy && !copy.ownUv.has(p)) || !!src;
    const soft = d.soft;
    const sg = shared && soft ? sharedGeometry(soft, 'silhouettes', () => silhouetteGeometry(soft)!) : silhouetteGeometry(soft);
    // A reference draws its mesh's finest level alone: its copies are instanced by the merged drawing, which draws the finest only
    // (a bridge's 14,000 bars made 38,000 levels of objects the window never drew); one drawn as itself (lit, settling) is a few bars.
    if (!d.lods?.length || src) { add(into, d.positions, d.normals, d.indices, d.edges, p.color, p.material, p.grain, sg, shared, d.uv); continue; }
    const levels = [d, ...d.lods.map((l) => copyArrays(l, d.edges))].map((m, k) => {
      const g = new THREE.Group();
      g.visible = k === 0;
      // A level of detail: hidden for a coarser copy, still the one a click meets (seen3d.ts).
      g.userData.lodLevel = true;
      // The silhouettes on every level, as the part's edges (GitHub #201, decision 2150): the copy holds them within its error,
      // and a curve far off kept its outline only while drawn whole.
      add(g, m.positions, m.normals, m.indices, m.edges, p.color, p.material, p.grain, sg, shared);
      if (k > 0) g.traverse((c) => { c.raycast = NO_RAYCAST; });
      into.add(g);
      return g;
    });
    // A copy's sphere in the world, as an element built in place has it (its levels are chosen by the camera's distance to it).
    const sphere = sphereOf(d.positions);
    const at = copy?.matrix ?? (src ? p.of!.matrix : null);
    if (at) { const c = placedPoints(Float32Array.from(sphere.centre), at); sphere.centre = [c[0], c[1], c[2]]; }
    lods.push({ levels, errors: d.lods.map((l) => l.error), ...sphere });
  }
  if (lods.length) group.userData.lods = lods;
  if (copy) { placeCopy(group, copy.matrix); group.userData.copyOf = copy.mesh.id; }
  // Linework (a DXF's 3D lines, the shapes drafted on a view's plane: decision 312): lines in space, in their own colour, picked as their element.
  if (item.lines?.length) {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(item.lines, 3));
    // A bare wall opening's outline (decision 312): drawn only while selected, its face (unseen) taking the click in the hole.
    // A platform's outline (issue #306) the same: its face lies over its terrain and takes the click there (platformPick.ts).
    const opening = item.type === 'IfcOpeningElement';
    const platform = isPlatformItem(item);
    const lines = new THREE.LineSegments(g, opening || platform ? UNSEEN_LINE : item.ghostLines ? ghostLineMaterial(item.color) : lineworkMaterial(item.color));
    lines.userData.nodeId = item.nodeId;
    lines.userData.linework = opening || platform ? '' : item.color;
    if (platform) {
      lines.position.z = PLATFORM_LINE_LIFT;
      const face = platformFace(item.lines);
      if (face) {
        const hit = new THREE.Mesh(face, UNSEEN_FACE);
        hit.userData.nodeId = item.nodeId;
        hit.userData.pickOnly = true;
        hit.userData.over = true;
        group.add(hit);
      }
    }
    if (item.ghostLines) { lines.userData.ghost = true; lines.userData.ghostReference = !!item.ghostReference; lines.renderOrder = GHOST_RENDER_ORDER; }
    group.add(lines);
    if (opening && item.lines.length >= 18) {
      const q = item.lines;
      // The outline's first three segments' starts are three corners; the fourth closes the quad.
      const corner = (k: number) => [q[k * 6], q[k * 6 + 1], q[k * 6 + 2]];
      const quad = new THREE.BufferGeometry();
      quad.setAttribute('position', new THREE.BufferAttribute(new Float32Array([...corner(0), ...corner(1), ...corner(2), ...(q.length >= 24 ? corner(3) : corner(2))]), 3));
      quad.setIndex([0, 1, 2, 0, 2, 3]);
      const hit = new THREE.Mesh(quad, UNSEEN_FACE);
      hit.userData.nodeId = item.nodeId;
      hit.userData.pickOnly = true;
      group.add(hit);
    }
  }
  // Its matrices worked out again only when it moves (heldMatrices.ts, decision 2272): a tower's spent 8 ms a frame.
  holdMatrices(group);
  return group;
}

/** The caps' hatch lines, as thin as a sheet's (one material, shared). */
const HATCH = new THREE.LineBasicMaterial({ color: 0x2b2b2b });
HATCH.userData.shared = true;

/** Cut outlines on the caps: a little heavier than the model's edges, so the cut reads first. */
const CAP_EDGE_PX = 1.6;

/**
 * An element's caps where the section cuts it (view.caps): each part's in
 * its own material, as its faces are, outlined in the cut's line.
 */
function capsOf(item: CapItem): THREE.Group {
  const group = new THREE.Group();
  group.userData.nodeId = item.nodeId;
  group.userData.caps = true;
  const edges: number[] = [];
  const hatch: number[] = [];
  for (const p of item.parts) {
    if (p.fill) {
      // As a sheet draws the cut: the material's section fill, flat, and its hatch over it.
      const g = new THREE.BufferGeometry();
      g.setAttribute('position', new THREE.BufferAttribute(p.positions, 3));
      g.setAttribute('normal', new THREE.BufferAttribute(p.normals, 3));
      g.setIndex(new THREE.BufferAttribute(new Uint32Array(p.indices.buffer, p.indices.byteOffset, p.indices.length), 1));
      const fill = cssColor(p.fill);
      const mesh = new THREE.Mesh(g, new THREE.MeshBasicMaterial({ color: new THREE.Color(fill?.hex ?? '#ffffff') }));
      mesh.userData.nodeId = item.nodeId;
      group.add(mesh);
      if (p.hatch) for (const v of p.hatch) hatch.push(v);
    } else addSurface(group, item.nodeId, p.positions, p.normals, p.indices, p.color, p.material);
    for (const v of p.edges) edges.push(v);
  }
  if (hatch.length) {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(new Float32Array(hatch), 3));
    const lines = new THREE.LineSegments(g, HATCH);
    lines.raycast = NO_RAYCAST;
    group.add(lines);
  }
  if (edges.length) {
    const mat = new LineMaterial({ color: 0x1e2a3a, linewidth: CAP_EDGE_PX });
    const lines = new LineSegments2(new LineSegmentsGeometry().setPositions(edges), mat);
    lines.onBeforeRender = (renderer) => { renderer.getSize(mat.resolution); };
    lines.raycast = NO_RAYCAST;
    group.add(lines);
  }
  // A cap picks as its element (forum topic 639): a click or the cursor on the cut face takes the element it closes. Marked,
  // so the face tools (which act on an element's own faces) pass over it; its lines pick nothing.
  for (const c of group.children) if ((c as THREE.Mesh).isMesh) c.userData.cap = true;
  return group;
}

/** Each element's box (its parts' too), worked out once per item, for what a clipping plane takes away wholly. */
const boxes = new WeakMap<RenderItem, number[] | null>();
function itemBox(item: RenderItem): number[] | null {
  if (boxes.has(item)) return boxes.get(item)!;
  // A copy of a shared mesh (decision 2407): its mesh's box placed.
  if (isCopy(item)) { const b = copyBox(item, useSession.getState().meshes); if (b) boxes.set(item, b); return b; }
  const meshes = useSession.getState().meshes;
  let b: number[] | null = null;
  const take = (own: number[] | null) => { if (own) b = b ? [Math.min(b[0], own[0]), Math.min(b[1], own[1]), Math.min(b[2], own[2]), Math.max(b[3], own[3]), Math.max(b[4], own[4]), Math.max(b[5], own[5])] : own; };
  take(item.positions?.length ? boxOf(item.positions) : null);
  // A part sent as another's render placed (decision 3472): its mesh part's box placed, its points never made.
  for (const p of item.parts ?? []) take(p.of ? refBox(p, meshes) : p.positions?.length ? boxOf(p.positions) : null);
  boxes.set(item, b);
  return b;
}

/** Whether a section box, a section or the storeys' cut takes an element away wholly (decision 498: nothing of it to select). */
function clipped(item: RenderItem, planes: readonly THREE.Plane[]): boolean {
  if (!planes.length) return false;
  const b = itemBox(item);
  return !!b && clippedAway(b, planes);
}

/**
 * An element lit as the selection (the user's selection colour) or as the one under the cursor (their preselection colour,
 * a little fainter); off, its own look back. Settings: app/highlight.ts.
 */
function highlight(group: THREE.Object3D, on: boolean, hex: string = selectionColour(), glow = 0.45) {
  const lit = new THREE.Color(hex);
  group.traverse((c) => {
    // Lit: drawn as itself, not merged (merged3d.ts).
    c.userData.lit = on;
    // Linework has no faces to glow: its lines take the selection's colour.
    if (typeof c.userData.linework === 'string') {
      const own = c.userData.ghost ? ghostLineMaterial : lineworkMaterial;
      const colour = litLineColour(c.userData.linework, on, hex, !!c.userData.ghostReference);
      (c as THREE.LineSegments).material = colour ? own(colour) : UNSEEN_LINE;
      return;
    }
    const m = (c as THREE.Mesh).material as THREE.MeshStandardMaterial | undefined;
    // Off, a glowing material gets its own glow back (or a light fixture's body the glow of its lamp: lampGlow).
    const own = (m?.userData.emissive ?? m?.userData.lampGlow) as { hex: number; intensity: number } | undefined;
    if (m && 'emissive' in m) m.emissive = on ? lit : new THREE.Color(own?.hex ?? 0);
    if (m && 'emissiveIntensity' in m) m.emissiveIntensity = on ? glow : own?.intensity ?? 0;
  });
}

/**
 * A module's look (a phase's, the 4D simulation's): hidden, or its faces tinted and see-through; a part (a layer) its own
 * look or hidden; none: its own colours back. The same look as last time leaves the materials as they are (a simulation's
 * day that changes nothing for an element costs nothing).
 */
function look(group: THREE.Object3D, l: Look | undefined) {
  group.visible = !l?.hidden;
  if (group.userData.look === l) return;
  group.userData.look = l;
  paint(group, l);
}

function paint(group: THREE.Object3D, l: Look | undefined) {
  // The element's own meshes take its look; a part's group (a layer) its own, or the element's without the parts'.
  const base = l?.parts ? { ...l, parts: undefined } : l;
  const visit = (c: THREE.Object3D) => {
    if (c !== group && c.userData.part) {
      const own = partLook(l?.parts, c.userData.part as string);
      c.visible = !own?.hidden;
      paint(c, own ?? base);
      return;
    }
    tint(c, l);
    for (const k of c.children) visit(k);
  };
  visit(group);
}

function tint(c: THREE.Object3D, l: Look | undefined) {
  const m = (c as THREE.Mesh).material as THREE.MeshStandardMaterial | undefined;
  if (!m || !('emissive' in m)) return;
  if (m.userData.own === undefined) m.userData.own = m.color.getHex();
  m.color.setHex(l?.color ? new THREE.Color(l.color).getHex() : m.userData.own as number);
  // A see-through material (glass) stays as see-through as it is, and fades further with the look.
  // Glass letting light through (the realistic view) is drawn whole: the light comes through it, not past it.
  const through = !!m.userData.glass && (m as THREE.MeshPhysicalMaterial).transmission > 0;
  const opacity = (l?.opacity ?? 1) * (through ? 1 : (m.userData.opacity as number | undefined) ?? 1);
  // Turning see-through, or back, changes the shader three.js compiled: it must be told.
  if (m.transparent !== opacity < 1) m.needsUpdate = true;
  m.transparent = opacity < 1;
  m.opacity = opacity;
  m.depthWrite = opacity >= 1;
  // What is seen through casts no shadow (a buildable volume, a phase shown faded), nor does glass.
  (c as THREE.Mesh).castShadow = opacity >= 1 && !m.userData.glass;
}

/** Free an object's GPU resources: geometries, materials and their textures (not the shared ones). */
function dispose(o: THREE.Object3D) {
  const free = (m: THREE.Material) => {
    if (m.userData.shared) return;
    const map = (m as THREE.MeshStandardMaterial).map;
    if (map && !map.userData.shared) map.dispose();
    // A moment later (in-app report #330): the new elements drawn first keep its shader program compiled.
    releaseMaterial(m);
  };
  o.traverse((c) => {
    const m = c as THREE.Mesh;
    // A copy's geometry is its mesh's, shared by every copy (copies3d.ts): let go only with the mesh.
    if (!m.geometry?.userData.shared) m.geometry?.dispose();
    const mat = m.material as THREE.Material | THREE.Material[] | undefined;
    if (Array.isArray(mat)) mat.forEach(free); else if (mat) free(mat);
    // A planting's body unseen under its detailed plants (vegetation3d.ts hideBody): its own material too.
    if (c.userData.vegOwn) free(c.userData.vegOwn as THREE.Material);
    if ((c as THREE.Light).isLight) (c as THREE.Light).dispose();
  });
}

/** The lowest storey's elevation (0 at most): where the grid's axes lie. */
const gridBase = (nodes: Map<string, NodeDto>) => {
  let base = 0;
  for (const n of nodes.values()) if (n.type === 'IfcBuildingStorey') base = Math.min(base, Number(n.props.elevation ?? 0));
  return base;
};
/** A named face as the engine gives it (core.faceAt), or a body's flat face (studio.faceAt: no role, no label). */
/** A face under a face tool: its outline lit, and a tool's arrow on it when it gives one (Rotate grain's grain, decision 2880: segments). */
interface FaceDto { role?: string; label?: string; normal: number[]; outline: number[][]; arrow?: number[][][] }

/** Whether a face or pick tool takes an element of this class ('*': any). */
const takesType = (types: string[], type: string) => types.includes('*') || types.includes(type);
/** Tab's cycle in the 3D view: its key, and how far (px) the pointer may drift and stay on it. */
const CYCLE_3D = '3d-cycle';
const CYCLE_3D_TOL = 4;

/** Where a ray hit: the point, and the hit triangle's normal in the world (an instance's turned by its matrix first). */
function faceHit(hit: THREE.Intersection): FaceHit {
  const n = hit.face ? hit.face.normal.clone() : null;
  const inst = hit.object as THREE.InstancedMesh;
  if (n && inst.isInstancedMesh && hit.instanceId !== undefined) { const m = new THREE.Matrix4(); inst.getMatrixAt(hit.instanceId, m); n.transformDirection(m); }
  n?.transformDirection(hit.object.matrixWorld);
  return { point: [hit.point.x, hit.point.y, hit.point.z], ...(n ? { normal: [n.x, n.y, n.z] } : {}) };
}

/**
 * The flat face of a mesh a hit lies on, from the triangle and its coplanar neighbours (meshFaceOutline.ts): what a face tool
 * lights when the engine names no face there (a mesh, an imported body). Its normal is the hit triangle's; null for a line or a
 * hit with no triangle. Kept for the last geometry and triangle, so the pointer resting on a face does not walk the mesh again.
 */
let lastMeshFace: { geo: THREE.BufferGeometry; tri: number; inst?: number; at: string; face: FaceDto | null } | null = null;
function meshFaceOfHit(hit: THREE.Intersection): FaceDto | null {
  const mesh = hit.object as THREE.Mesh;
  const geo = mesh.geometry as THREE.BufferGeometry | undefined;
  const pos = geo?.getAttribute('position');
  if (!mesh.isMesh || !geo || !pos || hit.faceIndex == null || !hit.face) return null;
  const m = mesh.matrixWorld.clone();
  const inst = mesh as unknown as THREE.InstancedMesh;
  if (inst.isInstancedMesh && hit.instanceId !== undefined) { const im = new THREE.Matrix4(); inst.getMatrixAt(hit.instanceId, im); m.multiply(im); }
  const at = m.elements.join(',');
  if (lastMeshFace && lastMeshFace.geo === geo && lastMeshFace.tri === hit.faceIndex && lastMeshFace.inst === hit.instanceId && lastMeshFace.at === at) return lastMeshFace.face;
  const outline = meshFaceOutline(pos.array as ArrayLike<number>, geo.index ? (geo.index.array as ArrayLike<number>) : null, hit.faceIndex, m.elements);
  const n = faceHit(hit).normal;
  const face = outline && n ? { normal: n, outline } : null;
  lastMeshFace = { geo, tri: hit.faceIndex, inst: hit.instanceId, at, face };
  return face;
}

/**
 * A face lit up: its outline filled, a hair off it towards the viewer, and drawn round. Align's planes (`through`: drawn over
 * the model, report 390 follow-up, decision 4911): the one a click takes filled stronger and drawn round with a thick solid line,
 * the other candidates (`light`) filled faintly with a thinner solid line, both seen through the wall they lie in.
 */
function faceMesh(face: FaceDto, light = false, through = false): THREE.Object3D {
  const n = new THREE.Vector3(face.normal[0], face.normal[1], face.normal[2]).normalize();
  const pts = face.outline.map((p) => new THREE.Vector3(p[0], p[1], p[2]).addScaledVector(n, 0.004));
  const seed = Math.abs(n.x) < 0.9 ? new THREE.Vector3(1, 0, 0) : new THREE.Vector3(0, 1, 0);
  const u = new THREE.Vector3().crossVectors(n, seed).normalize();
  const v = new THREE.Vector3().crossVectors(n, u);
  const flat = pts.map((p) => new THREE.Vector2(p.dot(u), p.dot(v)));
  const tris = THREE.ShapeUtils.triangulateShape(flat, []);
  const geo = new THREE.BufferGeometry().setFromPoints(pts);
  geo.setIndex(tris.flat());
  const group = new THREE.Group();
  const look = ALIGN_PLANE_LOOK[light ? 'other' : 'pick'];
  const fill = new THREE.Mesh(geo, new THREE.MeshBasicMaterial({ color: selectionColour(), transparent: true, opacity: through || light ? look.fill : 0.45, side: THREE.DoubleSide, depthWrite: false, depthTest: !through }));
  group.add(fill);
  if (through || light) {
    // A line of so many screen pixels, whatever the zoom (WebGL's own lines are one pixel thin).
    const seg: number[] = [];
    pts.forEach((p, i) => { const q = pts[(i + 1) % pts.length]; seg.push(p.x, p.y, p.z, q.x, q.y, q.z); });
    const mat = new LineMaterial({ color: new THREE.Color(selectionColour()).getHex(), linewidth: look.linePx, transparent: look.line < 1, opacity: look.line, depthTest: !through });
    const edge = new LineSegments2(new LineSegmentsGeometry().setPositions(seg), mat);
    edge.onBeforeRender = (renderer) => { renderer.getSize(mat.resolution); };
    edge.raycast = NO_RAYCAST;
    if (through) { fill.renderOrder = light ? 8 : 9; edge.renderOrder = light ? 9 : 10; }
    group.add(edge);
  } else group.add(new THREE.LineLoop(new THREE.BufferGeometry().setFromPoints(pts), new THREE.LineBasicMaterial({ color: selectionColour() })));
  // The tool's arrow (Panel grain's edge, Rotate grain's grain): thick, a bright core on a dark halo, on top of everything (faceArrow.ts).
  const arrow = face.arrow?.length ? faceArrow(face.arrow, n) : null;
  if (arrow) group.add(arrow);
  return group;
}

/**
 * A section's drawing laid on its cut (section3d.ts): its fills a few
 * millimetres into the kept side, so they close the cut solids, its lines
 * and texts just over them (inside the kept side, so the section's own
 * clipping plane leaves them); what is seen beyond is left to the model.
 * With `annotations`, the dimensions, levels, tags and texts too, where the
 * drawing has them: those beside the building stand in the air on the plane.
 * Without `cut` (the caps drawn in their materials), only those.
 */
function sectionOverlay(d: DrawingDto, annotations: boolean, anisotropy: number, cut = true): THREE.Group {
  const group = new THREE.Group();
  group.name = 'section-overlay';
  // A developed section (jogged, curved, along an element) piece by piece, each on its own plane.
  for (const piece of sectionPieces(d)) {
  const f = piece.frame;
  const basis = (lift: number) => {
    const o = drawingPoint(f, 0, 0, lift);
    return new THREE.Matrix4().makeBasis(new THREE.Vector3(...f.right), new THREE.Vector3(...f.up), new THREE.Vector3(...f.dir)).setPosition(o.x, o.y, o.z);
  };
  const fillAt = basis(0.004), lineAt = basis(0.002);
  for (const pen of piece.pens) {
    if (!onCut(pen.layer, annotations)) continue;
    // With the caps in their materials, the drawing's own cut (fills, hatches, outlines) is not laid over them.
    if (!cut && CUT_LAYERS.has(pen.layer)) continue;
    if (pen.texts?.length) {
      for (const t of pen.texts) { const m = textMesh(t, d.scale, f, pen.stroke, anisotropy); if (m) group.add(m); }
      continue;
    }
    const fill = cssColor(pen.fill);
    if (fill && pen.loops?.length) {
      const shapes = evenOddShapes(pen.loops).map(({ outer, holes }) => {
        const s = new THREE.Shape();
        const path = (p: THREE.Path, l: number[]) => { p.moveTo(l[0], l[1]); for (let k = 2; k + 1 < l.length; k += 2) p.lineTo(l[k], l[k + 1]); p.closePath(); };
        path(s, outer);
        for (const h of holes) { const hp = new THREE.Path(); path(hp, h); s.holes.push(hp); }
        return s;
      });
      const geo = new THREE.ShapeGeometry(shapes);
      geo.applyMatrix4(fillAt);
      group.add(new THREE.Mesh(geo, new THREE.MeshBasicMaterial({
        color: new THREE.Color(fill.hex), transparent: fill.opacity < 1, opacity: fill.opacity, side: THREE.DoubleSide,
        polygonOffset: true, polygonOffsetFactor: -1, polygonOffsetUnits: -2,
      })));
    }
    const stroke = cssColor(pen.stroke);
    // Dashed as on paper, the whole pattern in the model's metres at the view's scale; as wide as the pen on a sheet at 100 %.
    const segs = pen.dash && pen.dash.length >= 2 ? dashSegments(pen.segments ?? [], pen.dash, d.scale) : pen.segments ?? [];
    if (stroke && segs.length >= 4) {
      const pos = new Float32Array((segs.length / 2) * 3);
      for (let k = 0; k + 1 < segs.length; k += 2) {
        const v = new THREE.Vector3(segs[k], segs[k + 1], 0).applyMatrix4(lineAt);
        pos.set([v.x, v.y, v.z], (k / 2) * 3);
      }
      const geo = new LineSegmentsGeometry().setPositions(pos);
      const mat = new LineMaterial({ color: new THREE.Color(stroke.hex).getHex(), linewidth: penPixels(pen.width), transparent: stroke.opacity < 1, opacity: stroke.opacity });
      const lines = new LineSegments2(geo, mat);
      // Its width is in the screen's pixels: the material learns the screen's size as it is drawn.
      lines.onBeforeRender = (renderer) => { renderer.getSize(mat.resolution); };
      group.add(lines);
    }
  }
  }
  return group;
}

/** Pixels to a text's em on its canvas: sharp up close, mipmapped further off. */
const TEXT_PX = 64;

/**
 * A drawing's text on the section's plane: a quad as large as the 2D drawing
 * sets it (section3d.textQuad, at the view's scale), its words drawn on a
 * canvas in the same font; facing the viewer and reading left to right from
 * the side the section looks from (from behind, it is not drawn).
 */
function textMesh(t: DrawingText, scale: number | undefined, f: ViewFrameDto, color: string | null, anisotropy: number): THREE.Mesh | null {
  if (!t.text.trim() || !(t.height > 0)) return null;
  const canvas = document.createElement('canvas');
  const ctx = canvas.getContext('2d');
  if (!ctx) return null;
  const setup = () => { ctx.font = textFont(t, TEXT_PX); ctx.textBaseline = 'alphabetic'; ctx.textAlign = 'left'; };
  setup();
  const m = ctx.measureText(t.text);
  // The font's box over and under the line the text stands on.
  const ascent = m.fontBoundingBoxAscent ?? TEXT_PX * 0.95;
  const descent = m.fontBoundingBoxDescent ?? TEXT_PX * 0.25;
  const pad = 2;
  canvas.width = Math.ceil(m.width + 2 * pad);
  canvas.height = Math.ceil(ascent + descent + 2 * pad);
  setup();
  ctx.fillStyle = cssColor(color)?.hex ?? '#000000';
  ctx.fillText(t.text, pad, pad + ascent);
  // A text centred on its point stands its baseline half its capitals lower, as the PDF does (drawingText.ts).
  const drop = t.baseline === 'middle' ? (CAP_HEIGHT / 2) * TEXT_PX : 0;
  // The quad as large as the canvas (its rounding up, under a pixel, taken in), the anchor where the text stands.
  const q = textQuad(t, scale, (canvas.width - 2 * pad) / TEXT_PX, (ascent - drop) / TEXT_PX, (canvas.height - 2 * pad - ascent + drop) / TEXT_PX, pad / TEXT_PX);
  const pos = new Float32Array(12);
  q.forEach((p, i) => { const w = drawingPoint(f, p.x, p.y, 0.001); pos.set([w.x, w.y, w.z], i * 3); });
  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  geo.setAttribute('uv', new THREE.BufferAttribute(new Float32Array([0, 0, 1, 0, 1, 1, 0, 1]), 2));
  geo.setIndex([0, 1, 2, 0, 2, 3]);
  const map = new THREE.CanvasTexture(canvas);
  map.colorSpace = THREE.SRGBColorSpace;
  map.anisotropy = anisotropy;
  const mesh = new THREE.Mesh(geo, new THREE.MeshBasicMaterial({
    map, transparent: true, depthWrite: false, side: THREE.FrontSide,
    polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -4,
  }));
  mesh.renderOrder = 2;
  return mesh;
}

const gridsOf = (nodes: Map<string, NodeDto>) => [...nodes.values()].filter((n) => n.type === 'IfcGrid');

function Viewport3DView({ onGl, antialias }: { onGl: (ev: 'failed' | 'lost' | 'restored') => void; antialias: boolean }) {
  const host = useRef<HTMLDivElement>(null);
  /** The 3D view this viewport shows now (a saved view's id, else "3d"), for the memory that outlives the viewport (viewState3d.ts). */
  const keyRef = useRef('3d');
  const scene = useRef<THREE.Scene | null>(null);
  const rendererRef = useRef<THREE.WebGLRenderer | null>(null);
  /** The camera in use (perspective or orthographic), for the grips drawn over the scene. */
  const camRef = useRef<THREE.Camera | null>(null);
  /** The view's navigator for the navigation providers (navProviders.ts), made with the scene; offered while the pane is active. */
  const nav3d = useRef<ViewNavigator | null>(null);
  /** Whether this pane is the active one, for the scene's 3D mouse loop (set below, each render). */
  const paneActiveRef = useRef(true);
  /** This view's own camera (its cube and buttons read it); the active pane's is copied to `useCamera`, which commands and shortcuts use (GitHub #390). */
  const ownCamera = useRef(createCameraStore()).current;
  const [navMade, setNavMade] = useState(0);
  // Frames are drawn on demand: when the camera moves, the view resizes or the scene changes.
  const invalidate = useRef<() => void>(() => undefined);
  /** The project's display quality (lod.ts), read by every frame's choice of copies. */
  const qualityRef = useRef<DisplayQuality>('balanced');
  const items = useRef(new Map<string, { item: RenderItem; object: THREE.Group }>());
  /** The elements drawn as instances of shared meshes (instancing.ts). */
  const instances = useRef<InstanceLayer | null>(null);
  /** The meshes the view's copies are drawn from (decision 2407): their shared geometries let go when a mesh leaves. */
  const copyMeshes = useRef(new Map<string, SharedMesh>());
  /** The elements drawn merged by material and chunk (merged3d.ts, decision 1206). */
  const merged = useRef<MergedLayer | null>(null);
  /** The realistic view's detailed plants (vegetation3d.ts), and the plantings' render items already asked about. */
  const vegetation = useRef<VegetationLayer | null>(null);
  const vegAsked = useRef(new WeakSet<RenderItem>());
  /** The point clouds linked, streamed by the camera (pointClouds3d.ts). */
  const cloudLayer = useRef<PointCloudLayer | null>(null);
  // Linked projects held apart (docs/plan-federation-chunks.md, S2): their sources' 3D, shared by every link of one.
  const linkedLayer = useRef<LinkedModelsLayer | null>(null);
  /** The Gaussian splat clouds linked, drawn by Lapin's own renderer (splats3d.ts). */
  const splatLayer = useRef<SplatLayer | null>(null);
  const cloudKeyRef = useRef('[]');
  /** The model's box (the sun's shadows are fitted in it) forgotten: the elements changed. */
  const boxDirty = useRef<() => void>(() => undefined);
  /** What the path tracer renders changed (the elements, their looks, the cut, the lights): its scene is built again (docs/plan-render.md, S4). */
  const traceDirty = useRef<() => void>(() => undefined);
  /** The model changed (not the selection): the rooms' reflection probes placed and baked again (docs/plan-render.md, S3). */
  const probesDirty = useRef<() => void>(() => undefined);
  const repaintTrace = useRef<() => void>(() => undefined);
  /** The cut elements' caps, by element (a section or the section box shown). */
  const caps = useRef(new Map<string, THREE.Group>());
  /** The caps' meshes as the engine sent them, for the walker to collide with. */
  const capItems = useRef<CapItem[]>([]);
  const [capsShown, setCapsShown] = useState(0);
  const toolId = useUi((s) => s.tool);
  const tool = findTool(toolId);
  // What a click does, kept current for the listeners set up once.
  const clickRef = useRef<(hit: { nodeId: string | null; ground: Vec2 | null; mods: Mods; face?: FaceHit; part?: string; ray?: { origin: number[]; dir: number[] } }) => void>(() => undefined);
  /** The classes a face tool works on (null: no face tool on), for the hover that lights up the face under the cursor. */
  const faceTypes = useRef<string[] | null>(null);
  /** The query that names the face under the cursor for the face tool on. */
  const faceQuery = useRef('core.faceAt');
  const clearFace = useRef<() => void>(() => undefined);
  const [faceLabel, setFaceLabel] = useState<{ text: string; kind?: string; x: number; y: number } | null>(null);
  /** The reference plane under the cursor (no tool on), drawn stronger. */
  const [planeHover, setPlaneHover] = useState<string | null>(null);
  const planeHoverRef = useRef<string | null>(null);
  /** Walking: started and stopped by the walk's store (set up with the scene). */
  const walkApi = useRef<{ start(w: WalkStart): void; stop(): void; changed(): void }>({ start: () => undefined, stop: () => undefined, changed: () => undefined });
  /** The section the camera was last turned to, so it turns once per showing, not on every edit. */
  const framedSection = useRef<string | null>(null);
  const elevationRef = useRef(0);
  /** The clipping planes: a section's shown in 3D, and the cut above the storeys shown; the renderer takes both. */
  const sectionClip = useRef<THREE.Plane[]>([]);
  const storeyClip = useRef<THREE.Plane[]>([]);
  /** The joints the seams took away, drawn again where their neighbours are hidden (joints3d.ts, GitHub #263). */
  const joints = useRef<JointLayer | null>(null);
  const jointsDirty = useRef<() => void>(() => undefined);
  const applyClip = () => {
    const all = [...sectionClip.current, ...storeyClip.current];
    if (rendererRef.current) rendererRef.current.clippingPlanes = all;
    // A neighbour the cut takes away wholly is hidden too.
    jointsDirty.current();
    traceDirty.current();
    useClip3d.setState({ planes: all.map((p) => ({ normal: [p.normal.x, p.normal.y, p.normal.z], constant: p.constant })) });
  };
  useUi((s) => s.storeyId);
  useSession((s) => s.nodes);
  const quality = useSession((s) => displayQualityOf(s.nodes));
  // The user's selection and preselection colours (View → Preferences → Display): a change lights the elements again.
  const selColour = useHighlight((h) => h.selectColour);
  const preColour = useHighlight((h) => h.preselectColour);
  const preselect = useHighlight((h) => h.preselect);
  // The element under the cursor, lit before a click (null: none, or no preselection).
  const [hover3d, setHover3d] = useState<string | null>(null);
  const hover3dRef = useRef<string | null>(null);
  qualityRef.current = quality;
  useEffect(() => { invalidate.current(); }, [quality]);
  // While a shape is drawn on a face or a distance set on the canvas, the face's name is put away: it would cover them.
  const faceSketching = useFaceSketch((st) => !!st.spec), directSketching = useDirect((st) => !!st.tool);
  const sketching = faceSketching || directSketching, dragging = useAxisDrag((st) => !!st.spec);
  const onCanvasEdit = sketching || dragging;
  const storey = activeStorey();
  elevationRef.current = num(storey ?? undefined, 'elevation');

  useEffect(() => { clearFace.current(); setFaceLabel(null); }, [toolId]);
  faceTypes.current = tool?.gesture?.kind === 'face' ? tool.gesture.types : null;
  faceQuery.current = tool?.gesture?.kind === 'face' ? tool.gesture.query ?? 'core.faceAt' : 'core.faceAt';

  clickRef.current = ({ nodeId, ground, mods, face, part, ray }) => {
    const g = tool?.gesture;
    // A member of a group picks the group (docs/groups.md); drilling, a part its wholes first (platform/assemblies.ts).
    if (!g) {
      for (const h of pickHandlers) if (h(nodeId ?? null, part)) return;
      const node = nodeId ? useSession.getState().nodes.get(nodeId) : undefined;
      // An element of a link held apart (linkId#GlobalId): selected by its key, read-only, shown by Properties.
      if (!node && nodeId && linkedLayer.current?.isKey(nodeId)) { pickByMods(nodeId, mods, currentNavStyle(), clickAddsNow()); return; }
      // A part its module selects on its own (a stair's railing, forum topic 102): owner#tag, as a grid's axis.
      // At the part level (the Select menu, forum topic 643), any part with a key: a connection's bolt, a roof's timber member.
      noteHitPart(node?.id, part);
      const tag = node && part ? subSelectionTag(node, part) ?? (useSelectFilter.getState().level === 'part' ? `part:${part}` : null) : null;
      pickByMods(node && pickable(node) ? (tag ? `${node.id}#${tag}` : node.id) : null, mods, currentNavStyle(), clickAddsNow());
      return;
    }
    // In 3D a pick-then-point tool completes with its pick alone (the tool's default for the second point).
    if (g.kind === 'face' || g.kind === 'pick' || g.kind === 'pickThenPoint') {
      const node = nodeId ? useSession.getState().nodes.get(nodeId) : undefined;
      // A tool that finds its face from the ray (a driving body's ghost face, decision 3182), whatever is hit.
      if (g.kind === 'face' && g.ray && ray) { void completeTool(tool!, { points: [], entity: node, face, ray }); return; }
      if (!node || !takesType(g.types, node.type)) { useSession.setState({ error: 'Pick an element this tool works on.' }); return; }
      // The point where the face was clicked (a door at the height clicked on its wall), not where the ray meets the level behind it.
      const at = face?.point?.length && face.point.length >= 2 ? { x: face.point[0], y: face.point[1] } : ground;
      void completeTool(tool!, { points: at ? [at] : [], entity: node, face, mods });
      return;
    }
    // Tools that take points: the 3D placement host's (Place3D.tsx, snapped).
    if (isPointGesture(g)) return;
  };

  useEffect(() => {
    const el = host.current!;
    // The faster graphics chip where a laptop has two (forum topic 162): a model seen close fills the screen, and the
    // integrated chip a webview is often given by default could barely turn the view.
    // Made and checked here (glContext.ts), on a canvas of its own and again by every setup (StrictMode runs a setup twice: each needs a
    // fresh renderer, the passes and probes it makes hold its state); released in the cleanup. Viewport3D answers a failure or a loss.
    const madeRenderer = createUsableRenderer(() => new THREE.WebGLRenderer({ antialias, powerPreference: 'high-performance' }));
    if (!madeRenderer.ok) { onGl('failed'); return; }
    const renderer = madeRenderer.renderer;
    const onLost = (e: Event) => { e.preventDefault(); onGl('lost'); };
    const onRestored = () => onGl('restored');
    renderer.domElement.addEventListener('webglcontextlost', onLost);
    renderer.domElement.addEventListener('webglcontextrestored', onRestored);
    renderer.setPixelRatio(window.devicePixelRatio);
    renderer.setClearColor(CLEAR[currentViewTheme()]);
    rendererRef.current = renderer;
    // Help → About and reports read the graphics from this context rather than making one of their own (diagnostics.ts).
    setViewportGl(renderer.getContext());
    // The room metals and glossy faces reflect (materialLook.ts): this renderer's own, the one the view's materials take.
    viewReflections(renderer);
    el.appendChild(renderer.domElement);
    THREE.Object3D.DEFAULT_UP.set(0, 0, 1);
    const s = new THREE.Scene();
    // Its elements' matrices worked out only when one moves (heldMatrices.ts, decisions 2272 and 3593).
    holdScene(s);
    scene.current = s;
    // How the view renders: as a drawing, medium or realistic (render3d.ts), the passes made once.
    const realism = new Realism(renderer, s);
    // The light fixtures, lamps and glowing materials as lights in the medium and realistic views (lights3d.ts, docs/plan-render.md S2).
    const rig = new LightRig();
    s.add(rig.group);
    // The rooms' reflection probes in the medium and realistic views (probes.ts, probes3d.ts, docs/plan-render.md S3): placed
    // on the rooms from the glossy faces drawn, baked a few faces a frame, nearest first; a weak chip gets fewer and smaller.
    const probes = new ReflectionProbes(renderer, s, reflections(renderer));
    const weak = (() => {
      try {
        const gl = renderer.getContext();
        const info = gl.getExtension('WEBGL_debug_renderer_info');
        return weakGpu(String(gl.getParameter(info ? info.UNMASKED_RENDERER_WEBGL : gl.RENDERER) ?? ''), renderer.capabilities.maxTextureSize);
      } catch { return false; }
    })();
    realism.weak = weak;
    // The lamps without shadows kept to their rooms, and the light bounced in the rooms (roomLight.ts, roomLight3d.ts).
    const roomLight = new RoomLight(renderer, s);
    // Room volumes, openings, drafted shapes and grids: aids of the screen, neither reflected nor reflecting.
    const PROBE_SKIP = new Set(['IfcSpace', 'IfcOpeningElement', 'IfcAnnotation', 'IfcGrid', 'IfcEarthworksCut']);
    let probeTimer = 0;
    const placeProbesNow = () => {
      const p = useRenderProfile.getState().profile;
      if (p !== 'medium' && p !== 'realistic') return;
      const rooms = [];
      const shiny: ProbeVec3[] = [];
      for (const { item, object } of items.current.values()) {
        if (item.type === 'IfcSpace') { const r = roomOfObject(item.nodeId, object); if (r) rooms.push(r); continue; }
        if (probes.on && object.visible && !PROBE_SKIP.has(item.type)) glossySamples(object, shiny);
      }
      roomLight.setRooms(rooms);
      if (probes.on) probes.place(placeProbes(rooms, onVoxels(shiny, 0.5)));
    };
    const placeProbesSoon = () => {
      clearTimeout(probeTimer);
      probeTimer = window.setTimeout(() => { placeProbesNow(); invalidate.current(); }, 250);
    };
    probesDirty.current = () => { probes.patchAll(s); placeProbesSoon(); };
    /**
     * What the captures go through, found once for a run of bakes (decision 3552): the scene walked once (95,000 objects on the
     * stress tower took 35 ms a bake), then kept until anything but the camera changes (invalidate) or a bake starts again after
     * frames without one. Lines, points and sprites (hidden by a capture), the meshes (put out by the bounce's), the grids.
     */
    let captureList: { lines: THREE.Object3D[]; meshes: THREE.Object3D[]; aids: THREE.Object3D[] } | null = null;
    const captureObjects = () => {
      if (captureList) return captureList;
      const list: { lines: THREE.Object3D[]; meshes: THREE.Object3D[]; aids: THREE.Object3D[] } = { lines: [], meshes: [], aids: [] };
      s.traverse((o) => {
        const x = o as THREE.Object3D & { isLine?: boolean; isPoints?: boolean; isSprite?: boolean; isLineSegments2?: boolean; material?: { isLineMaterial?: boolean } };
        if (o.name === 'ref-planes' || o.name === 'ground-grid') list.aids.push(o);
        if (x.isLine || x.isPoints || x.isSprite || x.isLineSegments2 || x.material?.isLineMaterial) list.lines.push(o);
        else if (x.material) list.meshes.push(o);
      });
      return (captureList = list);
    };
    /** What a probe's capture leaves out (lines, room volumes, the grids) and the realistic sky round the probe: the restore. */
    const prepareCapture = (at: ProbeVec3) => {
      // The merged drawing (decision 1209) leaves out its line batches and the skipped elements' batches the same way.
      const release = merged.current?.hold();
      const hidden: THREE.Object3D[] = [];
      const hide = (o: THREE.Object3D | undefined) => { if (o?.visible) { o.visible = false; hidden.push(o); } };
      for (const { item, object } of items.current.values()) if (PROBE_SKIP.has(item.type)) hide(object);
      // Hidden whatever their parents' visibility (what a hidden parent holds is not drawn either way): the same capture as a
      // walk over what is visible.
      const list = captureObjects();
      for (const o of list.aids) hide(o);
      for (const o of list.lines) hide(o);
      const sky = realism.sky, shown = sky.visible, where = sky.position.clone();
      sky.visible = realism.spec.sky;
      sky.position.set(at[0], at[1], at[2]);
      return () => { for (const o of hidden) o.visible = true; sky.visible = shown; sky.position.copy(where); release?.(); };
    };
    /**
     * A bounced-light probe's capture: what the reflection probes' leaves out, the sky's dome away (the sky's light comes as
     * the background, as strong as it lights the faces, so the probe takes what the faces outside take), glossy faces
     * reflecting nothing; the lamps' mode: the lamps alone (no sun, no sky, a black background).
     */
    const BLACK = new THREE.Color(0, 0, 0);
    const prepareBounce = (mode: 'off' | 'lamps' | 'all') => {
      const restore = prepareCapture([0, 0, 0]);
      const sky = realism.sky, skyShown = sky.visible;
      sky.visible = false;
      const background = s.background, bgIntensity = s.backgroundIntensity, envIntensity = s.environmentIntensity;
      const sunI = sun.intensity, hemiI = hemi.intensity;
      const pu = probes.uniforms, outside = pu.probeOutside.value, count = pu.probeCount.value;
      pu.probeOutside.value = 0; pu.probeCount.value = 0;
      // A glowing diffuser's look is not its light (that is its lamp's, in lumens): a strength of 1 is hundreds of times a lit wall at night.
      const glowing: [THREE.MeshStandardMaterial, number][] = [];
      const dim = (o: THREE.Object3D) => {
        const m = (o as THREE.Mesh).material as THREE.MeshStandardMaterial | THREE.MeshStandardMaterial[] | undefined;
        for (const x of Array.isArray(m) ? m : m ? [m] : []) if (x.emissiveIntensity > 0 && x.emissive && (x.emissive.r || x.emissive.g || x.emissive.b)) { glowing.push([x, x.emissiveIntensity]); x.emissiveIntensity = 0; }
      };
      // Every mesh of the capture's list (a hidden one's material put out too changes nothing drawn; restored after).
      for (const o of captureObjects().meshes) dim(o);
      // The merged batches (decision 1209) are shown only while the scene is drawn: their copies put out as well.
      for (const o of merged.current?.objects() ?? []) dim(o);
      if (mode === 'lamps') { s.background = BLACK; sun.intensity = 0; hemi.intensity = 0; s.environmentIntensity = 0; }
      else { s.background = s.environment ?? BLACK; s.backgroundIntensity = s.environment ? s.environmentIntensity : 1; }
      return () => {
        s.background = background; s.backgroundIntensity = bgIntensity; s.environmentIntensity = envIntensity;
        sun.intensity = sunI; hemi.intensity = hemiI;
        pu.probeOutside.value = outside; pu.probeCount.value = count;
        for (const [x, i] of glowing) x.emissiveIntensity = i;
        sky.visible = skyShown;
        restore();
      };
    };
    let lightSources: LightSourceDto[] = [];
    const lightProfiles = new Map<string, LightProfileDto>();
    let lightsAsked = 0;
    let lightTimer = 0;
    let torn = false; // set by the cleanup: a timer or a reply arriving after it does nothing
    const fetchLights = () => {
      if (torn) return;
      clearTimeout(lightTimer);
      lightTimer = window.setTimeout(async () => {
        if (torn) return;
        const n = ++lightsAsked;
        if (useRenderProfile.getState().profile === 'drawing' || useRenderProfile.getState().profile === 'diagram') { glowFixtures(false); lightSources = []; rig.setProfile('drawing', []); useLightBudget.setState({ total: 0, drawn: 0, shadowed: 0 }); invalidate.current(); return; }
        const list = await query<LightSourceDto[]>('light.sources', {}).catch(() => null);
        if (torn || n !== lightsAsked || !list) return;
        for (const key of new Set(list.map((x) => x.profile).filter((k): k is string => !!k)))
          if (!lightProfiles.has(key)) { const p = await query<LightProfileDto | null>('light.profile', { key }).catch(() => null); if (p) lightProfiles.set(key, p); }
        if (torn || n !== lightsAsked) return;
        glowFixtures(false);
        lightSources = list;
        rig.setProfile(useRenderProfile.getState().profile, liveSources(list), lightProfiles);
        rig.markDirty();
        probes.stale();
        roomLight.stale();
        traceDirty.current();
        invalidate.current();
      }, 120);
    };
    const unlights = useSession.subscribe((st, before) => { if (st.nodes !== before.nodes) fetchLights(); });
    const persp = new THREE.PerspectiveCamera(45, 1, 0.1, 5000);
    persp.up.set(0, 0, 1);
    persp.position.set(18, -22, 16);
    const orthoCam = new THREE.OrthographicCamera(-1, 1, 1, -1, -5000, 5000);
    orthoCam.up.set(0, 0, 1);
    let cam: THREE.PerspectiveCamera | THREE.OrthographicCamera = persp;
    camRef.current = cam;
    // A wheel step held to about a notch before the orbit controls read it (zoom.ts): macOS's accelerated flicks and a 3D mouse's emulated wheel zoom in steps, not in one jump.
    renderer.domElement.addEventListener('wheel', clampWheel, { capture: true, passive: false });
    const controls = new OrbitControls<THREE.PerspectiveCamera | THREE.OrthographicCamera>(persp, renderer.domElement);
    controls.target.set(4, 3, 0);
    controls.update();
    // Two-point perspective (decision 3132): the perspective camera taken level with a shifted lens after anything aims it
    // (the orbit's change, every frame drawn), so what it draws and what a click picks are the same picture. Not while walking
    // (the walk aims the camera itself, the orbit's controls off).
    let twoPoint = false;
    // The view's own field of view (decision 5040: a 3D view's camera, {3D}'s lens), what a walk's wider look gives back.
    let baseFov = 45;
    const level = () => { if (twoPoint && cam === persp && controls.enabled) applyTwoPoint(persp, controls.target); };
    controls.addEventListener('change', level);

    // The camera as the key plan sees and steers it.
    const pose = (): CameraPose => poseOf(cam.position, controls.target);
    const orthoFrustum = (distance: number) => {
      const halfH = distance * Math.tan((persp.fov * Math.PI) / 360);
      orthoCam.left = -halfH * persp.aspect; orthoCam.right = halfH * persp.aspect; orthoCam.top = halfH; orthoCam.bottom = -halfH;
      orthoCam.updateProjectionMatrix();
    };
    const applyPose = (p: CameraPose) => {
      const at = positionOf(p);
      cam.position.set(at.x, at.y, at.z);
      controls.target.set(p.target.x, p.target.y, p.target.z);
      if (cam === orthoCam) orthoFrustum(p.distance);
      controls.update();
    };
    const publishPose = () => {
      const p = pose();
      const next = { ...p, position: { x: cam.position.x, y: cam.position.y, z: cam.position.z }, fov: (persp.fov * Math.PI) / 180, ortho: cam === orthoCam, zoom: cam === orthoCam ? orthoCam.zoom : 1, aspect: persp.aspect, twoPoint };
      ownCamera.setState(next);
      if (paneActiveRef.current) useCamera.setState(next);
    };
    // The camera's pose reaches the interface once a frame (decision 3552): the orbit's moves ask, the frame drawn publishes
    // (draw); a fly-to's steps and the api's jumps publish at once.
    const cameraNews = perFrame(publishPose);
    const publish = () => cameraNews.now();
    let flight = 0;
    const flyTo = (goal: CameraPose, animate = true) => {
      cancelAnimationFrame(flight);
      if (!animate) { applyPose(goal); publish(); return; }
      const from = pose();
      const dAz = Math.atan2(Math.sin(goal.azimuth - from.azimuth), Math.cos(goal.azimuth - from.azimuth));
      const t0 = performance.now();
      const step = (now: number) => {
        const t = Math.min(1, (now - t0) / 250), e = t * (2 - t);
        const mix = (a: number, b: number) => a + (b - a) * e;
        applyPose({ azimuth: from.azimuth + dAz * e, pitch: mix(from.pitch, goal.pitch), distance: mix(from.distance, goal.distance), target: { x: mix(from.target.x, goal.target.x), y: mix(from.target.y, goal.target.y), z: mix(from.target.z, goal.target.z) } });
        publish();
        if (t < 1) flight = requestAnimationFrame(step);
      };
      flight = requestAnimationFrame(step);
    };
    /** The box seen whole from where the camera looks, its middle the target (the Fit button, ZE, ZS). */
    const frameBox = (box: THREE.Box3, animate: boolean, least: number) => {
      const centre = box.getCenter(new THREE.Vector3()), size = box.getSize(new THREE.Vector3());
      const radius = Math.max(size.length() / 2, least);
      const distance = (radius / Math.sin((persp.fov * Math.PI) / 360)) * 1.05;
      flyTo({ ...pose(), target: { x: centre.x, y: centre.y, z: centre.z }, distance }, animate);
    };
    /** The model's main body (decision 446), what Fit frames: what stands far from it (a stray element, a far survey object) left out; empty when nothing is shown. */
    const mainBody = (): THREE.Box3 => {
      const own: THREE.Box3[] = [];
      for (const { object } of live.values()) if (object.visible) { const b = new THREE.Box3().expandByObject(object); if (!b.isEmpty()) own.push(b); }
      // The instanced elements (a large model's): one box; a point cloud only where there is no model (an airborne scan is a district), as plans do.
      const shared = new THREE.Box3();
      layer.expand(shared, useLooks.getState().looks);
      if (!shared.isEmpty()) own.push(shared);
      const cloudBox = cloudLayer.current?.box();
      if (!own.length && cloudBox && !cloudBox.isEmpty()) own.push(cloudBox.clone());
      const core = coreBounds(own.map((b) => [b.min.x, b.min.y, b.max.x, b.max.y] as Bounds));
      const box = new THREE.Box3();
      if (core) for (const b of own) { const mx = (b.min.x + b.max.x) / 2, my = (b.min.y + b.max.y) / 2; if (mx >= core.bounds[0] && mx <= core.bounds[2] && my >= core.bounds[1] && my <= core.bounds[3]) box.union(b); }
      return box;
    };
    /** The view's own pick at a point of the screen, set once picking is set up below (the camera api's probe). */
    let probeAt: CameraApi['probe'] | null = null;
    const api: CameraApi = {
      probe: (x, y, o) => probeAt?.(x, y, o) ?? { hit: null, ray: { origin: [0, 0, 0], dir: [0, 0, -1] } },
      orbitTo: (part, animate = true) => flyTo({ ...pose(), ...part }, animate),
      lookAt: (p) => { const at = cam.position; flyTo(poseOf({ x: at.x, y: at.y, z: at.z }, p), false); },
      moveTo: (p) => { const cur = pose(); const dx = p.x - cam.position.x, dy = p.y - cam.position.y; flyTo({ ...cur, target: { x: cur.target.x + dx, y: cur.target.y + dy, z: cur.target.z } }, false); },
      setHeight: (z) => { const cur = pose(); flyTo({ ...cur, target: { ...cur.target, z: cur.target.z + (z - cam.position.z) } }, false); },
      fit: (animate = true) => {
        const box = mainBody();
        if (box.isEmpty()) box.set(new THREE.Vector3(-5, -5, 0), new THREE.Vector3(5, 5, 3));
        frameBox(box, animate, 1);
      },
      // The selection framed (ZS, Shift+Z; report 207): what is small is seen close, down to 0.3 m across.
      fitBox: (b, animate = true) => frameBox(new THREE.Box3(new THREE.Vector3(b.min.x, b.min.y, b.min.z), new THREE.Vector3(b.max.x, b.max.y, b.max.z)), animate, 0.15),
      setTwoPoint: (on) => {
        if (twoPoint === on) return;
        twoPoint = on;
        if (on) level(); else clearTwoPoint(persp, controls.target);
        publish();
        invalidate.current();
      },
      setFov: (deg) => {
        const fov = Math.max(5, Math.min(120, Number.isFinite(deg) ? deg : 45));
        baseFov = fov;
        if (walk) return;
        if (Math.abs(persp.fov - fov) < 1e-9) return;
        const p = pose();
        persp.fov = fov;
        persp.updateProjectionMatrix();
        if (cam === orthoCam) orthoFrustum(p.distance);
        level();
        publish();
        invalidate.current();
      },
      setOrtho: (on) => {
        const p = pose();
        if (cam === orthoCam && !on) { p.distance /= orthoCam.zoom; orthoCam.zoom = 1; }
        cam = on ? orthoCam : persp;
        camRef.current = cam;
        controls.object = cam;
        applyPose(p);
        publish();
        invalidate.current();
      },
      screenOf: (p) => {
        cam.updateMatrixWorld();
        const v = new THREE.Vector3(p.x, p.y, p.z).project(cam);
        if (v.z > 1 || v.z < -1) return null;
        const r = renderer.domElement.getBoundingClientRect();
        return { x: r.left + ((v.x + 1) / 2) * r.width, y: r.top + ((1 - v.y) / 2) * r.height };
      },
      boxOf: (ids) => {
        const box = new THREE.Box3();
        for (const id of ids) { const o = live.get(id)?.object; if (o?.visible) box.expandByObject(o); }
        // A selected instance (a large model's, decision 2407) is drawn by the instance layer, not in `live`.
        layer.expandBy(box, ids, useLooks.getState().looks);
        return box.isEmpty() ? null : { min: { x: box.min.x, y: box.min.y, z: box.min.z }, max: { x: box.max.x, y: box.max.y, z: box.max.z } };
      },
      // The view drawn now, on its own canvas (a video's frames are copied from it right away).
      canvas: () => {
        const refPlanes = s.getObjectByName('ref-planes');
        const shown = refPlanes?.visible ?? false;
        if (refPlanes) refPlanes.visible = false;
        // A picture is always the full resolution, never a moving frame's (decision 1229).
        applyScale(1);
        try { drawScene(cam, controls.target.distanceTo(cam.position)); } finally { if (refPlanes) refPlanes.visible = shown; }
        return renderer.domElement;
      },
      // Drawn once more right before it is read: the drawing buffer is not kept between frames.
      snapshot: (maxWidth = 1280) => {
        try {
          // The reference planes are for the screen: a picture (a remark's viewpoint) goes without them.
          const refPlanes = s.getObjectByName('ref-planes');
          const shown = refPlanes?.visible ?? false;
          if (refPlanes) refPlanes.visible = false;
          applyScale(1);
          try { drawScene(cam, controls.target.distanceTo(cam.position)); } finally { if (refPlanes) refPlanes.visible = shown; }
          const src = renderer.domElement;
          const scale = Math.min(1, maxWidth / Math.max(src.width, 1));
          if (scale >= 1) return src.toDataURL('image/png');
          const c = document.createElement('canvas');
          c.width = Math.max(1, Math.round(src.width * scale));
          c.height = Math.max(1, Math.round(src.height * scale));
          c.getContext('2d')?.drawImage(src, 0, 0, c.width, c.height);
          return c.toDataURL('image/png');
        } catch { return null; }
      },
    };
    ownCamera.setState({ api });
    if (paneActiveRef.current) useCamera.setState({ api });
    // Back from another tab: the camera this 3D view had (forum topic 62); a camera moved is kept as it moves.
    const kept = recall3d(keyRef.current);
    if (kept?.pose) { api.setOrtho(Boolean(kept.ortho)); api.setTwoPoint?.(Boolean(kept.twoPoint)); api.orbitTo(kept.pose, false); }
    // A walk's eye is not the camera the tab keeps: when the walk ends the camera there was comes back (and is what a returning viewport recalls).
    const unkeep = ownCamera.subscribe((c) => { if (useWalk.getState().start) return; remember3d(keyRef.current, { pose: { azimuth: c.azimuth, pitch: c.pitch, distance: c.distance, target: c.target }, ortho: c.ortho, twoPoint: Boolean(c.twoPoint) }); });
    s.add(new THREE.HemisphereLight(0xffffff, 0xd6cebf, 2.2));
    const hemi = s.children[s.children.length - 1] as THREE.HemisphereLight;
    const sun = new THREE.DirectionalLight(0xffffff, 1.6);
    sun.position.set(20, -30, 40);
    s.add(sun);
    s.add(sun.target);
    // The sun's cascaded shadows (medium and realistic, sunCascades.ts): a second, shadow-casting sun drawn instead of
    // this one while they are on, taking its light, colour and direction as every drawing of the scene begins, so
    // whatever sets the sun (the day, a capture turning it off) sets them too. The light counts change only when the
    // cascades are turned on or off, so the shaders are made again then only.
    const cascSun = cascadedSun();
    const cascShadow = cascSun.shadow as NestedSunShadow;
    s.add(cascSun);
    let cascades: CascadeMode | null = null;
    s.onBeforeRender = () => {
      const on = cascades !== null && sun.castShadow;
      if (sun.visible === on) sun.visible = !on;
      if (cascSun.visible !== on) { cascSun.visible = on; cascSun.castShadow = on; }
      if (!on) return;
      cascSun.color.copy(sun.color);
      cascSun.intensity = sun.intensity;
      cascSun.position.copy(sun.position).sub(sun.target.position).normalize();
      // The scene's matrices were brought up to date before this: the light's own, again, for its direction now.
      cascSun.updateMatrixWorld();
    };
    // A module's sun (the sun study): aimed from its direction over the model, casting shadows; none: the fixed light back.
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = THREE.PCFShadowMap; // three folded PCFSoftShadowMap into it (0.182 already fell back to it with a warning)
    // The shadows are drawn again when what casts them may have changed, not on every frame (docs/plan-performance.md, S1.6): the
    // sun's are fitted to the model, not to the camera, so turning round the model drew the whole scene again from the sun for
    // nothing. Stale after any change but the camera's (invalidate), a level of detail swapped, the sun's frame fitted again, and
    // on every frame while the rooms' lamps cast shadows (their pooled lights follow the eye). See draw().
    renderer.shadowMap.autoUpdate = false;
    let shadowsStale = true;
    // The cascades not fitted again while the camera moves (orbiting, step 4: see fitShadow): the still frame fits them. A level
    // of detail changed since the shadows were drawn (an element's, the copies', the merged drawing's, the plants'), and the
    // shadows owed to the still frame for it (see draw()).
    let fitOwed = false;
    let levelShadows = false;
    let shadowsOwed = false;
    /** The view drawn, its shadows first drawn again when they are stale: every drawing of the scene goes through it. */
    const drawScene = (camera: THREE.PerspectiveCamera | THREE.OrthographicCamera, distance: number) => {
      if (shadowsStale) { renderer.shadowMap.needsUpdate = true; shadowsStale = false; }
      // One round of the merged drawing for every pass of the frame (MergedLayer.begin): its elements' states compared once,
      // before a pass hides anything of its own.
      const m = merged.current;
      m?.begin();
      try { realism.render(camera, distance); } finally { m?.end(); }
    };
    // The ground the shadows fall on where there is no terrain: invisible but for them. Blended, it is drawn first of the blended
    // things (render order -1, see placeGround) and writes no depth: sorted among the glass by its centre (the origin, 4 km
    // across), it came before some panes and after others, darkening glass in front of it or hiding panes drawn after it; and
    // it kept the glass from being merged in drawing order (a blended thing of the same render order, decision 1210).
    const shadowOnly = new THREE.ShadowMaterial({ opacity: 0.28, depthWrite: false });
    // The realistic view's ground where the model has no terrain: a dry meadow's colour, rough, taking the shadows.
    const meadow = new THREE.MeshStandardMaterial({ color: 0xa3ab86, roughness: 1, metalness: 0 });
    const shadowGround = new THREE.Mesh<THREE.PlaneGeometry, THREE.Material>(new THREE.PlaneGeometry(4000, 4000), shadowOnly);
    shadowGround.receiveShadow = true;
    shadowGround.visible = false;
    s.add(shadowGround);
    // The model's box the sun's shadows are fitted to, found again only when the elements change.
    let modelBox: THREE.Box3 | null = null;
    let terrain = false;
    boxDirty.current = () => { modelBox = null; };
    const boxOfModel = () => {
      if (modelBox) return modelBox;
      const box = new THREE.Box3();
      terrain = false;
      for (const { item, object } of items.current.values()) {
        if (object.visible) box.expandByObject(object);
        if (item.type === 'IfcGeographicElement') terrain = true;
      }
      instances.current?.expand(box, useLooks.getState().looks);
      if (box.isEmpty()) box.set(new THREE.Vector3(-10, -10, 0), new THREE.Vector3(10, 10, 10));
      return (modelBox = box);
    };
    // The shadows fitted to what the camera looks at (a site's buildings near, not all of it at once), no further than the model.
    let fitted = '';
    // The ground: the realistic view's meadow where there is no terrain (the grid put away), else only the sun's shadows.
    const placeGround = () => {
      const spec = realism.spec;
      boxOfModel();
      const dir = useSunlight.getState().dir;
      const meadowOn = spec.ground && !terrain;
      shadowGround.material = meadowOn ? meadow : shadowOnly;
      shadowGround.renderOrder = meadowOn ? 0 : -1;
      shadowGround.visible = meadowOn || (!!dir && dir[2] > 0.005);
      // The meadow 3 cm under the ground floor's slabs (2 mm z-fought with a floor's top seen from inside: it showed over the parquet).
      shadowGround.position.z = meadowOn ? -0.03 : elevationRef.current - 0.002;
      // Among the scene's own children, not the whole tree: this runs every frame (#202: 35,000 objects searched each time).
      const grid = s.children.find((c) => c.name === 'ground-grid');
      // View → Grid (F7) switches it off too (forum topic 466: this line used to put it back on every frame).
      if (grid) grid.visible = !spec.ground && useDisplay.getState().grid;
    };
    /**
     * `moving`: a frame of a move with the effects while moving on. The cascades follow the point looked at, which an orbit about
     * a point under the cursor, a pan or a zoom moves on every frame: each refit drew the sun's two maps again (about 330 draws a
     * frame close to the stress tower, half its GPU time: orbiting, step 4). While moving the maps are kept where they were
     * drawn (the coarse one still reaches eight times as far), and fitted again on the still frame (`fitOwed`).
     */
    const fitShadow = (moving = false) => {
      placeGround();
      fitOwed = false;
      if (!sun.castShadow) return;
      const dir = useSunlight.getState().dir;
      if (!dir) return;
      const box = boxOfModel();
      if (cascades) {
        const fit = sunCascadeFit(box, controls.target, controls.target.distanceTo(cam.position), cascades.reach);
        const key = fitKey(cascades.mapSize, fit, dir);
        if (key === fitted) return;
        // Only the camera moved the fit (the map's size and the sun the same): kept until the camera stops.
        if (moving && cameraOnlyRefit(fitted, cascades.mapSize, dir)) { fitOwed = true; return; }
        fitted = key;
        shadowsStale = true;
        cascShadow.cascades = fit;
        // The view's sun aimed as ever (the cascades' sun takes its direction from it as each drawing begins, and the
        // path tracer reads it), over the sharp cascade; the cascades' sun given the day's direction now, before the drawing.
        const [c0] = fit;
        sun.target.position.copy(c0.centre);
        sun.position.set(c0.centre.x + dir[0] * c0.radius * 2, c0.centre.y + dir[1] * c0.radius * 2, c0.centre.z + dir[2] * c0.radius * 2);
        cascSun.position.set(dir[0], dir[1], dir[2]);
        cascSun.updateMatrixWorld();
        return;
      }
      const whole = box.getBoundingSphere(new THREE.Sphere());
      const near = Math.max(30, controls.target.distanceTo(cam.position) * 1.6);
      const centre = whole.radius <= near ? whole.center.clone() : box.clampPoint(controls.target, new THREE.Vector3());
      const radius = Math.max(Math.min(whole.radius, near), 5);
      const key = `${centre.x.toFixed(1)},${centre.y.toFixed(1)},${centre.z.toFixed(1)},${radius.toFixed(1)},${dir.join(',')}`;
      if (key === fitted) return;
      fitted = key;
      shadowsStale = true;
      sun.target.position.copy(centre);
      sun.position.set(centre.x + dir[0] * radius * 2, centre.y + dir[1] * radius * 2, centre.z + dir[2] * radius * 2);
      const c = sun.shadow.camera;
      c.left = -radius; c.right = radius; c.top = radius; c.bottom = -radius; c.near = 0.1; c.far = radius * 4;
      c.updateProjectionMatrix();
    };
    // Hidden line (View → Display → Hidden line): no sun, no shadows, one even light on white faces, so only the black edges draw the model.
    const flat = () => useUi.getState().visualStyle === 'hidden';
    const flatLight = () => { sun.intensity = 0; sun.castShadow = false; hemi.color.setHex(0xffffff); hemi.groundColor.setHex(0xffffff); hemi.intensity = HIDDEN_LINE_LIGHT; };
    const aimSun = () => {
      const { dir } = useSunlight.getState();
      const spec = realism.spec;
      // After sunset (medium and realistic): the exposure opens, the sky's light fades, the lamps light the rooms (render3d.ts, nightOf).
      const night = dir ? nightOf((Math.asin(Math.max(-1, Math.min(1, dir[2]))) * 180) / Math.PI) : 0;
      const nightBefore = realism.night;
      realism.setNight(night);
      realism.setSun(dir);
      probes.stale();
      // Day to night or back: the bounced light from nothing (kept, its second pass carried the day's light into the night).
      if (nightJump(nightBefore, realism.night)) roomLight.restart(); else roomLight.stale();
      // The soft room metals, glass and glossy faces reflect fades with the night, as the sky's light does (one uniform: no
      // material changes).
      setRoomShare(skyLightShare(realism.night, realism.gain));
      placeGround();
      fitted = '';
      // The diagram's light is neutral and even: a white fill from every side (a face turned from the sun is about three quarters as bright as a lit one), the sun a lesser share.
      hemi.color.setHex(0xffffff); hemi.groundColor.setHex(spec.diagram ? 0xffffff : 0xd6cebf);
      if (!dir) {
        sun.castShadow = false; sun.intensity = spec.diagram ? 0.9 : 1.6; hemi.intensity = spec.diagram ? 2.6 : spec.skyLight ? 1.2 : 2.2;
        sun.color.set(0xffffff);
        sun.position.set(20, -30, 40); sun.target.position.set(0, 0, 0);
        if (flat()) flatLight();
        invalidate.current();
        return;
      }
      const up = dir[2] > 0.005;
      const altitude = (Math.asin(Math.max(-1, Math.min(1, dir[2]))) * 180) / Math.PI;
      // The drawing keeps its even light under the sun; the others take most of theirs from the sky (render3d.ts).
      // Under clouds (the realistic view's, skyLayers.ts) less of the sun comes through: weaker shadows, an overcast day nearly none.
      sun.intensity = up ? (spec.diagram ? 0.9 : spec.skyLight ? 3.2 * realism.layers.sunFactor : 2.6) : 0;
      hemi.intensity = spec.diagram ? 2.6 : spec.skyLight ? (up ? 0.25 : 0.4) : up ? 1.1 : 0.6;
      // The night's sky light: what is left of it under the opened exposure, a faint glow (the drawing keeps its even light).
      if (realism.night > 0) hemi.intensity *= (1 - realism.night) + (realism.night * 0.04) / realism.gain;
      // The diagram's sun is white: a card model under a daylight lamp, not a sunset.
      if (spec.diagram) sun.color.set(0xffffff); else sunColour(altitude, sun.color);
      sun.castShadow = up;
      if (sun.shadow.mapSize.x !== spec.shadowMap) {
        sun.shadow.mapSize.set(spec.shadowMap, spec.shadowMap);
        sun.shadow.map?.dispose();
        sun.shadow.map = null;
      }
      sun.shadow.bias = -0.0005;
      sun.shadow.normalBias = 0.02;
      // Cascades or the single map, by the viewer's choice, the display and the graphics chip (sunCascades.ts).
      cascades = cascadeMode(useLiveLight.getState().shadows, useRenderProfile.getState().profile, weak);
      if (cascades && cascShadow.mapSize.x !== cascades.mapSize) {
        cascShadow.mapSize.set(cascades.mapSize, cascades.mapSize);
        cascShadow.map?.dispose();
        cascShadow.map = null;
      }
      cascShadow.bias = -0.0005;
      cascShadow.normalBias = 0.02;
      fitShadow();
      if (flat()) flatLight();
      traceDirty.current();
      invalidate.current();
    };
    // A profile chosen: its passes, glass letting light through or not, the sun's light and shadows again.
    const applyProfile = () => {
      // Hidden line is drawn as the Drawing display (no shade in corners, no sky): the profile chosen is kept for when it ends.
      const hidden = flat();
      const profile = hidden ? 'drawing' : useRenderProfile.getState().profile;
      realism.setProfile(profile);
      probes.configure(probeBudget(profile, weak));
      roomLight.configure(giBudget(profile, weak), useLiveLight.getState().bounce);
      placeProbesSoon();
      glassThrough(s, realism.spec.glass);
      // The roughness and occlusion maps in the medium and realistic views; the drawing keeps its flat look (docs/plan-render.md, S1).
      surfaceMaps(s, profile === 'medium' || profile === 'realistic');
      flatTextures(s, profile === 'diagram' || hidden);
      // The diagram's light background and light edges (viewport/diagram.ts); the other displays keep the theme's.
      rendererRef.current?.setClearColor(hidden ? HIDDEN_LINE_BACKGROUND : profile === 'diagram' ? DIAGRAM_BACKGROUND : CLEAR[currentViewTheme()]);
      EDGES.color.setHex(hidden ? HIDDEN_LINE_EDGES : profile === 'diagram' ? DIAGRAM_EDGES : EDGES_COLOUR);
      setSilhouetteColour(hidden ? HIDDEN_LINE_EDGES : profile === 'diagram' ? DIAGRAM_EDGES : EDGES_COLOUR);
      invalidate.current();
      aimSun();
      fetchLights();
      traceDirty.current();
    };
    const unprofile = useRenderProfile.subscribe(applyProfile);
    let styleSeen = useUi.getState().visualStyle === 'hidden';
    const unhidden = useUi.subscribe((st) => { if ((st.visualStyle === 'hidden') !== styleSeen) { styleSeen = st.visualStyle === 'hidden'; applyProfile(); } });
    const unlook = useCameraLook.subscribe(() => { realism.applyLook(); repaintTrace.current(); invalidate.current(); });
    let liveShadows = useLiveLight.getState().shadows;
    const unlive = useLiveLight.subscribe(() => { if (useLiveLight.getState().shadows !== liveShadows) { liveShadows = useLiveLight.getState().shadows; aimSun(); } realism.applyGlow(); roomLight.configure(giBudget(useRenderProfile.getState().profile, weak), useLiveLight.getState().bounce); invalidate.current(); });
    const unsunlight = useSunlight.subscribe(aimSun);
    // The project's clouds and landscape (View → Sun and shadows; skyScene.ts): laid on the sky, the sun's light and the probes again.
    let skyKey = '';
    const imageUrl = (id: string) => {
      const n = useSession.getState().nodes.get(id);
      return n && typeof n.props.data === 'string' && typeof n.props.mime === 'string' ? `data:${n.props.mime};base64,${n.props.data}` : null;
    };
    const applySkyScene = () => {
      const nodes = useSession.getState().nodes;
      const st = skySettingsOf(nodes);
      const key = JSON.stringify(st) + [st.skyImage, st.landscapeImage].map((id) => (id ? String((nodes.get(id)?.props.data as string | undefined)?.length ?? 0) : '')).join();
      if (key === skyKey) return;
      skyKey = key;
      realism.setSkyScene(st, imageUrl);
      aimSun();
    };
    realism.layers.onLoad = () => aimSun();
    const unskyscene = useSession.subscribe((st, before) => { if (st.nodes !== before.nodes) applySkyScene(); });
    applySkyScene();
    applyProfile();
    s.add(groundGrid(currentViewTheme(), elevationRef.current));
    const layer = new InstanceLayer(EDGES);
    s.add(layer.group);
    instances.current = layer;
    const jointLayer = new JointLayer(EDGES);
    s.add(jointLayer.lines);
    joints.current = jointLayer;
    // The elements drawn merged (forum topic 391, decision 1206): a tower's tens of thousands of draws become a few hundred.
    // Merged on the page by default: measured on the tower, the merge's arithmetic is a tenth of its cost (the rest, gathering the
    // elements' state and making the batches, stays on the page), and sending the parts to a worker costs more than it saves.
    // localStorage lapin.merge3dWorker = '1' merges in a worker (decision 1207, docs/plan-instancing.md).
    const mergedLayer = new MergedLayer(() => invalidate.current(), undefined, () => {
      try { if (localStorage.getItem('lapin.merge3dWorker') !== '1') return null; } catch { return null; }
      return typeof Worker === 'undefined' ? null : new Worker(new URL('./merged3d.worker.ts', import.meta.url), { type: 'module' });
    });
    mergedLayer.attach(s);
    mergedLayer.captureSkip = (id) => PROBE_SKIP.has(items.current.get(id)?.item.type ?? '');
    s.userData.merged = mergedLayer;
    // The measuring scripts read the scene in development (scripts/perf-3d-view.mjs).
    if (import.meta.env.DEV) {
      (window as unknown as { __lapinScene?: THREE.Scene }).__lapinScene = s;
      // The render guard (scripts/render-guard.mjs) draws the view again after switching the merge or the levels.
      (window as unknown as { __lapinRedraw?: () => void }).__lapinRedraw = () => invalidate.current();
      // The renderer, for the probes that count a frame's draws by object (perf-3d-view.mjs PERF_PROBE).
      (window as unknown as { __lapinRenderer?: THREE.WebGLRenderer }).__lapinRenderer = renderer;
      // The rooms' reflection probes and bounced light, for the checks that read their pictures and uniforms.
      (window as unknown as { __lapinProbes?: ReflectionProbes }).__lapinProbes = probes;
      (window as unknown as { __lapinRoomLight?: RoomLight }).__lapinRoomLight = roomLight;
    }
    merged.current = mergedLayer;
    // Help → About and the reports: what the view merges, what it draws alone and why, a frame's time (decision 2344).
    let frameAvg = 0;
    setViewport3dStats(() => { const ms = mergedLayer.stats; return { merged: ms.merged, alone: ms.alone, why: { ...ms.why }, batches: ms.batches, instanced: ms.instanced, instBatches: ms.instBatches, copies: ms.copies, copiesFew: ms.copiesFew, frameMs: frameAvg }; });
    // The performance status (perfStats.ts): a ring of the last frames and, where offered, a GPU timer, made only while it is on.
    let perf: FrameSampler | null = null;
    let perfGpu: GpuTimer | null = null;
    let perfLast = 0;
    let perfOrtho = false;
    const wantPerf = () => {
      const on = usePerfStatus.getState().on;
      if (on && !perf) {
        const sm = new FrameSampler();
        perf = sm;
        perfGpu = GpuTimer.of(renderer.getContext());
        perfLast = 0;
        renderer.info.autoReset = false;
        const model = () => { const ms = mergedLayer.stats; return { elements: items.current.size, merged: ms.merged, instanced: ms.instanced }; };
        setPerfSource({
          sampler: sm,
          snapshot: () => snapshotOf(sm, model(), perfGpu !== null),
          context: () => {
            const ms = mergedLayer.stats;
            return {
              canvas: `${renderer.domElement.width}x${renderer.domElement.height}`, pixelRatio: renderer.getPixelRatio(), displayQuality: qualityRef.current,
              renderProfile: useRenderProfile.getState().profile, camera: perfOrtho ? 'orthographic' : 'perspective', shadows: Boolean(useLiveLight.getState().shadows),
              movingResolution: useDynRes.getState().mode, movingEffects: useMovingFx.getState().mode, gpuTimer: perfGpu !== null,
              model: { elements: items.current.size, merged: ms.merged, alone: ms.alone, batches: ms.batches, instanced: ms.instanced },
            };
          },
        });
        invalidate.current();
      } else if (!on && perf) {
        setPerfSource(null);
        perfGpu?.dispose();
        perfGpu = null;
        perf = null;
        renderer.info.autoReset = true;
      }
    };
    const unPerf = usePerfStatus.subscribe(wantPerf);
    wantPerf();
    const veg = new VegetationLayer();
    veg.group.visible = false;
    s.add(veg.group);
    vegetation.current = veg;
    // A plant provider's prototype swapped in, or a provider gone (plantProviders.ts): drawn again where the camera is.
    veg.onChange = () => { if (veg.group.visible) invalidate.current(); };
    // Its pictures uploaded by this renderer (their copies in memory let go of): another one asks for them again.
    attachPlantRenderer(renderer);
    // The layer for the measuring scripts (a synthetic site of plants, the perf guard); never in a build.
    if (import.meta.env.DEV) (window as unknown as { __lapinVegetation?: VegetationLayer }).__lapinVegetation = veg;
    // A development-only provider to see the swap (localStorage lapin.dev.plantProvider = 1); never in a build.
    if (import.meta.env.DEV) void import('./plantProviderDemo').then((m) => m.installDemoPlantProvider()).catch(() => undefined);
    // The point clouds linked (docs/point-clouds.md): their tiles streamed by the camera every frame.
    const clouds = new PointCloudLayer({
      status: (id) => query('pointcloud.status', { id }),
      hierarchy: (id) => query<Hierarchy>('pointcloud.hierarchy', { id }),
      tiles: (id, nodes) => engine.call<Tile[]>('pointcloud.tiles', { id, nodes }, { timeoutMs: 60_000 }),
    }, () => invalidate.current());
    clouds.onStatus = (id, st) => setCloudStatus(id, st);
    s.add(clouds.group);
    // The snaps in 3D find the clouds' points through the scene (scene3d.ts, cloudPointsNear).
    s.userData.pointClouds = clouds;
    cloudLayer.current = clouds;
    clouds.sync(JSON.parse(cloudKeyRef.current));
    const linked = new LinkedModelsLayer((id) => query<LinkMeshes>('link.meshes', { id }), () => invalidate.current());
    s.add(linked.group);
    linkedLayer.current = linked;
    void linked.sync(separateLinks(useSession.getState().nodes));
    // Gaussian splats (docs/plan-gaussian-splats.md): the splat links drawn as splats, their Gaussians asked for page by page.
    const splats = new SplatLayer({
      status: (id) => query('pointcloud.status', { id }),
      page: (id, start, budget, sh, shBytes) => engine.call<SplatPage>('pointcloud.splats', { id, start, budget, sh, shBytes }, { timeoutMs: 120_000 }),
    }, () => invalidate.current(), renderer.capabilities.maxTextureSize);
    splats.onDrawn = (id, n) => setSplatsDrawn(id, n);
    s.add(splats.group);
    splatLayer.current = splats;
    splats.sync(JSON.parse(cloudKeyRef.current));

    // Each frame draws every heavy part's copy its distance chooses (lod.ts); the instances' choice, at most every
    // LOD_EVERY ms while the camera moves (a pass goes through every instance), and once more when it stops.
    const lodCamera = (): LodCamera => cam === orthoCam
      ? { kind: 'ortho', metresHigh: (orthoCam.top - orthoCam.bottom) / orthoCam.zoom, heightPx: renderer.domElement.clientHeight }
      : { kind: 'perspective', eye: [persp.position.x, persp.position.y, persp.position.z], fovDeg: persp.fov, heightPx: renderer.domElement.clientHeight };
    let lastInstanceLod = 0;
    let trailing = 0;
    const relevel = () => {
      const c = lodCamera();
      const q = qualityRef.current;
      for (const { object } of items.current.values()) {
        const sets = object.userData.lods as LodSet[] | undefined;
        if (!sets) continue;
        for (const set of sets) {
          const k = levelFor(set.errors, pixelsPerMetre(c, set.centre, set.radius), q);
          set.levels.forEach((g, i) => { if (g.visible !== (i === k)) { g.visible = i === k; levelShadows = true; } });
        }
      }
      if (!layer.hasCopies()) return;
      const now = performance.now();
      if (now - lastInstanceLod >= LOD_EVERY) { lastInstanceLod = now; if (layer.relevel(c, q)) levelShadows = true; }
      else if (!trailing) trailing = window.setTimeout(() => { trailing = 0; invalidate.current(); }, LOD_EVERY);
    };
    let frame = 0;
    // The lights drawn this frame (the budget, from the eye), their fixtures' own bodies casting no shadow over them.
    /**
     * A light fixture's body glows with its lamp in the medium and realistic views (its lumens out of its biggest face:
     * lights3d.ts fixtureGlow), so it shines at night and blooms (glow.ts); kept apart from a material's own glow
     * (userData.lampGlow, not emissive): the path tracer takes the lamp's light, not the body's, and a bake leaves both out.
     */
    // A function declaration, hoisted: the light timer (fetchLights, set up far above) calls it, and a setup that threw before this line
    // must not leave that timer hitting an uninitialised binding ("Cannot access 'glowFixtures' before initialization", decision 5393).
    function glowFixtures(on: boolean) {
      for (const x of lightSources) {
        const object = items.current.get(x.id)?.object;
        if (!object || x.material) continue;
        const lit = on && x.on && x.lumens > 0;
        const key = lit ? `${x.lumens}:${x.kelvin}` : '';
        if (object.userData.lampGlowKey === key) continue;
        object.userData.lampGlowKey = key;
        const size = new THREE.Box3().setFromObject(object).getSize(new THREE.Vector3());
        const [r, g, b] = kelvinRgb(x.kelvin);
        const colour = new THREE.Color().setRGB(r, g, b, THREE.LinearSRGBColorSpace);
        const intensity = fixtureGlow(x.lumens, [size.x, size.y, size.z]);
        object.traverse((o) => {
          const m = (o as THREE.Mesh).material as THREE.MeshStandardMaterial | THREE.MeshStandardMaterial[] | undefined;
          for (const mm of Array.isArray(m) ? m : m ? [m] : []) {
            if (!('emissive' in mm) || mm.userData.emissive) continue;
            if (lit) { mm.userData.lampGlow = { hex: colour.getHex(), intensity }; mm.emissive.copy(colour); mm.emissiveIntensity = intensity; }
            else if (mm.userData.lampGlow) { delete mm.userData.lampGlow; mm.emissive.setHex(0); mm.emissiveIntensity = 0; }
          }
        });
      }
    }
    const placeLights = () => {
      glowFixtures(rig.active);
      if (!rig.active) return;
      const shown = lightSources.filter((x) => items.current.get(x.id)?.object.visible !== false);
      for (const x of shown) items.current.get(x.id)?.object.traverse((o) => { if (o.castShadow) o.castShadow = false; });
      const c = rig.update(liveSources(shown), lightProfiles, [cam.position.x, cam.position.y, cam.position.z], [controls.target.x, controls.target.y, controls.target.z]);
      if (c.shadowed > 0) shadowsStale = true;
      roomLight.boxes(rig.pooled());
      const b = useLightBudget.getState();
      if (b.total !== c.total || b.drawn !== c.drawn || b.shadowed !== c.shadowed) useLightBudget.setState({ total: c.total, drawn: c.drawn, shadowed: c.shadowed });
    };
    // ─── Rendering: the path tracer (docs/plan-render.md, S4; pathTrace.ts, pathTraceView.ts, renderMode.ts) ───
    // Built from what this view draws now; refines while the camera rests, starts over when it moves, the live view
    // shown until its first sample. Loaded the first time Render is pressed.
    let tracer: PathTraceView | null = null;
    let tracerLoad: Promise<void> | null = null;
    let tracerScene: THREE.Scene | null = null;
    const traceMaterials = new TraceMaterials();
    let traceDirtyAt = 0;
    let traceKey = '';
    let traceT0 = performance.now();
    let traceShownAt = 0;
    let presented = -1;
    let stillBusy = false;
    let stillCancel = false;
    // Room volumes, openings, drafted shapes and grids are the screen's aids, not what a photograph shows.
    const UNTRACED = new Set(['IfcSpace', 'IfcOpeningElement', 'IfcAnnotation', 'IfcGrid', 'IfcEarthworksCut']);
    const plainGround = new THREE.MeshStandardMaterial({ color: CLEAR[currentViewTheme()], roughness: 1, metalness: 0 });
    const traceInput = (): TraceInput => {
      const roots: THREE.Object3D[] = [];
      for (const { item, object } of items.current.values()) if (object.visible && !UNTRACED.has(item.type)) roots.push(object);
      for (const g of caps.current.values()) if (g.visible) roots.push(g);
      const bars = s.getObjectByName(REBAR_GROUP);
      if (bars?.visible) roots.push(bars);
      boxOfModel();
      const spec = realism.spec;
      return {
        roots,
        instances: [...layer.traceInstances(useLooks.getState().looks), ...veg.traceInstances()],
        planes: renderer.clippingPlanes,
        lights: lightSources.filter((x) => items.current.get(x.id)?.object.visible !== false),
        // The materials shining from their whole surface (forum topic 660): their faces emit.
        glow: surfaceGlow(lightSources.filter((x) => items.current.get(x.id)?.object.visible !== false)),
        profiles: lightProfiles,
        ground: terrain ? null : spec.ground ? { z: 0, material: meadow } : { z: elevationRef.current, material: plainGround },
      };
    };
    const traceSky = (): TraceSky => {
      const t = realism.traceSky();
      const towards = sun.position.clone().sub(sun.target.position).normalize();
      const up = sun.intensity > 0 && towards.z > 0.005;
      return { ...t, backdropColour: new THREE.Color(CLEAR[currentViewTheme()]), sun: up ? { dir: towards, light: sun.color.clone().multiplyScalar(sun.intensity) } : null };
    };
    const traceLook = (): TraceLook => {
      const st = useRenderSettings.getState(), look = useCameraLook.getState();
      const wb = st.wb === 'view' ? look.wb : st.wb;
      const spec = realism.spec;
      return { exposure: exposureFactor(spec.exposure, realism.gain, (st.ev ?? look.ev) + realism.layers.exposureEv), gains: whiteBalanceGains(whiteBalanceKelvin(wb, realism.night)), toneMapping: spec.toneMapping };
    };
    const dofOf = () => { const st = useRenderSettings.getState(); return st.dof ? { fStop: st.fStop, focus: st.focus } : null; };
    const disposeOwned = (sc: THREE.Scene | null) => sc?.traverse((o) => { const g = (o as THREE.Mesh).geometry; if (g?.userData.traceOwned) g.dispose(); });
    /** A short key of what a built scene holds, so a change that leaves it the same (a selection) does not start the picture over. */
    const keyOf = (sc: THREE.Scene) => {
      let h = 0;
      const add = (t: string) => { for (let i = 0; i < t.length; i++) h = (Math.imul(h, 31) + t.charCodeAt(i)) | 0; };
      for (const o of sc.children) {
        const m = o as THREE.Mesh;
        if (m.isMesh) add(`${m.geometry.uuid}${Array.isArray(m.material) ? m.material.map((x) => x.uuid).join() : m.material.uuid}${m.matrix.elements.join()}`);
        else if ((o as THREE.Light).isLight) add(`${o.userData.source}${(o as THREE.Light).intensity}${o.position.toArray().join()}${(o as THREE.Light).color.getHex()}`);
      }
      return `${sc.children.length}:${h}`;
    };
    const rebuildTrace = () => {
      if (!tracer) return;
      const t0 = performance.now();
      const { scene: next, stats } = buildTraceScene(traceInput(), traceMaterials);
      const key = keyOf(next);
      tracer.setSky(traceSky());
      if (tracerScene && key === traceKey) { disposeOwned(next); return; }
      const bvh = tracer.setScene(next, cam);
      disposeOwned(tracerScene);
      tracerScene = next;
      traceKey = key;
      traceT0 = performance.now();
      presented = -1;
      useRenderMode.setState({ stats, buildMs: Math.round(performance.now() - t0), phase: 'tracing' });
      if (host.current) { host.current.dataset.traceTriangles = String(stats.triangles); host.current.dataset.traceBvhMs = String(Math.round(bvh)); }
    };
    traceDirty.current = () => { if (useRenderMode.getState().on) { traceDirtyAt = performance.now(); invalidate.current(); } };
    // The texture library's higher resolution while the render is on (forum topic 660, decision 5084): fetched or taken from the
    // cache and swapped into the shown textures, the picture made again once they are in; the shipped ones back when it stops.
    let hdOn = false;
    let hdPending: Promise<number> | null = null;
    const unhd = useRenderMode.subscribe((m) => {
      if (m.on === hdOn) return;
      hdOn = m.on;
      if (m.on) hdPending = enableHd(imageTextures(), useSession.getState().nodes).then((n) => { if (n && hdOn) { traceKey = ''; traceDirtyAt = performance.now(); invalidate.current(); } return n; });
      else { hdPending = null; if (disableHd()) invalidate.current(); }
    });
    /** One frame of the render mode; false when the live view is to be drawn instead (moving, building, before the first sample). */
    const traceFrame = (): boolean => {
      const mode = useRenderMode.getState();
      if (!mode.on) return false;
      if (stillBusy) return true;
      if (realism.profile === 'drawing' || realism.profile === 'diagram') { setRendering(false); return false; }
      if (!tracer) {
        tracerLoad ??= import('./pathTraceView').then(({ PathTraceView }) => {
          tracer = new PathTraceView(renderer);
          traceDirtyAt = 1;
          void import('./oidn').then((m) => m.oidnAvailable()).then((ok) => useRenderApi.setState({ denoiser: ok ? 'oidn' : 'shader' }));
          useRenderApi.setState({ api: renderApi });
          invalidate.current();
        }).catch((e: unknown) => { useRenderMode.setState({ on: false, phase: 'off', error: e instanceof Error ? e.message : String(e) }); });
        return false;
      }
      const now = performance.now();
      if (traceDirtyAt) {
        // A moment after the last change (an edit dragged changes the model every frame).
        if (tracerScene && now - traceDirtyAt < 250) { window.setTimeout(() => invalidate.current(), 260); return false; }
        traceDirtyAt = 0;
        useRenderMode.setState({ phase: 'building' });
        rebuildTrace();
      }
      if (!tracerScene) return false;
      const moved = tracer.syncCamera(cam, dofOf());
      if (moved) { tracer.reset(); traceT0 = now; presented = -1; }
      const st = useRenderSettings.getState();
      const seconds = (now - traceT0) / 1000;
      const samples = tracer.samples;
      const done = finished(st, samples, seconds);
      if (!moved && !done) tracer.step();
      const publish = (force = false) => {
        if (!force && now - traceShownAt < 250) return;
        traceShownAt = now;
        useRenderMode.setState({ phase: tracer!.compiling ? 'loading' : done ? 'done' : 'tracing', samples: Math.floor(tracer!.samples), seconds: done ? useRenderMode.getState().seconds : seconds });
        if (host.current) host.current.dataset.traceSamples = String(Math.floor(tracer!.samples));
      };
      if (!done) invalidate.current();
      if (tracer.samples < 1) { publish(); return false; }
      const whole = Math.floor(tracer.samples);
      if (whole !== presented || done) {
        if (whole !== presented) tracer.present(traceLook(), st.denoise);
        presented = whole;
      }
      publish(done);
      return true;
    };
    const repaint = () => { presented = -1; invalidate.current(); };
    repaintTrace.current = repaint;
    /**
     * A still image (the dialog's Save image, the queue): rendered at its size, in pieces when it is larger than the GPU's
     * textures (stillTiles.ts: each piece the camera seen through setViewOffset, with its own samples and its own denoise, a
     * margin around it so no edge shows), written as a PNG (8 or 16 bit) or a JPEG with what the picture is in it.
     */
    const renderStill = async (job: StillJob): Promise<StillResult | null> => {
      if (!useRenderMode.getState().on) setRendering(true);
      // A camera of its own (a panorama's face, a frame of a video) and its own sun.
      const shotCam = job.shot ? cameraOf(job.shot, job.width / job.height) : null;
      if (job.sun !== undefined) setSunlight({ dir: job.sun });
      // The texture library's higher resolution in before the picture (decision 5084): waited for once, a while at most, then the
      // shipped maps; the scene is built again with them.
      if (hdPending) { const n = await hdPending; hdPending = null; if (n) job = { ...job, same: false }; }
      if (job.same && tracer && tracerScene && !tracer.compiling) {
        // Only the camera and the sun changed since the last picture: the model is not built again, the sky is laid out anew.
        traceDirtyAt = 0;
        tracer.setSky(traceSky());
      } else {
        // Built again from what this view draws now (a queue has just changed the view).
        traceDirtyAt = 1;
        invalidate.current();
        // The tracer loaded and its scene built (the first time Render is pressed it compiles its shaders).
        for (let i = 0; i < 600 && (!tracer || !tracerScene || traceDirtyAt || tracer.compiling); i++) await new Promise((r) => setTimeout(r, 100));
      }
      const t = tracer;
      if (!t || !tracerScene) return null;
      const size = fitSize(job.width, job.height);
      const st = { ...useRenderSettings.getState(), limit: job.limit, samples: job.samples, seconds: job.seconds };
      const side = Math.min(job.tileSide ?? TILE_SIDE, renderer.capabilities.maxTextureSize);
      const pieces = planTiles(size.width, size.height, side, job.tileSide ? Math.round(job.tileSide / 8) : TILE_MARGIN);
      const tiled = pieces.length > 1;
      const target = t.pt.target as THREE.WebGLRenderTarget;
      const reuse = !job.fresh && !tiled && target.width === size.width && target.height === size.height && finished(st, t.samples, (performance.now() - traceT0) / 1000);
      stillBusy = true;
      stillCancel = false;
      controls.enabled = false;
      useRenderMode.setState({ phase: 'still', still: { ...size, progress: 0 } });
      const t0 = performance.now();
      const bits16 = job.format === 'png16';
      try {
        const picture = job.format === 'jpeg' ? null : bits16 ? new Uint16Array(size.width * size.height * 3) : new Uint8Array(size.width * size.height * 3);
        const canvas = job.format === 'jpeg' ? document.createElement('canvas') : null;
        if (canvas) { canvas.width = size.width; canvas.height = size.height; }
        const ctx = canvas?.getContext('2d') ?? null;
        if (canvas && !ctx) throw new Error('This image is too large for a JPEG here: save it as a PNG.');
        let samples = 0;
        for (let index = 0; index < pieces.length; index++) {
          const piece = pieces[index];
          const here = (f: number) => (index + f) / pieces.length;
          if (!reuse) {
            t.setSize({ width: piece.rw, height: piece.rh });
            t.setTiles(Math.max(2, Math.ceil(Math.sqrt((piece.rw * piece.rh) / 500_000))));
            t.syncCamera(shotCam ?? cam, dofOf(), size.width / size.height, tiled ? viewOffsetOf(piece, size.width, size.height) : null);
            t.reset();
            const p0 = performance.now();
            // A time limit is shared by the pieces.
            const own = { ...st, seconds: st.seconds / pieces.length };
            await new Promise<void>((resolve, reject) => {
              const tick = () => {
                if (stillCancel) { reject(new Error('cancelled')); return; }
                // One tile a frame: the GPU's work is not the script's time, and piling tiles into one frame can outlast the
                // operating system's patience with the GPU (the context is lost).
                t.step();
                const secs = (performance.now() - p0) / 1000;
                useRenderMode.setState({ still: { ...size, progress: here(progressOf(own, t.samples, secs)) }, samples: Math.floor(t.samples), seconds: (performance.now() - t0) / 1000 });
                if (!tiled && t.samples >= 1) t.present(traceLook(), false);
                if (finished(own, t.samples, secs)) resolve(); else requestAnimationFrame(tick);
              };
              requestAnimationFrame(tick);
            });
          }
          samples = Math.floor(t.samples);
          useRenderMode.setState({ phase: 'denoising' });
          await new Promise((r) => requestAnimationFrame(r));
          const color = st.denoise ? await denoiseElsewhere(t) : undefined;
          const rt = new THREE.WebGLRenderTarget(piece.rw, piece.rh, { type: bits16 ? THREE.FloatType : THREE.UnsignedByteType });
          t.present(traceLook(), st.denoise && !color, rt, color);
          if (bits16) {
            const px = new Float32Array(piece.rw * piece.rh * 4);
            renderer.readRenderTargetPixels(rt, 0, 0, piece.rw, piece.rh, px);
            stitch(picture as Uint16Array, size.width, piece, px, 3, to16, 4);
          } else {
            const px = new Uint8Array(piece.rw * piece.rh * 4);
            renderer.readRenderTargetPixels(rt, 0, 0, piece.rw, piece.rh, px);
            if (picture) stitch(picture, size.width, piece, px, 3, undefined, 4);
            else if (ctx) {
              // Straight onto the canvas: its core, the right way up.
              const img = ctx.createImageData(piece.w, piece.h);
              const dx = piece.x - piece.rx, dy = piece.y - piece.ry;
              for (let y = 0; y < piece.h; y++) {
                const from = ((piece.rh - 1 - (dy + y)) * piece.rw + dx) * 4;
                img.data.set(px.subarray(from, from + piece.w * 4), y * piece.w * 4);
              }
              ctx.putImageData(img, piece.x, piece.y);
            }
          }
          rt.dispose();
          color?.dispose();
          useRenderMode.setState({ phase: 'still', still: { ...size, progress: here(1) } });
        }
        useRenderMode.setState({ phase: 'denoising' });
        if (job.raw) return { bytes: new Uint8Array(0), raw: picture as Uint8Array, width: size.width, height: size.height, format: job.format, meta: { project: projectTitle(useSession.getState().doc?.path), view: job.view, date: new Date().toISOString(), sun: sunText(), width: size.width, height: size.height, samples } };
        const meta: StillMeta = { project: projectTitle(useSession.getState().doc?.path), view: job.view, date: new Date().toISOString(), sun: sunText(), width: size.width, height: size.height, samples };
        let bytes: Uint8Array;
        if (canvas) {
          const blob = await new Promise<Blob | null>((r) => canvas.toBlob(r, 'image/jpeg', 0.95));
          if (!blob) throw new Error('This image is too large for a JPEG here: save it as a PNG.');
          bytes = withJpegComment(new Uint8Array(await blob.arrayBuffer()), jpegComment(meta));
        } else bytes = await encodePng({ width: size.width, height: size.height, data: picture!, bits: bits16 ? 16 : 8 }, meta);
        if (host.current) { host.current.dataset.stillBytes = String(bytes.length); host.current.dataset.stillPieces = String(pieces.length); }
        return { bytes, width: size.width, height: size.height, format: job.format, meta };
      } catch (e) {
        if (e instanceof Error && e.message === 'cancelled') return null;
        throw e;
      } finally {
        if (!reuse) { t.setSize(null); t.setTiles(2); t.syncCamera(cam, dofOf(), undefined, null); t.reset(); traceT0 = performance.now(); }
        stillBusy = false;
        controls.enabled = true;
        presented = -1;
        useRenderMode.setState({ phase: 'tracing', still: null });
        invalidate.current();
      }
    };
    /** A perspective camera for a shot (Z up), the width over its height given. */
    const cameraOf = (shot: Shot, aspect: number): THREE.PerspectiveCamera => {
      const c = new THREE.PerspectiveCamera(shot.fov, aspect, persp.near, persp.far);
      c.up.set(...(shot.up ?? [0, 0, 1]));
      c.position.set(...shot.position);
      c.lookAt(new THREE.Vector3(...shot.target));
      c.updateMatrixWorld(true);
      return c;
    };
    /**
     * The view drawn live from a camera and read back (the medium or realistic profile as the window shows it: no path
     * tracing). A square picture (a panorama's face) is the middle of the window's, the field of view held on its short side.
     */
    const readLive = (shot: Shot, options?: { sun?: [number, number, number] | null; square?: boolean }) => {
      if (stillBusy || useRenderMode.getState().on) return null;
      applyScale(1);
      const w = renderer.domElement.width, h = renderer.domElement.height;
      if (!w || !h) return null;
      if (options?.sun !== undefined) setSunlight({ dir: options.sun });
      let fov = shot.fov;
      if (options?.square && h > w) fov = (2 * Math.atan(Math.tan((fov * Math.PI) / 360) * (h / w)) * 180) / Math.PI;
      const camShot = cameraOf({ ...shot, fov }, w / h);
      fitShadow();
      drawScene(camShot, new THREE.Vector3(...shot.target).distanceTo(camShot.position));
      const side = options?.square ? Math.min(w, h) : 0;
      const out = document.createElement('canvas');
      out.width = side || w; out.height = side || h;
      const ctx = out.getContext('2d', { willReadFrequently: true });
      if (!ctx) return null;
      if (side) ctx.drawImage(renderer.domElement, Math.floor((w - side) / 2), Math.floor((h - side) / 2), side, side, 0, 0, side, side);
      else ctx.drawImage(renderer.domElement, 0, 0);
      const px = ctx.getImageData(0, 0, out.width, out.height);
      invalidate.current();
      return { width: out.width, height: out.height, rgba: new Uint8Array(px.data.buffer, px.data.byteOffset, px.data.byteLength) };
    };
    /** The sun as the picture says it: its day and hour as the view labels them, and where it stands. */
    const sunText = (): string => {
      const s = traceSky().sun;
      const label = useSunlight.getState().label;
      if (!s) return label ? `${label} · no sun` : 'no sun';
      const alt = Math.round((Math.asin(Math.max(-1, Math.min(1, s.dir.z))) * 180) / Math.PI);
      const az = Math.round((((Math.atan2(s.dir.x, s.dir.y) * 180) / Math.PI) + 360) % 360);
      return `${label ? `${label} · ` : ''}azimuth ${az}° · altitude ${alt}°`;
    };
    const viewName = (): string => {
      const id = useUi.getState().view3dId;
      return (id && useSession.getState().nodes.get(id)?.name) || '3D';
    };
    const jobOfSettings = (): StillJob => {
      const st = useRenderSettings.getState();
      const dpr = window.devicePixelRatio;
      const view = { width: Math.round(el.clientWidth * dpr), height: Math.round(el.clientHeight * dpr) };
      const size = resolutionOf(st.resolution, view, { width: st.width, height: st.height });
      return { ...size, limit: st.limit, samples: st.samples, seconds: st.seconds, denoise: st.denoise, format: st.format, view: viewName() };
    };
    /** The dialog's Save image: the settings' job, the file saved where the user says. */
    const saveImage = async (): Promise<string | null> => {
      const result = await renderStill(jobOfSettings());
      if (!result) return null;
      return await saveFile(result.bytes, stillFileName(result.meta.project, result.meta.view, result.width, result.height, extensionOf(result.format)), mimeOf(result.format));
    };
    // The guide's scenes (scripts/user-docs) take the still without a save dialog.
    const renderApi = {
      get viewKey() { return keyRef.current; },
      saveImage,
      render: renderStill,
      cancel: () => { stillCancel = true; },
      live: readLive,
      still: async () => (await renderStill({ ...jobOfSettings(), format: 'png8' }))?.bytes ?? null,
    };
    // Offered from the start: a live panorama or video needs no tracer (S7).
    useRenderApi.setState({ api: renderApi });
    /** Intel Open Image Denoise beside the engine (the desktop's): the light, albedo and normals sent, the light back; undefined where there is none. */
    const denoiseElsewhere = async (t: PathTraceView): Promise<THREE.Texture | undefined> => {
      if (useRenderApi.getState().denoiser !== 'oidn') return undefined;
      try {
        const { oidnDenoise } = await import('./oidn');
        return await oidnDenoise(t.readForDenoise());
      } catch { return undefined; }
    };
    const unrender = useRenderMode.subscribe((st, before) => {
      if (st.on !== before.on) { if (st.on) { traceDirtyAt = 1; presented = -1; } invalidate.current(); }
    });
    const unrenderSettings = useRenderSettings.subscribe((st, before) => {
      // The depth of field changes the picture (it starts over); the rest only how it is shown or when it is done.
      if (st.dof !== before.dof || st.fStop !== before.fStop || st.focus !== before.focus) { tracer?.reset(); traceT0 = performance.now(); }
      repaint();
    });
    // ─── The resolution while moving (dynamicResolution.ts, decision 1229) ───
    // While the camera moves and its frames come slowly, fewer pixels drawn (the renderer's and the post-processing's pixel
    // ratio, changed only when the step does); once it has been still for IDLE_MS, drawn once more at the full resolution.
    // Never while the path tracer draws or a still is made; pictures (snapshot, canvas, readLive) always at full resolution.
    const dyn = new DynamicResolution();
    // The render guard forces a step to check the still frame after a move (scripts/render-guard.mjs).
    s.userData.dynRes = dyn;
    // The effects while moving (decision 2347): stepped by the main thread's time a moving frame takes, not by the pixels.
    const fx = new DynamicResolution(EFFECTS_TUNING, MOVING_STEPS);
    s.userData.movingFx = fx;
    let appliedFx = 0;
    // What a moving frame left for the still one (orbitFrame.ts, decision 3552): the probes' and the bounce's bakes held, an
    // effect left out, the glass's order kept. The still frame is drawn once the camera stops, as for the resolution.
    const bakes = new StillWork();
    let stillOwed = false;
    let bakedLast = false;
    /** Whether the bounced light was baking at the last frame that baked (its end takes the reflections again). */
    let giBakedLast = false;
    let appliedScale = 1;
    // The screen's density, lowered on a large window to what the graphics memory budget buys (graphicsMemory.ts), before the moving scale.
    const fullRatio = () => memoryRatio(window.devicePixelRatio, el.clientWidth, el.clientHeight, realism.profile, useGraphicsMemory.getState().mode);
    const applyScale = (scale: number) => {
      if (scale === appliedScale) return;
      appliedScale = scale;
      const ratio = fullRatio() * scale;
      renderer.setPixelRatio(ratio);
      realism.resize(el.clientWidth, el.clientHeight);
      clouds.setPixelRatio(ratio);
    };
    let askedAt = 0, drawnAt = 0, restoreTimer = 0;
    // Drawn again at the full resolution once still: the timer pushed back by every move and every moving frame drawn.
    const armRestore = () => {
      window.clearTimeout(restoreTimer);
      restoreTimer = window.setTimeout(() => { restoreTimer = 0; if (appliedScale < 1 || stillOwed) schedule(); }, Math.max(dyn.idleMs(), fx.idleMs()) + 20);
    };
    const onCameraMoved = () => {
      const now = performance.now();
      dyn.moved(now);
      fx.moved(now);
      if (appliedScale < 1 || dyn.level > 0 || stillOwed || fx.level > 0) armRestore();
    };
    controls.addEventListener('change', onCameraMoved);
    const unDynRes = useDynRes.subscribe(() => { dyn.reset(); invalidate.current(); });
    const unMovingFx = useMovingFx.subscribe(() => { fx.reset(); invalidate.current(); });
    const draw = () => {
      level();
      // The camera's pose published with the frame that shows it (once a frame however many moves came).
      cameraNews.flush();
      const t0 = performance.now();
      const camMoving = !useRenderMode.getState().on && !stillBusy && dyn.moving(t0);
      const moving = dynResWanted() && camMoving;
      const fxMoving = movingFxWanted() && camMoving;
      dyn.drawn();
      fx.drawn();
      applyScale(moving ? SCALES[dyn.level] : 1);
      // The effects this frame: all of them when still (the same picture as with the setting off); while moving, no shade in
      // corners nor glow, and the step's (decision 3552).
      appliedFx = effectsIndex(fxMoving, fx.level);
      const effects = MOVING_EFFECTS[appliedFx];
      const effectsCut = realism.setMovingEffects(effects) || effects.fastLod;
      relevel();
      // Merged in every display (Drawing and Diagram: decision 1206; Medium and Realistic: decision 1209), not while the path
      // tracer draws (its scene is built from the elements).
      mergedLayer.enabled = mergeWanted() && !useRenderMode.getState().on;
      mergedLayer.moving = camMoving;
      // Far away, the small elements' edges and the specks left out (mergedLod.ts, decision 1207); never while isolating or cut.
      if (mergedLayer.enabled) {
        const dir = new THREE.Vector3();
        cam.getWorldDirection(dir);
        const lp: LodPose = { eye: [cam.position.x, cam.position.y, cam.position.z], dir: [dir.x, dir.y, dir.z], reach: controls.target.distanceTo(cam.position), scale: cam === orthoCam ? (orthoCam.top - orthoCam.bottom) / orthoCam.zoom : persp.fov, heightPx: renderer.domElement.clientHeight };
        const on = lodWanted();
        // Moving at the last effects' step: far small elements left out as at Fast; the shadows drawn while still kept meanwhile
        // (made again once still, when the levels come back).
        const lodQuality = effects.fastLod && qualityRef.current !== 'precise' ? 'fast' : qualityRef.current;
        if (mergedLayer.relevel(lodCamera(), lp, { quality: lodQuality, edges: on, faces: on, protectFaces: useTemporary.getState().isolated !== null || (renderer.clippingPlanes?.length ?? 0) > 0 }) && !effects.fastLod) levelShadows = true;
      }
      if (veg.group.visible) {
        if (veg.relevel(lodCamera())) levelShadows = true;
        if (host.current) host.current.dataset.vegetation = `${veg.last.plants}/${veg.last.triangles}/${veg.last.batches}/${veg.last.levels.join(',')}`;
      }
      // A level changed: the shadows drawn again, but not on a moving frame with the effects while moving on (orbiting, step 4).
      // Close to the model the levels change on most moving frames, and each change drew every shadow map again (the sun's two
      // cascades: about 330 draws a frame close to the stress tower); the maps drawn when still are kept while moving (a small
      // far element come or gone casts its shadow as it did meanwhile) and drawn again on the still frame.
      if (levelShadows) { levelShadows = false; if (fxMoving) shadowsOwed = true; else shadowsStale = true; }
      if (shadowsOwed && !camMoving) { shadowsOwed = false; shadowsStale = true; }
      clouds.update(cam, lodCamera(), qualityRef.current, engineInBrowser); splats.update(cam, renderer, qualityRef.current, engineInBrowser); fitShadow(fxMoving); placeLights();
      // A few faces of the rooms' probes, before the frame that reads them (not while the path tracer draws).
      const eye = (cam as THREE.PerspectiveCamera).isPerspectiveCamera ? cam.position : controls.target;
      const tracing = useRenderMode.getState().on;
      // A few of the rooms' irradiance probes (the bounced light), nearest rooms first; on while its mode and the lamps ask for it.
      const giWanted = !tracing && giActive(useLiveLight.getState().bounce, giBudget(useRenderProfile.getState().profile, weak), rig.last.drawn);
      // Not while the camera moves (decision 3552): a bake is full renders of the model, and turning moves the nearest probes,
      // so every orbit baked again on each frame (50 ms of Medium's 89). The pictures baked are kept meanwhile.
      const bakeNow = bakes.frame(camMoving, (probes.on && !tracing) || giWanted);
      // A new run of bakes walks the scene once for what the captures hide (captureObjects).
      if (bakeNow && !bakedLast) captureList = null;
      const baking = probes.on && !tracing && probes.step([eye.x, eye.y, eye.z], prepareCapture, !bakeNow);
      const giBaking = !tracing && roomLight.step([eye.x, eye.y, eye.z], giWanted, prepareBounce, !bakeNow);
      // A reflection probe takes the room as it is lit now, its bounced light included; while that is baked again its old light
      // is shown, so the probes baked meanwhile took the old one (the day's, at night): taken again once it is done.
      const retake = bakeNow && giBakedLast && !giBaking && probes.on;
      if (retake) probes.stale();
      if (bakeNow) giBakedLast = giBaking;
      bakedLast = baking || giBaking;
      if (!traceFrame()) {
        const sm = perf;
        if (sm) {
          // The performance status is on: the frame's counters from zero, the GPU's timer round the drawing, the main thread's time.
          perfOrtho = cam === orthoCam;
          renderer.info.reset();
          perfGpu?.begin();
          const r0 = performance.now();
          try { drawScene(cam, controls.target.distanceTo(cam.position)); } finally {
            const r1 = performance.now();
            perfGpu?.end();
            sm.push(perfLast ? r0 - perfLast : null, r1 - r0, null, jsHeapMb());
            perfLast = r0;
            if (perfGpu) for (const g of perfGpu.poll()) sm.late(g);
            const inf = renderer.info;
            sm.counts = { calls: inf.render.calls, triangles: inf.render.triangles, lines: inf.render.lines, points: inf.render.points, geometries: inf.memory.geometries, textures: inf.memory.textures };
          }
        } else drawScene(cam, controls.target.distanceTo(cam.position));
        // The programs this frame made: their shared arrays (probes, lamps' boxes) sent only when they change (uniformArrays.ts).
        cacheUniformArrays(renderer);
      }
      if (host.current) {
        host.current.dataset.cloudPoints = String(clouds.drawn());
        host.current.dataset.splats = String(splats.drawn());
        host.current.dataset.splatSh = String(splats.shDrawn());
        // The merged drawing (decision 1206): elements merged / drawn alone / merged draws (scripts/perf-3d-view.mjs reads it).
        const ms = mergedLayer.stats;
        host.current.dataset.merged = `${ms.merged}/${ms.alone}/${ms.batches}/${ms.linesHidden}/${ms.facesHidden}/${mergedLayer.threaded ? 'w' : 'p'}/${ms.instanced}`;
        // Why the elements drawn alone are (MergeWhy, decision 2344): read by the perf scripts and the scale guard.
        const why = Object.entries(ms.why).map(([k, n]) => `${k}:${n}`).join(',');
        if (host.current.dataset.mergedWhy !== why) host.current.dataset.mergedWhy = why;
        const share = ms.aloneShare.toFixed(4);
        if (host.current.dataset.mergedAlone !== share) host.current.dataset.mergedAlone = share;
        // See-through parts merged in drawing order (decision 1210): batches drawn / built, the render orders kept one by one.
        host.current.dataset.through = `${ms.throughOn}/${ms.through}/${ms.throughOff}`;
        const p = probes.stats();
        host.current.dataset.probes = `${p.baked}/${p.slots}/${p.probes}/${p.waiting}`;
        const g = roomLight.stats();
        host.current.dataset.bounce = `${g.on ? 1 : 0}/${g.baked}/${g.rooms}/${g.waiting}`;
      }
      // More to bake: another frame, which is no change of the model (decision 3552: invalidate had the merged drawing compare
      // every element's state on each baking frame, 30 ms on the stress tower, and the shadows drawn again).
      if (baking || giBaking || retake) schedule();
      // A moving frame's time, from when it was asked for (or the last frame drawn, if later) to now: what the screen waited.
      const t1 = performance.now();
      frameAvg = frameAvg ? frameAvg * 0.9 + (t1 - t0) * 0.1 : t1 - t0;
      if (moving) { dyn.frame(t1 - Math.max(askedAt, drawnAt), t1); if (appliedScale < 1 || dyn.level > 0) armRestore(); }
      if (fxMoving) fx.frame(t1 - t0, t1);
      stillOwed = camMoving && (effectsCut || bakes.owed || fitOwed || shadowsOwed || (mergedLayer.enabled && mergedLayer.throughDeferred()));
      if (stillOwed || (fxMoving && fx.level > 0)) armRestore();
      drawnAt = t1;
      if (host.current) host.current.dataset.dynres = `${appliedScale}/${dyn.level}/${dyn.lastAvg.toFixed(1)}`;
      if (host.current) host.current.dataset.movingFx = `${appliedFx}/${fx.level}/${fx.lastAvg.toFixed(1)}`;
    };
    const schedule = () => {
      if (!frame) { askedAt = performance.now(); frame = requestAnimationFrame(() => { frame = 0; draw(); }); }
    };
    // Anything drawn again but the camera's own move may change what casts a shadow.
    invalidate.current = () => {
      shadowsStale = true;
      mergedLayer.stale();
      captureList = null;
      schedule();
    };
    controls.addEventListener('change', schedule);
    controls.addEventListener('change', cameraNews.ask);
    // A material's image arrives after its mesh: draw again then.
    const unlisten = whenImagesLoad(() => invalidate.current());
    const resize = () => {
      const { clientWidth: w, clientHeight: h } = el;
      // Another size: the moving step found again for it.
      dyn.reset();
      const ratio = fullRatio() * appliedScale;
      if (renderer.getPixelRatio() !== ratio) { renderer.setPixelRatio(ratio); clouds.setPixelRatio(ratio); }
      renderer.setSize(w, h);
      realism.resize(w, h);
      persp.aspect = w / Math.max(h, 1);
      persp.updateProjectionMatrix();
      orthoFrustum(pose().distance);
      // setSize clears the canvas: draw in this same callback (it runs before the paint), so a divider drag never shows a blank frame.
      if (frame) { cancelAnimationFrame(frame); frame = 0; }
      draw();
    };
    const ro = new ResizeObserver(resize);
    ro.observe(el);
    resize();
    // A profile (its buffers cost more or less a pixel) or the memory setting changed: the ratio found again.
    const refit = () => { if (renderer.getPixelRatio() !== fullRatio() * appliedScale) resize(); };
    const unfit = useRenderProfile.subscribe(refit);
    const unmemory = useGraphicsMemory.subscribe(refit);
    // The window moved to a screen of another density (a Retina display and a 1× one): drawn at that one's, not blurred or oversampled.
    let dpr: MediaQueryList | null = null;
    const onDensity = () => {
      appliedScale = 1;
      resize();
      watchDensity();
    };
    const watchDensity = () => {
      dpr?.removeEventListener('change', onDensity);
      dpr = window.matchMedia?.(`(resolution: ${window.devicePixelRatio}dppx)`) ?? null;
      dpr?.addEventListener('change', onDensity);
    };
    watchDensity();
    publish();
    const live = items.current;

    // A click (not a drag): the element under it, and the point on the active storey's plane.
    const ray = new THREE.Raycaster();
    // What the ray meets first among the elements shown (decision 498: not those hidden, nor their hidden layers, nor what a
    // section box, a section or the storeys' cut takes away).
    // withLinked: the links held apart too (a click's; their merged batches are not ray-cast while the pointer only moves).
    const pickAt = (keep: (h: THREE.Intersection) => boolean = () => true, withLinked = false) => {
      const meshes: THREE.Object3D[] = [];
      for (const { object } of live.values()) if (object.visible) meshes.push(object);
      meshes.push(...layer.pickables());
      if (withLinked) meshes.push(...(linkedLayer.current?.pickables() ?? []));
      // The reference planes' quads pick as elements (a click selects the plane) while no tool is on.
      const refPlanes = s.getObjectByName('ref-planes');
      if (refPlanes?.visible && !useUi.getState().tool) for (const c of refPlanes.children) if (c.userData.refPlane) meshes.push(c);
      // The openings' voids pick as their openings (View → Opening voids, decision 289), while no tool is on.
      const voids = s.getObjectByName(VOIDS_GROUP);
      if (voids && !useUi.getState().tool) for (const c of voids.children) if (c.userData.openingVoid) meshes.push(c);
      // The caps where a section box, a section or the storeys' cut closes an element pick as that element (forum topic 639):
      // one group per cut element, kept by element, so this is the cut elements' own meshes, never a search of the model.
      for (const g of caps.current.values()) if (g.visible) meshes.push(g);
      const planes = renderer.clippingPlanes ?? [];
      // Lines are met within a few pixels of the cursor, as far off as the camera looks.
      ray.params.Line = { threshold: lineThreshold(cam, ray) };
      return ray.intersectObjects(meshes, true).find((h) => nodeOfHit(h) && seenHit(h, planes) && keep(h));
    };
    /** The element a hit is on: its own mesh's, or the instance's. */
    // A linked element held apart: its key, linkId#GlobalId (docs/plan-federation-chunks.md, S2b).
    const nodeOfHit = (h: THREE.Intersection | undefined) => (h ? (h.object.userData.nodeId as string | undefined) ?? layer.nodeOf(h) ?? linkedLayer.current?.keyOf(h) ?? undefined : undefined);
    /** Every element the ray meets, nearest first, each once (with its nearest hit): what Tab cycles through (in-app report #223). */
    const hitsAt = (): THREE.Intersection[] => {
      const first = pickAt();
      if (!first) return [];
      const meshes: THREE.Object3D[] = [];
      for (const { object } of live.values()) if (object.visible) meshes.push(object);
      meshes.push(...layer.pickables());
      for (const g of caps.current.values()) if (g.visible) meshes.push(g);
      const planes = renderer.clippingPlanes ?? [];
      const seen = new Set<string>();
      const out: THREE.Intersection[] = [];
      for (const h of ray.intersectObjects(meshes, true)) {
        const id = nodeOfHit(h);
        if (!id || seen.has(id) || !seenHit(h, planes)) continue;
        seen.add(id);
        out.push(h);
      }
      return out;
    };
    let down: { x: number; y: number } | null = null;
    /** The pointer over the canvas (client pixels), for Tab's cycle. */
    let pointer: { x: number; y: number } | null = null;
    const rayAt = (x: number, y: number) => {
      const r = renderer.domElement.getBoundingClientRect();
      ray.setFromCamera(new THREE.Vector2(((x - r.left) / r.width) * 2 - 1, -((y - r.top) / r.height) * 2 + 1), cam);
    };
    probeAt = (x, y, o) => {
      rayAt(x, y);
      // What a placement stands on: the ground, not a platform's unseen face laid over it (issue #306); with skipAnnotations, the
      // face under a line drawn on it (docs/plan-studio-move-edges.md S3).
      const nodes = o?.skipAnnotations ? useSession.getState().nodes : null;
      const h = pickAt((hit) => !hit.object.userData.over && !(nodes && nodes.get(nodeOfHit(hit) ?? '')?.type === 'IfcAnnotation'));
      const id = nodeOfHit(h);
      return { hit: h && id ? { nodeId: id, ...faceHit(h) } : null, ray: { origin: ray.ray.origin.toArray(), dir: ray.ray.direction.toArray() } };
    };
    // Tab over several elements under the pointer (in-app report #223, decision 1086, as in a plan: pickCycle.ts): the next one
    // is lit, a click takes it. Not while a drag is on (Tab is autohold there), nor while a tool waits for a point or a face.
    const cycleSrc: CycleSource = {
      key: CYCLE_3D,
      at: () => pointer,
      ids: (at) => {
        const g = findTool(useUi.getState().tool)?.gesture;
        if (faceTypes.current || isDragOwner(useLive.getState().owner) || useAxisDrag.getState().spec) return [];
        if (!cycleOpen(g?.kind, useCad.getState().step?.want, !!down)) return [];
        rayAt(at.x, at.y);
        const types = g && 'types' in g ? g.types : undefined;
        const nodes = useSession.getState().nodes;
        const keep = plainKeep();
        const hits = hitsAt().filter((h) => !keep || keep(h));
        // The dig a click takes through a cover comes first, as the click takes it (coverPick.ts).
        const through = keep ? throughCovers(hits.map((h) => ({ id: nodeOfHit(h), over: !!h.object.userData.over })), nodes) : 0;
        if (through > 0) hits.unshift(...hits.splice(through, 1));
        const ids = hits.map((h) => nodeOfHit(h)!);
        return types ? ids.filter((id) => { const n = nodes.get(id); return !!n && takesType(types, n.type); }) : ids;
      },
      tol: () => CYCLE_3D_TOL,
      take: () => { if (pointer) clickAt(pointer.x, pointer.y, { shift: false, ctrl: false, alt: false }); },
    };
    /**
     * What the plain selection may take (no tool, no command): what the selection filter lets it (the Select menu in the status bar,
     * forum topic 643), what it leaves out passed over to what lies behind; undefined while a tool or a command picks.
     */
    const plainKeep = (): ((h: THREE.Intersection) => boolean) | undefined => {
      if (useUi.getState().tool || useCad.getState().step) return undefined;
      const f = useSelectFilter.getState(), nodes = useSession.getState().nodes;
      return (h) => takesPick(nodeOfHit(h), nodes, f);
    };
    /**
     * The plain selection's hit (`keep` set): a trench or pit seen through the topsoil strip or a platform's unseen face over it
     * is what a click takes (coverPick.ts); the whole ray is asked only when the first hit is such a cover.
     */
    const throughCover = (hit: THREE.Intersection | undefined, keep: ((h: THREE.Intersection) => boolean) | undefined) => {
      if (!hit || !keep) return hit;
      const nodes = useSession.getState().nodes;
      if (!isCover({ id: nodeOfHit(hit), over: !!hit.object.userData.over }, nodes)) return hit;
      const stack = hitsAt().filter(keep);
      const i = throughCovers(stack.map((h) => ({ id: nodeOfHit(h), over: !!h.object.userData.over })), nodes);
      return i > 0 ? stack[i] : hit;
    };
    /** A click at a point of the canvas: what is under it (Tab's lit candidate, if any), handed to the view's click. */
    const clickAt = (x: number, y: number, mods: Mods) => {
      rayAt(x, y);
      const keep = plainKeep();
      let hit = throughCover(pickAt(keep, !findTool(useUi.getState().tool)?.gesture && (!keep || useSelectFilter.getState().linked)), keep);
      const lit = cycledId(usePickCycle.getState().cycle, CYCLE_3D, { x, y }, CYCLE_3D_TOL);
      if (lit) hit = hitsAt().find((h) => nodeOfHit(h) === lit) ?? hit;
      // A tool that does not take a platform (one for the terrain) gets what lies under the platform's unseen face (issue #306).
      else if (hit?.object.userData.over) {
        const g = findTool(useUi.getState().tool)?.gesture;
        const n = useSession.getState().nodes.get(nodeOfHit(hit) ?? '');
        if (g && 'types' in g && g.types && (!n || !takesType(g.types, n.type))) hit = pickAt((h) => !h.object.userData.over) ?? hit;
      }
      const plane = new THREE.Plane(new THREE.Vector3(0, 0, 1), -elevationRef.current);
      const g = ray.ray.intersectPlane(plane, new THREE.Vector3());
      clickRef.current({
        nodeId: nodeOfHit(hit) ?? null,
        ground: g ? { x: Math.round(g.x * 20) / 20, y: Math.round(g.y * 20) / 20 } : null,
        mods,
        // A cap names its element, not a face of it (forum topic 639).
        face: hit && !hit.object.userData.cap ? withMeshOutline(faceHit(hit), hit) : undefined,
        part: partOfHit(hit),
        ray: { origin: ray.ray.origin.toArray(), dir: ray.ray.direction.toArray() },
      });
    };
    /** A face tool's click carries the mesh face's outline too, for what the engine names no face on (Align's reference, plan §4). */
    const withMeshOutline = (f: FaceHit, hit: THREE.Intersection): FaceHit => {
      if (!faceTypes.current) return f;
      const mf = meshFaceOfHit(hit);
      return mf ? { ...f, outline: mf.outline } : f;
    };
    const onDown = (e: PointerEvent) => { down = { x: e.clientX, y: e.clientY }; };
    const onUp = (e: PointerEvent) => {
      const start = down;
      down = null;
      if (!start || e.button !== 0 || Math.hypot(e.clientX - start.x, e.clientY - start.y) > 4) return;
      const r = renderer.domElement.getBoundingClientRect();
      const ndc = new THREE.Vector2(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1);
      ray.setFromCamera(ndc, cam);
      const hit = pickAt();
      // The Render dialog's focus picked: the distance to what was clicked, along the camera's axis; nothing selected.
      if (useRenderMode.getState().pickingFocus) {
        const along = (d: number) => d * ray.ray.direction.dot(new THREE.Vector3(0, 0, -1).applyQuaternion(cam.quaternion));
        const d = tracer?.distanceAt(ndc) ?? (hit ? along(hit.distance) : null);
        useRenderMode.setState({ pickingFocus: false });
        if (d != null && d > 0) setRenderSettings({ dof: true, focus: Math.round(d * 100) / 100 });
        return;
      }
      clickAt(e.clientX, e.clientY, modsOf(e));
    };
    /** The key of the element's part a hit is on (meshOf puts each keyed part in a group of its own). */
    const partOfHit = (h: THREE.Intersection | undefined): string | undefined => {
      for (let o: THREE.Object3D | null = h?.object ?? null; o; o = o.parent) if (typeof o.userData.part === 'string') return o.userData.part as string;
      return undefined;
    };
    // A face tool: the face under the cursor, as the engine names it, lit up with its name beside the cursor.
    const faceGroup = new THREE.Group();
    faceGroup.name = 'face-hover';
    s.add(faceGroup);
    let hoverFrame = 0;
    let hoverKey = '';
    // Each face asked for is numbered: only the latest answer is shown, and none once the view is gone (-1).
    let faceAsk = 0;
    const showFace = (face: FaceDto | null, others: FaceDto[] = [], through = false) => {
      for (const c of [...faceGroup.children]) { faceGroup.remove(c); dispose(c); }
      for (const o of others) faceGroup.add(faceMesh(o, true, true));
      if (face) faceGroup.add(faceMesh(face, false, through));
      invalidate.current();
    };
    clearFace.current = () => { hoverKey = ''; showFace(null); };
    const setHoverEl = (id: string | null) => { if (id !== hover3dRef.current) { hover3dRef.current = id; setHover3d(id); } };
    let lastHover = 0;
    const onMove = (e: PointerEvent) => {
      const types = faceTypes.current;
      pointer = { x: e.clientX, y: e.clientY };
      setCycleSource(cycleSrc);
      { const c = usePickCycle.getState().cycle; if (c && !cycledId(c, CYCLE_3D, pointer, CYCLE_3D_TOL)) clearCycle(); }
      holdRefresh();
      if (down) { setHoverEl(null); return; }
      if (hoverFrame) return;
      const at = { x: e.clientX, y: e.clientY };
      // No face tool: the reference plane under the cursor, if one is nearest, lights up; and, while no tool waits, the element.
      if (!types) {
        const planes = s.getObjectByName('ref-planes');
        const planesOn = !!planes?.visible && !useUi.getState().tool;
        const preOn = useHighlight.getState().preselect && !useUi.getState().tool;
        if (!planesOn && planeHoverRef.current) { planeHoverRef.current = null; setPlaneHover(null); renderer.domElement.style.cursor = ''; }
        if (!preOn) setHoverEl(null);
        // A pick tool with a ghost in 3D (an Attach tool): the element under the cursor, for the ghost to ask of the engine.
        const ghostOn = !!pickGhostGesture();
        if (!ghostOn) setPickHover(null);
        if (!planesOn && !preOn && !ghostOn) return;
        // The whole model is asked at most a dozen times a second: a heavy model is not walked on every move.
        const now = performance.now();
        if ((preOn || ghostOn) && !planesOn && now - lastHover < 80) return;
        lastHover = now;
        hoverFrame = requestAnimationFrame(() => {
          hoverFrame = 0;
          const r = renderer.domElement.getBoundingClientRect();
          ray.setFromCamera(new THREE.Vector2(((at.x - r.left) / r.width) * 2 - 1, -((at.y - r.top) / r.height) * 2 + 1), cam);
          // The quads first (few): only when one is under the cursor is the whole model asked whether it stands in front.
          const onQuad = planesOn && ray.intersectObjects(planes!.children.filter((c) => c.userData.refPlane), false).length > 0;
          const keepHover = preOn ? plainKeep() : undefined;
          const hit = onQuad || preOn || ghostOn ? throughCover(pickAt(keepHover), keepHover) : undefined;
          if (ghostOn) setPickHover(hit && !hit.object.userData.refPlane && !hit.object.userData.openingVoid ? nodeOfHit(hit) ?? null : null);
          if (planesOn) {
            const id = hit?.object.userData.refPlane ? nodeOfHit(hit) ?? null : null;
            if (id !== planeHoverRef.current) { planeHoverRef.current = id; setPlaneHover(id); }
            renderer.domElement.style.cursor = id && usePrefs.getState().objectCursor === 'pointer' ? 'pointer' : '';
          }
          if (preOn) setHoverEl(hit && !hit.object.userData.refPlane && !hit.object.userData.openingVoid ? nodeOfHit(hit) ?? null : null);
        });
        return;
      }
      hoverFrame = requestAnimationFrame(() => {
        hoverFrame = 0;
        const r = renderer.domElement.getBoundingClientRect();
        ray.setFromCamera(new THREE.Vector2(((at.x - r.left) / r.width) * 2 - 1, -((at.y - r.top) / r.height) * 2 + 1), cam);
        // A face tool acts on an element's own faces: a cap (the cut, not a face of the element) is passed over.
        const hit = pickAt((h) => !h.object.userData.cap);
        const id = nodeOfHit(hit);
        const node = id ? useSession.getState().nodes.get(id) : undefined;
        const ask = ++faceAsk;
        if (!hit || !node || !takesType(types, node.type)) { if (hoverKey) { hoverKey = ''; showFace(null); setFaceLabel(null); } return; }
        const f = faceHit(hit);
        void engine.call<FaceDto | null>('doc.query', { name: faceQuery.current, args: { id: node.id, point: f.point, normal: f.normal } }).then(async (named) => {
          if (ask !== faceAsk || faceTypes.current !== types) return;
          // No face the engine names (a mesh): the flat face the triangle lies on, from its coplanar neighbours (plan §4).
          let face = named ?? (faceQuery.current === 'core.faceAt' ? meshFaceOfHit(hit) : null);
          // Align: a wall's other planes (centreline, reference line, core faces) lit lightly; the one a click takes strong, named (report 390).
          let others: FaceDto[] = [], planeLabel: string | null = null;
          if (useUi.getState().tool === ALIGN3D_TOOL) {
            const offer = await alignWallOffer(node, f);
            if (ask !== faceAsk || faceTypes.current !== types) return;
            if (offer) {
              const flat = (p: WallPlane): FaceDto => ({ normal: p.plane.normal, outline: p.outline });
              others = offer.others.map(flat);
              if (offer.pick) { face = flat(offer.pick); planeLabel = offer.label; }
            }
          }
          // A named face keys by its role; a body's flat face (no role) by its plane and outline.
          const key = face ? `${node.id}/${face.role ?? `${face.normal.map((v) => v.toFixed(4)).join(',')}:${face.outline.length}:${face.outline[0]?.map((v) => v.toFixed(4)).join(',')}`}${face.arrow ? `|${face.label ?? ''}` : ''}` : '';
          const full = `${key}|${planeLabel ?? ''}|${others.length}`;
          if (full !== hoverKey) { hoverKey = full; showFace(face, others, !!planeLabel); }
          setFaceLabel(face ? planeLabel ? { text: `${node.name} · `, kind: planeLabel, x: at.x, y: at.y } : { text: face.label ? `${node.name} · ${face.label}` : node.name, x: at.x, y: at.y } : null);
        }).catch(() => undefined);
      });
    };
    renderer.domElement.addEventListener('pointermove', onMove);
    const onLeave = () => { setHoverEl(null); setPickHover(null); pointer = null; setCycleSource(null, CYCLE_3D); };
    renderer.domElement.addEventListener('pointerleave', onLeave);
    // A double click on a reference plane opens its view; on a group's member, the group for editing (docs/groups.md).
    const onDouble = (e: MouseEvent) => {
      // Drafting in 3D: a double-click finishes the command's polyline or spline, as Enter does (decision 1195).
      if (e.button === 0 && useCad.getState().step) { void doubleClickStep(); return; }
      if (e.button !== 0 || useUi.getState().tool || faceTypes.current) return;
      const r = renderer.domElement.getBoundingClientRect();
      ray.setFromCamera(new THREE.Vector2(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1), cam);
      const hit = pickAt();
      const id = hit?.object.userData.refPlane ? nodeOfHit(hit) : undefined;
      if (id) useUi.setState({ view: 'drawing', drawingViewId: id, selection: id, selected: [id] });
      else doubleClickEdit(nodeOfHit(hit) ?? null, '3d');
    };
    renderer.domElement.addEventListener('dblclick', onDouble);

    // Navigating (navigate3d.ts, report #89): the wheel zooms to the point under the cursor, a drag orbits round
    // the selection or the point under the cursor, each kept where it is on the screen; View → Zoom to cursor and
    // Orbit around selection turn them off. Listened to on the canvas's parent, capturing, so they come before
    // the orbit controls' own (which then never see a wheel taken here, nor turn while an orbit about a point runs).
    const ndc = (e: { clientX: number; clientY: number }) => {
      const r = renderer.domElement.getBoundingClientRect();
      return new THREE.Vector2(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1);
    };
    const rigNow = (): Rig => ({ position: cam.position.clone(), target: controls.target.clone() });
    const setRig = (r: Rig) => {
      cam.position.set(r.position.x, r.position.y, r.position.z);
      controls.target.set(r.target.x, r.target.y, r.target.z);
      // One change a move (decision 3552): the controls' update tells it when the camera moved, else it is told here.
      if (!controls.update()) controls.dispatchEvent({ type: 'change' });
    };
    // The point a wheel zooms to: the model under the cursor, else the plane through the target across the view.
    // Kept while the cursor stays put (the point stays under it), so a run of wheel steps asks the model once.
    let zoomAt: { x: number; y: number; t: number; p: THREE.Vector3 } | null = null;
    const zoomPoint = (e: WheelEvent) => {
      const now = performance.now();
      if (zoomAt && zoomAt.x === e.clientX && zoomAt.y === e.clientY && now - zoomAt.t < 600) { zoomAt.t = now; return zoomAt.p; }
      ray.setFromCamera(ndc(e), cam);
      const hit = pickAt();
      let p = hit?.point.clone() ?? null;
      if (!p) {
        const dir = cam.getWorldDirection(new THREE.Vector3());
        p = ray.ray.intersectPlane(new THREE.Plane().setFromNormalAndCoplanarPoint(dir, controls.target), new THREE.Vector3());
      }
      zoomAt = p ? { x: e.clientX, y: e.clientY, t: now, p } : null;
      return p;
    };
    const onNavWheel = (e: WheelEvent) => {
      // A 3D mouse moving (spaceNav.ts): its driver's emulated wheel would zoom a second time.
      if (e.target === renderer.domElement && !e.ctrlKey && spaceNavBusy()) { e.preventDefault(); e.stopPropagation(); return; }
      // Over a 3D overlay's SVG (a support's label, a grip) the wheel zooms as over the canvas (forum topic 602, decision 4286).
      if (!wheelNavigates(e.target, renderer.domElement, el) || !controls.enabled || !controls.enableZoom || !zoomsToCursor(currentNavStyle(), useDisplay.getState().zoomToCursor)) return;
      e.preventDefault();
      e.stopPropagation();
      const k = wheelFactor(currentNavStyle(), wheelZoom(e, renderer.domElement.clientHeight || 800));
      const p = zoomPoint(e);
      if (!p || k === 1) return;
      cancelAnimationFrame(flight);
      if (cam === orthoCam) {
        const next = Math.max(1e-3, Math.min(1e4, orthoCam.zoom * k));
        const shifted = orthoZoomShift(rigNow(), p, cam.getWorldDirection(new THREE.Vector3()), orthoCam.zoom, next);
        orthoCam.zoom = next;
        orthoCam.updateProjectionMatrix();
        setRig(shifted);
      } else setRig(zoomAbout(rigNow(), p, k));
    };
    el.addEventListener('wheel', onNavWheel, { capture: true, passive: false });
    // The navigation style (app/navStyle.ts): in another program's way, each press tells the orbit controls what it does (or nothing),
    // the modifiers it was pressed with taken off the event so the controls do not read them as their own; a region is drawn by the
    // region code below. Lapin's own keeps the controls' mapping, and only its extra (Alt + left drag, a region) is taken here.
    const middleTwice = middleDouble();
    const noButton = -1 as THREE.MOUSE;
    const shadow = (e: Event, keys: readonly string[]) => { for (const k of keys) Object.defineProperty(e, k, { value: false, configurable: true }); };
    let restoreButtons = false;
    const onStyleDown = (e: PointerEvent) => {
      if (e.target !== renderer.domElement || e.pointerType === 'touch' || !controls.enabled) return;
      const st = currentNavStyle();
      const mods = modsOf(e);
      const act = dragAction(st, e.button, mods);
      if (st.fitDouble3d && middleTwice(e)) { useCamera.getState().api?.fit(true); e.preventDefault(); return; }
      if (st.native && act !== 'region') return;
      const to = act === 'orbit' ? THREE.MOUSE.ROTATE : act === 'pan' ? THREE.MOUSE.PAN : act === 'zoom' ? THREE.MOUSE.DOLLY : noButton;
      controls.mouseButtons = { LEFT: noButton, MIDDLE: noButton, RIGHT: noButton, [e.button === 0 ? 'LEFT' : e.button === 1 ? 'MIDDLE' : 'RIGHT']: to };
      shadow(e, ['shiftKey', 'ctrlKey', 'metaKey']);
      restoreButtons = st.native;
    };
    const onStyleUp = () => { if (restoreButtons) { restoreButtons = false; buttons(); } };
    el.addEventListener('pointerdown', onStyleDown, true);
    window.addEventListener('pointerup', onStyleUp, true);
    window.addEventListener('pointercancel', onStyleUp, true);
    // An orbit about a point: from the button the orbit controls turn with, the selection's middle or the model under the cursor.
    let orbit: { id: number; x: number; y: number; pivot: THREE.Vector3; speed: number } | null = null;
    // The orbit's speed (forum topic 405): Preferences → Display → Orbit speed, slower close up to what it turns about; read at each
    // press, for the orbit controls (about the view's centre) as for the orbit about a point below.
    const distanceTo = (p: THREE.Vector3) => cam.position.distanceTo(p) / (cam === orthoCam ? Math.max(1e-6, orthoCam.zoom) : 1);
    const orbitSpeed = (about: THREE.Vector3) => orbitSpeedAt(usePrefs.getState(), distanceTo(about));
    const onSpeedDown = (e: PointerEvent) => { if (e.target === renderer.domElement) controls.rotateSpeed = orbitSpeed(controls.target); };
    el.addEventListener('pointerdown', onSpeedDown, true);
    const rotateButton = (button: number) => (button === 0 ? controls.mouseButtons.LEFT : button === 1 ? controls.mouseButtons.MIDDLE : button === 2 ? controls.mouseButtons.RIGHT : -1) === THREE.MOUSE.ROTATE;
    const onNavDown = (e: PointerEvent) => {
      if (e.target !== renderer.domElement || e.pointerType === 'touch' || !controls.enabled || !useDisplay.getState().orbitSelection) return;
      if (!rotateButton(e.button) || e.ctrlKey || e.metaKey || e.shiftKey || orbit) return;
      const box = api.boxOf?.(useUi.getState().selected) ?? null;
      let hit: THREE.Vector3 | null = null;
      if (!box) { ray.setFromCamera(ndc(e), cam); hit = pickAt()?.point.clone() ?? null; }
      const pivot = orbitPivot(box, hit);
      if (!pivot) return;
      // The orbit controls see the press but do not turn: this orbit does, about the pivot.
      controls.enableRotate = false;
      cancelAnimationFrame(flight);
      const at = new THREE.Vector3(pivot.x, pivot.y, pivot.z);
      orbit = { id: e.pointerId, x: e.clientX, y: e.clientY, pivot: at, speed: orbitSpeed(at) };
    };
    const onNavMove = (e: PointerEvent) => {
      if (!orbit || e.pointerId !== orbit.id) return;
      const { dAzimuth, dPolar } = orbitAngles(e.clientX - orbit.x, e.clientY - orbit.y, renderer.domElement.clientHeight, orbit.speed);
      orbit.x = e.clientX; orbit.y = e.clientY;
      if (dAzimuth || dPolar) setRig(orbitAbout(rigNow(), orbit.pivot, dAzimuth, dPolar));
    };
    const onNavUp = (e: PointerEvent) => {
      if (!orbit || e.pointerId !== orbit.id) return;
      orbit = null;
      controls.enableRotate = true;
    };
    el.addEventListener('pointerdown', onNavDown, true);
    window.addEventListener('pointermove', onNavMove, true);
    window.addEventListener('pointerup', onNavUp, true);
    window.addEventListener('pointercancel', onNavUp, true);
    // A 3D mouse (spaceNav.ts, docs/plan-3d-mouse.md S1): each frame while its cap is off centre, an orbit about the point
    // under the cursor (the selection's middle when Orbit around selection is on and something is selected, else the
    // view's target), a zoom to the same point and a pan across the view. The point is taken when the cap leaves the centre.
    const space: { loop: number; last: number; pivot: THREE.Vector3 | null } = { loop: 0, last: 0, pivot: null };
    const spacePivot = (): THREE.Vector3 => {
      const box = useDisplay.getState().orbitSelection ? api.boxOf?.([...shownSelection(useUi.getState().selected)]) ?? null : null;
      let hit: THREE.Vector3 | null = null;
      if (!box && pointer) { ray.setFromCamera(ndc({ clientX: pointer.x, clientY: pointer.y }), cam); hit = pickAt()?.point.clone() ?? null; }
      const p = orbitPivot(box, hit);
      return p ? new THREE.Vector3(p.x, p.y, p.z) : controls.target.clone();
    };
    const spaceStep = (now: number) => {
      space.loop = 0;
      const st = useSpaceNav.getState();
      const dt = space.last ? Math.min(0.05, (now - space.last) / 1000) : 1 / 60;
      space.last = now;
      const m = motionOf(st.axes, dt, st.settings);
      // A navigation provider that has the device (navProviders.ts) moves the view itself: nothing here then.
      // Two 3D panes side by side: only the active one moves.
      if (still(m) || walk || !controls.enabled || navigationClaimed() || !paneActiveRef.current) { space.pivot = null; space.last = 0; return; }
      cancelAnimationFrame(flight);
      space.pivot ??= spacePivot();
      let rig = rigNow();
      if (m.dAzimuth || m.dPolar) rig = orbitAbout(rig, space.pivot, m.dAzimuth, m.dPolar);
      if (m.panX || m.panY) {
        cam.updateMatrixWorld();
        const right = new THREE.Vector3().setFromMatrixColumn(cam.matrixWorld, 0);
        const up = new THREE.Vector3().setFromMatrixColumn(cam.matrixWorld, 1);
        const d = distanceTo(controls.target);
        const shift = right.multiplyScalar(m.panX * d).add(up.multiplyScalar(m.panY * d));
        rig = { position: new THREE.Vector3(rig.position.x, rig.position.y, rig.position.z).add(shift), target: new THREE.Vector3(rig.target.x, rig.target.y, rig.target.z).add(shift) };
        space.pivot.add(shift);
      }
      if (m.zoom !== 1) {
        if (cam === orthoCam) {
          const next = Math.max(1e-3, Math.min(1e4, orthoCam.zoom * m.zoom));
          rig = orthoZoomShift(rig, space.pivot, cam.getWorldDirection(new THREE.Vector3()), orthoCam.zoom, next);
          orthoCam.zoom = next;
          orthoCam.updateProjectionMatrix();
        } else rig = zoomAbout(rig, space.pivot, m.zoom);
      }
      setRig(rig);
      space.loop = requestAnimationFrame(spaceStep);
    };
    const unSpace = useSpaceNav.subscribe((st) => {
      if (!space.loop && st.axes.some((v) => v !== 0)) space.loop = requestAnimationFrame(spaceStep);
    });
    // Navigation providers (navProviders.ts, SDK 1.6): an extension's device given the camera as plain numbers. A matrix
    // set keeps the orbit's target at the same distance ahead, so the mouse's orbit and the provider's moves agree.
    const v3 = (v: THREE.Vector3): NavVec3 => [v.x, v.y, v.z];
    const box6 = (b: { min: { x: number; y: number; z: number }; max: { x: number; y: number; z: number } } | null): Box6 | null =>
      (b ? [b.min.x, b.min.y, b.min.z, b.max.x, b.max.y, b.max.z] : null);
    const viewNav: ViewNavigator = {
      kind: '3d',
      element: renderer.domElement,
      view: () => {
        cam.updateMatrixWorld();
        const tanH = Math.tan((persp.fov * Math.PI) / 360), n = persp.near, z = Math.max(1e-6, orthoCam.zoom);
        return {
          matrix: cam.matrixWorld.toArray(),
          perspective: cam === persp,
          fov: (persp.fov * Math.PI) / 180,
          aspect: persp.aspect,
          frustum: [-n * tanH * persp.aspect, n * tanH * persp.aspect, -n * tanH, n * tanH, n, persp.far],
          extents: [orthoCam.left / z, orthoCam.bottom / z, -orthoCam.far, orthoCam.right / z, orthoCam.top / z, -orthoCam.near],
          target: v3(controls.target),
        };
      },
      setView: (c) => {
        if (walk || !controls.enabled) return;
        cancelAnimationFrame(flight);
        let changed = false;
        if (c.fov !== undefined && Number.isFinite(c.fov) && cam === persp) {
          persp.fov = Math.max(5, Math.min(120, (c.fov * 180) / Math.PI));
          persp.updateProjectionMatrix();
          changed = true;
        }
        if (c.extents && cam === orthoCam) {
          const half = (c.extents[4] - c.extents[1]) / 2;
          if (half > 0 && Number.isFinite(half)) { orthoCam.zoom = Math.max(1e-3, Math.min(1e4, orthoCam.top / half)); orthoCam.updateProjectionMatrix(); changed = true; }
        }
        if (c.matrix && c.matrix.length === 16 && c.matrix.every(Number.isFinite)) {
          const m = new THREE.Matrix4().fromArray(c.matrix);
          const at = new THREE.Vector3().setFromMatrixPosition(m);
          const ahead = new THREE.Vector3().setFromMatrixColumn(m, 2).negate();
          if (ahead.lengthSq() > 1e-12) {
            const d = Math.max(0.05, cam.position.distanceTo(controls.target));
            setRig({ position: at, target: at.clone().addScaledVector(ahead.normalize(), d) });
            return;
          }
        }
        if (changed) { controls.dispatchEvent({ type: 'change' }); invalidate.current(); }
      },
      modelBox: () => {
        const box = mainBody();
        return box.isEmpty() ? null : [box.min.x, box.min.y, box.min.z, box.max.x, box.max.y, box.max.z];
      },
      // A group or an array selected as one: its members' box (shownSelection, as the highlight).
      selectionBox: () => box6(api.boxOf?.([...shownSelection(useUi.getState().selected)]) ?? null),
      hit: (origin, direction, selectionOnly = false) => {
        const dir = new THREE.Vector3(...direction);
        if (dir.lengthSq() < 1e-12) return null;
        ray.set(new THREE.Vector3(...origin), dir.normalize());
        ray.camera = cam;
        const selected = selectionOnly ? shownSelection(useUi.getState().selected) : null;
        const h = pickAt(selected ? (x) => selected.has(nodeOfHit(x) ?? '') : undefined);
        return h ? v3(h.point) : null;
      },
      pointer: () => {
        if (!pointer) return null;
        cam.updateMatrixWorld();
        const at = ndc({ clientX: pointer.x, clientY: pointer.y });
        return v3(new THREE.Vector3(at.x, at.y, -1).unproject(cam));
      },
      pivot: () => v3(spacePivot()),
    };
    nav3d.current = viewNav;
    setNavMade((n) => n + 1);
    // Walking (walk.ts): the orbit controls off, the perspective camera at the eye, turned by a drag, moved by keys and the wheel;
    // a body (walkPhysics.ts) against the shown elements' triangles, built on the walk's first step and again when the model changes;
    // clipped by the planes the renderer cuts by (the storeys' cut, a section, the section box) and closed by their caps, so what is
    // cut away stops nobody.
    let walk: {
      pos: THREE.Vector3; yaw: number; pitch: number; back: CameraPose; wasOrtho: boolean; keys: Set<string>; run: boolean; jump: boolean; loop: number; last: number; drag: { x: number; y: number } | null;
      body: Walker | null; stale: boolean; acc: number;
    } | null = null;
    /** The walker's body, its world (re)built when stale; null while the model has nothing to stand on yet. */
    const bodyOf = (w: NonNullable<typeof walk>): Walker | null => {
      if (!w.stale) return w.body;
      w.stale = false;
      const planes = (renderer.clippingPlanes ?? []).map((p) => ({ normal: [p.normal.x, p.normal.y, p.normal.z] as const, constant: p.constant }));
      // The instances too, placed: all of them in a small model, those within 60 m of the walker in a big one.
      const looks = useLooks.getState().looks, meshes = useSession.getState().meshes;
      const few = layer.count() <= 5000;
      const near = [...layer.placed()]
        .filter(({ item, at }) => !looks[item.nodeId]?.hidden && (few || Math.hypot(at[0] - w.pos.x, at[1] - w.pos.y) < 60))
        .map(({ item }) => inWorld(item, meshes));
      // The copies of shared meshes (decision 2407) placed as the instances are: all in a small model, those near in a big one.
      const shownItems = Array.from(items.current.values()).filter((e) => e.object.visible);
      const copies = shownItems.filter((e) => isCopy(e.item));
      const fewCopies = copies.length <= 5000;
      const own = shownItems.filter((e) => !isCopy(e.item)).map((e) => e.item);
      const nearCopies = copies.filter((e) => fewCopies || Math.hypot(e.item.instance!.matrix[9] - w.pos.x, e.item.instance!.matrix[10] - w.pos.y) < 60).map((e) => inWorld(e.item, meshes));
      const world = worldOf([...own, ...nearCopies, ...near], undefined, {
        planes, extra: capItems.current.flatMap((c) => c.parts),
      });
      if (w.body) { w.body.world = world; return w.body; }
      if (!world.count) return null;
      // Dropped onto the floor under the eye; the ground (where the model has none) at ±0.00, or lower under a basement.
      const feet = { x: w.pos.x, y: w.pos.y, z: w.pos.z - EYE_HEIGHT + 0.3 };
      w.body = new Walker(world, feet, Math.min(0, feet.z - 0.3));
      w.body.drop();
      w.pos.set(w.body.feet.x, w.body.feet.y, w.body.feet.z + EYE_HEIGHT);
      return w.body;
    };
    const placeWalk = () => {
      if (!walk) return;
      const l = lookVector(walk.yaw, walk.pitch);
      const t = new THREE.Vector3(walk.pos.x + l.x, walk.pos.y + l.y, walk.pos.z + l.z);
      cam.position.copy(walk.pos);
      controls.target.copy(t);
      cam.lookAt(t);
      publish();
      invalidate.current();
    };
    const stepWalk = (now: number) => {
      if (!walk) return;
      const dt = Math.min(0.1, (now - walk.last) / 1000);
      walk.last = now;
      const body = useWalk.getState().fly ? null : bodyOf(walk);
      if (body) {
        const wish = walkWish(walk.yaw, walk.keys, walk.run);
        walk.acc = Math.min(walk.acc + dt, 0.1);
        while (walk.acc >= TICK) { body.step(TICK, wish, walk.jump); walk.jump = false; walk.acc -= TICK; }
        walk.pos.set(body.feet.x, body.feet.y, easeEye(walk.pos.z, body.feet.z + EYE_HEIGHT, dt, body.grounded));
      } else {
        const p = walkStep(walk.pos, walk.yaw, walk.keys, dt, walk.run);
        walk.pos.set(p.x, p.y, p.z);
      }
      placeWalk();
      // On while a key is held, or the body still falls, slows down or eases up a step.
      const settling = body != null && (!body.still || Math.abs(walk.pos.z - body.feet.z - EYE_HEIGHT) > 1e-3);
      walk.loop = walk.keys.size || settling ? requestAnimationFrame(stepWalk) : 0;
    };
    const kickWalk = () => { if (walk && !walk.loop) { walk.last = performance.now(); walk.loop = requestAnimationFrame(stepWalk); } };
    // Leaving a flight: the body falls from where the eye is.
    const unFly = useWalk.subscribe((st, prev) => {
      if (!walk || st.fly === prev.fly) return;
      if (!st.fly && walk.body) { walk.body.feet = { x: walk.pos.x, y: walk.pos.y, z: walk.pos.z - EYE_HEIGHT }; walk.body.vel = { x: 0, y: 0, z: 0 }; walk.body.grounded = false; }
      kickWalk();
    });
    let rebuild = 0;
    walkApi.current = {
      start: (w) => {
        cancelAnimationFrame(flight);
        // A walk into another room keeps the camera there was before the first.
        const back = walk ? walk.back : pose();
        const wasOrtho = walk ? walk.wasOrtho : cam === orthoCam;
        if (walk) cancelAnimationFrame(walk.loop);
        if (cam === orthoCam) api.setOrtho(false);
        controls.enabled = false;
        // A wider view inside a room, and nothing near the eye cut off.
        persp.near = 0.05;
        persp.fov = 65;
        persp.updateProjectionMatrix();
        walk = { pos: new THREE.Vector3(w.eye.x, w.eye.y, w.eye.z), yaw: w.yaw, pitch: clampPitch(w.pitch), back, wasOrtho, keys: new Set(), run: false, jump: false, loop: 0, last: 0, drag: null, body: null, stale: true, acc: 0 };
        bodyOf(walk);
        placeWalk();
      },
      // Rebuilt a moment after the last change (planes moved, caps come in after them), not on every one.
      changed: () => {
        clearTimeout(rebuild);
        rebuild = window.setTimeout(() => { if (walk) { walk.stale = true; kickWalk(); } }, 120);
      },
      stop: () => {
        if (!walk) return;
        cancelAnimationFrame(walk.loop);
        clearTimeout(rebuild);
        const { back, wasOrtho } = walk;
        walk = null;
        controls.enabled = true;
        persp.near = 0.1;
        persp.fov = baseFov;
        persp.updateProjectionMatrix();
        applyPose(back);
        if (wasOrtho) api.setOrtho(true);
        publish();
        invalidate.current();
      },
    };
    const onWalkDown = (e: PointerEvent) => {
      if (!walk || e.button !== 0) return;
      walk.drag = { x: e.clientX, y: e.clientY };
      renderer.domElement.setPointerCapture?.(e.pointerId);
    };
    const onWalkMove = (e: PointerEvent) => {
      if (!walk?.drag) return;
      walk.yaw -= (e.clientX - walk.drag.x) * 0.004;
      walk.pitch = clampPitch(walk.pitch - (e.clientY - walk.drag.y) * 0.004);
      walk.drag = { x: e.clientX, y: e.clientY };
      placeWalk();
    };
    const onWalkUp = () => { if (walk) walk.drag = null; };
    const onWalkWheel = (e: WheelEvent) => {
      if (!walk) return;
      e.preventDefault();
      const l = lookVector(walk.yaw, 0);
      const by = -Math.sign(e.deltaY) * (e.shiftKey ? 1.5 : 0.5);
      const body = useWalk.getState().fly ? null : bodyOf(walk);
      if (body) {
        body.shove({ x: l.x * by, y: l.y * by, z: 0 });
        walk.pos.set(body.feet.x, body.feet.y, walk.pos.z);
        kickWalk();
      } else {
        walk.pos.x += l.x * by;
        walk.pos.y += l.y * by;
      }
      placeWalk();
    };
    // Before the shortcuts (capture on the window): while walking, the letters walk instead of starting tools.
    const onWalkKey = (e: KeyboardEvent) => {
      if (!walk || e.ctrlKey || e.metaKey || (e.target as HTMLElement | null)?.closest?.('input, select, textarea, [role="dialog"]')) return;
      e.stopImmediatePropagation();
      e.preventDefault();
      if (e.type === 'keydown' && e.key === 'Escape') { exitWalk(); return; }
      walk.run = e.shiftKey;
      if (e.type === 'keydown' && e.code === 'KeyF' && !e.repeat) { toggleFly(); return; }
      if (e.code === 'Space') { if (e.type === 'keydown' && !e.repeat) { walk.jump = true; kickWalk(); } return; }
      if (!WALK_KEYS.has(e.code)) return;
      if (e.type === 'keyup') { walk.keys.delete(e.code); return; }
      walk.keys.add(e.code);
      kickWalk();
    };
    const onWalkBlur = () => walk?.keys.clear();
    renderer.domElement.addEventListener('pointerdown', onWalkDown);
    renderer.domElement.addEventListener('pointermove', onWalkMove);
    renderer.domElement.addEventListener('pointerup', onWalkUp);
    // A drag the system takes away (a touch turned into a scroll, a lost capture) must not stay hooked to the cursor.
    renderer.domElement.addEventListener('pointercancel', onWalkUp);
    renderer.domElement.addEventListener('lostpointercapture', onWalkUp);
    renderer.domElement.addEventListener('wheel', onWalkWheel, { passive: false });
    window.addEventListener('keydown', onWalkKey, true);
    window.addEventListener('keyup', onWalkKey, true);
    window.addEventListener('blur', onWalkBlur);

    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape' && !e.defaultPrevented) { if (!(e.target as HTMLElement)?.closest('input, select, textarea, [role="dialog"]')) setTool(null); } };
    renderer.domElement.addEventListener('pointerdown', onDown);
    renderer.domElement.addEventListener('pointerup', onUp);
    // A right-click that did not turn or move the view: the selection's menu (copy to storeys, move to storey).
    let rightAt: { x: number; y: number } | null = null;
    const onRightDown = (e: PointerEvent) => { if (e.button === 2) rightAt = { x: e.clientX, y: e.clientY }; };
    const onMenu = (e: MouseEvent) => {
      e.preventDefault();
      const still = rightAt && Math.hypot(e.clientX - rightAt.x, e.clientY - rightAt.y) < 5;
      rightAt = null;
      if (!still) return;
      // What is under the cursor is selected first when it is not already (as the plan's menu does for drafting).
      setMenuPick(null);
      if (!useUi.getState().tool) {
        const r = renderer.domElement.getBoundingClientRect();
        ray.setFromCamera(new THREE.Vector2(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1), cam);
        const hit = pickAt();
        const id = nodeOfHit(hit);
        // Where it landed, for an entry acting on the face there (Finish edges… on a floor's edge, forum topic 390).
        if (id && hit) { const f = faceHit(hit); setMenuPick({ id, point: f.point as [number, number, number], ...(f.normal ? { normal: f.normal as [number, number, number] } : {}) }); }
        const { selected } = useUi.getState();
        const { nodes, relations } = useSession.getState();
        if (id && pickable(nodes.get(id)) && takesPick(id, nodes) && !shownSelection(selected, nodes, relations).has(id)) pickByMods(id, modsOf(e), currentNavStyle(), clickAddsNow());
      }
      const ui = useUi.getState();
      // Near a point cloud's points (or a splat's centre): its own tools (G2 of docs/plan-gaussian-splats.md).
      const cloud = ui.tool ? null : cloudAt({ camera: camRef, canvas: host, scene }, e.clientX, e.clientY);
      const cloudItems = cloud ? [
        { label: 'Calibrate scale…', onSelect: () => startCalibrate(cloud) },
        { label: 'Crop point cloud…', onSelect: () => openCrop(cloud) },
      ] : [];
      openContextOrQuad(e.clientX, e.clientY, [...cloudItems, ...selectionItems(), ...temporaryItems(), ...viewSheetItems(ui.view === '3d' ? ui.view3dId ?? '3d' : null, useSession.getState().nodes)]);
    };
    renderer.domElement.addEventListener('pointerdown', onRightDown);
    renderer.domElement.addEventListener('contextmenu', onMenu);

    // Direct Right-Click + WASD 3D fly-panning (docs/plan-ux-game-like.md, P7): Unreal/Twinmotion style without entering Walk mode.
    let rmbHeld = false;
    const flyKeys = new Set<string>();
    let flyRaf = 0;
    let flyLast = 0;
    const flyTick = (now: number) => {
      flyRaf = 0;
      if (!rmbHeld || !flyKeys.size || walk) return;
      const dt = Math.min(0.05, Math.max(0.004, (now - flyLast) / 1000));
      flyLast = now;
      const pose = ownCamera.getState();
      const wish = walkWish(pose.azimuth, flyKeys, flyKeys.has('ShiftLeft') || flyKeys.has('ShiftRight'));
      const speed = Math.max(2, pose.distance * 0.45);
      const scale = speed / 1.4;
      const dx = wish.x * scale * dt, dy = wish.y * scale * dt, dz = wish.z * scale * dt;
      cam.position.set(cam.position.x + dx, cam.position.y + dy, cam.position.z + dz);
      controls.target.set(controls.target.x + dx, controls.target.y + dy, controls.target.z + dz);
      controls.update();
      invalidate.current();
      flyRaf = requestAnimationFrame(flyTick);
    };
    const onRmbDown = (e: PointerEvent) => { if (e.button === 2 && !walk && usePrefs.getState().precisionTools) { rmbHeld = true; rightAt = { x: e.clientX, y: e.clientY }; } };
    const onRmbUp = (e: PointerEvent) => { if (e.button === 2) { rmbHeld = false; flyKeys.clear(); cancelAnimationFrame(flyRaf); flyRaf = 0; } };
    const onFlyKey = (e: KeyboardEvent) => {
      if (!rmbHeld || walk || e.ctrlKey || e.metaKey || (e.target as HTMLElement | null)?.closest?.('input, select, textarea, [role="dialog"]')) return;
      if (!WALK_KEYS.has(e.code) && e.code !== 'ShiftLeft' && e.code !== 'ShiftRight') return;
      e.preventDefault();
      e.stopImmediatePropagation();
      if (e.type === 'keyup') { flyKeys.delete(e.code); return; }
      flyKeys.add(e.code);
      if (!flyRaf) { flyLast = performance.now(); flyRaf = requestAnimationFrame(flyTick); }
    };
    renderer.domElement.addEventListener('pointerdown', onRmbDown);
    window.addEventListener('pointerup', onRmbUp);
    window.addEventListener('keydown', onFlyKey, true);
    window.addEventListener('keyup', onFlyKey, true);

    // Selecting by a region (select3d.ts): with Select region on, a left drag draws it (Space: a lasso);
    // the right button turns the view, the middle one moves it.
    const buttons = () => {
      const on = useRegion3d.getState().on || useZoomArea.getState().on;
      controls.mouseButtons = on
        ? { LEFT: -1 as THREE.MOUSE, MIDDLE: THREE.MOUSE.PAN, RIGHT: THREE.MOUSE.ROTATE }
        : { LEFT: THREE.MOUSE.ROTATE, MIDDLE: THREE.MOUSE.DOLLY, RIGHT: THREE.MOUSE.PAN };
    };
    buttons();
    const unregion = useRegion3d.subscribe(buttons);
    const unzoomArea = useZoomArea.subscribe((z, before) => { if (z.on !== before.on) buttons(); });
    // The style changed: the controls' own buttons again, and the wheel's direction where the controls zoom.
    const styled = () => { buttons(); controls.zoomSpeed = currentNavStyle().wheel.invert ? -1 : 1; };
    styled();
    const unstyle = usePrefs.subscribe((p, before) => { if (p.navStyle !== before.navStyle) styled(); });
    const local = (e: MouseEvent) => { const r = renderer.domElement.getBoundingClientRect(); return { x: e.clientX - r.left, y: e.clientY - r.top }; };
    let regionFrom: { x: number; y: number } | null = null;
    /** What a region takes: elements by their edges on the screen (their box when they have none), instances by their placed box. */
    const regionSelect = (d: SelectDrag): string[] => {
      const w = renderer.domElement.clientWidth, h = renderer.domElement.clientHeight;
      cam.updateMatrixWorld();
      const v = new THREE.Vector3();
      const project: Project = (x, y, z) => {
        v.set(x, y, z).applyMatrix4(cam.matrixWorldInverse);
        if (cam === persp && v.z > -persp.near) return null;
        v.applyMatrix4(cam.projectionMatrix);
        return { x: ((v.x + 1) / 2) * w, y: ((1 - v.y) / 2) * h };
      };
      const test = regionTestOf(d, (x, y) => ({ x, y }));
      const win = isWindow(d);
      const nodes = useSession.getState().nodes;
      const looks = useLooks.getState().looks;
      const planes = renderer.clippingPlanes ?? [];
      const ids: string[] = [];
      for (const [id, { item, object }] of items.current) {
        // Only what the view shows (decision 498): not hidden, not wholly cut away by a section box or a cut.
        if (!object.visible || !pickable(nodes.get(id)) || clipped(item, planes)) continue;
        const segs: Seg[] = [];
        let behind = false;
        const add = (flat: ArrayLike<number>) => { if (projectSegments(flat, project, segs).behind) behind = true; };
        add(item.edges);
        for (const p of item.parts ?? []) add(p.edges);
        // A copy's edges, its mesh's placed (decision 2407).
        const copy = isCopy(item) ? copyOf(item) : null;
        if (copy) for (const p of copy.parts) add(placedPoints(p.edges, copy.matrix));
        // Lines with no body: a drafted shape shown in 3D (forum topic 362, decision 1082).
        if (item.lines) add(item.lines);
        if (!segs.length && !behind) {
          const all = [item.positions, ...(item.parts ?? []).map((p) => p.positions)].flatMap((a) => Array.from(a));
          const b = boxOf(all);
          if (b) add(boxEdges(b));
        }
        if (takes(test, win, { segs, behind })) ids.push(id);
      }
      for (const { item } of layer.placed()) {
        const id = item.nodeId;
        const mesh = useSession.getState().meshes.get(item.instance!.mesh);
        if (!mesh || looks[id]?.hidden || !pickable(nodes.get(id))) continue;
        const m = item.instance!.matrix;
        if (planes.length && clippedAway(placedBox(mesh.box, m), planes)) continue;
        const seen = projectSegments(boxEdges(mesh.box, (x, y, z) => place(m, x, y, z)), project);
        if (takes(test, win, seen)) ids.push(id);
      }
      // The grid's axes, each on its own (grid#tag), as a plan's region takes them (decision 1082).
      for (const c of scene.current?.getObjectByName('grid-axes')?.children ?? []) {
        const seg = c.userData?.seg as { a: Vec3; b: Vec3 } | undefined, axis = c.userData?.gridAxis as string | undefined;
        if (!seg || !axis || !pickable(nodes.get(axis.slice(0, axis.indexOf('#'))))) continue;
        if (takes(test, win, projectSegments([seg.a.x, seg.a.y, seg.a.z, seg.b.x, seg.b.y, seg.b.z], project))) ids.push(axis);
      }
      return pickRegion(ids);
    };
    const onRegionDown = (e: PointerEvent) => {
      if (e.button !== 0 || useUi.getState().tool || faceTypes.current) return;
      // Select region (SR) on, or this press is the navigation style's region (a left drag in most, Alt + left drag in Lapin's).
      if (!useRegion3d.getState().on && dragAction(currentNavStyle(), e.button, modsOf(e)) !== 'region') return;
      regionFrom = local(e);
      renderer.domElement.setPointerCapture(e.pointerId);
    };
    const onRegionMove = (e: PointerEvent) => {
      if (!regionFrom) return;
      const p = local(e);
      const d = useRegion3d.getState().drag;
      if (!d && Math.hypot(p.x - regionFrom.x, p.y - regionFrom.y) < 4) return;
      const forced = currentNavStyle().region;
      useRegion3d.setState({ drag: d ? dragTo(d, p) : { a: regionFrom, b: p, mode: forced === 'direction' ? undefined : forced } });
    };
    const onRegionUp = (e: PointerEvent) => {
      const d = useRegion3d.getState().drag;
      regionFrom = null;
      if (!d) return;
      useRegion3d.setState({ drag: null });
      const ids = regionSelect(d);
      // How it joins the selection is the style's (Lapin: Shift adds; Revit: Ctrl adds, Shift removes).
      const next = regionSelection(useUi.getState().selected, ids, regionMode(currentNavStyle(), modsOf(e)));
      useUi.setState({ selected: next, selection: next[next.length - 1] ?? null });
    };
    /** A region the system took away (cancel, lost capture) is dropped, not selected. */
    const onRegionCancel = () => { regionFrom = null; if (useRegion3d.getState().drag) useRegion3d.setState({ drag: null }); };
    const onRegionKey = (e: KeyboardEvent) => {
      if (e.key !== ' ' || e.repeat || !useRegion3d.getState().drag) return;
      e.preventDefault();
      e.stopPropagation();
      useRegion3d.setState((st) => ({ drag: st.drag ? toggleLasso(st.drag) : null }));
    };
    renderer.domElement.addEventListener('pointerdown', onRegionDown);
    renderer.domElement.addEventListener('pointermove', onRegionMove);
    renderer.domElement.addEventListener('pointerup', onRegionUp);
    renderer.domElement.addEventListener('pointercancel', onRegionCancel);
    renderer.domElement.addEventListener('lostpointercapture', onRegionCancel);
    window.addEventListener('keydown', onRegionKey, true);

    // Zoom to area (zoomArea.ts, forum topic 391): ZOOM / ZW / View → Zoom region in 3D. A box dragged over the screen, or two clicks for its
    // corners; the camera then goes to what is under it. Taken on the window before the controls and the click-select see the press; only the
    // 2D rubber band moves while it is drawn, the model is asked once, on the confirming release. Esc leaves it.
    let areaPress: { x: number; y: number } | null = null;
    const areaDown = (e: PointerEvent) => {
      if (!useZoomArea.getState().on || e.target !== renderer.domElement || e.button !== 0) return;
      e.preventDefault();
      e.stopPropagation();
      areaPress = local(e);
      try { renderer.domElement.setPointerCapture(e.pointerId); } catch { /* the press is still followed on the window */ }
    };
    const areaMove = (e: PointerEvent) => {
      const z = useZoomArea.getState();
      if (!z.on || (!areaPress && !z.a)) return;
      const p = local(e);
      if (areaPress && !z.a) {
        if (Math.hypot(p.x - areaPress.x, p.y - areaPress.y) < ZOOM_AREA_CLICK) return;
        useZoomArea.setState({ a: areaPress, b: p });
      } else useZoomArea.setState({ b: p });
      e.stopPropagation();
    };
    const areaGo = (a: { x: number; y: number }, b: { x: number; y: number }) => {
      stopZoomArea();
      const r = renderer.domElement.getBoundingClientRect();
      const rect = ndcRect(a, b, r.width, r.height);
      if (!rect) return;
      ray.setFromCamera(new THREE.Vector2((rect.x0 + rect.x1) / 2, (rect.y0 + rect.y1) / 2), cam);
      const hit = pickAt()?.point ?? null;
      keepPose();
      const goal = zoomToArea(
        { position: cam.position.clone(), target: controls.target.clone(), fov: (persp.fov * Math.PI) / 180, aspect: persp.aspect, ortho: cam === orthoCam, zoom: cam === orthoCam ? orthoCam.zoom : 1 },
        rect, hit ? { x: hit.x, y: hit.y, z: hit.z } : null,
      );
      flyTo(poseOf(goal.position, goal.target), true);
    };
    const areaUp = (e: PointerEvent) => {
      const z = useZoomArea.getState();
      if (!z.on || !areaPress) return;
      e.preventDefault();
      e.stopPropagation();
      const p = local(e);
      areaPress = null;
      // A box (dragged, or the second corner clicked) goes; the first click only sets a corner.
      if (z.a) areaGo(z.a, p);
      else useZoomArea.setState({ a: p, b: p });
    };
    const areaCancel = () => { areaPress = null; };
    const areaKey = (e: KeyboardEvent) => {
      if (e.key !== 'Escape' || !useZoomArea.getState().on) return;
      e.preventDefault();
      e.stopPropagation();
      stopZoomArea();
    };
    window.addEventListener('pointerdown', areaDown, true);
    window.addEventListener('pointermove', areaMove, true);
    window.addEventListener('pointerup', areaUp, true);
    window.addEventListener('pointercancel', areaCancel, true);
    window.addEventListener('keydown', areaKey, true);
    window.addEventListener('keydown', onKey);
    return () => {
      unsunlight();
      unskyscene();
      unhd();
      disableHd();
      unprofile(); unhidden();
      unfit();
      unmemory();
      unlook();
      unlive();
      unlights();
      unrender();
      unrenderSettings();
      stillCancel = true;
      tracer?.dispose();
      disposeOwned(tracerScene);
      traceMaterials.dispose();
      plainGround.dispose();
      if (useRenderApi.getState().api === renderApi) useRenderApi.setState({ api: null });
      traceDirty.current = () => undefined;
      repaintTrace.current = () => undefined;
      torn = true;
      clearTimeout(lightTimer);
      rig.dispose();
      clearTimeout(probeTimer);
      probesDirty.current = () => undefined;
      probes.dispose();
      roomLight.dispose();
      useLightBudget.setState({ total: 0, drawn: 0, shadowed: 0 });
      realism.dispose();
      cancelAnimationFrame(frame);
      clearTimeout(trailing);
      cancelAnimationFrame(flight);
      cancelAnimationFrame(flyRaf);
      renderer.domElement.removeEventListener('pointerdown', onRmbDown);
      window.removeEventListener('pointerup', onRmbUp);
      window.removeEventListener('keydown', onFlyKey, true);
      window.removeEventListener('keyup', onFlyKey, true);
      unkeep();
      if (useCamera.getState().api === api) useCamera.setState({ api: null });
      ownCamera.setState({ api: null });
      unlisten();
      invalidate.current = () => undefined;
      ro.disconnect();
      dpr?.removeEventListener('change', onDensity);
      window.clearTimeout(restoreTimer);
      unDynRes();
      unMovingFx();
      cameraNews.cancel();
      controls.dispose();
      renderer.domElement.removeEventListener('pointerdown', onDown);
      renderer.domElement.removeEventListener('pointerup', onUp);
      renderer.domElement.removeEventListener('pointerdown', onRightDown);
      renderer.domElement.removeEventListener('contextmenu', onMenu);
      renderer.domElement.removeEventListener('dblclick', onDouble);
      el.removeEventListener('wheel', onNavWheel, { capture: true });
      unSpace();
      nav3d.current = null;
      cancelAnimationFrame(space.loop);
      el.removeEventListener('pointerdown', onNavDown, true);
      el.removeEventListener('pointerdown', onStyleDown, true);
      el.removeEventListener('pointerdown', onSpeedDown, true);
      window.removeEventListener('pointerup', onStyleUp, true);
      window.removeEventListener('pointercancel', onStyleUp, true);
      window.removeEventListener('pointermove', onNavMove, true);
      window.removeEventListener('pointerup', onNavUp, true);
      window.removeEventListener('pointercancel', onNavUp, true);
      renderer.domElement.removeEventListener('pointerdown', onRegionDown);
      renderer.domElement.removeEventListener('pointermove', onRegionMove);
      renderer.domElement.removeEventListener('pointerup', onRegionUp);
      renderer.domElement.removeEventListener('pointercancel', onRegionCancel);
      renderer.domElement.removeEventListener('lostpointercapture', onRegionCancel);
      window.removeEventListener('keydown', onRegionKey, true);
      unregion();
      unzoomArea();
      stopZoomArea();
      window.removeEventListener('pointerdown', areaDown, true);
      window.removeEventListener('pointermove', areaMove, true);
      window.removeEventListener('pointerup', areaUp, true);
      window.removeEventListener('pointercancel', areaCancel, true);
      window.removeEventListener('keydown', areaKey, true);
      unstyle();
      renderer.domElement.removeEventListener('pointermove', onMove);
      renderer.domElement.removeEventListener('pointerleave', onLeave);
      setCycleSource(null, CYCLE_3D);
      cancelAnimationFrame(hoverFrame);
      faceAsk = -1;
      clearFace.current = () => undefined;
      window.removeEventListener('keydown', onKey);
      if (walk) cancelAnimationFrame(walk.loop);
      clearTimeout(rebuild);
      unFly();
      useClip3d.setState({ planes: [] });
      walkApi.current = { start: () => undefined, stop: () => undefined, changed: () => undefined };
      renderer.domElement.removeEventListener('pointerdown', onWalkDown);
      renderer.domElement.removeEventListener('pointermove', onWalkMove);
      renderer.domElement.removeEventListener('pointerup', onWalkUp);
      renderer.domElement.removeEventListener('pointercancel', onWalkUp);
      renderer.domElement.removeEventListener('lostpointercapture', onWalkUp);
      renderer.domElement.removeEventListener('wheel', onWalkWheel);
      renderer.domElement.removeEventListener('wheel', clampWheel, { capture: true });
      window.removeEventListener('keydown', onWalkKey, true);
      window.removeEventListener('keyup', onWalkKey, true);
      window.removeEventListener('blur', onWalkBlur);
      clouds.dispose();
      cloudLayer.current = null;
      linked.dispose();
      linkedLayer.current = null;
      splats.dispose();
      splatLayer.current = null;
      // The elements, the lights, the ground grid and the grid's axes.
      shadowOnly.dispose();
      meadow.dispose();
      s.onBeforeRender = () => undefined;
      cascSun.dispose();
      dispose(s);
      s.clear();
      live.clear();
      layer.batches.clear();
      layer.known.clear();
      instances.current = null;
      mergedLayer.dispose();
      merged.current = null;
      veg.dispose();
      vegetation.current = null;
      scene.current = null;
      rendererRef.current = null;
      setViewportGl(null);
      setViewport3dStats(null);
      unPerf();
      setPerfSource(null);
      perfGpu?.dispose();
      renderer.domElement.removeEventListener('webglcontextlost', onLost);
      renderer.domElement.removeEventListener('webglcontextrestored', onRestored);
      el.removeChild(renderer.domElement);
      release(renderer);
    };
  }, []);

  // The view clears to the theme's paper or graphite; the grid lies on the active storey, shown or hidden by View → Grid (F7) as in plans.
  const theme = useViewTheme();
  const profileNow = useRenderProfile((st) => st.profile);
  const visualStyleNow = useUi((st) => st.visualStyle);
  const gridShown = useDisplay((st) => st.grid);
  const elevation = elevationRef.current;
  const gridFixed = usePrefs((st) => (st.gridMode === 'fixed' ? st.gridStep : 0));
  const ucs3d = useLocation((st) => st.loc.ucs ? `${st.loc.ucs.x},${st.loc.ucs.y},${st.loc.ucs.angle}` : '');
  useEffect(() => {
    rendererRef.current?.setClearColor(visualStyleNow === 'hidden' ? HIDDEN_LINE_BACKGROUND : profileNow === 'diagram' ? DIAGRAM_BACKGROUND : CLEAR[theme]);
    const s = scene.current;
    const old = s?.getObjectByName('ground-grid');
    if (!s) return;
    if (old) { s.remove(old); dispose(old); }
    const u = ucsOf(useLocation.getState().loc);
    const grid = groundGrid(theme, elevation, gridFixed || 1, u ? { x: u.origin.x, y: u.origin.y, angle: u.angle } : null);
    grid.visible = gridShown;
    s.add(grid);
    invalidate.current();
  }, [theme, profileNow, visualStyleNow, elevation, gridShown, gridFixed, ucs3d]);

  // The grid's axes, on the lowest storey: dash-dot lines with their labels at both ends.
  // Keyed on the grids and the lowest storey only, not on every diff.
  const grids = useSession(useShallow((st) => gridsOf(st.nodes)));
  const gridHidden = useLooks(useShallow((st) => grids.map((g) => !!st.looks[g.id]?.hidden)));
  const lowest = useSession((st) => gridBase(st.nodes));
  // Forum topic 663: on the working storey's level when asked, and the bubbles' look (gridAxes3d.ts).
  const axesAtStorey = useGridAxes3d((st) => st.atStorey), bubbleStyle = useGridAxes3d((st) => st.bubble);
  const base = axesLevel(axesAtStorey, lowest, storey ? elevation : null);
  useEffect(() => {
    const s = scene.current;
    if (!s) return;
    const old = s.getObjectByName('grid-axes');
    if (old) { s.remove(old); dispose(old); }
    const group = new THREE.Group();
    group.name = 'grid-axes';
    for (let i = 0; i < grids.length; i++) {
      if (gridHidden[i]) continue;
      const g = grids[i];
      for (const ax of (g.props.axes as { tag: string; a: number[]; b: number[] }[] | undefined) ?? []) {
        const geo = new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(ax.a[0], ax.a[1], base + 0.01), new THREE.Vector3(ax.b[0], ax.b[1], base + 0.01)]);
        const line = new THREE.Line(geo, new THREE.LineDashedMaterial({ color: 0x8a5a44, dashSize: 0.6, gapSize: 0.25 }));
        line.computeLineDistances();
        underlayLines(line);
        // The axis by its id (grid#tag) and its line on the level: selected by a region, carried by a move, snapped to (decisions 1081, 1082).
        const axisId = `${g.id}#${ax.tag}`;
        line.userData = { gridAxis: axisId, seg: { a: { x: ax.a[0], y: ax.a[1], z: base }, b: { x: ax.b[0], y: ax.b[1], z: base } } };
        group.add(line);
        for (const end of [ax.a, ax.b]) {
          const cv = document.createElement('canvas');
          cv.width = cv.height = 64;
          drawBubble(cv.getContext('2d')!, ax.tag, bubbleStyle);
          const sprite = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(cv), depthTest: false }));
          sprite.position.set(end[0], end[1], base + 0.3);
          sprite.scale.set(0.7, 0.7, 1);
          // Drawn after the blended things of render order 0 (it tests no depth, so it reads over them): sorted among the glass
          // by depth it kept the glass merged in drawing order off, every pane drawn on its own (forum topic 391, decision 2271).
          sprite.renderOrder = 1;
          sprite.userData = { gridAxis: axisId };
          group.add(sprite);
        }
      }
    }
    s.add(group);
    invalidate.current();
  }, [grids, gridHidden, base, bubbleStyle]);

  // Keep the scene in step with the engine's render items (rebuild only what changed).
  const render = useSession((st) => st.render);
  const lightBudget = useLightBudget();
  const renderMode = useRenderMode();
  const texturesFetching = useTextureFetch((st) => st.fetching);
  const renderProfile = useRenderProfile((st) => st.profile);
  const diagram = useDiagramSettings();
  // Whether the project shows photographed textures (forum topic 660, decision 5083).
  const photos = useSession((st) => photoTexturesOn(st.nodes));
  const lastPhotos = useRef<boolean | undefined>(undefined);
  const meshes = useSession((st) => st.meshes);

  // The reference planes (docs/plan-studio-thick.md): a translucent quad each, as large as the model on it, with its name;
  // the selected ones and the one under the cursor stronger; the one being dragged drawn where it is going. View → Reference planes hides them.
  const planesKeyNow = useSession((st) => refPlanesKey(st.nodes));
  const refPlanesShown = useUi((st) => st.refPlanes);
  const selectedNow = useUi((st) => st.selected);
  const planeDrag = useRefPlaneDrag();
  useEffect(() => {
    const s = scene.current;
    if (!s) return;
    const old = s.getObjectByName('ref-planes');
    if (old) { s.remove(old); dispose(old); }
    const planes = refPlanesOf(useSession.getState().nodes).map((p) => p.id === planeDrag.id ? { ...p, origin: planePoint(p, 0, 0, planeDrag.along) } : p);
    if (planes.length > 0) {
      const group = refPlanesGroup(planes, modelBounds(render.values(), 0.5, 0, meshes), new Set(selectedNow), planeHover);
      group.visible = refPlanesShown;
      s.add(group);
    }
    invalidate.current();
  }, [planesKeyNow, render, meshes, selectedNow, planeHover, refPlanesShown, planeDrag]);
  // The reinforcement as tubes (docs/plan-rebar.md, decision 221), while View → Bars in 3D is on.
  useRebar3d(scene, invalidate);
  // The openings' voids, translucent, while View → Opening voids is on (decision 289).
  useVoids3d(scene, invalidate);
  // A saved 3D view opened: its camera (where it looks from, perspective or orthographic).
  const view3dId = usePaneField('view3dId');
  keyRef.current = key3d(view3dId);
  // The view's camera as the project keeps it (a saved view's whole, {3D}'s lens alone; decision 5040): a change while the view is
  // in front (Properties, a camera's grips in a plan beside it, an undo) moves the 3D view, only the part that changed (a new field
  // of view keeps the orbit).
  const storedCamera = useSession((st) => JSON.stringify((view3dId && view3dId !== '3d' ? st.nodes.get(view3dId)?.props.camera : view3dProps(st.nodes, '3d')?.camera) ?? null));
  const lastCamera = useRef<{ view: string | null; camera: string } | null>(null);
  // What the session kept for this view before the viewport came (read at its first render): once mounted, the viewport's own
  // first frames are remembered too, and would pass for a kept camera before the stored one is applied.
  const keptOnMount = useRef<ReturnType<typeof recall3d> | null>(null);
  if (lastCamera.current === null && keptOnMount.current === null) keptOnMount.current = recall3d(key3d(view3dId)) ?? {};
  // The camera's api comes once the view is set up (it may be after this effect first runs): the stored camera waits for it.
  const cameraApi = useStore(ownCamera, (c) => c.api);
  useEffect(() => {
    const api = cameraApi;
    if (!api) return;
    const before = lastCamera.current;
    lastCamera.current = { view: view3dId ?? null, camera: storedCamera };
    const cam = JSON.parse(storedCamera) as StoredCamera | null;
    if (before && before.view === (view3dId ?? null)) {
      if (before.camera === storedCamera || !cam) return;
      const was = JSON.parse(before.camera) as StoredCamera | null;
      if (lensKey(was) !== lensKey(cam)) { api.setFov?.(cam.fov ?? DEFAULT_FOV); api.setOrtho(Boolean(cam.ortho)); api.setTwoPoint?.(Boolean(cam.twoPoint)); }
      const pose = poseOfStored(cam);
      if (pose && poseKey(was) !== poseKey(cam)) api.orbitTo(pose, false);
      return;
    }
    // Opened: its field of view; then what this view had in this session (the viewport was away, or another 3D view was in front) before the saved camera.
    api.setFov?.(cam?.fov ?? DEFAULT_FOV);
    const k = before ? recall3d(key3d(view3dId)) : keptOnMount.current ?? undefined;
    if (k?.pose && view3dId) { api.setOrtho(Boolean(k.ortho)); api.setTwoPoint?.(Boolean(k.twoPoint)); api.orbitTo(k.pose, false); return; }
    if (!view3dId || view3dId === '3d') { if (cam && !k?.pose) { api.setOrtho(Boolean(cam.ortho)); api.setTwoPoint?.(Boolean(cam.twoPoint)); } return; }
    const pose = poseOfStored(cam);
    if (!cam || !pose) return;
    api.setOrtho(Boolean(cam.ortho));
    api.setTwoPoint?.(Boolean(cam.twoPoint));
    api.orbitTo(pose, false);
  }, [view3dId, storedCamera, cameraApi]);

  // A saved 3D view's section box: shown when the view opens, and again when an undo brings it back; {3D} starts without one.
  const keptBox = useSession((st) => (view3dId && view3dId !== '3d' ? JSON.stringify(st.nodes.get(view3dId)?.props.sectionBox ?? null) : 'none'));
  useEffect(() => {
    // {3D}'s box is the session's (viewState3d.ts): it comes back with the tab, instead of starting without one each time.
    const changed = changed3d(key3d(view3dId));
    if (keptBox === 'none') { if (changed) useSectionBox.setState({ box: recall3d('3d')?.box ?? null }); return; }
    const kept = JSON.parse(keptBox) as SectionBox | null;
    if (JSON.stringify(useSectionBox.getState().box) !== keptBox) useSectionBox.setState({ box: kept });
  }, [view3dId, keptBox]);

  const selected = useUi((st) => st.selected);
  // What the modules draw with it (a task's elements) moves with its own version.
  const expansion = useExpansion((st) => st.version);
  const regionOn = useRegion3d((st) => st.on);
  const regionDrag = useRegion3d((st) => st.drag);
  const zoomAreaOn = useZoomArea((st) => st.on);
  const zoomAreaBox = useZoomArea((st) => (st.a && st.b ? { a: st.a, b: st.b } : null));
  const hiding = useTemporary(temporaryOn);
  const walkStart = useWalk((st) => st.start);
  const walking = walkStart != null;
  const flying = useWalk((st) => st.fly);
  const looks = useLooks((st) => st.looks);
  const visualStyle = useUi((st) => st.visualStyle);
  const cuttersShown = useUi((st) => st.cutters);
  const drafts3d = useDisplay((st) => st.drafts3d);
  const fog = useUi((st) => st.fog);
  // The layers this 3D view shows (its style's or its own): the parts the others are drawn without, picked through, walked through.
  const layers = useSession((st) => layers3dOf(st.nodes, view3dId).mode);
  // At LOD 400 members draw their real section (decision 415), in the maquette style plants their maquette bodies (decision 818),
  // fetched then: everyone else's meshes stay as they are.
  const fineBodies = useFineBodies(view3dId, render, useSession((st) => st.nodes));
  // The realistic view's detailed vegetation (vegetation.ts): on in the realistic profile when the viewer keeps it, never
  // in the vegetation's maquette style (decision 818), which draws its own bodies.
  const vegChoice = useLiveLight((st) => st.vegetation);
  const vegOn = detailedVegetation(renderProfile, { vegetation: vegChoice }) && !fineBodies.maquette;
  /** Moves when plants came in, so their plantings' bodies are hidden under them. */
  const [vegVersion, setVegVersion] = useState(0);
  useEffect(() => {
    const veg = vegetation.current;
    if (!veg) return;
    veg.group.visible = vegOn && visualStyle !== 'wireframe';
    invalidate.current();
    if (!vegOn) return;
    const nodesNow = useSession.getState().nodes;
    const planting = (it: RenderItem | undefined) => !!it && !it.instance && (isPlanting(it.type) || isPlanting(nodesNow.get(it.nodeId)?.type));
    for (const id of [...veg.nodes()]) if (!planting(render.get(id))) veg.remove(id);
    const todo = [...render.values()].filter((it) => planting(it) && !vegAsked.current.has(it));
    if (!todo.length) return;
    let stale = false;
    // A moment after the last change; a changed planting comes back as a new render item, so only it is asked again. Each
    // source of plants (plantSources.ts: the plantings', an extension's) is asked for its own elements.
    const bySource = new Map<string, RenderItem[]>();
    for (const t of todo) {
      const q = (plantSourceOf(t.type) ?? plantSourceOf(nodesNow.get(t.nodeId)?.type))?.query;
      if (!q) continue;
      const list = bySource.get(q);
      if (list) list.push(t); else bySource.set(q, [t]);
    }
    const timer = setTimeout(() => {
      for (const [q, items] of bySource) {
        void query<{ items: PlantingPlants[] }>(q, { ids: items.map((t) => t.nodeId) }).then((r) => {
          if (stale || !r) return;
          const got = new Set<string>();
          for (const it of r.items ?? []) { veg.set(it.id, plantsOf(it)); got.add(it.id); }
          for (const t of items) { vegAsked.current.add(t); if (!got.has(t.nodeId)) veg.remove(t.nodeId); }
          setVegVersion((v) => v + 1);
          invalidate.current();
        });
      }
    }, 60);
    return () => { stale = true; clearTimeout(timer); };
  }, [render, vegOn, visualStyle]);
  // Fog: the model fades into the background with distance (a display rule for linked context, big sites).
  useEffect(() => { const s = scene.current; if (s) s.fog = fog ? new THREE.FogExp2(CLEAR[theme], 0.012) : null; }, [fog, theme]);
  /** What the last full pass drew with (the effect below): a change of the selection alone is drawn from it. */
  const lastStyle = useRef<{ deps: unknown[]; shown: Set<string>; selected: readonly string[]; seen: Record<string, Look | undefined> } | null>(null);
  useEffect(() => {
    const s = scene.current;
    if (!s) return;
    const live = items.current;
    const deps: unknown[] = [render, meshes, layers, expansion, looks, visualStyle, walking, capsShown, drafts3d, fineBodies.on, fineBodies.version, selColour, renderProfile, diagram, vegOn, vegVersion, photos];
    // The project's photographed textures turned on or off (decision 5083): every element's faces made again.
    if (lastPhotos.current !== photos) {
      if (lastPhotos.current !== undefined) {
        for (const entry of live.values()) { s.remove(entry.object); dispose(entry.object); }
        live.clear();
        instances.current?.remake();
      }
      lastPhotos.current = photos;
    }
    const last = lastStyle.current;
    // The selection changed and nothing else (docs/plan-performance.md, S1.8): only the elements it took or let go lit again, their
    // looks, styles and visibility as the last pass left them (a highlight is the emissive, a look the colour and opacity: apart).
    // Not under X-ray, where every element's look depends on the selection.
    if (last && visualStyle !== 'xray' && deps.every((d, i) => Object.is(d, last.deps[i]))) {
      const shown = shownSelection(selected);
      const changed = new Set<string>();
      for (const id of shown) if (!last.shown.has(id)) changed.add(id);
      for (const id of last.shown) if (!shown.has(id)) changed.add(id);
      for (const id of changed) {
        const object = live.get(id)?.object;
        if (object) highlight(object, shown.has(id));
        const cap = caps.current.get(id);
        if (cap) highlight(cap, shown.has(id));
      }
      // A part selected on its own: its owner lit again as a whole, then the parts selected now.
      const owners = new Set<string>();
      for (const id of [...last.selected, ...selected]) { const hash = id.indexOf('#'); if (hash > 0) owners.add(id.slice(0, hash)); }
      for (const ownerId of owners) {
        const owner = live.get(ownerId);
        if (!owner) continue;
        highlight(owner.object, shown.has(ownerId));
        for (const id of selected) {
          if (!id.startsWith(`${ownerId}#`)) continue;
          const tag = id.slice(ownerId.length + 1);
          owner.object.traverse((c) => { if (typeof c.userData.part === 'string' && partSelected(c.userData.part as string, tag)) highlight(c, true); });
        }
      }
      vegetation.current?.restyle([...live].filter(([id, e]) => vegetation.current?.has(id) && !e.object.visible).map(([id]) => id), [...shown], selectionColour());
      instances.current?.restyle(last.seen, [...shown], visualStyle, layers);
      lastStyle.current = { ...last, shown, selected };
      traceDirty.current();
      invalidate.current();
      return;
    }
    // An element's item as the view draws it: a copy of a shared mesh (decision 2407) as copies3d keeps it (a reference too few
    // share to be pooled among them: engine/instances.ts POOL_FROM), else its own in the layers mode and level of development.
    const liveItem = (whole: RenderItem): RenderItem | null => (drawnAsCopy(whole, render) ? copyShown(whole, meshes, layers) : shownIn(fineShown(whole, fineBodies.on), layers));
    for (const [id, entry] of live) {
      const now = render.get(id);
      if (now && !pooled(now, render) && liveItem(now) === entry.item) continue;
      s.remove(entry.object);
      dispose(entry.object);
      live.delete(id);
    }
    for (const [id, whole] of render) {
      if (live.has(id) || pooled(whole, render)) continue;
      const item = liveItem(whole);
      if (!item) continue;
      const object = meshOf(item);
      s.add(object);
      live.set(id, { item, object });
    }
    // The meshes gone: the geometries their copies shared let go.
    for (const [mid, m] of copyMeshes.current) if (meshes.get(mid) !== m) { releaseMesh(m); copyMeshes.current.delete(mid); }
    for (const { item } of live.values()) {
      const c = isCopy(item) ? copyOf(item) : null;
      if (c) copyMeshes.current.set(c.mesh.id, c.mesh);
      // The meshes parts sent as references draw (decision 3473): their geometries let go too once the mesh goes.
      for (const p of item.parts ?? []) { const m = p.of ? meshes.get(p.of.mesh) : undefined; if (m) copyMeshes.current.set(m.id, m); }
    }
    // What the selection draws highlighted: a group's members with it.
    const shown = shownSelection(selected);
    for (const [id, object] of caps.current) {
      highlight(object, shown.has(id));
      look(object, looks[id]);
      object.visible = object.visible && visualStyle !== 'wireframe' && !(walking && live.get(id)?.item.type === 'IfcSpace');
    }
    // X-ray: every element but the selection see-through, over its own look.
    // The diagram display: its colours under the elements' own looks, then X-ray over them.
    const nodesNow = useSession.getState().nodes;
    const coloured = renderProfile === 'diagram' ? diagramLooks(looks, [...render.values()].map((r) => { const p = nodesNow.get(r.nodeId)?.props; return { id: r.nodeId, type: r.type, predefinedType: p?.predefinedType, covering: p?.covering }; }), diagram) : looks;
    const seen = visualStyle === 'xray' ? xrayLooks(coloured, render.keys(), shown) : visualStyle === 'hidden' ? hiddenLineLooks(coloured, render.keys()) : coloured;
    for (const [id, { item, object }] of live) {
      highlight(object, shown.has(id));
      look(object, seen[id]);
      // Inside a room, its own volume is not drawn round the eye.
      if (walking && item.type === 'IfcSpace') object.visible = false;
      // The visual style: faces, edges, or both.
      object.traverse((c) => {
        if (c.userData.pickOnly) c.visible = true;
        else if ((c as THREE.Mesh).isMesh) c.visible = visualStyle !== 'wireframe';
        else if (c.userData.ghost) c.visible = cuttersShown;
        else if (typeof c.userData.linework === 'string') c.visible = true;
        else if ((c as THREE.LineSegments).isLineSegments) c.visible = visualStyle !== 'shaded';
      });
      // Drafted shapes (View → Drafts in 3D).
      if (!drafts3d && item.type === 'IfcAnnotation') object.visible = false;
      // A planting drawn by its detailed plants: its own body unseen, still picked.
      if (isPlanting(item.type) || vegetation.current?.has(id)) hideBody(object, vegOn && !!vegetation.current?.has(id), plantSourceOf(item.type ?? useSession.getState().nodes.get(id)?.type)?.keepParts);
    }
    // The detailed plants: those of a planting hidden (a look, a filter) left out, a selected one's tinted.
    vegetation.current?.restyle([...live].filter(([id, e]) => vegetation.current?.has(id) && !e.object.visible).map(([id]) => id), [...shown], selectionColour());
    // A part selected on its own (owner#tag: a stair's railing, its bars and glass): that part lit, not its owner.
    for (const id of selected) {
      const hash = id.indexOf('#');
      const owner = hash > 0 ? live.get(id.slice(0, hash)) : undefined;
      if (!owner) continue;
      const tag = id.slice(hash + 1);
      owner.object.traverse((c) => { if (typeof c.userData.part === 'string' && partSelected(c.userData.part as string, tag)) highlight(c, true); });
    }
    // The instances of shared meshes: added, moved, taken out; drawn as their looks and the selection say.
    const layer = instances.current;
    if (layer) { layer.sync(render, meshes); layer.restyle(seen, [...shown], visualStyle, layers); }
    // New materials (a rebuilt element) lose their pictures too in the diagram display.
    flatTextures(s, renderProfile === 'diagram' || visualStyle === 'hidden');
    // The merged drawing follows: elements added or rebuilt merged a moment later, the others compared on the next frame.
    merged.current?.sync(live);
    jointsDirty.current();
    boxDirty.current();
    traceDirty.current();
    invalidate.current();
    lastStyle.current = { deps, shown, selected, seen };
  }, [render, meshes, layers, selected, expansion, looks, visualStyle, walking, capsShown, drafts3d, fineBodies.on, fineBodies.version, selColour, renderProfile, diagram, vegOn, vegVersion, cuttersShown, photos]);
  // The joints the seams took away (GitHub #263, decision 3916): drawn again where every neighbour that took one is hidden (a
  // storey left out, a look, the cut taking it away wholly), so a wall over a hidden storey has its bottom edge, as the drawings.
  // One small line set of their own, worked out when the elements, their looks or the cut change: the merged batches stay as they are.
  const jointItems = useMemo(() => withJoints(render), [render]);
  jointsDirty.current = () => {
    const layer = joints.current;
    if (!layer) return;
    const t0 = performance.now();
    const live = items.current;
    const looksNow = useLooks.getState().looks;
    const planes = rendererRef.current?.clippingPlanes ?? [];
    const known = new Map<string, boolean>();
    const hidden = (id: string): boolean => {
      let h = known.get(id);
      if (h === undefined) {
        const e = live.get(id);
        // Not drawn as an element: hidden by its look, or gone.
        h = e ? !e.object.visible || clipped(e.item, planes) : !render.has(id) || !!looksNow[id]?.hidden;
        known.set(id, h);
      }
      return h;
    };
    const sources: JointSource[] = [];
    for (const whole of jointItems) {
      if (!live.has(whole.nodeId) || hidden(whole.nodeId)) continue;
      const parts = drawnAsCopy(whole, render) ? meshes.get(whole.instance!.mesh)?.parts : whole.parts;
      const partLooks = looksNow[whole.nodeId]?.parts;
      sources.push({
        joints: whole.joints!,
        shown: true,
        partShown: (i) => {
          const p = parts?.[i];
          if (!p || (layers !== 'all' && p.hiddenBy?.includes(layers))) return false;
          return !(p.key && partLooks && partLook(partLooks, p.key)?.hidden);
        },
      });
    }
    if (layer.set(revealedJoints(sources, hidden), visualStyle !== 'shaded')) invalidate.current();
    layer.ms = performance.now() - t0;
  };
  // The rooms' reflection probes again when the model or its looks change, not the selection (docs/plan-render.md, S3).
  useEffect(() => { probesDirty.current(); }, [render, meshes, layers, expansion, looks, visualStyle, capsShown, drafts3d, fineBodies.on, fineBodies.version]);

  // The element a command waiting for one would take (Match properties' targets, decision 490), lit as the selection is
  // while the cursor is on it; its own look back when the cursor leaves (an instanced one is not lit).
  const hovered = useTagHover((st) => st.element);
  useEffect(() => {
    const entry = hovered ? items.current.get(hovered) : undefined;
    if (!hovered || !entry) return;
    highlight(entry.object, true);
    invalidate.current();
    return () => { highlight(entry.object, shownSelection(useUi.getState().selected).has(hovered)); invalidate.current(); };
  }, [hovered, render, selected]);

  // Preselection: the element under the cursor lit in the user's preselection colour (an instanced one is not lit, as above).
  // Tab's lit candidate (in-app report #223) takes the preselection's place, even with preselection off.
  const cycle3d = usePickCycle((c) => (c.cycle?.key === CYCLE_3D ? c.cycle.ids[c.cycle.index] ?? null : null));
  useEffect(() => {
    if (!preselect && hover3dRef.current) { hover3dRef.current = null; setHover3d(null); }
    const pre = cycle3d ?? (preselect ? hover3d : null);
    const ids = pre ? [...shownSelection([pre])].filter((id) => !shownSelection(selected).has(id)) : [];
    // Its caps lit with it (forum topic 639), so the cut face under the cursor shows which element a click takes.
    const objects = ids.flatMap((id) => [items.current.get(id)?.object, caps.current.get(id)]).filter((o) => !!o) as THREE.Object3D[];
    if (!objects.length) return;
    for (const o of objects) highlight(o, true, preselectionColour(), 0.3);
    invalidate.current();
    return () => {
      const now = shownSelection(useUi.getState().selected);
      for (const id of ids) for (const o of [items.current.get(id)?.object, caps.current.get(id)]) if (o) highlight(o, now.has(id));
      invalidate.current();
    };
  }, [hover3d, cycle3d, preselect, preColour, selColour, render, selected, looks, visualStyle]);

  // A walk asked for (a plan's right-click on a room), or ended; the model changed or shown otherwise under a walker.
  useEffect(() => { if (walkStart) walkApi.current.start(walkStart); else walkApi.current.stop(); }, [walkStart]);
  useEffect(() => walkApi.current.changed(), [render, looks, layers]);

  // The storeys the 3D view shows: where they are cut (capped with the section's caps below).
  const nodes = useSession((st) => st.nodes);

  // An imported DXF's drawing on its view's plane (decision 382): asked of the engine again only when what it is made of changes.
  const dxf3d = useDisplay((st) => st.dxf3d);
  const underlaySrc = useRef<{ refs: NodeDto[]; any: boolean }>({ refs: [], any: false });
  const [underlayRev, setUnderlayRev] = useState(0);
  useEffect(() => {
    const now = underlaySources(nodes);
    if (sameSources(now.refs, underlaySrc.current.refs)) return;
    underlaySrc.current = now;
    setUnderlayRev((v) => v + 1);
  }, [nodes]);
  useEffect(() => {
    const s = scene.current;
    if (!s) return;
    let stale = false;
    const put = (batches: UnderlayBatch[]) => {
      const old = s.getObjectByName('cad-underlays');
      if (old) { s.remove(old); disposeUnderlays(old as THREE.Group); }
      if (batches.length) { const g = underlayGroup(batches, theme === 'graphite'); g.visible = useDisplay.getState().dxf3d; s.add(g); }
      invalidate.current();
      // How many batches are drawn, for the guide's scenes to see.
      if (host.current) host.current.dataset.underlays = String(batches.length);
    };
    if (!underlaySrc.current.any) { put([]); return; }
    // A moment after the last change (an import, a layer turned off), the newest answer kept.
    const timer = setTimeout(() => {
      void engine.call<UnderlayBatch[]>('doc.query', { name: 'drafting.underlays3d', args: {} }).then((b) => { if (!stale) put(Array.isArray(b) ? b : []); }).catch(() => undefined);
    }, 60);
    return () => { stale = true; clearTimeout(timer); };
  }, [underlayRev, theme]);
  useEffect(() => {
    const g = scene.current?.getObjectByName('cad-underlays');
    if (g) { g.visible = dxf3d; invalidate.current(); }
  }, [dxf3d]);

  // Linked projects held apart, placed again when a link changes (moved, shown, halftone, read again).
  const linkedKey = linksKey(separateLinks(nodes));
  useEffect(() => { void linkedLayer.current?.sync(separateLinks(useSession.getState().nodes)).then(() => linkedLayer.current?.highlight(useUi.getState().selected)); }, [linkedKey]);
  // Their selected elements lit.
  useEffect(() => { linkedLayer.current?.highlight(selected); }, [selected]);

  // The clouds as their links and the 3D view's graphics say (its Point clouds tab, its set's or its style's: the engine resolves them).
  const [cloudRows, setCloudRows] = useState<Record<string, ViewCloud>>({});
  const hasClouds = [...nodes.values()].some(isCloudLink);
  useEffect(() => {
    if (!hasClouds) { setCloudRows({}); return; }
    let live = true;
    const timer = setTimeout(() => void query<{ graphics?: { pointClouds?: Record<string, ViewCloud> } | null }>('view.visibility', { id: view3dId ?? '3d' })
      .then((v) => { if (live) setCloudRows(v?.graphics?.pointClouds ?? {}); }), 80);
    return () => { live = false; clearTimeout(timer); };
  }, [nodes, view3dId, hasClouds]);
  const cloudKey = JSON.stringify(cloudSpecs(nodes, cloudRows));
  cloudKeyRef.current = cloudKey;
  useEffect(() => { cloudLayer.current?.sync(JSON.parse(cloudKey)); splatLayer.current?.sync(JSON.parse(cloudKey)); }, [cloudKey]);

  const storeySetting = settingOf(nodes, view3dId);
  const storeyList = storeysOf({ nodes, relations: useSession.getState().relations });
  const activeId = storey?.id ?? null;
  const cut = cutZ(storeySetting, storeyList, activeId);
  const storeysChip = chipText(storeySetting, storeyList, activeId);
  const layerSetting = layers3dOf(nodes, view3dId);
  const layersText = layersChip(layerSetting);

  // A section shown in 3D: the model cut by its plane (and its depth), its drawing on the cut; an elevation only turns the camera.
  const sectionId = useSection3d((st) => st.viewId);
  const sectionNode = useSession((st) => (sectionId ? st.nodes.get(sectionId) : undefined));
  const sectionDrawing = useDrawing(sectionId);
  const sectionNotes = useSection3d((st) => st.annotations);
  const capStyle = useSection3d((st) => st.caps);
  const box = useSectionBox((st) => st.box);
  const windowRole = useUi((st) => st.windowRole);
  const boxHidden = useSectionBox((st) => st.hidden);
  useEffect(() => { remember3d(keyRef.current, { box }); }, [box]);
  const shown = sectionId && sectionDrawing?.frame && sectionDrawing.kind === 'section' ? sectionDrawing : null;
  // What cuts the model: the section shown (its plane, and its depth) and the section box's faces.
  const planes: ClipPlane[] = [...(shown ? sectionPlanes(shown.frame!, shown.depth) : []), ...(box ? boxPlanes(box) : [])];
  const clipKey = planesKey(planes);
  // Closed by caps in their materials; with the drawing's hatches instead, the section's own drawing closes its cut
  // and the box's faces are capped as a sheet draws a cut, at the section's scale (1:50 without one).
  // The cut above the storeys shown is capped too, so a storey seen alone reads as its plan cuts it.
  const storeyCap: ClipPlane[] = cut === null ? [] : [{ normal: [0, 0, -1], constant: cut }];
  const capPlanes = [...(capStyle === 'drawing' ? (box ? boxPlanes(box) : []) : planes), ...storeyCap];
  const capScale = shown?.scale ?? 50;
  const capKey = `${planesKey(capPlanes)}|${capStyle}|${capScale}|${layers}`;
  useEffect(() => {
    // The view deleted: nothing to show any more.
    if (sectionId && !sectionNode) useSection3d.setState({ viewId: null });
  }, [sectionId, sectionNode]);
  useEffect(() => {
    const s = scene.current;
    if (!s) return;
    let stale = false;
    const put = (items: CapItem[]) => {
      for (const g of caps.current.values()) { s.remove(g); dispose(g); }
      caps.current.clear();
      capItems.current = items;
      walkApi.current.changed();
      for (const it of items) { const g = capsOf(it); s.add(g); caps.current.set(it.nodeId, g); }
      setCapsShown((v) => v + 1);
      traceDirty.current();
      invalidate.current();
    };
    if (!capPlanes.length) { put([]); return; }
    // Asked a moment after the last change (a face dragged asks once it rests), the newest answer kept.
    const timer = setTimeout(() => {
      void engine.call<CapItem[]>('view.caps', { planes: capPlanes, style: capStyle, scale: capScale, layers, fine: fineBodies.fine, maquette: fineBodies.maquette }).then((items) => { if (!stale) put(items ?? []); }).catch(() => undefined);
    }, 60);
    return () => { stale = true; clearTimeout(timer); };
    // eslint-disable-next-line react-hooks/exhaustive-deps -- capKey stands for capPlanes
  }, [capKey, render, fineBodies.on, fineBodies.version, fineBodies.fine, fineBodies.maquette]);
  useEffect(() => {
    const s = scene.current, renderer = rendererRef.current;
    if (!s || !renderer) return;
    const old = s.getObjectByName('section-overlay');
    if (old) { s.remove(old); dispose(old); }
    sectionClip.current = planes.map((p) => new THREE.Plane(new THREE.Vector3(...p.normal), p.constant));
    const d = sectionId ? sectionDrawing : null;
    if (d?.frame && d.kind === 'section') s.add(sectionOverlay(d, sectionNotes, Math.min(8, renderer.capabilities.getMaxAnisotropy()), capStyle === 'drawing'));
    applyClip();
    walkApi.current.changed();
    if (!sectionId) framedSection.current = null;
    else if (d?.frame && framedSection.current !== sectionId && !useWalk.getState().start) {
      framedSection.current = sectionId;
      const api = useCamera.getState().api;
      if (api && d.kind === 'section') { api.setOrtho(false); api.orbitTo(sectionPose(d.frame, d.bounds, useCamera.getState().fov)); }
      // An elevation: looking its way, level, the whole model framed.
      else if (api) { api.setOrtho(false); api.orbitTo({ azimuth: Math.atan2(d.frame.dir[1], d.frame.dir[0]), pitch: -0.05 }, false); api.fit(); }
    }
    invalidate.current();
    // eslint-disable-next-line react-hooks/exhaustive-deps -- clipKey stands for planes
  }, [sectionId, sectionDrawing, sectionNotes, capStyle, clipKey]);

  // The storeys the 3D view shows (report #29): the others hidden by their looks (Storeys3DLooks); here the cut above them, and the chip.
  useEffect(() => {
    // Keeps what lies under the height: −z + cut ≥ 0.
    storeyClip.current = cut === null ? [] : [new THREE.Plane(new THREE.Vector3(0, 0, -1), cut)];
    applyClip();
    walkApi.current.changed();
    invalidate.current();
  }, [cut]);

  // What this 3D view hides (decision 498): hidden by a look (Visibility / Graphics, Hide / Isolate, a phase, a storey or a link
  // put away) or wholly cut away; Properties says so of an element selected from a list. Set again whenever what it shows changes.
  const paneActive = usePaneActive();
  // Read by the scene's 3D mouse loop (made once): only the active pane's camera follows the device.
  paneActiveRef.current = paneActive;
  // Becoming the active pane: its camera is the one the commands, shortcuts and tools read.
  useEffect(() => { if (paneActive) useCamera.setState(ownCamera.getState()); }, [paneActive, ownCamera]);
  useNavigator3d(paneActive, nav3d, navMade);
  const paneKey = useRef(`3d:${Math.random().toString(36).slice(2)}`).current;
  // The zoom commands and keys in 3D too (report 207): ZE and the Fit button frame the model, ZS and Shift+Z the selection,
  // + and − go nearer or farther about the target, ZP the camera before; a window or the paper size have no meaning here.
  const zoomBefore = useRef<CameraPose[]>([]);
  const keepPose = () => { const c = useCamera.getState(); zoomBefore.current = [...zoomBefore.current.slice(-9), { azimuth: c.azimuth, pitch: c.pitch, distance: c.distance, target: { ...c.target } }]; };
  useZoomHost(paneActive && !walking, {
    fitAll: () => { keepPose(); useCamera.getState().api?.fit(true); },
    fitSelection: () => {
      const api = useCamera.getState().api;
      const box = api?.boxOf?.(useUi.getState().selected) ?? null;
      if (!api?.fitBox || !box) return false;
      keepPose();
      api.fitBox(box);
      return true;
    },
    zoomWindow: () => undefined,
    zoomArea: startZoomArea,
    actual: () => { keepPose(); useCamera.getState().api?.fit(true); },
    zoomBy: (f) => { const c = useCamera.getState(); if (!c.api || !(f > 0)) return; keepPose(); c.api.orbitTo({ distance: Math.max(0.05, c.distance / f) }); },
    previous: () => { const p = zoomBefore.current.pop(); if (!p) return false; useCamera.getState().api?.orbitTo(p); return true; },
  });
  useEffect(() => {
    if (!paneActive) { clearShown(paneKey); return; }
    publishShown(paneKey, (id) => {
      const planes = rendererRef.current?.clippingPlanes ?? [];
      const e = items.current.get(id);
      if (e) return !e.object.visible || clipped(e.item, planes);
      const whole = render.get(id);
      return !!whole?.instance && !!useLooks.getState().looks[id]?.hidden;
    });
  }, [paneActive, paneKey, render, looks, visualStyle, walking, drafts3d, layers, cut, clipKey]);
  useEffect(() => () => clearShown(paneKey), [paneKey]);

  return (
    <PaneCameraContext.Provider value={ownCamera}>
      <div ref={host} className={`viewport${tool?.gesture || zoomAreaOn ? ' picking' : ''}`} data-testid="view3d" />
      <PerformanceHud />
      {lightBudget.total > 0 && (
        <Docked at="br" order={3} low>
        <div data-overlay="lights-budget" className="lights-budget" data-testid="lights-budget" title="The lights drawn now: the nearest and brightest first, a few with shadows; a rendered image takes them all">
          <Lightbulb size={12} /><span>{`${lightBudget.drawn} / ${lightBudget.total} lights, ${lightBudget.shadowed} with shadows`}</span>
        </div>
        </Docked>
      )}
      {!walkStart && !renderMode.on && <ViewZoom />}
      {!walkStart && !renderMode.on && <DisplayMenu3D />}
      {renderProfile !== 'drawing' && renderProfile !== 'diagram' && !walkStart && !renderMode.on && (
        <Docked at="br" order={4}>
        <button data-overlay="render-button" type="button" className="render-button" data-testid="render-button" onClick={() => setRendering(true)}
          title="Render this view as a photograph: light traced as it bounces, refining while the camera rests">
          <Aperture size={13} /><span>Render</span>
        </button>
        </Docked>
      )}
      {zoomAreaBox && <svg className="region-3d"><rect className="select-box window" x={Math.min(zoomAreaBox.a.x, zoomAreaBox.b.x)} y={Math.min(zoomAreaBox.a.y, zoomAreaBox.b.y)} width={Math.abs(zoomAreaBox.b.x - zoomAreaBox.a.x)} height={Math.abs(zoomAreaBox.b.y - zoomAreaBox.a.y)} /></svg>}
      {regionDrag &&<svg className="region-3d">{<SelectRegion d={regionDrag} />}</svg>}
      {(sectionId || walkStart || box || storeysChip || layersText || regionOn || hiding || renderMode.on) && (
        <Docked at="bc" order={2}>
        <div className="view3d-modes" data-overlay="view3d-modes">
          {renderMode.on && (
            <span className="mode-chip render" data-testid="render-chip">
              <span>Render</span>
              <span className="mode-hint">{renderMode.phase === 'loading' ? 'Preparing the renderer…' : renderMode.phase === 'building' ? 'Building the scene…'
                : renderMode.phase === 'still' && renderMode.still ? `Image ${renderMode.still.width} × ${renderMode.still.height}: ${Math.round(renderMode.still.progress * 100)} %`
                : renderMode.phase === 'denoising' ? 'Denoising…' : readout(renderMode.samples, renderMode.seconds)}</span>
              {renderMode.pickingFocus && <span className="mode-hint">Click what should be in focus</span>}
              {texturesFetching > 0 && <span className="mode-hint" data-testid="render-textures-fetching" title="The texture sets' full resolution, from Lapin's library: the render goes on with the shipped ones and takes them as they come (kept on this computer for the next time)">Fetching higher-resolution textures…</span>}
              {renderMode.phase === 'still'
                ? <button type="button" onClick={() => useRenderApi.getState().api?.cancel()} title="Stop the image">Stop</button>
                : <button type="button" onClick={() => useUi.setState({ dialog: 'render' })} title="Resolution, samples, denoising, depth of field, exposure; save the image">Settings…</button>}
              <button type="button" className="mode-close" title="Back to the live view" aria-label="Back to the live view" onClick={toggleRendering}><X size={12} /></button>
            </span>
          )}
          {zoomAreaOn && (
            <span className="mode-chip zoom-area">
              <span>Zoom to area</span>
              <span className="mode-hint">Drag a box over what to look at, or click its two corners · Esc cancels</span>
              <button type="button" className="mode-close" title="Zoom to area off (Esc)" aria-label="Zoom to area off" onClick={stopZoomArea}><X size={12} /></button>
            </span>
          )}
          {regionOn && (
            <span className="mode-chip select-region">
              <span>Select region</span>
              <span className="mode-hint">Drag: right a window, left crossing · Space a lasso · right button turns, middle moves</span>
              <button type="button" className="mode-close" title="Select region off (SR)" aria-label="Select region off" onClick={toggleRegion3d}><X size={12} /></button>
            </span>
          )}
          {hiding && (
            <span className="mode-chip hidden-temp">
              <span>Temporary hide/isolate</span>
              <button type="button" className="mode-close" title="Show everything again (HR)" aria-label="Show everything again" onClick={resetTemporary}><X size={12} /></button>
            </span>
          )}
          {sectionId && (
            <span className="mode-chip section">
              <span>{sectionNode?.props.kind === 'elevation' ? 'Elevation' : 'Section'}</span><span data-no-i18n>{sectionNode?.name ?? ''}</span>
              {sectionNode?.props.kind !== 'elevation' && (
                <button type="button" className="mode-toggle" aria-pressed={sectionNotes} title="Show the section's dimensions, levels, tags and texts on the cut"
                  onClick={() => useSection3d.setState({ annotations: !sectionNotes })}>Annotations</button>
              )}
              {sectionNode?.props.kind !== 'elevation' && (
                <button type="button" className="mode-toggle" aria-pressed={capStyle === 'drawing'} title="Close the cut with the section's drawing (its cut fills and hatches, as sheets print it) instead of the materials"
                  onClick={() => useSection3d.setState({ caps: capStyle === 'drawing' ? 'material' : 'drawing' })}>Hatches</button>
              )}
              <button type="button" className="mode-close" title="Stop showing the section in 3D" aria-label="Stop showing the section in 3D" onClick={() => useSection3d.setState({ viewId: null })}><X size={12} /></button>
            </span>
          )}
          {!box && !walkStart && windowRole === 'view' && (
            <span className="mode-chip section">
              <button type="button" onClick={toggleSectionBox} title="Section box">Section box</button>
            </span>
          )}
          {box && !walkStart && (
            <span className="mode-chip section">
              <span>Section box</span>
              {!boxHidden && <span className="mode-hint">Drag a face's arrow to move it</span>}
              <button type="button" onClick={fitSectionBox} title="The box round the whole model">Fit</button>
              <button type="button" onClick={fitSectionBoxToSelection} title="The box round the selected elements, with a small margin">Fit to selection</button>
              <button type="button" onClick={() => void cutAtPlan()} title="The box's top at the active storey's plan cut">Cut at plan</button>
              <button type="button" onClick={alignSectionBox} title="Turn the box the way the selected element runs (a wall's axis)">Align</button>
              <button type="button" className="mode-toggle" aria-pressed={capStyle === 'drawing'} title="Draw the box's cuts as a sheet does (each material's cut fill and hatch) instead of the materials"
                onClick={() => useSection3d.setState({ caps: capStyle === 'drawing' ? 'material' : 'drawing' })}>Hatches</button>
              <button type="button" className="mode-toggle" aria-pressed={boxHidden} title="Hide the section box frame and handles while keeping the cut active"
                onClick={toggleSectionBoxHidden}>{boxHidden ? 'Show box' : 'Hide box'}</button>
              <button type="button" className="mode-close" title="Section box off" aria-label="Section box off" onClick={() => { useSectionBox.setState({ box: null, hidden: false }); commitBox(); }}><X size={12} /></button>
            </span>
          )}
          {storeysChip && (
            <span className="mode-chip storeys" title="Which storeys this 3D view shows: View → Storeys shown, or its properties">
              <span>Storeys</span>
              {storeysChip.name && <span data-no-i18n>{storeysChip.name}</span>}
              <span>{storeysChip.text}</span>
              {storeysChip.cut && <span className="mode-hint">{storeysChip.cut}</span>}
              <button type="button" className="mode-close" title="Show every storey" aria-label="Show every storey" onClick={() => void showAllStoreys3d(view3dId ?? '3d')}><X size={12} /></button>
            </span>
          )}
          {layersText && (
            <span className="mode-chip layers" title="Which layers of walls, floors and footings this 3D view shows: View → View settings, or its properties">
              <span>Layers shown</span>
              <span>{layersText}</span>
              <button type="button" className="mode-close" title="Show every layer" aria-label="Show every layer"
                onClick={() => void execute('view.setStyle', { id: view3dId ?? '3d', ...everyLayerPatch(layerSetting) })}><X size={12} /></button>
            </span>
          )}
          {walkStart && (
            <span className="mode-chip walk">
              <span>{flying ? 'Flying' : 'Walking'}</span><span data-no-i18n>{walkStart.name}</span>
              <span className="mode-hint">{flying ? 'Drag to look · W A S D to fly · E/Q up and down · Shift faster' : 'Drag to look · W A S D to walk · Space jumps · Shift runs'}</span>
              <button type="button" className={`toggle${flying ? ' active' : ''}`} aria-pressed={flying} onClick={toggleFly} title="Fly through walls and floors, without gravity (F)">Fly</button>
              <button type="button" onClick={exitWalk} title="Back to the camera there was (Esc)">Exit walk</button>
            </span>
          )}
        </div>
        </Docked>
      )}
      {faceLabel && !onCanvasEdit && <div className="face-label" style={{ left: faceLabel.x + 14, top: faceLabel.y + 14 }}>{faceLabel.text}{faceLabel.kind && <span>{faceLabel.kind}</span>}</div>}
      <Grips3D camera={camRef} canvas={host} scene={scene} />
      {!walkStart && <SectionBox3D camera={camRef} canvas={host} />}
      {!walkStart && <AxisDrag3D camera={camRef} canvas={host} scene={scene} />}
      {!walkStart && <FaceSketch3D camera={camRef} canvas={host} />}
      {!walkStart && <Draft3D camera={camRef} canvas={host} scene={scene} />}
      {!walkStart && <Move3D camera={camRef} canvas={host} scene={scene} invalidate={invalidate} />}
      {!walkStart && <Gizmo3D camera={camRef} canvas={host} scene={scene} invalidate={invalidate} />}
      {!walkStart && <Place3D camera={camRef} canvas={host} scene={scene} />}
      {!walkStart && <Drop3D camera={camRef} canvas={host} scene={scene} />}
      {!walkStart && <Sketch3D camera={camRef} canvas={host} scene={scene} />}
      {!walkStart && <Guides3D camera={camRef} canvas={host} />}
      {!walkStart && <SketchGrips3D camera={camRef} canvas={host} scene={scene} />}
      {!walkStart && <RefPlanes3D camera={camRef} canvas={host} />}
      {!walkStart && <Location3D camera={camRef} canvas={host} />}
      {!walkStart && overlays3d().map((Overlay, k) => <Overlay key={k} camera={camRef} canvas={host} scene={scene} invalidate={invalidate} />)}
      {!walkStart && <ViewCube3D />}
      <KeyPlan mode="3d" />
    </PaneCameraContext.Provider>
  );
}

/**
 * The 3D view's owner of the graphics context. The context is made here on a canvas of its own and checked (a webview drops
 * contexts when too many are live, and the GPU process can reset them: three.js then throws from its constructor and the
 * whole window stopped). When none can be had the view says so and offers Try again; when one is lost the view is rebuilt on
 * a fresh one, from the model and the remembered camera as when it is first entered.
 */
export function Viewport3D() {
  const [state, setState] = useState<GlState>('running');
  const [attempt, setAttempt] = useState(0);
  const rebuilds = useRef<number[]>([]);
  const timer = useRef<ReturnType<typeof setTimeout>>();
  useEffect(() => () => clearTimeout(timer.current), []);
  const onGl = useCallback((ev: 'failed' | 'lost' | 'restored') => {
    const rebuild = () => {
      clearTimeout(timer.current);
      const now = Date.now();
      if (!mayRebuild(rebuilds.current, now)) { setState('failed'); return; }
      rebuilds.current.push(now);
      setState('running');
      setAttempt((n) => n + 1);
    };
    if (ev === 'failed') { clearTimeout(timer.current); setState('failed'); }
    else if (ev === 'lost') { setState('restoring'); clearTimeout(timer.current); timer.current = setTimeout(rebuild, RESTORE_WAIT_MS); }
    else rebuild();
  }, []);
  // The canvas's own samples (a third to two thirds of the view's memory, measured in WebKit) only the Drawing view draws on: the other
  // displays go through the composer, whose target has its own, so their canvas has none; a context's samples are set when it is made.
  const antialias = useRenderProfile((st) => st.profile === 'drawing');
  if (state === 'running') return <Viewport3DView key={`${attempt}-${antialias}`} antialias={antialias} onGl={onGl} />;
  return (
    <div className="viewport gl-message" data-testid="view3d-gl-message" role="status"
      style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', gap: 10, textAlign: 'center', padding: 24 }}>
      {state === 'failed' ? (
        <>
          <p className="muted">The 3D view could not start: the graphics context is not available. Close other 3D windows and previews, or restart Lapin.</p>
          <button type="button" onClick={() => { rebuilds.current = []; setState('running'); setAttempt((n) => n + 1); }}>Try again</button>
        </>
      ) : (
        <p className="muted">{state === 'restoring' ? 'The graphics context was lost, restoring…' : ''}</p>
      )}
    </div>
  );
}
