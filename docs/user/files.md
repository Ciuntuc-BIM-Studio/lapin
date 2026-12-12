---
title: Files, versions and recovery
order: 120
summary: Save and open projects, start new ones from your own templates, get back unsaved work after a crash, and keep versions inside the project file.
---

<!-- video files -->

## Saving and opening

**File → Save** (<kbd>Ctrl</kbd> <kbd>S</kbd>) writes a `.lapin` file, and **File → Open…** (<kbd>Ctrl</kbd> <kbd>O</kbd>) opens one.

If another Lapin window on this computer already has the file open, Lapin says so before opening it: saving in both windows writes one window's work over the other's. **Cancel** leaves it closed here; **OK** opens it anyway. A Lapin that has ended (or crashed) does not count.

- **Desktop app.** The file is saved where you choose.
- **Browser, Chrome and Edge.** Lapin saves to the same file each time.
- **Browser, Safari and Firefox.** Each save asks for the file's name in a small box, with the project's name filled in, and downloads the file.

Every export and every file Lapin saves asks for its name first, with the project's name as the suggestion: the desktop's save dialog, in Chrome and Edge the browser's own save dialog, in other browsers Lapin's box.

A `.lapin` file holds the whole project: the model, the views, the sheets, the materials with their own images, and the versions.

## Project templates

A template is a project's set-up without its model, so the types and settings you make once start every new project. **File → Save as template…** keeps the project open under a name: its wall, floor, door, window, stair, ceiling and structure types, its materials and profiles, its units and drafting standards (text, dimension and tag styles, layers), its view styles, storeys, views, sheets and title blocks, and of its information what belongs to the office (the designer, who signs). It keeps no element (no wall, no drawing, no room), no issue or remark, no estimate or schedule, and not the job's own information (its number, client, site and permit).

For a project already started, **File → Import → Import types from a project…** brings only the types you choose from another `.lapin`, with their materials, and leaves that file as it was: see [Types from another project](extensions.md#types-from-another-project).

**File → New from template…** (also on the start screen) lists the templates, **Lapin default** first. **New project** on a row starts a project from it: it has no file yet and GlobalIds of its own. Choose a template on the left of its row, or in **File → Preferences… → General → New projects**, and **File → New project** starts from it every time; **Lapin default** goes back to Lapin's own start.

![Project templates: Lapin's default and your own](shots/project-templates.webp)

- **Desktop app.** Templates are `.lapin` files in your Lapin folder, kept with your preferences.
- **Browser.** Templates are kept in the browser: export them to keep a file.

**Export** saves a template as a `.lapin` file to copy to another computer or share with an office, and **Import…** takes one in. Any project's `.lapin` file works too: its model is left out. **New from a file…** starts a project from such a file without keeping it.

## Recovering unsaved work

Lapin keeps your unsaved work as you go. If the app or the computer stops before you save, the start screen offers to recover it the next time.

## Autosave

**File → Preferences → Language and new projects → Saving → Autosave** saves a project with unsaved changes to its own file every 5, 10, 15 or 30 minutes. It is off by default. It works in the desktop app, once the project has a file: save a new project once with **File → Save as…**, and from then on Autosave keeps that file up to date, saying *Autosaved* in passing. Nothing is saved while an import is running. In the browser every save is a download, so Autosave does not run there; the recovery journal above still keeps your work.

## Versions

A version is the project as it is at the moment you save it as one: before a client meeting, or at the end of a design stage. Open **File → Save version…** or **Manage → Versions**.

![Versions: save the project as it is now](shots/versions.webp)

Versions live inside the project's file, and the parts a version shares with the project are kept only once. From the list you can:

- rename a version;
- update it to the current state, with a revision;
- compare it with the project, element by element;
- restore it, as one step you can undo;
- export it or open it separately;
- delete it.

## Undo

<kbd>Ctrl</kbd> <kbd>Z</kbd> undoes, and <kbd>Ctrl</kbd> <kbd>Y</kbd> or <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>Z</kbd> redoes. The **Undo** and **Redo** icons in the top bar, beside the Lapin name, do the same in every interface mode, and their tooltip says what they undo; and the command palette (<kbd>Ctrl</kbd> <kbd>K</kbd>, type "undo"), too.
