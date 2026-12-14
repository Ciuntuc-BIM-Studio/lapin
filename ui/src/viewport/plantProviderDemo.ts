/**
 * A development-only plant provider (SDK 1.5, plantProviders.ts) to see the swap in the realistic view: the broadleaf and fruit
 * trees become stylised lollipop trees (a trunk and a faceted crown, made Y up as most libraries make them), each a little
 * late, as a real generator is. Its crown's material copies three's light loop into its shader as TreeGen does (the case
 * Lapin's lighting adopts) and is metal (the case the path tracer's stand-in fixes). On with localStorage
 * `lapin.dev.plantProvider` = `1` before the 3D view opens; Viewport3D imports it only under `import.meta.env.DEV`, so no
 * build carries it.
 */

import * as THREE from 'three';
import { addPlantProvider, type PlantLevel, type PlantProvider } from './plantProviders';

/** The light loop as this module found it when it loaded (TreeGen reads it so: a copy, not the include). */
const LOOP = THREE.ShaderChunk.lights_fragment_begin;

function crownMaterial(): THREE.MeshStandardMaterial {
  const m = new THREE.MeshStandardMaterial({ color: '#ffffff', roughness: 0.6, metalness: 1, flatShading: true });
  m.onBeforeCompile = (shader) => {
    shader.fragmentShader = shader.fragmentShader.replace('#include <lights_fragment_begin>', LOOP);
  };
  m.customProgramCacheKey = () => 'lapin-demo-crown';
  return m;
}

function level(detail: number, seed: number): PlantLevel {
  const rnd = (k: number) => ((Math.sin(seed * 12.9898 + k * 78.233) * 43758.5453) % 1 + 1) % 1;
  const trunk = new THREE.CylinderGeometry(0.12, 0.2, 2.4, 6 + detail * 2).translate(0, 1.2, 0);
  const crown = new THREE.IcosahedronGeometry(1.6 + rnd(1) * 0.6, detail).scale(1, 1.2 + rnd(2) * 0.4, 1).translate(0, 3.6, 0);
  return {
    parts: [
      { geometry: crown, material: crownMaterial(), role: 'leaves' },
      { geometry: trunk, material: new THREE.MeshStandardMaterial({ color: '#8a7a6a', roughness: 0.9 }), role: 'wood' },
    ],
  };
}

let installed = false;

export function installDemoPlantProvider(): void {
  let on = false;
  try { on = localStorage.getItem('lapin.dev.plantProvider') === '1'; } catch { /* no storage */ }
  if (!on || installed) return;
  installed = true;
  const provider: PlantProvider = {
    id: 'lapin.dev.lollipop',
    seeds: 4,
    accepts: (s) => s.kind === 'broadleaf' || s.kind === 'fruit',
    prototype: ({ seed, signal }) => new Promise((resolve) => {
      const t = setTimeout(() => resolve({ up: 'y', levels: [level(2, seed), level(1, seed)] }), 700);
      signal.addEventListener('abort', () => { clearTimeout(t); resolve(null); });
    }),
  };
  const remove = addPlantProvider(provider);
  (globalThis as unknown as { __lapinDemoPlants?: () => void }).__lapinDemoPlants = remove;
  console.info('Lapin (dev): the lollipop plant provider is on; __lapinDemoPlants() takes it out.');
}
