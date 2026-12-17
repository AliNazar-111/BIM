---
title: "Clashes, issues and model health"
description: "Find and group clashes, raise issues as BCF, compare two issues of a model, purge, and model readiness."
sidebar:
  order: 4
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Find and group clashes, raise issues as BCF, compare two issues of a model, purge, and model readiness. 7 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Find clashes

Coordinate tab → **Clash Detective**: the project's clash tests, each one category set against another. **Hard** – one solid running into another by more than the tolerance, measured as the least depth of where they overlap, so faces that only touch (walls joined at a corner, a desk against a wall) are no clash; **Clearance** – two coming nearer than the distance given; **Duplicate** – the same type drawn twice in one place; **Sequence** – something built, by the construction programme, before what it stands on is finished.

What is meant to meet – a door in its wall, a gutter on its roof, a footing and what stands on it – is left out, and a door sits in the hole cut for it, so it never clashes with its own wall. A project starts with structure through doors and windows, fittings and furniture through walls, columns and stairs, fittings into each other, rainwater pipes across openings, structure into stairs, and duplicates; **New** makes your own.

**Run** or **Run All** (also on the tab): each clash is named, measured, placed on its storey and the nearest grid lines ("B-3"), and said – "Desk runs 60 mm into Exterior wall"

## Work through clashes as issues

Each clash keeps its **status** from run to run – **New** the first time it is found, **Active** found again, **Reviewed** or **Approved** as you leave it, **Resolved** when a run no longer finds it, New again if it comes back – with who it is **assigned to**, its **priority**, when it is **due**, and **comments**. Double-click one, or **Show**, to select both elements and turn the 3D view to it.

**BCF...** writes the open clashes as BCF 2.1 issues – a topic each, with a viewpoint looking at it, the two elements by their IFC GUIDs and a picture – for Navisworks, Solibri, BIMcollab and the rest to open against the IFC; **Report...** a web page with a picture of each; **Excel...** a spreadsheet. Every change is a step to undo.

## Group clashes

In Clash Detective, **Group clashes by** on a test puts its open clashes together – by the **Element** they share (a duct through seven beams is one group, named after the duct: the element most of them share is taken first), by **Level**, by **Grid Location** (a storey and the grid crossing nearest), by **Types** (the two types they are between), or by **Proximity** (within a distance of each other, 3 m to start with) – now, and each time the test runs: a clash found later joins its group.

Or pick several with Ctrl or Shift and **Group** them by hand. A group is one row – double-click it to open it, its clashes listed under it – and one issue: its status is its least advanced clash's, its priority the highest, its due date the soonest; what you set on it is set on each of its clashes (one the test no longer finds stays resolved unless the group is approved), and it has its own comments.

**Show** selects every element of it and turns the 3D view to take them all in. **Take Out of Group**, **Ungroup** and **Ungroup All** undo it. Each group goes out as one BCF topic, every element in it selected, and is named beside each clash in the report and the spreadsheet; **From Clashes** in Issues makes an issue of each group.

## Raise issues and exchange them as BCF

Coordinate → **Issues**: the issues raised about the model – BCF topics – each with its title, **type**, **status** and **priority** (Issue, Clash, Request and the rest; Open, In Progress, Resolved, Closed; or whatever another program sent), who it is **assigned to**, when it is **due**, its labels and description, who raised and last changed it, what has been said, and its **views**.

**New Issue** raises one on the 3D view as it is: its camera, perspective or orthographic, its section box, the elements selected and a picture of it; **Add View** adds another, and a comment can carry one. Double-click an issue, or **Show in 3D**, to turn the 3D view back to it – its camera and section box as a step to undo – with what it is about selected.

**From Clashes** makes an issue of each open clash that has none yet. **Export BCF...** writes the issues listed as BCF 2.1 or 3.0 – checked against buildingSMART's schemas – and **Import BCF...** reads BCF 2.0, 2.1 and 3.0 from Solibri, Navisworks, BIMcollab, Revizto and the rest: an issue already here is brought up to date, its comments and views added to, and the rest added, as one step to undo, saying how many of the elements they are about are in the model.

Elements are found by their IFC GlobalIds, so an issue raised on the IFC opens on the model here; BCF 2.1's field of view is taken across the picture as its documentation says, 3.0's up it with its aspect ratio, and an older file without an aspect ratio as square, as 3.0 asks. Issues are kept in the project with their pictures.

Not yet: hiding and colouring the elements a view lists (they are kept and passed on), its markup lines and bitmaps, document references, and a BCF server.

## Compare two issues of a model

Coordinate → **Compare**: this project as it is now against its last save, or against another saved project or IFC file; or a linked model against the issue its last reload replaced, or against another issue of it. Each element is matched by its id – which a project keeps from save to save and an IFC file keeps as its GlobalId, so two issues of a consultant's IFC line up – and found **added**, **removed**, **moved** (every point it is set out by shifted alike: "Moved 900 mm east") or **changed**: a setting in its Properties not what it was, said as Properties reads it ("Unconnected Height: 3.00 m → 3.30 m"), its outline or ends moved apart, another type or storey, or its type's own settings changed.

Types and levels changed are listed too; views, sheets and annotations are not compared. Each kind can be ticked off, a category picked or a name searched; **Show** selects the element and turns the plan to it, or to where a removed one stood. While the window is open the plan and 3D show it – added green, changed amber, moved blue, what was removed red and dashed from the issue before, where it stood, and everything else faded; for a linked model its own elements are coloured and this project faded under them.

**Report...** writes it up as a PDF to send on. A linked model reloaded says what its new issue has changed in the status bar, and shows it here where the window is open.

## Purge Unused

Manage → **Purge Unused**: the types and materials nothing uses – no element is built from them, and no type or setting kept refers to them – listed by kind, all ticked; untick what is to stay and **Purge** takes the rest out as one step to undo. What only those used goes with them, and nothing kept is left pointing at what has gone.

The last type of each kind stays for its tool, and so do the types the tools are set to draw with, and the materials the program builds with by name (fire stopping, galvanised brackets, a chimney's brick and concrete). The library's doors, windows and families purged are not brought back as the project opens again; **Bring Back Library Types** puts them back.

The view filters no view or view template uses are listed ticked too, and the schedules placed on no sheet – a key schedule never – listed for you to tick, every project starting with some; and the drafting views and saved 3D views on no sheet, for you to tick too – a drafting view goes with what is drawn in it, the {3D} view never.

## Model Readiness

**Readiness** (Coordinate, under Run All Tests) reports how ready the model's data is to be handed on – priced, sent as IFC or COBie, built from – in five domains: **A Where it is** (placed on the earth; the project named, numbered, its client and address), **B Structure** (each steel beam's end framing into a column or beam and each steel column on a pad with its joint; each concrete beam, structural column and slab with its bars), **C Enclosure** (each wall, door, window, floor, roof, ceiling, curtain wall, stair and ramp type in use saying its fire rating), **D Services** (pipes and ducts in a named system, fittings with connections in a system or circuit) and **E Data** (types in use classified, fittings saying what they are made of, rooms named and numbered, doors and windows marked).

Each check says so many ready of so many, what is missing by name and how to put it right; each domain and the whole get a share; only what the model holds is counted. Picking a check selects what it found missing; it follows the model as it changes, and Copy puts it on the clipboard tab apart.
