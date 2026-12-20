---
title: Documents
order: 105
summary: The project's written parts — the technical report, the specification, the drawing list — made from templates, filled from the model, edited on the page, styled as your company's, and exported to DOCX, ODT and PDF without any other program.
---

## What a document is

A project is more than its drawings: it has its written parts too, a technical report, a specification, a list of the drawings. In Lapin these are **documents**: each one starts from a template and is filled from the project — its information, its areas, its storeys and rooms, its wall types, its schedules and its sheets. What only you know (the structure, the fire safety, the site organisation) you write in the document's inputs. A document follows the model: change a wall type or add a room, and the document says so the next time you open it.

Lapin writes the files itself, in DOCX, ODT and PDF, with no Word or LibreOffice on your computer, in the desktop app and in the browser.

## Project information

**Manage → Project information…** holds what the documents ask of the project: its name, number and phase, the client and their address, the site's address, cadastral number and land book, the designer and their address, the chief architect, who drew it and who checked it. Write them once: every document reads them, and the sheets' title blocks take who drew and who checked from here when a sheet does not say. Each field is saved when you leave it.

![Project information: the project's number, phase, client, site and designer](shots/project-info.webp)

The same fields are in the Documents dialog's **Project information** tab.

Since a title block asks more than a document, the fields are grouped — the project, the client, the site and its building permit, the designer (company, address, registration number, phone, e-mail) and the people who sign (project manager, chief architect, structural and MEP engineers, drawn, checked and approved by). What is still missing goes under **The project's own parameters**: a unique key, a label, a type (text, number or date), a group and a value. A title block reads it as `{project.key}`, a document as `{{project.key}}`, and IFC exports all of it with the project in its `Lapin_ProjectInformation` property set (and reads it back).

![The project's own parameters: a key, a label, a type, a group and a value](shots/project-info-parameters.webp)

## Making a document

**Manage → Documents…** (or the **+** beside **Documents** in the project browser) opens the project's documents. On the left are the documents already made and, under **New from template**, the templates; click one and the new document is made and filled at once. The templates written in the interface's language come first, with your own; those in another language (the Romanian permit forms in an English interface, for example) wait under **In other languages**, each marked with its language.

![Documents: the project's documents and the templates, the document on its pages, its inputs and what is left to complete](shots/documents.webp)

In the middle is the document as it will print, page after page, with its table of contents, its tables and its numbers. A field the project does not have yet is marked where it stands. The project browser lists the documents under **Documents**; a click opens the dialog on one.

## Inputs

The **Inputs** tab has the texts only the designer can write, grouped as the document's chapters. In the Romanian templates each one starts with a hint marked **[De completat]** (to be completed) that says what goes there. Type over it: the preview follows a moment after you stop typing. **Reset to default** brings the template's text back.

![Inputs: the structure written over the template's hint](shots/documents-inputs.webp)

## To complete

**To complete** lists what the document still lacks: a project field left empty, a value the model does not have. Click one to see where it is in the document and to go to the field that fills it (a project field opens the **Project information** tab). The list empties as you fill it.

![To complete: the fields the document still lacks](shots/documents-missing.webp)

## Updating, renaming, copying

- **Update from template** takes the template's text and layout again, for a document made before the template changed. Your inputs are kept.
- **Rename**, **Duplicate** and **Delete** work on the document shown. A deletion is one undo step.

## Editing a document

**Edit**, at the bottom of the Documents dialog, turns the page in the middle into an editor of the document's own text; **Preview** shows it on its pages again. What you change belongs to this document only: the template stays as it was (**Save as template…**, below, keeps your changes as a template).

![Editing a document: the fields as chips with their values, a table of the project selected and its settings on the right](shots/documents-editor.webp)

- **The toolbar** has the text's styles: **Paragraph**, **Heading 1**–**3**, bold, italic, bulleted and numbered lists, undo and redo. The usual keys work too (Ctrl+B, Ctrl+I, Ctrl+Z inside the editor).
- **Fields** show as chips with their name and their value now, for example the client, *Popescu Ion și Maria*. A field the project does not fill yet is orange.
- **The project's blocks** — a table, a picture, the contents — are drawn with their real content. Click one to select it: its settings show on the right, in place of the tabs.

Saving is automatic: a moment after you stop typing, and when you go back to **Preview**, each change is one undo step of the project.

### Insert

**Insert** puts at the cursor:

- **Field…**: a field of the project, searched by its name; the list shows each field's value. Inside a repeat, the fields of its items are offered too (a storey's name, a room's area).

  ![Insert → Field…: "client" searched, the fields with their values](shots/documents-insert-field.webp)

- **Formula…**: a value worked out from the model's data, as `areas.usable / areas.built | 0.00`: see [Formulas](#formulas) below.
- **Table from project…**: a schedule or a list of the project (the joinery schedule, the rooms, the materials…). In its settings: the **Source**, the **Title**, the columns to show and the total row.
- **Picture of a view…**: a plan, section, elevation or 3D view. In its settings: **Scale 1:** or **Width (mm)** (never wider than the text) and a **Caption**.
- **Notebook result…**: what a cell of one of the project's Python notebooks worked out: see [Notebook results in a document](#notebook-results-in-a-document) below.
- **Key–value fields**: a two-column table of labels and values; a value may hold fields, as `{{project.name}}`.
- **Repeat over…**: the text inside is written once for each item of a collection: the storeys, the rooms, the roofs, the materials, the sheets, the documents… A band over it says **For each** and how many items there are; its **‹ ›** step through the item the editor shows while you write. In its settings, **Only the items where** keeps some of them, and **Text when there are none** adds what is written when there are none.
- **Condition…**: the text inside is written only when a field has a value (or, ticked, only when it is empty). **Otherwise: text when it does not hold** adds a second part, written in its place.
- **Text to complete…**: a new input, with its label, group and default text; you write its text in the **Inputs** tab, in preview.
- **Contents** and **Page break**.

![A repeat over the storeys, a condition inside it and the rooms of the storey shown, stepped with ‹ ›](shots/documents-repeat.webp)

In a block's settings, **Remove** takes it away; for a repeat or a condition, **Keep the content only** takes away the band and keeps what is in it.

### Formulas

A formula computes a value from the model's data where it stands in the text: a ratio, a percentage, a sum over the rooms. It is written as in a title block or a drafting table, between `{=` and `}`, with how its number is written after a bar:

| Formula | Writes |
|---|---|
| `{= areas.usable / areas.built \| 0.00}` | the usable area over the built area, two decimals: *1,42* |
| `{= areas.usable / areas.gross * 100 \| 0.0} %` | a percentage: *71,3 %* |
| `{= sum(rooms.area) \| #,##0.00} m²` | the rooms' areas added up |
| `{= count(rooms)}` | how many rooms the project has |
| `{= room.area * 100 / sum(rooms.area) \| 0.0} %` | inside a repeat over the rooms: this room's share |
| `{= upper(project.client)}` | the client's name in capitals |

- **Names** are the fields' keys, as **Insert → Field…** shows them (`areas.built`, `project.name`, `counts.doors`); inside a repeat, its item's too (`room.area`, `storey.name`). A value such as *120,50 m²* is read as its number, 120.5.
- **A collection over all its items** goes inside a function: `sum(rooms.area)`, `average(rooms.area)`, `max(storeys.height)`, `count(rooms)`.
- **The functions** are those of every Lapin formula: `round`, `min`, `max`, `abs`, `if`, `sum`, `average`, `count`, the texts' `upper`, `lower`, `concat`… [Parameters worked out by formulas](interface.md#parameters-worked-out-by-formulas) lists them.
- **The format** after the bar writes the number with the document's decimal mark: `0.00` gives *1,42* in a Romanian document and *1.42* in an English one; `#,##0` groups the thousands. Without a format, a computed number has up to three decimals, and a field's own value is written as it is.

**Insert → Formula…** offers, as you type, the fields, the collections and the functions that fit, and shows the formula's value now; **Insert** puts it at the cursor. In the text a formula is a violet chip with its value; click it to change it in the settings on the right.

![Insert → Formula…: the fields that fit what is typed](shots/documents-formula-suggest.webp)

![The formula with its value now, before it is inserted](shots/documents-formula.webp)

![In preview, the ratio and each room's share written as numbers](shots/documents-formula-preview.webp)

A formula that cannot be worked out — a field still empty, a name that does not exist, a division by zero — is marked like an empty field and listed in **To complete** with its text; hovering over it says why. Nothing of it is written in DOCX, ODT or PDF.

## Reference documents in a document

A document reads the documents the project received (see [Reference documents](reference-documents.md#in-written-documents)): the fields `{{ref.cu.number}}`, `{{ref.cu.date}}`, `{{ref.cu.issuer}}` and the like for each type, the repeats over *Reference documents* and over the *Urbanism certificate's checklist*, and two tables. **Insert → Table from project…** offers **Permits and agreements** and **Reference documents**; the second's settings have **Type**, **Folder** (with its subfolders) and **Status** (by default the documents neither superseded nor withdrawn).

## Notebook results in a document

A [result cell](python.md#result-cells) of a notebook saved in the project — values with their units, tables, notes, charts, pictures of views — can be shown in a document. **Insert → Notebook result…** lists every result the project keeps: its notebook and id, the cell that wrote it, when, and a warning sign on one that is stale. A result of a notebook saved nowhere (in your folder, or a new one) is kept for the session only, so it is listed greyed: save the notebook in the project first.

- The document shows the result **as it was saved**: its values with their units (a length in metres as the document writes lengths) and the document's decimal mark, its tables as the document's tables with their total row, its notes as the document's text, its charts and pictures of views as pictures, and a line under it saying which cell made it, when and with which Lapin.
- In its settings: the **Result**, **What it shows** (values, tables, charts, pictures of views, Markdown text) and the **Provenance line**.
- A result whose cell's code or the model changed since it was made is shown with a **stale** mark and listed in **To complete**; one the project no longer keeps is marked like an empty field. Neither mark is written in DOCX, ODT or PDF, and the export says how many are left.
- **Update** (on the block, and in its settings) opens the notebook and runs the cell that writes the result, asking first whether you trust the script as any project script does. A document never runs Python by itself.
- In a template, a result block can stand inside a repeat or a condition like any other block; it shows the same result in each item.
- A whole notebook can become a document: **Make a document** in the notebook ([A calculation note](python.md#a-calculation-note)). Such a document is made again from its notebook there, so **Update from template** does not apply to it.

## Templates

**Save as template…** keeps the document's text, layout, inputs and style as a template. Give it a title and a description and choose where to keep it:

- **This project**: it goes with the project file, to whoever opens it.
- **This computer's library**: every project on this computer offers it.
- **Both**.

**Save as** can replace a template you saved before; documents already made from it keep their text until **Update from template**. The new template is offered at once under **New from template**.

![Save as template: the title, the description and where to keep it](shots/documents-save-template.webp)

**Manage → Project settings… → Document templates…** lists the templates in three groups: **Built-in** (Lapin's), **This project** and **This computer**. For the one chosen:

- **Rename** and **Delete** (a project template's deletion is one undo step; documents made from it keep their text).
- **Duplicate into the project** or **Duplicate into the library**: a built-in template is changed only through a copy.
- **Copy to the library** or **Copy to the project**, to move one from one place to the other.
- **Export…** writes the template as a `.json` file; **Import…** reads one into this project or into this computer's library. This is how colleagues share a company's templates.

![Document templates: the built-in templates, this project's and this computer's, the one chosen with its style](shots/document-templates.webp)

## Company style

A document, and a template of the project or of the library, has a style of its own: the **Style** tab of the Documents dialog for the document shown, the **Style** part of Manage → Project settings… → Document templates… for a template. Built-in templates keep Lapin's look: duplicate one to give it yours.

- **Font (DOCX, ODT)**: Arial (Lapin's), Calibri, Times New Roman, Georgia, Verdana or Liberation Sans.
- **PDF font**: Helvetica or Times, the PDF's own fonts; by default the one closest to the font above.
- **Text size (pt)**: the body text's size, from 6 to 24 pt.
- **Headings' colour**.
- **Logo in the header**: **Choose logo…** takes a PNG or JPEG (under 1 MB); set its **Width (mm)** and whether it stands **On the left** or **On the right**. It is written in DOCX, ODT and PDF alike.

A sample under the fields shows the page's top as the files will. **Lapin's own look** takes the style away. Each change is one undo step.

![The Style tab: the headings' colour and a logo in the header, with the sample](shots/documents-style.webp)

## Exporting

- **Export DOCX** and **Export ODT** write a file you can open and edit in Word or LibreOffice, with its headings as the program's own styles, its table of contents and page numbers as fields, and the project's pictures.
- **Export PDF** writes the document laid out by Lapin, ready to print or send.

A field still empty is left blank in the files, so check **To complete** before you export.

## Issuing documents

**Manage → Issue…** takes the documents with the sheets and the model (see [Project folder and issues](cde.md)). Under **Documents, each as a PDF:** every document is ticked at first; tick **Also as DOCX** for an editable copy too. Each file is named by the ISO 19650 convention (`RP` for a report, `SP` for a specification), hashed and listed in the transmittal, and the document takes the issue's revision and status.

![Issue: the documents with the sheets and the model](shots/issue-documents.webp)

## The templates

Lapin comes with these templates:

- **Memoriu tehnic de arhitectură** (the architectural technical report, after Law 50/1991): the general data from Project information, with the urbanism certificate's number, date and issuer; the height regime (for example `P+1E`) and the maximum height; the areas — built, gross, usable and basement — in total and per storey; the rooms of each storey with their areas; the walls by type, with their layers; the floors and roofs; the joinery schedule; the room finishes; inputs for the existing site, the use, the structure, the facades, the services, fire safety, accessibility, energy efficiency and the site organisation.
- **Caiet de sarcini: tâmplărie și finisaje** (the specification for joinery and finishes): the project's materials by category, the joinery schedule with its counts, the finishes room by room, and inputs for the general terms, the requirements, the execution and the acceptance, with default texts to adapt.
- **Borderou de piese scrise și desenate** (the list of written and drawn parts): the project's documents and its sheets, with their numbers, titles, scales and revisions.
- **Borderou de avize și acorduri** and its English version **List of permits and agreements**: the urbanism certificate's number, date, issuer and validity, the permits and agreements it asks for with the documents answering them, and the permits received.
- **Opis dosar de autorizare** and **Building permit application index**: the reference documents received (with their page counts where known: a PDF's pages, one for an image), the written parts and the drawings.
- **Foaie de capăt** and **Cover page**: the project's name, site, client, designer, number and phase, the urbanism certificate, and the signatures.

The last three, and their English versions, are marked **Indicative** in the list: they are a starting point, and what an authority asks for is yours to check. Lapin does not ship the official form of the building permit application: its current wording is in the regulations' annex. To have it, write it once in a document (its fields as `{{project.client}}`, `{{project.address}}`, `{{ref.cu.number}}`…), then **Save as template…** into the project or this computer's library.

Start from one of them and change it in the editor, then **Save as template…** to have your own.

## For AI assistants

An assistant connected through Lapin's MCP bridge can make a document, fill its inputs and export it with `lapin_document_export`: see [Lapin and AI agents](https://github.com/Ciuntuc-BIM-Studio/lapin-pro/blob/main/docs/mcp.md#documents).
