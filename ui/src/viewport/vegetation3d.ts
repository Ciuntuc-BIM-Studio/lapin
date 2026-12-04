/**
 * The realistic view's detailed vegetation (vegetation.ts) as three.js draws it: every planting's plants, each from its
 * prototype at the level its size on screen and the view's budget choose, one InstancedMesh per prototype, level and
 * material (bark, foliage, grass); a few dozen draw calls for a site of hundreds of plants. The foliage's cards are
 * alpha-cut (alphaTest, so they sort and cast their shadows as solids and the path tracer takes them), both sides lit
 * as the crown is (their normals the crown's, not turned over on the back face).
 *
 * The plantings' own bodies stay in the scene, unseen but picked (Viewport3D hides them while this draws), so a click
 * selects the planting as before; a selected planting's plants are tinted with the selection's colour.
 */

import * as THREE from 'three';
import { pixelsPerMetre, type LodCamera } from './lod';
import { addedKind, chooseLevels, LEVELS, placementOf, prototype, prototypeKey, screenSize, triangles, type BuiltinPlantKind, type MeshData, type PlantInstance, type PlantKind, type Placement, type Prototype } from './vegetation';
import { plantSourceOf } from './plantSources';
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

/** A prototype's meshes at each level, made once. */
interface ProtoMeshes { proto: Prototype; levels: { wood: THREE.BufferGeometry | null; leaves: THREE.BufferGeometry; tris: number }[] }

/** One prototype at one level: its bark and its foliage, instanced. */
interface Batch { wood: THREE.InstancedMesh | null; leaves: THREE.InstancedMesh; capacity: number }

interface Placed { plant: PlantInstance; place: Placement; matrix: THREE.Matrix4; key: string }

