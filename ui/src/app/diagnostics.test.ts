import { describe, expect, it } from 'vitest';
import { collectDiagnostics, diagnosticsText, displayCardText, maskedGlNames, readGl, softwareRenderer, type GlLike } from './diagnostics';

/** A WebGL context as the collector reads it: its names, the unmasked ones if the debug extension is there. */
function mockGl(names: { renderer: string; vendor: string; unmasked?: [string, string] }, maxTextureSize = 16384): GlLike {
  const dbg = { UNMASKED_RENDERER_WEBGL: 0x9246, UNMASKED_VENDOR_WEBGL: 0x9245 };
  return {
    RENDERER: 0x1f01, VENDOR: 0x1f00, MAX_TEXTURE_SIZE: 0x0d33,
    getExtension: (name) => (name === 'WEBGL_debug_renderer_info' && names.unmasked ? dbg : null),
    getParameter: (p) => ({
      0x1f01: names.renderer, 0x1f00: names.vendor, 0x0d33: maxTextureSize,
      0x9246: names.unmasked?.[0], 0x9245: names.unmasked?.[1],
    } as Record<number, unknown>)[p],
  };
}

describe('the graphics diagnostics', () => {
  it('read the unmasked renderer and vendor when the browser gives them', () => {
    const gl = readGl(mockGl({ renderer: 'WebKit WebGL', vendor: 'WebKit', unmasked: ['ANGLE (Apple, ANGLE Metal Renderer: Apple M2, Unspecified Version)', 'Apple Inc.'] }), true);
    expect(gl).toEqual({
      renderer: 'ANGLE (Apple, ANGLE Metal Renderer: Apple M2, Unspecified Version)', vendor: 'Apple Inc.', version: 'WebGL 2',
      maxTextureSize: 16384, software: false, weak: false,
    });
  });

  it('fall back to the masked names without the debug extension', () => {
    const gl = readGl(mockGl({ renderer: 'WebKit WebGL', vendor: 'WebKit' }), false);
    expect([gl.renderer, gl.vendor, gl.version]).toEqual(['WebKit WebGL', 'WebKit', 'WebGL 1']);
  });

  it('tell software rendering apart from a weak chip', () => {
    for (const name of ['llvmpipe (LLVM 17.0.6, 256 bits)', 'Google SwiftShader', 'softpipe', 'Microsoft Basic Render Driver', 'ANGLE (Google, Vulkan 1.3.0 (SwiftShader Device (Subzero)), SwiftShader driver)']) {
      expect(softwareRenderer(name)).toBe(true);
    }
    const intel = readGl(mockGl({ renderer: '', vendor: '', unmasked: ['Mesa Intel(R) UHD Graphics 620 (KBL GT2)', 'Intel'] }), true);
    expect([intel.software, intel.weak]).toEqual([false, true]);
    const llvm = readGl(mockGl({ renderer: '', vendor: '', unmasked: ['llvmpipe (LLVM 17.0.6, 256 bits)', 'Mesa'] }), true);
    expect([llvm.software, llvm.weak]).toEqual([true, true]);
    const amd = readGl(mockGl({ renderer: '', vendor: '', unmasked: ['AMD Radeon RX 7800 XT (radeonsi, navi32, LLVM 17.0.6, DRM 3.57)', 'AMD'] }), true);
    expect([amd.software, amd.weak]).toEqual([false, false]);
  });

  it('are written as text, the Linux session and switches included, the unset ones left out', () => {
    const text = diagnosticsText({
      where: 'desktop', userAgent: 'Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/605.1.15', devicePixelRatio: 1.25, screen: '2560×1440',
      gl: { renderer: 'llvmpipe (LLVM 17.0.6, 256 bits)', vendor: 'Mesa', version: 'WebGL 2', maxTextureSize: 8192, software: true, weak: true },
      system: { os: 'linux', arch: 'x86_64', distro: 'Pop!_OS 24.04 LTS', webview: 'WebKitGTK', webviewVersion: '2.48.1', sessionType: 'wayland', desktop: 'COSMIC', waylandDisplay: true, x11Display: true, webkitDisableDmabufRenderer: '1', nvDisableExplicitSync: '1', setByLapin: ['WEBKIT_DISABLE_DMABUF_RENDERER=1', '__NV_DISABLE_EXPLICIT_SYNC=1'] },
    });
    expect(text.split('\n')).toEqual([
      'Renderer: llvmpipe (LLVM 17.0.6, 256 bits)',
      'Vendor: Mesa',
      'WebGL: WebGL 2, max texture 8192',
      'Software rendering: yes',
      'Weak GPU: yes',
      'Pixel ratio: 1.25',
      'Screen: 2560×1440',
      'System: linux x86_64',
      'Distribution: Pop!_OS 24.04 LTS',
      'Webview: WebKitGTK 2.48.1',
      'Session: wayland',
      'Desktop: COSMIC',
      'WAYLAND_DISPLAY set: yes',
      'DISPLAY set: yes',
      'WEBKIT_DISABLE_DMABUF_RENDERER: 1',
      '__NV_DISABLE_EXPLICIT_SYNC: 1',
      'Set by Lapin (nouveau, NVIDIA): WEBKIT_DISABLE_DMABUF_RENDERER=1, __NV_DISABLE_EXPLICIT_SYNC=1',
      'Runs in: desktop',
      'User agent: Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/605.1.15',
    ]);
  });

  it('say when WebKit hides the chip behind "Apple GPU", and name the card from the system instead (in-app report #325)', () => {
    // WebKitGTK 2.54 on TUXEDO OS with an AMD Radeon RX 9060 XT: WebGL's debug extension answers WebKit's fixed names.
    const gl = readGl(mockGl({ renderer: 'WebKit WebGL', vendor: 'WebKit', unmasked: ['Apple GPU', 'Apple Inc.'] }), true);
    expect([gl.renderer, gl.vendor, gl.masked]).toEqual(['Apple GPU', 'Apple Inc.', true]);
    expect(maskedGlNames('WebKit WebGL', 'WebKit')).toBe(true);
    // The real names are not stand-ins.
    for (const r of ['ANGLE (Apple, ANGLE Metal Renderer: Apple M2, Unspecified Version)', 'AMD Radeon RX 9060 XT (radeonsi, gfx1200, LLVM 19.1.7, DRM 3.61)', 'Apple M2']) {
      expect(maskedGlNames(r, 'Apple Inc.')).toBe(false);
    }
    const text = diagnosticsText({
      where: 'desktop', userAgent: 'Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/605.1.15', devicePixelRatio: 1, screen: '2560×1368', gl,
      system: {
        os: 'linux', arch: 'x86_64', webview: 'WebKitGTK', webviewVersion: '2.54.4', sessionType: 'wayland', desktop: 'KDE',
        displayCards: [
          { vendorId: '1002', deviceId: '7590', driver: 'amdgpu', bootVga: true, vendor: 'Advanced Micro Devices, Inc. [AMD/ATI]', name: 'Navi 44 [Radeon RX 9060 XT]' },
          { vendorId: '8086', deviceId: 'a780', driver: 'i915', bootVga: false },
        ],
      },
    }).split('\n');
    expect(text[0]).toBe("Renderer: Apple GPU (the webview's stand-in name, not the chip: WebKit hides the real one from WebGL)");
    expect(text).toContain('Display card (system): AMD Navi 44 [Radeon RX 9060 XT] (1002:7590, driver amdgpu, started the screen)');
    expect(text).toContain('Display card (system): Intel unknown model (8086:a780, driver i915)');
    expect(displayCardText({ vendorId: 'abcd', deviceId: '0001', vendor: 'Some Maker' })).toBe('Some Maker unknown model (abcd:0001)');
  });

  it('are collected where there is no window nor WebGL (the browser build without a GPU, the tests)', async () => {
    const d = await collectDiagnostics();
    expect(d.gl).toBeNull();
    expect(d.system).toBeNull();
    expect(d.where).toBe('web');
    expect(diagnosticsText(d)).toContain('WebGL: not available');
  });
});
