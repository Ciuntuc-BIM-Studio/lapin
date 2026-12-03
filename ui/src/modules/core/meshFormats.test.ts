import { describe, expect, it } from 'vitest';
import { BUILT_IN_FORMATS, honours, loadMeshFormats, meshFormatChoices, type MeshFormatDto } from './meshFormats';

const gltf = ['lights', 'cameras', 'sun', 'edges', 'textures', 'pointClouds'] as const;

/** What an engine with the hook answers: Lapin's own in its order, then a format an extension registered. */
const ENGINE: MeshFormatDto[] = [
  { id: 'glb', name: 'GLB', extensions: ['glb'], binary: true, options: [...gltf], builtIn: true },
  { id: 'gltf', name: 'glTF', extensions: ['gltf'], binary: false, options: [...gltf], builtIn: true },
  { id: 'usdz', name: 'USDZ', extensions: ['usdz'], binary: true, options: ['edges', 'textures'], builtIn: true },
  { id: 'usda', name: 'USDA', extensions: ['usda'], binary: false, options: ['edges'], builtIn: true },
  { id: 'dae', name: 'COLLADA', extensions: ['dae'], binary: false, options: ['edges'], builtIn: true },
  { id: 'obj', name: 'OBJ + MTL', extensions: ['zip'], binary: true, options: ['textures'], builtIn: true },
  { id: 'frag', name: 'Fragments', extensions: ['frag'], binary: true, options: [], builtIn: true },
  { id: 'bos', name: 'BIM Open Schema', extensions: ['bos'], binary: true, options: [], builtIn: true },
  { id: 'fbx', name: 'FBX (D5 Render)', extensions: ['fbx'], binary: true, options: ['lights', 'cameras', 'textures'], builtIn: false, from: 'fbx' },
];

describe('Export 3D formats (mesh.formats)', () => {
  it('takes the list from the query: Lapin\'s own in order with their labels, then the registered one by its name', async () => {
    const asked: string[] = [];
    const formats = await loadMeshFormats(async (m) => { asked.push(m); return ENGINE; });
    expect(asked).toEqual(['mesh.formats']);
    expect(formats.map((f) => f.id)).toEqual(['glb', 'gltf', 'usdz', 'usda', 'dae', 'obj', 'fbx']);
    expect(formats.slice(0, 6).map((f) => f.label)).toEqual(BUILT_IN_FORMATS.map((f) => f.label));
    const fbx = formats[6];
    expect(fbx).toMatchObject({ label: 'FBX (D5 Render) (.fbx)', ext: 'fbx', builtIn: false });
    expect(honours(formats, 'fbx', 'textures')).toBe(true);
    expect(honours(formats, 'fbx', 'edges')).toBe(false);
    expect(formats.find((f) => f.id === 'obj')?.ext).toBe('zip');
  });

  it('falls back to Lapin\'s own list when the engine has no mesh.formats', async () => {
    const formats = await loadMeshFormats(async () => { throw new Error('Unknown method mesh.formats.'); });
    expect(formats).toBe(BUILT_IN_FORMATS);
    expect(meshFormatChoices(null)).toBe(BUILT_IN_FORMATS);
    expect(formats.map((f) => f.id)).toEqual(['glb', 'gltf', 'usdz', 'usda', 'dae', 'obj']);
  });

  it('greys what a format does not carry: edges in OBJ, point clouds outside glTF', () => {
    const formats = meshFormatChoices(ENGINE);
    expect(honours(formats, 'glb', 'pointClouds')).toBe(true);
    expect(honours(formats, 'usdz', 'pointClouds')).toBe(false);
    expect(honours(formats, 'obj', 'edges')).toBe(false);
    expect(honours(formats, 'dae', 'edges')).toBe(true);
    expect(honours(formats, 'missing', 'edges')).toBe(false);
  });
});
