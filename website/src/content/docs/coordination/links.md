---
title: "Linked models"
description: "Link models and drawings, copy and monitor them, and clash test against them."
sidebar:
  order: 3
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Link models and drawings, copy and monitor them, and clash test against them. 10 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Link a model

Manage → **Link Model**, or **Link Model...** in Manage Links: another BIMDesigner project or an IFC2x3 or IFC4 file – the structural engineer's, the services', the building next door – drawn with this project but read from its own file and never made part of it. It is put origin to origin, or by survey point where both are set out on the national grid – an IFC file read from far off, or a project made from one, remembers how far it was moved – each then put where its own place on the grid falls on this one's; then moved by its **Offset East**, **Offset North** and **Offset Up** and turned by its **Rotation** about its origin, in its Properties.

In 3D it is drawn as it is and picked as one thing, the link; on each plan it is cut 1.2 m over the storey's level, as the plan itself is, and drawn as lines under this project's walls, faded with **Halftone** or in the plan's own ink – on sheets, in PDFs, and in a DWG of the plan on a layer of its own, `L-` and its file's name.

Saved with the project is only the link: where the file is, from the project's folder too, so the two can be moved together and it is found again; and where it goes.

## Manage links

Manage → **Manage Links**: every model and drawing linked, with its file and how it stands – how many elements and when it was read, not found, could not be read, or written since it was read (red). Each file is looked at every few seconds while the project is open, and a change is said once in the status bar. **Reload** reads a link again from its file, **Reload From...** points it at another – its next issue, or the same file moved – as one step to undo; **Unload** keeps a model linked but neither read nor drawn, **Load** brings it back; **Remove** takes it out. Picking one selects it, its place and turn in its Properties.

## Clash test against a linked model

In Clash Detective, tick **Selection B from the linked models** on a test: its Selection A is taken from this project and its Selection B from every model linked and loaded, where the link puts them – this project's walls against the engineer's beams and columns, say. Each clash names the linked element and its file ("Exterior wall runs 330 mm into Steel beam in structure.bimx"), is kept from run to run as any other and shown in 3D.

A linked element is not edited from here; the clash is for its author, as an issue or in BCF.

## Pick and move a link on the plan

Click a line a linked model is cut in on a plan to pick the link – its file, placement and settings in Properties – and drag it to move it: its **Offset East** and **Offset North** follow, one step to undo. A schedule row from a link picks the link too.

## Copy/Monitor

Manage → **Copy/Monitor**, or **Copy/Monitor** in Manage Links, with a linked model picked: tick what to bring – **Levels**, **Gridlines**, **Columns**, **Walls**, **Floors**, **Ceilings**, **Fixtures and equipment**, **Doors and windows** – and each is copied into this project where the link puts them – or paired with this project's own where one already stands at the same height, on the same line or at the same place – each then following its original.

A column or wall copied stands on this project's storey following its own, or the storey at its foot, up to the storey following its top where there is one; it keeps its mark, and is of this project's type of the same name – or the linked model's type is brought in, its materials this project's of the same names where it has them.

Curtain, stacked, elliptical and spline walls are left, and said. A floor comes with its outline and holes, onto the storey following its own or at its top, of its type or the linked one brought with its layers' materials; a door or window only into a wall of this project's following the one it is in there – ticked with it, or followed already – as far along it and as high, facing and hung as it was.

A ceiling comes as a floor does, at its height. Fixtures and equipment – sanitary fittings, lights, sockets and switches, boards, plant, air terminals, sprinklers, alarms and specialty equipment, not furniture – come where they stand, turned with the link, at their height, on the wall following the one they hang on there where there is one – or on the floor or ceiling following the one they are fixed to, a downlight under its ceiling.

A door, window or fixture moved into another wall there is moved into the wall following that one here when matched. Its Properties say what a gridline, column, wall, floor, ceiling, door, window or fixture follows; Warnings lists changes to them as **Linked elements changed**

## Coordination Review

Manage → **Coordination Review**: each level, gridline, column and wall following a linked model's whose original has moved, been renamed, had its bottom or top moved, become another type, or gone since it was last agreed – a column or wall found again by its mark in a model written afresh – "Level First Floor of structure.bimx has moved up 200 mm, to 3.70 m".

**Move to Match** brings this project's to it, **Accept** leaves this project's where it is and agrees the original as it now is, **Stop Following** lets it go its own way; each one step to undo. Reloading a link says how many have changed, and Warnings lists them. A model written again from scratch, its ids new, is followed by the one level or gridline of the same name.

## Links in sections, elevations and sheets

A section cuts through the linked models as through this one, each piece picked as its link; an elevation and a 3D view placed on a sheet draw them too, seen from beyond them all. A link set to **Halftone** is faded in each. The daylight factors and sunlight, and a room's view out, count the linked buildings as what stands round.

## Schedules with links

In a schedule's Sorting, tick **Include elements in links**: the linked models' elements of its kind are rows too, read from their own files, and the **Linked Model** field says which each is from. They cannot be typed into here.

## IFC with links

File → **Export IFC** writes each linked model shown beside this project's file as "(file) – (link).ifc", its origin put where its link puts it, so read together the files overlay as they do here – untick a link's **Export with IFC** to leave it out.

## Links inside a linked model

A link's **Reference Type**: an **Overlay** stays this project's own; an **Attachment** comes with it into a project that links this one, found beside this project's file where it has moved with it – up to three deep, never round a loop. **Its Own Links** in a link's Properties says what is inside it and whether each is drawn here.
