/**
 * The realistic view's detailed vegetation (vegetation.ts) as three.js draws it: every planting's plants, each from its
 * prototype at the level its size on screen and the view's budget choose, one InstancedMesh per prototype, level and
 * material (bark, foliage, grass); a few dozen draw calls for a site of hundreds of plants. The foliage's cards are
 * alpha-cut (alphaTest, so they sort and cast their shadows as solids and the path tracer takes them), both sides lit
 * as the crown is (their normals the crown's, not turned over on the back face).
 *
 * The plantings' own bodies stay in the scene, unseen but picked (Viewport3D hides them while this draws), so a click
 * selects the planting as before; a selected planting's plants are tinted with the selection's colour.
 *
 * A species a plant provider takes (SDK 1.5, plantProviders.ts) is drawn by Lapin's own prototypes until the provider's are
 * ready, then by them (instanced the same way, one batch per prototype, level and part); its far level stays Lapin's cards
 * unless the provider gave one. Taking the provider out draws Lapin's own again.
 */

import * as THREE from 'three';
import { pixelsPerMetre, type LodCamera } from './lod';
import { addedKind, chooseLevels, LEVELS, LIVE_TRIANGLES, placementOf, PROFILE_TRIANGLES, PROVIDER_PX, prototype, prototypeKey, screenSize, triangles, type BuiltinPlantKind, type MeshData, type PlantInstance, type PlantKind, type Placement } from './vegetation';
import { plantSourceOf } from './plantSources';
import { onPlantProviders, plantProfile, plantSlot, slotPrototype, type PlantSlot, type ReadyLevel } from './plantProviders';
import { barkTexture, foliageAtlas } from './vegetationTextures';
import type { TraceInstance } from './pathTrace';

/** The bark's colour by kind (the bark picture is neutral): a pine's warmer, a birch-less broadleaf's grey-brown. */
const BARK: Record<BuiltinPlantKind, string> = { broadleaf: '#7a6e62', fruit: '#6b5a4c', fir: '#6e6157', pine: '#9a6a4a', shrub: '#6f6455', hedge: '#6a5d4f', ground: '#6a5d4f' };
export const barkOf = (kind: PlantKind): string => BARK[kind as BuiltinPlantKind] ?? addedKind(kind)?.bark ?? '#6a5d4f';
/** Leaves drawn in their vertex colours alone (grass, an added kind's 'plain' leaves), not with the foliage atlas. */
export const plainLeaves = (kind: PlantKind): boolean => kind === 'ground' || addedKind(kind)?.leaves === 'plain';
/** A plant's leaves' colour: its species', or white for an added kind that grew in it already (`coloured`). */
export const leafColour = (p: Pick<PlantInstance, 'species'>): string => (addedKind(p.species.kind)?.coloured ? '#ffffff' : p.species.color);

/** Foliage and grass lit as the crown is from either side: three's double-sided normal turned over on a back face is left out. */
function bothSides(m: THREE.MeshStandardMaterial, key: string): THREE.MeshStandardMaterial {
  m.onBeforeCompile = (shader) => {
    shader.fragmentShader = shader.fragmentShader.replace('#include <normal_fragment_begin>',
      THREE.ShaderChunk.normal_fragment_begin.replace('normal *= faceDirection;', '').replace('normal = normal * faceDirection;', ''));
  };
  m.customProgramCacheKey = () => key;
  return m;
}

let FOLIAGE: THREE.MeshStandardMaterial | null = null;
let WOOD: THREE.MeshStandardMaterial | null = null;
let GRASS: THREE.MeshStandardMaterial | null = null;

export function foliageMaterial(): THREE.MeshStandardMaterial {
  if (FOLIAGE) return FOLIAGE;
  const m = new THREE.MeshStandardMaterial({ color: 0xffffff, map: foliageAtlas(), alphaTest: 0.45, side: THREE.DoubleSide, roughness: 0.92, metalness: 0, vertexColors: true });
  m.userData.shared = true;
  m.userData.foliage = true;
  return (FOLIAGE = bothSides(m, 'lapin-foliage'));
}

export function woodMaterial(): THREE.MeshStandardMaterial {
  if (WOOD) return WOOD;
  const m = new THREE.MeshStandardMaterial({ color: 0xffffff, map: barkTexture(), roughness: 0.95, metalness: 0, vertexColors: true });
  m.userData.shared = true;
  return (WOOD = m);
}

