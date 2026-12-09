---
title: The model assistant
order: 127
summary: Ask a local AI model about your project, get short reports, and let it propose property values you approve. Desktop app only.
---

The **Assistant** answers questions about the open project in your own words: how many walls each storey has and how long they are, which doors are wider than 1 m, which ones still have no fire rating. It makes short reports as tables you can export, and it can **propose** property values (a fire rating, a status, your own parameters) that you review and apply.

It runs a language model **on your computer**, through [Ollama](https://ollama.com). Nothing about your project leaves the machine, and nothing is sent to us or to anyone else.

> The assistant is in the **desktop app** only. The browser version of Lapin has no assistant.

## What it can and cannot do

It **can**:

- read the project: storeys, elements, their types, materials, property sets and quantities, and the schedules;
- count, sum and average (lengths, areas, volumes, any quantity), grouped by storey, type or any property. Lapin computes the numbers; the model only reports them;
- propose property values, in IFC's standard sets (`Pset_DoorCommon.FireRating`, `Pset_WallCommon.IsExternal`…) or in your own;
- with a point cloud linked, find walls, floors, doors and windows in the scan and propose them as elements (see [Detect from a scan](#detect-from-a-scan)).

It **cannot**:

- draw, move, reshape or delete anything, or create anything but what it proposes from a scan. It does not change the geometry;
- run commands or write code;
- apply anything by itself. Each value it proposes waits for you.

A local model can misunderstand a question. Read its answer, and check the proposed values before you apply them.

## Set it up

1. Install Ollama from [ollama.com](https://ollama.com) and start it (the Ollama app, or `ollama serve` in a terminal).
2. Install a model. The one we tested best is **qwen3-coder:30b** (fast and reliable with Lapin's tools, needs about 20 GB of memory):

   ```sh
   ollama pull qwen3-coder:30b
   ```

   On a computer with less memory, **gemma4:12b** works too, more slowly.
3. In Lapin, open the **Assistant**: the **Assistant** tab beside **Properties** on the right, **View → Assistant**, or <kbd>Ctrl</kbd>+<kbd>K</kbd> and type *Assistant*.

Lapin finds Ollama at `http://127.0.0.1:11434` and picks the best model you have. The gear button at the top of the panel shows the **Ollama address**, the **model** to use, the optional **Vision model** for [vision hints](#vision-hints) and whether Ollama is running. Only an Ollama on this computer is accepted.

## Ask

Type a question and press <kbd>Enter</kbd> (<kbd>Shift</kbd>+<kbd>Enter</kbd> for a new line). Ask in English, Romanian or another language: the answer comes in the same one.

![The Assistant: a report by storey, and a fire rating proposed for a door, waiting for approval](shots/assistant.webp)

While it works, the panel shows each step in one line, for example *Listed 12 of 12 · IfcDoor* or *Computed 2 group(s) over 40 element(s)*. Hover over a step to see exactly what it asked. **Stop** ends the answer; **New chat** starts over.

Lists and totals also appear as **tables** under the answer. The download button on a table saves it as a CSV file, for a spreadsheet.

Some questions to start with:

- *How many walls are there per storey, and their total length?*
- *List the windows on the first floor with their width and height.*
- *Which doors have no fire rating?*

## Approve the values it proposes

Ask, for example, *Doors wider than 1 m: give them FireRating EI30.* The assistant finds the doors and proposes the values. They appear under **Proposed changes**: each element, the property set and name, its value now and the new one, with a tick box.

- Untick what you do not want; the box in the header ticks or unticks all.
- Click an element's name to select it in the views.
- **Apply** writes the ticked values, all together, as **one** step: <kbd>Ctrl</kbd>+<kbd>Z</kbd> takes them all back.
- **Reject** drops them.

The values go into the elements' parameters, shown in the **Properties** panel with their set, and into the IFC export: a standard property joins its set (`Pset_DoorCommon`), your own go into a set of their own.

The rules the assistant follows (and Lapin checks): a standard IFC set (starting with `Pset_`) takes only its own property names, on the elements it is meant for; a set of your own never starts with `Pset_`.

## Detect from a scan

With a point cloud linked (Manage → Links), the assistant also has the scan's tools: the same detection as **Manage → Scan → Detect from scan…** ([Detect walls, slabs, doors and windows from a scan](import-export.md#detect-walls-slabs-doors-and-windows-from-a-scan)), in a conversation. Ask, for example:

- *Detect the walls, floors, doors and windows of this storey from the scan.*
- *Only this room* (select the room first), or *only inside the section box*.

It runs the detection, shows the candidates as ghosts in the views and lists them in a table, then asks what the scan cannot tell: the type for each group of walls of one thickness, the thickness of the walls seen from one side (once; it reuses your answer), whether an opening without a frame is a door or a bare opening, and before making new types. Answer in your own words (*yes; the exterior walls are 30 cm; that opening is a door*); you can also say *that is a column, not a wall*: it drops the wall and looks for a column in its place. It finds columns, beams and stairs too, and asks which system pipes belong to before proposing them.

Then it proposes the elements. They appear under **Proposed changes** as **Elements from the scan**, one ticked row per element with its measured size; a click on a row highlights its ghost. **Apply** makes the ticked ones, with any property values it proposed, as **one** undo step. Every size comes from Lapin's measurement of the scan, never from the model.

### Vision hints

If you choose a **Vision model** in the settings (a model with vision in Ollama, such as `gemma3:12b` or `qwen2.5vl:7b`; **None** by default), the assistant can also **look** at candidates: Lapin draws pictures of them from the scan and the vision model says what each looks like (a door, a window, a cupboard, a fireplace, a column or a pilaster, furniture…), with its confidence. Ask *look at the door and the window* or *what is the hole at floor level?*. What it says is a hint, shown beside the candidate in **Scan candidates** too: the assistant tells you what the pictures suggest and asks before rejecting or changing anything, and sizes still come only from the scan. The pictures go to the Ollama on this computer and nowhere else; each look takes a few seconds per candidate. See [Vision hints](import-export.md#vision-hints-optional).

![The assistant's settings: the chat model and the vision model](shots/scan-vision-settings.webp)


