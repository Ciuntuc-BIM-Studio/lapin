/**
 * Light kept to its room and light bounced in the rooms, the GPU's part (the rules and the order: roomLight.ts).
 *
 * - The shader: three's light loop with two additions, installed once into its shader chunks for every lit material (the
 *   standard, physical, Lambert, Phong and toon ones). (1) Each point, spot and panel light's colour times its box test
 *   (`lapinInBox`), the boxes held in uniform arrays every material shares (one Float32Array a uniform, which three's
 *   uniform cloning hands on by reference; the boxes cost no texture). All boxes empty, every light is as it was. (2) The
 *   bounced light, read where three reads its light probe grids: the irradiance volume rides on three's own mechanism (an
 *   object marked `isLightProbeGrid` in the scene), so its one 3D texture and its code are compiled into the shaders only
 *   while it is in the scene; without it (the drawing, no bounced light, no lamps) the shaders are three's own.
 * - The bake: a probe is a 16 px cube drawn with the view's lights (and the bounced light of the pass before), its light
 *   reduced to L1 harmonics by a small shader into three texels of the atlas (a WebGL 3D render target, half float).
 */

import * as THREE from 'three';
import { assignSlots, type ProbeRoom, type Vec3 } from './probes';
import { atlasSize, GI_ROOMS, giGrid, GiQueue, lightBoxes as lightBoxesInto, roomTable, ROOM_FADE, slotOrigin, type GiBudget, type GiGrid } from './roomLight';
import type { Bounce } from './render3d';

/** The most lights of a kind the boxes hold (lights3d.ts CAPS: 4 + 16 spots, 16 points, 4 panels). */
const MAX_SPOTS = 20, MAX_POINTS = 16, MAX_RECTS = 4;

/** The uniforms every lit material shares (by reference): the lights' boxes, the bounced light's room table. */
export const ROOM_UNIFORMS = {
  lapinPointLo: new Float32Array(4 * MAX_POINTS), lapinPointHi: new Float32Array(4 * MAX_POINTS),
  lapinSpotLo: new Float32Array(4 * MAX_SPOTS), lapinSpotHi: new Float32Array(4 * MAX_SPOTS),
  lapinRectLo: new Float32Array(4 * MAX_RECTS), lapinRectHi: new Float32Array(4 * MAX_RECTS),
  lapinRoomLo: new Float32Array(4 * GI_ROOMS), lapinRoomHi: new Float32Array(4 * GI_ROOMS), lapinRoomGrid: new Float32Array(4 * GI_ROOMS),
  /** Rooms in the table, the mode (1 add, 2 in place of the sky's light), the atlas's width and height. */
  lapinGI: new Float32Array(4),
};

const PARS = /* glsl */ `
float lapinInBox( vec3 p, vec4 lo, vec4 hi ) {
	if ( lo.w < 0.5 ) return 1.0;
	vec3 d = max( lo.xyz - p, p - hi.xyz );
	return 1.0 - smoothstep( 0.0, ${ROOM_FADE.toFixed(3)}, max( d.x, max( d.y, d.z ) ) );
}
#if NUM_POINT_LIGHTS > 0
uniform vec4 lapinPointLo[ NUM_POINT_LIGHTS ];
uniform vec4 lapinPointHi[ NUM_POINT_LIGHTS ];
#endif
#if NUM_SPOT_LIGHTS > 0
uniform vec4 lapinSpotLo[ NUM_SPOT_LIGHTS ];
uniform vec4 lapinSpotHi[ NUM_SPOT_LIGHTS ];
#endif
#if NUM_RECT_AREA_LIGHTS > 0
uniform vec4 lapinRectLo[ NUM_RECT_AREA_LIGHTS ];
uniform vec4 lapinRectHi[ NUM_RECT_AREA_LIGHTS ];
#endif
#if NUM_LIGHT_PROBE_GRIDS > 0
uniform vec4 lapinRoomLo[ ${GI_ROOMS} ];
uniform vec4 lapinRoomHi[ ${GI_ROOMS} ];
uniform vec4 lapinRoomGrid[ ${GI_ROOMS} ];
uniform vec4 lapinGI;
vec3 lapinRoomIrradiance( int r, vec3 q, vec3 n ) {
	vec4 lo = lapinRoomLo[ r ], hi = lapinRoomHi[ r ], g = lapinRoomGrid[ r ];
	vec2 t = clamp( ( q.xy - lo.xy ) / max( hi.xy - lo.xy, vec2( 1e-3 ) ), 0.0, 1.0 ) * g.zw;
	vec2 uv = ( g.xy + clamp( t, vec2( 0.5 ), g.zw - 0.5 ) ) / lapinGI.zw;
	vec4 s0 = texture( probesSH[ 0 ], vec3( uv, 0.5 / 3.0 ) );
	vec4 s1 = texture( probesSH[ 0 ], vec3( uv, 1.5 / 3.0 ) );
	vec4 s2 = texture( probesSH[ 0 ], vec3( uv, 2.5 / 3.0 ) );
	vec3 c1 = vec3( s0.a, s1.rg ), c2 = vec3( s1.ba, s2.r ), c3 = s2.gba;
	return max( s0.rgb * 0.886227 + 1.023328 * ( c1 * n.y + c2 * n.z + c3 * n.x ), vec3( 0.0 ) );
}
#endif
`;