export function grassMaterial(): THREE.MeshStandardMaterial {
  if (GRASS) return GRASS;
  const m = new THREE.MeshStandardMaterial({ color: 0xffffff, side: THREE.DoubleSide, roughness: 0.85, metalness: 0, vertexColors: true });
  m.userData.shared = true;
  m.userData.foliage = true;
  return (GRASS = bothSides(m, 'lapin-grass'));
}

function geometryOf(m: MeshData): THREE.BufferGeometry {
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(m.positions, 3));
  g.setAttribute('normal', new THREE.BufferAttribute(m.normals, 3));
  g.setAttribute('uv', new THREE.BufferAttribute(m.uvs, 2));
  // Four components (alpha 1): the path tracer merges every mesh's colours as rgba, and a mesh of rgb ones would be misread there.
  const rgba = new Float32Array((m.colors.length / 3) * 4);
  for (let i = 0, j = 0; i < m.colors.length; i += 3, j += 4) { rgba[j] = m.colors[i]; rgba[j + 1] = m.colors[i + 1]; rgba[j + 2] = m.colors[i + 2]; rgba[j + 3] = 1; }
  g.setAttribute('color', new THREE.BufferAttribute(rgba, 4));
  g.setIndex(new THREE.BufferAttribute(m.indices, 1));
  g.computeBoundingSphere();
  g.computeBoundingBox();
  return g;
}

/** One mesh of a level: Lapin's foliage or bark, or a provider's part. */
interface Part { geometry: THREE.BufferGeometry; material: THREE.Material; role: 'leaves' | 'wood'; depth?: THREE.Material; distance?: THREE.Material; tracer: THREE.Material; castShadow: boolean }

/** A level's meshes, its triangles, the matrix from its frame to the plant's (a provider's) and whether it keeps its own colour. */
interface LevelMeshes { parts: Part[]; tris: number; fix: THREE.Matrix4 | null; ownColour: boolean }

/** A prototype's meshes at each level, made once; `provider` when they are a plant provider's (plantProviders.ts, not disposed here). */
interface ProtoMeshes { levels: LevelMeshes[]; provider?: string }

/** One prototype at one level: its parts, instanced. */
interface Batch { meshes: { mesh: THREE.InstancedMesh; role: 'leaves' | 'wood' }[]; capacity: number; provider?: string }

interface Placed { plant: PlantInstance; place: Placement; matrix: THREE.Matrix4; key: string; slot: PlantSlot | null }

export interface VegetationStats { plants: number; triangles: number; batches: number; levels: [number, number, number]; provided: number }

const TMP = new THREE.Matrix4();

export class VegetationLayer {
  readonly group = new THREE.Group();
  private readonly protos = new Map<string, ProtoMeshes>();
  private readonly batches = new Map<string, Batch>();
  private readonly byNode = new Map<string, Placed[]>();
  private hidden = new Set<string>();
  private selected = new Set<string>();
  private selColour = new THREE.Color('#2f7bf6');
  private levels: Uint8Array = new Uint8Array(0);
  private placed: Placed[] = [];
  private dirty = true;
  private readonly unlisten: () => void;
  last: VegetationStats = { plants: 0, triangles: 0, batches: 0, levels: [0, 0, 0], provided: 0 };
  /** Told when the plants are to be drawn again without a camera move (a provider's prototype swapped in, a provider gone). */
  onChange: (() => void) | null = null;

  constructor() {
    this.group.name = 'vegetation';
    this.unlisten = onPlantProviders((e) => {
      if (e.type === 'removed') this.dropProvider(e.provider);
      // A provider added: its slots chosen again (plants placed before it came take its prototypes too).
      if (e.type !== 'ready') for (const list of this.byNode.values()) for (const p of list) p.slot = plantSlot(p.plant.species, p.plant.seed);
      this.dirty = true;
      this.onChange?.();
    });
  }

