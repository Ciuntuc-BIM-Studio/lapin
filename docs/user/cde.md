---
title: Project folder and issues
order: 125
summary: Issue sheets and the model as ISO 19650 asks, kept in the project file and, when you have one, a project folder, named by the convention, with a transmittal, after the checks a drawing office does.
---

## The project folder

**Manage → Project settings… → Project folder** sets the folder the project is also issued into: a folder on your computer, a network share, or a SharePoint or OneDrive folder synced to disk. The folder is **optional**: every issue and its files are kept in the project file itself, so a project without a folder issues all the same, in the desktop app and in the browser. Lapin asks for no account and talks to no server: it writes files, and whatever syncs the folder is your office's. The path is kept in the project, so it travels with the file; a folder that is not on this computer is a warning, not an error. Setting a folder needs the desktop app.

![Project folder: the folder, the containers, the naming](shots/project-folder.webp)

Inside the folder Lapin makes the four ISO 19650 containers on the first issue: **WIP**, **Shared**, **Published** and **Archived**. A status code suggests the container: S0 goes to WIP, S1–S7 to Shared, A, B and CR to Published.

## Naming

Files are named after ISO 19650-2: **Project-Originator-Volume-Level-Type-Role-Number**, then the status and the revision, for example `PRJ-ORG-ZZ-00-DR-A-0101_S2_P01.pdf`. In the Project folder dialog you set the project code, the originator (your office), the volume, and the default level and role. The rest comes from the project:

- a sheet's **level** is the storey its plans draw (`00` at ±0.00, `01` above, `B1` below, `ZZ` when it draws several or none);
- its **role** is its discipline's (architecture A, structure S, MEP M, civil C);
- its **number** is the digits of its sheet number (`A-101` becomes `0101`);
- the model is `M3`, the transmittal `IE`.

## Checks

**Manage → Check** runs the rules a drawing office checks by eye before an issue, over the whole project. A **blocking** finding stops an issue; a **warning** can be overridden. Click a finding to go to the sheet, the view or the element.

![Check: the findings by rule](shots/cde-check.webp)

Blocking: a title block without a number, a title or who drew it; a view without a scale; a view outside the frame or over the title block; a sheet that changed since its last issue but is still at that revision; a sheet number that gives no file number. Warnings: who checked, the date and the phase left empty; a plan coloured by a room scheme, or with many hatches, without a legend; a plan, section or elevation on no sheet; a site plan without a north arrow; elements on no storey, without a type or a material; doors and windows without a tag; rooms without a number; the required IFC properties (IsExternal, LoadBearing, FireRating on doors) left empty; a layer whose thickness is not one of its material's catalogue thicknesses.

## Issuing

**Manage → Issue…** makes an issue, kept in the project file and, when the project has a folder on this computer, written into its container too:

![Issue: the sheets, the revision, the status, the checks](shots/cde-issue.webp)

1. Give the issue a name, its **revision** (`P01`, `P02`… while preliminary, `C01`… once contractual; the next one is proposed from the last issue), or a code from the issue's date: `{revision.date:yyMMdd}` writes `261230` and the next issue is offered the same field; letters, digits, dots and dashes, up to 24 characters; the same code on the same day is refused as already issued), its **status** (`S0`–`S7`, `A1`–`A9`, `B1`–`B9`, `CR`) and the **container**.
   - **Issue as**: when the sheets, documents and model you tick are those an earlier issue sent, the issue is proposed as a **New revision of issue #n** — the same number, its name, and the revision after its last (`P01` → `P02`; the first contractual one is `C01`), as ISO 19650 revises a document. **New issue** stays a choice, and any earlier issue can be picked. A new revision must come after the issue's last revision. On a CDE server the revision goes with the issue's number and identity, so the server keeps its earlier Published revision under **Archived** (see [Working on a CDE server](cde-server.md)).

   ![Issue as: the same sheet again, a new revision of issue 1](shots/cde-reissue.webp)