const GI = /* glsl */ `
	#if NUM_LIGHT_PROBE_GRIDS > 0
	{
		vec3 lapinN = transformNormalByInverseViewMatrix( geometryNormal, viewMatrix );
		vec3 lapinQ = lapinWorld + lapinN * 0.1;
		int lapinRoom = - 1;
		for ( int r = 0; r < ${GI_ROOMS}; r ++ ) {
			if ( float( r ) >= lapinGI.x ) break;
			if ( all( greaterThanEqual( lapinQ, lapinRoomLo[ r ].xyz ) ) && all( lessThanEqual( lapinQ, lapinRoomHi[ r ].xyz ) ) ) { lapinRoom = r; break; }
		}
		if ( lapinRoom >= 0 ) {
			vec3 lapinE = lapinRoomIrradiance( lapinRoom, lapinQ, lapinN );
			if ( lapinGI.y > 1.5 ) { irradiance = lapinE; lapinSkyKeep = 0.0; } else { irradiance += lapinE; }
		}
	}
	#endif
`;

let installed: boolean | null = null;

/** The line that starts three's light loop (lights_fragment_begin), where Lapin's additions begin. */
const LIGHTS_START = 'vec3 geometryPosition = - vViewPosition;';
/** Defined by Lapin's light loop: what follows it (lights_fragment_end) reads `lapinSkyKeep` only when it is there. */
const LIGHTS_MARK = 'LAPIN_LIGHTS';

/**
 * Lapin's additions written into a text holding three's light loop: the chunk itself, or a whole fragment shader into which a
 * library copied the chunk (a plant provider's leaves: TreeGen copies `lights_fragment_begin` when it loads, before Lapin's
 * additions are installed, and edits its copy). The loop's anchors must each be there once; null when they are not (the text
 * is then left as it was: it compiles, its lamps not kept to their rooms and without the bounced light).
 */
export function patchLightsBegin(text: string): string | null {
  const start = text.indexOf(LIGHTS_START);
  if (start < 0) return null;
  const swaps: [string, string][] = [
    [LIGHTS_START, `${LIGHTS_START}\n#define ${LIGHTS_MARK}\nvec3 lapinWorld = ( ( vec4( geometryPosition, 1.0 ) - viewMatrix[ 3 ] ) * viewMatrix ).xyz;\nfloat lapinSkyKeep = 1.0;`],
    ['getPointLightInfo( pointLight, geometryPosition, directLight );', 'getPointLightInfo( pointLight, geometryPosition, directLight );\n\t\tdirectLight.color *= lapinInBox( lapinWorld, lapinPointLo[ i ], lapinPointHi[ i ] );'],
    ['getSpotLightInfo( spotLight, geometryPosition, directLight );', 'getSpotLightInfo( spotLight, geometryPosition, directLight );\n\t\tdirectLight.color *= lapinInBox( lapinWorld, lapinSpotLo[ i ], lapinSpotHi[ i ] );'],
    ['rectAreaLight = rectAreaLights[ i ];', 'rectAreaLight = rectAreaLights[ i ];\n\t\trectAreaLight.color *= lapinInBox( lapinWorld, lapinRectLo[ i ], lapinRectHi[ i ] );'],
  ];
  const gridStart = text.indexOf('\t#if NUM_LIGHT_PROBE_GRIDS > 0', start);
  const gridEnd = gridStart < 0 ? -1 : text.indexOf('\t#endif', text.indexOf('#pragma unroll_loop_end', text.indexOf('getLightProbeGridIrradiance', gridStart)));
  if (gridStart < 0 || gridEnd < 0 || swaps.some(([a]) => text.split(a).length !== 2)) return null;
  let b = text.slice(0, gridStart) + GI + text.slice(gridEnd + '\t#endif'.length);
  for (const [a, z] of swaps) b = b.replace(a, z);
  return b;
}