  /** A planting's plants (its reply read by plantsOf), in place of what it had; none takes it out. */
  set(node: string, plants: PlantInstance[]): void {
    if (!plants.length) { if (this.byNode.delete(node)) this.dirty = true; return; }
    this.byNode.set(node, plants.map((plant) => {
      const place = placementOf(plant);
      const s = place.scale;
      const matrix = new THREE.Matrix4().compose(new THREE.Vector3(plant.x, plant.y, plant.z), new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 0, 1), place.turn), new THREE.Vector3(s, s, s));
      return { plant, place, matrix, key: prototypeKey(plant.species.kind, plant.species.height, plant.species.crown, place.variant, plant.species.color), slot: plantSlot(plant.species, plant.seed) };
    }));
    this.dirty = true;
  }

  has(node: string): boolean { return this.byNode.has(node); }
  nodes(): IterableIterator<string> { return this.byNode.keys(); }

  remove(node: string): void { if (this.byNode.delete(node)) this.dirty = true; }

  /** The plantings not drawn (hidden by a look, a filter, the storeys shown) and those selected (tinted), with its colour. */
  restyle(hidden: Iterable<string>, selected: Iterable<string>, selColour: string): void {
    const h = new Set(hidden), s = new Set(selected);
    const same = (a: Set<string>, b: Set<string>) => a.size === b.size && [...a].every((x) => b.has(x));
    const colour = new THREE.Color(selColour);
    if (same(h, this.hidden) && same(s, this.selected) && colour.equals(this.selColour)) return;
    this.hidden = h; this.selected = s; this.selColour = colour;
    this.dirty = true;
  }

  /** Lapin's own prototype of a plant, made once. */
  private ownMeshes(p: Placed): ProtoMeshes {
    let pm = this.protos.get(p.key);
    if (!pm) {
      const { plant } = p;
      const kind = plant.species.kind;
      const proto = prototype(kind, plant.species.height, plant.species.crown, p.place.variant, plant.species.color);
      const leafMat = plainLeaves(kind) ? grassMaterial() : foliageMaterial();
      pm = {
        levels: proto.levels.map((l) => {
          const parts: Part[] = [{ geometry: geometryOf(l.leaves), material: leafMat, role: 'leaves', tracer: leafMat, castShadow: kind !== 'ground' }];
          if (l.wood && l.wood.indices.length) parts.push({ geometry: geometryOf(l.wood), material: woodMaterial(), role: 'wood', tracer: woodMaterial(), castShadow: true });
          return { parts, tris: triangles(l.wood) + triangles(l.leaves), fix: null, ownColour: false };
        }),
      };
      this.protos.set(p.key, pm);
    }
    return pm;
  }

  /** A plant's provider's prototype when it is ready (asked for when not: Lapin's own drawn meanwhile), else null. */
  private providedMeshes(p: Placed): ProtoMeshes | null {
    if (!p.slot) return null;
    let pm = this.protos.get(p.slot.key);
    if (pm) return pm;
    const ready = slotPrototype(p.slot, p.plant.species);
    if (!ready) return null;
    const own = this.ownMeshes(p);
    const level = (l: ReadyLevel): LevelMeshes => ({
      parts: l.parts.map((x) => ({ geometry: x.geometry, material: x.material, role: x.role, depth: x.depthMaterial, distance: x.distanceMaterial, tracer: x.tracer, castShadow: x.castShadow })),
      tris: l.tris, fix: ready.fix, ownColour: ready.ownColour,
    });
    // Its far level Lapin's own cards unless it gave one.
    pm = { provider: p.slot.provider, levels: [level(ready.levels[0]), level(ready.levels[1]), ready.levels[2] ? level(ready.levels[2]) : own.levels[2]] };
    this.protos.set(p.slot.key, pm);
    return pm;
  }

  /** The key a plant's batch has at a level: its provider's prototype's when ready (and not Lapin's own far cards), else Lapin's. */
  private keyAt(p: Placed, level: number): string {
    const pm = this.providedMeshes(p);
    return pm && pm.levels[level] !== this.ownMeshes(p).levels[level] ? p.slot!.key : p.key;
  }

  /** A plant's meshes at a level (its provider's or Lapin's own). */
  private levelAt(p: Placed, level: number): LevelMeshes {
    return (this.providedMeshes(p) ?? this.ownMeshes(p)).levels[level];
  }

  /** A provider gone: its batches and prototypes let go of now (the registry disposes them next). */
  private dropProvider(id: string): void {
    for (const [k, b] of this.batches) if (b.provider === id) { for (const { mesh } of b.meshes) { this.group.remove(mesh); mesh.dispose(); } this.batches.delete(k); }
    for (const [k, pm] of this.protos) if (pm.provider === id) this.protos.delete(k);
  }

  /**
   * Each plant at its level for the camera (vegetation.ts chooseLevels), the instances written again only when a level,
   * the plants or their style changed. Returns whether anything changed (the frame is to be drawn again).
   */
  relevel(cam: LodCamera): boolean {
    if (this.dirty) {
      this.placed = [];
      for (const [node, list] of this.byNode) if (!this.hidden.has(node)) for (const p of list) this.placed.push(p);
    }
    const n = this.placed.length;
    const px = new Float32Array(n);
    const kinds: PlantKind[] = new Array(n);
    for (let i = 0; i < n; i++) {
      const { plant } = this.placed[i];
      const size = screenSize(plant);
      px[i] = size * pixelsPerMetre(cam, [plant.x, plant.y, plant.z + plant.h / 2], size / 2);
      kinds[i] = plant.species.kind;
    }
    // A provider's plants (once swapped in) by their profile's sizes on screen, and the whole view to the profile's budget
    // while any is drawn (docs/plan-plant-providers.md S3); Lapin's own alone keep Lapin's.
    const profile = plantProfile();
    let provided = false;
    const thresholds = (i: number) => {
      const p = this.placed[i];
      if (!p.slot || !this.providedMeshes(p)) return null;
      provided = true;
      return PROVIDER_PX[profile];
    };
    for (let i = 0; i < n && !provided; i++) thresholds(i);
    const levels = chooseLevels(px, kinds, (i, l) => this.levelAt(this.placed[i], l).tris, provided ? PROFILE_TRIANGLES[profile] : LIVE_TRIANGLES, thresholds);
    let changed = this.dirty || levels.length !== this.levels.length;
    for (let i = 0; !changed && i < n; i++) if (levels[i] !== this.levels[i]) changed = true;
    if (!changed) return false;
    this.levels = levels;
    this.dirty = false;
    this.write();
    return true;
  }

  /** The instances written: each plant into its prototype's batch at its level, the batches not used emptied. */
  private write(): void {
    const groups = new Map<string, number[]>();
    for (let i = 0; i < this.placed.length; i++) {
      const k = `${this.keyAt(this.placed[i], this.levels[i])}#${this.levels[i]}`;
      let g = groups.get(k);
      if (!g) groups.set(k, (g = []));
      g.push(i);
    }
    const colour = new THREE.Color(), bark = new THREE.Color();
    let tris = 0, provided = 0;
    const counts: [number, number, number] = [0, 0, 0];
    for (const [k, b] of this.batches) if (!groups.has(k)) for (const { mesh } of b.meshes) mesh.count = 0;
    for (const [k, idx] of groups) {
      const level = Number(k.slice(k.lastIndexOf('#') + 1));
      const first = this.placed[idx[0]];
      const lv = this.levelAt(first, level);
      const b = this.batch(k, lv, idx.length, lv.fix ? first.slot?.provider : undefined);
      idx.forEach((i, j) => {
        const p = this.placed[i];
        const m = lv.fix ? TMP.multiplyMatrices(p.matrix, lv.fix) : p.matrix;
        if (lv.ownColour) { colour.setRGB(1, 1, 1); bark.setRGB(1, 1, 1); } else {
          colour.set(leafColour(p.plant));
          colour.r *= p.place.tint[0]; colour.g *= p.place.tint[1]; colour.b *= p.place.tint[2];
          bark.set(barkOf(p.plant.species.kind)).multiplyScalar(p.place.tint[1]);
        }
        if (this.selected.has(p.plant.node)) { colour.lerp(this.selColour, 0.65); bark.lerp(this.selColour, 0.65); }
        for (const { mesh, role } of b.meshes) { mesh.setMatrixAt(j, m); mesh.setColorAt(j, role === 'wood' ? bark : colour); }
        tris += lv.tris;
        counts[level]++;
        if (lv.fix) provided++;
      });
      for (const { mesh } of b.meshes) {
        mesh.count = idx.length;
        mesh.instanceMatrix.needsUpdate = true;
        if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true;
        mesh.computeBoundingSphere();
      }
    }
    this.last = { plants: this.placed.length, triangles: tris, batches: [...groups.keys()].length, levels: counts, provided };
  }

  private batch(key: string, lv: LevelMeshes, need: number, provider: string | undefined): Batch {
    let b = this.batches.get(key);
    if (b && b.capacity >= need) return b;
    if (b) for (const { mesh } of b.meshes) { this.group.remove(mesh); mesh.dispose(); }
    const capacity = Math.max(8, 1 << Math.ceil(Math.log2(need)));
    const meshes = lv.parts.map((part) => {
      const mesh = new THREE.InstancedMesh(part.geometry, part.material, capacity);
      if (part.depth) mesh.customDepthMaterial = part.depth;
      if (part.distance) mesh.customDistanceMaterial = part.distance;
      mesh.castShadow = part.castShadow;
      mesh.receiveShadow = true;
      // The occlusion pass draws faces whole (its own material): the leaves' cards would be squares in it.
      if (part.role === 'leaves') mesh.userData.noAo = true;
      mesh.raycast = () => undefined;
      mesh.userData.vegetation = true;
      mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
      mesh.setColorAt(0, new THREE.Color(1, 1, 1));
      this.group.add(mesh);
      return { mesh, role: part.role };
    });
    b = { meshes, capacity, provider };
    this.batches.set(key, b);
    return b;
  }

  /**
   * Every plant for the path tracer (docs/plan-render.md, S4): one step finer than the live view draws it (the plant
   * itself wherever the view draws its lighter copy), each with its own colour; a provider's parts with their tracer's
   * stand-ins (plantProviders.ts, tracerMaterialOf), in their own colour when they keep it.
   */
  traceInstances(): TraceInstance[] {
    const out: TraceInstance[] = [];
    if (!this.group.visible) return out;
    const colour = new THREE.Color(), bark = new THREE.Color();
    for (let i = 0; i < this.placed.length; i++) {
      const p = this.placed[i];
      const lv = this.levelAt(p, Math.max(0, (this.levels[i] ?? 1) - 1));
      colour.set(leafColour(p.plant));
      colour.r *= p.place.tint[0]; colour.g *= p.place.tint[1]; colour.b *= p.place.tint[2];
      bark.set(barkOf(p.plant.species.kind)).multiplyScalar(p.place.tint[1]);
      const matrix = lv.fix ? new THREE.Matrix4().multiplyMatrices(p.matrix, lv.fix) : p.matrix;
      for (const part of lv.parts) out.push({ geometry: part.geometry, material: part.tracer, matrix, colour: lv.ownColour ? null : (part.role === 'wood' ? bark : colour).clone() });
    }
    return out;
  }

  /** How many plants there are (shown or not). */
  get size(): number { let n = 0; for (const l of this.byNode.values()) n += l.length; return n; }

  dispose(): void {
    this.unlisten();
    this.onChange = null;
    for (const b of this.batches.values()) for (const { mesh } of b.meshes) mesh.dispose();
    this.batches.clear();
    // Lapin's own geometries; a provider's are the registry's (plantProviders.ts), shared by every view.
    for (const pm of this.protos.values()) if (!pm.provider) for (const l of pm.levels) for (const part of l.parts) part.geometry.dispose();
    this.protos.clear();
    this.group.clear();
  }
}

