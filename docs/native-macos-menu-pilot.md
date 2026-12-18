# Native macOS menus — experimental pilot

Proposal: [forum topic 573 — macOS UI Refinement](https://forum.lapinbim.com/t/macos-ui-refinement-less-interface-more-workspace/573).

The ordinary main workspace already exposes File, Edit, Project and Tools from central action definitions. This pilot moves those menus into the native macOS application menu using the Tauri 2 menu API. It deliberately does not introduce a parallel command registry, new dependencies, permissions or engine changes.

## Scope and safeguards

- Opt-in in **Preferences → Interface**; existing installations remain unchanged.
- Main, focused, local macOS workspace only. Guests, safe mode, classic menus, detached views, the start screen, Windows, Linux and web use their existing presentation.
- File sections and recent projects come from `fileActions()`, `hostSections()` and `recentProjects()`. Edit, Project and Tools come from `menuGroups()`; extension entries and current undo/redo availability follow the same source. French, Portuguese, Romanian and other interface labels use the existing translator.
- Standard OS app, Edit, View, Window and Help roles remain. Lapin model edits sit under Edit → Model so native text edits retain their own entries. The full in-window Help remains for its additional features; quick-access icons, ribbon tabs, workspace switch and other tools remain.
- The system menu is app-wide. Updates are serialized, the existing menu is retained until installation succeeds, stale commands recheck the current window and action before execution, and the original native menu is restored on deactivation. On installation failure, the normal in-window menu stays visible and the option resets with a notice.
- Lapin's existing keyboard registry keeps its shortcuts. The pilot does not register application-specific native keyboard accelerators (to avoid double dispatch); displaying custom accelerators in the native menu and verifying all platform-level shortcut interactions are follow-up work.
- The existing top row contains tabs and other controls, so this change removes the duplicated menu titles and frees horizontal room. Recovering an entire row of vertical drawing space would require a separate layout decision.

## Validate before enabling by default

Build from a clean development checkout on an Apple Silicon Mac, using the project's normal documented toolchain and a disposable test project. Do **not** replace a production installation or use valuable project data for the first test.

1. In normal workspace mode, enable the option and verify that File, Edit, Project and Tools appear at the top of the macOS screen, not also in the window. Verify the ribbon's tools, workspace switch, quick access and Help.
2. Exercise New/Open, Save/Save As, Import/Export and a module-provided action. Open two disposable projects in succession and verify Open Recent selects the intended file after reordering. Check disabled Undo/Redo with no edits, then change a disposable model, undo and redo.
3. Verify native text Undo/Redo, Cut, Copy, Paste and Select All in a text field. Test existing customised Lapin shortcuts and confirm there is no double execution. Check Preferences and application About, Hide, Quit, Window/Fullscreen and Help. Confirm close/quit still gives the expected unsaved-project protection.
4. Switch the display language (including Portuguese (Portugal)); confirm the native menu refreshes and model or project names remain unchanged. Check new translations with native speakers.
5. Detach a view and switch focus between it and the main window; custom menu commands must not run against the wrong window. Check start screen, modal dialogs, returning from another app, safe mode and classic menus.
6. Toggle the preference repeatedly, restart, and test failure or denied native menu installation. The original menu must return and the ribbon must never lose access to its commands.
7. Verify no visible behavioural regression on Linux, Windows or web. Only after real macOS acceptance testing should the maintainer consider changing the default or further refining the layout.

Local automated coverage includes the native menu model/lifecycle, preference persistence, existing classic and top menu definitions, and translation coverage. AppKit/WKWebView interactions require macOS; no macOS binary or platform acceptance result is implied by this source contribution.
