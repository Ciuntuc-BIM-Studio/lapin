import { afterEach, describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { createElement } from 'react';
import { DEFAULT_PREFS, readPrefs, setPrefs, usePrefs } from './prefs';
import { applyUsedTo, USED_TO, usedToOf } from './usedTo';
import { useKeymap } from './shortcuts';
import { ALIAS_PROGRAM, matchedAlias, programAliasMatches } from './commandAliases';
import { RECENT_TABS, withRecentTab } from './recentTabs';
import { firstSteps } from './onboarding';
import { splitTabs } from '../shell/TabStrip';
import { FirstSteps, showFirstSteps } from '../shell/FirstSteps';

describe('the first hour (audit P9, P27, P37)', () => {
  afterEach(() => { setPrefs({ usedTo: null, navStyle: 'lapin', dragMoves: false, firstStepsDone: false, ribbonDensity: 'all', ribbonDensityChosen: false }); showFirstSteps(null); });

  it('the preferences: Comfortable-era profiles keep the full ribbon and never see the strip; a new one does', () => {
    expect(DEFAULT_PREFS.ribbonDensity).toBe('all');
    expect(readPrefs(null).firstStepsDone).toBe(false);
    expect(readPrefs({ theme: 'graphite' }).firstStepsDone).toBe(true);
    expect(readPrefs({ ribbonDensity: 'essentials', ribbonDensityChosen: true, usedTo: 'autocad' })).toMatchObject({ ribbonDensity: 'essentials', ribbonDensityChosen: true, usedTo: 'autocad' });
    expect(readPrefs({ ribbonDensity: 'x', usedTo: 'blender' })).toMatchObject({ ribbonDensity: 'all', usedTo: null });
  });

  it('Used to… sets the mouse, the keys and the letters, and none puts Lapin\'s own back', () => {
    applyUsedTo('autocad');
    expect(usePrefs.getState()).toMatchObject({ usedTo: 'autocad', navStyle: 'autocad' });
    expect(useKeymap.getState()).toMatchObject({ preset: 'classic', letters: false });
    applyUsedTo('sketchup');
    expect(useKeymap.getState()).toMatchObject({ preset: 'sketchup', letters: true });
    applyUsedTo('vectorworks');
    expect(usePrefs.getState()).toMatchObject({ usedTo: 'vectorworks', navStyle: 'lapin', dragMoves: true });
    applyUsedTo('none');
    expect(usePrefs.getState()).toMatchObject({ usedTo: null, navStyle: 'lapin', dragMoves: false });
    expect(USED_TO.map((u) => u.id)).toEqual(['revit', 'archicad', 'autocad', 'sketchup', 'vectorworks', 'none']);
    expect(usedToOf(null).id).toBe('none');
  });

  it('the palette ranks the program\'s words and names that program first', () => {
    expect(programAliasMatches('drafting.axis', ['grid'], 'Revit')).toBe(true);
    expect(programAliasMatches('drafting.axis', ['grid'], 'AutoCAD')).toBe(false);
    expect(programAliasMatches('drafting.axis', ['grid'], null)).toBe(false);
    expect(ALIAS_PROGRAM.vectorworks).toBe('Vectorworks');
    // "layer" is AutoCAD's and Vectorworks' (class): the one the user is used to is the one said.
    expect(matchedAlias('cad.layerVis', ['class'], false, 'Vectorworks')).toMatchObject({ program: 'Vectorworks' });
    expect(matchedAlias('cad.layerVis', ['layer'], false, 'AutoCAD')).toMatchObject({ program: 'AutoCAD' });
  });

  it('the two tabs used last stay in sight with View when the strip is short', () => {
    expect(RECENT_TABS).toBe(2);
    expect(withRecentTab(['b', 'c'], 'c')).toEqual(['c', 'b']);
    expect(withRecentTab(['b', 'c'], 'd')).toEqual(['d', 'b']);
    const tabs = ['a', 'b', 'c', 'd', 'e', 'f', 'view'].map((id) => ({ id }));
    expect(splitTabs(tabs, 5, 'a', ['view', 'e', 'c']).shown.map((t) => t.id)).toEqual(['a', 'b', 'c', 'e', 'view']);
    // Too short for all of them: the last of them go first, down to the current tab.
    expect(splitTabs(tabs, 3, 'a', ['view', 'e', 'c']).shown.map((t) => t.id)).toEqual(['a', 'b', 'view']);
    expect(splitTabs(tabs, 2, 'a', ['view', 'e', 'c']).shown.map((t) => t.id)).toEqual(['a', 'b']);
    expect(splitTabs(tabs, 1, 'a', ['view', 'e', 'c']).shown.map((t) => t.id)).toEqual(['a']);
  });

  it('the strip has the five tasks, each a tool', () => {
    expect(firstSteps().map((s) => s.id)).toEqual(['wall', 'door', 'dimension', 'section', 'sheet']);
    expect(firstSteps().map((s) => s.label)).toEqual(['Draw a wall', 'Place a door', 'Add dimensions', 'Make a section', 'Put views on a sheet']);
    expect(firstSteps().every((s) => s.toolId)).toBe(true);
  });

  it('the strip stays away once done, and in an automated browser unless a scene asks', () => {
    // No engine here: nothing connected, nothing shown either way.
    expect(renderToStaticMarkup(createElement(FirstSteps))).toBe('');
    showFirstSteps(true);
    expect(renderToStaticMarkup(createElement(FirstSteps))).toBe('');
  });
});