export { LEVELS };

/** What a planting's body is drawn with while its detailed plants are: nothing (still picked). */
const UNSEEN = new THREE.MeshBasicMaterial({ visible: false, side: THREE.DoubleSide });
UNSEEN.userData.shared = true;

/** Whether an element is a planting (its plants drawn detailed): a class one of the plant sources names (plantSources.ts). */
export const isPlanting = (type: string | undefined): boolean => !!plantSourceOf(type);

/**
 * A planting's own body (its coloured meshes) unseen while its detailed plants are drawn, still the one a click meets;
 * given back as it was when they are not. Its edges hidden with it.
 */
export function hideBody(object: THREE.Object3D, on: boolean, keep?: (part: string) => boolean): void {
  object.traverse((c) => {
    const m = c as THREE.Mesh;
    // A part its source keeps seen (a raised bed's soil), its faces and edges: left as they are.
    if (keep && (m.isMesh || (c as THREE.LineSegments).isLineSegments)) {
      let part: string | undefined;
      for (let o: THREE.Object3D | null = c; o && o !== object.parent; o = o.parent) if (typeof o.userData.part === 'string') { part = o.userData.part; break; }
      if (part !== undefined && keep(part)) return;
    }
    if (m.isMesh) {
      if (on && !c.userData.vegOwn) {
        c.userData.vegOwn = m.material;
        c.userData.vegShadow = m.castShadow;
        m.material = UNSEEN;
        c.userData.pickOnly = true;
        m.castShadow = false;
      } else if (!on && c.userData.vegOwn) {
        m.material = c.userData.vegOwn as THREE.Material;
        m.castShadow = c.userData.vegShadow as boolean;
        delete c.userData.vegOwn;
        delete c.userData.vegShadow;
        c.userData.pickOnly = false;
      }
    } else if (on && (c as THREE.LineSegments).isLineSegments) c.visible = false;
  });
}