2. Tick the sheets that go, the model as IFC, each sheet as DXF too (with the **DXF profile** chosen under it, see [DXF export profiles](import-export.md#dxf-export-profiles)), or all the sheets in one PDF too. Each file's name is shown as it will be written. **The sheets of a publish set** ticks all of a set's sheets at once (its views stay out; see [Publish sets](sheets.md#publish-sets)). The IFC is kept in the project file only when you tick **Keep the IFC in the project file** (a large model is tens of MB an issue); left unticked, it goes to the project folder and the project file keeps its name and hash. **Also into the project folder** writes the files into the container as well (on by default when the project has a folder). The project's written documents go too, each as a PDF and on request as DOCX (see [Documents](documents.md)). **Include reference documents** sends the documents the project received (the urbanism certificate, permits…) as copies of their files (see [Reference documents](reference-documents.md#sending-them-with-an-issue)).
3. The checks run as you choose. With a blocking finding the issue cannot go; with warnings alone tick **Issue anyway**.
4. **Issue** makes each sheet as a PDF, the IFC and the rest, named by the convention, hashes every file (SHA-256), makes the **transmittal** (a PDF and a CSV: project, issue, date, revision, status, the files) and a **manifest** (JSON, with every hash), keeps them all in the project file and records the issue in the project. Each printed sheet carries the issue's revision and status in its title block and the issue's row in its revision table, as issued.
5. In the same step the project is saved as a **version** named after the issue (see [Files, versions and recovery](files.md)), so an issue can be reopened, restored or compared with the project as it is now, and the project is saved, not left with unsaved changes. The dialog then shows the issue as it went out — its name, revision and files, each one to open — until you close it or start a **New issue**.

![The Issue dialog after an issue: the issue as it went out, its files](shots/cde-issued.webp)

## The issues in the project file

The issues are listed at the bottom of the Project folder dialog, with what they take in the project file (identical files are kept once, however many issues share them). Click an issue to see its files:

![The issues in the project file: what they take, an issue opened with its files](shots/cde-issues.webp)

- click a file to **open** it from the project file (the desktop opens it with its program; the browser downloads it), or **Save a copy…**;
- **Download as zip** gives all of an issue's kept files in one zip, named after its transmittal: what you send when there is no shared folder;
- **Publish to folder…** (the desktop app) writes an issue made earlier into the project folder's container, or into any folder you pick: issue first, choose the folder later;
- **Delete stored files** lets an old issue's files go from the project file at the next save, to keep the file small; the issue's record, its file names and their hashes stay;
- **Open folder** shows the container the issue was written into.

## In the browser

The CDE works in the browser too: Check, Issue, the issues' files (open, Download as zip) and both kinds of remarks. The project file holds everything, and comes back to you as the file you save. A project folder, publishing to it and scanning it need the desktop app.

## Remarks (BCF)

**Manage → Model remarks…** keeps the remarks made on the model — yours and a reviewer's — as BCF topics (the BIM Collaboration Format BIMcollab, Solibri, Navisworks and Revit exchange), in the project, never in the IFC. A remark has a title, a description, a type, a status (Open, In progress, Resolved, Closed), a priority, who it is assigned to, a due date and labels; its comments; and its viewpoints — the 3D camera, the elements selected, the section box as clipping planes, and a snapshot.

![Remarks: the list with its filters, a remark with its snapshot and comments](shots/remarks.webp)

- **New remark** makes one from the 3D view in front: the camera as it is, the elements selected, the section box, and a picture taken from the view. Fill the fields and **Create**.
- **Documents**: a remark is tied to the documents it is about. Made with a sheet in front (or a plan or drawing placed on sheets), a new remark is tied to that sheet's document by itself — its name as an issue gives it, for example `PRJ-ORG-ZZ-00-DR-A-0101`. Take one away with its ×, or add any of the project's sheets, written documents or the model with **Tie to a document…**. On a CDE server an open remark tied to a document stops the submission of that document's next revision (the publish gate). The tie is kept as a BCF reference link (`lapin-document:<name>`), so it goes out and comes back with BCF files and the server's issues.
- The list is filtered by a text, a status, a priority, who it is assigned to, and **Open only**. Pick a remark to see and change its fields, read its comments, and answer in the box (**Comment**; tick **With the 3D view** to attach the view as it is to the answer).
- **Show in 3D** opens the remark's viewpoint: the 3D view goes to its camera, its elements are selected (those the project has, by their IFC GlobalId), and its clipping planes become the section box. A comment with a view of its own has **Show** beside it.
- **Retake from the 3D view** replaces the remark's viewpoint with the view as it is now.
- **Import BCF…** reads a `.bcfzip` (BCF 2.1) or `.bcf` (BCF 3.0) file: a topic the project already has (the same GUID) is updated — the file's fields win, and the comments made here that the file lacks stay — the others are added. **Export all**, **Export open** or **Export selected** write a BCF file, 2.1 unless you pick 3.0, to hand to the reviewer or drop into the project folder's Shared container. The topics keep their GUIDs, so a round trip through another tool comes back to the same remarks.
- **Lists…** holds the project's own lists: the **People** remarks are assigned to (a name, an e-mail address, a role) and the **Types**, **Statuses**, **Priorities**, **Labels** and **Stages** offered, one per line (an empty list of types, statuses or priorities gives Lapin's back). **Assigned to** then offers the people as you type, any other name still allowed, and shows them by name. Every BCF file the project exports carries the lists (BCF 2.1: `extensions.xsd`, named by `project.bcfp`; BCF 3.0: `extensions.xml`), with whatever its remarks use, and **Import BCF…** adds a file's new values and people to the project's, in the same undo step, so BIMcollab, Solibri and others offer the same choices. **Save as BCF…** writes the lists alone, a BCF file without remarks: import it in another project to bring the same team.

![A remark opened at its viewpoint in the 3D view](shots/remark-viewpoint.webp)

Your name on what you write is set in the dialog's **Your name** box (it is kept on this computer).
## Remarks on sheets

A reviewer opens an issued PDF in Acrobat, Bluebeam, Preview or Drawboard and marks it: sticky notes, text, highlights and strike-outs, pen strokes, rectangles, circles, arrows, clouds, stamps, measurements, replies. **Manage → Sheet remarks…** reads those marks back into the project as remarks on the sheet:

![Remarks: the list by sheet, a PDF read](shots/cde-remarks.webp)

- **Read PDF remarks…** picks the file. The sheet it belongs to comes from the issue (the manifest beside the file, or the project's own record of its issues), else from the file name's convention; when nothing fits, you choose the sheet. The pages of a set PDF go to its sheets in order. What was found is shown — pages, annotations, how the sheet was matched, any warning — and **Import** brings the remarks in. Reading the same file again updates its remarks instead of doubling them; a remark you resolved stays resolved. A file renamed on the way is still matched: the issued bytes are where the reviewer's file begins.
- **Scan the project folder** (the desktop app) lists the issued PDFs in Shared and Published, which of them changed after their issue, and whether their remarks were read since.
- The list is grouped by sheet and filtered by status: **open**, **resolved**, **closed**. A click opens the sheet with the remark in front. Each remark can be resolved, closed, reopened or deleted; a reviewer's "Completed" or "Accepted" state arrives as resolved.

![A sheet with its remarks over it](shots/cde-remarks-sheet.webp)

On the sheet the remarks are drawn over the paper at their place: the outline in the review colour, a marker with the author's initials, the text in a tooltip; the one in front has its card with the text, who and when, the replies and the status. The button in the sheet's toolbar hides or shows them, and the project browser counts the open ones beside the sheet. They are an overlay for the screen alone: a sheet prints and issues without its remarks.

Lapin reads the PDF itself, with no other program: classic files and those saved with cross-reference streams, incremental saves (what the reviewer's program appends), text in any encoding. A file it cannot read whole yields what it can, with a warning. Lapin never writes into the PDF.