/**
 * A fragment shader as Lapin's lighting needs it once a material's own hook has run: a copy of three's light loop that the
 * hook wrote in (in place of the `#include`, which three fills with Lapin's chunk) given Lapin's additions too, when the
 * shader still takes three's light declarations (where Lapin's are). Left as it is when it still includes the loop, has the
 * additions already, or they are not installed.
 */
export function lightsInShader(fragment: string): string {
  if (!installed || fragment.includes('#include <lights_fragment_begin>') || fragment.includes(LIGHTS_MARK) || !fragment.includes('#include <lights_pars_begin>')) return fragment;
  return patchLightsBegin(fragment) ?? fragment;
}

type Hook = THREE.Material['onBeforeCompile'];

/**
 * A material from elsewhere (a plant provider's, SDK 1.5) compiled with Lapin's lighting: after its own onBeforeCompile (kept
 * even when its library sets another later, as TreeGen's wind does), a light loop it copied gets Lapin's additions
 * (lightsInShader). Its program cache key stays its own, with a mark, so two such materials never share a program.
 */
export function adoptLighting(m: THREE.Material): void {
  if (m.userData.lapinLights) return;
  m.userData.lapinLights = true;
  const base = THREE.Material.prototype.customProgramCacheKey;
  let hook: Hook = m.onBeforeCompile;
  let key: () => string = m.customProgramCacheKey;
  const wrapped: Hook = function (this: THREE.Material, shader, renderer) {
    hook.call(this, shader, renderer);
    shader.fragmentShader = lightsInShader(shader.fragmentShader);
  };
  const keyed = function (this: THREE.Material) { return `${key === base ? hook.toString() : key.call(this)}|lapin-lights`; };
  Object.defineProperty(m, 'onBeforeCompile', { configurable: true, get: () => wrapped, set: (f: Hook) => { hook = f; } });
  Object.defineProperty(m, 'customProgramCacheKey', { configurable: true, get: () => keyed, set: (f: () => string) => { key = f; } });
}

/** Whether three's chunks took the additions (once for the page; false if three's text changed under them: the view as before). */
export function installRoomLight(): boolean {
  if (installed != null) return installed;
  const C = THREE.ShaderChunk as unknown as Record<string, string>;
  const begin = C.lights_fragment_begin, end = C.lights_fragment_end;
  const b = patchLightsBegin(begin);
  if (!b || !C.lights_pars_begin) {
    console.warn('Lapin: three\'s light chunks changed; lamps light through walls and the bounced light is off.');
    return (installed = false);
  }
  C.lights_fragment_begin = b;
  // Read only after Lapin's own loop (its mark defined): a library's copy of three's loop taken before these additions, and
  // not adopted, still compiles (the TreeGen spike's leaf shader failed on an undeclared lapinSkyKeep).
  C.lights_fragment_end = `#if defined( RE_IndirectDiffuse ) && defined( ${LIGHTS_MARK} )\n\tiblIrradiance *= lapinSkyKeep;\n#endif\n` + end;
  C.lights_pars_begin = C.lights_pars_begin + PARS;
  const lib = THREE.ShaderLib as unknown as Record<string, { uniforms: Record<string, THREE.IUniform> }>;
  for (const id of ['standard', 'physical', 'lambert', 'phong', 'toon'])
    for (const [k, v] of Object.entries(ROOM_UNIFORMS)) lib[id].uniforms[k] = { value: v };
  return (installed = true);
}

/** The pool order three lays a kind of light in its arrays: with shadows first (three sorts them so), then the rest, each as made. */
export interface PooledLights {
  spots: ({ position: Vec3; shadowed: boolean } | null)[];
  points: ({ position: Vec3; shadowed: boolean } | null)[];
  rects: ({ position: Vec3; shadowed: boolean } | null)[];
}

