import { beforeEach, describe, expect, it } from 'vitest';
import { applyInterfaceStyle, INTERFACE_STYLES, shouldAskInterfaceStyle, skipInterfaceStyle, smallWindow } from './interfaceStyle';
import { DEFAULT_PREFS, INTERFACE_STYLE_IDS, readPrefs, usePrefs } from './prefs';
import { initialSettings, useInterface, visibleTabIds, WORKSPACE_TABS } from './interface';
import { useKeymap, withPreset as keysWithPreset, presetBindings, SKETCHUP } from './shortcuts';
import { useSafeMode } from './safeMode';

describe('the interface style (issue #112)', () => {
  beforeEach(() => {
    usePrefs.setState(readPrefs(null), true);
    useInterface.setState(initialSettings(null, { web: false, height: 900 }), true);
    useKeymap.setState(keysWithPreset('revit'), true);
    useSafeMode.setState({ on: false, why: null });
  });

  it('is offered once to a new profile, never in safe mode nor in a browser driven by automation', () => {
    expect(shouldAskInterfaceStyle({})).toBe(true);
    expect(shouldAskInterfaceStyle({ webdriver: true })).toBe(false);
    useSafeMode.setState({ on: true, why: 'asked' });
    expect(shouldAskInterfaceStyle({})).toBe(false);
    useSafeMode.setState({ on: false, why: null });
    skipInterfaceStyle();
    expect(shouldAskInterfaceStyle({})).toBe(false);
    // Skipping leaves everything as it was.
    expect(usePrefs.getState().interfaceStyle).toBeNull();
    expect(useInterface.getState().preset).toBe('comfortable');
  });

  it('takes the Compact layout on a small window, only where the style is Comfortable (audit P28)', () => {
    expect(smallWindow(1302, 710)).toBe(true);
    expect(smallWindow(1526, 782)).toBe(true);
    expect(smallWindow(1920, 1080)).toBe(false);
    expect(smallWindow(1366, 900)).toBe(true);
    applyInterfaceStyle('revit', { compact: true });
    expect(useInterface.getState().preset).toBe('compact');
    applyInterfaceStyle('sketchup', { compact: true });
    expect(useInterface.getState().preset).toBe('flow');
    applyInterfaceStyle('revit');
    expect(useInterface.getState().preset).toBe('comfortable');
  });

  it('is not offered to a profile kept before it existed, but is to a new one', () => {
    expect(readPrefs(null).styleAsked).toBe(false);
    expect(DEFAULT_PREFS.styleAsked).toBe(false);
    expect(readPrefs({ theme: 'graphite' }).styleAsked).toBe(true);
    expect(readPrefs({ styleAsked: false }).styleAsked).toBe(false);
    expect(readPrefs({ interfaceStyle: 'autocad', styleAsked: true }).interfaceStyle).toBe('autocad');
    expect(readPrefs({ interfaceStyle: 'archicad' }).interfaceStyle).toBeNull();
  });

  it('has one card a style, Beginner first', () => {
    expect(INTERFACE_STYLES.map((s) => s.id)).toEqual([...INTERFACE_STYLE_IDS]);
    expect(INTERFACE_STYLES[0].id).toBe('beginner');
  });

  it('sets the interface mode, the tabs, the keys and the mouse together, keeping the user\'s own shortcuts and aliases', () => {
    useKeymap.setState({ ...useKeymap.getState(), overrides: { 'architecture.wall': ['WW'] }, aliases: { WL: 'architecture.wall' } }, true);
    applyInterfaceStyle('autocad');
    expect(useInterface.getState()).toMatchObject({ preset: 'comfortable', workspace: 'all', chosen: true });
    expect(useKeymap.getState()).toMatchObject({ preset: 'classic', letters: false, overrides: { 'architecture.wall': ['WW'] }, aliases: { WL: 'architecture.wall' } });
    expect(usePrefs.getState()).toMatchObject({ navStyle: 'autocad', interfaceStyle: 'autocad', styleAsked: true, viewCube: false, flowChosen: true });

    applyInterfaceStyle('sketchup');
    expect(useInterface.getState()).toMatchObject({ preset: 'flow', workspace: 'beginner' });
    expect(useKeymap.getState()).toMatchObject({ preset: 'sketchup', letters: true });
    expect(usePrefs.getState()).toMatchObject({ navStyle: 'sketchup', interfaceStyle: 'sketchup', viewCube: true });

    applyInterfaceStyle('revit');
    expect(useInterface.getState()).toMatchObject({ preset: 'comfortable', workspace: 'architecture' });
    expect(usePrefs.getState().navStyle).toBe('revit');
  });

  it('gives the Beginner workspace few tabs, View always among them', () => {
    const tabs = [['draft', 10], ['architecture', 20], ['interior', 25], ['structure', 30], ['studio', 50], ['annotate', 60], ['manage', 80], ['view', 90]].map(([id, order]) => ({ id: id as string, order: order as number }));
    expect(visibleTabIds({ workspace: 'beginner', mine: null, hiddenTabs: [] }, tabs)).toEqual(['architecture', 'interior', 'studio', 'annotate', 'view']);
    expect(WORKSPACE_TABS.beginner.length).toBeLessThan(WORKSPACE_TABS.architecture.length);
  });

  it('gives SketchUp\'s one-letter tools in its shortcut preset, the others keeping Lapin\'s letters', () => {
    const b = presetBindings([
      { id: 'studio.pushPull', label: 'Push/Pull', category: 'Studio', defaults: ['PU'], run: () => undefined },
      { id: 'architecture.wall', label: 'Wall', category: 'Architecture', defaults: ['WA'], run: () => undefined },
      { id: 'modify.move', label: 'Move', category: 'Modify', defaults: [], chords: ['Ctrl+D'], run: () => undefined },
    ], 'sketchup');
    expect(b).toEqual({ 'studio.pushPull': ['P'], 'architecture.wall': ['WA'], 'modify.move': ['M', 'Ctrl+D'] });
    expect(Object.values(SKETCHUP).flat().every((l) => /^[A-Z]$/.test(l))).toBe(true);
  });
});
