---
title: The workspace
description: "The parts of the BIMDesigner window: the ribbon, the quick access bar, the options bar, Properties, the project browser, the views and the status bar."
sidebar:
  order: 3
---

![The BIMDesigner window: the ribbon across the top, Properties and the project browser on the left, the floor plan in the middle and the status bar along the bottom.](../../../assets/screens/floor-plan.png)

From top to bottom, the window has:

- the **quick access bar**;
- the **ribbon** with its tabs;
- the **options bar**;
- **Properties** and the **Project Browser** on the left, with the **views** beside them;
- the **status bar** along the bottom.

## The ribbon

The blue **File** button opens the File menu. The tabs after it hold the tools, grouped in
panels:

| Tab | Panels |
| --- | --- |
| **Architecture** | Select, Build, Roof, Stair & Ramp, Curtain, Wall, Room & Datum |
| **Structure** | Framing, Foundation, Loads, Analytical, Floor, Opening |
| **Systems** | Fittings, Piping, Ductwork, Environment, Builder's Work, Electrical, Systems, Plans |
| **Site** | Ground, Grading, Plot, Planning, Massing, Model by Face |
| **Modify** | Select, Clipboard, Geometry, Modify, Group, Framing, Parts |
| **Annotate** | Dimension, Detail, Areas, Tag, Text, Keynote, Revisions |
| **View** | Graphics, Templates, Create, Presentation, Sheet Composition, Windows |
| **Manage** | Settings, Families, Project Data, Import & Link, Export |
| **Coordinate** | Clashes, Issues, Versions, Time (4D), Cost (5D), Handover |
| **Collaborate** | Manage Collaboration, Synchronize, Display |

When something is selected, or a tool is drawing, a green tab appears after the others with
what can be done to it: **Modify | Walls**, **Modify | Windows**, or a sketch's tab such as
**Modify | Create Roof Footprint**. A tab too wide for the window shows an arrow at either
end where there is more: click it, or scroll the mouse wheel over the ribbon.

### The File menu

**New Project**, **Open Project**, **Open IFC**, **Open Recent**, **Save**, **Save As** and
**Close Project**. Under them are the imports (DWG or DXF, an image, a linked image) and the
exports: IFC, IFC2x3, IFC with the analytical model, SAF, COBie, the operation and
maintenance manual, the Home User Guide, gbXML, the 3D model as glTF or FBX, a plan or a
sheet to DWG or DXF, a sheet or the whole drawing set to PDF, and a signed drawing set. The
menu ends with **Print**, **Keyboard Shortcuts** and **Exit**.

## The quick access bar

Above the ribbon, always there: **Open** and **Save**, **Undo** and **Redo** (the arrow
beside each lists the steps, so several can go back at once), **Print**, **Dimension**,
**Text**, the **3D view**, **Section**, **Tile** (the plan and the 3D view side by side) and
**Keyboard shortcuts**.

## The options bar

Under the ribbon, it shows what the tool about to be used will make. For a wall that is
its type, level, location line and offset; for an array, its count and angle. With no tool
active it shows **Modify** and the level being worked on.

## Properties

At the top, the selected element's type, with a list to change it to another type.
**Edit Type** opens what the type holds (its layers, its sizes, its ratings), which every
element of that type shares. Below are the element's own values, grouped under headings
such as Constraints, Dimensions and Identity Data. With nothing selected, Properties shows
the view's own settings.

## The Project Browser

Every view in the project: floor plans, ceiling plans and services plans for each storey,
3D views, sections and elevations, schedules and sheets. Each plan says what is on it -
"Ground Floor — 1 door, 1 floor, 5 furniture". Click a view to open it. Right-click a 3D
view to duplicate or delete it.

## The views

Each open view has a tab. **Close Inactive** closes every tab but the one in front, and
**Own Window** takes a view out to a window of its own, on a second screen if you have one.

Under a **plan** is its view bar:

- the **scale**;
- the **detail level** (Coarse, Medium or Fine);
- **Storey Below**, which shows the storey below faintly;
- **Clearances**, which shows the space fittings need;
- how the **rooms** and the **ground** are coloured;
- **Zoom to Fit**.

A **3D view** has:

- a **Show** row along its top, to tick off roofs, floors, walls, framing and the rest;
- under it, its visual style;
- **Perspective**, **Section Box** and **Walk**;
- **Save View**, **Zoom to Fit** and **Reset**.

Drag to orbit, right-drag to pan and scroll to zoom. The cube turns the view to a face, edge
or corner.

## The status bar

Along the bottom, from the left:

- the cursor's X and Y;
- the snap grid;
- the zoom;
- the detail level;
- whether the project has unsaved changes;
- what the tool in use expects next.

When something is left out because it could not be drawn, the status bar says so.

## Keys

| Key | Does |
| --- | --- |
| `S` | Select (Modify) |
| `W` | Wall |
| `D` | Door |
| `N` | Window |
| `R` | Room |
| `M` | Dimension |
| `E` | Text |
| `C` | Section |
| `F2` | Floor |
| `F4` | Roof |
| `Ctrl+3` | 3D view |
| `Ctrl+H` | Sheet view |
| `Ctrl+N` / `Ctrl+O` / `Ctrl+S` | New, Open, Save |
| `Ctrl+Shift+S` | Save As |
| `Ctrl+Z` / `Ctrl+Y` | Undo, Redo |
| `Ctrl+P` | Print |
| `Esc` | Stop drawing; again to leave the tool; a third time to clear the selection |

Any command on the ribbon can be given keys of your own: the keyboard button on the quick
access bar, or File → **Keyboard Shortcuts**. See
[Set your own keyboard shortcuts](/getting-started/working-in-the-app/#set-your-own-keyboard-shortcuts).