/** The SH projection of a probe's cube into one of the atlas's three layers (the shader for the bake). */
function projectMaterial(size: number): THREE.ShaderMaterial {
  return new THREE.ShaderMaterial({
    depthTest: false,
    depthWrite: false,
    defines: { CUBE: size },
    uniforms: { cube: { value: null }, layer: { value: 0 } },
    vertexShader: 'void main() { gl_Position = vec4( position.xy, 0.0, 1.0 ); }',
    fragmentShader: /* glsl */ `
uniform samplerCube cube;
uniform int layer;
void main() {
	vec3 c0 = vec3( 0.0 ), c1 = vec3( 0.0 ), c2 = vec3( 0.0 ), c3 = vec3( 0.0 );
	float total = 0.0;
	float px = 2.0 / float( CUBE );
	for ( int face = 0; face < 6; face ++ ) {
		for ( int j = 0; j < CUBE; j ++ ) {
			for ( int i = 0; i < CUBE; i ++ ) {
				float a = ( float( i ) + 0.5 ) * px - 1.0, b = ( float( j ) + 0.5 ) * px - 1.0;
				vec3 d = face == 0 ? vec3( 1.0, a, b ) : face == 1 ? vec3( - 1.0, a, b ) : face == 2 ? vec3( a, 1.0, b ) : face == 3 ? vec3( a, - 1.0, b ) : face == 4 ? vec3( a, b, 1.0 ) : vec3( a, b, - 1.0 );
				float l2 = dot( d, d );
				float w = 1.0 / ( l2 * sqrt( l2 ) );
				vec3 n = d * inversesqrt( l2 );
				vec3 L = textureCube( cube, d ).rgb * w;
				c0 += L * 0.282095;
				c1 += L * 0.488603 * n.y;
				c2 += L * 0.488603 * n.z;
				c3 += L * 0.488603 * n.x;
				total += w;
			}
		}
	}
	float k = 4.0 * 3.14159265 / total;
	c0 *= k; c1 *= k; c2 *= k; c3 *= k;
	gl_FragColor = layer == 0 ? vec4( c0, c1.r ) : layer == 1 ? vec4( c1.gb, c2.rg ) : vec4( c2.b, c3 );
}`,
  });
}

/** What a bake hides and lights round a probe (as the reflection probes' capture, plus the mode's light): the restore after. */
export type GiPrepare = (mode: Bounce) => () => void;

/** The bounced light's state, for the view's corner and the guide's checks. */
export interface GiStats { rooms: number; baked: number; waiting: number; on: boolean }

/** An irradiance volume three draws as one of its light probe grids: the atlas, the table in ROOM_UNIFORMS. */
class Volume extends THREE.Light {
  readonly isLightProbeGrid = true;
  texture: THREE.Texture | null = null;
  readonly boundingBox = new THREE.Box3(new THREE.Vector3(-1e5, -1e5, -1e5), new THREE.Vector3(1e5, 1e5, 1e5));
  readonly resolution = new THREE.Vector3(1, 1, 3);
  priority = 0;
  constructor() { super(0xffffff, 1); this.name = 'bounced-light'; }
}

/**
 * The rooms' light of one 3D view: the lamps' boxes each frame (`boxes`), and the bounced light's probes (`configure` by
 * the profile and the mode, `setRooms` when the rooms change, `stale` when the light does, `step` each frame before the
 * view is drawn: true while there is more to bake).
 */