export interface VegetationStats { plants: number; triangles: number; batches: number; levels: [number, number, number] }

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
  last: VegetationStats = { plants: 0, triangles: 0, batches: 0, levels: [0, 0, 0] };

  constructor() {
    this.group.name = 'vegetation';
  }

  /** A planting's plants (its reply read by plantsOf), in place of what it had; none takes it out. */
  set(node: string, plants: PlantInstance[]): void {
    if (!plants.length) { if (this.byNode.delete(node)) this.dirty = true; return; }
    this.byNode.set(node, plants.map((plant) => {
      const place = placementOf(plant);
      const s = place.scale;
      const matrix = new THREE.Matrix4().compose(new THREE.Vector3(plant.x, plant.y, plant.z), new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 0, 1), place.turn), new THREE.Vector3(s, s, s));
      return { plant, place, matrix, key: prototypeKey(plant.species.kind, plant.species.height, plant.species.crown, place.variant, plant.species.color) };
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

  private meshesOf(key: string, plant: PlantInstance, variant: number): ProtoMeshes {
    let pm = this.protos.get(key);
    if (!pm) {
      const proto = prototype(plant.species.kind, plant.species.height, plant.species.crown, variant, plant.species.color);
      pm = { proto, levels: proto.levels.map((l) => ({ wood: l.wood && l.wood.indices.length ? geometryOf(l.wood) : null, leaves: geometryOf(l.leaves), tris: triangles(l.wood) + triangles(l.leaves) })) };
      this.protos.set(key, pm);
    }
    return pm;
  }

  /** The triangles a plant costs at a level (its prototype made when first asked). */
  private cost(p: Placed, level: number): number {
    return this.meshesOf(p.key, p.plant, p.place.variant).levels[level].tris;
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
    const levels = chooseLevels(px, kinds, (i, l) => this.cost(this.placed[i], l));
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
      const k = `${this.placed[i].key}#${this.levels[i]}`;
      let g = groups.get(k);
      if (!g) groups.set(k, (g = []));
      g.push(i);
    }
    const colour = new THREE.Color(), bark = new THREE.Color();
    let tris = 0;
    const counts: [number, number, number] = [0, 0, 0];
    for (const [k, b] of this.batches) if (!groups.has(k)) { b.leaves.count = 0; if (b.wood) b.wood.count = 0; }
    for (const [k, idx] of groups) {
      const level = Number(k.slice(k.lastIndexOf('#') + 1));
      const first = this.placed[idx[0]];
      const pm = this.meshesOf(first.key, first.plant, first.place.variant);
      const b = this.batch(k, pm, level, idx.length, first.plant.species.kind);
      idx.forEach((i, j) => {
        const p = this.placed[i];
        b.leaves.setMatrixAt(j, p.matrix);
        colour.set(leafColour(p.plant));
        colour.r *= p.place.tint[0]; colour.g *= p.place.tint[1]; colour.b *= p.place.tint[2];
        bark.set(barkOf(p.plant.species.kind)).multiplyScalar(p.place.tint[1]);
        if (this.selected.has(p.plant.node)) { colour.lerp(this.selColour, 0.65); bark.lerp(this.selColour, 0.65); }
        b.leaves.setColorAt(j, colour);
        if (b.wood) { b.wood.setMatrixAt(j, p.matrix); b.wood.setColorAt(j, bark); }
        tris += pm.levels[level].tris;
        counts[level]++;
      });
      for (const m of [b.leaves, b.wood]) {
        if (!m) continue;
        m.count = idx.length;
        m.instanceMatrix.needsUpdate = true;
        if (m.instanceColor) m.instanceColor.needsUpdate = true;
        m.computeBoundingSphere();
      }
    }
    this.last = { plants: this.placed.length, triangles: tris, batches: [...groups.keys()].length, levels: counts };
  }

  private batch(key: string, pm: ProtoMeshes, level: number, need: number, kind: PlantKind): Batch {
    let b = this.batches.get(key);
    if (b && b.capacity >= need) return b;
    if (b) { this.group.remove(b.leaves); b.leaves.dispose(); if (b.wood) { this.group.remove(b.wood); b.wood.dispose(); } }
    const capacity = Math.max(8, 1 << Math.ceil(Math.log2(need)));
    const lv = pm.levels[level];
    const plain = plainLeaves(kind);
    const leaves = new THREE.InstancedMesh(lv.leaves, plain ? grassMaterial() : foliageMaterial(), capacity);
    leaves.castShadow = kind !== 'ground';
    leaves.receiveShadow = true;
    // The occlusion pass draws faces whole (its own material): the cards would be squares in it.
    leaves.userData.noAo = true;
    const wood = lv.wood ? new THREE.InstancedMesh(lv.wood, woodMaterial(), capacity) : null;
    if (wood) { wood.castShadow = wood.receiveShadow = true; }
    for (const m of [leaves, wood]) {
      if (!m) continue;
      m.raycast = () => undefined;
      m.userData.vegetation = true;
      m.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
      m.setColorAt(0, new THREE.Color(1, 1, 1));
      this.group.add(m);
    }
    b = { leaves, wood, capacity };
    this.batches.set(key, b);
    return b;
  }

  /**
   * Every plant for the path tracer (docs/plan-render.md, S4): one step finer than the live view draws it (the plant
   * itself wherever the view draws its lighter copy), each with its own colour.
   */
  traceInstances(): TraceInstance[] {
    const out: TraceInstance[] = [];
    if (!this.group.visible) return out;
    const colour = new THREE.Color(), bark = new THREE.Color();
    for (let i = 0; i < this.placed.length; i++) {
      const p = this.placed[i];
      const level = Math.max(0, (this.levels[i] ?? 1) - 1);
      const pm = this.meshesOf(p.key, p.plant, p.place.variant);
      const lv = pm.levels[level];
      colour.set(leafColour(p.plant));
      colour.r *= p.place.tint[0]; colour.g *= p.place.tint[1]; colour.b *= p.place.tint[2];
      bark.set(barkOf(p.plant.species.kind)).multiplyScalar(p.place.tint[1]);
      out.push({ geometry: lv.leaves, material: plainLeaves(p.plant.species.kind) ? grassMaterial() : foliageMaterial(), matrix: p.matrix, colour: colour.clone() });
      if (lv.wood) out.push({ geometry: lv.wood, material: woodMaterial(), matrix: p.matrix, colour: bark.clone() });
    }
    return out;
  }

  /** How many plants there are (shown or not). */
  get size(): number { let n = 0; for (const l of this.byNode.values()) n += l.length; return n; }

  dispose(): void {
    for (const b of this.batches.values()) { b.leaves.dispose(); b.wood?.dispose(); }
    this.batches.clear();
    for (const pm of this.protos.values()) for (const l of pm.levels) { l.leaves.dispose(); l.wood?.dispose(); }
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