export class RoomLight {
  readonly on: boolean;
  private rooms: ProbeRoom[] = [];
  private byId = new Map<string, ProbeRoom>();
  private grids = new Map<string, GiGrid>();
  private budget: GiBudget | null = null;
  private mode: Bounce = 'off';
  private active = false;
  private slots: (string | null)[] = [];
  private queue = new GiQueue();
  private readonly volume = new Volume();
  private atlas: THREE.WebGL3DRenderTarget | null = null;
  private cube: THREE.WebGLCubeRenderTarget | null = null;
  private cubeCamera: THREE.CubeCamera | null = null;
  private project: THREE.ShaderMaterial | null = null;
  private readonly quad: THREE.Mesh;
  private readonly quadCamera = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 1);
  private failed = false;

  constructor(private readonly renderer: THREE.WebGLRenderer, private readonly scene: THREE.Scene) {
    this.on = installRoomLight();
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(new Float32Array([-1, -1, 0, 3, -1, 0, -1, 3, 0]), 3));
    this.quad = new THREE.Mesh(g);
    this.quad.frustumCulled = false;
  }

  /** The lights drawn now, in three's order: each unshadowed one kept to its room's box. */
  boxes(lights: PooledLights): void {
    if (!this.on) return;
    const u = ROOM_UNIFORMS;
    lightBoxesInto(lights.points, this.rooms, u.lapinPointLo, u.lapinPointHi);
    lightBoxesInto(lights.spots, this.rooms, u.lapinSpotLo, u.lapinSpotHi);
    lightBoxesInto(lights.rects, this.rooms, u.lapinRectLo, u.lapinRectHi);
  }

  /** The rooms now (the view's `IfcSpace` volumes); a room whose box changed is baked anew. */
  setRooms(rooms: ProbeRoom[]): void {
    const before = this.byId;
    this.rooms = rooms;
    this.byId = new Map(rooms.map((r) => [r.id, r]));
    for (let i = 0; i < this.slots.length; i++) {
      const k = this.slots[i];
      if (k == null) continue;
      const a = before.get(k), b = this.byId.get(k);
      if (!a || !b || a.min.join() !== b.min.join() || a.max.join() !== b.max.join()) { this.slots[i] = null; this.queue.set(i, null); }
    }
    this.grids.clear();
    this.queue.stale();
  }

  /** The bounced light's budget (null: none, the drawing) and mode; the atlas made again when the slots change. */
  configure(budget: GiBudget | null, mode: Bounce): void {
    const same = this.budget && budget && this.budget.rooms === budget.rooms && this.budget.spacing === budget.spacing && this.budget.cube === budget.cube && this.budget.passes === budget.passes;
    const modeChanged = mode !== this.mode;
    this.mode = mode;
    if (!same) {
      this.budget = budget;
      this.atlas?.dispose(); this.atlas = null;
      this.cube?.dispose(); this.cube = null;
      this.project?.dispose(); this.project = null;
      this.cubeCamera = null;
      this.slots = [];
      this.grids.clear();
      this.queue = new GiQueue(budget?.passes ?? 1);
      if (budget && this.on && !this.failed) {
        const [w, h, d] = atlasSize(budget.rooms);
        this.atlas = new THREE.WebGL3DRenderTarget(w, h, d, { type: THREE.HalfFloatType, depthBuffer: false, generateMipmaps: false, minFilter: THREE.LinearFilter, magFilter: THREE.LinearFilter });
        this.atlas.texture.wrapR = THREE.ClampToEdgeWrapping;
        this.cube = new THREE.WebGLCubeRenderTarget(budget.cube, { type: THREE.HalfFloatType, generateMipmaps: false, minFilter: THREE.LinearFilter });
        this.cubeCamera = new THREE.CubeCamera(0.05, 500, this.cube);
        this.project = projectMaterial(budget.cube);
        this.volume.texture = this.atlas.texture;
        this.volume.resolution.set(w, h, d);
        ROOM_UNIFORMS.lapinGI.set([0, 1, w, h]);
      }
    } else if (modeChanged) {
      // Another mode: every room baked again with what it now takes in; until then none is shown (its light was the other mode's).
      for (let i = 0; i < this.slots.length; i++) if (this.slots[i] != null) { this.queue.set(i, null); this.slots[i] = null; }
    }
  }

  /** The light changed (a lamp, the sun in the 'all' mode, the night, the model): every room baked again, its light shown meanwhile. */
  stale(): void { this.queue.stale(); }

  /**
   * The light changed a lot (roomLight.ts nightJump: day to night or back): every room let go and baked from nothing, none
   * shown until baked. Baked over its old light instead, the second pass would carry the old light into the new one.
   */
  restart(): void {
    for (let i = 0; i < this.slots.length; i++) if (this.slots[i] != null) { this.queue.set(i, null); this.slots[i] = null; }
    ROOM_UNIFORMS.lapinGI[0] = 0;
  }

  stats(): GiStats {
    const c = this.queue.counts();
    return { rooms: this.slots.filter((k) => k != null).length, baked: c.baked, waiting: c.waiting, on: this.active };
  }

  /**
   * Before a frame: whether the bounced light is on (`wanted`: the mode and the lamps), the slots given to the rooms nearest
   * the eye, a few probes baked, the table set. True while more is to bake. `hold` (the camera moving, decision 3552): turned
   * on or off as asked, but the rooms' slots and their light kept as they are, nothing baked until the camera stops.
   */
  step(eye: Vec3, wanted: boolean, prepare: GiPrepare, hold = false): boolean {
    const budget = this.budget;
    const on = wanted && !!budget && this.on && !this.failed && !!this.atlas && this.mode !== 'off';
    if (on !== this.active) {
      this.active = on;
      // In the scene or out: three compiles the shaders with the volume's code or without it.
      if (on) this.scene.add(this.volume); else this.scene.remove(this.volume);
    }
    if (!on || !budget) { ROOM_UNIFORMS.lapinGI[0] = 0; return false; }
    if (hold) return false;
    try {
      const slots = assignSlots(this.slots, this.rooms.map((r) => ({ key: r.id, min: r.min, max: r.max })), eye, budget.rooms);
      for (let i = 0; i < slots.length; i++) {
        if (slots[i] === (this.slots[i] ?? null)) continue;
        const r = slots[i] != null ? this.byId.get(slots[i]!) : undefined;
        const g = r ? this.gridOf(r) : null;
        this.queue.set(i, r ? [(r.min[0] + r.max[0]) / 2, (r.min[1] + r.max[1]) / 2, (r.min[2] + r.max[2]) / 2] : null, g ? g.nx * g.ny : 0);
      }
      this.slots = slots;
      const steps = this.queue.next(eye, budget.perFrame);
      if (steps.length) {
        const restore = prepare(this.mode);
        try { for (const s of steps) this.bake(s.slot, s.cell); } finally { restore(); }
      }
      this.table();
      return this.queue.pending;
    } catch (e) {
      console.warn('The bounced light is off:', e);
      this.failed = true;
      this.scene.remove(this.volume);
      this.active = false;
      ROOM_UNIFORMS.lapinGI[0] = 0;
      return false;
    }
  }

  private gridOf(r: ProbeRoom): GiGrid {
    let g = this.grids.get(r.id);
    if (!g) { g = giGrid(r, this.budget!.spacing); this.grids.set(r.id, g); }
    return g;
  }

  private table(): void {
    const entries: { room: ProbeRoom; slot: number; grid: GiGrid }[] = [];
    for (let i = 0; i < this.slots.length; i++) {
      const r = this.slots[i] != null ? this.byId.get(this.slots[i]!) : undefined;
      if (r && this.queue.baked(i)) entries.push({ room: r, slot: i, grid: this.gridOf(r) });
    }
    const u = ROOM_UNIFORMS;
    u.lapinGI[0] = roomTable(entries, u.lapinRoomLo, u.lapinRoomHi, u.lapinRoomGrid);
    u.lapinGI[1] = this.mode === 'all' ? 2 : 1;
  }

  /** One probe: its cube drawn (the shadows the frame's own), its harmonics into its slot's texels. */
  private bake(slot: number, cell: number): void {
    const r = this.renderer, cam = this.cubeCamera!, room = this.byId.get(this.slots[slot] ?? '');
    if (!room) return;
    const g = this.gridOf(room);
    const at = g.at[cell];
    if (!at) return;
    cam.position.set(at[0], at[1], at[2]);
    cam.updateMatrixWorld(true);
    const target = r.getRenderTarget(), face0 = r.getActiveCubeFace(), level0 = r.getActiveMipmapLevel();
    const shadows = r.shadowMap.autoUpdate, autoClear = r.autoClear, clipping = r.clippingPlanes;
    r.shadowMap.autoUpdate = false;
    try {
      cam.update(r, this.scene);
      const [x0, y0] = slotOrigin(slot);
      const x = x0 + (cell % g.nx), y = y0 + Math.floor(cell / g.nx);
      const atlas = this.atlas!, mat = this.project!;
      mat.uniforms.cube.value = this.cube!.texture;
      this.quad.material = mat;
      r.autoClear = false;
      r.clippingPlanes = [];
      atlas.viewport.set(x, y, 1, 1);
      for (let layer = 0; layer < 3; layer++) {
        mat.uniforms.layer.value = layer;
        r.setRenderTarget(atlas, layer);
        r.render(this.quad, this.quadCamera);
      }
    } finally {
      this.atlas?.viewport.set(0, 0, this.atlas.width, this.atlas.height);
      r.shadowMap.autoUpdate = shadows;
      r.autoClear = autoClear;
      r.clippingPlanes = clipping;
      r.setRenderTarget(target, face0, level0);
    }
  }

  dispose(): void {
    this.scene.remove(this.volume);
    ROOM_UNIFORMS.lapinGI[0] = 0;
    for (const a of Object.values(ROOM_UNIFORMS)) if (a !== ROOM_UNIFORMS.lapinGI) a.fill(0);
    this.atlas?.dispose();
    this.cube?.dispose();
    this.project?.dispose();
    this.quad.geometry.dispose();
  }
}

